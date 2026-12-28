"""Electric, monorail and maglev engines, each after its OpenGFX sprite. They drive towards +x.

The two-headed ones (AsiaStar, T.I.M., Millennium) are one end: the game turns a second one round
for the far end. Monorail and maglev engines have no wheels; their skirts hang beside the beam.
"""
from industries import beam
from kit import paint, Model
from vehicles import (DEEP, DARK, LOW, MID, HIGH, LIGHT, IRON, SOOT, GREY, STEEL, PALE, PANE, LAMP,
                      pair, buffers)

YELLOW, ORANGE, GOLD = '#e8b820', '#d89420', '#fcd830'
BLACK = paint('speckle', '#202020', '#282828', '#181818', '#303030')
ROOF = paint('speckle', '#303030', '#383838', '#282828', '#404040')
SILVER = paint('speckle', '#747474', '#808080', '#6c6c6c', '#888888')
WHITE = paint('speckle', '#e0e0e4', '#d4d4d8', '#ececf0')
BODY = paint('speckle', '#14347c', '#1c448c', '#14347c', '#1c448c')

E, W = 10.2, 3.6              # half the length and half the width
WIRE = 13.6                   # where a pantograph touches the wire (WorldView.WireHeight)


def section(x, half, top, foot):
    rise = top - foot
    return (x, [(-half, foot), (-half, foot + rise * .55), (-half * .82, foot + rise * .84), (-half * .42, top),
                (half * .42, top), (half * .82, foot + rise * .84), (half, foot + rise * .55), (half, foot)])


def skin(m, stations, side, roof, front=None, back=None):
    """A body through sections (x, half, top, foot): sides in one paint, the roof in another."""
    rings = [section(*s) for s in stations]
    m.loft(rings, [side, roof, roof, roof, roof, roof, side], front=front or side, back=back or side)


def stripe(m, x0, x1, z0, z1, colour, half=W, out=.06):
    for s in (1, -1):
        m.side(s, half + out, x0, x1, z0, z1, colour)


def windows(m, x0, x1, z0, z1, count, gap=.5, colour=PANE, half=W):
    step = (x1 - x0) / count
    for i in range(count):
        stripe(m, x0 + i * step + gap / 2, x0 + (i + 1) * step - gap / 2, z0, z1, colour, half, .09)


def screen(m, lower, upper, half_low, half_high):
    """A windscreen lying on a sloping front, from (x, z) to (x, z), in two panes."""
    (x0, z0), (x1, z1) = lower, upper
    s = 1 if x0 > 0 else -1
    for side in (1, -1):
        m.face([(x0 + s * .07, side * .15, z0 + .07), (x0 + s * .07, side * half_low, z0 + .07),
                (x1 + s * .07, side * half_high, z1 + .07), (x1 + s * .07, side * .15, z1 + .07)], PANE, (s, 0, .6))


def lamps(m, x, z, y=2.2, colour=LAMP):
    for side in (-y, y):
        m.box(x - .15, x + .2, side - .4, side + .4, z, z + .7, colour, base=colour)


def pantograph(m, x, top, lean=1):
    """A folding arm from the roof to the wire, with its bar across the top."""
    for y in (-1.1, 1.1):
        m.box(x - 1.4, x + 1.4, y - .25, y + .25, top, top + .4, IRON)
    elbow = top + (WIRE - top) * .5
    for y in (-.6, .6):
        beam(m, (x + lean * 1.2, y, top + .4), (x - lean * 1.3, y, elbow), .22, '#505860')
        beam(m, (x - lean * 1.3, y, elbow), (x + lean * .4, y, WIRE - .35), .2, '#505860')
    m.box(x + lean * .4 - .3, x + lean * .4 + .3, -2.3, 2.3, WIRE - .35, WIRE, '#8c94a0', base='#505860')


def bogies(m, ends, axles=(-1.6, 1.6)):
    m.box(-E + .3, E - 1, -W + .4, W - .4, 1.5, 2.6, IRON, base=IRON)
    for middle in ends:
        for x in axles:
            pair(m, middle + x, 2.9, 1.1, STEEL, 10)
        for s in (1, -1):
            m.box(middle - 2.9, middle + 2.9, s * 2.9, s * 3.25, .9, 1.8, SOOT)


def skirts(m, x0, x1, colour, bottom):
    """The sides that reach down past a beam or guideway, with the floor between them."""
    for s in (1, -1):
        m.box(x0, x1, s * 3.0, s * 3.55, bottom, 2.6, colour, base=IRON)
    m.box(x0, x1, -3.0, 3.0, 2.0, 2.6, IRON, base=IRON)


