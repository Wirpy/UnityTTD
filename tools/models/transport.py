"""Trams, ships and aircraft, and the things they call at.

Ships, aircraft and buildings follow their OpenGFX sprites (ships01.png, the aircraft sheets,
airports.png, airport-hangar.png, tramtracks_bare_depot.png and buoy_map.png). OpenGFX has no
tram of its own, so the tram is designed here to sit beside the first bus.
"""
import math
from kit import Model, paint, TILE
from vehicles import shell, wheel, GLASS, PANE, LAMP, TAIL, IRON, SOOT, GREY, STEEL, PALE, DEEP, DARK, LOW, MID, HIGH, LIGHT

WHITE, CREAM, SHADE, RED, REDDARK = '#e8e8e8', '#d0d0d0', '#a8a8a8', '#c02020', '#801010'
HULL = paint('planks', '#282828', '#303030', '#202020')
DECK = paint('planks', '#886820', '#785818', '#947428')
CONCRETE = paint('speckle', '#909090', '#9c9c9c', '#848484', '#a8a8a8')
BRICK = paint('brick', '#8c3c28', '#9c4830', '#7c3420')
STRIPE = paint('tiles', '#3878bc', '#4898d8', '#285ca4')
METAL = paint('ribs', '#b8bcc4', '#a8acb4', '#c8ccd4')
GREEN = '#2c5c30'


def hull(m, length, half, depth, colour, rim, deck, bow=8):
    """A hull with a pointed bow towards +x and a square stern, sitting in the water at z = 0."""
    back, front = -length / 2, length / 2

    def ring(z, inset):
        w = half - inset
        return [(back + inset, -w, z), (front - bow, -w, z), (front - inset, 0, z), (front - bow, w, z), (back + inset, w, z)]
    m.solid(ring(0, 1.1), ring(depth, 0), colour)
    m.solid(ring(depth, 0), ring(depth + .7, 0), rim, deck)


def funnel(m, x, z, h, body, band, r=1.5):
    m.tube('z', (x, 0), z, z + h, r, body, 10)
    m.tube('z', (x, 0), z + h * .62, z + h * .84, r + .12, band, 10)
    m.tube('z', (x, 0), z + h, z + h + .2, r * .7, SOOT, 8)


def cabin(m, x0, x1, half, z0, z1, colour, roof, window=GLASS):
    m.box(x0, x1, -half, half, z0, z1, colour, roof)
    for s in (1, -1):
        x = x0 + .8
        while x + 1.6 < x1:
            m.side(s, half + .08, x, x + 1.3, z0 + (z1 - z0) * .35, z1 - .6, window)
            x += 2.2
    for s, x in ((1, x1), (-1, x0)):
        m.end(s, x + s * .08, -half + .7, half - .7, z0 + (z1 - z0) * .35, z1 - .6, window)


def ferry():
    m = Model()
    hull(m, 30, 5.6, 2.6, RED, WHITE, DECK)
    cabin(m, -12, 6, 4.3, 3.3, 6.6, WHITE, CREAM)
    cabin(m, -8, 3, 3.3, 6.6, 9.4, WHITE, SHADE)
    funnel(m, -5, 9.4, 4.5, WHITE, RED)
    for x in (-13.5, 8):
        m.tube('z', (x, 0), 3.3, 7.5, .3, STEEL, 6)
    return m


def coaster():
    m = Model()
    hull(m, 34, 5.4, 3.4, HULL, REDDARK, CONCRETE)
    cabin(m, -15.5, -8, 4.2, 4.1, 7.6, WHITE, SHADE)
    cabin(m, -14, -10, 2.8, 7.6, 10, WHITE, SHADE)
    funnel(m, -14.6, 7.6, 5, IRON, RED, 1.2)
    for x0 in (-6, .5, 7):
        m.box(x0, x0 + 5, -3.4, 3.4, 4.1, 5.2, GREEN, '#3c7440')
    m.tube('z', (13, 0), 4.1, 10, .35, STEEL, 6)
    return m


def hovercraft():
    m = Model()
    shell(m, -13, 13, 6.4, [(.1, 1.2, 1.2, SOOT), (1.6, 0, 0, IRON), (2.6, .6, .6, SOOT)], 2.6)
    shell(m, -9, 9, 4.4, [(2.6, 0, 0, WHITE), (4, .1, .1, PANE), (5.6, .5, .4, WHITE), (6.3, 1.6, 1.2, CREAM)], 1.6)
    for y in (-3, 3):
        m.box(-12, -10.4, y - .4, y + .4, 2.6, 7, SHADE)
        m.tube('x', (y, 8), -12.2, -10, 2.3, IRON, 12, cap=GREY, base=GREY)
        m.box(-9.9, -9.7, y - 2, y + 2, 7.8, 8.2, PALE)
    return m


