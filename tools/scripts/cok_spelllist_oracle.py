#!/usr/bin/env python3
"""Champions of Krynn v1.2: the spell lists tpov_00ba:0b21(mode) (GAME.OVR 0x2E72C) run by the program itself
(cok_oracle.CokEmu, unicorn) on made-up characters, for GoldBox.Core's CokSpellListProgramTests (docs/re/cok-spells.md).

Usage: python3 -P cok_spelllist_oracle.py [GAMEDIR] OUT.json   (GAMEDIR or $GOLDBOX_COK_DIR; needs unicorn 2.x)

Modes 0 (in memory), 5 (to memorise) and 1 (in the book): each case is one random record as the current one
(DS:6096) with memorised bytes +0x1E..+0x57 (ids 1..0x6B, some with 0x80), book bytes +0x63..+0xCD, INT +0x13 and
WIS +0x15, small signed levels +0xF9..+0x108, the race +0x5A (6 sometimes), the armour words +0x14F/+0x151 (mostly
0) and +0xD7 (the second class test); DS:4B49 is 0 or 5 (a fight). Out: 0b21's AL, the nodes from DS:46FC (text,
heading flag +0x29), the ids DS:473A and counts DS:4700 (0x3A bytes each). Nothing from the game is stored: inputs
are random and the output is the program's answers (the node text is reduced to "H<digit>" or "*"/count).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC, NEXT  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

LIST = 0x2DC0B + 0xB21
NODES, IDS, COUNTS, FIGHT = 0x46FC, 0x473A, 0x4700, 0x4B49
GETMEM = 0xA69F     # START.EXE root:a69f, served from the emulator's arena (as cok_items_oracle.py)


def getmem(em):
    seg, off = em.alloc(max(em.arg(0), 1))
    em.pop_ret(2, off)
    em.uc.reg_write(UC_X86_REG_DX, seg)


def record(rng):
    r = bytearray(rng.randrange(256) for _ in range(REC))
    r[NEXT:NEXT + 4] = bytes(4)
    for i in range(0x3A):
        r[0x1E + i] = rng.choice([0, 0, 0, rng.randrange(1, 0x6C), rng.randrange(1, 0x6C) | 0x80,
                                  rng.randrange(0x65, 0x6C)])
    for i in range(1, 0x6C):
        r[0x62 + i] = rng.choice([0, 0, 0, 1])
    r[0x13], r[0x15] = rng.randrange(3, 19), rng.randrange(3, 19)
    for i in range(0xF9, 0x109):
        r[i] = rng.choice([0, 0, rng.randrange(1, 12), rng.randrange(1, 12), 0xFF])
    r[0x5A] = rng.choice([0, 1, 2, 6, 6, rng.randrange(256)])
    for o in (0x14F, 0x151):
        r[o:o + 2] = struct.pack('<H', rng.choice([0, 0, 0, rng.randrange(1, 0x10000)]))
    r[0xD7] = rng.choice([0, rng.randrange(1, 12), 0xFF, rng.randrange(256)])
    return bytes(r)


def run(e, rec, mode, fight):
    e.place([rec])
    e.set_dsb(FIGHT, fight)
    e.wb(e.ds(COUNTS), bytes(0x3A))
    ok = e.call(LIST, [mode])[0] & 0xFF
    nodes = []
    o, s = e.dsw(NODES), e.dsw(NODES + 2)
    while (o, s) != (0, 0) and len(nodes) < 200:
        b = e.rb(s * 16 + o, 0x2E)
        t = bytes(b[1:1 + b[0]]).decode('latin-1')
        if b[0x29]:
            nodes.append('H' + (t[0] if t[:1].isdigit() else '0'))
        else:
            n = int(t[t.rindex('(') + 1:-1]) if t.endswith(')') else 1
            nodes.append(('*' if t.startswith('*') or t.startswith(' *') else '') + 'x%d' % n)
        o, s = struct.unpack('<HH', b[0x2A:0x2E])
    return dict(ok=ok, nodes=nodes, ids=list(e.rb(e.ds(IDS), 0x3A)), counts=list(e.rb(e.ds(COUNTS), 0x3A)))


def main(argv):
    if len(argv) not in (2, 3):
        print(__doc__)
        return 2
    e = CokEmu(argv[1] if len(argv) == 3 else None)
    e.trap_start(0, GETMEM, getmem)
    rng = random.Random(224)
    cases = []
    for mode in (0, 5, 1):
        for _ in range(80):
            rec = record(rng)
            fight = rng.choice([0, 0, 5])
            cases.append(dict(mode=mode, fight=fight, rec=rec.hex(), result=run(e, rec, mode, fight)))
    with open(argv[-1], 'w') as f:
        json.dump(dict(program='CoK v1.2 GAME.OVR', routine='tpov_00ba:0b21', offset=LIST, cases=cases), f,
                  separators=(',', ':'))
        f.write('\n')
    print(len(cases), 'cases;', sum(1 for c in cases if c['result']['ok']), 'non-empty')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
