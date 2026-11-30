#!/usr/bin/env python3
"""The party icon build and the icon editor's preview run by the program itself (unicorn, EGA model: por_draw_emu.py),
for GoldBox.Client's IconBuildProgramTests (start-menu.md "Icon editor").

Usage: python3 -I por_iconbuild_oracle.py GAMEDIR OUT.json.gz        (needs unicorn 2.x)

Set-up as the start-up: the off-screen buffer and scratch record (START 0x6ACE), COMSPR blocks 25 / 153 into icon
slot 25 through the icon loader 0x31C34 (as 0x0EB1D). Each case puts a record at DS:5D92 with random icon bytes (head
0xBD 0..13, body 0xBE 0..31, size 0xC0 1 / 2, colours 0xC1..0xC6, slot 0xBF 0..9) and runs, untrapped:

1. GAME.OVR 0x1E468(flag) (flag 0 as the editor, 1 as Load / Add): 0x31C34 loads CHEAD into slot 11 and CBODY into
   the record's slot (START 0x4751 → 0x6ACE, 0x48E5, 0x4640), 0x1E315 merges each head pose into the body pose, with
   the flag START 0x649C recolours both, 0x31BBA frees slot 11. Out: the slot's two pictures (pixels, masks).
2. As the editor (0x1D20B–0x1D264): 0x1E468(0) into slot 12, then 0x1CF3D(slot, 12, 1), the copy of the record's
   slot into slot 12, recoloured from the record: slot 12's two pictures.
3. 0x1CE5E(column 1, row 2 or 4) (the editor's preview, 0x1D26F / 0x1D2EE): START 0x6C72 blanks the band, 0x31F68
   draws slot 25's and slot 12's poses at icon cells (1, row) and (4, row) (START 0x6ACE, 0x5C07, 0x53B1), then START
   0x6192 shows the buffer. Out: EGA page 0, the 96 x 24 band.

Trapped (besides por_draw_emu's run-time traps): the disk number set / restore START 0x896A / 0x897D (N). Nothing
from the game is stored: the output holds only generated inputs and pixels the routines computed (from the player's
CHEAD / CBODY / COMSPR, kept in the private fixture).
"""
import gzip
import json
import random
import sys

from por_draw_oracle import Oracle, bg, hx

LOADER = 0x31C34
BUILD = 0x1E468
COPY = 0x1CF3D
PREVIEW = 0x1CE5E
SLOTS = 0x5E5A
CUR = 0x5D92
TRAPS = ['S:B1BF GetMem 0AF8:023F (arena)', 'S:B1D4 FreeMem 0AF8:0254 (no-op)', 'S:A32B Dos.Intr 0A32:000B (INT 10h logged)',
         'S:8736 DAX block read 0802:0716 (served from the game files)', 'S:8A94 key flush 0899:0104 (no-op)', 'S:B238 MaxAvail 0AF8:02B8 (arena free bytes)',
         'S:896A disk number set 0802:094A (no-op)', 'S:897D disk number restore 0802:095D (no-op)']


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    o = Oracle(gamedir)
    e = o.e
    e.trap_start(0x802, 0x94A, e.ret(2))
    e.trap_start(0x802, 0x95D, e.ret(0))
    rng = random.Random(1964)
    cases = []
    for n in range(240):
        o.fresh()
        e.wb(e.ds(SLOTS), bytes(8 * 32))
        name = e.alloc_big(16)
        e.wb(name, bytes([6]) + b'COMSPR')
        e.call(LOADER, [name >> 4, 0, 0x19, 0x19])
        rec = e.alloc_big(0x11D)
        slot = rng.randrange(10)
        icon = [rng.randrange(14), rng.randrange(32), slot, rng.choice((1, 2))] + [rng.randrange(256) for _ in range(6)]
        if n % 9 == 0:
            icon[4:] = [0] * 6
        e.wb(rec + 0xBD, bytes(icon))
        e.set_dsptr(CUR, (rec >> 4, 0))
        flag = 1 if n % 2 else 0
        e.call(BUILD, [flag])

        def pics(s):
            res = []
            for pose in range(2):
                r = e.record(e.ptr_at(e.ds(SLOTS + 8 * s + 4 * pose)))
                res.append(dict(w=r['w'] * 8, h=r['h'], px=hx(r['pics'][0]),
                                mask=''.join(str(b) for b in r['masks'][0]) if r['masks'] else ''))
            return res
        built = pics(slot)
        slot11 = e.ptr_at(e.ds(SLOTS + 8 * 11))
        # the editor's set-up (0x1D20B–0x1D264): slot 12 built from the record (0x1E468(0) with +0xBF = 12), the
        # record's slot byte put back, then slot -> 12 copied and recoloured
        e.wb(rec + 0xBF, b'\x0c')
        e.call(BUILD, [0])
        e.wb(rec + 0xBF, bytes([slot]))
        e.call(COPY, [slot, 12, 1, 0])
        copied = pics(12)
        row = 2 if n % 3 else 4
        # the screen and the buffer's window hold the background pattern (as after a flush), so the band's blank shows
        seed = rng.randrange(1000)
        screen = bg(320, 200, seed)
        e.ega.set_screen(screen, 0)
        e.ega.set_screen(screen, 0x2000)
        buf = e.ptr_at(e.ds(0x4A20))
        e.write_pixels(buf, 0, bytes(screen[(y + 8) * 320 + 8 + x] for y in range(168) for x in range(168)))
        e.call(PREVIEW, [1, row, 0])
        scr = e.ega.screen(0)
        y0 = 8 + row * 24
        band = bytes(scr[(y0 + r) * 320 + 32 + c] for r in range(24) for c in range(96))
        cases.append(dict(icon=bytes(icon).hex(), flag=flag, built=built, slot11_after=slot11, copied=copied, row=row,
                          seed=seed, y=y0, band=hx(band)))
    with gzip.open(out, 'wt') as f:
        json.dump(dict(traps=TRAPS, cases=cases), f, separators=(',', ':'))
    print('%d cases, reads %d' % (len(cases), len(e.dax_reads)), sorted(set(r[0] for r in e.dax_reads)))


if __name__ == '__main__':
    main()
