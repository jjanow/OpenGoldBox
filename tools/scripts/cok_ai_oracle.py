#!/usr/bin/env python3
"""Champions of Krynn v1.2 monster AI oracle (lane B2, s219): two of the AI unit tpov_005b's routines run under
unicorn (cok_oracle.CokEmu) on random records, their callees trapped so each case pins only the routine's own logic.

- ``--step``: the step test tpov_005b:0743 (GAME.OVR 0xCC6A; Curse tpov_005a:073b, MonsterAi.CanStepCok). The probe
  tpov_0116:0c9d, the effect lookup tpov_00e6:2447 and the saving throw tpov_00db:113a are trapped: the probe hands
  back the case's terrain, slot and the two flags (0x1E, 0x1C), the lookup answers from the case's effect list, the
  throw from the case's save bit. The terrain cost table DS:1EE4 (4 bytes a row) and the step table DS:0396 (5 a row)
  are random per case. Output: the answer, the edge flag, the direction the probe got, the effect ids asked in order
  and the number of throws.
- ``--gate``: the turn-undead gate tpov_005b:024b (GAME.OVR 0xC772; Curse tpov_005a:024b). The target test
  tpov_0088:14a2 and the turn tpov_0088:12b7 are trapped. Output: the answer, whether the target test and the turn
  ran.

- ``--rows``: the unit's other eleven entries on small fights of 1-6 creatures with items, effects and a spell
  table: 118e finish, 1200 key, 03b9 cast test, 04b2 item, 0613 cast, 1316 morale, 1608 weapon, 095a step, 0d49
  move and attack, 004b the turn, and tpov_00e6:31e9 the bandage. The searches, lines, dice, weapon readying
  (tpov_00a8:1ea7), slot pointers (0d20), saves, guard and end of actions run for real; the attack itself, the
  cast, the item's power, the walk, the flee, the triggers and every message are trapped, logged and scripted.

Ghidra lists the parameters last-pushed first: the probe's stack holds the 0x1C flag, the 0x1E flag, the terrain,
the slot (far pointers), the direction and the creature, from the top.

Usage: python3 -P -E cok_ai_oracle.py --step|--gate|--rows OUT.json [GAMEDIR]
Nothing from the game is stored: records and tables are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402

STEP = 0xCC6A          # tpov_005b:0743
GATE = 0xC772          # tpov_005b:024b
PROBE = 0x3FFAD        # tpov_0116:0c9d, retf 0x16
LOOKUP = 0x389ED       # tpov_00e6:2447, retf 0x0A
SAVE = 0x350E5         # tpov_00db:113a, retf 0x08
TARGET = 0x1620C       # tpov_0088:14a2, retf 0x0C
TURN = 0x16021         # tpov_0088:12b7, retf 0x04
COMBAT = 0x183         # far pointer to the combat record
COST, STEPS, UNDEAD = 0x1EE4, 0x0396, 0x8859
LEVEL_HIGHEST, CLERIC, AT_CHANGE, OLD_CLERIC = 0xD6, 0xF9, 0xD7, 0x101
IDS = [0x20, 0x1E, 0x63, 0x3F, 0x6F, 0x7D, 0x81, 0x85]


class Case:
    pass


def setup(e, rng, rec):
    """Place one record with a fresh combat record; returns the combat record's linear address."""
    rec[0x17F:0x183] = bytes(4)
    e.place([bytes(rec)])
    seg, off = e.alloc(0x20)
    comb = bytes(rng.randrange(256) for _ in range(0x20))
    e.wb(seg * 16 + off, comb)
    e.wb(e.rec_lin(0) + COMBAT, struct.pack('<HH', off, seg))
    e.placed = [e.rb(e.rec_lin(0), REC)]
    return seg * 16 + off


