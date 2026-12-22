#!/usr/bin/env python3
"""Death Knights of Krynn v1.10: the fight's moves, aim, computer turn and placement run by the program itself (por_emu.py,
unicorn) on made-up creatures and maps, for GoldBox.Core's DkkFight2ProgramTests (docs/re/dkk-combat.md). Lane F2, s231.

Usage (needs unicorn 2.x and capstone; inputs are untrusted data):
    python3 -P -E dkk_fight2_oracle.py GAMEDIR OUT.json [COUNT]

Every kind works on one scene: 1 to 7 records with combat records, items of the game's own types, effects, a caster part, an
arena, the slots and the grid tpov_0102:05b2 makes of them. Creature 0 acts and is the current one.
Kinds (unit 0089 the fight, 004e the computer, 0051 the placement):
- aim: 0089:3888 whole (list :36f2, step :34b3, menu :2bee, walk :2f3d, attack :2dca, ally question :2b81, sweep :0eaf).
- target: 0089:2dca. search: 0089:3cac. can: 0089:10ab. free: 0089:0860. step: 0089:0654 (guards :0566). flee: 0089:0cc0.
- percent: 0089:2a6f. count: 0089:0d69. worthy: 0089:43ea. area: 0089:44f8. pick: 0089:1ff7 for the computer.
- finish 004e:111d, key :117c, gate :0251, item :02b8, cast :05d7, morale :1260, equip :151d, tread :06ca, move :08c6,
  attack :0ccc, turn :0000.
- place: 0051:119e and :1aa4 (with :1444, :12f7, :18c2) on a random arena and list.
- order: 004b:0601. menu: 004b:0ccc, the entries offered.
- begin 004b:076c, dispatch :08af, walk :10bb (:13fb, :1001), round :0ed0, speed :14aa, clean :0000 (Flow).
Trapped: drawing, texts, sounds, delays; scripted: the menu tpov_00e9:0f1b, the question :2048, the keys, the attack
0089:1954, the cast :258e, the trigger tpov_00c5:055b (it can refuse a target or set the morale). The spell table, the item
table and the terrain costs are the game's. Nothing from the game is stored but the rows of the item types used.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402
from dkk_fight_oracle import AREA, CASTER, COMBAT, CASTER_PTR, CUR, Dkk, EFFECTS, GLOBALS, HEAD, NEXT, REC, SLOTS  # noqa: E402

ARENA_PTR, XY, BODIES, BODY_COUNT = 0xBD7A, 0xB58B, 0xBD3A, 0xBD79
ITEM_TABLE, ITEMS = 0x9AA6, 0x7D
BLOCKED, MORALE, QUICK, PERCENT, UNDEAD_LOADED = 0xBE74, 0xBE7B, 0xC4BE, 0xC4BD, 0xDB7D
YELLER, LAST, BLOCKS, FACING, EXTENDED = 0xC4CE, 0x84C6, 0x84C7, 0xC075, 0xC0F8
WALK_X, WALK_Y, TEAMS = 0xC4C9, 0xC4CA, 0xBE68
FACES = 0x356
POINTERS = [(EFFECTS, EFFECTS + 4), (ITEMS, 0xB5), (NEXT, 0xC1), (CASTER_PTR, CASTER_PTR + 4)]
TERRAINS = [23] * 14 + [0, 0x1C, 0x1D, 0x1E, 0x1F, 1, 5, 10, 26, 27, 30, 36, 40, 50, 56, 60, 62, 64]
EFFECT_IDS = [6, 0x5B, 0x0B, 0x27, 0x2A, 9, 0x20, 0x1E, 0x63, 0x3F, 0x6F, 0x7D, 0x33, 0x34, 0x35, 0x1F, 0x4A, 0x4B, 0x0D]
DIRS = ['Up', 'PgUp', 'Right', 'PgDn', 'Down', 'End', 'Left', 'Home']
SCANS = [0x48, 0x49, 0x4D, 0x51, 0x50, 0x4F, 0x4B, 0x47]
STEP = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)]
SPELLS = 0x73                                                   # ids 1 to 0x72: DS:71B0, row 0x73, is the coin values unit 009a reads
AIM = ('N', 'P', 'M', 'T', 'C', 'E')


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else bytes(4)


def lin(p):
    return p[0] * 16 + p[1]


def sparse(b, skip=()):
    return ''.join('%03X%02X' % (k, v) for k, v in enumerate(b) if v and not any(a <= k < z for a, z in skip))


class Scene(Dkk):
    def __init__(self, game):
        super().__init__(game)
        name = next(f for f in os.listdir(game) if f.upper() == 'ITEMS')
        with open(os.path.join(game, name), 'rb') as f:
            self.types = f.read()[2:2 + 16 * 128]
        self.wb(self.ds(ITEM_TABLE), self.types)
        self.ptrs, self.items, self.kind = [], [], ''
        self.rng = random.Random(1)
        self.quiet((0xCF, 0x1A21), (0xCF, 0x1B08), (0xCF, 0x1B3B), (0xCF, 0x1372), (0xCF, 0x17C4), (0xCF, 0x1BD5), (0xCF, 0x1824),
                   (0xCF, 0x13AE), (0xE9, 0x145D), (0xE9, 0x00CB), (0x102, 0x04E8), (0x102, 0x073D), (0x102, 0x0B0E),
                   (0x102, 0x14A4), (0x102, 0x0FBD), ('root', 0x1674), ('root', 0x51AA), ('root', 0x52EB),
                   ('root', 0x57AA), ('root', 0x94CC), ('root', 0x5DC0), ('root', 0x6E60), ('root', 0x36C3))
        for off in (0x0895, 0x08C6):
            self.on(0x102, off, lambda em: 1)
        self.on(0xCF, 0x19C5, lambda em: self.note('text'))
        self.on(0xCF, 0x0C44, lambda em: self.note('panel', self.who(0)))
        self.on(0xCF, 0x1DA5, lambda em: self.note('fly', *(em.arg(k) & 0xFF for k in (10, 8, 6, 4))))
        self.on(0x102, 0x0C6F, self.face)
        self.on(0x89, 0x1954, self.attack)
        self.on(0x89, 0x258E, self.cast)
        self.on(0xA3, 0x1298, lambda em: self.note('cast', em.arg(8) & 0xFF))
        self.on(0x89, 0x119B, lambda em: self.note('undead'))
        self.on(0x89, 0x3EFB, lambda em: self.note('gods', ax=0))
        self.on(0xC5, 0x055B, self.trigger)
        self.on(0xC5, 0x0C65, lambda em: self.note('terrain', em.arg(0) & 0xFF))
        self.on(0xC5, 0x146D, lambda em: None)
        self.on(0xC5, 0x140C, lambda em: self.note('drop', self.who(0)))
        self.on(0xE9, 0x0F1B, self.menu)
        self.on(0xE9, 0x2048, self.question)
        self.on(0xE9, 0x00AB, self.entry)
        self.trap_start(0xA07, 0x23F, self.getmem)
        self.trap_start(0xA07, 0x254, Dkk.ret(6))
        self._trap(0x6DC6, lambda em: em.pop_ret(0, 1 if self.keys else 0))
        self._trap(0x6C84, lambda em: em.pop_ret(0, self.keys.pop(0) if self.keys else 0x41))

    def getmem(self, em):
        p = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, p[0])
        em.pop_ret(2, p[1])

    def note(self, *what, ax=None):
        self.log.append(list(what))
        return ax

    def item(self, k):
        p = (self.arg(k + 2), self.arg(k))
        return self.items[0].index(p) if p in self.items[0] else -1 if p == (0, 0) else -2

    # ---- the scripted parts ----
    def attack(self, em):
        a, d = self.who(14), self.who(10)
        self.note('attack', a, d, em.arg(8) & 0xFF, self.item(4))
        done, kills = self.outcomes.pop(0) if self.outcomes else (1, 0)
        em.wb(em.arg(2) * 16 + em.arg(0), [done])
        if kills:
            em.wb(self.ptrs[d][0] * 16 + 0xC7, [6, 0])

    def face(self, em):
        """0102:0c6f draws the creature and turns it: only the turn."""
        c = struct.unpack('<HH', em.rb(self.who_at(self.who(6)) + COMBAT, 4))
        em.wb(c[1] * 16 + c[0] + 9, [em.arg(4) & 0xFF])

    def who_at(self, i):
        return self.ptrs[i][0] * 16 + self.ptrs[i][1]

    def who_comb(self, i):
        off, seg = struct.unpack('<HH', self.rb(self.who_at(i) + COMBAT, 4))
        return lin((seg, off))

    def cast(self, em):
        self.note('cast', self.arg(4) & 0xFF, em.arg(6) & 0xFF)
        em.wb(em.arg(2) * 16 + em.arg(0), [self.took])

    def trigger(self, em):
        o, s = struct.unpack('<HH', em.rb(em.arg(2) * 16 + em.arg(0), 4))
        t, w = em.arg(4) & 0xFF, self.ptrs.index((s, o))
        self.note('trig', t, w)
        if [t, w] in self.blocks:
            em.set_dsb(BLOCKED, 1)
        if t == 0x11 and self.morale:
            m = self.morale.pop(0)
            if m >= 0:
                em.set_dsb(MORALE, m)

    def entry(self, em):
        self.offered.add(em.arg(4) & 0xFF)

    def question(self, em):
        a = self.rng.choice([0, 0, 1])
        self.note('ask', 'NY'[a])
        return em.dsb(0x57C0) if a else em.dsb(0x57C1)

    def menu(self, em):
        offered, self.offered = self.offered, set()
        em.set_dsb(EXTENDED, 0)
        if self.kind == 'menu':
            self.log.append(sorted(offered))
            return 0
        self.menus += 1
        if em.dsb(0xC4CB):                          # the walk
            x, y = em.dsb(WALK_X), em.dsb(WALK_Y)
            self.note('walk', int(0 in offered), x, y)
            name, code, ext = self.walk_key(0 in offered, x, y)
        else:
            self.note('aim', int(3 in offered))
            name, code, ext = self.aim_key(3 in offered)
        self.note('key', name)
        em.set_dsb(EXTENDED, ext)
        return code

    def aim_key(self, offered):
        x = self.rng.random()
        if self.menus >= 24:
            name = 'E'
        elif offered and x < 0.42:
            name = 'T'
        else:
            name = 'N' if x < 0.5 else 'P' if x < 0.62 else 'M' if x < 0.87 else 'C' if x < 0.93 else 'E'
        if name == 'T' and self.attack_mode and not any(e[0] == 'panel' for e in self.log[self.shown:]):
            name = 'E'                              # Target on nobody: the program attacks a nil pointer
        self.shown = len(self.log)
        return name, AIM.index(name), 0

    def walk_key(self, offered, x, y):
        r, v = self.rng, self.rng.random()
        self.shown = len(self.log)
        if self.menus >= 24:
            return 'Esc', 0x1B, 1
        if v < 0.28 and offered:
            return 'T', 0, 0
        if v < 0.03:
            return 'E', 1, 0
        if v < 0.33:
            return 'Space', 0x20, 1
        if v < 0.38:
            return 'Esc', 0x1B, 1
        if self.goal == (x, y):
            self.goal = r.choice(self.goals)
        want = (self.goal[0] > x) - (self.goal[0] < x), (self.goal[1] > y) - (self.goal[1] < y)
        d = STEP.index(want) if want != (0, 0) and r.random() < 0.8 else r.randrange(8)
        return DIRS[d], SCANS[d], 1

    # ---- the scene ----
    def make_items(self, rng, n):
        out, used = [], set()
        weapons = [t for t in range(1, 128) if self.types[16 * t] == 0 and self.types[16 * t + 1]]
        far = [t for t in weapons if self.types[16 * t + 12] > 1]
        for _ in range(n):
            t = rng.choice([rng.choice(weapons), rng.choice(weapons), rng.choice(far), rng.choice(far), 0x1E, 0x0C, 0x27, rng.randrange(1, 128)])
            b = bytearray(0x3F)
            b[0x2E], b[0x32] = t, rng.choice([0, 0, 1, 2, 5, 0xFF])
            b[0x36], b[0x39] = rng.choice([0, 0, 0, 0, 0, 1]), rng.choice([0, 1, 5, 20])
            b[0x37], b[0x38] = rng.randrange(256), rng.choice([0, 0, 1, 2])
            slot = self.types[16 * t]
            if slot not in used and slot < 14 and rng.random() < 0.6:
                b[0x34] = 1
                used.add(slot)
            out.append(b)
        return out

    def record(self, rng, first):
        r = bytearray(REC)
        for k in range(0x10, 0x1E):
            r[k] = rng.randrange(3, 20)
        r[0x20], r[0x29] = rng.randrange(8), rng.choice([1, 1, 1, 2])
        r[0x28] = rng.randint(1, 80)
        r[0xD6] = rng.randint(1, r[0x28])
        r[0x2F] = rng.choice([3, 6, 9, 12, 15, 24])
        r[0xD7] = r[0x2F]
        r[0x30], r[0x31] = rng.choice([0, 1, 3, 6, 7, 9]), rng.choice([0, 0, 0, 1, 5])
        for k in range(8):
            r[0x45 + k] = rng.choice([0, 0, 0, 1, 5, 9])
        r[0x3E] = rng.choice([0, 0x7E, 0x7F, 0x80, 0x8A, 0xB2, 0xB4, 0xC0, 0xE6, 0xE7, 0xFF])
        r[0x57], r[0x58] = rng.choice([2, 2, 3, 4]), rng.choice([0, 0, 2])
        r[0x59], r[0x5B], r[0x5D] = rng.choice([1, 2]), rng.choice([2, 4, 8]), rng.choice([0, 1, 3])
        r[0x6B] = rng.choice([0xFF, 0xFF, rng.randrange(256)])
        r[0x7A], r[0x7B] = rng.choice([0, rng.randrange(256)]), rng.choice([0, rng.randrange(256)])
        r[0xC7] = rng.choice([0, 0, 0, 0, 5])
        r[0xC8] = 1 if r[0xC7] == 0 else 0
        r[0xC9], r[0xCA] = rng.choice([0, 1]), rng.choice([0, 1])
        r[0xCE], r[0xCF] = rng.choice([0, 1, 1, 2]), rng.choice([0, 0, 1])
        if first:
            r[0xC7], r[0xC8] = 0, 1
        return r

    def combat(self, rng):
        c = bytearray(0x16)
        c[1], c[2] = rng.choice([0, 1, 1]), rng.choice([0, 1, 1])
        c[3] = rng.choice([0, 1, 5, 10, 19, 20])
        c[6] = rng.choice([0, 1, 2, 4, 6, 12, 18, 24])
        c[7] = rng.choice([0, 0, 1])
        c[9] = rng.randrange(8)
        c[0xE], c[0xF] = rng.choice([0, 2]), rng.choice([0, 0, 1, 2])
        c[0x10], c[0x11] = rng.choice([0, 0, 0, 0, 0, 1]), rng.choice([0, 1])
        c[0x12], c[0x13] = rng.choice([0, 1]), rng.choice([0, 0, 0, 1])
        c[0x14], c[0x15] = rng.choice([0, 0, 0, 1]), rng.randint(0, 6)
        return c

    def scene(self, rng, kind):
        self.reset_heap()
        self.kind, self.rng = kind, rng
        self.log.clear()
        world, area, arena = self.alloc(0x400), self.alloc(0x800), self.alloc(0x4E9)
        for p, n in ((world, 0x400), (area, 0x800), (arena, 7)):
            self.wb(lin(p), bytes(n))
        self.set_dsptr(GLOBALS, world)
        self.set_dsptr(AREA, area)
        self.set_dsptr(ARENA_PTR, arena)
        self.area = lin(area)
        c = dict(kind=kind, limit=rng.choice([0, 20, 50, 90, 100]), modifier=rng.choice([0, 0, 3]), noMagic=rng.choice([0] * 9 + [1]),
                 view=rng.choice([0, 1]))
        self.wb(lin(world) + 0xE5, [c['noMagic'], c['view']])
        self.wb(self.area + self.dsw(0x83C), [c['limit']])  # $7EC6
        self.wb(self.area + self.dsw(0x862), [c['modifier']])
        n = rng.randint(1, 7)
        cx, cy = (rng.choice([0, 1, 48, 49]), rng.choice([0, 1, 23, 24])) if rng.random() < 0.2 else (rng.randrange(3, 46), rng.randrange(3, 21))
        obst = rng.choice([0.0, 0.05, 0.2, 0.5])
        cells = bytearray(rng.choice(TERRAINS) if abs(i % 50 - cx) < 7 and abs(i // 50 - cy) < 7 and rng.random() < obst else 23 for i in range(1250))
        cells[cy * 50 + cx] = 23
        spread, places = rng.choice([1, 2, 4]), [(cx, cy, 1)]
        for _ in range(300):
            x, y = cx + rng.randint(-spread, spread), cy + rng.randint(-spread, spread)
            if len(places) < n and 0 <= x < 50 and 0 <= y < 25 and all((x, y) != p[:2] for p in places):
                places.append((x, y, 1))
        n = len(places)
        recs, combats = [self.record(rng, not i) for i in range(n)], [self.combat(rng) for _ in range(n)]
        if n > 1:
            recs[1].__setitem__(0xC9, 1 - recs[0][0xC9])
        if kind in ('attack', 'turn'):
            combats[0][3] = rng.choice([1, 5, 10, 19, 19])
        self.ptrs, comb = [self.alloc(REC) for _ in range(n)], [self.alloc(0x20) for _ in range(n)]
        self.items, items, effects, casters = [], [], [], []
        target = rng.choice([-1, rng.randrange(1, n)]) if n > 1 else -1
        yeller = rng.randrange(n) if rng.random() < 0.3 else -1
        for i, r in enumerate(recs):
            its = self.make_items(rng, rng.randint(0, 6) if i == 0 else rng.choice([0, 0, 1]))
            at = [self.alloc(0x3F) for _ in its]
            self.items.append(at)
            r[0x7C] = len(its)
            for k, b in enumerate(its):
                items_hex = bytes(b).hex()
                b[0x2A:0x2E] = ptrb(at[k + 1] if k + 1 < len(at) else None)
                self.wb(lin(at[k]), bytes(b))
                its[k] = items_hex
            items.append(its)
            ids = [x for x in EFFECT_IDS if rng.random() < 0.05]
            if yeller >= 0 and i == 0 and 0x5B not in ids and rng.random() < 0.7:
                ids.append(0x5B)
            nodes = [self.alloc(9) for _ in ids]
            for k, x in enumerate(ids):
                self.wb(lin(nodes[k]), bytes([x, 0, 0, 0xFF, 0]) + ptrb(nodes[k + 1] if k + 1 < len(ids) else None))
            effects.append(ids)
            caster = None
            if rng.random() < 0.6:
                caster = bytearray(CASTER)
                for k in range(0x4A):
                    if rng.random() < 0.08:
                        caster[k] = spell_id(rng) | rng.choice([0, 0, 0, 0x80])
                p = self.alloc(CASTER)
                self.wb(lin(p), caster)
                r[CASTER_PTR:CASTER_PTR + 4] = ptrb(p)
            casters.append(None if caster is None else sparse(caster))
            r[EFFECTS:EFFECTS + 4] = ptrb(nodes[0] if nodes else None)
            r[ITEMS:ITEMS + 4] = ptrb(at[0] if at else None)
            r[NEXT:NEXT + 4] = ptrb(self.ptrs[i + 1] if i + 1 < n else None)
            r[COMBAT:COMBAT + 4] = ptrb(comb[i])
            self.wb(lin(self.ptrs[i]), bytes(r))
            combats[i][0xA:0xE] = ptrb(self.ptrs[target] if i == 0 and target >= 0 else None)
            self.wb(lin(comb[i]), bytes(combats[i]))
        self.set_dsptr(HEAD, self.ptrs[0])
        self.set_dsptr(CUR, self.ptrs[0])
        self.wb(self.ds(XY), bytes(4 * 0x49))
        self.wb(self.ds(SLOTS), bytes(4 * 0x49))
        for i, (x, y, size) in enumerate(places, 1):
            if recs[i - 1][0xC8] == 0:
                size = 0
                places[i - 1] = (x, y, 0)
            self.wb(self.ds(XY + 4 * i), [x, y, i, size])
            self.set_dsptr(SLOTS + 4 * i, self.ptrs[i - 1])
        self.set_dsb(XY + 3, n + 1)
        bodies = []
        for i in range(1, n):
            if recs[i][0xC8] == 0:
                x, y, _s = places[i]
                cells[y * 50 + x] = 0x1F
                bodies.append([i, x, y])
        for k, (i, x, y) in enumerate(bodies, 1):
            self.wb(self.ds(BODIES + 7 * k), ptrb(self.ptrs[i]) + bytes([x, y, 23]))
        self.set_dsb(BODY_COUNT, len(bodies))
        self.wb(lin(arena) + 7, bytes(cells))
        for p in self.ptrs:                                     # the slots and hands, attacks, armour, as on joining
            self.call(self.at(0xCF, 0x0E46), list(p))
        self.call(self.at(0x102, 0x05B2))
        self.set_dsptr(YELLER, self.ptrs[yeller] if yeller >= 0 else (0, 0))
        c.update(teams=[rng.choice([0, 1, 3, 3]), rng.choice([0, 1, 3, 3])], quick=rng.choice([0, 1]), hp=rng.choice([0, 5, 50, 100]),
                 morale=rng.randrange(103), facing=rng.choice([0, 2, 4, 6]), last=rng.choice([8, rng.randrange(8)]),
                 blocks=rng.choice([0, 0, 1, 2]), undeadLoaded=0)
        if kind == 'gate' or kind == 'menu':
            c['undeadLoaded'] = rng.choice([0, 1, 2, 3])
        for at, v in ((TEAMS, c['teams'][0]), (TEAMS + 1, c['teams'][1]), (QUICK, c['quick']), (PERCENT, c['hp']), (MORALE, c['morale']),
                      (FACING, c['facing']), (LAST, c['last']), (BLOCKS, c['blocks']), (UNDEAD_LOADED, c['undeadLoaded']), (BLOCKED, 0),
                      (0xC4D4, 0), (0xC4CB, 0), (0xC447, 0), (0x8C50, 0), (0xDB64, 0), (0xC471, 1), (0xC470, 0)):
            self.set_dsb(at, v)
        self.blocks = [[t, w] for t in (0, 1) for w in range(n) if rng.random() < 0.12] if rng.random() < 0.5 else []
        self.script = [rng.choice([-1, -1, -1, 0, 30, 90]) for _ in range(2)]
        self.morale = list(self.script)
        self.outcomes = [(rng.choice([0, 1]), rng.choice([0, 0, 1])) for _ in range(4)]
        self.took = rng.choice([0, 1])
        self.keys = [rng.choice([0x32, 0x20, 0x2D, 0x41])] if kind == 'key' or (kind in ('move', 'turn') and rng.random() < 0.15) else []
        seed = rng.getrandbits(32)
        self.set_randseed(seed)
        self.offered, self.menus, self.shown, self.attack_mode = set(), 0, 0, 0
        self.goals = [p[:2] for p in places]
        self.goal = rng.choice(self.goals)
        c.update(seed=seed, cells=''.join('%03X%02X' % (i, v) for i, v in enumerate(cells) if v != 23), places=places, bodies=bodies,
                 records=[sparse(self.rec(i), POINTERS) for i in range(n)], combats=[sparse(self.comb(i)[:22], [(0xA, 0xE)]) for i in range(n)],
                 items=items, effects=effects, casters=casters, target=target, yeller=yeller, refused=self.blocks, script=self.script,
                 outcomes=list(self.outcomes), took=self.took, keys=list(self.keys))
        self.log.clear()
        return c

    @staticmethod
    def changed(c, key, get):
        return [None if (now := get(i)) == before else now for i, before in enumerate(c[key])]

    def finish(self, c):
        n = len(c['records'])
        off, seg = struct.unpack('<HH', self.comb(0)[0xA:0xE])
        c.update(log=[list(x) for x in self.log], after=self.randseed(), recordsAfter=self.changed(c, 'records', lambda i: sparse(self.rec(i), POINTERS)),
                 combatsAfter=self.changed(c, 'combats', lambda i: sparse(self.comb(i)[:22], [(0xA, 0xE)])),
                 targetAfter=self.ptrs.index((seg, off)) if (seg, off) in self.ptrs else -1,
                 readied=[[self.rb(lin(p) + 0x34)[0] for p in at] for at in self.items],
                 placesAfter=[list(self.rb(self.ds(XY + 4 * i), 2)) for i in range(1, n + 1)],
                 moraleAfter=self.dsb(MORALE), quickAfter=self.dsb(QUICK), lastAfter=self.dsb(LAST), blocksAfter=self.dsb(BLOCKS),
                 percentAfter=self.dsb(PERCENT), allies=self.rb(self.area + self.dsw(0x856))[0],
                 lineMode=self.rb(lin(self.dsptr(ARENA_PTR)) + 6)[0])
        return c


def spell_id(rng):
    return min(rng.randrange(1, SPELLS + 1), SPELLS - 1)        # the draw keeps its range, so the other cases stay the same


def other(rng, c):
    return rng.randrange(len(c['records']))


def aimed(e, c, done, result):
    r = e.rb(lin(result), 6)
    off, seg = struct.unpack('<HH', r[:4])
    c.update(done=e.rb(lin(done))[0], result=[e.ptrs.index((seg, off)) if (seg, off) in e.ptrs else -1, r[4], r[5]])


def one(e, rng, kind):
    c = e.scene(rng, kind)
    me = e.ptrs[0]
    done, result = e.alloc(2), e.alloc(8)
    if kind == 'aim':
        mode = (rng.choice([0xFF, 0xFF, 0xFF, 1, 2, 0x7F]), 1, 0, 1) if rng.random() < 0.55 else \
            (rng.choice([0, 1, 2, 3, 12, 0xFF]), 0, rng.choice([0, 0, 1]), rng.choice([1, 1, 1, 0]))
        c.update(range=mode[0], attack=mode[1], squares=mode[2], takes=mode[3])
        e.attack_mode = mode[1]
        # the attack word is one of two constants: DS:830D attack, DS:830C any other aim
        e.call(e.at(0x89, 0x3888), [*me, mode[0], e.dsb(0x830D) if mode[1] else e.dsb(0x830C), mode[2], mode[3], *done, *result], limit=50_000_000)
        aimed(e, c, done, result)
        return e.finish(c)
    if kind == 'target':
        c['other'] = other(rng, c)
        e.call(e.at(0x89, 0x2DCA), [*me, *e.ptrs[c['other']], e.dsb(0x830D), *done, *result])
        aimed(e, c, done, result)
        return e.finish(c)
    if kind == 'can':
        c['other'], c['own'] = other(rng, c), rng.choice([0, 1])
        args, where = [*me, *e.ptrs[c['other']], c['own']], (0x89, 0x10AB)
    elif kind == 'search':
        c.update(range=rng.choice([1, 2, 5, 12, 0xFF]), relaxed=rng.choice([0, 1]), force=rng.choice([0, 0, 1]), own=rng.choice([0, 0, 1]))
        args, where = [*me, c['range'], c['relaxed'], c['force'], c['own'], 0], (0x89, 0x3CAC)
        args.pop()
    elif kind in ('free', 'step'):
        c['dir'] = rng.randrange(8)
        args, where = [*me, c['dir']], (0x89, 0x0860 if kind == 'free' else 0x0654)
        if kind == 'step':
            x, y = c['places'][0][0] + STEP[c['dir']][0], c['places'][0][1] + STEP[c['dir']][1]
            if not (0 <= x < 50 and 0 <= y < 25):
                return None
    elif kind in ('flee', 'count'):
        args, where = [*me], (0x89, 0x0CC0 if kind == 'flee' else 0x0D69)
    elif kind == 'percent':
        args, where = [], (0x89, 0x2A6F)
    elif kind in ('worthy', 'area', 'pick'):
        c['spell'] = rng.choice([spell_id(rng), 0x2F, 0x6C])
        flags = e.dsb(0x6A80 + 16 * c['spell'] + 6)
        if kind == 'area' and not 8 <= flags & 0xF <= 0xE or kind == 'area' and flags < 8:
            c['spell'] = rng.choice([s for s in range(1, SPELLS) if 8 <= (e.dsb(0x6A86 + 16 * s) & 0xF) <= 0xE])
        if kind == 'worthy':
            args, where = [*me, c['spell']], (0x89, 0x43EA)
        elif kind == 'area':
            args, where = [c['spell'], *result], (0x89, 0x44F8)
        else:
            args, where = [c['spell'], 1, *done], (0x89, 0x1FF7)
    elif kind == 'tread':
        c.update(base=rng.randrange(8), attempt=rng.randint(1, 5))
        e.wb(lin(done), [0xEE])
        args, where = [*me, c['attempt'], c['base'], *done], (0x4E, 0x06CA)
    elif kind == 'menu':
        args, where = [*me, *result], (0x4B, 0x0CCC)
    else:
        args, where = [*me], (0x4E, dict(finish=0x111D, key=0x117C, gate=0x251, item=0x2B8, cast=0x5D7, morale=0x1260, equip=0x151D,
                                          move=0x8C6, attack=0xCCC, turn=0)[kind])
    try:
        ax = e.call(e.at(*where), args, limit=12_000_000)[0] & 0xFF
    except RuntimeError as x:
        if kind != 'turn' or 'did not return' not in str(x):
            raise
        c['hang'] = True                                        # the endless turn Champions has too
        return c
    c['ax'] = ax
    if kind == 'tread':
        c['edge'] = e.rb(lin(done))[0]
    if kind == 'area':
        r = e.rb(lin(result), 6)
        c['square'] = [r[4], r[5]]
    if kind == 'pick':
        k = e.dsb(0xC31C)
        at = [e.dsptr(0xC31D + 4 * j) for j in range(k)]
        c.update(found=e.rb(lin(done))[0], picked=[e.ptrs.index(p) if p in e.ptrs else -1 for p in at], square=[e.dsb(0xC441), e.dsb(0xC442)],
                 several=e.dsb(0xBE76))
    return e.finish(c)


KINDS = ('aim', 'target', 'can', 'search', 'free', 'step', 'flee', 'count', 'percent', 'worthy', 'area', 'pick', 'finish', 'key', 'gate',
         'item', 'cast', 'morale', 'equip', 'tread', 'move', 'attack', 'turn', 'menu')


def order(e, rng, n):
    """004b:0601: the slots in turn order from the initiatives."""
    out = []
    for _ in range(n):
        k = rng.randint(1, 20)
        recs = [bytearray(REC) for _ in range(k)]
        init = [rng.choice([0, 1, 5, 5, 6, 10, 19]) for _ in range(k)]
        e.place(recs, [bytes([0, 0, 0, v] + [0] * 28) for v in init])
        seed = rng.getrandbits(32)
        e.set_randseed(seed)
        e.call(e.at(0x4B, 0x0601))
        at = [e.dsptr(0xC4D5 + 4 * j) for j in range(k)]
        out.append(dict(kind='order', init=init, seed=seed, after=e.randseed(), order=[e.ptrs.index(p) if p in e.ptrs else -1 for p in at]))
    return out


def walls(rng):
    """A 3D map's four planes and the party's square; open now and then, else walls and barriers of a random density."""
    dense, p = rng.choice([0, 0.2, 0.5, 0.8]), bytearray(0x400)
    for i in range(0x200):
        p[i] = (rng.randrange(1, 16) if rng.random() < dense else 0) << 4 | (rng.randrange(1, 16) if rng.random() < dense else 0)
    for i in range(0x100):
        p[0x300 + i] = rng.choice([0, 0x55, 0xFF, rng.randrange(256)])
    return bytes(p), dict(x=rng.choice([0, 15, rng.randrange(16)]), y=rng.choice([0, 15, rng.randrange(16)]), script=rng.choice([0, 0x50, 10, 0x10]))


def place(e, rng, n):
    """0051:119e and :1aa4 on a random list and arena."""
    gone = []
    e.on(0xCF, 0x0E46, lambda em: None)

    def drop(em):
        i = e.ptrs.index(e.dsptr(CUR))
        gone.append(i)
        prev = next((j for j in range(len(e.ptrs)) if e.rec(j)[NEXT:NEXT + 4] == ptrb(e.ptrs[i])), None)
        if prev is not None:                                    # the removal unlinks it
            e.wb(lin(e.ptrs[prev]) + NEXT, e.rec(i)[NEXT:NEXT + 4])
    e.on(0x61, 0x36EE, drop)
    e.quiet(('root', 0x6E7D))
    out, maps = [], random.Random(2320051)
    for _ in range(n):
        e.reset_heap()
        gone.clear()
        party, monsters = rng.randint(1, 8), rng.choice([rng.randint(0, 6), rng.randint(1, 20), rng.randint(20, 55)])
        recs = []
        for i in range(party + monsters):
            r = bytearray(REC)
            r[0xC9] = 0 if i < party + rng.choice([0, 0, 0, 1]) else 1
            r[0x29] = rng.choice([1, 1, 1, 1, 2, 2, 3, 4])
            r[0xC8] = rng.choice([1, 1, 1, 1, 1, 0])
            r[0xC7] = 0 if r[0xC8] else rng.choice([4, 6])
            r[0x3E] = rng.choice([0, 0x80, 0x67, 0x66, 0xE6, 0xE7, rng.randrange(256)])
            r[0x28] = r[0xD6] = 10
            recs.append(r)
        e.place(recs, [bytes(32)] * len(recs))
        planes, here = walls(maps)                              # the 3D map the search reads (0051:02c0)
        geo = e.alloc(0x400)
        e.wb(lin(geo), planes)
        e.set_dsptr(0xC06A, geo)
        for at, v in ((0xC073, here['x']), (0xC074, here['y']), (0xDB6C, here['script'])):
            e.set_dsb(at, v)
        area, arena = e.alloc(0x800), e.alloc(0x4E9)
        e.wb(lin(area), bytes(0x800))
        e.set_dsptr(AREA, area)
        e.set_dsptr(ARENA_PTR, arena)
        c = dict(kind='place', creatures=[[r[0xC9], r[0x29], r[0xC8], r[0xC7], r[0x3E]] for r in recs], partySize=party,
                 distance=rng.choice([0, 1, 2, 3]), extra=rng.choice([0, 0, 0, 1, 2, 5, 9, 15]), facing=rng.choice([0, 2, 4, 6]),
                 morale=rng.choice([0, 50, 100, 200]), duel=rng.choice([0] * 9 + [1]))
        fill = rng.choice([0, 0.05, 0.3, 0.5])
        cells = bytes(rng.choice([0, 1, 5, 26, 40]) if rng.random() < fill else 23 for _ in range(1250))
        e.wb(lin(arena), bytes(7) + cells)
        for at, v in ((0x83A, c['distance']), (0x83C, c['morale'])):
            e.wb(lin(area) + e.dsw(at), [v])
        e.wb(lin(area) + 0x33E, [party])
        for at, v in ((0xC4CC, c['extra']), (FACING, c['facing']), (0x8C50, c['duel']), (0xDB64, c['duel']), (BODY_COUNT, 0), (0xC4D4, 0)):
            e.set_dsb(at, v)
        e.wb(e.ds(XY), bytes(4 * 0x49))
        e.wb(e.ds(SLOTS), bytes(4 * 0x49))
        seed = rng.getrandbits(32)
        e.set_randseed(seed)
        e.call(e.at(0x51, 0x119E))
        e.call(e.at(0x51, 0x1AA4))
        k = e.dsb(XY + 3)
        c.update(cells=''.join('%03X%02X' % (i, v) for i, v in enumerate(cells) if v != 23), seed=seed, after=e.randseed(), gone=list(gone),
                 slots=[list(e.rb(e.ds(XY + 4 * j), 2)) + [e.dsb(XY + 4 * j + 3), e.ptrs.index(p) if (p := e.dsptr(SLOTS + 4 * j)) in e.ptrs else -1]
                        for j in range(1, k)],
                 bodies=[list(e.rb(e.ds(BODIES + 7 * j) + 4, 3)) + [e.ptrs.index(e.dsptr(BODIES + 7 * j))] for j in range(1, e.dsb(BODY_COUNT) + 1)],
                 faces=[e.comb(i)[9] for i in range(len(recs))], single=[e.comb(i)[0x13] for i in range(len(recs))],
                 npc=[e.rec(i)[0x3E] for i in range(len(recs))])
        c.update(here, planes=planes.hex())
        out.append(c)
    return out


FLOW = {'dispatch': ((0x4B, 0x10BB, 'move'), (0x89, 0x3888, 'aim'), (0x92, 0x0FFA, 'use'), (0x92, 0x0C66, 'view'), (0x4B, 0x14AA, 'speed'),
                     (0x4E, 0, 'ai'), (0xC5, 0, 'yell')),
        'begin': ((0x4B, 0x08AF, 'menu'), (0x4E, 0, 'ai')), 'round': (), 'clean': (), 'speed': (), 'walk': ()}


class Flow(Scene):
    """004b: the turn's frame :076c (begin), its menu :08af (dispatch), the Move :10bb with :13fb and :1001 (walk), the end of
    round :0ed0 (round), the speed menu :14aa (speed), the clean-up :0000 (clean)."""
    def __init__(self, game, kind):
        super().__init__(game)
        self.on(0x9A, 0x0523, lambda em: self.note('minute', em.arg(2) & 0xFF, em.arg(0) & 0xFF))
        self.on(0xC5, 0x21EC, lambda em: self.note('clouds', em.arg(0) & 0xFF))
        self.on(0x102, 0x00E8, lambda em: None)
        self.on(0xCF, 0x3158, lambda em: None)
        self.on(0x89, 0x3EFB, self.gods)
        for unit, off, name in FLOW[kind]:
            self.on(unit, off, lambda em, name=name: self.sub(em, name))

    def gods(self, em):
        a = self.rng.choice([0, 1])
        self.note('gods', a)
        return a

    def sub(self, em, name):
        """A routine of the menu: it writes "done" through its far pointer (move, aim, use, view)."""
        at = dict(move=0, aim=4, use=0, view=0).get(name)
        if at is None:
            self.note(name)
            if self.kind == 'begin':
                em.wb(self.who_comb(0) + 3, [0])
        else:
            done = self.rng.choice([0, 0, 1])
            self.note(name, done)
            em.wb(em.arg(at + 2) * 16 + em.arg(at), [done])

    def menu(self, em):
        offered, self.offered = self.offered, set()
        r = self.rng
        self.menus += 1
        last = self.menus >= 16
        em.set_dsb(EXTENDED, 0)
        if self.kind == 'speed':
            k = 2 if last or r.random() < 0.1 else r.choice(sorted(offered))
            self.note('speed', em.dsb(0x8C3D), *sorted(offered))
            self.note('key', k)
            return k
        if self.kind == 'walk':
            v = r.random()
            if last or v < 0.12:
                self.note('key', 'Return')
                return 0
            em.set_dsb(EXTENDED, 1)
            if v < 0.24:
                self.note('key', 'Esc')
                return 0x1B
            if v < 0.28:
                self.note('key', 'Other')
                return 0x20
            d = self.dir if v < 0.7 else r.randrange(8)
            self.note('key', DIRS[d])
            return SCANS[d]
        self.note('entries', *sorted(offered))
        v = r.random()
        if last:
            k = 12
        elif v < 0.75:
            k = 8 if 8 in offered and r.random() < 0.6 else r.choice(sorted(offered))
        else:
            em.set_dsb(EXTENDED, 1)
            k = r.choice([0x20, 0x32, 0x10, 0x1E, 0x2D])
            self.note('key', 'x%02X' % k)
            return k
        self.note('key', k)
        return k


def flow(game, count):
    out = []
    for i, kind in enumerate(FLOW):
        e, rng, part = Flow(game, kind), random.Random(2320100 + i), 0
        while part < count:
            c = e.scene(rng, kind)
            me, done = e.ptrs[0], e.alloc(2)
            n = len(c['records'])
            order = [0] + rng.sample(range(1, n), n - 1)
            c.update(order=order, dir=rng.randrange(8), speed=rng.choice([0, 1, 4, 8, 9]), done=rng.choice([0, 0, 0, 1]), limit15=rng.choice([1, 2, 3, 15]),
                     duel=rng.choice([0, 0, 0, 1]), dying=[rng.choice([0, 8, 9, 10, 0xFF]) for _ in range(n)], begun=rng.choice([0, 0, 0, spell_id(rng)]),
                     init=rng.choice([0, 0xFF, 1, 9, 0x14]))
            if kind == 'walk':
                e.dir = c['dir']
            if kind in ('begin', 'dispatch'):
                e.wb(e.who_comb(0), [c['begun']])
            if kind == 'dispatch':                              # :076c has made 0x14 a 0x13
                c['init'] = rng.choice([1, 9, 0x13])
            if kind in ('begin', 'dispatch'):
                e.wb(e.who_comb(0) + 3, [c['init']])
            if kind == 'dispatch':
                e.set_dsb(UNDEAD_LOADED, 3)
                c['undeadLoaded'] = 3
                for k in range(0x49):
                    e.set_dsptr(0xC4D5 + 4 * k, e.ptrs[order[k]] if k < n else (0, 0))
                e.set_dsb(0xC5F5, 1)
            if kind == 'round':
                for k in range(n):
                    e.wb(e.who_comb(k) + 0xE, [c['dying'][k]])
                e.set_dsb(0xC472, c['limit15'])
                e.set_dsb(0x8C50, c['duel'])
            if kind == 'speed':
                e.set_dsb(0x8C3D, c['speed'])
            e.set_dsptr(0xC443, (0, 0))
            e.set_dsb(0x8C4E, 5)                                # a fight: 0102:12a9 places only then
            e.wb(lin(done), [c['done']])
            args, where = dict(begin=([*me], 0x076C), dispatch=([*me], 0x08AF), walk=([*me, 0xFF, *done], 0x10BB), round=([*done], 0x0ED0),
                               speed=([], 0x14AA), clean=([], 0))[kind]
            arena, head = e.dsptr(ARENA_PTR), e.dsptr(HEAD)
            e.call(e.at(0x4B, where), args, limit=30_000_000)
            e.set_dsptr(ARENA_PTR, arena)
            e.finish(c)
            c.update(doneAfter=e.rb(lin(done))[0], speedAfter=e.dsb(0x8C3D), shown=e.dsb(0xC4D4), teamsAfter=[e.dsb(TEAMS), e.dsb(TEAMS + 1)], roundAfter=e.dsb(0xC471))
            if kind == 'dispatch':
                at = [e.dsptr(0xC4D5 + 4 * k) for k in range(n)]
                c.update(orderAfter=[e.ptrs.index(p) if p in e.ptrs else -1 for p in at], slotAfter=e.dsb(0xC5F5))
            out.append(c)
            part += 1
        print(kind, part)
    return out


def main(game, out, count=150):
    cases, only = [], os.environ.get('KINDS', '').split()
    e, used = Scene(game), set()
    for i, kind in enumerate(KINDS):
        if only and kind not in only:
            continue
        rng, part = random.Random(2310900 + i), []
        n = count * 3 if kind in ('aim', 'turn', 'attack') else count
        while len(part) < n:
            c = one(e, rng, kind)
            if c is not None:
                part.append(c)
                used |= {int(h[0x5C:0x5E], 16) for its in c['items'] for h in its}
        names = {}
        for c in part:
            for x in {x[0] for x in c.get('log', []) if x and isinstance(x[0], str)}:
                names[x] = names.get(x, 0) + 1
        print(kind, len(part), 'answers', sorted({c['ax'] for c in part if 'ax' in c})[:8], names, sum('hang' in c for c in part), 'endless')
        cases += part
    for fn in (order, place):
        if not only or fn.__name__ in only:
            part = fn(Scene(game), random.Random(2310950), count)
            print(fn.__name__, len(part))
            cases += part
    if not only or 'flow' in only:
        cases += flow(game, count)
    with open(out, 'w') as f:
        json.dump(dict(program='Death Knights v1.10 GAME.OVR', types={str(t): e.types[16 * t:16 * t + 16].hex() for t in sorted(used)}, cases=cases),
                  f, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], *map(int, sys.argv[3:]))
