"""Road vehicles, engines and wagons, each designed after its OpenGFX sprite.

Trucks and open wagons are empty; what they carry is a separate model numbered LOAD higher,
which the game shows only while there is something aboard.
"""
import random
from kit import Model, paint

LOAD = 200000
STEPS = 4                                   # how many looks a load has, as in CargoPiles.LoadSteps
DEEP, DARK, LOW, MID, HIGH, LIGHT = '#0c2468', '#14347c', '#1c448c', '#285ca4', '#3878bc', '#4898d8'
IRON, SOOT, GREY, STEEL, PALE = '#303030', '#202020', '#505050', '#747474', '#9c9c9c'
GLASS = paint('glass', '#404064', '#505074', '#646488', '#8484a4')
PANE = paint('glass', '#505074', '#646488', '#8484a4', '#9ca0ac')
LAMP, TAIL = '#fcf880', '#b01818'
FLOOR = paint('planks', '#603c08', '#68440c', '#583404', '#785818')
BOARD = paint('planks', '#785818', '#886820', '#6c4c10', '#947428')


def wheel(m, x, y, r, hub=GREY, sides=12):
    """A wheel whose outer face is at y (negative on the right-hand side)."""
    s = 1 if y > 0 else -1
    m.wheels.append((x, y, r))
    m.tube('y', (x, r), *sorted((y - s * 1.1, y)), r, '#181818', sides)
    m.tube('y', (x, r), *sorted((y, y + s * .12)), r * .55, hub, 8)


def spokes(axle):
    """The marks on one axle's wheels, a model of its own, so that the game can turn them."""
    m = Model()
    for x, y, r in axle:
        s = 1 if y > 0 else -1
        face, long, wide = y + s * .17, r * .8, r * .13
        for a, b in ((long, wide), (wide, long)):
            m.face([(x - a, face, r - b), (x + a, face, r - b), (x + a, face, r + b), (x - a, face, r + b)], '#c8c8c8', (0, s, 0))
    return m


def pair(m, x, y, r, hub=GREY, sides=12):
    for s in (1, -1):
        wheel(m, x, s * y, r, hub, sides)


def shell(m, x0, x1, half, levels, corner=.9):
    """A body from stacked rings: (height, in from the ends, in from the sides, colour above)."""
    def ring(z, e, s):
        w, c = half - s, corner
        return [(x0 + e, -w + c, z), (x0 + e + c, -w, z), (x1 - e - c, -w, z), (x1 - e, -w + c, z),
                (x1 - e, w - c, z), (x1 - e - c, w, z), (x0 + e + c, w, z), (x0 + e, w - c, z)]
    for low, high in zip(levels, levels[1:]):
        m.solid(ring(*low[:3]), ring(*high[:3]), low[3], levels[-1][3] if high is levels[-1] else None)


# The newer shapes of bus and truck have the first one's sprite number less or plus this.
NEWER = {1: 0, 2: -192, 3: 192}


def screen(m, nose, half):
    """The third shape's front: one big windscreen raked back from the bumper to the roof."""
    side = [(nose - 3.2, 4.4), (nose, 4.4), (nose - .3, 5.6), (nose - 2.4, 9.2), (nose - 3.2, 9.5)]
    y = half - .2
    for s in (1, -1):
        m.face([(x, s * y, z) for x, z in side], MID, (0, s, 0))
        m.face([(nose - 2.9, s * (y + .06), 5.3), (nose - .8, s * (y + .06), 5.3), (nose - 2.5, s * (y + .06), 8.6), (nose - 2.9, s * (y + .06), 8.6)], GLASS, (0, s, 0))
    for (xa, za), (xb, zb), colour in zip(side[1:], side[2:], (LOW, GLASS, LIGHT)):
        m.face([(xa, -y, za), (xa, y, za), (xb, y, zb), (xb, -y, zb)], colour, (zb - za, 0, xa - xb))
    m.face([(nose - 3.2, -y, 4.4), (nose - 3.2, y, 4.4), (nose - 3.2, y, 9.5), (nose - 3.2, -y, 9.5)], MID, (-1, 0, 0))


