"""Bridge decks one tile long, each after its OpenGFX sprites. The road or track is laid on top.

They run along x like the pieces in transport.py, with the deck's surface at 0. Pieces that climb do so
towards +x, so the same model turned round leads down again at the far end.
"""
import math
from industries import beam
from kit import Model, paint, shade
from transport import CONCRETE, GIRDER, HALF, LEVEL, RAIL_DECK, ROAD_DECK

TIMBER = paint('planks', '#784810', '#8c5814', '#6c4010', '#805018')
TOWER = paint('brick', '#944838', '#8c4030', '#a05040', '#803828')
CAP, CABLE = '#b46c58', '#b0b0b8'
TILE_QUARTER = HALF / 2


def base(half, side=GIRDER, floor=CONCRETE, top=CAP, edge=1.6):
    m = Model()
    m.box(-HALF, HALF, -half, half, -3.4, 0, side, floor, floor, skip='xX')
    for s in (1, -1):
        m.box(-HALF, HALF, s * (half - .2), s * (half + 1.2), -4, edge, side, top, side, skip='xX')
    return m


def wooden(half):
    """2533: planks, with the ends of the cross beams sticking out at the sides."""
    m = base(half, TIMBER, TIMBER, '#946020', 1)
    for i in range(4):
        x = -HALF + TILE_QUARTER * (i + .5)
        m.box(x - 1.3, x + 1.3, -half - 4, half + 4, -3.6, -1.6, TIMBER, '#946020', TIMBER)
        for s in (1, -1):
            m.box(x - .8, x + .8, s * (half + 1.2), s * (half + 2.6), -1.6, 3.6, TIMBER, '#946020')
    for s in (1, -1):
        m.box(-HALF, HALF, s * (half + 1.3), s * (half + 2.1), 2.4, 3.2, TIMBER, '#946020', TIMBER)
    return m


def wooden_pillar():
    """2551: one level of a braced timber pillar."""
    m = Model()
    m.box(-1.2, 1.2, -1.2, 1.2, -LEVEL - .1, 0, TIMBER)
    return m


def suspension(half, tower):
    """2453: cables fanning down from a tall tower at the +x end."""
    m = base(half, GIRDER)
    y, high = half + 1.6, 34
    for s in (1, -1):
        for i in range(8):
            x = HALF - 2 - i * (2 * HALF - 3) / 7.5
            beam(m, (HALF - .5, s * y, high - 2 - i * .5), (x, s * y, 1.4), .16, CABLE)
        if tower:
            m.box(HALF - 1.9, HALF + 1.9, s * (half + .4), s * (half + 4), -4, high, TOWER, CAP, TOWER)
            m.box(HALF - 2.3, HALF + 2.3, s * half, s * (half + 4.4), high, high + 1.2, CAP, base=CAP)
    if tower:
        m.box(HALF - 1, HALF + 1, -half - .4, half + .4, high - 5, high - 2, TOWER, CAP, TOWER)
    return m


def cantilever(half, start):
    """2513 and 2514: a cage of steel lattice, its first tile rising in a curve."""
    m = base(half, GIRDER)
    n, low, high, y = 6, 4, 21, half + .5
    height = lambda i: low + (high - low) * math.sqrt(1 - (1 - i / n) ** 2) if start else high
    place = lambda i: -HALF + 2 * HALF * i / n
    for s in (1, -1):
        for i in range(n):
            a, b = place(i), place(i + 1)
            beam(m, (a, s * y, height(i)), (b, s * y, height(i + 1)), .7, GIRDER)
            m.box(a - .35, a + .35, s * (y - .35), s * (y + .35), 1.6, height(i), GIRDER)
            low_end, high_end = (a, b) if i % 2 else (b, a)
            beam(m, (low_end, s * y, 1.6), (high_end, s * y, height(i + 1 if i % 2 else i)), .4, shade(GIRDER, .75))
    for i in range(n + 1):
        if height(i) > 17:                                        # braces overhead, clear of the trains
            beam(m, (place(i), -y, height(i)), (place(i), y, height(i)), .45, GIRDER)
            if i < n and height(i + 1) > 17:
                ends = (-y, y) if i % 2 else (y, -y)
                beam(m, (place(i), ends[0], height(i)), (place(i + 1), ends[1], height(i + 1)), .3, shade(GIRDER, .75))
    return m


def tubular(half, start):
    """2575 and 2576: hoops and long bars making an open tube; its first tile opens up step by step."""
    m = base(half, GIRDER, edge=3)
    n, foot, r = 5, 4, half + .5
    tall = max(17, r) - foot + 1
    arc = [(r * math.cos(math.pi * i / 10), foot + tall * math.sin(math.pi * i / 10)) for i in range(11)]
    for k in range(n):
        x0, x1 = -HALF + 2 * HALF * k / n, -HALF + 2 * HALF * (k + 1) / n
        reach = min(5, 1 + k) if start else 5                     # how far up the sides the bars go
        for i, (y, z) in enumerate(arc):
            if min(i, 10 - i) <= reach and min(i, 10 - i) > 0:
                beam(m, (x0, y, z), (x1, y, z), .28, GIRDER)
        for i in range(10):
            if min(i, 9 - i) < reach:
                beam(m, (x0, *arc[i]), (x0, *arc[i + 1]), .42, GIRDER)
        for s in (1, -1):
            m.box(x0 - .4, x0 + .4, s * (r - .4), s * (r + .4), 1.6, foot, GIRDER)
    return m


MODELS = {2551: wooden_pillar}
for _half, _numbers in ((ROAD_DECK, (2533, 2453, 2454, 2513, 2514, 2575, 2576)), (RAIL_DECK, (2541, 2469, 2470, 2507, 2508, 2569, 2570))):
    for _number, _how in zip(_numbers, (wooden, lambda h: suspension(h, True), lambda h: suspension(h, False), lambda h: cantilever(h, True),
                                        lambda h: cantilever(h, False), lambda h: tubular(h, True), lambda h: tubular(h, False))):
        MODELS[_number] = lambda half=_half, how=_how: how(half)
