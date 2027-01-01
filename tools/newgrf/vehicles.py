"""The vehicles a .grf defines: their names, main figures and which pictures show them.

Reads actions 0 (properties), 1 (picture sets), 2 (which set to show), 3 (which vehicle uses
which) and 4 (names). It does not run the whole NewGRF language: parameter checks (actions 7, 9,
D) are ignored, so a later definition wins, and choices that depend on the running game are taken
as for a new vehicle standing on its own in an empty game.
"""
import struct
from grf import Grf

FEATURES = ('train', 'road', 'ship', 'aircraft')

# Bytes of each property, per feature: a number, 'e' for an extended byte, 'n' for a counted list of
# bytes, 'b' for a counted (word) list of words.
_common = {0x00: 2, 0x02: 1, 0x03: 1, 0x04: 1, 0x06: 1, 0x07: 1}


def _table(ones, twos='', fours='', **other):
    out = dict(_common)
    for size, text in ((1, ones), (2, twos), (4, fours)):
        out.update({int(k, 16): size for k in text.split()})
    out.update({int(k[1:], 16): v for k, v in other.items()})
    return out


SIZES = (
    _table('05 08 0D 12 13 14 15 16 17 18 19 1C 1E 1F 20 21 22 23 24 25 26 27 31', '09 0B 1B 28 29 2B 2E 2F 32',
           '0E 1D 2A 30', p1A='e', p2C='n', p2D='n', p33='b', p34='n'),
    _table('05 08 09 0E 0F 10 11 12 13 14 15 17 18 19 1A 1B 1C 21 23 28', '1D 1E 22 26 29',
           '0A 16 1F 27', p20='e', p24='n', p25='n', p2A='b'),
    _table('08 09 0A 0B 0C 0F 10 12 13 14 15 16 17 1C 22 24', '0D 18 19 1D 20 23 25',
           '11 1A 21', p1B='e', p1E='n', p1F='n', p26='b'),
    _table('08 09 0A 0B 0C 0D 0E 11 12 14 15 16 17 22', '0F 18 19 1C 1F 20 23', '13 1A 21', p1B='e', p1D='n', p1E='n',
           p24='b'),
)


class Reader:
    def __init__(self, data):
        self.data, self.at = data, 0

    def left(self):
        return len(self.data) - self.at

    def take(self, n):
        if n > self.left():
            raise EOFError
        self.at += n
        return self.data[self.at - n:self.at]

    def number(self, n):
        return int.from_bytes(self.take(n), 'little')

    def byte(self):
        return self.number(1)

    def word(self):
        return self.number(2)

    def ext(self):
        value = self.byte()
        return self.word() if value == 255 else value

    def text(self):
        end = self.data.find(0, self.at)
        raw = self.take((end if end >= 0 else len(self.data)) - self.at)
        self.at = min(self.at + 1, len(self.data))
        utf = raw.startswith(b'\xc3\x9e')
        text = raw[2 if utf else 0:].decode('utf-8' if utf else 'latin-1', 'replace')
        return ''.join(c for c in text if c.isprintable() and not '\ue000' <= c <= '\uf8ff').strip()


