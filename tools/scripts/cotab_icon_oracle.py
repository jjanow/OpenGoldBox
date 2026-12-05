#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the icon editor tpov_00a7:3ec6 (OVR 0x23EAD; Create's step after the name) run by
the program itself (por_emu.py, unicorn), for GoldBox.Core's IconEditor in its Curse form
(CotabIconEditorProgramTests; docs/re/cotab-start-menu.md "The icon editor"). The pattern is por_icon_oracle.py's.

Usage (run with ``python3 -I``; needs unicorn 2.x and capstone; inputs are untrusted data):
    cotab_icon_oracle.py GAMEDIR OUT.json

Each case puts a record with random icon bytes (head 0x141, weapon 0x142, order 0x143, size 0x144, colours
0x145..0x14A) at DS:6520, sets the video byte DS:5000 (0 CGA, 1 EGA, 2 Tandy) and answers the editor's menus
(tpov_0104:03d8) with a random walk of the keys the shown line offers (its hotkeys, or 0 for Escape), read from the
routine's state byte [bp-8]; now and then the menu answers an extended key, which the routine ignores. After a number
of keys it walks out (Keep or Exit in the sub-menus, Exit on the main menu) and answers the question tpov_0104:11e4
No a few times, then Yes. The keys ('0' Escape, 'x' an extended key), the answers, the number of bottom-line messages
(root:579f: the colour menus refused on CGA) and the icon bytes the routine leaves are written out.

Drawing, the icon builders (tpov_00a1:0a90, tpov_00a7:3c5b / 3b7c), the screen set-up and restore (tpov_0121:00f2 /
0130, tpov_0104:07ee, tpov_012a:0156) and the text output are trapped; the menu logic and the run-time library calls
(strings, sets, Move) run. Nothing from the game is stored by this script; the output holds only bytes it computed.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from por_chargen_oracle import find, retf_bytes  # noqa: E402

from unicorn.x86_const import UC_X86_REG_BP  # noqa: E402

REC = 0x1A6
ICON = 0x23EAD
MENU, YES_NO = 0x3C465, 0x3D271
STUB_OVR = [0x1C1C1, 0x23C42, 0x23B63, 0x4012E, 0x4016C, 0x3C87B, 0x41593]
ROOT_DRAW = {0x5029: 0xC, 0x1330: 0}
MESSAGE_LINE = 0x579F
CUR_CHAR, VIDEO = 0x6520, 0x5000
FIRST = 0x141

# The hotkeys of each menu line (DS:0723 + 41·state): the routine only ever gets these, or 0 (Escape).
KEYS = {1: 'P12SE', 2: 'HWE', 5: 'NPKE'}


class Oracle:
    def __init__(self, gamedir):
        self.e = e = Emu(open(find(gamedir, 'START.EXE'), 'rb').read(), open(find(gamedir, 'GAME.OVR'), 'rb').read())
        for o in STUB_OVR:
            e.trap_ovr(o, Emu.ret(retf_bytes(e.O, o)))
        for off, n in ROOT_DRAW.items():
            e.trap_start(0, off, Emu.ret(n))
        e.trap_start(0, MESSAGE_LINE, self._message)
        e.trap_ovr(MENU, self._menu)
        e.trap_ovr(YES_NO, self._yes_no)

    def _message(self, e):
        self.messages += 1
        e.pop_ret(8)

    def _menu(self, e):
        bp = e.uc.reg_read(UC_X86_REG_BP)
        frame = 0x2000 * 16 + bp  # the editor's frame (SS = the emulator's stack segment)
        state = e.rb(frame - 8)[0]
        high = e.rb(frame - 0x17)[0]
        key = self.choose(state, high)
        self.keys.append(key)
        # tpov_0104:03d8(var extended: boolean (last pushed), …): the key in AL
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 4, 4))
        e.wb(seg * 16 + off, b'\x01' if key == 'x' else b'\x00')
        e.pop_ret(0x16, 0x48 if key == 'x' else ord(key) if key != '0' else 0)

    def choose(self, state, high):
        size = self.e.rb(self.rec + 0x144)[0]
        if state == 3:
            keys = 'WB' + ('F' if high else 'H') + 'SALE'
        elif state == 4:
            keys = ('S' if size == 2 else 'L') + 'KE'
        else:
            keys = KEYS[state]
        if self.budget > 0:
            self.budget -= 1
            r = self.rng.random()
            if r < 0.08:
                return '0'
            if r < 0.11:
                return 'x'
            k = self.rng.choice(keys)
            # Leave the main menu only at the end of the walk.
            return self.rng.choice('P12S') if state == 1 and k == 'E' else k
        if state == 5:
            return self.rng.choice('KE0')
        return self.rng.choice('E0')

    def _yes_no(self, e):
        yes = self.noes == 0
        self.answers.append('Y' if yes else 'N')
        if not yes:
            self.noes -= 1
            self.budget = self.rng.randrange(0, 30)
        e.pop_ret(0xA, ord('Y') if yes else ord('N'))

    def run(self, rng, icon, video, steps, noes):
        e = self.e
        e.reset_heap()
        seg, off = e.alloc(REC)
        self.rec = seg * 16 + off
        e.wb(self.rec + FIRST, icon)
        e.set_dsptr(CUR_CHAR, (seg, off))
        e.set_dsb(VIDEO, video)
        self.rng = rng
        self.budget = steps
        self.noes = noes
        self.keys = []
        self.answers = []
        self.messages = 0
        e.call(ICON)
        return {'icon': bytes(icon).hex(), 'video': video, 'keys': ''.join(self.keys),
                'answers': ''.join(self.answers), 'messages': self.messages, 'after': e.rb(self.rec + FIRST, 10).hex()}


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    o = Oracle(gamedir)
    rng = random.Random(1989)
    cases = []
    for n in range(700):
        icon = [rng.randrange(14), rng.randrange(32), rng.randrange(8), rng.choice((1, 2))] + \
            [rng.randrange(256) for _ in range(6)]
        if n % 7 == 0:
            icon[4:] = [0] * 6  # zero colour bytes: the nibbles wrap below 0
        steps = rng.choice((0, 1, 3, 8, 20, 60))
        video = 0 if n % 6 == 5 else 2 if n % 11 == 3 else 1
        cases.append(o.run(rng, bytes(icon), video, steps, rng.choice((0, 0, 1, 2))))
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, indent=0)
    print('%d cases, %d keys, %d messages' % (len(cases), sum(len(c['keys']) for c in cases),
                                              sum(c['messages'] for c in cases)))


if __name__ == '__main__':
    main()
