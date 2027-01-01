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


def sheet(name, pattern, rng, fade):
    """pattern: colours of the wild ground, row 0 to the south. fade: how wide the edge is."""
    grass = np.asarray(Image.open(os.path.join(OUT, 'grass.png')).convert('RGB'), float)[::-1]
    grass = np.tile(grass, (SPAN, SPAN, 1))
    wander = .14 + .7 * rough(rng, 12)
    grain = rng.uniform(-.5, .5, (SIDE, SIDE)) * fade
    picture = np.tile(grass[:TILE, :TILE], (ACROSS, ACROSS, 1))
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
                number += 1
    image = Image.fromarray(np.clip(picture[::-1], 0, 255).astype('uint8'))
    image = image.quantize(128, dither=Image.Dither.NONE).convert('RGBA')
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


def bog():
    """Brown sedge, paler hummocks of moss, and a few dark pools."""
    rng = np.random.default_rng(5)
    ground = grassy()
    paint(ground, np.s_[:], (84, 76, 38), .7)
    moss, pools = rough(rng, 11), rough(rng, 13)
    paint(ground, moss > .6, (98, 104, 48), .55)
    paint(ground, moss > .82, (116, 118, 58), .5)
    paint(ground, moss < .2, (70, 56, 32), .5)
    # A dark wet rim round each pool, and light from the sky on its northern side.
    paint(ground, pools > .9, (52, 50, 30), .7)
    water = pools > .93
    paint(ground, water, (34, 48, 58), .95)
    paint(ground, water & ~np.roll(water, -1, 0), (66, 86, 96), .8)
    ground *= rng.uniform(.92, 1.08, (SIDE, SIDE, 1))
    sheet('bog', ground, rng, .3)


def heath():
    """Grass with low dark tufts of heather, and here and there some of them in bloom."""
    rng = np.random.default_rng(12)
    ground = grassy()
    paint(ground, np.s_[:], (78, 80, 40), .35)
    sweep, tuft = rough(rng, 8), rough(rng, 32)
    heather = sweep * .35 + tuft * .65
    paint(ground, heather > .55, (62, 66, 38), .65)
    paint(ground, heather > .68, (82, 66, 54), .6)
    paint(ground, heather > .77, (104, 76, 92), .55)
    # Each tuft lies in its own small shadow.
    low = np.roll(tuft, (1, -1), (0, 1)) - tuft
    ground *= (1 - np.clip(low * 1.3, -.1, .15))[..., None]
    ground *= rng.uniform(.95, 1.05, (SIDE, SIDE, 1))
    sheet('heath', ground, rng, .3)


if __name__ == '__main__':
    crag()
    bog()
    heath()
