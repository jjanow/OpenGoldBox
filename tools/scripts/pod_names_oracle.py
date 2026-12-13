#!/usr/bin/env python3
"""Pools of Darkness v1.10: the item name routine tpov_00ec:0484 under unicorn.

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_names_oracle.py GAMEDIR [N] > pod_names.json

Each case: an item (+0x2E..+0x31 type and words, +0x32 / +0x33 the bonuses, +0x34 readied, +0x35 hidden bits,
+0x36 cursed, +0x39 count), a party of 0..4 records on DS:9CF2 linked by +0x1E3 whose effect lookup tpov_00ec:27c1
(trapped) answers effect 5 for the case's members, the readied-column and draw flags; then :0484(record, item, y, x,
column, draw). The words are the game's (DS:333F). Output: the name built in the item (+0, a Pascal string) as its
bytes in hex, the lookups made and the draw call. JSON {"cases": [...]}; game words appear only inside the private
fixture.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U00EC = 0x33E9E
REC, ITEM = 0x1FE, 0x3F


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class NamesOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        e.trap_ovr(U00EC + 0x27C1, self._find)
        e.trap_start(0x47F, 0x354, self._draw)

    def _find(self, e):
        # (record far, id, var node far): pushed first = highest
        seg, idx = e.arg(8), None
        idx = self.recs.index(seg) if seg in self.recs else -1
        self.calls.append(['find', idx, e.arg(4) & 0xFF])
        e.pop_ret(10, 1 if idx in self.detect else 0)

    def _draw(self, e):
        self.calls.append(['draw', e.arg(10) & 0xFF, e.arg(8) & 0xFF, e.arg(6) & 0xFF, e.arg(4) & 0xFF])
        e.pop_ret(12)

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.calls, self.detect = [], set(c['detect'])
        ptrs = [e.alloc(REC) for _ in range(c['party'])]
        self.recs = [p[0] for p in ptrs]
        for i, p in enumerate(ptrs):
            nxt = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            e.wb(p[0] * 16 + 0x1E3, struct.pack('<HH', nxt[1], nxt[0]))
        e.set_dsptr(0x9CF2, ptrs[0] if ptrs else (0, 0))
        it = e.alloc(ITEM + 1)
        e.wb(it[0] * 16, bytes.fromhex(c['item']))
        rec = ptrs[0] if ptrs else e.alloc(REC)
        e.call(U00EC + 0x0484, [rec[0], rec[1], it[0], it[1], c['y'], c['x'], c['column'], c['draw']])
        b = e.rb(it[0] * 16, 0x29)
        out = dict(c)
        out['name'] = b[1:1 + b[0]].hex()
        out['calls'] = self.calls
        return out


def cases(n, seed=484):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        it = bytearray(rng.randrange(256) for _ in range(ITEM))
        it[0x2E] = rng.choice([0x1E, 5, 7, 0x0C, 0x37, 0x49, 0x1C, 0x56, rng.randrange(0x80), rng.randrange(256)])
        for k in (0x2F, 0x30, 0x31):
            it[k] = rng.choice([0, 0, rng.randrange(1, 0x100), rng.randrange(1, 0x100), 0x5D])
        it[0x32] = rng.choice([0, 0, 1, 3, 0xFF, 0x80, rng.randrange(256)])
        it[0x33] = rng.choice([0, 0, 1, 0xFE, rng.randrange(256)])
        it[0x34] = rng.choice([0, 1])
        it[0x35] = rng.choice([0, 0, 1, 2, 4, 3, 5, 6, 7, rng.randrange(256)])
        it[0x36] = rng.choice([0, 0, 0, 1])
        it[0x39] = rng.choice([0, 0, 1, 2, 3, 10, 99, 100, 255, rng.randrange(256)])
        party = rng.randrange(0, 5)
        detect = [i for i in range(party) if rng.random() < 0.2]
        out.append({'item': it.hex(), 'party': party, 'detect': detect, 'column': rng.choice([0, 0, 1]),
                    'draw': rng.choice([0, 0, 1]), 'x': rng.randrange(40), 'y': rng.randrange(25)})
    return out


def main(argv):
    gamedir = argv[1]
    n = int(argv[2]) if len(argv) > 2 else 1000
    o = NamesOracle(gamedir)
    json.dump({'cases': [o.run(c) for c in cases(n)]}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
