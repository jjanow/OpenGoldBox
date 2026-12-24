#!/usr/bin/env python3
"""The Dark Queen of Krynn v1.1: the rules every part of the game shares (docs/re/dqk-routine-ledger.md "Common rules" and level drain),
run by the program itself (unicorn), for GoldBox.Core's DqkCommonProgramTests.

Usage: python3 -P dqk_common_oracle.py FLAT.EXE GAMEDIR OUT.json.gz [COUNT] [KIND...]

The creatures, the map and the emulator are dqk_fight_oracle.py's. Kinds, by file offset of DQK.EXE:
trigger 0x07202 with 0x07059, 0x0975D (which handlers run on whom, all 25 classes, each once with every effect), member 0x083D0,
strike 0x08461 with 0x0881A, away 0x08759, fall 0x08856, clouds 0x09507 with 0x09456, pool 0x50A0E, helpless 0x0A5F9,
gear 0x0A7C2 (0x09BF6, 0x09E4E, 0x0AC2D on every weapon and armour type), numbers 0x0ACA4, 0x0AD48, 0x0ADD9, 0x0AE53, 0x0AC2D,
effect 0x53775 (whole handlers over 0x53D69, 0x4DE90, 0x4DF31, 0x4DF87, 0x4DFAF, 0x4E5FE, 0x4E664, 0x4EBC5),
drain 0x4F66D with 0x4F41D (through 101 and 102), use 0x5ED25 with 0x59AEE, letgo 0x5D950, trade 0x5E808 with 0x5FB6F.
Trapped: texts (0x0B11C is written down), pictures, sounds, waits; in trigger, member and strike the handlers 0x53775 are written down
and change the roll by ROLLS; in use the pick 0x5C360 and the cast 0x5B73B, in letgo the question 0x0E5D4, in trade the pick 0x60695.
Three processes. The output holds made-up creatures and the game's answers, nothing from its files.
"""
import gzip
import json
import multiprocessing
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dqk_fight_oracle as fight  # noqa: E402
from dqk_fight_oracle import COMB, DS, EFFECTS, ITEMS, SIDE, STACK, STATUS, TILES, WEAPON, linear, sparse  # noqa: E402
from unicorn import UC_HOOK_CODE, UC_HOOK_INTR  # noqa: E402
from unicorn.x86_const import UC_X86_REG_AX, UC_X86_REG_DS, UC_X86_REG_DX, UC_X86_REG_SP, UC_X86_REG_SS  # noqa: E402

KINDS = ['trigger', 'member', 'strike', 'away', 'fall', 'clouds', 'pool', 'helpless', 'gear', 'numbers', 'effect', 'drain', 'use', 'letgo', 'trade']
REAL = {0x07202, 0x0A7C2, 0x0B11C}                       # what the fight's oracle silences and this one runs or writes down
ROLLS = {1: 2, 2: -5, 26: -30, 25: -4, 69: 3, 37: -128, 207: 5}
AURAS = [0x15, 0x2D, 0x2E, 0x31]
DROPS = [3, 11, 21, 23, 27, 30, 31, 35, 52, 77, 106, 107, 111, 118, 178, 6, 53, 25, 1, 77]
# handlers over the shared helpers; the others are the effects' lane's
HANDLERS = [64, 86, 139, 88, 132, 199, 18, 28, 40, 57, 61, 63, 73, 76, 79, 92, 95, 98, 123, 135, 138, 141, 142, 143, 158, 165, 173, 6, 93, 49, 41, 60,
            103, 125, 193, 66, 67, 80, 81, 82, 149, 169, 187, 197]
PENDING = [0, 0x0B, 0x22, 0x23, 0x34, 0x35, 0x37, 0x44, 0x6F]
SPELLS = 0x27E9