def bus(shape=1):
    """3284, 3092 and 3476. Rounded dark roof, a light band above big windows; the front is a
    stepped cab, then a flat one, then a raked windscreen."""
    m = Model()
    half, rear, cab, nose = 3.7, -10.4, 5.6, 10.2
    shell(m, rear, cab, half, [(1.2, .1, .1, MID), (4, 0, 0, MID), (7, .1, .05, LIGHT), (8.2, .3, .3, HIGH), (9, .9, 1, LOW), (9.6, 2, 2.2, LOW)])
    if shape == 1:
        shell(m, cab - 1, nose, half, [(1.2, .1, .1, MID), (4, 0, 0, MID), (6.8, .4, .1, HIGH), (7.6, .7, .5, HIGH), (8.3, 1.6, 1.6, MID)])
    elif shape == 2:
        shell(m, cab - 1, nose, half, [(1.2, .1, .1, MID), (4, 0, 0, MID), (7, 0, .05, MID), (8.6, .05, .2, HIGH), (9.5, .7, 1.2, HIGH)])
    else:
        shell(m, cab - 1, nose, half, [(1.2, .1, .1, MID), (4, 0, 0, MID), (4.4, .1, 0, MID)])
        screen(m, nose, half)
        shell(m, cab - 1, nose - 3.2, half, [(4.4, 0, 0, MID), (7, 0, .05, LIGHT), (8.2, 0, .3, HIGH), (9, .1, 1, LOW), (9.6, .2, 2.2, LOW)], .4)
    m.box(rear + .6, nose - .6, -half + .5, half - .5, .8, 1.3, SOOT)
    for s in (1, -1):
        for x0, x1 in ((-9, -5.2), (-4.4, -.6), (.2, 4)):
            m.side(s, half + .06, x0 - .3, x1 + .3, 4, 6.8, DARK)
            m.side(s, half + .12, x0, x1, 4.3, 6.5, PANE)
        if shape < 3:
            m.side(s, half + .06, 6, 8.3, 4.1, 6.5, DARK)
            m.side(s, half + .12, 6.2, 8.1, 4.3, 6.3, GLASS)
        m.side(s, half + .07, rear + 1, nose - 1, 3.2, 3.55, LIGHT)
        for x in (-5.4, 7.4):
            m.tube('y', (x, 1.8), *sorted((s * (half - .3), s * (half + .1))), 2.15, DARK, 12)
            wheel(m, x, s * (half + .16), 1.6, STEEL)
    if shape == 1:
        for y in (-2.7, .15):
            m.face([(nose, y, 4.4), (nose, y + 2.55, 4.4), (nose - .28, y + 2.55, 6.4), (nose - .28, y, 6.4)], GLASS, (1, 0, 0))
    elif shape == 2:
        for y in (-3, .15):
            m.end(1, nose + .06, y, y + 2.85, 4.4, 6.8, GLASS)
    m.end(1, nose + .1, -1, 1, 1.7, 3.8, PALE)
    for i in range(4):
        m.end(1, nose + .16, -.8 + i * .45, -.55 + i * .45, 1.8, 3.7, IRON)
    m.end(-1, rear - .08, -1.9, 1.9, 4.3, 6.4, GLASS)
    for y in (-2.4, 2.4):
        m.tube('x', (y, 2.7), nose, nose + .3, .5, LAMP, 8)
        m.end(-1, rear - .1, y - .3, y + .3, 2, 2.7, TAIL)
    m.box(nose, nose + .4, -3.2, 3.2, 1, 1.5, STEEL)
    m.box(rear - .3, rear, -3.2, 3.2, 1, 1.5, STEEL)
    return m


# ---- trucks: a tall blue cab in front of an open bed

def truck(cargo, shape=1):
    """The body is the same in all three shapes; the cab has a short bonnet, then a flat front,
    then a raked windscreen."""
    m = Model()
    half, cab, nose, back = 3.6, 4.2, 10.2, -10.3
    m.box(back + .3, nose - .8, -1.6, 1.6, 1.2, 2.3, IRON)
    # cab: straight sides, a windscreen leaning back over a short bonnet, light roof
    shell(m, cab, nose, half, [(1.3, .05, .1, LOW), (4.6, 0, 0, MID), (5, .1, 0, MID)], .7)
    if shape == 1:
        top = [(cab, 5), (nose - .3, 5), (nose - 1.6, 8.6), (nose - 2.4, 9.7), (cab + .5, 9.7), (cab, 9.2)]
        y = half - .15
        m.face([(x, y, z) for x, z in top], MID, (0, 1, 0))
        m.face([(x, -y, z) for x, z in top], MID, (0, -1, 0))
        for (xa, za), (xb, zb), colour in zip(top[1:], top[2:] + top[:1], (LOW, HIGH, LIGHT, HIGH, LOW)):
            m.face([(xa, -y, za), (xa, y, za), (xb, y, zb), (xb, -y, zb)], colour, (zb - za, 0, xa - xb))
        for y0, y1 in ((-2.9, -.2), (.2, 2.9)):
            m.face([(nose - .3 - .11 + .06, y0, 5.35), (nose - .41 + .06, y1, 5.35), (nose - 1.45 + .06, y1, 8.25), (nose - 1.45 + .06, y0, 8.25)], PANE, (1, 0, .3))
        for s in (1, -1):
            m.face([(cab + 1.4, s * (y + .06), 5.3), (nose - 1.1, s * (y + .06), 5.3), (nose - 1.95, s * (y + .06), 8), (cab + 1.4, s * (y + .06), 8)], GLASS, (0, s, 0))
    elif shape == 2:
        shell(m, cab, nose, half, [(5, .02, .05, MID), (8.6, .05, .1, HIGH), (9.7, .6, .6, HIGH)], .7)
        for y0, y1 in ((-2.9, -.2), (.2, 2.9)):
            m.end(1, nose + .02, y0, y1, 5.3, 8, PANE)
        for s in (1, -1):
            m.side(s, half - .02, cab + 1.4, nose - 1, 5.3, 8, GLASS)
    else:
        screen(m, nose, half)
        shell(m, cab, nose - 3.2, half, [(4.9, 0, 0, MID), (8.6, 0, .1, HIGH), (9.5, .1, .6, LIGHT)], .5)
    for s in (1, -1):
        m.side(s, half + .05, cab + 1.1, cab + 1.25, 1.8, 5, DARK)
        m.side(s, half + .05, cab + .5, nose - .8, 4.1, 4.4, LIGHT)
        for x in (7.4, -5.6):
            wheel(m, x, s * (half + .1), 1.7, STEEL)
        m.tube('y', (7.4, 1.9), *sorted((s * (half - .3), s * (half + .06))), 2.2, DARK, 12)
    m.end(1, nose + .06, -1.4, 1.4, 2, 4, IRON)
    for i in range(3):
        m.end(1, nose + .1, -1.3, 1.3, 2.3 + i * .55, 2.5 + i * .55, PALE)
    for y0 in (-2.5, 2.5):
        m.tube('x', (y0, 2.8), nose, nose + .25, .5, LAMP, 8)
    m.box(nose, nose + .4, -3.4, 3.4, 1.1, 1.6, STEEL)
    bed(m, cargo, back, cab - .4, half)
    for y0 in (-2.6, 2.6):
        m.end(-1, back - .06, y0 - .35, y0 + .35, 2.35, 2.75, TAIL)
    return m


