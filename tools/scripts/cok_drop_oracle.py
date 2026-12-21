#!/usr/bin/env python3
"""CoK v1.2 tpov_00db:1440, the effects a dropping creature loses (lane s222 S2), run under emulation (cok_oracle.py)
on random records, for CokDropEffectsProgramTests.

    python3 -P -E cok_drop_oracle.py [GAMEDIR] OUT.json

Each trial places one 0x199-byte record of random bytes (its pointers zeroed) and far-calls tpov_00db:1440(record).
Trapped and logged in order: tpov_00db:01e9 (remove effect: the id) and tpov_00e6:2447 (effect search: the id,
answering the trial's "found"). The record bytes the routine changes come back (cok_oracle.py run). Nothing from the
game is stored: the output is the program's answers.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu  # noqa: E402

UDB = 0x33FAB   # GAME.OVR file offset of tpov_00db
UE6 = 0x365A6   # tpov_00e6
POINTERS = [(0xE3, 4), (0x143, 4), (0x147, 0x34), (0x17F, 4), (0x183, 4)]
SMALL = [0, 0x4D, 0x80, 0xB2, 0xB3, 0xB3, 0xFF]


def trial(e, rng):
    rec = bytearray(rng.randrange(256) for _ in range(0x199))
    for off, n in POINTERS:
        rec[off:off + n] = bytes(n)
    rec[0xE7] = rng.choice(SMALL)
    rec[0x18A] = rng.randrange(2)
    ptrs = e.place([bytes(rec)], current=0)
    found = rng.randrange(2)
    calls = []

    def remove(em):
        calls.append(['remove', em.arg(4) & 0xFF])
        em.pop_ret(10, 0)

    def find(em):
        calls.append(['find', em.arg(4) & 0xFF])
        em.pop_ret(10, found)
    e.trap_ovr(e.stubs[0xDB][0] + 0x01E9, remove)
    e.trap_ovr(e.stubs[0xE6][0] + 0x2447, find)
    r = e.run(UDB + 0x1440, args=[ptrs[0][0], ptrs[0][1]], limit=200_000)
    return dict(rec=bytes(rec).hex(), found=found, calls=calls, out=r['recs'][0])


def main():
    args = sys.argv[1:]
    out = args.pop()
    game = args[0] if args else None
    rng = random.Random(0x1440)
    e = CokEmu(game)
    trials = [trial(e, rng) for _ in range(60)]
    with open(out, 'w') as f:
        json.dump(dict(source='cok_drop_oracle.py', trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials')


if __name__ == '__main__':
    main()
