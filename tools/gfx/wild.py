#!/usr/bin/env python3
"""Draw the wild ground of natural landscapes, such as the bare rock of mountain tops.

These are our own pictures, over OpenGFX's grass. Each is a sheet of 32 x 32 tiles of 32 pixels:
- The pattern runs on over 4 x 4 tiles, so that single tiles do not show.
- For every way the tiles around can be wild or not there is an outline that wanders and fades
  into the grass. WildGround.cs picks the tile. Keep outlines() the same as there.
Needs: pip install pillow numpy
"""
import os
import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/OpenGFX')
TILE, SPAN, ACROSS = 32, 4, 32
SIDE = TILE * SPAN


def noise(rng, cells):
    """Smooth noise from 0 to 1 over the whole pattern. It wraps round."""
    points = rng.random((cells, cells))
    at = (np.arange(SIDE) + .5) * cells / SIDE
    low, part = at.astype(int), at % 1
    part = part * part * (3 - 2 * part)
    rows = points[low % cells] * (1 - part)[:, None] + points[(low + 1) % cells] * part[:, None]
    return rows[:, low % cells] * (1 - part) + rows[:, (low + 1) % cells] * part


def rough(rng, cells):
    """The same with finer detail, spread evenly from 0 to 1."""
    value = noise(rng, cells) + .5 * noise(rng, cells * 2) + .25 * noise(rng, cells * 4)
    return value.ravel().argsort().argsort().reshape(value.shape) / value.size


def outlines():
    """Bits 1 to 8: wild to the west, south, east and north. 16 to 128: south-west, south-east,
    north-east and north-west, which count only where both sides beside them are wild."""
    sides = [(16, 1 | 2), (32, 2 | 4), (64, 4 | 8), (128, 8 | 1)]
    return [m for m in range(256) if all(not m & corner or m & both == both for corner, both in sides)]


def cover(mask):
    """How far into the wild ground each pixel of a tile lies: 1 in the middle, 0 at a grassy side."""
    bit = lambda b: 1. if mask & b else 0.
    grid = np.array([[bit(16), bit(2), bit(32)], [bit(1), 1, bit(4)], [bit(128), bit(8), bit(64)]])
    at = (np.arange(TILE) + .5) / TILE * 2
    low, part = at.astype(int), at % 1
    rows = grid[low] * (1 - part)[:, None] + grid[low + 1] * part[:, None]
    return rows[:, low] * (1 - part) + rows[:, low + 1] * part


def sheet(name, pattern, rng, fade, reach=False):
    """pattern: colours of the wild ground, row 0 to the south. fade: how wide the edge is."""
    grass = np.asarray(Image.open(os.path.join(OUT, 'grass.png')).convert('RGB'), float)[::-1]
    grass = np.tile(grass, (SPAN, SPAN, 1))
    wander = .14 + .7 * rough(rng, 12)
    grain = rng.uniform(-.5, .5, (SIDE, SIDE)) * fade
    picture = np.tile(grass[:TILE, :TILE], (ACROSS, ACROSS, 1))
    # With reach, the picture's alpha says how far into the wild ground each pixel lies.
    alpha = np.zeros(picture.shape[:2])
    number = 0
    for mask in outlines():
        inside = cover(mask)
        for y in range(SPAN):
            for x in range(SPAN):
                part = np.s_[y * TILE:(y + 1) * TILE, x * TILE:(x + 1) * TILE]
                wild = np.clip((inside - wander[part] + grain[part]) / fade + .5, 0, 1)
                # Three steps and no more, to sit with pixel art.
                wild = (np.round(wild * 2) / 2)[..., None]
                row, column = divmod(number, ACROSS)
                picture[row * TILE:(row + 1) * TILE, column * TILE:(column + 1) * TILE] = grass[part] * (1 - wild) + pattern[part] * wild
                alpha[row * TILE:(row + 1) * TILE, column * TILE:(column + 1) * TILE] = inside
                number += 1
    image = Image.fromarray(np.clip(picture[::-1], 0, 255).astype('uint8'))
    image = image.quantize(128, dither=Image.Dither.NONE).convert('RGBA')
    if reach:
        image.putalpha(Image.fromarray(np.round(np.clip(alpha[::-1], 0, 1) * 255).astype('uint8')))
    image.save(os.path.join(OUT, name + '.png'), optimize=True)
    print(name, 'average', [round(v / 255, 3) for v in pattern.mean((0, 1))])


def paint(ground, where, colour, strength=1.):
    ground[where] = ground[where] * (1 - strength) + np.array(colour, float) * strength


def grassy():
    grass = np.asarray(Image.open(os.path.join(OUT, 'grass.png')).convert('RGB'), float)[::-1]
    return np.tile(grass, (SPAN, SPAN, 1)).copy()


def crag():
    """Bare rock in broken slabs, lit from the north-west, with grass in some of the hollows."""
    rng = np.random.default_rng(31)
    count = 330
    px, py = rng.random(count) * SIDE, rng.random(count) * SIDE
    tone = np.array([(122, 118, 112), (110, 106, 102), (134, 130, 122), (98, 95, 94), (116, 110, 98)], float)[rng.integers(0, 5, count)]
    y, x = np.mgrid[0:SIDE, 0:SIDE]
    bend = (noise(rng, 16) - .5) * 9
    wrap = lambda d: (d + SIDE / 2) % SIDE - SIDE / 2
    # Slabs are longer one way than the other.
    dx, dy = wrap(x[..., None] + bend[..., None] - px), wrap(y[..., None] - bend[..., None] - py)
    far = np.hypot((dx + dy) * .58, (dx - dy) * .86)
    order = far.argsort(-1)
    first, second = order[..., 0], order[..., 1]
    near = np.take_along_axis(far, order[..., :2], -1)
    ground = tone[first]
    own = lambda d: np.take_along_axis(d, first[..., None], -1)[..., 0]
    light = (own(dy) - own(dx)) * .022
    ground *= (1 + np.clip(np.round(light / .07) * .07, -.21, .21))[..., None]
    ground[near[..., 1] - near[..., 0] < .8] *= .72
    hollow = rough(rng, 16)
    paint(ground, hollow > .9, (74, 84, 40), .7)
    paint(ground, hollow > .95, (52, 82, 26), .8)
    ground *= rng.uniform(.94, 1.06, (SIDE, SIDE, 1))
    # Less stark against the grass.
    ground *= .93
    sheet('crag', ground, rng, .1)


