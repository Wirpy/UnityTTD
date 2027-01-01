"""Houses, each designed after its OpenGFX sprite, on the footprint tools/gfx/houses.py measured.

A house is one or two rectangular blocks. Walls are named as OpenTTD shows them: 'left' and
'right' face the viewer, 'back right' and 'back left' lie behind and repeat the wall opposite.
Heights are sprite pixels (a storey is about six), widths along a wall are model lengths.
"""
import json, os
from kit import Model, TILE, paint, shade, up

FOOTPRINTS = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/OpenGFX/houses.json')))

RED = paint('brick', '#9c4838', '#88382c', '#ac5848', '#9c4838', '#7c3024', '#a85040')
RUST = paint('brick', '#94583a', '#a05c38', '#a86444', '#8c5030', '#7c3c20', '#bc7450')
TAN = paint('brick', '#b09c6c', '#a08058', '#b0905c', '#a08058', '#c4b488', '#8c6c40')
CREAM = paint('speckle', '#c8c08c', '#d0c898', '#c0b484', '#c8c08c')
STONE = paint('brick', '#747474', '#646464', '#848484', '#747474', '#5c5c5c', '#7c7c7c')
CONCRETE = paint('speckle', '#686868', '#606060', '#707070', '#686868')
WHITE = paint('speckle', '#b4b4b4', '#acacac', '#bcbcbc', '#b4b4b4')
TIMBER = paint('boards', '#6c4c1c', '#5c3c14', '#785828', '#684818')
DARK_RED = paint('ribs', '#6c2418', '#7c3024', '#602014')

WINE = paint('tiles', '#701020', '#882034', '#701020', '#541c10', '#404040', '#303030')
BROWN = paint('tiles', '#7c4808', '#8c5410', '#744008', '#a06420', '#6c3804')
SLATE = paint('tiles', '#505050', '#484848', '#5c5c5c', '#444444', '#545454')
GOLD = paint('tiles', '#8c7828', '#a08c3c', '#7c6c20', '#a87820', '#948438')
MAROON = paint('tiles', '#742014', '#682010', '#802c1c', '#742014')
GRAVEL = paint('speckle', '#404040', '#303030', '#505050', '#404040', '#484848', '#202020')
PALE = paint('speckle', '#808080', '#747474', '#8c8c8c', '#808080')
PINK = paint('speckle', '#a06464', '#946060', '#a87070', '#8c6c70')

GLASS = paint('glass', '#303454', '#505074', '#646488', '#8484a4')
DOOR, SOOT = '#4c2810', '#282828'
ORANGE, SAND, LIGHT, GREY = '#c87c58', '#d8c890', '#dcdcdc', '#a0a0a0'
SIDES = ('left', 'right', 'back right', 'back left')


