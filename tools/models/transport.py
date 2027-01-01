"""Roads, track, stations, stops, depots, signals, bridges and tunnels, each after its OpenGFX sprite.

These stand with their origin at the middle of a tile and are turned to face where they lead:
+x is along the road or track, out of a depot's door, up a ramp or into a tunnel. y is the left.
Pieces of road and track lie one on top of another, so their heights must stay apart.
"""
import math
from buildings import House, RED, SLATE
from kit import Model, TILE, paint, up
from industries import beam

OWN = 300000                              # for pieces that OpenTTD has no sprite of its own for
HALF = TILE / 2
LEVEL = .35 * TILE                        # one level of land, WorldView.LevelHeight
ROAD, RAIL, SLEEPER = 12.4, .07 * TILE, .13 * TILE
PAVING_TOP, BALLAST_TOP, ROAD_TOP, LINE_TOP = .3, .5, .65, .85

ASPHALT = paint('speckle', '#444444', '#505050', '#4a4a4a', '#404040', '#545454')
PAVING = paint('speckle', '#747474', '#7c7c7c', '#6c6c6c', '#808080', '#747474')
BALLAST = paint('speckle', '#3c2410', '#4c2810', '#38240c', '#443018', '#2c1c0c', '#503418')
PLATFORM = paint('speckle', '#949494', '#8c8c8c', '#a0a0a0', '#848484')
CONCRETE = paint('speckle', '#646464', '#5c5c5c', '#6c6c6c', '#707070', '#585858')
GRASS = paint('speckle', '#3c5830', '#306004', '#2c4420', '#205004', '#3c5830', '#40700c')
PLANK = paint('planks', '#7c6848', '#68502c', '#74603c', '#846c4c')
METAL = paint('tiles', '#484848', '#404040', '#505050', '#444444')
FENCE = '#4c4c54'
GLASS = paint('glass', '#1c448c', '#285ca4', '#3878bc', '#4898d8')
BLUE, DEEP, STEEL, POST, DARK, LINE = '#285ca4', '#14347c', '#a8a8b0', '#d8d8d8', '#181410', '#f0f0f0'
GIRDER = paint('speckle', '#8c4030', '#944838', '#803828')
WOOD = '#4c3018'


def flat(m, points, z, colour):
    m.face([(x, y, z) for x, y in points], colour, (0, 0, 1))


def strip(m, x0, x1, half, z, colour):
    flat(m, [(x0, -half), (x1, -half), (x1, half), (x0, half)], z, colour)


# ---- roads

def dash(m, x):
    strip(m, x - 2.2, x + 2.2, .55, LINE_TOP, LINE)


def road(x0, x1, dashes):
    m = Model()
    strip(m, x0, x1, ROAD, ROAD_TOP, ASPHALT)
    for x in dashes:
        dash(m, x)
    return m


def crossing():
    """1334: the middle that the arms of a junction or a dead end meet in."""
    m = Model()
    strip(m, -ROAD, ROAD, ROAD, ROAD_TOP, ASPHALT)
    return m


def bend():
    """1339: a quarter turn joining ahead (+x) and right (-y)."""
    m, n = Model(), 8
    at = lambda r, i: (HALF - r * math.sin(math.pi / 2 * i / n), -HALF + r * math.cos(math.pi / 2 * i / n))
    for i in range(n):
        flat(m, [at(HALF - ROAD, i), at(HALF - ROAD, i + 1), at(HALF + ROAD, i + 1), at(HALF + ROAD, i)], ROAD_TOP, ASPHALT)
    for i in (1.4, 4, 6.6):
        flat(m, [at(HALF - .55, i - .5), at(HALF - .55, i + .5), at(HALF + .55, i + .5), at(HALF + .55, i - .5)], LINE_TOP, LINE)
    return m


