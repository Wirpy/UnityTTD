"""Building sites, and the town's special buildings, each after its OpenGFX sprite.

The church and theatre stand on one tile. The hotel covers two, running towards the lower
right, and the stadium and shopping mall cover four: the first tile and those lower right,
upper right and up from it.
"""
import math
from kit import Model, TILE, cross, paint, shade, up
from buildings import (House, rows, RED, RUST, STONE, CONCRETE, WHITE, SLATE, GRAVEL, PALE, ORANGE, LIGHT, GREY, GLASS,
                       DOOR, SOOT, SIDES)

LAWN = paint('speckle', '#3c5c20', '#345418', '#446424', '#3c5c20')
PITCH = paint('speckle', '#1c4418', '#183c14', '#204c1c', '#1c4418')
CROWD = paint('speckle', '#a0a0a0', '#c04040', '#4060a8', '#d0c060', '#58a058', '#e0e0e0', '#303030')
EARTH = paint('speckle', '#585048', '#4c4440', '#645c50', '#585048')
BRICK = paint('brick', '#a86444', '#985838', '#b87050', '#a86444', '#88482c', '#bc7450')
ROOFLIGHT = paint('glass', '#404468', '#5c5c84', '#70749c', '#8c90b4')


def fence(m, x0, x1, y0, y1, colour, h=2.4, step=2.6):
    """Palings round a plot, with a rail."""
    for a, b, fixed, along in ((x0, x1, y0, 'x'), (x0, x1, y1, 'x'), (y0, y1, x0, 'y'), (y0, y1, x1, 'y')):
        for i in range(int((b - a) / step) + 1):
            u = a + i * step
            x, y = (u, fixed) if along == 'x' else (fixed, u)
            m.box(x - .3, x + .3, y - .3, y + .3, 0, up(h), colour)
        x, y, w, d = (a, fixed - .15, b - a, .3) if along == 'x' else (fixed - .15, a, .3, b - a)
        m.box(x, x + w, y, y + d, up(h * .6), up(h * .6 + .4), colour, base=colour)


# ---- building sites

def footings():
    """1421: the ground dug over and the first courses laid."""
    m = Model()
    x0, x1, y0, y1 = (v * TILE for v in (.1, .9, .1, .9))
    m.box(x0, x1, y0, y1, 0, .5, EARTH)
    middle = y0 + (y1 - y0) * .55
    for a, b, wall in ((y0, middle, RED), (middle, y1, STONE)):
        for i in (x0 + 2, x1 - 2):
            m.box(i - .8, i + .8, a + 1.5, b - .5, 0, up(3.5), wall)
        for j in (a + 1.5, b - 1.5):
            m.box(x0 + 2, x1 - 2, j - .8, j + .8, 0, up(2.5), wall)
    for i in range(4):
        x = x0 + 4 + i * (x1 - x0 - 8) / 3
        m.box(x - .4, x + .4, y1 - 2.4, y1 - 1.6, 0, up(8), '#606060')
    return m


def shell():
    """1422: bare walls up, with holes for the windows, and scaffolding along one side."""
    m = Model()
    x0, x1, y0, y1 = (v * TILE for v in (.18, .82, .18, .82))
    m.box(x0 - 2, x1 + 2, y0 - 2, y1 + 2, 0, .5, EARTH)
    for side in range(4):
        along_x = side % 2 == 0
        fixed = (y0, x1, y1, x0)[side]
        a, b = (x0, x1) if along_x else (y0, y1)

        def box(u0, u1, z0, z1, colour, d=.7):
            if along_x:
                m.box(u0, u1, fixed - d, fixed + d, up(z0), up(z1), colour, base=colour)
            else:
                m.box(fixed - d, fixed + d, u0, u1, up(z0), up(z1), colour, base=colour)
        for i in range(5):                                        # uprights between the openings
            u = a + (b - a - 2) * i / 4
            box(u, u + 2, 0, 19 if i in (0, 4) else 17, RED)
        for z in (0, 6, 12):
            box(a, b, z, z + 2, RED, .55)
    pole = '#8c8c8c'
    for i in range(6):
        x = x0 + (x1 - x0) * i / 5
        m.box(x - .3, x + .3, y1 + 2.4, y1 + 3, 0, up(22), pole)
    for z in (6.5, 13, 19.5):
        m.box(x0 - .5, x1 + .5, y1 + .8, y1 + 3.2, up(z), up(z + .6), '#a08050', base='#806038')
    return m


