#!/usr/bin/env python3
"""Champions of Krynn v1.2: the camp's rest loop tpov_00af:0e3e with its display flag 0 (as FIX calls it) run by the
program itself (cok_oracle.py, unicorn) on made-up parties, for CokCampRestProgramTests (lane s221 K1).

    python3 -P -E cok_camprest_oracle.py [GAMEDIR] OUT.json [N]

Run as they are: the loop :0e3e, the rest-time step :05ee with its carry :0517 and the clock carry :0459, the clock
:0549 (seven words at the area buffer DS:4B28 + 0x18C, $4BC6) with the moons, the effect timeout :0171 (empty effect
lists), the heal tick :09f0 with the heal tpov_00db:21ea, the preparation ticks :0c9c / :0d52 and the memorise
finish :0aaf (the scribe finish :0b71 on members with no items). The interruption cells are [DS:4B2C] + 0x5A4 /
+0x5A6 ($7ED2 / $7ED3) with the interval count DS:4B53; the heal count is DS:7136, the preparation timers DS:712E..
Trapped and logged: the dice tpov_00db:1216 (scripted draws), the spell message tpov_00ba:57eb (who, spell), the text
routine 0:5563 (``healed`` while DS:7136 is past 0x11F, else ``interrupted``), the party list tpov_00e6:07ba; trapped
silent: the rest-time display :0764, the redraw tpov_00e6:196a, 0:5d5b, 0:5d70 and the moon icon OVR 0x4195A.
Nothing from the game is stored: records are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu  # noqa: E402
from por_emu import Emu  # noqa: E402

REST_TIME, HEAL_COUNT, TIMERS, INTERVAL, FIGHT = 0x7120, 0x7136, 0x712E, 0x4B53, 0x4B49
AREA_PTR, VIEW_PTR = 0x4B28, 0x4B2C
CLOCK, PHASE, COUNTER = 0x18C, 0x3F2, 0x3F8
SAFE, PERCENT, COUNT = 0x5A4, 0x5A6, 0x67C
ICON = 0x4195A
POINTERS = [(0xE3, 4), (0x143, 4), (0x147, 0x34), (0x17F, 4), (0x183, 4)]


def record(rng):
    r = bytearray(rng.randrange(256) for _ in range(0x199))
    for off, n in POINTERS:
        r[off:off + n] = bytes(n)
    r[0x188] = rng.choice([0, 0, 0, 0, 1, rng.randrange(256)])
    r[0x189] = rng.choice([0, 1, 1, 1])
    hpmax = rng.randrange(1, 90)
    r[0x62] = hpmax
    r[0x197] = rng.choice([hpmax, 0, max(0, hpmax - rng.randrange(1, 20)), rng.randrange(256)])
    r[0x58] = rng.choice([0, 0, 0, 1, 2, rng.randrange(1, 8), rng.randrange(256)])
    for k in range(58):
        # pending ids (+0x80) within CoK's spells 1..0x6B (a higher id reads past the level table DS:31B4)
        r[0x1E + k] = rng.choice([0, 0, 0, rng.randrange(1, 0x6C), rng.randrange(1, 0x6C) | 0x80, 0x80,
                                  rng.randrange(0x80)])
    return r


class Oracle:
    def __init__(self, game):
        self.game = game
        self.fresh()

    def fresh(self):
        self.e = e = CokEmu(self.game)
        udb, ue6, uaf, uba = (e.stubs[u][0] for u in (0xDB, 0xE6, 0xAF, 0xBA))
        self.uaf = uaf
        e.trap_ovr(udb + 0x1216, self._dice)
        e.trap_ovr(uba + 0x57EB, self._spellmsg)
        e.trap_ovr(ue6 + 0x07BA, self._list)
        e.trap_ovr(ue6 + 0x196A, Emu.ret(0))
        e.trap_ovr(uaf + 0x0764, Emu.ret(2))
        e.trap_ovr(ICON, Emu.ret(10))
        e.trap_start(0, 0x5563, self._text)
        e.trap_start(0, 0x5D5B, Emu.ret(0))
        e.trap_start(0, 0x5D70, Emu.ret(8))
        self.log, self.rng = [], None

    def _who(self, seg, off):
        return self.e.ptrs.index((seg, off)) if (seg, off) in self.e.ptrs else -1

    def _dice(self, em):
        sides, count = em.arg(0) & 0xFF, em.arg(2) & 0xFF
        d = [self.rng.randrange(1, sides + 1) if sides else 0 for _ in range(count)]
        self.log.append(['dice', sides, count, d])
        em.pop_ret(4, sum(d) & 0xFF)

    def _spellmsg(self, em):
        # tpov_00ba:57eb(rec far, text far, spell byte), pushed in that order: arg(0) the spell, arg(6)/arg(8) the record
        self.log.append(['mem', self._who(em.arg(8), em.arg(6)), em.arg(0) & 0xFF])
        em.pop_ret(10)

    def _text(self, em):
        self.log.append(['healed' if em.dsw(HEAL_COUNT) > 0x11F else 'interrupted'])
        em.pop_ret(12)

    def _list(self, em):
        self.log.append(['list'])
        em.pop_ret(4)

    def trial(self, rng):
        recs = [record(rng) for _ in range(rng.choice([1, 2, 3, 4, 5, 6, 6]))]
        e = self.e
        e.place([bytes(r) for r in recs])
        e.set_dsb(FIGHT, 0)
        area = e.alloc(0x800)
        e.set_dsptr(AREA_PTR, area)
        alin = area[0] * 16 + area[1]
        view = e.alloc(0x800)
        e.set_dsptr(VIEW_PTR, view)
        vlin = view[0] * 16 + view[1]
        clock = [rng.randrange(10), rng.randrange(10), rng.randrange(6), rng.randrange(24), rng.randrange(30),
                 rng.randrange(12), rng.randrange(256)]
        ph = [rng.randrange(4) for _ in range(3)]
        ct = [rng.randrange(10) for _ in range(3)]
        e.wb(alin + CLOCK, struct.pack('<7H', *clock))
        e.wb(alin + PHASE, struct.pack('<3H', *ph))
        e.wb(alin + COUNTER, struct.pack('<3H', *ct))
        safe = rng.choice([0, 0, 1, rng.randrange(1, 20), 96, rng.randrange(300)])
        pct = rng.choice([0, 5, 10, 50, 100, rng.randrange(256)])
        e.wb(vlin + SAFE, struct.pack('<H', safe))
        e.wb(vlin + PERCENT, struct.pack('<H', pct))
        e.wb(vlin + COUNT, bytes([len(recs)]))
        rt = [0, rng.choice([0, 5, rng.randrange(10)]), rng.randrange(6), rng.choice([0, 1, rng.randrange(24)]),
              rng.choice([0, 0, 0, 1, 2]), 0, 0]
        for k, w in enumerate(rt):
            e.set_dsw(REST_TIME + 2 * k, w)
        heal = rng.choice([0, rng.randrange(0x120), 0x11F - rng.randrange(30)])
        interval = rng.randrange(max(1, safe) + 1)
        e.set_dsw(HEAL_COUNT, heal)
        e.set_dsw(INTERVAL, interval)
        self.rng = random.Random(rng.randrange(1 << 30))
        self.log = []
        out = dict(recs=[r.hex() for r in recs], restTime=rt, clock=clock, phases=ph, counters=ct, safe=safe,
                   percent=pct, heal=heal, interval=interval)
        try:
            res = e.run(self.uaf + 0x0E3E, args=[0], limit=50_000_000)
        except Exception as x:  # noqa: BLE001
            out['error'] = str(x)[:160]
            out['log'] = self.log
            return out
        out['out'] = dict(recs=[e.rb(e.rec_lin(i), 0x199).hex() for i in range(len(recs))],
                          ax=res['ax'] & 0xFF,
                          restTime=[e.dsw(REST_TIME + 2 * k) for k in range(7)],
                          clock=list(struct.unpack('<7H', e.rb(alin + CLOCK, 14))),
                          phases=list(struct.unpack('<3H', e.rb(alin + PHASE, 6))),
                          counters=list(struct.unpack('<3H', e.rb(alin + COUNTER, 6))),
                          heal=e.dsw(HEAL_COUNT), interval=e.dsw(INTERVAL),
                          timers=list(e.rb(e.ds(TIMERS), len(recs))), log=self.log)
        return out


def main():
    a = sys.argv[1:]
    n = int(a.pop()) if a and a[-1].isdigit() else 300
    out = a.pop()
    game = a[0] if a else None
    rng = random.Random(0x0E3E)
    o = Oracle(game)
    trials = []
    for _ in range(n):
        t = o.trial(rng)
        trials.append(t)
        if 'error' in t:
            o.fresh()
    with open(out, 'w') as f:
        json.dump(dict(source='cok_camprest_oracle.py', trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials;', sum('error' in t for t in trials), 'errors')
    for t in trials:
        if 'error' in t:
            print(t['error'])
            break


if __name__ == '__main__':
    main()
