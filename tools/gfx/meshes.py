#!/usr/bin/env python3
"""Turn the house shapes, vehicles and trees into the meshes the game draws.

Writes to Assets/Resources/OpenGFX:
  models.bytes  every mesh (read by Assets/UnityTTD/Game/Models.cs)
  grass.png, water.png, rough.png, rocks.png  the ground, as seen from above
  houses.png    the house and industry sprites, with their see-through surroundings filled in
  palette.png   the vehicle colours, in three strengths for top, sides and ends

models.bytes, little endian: "UTM1", int32 count, then per model int32 sprite number,
byte texture (0, 1 = atlas, 2 = houses, 3 = palette), byte corners per face (3 or 4),
int32 corner count, and per corner int16 x, y, z (1/1024 tile) and uint16 u, v
(1/65535, v from the bottom). x is east, y up, z north, seen from the model's middle.
"""
import json, math, os, struct
from PIL import Image
import cargo
import industries
import vehicles

OUT = vehicles.OUT
TILE = 32 * math.sqrt(2)                         # sprite pixels along one side of a tile
HIGH = TILE * math.cos(math.radians(30))         # sprite pixels in one tile of height
SIZE = 2048
CROSS = 100000                                   # added to a piece's number for its ironwork
LOAD = 200000                                    # added to a vehicle's number for what it carries


def corner(x, y, z, u, v):
    clamp = lambda n: max(0, min(65535, round(n * 65535)))
    return struct.pack('<hhhHH', round(x * 1024), round(y * 1024), round(z * 1024), clamp(u), clamp(v))


def filled(image):
    """Spread a picture's edge colours into its see-through pixels, so faces have no holes."""
    w, h = image.size
    pixels = dict(((x, y), image.getpixel((x, y))) for y in range(h) for x in range(w))
    empty = [p for p, c in pixels.items() if not c[3]]
    while empty:
        grown = {}
        for x, y in empty:
            for near in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                if near in pixels and pixels[near][3]:
                    grown[x, y] = pixels[near]
                    break
        if not grown:
            break
        pixels.update(grown)
        empty = [p for p in empty if p not in grown]
    out = Image.new('RGBA', image.size)
    for p, c in pixels.items():
        out.putpixel(p, c)
    return out


def triangles(block, project):
    """The faces of one house block. `project(a, b, z)` gives texture coordinates."""
    (a0, a1), (b0, b1), z0 = block['a'], block['b'], block['z']
    z1 = z0 + block['h']
    zr = z1 + block['rh']
    am, bm, roof = (a0 + a1) / 2, (b0 + b1) / 2, block['roof']
    out = []

    def face(points, mirror=None):
        for i in range(1, len(points) - 1):
            for a, b, z in (points[0], points[i], points[i + 1]):
                # hidden sides borrow the picture of the side opposite
                u, v = project(a0 + a1 - a if mirror == 'a' else a, b0 + b1 - b if mirror == 'b' else b, z)
                out.append(corner(b - 0.5, z / HIGH, 0.5 - a, u, v))

    face([(a1, b0, z0), (a1, b1, z0), (a1, b1, z1), (a1, b0, z1)])
    face([(a0, b1, z0), (a1, b1, z0), (a1, b1, z1), (a0, b1, z1)])
    face([(a0, b0, z0), (a0, b1, z0), (a0, b1, z1), (a0, b0, z1)], 'a')
    face([(a0, b0, z0), (a1, b0, z0), (a1, b0, z1), (a0, b0, z1)], 'b')
    if roof == 'flat':
        face([(a0, b0, z1), (a1, b0, z1), (a1, b1, z1), (a0, b1, z1)])
    elif roof == 'gableB':
        face([(a1, b0, z1), (a1, b1, z1), (am, b1, zr), (am, b0, zr)])
        face([(a0, b0, z1), (a0, b1, z1), (am, b1, zr), (am, b0, zr)], 'a')
        face([(a0, b1, z1), (a1, b1, z1), (am, b1, zr)])
        face([(a0, b0, z1), (a1, b0, z1), (am, b0, zr)], 'b')
    elif roof == 'gableA':
        face([(a0, b1, z1), (a1, b1, z1), (a1, bm, zr), (a0, bm, zr)])
        face([(a0, b0, z1), (a1, b0, z1), (a1, bm, zr), (a0, bm, zr)], 'b')
        face([(a1, b0, z1), (a1, b1, z1), (a1, bm, zr)])
        face([(a0, b0, z1), (a0, b1, z1), (a0, bm, zr)], 'a')
    else:                                        # mansard or hip
        k = 0.5 if roof == 'hip' else 0.18
        p, q = (a1 - a0) * k, (b1 - b0) * k
        top = [(a0 + p, b0 + q, zr), (a1 - p, b0 + q, zr), (a1 - p, b1 - q, zr), (a0 + p, b1 - q, zr)]
        face([(a1, b0, z1), (a1, b1, z1), top[2], top[1]])
        face([(a0, b1, z1), (a1, b1, z1), top[2], top[3]])
        face([(a0, b0, z1), (a0, b1, z1), top[3], top[0]], 'a')
        face([(a0, b0, z1), (a1, b0, z1), top[1], top[0]], 'b')
        face(top)
    return out


