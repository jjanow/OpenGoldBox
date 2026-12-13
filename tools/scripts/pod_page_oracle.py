#!/usr/bin/env python3
"""Pools of Darkness v1.10: the character page tpov_00aa:0041 (with :0ae5, :063d, :070c, :0791, tpov_00ec:1c22,
:0baa, :0b21, the stat recalculation tpov_00ec:0ebf, the movement :12e6 and the item names :0484 running) under unicorn.

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_page_oracle.py GAMEDIR [N] > pod_page.json

Each case: DS:9CEE = DS:9CF2 = a record (name, status, gender, race, class, alignment, age, levels and old levels,
experience, abilities, money, hit points, the damage dice, items some readied; no effects), DS:880C the mode, the
global area zero; then :0041. The text draws (root 047F:0354), the rectangle clears (root 0142:0217) and the screen
clear (0142:01C7) are logged in order; the record after is kept (the stat pass writes it). Output: JSON {"cases": [...]}.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U00AA = 0x23891
REC, ITEM = 0x1FE, 0x3F


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class PageOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        with open(find(gamedir, 'ITEMS'), 'rb') as f:
            items_table = f.read()[:0x800]
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        e.wb(e.ds(0x94D6), items_table)
        e.trap_start(0x47F, 0x354, self._draw)
        e.trap_start(0x142, 0x217, self._clear)
        e.trap_start(0x142, 0x1C7, self._cls)

    def _draw(self, e):
        off, seg = e.arg(0), e.arg(2)
        n = e.rb(seg * 16 + off, 1)[0]
        self.calls.append(['draw', e.arg(10) & 0xFF, e.arg(8) & 0xFF, e.arg(6) & 0xFF,
                           e.rb(seg * 16 + off + 1, n).hex()])
        e.pop_ret(12)

    def _clear(self, e):
        self.calls.append(['clear', e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(8)

    def _cls(self, e):
        self.calls.append(['cls'])
        e.pop_ret(0)

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.calls = []
        rec = e.alloc(REC)
        b = bytearray.fromhex(c['record'])
        items = [bytes.fromhex(x) for x in c['items']]
        ptrs = [e.alloc(ITEM + 1) for _ in items]
        for i, (p, it) in enumerate(zip(ptrs, items)):
            it = bytearray(it)
            nxt = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            struct.pack_into('<HH', it, 0x2A, nxt[1], nxt[0])
            e.wb(p[0] * 16, it)
        head = ptrs[0] if ptrs else (0, 0)
        struct.pack_into('<HH', b, 0x1A7, head[1], head[0])
        e.wb(rec[0] * 16, b)
        for a in (0x9CEE, 0x9CF2):
            e.set_dsptr(a, rec)
        g = e.alloc(0x400)
        e.set_dsptr(0x87F8, g)
        e.set_dsb(0x880C, c['mode'])
        e.call(U00AA + 0x0041, [])
        out = dict(c)
        out['calls'] = self.calls
        out['record_after'] = e.rb(rec[0] * 16, REC).hex()
        return out


def cases(n, seed=41):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = bytearray(REC)
        name = bytes(rng.randrange(0x41, 0x5B) for _ in range(rng.randrange(1, 15)))
        r[0] = len(name)
        r[1:1 + len(name)] = name
        r[0x1ED] = rng.choice([0, 0, 0, 1, 2, 3, 4, 5, 6, 7])
        r[0x166] = rng.choice([0, 1])
        r[0xAD] = rng.choice([5, 5, 0, 1, 2, 3, 4, 6])
        r[0xAE] = rng.randrange(0, 14)
        r[0x167] = rng.randrange(0, 9)
        struct.pack_into('<H', r, 0xB0, rng.choice([18, 25, 100, 250, 1000, rng.randrange(0x10000)]))
        cls = rng.sample(range(7), rng.choice([1, 1, 2, 3]))
        for k in cls:
            r[0x151 + k] = rng.choice([1, 5, 9, 13, 20, 29, 40])
        if rng.random() < 0.3:
            r[0x158 + rng.randrange(7)] = rng.choice([1, 5, 9, 12, 20])
        r[0x139] = rng.choice([0, 0, 5, 9])
        struct.pack_into('<I', r, 0x172, rng.choice([0, 1, 750000, 1500001, 9000000, rng.randrange(1 << 32)]))
        for a in range(6):
            p = rng.choice([3, 9, 12, 15, 17, 18, 18, 19, 25])
            r[0x10 + 2 * a] = p
            r[0x11 + 2 * a] = p if rng.random() < 0.8 else rng.choice([3, 9, 18, 19])
        r[0x1C] = rng.choice([0, 0, 1, 9, 10, 50, 99, 100])
        r[0x1D] = r[0x1C] if rng.random() < 0.8 else rng.choice([0, 100, 77])
        for k in range(3):
            struct.pack_into('<H', r, 0x14B + 2 * k, rng.choice([0, 0, 1, 200, 65535, rng.randrange(0x10000)]))
        r[0xB2] = rng.choice([1, 50, 89, 100, 255])
        r[0x1FC] = rng.choice([r[0xB2], r[0xB2], 0, 1, 40, 255])
        r[0x170] = rng.choice([50, 60, 70, 55, 65, 0, 80, 120])
        r[0xAC] = rng.choice([40, 50, 60, 0, 70])
        r[0x137] = rng.choice([6, 9, 12, 0, 24])
        r[0x16A] = rng.choice([1, 2, 0])
        r[0x16B] = rng.choice([4, 6, 8, 0])
        r[0x16C] = rng.choice([0, 1, 2, 0xFE, 0x80])
        r[0x16D] = rng.choice([0, 1, 2, 0xFE])
        nitems = rng.randrange(0, 5)
        items = []
        for _ in range(nitems):
            it = bytearray(rng.randrange(256) for _ in range(ITEM))
            it[0x2E] = rng.choice([1, 2, 3, 0x0F, 0x10, 0x30, 0x40, 0x1E, rng.randrange(0x80)])
            it[0x34] = rng.choice([0, 1, 1])
            it[0x39] = rng.choice([0, 0, 1, 2, 20])
            items.append(it.hex())
        out.append({'record': r.hex(), 'items': items, 'mode': rng.choice([0, 1, 1, 5, 2])})
    return out


def main(argv):
    gamedir = argv[1]
    n = int(argv[2]) if len(argv) > 2 else 600
    o = PageOracle(gamedir)
    json.dump({'cases': [o.run(c) for c in cases(n)]}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
