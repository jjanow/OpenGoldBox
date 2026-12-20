#!/usr/bin/env python3
"""Champions of Krynn v1.2: Ready / unready tpov_00a8:1ea7 and its item handler tpov_00a8:1d96 under unicorn
(docs/re/cok-items.md section 1).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E cok_ready_oracle.py GAMEDIR [N] > cok_ready.json

Each case: DS:6096 = a 409-byte member record of random bytes with the fields Ready reads drawn from small pools
(hands 0x17B, the 13 equipment pointers 0x147 + 4k pointing at some of the case's items, the usability mask 0x11A,
computer-controlled 0x18B, race 0x5A, robe 0x5E); DS:4B49 the mode; then :1ea7(item). The ITEMS table is the game's
(the file past its two-byte header at DS:5886). Trapped and logged: the message print tpov_00e6:1827 (the text, the
"already using " prefix only), the naming tpov_00e6:0488 (the item named), the item effect tpov_00db:01a8, the
Strength recount tpov_00db:1743, the effect removal tpov_00db:01e9. Output: JSON {"cases": [...]}; nothing from the
game is stored beyond the six refusal words.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U00A8, U00DB, U00E6 = 0x26D6B, 0x33FAB, 0x365A6
REC, ITEM = 0x199, 0x3F
CUR, MODE, ITEMS_DS, FLAG = 0x6096, 0x4B49, 0x5886, 0x713C


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class ReadyOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        with open(find(gamedir, 'ITEMS'), 'rb') as f:
            self.items_table = f.read()[2:2 + 0x800]
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        e.wb(e.ds(ITEMS_DS), self.items_table)
        e.trap_ovr(U00E6 + 0x1827, self._box)
        e.trap_ovr(U00E6 + 0x0488, self._name)
        e.trap_ovr(U00DB + 0x01A8, self._effect)
        e.trap_ovr(U00DB + 0x1743, self._strength)
        e.trap_ovr(U00DB + 0x01E9, self._remove)

    def idx(self, off, seg):
        return self.ptrs.index((seg, off)) if (seg, off) in self.ptrs else -1

    def _box(self, e):
        off, seg = e.arg(0), e.arg(2)
        n = e.rb(seg * 16 + off, 1)[0]
        text = e.rb(seg * 16 + off + 1, n).decode('latin-1')
        self.calls.append(['box', text[:14] if text.startswith('already using ') else text])
        e.pop_ret(4)

    def _name(self, e):
        # four zero bytes on top, then the item (off, seg), then the record
        self.calls.append(['name', self.idx(e.arg(8), e.arg(10))])
        e.pop_ret(16)

    def _effect(self, e):
        # (id, var record, item far, removed): Pascal pushes the first parameter first (highest on the stack)
        self.calls.append(['effect', e.arg(10) & 0xFF, self.idx(e.arg(2), e.arg(4)), e.arg(0) & 0xFF,
                           e.dsb(FLAG)])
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
        e.set_dsb(FLAG, 0)
        rec = e.alloc(REC)
        b = bytearray.fromhex(c['record'])
        items = [bytes.fromhex(x) for x in c['items']]
        self.ptrs = [e.alloc(ITEM + 1) for _ in items]
        for p, it in zip(self.ptrs, items):
            e.wb(p[0] * 16, it)
        for k, j in enumerate(c['equipment']):
            p = self.ptrs[j] if j >= 0 else (0, 0)
            struct.pack_into('<HH', b, 0x147 + 4 * k, p[1], p[0])
        e.wb(rec[0] * 16, b)
        e.set_dsptr(CUR, rec)
        e.set_dsb(MODE, c['mode'])
        it = self.ptrs[c['pick']]
        e.call(U00A8 + 0x1EA7, [it[0], it[1]])
        out = dict(c)
        out['readied_after'] = [e.rb(p[0] * 16 + 0x34, 1)[0] for p in self.ptrs]
        out['record_after'] = e.rb(rec[0] * 16, REC).hex()
        out['calls'] = self.calls
        return out


def cases(n, seed=0x1EA7):
    rng = random.Random(seed)
    types = [0x27, 0x27, 0x43, 0x43, 0x1E, 0x0C, 0x49, 0x1C, 0x4A]
    out = []
    for _ in range(n):
        rec = bytearray(rng.randrange(256) for _ in range(REC))
        rec[0x17B] = rng.choice([0, 0, 1, 2, 3, rng.randrange(256)])
        rec[0x11A] = rng.choice([0xFF, 0x7F, 1, 2, 4, 8, 0x10, 0x20, 0x40, 0x80, 0, rng.randrange(256)])
        rec[0x18B] = rng.choice([0, 0, 1])
        rec[0x5A] = rng.choice([5, 5, 0, 1, 2, rng.randrange(256)])
        rec[0x5E] = rng.choice([0, 1, 1, 2, 2, 3, rng.randrange(256)])
        nitems = rng.randrange(1, 8)
        items = []
        for _ in range(nitems):
            it = bytearray(rng.randrange(256) for _ in range(ITEM))
            it[0x2E] = rng.choice(types + [rng.randrange(0x80), rng.randrange(0x80), rng.randrange(0x80)])
            it[0x34] = rng.choice([0, 0, 1])
            it[0x35] = rng.choice([0, 0x10, 0x20, 0x30, rng.randrange(256)])
            it[0x36] = rng.choice([0, 0, 1])
            it[0x3E] = rng.choice([0x80, 0x81, 0x82, 0x83, 0x85, 0x88, 0x89, 0x89, 0, 1, rng.randrange(256)])
            items.append(it.hex())
        eq = [rng.randrange(nitems) if rng.random() < 0.25 else -1 for _ in range(13)]
        out.append({'record': rec.hex(), 'items': items, 'equipment': eq, 'pick': rng.randrange(nitems),
                    'mode': rng.choice([0, 5, 5, 1])})
    # a sweep of every ITEMS row (types 0..0x7F), the picked item not readied
    for t in range(0x80):
        c = out[t]
        items = list(c['items'])
        it = bytearray.fromhex(items[c['pick']])
        it[0x2E], it[0x34] = t, 0
        items[c['pick']] = it.hex()
        out.append(dict(c, items=items))
    return out


def main(argv):
    o = ReadyOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 600
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00a8:1ea7', 'cases': [o.run(c) for c in cases(n)]}, sys.stdout,
              separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
