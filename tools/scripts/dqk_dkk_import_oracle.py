#!/usr/bin/env python3
"""The Dark Queen of Krynn's own import of a Death Knights character (docs/re/dqk-dkk-import.md), run under unicorn.

Usage: python3 dqk_dkk_import_oracle.py FLAT.EXE DKKDIR OUT.json [--random N]

FLAT.EXE is DQK v1.1 as one linear program (the Ghidra project's DQKFLAT.EXE). The four file readers run as they are: record 0x33E37, caster part
0x35181, effects 0x34858, items 0x3497B (file offsets of DQK.EXE; the program calls them in the order record, then the three). Hooked: the DOS read
(0x0585F, gives the case's file), the allocator (0x1068C, 0x10751). What the program does after them (readied items of type 0x3A put on again, the
recalculations) is not run. Cases: DKKDIR's shipped party, then N made ones (fixed seed). The output has each case's files and what the program made
of them: the record, the 17 bytes from item +0x28, the first 5 of each effect; and the three number maps (item name word, effect, spell) for 0-255.
"""
import json
import os
import random
import struct
import sys

from unicorn import Uc, UC_ARCH_X86, UC_MODE_16, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_AX, UC_X86_REG_CS, UC_X86_REG_DS, UC_X86_REG_DX, UC_X86_REG_IP, UC_X86_REG_SP, UC_X86_REG_SS

DS, STACK, HEAP, SENTINEL = 0x322E, 0xA000, 0xB0000, 0xFFFF0
CODE = 0x5229       # the readers' code segment (their jump tables are read through it)
READ, ALLOC, FREE = 0x345F, 0xE28C, 0xE351
RECORD, CASTER, EFFECTS, ITEMS = 0x52F67, 0x542B1, 0x53988, 0x53AAB
WORD, EFFECT, SPELL = 0x53E81, 0x53F57, 0x54133
MEMBER = 0xACC8     # DS: far pointer to the member being read


class Program:
    def __init__(self, path):
        exe = open(path, 'rb').read()
        uc = self.uc = Uc(UC_ARCH_X86, UC_MODE_16)
        uc.mem_map(0, 0x100000)
        uc.mem_write(0, exe[struct.unpack_from('<H', exe, 8)[0] * 16:])
        self.file, self.at = b'', HEAP
        for at, f in ((READ, self.read), (ALLOC, self.alloc), (FREE, lambda *_: 0)):
            uc.hook_add(UC_HOOK_CODE, self.hook, f, at, at)
        uc.reg_write(UC_X86_REG_DS, DS)
        uc.reg_write(UC_X86_REG_SS, STACK)
        uc.reg_write(UC_X86_REG_SP, 0xF000)

    def hook(self, uc, _a, _s, f):
        sp = STACK * 16 + uc.reg_read(UC_X86_REG_SP)
        ip, cs, *args = struct.unpack('<7H', uc.mem_read(sp, 14))
        uc.reg_write(UC_X86_REG_AX, f(*args))
        uc.reg_write(UC_X86_REG_SP, uc.reg_read(UC_X86_REG_SP) + 4)
        uc.reg_write(UC_X86_REG_CS, cs)
        uc.reg_write(UC_X86_REG_IP, ip)

    def read(self, function, offset, segment, _handle, count):
        assert function == 0x3F00
        data = self.file[:count]
        self.uc.mem_write(segment * 16 + offset, data)
        return len(data)

    def alloc(self, offset, segment, size, *_):
        self.uc.mem_write(self.at, b'\0' * size)
        self.uc.mem_write(segment * 16 + offset, struct.pack('<2H', 0, self.at >> 4))
        self.at += size + 31 & ~15
        return 1

    def call(self, at, *args):
        uc = self.uc
        sp = uc.reg_read(UC_X86_REG_SP)
        block = struct.pack('<%dH' % (len(args) + 2), SENTINEL & 0xF, SENTINEL >> 4, *args)
        uc.mem_write(STACK * 16 + sp - len(block), block)
        uc.reg_write(UC_X86_REG_SP, sp - len(block))
        uc.reg_write(UC_X86_REG_CS, CODE)
        uc.emu_start(at, SENTINEL, count=5_000_000)
        assert uc.reg_read(UC_X86_REG_CS) * 16 + uc.reg_read(UC_X86_REG_IP) == SENTINEL, hex(at)
        uc.reg_write(UC_X86_REG_SP, sp)
        return uc.reg_read(UC_X86_REG_AX)

    def far(self, at):
        o, s = struct.unpack('<2H', self.uc.mem_read(at, 4))
        return s * 16 + o

    def member(self, gam, wiz, eff, jnk):
        self.at = HEAP + 0x200
        self.uc.mem_write(DS * 16 + MEMBER, struct.pack('<2H', 0, HEAP >> 4))
        self.uc.mem_write(HEAP, b'\xAA' * 0x19E)
        for at, data in ((RECORD, gam), (CASTER, wiz), (EFFECTS, eff), (ITEMS, jnk)):
            if data:
                self.file = data
                self.call(at, 5)
        record = bytes(self.uc.mem_read(HEAP, 0x19E))
        items, effects = [], []
        p = self.far(HEAP + 8)
        while p:
            items.append(bytes(self.uc.mem_read(p + 0x28, 17)).hex())
            p = self.far(p)
        p = self.far(HEAP + 4)
        while p:
            effects.append(bytes(self.uc.mem_read(p, 5)).hex())
            p = self.far(p + 5)
        return {'gam': gam.hex(), 'wiz': wiz.hex(), 'eff': eff.hex(), 'jnk': jnk.hex(), 'record': (bytes(0x44) + record[0x44:]).hex(),
                'items': items, 'effects': effects}


