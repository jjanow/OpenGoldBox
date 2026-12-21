#!/usr/bin/env python3
"""CoK v1.2 tpov_00db:1592 (does a Strength spell raise this Strength?) with tpov_00db:151a (the Strength code it
writes) running inside it, under emulation (cok_oracle.py), for CokStrengthProgramTests.

    python3 -P -E cok_strength_oracle.py [GAMEDIR] OUT.json

Each case places one zeroed 0x199-byte record with Strength (+0x10) and exceptional Strength (+0x1D) set, and far-calls
tpov_00db:1592(record, str, exc, out) (Pascal order). The out byte starts at 0xEE, so "not written" shows. Output: the
routine's AL and the out byte. Nothing from the game is stored: the output is the program's answers.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu  # noqa: E402

UDB = 0x33FAB   # GAME.OVR file offset of tpov_00db
STRS = [3, 9, 16, 17, 18, 19, 22, 25]
EXCS = [0, 1, 50, 99, 100]


def main():
    args = sys.argv[1:]
    out = args.pop()
    game = args[0] if args else None
    e = CokEmu(game)
    cases = []
    for rs in STRS:
        for rx in EXCS:
            for s in STRS:
                for x in EXCS:
                    rec = bytearray(0x199)
                    rec[0x10] = rs
                    rec[0x1D] = rx
                    ptrs = e.place([bytes(rec)], current=0)
                    o = e.alloc(2)
                    e.wb(o[0] * 16, b'\xEE')
                    r = e.run(UDB + 0x1592, args=[ptrs[0][0], ptrs[0][1], s, x, o[0], o[1]], limit=100_000)
                    cases.append([rs, rx, s, x, r['ax'] & 0xFF, e.rb(o[0] * 16)[0]])
    with open(out, 'w') as f:
        json.dump(dict(source='cok_strength_oracle.py', fields='recStr recExc str exc al out', cases=cases), f,
                  separators=(',', ':'))
    print(len(cases), 'cases')


if __name__ == '__main__':
    main()
