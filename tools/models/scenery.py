"""What the game used to draw as plain shapes: block signals, waypoints, one-way arrows, the
company statue, rocks and rough ground, electric masts, aqueducts, tram rails, runways, road
works and what disasters bring.

As in transport.py, the origin is the middle of a tile (or of the thing), +x is along the road,
track or runway, y is the left, and heights are above the ground.
"""
import math, random
from engines import WIRE
from industries import beam
from kit import Model, TILE, paint, up
from transport import (ASPHALT, CONCRETE, GRASS, HALF, LINE, LINE_TOP, OWN, RAIL, ROAD, ROAD_TOP,
                       LEVEL, BLUE, DEEP, DARK, STEEL, flat, strip)

BLOCK_SIGNAL, SIGNAL_BOARD = OWN + 100, OWN + 120
SEMAPHORE = OWN + 190
RAIL_WAYPOINT, ROAD_WAYPOINT, ONE_WAY = OWN + 130, OWN + 131, OWN + 132
ROCKS, MORE_ROCKS, ROUGH, MORE_ROUGH = 4023, OWN + 140, 4000, OWN + 141
MAST = OWN + 150
AQUEDUCT, AQUEDUCT_END, AQUEDUCT_PIER = OWN + 160, OWN + 161, OWN + 162
TRAM_BED, TRAM_ARM, TRAM_RAILS = OWN + 170, OWN + 171, OWN + 172
RUNWAY, THRESHOLD, APRON = 2645, 2649, OWN + 180
STATUE, ROAD_WORKS, WRECK, SUB_SMALL, SUB_LARGE = 2632, 1414, 3907, 3910, 3914

# Entry, exit and combo signals are told apart by the colour of the band on the post.
BANDS = {1: '#e8e8e8', 2: '#e8b820', 3: '#3878bc', 4: '#c040b0'}       # by SignalType

BRICK = paint('brick', '#944838', '#8c4030', '#a05040', '#803828')
STONE = paint('brick', '#8c8c8c', '#7c7c7c', '#989898', '#848484', '#6c6c6c')
TILES = paint('tiles', '#882c1c', '#9c3824', '#742014')
TARMAC = paint('speckle', '#484848', '#404040', '#505050', '#444444', '#585858')
WATER = paint('speckle', '#4c70a8', '#4468a0', '#5478b0', '#486ca4')
EARTH = paint('speckle', '#4c2c10', '#583410', '#402408', '#60401c')
ROCK = ['#949494', '#808080', '#a8a8a8', '#6c6c6c']
TUFT = ['#2c5010', '#386014', '#244408', '#446c1c']


def block_signal(kind, green):
    """A signal with a square head and hood over each lamp, lamps towards -x, a band on the post."""
    m, y, z = Model(), -10, up(10)
    m.tube('z', (0, y), 0, z, .5, '#8c8c8c', 8)
    m.tube('z', (0, y), z * .45, z * .45 + 2.6, .8, BANDS[kind], 8)
    m.box(-1.4, 1.4, y - 1.4, y + 1.4, 0, 1, '#747474')
    m.box(-.9, .9, y - 1.8, y + 1.8, z, z + 6.4, '#181818', BANDS[kind], '#101010')
    for middle, lit, dull, on in ((z + 1.7, '#ff2010', '#481008', not green), (z + 4.6, '#40f020', '#103c10', green)):
        colour = lit if on else dull
        m.end(-1, -.96, y - 1, y + 1, middle - 1, middle + 1, colour)
        m.box(-1.9, -.9, y - 1.3, y + 1.3, middle + 1.05, middle + 1.3, '#101010', base='#101010')
    return m


def signal_board():
    """The no-entry board on the back of a one-way signal."""
    m, y, z = Model(), -10, up(10)
    m.box(.5, .8, y - 1.9, y + 1.9, z - 4.6, z - .8, '#c02818', base='#801808')
    m.end(1, .86, y - 1.4, y + 1.4, z - 3.1, z - 2.3, LINE)
    return m


