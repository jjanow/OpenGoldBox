#!/usr/bin/env python3
"""The Dark Queen's own camp and item routines run under emulation, for DqkTownProgramTests (s236).

usage: dqk_town_oracle.py DQKFLAT.EXE ITEMS.DAT OUT.json [--cases N]

Slots left (0x44AD8), who casts what (0x5A311), the sort of the memorised spells (0x45314), Ready's answers (0x5E515) and the random
scroll (0x41D43). Needs dqk_emu.py beside it. Records are 0x230 bytes at the program's own offsets, zero but for the fields a routine reads.
"""
import json
import random
import struct
import sys

from dqk_emu import Dqk, lin

SIZE = 0x230


def drawn(em, n):
    """Random(n) as TurboPascalRandom draws it (a remainder, where dqk_emu.py multiplies)."""
    em.seed = (em.seed * 0x08088405 + 1) & 0xFFFFFFFF
    return (em.seed >> 16) % n if n else 0


def segments(em):
    """An overlay holds several code segments: a routine runs in the nearest one below it that the far calls name."""
    far, i = {0, lin(0x4C8B0) >> 4}, em.img.find(b'\x9a')
    while i >= 0:
        o, g = struct.unpack_from('<2H', em.img, i + 1)
        if g * 16 + o < len(em.img) and em.img[g * 16 + o] == 0x55:
            far.add(g)
        i = em.img.find(b'\x9a', i + 1)
    em.seg = lambda at: max(g for g in far if g * 16 <= lin(at) < g * 16 + 0x10000)


def main(argv):
    n = int(argv[argv.index('--cases') + 1]) if '--cases' in argv else 400
    em, r = Dqk(argv[0]), random.Random(236)
    em.random = lambda n: drawn(em, n)
    segments(em)
    table = em.alloc(0x1000)
    em.wb(table, open(argv[1], 'rb').read()[:0x800])
    em.set(0xAE3E, em.ptr(table))
    said = []
    em.trap(0x0B11C, lambda e: said.append((e.arg(0), e.arg(1))))
    em.trap(0x09FDC, lambda e: said.append('name'))
    handled = []
    em.trap(0x5E2A7, lambda e: handled.append(e.arg(2) & 0xFF))
    rec, item, count, other = em.alloc(SIZE), em.alloc(0x40), em.alloc(2), em.alloc(0x40)
    em.set(0xAD67, em.ptr(rec))
    out = {'slots': [], 'casts': [], 'sorts': [], 'ready': [], 'scrolls': []}

    def person():
        c = bytearray(SIZE)
        for k in range(7):
            c[0xA5 + k] = r.choice((0, 0, r.randrange(1, 16)))
        for k in (0x7B, 0x7D):
            c[k] = r.randrange(3, 20)
        c[0x58] = r.randrange(7)
        c[0x19B], c[0x19D] = r.randrange(8), r.randrange(4)
        for k in range(r.choice((0, 5, 30, 137))):
            c[0xCE + k] = r.choice((0, r.randrange(1, 141), r.randrange(1, 100), 0x80 | r.randrange(1, 120)))
        for k in range(27):
            c[0x167 + k] = r.randrange(8)
        return c

    for _ in range(n):
        c = person()
        em.wb(rec, c)
        cls, level = r.randrange(4), r.randrange(1, 10)
        if cls == 3 and c[0xA5] == 0:
            continue  # the program answers with an unset local
        left = em.call(0x44AD8, level, cls, count & 15, count >> 4) & 0xFF
        out['slots'].append({'rec': c.hex(), 'cls': cls, 'level': level, 'left': left if left < 0x80 else 0})
    for _ in range(n):
        c = person()
        if r.random() < 0.5:
            c[0x14] = 1
        em.wb(rec, c)
        spell, scroll, mode = r.randrange(1, 127), r.randrange(2), r.choice((2, 5))
        em.set(0xAE57, bytes((mode, 0)))
        out['casts'].append({'rec': c.hex(), 'spell': spell, 'scroll': scroll, 'mode': mode,
                             'can': em.call(0x5A311, rec & 15, rec >> 4, spell, scroll) & 0xFF})
    for _ in range(40):
        c = person()
        em.wb(rec, c)
        em.call(0x45314)
        out['sorts'].append({'before': c[0xCE:0x157].hex(), 'after': em.rb(rec + 0xCE, 0x89).hex()})
    for _ in range(n):
        c = person()
        c[0xBF], c[0xCA] = r.randrange(256), r.randrange(3)
        worn = [k for k in range(13) if r.random() < 0.15]
        for k in worn:
            c[0x0C + 4 * k:0x10 + 4 * k] = em.ptr(other)
        it = bytearray(0x3E)
        it[0x28] = r.choice((0x27, 0x27, 0x43, 0x43, 0x1E, 0x0C, 0x4A, r.randrange(1, 0x5A)))
        it[0x33], it[0x34], it[0x32] = r.choice((0, 0x10, 0x20)), r.choice((0, 0, 1)), r.choice((0, 0, 0, 1))
        it[0x38] = r.choice((0, 0x80))
        em.wb(rec, c)
        em.wb(item, it)
        em.set(0xAE57, bytes((2, 0)))
        said.clear()
        handled.clear()
        em.call(0x5E515, item & 15, item >> 4)
        text = ''
        if said:
            k = [s for s in said if s != 'name'][-1]
            raw = em.rb(k[1] * 16 + k[0] if k[1] else em.ds(k[0]), 40)
            text = 'slot' if 'name' in said else raw.split(b'\0')[0].decode('latin-1')
        out['ready'].append({'rec': c.hex(), 'worn': worn, 'type': it[0x28], 'robe': it[0x33], 'cursed': it[0x34], 'readied': it[0x32],
                             'magic': it[0x38], 'after': em.rb(item + 0x32, 1)[0], 'text': text, 'handler': handled[:]})
    for seed in range(1, 41):
        em.seed = seed * 7919
        em.call(0x41D43, item & 15, item >> 4)
        out['scrolls'].append({'seed': seed * 7919, 'template': em.rb(item, 17).hex()})
    json.dump(out, open(argv[2], 'w'), indent=0)
    print({k: len(v) for k, v in out.items()}, sorted({x['text'] for x in out['ready']}), 'casts', sum(x['can'] for x in out['casts']),
          'slots', sorted({x['left'] for x in out['slots']}))


if __name__ == '__main__':
    main(sys.argv[1:])
