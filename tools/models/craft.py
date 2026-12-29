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
ORANGE = '#e08018'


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
    """Blue hull, a long white house with a red band and the bridge forward of the funnel."""
    m = Model()
    hull(m, 30, 5.6, 2.6, DARK, MID, DECK)
    cabin(m, -10, 7, 4.3, 3.3, 6.6, WHITE, CREAM)
    for s in (1, -1):
        m.side(s, 4.45, -10, 7, 3.4, 4.2, RED)
    cabin(m, 0, 5, 3.3, 6.6, 9.4, WHITE, SHADE)
    funnel(m, -4, 6.6, 6, WHITE, MID)
    for x in (-13.5, 10):
        m.tube('z', (x, 0), 3.3, 9, .3, STEEL, 6)
    return m


def cargo_ship():
    """Open holds, orange cranes between them and the house at the stern."""
    m = Model()
    hull(m, 36, 5.6, 3.4, DARK, MID, DECK)
    cabin(m, -16.5, -9, 4.4, 4.1, 8, WHITE, SHADE)
    cabin(m, -15, -11, 3, 8, 10.6, WHITE, SHADE)
    funnel(m, -15.5, 8, 4.6, WHITE, MID, 1.2)
    for x0 in (-7, 2):
        m.box(x0, x0 + 7.6, -3.8, 3.8, 4.1, 4.5, SOOT, SOOT)
        for s in (1, -1):
            m.box(x0 - .3, x0 + 7.9, s * 3.8, s * 4.2, 4.1, 5.1, STEEL)
    for x in (-8, 1, 11):
        m.tube('z', (x, 0), 4.1, 10, .4, ORANGE, 6)
        m.box(x - .3, x + 4, -.3, .3, 9.4, 10, ORANGE)
    return m


def tanker():
    """A long flat deck of pipes and tanks, with the house at the stern."""
    m = Model()
    hull(m, 38, 5.6, 3.2, DARK, MID, DECK)
    cabin(m, -17.5, -10, 4.4, 3.9, 7.8, WHITE, SHADE)
    cabin(m, -16, -12, 3, 7.8, 10.4, WHITE, SHADE)
    funnel(m, -16.4, 7.8, 4.4, WHITE, MID, 1.2)
    m.box(-9.5, 15, -.5, .5, 4.3, 4.9, PALE)
    for x in (-6, 0, 6):
        for y in (-2.4, 2.4):
            m.tube('x', (y, 4.6), x - 2, x + 2, .8, SHADE, 8, cap=GREY, base=GREY)
    for x in (-3, 9):
        m.box(x - .3, x + .3, -4, 4, 4.9, 5.4, STEEL)
    for y in (-2, 2):
        m.tube('z', (11.5, y), 3.9, 6.6, 1.5, MID, 10, cap=HIGH)
    m.tube('z', (15.5, 0), 3.9, 10, .35, STEEL, 6)
    return m


def hovercraft():
    """A black skirt, white sides with a blue band, a flat grey roof with red fans."""
    m = Model()
    shell(m, -14, 14, 7, [(.1, 1.2, 1.2, SOOT), (1.8, 0, 0, IRON), (2.6, .6, .6, SOOT)], 2.6)
    shell(m, -12, 12, 5.8, [(2.6, 0, 0, MID), (3.6, 0, 0, WHITE), (6.4, .5, .4, GREY)], 1.8)
    for s in (1, -1):
        x = -9
        while x < 8:
            m.side(s, 5.85, x, x + 1.2, 4, 5.2, GLASS)
            x += 2.4
    for x in (-8, 4):
        for y in (-4, 4):
            m.tube('z', (x, y), 6.4, 9.4, .4, REDDARK, 6)
            m.box(x - 1.6, x + 1.6, y - .2, y + .2, 8.8, 9.4, RED)
            m.box(x - .2, x + .2, y - 1.6, y + 1.6, 8.8, 9.4, RED)
    cabin(m, 7, 10, 2.4, 6.4, 8.4, WHITE, CREAM)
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


