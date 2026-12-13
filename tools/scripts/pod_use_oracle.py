#!/usr/bin/env python3
"""Pools of Darkness v1.10: the item use tpov_00aa:1e0a under unicorn.

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_use_oracle.py GAMEDIR [N] > pod_use.json

Each case: DS:9CEE = a record (race 0xAD, levels 0x151.. / 0x158.. / 0x139 for tpov_0102:1276, which runs;
computer-controlled 0x1F0), DS:880C the mode, an item (+0x39 count, +0x3C charges, +0x3D power, +0x3E kind), the
caller's done byte; then :1e0a(item, var done). Trapped and logged (stub addresses): the scroll test 00BB:003E (the
case's answer), the spell list :30f3 (the case's spell), 00EC:00E8, the message 00EC:0084, the name 00EC:002A, the
draw 047F:0354, 047F:0D1A, 00EC:0089, the cast 00BB:0039 (the case's done), the dice 00E2:004D (the case's roll),
00EC:00CA (the case's answer), the scroll spend 00BB:0043, the removal 00EC:0075. Output: JSON {"cases": [...]}.
"""
import json
import os
import random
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


class UseOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        t = e.trap_start
        t(0xBB, 0x3E, self._scroll)
        e.trap_ovr(U00AA + 0x30F3, self._pick)
        t(0xEC, 0xE8, self._log('redraw', 0))
        t(0xEC, 0x84, self._msg)
        t(0xEC, 0x2A, self._name)
        t(0x47F, 0x354, self._draw)
        t(0x47F, 0xD1A, self._log('d1a', 0))
        t(0xEC, 0x89, self._log('89', 0))
        t(0xBB, 0x39, self._cast)
        t(0xE2, 0x4D, self._dice)
        t(0xEC, 0xCA, self._after)
        t(0xBB, 0x43, self._spend)
        t(0xEC, 0x75, self._log('remove', 8))

    def _log(self, name, n):
        def f(e):
            self.calls.append([name])
            e.pop_ret(n)
        return f

    def _scroll(self, e):
        self.calls.append(['scroll'])
        e.pop_ret(4, self.c['scroll'])

    def _pick(self, e):
        self.calls.append(['pick', e.arg(10) & 0xFF, e.arg(8) & 0xFF, e.dsw(0xAB3A) == self.item[1]])
        e.pop_ret(12, self.c['pick'])

    def _msg(self, e):
        self.calls.append(['msg', e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(12)

    def _name(self, e):
        self.calls.append(['name', e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(16)

    def _draw(self, e):
        self.calls.append(['draw', e.arg(10) & 0xFF, e.arg(8) & 0xFF, e.arg(6) & 0xFF, e.arg(4) & 0xFF])
        e.pop_ret(12)

    def _cast(self, e):
        # pushed: spell, ai, 0, var done (segment, offset): the spell is the highest word
        self.calls.append(['cast', e.arg(8) & 0xFF, e.arg(6) & 0xFF, e.arg(4) & 0xFF])
        off, seg = e.arg(0), e.arg(2)
        e.wb(seg * 16 + off, [self.c['cast']])
        e.pop_ret(10)

    def _dice(self, e):
        self.calls.append(['dice', e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(4, self.c['roll'])

    def _after(self, e):
        self.calls.append(['after'])
        e.pop_ret(4, self.c['after'])

    def _spend(self, e):
        self.calls.append(['spend', e.arg(0) & 0xFF])
        e.pop_ret(10)

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.c, self.calls = c, []
        rec = e.alloc(REC)
        e.wb(rec[0] * 16, bytes.fromhex(c['record']))
        e.set_dsptr(0x9CEE, rec)
        e.set_dsb(0x880C, c['mode'])
        self.item = it = e.alloc(ITEM + 1)
        e.wb(it[0] * 16, bytes.fromhex(c['item']))
        done = e.alloc(2)
        e.wb(done[0] * 16, [c['done']])
        e.call(U00AA + 0x1E0A, [it[0], it[1], done[0], done[1]])
        out = dict(c)
        out['done_after'] = e.rb(done[0] * 16, 1)[0]
        out['item_after'] = e.rb(it[0] * 16, ITEM).hex()
        out['ae61'] = e.dsb(0xAE61)
        out['calls'] = self.calls
        return out


def cases(n, seed=7690):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = bytearray(REC)
        r[0xAD] = rng.choice([5, 0, 2])
        r[0x139] = rng.choice([0, 0, 5])
        for k in range(7):
            r[0x151 + k] = rng.choice([0, 0, 0, 1, 9, 10, 11, 15])
            r[0x158 + k] = rng.choice([0, 0, 0, 12])
        r[0x1F0] = rng.choice([0, 0, 1])
        it = bytearray(rng.randrange(256) for _ in range(ITEM))
        it[0x39] = rng.choice([0, 0, 1, 2, 5])
        it[0x3C] = rng.choice([0, 0, 1, 1, 2, 7])
        it[0x3D] = rng.choice([0, 0, 0x11, 0x85, 0x80, rng.randrange(256)])
        it[0x3E] = rng.choice([0, 1, 0x7F, 0x80, 0x81, rng.randrange(256)])
        out.append({'record': r.hex(), 'item': it.hex(), 'mode': rng.choice([1, 2, 5, 5, 3]),
                    'scroll': rng.choice([0, 0, 1]), 'pick': rng.choice([0, 3, 0x11, 0x2A, rng.randrange(256)]),
                    'cast': rng.choice([0, 1, 1]), 'roll': rng.randrange(1, 101), 'after': rng.choice([0, 1]),
                    'done': rng.choice([0, 0, 0, 1])})
    return out


def main(argv):
    gamedir = argv[1]
    n = int(argv[2]) if len(argv) > 2 else 800
    o = UseOracle(gamedir)
    json.dump({'cases': [o.run(c) for c in cases(n)]}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