# ---- one tile

def church():
    """1436 on the graveyard of 1437: three gabled wings and a tower with a steeple."""
    m = Model()
    # No ground of its own: the game's grass lies under the churchyard as it does around it.
    m.box(TILE * .45, TILE - .5, TILE * .4, TILE * .56, 0, .2, SOOT)
    fence(m, 1, TILE - 1, 1, TILE - 1, '#6c3814')
    for x, y in ((.12, .2), (.12, .34), (.82, .12), (.82, .24), (.9, .75), (.78, .88), (.66, .88), (.14, .84)):
        m.box(x * TILE - .5, x * TILE + .5, y * TILE - 1.1, y * TILE + 1.1, 0, up(3.2), GREY)
    nave = House(m, (.24, .44), (.14, .8), 13, BRICK, ORANGE)
    nave.gable(8, 'y', SLATE, .6)
    nave.windows((4, 1), [4], 2.2, 5, sides=('left', 'back right'), split=False)
    cross = House(m, (.4, .72), (.4, .6), 11, BRICK, ORANGE)
    cross.gable(7, 'x', SLATE, .6)
    cross.windows((1, 1), [3.5], 3, 5, sides=('right', 'back left'), split=False)
    cross.slab('left', cross.length('left') / 2 - 1.4, cross.length('left') / 2 + 1.4, 0, 6, .3, DOOR)
    tower = House(m, (.26, .46), (.62, .82), 27, BRICK, ORANGE)
    tower.windows((1, 1), [19], 2.6, 5, split=False)
    tower.band(26, 1, .5)
    x0, x1, y0, y1, z = tower.x0 - .6, tower.x1 + .6, tower.y0 - .6, tower.y1 + .6, up(27)
    tip = ((x0 + x1) / 2, (y0 + y1) / 2, up(46))
    ring = [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)]
    for i in range(4):
        m.face([ring[i], ring[(i + 1) % 4], tip], SLATE)
    m.box(tip[0] - .25, tip[0] + .25, tip[1] - .25, tip[1] + .25, tip[2] - 1, tip[2] + up(4), GREY)
    m.box(tip[0] - .25, tip[0] + .25, tip[1] - 1.2, tip[1] + 1.2, tip[2] + up(2), tip[2] + up(2.6), GREY, base=GREY)
    return m


def theatre():
    """1553: a red hall with a set-back top, and a marquee set with lights round its front."""
    m = Model()
    hall = House(m, (.06, .84), (.06, .94), 25, RED, ORANGE)
    hall.windows((1, 3), [16], 2.6, 4, sides=('right', 'back left'))
    hall.flat_roof(GRAVEL)
    top = House(m, (.08, .6), (.12, .88), 12, RED, ORANGE, base=25)
    top.windows((4, 2), [28], 2.6, 4)
    top.flat_roof(GRAVEL)
    for side, u0, u1 in (('left', 0, 1), ('right', .45, 1)):
        long = hall.length(side)
        a, b = long * u0, long * u1
        hall.slab(side, a, b, 8, 12.5, 3, WHITE, SOOT)
        hall.panel(side, a, b, 8, 9, SOOT, 3.1)
        u = a + 1.5
        while u < b - 1:
            hall.panel(side, u, u + 1, 9.8, 11.2, '#f8e800', 3.2)
            u += 3.4
        hall.panel(side, a + 1, b - 1, 0, 7, SOOT, .1)
    long = hall.length('left')
    for u in (.2, .42, .64, .86):
        hall.panel('left', long * u - 2, long * u + 2, 0, 6, GLASS, .2)
    hall.slab('left', long * .7, long * .78, 13, 30, 1.6, WHITE)
    for z in rows(15, 3.5, 4):
        hall.panel('left', long * .72, long * .76, z, z + 1.4, '#f8e800', 1.7)
    hall.slab('right', hall.length('right') * .2, hall.length('right') * .34, 0, 7, .3, DOOR)
    return m


# ---- two tiles

