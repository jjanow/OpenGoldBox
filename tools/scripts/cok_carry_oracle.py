#!/usr/bin/env python3
"""Oracle for CoK v1.2's carry check (GAME.OVR tpov_00a8:32b0(character, item)), the shop's Buy copy step's and the
after-combat hand-back's test (docs/re/cok-items.md section 8).

Runs the routine under unicorn (por_emu) on random cases (fixed seed). Trapped: the stat recalculation tpov_00e6:0d20
(logged; the case's record stands as it would after it), the Strength allowance tpov_00e6:153b (the case's value, a
signed word). Output: JSON {"cases": [...]}: the record and item bytes, the allowance, the answer (AL: 1 = refused).
Nothing from the game is stored (random bytes).

usage: python3 -P -E cok_carry_oracle.py COK_DIR [N] > carry.json
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_temple_oracle import TempleOracle, rnd_record, rnd_item, U00A8, U00E6, ITEM, REC  # noqa: E402

ALLOWANCES = [0, -350, -250, -150, 100, 200, 350, 500, 1250, 2000, 7500, 9000, 15000, 31267, 31268, 32767]


class CarryOracle(TempleOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_ovr(U00E6 + 0x0D20, self._logged('recalc', 4))
        e.trap_ovr(U00E6 + 0x153B, self._allowance)

    def _allowance(self, e):
        self.log.append(['allowance'])
        e.pop_ret(4, self.allowance & 0xFFFF)

    def carry(self, c):
        e = self.e
        rec = self.place(c)
        self.allowance = c['allowance']
        it = e.alloc(ITEM)
        e.wb(it[0] * 16, bytes.fromhex(c['item']))
        ax, _ = e.call(U00A8 + 0x32B0, [rec[0], rec[1], it[0], it[1]])
        out = dict(c)
        out['refused'] = ax & 0xFF
        out['log'] = [l[0] for l in self.log]
        return out


def cases(n, seed=0x32B0):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = bytearray.fromhex(rnd_record(rng))
        r[0x142] = rng.choice([0, 3, 15, 15, 16, 17, rng.randrange(256)])
        struct.pack_into('<H', r, 0x17D, rng.choice([0, 100, 1400, 1500, 1600, 3000, 65000, rng.randrange(65536)]))
        it = bytearray.fromhex(rnd_item(rng))
        struct.pack_into('<H', it, 0x37, rng.choice([0, 1, 5, 50, 100, 1000, rng.randrange(65536)]))
        it[0x39] = rng.choice([0, 0, 1, 2, 20, 255, rng.randrange(256)])
        out.append({'record': r.hex(), 'item': it.hex(), 'pool': [0] * 5,
                    'allowance': rng.choice(ALLOWANCES + [rng.randrange(-32768, 32768)])})
    return out


def main(argv):
    o = CarryOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 400
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00a8:32b0', 'cases': [o.carry(c) for c in cases(n)]}, sys.stdout,
              separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