def semaphore(kind, green):
    """An old arm signal: the arm stands out level at red and drops at green. A lamp faces -x.
    Kinds after the first, the path signal, have a band on the post as the block signals do."""
    m, y, z = Model(), -10, up(10)
    m.tube('z', (0, y), 0, z + 6.6, .45, '#d8d8d8', 8)
    m.tube('z', (0, y), z + 6.6, z + 7.4, .65, '#282828', 8)
    if kind:
        m.tube('z', (0, y), z * .45, z * .45 + 2.6, .8, BANDS[kind], 8)
    m.box(-1.4, 1.4, y - 1.4, y + 1.4, 0, 1, '#747474')
    # The arm, pivoted on the post and reaching away from the track.
    pivot, a = z + 4.8, math.radians(-50 if green else 0)
    def at(x, along, above):
        return x, y - along * math.cos(a) + above * math.sin(a), pivot + along * math.sin(a) + above * math.cos(a)
    for start, end, colour in ((0, 3.6, '#d02010'), (3.6, 4.6, '#f0f0f0'), (4.6, 6, '#d02010')):
        for x, out in ((-.9, -1), (-.5, 1)):
            m.face([at(x, start, -.9), at(x, end, -.9), at(x, end, .9), at(x, start, .9)], colour, (out, 0, 0))
        for above in (-.9, .9):
            m.face([at(-.9, start, above), at(-.9, end, above), at(-.5, end, above), at(-.5, start, above)], colour,
                   (0, above * math.sin(a), above * math.cos(a)))
    m.end(-1, -1, y - .8, y + .8, z + 1.2, z + 2.8, '#40f020' if green else '#ff2010')
    m.box(-.9, -.2, y - 1.1, y + 1.1, z + .9, z + 3.1, '#181818')
    return m


def rail_waypoint():
    """A small brick signal house with a red roof on one side of the track, a post on the other."""
    m = Model()
    x0, x1, y0, y1 = -10, 10, 11.5, 19
    m.box(x0, x1, y0, y1, 0, 5.5, STONE)
    m.box(x0, x1, y0, y1, 5.5, 13, BRICK)
    for y, look in ((y0 - .08, -1), (y1 + .08, 1)):
        for i in range(4):
            a = x0 + 1.2 + i * 4.6
            m.face([(a, y, 7.6), (a + 3.4, y, 7.6), (a + 3.4, y, 11.4), (a, y, 11.4)], '#5c78b0', (0, look, 0))
    m.face([(x0 + 2, y0 - .12, 0), (x0 + 5, y0 - .12, 0), (x0 + 5, y0 - .12, 5.2), (x0 + 2, y0 - .12, 5.2)], '#4c2810', (0, -1, 0))
    mid = (y0 + y1) / 2
    for side, edge in ((-1, y0 - 1), (1, y1 + 1)):
        m.face([(x0 - 1, edge, 12.6), (x1 + 1, edge, 12.6), (x1 + 1, mid, 17.5), (x0 - 1, mid, 17.5)], TILES, (0, side, 1))
    for x, s in ((x0, -1), (x1, 1)):
        m.face([(x, y0, 13), (x, y1, 13), (x, mid, 17.2)], BRICK, (s, 0, 0))
    m.tube('z', (4, -13), 0, 11, .45, '#8c8c8c', 8)               # across the track
    m.box(3.4, 4.6, -14.2, -11.8, 8.6, 11.6, '#e8e8e8', '#8c8c8c')
    m.box(-4, -.5, -15, -12, 0, 3.6, '#a8a8a8', '#c8c8c8')
    return m