def bed(m, cargo, back, front, half):
    """An empty body: an open steel box, a timber floor with posts, a van or a tank."""
    m.box(back, front, -half, half, 2.3, 3, MID, FLOOR if cargo != 'coal' else '#404040', IRON)
    if cargo not in ('coal', 'wood'):
        body(m, cargo, back, front, half)
    elif cargo == 'coal':
        grey, inside, rim = '#6c7484', '#404854', '#a8b0bc'
        t, z = .35, 6.6
        for s in (1, -1):
            m.box(back, front, s * (half - t), s * half, 3, z, grey, rim)
            m.side(-s, -(half - t - .02), back + t, front - t, 3, z, inside)
            step = (front - back) / 5
            for i in range(5):                                       # blue panels between grey ribs
                if i % 2:
                    m.side(s, half + .06, back + i * step + .3, back + (i + 1) * step - .3, 2.4, 5.7, HIGH if i == 3 else MID)
                m.box(back + i * step - .15 * (i > 0), back + i * step + .3, s * half, s * (half + .16), 2.4, z, '#848c9c', skip='y' if s > 0 else 'Y')
        for x0, x1, d in ((back, back + t, 1), (front - t, front, -1)):
            m.box(x0, x1, -half + t, half - t, 3, z, grey, rim)
            m.end(d, (x1 if d > 0 else x0) + d * .02, -half + t, half - t, 3, z, inside)
    elif cargo == 'wood':
        n = 4
        for i in range(n):
            x = back + .3 + (front - back - 1) * i / (n - 1)
            m.box(x, x + .45, -half, half, 3, 3.35, GREY)
            for s in (1, -1):
                m.box(x, x + .45, s * (half - .45), s * half, 3, 7.8, '#646c7c', PALE)


ROOF = paint('ribs', '#202020', '#303030')
HOPPER = paint('speckle', '#8c9098', '#80848c', '#989ca4')
CLOSED = ('mail', 'goods', 'livestock', 'valuables', 'oil')     # nothing to be seen of what is inside


def van(m, back, front, half, body, roof, top=8.4):
    """A covered body with a low rounded roof."""
    m.box(back, front, -half, half, 3, top, body, roof)
    for s in (1, -1):
        m.face([(back, s * half, top), (front, s * half, top), (front, s * half * .55, top + 1.1), (back, s * half * .55, top + 1.1)], roof, (0, s, 1))
    m.face([(back, -half * .55, top + 1.1), (front, -half * .55, top + 1.1), (front, half * .55, top + 1.1), (back, half * .55, top + 1.1)], roof, (0, 0, 1))
    for s, x in ((-1, back), (1, front)):
        m.face([(x, -half, top), (x, half, top), (x, half * .55, top + 1.1), (x, -half * .55, top + 1.1)], body, (s, 0, 0))


def body(m, cargo, back, front, half):
    """The bodies of the other trucks and wagons."""
    length = front - back
    if cargo == 'oil':
        r = half - .1
        m.tube('x', (0, 3 + r), back + .4, front - .4, r, MID, 14, cap=LOW)
        for x0, x1 in ((back + length * .4, back + length * .6),):
            m.tube('x', (0, 3 + r), x0, x1, r + .15, GREY, 14)
        m.box(back + length * .46, back + length * .54, -1, 1, 3 + 2 * r - .3, 3 + 2 * r + .9, STEEL)
    elif cargo in ('mail', 'goods', 'livestock'):
        van(m, back, front, half, MID, ROOF)
        for s in (1, -1):
            if cargo == 'mail':
                m.side(s, half + .06, back + length * .38, back + length * .62, 3, 8, DARK)
                m.side(s, half + .09, back + length * .4, back + length * .49, 4, 7.6, HIGH)
                m.side(s, half + .09, back + length * .51, back + length * .6, 4, 7.6, HIGH)
            elif cargo == 'goods':
                for i in range(8):
                    x = back + .4 + i * (length - 1.2) / 7
                    m.box(x, x + .4, s * half, s * (half + .14), 3, 8.4, HIGH)
            else:
                for i in range(7):
                    x = back + .6 + i * (length - 2) / 6
                    for z in (4.2, 6.3):
                        m.side(s, half + .06, x, x + .9, z, z + 1.2, SOOT)
    elif cargo == 'valuables':
        van(m, back, front, half, MID, HIGH, 7.6)
        for s in (1, -1):
            m.side(s, half + .06, back + .4, front - .4, 4.2, 4.7, DEEP)
            m.side(s, half + .06, back + length * .42, back + length * .58, 3, 7, GREY)
            for x in (back + length * .15, back + length * .75):
                m.side(s, half + .08, x, x + length * .1, 5.6, 6.8, GLASS)
    elif cargo == 'grain':
        for s in (1, -1):
            m.face([(back + 1.6, s * 1.6, 2.4), (front - 1.6, s * 1.6, 2.4), (front, s * half, 5), (back, s * half, 5)], HOPPER, (0, s, -.4))
            m.box(back, front, s * (half - .35), s * half, 5, 7.4, HOPPER, PALE)
            m.side(s, half + .06, back, front, 5.2, 5.8, MID)
        m.face([(back, -half, 5), (front, -half, 5), (front, half, 5), (back, half, 5)], HOPPER, (0, 0, 1))
        for x0, x1 in ((back, back + .4), (front - .4, front)):
            m.box(x0, x1, -half + .35, half - .35, 3, 7.4, HOPPER, PALE)
    elif cargo == 'iron_ore':
        for s in (1, -1):
            m.box(back, front, s * (half - .35), s * half, 3, 6, MID, HIGH)
            for i in range(6):
                x = back + i * (length - .4) / 5
                m.box(x, x + .4, s * half, s * (half + .15), 2.5, 6.2, HIGH)
        for x0, x1 in ((back, back + .35), (front - .35, front)):
            m.box(x0, x1, -half + .35, half - .35, 3, 6, MID, HIGH)
    else:                                                       # steel: a flat floor with stakes
        for s in (1, -1):
            for i in range(4):
                x = back + .2 + i * (length - .8) / 3
                m.box(x, x + .4, s * (half - .4), s * half, 3, 5.6, PALE)


