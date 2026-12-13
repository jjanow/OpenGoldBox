#!/usr/bin/env python3
"""Pools of Darkness v1.10: the fight loop tpov_005f:010e (OVR 0x8378) run whole under unicorn (por_emu.py) on made-up
fights, for GoldBox.Core's PodFightLoopProgramTests (docs/re/pod-combat.md section 5).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    pod_fightloop_oracle.py GAMEDIR [N, default 600] > fightloop.json

Each case: 1..7 creatures (510-byte records linked at +0x1E3 from DS:9CF2: status +0x1ED, in play +0x1EE, side
+0x1EF) with 0x16-byte combat records (+3 the initiative), the round counter DS:AE8D and limit DS:AE8E (the start is
trapped, so the case sets them), DS:9CFE (the ageing flag), DS:880E (demo), RandSeed. Run as they are: the team count
tpov_00ec:2a17, the turn order :0707, the end of round :0fdc with its HP percentage and dying check. Trapped and
logged: tpov_00a1:4943, the fight start tpov_0065:1c1e (it counts the teams as tpov_00ec:2a17 does), the class
dispatch tpov_00e2:04dd, the round start tpov_00a1:0000, the turn :086f (the case's ``kills`` take a creature out of
play at a given turn), the end of round's clock, cloud call, terrain check, dying line, view and question (answers
from the case's list, then No), the ageing :03e1 and the clean-up :0000. Out: the log, the counter, DS:880C,
DS:8815, the global byte 0x2D, the teams. Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC, CREC = 0x1FE, 0x16
LOOP = 0x8378                                   # tpov_005f:010e
UNIT = 0x826A                                   # tpov_005f:0000 (the unit's start in GAME.OVR)
T_PRE, T_START, T_TRIG, T_RS = 0x22F85, 0xD304, 0x31CED, 0x1E642   # tpov_00a1:4943, tpov_0065:1c1e, tpov_00e2:04dd, tpov_00a1:0000
T_CLOCK, T_CLOUD, T_TERRAIN, T_PRINT, T_VIEW, T_ASK = 0x27AF4, 0x33B8B, 0x324BF, 0x3594A, 0x3EF42, 0x3B66D
LIST, SEED, ROUND, LIMIT, DEMO, AGEING, GLOBALS, TEAMS, ARENA = (0x9CF2, 0x7DD8, 0xAE8D, 0xAE8E, 0x880E, 0x9CFE,
                                                                0x87F8, 0xA7CE, 0xA6E0)
NEXT, COMBAT = 0x1E3, 0x1E7


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def cases(n):
    rng = random.Random(0x0D010E)
    out = []
    for _ in range(n):
        count = rng.randint(1, 7)
        recs = []
        for i in range(count):
            # [status, in play, side, initiative]
            recs.append([rng.choice([0, 0, 0, 5, 6]), rng.choice([1, 1, 1, 1, 0]), i % 2 if rng.random() < 0.8 else rng.choice([0, 1]),
                         rng.choice([rng.randint(1, 19), 0, rng.randint(1, 10)])])
        turns = rng.randint(1, 30)
        kills = {}
        for _ in range(rng.choice([0, 1, 2, 3, 5])):
            kills[str(rng.randrange(turns))] = rng.randrange(count)
        out.append({'records': recs, 'kills': kills, 'round': 0, 'limit': rng.choice([1, 2, 3, 4, 6]),
                    'ageing': rng.choice([0, 1]), 'demo': rng.choice([0, 0, 1]),
                    'answers': [rng.choice([0x59, 0x4E]) for _ in range(rng.choice([0, 1, 2, 3]))],
                    'seed': rng.getrandbits(32)})
    return out


class LoopOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise RuntimeError('not PoD v1.10 (data segment %#x)' % e.dseg)
        self.ds0 = e.rb(e.ds(0), 0x10000)
        e.trap_ovr(T_PRE, lambda e: self._log(e, ['pre'], 0))
        e.trap_ovr(T_START, self._start)
        e.trap_ovr(T_TRIG, self._trigger)
        e.trap_ovr(T_RS, lambda e: self._log(e, ['rs', self._who(e.arg(2), e.arg(0))], 4))
        e.trap_ovr(UNIT + 0x086F, self._turn)
        e.trap_ovr(UNIT + 0x03E1, lambda e: self._log(e, ['age'], 0))
        e.trap_ovr(UNIT, lambda e: self._log(e, ['clean'], 0))
        e.trap_ovr(T_CLOCK, lambda e: self._log(e, ['clock'], 4))
        e.trap_ovr(T_CLOUD, lambda e: self._log(e, ['cloud'], 2))
        e.trap_ovr(T_TERRAIN, lambda e: self._log(e, ['terrain', self._who(e.arg(6), e.arg(4))], 8))
        e.trap_ovr(T_PRINT, lambda e: self._log(e, ['print'], 0))
        e.trap_ovr(T_VIEW, lambda e: self._log(e, ['view'], 8))
        e.trap_ovr(T_ASK, self._ask)

    def _log(self, e, entry, nbytes, ax=None):
        self.log.append(entry)
        e.pop_ret(nbytes, ax)

    def _who(self, seg, off):
        return self.index.get((seg, off), -1)

    def _teams(self):
        t = [0, 0, 0]
        for (s, _) in self.recs:
            r = self.e.rb(s * 16 + 0x1EE, 2)
            if r[0]:
                t[r[1] if r[1] < 3 else 2] += 1
        self.e.set_dsb(TEAMS, t[0])
        self.e.set_dsb(TEAMS + 1, t[1])

    def _start(self, e):
        self.log.append(['start'])
        self._teams()
        e.pop_ret(0)

    def _trigger(self, e):
        poff, pseg = e.arg(0), e.arg(2)
        off, seg = struct.unpack('<HH', e.rb(pseg * 16 + poff, 4))
        self.log.append(['trig', e.arg(4) & 0xFF, self._who(seg, off)])
        e.pop_ret(6)

    def _turn(self, e):
        i = self._who(e.arg(2), e.arg(0))
        self.log.append(['turn', i])
        k = self.case['kills'].get(str(self.turns))
        self.turns += 1
        if k is not None:
            s, _ = self.recs[k]
            e.wb(s * 16 + 0x1EE, [0])
        e.pop_ret(4)

    def _ask(self, e):
        self.log.append(['ask'])
        a = self.answers.pop(0) if self.answers else 0x4E
        e.pop_ret(6, a)

    def run(self, case):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(0), self.ds0)
        self.case, self.log, self.recs, self.index, self.turns = case, [], [], {}, 0
        self.answers = list(case['answers'])
        for st, inplay, side, init in case['records']:
            rec, cr = e.alloc(REC), e.alloc(CREC)
            data = bytearray(REC)
            data[0x1ED], data[0x1EE], data[0x1EF] = st, inplay, side
            data[0xB2] = data[0x1FC] = 10
            data[COMBAT:COMBAT + 4] = struct.pack('<HH', cr[1], cr[0])
            e.wb(rec[0] * 16, data)
            c = bytearray(CREC)
            c[3] = init
            c[0x12] = 1
            e.wb(cr[0] * 16, c)
            self.index[rec] = len(self.recs)
            self.recs.append(rec)
        for i, rec in enumerate(self.recs):
            nxt = self.recs[i + 1] if i + 1 < len(self.recs) else (0, 0)
            e.wb(rec[0] * 16 + NEXT, struct.pack('<HH', nxt[1], nxt[0]))
        e.set_dsptr(LIST, self.recs[0])
        g = e.alloc(0x100)
        e.wb(g[0] * 16 + 0x2D, [0x03])
        e.set_dsptr(GLOBALS, g)
        ar = e.alloc(0x10)
        e.set_dsptr(ARENA, ar)
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        e.set_dsb(ROUND, case['round'])
        e.set_dsb(LIMIT, case['limit'])
        e.set_dsb(DEMO, case['demo'])
        e.set_dsb(AGEING, case['ageing'])
        e.set_dsb(0x5362, 0x59)
        e.set_dsb(0x8815, 0)
        e.call(LOOP)
        out = dict(case)
        out['log'] = self.log
        out['round_after'] = e.dsb(ROUND)
        out['mode'] = e.dsb(0x880C)
        out['ds8815'] = e.dsb(0x8815)
        out['g2d'] = e.rb(g[0] * 16 + 0x2D)[0]
        out['teams'] = [e.dsb(TEAMS), e.dsb(TEAMS + 1)]
        return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 600
    o = LoopOracle(gamedir)
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': ['tpov_005f:010e', 'tpov_005f:0707',
              'tpov_005f:0fdc', 'tpov_00ec:2a17'], 'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