def hotel():
    """1450 and 1453: two brick and stone towers, a low wing with a pool between, and flags."""
    m = Model()
    m.box(.5, TILE - .5, .5, 2 * TILE - .5, 0, .4, CONCRETE)
    tower = House(m, (.06, .76), (.08, .86), 40, BRICK, GREY)
    tower.windows((5, 5), rows(3, 7.4, 5), 3, 4)
    tower.piers((5, 5), 0, 40, GREY, 1, .5)
    tower.flat_roof(PALE)
    top = House(m, (.44, .7), (.42, .8), 9, BRICK, GREY, base=40)
    top.windows((2, 2), [42.5], 3, 4)
    top.flat_roof(GRAVEL)
    low = House(m, (.06, .6), (.86, 1.45), 15, BRICK, GREY)
    low.windows((3, 3), rows(3, 6, 2), 3, 3.4, sides=('left', 'back right'))
    low.flat_roof(PALE)
    z = low.z1
    m.box(TILE * .12, TILE * .48, TILE * .95, TILE * 1.36, z, z + 1.2, WHITE)
    m.box(TILE * .15, TILE * .45, TILE * .98, TILE * 1.33, z + .4, z + 1.35, '#305c98')
    far = House(m, (.06, .76), (1.45, 1.9), 40, BRICK, GREY)
    far.windows((3, 5), rows(3, 7.4, 5), 3, 4)
    far.piers((3, 5), 0, 40, GREY, 1, .5)
    far.flat_roof(PALE)
    for y in (.3, .55, .8, 1.05):
        x, y = TILE * .9, TILE * y
        m.box(x - .35, x + .35, y - .35, y + .35, 0, up(17), GREY)
        m.box(x - .2, x + .2, y + .35, y + 5, up(12.5), up(16.5), '#2050b0', base='#2050b0')
    low.slab('left', low.length('left') * .3, low.length('left') * .7, 6.5, 7.5, 5, SOOT)
    low.panel('left', low.length('left') * .36, low.length('left') * .64, 0, 6, GLASS, .3)
    return m


# ---- four tiles: x from -TILE to TILE

def stand(m, along, at, inward, a, b, high):
    """Terraces facing the pitch, with a brick back. `at`: the outer edge; along: its axis."""
    deep, low = 11, 2.5

    def point(u, d, z):
        v = at + inward * d
        return (u, v, up(z)) if along == 'x' else (v, u, up(z))
    into = (0, inward, .7) if along == 'x' else (inward, 0, .7)
    back = (0, -inward, 0) if along == 'x' else (-inward, 0, 0)
    m.face([point(a, 0, high), point(b, 0, high), point(b, deep, low), point(a, deep, low)], CROWD, into)
    m.face([point(a, 0, 0), point(b, 0, 0), point(b, 0, high), point(a, 0, high)], BRICK, back)
    m.face([point(a, deep, 0), point(b, deep, 0), point(b, deep, low), point(a, deep, low)], WHITE, (-back[0], -back[1], 0))
    end = (1, 0, 0) if along == 'x' else (0, 1, 0)
    for u, s in ((a, -1), (b, 1)):
        m.face([point(u, 0, 0), point(u, deep, 0), point(u, deep, low), point(u, 0, high)], BRICK, [s * v for v in end])
    for u0, u1 in ((a, b),):
        p, q = point(u0, -.4, high), point(u1, 1.2, high + 1.2)
        m.box(p[0], q[0], p[1], q[1], p[2], q[2], WHITE)
    for u in (a + (b - a) * k for k in (.2, .5, .8)):
        m.face([point(u - 2, -.15, 0), point(u + 2, -.15, 0), point(u + 2, -.15, 4), point(u - 2, -.15, 4)], SOOT, back)


def stadium():
    """1479 to 1486: a marked pitch with four stands of spectators."""
    m, t = Model(), TILE
    m.box(-t + .5, t - .5, .5, 2 * t - .5, 0, .5, PITCH)

    def line(x0, x1, y0, y1):
        m.face([(x0, y0, .7), (x1, y0, .7), (x1, y1, .7), (x0, y1, .7)], LIGHT, (0, 0, 1))
    x0, x1, y0, y1, w = -t + 16, t - 16, 16, 2 * t - 16, .7
    for a in ((x0, x1, y0, y0 + w), (x0, x1, y1 - w, y1), (x0, x0 + w, y0, y1), (x1 - w, x1, y0, y1),
              (x0, x1, t - w / 2, t + w / 2)):
        line(*a)
    for edge, s in ((y0, 1), (y1, -1)):                          # the goal areas and goals
        for half, deep in ((13, 12), (6, 5)):
            line(-half, half, edge + s * deep - w / 2, edge + s * deep + w / 2)
            for x in (-half, half):
                line(x - w / 2, x + w / 2, *sorted((edge, edge + s * deep)))
        for x in (-4, 4):
            m.box(x - .4, x + .4, edge - .4, edge + .4, 0, up(4), WHITE)
        m.box(-4.4, 4.4, edge - .4, edge + .4, up(4), up(4.6), WHITE, base=WHITE)
    for i in range(20):
        a, b = 2 * math.pi * i / 20, 2 * math.pi * (i + 1) / 20
        m.face([(r * math.cos(u), t + r * math.sin(u), .7) for r, u in ((7.4, a), (8.2, a), (8.2, b), (7.4, b))], LIGHT, (0, 0, 1))
    stand(m, 'x', 1, 1, -t + 10, t - 10, 13)
    stand(m, 'x', 2 * t - 1, -1, -t + 10, t - 10, 8)
    stand(m, 'y', -t + 1, 1, 10, 2 * t - 10, 13)
    stand(m, 'y', t - 1, -1, 10, 2 * t - 10, 8)
    return m


