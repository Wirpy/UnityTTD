"""The company headquarters in its five sizes, each after the four OpenGFX sprites it is made of.

They cover two tiles by two, with coordinates from the north corner as for the houses: x runs to the
lower left of OpenTTD's screen and y to the lower right, both up to 2 * TILE.
"""
from buildings import DOOR, GLASS, GRAVEL, House, ORANGE, RED, SLATE, rows
from industries import DIRT
from kit import Model, TILE, paint, up
from transport import ASPHALT, PAVING

TINY, SMALL, MEDIUM, LARGE, HUGE = range(2603, 2608)              # 2603 + size, as the game counts them
_AT = ((0, 0), (32, 16), (-32, 16), (0, 32))
SPRITES = {number: [(ground, walls, *at) for (ground, walls), at in zip(parts, _AT)] for number, parts in {
    TINY: ((2603, 0), (2604, 0), (2605, 0), (2606, 0)), SMALL: ((2607, 0), (2608, 0), (2609, 0), (2610, 0)),
    MEDIUM: ((2611, 2612), (2613, 2614), (2615, 0), (2617, 0)), LARGE: ((2618, 2619), (2620, 2621), (2622, 2623), (2624, 0)),
    HUGE: ((2625, 2626), (2627, 2628), (2629, 2630), (2631, 2632))}.items()}

BLUE = paint('speckle', '#14347c', '#1c448c', '#285ca4', '#1c448c')
TILES = paint('tiles', '#14347c', '#1c448c', '#285ca4', '#1c448c')
FLOWERS = paint('leaf', '#40700c', '#205004', '#548414', '#40700c', '#68981c', '#c83868')
STONE = paint('speckle', '#a8a8a8', '#b4b4b4', '#9c9c9c', '#b0b0b0')
LIGHT, BRICK_CAP, WALL = '#dcdcdc', '#b46c58', paint('brick', '#94583a', '#8c4c38', '#a05c44', '#803c2c')


def ground(m, a0, a1, b0, b1, colour, z=.3):
    m.face([(a * TILE, b * TILE, z) for a, b in ((a0, b0), (a1, b0), (a1, b1), (a0, b1))], colour, (0, 0, 1))


def fence(m, a0, b0, a1, b1):
    """White rails from one point to another, along x or y."""
    x0, x1, y0, y1 = a0 * TILE, a1 * TILE, b0 * TILE, b1 * TILE
    n = max(1, round(max(abs(x1 - x0), abs(y1 - y0)) / 6))
    for i in range(1, n) if a0 != a1 else range(n + 1):
        x, y = x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n
        m.box(x - .35, x + .35, y - .35, y + .35, 0, 4.6, LIGHT)
    if a0 != a1:                                                  # the corner posts belong to the other rails
        x0, x1 = min(x0, x1) + .4, max(x0, x1) - .4
    for z in (1.6, 3.4):
        m.box(min(x0, x1) - .2, max(x0, x1) + .2, min(y0, y1) - .2, max(y0, y1) + .2, z, z + .6, LIGHT, base=LIGHT)


def wall(m, a0, b0, a1, b1, height, what, cap, half=1):
    x0, x1 = sorted((a0 * TILE, a1 * TILE))
    y0, y1 = sorted((b0 * TILE, b1 * TILE))
    if a0 != a1:                                                  # a hair smaller, so that corners don't flicker
        half, height = half - .06, height - .06
    m.box(x0 - half, x1 + half, y0 - half, y1 + half, 0, height, what, cap)


def post(m, a, b, height, what, cap):
    x, y = a * TILE, b * TILE
    m.box(x - 1.6, x + 1.6, y - 1.6, y + 1.6, 0, height, what, cap)


def flag(m, a, b, height=26):
    x, y = a * TILE, b * TILE
    m.tube('z', (x, y), 0, height, .4, '#a8a8a8', 6, .3)
    m.box(x - 1, x + 1, y - 1, y + 1, 0, 1, STONE)
    for look in (1, -1):
        m.face([(x, y + .3, height - 5), (x, y + 6, height - 4.4), (x, y + 6, height - 1), (x, y + .3, height - .6)], '#285ca4', (look, 0, 0))


