#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the fight AI's routines that differ from Curse's, the turn menu's line and the
item handler, run by the program itself (por_emu.py, unicorn) on made-up records, for GoldBox.Core's
SotsbAiProgramTests (docs/re/sotsb-party.md §8).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; needs unicorn 2.x; inputs are untrusted data):
    sotsb_ai_oracle.py GAMEDIR OUT.json [N]

Records are 439 bytes (0x1B7; combat record pointer +0x1A1, 23 bytes; effect list +0xFB: id +0, next +5; item list
+0x161: 67-byte items, next +0x2A). RandSeed DS:599C is random per case. Kinds:
- cast: tpov_0090:0544 (OVR 0xD4C6), the AI's spell choice, with the should-cast test :02f0 trapped (it accepts the
  case's spells, logged with the priority) and the cast tpov_00c9:2558 trapped (logged, scripted result); the effect
  search tpov_0151:28c8 (Feeblemind 0x44), the side tpov_0151:2af8 and the dice run as they are. DS:8E14 quick magic,
  DS:87CC the team counts.
- worth: tpov_0090:1439 (OVR 0xE3BB), the weapon worth, on a made-up item and base item entry (DS:7524 + 16 x type).
- morale: tpov_0090:12ac (OVR 0xE22E) on a list of 1-5 creatures (DS:7D3C, link +0x19D), the first tested: the
  trigger tpov_0145:0466 trapped (returns; no effects), the surrender tpov_0145:12e5, the end of actions
  tpov_0151:2dec and the message tpov_0151:173f trapped and logged; the fastest enemy tpov_00c9:2ae2, the movement
  tpov_0151:25ea (no items, no effects) and the dice run as they are. DS:8E13 the enemy HP %, [DS:67CA] + 0x58C the
  morale cell ($7EC6), [DS:67CA] + 0x6E4 the party movement modifier ($7F72).
- handler: tpov_0100:1a23 (OVR 0x28B84), the item handler, readied or not, on the current creature DS:7D38: the
  item-effect caller tpov_0145:0423, the ability recalculation tpov_0145:16c0 and the effect removal tpov_0145:00a6
  trapped and logged; tpov_0164:0d6b and the tables (spells DS:449D, magic-user gains DS:5448) as they are. The stack
  below the call is zeroed at the routine's entry: its count local starts from residue (an original bug; the port
  counts from 0, which is what zero residue gives).
- ready: tpov_0100:1c0f (OVR 0x28D70), Ready, on the current creature's list with the readied pointers +0x165 + 4k set
  as the stat recalculation sets them; the handler :1a23 and the two printers tpov_0151:16e3 / :0438 trapped and
  logged; DS:67E7 the context (5 = a fight), +0x1A9 the AI byte.
- menu: tpov_0089:0d63 (OVR 0xC14E), the turn menu's line: the menu routine tpov_016b:03c9 trapped (it logs the words
  and answers D, not extended); [DS:67C6] + 0x1CA the no-magic cell ($4BE5), DS:67EF the debug flag.
Out: the results, the bytes changed, the logged calls and RandSeed after. The records are made up here; the output
goes in tests/fixtures-private/sotsb/program-v1.30/ai.json. Nothing from the game is stored except the two DS tables
the handler reads (spell bytes 0..1 and the gains), which the test checks the kit against.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC, COMBAT_PTR, COMBAT = 0x1B7, 0x1A1, 0x17
ITEM, ITEM_NEXT = 0x43, 0x2A
CAST, SHOULD, CAST_AUTO = 0xD4C6, 0xD272, 0x17442
WORTH, MORALE = 0xE3BB, 0xE22E
TRIGGER, SURRENDER, END_ACTIONS, MESSAGE = 0x3624E, 0x370CD, 0x3AF3D, 0x39890
HANDLER, ITEM_EFFECT, ABILITY, REMOVE = 0x28B84, 0x3620B, 0x374A8, 0x35E8E
READY, PRINT, PRINT_ITEM = 0x28D70, 0x39834, 0x38589
MENU_LINE, MENU, MENU_CLEAR = 0xC14E, 0x3D59C, 0x3DEDB
SEED = 0x599C
HEAD, CURRENT, VIEW_A, VIEW_B = 0x7D3C, 0x7D38, 0x67C6, 0x67CA
ITEMS_DS, SPELLS_DS, GAINS_DS = 0x7524, 0x449D, 0x5448
ARROW, BOLT = 0x1E, 0x0C
CURE_TARGET, TARGET_LIST, LIST_BUILDER = 0x16A47, 0x3ACC1, 0x414F2
EQUIP, USE, RECALC, ATTACKS_LEFT, PANEL = 0xE4C6, 0x29917, 0x3A292, 0x15CE3, 0x38DE0
CAST_NOW, SCROLL_PICK, CLEAR_MENU, VIEW_REDRAW, LOSE_ITEM, SCROLL_SPENT = 0x2DA4E, 0x2ACBB, 0x3B581, 0x39978, 0x3966C, 0x32ACA
ARENA_PTR, GRID, SLOTS, POINTERS, BODIES, BODY_COUNT = 0x86CE, 0x8093, 0x7EDF, 0x8571, 0x868E, 0x86CD
ARENA_W, ARENA_H = 50, 25
ADD_EFFECT, ITEM_EFFECT_ROUTINE = 0x3701D, 0x145D3


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else b'\0\0\0\0'


