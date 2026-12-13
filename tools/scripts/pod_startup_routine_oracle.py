#!/usr/bin/env python3
"""Pools of Darkness v1.10: the game start-up tpov_0079:01d1 run by the program itself (pod_party_emu.py, unicorn),
for GoldBox.Core's PodStartUpTests (docs/re/pod-start-menu.md section 10).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_startup_routine_oracle.py GAMEDIR > startup_routine.json

Every far call the routine makes is trapped and logged with its argument words (in the caller's push order) and
returns at once: the pictures and palettes (root:3acd, :3b54), the keyboard (root:986e), the mouse (root:6dd0, :6ed7,
:6e99, :6e42, :6e00), the joystick, the record lists (root:35d4), the font (root:496c), root:5754, the symbol blocks
(tpov_017e:004b), the file helpers (root:1f82, :5f66, :9a37, :9b22, :9ab8), tpov_00bb:6dfb, tpov_007c:32f6 and the
unit's own loaders tpov_0079:0024 and :0121; GetMem (root:848f) gets fresh zeroed memory (logged with its size). The
fills (root:6b6e zero, :9ccf) and the string copy run for real. Run once for each video mode DS:8834 (0 EGA, 1, 2
VGA) with the mouse (DS:C5C4) and joystick (DS:C60C) off and once with both on. Out: the calls, the DS bytes that
changed (offset, old, new; DS as loaded, the uninitialised part from 'bss' on filled with 0xA5 first so that
every write there shows; in the loaded part a write of the loaded value is not seen), the first
0x40 bytes of the global area (DS:87F8's block) and the BIOS keyboard flags byte 0040:0017.
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import PodEmu  # noqa: E402

STUBS = ['root:3acd', 'root:3b54', 'root:986e', 'root:6dd0', 'root:6ed7', 'root:6e99', 'root:6e42', 'root:6e00',
         'root:35d4', 'root:496c', 'root:5754', 'tpov_017e:004b', 'root:1f82', 'root:5f66', 'root:9a37',
         'root:9b22', 'root:9ab8', 'tpov_00bb:6dfb', 'tpov_007c:32f6', 'tpov_0079:0024', 'tpov_0079:0121']


def run(gamedir, mode, mouse):
    p = PodEmu(gamedir)
    e = p.e
    calls = []
    for where in STUBS:
        n = p.retf_size(where)
        p.trap(where, (lambda w, n: lambda e: (calls.append([w] + [e.arg(k) for k in range(n - 2, -1, -2)]),
                                               e.pop_ret(n, 0)))(where, n))
    n848f = p.retf_size('root:848f')

    def getmem(e):
        size = e.arg(0)
        seg, off = e.alloc(size)
        calls.append(['root:848f', size])
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(n848f, off)
    p.trap('root:848f', getmem)
    bss = len(e.S) - e.dseg * 16  # DS bytes past the loaded image: filled so that every write shows
    e.wb(e.ds(bss), b'\xa5' * (0xFFF0 - bss))
    e.set_dsb(0x8834, mode)
    e.set_dsb(0xC5C4, mouse)
    e.set_dsb(0xC60C, mouse)
    e.wb(0x417, b'\x00')
    before = e.rb(e.ds(0), 0xFFF0)
    e.call(p.ovr('tpov_0079:01d1'), [], limit=20_000_000)
    after = e.rb(e.ds(0), 0xFFF0)
    diff = [[k, before[k], after[k]] for k in range(0xFFF0) if before[k] != after[k]]
    off, seg = struct.unpack('<HH', e.rb(e.ds(0x87F8), 4))
    glob = list(e.rb(seg * 16 + off, 0x40))
    return {'bss': bss, 'pal': list(e.rb(e.ds(0x9D6), 48)), 'mode': mode, 'mouse': mouse, 'calls': calls, 'ds': diff, 'global': glob, 'bios417': e.rb(0x417)[0]}


from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402


def main():
    gamedir = sys.argv[1]
    runs = [run(gamedir, m, 0) for m in (0, 1, 2)] + [run(gamedir, 0, 1)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': ['tpov_0079:01d1'], 'runs': runs},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
