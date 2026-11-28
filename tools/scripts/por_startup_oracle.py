#!/usr/bin/env python3
"""The game start-up (GAME.OVR 0xE600) run by the program itself (por_emu.py, unicorn), for GoldBox.Core's
StartupProgramTests (docs/re/start-menu.md, s52-lane-D.md 0xE600).

Usage: python3 -I por_startup_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

0xE600 allocates the VM zones, the map buffer and the work areas (GetMem from the arena), zeroes them, fills the
screen-row tables, sets the start values (the square, the door flags, the wall-set words, the flags, the speed, the
disk bytes, the backdrop colour bytes ...), loads the tile blocks and pictures, reads ITEMS and builds the spell and
effect-handler tables. Every outside call is trapped and logged in order with its arguments; the table builders
0x2A42B and 0x11DFD and the library moves run. The DS bytes are poisoned with 0xA5 first, so every byte it sets is
seen. Out: the call log, the DS bytes that changed (offset, value), the zone contents (all zero expected) and the two
tables' pointers. Holds no game data beyond offsets; private fixture all the same.

Ledger entry. Root: 0xE600. Trapped (logged): S:B1BF GetMem (arena), S:6ACE (START 0464:248E, the picture-slot
set-up), S:8C85 (START 08AE:01A5), S:720C (START 0709:017C), S:76B6 (START 0709:0626, text), O:2CFCA, O:32270 (tile
blocks), S:4751 (START 0464:0111, picture read), O:31C34 (icon loads), S:827D / S:C390 / S:C4E3 / S:C47B / S:C411 (the
ITEMS file: find, assign, reset, block read, close), S:C1C7. Untrapped: O:2A42B, O:11DFD, S:C628 FillChar, string
library.
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

STARTUP = 0xE600
S_TRAPS = {(0x464, 0x248E): ('slots', 0xC), (0x8AE, 0x1A5): ('8c85', 2), (0x709, 0x17C): ('720c', 0),
           (0x709, 0x626): ('text', 0xA), (0x464, 0x111): ('picture', 0xE), (0x802, 0x25D): ('find', 0xE),
           (0xAF8, 0x1410): ('assign', 6), (0xAF8, 0x1563): ('reset', 8), (0xAF8, 0x14FB): ('blockread', 0xE),
           (0xAF8, 0x1491): ('close', 4), (0xAF8, 0x1247): ('ioresult', 0)}
O_TRAPS = {0x2CFCA: ('clear', 0), 0x32270: ('tiles', 4), 0x31C34: ('icon', 8)}


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def main():
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    gamedir, out = sys.argv[1], sys.argv[2]
    with open(find(gamedir, 'START.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    log = []

    def trap(name, n):
        def f(em):
            log.append([name] + [em.arg(k) for k in range(0, n, 2)])
            em.pop_ret(n)
        return f
    for (sg, of), (name, n) in S_TRAPS.items():
        e.trap_start(sg, of, trap(name, n))
    for a, (name, n) in O_TRAPS.items():
        e.trap_ovr(a, trap(name, n))
    allocs = []

    def getmem(em):
        seg, off = em.alloc(em.arg(0))
        allocs.append([em.arg(0), seg, off])
        log.append(['getmem', em.arg(0)])
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(2, off)
    e.trap_start(0xAF8, 0x23F, getmem)
    before = bytearray(e.rb(e.ds(0), 0x10000))
    # poison the bytes the start-up may set (not the program's constant tables: those it only reads)
    poison = [(0x4900, 0x5000), (0x5370, 0x5380), (0x547A, 0x547E), (0x5D90, 0x5DA0), (0x5E20, 0x5E70),
              (0x6A50, 0x6AC2), (0x6AF0, 0x6B30), (0x6DD8, 0x6DE2), (0x6F60, 0x6F80), (0x6810, 0x6814),
              (0x84C0, 0x84F0), (0x4420, 0x4440), (0x465C, 0x4662)]
    for lo, hi in poison:
        e.wb(e.ds(lo), b'\xa5' * (hi - lo))
    for lo, hi in poison:
        before[lo:hi] = b'\xa5' * (hi - lo)
    e.call(STARTUP)
    after = e.rb(e.ds(0), 0x10000)
    changed = [[i, after[i]] for i in range(0x10000) if after[i] != before[i]
               and not 0x4EC0 <= i < 0x5370 and not 0x6828 <= i < 0x6A58 and not 0x6B84 <= i < 0x6C84]
    zones = {}
    for name, ptr, size in (('4900', 0x49D2, 0x800), ('6B00', 0x49D6, 0x800), ('9700', 0x49DA, 0x400),
                            ('9900', 0x49DE, 0x1E00), ('map', 0x6A5C, 0x400)):
        s, o = e.dsptr(ptr)
        zones[name] = sum(e.rb(s * 16 + o, size))
    rows = [struct.unpack_from('<H', after, t + 2 * k)[0] for t in (0x4EC0, 0x5050, 0x51E0) for k in range(200)]
    with open(out, 'w') as f:
        json.dump({'source': 'GAME.OVR v1.3 0xE600 under unicorn (tools/scripts/por_startup_oracle.py)',
                   'log': log, 'changed': changed, 'zoneSums': zones, 'rows': rows}, f, indent=0)
    print('%d calls, %d bytes set' % (len(log), len(changed)))
    return 0


if __name__ == '__main__':
    sys.exit(main())