def mall():
    """4406 to 4417: long curved glass roofs over brick piers, one stepped above the other."""
    m, t = Model(), TILE
    m.box(-t + .5, t - .5, .5, 2 * t - .5, 0, .4, CONCRETE)
    x0, x1, y0, y1 = -t + 4, t - 4, 4, 2 * t - 4
    # The roof from the far side to the near one, with a row of windows at the step.
    far = [(x0 - 2, 10), (x0 + 8, 16), (-18, 20), (-6, 22), (4, 23)]
    near = [(4, 16), (16, 15), (30, 12), (x1 + 2, 9)]
    for profile in (far, near):
        for (xa, za), (xb, zb) in zip(profile, profile[1:]):
            roof = [(xa, y0 - 2, up(za)), (xb, y0 - 2, up(zb)), (xb, y1 + 2, up(zb)), (xa, y1 + 2, up(za))]
            m.face(roof, ROOFLIGHT, (0, 0, 1))
            m.face(roof, '#404058', (0, 0, -1))
            for i in range(7):
                y = y0 - 2 + (y1 - y0 + 3.2) * i / 6
                m.face([(xa, y, up(za) + .2), (xb, y, up(zb) + .2), (xb, y + .8, up(zb) + .2), (xa, y + .8, up(za) + .2)], LIGHT, (0, 0, 1))
        for x, z in profile:
            m.box(x - .4, x + .4, y0 - 2, y1 + 2, up(z), up(z) + .5, LIGHT, base=LIGHT)
    m.face([(4, y0 - 2, up(16)), (4, y1 + 2, up(16)), (4, y1 + 2, up(23)), (4, y0 - 2, up(23))], GLASS, (1, 0, 0))
    for i in range(17):
        y = y0 - 2 + (y1 - y0 + 3.4) * i / 16
        m.box(4, 4.4, y, y + .6, up(16), up(23), LIGHT)
    for y, s in ((y0, -1), (y1, 1)):                             # the glazed ends
        outline = far + near
        for (xa, za), (xb, zb) in zip(outline, outline[1:]):
            if xb > xa:
                m.face([(max(x0, xa), y, up(8)), (min(x1, xb), y, up(8)), (min(x1, xb), y, up(zb)), (max(x0, xa), y, up(za))], GLASS, (0, s, 0))
    for x, s in ((x0, -1), (x1, 1)):
        top = 11.5 if s < 0 else 10
        m.face([(x, y0, up(8)), (x, y1, up(8)), (x, y1, up(top)), (x, y0, up(top))], GLASS, (s, 0, 0))
    ground = House(m, (x0 / t, x1 / t), (y0 / t, y1 / t), 8, GLASS, ORANGE)
    for side in SIDES:
        long = ground.length(side)
        for i in range(13):
            u = 1 + (long - 2) * i / 12
            if i != 6:
                ground.slab(side, u - 1, u + 1, 0, 8, .8, RED)
        ground.slab(side, 0, long, 8, 9, .9, ORANGE)
        ground.slab(side, long / 2 - 7, long / 2 + 7, 6.6, 7.6, 3.5, SOOT)
    return m


# ---- on the landscape

