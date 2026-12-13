#!/usr/bin/env python3
"""Pools of Darkness v1.10: Ready / unready tpov_00aa:1845 and its item handler tpov_00aa:1675 under unicorn.

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_ready_oracle.py GAMEDIR [N] > pod_ready.json

Each case: DS:9CEE = a member record (hands 0x1DF, class mask 0x17B, computer-controlled 0x1F0, levels 0x139 /
0x151.. / 0x158.., the memorised spells 0x1E..0xAA, the fifth-level slots 0x193) whose item list +0x1A7 holds the case's
items and whose 13 equipment pointers 0x1AB + 4k point at some of them; DS:880C the mode; then :1845(item). The ITEMS
table is the game's (DS:94D6). Trapped and logged: the message print tpov_00ec:1aac (the text), the naming
tpov_00ec:0484 (the item named), the item effect tpov_00e2:00bd, the Strength recount tpov_00e2:186e, the effect
removal tpov_00e2:0104. tpov_0102:1276 runs. Output: JSON {"cases": [...]}; nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U00AA, U00E2, U00EC = 0x23891, 0x31810, 0x33E9E
REC, ITEM = 0x1FE, 0x3F


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class ReadyOracle:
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
        e.trap_ovr(U00EC + 0x1AAC, self._box)
        e.trap_ovr(U00EC + 0x0484, self._name)
        e.trap_ovr(U00E2 + 0x00BD, self._effect)
        e.trap_ovr(U00E2 + 0x186E, self._strength)
        e.trap_ovr(U00E2 + 0x0104, self._remove)

    def idx(self, off, seg):
        return self.ptrs.index((seg, off)) if (seg, off) in self.ptrs else -1

    def _box(self, e):
        off, seg = e.arg(0), e.arg(2)
        n = e.rb(seg * 16 + off, 1)[0]
        text = e.rb(seg * 16 + off + 1, n).decode('latin-1')
        # "already using " + the named item's name (its Pascal string at +0, which the naming routine fills): kept as
        # the prefix only (no game text in the fixture beyond the four refusal words)
        self.calls.append(['box', text[:14] if text.startswith('already using ') else text])
        e.pop_ret(4)

    def _name(self, e):
        # (record far, item far, four bytes): the item is the far pointer pushed second
        self.calls.append(['name', self.idx(e.arg(8), e.arg(10))])
        e.pop_ret(16)

    def _effect(self, e):
        # (id, var record, item far, removed): pushed first = highest
        self.calls.append(['effect', e.arg(10) & 0xFF, self.idx(e.arg(2), e.arg(4)), e.arg(0) & 0xFF])
        e.pop_ret(12)

    def _strength(self, e):
        self.calls.append(['strength', e.arg(0) & 0xFF])
        e.pop_ret(6)

    def _remove(self, e):
        self.calls.append(['remove', e.arg(4) & 0xFF])
        e.pop_ret(10)

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.calls = []
        rec = e.alloc(REC)
        b = bytearray.fromhex(c['record'])
        items = [bytes.fromhex(x) for x in c['items']]
        self.ptrs = [e.alloc(ITEM + 1) for _ in items]
        for i, (p, it) in enumerate(zip(self.ptrs, items)):
            it = bytearray(it)
            nxt = self.ptrs[i + 1] if i + 1 < len(self.ptrs) else (0, 0)
            struct.pack_into('<HH', it, 0x2A, nxt[1], nxt[0])
            e.wb(p[0] * 16, it)
        head = self.ptrs[0] if self.ptrs else (0, 0)
        struct.pack_into('<HH', b, 0x1A7, head[1], head[0])
        for k, j in enumerate(c['equipment']):
            p = self.ptrs[j] if j >= 0 else (0, 0)
            struct.pack_into('<HH', b, 0x1AB + 4 * k, p[1], p[0])
        e.wb(rec[0] * 16, b)
        e.set_dsptr(0x9CEE, rec)
        e.set_dsb(0x880C, c['mode'])
        it = self.ptrs[c['pick']]
        e.call(U00AA + 0x1845, [it[0], it[1]])
        out = dict(c)
        out['record_after'] = e.rb(rec[0] * 16, REC).hex()
        out['readied_after'] = [e.rb(p[0] * 16 + 0x34, 1)[0] for p in self.ptrs]
        out['ae80'] = e.dsb(0xAE80)
        e.set_dsb(0xAE80, 0)
        out['calls'] = self.calls
        return out


def cases(n, table, spells_mu5, seed=1845):
    rng = random.Random(seed)
    out = []
    for i in range(n):
        rec = bytearray(REC)
        rec[0x1DF] = rng.choice([0, 0, 1, 2, 3, rng.randrange(256)])
        rec[0x17B] = rng.choice([0xFF, 0x7F, 1, 2, 4, 8, 0x10, 0x20, 0x40, 0x80, 0, rng.randrange(256)])
        rec[0x1F0] = rng.choice([0, 0, 1])
        rec[0xAD] = rng.choice([5, 5, 0, 2])
        rec[0x139] = rng.choice([0, 0, 1, 5, 20])
        for k in range(7):
            rec[0x151 + k] = rng.choice([0, 0, 1, 5, 9, 15, 29, 30, 40, rng.randrange(256)])
            rec[0x158 + k] = rng.choice([0, 0, 3, 12, 35, rng.randrange(256)])
        rec[0x193] = rng.choice([0, 1, 2, 3, 0x80, 0x81, rng.randrange(256)])
        for k in range(0x8D):
            r = rng.random()
            rec[0x1E + k] = 0 if r < 0.5 else rng.choice(spells_mu5) if r < 0.8 else rng.randrange(256)
        nitems = rng.randrange(1, 8)
        items = []
        for _ in range(nitems):
            it = bytearray(rng.randrange(256) for _ in range(ITEM))
            it[0x2E] = rng.choice([0x1E, 0x0C, 0x4A, rng.randrange(0x80), rng.randrange(256)])
            it[0x34] = rng.choice([0, 0, 1])
            it[0x36] = rng.choice([0, 0, 1])
            it[0x3E] = rng.choice([0x80, 0x81, 0x83, 0x85, 0x89, 0x82, 0, 1, rng.randrange(256)])
            items.append(it.hex())
        eq = [rng.randrange(nitems) if rng.random() < 0.25 else -1 for _ in range(13)]
        out.append({'record': rec.hex(), 'items': items, 'equipment': eq, 'pick': rng.randrange(nitems),
                    'mode': rng.choice([0, 5, 5, 1, 8])})
    return out


def main(argv):
    gamedir = argv[1]
    n = int(argv[2]) if len(argv) > 2 else 800
    o = ReadyOracle(gamedir)
    sp = o.e.rb(o.e.ds(0x651A), 0x1000)
    mu5 = [s for s in range(1, 256) if sp[s * 16] == 2 and sp[s * 16 + 1] == 5] or [1]
    json.dump({'cases': [o.run(c) for c in cases(n, o.items_table, mu5)]}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
