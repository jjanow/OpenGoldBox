#!/usr/bin/env python3
"""Where The Dark Queen's other releases have what the importer reads from v1.1's DQK.EXE (src/GoldBox.Data/Dqk/DqkRelease.Maps.cs).

usage: dqk_release_map.py V11/DQK.EXE V11MODULE/text/en.json OTHER/DQK.EXE > map.txt

Instructions (the readers in DqkProgram.cs and DqkTextCatalog.cs) are found by the bytes around them; a line named by its place in the data
segment by the instruction or the far pointer that names it; a table by its reader. Prints the runs "v1.1 offset:shift" (hex:decimal), a shift
good to the next offset, "x" = not in that release, and every message whose words differ, to read through.
"""
import json
import os
import re
import struct
import sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../src/GoldBox.Data/Dqk/')
HEADER, NAMES, DATA = 0x2400, 0x4CF2F, 0x63A20
TABLES = [(0x028C, 0x1CB3), (0x25C7, 0x27EF), (0x27FF, 0x3407), (0x3F55, 0x41C1), (0x5A6A, 0x5AF9), (0x5D0B, 0x5DB4), (0x5DB4, 0x5DDE),
          (0x6189, 0x631B), (0x6359, 0x6524), (0x9134, 0x915C)]
# Read by hand (by the size of the program): routines too different for the search, and the German list of lines one slot further on.
HAND_CODE = {448564: {0x523BA: -852}, 449402: {0x23081: 1023, 0x4515F: 221, 0x523BA: 76}}
HAND_LINES = {449402: range(0x3ACA, 0x3AE2, 4)}
NAMED = {0x25C7: 0x4CF2F, 0x3F55: 0xA1D3}  # tables of pointers: by their readers, the rest by their bytes


