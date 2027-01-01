"""Writes a carved model as a .glb file, which Blender, Unity (with a glTF importer) and web
viewers open. Colours are on the corners; company colours are materials of their own, so a game can
repaint them. Axes: y up, z forward, one unit is one OpenTTD tile.
"""
import json, struct
import numpy as np
from carve import NORMALS, TILE

# palette entries the game repaints for the owner
MATERIALS = ('paint', 'company colour', 'second company colour')


def material_of(index):
    return 1 if 198 <= index <= 205 else 2 if 80 <= index <= 87 else 0


def quads(model):
    """Faces of one direction and colour in a plane, joined into as few rectangles as can be."""
    planes = {}
    for (cell, d), colour in model['faces'].items():
        axis = d // 2
        u, v = (a for a in range(3) if a != axis)
        planes.setdefault((d, cell[axis]), {})[cell[u], cell[v]] = colour
    for (d, level), cells in planes.items():
        axis = d // 2
        u, v = (a for a in range(3) if a != axis)
        done = set()
        for start in sorted(cells):
            if start in done:
                continue
            colour, wide, high = cells[start], 1, 1
            def free(a, b):
                return cells.get((a, b)) == colour and (a, b) not in done
            while free(start[0] + wide, start[1]):
                wide += 1
            while all(free(start[0] + i, start[1] + high) for i in range(wide)):
                high += 1
            done.update((start[0] + i, start[1] + j) for i in range(wide) for j in range(high))
            corners = []
            for i, j in ((0, 0), (wide, 0), (wide, high), (0, high)):
                p = [0.0, 0.0, 0.0]
                p[axis] = level + (1 if NORMALS[d][axis] > 0 else 0)
                p[u], p[v] = start[0] + i, start[1] + j
                corners.append(p)
            yield d, colour, corners


def _place(f, r, u):
    return -r, u, f


def _linear(channel):
    c = channel / 255
    return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4


def write(path, models, name):
    parts = {}
    for model, (d, colour, corners) in ((m, q) for m in models for q in quads(m)):
        part = parts.setdefault(material_of(colour[3]), ([], [], [], []))
        positions, normals, colours, indices = part
        at = len(positions)
        placed = [_place(*((model['origin'] + np.array(c) * model['step']) / TILE)) for c in corners]
        normal = _place(*NORMALS[d])
        edge = np.cross(np.subtract(placed[1], placed[0]), np.subtract(placed[2], placed[0]))
        if np.dot(edge, normal) < 0:                        # glTF's front faces go anticlockwise
            placed.reverse()
        positions += placed
        normals += [normal] * 4
        colours += [[_linear(c) for c in colour[:3]] + [1.0]] * 4
        indices += [at, at + 1, at + 2, at, at + 2, at + 3]

    blob, views, accessors, primitives, materials = bytearray(), [], [], [], []

    def add(values, kind, component, target, bounds=False):
        data = np.array(values, np.float32 if component == 5126 else np.uint32)
        views.append({'buffer': 0, 'byteOffset': len(blob), 'byteLength': data.nbytes, 'target': target})
        blob.extend(data.tobytes())
        entry = {'bufferView': len(views) - 1, 'componentType': component, 'count': len(data), 'type': kind}
        if bounds:
            entry['min'], entry['max'] = data.min(axis=0).tolist(), data.max(axis=0).tolist()
        accessors.append(entry)
        return len(accessors) - 1

    for number, (positions, normals, colours, indices) in sorted(parts.items()):
        materials.append({'name': MATERIALS[number],
                          'pbrMetallicRoughness': {'metallicFactor': 0, 'roughnessFactor': .9}})
        primitives.append({'material': len(materials) - 1,
                           'attributes': {'POSITION': add(positions, 'VEC3', 5126, 34962, True),
                                          'NORMAL': add(normals, 'VEC3', 5126, 34962),
                                          'COLOR_0': add(colours, 'VEC4', 5126, 34962)},
                           'indices': add(indices, 'SCALAR', 5125, 34963)})
    doc = {'asset': {'version': '2.0', 'generator': 'UnityTTD tools/newgrf'}, 'scene': 0,
           'scenes': [{'nodes': [0]}], 'nodes': [{'mesh': 0, 'name': name}], 'meshes': [{'primitives': primitives}],
           'materials': materials, 'accessors': accessors, 'bufferViews': views,
           'buffers': [{'byteLength': len(blob)}]}
    text = json.dumps(doc).encode()
    text += b' ' * (-len(text) % 4)
    with open(path, 'wb') as f:
        f.write(struct.pack('<4sII', b'glTF', 2, 28 + len(text) + len(blob)))
        f.write(struct.pack('<I4s', len(text), b'JSON') + text)
        f.write(struct.pack('<I4s', len(blob), b'BIN\0') + bytes(blob))
    return sum(len(p[3]) for p in parts.values()) // 3