class House:
    """`clear`: how high each wall is hidden by the other block, so nothing is wasted behind it."""

    def __init__(self, m, a, b, height, wall, trim, base=0, clear=None, plinth=None):
        self.m, self.wall, self.trim, self.clear = m, wall, trim, clear or {}
        self.blocked = []                  # (side, u0, u1, height) of wall that another block hides
        self.x0, self.x1, self.y0, self.y1 = a[0] * TILE, a[1] * TILE, b[0] * TILE, b[1] * TILE
        self.base, self.top = base, base + height
        self.z1 = up(base + height)
        foot = base
        if plinth:
            foot, colour = plinth
            m.box(self.x0, self.x1, self.y0, self.y1, up(base), up(foot), colour)
        m.box(self.x0, self.x1, self.y0, self.y1, up(foot), self.z1, wall, base=wall if base else None)

    def length(self, side):
        return self.y1 - self.y0 if side in ('left', 'back right') else self.x1 - self.x0

    def at(self, side, u, z, out):
        """A point on a wall: u along it, z pixels up, standing `out` from it."""
        return {'left': (self.x1 + out, self.y0 + u, up(z)), 'back right': (self.x0 - out, self.y0 + u, up(z)),
                'right': (self.x0 + u, self.y1 + out, up(z)), 'back left': (self.x0 + u, self.y0 - out, up(z))}[side]

    def panel(self, side, u0, u1, z0, z1, colour, out=.1):
        """A flat rectangle on a wall."""
        look = {'left': (1, 0, 0), 'back right': (-1, 0, 0), 'right': (0, 1, 0), 'back left': (0, -1, 0)}[side]
        self.m.face([self.at(side, u, z, out) for u, z in ((u0, z0), (u1, z0), (u1, z1), (u0, z1))], colour, look)

    def slab(self, side, u0, u1, z0, z1, out, colour, top=None):
        """A box standing out from a wall."""
        a, b = self.at(side, u0, z0, 0), self.at(side, u1, z1, out)
        self.m.box(a[0], b[0], a[1], b[1], a[2], b[2], colour, top, base=colour if z0 > self.base else None,
                   skip={'left': 'x', 'back right': 'X', 'right': 'y', 'back left': 'Y'}[side])

    def windows(self, columns, rows, w=2.8, h=3.4, sides=SIDES, skip=(), sill=None, split=True, glass=GLASS):
        """columns: how many on the (left, right) walls, or a list of places from 0 to 1. rows: the
        height of each row's foot. skip: (column, row) pairs left out on the walls that are seen."""
        for side in sides:
            across, long = columns[0 if side in ('left', 'back right') else 1], self.length(side)
            places = [(i + .5) / across for i in range(across)] if isinstance(across, int) else across
            for i, place in enumerate(places):
                for j, z in enumerate(rows):
                    if (i, j) in skip or z < self.clear.get(side, 0):
                        continue
                    u = place * long
                    if any(side == s and u + w / 2 > u0 and u - w / 2 < u1 and z < top for s, u0, u1, top in self.blocked):
                        continue
                    self.panel(side, u - w / 2, u + w / 2, z, z + h, glass)
                    if split:
                        self.panel(side, u - .13, u + .13, z, z + h, sill or self.trim, .16)
                    self.sill(side, u - w / 2 - .3, u + w / 2 + .3, z, sill or self.trim)

    def sill(self, side, u0, u1, z, colour):
        self.panel(side, u0, u1, z - .5, z, colour, .45)
        corners = [self.at(side, u, z, out) for u, out in ((u0, 0), (u1, 0), (u1, .45), (u0, .45))]
        self.m.face(corners, colour, (0, 0, 1))

    def piers(self, columns, z0, z1, colour=None, w=.9, out=.45, sides=SIDES):
        """Upright strips between the windows and at the corners."""
        for side in sides:
            n, long = columns[0 if side in ('left', 'back right') else 1], self.length(side)
            for i in range(n + 1):
                low = max(z0, self.clear.get(side, 0))
                if low < z1:
                    u = min(max(long * i / n, w / 2), long - w / 2)
                    self.slab(side, u - w / 2, u + w / 2, low, z1, out, colour or self.trim)

    def band(self, z, h=.7, out=.35, colour=None):
        """A course of stone right round the building."""
        colour = colour or self.trim
        self.m.box(self.x0 - out, self.x1 + out, self.y0 - out, self.y1 + out, up(z), up(z + h), colour, base=colour)

    def flat_roof(self, colour=GRAVEL, edge=None, h=1.6, t=1.2):
        x0, x1, y0, y1, z = self.x0, self.x1, self.y0, self.y1, self.z1
        edge = edge or self.trim
        self.m.face([(x0, y0, z + .15), (x1, y0, z + .15), (x1, y1, z + .15), (x0, y1, z + .15)], colour)
        for a in ((x0 - .3, x1 + .3, y0 - .3, y0 + t), (x0 - .3, x1 + .3, y1 - t, y1 + .3),
                  (x0 - .3, x0 + t, y0 + t, y1 - t), (x1 - t, x1 + .3, y0 + t, y1 - t)):
            self.m.box(*a, z - .4, z + h, edge, base=edge)

    def mansard(self, rise, tiles, top, edge=None, lean=4):
        """Steep tiled sides round a flat top."""
        x0, x1, y0, y1, z, zr = self.x0, self.x1, self.y0, self.y1, self.z1, self.z1 + up(rise)
        ring = lambda i, z: [(x0 + i, y0 + i, z), (x1 - i, y0 + i, z), (x1 - i, y1 - i, z), (x0 + i, y1 - i, z)]
        self.m.solid(ring(-.4, z + .3), ring(lean, zr), tiles, top)
        self.m.box(x0 - .4, x1 + .4, y0 - .4, y1 + .4, z - .4, z + .3, edge or self.trim, base=edge or self.trim)
        i, t = lean - .2, .9
        for a in ((x0 + i, x1 - i, y0 + i, y0 + i + t), (x0 + i, x1 - i, y1 - i - t, y1 - i),
                  (x0 + i, x0 + i + t, y0 + i + t, y1 - i - t), (x1 - i - t, x1 - i, y0 + i + t, y1 - i - t)):
            self.m.box(*a, zr - .4, zr + .5, edge or self.trim)

    def gable(self, rise, along, tiles, over=.8, wall=None, coping=None):
        """A pitched roof with its ridge along x or y."""
        x0, x1, y0, y1, z, zr = self.x0, self.x1, self.y0, self.y1, self.z1, self.z1 + up(rise)
        swap = along == 'x'
        if swap:
            x0, x1, y0, y1 = y0, y1, x0, x1
        put = (lambda p: (p[1], p[0], p[2])) if swap else (lambda p: p)

        def face(points, colour, out):
            self.m.face([put(p) for p in points], colour, put(out))
        mid, half = (x0 + x1) / 2, (x1 - x0) / 2
        slope, edge, thick = (zr - z) / half, coping or shade(self.trim, .8), .7
        for y, s in ((y0, -1), (y1, 1)):
            face([(x0, y, z), (x1, y, z), (mid, y, zr)], wall or self.wall, (0, s, 0))
        e0, e1, reach = y0 - over, y1 + over, half + over
        low = zr - reach * slope
        for s in (1, -1):
            foot, near = mid + s * reach, (s * slope, 0, 1)
            face([(foot, e0, low + thick), (foot, e1, low + thick), (mid, e1, zr + thick), (mid, e0, zr + thick)], tiles, near)
            face([(foot, e0, low), (foot, e1, low), (foot, e1, low + thick), (foot, e0, low + thick)], edge, (s, 0, 0))
            face([(foot, e0, low), (foot, e1, low), (mid, e1, zr), (mid, e0, zr)], edge, (-s * slope, 0, -1))
            for y, d in ((e0, -1), (e1, 1)):
                face([(foot, y, low), (foot, y, low + thick), (mid, y, zr + thick), (mid, y, zr)], edge, (0, d, 0))
            if coping:                                            # end walls standing up past the roof
                for y in (y0 - .3, y1 - .9):
                    ring = [(mid + s * (half + .4), z - .3), (mid + s * (half + .4), z + 1.7), (mid, zr + 1.9), (mid, zr)]
                    for k, d in ((y, -1), (y + 1.2, 1)):
                        face([(p, k, q) for p, q in ring], coping, (0, d, 0))
                    face([(ring[1][0], y, ring[1][1]), (ring[1][0], y + 1.2, ring[1][1]), (mid, y + 1.2, ring[2][1]), (mid, y, ring[2][1])], coping, near)
                    face([(ring[0][0], y, ring[0][1]), (ring[0][0], y + 1.2, ring[0][1]), (ring[1][0], y + 1.2, ring[1][1]), (ring[1][0], y, ring[1][1])], coping, (s, 0, 0))
        self.ridge = zr

    def dormer(self, side, u, w, rise, deep, tiles, wall=None):
        """A small gable standing on a wall's top, its roof running back into the big one."""
        z = self.top
        look = {'left': (1, 0, 0), 'back right': (-1, 0, 0), 'right': (0, 1, 0), 'back left': (0, -1, 0)}[side]
        a, b, tip = self.at(side, u - w / 2, z, .3), self.at(side, u + w / 2, z, .3), self.at(side, u, z + rise, .3)
        end = self.at(side, u, z + rise, -deep)
        self.m.face([a, b, tip], wall or self.wall, look)
        along = (0, 1, 0) if side in ('left', 'back right') else (1, 0, 0)
        for foot, s in ((a, -1), (b, 1)):
            self.m.face([foot, tip, end], tiles, (along[0] * s, along[1] * s, .5))

    def chimney(self, place, colour, h=4, w=2.4):
        """On the ridge, `place` from 0 to 1 along it (or an x, y pair of such)."""
        px, py = place
        x, y = self.x0 + (self.x1 - self.x0) * px, self.y0 + (self.y1 - self.y0) * py
        z0, z1 = self.z1, getattr(self, 'ridge', self.z1) + h
        self.m.box(x - w / 2, x + w / 2, y - w / 2, y + w / 2, z0, z1, colour)
        self.m.box(x - w / 2 - .3, x + w / 2 + .3, y - w / 2 - .3, y + w / 2 + .3, z1, z1 + .7, ORANGE if colour != STONE else GREY, '#282020', '#282020')


