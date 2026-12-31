"""Building blocks for the game's 3D models. Plain Python, no Blender needed.

A model is a list of flat faces. Lengths are OpenGFX sprite pixels: a tile is TILE long, and
something drawn z pixels tall on a sprite is up(z) tall here. x runs towards the lower left of
OpenTTD's screen and y towards the lower right, z is up. Vehicles drive towards +x with their
middle at the origin, trees stand on it, and buildings use tile corners 0..TILE.

Every face has a paint: '#rrggbb' for plain paintwork, or paint(pattern, colours...) for one of
the textures in textures.py. Corners go anticlockwise seen from outside.
"""
import math

TILE = 32 * math.sqrt(2)


def up(pixels):
    return pixels / math.cos(math.radians(30))


def rgb(colour):
    return tuple(int(colour[i:i + 2], 16) for i in (1, 3, 5))


def paint(pattern, *colours):
    return (pattern, colours)


def shade(what, k):
    if isinstance(what, tuple):
        return (what[0], tuple(shade(c, k) for c in what[1]))
    return '#%02x%02x%02x' % tuple(max(0, min(255, round(c * k))) for c in rgb(what))


def cross(p, q):
    return (p[1] * q[2] - p[2] * q[1], p[2] * q[0] - p[0] * q[2], p[0] * q[1] - p[1] * q[0])


def normal(points):
    """Newell's method, so three corners in a line do no harm."""
    n = [0, 0, 0]
    for a, b in zip(points, points[1:] + points[:1]):
        c = cross(a, b)
        n = [n[i] + c[i] for i in range(3)]
    size = math.sqrt(sum(v * v for v in n)) or 1
    return tuple(v / size for v in n)


class Model:
    def __init__(self):
        self.wheels = []                  # (x, y of the outer face, radius) of each road or rail wheel
        self.faces = []                      # (points, paint)

    def face(self, points, colour, out=None):
        """`out`: a direction the face looks, to turn it the right way round."""
        points = [tuple(p) for p in points]
        if out and sum(a * b for a, b in zip(normal(points), out)) < 0:
            points.reverse()
        self.faces.append((points, colour))

    def triangles(self):
        return sum(len(points) - 2 for points, _ in self.faces)

    def solid(self, bottom, top, side, cap=None, base=None):
        """Walls between two rings of points (anticlockwise from above), with a lid."""
        n = len(bottom)
        for i in range(n):
            j = (i + 1) % n
            self.face([bottom[i], bottom[j], top[j], top[i]], side[i % len(side)] if isinstance(side, list) else side)
        if cap:
            self.face(top, cap)
        if base:
            self.face(bottom[::-1], base)

    def box(self, x0, x1, y0, y1, z0, z1, colour, top=None, base=None, skip=''):
        """`skip` leaves out hidden sides: any of 'x', 'X', 'y', 'Y' (capitals are the far ends)."""
        x0, x1 = sorted((x0, x1))
        y0, y1 = sorted((y0, y1))
        ring = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
        for i, name in enumerate('yXYx'):
            if name not in skip:
                (a, b), (c, d) = ring[i], ring[(i + 1) % 4]
                self.face([(a, b, z0), (c, d, z0), (c, d, z1), (a, b, z1)], colour)
        self.face([(x, y, z1) for x, y in ring], top or colour)
        if base:
            self.face([(x, y, z0) for x, y in ring[::-1]], base)

    def tube(self, axis, middle, start, end, r, colour, sides=10, r1=None, cap=None, base=None):
        """A cylinder or cone along 'x', 'y' or 'z'; middle is its place on the other two axes."""
        r1 = r if r1 is None else r1
        ring = [(math.cos(t), math.sin(t)) for t in (2 * math.pi * (i + 0.5) / sides for i in range(sides))]

        def place(along, radius):
            p, q = middle
            return [{'x': (along, p + radius * c, q + radius * s), 'y': (p + radius * s, along, q + radius * c),
                     'z': (p + radius * c, q + radius * s, along)}[axis] for c, s in ring]
        self.solid(place(start, r), place(end, r1), colour, cap or colour, None if axis == 'z' and not base else base or cap or colour)

    def side(self, s, y, x0, x1, z0, z1, colour):
        """A flat panel on a vehicle's side: s is 1 or -1, y how far out it lies."""
        self.face([(x0, s * y, z0), (x1, s * y, z0), (x1, s * y, z1), (x0, s * y, z1)], colour, (0, s, 0))

    def end(self, s, x, y0, y1, z0, z1, colour):
        """A flat panel on a vehicle's front (s = 1) or back (s = -1)."""
        self.face([(x, y0, z0), (x, y1, z0), (x, y1, z1), (x, y0, z1)], colour, (s, 0, 0))

    def loft(self, sections, colours, front=None, back=None):
        """A skin through cross-sections, back to front: (x, [(y, z), ...]) with the points going
        from the right foot over the top to the left foot. colours: one for each strip."""
        for (xa, a), (xb, b) in zip(sections, sections[1:]):
            for i in range(len(a) - 1):
                quad = [(xa, *a[i]), (xb, *b[i]), (xb, *b[i + 1]), (xa, *a[i + 1])]
                self.face(quad, colours[i])
        if front:
            self.face([(sections[-1][0], *p) for p in sections[-1][1]], front, (1, 0, 0))
        if back:
            self.face([(sections[0][0], *p) for p in sections[0][1]], back, (-1, 0, 0))

    def lump(self, x, y, z, r, colour, rnd, squash=0.8, under=0.72):
        """A ragged ball of twenty faces, darker underneath."""
        g = (1 + math.sqrt(5)) / 2
        v = [(-1, g, 0), (1, g, 0), (-1, -g, 0), (1, -g, 0), (0, -1, g), (0, 1, g), (0, -1, -g), (0, 1, -g),
             (g, 0, -1), (g, 0, 1), (-g, 0, -1), (-g, 0, 1)]
        turn = rnd.uniform(0, math.pi)
        c, s, k = math.cos(turn), math.sin(turn), r / math.hypot(1, g)
        points = []
        for a, b, d in v:
            m = k * rnd.uniform(0.78, 1.2)
            points.append((x + (a * c - b * s) * m, y + (a * s + b * c) * m, z + d * m * squash))
        for i, j, l in ((0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2),
                        (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5),
                        (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)):
            tri = [points[i], points[j], points[l]]
            middle = [sum(p[n] for p in tri) / 3 - (x, y, z)[n] for n in range(3)]
            self.face(tri, shade(colour, under) if middle[2] < -r * 0.25 else colour, middle)
