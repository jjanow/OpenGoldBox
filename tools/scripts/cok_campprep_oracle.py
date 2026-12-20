"""Champions of Krynn v1.2: the camp's memorised-spell sort and preparation time run by the program itself
(por_emu.py, unicorn) on made-up records, for CokCampPrepProgramTests.

Usage: python3 -P cok_campprep_oracle.py GAMEDIR OUT.json [COUNT]   (GAMEDIR: the CoK v1.2 files; needs unicorn 2.x)

- ``sort``: tpov_009a:0fb2 (OVR 0x1B620) on the current record (DS:6096): the 58 memorised bytes +0x1E..+0x57 before
  and after (i 0..0x38, j i..0x39, swap when (m[j] & 0x7F) < (m[i] & 0x7F)). Curse's partner is tpov_009d:086f.
- ``prep``: tpov_009a:0032 (OVR 0x1A6A0)(far record): the minutes (AX) and the hours byte +0x58, with no items
  (+0x143 nil); levels come from the program's spell table DS:31B4 (16 bytes per spell, byte 0). A memorised level 0
  counts 1. The scroll path (tpov_00ba:5728, item bytes +0x3C..+0x3E) is not run here.
The seed is fixed. Nothing from the game is stored: inputs are random and the output is the program's answers.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x199
SORT, PREP, CUR = 0x1B620, 0x1A6A0, 0x6096


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


def slots(rng):
    fill = rng.choice([0.0, 0.1, 0.4, 0.9])
    return [(rng.randrange(1, 108) | (0x80 if rng.random() < 0.5 else 0)) if rng.random() < fill else 0
            for _ in range(58)]


def main():
    gamedir, outp = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 300
    e = Emu(open(find(gamedir, 'START.EXE'), 'rb').read(), open(find(gamedir, 'GAME.OVR'), 'rb').read())
    rng = random.Random(0xC0CA4)
    sort, prep = [], []
    for _ in range(count):
        e.reset_heap()
        rec = e.alloc(REC)
        e.set_dsptr(CUR, rec)
        m = slots(rng)
        e.wb(lin(rec) + 0x1E, m)
        e.call(SORT)
        sort.append([bytes(m).hex(), e.rb(lin(rec) + 0x1E, 58).hex()])
    for _ in range(count):
        e.reset_heap()
        rec = e.alloc(REC)
        m = slots(rng)
        e.wb(lin(rec) + 0x1E, m)
        e.wb(lin(rec) + 0x58, [0xEE])
        ax = e.call(PREP, [rec[0], rec[1]])[0] & 0xFFFF
        prep.append([bytes(m).hex(), ax, e.rb(lin(rec) + 0x58, 1)[0]])
    with open(outp, 'w') as f:
        json.dump({'program': 'CoK v1.2 GAME.OVR tpov_009a:0fb2, tpov_009a:0032', 'sort': sort, 'prep': prep}, f,
                  indent=0)
    print('sort: %d, changed %d; prep: %d, hours %s' % (len(sort), sum(1 for a, b in sort if a != b), len(prep),
                                                       sorted({p[2] for p in prep})))


if __name__ == '__main__':
    main()
