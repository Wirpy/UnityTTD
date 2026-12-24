"""Trees grown from their OpenGFX sprites.

A sprite is read from the ground up in bands. Each band says how far the leaves reach to the
left and right of the trunk, and clumps of leaves in the sprite's own colours are set round the
trunk at that distance. So a layered pine keeps its layers and a poplar stays slim.
"""
import json, math, os, random
from collections import Counter
from PIL import Image
from kit import Model, paint, shade, up

GFX = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/OpenGFX/')
KINDS = [1579 + 7 * i for i in range(19)]
CONIFERS = {1600, 1628, 1642, 1663, 1670, 1698}
_data = {}


def picture(number):
    if not _data:
        _data['sprites'] = {s['id']: s for s in json.load(open(GFX + 'sprites.json'))['sprites']}
        _data['pages'] = [Image.open(GFX + f'atlas{i}.png').convert('RGBA') for i in (0, 1)]
    s = _data['sprites'][number]
    x, y, w, h = s['rect']
    return _data['pages'][s['atlas']].crop((x, y, x + w, y + h))


def tree(number):
    image = picture(number)
    w, h = image.size
    pixels = image.load()
    base = image.getbbox()[3]
    solid = {(x, base - 1 - y): pixels[x, y][:3] for x in range(w) for y in range(h) if pixels[x, y][3]}
    height = max(z for _, z in solid) + 1

    # the trunk is the narrowest place near the ground, so grass and roots don't widen it
    rows = [[x for x, z in solid if z == low] for low in range(2, 7)]
    foot = min((row for row in rows if row), key=lambda row: max(row) - min(row))
    middle, thick = (min(foot) + max(foot)) / 2, min(2.4, max(1.3, (max(foot) - min(foot) + 1) / 2))
    bark = Counter(c for (x, z), c in solid.items() if z < 5 and abs(x - middle) <= thick)
    bark = [c for c, _ in bark.most_common(4)]
    leaves = Counter(c for (x, z), c in solid.items() if z >= 5 and c not in bark and abs(x - middle) > 1)
    total = sum(leaves.values())
    colours = [c for c, n in leaves.most_common(9) for _ in range(max(1, round(n / total * 16)))]
    name = lambda cs: tuple('#%02x%02x%02x' % c for c in cs)
    # the sprite's colours are already shaded and the sun shades them again, so start brighter
    leaf = shade(paint('needles' if number in CONIFERS else 'leaf', *name(colours)), 1.25)
    trunk = paint('bark', *name(bark))

    m, rnd = Model(), random.Random(number)
    if number in CONIFERS:
        return conifer(m, rnd, solid, bark, height, middle, thick, leaf, trunk)
    step = 8
    for z in range(4, height, step):
        band = [x for (x, y) in solid if z <= y < z + step and solid[x, y] not in bark]
        if len(band) < 14:
            continue
        rows = [[x for x in range(w) if (x, y) in solid] for y in range(z, z + step)]
        rows = [row for row in rows if row]                         # how far it reaches on average
        left = middle - (sum(map(min, rows)) / len(rows) + min(band)) / 2
        right = (sum(map(max, rows)) / len(rows) + max(band)) / 2 - middle
        if left + right < 7:
            continue
        left, right = max(left, 2.5), max(right, 2.5)
        full = min(1, len(band) / ((left + right) * step * .6))
        reach = (left + right) / 2
        size = min(5.2, max(2.4, reach * .5))
        ring = reach - size * .6
        count = max(3, round(2 * math.pi * ring / (size * 2) * (.6 + .4 * full)))
        start = rnd.uniform(0, 6)
        for i in range(count):
            turn = start + 2 * math.pi * (i + rnd.uniform(-.2, .2)) / count
            side = math.sin(turn)                    # 1 is the sprite's right, -1 its left
            r = (right if side > 0 else left) * abs(side) + reach * (1 - abs(side)) - size * .6
            # the sprite's right is +y and -x here
            x, y = r * (math.cos(turn) - side) / math.sqrt(2), r * (math.cos(turn) + side) / math.sqrt(2)
            tall = up(z + step / 2) + rnd.uniform(-1.6, 1.6)
            clump(m, x, y, tall, size * rnd.uniform(.85, 1.2), leaf, rnd)
            if i % 3 == 0 and r > 6:
                branch(m, x, y, tall, max(.5, thick * .35), trunk)
        if ring > size * 1.6:
            clump(m, 0, 0, up(z + step / 2), size * 1.2, leaf, rnd)
    stem = up(height - 5)
    m.tube('z', (0, 0), 0, up(3), thick * 1.35, trunk, 7, thick)
    m.tube('z', (0, 0), up(3), stem, thick, trunk, 6, thick * .35)
    clump(m, 0, 0, up(height - 3), min(3, thick + 1.2), leaf, rnd)
    return m


def conifer(m, rnd, solid, bark, height, middle, thick, leaf, trunk):
    """Drooping skirts of needles, each as wide as the sprite is there."""
    needles = [y for (x, y), c in solid.items() if c not in bark and abs(x - middle) > thick + 1]
    low = max(3, sorted(needles)[len(needles) // 50])
    m.tube('z', (0, 0), 0, up(height - 4), thick, trunk, 6, thick * .3)
    count = max(4, round((height - low) / 6.5))
    step = (height - low) / count
    for i in range(count):
        z = low + i * step
        reach = max(abs(x - middle) for (x, y) in solid if z <= y < z + step) + 1
        sides, start = 9, rnd.uniform(0, 1)
        foot = []
        for k in range(sides * 2):                                # long and short tips in turn
            turn = 2 * math.pi * (k / sides / 2 + start)
            r = reach * (rnd.uniform(1, 1.15) if k % 2 else rnd.uniform(.68, .8))
            foot.append((r * math.cos(turn), r * math.sin(turn), up(z) + (0 if k % 2 else up(step) * .22)))
        tip = (0, 0, up(min(height, z + step * 1.9)))
        for a, b in zip(foot, foot[1:] + foot[:1]):
            m.face([a, b, tip], shade(leaf, 1 if i % 2 else .9), (a[0], a[1], r))
    return m


def clump(m, x, y, z, r, leaf, rnd):
    """A lump whose faces are pulled apart, since a third of each is see-through."""
    start = len(m.faces)
    m.lump(x, y, z, r, leaf, rnd, .7, .75)
    for i in range(start, len(m.faces)):
        points, colour = m.faces[i]
        c = [sum(p[k] for p in points) / 3 for k in range(3)]
        m.faces[i] = ([tuple(c[k] + (p[k] - c[k]) * 1.4 for k in range(3)) for p in points], colour)


def branch(m, x, y, z, r, colour):
    out = math.hypot(x, y)
    side, foot = (-y / out * r, x / out * r), z - out * .45
    a, b, c = (side[0], side[1], foot), (-side[0], -side[1], foot), (0, 0, foot + 1.7 * r)
    tip = (x, y, z)
    m.face([a, b, tip], colour, (0, 0, -1))
    m.face([b, c, tip], colour, (-side[0], -side[1], r))
    m.face([c, a, tip], colour, (side[0], side[1], r))


MODELS = {n: (lambda n=n: tree(n)) for n in KINDS}
