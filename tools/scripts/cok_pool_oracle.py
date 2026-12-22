#!/usr/bin/env python3
"""Oracle for CoK v1.2 Pool tpov_00b3:0511 and Share tpov_00b3:063a (with the count :05e0, overload check :006d and
weight add :0053).

Runs the program's own routines under unicorn (por_emu) on random parties: a list of 1..8 records from the party head
DS:609A (next pointer +0x17F, NPC byte +0xE7, coin words +0xEB + 2k, weight word +0x17D), the pool's seven dwords
DS:6B0C and a strength allowance per member (the return of tpov_00e6:153b, trapped by the record it is asked for).
A party with nobody to share with (every NPC byte other than 0 and 0xB3) is left out of the Share cases: the program
stops with run-time error 200 there. Output: JSON {"cases": [...]}, records as the fields that matter; no game text.

usage: python3 -P -E cok_pool_oracle.py COK_DIR [N] > pool.json
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_take_oracle import REC, U00B3, U00E6, POOL, TakeOracle  # noqa: E402

PARTY, POOLED = 0x609A, 0x711E
NEXT, NPC, COINS, WEIGHT = 0x17F, 0xE7, 0xEB, 0x17D


class PoolOracle(TakeOracle):
    def _strength(self, e):
        e.pop_ret(4, self.allowances[(e.arg(2), e.arg(0))])

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.calls = []
        recs = [e.alloc(REC) for _ in c['party']]
        self.allowances = {}
        for i, (r, m) in enumerate(zip(recs, c['party'])):
            b = bytearray(REC)
            b[NPC] = m['npc']
            struct.pack_into('<7H', b, COINS, *m['coins'])
            struct.pack_into('<H', b, WEIGHT, m['weight'])
            nxt = recs[i + 1] if i + 1 < len(recs) else (0, 0)
            struct.pack_into('<HH', b, NEXT, nxt[1], nxt[0])
            e.wb(r[0] * 16 + r[1], bytes(b))
            self.allowances[(r[0], r[1])] = m['allowance']
        e.set_dsptr(PARTY, recs[0])
        e.wb(e.ds(POOL), struct.pack('<7I', *c['pool']))
        e.wb(e.ds(POOLED), b'\x55')
        e.call(U00B3 + (0x0511 if c['op'] == 'pool' else 0x063A), [])
        after = []
        for r in recs:
            b = e.rb(r[0] * 16 + r[1], REC)
            after.append({'coins': list(struct.unpack_from('<7H', b, COINS)),
                          'weight': struct.unpack_from('<H', b, WEIGHT)[0]})
        return dict(c, after=after, pool_after=list(struct.unpack('<7I', e.rb(e.ds(POOL), 28))),
                    pooled=e.rb(e.ds(POOLED), 1)[0])


def cases(n, seed=0x0511):
    rng = random.Random(seed)
    out = []
    while len(out) < n:
        op = 'share' if len(out) % 3 else 'pool'
        party = []
        for _ in range(rng.randrange(1, 9)):
            coins = [rng.choice([0, 0, 1, 40, rng.randrange(400)]) for _ in range(7)]
            allowance = rng.choice([0, 0, 500, 1000, rng.randrange(3000)])
            limit = allowance + 1500
            party.append({'npc': rng.choice([0, 0, 0, 0xB3, 1, 0x80, 0x90]), 'coins': coins, 'allowance': allowance,
                          'weight': rng.choice([sum(coins), limit - rng.randrange(60), limit, rng.randrange(limit)])})
        pool = [rng.choice([0, 0, 1, 5, 7, 100, 3000, rng.randrange(20000)]) for _ in range(7)]
        if op == 'share' and not any(m['npc'] in (0, 0xB3) for m in party):
            continue
        out.append({'op': op, 'party': party, 'pool': pool})
    return out


def main(argv):
    o = PoolOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 450
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00b3:0511, :063a', 'cases': [o.run(c) for c in cases(n)]},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
