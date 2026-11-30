#!/usr/bin/env python3
"""The overland view draw GAME.OVR 0x2DE38 run by the program itself (unicorn: por_draw_emu.py), for GoldBox.Client's
OverlandDrawProgramTests (geo-format.md, 0x2DE38).

Usage: python3 -I por_overland_draw_oracle.py GAMEDIR OUT.json.gz        (needs unicorn 2.x)

Set-up as the game init (0x0EAA9 / 0x0EACB): SQRPACI blocks 1 and 2 read into the tile sheets DS:5E52 / 5E56 by START
0x4751 (colour 0, no mask). Each case fills the off-screen buffer with the background pattern, sets a VM memory zone
(DS:49D2) with random values in the six cells the special-location rules read (zone + 2 × (cell − $4900)), and calls
0x2DE38(left, top): 5 × 5 tiles of the overland table DS:3648 (stored tile − 1, or a special location's from DS:0C30),
each drawn by the tile draw 0x31B5D → START 0x4F14 (opaque) at buffer cell (3·dx, 3·dy). Out: the 120 x 120 view.

Nothing from the game is stored by this script; the fixture (private) holds pixels from the player's files.
"""
import gzip
import json
import random
import struct
import sys

from por_draw_oracle import Oracle, bg, hx

DRAW = 0x2DE38
VM = 0x49D2
CELLS = [0x4A8C, 0x4AD2, 0x4A7C, 0x4A9F, 0x4AA0, 0x4AB3]
SITES = 0x0C30
TRAPS = ['S:B1BF GetMem 0AF8:023F (arena)', 'S:B1D4 FreeMem 0AF8:0254 (no-op)', 'S:A32B Dos.Intr 0A32:000B (INT 10h logged)',
         'S:8736 DAX block read 0802:0716 (served from the game files)', 'S:8A94 key flush 0899:0104 (no-op)',
         'S:B238 MaxAvail 0AF8:02B8 (arena free bytes)']


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    o = Oracle(gamedir)
    e = o.e
    rng = random.Random(4064)
    sites = [struct.unpack_from('<3h', e.rb(e.ds(SITES + 6 * k), 6)) for k in range(1, 10)]
    cases = []
    for n in range(300):
        buf = o.fresh()
        for block, slot in ((1, 0x5E52), (2, 0x5E56)):
            name = e.alloc_big(16)
            e.wb(name, bytes([7]) + b'SQRPACI')
            e.call((0x464, 0x111), [name >> 4, 0, block, 0, 0, e.dseg, slot])
        zone = e.alloc_big(0x1000)
        e.set_dsptr(VM, (zone >> 4, 0))
        cells = {}
        for c in CELLS:
            v = rng.choice([0, 0, 1, 2, 3, 8, 9, 0xFD, 0xFE, 0xFF, 0x100, rng.randrange(0x10000)])
            cells[c] = v
            e.wb(zone + 2 * (c - 0x4900), struct.pack('<H', v))
        if n % 3 == 0 and sites:
            sx, sy, _ = rng.choice(sites)
            left = max(0, min(39, sx - rng.randrange(5)))
            top = max(0, min(27, sy - rng.randrange(5)))
        else:
            left, top = rng.randrange(40), rng.randrange(28)
        seed = rng.randrange(1000)
        back = bg(168, 168, seed)
        e.write_pixels(buf, 0, back)
        e.call(DRAW, [left, top])  # Pascal order (left, top)
        px = e.record(buf)['pics'][0]
        view = bytes(px[y * 168 + x] for y in range(120) for x in range(120))
        rest = any(px[y * 168 + x] != back[y * 168 + x]
                   for y in range(168) for x in range(168) if x >= 120 or y >= 120)
        cases.append(dict(left=left, top=top, cells={'%04X' % k: v for k, v in cells.items()}, seed=seed,
                          view=hx(view), outside_changed=rest))
    with gzip.open(out, 'wt') as f:
        json.dump(dict(traps=TRAPS, sites=sites, cases=cases), f, separators=(',', ':'))
    print('%d cases' % len(cases), sum(c['outside_changed'] for c in cases), 'changed outside the view')


if __name__ == '__main__':
    main()
