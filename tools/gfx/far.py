#!/usr/bin/env python3
"""Makes what the game shows of a large map from far off, out of the models and ground pictures:
Assets/Resources/Far/trees.bytes (a PNG), a picture of each kind of tree, and far.txt, the size and colours
of each house and industry piece and the average colour of each ground picture.
Run it again after tools/models/build.py. Needs: pip install pillow numpy
"""
import os, struct
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
RESOURCES = os.path.join(HERE, '../../Assets/Resources')
OUT = os.path.join(RESOURCES, 'Far')
TREES = [1579, 1586, 1593, 1600, 1607, 1614, 1621, 1628, 1635, 1642, 1649, 1656, 1663, 1670, 1677, 1684, 1691, 1698, 1705]
SHEET_CELLS, TEXTURE = 32, 32
# The pictures are seen from this far above level, and drawn this many times larger than kept.
PITCH = np.radians(45)
CELL_W, CELL_H, ACROSS, FINER = 64, 96, 5, 3
SUN = np.array([.32, .766, -.557])
# The share of a tree's picture left under its foot, for the front of its crown.
BELOW = .2


def load():
    data = open(os.path.join(RESOURCES, 'Models/models.bytes'), 'rb').read()
    count, at, models = struct.unpack_from('<i', data, 4)[0], 8, {}
    for _ in range(count):
        number, faces = struct.unpack_from('<ii', data, at)
        at += 8
        model = []
        for _ in range(faces):
            corners, cell = struct.unpack_from('<BH', data, at)
            at += 3
            values = np.array(struct.unpack_from('<%dh' % (5 * corners), data, at), float).reshape(corners, 5)
            at += 10 * corners
            model.append((values[:, :3] / 4096, values[:, 3:] / 1024, cell))
        models[number] = model
    return models


def normal(points):
    # Corners go clockwise seen from outside, in Unity's left-handed axes.
    n = np.cross(points[1] - points[0], points[2] - points[0])
    length = np.linalg.norm(n)
    return n / length if length else n


def picture(faces, sheet, width, height):
    """The model from the south, looking down. The foot of the tree is the middle of the bottom
    row but for the room below it."""
    w, h = CELL_W * FINER, CELL_H * FINER
    colour, depth = np.zeros((h, w, 4)), np.full((h, w), np.inf)
    up = np.array([0, np.cos(PITCH), np.sin(PITCH)])
    ahead = np.array([0, -np.sin(PITCH), np.cos(PITCH)])
    for points, uvs, cell in faces:
        n = normal(points)
        if n @ ahead > 0:
            n = -n
        shade = (max(0, n @ SUN) + .4 + .12) / (SUN[1] + .4 + .12)
        column, row = cell % SHEET_CELLS, cell // SHEET_CELLS  # rows counted from the bottom
        x = (points[:, 0] / width + .5) * w
        y = h - ((points @ up) / height + BELOW) * h
        z = points @ ahead
        for c in range(1, len(points) - 1):
            i = [0, c, c + 1]
            tx, ty = x[i], y[i]
            area = (tx[1] - tx[0]) * (ty[2] - ty[0]) - (tx[2] - tx[0]) * (ty[1] - ty[0])
            if abs(area) < 1e-6:
                continue
            x0, x1 = max(0, int(tx.min())), min(w - 1, int(np.ceil(tx.max())))
            y0, y1 = max(0, int(ty.min())), min(h - 1, int(np.ceil(ty.max())))
            if x0 > x1 or y0 > y1:
                continue
            px, py = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
            b1 = ((px - tx[0]) * (ty[2] - ty[0]) - (tx[2] - tx[0]) * (py - ty[0])) / area
            b2 = ((tx[1] - tx[0]) * (py - ty[0]) - (px - tx[0]) * (ty[1] - ty[0])) / area
            b0 = 1 - b1 - b2
            inside = (b0 >= -1e-6) & (b1 >= -1e-6) & (b2 >= -1e-6)
            zs = b0 * z[0] + b1 * z[c] + b2 * z[c + 1]
            u = b0[..., None] * uvs[0] + b1[..., None] * uvs[c] + b2[..., None] * uvs[c + 1]
            pixel = (np.floor((u % 1) * TEXTURE)).astype(int).clip(0, TEXTURE - 1)
            sx = column * TEXTURE + pixel[..., 0]
            sy = sheet.shape[0] - 1 - (row * TEXTURE + pixel[..., 1])
            texel = sheet[sy, sx]
            box = (slice(y0, y1 + 1), slice(x0, x1 + 1))
            shown = inside & (zs < depth[box]) & (texel[..., 3] > 127)
            depth[box][shown] = zs[shown]
            colour[box][shown] = np.concatenate([np.minimum(255, texel[..., :3][shown] * shade),
                                                 np.full((shown.sum(), 1), 255.)], axis=1)
    return colour


