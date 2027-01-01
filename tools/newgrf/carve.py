"""A voxel model of a vehicle, carved from the pictures of it seen from eight sides.

A little cube stays if it lands inside the drawing seen from (nearly) every side. The pictures'
own offsets differ between directions, so each one is first placed by its outline and then nudged
until it agrees with the shape the other seven give. A face takes the colour of the picture that
looks most squarely at it and can see it.

Axes are forward, right, up, in pixels of a normal-zoom picture: one tile is 32 * sqrt(2) of them.
"""
import math
import numpy as np

ELEVATION = math.radians(30)                    # how far down the game looks
TILE = 32 * math.sqrt(2)
NORMALS = ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))
ORDER = (0, 1, 2, 3, 4, 5, 6, 7)                # N, NE, E ... NW: heading 45k degrees from "away"


class View:
    def __init__(self, sprite, heading, length, width, stretch):
        angle = math.radians(45 * heading)
        self.sin, self.cos = math.sin(angle), math.cos(angle)
        self.longer = 1.0 if heading % 2 else stretch      # straight-on views are drawn longer
        self.sprite = sprite
        self.solid = sprite.rgba[..., 3] > 127
        rows, cols = np.nonzero(self.solid)
        if not len(rows):
            raise ValueError('a picture is empty')
        lowest = (length * self.longer * abs(self.cos) + width * abs(self.sin)) / 2 * math.sin(ELEVATION)
        self.x = (cols.min() + cols.max() + 1) / 2          # where the model's middle lands, in picture pixels
        self.y = rows.max() + 1 - lowest * sprite.zoom

    def project(self, points):
        """Picture coordinates of points, and how near the camera each is."""
        f, r, u = points[:, 0] * self.longer, points[:, 1], points[:, 2]
        across = f * self.sin + r * self.cos
        away = f * self.cos - r * self.sin
        down = -(away * math.sin(ELEVATION) + u * math.cos(ELEVATION))
        near = -away * math.cos(ELEVATION) + u * math.sin(ELEVATION)
        z = self.sprite.zoom
        return across * z + self.x, down * z + self.y, near

    def toward(self):
        c = math.cos(ELEVATION)
        return np.array((-self.cos * c / self.longer, self.sin * c, math.sin(ELEVATION)))

    def coverage(self, points):
        """How far inside the drawing each point lands, from 0 to 1, blended between pixels."""
        x, y, _ = self.project(points)
        h, w = self.solid.shape
        x, y = x - .5, y - .5
        x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
        total = np.zeros(len(points))
        for dx, dy in ((0, 0), (1, 0), (0, 1), (1, 1)):
            px, py = x0 + dx, y0 + dy
            weight = (1 - np.abs(x - px)) * (1 - np.abs(y - py))
            inside = (px >= 0) & (px < w) & (py >= 0) & (py < h)
            total[inside] += weight[inside] * self.solid[py[inside], px[inside]]
        return total


def _size(sprites):
    """Length, width and how much longer the straight-on views are, from the drawings' own widths."""
    widths = []
    for s in sprites:
        cols = np.nonzero((s.rgba[..., 3] > 127).any(axis=0))[0]
        widths.append((cols.max() - cols.min() + 1) / s.zoom if len(cols) else 0)
    width = (widths[0] + widths[4]) / 2                     # seen from behind and in front
    diagonal = sum(widths[1::2]) / 4
    length = max(width, diagonal * math.sqrt(2) - width)
    stretch = min(1.6, max(1.0, (widths[2] + widths[6]) / 2 / length))
    return length, width, stretch


def carve_wide(sprites, step=1.0):
    """For aircraft: wings make the widths say little about the length, so several ways the
    straight-on views may be drawn are tried and the one that agrees best is kept."""
    best = None
    for stretch in (1.0, 1.2, math.sqrt(2)):
        try:
            model = carve(sprites, step, spare=2.0, stretch=stretch)
        except ValueError:
            continue
        if best is None or model['agreement'] > best['agreement']:
            best = model
    if best is None:
        raise ValueError('nothing is left after carving')
    return best


