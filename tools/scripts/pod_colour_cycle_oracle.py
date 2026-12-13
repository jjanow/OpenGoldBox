#!/usr/bin/env python3
"""Pools of Darkness v1.10: the encounter picture's colour cycling run by the program itself (por_emu.py, unicorn), for
GoldBox.Core's PodPictureTests (docs/re/pod-view3d.md section 7).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E pod_colour_cycle_oracle.py GAMEDIR OUT.json

Two routines:
- tpov_0111:0000 (GAME.OVR 0x3B914), pushed (picture id): for each id 0..255, DS:AA08 after (1 = the picture cycles)
  and the 12 bytes copied to DS:AA09 (four entries of first, count, rate).
- tpov_0111:0bd8 (0x3C4EC), pushed (entry i, 1..4): on random shadow / picture palettes DS:D51E / DS:CC1E and a random
  entry DS:AA06 + 3i, the palette bytes afterwards; the DAC load root:3b54 is trapped (recorded: first, count).
- tpov_0111:0a91 (0x3C3A5), pushed (n), n = 1..3, with made-up sprite pointers DS:AA5D + 4k: the picture draw
  root:24f0 (recorded: the picture pointer, flags, column, row) and the flush root:2d2d are trapped.
The states are random, so nothing from the game is stored but the program's answers (the table DS:0CB0 the first
routine copies is the program's data: kept as the answers' bytes, as the importer would read it).
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

UNIT = 0x3B914
SELECT, ROTATE, SPRITE = UNIT + 0x0000, UNIT + 0x0BD8, UNIT + 0x0A91
DAC, DRAW, FLUSH = 0x3B54, 0x24F0, 0x2D2D  # root
CASES = 200


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def main(game, out):
    e = Emu(open(find(game, 'GAME.EXE'), 'rb').read(), open(find(game, 'GAME.OVR'), 'rb').read())
    if e.dseg != 0x9E7:
        raise SystemExit('not PoD v1.10 (data segment %#x)' % e.dseg)
    rng = random.Random(1763)
    dac = []

    def dacload(em):
        # pushed: first, count, palette (far)
        dac.append([em.arg(6), em.arg(4), em.arg(0)])
        em.pop_ret(8)
    e.trap_start(0, DAC, dacload)

    select = []
    for pid in range(256):
        e.set_dsb(0xAA08, 0x55)
        e.wb(e.ds(0xAA09), bytes(12))
        e.call(SELECT, [pid])
        select.append(dict(id=pid, cycles=e.dsb(0xAA08), entries=e.rb(e.ds(0xAA09), 12).hex()))

    e.set_dsb(0x8834, 2)  # VGA: root:3acd copies only in mode 2
    rotate = []
    for _ in range(CASES):
        i = rng.randrange(1, 5)
        first = rng.randrange(0, 250)
        count = rng.randrange(2, min(64, 256 - first) + 1)
        shadow = bytes(rng.randrange(64) for _ in range(768))
        pic = bytes(rng.randrange(64) for _ in range(768))
        e.wb(e.ds(0xD51E), shadow)
        e.wb(e.ds(0xCC1E), pic)
        e.wb(e.ds(0xAA06 + 3 * i), bytes([first, count, rng.randrange(256)]))
        dac.clear()
        e.call(ROTATE, [i])
        rotate.append(dict(entry=i, first=first, count=count, shadow=shadow.hex(), picture=pic.hex(),
                           shadowAfter=e.rb(e.ds(0xD51E), 768).hex(), pictureAfter=e.rb(e.ds(0xCC1E), 768).hex(),
                           dac=dac[:]))
    draws = []

    def draw(em):
        # pushed: row, column, 0, flags, picture (far), screen (far)
        draws.append(['draw', em.arg(6), em.arg(4), em.arg(10), em.arg(8), em.arg(12), em.arg(14)])
        em.pop_ret(0x10)
    e.trap_start(0, DRAW, draw)
    e.trap_start(0, FLUSH, lambda em: (draws.append(['flush']), em.pop_ret(0)))
    for k in range(3):
        e.set_dsptr(0xAA5D + 4 * k, (0x1230 + k, 0x40 + k))
    sprite = []
    for n in (1, 2, 3):
        draws.clear()
        e.call(SPRITE, [n])
        sprite.append(dict(n=n, log=draws[:]))
    with open(out, 'w') as f:
        json.dump(dict(program='PoD v1.10 GAME.OVR', select=select, rotate=rotate, sprite=sprite), f)
    print(len(select), 'ids,', CASES, 'rotations')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
