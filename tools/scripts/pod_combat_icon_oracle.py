#!/usr/bin/env python3
"""Pools of Darkness v1.10: the combat icon routines of unit tpov_013e run by the program itself (por_emu.py, unicorn),
for GoldBox.Core's PodCombatIconTests (docs/re/pod-art.md section 10).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E pod_combat_icon_oracle.py GAMEDIR OUT.json

- 'loads': the icon loader tpov_013e:0182(name, block, slot) on container names (the five it knows, suffixed ones,
  others, lower case) and random blocks and slots. Trapped and logged: the still loader root:1f82 (name, block, flags,
  see-through colour, destination offset), the recolour root:3051 (picture offset, the byte and word arguments, the two
  16-byte map offsets), the palette copy root:3acd (destination, first, count); the key flush root:6a11 returns.
- 'draws': the icon draw tpov_013e:04b3(row, column, facing, pose, icon) on made-up 24 x 24 VGA pictures (random
  bytes) in the table DS:9DC4 (some entries null): the picture alloc root:35d4 and free root:36b3 are trapped (an
  arena buffer with the header root:35d4 writes), the mirror root:263c runs; the draw root:24f0 is logged with its
  flags, column, row and the SHA-256 of the picture's pixel bytes and its see-through byte; a third of the
  cases use 48 x 24 pictures (CPIC's two-cell-wide icons).
Nothing from the game is stored.
"""
import hashlib
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

