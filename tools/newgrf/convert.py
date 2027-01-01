#!/usr/bin/env python3
"""Turns the vehicles of a NewGRF into 3D models. See README.md beside this file.

    python3 convert.py set.grf --out DIR [--list] [--pick ids or names] [--count 10]
"""
import argparse, glob, json, os, re, tarfile, tempfile
import numpy as np
from PIL import Image
import glb
from carve import TILE, carve, carve_wide
from sheet import sheet
from vehicles import FEATURES, NewGrf, picture_layers, trailers

HERE = os.path.dirname(os.path.abspath(__file__))


def palette(name):
    """The game's 256 colours. NewGRFs are drawn with the "DOS" set unless they say "Windows"."""
    colours = Image.open(os.path.join(HERE, f'{name}_palette.png')).getpalette()
    return np.array(colours, np.uint8).reshape(256, 3)


def open_grf(path, folder):
    """A .grf, or the .tar the game downloads them as; returns the .grf and the licence's first lines."""
    if path.endswith('.tar'):
        with tarfile.open(path) as tar:
            tar.extractall(folder, filter='data')
        path = next(iter(glob.glob(os.path.join(folder, '**/*.grf'), recursive=True)))
    notes = glob.glob(os.path.join(os.path.dirname(path) or '.', 'license*'))
    licence = ''
    if notes:
        head = open(notes[0], errors='replace').read(400)
        licence = ' '.join(head.split())[:120]
    return path, licence


def layered(grf, layers):
    """The 8 pictures of a vehicle, with stacked layers laid on each other."""
    out = []
    for view in range(len(layers[0])):
        parts = [grf.sprite(layer[view % len(layer)]) for layer in layers if layer]
        parts = [p for p in parts if p is not None and p.rgba[..., 3].any()]
        if not parts:
            return None
        zoom = max(p.zoom for p in parts)
        parts = [p for p in parts if p.zoom == zoom]
        left, top = min(p.xoff for p in parts), min(p.yoff for p in parts)
        w = max(p.xoff + p.rgba.shape[1] for p in parts) - left
        h = max(p.yoff + p.rgba.shape[0] for p in parts) - top
        rgba, index = np.zeros((h, w, 4), np.uint8), np.zeros((h, w), np.uint8)
        for p in parts:
            y, x = p.yoff - top, p.xoff - left
            where = p.rgba[..., 3] > 127
            rgba[y:y + p.rgba.shape[0], x:x + p.rgba.shape[1]][where] = p.rgba[where]
            index[y:y + p.rgba.shape[0], x:x + p.rgba.shape[1]][where] = p.index[where]
        out.append(type(parts[0])(zoom, left, top, rgba, index))
    return out


def build(newgrf, vehicle):
    """(model, pictures) of one vehicle or trailer; (None, None) for one that is not drawn."""
    layers = picture_layers(vehicle)
    sprites = layers and layered(newgrf.grf, layers)
    if not sprites or max(s.rgba.shape[0] for s in sprites) < 3 * sprites[0].zoom:
        return None, None
    step = 1 / min(2, sprites[0].zoom)
    if vehicle.feature == 3:
        model = carve_wide(sprites, step)
    else:
        model = carve(sprites, step, symmetric=vehicle.feature < 2)
    model['length_of_8'] = vehicle.stats().get('length_of_8', 8)
    return model, sprites


def couple(parts):
    """Puts each trailer behind the part in front of it: the game's lengths are sixteenths of a tile."""
    behind = 0.0
    for front, part in zip(parts, parts[1:]):
        behind += (front['length_of_8'] + part['length_of_8']) / 2 * TILE / 16
        part['origin'] = part['origin'] - (behind, 0, 0)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('grf')
    ap.add_argument('--out', default='newgrf-models')
    ap.add_argument('--list', action='store_true', help='only list the vehicles')
    ap.add_argument('--pick', nargs='*', help='numbers or parts of names; default: spread over the set')
    ap.add_argument('--count', type=int, default=10)
    ap.add_argument('--all', action='store_true')
    args = ap.parse_args()

    with tempfile.TemporaryDirectory() as folder:
        path, licence = open_grf(args.grf, folder)
        newgrf = NewGrf(path, palette('dos'))
        if newgrf.palette == 'windows':
            newgrf = NewGrf(path, palette('windows'))
        found = [v for _, v in sorted(newgrf.vehicles.items()) if v.group]
        print(f'{newgrf.name}: {len(found)} vehicles with pictures, {newgrf.unread} rules not read')
        if args.list:
            for v in found:
                print(f'{FEATURES[v.feature]:8} {v.id:6}  {v.name}  {v.stats()}')
            return
        if args.pick:
            chosen = []
            for want in args.pick:
                match = [v for v in found if (str(v.id) == want if want.isdigit() else want.lower() in v.name.lower())]
                if not match:
                    print(f'no vehicle matches {want!r}')
                chosen += match[:1]
        else:
            chosen = found if args.all else found[::max(1, len(found) // args.count)][:args.count]

        os.makedirs(args.out, exist_ok=True)
        rows, listing, skipped = [], [], []
        for v in chosen:
            label = v.name or f'{FEATURES[v.feature]} {v.id}'
            try:
                model, sprites = build(newgrf, v)
                if model is None:
                    raise ValueError('no picture found')
                model['parts'] = [model] + [m for m in (build(newgrf, newgrf.vehicles[v.feature, i])[0]
                                                        for i in trailers(v) if (v.feature, i) in newgrf.vehicles) if m]
            except (ValueError, IndexError) as e:
                skipped.append((label, str(e)))
                print(f'skipped {label}: {e}')
                continue
            couple(model['parts'])
            stem = f'{v.id:05d}-' + (re.sub(r'[^a-z0-9]+', '-', label.lower()).strip('-') or 'vehicle')
            triangles = glb.write(os.path.join(args.out, stem + '.glb'), model['parts'], label)
            listing.append({'file': stem + '.glb', 'kind': FEATURES[v.feature], 'id': v.id, 'name': v.name,
                            **v.stats(), 'parts': len(model['parts']), 'triangles': triangles, 'outline_match': round(float(model['agreement']), 2)})
            rows.append((f'{label}   ({triangles} triangles, outline match {model["agreement"]:.0%})', sprites, model))
            print(f'{label}: {triangles} triangles, outline match {model["agreement"]:.0%}')

        with open(os.path.join(args.out, 'vehicles.json'), 'w') as f:
            json.dump({'set': newgrf.name, 'grfid': newgrf.grfid, 'licence': licence,
                       'note': 'Made from the pictures of this set, so its licence covers these files too.',
                       'vehicles': listing, 'skipped': skipped}, f, indent=1)
        if rows:
            sheet(os.path.join(args.out, 'sheet.jpg'), rows, f'{newgrf.name}: sprites and the models made from them')


if __name__ == '__main__':
    main()
