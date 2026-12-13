#!/usr/bin/env python3
"""Pools of Darkness v1.10: the turn order tpov_005f:0707 (OVR 0x8971) run whole under unicorn (por_emu.py) on
made-up creature lists, for GoldBox.Core's PodRoundProgramTests (docs/re/pod-combat.md section 3).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    pod_round_oracle.py GAMEDIR [N] > round.json

Each case: a creature list (DS:9CF2, 510-byte records linked at +0x1E3) of 1..0x50 creatures, each with a 0x16-byte
combat record (far pointer +0x1E7) whose initiative (+3, signed) is made up (many ties); RandSeed DS:7DD8. The routine
clears the order DS:AEF1 + 4k (root:6b6e) and inserts every creature, 1d2 (tpov_00e2:1374) on ties. Out: the order
(creature indexes by slot, k = 1..0x48, -1 for nil) and RandSeed after. Nothing from the game is stored.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1FE
ORDER_ROUTINE = 0x8971          # tpov_005f:0707
LIST, SEED, ORDER = 0x9CF2, 0x7DD8, 0xAEF1
NEXT, COMBAT = 0x1E3, 0x1E7


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def cases(n):
    rng = random.Random(0x0D0707)
    out = []
    for _ in range(n):
        count = rng.choice([1, 2, 3, rng.randint(4, 12), rng.randint(12, 40), rng.randint(40, 0x50)])
        spread = rng.choice([2, 4, 10, 30, 256])
        inits = [(rng.randrange(spread) - (spread // 2 if spread == 256 else 0)) & 0xFF for _ in range(count)]
        out.append({'initiative': inits, 'seed': rng.randrange(2 ** 32)})
    return out


class RoundOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise RuntimeError('not PoD v1.10 (data segment %#x)' % e.dseg)
        self.ds0 = e.rb(e.ds(0), 0x10000)

    def run(self, case):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(0), self.ds0)
        inits = case['initiative']
        recs = [e.alloc(REC) for _ in inits]
        index = {r: i for i, r in enumerate(recs)}
        for i, (v, (seg, off)) in enumerate(zip(inits, recs)):
            cseg, coff = e.alloc(0x16)
            e.wb(cseg * 16 + coff + 3, [v])
            buf = bytearray(REC)
            nxt = recs[i + 1] if i + 1 < len(recs) else (0, 0)
            buf[NEXT:NEXT + 4] = nxt[1].to_bytes(2, 'little') + nxt[0].to_bytes(2, 'little')
            buf[COMBAT:COMBAT + 4] = coff.to_bytes(2, 'little') + cseg.to_bytes(2, 'little')
            e.wb(seg * 16 + off, buf)
        e.set_dsptr(LIST, recs[0])
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        e.call(ORDER_ROUTINE)
        out = dict(case)
        out['order'] = [index.get(e.dsptr(ORDER - 4 + 4 * k), -1) for k in range(1, 0x49)]
        out['seedAfter'] = e.dsw(SEED) | e.dsw(SEED + 2) << 16
        return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 600
    o = RoundOracle(gamedir)
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': ['tpov_005f:0707'], 'cases': res},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
