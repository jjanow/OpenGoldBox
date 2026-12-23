#!/usr/bin/env python3
"""The Dark Queen of Krynn's party rules run under unicorn (docs/re/dqk-party.md): recalculation, experience, hit points, training, creation.

Usage: python3 dqk_party_oracle.py FLATDIR GAMEDIR OUT.json [--cases N]

FLATDIR holds DQK v1.1 as one linear program (DQKFLAT.EXE) and its map dqkmap.json; GAMEDIR the game (DISK1/ITEMS.DAT, DISK1/ITEM.DAT). Addresses are file
offsets of DQK.EXE. The routines run as they are; hooked: the random number 0x107DD (logged as [sides, value]), the text and page routines, yes / no
0x0E5D4, the learn list 0x5C360, the allocator 0x1068C. Every case is a made-up member (fixed seed). Kinds:
  stat 0x0A7C2, class 0x624E1, gain / loss 0x603BE, most 0x600FB, least 0x3DF5E, ready 0x0BBC5, xp 0x62B8C, train 0x3F512,
  ability 0x08AEC with 0x089FE (an ability from items and effects; Constitution's hit points), order 0x48710 (the next knight's order), create 0x3C6CA + 0x3C3E5 (age, dice, creation's training) + 0x3D593 (spells) + 0x3D9A4 (kit).
"""
import json
import os
import random
import struct
import sys

from unicorn import Uc, UC_ARCH_X86, UC_MODE_16, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_AX, UC_X86_REG_CS, UC_X86_REG_DS, UC_X86_REG_DX, UC_X86_REG_IP, UC_X86_REG_SP, UC_X86_REG_SS

DS, STACK, SENTINEL = 0x322E, 0xA000, 0xFFFF0
MEMBER, GLOBALS, TYPES, TEMPLATES, HEAP = 0xB0000, 0xB1000, 0xB2000, 0xB3000, 0xB8000
SIZE = 0x19E
COMBOS = {0: [0], 1: [1], 2: [2], 3: [3], 4: [4], 5: [5], 6: [6], 8: [0, 2], 9: [0, 2, 5], 10: [0, 4], 11: [0, 5], 12: [0, 6], 13: [2, 5], 14: [2, 6], 15: [2, 5, 6], 16: [5, 6]}
CLASSES = [[0, 2, 5, 4, 3, 8, 9, 10, 11, 13], [0, 2, 5, 6, 4, 8, 10, 9, 11, 13, 14, 15, 16], [0, 2, 5, 6, 4, 1, 8, 10, 9, 11, 13, 14, 15, 16],
           [0, 2, 6, 3, 8, 12, 14], [0, 2, 6, 4, 8, 12, 14], [0, 2, 6, 4, 8, 10, 12, 14], [0, 2, 5, 6, 4, 1, 3]]