def bed(m, a0, a1, b0, b1, edge):
    m.box(a0 * TILE, a1 * TILE, b0 * TILE, b1 * TILE, 0, 1.2, edge)
    m.box(a0 * TILE + 1, a1 * TILE - 1, b0 * TILE + 1, b1 * TILE - 1, 1, 2, FLOWERS)


def parking(m, places, b0, b1, z=.6):
    for a in places:
        x = a * TILE
        m.face([(x - .4, b0 * TILE, z), (x + .4, b0 * TILE, z), (x + .4, b1 * TILE, z), (x - .4, b1 * TILE, z)], LIGHT, (0, 0, 1))


def hut(m):
    """The brick hut that a company starts out in."""
    house = House(m, (.4, 1.08), (.84, 1.18), 7, RED, ORANGE)
    house.windows((2, 5), [1.8], 2.8, 3.2, skip=[(1, 0)])
    house.band(0, .7, .25, '#5c2c20')
    house.gable(4.6, 'x', TILES)
    u = house.length('right') * .3
    house.slab('right', u - 1.5, u + 1.5, 0, 5, .2, DOOR)
    ground(m, .34, 1.14, .78, 1.24, PAVING, .4)
    ground(m, .55, .67, 1.24, 2, PAVING, .4)


def tiny():
    m = Model()
    ground(m, .3, 1.7, .3, 1.7, DIRT)
    hut(m)
    return m


def small():
    m = tiny()
    shed = House(m, (1.16, 1.7), (.3, .6), 6, RED, ORANGE)
    shed.windows((1, 2), [1.4], 2.6, 2.8)
    shed.gable(4, 'x', SLATE)
    for line in ((.15, .15, 1.85, .15), (1.85, .15, 1.85, 1.75), (1.85, 1.75, .8, 1.75), (.15, .15, .15, 1.75), (.15, 1.75, .42, 1.75)):
        fence(m, *line)
    return m


def medium():
    m = Model()
    ground(m, 0, 2, 0, 2, PAVING)
    ground(m, 1.05, 1.93, 1.05, 1.93, DIRT, .6)
    ground(m, .1, .8, 1.15, 1.95, ASPHALT, .6)
    for a, b, h in (((.15, .55), (.15, .98), 10), ((.55, .98), (.15, .55), 10)):
        block = House(m, a, b, h, RED, ORANGE)
        block.windows((5, 3) if a[0] < .2 else (3, 3), [3], 3, 4.2)
        block.band(0, .8, .3, '#5c2c20')
        block.flat_roof(BLUE, ORANGE, 1.4)
    m.box(.98 * TILE - .2, .98 * TILE + .4, .28 * TILE, .4 * TILE, 0, 7, DOOR)
    for b0, b1 in ((.12, .42), (.42, .72)):
        shed = House(m, (1.25, 1.8), (b0, b1), 5, RED, '#5c2c20')
        shed.windows((1, 3), [1.2], 2.4, 2.4)
        shed.gable(3.6, 'x', SLATE)
    for line in ((1.97, .03, 1.97, 1.97), (1.97, 1.97, .95, 1.97), (.03, 1.1, .03, 1.97), (.03, 1.97, .2, 1.97)):
        wall(m, *line, 2.6, WALL, BRICK_CAP)
    flag(m, 1.2, 1.18)
    return m


