"""The cargo waiting at stations and industries, and the people waiting at stops.

Each model is one heap, stack or figure, about 6 pixels across, standing on the ground at its
own middle. The game sets several side by side as more waits. Their colours are those of the
loads in vehicles.py, so a pile looks like what will be carried. +x is along the road or track
beside it.
"""
import math, random
from kit import Model, paint

PILE = 400000                              # as in WorldView.Piles.cs
(COAL, IRON_ORE, GRAIN, WOOD, STEEL, OIL, GOODS, MAIL, LIVESTOCK, VALUABLES,
 PERSON, ANOTHER_PERSON, A_THIRD_PERSON) = range(PILE, PILE + 13)

COAL_PAINT = paint('speckle', '#101010', '#202020', '#181818', '#303030', '#404040')
ORE_PAINT = paint('speckle', '#7c3418', '#642810', '#944824', '#541c0c')
SACK = paint('speckle', '#d8a830', '#c49428', '#e8bc44')
PALLET = paint('planks', '#785818', '#886820', '#6c4c10', '#947428')
CRATE = paint('planks', '#d8b888', '#c8a470', '#e0c498')
BARK = paint('bark', '#603c08', '#4c2c04', '#784c18', '#583410')
CUT = paint('speckle', '#c49c5c', '#b88c4c', '#d0ac70')
SKIN, DARK, IRON = '#d09870', '#181410', '#303030'


def pallet(m, half=3.1):
    m.box(-half, half, -half, half, 0, .7, PALLET)


def heap(what, seed):
    """A ragged cone of something loose."""
    m, rnd, n = Model(), random.Random(seed), 9
    ring = lambda r, z: [(r * math.cos(2 * math.pi * i / n) * rnd.uniform(.85, 1.1),
                          r * math.sin(2 * math.pi * i / n) * rnd.uniform(.85, 1.1), z * rnd.uniform(.85, 1.15)) for i in range(n)]
    foot, waist, top = ring(3.3, .05), ring(2, 2.1), (rnd.uniform(-.4, .4), rnd.uniform(-.4, .4), 3.8)
    foot = [(x, y, .05) for x, y, _ in foot]
    for i in range(n):
        j = (i + 1) % n
        out = (foot[i][0], foot[i][1], 2)
        m.face([foot[i], foot[j], waist[j]], what, out)
        m.face([foot[i], waist[j], waist[i]], what, out)
        m.face([waist[i], waist[j], top], what, out)
    return m


def sack(m, x, y, z, colour, tie):
    m.solid([(x - 1.2, y - .9, z), (x + 1.2, y - .9, z), (x + 1.2, y + .9, z), (x - 1.2, y + .9, z)],
            [(x - .9, y - .6, z + 1.8), (x + .9, y - .6, z + 1.8), (x + .9, y + .6, z + 1.8), (x - .9, y + .6, z + 1.8)],
            colour, colour)
    m.box(x - .35, x + .35, y - .35, y + .35, z + 1.8, z + 2.3, tie)


def sacks(colour, tie):
    m = Model()
    pallet(m)
    for x, y in ((-1.5, -1.4), (1.5, -1.4), (-1.5, 1.4), (1.5, 1.4)):
        sack(m, x, y, .7, colour, tie)
    sack(m, -.2, 0, 2.6, colour, tie)
    return m


def logs():
    m, r = Model(), .95
    for row, count in enumerate((3, 2, 1)):
        for i in range(count):
            m.tube('x', ((i - (count - 1) / 2) * 2 * r, r + row * r * 1.7), -3.3, 3.3 - row * .3, r, BARK, 8, cap=CUT)
    return m


def steel():
    m = Model()
    for x in (-2, 2):
        m.box(x - .35, x + .35, -3, 3, 0, .5, IRON)
    for row, count in enumerate((4, 3)):
        for i in range(count):
            y = (i - (count - 1) / 2) * 1.45
            m.box(-3.3 + .4 * row, 3.3 - .4 * row, y - .6, y + .6, .5 + row * 1.15, 1.55 + row * 1.15,
                  '#7c5834' if (row + i) % 2 else '#8c94a0')
    return m


