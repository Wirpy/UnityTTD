"""Trucks and wagons with open beds, and the loads that go in them as separate pieces.

Cubes are {(forward, right, up): colour}, in sprite pixels like vehicles.carve's. A truck
keeps the cab carved from OpenGFX's views and gets a bed built here; a wagon is built
whole. The game shows a load only while the vehicle carries something.
"""
BLUE, DARK, BLACK = (40, 92, 164), (64, 64, 64), (16, 16, 16)
GREY, PALE = (107, 115, 132), (132, 140, 156)
BROWN, TAN = (96, 60, 8), (120, 88, 28)

# sprite number: (cargo, is a truck with a cab). The goods truck is OpenGFX's plain flatbed.
BEDS = {
    3292: ('coal', True), 3348: ('wood', True), 3356: ('goods', True),
    2737: ('coal', False), 2765: ('wood', False), 2769: ('goods', False),
}
CAB = 6                      # a truck's cab starts this far forward
WIDE = range(-4, 4)


def box(cubes, f, r, u, colour):
    for a in f:
        for b in r:
            for c in u:
                cubes[a, b, c] = colour


def vehicle(first, carved):
    cargo, truck = BEDS[first]
    back, front = (-10, CAB) if truck else (-10, 10)
    bed = range(back, front)
    cubes = {p: c for p, c in carved.items() if p[0] >= CAB} if truck else {}
    for wheel in ([back + 2] if truck else [back + 1, front - 4]):
        box(cubes, range(wheel, wheel + 3), (-4, 3), range(0, 2), BLACK)
    box(cubes, bed, range(-3, 3), [1], DARK)
    box(cubes, bed, WIDE, [2], BROWN if cargo != 'coal' else DARK)
    for side in (-4, 3):                                 # a painted stripe along the floor
        box(cubes, bed, [side], [2], BLUE)
    if cargo == 'coal':                                  # an open box
        for u, colour in ((3, GREY), (4, GREY), (5, PALE)):
            box(cubes, bed, (-4, 3), [u], colour)
            box(cubes, (back, front - 1), WIDE, [u], colour)
    elif cargo == 'wood':                                # posts that hold the logs in
        for f in (back, back + (front - back) // 3, back + 2 * (front - back) // 3, front - 1):
            box(cubes, [f], (-4, 3), range(3, 6), GREY)
    else:                                                # low boards
        box(cubes, bed, (-4, 3), [3], TAN)
        box(cubes, (back, front - 1), WIDE, [3], TAN)
    return cubes


def load(first):
    cargo, truck = BEDS[first]
    back, front = (-10, CAB) if truck else (-10, 10)
    cubes = {}
    if cargo == 'coal':                                  # a heap, highest along the middle
        for f in range(back + 1, front - 1):
            for r in range(-3, 3):
                lump = (f * 7 + r * 13) % 5
                top = 5 + (r in (-1, 0) and f not in (back + 1, front - 2)) + (lump == 0)
                for u in range(3, top):
                    cubes[f, r, u] = (BLACK, BLACK, (48, 48, 48))[(f * 3 + r + u * 5) % 3]
    elif cargo == 'wood':                                # logs lying lengthwise, pale cut ends
        for r, u in ((-3, 3), (-1, 3), (1, 3), (-2, 5), (0, 5)):
            for f in range(back + 1, front - 1):
                end = f in (back + 1, front - 2)
                for a in (0, 1):
                    for b in (0, 1):
                        cubes[f, r + a, u + b] = (184, 140, 76) if end else (BROWN, (76, 44, 4))[(a + b) % 2]
    else:                                                # crates
        length = (front - back - 2) // 3
        for i, (height, colour) in enumerate(((4, (176, 136, 76)), (3, (156, 112, 56)), (4, (168, 124, 64)))):
            start = back + 1 + i * length
            f = range(start, start + length - 1)
            box(cubes, f, range(-3, 3), range(3, 3 + height), colour)
            for u in (3, 2 + height):                    # darker rims
                box(cubes, f, (-3, 2), [u], BROWN)
                box(cubes, (f[0], f[-1]), range(-3, 3), [u], BROWN)
    return cubes
