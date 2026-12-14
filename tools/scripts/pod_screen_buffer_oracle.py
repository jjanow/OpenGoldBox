#!/usr/bin/env python3
"""Pools of Darkness v1.10: the screen grab root:28f4, put root:2b1b and flush root:2d2d in VGA (DS:8834 = 2) run by
the program itself (por_emu.py, unicorn; A000 is plain memory there), for GoldBox.Core's PodScreenBufferProgramTests
(lane D, s185).

Usage (inputs are untrusted data: run it from outside the game folder with ``python3 -P -E``):
    pod_screen_buffer_oracle.py GAMEDIR OUT.json [N]

Each case fills the VGA segment A000 (64 KB) from a seeded 32-bit xorshift that the test computes too (vram()), so
only the seed is stored.
- 'grabs': 28f4(column, row, picture) on a made-up picture (rows 1..24, groups 1..4): the picture's pixels after.
- 'puts': 2b1b(column, row, picture): the changed A000 bytes (offset, value).
- 'flushes': 2d2d with random dirty rows DS:884E, start columns DS:88F6, spans DS:8A46 .. DS:8B96 over a made-up
  screen buffer DS:8836 (a 304 x 168 picture); the mouse hide / show root:6e21 / 6e00 return. Out: the changed A000
  bytes and the four tables after.
Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

GRAB, PUT, FLUSH = (0, 0x28F4), (0, 0x2B1B), (0, 0x2D2D)
HIDE, SHOW = 0x6E21, 0x6E00
VIDEO, BUFFER, DIRTY, STARTX, FROM, TO = 0x8834, 0x8836, 0x884E, 0x88F6, 0x8A46, 0x8B96
A000 = 0xA0000


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def vram(seed):
    """64 KB from a 32-bit xorshift (x ^= x << 13; x ^= x >> 17; x ^= x << 5), the low byte of each step."""
    x = seed or 1
    out = bytearray(0x10000)
    for i in range(0x10000):
        x ^= (x << 13) & 0xFFFFFFFF
        x ^= x >> 17
        x ^= (x << 5) & 0xFFFFFFFF
        out[i] = x & 0xFF
    return out


def changes(before, after):
    return [[i, after[i]] for i in range(len(after)) if after[i] != before[i]]


def main(argv):
    game, out = argv[1], argv[2]
    n = int(argv[3]) if len(argv) > 3 else 100
    e = Emu(open(find(game, 'GAME.EXE'), 'rb').read(), open(find(game, 'GAME.OVR'), 'rb').read())
    if e.dseg != 0x9E7:
        raise SystemExit('not PoD v1.10 (data segment %#x)' % e.dseg)
    e.trap_start(0, HIDE, Emu.ret(0))
    e.trap_start(0, SHOW, Emu.ret(0))
    rng = random.Random(0x2D2D)

    def picture(rows, w8, data):
        seg, off = e.alloc(0x1B + len(data))
        hdr = bytearray(0x1B)
        struct.pack_into('<HH', hdr, 0, rows, w8)
        struct.pack_into('<H', hdr, 8, 1)
        struct.pack_into('<HH', hdr, 0x12, rows * w8 * 8, rows * w8 * 8 + 0x1B)
        e.wb(seg * 16 + off, hdr + data)
        return seg, off

    def fresh():
        e.reset_heap()
        e.set_dsb(VIDEO, 2)
        s = rng.randrange(1, 1 << 32)
        v = vram(s)
        e.wb(A000, v)
        return s, v

    grabs, puts, flushes = [], [], []
    for _ in range(n):
        s, v = fresh()
        rows, w8 = rng.randrange(1, 25), rng.randrange(1, 5)
        col, row = rng.choice([rng.randrange(40), rng.randrange(256)]), rng.choice([rng.randrange(25), rng.randrange(40)])
        seg, off = picture(rows, w8, bytes(rows * w8 * 8))
        e.call(GRAB, (col, row, seg, off))
        grabs.append(dict(seed=s, column=col, row=row, rows=rows, groups=w8,
                          out=e.rb(seg * 16 + off + 0x1B, rows * w8 * 8).hex()))
    for _ in range(n):
        s, v = fresh()
        rows, w8 = rng.randrange(1, 25), rng.randrange(1, 5)
        col, row = rng.choice([rng.randrange(40), rng.randrange(256)]), rng.choice([rng.randrange(25), rng.randrange(40)])
        data = bytes(rng.randrange(256) for _ in range(rows * w8 * 8))
        seg, off = picture(rows, w8, data)
        e.call(PUT, (col, row, seg, off))
        puts.append(dict(seed=s, column=col, row=row, rows=rows, groups=w8, data=data.hex(),
                         out=changes(v, e.rb(A000, 0x10000))))
    for _ in range(max(1, n // 4)):
        s, v = fresh()
        buf = bytes(rng.randrange(256) for _ in range(304 * 168))
        seg, off = picture(168, 38, buf)
        e.set_dsptr(BUFFER, (seg, off))
        dirty = [1 if rng.random() < 0.3 else 0 for _ in range(168)]
        startx, frm, to = [], [], []
        for r in range(168):
            a = rng.randrange(304)
            b = rng.randrange(a, 304)
            startx.append(a)
            frm.append(r * 304 + a)
            to.append(r * 304 + b)
        e.wb(e.ds(DIRTY), bytes(dirty))
        e.wb(e.ds(STARTX), struct.pack('<168H', *startx))
        e.wb(e.ds(FROM), struct.pack('<168H', *frm))
        e.wb(e.ds(TO), struct.pack('<168H', *to))
        e.call(FLUSH)
        flushes.append(dict(seed=s, buffer=buf.hex(), dirty=dirty, startX=startx, frm=frm, to=to,
                            out=changes(v, e.rb(A000, 0x10000)),
                            dirtyAfter=list(e.rb(e.ds(DIRTY), 168)),
                            startXAfter=list(struct.unpack('<168H', e.rb(e.ds(STARTX), 336))),
                            fromAfter=list(struct.unpack('<168H', e.rb(e.ds(FROM), 336))),
                            toAfter=list(struct.unpack('<168H', e.rb(e.ds(TO), 336)))))
    with open(out, 'w') as f:
        json.dump(dict(program='PoD v1.10 GAME.EXE', grabs=grabs, puts=puts, flushes=flushes), f, separators=(',', ':'))
    print(len(grabs), 'grabs,', len(puts), 'puts,', len(flushes), 'flushes,',
          sum(len(c['out']) for c in flushes), 'bytes flushed')


if __name__ == '__main__':
    main(sys.argv)
