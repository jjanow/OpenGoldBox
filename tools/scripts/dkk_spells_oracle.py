#!/usr/bin/env python3
"""DKoK v1.10's spell unit tpov_00a3 from the program itself (por_emu.py, unicorn), for DkkSpellProgramTests.

    python3 -P -E dkk_spells_oracle.py GAMEDIR OUT.json

Kinds:
- routine: the routine of a spell (the program's own table DS:C150, filled by tpov_00a3:5622) run whole in a fight on random
  216-byte records with their 220-byte caster parts: its own dice (RandSeed DS:84AC from the case), saves, resistance,
  damage, effects, recalculation. Only drawing, sound, waiting, the heap, the readied-item recount and the map (no creature
  stands beside another) are trapped. Out: the record bytes changed, the effect chains (id, minutes, parameter, flag), the seed.
- map: the routines that place clouds, walk the map or move the caster, and the unit's monster specials (handlers 78, 81, 85, 90,
  100, 104 through DS:BE7E), on random ground with the program's own map unit tpov_0102 / tpov_00fd; only drawing is trapped, the
  specials' pick (:1182) and Fire Shield's menu are answered from the case. Out: also the ground, the slots, the combat records.
- castable: tpov_00a3:0078; level: tpov_00cf:2c33; duration: tpov_00a3:0ef5; range: tpov_00a3:0e48; routines: the table.
Nothing from the game is stored: records are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu, STACKSEG  # noqa: E402
from unicorn.x86_const import UC_X86_REG_BP, UC_X86_REG_DX  # noqa: E402

REC, CASTER = 0xD8, 0xDC
EFFECTS, ITEMS, NEXT, COMBAT, PART = 0x3A, 0x7D, 0xB9, 0xBD, 0xC2
CUR, HEAD, SEED, MODE, AREA, CELLS = 0xA2C2, 0xA2C6, 0x84AC, 0x8C4E, 0x8C2D, 0x8C31
SPELL, MULTI, COUNT, TARGETS, TABLE, ITEM = 0xBE70, 0xBE76, 0xC31C, 0xC31D, 0xC150, 0xC447
# the routines that place clouds, walk the map or ask the player: kind map
MAP = {34, 47, 51, 64, 83, 84, 85, 91, 92, 108}
# routines that follow the first target without looking at the count: the cast never reaches them without one
ONE_TARGET = {23, 35, 40, 53, 60, 62, 68, 72, 76, 86, 99, 110, 113}
# effect ids a routine looks for
SEEN = [0x2A, 0x27, 0x21, 0x2B, 0x37, 0x3D, 0x0F, 0x16, 0x0B, 0x0C, 0x26, 0x1B, 0x44]
TRAPS = [  # unit, offset, argument bytes, answer: drawing, waiting, items, the map
    (0xCF, 0x0C44, 4, 0), (0xCF, 0x0E46, 4, 0), (0xCF, 0x1824, 8, 0), (0xCF, 0x18FB, 8, 0), (0xCF, 0x19C5, 4, 0),
    (0xCF, 0x1A21, 12, 0), (0xCF, 0x1B08, 0, 0), (0xCF, 0x24BC, 10, 0), (0xCF, 0x2813, 4, 0), (0xCF, 0x39BD, 6, 0),
    (0xCF, 0x1D0B, 2, 0), (0xCF, 0x1DA5, 12, 0),
    (0x102, 0x0D61, 4, 1), (0x102, 0x0D89, 4, 1), (0x102, 0x0DB1, 4, 1), (0x102, 0x0DD9, 4, 1), (0x102, 0x08C6, 6, 1),
    (0x102, 0x0B0E, 8, 0), (0xFD, 0x08D6, 14, 0),
]


# the map unit's own routines, left alone in kind map
OWN_MAP = {(0x102, 0x0D61), (0x102, 0x0D89), (0x102, 0x0DB1), (0x102, 0x0DD9), (0xFD, 0x08D6)}
SPECIALS = (78, 81, 85, 90, 100, 104)
ARENA, SLOTS, WHO, OUTDOOR, TILES, SHAPES, ROUND = 0xBD7A, 0xB58B, 0xBC1D, 0xE6, 0x4420, 0x4530, 0xC471
WIDTH, HEIGHT = 50, 25


class Dkk(Emu):
    def __init__(self, game, on_map=False):
        self.on_map, self.answers, self.step = on_map, {}, 0
        rd = lambda n: open(os.path.join(game, n), 'rb').read()
        super().__init__(rd('START.EXE'), rd('GAME.OVR'))
        for unit, off, nb, ax in TRAPS:
            if not (on_map and (unit, off) in OWN_MAP):
                self.trap_ovr(self.at(unit, off), Emu.ret(nb, ax))
        if on_map:
            self.trap_ovr(self.at(0xA3, 0x1182), Dkk.pick)
            self.trap_ovr(self.at(0xE9, 0x0F1B), Dkk.menu)
            # the cone's side direction [bp-0x76] is unset with no creature on its middle line; Core takes that line's last step
            # (docs/re/original-bugs.md), so the program is given the same byte
            self.trap_ovr(self.at(0xA3, 0x1763), lambda e: e.wb(e.local(0x76), [0xEE]))
            self.trap_ovr(self.at(0xA3, 0x18F9), lambda e: setattr(e, 'step', e.rb(e.local(5), 1)[0]))
            self.trap_ovr(self.at(0xA3, 0x197A), lambda e: e.rb(e.local(0x76), 1)[0] == 0xEE and e.wb(e.local(0x76), [e.step]))
            for off in (0x2D8E, 0x94CC, 0x1674, 0x51AA):  # a picture drawn, a delay, a box, a line
                self.trap_start(0, off, Emu.ret(self.startbytes(off)))
        still = ((0xA3, 0x552A), (0xE9, 0x00CB), (0x102, 0x0C6F), (0x102, 0x073D)) if on_map else \
            ((0x102, 0x14A4), (0x102, 0x0FBD), (0x102, 0x073D), (0x102, 0x05B2))
        for unit, off in still:
            self.trap_ovr(self.at(unit, off), Emu.ret(self.argbytes(unit, off), 0))
        self.trap_start(0, 0x5996, Emu.ret(0))
        self.trap_start(0, 0x5DC0, Emu.ret(2))  # sound
        self.trap_start(0, 0x36C3, Emu.ret(self.startbytes(0x36C3)))
        self.trap_start(0, 0xA2AF, Dkk.getmem)
        self.trap_start(0, 0xA2C4, Emu.ret(6))  # FreeMem
        self.call(self.at(0x68, 0x2948))  # the handler table DS:BE7E, then the spell unit's part and table
        self.call(self.at(0xA3, 0x5622))
        self.clean = self.rb(self.ds(0), 0x10000)

    def at(self, unit, off):
        return self.stubs[unit][0] + off

    def _nb(self, code):
        from capstone import Cs, CS_ARCH_X86, CS_MODE_16
        for ins in Cs(CS_ARCH_X86, CS_MODE_16).disasm(code, 0):
            if ins.mnemonic == 'retf':
                return int(ins.op_str, 16) if ins.op_str else 0
        raise ValueError('no retf')

    def argbytes(self, unit, off):
        return self._nb(self.O[self.at(unit, off):][:0x1000])

    def startbytes(self, off):
        return self._nb(self.S[off:off + 0x1000])

    def getmem(self):
        seg, off = self.alloc(self.arg(0))
        self.uc.reg_write(UC_X86_REG_DX, seg)
        self.pop_ret(2, off)

    def local(self, k):
        return STACKSEG * 16 + self.uc.reg_read(UC_X86_REG_BP) - k

    def pick(self):
        """The pick :1182(spell, ai, var done): the list and the aim stand as the case set them."""
        self.wb(self.arg(2) * 16 + self.arg(0), bytes([self.answers['picked']]))
        self.pop_ret(self.argbytes(0xA3, 0x1182))

    def menu(self):
        self.pop_ret(self.argbytes(0xE9, 0x0F1B), self.answers['menu'])

    @staticmethod
    def lin(p):
        return p[0] * 16 + p[1]

    def ptr(self, lin):
        o, s = struct.unpack('<HH', self.rb(lin, 4))
        return s, o

    def put(self, lin, p):
        self.wb(lin, struct.pack('<HH', p[1], p[0]) if p else bytes(4))

    def seed(self, v=None):
        if v is not None:
            self.wb(self.ds(SEED), struct.pack('<I', v))
        return struct.unpack('<I', self.rb(self.ds(SEED), 4))[0]

    def place(self, recs, chains=None, mode=5):
        self.reset_heap()
        self.wb(self.ds(0), self.clean)
        self.ptrs = [self.alloc(REC) for _ in recs]
        self.parts = [self.alloc(CASTER) for _ in recs]
        self.fights = [self.alloc(0x20) for _ in recs]
        for i, r in enumerate(recs):
            b = self.lin(self.ptrs[i])
            self.wb(b, r[:REC])
            self.wb(self.lin(self.parts[i]), r[REC:])
            self.put(b + PART, self.parts[i])
            self.put(b + COMBAT, self.fights[i])
            self.put(b + NEXT, self.ptrs[i + 1] if i + 1 < len(recs) else None)
            nodes = [self.alloc(9) for _ in (chains or [[]] * len(recs))[i]]
            for j, n in enumerate(nodes):
                self.wb(self.lin(n), struct.pack('<BHBB', *chains[i][j]))
                self.put(self.lin(n) + 5, nodes[j + 1] if j + 1 < len(nodes) else None)
            self.put(b + EFFECTS, nodes[0] if nodes else None)
        self.set_dsptr(HEAD, self.ptrs[0])
        self.set_dsptr(CUR, self.ptrs[0])
        area = self.alloc(0x400)
        self.wb(self.lin(area) + 0x1F8, bytes([1] * 8))  # the moons do nothing
        self.area = area
        self.set_dsptr(AREA, area)
        # the script cells the hit roll reads (:1010, [DS:8C31] + word DS:0860 or DS:085E): zeroes, no bonus to a side
        self.set_dsptr(CELLS, self.alloc(1 + max(struct.unpack('<HHH', self.rb(self.ds(0x85C), 6)))))
        self.set_dsb(0x8954, 0)  # the last effect's level, which Dispel Magic's cloud roll reads by mistake
        self.set_dsb(MODE, mode)

    def back(self, recs):
        out = []
        for i, r in enumerate(recs):
            n = self.rb(self.lin(self.ptrs[i]), REC) + self.rb(self.lin(self.parts[i]), CASTER)
            out.append([[k, n[k]] for k in range(REC + CASTER) if n[k] != r[k] and not (EFFECTS <= k < EFFECTS + 4 or NEXT <= k < 0xC6 and k != 0xC1)])
        return out

    def chain(self, i):
        out, p = [], self.ptr(self.lin(self.ptrs[i]) + EFFECTS)
        while p != (0, 0) and len(out) < 40:
            out.append(list(struct.unpack('<BHBB', self.rb(self.lin(p), 5))))
            p = self.ptr(self.lin(p) + 5)
        return out


def record(rng):
    """A creature: class levels as a member has them, sane abilities and hit points, no items."""
    b = bytearray(REC + CASTER)
    for k in range(0x10):
        b[k] = 0x41
    for k in range(6):
        b[0x10 + 2 * k] = b[0x11 + 2 * k] = rng.randint(3, 19)
    if rng.randrange(4) == 0:
        b[0x18] = 0
    b[0x1C] = b[0x1D] = rng.choice([0, 0, 40, 100]) if b[0x10] == 18 else 0
    b[0x20] = rng.choice([0, 1, 2, 3, 4, 5, 6, 7, 7, 7])
    b[0x21] = rng.randrange(18)
    b[0x22], b[0x23], b[0x24] = rng.randint(1, 3), rng.choice([0, 1, 2, 3, 4, 4, 5, 6]), rng.randint(0, 3)
    b[0x26] = rng.randint(17, 90)
    b[0x28] = rng.randint(1, 200)
    b[0xD6] = rng.randint(1, b[0x28])
    b[0x29] = rng.choice([1, 1, 1, 2, 3, 4])
    for k in range(5):
        b[0x2A + k] = rng.randint(3, 19)
    b[0x2F] = b[0xD7] = 12
    for k in rng.sample(range(8), rng.choice([0, 1, 1, 2, 3])):
        if k != 1:
            b[0x45 + k] = rng.randint(1, 18)
            b[0x4D + k] = min(18, b[0x45 + k] + rng.choice([0, 0, 1, 2]))
    b[0x30] = max(max(b[0x45:0x4D]), rng.choice([0, 0, rng.randint(1, 20)]))
    b[0x31] = rng.choice([0, 0, 0, 3])
    b[0x62:0x66] = struct.pack('<I', rng.randrange(3_000_000))
    b[0x66:0x6A] = struct.pack('<I', rng.choice([0, rng.randrange(3_000_000)]))
    b[0x6A] = rng.choice([0, 0, rng.randrange(256)])
    b[0x6C] = rng.randint(1, b[0x28])
    b[0x7A] = rng.choice([0, 2, 0x10, 0x12, rng.randrange(256)])
    b[0xC1] = rng.choice([0, 0, 0, 25, 50, 100])
    b[0xC7] = rng.choice([0] * 6 + [1, 4, 5, 6, 7, 8])
    b[0xC8] = 1 if b[0xC7] in (0, 1) else 0
    b[0xC9] = rng.randrange(2)
    b[0xCB], b[0xCC], b[0xCD] = rng.randint(40, 60), rng.randint(45, 70), rng.randint(45, 60)
    if rng.random() < 0.3:
        b[0xD6] = rng.choice([1, 5, 30, 60, 90]) if b[0xC8] else 0
        b[0x28] = max(b[0x28], b[0xD6])
    for k in range(6):
        b[REC + rng.randrange(74)] = rng.randint(1, 114)
    return b


def routine(e, rng, spell):
    n = rng.choice([1, 1, 2, 3])
    recs = [record(rng) for _ in range(n + 1)]
    recs[0][0xC7], recs[0][0xC8] = 0, 1
    if rng.random() < 0.7:
        recs[0][0x45 + rng.choice([0, 5])] = rng.randint(1, 18)
    if spell in (7, 66, 75):
        for r in recs[1:]:
            if not any(r[0x45:0x4D]):  # the Constitution's share is divided by the number of classes
                r[0x47] = r[0x4F] = 5
            r[0xC7] = rng.choice([1, 6, 6, 6, 7, 8, 0])
            r[0xC8] = int(r[0xC7] == 0)
            r[0xD6] = r[0xD6] if r[0xC8] else 0
    chains = [[[rng.choice(SEEN), rng.choice([0, 10, 300]), rng.choice([0, 1, 8, 12]), 0]
               for _ in range(rng.choice([0, 0, 0, 1, 2]))] for _ in recs]
    fight = spell != 66  # a stone creature's square is looked for in a fight's bodies
    order = [0] if spell in (2, 98) else rng.sample(range(1, n + 1), n)
    if rng.random() < 0.05 and spell not in ONE_TARGET:
        order = []
    if spell == 35 and not any(0 < v < 0x80 for k, v in enumerate(recs[order[0]][0x45:0x4D]) if k != 1):
        k = rng.choice([0, 2, 3, 4, 5, 6, 7])  # without a class the routine adds a byte it never set
        recs[order[0]][0x45 + k] = recs[order[0]][0x4D + k] = rng.randint(1, 18)
    e.place(recs, chains, 5 if fight else 2)
    for j, k in enumerate(order):
        e.set_dsptr(TARGETS + 4 * j, e.ptrs[k])
    if order:  # the caster's last target, set when he aims: Poison reads it
        e.put(e.lin(e.fights[0]) + 0x0A, e.ptrs[order[0]])
    e.set_dsb(COUNT, len(order))
    e.set_dsb(SPELL, spell)
    e.set_dsb(ITEM, 0)
    seed = rng.randrange(1 << 32)
    e.seed(seed)
    out = dict(spell=spell, fight=fight, recs=[[[i, b] for i, b in enumerate(r) if b] for r in recs], chains=chains, targets=order, seed=seed)
    try:
        e.call(e.dsptr(TABLE + 4 * spell), limit=3_000_000)
    except Exception as x:  # noqa: BLE001
        return dict(out, error=str(x)[:100])
    return dict(out, out=e.back(recs), after=[e.chain(i) for i in range(n + 1)], end=e.seed())


def ground(e, rng):
    """50 x 25 squares: floor, some rough ground, some walls (cost 0xFF); no cloud, no body."""
    cost = {t: e.dsb(TILES + 4 * t) for t in range(1, 0x40) if t not in (0x1B, 0x1C, 0x1D, 0x1E, 0x1F)}
    floor = [t for t, c in cost.items() if c == 1]
    rough = [t for t, c in cost.items() if 1 < c < 0xFF]
    walls = [t for t, c in cost.items() if c == 0xFF]
    share = rng.choice([0, 0.03, 0.12])
    return bytearray(rng.choice(walls) if (x := rng.random()) < share else rng.choice(rough) if x < share * 2 else rng.choice(floor)
                     for _ in range(WIDTH * HEIGHT))


def squares(e, x, y, size):
    out = []
    for k in range(4):
        dx, dy = struct.unpack('bb', e.rb(e.ds(SHAPES + 8 * size + 2 * k), 2))
        if dx >= 0:
            out.append((x + dx, y + dy))
    return out


def map_trial(e, rng, what, before=0):
    """what: a spell, or minus a special's effect id. before: a cloud spell cast first (Dispel Magic takes clouds away)."""
    special = -what if what < 0 else 0
    spell = 0 if special else what
    n = rng.randint(2, 6)
    recs = [record(rng) for _ in range(n + 1)]
    recs[0][0xC7], recs[0][0xC8] = 0, 1
    if rng.random() < 0.8:
        recs[0][0x45 + rng.choice([0, 5])] = rng.randint(1, 18)
    chains = [[[rng.choice(SEEN), rng.choice([0, 10, 300]), rng.choice([0, 1, 8, 12]), 0]
               for _ in range(rng.choice([0, 0, 0, 1]))] for _ in recs]
    if special:
        chains[0].append([special, 0, rng.choice([0, 1, 2, 3]), 0])
        if rng.random() < 0.6:  # a breath that holds a friend is not breathed
            for r in recs[1:]:
                r[0xC9] = 1 - recs[0][0xC9]
    arena = ground(e, rng)
    cx, cy = rng.choice([(rng.randint(0, 49), rng.randint(0, 24)), (rng.randint(8, 41), rng.randint(6, 18))])
    taken, slots = set(), []
    for r in recs:
        while True:
            x, y = cx + rng.randint(-5, 5), cy + rng.randint(-4, 4)
            sq = squares(e, x, y, r[0x29])
            if all(0 <= a < WIDTH and 0 <= b < HEIGHT and (a, b) not in taken for a, b in sq):
                break
        if r[0xC8]:
            taken.update(sq)
            for a, b in sq:
                if e.dsb(TILES + 4 * arena[b * WIDTH + a]) == 0xFF:
                    arena[b * WIDTH + a] = 0x17
        slots.append([x, y, r[0x29] if r[0xC8] else 0])
    up = [i for i in range(1, n + 1) if recs[i][0xC8]]
    while True:
        if up and rng.random() < 0.8:
            t = rng.choice(up)
            aim, order = rng.choice(squares(e, *slots[t])), [t]
        else:
            aim = (min(49, max(0, cx + rng.randint(-5, 5))), min(24, max(0, cy + rng.randint(-4, 4))))
            order = [i for i in up if aim in squares(e, *slots[i])]
        if tuple(slots[0][:2]) != aim:
            break
    if special in (78, 81, 90, 100, 104) and not order:
        order = [rng.randint(1, n)]
        recs[order[0]][0xC7], recs[order[0]][0xC8] = 0, 1
        return map_trial(e, rng, what, before)
    if spell in (47, 64, 108) and up:
        order = rng.sample(up, rng.randint(1, len(up)))
    e.place(recs, chains)
    a = e.alloc(7 + WIDTH * HEIGHT)
    e.wb(e.lin(a) + 2, bytes([max(0, cx - 3), max(0, cy - 3), 0, 1, 0]))
    e.wb(e.lin(a) + 7, arena)
    e.set_dsptr(ARENA, a)
    for i, (x, y, size) in enumerate(slots):
        e.wb(e.ds(SLOTS + 4 * (i + 1)), [x, y])
        e.set_dsb(SLOTS + 3 + 4 * (i + 1), size)
        e.set_dsptr(WHO + 4 * (i + 1), e.ptrs[i])
    e.set_dsb(SLOTS + 3, n + 1)
    e.call(e.at(0x102, 0x05B2))
    outdoor = rng.randrange(2)
    e.wb(e.lin(e.area) + OUTDOOR, [outdoor])
    if order:
        e.put(e.lin(e.fights[0]) + 0x0A, e.ptrs[order[0]])
    e.set_dsb(ITEM, 0)
    e.set_dsb(ROUND, rnd := rng.randrange(3))
    e.answers = dict(picked=int(rng.random() < 0.9), menu=rng.randrange(2))
    seed = rng.randrange(1 << 32)
    e.seed(seed)
    out = dict(spell=spell, special=special, before=before, recs=[[[i, b] for i, b in enumerate(r) if b] for r in recs], chains=chains,
               arena=arena.hex(), slots=slots, aim=aim, targets=order, outdoor=outdoor, round=rnd, seed=seed, **e.answers)

    def aimed():
        e.wb(e.ds(0xC441), aim)
        for j, k in enumerate(order):
            e.set_dsptr(TARGETS + 4 * j, e.ptrs[k])
        e.set_dsb(COUNT, len(order))
    try:
        for s in (before, spell):
            if s:
                aimed()
                e.set_dsb(SPELL, s)
                e.call(e.dsptr(TABLE + 4 * s), limit=5_000_000)
        if special:
            aimed()
            cell = e.alloc(4)
            e.put(e.lin(cell), e.ptrs[0])
            node = e.ptr(e.lin(e.ptrs[0]) + EFFECTS)
            while e.rb(e.lin(node), 1)[0] != special:
                node = e.ptr(e.lin(node) + 5)
            e.call(e.dsptr(0xBE7E + 4 * special), [*cell, *node, 0], limit=5_000_000)
    except Exception as x:  # noqa: BLE001
        return dict(out, error=str(x)[:100])
    ends = [list(e.rb(e.ds(SLOTS + 4 * (i + 1)), 4)) for i in range(n + 1)]
    new = e.rb(e.lin(a) + 7, WIDTH * HEIGHT)
    return dict(out, out=e.back(recs), after=[e.chain(i) for i in range(n + 1)], end=e.seed(),
                ground=[[i, new[i]] for i in range(len(new)) if new[i] != arena[i]], ends=[[v[0], v[1], v[3]] for v in ends],
                turned=[e.rb(e.lin(f) + 0x10, 1)[0] for f in e.fights])


