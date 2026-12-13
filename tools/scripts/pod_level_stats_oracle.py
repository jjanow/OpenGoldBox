#!/usr/bin/env python3
"""Pools of Darkness v1.10: the spell-slot recalculation tpov_0102:0000(record) (GAME.OVR 0x38078) with its callees
(tpov_0102:1276, :0c12, :0ba1, :0594, :06d7) run whole by the program itself (pod_party_emu.py, unicorn) on made-up
records, for GoldBox.Core's PodLevelStatsTests (docs/re/pod-start-menu.md section 6). Half the cases run
tpov_0102:0594 alone (the cleric's slots, as Create calls it).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_level_stats_oracle.py GAMEDIR [N] > level_stats.json

Per case: the record (class levels 0x151.., former levels 0x158.., 0x139, Intelligence, Wisdom, slots and known
spells random) and 0..3 items (63 bytes; type 0x3E and readied 0x34 random) chained from 0x1A7 (next at +0x2A).
Out: the record after. The header holds DS:0000-8FFF: the fixture is private.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import REC, PodEmu  # noqa: E402


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 600
    p = PodEmu(gamedir)
    e = p.e
    rng = random.Random(17660)
    out = []
    for i in range(n):
        e.reset_heap()
        r = bytearray(rng.randrange(256) for _ in range(REC))
        for k in range(7):
            r[0x151 + k] = rng.choice([0, 0, 0, rng.randrange(1, 12), rng.randrange(1, 41)])
            r[0x158 + k] = rng.choice([0, 0, 0, rng.randrange(1, 20)])
        r[0x139] = rng.choice([0, 0, rng.randrange(1, 20)])
        r[0xAD] = rng.choice([5, 5, rng.randrange(6)])
        r[0x13] = rng.randrange(3, 20)
        r[0x15] = rng.randrange(3, 20)
        r[0x1A7:0x1AB] = bytes(4)
        rp = p.record(bytes(r))
        items = []
        prev = None
        for _ in range(rng.choice([0, 0, 1, 2, 3])):
            it = bytearray(rng.randrange(256) for _ in range(0x3F))
            it[0x3E] = rng.choice([0x81, 0x81, 0x86, 0x01, rng.randrange(256)])
            it[0x34] = rng.choice([0, 1])
            it[0x2A:0x2E] = bytes(4)
            ip = e.alloc(0x3F)
            e.wb(ip[0] * 16, bytes(it))
            if prev is None:
                e.wb(rp[0] * 16 + 0x1A7, struct.pack('<HH', 0, ip[0]))
            else:
                e.wb(prev[0] * 16 + 0x2A, struct.pack('<HH', 0, ip[0]))
            prev = ip
            items.append(it)
        routine = 'tpov_0102:0000' if i % 2 == 0 else 'tpov_0102:0594'
        before = e.rb(rp[0] * 16, REC)
        e.call(p.ovr(routine), args=[rp[0], 0], limit=2_000_000)
        out.append({'routine': routine, 'record': before.hex(),
                    'items': [bytes(it).hex() for it in items], 'after': e.rb(rp[0] * 16, REC).hex()})
    json.dump({'game': 'pod', 'routines': ['tpov_0102:0000', 'tpov_0102:0594'], 'ds': e.rb(e.ds(0), 0x9000).hex(),
               'cases': out}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