def corner(a, b, dashes=(.2, .4, .6, .8), half=ROAD, z=ROAD_TOP, surface=ASPHALT):
    """A rounded bend from the end of one arm to the end of another, each given as the direction it
    leads in, in degrees to the left of ahead, and its length."""
    m, n = Model(), 12
    (ax, ay), (bx, by) = [(length * math.cos(math.radians(way)), length * math.sin(math.radians(way))) for way, length in (a, b)]

    def at(t, side):
        # A curve from one end to the other that leaves each along its arm, `side` across from the middle.
        x, y = (1 - t) ** 2 * ax + t * t * bx, (1 - t) ** 2 * ay + t * t * by
        dx, dy = t * bx - (1 - t) * ax, t * by - (1 - t) * ay
        long = math.hypot(dx, dy)
        return x - side * dy / long, y + side * dx / long

    for i in range(n):
        t, u = i / n, (i + 1) / n
        if half <= ROAD:
            flat(m, [at(t, half), at(u, half), at(u, -half), at(t, -half)], z, surface)
            continue
        # So wide a strip folds over itself inside a sharp bend, so each side is laid in triangles.
        for s in (1, -1):
            flat(m, [at(t, 0), at(u, 0), at(u, s * half)], z, surface)
            flat(m, [at(t, 0), at(u, s * half), at(t, s * half)], z, surface)
    for t in dashes:
        flat(m, [at(t - .04, .55), at(t + .04, .55), at(t + .04, -.55), at(t - .04, -.55)], LINE_TOP, LINE)
    return m


def bend_paving():
    """The pavement round a bend: a quarter of a disc, so that its edge follows the road."""
    m, n = Model(), 12
    at = lambda i: (HALF - TILE * math.sin(math.pi / 2 * i / n), -HALF + TILE * math.cos(math.pi / 2 * i / n))
    for i in range(n):
        flat(m, [(HALF, -HALF), at(i), at(i + 1)], PAVING_TOP, PAVING)
    return m


def diagonal_paving():
    """The pavement of road that crosses a tile cornerwise, as wide as a straight road's."""
    m = Model()
    strip(m, -DIAGONAL, DIAGONAL, HALF, PAVING_TOP, PAVING)
    return m


def through_line():
    """The centre line of a road that runs through a junction."""
    m = Model()
    for x in (-5.85, 5.85):
        dash(m, x)
    return m


def give_way():
    """A broken line across the near lane of the arm ahead (+x), for traffic coming in on the right."""
    m = Model()
    for y in (1.2, 5, 8.8):
        flat(m, [(ROAD + .7, y), (ROAD + 2, y), (ROAD + 2, y + 2.6), (ROAD + .7, y + 2.6)], LINE_TOP, LINE)
    return m


def paving():
    """1313: the grey ground that town roads run through."""
    m = Model()
    strip(m, -HALF, HALF, HALF, PAVING_TOP, PAVING)
    return m


def lamp(m=None, x=16, y=18.5, z=PAVING_TOP, turn=-1, colour='#9ca0b8'):
    """1406: a street lamp leaning over the road."""
    m = m or Model()
    m.tube('z', (x, y), z, up(13), .45, colour, 6)
    beam(m, (x, y, up(13)), (x, y + turn * 3, up(13.6)), .3, colour)
    m.box(x - .6, x + .6, y + turn * 2.2, y + turn * 4.4, up(13.1), up(13.8), colour, base='#fcf080')
    return m


# ---- track

def rails(m, x0, x1, sleepers, bed=True):
    if bed:
        half, foot = 6.6, 8.6
        strip(m, x0, x1, half, BALLAST_TOP, BALLAST)
        for s in (1, -1):
            m.face([(x0, s * foot, .1), (x1, s * foot, .1), (x1, s * half, BALLAST_TOP), (x0, s * half, BALLAST_TOP)], BALLAST, (0, s * .3, 1))
    for i in range(sleepers):
        x = x0 + (x1 - x0) * (i + .5) / sleepers
        m.box(x - 1.1, x + 1.1, -SLEEPER, SLEEPER, .3, 1.25, WOOD)
    for s in (1, -1):
        y = s * RAIL
        m.box(x0, x1, y - .5, y + .5, .8, 2.2, '#747480', '#a4a4ac', skip='xX')
    return m


# ---- stations