def pstr(e, seg, off):
    n = e.rb(seg * 16 + off)[0]
    return e.rb(seg * 16 + off + 1, n).decode('latin-1')


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        with open(find(gamedir, 'ITEMS'), 'rb') as f:
            self.items = f.read()[2:2 + 16 * 128]
        self.e = e = Emu(exe, ovr)
        self.log = []
        self.state = {}
        e.trap_ovr(TRIGGER, Emu.ret(6))

        def logged(name, nbytes, ax=None, args=()):
            def f(em):
                self.log.append([name] + [em.arg(a) & 0xFF for a in args])
                em.pop_ret(nbytes, ax)
            return f

        def should(em):
            pr, sp = em.arg(0) & 0xFF, em.arg(2) & 0xFF
            self.log.append(['should', sp, pr])
            em.pop_ret(8, 1 if sp in self.state['accept'] else 0)
        e.trap_ovr(SHOULD, should)

        def cast_auto(em):
            res = em.arg(2) * 16 + em.arg(0)
            self.log.append(['cast', em.arg(6) & 0xFF, em.arg(4) & 0xFF])
            e.wb(res, [self.state['castResult']])
            em.pop_ret(8)
        e.trap_ovr(CAST_AUTO, cast_auto)

        e.trap_ovr(SURRENDER, logged('surrender', 10, None, (4,)))
        e.trap_ovr(END_ACTIONS, logged('end', 4, 1))
        e.trap_ovr(MESSAGE, logged('message', 12))

        def item_effect(em):
            # (removed, item far, &creature far, id): Ghidra's first parameter is pushed last (arg0)
            self.log.append(['effect', em.arg(0) & 0xFF, em.arg(10) & 0xFF])
            em.pop_ret(12)
        e.trap_ovr(ITEM_EFFECT, item_effect)
        e.trap_ovr(ABILITY, logged('ability', 6, None, (0,)))
        e.trap_ovr(REMOVE, logged('remove', 10, None, (4,)))

        def zero_stack(em):
            sp = em.stack()
            em.wb(sp - 0x200, bytes(0x200))
        self.zero_handler_stack = zero_stack

        def handler_logged(em):
            self.log.append(['handler', em.arg(0) & 0xFF])
            em.pop_ret(6)
        self.handler_logged = handler_logged

        def printer(em):
            self.log.append(['print', pstr(em, em.arg(2), em.arg(0))])
            em.pop_ret(4)
        e.trap_ovr(PRINT, printer)
        e.trap_ovr(PRINT_ITEM, logged('printItem', 16))

        def menu(em):
            self.log.append(['menu', pstr(em, em.arg(16), em.arg(14))])
            e.wb(em.arg(2) * 16 + em.arg(0), [0])
            em.pop_ret(22, ord('D'))
        e.trap_ovr(MENU, menu)
        e.trap_ovr(MENU_CLEAR, Emu.ret(0))

    def fresh(self, rng):
        e = self.e
        e.reset_heap()
        seed = rng.randrange(2 ** 32)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        for t in range(128):
            e.wb(e.ds(ITEMS_DS + 16 * t), self.items[16 * t:16 * t + 16])
        for off in (VIEW_A, VIEW_B):
            e.set_dsptr(off, e.alloc(0x800))
        self.log.clear()
        self.state.clear()
        return seed

    def seed(self):
        return self.e.dsw(SEED) | self.e.dsw(SEED + 2) << 16

    def view_word(self, which, off, v):
        e = self.e
        p = e.dsptr(which)
        e.wb(lin(p) + off, struct.pack('<H', v))

    def chain(self, nodes, size, nxt):
        e = self.e
        head, ptrs = None, []
        for node in reversed(nodes):
            p = e.alloc(size)
            buf = bytearray(size)
            buf[:len(node)] = node
            buf[nxt:nxt + 4] = ptrb(head)
            e.wb(lin(p), buf)
            head = p
            ptrs.insert(0, p)
        return head, ptrs

    def creatures(self, recs, combats, items=None, effects=None):
        """Records with their combat records, linked from DS:7D3C; returns the record pointers."""
        e = self.e
        ptrs = [e.alloc(REC) for _ in recs]
        cps = [e.alloc(COMBAT) for _ in recs]
        for i, (r, c) in enumerate(zip(recs, combats)):
            r[COMBAT_PTR:COMBAT_PTR + 4] = ptrb(cps[i])
            r[0x19D:0x1A1] = ptrb(ptrs[i + 1] if i + 1 < len(ptrs) else None)
            if effects and effects[i]:
                head, _ = self.chain([bytes([x]) for x in effects[i]], 9, 5)
                r[0xFB:0xFF] = ptrb(head)
            else:
                r[0xFB:0xFF] = bytes(4)
            if items and items[i]:
                head, iptrs = self.chain(items[i], ITEM, ITEM_NEXT)
                r[0x161:0x165] = ptrb(head)
                self.item_ptrs = iptrs
            else:
                r[0x161:0x165] = bytes(4)
            e.wb(lin(ptrs[i]), r)
            e.wb(lin(cps[i]), c)
        e.set_dsptr(HEAD, ptrs[0])
        e.set_dsptr(CURRENT, ptrs[0])
        self.cps = cps
        return ptrs