def road_waypoint():
    """A blue board on a post at either side, with a dashed line across the road between them."""
    m = Model()
    for s in (1, -1):
        m.tube('z', (0, s * 16), 0, 10, .55, '#484848', 8)
        m.box(-.8, .8, s * 14.2, s * 17.8, 8.5, 14, BLUE, '#4898d8', DEEP)
        for x, look in ((-.86, -1), (.86, 1)):
            m.end(look, x, s * 16 - 1.1, s * 16 + 1.1, 11, 11.8, LINE)
    for i in range(7):
        y = -ROAD + 2 * ROAD * (i + .5) / 7
        flat(m, [(-1, y - 1), (1, y - 1), (1, y + 1), (-1, y + 1)], LINE_TOP + .05, BLUE)
    return m


def one_way():
    """A white arrow in each half of the road, both pointing along +x."""
    m = Model()
    for y in (-6, 6):
        strip_y = lambda x0, x1, w: flat(m, [(x0, y - w), (x1, y - w), (x1, y + w), (x0, y + w)], LINE_TOP + .1, LINE)
        strip_y(-8, 2, .9)
        flat(m, [(2, y - 3), (9, y), (2, y + 3)], LINE_TOP + .1, LINE)
    return m


def statue():
    """2632: a stepped stone plinth and column with the company's figure on top."""
    m = Model()
    for half, z0, z1 in ((9, 0, 2), (7, 2, 4), (5, 4, 9)):
        m.box(-half, half, -half, half, z0, z1, STONE, '#c8c8b8')
    m.solid([(-4, -4, 9), (4, -4, 9), (4, 4, 9), (-4, 4, 9)], [(-2.2, -2.2, 15), (2.2, -2.2, 15), (2.2, 2.2, 15), (-2.2, 2.2, 15)], STONE, '#d8d8c8')
    m.box(-1.8, 1.8, -1.8, 1.8, 15, 24, STONE)
    m.box(-2.6, 2.6, -2.6, 2.6, 24, 25.4, '#d8d8c8')
    for y in (-.9, .9):                                           # the figure, one arm raised
        m.tube('z', (0, y), 25.4, 29.4, .7, DEEP, 6)
    m.tube('z', (0, 0), 29.4, 34, 1.5, BLUE, 8, 2)
    m.tube('z', (0, 0), 34.2, 36.6, 1.2, BLUE, 8)
    beam(m, (0, 1.8, 33.2), (.5, 4.2, 37.5), .55, BLUE)
    beam(m, (0, -1.8, 33.2), (.3, -2.8, 29), .55, BLUE)
    return m


def rocks(seed, count=5):
    """4023: grey boulders lying about the tile."""
    m, rnd = Model(), random.Random(seed)
    for _ in range(count):
        x, y, r = rnd.uniform(-16, 16), rnd.uniform(-16, 16), rnd.uniform(2.2, 4.6)
        m.lump(x, y, r * .25, r, rnd.choice(ROCK), rnd, .6, .66)
        if r > 3.4:
            m.lump(x + r, y + rnd.uniform(-2, 2), .4, r * .45, rnd.choice(ROCK), rnd, .6, .66)
    return m


def rough(seed, count=16):
    """4000: tufts of coarse dark grass, each a few blades."""
    m, rnd = Model(), random.Random(seed)
    for _ in range(count):
        x, y, colour = rnd.uniform(-19, 19), rnd.uniform(-19, 19), rnd.choice(TUFT)
        for _ in range(4):
            a, lean, h = rnd.uniform(0, 2 * math.pi), rnd.uniform(.8, 2.6), rnd.uniform(2.6, 5)
            c, s = math.cos(a), math.sin(a)
            blade = [(x - s * .9, y + c * .9, 0), (x + s * .9, y - c * .9, 0), (x + c * lean, y + s * lean, h)]
            m.face(blade, colour, (c, s, .5))
            m.face(blade, colour, (-c, -s, -.5))
    return m