def rows(start, step, count):
    return [start + step * i for i in range(count)]


def clear_of(wing, house):
    """The wing's footprint cut back to stand against the house where the two overlap, so that
    neither comes up through the other. It is cut the way that leaves the most of it."""
    (a0, a1), (b0, b1), (c0, c1), (d0, d1) = wing['a'], wing['b'], house['a'], house['b']
    if min(a1, c1) <= max(a0, c0) or min(b1, d1) <= max(b0, d0):
        return (a0, a1), (b0, b1)
    left = [((a0, c0), (b0, b1)), ((c1, a1), (b0, b1)), ((a0, a1), (b0, d0)), ((a0, a1), (d1, b1))]
    return max(left, key=lambda p: max(0, p[0][1] - p[0][0]) * max(0, p[1][1] - p[1][0]))


def hide(house, other):
    """Marks the stretches of a house's walls that another block stands against."""
    for side, mine, theirs, along0, along1, lo, hi in (
            ('left', house.x1, other.x0, house.y0, house.y1, other.y0, other.y1),
            ('back right', house.x0, other.x1, house.y0, house.y1, other.y0, other.y1),
            ('right', house.y1, other.y0, house.x0, house.x1, other.x0, other.x1),
            ('back left', house.y0, other.y1, house.x0, house.x1, other.x0, other.x1)):
        u0, u1 = max(along0, lo), min(along1, hi)
        if abs(mine - theirs) < .01 and u1 > u0:
            # Up to a little above the other's roof edge.
            house.blocked.append((side, u0 - along0, u1 - along0, other.top + 1.2))


# ---- cottages: everything the sprites differ in, in one table