def freighter():
    m = Model()
    hull(m, 40, 6.2, 4, REDDARK, HULL, '#8c3c28')
    cabin(m, -19, -11, 5, 4.7, 9, WHITE, SHADE)
    cabin(m, -17.5, -13, 3.4, 9, 11.8, WHITE, SHADE)
    funnel(m, -17.8, 9, 5.4, DARK, WHITE, 1.4)
    for x in (-6, 2, 10):
        m.tube('z', (x, 0), 4.7, 6.1, 3, SHADE, 12, cap=CREAM)
    m.box(-9, 16, -.5, .5, 6.1, 6.6, PALE)
    m.tube('z', (15, 0), 4.7, 11, .35, STEEL, 6)
    return m


# ---- aircraft: a round body along x with flat wings

def body(m, rear, nose, r, z, colour=WHITE, belly=SHADE):
    def ring(x, k, rise=0):
        return (x, [(r * k * math.cos(a), z + rise + r * k * math.sin(a)) for a in
                    (math.radians(d) for d in (247.5, 202.5, 157.5, 112.5, 67.5, 22.5, -22.5, -67.5, -112.5))])
    length = nose - rear
    sections = [ring(rear, .18, r * .55), ring(rear + length * .24, .85, r * .12), ring(rear + length * .4, 1),
                ring(nose - length * .2, 1), ring(nose - length * .07, .72, -r * .08), ring(nose, .2, -r * .25)]
    m.loft(sections, [belly, colour, colour, colour, colour, colour, belly, belly], front=colour, back=colour)


def wing(m, root, chord, tip, tip_chord, span, z, colour, thick=.45, lift=0):
    """Both wings, swept from the root's leading edge at `root` to the tip's at `tip`."""
    for s in (1, -1):
        low = [(root, 0, z), (tip, s * span, z + lift), (tip - tip_chord, s * span, z + lift), (root - chord, 0, z)]
        if s < 0:
            low.reverse()
        m.solid(low, [(x, y, h + thick) for x, y, h in low], colour, colour, colour)


def fin(m, rear, chord, height, z, colour):
    ring = [(rear + chord, -.3, z), (rear + chord, .3, z), (rear, .3, z), (rear, -.3, z)]
    top = [(rear + chord * .35, -.15, z + height), (rear + chord * .35, .15, z + height),
           (rear - .6, .15, z + height), (rear - .6, -.15, z + height)]
    m.solid(ring, top, colour, colour)


def windows(m, x0, x1, r, z):
    for s in (1, -1):
        x = x0
        while x < x1:
            m.side(s, r + .02, x, x + .6, z - .1, z + .7, DEEP)
            x += 1.3


def wheels(m, x, y, top, r=.9):
    for s in (1, -1):
        m.box(x - .2, x + .2, s * y - .2, s * y + .2, r, top, STEEL)
        wheel(m, x, s * (y + .5), r)


def propeller(m, x, y, z, r):
    m.tube('x', (y, z), x, x + .8, .45, IRON, 8)
    m.box(x + .5, x + .65, y - .18, y + .18, z - r, z + r, SOOT)
    m.box(x + .5, x + .65, y - r, y + r, z - .18, z + .18, SOOT)


def twin_prop():
    m = Model()
    z = 3.8
    body(m, -10, 10, 2, z, MID, PALE)
    wing(m, 3, 5, 1, 2.6, 13, z - .8, CREAM, lift=.7)
    wing(m, -7, 3, -8.4, 1.6, 5, z + .2, CREAM)
    fin(m, -10, 3.6, 4.4, z + .8, MID)
    for y in (-4.6, 4.6):
        m.tube('x', (y, z - .5), .2, 4.6, 1.1, MID, 10)
        propeller(m, 4.6, y, z - .5, 2.1)
    windows(m, -5, 4, 2, z)
    m.box(7.2, 8, -1.3, 1.3, z + .5, z + 1.3, GLASS)
    wheels(m, 2.4, 4.6, z - 1, .9)
    return m