def mast():
    """A steel post beside the track (on the left), with an arm reaching over to hold the wire."""
    m, y = Model(), 13
    wire = WIRE + .05 * TILE                  # engines ride that much above the ground
    m.box(-1.1, 1.1, y - 1.1, y + 1.1, 0, 1, '#747474')
    m.tube('z', (0, y), 0, wire + 4, .55, '#848c98', 6)
    beam(m, (0, y, wire + 3.2), (0, 0, wire + .9), .25, '#747c88')
    beam(m, (0, y, wire - 2), (0, y * .45, wire + 1.8), .2, '#747c88')
    m.tube('z', (0, 0), wire, wire + 1.2, .25, '#404040', 4)
    return m


TROUGH = 17                              # from the middle to the outside of an aqueduct's wall


def trough(m, x0, x1):
    """Water between two brick walls with stone copings; the water lies just below the deck."""
    flat(m, [(x0, -TROUGH + 3), (x1, -TROUGH + 3), (x1, TROUGH - 3), (x0, TROUGH - 3)], -.9, WATER)
    for s in (1, -1):
        m.box(x0, x1, s * (TROUGH - 3), s * TROUGH, -5, 2.2, BRICK, BRICK, BRICK, skip='xX')
        m.box(x0, x1, s * (TROUGH - 3.6), s * (TROUGH + .6), 2.2, 3.4, STONE, '#a8a8a8', STONE, skip='xX')
        for x, look in ((x0, -1), (x1, 1)):
            m.end(look, x, *sorted((s * (TROUGH - 3), s * TROUGH)), -5, 2.2, BRICK)
    m.face([(x0, -TROUGH, -5), (x1, -TROUGH, -5), (x1, TROUGH, -5), (x0, TROUGH, -5)], BRICK, (0, 0, -1))


def aqueduct():
    m = Model()
    trough(m, -HALF, HALF)
    for s in (1, -1):                                             # a shallow arch under each side
        arc = [(x, -5 - 4 * (abs(x) / HALF) ** 2) for x in (-HALF + HALF / 4 * i for i in range(9))]
        for (xa, za), (xb, zb) in zip(arc, arc[1:]):
            m.face([(xa, s * TROUGH, za), (xb, s * TROUGH, zb), (xb, s * TROUGH, -5), (xa, s * TROUGH, -5)], BRICK, (0, s, 0))
    return m


def aqueduct_end():
    """The end of the trough on a solid brick footing."""
    m = Model()
    trough(m, -HALF, HALF)
    m.box(-HALF, HALF, -TROUGH, TROUGH, -LEVEL, -5, BRICK, skip='')
    return m


def aqueduct_pier():
    """One level of the pillar under the middle of a stretch, hanging from its top."""
    m = Model()
    m.box(-4, 4, -TROUGH + 2, TROUGH - 2, -LEVEL - .1, -1.6, BRICK)
    m.box(-4.8, 4.8, -TROUGH + 1.2, TROUGH - 1.2, -1.6, 0, STONE)
    return m


def tram_rails(m, x0, x1):
    for s in (1, -1):
        y = s * RAIL
        strip_top = ROAD_TOP + .35
        m.box(x0, x1, y - .55, y + .55, ROAD_TOP - .3, strip_top, '#585860', '#c0c4cc', skip='xX')
        flat(m, [(x0, y - .18), (x1, y - .18), (x1, y + .18), (x0, y + .18)], strip_top + .03, '#383838')
    return m


def tram_bed():
    """The bed under one arm of a tramway that has no road of its own."""
    m = Model()
    strip(m, 0, HALF, ROAD * .6, ROAD_TOP - .4, CONCRETE)
    return m


def runway_tile():
    m = Model()
    strip(m, -HALF, HALF, HALF, .5, TARMAC)
    for x in (-HALF + 4, HALF - 4):
        for y in (-HALF + 2, HALF - 2):
            m.box(x - .7, x + .7, y - .7, y + .7, .5, 1.3, '#fcd830' if x * y < 0 else '#404040')
    return m


