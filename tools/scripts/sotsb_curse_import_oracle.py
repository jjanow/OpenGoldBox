#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the import of a Curse of the Azure Bonds character, tpov_00f8:13c3 (OVR 0x24CB0;
LoadChar tpov_00f8:1ceb calls it with DS:8DBA = 0 on the 0x1A6-byte .GUY it read), run by the program itself
(por_emu.py, unicorn) on made-up Curse records, for GoldBox.Core's SotsbCurseImportTests (docs/re/sotsb-start-menu.md §3).

Usage (run with ``python3 -P -E``: ``-I`` hides a user-site unicorn; needs unicorn 2.x; inputs are untrusted data):
    sotsb_curse_import_oracle.py GAMEDIR [N] > curse_import.json

The routine is nested in LoadChar: it reads its parent's frame through the static link it is given (the caller's BP),
the new record's pointer at [BP + 10] and the Curse buffer's at [BP - 0x1C4]. Here a made-up frame in the stack segment
holds both. Nothing is trapped: the routine only moves bytes (FillChar, Move, string copies). Output per case: the
439-byte record, or null when the routine does not return (a name of spaces only). The header holds DS:4C00-4EFF (the race / gender Strength limits DS:4D9F it reads).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu, STACKSEG  # noqa: E402

REC, GUY = 0x1B7, 0x1A6
IMPORT = 0x24CB0
FRAME = 0xE000  # the made-up parent BP (below the stack Emu.call uses)
DUMP_BASE, DUMP_LEN = 0x4C00, 0x300


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = Emu(start, ovr)

    def run(self, guy):
        e = self.e
        e.reset_heap()
        dst = e.alloc(REC)
        e.wb(dst[0] * 16, bytes([0xA5]) * REC)  # the routine clears it first
        src = e.alloc(GUY)
        e.wb(src[0] * 16, bytes.fromhex(guy))
        e.wb(STACKSEG * 16 + FRAME + 10, struct.pack('<HH', dst[1], dst[0]))
        e.wb(STACKSEG * 16 + FRAME - 0x1C4, struct.pack('<HH', src[1], src[0]))
        try:
            e.call(IMPORT, [FRAME], limit=5_000_000)
        except RuntimeError:
            # a name of spaces only: the leading-space loop never ends (the copy leaves byte 1 a space)
            return None
        return e.rb(dst[0] * 16, REC).hex()


def cases(n, seed):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        g = bytearray(rng.randrange(256) for _ in range(GUY))
        name = bytes(rng.randrange(0x41, 0x5B) for _ in range(rng.randrange(0, 14)))
        pad = rng.choice([0, 0, 1, 2])
        tail = rng.choice([0, 0, 1, 3])
        text = b' ' * pad + name + b' ' * tail
        text = text[:15]
        g[0] = len(text)
        g[1:1 + len(text)] = text
        if rng.random() < 0.1:
            g[0] = rng.randrange(256)
        g[0x74] = rng.choice([rng.randrange(8), rng.randrange(8), rng.randrange(1, 8), rng.randrange(256)])
        g[0x119] = rng.choice([0, 1, 0, 1, rng.randrange(256)])
        g[0x10] = rng.choice([rng.randrange(3, 19), 18, 17, rng.randrange(256)])
        out.append({'guy': g.hex()})
    return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 600
    o = Oracle(gamedir)
    dump = o.e.rb(o.e.ds(DUMP_BASE), DUMP_LEN).hex()
    res = []
    for c in cases(n, 15604):
        c['record'] = o.run(c['guy'])
        res.append(c)
    json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routines': ['tpov_00f8:13c3'],
               'ds_base': DUMP_BASE, 'ds': dump, 'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