def main():
    models = load()
    sheet = np.array(Image.open(os.path.join(RESOURCES, 'Models/textures.png')).convert('RGBA'), float)
    averages = np.array(Image.open(os.path.join(RESOURCES, 'Models/averages.png')).convert('RGBA'), float)
    os.makedirs(OUT, exist_ok=True)
    lines = []

    atlas = Image.new('RGBA', (ACROSS * CELL_W, (len(TREES) + ACROSS - 1) // ACROSS * CELL_H))
    canopy = []
    for i, number in enumerate(TREES):
        points = np.concatenate([p for p, _, _ in models[number]])
        seen = points @ np.array([0, np.cos(PITCH), np.sin(PITCH)])
        width = 2.1 * np.abs(points[:, 0]).max()
        height = seen.max() * 1.03 / (1 - BELOW)
        big = picture(models[number], sheet, width, height)
        # Made smaller, counting only what is there, so that edges do not darken.
        blocks = big.reshape(CELL_H, FINER, CELL_W, FINER, 4)
        cover = (blocks[..., 3] > 0).sum((1, 3))
        mean = (blocks[..., :3] * (blocks[..., 3:] > 0)).sum((1, 3)) / np.maximum(cover, 1)[..., None]
        canopy.append(mean[cover > 0].mean(0))
        # The colour under see-through pixels is the tree's own, for the smaller pictures made of it.
        mean[cover == 0] = canopy[-1]
        alpha = np.where(cover * 5 >= 2 * FINER * FINER, 255, 0)
        cell = Image.fromarray(np.dstack([mean, alpha]).round().astype(np.uint8), 'RGBA')
        column, row = i % ACROSS, i // ACROSS
        atlas.paste(cell, (column * CELL_W, row * CELL_H))
        lines.append('tree %d %d %d %.3f %.3f %.3f' % (number, column, row, width, height, BELOW))
    # Kept as plain bytes, so that Unity's import settings for pictures do not resize or compress it.
    atlas.save(os.path.join(OUT, 'trees.bytes'), format='PNG')
    lines.append('atlas %d %d' % (ACROSS, atlas.height // CELL_H))
    lines.append('canopy %d %d %d' % tuple(np.mean(canopy, 0).round()))

    # Houses and industry pieces: a box for the walls and a roof on it.
    for number in sorted(models):
        if not (1421 <= number < 2400 or 4404 <= number < 4800):
            continue
        walls, roof, sloped, level, points = [], [], 0., 0., []
        for corners, _, cell in models[number]:
            if corners[:, 1].max() < .04:
                continue  # the ground it stands on
            points.append(corners)
            n = normal(corners)
            area = sum(np.linalg.norm(np.cross(corners[c] - corners[0], corners[c + 1] - corners[0]))
                       for c in range(1, len(corners) - 1)) / 2
            colour = averages[averages.shape[0] - 1 - cell // SHEET_CELLS, cell % SHEET_CELLS][:3]
            if abs(n[1]) > .35:
                roof.append((colour, area))
                if abs(n[1]) < .95:
                    sloped += area
                else:
                    level += area
            else:
                walls.append((colour, area))
        if not points or not walls:
            continue
        points = np.concatenate(points)
        # Thin things such as masts and fences do not widen the box much.
        low = np.percentile(points, 4, axis=0)
        high = np.percentile(points, 96, axis=0)
        top = np.percentile(points[:, 1], 92)
        if top < .08:
            continue

        def mean(found):
            return sum(c * a for c, a in found) / sum(a for _, a in found)
        wall = mean(walls)
        lines.append('box %d %.3f %.3f %.3f %.3f %.3f %d %d %d %d %d %d %d' % (
            (number, low[0], low[2], high[0], high[2], top) + tuple(wall.round()) +
            tuple((mean(roof) if roof else wall).round()) + (int(sloped > level),)))

    for name in ['grass', 'water', 'rough', 'rocks', 'field1', 'field2', 'field3', 'field4']:
        ground = np.array(Image.open(os.path.join(RESOURCES, 'OpenGFX/%s.png' % name)).convert('RGB'), float)
        lines.append('ground %s %d %d %d' % ((name,) + tuple(ground.reshape(-1, 3).mean(0).round())))
    # Wild ground comes in sheets of outlines; the last sixteen tiles are the whole pattern, with no grass.
    for name in ['crag', 'bog', 'heath']:
        sheet_ = np.array(Image.open(os.path.join(RESOURCES, 'OpenGFX/%s.png' % name)).convert('RGB'), float)
        row = sheet_.shape[0] - 24 * 32  # tiles 736 to 751, rows counted from the bottom
        lines.append('ground %s %d %d %d' % ((name,) + tuple(sheet_[row:row + 32, :16 * 32].reshape(-1, 3).mean(0).round())))
    with open(os.path.join(OUT, 'far.txt'), 'w', newline='\n') as f:
        f.write('\n'.join(lines) + '\n')
    print(len(lines), 'lines')


if __name__ == '__main__':
    main()
