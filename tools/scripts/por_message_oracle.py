#!/usr/bin/env python3
"""The effect message START 0x2B8B and the cast message GAME.OVR 0x2A332 from the program itself, under unicorn
(por_emu.py), for GoldBox.Client's MessageProgramTests (view3d.md "Font").

Usage: python3 -I por_message_oracle.py GAMEDIR OUT.json

Both run whole with their callees trapped and logged in order (arguments read at entry):
- 0x2B8B(creature, effect flag, text): the creature message START 0x228C (text, colour, pause), the sound bracket
  START 0x8C85, the cue START 0x8BBC, the frame builder START 0x257E, the in-view test GAME.OVR 0x30E54 (answered by
  the case), the creature's column / row 0x31321 / 0x31349 (the case's square), the scroll 0x310D0, the icon size
  0x31399 (1), the sprite draw START 0x53B1 (its frame number), the page show START 0x6192, Delay START 0xA69C; the
  game-speed delay START 0x7E4E runs (its Delay logged). DS:49F3 = 5 (a fight) or 3.
- 0x2A332(creature, verb, spell): 0x228C, the blanks START 0x4047, the string draw START 0x76B6 (column, row, colour,
  text), the name draw START 0x23B6, START 0x2383, Delay; DS:28E9 + 0x29 · spell holds a made-up spell name.
Nothing from the game is stored but the program's own words the messages pass (private fixture).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

EFFECT = (0xBA, 0x1FEB)   # 0x2B8B
CAST = 0x2A332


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
        self.log = []
        self.case = {}
        self.creature = e.alloc(0x200)
        self.buf = e.alloc(0x200)
        L = self.log
        S = e._trap

        def pstr(seg, off):
            n = e.rb(seg * 16 + off)[0]
            return e.rb(seg * 16 + off + 1, n).hex()

        def msg(e):
            L.append(['msg', pstr(e.arg(6), e.arg(4)), e.arg(2) & 0xFF, e.arg(0) & 0xFF])
            e.pop_ret(12)
        S(0x228C, msg)
        S(0x8C85, lambda e: (L.append(['autostop', e.arg(0)]), e.pop_ret(2)))
        S(0x8BBC, lambda e: (L.append(['cue', e.arg(0)]), e.pop_ret(2)))
        S(0x257E, lambda e: (L.append(['frames', e.arg(0) & 0xFF]), e.pop_ret(2)))
        S(0x53B1, lambda e: (L.append(['sprite', e.arg(10) & 0xFF, e.arg(14), e.arg(12)]), e.pop_ret(16)))
        S(0x6192, lambda e: (L.append(['show']), e.pop_ret(0)))
        S(0xA69C, lambda e: (L.append(['delay', e.arg(0)]), e.pop_ret(2)))
        S(0x4047, lambda e: (L.append(['blank', e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF]), e.pop_ret(8)))
        S(0x76B6, lambda e: (L.append(['text', e.arg(8) & 0xFF, e.arg(6) & 0xFF, e.arg(4) & 0xFF, pstr(e.arg(2), e.arg(0))]), e.pop_ret(10)))
        S(0x23B6, lambda e: (L.append(['name', e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF]), e.pop_ret(10)))
        S(0x2383, lambda e: (L.append(['clear']), e.pop_ret(0)))
        e.trap_ovr(0x30E54, lambda e: (L.append(['inview?']), e.pop_ret(6, self.case['inview'])))
        e.trap_ovr(0x31321, lambda e: e.pop_ret(4, self.case['x']))
        e.trap_ovr(0x31349, lambda e: e.pop_ret(4, self.case['y']))
        e.trap_ovr(0x310D0, lambda e: (L.append(['scroll', e.arg(6), e.arg(4), e.arg(2), e.arg(0)]), e.pop_ret(8)))
        e.trap_ovr(0x31399, lambda e: e.pop_ret(4, 1))

    def text(self, s):
        seg, off = self.buf
        self.e.wb(seg * 16 + off, bytes([len(s)]) + s)
        return seg, off

    def effect(self, fight, flag, speed, inview, s, x, y):
        e = self.e
        self.log.clear()
        self.case = {'inview': inview, 'x': x, 'y': y}
        e.set_dsb(0x49F3, 5 if fight else 3)
        e.set_dsb(0x49E2, speed)
        cseg, coff = self.creature
        tseg, toff = self.text(s)
        e.call(EFFECT, (cseg, coff, flag, tseg, toff))
        return {'fight': fight, 'flag': flag, 'speed': speed, 'inview': inview, 'x': x, 'y': y, 'text': s.hex(),
                'cue_damage': e.dsw(0x261A), 'cue_effect': e.dsw(0x261C), 'log': list(self.log)}

    def cast(self, fight, speed, spell, verb, name, cname):
        e = self.e
        self.log.clear()
        e.set_dsb(0x49F3, 5 if fight else 3)
        e.set_dsb(0x49E2, speed)
        e.wb(e.ds(0x28E9 + 0x29 * spell), bytes([len(name)]) + name)
        cseg, coff = self.creature
        e.wb(cseg * 16, bytes([len(cname)]) + cname)
        vseg, voff = self.text(verb)
        e.call(CAST, (cseg, coff, vseg, voff, spell))
        return {'fight': fight, 'speed': speed, 'spell': spell, 'verb': verb.hex(), 'name': name.hex(),
                'creature': cname.hex(), 'log': list(self.log)}


def main(argv):
    if len(argv) != 3:
        print(__doc__, file=sys.stderr)
        return 2
    o = Oracle(argv[1])
    rng = random.Random(6403)
    letters = b'ABCDEFGHIJKLMNOPQRSTUVWXYZ '
    effects, casts = [], []
    for k in range(240):
        s = bytes(rng.choice(letters) for _ in range(rng.choice([0, 5, 30, 40, 41, 55])))
        effects.append(o.effect(k % 4 != 0, k % 2, rng.randint(0, 9), rng.randint(0, 1), s, rng.randint(0, 30),
                                rng.randint(0, 30)))
    for k in range(120):
        name = bytes(rng.choice(letters) for _ in range(rng.randint(1, 20)))
        cname = bytes(rng.choice(letters) for _ in range(rng.randint(1, 15)))
        verb = bytes(rng.choice(letters) for _ in range(rng.randint(0, 12)))
        casts.append(o.cast(k % 2 == 0, rng.randint(0, 9), rng.randint(1, 60), verb, name, cname))
    with open(argv[2], 'w') as f:
        json.dump({'effect': effects, 'cast': casts}, f, separators=(',', ':'))
    print(len(effects), 'effect cases', len(casts), 'cast cases')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