class Sheet:
    """The picture that house and industry faces are cut from."""

    def __init__(self, by_id, pages):
        self.by_id, self.pages, self.placed = by_id, pages, {}
        self.image, self.x, self.y, self.row = Image.new('RGBA', (1024, 1024)), 2, 2, 0

    def add(self, number):
        """Copies a sprite in, once. Returns how to turn its pixels into texture coordinates."""
        if number not in self.placed:
            s = self.by_id[number]
            rx, ry, w, h = s['rect']
            if self.x + w + 2 > 1024:
                self.x, self.y, self.row = 2, self.y + self.row + 2, 0
            assert self.y + h <= 1024, 'the house sheet is full'
            self.image.paste(filled(self.pages[s['atlas']].crop((rx, ry, rx + w, ry + h))), (self.x, self.y))
            self.placed[number] = self.x, self.y, w, h
            self.x, self.row = self.x + w + 2, max(self.row, h)
        x, y, w, h = self.placed[number]

        def pixel(px, py):                       # kept inside this sprite
            px, py = min(w - 0.05, max(0.05, px)), min(h - 0.05, max(0.05, py))
            return (x + px) / 1024, 1 - (y + py) / 1024

        return pixel

    def projected(self, number):
        """Where OpenTTD's view puts a point of the tile on this sprite."""
        pixel, (ox, oy) = self.add(number), self.by_id[number]['offset']
        return lambda a, b, z: pixel((b - a) * 32 - ox, (a + b) * 16 - z - oy)


def house_models(sheet):
    shapes = json.load(open(os.path.join(OUT, 'houses.json')))
    for key, blocks in shapes.items():
        project = sheet.projected(int(key))
        yield int(key), 2, 3, [c for block in blocks for c in triangles(block, project)]


def around(piece, sheet, by_id, pages):
    """A round tower or chimney, the picture of its near half repeated on the far half."""
    s = by_id[piece['sprite']]
    x, y, w, h = s['rect']
    picture = pages[s['atlas']].crop((x, y, x + w, y + h))
    pixel = sheet.add(piece['sprite'])
    cx, base, height = piece['x'], piece['base'], piece['height']
    ox, oy = s['offset']
    # the middle of the foot, in tile coordinates
    am = bm = (base + oy) / 32

    def radius(z):
        if piece['radius']:
            return piece['radius']
        line = picture.crop((0, max(0, round(base - z)), w, max(0, round(base - z)) + 1)).getbbox()
        return (line[2] - line[0]) / 2

    steps, sides, out = 8, 16, []

    def point(z, r, turn):
        # sideways and towards the viewer, in sprite pixels
        side, near = r * math.sin(turn), r * math.cos(turn)
        u, v = pixel(cx + side, base + abs(near) / 2 - z)
        a = am + (near - side) / TILE
        b = bm + (near + side) / TILE
        return corner(b - 0.5, z / HIGH, 0.5 - a, u, v)

    levels = [(height * i / steps, radius(height * i / steps)) for i in range(steps + 1)]
    for i in range(sides):
        one, two = (2 * math.pi * n / sides for n in (i, i + 1))
        for (z0, r0), (z1, r1) in zip(levels, levels[1:]):
            quad = [point(z0, r0, one), point(z0, r0, two), point(z1, r1, two), point(z1, r1, one)]
            out += quad[:3] + [quad[0], quad[2], quad[3]]
        # the mouth, seen from above
        top, r = levels[-1]
        for turn, far in ((None, 0), (one, r), (two, r)):
            side, near = far * math.sin(turn or 0), far * math.cos(turn or 0)
            u, v = pixel(cx + side, base + near / 2 - top)
            out.append(corner(bm + (near + side) / TILE - 0.5, top / HIGH, 0.5 - am - (near - side) / TILE, u, v))
    return out