def sh_electric():
    """2937, the SH '30' and '40': yellow cabs at both ends, a blue and a grey band, two pantographs."""
    m = Model()
    bogies(m, (-6, 6))
    skin(m, [(-E, 3.3, 8.2, 2.4), (-8.6, W, 9.2, 2.4), (8.6, W, 9.2, 2.4), (E, 3.3, 8.2, 2.4)], MID, ORANGE, YELLOW, YELLOW)
    m.box(-7, 7, -2, 2, 9.2, 9.7, BLACK)
    stripe(m, -8.6, 8.6, 2.45, 4.3, SILVER)
    stripe(m, -8.6, 8.6, 4.3, 4.7, DARK, out=.07)
    stripe(m, -8.6, 8.6, 6.3, 6.8, ORANGE, out=.07)
    for x0, x1 in ((-8.6, -6.6), (6.6, 8.6)):
        stripe(m, x0, x1, 2.45, 7.2, ORANGE, out=.08)
        stripe(m, x0 + .4, x1 - .4, 5.2, 6.8, PANE, out=.11)
    for s in (1, -1):
        x = s * (E + .05)
        for y0, y1 in ((-2.8, -.3), (.3, 2.8)):
            m.end(s, x, y0, y1, 5, 6.8, PANE)
        m.end(s, x, -3.2, 3.2, 3.6, 4.4, DARK)
        lamps(m, s * E, 2.7)
        pantograph(m, s * 4.6, 9.6, s)
    buffers(m, E, -E, 2.1)
    return m


def asia_star():
    """2965: a blue power car with a long curved nose, silver panels behind and one pantograph."""
    m = Model()
    bogies(m, (-6, 5.6))
    skin(m, [(-E, W, 9.2, 2.4), (3.4, W, 9.2, 2.4), (6.2, 3.45, 8.5, 2.4), (8.6, 3.0, 6.6, 2.4), (E + .2, 2.0, 4.4, 2.6)],
         BODY, MID)
    stripe(m, -E, .4, 2.5, 5.3, SILVER)
    stripe(m, -E, -5.6, 5.3, 5.7, PALE, out=.07)
    stripe(m, -8, 2.6, 7.2, 7.7, DARK)
    stripe(m, 3.4, 6, 2.5, 3.1, HIGH, 3.47)
    screen(m, (8.6, 6.6), (6.2, 8.5), 1.25, 1.42)
    lamps(m, E + .1, 3.2, 1.2)
    m.end(-1, -E - .05, -1.3, 1.3, 2.8, 7.6, SOOT)
    pantograph(m, -5.8, 9.2, -1)
    buffers(m, E, -E, 2.1)
    return m


def tim():
    """2973: a grey power car with a light blue nose and a blue line, one pantograph behind."""
    m = Model()
    bogies(m, (-6, 5.6))
    skin(m, [(-E, W, 9.0, 2.4), (3.8, W, 9.0, 2.4), (6.4, 3.4, 7.9, 2.4)], SILVER, SILVER)
    skin(m, [(6.4, 3.4, 7.9, 2.4), (8.8, 2.9, 5.9, 2.4), (E + .3, 1.9, 4.2, 2.6)], HIGH, LIGHT)
    stripe(m, -E, 6.4, 5.2, 5.9, MID, 3.6)
    stripe(m, -E, 6.4, 2.5, 3.2, DEEP, 3.6)
    stripe(m, 3.6, 6.2, 3.2, 5.2, HIGH, 3.6)
    windows(m, -8.6, 2.4, 3.5, 4.7, 8, .35, GREY)
    screen(m, (8.8, 5.9), (6.6, 7.72), 1.2, 1.4)
    lamps(m, E + .2, 3.0, 1.1, GOLD)
    m.end(-1, -E - .05, -1.3, 1.3, 2.8, 7.6, SOOT)
    pantograph(m, -5.8, 9.0, -1)
    buffers(m, E, -E, 2.1)
    return m


def x2001():
    """2981, monorail: black roof, blue sides with tall panels, yellow ends and sill."""
    m = Model()
    skirts(m, -9.2, 9.2, '#505064', .2)
    skin(m, [(-E, 3.0, 7.6, 2.6), (-8.2, W, 9.0, 2.6), (8.2, W, 9.0, 2.6), (E, 3.0, 7.6, 2.6)], BODY, BLACK, YELLOW, YELLOW)
    stripe(m, -E + .4, E - .4, 2.65, 3.4, YELLOW)
    stripe(m, -8, 8, 6.7, 7.1, MID, out=.07)
    windows(m, -7.6, 7.6, 3.9, 6.3, 5, .7, DEEP)
    for x in (-8.6, 7.8):
        stripe(m, x, x + .8, 2.65, 7.4, ORANGE, out=.1)
    for s in (1, -1):
        screen(m, (s * E, 7.6), (s * 8.2, 9.0), 1.25, 1.55)
        for y0, y1 in ((-2.6, -.25), (.25, 2.6)):
            m.end(s, s * (E + .05), y0, y1, 4.8, 6.9, PANE)
        lamps(m, s * E, 3.1)
    for x in (-4, 0, 4):
        m.box(x - 1.4, x + 1.4, -1, 1, 9.0, 9.35, GREY)
    return m