def platform(m, s, dressed=True):
    """A platform along one side of the track, s being 1 on the left and -1 on the right."""
    m.box(-HALF, HALF, s * 7.2, s * HALF, 0, 3.2, '#646464', PLATFORM, skip='xX')
    m.face([(-HALF, s * 7.2, 3.26), (HALF, s * 7.2, 3.26), (HALF, s * 8.4, 3.26), (-HALF, s * 8.4, 3.26)], '#d0d0d0', (0, 0, 1))
    for x, look in ((-HALF, -1), (HALF, 1)):
        m.face([(x, s * 7.2, 0), (x, s * HALF, 0), (x, s * HALF, 3.2), (x, s * 7.2, 3.2)], '#646464', (look, 0, 0))
    if dressed:
        for x in (-13, 13):
            bench(m, x, s * 18, 3.2, -s)
        name_board(m, 0, s * 18.5, 3.2)


def bench(m, x, y, z, look, long=6):
    m.box(x - long / 2, x + long / 2, y - 1, y + 1, z + 1.5, z + 1.9, PLANK)
    m.box(x - long / 2, x + long / 2, y - look * 1.1, y - look * .8, z + 1.9, z + 4, PLANK)
    for dx in (-long / 2 + .5, long / 2 - .5):
        m.box(x + dx - .25, x + dx + .25, y - .9, y + .9, z, z + 1.5, DARK)


def name_board(m, x, y, z, long=9):
    for dx in (-long / 2, long / 2):
        m.box(x + dx - .3, x + dx + .3, y - .3, y + .3, z, z + 7, '#303030')
    m.box(x - long / 2 + .3, x + long / 2 - .3, y - .15, y + .15, z + 3.8, z + 6.8, BLUE, DEEP, DEEP)
    for s in (1, -1):
        a, b = x - long / 2 + 1.2, x + long / 2 - 1.2
        m.face([(a, y + s * .2, z + 4.9), (b, y + s * .2, z + 4.9), (b, y + s * .2, z + 5.6), (a, y + s * .2, z + 5.6)], LINE, (0, s, 0))


def open_platforms():
    """1069: benches and a blue name board on both platforms."""
    m = Model()
    for s in (1, -1):
        platform(m, s)
    return m


def station_house():
    """1073: a brick station building with a blue awning; a plain platform opposite."""
    m = Model()
    platform(m, 1, False)
    platform(m, -1)
    house = House(m, (-.33, .33), (.31, .48), 12, RED, '#c87c58')
    house.gable(6, 'x', SLATE)
    house.chimney((.93, .5), RED, 3.5)
    y, z = house.y0, 11.2
    for x0, x1, top, colour in ((-3, 3, 8.6, '#4c2810'), (-12, -5.5, 8.4, GLASS), (5.5, 12, 8.4, GLASS)):
        m.face([(x0, y - .1, 3.2 if colour != GLASS else 5.4), (x1, y - .1, 3.2 if colour != GLASS else 5.4), (x1, y - .1, top), (x0, y - .1, top)], colour, (0, -1, 0))
    m.face([(-14, y, z + 1.4), (14, y, z + 1.4), (14, y - 4, z - .6), (-14, y - 4, z - .6)], BLUE, (0, -.3, 1))
    m.face([(-14, y, z + 1.2), (14, y, z + 1.2), (14, y - 4, z - .8), (-14, y - 4, z - .8)], DEEP, (0, .3, -1))
    m.face([(-14, y - 4, z - 1.5), (14, y - 4, z - 1.5), (14, y - 4, z - .6), (-14, y - 4, z - .6)], '#c8c8c8', (0, -1, 0))
    for x in (-13.5, 13.5):
        m.box(x - .3, x + .3, y - 3.9, y - 3.3, 3.2, z - .7, POST)
    house.windows((1, 3), [5.4], 3, 4, sides=('right',), split=False)
    bench(m, -18.5, 18, 3.2, -1, 5)
    return m


