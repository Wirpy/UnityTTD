"""Small pixel textures in the OpenGFX sprites' own colours.

A texture is SIZE x SIZE pixels and repeats. TEXEL is how many sprite pixels one of its pixels
covers. The patterns are named by kit.paint(pattern, colours...); '#rrggbb' alone is paintwork.
"""
import math, random
from kit import normal, rgb, shade

SIZE, TEXEL = 32, 0.55
COARSE = {'leaf': 0.95, 'needles': 0.95}
# OpenGFX's company blues. Their pixels get this alpha instead of 255, so that the game can
# show them in the colour of the company that owns the thing.
COMPANY = {'#0c2468', '#14347c', '#1c448c', '#285ca4', '#3878bc', '#4898d8'}
MARK = 192
# Flames and lamps, painted paint('glow', ...): the game makes pixels with this alpha flicker.
GLOW = 240


def spread(what):
    """(pattern, colours) for any paint."""
    return what if isinstance(what, tuple) else ('paint', (what, shade(what, .88), shade(what, 1.12)))


def draw(what):
    """The texture as rows of (r, g, b, a), the bottom row first. The company's pixels have alpha MARK."""
    pattern, colours = spread(what)
    ours = [c in COMPANY for c in colours]
    if pattern == 'paint' and ours[0]:
        ours = [True] * len(colours)                    # with its worn streaks
    owned = {c for c, mine in zip(colours, ours) if mine}
    seed = repr(what)
    rnd = random.Random(seed)

    def pick(*key):
        return random.Random(f'{key} {seed}')
    rows = []
    for y in range(SIZE):
        row = []
        for x in range(SIZE):
            c, a = rnd.choice(colours), 255
            if pattern == 'paint':                          # mostly plain, worn in short streaks
                streak = pick(x // 3, y).random()
                c = colours[1] if streak < .1 else colours[2] if streak > .92 else colours[0]
            elif pattern == 'brick':
                course, along = y // 2, (x + 2 * (y // 2 % 2)) % SIZE
                c = pick(course, along // 4).choice(colours)
                if y % 2 == 0:
                    c = shade(c, .88)
                if along % 4 == 0:
                    c = shade(c, .86)
            elif pattern == 'tiles':
                course, along = y // 4, (x + y // 4 % 2) % SIZE
                c = pick(course, along // 2, along % 2).choice(colours)
                if y % 4 == 0:
                    c = shade(c, .6)
            elif pattern == 'glass':                        # light falling across it, dark to pale
                c = colours[min(len(colours) - 1, (x + y) % 11 * len(colours) // 11)]
            elif pattern in ('leaf', 'needles'):
                wave = 4 if pattern == 'leaf' else 2.7
                patch = math.sin(x * math.pi / 4) * math.cos(y * math.pi / wave) + rnd.uniform(-1, 1)
                a = 0 if patch < -.62 else 255
            elif pattern == 'planks':
                c = pick(y // 3, x // 11).choice(colours)
                if y % 3 == 0:
                    c = shade(c, .72)
            elif pattern == 'boards':                       # planks standing upright
                c = pick(x // 3, y // 13).choice(colours)
                if x % 3 == 0:
                    c = shade(c, .72)
            elif pattern == 'bark':
                c = colours[(x // 2 + rnd.randint(0, 1)) % len(colours)]
            elif pattern == 'ribs':                         # ridged concrete or metal, upright
                c = shade(rnd.choice(colours), (1.12, 1, .8, .92)[x % 4])
            elif pattern == 'glow':
                a = GLOW
            # 'speckle': any colour anywhere
            row.append(rgb(c) + (MARK if a and c in owned else a,))
        rows.append(row)
    return rows


def place(points, what):
    """Texture coordinates, 1 for each repeat: along a wall and up it, or along a roof and up it."""
    n = normal(points)
    flat = math.hypot(n[0], n[1])
    u = (-n[1] / flat, n[0] / flat, 0) if flat > .05 else (0, 1, 0)
    v = (n[1] * u[2] - n[2] * u[1], n[2] * u[0] - n[0] * u[2], n[0] * u[1] - n[1] * u[0])
    k = SIZE * COARSE.get(spread(what)[0], TEXEL)
    return [(sum(p[i] * u[i] for i in range(3)) / k, sum(p[i] * v[i] for i in range(3)) / k) for p in points]