def blank(rng, n=1):
    recs, combats = [], []
    for _ in range(n):
        r = bytearray(rng.randrange(256) for _ in range(REC))
        for off, size in [(0xFB, 4), (0x161, 4), (0x165, 52), (0x19D, 4), (COMBAT_PTR, 4)]:
            r[off:off + size] = bytes(size)
        r[0x1A7] = rng.choice([1, 1, 1, 0])
        r[0x1A8] = rng.choice([0, 1, 1])
        recs.append(r)
        combats.append(bytearray(rng.randrange(256) for _ in range(COMBAT)))
    return recs, combats


def finish(o, case, recs, combats, ptrs):
    case['records'] = [bytes(r).hex() for r in recs]
    case['combats'] = [bytes(c).hex() for c in combats]
    case['recordsAfter'] = {}
    case['combatsAfter'] = {}
    for i, p in enumerate(ptrs):
        a = o.e.rb(lin(p), REC)
        if a != bytes(recs[i]):
            case['recordsAfter'][str(i)] = a.hex()
        ca = o.e.rb(lin(o.cps[i]), COMBAT)
        if ca != bytes(combats[i]):
            case['combatsAfter'][str(i)] = ca.hex()
    case['log'] = [list(x) for x in o.log]
    case['seedAfter'] = o.seed()


def cast_case(o, rng):
    seed = o.fresh(rng)
    recs, combats = blank(rng)
    r, c = recs[0], combats[0]
    for s in range(75):
        r[0x1E + s] = rng.choice([0] * 10 + [rng.randrange(1, 118)])
    if rng.random() < 0.15:
        for s in range(1, 75):
            r[0x1E + s] = 0
    r[0xFF] = rng.choice([0, 0x80 + rng.randrange(0x80)])
    c[0x01] = rng.choice([0, 1, 1, 1])
    c[0x16] = rng.choice([0, 1, 1, 1])
    effects = [[x for x in rng.sample([0x44, 0x12, 0x27, 0x4A, 0x0C], rng.randrange(3)) if rng.random() < 0.6]]
    ptrs = o.creatures(recs, combats, effects=effects)
    e = o.e
    quick, teams = rng.choice([0, 1]), [rng.choice([0, 1, 1, 3]), rng.choice([0, 1, 1, 3])]
    e.set_dsb(0x8E14, quick)
    e.set_dsb(0x87CC, teams[0])
    e.set_dsb(0x87CD, teams[1])
    accept = [s for s in range(1, 118) if s != 3 and rng.random() < 0.2]
    o.state['accept'] = accept
    o.state['castResult'] = rng.choice([0, 1])
    al = e.call(CAST, [ptrs[0][0], ptrs[0][1]])[0] & 0xFF
    case = {'kind': 'cast', 'seed': seed, 'effects': effects[0], 'quick': quick, 'teams': teams, 'accept': accept,
            'castResult': o.state['castResult'], 'result': al}
    finish(o, case, recs, combats, ptrs)
    return case


def item_bytes(rng, t):
    it = bytearray(rng.randrange(256) for _ in range(ITEM))
    it[0x2E] = t
    it[ITEM_NEXT:ITEM_NEXT + 4] = bytes(4)
    it[0x32] = rng.choice([0, 1, 2, 3, 0xFF, 0xFE, rng.randrange(256)])
    it[0x34] = rng.choice([0, 1])
    it[0x36] = rng.choice([0, 0, 0, 1])
    it[0x3D] = rng.choice([0, 0x53, rng.randrange(16), rng.randrange(256)])
    it[0x3E] = rng.choice([0, 0x84, 0x81, 0x85, 0x89, 0x80, rng.randrange(256)])
    return it