def industry_models(sheet, by_id, pages):
    """Pieces drawn from the house sheet, and their open ironwork straight from the atlases."""
    for number, piece in industries.PIECES.items():
        corners = []
        if 'ground' in piece:
            project = sheet.projected(piece['ground'])
            flat = [(0, 0), (0, 1), (1, 1), (0, 0), (1, 1), (1, 0)]
            # a little off the grass, so the two do not flicker
            corners += [corner(b - 0.5, 0.008, 0.5 - a, *project(a, b, 0)) for a, b in flat]
        for sprite, block in piece.get('blocks', []):
            corners += triangles(block, sheet.projected(sprite))
        for part in piece.get('rounds', []):
            corners += around(part, sheet, by_id, pages)
        yield number, 2, 3, corners


def cross_models(by_id):
    """Open ironwork on top of a piece, numbered CROSS above the piece it belongs to."""
    for number, piece in industries.PIECES.items():
        for part in piece.get('crosses', []):
            s = by_id[part['sprite']]
            x, y, w, h = s['rect']
            top, bottom = part['rows']
            middle = -s['offset'][0]
            corners = []
            for turn in (0, 90):
                cos, sin = math.cos(math.radians(turn - 45)), math.sin(math.radians(turn - 45))
                for px, py in ((0, bottom), (0, top), (w, top), (w, bottom)):
                    along = (px - middle) / TILE
                    corners.append(corner(along * cos, (part['z'] + bottom - py) / HIGH, along * sin,
                                          (x + px) / SIZE, 1 - (y + py) / SIZE))
            yield CROSS + number, s['atlas'], 4, corners


def ground_textures(by_id, pages):
    """Grass and water as square tiles seen from straight above."""
    # The four fields are OpenGFX's farmland when ripe, ploughed, green and greening.
    for name, number in (('grass', 3981), ('water', 4061), ('rough', 4000), ('rocks', 4023),
                         ('field1', 4240), ('field2', 4126), ('field3', 4183), ('field4', 4202)):
        s = by_id[number]
        x, y, w, h = s['rect']
        picture = filled(pages[s['atlas']].crop((x, y, x + w, y + h)))
        ox, oy = s['offset']
        square = Image.new('RGBA', (32, 32))
        for col in range(32):
            for line in range(32):
                a, b = (line + 0.5) / 32, (col + 0.5) / 32
                if name.startswith('field'):                          # clear of the tile's dark outline
                    a, b = 0.06 + 0.88 * a, 0.06 + 0.88 * b
                px = min(w - 1, max(0, int((b - a) * 32 - ox)))
                py = min(h - 1, max(0, int((a + b) * 16 - oy)))
                square.putpixel((col, line), picture.getpixel((px, py)))
        if name == 'rough':
            # Seen from straight above and tiled in 3D, the full sprite reads as dark smudges, so
            # it is mixed half and half with the grass beside it.
            square = Image.blend(Image.open(os.path.join(OUT, 'grass.png')).convert('RGBA'), square, 0.5)
        if name.startswith('field'):
            # The furrows fade when seen from straight above, so every fourth column is shaded,
            # and the whole is a little lighter to stand apart from the grass.
            for col in range(32):
                for line in range(32):
                    light = 1.22 * (0.72 if col % 4 == 0 else 1)
                    r, g, b, alpha = square.getpixel((col, line))
                    square.putpixel((col, line), (min(255, round(r * light)), min(255, round(g * light)), min(255, round(b * light)), alpha))
        square.save(os.path.join(OUT, name + '.png'))