def heap(m, what, rnd, back, front, half, floor, edge, top, ridge, jitter):
    """Something loose: `edge` high along the sides, `top` down the middle and `ridge` more along the spine."""
    across = [-half, -half * .5, 0, half * .5, half]
    along = [back + (front - back) * i / 7 for i in range(8)]
    high = [[edge if i in (0, 7) or j in (0, 4) else max(floor + .1, top + (j == 2) * ridge + rnd.uniform(*jitter)) for j in range(5)] for i in range(8)]
    for i in range(7):
        for j in range(4):
            a, b, c, d = ((along[p], across[q], high[p][q]) for p, q in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)))
            m.face([a, b, c], what, (0, 0, 1))
            m.face([a, c, d], what, (0, 0, 1))


# For each loose cargo: its paint, the floor it lies on, and the heights of a full load at the
# sides and down the middle.
LOOSE = {
    'coal': (paint('speckle', '#101010', '#202020', '#181818', '#303030', '#404040'), 3, 5.6, 6.9),
    'grain': (paint('speckle', '#d8a830', '#c49428', '#e8bc44'), 5, 6.2, 7.4),
    'iron_ore': (paint('speckle', '#7c3418', '#642810', '#944824', '#541c0c'), 3, 4.6, 5.8),
}


def load(cargo, back, front, half, step=STEPS):
    """What a bed made by `bed` carries, sitting on its floor, `step` quarters full."""
    m, rnd = Model(), random.Random(cargo)
    back, front, half = back + .5, front - .5, half - .5
    if cargo in LOOSE:
        what, floor, edge, top = LOOSE[cargo]
        part = step / STEPS
        if step == 1:                                           # a first mound in the middle
            short = (front - back) * .2
            back, front, edge, part = back + short, front - short, floor + .05, .5
        elif step < STEPS:
            edge = floor + (edge - floor) * part
        heap(m, what, rnd, back, front, half, floor, edge, floor + (top - floor) * part, (.9 if cargo == 'coal' else .7) * part,
             (-.45, .5) if cargo == 'coal' else (-.35, .4))
    elif cargo == 'wood':
        bark = [paint('bark', '#603c08', '#4c2c04', '#784c18', '#583410'), paint('bark', '#6c4418', '#583008', '#7c5420', '#4c2c04')]
        cut = paint('speckle', '#c49c5c', '#b88c4c', '#d0ac70')
        r, left = 1.05, (2, 3, 5, 6)[step - 1]
        for row, count in enumerate((3, 2, 1)):
            for i in range(count):
                y, z = (i - (count - 1) / 2) * 2 * r, 3.35 + r + row * r * 1.75
                ends = back - rnd.uniform(0, .5), front - rnd.uniform(0, .6)
                if left > 0:
                    m.tube('x', (y, z), *ends, r, bark[(row + i) % 2], 8, cap=cut)
                left -= 1
    else:                                                       # steel: bars in bundles
        left = (2, 4, 5, 7)[step - 1]
        for row, count in enumerate((4, 3)):
            for i in range(count):
                y = (i - (count - 1) / 2) * half * .5
                if left > 0:
                    m.box(back + .4 * row, front - .4 * row, y - .55, y + .55, 3 + row * 1.2, 4.1 + row * 1.2, '#7c5834' if (row + i) % 2 else '#8c94a0')
                left -= 1
    return m


# ---- railway

def bogies(m, half, ends=(-6.6, 6.6)):
    for middle in ends:
        for x in (middle - 1.6, middle + 1.6):
            pair(m, x, 2.9, 1.15, STEEL, 10)
        for s in (1, -1):
            m.box(middle - 2.7, middle + 2.7, s * 2.9, s * 3.2, .9, 1.7, IRON)


def skirt(m, kind, ends=10):
    """In place of wheels: a monorail car straddles its beam, a maglev one wraps a wide, low guideway."""
    if kind == 'monorail':
        for s in (1, -1):
            m.box(-ends, ends, s * 2.9, s * 3.8, .4, 2.4, '#484c58')
            m.box(-ends, ends, s * 3.8, s * 3.95, 1.3, 1.9, '#d8a020')
    else:
        for s in (1, -1):
            m.face([(-ends, s * 4.8, .3), (ends, s * 4.8, .3), (ends, s * 3.5, 2.6), (-ends, s * 3.5, 2.6)], '#e0e4ec', (0, s, .5))
            m.face([(-ends, s * 4.4, .3), (ends, s * 4.4, .3), (ends, s * 3.1, 2.6), (-ends, s * 3.1, 2.6)], '#585c68', (0, -s, -.5))
            m.box(-ends, ends, s * 4.3, s * 4.85, .2, .6, '#3878bc')