def cottage(number, wall, trim, tiles, stack, columns, end=None, wing=None, wing_columns=(1, 1), wing_roof=GRAVEL):
    """stack: where the chimney stands. end: another paint for the end walls, as on 1446."""
    m, blocks = Model(), FOOTPRINTS[str(number)]
    size = blocks[0]
    house = House(m, size['a'], size['b'], size['h'], wall, trim)
    if len(blocks) > 1:                                           # the wing stands against the house
        a, b = clear_of(blocks[1], size)
        part = House(m, a, b, blocks[1]['h'], wall, trim)
        hide(house, part)
        hide(part, house)
    along = 'x' if size['roof'] == 'gableA' else 'y'
    ends = ('left', 'back right') if along == 'x' else ('right', 'back left')
    if end:
        for side in ends:
            house.panel(side, 1, house.length(side) - 1, 0, size['h'], end, .05)
    floors = [1.6, 7.6] if size['h'] > 9 else [2]
    house.windows(columns, floors, 2.6, 3.4)
    house.band(0, .7, .25, shade(wall, .75))
    house.gable(size['rh'] + .3, along, tiles, wall=end)
    for side in ends:                                             # a little window under the ridge
        middle = house.length(side) / 2
        if size['h'] > 9:
            house.panel(side, middle - .8, middle + .8, size['h'] + 1, size['h'] + 3, GLASS, .1)
    if stack:
        house.chimney(stack, STONE if wall == STONE else RUST if wall != RED else RED)
    side = 'left' if along == 'y' else 'right'
    middle = house.length(side) * (.5 if columns[0 if along == 'y' else 1] % 2 == 0 else 1 / 3)
    house.slab(side, middle - 1.1, middle + 1.1, 0, 4.6, .15, DOOR)
    if len(blocks) > 1:
        part.windows(wing_columns, [2], 2.6, 3.4)
        part.band(0, .7, .25, shade(wall, .75))
        part.flat_roof(wing_roof, trim, 1, .8)
    return m


COTTAGES = {
    1446: (RUST, ORANGE, BROWN, (.5, .1), (4, 2), CREAM),
    1488: (RED, ORANGE, WINE, (.5, .1), (3, 2)),
    1490: (STONE, GREY, WINE, (.1, .5), (2, 3)),
    1492: (RUST, ORANGE, WINE, (.5, .93), (3, 2), None, None, (1, 1), WINE),
    1494: (STONE, GREY, BROWN, (.97, .5), (1, 4)),
    1496: (RUST, ORANGE, BROWN, (.12, .5), (2, 3), CREAM),
    1500: (RUST, ORANGE, GOLD, (.5, .08), (3, 2), None, None, (3, 1)),
    1512: (RED, ORANGE, WINE, (.08, .5), (2, 3), None, None, (1, 2)),
    1518: (RED, ORANGE, BROWN, (.35, .5), (2, 3), None, None, (1, 1), '#c88c68'),
    1567: (STONE, GREY, WINE, (.5, .08), (3, 2), None, None, (3, 1), MAROON),
    1569: (TAN, SAND, SLATE, (.1, .5), (2, 3), CREAM),
    1575: (RED, ORANGE, SLATE, (.5, .7), (3, 2), None, None, (2, 1), '#c88c68'),
}


def bungalow():
    """1506: a low L of pale brick under one big slate roof."""
    m, size = Model(), FOOTPRINTS['1506'][0]
    (a0, a1), (b0, b1) = size['a'], size['b']
    middle = b0 + (b1 - b0) * .45
    front = House(m, (a0, a1), (middle, b1), 7, TAN, SAND)
    front.windows((2, 4), [1.8], 2.8, 3.4)
    front.gable(5, 'x', SLATE)
    front.chimney((.12, .5), TAN)
    wing = House(m, (a0 + .08, a1 - .1), (b0, middle + .1), 7, TAN, SAND)
    wing.windows((1, 3), [1.8], 2.8, 3.4, sides=('left', 'back right', 'back left'))
    wing.gable(4, 'x', SLATE)
    for house in (front, wing):
        house.band(0, .7, .25, shade(TAN, .75))
    front.slab('right', 8.5, 10.6, 0, 4.8, .15, DOOR)
    return m


# ---- blocks filling a tile

def canopy(house, side, u0, u1, z):
    house.slab(side, u0, u1, z, z + .8, 2.4, SOOT)


def shop(house, side, count, h=5, frame=DOOR):
    """A row of big ground-floor windows."""
    long = house.length(side)
    house.panel(side, .8, long - .8, 0, h + .6, frame, .06)
    for i in range(count):
        w = (long - 2) / count
        house.panel(side, 1 + i * w + .25, 1 + (i + 1) * w - .25, .5, h, GLASS, .14)