def worth_case(o, rng):
    seed = o.fresh(rng)
    recs, combats = blank(rng)
    r = recs[0]
    t = rng.randrange(128)
    entry = bytearray(o.items[16 * t:16 * t + 16])
    if rng.random() < 0.5:
        entry = bytearray(rng.randrange(256) for _ in range(16))
        entry[1] = rng.choice([0, 1, 2, 3])
        entry[14] = rng.choice([0, 8, 0x10, 0x18, rng.randrange(256)])
    r[0x199] = rng.choice([0, 1, 2, 3, rng.randrange(256)])
    r[0x120] = rng.randrange(16)
    it = item_bytes(rng, t)
    ptrs = o.creatures(recs, combats)
    e = o.e
    e.wb(e.ds(ITEMS_DS + 16 * t), entry)
    ip = e.alloc(ITEM)
    e.wb(lin(ip), it)
    al = e.call(WORTH, [ptrs[0][0], ptrs[0][1], ip[0], ip[1]])[0] & 0xFF
    case = {'kind': 'worth', 'seed': seed, 'entry': bytes(entry).hex(), 'item': bytes(it).hex(), 'result': al}
    finish(o, case, recs, combats, ptrs)
    return case


def morale_case(o, rng):
    seed = o.fresh(rng)
    n = rng.randint(1, 5)
    recs, combats = blank(rng, n)
    for r, c in zip(recs, combats):
        r[0x70] = rng.randrange(1, 256)
        r[0x1B5] = rng.randrange(0, r[0x70] + 1)
        r[0x11] = rng.randrange(0, 26)
        r[0x1C] = rng.randrange(0, 101)
        r[0x19B:0x19D] = rng.randrange(0x500).to_bytes(2, 'little')
        c[0x10] = rng.choice([0, 0, 0, 1])
    r = recs[0]
    r[0xFF] = rng.choice([0, 0x80 + rng.randrange(0x80), 0x80 + rng.randrange(0x34)])
    r[0x13] = rng.randrange(0, 12)
    r[0x1A7] = 1
    ptrs = o.creatures(recs, combats)
    hp, threshold, move = rng.randrange(0, 101), rng.choice([0, 10, 50, 90, rng.randrange(1 << 16)]), rng.randrange(1 << 16)
    o.e.set_dsb(0x8E13, hp)
    o.view_word(VIEW_B, 0x58C, threshold)
    o.view_word(VIEW_B, 0x6E4, move)
    al = o.e.call(MORALE, [ptrs[0][0], ptrs[0][1]])[0] & 0xFF
    case = {'kind': 'morale', 'seed': seed, 'hpPercent': hp, 'threshold': threshold, 'partyMove': move, 'result': al,
            'morale': o.e.dsb(0x87E2)}
    finish(o, case, recs, combats, ptrs)
    return case


def handler_case(o, rng):
    seed = o.fresh(rng)
    recs, combats = blank(rng)
    r = recs[0]
    r[0x6B] = rng.choice([6, 6, rng.randrange(1, 8)])
    for k in range(7):
        r[0x111 + k] = rng.choice([0, 0, rng.randrange(1, 20), rng.randrange(256)])
        r[0x118 + k] = rng.choice([0, 0, rng.randrange(1, 20)])
    r[0x116] = rng.choice([0, 3, 8, 9, 10, 12, 14, 16, 18, rng.randrange(256)])
    r[0xEF] = rng.choice([0, 1, 5, 10, 20, rng.randrange(256)])
    for s in range(75):
        r[0x1E + s] = rng.choice([0] * 6 + [rng.randrange(1, 118)])
    r[0x14B] = rng.randrange(0, 12)
    t = rng.randrange(128)
    it = item_bytes(rng, t)
    it[0x3E] = 0x80 | rng.choice([0, 1, 1, 1, 2, 3, 4, 5, 9, 9, 12, rng.randrange(128)])
    readied = rng.choice([0, 1])
    ptrs = o.creatures(recs, combats)
    e = o.e
    ip = e.alloc(ITEM)
    e.wb(lin(ip), it)
    e.trap_ovr(HANDLER, o.zero_handler_stack)
    e.set_dsb(0x8DB8, 0)
    e.call(HANDLER, [ip[0], ip[1], readied])
    case = {'kind': 'handler', 'seed': seed, 'item': bytes(it).hex(), 'readied': readied,
            'itemAfter': e.rb(lin(ip), ITEM).hex(), 'ds8db8': e.dsb(0x8DB8)}
    finish(o, case, recs, combats, ptrs)
    return case


def readied_slots(o, items):
    eq = [None] * 13
    hands = 0
    for k, it in enumerate(items):
        if it[0x34] == 0:
            continue
        slot = o.items[16 * it[0x2E]]
        if slot < 9:
            eq[slot] = k
        elif slot == 9:
            if eq[9] is None:
                eq[9] = k
            elif eq[10] is None:
                eq[10] = k
        if it[0x2E] == ARROW:
            eq[11] = k
        if it[0x2E] == BOLT:
            eq[12] = k
        hands = (hands + o.items[16 * it[0x2E] + 1]) & 0xFF
    return eq, hands


def masked(it):
    """An item with its link +0x2A zeroed (the emulator's pointers)."""
    it = bytearray(it)
    it[ITEM_NEXT:ITEM_NEXT + 4] = bytes(4)
    return bytes(it)