class Vehicle:
    def __init__(self, feature, ident):
        self.feature, self.id, self.props, self.name = feature, ident, {}, ''
        self.group = None               # the default picture choice
        self.cargo_groups = {}

    def stats(self):
        """The common figures, in km/h, hp, tonnes and years; only those the file gives."""
        p, out = self.props, {}
        kind = FEATURES[self.feature]
        intro = p.get({0: 0x2A, 1: 0x1F, 2: 0x1A, 3: 0x1A}[self.feature])
        if intro:
            out['introduced'] = int(intro / 365.2425)
        elif 0x00 in p:
            out['introduced'] = 1920 + int(p[0x00] / 365.25)
        if kind == 'train':
            speed, power, weight, cost, capacity = p.get(0x09), p.get(0x0B), p.get(0x16), p.get(0x17), p.get(0x14)
            if weight is not None:
                weight += 256 * p.get(0x24, 0)
            if 0x21 in p:
                out['length_of_8'] = 8 - p[0x21]
        elif kind == 'road':
            speed = p[0x15] * 2 if p.get(0x15) else p.get(0x08, 0) // 2 or None
            power = p[0x13] * 10 if p.get(0x13) else None
            weight = p[0x14] / 4 if p.get(0x14) else None
            cost, capacity = p.get(0x11), p.get(0x0F)
            out['tram'] = bool(p.get(0x1C, 0) & 1)
            if 0x23 in p:
                out['length_of_8'] = 8 - p[0x23]
        elif kind == 'ship':
            speed = p[0x23] // 2 if 0x23 in p else p.get(0x0B, 0) // 2 or None
            power = weight = None
            cost, capacity = p.get(0x0A), p.get(0x0D)
        else:
            speed = p[0x0C] * 128 // 10 if 0x0C in p else None
            power = weight = None
            cost, capacity = p.get(0x0B), p.get(0x0F)
        for key, value in (('speed_kmh', speed), ('power_hp', power), ('weight_t', weight),
                           ('cost_factor', cost or None), ('capacity', capacity)):
            if value is not None:
                out[key] = value
        return out

    def stacked(self):
        flags = self.props.get({0: 0x27, 1: 0x1C, 2: 0x17, 3: 0x17}[self.feature], 0)
        return bool(flags & 0x80)


