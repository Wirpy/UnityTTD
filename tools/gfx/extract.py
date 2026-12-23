#!/usr/bin/env python3
"""Cut the temperate OpenGFX sprites into atlases for UnityTTD.

The sprite list comes from nmlc, so rectangles and offsets are OpenGFX's own.
Run build.sh, which lists them and then calls:
    python3 extract.py <opengfx checkout> base.nfo <output folder>
"""
import json, os, re, sys
from PIL import Image

OTHER = re.compile(r'toy|arctic|trop|snow|desert|bubble|candy|cola|sweet|toffee|plas|iglu|tipi|sugar|cacao|battery', re.I)
UI = ('gui', 'AfricanManagerFaces')
LINE = re.compile(r'\s*(\d+)\s+(\S+\.png)\s+8bpp\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(-?\d+)\s+(-?\d+)')
ATLAS = 2048


def read_list(nfo):
    for line in open(nfo, encoding='latin-1'):
        m = LINE.match(line)
        if not m:
            continue
        number, name = int(m[1]), m[2]
        short = name.replace('sprites/png/', '')
        temperate_tree = 1576 <= number < 1709        # some share pictures filed under arctic
        if short.split('/')[0] in UI or (OTHER.search(short) and not temperate_tree):
            continue
        if 3017 <= number < 3073 or 4404 <= number < 4790:  # arctic trains, other climates
            continue
        x, y, w, h, ox, oy = (int(m[i]) for i in range(3, 9))
        yield dict(id=number, group=short.split('/')[0], file=name, src=(x, y, w, h), offset=[ox, oy])


def cut(sheet, rect):
    x, y, w, h = rect
    part = sheet.crop((x, y, x + w, y + h))
    if part.mode == 'P':                      # palette index 0 is see-through
        clear = [p == 0 for p in part.tobytes()]
    else:
        clear = [p == (0, 0, 255) for p in part.convert('RGB').getdata()]
    out = part.convert('RGBA')
    alpha = Image.frombytes('L', part.size, bytes(0 if c else 255 for c in clear))
    out.putalpha(alpha)
    return out


FIRST_ENGINE = 2905


def vehicles(sprites):
    """Road vehicles and engines come as eight views in a row: N, NE, E ... NW.
    Wagons (below FIRST_ENGINE) look the same from both ends and come as four."""
    by_id = {s['id']: s for s in sprites if s['group'] in ('roadvehicles', 'trains')}
    found, number = [], min(by_id)
    while number <= max(by_id):
        count = 4 if number < FIRST_ENGINE and by_id.get(number, {}).get('group') == 'trains' else 8
        views = [by_id.get(number + i) for i in range(count)]
        if all(views):
            w = [v['src'][2] for v in views]
            if w[2] > 1.6 * w[0] and (count == 4 or (w[6] > 1.6 * w[4] and w[0] == w[4] and w[2] == w[6])):
                car = dict(first=number, group=views[0]['group'])
                if count == 4:
                    car['views'] = 4
                found.append(car)
                number += count
                continue
        number += 1
    return found


def main(source, nfo, out):
    os.makedirs(out, exist_ok=True)
    sheets, sprites, images = {}, list(read_list(nfo)), {}
    for s in sprites:
        if s['file'] not in sheets:
            sheets[s['file']] = Image.open(os.path.join(source, s['file']))
        images[s['id']] = cut(sheets[s['file']], s['src'])

    pages, x, y, row = [Image.new('RGBA', (ATLAS, ATLAS))], 1, 1, 0
    for s in sorted(sprites, key=lambda s: (-s['src'][3], s['id'])):
        im = images[s['id']]
        w, h = im.size
        if x + w + 1 > ATLAS:
            x, y, row = 1, y + row + 1, 0
        if y + h + 1 > ATLAS:
            pages.append(Image.new('RGBA', (ATLAS, ATLAS)))
            x, y, row = 1, 1, 0
        pages[-1].paste(im, (x, y))
        s['atlas'], s['rect'] = len(pages) - 1, [x, y, w, h]
        x, row = x + w + 1, max(row, h)

    for i, page in enumerate(pages):
        page.save(os.path.join(out, f'atlas{i}.png'))
    listing = [{k: s[k] for k in ('id', 'group', 'atlas', 'rect', 'offset')} for s in sorted(sprites, key=lambda s: s['id'])]
    cars = vehicles(sprites)
    with open(os.path.join(out, 'sprites.json'), 'w') as f:
        f.write('{"sprites":[\n' + ',\n'.join(json.dumps(s, separators=(',', ':')) for s in listing)
                + '\n],\n"vehicles":' + json.dumps(cars, separators=(',', ':')) + '}\n')
    print(len(listing), 'sprites,', len(pages), 'atlas pages,', len(cars), 'vehicles')


if __name__ == '__main__':
    main(*sys.argv[1:4])
