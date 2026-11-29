#!/usr/bin/env python3
"""The Amiga item-naming routine (hunk 13 +0x3812, the copy of DOS START 0x0FE2) run by Pool of Radiance Amiga v1.0's
own m68k code under unicorn, for GoldBox.Core's AmigaItemNameProgramTests (docs/re/item-format.md "Amiga item record").

Usage: python3 -I por_amiga_itemname_oracle.py PROGRAM OUT.json [CASES]   (PROGRAM: disk A's `program`; unicorn 2.x)

Arguments (C order, longs on the stack): creature, item, column, row, show_ready, print. A case writes a 65-byte item
record (random type, words, hidden bits, plus, save bonus, cursed, count; the name bytes filled with 0xEE and the bytes
after +0x40 with 0xDD so a write past the field shows), one party member (party head hunk 32 +0xAEE, next +0x106 = 0),
and calls the routine. Run inside: the length-limited append hunk 27 +0x6F4E, the copy +0x6F10, the joining copy
+0x6F96 (its rotating buffer pointed at a scratch area), the number text hunk 13 +0x4322 (and the pool allocation and
integer text it calls), the multiply and divide hunk 0 +0x1554 / +0x1574. Trapped: the effect test hunk 13 +0x5598
(member, id, out; returns the case's detect flag, id logged) and the print hunk 13 +0x636A (its arguments logged). The
stack limit (hunk 34 +0x1D4) is set to 0.

Logged per case: the record in, the name at +0 after the call (as bytes up to the NUL), the bytes +0x29..+0x44 after
(the record's other fields and the guard bytes) and the calls. The output holds the program's item words:
tests/fixtures-private only.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_amiga_sound_oracle import Amiga, base  # noqa: E402

from unicorn import UC_HOOK_CODE  # noqa: E402
from unicorn.m68k_const import UC_M68K_REG_A7, UC_M68K_REG_PC, UC_M68K_REG_D0  # noqa: E402

NAME = (13, 0x3812)
EFFECT, PRINT = (13, 0x5598), (13, 0x636A)
PARTY = (32, 0xAEE)
STACK_LIMIT = (34, 0x1D4)
POOL_END, POOL_START, POOL_CUR = (27, 0x6ECA), (27, 0x6ECE), (27, 0x6ED2)
CODE = [
    (13, 0x3812, '4e55fff4'),
    (13, 0x39F2, '4a0257c14401'),
    (27, 0x6F96, '4e55000048e73f3a'),
]
POOL = 0x40000
RECORDS = 0x50000
SENTINEL, STACK_TOP = 0x80000, 0x7F000


def addr(hk):
    return base(hk[0]) + hk[1]


class Oracle(Amiga):
    def __init__(self, program):
        super().__init__(program)
        for h, off, hexs in CODE:
            b = bytes.fromhex(hexs)
            if bytes(self.hunks[h][off:off + len(b)]) != b:
                raise SystemExit('bytes differ at hunk %d +0x%X: not Amiga PoR v1.0' % (h, off))
        self.log = []
        self.detect = 0
        for name, hk in (('effect', EFFECT), ('print', PRINT)):
            a = addr(hk)
            self.uc.hook_add(UC_HOOK_CODE, self._stub, name, begin=a, end=a)

    def long(self, a):
        return struct.unpack('>I', bytes(self.uc.mem_read(a, 4)))[0]

    def _stub(self, uc, _a, _s, name):
        sp = uc.reg_read(UC_M68K_REG_A7)
        ret = self.long(sp)
        args = [self.long(sp + 4 + 4 * k) for k in range(4)]
        d0 = 0
        if name == 'effect':
            self.log.append({'call': 'effect', 'id': args[1]})
            d0 = self.detect
        else:
            self.log.append({'call': 'print', 'args': args[:3], 'item': args[3] == RECORDS})
        uc.reg_write(UC_M68K_REG_D0, d0)
        uc.reg_write(UC_M68K_REG_A7, sp + 4)
        uc.reg_write(UC_M68K_REG_PC, ret)

    def fresh(self):
        self.log = []
        uc = self.uc
        uc.mem_write(addr(STACK_LIMIT), struct.pack('>I', 0))
        uc.mem_write(addr(POOL_START), struct.pack('>I', POOL))
        uc.mem_write(addr(POOL_CUR), struct.pack('>I', POOL))
        uc.mem_write(addr(POOL_END), struct.pack('>I', POOL + 0x1000))
        uc.mem_write(POOL, bytes(0x1000))

    def call(self, a, args=()):
        uc = self.uc
        sp = STACK_TOP
        for v in reversed(args):
            sp -= 4
            uc.mem_write(sp, struct.pack('>I', v))
        sp -= 4
        uc.mem_write(sp, struct.pack('>I', SENTINEL))
        uc.reg_write(UC_M68K_REG_A7, sp)
        uc.emu_start(a, SENTINEL, count=5_000_000)
        if uc.reg_read(UC_M68K_REG_PC) != SENTINEL:
            raise SystemExit('the call did not return')


def word(rnd):
    return rnd.choice([0, 0, 0, rnd.randint(1, 255), rnd.randint(1, 255), rnd.randint(1, 60), 0xB1])


def record(rnd):
    r = bytearray(0x45)
    r[0:0x29] = b'\xee' * 0x29
    r[0x29] = 0xCC
    r[0x41:0x45] = b'\xdd' * 4
    r[0x2E] = rnd.choice([0x56, 0x49, 0x1C, 0x46, 0x2F, rnd.randint(0, 0x80)])
    r[0x2F], r[0x30], r[0x31] = word(rnd), word(rnd), word(rnd)
    r[0x32] = rnd.choice([0, 0, 1, 3, 0xFF, 0x80])
    r[0x33] = rnd.choice([0, 0, 1, 2, 0xFE])
    r[0x34] = rnd.choice([0, 1])
    r[0x35] = rnd.randint(0, 7) if rnd.random() < 0.7 else rnd.randint(0, 255)
    r[0x36] = rnd.choice([0, 0, 0, 1])
    r[0x38:0x3A] = struct.pack('>H', rnd.randint(0, 200))
    r[0x3A] = rnd.choice([0, 0, 1, 2, 2, 3, 10, 60, 99, 100, 255])
    r[0x3C:0x3E] = struct.pack('>H', rnd.randint(0, 5000))
    r[0x3E], r[0x3F], r[0x40] = rnd.randint(0, 255), rnd.randint(0, 255), rnd.randint(0, 255)
    return r


def cases(o, rnd, n):
    out = []
    member = RECORDS + 0x100
    for _ in range(n):
        o.fresh()
        r = record(rnd)
        ready, detect = rnd.choice([0, 1]), rnd.choice([0, 0, 1])
        o.detect = detect
        o.uc.mem_write(member, bytes(0x200))
        o.uc.mem_write(addr(PARTY), struct.pack('>I', member))
        o.uc.mem_write(RECORDS, bytes(r))
        o.call(addr(NAME), [member, RECORDS, 3, 7, ready, rnd.choice([0, 1])])
        after = bytes(o.uc.mem_read(RECORDS, 0x45))
        name = after[:after.index(0)] if 0 in after[:0x45] else after
        out.append({'record': list(r[0x29:0x41]), 'ready': ready, 'detect': detect,
                    'name': name.decode('latin-1'), 'tail': list(after[0x29:0x45]), 'log': o.log})
    return out


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__, file=sys.stderr)
        return 2
    o = Oracle(argv[1])
    n = int(argv[3]) if len(argv) > 3 else 3000
    rnd = random.Random(70113)
    out = {'source': 'Amiga v1.0 program hunk 13 +0x3812 run under unicorn (tools/scripts/por_amiga_itemname_oracle.py)'}
    out['names'] = cases(o, rnd, n)
    with open(argv[2], 'w') as f:
        json.dump(out, f, separators=(',', ':'))
    longest = max(len(c['name']) for c in out['names'])
    print('names %d cases, longest %d' % (len(out['names']), longest))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