def carve(sprites, step=1.0, spare=1.0, symmetric=True, stretch=None):
    """`sprites`: 8 pictures, or 4 or 2 that the game repeats. Returns a dict with the model."""
    given = len(sprites)
    sprites = [sprites[k % given] for k in range(8)]
    length, width, guess = _size(sprites)
    if stretch:                                             # the side views then give the length
        length = max(width / 2, length * guess / stretch)
        side = [np.nonzero((sprites[k].rgba[..., 3] > 127).any(axis=0))[0] for k in (2, 6)]
        length = sum((c.max() - c.min() + 1) / sprites[2].zoom for c in side) / 2 / stretch
    else:
        stretch = guess
    views = [View(s, k, length, width, stretch) for k, s in zip(ORDER, sprites)]
    tall = max(np.ptp(np.nonzero(v.solid)[0]) / v.sprite.zoom for v in views) + 4
    nf = int(math.ceil((length / 2 + 3) / step))
    nr = int(math.ceil((width / 2 + 2) / step))
    nu = int(math.ceil(tall / step))
    f, r = (np.arange(-nf, nf) + .5) * step, (np.arange(-nr, nr) + .5) * step
    u = (np.arange(nu) + .5) * step
    shape = (len(f), len(r), len(u))
    points = np.stack(np.meshgrid(f, r, u, indexing='ij'), -1).reshape(-1, 3)

    def solid_from(chosen, spare):
        score = sum(v.coverage(points) for v in chosen).reshape(shape)
        if symmetric:                                       # road and rail vehicles are alike left and right
            score = (score + score[:, ::-1, :]) / 2
        return score >= len(chosen) - spare

    reach = 2
    for _ in range(3):                                      # place each picture against the other seven
        for v in views:
            hull = points[solid_from([o for o in views if o is not v], spare + .25).reshape(-1)]
            if not len(hull):
                continue
            start = v.x, v.y
            best = None
            for dy in range(-reach, reach + 1):
                for dx in range(-reach, reach + 1):
                    v.x, v.y = start[0] + dx / 2, start[1] + dy / 2
                    agreement = _overlap(v, hull, step)
                    score = agreement - .002 * (abs(dx) + abs(dy))
                    if best is None or score > best[0]:
                        best = score, v.x, v.y
            v.x, v.y = best[1], best[2]

    solid = solid_from(views, spare)
    if not solid.any():
        raise ValueError('nothing is left after carving')
    solid = _largest(solid)
    low = np.nonzero(solid.any(axis=(0, 1)))[0].min()       # stand it on the ground
    agreement = [_overlap(v, points[solid.reshape(-1)], step) for v in views]
    faces = _paint(solid, points, views, step)
    origin = np.array((-nf * step, -nr * step, -low * step))
    return {'faces': faces, 'step': step, 'origin': origin, 'solid': solid, 'views': views,
            'agreement': sum(agreement) / 8,
            'size': [float((np.ptp(np.nonzero(solid)[i]) + 1) * step) for i in range(3)]}


def _overlap(view, points, step):
    """Shared area over joint area of the model's outline and the drawing's."""
    x, y, _ = view.project(points)
    h, w = view.solid.shape
    pad = 8
    mask = np.zeros((h + 2 * pad, w + 2 * pad), bool)
    half = step * view.sprite.zoom / 2
    for dx in (-half, 0, half):
        for dy in (-half, 0, half):
            px = np.clip((x + dx * .9).astype(int) + pad, 0, w + 2 * pad - 1)
            py = np.clip((y + dy * .9).astype(int) + pad, 0, h + 2 * pad - 1)
            mask[py, px] = True
    drawn = np.zeros_like(mask)
    drawn[pad:pad + h, pad:pad + w] = view.solid
    return (mask & drawn).sum() / max(1, (mask | drawn).sum())


def _largest(solid):
    """Drop crumbs: keep pieces of at least a twentieth of the biggest."""
    left = set(map(tuple, np.argwhere(solid)))
    pieces = []
    while left:
        piece = [left.pop()]
        for cell in piece:
            for n in NORMALS:
                near = (cell[0] + n[0], cell[1] + n[1], cell[2] + n[2])
                if near in left:
                    left.remove(near)
                    piece.append(near)
        pieces.append(piece)
    keep = np.zeros_like(solid)
    biggest = max(map(len, pieces))
    for piece in pieces:
        if len(piece) * 20 >= biggest:
            keep[tuple(np.array(piece).T)] = True
    return keep


def _paint(solid, points, views, step):
    """{(cell, direction): (r, g, b, palette entry)} for every face that shows."""
    cells = np.argwhere(solid)
    centres = points[np.ravel_multi_index(cells.T, solid.shape)]
    seen, colours = [], []
    for v in views:
        x, y, near = v.project(centres)
        h, w = v.solid.shape
        px = np.clip(np.floor(x).astype(int), 0, w - 1)
        py = np.clip(np.floor(y).astype(int), 0, h - 1)
        front = np.full((h, w), -1e9)
        np.maximum.at(front, (py, px), near)
        visible = (near >= front[py, px] - 1.6 * step) & v.solid[py, px]
        seen.append(visible)
        colours.append(np.concatenate([v.sprite.rgba[py, px, :3], v.sprite.index[py, px, None]], axis=1))
        v.inside = v.solid[py, px], colours[-1]
    towards = [v.toward() for v in views]
    padded = np.pad(solid, 1)
    faces = {}
    for d, normal in enumerate(NORMALS):
        beside = padded[cells[:, 0] + 1 + normal[0], cells[:, 1] + 1 + normal[1], cells[:, 2] + 1 + normal[2]]
        facing = [float(np.dot(normal, t / np.linalg.norm(t))) for t in towards]
        order = sorted(range(8), key=lambda k: (-facing[k], k % 2))
        for i in np.nonzero(~beside)[0]:
            cell = tuple(int(c) for c in cells[i])
            if normal[2] < 0:
                faces[cell, d] = (40, 40, 40, 0)
                continue
            pick = next((k for k in order if facing[k] > .05 and seen[k][i]), None)
            if pick is None:                                # hidden from all that face it
                pick = next((k for k in order if views[k].inside[0][i]), order[0])
            faces[cell, d] = tuple(int(c) for c in colours[pick][i])
    return faces
