#!/usr/bin/env python3
"""Pools of Darkness v1.10: the end of round tpov_005f:0fdc (OVR 0x9246) run whole under unicorn (por_emu.py) on
made-up creature lists with its callees trapped and logged, for GoldBox.Core's PodEndOfRoundProgramTests
(docs/re/pod-combat.md section 5).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    pod_endround_oracle.py GAMEDIR [N, default 700] > endround.json

Each case: 1..8 creatures (510-byte records linked at +0x1E3 from DS:9CF2: status +0x1ED, in play +0x1EE, side
+0x1EF, HP +0x1FC / maximum +0xB2) with 0x16-byte combat records (+0x0D rounds dying, +0x12 not-party); the round
counter DS:AE8D, the limit DS:AE8E, the demo flag DS:880E, the arena DS:A6E0 (view origin +2 / +3). Trapped and
logged: the clock tpov_00b2:02e7, the cloud handler tpov_00e2:237b, the class dispatch tpov_00e2:04dd (writes the
case's changes), the terrain check tpov_00e2:0caf (its two flags; writes the case's changes), the row-24 message
tpov_00ec:1aac, the view tpov_0135:0a4d, the yes / no question tpov_0108:2254 (answers the case's key). Run as they
are: the HP percentage tpov_00a1:2939, the dying check tpov_00ec:33e6(0), the team count tpov_00ec:2a17. Out: the log,
the done flag, the statuses, the combat records, the counter, DS:AED9, the team counts. Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC, CREC = 0x1FE, 0x16
END_ROUND = 0x9246                     # tpov_005f:0fdc
E_CLOCK, E_CLOUD, E_TRIG, E_TERRAIN = 0x27AF4, 0x33B8B, 0x31CED, 0x324BF
E_PRINT, E_VIEW, E_ASK = 0x3594A, 0x3EF42, 0x3B66D
LIST, SEED, ROUND, LIMIT, DEMO, HPPCT, TEAMS, ARENA = 0x9CF2, 0x7DD8, 0xAE8D, 0xAE8E, 0x880E, 0xAED9, 0xA7CE, 0xA6E0
NEXT, COMBAT = 0x1E3, 0x1E7


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def cases(n):
    rng = random.Random(0x0D0FDC)
    out = []
    for _ in range(n):
        count = rng.randint(1, 8)
        recs, crs, trig, terr = [], [], {}, {}
        for i in range(count):
            hp = rng.getrandbits(8) if rng.random() < 0.8 else 0
            # [status +0x1ED, in play +0x1EE, side +0x1EF, HP +0x1FC, maximum HP +0xB2]
            recs.append([rng.choice([0, 0, 4, 5, 5, 5, 6, 7, 8, 9]), rng.choice([0, 1, 1]), rng.choice([0, 0, 1, 1]), hp,
                         rng.choice([rng.getrandbits(8), 0, hp])])
            cr = bytearray(rng.getrandbits(8) for _ in range(CREC))
            cr[0x12] = rng.choice([0, 0, 1])
            cr[0x0D] = rng.choice([rng.randint(0, 12), 9, 8, 0xFF])
            crs.append(cr.hex())
            if rng.random() < 0.15:  # class 0x13 makes the creature dying, or stands it up
                trig['19:%d' % i] = [['r', 0x1ED, rng.choice([5, 0])]]
            if rng.random() < 0.15:  # the terrain check takes it out of play, dead or dying
                terr[str(i)] = [['r', 0x1EE, 0], ['r', 0x1ED, rng.choice([6, 5])]]
        if rng.random() < 0.4:  # the enemy side gone (the continue question), or the party side
            side = rng.choice([1, 1, 0])
            for r in recs:
                if r[2] == side:
                    r[1] = 0
        rnd = rng.getrandbits(8)
        out.append({'seed': rng.getrandbits(32), 'records': recs, 'combat': crs, 'trig': trig, 'terr': terr,
                    'round': rnd, 'limit': rng.choice([(rnd + 1) & 0xFF, (rnd + 2) & 0xFF, (rnd + 9) & 0xFF,
                                                       rng.getrandbits(8)]),
                    'demo': rng.choice([0, 0, 1]), 'answer': rng.choice([0x59, 0x4E]), 'done_in': rng.choice([0, 0, 7])})
    return out


class EndOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise RuntimeError('not PoD v1.10 (data segment %#x)' % e.dseg)
        self.ds0 = e.rb(e.ds(0), 0x10000)
        e.trap_ovr(E_CLOCK, lambda e: self._log(e, ['clock', e.arg(2) & 0xFF, e.arg(0) & 0xFF], 4))
        e.trap_ovr(E_CLOUD, lambda e: self._log(e, ['cloud', e.arg(0) & 0xFF], 2))
        e.trap_ovr(E_TRIG, self._trigger)
        e.trap_ovr(E_TERRAIN, self._terrain)
        e.trap_ovr(E_PRINT, lambda e: self._log(e, ['print'], 0))
        e.trap_ovr(E_VIEW, lambda e: self._log(e, ['view', e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF,
                                                   e.arg(0) & 0xFF], 8))
        e.trap_ovr(E_ASK, lambda e: self._log(e, ['ask'], 6, self.case['answer']))

    def _log(self, e, entry, nbytes, ax=None):
        self.log.append(entry)
        e.pop_ret(nbytes, ax)

    def _who(self, seg, off):
        return self.index.get((seg, off), -1)

    def _apply(self, writes, i):
        for where, off, v in writes:
            seg, o = self.combats[i] if where == 'c' else self.recs[i]
            self.e.wb(seg * 16 + o + off, [v & 0xFF])

    def _trigger(self, e):
        # tpov_00e2:04dd(var creature, class), retf 6
        poff, pseg = e.arg(0), e.arg(2)
        off, seg = struct.unpack('<HH', e.rb(pseg * 16 + poff, 4))
        i, tid = self._who(seg, off), e.arg(4) & 0xFF
        self.log.append(['trig', tid, i])
        self._apply(self.case['trig'].get('%d:%d' % (tid, i), []), i)
        e.pop_ret(6)

    def _terrain(self, e):
        # tpov_00e2:0caf: pushed (creature, 0, 1); Ghidra's (param_1, param_2, creature) = (last pushed, ..., first),
        # so param_1 is arg(0), param_2 arg(2), the creature arg(4) / arg(6); retf 8
        i = self._who(e.arg(6), e.arg(4))
        self.log.append(['terrain', e.arg(0) & 0xFF, e.arg(2) & 0xFF, i])
        self._apply(self.case['terr'].get(str(i), []), i)
        e.pop_ret(8)

    def run(self, case):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(0), self.ds0)
        self.case, self.log, self.recs, self.combats, self.index = case, [], [], [], {}
        for r, c in zip(case['records'], case['combat']):
            rec, cr = e.alloc(REC), e.alloc(CREC)
            data = bytearray(REC)
            data[0x1ED], data[0x1EE], data[0x1EF], data[0x1FC], data[0xB2] = r
            data[COMBAT:COMBAT + 4] = struct.pack('<HH', cr[1], cr[0])
            e.wb(rec[0] * 16, data)
            e.wb(cr[0] * 16, bytes.fromhex(c))
            self.index[rec] = len(self.recs)
            self.recs.append(rec)
            self.combats.append(cr)
        for i, rec in enumerate(self.recs):
            nxt = self.recs[i + 1] if i + 1 < len(self.recs) else (0, 0)
            e.wb(rec[0] * 16 + NEXT, struct.pack('<HH', nxt[1], nxt[0]))
        e.set_dsptr(LIST, self.recs[0])
        ar = e.alloc(0x10)
        e.wb(ar[0] * 16, [0, 0, 0x11, 0x07])
        e.set_dsptr(ARENA, ar)
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        e.set_dsb(ROUND, case['round'])
        e.set_dsb(LIMIT, case['limit'])
        e.set_dsb(DEMO, case['demo'])
        e.set_dsb(HPPCT, 0xEE)
        e.set_dsb(0x5362, 0x59)     # the yes key (set at run time from the text)
        done = e.alloc(2)
        e.wb(done[0] * 16, [case['done_in']])
        e.call(END_ROUND, [done[0], done[1]])
        out = dict(case)
        out['log'] = self.log
        out['done'] = e.rb(done[0] * 16)[0]
        out['round_after'] = e.dsb(ROUND)
        out['hp_percent'] = e.dsb(HPPCT)
        out['teams'] = [e.dsb(TEAMS), e.dsb(TEAMS + 1)]
        out['combat_after'] = [e.rb(s * 16, CREC).hex() for s, _ in self.combats]
        out['status_after'] = [e.rb(s * 16 + 0x1ED)[0] for s, _ in self.recs]
        out['yes_key'] = e.dsb(0x5362)
        return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 700
    o = EndOracle(gamedir)
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': ['tpov_005f:0fdc', 'tpov_00a1:2939',
              'tpov_00ec:33e6', 'tpov_00ec:2a17'], 'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
