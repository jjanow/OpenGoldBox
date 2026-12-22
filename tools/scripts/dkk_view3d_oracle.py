#!/usr/bin/env python3
"""Death Knights of Krynn v1.10: the 3D view tpov_00f7:0691 with its backdrop :0177 and the area map :0000, run by the
program itself (por_emu.py, unicorn), for GoldBox.Core's DkkArtTests (docs/re/dkk-view3d.md sections 3 and 4).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E dkk_view3d_oracle.py GAMEDIR OUT.json

Each case: a map (random wall nibbles; far pointer DS:C06A), a wall buffer of 15 wall types x 156 bytes (random symbols, many
0; far pointer DS:C066), the square and facing, the running script DS:DB6C (0 and 80 read 0 off the map, others wrap), the
area-map flag DS:C072, the event byte DS:C077, the hour (global byte 0xC9), whether the BACK picture is loaded (the start-up loads both SKYGRND pictures) and the
three fill colours DS:C06E / C070 / C071. Traps, all recorded: the symbol put tpov_0184:01f5, the rectangle fill
root:4197 and the picture draw root:2d8e; the flush root:36c3 returns at once. Maps and buffers are made-up bytes, so nothing
from the game is stored: the output is the program's answers.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

DRAW3D, PUT = 0x691, 0x1F5  # in the units tpov_00f7 and tpov_0184
FILL, DRAW, FLUSH = 0x4197, 0x2D8E, 0x36C3  # root
PICTURES = {'back': 0xC088, 'sky': 0xC08C, 'night': 0xC090}
CASES = 400
BUFFERS = 6


def main(game, out):
    e = Emu(open(os.path.join(game, 'START.EXE'), 'rb').read(), open(os.path.join(game, 'GAME.OVR'), 'rb').read())
    if e.dseg != 0xBCE:
        raise SystemExit('not Death Knights v1.10 (data segment %#x)' % e.dseg)

    def unit(p):
        return next(fo for fo, _, q in e.units if q == p)
    view, tiles = unit(0xF7), unit(0x184)
    rng = random.Random(231)
    puts, log = [], []

    def put(em):
        # arg(0) the last pushed: masked, 1 (straight to the screen page), symbol (a word), row + 2, column + 2
        puts.append([em.arg(0) & 0xFF, em.arg(4), em.arg(6) & 0xFF, em.arg(8) & 0xFF])
        em.pop_ret(10)

    def fill(em):
        log.append(['fill', em.arg(8) & 0xFF, em.arg(10), em.arg(12), em.arg(14), em.arg(16)])  # colour, rows, cells, y, x cell
        em.pop_ret(0x12)

    def draw(em):
        log.append(['draw', {i + 1: k for i, k in enumerate(PICTURES)}[em.arg(4)], em.arg(10), em.arg(12), em.arg(14)])
        em.pop_ret(0x10)
    e.trap_ovr(tiles + PUT, put)
    e.trap_start(0, FILL, fill)
    e.trap_start(0, DRAW, draw)
    e.trap_start(0, FLUSH, Emu.ret(0))

    buffers = [bytes(0 if rng.random() < 0.4 else rng.randrange(1, 256) for _ in range(15 * 156)) for _ in range(BUFFERS)]
    cases = []
    for i in range(CASES):
        density = rng.choice([0.15, 0.35, 0.6, 0.9])
        planes = bytes((rng.randrange(1, 16) if rng.random() < density else 0) << 4
                       | (rng.randrange(1, 16) if rng.random() < density else 0) for _ in range(512))
        b = rng.randrange(BUFFERS)
        x, y = rng.randrange(16), rng.randrange(16)
        if i % 5 == 0:  # near the edges, where the far row reads off the map
            x, y = rng.choice([0, 1, 14, 15]), rng.choice([0, 1, 14, 15])
        c = dict(planes=planes.hex(), buffer=b, x=x, y=y, facing=rng.choice([0, 2, 4, 6]),
                 script=rng.choice([0, 80, 1, 17, 48]), areaMap=1 if i % 8 == 7 else 0,
                 event=rng.choice([0, 0x80, rng.randrange(256)]), hour=rng.randrange(24),
                 loaded=[k for k in PICTURES if k != 'back' or rng.random() < 0.8], fills=[rng.randrange(16) for _ in range(3)])
        e.reset_heap()
        geo = e.alloc(1024)
        e.wb(geo[0] * 16, planes + bytes(512))
        walls = e.alloc(4 * 780)
        e.wb(walls[0] * 16, buffers[b] + bytes(780))
        glob = e.alloc(1024)
        e.wb(glob[0] * 16 + 0xC9, bytes([c['hour']]))
        e.set_dsptr(0xC06A, geo)
        e.set_dsptr(0xC066, walls)
        e.set_dsptr(0x8C2D, glob)
        e.set_dsb(0xDB6C, c['script'])
        e.set_dsb(0xC072, c['areaMap'])
        e.set_dsb(0xC077, c['event'])
        for k, (name, at) in enumerate(PICTURES.items()):
            e.set_dsw(at, k + 1 if name in c['loaded'] else 0)
            e.set_dsw(at + 2, 0)
        for k, at in enumerate((0xC06E, 0xC070, 0xC071)):
            e.set_dsb(at, c['fills'][k])
        puts.clear()
        log.clear()
        e.call(view + DRAW3D, [x, y, c['facing']])
        c.update(puts=puts[:], log=log[:])
        cases.append(c)
    with open(out, 'w') as f:
        json.dump(dict(program='Death Knights v1.10 GAME.OVR', draw3d=view + DRAW3D,
                       buffers=[b.hex() for b in buffers], cases=cases), f)
    print(CASES, 'cases,', sum(len(c['puts']) for c in cases), 'symbols,', sum(len(c['log']) for c in cases), 'backdrop calls')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