def buffers(m, front, back, z=2.4):
    for s, x in ((1, front), (-1, back)):
        for y in (-2.3, 2.3):
            m.tube('x', (y, z), *sorted((x, x + s * .8)), .45, STEEL, 8)


def wagon(cargo, kind=None):
    m = Model()
    m.box(-9.9, 9.9, -2, 2, 1.5, 2.3, IRON)
    if kind:
        skirt(m, kind)
    else:
        bogies(m, 3.6)
    bed(m, cargo, -10, 10, 3.7)
    if not kind:
        buffers(m, 10, -10, 2.6)
    return m


def carriage(kind=None):
    """2733: blue with light lines above and below a row of windows, under a dark arched roof."""
    m = Model()
    e, half = 10.2, 3.6
    m.box(-e, e, -half + .3, half - .3, 1.6, 2.2, IRON)
    if kind:
        skirt(m, kind, e)
    else:
        bogies(m, half)
    m.box(-e, e, -half, half, 2.2, 7.4, LOW)
    roof = [(-3.85, 7.3), (-3.2, 8.4), (-1.6, 9.1), (0, 9.3), (1.6, 9.1), (3.2, 8.4), (3.85, 7.3)]
    dark = paint('speckle', '#303030', '#303030', '#383838', '#404040', '#282828')
    m.loft([(-e - .2, roof), (e + .2, roof)], [dark] * 6, SOOT, SOOT)
    for s in (1, -1):
        m.side(s, half + .04, -e, e, 6.7, 7.15, HIGH)
        m.side(s, half + .04, -e, e, 3.7, 4.1, HIGH)
        m.side(s, half + .05, -8.6, 8.6, 4.2, 6.6, '#101828')
        for i in range(6):
            x = -8.35 + i * 2.83
            m.side(s, half + .1, x, x + 2.5, 4.4, 6.45, GLASS)
        for x in (-9.95, 8.85):                                   # doors at both ends
            m.side(s, half + .06, x, x + 1.1, 2.5, 6.6, DARK)
            m.side(s, half + .1, x + .2, x + .9, 4.6, 6.2, GLASS)
        m.end(s, s * (e + .05), -1.2, 1.2, 2.4, 7, SOOT)
        m.end(s, s * (e + .1), -.6, .6, 4.6, 6.4, GLASS)
        m.box(s * e, s * (e + .45), -1.5, 1.5, 2.2, 7.2, IRON)
    for x in (-6, -2, 2, 6):
        m.box(x - .5, x + .5, -.4, .4, 9.1, 9.7, STEEL)
    if not kind:
        buffers(m, e, -e)
    return m


def running_gear(m, drivers, small, r=1.75, rods=True):
    m.box(-10.2, 10, -2.6, 2.6, 1.7, 2.8, IRON)
    for x in drivers:
        pair(m, x, 3.1, r, GREY, 14)
    for x in small:
        pair(m, x, 3, 1.05, GREY, 10)
    for s in (1, -1):
        for x in drivers:
            m.tube('y', (x, r), *sorted((s * 3.2, s * 3.45)), .45, STEEL, 6)
        if rods:
            m.box(drivers[0] - .4, drivers[-1] + .4, s * 3.4, s * 3.65, r - .6, r - .15, PALE)


def front_beam(m, x=9.9, z=1.7):
    for x0, out in ((x, 1), (-10.4, -1)):
        m.box(x0, x0 + out * .3, -3.5, 3.5, z, 3, GREY if out > 0 else IRON)
    buffers(m, x + .3, -10.7)
    for y in (-2.4, 2.4):
        m.box(x - .2, x + .3, y - .45, y + .45, 3.2, 4.2, LAMP)


def arched_roof(m, x0, x1, half, low, high, colour, edge):
    points = [(-half, low), (-half * .62, low + (high - low) * .7), (0, high), (half * .62, low + (high - low) * .7), (half, low)]
    m.loft([(x0, points), (x1, points)], [colour] * 4, edge, edge)


def steam_cab(m, back, front, half, roof, glass_from=5.6, eaves=8.4):
    m.box(back, front, -half, half, 3.3, glass_from, MID)
    m.box(back + .1, front - .1, -half + .4, half - .4, glass_from, eaves, GLASS)
    for x0, x1 in ((back, back + .6), (front - .6, front)):
        m.box(x0, x1, -half, half, glass_from, eaves, MID)
    middle = (back + front) / 2
    for s in (1, -1):
        m.box(middle - .15, middle + .15, s * (half - .4), s * half, glass_from, eaves, MID)
        m.side(s, half + .05, back + .2, front - .2, 3.7, 4, LIGHT)
        m.end(1, front + .05, *sorted((s * (half - 1), s * (half - .25))), 6.3, 7.9, GLASS)
    arched_roof(m, back - .5, front + .5, half + .3, eaves - .1, eaves + 1.3, roof, MID)


