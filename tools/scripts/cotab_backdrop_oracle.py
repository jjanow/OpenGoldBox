#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the 3D backdrop run by the program itself (por_emu.py, unicorn), for GoldBox.Core's
CotabBackdropProgramTests (docs/re/cotab-program-tables.md §4b).

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_backdrop_oracle.py GAMEDIR OUT.json [N]

Three kinds of case:
- ``map``: the CGA band maps tpov_010d:0014 (horizon 1), :0048 (horizon 2), :007c (ground) on every byte 0..255
  (nested procedures: the byte pushed first, the parent's frame link last).
- ``draw``: tpov_0116:0184 with the video byte DS:5000 (0 CGA, 1 EGA, 2 Tandy), the four band bytes DS:7224-7227, the
  facing DS:722B, the hour (area word 0x192 behind DS:4FB2) and the event byte of the party's square (the map read
  tpov_0116:07a5 is trapped and answers it). The fill root:3fc7 and the picture draw root:2c23 are trapped and
  logged (their argument words, the far pointers as seg:off); DS:723A / 723E / 7242 hold the markers 0x723A / 0x723E
  / 0x7242 as offsets so the log names the picture.
- ``redraw``: tpov_010d:00ba with DS:5000, DS:8B81, DS:7602 / 7603, DS:72A4, DS:4FE0, the area words 0x1CC, 0x1F6,
  0x1FA, 0x1FC (sky list indices 0..15) and the event byte; the wall draw tpov_0116:0820 and tpov_0110:087a are
  trapped. Out: DS:7224-7228, DS:722D, DS:759A, the calls trapped.
No game data in this file or its output beyond the program's own answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