def arches():
    """1075: a brick wall with archways along the back of both platforms."""
    m = Model()
    for s in (1, -1):
        platform(m, s, False)
        y0, y1, z0, z1 = s * 20.2, s * 21.6, 3.2, 18
        for a, b in ((-HALF, -19.5), (-8.5, 8.5), (19.5, HALF)):
            m.box(a, b, y0, y1, z0, z1, RED, '#b46c58')
        for middle in (-14, 14):
            arc = [(middle + 5.5 * math.cos(t), 10.5 + 5.5 * math.sin(t)) for t in (math.pi * i / 6 for i in range(7))]
            for y, look in ((y0, -s), (y1, s)):
                for (xa, za), (xb, zb) in zip(arc, arc[1:]):
                    m.face([(xa, y, za), (xb, y, zb), (xb, y, z1), (xa, y, z1)], RED, (0, look, 0))
            for (xa, za), (xb, zb) in zip(arc, arc[1:]):
                m.face([(xa, y0, za), (xb, y0, zb), (xb, y1, zb), (xa, y1, za)], '#6c2c1c', (middle - (xa + xb) / 2, 0, 10 - (za + zb) / 2))
            m.box(middle - 5.5, middle + 5.5, y0, y1, z1 - .1, z1, RED, '#b46c58', skip='xXyY')
        name_board(m, 0, s * 17.5, 3.2)
        bench(m, -14, s * 17.5, 3.2, -s)
    return m


# ---- stops on a straight road

def kerbs(m):
    for s in (1, -1):
        m.box(-18, 18, s * (ROAD + .6), s * HALF, 0, 1.2, '#a0a0a0', PAVING)


def shelter(m, x, y, look, long=15):
    """A white-posted shelter with a blue glass roof."""
    z0, z1 = 1.2, 11
    back, front = y - look * 2.6, y + look * 2.6
    for px in (x - long / 2, x + long / 2):
        for py, top in ((back, z1), (front, z1 + 1.6)):
            m.box(px - .35, px + .35, py - .35, py + .35, z0, top, POST)
    n = 5
    for i in range(n):
        a, b = x - long / 2 - .4 + (long + .8) * i / n, x - long / 2 - .4 + (long + .8) * (i + 1) / n
        m.face([(a + .25, back, z1), (b - .25, back, z1), (b - .25, front, z1 + 1.7), (a + .25, front, z1 + 1.7)], BLUE if i % 2 else '#3878bc', (0, -look * .2, 1))
    for low, side in ((.05, 1), (.3, -1)):
        m.face([(x - long / 2 - .4, back, z1 - low), (x + long / 2 + .4, back, z1 - low), (x + long / 2 + .4, front, z1 + 1.7 - low), (x - long / 2 - .4, front, z1 + 1.7 - low)], STEEL, (0, -look * .2 * side, side))
    m.face([(x - long / 2, front, z1 + .9), (x + long / 2, front, z1 + .9), (x + long / 2, front, z1 + 1.7), (x - long / 2, front, z1 + 1.7)], POST, (0, look, 0))
    for dx in (-3.6, 3.6):
        bench(m, x + dx, y - look * 1.2, z0, look, 6)


def sign(m, x, y, z=1.2, colour=BLUE):
    m.box(x - .35, x + .35, y - .35, y + .35, z, z + 9.5, '#303848')
    m.box(x - .5, x + .5, y - 1.9, y + 1.9, z + 7, z + 11, colour, DEEP, DEEP)
    for s in (1, -1):
        m.end(s, x + s * .56, y - 1.1, y + 1.1, z + 8.6, z + 9.5, LINE)


def bus_stop():
    """2700: a shelter and a sign on each side of the road."""
    m = Model()
    kerbs(m)
    for s in (1, -1):
        shelter(m, s * 2, s * 18.4, -s)
        sign(m, -s * 13, s * 16)
    return m


