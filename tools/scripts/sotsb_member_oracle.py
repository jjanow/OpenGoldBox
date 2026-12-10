#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: run the member selection tpov_0100:39ae (OVR 0x2AB0F) under unicorn.

Usage (run with ``python3 -I``; inputs are untrusted data):
    sotsb_member_oracle.py GAMEDIR > member.json

The routine (docs/re/sotsb-start-menu.md, the character gate) takes an extended key byte and moves the current member
DS:7D38 along the party list (head DS:7D3C, links at record +0x19D) while DS:A602 or DS:A603 is 0. Every case: a list
of 0..8 empty records, the current member (-1 = nil, -2 = a record outside the list whose link is nil), a key, the two
mouse bytes; the output is the current member after it (index, -1 = nil, -2 = the outside record).

Output: JSON {"members": [...]}; nothing from the game is stored.
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

SELECT = 0x2AB0F   # tpov_0100:39ae
REC, NEXT = 0x1B7, 0x19D
KEYS = [0x00, 0x47, 0x48, 0x4B, 0x4D, 0x4F, 0x50, 0x51, 0x49]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def main(argv):
    if len(argv) < 2:
        print(__doc__, file=sys.stderr)
        return 2
    with open(find(argv[1], 'START.EXE'), 'rb') as f:
        start = f.read()
    with open(find(argv[1], 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(start, ovr)
    out = []
    for size in range(0, 9):
        for cur in range(-2, size):
            for key in KEYS:
                for a602, a603 in ((0, 0), (1, 0), (0, 1), (1, 1)):
                    e.reset_heap()
                    recs = [e.alloc(REC) for _ in range(size)]
                    for i, r in enumerate(recs):
                        nxt = recs[i + 1] if i + 1 < size else (0, 0)
                        e.wb(r[0] * 16 + NEXT, struct.pack('<HH', nxt[1], nxt[0]))
                    outside = e.alloc(REC)
                    e.set_dsptr(0x7D3C, recs[0] if recs else (0, 0))
                    start_ptr = outside if cur == -2 else (recs[cur] if cur >= 0 else (0, 0))
                    e.set_dsptr(0x7D38, start_ptr)
                    e.set_dsb(0xA602, a602)
                    e.set_dsb(0xA603, a603)
                    e.call(SELECT, [key])
                    p = e.dsptr(0x7D38)
                    after = -2 if p == outside else (recs.index(p) if p in recs else (-1 if p == (0, 0) else -3))
                    out.append({'size': size, 'current': cur, 'key': key, 'a602': a602, 'a603': a603,
                                'after': after})
    json.dump({'members': out}, sys.stdout, indent=0)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