class Program:
    def __init__(self, folder, game):
        exe = open(os.path.join(folder, 'DQKFLAT.EXE'), 'rb').read()
        self.image = exe[struct.unpack_from('<H', exe, 8)[0] * 16:]
        self.overlays = json.load(open(os.path.join(folder, 'dqkmap.json')))['overlays']
        uc = self.uc = Uc(UC_ARCH_X86, UC_MODE_16)
        uc.mem_map(0, 0x100000)
        self.segments = {}
        at = self.image.find(b'\x9a')
        while at >= 0:
            o, s = struct.unpack_from('<2H', self.image, at + 1) if at + 5 <= len(self.image) else (0, 0)
            self.segments.setdefault(s * 16 + o, s)
            at = self.image.find(b'\x9a', at + 1)
        self.types = open(os.path.join(game, 'DISK1', 'ITEMS.DAT'), 'rb').read()
        self.templates = open(os.path.join(game, 'DISK1', 'ITEM.DAT'), 'rb').read()
        self.random, self.rolls, self.said, self.answer, self.learnt = random.Random(236), [], [], 1, 0
        nothing = lambda *_: 0
        for at in (0x0B11C, 0x0D3C1, 0x0B277, 0x1042E, 0x0CA66, 0x10883, 0x12ED7, 0x5CBB0, 0x5D51C, 0x5D20E, 0x5D140, 0x3BE78, 0x05627):
            self.on(at, nothing)
        self.on(0x107DD, self.roll)
        self.on(0x0D324, lambda text, *_: self.said.append(text) or 0)
        self.on(0x0E5D4, lambda *_: self.answer)
        self.on(0x5C360, self.learn)
        self.on(0x1068C, self.alloc)
        self.reset()

    def lin(self, f):
        for o in self.overlays:
            if o['file'] <= f < o['file'] + o['size'] * 16:
                return o['new'] * 16 + f - o['file']
        return f - 0x2400

    def on(self, at, f):
        self.uc.hook_add(UC_HOOK_CODE, self.hook, f, self.lin(at), self.lin(at))

    def reset(self):
        """A fresh data segment (the program's own values) and empty blocks for every case."""
        uc = self.uc
        uc.mem_write(0, self.image)
        uc.mem_write(MEMBER, bytes(0x50000 - 0x10))
        uc.mem_write(TYPES, self.types)
        uc.mem_write(TEMPLATES, b'\xff' * 0x10EF)
        uc.mem_write(TEMPLATES + 0x11, self.templates[:0x10DE])
        for at, to in ((0xAD67, MEMBER), (0xC757, MEMBER), (0xB20F, GLOBALS), (0xAE3E, TYPES), (0xC6DE, TEMPLATES)):
            uc.mem_write(DS * 16 + at, struct.pack('<2H', 0, to >> 4))
        uc.reg_write(UC_X86_REG_DS, DS)
        uc.reg_write(UC_X86_REG_SS, STACK)
        uc.reg_write(UC_X86_REG_SP, 0xF000)
        self.heap, self.rolls, self.said = HEAP, [], []

    def hook(self, uc, _a, _s, f):
        sp = STACK * 16 + uc.reg_read(UC_X86_REG_SP)
        ip, cs, *args = struct.unpack('<8H', uc.mem_read(sp, 16))
        v = f(*args)
        uc.reg_write(UC_X86_REG_AX, v & 0xFFFF)
        uc.reg_write(UC_X86_REG_DX, v >> 16)
        uc.reg_write(UC_X86_REG_SP, uc.reg_read(UC_X86_REG_SP) + 4)
        uc.reg_write(UC_X86_REG_CS, cs)
        uc.reg_write(UC_X86_REG_IP, ip)

    def roll(self, sides, *_):
        v = self.random.randrange(sides) if sides else 0
        self.rolls.append([sides, v])
        return v

    def learn(self, _mode, _how, _where, _where2, flag, segment, *_):
        self.uc.mem_write(segment * 16 + flag, b'\1')
        return self.learnt

    def alloc(self, offset, segment, *_):
        self.heap += 0x50
        self.uc.mem_write(segment * 16 + offset, struct.pack('<2H', 0, self.heap >> 4))
        return 1

    def call(self, file, *args):
        uc, at = self.uc, self.lin(file)
        code = self.segments.get(at) or self.base(at)
        sp = uc.reg_read(UC_X86_REG_SP)
        block = struct.pack('<%dH' % (len(args) + 2), SENTINEL & 0xF, SENTINEL >> 4, *args)
        uc.mem_write(STACK * 16 + sp - len(block), block)
        uc.reg_write(UC_X86_REG_SP, sp - len(block))
        uc.reg_write(UC_X86_REG_CS, code)
        uc.reg_write(UC_X86_REG_IP, at - code * 16)
        uc.emu_start(at, SENTINEL, count=8_000_000)
        assert uc.reg_read(UC_X86_REG_CS) * 16 + uc.reg_read(UC_X86_REG_IP) == SENTINEL, hex(file)
        uc.reg_write(UC_X86_REG_SP, sp)
        return uc.reg_read(UC_X86_REG_DX) << 16 | uc.reg_read(UC_X86_REG_AX)

    def base(self, at):
        """The code segment for a routine only called from inside its overlay: the nearest one below that others are called with."""
        return max(s for s in self.segments.values() if s * 16 <= at)

    def put(self, record, items=(), effects=()):
        self.reset()
        r = bytearray(record)
        at, head = HEAP - 0x4000, 0
        for e in reversed(effects):
            self.uc.mem_write(at, e + struct.pack('<2H', 0, head))
            head, at = at >> 4, at + 16
        r[4:8] = struct.pack('<2H', 0, head)
        head = 0
        self.nodes = []
        for it in reversed(items):
            self.uc.mem_write(at, struct.pack('<2H', 0, head) + bytes(0x24) + it)
            self.nodes.insert(0, at)
            head, at = at >> 4, at + 0x40
        r[8:12] = struct.pack('<2H', 0, head)
        self.uc.mem_write(MEMBER, bytes(r))

    def record(self):
        return (bytes(0x44) + bytes(self.uc.mem_read(MEMBER, SIZE))[0x44:]).hex()

    def items(self):
        out, p = [], self.uc.mem_read(MEMBER + 8, 4)
        while any(p):
            o, s = struct.unpack('<2H', p)
            out.append(bytes(self.uc.mem_read(s * 16 + o + 0x28, 17)).hex())
            p = self.uc.mem_read(s * 16 + o, 4)
        return out

    def effects(self):
        out, q = [], self.uc.mem_read(MEMBER + 4, 4)
        while any(q):
            o, s = struct.unpack('<2H', q)
            out.append(bytes(self.uc.mem_read(s * 16 + o, 5)).hex())
            q = self.uc.mem_read(s * 16 + o + 5, 4)
        return out


