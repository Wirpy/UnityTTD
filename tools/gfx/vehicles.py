#!/usr/bin/env python3
"""Voxel models of the road and rail vehicles, written to Assets/Resources/OpenGFX/vehicles.json.

OpenGFX draws every vehicle from eight directions, so its shape can be carved out:
a little cube stays if it lands inside the drawing in (nearly) every direction. It is
coloured from the direction that looks most squarely at it.

OpenGFX's sprite offsets sit differently in each direction, so each view is placed
from its own outline instead: centred left to right, its lowest pixel on the ground.
The four straight-on views (N, E, S, W) are also drawn longer than the diagonal ones.
The diagonal ones are what you see on a road or track, so they set the length.

The file maps the first sprite number of a vehicle to its surface cubes, four numbers
per cube: forward, right, up (in sprite pixels from the vehicle's middle) and colour
(an index into "palette").
"""
import json, math, os
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/OpenGFX')
SIN_EL, COS_EL = 0.5, math.cos(math.radians(30))   # OpenTTD looks down at 30 degrees
FORWARD, SIDE, UP = range(-22, 23), range(-7, 8), range(0, 24)


def load():
    data = json.load(open(os.path.join(OUT, 'sprites.json')))
    pages = [Image.open(os.path.join(OUT, f'atlas{i}.png')).convert('RGBA') for i in (0, 1)]
    return data, {s['id']: s for s in data['sprites']}, pages


def carve(first, by_id, pages, allowed_misses=0):
    sizes = [by_id[first + k]['rect'][2:] for k in range(8)]
    width = sizes[0][0]                                 # seen from behind
    length = max(width, (sizes[1][0] + sizes[3][0]) / 2 * math.sqrt(2) - width)
    stretch = max(1.0, (sizes[2][0] + sizes[6][0]) / 2 / length)

    views = []
    for k in range(8):                                  # N, NE, E ... NW
        x, y, w, h = by_id[first + k]['rect']
        angle = math.radians(45 * k)
        sin, cos = math.sin(angle), math.cos(angle)
        longer = 1.0 if k % 2 else stretch
        lowest = (length * longer * abs(cos) + width * abs(sin)) / 2 * SIN_EL
        views.append((longer, sin, cos, pages[by_id[first + k]['atlas']].crop((x, y, x + w, y + h)).load(), w, h, lowest))

    def sample(view, f, r, u):
        longer, sin, cos, pixels, w, h, lowest = view
        f, u = f * longer, u + 0.5
        px = math.floor(w / 2 + f * sin + r * cos)
        screen = -((f * cos - r * sin) * SIN_EL + u * COS_EL)
        py = math.floor(h - (lowest - screen))
        if 0 <= px < w and 0 <= py < h and pixels[px, py][3]:
            return pixels[px, py][:3]
        return None

    solid = set()
    for f in FORWARD:
        for r in SIDE:
            for u in UP:
                misses = 0
                for view in views:
                    if sample(view, f, r, u) is None:
                        misses += 1
                        if misses > allowed_misses:
                            break
                else:
                    solid.add((f, r, u))

    cubes = []
    # Each open side of a cube, and the view (0..7) that faces it: view k shows the
    # vehicle heading 45k degrees, so its front faces the camera when heading south (4).
    sides = {(1, 0, 0): 4, (-1, 0, 0): 0, (0, 1, 0): 2, (0, -1, 0): 6, (0, 0, 1): 2}
    for f, r, u in sorted(solid):
        open_sides = [d for d in sides if (f + d[0], r + d[1], u + d[2]) not in solid]
        if not open_sides:
            continue
        side = max(open_sides, key=lambda d: (d[2] == 0, d[1] != 0))   # sides tell more than the top
        order = [sides[side], (sides[side] + 1) % 8, (sides[side] - 1) % 8, 3, 5, 2, 6, 4, 0]
        colour = next((c for c in (sample(views[k], f, r, u) for k in order) if c), (64, 64, 64))
        cubes.append((f, r, u, colour))
    return cubes


def main():
    data, by_id, pages = load()
    palette, models = {}, {}
    for vehicle in data['vehicles']:
        first = vehicle['first']
        cubes = carve(first, by_id, pages)
        if len(cubes) < 120:                            # thin parts: forgive one bad view
            cubes = carve(first, by_id, pages, 1)
        models[first] = [n for f, r, u, c in cubes for n in (f, r, u, palette.setdefault(c, len(palette)))]
    with open(os.path.join(OUT, 'vehicles.json'), 'w') as out:
        out.write('{"palette":' + json.dumps([list(c) for c in palette], separators=(',', ':')) + ',\n"models":{\n')
        out.write(',\n'.join(f'"{k}":' + json.dumps(v, separators=(',', ':')) for k, v in models.items()))
        out.write('\n}}\n')
    sizes = sorted(len(v) // 4 for v in models.values())
    print(len(models), 'vehicles; cubes min/median/max', sizes[0], sizes[len(sizes) // 2], sizes[-1])


if __name__ == '__main__':
    main()
