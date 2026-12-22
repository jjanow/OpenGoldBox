#!/usr/bin/env python3
"""Oracle for CoK v1.2's item name routine tpov_00e6:0488, run under unicorn (por_emu).

Cases are pod_names_oracle.py's generator (PoD's routine takes the same arguments and item bytes): an item, a party of
0..4 records on DS:609A linked by +0x17F whose effect lookup tpov_00e6:2447 (trapped) answers effect 5 for the case's
members, and the readied-column flag; the draw flag stays 0. The words are the game's own. Output: JSON {"cases":
[...]} with the name built in the item, as hex; game words appear only inside the private fixture.

usage: python3 -P -E cok_names_oracle.py COK_DIR [N] > names.json
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_take_oracle import REC, U00E6, find  # noqa: E402
from pod_names_oracle import ITEM, cases  # noqa: E402
from por_emu import Emu  # noqa: E402

PARTY, NEXT = 0x609A, 0x17F


def word_count(ovr, e):
    """The word table behind the routine's own `mov dx,21; mul dx; mov di,ax; add di,BASE; push ds; push di`."""
    i = ovr.index(bytes([0xBA, 21, 0, 0xF7, 0xE2, 0x8B, 0xF8, 0x81, 0xC7]), U00E6 + 0x0488)
    base = struct.unpack_from('<H', ovr, i + 9)[0]
    n = 0
    while n < 255 and e.rb(e.ds(base) + 21 * (n + 1), 1)[0] <= 20:
        n += 1
    return n


class NamesOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        self.words = word_count(ovr, e)
        e.trap_ovr(U00E6 + 0x2447, self._find)

    def _find(self, e):
        seg, effect = e.arg(8), e.arg(4) & 0xFF
        e.pop_ret(10, 1 if effect == 5 and seg in self.has else 0)

    def run(self, c):
        e = self.e
        e.reset_heap()
        ptrs = [e.alloc(REC) for _ in range(c['party'])]
        self.has = {ptrs[i][0] for i in c['detect']}
        for i, p in enumerate(ptrs):
            nxt = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            e.wb(p[0] * 16 + p[1] + NEXT, struct.pack('<HH', nxt[1], nxt[0]))
        e.set_dsptr(PARTY, ptrs[0] if ptrs else (0, 0))
        it = e.alloc(ITEM + 1)
        at = it[0] * 16 + it[1]
        item = bytearray.fromhex(c['item'])
        for k in (0x2F, 0x30, 0x31):  # past the table the program would read whatever follows it
            if item[k] > self.words:
                item[k] = item[k] % self.words + 1
        e.wb(at, bytes(item))
        rec = ptrs[0] if ptrs else e.alloc(REC)
        e.call(U00E6 + 0x0488, [rec[0], rec[1], it[0], it[1], 0, 0, c['column'], 0])
        b = e.rb(at, 0x29)
        return {'item': item.hex(), 'detect': bool(c['detect']), 'column': c['column'], 'name': b[1:1 + b[0]].hex()}


def main(argv):
    o = NamesOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 1000
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00e6:0488', 'cases': [o.run(c) for c in cases(n, 0x0488)]},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
