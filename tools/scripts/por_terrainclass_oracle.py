#!/usr/bin/env python3
"""The wilderness terrain class 0xCE75 run by the program itself (v1.3, por_emu.py / unicorn) for every code, for
GoldBox.Core's TerrainClassProgramTests (s68 lane R; docs/re/combat-map.md "Wilderness builder").

Usage: python3 -I por_terrainclass_oracle.py GAMEDIR OUT.json    (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

0xCE75 classes the terrain code DS:465A by ranges into a local byte ([bp-2]) and returns it (bit 7 traded for bit 0
once VM $4AB3, [DS:49D2]+0x366, is 255). A code no arm names never writes the local, so the routine returns whatever
the stack held there. Each code 0..255 is run with $4AB3 = 0 and 255, three times, the local's byte poisoned first with
0x00, 0x5A and 0xC3 (a code hook at the routine's entry writes SS:SP-4). 'classes' holds the three results per run: equal
for a named code, the poison (or its Yarash form) for an unnamed one. Also the wilderness map DS:3648 (44 x 36): the
squares that hold each unnamed code.
Root: O:CE75. No traps, nothing untrapped inside (no calls).
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn import UC_HOOK_CODE  # noqa: E402
from unicorn.x86_const import UC_X86_REG_SP, UC_X86_REG_SS  # noqa: E402

CLASS = 0xCE75
POISONS = (0x00, 0x5A, 0xC3)


def main(argv):
    if len(argv) != 3:
        print(__doc__)
        return 2
    g = argv[1]

    def rd(name):
        for f in os.listdir(g):
            if f.upper() == name:
                with open(os.path.join(g, f), 'rb') as h:
                    return h.read()
        raise FileNotFoundError(name)
    e = Emu(rd('START.EXE'), rd('GAME.OVR'))
    poison = [0]

    def entry(uc, _a, _s, _d):
        e.wb(uc.reg_read(UC_X86_REG_SS) * 16 + uc.reg_read(UC_X86_REG_SP) - 4, bytes([poison[0]]))
    lin = e.unit_linear(CLASS)[0]
    e.uc.hook_add(UC_HOOK_CODE, entry, begin=lin, end=lin)
    zone = e.alloc(0x800)
    e.set_dsptr(0x49D2, zone)
    rows = []
    for yarash in (0, 255):
        e.wb(zone[0] * 16 + 0x366, struct.pack('<H', yarash))
        for code in range(256):
            e.set_dsb(0x465A, code)
            got = []
            for p in POISONS:
                poison[0] = p
                got.append(e.call(CLASS)[0] & 0xFF)
            rows.append({'code': code, 'yarash': yarash, 'classes': got})
    wild = e.rb(e.ds(0x3648), 44 * 36)
    unnamed = sorted({r['code'] for r in rows if len(set(r['classes'])) > 1})
    squares = {str(c): [[i % 44, i // 44] for i, v in enumerate(wild) if v == c] for c in unnamed}
    out = {'source': 'GAME.OVR v1.3 0xCE75 run under unicorn (tools/scripts/por_terrainclass_oracle.py)',
           'poisons': list(POISONS), 'rows': rows, 'unnamed': unnamed, 'unnamedSquares': squares}
    with open(argv[2], 'w') as f:
        json.dump(out, f, separators=(',', ':'))
    print('unnamed codes', ' '.join('%02X' % c for c in unnamed), '; on the map',
          ' '.join('%02X x%d' % (int(c), len(s)) for c, s in squares.items() if s))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
