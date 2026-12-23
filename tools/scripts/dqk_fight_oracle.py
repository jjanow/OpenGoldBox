#!/usr/bin/env python3
"""The Dark Queen of Krynn v1.1: routines of her fight run by the program itself (unicorn) on made-up creatures, for GoldBox.Core's
DqkFightProgramTests (docs/re/dqk-routine-ledger.md "Combat").

Usage: python3 -P -E dqk_fight_oracle.py FLAT.EXE GAMEDIR OUT.json [COUNT]

FLAT.EXE is the program as one linear image (the Ghidra project's DQKFLAT.EXE). Kinds, by file offset of DQK.EXE:
save 0x08576, speed 0x0A63F, taunt 0x06CF5, begin 0x24D64, lead 0x29B32, worth 0x2902C, weapon 0x2F081, morale 0x2EF27,
place 0x2D554, ground 0x2C869, back 0x274EF, attacks 0x26177 (with 0x25020, 0x24F3D, 0x269FD), turn 0x25E77, after 0x4A8B3 and
0x4B4D0, bundle 0x4A32B (the pile's joining); the computer's part: pick 0x28AFE (its target), area 0x2960A, hits 0x26CD8 (whom a spell hits), order 0x22847 (turn order),
flee 0x25B86, age 0x2252F, step 0x2E248 (may it step there), act 0x2DE10 (a whole turn without spells or items). Every creature is
in view. Trapped: texts, sounds, pictures, the recalculation 0x0A7C2, the effect triggers 0x07202 (nothing happens; the creatures
carry only effects these routines test themselves) and the random step 0x107DD (both sides draw from one generator).
Four processes at most; about a minute. The output holds made-up creatures and the game's answers, nothing from its files.
"""
import json
import multiprocessing
import os
import random
import struct
import sys

from unicorn import Uc, UC_ARCH_X86, UC_MODE_16, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_AX, UC_X86_REG_CS, UC_X86_REG_DS, UC_X86_REG_IP, UC_X86_REG_SP, UC_X86_REG_SS

DS, STACK, HEAP, SENTINEL = 0x322E, 0xA000, 0xB0000, 0xFFFF0
OVERLAYS = [(0x22400, 0x41000), (0x2BCF0, 0x4B000), (0x2DE10, 0x4D000), (0x30ED0, 0x50000), (0x37910, 0x57000), (0x3A4C0, 0x5A000),
            (0x402C0, 0x60000), (0x447B0, 0x64000), (0x491F0, 0x69000), (0x4DE90, 0x70000), (0x556C0, 0x77000), (0x5CBB0, 0x80000)]
TILES = [t for t in range(1, 0x47) if t not in (0x1B, 0x1C, 0x1D, 0x1E, 0x1F, 0x46)]
SCATTER = {'pick': TILES, 'area': TILES, 'hits': TILES, 'act': TILES + [0x1B, 0x1C, 0x1D, 0x46] * 4, 'step': TILES + [0x1B, 0x1C, 0x1D, 0x46] * 12}
REC, NEXT, EFFECTS, ITEMS, WEAPON, COMB, STATUS, SIDE = 0x19E, 0, 4, 8, 0xC, 0x40, 0x64, 0x66
KINDS = ['save', 'speed', 'taunt', 'begin', 'lead', 'worth', 'weapon', 'morale', 'place', 'ground', 'back', 'attacks', 'turn', 'after', 'bundle',
         'pick', 'area', 'hits', 'order', 'flee', 'age', 'step', 'act']
# texts, windows, sounds, pictures, waits, frees: nothing the creatures keep
QUIET = [0x0B14E, 0x0B11C, 0x0CD31, 0x0D3C1, 0x0B277, 0x0D369, 0x0D380, 0x0B245, 0x0E51C, 0x12636, 0x24301, 0x2B615, 0x12F50,
         0x12E66, 0x0CA66, 0x0A7C2, 0x097A8, 0x0993F, 0x09A8B, 0x07202, 0x10751, 0x0AF26, 0x12EB8,
         0x2AB66, 0x2A7F4, 0x2A414, 0x2A57D, 0x2BA4C, 0x12BCF, 0x0C42E, 0x2B687, 0x17D3C, 0x0C513, 0x108BA, 0x10883, 0x056D4, 0x0D35F, 0x107EB]


def linear(at):
    if at < 0x22400:
        return at - 0x2400
    start, seg = [o for o in OVERLAYS if o[0] <= at][-1]
    return at - start + seg


def sparse(b):
    return ''.join('%03X%02X' % (k, v) for k, v in enumerate(b) if v)


