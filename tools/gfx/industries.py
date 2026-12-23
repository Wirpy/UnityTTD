"""The pieces the game builds its industries from, one to a tile.

Keys are OpenTTD sprite numbers. A piece has an optional `ground` sprite and any of:
`blocks` (sprite number and a house-style block, see houses.py), `rounds` (a tower or
chimney turned about its upright axis) and `crosses` (the top of a sprite as two
crossed cut-outs, for open ironwork). Pixel positions are within the named sprite.
"""
from houses import px

DIRT = 2022


def block(number, *args, **kwargs):
    return number, px(number, *args, **kwargs)


def round_(sprite, x, base, height, radius=None):
    """`x, base`: middle of the foot circle. Without `radius`, it follows the outline."""
    return dict(sprite=sprite, x=x, base=base, height=height, radius=radius)


PIECES = {
    # coal mine: winding tower, sheds and coal heap
    2013: dict(ground=DIRT, blocks=[block(2021, 18, 35, 0, 36, 16, z=8)],
               crosses=[dict(sprite=2013, rows=(0, 22), z=24)]),
    2018: dict(ground=DIRT, blocks=[block(2018, 18, 41, 0, 48, 14, 'gableA', 15)]),
    2021: dict(ground=DIRT, blocks=[block(2021, 18, 35, 0, 36, 16, 'gableB', 13, z=8),
                                    block(2021, 18, 43, 0, 36, 8)]),
    2023: dict(ground=2023),
    2022: dict(ground=DIRT),
    # power station: cooling tower, boiler house with chimney, switch house
    2047: dict(rounds=[round_(2047, 21.5, 44.5, 37)]),
    2050: dict(blocks=[block(2050, 27, 53, 13, 50, 18, 'gableA', 12),
                       block(2050, 14, 57, 0, 28, 10, 'gableB', 9)],
               rounds=[round_(2050, 24.5, 55, 52, 5.5)]),
    2053: dict(blocks=[block(2053, 21, 37, 11, 34, 14), block(2053, 8, 28, 1, 27, 12, 'gableA', 9)]),
    # sawmill: sheds, cut planks and log stacks
    2063: dict(ground=DIRT, blocks=[block(2063, 32, 43, 3, 50, 11, 'gableB', 17)]),
    2066: dict(ground=DIRT, blocks=[block(2066, 38, 36, 14, 54, 13, 'gableB', 13),
                                    block(2066, 25, 42, 3, 39, 5)]),
    2069: dict(ground=DIRT, blocks=[block(2069, 29, 39, 0, 53, 10, 'gableB', 17)]),
    2070: dict(ground=DIRT, blocks=[block(2070, 23, 32, 2, 52, 7)]),
    2071: dict(ground=DIRT, blocks=[block(2071, 18, 34, 0, 45, 7)]),
    # forest floor; the game stands its conifers on it
    2077: dict(ground=2077),
}
