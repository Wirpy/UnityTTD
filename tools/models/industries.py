"""The pieces industries are built from, one to a tile, each designed after its OpenGFX sprite."""
import math, random
from buildings import House, RUST, SLATE, TAN, rows
from kit import Model, TILE, cross, normal, paint, shade, up

DIRT = paint('speckle', '#583010', '#4c2808', '#643818', '#582c0c', '#6c4020', '#4c3414')
COAL = paint('speckle', '#101010', '#202020', '#181818', '#303030', '#404040')
OCHRE = paint('brick', '#a08450', '#94783c', '#ac9058', '#8c7038', '#b49c64', '#988048')
TIMBER = paint('boards', '#6c3818', '#5c2c10', '#784420', '#643414')
BATTENS = paint('boards', '#7c5010', '#6c440c', '#885c18', '#744c10')
TOWER = paint('speckle', '#a08450', '#947844', '#a88c58', '#8c6c38', '#b09864')
BOARD_BOX = paint('planks', '#9c7038', '#8c6430', '#a87c44')
BARK = paint('bark', '#282828', '#383838', '#303030', '#202020')
BROWN_BARK = paint('bark', '#784810', '#8c5814', '#6c4010', '#9c6820')
CUT = paint('speckle', '#d89420', '#c88418', '#e0a438')
SAWN = paint('planks', '#d8c078', '#c8b068', '#e0cc8c', '#b89c50')
GLASS = paint('glass', '#282c54', '#303454', '#3c4064', '#505074')
FIRE = paint('glow', '#f08820', '#f8b030', '#e85818', '#f8d048')
IRON, STEEL, DARK, SAND = '#484848', '#747474', '#1c1410', '#c8b078'


def tile(what=DIRT):
    """A piece on its own floor, or with `what` None straight on the land's own ground."""
    m, z = Model(), .4
    if what:
        m.face([(0, 0, z), (TILE, 0, z), (TILE, TILE, z), (0, TILE, z)], what)
    return m