def plane(length, r, span, chord=5, sweep=3, engines=(), props=0, tail='low', colour=WHITE, belly=SHADE,
          wings=SHADE, fin_colour=MID, stripe=None, tips=None, rear_jets=None, window=True, engine_colour=CREAM):
    """One airliner. `engines`: how far out under each wing jets hang; `props`: propellers in all;
    `rear_jets`: the paint of a pair of engines beside the tail."""
    m = Model()
    rear, nose = -length / 2, length / 2
    z = r + 2.2
    body(m, rear, nose, r, z, colour, belly)
    half, root = span / 2, chord * .6
    wing(m, root, chord, root - sweep, chord * .4, half, z - r * .5, wings, lift=.9)
    tail_z = z + .3
    if tail == 'T':
        tail_z = z + r * .6 + r * 2.1
    wing(m, rear + chord * .75, chord * .55, rear + chord * .75 - sweep * .5 - (1.2 if tail == 'T' else 0), chord * .3,
         half * .4, tail_z, wings)
    fin(m, rear, chord * .95, r * 2.3, z + r * .5, fin_colour)
    if tips:
        for s in (1, -1):
            x = root - sweep
            m.box(x - chord * .4, x, s * half - .25, s * half + .25, z - r * .5 + .9, z - r * .5 + 3, tips)
    for out in engines:
        x = root - sweep * out / half
        for s in (1, -1):
            m.tube('x', (s * out, z - r * .5 - 1), x - 2.6, x + 1.4, r * .42, engine_colour, 8, cap=SOOT, base=IRON)
    if rear_jets:
        for s in (1, -1):
            m.tube('x', (s * (r + .9), z + r * .25), rear + chord * .7, rear + chord * 1.6, r * .45, rear_jets, 8,
                   cap=SOOT, base=IRON)
            m.box(rear + chord * .9, rear + chord * 1.3, s * r * .7, s * (r + .7), z + r * .2, z + r * .35, rear_jets)
    for i in range(props):
        y = (i // 2 + 1) * half * (.52 if props == 2 else .33) * (1 if i % 2 else -1)
        x = root - sweep * abs(y) / half
        m.tube('x', (y, z - r * .5 + .2), x - 2.2, x + 1.2, r * .42, engine_colour, 8)
        propeller(m, x + 1.2, y, z - r * .5 + .2, r * .85)
    if props == 3:
        propeller(m, nose, 0, z - r * .25, r)
    if stripe:
        for s in (1, -1):
            m.side(s, r + .05, rear + length * .2, nose - length * .12, z - r * .35, z - r * .1, stripe)
    if window:
        windows(m, rear + length * .3, nose - length * .2, r, z + r * .15)
    m.box(nose - length * .14, nose - length * .09, -r * .62, r * .62, z + r * .2, z + r * .62, GLASS)
    wheels(m, 0, max(r + .6, engines[0] * .6 if engines else half * .3), z - r * .6, .9)
    return m


def coleman_count():
    return plane(21, 2.1, 30, 4.6, 1.5, props=4, colour=WHITE, belly=MID, stripe=MID, fin_colour=WHITE)


def sampson_u52():
    m = plane(16, 1.9, 24, 4.6, 1.6, props=2, colour=MID, belly=DEEP, wings=CREAM)
    propeller(m, 8, 0, 3.6, 1.8)
    return m


def dart():
    return plane(27, 2, 27, 5.5, 6, tail='T', colour=MID, belly=DARK, rear_jets=LOW)


def luckett_lb10():
    return plane(31, 2.9, 33, 7, 8, engines=(7,), colour=MID, belly=DARK, engine_colour=WHITE)


def darwin_400():
    return plane(31, 2.6, 33, 6.5, 8, engines=(7,), colour=WHITE, stripe=MID, tips=MID, engine_colour=MID)


def cotswald():
    return plane(19, 1.9, 24, 4.2, 3, engines=(4.6,), colour=MID, belly=DARK, tips=LIGHT, engine_colour=SHADE)


def luckett_lb8():
    return plane(21, 2.1, 23, 4.8, 4.5, tail='T', colour=MID, belly=DARK, fin_colour=WHITE, rear_jets=WHITE)


def darwin_300():
    m = plane(34, 3, 36, 8, 10, engines=(6.5, 11.5), colour=MID, belly=DARK, stripe=WHITE, engine_colour=LOW)
    shell(m, 4, 12.5, 2.1, [(7, 0, 0, MID), (8.4, .5, .4, HIGH), (9.2, 1.5, 1, HIGH)], 1.2)
    return m


def haugan():
    """A long needle of a nose and one great triangle of a wing."""
    m = Model()
    z = 4.4
    body(m, -18, 21, 1.6, z, WHITE, SHADE)
    for s in (1, -1):
        ring = [(9, 0, z - 1), (-13, s * 13, z - 1), (-16, s * 13, z - 1), (-16, 0, z - 1)]
        if s < 0:
            ring.reverse()
        m.solid(ring, [(x, y, h + .4) for x, y, h in ring], WHITE, WHITE, SHADE)
        m.side(s, 1.65, -13, 17, z - .3, z + .2, MID)
        m.box(-16.5, -10, s * 3, s * 5.4, z - 2.6, z - 1.1, IRON)
    fin(m, -18, 7, 5.6, z + 1, MID)
    windows(m, -9, 12, 1.6, z + .5)
    m.box(15, 16.6, -.9, .9, z + .7, z + 1.4, GLASS)
    wheels(m, -6, 3.4, z - 1.2, 1)
    return m


def rotorcraft(length, r, colour, belly, blades):
    m = Model()
    z = r + 1.8
    nose, rear = length * .4, -length * .25
    body(m, rear, nose, r, z, colour, belly)
    m.box(rear - length * .35, rear + 1, -.5, .5, z + .2, z + 1.3, colour)
    fin(m, rear - length * .35, 2.2, 3, z + 1, belly)
    m.box(rear - length * .34, rear - length * .29, .7, .9, z - .4, z + 3.4, SOOT)
    m.box(nose - 2.4, nose - 1, -r * .8, r * .8, z - .1, z + r * .6, PANE)
    windows(m, rear + 2, nose - 3, r, z + .2)
    m.tube('z', (.5, 0), z + r - .1, z + r + 1.3, .5, GREY, 8)
    for y in (-r * .8, r * .8):
        m.box(rear + 1, nose - 1, y - .25, y + .25, .2, .6, IRON)
        for x in (rear + 2.5, nose - 3):
            m.box(x, x + .4, y - .2, y + .2, .6, z - r * .6, STEEL)
    return m


def rotor(length, r, blades):
    """The blades of a rotorcraft, which the game turns."""
    m, z = Model(), r + 1.8
    for i in range(blades):
        turn = math.pi * i / blades + .4
        c, s = math.cos(turn), math.sin(turn)
        ring = [(.5 + a * c - b * s, a * s + b * c, z + r + 1.3 + i * .08)
                for a, b in ((-length * .56, -.4), (length * .56, -.4), (length * .56, .4), (-length * .56, .4))]
        m.solid(ring, [(x, y, h + .12) for x, y, h in ring], SOOT, SOOT, SOOT)
    return m


def tricario():
    return rotorcraft(19, 2.2, WHITE, MID, 2)


def guru_x2():
    return rotorcraft(23, 2.7, MID, DARK, 3)


# The craft of the years to come have blunter shapes, as their sprites do.

def pod(m, rear, nose, half, height, z, colour, roof):
    """A rounded hull from `rear` to `nose`."""
    shell(m, rear, nose, half, [(z - height * .5, 2.2, half * .45, colour), (z - height * .15, 0, 0, colour),
                                (z + height * .2, .2, .15, roof), (z + height * .5, 3, half * .5, roof)], half * .4)


def slab(m, corners, z, colour, thick=.6):
    """A wing from one side's outline [(x, y)...], mirrored."""
    for s in (1, -1):
        ring = [(x, s * y, z) for x, y in corners]
        if s < 0:
            ring.reverse()
        m.solid(ring, [(x, y, h + thick) for x, y, h in ring], colour, colour, colour)


def z_shuttle():
    m = Model()
    slab(m, [(8, 0), (-10, 12), (-15, 12), (-13, 0)], 3, MID, .9)
    pod(m, -14, 14, 5, 5.4, 5, CREAM, WHITE)
    for s in (1, -1):
        m.side(s, 5.05, -9, 9, 4.8, 5.9, SOOT)
        m.tube('x', (s * 7.6, 4.4), -13, -5, 1.5, WHITE, 10, cap=IRON, base=SOOT)
    m.box(-4, 8, -.6, .6, 7.6, 8.4, MID)
    wheels(m, 0, 4, 3, 1)
    return m


def a34():
    m = Model()
    slab(m, [(2, 0), (-1, 11), (-9, 17), (-15, 18), (-8, 11), (-9, 0)], 4.2, MID, .9)
    pod(m, -15, 17, 5.2, 6.4, 5.4, DARK, MID)
    for s in (1, -1):
        m.side(s, 5.25, -6, 11, 5.4, 6.6, SOOT)
        m.tube('x', (s * 8, 4.6), -10, -3, 1.2, WHITE, 8, cap=IRON, base=SOOT)
    fin(m, -15, 7, 5, 7.4, HIGH)
    wheels(m, 0, 4, 3, 1)
    return m


def kelling_k1():
    m = plane(27, 2.4, 34, 8, 5, tail='T', colour=MID, belly=DARK, wings=CREAM, engine_colour=WHITE, engines=(6, 10.5))
    for s in (1, -1):
        m.tube('x', (s * 6.8, 11), -14, -9, .7, WHITE, 8)
    return m


def fat_body(nose_colour):
    m = Model()
    slab(m, [(3, 0), (-9, 10), (-14, 10), (-12, 0)], 2.8, MID, .8)
    pod(m, -15, 8, 5, 6.4, 5.2, SHADE, CREAM)
    pod(m, 3, 15, 4.2, 5, 4.6, nose_colour, WHITE)
    for s in (1, -1):
        m.side(s, 5.05, -11, 3, 4.4, 5.4, SOOT)
        m.side(s, 5.05, -11, 3, 6, 6.6, MID)
        for y in (6.2, 8):
            m.tube('x', (s * y, 2.2), -12, -7, .8, CREAM, 8, cap=SOOT, base=IRON)
    fin(m, -15, 7, 5.4, 7.6, MID)
    wheels(m, -1, 3.5, 2.4, 1)
    return m


def kelling_k6():
    m = fat_body(CREAM)
    m.box(-4, 12, -.6, .6, 7.4, 8, MID)
    return m


def kelling_k7():
    m = fat_body(WHITE)
    for y in (-2.6, 2.6):
        m.box(-2, 6, y - .4, y + .4, 8, 8.6, HIGH)
    return m


def darwin_700():
    """A flying wing: one white crescent with a blue spine."""
    m = Model()
    slab(m, [(13, 0), (10, 8), (3, 15), (-9, 18), (-5, 10), (-11, 0)], 3.2, CREAM, 1.1)
    pod(m, -12, 15, 2.8, 4.2, 4.8, MID, HIGH)
    m.box(7, 11, -1.4, 1.4, 6.8, 7.3, GLASS)
    for s in (1, -1):
        m.box(-9, -5, s * 3.6, s * 5.6, 2.2, 3.2, IRON)
    wheels(m, 0, 3.5, 3.2, 1)
    return m


def hyperdart():
    m = Model()
    slab(m, [(4, 0), (-10, 13), (-14, 12), (-10, 0)], 3.4, WHITE, .7)
    pod(m, -12, 3, 3.8, 5.6, 5, SHADE, CREAM)
    pod(m, -1, 14, 3.4, 5, 4.8, MID, HIGH)
    m.box(8, 10.6, -2, 2, 6.4, 7.4, GLASS)
    fin(m, -12, 5, 4.6, 6.8, CREAM)
    slab(m, [(-10, 0), (-13, 5.5), (-15, 5.5), (-13, 0)], 11, CREAM, .5)
    wheels(m, 0, 3, 3, 1)
    return m


def dinger_200():
    """Three round blue hulls abreast and a frame for a tail."""
    m = Model()
    slab(m, [(1, 0), (-7, 14), (-11, 14), (-7, 0)], 3, CREAM, .7)
    pod(m, -8, 15, 3.2, 6, 5.6, DARK, MID)
    for y in (-4.6, 4.6):
        m.tube('x', (y, 4.4), -7, 7, 2.8, DARK, 10, cap=MID, base=IRON)
        m.tube('x', (y, 4.4), 7, 9.4, 2.8, MID, 10, r1=1.2, cap=HIGH)
    for y in (-3, 3):
        m.box(-15, -5, y - .4, y + .4, 6.4, 7, DARK)
        m.box(-15, -13.8, y - .4, y + .4, 7, 11, DARK)
    m.box(-15, -13.8, -3.4, 3.4, 10.4, 11.2, MID)
    wheels(m, 0, 4.6, 2, .9)
    return m


def dinger_1000():
    """Three long needles over a swept white wing."""
    m = Model()
    slab(m, [(3, 0), (-11, 16), (-15, 15), (-11, 0)], 3.2, WHITE, .7)
    for y, ahead, z in ((0, 4, 5.4), (-5.6, 0, 4.4), (5.6, 0, 4.4)):
        m.tube('x', (y, z), -14 + ahead, 10 + ahead, 1.8, DARK, 10, cap=MID, base=IRON)
        m.tube('x', (y, z), 10 + ahead, 18 + ahead, 1.8, MID, 10, r1=.2)
        fin(m, -15 + ahead, 6, 4.4, z + 1.4, DARK)
    m.box(9, 12, -1, 1, 6.9, 7.6, GLASS)
    wheels(m, -2, 5.6, 2.8, 1)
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
VEHICLES = {603813: lambda: rotor(19, 2.2, 2), 603893: lambda: rotor(23, 2.7, 3), 300001: tram,
            3669: tanker, 3677: cargo_ship, 3685: ferry, 3693: hovercraft,
            3741: luckett_lb8, 3749: darwin_300, 3757: haugan, 3765: coleman_count, 3773: sampson_u52,
            3781: dart, 3789: luckett_lb10, 3797: darwin_400, 3805: cotswald, 3813: tricario,
            3821: hyperdart, 3829: dinger_200, 3837: dinger_1000, 3845: z_shuttle, 3853: a34,
            3861: kelling_k1, 3869: kelling_k6, 3877: kelling_k7, 3885: darwin_700, 3893: guru_x2}
THINGS = {300010: hangar, 300011: terminal, 300012: control_tower, 300013: helipad, 300014: quay,
          300015: ship_depot, 300016: tram_depot, 300017: lock, 300018: buoy}