def cases(folder, count):
    side = lambda stem, e: open(p, 'rb').read() if os.path.exists(p := os.path.join(folder, stem + e)) else b''
    for i in range(1, 9):
        if gam := side('CHRDATA%d' % i, '.GAM'):
            yield gam, *(side('CHRDATA%d' % i, e) for e in ('.WIZ', '.EFF', '.JNK'))
    r = random.Random(235)
    for i in range(count):
        gam = bytearray(r.randbytes(0xD8))
        gam[0] = r.choice((0, 1, 7, 14, 15, 15, 20))
        gam[0x20], gam[0x21], gam[0x55], gam[0x56] = r.randrange(7), r.randrange(17), r.randrange(2), r.randrange(9)
        gam[0x23] = r.randrange(8)
        for k in range(8):
            gam[0x45 + k], gam[0x4D + k] = r.choice((0, 0, r.randrange(1, 15))), r.choice((0, 0, r.randrange(1, 15)))
        wiz = bytes(r.choice((0, r.randrange(1, 0x73), r.randrange(256))) for _ in range(0x4A)) + bytes(r.randrange(2) for _ in range(0x72)) + r.randbytes(32)
        eff = b''.join(r.randbytes(9) for _ in range(r.randrange(6)))
        jnk = b''
        for _ in range(r.randrange(9)):
            it = bytearray(r.randbytes(0x3F))
            it[0] = r.randrange(0x24)
            it[0x2E] = r.choice((0x27, 0x28, 0x49, 0x34, 0x36, 0x36, r.randrange(0x80)))
            it[0x3E] = r.choice((0x80, 0, it[0x3E]))
            jnk += it
        yield bytes(gam), wiz if i % 4 else b'', eff, jnk


def main(argv):
    p = Program(argv[0])
    n = int(argv[argv.index('--random') + 1]) if '--random' in argv else 60
    out = {'program': 'dqk 1.1', 'words': [p.call(WORD, i) & 255 for i in range(256)], 'effects': [p.call(EFFECT, i) & 255 for i in range(256)],
           'spells': [p.call(SPELL, i) & 255 for i in range(256)], 'cases': [p.member(*c) for c in cases(argv[1], n)]}
    json.dump(out, open(argv[2], 'w'), indent=0)
    for k in ('words', 'effects', 'spells'):
        print(k, {i: v for i, v in enumerate(out[k]) if i != v})
    print(len(out['cases']), 'cases')


main(sys.argv[1:])