class NewGrf:
    def __init__(self, path, palette):
        self.grf = Grf(path, palette)
        self.name, self.grfid, self.vehicles, self.unread = '', '', {}, 0
        self.palette = 'dos'
        sets = [{}, {}, {}, {}]                 # feature: {set number: [sprite references]}
        groups = [{}, {}, {}, {}]               # feature: {group id: group}
        entries = self.grf.entries
        for at, (kind, data) in enumerate(entries):
            if kind != 'pseudo' or len(data) < 2:       # one byte: a blank picture
                continue
            r = Reader(data)
            try:
                action = r.byte()
                if action == 0x00:
                    self._properties(r)
                elif action == 0x01:
                    self._sets(r, at, sets)
                elif action == 0x02:
                    self._group(r, sets, groups)
                elif action == 0x03:
                    self._assign(r, groups)
                elif action == 0x04:
                    self._names(r)
                elif action == 0x08 and r.byte():
                    self.grfid = r.take(4).hex().upper()
                    self.name = r.text()
                elif action == 0x14 and b'PALS\x01\x00W' in data:
                    self.palette = 'windows'
            except (EOFError, KeyError):
                self.unread += 1

    def vehicle(self, feature, ident):
        return self.vehicles.setdefault((feature, ident), Vehicle(feature, ident))

    def _properties(self, r):
        feature, count, ids, first = r.byte(), r.byte(), r.byte(), r.ext()
        if feature > 3:
            return
        for _ in range(count):
            prop = r.byte()
            size = SIZES[feature][prop]             # an unknown one: give up on this action
            for i in range(ids):
                if size == 'e':
                    value = r.ext()
                elif size == 'n':
                    value = r.take(r.byte())
                elif size == 'b':
                    value = r.take(2 * r.word())
                else:
                    value = r.number(size)
                self.vehicle(feature, first + i).props[prop] = value

    def _sets(self, r, at, sets):
        feature, count, first = r.byte(), r.byte(), 0
        if count == 0 and r.left() >= 3:
            first, count = r.ext(), r.ext()
        views = r.ext()
        if feature > 3:
            return
        following = [ref if kind == 'sprite' else None for kind, ref in self.grf.entries[at + 1:at + 1 + count * views]]
        for i in range(count):
            sets[feature][first + i] = following[i * views:(i + 1) * views]

    def _group(self, r, sets, groups):
        feature, ident, kind = r.byte(), r.byte(), r.byte()
        if feature > 3:
            return
        known = groups[feature]

        def result(word):
            if word & 0x8000:
                return ('value', word & 0x7FFF)
            return known.get(word)

        def set_of(word):
            if word & 0x8000:
                return ('value', word & 0x7FFF)
            return ('sprites', sets[feature][word]) if word in sets[feature] else None

        if kind in (0x80, 0x83, 0x84):
            if kind == 0x84:
                r.byte()
            r.byte(), r.byte()
            known[ident] = ('random', [result(r.word()) for _ in range(r.byte())])
        elif kind in (0x81, 0x82, 0x85, 0x86, 0x89, 0x8A):
            size = 1 << ((kind >> 2) & 3)
            steps = []
            while True:
                operation = r.byte() if steps else 0
                variable = r.byte()
                parameter = sub = None
                if variable == 0x7E:
                    sub = known.get(r.byte())
                elif 0x60 <= variable < 0x80:
                    parameter = r.byte()
                shift = r.byte()
                mask = r.number(size)
                add, divide, how = 0, 1, shift >> 6
                if how:
                    add, divide = r.number(size), r.number(size) or 1
                steps.append((operation, variable, parameter, sub, shift & 31, mask, how, add, divide))
                if not shift & 32:
                    break
            ranges = []
            for _ in range(r.byte()):
                word = r.word()
                target = ('computed',) if word == 0x7FFE else result(word)
                ranges.append((target, r.number(size), r.number(size)))
            word = r.word()
            default = ('computed',) if word == 0x7FFE or not ranges else result(word)
            known[ident] = ('switch', size, steps, ranges, default)
        elif kind < 0x80:
            loading = r.byte()
            full = [set_of(r.word()) for _ in range(kind)]
            moving = [set_of(r.word()) for _ in range(loading)]
            known[ident] = ('real', full or moving)

    def _assign(self, r, groups):
        feature, count = r.byte(), r.byte()
        if feature > 3 or count & 0x80:         # wagon overrides change looks behind some engines only
            return
        idents = [r.ext() for _ in range(count)]
        cargo = [(r.byte(), groups[feature].get(r.word())) for _ in range(r.byte())]
        default = groups[feature].get(r.word())
        for ident in idents:
            vehicle = self.vehicle(feature, ident)
            vehicle.group = default
            vehicle.cargo_groups = dict(cargo)

    def _names(self, r):
        feature, language, count = r.byte(), r.byte(), r.byte()
        if feature > 3 or language & 0x80 or (language & 0x7F) not in (0x7F, 0x01):
            return
        first = r.ext()
        for i in range(count):
            self.vehicle(feature, first + i).name = r.text()


def _signed(value, size):
    top = 1 << (8 * size - 1)
    return (value & (top - 1)) - (value & top)


