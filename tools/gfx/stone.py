#!/usr/bin/env python3
"""The rock that faces the sides of foundations: Assets/Resources/OpenGFX/stone.png.

Our own pattern, in the manner of OpenTTD's foundations: rounded rocks under a pale rim.
Needs: pip install pillow
"""
import os, random
from PIL import Image

# One picture spans a tile, so it is fine enough for stones little bigger than the houses' bricks.
SIZE = 128
ACROSS, DOWN = 16, 17
ROCKS = [(148, 136, 112), (124, 112, 92), (168, 156, 132), (108, 96, 80), (136, 128, 112), (184, 172, 144)]
GAP = (56, 48, 36)
RIM, RIM_SHADE = (212, 204, 176), (164, 152, 124)


def main():
    rnd = random.Random(1995)
    # One point to each cell of a loose grid, so that the rocks are much of a size.
    points = [((x + rnd.uniform(.15, .85)) * SIZE / ACROSS, (y + rnd.uniform(.15, .85)) * SIZE / DOWN, rnd.choice(ROCKS))
              for y in range(DOWN) for x in range(ACROSS)]
    picture = Image.new('RGBA', (SIZE, SIZE))
    for y in range(SIZE):
        for x in range(SIZE):
            near = []
            for px, py, colour in points:
                dx = min(abs(x - px), SIZE - abs(x - px))             # repeats sideways
                near.append(((dx * dx + (y - py) ** 2) ** .5, py, colour))
            near.sort()
            (first, py, colour), second = near[0], near[1][0]
            # The top few rows lie above the wall's top and are not seen.
            if y < 9:
                colour = RIM if y < 8 else RIM_SHADE
            elif second - first < .9:
                colour = GAP
            else:
                light = 1.14 if y < py - 1 else .86 if y > py + 1.5 else 1       # lit from above
                light *= rnd.choice((.95, 1, 1, 1.05))
                colour = tuple(min(255, round(c * light)) for c in colour)
            picture.putpixel((x, y), colour + (255,))
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/OpenGFX/stone.png')
    picture.save(out)


if __name__ == '__main__':
    main()