def truck_stop():
    """2716: a brick loading shed with a glass roof, and a fenced yard opposite. What waits
    there is drawn by the game."""
    m = Model()
    kerbs(m)
    for x0, x1, h in ((-15, -6, 11), (9, 11, 9.4)):
        m.box(x0, x1, 15, 22, 1.2, h, RED, '#404040')
    m.box(-6, 9, 21, 22, 1.2, 9.4, RED)
    m.face([(-13, 14.9, 4.6), (-8, 14.9, 4.6), (-8, 14.9, 8.8), (-13, 14.9, 8.8)], GLASS, (0, -1, 0))
    for i in range(5):
        a = -6 + 3.4 * i
        m.face([(a + .2, 22, 9.6), (a + 3.2, 22, 9.6), (a + 3.2, 14.4, 11.4), (a + .2, 14.4, 11.4)], BLUE if i % 2 else '#3878bc', (0, .2, 1))
    for low, side in ((.05, 1), (.2, -1)):
        m.face([(-6, 22, 9.6 - low), (11, 22, 9.6 - low), (11, 14.4, 11.4 - low), (-6, 14.4, 11.4 - low)], STEEL, (0, .2 * side, side))
    for i in range(6):                                            # the fence
        x = -17 + 6.8 * i
        m.box(x - .3, x + .3, -22, -21.4, 1.2, 7, '#302418')
    for z in (2.4, 4.2, 6):
        m.box(-17, 17, -21.8, -21.6, z, z + .3, FENCE, base=FENCE)
    lamp(m, 3, -19.5, 1.2, 1, BLUE)
    sign(m, 15, -16)
    sign(m, -17, 16)
    return m


def sign_only(colour):
    m = Model()
    sign(m, 18, 18, 0, colour)
    return m


# ---- depots

def shed(m, a, b, height, wall, trim, opening, top):
    """Three walls and an open front (+x): `opening` is half its width, `top` its height in pixels."""
    x0, x1, y0, y1, t, z = a[0] * TILE, a[1] * TILE, b[0] * TILE, b[1] * TILE, 1, up(height)
    for lo, hi in ((y0, y0 + t), (y1 - t, y1)):
        m.box(x0, x1, lo, hi, 0, z, wall)
    m.box(x0, x0 + t, y0 + t, y1 - t, 0, z, wall)
    m.face([(x0 + t, y0, .2), (x1, y0, .2), (x1, y1, .2), (x0 + t, y1, .2)], '#3c342c', (0, 0, 1))
    for lo, hi in ((y0 + t, -opening), (opening, y1 - t)):
        if hi - lo > .3:
            m.box(x1 - t, x1, lo, hi, 0, z, wall)
    m.box(x1 - t, x1, -opening, opening, up(top), z, wall, base=trim)
    for s in (1, -1):
        m.box(x1 - .1, x1 + .25, s * opening, s * (opening + 1), 0, up(top), trim)
    m.box(x1 - .1, x1 + .25, -opening - 1, opening + 1, up(top), up(top) + 1, trim)
    before = len(m.faces)
    house = House(m, a, b, height, wall, trim)
    del m.faces[before:]                                          # only for its windows and roof
    return house


def rail_depot(wall=RED, trim='#6c2c1c', roof=SLATE):
    """1066: a brick engine shed with arched windows and a raised strip along its slate roof."""
    m = Model()
    house = shed(m, (-.45, .45), (-.33, .33), 14, wall, trim, 9.5, 12.5)
    for side in ('right', 'back left'):
        for i in range(3):
            u = house.length(side) * (i + .5) / 3
            house.slab(side, u - 2.6, u + 2.6, 2.6, 11, .25, trim)
            house.panel(side, u - 1.7, u + 1.7, 3.4, 9.2, '#141414', .35)
            house.panel(side, u - 1, u + 1, 9.2, 10.3, '#141414', .35)
        for i in range(4):
            u = min(max(house.length(side) * i / 3, .8), house.length(side) - .8)
            house.slab(side, u - .8, u + .8, 0, 13.6, .6, wall)
    house.gable(7, 'x', roof, 1.4)
    z = house.ridge
    m.box(-16, 16, -2.6, 2.6, z - 2, z + 1.4, wall)
    for s in (1, -1):
        m.face([(-17, s * 3.6, z + 1.2), (17, s * 3.6, z + 1.2), (17, 0, z + 3), (-17, 0, z + 3)], roof, (0, s * .4, 1))
    for x, s in ((-16, -1), (16, 1)):
        m.face([(x, -2.6, z + 1.4), (x, 2.6, z + 1.4), (x, 0, z + 2.9)], wall, (s, 0, 0))
    return m


