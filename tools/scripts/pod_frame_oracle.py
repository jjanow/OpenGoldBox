#!/usr/bin/env python3
"""Pools of Darkness v1.10: the window frames run by the program itself (por_emu.py, unicorn), for GoldBox.Core's
PodFrameTests (docs/re/pod-view3d.md section 5).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E pod_frame_oracle.py GAMEDIR OUT.json

Runs the frame layouts root:14e6 (the outer frame, list DS:0DAA), root:1557 (the 3D screen), root:153b, root:159b and
root:14f4, and the run drawer tpov_017e:02e6 directly on random runs. Traps: every symbol put tpov_017e:0157(masked,
kind, symbol, row, col) (Ghidra's order) is recorded; CLEARBOX root:1637 (recorded: x1, y1, x2, y2 cells); the
mouse hide / show root:6e21 / root:6e00 return at once. Also stores the frame lists' bytes (the program's data, as
the importer would read them) and the text-window cells DS:9D97-9D9A after each layout.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

UNIT_017E = 0x403D7
PUT, RUN = UNIT_017E + 0x157, UNIT_017E + 0x2E6
CLEARBOX, HIDE, SHOW = 0x1637, 0x6E21, 0x6E00  # root
LAYOUTS = [0x14E6, 0x1557, 0x153B, 0x159B, 0x14F4]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def main(game, out):
    e = Emu(open(find(game, 'GAME.EXE'), 'rb').read(), open(find(game, 'GAME.OVR'), 'rb').read())
    if e.dseg != 0x9E7:
        raise SystemExit('not PoD v1.10 (data segment %#x)' % e.dseg)
    log = []

    def put(em):
        log.append(['put', em.arg(0) & 0xFF, em.arg(2) & 0xFF, em.arg(4), em.arg(6) & 0xFF, em.arg(8) & 0xFF])
        em.pop_ret(10)

    def clear(em):
        # pushed: x1, y1, x2, y2 (bp+0C, 0A, 08, 06)
        log.append(['clear', em.arg(6) & 0xFF, em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0) & 0xFF])
        em.pop_ret(8)
    e.trap_ovr(PUT, put)
    e.trap_start(0, CLEARBOX, clear)
    e.trap_start(0, HIDE, Emu.ret(0))
    e.trap_start(0, SHOW, Emu.ret(0))

    layouts = []
    for at in LAYOUTS:
        log.clear()
        e.wb(e.ds(0x9D97), bytes(4))
        e.call((0, at), [])
        layouts.append(dict(at=at, log=log[:], window=list(e.rb(e.ds(0x9D97), 4))))
    lists = {}
    for off in (0x0DAA, 0x0DC4, 0x0DE4):
        b = e.rb(e.ds(off), 64)
        lists['%04X' % off] = b[:b.index(0xFE) + 1].hex()
    rng = random.Random(1764)
    runs = []
    for _ in range(200):
        a = [rng.randrange(0, 40), rng.randrange(0, 25), rng.randrange(0, 40), rng.randrange(0, 25),
             rng.randrange(0, 12), rng.randrange(0, 12)]
        if rng.random() < 0.5:
            a[2] = a[0]  # a vertical run
        else:
            a[3] = a[1]  # a horizontal run
        log.clear()
        e.call(RUN, a)
        runs.append(dict(args=a, log=log[:]))
    with open(out, 'w') as f:
        json.dump(dict(program='PoD v1.10 GAME.EXE / GAME.OVR', layouts=layouts, lists=lists, runs=runs), f)
    print(len(layouts), 'layouts,', len(runs), 'runs')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