def barrels():
    m = Model()
    for x, y, z in ((-1.5, -1.5, 0), (1.5, -1.5, 0), (-1.5, 1.5, 0), (1.5, 1.5, 0), (0, 0, 3.2)):
        m.tube('z', (x, y), z, z + 3.2, 1.35, '#3c4450', 9, cap='#6c7484')
        m.tube('z', (x, y), z + 1.3, z + 1.9, 1.45, '#a83018', 9)
    return m


def crates():
    m = Model()
    pallet(m)
    for x, y, z, a in ((-1.5, -1.3, .7, 2.7), (1.5, -1.2, .7, 2.5), (-1.3, 1.6, .7, 2.4), (1.5, 1.5, .7, 2.6), (0, -.2, 3.4, 2.5)):
        m.box(x - a / 2, x + a / 2, y - a / 2, y + a / 2, z, z + a, CRATE, '#e0c498')
    return m


def animals():
    """A sheep and a cow behind a low fence."""
    m = Model()
    for x, y, colour, head, long in ((-.6, -1.4, '#e8e4d8', '#282020', 2.8), (.5, 1.4, '#7c4420', '#e8e4d8', 3.6)):
        for dx in (-long / 2 + .5, long / 2 - .5):
            for dy in (-.55, .55):
                m.box(x + dx - .22, x + dx + .22, y + dy - .22, y + dy + .22, 0, 1.3, DARK)
        m.box(x - long / 2, x + long / 2, y - .9, y + .9, 1.3, 3, colour)
        m.box(x + long / 2 - .2, x + long / 2 + 1.1, y - .55, y + .55, 2.4, 3.7, head)
    for x in (-3.4, 3.4):
        for y in (-3, 0, 3):
            m.box(x - .2, x + .2, y - .2, y + .2, 0, 2.2, '#4c3018')
        m.box(x - .1, x + .1, -3, 3, 1.6, 1.9, '#68502c')
    return m


def chests():
    m = Model()
    for x, y, z in ((-1.5, -.9, 0), (1.6, .4, 0), (-.1, 0, 2)):
        m.box(x - 1.3, x + 1.3, y - .9, y + .9, z, z + 1.5, '#404858', '#585c6c')
        m.box(x - 1.3, x + 1.3, y - .75, y + .75, z + 1.5, z + 2, '#585c6c', '#747480')
        for dx in (-.85, .85):
            m.box(x + dx - .18, x + dx + .18, y - .98, y + .98, z, z + 2.05, '#e8b820')
    return m


def person(coat, legs, hair):
    m = Model()
    for y in (-.4, .4):
        m.box(-.35, .35, y - .28, y + .28, 0, 2, legs)
    m.box(-.55, .55, -.85, .85, 2, 4.2, coat)
    m.box(-.5, .5, -.5, .5, 4.2, 5.2, SKIN, hair)
    m.box(-.55, .55, -.55, .55, 5.1, 5.5, hair)
    return m


MODELS = {
    COAL: lambda: heap(COAL_PAINT, 1), IRON_ORE: lambda: heap(ORE_PAINT, 4), GRAIN: lambda: sacks(SACK, '#8c6c20'),
    WOOD: logs, STEEL: steel, OIL: barrels, GOODS: crates, MAIL: lambda: sacks('#c8c4b0', '#a83018'),
    LIVESTOCK: animals, VALUABLES: chests,
    PERSON: lambda: person('#a83018', '#282828', '#402408'),
    ANOTHER_PERSON: lambda: person('#3c7430', '#4c3018', '#181410'),
    A_THIRD_PERSON: lambda: person('#c8a020', '#404858', '#784c18'),
}
