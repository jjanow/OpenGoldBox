#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the door menu's routines and the face test run by the program itself (por_emu.py,
unicorn) on generated parties and maps, for GoldBox.Core's SotsbDoorProgramTests (docs/re/sotsb-party.md §7). The
routines are Curse's (cotab_door_oracle.py) on SotSB's cells; this is that oracle with SotSB's addresses.

Usage (needs unicorn 2.x; inputs are untrusted data):
    sotsb_door_oracle.py GAMEDIR OUT.json [N]

Each case: a party of 1..8 made-up 0x1B7-byte records (list head DS:7D3C, links +0x19D) with Strength (0x11),
exceptional Strength (0x1C), open locks (0xF4), status (0x1A6), race (0x6B), levels (0x111..), old levels (0x118..),
the level at the class change (0xEF) and the 75 memorised slots (0x1E) chosen to reach every branch; the party's
square and facing (DS:89D7 x, DS:89D8 y, DS:89D9 facing 0/2/4/6, edges included); a made-up 16x16 map (four planes,
the pointer DS:89CE); the menu flags DS:8DC2 / 8DC3 / 8DC4; RandSeed (DS:599C). Then one of:
- Bash tpov_00d6:02b7 (OVR 0x1930B; the face set :010e and the dice tpov_0145:11c6 run as they are; the face test
  tpov_017e:0568 is trapped and answers the case's barrier 2 or 3, its arguments logged);
- Pick :0576 (0x195CA), Knock :06d6 (0x1972A; :0682 and :063f as they are);
- the class test :023d(k) (0x19291, with tpov_0164:0d6b as it is) and the spell test :0682(n) (0x196D6);
- the face test tpov_017e:0568 (OVR 0x3FCCB) itself on (x, y, facing), off-map squares included, with the running
  script DS:A4C2 set to 0, 80 or another id.
Out: AL, the records that changed, the map's barrier plane, the flags and RandSeed after. The records are made up here;
the output goes in tests/fixtures-private/sotsb/program-v1.30.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1B7
LINK = 0x19D
BASH, PICK, KNOCK, HAS_CLASS, HAS_SPELL = 0x1930B, 0x195CA, 0x1972A, 0x19291, 0x196D6
FACE = 0x3FCCB   # tpov_017e:0568 (facing, y, x), retf 6
SEED = 0x599C


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def member(rng):
    rec = bytearray(rng.randrange(256) for _ in range(REC))
    rec[0x11] = rng.choice([rng.randrange(0, 26), 18, 18, rng.randrange(3, 19), rng.randrange(19, 26),
                            rng.randrange(19, 26), rng.randrange(26, 256)])
    rec[0x1C] = rng.choice([0, rng.randrange(1, 51), 50, 51, rng.randrange(51, 100), 90, 91, 99, 100, 101,
                            rng.randrange(256)])
    rec[0xF4] = rng.choice([rng.randrange(0, 101), 0, 100, rng.randrange(256)])
    rec[0x1A6] = rng.choice([0, 0, 0, rng.randrange(1, 9), rng.randrange(256)])
    rec[0x6B] = rng.choice([6, 6, rng.randrange(0, 8), rng.randrange(256)])
    rec[0xEF] = rng.choice([0, rng.randrange(1, 12), rng.randrange(256)])
    for k in range(7):
        rec[0x111 + k] = rng.choice([0, 0, 0, rng.randrange(1, 12), rng.randrange(128, 256)])
        rec[0x118 + k] = rng.choice([0, 0, 0, rng.randrange(1, 12), rng.randrange(128, 256)])
    for s in range(75):
        rec[0x1E + s] = rng.choice([0] * 20 + [31, 31 + 0x80, rng.randrange(1, 60), rng.randrange(256)])
    return bytes(rec)


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 1200
    with open(find(gamedir, 'START.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    state = {}

    def face(em):
        if not state.get('trapFace'):
            return  # the face test itself runs
        state.setdefault('faceCalls', []).append([em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0) & 0xFF])
        em.pop_ret(6, state['barrier'])
    e.trap_ovr(FACE, face)

    rng = random.Random(0x5075B)
    cases = []
    kinds = ['bash'] * 6 + ['pick'] * 3 + ['knock'] * 3 + ['class', 'spell', 'face', 'face']
    for n in range(count):
        kind = kinds[n % len(kinds)]
        e.reset_heap()
        size = rng.choice([1, 1, 2, 3, 4, 5, 6, 6, 8])
        recs = [member(rng) for _ in range(size)]
        ptrs = [e.alloc(REC) for _ in range(size)]
        for i, (seg, off) in enumerate(ptrs):
            nxt = ptrs[i + 1] if i + 1 < size else (0, 0)
            r = bytearray(recs[i])
            r[LINK:LINK + 4] = struct.pack('<HH', nxt[1], nxt[0])
            recs[i] = bytes(r)
            e.wb(seg * 16 + off, r)
        e.set_dsptr(0x7D3C, ptrs[0])
        mseg, moff = e.alloc(0x400)
        planes = bytes(rng.randrange(256) for _ in range(0x400))
        e.wb(mseg * 16 + moff, planes)
        e.set_dsptr(0x89CE, (mseg, moff))
        x = rng.choice([0, 15, rng.randrange(16)])
        y = rng.choice([0, 15, rng.randrange(16)])
        facing = rng.choice([0, 2, 4, 6])
        e.set_dsb(0x89D7, x)
        e.set_dsb(0x89D8, y)
        e.set_dsb(0x89D9, facing)
        flags = [rng.choice([0, 1, 1]), rng.choice([0, 1, 1]), rng.choice([0, 1, 1])]
        for k, v in enumerate(flags):
            e.set_dsb(0x8DC2 + k, v)
        seed = rng.randrange(2 ** 32)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        script = rng.choice([0, 80, rng.randrange(1, 90)])
        e.set_dsb(0xA4C2, script)
        state.clear()
        state['barrier'] = rng.choice([2, 2, 3])
        state['trapFace'] = kind != 'face'
        arg = None
        if kind == 'bash':
            al, _ = e.call(BASH)
        elif kind == 'pick':
            al, _ = e.call(PICK)
        elif kind == 'knock':
            al, _ = e.call(KNOCK)
        elif kind == 'class':
            arg = rng.randrange(8)
            al, _ = e.call(HAS_CLASS, [arg])
        elif kind == 'spell':
            arg = rng.choice([31, 31, rng.randrange(1, 60), 31 + 0x80])
            ax, dx = e.call(HAS_SPELL, [arg])
            ptr = (dx, ax)
            al = ptrs.index(ptr) if ptr in ptrs else (0xFF if ptr == (0, 0) else 0xFE)
        else:
            fx = rng.choice([x, -1, 16, rng.randrange(16)]) & 0xFF
            fy = rng.choice([y, -1, 16, rng.randrange(16)]) & 0xFF
            arg = [facing, fy, fx]
            al, _ = e.call(FACE, [fx, fy, facing])  # Pascal order: x pushed first, the facing last (Ghidra's param_1)
        cases.append({
            'kind': kind, 'arg': arg, 'x': x, 'y': y, 'facing': facing, 'barrier': state['barrier'],
            'script': script, 'flags': flags, 'seed': seed, 'planes': planes.hex(),
            'records': [r.hex() for r in recs],
            'result': al & 0xFF,
            'recordsAfter': {str(i): e.rb(s * 16 + o, REC).hex() for i, (s, o) in enumerate(ptrs)
                             if e.rb(s * 16 + o, REC) != recs[i]},
            'planesAfter': e.rb(mseg * 16 + moff + 0x300, 0x100).hex(),
            'flagsAfter': [e.dsb(0x8DC2 + k) for k in range(3)],
            'seedAfter': e.dsw(SEED) | e.dsw(SEED + 2) << 16,
            'faceCalls': state.get('faceCalls', []),
        })
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, indent=0)
    for k in ('bash', 'pick', 'knock', 'class', 'spell', 'face'):
        cs = [c for c in cases if c['kind'] == k]
        print('%s: %d cases, %d result 1' % (k, len(cs), sum(1 for c in cs if c['result'] == 1)))


if __name__ == '__main__':
    main()
