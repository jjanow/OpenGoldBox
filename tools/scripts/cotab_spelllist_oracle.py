#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the spell lists tpov_00c2:0a74(mode) run by the program itself (por_emu.py, unicorn,
the set-up of cotab_spell_oracle.py) on made-up characters, for GoldBox.Core's CotabSpellListProgramTests
(docs/re/cotab-spells.md §4).

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_spelllist_oracle.py GAMEDIR OUT.json [N]

N scales the number of cases per mode (default 1). Each case is one character (DS:6520) with random memorised slots
(+0x1E..+0x71), book bytes (+0x78 + id), "to choose" slot bytes (+300..+0x14A), levels, effects (0x10 sometimes)
and, for the scroll modes, items (+0x14D) of scroll and other types with random hidden bytes (+0x35) and spell bytes
(+0x3C..+0x3E); mode 2 lists the first item (DS:72B6). DS:4FD3 is 0 (outside a fight) or 5. Out: 0a74's answer, the
list's nodes from DS:4B5C (text and the heading flag +0x29), DS:4BB4 / DS:4B60, the scroll pointers' count DS:4CCC
and the items after (the hidden byte), plus the item classes (DS:5D10 + 16·type) of the case's items.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cotab_spell_oracle as so  # noqa: E402

LIST, NODES, IDS, COUNTS, CUR_ITEM, SCROLLS = so.LIST, 0x4B5C, 0x4BB4, 0x4B60, 0x72B6, 0x4CCC
SPELLS = [1, 3, 9, 15, 21, 23, 33, 47, 51, 58, 64, 70, 81, 82, 85, 94, 99]


class ListOracle(so.Oracle):
    def run_list(self, case):
        e = self.e
        ptrs = self.build(case['creatures'])
        cur = ptrs[0]
        e.set_dsptr(so.CURRENT, cur)
        e.set_dsb(so.MODE, 5 if case.get('fight') else 0)
        e.wb(e.ds(COUNTS), bytes(0x54))
        e.set_dsw(SCROLLS, 0)
        first = struct.unpack('<HH', e.rb(so.lin(cur) + 0x14D, 4))
        e.set_dsw(CUR_ITEM, first[0])
        e.set_dsw(CUR_ITEM + 2, first[1])
        res = {'ok': e.call(LIST, [case['mode']])[0] & 0xFF}
        nodes = []
        o, s = e.dsw(NODES), e.dsw(NODES + 2)
        while (o, s) != (0, 0) and len(nodes) < 200:
            b = e.rb(s * 16 + o, 0x2E)
            nodes.append([bytes(b[1:1 + b[0]]).decode('latin-1'), b[0x29]])
            o, s = struct.unpack('<HH', b[0x2A:0x2E])
        res['nodes'] = nodes
        res['ids'] = list(e.rb(e.ds(IDS), 0x54))
        res['counts'] = list(e.rb(e.ds(COUNTS), 0x54))
        res['scrolls'] = e.dsw(SCROLLS)
        res['items'] = self.read_creature(cur)['items']
        return res


def make_cases(rng, scale, classes):
    scroll_types = [t for t in range(1, 128) if 11 <= classes[t] <= 13]
    cleric_types = [t for t in range(1, 128) if classes[t] == 12]
    other_types = [t for t in range(1, 128) if not 11 <= classes[t] <= 13]
    cases = []
    for mode in (0, 1, 4, 5, 2, 3, 6):
        for _ in range(60 * scale):
            c = so.creature(rng)
            for i in range(84):
                c[0x1E + i] = rng.choice([0, 0, 0, rng.choice(SPELLS), rng.choice(SPELLS) | 0x80])
            for i in range(1, 101):
                c[0x78 + i] = rng.choice([0, 0, 0, 1])
            for i in range(300, 0x14B):
                c[i] = rng.choice([0, 0, 1, 2])
            items = []
            if mode in (2, 3, 6) and rng.random() < 0.5:  # :0912's dual-class test: no cleric level, +0xE6 vs +0x111
                c[0x109] = rng.choice([0, 0, 0x80, 3])
                c[0xE6] = rng.randrange(0, 8)
                c[0x111] = rng.choice([0, rng.randrange(1, 10), 0x90])
            if mode in (2, 3, 6):
                for _ in range(rng.randrange(1, 5)):
                    b = bytearray(bytes.fromhex(so.item(rng)))
                    b[0x2E] = rng.choice(rng.choice([cleric_types, cleric_types, scroll_types, other_types]))
                    b[0x35] = rng.choice([0, 1])
                    for k in range(3):
                        b[0x3C + k] = rng.choice([0, rng.choice(SPELLS), rng.choice(SPELLS) | 0x80, 0x80])
                    items.append(b.hex())
            ef = [so.effect(0x10)] if rng.random() < 0.3 else []
            cases.append({'kind': 'list', 'mode': mode, 'fight': rng.choice([0, 0, 1]),
                          'creatures': [so.pack(c, ef, items)],
                          'classes': {str(t): classes[t] for t in sorted({bytes.fromhex(i)[0x2E] for i in items})}})
    return cases


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = ListOracle(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    rng = random.Random(20261204)
    classes = list(o.e.rb(o.e.ds(0x5D10), 16 * 128))[::16]
    out = []
    for i, c in enumerate(make_cases(rng, scale, classes)):
        c['seed'] = o.fresh(rng)
        try:
            c['result'] = o.run_list(c)
        except Exception as x:
            raise RuntimeError('case %d mode %d: %s' % (i, c['mode'], x)) from x
        out.append(c)
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/cotab_spelllist_oracle.py)',
                   'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases' % len(out))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