def road_depot():
    """1411: a wide brick garage, a band of blue glass under two ribbed metal roofs."""
    m, half = Model(), .45
    house = shed(m, (-half, half), (-half, half), 17, RED, '#6c2c1c', 13.5, 12.4)
    for side in ('left', 'right', 'back right', 'back left'):
        long = house.length(side)
        house.panel(side, .2, long - .2, 13, 17, GLASS, .3)
        n = 9
        for i in range(n + 1):
            u = min(max(long * i / n, .4), long - .4)
            house.slab(side, u - .35, u + .35, 13, 17, .5, '#a8a8a8')
    for lo in (-half, 0):
        before = len(m.faces)
        part = House(m, (-half, half), (lo, lo + half), 17, GLASS, '#606060')
        del m.faces[before:]
        part.gable(4.6, 'x', METAL, .7)
        middle, rise = (part.y0 + part.y1) / 2, up(4.6)
        reach = (part.y1 - part.y0) / 2 + .7
        for i in range(7):
            x = part.x0 + (part.x1 - part.x0) * i / 6
            for s in (1, -1):
                foot = part.ridge - reach * rise / (reach - .7) + .85
                m.face([(x - .5, middle + s * reach, foot), (x + .5, middle + s * reach, foot), (x + .5, middle, part.ridge + .85), (x - .5, middle, part.ridge + .85)], '#a0a0a0', (0, s * .4, 1))
    return m


# ---- signals

def signal(green, one_way):
    """1275 and 1276: a post with a red and a green lamp, facing the trains it is for (-x)."""
    m, y, z = Model(), -10, up(10)
    m.tube('z', (0, y), 0, z, .5, '#8c8c8c', 8)
    m.box(-1.4, 1.4, y - 1.4, y + 1.4, 0, 1, '#747474')
    m.box(-.9, .9, y - 1.3, y + 1.3, z, z + 6.4, '#1c1414', '#303030', '#101010')
    for middle, lit, dull in ((z + 1.7, '#ff2010', '#481008'), (z + 4.6, '#40f020', '#103c10')):
        on = green == (lit == '#40f020')
        m.tube('x', (y, middle), -1.05, -.85, 1.05, dull if not on else lit, 10, cap=lit if on else dull, base=lit if on else dull)
        m.box(-2, -.9, y - 1.2, y + 1.2, middle + 1.05, middle + 1.25, '#101010', base='#101010')
    if one_way:                                                   # a no-entry board for the other way
        m.box(.5, .8, y - 1.9, y + 1.9, z - 4.6, z - .8, '#c02818', base='#801808')
        m.end(1, .86, y - 1.4, y + 1.4, z - 3.1, z - 2.3, LINE)
    return m


# ---- bridges; the road or track is laid on top of these

def deck(half, truss):
    """2437 and 2553: a deck with low red edges, or with steel frames at the sides."""
    m = Model()
    m.box(-HALF, HALF, -half, half, -3.4, 0, GIRDER, CONCRETE, CONCRETE, skip='xX')
    for s in (1, -1):
        lo, hi = s * (half - .2), s * (half + 1.2)
        m.box(-HALF, HALF, lo, hi, -4, 1.6, GIRDER, '#b46c58', GIRDER, skip='xX')
        if not truss:
            continue
        for x0, x1 in ((-HALF, -HALF + 1), (-1, 1), (HALF - 1, HALF)):
            m.box(x0, x1, lo, hi, 1.6, 12, GIRDER)
        m.box(-HALF, HALF, lo, hi, 11, 12.6, GIRDER, '#b46c58', GIRDER)
        y = s * (half + .5)
        for a, b in ((-HALF + 1, -1), (1, HALF - 1)):
            beam(m, (a, y, 1.6), (b, y, 11), .35, '#505860')
            beam(m, (a, y, 11), (b, y, 1.6), .35, '#505860')
    return m