def large():
    m = Model()
    ground(m, 0, 2, 0, 2, PAVING)
    ground(m, 1.15, 1.95, .95, 1.95, ASPHALT, .5)
    house = House(m, (.2, 1.02), (.3, 1.18), 23, RED, ORANGE)
    house.windows((9, 8), rows(2, 7.2, 3), 2.4, 4.6, split=False)
    house.piers((9, 8), 0, 21.6, ORANGE, .7, .3)
    for z in (7.4, 14.6, 21.4):
        house.band(z, .9, .5)
    house.flat_roof(BLUE, ORANGE, 2)
    for side in ('left', 'right'):
        middle = house.length(side) / 2
        house.slab(side, middle - 3, middle + 3, 0, 5.8, .5, GLASS)
        house.slab(side, middle - 4, middle + 4, 5.8, 6.8, 3, '#1c448c')
    top = House(m, (.48, .74), (.6, .88), 3, RED, ORANGE, 23)
    top.flat_roof(BLUE, ORANGE, .8)
    bed(m, 1.38, 1.72, .3, .62, WALL)
    parking(m, [1.24 + .16 * i for i in range(5)], 1.02, 1.3)
    parking(m, [1.24 + .16 * i for i in range(5)], 1.62, 1.9)
    for line in ((.03, .03, 1.97, .03), (1.97, .03, 1.97, 1.97), (1.97, 1.97, 1.72, 1.97), (1.05, 1.97, .03, 1.97), (.03, .03, .03, 1.97)):
        wall(m, *line, 4.4, WALL, BRICK_CAP, 1.2)
    for a in (1.72, 1.05):
        post(m, a, 1.97, 7, WALL, BRICK_CAP)
    flag(m, 1.12, 1.45, 30)
    flag(m, .5, 1.55, 30)
    return m


def statue(m, a, b):
    """The founder, on a stepped stone foot."""
    x, y = a * TILE, b * TILE
    green = '#7c9c8c'
    for half, z0, z1 in ((4.4, 0, 1.4), (3.4, 1.4, 2.8), (2.2, 2.8, 8), (2.8, 8, 9)):
        m.box(x - half, x + half, y - half, y + half, z0, z1, STONE, LIGHT)
    for s in (1, -1):
        m.box(x - .6, x + .6, y + s * .2, y + s * 1.1, 9, 12.4, green)
    m.box(x - .8, x + .8, y - 1.3, y + 1.3, 12.4, 16, '#285ca4')
    m.box(x - .6, x + .6, y - .6, y + .6, 16, 17.6, green)
    m.box(x - .4, x + .4, y + 1.3, y + 2, 14.6, 19, '#285ca4')


def huge():
    m = Model()
    ground(m, 0, 2, 0, 2, PAVING)
    ground(m, 1.5, 1.96, .06, 1.3, ASPHALT, .5)
    a, b = (.42, 1.42), (.12, .92)
    house = House(m, a, b, 55, RED, ORANGE, plinth=(7, GRAVEL))
    house.windows((5, 6), rows(8.6, 6.6, 7), 4.2, 3.8, split=False)
    house.piers((5, 6), 0, 57.5, '#1c448c', 1.4, .9)
    for side in ('left', 'right'):
        long = house.length(side)
        house.panel(side, long * .34, long * .66, 0, 6, GLASS, .3)
        house.slab(side, long * .3, long * .7, 6, 7, 3.4, '#285ca4')
    house.flat_roof(BLUE, ORANGE, 1.6)
    bed(m, .55, .85, 1.45, 1.8, STONE)
    bed(m, 1.45, 1.75, 1.6, 1.85, STONE)
    statue(m, 1.66, 1.42)
    parking(m, [1.58 + .1 * i for i in range(4)], .1, .5)
    parking(m, [1.58 + .1 * i for i in range(4)], .8, 1.2)
    for line in ((.03, .03, 1.97, .03), (1.97, 1.3, 1.97, 1.97), (1.97, 1.97, 1.1, 1.97), (.7, 1.97, .03, 1.97), (.03, .03, .03, 1.97)):
        wall(m, *line, 4, STONE, LIGHT, 1.1)
    for a, b in ((1.97, 1.3), (1.97, 1.97), (1.1, 1.97), (.7, 1.97), (.03, 1.97), (1.97, .03)):
        post(m, a, b, 7, STONE, LIGHT)
    flag(m, 1, 1.45, 34)
    return m


MODELS = {TINY: tiny, SMALL: small, MEDIUM: medium, LARGE: large, HUGE: huge}