UNIT = 261479                       # GAME.OVR offset of tpov_013e
LOADICON, DRAWICON = UNIT + 0x182, UNIT + 0x4B3
LOAD, RECOLOUR, PALCOPY, FLUSH = 0x1F82, 0x3051, 0x3ACD, 0x6A11
ALLOC, FREE, DRAW = 0x35D4, 0x36B3, 0x24F0
HIDE, SHOW = 0x6E21, 0x6E00


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def main(game, out):
    e = Emu(open(find(game, 'GAME.EXE'), 'rb').read(), open(find(game, 'GAME.OVR'), 'rb').read())
    if e.dseg != 0x9E7:
        raise SystemExit('not PoD v1.10 (data segment %#x)' % e.dseg)
    e.set_dsb(0x8834, 2)
    log = []

    def load(em):
        # pushed: name (far), block, flags, see-through colour, destination (far)
        name_lin = em.arg(12) * 16 + em.arg(10)
        n = em.rb(name_lin)[0]
        log.append(['load', em.rb(name_lin + 1, n).decode('latin-1'), em.arg(8) & 0xFF, em.arg(6) & 0xFF,
                    em.arg(4) & 0xFF, em.arg(0)])
        em.wb(em.arg(2) * 16 + em.arg(0), bytes([0x11, 0, 0x34, 0x12]))
        em.pop_ret(0x0E)

    def recolour(em):
        # pushed: map (far) DS:3DC8, map (far) DS:3DD8, word, byte, picture (far)
        log.append(['recolour', em.arg(0), em.arg(4) & 0xFF, em.arg(6), em.arg(8), em.arg(12)])
        em.pop_ret(0x10)

    def palcopy(em):
        log.append(['palette', em.arg(0), em.arg(6) & 0xFF, em.arg(4)])  # first a byte, count a word
        em.pop_ret(8)

    def alloc(em):
        # pushed: height, width / 8, items, flags, var picture (far)
        h, w8, items = em.arg(10), em.arg(8), em.arg(6)
        size = h * w8 * 8 * items
        seg, off = em.alloc(size + 0x1B)
        hdr = bytearray(0x1B)
        struct.pack_into('<HH', hdr, 0, h, w8)
        struct.pack_into('<H', hdr, 8, items)
        struct.pack_into('<HH', hdr, 0x12, h * w8 * 8, size + 0x1B)
        em.wb(seg * 16 + off, hdr)
        em.wb(em.arg(2) * 16 + em.arg(0), struct.pack('<HH', off, seg))
        log.append(['alloc', h, w8, items, em.arg(4) & 0xFF])
        em.pop_ret(0x0C)

    def free(em):
        em.wb(em.arg(2) * 16 + em.arg(0), bytes(4))
        log.append(['free'])
        em.pop_ret(4)

    def draw(em):
        # pushed: row, column, 0, flags, picture (far), screen (far)
        pic = em.arg(6) * 16 + em.arg(4)
        h, w8 = struct.unpack('<HH', em.rb(pic, 4))
        data = em.rb(pic + 0x1B, h * w8 * 8)
        log.append(['draw', em.arg(8), em.arg(10), em.arg(12), em.arg(14), em.rb(pic + 0x16, 1)[0],
                    hashlib.sha256(data).hexdigest()])
        em.pop_ret(0x10)

    for at, fn in ((LOAD, load), (RECOLOUR, recolour), (PALCOPY, palcopy), (ALLOC, alloc), (FREE, free),
                   (DRAW, draw), (FLUSH, Emu.ret(0)), (HIDE, Emu.ret(0)), (SHOW, Emu.ret(0))):
        e.trap_start(0, at, fn)

    rng = random.Random(1763)
    names = ['CHEAD', 'CBODY', 'CHEADT', 'CBODYT', 'CHEADX', 'CBODYt', 'COMSPR', 'ICON', 'CPIC', 'CHEA', 'cpic',
             'WILDCOM', 'DUNGCOM', 'CPIC1', 'X', 'CHEADER', 'CBODY T']
    loads = []
    for k in range(300):
        name = names[k % len(names)] if k < 2 * len(names) else rng.choice(names)
        block, slot = rng.randrange(256), rng.randrange(0, 40)
        e.reset_heap()
        nseg, noff = e.alloc(0x100)
        b = name.encode('latin-1')
        e.wb(nseg * 16, bytes([len(b)]) + b)
        log.clear()
        e.call(LOADICON, (nseg, noff, block, slot))
        loads.append(dict(name=name, block=block, slot=slot, log=log[:]))

    draws = []
    for k in range(200):
        e.reset_heap()
        pics = {}
        wide = k % 3 == 2
        for icon in range(4):
            for pose in range(2):
                ptr = (0, 0)
                if rng.random() < 0.85:
                    seg, off = e.alloc(0x1B + 1152)
                    hdr = bytearray(0x1B)
                    w8 = 6 if wide else 3  # CPIC: 48 x 24, two cells wide
                    struct.pack_into('<HH', hdr, 0, 24, w8)
                    struct.pack_into('<H', hdr, 8, 1)
                    struct.pack_into('<HH', hdr, 0x12, 192 * w8, 0x1B + 192 * w8)
                    hdr[0x16] = rng.randrange(256)
                    px = bytes(rng.randrange(256) for _ in range(192 * w8))
                    e.wb(seg * 16 + off, hdr + px)
                    ptr = (seg, off)
                    pics['%d.%d' % (icon, pose)] = dict(seeThrough=hdr[0x16], width=8 * w8, pixels=px.hex())
                e.set_dsptr(0x9DC4 + 8 * icon + 4 * pose, ptr)
        icon, pose, facing = rng.randrange(4), rng.randrange(2), rng.randrange(9)
        row, col = rng.randrange(0, 9), rng.randrange(0, 14)
        log.clear()
        e.call(DRAWICON, (row, col, facing, pose, icon))
        draws.append(dict(pictures=pics, icon=icon, pose=pose, facing=facing, row=row, col=col, log=log[:]))
    with open(out, 'w') as f:
        json.dump(dict(program='PoD v1.10 GAME.EXE / GAME.OVR', loads=loads, draws=draws), f, separators=(',', ':'))
    print(len(loads), 'loads,', len(draws), 'draws,', sum(len(d['log']) for d in draws), 'draw calls')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
