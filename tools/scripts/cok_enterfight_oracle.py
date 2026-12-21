#!/usr/bin/env python3
"""Champions of Krynn v1.2: the entry into the fight tpov_00db:22b7(creature, hit points, text), the routine handlers
13, 32 and 76 call (CoK's Curse tpov_00e3:24c7), run by the program itself (por_emu.py, unicorn) on made-up combat
maps, for GoldBox.Core's CokEnterFightProgramTests (s226).

Usage: python3 -P cok_enterfight_oracle.py GAMEDIR OUT.json [COUNT]   (GAMEDIR: the CoK v1.2 files; needs unicorn 2.x)

Each case: cok_map_oracle.py's random scene (arena cells, up to eight creatures in the slots DS:623F with record
pointers DS:68D1, the grid rebuilt by tpov_0116:0375); the creature is a random slot's record, its icon size +0xCF its
slot's size (sometimes with bit 7 set), its status +0x188, in-play +0x189 and hit points +0x197 random; DS:4B49 = 5
(the combat map) in most cases, else another mode; DS:71AD random. The routine runs for real with the placement
tpov_0116:10f3 (its probe :0c9d and the rebuild :0375); the redraw :0500, the icon draw :096b, the icon :12ef, the
effect message tpov_00e6:228c and the side count :268a are trapped and logged (DS:71AD at :12ef). Out: the answer,
the creature's three bytes, DS:71AD and the slot table (x, y, size) afterwards.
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

UDB, U0116, U00E6 = 0x33FAB, 0x3F310, 0x365A6
ENTER = UDB + 0x22B7
REDRAW, DRAW, ICON = U0116 + 0x0500, U0116 + 0x096B, U0116 + 0x12EF
MESSAGE, COUNT = U00E6 + 0x228C, U00E6 + 0x268A
SLOTS, PTRS, MODE, FLAG = 0x623F, 0x68D1, 0x4B49, 0x71AD
TEXTS = ['gates in', 'goes mad!', 'takes a new form']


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
        e.trap_ovr(ICON, self._icon)
        e.trap_ovr(MESSAGE, self._message)
        e.trap_ovr(COUNT, self._count)

    def who(self, seg, off):
        return self.ptrs.index((seg, off)) if (seg, off) in self.ptrs else -1

    def _redraw(self, e):
        self.calls.append(['redraw', e.arg(0) & 0xFF])
        e.pop_ret(6)

    def _draw(self, e):
        self.calls.append(['draw', e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(8)

    def _icon(self, e):
        # :12ef(creature far, 3, 0): pushed seg, off, 3, 0
        self.calls.append(['icon', self.who(e.arg(6), e.arg(4)), e.arg(2) & 0xFF, e.arg(0) & 0xFF, e.dsb(FLAG)])
        e.pop_ret(8)

    def _message(self, e):
        # :228c(creature far, 1, text far): pushed creature seg, off, 1, text seg, off
        lin = e.arg(2) * 16 + e.arg(0)
        text = e.rb(lin + 1, e.rb(lin)[0]).decode('latin-1')
        self.calls.append(['message', self.who(e.arg(8), e.arg(6)), text, e.arg(4) & 0xFF])
        e.pop_ret(10)

    def _count(self, e):
        self.calls.append(['count'])
        e.pop_ret(0)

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
            v = rng.choice([size, size, size, size | 0x80])
            sizes.append(v)
            e.wb(s * 16 + o + 0xCF, [v])
        who = rng.randrange(n)
        s, o = self.ptrs[who]
        before = [rng.choice([0, 1, 2, 3, 4, 5, 6, rng.randrange(256)]), rng.choice([0, 1, rng.randrange(256)]),
                  rng.randrange(256)]
        e.wb(s * 16 + o + 0x188, before[:2])
        e.wb(s * 16 + o + 0x197, before[2:])
        mode = 5 if rng.random() < 0.8 else rng.choice([0, 1, 2, 4, 6])
        e.set_dsb(MODE, mode)
        flag = rng.choice([0, 0, 1, rng.randrange(256)])
        e.set_dsb(FLAG, flag)
        hp = rng.choice([20, rng.randrange(256)])
        text = rng.choice(TEXTS)
        ts, to = e.alloc(0x40)
        e.wb(ts * 16, bytes([len(text)]) + text.encode('latin-1'))
        self.calls = []
        e.call(ENTER, [s, o, hp, ts, to], limit=50_000_000)
        answer = e.uc.reg_read(__import__('unicorn').x86_const.UC_X86_REG_AX) & 0xFF
        after = list(e.rb(s * 16 + o + 0x188, 2)) + list(e.rb(s * 16 + o + 0x197, 1))
        slots = [list(e.rb(e.ds(SLOTS + 4 * k), 4))[:2] + [e.rb(e.ds(SLOTS + 4 * k + 3))[0]] for k in range(1, n + 1)]
        return {'cells': c['cells'], 'places': places, 'sizes': sizes, 'who': who, 'mode': mode, 'flag': flag,
                'hp': hp, 'text': text, 'before': before,
                'out': {'answer': answer, 'after': after, 'flag': e.dsb(FLAG), 'calls': self.calls, 'slots': slots}}


def main():
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 400
    o = Oracle(sys.argv[1])
    rng = random.Random(2262)
    cases = [o.case(rng) for _ in range(count)]
    with open(sys.argv[2], 'w') as f:
        json.dump({'routine': 'tpov_00db:22b7', 'cases': cases}, f, indent=0)
    yes = sum(1 for c in cases if c['out']['answer'])
    print('%d cases, %d entered, %d refused' % (len(cases), yes, len(cases) - yes))


if __name__ == '__main__':
    main()
