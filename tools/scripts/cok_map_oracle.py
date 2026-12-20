#!/usr/bin/env python3
"""Champions of Krynn v1.2: the combat map's step probe and the Constitution HP adjustment run by the program itself
(por_emu.py, unicorn) on made-up inputs, for CokMapProgramTests.

Usage: python3 -P cok_map_oracle.py GAMEDIR OUT.json [COUNT]   (GAMEDIR: the CoK v1.2 files; needs unicorn 2.x)

- ``probe``: random arena cells (the arena DS:6A2E, cells from +7, 50 x 25), up to eight creatures in the slots
  DS:623F (x, y, -, size; count DS:6242) with record pointers DS:68D1; the grid is rebuilt by tpov_0116:0375 (OVR
  0x3F685), then the probe tpov_0116:0c9d (OVR 0x3FFAD)(record, dir 0..8, var slot, var terrain, var flag 0x1E, var
  flag 0x1D): the four bytes. Curse's partner is tpov_0121:0d04 (cotab_ai_oracle.py), whose second flag is 0x1C.
- ``con``: tpov_00a4:257c (OVR 0x22785)(class), the Constitution HP adjustment on the current record (DS:6096; Con
  at +0x19, 3..19): AL as a signed byte. Curse's partner tpov_00a7:24ee gives Con - 14 to classes 2, 3, 4; CoK to
  2, 4, 7.
The seed is fixed. Nothing from the game is stored: inputs are random and the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x199
PROBE, REBUILD, CON = 0x3FFAD, 0x3F685, 0x22785
ARENA_PTR, SLOTS, PTRS, CUR = 0x6A2E, 0x623F, 0x68D1, 0x6096
TERRAINS = [23] * 14 + [0, 0x1C, 0x1C, 0x1D, 0x1D, 0x1E, 0x1E, 0x1F, 1, 5, 10, 26, 27, 30, 31, 36, 40, 50, 56, 60,
            62, 64, 65, 0x3B, 0x3C, 0x40]


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else b'\0\0\0\0'


def probe_case(e, rng):
    e.reset_heap()
    arena = e.alloc(0x4E9)
    e.set_dsptr(ARENA_PTR, arena)
    obst = rng.choice([0.05, 0.2, 0.5])
    cells = bytearray(rng.choice(TERRAINS) if rng.random() < obst else 23 for _ in range(1250))
    if rng.random() < 0.3:
        cx, cy = rng.choice([0, 1, 48, 49, rng.randrange(50)]), rng.choice([0, 1, 23, 24, rng.randrange(25)])
    else:
        cx, cy = rng.randrange(2, 48), rng.randrange(2, 23)
    special = rng.choice([0.0, 0.3, 0.6])
    for yy in range(max(0, cy - 3), min(25, cy + 4)):
        for xx in range(max(0, cx - 3), min(50, cx + 4)):
            if rng.random() < special:
                cells[yy * 50 + xx] = rng.choice([0x1C, 0x1D, 0x1E])
    e.wb(lin(arena) + 7, cells)
    places = [(cx, cy, rng.choice([1, 1, 2, 3, 4]) if cx < 49 and cy < 24 else 1)]
    taken = {(cx, cy)}
    for _ in range(rng.randint(0, 7)):
        for _t in range(100):
            x, y = cx + rng.randint(-2, 2), cy + rng.randint(-2, 2)
            if 0 <= x < 50 and 0 <= y < 25 and (x, y) not in taken:
                break
        taken.add((x, y))
        big = rng.random() >= 0.85 and x < 49 and y < 24  # the program never places a footprint past the grid
        places.append((x, y, rng.choice([2, 3, 4]) if big else 1))
    recs = [e.alloc(REC) for _ in places]
    for k, ((x, y, size), rp) in enumerate(zip(places, recs), 1):
        e.wb(e.ds(SLOTS + 4 * k), [x & 0xFF, y & 0xFF, k, size])
        e.wb(e.ds(PTRS + 4 * k), ptrb(rp))
    e.set_dsb(SLOTS + 3, len(places) + 1)
    e.wb(e.ds(SLOTS + 4 * (len(places) + 1)), [0, 0, 0, 0])
    e.wb(e.ds(PTRS + 4 * (len(places) + 1)), b'\0\0\0\0')
    e.call(REBUILD)
    out = e.alloc(4)
    d = rng.randrange(9)
    s = out[0]
    e.call(PROBE, [recs[0][0], recs[0][1], d, s, 0, s, 1, s, 2, s, 3])
    return {'cells': bytes(cells).hex(), 'places': [list(p) for p in places], 'dir': d,
            'result': list(e.rb(lin(out), 4))}  # slot, terrain, flag 0x1E, flag 0x1D


def con_cases(e):
    e.reset_heap()
    rec = e.alloc(REC)
    e.set_dsptr(CUR, rec)
    out = []
    for con in range(3, 20):
        e.wb(lin(rec) + 0x19, [con])
        for cls in range(10):
            al = e.call(CON, [cls])[0] & 0xFF
            out.append([con, cls, al - 256 if al >= 128 else al])
    return out


def main():
    gamedir, outp = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 400
    e = Emu(open(find(gamedir, 'START.EXE'), 'rb').read(), open(find(gamedir, 'GAME.OVR'), 'rb').read())
    rng = random.Random(0xC0C0A)
    probes = [probe_case(e, rng) for _ in range(count)]
    con = con_cases(e)
    with open(outp, 'w') as f:
        json.dump({'program': 'CoK v1.2 GAME.OVR tpov_0116:0c9d, tpov_00a4:257c', 'probe': probes, 'con': con}, f,
                  indent=0)
    print('probe: %d cases, flag 0x1E %d, flag 0x1D %d, slot %d; con: %d'
          % (len(probes), sum(p['result'][2] for p in probes), sum(p['result'][3] for p in probes),
             sum(1 for p in probes if p['result'][0]), len(con)))


if __name__ == '__main__':
    main()