class Program(fight.Program):
    def __init__(self, path, folder):
        fight.QUIET = [a for a in fight.QUIET if a not in REAL]
        fight.SCATTER.update(clouds=TILES, pool=TILES + [0x1F] * 6)
        super().__init__(path, folder)
        self.cdecl(0x0B11C, self.line)
        self.cdecl(0x0D324, self.line)
        self.cdecl(0x24864, lambda *_: 0)                # the fight's screen drawn again
        self.traps = {}
        self.uc.hook_add(UC_HOOK_INTR, self.dos)
        self.call(0x52E42)                               # fills the handlers' table DS:BEE8, once at the start of a fight or a game
        self.data = bytes(self.uc.mem_read(DS * 16, len(self.data)))
        for at in (0x0A7C2, 0x53775, 0x5C360, 0x5B73B, 0x60695, 0x0E5D4, 0x59C97):
            self.uc.hook_add(UC_HOOK_CODE, self.maybe, at, linear(at), linear(at))

    def dos(self, uc, number, *_):
        assert number == 0x21 and uc.reg_read(UC_X86_REG_AX) >> 8 == 6, 'interrupt %X' % number      # the bell

    def cdecl(self, at, f):
        self.uc.hook_add(UC_HOOK_CODE, self.hook, f, linear(at), linear(at))

    def alloc(self, offset, segment, size, *_):
        """An offset no other block has: the copy 0x058E6 compares offsets alone and leaves out a block copied onto its own."""
        super().alloc(offset, segment, size)
        at = self.lfar(segment * 16 + offset)
        self.uc.mem_write(segment * 16 + offset, struct.pack('<2H', 0x10, (at >> 4) - 1))
        return 1

    def maybe(self, uc, a, s, at):
        if at in self.traps:
            self.hook(uc, a, s, self.traps[at])

    def line(self, o, s, *_):
        t = self.r(s * 16 + o, 60)
        self.said.append(t[:t.index(0)].decode('latin1'))
        return 0

    def words(self, n):
        sp = STACK * 16 + self.uc.reg_read(UC_X86_REG_SP)
        return struct.unpack('<%dH' % n, self.r(sp + 4, 2 * n))

    # ---- the case's own additions to the scene
    def build(self, rng, kind):
        self.said, self.traps = [], {}
        self.uc.reg_write(UC_X86_REG_DS, DS)             # a case that failed may have left others
        self.uc.reg_write(UC_X86_REG_SS, STACK)
        c = super().build(rng, kind)
        c['fx'], c['pokes'], c['globals'], c['more'] = [None for _ in self.recs], [], [], [None for _ in self.recs]
        if kind not in ('gear', 'trade'):                # the port's recalculation is silent there too
            self.traps[0x0A7C2] = lambda *_: 0
        return c

    def poke(self, c, i, off, *v):
        for k, x in enumerate(v):
            self.uc.mem_write(self.recs[i] + off + k, bytes([x & 255]))
            c['pokes'].append([i, off + k, x & 255])

    def glob(self, c, off, v):
        self.uc.mem_write(self.world + off, bytes([v & 255]))
        c['globals'].append([off, v & 255])

    def give(self, c, i, nodes):
        """Effects in place of the ones the creature had: id, duration, param, "its going runs the handler"."""
        c['fx'][i] = [list(n) for n in nodes]
        at = [self.take(9) for _ in nodes]
        for k, (e, d, p, r) in enumerate(nodes):
            self.uc.mem_write(at[k], struct.pack('<BHBB', e, d, p, r))
            self.wp(at[k] + 5, at[k + 1] if k + 1 < len(at) else 0)
        self.wp(self.recs[i] + EFFECTS, at[0] if at else 0)

    def carry(self, c, i, items):
        """Items in place of the ones it had. An item with scrolls (a bundle) is a pair (item, scrolls)."""
        def chain(own, link=0, bundle=None):
            off = 0 if bundle is None else 8             # as alloc: the last scroll is copied over its bundle
            at = [self.take(0x45) + off for _ in own]
            for k, b in enumerate(own):
                self.uc.mem_write(at[k], bytes(b))
                self.wp(at[k] + link, at[k + 1] if k + 1 < len(at) else 0)
            return at
        at = chain([b for b, _ in items])
        for p, (_, scrolls) in zip(at, items):
            if scrolls:
                self.wp(p + 0x39, chain(scrolls, 0x39, p)[0])
        self.wp(self.recs[i] + ITEMS, at[0] if at else 0)
        c['more'][i] = [[bytes(b).hex(), [bytes(s).hex() for s in scrolls]] for b, scrolls in items]
        return at

    def list(self, at, link=0):
        """An item list, or (link 0x39) the scrolls of a bundle."""
        out, p = [], self.lfar(at)
        while p:
            b = self.r(p, 0x3D)
            out.append([b[0x28:0x39].hex(), [x[0] for x in self.list(p + 0x39, 0x39)] if b[0x28] == 0x49 else []])
            p = self.lfar(p + link)
        return out

    def nodes(self, i):
        out, p = [], self.lfar(self.recs[i] + EFFECTS)
        while p:
            out.append(list(struct.unpack('<BHBB', self.r(p, 5))))
            p = self.lfar(p + 5)
        return out

    def who(self, at):
        return self.recs.index(at) if at in self.recs else -1

    def cells(self, c, rng):
        c['cells2'] = dict(pending=rng.choice(PENDING), element=rng.choice([0, 1, 2, 4, 8, 9, 0x40, 0x80, 0xC0, 0x88]), damage=rng.choice([0, 1, 7, 30]),
                           roll=rng.randrange(1, 21), attack=rng.randrange(1, 21), spell=rng.choice([0, 0, 1, 15, 38, 51, 80, 87]), dice=rng.randrange(1, 5))
        v = c['cells2']
        self.wb(0xB181, v['pending'])
        self.wb(0xBEBD, v['element'])
        self.wb(0xAE55, v['damage'], 0)
        self.wb(0xB2E7, v['roll'])
        self.wb(0xBEC5, v['attack'])
        self.wb(0xB2EA, v['spell'])
        self.wb(0xB7F4, v['dice'])
        self.wb(0xB182, 0)
        self.wb(0xBCDF, 3)

    def cells_after(self):
        return [self.b(0xB181), self.b(0xBEBD), self.w(0xAE55), self.b(0xB2E7), self.b(0xBEC5), self.b(0xBCDF)]

    def handlers(self):
        calls = []

        def ran(ident, o, s, no, ns, removed, *_):
            calls.append([ident & 255, self.who(s * 16 + o), self.r(ns * 16 + no + 3)[0], removed & 255])
            self.wb(0xBEC5, self.b(0xBEC5) + ROLLS.get(ident & 255, 0))
            return 0
        self.traps[0x53775] = ran
        return calls

    # ---- the kinds
    def do_trigger(self, c, rng, me, last):
        k = self.index
        c['cls'], c['mode'] = k % 26, 5 if rng.random() < 0.75 else rng.choice([1, 2])
        everything = list(range(1, 216))
        rng.shuffle(everything)
        for i in range(len(self.recs)):
            self.poke(c, i, 0xCC, 0)                     # magic resistance rolls: 0x06FDD has its own proof
            own = everything if i == 0 and k < 52 else rng.sample(everything, 110) if i == 0 else rng.sample(everything, 12) + [a for a in AURAS if rng.random() < 0.5]
            if i == 0 and k >= 26:
                own = [e for e in own if e not in AURAS]
            self.give(c, i, [(e, 0, rng.randrange(256), 0) for e in own])
        self.cells(c, rng)
        self.wb(0xAE57, c['mode'], 0)
        while c.setdefault('other', -1) < 0:
            self.aimed(c, rng, me)
        cell, calls = self.take(4), self.handlers()
        self.wp(cell, me)
        self.call(0x07202, c['cls'], cell)
        c['out'] = [calls, self.cells_after()]

    def odds(self, rng, *ids):
        return [(e, 0, rng.randrange(256), rng.choice([0, 0, 1])) for e in ids if rng.random() < 0.3]

    def do_member(self, c, rng, me, last):
        c['bonus'], c['high'] = rng.choice([rng.randrange(20, 60), rng.randrange(256)]), rng.choice([0, 1])
        self.give(c, 0, self.odds(rng, 25, 69, 37, 207, 1))
        self.wb(0xC6B9, c['high'])
        calls = self.handlers()
        hit = self.call(0x083D0, me, c['bonus']) & 255
        c['out'] = [calls, hit, self.b(0xC6B9), self.b(0xBEC5)]

    def do_strike(self, c, rng, me, last):
        c['ac'], c['high'] = rng.randrange(35, 75), rng.choice([0, 1])
        self.glob(c, 1, rng.choice([0, 0, 1, 3, 0xFE]))
        self.glob(c, 0x2F, rng.choice([0, 0, 1, 4, 0xFD]))
        self.glob(c, 0x27, rng.randrange(7))
        self.poke(c, 0, SIDE, rng.choice([0, 1]))
        self.give(c, 0, self.odds(rng, 25, 1, 25, 26, 2, 25))
        self.give(c, len(self.recs) - 1, self.odds(rng, 25, 69, 37, 207, 25))
        self.wb(0xC6B9, c['high'])
        calls = self.handlers()
        hit = self.call(0x08461, me, last, c['ac']) & 255
        c['out'] = [calls, hit, self.b(0xC6B9), self.b(0xBEC5), self.nodes(0), self.nodes(len(self.recs) - 1)]

    def everyone(self):
        return [[*self.r(p + STATUS), self.r(p + SIDE)[0], self.r(p + 0x18B)[0], self.r(p + 0x198)[0]] for p in self.recs]

    def do_away(self, c, rng, me, last):
        c['status'] = rng.choice([3, 3, 4, 6])
        self.traps[0x53775] = lambda *_: 0
        self.give(c, 0, self.odds(rng, *DROPS))
        self.poke(c, 0, 0x18B, rng.choice([1, 1, 1, 0]))
        self.call(0x08759, me, c['status'], DS * 16 + 0x5BAC)
        sizes = [self.r(DS * 16 + 0xC3F1 + 6 * k + 5)[0] for k in range(1, len(self.recs) + 1)]
        d = self.r(self.combs[0], 0x18)
        c['out'] = [self.everyone(), self.nodes(0), sizes, [d[0], d[3], d[7], d[8]], [self.r(DS * 16 + 0xB7FD + y * 50 + x)[0] for x, y in c['places']]]

    def do_fall(self, c, rng, me, last):
        calls = self.handlers()
        self.give(c, 0, self.odds(rng, *DROPS, 77, 77, 3))
        self.poke(c, 0, 0x9B, rng.choice([0xB3, 0xB3, 0x80]))
        self.poke(c, 0, SIDE, 1)
        self.call(0x08856, me)
        c['out'] = [calls, self.nodes(0), self.everyone()[0]]

    def clouds(self, c, rng, count):
        """Made-up clouds laid one after the other and bodies: the ground under each cell kept, as 0x57E4B and 0x50A0E leave it."""
        cells = bytearray(self.r(self.arena + 9, 1250))
        c['clouds'], c['bodies'], head = [], [], 0
        for k in range(rng.choice([0, 0, 1, 2])):
            x, y = rng.randrange(20, 30), rng.randrange(8, 16)
            at = DS * 16 + 0xC526 + 9 * (k + 1)
            self.wp(at, self.recs[k])
            self.uc.mem_write(at + 4, struct.pack('<HHB', x, y, cells[y * 50 + x]))
            c['bodies'].append([k, x, y, cells[y * 50 + x]])
            cells[y * 50 + x] = 0x1F
        self.wb(0xC5D3, len(c['bodies']))
        dirs = self.r(DS * 16 + 0x6341, 10)
        dx, dy = (struct.unpack('9b', self.r(DS * 16 + a, 9)) for a in (0x6189, 0x6192))
        laid = []
        for _ in range(count):
            x, y, kind = rng.randrange(21, 29), rng.randrange(9, 15), rng.choice([0x1B, 0x1C, 0x1D, 0x46])
            node = bytearray(0x21)
            node[0x1C], node[0x1D], node[0x1E], node[0x20] = x, y, rng.choice([0, 1, 2, 3, 9, 0xFF]), kind
            for i in range(1, 10):
                cx, cy = x + dx[dirs[i]], y + dy[dirs[i]]
                node[8 + i] = cells[cy * 50 + cx] if cells[cy * 50 + cx] not in (0x1B, 0x1C, 0x1D, 0x46) else 0x17
                node[0x12 + i] = int(kind != 0x46 and rng.random() < 0.7 or kind == 0x46 and dirs[i] == 8)
                if self.r(DS * 16 + 0x6197 + 4 * node[8 + i])[0] == 0xFF:
                    node[0x12 + i] = 0                   # 0x57E4B and 0x50A0E lay nothing on a wall
                if node[0x12 + i]:
                    cells[cy * 50 + cx] = kind
            laid.insert(0, node)
        at = [self.take(0x21) for _ in laid]
        for k, node in enumerate(laid):
            self.uc.mem_write(at[k], bytes(node))
            self.wp(at[k], self.recs[0])
            self.wp(at[k] + 4, at[k + 1] if k + 1 < len(at) else 0)
            c['clouds'].append([node[0x1C], node[0x1D], node[0x1E], node[0x20], list(node[9:18]), list(node[0x13:0x1C])])
        self.wfar(0xC2D6, at[0] if at else 0)
        self.uc.mem_write(self.arena + 9, bytes(cells))
        c['cells'] = [[i, v] for i, v in enumerate(cells) if v != 0x17]

    def clouds_after(self):
        out, p = [], self.far(0xC2D6)
        while p:
            n = self.r(p, 0x21)
            out.append([self.who(self.lfar(p)), n[0x1C], n[0x1D], n[0x1E], n[0x20], [g if u else 0 for g, u in zip(n[9:18], n[0x13:0x1C])], list(n[0x13:0x1C])])
            p = self.lfar(p + 4)
        return [out, [[i, v] for i, v in enumerate(self.r(self.arena + 9, 1250)) if v != 0x17]]

    def do_clouds(self, c, rng, me, last):
        self.clouds(c, rng, rng.randrange(0, 5))
        c['flag'] = rng.choice([0, 0, 1])
        self.call(0x09507, c['flag'])
        c['out'] = [*self.clouds_after(), self.said]

    def do_pool(self, c, rng, me, last):
        self.clouds(c, rng, rng.choice([0, 0, 1, 2]))
        c['at'] = []
        for _ in range(rng.choice([1, 2, 5])):
            x, y = rng.randrange(20, 30), rng.randrange(8, 16)
            ground = self.r(self.arena + 9 + y * 50 + x)[0]
            if self.r(DS * 16 + 0x6197 + 4 * ground)[0] == 1:  # its one caller 0x50BC8 asks for plain floor
                c['at'].append([x, y])
                self.call(0x50A0E, x, y, last)
        c['out'] = self.clouds_after()

    def do_helpless(self, c, rng, me, last):
        self.give(c, 0, [(e, 0, 0, 0) for e in [31, 51, 52, 53, *range(1, 216, 7)] if rng.random() < 0.15])
        c['out'] = self.call(0x0A5F9, me) & 255

    def do_gear(self, c, rng, me, last):
        k = self.index
        weapon = [t for t in range(1, 0x4B) if self.types[16 * t] == 0]
        rest = [t for t in range(1, 0x4B) if self.types[16 * t] in (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12)]
        self.poke(c, 0, 0x58, rng.choice([0, 1, 5, k % 7]))
        self.poke(c, 0, 0x79, rng.randrange(1, 26))
        self.poke(c, 0, 0x84, rng.choice([0, 1, 50, 51, 75, 76, 90, 91, 99, 100]))
        self.poke(c, 0, 0x7F, rng.randrange(1, 27))
        self.poke(c, 0, 0x87, rng.randrange(38, 60))
        self.poke(c, 0, 0xBB, 50)
        types = [weapon[k % len(weapon)], *rng.sample(rest, rng.randrange(0, 6)), *([0x1E, 0x1F] if rng.random() < 0.4 else [])]
        items, slots = [], set()
        for t in types:
            b = bytearray(0x3D)
            b[0x28], b[0x30], b[0x31], b[0x32] = t, rng.choice([0, 0, 1, 2, 5, 0xFF]), rng.choice([0, 0, 1, 2]), int(self.types[16 * t] not in slots)
            slots.add(self.types[16 * t])
            b[0x2C], b[0x35] = rng.choice([1, 10, 50]), rng.choice([0, 0, 20]) if t in (0x1E, 0x1F) else 0
            items.append((b, []))
        self.carry(c, 0, items)
        self.call(0x0A7C2, me)
        c['out'] = self.r(me + 0x44, fight.REC - 0x44).hex()

    def do_numbers(self, c, rng, me, last):
        c['out'] = []
        rows = [(s, x, 10) for s in range(1, 26) for x in ([0, 1, 50, 51, 75, 76, 90, 91, 99, 100] if s == 18 else [0])]
        for s, x, d in rows[self.index::120] + [(10, 0, self.index % 30)]:
            self.uc.mem_write(me + 0x79, bytes([s]))
            self.uc.mem_write(me + 0x84, bytes([x]))
            self.uc.mem_write(me + 0x7F, bytes([d]))
            v = [self.call(at, me) for at in (0x0AC2D, 0x0ACA4, 0x0AD48, 0x0ADD9, 0x0AE53)]
            c['out'].append([s, x, d, *(b & 255 for b in v[:4]), v[4]])

    def do_effect(self, c, rng, me, last):
        c['id'] = HANDLERS[self.index % len(HANDLERS)]
        c['removed'] = int(rng.random() < 0.1)
        self.cells(c, rng)
        while c.setdefault('other', -1) < 0:
            self.aimed(c, rng, me)
        for i in range(len(self.recs)):
            self.poke(c, i, 0xCC, 0)
        self.poke(c, 0, 0x58, rng.choice([1, 7, 7]))
        self.poke(c, 0, 0x91, rng.randrange(0, 14))
        mine = [(c['id'], 0, rng.randrange(1, 120), 0)] + [n for n in self.odds(rng, 0x58, 0x18, 0x96) if n[0] != c['id']]
        self.give(c, 0, mine)
        if c['other']:
            self.give(c, c['other'], [(e, 0, rng.choice([1, 3, 10, 0xFF]), 0) for e in (0x92, 0x37, 0x34, 0x76, 0x8F) if rng.random() < 0.25])
        # the current creature is the one that strikes: it may shoot, and stands where the scene put it
        who = rng.choice([0, len(self.recs) - 1])
        c['current'] = who
        self.wfar(0xAD67, self.recs[who])
        items = []
        if rng.random() < 0.8:
            kinds = rng.choice([[5], [0x2B, 0x1E], [0x2C, 0x1F], [0x29], [0x2A, 0x1E], [rng.randrange(1, 0x46)]])
            for t in kinds:
                b = bytearray(0x3D)
                b[0x28], b[0x30], b[0x32], b[0x35], b[0x2B] = t, rng.choice([0, 1, 2, 3, 4, 5]), 1, 20 if t in (0x1E, 0x1F) else 0, rng.choice([0, 0, 0x79, 0xA2])
                items.append((b, []))
            c['equipped'] = [self.types[16 * t] for t in kinds]
        at = self.carry(c, who, items)
        for p, (b, _) in zip(at, items):
            slot = self.types[16 * b[0x28]]
            if slot < 13:
                self.wp(self.recs[who] + WEAPON + 4 * slot, p)
        node = self.lfar(me + EFFECTS)
        self.call(0x53775, c['id'], me, node, c['removed'])
        c['out'] = [self.everyone(), [self.nodes(i) for i in range(len(self.recs))], self.cells_after(), self.b(0xAE66)]

    def do_drain(self, c, rng, me, last):
        import dqk_party_oracle as party
        i, own = len(self.recs) - 1, self

        class Party:
            image, types, templates = own.image, own.types, b''

            def put(self, record, *_):
                own.uc.mem_write(last + 0x44, record[0x44:])

            def call(self, at, _o, _s, *args):
                low = own.call(at, last, *args)
                return own.uc.reg_read(UC_X86_REG_DX) << 16 | low
        record = bytearray(party.member(rng, Party(), True)[0])
        record[0x18B], record[0x8A], record[SIDE] = 1, 1, 0
        record[0x198] = max(1, record[0x198])
        record[0xBE] = rng.choice([0, 0, 250])
        record[0x48:0x4C] = rng.choice([bytes(4), struct.pack('<I', 9_000_000)])
        learnt = [s for s in range(1, 127) if self.w(SPELLS + 22 * s) < 4 and 1 <= self.b(SPELLS + 22 * s + 2) <= 9]  # others read past the slots
        for k in range(rng.randrange(0, 40)):
            record[0xCE + k] = rng.choice(learnt) | rng.choice([0, 0, 0, 0x80])
        if record[0xAA] and rng.random() < 0.7:          # a mage's robe and the phases of the three moons: up to two spells more
            record[0x19D] = rng.choice([1, 2, 3])
        for k in range(1, 4):
            self.glob(c, 0x1F9 + k, rng.randrange(4))
        self.uc.mem_write(last + 0x44, bytes(record[0x44:]))
        c['record'] = record[0x44:].hex()
        c['id'] = rng.choice([101, 102])
        c['other'] = i
        self.wp(self.combs[0] + 0xB, last)
        self.give(c, 0, [(c['id'], 0, 0xFF, 0)])
        self.traps[0x59C97] = lambda *_: 0
        self.seed = c['seed'] = rng.getrandbits(31)
        self.call(0x53775, c['id'], me, self.lfar(me + EFFECTS), 0)
        c['out'] = [self.r(last + 0x44, fight.REC - 0x44).hex(), self.nodes(i)]

    def scroll(self, rng, marks=0.25):
        b = bytearray(0x3D)
        b[0x28], b[0x2C] = rng.choice([0x27, 0x27, 0x28]), rng.choice([1, 25])
        spells = [rng.randrange(1, 100) for _ in range(rng.randrange(1, 4))]
        b[0x29] = 99 + len(spells)
        for k, s in enumerate(spells):
            b[0x36 + k] = s | (0x80 if rng.random() < marks else 0)
        b[0x2E] = rng.choice([100, 200])
        b[0x35] = 0
        return b

    def bundle(self, rng, marks=0.25):
        scrolls = [self.scroll(rng, marks) for _ in range(rng.randrange(2, 6))]
        b = bytearray(0x3D)
        b[0x28] = 0x49
        b[0x35] = b[0x2A] = b[0x2C] = len(scrolls)
        return b, scrolls

    def thing(self, rng):
        """An item with a power: the spells end at 137, beyond them the program reads other bytes as their rows."""
        b = bytearray(0x3D)
        b[0x28] = rng.choice([5, 0x40, 0x41, 0x3B, 0x1E])
        b[0x2C], b[0x35] = rng.choice([1, 40, 200]), rng.choice([0, 0, 1, 3, 20])
        b[0x36], b[0x37], b[0x38] = rng.choice([0, 1, 1, 2, 50]), rng.choice([0, 0x40, 0x40, *range(56, 67), 95, 97, 99, 87, 3, rng.randrange(1, 127), 0x80, 0x81, rng.randrange(0x80, 0x8A), rng.randrange(0x80, 0x8A)]), rng.choice([0, 0, 0, 0, 0x80, 0x83])
        return b

    def pack(self, c, rng, i, first):
        rest = [(self.thing(rng), []) if rng.random() < 0.6 else (self.scroll(rng), []) if rng.random() < 0.6 else self.bundle(rng) for _ in range(rng.randrange(0, 3))]
        c['item'] = rng.randrange(len(rest) + 1)
        rest.insert(c['item'], first)
        return self.carry(c, i, rest)[c['item']]

    def do_use(self, c, rng, me, last):
        kind = rng.randrange(3)
        first = (self.thing(rng), []) if kind == 0 else (self.scroll(rng, 0), []) if kind == 1 else self.bundle(rng, 0)
        for k in range(7):
            self.poke(c, 0, 0xA5 + k, 0)
            self.poke(c, 0, 0xAC + k, 0)
        level = rng.choice([None, 0, 5, 6, 6, 6])
        if level is not None:
            self.poke(c, 0, 0xA5 + level, rng.choice([1, 9, 10, 14, 20]))
        self.poke(c, 0, 0x92, 0)
        self.poke(c, 0, 0x18C, rng.choice([0, 1]))
        self.glob(c, 0x3C, rng.choice([0, 1]))
        at = self.pack(c, rng, 0, first)
        spells = [first[0][0x36 + k] for k in range(3)] if kind == 1 else [s[0x36 + k] for s in first[1] for k in range(3)]
        c['pick'] = rng.choice([s for s in spells if s] + [0]) if kind else 0
        c['mode'], c['done'], c['cast'] = rng.choice([5, 5, 2]), rng.choice([0, 1]), rng.choice([1, 1, 1, 0])
        self.wb(0xAE57, c['mode'], 0)
        done, calls = self.take(4), []
        self.uc.mem_write(done, bytes([c['done']]))

        def pick(k, how, no, ns, fo, fs, *_):
            calls.append(['pick', k & 255])
            return c['pick']

        def cast(spell, auto, _z, do, ds, *_):
            calls.append(['cast', spell & 255, auto & 255])
            self.uc.mem_write(ds * 16 + do, bytes([c['cast']]))
            return 0
        self.traps[0x5C360], self.traps[0x5B73B] = pick, cast
        self.call(0x5ED25, at, done)
        d = self.r(self.combs[0], 0x18)
        c['out'] = [calls, self.r(done)[0], self.list(me + ITEMS), [d[0], d[3], d[7], d[8]]]

    def do_letgo(self, c, rng, me, last):
        first = rng.choice([lambda: (self.thing(rng), []), lambda: (self.scroll(rng), []), lambda: self.bundle(rng)])()
        first[0][0x32] = int(rng.random() < 0.2)
        at = self.pack(c, rng, 0, first)
        asked = []

        def ask(*_):
            asked.append(1)
            return c['answer']
        c['answer'] = rng.choice([0, 1])
        self.traps[0x0E5D4] = ask
        c['out'] = [self.call(0x5D950, at) & 255, len(asked), len(self.said)]

    def do_trade(self, c, rng, me, last):
        first = (self.thing(rng), []) if rng.random() < 0.6 else self.bundle(rng)
        at = self.pack(c, rng, 0, first)
        for i in range(len(self.recs)):
            self.poke(c, i, 0x4C, *([0] * 6))
        i = len(self.recs) - 1
        others = [(self.thing(rng), []) for _ in range(rng.choice([0, 3, 14, 15, 16]))]
        self.carry(c, i, others)
        self.poke(c, i, 0x4C, *struct.pack('<H', rng.choice([0, 0, 1000, 1600, 2500, 6000])))
        self.poke(c, i, 0x79, rng.randrange(3, 26))
        self.poke(c, i, 0x84, rng.choice([0, 50, 100]))
        c['pick'] = rng.choice([i, i, i, i, -1])

        def pick(*w):
            o, s = w[4], w[5]
            self.uc.mem_write(s * 16 + o, struct.pack('<2H', 0, self.recs[i] >> 4) if c['pick'] >= 0 else bytes(4))
            return 0
        self.wfar(0xC3EB, me)
        self.traps[0x60695] = pick
        self.call(0x5E808, at)
        c['out'] = [self.list(me + ITEMS), self.list(last + ITEMS), len(self.said)]


