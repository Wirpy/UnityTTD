"""Pictures of the models beside the sprites they follow. Needs: pip install bpy pillow
    python3 preview.py out.jpg [--behind] [--check] sprite numbers...
Four to a row: the sprite, then its model from the same angle (and from behind with --behind).
--check paints faces that are turned inside out bright pink.
"""
import json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
from PIL import Image, ImageDraw, ImageFont
import headquarters, kit, scenery, textures
from craft import VEHICLES
from build import MODELS

GFX = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/OpenGFX/')
SIZE = 300
LOAD = 200000


def scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    s = bpy.context.scene
    s.render.engine, s.cycles.samples, s.cycles.max_bounces = 'CYCLES', 16, 2
    s.cycles.use_denoising = True
    s.render.resolution_x = s.render.resolution_y = SIZE
    s.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new('w')
    w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (.72, .82, 1, 1)
    w.node_tree.nodes['Background'].inputs[1].default_value = .6
    s.world = w
    return s


def material(what, check):
    n = textures.SIZE
    image = bpy.data.images.new('t', n, n, alpha=True)
    image.pixels = [v / 255 for row in textures.draw(what) for p in row for v in p]
    m = bpy.data.materials.new('t')
    m.use_nodes = True
    tree = m.node_tree
    t = tree.nodes.new('ShaderNodeTexImage')
    t.image, t.interpolation = image, 'Closest'
    b = tree.nodes['Principled BSDF']
    b.inputs['Roughness'].default_value = .9
    tree.links.new(t.outputs['Color'], b.inputs['Base Color'])
    tree.links.new(t.outputs['Alpha'], b.inputs['Alpha'])
    if check and textures.spread(what)[0] not in textures.COARSE:
        pink, side, mix = (tree.nodes.new('ShaderNode' + k) for k in ('Emission', 'NewGeometry', 'MixShader'))
        pink.inputs[0].default_value = (1, 0, 1, 1)
        tree.links.new(side.outputs['Backfacing'], mix.inputs[0])
        tree.links.new(b.outputs[0], mix.inputs[1])
        tree.links.new(pink.outputs[0], mix.inputs[2])
        tree.links.new(mix.outputs[0], tree.nodes['Material Output'].inputs[0])
    return m


def add(s, model, check=False):
    groups = {}
    for corners, what in model.faces:
        groups.setdefault(what, []).append(corners)
    for what, faces in groups.items():
        points, index, uvs = [], [], []
        for corners in faces:
            index.append(tuple(range(len(points), len(points) + len(corners))))
            points += corners
            uvs += textures.place(corners, what)
        me = bpy.data.meshes.new('t')
        me.from_pydata(points, [], index)
        layer = me.uv_layers.new()
        for i, uv in enumerate(uvs):
            layer.data[i].uv = uv
        me.materials.append(material(what, check))
        s.collection.objects.link(bpy.data.objects.new('t', me))


def shoot(s, middle, turn, size, path):
    """turn 0 is OpenTTD's own view, looking down at 30 degrees."""
    for o in [o for o in bpy.data.objects if o.type != 'MESH']:
        bpy.data.objects.remove(o, do_unlink=True)
    a = math.radians(45 + turn)
    back = Vector((math.cos(a) * math.cos(math.radians(30)), math.sin(a) * math.cos(math.radians(30)), .5))
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c'))
    cam.data.type, cam.data.ortho_scale, cam.data.clip_end = 'ORTHO', size, 3000
    cam.rotation_euler = back.to_track_quat('Z', 'Y').to_euler()
    cam.location = middle + back * 700
    s.collection.objects.link(cam)
    s.camera = cam
    sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN'))
    sun.data.energy, sun.data.angle = 2.5, .1
    b = math.radians(45 + turn + 35)
    sun.rotation_euler = Vector((math.cos(b), math.sin(b), 1.1)).to_track_quat('Z', 'Y').to_euler()
    s.collection.objects.link(sun)
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)


def cut(entry):
    x, y, w, h = entry['rect']
    return Image.open(GFX + f"atlas{entry['atlas']}.png").convert('RGBA').crop((x, y, x + w, y + h))


def whole(data, number):
    """A headquarters, put together from the sprites of its four tiles."""
    picture = Image.new('RGBA', (140, 130))
    for ground, walls, dx, dy in headquarters.SPRITES[number]:
        for part in (ground, walls):
            if part:
                x, y = data[part]['offset']
                picture.alpha_composite(cut(data[part]), (70 + dx + x, 50 + dy + y))
    return picture


def lawn(s):
    m = kit.Model()
    m.face([(-900, -900, -.02), (900, -900, -.02), (900, 900, -.02), (-900, 900, -.02)], '#6a9a48')
    add(s, m)


def main(out, numbers, behind, check):
    data = {s['id']: s for s in json.load(open(GFX + 'sprites.json'))['sprites']}
    first = {v['first'] for v in json.load(open(GFX + 'sprites.json'))['vehicles']}
    views = 3 if behind else 2
    across = 2
    cell = (SIZE * views + 10, SIZE + 24)
    sheet = Image.new('RGB', (cell[0] * across, cell[1] * -(-len(numbers) // across)), 'white')
    draw, font = ImageDraw.Draw(sheet), ImageFont.load_default(16)
    for i, number in enumerate(numbers):
        s = scene()
        model = MODELS[number]()
        points = [p for corners, _ in model.faces for p in corners]
        if number + LOAD in MODELS and i % 2:                    # show every other one loaded
            add(s, MODELS[number + LOAD](), check)
        low, high = (Vector([f(p[k] for p in points) for k in range(3)]) for f in (min, max))
        d = high - low
        size = max((d.x + d.y) * .71, d.z * .87 + (d.x + d.y) * .36) * 1.12
        add(s, model, check)
        lawn(s)
        left, top = i % across * cell[0], i // across * cell[1]
        name = getattr(MODELS[number], '__name__', '').replace('<lambda>', '')
        draw.text((left + 6, top + 3), f'{number} {name}', fill='black', font=font)
        view = number if number in data else number - 300000             # transport.OWN
        if view not in data:
            view = number if number in data else 1275
        if number in VEHICLES:
            view = number + 5
        if 2700 < number < 4000 and number not in scenery.MODELS:    # a vehicle driving to the lower left
            view = number + 5 if number in first and number not in (2929, 2933, 2937, 2981, 3009, 3013) and not 2733 <= number < 2905 else number + 1
        sprite = whole(data, view) if number in headquarters.MODELS else cut(data[view])
        sprite = sprite.crop(sprite.getbbox())
        k = SIZE / size
        sprite = sprite.resize((max(1, round(sprite.width * k)), max(1, round(sprite.height * k))), 0)
        draw.rectangle((left, top + 24, left + SIZE - 1, top + 23 + SIZE), fill='#7fa35f')
        sheet.paste(sprite, (left + (SIZE - sprite.width) // 2, top + 24 + (SIZE - sprite.height) // 2), sprite)
        for column in range(1, views):
            shoot(s, (low + high) / 2, 180 * (column - 1), size, f'{out}.part.png')
            sheet.paste(Image.open(f'{out}.part.png').convert('RGB'), (left + SIZE * column, top + 24))
    os.remove(f'{out}.part.png')
    sheet.save(out, quality=90)


if __name__ == '__main__':
    words = sys.argv[1:]
    numbers = [int(w) for w in words[1:] if not w.startswith('--')]
    main(words[0], numbers or [n for n in MODELS if n < LOAD], '--behind' in words, '--check' in words)
