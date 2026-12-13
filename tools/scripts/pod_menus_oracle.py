#!/usr/bin/env python3
"""Pools of Darkness v1.10: the entries of the View menu tpov_00aa:0c9d and of the Items page tpov_00aa:1067 under
unicorn (with the Lay / Cure tests :3249 / :32af, tpov_0102:0c12 and the effect lookup tpov_00ec:27c1 running).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_menus_oracle.py GAMEDIR [N] > pod_menus.json

Each case: DS:9CEE = DS:82DE = a record (money words 0x14B.., memorised spells 0x1E.., NPC byte 0x147, 0x1EE, status
0x1ED, class 0xAE, paladin level 0x15B, cures 0xAF, item count 0x1A6, an effect list +0x143 that may hold 0x6D, the
combat record +0x1E7 whose byte 2 is the case's), 0..3 items, DS:880C the mode, the global bytes 1 and 0x13
(DS:87F8). The entry adds (stub 0108:002A) are logged; the menus answer Exit (0108:0034 → 7, 0108:003E → 9); the page
:0041, the names, the drawing and the other screen calls are trapped. Output: JSON {"cases": [...]}.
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


class MenusOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        with open(find(gamedir, 'ITEMS'), 'rb') as f:
            self.items_table = f.read()[:0x800]
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        e.wb(e.ds(0x94D6), self.items_table)
        t = e.trap_start
        t(0x108, 0x2A, self._add)
        t(0x108, 0x34, lambda e: e.pop_ret(10, 7))
        t(0x108, 0x3E, lambda e: e.pop_ret(28, 9))
        e.trap_ovr(U00AA + 0x0041, lambda e: e.pop_ret(0))
        for seg, off, n in ((0xEC, 0x2A, 16), (0x47F, 0x354, 12), (0x142, 0x1EF, 0), (0xEC, 0x8E, 10), (0xEC, 0x4D, 4), (0x135, 0x39, 0),
                            (0xEC, 0xDE, 0), (0x825, 0x1A7F, 8)):
            t(seg, off, (lambda n: lambda e: e.pop_ret(n))(n))

    def _add(self, e):
        self.adds.append(e.arg(4) & 0xFF)
        e.pop_ret(6)

    def run(self, c):
        e = self.e
        e.reset_heap()
        out = dict(c)
        for kind, entry in (('view', 0x0C9D), ('items', 0x1067)):
            self.adds = []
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
            eff = (0, 0)
            if c['effect'] is not None:
                eff = e.alloc(16)
                e.wb(eff[0] * 16, bytes([c['effect'], 0, 0, 0, 0, 0, 0, 0, 0]))
            struct.pack_into('<HH', b, 0x143, eff[1], eff[0])
            cr = e.alloc(16)
            e.wb(cr[0] * 16, bytes([0, 0, c['fight'], 0]))
            struct.pack_into('<HH', b, 0x1E7, cr[1], cr[0])
            e.wb(rec[0] * 16, b)
            e.set_dsptr(0x9CEE, rec)
            e.set_dsptr(0x82DE, rec)
            g = e.alloc(0x400)
            e.wb(g[0] * 16, bytes(0x400))
            e.wb(g[0] * 16 + 1, [c['g1']])
            e.wb(g[0] * 16 + 0x13, [c['g13']])
            e.set_dsptr(0x87F8, g)
            e.set_dsb(0x880C, c['mode'])
            e.set_dsb(0xAAE6, 0)
            e.set_dsb(0xA7DD, 0)
            done = e.alloc(2)
            e.call(U00AA + entry, [done[0], done[1]])
            out[kind + '_entries'] = self.adds
        return out


def cases(n, seed=3229):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = bytearray(REC)
        for k in range(3):
            struct.pack_into('<H', r, 0x14B + 2 * k, rng.choice([0, 0, 1, 500]))
        if rng.random() < 0.4:
            r[0x1E + rng.randrange(0x8D)] = rng.choice([0x80, 0x81, 5, 0x7F])
        r[0x147] = rng.choice([0, 0x7F, 0x80, 0xB3, 0xFF])
        r[0x1EE] = rng.choice([0, 1])
        r[0x1ED] = rng.choice([0, 0, 1, 2])
        r[0xAE] = rng.choice([3, 3, 0, 2, 4])
        r[0xAD] = rng.choice([5, 1])
        r[0x15B] = rng.choice([0, 0, 5])
        r[0x151 + 2] = rng.choice([0, 9])
        r[0x139] = rng.choice([0, 3, 12])
        r[0xAF] = rng.choice([0, 1, 2])
        nitems = rng.choice([1, 1, 2, 3]) if rng.random() < 0.9 else 0
        # a count above 0 with no list loops forever in the program (it skips the recount): not a real record
        r[0x1A6] = rng.choice([nitems, 15, 16, 17]) if nitems else 0
        items = [bytes(rng.randrange(256) for _ in range(ITEM)).hex() for _ in range(nitems)]
        out.append({'record': r.hex(), 'items': items, 'mode': rng.choice([1, 2, 3, 4, 5, 10, 6]),
                    'effect': rng.choice([None, None, 0x6D, 0x10]), 'fight': rng.choice([0, 1]),
                    'g1': rng.choice([0, 0, 1]), 'g13': rng.choice([0, 0, 1, 2])})
    return out


def main(argv):
    gamedir = argv[1]
    n = int(argv[2]) if len(argv) > 2 else 600
    o = MenusOracle(gamedir)
    json.dump({'cases': [o.run(c) for c in cases(n)]}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
