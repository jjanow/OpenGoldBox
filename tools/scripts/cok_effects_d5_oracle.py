#!/usr/bin/env python3
"""CoK v1.2 effect handlers 70 (tpov_0065:2037, the pool a dying creature leaves) and 80 (tpov_0065:2cad, the pool
going, effect 0x50's removal) run under emulation (cok_oracle.py) on random states, for CokEffectsD5Tests
(s221 lane D5; docs/re/cok-effects.md section 2):

    python3 -P -E cok_effects_d5_oracle.py [GAMEDIR] OUT.json

Each trial places three zeroed 0x199-byte records [c, current, other] (c's HP +0x197 and in-play byte +0x189
random), a private arena (7 + 50 x 25 random terrain bytes, far pointer DS:6A2E), a random cloud list DS:7111
(0x1E-byte nodes: caster +0, next +4, kept terrain +7 + i, cell used +0x10 + i, x +0x1A, y +0x1B, number +0x1C;
cells i = 1..4 by DS:2091 + i), a random pool list DS:7119 (the same node layout, one cell) and random bodies
(DS:6A2D entries of 7 bytes at DS:69EE + 7k: creature pointer, x, y, kept terrain). Trapped: System GetMem / FreeMem
(START 0:A69F / 0:A6B4, a private heap; FreeMem logged), tpov_0116:0bcb / 0bf3 (c's x, y), tpov_0116:0493 (the cell
probe: the arena byte and, as its second answer, 8; the trap also writes 8 to the handler's local BP-0xE, two bytes
past the second answer, which the routine never writes; DS:710F / 7110 are set to the cell, so the program's 0x1F
body test, which adds direction [BP-0xE] (DS:1ED6 / 1EDF, 8 = no step) to DS:710F / 7110, compares the bodies with
the pool's own cell),
tpov_0116:096b (redraw, logged), tpov_00db:1216 (dice, random), :1285 (effect add, logged), tpov_00e6:1883 (line,
logged with its text), :1827 (message, logged with its text). Nothing from the game is stored but the two texts
the handlers print.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu  # noqa: E402

U65 = 0x10BE8   # GAME.OVR file offset of unit tpov_0065
UDB = 0x33FAB   # tpov_00db
UE6 = 0x365A6   # tpov_00e6
U116 = 0x3F310  # tpov_0116

HANDLERS = {70: U65 + 0x2037, 80: U65 + 0x2CAD}
N = 3
ARENA = 7 + 50 * 25
TERRAINS = [0x17, 0x17, 0x1E, 0x1F, 0x1D, 0x01, 0x05]


def pstr(e, seg, off):
    lin = seg * 16 + off
    n = e.rb(lin)[0]
    return e.rb(lin + 1, n).decode('latin-1')


def trial(e, rng, rid):
    b = lambda: rng.randrange(256)  # noqa: E731
    recs = [bytearray(0x199) for _ in range(N)]
    for r in recs:
        r[0x197] = rng.choice([0, 0, 3])
        r[0x189] = rng.choice([0, 1, 1])
    ptrs = e.place([bytes(r) for r in recs], current=1)

    def who(seg, off):
        return ptrs.index((seg, off)) if (seg, off) in ptrs else -1

    px, py = rng.randrange(9, 13), rng.randrange(5, 9)
    arena = bytearray(rng.choice(TERRAINS) for _ in range(ARENA))
    arena[:7] = bytes(7)
    aseg, _ = e.alloc(ARENA)
    e.wb(aseg * 16, bytes(arena))
    e.set_dsptr(0x6A2E, (aseg, 0))
    e.set_dsb(0x710F, px)
    e.set_dsb(0x7110, py)

    def chain(head, nodes):
        """Allocate the nodes (dicts), link them, set the list head; returns their segments."""
        segs = [e.alloc(0x1E)[0] for _ in nodes]
        for k, (seg, nd) in enumerate(zip(segs, nodes)):
            raw = bytearray(0x1E)
            raw[0:4] = struct.pack('<HH', ptrs[nd['owner']][1], ptrs[nd['owner']][0])
            if k + 1 < len(segs):
                raw[4:8] = struct.pack('<HH', 0, segs[k + 1])
            for i in range(1, 5):
                raw[7 + i] = nd['under'][i - 1]
                raw[0x10 + i] = nd['used'][i - 1]
            raw[0x1A], raw[0x1B], raw[0x1C] = nd['x'] & 0xFF, nd['y'] & 0xFF, nd['index']
            e.wb(seg * 16, bytes(raw))
        e.set_dsptr(head, (segs[0], 0) if segs else (0, 0))

    def near(c):
        return c + rng.choice([-1, 0, 0, 1])

    clouds = [dict(owner=rng.randrange(N), x=near(px), y=near(py), index=rng.randrange(3),
                   under=[rng.choice([0x1E, 0x17, 0x1F, b()]) for _ in range(4)],
                   used=[rng.choice([0, 1, 1]) for _ in range(4)]) for _ in range(rng.randrange(4))]
    pools = [dict(owner=rng.choice([0, 0, 1, 2]), x=rng.choice([px, near(px), 20]), y=rng.choice([py, near(py)]),
                  index=rng.randrange(3), under=[rng.choice([0x17, 0x1F, 0x1E, b()]), 0, 0, 0], used=[0, 0, 0, 0])
             for _ in range(rng.randrange(5))]
    chain(0x7111, clouds)
    chain(0x7119, pools)
    bodies = [dict(x=rng.choice([px, near(px)]), y=rng.choice([py, near(py)]), under=rng.choice([0x17, 0x05, b()]),
                   who=rng.choice([0, 1, 2, None])) for _ in range(rng.randrange(5))]
    e.set_dsb(0x6A2D, len(bodies))
    for k, bd in enumerate(bodies, 1):
        p = (0, 0) if bd['who'] is None else (ptrs[bd['who']][1], ptrs[bd['who']][0])
        x, y = (0x7F, 0x7F) if bd['who'] is None else (bd['x'], bd['y'])
        e.wb(e.ds(0x69EE + 7 * k), struct.pack('<HHBBB', p[0], p[1], x & 0xFF, y & 0xFF, bd['under']))

    calls, dice = [], []

    def make(name, nbytes, fn=None):
        def trap(em):
            a = [em.arg(k) for k in range(0, nbytes, 2)]
            ret = 0
            if name == 'dice':
                ret = rng.randrange(1, 7)
                dice.append([a[1] & 0xFF, a[0] & 0xFF, ret])
            elif name == 'add1285':
                calls.append([name, who(a[5], a[4]), a[3] & 0xFF, a[2], a[1] & 0xFF, a[0] & 0xFF])
            elif name == 'line':
                calls.append([name, who(a[5], a[4]), pstr(em, a[3], a[2]), a[1] & 0xFF, a[0] & 0xFF])
            elif name == 'message':
                calls.append([name, pstr(em, a[1], a[0])])
            elif name == 'redraw':
                calls.append([name, a[3] & 0xFF, a[2] & 0xFF, a[1] & 0xFF, a[0] & 0xFF])
            elif name == 'x':
                ret = px
            elif name == 'y':
                ret = py
            elif name == 'probe':
                y, x = a[4] & 0xFF, a[5] & 0xFF
                em.wb(a[1] * 16 + a[0], bytes([em.rb(aseg * 16 + 7 + y * 50 + x)[0]]))
                em.wb(a[3] * 16 + a[2], bytes([8]))
                # BP-0xE, two bytes on: the never-written local the 0x1F test indexes the directions with
                em.wb(a[3] * 16 + a[2] + 2, bytes([8]))
            em.pop_ret(nbytes, ret)
        return trap

    for name, off, nb in [('dice', UDB + 0x1216, 4), ('add1285', UDB + 0x1285, 12), ('line', UE6 + 0x1883, 12),
                          ('message', UE6 + 0x1827, 4), ('x', U116 + 0x0BCB, 4), ('y', U116 + 0x0BF3, 4),
                          ('probe', U116 + 0x0493, 12), ('redraw', U116 + 0x096B, 8)]:
        e.trap_ovr(off, make(name, nb))

    def getmem(em):
        seg, off = em.alloc(em.arg(0))
        em.wb(seg * 16, bytes(rng.randrange(256) for _ in range(em.arg(0))))  # GetMem's block is not cleared
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(2, off)

    def freemem(em):
        calls.append(['free', em.arg(0)])
        em.pop_ret(6)
    e.trap_start(0, 0xA69F, getmem)
    e.trap_start(0, 0xA6B4, freemem)

    cell, _ = e.alloc(4)
    e.wb(cell * 16, struct.pack('<HH', ptrs[0][1], ptrs[0][0]))
    node = bytearray(b() for _ in range(0x10))
    node[3] = rng.choice([0, 1, 2, b()])
    nseg, _ = e.alloc(0x10)
    e.wb(nseg * 16, bytes(node))
    removed = rng.randrange(2)
    e.run(HANDLERS[rid], args=[cell, 0, nseg, 0, removed])

    after = e.rb(aseg * 16, ARENA)
    cells = [[(k - 7) % 50, (k - 7) // 50, after[k]] for k in range(7, ARENA) if after[k] != arena[k]]
    left = []
    seg, off = struct.unpack('<HH', e.rb(e.ds(0x7119), 4))[::-1]
    while (seg or off) and len(left) < 20:
        raw = e.rb(seg * 16 + off, 0x1E)
        o_off, o_seg = struct.unpack('<HH', raw[0:4])
        left.append([who(o_seg, o_off), raw[0x1C], raw[0x1A], raw[0x1B], raw[8]])
        off, seg = struct.unpack('<HH', raw[4:8])
    return dict(id=rid, removed=removed, recs=[bytes(x).hex() for x in recs], arena=bytes(arena).hex(),
                pos=[px, py], clouds=clouds, pools=pools, bodies=bodies, node=bytes(node).hex(), dice=dice,
                out=dict(cells=cells, pools=left, calls=calls))


def main():
    args = sys.argv[1:]
    out = args.pop()
    game = args[0] if args else None
    e = CokEmu(game)
    assert e.rb(e.ds(0x1ED6 + 8))[0] == 0 and e.rb(e.ds(0x1EDF + 8))[0] == 0, 'direction 8 is not (0, 0)'
    rng = random.Random(2215)
    trials = [trial(e, rng, rid) for rid in HANDLERS for _ in range(150)]
    with open(out, 'w') as f:
        json.dump(dict(source='cok_effects_d5_oracle.py', trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials')


if __name__ == '__main__':
    from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402
    main()
