#!/usr/bin/env python3
"""Cut OpenGFX's effect sprites (smoke, sparks, explosions), the icons for the game's buttons and
side views of the vehicles into three small pictures, with a list of where each one is. Only Pillow is needed:
    python3 tools/gfx/interface.py path/to/opengfx
"""
import glob, json, os, re, sys
from PIL import Image, ImageDraw
from extract import cut

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/OpenGFX')

# Name: OpenTTD's sprite numbers, one for each frame.
EFFECTS = {
    'chimney': range(3701, 3709),
    'steam': range(3079, 3084),
    'diesel': range(3073, 3079),
    'spark': range(3084, 3090),
    'explosion_large': range(3709, 3725),
    'explosion_small': range(3725, 3737),
    'breakdown': range(3737, 3741),
    'crash_smoke': range(2040, 2045),
}

# The lock's icon sits after sprite templates in OpenGFX's canal file, so it is given by hand.
BY_HAND = {'lock': ('sprites/png/gui/gui04.png', (594, 952, 20, 20), (0, 0))}

# Name: the sprite to use, and if two pictures share it, a small one laid in its corner.
# A number is OpenTTD's sprite; ('gui', n) is the n-th of the sprites OpenTTD adds to the base set.
PASSENGERS, GOODS, BRIDGE, ROAD, RAIL = 4297, 4302, 2594, ('gui', 82), ('gui', 53)
ICONS = {
    'look': 683, 'query': 723, 'road': ROAD, 'remove': 714, 'demolish': 703,
    'rail_ns': 1251, 'rail_ne': 1252, 'rail_ew': 1253, 'rail_nw': 1254, 'road_x': 1310, 'road_y': 1309, 'bus_stop': 749, 'truck_stop': 750,
    'bus': (732, PASSENGERS), 'truck': (732, GOODS), 'train': 731, 'tram': (('gui', 179), PASSENGERS),
    'ship': 733, 'aircraft': 734, 'rail': RAIL, 'station': 1298, 'signal': 1291, 'rail_depot': 1294,
    'road_depot': 1295, 'tram_depot': (1295, ('gui', 179)), 'raise': 694, 'lower': 695,
    'road_bridge': (BRIDGE, ROAD), 'rail_bridge': (BRIDGE, RAIL), 'road_tunnel': 2429, 'rail_tunnel': 2430,
    'waypoint': ('gui', 76), 'one_way': ('gui', 134), 'convert': ('gui', 55), 'orders': 690,
    'tramway': ('gui', 84), 'canal': ('gui', 88), 'lock': 'lock', 'dock': 746, 'ship_depot': 748,
    'buoy': 693, 'airport': 744, 'level': ('gui', 91), 'trees': 742, 'buy_land': 4791, 'sign': 4082,
    'headquarters': 743, 'join': 1299, 'aqueduct': ('gui', 145), 'water': ('gui', 136), 'house': 4077,
    'industry': 741,
    'industries': 741, 'vehicles': 731, 'stations': 1299, 'towns': 4077, 'subsidies': 679, 'graphs': 745, 'news': 680,
    'map': 708, 'chain': ('gui', 174), 'finances': 737, 'companies': 684, 'pause': 726, 'play': 712,
    'fast': ('gui', 90), 'menu': 751,
    # The buttons of vehicle, depot and other windows.
    'locate': 683, 'to_rail_depot': 685, 'to_road_depot': 686, 'to_hangar': 687, 'to_ship_depot': 688,
    'ignore_signal': 689, 'details': 691, 'refit': 692, 'turn': 715, 'stopped': 3090, 'running': 3091,
    'clone_train': ('gui', 106), 'clone_road': ('gui', 107), 'clone_ship': ('gui', 108), 'clone_aircraft': ('gui', 109),
    'sell_train': ('gui', 93), 'sell_road': ('gui', 94), 'sell_ship': ('gui', 95), 'sell_aircraft': ('gui', 96),
    'sell_all_train': ('gui', 97), 'sell_all_road': ('gui', 98), 'sell_all_ship': ('gui', 99), 'sell_all_aircraft': ('gui', 100),
    'replace_train': ('gui', 101), 'replace_road': ('gui', 102), 'replace_ship': ('gui', 103), 'replace_aircraft': ('gui', 104),
    'resize': ('gui', 44), 'pin_up': ('gui', 51), 'pin_down': ('gui', 52), 'shade': ('gui', 151), 'unshade': ('gui', 152),
    'save': 724, 'zoom_in': 735, 'zoom_out': 736, 'road_vehicles': 732, 'build_rail': 727, 'build_road': 728,
    'build_tram': ('gui', 179), 'build_water': 729, 'build_air': 730, 'landscaping': 4083, 'music': 713,
    # The little picture of each cargo, shown beside its name.
    **{'cargo_' + name: 4297 + number for number, name in enumerate([
        'passengers', 'coal', 'mail', 'oil', 'livestock', 'goods', 'grain', 'wood', 'iron_ore', 'steel', 'valuables',
        'fruit', 'copper', 'water', 'diamonds', 'food', 'paper', 'rubber', 'sweets', 'sugar', 'toys', 'candyfloss',
        'fizzy_drinks', 'toffee', 'bubbles', 'plastic', 'batteries'])},
    # Cargoes of another climate that share a picture.
    'cargo_wheat': 4303, 'cargo_maize': 4303, 'cargo_gold': 4307, 'cargo_cola': 4310,
}