def red_block():
    """1423: seven storeys of red piers on a dark foot, a grey house with a wine roof behind."""
    m = Model()
    front = House(m, (.47, 1), (0, 1), 46, RED, ORANGE, clear={'back right': 38}, plinth=(7, DARK_RED))
    front.windows((8, 4), rows(8, 5.5, 7), 2.5, 3.2, split=False)
    front.piers((8, 4), 7, 46, shade(ORANGE, .85), .8, .4)
    front.flat_roof(PALE)
    back = House(m, (0, .47), (0, 1), 37, STONE, GREY, clear={'left': 99})
    back.windows((8, [.16, .3, .7, .84]), rows(2, 6, 6))
    back.mansard(9, WINE, PINK, ORANGE)
    return m


def hotel():
    """1425: a red corner house with a wine mansard, a grey gabled one behind it."""
    m = Model()
    front = House(m, (.47, 1), (0, 1), 34, RED, ORANGE, clear={'back right': 99})
    front.windows((8, 4), rows(8, 6.4, 4), skip=[(i, 2) for i in (2, 3, 4, 5)])
    for side, n in (('left', 8), ('right', 4), ('back left', 4)):
        shop(front, side, n)
    canopy(front, 'left', 11, 30, 20.2)
    front.band(6.4)
    front.mansard(10, WINE, PINK, ORANGE)
    back = House(m, (0, .47), (0, 1), 33, STONE, GREY, clear={'left': 99})
    back.windows((8, [.32, .46, .7, .84]), rows(2, 6.2, 5))
    back.gable(14, 'y', BROWN, coping=GREY)
    return m


def grey_tower():
    """1442: a concrete slab on legs, white sills, a lift house on the roof."""
    m = Model()
    (a, b), leg = (FOOTPRINTS['1442'][0][k] for k in 'ab'), .05
    foot = House(m, (a[0] + leg, a[1] - leg), (b[0] + leg, b[1] - leg), 13, CONCRETE, GREY)
    foot.piers((6, 6), 0, 13, CONCRETE, 1.6, 1)
    for side in SIDES:
        middle = foot.length(side) / 2
        foot.panel(side, middle - 4, middle + 4, 0, 7, GLASS, .2)
        foot.slab(side, middle - 5, middle + 5, 7, 8, 1.6, SOOT)
    tower = House(m, a, b, 33, CONCRETE, LIGHT, 13)
    tower.windows((8, 8), rows(14.5, 4.5, 7), 2.4, 2.8, split=False)
    tower.piers((2, 2), 13, 46, shade(CONCRETE, .9), 1.6, .5)
    tower.flat_roof(GRAVEL)
    lift = House(m, (.3, .52), (.06, .28), 6, CONCRETE, LIGHT, 46)
    lift.flat_roof('#202020', h=.8)
    return m


def frame_offices():
    """1460: a pale stone frame filled with red panels, three deep cornices on top."""
    m, size = Model(), FOOTPRINTS['1460'][0]
    house = House(m, size['a'], size['b'], 34, paint('speckle', '#949494', '#8c8c8c', '#9c9c9c'), '#a8a8a8')
    for side in SIDES:
        long = house.length(side)
        for i in range(2):
            u = long * (.27 + .46 * i)
            for z in (1.5, 10, 18.5):
                house.panel(side, u - 5.6, u + 5.6, z, z + 6.6, RED, .06)
                for k in (-1.7, 1.7):
                    house.panel(side, u + k - 1.35, u + k + 1.35, z + 1.6, z + 5, GLASS, .12)
                house.sill(side, u - 3.6, u + 3.6, z + 1.6, ORANGE)
        for u in (0, long / 2, long):
            u = min(max(u, .9), long - .9)
            house.slab(side, u - .9, u + .9, 0, 27, .8, '#9c9c9c')
    for z, out in ((26.5, .9), (29, 1.3), (31.5, 1.7)):
        house.band(z, 1.4, out)
    house.flat_roof(GRAVEL)
    return m


def arcade():
    """1463: a red flat-roofed half beside a brick half with a slate mansard and a cream front."""
    m = Model()
    flat = House(m, (0, 1), (0, .5), 37, RED, ORANGE, clear={'right': 99})
    flat.windows((4, 8), rows(8, 6, 5))
    for side in ('left', 'back right'):
        shop(flat, side, 4, 5, SAND)
    flat.windows((4, 8), [1.6], sides=('back left',))
    flat.band(6.6)
    flat.band(13.2, .5, .25)
    flat.flat_roof(GRAVEL)
    front = House(m, (0, 1), (.5, 1), 29, RUST, ORANGE, clear={'back left': 99})
    front.windows((4, [.07, .19, .81, .93]), rows(2, 5.6, 5))
    long = front.length('right')
    front.slab('right', long * .3, long * .7, 0, 25, .4, CREAM)
    for i in range(4):
        for z in rows(1.5, 5, 5):
            u = long * (.35 + .1 * i)
            front.panel('right', u - 1.4, u + 1.4, z, z + 3.6, GLASS, .5)
    canopy(front, 'right', long * .28, long * .72, 25.4)
    front.mansard(9, SLATE, GRAVEL, RUST, 5)
    for u in (.2, .5, .8):                                        # windows in the roof
        w = 5 if u == .5 else 2
        front.m.box(long * u - w, long * u + w, front.y1 - 3.4, front.y1 - .3, up(30), up(35.5), RUST, SLATE)
        front.panel('right', long * u - w + .5, long * u + w - .5, 31, 34.6, GLASS, -.2)
    return m