def _run(steps, size, variables, registers):
    """The value a switch works out."""
    mask_all = (1 << (8 * size)) - 1
    total = 0
    for operation, variable, parameter, sub, shift, mask, how, add, divide in steps:
        if variable == 0x1A:
            value = 0xFFFFFFFF
        elif variable == 0x7D:
            value = registers.get(parameter, 0)
        elif variable == 0x7E:
            value = _walk(sub, variables, registers, 0, set())[0] or 0
        else:
            value = variables.get(variable, 0)
        value = (value >> shift) & mask
        if how:
            value = _signed((value + add) & mask_all, size)
            value = (int(value / _signed(divide, size)) if how == 1 else value % divide) & mask_all
        a, b, sa, sb = total, value & mask_all, _signed(total, size), _signed(value & mask_all, size)
        if operation == 0x0E:                   # store
            registers[b] = sa
            continue
        if operation == 0x10:                   # keep for later: nothing to keep here
            continue
        total = (
            a + b if operation == 0 else a - b if operation == 1 else
            min(sa, sb) if operation == 2 else max(sa, sb) if operation == 3 else
            min(a, b) if operation == 4 else max(a, b) if operation == 5 else
            (int(sa / sb) if b else a) if operation == 6 else (sa - sb * int(sa / sb) if b else a) if operation == 7 else
            (a // b if b else a) if operation == 8 else (a % b if b else a) if operation == 9 else
            a * b if operation == 0x0A else a & b if operation == 0x0B else a | b if operation == 0x0C else
            a ^ b if operation == 0x0D else b if operation == 0x0F else
            (a >> (b & 31)) | (a << (8 * size - (b & 31))) if operation == 0x11 else
            (1 if sa == sb else 0 if sa < sb else 2) if operation == 0x12 else
            (1 if a == b else 0 if a < b else 2) if operation == 0x13 else
            a << (b & 31) if operation == 0x14 else a >> (b & 31) if operation == 0x15 else sa >> (b & 31)
        ) & mask_all
    return total, total


def _walk(group, variables, registers, depth, seen):
    """Follow a choice to (value, picture set); either may be None."""
    if group is None or depth > 64 or id(group) in seen:
        return None, None
    seen.add(id(group))                     # a dead end is not tried twice
    kind = group[0]
    if kind == 'value':
        return group[1], None
    if kind == 'sprites':
        return None, group[1]
    if kind == 'computed':
        return None, None
    if kind == 'random':
        options = group[1]
    elif kind == 'real':
        options = group[1][-1:]                 # the fullest load
    else:
        _, size, steps, ranges, default = group
        value = _run(steps, size, variables, registers)[0]
        chosen = next((t for t, low, high in ranges if low <= value <= high), default)
        if chosen == ('computed',):
            return value, None
        options = [chosen, default] + [t for t, _, _ in ranges]
    first = (None, None)
    for option in options:
        value, sprites = _walk(option, variables, registers, depth + 1, seen)
        if sprites:
            return value, sprites
        if first == (None, None):
            first = (value, sprites)
    return first


def _ask(group, variables):
    """The answer to a question the game asks: only the branch actually taken counts."""
    registers = {}
    for _ in range(64):
        if group is None or group[0] in ('sprites', 'computed'):
            return None
        if group[0] == 'value':
            return group[1]
        if group[0] in ('random', 'real'):
            group = group[1][0] if group[1] else None
            continue
        _, size, steps, ranges, default = group
        value = _run(steps, size, variables, registers)[0]
        group = next((t for t, low, high in ranges if low <= value <= high), default)
        if group == ('computed',):
            return value
    return None


def trailers(vehicle):
    """The ids of the parts an articulated vehicle pulls behind its front one."""
    mask = vehicle.props.get({0: 0x1E, 1: 0x17}.get(vehicle.feature), 0)
    out = []
    if not mask & 0x10:                         # it never asks for more parts
        return out
    for part in range(1, 8):
        # 0x0C = 0x16: "what is the next part?", 0x10: which one
        value = _ask(vehicle.group, {0x0C: 0x16, 0x10: part})
        if value is None or value & 0xFF == 0xFF and value in (0xFF, 0x7FFF):
            break
        out.append(value & 0x3FFF)              # the top bit turns a part back to front
    return out


def picture_layers(vehicle):
    """The picture sets that draw a vehicle, bottom first: one, or several for a stacked one."""
    groups = [vehicle.group] + list(vehicle.cargo_groups.values())
    layers = []
    for layer in range(8):
        registers = {}
        # 0x0C: which question is being asked (0: the picture); 0x10: which layer
        variables = {0x10: layer << 8, 0x09: 0, 0x02: 0}
        sprites = None
        for group in groups:
            sprites = _walk(group, variables, registers, 0, set())[1]
            if sprites:
                break
        if sprites:
            layers.append(sprites)
        if not (vehicle.stacked() and registers.get(0x100, 0) < 0):
            break
    return layers