def bar(m, a, b, r, colour):
    """A thin square rod from one point to another."""
    d = tuple(b[i] - a[i] for i in range(3))
    helper = (0, 0, 1) if abs(d[0]) + abs(d[1]) > abs(d[2]) * .1 else (1, 0, 0)
    u = cross(d, helper)
    v = cross(d, u)
    u, v = (tuple(c * r / math.sqrt(sum(x * x for x in w)) for c in w) for w in (u, v))
    ring = [tuple(u[i] * p + v[i] * q for i in range(3)) for p, q in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
    for i in range(4):
        e, f = ring[i], ring[(i + 1) % 4]
        out = tuple(e[k] + f[k] for k in range(3))
        m.face([tuple(a[k] + e[k] for k in range(3)), tuple(a[k] + f[k] for k in range(3)),
                tuple(b[k] + f[k] for k in range(3)), tuple(b[k] + e[k] for k in range(3))], colour, out)


def transmitter():
    """2601: a steel lattice mast on guy wires, with three dishes at the top."""
    m, c, half, top = Model(), TILE / 2, 3.4, 58
    steel, shadow, dish, red = '#b4b4b4', '#787878', '#505050', paint('glow', '#c81818', '#f83030', '#901010')
    corners = [(c - half, c - half), (c + half, c - half), (c + half, c + half), (c - half, c + half)]
    for x, y in corners:
        bar(m, (x, y, 0), (x, y, up(top)), .4, steel)
    for level in range(8):
        low, high = up(top * level / 8), up(top * (level + 1) / 8)
        for i in range(4):
            (x, y), (p, q) = corners[i], corners[(i + 1) % 4]
            bar(m, (x, y, low), (p, q, high), .2, shadow)
            bar(m, (x, y, high), (p, q, high), .2, steel)
    for x, y in ((c - 17, c), (c + 17, c), (c, c - 17), (c, c + 17)):
        bar(m, (x, y, 0), (c, c, up(top * .72)), .15, steel)
    bar(m, (c, c, up(top)), (c, c, up(top + 16)), .45, shadow)
    for axis, sign, height in (('x', 1, top + 3), ('y', -1, top + 3), ('x', -1, top + 11)):
        middle, start = (c, up(height + 4)), c + sign * 1.5
        m.tube(axis, middle, start, start + sign * 2.4, 2, dish, r1=6, cap=shade(dish, 1.9))
    m.box(c - .6, c + .6, c - .6, c + .6, up(top + 16), up(top + 17.5), red)
    return m


def lighthouse():
    """2602: a white tower with a dark band and a lantern, and the keeper's cottage beside it."""
    m = Model()
    x, y = TILE * .62, TILE * .62
    band, lamp = '#606470', paint('glow', '#e8d820', '#f8f080', '#e0c010')
    for z0, z1, r0, r1, colour in ((0, 15, 7.6, 6.8, WHITE), (15, 26, 6.8, 6.1, band), (26, 37, 6.1, 5.4, WHITE)):
        m.tube('z', (x, y), up(z0), up(z1), r0, colour, r1=r1)
    m.tube('z', (x, y), up(37), up(39), 7, '#303030')
    m.tube('z', (x, y), up(39), up(46), 4.2, '#484820')
    m.tube('z', (x, y), up(40.5), up(44.5), 4.35, lamp, sides=5)
    m.tube('z', (x, y), up(46), up(52), 5.4, SLATE, r1=.4)
    for z in (7, 19, 30):
        m.box(x - .8, x + .8, y - 8, y - 5, up(z), up(z + 4), SOOT)
    # The cottage runs off from the foot of the tower.
    a, b, front, back, ridge = TILE * .08, x - 3, y - 6, y + 3, y - 1.5
    m.box(a, b, front, back, 0, up(9), WHITE)
    for edge in (front - .8, back + .8):
        m.face([(a - .6, edge, up(8.6)), (b, edge, up(8.6)), (b, ridge, up(15)), (a - .6, ridge, up(15))], SLATE,
               (0, edge - ridge, 4))
    m.face([(a, front, up(9)), (a, back, up(9)), (a, ridge, up(15))], WHITE, (-1, 0, 0))
    door = (a + b) / 2
    m.box(door - 1.5, door + 1.5, front - .3, front, 0, up(6), DOOR)
    for wx in (a + 3, b - 5):
        m.box(wx, wx + 2.4, front - .3, front, up(3), up(6), GLASS)
    return m


MODELS = {1421: footings, 1422: shell, 1436: church, 1553: theatre, 1450: hotel, 1483: stadium, 4406: mall, 2601: transmitter, 2602: lighthouse}
