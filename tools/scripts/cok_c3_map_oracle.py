#!/usr/bin/env python3
"""Champions of Krynn v1.2: combat-map helpers run by the program itself (por_emu.py, unicorn) on made-up inputs, for
GoldBox.Core's CokCombatMapProgramTests (s221 lane C3).

Usage: python3 -P cok_c3_map_oracle.py GAMEDIR OUT.json [COUNT]   (GAMEDIR: the CoK v1.2 files; needs unicorn 2.x)

- ``dir``: up to eight creatures in the slots DS:623F (x, y, -, size; count DS:6242) with record pointers DS:68D1,
  signed-byte cells anywhere (also off the arena); for each record: its slot tpov_0116:0c43, x :0bcb, y :0bf3; for
  random pairs (one may be a record with no slot) the direction tpov_00e6:34e9(from, to) (Curse tpov_008d:29bc).
- ``cell``: tpov_0116:0493(x, y, var slot, var terrain): the grid DS:63F3 and the arena DS:6A2E (+7) cell, 0 / 0
  off the arena (x 0..49, y 0..24 as signed bytes); arena and grid are random bytes.
- ``sort``: tpov_0111:0033, the target list DS:6A30 (3-byte entries from 1: slot, distance, direction; the count is
  DS:6A32) sorted in place: the list before and after.
- ``cast``: the round start's probe tpov_0088:0000 -> tpov_0116:0c9d(record, 8, var b, var b, var 1E, var 1D), one
  byte for slot and terrain, on cok_map_oracle.py's random scenes: the four bytes (b, b, 1E, 1D).
The seed is fixed. Nothing from the game is stored: inputs are random and the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import cok_map_oracle  # noqa: E402

REC = 0x199
U0116, U00E6, U0111 = 0x3F310, 0x365A6, 0x3E759
SLOTOF, XOF, YOF, CELL, SIZEOF = U0116 + 0x0C43, U0116 + 0x0BCB, U0116 + 0x0BF3, U0116 + 0x0493, U0116 + 0x0C1B
DIR = U00E6 + 0x34E9
SORT = U0111 + 0x0033
ARENA_PTR, SLOTS, PTRS, GRID, TLIST = 0x6A2E, 0x623F, 0x68D1, 0x63F3, 0x6A30


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else b'\0\0\0\0'


def coord(rng):
    return rng.choice([rng.randrange(50), rng.randrange(50), rng.randrange(256), 0, 1, 2, 48, 49, 0xFF, 0xFE])


def dir_case(e, rng):
    e.reset_heap()
    n = rng.randint(1, 8)
    near = rng.random() < 0.6
    cx, cy = rng.randrange(4, 46), rng.randrange(4, 21)
    places = []
    sizes = [rng.choice([1, 1, 2, 3, 4, rng.randrange(256)]) for _ in range(n)]
    for _ in range(n):
        if near:
            places.append(((cx + rng.randint(-3, 3)) & 0xFF, (cy + rng.randint(-3, 3)) & 0xFF))
        else:
            places.append((coord(rng), coord(rng)))
    recs = [e.alloc(REC) for _ in range(n + 1)]  # the last has no slot
    for k, ((x, y), rp) in enumerate(zip(places, recs), 1):
        e.wb(e.ds(SLOTS + 4 * k), [x, y, k, sizes[k - 1]])
        e.wb(e.ds(PTRS + 4 * k), ptrb(rp))
    count = n + 1 if rng.random() < 0.8 else n
    e.set_dsb(SLOTS + 3, count)
    e.wb(e.ds(SLOTS + 4 * (n + 1)), [rng.randrange(256), rng.randrange(256), 0, 0])
    e.wb(e.ds(PTRS + 4 * (n + 1)), b'\0\0\0\0')
    e.wb(e.ds(SLOTS), [rng.randrange(256), rng.randrange(256), 0, count])  # slot 0's size byte is the count
    per = []
    for rp in recs:
        s = e.call(SLOTOF, [rp[0], rp[1]])[0] & 0xFF
        x = e.call(XOF, [rp[0], rp[1]])[0] & 0xFF
        y = e.call(YOF, [rp[0], rp[1]])[0] & 0xFF
        z = e.call(SIZEOF, [rp[0], rp[1]])[0] & 0xFF
        per.append([s, x, y, z])
    pairs = []
    for _ in range(6):
        a, b = rng.randrange(n + 1), rng.randrange(n + 1)
        d = e.call(DIR, [recs[a][0], recs[a][1], recs[b][0], recs[b][1]])[0] & 0xFF
        pairs.append([a, b, d])
    slot0 = list(e.rb(e.ds(SLOTS), 2))
    extra = list(e.rb(e.ds(SLOTS + 4 * (n + 1)), 2))
    return {'places': [list(p) for p in places], 'sizes': sizes, 'count': count, 'slot0': slot0, 'extra': extra, 'per': per,
            'pairs': pairs}


def cell_cases(e, rng, count):
    e.reset_heap()
    arena = e.alloc(0x4E9)
    e.set_dsptr(ARENA_PTR, arena)
    cells = bytes(rng.randrange(256) for _ in range(1250))
    grid = bytes(rng.randrange(256) for _ in range(1250))
    e.wb(arena[0] * 16 + arena[1] + 7, cells)
    e.wb(e.ds(GRID), grid)
    out = e.alloc(2)
    cases = []
    for _ in range(count):
        x, y = coord(rng), rng.choice([rng.randrange(25), rng.randrange(25), rng.randrange(256), 0, 24, 25, 0xFF])
        e.wb(out[0] * 16 + out[1], b'\xAA\xAA')
        e.call(CELL, [x, y, out[0], out[1], out[0], out[1] + 1])
        cases.append([x, y] + list(e.rb(out[0] * 16 + out[1], 2)))
    return {'cells': cells.hex(), 'grid': grid.hex(), 'cases': cases}


def sort_case(e, rng):
    n = rng.choice([0, 1, 2, rng.randint(2, 12), rng.randint(2, 20)])
    ents = []
    for _ in range(n):
        ents.append([rng.randint(1, 30), rng.choice([2, 2, 3, 3, 4, rng.randrange(256)]),
                     rng.choice([rng.randrange(8), rng.randrange(256)])])
    e.wb(e.ds(TLIST), [0, 0, n])
    for i, t in enumerate(ents, 1):
        e.wb(e.ds(TLIST + 3 * i), t)
    e.call(SORT)
    after = [list(e.rb(e.ds(TLIST + 3 * i), 3)) for i in range(1, n + 1)]
    return {'before': ents, 'after': after}


def cast_case(e, rng):
    """The round start's probe call tpov_0088:0000: tpov_0116:0c9d(record of slot 1, 8, var b, var b, var 1E, var 1D)
    with one byte for the slot and the terrain, on cok_map_oracle's random scenes."""
    c = cok_map_oracle.probe_case(e, rng)
    off, seg = struct.unpack('<HH', bytes(e.rb(e.ds(PTRS + 4), 4)))
    out = e.alloc(4)
    s = out[0]
    e.call(cok_map_oracle.PROBE, [seg, off, 8, s, 0, s, 0, s, 2, s, 3])
    return {'cells': c['cells'], 'places': c['places'], 'result': list(e.rb(out[0] * 16 + out[1], 4))}


def main():
    gamedir, outp = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 400
    e = Emu(open(find(gamedir, 'START.EXE'), 'rb').read(), open(find(gamedir, 'GAME.OVR'), 'rb').read())
    rng = random.Random(0xC3C3)
    dirs = [dir_case(e, rng) for _ in range(count)]
    cell = cell_cases(e, rng, count)
    sort = [sort_case(e, rng) for _ in range(count)]
    cast = [cast_case(e, rng) for _ in range(count)]
    with open(outp, 'w') as f:
        json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00e6:34e9, tpov_0116:0c43/0bcb/0bf3/0493, tpov_0111:0033, tpov_0116:0c9d as tpov_0088:0000 calls it',
                   'dir': dirs, 'cell': cell, 'sort': sort, 'cast': cast}, f, indent=0)
    hist = [0] * 8
    for c in dirs:
        for p in c['pairs']:
            hist[p[2] & 7] += 1
    print('dir: %d cases, directions %s; cell %d; sort %d; cast %d, blocked %d' % (len(dirs), hist, len(cell['cases']), len(sort),
          len(cast), sum(c['result'][2] for c in cast)))


if __name__ == '__main__':
    main()