def ramp(half):
    """A brick wedge from the ground up to a deck one level higher."""
    m = Model()
    m.face([(-HALF, -half, 0), (HALF, -half, LEVEL), (HALF, half, LEVEL), (-HALF, half, 0)], CONCRETE, (0, 0, 1))
    for s in (1, -1):
        y = s * (half + 1)
        m.face([(-HALF, y, -.5), (HALF, y, -.5), (HALF, y, LEVEL + 1.6), (-HALF, y, 1.6)], RED, (0, s, 0))
        m.face([(-HALF, y, 1.6), (HALF, y, LEVEL + 1.6), (HALF, s * (half - .2), LEVEL + 1.6), (-HALF, s * (half - .2), 1.6)], '#b46c58', (0, 0, 1))
        m.face([(-HALF, s * (half - .2), 0), (HALF, s * (half - .2), LEVEL), (HALF, s * (half - .2), LEVEL + 1.6), (-HALF, s * (half - .2), 1.6)], RED, (0, -s, 0))
        m.end(-1, -HALF, *sorted((s * (half - .2), y)), -.5, 1.6, RED)
    m.end(1, HALF, -half - 1, half + 1, 0, LEVEL, RED)
    return m


def footing(half):
    """What carries the end of a deck that starts level from the top of a slope."""
    m = Model()
    m.box(-HALF, HALF, -half - 1, half + 1, -LEVEL, 0, RED, CONCRETE)
    for s in (1, -1):
        m.box(-HALF, HALF, s * (half - .2), s * (half + 1), 0, 1.6, RED, '#b46c58')
    return m


def pillar():
    """2505: one level of a bridge pillar, hanging from its top."""
    m = Model()
    m.box(-1.5, 1.5, -1.5, 1.5, -LEVEL - .1, 0, RED)
    return m


# ---- tunnels: a tile cut into a slope that rises one level along +x

def cutting(m, half, start):
    """The floor, the grass banks either side and the walls that hold them back."""
    slope = lambda x: LEVEL * (x + HALF) / TILE
    strip(m, -HALF, HALF, half, .05, CONCRETE)
    for s in (1, -1):
        m.face([(-HALF, s * half, 0), (HALF, s * half, LEVEL), (HALF, s * HALF, LEVEL), (-HALF, s * HALF, 0)], GRASS, (-.3, 0, 1))
        m.face([(-HALF, s * half, 0), (HALF, s * half, 0), (HALF, s * half, LEVEL)], CONCRETE, (0, -s, 0))
        # a coping along the wall, up to the portal
        a, b = (-HALF, 0), (start, slope(start))
        m.face([(a[0], s * half, a[1] + .7), (b[0], s * half, b[1] + .7), (b[0], s * (half + 1), b[1] + .7), (a[0], s * (half + 1), a[1] + .7)], '#848484', (-.3, 0, 1))
        for y, look in ((half, -s), (half + 1, s)):
            m.face([(a[0], s * y, a[1]), (b[0], s * y, b[1]), (b[0], s * y, b[1] + .7), (a[0], s * y, a[1] + .7)], '#747474', (0, look, 0))


def rail_tunnel():
    """2365: a stone arch in a grass mound."""
    m, half, start = Model(), 9.4, 1
    cutting(m, half, start)
    arc = lambda r, foot: [(-r, 0)] + [(-r * math.cos(math.pi * i / 10), foot + r * math.sin(math.pi * i / 10)) for i in range(11)] + [(r, 0)]
    inner, outer = arc(7.6, 7), arc(half, 7.2)
    for i in range(len(inner) - 1):
        m.face([(start, *inner[i]), (start, *inner[i + 1]), (start, *outer[i + 1]), (start, *outer[i])], '#747474', (-1, 0, 0))
    m.loft([(start, outer), (start + 1.6, outer)], [CONCRETE] * (len(outer) - 1))
    level = [(y, min(z, LEVEL)) for y, z in outer]
    m.loft([(start + 1.6, outer), (HALF, level)], [GRASS] * (len(outer) - 1))
    m.loft([(start, inner), (start + 8, inner)], [DARK] * (len(inner) - 1))
    m.face([(start + 8, y, z) for y, z in inner], '#080808', (-1, 0, 0))
    return m