def shard(job):
    path, folder, kinds, count = job
    p, out = Program(path, folder), []
    for kind in kinds:
        bad = 0
        for i in range(count * {'trigger': 2, 'effect': 5, 'drain': 2, 'gear': 2, 'use': 2}.get(kind, 1)):
            p.index = i
            try:
                out.append(p.run(random.Random('common %s %d' % (kind, i)), kind))
            except Exception as e:  # noqa: BLE001
                bad += 1
                if bad < 4:
                    print(kind, i, repr(e)[:300], flush=True)
        if bad:
            print(kind, bad, 'cases failed', flush=True)
    return out


def main(argv):
    count = int(argv[3]) if len(argv) > 3 else 120
    kinds = argv[4:] or KINDS
    jobs = [(argv[0], argv[1], kinds[k::3], count) for k in range(3)]
    with multiprocessing.Pool(3) as pool:
        cases = [c for part in pool.map(shard, jobs) for c in part]
    with gzip.GzipFile(argv[2], 'wb', mtime=0) as f:
        f.write(json.dumps({'program': 'dqk 1.1', 'cases': cases}, separators=(',', ':')).encode())
    print({k: sum(c['kind'] == k for c in cases) for k in KINDS})


if __name__ == '__main__':
    main(sys.argv[1:])
