#!/usr/bin/env python3
"""Probe Treasures DOS 1.00's class and temple routines. Pass the installed directory.

Run with python3 -B and unicorn 2.x. Use a scratch copy as for the PoD oracles.
Only made-up characters go in. See docs/re/survey-totsf.md.
"""
from pathlib import Path
import sys

from por_emu import Emu


def program(folder):
    return Emu(*[(folder / name).read_bytes() for name in ("GAME.EXE", "GAME.OVR")])


def recalc(e, job, level, wisdom=12, cleric=0):
    r = bytearray(510)
    r[0xad] = 5
    r[0x15] = wisdom
    r[0x151 + job] = level
    r[0x139] = r[0x158] = cleric
    ptr = e.alloc(len(r))
    address = ptr[0] * 16
    e.wb(address, bytes(r))
    e.call(e.stubs[0x11b][0] + 0x02fd, ptr, limit=100_000)
    return e.rb(address, len(r))


def classes(e):
    for level in range(1, 12):
        records = [recalc(e, job, level) for job in (2, 3, 4)]
        print("level", level, "fighter/paladin/ranger base", [r[0xac] for r in records],
              "attack rates", [r[0x168] for r in records])
    for wisdom in (12, 18):
        for job, level in ((0, 6), (2, 6), (2, 7)):
            r = recalc(e, job, level, wisdom, cleric=6 if job else 0)
            print("wisdom", wisdom, "cleric 6, fighter", level if job else 0, "slots", list(r[0x17d:0x181]))


def temple(e):
    # Run the party walk, trapping its callees. Restoration returns one drained
    # level per call. Resurrection fails so we can check the final HP guard.
    ptr = e.alloc(510)
    address = ptr[0] * 16
    e.set_dsptr(0x930c, ptr)
    events = []
    poisoned = False

    def remove(em):
        events.append(("remove", em.arg(4) & 255))
        em.pop_ret(10)

    def cast(em):
        spell = em.dsb(0x9e1d)
        events.append(("spell", spell))
        if spell == 0x66:
            levels = em.rb(address + 0x151, 7)
            em.wb(address + 0x151, bytes(x + 1 if x < 5 else x for x in levels))
        em.pop_ret(0)

    def recalculate(em):
        events.append(("recalc", em.arg(0) & 255))
        em.pop_ret(6)

    e.trap_ovr(e.stubs[0xfb][0] + 0x0177, remove)
    e.trap_ovr(e.stubs[0xfb][0] + 0x1cab, recalculate)
    e.trap_ovr(e.stubs[0x105][0] + 0x29b7, lambda em: em.pop_ret(10, int(poisoned)))
    # Route both indirect spell pointers to the same stand-in.
    e.set_dsptr(0xa3ce, (0x1f00, 0))
    e.set_dsptr(0xa3c2, (0x1f00, 0))
    e.trap_start(0x1f00, 0, cast)
    for status, race, poisoned in ((0, 5, False), (4, 5, False), (6, 0, False), (6, 5, False),
                                   (7, 5, False), (8, 5, False), (0, 5, True)):
        events.clear()
        r = bytearray(510)
        r[0x1ed], r[0xad], r[0xb2] = status, race, 31
        r[0x151:0x158] = bytes([3] + [5] * 6)
        r[0x15f:0x166] = bytes([5] * 7)
        e.wb(address, bytes(r))
        e.call(e.stubs[0x4f][0] + 0x0971, limit=50_000)
        print("status", status, "race", race, "poison", poisoned, "->", e.rb(address + 0x1ed)[0],
              "HP", e.rb(address + 0x1fc)[0], events)


if __name__ == "__main__":
    game = program(Path(sys.argv[1]))
    classes(game)
    temple(game)
