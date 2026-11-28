#!/usr/bin/env python3
"""The AI's turn and its units run by the program itself (v1.3, por_emu.py / unicorn), for GoldBox.Core's
AiTurnProgramTests (docs/re/combat-ai.md; s64 lane R).

Usage: python3 -I por_aiturn_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

Set-up as por_round_oracle.py (its RoundOracle: creatures, combat records, the combat map on floor cells, DS:5582 from
ITEMS, the spell oracle's base traps). Cases (fixed seed):
- keys: the AI's key check 0xBB81(creature) with the key test START 0xA6FD and the key read START 0x89E9 scripted
  (no key; a key; a 0 then an extended key), the message START 0x2233 and Alt-X 0x1638E logged; the result, every
  creature's record, combat +3 and DS:6E30.
- weapon: ready the best weapon 0xBF8A(creature) with the item toggle 0x2250A, the stat recalculation START 0x1758,
  the attacks left 0x1351E and the enemy test START 0x2FD3 (on the combat map's target list) run for real; the item
  handlers (0x2AEEA) of items with 0x3E > 0x7F (returned at once), the row-24 text START 0x2233 (00BA:1693: the
  refusal) and the panel START 0x1583 logged; 0x2250A on a nil item is logged and returns at once (s53 decision 6).
  The creature's record and items after.
- turn: the AI's turn 0xABCF(creature) whole on a combat map with obstacles (DS:49F3 = 5, a zeroed VM zone DS:49D6 for
  MakeAttack's $6E70 / $6E71, attack phase 1 or 2): the key check 0xBB81 (no key), morale 0xBC97, the item choice
  0xAFA4, turn undead 0xADC3 / 0x13965, the spell choice 0xB105, ready the best weapon 0xBF8A, the target search
  0x15FDF, move / attack 0xB6FC, one step 0xB3B2, the step test 0xB235, the finish 0xBB0F / START 0x3226, the moves
  0x12F0D / 0x130AD, the flee 0x13465, MakeAttack 0x1407F (logged on entry), the sweep 0x1367D, the effect handlers
  (0x2AEEA, logged on entry), the status change 0x2BDF0 and the map removal 0x3154B run for real. Trapped: the item
  use 0x22AC4 and the casts 0x14C0F (its done scripted) / 0x27C38 (logged), Delay START 0xA69C, the sprite START
  0x53B1, the texts START 0x228C (00BA:16EC) / 0x2233 (logged), and the base's drawing and sound.
- move: the player's move 0xA1E6(var done, creature) with 0xA54C, 0x15193, 0x130AD, 0x12F0D, 0x2B9D1, 0x13465, START
  0x1713 / 0x31D7 / 0x39A3 / 0x39E6, the sweep 0x1367D, 0x13FF1 and MakeAttack run; the menu routine 0x2CC8C (a
  direction key H I M Q P O K G, Return, Escape = 0, another key) and the yes/no 0x2D9A0 scripted and logged.
- start: the fight start 0xE402 whole: the arena 0xD815 with the dungeon / wilderness builders 0xCDE1 / 0xD785 (on GEO
  maps, or wilderness squares whose code 0xCE75 names), the combat records 0xD8B2 (START 0x1758, GetMem), the
  placement 0xDFC6 (0x1CC10 taking creatures off the list), the trigger-8 effects (0x2B1E4) and 0x15074 run. Trapped:
  the tile set loader 0x31A8E (logged), the picture slot clear 0x2E55D, START 0x6BD5 (picture free), 0x76B6 (text),
  0x8AB2 (key read), 0x6ACE (window), 0x3728 (redraw).
Roots (e.call): 0xBB81, 0xBF8A, 0xABCF, 0xA1E6, 0xE402; 0xCE75 (choosing the wilderness squares); START 0x1758 (each weapon case's record is the state after one real
recalculation).
Traps (all sections): START (linear) 0xA6FD, 0x89E9 (scripted), 0x2233, 0x1583 (logged), 0xA69C, 0x53B1, 0x228C
(logged), 0x6BD5, 0x76B6, 0x8AB2, 0x6ACE, 0x3728, and the base's 0x2B8B, 0x257E, 0x25C9, 0x7E4E, 0x2383, 0x8C85, 0x8BBC, 0xB1BF (GetMem), 0xB1D4, 0x3AF7,
0x6192; GAME.OVR 0x1638E (logged), 0x2250A (nil item only), 0x2AEEA (weapon: logged and returned; turn: logged, run),
0x22AC4, 0x14C0F, 0x27C38, 0x2CC8C, 0x2D9A0, 0x31A8E, 0x2E55D, and the base's 0x310D0, 0x32123, 0x2AA87, 0x2CFCA, 0x319D2, 0x30C65 (the map traps
0x31321 / 0x31349 / 0x317E1 answer only outside map mode: every case here is in map mode). START 0x1758 and
GAME.OVR 0x3154B / 0x1407F are untrapped.
The output holds creature bytes made up here; it belongs in tests/fixtures-private only.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import por_spell_oracle as so  # noqa: E402
from por_round_oracle import RoundOracle, weapon_types, item, effect, FLOOR, ARROWS, BOLTS  # noqa: E402
from por_emu import Emu  # noqa: E402

KEYCHECK, WEAPON, TOGGLE, ALTX, DISPATCH = 0xBB81, 0xBF8A, 0x2250A, 0x1638E, 0x2AEEA
KEY_TEST, KEY_READ, MESSAGE, RECALC, PANEL = 0xA6FD, 0x89E9, 0x2233, 0x1758, 0x1583  # START linear (seg*16+off)
SHIELD = 0x3B


class AiTurnOracle(RoundOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        self.log = []
        self.keys = []
        self.ptrs = []
        e.trap_start(0, KEY_TEST, self._key_test)
        e.trap_start(0, KEY_READ, self._key_read)
        e.trap_start(0, MESSAGE, self._message)
        e.trap_ovr(ALTX, self._altx)
        e.trap_start(0, PANEL, self._logged('panel', 4))
        e.traps.pop(RECALC)  # START 0x1758 runs for real
        self.real_toggle = None

    def index(self, p):
        return self.ptrs.index(p) if p in self.ptrs else -1

    def _key_test(self, em):
        em.pop_ret(0, 1 if self.keys and self.keys[0] is not None else 0)
        if self.keys and self.keys[0] is None:
            self.keys.pop(0)

    def _key_read(self, em):
        k = self.keys.pop(0) if self.keys else 0
        em.pop_ret(0, k or 0)

    def _pstring(self, seg, off):
        b = self.e.rb(seg * 16 + off, 256)
        return b[1:1 + b[0]].decode('latin-1')

    def _message(self, em):
        self.log.append(['message', self._pstring(em.arg(2), em.arg(0))])
        em.pop_ret(4)

    def _altx(self, em):
        self.log.append(['altx'])
        em.pop_ret(0)

    def _logged(self, name, nbytes):
        def f(em):
            self.log.append([name, self.index((em.arg(2), em.arg(0)))])
            em.pop_ret(nbytes)
        return f


def key_cases(o, rnd, n):
    e = o.e
    out = []
    for _ in range(n):
        k = rnd.randint(1, 6)
        cs = []
        for j in range(k):
            r = bytearray(so.creature(rnd))
            r[0x10D] = rnd.choice([1, 1, 1, 0])
            r[0x10C] = rnd.choice([0, 0, 0, 1, 2, 5])
            r[0x10E] = rnd.choice([0, 0, 1])
            r[0x10F] = rnd.choice([0, 1, 1])
            r[0x84] = rnd.choice([0, 0, 0x80, 0xB3, 0x7F])
            cs.append({'record': r.hex(), 'effects': [], 'items': []})
        ptrs = o.build(cs)
        o.ptrs = ptrs
        combats = []
        for p in ptrs:
            cb = bytes(rnd.randrange(256) for _ in range(0x16))
            e.wb(o.combat(p), cb)
            combats.append(cb.hex())
        key = rnd.choice(['none', 'none', 'space', 'space', 'M', 'altM', 'altX', 'minus', 'other', 'zero'])
        script = {'none': [None], 'space': [0x20], 'M': [0x32], 'altM': [0, 0x32], 'altX': [0, 0x2D], 'minus': [0x2D],
                  'other': [rnd.choice([0x41, 0x0D, 0x1B, 0x31])], 'zero': [0, rnd.choice([0, 0x48, 0x1F])]}[key]
        o.keys = list(script)
        o.log = []
        quick = rnd.randrange(2)
        e.set_dsb(0x6E30, quick)
        cur = rnd.randrange(k)
        r = e.call(KEYCHECK, [*ptrs[cur]])[0] & 0xFF
        out.append({'creatures': cs, 'combat': combats, 'current': cur, 'keys': script, 'quick': quick,
                    'result': r, 'log': o.log, 'quickAfter': e.dsb(0x6E30),
                    'after': [o.read_creature(p)['record'] for p in ptrs], 'afterCombat': [o.read_combat(p) for p in ptrs]})
    return out


def weapon_item(rnd, t, readied):
    b = bytearray.fromhex(item(t, readied, rnd.choice([1, 1, 1, 0, 3, 10, 20])))
    b[0x35] = rnd.choice([0, 0, 0, 1, 2, 3, 0xFF, 0xFE])  # plus
    b[0x36] = 1 if rnd.random() < 0.12 else 0  # cursed
    b[0x37], b[0x38] = rnd.choice([(10, 0), (50, 0), (0, 1), (0, 0)])
    v = rnd.random()
    if v < 0.06:
        b[0x3E], b[0x3D] = 0x84, rnd.randrange(0, 0x30)
    elif v < 0.1:
        b[0x3D] = 0x53
    elif v < 0.14:
        b[0x3E] = rnd.choice([0x81, 0x90])
    return b.hex()


def weapon_cases(o, rnd, n):
    e = o.e
    kinds = weapon_types(o.base)
    pool = [t for v in kinds.values() for t in v] + [0x55, 0x55, 0x56, 0x57]
    out = []
    o.map_mode = True
    for _ in range(n):
        k = rnd.randint(1, 6)
        cs = []
        for j in range(k):
            r = bytearray(so.creature(rnd))
            r[0x10D], r[0x10C] = 1, 0
            r[0x10E] = 1 if j == 0 else rnd.choice([0, 0, 1])
            r[0x10F] = 1
            r[0x6C] = 1
            r[0xB0] = rnd.choice([0xFF, 0xFF, 1, 2, 4, 8, 0x10, 0x20, 0x40, 0x80, rnd.randrange(256)])
            r[0xA3] = rnd.choice([0, 1, 1, 2, 3])
            r[0xA5] = rnd.choice([0, 2, 4, 6, 8, 10])
            r[0xA7] = rnd.choice([0, 0, 1, 3, 0xFF])
            r[0xA0] = rnd.randrange(9)
            r[0x76] = rnd.choice([0, 0, 1, 0xFF])
            items = []
            if j == 0:
                for _ in range(rnd.choice([0, 1, 2, 2, 3, 3, 4, 5, 6])):
                    kind = rnd.random()
                    if kind < 0.65:
                        t = rnd.choice(pool)
                    elif kind < 0.8:
                        t = SHIELD
                    elif kind < 0.92:
                        t = rnd.choice([ARROWS, BOLTS])
                    else:
                        t = rnd.choice([0x30, 0x3C, 0x40, 0x10 + rnd.randrange(0x30)])
                    items.append(weapon_item(rnd, t, rnd.random() < 0.35))
            cs.append({'record': r.hex(), 'effects': [], 'items': items})
        ptrs = o.build(cs)
        o.ptrs = ptrs
        for p in ptrs:
            o.set_equipment(p)
        taken = set()
        cx, cy = rnd.randrange(5, 44), rnd.randrange(5, 19)
        places = [(cx, cy, 1)]
        taken.add((cx, cy))
        for j in range(1, k):
            spread = rnd.choice([1, 1, 3, 8])
            while True:
                x, y = cx + rnd.randint(-spread, spread), cy + rnd.randint(-spread, spread)
                if (x, y) not in taken and 1 <= x < 49 and 1 <= y < 24:
                    taken.add((x, y))
                    break
            places.append((x, y, 1))
        o.setup_map({'cells': bytes([FLOOR] * 1250).hex(), 'places': places}, ptrs)
        e.set_dsb(0x49F3, 5)
        o.fresh_zone1(0, 0)
        for p in ptrs:
            cb = bytearray(0x16)
            cb[4] = rnd.choice([1, 2])
            cb[3] = rnd.randrange(1, 12)
            e.wb(o.combat(p), cb)
        e.set_dsptr(0x5D92, ptrs[0])
        o.log = []
        e.call((0, RECALC), [*ptrs[0]])  # the record a fight would hold
        before = o.read_creature(ptrs[0])
        before_combat = o.read_combat(ptrs[0])
        cs[0] = before
        o.log = []
        o.handlers = []
        e.call(WEAPON, [*ptrs[0]])
        out.append({'creatures': cs, 'places': places, 'combat': before_combat, 'log': o.log,
                    'handlers': [[hid, o.index(c)] for hid, c, rec, rm in o.handlers],
                    'after': o.read_creature(ptrs[0]), 'afterCombat': o.read_combat(ptrs[0])})
    return out


USE, CAST_AUTO, CAST_BEGUN, MAKE_ATTACK, STATUS_MSG = 0x22AC4, 0x14C0F, 0x27C38, 0x1407F, 0x228C  # 0x228C = START 00BA:16EC


def turn_cases(o, rnd, n):
    """0xABCF(creature) whole on a combat map: the item use 0x22AC4 and the casts 0x14C0F / 0x27C38 trapped and logged
    (the cast's done scripted); MakeAttack 0x1407F, the moves, morale, turn undead and the rest run."""
    e = o.e
    kinds = weapon_types(o.base)
    pool = [t for v in kinds.values() for t in v]
    spells = [s for s in range(1, 68) if e.rb(e.ds(0x31FA) + 16 * s + 11, 1)[0] != 0]
    out = []
    o.map_mode = True
    o.real_remove = True
    for i in range(n):
        k = rnd.randint(2, 8)
        side = rnd.choice([1, 1, 0])
        undead = rnd.random() < 0.15  # a cleric against undead (row 0x76), for 0xADC3
        cs = []
        for j in range(k):
            r = bytearray(so.creature(rnd))
            r[0x10D], r[0x10C] = 1, 0
            if j > 0 and rnd.random() < 0.1:
                r[0x10D], r[0x10C] = 0, rnd.choice([3, 4, 5, 6])
            r[0x10E] = side if j == 0 else (side if rnd.random() < 0.3 else 1 - side)
            r[0x10F] = 1 if j == 0 else rnd.randrange(2)
            r[0x6C] = 1
            r[0x11] = rnd.choice([3, 5, 6, 12])
            r[0x2F] = rnd.choice([0, 0, 1, 2, 3, 5])
            r[0xB0] = 0xFF
            r[0xA3], r[0xA5], r[0xA7] = rnd.choice([1, 1, 2]), rnd.choice([2, 4, 6, 8]), rnd.choice([0, 0, 1])
            r[0x11C] = rnd.choice([6, 9, 12, 12, 3])
            r[0x84] = rnd.choice([0, 0, 0x80, 0x80 + rnd.randrange(60)])
            r[0x13] = rnd.randrange(3, 19)
            r[0x17:0x2C] = bytes(21)
            if j == 0 and rnd.random() < 0.15:
                for m in rnd.sample(range(21), rnd.randint(1, 3)):
                    r[0x17 + m] = rnd.choice(spells)
            if undead:
                if j == 0:
                    r[0x96] = rnd.randint(1, 9)
                elif rnd.random() < 0.6:
                    r[0x76] = rnd.randint(1, 10)  # PoR rows are 1-10
            if j == 0 and rnd.random() < 0.05:
                r[0x10D], r[0x10C] = 0, rnd.choice([3, 4, 5])
            items = []
            if j == 0 and rnd.random() < 0.12:  # an item with a spell, for the item use 0xAFA4
                b = bytearray.fromhex(item(rnd.randrange(1, 0x60), rnd.random() < 0.7))
                b[0x3D] = rnd.choice(spells + [0x39, 0x50])
                b[0x3E] = rnd.choice([0, 1, 1, 0x80])
                b[0x39] = rnd.choice([1, 5])
                items.append(b.hex())
            if rnd.random() < 0.8:
                t = rnd.choice(pool)
                items.append(item(t, rnd.random() < 0.7, rnd.choice([1, 1, 5, 20])))
                fl = o.base[16 * t + 14]
                if fl & 8 and rnd.random() < 0.8:
                    items.append(item(ARROWS if fl & 1 else BOLTS, rnd.random() < 0.8, rnd.choice([1, 5, 20])))
            effects = []
            if rnd.random() < 0.06:
                effects.append(effect(rnd.choice([0x33, 0x34, 0x35, 0x1F])))
            cs.append({'record': r.hex(), 'effects': effects, 'items': items})
        ptrs = o.build(cs)
        o.ptrs = ptrs
        for p in ptrs:
            o.set_equipment(p)
        dense = rnd.choice([0.05, 0.08, 0.3, 0.5])
        cells = bytearray(FLOOR if rnd.random() > dense else rnd.choice([1, 5, 26, 29]) for _ in range(1250))
        taken = set()
        cx, cy = rnd.randrange(6, 43), rnd.randrange(5, 19)
        places = [(cx, cy, 1)]
        taken.add((cx, cy))
        for j in range(1, k):
            spread = rnd.choice([1, 2, 3, 6])
            while True:
                x, y = cx + rnd.randint(-spread, spread), cy + rnd.randint(-spread, spread)
                if (x, y) not in taken and 1 <= x < 49 and 1 <= y < 24:
                    taken.add((x, y))
                    break
            places.append((x, y, 1))
        for x, y, _s in places:
            cells[y * 50 + x] = FLOOR
        o.setup_map({'cells': cells.hex(), 'places': places}, ptrs)
        e.set_dsb(0x49F3, 5)
        o.fresh_zone1(0, rnd.choice([0, 0, 1]))
        facing = rnd.randrange(8)
        e.set_dsb(0x6AAF, facing)
        combats, others = [], []
        for j, p in enumerate(ptrs):
            cb = bytearray(0x16)
            cb[1], cb[2] = 1, 1
            cb[3] = rnd.randrange(1, 13)
            cb[4] = rnd.choice([1, 2])
            cb[5] = rnd.randrange(0, 3)
            cb[6] = rnd.choice([0, 2, 6, 12, 12, 24])
            cb[9] = rnd.randrange(8)
            if j == 0:
                cb[0x10] = 1 if rnd.random() < 0.08 else 0
                cb[0x11] = rnd.randrange(2)
                cb[0x15] = rnd.randrange(7)
                if rnd.random() < 0.05:
                    cb[0] = rnd.choice(spells)  # a spell begun earlier
            oi = None
            if rnd.random() < 0.35:
                oi = rnd.randrange(k)
            if oi is not None:
                cb[0x0A:0x0E] = struct.pack('<HH', ptrs[oi][1], ptrs[oi][0])
            others.append(oi)
            e.wb(o.combat(p), cb)
            combats.append(cb.hex())
        enemies = sum(1 for c in cs if bytes.fromhex(c['record'])[0x10E] != side and bytes.fromhex(c['record'])[0x10D])
        e.set_dsb(0x6814, enemies if side == 1 else k - enemies)
        e.set_dsb(0x6815, enemies if side == 0 else k - enemies)
        e.set_dsb(0x6E2F, rnd.choice([0, 50, 100, 30]))
        e.set_dsb(0x6E30, rnd.randrange(2))
        e.set_dsptr(0x5D92, ptrs[0])
        e.set_dsb(0x681F, 0)
        e.set_dsb(0x6DBF, 0)
        o.script = {'done': rnd.randrange(2)}
        seed = rnd.getrandbits(32)
        e.set_randseed(seed)
        o.log = []
        o.handlers = []
        cs_in = [o.read_creature(p) for p in ptrs]
        cells_in = {'teams': [e.dsb(0x6814), e.dsb(0x6815)], 'hpPercent': e.dsb(0x6E2F), 'quick': e.dsb(0x6E30)}
        e.call(0xABCF, [*ptrs[0]])
        slots = []
        for kk in range(1, k + 1):
            b = e.rb(e.ds(0x5F27 + 4 * kk), 4)
            slots.append(list(b))

        def oth(p):
            off, sg = struct.unpack('<HH', e.rb(o.combat(p) + 0x0A, 4))
            return o.index((sg, off)) if (sg, off) != (0, 0) else None
        out.append({'creatures': cs_in, 'cells': cells.hex(), 'places': places, 'combat': combats, 'others': others,
                    'facing': facing, **cells_in, 'teamsAfter': [e.dsb(0x6814), e.dsb(0x6815)], 'partyMove': e.rb(o.lin(o.zone1_ptr()) + 0x6E4, 1)[0],
                    'scripted': o.script['done'], 'seed': seed, 'log': o.log,
                    'handlers': [[hid, o.index(c)] for hid, c, rec, rm in o.handlers],
                    'after': [o.read_creature(p) for p in ptrs], 'afterCombat': [o.read_combat(p) for p in ptrs],
                    'othersAfter': [oth(p) for p in ptrs], 'slots': slots, 'seedAfter': e.randseed()})
    return out


def turn_setup(o):
    e = o.e
    o.zone1_ptr = lambda: e.dsptr(0x49D6)

    def use(em):
        # 0x22AC4(item, var done): the item's place in the user's (DS:5D92) item list
        want = (em.arg(6), em.arg(4))
        off, sg = struct.unpack('<HH', e.rb(o.lin(e.dsptr(0x5D92)) + 0xC8, 4))
        at = 0
        while (sg, off) != (0, 0) and (sg, off) != want:
            off, sg = struct.unpack('<HH', e.rb(sg * 16 + off + 0x2A, 4))
            at += 1
        o.log.append(['use', at if (sg, off) == want else -1])
        em.pop_ret(8)

    def cast(em):
        o.log.append(['cast', em.arg(6) & 0xFF])
        em.wb(em.arg(2) * 16 + em.arg(0), [o.script['done']])
        em.pop_ret(8)

    def begun(em):
        o.log.append(['castBegun'])
        em.pop_ret(10)

    def attack(em):  # logged, then it runs: attacker, defender
        o.log.append(['attack', o.index((em.arg(16), em.arg(14))), o.index((em.arg(12), em.arg(10)))])
    e.trap_ovr(USE, use)
    e.trap_start(0, 0xA69C, Emu.ret(2))  # Delay (ms)
    # the map removal 0x3154B runs for real (body entry, cell 0x1F, slot size 0, the grid, combat +0/+3/+6/+7); its
    # drawing trapped: the sprite START 0x53B1, and (base) 0x30C65, 0x310D0, START 0x6192 / 0x7E4E / 0x8BBC / 0x8C85
    e.traps.pop(e.unit_linear(0x3154B)[0])
    e.trap_start(0, 0x53B1, Emu.ret(16))
    e.trap_ovr(CAST_AUTO, cast)
    e.trap_ovr(CAST_BEGUN, begun)
    e.trap_ovr(MAKE_ATTACK, attack)
    e.trap_ovr(DISPATCH, RoundOracle._dispatch.__get__(o))
    e.trap_start(0, STATUS_MSG, lambda em: (o.log.append(['statusMessage']), em.pop_ret(12)))


MOVE, MENU_KEY, YESNO = 0xA1E6, 0x2CC8C, 0x2D9A0
SCANS = [ord(c) for c in 'HIMQPOKG']  # 0xA1E6's direction keys 0-7 (N, NE, E, SE, S, SW, W, NW)


def move_cases(o, rnd, n):
    """The player's move 0xA1E6(var done, creature) with the attack by moving 0xA54C, the ally check 0x15193, the free
    attacks 0x130AD, the step 0x12F0D, the terrain 0x2B9D1, the flee 0x13465, START 0x1713 / 0x31D7 / 0x39A3 /
    0x39E6, the sweep 0x1367D, 0x13FF1 and MakeAttack 0x1407F run for real; the menu routine 0x2CC8C scripted (a
    direction key, Return, Escape = 0 or another key) and the yes/no 0x2D9A0 scripted (Y or N), both logged."""
    e = o.e
    kinds = weapon_types(o.base)
    pool = [t for v in kinds.values() for t in v]
    st = {}

    def key(em):
        r = st['rnd']
        if st['passes'] >= st['limit']:
            k = r.choice([13, 0])
        else:
            k = r.choice(SCANS * 3 + [13, 0, ord('A')])
        st['passes'] += 1
        o.log.append(['key', k])
        em.wb(em.arg(2) * 16 + em.arg(0), [1 if k in SCANS else 0])
        em.pop_ret(22, k)

    def yesno(em):
        a = st['rnd'].choice([ord('Y'), ord('N')])
        o.log.append(['yesno', a])
        em.pop_ret(10, a)
    e.trap_ovr(MENU_KEY, key)
    e.trap_ovr(YESNO, yesno)
    out = []
    for i in range(n):
        k = rnd.randint(1, 7)
        cs = []
        for j in range(k):
            r = bytearray(so.creature(rnd))
            r[0x10D], r[0x10C] = 1, 0
            r[0x10E] = 0 if j == 0 else rnd.choice([0, 1, 1, 1])
            r[0x10F] = 0 if j == 0 else rnd.randrange(2)
            r[0x6C] = 1
            r[0xB0] = 0xFF
            r[0x84] = rnd.choice([0, 0, 0x80, 0x90])
            r[0x13] = rnd.randrange(3, 19)
            items = []
            if rnd.random() < 0.8:
                t = rnd.choice(pool)
                items.append(item(t, rnd.random() < 0.8, rnd.choice([1, 1, 5])))
                fl = o.base[16 * t + 14]
                if fl & 8 and rnd.random() < 0.8:
                    items.append(item(ARROWS if fl & 1 else BOLTS, True, rnd.choice([1, 5])))
            effects = []
            if rnd.random() < 0.05:
                effects.append(effect(rnd.choice([0x33, 0x34, 0x35, 0x1F])))
            cs.append({'record': r.hex(), 'effects': effects, 'items': items})
        ptrs = o.build(cs)
        o.ptrs = ptrs
        for p in ptrs:
            o.set_equipment(p)
        dense = rnd.choice([0.03, 0.1, 0.3])
        cells = bytearray(FLOOR if rnd.random() > dense else rnd.choice([1, 5, 26, 29, 0x1E]) for _ in range(1250))
        if rnd.random() < 0.3:  # near an edge of the arena, for the flee question
            cx, cy = rnd.choice([(rnd.randrange(1, 49), rnd.choice([1, 2, 22, 23])),
                                 (rnd.choice([1, 2, 47, 48]), rnd.randrange(1, 24))])
        else:
            cx, cy = rnd.randrange(4, 46), rnd.randrange(4, 20)
        taken = {(cx, cy)}
        places = [(cx, cy, 1)]
        for j in range(1, k):
            for _ in range(200):
                x, y = cx + rnd.randint(-2, 2), cy + rnd.randint(-2, 2)
                if (x, y) not in taken and 1 <= x < 49 and 1 <= y < 24:
                    break
            taken.add((x, y))
            places.append((x, y, 1))
        for x, y, _s in places:
            cells[y * 50 + x] = FLOOR
        o.setup_map({'cells': cells.hex(), 'places': places}, ptrs)
        e.set_dsb(0x49F3, 5)
        o.fresh_zone1(0, 0)
        combats = []
        for j, p in enumerate(ptrs):
            cb = bytearray(0x16)
            cb[1], cb[2] = 1, 1
            cb[3] = rnd.randrange(1, 13)
            cb[4] = rnd.choice([1, 2])
            cb[5] = rnd.randrange(0, 3)
            cb[6] = rnd.choice([0, 1, 2, 3, 6, 12, 12, 24]) if j == 0 else rnd.choice([0, 6, 12])
            cb[7] = rnd.choice([0, 0, 1])
            cb[9] = rnd.randrange(8)
            e.wb(o.combat(p), cb)
            combats.append(cb.hex())
        enemies = sum(1 for c in cs[1:] if bytes.fromhex(c['record'])[0x10E] != 0)
        e.set_dsb(0x6814, k - enemies)
        e.set_dsb(0x6815, enemies)
        e.set_dsptr(0x5D92, ptrs[0])
        e.set_dsb(0x681F, 0)
        e.set_dsb(0x6DBF, 0)
        st.update(rnd=random.Random(rnd.getrandbits(32)), passes=0, limit=rnd.choice([1, 2, 4, 8]))
        seed = rnd.getrandbits(32)
        e.set_randseed(seed)
        o.log = []
        o.handlers = []
        cs_in = [o.read_creature(p) for p in ptrs]
        teams_in = [e.dsb(0x6814), e.dsb(0x6815)]
        done = e.alloc(2)
        e.wb(o.lin(done), [0xEE])
        e.call(MOVE, [*ptrs[0], *done])
        slots = [list(e.rb(e.ds(0x5F27 + 4 * kk), 4)) for kk in range(1, k + 1)]

        def oth(p):
            off, sg = struct.unpack('<HH', e.rb(o.combat(p) + 0x0A, 4))
            return o.index((sg, off)) if (sg, off) != (0, 0) else None
        out.append({'creatures': cs_in, 'cells': cells.hex(), 'places': places, 'combat': combats, 'teams': teams_in,
                    'seed': seed, 'log': o.log, 'done': e.rb(o.lin(done), 1)[0],
                    'handlers': [[hid, o.index(c)] for hid, c, rec, rm in o.handlers],
                    'after': [o.read_creature(p) for p in ptrs], 'afterCombat': [o.read_combat(p) for p in ptrs],
                    'othersAfter': [oth(p) for p in ptrs], 'slots': slots, 'teamsAfter': [e.dsb(0x6814), e.dsb(0x6815)],
                    'vm6e33': struct.unpack('<H', e.rb(o.lin(o.zone1_ptr()) + 0x666, 2))[0],  # $6E33: [DS:49D6] + 0x666 (0x15193)
                    'seedAfter': e.randseed()})
    return out


FIGHT_START = 0xE402
# the fight start's display, picture and key routines: START 0x6BD5 (picture free), 0x76B6 (text), 0x8AB2 (key read),
# 0x6ACE (window), 0x3728 (redraw); GAME.OVR 0x2E55D (picture slot clear) and the tile set loader 0x31A8E (logged)
START_TRAPS_E402 = {0x6BD5: 4, 0x76B6: 10, 0x8AB2: 0, 0x6ACE: 12, 0x3728: 0}


def start_cases(o, rnd, n, gamedir):
    """The fight start 0xE402 whole: the arena 0xD815 (its picture loads trapped and logged) with the dungeon /
    wilderness builders 0xCDE1 / 0xD785, the combat records 0xD8B2 (START 0x1758 run, GetMem from the arena), the
    placement 0xDFC6, the trigger-8 effects and the enemy HP percent 0x15074 run; the drawing and key reads trapped."""
    import geo
    e = o.e
    maps = []
    for disk in range(1, 9):
        try:
            maps += [m for m in geo.load(so.find(gamedir, 'GEO%d.DAX' % disk))]
        except FileNotFoundError:
            pass
    kinds = weapon_types(o.base)
    pool = [t for v in kinds.values() for t in v]
    out = []
    o.map_mode = True
    for i in range(n):
        e.reset_heap()
        k = rnd.randint(1, 12)
        party = rnd.randint(1, min(k, 6))
        cs = []
        for j in range(k):
            r = bytearray(so.creature(rnd))
            r[0x10D] = 1 if rnd.random() < 0.9 else 0
            r[0x10C] = 0 if r[0x10D] else rnd.choice([3, 4, 5, 6])
            r[0x10E] = 0 if j < party else rnd.choice([1, 1, 1, 0])
            r[0x10F] = rnd.randrange(2)
            r[0x6C] = rnd.choice([1, 1, 1, 2, 0x81])
            r[0x84] = rnd.choice([0, 0, 0x80, 0x80 + rnd.randrange(128), 0xE7])
            items = []
            if rnd.random() < 0.7:
                items.append(item(rnd.choice(pool), rnd.random() < 0.8, 1))
            cs.append({'record': r.hex(), 'effects': [], 'items': items})
        ptrs = o.build(cs)
        o.ptrs = ptrs
        planes = e.alloc(1024)
        e.set_dsptr(0x6A5C, planes)
        zone0 = e.alloc(0x800)
        e.set_dsptr(0x49D2, zone0)
        o.fresh_zone1(0, 0)
        z1 = o.lin(o.zone1_ptr())
        mode = rnd.choice([1, 1, 1, 2, 3, 4])
        case = {'mode': mode}
        if mode == 1:
            m = rnd.choice(maps)
            e.wb(o.lin(planes), b''.join(m.planes))
            x, y = rnd.randrange(16), rnd.randrange(16)
            e.set_dsb(0x6AAD, x)
            e.set_dsb(0x6AAE, y)
            case.update(planes=b''.join(m.planes).hex(), x=x, y=y)
        else:
            yarash = rnd.random() < 0.5
            while True:  # a square of the wilderness map (DS:3648, 36 x 44) whose code a terrain arm names (0xCE75)
                wx, wy = rnd.randrange(13), rnd.randrange(36)
                code = e.dsb(0x3648 + wy * 44 + wx + {2: 0, 3: 13, 4: 26}[mode])
                e.set_dsb(0x465A, code)
                e.wb(o.lin(zone0) + 0x366, struct.pack('<H', 255 if yarash else 0))
                if e.call(0xCE75)[0] & 0xFF not in (0xEE, 0x6F):
                    break
            e.wb(o.lin(zone0) + 0x186, [wx])
            e.wb(o.lin(zone0) + 0x188, [wy])
            e.wb(o.lin(zone0) + 0x366, struct.pack('<H', 255 if yarash else 0))
            case.update(wx=wx, wy=wy, yarash=yarash)
        facing = rnd.choice([0, 2, 4, 6])
        e.set_dsb(0x6AAF, facing)
        e.set_dsb(0x49FA, mode)
        block = rnd.choice([1, 5, 10, 20])
        e.set_dsb(0x84DC, block)
        duel = 1 if rnd.random() < 0.1 else 0
        e.set_dsb(0x84D4, duel)
        partysize = rnd.choice([party, party, 0, k, 6])
        e.wb(z1 + 0x67C, struct.pack('<H', partysize))  # $6E3E
        threshold = rnd.choice([0, 50, 100, 101, 250, 0x8000])
        e.wb(z1 + 0x58C, struct.pack('<H', threshold))  # $6DC6
        distance = rnd.choice([0, 1, 2, 3, 5])
        e.wb(z1 + 0x582, struct.pack('<H', distance))  # $6DC1
        e.wb(z1 + 0x666, b'\x07\x00')  # $6E33
        for a, v in ((0x6E30, 1), (0x6DE3, 9), (0x6822, 3), (0x6715, 2), (0x49F3, 0)):
            e.set_dsb(a, v)
        hp_in = rnd.choice([0, 50, 0xEE])
        e.set_dsb(0x6E2F, hp_in)  # 0x15074 leaves it when no hostile creature has max HP
        case['hpPercentIn'] = hp_in
        seed = rnd.getrandbits(32)
        e.set_randseed(seed)
        o.log = []
        o.handlers = []
        cs_in = [o.read_creature(p) for p in ptrs]
        e.call(FIGHT_START)
        arena = e.dsptr(0x6716)
        slots = [list(e.rb(e.ds(0x5F27 + 4 * kk), 4)) for kk in range(1, 13)]
        slot_ptrs = []
        for kk in range(1, 13):
            off, sg = struct.unpack('<HH', e.rb(e.ds(0x65B9 + 4 * kk), 4))
            slot_ptrs.append(o.index((sg, off)) if (sg, off) != (0, 0) else None)
        lst = []
        off, sg = struct.unpack('<HH', e.rb(e.ds(0x5D96), 4))
        while (sg, off) != (0, 0):
            lst.append(o.index((sg, off)))
            off, sg = struct.unpack('<HH', e.rb(sg * 16 + off + 0x104, 4))
        bodies = [list(e.rb(e.ds(0x66D6 + 7 * b), 7)) for b in range(1, e.dsb(0x6715) + 1)]  # ptr, x, y, terrain (0x3154B)
        case.update(creatures=cs_in, facing=facing, block=block, duel=duel, partySize=partysize, threshold=threshold,
                    distance=distance, seed=seed, log=o.log,
                    handlers=[[hid, o.index(c)] for hid, c, rec, rm in o.handlers],
                    arena=e.rb(o.lin(arena), 0x4E9).hex(), slots=slots, slotCreatures=slot_ptrs,
                    slotCount=e.dsb(0x5F2A), list=lst, bodies=bodies,
                    after=[o.read_creature(p) for p in ptrs], afterCombat=[o.read_combat(p) for p in ptrs],
                    teams=[e.dsb(0x6814), e.dsb(0x6815)], hpPercent=e.dsb(0x6E2F),
                    cells={'%04X' % a: e.dsb(a) for a in (0x6E30, 0x6DE3, 0x6822, 0x6715, 0x49F3)},
                    vm6e33=struct.unpack('<H', e.rb(z1 + 0x666, 2))[0], vm6dc6=struct.unpack('<H', e.rb(z1 + 0x58C, 2))[0],
                    seedAfter=e.randseed())
        out.append(case)
    return out


def start_setup(o):
    e = o.e
    for lin, n in START_TRAPS_E402.items():
        e.trap_start(0, lin, Emu.ret(n))
    e.trap_ovr(0x2E55D, Emu.ret(4))

    def tiles(em):  # 0x31A8E(text, word, word): the block number word logged
        o.log.append(['tiles', em.arg(6), em.arg(4)])
        em.pop_ret(8)
    e.trap_ovr(0x31A8E, tiles)


def main(argv):
    if len(argv) != 3:
        print(__doc__)
        return 2
    o = AiTurnOracle(argv[1])

    def toggle(em):  # 0x2250A(item): a nil item returns at once (s53 decision 6), logged
        if (em.arg(2), em.arg(0)) == (0, 0):
            o.log.append(['toggleNil'])
            em.pop_ret(4)
    o.e.trap_ovr(TOGGLE, toggle)

    def dispatch(em):  # item handlers: logged only
        o.handlers.append((em.arg(10) & 0xFF, (em.arg(8), em.arg(6)), (em.arg(4), em.arg(2)), em.arg(0) & 0xFF))
        em.pop_ret(0xC)
    o.e.trap_ovr(DISPATCH, dispatch)
    rnd = random.Random(20261128)
    out = {'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/por_aiturn_oracle.py)',
           'items_5582': o.base.hex()}
    out['keys'] = key_cases(o, rnd, 300)
    out['weapon'] = weapon_cases(o, rnd, 500)
    turn_setup(o)
    out['turn'] = turn_cases(o, rnd, 600)
    out['move'] = move_cases(o, rnd, 500)
    start_setup(o)
    out['start'] = start_cases(o, rnd, 300, argv[1])
    with open(argv[2], 'w') as f:
        json.dump(out, f, separators=(',', ':'))
    print(' '.join('%s %d' % (k, len(v)) for k, v in out.items() if isinstance(v, list)))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