def shops_and_offices():
    """1466: a tan six-row office block behind a brown gabled shop with a wine-red roof."""
    m = Model()
    back = House(m, (0, .47), (0, 1), 37, TAN, SAND, clear={'left': 20})
    back.windows((8, 4), rows(11.4, 6, 4))
    for side in ('right', 'back left', 'back right'):
        shop(back, side, 4 if side != 'back right' else 8, 5.4, SAND)
    back.band(8.4, 1)
    back.flat_roof(GRAVEL)
    front = House(m, (.47, 1), (0, 1), 19, RUST, ORANGE, clear={'back right': 99})
    front.windows((8, 4), rows(1.6, 6.2, 3), skip=[(2, 1), (3, 1), (4, 1), (0, 0), (1, 0), (6, 0), (7, 0)])
    for u0, u1 in ((.8, 9.6), (35.6, 44.4)):
        front.panel('left', u0, u1, 0, 5.8, DOOR, .12)
        for i in range(3):
            w = (u1 - u0) / 3
            front.panel('left', u0 + i * w + .25, u0 + (i + 1) * w - .25, .5, 5.2, GLASS, .2)
    canopy(front, 'left', 11.5, 28, 7.4)
    for z in (6.6, 12.8, 18.2):
        front.band(z, .6, .3)
    front.gable(14, 'y', WINE, coping=ORANGE)
    for side in ('right', 'back left'):
        middle = front.length(side) / 2
        for u in (-1.9, 1.9):
            front.panel(side, middle + u - 1.2, middle + u + 1.2, 21, 24.4, GLASS, .1)
    return m


def tan_block():
    """1469: seven tan storeys under a maroon mansard, a rusty gabled neighbour on the left."""
    m = Model()
    main = House(m, (0, 1), (.5, 1), 46, TAN, SAND, clear={'back left': 36})
    main.windows(([.2, .36, .64, .8], [.08, .19, .44, .56, .81, .92]), rows(2, 6.3, 7), skip=[(2, 0), (3, 0)])
    main.panel('right', 17, 28.2, 0, 6, DOOR, .08)
    main.panel('right', 17.6, 27.6, .4, 5.4, GLASS, .14)
    main.band(8.8)
    main.piers((1, 4), 9.5, 46, shade(TAN, .92), 1.3, .4)
    main.mansard(8, MAROON, PALE, SAND, 3.4)
    side = House(m, (0, 1), (0, .5), 33, RUST, ORANGE, clear={'right': 99})
    side.windows(([.3, .5, .7], 8), rows(2, 6.4, 5))
    side.band(8.8)
    side.gable(13, 'x', WINE, coping=ORANGE)
    return m


def warehouse():
    """1475: brown boards, a strip of small windows under two slate roofs side by side."""
    m, size = Model(), FOOTPRINTS['1475'][0]
    b0, b1 = size['b']
    house = House(m, size['a'], size['b'], 19, TIMBER, SAND)
    house.windows((8, 9), [13.2], 2.2, 3, split=False)
    for z in (12.4, 16.8):
        house.band(z, .5, .2, '#a08850')
    for side, u in (('left', .62), ('right', .6), ('back right', .4)):
        u *= house.length(side)
        house.panel(side, u - 2.8, u + 2.8, 0, 7, '#181818', .1)
    for i in range(2):
        half = House(m, size['a'], (b0 + (b1 - b0) * i / 2, b0 + (b1 - b0) * (i + 1) / 2), 19, TIMBER, '#585858', 0)
        half.m.faces = half.m.faces[:-5]                          # only its roof is wanted
        half.gable(5, 'x', SLATE, .6)
    return m


def white_corner():
    """1478: a white corner house with a brown roof in front of a tall red one."""
    m = Model()
    front = House(m, (.47, 1), (0, 1), 27, WHITE, LIGHT, clear={'back right': 99})
    front.windows(([.1, .22, .44, .56, .78, .9], [.3, .46, .68, .84]), rows(1.8, 6.6, 4), skip=[(2, 0), (3, 0)])
    for side in ('left', 'right', 'back left'):
        long = front.length(side)
        front.slab(side, long * .36, long * .64, 8, 21, .5, WHITE)
        for z in (9, 15.2):
            for u in (.43, .57):
                front.panel(side, long * u - 1.5, long * u + 1.5, z, z + 4.6, GLASS, .6)
    front.panel('left', 20, 25.2, 0, 5.6, SOOT, .12)
    front.band(7, 1, .7)
    front.band(21.4, .6, .5)
    front.mansard(9, BROWN, BROWN, LIGHT, 4)
    for u in (.2, .5, .8):
        w, u = (4.6 if u == .5 else 1.9), u * TILE
        front.m.box(front.x1 - 3.4, front.x1 - .3, u - w, u + w, up(28), up(33), WHITE, BROWN)
        front.panel('left', u - w + .5, u + w - .5, 28.8, 32.2, GLASS, -.2)
    back = House(m, (0, .47), (0, 1), 42, RED, ORANGE, clear={'left': 38})
    back.windows((8, 4), rows(2, 6.3, 6))
    back.mansard(9, WINE, PINK, ORANGE)
    return m


