#!/usr/bin/env python3
"""Champions of Krynn v1.2: the fight's arena builders run by the program itself (por_emu.py, unicorn) on generated
maps, for GoldBox.Core's CokArenaProgramTests (docs/re/cok-combat.md "The arena"; Curse's: cotab_arena_oracle.py).

Usage (run with ``python3 -P``; needs unicorn 2.x; inputs are untrusted data):
    cok_arena_oracle.py GAMEDIR OUT.json [N]

Each case is one of:
- dungeon: tpov_005e:08cd (OVR 0xEA67) on a made-up 16x16 map (four planes, pointer DS:6D7C; walls, barriers and the
  event plane's bit 0x40 chosen to reach every branch), the party's square DS:6D85 / 6D86 (edges and off-map rows
  included), the current ECL block DS:8846 (0, 0x50, 10 or another; the map readers tpov_010b:0573 / :06a2 / :07a5
  read an off-map square as 0 for blocks 0 and 0x50, else wrap);
- wild: tpov_005e:0fc8 (OVR 0xF162): CoK sets the wilderness class DS:45EC to 15 itself (Curse reads the area kind);
  no input but the seed.
The arena (0x4E9 bytes, pointer DS:6A2E) starts zeroed; RandSeed (DS:43AE) is random. Out: the 1250 arena cells and
RandSeed after. The maps are made up here; the output goes in tests/fixtures-private/cok/program-v1.2.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

DUNGEON, WILD = 0xEA67, 0xF162
ARENA_PTR, MAP_PTR, PARTY_X, PARTY_Y, BLOCK = 0x6A2E, 0x6D7C, 0x6D85, 0x6D86, 0x8846
SEED = 0x43AE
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
    rng = random.Random(0xC0C1)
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
            script = rng.choice([0, 0x50, 10, rng.randrange(1, 0x60), rng.randrange(1, 0x60)])
            e.set_dsb(PARTY_X, x)
            e.set_dsb(PARTY_Y, y)
            e.set_dsb(BLOCK, script)
            case.update({'planes': mp.hex(), 'x': x, 'y': y, 'script': script})
            e.call(DUNGEON)
        else:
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
