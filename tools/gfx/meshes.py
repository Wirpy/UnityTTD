#!/usr/bin/env python3
"""Turn the house shapes, vehicles and trees into the meshes the game draws.

Writes to Assets/Resources/OpenGFX:
  models.bytes  every mesh (read by Assets/UnityTTD/Game/Models.cs)
  houses.png    the house sprites, with their see-through surroundings filled in
  palette.png   the vehicle colours, in three strengths for top, sides and ends

models.bytes, little endian: "UTM1", int32 count, then per model int32 sprite number,
byte texture (0, 1 = atlas, 2 = houses, 3 = palette), byte corners per face (3 or 4),
int32 corner count, and per corner int16 x, y, z (1/1024 tile) and uint16 u, v
(1/65535, v from the bottom). x is east, y up, z north, seen from the model's middle.
"""
import json, math, os, struct
from PIL import Image
import vehicles

OUT = vehicles.OUT
TILE = 32 * math.sqrt(2)                         # sprite pixels along one side of a tile
HIGH = TILE * math.cos(math.radians(30))         # sprite pixels in one tile of height
SIZE = 2048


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


def house_models(by_id, pages):
    shapes = json.load(open(os.path.join(OUT, 'houses.json')))
    sheet, x, y, row = Image.new('RGBA', (1024, 1024)), 2, 2, 0
    for key, blocks in shapes.items():
        s = by_id[int(key)]
        rx, ry, w, h = s['rect']
        if x + w + 2 > 1024:
            x, y, row = 2, y + row + 2, 0
        sheet.paste(filled(pages[s['atlas']].crop((rx, ry, rx + w, ry + h))), (x, y))
        ox, oy = s['offset']

        def project(a, b, z, x=x, y=y, w=w, h=h, ox=ox, oy=oy):
            # where OpenTTD's view puts a point, kept inside this sprite
            px = min(w - 0.05, max(0.05, (b - a) * 32 - ox))
            py = min(h - 0.05, max(0.05, (a + b) * 16 - z - oy))
            return (x + px) / 1024, 1 - (y + py) / 1024

        yield int(key), 2, 3, [c for block in blocks for c in triangles(block, project)]
        x, row = x + w + 2, max(row, h)
    sheet.save(os.path.join(OUT, 'houses.png'))


def vehicle_models(data, by_id, pages):
    palette, cars = {}, []
    for vehicle in data['vehicles']:
        first = vehicle['first']
        cubes = vehicles.carve(first, by_id, pages)
        if len(cubes) < 200:                     # thin parts: forgive one bad view
            cubes = vehicles.carve(first, by_id, pages, 1)
        faces = []
        for (f, r, u), colour in sorted(cubes.items()):
            index = palette.setdefault(colour, len(palette))
            for d in ((0, 0, 1), (0, 1, 0), (0, -1, 0), (1, 0, 0), (-1, 0, 0)):
                if (f + d[0], r + d[1], u + d[2]) not in cubes:
                    faces.append((f, r, u, d, index))
        cars.append((first, faces))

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
    models = [*house_models(by_id, pages), *vehicle_models(data, by_id, pages), *tree_models(data, by_id, pages)]
    with open(os.path.join(OUT, 'models.bytes'), 'wb') as f:
        f.write(b'UTM1' + struct.pack('<i', len(models)))
        for number, texture, per_face, corners in models:
            f.write(struct.pack('<iBBi', number, texture, per_face, len(corners)) + b''.join(corners))
    print(len(models), 'models,', sum(len(m[3]) for m in models), 'corners')


if __name__ == '__main__':
    main()
