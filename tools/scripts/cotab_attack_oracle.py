#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the attack (unit tpov_008d) run by the program itself (por_emu.py, unicorn) on
made-up records and combat maps, for GoldBox.Core's CotabAttackProgramTests (docs/re/cotab-fight.md "The attack").

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_attack_oracle.py GAMEDIR OUT.json [N]

Every case has made-up 0x1A6-byte records (combat record pointer +0x18D, list links +0x189) on a combat map as in
cotab_ai_oracle.py: the arena (DS:6EAC) with random terrain, the slot table DS:66BD, the pointers DS:6D4F and the grid
DS:6871 built by tpov_0121:03e7. The base item table DS:5D10 is the folder's ITEMS. RandSeed DS:47F0 is random. The
attacker may carry a readied weapon (+0x151, item list +0x14D of 0x3F-byte nodes linked at +0x2A) and an ammunition
item. Effects are lists of ids per creature: the effect search tpov_00ed:2345 answers from them and the removal
tpov_00e3:010a (no node) takes the first of an id (logged). Trapped and logged: the trigger dispatcher tpov_00e3:0414
(creature, id), the recalculation tpov_00ed:0c20, the missile's flight tpov_008d:2bf1 (the item's type), the facing
tpov_0121:0b3f (stores +9 = its direction; the rest draws), the on-screen test tpov_0121:0761 (the case's answer),
GetMem / FreeMem (the oracle's heap); the printers, sound, delays and drawing return at once. Kinds:
- note: tpov_008d:194d (attacker, defender).
- backstab: tpov_008d:28d7 (defender, attacker) -> its result.
- damage: tpov_008d:0192 (phase, defender, attacker) -> DS:6FAE and the rest.
- attack: tpov_008d:19db (attacker, defender, from behind, item, var done), the whole attack: :14eb, :0192, :0318,
  :1ced, :28d7, :29bc, the roll tpov_00e3:1245, the dice, tpov_00ed:2708 / 23d5 / 1520 / 159c / 27e4 / 0bdb / 2fe4 /
  3027, tpov_00e3:15ab, the map removal tpov_0121:0e6f run as they are.
- targets: tpov_00ed:25e0 (range, creature) with the target list tpov_011c:08d8 -> the count, DS:6EAE + 3i, DS:75A9 + i.
- cantarget: tpov_008d:1143 (target, creature); the dispatcher scripted (DS:6FB5 set on the case's blocks).
- search: tpov_008d:3e44 (new, relaxed, range, creature) with 1143, 25e0, 08d8 and the dice as they are.
- sweep: tpov_008d:0f3d (defender, attacker) with 2708, 25e0, 08d8, tpov_0121:0caa as they are; :194d and :19db
  trapped and logged.
The dispatcher's scripted handlers (attack cases): a hit's trigger 2 / 3 may take the attacker out of play, trigger
0x0D may put the defender back in play.
Out: the records, combat records and DS cells the routines changed, the logs, the effects and items after, RandSeed.
The output goes in tests/fixtures-private/cotab.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC, COMBAT, ITEM = 0x1A6, 0x40, 0x3F
ATTACK, ROLL, DAMAGE, NOTE, BACKSTAB = 0x14D43, 0x14853, 0x134FA, 0x14CB5, 0x15C3F
REBUILD = 0x40423
SWEEP, CAN_TARGET, SEARCH, ENEMIES = 0x142A5, 0x144AB, 0x171AC, 0x39C85
BLOCKED, LIST, LIST_COUNT, SLOT_LIST = 0x6FB5, 0x6EAE, 0x6EB0, 0x75A8
DISPATCH, HAS_EFFECT, REMOVE_EFFECT, RECALC = 0x35436, 0x399EA, 0x3512C, 0x382C5
FLIGHT, FACE, IN_VIEW, PANEL = 0x15F59, 0x40B7B, 0x4079D, 0x380D2
PRINT_1788, PRINT_18A2, PRINT_186F, DRAW_09DD, DRAW_0572, DRAW_0730 = 0x38E2D, 0x38F47, 0x38F14, 0x40A19, 0x405AE, 0x4076C
ROOT = {0x5178: 18, 0x57F9: 0, 0x5029: 12, 0x69B0: 2, 0x868C: 2, 0x2C23: 16, 0x3548: 0, 0x561A: 8}
GETMEM, FREEMEM = 0x91AF, 0x91C4
SEED = 0x47F0
ARENA_PTR, SLOTS, PTRS, CURRENT, HEAD = 0x6EAC, 0x66BD, 0x6D4F, 0x6520, 0x6524
VIEWPTR, MODE, ROUND, TEAMS, TREASURE, THROWN, BODIES = 0x4FB6, 0x4FD3, 0x75A7, 0x6FAA, 0x6FA6, 0x6528, 0x6EAB
# DS cells compared: the attack's scratch (DS:6FAE damage, 6FAF, 6FB2 dice, 6FB9 roll, 6FBA/6FBB hits, 75F0-75F2
# attacks made), the round limit 75A8, the team counts, the body count.
CELLS = [0x6FAE, 0x6FAF, 0x6FB2, 0x6FB9, 0x6FBA, 0x6FBB, 0x75F0, 0x75F1, 0x75F2, 0x75A8, 0x6FAA, 0x6FAB, 0x6EAB]
TERRAINS = [23] * 14 + [0, 0x1C, 0x1E, 1, 5, 10, 26, 27, 30, 31, 36, 40, 50, 56]
EFFECTS = [0x19, 0x19, 0x33, 0x34, 0x35, 0x1F, 0x07, 0x0B, 0x20, 0x4D, 0x4D, 0x88, 0x90, 0x60]


def direction(x, y, tx, ty):
    """tpov_008d:29bc's answer (CombatMap.DirectionTowardCotab), used only to make backstab cases likely."""
    dx, dy = abs(tx - x), abs(ty - y)
    a, b = dx * 0x26A // 256, dx * 0x6A // 256
    diag = b <= dy <= a
    tests = [ty <= y and dy >= a, ty <= y and tx >= x and diag, tx >= x and dy <= b, ty >= y and tx >= x and diag,
             ty >= y and dy >= a, ty >= y and tx <= x and diag, tx <= x and dy <= b, ty <= y and tx <= x and diag]
    return next((d for d, ok in enumerate(tests) if ok), 0)


def lean_backstab(rng, case, recs, combats, its):
    """Most cases fail the backstab's first test: half of the backstab and a quarter of the attack cases are bent
    toward it (a thief, no weapon or a stabbing one, the defender small, attacked twice and facing away)."""
    if rng.random() < 0.5:
        recs[0][0x10F] = rng.randrange(1, 16)
    else:
        recs[0][0x10F], recs[0][0x117], recs[0][0x74] = 0, rng.randrange(1, 16), 7
    recs[1][0xDE] = rng.choice([0, 1, 0x81])
    combats[1][0x0F] = rng.choice([2, 3])
    (x, y, _), (tx, ty, _) = case['places'][0], case['places'][1]
    combats[1][0x09] = direction(x, y, tx, ty) if rng.random() < 0.85 else rng.randrange(8)
    if its and rng.random() < 0.7:
        its[0][0x2E] = rng.choice([0x61, 7, 8, 0x23, 0x24, 0x25])


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else b'\0\0\0\0'


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        with open(find(gamedir, 'ITEMS'), 'rb') as f:
            self.items = f.read()[2:2 + 16 * 128]
        self.weapons = [t for t in range(1, 128) if self.items[16 * t] == 0]
        self.e = e = Emu(exe, ovr)
        e.wb(e.ds(0x5D10), self.items)
        e.wb(0x2E, [0])  # the weapon type the program reads through a nil +0x151 (see MakeAttack): 0
        self.log = []
        self.state = {}

        def who(off, seg):
            return self.index.get(seg, -1) if off == 0 else -1

        def dispatch(em):
            c, t = who(em.arg(0), em.arg(2)), em.arg(4) & 0xFF
            self.log.append(['trig', c, t])
            # scripted handlers: a hit's trigger (2, 3) may take the attacker out of play, trigger 0x0D may put the
            # dropped defender back in play
            if c == 0 and t in (2, 3) and self.state.get('knock'):
                e.wb(lin(self.ptrs[0][0]) + 0x196, [0])
                self.log.append(['out', 0])
            if c == 1 and t == 0x0D and self.state.get('revive'):
                e.wb(lin(self.ptrs[1][0]) + 0x196, [1])
                self.log.append(['in', 1])
            # scripted refusals of the can-target test: [creature, trigger, other] sets DS:6FB5 (other = the
            # creature's +0x0A for trigger 0, -1 for trigger 1)
            if self.state.get('blocks') and c >= 0:
                other = -1
                if t == 0:
                    off, seg = struct.unpack('<HH', e.rb(lin(self.ptrs[c][1]) + 0x0A, 4))
                    other = who(off, seg)
                if [c, t, other] in self.state['blocks']:
                    e.set_dsb(BLOCKED, 1)
                    self.log.append(['block', c, t, other])
            em.pop_ret(6)
        e.trap_ovr(DISPATCH, dispatch)

        def sweep_note(em):
            if not self.state.get('sweep'):
                return
            self.log.append(['note', who(em.arg(4), em.arg(6)), who(em.arg(0), em.arg(2))])
            em.pop_ret(8)
        e.trap_ovr(NOTE, sweep_note)

        def sweep_attack(em):
            if not self.state.get('sweep'):
                return
            # (done, ammo, behind, defender, attacker): Ghidra's param_1 is the last pushed
            d, a = who(em.arg(10), em.arg(12)), who(em.arg(14), em.arg(16))
            self.log.append(['attack', a, d, e.rb(lin(self.ptrs[a][0]) + 0x19C, 1)[0], em.arg(8) & 0xFF,
                             int(em.arg(4) != 0 or em.arg(6) != 0), em.arg(0)])
            em.pop_ret(18)
        e.trap_ovr(ATTACK, sweep_attack)

        def has_effect(em):
            eid, c = em.arg(4) & 0xFF, who(em.arg(6), em.arg(8))
            em.pop_ret(10, 1 if c >= 0 and eid in self.effects[c] else 0)
        e.trap_ovr(HAS_EFFECT, has_effect)

        def remove_effect(em):
            eid, c = em.arg(4) & 0xFF, who(em.arg(6), em.arg(8))
            if c >= 0 and eid in self.effects[c]:
                self.effects[c].remove(eid)
                self.log.append(['rm', c, eid])
            em.pop_ret(10)
        e.trap_ovr(REMOVE_EFFECT, remove_effect)

        def recalc(em):
            self.log.append(['recalc', who(em.arg(0), em.arg(2))])
            em.pop_ret(4)
        e.trap_ovr(RECALC, recalc)

        def flight(em):
            item = em.arg(2) * 16 + em.arg(0)
            self.log.append(['flight', e.rb(item + 0x2E, 1)[0]])
            em.pop_ret(12)
        e.trap_ovr(FLIGHT, flight)

        def face(em):
            c, d = who(em.arg(6), em.arg(8)), em.arg(4) & 0xFF
            self.log.append(['face', c, d])
            cp = self.ptrs[c][1]
            e.wb(lin(cp) + 9, [d])
            em.pop_ret(10)
        e.trap_ovr(FACE, face)

        def in_view(em):
            self.log.append(['view', who(em.arg(2), em.arg(4)), em.arg(0) & 0xFF])
            em.pop_ret(6, self.state.get('view', 1))
        e.trap_ovr(IN_VIEW, in_view)
        e.trap_ovr(PANEL, Emu.ret(4))
        for a, n in ((PRINT_1788, 12), (PRINT_18A2, 10), (PRINT_186F, 0), (DRAW_09DD, 8), (DRAW_0572, 6),
                     (DRAW_0730, 4)):
            e.trap_ovr(a, Emu.ret(n, 0))
        for a, n in ROOT.items():
            e.trap_start(0, a, Emu.ret(n))

        def getmem(em):
            p = e.alloc(em.arg(0))
            em.pop_ret(2, p[1])
            em.uc.reg_write(UC_X86_REG_DX, p[0])
        e.trap_start(0, GETMEM, getmem)

        def freemem(em):
            self.log.append(['free'])
            em.pop_ret(6)
        e.trap_start(0, FREEMEM, freemem)
        self.index = {}
        self.ptrs = []
        self.effects = []

    def fresh(self, rng):
        e = self.e
        e.reset_heap()
        self.arena = e.alloc(0x4E9)
        e.set_dsptr(ARENA_PTR, self.arena)
        seed = rng.randrange(2 ** 32)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        self.view = e.alloc(0x800)
        e.set_dsptr(VIEWPTR, self.view)
        self.log.clear()
        self.state.clear()
        e.set_dsb(LIST_COUNT, 0)
        e.wb(e.ds(SLOT_LIST + 1), bytes(24))
        return seed

    def seed(self):
        return self.e.dsw(SEED) | self.e.dsw(SEED + 2) << 16


def record(rng, hostile):
    r = bytearray(rng.randrange(256) for _ in range(REC))
    r[0x195] = rng.choice([0, 0, 0, 0, 1, 4, 5])  # status
    r[0x196] = 1
    r[0x197] = hostile
    r[0x199] = rng.randrange(0, 40)  # THAC0 byte
    r[0x19A] = rng.randrange(0, 70)  # AC
    r[0x19B] = rng.randrange(1, 70)  # rear AC (the helpless loop reads it at phase 0)
    r[0x19C] = rng.choice([0, 1, 1, 2, 3])
    r[0x19D] = rng.choice([0, 0, 1, 2])
    r[0x19E] = rng.choice([1, 1, 2, 3, 0])
    r[0x19F] = rng.choice([1, 2])
    r[0x1A0] = rng.choice([4, 6, 8, 10, 0, 1])
    r[0x1A1] = rng.choice([4, 6, 3])
    r[0x1A2] = rng.choice([0, 0, 1, 2, 0xFF, 0xFE, rng.randrange(256)])
    r[0x1A3] = rng.choice([0, 1, 0xFF])
    r[0x1A4] = rng.choice([1, 2, 3, 5, 8, 12, 20, 40, rng.randrange(256)])  # HP
    r[0xDE] = rng.choice([0, 1, 1, 2, 3, 0x81, 0x82, 0x01, rng.randrange(256)])  # size
    r[0x10F] = rng.choice([0, 0, 0, rng.randrange(1, 15), rng.randrange(128, 256)])  # thief level
    r[0x117] = rng.choice([0, 0, rng.randrange(1, 15), rng.randrange(256)])  # old thief level
    r[0x74] = rng.choice([7, 7, rng.randrange(256)])  # race (7 human)
    for k in range(7):
        r[0x109 + k] = rng.choice([0, 0, 0, rng.randrange(1, 12)])
    r[0xE6] = rng.choice([0, rng.randrange(1, 12), rng.randrange(256)])
    r[0xF7] = rng.choice([0, 0, 0x80, 0xB3])
    for s in range(84):
        r[0x1E + s] = rng.choice([0] * 6 + [rng.randrange(1, 101), rng.randrange(256)])
    r[0xF2:0xF6] = b'\0\0\0\0'      # effects: the case's lists (the search is trapped)
    r[0x14C] = 0
    r[0x14D:0x151] = b'\0\0\0\0'
    r[0x151:0x185] = bytes(52)
    return r


def combat(rng):
    c = bytearray(COMBAT)
    c[0x00] = rng.choice([0, 0, 0, rng.randrange(1, 101)])  # spell being cast
    c[0x01] = rng.choice([0, 1])
    c[0x03] = rng.choice([1, 5, 10, 19])
    c[0x04] = rng.choice([1, 1, 2, 2, 0])  # phase
    c[0x05] = rng.randrange(4)
    c[0x06] = rng.randrange(12)
    c[0x07] = rng.choice([0, 1])
    c[0x09] = rng.randrange(8)
    c[0x0F] = rng.choice([0, 0, 1, 1, 2, 3])
    c[0x12] = rng.randrange(8)
    c[0x13] = rng.choice([0, 0, 1])
    return c


def world(o, rng, n, far, spread=3, big_odds=0.15):
    e = o.e
    obst = rng.choice([0.0, 0.05, 0.2])
    cells = bytearray(rng.choice(TERRAINS) if rng.random() < obst else 23 for _ in range(1250))
    cx, cy = rng.randrange(8, 42), rng.randrange(6, 19)
    places = [(cx, cy, 1)]
    taken = {(cx, cy)}
    reach = 6 if far else 1
    for k in range(n - 1):
        r = reach if k == 0 else spread
        for _t in range(200):
            x, y = cx + rng.randint(-r, r), cy + rng.randint(-r, r)
            if (x, y) not in taken and 0 <= x < 50 and 0 <= y < 25:
                break
        taken.add((x, y))
        big = rng.random() >= 1 - big_odds and x < 49 and y < 24
        places.append((x, y, rng.choice([2, 3, 4]) if big else 1))
    e.wb(lin(o.arena) + 7, cells)
    for x, y, _s in places:  # creatures stand on open ground
        cells[y * 50 + x] = 23
        e.wb(lin(o.arena) + 7 + y * 50 + x, [23])
    return cells, places


def write_world(o, places, recs, combats):
    e = o.e
    ptrs = [(e.alloc(REC), e.alloc(COMBAT)) for _ in recs]
    o.ptrs = ptrs
    o.index = {rp[0]: i for i, (rp, _cp) in enumerate(ptrs)}
    for k, ((x, y, size), (rp, _cp)) in enumerate(zip(places, ptrs), 1):
        e.wb(e.ds(SLOTS + 4 * k), [x & 0xFF, y & 0xFF, k, size])
        e.wb(e.ds(PTRS + 4 * k), ptrb(rp))
    e.set_dsb(SLOTS + 3, len(places) + 1)
    e.wb(e.ds(SLOTS + 4 * (len(places) + 1)), [0, 0, 0, 0])
    e.wb(e.ds(PTRS + 4 * (len(places) + 1)), b'\0\0\0\0')
    for i, (r, c, (rp, cp)) in enumerate(zip(recs, combats, ptrs)):
        r[0x189:0x18D] = ptrb(ptrs[i + 1][0] if i + 1 < len(ptrs) else None)
        r[0x18D:0x191] = ptrb(cp)
        e.wb(lin(rp), r)
        e.wb(lin(cp), c)
    e.set_dsptr(HEAD, ptrs[0][0])
    e.call(REBUILD)
    return ptrs


def items_for(o, rng, r, rp):
    """The attacker's items: maybe a readied weapon, maybe a second item; returns (items, weapon index, item ptrs)."""
    e = o.e
    its = []
    widx = None
    if rng.random() < 0.7:
        t = rng.choice(o.weapons + [0x61, 7, 8, 0x23, 0x2F, 0x65, 0x64])
        it = bytearray(rng.randrange(256) for _ in range(ITEM))
        it[0x2E] = t
        it[0x34] = 1
        it[0x39] = rng.choice([0, 0, 1, 2, 5])
        it[0x3E] = rng.choice([0, 0x89, rng.randrange(256)])
        widx = 0
        its.append(it)
    if rng.random() < 0.5:
        it = bytearray(rng.randrange(256) for _ in range(ITEM))
        it[0x2E] = rng.choice([0x49, 0x1C, 0x64, rng.randrange(1, 128)])
        it[0x34] = 0
        it[0x39] = rng.choice([0, 1, 2, 3, 10])
        it[0x3E] = rng.choice([0, 0x89])
        its.append(it)
    ptrs = [e.alloc(ITEM) for _ in its]
    for k, (it, p) in enumerate(zip(its, ptrs)):
        it[0x2A:0x2E] = ptrb(ptrs[k + 1] if k + 1 < len(ptrs) else None)
    r[0x14C] = len(its)
    r[0x14D:0x151] = ptrb(ptrs[0] if ptrs else None)
    r[0x151:0x155] = ptrb(ptrs[widx] if widx is not None else None)
    return its, widx, ptrs


def item_ptrs(o, rp):
    e = o.e
    out = []
    o_, s = struct.unpack('<HH', e.rb(lin(rp) + 0x14D, 4))
    while (o_ or s) and len(out) < 10:
        out.append((s, o_))
        o_, s = struct.unpack('<HH', e.rb(s * 16 + o_ + 0x2A, 4))
    return out


def item_list(o, rp):
    e = o.e
    out = []
    o_, s = struct.unpack('<HH', e.rb(lin(rp) + 0x14D, 4))
    n = 0
    while (o_ or s) and n < 10:
        it = e.rb(s * 16 + o_, ITEM)
        out.append(it.hex())
        o_, s = struct.unpack('<HH', it[0x2A:0x2E])
        n += 1
    return out


def common(o, rng, kind, far=False, spread=3, most=6, big_odds=0.15):
    seed = o.fresh(rng)
    n = rng.randint(2, most)
    cells, places = world(o, rng, n, far, spread, big_odds)
    recs = [record(rng, rng.choice([0, 1])) for _ in places]
    recs[1][0x197] = 1 - recs[0][0x197] if rng.random() < 0.85 else recs[0][0x197]
    combats = [combat(rng) for _ in places]
    effects = [[x for x in EFFECTS if rng.random() < 0.06] for _ in places]
    o.effects = [list(x) for x in effects]
    case = {'kind': kind, 'seed': seed, 'cells': bytes(cells).hex(), 'places': [list(p) for p in places],
            'effects': effects}
    return case, recs, combats


def finish(o, case, recs, combats, ptrs):
    case['records'] = [bytes(r).hex() for r in recs]
    case['combats'] = [bytes(c[:0x16]).hex() for c in combats]


def after(o, case, recs, combats, ptrs):
    e = o.e
    ra, ca = {}, {}
    for i, (rp, cp) in enumerate(ptrs):
        r = e.rb(lin(rp), REC)
        if r != bytes(recs[i]):
            ra[str(i)] = r.hex()
        c = e.rb(lin(cp), 0x16)
        if c != bytes(combats[i][:0x16]):
            ca[str(i)] = c.hex()
    case['recordsAfter'] = ra
    case['combatsAfter'] = ca
    case['ds'] = {'%04X' % a: e.dsb(a) for a in CELLS}
    case['effectsAfter'] = o.effects
    case['log'] = [list(x) for x in o.log]
    case['seedAfter'] = o.seed()
    arena = e.rb(lin(o.arena) + 7, 1250)
    case['cellsAfter'] = {str(k): b for k, b in enumerate(arena) if b != bytes.fromhex(case['cells'])[k]}
    case['sizesAfter'] = [e.dsb(SLOTS + 4 * k + 3) for k in range(1, len(ptrs) + 1)]


def setup_ds(o, rng, recs):
    e = o.e
    e.set_dsb(MODE, 5)
    e.set_dsb(ROUND, rng.randrange(0, 30))
    e.set_dsb(TEAMS, sum(1 for r in recs if r[0x197] == 0))
    e.set_dsb(TEAMS + 1, sum(1 for r in recs if r[0x197] == 1))
    e.set_dsptr(TREASURE, (0, 0))
    e.set_dsptr(THROWN, (0, 0))
    e.set_dsb(BODIES, 0)
    for a in CELLS:
        if a not in (TEAMS, TEAMS + 1, BODIES):
            e.set_dsb(a, rng.randrange(256))
    party, monster = rng.choice([0, 0, 1, 2, 0xFE]), rng.choice([0, 0, 1, 0xFF])
    e.wb(lin(o.view) + 0x6E2, [party, 0])
    e.wb(lin(o.view) + 0x6E0, [monster, 0])
    return {'round': e.dsb(ROUND), 'partyMod': party, 'monsterMod': monster,
            'dsBefore': {'%04X' % a: e.dsb(a) for a in CELLS}}


def note_case(o, rng):
    case, recs, combats = common(o, rng, 'note')
    ptrs = write_world(o, case_places(case), recs, combats)
    finish(o, case, recs, combats, ptrs)
    o.e.call(NOTE, [ptrs[0][0][0], ptrs[0][0][1], ptrs[1][0][0], ptrs[1][0][1]])
    after(o, case, recs, combats, ptrs)
    return case


def case_places(case):
    return [tuple(p) for p in case['places']]


def backstab_case(o, rng):
    case, recs, combats = common(o, rng, 'backstab')
    its, widx, _ = items_for(o, rng, recs[0], None)
    if rng.random() < 0.5:
        lean_backstab(rng, case, recs, combats, its)
    ptrs = write_world(o, case_places(case), recs, combats)
    write_items(o, its, recs, ptrs)
    finish(o, case, recs, combats, ptrs)
    case['items'] = [bytes(x).hex() for x in its]
    al = o.e.call(BACKSTAB, [ptrs[0][0][0], ptrs[0][0][1], ptrs[1][0][0], ptrs[1][0][1]])[0] & 0xFF
    case['result'] = al
    after(o, case, recs, combats, ptrs)
    return case


def write_items(o, its, recs, ptrs):
    """The item nodes were allocated by items_for before the records: write them now (pointers already linked)."""
    e = o.e
    o_, s = struct.unpack('<HH', bytes(recs[0][0x14D:0x151]))
    for it in its:
        e.wb(s * 16 + o_, it)
        o_, s = struct.unpack('<HH', bytes(it[0x2A:0x2E]))


def damage_case(o, rng):
    case, recs, combats = common(o, rng, 'damage')
    its, widx, _ = items_for(o, rng, recs[0], None)
    if rng.random() < 0.5:
        lean_backstab(rng, case, recs, combats, its)
    ptrs = write_world(o, case_places(case), recs, combats)
    write_items(o, its, recs, ptrs)
    case.update(setup_ds(o, rng, recs))
    finish(o, case, recs, combats, ptrs)
    case['items'] = [bytes(x).hex() for x in its]
    phase = rng.choice([1, 2])
    o.e.call(DAMAGE, [ptrs[0][0][0], ptrs[0][0][1], ptrs[1][0][0], ptrs[1][0][1], phase])
    case['phase'] = phase
    after(o, case, recs, combats, ptrs)
    return case


def attack_case(o, rng):
    far = rng.random() < 0.3
    case, recs, combats = common(o, rng, 'attack', far)
    its, widx, iptrs = items_for(o, rng, recs[0], None)
    if rng.random() < 0.25:
        lean_backstab(rng, case, recs, combats, its)
    ptrs = write_world(o, case_places(case), recs, combats)
    write_items(o, its, recs, ptrs)
    case.update(setup_ds(o, rng, recs))
    finish(o, case, recs, combats, ptrs)
    case['items'] = [bytes(x).hex() for x in its]
    e = o.e
    ammo = rng.choice([None] + list(range(len(its))))
    behind = rng.choice([0, 0, 0, 1])
    view = rng.choice([1, 1, 0])
    o.state['view'] = view
    o.state['knock'] = rng.random() < 0.3
    o.state['revive'] = rng.random() < 0.15
    done = e.alloc(2)
    e.wb(lin(done), [0xEE])
    ap = iptrs[ammo] if ammo is not None else (0, 0)
    e.set_dsptr(CURRENT, ptrs[rng.randrange(len(ptrs))][0])
    e.call(ATTACK, [ptrs[0][0][0], ptrs[0][0][1], ptrs[1][0][0], ptrs[1][0][1], behind, ap[0], ap[1],
                    done[0], done[1]])
    case.update({'ammo': -1 if ammo is None else ammo, 'behind': behind, 'view': view,
                 'knock': o.state['knock'], 'revive': o.state['revive'],
                 'done': e.rb(lin(done), 1)[0], 'itemsAfter': item_list(o, ptrs[0][0])})
    # the readied slots (+0x151 + 4k) as indices into the items after (-1 nil, -2 an item no longer in the list: the
    # unlink tpov_00ed:159c leaves the slots to the recalculation, which the case traps)
    after_ptrs = item_ptrs(o, ptrs[0][0])
    case['readied'] = []
    for k in range(13):
        q = struct.unpack('<HH', e.rb(lin(ptrs[0][0]) + 0x151 + 4 * k, 4))
        q = (q[1], q[0])
        case['readied'].append(-1 if q == (0, 0) else after_ptrs.index(q) if q in after_ptrs else -2)
    tp = e.dsptr(TREASURE)
    case['treasure'] = e.rb(lin(tp), ITEM).hex() if tp != (0, 0) else None
    case['thrownSet'] = e.dsptr(THROWN) != (0, 0)
    after(o, case, recs, combats, ptrs)
    return case


def capture_list(o, case):
    """The target list DS:6EAE + 3i (slot, distance, direction), its count DS:6EB0 and the slot list DS:75A9 + i."""
    e = o.e
    n = e.dsb(LIST_COUNT)
    case['list'] = [list(e.rb(e.ds(LIST + 3 * i), 3)) for i in range(1, n + 1)]
    case['slots'] = [e.dsb(SLOT_LIST + i) for i in range(1, n + 1)]


def targets_case(o, rng):
    """tpov_00ed:25e0 (range, creature) with the target list tpov_011c:08d8, its cone and line tests and the sort
    5460:0033 run as they are."""
    case, recs, combats = common(o, rng, 'targets', far=rng.random() < 0.5, spread=rng.choice([1, 3, 3, 6, 10]),
                                 most=9, big_odds=0.25)
    for r in recs:
        if rng.random() < 0.08:
            r[0x197] = rng.choice([2, 0x80, 0xFF])
    ptrs = write_world(o, case_places(case), recs, combats)
    finish(o, case, recs, combats, ptrs)
    me = rng.randrange(len(ptrs))
    rg = rng.choice([1, 1, 2, 3, 4, 6, 10, 255, rng.randrange(256)])
    o.e.set_dsb(LIST_COUNT, 0)
    ax = o.e.call(ENEMIES, [ptrs[me][0][0], ptrs[me][0][1], rg])[0] & 0xFF
    case.update({'me': me, 'range': rg, 'result': ax})
    capture_list(o, case)
    after(o, case, recs, combats, ptrs)
    return case


def blocks_for(rng, n, me):
    out = []
    for j in range(n):
        if rng.random() < 0.3:
            out.append([j, 1, -1])
        if j != me and rng.random() < 0.25:
            out.append([me, 0, j])
    return out


def can_case(o, rng):
    """tpov_008d:1143 (target, creature) with the trigger dispatcher scripted (DS:6FB5)."""
    case, recs, combats = common(o, rng, 'cantarget')
    ptrs = write_world(o, case_places(case), recs, combats)
    finish(o, case, recs, combats, ptrs)
    t = rng.choice([-1, 0] + [1] * 4 + list(range(1, len(ptrs))))
    case['target'] = t
    case['blocks'] = o.state['blocks'] = blocks_for(rng, len(ptrs), 0)
    tp = ptrs[t][0] if t >= 0 else (0, 0)
    ax = o.e.call(CAN_TARGET, [ptrs[0][0][0], ptrs[0][0][1], tp[0], tp[1]])[0] & 0xFF
    case['result'] = ax
    after(o, case, recs, combats, ptrs)
    return case


def search_case(o, rng):
    """tpov_008d:3e44 (new, relaxed, range, creature): the target search with 1143, 25e0, 08d8 and the dice run as they
    are, the dispatcher scripted."""
    case, recs, combats = common(o, rng, 'search', far=rng.random() < 0.5, spread=rng.choice([1, 3, 6]), most=8)
    for r in recs[1:]:
        if rng.random() < 0.12:
            r[0x196] = 0
    ptrs = write_world(o, case_places(case), recs, combats)
    finish(o, case, recs, combats, ptrs)
    e = o.e
    t = rng.choice([-1, -1, -1] + list(range(len(ptrs))))
    e.wb(lin(ptrs[0][1]) + 0x0A, ptrb(ptrs[t][0] if t >= 0 else None))
    e.wb(lin(o.arena) + 6, [0])
    case['target0'] = t
    case['blocks'] = o.state['blocks'] = blocks_for(rng, len(ptrs), 0)
    new, relaxed = rng.choice([0, 0, 0, 1]), rng.choice([0, 1])
    rg = rng.choice([1, 1, 2, 3, 6, 255])
    ax = e.call(SEARCH, [ptrs[0][0][0], ptrs[0][0][1], rg, relaxed, new])[0] & 0xFF
    off, seg = struct.unpack('<HH', e.rb(lin(ptrs[0][1]) + 0x0A, 4))
    case.update({'new': new, 'relaxed': relaxed, 'range': rg, 'result': ax,
                 'target': o.index.get(seg, -1) if (off, seg) != (0, 0) else -1,
                 'lineMode': e.rb(lin(o.arena) + 6, 1)[0]})
    after(o, case, recs, combats, ptrs)
    return case


def sweep_case(o, rng):
    """tpov_008d:0f3d (defender, attacker): the sweep, with tpov_00ed:2708, 25e0, 08d8 and tpov_0121:0caa run as they
    are; the note :194d and the attack :19db trapped and logged (with the attacker's +0x19C at the call)."""
    case, recs, combats = common(o, rng, 'sweep', spread=rng.choice([1, 1, 2]), most=8, big_odds=0.05)
    side = recs[0][0x197]
    recs[1][0x197] = 1 - side
    for r in recs[2:]:
        r[0x197] = 1 - side if rng.random() < 0.8 else side
    for r in recs:
        r[0xE5] = rng.choice([0] * 7 + [1, 2, 0x80])
    recs[0][0x19C] = rng.choice([0, 1, 1, 1, 2, 3])
    combats[0][0x05] = rng.choice([0, 1, 2, 3, 3, 4, 5, 5, 8])
    ptrs = write_world(o, case_places(case), recs, combats)
    case.update(setup_ds(o, rng, recs))
    finish(o, case, recs, combats, ptrs)
    o.state['sweep'] = True
    ax = o.e.call(SWEEP, [ptrs[0][0][0], ptrs[0][0][1], ptrs[1][0][0], ptrs[1][0][1]])[0] & 0xFF
    case['result'] = ax
    capture_list(o, case)
    after(o, case, recs, combats, ptrs)
    return case


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 300
    o = Oracle(gamedir)
    rng = random.Random(0xA77AC)
    cases = []
    for fn, k in ((note_case, 1), (backstab_case, 1), (damage_case, 1), (attack_case, 3), (targets_case, 1),
                  (can_case, 1), (search_case, 1), (sweep_case, 1)):
        for _ in range(count * k):
            cases.append(fn(o, rng))
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, indent=0)
    for k in ('note', 'backstab', 'damage', 'attack', 'targets', 'cantarget', 'search', 'sweep'):
        cs = [c for c in cases if c['kind'] == k]
        print('%s: %d cases' % (k, len(cs)))


if __name__ == '__main__':
    main()