def tufts(ground, rng, how_many, field):
    """Small clumps, each a few pixels with a shadow under it, thickest where the field is high."""
    y, x = np.nonzero(field > rng.uniform(0, 1, field.shape))
    picked = rng.choice(len(y), min(how_many, len(y)), replace=False)
    return list(zip(y[picked], x[picked]))


def dot(ground, y, x, colour, strength=1.):
    at = y % SIDE, x % SIDE
    ground[at] = ground[at] * (1 - strength) + np.array(colour, float) * strength


def bog():
    """Wet, mossy grass. The pools are not part of it: the game lays them on as it draws (BogPools.cs),
    and the alpha tells it how far into the bog each place is."""
    rng = np.random.default_rng(5)
    ground = grassy()
    # Gentle patches and small tufts only: strong dark and light read as humps and hollows.
    damp = rough(rng, 9)
    paint(ground, damp > .55, (78, 92, 30), .25)
    paint(ground, damp > .82, (112, 100, 40), .22)      # straw-coloured moss
    for y, x in tufts(ground, rng, 260, np.clip((rough(rng, 12) - .35) * 1.3, 0, 1)):
        dot(ground, y, x, (138, 132, 58), .7)
        dot(ground, y + 1, x, (168, 156, 80), .45)
    sheet('bog', ground, rng, .35, reach=True)


def reeds():
    """Three clumps of reeds side by side, each 16 by 24, for the upright planes in bogs."""
    rng = np.random.default_rng(8)
    picture = np.zeros((24, 48, 4), np.uint8)
    greens = [(96, 112, 44), (128, 134, 56), (156, 148, 72), (80, 100, 36)]
    for clump in range(3):
        left = clump * 16
        for blade in range(11):
            x = rng.uniform(3, 12)
            lean = (x - 7.5) * rng.uniform(.01, .05) + rng.uniform(-.08, .08)
            high = int(rng.uniform(9, 22) - abs(x - 7.5))
            colour = greens[rng.integers(len(greens))]
            for i in range(high):
                at = int(np.clip(round(x + lean * i + lean * i * i / 30), 0, 15)) + left
                shade = .6 + .5 * i / max(high, 1)
                picture[23 - i, at] = (*np.clip(np.array(colour) * shade, 0, 255), 255)
                if i < high * .35 and at + 1 < left + 16:
                    picture[23 - i, at + 1] = (*np.clip(np.array(colour) * shade * .85, 0, 255), 255)
        # Cattails stand over the leaves.
        for x in rng.choice([4, 7, 10], clump % 2 + 1, replace=False):
            top = int(rng.uniform(1, 5))
            for i in range(top, 23):
                picture[i, left + x] = (118, 116, 56, 255)
            for i in range(top + 2, top + 7):
                picture[i, left + x] = (128, 82, 40, 255)
                picture[i, left + x + 1] = (92, 58, 30, 255)
    Image.fromarray(picture).save(os.path.join(OUT, 'reeds.png'), optimize=True)


def heather():
    """Three low clumps of heather side by side, each 16 by 12, for the upright planes on heaths."""
    rng = np.random.default_rng(21)
    picture = np.zeros((12, 48, 4), np.uint8)
    for clump in range(3):
        left = clump * 16
        for stalk in range(16):
            x = rng.uniform(2, 13)
            high = int(rng.uniform(6, 12) - abs(x - 7.5) * .5)
            lean = (x - 7.5) * rng.uniform(.04, .12)
            bloom = rng.random() < (.75, .6, .25)[clump]
            for i in range(high):
                at = int(np.clip(round(x + lean * i), 0, 15)) + left
                if bloom and i >= high * .45:
                    colour = (150, 96, 136) if rng.random() < .65 else (178, 126, 164)
                else:
                    colour = (56, 78, 34) if i < high * .35 else (88, 106, 46)
                picture[11 - i, at] = (*colour, 255)
                if i < high * .4 and at + 1 < left + 16:
                    picture[11 - i, at + 1] = (50, 70, 30, 255)
    Image.fromarray(picture).save(os.path.join(OUT, 'heather.png'), optimize=True)


def heath():
    """Loose clumps of heather on the grass as it is, some of them in bloom."""
    rng = np.random.default_rng(12)
    ground = grassy()
    sweep = rough(rng, 10)
    for y, x in tufts(ground, rng, 950, np.clip((sweep - .25) * 1.4, 0, 1)):
        bloom = rng.random() < .6
        low, high = ((92, 66, 82), (128, 90, 116)) if bloom else ((50, 70, 30), (78, 96, 40))
        for dy, dx in ((0, 0), (0, 1), (1, 0), (1, 1), (0, -1), (-1, 0)):
            if rng.random() < .75:
                dot(ground, y + dy, x + dx, low, .85)
        dot(ground, y + 1, x, high)
        dot(ground, y - 1, x + 1, (28, 52, 16), .55)
    sheet('heath', ground, rng, .6)


if __name__ == '__main__':
    crag()
    bog()
    reeds()
    heather()
    heath()
