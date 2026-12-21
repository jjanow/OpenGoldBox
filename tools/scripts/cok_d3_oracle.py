#!/usr/bin/env python3
"""CoK v1.2 routines of lane s221-D3 run under emulation (cok_oracle.py) on random records, for CokD3OracleTests.

    python3 -P -E cok_d3_oracle.py [GAMEDIR] OUT.json

Parts (each trial a JSON object with "part"):
- heal: tpov_00db:21ea(flag, amount, c) run as it is on a random record (status +0x188, HP +0x197, max +0x62, in play
  +0x189) with DS:4B49 0 or 5; the answer (al) and the record bytes changed.
- spell: the spell routines tpov_00ba:20f8 (ids 10, 106 Charm Person), :2877 (28), :418e (68 Poison), :42f3 (81 Charm
  Monsters) and :2616 (23, 49, 94 Hold Person) with the caster current (record 0) and 1..4 targets (records 1..n) in
  DS:6FEA / DS:6FEB. Held at the trapped calls, logged in order with their arguments:
  resolution tpov_00ba:1071 (element, damage, removal, strength, spell), casting level tpov_00e6:29fe (the trial's
  level), duration tpov_00ba:0f78 (the trial's minutes), effect search tpov_00e6:2447 (id, creature; found when the
  trial's 20f7 call for that creature added the effect, or by the trial's "charmed" set when 20f7 is not reached),
  handler call tpov_00db:01a8 (id, creature, removed), trigger class tpov_00db:057c (class, creature), saving throw
  tpov_00db:113a (type, modifier, creature; answers the trial's scripted result), add with message tpov_00db:20f7
  (saved, save byte, removal, level, minutes, effect, creature), the unaffected line tpov_00e6:1883, the flight
  tpov_00e6:1b5b / :1ba6, tpov_0116:0bcb / :0bf3 (positions) and START 0x7EA0. tpov_00ba:1cbd (the CoK hold-targets
  loop, Curse's :1b24) runs for real under :42f3 and :2616. The spell's 16 table bytes (DS:31B3 + 16 id) are given.
- cloud: tpov_00db:0c95(table, 4, list, y, x), the cloud search as CoK's terrain tpov_00db:0dc3 calls it (table
  DS:2092, the first cloud list DS:7111): 0..4 random cloud nodes (caster far pointer +0, next +4, cells used
  +0x11..+0x14, x +0x1A, y +0x1B) near a random square; the answer's creature (the first cloud's caster with a used
  cell on the square, else the list head DS:609A).
Nothing from the game is stored: records are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402

U00BA, U00DB, U00E6, U0116 = 0x2DC0B, 0x33FAB, 0x365A6, 0x3F310
TCOUNT, TFIRST, CUR, SPELL, PENDING, FIGHT = 0x6FEA, 0x6FEB, 0x6096, 0x6B33, 0x6B2F, 0x4B49
STATUS, INPLAY, HP, HPMAX, HOSTILE, RACE = 0x188, 0x189, 0x197, 0x62, 0x18A, 0x5A
TABLE = 0x31B3
ROUTINES = {'20f8': [10, 106], '2877': [28], '418e': [68], '42f3': [81], '2616': [23, 49, 94]}


class D3Oracle:
    def __init__(self, game):
        self.e = e = CokEmu(game)
        t = {
            U00BA + 0x1071: (14, self._resolve), U00E6 + 0x29FE: (2, self._level), U00BA + 0x0F78: (2, self._minutes),
            U00E6 + 0x2447: (10, self._has), U00DB + 0x01A8: (12, self._handler), U00DB + 0x057C: (6, self._trigger),
            U00DB + 0x113A: (8, self._save), U00DB + 0x20F7: (20, self._add), U00E6 + 0x1883: (12, self._line),
            U00E6 + 0x1B5B: (2, self._quiet), U00E6 + 0x1BA6: (12, self._fly), U0116 + 0x0BCB: (4, self._quiet),
            U0116 + 0x0BF3: (4, self._quiet),
        }
        for off, (n, fn) in t.items():
            e.trap_ovr(off, self._wrap(n, fn))
        e.trap_start(0, 0x7EA0, self._wrap(2, self._quiet))

    def _wrap(self, n, fn):
        def f(e):
            e.pop_ret(n, fn(e))
        return f

    def who(self, seg, off):
        try:
            return self.e.ptrs.index((seg, off))
        except ValueError:
            return -1 if (seg, off) != (0, 0) else None

    def cell_who(self, seg, off):
        lin = seg * 16 + off
        o, s = struct.unpack('<HH', self.e.rb(lin, 4))
        return self.who(s, o)

    def _quiet(self, e):
        return 0

    def _fly(self, e):
        self.log.append(['fly'])
        return 0

    def _line(self, e):
        self.log.append(['line', e.arg(0) & 0xFF, e.arg(2) & 0xFF, self.who(e.arg(10), e.arg(8))])
        return 0

    def _resolve(self, e):
        self.log.append(['resolve'] + [e.arg(k) & 0xFF for k in (4, 6, 8, 10, 12)])
        return 0

    def _level(self, e):
        self.log.append(['level', e.arg(0) & 0xFF])
        return self.level

    def _minutes(self, e):
        self.log.append(['minutes', e.arg(0) & 0xFF])
        return self.minutes

    def _has(self, e):
        i = self.who(e.arg(8), e.arg(6))
        rid = e.arg(4) & 0xFF
        added = [a for a in self.log if a[0] == 'add' and a[7] == i]
        found = (not (added[-1][1] and added[-1][2])) if added else (i in self.charmed)
        found = found and rid == 0x0B
        if found:  # the node: any non-nil far pointer (the handler is trapped)
            e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', 0x10 + i, 0x7000))
        self.log.append(['has', rid, i, int(found)])
        return int(found)

    def _handler(self, e):
        self.log.append(['handler', e.arg(10) & 0xFF, self.cell_who(e.arg(8), e.arg(6)), e.arg(0) & 0xFF])
        return 0

    def _trigger(self, e):
        self.log.append(['trigger', e.arg(4) & 0xFF, self.cell_who(e.arg(2), e.arg(0))])
        return 0

    def _save(self, e):
        r = self.saves.pop(0) if self.saves else 0
        self.log.append(['save', e.arg(2) & 0xFF, e.arg(0) & 0xFF, self.who(e.arg(6), e.arg(4)), r])
        return r

    def _add(self, e):
        # Ghidra order: text, saved, save byte, removal, level, minutes (word), effect, creature (far)
        a = [e.arg(k) for k in range(0, 20, 2)]
        self.log.append(['add', a[2] & 0xFF, a[3] & 0xFF, a[4] & 0xFF, a[5] & 0xFF, a[6], a[7] & 0xFF,
                         self.who(a[9], a[8])])
        return 0

    def heal(self, rng):
        e = self.e
        r = bytearray(rng.randbytes(REC))
        r[STATUS] = rng.choice([0, 0, 1, 2, 3, 4, 4, 5, 5, 6, 7, rng.randrange(256)])
        r[HPMAX] = rng.choice([1, 10, 40, 90, 200, 255, rng.randrange(256)])
        r[HP] = rng.choice([0, r[HPMAX], max(0, r[HPMAX] - rng.randrange(1, 12)), rng.randrange(256)])
        r[INPLAY] = rng.choice([0, 0, 1, rng.randrange(256)])
        flag, amount = rng.randrange(2), rng.choice([1, 5, 8, 17, 30, 100, rng.randrange(256)])
        fight = rng.choice([0, 5])
        e.place([bytes(r)], current=0)
        e.set_dsb(FIGHT, fight)
        seg, off = e.ptrs[0]
        out = e.run(U00DB + 0x21EA, args=[seg, off, amount, flag])
        return dict(part='heal', status=r[STATUS], hp=r[HP], hpmax=r[HPMAX], inplay=r[INPLAY], flag=flag,
                    amount=amount, fight=fight, al=out['ax'] & 0xFF, rec=out['recs'][0])

    def spell(self, rng, routine):
        e = self.e
        spell = rng.choice(ROUTINES[routine])
        n = rng.choice([1, 1, 2, 3, 4]) if routine in ('42f3', '2616') else rng.choice([0, 1, 1, 1])
        recs = [bytearray(rng.randbytes(REC)) for _ in range(max(n, 1) + 2)]  # caster, targets, other
        for r in recs:
            r[0x13F] = rng.choice([0, 1, 2, rng.randrange(256)])
            r[0xCF] = rng.choice([0, 1, 2, rng.randrange(256)])
            r[RACE] = rng.choice([7, 7, 1, 2, rng.randrange(256)])
            r[HOSTILE] = rng.choice([0, 1, 0xFF, rng.randrange(256)])
        e.place([bytes(r) for r in recs], current=0)
        other = len(recs) - 1
        combat = bytearray(rng.randbytes(0x20))
        combat[0x0A:0x0E] = struct.pack('<HH', e.ptrs[other][1], e.ptrs[other][0])
        cseg, _ = e.alloc(0x20)
        e.wb(cseg * 16, bytes(combat))
        e.wb(e.rec_lin(0) + 0x183, struct.pack('<HH', 0, cseg))
        e.set_dsb(TCOUNT, n)
        for k in range(4):
            e.set_dsptr(TFIRST + 4 * k, e.ptrs[1 + k] if k < n else (0, 0))
        e.set_dsb(SPELL, spell)
        e.set_dsb(PENDING, rng.randrange(256))
        self.level, self.minutes = rng.randint(1, 14), rng.randint(1, 60)
        self.saves = [rng.randrange(2) for _ in range(4)]
        self.charmed = {i for i in range(1, n + 1) if rng.random() < 0.5}
        saves, charmed = list(self.saves), sorted(self.charmed)
        self.log = []
        e.run(U00BA + int(routine, 16))
        return dict(part='spell', routine=routine, spell=spell, n=n, level=self.level, minutes=self.minutes,
                    saves=saves, charmed=charmed, table=e.rb(e.ds(TABLE + 16 * spell), 16).hex(),
                    recs=[dict(type=r[0x13F], size=r[0xCF], race=r[RACE], hostile=r[HOSTILE]) for r in recs],
                    pending=e.dsb(PENDING), log=self.log)


    def cloud(self, rng):
        e = self.e
        e.place([bytes(rng.randbytes(REC)) for _ in range(3)])
        x, y = rng.randrange(5, 20), rng.randrange(5, 20)
        nodes = []
        for _ in range(rng.choice([0, 1, 2, 2, 3, 4])):
            nodes.append(dict(caster=rng.randrange(3), x=x + rng.randint(-1, 1), y=y + rng.randint(-1, 1),
                              used=[rng.randrange(2) for _ in range(4)]))
        ptrs = [e.alloc(0x22) for _ in nodes]
        for k, (nd, (seg, off)) in enumerate(zip(nodes, ptrs)):
            b = bytearray(rng.randbytes(0x22))
            cs, co = e.ptrs[nd['caster']]
            nxt = ptrs[k + 1] if k + 1 < len(ptrs) else (0, 0)
            b[0:8] = struct.pack('<HHHH', co, cs, nxt[1], nxt[0])
            b[0x11:0x15] = bytes(nd['used'])
            b[0x1A], b[0x1B] = nd['x'], nd['y']
            e.wb(seg * 16 + off, bytes(b))
        head = ptrs[0] if ptrs else (0, 0)
        dseg = e.ds(0) >> 4
        out = e.run(U00DB + 0x0C95, args=[x, y, head[0], head[1], 4, dseg, 0x2092])
        return dict(part='cloud', x=x, y=y, nodes=nodes, who=self.who(out['dx'], out['ax']))


def main():
    args = sys.argv[1:]
    out = args.pop()
    o = D3Oracle(args[0] if args else None)
    rng = random.Random(2213)
    trials = [o.heal(rng) for _ in range(200)]
    trials += [o.spell(rng, r) for r in ROUTINES for _ in range(40)]
    trials += [o.cloud(rng) for _ in range(150)]
    with open(out, 'w') as f:
        json.dump(dict(source='cok_d3_oracle.py', trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials')


if __name__ == '__main__':
    main()
