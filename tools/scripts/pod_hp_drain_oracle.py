#!/usr/bin/env python3
"""Pools of Darkness v1.10: the hit points tpov_00aa:36ba (GAME.OVR 0x26F4B; pushed record, mask, count, 0: Ghidra's (0, count, mask, record)), the lowering
path (a level drain), run whole by the program itself (pod_party_emu.py, unicorn; the most hit points
tpov_00aa:3975 and the dice tpov_00e2:1374 for real) on made-up records, for GoldBox.Core's PodTrainingTests
(docs/re/pod-start-menu.md section 5).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_hp_drain_oracle.py GAMEDIR [N] > hp_drain.json

Per case: the record (class levels, former levels, 0x139, race, Con, the hit points 0x17C / 0xB2 / 0x1FC), the
classes count, the class mask and RandSeed. Out: the record and RandSeed after. The header holds DS:0000-8FFF.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import REC, PodEmu  # noqa: E402


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 600
    p = PodEmu(gamedir)
    e = p.e
    rng = random.Random(17671)
    out = []
    for _ in range(n):
        e.reset_heap()
        r = bytearray(rng.randrange(256) for _ in range(REC))
        held = rng.sample(range(7), rng.choice([1, 1, 2, 3]))
        for k in range(7):
            r[0x151 + k] = rng.randrange(1, 20) if k in held else 0
            r[0x158 + k] = rng.choice([0, 0, 0, rng.randrange(1, 15)])
        r[0x139] = rng.choice([0, 0, rng.randrange(1, 15)])
        r[0xAD] = rng.randrange(6)
        r[0x19] = rng.choice([3, 4, 15, 16, 17, 18, 19, rng.randrange(3, 20)])
        r[0xAE] = rng.randrange(17)
        r[0xB2] = rng.randrange(256)
        r[0x17C] = rng.randrange(256)
        r[0x1FC] = rng.randrange(r[0xB2] + 1)
        rp = p.record(bytes(r))
        seed = rng.getrandbits(32)
        p.set_seed(seed)
        count = rng.choice([len(held), len(held), 0, rng.randrange(1, 4)])
        mask = rng.choice([0xFF, 0xFF, rng.randrange(256)])
        e.call(p.ovr('tpov_00aa:36ba'), args=[rp[0], 0, mask, count, 0], limit=2_000_000)
        out.append({'record': bytes(r).hex(), 'count': count, 'mask': mask, 'seed': seed,
                    'after': e.rb(rp[0] * 16, REC).hex(), 'seed_after': p.seed()})
    json.dump({'game': 'pod', 'routines': ['tpov_00aa:36ba'], 'ds': e.rb(e.ds(0), 0x9000).hex(), 'cases': out},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