def jubilee():
    """2905: blue boiler with light bands, black smokebox and running gear, two lamps in front."""
    m = Model()
    running_gear(m, (-5, -1.4, 2.2), (5.7, 8.3))
    m.box(-9.8, 9.6, -3.7, 3.7, 2.9, 3.3, GREY, '#646464', IRON)
    for s in (1, -1):
        m.box(2.2, 6, s * 3.65, s * 3.85, 1.6, 1.95, PALE)
        m.tube('x', (s * 3.2, 1.9), 5.4, 8, .85, IRON, 10)
        for x in (-5, -1.4, 2.2):
            m.box(x - 1.4, x + 1.4, s * 2.6, s * 3.5, 3.3, 3.8, GREY, '#646464')
    m.tube('x', (0, 6), -4.8, 5.6, 2.35, LOW, 14)
    for x in (-4.4, -2, .4, 2.8, 5.1):
        m.tube('x', (0, 6), x, x + .45, 2.45, LIGHT, 14)
    m.box(-4.8, 5.4, -1.7, 1.7, 3.3, 4.4, IRON)
    m.tube('x', (0, 6), 5.6, 9, 2.4, '#282828', 14)
    m.tube('x', (0, 6), 9, 9.25, 2, GREY, 14)
    m.tube('x', (0, 6), 9.25, 9.45, .5, STEEL, 8)
    m.box(5.8, 9.4, -2, 2, 3.3, 4.4, '#282828')
    m.tube('z', (7.5, 0), 8, 10, .85, IRON, 10, .95, '#101010')
    m.tube('z', (7.5, 0), 9.7, 10.1, 1.1, GREY, 10, cap='#101010', base=GREY)
    m.tube('z', (2.8, 0), 8, 9.2, .95, STEEL, 10, .6)
    m.tube('z', (-1.6, 0), 8, 9, 1, STEEL, 10, .75)
    steam_cab(m, -8.4, -4.6, 3.6, HIGH)
    m.box(-10.4, -8.4, -3.4, 3.4, 3.3, 6.2, SOOT, '#101010')
    rnd = random.Random(3)
    for y in (-2.2, -.6, 1, 2.4):
        m.lump(-9.4, y, 6.2, 1.1, '#202020', rnd, .6)
    front_beam(m)
    return m


def tank_engine():
    """2921: a small tank engine, nearly all blue, with side tanks, a brass whistle and tall funnel."""
    m = Model()
    running_gear(m, (-4.6, -.6, 3.4), (-8.2,), 1.6)
    m.box(-10, 9.6, -3.6, 3.6, 2.9, 3.3, SOOT, GREY, IRON)
    m.tube('x', (0, 6.1), -4.4, 6.6, 2.2, LOW, 14)
    m.tube('x', (0, 6.1), 6.6, 8.8, 2.3, '#282828', 14)
    m.tube('x', (0, 6.1), 8.8, 9.05, 1.9, GREY, 14)
    m.box(5.6, 8.8, -1.9, 1.9, 3.3, 4.6, '#282828')
    for s in (1, -1):                                             # the side tanks
        m.box(-4.4, 5.4, s * 2, s * 3.6, 3.3, 7, MID, HIGH)
        m.side(s, 3.65, -4.2, 5.2, 5.9, 6.3, HIGH)
        m.side(s, 3.65, -4.2, 5.2, 3.7, 3.95, DARK)
        for x in (-2, 2.8):
            m.side(s, 3.66, x - .5, x + .5, 4.4, 4.9, SOOT)
        m.tube('x', (s * 3.1, 1.9), 5.8, 8.2, .8, IRON, 10)
    m.tube('z', (7.6, 0), 8, 10.6, .7, IRON, 10, .85, '#101010')
    m.tube('z', (7.6, 0), 10.3, 10.7, 1, GREY, 10, cap='#101010', base=GREY)
    m.tube('z', (1.6, 0), 8, 9.4, 1, STEEL, 10, .7)
    m.tube('z', (-3.6, .7), 8, 9.9, .3, '#947428', 6)
    m.tube('z', (-3.6, -.7), 8, 9.9, .3, '#947428', 6)
    steam_cab(m, -8.3, -4.4, 3.6, HIGH, 5.8, 8.6)
    m.box(-10.2, -8.3, -3.4, 3.4, 3.3, 6.6, MID, '#101010')
    rnd = random.Random(5)
    for y in (-2, 0, 2):
        m.lump(-9.3, y, 6.5, 1.1, '#202020', rnd, .6)
    front_beam(m, 9.6)
    return m


def streamliner():
    """2913: the A4. A blue casing runs from the cab to a sloping black wedge of a nose."""
    m = Model()
    running_gear(m, (-4.4, -.8, 2.8), (-8.4, 6, 8.2))

    def section(x, half, top, foot=3):
        return (x, [(-half, foot), (-half, foot + (top - foot) * .5), (-half * .78, foot + (top - foot) * .82), (-half * .35, top),
                    (half * .35, top), (half * .78, foot + (top - foot) * .82), (half, foot + (top - foot) * .5), (half, foot)])
    body = [section(-4.6, 3.3, 8.7), section(3.6, 3.2, 8.6)]
    m.loft(body, [LOW, MID, MID, HIGH, MID, MID, LOW])
    m.loft([body[-1], section(6.4, 3.1, 7.9)], [LOW, LOW, MID, MID, MID, LOW, LOW])
    m.loft([section(6.4, 3.1, 7.9), section(8.6, 2.9, 6, 2.6), section(10, 2.6, 4, 2.4)], [LOW, SOOT, SOOT, SOOT, SOOT, SOOT, LOW], front=SOOT)
    for x in (-4, -2, 0, 2, 3.4):                                   # light bands round the casing
        a = section(x, 3.36, 8.78)
        m.loft([a, (x + .4, a[1])], [LIGHT] * 7)
    for s in (1, -1):
        m.box(-9.8, 6.2, s * 2.6, s * 3.6, 2.6, 3.2, LOW, MID)
        m.side(s, 3.65, -9.8, 6.2, 2.7, 2.95, LIGHT)
    m.box(4.4, 6, -.6, .6, 8, 9.1, SOOT, '#101010')
    m.box(1.4, 2.4, -.4, .4, 8.5, 9, STEEL)
    steam_cab(m, -8.6, -4.5, 3.6, HIGH, 5.8, 8.5)
    m.box(-10.4, -8.6, -3.4, 3.4, 3, 6.6, DARK, '#101010')
    rnd = random.Random(7)
    for y in (-2, 0, 2):
        m.lump(-9.5, y, 6.5, 1.1, '#202020', rnd, .6)
    buffers(m, 9.8, -10.4)
    for y in (-2, 2):
        m.box(9.3, 9.95, y - .4, y + .4, 3.7, 4.5, LAMP)
    return m