MAPS = {'horizon1': 0x3D502, 'horizon2': 0x3D536, 'ground': 0x3D56A}   # tpov_010d:0014 / :0048 / :007c
DRAW = 0x3E146     # tpov_0116:0184
REDRAW = 0x3D5A8   # tpov_010d:00ba
EVENT = 0x3E767    # tpov_0116:07a5 (x, y bytes), retf 4
WALLS = 0x3E7E2    # tpov_0116:0820 (facing, y, x), retf 6
CLEAR = 0x3DF20    # tpov_0110:087a, retf 0
FILL = (0, 0x3FC7)     # root:3fc7: far ptr, far ptr, colour, rows, x, y, ?: 18 bytes
PICTURE = (0, 0x2C23)  # root:2c23: far ptr, far ptr, flag, flag, row, column: 16 bytes


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 1500
    with open(find(gamedir, 'START.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    state = {}

    def words(em, n):
        return [em.arg(2 * k) for k in range(n)]

    def fill(em):
        # nearest word first: the screen pointer (seg, off as two words), the fill pattern pointer, then colour,
        # rows, x (bytes), y, and the last word
        w = words(em, 9)
        state['calls'].append(['fill'] + w)
        em.pop_ret(18)

    def picture(em):
        # nearest word first: the screen pointer (2 words), the picture pointer (offset = marker, segment), the two
        # flag bytes, the text row, the text column
        w = words(em, 8)
        state['calls'].append(['picture'] + w)
        em.pop_ret(16)

    def event(em):
        state['eventCalls'].append([em.arg(2) & 0xFF, em.arg(0) & 0xFF])
        em.pop_ret(4, state['event'])

    def walls(em):
        state['calls'].append(['walls', em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0) & 0xFF])
        em.pop_ret(6)

    def clear(em):
        state['calls'].append(['clear'])
        em.pop_ret(0)

    e.trap_start(*FILL, fill)
    e.trap_start(*PICTURE, picture)
    e.trap_ovr(EVENT, event)
    e.trap_ovr(WALLS, walls)
    e.trap_ovr(CLEAR, clear)

    cases = []
    for name, off in MAPS.items():
        for b in range(256):
            al, _ = e.call(off, [b, 0xBEEF])
            cases.append({'kind': 'map', 'routine': name, 'arg': b, 'result': al & 0xFF})

    rng = random.Random(0xC07AB5)
    skies = [0, 15, 4, 11, 13, 2, 9, 14]
    for n in range(count):
        e.reset_heap()
        area = e.alloc(0x800)
        e.set_dsptr(0x4FB2, area)
        alin = area[0] * 16 + area[1]
        state.clear()
        state['calls'] = []
        state['eventCalls'] = []
        state['event'] = rng.choice([0, 0x11, 0x7F, 0x80, 0x86, 0xFF, rng.randrange(256)])
        video = rng.choice([0, 1, 1, 1, 2])
        e.set_dsb(0x5000, video)
        e.set_dsb(0x7229, rng.randrange(16))
        e.set_dsb(0x722A, rng.randrange(16))
        e.set_dsb(0x722B, rng.choice([0, 2, 4, 6, 0, 2, 4, 6, rng.randrange(256)]))
        for k, p in enumerate((0x723A, 0x723E, 0x7242)):
            e.set_dsptr(p, (0x1000 + k, p))
        if n % 2 == 0:
            kind = 'draw'
            bands = [rng.choice(skies + [11, 11, rng.randrange(256)]), rng.randrange(16), rng.randrange(16),
                     rng.randrange(16)]
            for k, v in enumerate(bands):
                e.set_dsb(0x7224 + k, v)
            hour = rng.choice(list(range(24)) + [rng.randrange(65536)])
            e.wb(alin + 0x192, struct.pack('<H', hour))
            e.call(DRAW)
            cases.append({'kind': kind, 'video': video, 'bands': bands, 'facing': e.dsb(0x722B), 'hour': hour,
                          'event': state['event'], 'eventCalls': state['eventCalls'], 'calls': state['calls']})
        else:
            kind = 'redraw'
            before = [rng.randrange(16) for _ in range(5)]
            for k, v in enumerate(before):
                e.set_dsb(0x7224 + k, v)
            flag = rng.choice([0, 1, 1])
            e.set_dsb(0x8B81, flag)
            c602 = rng.choice([0x41, 0xDB, 0x0B, 9, 6, rng.randrange(256)])
            c603 = rng.choice([9, 8, 0x41, 0xE8, rng.randrange(256)])
            e.set_dsb(0x7602, c602)
            e.set_dsb(0x7603, c603)
            e.set_dsb(0x72A4, rng.choice([0x50, 0xFF, rng.randrange(256)]))
            e.set_dsb(0x4FE0, rng.choice([0, 0, 0, 1]))
            b759a = rng.choice([0, 1])
            e.set_dsb(0x759A, b759a)
            w = {0x1CC: rng.choice([0, 1, 1, 1]), 0x1F6: rng.choice([0, 0, 1]), 0x1FA: rng.randrange(16),
                 0x1FC: rng.randrange(16)}
            for o, v in w.items():
                e.wb(alin + o, struct.pack('<H', v))
            e.call(REDRAW)
            cases.append({'kind': kind, 'video': video, 'before': before, 'flag8B81': flag, 'c7602': c602,
                          'c7603': c603, 'ds72A4': e.dsb(0x72A4), 'ds4FE0': e.dsb(0x4FE0), 'ds759ABefore': b759a,
                          'words': {'%X' % o: v for o, v in w.items()}, 'event': state['event'],
                          'after': [e.dsb(0x7224 + k) for k in range(5)], 'ds722D': e.dsb(0x722D),
                          'ds759A': e.dsb(0x759A), 'calls': state['calls']})
    with open(out, 'w') as f:
        json.dump({'skyList': list(e.rb(e.ds(0x0A8A), 16)), 'cases': cases}, f, indent=0)
    for k in ('map', 'draw', 'redraw'):
        print('%s: %d cases' % (k, sum(1 for c in cases if c['kind'] == k)))


if __name__ == '__main__':
    main()