def runway():
    """2645: a stretch of runway with its dashed centre line."""
    m = runway_tile()
    for x0 in (-HALF + 5, 4):
        flat(m, [(x0, -1.2), (x0 + 13, -1.2), (x0 + 13, 1.2), (x0, 1.2)], .6, LINE)
    return m


def threshold():
    """2649: the bars at the near end of a runway (turn it round for the far end)."""
    m = runway_tile()
    for i in range(5):
        y = -13 + 6.5 * i
        flat(m, [(-12, y - 1.7), (10, y - 1.7), (10, y + 1.7), (-12, y + 1.7)], .6, LINE)
    return m


def apron():
    m = Model()
    strip(m, -HALF, HALF, HALF, .45, CONCRETE)
    return m


def road_works():
    """1414: a dug pit with its spoil, inside red and white barriers."""
    m = Model()
    a, b = 14, 10.5
    flat(m, [(-a + 2, -b + 2), (a - 2, -b + 2), (a - 2, b - 2), (-a + 2, b - 2)], LINE_TOP + .1, EARTH)
    rnd = random.Random(14)
    for x, y, r in ((-4, -1, 3.6), (-1, 2, 2.8), (-7, 1.5, 2.4)):
        m.lump(x, y, 1.4, r, '#60401c', rnd, .6)
    flat(m, [(3, -5), (10, -5), (10, 5), (3, 5)], LINE_TOP + .2, '#140c04')
    for x0, y0, x1, y1 in ((-a, -b, a, -b), (a, -b, a, b), (a, b, -a, b), (-a, b, -a, -b)):
        n = max(2, round(math.hypot(x1 - x0, y1 - y0) / 3.5))
        for i in range(n):
            p = [(x0 + (x1 - x0) * k / n, y0 + (y1 - y0) * k / n) for k in (i, i + 1)]
            beam(m, (*p[0], 4.2), (*p[1], 4.2), .55, '#d82010' if i % 2 else '#f0f0f0')
        for x, y in ((x0, y0), ((x0 + x1) / 2, (y0 + y1) / 2)):
            m.box(x - .45, x + .45, y - .45, y + .45, 0, 4.6, '#d8d8d8')
    m.box(a - .8, a + .8, b - .8, b + .8, 4.6, 6, '#fcb000')
    return m


def wreck():
    """3907: the burnt frame of an airship lying along the runway, its tail still partly skinned."""
    m, rnd = Model(), random.Random(39)
    rings = []                                  # (x, radius, how far the frame has sagged)
    for i, x in enumerate((-22, -10, 2, 14, 26, 38, 50, 58)):
        r = (5, 10, 12, 12.5, 12, 10.5, 8, 4)[i]
        rings.append((x, r, (.8, .75, .55, .42, .5, .45, .6, .8)[i]))
    n = 10
    points = [[(x, r * math.cos(2 * math.pi * k / n), max(.4, r * .7 * sag * (1 + math.sin(2 * math.pi * k / n)))) for k in range(n)]
              for x, r, sag in rings]
    for ring in points:
        for k in range(n):
            beam(m, ring[k], ring[(k + 1) % n], .5, '#484848')
    for i, (a, b) in enumerate(zip(points, points[1:])):
        for k in range(n):
            if rnd.random() < .75:
                beam(m, a[k], b[k], .4, '#585858')
            if (i < 2 or rnd.random() < .12) and rnd.random() < .7:        # scraps of skin
                q = [a[k], b[k], b[(k + 1) % n], a[(k + 1) % n]]
                colour = rnd.choice(['#8c8c8c', '#747474', '#5c5c5c'])
                m.face(q, colour, (0, math.cos(2 * math.pi * (k + .5) / n), math.sin(2 * math.pi * (k + .5) / n)))
                m.face(q, '#282828', (0, -math.cos(2 * math.pi * (k + .5) / n), -math.sin(2 * math.pi * (k + .5) / n)))
    for tip in ((-30, 0, 16), (-28, 12, 3), (-28, -12, 3)):      # fins
        fin = [(-22, tip[1] * .3, 5), (-12, tip[1] * .5, 6), tip]
        m.face(fin, '#c8c8c8', (0, -1, 1))
        m.face(fin, '#a8a8a8', (0, 1, -1))
    for _ in range(14):
        x, y = rnd.uniform(-10, 62), rnd.choice((-1, 1)) * rnd.uniform(10, 19)
        m.lump(x, y, .5, rnd.uniform(.8, 2), '#383838', rnd, .5)
    return m