def flats():
    """1523: an L of red flats, four storeys, pale roof."""
    m, blocks = Model(), FOOTPRINTS['1523']
    for size, columns, hidden in zip(blocks, ((3, 3), (6, 3)), ('back right', 'none')):
        house = House(m, size['a'], size['b'], 25 if hidden == 'none' else 24.6, RED, ORANGE, clear={hidden: 99})
        house.windows(columns, rows(1.8, 6, 4))
        house.band(0, .8, .25, shade(RED, .7))
        house.flat_roof(PALE)
    return m


def rust_flats():
    """1529: rusty flats with a cream front and a round tank on a pinkish roof."""
    m, size = Model(), FOOTPRINTS['1529'][0]
    house = House(m, size['a'], size['b'], 27, RUST, ORANGE)
    for side in ('right', 'back left'):
        long = house.length(side)
        house.slab(side, long * .24, long * .8, 0, 25.6, .3, CREAM)
        for u in (.32, .44, .6, .72):
            for z in rows(1.8, 6.2, 4):
                house.panel(side, long * u - 1.4, long * u + 1.4, z, z + 3.6, GLASS, .4)
        for z in rows(1.8, 6.2, 4):
            for u in (.1, .92):
                house.panel(side, long * u - 1.3, long * u + 1.3, z, z + 3.4, GLASS, .1)
                house.sill(side, long * u - 1.6, long * u + 1.6, z, ORANGE)
    house.windows((5, 5), rows(1.8, 6.2, 4), sides=('left', 'back right'))
    house.flat_roof(PINK, h=2.4)
    middle = ((house.x0 + house.x1) / 2 + 1, (house.y0 + house.y1) / 2)
    m.tube('z', middle, up(27), up(33), 4, RUST, 12, cap=ORANGE)
    m.tube('z', middle, up(33), up(33.1), 2.8, '#282020', 12)
    return m


def glass_tower():
    """1535: a tower of glass on a white hall, with the red arched lattice up its left side."""
    m, size = Model(), FOOTPRINTS['1535'][0]
    (a0, a1), (b0, b1) = size['a'], size['b']
    hall = House(m, (a0 - .02, a1 + .02), (b0 - .02, b1 + .02), 15, WHITE, LIGHT)
    for side in ('right', 'back left', 'back right', 'left'):
        long = hall.length(side)
        for u in (.3, .75):
            hall.panel(side, long * u - 4, long * u + 4, 0, 6.5, '#484850', .1)
    hall.band(8.6, .6, .4)
    hall.band(14.2, .9, .5)
    tower = House(m, size['a'], size['b'], 67, GLASS, '#707070', 15)
    tower.piers((8, 8), 15, 82, '#74747c', .7, .4)
    for z in rows(23.4, 8.6, 7):
        tower.band(z, .9, .2, '#5c5c64')
    tower.flat_roof(GRAVEL, '#585858')
    red, dark = '#a03828', '#802818'
    long = tower.length('left')
    for u in (.2, .72):                                           # two masts, rungs and a round head
        tower.m.tube('z', (tower.x1 + 1.8, tower.y0 + long * u), 0, up(15), 2.6, '#484848', 12)
        tower.slab('left', long * u - 1.4, long * u + 1.4, 15, 58, 2.2, red)
    points = [(.2, 58), (.24, 62), (.33, 65), (.46, 66.5), (.59, 65), (.68, 62), (.72, 58)]
    for (ua, za), (ub, zb) in zip(points, points[1:]):
        ring = [(ua, za), (ub, zb), (.46 + (ub - .46) * .74, 58 + (zb - 58) * .62), (.46 + (ua - .46) * .74, 58 + (za - 58) * .62)]
        m.face([tower.at('left', long * u, z, 2.2) for u, z in ring], red, (1, 0, 0))
        m.face([tower.at('left', long * u, z, .6) for u, z in ring], dark, (-1, 0, 0))
        m.face([tower.at('left', long * ua, za, .6), tower.at('left', long * ub, zb, .6), tower.at('left', long * ub, zb, 2.2), tower.at('left', long * ua, za, 2.2)], dark, (0, ua + ub - .92, .3))
    for z in rows(24, 8.6, 4):
        tower.slab('left', long * .02, long * .9, z, z + 2, 1.8, '#b05c3c')
    return m