def ready_case(o, rng):
    seed = o.fresh(rng)
    recs, combats = blank(rng)
    r = recs[0]
    types = [t for t in range(128) if o.items[16 * t] != 0xFF]
    n = rng.randint(1, 6)
    items = []
    for _ in range(n):
        t = rng.choice([ARROW, BOLT, 0x27, 0x49, rng.choice(types), rng.choice(types), rng.choice(types)])
        it = item_bytes(rng, t)
        it[0x3E] = rng.choice([0, 0, 0x80, 0x81, 0x89])
        it[0x34] = rng.choice([0, 0, 1])
        items.append(it)
    eq, hands = readied_slots(o, items)
    r[0x199] = rng.choice([hands, hands, rng.randrange(4)])
    r[0x130] = rng.choice([0xFF, rng.randrange(256)])
    r[0x1A9] = rng.choice([0, 1])
    pick = rng.randrange(n)
    ptrs = o.creatures(recs, combats, items=[items])
    e = o.e
    iptrs = o.item_ptrs
    rp = lin(ptrs[0])
    for k in range(13):
        e.wb(rp + 0x165 + 4 * k, ptrb(iptrs[eq[k]] if eq[k] is not None else None))
    context = rng.choice([5, 5, 1, 2])
    e.set_dsb(0x67E7, context)
    e.trap_ovr(HANDLER, o.handler_logged)
    e.call(READY, [iptrs[pick][0], iptrs[pick][1]])
    case = {'kind': 'ready', 'seed': seed, 'items': [bytes(i).hex() for i in items], 'pick': pick, 'context': context,
            'itemsAfter': [masked(e.rb(lin(p), ITEM)).hex() for p in iptrs]}
    finish(o, case, recs, combats, ptrs)
    return case


def menu_case(o, rng):
    seed = o.fresh(rng)
    recs, combats = blank(rng)
    r, c = recs[0], combats[0]
    c[0x06] = rng.choice([0, 0, 1, 6, 12])
    c[0x01] = rng.choice([0, 1, 1])
    r[0x160] = rng.choice([0, 0, 1, 5])
    for s in range(75):
        r[0x1E + s] = 0
    k = rng.choice([None, None, 0, 1, 0x4A, 0x4B, 74, rng.randrange(75)])
    if k is not None and k < 75:
        r[0x1E + k] = rng.randrange(1, 256)
    if k == 0x4B:
        r[0x1E + 0x4B] = 5  # past the slots: not read
    nomagic, debug = rng.choice([0, 0, 0, 1]), rng.choice([0, 0, 0, 1])
    ptrs = o.creatures(recs, combats)
    e = o.e
    o.view_word(VIEW_A, 0x1CA, nomagic)
    e.set_dsb(0x67EF, debug)
    key = e.alloc(2)
    e.call(MENU_LINE, [ptrs[0][0], ptrs[0][1], key[0], key[1]])
    case = {'kind': 'menu', 'seed': seed, 'noMagic': nomagic, 'debug': debug, 'key': e.rb(lin(key))[0]}
    finish(o, case, recs, combats, ptrs)
    return case


def place(o, rng, me_ptr, others, arena_fill=0x17):
    """The caster in slot 1 at a random inner square, the others in slots 2.. on squares around it; the arena, grid,
    slot table and creature pointers written. Returns the slot list [(x, y)] (index 0 = slot 1)."""
    e = o.e
    x0, y0 = rng.randrange(3, 47), rng.randrange(3, 22)
    arena = bytearray([arena_fill]) * (ARENA_W * ARENA_H)
    grid = bytearray(ARENA_W * ARENA_H)
    cells = [(x0 + dx, y0 + dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1) if (dx, dy) != (0, 0)]
    rng.shuffle(cells)
    spots = [(x0, y0)] + [cells[i] if rng.random() < 0.8 else (rng.randrange(50), rng.randrange(25)) for i in range(len(others))]
    for k in range(1, 16):
        e.wb(e.ds(SLOTS + 4 * k), bytes(4))
        e.wb(e.ds(POINTERS + 4 * k), bytes(4))
    for k, (p, (x, y)) in enumerate(zip([me_ptr] + others, spots), 1):
        e.wb(e.ds(SLOTS + 4 * k), bytes([x, y, 0, 1]))
        e.wb(e.ds(POINTERS + 4 * k), ptrb(p))
        grid[y * ARENA_W + x] = k
    e.wb(e.ds(SLOTS), bytes([0, 0, 0, len(spots)]))
    o.cells = cells
    o.arena, o.grid = arena, grid
    return spots


def write_arena(o):
    e = o.e
    a = e.alloc(7 + ARENA_W * ARENA_H)
    e.wb(lin(a) + 7, o.arena)
    e.set_dsptr(ARENA_PTR, a)
    e.wb(e.ds(GRID), o.grid)