# The picture of each kind of bridge, in the game's order, and the colour it is painted in:
# None leaves it as it is.
GREY, RED, YELLOW = (0.95, 0.95, 0.95), (1.3, 0.55, 0.45), (1.35, 1.15, 0.35)
BRIDGES = [(2596, None), (2598, GREY), (2597, None), (2594, GREY), (2594, None), (2594, YELLOW), (2595, None),
           (2595, GREY), (2595, RED), (2599, None), (2600, None), (2600, YELLOW), (2600, GREY)]
# The signals, green and seen from the front, in the game's order: path, block, entry, exit, combo.
SIGNAL_SHEETS = 'sprites/png/infrastructure/signals/light-%s.png'
SIGNALS = [('sprites/png/infrastructure/signals_pbs.png', (357, 6, 6, 22))] + [
    (SIGNAL_SHEETS % name, (220, 50, 20, 30)) for name in ('generic', 'entry', 'exit', 'combo')]

# Vehicles seen from the side, heading west, by the sprite number their models go by. Those cut
# from eight views use the seventh; wagons, and engines alike at both ends, have four and use the third.
FOUR_VIEWS = [2929, 2933, 2937, 2981, 3009, 3013, 2733, 2737, 2741, 2745, 2749, 2753, 2761, 2765, 2769, 2773, 2777]
EIGHT_VIEWS = [2905, 2913, 2921, 2941, 2949, 2957, 2965, 2973, 2985, 2993, 3001, 3669, 3677, 3685, 3693,
               *range(3741, 3900, 8), *(n + shape for n in range(3284, 3380, 8) for shape in (-192, 0, 192))]
# OpenGFX's eight blues that stand for the company's colour.
COMPANY = [(8, 24, 88), (12, 36, 104), (20, 52, 124), (28, 68, 140), (40, 92, 164), (56, 120, 188), (72, 152, 216), (100, 172, 224)]

ENTRY = re.compile(r'\[\s*(\d+),\s*(\d+),\s*(\d+),\s*(\d+),\s*(-?\d+),\s*(-?\d+)(?:,\s*[A-Z_]+)*(?:,\s*"([^"]+)")?\s*\]')
BLOCK = re.compile(r'^(base_graphics|replacenew|replace)\b([^\n{]*?)\{(.*?)\}', re.M | re.S)


def sprites(source):
    """Every sprite at normal size: number or (set, number) to (sheet, rectangle, offset)."""
    found = {}
    for path in sorted(glob.glob(os.path.join(source, 'sprites', '*', '*.pnml'))):
        text = re.sub(r'//[^\n]*', '', open(path, encoding='utf-8', errors='replace').read())
        for kind, head, body in BLOCK.findall(text):
            default = re.search(r'"([^"]+\.png)"', head)
            args = [a.strip() for a in head.partition('(')[2].rpartition(')')[0].split(',')]
            if kind == 'base_graphics':
                first = next((int(a) for a in args if a.isdigit()), None)
                key = lambda i: first + i
            elif args and args[0] == 'OTTD_GUI':
                first = int(args[2]) if len(args) > 2 else 0
                key = lambda i: ('gui', first + i)
            else:
                continue
            if first is None:
                continue
            for i, m in enumerate(ENTRY.finditer('{' + body)):
                x, y, w, h, ox, oy = (int(m[n]) for n in range(1, 7))
                sheet = m[7] or (default and default[1])
                if sheet:
                    found[key(i)] = (sheet, (x, y, w, h), (ox, oy))
    return found


