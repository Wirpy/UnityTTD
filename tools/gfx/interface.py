#!/usr/bin/env python3
"""Cut OpenGFX's effect sprites (smoke, sparks, explosions) and the icons for the game's buttons
into two small pictures, with a list of where each one is. Only Pillow is needed:
    python3 tools/gfx/interface.py path/to/opengfx
"""
import glob, os, re, sys
from PIL import Image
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
    'look': 683, 'query': 723, 'road': ROAD, 'remove': 703, 'bus_stop': 749, 'truck_stop': 750,
    'bus': (732, PASSENGERS), 'truck': (732, GOODS), 'train': 731, 'tram': (('gui', 179), PASSENGERS),
    'ship': 733, 'aircraft': 734, 'rail': RAIL, 'station': 1298, 'signal': 1291, 'rail_depot': 1294,
    'road_depot': 1295, 'tram_depot': (1295, ('gui', 179)), 'curve': 1252, 'raise': 694, 'lower': 695,
    'road_bridge': (BRIDGE, ROAD), 'rail_bridge': (BRIDGE, RAIL), 'road_tunnel': 2429, 'rail_tunnel': 2430,
    'waypoint': ('gui', 76), 'one_way': ('gui', 134), 'convert': ('gui', 55), 'orders': 690,
    'tramway': ('gui', 84), 'canal': ('gui', 88), 'lock': 'lock', 'dock': 746, 'ship_depot': 748,
    'buoy': 693, 'airport': 744, 'level': ('gui', 91), 'trees': 742, 'buy_land': 4791, 'sign': 4082,
    'headquarters': 743, 'join': 1299, 'aqueduct': ('gui', 145), 'water': ('gui', 136), 'house': 4077,
    'industry': 741,
    'industries': 741, 'vehicles': 731, 'stations': 1299, 'towns': 4077, 'subsidies': 679, 'graphs': 745, 'news': 680,
    'map': 708, 'chain': ('gui', 174), 'finances': 737, 'companies': 684, 'pause': 726, 'play': 712,
    'fast': ('gui', 90), 'menu': 751,
    'save': 724, 'zoom_in': 735, 'zoom_out': 736, 'road_vehicles': 732, 'build_rail': 727, 'build_road': 728,
    'build_tram': ('gui', 179), 'build_water': 729, 'build_air': 730, 'landscaping': 4083, 'music': 713,
}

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

    pack(effects, 512, os.path.join(OUT, 'effects'))
    pack(icons, 256, os.path.join(OUT, 'icons'))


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