def step(out, game):
    e = CokEmu(game)
    rng = random.Random(2190743)
    st = Case()

    def probe(em):
        st.dir = em.arg(16)
        for k, v in ((12, st.slot), (8, st.terrain), (4, st.f1e), (0, st.f1c)):
            em.wb(em.arg(k + 2) * 16 + em.arg(k), bytes([v]))
        em.pop_ret(0x16, 0)

    def lookup(em):
        i = em.arg(4) & 0xFF
        st.asked.append(i)
        em.pop_ret(0x0A, 1 if i in st.effects else 0)

    def save(em):
        st.saves += 1
        em.pop_ret(0x08, st.save)

    e.trap_ovr(PROBE, probe)
    e.trap_ovr(LOOKUP, lookup)
    e.trap_ovr(SAVE, save)
    cases = []
    for t in range(1500):
        rec = bytearray(rng.randrange(256) for _ in range(REC))
        rec[LEVEL_HIGHEST] = rng.choice([0, 3, 6, 7, 9, 0x80, 0xF0])
        lin = setup(e, rng, rec)
        comb = bytearray(e.rb(lin, 0x20))
        comb[6] = rng.choice([0, 1, 2, 3, 4, 6, 8, 12, 0xFE])
        comb[0x10] = rng.choice([0, 0, 0, 1])
        comb[0x15] = rng.randint(0, 6)
        e.wb(lin, bytes(comb))
        costs = bytes(rng.choice([0, 1, 1, 2, 3, 0xFF]) for _ in range(16))
        for i in range(16):
            e.set_dsb(COST + 4 * i, costs[i])
        steps = bytes(rng.randrange(8) for _ in range(35))
        e.wb(e.ds(STEPS), steps)
        st.terrain = rng.choice([0, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15])
        st.slot = rng.choice([0, 0, 0, 0, 3])
        st.f1e = rng.choice([0, 0, 1])
        st.f1c = rng.choice([0, 0, 1])
        st.save = rng.choice([0, 1])
        st.effects = set(i for i in IDS if rng.random() < 0.12)
        st.asked, st.saves, st.dir = [], 0, -1
        base, attempt = rng.randrange(8), rng.randint(1, 5)
        eseg, eoff = e.alloc(2)
        e.wb(eseg * 16 + eoff, b'\xEE')
        seg, off = e.ptrs[0]
        r = e.call(STEP, [seg, off, attempt, base, eseg, eoff])
        cases.append(dict(record=bytes(rec).hex(), combat=bytes(comb[:22]).hex(), costs=costs.hex(), steps=steps.hex(),
                          base=base, attempt=attempt, terrain=st.terrain, slot=st.slot, has1e=st.f1e, has1c=st.f1c,
                          save=st.save, effects=sorted(st.effects), result=r[0] & 0xFF,
                          edge=e.rb(eseg * 16 + eoff)[0], dir=st.dir, asked=st.asked, saves=st.saves))
    dump(out, 'tpov_005b:0743', STEP, cases)


def gate(out, game):
    e = CokEmu(game)
    rng = random.Random(2190249)
    st = Case()

    def target(em):
        st.targeted += 1
        em.pop_ret(0x0C, st.found)

    def turn(em):
        st.turned += 1
        em.pop_ret(0x04, 0)

    e.trap_ovr(TARGET, target)
    e.trap_ovr(TURN, turn)
    cases = []
    for t in range(800):
        rec = bytearray(rng.randrange(256) for _ in range(REC))
        rec[CLERIC] = rng.choice([0, 0, 1, 5, 0x80, 0xFF])
        rec[AT_CHANGE] = rng.choice([0, 1, 4, 9, 0x90])
        rec[OLD_CLERIC] = rng.choice([0, 2, 5, 10, 0x81])
        lin = setup(e, rng, rec)
        comb = bytearray(e.rb(lin, 0x20))
        comb[0x11] = rng.choice([0, 0, 1, 2, 3, 0x80])
        e.wb(lin, bytes(comb))
        undead = rng.choice([0, 1, 2, 3, 0x81])
        e.set_dsb(UNDEAD, undead)
        st.found = rng.choice([0, 1])
        st.targeted = st.turned = 0
        seg, off = e.ptrs[0]
        r = e.call(GATE, [seg, off])
        cases.append(dict(record=bytes(rec).hex(), combat=bytes(comb[:22]).hex(), limit=undead, found=st.found,
                          result=r[0] & 0xFF, targeted=st.targeted, turned=st.turned))
    dump(out, 'tpov_005b:024b', GATE, cases)