def main():
    game, path = sys.argv[1:3]
    e = Dkk(game)
    rng = random.Random(231)
    unit = next(p for p, (fo, _s) in e.stubs.items() if fo == e.at(0xA3, 0))
    table = []
    for i in range(115):
        seg, off = e.dsptr(TABLE + 4 * i)
        ip = struct.unpack('<H', e.rb(seg * 16 + off + 2, 2))[0]
        table.append([seg == unit, ip])
    asked = [int(x) for x in sys.argv[3:]]
    only = [s for s in asked if s > 0 and s not in MAP] if asked else [s for s in range(1, 115) if s not in MAP]
    trials = [routine(e, rng, s) for s in only for _ in range(24)]
    bad = {}
    for t in trials:
        if 'error' in t:
            bad.setdefault(t['error'], set()).add(t['spell'])
    print(len(trials), 'routine trials; errors', bad)
    m = Dkk(game, True)
    maps = [map_trial(m, rng, s) for s in [*sorted(MAP), *(-i for i in SPECIALS)] if not asked or s in asked for _ in range(60)]
    maps += [map_trial(m, rng, 41, rng.choice([34, 91])) for _ in range(60) if not asked or 41 in asked]
    print(len(maps), 'map trials; errors', {(t['spell'] or -t['special'], t['error']) for t in maps if 'error' in t})
    castable, level, duration = [], [], []
    for _ in range(300):
        r = record(rng)
        if rng.random() < 0.3:
            r[0x20] = 6
        r[0x81 + 8:0x81 + 12] = struct.pack('<I', rng.choice([0, 0, 0x12340000, 0x0000_0040]))
        mode, item, sp = rng.choice([2, 5]), rng.randrange(4) == 0, rng.randint(1, 114)
        chain = [[0x4E, 0, 0, 0]] if rng.random() < 0.2 else []
        if rng.random() < 0.2:
            sp = 0x2F
        e.place([r], [chain], mode)
        rec = [[i, b] for i, b in enumerate(r) if b]
        a = e.call(e.at(0xA3, 0x0078), [*e.ptrs[0], sp])[0] & 0xFF
        e.set_dsb(ITEM, item)
        lv = e.call(e.at(0xCF, 0x2C33), [sp])[0] & 0xFF
        castable.append([rec, sp, mode, a])
        level.append([rec, sp, int(item), bool(chain), lv])
        seed = rng.randrange(1 << 32)
        e.seed(seed)
        d = e.call(e.at(0xA3, 0x0EF5), [sp])[0]
        g = e.call(e.at(0xA3, 0x0E48), [sp])[0] & 0xFF
        duration.append([rec, sp, int(item), bool(chain), seed, d, g])
    with open(path, 'w') as f:
        json.dump(dict(source='dkk_spells_oracle.py', table=table, routine=trials, map=maps, castable=castable, level=level,
                       duration=duration), f, separators=(',', ':'))


if __name__ == '__main__':
    main()