def main(source):
    listed, sheets = {**sprites(source), **BY_HAND}, {}

    def picture(number):
        sheet, rect, offset = listed[number]
        if sheet not in sheets:
            sheets[sheet] = Image.open(os.path.join(source, sheet))
        return cut(sheets[sheet], rect), offset

    effects = []
    for name, numbers in EFFECTS.items():
        for frame, number in enumerate(numbers):
            image, offset = picture(number)
            effects.append((f'{name} {frame}', image, offset))

    icons = []
    for name, what in ICONS.items():
        small = None
        if isinstance(what, tuple) and what[0] != 'gui':
            what, small = what
        image = picture(what)[0]
        image = image.crop(image.getbbox())
        if small is not None:
            corner = picture(small)[0]
            corner = corner.crop(corner.getbbox())
            if corner.width > 12:
                corner = corner.resize((12, round(corner.height * 12 / corner.width)), Image.NEAREST)
            board = Image.new('RGBA', (max(image.width, 20), max(image.height, 20)))
            board.paste(image, ((board.width - image.width) // 2, 0))
            board.alpha_composite(corner, (board.width - corner.width, board.height - corner.height))
            image = board
        icons.append((name, image, (0, 0)))

    for i, (number, paint) in enumerate(BRIDGES):
        image = picture(number)[0]
        icons.append((f'bridge {i}', image if paint is None else painted(image, paint), (0, 0)))
    for i, (sheet, rect) in enumerate(SIGNALS):
        image = cut(Image.open(os.path.join(source, sheet)), rect)
        icons.append((f'signal {i}', image.crop(image.getbbox()), (0, 0)))

    icons.append(('curve', curve(), (0, 0)))

    vehicles()
    pack(effects, 512, os.path.join(OUT, 'effects'))
    pack(icons, 256, os.path.join(OUT, 'icons'))


def curve():
    """OpenTTD has no curve tool, so its picture is drawn here: a quarter circle of track."""
    big = Image.new('RGBA', (80, 80))
    draw = ImageDraw.Draw(big)

    def arc(radius, width, colour):
        draw.arc((76 - radius, 76 - radius, 76 + radius, 76 + radius), 180, 270, fill=colour, width=width)

    arc(68, 36, (24, 12, 8, 255))          # ballast
    for step in range(6, 90, 14):           # sleepers
        draw.pieslice((10, 10, 142, 142), 180 + step, 186 + step, fill=(112, 64, 36, 255))
    draw.pieslice((42, 42, 110, 110), 180, 270, fill=(0, 0, 0, 0))
    arc(61, 6, (168, 168, 168, 255))        # rails
    arc(45, 6, (168, 168, 168, 255))
    return big.resize((20, 20), Image.LANCZOS)


def painted(image, paint):
    out = image.copy()
    for x in range(image.width):
        for y in range(image.height):
            r, g, b, a = image.getpixel((x, y))
            light = 0.3 * r + 0.59 * g + 0.11 * b + 12
            out.putpixel((x, y), (*(min(255, round(light * 1.35 * part)) for part in paint), a))
    return out


def vehicles():
    """Side views from the atlases extract.py made. A picture whose name ends in ":livery" has only
    the parts in the company's colour, in grey, to be drawn over the other in that colour."""
    listed = {s['id']: s for s in json.load(open(os.path.join(OUT, 'sprites.json')))['sprites']}
    pages = [Image.open(os.path.join(OUT, f'atlas{i}.png')).convert('RGBA') for i in (0, 1)]
    pictures = []
    for first in FOUR_VIEWS + EIGHT_VIEWS:
        sprite = listed[first + (2 if first in FOUR_VIEWS else 6)]
        x, y, w, h = sprite['rect']
        image = pages[sprite['atlas']].crop((x, y, x + w, y + h))
        image = image.crop(image.getbbox())
        livery = Image.new('RGBA', image.size)
        for px in range(image.width):
            for py in range(image.height):
                pixel = image.getpixel((px, py))
                if pixel[3] and pixel[:3] in COMPANY:
                    shade = 70 + round(185 * COMPANY.index(pixel[:3]) / 7)
                    livery.putpixel((px, py), (shade, shade, shade, 255))
        pictures.append((f'{first}', image, (0, 0)))
        if livery.getbbox():
            pictures.append((f'{first} livery', livery, (0, 0)))
    pack(pictures, 512, os.path.join(OUT, 'vehicles'))


def pack(pictures, width, path):
    """Rows of pictures, tallest first. The list has: name, x, y, width, height, and OpenGFX's offset."""
    x, y, row, placed = 1, 1, 0, []
    for name, image, offset in sorted(pictures, key=lambda p: -p[1].height):
        if x + image.width + 1 > width:
            x, y, row = 1, y + row + 1, 0
        placed.append((name, image, offset, x, y))
        x, row = x + image.width + 1, max(row, image.height)
    height = 1
    while height < y + row + 1:
        height *= 2
    page = Image.new('RGBA', (width, height))
    lines = []
    for name, image, offset, x, y in placed:
        page.paste(image, (x, y))
        lines.append(f'{name.replace(" ", ":")} {x} {y} {image.width} {image.height} {offset[0]} {offset[1]}')
    page.save(path + '.png')
    with open(path + '.txt', 'w') as f:
        f.write('\n'.join(sorted(lines)) + '\n')
    print(os.path.basename(path), len(lines), 'pictures', page.size)


if __name__ == '__main__':
    main(sys.argv[1])