def airliner():
    m = Model()
    z = 4.4
    body(m, -13.5, 13.5, 2.5, z)
    wing(m, 3, 6, .5, 2.6, 17, z - 1, SHADE, lift=1)
    wing(m, -9.5, 3.6, -11.2, 1.8, 6.5, z + .5, SHADE)
    fin(m, -13.5, 4.6, 6, z + 1.2, MID)
    for y in (-9.5, -4.8, 4.8, 9.5):
        m.tube('x', (y, z - .6), 0, 3.8, .95, CREAM, 8)
        propeller(m, 3.8, y, z - .6, 1.9)
    for s in (1, -1):
        m.side(s, 2.55, -10, 10.5, z - .9, z - .4, MID)
    windows(m, -8, 8, 2.5, z + .3)
    m.box(10.4, 11.4, -1.6, 1.6, z + .6, z + 1.5, GLASS)
    wheels(m, 1, 4.8, z - 1.4, 1)
    return m


def jet():
    m = Model()
    z = 5
    body(m, -16, 17, 2.9, z, WHITE, MID)
    wing(m, 5, 8, -6, 2.6, 17, z - 1.2, MID, lift=1.4)
    wing(m, -10, 4.6, -15, 1.8, 7.5, z + .6, MID)
    fin(m, -16, 6.4, 7.6, z + 1.4, MID)
    for s in (1, -1):
        for y, x in ((5.6, .2), (10.4, -3.6)):
            m.tube('x', (s * y, z - 2), x - 2, x + 3, 1.15, CREAM, 10, cap=SOOT, base=IRON)
        m.side(s, 2.95, -12, 13, z - .5, z, HIGH)
    windows(m, -10, 11, 2.9, z + .5)
    m.box(13.4, 14.4, -1.7, 1.7, z + .9, z + 1.8, GLASS)
    wheels(m, -1, 3, z - 2.2, 1.1)
    return m


def helicopter():
    m = Model()
    z = 4.4
    body(m, -5.5, 8, 2.6, z, WHITE, MID)
    m.box(-13, -4.6, -.55, .55, z + .2, z + 1.4, MID)
    fin(m, -13, 2.2, 3.2, z + 1, MID)
    m.box(-12.8, -12.2, .7, .9, z - .4, z + 3.6, SOOT)
    m.box(5.6, 7, -2.1, 2.1, z - .1, z + 1.5, PANE)
    windows(m, -2, 4, 2.6, z + .3)
    m.tube('z', (1, 0), z + 2.5, z + 3.9, .5, GREY, 8)
    for turn in (0, math.pi / 2):
        c, s = math.cos(turn + .4), math.sin(turn + .4)
        ring = [(1 + a * c - b * s, a * s + b * c, z + 3.9 + turn * .05) for a, b in ((-12, -.45), (12, -.45), (12, .45), (-12, .45))]
        m.solid(ring, [(x, y, h + .12) for x, y, h in ring], SOOT, SOOT, SOOT)
    for y in (-2, 2):
        m.box(-4, 6, y - .25, y + .25, .2, .6, IRON)
        for x in (-2, 3.5):
            m.box(x, x + .4, y - .2, y + .2, .6, z - 1.6, STEEL)
    return m


def tram():
    """As long as a bus and a half, on two bogies, with a pole to the wire."""
    m = Model()
    half, rear, nose = 3.6, -13, 13
    shell(m, rear, nose, half, [(1.6, .2, .1, MID), (4.2, 0, 0, MID), (7.6, .1, .05, LIGHT), (8.4, .4, .3, PALE), (9.6, 2.2, 1.8, GREY)], 1.6)
    m.box(rear + 1, nose - 1, -half + .5, half - .5, .9, 1.7, SOOT)
    for s in (1, -1):
        for x in (-10.8, -6.6, -2.4, 1.8, 6):
            m.side(s, half + .06, x - .2, x + 3.8, 4.4, 7.2, DARK)
            m.side(s, half + .12, x, x + 3.6, 4.6, 7, PANE)
        m.side(s, half + .08, rear + 2, nose - 2, 3.4, 3.8, LIGHT)
        for x in (-10, -7.4, 7.4, 10):
            wheel(m, x, s * (half - .5), 1.1, STEEL, 10)
    for s, x in ((1, nose), (-1, rear)):
        m.end(s, x + s * .06, -1.9, 1.9, 4.4, 7.2, GLASS)
        for y in (-2.2, 2.2):
            m.tube('x', (y, 2.7), *sorted((x, x + s * .3)), .45, LAMP if s > 0 else TAIL, 8)
    m.box(-1, 1, -1, 1, 9.6, 10.1, IRON)
    for x0, x1, z0, z1 in ((0, -3, 10.1, 12), (-3, 0, 12, 13.6)):
        ring = [(x0, -.12, z0), (x0 + .3, -.12, z0), (x0 + .3, .12, z0), (x0, .12, z0)]
        m.solid(ring, [(x + x1 - x0, y, z1) for x, y, _ in ring], IRON, IRON)
    m.box(-.15, .15, -2, 2, 13.6, 13.85, STEEL)
    return m


