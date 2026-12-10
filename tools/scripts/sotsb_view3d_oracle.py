#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the 3D view's composer Draw3DView (GAME.OVR 0x3FF78 = tpov_017e:0815) and the
area map (0x3F763 = tpov_017e:0000) run by the program itself (por_emu.py, unicorn), for GoldBox.Core's
SotsbView3dTests (docs/re/sotsb-view3d.md).

Usage: python3 sotsb_view3d_oracle.py GAMEDIR OUT.json        (GAMEDIR: the SotSB v1.30 files; needs unicorn 2.x)

Each case: a map (random wall nibbles, the GEO planes DS:89CE far pointer), a wall buffer of 15 wall types x 156 bytes
(random symbols, many 0; DS:89CA far pointer), the party square and facing, the running script DS:A4C2 (0 and 80
read 0 off the map, others wrap) and the area-map flag DS:89D6. Traps: the backdrop tpov_017e:017b and the screen
flush root 3cc4 return at once; every symbol put tpov_020c:01c4(a, b, symbol, row + 2, col + 2) (Ghidra's parameter order) is recorded. The
maps and wall buffers are made-up bytes, so nothing from the game is stored: the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

DRAW3D, AREAMAP, BACKDROP, PUT = 0x3FF78, 0x3F763, 0x3F8DE, 0x43E6F
FLUSH = 0x3CC4  # root (START segment 0)
CASES = 400
BUFFERS = 6


def main(game, out):
    e = Emu(open(os.path.join(game, 'START.EXE'), 'rb').read(), open(os.path.join(game, 'GAME.OVR'), 'rb').read())
    rng = random.Random(155)
    puts = []

    def put(em):
        # Ghidra lists the parameters last-pushed first: arg(0) is its param_1.
        # Byte parameters are pushed as words with whatever AH held: only the low byte counts (the symbol is a word).
        puts.append([em.arg(0) & 0xFF, em.arg(2) & 0xFF, em.arg(4), em.arg(6) & 0xFF, em.arg(8) & 0xFF])
        em.pop_ret(10)
    e.trap_ovr(PUT, put)
    e.trap_ovr(BACKDROP, Emu.ret(0))
    e.trap_start(0, FLUSH, Emu.ret(0))

    buffers = []
    for _ in range(BUFFERS):
        buffers.append(bytes(0 if rng.random() < 0.4 else rng.randrange(1, 256) for _ in range(15 * 156)))
    cases = []
    for i in range(CASES):
        density = rng.choice([0.15, 0.35, 0.6, 0.9])
        planes = bytes((rng.randrange(1, 16) if rng.random() < density else 0) << 4
                       | (rng.randrange(1, 16) if rng.random() < density else 0) for _ in range(512))
        b = rng.randrange(BUFFERS)
        x, y = rng.randrange(16), rng.randrange(16)
        if i % 5 == 0:  # near the edges, where the far row reads off the map
            x, y = rng.choice([0, 1, 14, 15]), rng.choice([0, 1, 14, 15])
        facing = rng.choice([0, 2, 4, 6])
        script = rng.choice([0, 80, 1, 17, 48])
        areamap = 1 if i % 8 == 7 else 0
        e.reset_heap()
        geo = e.alloc(512)
        e.wb(geo[0] * 16, planes)
        walls = e.alloc(15 * 156)
        e.wb(walls[0] * 16, buffers[b])
        e.set_dsptr(0x89CE, geo)
        e.set_dsptr(0x89CA, walls)
        e.set_dsb(0xA4C2, script)
        e.set_dsb(0x89D6, areamap)
        puts.clear()
        # Ghidra's tpov_017e:0815(facing, y, x) lists the last-pushed parameter first: x, y, facing are pushed in that order.
        e.call(DRAW3D, [x, y, facing])
        cases.append(dict(planes=planes.hex(), buffer=b, x=x, y=y, facing=facing, script=script, areaMap=areamap,
                          puts=puts[:]))
    with open(out, 'w') as f:
        json.dump(dict(program='SotSB v1.30 GAME.OVR', draw3d=DRAW3D, areaMap=AREAMAP,
                       buffers=[x.hex() for x in buffers], cases=cases), f)
    print(CASES, 'cases,', sum(len(c['puts']) for c in cases), 'symbols')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
