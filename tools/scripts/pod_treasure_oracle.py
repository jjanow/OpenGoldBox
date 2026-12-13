#!/usr/bin/env python3
"""Pools of Darkness v1.10: the random treasure item tpov_0055:1abe under unicorn.

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_treasure_oracle.py GAMEDIR [N] > pod_treasure.json

Each case calls tpov_0055:1abe(template) on a 17-byte buffer filled with 0xEE; the dice tpov_00e2:1374 answers the
case's rolls in order (logged as (sides, count)). Output: JSON {"classes": the casting-class byte DS:651A + 16·id for
id 0..255 as the routine reads it, "cases": [...]} (docs/re/pod-town.md section 10).
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U0055, U00E2 = 0x65EB, 0x31810
MAKE, DICE = U0055 + 0x1ABE, U00E2 + 0x1374


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class TreasureOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        e.trap_ovr(DICE, self._dice)

    def classes(self):
        return [self.e.dsb((0x651A + 16 * s) & 0xFFFF) for s in range(256)]

    def _dice(self, e):
        n, s = e.arg(2) & 0xFF, e.arg(0) & 0xFF
        self.calls.append([s, n])
        e.pop_ret(4, self.rolls.pop(0))

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.calls, self.rolls = [], list(c['rolls'])
        buf = e.alloc(32)
        e.wb(buf[0] * 16, b'\xee' * 32)
        e.call(MAKE, [buf[0], buf[1]])
        out = dict(c)
        out['template'] = e.rb(buf[0] * 16, 17).hex()
        out['after'] = e.rb(buf[0] * 16 + 17, 15).hex()
        out['used'] = len(c['rolls']) - len(self.rolls)
        out['rolls'] = c['rolls'][:out['used']]  # only the rolls the routine drew
        out['dice'] = self.calls
        out['b16d'] = e.dsb(0xB16D)
        return out


def main(argv):
    gamedir = argv[1]
    n = int(argv[2]) if len(argv) > 2 else 300
    o = TreasureOracle(gamedir)
    rng = random.Random(17651)
    cases = [{'rolls': [rng.randrange(1, 127) for _ in range(400)]} for _ in range(n)]
    json.dump({'classes': o.classes(), 'cases': [o.run(c) for c in cases]}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
