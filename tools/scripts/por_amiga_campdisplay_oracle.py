#!/usr/bin/env python3
"""The Amiga camp's Display (hunk 1 +0x42C6) and its nested list append (+0x426A) run by Pool of Radiance Amiga v1.0's
own m68k code under unicorn, for GoldBox.Client's AmigaCampDisplayProgramTests (docs/re/camp.md "Display", Amiga).

Usage: python3 -I por_amiga_campdisplay_oracle.py PROGRAM OUT.json [CASES]   (PROGRAM: disk A's `program`; unicorn 2.x)

The hunk file is loaded as in por_amiga_sound_oracle.py (hunk i at 0x100000 * (i + 1), RELOC32 applied). A case builds
a party of 1-6 Amiga character records (name as a C string at +0, effect list at +0x80: nodes with the id at +0 and
the next node at +6; next member at +0x106) from the party head hunk 32 +0xAEE, then calls Display. Run inside: the
append +0x426A, the string copy hunk 27 +0x6F10, the joining copy +0x6F96 (its rotating buffer, zero until start-up
sets it, is pointed at a scratch area), the number text hunk 13 +0x4322 and the multiply hunk 0 +0x1554. Trapped:
GetMem hunk 0 +0x241C (a zeroed bump arena; sizes logged), the window hunk 25 +0x19F4 (its arguments logged), the
list routine hunk 13 +0x2B76 (its arguments logged and every node's text and flag +0x29 walked from the head; it
returns 0), the free hunk 19 +0x59F2 and the camp redraw hunk 13 +0x5B16 (logged). The stack limit (hunk 34 +0x1D4)
is set to 0.

The party specs use the DOS record's name bytes (0: length, then the characters) as por_campdisplay_oracle.py does,
so the test builds its members the same way; the oracle writes the name as the Amiga's C string. The output holds the
program's spell names and effect texts: tests/fixtures-private only.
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

DISPLAY = (1, 0x42C6)
APPEND = (1, 0x426A)
GETMEM, WINDOW, LIST, FREE, REDRAW = (0, 0x241C), (25, 0x19F4), (13, 0x2B76), (19, 0x59F2), (13, 0x5B16)
PARTY = (32, 0xAEE)
STACK_LIMIT = (34, 0x1D4)
POOL_END, POOL_START, POOL_CUR = (27, 0x6ECA), (27, 0x6ECE), (27, 0x6ED2)
SPELLS, NAMES = (31, 0x30DC), (31, 0x27CB)
CODE = [
    (1, 0x42C6, '4e55ffbc'),
    (1, 0x426A, '4e55fffc'),
    (1, 0x46B0, '1b7c0001ffea'),
    (27, 0x6F10, '4e55000048e73f3a'),
    (27, 0x6F96, '4e55000048e73f3a'),
    (13, 0x2B76, '4e55ffc8'),
]
ARENA, ARENA_END = 0x10000, 0x40000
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
        uc = self.uc
        self.log = []
        self.heap = ARENA
        for name, hk in (('getmem', GETMEM), ('window', WINDOW), ('list', LIST), ('free', FREE),
                         ('redraw', REDRAW)):
            a = addr(hk)
            uc.hook_add(UC_HOOK_CODE, self._stub, name, begin=a, end=a)

    def long(self, a):
        return struct.unpack('>I', bytes(self.uc.mem_read(a, 4)))[0]

    def cstr(self, a, n=64):
        b = bytes(self.uc.mem_read(a, n))
        return b[:b.index(0)].decode('latin-1') if 0 in b else b.decode('latin-1')

    def _stub(self, uc, _a, _s, name):
        sp = uc.reg_read(UC_M68K_REG_A7)
        ret = self.long(sp)
        args = [self.long(sp + 4 + 4 * k) for k in range(14)]
        d0 = 0
        if name == 'getmem':
            n = args[0]
            d0 = self.heap
            uc.mem_write(d0, bytes((n + 3) & ~3))
            self.heap += (n + 3) & ~3
            if self.heap > ARENA_END:
                raise SystemExit('arena full')
            self.log.append({'call': 'getmem', 'size': n})
        elif name == 'window':
            self.log.append({'call': 'window', 'args': args[:6], 'title': self.cstr(args[6])})
        elif name == 'list':
            nodes = []
            p = args[9]
            while p:
                nodes.append([self.cstr(p, 0x29), uc.mem_read(p + 0x29, 1)[0]])
                p = self.long(p + 0x2A)
            self.log.append({'call': 'list', 'prompt': self.cstr(args[0]), 'word': self.cstr(args[1]),
                             'args': args[2:9] + [args[10]], 'redraw': uc.mem_read(args[11], 1)[0],
                             'position': struct.unpack('>h', bytes(uc.mem_read(args[12], 2)))[0],
                             'tailIsLast': self.long(args[13]) == (self.last(args[9]))})
            self.log.append({'list': nodes})
        else:
            self.log.append({'call': name})
        uc.reg_write(UC_M68K_REG_D0, d0)
        uc.reg_write(UC_M68K_REG_A7, sp + 4)
        uc.reg_write(UC_M68K_REG_PC, ret)

    def last(self, p):
        while p and self.long(p + 0x2A):
            p = self.long(p + 0x2A)
        return p

    def fresh(self):
        self.log = []
        self.heap = ARENA
        uc = self.uc
        uc.mem_write(addr(STACK_LIMIT), struct.pack('>I', 0))
        uc.mem_write(addr(POOL_START), struct.pack('>I', POOL))
        uc.mem_write(addr(POOL_CUR), struct.pack('>I', POOL))
        uc.mem_write(addr(POOL_END), struct.pack('>I', POOL + 0x1000))
        uc.mem_write(POOL, bytes(0x1000))

    def make_party(self, specs):
        uc = self.uc
        at = RECORDS
        prev = None
        uc.mem_write(RECORDS, bytes(0x8000))
        for s in specs:
            rec = at
            at += 0x200
            b = s['bytes']
            n = b['0']
            name = bytes(b[str(i)] for i in range(1, n + 1))
            uc.mem_write(rec, name + b'\0')
            head, last = 0, None
            for eid, mins in s['effects']:
                node = at
                at += 0x10
                uc.mem_write(node, bytes([eid, 0, mins & 0xFF, mins >> 8 & 0xFF, 0, 0]) + b'\0\0\0\0')
                if last is None:
                    head = node
                else:
                    uc.mem_write(last + 6, struct.pack('>I', node))
                last = node
            uc.mem_write(rec + 0x80, struct.pack('>I', head))
            if prev is None:
                uc.mem_write(addr(PARTY), struct.pack('>I', rec))
            else:
                uc.mem_write(prev + 0x106, struct.pack('>I', rec))
            prev = rec
        if prev is None:
            uc.mem_write(addr(PARTY), struct.pack('>I', 0))

    def call(self, a, args=()):
        uc = self.uc
        sp = STACK_TOP
        for v in reversed(args):
            sp -= 4
            uc.mem_write(sp, struct.pack('>I', v))
        sp -= 4
        uc.mem_write(sp, struct.pack('>I', SENTINEL))
        uc.reg_write(UC_M68K_REG_A7, sp)
        uc.emu_start(a, SENTINEL, count=50_000_000)
        if uc.reg_read(UC_M68K_REG_PC) != SENTINEL:
            raise SystemExit('the call did not return')

    def tables(self):
        h = self.hunks[31]
        eff = [h[SPELLS[1] + 16 * k + 10] for k in range(1, 57)]
        names = []
        for k in range(1, 57):
            b = bytes(h[NAMES[1] + 41 * k:NAMES[1] + 41 * k + 41])
            names.append(b[:b.index(0)].decode('latin-1') if 0 in b else b.decode('latin-1'))
        return eff, names


def name_bytes(rnd):
    n = rnd.choice([1, 4, 8, 14, 15])
    return [n] + [ord(rnd.choice('ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz ')) for _ in range(n)]


def display_cases(o, rnd, n):
    ids = list(range(0, 100)) + [1, 2, 5, 8, 9, 10, 4, 7, 27, 31, 35, 44, 50, 54, 55, 59, 61, 71, 72, 89] * 3
    out = []
    for _ in range(n):
        o.fresh()
        specs = []
        for _k in range(rnd.randint(1, 6)):
            nb = name_bytes(rnd)
            effs = [(rnd.choice(ids), rnd.randint(0, 500)) for _j in range(rnd.choice([0, 0, 1, 2, 3, 5]))]
            specs.append({'bytes': {str(i): b for i, b in enumerate(nb)}, 'effects': effs})
        o.make_party(specs)
        o.call(addr(DISPLAY))
        out.append({'party': specs, 'log': o.log})
    return out


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__, file=sys.stderr)
        return 2
    o = Oracle(argv[1])
    n = int(argv[3]) if len(argv) > 3 else 300
    rnd = random.Random(69101)
    out = {'source': 'Amiga v1.0 program hunk 1 +0x42C6 run under unicorn (tools/scripts/por_amiga_campdisplay_oracle.py)'}
    out['display'] = display_cases(o, rnd, n)
    out['spellEffects'], out['spellNames'] = o.tables()
    with open(argv[2], 'w') as f:
        json.dump(out, f, separators=(',', ':'))
    rows = sum(len(x['list']) for c in out['display'] for x in c['log'] if 'list' in x)
    print('display %d cases, %d rows' % (len(out['display']), rows))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
