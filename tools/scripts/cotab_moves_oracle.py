#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the fight's movement, end-of-round and rules routines run by the program itself
(por_emu.py, unicorn) on made-up records and combat maps, for GoldBox.Core's CotabMovesProgramTests
(docs/re/cotab-fight.md "Movement, end of round and the rules").

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_moves_oracle.py GAMEDIR OUT.json [N]

Records are made-up 0x1A6-byte creatures (links +0x189, combat record pointer +0x18D, effect list +0xF2 of 9-byte
nodes linked at +5, equipment pointers +0x151 + 4k) placed on a combat map as in cotab_ai_oracle.py (arena DS:6EAC,
slots DS:66BD + 4k, creature pointers DS:6D4F + 4k, grid rebuilt by tpov_0121:03e7). RandSeed (DS:47F0) is random.
Kinds:
- classes: tpov_00e3:0414 for every class 0..255 with the effect trigger tpov_00e3:027a trapped (the ids, in order).
- helpless: tpov_00ed:0bdb (the effect ids at DS:27CC..27CF) on a real effect list; search: tpov_00ed:2345 (found, node index).
- count: tpov_00ed:25e0 (range, creature): the enemies within range and their slots (DS:75A9 + i).
- rate: tpov_008d:0124 (the movement) with the party's cell [DS:4FB6] + 0x6E4 set and the trigger tpov_00e3:0414
  trapped (logged with DS:6FB4 / DS:6FB0; class 0x12 writes the case's rate into DS:6FB0).
- enemyrate: tpov_008d:2e8f, the fastest enemy in play (0124 run, its trigger trapped as in rate).
- bandage: tpov_00ed:335f(flag) over the list, the message tpov_00ed:1788 trapped (logged).
- recalc: tpov_008d:0dd4 (attacks left) with real items (base table DS:5D10 from ITEMS, equipment pointers set by
  the stat recalculation's rule), the trigger trapped (class 0x12 writes the case's rate); combat +8 as given.
- move: tpov_008d:0748 (dir, creature), the one-square move; the display (tpov_0121:0730 / 09dd / 0572, the sound
  root:69b0) trapped; the guards tpov_008d:065d run with the note tpov_008d:194d and the attack tpov_008d:19db
  trapped (logged); the helpless test, the count and the rebuild run.
- free: tpov_008d:0954 (dir, creature), the free attacks; the can-target test tpov_008d:1143 (scripted per attacker)
  and the attack tpov_008d:19db (logged: attacker, phase, attacks left; it scribbles the attacker's combat
  +0x0A..+0x0D so the put-back shows) and the panel tpov_00ed:0a2d trapped; the count, cone test, helpless and the
  effect search run.
- terrain: tpov_00e3:0e47 (flag, creature) with the first cloud list DS:7575 (0x1E-byte nodes) built; the saving
  throw tpov_00e3:12f1 (scripted, logged with its arguments), the effect add tpov_00e3:22e1 (logged with the current
  creature DS:6520; it appends the node so the later search finds it), the handler call tpov_00e3:00c7 (logged:
  whether its record is nil), the messages tpov_00ed:1788 / root:57f9, the effect add tpov_00e3:13f0 and the death
  tpov_00e3:0014 trapped (logged); the probe, the cloud search tpov_00e3:0d03 and the dice run.
- terrainfull: the same call with its callees run as they are: the effect with its message tpov_00e3:22e1 (its
  trigger list tpov_00e3:0414 and the handlers it reaches, the search, the removal tpov_00e3:010a, the add
  tpov_00e3:13f0 with GetMem from the oracle's heap), the handler call tpov_00e3:00c7, the death tpov_00e3:0014
  (tpov_00e3:15ab, its trigger list, the map removal tpov_0121:0e6f); only the saving throw (scripted), the messages
  (logged), the stat recalculation tpov_00ed:0c20 (logged) and the display are trapped; DS:4FD3 = 5 (a fight). The
  effect lists after are in "effectsAfter".
- cloudgone: tpov_0064:1ab9 (handler 91) with the second cloud list DS:7579 and the bodies DS:6E6C + 7k (count
  DS:6EAB); FreeMem root:91c4 and the message tpov_00ed:172c trapped. cloudgone1: the same for tpov_0064:0c1d
  (handler 40) on the first list DS:7575 (4 cells).
Out: what each routine returns, the bytes it changed, the logged calls and RandSeed after.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402
from por_emu import Emu  # noqa: E402
from cotab_ai_oracle import find, lin, ptrb, TERRAINS  # noqa: E402

REC, COMBAT, ITEM = 0x1A6, 0x40, 0x3F
DISPATCH, TRIGGER_ONE = 0x35436, 0x3529C
RATE, ENEMY_RATE, HELPLESS, SEARCH, COUNT, BANDAGE, RECALC = 0x1348C, 0x161F7, 0x38280, 0x399EA, 0x39C85, 0x3AA04, \
    0x1413C
MOVE, FREE, TERRAIN, CLOUD_GONE, CLOUD_GONE1 = 0x13AB0, 0x13CBC, 0x35E69, 0x119A0, 0x10B04
SAY, SAY2 = 0x38E2D, 0x38DD1
IN_VIEW, SCROLL, REDRAW, NOTE = 0x4076C, 0x40A19, 0x405AE, 0x14CB5
CAN_TARGET, ATTACK, PANEL = 0x144AB, 0x14D43, 0x380D2
ADD_MSG, HANDLER, DIES, ADD_EFFECT, SAVE = 0x37303, 0x350E9, 0x35036, 0x36412, 0x36313
REBUILD = 0x40423
SOUND, PAUSE, FREEMEM = (0, 0x69B0), (0, 0x57F9), (0, 0x91C4)
SEED = 0x47F0
ARENA_PTR, SLOTS, PTRS, CURRENT, HEAD, AREA = 0x6EAC, 0x66BD, 0x6D4F, 0x6520, 0x6524, 0x4FB6
CLOUDS1, CLOUDS2, BODIES, BODY_COUNT = 0x7575, 0x7579, 0x6E6C, 0x6EAB
EFFECT_POOL = [0x33, 0x34, 0x35, 0x1F, 0x1E, 0x20, 0x6F, 0x7D, 0x4A, 0x4B, 0x19, 0x37, 0x81, 1, 7, 0x90]


class Oracle:
    def __init__(self, gamedir, classes=False, full=False):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        with open(find(gamedir, 'ITEMS'), 'rb') as f:
            self.items = f.read()[2:2 + 16 * 128]
        self.e = e = Emu(exe, ovr)
        self.log = []
        self.state = {}
        self.ptr_index = {}
        e.wb(e.ds(0x5D10), self.items)
        if classes:
            e.trap_ovr(TRIGGER_ONE, self.trigger_one)
            return

        def dispatch(em):
            # tpov_00e3:0414(class, creature): the class is pushed first (arg 4), the creature's pointer last
            cls = em.arg(4) & 0xFF
            self.log.append(['trigger', cls, self.who(em.arg(2), em.arg(0)), e.dsb(0x6FB4), e.dsb(0x6FB0)])
            if cls == 0x12 and 'rate' in self.state:
                e.set_dsb(0x6FB0, self.state['rate'])
            em.pop_ret(6)
        if not full:
            e.trap_ovr(DISPATCH, dispatch)

        def logged(name, nbytes, ptr_arg=None, ax=None, extra=()):
            def f(em):
                entry = [name]
                if ptr_arg is not None:
                    entry.append(self.who(em.arg(ptr_arg + 2), em.arg(ptr_arg)))
                entry += [em.arg(k) & 0xFF for k in extra]
                self.log.append(entry)
                em.pop_ret(nbytes, ax)
            return f
        e.trap_ovr(SAY, logged('say', 12, ptr_arg=8))
        e.trap_ovr(SAY2, logged('say2', 4))
        e.trap_ovr(IN_VIEW, Emu.ret(4, 1))
        e.trap_ovr(SCROLL, Emu.ret(8))
        e.trap_ovr(REDRAW, Emu.ret(6))
        e.trap_start(*SOUND, Emu.ret(2))
        e.trap_start(*PAUSE, Emu.ret(0))

        def note(em):
            # tpov_008d:194d(guard, mover): the defender notes the attack
            self.log.append(['note', self.who(em.arg(6), em.arg(4)), self.who(em.arg(2), em.arg(0))])
            em.pop_ret(8)
        e.trap_ovr(NOTE, note)
        e.trap_ovr(PANEL, logged('panel', 4, ptr_arg=0))

        def can_target(em):
            # tpov_008d:1143(attacker, mover): the scripted answer for the attacker
            a = self.who(em.arg(6), em.arg(4))
            self.log.append(['canTarget', a, self.who(em.arg(2), em.arg(0))])
            em.pop_ret(8, 1 if a in self.state.get('canTarget', ()) else 0)
        e.trap_ovr(CAN_TARGET, can_target)

        def attack(em):
            att = (em.arg(16), em.arg(14))
            i = self.who(*att)
            rp = self.ptrs[i]
            cp = lin(rp[1])
            self.log.append(['attack', i, self.who(em.arg(12), em.arg(10)), em.arg(8) & 0xFF, e.rb(cp + 4)[0],
                             e.rb(lin(rp[0]) + 0x19C)[0], e.rb(lin(rp[0]) + 0x19D)[0]])
            e.wb(cp + 0x0A, b'\x5a\xa5\x33\xcc')
            if self.state.get('kill') == i:  # the attack drops the mover
                e.wb(lin(self.ptrs[0][0]) + 0x196, b'\0')
            em.pop_ret(18)
        e.trap_ovr(ATTACK, attack)

        def save(em):
            self.log.append(['save', self.who(em.arg(6), em.arg(4)), em.arg(2) & 0xFF, em.arg(0) & 0xFF])
            saves = self.state.get('saves', [])
            r = saves.pop(0) if saves else 0
            em.pop_ret(8, r)
        e.trap_ovr(SAVE, save)

        def add_msg(em):
            c = self.who(em.arg(18), em.arg(16))
            eid, minutes = em.arg(14) & 0xFF, em.arg(12)
            self.log.append(['add', c, eid, minutes, em.arg(10) & 0xFF, em.arg(8) & 0xFF, em.arg(6) & 0xFF,
                             em.arg(4) & 0xFF, self.who(e.dsw(CURRENT + 2), e.dsw(CURRENT))])
            self.append_effect(self.ptrs[c][0], [eid, minutes & 0xFF, minutes >> 8, em.arg(10) & 0xFF, 0])
            em.pop_ret(20)
        if not full:
            e.trap_ovr(ADD_MSG, add_msg)

        def handler(em):
            rec = (em.arg(4), em.arg(2))
            self.log.append(['handler', self.who(em.arg(8), em.arg(6)), em.arg(10) & 0xFF,
                             0 if rec == (0, 0) else 1])
            em.pop_ret(12)
        if full:
            # the display the callees reach: tpov_00ed:18a2 / 186f / 0798 / 218a, the root's drawing and delays
            for a, n in ((0x38F47, 10), (0x38F14, 0), (0x37E3D, 4), (0x3982F, 10)):
                e.trap_ovr(a, Emu.ret(n, 0))
            for a, n in ((0x5178, 18), (0x5029, 12), (0x868C, 2), (0x2C23, 16), (0x3548, 0), (0x561A, 8)):
                e.trap_start(0, a, Emu.ret(n))

            def getmem(em):
                p = e.alloc(em.arg(0))
                em.pop_ret(2, p[1])
                em.uc.reg_write(UC_X86_REG_DX, p[0])
            e.trap_start(0, 0x91AF, getmem)
            e.trap_ovr(0x382C5, logged('stats', 4, ptr_arg=0))  # tpov_00ed:0c20, the stat recalculation
            e.call(0x129BF)  # tpov_0064:2ad8 and tpov_00c2:658f build the handler table DS:6FC4
            e.call(0x34544)
        else:
            e.trap_ovr(HANDLER, handler)
            e.trap_ovr(ADD_EFFECT, logged('addEffect', 12, ptr_arg=8, extra=(6, 4, 2, 0)))
            e.trap_ovr(DIES, logged('dies', 10, ptr_arg=6, extra=(4,)))

        def freemem(em):
            self.log.append(['free', em.arg(0)])
            em.pop_ret(6)
        e.trap_start(*FREEMEM, freemem)

    def trigger_one(self, em):
        self.log.append(em.arg(0) & 0xFF)
        em.pop_ret(6)

    def who(self, seg, off):
        return self.ptr_index.get((seg, off), -1)

    def fresh(self, rng):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(0x5D10), self.items)
        self.arena = e.alloc(0x4E9)
        e.set_dsptr(ARENA_PTR, self.arena)
        self.area = e.alloc(0x800)
        e.set_dsptr(AREA, self.area)
        seed = rng.randrange(2 ** 32)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        for off in (CLOUDS1, CLOUDS2):
            e.wb(e.ds(off), b'\0\0\0\0')
        e.set_dsb(BODY_COUNT, 0)
        e.wb(e.ds(CURRENT), b'\0\0\0\0')
        self.log.clear()
        self.state.clear()
        self.ptr_index = {}
        return seed

    def seed(self):
        return self.e.dsw(SEED) | self.e.dsw(SEED + 2) << 16

    def world(self, rng, n, near=None):
        e = self.e
        obst = rng.choice([0.05, 0.2, 0.5])
        cells = bytearray(rng.choice(TERRAINS) if rng.random() < obst else 23 for _ in range(1250))
        if rng.random() < 0.3:
            cx, cy = rng.choice([0, 1, 48, 49, rng.randrange(50)]), rng.choice([0, 1, 23, 24, rng.randrange(25)])
        else:
            cx, cy = rng.randrange(2, 48), rng.randrange(2, 23)
        places = [(cx, cy, 1 if rng.random() < 0.85 or cx >= 49 or cy >= 24 else rng.choice([2, 3, 4]))]
        taken = {(cx, cy)}
        spread = near or 2
        for _ in range(n - 1):
            for _t in range(100):
                x, y = cx + rng.randint(-spread, spread), cy + rng.randint(-spread, spread)
                if 0 <= x < 50 and 0 <= y < 25 and (x, y) not in taken:
                    break
            taken.add((x, y))
            big = rng.random() >= 0.85 and x < 49 and y < 24
            places.append((x, y, rng.choice([2, 3, 4]) if big else 1))
        e.wb(lin(self.arena) + 7, cells)
        recs, combats, ptrs = [], [], []
        for _ in places:
            recs.append(bytearray(rng.randrange(256) for _ in range(REC)))
            combats.append(bytearray(COMBAT))
            ptrs.append((e.alloc(REC), e.alloc(COMBAT)))
        for k, ((x, y, size), (rp, _cp)) in enumerate(zip(places, ptrs), 1):
            e.wb(e.ds(SLOTS + 4 * k), [x & 0xFF, y & 0xFF, k, size])
            e.wb(e.ds(PTRS + 4 * k), ptrb(rp))
        e.set_dsb(SLOTS + 3, len(places) + 1)
        e.wb(e.ds(SLOTS + 4 * (len(places) + 1)), [0, 0, 0, 0])
        e.wb(e.ds(PTRS + 4 * (len(places) + 1)), b'\0\0\0\0')
        self.ptrs = ptrs
        self.ptr_index = {rp: i for i, (rp, _cp) in enumerate(ptrs)}
        return cells, recs, combats, places, ptrs

    def append_effect(self, rp, node):
        e = self.e
        p = e.alloc(9)
        e.wb(lin(p), bytes(node[:5]) + b'\0\0\0\0')
        head = lin(rp) + 0xF2
        cur = head
        while True:
            off, seg = struct.unpack('<HH', e.rb(cur, 4))
            if (off, seg) == (0, 0):
                break
            cur = seg * 16 + off + 5
        e.wb(cur, ptrb(p))

    def write(self, recs, combats, ptrs, effects=None, items=None):
        """effects: per creature a list of 5-byte effect nodes; items: per creature a list of (item bytes)."""
        e = self.e
        for i, (r, c, (rp, cp)) in enumerate(zip(recs, combats, ptrs)):
            r = bytearray(r)
            r[0x189:0x18D] = ptrb(ptrs[i + 1][0] if i + 1 < len(ptrs) else None)
            r[0x18D:0x191] = ptrb(cp)
            r[0xF2:0xF6] = b'\0\0\0\0'
            r[0x14D:0x151] = b'\0\0\0\0'
            r[0x151:0x185] = b'\0' * 52
            if items and items[i]:
                slots = equipment(items[i], self.items)
                for k, it in enumerate(slots):
                    if it is not None:
                        p = e.alloc(ITEM)
                        e.wb(lin(p), bytes(items[i][it]))
                        r[0x151 + 4 * k:0x155 + 4 * k] = ptrb(p)
            recs[i][:] = r
            e.wb(lin(rp), r)
            e.wb(lin(cp), c)
            for node in (effects[i] if effects else []):
                self.append_effect(rp, node)
        e.set_dsptr(HEAD, ptrs[0][0])
        e.call(REBUILD)

    def rec(self, i):
        return self.e.rb(lin(self.ptrs[i][0]), REC)

    def combat(self, i):
        return self.e.rb(lin(self.ptrs[i][1]), COMBAT)


def equipment(items, table):
    """START 0x1758's rule (FightRules.Equipment): readied items (+0x34) by base slot; 9 → ring 1 / 2; 0x49 arrows,
    0x1C bolts. Returns item indices per slot."""
    slots = [None] * 13
    for k, it in enumerate(items):
        if it[0x34] == 0:
            continue
        s = table[16 * (it[0x2E] & 0x7F)]
        if s <= 8:
            slots[s] = k
        elif s == 9:
            if slots[9] is None:
                slots[9] = k
            elif slots[10] is None:
                slots[10] = k
        if it[0x2E] == 0x49:
            slots[11] = k
        if it[0x2E] == 0x1C:
            slots[12] = k
    return slots


def make_effects(rng, n):
    return [[rng.choice(EFFECT_POOL), rng.randrange(256), rng.randrange(4), rng.randrange(256), rng.randrange(2)]
            for _ in range(n)]


def creature_bytes(rng, r, c):
    r[0x196] = rng.choice([1, 1, 1, 0])
    r[0x197] = rng.choice([0, 1, 1, 2])
    r[0x195] = rng.choice([0, 0, 0, 5, 4, 6, rng.randrange(256)])
    r[0xE5] = rng.choice([rng.randrange(0, 9), rng.randrange(256)])
    c[0x03] = rng.choice([0, 0, 1, 5, 0xFF, rng.randrange(256)])
    c[0x06] = rng.choice([0, 1, 2, 3, 6, 9, 12, rng.randrange(256)])
    c[0x07] = rng.choice([0, 0, 1, 2])
    c[0x08] = rng.choice([0, 0, 1])
    c[0x09] = rng.randrange(8)
    c[0x0F] = rng.choice([0, 0, 1, 2])
    c[0x13] = rng.choice([0, 0, 0, 1])


def setup(o, rng, kind, n, near=None, effects=0.0, items=False, tweak=None):
    seed = o.fresh(rng)
    cells, recs, combats, places, ptrs = o.world(rng, n, near)
    for r, c in zip(recs, combats):
        creature_bytes(rng, r, c)
    if tweak:
        tweak(recs, combats)
    effs = [make_effects(rng, rng.randint(0, 4)) if rng.random() < effects else [] for _ in recs]
    its = None
    if items:
        its = [[make_item(rng) for _ in range(rng.randint(0, 4))] for _ in recs]
    o.write(recs, combats, ptrs, effs, its)
    for i in range(len(recs)):  # the effect list heads the program now holds
        recs[i][:] = o.rec(i)
    case = {'kind': kind, 'seed': seed, 'cells': bytes(cells).hex(), 'places': [list(p) for p in places],
            'records': [bytes(r).hex() for r in recs], 'combats': [bytes(c).hex() for c in combats],
            'effects': effs}
    if its is not None:
        case['items'] = [[bytes(it).hex() for it in lst] for lst in its]
    return case, recs, combats


WEAPONS = [0x49, 0x1C, 0x2F, 0x2E, 0x1D, 0x14, 0x08, 0x0F, 0x23, 0x24, 0x05]


def make_item(rng):
    it = bytearray(rng.randrange(256) for _ in range(ITEM))
    it[0x2E] = rng.choice(WEAPONS + [rng.randrange(128)])
    it[0x34] = rng.choice([0, 1, 1])
    it[0x39] = rng.choice([0, 1, 2, 5, rng.randrange(256)])
    return it


def after(o, case, recs, combats):
    case['recordsAfter'] = {str(i): o.rec(i).hex() for i in range(len(recs)) if o.rec(i) != bytes(recs[i])}
    case['combatsAfter'] = {str(i): o.combat(i).hex() for i in range(len(recs)) if o.combat(i) != bytes(combats[i])}
    case['log'] = [list(x) if isinstance(x, list) else x for x in o.log]
    case['seedAfter'] = o.seed()
    e = o.e
    case['placesAfter'] = [[e.dsb(SLOTS + 4 * k), e.dsb(SLOTS + 4 * k + 1)] for k in range(1, len(recs) + 1)]
    cells = e.rb(lin(o.arena) + 7, 1250).hex()
    if cells != case['cells']:
        case['cellsAfter'] = cells


def classes_cases(oc, rng):
    cases = []
    e = oc.e
    rp = e.alloc(REC)
    for cls in range(256):
        oc.log.clear()
        e.call(DISPATCH, [cls, rp[0], rp[1]])
        cases.append({'kind': 'classes', 'class': cls, 'ids': list(oc.log)})
    return cases


def helpless_case(o, rng):
    case, recs, combats = setup(o, rng, 'helpless', 1, effects=0.9)
    p = o.ptrs[0][0]
    case['result'] = o.e.call(HELPLESS, [p[0], p[1]])[0] & 0xFF
    after(o, case, recs, combats)
    return case


def search_case(o, rng):
    case, recs, combats = setup(o, rng, 'search', 1, effects=0.9)
    e = o.e
    p = o.ptrs[0][0]
    out = e.alloc(4)
    eid = rng.choice(EFFECT_POOL)
    r = e.call(SEARCH, [p[0], p[1], eid, out[0], out[1]])[0] & 0xFF
    off, seg = struct.unpack('<HH', e.rb(lin(out), 4))
    idx = -1
    cur = lin(p) + 0xF2
    k = 0
    while True:
        o2, s2 = struct.unpack('<HH', e.rb(cur, 4))
        if (o2, s2) == (0, 0):
            break
        if (s2, o2) == (seg, off):
            idx = k
        cur = s2 * 16 + o2 + 5
        k += 1
    case.update({'id': eid, 'result': r, 'node': idx if (off, seg) != (0, 0) else -2})
    after(o, case, recs, combats)
    return case


def count_case(o, rng):
    case, recs, combats = setup(o, rng, 'count', rng.randint(1, 8), near=rng.choice([1, 2, 4]))
    p = o.ptrs[0][0]
    rg = rng.choice([1, 1, 2, 3, 6, 0xFF, rng.randrange(256)])
    n = o.e.call(COUNT, [p[0], p[1], rg])[0] & 0xFF
    case.update({'range': rg, 'result': n, 'slots': list(o.e.rb(o.e.ds(0x75A9), n))})
    after(o, case, recs, combats)
    return case


def set_party_move(o, rng):
    v = rng.choice([0, 0, 1, 2, 0xFFFE, rng.randrange(0x10000)])
    o.e.wb(lin(o.area) + 0x6E4, struct.pack('<H', v))
    return v


def rate_case(o, rng):
    case, recs, combats = setup(o, rng, 'rate', 1)
    recs[0][0x1A5] = rng.choice([0, 1, 6, 9, 12, 0x60, 0x61, rng.randrange(256)])
    o.e.wb(lin(o.ptrs[0][0]) + 0x1A5, [recs[0][0x1A5]])
    case['records'][0] = bytes(recs[0]).hex()
    case['partyMove'] = set_party_move(o, rng)
    if rng.random() < 0.5:
        o.state['rate'] = case['rate'] = rng.randrange(256)
    p = o.ptrs[0][0]
    case['result'] = o.e.call(RATE, [p[0], p[1]])[0] & 0xFF
    after(o, case, recs, combats)
    return case


def enemyrate_case(o, rng):
    case, recs, combats = setup(o, rng, 'enemyrate', rng.randint(1, 7))
    case['partyMove'] = set_party_move(o, rng)
    p = o.ptrs[0][0]
    case['result'] = o.e.call(ENEMY_RATE, [p[0], p[1]])[0] & 0xFF
    after(o, case, recs, combats)
    return case


def bandage_case(o, rng):
    case, recs, combats = setup(o, rng, 'bandage', rng.randint(1, 7))
    flag = rng.choice([0, 1])
    case['flag'] = flag
    case['result'] = o.e.call(BANDAGE, [flag])[0] & 0xFF
    after(o, case, recs, combats)
    return case


def recalc_case(o, rng):
    case, recs, combats = setup(o, rng, 'recalc', 1, items=True)
    if rng.random() < 0.6:
        o.state['rate'] = case['rate'] = rng.choice([0, 1, 2, 3, 4, 5, 6, 10, rng.randrange(256)])
    p = o.ptrs[0][0]
    o.e.call(RECALC, [p[0], p[1]])
    after(o, case, recs, combats)
    return case


def move_case(o, rng):
    case, recs, combats = setup(o, rng, 'move', rng.randint(1, 5), effects=0.3)
    d = rng.randrange(8)
    x, y, _s = case['places'][0]
    nx, ny = x + [0, 1, 1, 1, 0, -1, -1, -1][d], y + [-1, -1, 0, 1, 1, 1, 0, -1][d]
    if not (0 <= nx < 50 and 0 <= ny < 25):
        d = (d + 4) % 8
    case['dir'] = d
    if len(recs) > 1 and rng.random() < 0.2:
        o.state['kill'] = case['kill'] = rng.randrange(1, len(recs))
    p = o.ptrs[0][0]
    o.e.call(MOVE, [p[0], p[1], d])
    after(o, case, recs, combats)
    return case


def free_case(o, rng):
    def tweak(recs, combats):
        recs[0][0x196] = 1
        side = rng.choice([0, 1])
        recs[0][0x197] = side
        for r in recs[1:]:
            r[0x197] = rng.choice([1 - side, 1 - side, 1 - side, side, 2])
    case, recs, combats = setup(o, rng, 'free', rng.randint(2, 7), near=1, effects=0.15, tweak=tweak)
    d = rng.randrange(9)
    case['dir'] = d
    can = [i for i in range(1, len(recs)) if rng.random() < 0.8]
    o.state['canTarget'] = case['canTarget'] = can
    if rng.random() < 0.2:
        o.state['kill'] = case['kill'] = rng.randrange(1, len(recs))
    p = o.ptrs[0][0]
    o.e.call(FREE, [p[0], p[1], d])
    after(o, case, recs, combats)
    return case


def cloud_node(o, rng, x, y, caster, ncells, index):
    e = o.e
    node = bytearray(0x1E)
    node[0:4] = ptrb(caster)
    for i in range(1, 10):
        node[7 + i] = rng.choice([23, 23, 0x1F, rng.randrange(66)])
        node[0x10 + i] = rng.choice([0, 1, 1]) if i <= ncells else rng.choice([0, 1])
    node[0x1A], node[0x1B], node[0x1C] = x & 0xFF, y & 0xFF, index
    p = e.alloc(0x1E)
    e.wb(lin(p), node)
    return p, node


def build_list(o, head_off, nodes):
    e = o.e
    prev = None
    for p, _n in nodes:
        if prev is None:
            e.set_dsptr(head_off, p)
        else:
            e.wb(lin(prev) + 4, ptrb(p))
        prev = p


def effect_list(o, i):
    e = o.e
    out = []
    off, seg = struct.unpack('<HH', e.rb(lin(o.ptrs[i][0]) + 0xF2, 4))
    while (off, seg) != (0, 0):
        node = e.rb(seg * 16 + off, 9)
        out.append(list(node[:5]))
        off, seg = struct.unpack('<HH', node[5:9])
    return out


def terrain_case(o, rng, kind='terrain'):
    case, recs, combats = setup(o, rng, kind, rng.randint(1, 4), effects=0.4)
    e = o.e
    x, y, _s = case['places'][0]
    cells = bytearray.fromhex(case['cells'])
    mix = rng.choice([[0x1C], [0x1E], [0x1C, 0x1E, 0x1E]])
    for yy in range(max(0, y - 1), min(25, y + 3)):
        for xx in range(max(0, x - 1), min(50, x + 3)):
            if rng.random() < 0.5:
                cells[yy * 50 + xx] = rng.choice(mix)
    e.wb(lin(o.arena) + 7, cells)
    case['cells'] = bytes(cells).hex()
    nodes = []
    for _ in range(rng.randint(0, 3)):
        cx, cy = x + rng.randint(-2, 1), y + rng.randint(-2, 1)
        caster = rng.randrange(len(recs))
        p, node = cloud_node(o, rng, cx, cy, o.ptrs[caster][0], 4, rng.randrange(4))
        nodes.append((p, node))
    build_list(o, CLOUDS1, nodes)
    case['clouds1Casters'] = [o.who(struct.unpack('<HH', n[0:4])[1], struct.unpack('<HH', n[0:4])[0])
                              for _p, n in nodes]
    case['clouds1Nodes'] = [bytes(n).hex() for _p, n in nodes]
    case['saves'] = [rng.choice([0, 1]) for _ in range(2)]
    o.state['saves'] = list(case['saves'])
    flag = rng.choice([0, 1])
    case['flag'] = flag
    p = o.ptrs[0][0]
    if kind == 'terrainfull':
        e.set_dsb(0x4FD3, 5)  # in a fight: the death takes the creature off the map
    e.call(TERRAIN, [p[0], p[1], flag])
    after(o, case, recs, combats)
    case['currentAfter'] = o.who(e.dsw(CURRENT + 2), e.dsw(CURRENT))
    if kind == 'terrainfull':
        case['effectsAfter'] = [effect_list(o, i) for i in range(len(recs))]
    return case


def cloudgone_case(o, rng, first=False):
    case, recs, combats = setup(o, rng, 'cloudgone1' if first else 'cloudgone', rng.randint(1, 3))
    e = o.e
    nodes = []
    for _ in range(rng.randint(0, 4)):
        cx, cy = rng.randrange(2, 48), rng.randrange(2, 23)
        caster = rng.randrange(len(recs))
        p, node = cloud_node(o, rng, cx, cy, o.ptrs[caster][0], 4 if first else 9, rng.randrange(3))
        nodes.append((p, node))
    build_list(o, CLOUDS1 if first else CLOUDS2, nodes)
    case['clouds2Casters'] = [o.who(struct.unpack('<HH', n[0:4])[1], struct.unpack('<HH', n[0:4])[0])
                              for _p, n in nodes]
    case['clouds2Nodes'] = [bytes(n).hex() for _p, n in nodes]
    bodies = []
    nb = rng.randint(0, 4)
    for k in range(1, nb + 1):
        if nodes and rng.random() < 0.6:
            _p, n = rng.choice(nodes)
            bx, by = n[0x1A] + rng.randint(-1, 1), n[0x1B] + rng.randint(-1, 1)
        else:
            bx, by = rng.randrange(50), rng.randrange(25)
        who = rng.choice([-1] + list(range(len(recs))))
        e.wb(e.ds(BODIES + 7 * k), ptrb(o.ptrs[who][0] if who >= 0 else None) + bytes([bx, by, 23]))
        bodies.append([who, bx, by])
    e.set_dsb(BODY_COUNT, nb)
    case['bodies'] = bodies
    caster = rng.randrange(len(recs))
    param = rng.randrange(4) << 4 | rng.randrange(16)
    if nodes and rng.random() < 0.7:
        k = rng.randrange(len(nodes))
        caster = case['clouds2Casters'][k]
        param = nodes[k][1][0x1C] << 4 | rng.randrange(16)
    eff = e.alloc(9)
    e.wb(lin(eff), bytes([0x28 if first else 0x5B, 0, 0, param, 1, 0, 0, 0, 0]))
    case.update({'caster': caster, 'param': param})
    cp_ = o.ptrs[caster][0]
    e.call(CLOUD_GONE1 if first else CLOUD_GONE, [cp_[0], cp_[1], eff[0], eff[1], 1])
    after(o, case, recs, combats)
    left = []
    head = CLOUDS1 if first else CLOUDS2
    off, seg = e.dsw(head), e.dsw(head + 2)
    while (off, seg) != (0, 0):
        left.append(next(i for i, (pp, _n) in enumerate(nodes) if pp == (seg, off)))
        off, seg = struct.unpack('<HH', e.rb(seg * 16 + off + 4, 4))
    case['clouds2After'] = left
    return case


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 300
    rng = random.Random(0xC07AB)
    cases = classes_cases(Oracle(gamedir, classes=True), rng)
    o = Oracle(gamedir)
    for fn in (helpless_case, search_case, count_case, rate_case, enemyrate_case, bandage_case, recalc_case,
               move_case, free_case, terrain_case, cloudgone_case, lambda o_, r_: cloudgone_case(o_, r_, True)):
        for _ in range(count * (2 if fn in (move_case, free_case, terrain_case) else 1)):
            cases.append(fn(o, rng))
    of = Oracle(gamedir, full=True)  # after the others, so their cases stay as they were
    for _ in range(count * 2):
        cases.append(terrain_case(of, rng, 'terrainfull'))
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, indent=0)
    for k in sorted({c['kind'] for c in cases}):
        cs = [c for c in cases if c['kind'] == k]
        print('%s: %d cases, %d with a log' % (k, len(cs), sum(1 for c in cs if c.get('log'))))


if __name__ == '__main__':
    main()
