#!/usr/bin/env python3
"""Champions of Krynn v1.2: Dimension Door tpov_00ba:4446 (id 83) run by the program itself (por_emu.py, unicorn) on
made-up combat maps, for GoldBox.Core's CokDimensionDoorProgramTests (s226).

Usage: python3 -P cok_dimdoor_oracle.py GAMEDIR OUT.json [COUNT]   (GAMEDIR: the CoK v1.2 files; needs unicorn 2.x)

Each case: cok_map_oracle.py's random scene (arena cells, up to eight creatures in the slots DS:623F with record
pointers DS:68D1, the grid rebuilt by tpov_0116:0375); the caster is slot 1's record, put in DS:6096; every record's
icon size +0xCF is its slot's size, sometimes with bit 7 set or another value; DS:4B49 = 5 (the combat map); the aim
DS:710F / 7110 a random square near the caster (also a creature's square, an obstacle or off the arena). The routine
runs for real with the slot search :0c43, the placement :10f3 (its probe :0c9d and the rebuild :0375); the redraw
:0500, the icon draw :096b and the line tpov_00e6:1883 are trapped and logged. Out: the calls and the slot table
(x, y, size for every slot) afterwards.
The seed is fixed. Nothing from the game is stored: inputs are random and the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import cok_map_oracle  # noqa: E402

UBA, U0116, U00E6 = 0x2DC0B, 0x3F310, 0x365A6
DOOR = UBA + 0x4446
REDRAW, DRAW, LINE = U0116 + 0x0500, U0116 + 0x096B, U00E6 + 0x1883
SLOTS, PTRS, CUR, MODE, AIMX, AIMY = 0x623F, 0x68D1, 0x6096, 0x4B49, 0x710F, 0x7110


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        self.calls, self.ptrs = [], []
        e.trap_ovr(REDRAW, self._redraw)
        e.trap_ovr(DRAW, self._draw)
        e.trap_ovr(LINE, self._line)

    def who(self, seg, off):
        return self.ptrs.index((seg, off)) if (seg, off) in self.ptrs else -1

    def _redraw(self, e):
        # tpov_0116:0500(slot, a zero long): the slot is the last word pushed
        self.calls.append(['redraw', e.arg(0) & 0xFF])
        e.pop_ret(6)

    def _draw(self, e):
        # :096b(x, y, 0, 8) pushed in that order: the first pushed is the highest word
        self.calls.append(['draw', e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(8)

    def _line(self, e):
        w = [e.arg(2 * i) for i in range(6)]
        lin = w[3] * 16 + w[2]
        text = e.rb(lin + 1, e.rb(lin)[0]).decode('latin-1')
        self.calls.append(['line', self.who(w[5], w[4]), text, w[1] & 0xFF, w[0] & 0xFF])
        e.pop_ret(12)

    def case(self, rng):
        e = self.e
        c = cok_map_oracle.probe_case(e, rng)
        places = c['places']
        n = len(places)
        self.ptrs = []
        for k in range(1, n + 1):
            o, s = struct.unpack('<HH', e.rb(e.ds(PTRS + 4 * k), 4))
            self.ptrs.append((s, o))
        sizes = []
        for (x, y, size), (s, o) in zip(places, self.ptrs):
            v = rng.choice([size, size, size, size | 0x80, rng.choice([1, 2, 3, 4]), rng.randrange(256)])
            sizes.append(v)
            e.wb(s * 16 + o + 0xCF, [v])
        e.set_dsptr(CUR, self.ptrs[0])
        e.set_dsb(MODE, 5)
        cx, cy = places[0][0], places[0][1]
        r = rng.random()
        if r < 0.25 and n > 1:
            o = rng.choice(places[1:])
            ax, ay = o[0], o[1]
        elif r < 0.35:
            ax, ay = rng.choice([0, 49, 50, 0xFF, rng.randrange(256)]), rng.choice([0, 24, 25, 0xFF, rng.randrange(256)])
        else:
            ax, ay = (cx + rng.randint(-4, 4)) & 0xFF, (cy + rng.randint(-4, 4)) & 0xFF
        e.set_dsb(AIMX, ax)
        e.set_dsb(AIMY, ay)
        self.calls = []
        e.call(DOOR, limit=50_000_000)
        slots = [list(e.rb(e.ds(SLOTS + 4 * k), 4))[:2] + [e.rb(e.ds(SLOTS + 4 * k + 3))[0]] for k in range(1, n + 1)]
        return {'cells': c['cells'], 'places': places, 'sizes': sizes, 'aim': [ax, ay],
                'out': {'calls': self.calls, 'slots': slots}}


def main():
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 400
    o = Oracle(sys.argv[1])
    rng = random.Random(2261)
    cases = [o.case(rng) for _ in range(count)]
    with open(sys.argv[2], 'w') as f:
        json.dump({'routine': 'tpov_00ba:4446', 'cases': cases}, f, indent=0)
    moved = sum(1 for c in cases if c['out']['slots'][0][2] != 0)
    print('%d cases, %d placed, %d left with size 0' % (len(cases), moved, len(cases) - moved))


if __name__ == '__main__':
    main()