def surface(cubes, palette):
    """The faces of a solid of cubes that can be seen, each with its colour in the palette."""
    faces = []
    for (f, r, u), colour in sorted(cubes.items()):
        index = palette.setdefault(colour, len(palette))
        for d in ((0, 0, 1), (0, 1, 0), (0, -1, 0), (1, 0, 0), (-1, 0, 0)):
            if (f + d[0], r + d[1], u + d[2]) not in cubes:
                faces.append((f, r, u, d, index))
    return faces


def vehicle_models(data, by_id, pages):
    palette, cars = {}, []
    for vehicle in data['vehicles']:
        first, views = vehicle['first'], vehicle.get('views', 8)
        cubes = vehicles.carve(first, by_id, pages, views=views)
        if len(cubes) < 200:                     # thin parts: forgive one bad view
            cubes = vehicles.carve(first, by_id, pages, 1, views)
        solids = [(first, cubes)]
        if first in cargo.BEDS:
            solids = [(first, cargo.vehicle(first, cubes)), (LOAD + first, cargo.load(first))]
        for number, cubes in solids:
            faces = surface(cubes, palette)
            cars.append((number, faces))

    height = 64
    rows = (len(palette) + 255) // 256
    assert rows * 3 <= height, 'too many colours for the palette'
    sheet = Image.new('RGBA', (256, height))
    for colour, i in palette.items():
        for shade, strength in enumerate((1.0, 0.84, 0.68)):
            sheet.putpixel((i % 256, shade * rows + i // 256), tuple(round(c * strength) for c in colour) + (255,))
    sheet.save(os.path.join(OUT, 'palette.png'))

    for first, faces in cars:
        corners = []
        for f, r, u, (df, dr, du), index in faces:
            shade = 0 if du else 1 if dr else 2
            tu = (index % 256 + 0.5) / 256
            tv = 1 - (shade * rows + index // 256 + 0.5) / height
            centre = (r, u + 0.5, f)
            normal = (dr, du, df)
            axis = next(i for i in range(3) if normal[i])
            one, two = [i for i in range(3) if i != axis]
            for a, b in ((-1, -1), (-1, 1), (1, 1), (1, -1)):
                p = list(centre)
                p[axis] += normal[axis] / 2
                p[one] += a / 2
                p[two] += b / 2
                corners.append(corner(p[0] / TILE, p[1] / HIGH, p[2] / TILE, tu, tv))
        yield first, 3, 4, corners


def tree_models(data, by_id, pages):
    trees = [s for s in data['sprites'] if s['group'] == 'trees']
    for s in trees[3::7]:                        # seven stages of growth each; take the grown one
        x, y, w, h = s['rect']
        picture = pages[s['atlas']].crop((x, y, x + w, y + h))
        base = picture.getbbox()[3]              # the foot of the trunk
        middle = -s['offset'][0]
        corners = []
        for turn in (0, 60, 120):                # three flat cut-outs crossed
            cos, sin = math.cos(math.radians(turn)), math.sin(math.radians(turn))
            for px, py in ((0, base), (0, 0), (w, 0), (w, base)):
                along = (px - middle) / TILE
                corners.append(corner(along * cos, (base - py) / HIGH, along * sin,
                                      (x + px) / SIZE, 1 - (y + py) / SIZE))
        yield s['id'], s['atlas'], 4, corners


def main():
    data, by_id, pages = vehicles.load()
    sheet = Sheet(by_id, pages)
    models = [*house_models(sheet), *industry_models(sheet, by_id, pages), *cross_models(by_id),
              *vehicle_models(data, by_id, pages), *tree_models(data, by_id, pages)]
    sheet.image.save(os.path.join(OUT, 'houses.png'))
    ground_textures(by_id, pages)
    with open(os.path.join(OUT, 'models.bytes'), 'wb') as f:
        f.write(b'UTM1' + struct.pack('<i', len(models)))
        for number, texture, per_face, corners in models:
            f.write(struct.pack('<iBBi', number, texture, per_face, len(corners)) + b''.join(corners))
    print(len(models), 'models,', sum(len(m[3]) for m in models), 'corners')


if __name__ == '__main__':
    main()
