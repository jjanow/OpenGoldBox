#!/usr/bin/env python3
"""Pools of Darkness v1.10: the fight's clean-up tpov_005f:0000 (OVR 0x826A) run whole under unicorn (por_emu.py) on
made-up lists, for GoldBox.Core's PodFightEndProgramTests (docs/re/pod-combat.md section 5).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    pod_cleanup_oracle.py GAMEDIR [N, default 600] > cleanup.json

Each case: 1..8 creatures (510-byte records linked at +0x1E3 from DS:9CF2, status +0x1ED), the effect ids each bears
(the effect search tpov_00ec:27c1 trapped: it answers from them), the other side's count DS:A7CF, 0..3 cloud entries
on DS:AE5D (next +4). Trapped: the dropped-effects removal tpov_00e2:15a0 (logged), FreeMem root 0825:0254 (logged
sizes), the list reset root 01C3:1A83 and the art free tpov_013e:0101. Out: the statuses, the log, DS:AE5D, DS:A6E0,
DS:AB3E. Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1FE
CLEANUP = 0x826A                     # tpov_005f:0000
T_EFFECT, T_DROP, T_ART = 0x3665F, 0x32DB0, 0x3FE68   # tpov_00ec:27c1, tpov_00e2:15a0, tpov_013e:0101
LIST, TEAMS, CLOUDS, ARENA = 0x9CF2, 0xA7CE, 0xAE5D, 0xA6E0


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def cases(n):
    rng = random.Random(0x0D0000)
    out = []
    for _ in range(n):
        recs = []
        for _ in range(rng.randint(1, 8)):
            recs.append({'status': rng.choice([0, 0, 0, 1, 3, 4, 5, 6]),
                         'effects': rng.sample([0x0B, 0x0B, 0x4D, 0x1E, 0x10], rng.choice([0, 1, 1, 2]))})
        out.append({'records': recs, 'enemies': rng.choice([0, 1, 1, 2, 3, 9]), 'clouds': rng.choice([0, 1, 3])})
    return out


class CleanupOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise RuntimeError('not PoD v1.10 (data segment %#x)' % e.dseg)
        self.ds0 = e.rb(e.ds(0), 0x10000)
        e.trap_ovr(T_EFFECT, self._effect)
        e.trap_ovr(T_DROP, lambda e: (self.log.append(['drop', self._who(e.arg(2), e.arg(0))]), e.pop_ret(4)))
        e.trap_ovr(T_ART, lambda e: e.pop_ret(2))
        e.trap_start(0x825, 0x254, lambda e: (self.log.append(['free', e.arg(0)]), e.pop_ret(6)))
        e.trap_start(0x1C3, 0x1A83, lambda e: e.pop_ret(4))

    def _who(self, seg, off):
        return self.index.get((seg, off), -1)

    def _effect(self, em):
        # tpov_00ec:27c1(creature far, id, var buffer far), retf 10
        i, eid = self._who(em.arg(8), em.arg(6)), em.arg(4) & 0xFF
        em.pop_ret(10, 1 if eid in self.case['records'][i]['effects'] else 0)

    def run(self, case):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(0), self.ds0)
        self.case, self.log, self.recs, self.index = case, [], [], {}
        for r in case['records']:
            rec = e.alloc(REC)
            d = bytearray(REC)
            d[0x1ED] = r['status']
            e.wb(rec[0] * 16, d)
            self.index[rec] = len(self.recs)
            self.recs.append(rec)
        for i, rec in enumerate(self.recs):
            nxt = self.recs[i + 1] if i + 1 < len(self.recs) else (0, 0)
            e.wb(rec[0] * 16 + 0x1E3, struct.pack('<HH', nxt[1], nxt[0]))
        e.set_dsptr(LIST, self.recs[0])
        e.set_dsb(TEAMS + 1, case['enemies'])
        prev = (0, 0)
        for _ in range(case['clouds']):
            c = e.alloc(0x1F)
            e.wb(c[0] * 16 + 4, struct.pack('<HH', prev[1], prev[0]))
            prev = c
        e.set_dsptr(CLOUDS, prev)
        e.set_dsptr(ARENA, e.alloc(0x10))
        e.call(CLEANUP)
        out = dict(case)
        out['status_after'] = [e.rb(s * 16 + 0x1ED)[0] for s, _ in self.recs]
        out['log'] = self.log
        out['clouds_after'] = list(e.dsptr(CLOUDS))
        out['arena_after'] = list(e.dsptr(ARENA))
        out['ab3e'] = [e.dsw(0xAB3E), e.dsw(0xAB40)]
        return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 600
    o = CleanupOracle(gamedir)
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': ['tpov_005f:0000'], 'cases': res},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