def body_case(o, rng):
    seed = o.fresh(rng)
    n = rng.randint(1, 6)
    recs, combats = blank(rng, n + rng.randint(0, 3))
    for r in recs:
        r[0x70] = rng.randrange(1, 60)
        r[0x1B5] = rng.choice([r[0x70], rng.randrange(0, r[0x70] + 1), rng.randrange(0, 8)])
        r[0x1A6] = rng.choice([0, 0, 5, 6, 7, 8, 2])
    ptrs = o.creatures(recs, combats)
    spots = place(o, rng, ptrs[0], ptrs[1:n])
    bodies = []
    for b in range(rng.randint(0, 4)):
        who = rng.randrange(n, len(ptrs)) if len(ptrs) > n else rng.randrange(1, n) if n > 1 else 0
        x, y = rng.choice(o.cells)
        ground = rng.choice([0x1E, 0x1C, 0x1F, 0x17, 0x1E])
        if o.grid[y * ARENA_W + x] == 0:
            o.arena[y * ARENA_W + x] = ground
        bodies.append([who, x, y, ground])
    write_arena(o)
    e = o.e
    for k in range(1, 9):
        e.wb(e.ds(BODIES + 7 * k), bytes(7))
    for k, (who, x, y, _) in enumerate(bodies, 1):
        e.wb(e.ds(BODIES + 7 * k), ptrb(ptrs[who]) + bytes([x, y, 0]))
    e.set_dsb(BODY_COUNT, len(bodies))
    out = e.alloc(4)
    al = e.call(CURE_TARGET, [ptrs[0][0], ptrs[0][1], out[0], out[1]])[0] & 0xFF
    got = e.rb(lin(out), 4)
    who = -1
    for i, p in enumerate(ptrs):
        if got == ptrb(p):
            who = i
    case = {'kind': 'body', 'seed': seed, 'slots': [list(s) for s in spots], 'bodies': bodies,
            'arena': bytes(o.arena).hex(), 'result': al, 'target': who}
    finish(o, case, recs, combats, ptrs)
    return case


def lure_case(o, rng):
    seed = o.fresh(rng)
    n = rng.randint(2, 7)
    recs, combats = blank(rng, n)
    for r in recs[1:]:
        r[0x1A8] = rng.choice([1 - (recs[0][0x1A8] & 1), recs[0][0x1A8]])
    recs[0][0x1A8] = rng.choice([0, 1])
    effects = [[0x5B] if rng.random() < 0.7 else []] + [[]] * (n - 1)
    ptrs = o.creatures(recs, combats, effects=effects)
    e = o.e
    slots = list(range(2, n + 1))
    rng.shuffle(slots)
    slots = slots[:rng.randint(1, len(slots))]
    for k, p in enumerate(ptrs, 1):
        e.wb(e.ds(POINTERS + 4 * k), ptrb(p))
    lure = rng.choice([None] + list(range(1, n)))
    e.wb(e.ds(0x8E23), ptrb(ptrs[lure]) if lure is not None else bytes(4))

    def builder(em):
        e.set_dsb(0x86D2, len(slots))
        for k, s_ in enumerate(slots, 1):
            e.wb(e.ds(0x86D0 + 3 * k), bytes([s_, 0, 0]))
        em.pop_ret(14)
    e.trap_ovr(LIST_BUILDER, builder)
    al = e.call(TARGET_LIST, [ptrs[0][0], ptrs[0][1], 0xFF])[0] & 0xFF
    order = [e.dsb(0x8DC8 + k) for k in range(1, al + 1)]
    case = {'kind': 'lure', 'seed': seed, 'effects': effects[0], 'slots': slots, 'lure': lure if lure is not None else -1,
            'result': al, 'order': order}
    finish(o, case, recs, combats, ptrs)
    return case


def recount(o, rp, iptrs, items_now):
    """The stat recalculation tpov_0151:2141 as far as the readying reads it: the readied pointers and the hands."""
    e = o.e
    eq, hands = readied_slots(o, items_now)
    for k in range(13):
        e.wb(rp + 0x165 + 4 * k, ptrb(iptrs[eq[k]] if eq[k] is not None else None))
    e.wb(rp + 0x199, [hands])


