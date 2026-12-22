#!/usr/bin/env python3
"""Death Knights of Krynn DOS v1.10's sound unit from the program itself (docs/re/sound.md section 15): runs the root routines
that share the timer between the music driver and the effect driver under unicorn, with both drivers replaced by a log.

Usage: python3 -P dkk_sound_oracle.py GAMEDIR OUT.json [CASES]

Operations: startup root:5de7, song root:5dfd(n), effect root:5dc0(n), stop root:5e64, sound: the script's SOUND value v as
tpov_002f:2878 sends it (0x80 up: 5dfd(v & 7F); 1-6: 5dc0 of the byte DS:0001 + v; else nothing), silent: DS:987E = 5 and back
(Ctrl-S's cell, with root:5e64 as Ctrl-S calls it). Each keeps the log and the cells DS:9896 (state) and DS:98A0 (song).
The log: "load N" (root:5f5a), "music F" (the driver's function, root:6fc0), "in" / "out" (the timer, root:8364 / 8399),
"speaker T" / "tandy T" (the tune programmers root:872a / 8796) and "gate V" (root:8802).
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

MODE, STATE, SONG = 0x987E, 0x9896, 0x98A0
MODES = (4, 2, 3, 0)


class Unit(Emu):
    def __init__(self, gamedir):
        rd = lambda n: open(os.path.join(gamedir, n), 'rb').read()  # noqa: E731
        super().__init__(rd('START.EXE'), rd('GAME.OVR'))
        self.log = []
        self.set_dsb(SONG, 0xFF)  # the value the start-up leaves

        def trap(off, nbytes, line):
            def fn(*_):
                self.log.append(line() if callable(line) else line)
                self.pop_ret(nbytes, 0)
            self.trap_start(0, off, fn)
        trap(0x5F5A, 2, lambda: f'load {self.arg(0) & 0xFF}')
        trap(0x6FC0, 6, lambda: f'music {self.arg(4)}')
        trap(0x8364, 0, 'in')
        trap(0x8399, 0, 'out')
        trap(0x872A, 2, lambda: f'speaker {self.arg(0)}')
        trap(0x8796, 2, lambda: f'tandy {self.arg(0)}')
        trap(0x8802, 2, lambda: f'gate {self.arg(0)}')

    def op(self, op, arg, mode):
        self.log = []
        if op == 'startup':
            self.call((0, 0x5DE7), ())
        elif op == 'song':
            self.call((0, 0x5DFD), (arg,))
        elif op == 'effect':
            self.call((0, 0x5DC0), (arg,))
        elif op == 'stop':
            self.call((0, 0x5E64), ())
        elif op == 'silent':
            self.call((0, 0x5E64), ())
            self.set_dsb(MODE, 5 if arg else mode)
        elif op == 'sound':
            if arg >= 0x80:
                self.call((0, 0x5DFD), (arg & 0x7F,))
            elif 1 <= arg <= 6:
                self.call((0, 0x5DC0), (self.dsb(1 + arg),))
        return {'op': op, 'arg': arg, 'log': self.log, 'state': self.dsb(STATE), 'song': self.dsb(SONG)}


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 2
    rnd = random.Random(231)
    cases = []
    for k in range(int(argv[3]) if len(argv) > 3 else 200):
        u = Unit(argv[1])
        mode = MODES[k % len(MODES)]
        u.set_dsb(MODE, 5 if k % 11 == 10 else mode)
        ops = [u.op('startup', 0, mode)]
        for _ in range(rnd.randint(6, 16)):
            r = rnd.random()
            op, arg = (('song', rnd.randint(1, 3) if r < 0.2 else rnd.randint(1, 7)) if r < 0.35
                       else ('effect', rnd.choice([0, 1, 255, 16, 254] + 2 * list(range(2, 15)))) if r < 0.7
                       else ('sound', rnd.choice(list(range(0, 9)) + [0x7F] + list(range(0x81, 0x88)))) if r < 0.88
                       else ('stop', 0) if r < 0.93 else ('silent', rnd.randint(0, 1)))
            ops.append(u.op(op, arg, mode))
        cases.append({'mode': mode, 'silent': k % 11 == 10, 'ops': ops})
    with open(argv[2], 'w') as f:
        json.dump({'game': 'dkk', 'cases': cases}, f, separators=(',', ':'), sort_keys=True)
    print('cases', len(cases), 'operations', sum(len(c['ops']) for c in cases))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
