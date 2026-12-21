#!/usr/bin/env python3
"""CoK v1.2 program oracle for the fight start's combat records (tpov_005e:10d9) and the grid bounds test
(tpov_005e:11fb), s221 lane F1b.

Runs the routines under unicorn (cok_oracle.CokEmu) on random cases (fixed seed):
- start: 1..8 random records linked at DS:609A; the area's party size ([DS:4B2C]+0x67C), its morale cell
  ([DS:4B2C]+0x58C) and the party facing DS:6D87 random. Trapped: the stat recalculation tpov_00e6:0d20 (logged,
  retf 4) and System GetMem root:a69f (a block from the private arena). Logged: the record order of the recalculation
  calls; written: every record's bytes after (combat pointer left out) and its 0x16-byte combat record.
- bounds: 11fb(p1, p2) on bytes near the 0..5 / 0..10 bounds; written: al.
Output: JSON {"cases": [...]}; nothing from the game files is written (records and tables are random or read live).

Usage: source /tmp/.../env.sh; cok_start_oracle.py OUT.json [GAMEDIR]
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

START = 0xE19A + 0x10D9   # tpov_005e:10d9
BOUNDS = 0xE19A + 0x11FB  # tpov_005e:11fb
RECALC = 0x372C6          # tpov_00e6:0d20, retf 4
FACING = 0x6D87           # DS: the party facing
COMBAT = 0x183


def main(out, game):
    e = CokEmu(game)
    rng = random.Random(2210051)
    log = []

    def getmem(em):
        seg, off = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(2, off)

    def recalc(em):
        lin = em.arg(2) * 16 + em.arg(0)
        log.append(next(i for i in range(len(e.ptrs)) if e.rec_lin(i) == lin))
        em.pop_ret(4)

    e.trap_start(0, 0xA69F, getmem)
    e.trap_ovr(RECALC, recalc)
    vm = struct.unpack('<HH', e.rb(e.ds(0x4B2C), 4))
    vm_lin = vm[1] * 16 + vm[0]
    cases = []
    for t in range(400):
        n = rng.randint(1, 8)
        recs = []
        for i in range(n):
            r = bytearray(rng.randrange(256) for _ in range(REC))
            r[0x18A] = rng.choice([0, 0, 1, 1, 2])
            r[0xE7] = rng.choice([0, 0x80, 0x01, 0x66, 0x67, 0xE6, 0xE7, 0xFF, rng.randrange(256)])
            recs.append(bytes(r))
        e.place(recs)
        party = rng.choice([0, 1, 2, 3, 6, 8, 0x100, rng.randrange(0x10000)])
        morale = rng.choice([100, 0, 50, 0x7F, 0x80, 0xFF, 0x1FF, rng.randrange(0x10000)])
        facing = rng.randrange(8)
        e.wb(vm_lin + 0x67C, struct.pack('<H', party))
        e.wb(vm_lin + 0x58C, struct.pack('<H', morale))
        e.set_dsb(FACING, facing)
        log.clear()
        e.call(START, [])
        after, combat = [], []
        for i in range(n):
            b = bytearray(e.rb(e.rec_lin(i), REC))
            off, seg = struct.unpack('<HH', bytes(b[COMBAT:COMBAT + 4]))
            combat.append(list(e.rb(seg * 16 + off, 0x16)))
            b[COMBAT:COMBAT + 4] = recs[i][COMBAT:COMBAT + 4]
            after.append(b.hex())
        cases.append(dict(kind='start', recs=[r.hex() for r in recs], party=party, morale=morale, facing=facing,
                          log=list(log), recsAfter=after, combat=combat))
    for t in range(200):
        p1 = rng.choice([-1, 0, 5, 6, 0x7F, 0x80, 0xFF, rng.randrange(256)]) & 0xFF
        p2 = rng.choice([-1, 0, 10, 11, 0x7F, 0x80, 0xFF, rng.randrange(256)]) & 0xFF
        ax, _ = e.call(BOUNDS, [p1, p2])
        cases.append(dict(kind='bounds', p1=p1, p2=p2, al=ax & 0xFF))
    with open(out, 'w') as f:
        json.dump(dict(cases=cases), f)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else None)
