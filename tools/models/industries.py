"""The pieces industries are built from, one to a tile, each designed after its OpenGFX sprite."""
import math, random
from buildings import House, RUST, SLATE, TAN, rows
from kit import Model, TILE, cross, normal, paint, shade, up

DIRT = paint('speckle', '#583010', '#4c2808', '#643818', '#582c0c', '#6c4020', '#4c3414')
EARTH = paint('speckle', '#3c681c', '#4c7420', '#345c18', '#5c5c24', '#446c24', '#3c6420')
COAL = paint('speckle', '#101010', '#202020', '#181818', '#303030', '#404040')
OCHRE = paint('brick', '#a08450', '#94783c', '#ac9058', '#8c7038', '#b49c64', '#988048')
TIMBER = paint('boards', '#6c3818', '#5c2c10', '#784420', '#643414')
BATTENS = paint('boards', '#7c5010', '#6c440c', '#885c18', '#744c10')
TOWER = paint('speckle', '#a08450', '#947844', '#a88c58', '#8c6c38', '#b09864')
BARK = paint('bark', '#282828', '#383838', '#303030', '#202020')
BROWN_BARK = paint('bark', '#784810', '#8c5814', '#6c4010', '#9c6820')
CUT = paint('speckle', '#d89420', '#c88418', '#e0a438')
SAWN = paint('planks', '#d8c078', '#c8b068', '#e0cc8c', '#b89c50')
GLASS = paint('glass', '#282c54', '#303454', '#3c4064', '#505074')
IRON, STEEL, DARK, SAND = '#484848', '#747474', '#1c1410', '#c8b078'


def tile(what=DIRT):
    m, z = Model(), .4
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
        m.tube('x', (y, top + 1.5), x - .5, x + .5, 5, IRON, 14, cap='#606060')
        m.tube('x', (y, top + 1.5), x - .7, x + .7, 1.2, STEEL, 8)
    for z in (30, 40, 46):
        for dy in (-1.8, 1.8):
            beam(m, (.16 * TILE, y + dy, up(z)), (.4 * TILE, y + dy, up(z)), .35, STEEL)
    for k in (.45, .75):
        beam(m, (.16 * TILE, y + (.97 * TILE - y) * k, top * (1 - k)), (.4 * TILE, y + (.97 * TILE - y) * k, top * (1 - k)), .4, IRON)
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


def logs(bark, spread_out=False):
    """2070 and 2071: a stack of logs lying along y, cut ends showing."""
    m, rnd = tile(), random.Random(2070 + spread_out)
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
    m = tile(EARTH)
    for x, y in ((.5, .5), (.5, .14), (.14, .5), (.86, .5), (.5, .86)):
        m.tube('z', (x * TILE, y * TILE), .4, 2.4, 1.5, BROWN_BARK, 8, 1.2, CUT)
    return m


MODELS = {2013: winding_tower, 2018: mine_office, 2021: mine_hall, 2022: tile, 2023: coal_heap, 2047: cooling_tower,
          2050: boiler_house, 2053: switch_house, 2063: big_barn, 2066: saw_shed, 2069: double_barn,
          2070: lambda: logs(BARK), 2071: lambda: logs(BROWN_BARK, True), 2077: clearing}