# ---- --rows: the unit's other entries on small fights ----
ROWS = dict(finish=0xD6B5, key=0xD727, bandage=0x3978F, decide=0xC8E0, item=0xC9D9, cast=0xCB3A, morale=0xD83D,
            equip=0xDB2F, move=0xCE81, attack=0xD270, turn=0xC572)
SLOTTED, REBUILD = 0x372C6, 0x3F685          # tpov_00e6:0d20 (slot pointers, hands), tpov_0116:0375 (cell grid)
ARENA_PTR, SLOTS, PTRS, HEAD, CURRENT = 0x6A2E, 0x623F, 0x68D1, 0x609A, 0x6096
EFFECTS, ITEMS_AT = 0xE3, 0x143
POINTERS = [(EFFECTS, EFFECTS + 4), (ITEMS_AT, 0x17B), (0x17F, 0x187)]
TERRAINS = [23] * 14 + [0, 0x1C, 0x1C, 0x1E, 0x1E, 1, 5, 10, 26, 27, 30, 31, 36, 40, 50, 56, 60, 62, 64, 65, 0x3B,
                        0x3C, 0x40]
EFFECT_IDS = [0x20, 0x1E, 0x63, 0x3F, 0x4A, 0x4B, 0x5B, 0x33, 0x0D, 0x3A]
SPELLS = 101


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else bytes(4)


def lin(p):
    return p[0] * 16 + p[1]


