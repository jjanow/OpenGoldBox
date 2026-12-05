#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the camp's memorise routines run by the program itself (por_emu.py, unicorn, the
set-up of cotab_spell_oracle.py) on made-up characters, for GoldBox.Core's CotabMemorizeProgramTests
(docs/re/cotab-spells.md §5).

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_memorize_oracle.py GAMEDIR OUT.json [N]

Each case is one character (DS:6520) with random memorised slots (+0x1E..+0x71, pending = bit 7), slot bytes
(+300..+0x14A, signed class·5 + level) and, for the preparation time, items with random spell bytes (+0x3C..+0x3E).
Kinds:
- prep: tpov_009d:0032(creature) -> minutes (AX) and the base hours +0x72.
- reset: tpov_009d:018b(creature) -> the record after.
- count: tpov_009d:028e(level, class) for every class 0..2 and level 1..5 (and a few out-of-range pairs) -> AX.
- sort: tpov_009d:086f -> the record after.
N scales the number of cases per kind (default 1).
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cotab_spell_oracle as so  # noqa: E402

U_9D = 0x18F6E
PREP, RESET, COUNT, SORT = U_9D + 0x0032, U_9D + 0x018B, U_9D + 0x028E, U_9D + 0x086F
SPELLS = [1, 2, 3, 9, 15, 21, 23, 33, 40, 47, 51, 58, 64, 70, 81, 82, 85, 94, 99]
PAIRS = [(c, l) for c in range(3) for l in range(1, 6)] + [(0, 0), (1, 6), (3, 1), (2, 7)]


class MemoOracle(so.Oracle):
    def run_memo(self, case):
        e = self.e
        cur = self.build(case['creatures'])[0]
        e.set_dsptr(so.CURRENT, cur)
        k = case['kind']
        res = {}
        if k == 'prep':
            res['minutes'] = e.call(PREP, [cur[0], cur[1]])[0] & 0xFFFF
        elif k == 'reset':
            e.call(RESET, [cur[0], cur[1]])
        elif k == 'count':
            res['counts'] = [e.call(COUNT, [lvl, cls])[0] & 0xFFFF for cls, lvl in PAIRS]
        elif k == 'sort':
            e.call(SORT)
        res['record'] = self.read_creature(cur)['record']
        return res


def make_cases(rng, scale, classes):
    scroll_types = [t for t in range(1, 128) if 11 <= classes[t] <= 13]
    other_types = [t for t in range(1, 128) if not 11 <= classes[t] <= 13]
    cases = []
    for kind in ('prep', 'reset', 'count', 'sort'):
        for _ in range(60 * scale):
            c = so.creature(rng)
            dense = rng.random() < 0.3
            for i in range(84):
                c[0x1E + i] = rng.choice([0, rng.choice(SPELLS), rng.choice(SPELLS) | 0x80] if dense else
                                         [0, 0, 0, 0, rng.choice(SPELLS), rng.choice(SPELLS) | 0x80])
            for i in range(300, 0x14B):
                c[i] = rng.choice([0, 0, 1, 2, 3, rng.randrange(256)])
            c[0x72] = rng.randrange(256)
            items = []
            if kind == 'prep':
                for _ in range(rng.randrange(0, 4)):
                    b = bytearray(bytes.fromhex(so.item(rng)))
                    b[0x2E] = rng.choice(rng.choice([scroll_types, scroll_types, other_types]))
                    for j in range(3):
                        b[0x3C + j] = rng.choice([0, rng.choice(SPELLS), rng.choice(SPELLS) | 0x80, 0x80])
                    items.append(b.hex())
            cases.append({'kind': kind, 'creatures': [so.pack(c, [], items)],
                          'classes': {str(t): classes[t] for t in sorted({bytes.fromhex(i)[0x2E] for i in items})}})
    return cases


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = MemoOracle(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    rng = random.Random(20261205)
    classes = list(o.e.rb(o.e.ds(0x5D10), 16 * 128))[::16]
    out = []
    for i, c in enumerate(make_cases(rng, scale, classes)):
        c['seed'] = o.fresh(rng)
        try:
            c['result'] = o.run_memo(c)
        except Exception as x:
            raise RuntimeError('case %d kind %s: %s' % (i, c['kind'], x)) from x
        out.append(c)
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/cotab_memorize_oracle.py)',
                   'pairs': PAIRS, 'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases' % len(out))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