class Program:
    def __init__(self, path, folder):
        exe = open(path, 'rb').read()
        self.image = exe[struct.unpack_from('<H', exe, 8)[0] * 16:]
        uc = self.uc = Uc(UC_ARCH_X86, UC_MODE_16)
        uc.mem_map(0, 0x100000)
        uc.mem_write(0, self.image)
        self.data = bytes(uc.mem_read(DS * 16, 0x10000 - 0x3000))
        name = next(os.path.join(d, f) for d, _, fs in os.walk(folder) for f in fs if f.upper() == 'ITEMS.DAT')
        raw = open(name, 'rb').read()
        self.types = raw[-2048:]                     # 128 rows of 16, no header
        self.seed, self.log, self.segments = 0, [], {}
        for at in QUIET:
            uc.hook_add(UC_HOOK_CODE, self.hook, lambda *_: 0, linear(at), linear(at))
        for at, f in ((0x107DD, self.rand), (0x0BA11, self.leave), (0x1068C, self.alloc),
                      (0x2A946, lambda *_: 1)):    # every creature in view: out of view the attacked one is left facing away (original-bugs.md)
            uc.hook_add(UC_HOOK_CODE, self.hook, f, linear(at), linear(at))
        uc.reg_write(UC_X86_REG_DS, DS)
        uc.reg_write(UC_X86_REG_SS, STACK)

    def hook(self, uc, _a, _s, f):
        sp = STACK * 16 + uc.reg_read(UC_X86_REG_SP)
        ip, cs, *args = struct.unpack('<9H', uc.mem_read(sp, 18))
        uc.reg_write(UC_X86_REG_AX, f(*args) & 0xFFFF)
        uc.reg_write(UC_X86_REG_SP, uc.reg_read(UC_X86_REG_SP) + 4)
        uc.reg_write(UC_X86_REG_CS, cs)
        uc.reg_write(UC_X86_REG_IP, ip)

    def rand(self, n, *_):
        self.seed = (self.seed * 1103515245 + 12345) & 0xFFFFFFFF
        return (self.seed >> 16) % n if n else 0

    def leave(self, *_):
        """0x0BA11: the current creature leaves the list; the one before it, else the new head, is current."""
        gone, before, p = self.far(0xAD67), 0, self.far(0xC6E5)
        while p and p != gone:
            before, p = p, self.lfar(p)
        after = self.lfar(gone)
        if before:
            self.wp(before, after)
        else:
            self.wfar(0xC6E5, after)
        self.wfar(0xAD67, before or after)
        self.log.append(self.recs.index(gone))
        return 0

    def alloc(self, offset, segment, size, *_):
        self.at = self.at + 15 & ~15
        self.uc.mem_write(self.at, bytes(size))
        self.uc.mem_write(segment * 16 + offset, struct.pack('<2H', 0, self.at >> 4))
        self.at += size
        return 1

    # memory: DS cells by offset, records by linear address
    def r(self, at, n=1):
        return bytes(self.uc.mem_read(at, n))

    def b(self, cell):
        return self.r(DS * 16 + cell)[0]

    def w(self, cell):
        return struct.unpack('<H', self.r(DS * 16 + cell, 2))[0]

    def wb(self, cell, *v):
        self.uc.mem_write(DS * 16 + cell, bytes(x & 255 for x in v))

    def wfar(self, cell, at):
        self.wp(DS * 16 + cell, at)

    def wp(self, at, to):
        self.uc.mem_write(at, struct.pack('<2H', to & 15, to >> 4) if to else bytes(4))

    def lfar(self, at):
        o, s = struct.unpack('<2H', self.r(at, 4))
        return s * 16 + o if s else 0

    def far(self, cell):
        return self.lfar(DS * 16 + cell)

    def segment(self, at):
        """The code segment a routine runs in: from a jump table near it (jmp cs:[bx + t] stands right before its table t), else
        from the nearest far call to it or to a routine before it."""
        if at not in self.segments:
            seg, i = None, self.image.find(b'\x2E\xFF\xA7', max(0, at - 0x600), at + 0x700)
            while i >= 0 and seg is None:
                base = i + 5 - struct.unpack_from('<H', self.image, i + 3)[0]
                if base % 16 == 0 and 0 <= at - base < 0x10000:
                    seg = base >> 4
                i = self.image.find(b'\x2E\xFF\xA7', i + 1, at + 0x700)
            for back in range(0x6000):
                if seg is not None:
                    break
                seg = self.calls().get(at - back)
            self.segments[at] = seg if seg is not None else at >> 4
        return self.segments[at]

    def calls(self):
        if not hasattr(self, '_calls'):
            found, i = {}, self.image.find(b'\x9A')
            while i >= 0 and i + 5 <= len(self.image):
                o, s = struct.unpack_from('<2H', self.image, i + 1)
                if s * 16 + o < len(self.image) and s >= 0xD0:
                    found.setdefault(s * 16 + o, []).append(s)
                i = self.image.find(b'\x9A', i + 1)
            self._calls = {t: max(set(v), key=v.count) for t, v in found.items()}
        return self._calls

    def call(self, at, *args, count=20_000_000):
        uc, at = self.uc, linear(at)
        words = []
        for a in args:
            words += [a & 15, a >> 4] if a >= 0x10000 else [a]
        sp = 0xF000
        block = struct.pack('<%dH' % (len(words) + 2), SENTINEL & 15, SENTINEL >> 4, *words)
        uc.mem_write(STACK * 16 + sp - len(block), block)
        uc.reg_write(UC_X86_REG_SP, sp - len(block))
        uc.reg_write(UC_X86_REG_CS, self.segment(at))
        uc.emu_start(at, SENTINEL, count=count)
        end = uc.reg_read(UC_X86_REG_CS) * 16 + uc.reg_read(UC_X86_REG_IP)
        assert end == SENTINEL, 'ended at %X' % end
        return uc.reg_read(UC_X86_REG_AX)

    # ---- the scene ----
    def build(self, rng, kind):
        self.uc.mem_write(DS * 16, self.data)
        self.at, self.log = HEAP, []
        self.world, self.arena, self.table = (self.take(n) for n in (0x400, 0x500, 0x1000))
        self.uc.mem_write(self.table, self.types)
        for cell, at in ((0xB20F, self.world), (0xBEDB, self.arena), (0xAE3E, self.table)):
            self.wfar(cell, at)
        g = bytearray(0x400)
        g[0x1B], g[0x1C] = rng.choice([0, 20, 50, 90, 100]), rng.choice([0, 0, 3, 0xFD])
        g[0x3C] = rng.choice([0, 0, 1])
        g[0x2E] = rng.choice([0, 0, 1, 2])
        g[0x0F] = rng.choice([0, 0, 2])
        for k in (1, 2, 3):
            g[0x1F9 + k] = rng.randrange(4)
        if kind == 'after':
            g[0x1D], g[0x1E], g[0x1F] = (rng.choice([0, 0, 0, 1]) for _ in range(3))
        n = rng.randint(2, 7) if kind != 'place' else rng.randint(4, 20)
        recs, combs, effects, items = [], [], [], []
        for i in range(n):
            recs.append(self.record(rng, i, n))
            if kind == 'lead' and not recs[i][0x19A]:
                recs[i][0x19A] = 1  # without an order the program reads an unset local (0x29AB0); no knight is without
            if kind in ('area', 'hits'):
                recs[i][0xA5], recs[i][0x19D] = 14, 0  # a cleric: the level by the spell's class is the spells' oracle
            combs.append(self.comb(rng, recs[i]))
            pool = {'speed': [0x27, 0x2A, 0x4A, 0x96, 0xB2], 'begin': [0x96], 'back': [0xBE], 'attacks': [0xBE, 0xB8], 'place': [0xD5],
                    'worth': [1, 0x31, 0xB9, 0x11, 0x8D, 0x35, 0x8E, 0x34, 0x21, 0x24, 0x5D, 6, 0x8F, 0x8A, 0x5C],
                    'pick': [0x8C], 'act': [0x8C, 0x8C, 0x1F, 0x6A, 0xD2, 0xD5], 'step': [0x1E, 0xA0, 0x8F, 0x3F, 0x39], 'area': [0x11, 0x5D, 6, 0x5C, 0x34]}.get(kind, [])
            effects.append([e for e in pool if rng.random() < 0.25])
            items.append([self.item(rng, kind) for _ in range(rng.choice([0, 1, 2, 3]) if kind in ('weapon', 'after', 'attacks', 'speed') else 0)])
        if kind == 'attacks':                            # the first item is the weapon in hand
            for own in items:
                for k, b in enumerate(own):
                    b[0x32] = int(k == 0)
                    if k == 0 and self.types[16 * b[0x28]]:
                        b[0x28] = 5
        g[0x20] = sum(1 for c in combs if not c[0x14])
        self.uc.mem_write(self.world, bytes(g))
        self.recs, self.combs = [self.take(REC) for _ in recs], [self.take(0x18) for _ in recs]
        for i, r in enumerate(recs):
            nodes = [self.take(9) for _ in effects[i]]
            for k, e in enumerate(effects[i]):
                self.uc.mem_write(nodes[k], bytes([e, 0, 0, 0xFF, 0]))
                self.wp(nodes[k] + 5, nodes[k + 1] if k + 1 < len(nodes) else 0)
            at = [self.take(0x3D) for _ in items[i]]
            for k, b in enumerate(items[i]):
                self.uc.mem_write(at[k], bytes(b))
                self.wp(at[k], at[k + 1] if k + 1 < len(at) else 0)
            self.uc.mem_write(self.recs[i], bytes(r))
            self.uc.mem_write(self.combs[i], bytes(combs[i]))
            self.wp(self.recs[i], self.recs[i + 1] if i + 1 < n else 0)
            self.wp(self.recs[i] + EFFECTS, nodes[0] if nodes else 0)
            self.wp(self.recs[i] + ITEMS, at[0] if at else 0)
            self.wp(self.recs[i] + COMB, self.combs[i])
            if kind == 'attacks' and at:
                self.wp(self.recs[i] + WEAPON, at[0])
        self.wfar(0xC6E5, self.recs[0])
        self.wfar(0xAD67, self.recs[0])
        places = []
        for i in range(n):
            while (p := (rng.randrange(20, 30), rng.randrange(8, 16))) in places:
                pass
            if kind in ('back', 'attacks') and i == n - 1 and rng.random() < 0.8:
                p = (places[0][0] + rng.choice([-1, 1]), places[0][1])
                if p in places:
                    p = (places[0][0], places[0][1] + 20)
                combs[i][0x10], combs[i][0xA] = rng.choice([1, 2, 3]), 6 if p[0] < places[0][0] else 2  # its back to the attacker
                self.uc.mem_write(self.combs[i], bytes(combs[i]))
            places.append(p)
            self.wfar(0xB2F8 + 4 * (i + 1), self.recs[i])
            at = 0xC3F1 + 6 * (i + 1)
            self.wb(at, p[0], 0, p[1], 0, i + 1, recs[i][0x8A] & 7 if recs[i][0x18B] else 0)
        self.wb(0xC3EF, n + 1)
        cells = bytearray([0x45 if kind == 'ground' else 0x17] * 1250)  # 0x45: open ground (tile 0x25)
        if kind in SCATTER:
            for _ in range(rng.choice([0, 20, 80])):
                cells[rng.randrange(5, 22) * 50 + rng.randrange(14, 38)] = rng.choice(SCATTER[kind])
            for x, y in places:
                for dx, dy in ((0, 0), (1, 0), (0, 1), (1, 1)):
                    cells[(y + dy) * 50 + x + dx] = 0x17
        self.uc.mem_write(self.arena + 9, bytes(cells))
        self.call(0x2A650)                              # who stands where (B7FD), from the places
        hp, facing = rng.choice([0, 10, 50, 90]), rng.choice([0, 2, 4, 6])
        self.wb(0xC6B8, hp)
        self.wb(0xC9F2, facing)
        self.wb(0xAE4C, 1)
        self.wb(0xAE57, 5, 0)                            # in a fight
        self.seed = rng.getrandbits(31)
        return dict(kind=kind, seed=self.seed, g=sparse(g), recs=[sparse(r) for r in recs], combs=[sparse(c) for c in combs],
                    effects=effects, items=[[bytes(b).hex() for b in it] for it in items], places=places, hp=hp, facing=facing,
                    cells=[[i, v] for i, v in enumerate(cells) if v != 0x17] if kind in SCATTER else [])

    def take(self, n):
        self.at = self.at + 15 & ~15
        at, self.at = self.at, self.at + n
        self.uc.mem_write(at, bytes(n))
        return at

    def item(self, rng, kind):
        b = bytearray(0x3D)
        b[0x28] = rng.choice([1, 2, 3, 5, 5, 8, 11, 20, 27, 36, 41, 43, 47, rng.randrange(1, 100)]) if kind != 'after' else rng.choice([5, 5, 7, 0x69])
        b[0x29], b[0x2A] = rng.choice([0, 1]), 0
        b[0x30] = rng.choice([0, 0, 1, 2, 5, 0xFF])
        b[0x32], b[0x34] = rng.choice([0, 1]), rng.choice([0, 0, 0, 1])
        b[0x35] = rng.choice([0, 0, 1, 20, 200])
        b[0x2C] = rng.choice([1, 10, 10, 100]) if kind != 'after' else 10
        return b

    def record(self, rng, i, n):
        r = bytearray(REC)
        r[0x58] = rng.randrange(1, 10)
        r[0x5A] = rng.randrange(17)
        r[0x5C] = rng.choice([0, 0, 1, 3, 6, 10])
        r[STATUS] = 0 if i == 0 else rng.choice([0, 0, 0, 0, 1, 3, 4, 5, 6])
        r[SIDE] = 0 if i == 0 else 1 if i == n - 1 else rng.choice([0, 1, 1])
        for k in range(0x79, 0x85):
            r[k] = rng.randrange(3, 20)
        r[0x89] = rng.randint(1, 120)
        r[0x198] = rng.randint(1, r[0x89]) if r[STATUS] in (0, 1) else rng.choice([0, 5])
        r[0x8A] = rng.choice([1, 1, 1, 0x81, 2])
        for k in range(0x8B, 0x90):
            r[k] = rng.randrange(3, 20)
        r[0x90], r[0x91] = rng.choice([3, 6, 9, 12, 15, 24]), rng.randrange(0, 14)
        r[0x9B] = rng.choice([0, 0, 0x7F, 0x80, 0x8A, 0xB2, 0xB4, 0xE6])
        for k in range(7):
            r[0xA5 + k] = rng.choice([0, 0, 0, 1, 5, 9, 14])
        for k in range(0xAC, 0xB3):
            r[k] = 0
        r[0xB3], r[0xB4] = rng.choice([2, 2, 3, 4, 5]), rng.choice([0, 0, 2])
        r[0xC7], r[0xC8] = rng.choice([0, 2, rng.randrange(256)]), rng.choice([0, 2, 2, rng.randrange(256)])
        r[0xCB], r[0xCC] = rng.choice([0, 0, 1, 3]), rng.choice([0, 0, 41, 71, 101, 131, rng.randrange(256)])
        r[0xCE + rng.randrange(0x89)] = rng.choice([0, 1, 1, 0x81])
        r[0x18B] = 1 if r[STATUS] in (0, 1) else 0
        r[0x18D] = rng.randint(30, 60)
        r[0x18E], r[0x18F] = rng.randint(40, 70), rng.randint(40, 66)
        r[0x190], r[0x191] = rng.choice([0, 1, 1, 2]), rng.choice([0, 0, 1])
        for k in (0x192, 0x193):
            r[k] = rng.choice([1, 2])
        for k in (0x194, 0x195):
            r[k] = rng.choice([4, 6, 8])
        r[0x196], r[0x197] = rng.choice([0, 1, 5, 0xFF]), rng.choice([0, 1])
        r[0x19A], r[0x19D], r[0x19B] = rng.randrange(4), rng.randrange(4), rng.choice([0, 1, 2])
        for k in (0x4C, 0x4E, 0x50):
            r[k] = rng.choice([0, 0, rng.randrange(256)])
        struct.pack_into('<H', r, 0x54, rng.choice([0, 15, 900, 60000]))
        struct.pack_into('<I', r, 0x44, rng.choice([0, 12345, 700000]))
        return r

    def comb(self, rng, r):
        c = bytearray(0x18)
        c[1], c[2] = rng.choice([0, 1]), rng.choice([0, 1])
        c[3] = rng.choice([0, 1, 5, 10, 20])
        c[5] = 2
        c[7] = rng.choice([0, 2, 6, 12, 24])
        c[9] = rng.choice([0, 0, 1])
        c[0xA] = rng.choice([0, 2, 4, 6])
        c[0x10] = rng.choice([0, 1, 2, 3])
        c[0x11] = rng.choice([0] * 7 + [1])
        c[0x13] = rng.choice([0, 3, 5, 6])
        c[0x14] = 1 if r[SIDE] else 0
        return c

    # ---- the kinds ----
    def run(self, rng, kind):
        c = self.build(rng, kind)
        me, last = self.recs[0], self.recs[-1]
        getattr(self, 'do_' + kind)(c, rng, me, last)
        c['end'] = self.seed
        return c

    def do_save(self, c, rng, me, last):
        c['type'], c['bonus'] = rng.randrange(5), rng.choice([0, 0, 2, -3])
        c['out'] = self.call(0x08576, me, c['type'], c['bonus'] & 0xFFFF) & 255

    def do_speed(self, c, rng, me, last):
        c['out'] = self.call(0x0A63F, me) & 255

    def do_taunt(self, c, rng, me, last):
        self.call(0x06CF5, me)
        c['out'] = [self.effects(p) for p in self.recs]
        c['lure'] = self.far(0xB45B) == me

    def effects(self, at):
        out, p = [], self.lfar(at + EFFECTS)
        while p:
            out.append(self.r(p)[0])
            p = self.lfar(p + 5)
        return out

    def do_begin(self, c, rng, me, last):
        c['round'] = rng.choice([0, 1])
        self.wb(0xAE4C, c['round'])
        self.call(0x24D64, me)
        d = self.r(self.combs[0], 0x18)
        c['out'] = [d[0], d[1], d[2], struct.unpack_from('<h', d, 3)[0], d[5], d[7], d[9], *self.r(me + 0x190, 2)]

    def do_lead(self, c, rng, me, last):
        self.call(0x29B32)
        c['out'] = [self.r(p + 0x18C)[0] for p in self.recs]

    def do_worth(self, c, rng, me, last):
        c['spell'], c['side'] = rng.randrange(1, 139), rng.choice([0, 1])
        c['out'] = self.call(0x2902C, last, c['spell'], c['side']) & 255

    def do_weapon(self, c, rng, me, last):
        guard = [rng.choice([0, 0, 1]), rng.choice([0, 0, 1, 2, 3]), rng.choice([0, 0, 1]), rng.choice([0, 0, 1, 2])]
        self.wb(0xACA8, *guard)
        c['guard'], c['out'], p = guard, [], self.lfar(me + ITEMS)
        while p:
            c['out'].append(self.call(0x2F081, me, p) & 255)
            p = self.lfar(p)

    def do_morale(self, c, rng, me, last):
        self.call(0x2EF27, last)
        d = self.r(self.combs[-1], 0x18)
        c['out'] = [d[0x15], self.b(0xC2DE)]

    def do_place(self, c, rng, me, last):
        c['sides'] = rng.choice([0, 0, 1, 2, 5, 0x0F, 0x20, 0x20])
        if c['sides'] == 0x20 and sum(self.r(p + SIDE)[0] for p in self.recs) > 6:
            c['sides'] = 0x0F  # the dragon has six parts; a seventh enemy would keep a stale square (no script has one)
        self.wb(0xC2E7, c['sides'], 0)
        self.wb(0xC5D3, 0)
        self.call(0x2D554)
        slots = []
        for k in range(1, len(self.recs) + 1):
            p = self.far(0xB2F8 + 4 * k)
            d = self.r(DS * 16 + 0xC3F1 + 6 * k, 6)
            if p in self.recs:
                slots.append([self.recs.index(p), d[0], d[2], d[5]])
        cells = self.r(self.arena + 9, 1250)
        c['out'] = slots
        c['cells'] = [[i, v] for i, v in enumerate(cells) if v != 0x17]
        c['faces'] = [self.r(p + 0xA)[0] for p in self.combs]

    def do_ground(self, c, rng, me, last):
        c['bits'] = rng.choice([0, 0x10, 0x20, 0x40, 0x70, 4, 2, 0x80, 0x60, 0x14])
        c['cls'] = self.ground(c['bits'])
        self.call(0x2C869)
        c['out'] = [[i, v] for i, v in enumerate(self.r(self.arena + 9, 1250)) if v != 0x45]

    def ground(self, bits):
        """0x2C473 answers the terrain bits of the party's square: scripted."""
        self.bits = bits
        if not hasattr(self, '_ground'):
            self._ground = self.uc.hook_add(UC_HOOK_CODE, self.hook, lambda *_: self.bits, linear(0x2C473), linear(0x2C473))
        return bits

    def do_back(self, c, rng, me, last):
        c['out'] = self.call(0x274EF, me, last) & 255

    def do_attacks(self, c, rng, me, last):
        self.uc.mem_write(last + STATUS, b'\0\0')
        self.uc.mem_write(last + 0x18B, b'\1')
        hp = rng.randint(1, 90)
        self.uc.mem_write(last + 0x198, bytes([hp]))
        c['targetHp'], c['behind'] = hp, rng.choice([0, 0, 1])
        done = self.take(16)
        self.call(0x26177, me, last, c['behind'], done, 0, 0)
        c['out'] = [self.r(last + 0x198)[0], self.r(last + STATUS)[0], self.r(last + 0x18B)[0], *self.r(me + 0x190, 2), self.b(0xBCDF), self.b(0xBCE0),
                    self.b(0xB2EF), self.b(0xB2F0), self.r(done)[0]]

    def do_turn(self, c, rng, me, last):
        self.call(0x25E77, me)
        c['out'] = [[self.r(p + STATUS)[0], self.r(p + 0x18B)[0], self.r(q + 0x11)[0]] for p, q in zip(self.recs, self.combs)]

    def lure(self, c, rng):
        c['lure'] = rng.randrange(1, len(self.recs))
        self.wfar(0xB45B, self.recs[c['lure']])

    def aimed(self, c, rng, at):
        """Whom it attacked last: somebody, or nobody."""
        c['other'] = rng.choice([-1, rng.randrange(len(self.recs))])
        self.wp(self.combs[self.recs.index(at)] + 0xB, self.recs[c['other']] if c['other'] >= 0 else 0)

    def target(self, at):
        p = self.lfar(self.combs[self.recs.index(at)] + 0xB)
        return self.recs.index(p) if p in self.recs else -1

    def do_pick(self, c, rng, me, last):
        self.lure(c, rng)
        self.aimed(c, rng, me)
        c['args'] = [rng.choice([1, 3, 8, 0xFF]), rng.choice([0, 1]), rng.choice([0, 1]), rng.choice([0, 0, 1])]
        found = self.call(0x28AFE, me, *c['args']) & 255
        c['out'] = [found, self.target(me)]

    def spells(self, *shapes):
        return [k for k in range(1, 127) if self.b(0x27F0 + 0x16 * k) & 15 in shapes]

    def do_area(self, c, rng, me, last):
        self.wfar(0xC57C, self.take(0xAB2))
        self.aimed(c, rng, me)
        c['spell'] = rng.choice([s for s in self.spells(9, 10, 11)] + [0x57, 0x33, 0x2F, 0x73, 0x22, 0x65])
        at = self.take(16)
        found = self.call(0x2960A, c['spell'], at) & 255
        c['out'] = [found, *(struct.unpack('<2h', self.r(at + 4, 4)) if found else (0, 0))]

    def do_hits(self, c, rng, me, last):
        self.wfar(0xC57C, self.take(0xAB2))
        self.aimed(c, rng, me)
        c['spell'] = rng.choice(self.spells(*rng.choice([(0,), (1, 2, 3), (4, 5, 6, 7), (9, 10, 11), (9, 10, 11), (15,)])) or [0x57])
        found = self.take(16)
        self.call(0x26CD8, c['spell'], 1, found)
        ok = self.r(found)[0]
        hit = [self.far(0xC5DF + 4 * k) for k in range(1, self.b(0xC6F4) + 1)] if ok else []
        c['out'] = [ok, [self.recs.index(p) for p in hit], self.b(0xC280) if ok else 0]

    def do_order(self, c, rng, me, last):
        self.call(0x22847)
        order = [self.far(0xBD99 + 4 * k) for k in range(1, len(self.recs) + 2)]
        c['out'] = [self.recs.index(p) for p in order if p]

    def do_flee(self, c, rng, me, last):
        c['sides'] = rng.choice([0, 0, 0, 1, 0x20])
        self.wb(0xC2E7, c['sides'], 0)
        self.call(0x25B86, me)
        c['out'] = [*self.r(me + STATUS), self.r(me + 0x18B)[0], *self.r(self.combs[0], 2), self.r(self.combs[0] + 3)[0]]

    def do_age(self, c, rng, me, last):
        limits = struct.unpack('<7H', self.r(DS * 16 + 0x58D8, 14))
        c['ages'] = []
        for p in self.recs:
            race = rng.randrange(1, 7)
            age = limits[race] + rng.choice([-50, -11, -10, -9, 0, 1, 20])
            self.uc.mem_write(p + 0x58, struct.pack('<H', race))
            self.uc.mem_write(p + 0x52, struct.pack('<H', age))
            c['ages'].append([race, age])
        self.call(0x2252F)
        c['out'] = [self.r(p + STATUS)[0] for p in self.recs]

    def do_step(self, c, rng, me, last):
        c['args'] = [rng.randrange(1, 6), rng.randrange(8)]
        row, forced = rng.randrange(1, 5), rng.choice([0, 0, 0, 1])
        c['row'], c['forced'] = row, forced
        self.uc.mem_write(self.combs[0] + 0x16, bytes([row]))
        self.uc.mem_write(self.combs[0] + 0x11, bytes([forced]))
        edge = self.take(16)
        c['out'] = [self.call(0x2E248, me, *c['args'], edge) & 255, self.r(edge)[0]]

    def do_act(self, c, rng, me, last):
        for p in self.recs:                              # nothing memorised: the casting is the spells' oracle
            self.uc.mem_write(p + 0xCE, bytes(0x89))
        self.lure(c, rng)
        self.aimed(c, rng, me)
        self.uc.mem_write(me + 0x18C, b'\1')
        self.uc.mem_write(self.combs[0] + 0x16, b'\1')
        self.call(0x2DE10, me)
        squares = []
        for k in range(1, len(self.recs) + 1):
            d = self.r(DS * 16 + 0xC3F1 + 6 * k, 6)
            squares.append([d[0], d[2], d[5]])
        c['out'] = [[self.r(p + STATUS)[0], self.r(p + 0x18B)[0], self.r(p + 0x198)[0], *self.r(p + 0x190, 2)] for p in self.recs]
        c['combs2'] = [[d[0], d[3], d[7], d[8], d[9], d[0xA], d[0x10], d[0x13], d[0x15]] for d in (self.r(q, 0x18) for q in self.combs)]
        c['squares'], c['aim'] = squares, self.target(me)

    def do_bundle(self, c, rng, me, last):
        """0x4A32B on a pile's first item, as its one caller 0x4A51B gives it. Bytes 0x36..0x38 are the same throughout: the
        program compares them with themselves (original-bugs.md)."""
        same, pile = [rng.choice([0, 0, 1, 2]), rng.choice([0, 5]), 0], []
        for _ in range(rng.randint(1, 7)):
            b = bytearray(0x3D)
            b[0x28], b[0x2C], b[0x36:0x39] = 5, 10, bytes(same)
            b[0x35] = rng.choice([0, 1, 20, 20, 100, 200, 255])
            if rng.random() < 0.3:
                b[rng.choice([0x28, 0x29, 0x2A, 0x2B, 0x2C, 0x2D, 0x30, 0x31, 0x34])] ^= 1
            pile.append(b)
        c['before'] = [b.hex() for b in pile]
        at = [self.take(0x3D) for _ in pile]
        for k, b in enumerate(pile):
            self.uc.mem_write(at[k], bytes(b))
            self.wp(at[k], at[k + 1] if k + 1 < len(at) else 0)
        self.wfar(0xB1E7, at[0])
        self.call(0x4A32B, at[0])
        c['out'], p = [], self.far(0xB1E7)
        while p:
            c['out'].append([at.index(p), self.r(p + 0x35)[0]])
            p = self.lfar(p)

    def do_after(self, c, rng, me, last):
        share = rng.choice([0, 100])
        self.wfar(0xB1E7, 0)
        self.uc.mem_write(DS * 16 + 0xB1DB, bytes(12))
        self.uc.mem_write(DS * 16 + 0xAE4F, struct.pack('<I', share))
        self.wb(0xC7DF, 0)
        c['share'] = share
        self.call(0x4A8B3)
        self.call(0x4B4D0)
        pile, p = [], self.far(0xB1E7)
        while p:
            d = self.r(p, 0x3D)
            pile.append([d[0x28], d[0x29], d[0x30], d[0x35], d[0x34]])
            p = self.lfar(p)
        c['left'], c['pile'] = list(self.log), pile
        c['money'] = list(struct.unpack('<3I', self.r(DS * 16 + 0xB1DB, 12)))
        c['shareAfter'] = struct.unpack('<i', self.r(DS * 16 + 0xAE4F, 4))[0]
        c['flags'] = [self.b(x) for x in (0xB7A7, 0xC7DE, 0xAF3F, 0xC7DF, 0xB1DA)] + [self.r(self.world + 0x15)[0]]
        c['out'] = [[self.r(p + STATUS)[0], self.r(p + 0x18B)[0], self.r(p + 0x198)[0], struct.unpack('<I', self.r(p + 0x44, 4))[0]] for p in self.recs]