def equip_case(o, rng):
    seed = o.fresh(rng)
    recs, combats = blank(rng)
    r = recs[0]
    weapons = [t for t in range(128) if o.items[16 * t] == 0]
    shields = [t for t in range(128) if o.items[16 * t] == 1]
    items = []
    for _ in range(rng.randint(1, 6)):
        t = rng.choice(weapons + weapons + shields + [ARROW, BOLT])
        it = item_bytes(rng, t)
        it[0x3E] = rng.choice([0, 0, 0, 0x84])
        it[0x34] = rng.choice([0, 0, 1])
        it[0x36] = rng.choice([0, 0, 0, 0, 1])
        items.append(it)
    r[0x130] = rng.choice([0xFF, 0xFF, rng.randrange(256)])
    for k in (0x123, 0x125, 0x127):
        r[k] = rng.randrange(0, 8)
    r[0x120] = rng.randrange(16)
    ptrs = o.creatures(recs, combats, items=[items])
    e = o.e
    iptrs = o.item_ptrs
    rp = lin(ptrs[0])
    recount(o, rp, iptrs, items)
    adjacent = rng.choice([0, 0, 1, 2])
    pending = rng.choice([0, 1])
    e.set_dsb(0x8E28, pending)
    e.set_dsb(0x67E7, 5)

    def recalc(em):
        now = [bytearray(e.rb(lin(p), ITEM)) for p in iptrs]
        recount(o, rp, iptrs, now)
        em.pop_ret(4)
    e.trap_ovr(RECALC, recalc)
    e.trap_ovr(ATTACKS_LEFT, Emu.ret(4))

    def near(em):
        o.log.append(['adjacent', em.arg(0) & 0xFF])
        em.pop_ret(6, adjacent)
    e.trap_ovr(TARGET_LIST, near)

    def panel(em):
        o.log.append(['panel', e.dsb(0x8E28)])
        e.set_dsb(0x8E28, 0)
        em.pop_ret(4)
    e.trap_ovr(PANEL, panel)
    e.trap_ovr(HANDLER, o.handler_logged)
    e.call(EQUIP, [ptrs[0][0], ptrs[0][1]])
    case = {'kind': 'equip', 'seed': seed, 'items': [bytes(i).hex() for i in items], 'adjacent': adjacent,
            'pending': pending, 'itemsAfter': [masked(e.rb(lin(p), ITEM)).hex() for p in iptrs],
            'hands': e.rb(rp + 0x199)[0]}
    finish(o, case, recs, combats, ptrs)
    return case


def use_case(o, rng):
    seed = o.fresh(rng)
    recs, combats = blank(rng)
    r = recs[0]
    r[0x6B] = rng.choice([6, 6, rng.randrange(1, 8)])
    for k in range(7):
        r[0x111 + k] = rng.choice([0, 0, 0, rng.randrange(1, 15)])
        r[0x118 + k] = rng.choice([0, 0, 0, rng.randrange(1, 15)])
    r[0x117] = rng.choice([0, 9, 10, 12, r[0x117]])
    r[0x1A9] = rng.choice([0, 1])
    t = rng.choice([0x27, 0x28, 0x49, rng.randrange(128), rng.randrange(128)])
    it = item_bytes(rng, t)
    it[0x3D] = rng.choice([0, rng.randrange(1, 0x76), 0x80 | rng.randrange(1, 0x76)])
    it[0x3E] = rng.choice([0, 0x10, 0x84])
    it[0x3C] = rng.choice([0, 1, 2, 5])
    it[0x39] = rng.choice([0, 1, 1, 3])
    ptrs = o.creatures(recs, combats, items=[[it]])
    e = o.e
    ip = o.item_ptrs[0]
    context = rng.choice([5, 5, 1])
    e.set_dsb(0x67E7, context)
    spell = rng.randrange(1, 0x76)
    result = rng.choice([0, 1])

    def cast_now(em):
        o.log.append(['cast', em.arg(8) & 0xFF, em.arg(6) & 0xFF])
        e.wb(em.arg(2) * 16 + em.arg(0), [result])
        em.pop_ret(10)
    e.trap_ovr(CAST_NOW, cast_now)

    def pick(em):
        o.log.append(['scroll', em.arg(10) & 0xFF])
        em.pop_ret(12, spell)
    e.trap_ovr(SCROLL_PICK, pick)
    e.trap_ovr(CLEAR_MENU, Emu.ret(0))
    e.trap_ovr(VIEW_REDRAW, Emu.ret(0))
    e.trap_ovr(LOSE_ITEM, logged_static(o, 'lose', 8))
    e.trap_ovr(SCROLL_SPENT, logged_static(o, 'spent', 10, (0,)))
    e.trap_start(0, 0x575D, Emu.ret(12))
    e.trap_start(0, 0x5FF7, Emu.ret(0))
    res = e.alloc(2)
    e.call(USE, [ip[0], ip[1], res[0], res[1]])
    case = {'kind': 'use', 'seed': seed, 'item': bytes(it).hex(), 'context': context, 'spell': spell,
            'castResult': result, 'done': e.rb(lin(res))[0], 'itemAfter': masked(e.rb(lin(ip), ITEM)).hex()}
    finish(o, case, recs, combats, ptrs)
    return case


def logged_static(o, name, nbytes, args=(), ax=None):
    def f(em):
        o.log.append([name] + [em.arg(a) & 0xFF for a in args])
        em.pop_ret(nbytes, ax)
    return f