def main(argv):
    a, b = open(argv[0], 'rb').read(), open(argv[2], 'rb').read()

    def word(x, at):
        return struct.unpack_from('<H', x, at)[0]

    def text(x, data, at):
        return x[data + at:x.index(0, data + at)].decode('latin-1')

    def source(name):
        return open(ROOT + name, encoding='utf-8').read()

    catalog, program = source('DqkTextCatalog.cs'), source('DqkProgram.cs')
    messages = {k: int(v, 16) for k, v in re.findall(r'\["([\w.]+)"\] = new\(0x([0-9A-F]+)', catalog)}
    names = [int(v, 16) for v in re.findall(r'new\((?:\w+\.)?\w+Key, 0x([0-9A-F]+)|new\("EffectLabel', catalog) if v] + [0x45D16]
    readers = [int(v, 16) for v in re.findall(r'\] = 0x([0-9A-F]+)', program) + re.findall(r'\(0x([0-9A-F]{5}), 0x', program)]
    places = {int(v, 16) for v in re.findall(r'= \(0x([0-9A-F]+)', source('DqkTextCatalog.Effects.cs'))}
    for key in json.load(open(argv[1]))['strings']:
        if m := re.search(r'dqk:([0-9A-Fa-f]{4})', key):
            places.add(int(m[1], 16))

    def find(at, guess, span, side):
        """The two best shifts of the instruction at `at`: (equal bytes around it, shift)."""
        win, got = a[at - side:at + side], []
        for d in range(guess - span, guess + span):
            o = at - side + d
            if o < 0 or o + 2 * side > len(b) or b[at + d] != a[at] or a[at] != 0xB8 and b[at + d + 1] != a[at + 1]:
                continue
            got.append((sum(map(int.__eq__, win, b[o:o + 2 * side])), d))
        return sorted(got, reverse=True)[:2]

    def tidy(shifts):
        out, last = [], None
        for at in sorted(shifts):
            if shifts[at] != last:
                last = shifts[at]
                out.append('%X:%s' % (at, 'x' if last is None else last))
        return ' '.join(out)

    code, last = {}, 0
    for at in sorted(set(messages.values()) | set(names) | set(readers)):
        got = find(at, last, 3000, 40)
        near = [d for q, d in got if q >= got[0][0] - 1]
        d = last if last in near else near[0] if near else None
        code[at] = d if got and got[0][0] >= 42 else None
        last = d if code[at] is not None else last
    code.update(HAND_CODE.get(len(b), {}))
    table = word(b, NAMES + code[NAMES] + 2)
    data = next(d for d in range(DATA - 2000, DATA + 2000)
                if len({word(b, d + table + 4 * i + 2) for i in range(1, 137)}) == 1 and word(b, d + table + 6) > 0x1000)
    segment = word(a, DATA + 0x25C7 + 6)

    def passed(x, base, at):
        return word(x, at + 1) if x[at] == 0xB8 else word(x, base + word(x, at + 2)) if x[at:at + 2] == b'\xff\x36' else None

    for at in messages.values():  # two alike routines: the words decide
        words = text(a, DATA, passed(a, DATA, at)).encode('latin-1')
        if code[at] is not None and (o := b.find(b'\0' + words + b'\0', data) + 1) and o - data != passed(b, data, at + code[at]):
            hits = [m.start() - at for m in re.finditer(re.escape(struct.pack('<BH', 0xB8, o - data)), b[:data])]
            hits = [d for d in hits if abs(d - code[at]) < 600]
            if len(hits) == 1 and a[at] == 0xB8:
                code[at] = hits[0]

    tables = {}
    for s, e in TABLES:
        want = a[DATA + s:DATA + e]
        if s in NAMED:
            tables[s] = word(b, NAMED[s] + code[NAMED[s]] + 2) - word(a, NAMED[s] + 2)
        else:
            tables[s] = next((d for d in sorted(range(-700, 700), key=abs) if b[data + s + d:data + e + d] == want), None)

    known = sorted(k for k in code if code[k] is not None)
    lines = {}
    slots = sorted((word(a, r + 2), word(b, r + code[r] + 2) - word(a, r + 2)) for r in names + list(NAMED.values()))
    for p in sorted(places):
        got = []
        for m in re.finditer(re.escape(b'\x1e\xb8' + struct.pack('<H', p)), a[:DATA]):
            at = m.start() + 1
            guess = code[max((k for k in known if k <= at), default=known[0])]
            hit = find(at, guess, 400, 30)
            if hit and hit[0][0] >= 36 and (len(hit) < 2 or hit[0][0] - hit[1][0] >= 4 or hit[0][1] == guess):
                got.append(word(b, at + hit[0][1] + 1))
        if not got and (q := a.find(struct.pack('<2H', p, segment), DATA) - DATA) >= 0:
            shift = min(slots, key=lambda t: min(abs(q - t[0]), abs(q - t[0] - 200)))[1]
            got.append(word(b, data + q + shift - (4 if q in HAND_LINES.get(len(b), ()) else 0)))
        near = next((lines[k] for k in reversed(sorted(lines)) if lines[k] is not None), 0)
        lines[p] = min((o - p for o in set(got)), key=lambda d: abs(d - near), default=None)

    print('size %d data 0x%X' % (len(b), data))
    print('code ', tidy(code))
    print('lines', tidy(lines))
    print('tables', ' '.join('%X-%X:%s' % (s, e, tables[s]) for s, e in TABLES))
    for k, at in sorted(messages.items(), key=lambda m: m[1]):
        old = text(a, DATA, passed(a, DATA, at))
        o = None if code[at] is None else passed(b, data, at + code[at])
        if (new := None if o is None else text(b, data, o)) != old:
            print(k, '%X' % at, repr(old), '|', repr(new))
    for p, d in lines.items():
        if (new := None if d is None else text(b, data, p + d)) != text(a, DATA, p):
            print('line %X' % p, repr(text(a, DATA, p)), '|', repr(new))


main(sys.argv[1:])
