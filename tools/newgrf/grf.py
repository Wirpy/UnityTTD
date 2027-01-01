"""Reads a .grf file: its pseudo sprites (the rules) and its pictures.

Written from the published file format, checked against how OpenTTD behaves; no OpenTTD code is used.
Both container versions are read. A picture comes back as numpy arrays: its colours, which palette
entry each pixel is (0 where it has none), and where it sits relative to the thing it draws.
"""
import struct
import numpy as np

ZOOMS = {0: 1, 2: 2, 1: 4}      # the file's zoom number: pixels per normal-zoom pixel


class Sprite:
    def __init__(self, zoom, xoff, yoff, rgba, index):
        self.zoom, self.xoff, self.yoff, self.rgba, self.index = zoom, xoff, yoff, rgba, index


class Grf:
    def __init__(self, path, palette):
        """`palette` is the 256 x 3 array of the game's colours."""
        self.data = open(path, 'rb').read()
        self.palette = palette
        self.version = 2 if self.data[:10] == b'\0\0GRF\x82\r\n\x1a\n' else 1
        self.pictures = {}                  # id: [(zoom number, colour flags, offset)]
        self.entries = []                   # in file order: ('pseudo', bytes) or ('sprite', reference)
        self._read()

    def _read(self):
        d = self.data
        if self.version == 2:
            section = 14 + struct.unpack_from('<I', d, 10)[0]
            if d[14]:
                raise ValueError('compressed data section is not supported')
            self._index(section)
            pos = 15
        else:
            pos = 0
        head = 4 if self.version == 2 else 2
        first = True
        while pos + head <= len(d):
            size = struct.unpack_from('<I' if self.version == 2 else '<H', d, pos)[0]
            pos += head
            if not size:
                break
            kind = d[pos]
            pos += 1
            if kind == 0xFF:
                if not first:               # the first one only counts the sprites
                    self.entries.append(('pseudo', d[pos:pos + size]))
                pos += size
            elif self.version == 2 and kind == 0xFD:
                self.entries.append(('sprite', struct.unpack_from('<I', d, pos)[0]))
                pos += size
            else:                           # version 1 keeps the picture in line
                self.entries.append(('sprite', (pos - 1, kind)))
                pos += 7
                if kind & 2:
                    pos += size - 8
                else:
                    left = size - 8
                    while left > 0:
                        code = d[pos]
                        pos += 1
                        if code < 128:
                            n = code or 128
                            pos += n
                        else:
                            n = 32 - (code >> 3)
                            pos += 1
                        left -= n
            first = False

    def _index(self, pos):
        d = self.data
        while True:
            ident = struct.unpack_from('<I', d, pos)[0]
            if not ident:
                return
            length = struct.unpack_from('<I', d, pos + 4)[0]
            flags = d[pos + 8]
            if flags != 0xFF:               # 0xFF is a sound, not a picture
                self.pictures.setdefault(ident, []).append((d[pos + 9], flags, pos + 8, length))
            pos += 8 + length

    def sprite(self, reference, zoom=None):
        """The picture at `reference`, at the closest zoom the file has (or the one asked for)."""
        if reference is None:
            return None
        if self.version == 1:
            pos, kind = reference
            height = self.data[pos + 1]
            width, xoff, yoff = struct.unpack_from('<Hhh', self.data, pos + 2)
            size = struct.unpack_from('<H', self.data, pos - 2)[0]
            raw = self._unpack(pos + 8, width * height if kind & 2 else size - 8)
            return self._pixels(raw, kind, 4, width, height, 1, xoff, yoff, False)
        found = self.pictures.get(reference)
        if not found:
            return None
        def rank(p):
            scale = ZOOMS.get(p[0], 0)
            return (scale == zoom if zoom else bool(scale), scale, p[1] & 1)
        number, flags, pos, length = max(found, key=rank)
        if number not in ZOOMS:
            return None
        height, width, xoff, yoff = struct.unpack_from('<HHhh', self.data, pos + 2)
        start = pos + 10
        bpp = 3 * bool(flags & 1) + bool(flags & 2) + bool(flags & 4)
        size = width * height * bpp
        if flags & 8:
            size = struct.unpack_from('<I', self.data, start)[0]
            start += 4
        return self._pixels(self._unpack(start, size), flags, flags & 7, width, height, ZOOMS[number], xoff, yoff, True)

    def _unpack(self, pos, size):
        d, out = self.data, bytearray()
        while len(out) < size:
            code = d[pos]
            pos += 1
            if code < 128:
                n = code or 128
                out += d[pos:pos + n]
                pos += n
            else:
                back = (code & 7) << 8 | d[pos]
                pos += 1
                for _ in range(32 - (code >> 3)):
                    out.append(out[-back])
        return bytes(out)

    def _pixels(self, raw, flags, colour, width, height, zoom, xoff, yoff, second):
        rgb, alpha, mapped = bool(colour & 1), bool(colour & 2), bool(colour & 4)
        bpp = 3 * rgb + alpha + mapped
        raw = np.frombuffer(raw, np.uint8)
        if flags & 8:                       # rows with their see-through runs left out
            full = np.zeros((height, width, bpp), np.uint8)
            covered = np.zeros((height, width), bool)
            wide = second and len(raw) > 0xFFFF
            long_runs = second and width > 256
            for y in range(height):
                step = 4 if wide else 2
                at = int.from_bytes(raw[y * step:y * step + step].tobytes(), 'little')
                while True:
                    if long_runs:
                        word = int(raw[at]) | int(raw[at + 1]) << 8
                        last, n, skip = word >> 15, word & 0x7FFF, int(raw[at + 2]) | int(raw[at + 3]) << 8
                        at += 4
                    else:
                        last, n, skip = raw[at] >> 7, int(raw[at] & 127), int(raw[at + 1])
                        at += 2
                    full[y, skip:skip + n] = raw[at:at + n * bpp].reshape(n, bpp)
                    covered[y, skip:skip + n] = True
                    at += n * bpp
                    if last:
                        break
        else:
            full = raw[:width * height * bpp].reshape(height, width, bpp)
            covered = np.ones((height, width), bool)
        index = full[..., -1].copy() if mapped else np.zeros((height, width), np.uint8)
        rgba = np.zeros((height, width, 4), np.uint8)
        if rgb:
            rgba[..., :3] = full[..., :3]
            rgba[..., 3] = full[..., 3] if alpha else 255
            # a masked pixel takes its colour from the palette entry, as the game recolours it
            masked = index > 0
            rgba[masked, :3] = self.palette[index[masked]]
        else:
            rgba[..., :3] = self.palette[index]
            rgba[..., 3] = np.where(index > 0, 255, 0)
        rgba[~covered] = 0
        index[~covered] = 0
        return Sprite(zoom, xoff, yoff, rgba, index)
