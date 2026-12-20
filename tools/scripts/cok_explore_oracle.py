#!/usr/bin/env python3
"""Champions of Krynn v1.2: the door routines (tpov_0092) and the to-hit / saving throw (tpov_00db:0ffb, :113a) run
by the program itself (por_emu.py, unicorn) on made-up 409-byte records, for CokExploreProgramTests
(docs/re/cok-explore.md).

Usage: python3 -P -E cok_explore_oracle.py GAMEDIR OUT.json [N]   (needs unicorn 2.x; inputs are untrusted data)

Each case: a party of 1..8 made-up records (list head DS:609A, links +0x17F) with Strength (0x11), exceptional
Strength (0x1C), open locks (0xDC), status (0x188), race (0x5A), levels (0xF9..), old levels (0x101..), the level at
the class change (0xD7), the 58 memorised slots (0x1E), the robe (0x5E), the save bonus (0x17C), the saves (0xD0..)
and the AC (0x18D) chosen to reach every branch; the party's square and facing (DS:6D85 x, DS:6D86 y, DS:6D87);
a made-up 16x16 map (four planes, far pointer DS:6D7C); the menu flags DS:7146 / 7147 / 7148; a made-up region-0
area (far pointer DS:4B28) whose moon words +0x1F2..+0x1F7 (tpov_00db:116d reads area + 0x1F0 + 2 robe, 16-bit; ECL $4CF8 + robe) hold phases 0..3; RandSeed DS:43AE. Then one of:
- Bash tpov_0092:02f3 (OVR 0x195B8; the face set :0148 and the dice tpov_00db:1216 run as they are; the face test
  tpov_010b:0573 (OVR 0x3D809) is trapped and answers the case's barrier 2 or 3);
- Pick :05b6 (0x1987B), Knock :0720 (0x199E5; :06c6 and :0683 as they are);
- the class test :0275(k) (0x1953A, tpov_00f7:0efb as it is) and the spell test :06c6(n) (0x1998B);
- the to-hit tpov_00db:0ffb(t, member) (0x34FA6) and the saving throw :113a(bonus, type, member) (0x350E5), with the
  effect dispatcher tpov_00db:057c (0x34527) trapped (logged, leaves the roll as it is).
Out: AL, the records that changed, the map's barrier plane, the flags and RandSeed after.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x199
LINK = 0x17F
BASH, PICK, KNOCK, HAS_CLASS, HAS_SPELL = 0x195B8, 0x1987B, 0x199E5, 0x1953A, 0x1998B
TOHIT, SAVE, TRIGGER = 0x34FA6, 0x350E5, 0x34527
FACE = 0x3D809
SEED, HEAD, MAP, X, Y, FACING, FLAGS, AREA = 0x43AE, 0x609A, 0x6D7C, 0x6D85, 0x6D86, 0x6D87, 0x7146, 0x4B28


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
    rec[0xDC] = rng.choice([rng.randrange(0, 101), 0, 100, rng.randrange(256)])
    rec[0x188] = rng.choice([0, 0, 0, rng.randrange(1, 9), rng.randrange(256)])
    rec[0x5A] = rng.choice([6, 6, rng.randrange(0, 8), rng.randrange(256)])
    rec[0xD7] = rng.choice([0, rng.randrange(1, 12), rng.randrange(256)])
    for k in range(8):
        rec[0xF9 + k] = rng.choice([0, 0, 0, rng.randrange(1, 12), rng.randrange(128, 256)])
        rec[0x101 + k] = rng.choice([0, 0, 0, rng.randrange(1, 12), rng.randrange(128, 256)])
    for s in range(58):
        rec[0x1E + s] = rng.choice([0] * 20 + [31, 31 + 0x80, rng.randrange(1, 60), rng.randrange(256)])
    rec[0x5E] = rng.choice([0, 0, 1, 2, 3, rng.randrange(256)])
    rec[0x17C] = rng.choice([0, 0, rng.randrange(1, 5), rng.randrange(0xFC, 0x100), rng.randrange(256)])
    for k in range(8):
        rec[0xD0 + k] = rng.choice([rng.randrange(2, 21), rng.randrange(256)])
    rec[0x18D] = rng.choice([rng.randrange(0, 30), rng.randrange(256)])
    return bytes(rec)


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 1600
    with open(find(gamedir, 'START.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    state = {}

    def face(em):
        state.setdefault('faceCalls', []).append([em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0) & 0xFF])
        em.pop_ret(6, state['barrier'])
    e.trap_ovr(FACE, face)

    def trigger(em):
        state.setdefault('triggers', []).append(em.arg(4) & 0xFF)  # class pushed first, the pointer last
        em.pop_ret(6)
    e.trap_ovr(TRIGGER, trigger)

    rng = random.Random(0xC0C)
    cases = []
    kinds = ['bash'] * 6 + ['pick'] * 3 + ['knock'] * 3 + ['class', 'class', 'spell'] + ['hit'] * 4 + ['save'] * 5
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
        e.set_dsptr(HEAD, ptrs[0])
        mseg, moff = e.alloc(0x400)
        planes = bytes(rng.randrange(256) for _ in range(0x400))
        e.wb(mseg * 16 + moff, planes)
        e.set_dsptr(MAP, (mseg, moff))
        aseg, aoff = e.alloc(0x800)
        moons = [rng.randrange(4) for _ in range(3)]
        e.wb(aseg * 16 + 0x1F2, struct.pack('<HHH', *moons))
        e.set_dsptr(AREA, (aseg, aoff))
        x = rng.choice([0, 15, rng.randrange(16)])
        y = rng.choice([0, 15, rng.randrange(16)])
        facing = rng.choice([0, 2, 4, 6])
        e.set_dsb(X, x)
        e.set_dsb(Y, y)
        e.set_dsb(FACING, facing)
        flags = [rng.choice([0, 1, 1]) for _ in range(3)]
        for k, v in enumerate(flags):
            e.set_dsb(FLAGS + k, v)
        seed = rng.randrange(2 ** 32)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        state.clear()
        state['barrier'] = rng.choice([2, 2, 3])
        arg = None
        who = rng.randrange(size)
        if kind == 'bash':
            al, _ = e.call(BASH)
        elif kind == 'pick':
            al, _ = e.call(PICK)
        elif kind == 'knock':
            al, _ = e.call(KNOCK)
        elif kind == 'class':
            arg = rng.choice([6, 6, 5, rng.randrange(8)])
            al, _ = e.call(HAS_CLASS, [arg])
        elif kind == 'spell':
            arg = rng.choice([31, 31, rng.randrange(1, 60), 31 + 0x80])
            ax, dx = e.call(HAS_SPELL, [arg])
            ptr = (dx, ax)
            al = ptrs.index(ptr) if ptr in ptrs else (0xFF if ptr == (0, 0) else 0xFE)
        elif kind == 'hit':
            arg = [rng.choice([0, rng.randrange(0, 30), rng.randrange(256)]), who]
            seg, off = ptrs[who]
            al, _ = e.call(TOHIT, [seg, off, arg[0]])  # Pascal (who, t): t lowest (arg(0))
        else:
            arg = [rng.choice([0, 0, rng.randrange(1, 4), rng.randrange(0xFC, 0x100), rng.randrange(256)]),
                   rng.choice([0, 1, 2, 3, 4, rng.randrange(8)]), who]
            seg, off = ptrs[who]
            al, _ = e.call(SAVE, [seg, off, arg[1], arg[0]])  # (who, type, bonus): bonus lowest
        cases.append({
            'kind': kind, 'arg': arg, 'x': x, 'y': y, 'facing': facing, 'barrier': state['barrier'],
            'flags': flags, 'seed': seed, 'planes': planes.hex(), 'moons': moons,
            'records': [r.hex() for r in recs],
            'result': al & 0xFF,
            'recordsAfter': {str(i): e.rb(s * 16 + o, REC).hex() for i, (s, o) in enumerate(ptrs)
                             if e.rb(s * 16 + o, REC) != recs[i]},
            'planesAfter': e.rb(mseg * 16 + moff + 0x300, 0x100).hex(),
            'flagsAfter': [e.dsb(FLAGS + k) for k in range(3)],
            'seedAfter': e.dsw(SEED) | e.dsw(SEED + 2) << 16,
            'faceCalls': state.get('faceCalls', []),
            'triggers': state.get('triggers', []),
        })
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump({'program': 'CoK v1.2 GAME.OVR', 'cases': cases}, f, indent=0)
    for k in ('bash', 'pick', 'knock', 'class', 'spell', 'hit', 'save'):
        cs = [c for c in cases if c['kind'] == k]
        print('%s: %d cases, %d result 1' % (k, len(cs), sum(1 for c in cs if c['result'] == 1)))


if __name__ == '__main__':
    main()