# ---- things that stand still. These use tile corners 0..TILE; their front faces +x.

T = TILE


def arched(m, x0, x1, y0, y1, wall, rise, roof, end):
    """A shed with walls along x and a curved roof, open at the front (+x)."""
    m.box(x0, x1, y0, y0 + 1.5, 0, wall, METAL)
    m.box(x0, x1, y1 - 1.5, y1, 0, wall, METAL)
    steps = [(y0 + (y1 - y0) * (1 - math.cos(math.pi * i / 6)) / 2, wall + rise * math.sin(math.pi * i / 6)) for i in range(7)]
    for i, ((a, za), (b, zb)) in enumerate(zip(steps, steps[1:])):
        colour = roof[i % len(roof)]
        m.face([(x0, a, za), (x1, a, za), (x1, b, zb), (x0, b, zb)], colour, (0, a + b - y0 - y1, 1))
        m.face([(x0, a, za - .6), (x1, a, za - .6), (x1, b, zb - .6), (x0, b, zb - .6)], IRON, (0, y0 + y1 - a - b, -1))
    m.face([(x0, y, z) for y, z in steps], end, (-1, 0, 0))
    m.face([(x0 + .2, y, z) for y, z in steps], IRON, (1, 0, 0))
    for (a, za), (b, zb) in zip(steps, steps[1:]):
        m.face([(x1, a, za), (x1, b, zb), (x1, b, zb - 1.6), (x1, a, za - 1.6)], WHITE, (1, 0, 0))


def hangar():
    m = Model()
    arched(m, 5, T - 5, 5, T - 5, 10, 9, (METAL, STRIPE, METAL), METAL)
    return m


def terminal():
    m = Model()
    m.box(6, T - 8, 3, T - 3, 0, 14, CREAM, CONCRETE)
    for z in (3, 8):
        m.face([(T - 7.9, 5, z), (T - 7.9, T - 5, z), (T - 7.9, T - 5, z + 3.2), (T - 7.9, 5, z + 3.2)], PANE, (1, 0, 0))
        m.face([(5.9, 5, z), (5.9, T - 5, z), (5.9, T - 5, z + 3.2), (5.9, 5, z + 3.2)], PANE, (-1, 0, 0))
    m.box(T - 8, T - 3, 12, T - 12, 5.4, 6.2, MID)
    m.box(12, 24, 12, T - 14, 14, 17.5, SHADE, MID)
    return m


def control_tower():
    m = Model()
    c = (T / 2, T / 2)
    m.tube('z', c, 0, 3, 9, CONCRETE, 12)
    m.tube('z', c, 3, 24, 4, CREAM, 12)
    m.tube('z', c, 24, 26, 5, SHADE, 12, r1=7.5)
    m.tube('z', c, 26, 30, 7.5, PANE, 12, r1=8.5)
    m.tube('z', c, 30, 31.5, 9, WHITE, 12, cap=GREY)
    m.tube('z', c, 31.5, 38, .4, RED, 6)
    return m


def helipad():
    m = Model()
    m.box(3, T - 3, 3, T - 3, 0, 1.2, CONCRETE)
    z, c = 1.25, T / 2
    for x0, x1, y0, y1 in ((-7, 7, -6, -3.4), (-7, 7, 3.4, 6), (-1.3, 1.3, -3.4, 3.4)):
        m.face([(c + x0, c + y0, z), (c + x1, c + y0, z), (c + x1, c + y1, z), (c + x0, c + y1, z)], WHITE, (0, 0, 1))
    return m


