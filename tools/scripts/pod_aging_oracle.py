#!/usr/bin/env python3
"""Pools of Darkness v1.10: the ageing test at a fight's end tpov_005f:03e1 (OVR 0x864B) run whole under unicorn
(por_emu.py) on made-up lists, for GoldBox.Core's PodAgingProgramTests (docs/re/pod-combat.md section 5).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    pod_aging_oracle.py GAMEDIR [N, default 800] > aging.json

Each case: 1..6 creatures (510-byte records linked at +0x1E3 from DS:9CF2: race +0xAD, age +0xB0, gender +0x166,
status +0x1ED, in play +0x1EE, side +0x1EF; combat raw +0x12 not-party). Trapped and logged: the line tpov_00ec:1b08
(the warning), the status call tpov_00e2:0000 (status 8), the box clear root 0142:0217, the page root 047F:0498 and
the prompt root 047F:0B2E (not logged), and the three witness pages (code addresses :062c none, :0646 one, :0671 more).
Two stack cells the routine reads unset are given 0 (the warning flag [bp-0x0E] per creature and the witness count
[bp-0x10] per death; original-bugs.md "SotSB ageing witnesses"). Out: the log, the statuses. Nothing from the game is
stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_BP, UC_X86_REG_SS  # noqa: E402

REC, CREC = 0x1FE, 0x16
UNIT = 0x826A                         # tpov_005f:0000 in GAME.OVR
AGING = UNIT + 0x03E1
T_LINE, T_STATUS = 0x359A6, 0x31810   # tpov_00ec:1b08, tpov_00e2:0000
LIMITS = [0x640, 0x145, 0x20D, 0x20D, 0xC7, 0x78, 0x708, 0x106]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def cases(n):
    rng = random.Random(0x0D03E1)
    out = []
    for _ in range(n):
        recs = []
        for _ in range(rng.randint(1, 6)):
            race = rng.randrange(8)
            lim = LIMITS[race]
            recs.append({'race': race, 'age': max(0, rng.choice([lim - 20, lim - 10, lim - 9, lim, lim + 1, lim + 5, rng.randrange(2000)])),
                         'gender': rng.choice([0, 1]), 'status': rng.choice([0, 0, 0, 1, 4, 5, 6, 8, 0x80]),
                         'inplay': rng.choice([1, 1, 0]), 'side': rng.choice([0, 0, 1]), 'notparty': rng.choice([0, 0, 0, 1])})
        out.append({'records': recs})
    return out


class AgingOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise RuntimeError('not PoD v1.10 (data segment %#x)' % e.dseg)
        self.ds0 = e.rb(e.ds(0), 0x10000)
        e.trap_ovr(T_LINE, lambda e: (self.log.append(['warn', self._who(e.arg(10), e.arg(8))]), e.pop_ret(12)))
        e.trap_ovr(T_STATUS, self._status)
        e.trap_start(0x142, 0x217, lambda e: e.pop_ret(8))
        e.trap_start(0x47F, 0x498, lambda e: (self.log.append(['page']), e.pop_ret(18)))
        e.trap_start(0x47F, 0xB2E, lambda e: e.pop_ret(8))
        e.trap_ovr(UNIT + 0x062C, lambda e: self.log.append(['witness', 0]))
        e.trap_ovr(UNIT + 0x0646, lambda e: self.log.append(['witness', 1]))
        e.trap_ovr(UNIT + 0x0671, lambda e: self.log.append(['witness', 2]))
        e.trap_ovr(UNIT + 0x0400, lambda e: self._zero(-0x0E))
        e.trap_ovr(UNIT + 0x05CB, lambda e: self._zero(-0x10))

    def _zero(self, disp):
        uc = self.e.uc
        lin = uc.reg_read(UC_X86_REG_SS) * 16 + ((uc.reg_read(UC_X86_REG_BP) + disp) & 0xFFFF)
        self.e.wb(lin, [0])

    def _who(self, seg, off):
        return self.index.get((seg, off), -1)

    def _status(self, e):
        # tpov_00e2:0000(creature, status, text): pushed creature first; retf 10
        i = self._who(e.arg(8), e.arg(6))
        st = e.arg(4) & 0xFF
        self.log.append(['status', i, st])
        s, _ = self.recs[i]
        e.wb(s * 16 + 0x1ED, [st])
        e.pop_ret(10)

    def run(self, case):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(0), self.ds0)
        self.case, self.log, self.recs, self.index = case, [], [], {}
        for r in case['records']:
            rec, cr = e.alloc(REC), e.alloc(CREC)
            d = bytearray(REC)
            d[0xAD], d[0x166] = r['race'], r['gender']
            d[0xB0:0xB2] = struct.pack('<H', r['age'])
            d[0x1ED], d[0x1EE], d[0x1EF] = r['status'], r['inplay'], r['side']
            d[0x1E7:0x1EB] = struct.pack('<HH', cr[1], cr[0])
            e.wb(rec[0] * 16, d)
            e.wb(cr[0] * 16 + 0x12, [r['notparty']])
            self.index[rec] = len(self.recs)
            self.recs.append(rec)
        for i, rec in enumerate(self.recs):
            nxt = self.recs[i + 1] if i + 1 < len(self.recs) else (0, 0)
            e.wb(rec[0] * 16 + 0x1E3, struct.pack('<HH', nxt[1], nxt[0]))
        e.set_dsptr(0x9CF2, self.recs[0])
        e.set_dsb(0x9CFE, 1)
        e.call(AGING)
        out = dict(case)
        out['log'] = self.log
        out['status_after'] = [e.rb(s * 16 + 0x1ED)[0] for s, _ in self.recs]
        out['flag_after'] = e.dsb(0x9CFE)
        return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 800
    o = AgingOracle(gamedir)
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': ['tpov_005f:03e1'], 'cases': res},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
