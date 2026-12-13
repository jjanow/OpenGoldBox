#!/usr/bin/env python3
"""Pools of Darkness v1.10: the 3D view's composer Draw3DView (tpov_012a:0737, GAME.OVR 0x3CDA8) and the area map
(tpov_012a:0000, 0x3C671) run by the program itself (por_emu.py, unicorn), for GoldBox.Core's PodView3dTests
(docs/re/pod-view3d.md section 3).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E pod_view3d_oracle.py GAMEDIR OUT.json

Each case: a map (random wall nibbles, the planes at the far pointer DS:A9EA), a wall buffer of 15 wall types x 156
bytes (random symbols, many 0; far pointer DS:A9E6), the party square and facing, the running script DS:C580 (0 and
80 read 0 off the map, others wrap) and the area-map flag DS:A9F2. Traps: the backdrop tpov_012a:019d and the screen
flush root:2d2d return at once; DS:C612 = 0 (no palette swap); every symbol put tpov_017e:0157(masked, kind, symbol,
row + 2, col + 2) (Ghidra's parameter order) is recorded. The maps and wall buffers are made-up bytes, so nothing from
the game is stored: the output is the program's answers.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

UNIT_012A, UNIT_017E = 0x3C671, 0x403D7
DRAW3D, AREAMAP, BACKDROP = UNIT_012A + 0x737, UNIT_012A + 0x000, UNIT_012A + 0x19D
PUT = UNIT_017E + 0x157
FLUSH = 0x2D2D  # root
CASES = 400
BUFFERS = 6


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def main(game, out):
    e = Emu(open(find(game, 'GAME.EXE'), 'rb').read(), open(find(game, 'GAME.OVR'), 'rb').read())
    if e.dseg != 0x9E7:
        raise SystemExit('not PoD v1.10 (data segment %#x)' % e.dseg)
    rng = random.Random(176)
    puts = []
    backdrops = []

    def put(em):
        # Ghidra lists the parameters last-pushed first: arg(0) is its param_1 (masked), arg(2) the kind, arg(4) the
        # symbol (a word), arg(6) row + 2, arg(8) column + 2. Byte parameters: only the low byte counts.
        puts.append([em.arg(0) & 0xFF, em.arg(2) & 0xFF, em.arg(4), em.arg(6) & 0xFF, em.arg(8) & 0xFF])
        em.pop_ret(10)

    def backdrop(em):
        backdrops.append(1)
        em.pop_ret(0)
    e.trap_ovr(PUT, put)
    e.trap_ovr(BACKDROP, backdrop)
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
        walls = e.alloc(4 * 780)
        e.wb(walls[0] * 16, buffers[b])
        e.set_dsptr(0xA9EA, geo)
        e.set_dsptr(0xA9E6, walls)
        e.set_dsb(0xC580, script)
        e.set_dsb(0xA9F2, areamap)
        e.set_dsb(0xC612, 0)
        puts.clear()
        backdrops.clear()
        # Ghidra's tpov_012a:0737(facing, y, x) lists the last-pushed parameter first: x, y, facing are pushed in that order.
        e.call(DRAW3D, [x, y, facing])
        cases.append(dict(planes=planes.hex(), buffer=b, x=x, y=y, facing=facing, script=script, areaMap=areamap,
                          backdrop=len(backdrops), puts=puts[:]))
    with open(out, 'w') as f:
        json.dump(dict(program='PoD v1.10 GAME.OVR', draw3d=DRAW3D, areaMap=AREAMAP,
                       buffers=[x.hex() for x in buffers], cases=cases), f)
    print(CASES, 'cases,', sum(len(c['puts']) for c in cases), 'symbols')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