def submarine(big):
    """3910 and 3914: a grey submarine running on the surface, with its tower and periscope."""
    m = Model()
    length, r, tower = (19, 4.4, 9) if big else (13, 3, 6.5)

    def ring(x, k):
        h = r * k
        return (x, [(-h, -1), (-h * .9, h * .5), (-h * .4, h * .85), (h * .4, h * .85), (h * .9, h * .5), (h, -1)])
    rings = [ring(-length, .1), ring(-length * .7, .7), ring(-length * .25, 1), ring(length * .45, 1), ring(length * .8, .7), ring(length, .15)]
    hull = '#5c6070'
    m.loft(rings, [hull, hull, '#747888', hull, hull], front=hull, back=hull)
    t = length * .22
    m.solid([(-t, -r * .45, r * .7), (t, -r * .45, r * .7), (t * 1.2, 0, r * .7), (t, r * .45, r * .7), (-t, r * .45, r * .7)],
            [(-t * .7, -r * .35, tower), (t * .8, -r * .35, tower), (t, 0, tower), (t * .8, r * .35, tower), (-t * .7, r * .35, tower)],
            '#6c7080', '#848898')
    m.tube('z', (0, 0), tower, tower + (5 if big else 3.5), .35, '#303030', 6)
    m.box(-.5, 1, -.45, .45, tower + (4.4 if big else 3), tower + (5.4 if big else 3.9), '#303030')
    m.tube('z', (-t * .5, 0), tower, tower + 2, .25, '#404040', 5)
    for s in (1, -1):
        m.box(-length * .95, -length * .75, s * r * .1, s * r * .9, -.2, .3, hull)
    return m


MODELS = {SIGNAL_BOARD: signal_board, RAIL_WAYPOINT: rail_waypoint, ROAD_WAYPOINT: road_waypoint, ONE_WAY: one_way,
          STATUE: statue, ROCKS: lambda: rocks(1), MORE_ROCKS: lambda: rocks(7, 4), ROUGH: lambda: rough(2),
          MORE_ROUGH: lambda: rough(9), MAST: mast, AQUEDUCT: aqueduct, AQUEDUCT_END: aqueduct_end,
          AQUEDUCT_PIER: aqueduct_pier, TRAM_BED: tram_bed, TRAM_ARM: lambda: tram_rails(Model(), 0, HALF),
          TRAM_RAILS: lambda: tram_rails(Model(), -HALF, HALF), RUNWAY: runway, THRESHOLD: threshold, APRON: apron,
          ROAD_WORKS: road_works, WRECK: wreck, SUB_SMALL: lambda: submarine(False), SUB_LARGE: lambda: submarine(True)}
for _kind in BANDS:                      # SignalType Block, Entry, Exit and Combo, red then green
    for _green in (0, 1):
        MODELS[BLOCK_SIGNAL + 2 * (_kind - 1) + _green] = lambda k=_kind, g=_green: block_signal(k, bool(g))
for _kind in (0, *BANDS):                # SignalType again, with Path first
    for _green in (0, 1):
        MODELS[SEMAPHORE + 2 * _kind + _green] = lambda k=_kind, g=_green: semaphore(k, bool(g))
