#!/usr/bin/env python3
"""The camp's Rest for preparation (GAME.OVR 0x17FAB), the rest-time line (0x243BC), Display (0x187ED) and its list
append (0x18668) run by the program itself (por_emu.py, unicorn), for GoldBox.Core's CampRestProgramTests and
GoldBox.Client's CampDisplayProgramTests (docs/re/camp.md "Rest", "Display").

Usage: python3 -I por_campdisplay_oracle.py GAMEDIR OUT.json   (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

The set-up is por_clock_oracle.py's ClockOracle (the zones DS:49D2 / DS:49D6, ITEMS at DS:5582, its party builder:
records linked at +0x104 from DS:5D96, effects at +0x7F (9-byte records linked at +5), items at +0xC8), plus
GetMem / FreeMem (START 0xB1BF / 0xB1D4) on the emulator's arena. Kinds (fixed seed):
- prep: 0x17FAB(var flag) on a party of 1-6 with memorised bytes (bit 7 pending) and scrolls; 0x17831 runs inside;
  the rest loop 0x24A66 is trapped (the rest time DS:6DC2..6DCF logged, a scripted interrupted byte returned) and
  the redraw START 0x34AB trapped. Out: the rest time at the rest, the flag, the rest time after, each record's 0x2C.
- draw: 0x243BC(highlight) with a made-up rest time; 0x24331 runs inside; every START 0x76B6 call (column, row,
  colour, text) logged.
- display: 0x187ED on a party of 1-6 with made-up names and effect lists; 0x18668 runs inside; the list window
  0x2D669 trapped (every node's text and its flag +0x29 logged, Escape answered), the window START 0x41F8 and the
  redraw START 0x3379 trapped. Also the program's spell table bytes DS:3204 + 16k (k 1..56, byte 0) and names DS:28E9
  + 41k for the test's look-up.
0x18668 is nested in 0x187ED (it reaches the list tail through the parent's frame), so it runs inside Display only.
The output holds the program's spell names and effect texts: tests/fixtures-private only.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_clock_oracle import ClockOracle, REST, SHOW_TIME, scroll_item  # noqa: E402
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

PREP, DISPLAY, APPEND, LIST = 0x17FAB, 0x187ED, 0x18668, 0x2D669
TEXT, WINDOW, REDRAW, REDRAW2 = 0x76B6, 0x41F8, 0x3379, 0x34AB


class CampDisplayOracle(ClockOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e

        def getmem(em):
            seg, off = em.alloc(em.arg(0))
            em.uc.reg_write(UC_X86_REG_DX, seg)
            em.pop_ret(2, off)

        def text(em):
            s, o = em.arg(2), em.arg(0)
            n = em.rb(s * 16 + o)[0]
            self.log.append({'text': [em.arg(8) & 0xFF, em.arg(6) & 0xFF, em.arg(4) & 0xFF,
                                      em.rb(s * 16 + o + 1, n).decode('latin-1')]})
            em.pop_ret(10)

        def rest(em):
            self.log.append({'rest': self.rest_time()})
            em.pop_ret(0, self.interrupted)

        def listing(em):
            o, s = em.arg(14), em.arg(16)
            self.log.append({'list': self.nodes((s, o))})
            em.wb(em.arg(2) * 16 + em.arg(0), bytes(4))
            em.pop_ret(0x28, 0)

        def note(name, n):
            def f(em):
                self.log.append({'call': name})
                em.pop_ret(n)
            return f

        e._trap(0xB1BF, getmem)
        e._trap(0xB1D4, Emu.ret(6))
        e._trap(TEXT, text)
        e.trap_ovr(REST, rest)
        e.trap_ovr(SHOW_TIME, lambda em: None)  # ClockOracle's trap released: 0x243BC runs
        e.trap_ovr(LIST, listing)
        e._trap(WINDOW, note('window', 16))
        e._trap(REDRAW, note('redraw', 0))
        e._trap(REDRAW2, note('redraw2', 0))
        self.interrupted = 0

    def nodes(self, p):
        out = []
        while p != (0, 0) and len(out) < 200:
            lin = self.lin(p)
            n = self.e.rb(lin)[0]
            out.append([self.e.rb(lin + 1, min(n, 40)).decode('latin-1'), n, self.e.rb(lin + 0x29)[0]])
            o, s = struct.unpack('<HH', self.e.rb(lin + 0x2A, 4))
            p = (s, o)
        return out

    def name_bytes(self, rnd):
        n = rnd.choice([1, 4, 8, 14, 15])
        return [n] + [ord(rnd.choice('ABCDEFGHIJKLMNOPQRSTUVWXYZ ')) for _ in range(n)]

    def tables(self):
        e = self.e
        effects = [e.rb(e.ds(0x3204 + 16 * k))[0] for k in range(57)]
        names = []
        for k in range(57):
            lin = e.ds(0x28E9 + 41 * k)
            n = min(e.rb(lin)[0], 40)
            names.append(e.rb(lin + 1, n).decode('latin-1'))
        return effects, names


def prep_cases(o, rnd, n):
    out = []
    for _ in range(n):
        o.fresh()
        size = rnd.randint(1, 6)
        specs = []
        for _k in range(size):
            bts = {0x2C: rnd.choice([0, 1, 4, 6, 0xFF])}
            for i in range(21):
                if rnd.random() < 0.3:
                    bts[0x17 + i] = rnd.randint(1, 59) | (0x80 if rnd.random() < 0.6 else 0)
            items = [scroll_item(o, rnd, list(range(1, 60))) for _j in range(rnd.choice([0, 0, 1, 2]))]
            specs.append({'bytes': {str(k): v for k, v in bts.items()}, 'items': [i.hex() for i in items]})
        o.make_party([dict(s, items=[bytes.fromhex(i) for i in s['items']]) for s in specs])
        o.set_rest_time([rnd.randrange(10), rnd.randrange(6), rnd.randrange(24), rnd.choice([0, 0, 3]), 0, 0, 0])
        o.e.set_dsb(0x49F3, 2)
        o.interrupted = rnd.choice([0, 1])
        flag = o.e.alloc(2)
        o.e.wb(o.lin(flag), b'\xee\xee')
        o.e.call(PREP, [flag[0], flag[1]])
        out.append({'party': specs, 'interrupted': o.interrupted, 'log': o.log,
                    'flag': o.e.rb(o.lin(flag))[0], 'restTimeAfter': o.rest_time(),
                    'prepHours': [o.e.rb(o.lin(p) + 0x2C)[0] for p in o.ptrs]})
    return out


def draw_cases(o, rnd, n):
    out = []
    for _ in range(n):
        o.fresh()
        t = [rnd.randrange(10), rnd.randrange(6), rnd.choice([0, 5, 9, 12, 23, 99, 123, 255]),
             rnd.choice([0, 1, 9, 10, 99, 100, 200, 255]), rnd.randrange(3), 0, 0]
        o.set_rest_time(t)
        h = rnd.choice([0, 1, 2, 3, 4, 5, 6, 0xFF])
        o.e.call(SHOW_TIME, [h])
        out.append({'restTime': t, 'highlight': h, 'log': o.log})
    return out


def display_cases(o, rnd, n):
    ids = list(range(0, 100)) + [1, 2, 5, 8, 9, 10, 4, 7, 27, 31, 35, 44, 50, 54, 55, 59, 61, 71, 72, 89] * 3
    out = []
    for _ in range(n):
        o.fresh()
        size = rnd.randint(1, 6)
        specs = []
        for _k in range(size):
            nb = o.name_bytes(rnd)
            bts = {str(i): b for i, b in enumerate(nb)}
            effs = [(rnd.choice(ids), rnd.randint(0, 500)) for _j in range(rnd.choice([0, 0, 1, 2, 3, 5]))]
            specs.append({'bytes': bts, 'effects': effs})
        o.make_party(specs)
        o.e.call(DISPLAY, [])
        out.append({'party': specs, 'log': o.log})
    return out


def main(argv):
    if len(argv) != 3:
        print(__doc__, file=sys.stderr)
        return 2
    o = CampDisplayOracle(argv[1])
    rnd = random.Random(64172)
    out = {'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/por_campdisplay_oracle.py)'}
    out['prep'] = prep_cases(o, rnd, 300)
    out['draw'] = draw_cases(o, rnd, 300)
    out['display'] = display_cases(o, rnd, 300)
    out['spellEffects'], out['spellNames'] = o.tables()
    with open(argv[2], 'w') as f:
        json.dump(out, f, separators=(',', ':'))
    print(' '.join('%s %d' % (k, len(v)) for k, v in out.items() if isinstance(v, list)))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