def beam(m, start, end, r, colour):
    """A square bar from one point to another."""
    along = tuple(b - a for a, b in zip(start, end))
    side = normal([(0, 0, 0), along, (0, 0, 1) if abs(along[2]) < 3 * math.hypot(*along[:2]) else (1, 0, 0)])
    rise = cross(side, along)
    long = math.sqrt(sum(v * v for v in rise))
    rise = tuple(v / long for v in rise)
    ring = [tuple(a * side[i] * r + b * rise[i] * r for i in range(3)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    for p, q in zip(ring, ring[1:] + ring[:1]):
        m.face([[s + v for s, v in zip(start, p)], [s + v for s, v in zip(start, q)],
                [s + v for s, v in zip(end, q)], [s + v for s, v in zip(end, p)]], colour, tuple(a + b for a, b in zip(p, q)))
    for place, way in ((start, -1), (end, 1)):
        m.face([[s + v for s, v in zip(place, p)] for p in ring], colour, tuple(way * v for v in along))


def legs(m, a, b, top):
    """Braced iron legs under a hall."""
    x0, x1, y0, y1 = (v * TILE for v in (*a, *b))
    x0, x1, y0, y1 = x0 + .8, x1 - .8, y0 + .8, y1 - .8
    corners = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
    for (xa, ya), (xb, yb) in zip(corners, corners[1:] + corners[:1]):
        for i in range(3):
            p, q = ((xa + (xb - xa) * k / 3, ya + (yb - ya) * k / 3) for k in (i, i + 1))
            m.box(p[0] - .5, p[0] + .5, p[1] - .5, p[1] + .5, 0, up(top), STEEL)
            for k, (s, e) in enumerate(((p, q), (q, p))):
                beam(m, (*s, .5), (*e, up(top) - .3), .22, IRON)


def winding_tower():
    """2013: an ochre hall on iron legs, the headframe standing in its open end."""
    m, a, b = tile(), (.02, .53), (.04, .6)
    legs(m, a, b, 8)
    hall = House(m, a, b, 14, OCHRE, SAND, 8)
    hall.flat_roof('#3c3010', SAND, 1, .9)
    half = (b[0] + b[1]) / 2 * TILE                               # the half with a roof on
    z0, z1 = hall.z1 + 1, hall.z1 + up(5)
    m.face([(hall.x1 + .5, half, z1), (hall.x1 + .5, hall.y1 + .8, z0), (hall.x0 - .5, hall.y1 + .8, z0), (hall.x0 - .5, half, z1)], SLATE, (0, .3, 1))
    for x, s in ((hall.x1, 1), (hall.x0, -1)):
        m.face([(x, half, hall.z1), (x, hall.y1, hall.z1), (x, half, z1)], OCHRE, (s, 0, 0))
    m.face([(hall.x0, half, hall.z1), (hall.x1, half, hall.z1), (hall.x1, half, z1), (hall.x0, half, z1)], OCHRE, (0, -1, 0))
    top, y = up(46), .2 * TILE
    for x in (.16 * TILE, .4 * TILE):
        for dy in (-2.6, 2.6):
            beam(m, (x, y + dy * 1.5, hall.z1), (x, y + dy * .7, top), .65, STEEL)
        beam(m, (x, .97 * TILE, 0), (x, y + 1, top - 1), .7, IRON)          # the long raking leg
        for z in (28, 35):
            beam(m, (x, y - 3, up(z)), (x, y + 3, up(z + 4)), .3, IRON)
    for z in (30, 40, 46):
        for dy in (-1.8, 1.8):
            beam(m, (.16 * TILE, y + dy, up(z)), (.4 * TILE, y + dy, up(z)), .35, STEEL)
    for k in (.45, .75):
        beam(m, (.16 * TILE, y + (.97 * TILE - y) * k, top * (1 - k)), (.4 * TILE, y + (.97 * TILE - y) * k, top * (1 - k)), .4, IRON)
    return m


def winding_wheels():
    """The two spoked wheels at the top of 2013's headframe."""
    m, y, z = Model(), .2 * TILE, up(46) + 1.5
    for x in (.16 * TILE, .4 * TILE):
        rim = [(y + 5 * math.cos(i * math.pi / 7), z + 5 * math.sin(i * math.pi / 7)) for i in range(14)]
        for (ya, za), (yb, zb) in zip(rim, rim[1:] + rim[:1]):
            beam(m, (x, ya, za), (x, yb, zb), .55, IRON)
        for (ya, za), (yb, zb) in zip(rim[:4], rim[7:11]):
            beam(m, (x, ya, za), (x, yb, zb), .25, '#a8a8a8')
        m.tube('x', (y, z), x - .7, x + .7, 1.2, STEEL, 8)
    return m


def mine_office():
    """2018: a long two-storey ochre hall under a slate roof."""
    m = tile()
    house = House(m, (.02, .89), (.03, .55), 14, OCHRE, SAND)
    house.windows((2, 6), [1.8, 8], 3.6, 3, split=False, skip=[(0, 0)])
    house.panel('left', 2, 8, 0, 6.4, '#481408', .12)
    house.gable(10, 'x', SLATE)
    return m


def mine_hall():
    """2021: a two-storey ochre house standing on iron legs."""
    m, a, b = tile(), (.02, .53), (.04, .6)
    legs(m, a, b, 8)
    house = House(m, a, b, 15, OCHRE, SAND, 8)
    house.windows((4, 2), [10, 16.4], 3.4, 3.2, split=False)
    house.gable(9, 'y', SLATE)
    return m


def coal_heap():
    """2023: a heap of coal over most of the tile."""
    m, rnd, n = tile(), random.Random(2023), 14
    centre = (TILE * .5, TILE * .5)
    rings = []
    for reach, z in ((1, .45), (.82, 3), (.55, 6.2), (.28, 8.2)):
        rings.append([(centre[0] + reach * 19 * rnd.uniform(.86, 1.08) * math.cos(2 * math.pi * i / n),
                       centre[1] + reach * 19 * rnd.uniform(.86, 1.08) * math.sin(2 * math.pi * i / n),
                       z + (rnd.uniform(-1, 1) if z > 1 else 0)) for i in range(n)])
    for low, high in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            m.face([low[i], low[j], high[j]], COAL, (0, 0, 1))
            m.face([low[i], high[j], high[i]], COAL, (0, 0, 1))
    for i in range(n):
        m.face([rings[-1][i], rings[-1][(i + 1) % n], (*centre, 9.2)], COAL, (0, 0, 1))
    return m


def turned(m, middle, outline, colour, sides=20, inside=None, depth=0):
    """A round thing from (height, radius) pairs; with `inside` it is hollow at the top."""
    ring = lambda z, r: [(middle[0] + r * math.cos(2 * math.pi * i / sides), middle[1] + r * math.sin(2 * math.pi * i / sides), z) for i in range(sides)]
    for (za, ra), (zb, rb) in zip(outline, outline[1:]):
        m.solid(ring(za, ra), ring(zb, rb), colour)
    if inside:
        z, r = outline[-1]
        rim, inner, floor = ring(z, r), ring(z, r - 1), ring(z - depth, r - 1.6)
        for i in range(sides):
            j = (i + 1) % sides
            m.face([rim[i], rim[j], inner[j], inner[i]], SAND, (0, 0, 1))
            m.face([inner[i], inner[j], floor[j], floor[i]], inside, (middle[0] - inner[i][0], middle[1] - inner[i][1], 0))
        m.face(floor, shade(inside, .5), (0, 0, 1))


def cooling_tower():
    """2047: a wide-footed cooling tower, open at the top, on short legs."""
    m, middle = Model(), (TILE / 2, TILE / 2)
    for i in range(20):
        turn = 2 * math.pi * (i + .5) / 20
        x, y = (middle[k] + 20.6 * f(turn) for k, f in enumerate((math.cos, math.sin)))
        m.box(x - .5, x + .5, y - .5, y + .5, 0, 3, IRON)
    turned(m, middle, [(0, 19), (2.6, 19)], '#282828')
    turned(m, middle, [(2.6, 21.6), (4, 21.6), (9, 19.8), (17, 17), (26, 15), (34, 14.4), (43, 15.4)], TOWER, 20, '#5c3410', 12)
    turned(m, middle, [(41.2, 15.9), (43, 16)], SAND)
    return m


def boiler_house():
    """2050: a turbine hall with tall windows, a lower annexe and a chimney."""
    m = Model()
    hall = House(m, (.02, .69), (.13, .57), 18, OCHRE, SAND)
    hall.windows((2, 5), [4], 1.8, 9.6, split=False)
    hall.gable(7, 'x', SLATE)
    annexe = House(m, (.6, .98), (.05, .49), 10, OCHRE, SAND)
    annexe.windows((3, 2), [3], 2.6, 3.8, split=False)
    annexe.gable(5, 'y', SLATE)
    middle = (.87 * TILE, .67 * TILE)
    turned(m, middle, [(0, 5.6), (up(44), 4.9)], TOWER, 14)
    turned(m, middle, [(up(44), 5.2), (up(54), 5)], paint('speckle', '#9ca0b8', '#8c90a8', '#a8acc0'), 14, '#181818', 6)
    return m


def switch_house():
    """2053: an open-fronted shed and a transformer with red insulators."""
    m = Model()
    shed = House(m, (.02, .52), (.14, .37), 12, OCHRE, SAND)
    shed.panel('left', 1.6, shed.length('left') - 1.6, 0, 8.4, '#30180c', .1)
    shed.windows((1, 3), [4], 2.8, 3.6, sides=('right', 'back left'), split=False)
    shed.gable(5, 'x', SLATE)
    grey = paint('speckle', '#787c84', '#70747c', '#80848c')
    box = House(m, (.19, .6), (.54, .85), 13, grey, '#8c9098')
    box.flat_roof('#606468', '#8c9098', .5, .8)
    for side in ('right', 'back left'):
        for i in range(3):
            u = box.length(side) * (i + .5) / 3
            for z in rows(1, 3, 4):
                box.slab(side, u - 2.2, u + 2.2, z, z + 1.6, 1.3, '#a83c28', '#c05438')
    for i in range(3):
        x = box.x0 + (box.x1 - box.x0) * (i + .5) / 3
        m.box(x - 1.6, x + 1.6, box.y0 + 1, box.y1 - 1, box.z1, box.z1 + 1.6, '#303438')
        for y in (box.y0 + 3, box.y1 - 3):
            m.tube('z', (x, y), box.z1 + 1.6, box.z1 + 5, .7, '#a83c28', 8, .4)
    return m


def barn(a, b, height, rise, wall):
    """A sawmill shed: boards, a slate roof along y and a dark doorway in the end."""
    m = tile()
    house = House(m, a, b, height, wall, '#5c2c10')
    for side in ('right', 'back left'):
        long = house.length(side)
        house.panel(side, long * .28, long * .72, 0, height * .85, DARK, .1)
        for u in (.26, .72):
            house.slab(side, long * u, long * u + 1, 0, height * .85 + .8, .3, '#5c2c10')
        house.slab(side, long * .26, long * .72 + 1, height * .85, height * .85 + .9, .3, '#5c2c10')
    house.gable(rise, 'y', SLATE)
    return m, house


def big_barn():
    """2063: a broad barn with a lean-to along one side."""
    m, house = barn((.12, .6), (.03, .9), 13, 11, TIMBER)
    low = House(m, (.6, .82), (.1, .82), 6, TIMBER, '#5c2c10')
    x0, x1, y0, y1 = low.x0, low.x1 + 1, low.y0 - .6, low.y1 + .6
    z0, z1 = up(6) + .2, up(11.6)
    m.face([(x1, y0, z0), (x1, y1, z0), (x0, y1, z1), (x0, y0, z1)], SLATE, (.3, 0, 1))
    for y, s in ((low.y0, -1), (low.y1, 1)):
        m.face([(x0, y, up(6)), (low.x1, y, up(6)), (x0, y, z1)], TIMBER, (0, s, 0))
    low.panel('left', 9, 20, 0, 4.8, DARK, .1)
    return m


def saw_shed():
    """2066: a barn with stacks of pale sawn timber in front."""
    m, house = barn((.03, .42), (.04, .78), 13, 9, BATTENS)
    for y, long, high in ((.06, .3, 5), (.32, .36, 3), (.56, .32, 5)):
        x0, x1 = .48 * TILE, (.48 + long) * TILE
        for k in range(high):
            m.box(x0 + (k % 2) * .4, x1 - (k % 3) * .4, y * TILE, y * TILE + 7.6, .5 + k * 1.35, 1.6 + k * 1.35, SAWN)
        for x in (x0 + 2, x1 - 3):
            m.box(x, x + .7, y * TILE + .3, y * TILE + 7.3, .4, .5 + high * 1.35 - .1, '#8c6c30')
    return m


def double_barn():
    """2069: two sheds side by side, the roof of one tucked under the other's."""
    m, house = barn((.03, .42), (.03, .8), 12, 9, TIMBER)
    front, extra = barn((.42, .76), (.03, .86), 9, 8, TIMBER)
    m.faces += front.faces[1:]
    return m


def logs(bark, spread_out=False, floor=DIRT):
    """2070 and 2071: a stack of logs lying along y, cut ends showing."""
    m, rnd = tile(floor), random.Random(2070 + spread_out)
    r, x0, count = 2, .06 * TILE, 8
    for row in range(3):
        for i in range(count - row):
            x, z = x0 + r + (i + row / 2) * 2 * r, .4 + r + row * r * 1.74
            y = 1.5 + rnd.uniform(0, 2.4)
            m.tube('y', (x, z), y, y + 24 + rnd.uniform(-2, 2), r, bark, 8, cap=CUT)
    if spread_out:
        for x, y in ((.8, .5), (.9, .38)):
            m.tube('y', (x * TILE, 1.9), y * TILE, y * TILE + 14, 1.5, bark, 8, cap=CUT)
    return m


def clearing():
    """2077: the forest floor with stumps between the trees."""
    m = tile(None)
    for x, y in ((.5, .5), (.5, .14), (.14, .5), (.86, .5), (.5, .86)):
        m.tube('z', (x * TILE, y * TILE), .4, 2.4, 1.5, BROWN_BARK, 8, 1.2, CUT)
    return m


# ---- oil wells, refinery and rig

RED_IRON, ORANGE_IRON, BLUE_TANK, PALE_TANK = '#8c2c1c', '#d86818', '#2858a8', '#c4c8d0'
CONCRETE = paint('speckle', '#8c8c90', '#808084', '#98989c', '#747478')
BRICK = paint('brick', '#8c3824', '#7c2c1c', '#9c442c', '#6c2818')
BLUE_ROOF = paint('ribs', '#24489c', '#2c54a8')
WHITE_WALL = paint('brick', '#c8c8c4', '#bcbcb8', '#d4d4d0')
ROCK = paint('speckle', '#8c3c1c', '#702c14', '#a45430', '#5c2410', '#b4683c')
YELLOW = '#d8a020'
MID_X = MID_Y = TILE / 2


def pump_jack():
    """2174: a nodding pump beside its motor house."""
    m = tile(None)
    m.box(6, 39, 16, 29, .4, 2, CONCRETE)
    for y in (18, 27):
        beam(m, (15, y, 2), (21, 22.5, up(21)), .8, RED_IRON)
        beam(m, (28, y, 2), (21, 22.5, up(21)), .8, RED_IRON)
    beam(m, (7.5, 22.5, up(14)), (7.5, 22.5, 1), .25, IRON)
    m.box(29, 39, 17, 28, 2, up(11), BRICK, IRON)
    m.box(31, 36, 19, 25, up(11), up(16), '#505050')
    for y in (17.5, 27.5):
        m.tube('y', (30, up(9)), y - .6, y + .6, 4, IRON, 12)
    return m


def walking_beam():
    """The part of 2174 that nods."""
    m = Model()
    beam(m, (8, 22.5, up(17)), (34, 22.5, up(24)), 1.2, RED_IRON)
    m.box(5, 10, 20.5, 24.5, up(11), up(21), STEEL, PALE_TANK)             # its head
    beam(m, (30, 22.5, up(14)), (34, 22.5, up(24)), .5, STEEL)
    return m


def flare_tower():
    """2086: a tall lattice chimney with a flame."""
    m = tile(CONCRETE)
    for x, y in ((18, 18), (27, 18), (27, 27), (18, 27)):
        beam(m, (x, y, .4), (MID_X + (x - MID_X) * .5, MID_Y + (y - MID_Y) * .5, up(52)), .6, '#a8acb4')
    for z in range(8, 53, 11):
        r = 4.8 - z / 24
        m.box(MID_X - r, MID_X + r, MID_Y - r, MID_Y + r, up(z), up(z + 1.2), PALE_TANK, base=IRON)
    turned(m, (MID_X, MID_Y), [(up(52), 1.2), (up(62), 1.2)], STEEL, 8)
    turned(m, (MID_X, MID_Y), [(up(62), 1), (up(66), 3), (up(72), 1.6), (up(78), .1)], FIRE, 8)
    return m


def cracker():
    """2089: tanks held in a red steel frame."""
    m = tile(CONCRETE)
    for x in (10, 22):
        turned(m, (x + 4, MID_Y), [(.4, 5), (up(24), 5), (up(27), 1.5)], PALE_TANK, 12)
        turned(m, (x + 4, MID_Y), [(up(9), 5.15), (up(14), 5.15)], BLUE_TANK, 12)
    corners = [(8, 13), (37, 13), (37, 32), (8, 32)]
    for x, y in corners:
        m.box(x - .8, x + .8, y - .8, y + .8, .4, up(36), RED_IRON)
    for (xa, ya), (xb, yb) in zip(corners, corners[1:] + corners[:1]):
        for z in (17, 35):
            beam(m, (xa, ya, up(z)), (xb, yb, up(z)), .55, RED_IRON)
    for y in (6, 9):
        beam(m, (2, y, 1.4), (43, y, 1.4), .9, STEEL)
    return m


def columns():
    """2092: a cluster of thin columns and pipes."""
    m = tile(CONCRETE)
    for (x, y), r, h, colour in (((14, 16), 5, 18, PALE_TANK), ((27, 15), 3.6, 27, BLUE_TANK), ((31, 29), 4.2, 15, PALE_TANK),
                                 ((17, 30), 2.6, 33, BLUE_TANK), ((24, 24), 2, 38, STEEL)):
        turned(m, (x, y), [(.4, r), (up(h), r), (up(h + 2), r * .4), (up(h + 2.2), .1)], colour, 12)
    beam(m, (14, 16, up(14)), (24, 24, up(30)), .5, RED_IRON)
    beam(m, (31, 29, up(12)), (27, 15, up(22)), .5, RED_IRON)
    for x in (37, 40):
        beam(m, (x, 4, 1.4), (x, 41, 1.4), .8, STEEL)
    return m


def tall_tank():
    """2083: a banded tank with a ladder."""
    m = tile(CONCRETE)
    turned(m, (MID_X, MID_Y), [(.4, 8), (up(48), 8), (up(50), 5), (up(50.2), .1)], PALE_TANK, 16)
    for z in (10, 24, 38):
        turned(m, (MID_X, MID_Y), [(up(z), 8.15), (up(z + 6), 8.15)], BLUE_TANK, 16)
    for dy in (-1.2, 1.2):
        beam(m, (MID_X + 8.4, MID_Y + dy, .4), (MID_X + 8.4, MID_Y + dy, up(48)), .25, RED_IRON)
    return m


def round_tank():
    """2080: a wide storage tank."""
    m = tile(CONCRETE)
    turned(m, (MID_X, MID_Y), [(.4, 16), (up(9), 16)], BLUE_TANK, 20)
    turned(m, (MID_X, MID_Y), [(up(9), 16), (up(20), 16), (up(25), 6), (up(26), .2)], PALE_TANK, 20)
    return m


def refinery_office():
    """2095: a small flat-roofed control house."""
    m = tile(CONCRETE)
    house = House(m, (.2, .75), (.3, .7), 11, WHITE_WALL, '#606468')
    house.windows((2, 3), [3], 3.2, 4)
    house.flat_roof('#484c58', '#9ca0ac')
    m.box(14, 22, 17, 24, house.z1, house.z1 + up(4), BLUE_TANK)
    return m


def oil_rig():
    """2098: a platform on legs over the sea, with a derrick, a flare and a helipad."""
    m = Model()
    for x, y in ((10, 10), (35, 10), (35, 35), (10, 35)):
        m.tube('z', (x, y), -1, up(15), 2.2, '#a8782c', 10)
    for a, b in (((10, 10), (35, 10)), ((35, 10), (35, 35)), ((35, 35), (10, 35)), ((10, 35), (10, 10))):
        beam(m, (*a, 2), (*b, up(13)), .6, ORANGE_IRON)
        beam(m, (*b, 2), (*a, up(13)), .6, ORANGE_IRON)
    m.box(4, 41, 4, 41, up(15), up(19), YELLOW, '#686c74', IRON)
    cabin = House(m, (.55, .9), (.12, .55), 16, WHITE_WALL, '#8c9098', 19)
    cabin.windows((3, 2), [23, 29], 2.4, 2.8, split=False)
    cabin.flat_roof('#606468', '#8c9098', .8, .8)
    for x, y in ((9, 26), (22, 26), (22, 39), (9, 39)):                     # derrick
        beam(m, (x, y, up(19)), (15.5 + (x - 15.5) * .25, 32.5 + (y - 32.5) * .25, up(58)), .7, ORANGE_IRON)
    for z in (30, 42, 52):
        k = 1 - .75 * (z - 19) / 39
        ring = [(15.5 + dx * 6.5 * k, 32.5 + dy * 6.5 * k) for dx, dy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        for a, b in zip(ring, ring[1:] + ring[:1]):
            beam(m, (*a, up(z)), (*b, up(z)), .4, RED_IRON)
    m.box(13, 18, 30, 35, up(58), up(61), RED_IRON)
    beam(m, (6, 8, up(19)), (-6, -4, up(44)), .7, RED_IRON)                 # flare boom
    turned(m, (-6, -4), [(up(44), 1), (up(48), 2.4), (up(54), .1)], FIRE, 8)
    beam(m, (38, 36, up(19)), (43, 43, up(30)), 1, ORANGE_IRON)
    turned(m, (43, 43), [(up(30), 9), (up(32), 9), (up(32), .1)], PALE_TANK, 16)
    turned(m, (43, 43), [(up(32), 7), (up(32.3), 7), (up(32.3), .1)], YELLOW, 16)
    turned(m, (43, 43), [(up(32.3), 5.5), (up(32.6), 5.5), (up(32.6), .1)], '#686c74', 16)
    return m


# ---- farm

def farm_house(tree):
    """2108 and 2109: the white farmhouse, one with a tree in its yard."""
    m = tile(None)
    house = House(m, (.18, .66), (.3, .82), 14, WHITE_WALL, '#8c9098')
    house.windows((2, 2), [3, 9], 2.6, 3, split=False)
    house.gable(9, 'x', SLATE)
    for i in range(7):
        m.box(3 + i * 6.3, 4.2 + i * 6.3, 2, 3, .4, 4, PALE_TANK)
    m.box(3, 42, 2.2, 2.8, 2.4, 3.2, PALE_TANK)
    if tree:
        rnd = random.Random(2108)
        m.tube('z', (36, 12), .4, up(14), 1.4, BROWN_BARK, 8)
        for dz, r in ((18, 7), (25, 6), (31, 4)):
            m.lump(36 + rnd.uniform(-1, 1), 12 + rnd.uniform(-1, 1), up(dz), r, paint('leaf', '#2c5c14', '#3c701c', '#4c8424'), rnd)
    else:
        m.box(30, 38, 8, 13, 2, up(8), '#b02818')                           # a tractor
        m.box(31, 35, 9, 12, up(8), up(13), GLASS, '#b02818')
        for x, r in ((31, 3.2), (37, 2.2)):
            for y in (7.4, 13.6):
                m.tube('y', (x, r + .4), y - .8, y + .8, r, DARK, 10)
    return m


def farm_barn():
    """2113: a grey barn with a wide door."""
    m = tile(None)
    house = House(m, (.12, .82), (.2, .8), 13, paint('ribs', '#9ca0a8', '#b0b4bc'), '#686c74')
    house.panel('left', 6, house.length('left') - 6, 0, 10, BLUE_TANK, .12)
    house.windows((1, 3), [5], 3, 3, sides=('right', 'back left'))
    house.gable(8, 'x', SLATE)
    return m


def silos():
    """2115: two tall silos with blue caps."""
    m = tile(None)
    for x, y in ((15, 17), (29, 29)):
        turned(m, (x, y), [(.4, 6), (up(42), 6)], paint('ribs', '#9ca0a8', '#b8bcc4'), 14)
        turned(m, (x, y), [(up(42), 6.3), (up(45), 5), (up(47), .2)], BLUE_TANK, 14)
    beam(m, (15, 17, up(46)), (29, 29, up(46)), .5, STEEL)
    for i in range(5):
        m.lump(30 + i * 2, 10 + i % 2 * 3, 1.6, 2, YELLOW, random.Random(i))
    return m


def animal_sheds():
    """2111: two low sheds, open to the front."""
    m = tile(None)
    for b in ((.08, .46), (.54, .92)):
        house = House(m, (.15, .8), b, 9, TIMBER, '#3c2810')
        house.panel('left', 2, house.length('left') - 2, 0, 6.5, '#a87828', .12)
        house.gable(6, 'x', SLATE, .6)
    return m


def pen():
    """2117: a fenced pen with animals and a long trough."""
    m = tile(None)
    m.face([(3, 3, .4), (42, 3, .4), (42, 42, .4), (3, 42, .4)], DIRT)          # trodden inside the fence only
    for a, b in ((3, 3), (3, 42)), ((3, 42), (42, 42)), ((42, 42), (42, 3)), ((42, 3), (3, 3)):
        for i in range(7):
            x, y = (a[k] + (b[k] - a[k]) * i / 7 for k in (0, 1))
            m.box(x - .6, x + .6, y - .6, y + .6, .4, 4.5, PALE_TANK)
        beam(m, (*a, 3.4), (*b, 3.4), .3, PALE_TANK)
    m.box(32, 39, 6, 39, .4, 5, WHITE_WALL, SLATE)
    rnd = random.Random(2117)
    for i in range(6):
        x, y = 10 + (i % 2) * 11 + rnd.uniform(-2, 2), 9 + i * 5.5
        hide = ('#e8e4d8', '#7c4c24', '#282020')[i % 3]
        m.box(x, x + 5, y, y + 2.6, 2, 4.6, hide)
        m.box(x + 4.6, x + 6.6, y + .5, y + 2.1, 3.6, 5.8, hide)
        for dx in (.3, 4):
            m.box(x + dx, x + dx + .7, y + .3, y + 2.3, .4, 2, DARK)
    return m


# ---- factory and steel mill

def chimney(m, x, y, h, r=2.2, what=BRICK):
    turned(m, (x, y), [(.4, r), (up(h), r * .85)], what, 10)
    turned(m, (x, y), [(up(h), r), (up(h + 2), r)], IRON, 10, '#181818', 4)


def factory_chimneys():
    """2150: a blue-roofed works with three chimneys."""
    m = tile(CONCRETE)
    house = House(m, (.1, .9), (.3, .9), 14, BRICK, SAND)
    house.windows((2, 3), [3], 3, 6)
    house.gable(8, 'x', BLUE_ROOF)
    for x, h in ((8, 42), (16, 34), (24, 40)):
        chimney(m, x, 8, h)
    return m


def factory_tower():
    """2151: a tall brick block with a blue top and drums at its foot."""
    m = tile(CONCRETE)
    tower = House(m, (.15, .7), (.1, .6), 36, BRICK, SAND)
    tower.windows((2, 2), [6, 16, 26], 2.8, 4)
    tower.flat_roof('#484c58', SAND)
    wing = House(m, (.15, .5), (.6, .85), 26, BRICK, SAND)
    wing.windows((1, 2), [6, 16], 2.8, 4)
    wing.gable(6, 'y', BLUE_ROOF)
    for i in range(4):
        m.tube('x', (10 + i * 7, 3), 33, 39, 2.8, YELLOW, 10, cap=IRON)
    return m


def factory_hall():
    """2152: a long two-storey hall under a blue roof."""
    m = tile(CONCRETE)
    house = House(m, (.12, .84), (.04, .96), 20, BRICK, SAND)
    house.windows((4, 3), [3, 12], 3.4, 5)
    house.gable(11, 'y', BLUE_ROOF)
    return m


def factory_yard():
    """2149: a paved yard with crates and drums."""
    m = tile(CONCRETE)
    for x, y, h in ((8, 10, 7), (17, 12, 5), (9, 20, 4)):
        m.box(x, x + 7, y, y + 7, .4, .4 + up(h), BOARD_BOX)
    for x, y in ((30, 26), (36, 28), (31, 34), (37, 36)):
        turned(m, (x, y), [(.4, 2.6), (up(6), 2.6), (up(6.2), .2)], YELLOW, 10)
    return m


def mill_sheds():
    """2119: rows of low red sheds."""
    m = tile(CONCRETE)
    for i in range(3):
        house = House(m, (.08, .92), (.06 + i * .31, .32 + i * .31), 10, BRICK, SAND)
        house.windows((1, 4), [3], 2.6, 4, sides=('right', 'left'))
        house.gable(6, 'x', paint('ribs', '#7c3020', '#8c3c28'), .4)
    chimney(m, 41, 5, 22, 2, BLUE_TANK)
    return m


def mill_frame():
    """2121: an open furnace hall, its steel showing."""
    m = tile(CONCRETE)
    wall = House(m, (.1, .4), (.1, .9), 22, BRICK, SAND)
    wall.windows((3, 1), [8], 3.6, 6, sides=('left',))
    for x in (30, 40):
        for y in (8, 22, 37):
            m.box(x - 1, x + 1, y - 1, y + 1, .4, up(24), RED_IRON)
        beam(m, (x, 8, up(24)), (x, 37, up(24)), .9, RED_IRON)
    for y in (8, 22, 37):
        beam(m, (18, y, up(22)), (40, y, up(24)), .7, RED_IRON)
    turned(m, (31, 16), [(.4, 4), (up(8), 5.5)], IRON, 12, FIRE, 3)
    return m


def mill_chimney():
    """2123: a shed beside a banded chimney."""
    m = tile(CONCRETE)
    house = House(m, (.3, .9), (.25, .9), 11, BRICK, SAND)
    house.windows((2, 2), [3], 2.8, 4)
    house.gable(6, 'x', paint('ribs', '#7c3020', '#8c3c28'))
    chimney(m, 9, 10, 44, 3)
    for z in (30, 38):
        turned(m, (9, 10), [(up(z), 2.95), (up(z + 4), 2.9)], BLUE_TANK, 10)
    return m


def mill_yard():
    """2124: a yard with steel billets laid out."""
    m = tile(CONCRETE)
    for i in range(5):
        m.box(8, 37, 8 + i * 6.4, 11.4 + i * 6.4, .4, 2.6, '#686c74' if i % 2 else '#7c4c34')
    for y in (4, 41):
        m.box(4, 41, y - .5, y + .5, .4, 1.4, YELLOW)
    return m


def furnace():
    """2126: the tall blast furnace house with its glowing door."""
    m = tile(CONCRETE)
    house = House(m, (.12, .82), (.15, .85), 34, BRICK, SAND)
    house.panel('left', 6, house.length('left') - 6, 0, 17, IRON, .12)
    house.panel('left', 11, house.length('left') - 11, 0, 8, FIRE, .2)
    house.band(20, 4, .3, BLUE_TANK)
    house.gable(10, 'x', paint('ribs', '#7c3020', '#8c3c28'))
    beam(m, (41, 8, .4), (33, 10, up(34)), 2, IRON)
    return m


def mill_shed_chimney():
    """2128: a small furnace shed with a tall chimney."""
    m = tile(CONCRETE)
    house = House(m, (.3, .85), (.2, .75), 18, BRICK, SAND)
    house.windows((2, 2), [8], 2.8, 5)
    house.gable(8, 'y', paint('ribs', '#7c3020', '#8c3c28'))
    chimney(m, 9, 38, 50, 2.6)
    turned(m, (9, 38), [(up(34), 2.6), (up(40), 2.5)], BLUE_TANK, 10)
    return m


# ---- iron ore mine

def fence(m, sides):
    for a, b in sides:
        for i in range(8):
            x, y = (a[k] + (b[k] - a[k]) * i / 8 for k in (0, 1))
            m.box(x - .4, x + .4, y - .4, y + .4, .4, 5, PALE_TANK)


def heap(m, x, y, r, h, what, seed):
    rnd, n = random.Random(seed), 10
    rings = [[(x + reach * r * rnd.uniform(.8, 1.15) * math.cos(2 * math.pi * i / n),
               y + reach * r * rnd.uniform(.8, 1.15) * math.sin(2 * math.pi * i / n), z) for i in range(n)]
             for reach, z in ((1, .45), (.62, h * .6), (.25, h * .95))]
    for low, high in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            m.face([low[i], low[j], high[j]], what, (0, 0, 1))
            m.face([low[i], high[j], high[i]], what, (0, 0, 1))
    for i in range(n):
        m.face([rings[-1][i], rings[-1][(i + 1) % n], (x, y, h)], what, (0, 0, 1))


def pit(number):
    """2325 and 2327: broken red ground inside a fence."""
    def build():
        m = tile()
        rnd = random.Random(number)
        for i in range(5):
            heap(m, rnd.uniform(12, 33), rnd.uniform(12, 33), rnd.uniform(7, 12), rnd.uniform(3, 7), ROCK, number * 10 + i)
        fence(m, [((2, 2), (43, 2)), ((2, 43), (2, 2))])
        return m
    return build


def ore_shed():
    """2331: a long low shed over the ore sorting."""
    m = tile()
    house = House(m, (.06, .94), (.2, .8), 9, TIMBER, '#3c2810')
    house.panel('left', 4, house.length('left') - 4, 0, 6, DARK, .12)
    house.gable(7, 'x', paint('ribs', '#585c64', '#686c74'))
    return m


def ore_crusher():
    """2339: a yellow digging machine among the ore."""
    m = tile()
    heap(m, 14, 30, 11, 6, ROCK, 2339)
    for y in (10, 22):
        m.box(14, 36, y, y + 4, .4, 4, IRON)
    m.box(17, 33, 11, 25, 4, 11, YELLOW, '#b88818')
    m.box(19, 26, 13, 20, 11, up(17), GLASS, YELLOW)
    beam(m, (30, 18, 11), (37, 30, up(27)), 1.2, YELLOW)
    beam(m, (37, 30, up(27)), (16, 31, up(11)), .9, YELLOW)
    m.box(12, 19, 28, 35, up(6), up(12), IRON)
    return m


# ---- bank

def bank(number):
    """2180 and 2181: the two halves of a stone bank with columns along its fronts."""
    def build():
        m = tile(paint('speckle', '#747478', '#68686c', '#808084'))
        first = number == 2180
        house = House(m, (.14, .86), (.1, 1) if first else (0, .9), 18, WHITE_WALL, '#e0e0d8')
        house.windows((3, 2), [3], 3, 9, sides=('left', 'back right'))
        for side in ('left', 'back right'):
            long = house.length(side)
            for i in range(5):
                u = 1.5 + (long - 3) * i / 4
                house.slab(side, u - 1, u + 1, 0, 15, 2.2, '#e8e8e0')
            house.slab(side, 0, long, 15, 17.5, 2.8, '#d0d0c8')
        end = 'back left' if first else 'right'
        house.panel(end, house.length(end) / 2 - 3, house.length(end) / 2 + 3, 0, 10, '#481408', .12)
        house.flat_roof('#5c6444', '#e0e0d8', 2, 1.4)
        m.box(MID_X - 7, MID_X + 7, house.y0 + 6, house.y1 - 6, house.z1, house.z1 + up(3), '#708054')
        return m
    return build


# The forest's own stack of logs: 2071 without a floor, which the sawmill keeps.
OWN_FOREST_LOGS = 302071
MODELS = {602013: winding_wheels, 602174: walking_beam, 2174: pump_jack, 2086: flare_tower, 2089: cracker, 2092: columns, 2083: tall_tank, 2080: round_tank,
          2095: refinery_office, 2098: oil_rig, 2108: lambda: farm_house(True), 2109: lambda: farm_house(False),
          2113: farm_barn, 2115: silos, 2111: animal_sheds, 2117: pen, 2150: factory_chimneys, 2151: factory_tower,
          2152: factory_hall, 2149: factory_yard, 2119: mill_sheds, 2121: mill_frame, 2123: mill_chimney,
          2124: mill_yard, 2126: furnace, 2128: mill_shed_chimney, 2325: pit(2325), 2327: pit(2327),
          2331: ore_shed, 2339: ore_crusher, 2180: bank(2180), 2181: bank(2181),
          2013: winding_tower, 2018: mine_office, 2021: mine_hall, 2022: tile, 2023: coal_heap, 2047: cooling_tower,
          2050: boiler_house, 2053: switch_house, 2063: big_barn, 2066: saw_shed, 2069: double_barn,
          2070: lambda: logs(BARK), 2071: lambda: logs(BROWN_BARK, True), 2077: clearing,
          OWN_FOREST_LOGS: lambda: logs(BROWN_BARK, True, None)}
