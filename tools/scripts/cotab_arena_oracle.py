#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the fight's arena builders run by the program itself (por_emu.py, unicorn) on
generated maps and area kinds, for GoldBox.Core's CotabArenaProgramTests (docs/re/cotab-fight.md "The arena").

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_arena_oracle.py GAMEDIR OUT.json [N]

Each case is one of:
- dungeon: tpov_005d:08cd (OVR 0xDFEE) on a made-up 16x16 map (four planes, pointer DS:7220; walls, barriers and the
  event plane's bit 0x40 chosen to reach every branch), the party's square DS:7229 / 722A (edges and off-map rows
  included), the running script DS:8B78 (0, 10 or another);
- wild: tpov_005d:0fc8 (OVR 0xE6E9) with the area kind at offset 0x342 of the region DS:4FB2 points to (0..31).
The arena (0x4E9 bytes, pointer DS:6EAC) starts zeroed; RandSeed (DS:47F0) is random. Out: the 1250 arena cells and
RandSeed after. The maps are made up here; the output goes in tests/fixtures-private/cotab.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

DUNGEON, WILD = 0xDFEE, 0xE6E9
ARENA_PTR, MAP_PTR, REGION0 = 0x6EAC, 0x7220, 0x4FB2
SEED = 0x47F0
CELLS = 50 * 25


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def planes(rng):
    walls = rng.choice([0.2, 0.5, 0.8])
    p = bytearray(0x400)
    for i in range(0x200):
        hi = rng.randrange(1, 16) if rng.random() < walls else 0
        lo = rng.randrange(1, 16) if rng.random() < walls else 0
        p[i] = hi << 4 | lo
    marks = rng.choice([0.0, 0.5, 1.0])
    for i in range(0x100):
        p[0x200 + i] = (rng.randrange(256) & 0xBF) | (0x40 if rng.random() < marks else 0)
        p[0x300 + i] = rng.choice([0x00, 0x55, 0xFF, rng.randrange(256)])
    return bytes(p)


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 400
    with open(find(gamedir, 'START.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    rng = random.Random(0xA4E1)
    cases = []
    for n in range(count):
        kind = 'dungeon' if n % 3 else 'wild'
        e.reset_heap()
        aseg, aoff = e.alloc(0x4E9)
        e.set_dsptr(ARENA_PTR, (aseg, aoff))
        seed = rng.randrange(2 ** 32)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        case = {'kind': kind, 'seed': seed}
        if kind == 'dungeon':
            mp = planes(rng)
            mseg, moff = e.alloc(0x400)
            e.wb(mseg * 16 + moff, mp)
            e.set_dsptr(MAP_PTR, (mseg, moff))
            x = rng.choice([0, 15, rng.randrange(16), rng.randrange(16)])
            y = rng.choice([0, 15, rng.randrange(16), rng.randrange(16)])
            script = rng.choice([0, 10, rng.randrange(1, 60), rng.randrange(1, 60)])
            e.set_dsb(0x7229, x)
            e.set_dsb(0x722A, y)
            e.set_dsw(0x8B78, script)
            case.update({'planes': mp.hex(), 'x': x, 'y': y, 'script': script})
            e.call(DUNGEON)
        else:
            area = rng.randrange(32)
            rseg, roff = e.alloc(0x800)
            e.wb(rseg * 16 + roff + 0x342, bytes([area]))
            e.set_dsptr(REGION0, (rseg, roff))
            case['area'] = area
            e.call(WILD)
        case['arena'] = e.rb(aseg * 16 + aoff + 7, CELLS).hex()
        case['seedAfter'] = e.dsw(SEED) | e.dsw(SEED + 2) << 16
        cases.append(case)
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, indent=0)
    print('%d cases (%d dungeon, %d wild)' % (len(cases), sum(c['kind'] == 'dungeon' for c in cases),
                                              sum(c['kind'] == 'wild' for c in cases)))


if __name__ == '__main__':
    main()
