#!/usr/bin/env python3
"""Pools of Darkness v1.10: the spell routines of tpov_00bb that pod_spell_fight_oracle.py does not cover, run in a fight
by the program itself under unicorn, for GoldBox.Core's PodSpellFightCTests (s185, lane C): the clouds :2860 (34, 91,
101), Haste / Slow :36ec / :3aa1 through :35bd (48, 55), Dimension Door :45ec (83), 124 :5eb8 (with its nested :5dbd)
and 126 :62b4 (with tpov_00e2:21fc). Builds on pod_spell_fight_oracle.py's Fight (the same made-up combat map).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_spell_fight_c_oracle.py GAMEDIR OUT.json [SCALE]

Besides Fight's: the terrain check tpov_00e2:0caf(creature, a, b) logged as ``e2:0caf <creature> <a> <b>`` and run; the
icon shown tpov_0135:141f trapped (display). A case may give ``sizes`` (each slot's icon size, default 1) and ``aim2``
(kind ``fight2``: the routine run again on that aim). Out, besides Fight's: each slot's x, y, size, the aim after
(DS:AE5B / AE5C), DS:A7D2, the team counts DS:A7CE / A7CF.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pod_spell_oracle as P  # noqa: E402
import pod_spell_fight_oracle as F  # noqa: E402

TERRAIN = P.U_E2 + 0x0CAF
T0135_SHOW = F.T0135 + 0x141F
IDS = [34, 91, 101, 48, 55, 83, 124, 126]


class FightC(F.Fight):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        self.e.trap_ovr(TERRAIN, self._terrain)
        self.e.trap_ovr(T0135_SHOW, self._args('0135:141f', 8))

    def _terrain(self, em):
        o, sg = em.arg(4), em.arg(6)
        self.log.append('e2:0caf %d %d %d' % (self.cindex.get((sg, o), -2), em.arg(2) & 0xFF, em.arg(0) & 0xFF))

    def setup(self, case):
        r = super().setup(case)
        e = self.e
        for k, s in enumerate(case.get('sizes', []), 1):
            e.wb(e.ds(F.SLOTS + 4 * k) + 3, bytes([s]))
            x, y = case['squares'][k - 1]
            if s == 0 and e.rb(e.ds(F.GRID) + y * F.W + x, 1)[0] == k:  # an icon of size 0 is not on the grid
                e.wb(e.ds(F.GRID) + y * F.W + x, bytes(1))
        return r

    def result(self, ptrs, before, a, arena):
        e = self.e
        res = super().result(ptrs, before, a, arena)
        res['slots'] = [list(e.rb(e.ds(F.SLOTS + 4 * k), 4)[0:2]) + [e.rb(e.ds(F.SLOTS + 4 * k), 4)[3]]
                        for k in range(1, len(ptrs) + 1)]
        res['aimAfter'] = [e.dsb(F.AIM_X), e.dsb(F.AIM_Y)]
        res['a7d2'] = e.dsb(0xA7D2)
        res['teams'] = [e.dsb(0xA7CE), e.dsb(0xA7CF)]
        return res

    def fight2(self, case):
        ptrs, before, a, arena = self.setup(case)
        self.e.call(P.U_BB + self.routines[case['spell']], limit=50_000_000)
        self.e.set_dsb(F.AIM_X, case['aim2'][0])
        self.e.set_dsb(F.AIM_Y, case['aim2'][1])
        self.e.call(P.U_BB + self.routines[case['spell']], limit=50_000_000)
        return self.result(ptrs, before, a, arena)


def c_cases(rng, table, rounds):
    out = []
    for c in F.fight_cases(rng, table, IDS, rounds):
        sp, n = c['spell'], len(c['creatures'])
        for x in c['creatures']:  # icon sizes the game uses (above 5 the program reads past DS:3FC6: machine residue)
            rec = bytearray.fromhex(x['record'])
            rec[0x131] = rng.choice([1, 1, 1, 2])
            x['record'] = rec.hex()
        sq = [tuple(q) for q in c['squares']]
        x0, y0 = sq[c['current']]
        free = [(x0 + dx, y0 + dy) for dx in range(-4, 5) for dy in range(-4, 5)
                if (x0 + dx, y0 + dy) not in sq and 1 <= x0 + dx < F.W - 1 and 1 <= y0 + dy < F.H - 1]
        if sp in (34, 91, 101):
            # a cloud over the creatures (its square a creature's or beside one), half of them a second cloud on it
            if rng.random() < 0.5:
                c['aim'] = list(rng.choice(free))
            if rng.random() < 0.5:
                c['kind'] = 'fight2'
                c['aim2'] = [c['aim'][0] + rng.randint(-1, 1), c['aim'][1] + rng.randint(-1, 1)]
        elif sp == 83:
            # Dimension Door: half on a free square, half on a creature's or a wall (blocked)
            if rng.random() < 0.5:
                c['aim'] = list(rng.choice(free))
                if rng.random() < 0.3:
                    c['cells'].append([c['aim'][0], c['aim'][1], rng.choice([0, 1])])
        elif sp == 126:
            # summoned creatures: status 9 (0x1ED) and icon size 0, after the others in the list; the ground the
            # routine looks for (0x17 outdoors: global byte 0x21 set, else 0x45)
            area = bytearray.fromhex(c['area'])
            area[0x21] = rng.choice([0, 1])
            c['area'] = area.hex()
            c['ground'] = rng.choice([0x17, 0x45, 0x17 if area[0x21] else 0x45, 0x17 if area[0x21] else 0x45])
            c['cells'] = [q for q in c['cells'] if rng.random() < 0.5]
            extra = rng.choice([1, 1, 2, 2, 3])
            for _ in range(extra):
                if len(c['creatures']) >= 6:
                    break
                k = rng.randrange(len(c['creatures']))
                rec = bytearray.fromhex(c['creatures'][k]['record'])
                rec[0x1ED] = 9
                rec[0x1EE] = 0
                rec[0x131] = rng.choice([1, 1, 2, 0x81])
                c['creatures'].append({'record': rec.hex(), 'effects': []})
                c['squares'].append(list(rng.choice(free)))
            if rng.random() < 0.3 and len(c['creatures']) > 1:  # one in the middle of the list too
                k = rng.randrange(len(c['creatures']))
                if k != c['current']:
                    rec = bytearray.fromhex(c['creatures'][k]['record'])
                    rec[0x1ED] = 9
                    c['creatures'][k]['record'] = rec.hex()
            c['sizes'] = [0 if bytes.fromhex(x['record'])[0x1ED] == 9 else 1 for x in c['creatures']]
        out.append(c)
    return out


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = FightC(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    table = o.table()
    o.routines = table['routines']
    rng = random.Random(20261313)
    every = c_cases(rng, table, 20 * scale)
    out, errors = [], 0
    for c in every:
        c['seed'] = o.fresh(rng)
        try:
            c['result'] = getattr(o, c['kind'])(c)
        except Exception as x:  # kept with its error: the test lists them
            errors += 1
            c['result'] = {'error': str(x)[:200], 'log': o.log}
        out.append(c)
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / GAME.EXE v1.10 run under unicorn (tools/scripts/pod_spell_fight_c_oracle.py)',
                   'table': table, 'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases, %d not finished' % (len(out), errors))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