def diesel(nose):
    """2929 (flat ends) and 2933 (a nose at each end): blue, dark roof, yellow ends and line."""
    m = Model()
    e, half = 10.2, 3.6
    yellow, orange = '#e8b820', '#d89420'
    m.box(-e + .3, e - .3, -half + .4, half - .4, 1.5, 2.6, IRON)
    for middle in (-6.2, 6.2):
        for x in (middle - 2.1, middle, middle + 2.1):
            pair(m, x, 2.9, 1.1, STEEL, 10)
        for s in (1, -1):
            m.box(middle - 3.3, middle + 3.3, s * 2.9, s * 3.25, .9, 1.8, SOOT)
    m.box(-1.8, 1.8, -half + .5, half - .5, .8, 1.6, SOOT, base=SOOT)
    cab = 7.6 if nose else e
    dark = paint('speckle', '#303030', '#303030', '#404040', '#383838', '#282828')
    eaves, top = 7.6, 9.4
    m.box(-e, e, -half, half, 2.4, 5.4 if nose else 5.6, LOW, MID)
    lean = .5 if nose else .7                                       # the windscreens lean back

    def section(x):
        return (x, [(-half, 5.4), (-half, eaves), (-half * .8, eaves + 1), (-half * .35, top), (half * .35, top), (half * .8, eaves + 1), (half, eaves), (half, 5.4)])
    strips = [LOW, dark, dark, dark, dark, dark, LOW]
    m.loft([section(-cab + lean), section(cab - lean)], strips)
    for s in (1, -1):
        low, high = section(s * cab)[1], section(s * (cab - lean))[1]
        # the sloping cab front, from the full-width foot to the roof
        foot = [(s * cab, -half, 5.4), (s * cab, half, 5.4)]
        m.face(foot + [(s * (cab - lean), y, z) for y, z in high[1:-1][::-1]], yellow if not nose else LOW, (s, 0, 0))
        for side in (1, -1):
            m.face([(s * cab, side * half, 5.4), (s * (cab - lean), side * half, 5.4), (s * (cab - lean), side * half, eaves)], LOW, (0, side, 0))
        slope = lambda z: s * (cab - lean * (z - 5.4) / (eaves - 5.4) + .06)
        for y0, y1 in ((-3, -.2), (.2, 3)):
            m.face([(slope(5.6), y0, 5.6), (slope(5.6), y1, 5.6), (slope(7.5), y1, 7.5), (slope(7.5), y0, 7.5)], PANE, (s, 0, 0))
        m.end(s, s * (e + .05), -half, half, 2.6, 5.35, yellow)
        for y in (-2.4, 2.4):
            m.end(s, s * (e + .1), y - .4, y + .4, 3.1, 3.8, '#fcfc80')
        m.end(s, s * (e + .1), -.8, .8, 4.2, 5, orange)
        x0, x1 = sorted((s * (cab - 2.4), s * (cab - .9)))
        for side in (1, -1):
            m.side(side, half + .05, x0, x1, 5.6, 7.3, PANE)
            m.side(side, half + .05, *sorted((s * (cab - 3.6), s * (cab - 2.7))), 2.8, 7.3, DARK)
    for side in (1, -1):
        m.side(side, half + .06, -cab + 1, cab - 1, eaves - .3, eaves + .05, orange)
        for x in (-3.4, 3):
            m.side(side, half + .05, x - .9, x + .9, 4, 6.4, GREY)
            for i in range(3):
                m.side(side, half + .09, x - .8, x + .8, 4.3 + i * .7, 4.6 + i * .7, IRON)
    for x in (-3.6, 0, 3.6):
        m.box(x - 1, x + 1, -.9, .9, top, top + .35, GREY)
    m.box(-e, e, -half + .1, half - .1, 2.1, 2.4, IRON, base=IRON)
    buffers(m, e, -e, 2.1)
    return m


def railcar(band, lower, stripe):
    """2949 and 2957: one end of a multiple unit. A coach with a cab at the front, in yellow,
    and a gangway at the back, under a dark roof. The other end is the same, turned round."""
    m = Model()
    e, half = 10.2, 3.6
    yellow = '#e8b820'
    dark = paint('speckle', '#303030', '#303030', '#404040', '#383838', '#282828')
    m.box(-e + .3, e - .3, -half + .4, half - .4, 1.5, 2.6, IRON)
    for middle in (-6.4, 6.4):
        for x in (middle - 1.6, middle + 1.6):
            pair(m, x, 2.9, 1.1, STEEL, 10)
        for s in (1, -1):
            m.box(middle - 2.8, middle + 2.8, s * 2.9, s * 3.25, .9, 1.8, SOOT)
    m.box(-e, e, -half, half, 2.4, 7.8, lower, lower)

    def section(x):
        return (x, [(-half, 7.8), (-half * .8, 8.9), (-half * .35, 9.5), (half * .35, 9.5), (half * .8, 8.9), (half, 7.8)])
    m.loft([section(-e), section(e)], [dark] * 5, front=dark, back=dark)
    for side in (1, -1):
        m.side(side, half + .05, -e + .3, e - .3, 4.7, 7.3, band)
        for i in range(6):
            x = -8 + i * 2.8
            m.side(side, half + .09, x, x + 1.9, 5.3, 6.9, PANE)
        m.side(side, half + .06, -e, e, 3.5, 4.4, stripe)
    m.end(1, e + .05, -half, half, 2.6, 5.2, yellow)
    for y0, y1 in ((-3, -.3), (.3, 3)):
        m.end(1, e + .08, y0, y1, 5.4, 7.2, PANE)
    for y in (-2.4, 2.4):
        m.end(1, e + .1, y - .4, y + .4, 3.1, 3.8, LAMP)
    m.end(-1, -e - .05, -1.3, 1.3, 2.8, 7.4, SOOT)
    buffers(m, e, -e, 2.1)
    return m


