#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the door menu's routines and the face test run by the program itself (por_emu.py,
unicorn) on generated parties and maps, for GoldBox.Core's CotabDoorProgramTests (docs/re/cotab-ecl.md §7 "Doors").

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_door_oracle.py GAMEDIR OUT.json [N]

Each case: a party of 1..8 made-up 0x1A6-byte records (list head DS:6524, links +0x189) with Strength (0x11),
exceptional Strength (0x1C), open locks (0xEB), status (0x195), race (0x74), levels (0x109..), old levels (0x111..),
the level at the class change (0xE6) and the 84 memorised slots (0x1E) chosen to reach every branch; the party's
square and facing (DS:7229 x, DS:722A y, DS:722B facing 0/2/4/6, edges included); a made-up 16x16 map (four planes,
the pointer DS:7220); the menu flags DS:75A2 / 75A3 / 75A4; RandSeed (DS:47F0). Then one of:
- Bash tpov_0099:02f3 (OVR 0x1831F; the face set :0148 and the dice tpov_00e3:1381 run as they are; the face test
  tpov_0116:0573 is trapped and answers the case's barrier 2 or 3, its arguments logged);
- Pick :05b6 (0x185E2), Knock :0720 (0x1874C; :06c6 and :0683 as they are);
- the class test :0275(k) (0x182A1, with tpov_00fe:13d1 as it is) and the spell test :06c6(n) (0x186F2);
- the face test tpov_0116:0573 (OVR 0x3E535) itself on (x, y, facing) in push order (`arg` lists facing, y, x), off-map squares included, with the running
  script DS:8B78 set to 0, 10 or another id.
Out: AL, the records that changed, the map's barrier plane, the flags and RandSeed after. The records are made up here;
the output goes in tests/fixtures-private/cotab.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1A6
LINK = 0x189
BASH, PICK, KNOCK, HAS_CLASS, HAS_SPELL = 0x1831F, 0x185E2, 0x1874C, 0x182A1, 0x186F2
FACE = 0x3E535   # tpov_0116:0573 (facing, y, x), retf 6
SEED = 0x47F0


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
    rec[0xEB] = rng.choice([rng.randrange(0, 101), 0, 100, rng.randrange(256)])
    rec[0x195] = rng.choice([0, 0, 0, rng.randrange(1, 9), rng.randrange(256)])
    rec[0x74] = rng.choice([7, 7, rng.randrange(0, 8), rng.randrange(256)])
    rec[0xE6] = rng.choice([0, rng.randrange(1, 12), rng.randrange(256)])
    for k in range(8):
        rec[0x109 + k] = rng.choice([0, 0, 0, rng.randrange(1, 12), rng.randrange(128, 256)])
        rec[0x111 + k] = rng.choice([0, 0, 0, rng.randrange(1, 12), rng.randrange(128, 256)])
    for s in range(84):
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

    rng = random.Random(0xC07AB)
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
        e.set_dsptr(0x6524, ptrs[0])
        mseg, moff = e.alloc(0x400)
        planes = bytes(rng.randrange(256) for _ in range(0x400))
        e.wb(mseg * 16 + moff, planes)
        e.set_dsptr(0x7220, (mseg, moff))
        x = rng.choice([0, 15, rng.randrange(16)])
        y = rng.choice([0, 15, rng.randrange(16)])
        facing = rng.choice([0, 2, 4, 6])
        e.set_dsb(0x7229, x)
        e.set_dsb(0x722A, y)
        e.set_dsb(0x722B, facing)
        flags = [rng.choice([0, 1, 1]), rng.choice([0, 1, 1]), rng.choice([0, 1, 1])]
        for k, v in enumerate(flags):
            e.set_dsb(0x75A2 + k, v)
        seed = rng.randrange(2 ** 32)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        script = rng.choice([0, 10, rng.randrange(1, 60)])
        e.set_dsw(0x8B78, script)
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
            'flagsAfter': [e.dsb(0x75A2 + k) for k in range(3)],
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
