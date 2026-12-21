#!/usr/bin/env python3
"""Oracle for CoK v1.2's NPC treasure share, GAME.OVR tpov_0047:1618 (Curse tpov_0045:150e, PoR 0x6866).

Runs the program's own routine under unicorn (por_emu) on random parties: a linked list of records from DS:609A (next
pointer +0x17F) with the NPC byte +0xE7, the share byte +0xE8 and the status +0x188, and the pool's seven coin dwords
DS:6B0C. The share's window (the overlay stub 0128:0000, called only when a coin was taken) is trapped: the routine
is left there (its frame unwound) and the case logs "took". Output: JSON {"cases": [...]} with the party's three bytes,
the pool before and after and the flag; no game text is stored.

usage: python3 -P -E cok_npcshare_oracle.py COK_DIR [N] > npcshare.json
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_BP, UC_X86_REG_SP  # noqa: E402

U0047 = 0x7916 - 0x1618
REC = 0x199
HEAD, POOL = 0x609A, 0x6B0C
NPC, SHARE, STATUS, NEXT = 0xE7, 0xE8, 0x188, 0x17F


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class NpcShareOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        e.trap_start(0x128, 0x0, self._window)

    def _window(self, e):
        # called from :1713 only when a coin was taken: leave tpov_0047:1618 (no arguments) at once
        self.took = True
        uc = e.uc
        bp = uc.reg_read(UC_X86_REG_BP)
        ss_bp = e.stack() - uc.reg_read(UC_X86_REG_SP) + bp
        old_bp = struct.unpack('<H', e.rb(ss_bp, 2))[0]
        uc.reg_write(UC_X86_REG_SP, bp + 2)
        uc.reg_write(UC_X86_REG_BP, old_bp)
        e.pop_ret(0)

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.took = False
        ptrs = []
        for m in c['party']:
            r = e.alloc(REC)
            rec = bytearray(REC)
            rec[NPC], rec[SHARE], rec[STATUS] = m
            e.wb(r[0] * 16, bytes(rec))
            ptrs.append(r)
        for i, r in enumerate(ptrs):
            nxt = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            e.wb(r[0] * 16 + r[1] + NEXT, struct.pack('<HH', nxt[1], nxt[0]))
        e.set_dsptr(HEAD, ptrs[0] if ptrs else (0, 0))
        e.wb(e.ds(POOL), struct.pack('<7I', *c['pool']))
        e.call(U0047 + 0x1618)
        out = dict(c)
        out['pool_after'] = list(struct.unpack('<7I', e.rb(e.ds(POOL), 28)))
        out['took'] = self.took
        return out


def cases(n, seed=0x1618):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        party = []
        for _ in range(rng.randrange(1, 9)):
            npc = rng.choice([0, 0x7F, 0x80, 0xFF, rng.randrange(256)])
            share = rng.choice([0, 1, 2, 7, 8, 0xFF, rng.randrange(256)])
            status = rng.choice([0, 0, 0, 1, rng.randrange(256)])
            party.append([npc, share, status])
        pool = [rng.choice([0, 0, 5, 100, 999, 5000, 70000, 0x7FFFFFFF, 0x80000000, 0xFFFFFFF0, rng.randrange(1 << 32)])
                for _ in range(7)]
        out.append({'party': party, 'pool': pool})
    return out


def main(argv):
    o = NpcShareOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 400
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_0047:1618', 'cases': [o.run(c) for c in cases(n)]},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