def millennium():
    """2985, monorail: a rounded blue nose, a white roof behind and a yellow line that curves down."""
    m = Model()
    skirts(m, -E + .4, 8.6, DARK, .2)
    skin(m, [(-E, W, 9.2, 2.6), (-3.4, W, 9.2, 2.6)], BODY, WHITE)
    skin(m, [(-3.4, W, 9.2, 2.6), (4.6, W, 9.2, 2.6), (7.6, 3.3, 8.2, 2.6), (9.6, 2.7, 6.4, 2.6), (E + .6, 1.6, 4.6, 2.8)],
         BODY, MID)
    windows(m, -8.8, 4.4, 5.0, 6.8, 6, .7)
    stripe(m, -E, .2, 2.7, 3.3, ORANGE)
    for s in (1, -1):
        for a, b in (((.2, 3.0), (1.8, 4.4)), ((1.8, 4.4), (2.0, 7.2)), ((2.0, 7.2), (3.0, 8.0))):
            beam(m, (a[0], s * 3.66, a[1]), (b[0], s * (3.66 if b[1] < 7.5 else 3.1), b[1]), .28, ORANGE)
    screen(m, (9.6, 6.4), (7.6, 8.2), 1.12, 1.36)
    lamps(m, E + .4, 3.4, .9)
    m.end(-1, -E - .05, -1.3, 1.3, 2.8, 7.6, SOOT)
    return m


def leviathan():
    """3009, maglev: a blunt yellow cab at each end, black roof and slatted blue sides."""
    m = Model()
    skirts(m, -9.6, 9.6, '#384050', 0)
    skin(m, [(-E, 3.3, 8.6, 2.6), (-7, W, 9.4, 2.6)], ORANGE, ORANGE, YELLOW, YELLOW)
    skin(m, [(-7, W, 9.3, 2.6), (7, W, 9.3, 2.6)], BODY, BLACK)
    skin(m, [(7, W, 9.4, 2.6), (E, 3.3, 8.6, 2.6)], ORANGE, ORANGE, YELLOW, YELLOW)
    stripe(m, -E, E, 2.65, 3.5, YELLOW, out=.06)
    for z in (4.2, 5.4, 6.6):
        windows(m, -6.6, 6.6, z, z + .5, 3, .6, BLACK)
    for s in (1, -1):
        stripe(m, *sorted((s * 7.5, s * 9.4)), 5, 7, PANE, out=.1)
        for y0, y1 in ((-2.8, -.3), (.3, 2.8)):
            m.end(s, s * (E + .05), y0, y1, 5.2, 7.6, PANE)
        lamps(m, s * E, 3.2)
    return m


def cyclops():
    """3013, maglev: a long yellow wedge at each end of a blue body with yellow lines."""
    m = Model()
    skirts(m, -8.6, 8.6, '#805830', 0)
    skin(m, [(-6, W, 9.2, 2.6), (6, W, 9.2, 2.6)], BODY, MID)
    for s in (1, -1):
        stations = [(s * 6, W, 9.2, 2.6), (s * 8.4, 3.2, 7.6, 2.6), (s * (E + .4), 1.8, 4.6, 2.8)]
        skin(m, stations if s > 0 else stations[::-1], ORANGE, YELLOW,
             front=YELLOW if s > 0 else ORANGE, back=YELLOW if s < 0 else ORANGE)
        screen(m, (s * (E + .4), 4.6), (s * 8.4, 7.6), 1.0, 1.4)
        lamps(m, s * (E + .2), 3.2, 1)
    stripe(m, -6, 6, 2.65, 3.3, YELLOW)
    stripe(m, -6, 6, 6.8, 7.3, YELLOW)
    windows(m, -5.6, 5.6, 4.2, 6, 3, .8, DEEP)
    m.box(-4, 4, -.9, .9, 9.2, 9.6, HIGH)
    return m


def pegasus():
    """2993, maglev: blue, with yellow lines along the roof that meet round the nose."""
    m = Model()
    skirts(m, -E + .4, 8.6, '#505064', 0)
    stations = [(-E, W, 9.2, 2.6), (5, W, 9.2, 2.6), (7.8, 3.3, 7.8, 2.6), (9.6, 2.8, 5.8, 2.6), (E + .5, 2.0, 4.2, 2.8)]
    skin(m, stations, BODY, MID)
    edges = [(x, half * .82, foot + (top - foot) * .84) for x, half, top, foot in stations]
    for s in (1, -1):
        for (xa, ya, za), (xb, yb, zb) in zip(edges, edges[1:]):
            beam(m, (xa, s * ya, za), (xb, s * yb, zb), .3, GOLD)
    m.box(E + .2, E + .6, -1.7, 1.7, 3.9, 4.5, GOLD)
    stripe(m, -E, 7.6, 2.65, 3.2, ORANGE)
    stripe(m, -7, -2.6, 4.2, 6.2, GREY)
    windows(m, -1.6, 4.8, 4.4, 6.2, 3, .9, DEEP)
    screen(m, (9.6, 5.8), (7.8, 7.8), 1.17, 1.38)
    lamps(m, E + .4, 3.0, 1.1)
    m.end(-1, -E - .05, -1.3, 1.3, 2.8, 7.6, SOOT)
    return m


MODELS = {2937: sh_electric, 2965: asia_star, 2973: tim, 2981: x2001, 2985: millennium, 2993: pegasus,
          3009: leviathan, 3013: cyclops}
