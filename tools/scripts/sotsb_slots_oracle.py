#!/usr/bin/env python3
"""Secret of the Silver Blades v1.3 (= v1.30): the spell-slot routine tpov_0164:0000 (GAME.OVR 0x3BE4B) run by the
program itself (por_emu.py, unicorn) on made-up records, for GoldBox.Core's SotsbSlotGainTests
(docs/re/sotsb-program-tables.md §4: the slot-gain tables DS:50A1 / 52D2 / 538D / 5448).

Usage: python3 -I sotsb_slots_oracle.py GAMEDIR OUT.json     (GAMEDIR: the SotSB v1.3 files; needs unicorn 2.x)

Each case is a random 439-byte record with the class levels (+0x111, 7) and the old levels (+0x118, 7) set to 0..18
(never both for one class),
Intelligence +0x13 and Wisdom +0x15 to 3..25, the change level +0xEF to 0..18, the race +0x6B to 6 (human) in every other case, and the item list (+0x161)
empty. The
routine is called with the record; the dual-class test tpov_0164:0d6b (OVR 0x3CBB6) is called on the same record
first and its answer kept. Out: the inputs above, that answer, and the record's slot bytes +0x132..+0x14D after the call.
Nothing from the game is stored: the records are random and the output is the program's answers.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1B7
SLOTS, DUAL = 0x3BE4B, 0x3CBB6
CASES = 4000


def main(game, out):
    e = Emu(open(os.path.join(game, 'START.EXE'), 'rb').read(), open(os.path.join(game, 'GAME.OVR'), 'rb').read())
    rng = random.Random(155)
    cases = []
    for n in range(CASES):
        rec = bytearray(rng.randrange(256) for _ in range(REC))
        # every fourth case a single class (the others 0), so each table's rows are reached alone too
        levels = [rng.randrange(19) for _ in range(7)]
        old = [rng.randrange(19) if rng.randrange(3) == 0 else 0 for _ in range(7)]  # a third of the classes old
        if n % 4 == 0:
            keep = rng.randrange(7)
            levels = [v if k == keep else 0 for k, v in enumerate(levels)]
            old = [0] * 7
        # a class is either current or old (a dual-class's first class has level 0 and its old level), as records hold them
        levels = [0 if o else v for v, o in zip(levels, old)]
        rec[0x111:0x118] = bytes(levels)
        rec[0x118:0x11F] = bytes(old)
        rec[0x13], rec[0x15], rec[0xEF] = rng.randrange(3, 26), rng.randrange(3, 26), rng.randrange(19)
        rec[0x161:0x165] = b'\0\0\0\0'
        if n % 2:
            rec[0x6B] = 6  # human: the dual-class test can answer yes
        e.reset_heap()
        seg, off = e.alloc(REC)
        e.wb(seg * 16 + off, bytes(rec))
        dual = e.call(DUAL, (seg, off))[0] & 0xFF
        e.wb(seg * 16 + off, bytes(rec))
        e.call(SLOTS, (seg, off))
        after = e.rb(seg * 16 + off, REC)
        cases.append([levels, old, rec[0x13], rec[0x15], rec[0xEF], dual, list(after[0x132:0x14E])])
    with open(out, 'w') as f:
        json.dump(dict(program='SotSB v1.3 GAME.OVR', slots=SLOTS, dual=DUAL, cases=cases), f)
    print(len(cases), 'cases')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