ME = (0, MEMBER >> 4)


def member(r, p, plain=False):
    """A made-up member: a race, one of its class combinations, abilities, levels, experience near a level's price."""
    race = r.randrange(7)
    code = r.choice(CLASSES[race])
    d = bytearray(SIZE)
    struct.pack_into('<3H', d, 0x4C, r.randrange(500), r.randrange(50), r.randrange(50))
    d[0x58], d[0x5A], d[0x60], d[0x62] = race, code, r.randrange(2), r.choice((0, 1, 3, 4, 6, 7))
    for k in range(6):
        d[0x78 + 2 * k] = d[0x79 + 2 * k] = r.choice((r.randrange(3, 20), r.randrange(10, 19)))
    d[0x84] = d[0x85] = r.randrange(101) if d[0x79] == 18 else 0
    top = r.choice((3, 10, 14, 20, 40))
    for c in COMBOS[code]:
        d[0xA5 + c] = d[0x9E + c] = r.randrange(1, top + 1)
    if race == 6 and code < 7 and r.randrange(4) == 0:  # a human who changed class
        old = r.choice([c for c in range(7) if c != code])
        d[0xAC + old] = d[0x92] = r.randrange(1, 15)
    d[0x91] = max(d[0xA5:0xB3])
    d[0x19B] = r.randrange(1, 8) if d[0xA5] else 0
    d[0x19A] = r.randrange(1, 4) if d[0xA6] else 0
    d[0x19D] = r.randrange(1, 3) if d[0xAA] else 0
    d[0x87], d[0xBB], d[0x90], d[0xB3], d[0xB5], d[0xB7] = 40, 50, 12, 2, 1, 2
    d[0xC0], d[0x89] = r.randrange(1, 100), r.randrange(60, 200)
    d[0x198] = r.randrange(d[0x89] + 1)
    d[0xC6] = 1 if race in (3, 4, 5) else 2
    for k in range(16):
        d[0x157 + k] = r.randrange(256) & r.randrange(256)
    if d[0xA5:0xAC] != bytes(7):
        p.put(bytes(d))
        c = r.choice([c for c in range(7) if d[0xA5 + c]])
        xp = p.call(0x62B8C, *ME, min(d[0xA5 + c] + r.choice((1, 1, 2, 3)), 40), c) + r.choice((-1, 0, 0, 1000))
        struct.pack_into('<I', d, 0x44, max(0, xp))
    items = []
    if not plain:
        for _ in range(r.randrange(7)):
            n = r.randrange(1, len(p.templates) // 17)
            it = bytearray(p.templates[17 * n:17 * n + 17])
            if it[0] == 0xFF or it[0] * 16 + 16 > len(p.types):
                continue
            it[10] = r.randrange(2)     # readied
            it[12] = int(r.randrange(8) == 0)   # cursed
            if it[16] > 0x80 and it[16] != 0x81:
                it[16] = 0              # effects that start by themselves are the item lane's
            items.append(bytes(it))
    effects = [bytes((6, 0, 0, 0, 0))] if r.randrange(6) == 0 else []
    return bytes(d), items, effects


def simple(p, r, kind, routine, *args, plain=False):
    d, items, effects = member(r, p, plain)
    p.put(d, items, effects)
    before = p.items()
    v = p.call(routine, *ME, *args)
    return {'kind': kind, 'in': d.hex(), 'items': before, 'effects': [e.hex() for e in effects], 'args': args, 'rolls': p.rolls, 'result': v & 0xFFFF,
            'record': p.record(), 'after': p.items()}


def hit_points(p, r, gain):
    d, _, _ = member(r, p, True)
    held = [c for c in range(7) if d[0xA5 + c]]
    bits = [p.image[DS * 16 + 0x63FA + c] for c in range(7)]
    mask = sum(bits[c] for c in held if r.randrange(3)) or bits[held[0]]
    p.put(d)
    p.call(0x603BE, *ME, mask, len(held), int(gain))
    return {'kind': 'gain' if gain else 'loss', 'in': d.hex(), 'args': [mask, len(held)], 'rolls': p.rolls, 'record': p.record()}


def train(p, r):
    d, items, _ = member(r, p, True)
    d = bytearray(d)
    d[0x64] = int(r.randrange(12) == 0)
    hall = r.choice((0xFF, 0xFF, 0x7F, r.randrange(256)))
    p.put(bytes(d))
    p.uc.mem_write(GLOBALS + 0x30, bytes([hall]))
    p.answer, p.learnt = int(r.randrange(5) > 0), r.randrange(9, 57)
    p.call(0x3F512)
    return {'kind': 'train', 'in': d.hex(), 'args': [hall, p.answer, p.learnt], 'rolls': p.rolls, 'said': p.said, 'record': p.record()}


def order(p, r):
    d = bytearray(member(r, p, True)[0])
    for c in range(7):
        d[0xA5 + c] = d[0xAC + c] = 0
    d[0x5A], d[0x92], d[0xA6], d[0x19A] = 1, 0, r.randrange(3, 24), r.randrange(1, 3)
    d[0x91] = d[0x9F] = d[0xA6]
    p.put(bytes(d))
    need = p.call(0x62B8C, *ME, d[0xA6], 1)
    struct.pack_into('<I', d, 0x44, need + r.randrange(0, 60000))
    d[0x89] = d[0xC0] + r.randrange(0, 40) & 0xFF
    d[0x198] = r.randrange(1, d[0x89] + 1) if d[0x89] else 0
    p.put(bytes(d))
    p.call(0x48710, *ME)
    return {'kind': 'order', 'in': d.hex(), 'args': [], 'rolls': p.rolls, 'record': p.record()}


def ability(p, r, mode):
    """0x08AEC: readied items of effect 3 and 5 and the effects 0x26, 0x71, 0x0C (Strength), 0x44 (mind), 0x0E (Charisma), 0x3E (Constitution 20 and more)."""
    d = bytearray(member(r, p, True)[0])
    if mode == 4:
        d[0x80] = r.choice((3, 7, 14, 15, 16, 17, 18, 19, 20, 21, 23, 24, 25))
    items = []
    for _ in range(r.randrange(3)):
        it = bytearray(p.templates[17:34])
        it[10], it[12], it[15], it[16] = r.randrange(4) > 0, 0, r.randrange(4), r.choice((0x83, 0x85, 0x85, 0x03, 0x81))
        items.append(bytes(it))
    effects = []
    for e in {0: (0x26, 0x71, 0x0C), 4: (0x3E,)}.get(mode, (0x44, 0x0E)):
        if r.randrange(5) < 2:
            code = r.choice((r.randrange(101, 108), r.randrange(1, 101))) if e == 0x26 else r.choice((r.randrange(103, 125), r.randrange(1, 101)))
            effects.append(bytes((e, 0, 0, r.randrange(1, 5) if e == 0x0E else code | r.choice((0, 0x80)), 0)))
    p.put(bytes(d), items, effects)
    p.call(0x08AEC, *ME, mode)
    return {'kind': 'ability', 'in': d.hex(), 'args': [mode], 'items': [i.hex() for i in items], 'effects': [e.hex() for e in effects], 'rolls': p.rolls,
            'record': p.record(), 'ends': p.effects()}


def create(p, r):
    race = r.randrange(7)
    code, gender = r.choice(CLASSES[race]), r.randrange(2)
    row = code + (17 if race in (3, 4) else 0)
    at = DS * 16 + 0x563 + 21 * row
    align = struct.unpack_from('<H', p.image, at + 1 + 2 * r.randrange(p.image[at]))[0]
    d = bytearray(SIZE)
    d[0xBB], d[0x87], d[0x18B], d[0x8A], d[0xC5] = 0x32, 0x28, 1, 1, 0xD
    d[0x58], d[0x5A], d[0x60], d[0x62] = race, code, gender, align
    p.put(bytes(d))
    p.call(0x3C6CA)
    if code in (0, 8, 9, 10, 11, 12):  # the deity's page, without its page: number and special spells
        deity = 6 if race in (3, 4) else r.choice((1, 2, 3, 4) if align in (0, 3, 6) else (5, 6, 7))
        p.uc.mem_write(MEMBER + 0x19B, struct.pack('<H', deity))
        p.call(0x3DDFF, *ME)
    chosen = p.record()
    p.call(0x3C3E5, *ME)
    rolled, rolls = p.record(), p.rolls
    p.call(0x3D593, *ME)
    p.call(0x3D9A4, *ME)
    effects = p.effects()
    return {'kind': 'create', 'args': [race, code, gender, align], 'chosen': chosen, 'rolls': rolls, 'rolled': rolled, 'effects': effects,
            'record': p.record(), 'after': p.items()}


def main(argv):
    p, r = Program(argv[0], argv[1]), random.Random(236)
    orders = random.Random(2361)
    n = int(argv[argv.index('--cases') + 1]) if '--cases' in argv else 120
    out = []
    for _ in range(n):
        out.append(simple(p, r, 'stat', 0x0A7C2))
        out.append(simple(p, r, 'class', 0x624E1))
        out.append(simple(p, r, 'most', 0x600FB, plain=True))
        out.append(simple(p, r, 'ready', 0x0BBC5, plain=True))
        out += [hit_points(p, r, True), hit_points(p, r, False), train(p, r), create(p, r)]
        d, _, _ = member(r, p, True)
        p.put(d)
        out.append({'kind': 'least', 'in': d.hex(), 'result': p.call(0x3DF5E, *ME) & 0xFFFF})
        cls, level = r.randrange(7), r.randrange(1, 43)
        d = d[:0x19A] + bytes([d[0x19A] or r.randrange(1, 4)]) + d[0x19B:]  # a knight without an order: the program leaves the row unset
        p.put(d)
        out.append({'kind': 'xp', 'in': d.hex(), 'args': [cls, level], 'result': p.call(0x62B8C, *ME, level, cls)})
    out += [order(p, orders) for _ in range(n)]
    abilities = random.Random(2362)
    out += [ability(p, abilities, mode) for _ in range(n // 2) for mode in (0, 0, 1, 2, 3, 4, 4, 5)]
    json.dump({'program': 'dqk 1.1', 'cases': out}, open(argv[2], 'w'), separators=(',', ':'))
    print({k: sum(c['kind'] == k for c in out) for k in dict.fromkeys(c['kind'] for c in out)})


if __name__ == '__main__':
    main(sys.argv[1:])