def red_terrace():
    """1537: a flat-roofed red block with close piers, and a slate-roofed one behind it."""
    m = Model()
    front = House(m, (0, 1), (.5, 1), 40, RED, ORANGE, clear={'back left': 36}, plinth=(8, DARK_RED))
    front.windows((4, 8), rows(9.5, 6, 5), 2.5, 3.4, split=False)
    front.piers((4, 8), 8, 40, shade(RED, 1.1), .9, .45)
    front.band(38, 1.4, .6)
    front.flat_roof(PALE)
    back = House(m, (0, 1), (0, .5), 32, RED, ORANGE, clear={'right': 99}, plinth=(8, DARK_RED))
    back.windows((4, 8), rows(9.5, 6, 4))
    back.band(31, .8)
    back.gable(14, 'x', SLATE)
    return m


def gables():
    """1539: a red house with pointed gables all round a slate roof, a rusty tall one behind."""
    m = Model()
    back = House(m, (0, .5), (0, 1), 50, RUST, ORANGE, clear={'left': 34})
    back.windows((8, [.16, .32, .68, .84]), rows(2, 6.2, 8))
    back.band(14, .8)
    back.mansard(8, SLATE, PALE, ORANGE)
    front = House(m, (.5, 1), (0, 1), 28, RED, ORANGE, clear={'back right': 99}, plinth=(8, DARK_RED))
    front.windows((9, 5), rows(9.5, 6.2, 3))
    front.band(15, .5, .25)
    front.band(27.2, .8)
    front.gable(15, 'y', SLATE)
    for u, w, h in ((.2, 9, 9), (.55, 6, 6), (.84, 8, 8)):
        front.dormer('left', u * TILE, w, h, w, SLATE)
    return m


def tan_tower():
    """1545: a tan ribbed tower whose glass middle swells out over the pavement."""
    m, size = Model(), FOOTPRINTS['1545'][0]
    house = House(m, size['a'], size['b'], 58, TAN, LIGHT)
    x0, x1, y0, y1 = house.x0, house.x1, house.y0, house.y1
    ring = lambda o, z: [(x0 - o, y0 - o, up(z)), (x1 + o, y0 - o, up(z)), (x1 + o, y1 + o, up(z)), (x0 - o, y1 + o, up(z))]
    for (oa, za), (ob, zb) in (((0, 12), (2.4, 20)), ((2.4, 20), (2.4, 44)), ((2.4, 44), (0, 51))):
        m.solid(ring(oa, za), ring(ob, zb), GLASS)
    for z in rows(24, 5.5, 4):
        m.solid(ring(2.7, z), ring(2.7, z + .8), LIGHT)
        m.face(ring(2.7, z + .8), LIGHT)
    rib, n, w = '#c0a878', 9, .45
    for side in SIDES:
        long = house.length(side)
        for i in range(n + 1):
            u = min(max(long * i / n, w), long - w)
            house.slab(side, u - w, u + w, 0, 12, .5, rib)
            house.slab(side, u - w, u + w, 51, 58, .5, rib)
            line = [(12, .5), (20, 2.9), (44, 2.9), (51, .5)]
            v = u + (u / long - .5) * 4.6                          # the ribs spread with the wall
            along = [u, v, v, u]
            for k in range(3):
                (za, oa), (zb, ob) = line[k], line[k + 1]
                look = {'left': (1, 0, 0), 'back right': (-1, 0, 0), 'right': (0, 1, 0), 'back left': (0, -1, 0)}[side]
                m.face([house.at(side, along[k] - w, za, oa), house.at(side, along[k] + w, za, oa),
                        house.at(side, along[k + 1] + w, zb, ob), house.at(side, along[k + 1] - w, zb, ob)], rib, look)
    house.flat_roof(PALE)
    return m


def white_tower():
    """1551: a white tower with red uprights, standing on a narrower foot."""
    m, size = Model(), FOOTPRINTS['1551'][0]
    (a0, a1), (b0, b1) = size['a'], size['b']
    foot = House(m, (a0 + .03, a1 - .03), (b0 + .03, b1 - .03), 20, WHITE, LIGHT, plinth=(6, CONCRETE))
    foot.windows((7, 7), [8.5, 14], 2.2, 2.8, split=False)
    foot.panel('right', 14, 21, 0, 5.5, SOOT, .1)
    tower = House(m, size['a'], size['b'], 50, WHITE, LIGHT, 20)
    tower.windows((7, 7), rows(21.4, 4.1, 12), 2.6, 2.4, split=False)
    tower.piers((7, 7), 20, 68.5, '#a04434', .9, .5)
    tower.flat_roof(GRAVEL, h=2)
    return m


MODELS = {1423: red_block, 1425: hotel, 1442: grey_tower, 1460: frame_offices, 1463: arcade, 1466: shops_and_offices,
          1469: tan_block, 1475: warehouse, 1478: white_corner, 1506: bungalow, 1523: flats, 1529: rust_flats,
          1535: glass_tower, 1537: red_terrace, 1539: gables, 1545: tan_tower, 1551: white_tower}
for _number, _how in COTTAGES.items():
    MODELS[_number] = lambda n=_number, how=_how: cottage(n, *how)