class Rows:
    def __init__(self, game):
        self.e = e = CokEmu(game)
        folder = game or os.environ['GOLDBOX_COK_DIR']
        name = [f for f in os.listdir(folder) if f.upper() == 'ITEMS'][0]
        with open(os.path.join(folder, name), 'rb') as f:
            self.types = f.read()[2:2 + 16 * 128]
        self.log = []
        for off, n in ((0x37F10, 0), (0x37DCD, 4), (0x3709C, 4), (0x3776D, 2), (0x3FC7B, 8),
                       (0x28B01, 6), (0x37E29, 12), (0x3544D, 4)):
            e.trap_ovr(off, e.ret(n, 0))
        e.trap_ovr(0x3F9FF, e.ret(6, 0))
        e.trap_start(0xFD, 0x2F, e.ret(0, 0))
        e.trap_start(0x614, 0x3C2, lambda em: em.pop_ret(0, 1 if self.keys else 0))
        e.trap_start(0x614, 0x25B, lambda em: em.pop_ret(0, self.keys.pop(0) if self.keys else 0x41))
        e.trap_start(0x614, 0x45C, e.ret(0, 0))
        e.trap_start(0x521, 0x353, e.ret(12, 0))

        def plain(off, n, name, ax=0, arg=None):
            def f(em):
                self.log.append([name] if arg is None else [name, em.arg(arg) & 0xFF])
                em.pop_ret(n, ax)
            e.trap_ovr(off, f)
        plain(0x18F4C, 0, 'gods')
        plain(0x15B31, 4, 'flee', 1)
        plain(0x3FDE8, 10, 'face', 0, 4)
        plain(0x34194, 10, 'gone', 0, 4)

        def out(em):  # the removal tpov_00db:133c does nothing for a creature out of play (:1358)
            if em.rb(em.arg(8) * 16 + em.arg(6) + 0x189, 1)[0]:
                self.log.append(['out'])
            em.pop_ret(10, 0)
        e.trap_ovr(0x352E7, out)
        plain(0x16021, 4, 'undead')

        def trigger(em):
            i = em.arg(4) & 0xFF
            if i in (0x0E, 0x11):
                self.log.append(['trigger', i])
            if i == 0x11 and self.morale:
                m = self.morale.pop(0)
                if m >= 0:
                    em.set_dsb(0x6B3E, m)
            em.pop_ret(6, 0)
        e.trap_ovr(0x34527, trigger)

        def down(c, how):  # what the free attacks or the guards do to the walker: 1 out of play, 2 helpless
            if how == 1:
                self.e.wb(c + 0x188, [6, 0])
            elif how == 2:
                at = struct.unpack('<HH', self.e.rb(c + EFFECTS, 4))
                # Not 0x4A / 0x4B: their removal on fleeing is trapped, so here they are still in the list.
                while at != (0, 0) and self.e.rb(at[1] * 16 + at[0], 1)[0] in (0x4A, 0x4B):
                    at = struct.unpack('<HH', self.e.rb(at[1] * 16 + at[0] + 5, 4))
                if at != (0, 0):
                    self.e.wb(at[1] * 16 + at[0], [0x33])

        def free(em):  # the free attacks tpov_0088:0986
            self.log.append(['free'])
            down(lin(em.dsptr(CURRENT)), self.free)
            em.pop_ret(6, 0)
        e.trap_ovr(0x156F0, free)
        plain(0x34D6E, 6, 'terrain')  # tpov_00db:0dc3

        def pay(em):  # the one-square move tpov_0088:077a
            c = lin(em.dsptr(CURRENT))
            self.log.append(['walk'])
            comb = struct.unpack('<HH', em.rb(c + COMBAT, 4))
            at = comb[1] * 16 + comb[0] + 6
            em.wb(at, [max(0, em.rb(at)[0] - self.cost)])
            down(c, self.walk)
            em.pop_ret(6, 0)
        e.trap_ovr(0x154E4, pay)

        def attack(em):
            who, ammo = self.index(em, 10), self.item(em, 4)
            self.log.append(['attack', who, em.arg(8) & 0xFF, ammo])
            done, kills = self.outcomes.pop(0) if self.outcomes else (1, 0)
            em.wb(em.arg(2) * 16 + em.arg(0), [done])
            if kills and who >= 0:
                em.wb(lin(self.ptrs[who]) + 0x188, [6, 0])
            em.pop_ret(18, 0)
        e.trap_ovr(0x167AF, attack)

        def cast(em):
            self.log.append(['cast', em.arg(6) & 0xFF])
            em.wb(em.arg(2) * 16 + em.arg(0), [self.took])
            em.pop_ret(8, 0)
        e.trap_ovr(0x17627, cast)
        # A spell begun earlier (tpov_00ba:1415): the spell, then two flags and the done byte.
        plain(0x2F020, 10, 'cast', 0, 8)

        def use(em):
            self.log.append(['use', self.item(em, 4)])
            em.wb(em.arg(2) * 16 + em.arg(0), [1])
            em.pop_ret(8, 0)
        e.trap_ovr(0x29242, use)
        e.trap_ovr(0x16C57, lambda em: em.pop_ret(8, self.cure))
        e.trap_ovr(0x1620C, lambda em: em.pop_ret(12, self.undead))
        e.trap_ovr(0x2EAD6, lambda em: em.pop_ret(2, self.ranges[em.arg(0) & 0xFF]))

    def index(self, em, k):
        p = (em.arg(k + 2), em.arg(k))
        return next((i for i, q in enumerate(self.ptrs) if lin(q) == lin(p)), -1)

    def item(self, em, k):
        p = (em.arg(k + 2), em.arg(k))
        return next((i for i, q in enumerate(self.items[0]) if lin(q) == lin(p)), -1)

    def make_items(self, rng, n):
        out, used, power = [], set(), rng.random() < 0.5
        weapons = [t for t in range(1, 128) if self.types[16 * t] == 0 and self.types[16 * t + 1]]
        for _ in range(n):
            t = rng.choice([rng.choice(weapons), rng.choice(weapons), 0x1E, 0x0C, 0x27, rng.randrange(1, 128)])
            b = bytearray(0x3F)
            b[0x2E], b[0x32] = t, rng.choice([0, 0, 1, 2, 5, 0xFF])
            b[0x36], b[0x39] = rng.choice([0, 0, 0, 0, 1]), rng.choice([0, 1, 5, 20])
            if power:
                b[0x3D] = rng.choice([0, 1, 3, 7, 20, 0x38, 0x39, 0x50, rng.randrange(1, 0x7B)])
                b[0x3E] = rng.choice([0, 0, 1, 0x80, 0x7F])
            slot = self.types[16 * t]
            if slot not in used and slot < 14 and rng.random() < 0.5:
                b[0x34] = 1
                used.add(slot)
            out.append(b)
        return out

    def record(self, rng, first):
        r = bytearray(REC)
        for k in range(0x10, REC):
            if rng.random() < 0.08:
                r[k] = rng.randrange(256)
        r[0x13] = rng.choice([3, 5, 6, 12])
        r[0x5A], r[0x5B] = rng.choice([1, 2, 5, 7]), rng.choice([0, 2, 5, 5, 6])
        r[0x62] = rng.randint(1, 80)
        r[0x197] = rng.randint(0, r[0x62])
        r[0x198] = rng.choice([3, 6, 9, 12, 15, 24])
        r[0xE7] = rng.choice([0, 0x80, 0x8A, 0xB2, 0xB4, 0xC0, 0xFF])
        for k in range(5):
            r[0xD0 + k] = rng.randrange(2, 21)
        r[0x188] = rng.choice([0, 0, 0, 0, 5])
        r[0x189] = 1 if r[0x188] == 0 else 0
        r[0x18A] = rng.choice([0, 1])
        r[0x18B] = rng.choice([0, 1])
        r[0x10B], r[0x10C] = rng.choice([2, 2, 3, 4]), rng.choice([0, 0, 2])
        r[0x10D], r[0x10E], r[0x10F], r[0x110] = rng.choice([1, 2]), 0, rng.choice([2, 4, 8]), 0
        r[0x111] = rng.choice([0, 1, 3])
        r[0x11A] = rng.choice([0xFF, 0xFF, rng.randrange(256)])
        r[0x17F - 4] = 0
        r[0x18F], r[0x190] = rng.choice([0, 1, 2]), 0
        if first and rng.random() < 0.9:
            r[0x188], r[0x189] = 0, 1
        for a, b in POINTERS:
            r[a:b] = bytes(b - a)
        return r

    def combat(self, rng):
        c = bytearray(0x20)
        c[0] = rng.choice([0, 0, 0, 0, rng.randrange(1, 100)])
        c[1], c[2] = rng.choice([0, 1, 1]), rng.choice([0, 1, 1])
        c[3] = rng.choice([0, 1, 5, 10, 19, 20])
        c[6] = rng.choice([0, 1, 2, 4, 6, 12, 18, 24])
        c[9] = rng.randrange(8)
        c[0xE] = rng.choice([0, 2])
        c[0x10] = rng.choice([0, 0, 0, 0, 0, 1])
        c[0x11] = rng.choice([0, 1])
        c[0x13] = rng.choice([0, 0, 0, 1])
        c[0x14] = rng.choice([0, 0, 0, 1])
        c[0x15] = rng.randint(0, 6)
        return c

    def case(self, rng, kind):
        e = self.e
        e.reset_heap()
        self.log.clear()
        world, area = e.alloc(0x800), e.alloc(0x800)
        e.set_dsptr(0x4B28, world)
        e.set_dsptr(0x4B2C, area)
        limit, modifier, no_use = rng.choice([0, 20, 50, 90, 100]), rng.choice([0, 0, 3]), rng.choice([0] * 9 + [1])
        for p in (world, area):
            e.wb(lin(p), bytes(0x800))
        e.wb(lin(world) + 0x1CA, struct.pack('<H', no_use))
        e.wb(lin(area) + 0x58C, struct.pack('<H', limit))
        loaded = rng.choice([0, 1, 2, 3])  # DS:8859, the undead monsters loaded (the turn-undead gate)
        e.set_dsb(UNDEAD, loaded)
        e.wb(lin(area) + 0x6E4, struct.pack('<H', modifier))
        arena = e.alloc(0x4E9)
        e.set_dsptr(ARENA_PTR, arena)
        e.wb(lin(arena), bytes(7))
        n = rng.randint(1, 6)
        cx, cy = (rng.choice([0, 1, 48, 49]), rng.choice([0, 1, 23, 24])) if rng.random() < 0.2 else \
            (rng.randrange(3, 46), rng.randrange(3, 21))
        obst = rng.choice([0.0, 0.05, 0.2, 0.5])  # around the fight only; floor (23) elsewhere
        cells = bytes(rng.choice(TERRAINS) if abs(i % 50 - cx) < 7 and abs(i // 50 - cy) < 7 and rng.random() < obst
                      else 23 for i in range(1250))
        e.wb(lin(arena) + 7, cells)
        spread = rng.choice([1, 2, 4])
        places = [(cx, cy, 1)]
        for _ in range(200):
            if len(places) == n:
                break
            x, y = cx + rng.randint(-spread, spread), cy + rng.randint(-spread, spread)
            if 0 <= x < 50 and 0 <= y < 25 and all((x, y) != p[:2] for p in places):
                big = rng.random() < 0.1 and x < 49 and y < 24
                places.append((x, y, rng.choice([2, 3, 4]) if big else 1))
        n = len(places)
        self.ptrs = [e.alloc(REC) for _ in range(n)]
        comb = [e.alloc(0x20) for _ in range(n)]
        self.items, effects = [], []
        recs = [self.record(rng, i == 0) for i in range(n)]
        if kind in ('attack', 'move', 'turn', 'equip') and n > 1:
            recs[1][0x18A] = 1 - recs[0][0x18A]
        combats = [self.combat(rng) for _ in range(n)]
        if kind in ('attack', 'turn'):
            combats[0][3] = rng.choice([1, 5, 10, 19, 19])
        # Never itself: the program has no such target, and the facing store is in the trapped drawing call.
        targets = [rng.choice([-1, rng.randrange(1, n)]) if i == 0 and n > 1 else -1 for i in range(n)]
        yeller = rng.randrange(n) if rng.random() < 0.3 else -1
        for i, r in enumerate(recs):
            its = self.make_items(rng, rng.randint(0, 6) if i == 0 else rng.choice([0, 0, 1]))
            at = [e.alloc(0x3F) for _ in its]
            self.items.append(at)
            for k, b in enumerate(its):
                b[0x2A:0x2E] = ptrb(at[k + 1] if k + 1 < len(at) else None)
                e.wb(lin(at[k]), bytes(b))
            ids = [x for x in EFFECT_IDS if rng.random() < 0.06]
            if yeller >= 0 and i == 0 and 0x5B not in ids and rng.random() < 0.7:
                ids.append(0x5B)
            nodes = [e.alloc(9) for _ in ids]
            for k, x in enumerate(ids):
                e.wb(lin(nodes[k]), bytes([x, 0, 0, 0xFF, 0]) + ptrb(nodes[k + 1] if k + 1 < len(ids) else None))
            effects.append(ids)
            r[EFFECTS:EFFECTS + 4] = ptrb(nodes[0] if nodes else None)
            r[ITEMS_AT:ITEMS_AT + 4] = ptrb(at[0] if at else None)
            r[0x17F:0x183] = ptrb(self.ptrs[i + 1] if i + 1 < n else None)
            r[0x183:0x187] = ptrb(comb[i])
            e.wb(lin(self.ptrs[i]), bytes(r))
            combats[i][0xA:0xE] = ptrb(self.ptrs[targets[i]] if targets[i] >= 0 else None)
            e.wb(lin(comb[i]), bytes(combats[i]))
            x, y, size = places[i]
            e.wb(e.ds(SLOTS + 4 * (i + 1)), [x, y, i + 1, size])
            e.wb(e.ds(PTRS + 4 * (i + 1)), ptrb(self.ptrs[i]))
        e.set_dsb(SLOTS + 3, n + 1)
        e.wb(e.ds(SLOTS + 4 * (n + 1)), bytes(4))
        e.wb(e.ds(PTRS + 4 * (n + 1)), bytes(4))
        e.set_dsptr(HEAD, self.ptrs[0])
        e.set_dsptr(CURRENT, self.ptrs[0])
        e.set_dsptr(0x71A7, self.ptrs[yeller] if yeller >= 0 else (0, 0))
        e.wb(e.ds(0x5886), self.types)
        for p in self.ptrs:
            e.call(SLOTTED, list(p))
        e.call(REBUILD)
        table = []
        for s in range(SPELLS):
            row = [rng.choice([0, 1, 3, 5, 7, 7]), rng.choice([0, 1, 1, 1]), rng.choice([0, 1, 2]),
                   rng.choice([0, 1, 2]), rng.randrange(5)]
            table += row
            if s:
                for at, v in zip((0x31C0, 0x31C1, 0x31C2, 0x31BB, 0x31BC), row):
                    e.set_dsb(at + 16 * s, v)
        self.ranges = [rng.choice([0, 1, 2, 5, 12]) for _ in range(256)]
        self.took, self.cure, self.undead = rng.choice([0, 1]), rng.choice([0, 1]), rng.choice([0, 0, 1])
        self.cost = rng.choice([1, 2, 3])
        self.morale = [rng.choice([-1, -1, -1, 0, 30, 90]) for _ in range(2)]
        self.outcomes = [(rng.choice([0, 1]), rng.choice([0, 0, 1])) for _ in range(4)]
        keyed = kind == 'key' or rng.random() < 0.15
        self.keys = [rng.choice([0x32, 0x20, 0x2D, 0x41])] if keyed else []
        if self.keys and rng.random() < 0.2:
            self.keys.insert(0, 0)
        teams, quick = [rng.choice([0, 1, 3, 3]), rng.choice([0, 1, 3, 3])], rng.choice([0, 1])
        hp, morale, facing = rng.choice([0, 5, 50, 100]), rng.randrange(103), rng.choice([0, 2, 4, 6])
        last, blocks = rng.choice([8, rng.randrange(8)]), rng.choice([0, 0, 1, 2])
        for at, v in ((0x6B2C, teams[0]), (0x6B2D, teams[1]), (0x7198, quick), (0x7197, hp), (0x6B3E, morale),
                      (0x6D87, facing), (0x43C8, last), (0x43C9, blocks), (0x71AB, 0), (0x71AD, 0), (0x4B49, 5)):
            e.set_dsb(at, v)
        seed = rng.randrange(2 ** 32)
        e.set_randseed(seed)
        hurt = random.Random(seed)
        self.free, self.walk = hurt.choice([0] * 7 + [1, 2]), hurt.choice([0] * 5 + [1, 2, 2])
        before = [e.rb(lin(p), REC) for p in self.ptrs]
        case = dict(kind=kind, seed=seed, cells=''.join('%03X%02X' % (i, v) for i, v in enumerate(cells) if v != 23), places=places,
                    records=[sparse(b) for b in before], combats=[sparse(e.rb(lin(p), 0x20), True) for p in comb],
                    items=[[e.rb(lin(p), 0x3F).hex() for p in at] for at in self.items], effects=effects,
                    target=targets[0], yeller=yeller, table=bytes(table).hex(), ranges=bytes(self.ranges[:SPELLS]).hex(),
                    took=self.took, cure=self.cure, undead=self.undead, cost=self.cost, script=list(self.morale),
                    outcomes=list(self.outcomes), keys=list(self.keys), teams=teams, quick=quick, hp=hp, morale=morale,
                    facing=facing, last=last, blocks=blocks, limit=limit, modifier=modifier, noUse=no_use, undeadLoaded=loaded,
                    free=self.free, walk=self.walk)
        args = list(self.ptrs[0])
        if kind == 'bandage':
            args = [rng.choice([0, 1])]
            case['flag'] = args[0]
        elif kind == 'decide':
            case['spell'], case['least'] = rng.choice([3, rng.randrange(1, SPELLS)]), rng.randint(1, 7)
            args += [case['spell'], case['least']]
        elif kind == 'cast':
            at = lin(self.ptrs[0]) + 0x1E
            slots = [rng.randrange(1, SPELLS) if rng.random() < 0.1 else 0 for _ in range(0x3A)]
            e.wb(at, slots)
            case['records'][0] = sparse(e.rb(lin(self.ptrs[0]), REC))
        elif kind == 'turn':
            e.wb(lin(self.ptrs[0]) + 0x1E, bytes(0x3A))
            if rng.random() < 0.3:
                e.wb(lin(self.ptrs[0]) + 0x1E + rng.randrange(1, 0x3A), [rng.randrange(1, SPELLS)])
            case['records'][0] = sparse(e.rb(lin(self.ptrs[0]), REC))
        try:
            r = e.call(ROWS[kind], args, limit=12_000_000)
        except RuntimeError as x:
            # The program's endless turn: a cursed ranged weapon in hand and an enemy adjacent (0d49 stops to change the
            # weapon, 1608 may not, 004b calls 0d49 again).
            if kind != 'turn' or 'did not return' not in str(x):
                raise
            case['hang'] = True
            return case
        target = struct.unpack('<HH', e.rb(lin(comb[0]) + 0xA, 4))
        effects_after, at = [], struct.unpack('<HH', e.rb(lin(self.ptrs[0]) + EFFECTS, 4))
        while at != (0, 0):
            node = e.rb(at[1] * 16 + at[0], 9)
            effects_after.append(node[0])
            at = struct.unpack('<HH', node[5:9])
        case.update(result=r[0] & 0xFF, recordsAfter=[sparse(e.rb(lin(p), REC)) for p in self.ptrs],
                    combatsAfter=[sparse(e.rb(lin(p), 0x20), True) for p in comb],
                    readied=[[e.rb(lin(p) + 0x34)[0] for p in at] for at in self.items],
                    targetAfter=next((i for i, p in enumerate(self.ptrs) if (p[1], p[0]) == target), -1),
                    effectsAfter=effects_after,
                    log=[list(x) for x in self.log], seedAfter=e.randseed(), quickAfter=e.dsb(0x7198),
                    moraleAfter=e.dsb(0x6B3E), lastAfter=e.dsb(0x43C8), blocksAfter=e.dsb(0x43C9))
        return case


def sparse(b, combat=False):
    skip = [(0xA, 0xE)] if combat else POINTERS
    return ''.join('%03X%02X' % (k, v) for k, v in enumerate(b) if v and not any(a <= k < z for a, z in skip))


def rows(out, game):
    o = Rows(game)
    rng = random.Random(int(os.environ.get('SEED', 227016)))
    cases, only = [], os.environ.get('KINDS', '').split()
    for kind in ROWS:
        if only and kind not in only:
            continue
        for _ in range(200):
            cases.append(o.case(rng, kind))
        cs = cases[-200:]
        names = {}
        for c in cs:
            for x in {x[0] for x in c.get('log', [])}:
                names[x] = names.get(x, 0) + 1
        print(kind, 'results', sorted({c['result'] for c in cs if 'result' in c}), names, sum('hang' in c for c in cs), 'endless')
    dump(out, 'tpov_005b rows', ROWS['turn'], cases)


def dump(out, name, off, cases):
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump(dict(program='CoK v1.2 GAME.OVR', routine=name, offset=off, cases=cases), f, separators=(',', ':'))
    print(len(cases), 'cases')


if __name__ == '__main__':
    a = sys.argv[1:]
    if len(a) not in (2, 3) or a[0] not in ('--step', '--gate', '--rows'):
        raise SystemExit(__doc__)
    {'--step': step, '--gate': gate, '--rows': rows}[a[0]](a[1], a[2] if len(a) == 3 else None)
