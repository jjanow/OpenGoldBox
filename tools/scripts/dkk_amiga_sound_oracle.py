#!/usr/bin/env python3
"""Death Knights of Krynn Amiga v1.0 sound fixtures from the program itself (docs/re/sound.md, its Death Knights section):
cok_amiga_sound_oracle.py's machine on this game's program. Champions' "SoundX" unit is hunk 50 here (its interrupt player
hunk 99, the same code), with 22 sound words of which 16-22 are songs.

Usage: python3 -P dkk_amiga_sound_oracle.py DISK_A GAME.HUNK OUT.json [--full]

GAME.HUNK is the unpacked program (dkk_amiga_unpack.py). Words as the program sends them: the title 16, its end 254 and
253, then effects 2-12 and songs 0x81-0x87 (word - 0x71). The program sets the clock's step when a song is loaded, not when
it starts, so after 253 every song runs at the last one's (the port plays its own; the test asks for the program's way).
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import cok_amiga_sound_oracle as o  # noqa: E402

o.INIT, o.OPEN, o.WORD, o.TICK = (50, 0x1D4), (50, 0x59A), (50, 0x18C2), (99, 0x16)
o.CHECKS = [(o.INIT, '2f0c287afff8'), (o.OPEN, '2f0c287afc32'), (o.WORD, '2f0c287ae90a'), (o.TICK, '48e700042a49')]
o.BLOCKPTR = (50, 0x92 - 0x8A)
o.DOSLIB, o.OPENFILE = 5, (6, 0x822)

EFFECTS = (2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12)
o.RUNS = [('title', {0: [16]}, None)]
o.RUNS += [(f'song{s}', {0: [254, 253, 0x80 + s]}, None) for s in range(1, 8)]
o.RUNS += [(f'coldSong{s}', {0: [0x80 + s]}, 2000) for s in range(1, 8)]
o.RUNS += [(f'word{w}', {0: [254, 253, w]}, 400) for w in EFFECTS]
o.RUNS += [(f'cold{w}', {0: [w]}, 400) for w in EFFECTS]
o.RUNS += [
    ('afterTitle', {0: [16], 40: [254, 253], 41: [10], 60: [7], 61: [9], 62: [10], 63: [11], 64: [12]}, 500),
    ('songOverSong', {0: [254, 253, 0x82], 90: [0x83], 91: [7], 200: [0x83], 330: [9, 0x87], 331: [255]}, 600),
    ('effectsOverSong', {0: [254, 253, 0x84], 20: [7], 21: [9], 22: [12], 60: [11], 61: [2], 62: [4]}, 800),
    ('steal', {0: [253, 7], 3: [4], 5: [5], 7: [12], 9: [11], 11: [2], 13: [10], 15: [6], 16: [8]}, 700),
    ('sameTick', {0: [253, 7, 7], 10: [7], 12: [7, 10], 13: [7], 40: [3, 7, 10, 12], 90: [2, 2], 91: [2]}, 500),
    ('offOn', {0: [253, 7], 20: [0], 30: [7, 0x81], 40: [1], 50: [7], 60: [255], 70: [7, 255], 80: [3, 255, 7],
               100: [252], 101: [7], 110: [252], 111: [10]}, 400),
]

if __name__ == '__main__':
    args = [a for a in sys.argv[1:] if a != '--full']
    if len(args) != 3:
        sys.exit(__doc__)
    o.PROGRAM = args[1]
    sys.argv = [sys.argv[0], args[0], args[2]] + (['--full'] if '--full' in sys.argv else [])
    o.main()
