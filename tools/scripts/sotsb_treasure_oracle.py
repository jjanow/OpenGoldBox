#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: TREASURE's random items, tpov_0050:1e3d (the type roll) and the maker
tpov_013c:10f2, run by the program itself (por_emu.py, unicorn), for GoldBox.Core's SotsbTreasureProgramTests
(docs/re/sotsb-town.md §3 "Random treasure").

Usage (run with ``python3 -P -E``; needs unicorn 2.x; inputs are untrusted data):
    sotsb_treasure_oracle.py GAMEDIR OUT.json [N]

Each case: a RandSeed (DS:599C) and the eight operands (seven coin words and the item byte 0x80 + n, n = 0..12, or 255).
Trapped: the operand load tpov_007d:0000 and the operand values tpov_007d:0138 (the case's), the item naming
tpov_0151:0438 (display only), GetMem / FreeMem (the emulator's arena). Run as they are: the dice tpov_0145:11c6, the
plus roll tpov_013c:10b0, the maker and the row copy. Out: the treasure list DS:87C8 from its head (each 67-byte record,
its link +0x2A..+0x2D zeroed), the coin pool DS:87AC (seven dwords) and RandSeed after.
The output goes in tests/fixtures-private/sotsb/program-v1.30 (private: the program's tables are in the records).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

ITEM = 0x43
ROOT, LOAD, VALUE, NAMING = 0x2A48, 0x9073, 0x91AB, 0x38589   # tpov_0050:1e3d, tpov_007d:0000 / :0138, tpov_0151:0438
GETMEM, FREEMEM = 0xC8F9, 0xC911
SEED, POOL, TREASURE = 0x599C, 0x87AC, 0x87C8


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_start(0, FREEMEM, Emu.ret(6))
        e.trap_ovr(LOAD, Emu.ret(2))
        e.trap_ovr(VALUE, self._value)
        e.trap_ovr(NAMING, Emu.ret(16))

    def _getmem(self, em):
        p = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, p[0])
        em.pop_ret(2, p[1])

    def _value(self, em):
        k = em.arg(0) & 0xFF
        em.pop_ret(2, self.case['operands'][k - 1])

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.case = c
        e.set_dsw(SEED, c['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, c['seed'] >> 16)
        e.set_dsptr(TREASURE, (0, 0))
        e.set_dsptr(0x7D38, (0, 0))
        e.call(ROOT)
        items = []
        p = e.dsptr(TREASURE)
        while p != (0, 0) and len(items) < 64:
            b = bytearray(e.rb(p[0] * 16 + p[1], ITEM))
            nxt = struct.unpack_from('<HH', b, 0x2A)
            b[0x2A:0x2E] = bytes(4)
            items.append(b.hex())
            p = (nxt[1], nxt[0])
        pool = [e.dsw(POOL + 4 * i) | e.dsw(POOL + 4 * i + 2) << 16 for i in range(7)]
        return dict(c, items=items, pool=pool, seedAfter=e.dsw(SEED) | e.dsw(SEED + 2) << 16)


def cases(n, seed=16001):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        item = rng.choice([0x80 + rng.randrange(13)] * 9 + [0xFF])
        out.append({'seed': rng.randrange(1 << 32),
                    'operands': [rng.choice([0, 0, rng.randrange(300)]) for _ in range(7)] + [item]})
    return out


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    n = int(sys.argv[3]) if len(sys.argv) > 3 else 600
    o = Oracle(gamedir)
    res = [o.run(c) for c in cases(n)]
    with open(out, 'w') as f:
        json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routines': ['tpov_0050:1e3d', 'tpov_013c:10f2'],
                   'cases': res}, f, separators=(',', ':'))


if __name__ == '__main__':
    main()
