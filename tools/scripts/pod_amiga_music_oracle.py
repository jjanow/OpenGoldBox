#!/usr/bin/env python3
"""PoD Amiga music fixtures from the program itself: runs Pools of Darkness Amiga v1.0's MX player (disk 1's
`Pools of Darkness`, hunk 0 +0x4B12A ... +0x4D2D6, docs/re/sound.md section 12) under unicorn, as SotSB's oracle does.

Usage: python3 -I pod_amiga_music_oracle.py PROGRAM pod.mx OUT.json [TICKS] [--full]
       python3 -I pod_amiga_music_oracle.py --coverage PROGRAM pod.mx [TICKS]

It is `sotsb_amiga_music_oracle.py` (the machine, the stubs, the record format, the block hashes) with PoD's
addresses: SotSB's player is PoD's with its code moved +0xF28 ... +0xF48 and its data +0x1406 (h0:4a202 -> h0:4b12a,
$6067C -> $61A82; the map was made by aligning the two disassemblies instruction by instruction, sound.md section 12).
The dispatcher h0:2fa6c (SotSB's h0:31bb0) runs init h0:4BB32, load h0:4CFD8, select h0:4C894, start h0:4C796, and
the vertical-blank tick h0:4C2EA.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sotsb_amiga_music_oracle as o  # noqa: E402

o.CHECKS = [
    (0x4BB32, '2f0e4ab9'),          # init: move.l a6,-(a7); tst.l ...
    (0x4CFD8, '206f0004202f0008'),  # load: movea.l 4(a7),a0; move.l 8(a7),d0
    (0x4C894, '202f0004b079'),      # select: move.l 4(a7),d0; cmp.w ...
    (0x4C796, '202f00043f02'),      # start: move.l 4(a7),d0; move.w d2,-(a7)
    (0x4C2EA, '48e73c32554f'),      # tick: movem.l d2-d5/a2-a3/a6,-(a7); subq.w #2,a7
]
o.H1 = 0x5D2E0
o.SYSBASE, o.DOSBASE, o.GFXBASE = 0x65274 - o.H1, 0x65262 - o.H1, 0x60BBA - o.H1
o.INIT, o.LOAD, o.SELECT, o.START, o.TICK = 0x4BB32, 0x4CFD8, 0x4C894, 0x4C796, 0x4C2EA
o.PLAYER = (0x4B12A, 0x4D2D6)
o.SLOTS, o.COUNT = 0x61B6A, 0x61ADC

if __name__ == '__main__':
    sys.exit(o.main(sys.argv))