def quay():
    """A dock: a shed and a crane on land, and a jetty reaching out over the water in front."""
    m = Model()
    m.box(2, T - 1, 2, T - 2, 0, 1.6, CONCRETE)
    m.box(5, 19, 6, 24, 1.6, 10, BRICK)
    m.face([(5, 6, 10), (19, 6, 10), (19, 15, 14), (5, 15, 14)], STRIPE, (0, -1, 2))
    m.face([(5, 15, 14), (19, 15, 14), (19, 24, 10), (5, 24, 10)], STRIPE, (0, 1, 2))
    for x in (5, 19):
        m.face([(x, 6, 10), (x, 15, 14), (x, 24, 10)], BRICK, (x - 12, 0, 0))
    m.tube('z', (T - 12, T - 10), 1.6, 18, 1, '#c8a020', 8)
    m.box(T - 12.6, T + 4, T - 10.6, T - 9.4, 16.6, 17.8, '#c8a020')
    m.box(T + 2.8, T + 3.2, T - 10.2, T - 9.8, 8, 16.6, IRON)
    m.box(T - 1, T + 14, T / 2 - 6, T / 2 + 6, .6, 1.8, DECK)
    for x in (T + 2, T + 12):
        for y in (T / 2 - 5.4, T / 2 + 5.4):
            m.tube('z', (x, y), -3, 3.4, .9, IRON, 8)
    for y in (8, 16, 24, 32):
        m.tube('z', (T - 3, y), 1.6, 3.4, .8, SOOT, 8)
    return m


def ship_depot():
    """A covered slip in the water, open at both ends."""
    m = Model()
    for y0, y1 in ((3, 9), (T - 9, T - 3)):
        m.box(3, T - 3, y0, y1, -2, 3, CONCRETE)
        for x in (5, T / 2, T - 5):
            m.box(x - 1, x + 1, y0 + 2, y0 + 4, 3, 13, STEEL)
    m.face([(3, 3, 13), (T - 3, 3, 13), (T - 3, T / 2, 19), (3, T / 2, 19)], STRIPE, (0, -1, 2))
    m.face([(3, T / 2, 19), (T - 3, T / 2, 19), (T - 3, T - 3, 13), (3, T - 3, 13)], STRIPE, (0, 1, 2))
    for x, s in ((3, -1), (T - 3, 1)):
        m.face([(x, 3, 13), (x, T / 2, 19), (x, T - 3, 13)], WHITE, (s, 0, 0))
        m.face([(x - s * .3, 3, 13), (x - s * .3, T / 2, 19), (x - s * .3, T - 3, 13)], SHADE, (-s, 0, 0))
    return m


def tram_depot():
    """Brick walls, a tall door at the front and a blue roof with a gantry, as the bare depot."""
    m = Model()
    m.box(4, T - 6, 5, 9, 0, 13, BRICK)
    m.box(4, T - 6, T - 9, T - 5, 0, 13, BRICK)
    m.box(4, 8, 9, T - 9, 0, 13, BRICK)
    m.box(3, T - 5, 4, T - 4, 13, 15, STRIPE, STRIPE, IRON)
    m.box(10, T - 14, 12, T - 12, 15, 17.5, STRIPE, SHADE)
    for x in (12, T - 18):
        for y in (14, T - 14):
            m.box(x, x + 1.2, y, y + 1.2, 17.5, 24, '#886820')
        m.box(x, x + 1.2, 14, T - 12.8, 24, 25.2, '#c8a020')
    m.box(T - 6.4, T - 6, 9, T - 9, 11, 13, CREAM)
    return m


def lock():
    """Stone walls along both sides of the channel and a pair of gates at each end."""
    m = Model()
    for y0, y1 in ((2, 8), (T - 8, T - 2)):
        m.box(0, T, y0, y1, -1, 14, CONCRETE, PALE)
    for x in (3, T - 5):
        for y0, y1 in ((8, T / 2), (T / 2, T - 8)):
            m.box(x, x + 2, y0, y1, 0, 13 if x > T / 2 else 7, DECK, IRON)
        for y in (3, T - 7):
            m.box(x, x + 2, y, y + 4, 14, 17, '#c8a020')
    return m


def buoy():
    m = Model()
    c = (T / 2, T / 2)
    m.tube('z', c, -1, 2.5, 4.4, IRON, 12)
    m.tube('z', c, 2.5, 7, 3.8, RED, 12, r1=2.4)
    m.tube('z', c, 7, 9, 2.4, WHITE, 12, r1=1.8)
    m.tube('z', c, 9, 12, 1.8, RED, 12, r1=.9)
    m.tube('z', c, 12, 15, .3, IRON, 6)
    m.tube('z', c, 15, 16.4, .8, LAMP, 8)
    return m


# Numbers of the sprites the vehicles follow; the tram and the buildings have their own.
VEHICLES = {300001: tram, 3669: ferry, 3677: coaster, 3685: hovercraft, 3693: freighter,
            3733: twin_prop, 3741: airliner, 3749: jet, 3805: helicopter}
THINGS = {300010: hangar, 300011: terminal, 300012: control_tower, 300013: helipad, 300014: quay,
          300015: ship_depot, 300016: tram_depot, 300017: lock, 300018: buoy}
