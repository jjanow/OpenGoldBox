#!/usr/bin/env python3
"""0x14E38 (the direction toward a creature, as 0xB3B2 calls it) with a nil target, run by the program itself (v1.3,
por_emu.py / unicorn), for GoldBox.Core's NilTargetProgramTests (docs/re/combat-ai.md "One step").

Usage: python3 -I por_niltarget_oracle.py GAMEDIR OUT.json      (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

0xB3B2 passes the remembered target's far pointer (combat record +0x0A / +0x0C) by value; with no target it is
0000:0000. Each case fills the slot table (pointers DS:65B9 + 4k, entries DS:5F27 + 4k: x, y, k, size; the count
DS:5F2A), some slot pointers nil, slot 0's entry random, then calls 0x14E38(creature, nil target) twice, with the interrupt
table 0000:0000-03FF holding 0x00 and then 0xA5, and a read hook on that range. The output: the slot pointers (the
creature's index or -1 for nil), the entries 0..count, the creature's slot and the direction; the two runs must agree
and read nothing below 0400h ('ivtReads').
Root: O:14E38. Untrapped inside: O:14E38's callees (the slot search 0x31399 and the x / y readers, the cone test
0x300CD in the line unit). No traps.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn import UC_HOOK_MEM_READ  # noqa: E402

DIRECTION = 0x14E38


def main(argv):
    if len(argv) != 3:
        print(__doc__)
        return 2
    g = argv[1]

    def rd(name):
        for f in os.listdir(g):
            if f.upper() == name:
                with open(os.path.join(g, f), 'rb') as h:
                    return h.read()
        raise FileNotFoundError(name)
    e = Emu(rd('START.EXE'), rd('GAME.OVR'))
    low = []
    e.uc.hook_add(UC_HOOK_MEM_READ, lambda u, a, ad, s, v, d: low.append(ad), begin=0, end=0x3FF)
    rnd = random.Random(20261128)
    creatures = [e.alloc(0x200) for _ in range(8)]
    cases = []
    while len(cases) < 300:
        n = rnd.randint(1, 7)
        count = rnd.choice([n + 1, n + 1, n])
        ptrs = []
        for k in range(0, 14):
            e.wb(e.ds(0x65B9 + 4 * k), b'\0\0\0\0')
            e.wb(e.ds(0x5F27 + 4 * k), bytes([rnd.randrange(50), rnd.randrange(25), k, rnd.choice([0, 1, 1, 2])]))
        for k in range(1, count + 1):
            i = k - 1 if k <= n and rnd.random() > 0.15 else -1
            ptrs.append(i)
            if i >= 0:
                p = creatures[i]
                e.wb(e.ds(0x65B9 + 4 * k), struct.pack('<HH', p[1], p[0]))
        e.set_dsb(0x5F2A, count)
        e.set_dsb(0x5F27, rnd.randrange(50))
        e.set_dsb(0x5F28, rnd.randrange(25))
        mine = [k for k, i in enumerate(ptrs, 1) if i >= 0]
        if not mine:
            continue
        me = rnd.choice(mine)
        c = creatures[ptrs[me - 1]]
        dirs = []
        del low[:]
        for pat in (0x00, 0xA5):
            e.wb(0, bytes([pat]) * 0x400)
            ax, _ = e.call(DIRECTION, (c[0], c[1], 0, 0), limit=2_000_000)  # (creature, target): Pascal order, the creature first
            dirs.append(ax & 0xFF)
        entries = [list(e.rb(e.ds(0x5F27 + 4 * k), 2)) for k in range(0, count + 1)]
        cases.append({'slots': ptrs, 'entries': entries, 'count': count, 'me': me, 'dir': dirs[0],
                      'dirPatterned': dirs[1], 'ivtReads': len(low)})
    out = {'source': 'GAME.OVR v1.3 0x14E38 run under unicorn (tools/scripts/por_niltarget_oracle.py)', 'cases': cases}
    with open(argv[2], 'w') as f:
        json.dump(out, f, separators=(',', ':'))
    print('cases %d, ivt reads %d, pattern-dependent %d' % (len(cases), sum(c['ivtReads'] for c in cases),
                                                         sum(c['dir'] != c['dirPatterned'] for c in cases)))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
