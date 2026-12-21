#!/usr/bin/env python3
"""Champions of Krynn v1.2: the camp's FIX (tpov_009a:2b44 and its routines :270e :272e :27e9 :289b :28f9 :2a8c) run
by the program itself (cok_oracle.py, unicorn) on made-up parties, for CokCampFixProgramTests (lane s221 K1).

    python3 -P -E cok_campfix_oracle.py [GAMEDIR] OUT.json [N]

Kinds (one table):
- ``okay``: tpov_009a:270e(frame, c) on a random record: AL (status +0x188 = 0).
- ``missing``: tpov_009a:289b(frame) on a random party: AX, the sum of max HP +0x62 minus HP +0x197.
- ``fix``: tpov_009a:2b44(var flag) on a random party of 1..6 0x199-byte records (status, in play, HP, max HP, the
  memorised bytes +0x1E..+0x57 with cure ids 3 / 0x3A / 0x47, the cleric slots +0x11C / +0x11F / +0x120), the rest
  time DS:7120 (7 words) and the rest's answer. Run as they are: FIX's own routines, the heal tpov_00db:21ea, Move.
  Trapped and logged: the dice tpov_00db:1216 (scripted draws, logged), the rest loop tpov_00af:0e3e (the rest time
  it is given; answers the trial's flag), the party list tpov_00e6:07ba and tpov_00e6:2d75. Out: the records, the
  flag, the rest time after and the log. A trial that stops (the byte divide by 0 in :28f9) keeps its error.
The fight flag DS:4B49 is 0 (the camp). Nothing from the game is stored: records are random bytes, the output is the
program's answers.
"""
import json
import random
import struct
import sys
import os

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu  # noqa: E402

REST_TIME = 0x7120
FIGHT = 0x4B49
CURES = [3, 0x3A, 0x47]
POINTERS = [(0xE3, 4), (0x143, 4), (0x147, 0x34), (0x17F, 4), (0x183, 4)]


def record(rng):
    r = bytearray(rng.randrange(256) for _ in range(0x199))
    for off, n in POINTERS:
        r[off:off + n] = bytes(n)
    r[0x188] = rng.choice([0, 0, 0, 0, 0, 1, 4, 5, 6, 7, 8, rng.randrange(256)])
    r[0x189] = rng.choice([0, 1, 1, 1])
    hpmax = rng.choice([rng.randrange(1, 90), rng.randrange(256)])
    r[0x62] = hpmax
    r[0x197] = rng.choice([hpmax, hpmax, 0, rng.randrange(256), max(0, hpmax - rng.randrange(1, 40))])
    for k in range(58):
        r[0x1E + k] = rng.choice([0, 0, 0, 0, rng.choice(CURES), rng.choice(CURES), rng.choice(CURES) | 0x80,
                                  rng.randrange(256)])
    for o in (0x11C, 0x11D, 0x11E, 0x11F, 0x120):
        r[o] = rng.choice([0, 0, 0, rng.randrange(1, 5), rng.randrange(1, 10), rng.randrange(256)])
    return r


def party(rng):
    recs = [record(rng) for _ in range(rng.choice([1, 2, 3, 4, 5, 6, 6]))]
    if rng.random() < 0.1:
        for r in recs:
            r[0x197] = r[0x62]
    return recs


class Oracle:
    def __init__(self, game):
        self.game = game
        self.fresh()

    def fresh(self):
        self.e = e = CokEmu(self.game)
        u9a, udb, ue6, uaf = (e.stubs[u][0] for u in (0x9A, 0xDB, 0xE6, 0xAF))
        self.u9a = u9a
        e.trap_ovr(udb + 0x1216, self._dice)
        e.trap_ovr(uaf + 0x0E3E, self._rest)
        e.trap_ovr(ue6 + 0x07BA, self._list)
        e.trap_ovr(ue6 + 0x2D75, self._2d75)
        self.log, self.rng, self.rests = [], None, []

    def _who(self, seg, off):
        return self.e.ptrs.index((seg, off)) if (seg, off) in self.e.ptrs else -1

    def _dice(self, em):
        sides, count = em.arg(0) & 0xFF, em.arg(2) & 0xFF
        d = [self.rng.randrange(1, sides + 1) if sides else 0 for _ in range(count)]
        self.log.append(['dice', sides, count, d])
        em.pop_ret(4, sum(d) & 0xFF)

    def _rest(self, em):
        flag = self.rests.pop(0) if self.rests else 0
        self.log.append(['rest', em.arg(0) & 0xFF, [em.dsw(REST_TIME + 2 * k) for k in range(7)], flag])
        em.pop_ret(2, flag)

    def _list(self, em):
        self.log.append(['list', self._who(em.arg(2), em.arg(0))])
        em.pop_ret(4)

    def _2d75(self, em):
        self.log.append(['2d75'])
        em.pop_ret(0)

    def okay(self, rng):
        r = record(rng)
        e = self.e
        e.place([bytes(r)])
        res = e.run(self.u9a + 0x270E, args=e.ptr_args(0) + [0xFF00])
        return dict(kind='okay', recs=[r.hex()], ax=res['ax'] & 0xFF)

    def missing(self, rng):
        recs = party(rng)
        e = self.e
        e.place([bytes(r) for r in recs])
        res = e.run(self.u9a + 0x289B, args=[0xFF00])
        return dict(kind='missing', recs=[r.hex() for r in recs], ax=res['ax'])

    def fix(self, rng):
        recs = party(rng)
        e = self.e
        e.place([bytes(r) for r in recs])
        e.set_dsb(FIGHT, 0)
        rt = [rng.choice([0, 0, rng.randrange(10), rng.randrange(60)]) for _ in range(7)]
        for k, w in enumerate(rt):
            e.set_dsw(REST_TIME + 2 * k, w)
        self.rng = random.Random(rng.randrange(1 << 30))
        self.rests = [rng.choice([0, 0, 0, 1])]
        rest = self.rests[0]
        self.log = []
        flag = e.alloc(4)
        e.wb(flag[0] * 16 + flag[1], b'\x5a')
        out = dict(kind='fix', recs=[r.hex() for r in recs], restTime=rt, rest=rest)
        try:
            e.run(self.u9a + 0x2B44, args=[flag[0], flag[1]], limit=2_000_000)
        except Exception as x:  # noqa: BLE001
            out['error'] = str(x)[:120]
            out['log'] = self.log
            return out
        out['out'] = dict(recs=[e.rb(e.rec_lin(i), 0x199).hex() for i in range(len(recs))],
                          flag=e.rb(flag[0] * 16 + flag[1])[0],
                          restTime=[e.dsw(REST_TIME + 2 * k) for k in range(7)], log=self.log)
        return out


def main():
    a = sys.argv[1:]
    n = int(a.pop()) if a and a[-1].isdigit() else 300
    out = a.pop()
    game = a[0] if a else None
    rng = random.Random(0x2B44)
    o = Oracle(game)
    trials = []
    for kind, count in (('okay', 60), ('missing', 100), ('fix', n)):
        for _ in range(count):
            t = getattr(o, kind)(rng)
            trials.append(t)
            if 'error' in t:
                o.fresh()
    with open(out, 'w') as f:
        json.dump(dict(source='cok_campfix_oracle.py', trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials;', sum('error' in t for t in trials), 'errors')


if __name__ == '__main__':
    main()
