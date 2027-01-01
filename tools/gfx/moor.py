#!/usr/bin/env python3
"""Draw the ground of bogs and heath: bog.png and heath.png in Assets/Resources/OpenGFX.

OpenGFX has no such ground, so these two are our own. They start from its grass picture, so that
they sit well beside it. The patches come from noise that wraps round at the edges, and keep the
edges plain enough for the game to turn each tile a quarter at a time.
"""
import math, os, random
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/OpenGFX')
SIDE = 32


def noise(rng, cells):
    """Smooth noise from 0 to 1 that wraps round."""
    points = [[rng.random() for _ in range(cells)] for _ in range(cells)]
    smooth = lambda t: t * t * (3 - 2 * t)

    def at(x, y):
        x, y = x * cells / SIDE, y * cells / SIDE
        i, j, u, v = int(x), int(y), smooth(x % 1), smooth(y % 1)
        row = lambda k: points[k % cells][i % cells] * (1 - u) + points[k % cells][(i + 1) % cells] * u
        return row(j) * (1 - v) + row(j + 1) * v
    return at


def mix(a, b, t):
    return tuple(p + (q - p) * t for p, q in zip(a, b))


def draw(name, seed, base, blend, layers):
    """layers: (cells of the noise, share of the tile to cover, colour, strength, keep off the edges)"""
    rng = random.Random(seed)
    grass = Image.open(os.path.join(OUT, 'grass.png')).convert('RGB')
    places = [(x, y) for y in range(SIDE) for x in range(SIDE)]
    colours = {p: mix(grass.getpixel(p), base, blend) for p in places}
    for cells, share, colour, strength, inner in layers:
        broad, fine = noise(rng, cells), noise(rng, cells * 3)
        value = {}
        for x, y in places:
            edge = min(x, y, SIDE - 1 - x, SIDE - 1 - y)
            value[x, y] = broad(x, y) + .35 * fine(x, y) + rng.uniform(0, .12) - (max(0, 6 - edge) * .12 if inner else 0)
        level = sorted(value.values())[int(len(places) * (1 - share))]
        for p in places:
            if value[p] > level:
                colours[p] = mix(colours[p], colour, strength)
    out = Image.new('RGBA', (SIDE, SIDE))
    for p in places:
        shade = rng.uniform(.9, 1.1)
        out.putpixel(p, tuple(max(0, min(255, round(c * shade))) for c in colours[p]) + (255,))
    out.save(os.path.join(OUT, name + '.png'))
    print(name, 'average', [round(sum(out.getpixel(p)[i] for p in places) / len(places) / 255, 3) for i in range(3)])


if __name__ == '__main__':
    # Brown sedge with pale moss and some dark standing water.
    draw('bog', 5, (78, 72, 34), .6, [
        (4, .3, (92, 104, 46), .6, False),
        (3, .09, (30, 44, 54), .85, True),
    ])
    # Heather in bloom over dry grass.
    draw('heath', 12, (80, 78, 40), .5, [
        (4, .5, (88, 62, 70), .65, False),
        (8, .16, (132, 88, 120), .65, False),
    ])
