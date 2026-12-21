#!/usr/bin/env python3
"""CoK v1.2 tpov_0065:009b (cancel the pending effect: with 0 or the pending effect DS:6B2F, DS:6B30 and DS:6B2F
become 0) under emulation (cok_oracle.py), for CokNullifyProgramTests.

    python3 -P -E cok_nullify_oracle.py [GAMEDIR] OUT.json

Each case sets DS:6B2E..6B31 to 0xA5, pending, 0x5A, 0xC3 and far-calls tpov_0065:009b(id). Output: the four bytes
after. Nothing from the game is stored: the output is the program's answers.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu  # noqa: E402

U65 = 0x10BE8   # GAME.OVR file offset of unit tpov_0065
VALUES = [0, 1, 0x0B, 0x1C, 0x35, 0x36, 0x7F, 0x80, 0xFF]


def main():
    args = sys.argv[1:]
    out = args.pop()
    game = args[0] if args else None
    e = CokEmu(game)
    cases = []
    for i in VALUES:
        for p in VALUES:
            e.wb(e.ds(0x6B2E), bytes([0xA5, p, 0x5A, 0xC3]))
            e.call(U65 + 0x009B, args=[i], limit=10_000)
            cases.append([i, p, list(e.rb(e.ds(0x6B2E), 4))])
    with open(out, 'w') as f:
        json.dump(dict(source='cok_nullify_oracle.py', fields='id pending [6B2E 6B2F 6B30 6B31 after]', cases=cases),
                  f, separators=(',', ':'))
    print(len(cases), 'cases')


if __name__ == '__main__':
    main()
