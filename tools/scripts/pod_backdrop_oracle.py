#!/usr/bin/env python3
"""Pools of Darkness v1.10: the 3D view's VGA backdrop tpov_012a:019d (GAME.OVR 0x3C80E) run by the program itself
(por_emu.py, unicorn), for GoldBox.Core's PodView3dTests (docs/re/pod-view3d.md section 4).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E pod_backdrop_oracle.py GAMEDIR OUT.json

Each case sets the square's event byte DS:A9F7, global bytes 7, 0x39 and 0x3A (the 1,024-byte global area at the far
pointer DS:87F8), the sky picture kind loaded DS:C615, the flags DS:C612 / DS:C613, whether the back picture
DS:C616 is loaded, the wall set DS:A9F8 and the three fill colours DS:A9EE / A9F0 / A9F1. Traps (all return at once):
the rectangle fill root:3727 (recorded: colour, x cell, y, cells, rows), the still loader root:1f82 (recorded: the
file name, block, flags, see-through colour; it stores a made-up far pointer naming the block), the picture free
root:36b3, the palette copy root:3acd (recorded: destination, first colour, count) and the picture draw root:24f0
(recorded: the picture, flags, column, row). The states are random, so nothing from the game is stored.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

UNIT_012A = 0x3C671
BACKDROP = UNIT_012A + 0x19D
FILL, LOAD, FREE, PALSAVE, DRAW = 0x3727, 0x1F82, 0x36B3, 0x3ACD, 0x24F0  # root
CASES = 300


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def main(game, out):
    e = Emu(open(find(game, 'GAME.EXE'), 'rb').read(), open(find(game, 'GAME.OVR'), 'rb').read())
    if e.dseg != 0x9E7:
        raise SystemExit('not PoD v1.10 (data segment %#x)' % e.dseg)
    rng = random.Random(1762)
    log = []

    def fill(em):
        # pushed: rows, y, cells, x cell, colour, buffer (far), screen (far)
        log.append(['fill', em.arg(8) & 0xFF, em.arg(10), em.arg(12), em.arg(14), em.arg(16)])
        em.pop_ret(0x12)

    def load(em):
        # pushed: name (far), block, flags, see-through colour, destination (far)
        dst = em.arg(2) * 16 + em.arg(0)
        name_lin = em.arg(12) * 16 + em.arg(10)
        n = em.rb(name_lin)[0]
        name = em.rb(name_lin + 1, n).decode('latin-1')
        block = em.arg(8) & 0xFF
        log.append(['load', name.lower(), block, em.arg(6) & 0xFF, em.arg(4) & 0xFF])
        em.wb(dst, bytes([block, 0, 0x34, 0x12]))  # a made-up picture pointer 1234:00bb
        em.pop_ret(0x0E)

    def free(em):
        dst = em.arg(2) * 16 + em.arg(0)
        em.wb(dst, bytes(4))
        log.append(['free'])
        em.pop_ret(4)

    def palsave(em):
        log.append(['palette', em.arg(0), em.arg(6), em.arg(4)])
        em.pop_ret(8)

    def draw(em):
        # pushed: row, column, 0, 0 (flags), picture (far), screen (far)
        log.append(['draw', em.arg(4) & 0xFF if em.arg(6) == 0x1234 else -1, em.arg(8), em.arg(10), em.arg(12), em.arg(14)])
        em.pop_ret(0x10)

    e.trap_start(0, FILL, fill)
    e.trap_start(0, LOAD, load)
    e.trap_start(0, FREE, free)
    e.trap_start(0, PALSAVE, palsave)
    e.trap_start(0, DRAW, draw)

    cases = []
    for i in range(CASES):
        c = dict(event=rng.choice([0, 0x80, rng.randrange(256)]), b7=rng.randrange(24), b39=rng.randrange(8),
                 b3a=rng.choice([0, 0, 1, rng.randrange(256)]), kind=rng.randrange(5), c612=rng.randrange(2),
                 c613=rng.randrange(2), back=rng.randrange(2), set=rng.randrange(1, 7),
                 fills=[rng.randrange(256) for _ in range(3)])
        e.reset_heap()
        g = e.alloc(1024)
        area = bytearray(1024)
        area[7], area[0x39], area[0x3A] = c['b7'], c['b39'], c['b3a']
        e.wb(g[0] * 16, area)
        e.set_dsptr(0x87F8, g)
        e.set_dsb(0xA9F7, c['event'])
        e.set_dsb(0xC615, c['kind'])
        e.set_dsb(0xC612, c['c612'])
        e.set_dsb(0xC613, c['c613'])
        e.set_dsw(0xA9F8, c['set'])
        e.set_dsptr(0xC616, (0x1234, 0x77) if c['back'] else (0, 0))
        e.set_dsptr(0xC61A, (0x1234, 0x66))
        for k, off in enumerate((0xA9EE, 0xA9F0, 0xA9F1)):
            e.set_dsb(off, c['fills'][k])
        log.clear()
        e.call(BACKDROP, [])
        c.update(log=log[:], after=dict(kind=e.dsb(0xC615), c612=e.dsb(0xC612), c613=e.dsb(0xC613)))
        cases.append(c)
    with open(out, 'w') as f:
        json.dump(dict(program='PoD v1.10 GAME.OVR', backdrop=BACKDROP, cases=cases), f)
    print(CASES, 'cases,', sum(len(c['log']) for c in cases), 'calls')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