def road_tunnel():
    """2389: a square concrete mouth whose top is level with the hill."""
    m, half, start, top = Model(), 14, -1, LEVEL + .2
    cutting(m, half, start)
    for s in (1, -1):
        m.box(start, HALF, s * (half - 1.4), s * (half + 1.2), 0, top - .5, CONCRETE, skip='X')
    m.box(start, HALF, -half - 1.3, half + 1.3, top - 2.2, top, CONCRETE, CONCRETE, DARK)
    m.box(start - .4, start, -half - 1.2, half + 1.2, top - 2.4, top + .6, '#7c7c7c', '#8c8c8c', '#505050')
    m.face([(start + 9, -half, 0), (start + 9, half, 0), (start + 9, half, top), (start + 9, -half, top)], '#080808', (-1, 0, 0))
    return m


RAIL_DECK, ROAD_DECK = 9.6, 13.6
DIAGONAL = TILE * math.sqrt(.5)
MODELS = {
    1333: lambda: road(-HALF, HALF, (-14, 0, 14)), 1334: crossing, 1339: bend, 1347: lambda: road(ROAD, HALF, (17.5,)),
    OWN + 1347: lambda: road(ROAD * .41, DIAGONAL, (16, 27)), 1313: paving, 1406: lamp,
    # Diagonal road: straight across, the bends from straight ahead to the right and left, and the
    # bend from one diagonal to another.
    OWN + 1333: lambda: road(-DIAGONAL, DIAGONAL, (-24, -8, 8, 24)),
    OWN + 1339: lambda: corner((0, HALF), (-135, DIAGONAL)), OWN + 1340: lambda: corner((0, HALF), (135, DIAGONAL)),
    OWN + 1341: lambda: corner((45, DIAGONAL), (-45, DIAGONAL)),
    # Pavement for those bends, and the markings of junctions.
    OWN + 1313: bend_paving, OWN + 1317: diagonal_paving,
    OWN + 1314: lambda: corner((0, HALF), (-135, DIAGONAL), (), HALF, PAVING_TOP, PAVING),
    OWN + 1315: lambda: corner((0, HALF), (135, DIAGONAL), (), HALF, PAVING_TOP, PAVING),
    OWN + 1316: lambda: corner((45, DIAGONAL), (-45, DIAGONAL), (), HALF, PAVING_TOP, PAVING),
    OWN + 1334: through_line, OWN + 1348: give_way,
    1012: lambda: rails(Model(), -HALF, HALF, 8), 1005: lambda: rails(Model(), -TILE / 8, TILE / 8, 2),
    1069: open_platforms, 1073: station_house, 1075: arches,
    2700: bus_stop, 2716: truck_stop, 2704: lambda: sign_only(BLUE), 2720: lambda: sign_only('#1c7c8c'),
    1066: rail_depot, 1411: road_depot,
    401066: lambda: rail_depot('#b8b8b0', '#70706c', '#787c88'), 501066: lambda: rail_depot('#e0e4ec', '#3878bc', '#3c5c90'),
    1275: lambda: signal(False, False), 1276: lambda: signal(True, False),
    OWN + 1275: lambda: signal(False, True), OWN + 1276: lambda: signal(True, True),
    2437: lambda: deck(RAIL_DECK, False), 2445: lambda: deck(ROAD_DECK, False), 2553: lambda: deck(RAIL_DECK, True), 2555: lambda: deck(ROAD_DECK, True),
    2443: lambda: ramp(RAIL_DECK), 2451: lambda: ramp(ROAD_DECK),
    OWN + 2443: lambda: footing(RAIL_DECK), OWN + 2451: lambda: footing(ROAD_DECK), 2505: pillar,
    2365: rail_tunnel, 2389: road_tunnel,
}
