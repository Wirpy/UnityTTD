#!/usr/bin/env python3
"""Writes every model and its textures to Assets/Resources/Models, where the game reads them.
Needs: pip install pillow

models.bytes, little-endian: 'UTM2', the number of models, then for each model its OpenTTD sprite
number and number of faces (int32 each), then for each face its number of corners (byte), its
texture's cell (uint16) and its corners: x, y, z in 1/4096 tile and u, v in 1/1024 repeat (int16).
Corners go clockwise, as Unity wants. textures.png holds CELLS x CELLS textures, the first one at
the lower left; averages.png has one pixel for each, its average colour, for use far away. Alpha 192 marks
company colour in both, 0 is see-through and everything else is 255.
"""
import math, os, struct
from PIL import Image
import bridges, buildings, craft, engines, headquarters, industries, landmarks, piles, scenery, textures, transport, trees, vehicles
from kit import TILE

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/Models')
CELLS = 32
# Added to a vehicle's number, once for its first axle, twice for its second and so on.
SPOKES = 1000000
MODELS = {**buildings.MODELS, **industries.MODELS, **vehicles.MODELS, **transport.MODELS, **bridges.MODELS,
          **headquarters.MODELS, **landmarks.MODELS, **trees.MODELS, **craft.VEHICLES, **craft.THINGS, **engines.MODELS, **scenery.MODELS, **piles.MODELS}


def place(number, point):
    """From the kit's axes to a model's place in Unity, where vehicles, roads and track run along z."""
    x, y, z = (v / TILE for v in point)
    if number in vehicles.MODELS or number in engines.MODELS or number in craft.VEHICLES or number in transport.MODELS or number in scenery.MODELS or number in bridges.MODELS or number in piles.MODELS:
        return -y, z, x
    if number in headquarters.MODELS:                             # two tiles by two, round their shared corner
        return y - 1, z, 1 - x
    if number in trees.MODELS:
        return y, z, -x
    return y - .5, z, .5 - x


def with_wheels():
    """Every model, followed for a road vehicle or engine by the spokes of each of its axles."""
    for number, build in MODELS.items():
        model = build()
        yield number, model.faces
        if number not in vehicles.MODELS and number not in engines.MODELS:
            continue
        for i, x in enumerate(sorted({wheel[0] for wheel in model.wheels})):
            yield SPOKES * (i + 1) + number, vehicles.spokes([wheel for wheel in model.wheels if wheel[0] == x]).faces


def main():
    models = list(with_wheels())
    paints, out = {}, [struct.pack('<4si', b'UTM2', len(models))]
    for number, faces in models:
        out.append(struct.pack('<ii', number, len(faces)))
        for points, paint in faces:
            cell = paints.setdefault(paint, len(paints))
            uvs = textures.place(points, paint)
            u0, v0 = (math.floor(min(uv[i] for uv in uvs)) for i in (0, 1))
            out.append(struct.pack('<BH', len(points), cell))
            for point, (u, v) in reversed(list(zip(points, uvs))):
                out.append(struct.pack('<5h', *(round(p * 4096) for p in place(number % SPOKES, point)),
                                       round((u - u0) * 1024), round((v - v0) * 1024)))
    if len(paints) > CELLS * CELLS:
        raise SystemExit(f'{len(paints)} textures do not fit in {CELLS} x {CELLS}')

    size = textures.SIZE
    sheet, averages = Image.new('RGBA', (CELLS * size,) * 2), Image.new('RGBA', (CELLS,) * 2)
    for paint, cell in paints.items():
        rows = textures.draw(paint)
        column, row = cell % CELLS, CELLS - 1 - cell // CELLS
        image = Image.new('RGBA', (size, size))
        image.putdata([pixel for line in reversed(rows) for pixel in line])
        sheet.paste(image, (column * size, row * size))
        seen = [pixel for line in rows for pixel in line if pixel[3]]
        averages.putpixel((column, row), tuple(round(sum(p[i] for p in seen) / len(seen)) for i in range(3)) + (next((mark for mark in (textures.MARK, textures.GLOW) if sum(p[3] == mark for p in seen) * 2 > len(seen)), 255),))
    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, 'models.bytes'), 'wb') as f:
        f.write(b''.join(out))
    sheet.save(os.path.join(OUT, 'textures.png'))
    averages.save(os.path.join(OUT, 'averages.png'))
    print(len(models), 'models,', len(paints), 'textures,', sum(map(len, out)), 'bytes')


if __name__ == '__main__':
    main()
