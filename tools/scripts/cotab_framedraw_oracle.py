#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the picture frame draw tpov_0110:000a run by the program itself (por_emu.py,
unicorn), for GoldBox.Core's CotabFrameDrawProgramTests (docs/re/cotab-ecl.md §5, CLEARBOX).

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_framedraw_oracle.py GAMEDIR OUT.json [N]

Each case calls tpov_0110:000a(column, row, flag, frame pointer) with the area word 0x3FE ($4CFF) behind DS:4FB2
set, and logs the calls it makes: the plain copy root:3347 (frame, row, column), the recolour root:3853 (frame, 1,
0, DS:0AAA, DS:0A9A), the buffer draw root:2c23 (screen DS:5002, frame, flag, flag, row, column) and the view blit
root:3548, all trapped. Far pointers are logged as two words (offset, segment), nearest argument first; the screen
pointer DS:5002 holds the marker 0x5002:0x0B5C. No game data in this file or its output beyond the program's own
answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

FRAME = 0x3D6B0   # tpov_0110:000a
COPY = (0, 0x3347)      # far ptr, word, word: 8 bytes
RECOLOUR = (0, 0x3853)  # far ptr, byte, word, far ptr, far ptr: 16 bytes
PICTURE = (0, 0x2C23)   # far ptr, far ptr, flag, flag, row, column: 16 bytes
BLIT = (0, 0x3548)      # no arguments


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 600
    with open(find(gamedir, 'START.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    calls = []

    def trap(name, words, size):
        def run(em):
            calls.append([name] + [em.arg(2 * k) for k in range(words)])
            em.pop_ret(size)
        return run

    e.trap_start(*COPY, trap('copy', 4, 8))
    e.trap_start(*RECOLOUR, trap('recolour', 8, 16))
    e.trap_start(*PICTURE, trap('picture', 8, 16))
    e.trap_start(*BLIT, trap('blit', 0, 0))

    rng = random.Random(0xF4A3E)
    cases = []
    for n in range(count):
        e.reset_heap()
        area = e.alloc(0x800)
        e.set_dsptr(0x4FB2, area)
        alin = area[0] * 16 + area[1]
        e.set_dsptr(0x5002, (0x5002, 0x0B5C))
        cell = rng.choice([0, 0, 1, rng.randrange(65536)])
        e.wb(alin + 0x3FE, struct.pack('<H', cell))
        flag = rng.choice([0, 1, 1, rng.randrange(256)])
        ptr = rng.choice([(0, 0), (0x2000, 0x0010), (0, 0x0004), (0x3000, 0),
                          (rng.randrange(65536), rng.randrange(65536))])
        col, row = rng.choice([3, 3, rng.randrange(40)]), rng.choice([3, 3, rng.randrange(25)])
        del calls[:]
        e.call(FRAME, [col, row, flag, ptr[0], ptr[1]])
        cases.append({'cell4CFF': cell, 'flag': flag, 'segment': ptr[0], 'offset': ptr[1], 'column': col, 'row': row,
                      'calls': [list(c) for c in calls]})
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, indent=0)
    print('%d cases; calls per kind: %s' % (len(cases), {k: sum(1 for c in cases for x in c['calls'] if x[0] == k)
                                                       for k in ('copy', 'recolour', 'picture', 'blit')}))


if __name__ == '__main__':
    main()