# Cases beyond the usual 120 that once found a fault (the pile's joining; a rooted defender's facing). act 31 found the acid.
FOUND = {'after': [122], 'act': [232]}


def shard(job):
    path, folder, kinds, count = job
    p, out = Program(path, folder), []
    for kind in kinds:
        bad = 0
        for i in [*range(count), *(k for k in FOUND.get(kind, []) if k >= count)]:
            try:
                out.append(p.run(random.Random('%s %d' % (kind, i)), kind))
            except Exception as e:  # noqa: BLE001
                bad += 1
                if bad < 3:
                    print(kind, i, repr(e)[:200], flush=True)
        if bad:
            print(kind, bad, 'cases failed', flush=True)
    return out


def main(argv):
    count = int(argv[3]) if len(argv) > 3 else 120
    jobs = [(argv[0], argv[1], KINDS[k::4], count) for k in range(4)]
    with multiprocessing.Pool(4) as pool:
        cases = [c for part in pool.map(shard, jobs) for c in part]
    with open(argv[2], 'w') as f:
        json.dump({'program': 'dqk 1.1', 'cases': cases}, f, separators=(',', ':'))
    print({k: sum(c['kind'] == k for c in cases) for k in KINDS})


if __name__ == '__main__':
    main(sys.argv[1:])
