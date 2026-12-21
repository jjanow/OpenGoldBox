#!/usr/bin/env python3
"""Oracle for CoK v1.2's random item maker (GAME.OVR tpov_00b3:1039(type, buffer)), TREASURE's random items
(docs/re/cok-items.md section 10).

Runs the routine under unicorn (por_emu) for every type 0..0x50 and random ones, with the buffer filled with random
bytes first. Trapped: the dice tpov_00db:1216(count, sides) (Pascal order; answers from a seeded generator, each roll
logged as [sides, count, total]). Output: JSON {"table": words DS:0B88.., "scrolls": bytes DS:423A.., "cases": [...]}
with the item after. The two tables are the program's data, so the fixture stays in tests/fixtures-private.

usage: python3 -P -E cok_maker_oracle.py COK_DIR [N] > maker.json
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_temple_oracle import TempleOracle, U00B3, ITEM  # noqa: E402

U00DB = 0x33FAB
TABLE, TABLE_WORDS = 0x0B88, 0x40
SCROLLS, SCROLL_BYTES = 0x423A, 0x74


class MakerOracle(TempleOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        self.e.trap_ovr(U00DB + 0x1216, self._dice)

    def _dice(self, e):
        sides, count = e.arg(0) & 0xFF, e.arg(2) & 0xFF
        total = sum(self.rng.randrange(sides) + 1 for _ in range(count)) if sides else count
        self.rolls.append([sides, count, total])
        e.pop_ret(4, total & 0xFF)

    def make(self, c):
        e = self.e
        self.rng = random.Random(c['seed'])
        self.rolls = []
        it = e.alloc(ITEM)
        e.wb(it[0] * 16, bytes.fromhex(c['before']))
        e.call(U00B3 + 0x1039, [c['type'], it[0], it[1]])
        out = dict(c)
        out['item'] = e.rb(it[0] * 16, ITEM).hex()
        out['rolls'] = self.rolls
        return out


def cases(n, seed=0x1039):
    rng = random.Random(seed)
    types = list(range(0x51)) * 4
    types += [rng.randrange(256) for _ in range(max(0, n - len(types)))]
    return [{'type': t, 'seed': rng.randrange(1 << 30), 'before': bytes(rng.randrange(256) for _ in range(ITEM)).hex()}
            for t in types[:n]]


def main(argv):
    o = MakerOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 400
    e = o.e
    table = list(struct.unpack('<%dH' % TABLE_WORDS, e.rb(e.ds(TABLE), 2 * TABLE_WORDS)))
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00b3:1039', 'table': table,
               'scrolls': e.rb(e.ds(SCROLLS), SCROLL_BYTES).hex(), 'cases': [o.make(c) for c in cases(n)]},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
