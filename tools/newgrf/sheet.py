"""A picture to check the models by: each sprite beside its model from the same side, then the model
from two sides the file never drew."""
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from carve import NORMALS, ELEVATION, TILE
from glb import quads

GRASS = (120, 156, 92)
SCALE = 8                                           # sheet pixels per normal-zoom pixel
BOX = 44, 34                                        # a cell, in normal-zoom pixels


def render(model, angle, longer=1.0):
    """The model heading `angle` degrees from "away", drawn as the game's camera would see it."""
    a = math.radians(angle)
    sin, cos = math.sin(a), math.cos(a)
    w, h = BOX[0] * SCALE, BOX[1] * SCALE
    image = Image.new('RGB', (w, h), GRASS)
    draw = ImageDraw.Draw(image)
    toward = np.array((-cos * math.cos(ELEVATION), sin * math.cos(ELEVATION), math.sin(ELEVATION)))
    faces = []
    parts = model.get('parts', [model])
    ends = [e for p in parts for e in (p['origin'][0], p['origin'][0] + p['solid'].shape[0] * p['step'])]
    middle = np.array(((min(ends) + max(ends)) / 2, 0, 0))          # trailers included
    for part, (d, colour, corners) in ((m, q) for m in parts for q in quads(m)):
        n = np.array(NORMALS[d], float)
        if n @ toward <= 0:
            continue
        pts = [part['origin'] - middle + np.array(c) * part['step'] for c in corners]
        screen, near = [], 0
        for f, r, u in pts:
            f *= longer
            across, away = f * sin + r * cos, f * cos - r * sin
            screen.append((across * SCALE + w / 2, -(away * math.sin(ELEVATION) + u * math.cos(ELEVATION)) * SCALE + h * .72))
            near += -away * math.cos(ELEVATION) + u * math.sin(ELEVATION)
        light = 1.0 if d == 4 else .92 if (n[0] * sin + n[1] * cos) > 0 else .84
        faces.append((near / 4, screen, tuple(int(c * light) for c in colour[:3])))
    for _, screen, colour in sorted(faces, key=lambda f: f[0]):
        draw.polygon(screen, fill=colour)
    return image


def picture(sprite):
    w, h = BOX[0] * SCALE, BOX[1] * SCALE
    image = Image.new('RGB', (w, h), GRASS)
    s = Image.fromarray(sprite.rgba, 'RGBA')
    s = s.resize((s.width * SCALE // sprite.zoom, s.height * SCALE // sprite.zoom), Image.NEAREST)
    image.paste(s, ((w - s.width) // 2, int(h * .72) + int(5 * SCALE) - s.height), s)
    return image


def sheet(path, rows, title):
    """`rows`: (label, sprites, model)."""
    global BOX, SCALE
    font = ImageFont.load_default(size=26)
    # cells big enough for the longest model, at about the same size on the sheet
    longest = max(max(sum(p['size'][0] for p in m.get('parts', [m])) * 1.4, m['size'][1],
                      max(s.rgba.shape[1] / s.zoom for s in sprites)) for _, sprites, m in rows)
    wide = max(44, int(longest) + 8)
    SCALE = max(3, min(8, round(352 / wide)))
    BOX = wide, max(34, int(wide * .77))
    w, h = BOX[0] * SCALE, BOX[1] * SCALE
    headings = ('sprite, side-front', 'model, same side', 'sprite, side', 'model, same side',
                'model, not drawn', 'model, from above')
    out = Image.new('RGB', (w * 6 + 10, 90 + (h + 40) * len(rows)), (28, 28, 28))
    draw = ImageDraw.Draw(out)
    draw.text((14, 10), title, fill='white', font=ImageFont.load_default(size=34))
    for i, text in enumerate(headings):
        draw.text((i * (w + 2) + 14, 56), text, fill=(200, 200, 200), font=font)
    for row, (label, sprites, model) in enumerate(rows):
        y = 90 + row * (h + 40)
        draw.text((14, y + 6), label, fill='white', font=font)
        n = len(sprites)
        stretch = model['views'][2].longer
        cells = (picture(sprites[5 % n]), render(model, 225), picture(sprites[6 % n]), render(model, 270, stretch),
                 render(model, 22), _above(model))
        for i, cell in enumerate(cells):
            out.paste(cell, (i * (w + 2), y + 38))
    out.save(path, quality=90)


def _above(model):
    """Looking more steeply down, to show the roof and the far side."""
    global ELEVATION
    usual = ELEVATION
    ELEVATION = math.radians(65)
    try:
        return render(model, 135)
    finally:
        ELEVATION = usual