def power_car(roof, nose, top=9.4):
    """2941 and 3001: a streamlined power car, blue with a yellow sloping nose at the front
    and a flat back. nose is how long the slope is."""
    m = Model()
    e, half = 10.2, 3.6
    yellow = '#e8b820'
    m.box(-e + .3, e - 1, -half + .4, half - .4, 1.5, 2.6, IRON)
    for middle in (-6.2, 6.2):
        for x in (middle - 1.8, middle + 1.8):
            pair(m, x, 2.9, 1.1, STEEL, 10)
        for s in (1, -1):
            m.box(middle - 3, middle + 3, s * 2.9, s * 3.25, .9, 1.8, SOOT)

    def section(x, half_wide, high):
        eaves = 2.4 + (high - 2.4) * .72
        return (x, [(-half_wide, 2.4), (-half_wide, eaves), (-half_wide * .75, high - .5), (-half_wide * .35, high),
                    (half_wide * .35, high), (half_wide * .75, high - .5), (half_wide, eaves), (half_wide, 2.4)])
    body = [section(-e, half, top), section(e - nose, half, top)]
    m.loft(body, [LOW, roof, roof, roof, roof, roof, LOW], back=LOW)
    middle = section(e - nose * .5, half - .2, top - 2)
    m.loft([body[-1], middle], [yellow, yellow, PANE, PANE, PANE, yellow, yellow])
    m.loft([middle, section(e, half - .9, 4.6)], [yellow] * 7, front=yellow)
    for side in (1, -1):
        m.side(side, half + .05, -e, e - nose, 2.6, 3.6, yellow)
        m.side(side, half + .05, -e + 1.4, -e + 3.4, 4.2, top * .68, PALE)
        m.side(side, half + .06, -e + 4, e - nose - .4, 5.2, 5.6, HIGH)
    for y in (-1.8, 1.8):
        m.end(1, e + .05, y - .4, y + .4, 3, 3.7, LAMP)
    m.end(-1, -e - .05, -1.3, 1.3, 2.8, 7.4, SOOT)
    buffers(m, e, -e, 2.1)
    return m


TRUCK_BED, WAGON_BED = (-10.3, 3.8, 3.6), (-10, 10, 3.7)


def load_number(number, step):
    """The model of a truck's or wagon's load, `step` quarters full, as in WorldView.Models.cs."""
    return LOAD + (10000 * step if step < STEPS else 0) + number


MODELS = {3284: bus, 3092: lambda: bus(2), 3476: lambda: bus(3), 2733: carriage, 2905: jubilee, 2913: streamliner, 2921: tank_engine,
          2929: lambda: diesel(False), 2933: lambda: diesel(True),
          2949: lambda: railcar('#c8ccd0', MID, LOW), 2957: lambda: railcar(MID, PALE, STEEL),
          2941: lambda: power_car(paint('speckle', '#303030', '#303030', '#404040', '#383838', '#282828'), 4.6),
          3001: lambda: power_car('#e8e8ec', 8)}
for _truck, _wagon, _cargo in ((3292, 2737, 'coal'), (3348, 2765, 'wood'), (3300, 2741, 'mail'), (3308, 2745, 'oil'),
                              (3316, 2749, 'livestock'), (3324, 2753, 'goods'), (3340, 2761, 'grain'),
                              (3364, 2773, 'iron_ore'), (3356, 2769, 'steel'), (3372, 2777, 'valuables')):
    for _shape, _step in NEWER.items():
        MODELS[_truck + _step] = lambda c=_cargo, k=_shape: truck(c, k)
        if _cargo not in CLOSED:
            for _full in range(1, STEPS + 1):
                MODELS[load_number(_truck + _step, _full)] = lambda c=_cargo, f=_full: load(c, *TRUCK_BED, f)
    MODELS[_wagon] = lambda c=_cargo: wagon(c)
    if _cargo not in CLOSED:
        for _full in range(1, STEPS + 1):
            MODELS[load_number(_wagon, _full)] = lambda c=_cargo, f=_full: load(c, *WAGON_BED, f)

# Monorail and maglev cars: the same bodies, without wheels.
for _base, _kind in ((400000, 'monorail'), (500000, 'maglev')):
    MODELS[_base + 2733] = lambda k=_kind: carriage(k)
    for _wagon, _cargo in ((2737, 'coal'), (2765, 'wood'), (2741, 'mail'), (2745, 'oil'), (2749, 'livestock'),
                           (2753, 'goods'), (2761, 'grain'), (2773, 'iron_ore'), (2769, 'steel'), (2777, 'valuables')):
        MODELS[_base + _wagon] = lambda c=_cargo, k=_kind: wagon(c, k)