def ability_case(o, rng):
    """tpov_0145:16c0(which, creature) run whole on the current creature, the effect add tpov_0145:1235 and removal
    tpov_0145:00a6 trapped and logged, the stack below the call zeroed at entry (the Constitution sum's unset local)."""
    seed = o.fresh(rng)
    recs, combats = blank(rng)
    r = recs[0]
    for i in range(6):
        r[0x10 + 2 * i] = rng.choice([rng.randrange(3, 19), 18, 17, rng.randrange(3, 26)])
    r[0x1D] = rng.choice([0, 0, rng.randrange(1, 101)])
    r[0x6C] = rng.randrange(0, 8)
    for k in range(7):
        r[0x111 + k] = rng.choice([0, 0, rng.randrange(1, 20)])
        r[0x118 + k] = rng.choice([0, 0, 0, rng.randrange(1, 20)])
    if not any(r[0x111 + k] for k in range(7)):
        r[0x111 + rng.randrange(7)] = rng.randrange(1, 20)
    r[0xEF] = rng.choice([0, 0, rng.randrange(1, 15)])
    r[0x131] = rng.randrange(1, 120)
    r[0x70] = rng.randrange(1, 200)
    r[0x1B5] = rng.randrange(0, r[0x70] + 1)
    items = []
    for _ in range(rng.randint(0, 4)):
        it = item_bytes(rng, rng.randrange(128))
        it[0x3E] = 0x80 | rng.choice([2, 3, 5, 6, 8, 10, 12, 13, rng.randrange(128)])
        it[0x3D] = rng.choice([0, 1, 2, 3, 4, 5, 6, 7])
        it[0x34] = rng.choice([0, 1, 1])
        items.append(it)
    effects = [x for x in (0x26, 0x71, 0x0C, 0x44, 0x0E, 0x3E) if rng.random() < 0.2]
    ptrs = o.creatures(recs, combats, items=[items] if items else None)
    e = o.e
    # effect params (+3): poke a code into each node
    nodes = []
    if effects:
        h, nps = o.chain([bytes([x, 0, 0, rng.randrange(256)]) for x in effects], 9, 5)
        e.wb(lin(ptrs[0]) + 0xFB, ptrb(h))
        nodes = [e.rb(lin(p), 9).hex() for p in nps]
    which = rng.randrange(6)
    e.trap_ovr(ADD_EFFECT, logged_static(o, 'add', 12, (6,)))
    e.trap_ovr(ABILITY, o.zero_handler_stack)
    e.call(ABILITY, [ptrs[0][0], ptrs[0][1], which])
    e.trap_ovr(ABILITY, logged_static(o, 'ability', 6, (0,)))
    case = {'kind': 'ability', 'seed': seed, 'which': which, 'items': [bytes(i).hex() for i in items],
            'effects': nodes}
    finish(o, case, recs, combats, ptrs)
    return case


def effect_case(o, rng):
    """tpov_00a4:3908(removed, item, &creature): the add tpov_0145:1235 and removal tpov_0145:00a6 trapped and logged."""
    seed = o.fresh(rng)
    recs, combats = blank(rng)
    ptrs = o.creatures(recs, combats)
    e = o.e
    it = item_bytes(rng, rng.randrange(128))
    ip = e.alloc(ITEM)
    e.wb(lin(ip), it)
    pp = e.alloc(4)
    e.wb(lin(pp), ptrb(ptrs[0]))
    removed = rng.choice([0, 1])
    e.trap_ovr(ADD_EFFECT, logged_static(o, 'add', 12, (0, 2, 4, 6)))
    e.set_dsb(0x8DB8, 1)
    e.call(ITEM_EFFECT_ROUTINE, [pp[0], pp[1], ip[0], ip[1], removed])
    case = {'kind': 'effect', 'seed': seed, 'item': bytes(it).hex(), 'removed': removed, 'ds8db8': e.dsb(0x8DB8)}
    finish(o, case, recs, combats, ptrs)
    return case


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 300
    o = Oracle(gamedir)
    rng = random.Random(0x50AB)
    cases = []
    kinds = [('cast', cast_case), ('worth', worth_case), ('morale', morale_case), ('handler', handler_case),
             ('ready', ready_case), ('menu', menu_case), ('body', body_case), ('lure', lure_case),
             ('equip', equip_case), ('use', use_case), ('ability', ability_case),
             ('effect', effect_case)]
    for _, fn in kinds:
        for _ in range(count):
            cases.append(fn(o, rng))
    e = o.e
    tables = {'spells': e.rb(e.ds(SPELLS_DS), 16 * 128).hex(), 'gains': e.rb(e.ds(GAINS_DS), 7 * 128).hex()}
    with open(out, 'w') as f:
        json.dump({'tables': tables, 'cases': cases}, f, indent=0)
    for k, _ in kinds:
        cs = [c for c in cases if c['kind'] == k]
        print('%s: %d cases, %d result != 0, %d logged' % (k, len(cs), sum(1 for c in cs if c.get('result')),
                                                       sum(1 for c in cs if c['log'])))


if __name__ == '__main__':
    main()
