#!/usr/bin/env python3
"""The encounter picture window run by the program itself (unicorn, EGA model: por_draw_emu.py), for GoldBox.Client's
ViewPictureProgramTests (por-art-formats.md §3).

Usage: python3 -I por_viewpic_oracle.py GAMEDIR OUT.json.gz        (needs unicorn 2.x)

Each case loads a real PIC<disk> (kind 0) or SPRIT<disk> (kind 1) block with the picture loader GAME.OVR 0x2E170 into
the frame table DS:6ABE, as the encounter draw does (0x7B36 / 0x7A87; START 0x4751 → 0x6ACE, 0x48E5, the frames XORed
in, the mask, colour 13 blackened for sprites, 0x2E55D freeing the old table), then draws:

- a PIC frame k with the frame draw 0x2E0CE(3, 3, flag, entry k) (flag 1: START 0x53B1 into the buffer at cell 2, 2
  masked, then START 0x6192; flag 0: START 0x5F91 straight to the screen);
- a sprite with the renderer 0x2E7D6(index, table) for index 1..3 (the encounter passes distance + 1; a nil entry
  draws nothing).

The buffer holds the window's screen pixels first (as after a flush), both from the oracle's background pattern
(por_draw_oracle.bg). Out: EGA page 0's 88 x 88 window at (24, 24) and whether any pixel outside it changed.

Nothing from the game is stored by this script; the fixture (private) holds pixels from the player's files.
"""
import gzip
import json
import random
import sys

import dax
from por_draw_emu import find
from por_draw_oracle import Oracle, bg, hx

LOAD = 0x2E170
FRAME = 0x2E0CE
SPRITE = 0x2E7D6
TABLE = 0x6ABE
TRAPS = ['S:B1BF GetMem 0AF8:023F (arena)', 'S:B1D4 FreeMem 0AF8:0254 (no-op)', 'S:A32B Dos.Intr 0A32:000B (INT 10h logged)',
         'S:8736 DAX block read 0802:0716 (served from the game files)', 'S:8A94 key flush 0899:0104 (no-op)', 'S:B238 MaxAvail 0AF8:02B8 (arena free bytes)']


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    o = Oracle(gamedir)
    e = o.e
    rng = random.Random(6464)
    files = {}
    for kind, stem in ((0, 'PIC'), (1, 'SPRIT')):
        for disk in range(1, 9):
            try:
                d = dax.DaxFile(find(gamedir, '%s%d.DAX' % (stem, disk)))
            except FileNotFoundError:
                continue
            files[(kind, disk)] = sorted(ent.id for ent in d.entries)
    keys = sorted(files)
    cases = []
    for n in range(320):
        kind, disk = rng.choice(keys)
        block = rng.choice(files[(kind, disk)])
        buf = o.fresh()
        e.wb(e.ds(TABLE), bytes(0x42))
        e.set_dsb(0x6B0A, 0)      # the table's count and last block, as after 0x2E55D
        e.set_dsb(0x6B1C, 0xFF)
        seed = rng.randrange(1000)
        screen = bg(320, 200, seed)
        e.ega.set_screen(screen, 0)
        e.ega.set_screen(screen, 0x2000)
        e.write_pixels(buf, 0, bytes(screen[(y + 8) * 320 + 8 + x] for y in range(168) for x in range(168)))
        name = e.alloc_big(16)
        stem = 'PIC' if kind == 0 else 'SPRIT'   # the loader adds the disk number DS:5376
        e.wb(name, bytes([len(stem)]) + stem.encode())
        e.set_dsb(0x5376, disk)
        e.call(LOAD, [name >> 4, 0, block, kind, e.dseg, TABLE])
        entries = [e.ptr_at(e.ds(TABLE + 8 * k - 2)) for k in range(1, 9)]
        frames = sum(1 for p in entries if p)
        case = dict(kind=kind, disk=disk, block=block, seed=seed, frames=frames)
        if kind == 0:
            k = rng.randrange(1, max(frames, 1) + 1)
            flag = 0 if rng.random() < 0.25 else 1
            ptr = entries[k - 1]
            e.call(FRAME, [3, 3, flag, ptr >> 4, ptr & 15])
            case.update(entry=k, flag=flag)
        else:
            k = rng.randrange(1, 4)
            e.call(SPRITE, [k, e.dseg, TABLE])
            case.update(entry=k)
        scr = e.ega.screen(0)
        case['window'] = hx(bytes(scr[(24 + y) * 320 + 24 + x] for y in range(88) for x in range(88)))
        case['outside_changed'] = [i for i in range(320 * 200) if scr[i] != screen[i]
                                   and not (24 <= i // 320 < 112 and 24 <= i % 320 < 112)][:5]
        cases.append(case)
    with gzip.open(out, 'wt') as f:
        json.dump(dict(traps=TRAPS, cases=cases), f, separators=(',', ':'))
    print('%d cases' % len(cases), sum(1 for c in cases if c['outside_changed']), 'drew outside the window')


if __name__ == '__main__':
    main()
