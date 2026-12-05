#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the View / Items screens and what they run (overlay unit tpov_00af) run by the
program itself (por_emu.py, unicorn) on made-up records and items, for GoldBox.Core's CotabItemsProgramTests
(docs/re/cotab-items.md).

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_items_oracle.py GAMEDIR OUT.json [N]

The creature is a made-up 0x1A6-byte record (the current creature DS:6520, the party list DS:6524 linked through
+0x189, the combat record through +0x18D, the item list through +0x14D with 0x3F-byte items linked through +0x2A);
the base item table DS:5D10 is the folder's ITEMS. Kinds (N cases each):
- view: tpov_00af:0b70 (the View screen) for DS:4FD3 = 1..6: its Heal / Cure tests :35f0 / :3655 and the second-class
  test tpov_00fe:13d1 run as they are; the effect search tpov_00ed:2345 answers from the case (logged); the menu
  routine tpov_0104:03d8 is trapped: its line is logged and it answers Escape. The page (:0081) only sets DS:4B0C (the creature
  its tests read) and the display routines return at once.
- items: tpov_00af:1583 (the Items screen), the same way: the list menu tpov_0104:0e9f logs its line and answers
  Escape; the item names tpov_00ed:0466, the redraw and the recalculation tpov_00ed:0c20 return at once.
- use: tpov_00af:2478 (item use) in a fight (DS:4FD3 = 5): the scroll test tpov_00c2:63b2, the first-class routines
  tpov_00fe:12aa / :1306, the dice, the end of actions tpov_00ed:27e4 and the scroll's spell removal tpov_00c2:63ff
  run as they are; the spell list tpov_00af:347c (the scroll's spell, scripted), the cast tpov_00c2:12e1 (logged,
  scripted done), the messages tpov_00ed:1788 and the item removal tpov_00ed:159c (logged) trapped.
- handler: tpov_00af:1b04(readied, item), the item handler: the effect handler tpov_00e3:00c7, tpov_00e3:18d9, the
  thief skills tpov_00fe:0aea, the damage tpov_00e3:1fba and the effect removal tpov_00e3:010a trapped and logged;
  tpov_00fe:13d1, the spell table DS:37DC and the slot rows DS:44AB read as they are.
- thief: tpov_00fe:0aea(creature), the thief skills, called directly on a record with up to three items; the routine's
  bonus local [bp-2], which it reads without setting (only special 0xB's skills 1 and 2 write it), is set by the
  oracle at the routine's entry to the case's "local". tpov_00fe:13d1 runs.
- thiefsite: the item handler tpov_00af:1b04 on an item of kind 2 or 11 with tpov_00e3:18d9 and tpov_00fe:0aea run as
  they are, called at the case's stack depth ("sp"): "local" is what 0aea's [bp-2] holds at its entry, "writer" the
  instruction that last wrote that stack byte during the call (null: none, the byte is the emulator's stack fill
  0xEE) and "handlerBp" the handler's frame pointer. "skills" are +0xEA..+0xF1 after, "dex" +0x17 after.
- handlerfull: the item handler tpov_00af:1b04 with the ability recalculation tpov_00e3:18d9 and the thief skills run as
  they are (0aea's local set to 0), on a record with abilities, hit points and one to three items; the effect handler
  tpov_00e3:00c7, the damage and the effect removal trapped as in the handler kind; GetMem from the oracle's heap
  ("effectsAfter": the effect list after, 18d9 adds 0x3E at Constitution 20 and above).
- heal / cure: tpov_00af:36d7 / :37ec (the paladin's Heal and Cure): the member pick tpov_00ed:2e23 (scripted: a
  member or none), the heal tpov_00e3:23d5 (logged, scripted result), the effect search (from the case), the effect
  adder tpov_00e3:13f0 and remover tpov_00e3:010a (logged), the yes/no question tpov_0104:11e4 (scripted).
  Their screen calls go to the case's 'display' list in order (s116): the redraw tpov_00ed:2a29, the pick's prompt,
  flag and start member, the row-24 line tpov_00ed:172c (text), the panel line tpov_00ed:1788 (member, text, row,
  pause), the yes/no's text and colours, the clear tpov_00ed:186f and the page :0081.
Records are given and compared as sparse [offset, byte] lists. Out: the logs, the record and item bytes changed, the
cells the routines write.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from unicorn import UC_HOOK_CODE, UC_HOOK_MEM_WRITE  # noqa: E402
from unicorn.x86_const import UC_X86_REG_BP, UC_X86_REG_CS, UC_X86_REG_DX, UC_X86_REG_IP, UC_X86_REG_SP, UC_X86_REG_SS  # noqa: E402
from por_emu import Emu, STACKSEG  # noqa: E402

REC, COMBAT, ITEM = 0x1A6, 0x40, 0x3F
CURRENT, HEAD, MODE, BASE_ITEMS, ZONE, SEED = 0x6520, 0x6524, 0x4FD3, 0x5D10, 0x4FB2, 0x47F0
POINTERS = set(range(0x14D, 0x151)) | set(range(0x189, 0x191)) | set(range(0xF2, 0xF6))
ITEM_POINTERS = set(range(0x2A, 0x2E))


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else b'\0\0\0\0'


def sparse(b, skip=()):
    return [[i, v] for i, v in enumerate(b) if v and i not in skip]


def diff(before, after, skip=()):
    return [[i, after[i]] for i in range(len(before)) if before[i] != after[i] and i not in skip]


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        with open(find(gamedir, 'ITEMS'), 'rb') as f:
            self.items = f.read()[2:2 + 16 * 128]
        self.e = e = Emu(exe, ovr)
        e.wb(e.ds(BASE_ITEMS), self.items)
        self.scrolls = [t for t in range(128) if 11 <= self.items[16 * t] <= 13]
        self.log = []
        self.disp = []
        self.st = {}
        self.ptrs = []
        self.item_ptrs = []
        self.zone = None

    def ovr(self, unit, off):
        return self.e.stubs[unit][0] + off

    def trap(self, unit, off, fn):
        self.e.trap_ovr(self.ovr(unit, off), fn)

    def quiet(self, unit, off, nbytes, ax=None):
        self.trap(unit, off, Emu.ret(nbytes, ax))

    def logged(self, unit, off, name, nbytes, args=(), ax=None):
        def f(em):
            self.log.append([name] + [em.arg(a) & 0xFF for a in args])
            em.pop_ret(nbytes, self.st.get(name, ax))
        self.trap(unit, off, f)

    def pstr(self, seg, off):
        n = self.e.rb(seg * 16 + off)[0]
        return bytes(self.e.rb(seg * 16 + off + 1, n)).decode('latin-1')

    def index(self, seg, off):
        return self.ptrs.index((seg, off)) if (seg, off) in self.ptrs else -1

    def item_index(self, seg, off):
        return self.item_ptrs.index((seg, off)) if (seg, off) in self.item_ptrs else -1

    def has_effect(self, em):
        # tpov_00ed:2345(out far, id, creature far): Ghidra's (param_1 = out, id, creature)
        eid = em.arg(4) & 0xFF
        who = self.index(em.arg(8), em.arg(6))
        self.log.append(['has', who, eid])
        em.pop_ret(10, 1 if eid in self.st['effects'].get(who, ()) else 0)

    def build(self, records, items, mode):
        """records: bytearrays (0 = the current creature); items: the current creature's items (bytearrays)."""
        e = self.e
        e.reset_heap()
        self.log = []
        self.disp = []
        self.zone = e.alloc(0x400)
        e.set_dsptr(ZONE, self.zone)
        self.ptrs = [e.alloc(REC) for _ in records]
        self.combats = [e.alloc(COMBAT) for _ in records]
        self.item_ptrs = [e.alloc(ITEM) for _ in items]
        for i, (p, r) in enumerate(zip(self.ptrs, records)):
            r = bytearray(r)
            r[0x189:0x18D] = ptrb(self.ptrs[i + 1] if i + 1 < len(self.ptrs) else None)
            r[0x18D:0x191] = ptrb(self.combats[i])
            r[0xF2:0xF6] = b'\0\0\0\0'
            r[0x14D:0x151] = ptrb(self.item_ptrs[0] if i == 0 and items else None)
            e.wb(lin(p), r)
        for i, (p, it) in enumerate(zip(self.item_ptrs, items)):
            it = bytearray(it)
            it[0x2A:0x2E] = ptrb(self.item_ptrs[i + 1] if i + 1 < len(self.item_ptrs) else None)
            e.wb(lin(p), it)
        e.set_dsptr(CURRENT, self.ptrs[0])
        e.set_dsptr(HEAD, self.ptrs[0])
        e.set_dsb(MODE, mode)

    def record(self, i):
        return self.e.rb(lin(self.ptrs[i]), REC)

    def item(self, i):
        return self.e.rb(lin(self.item_ptrs[i]), ITEM)

    def combat(self, i):
        return self.e.rb(lin(self.combats[i]), COMBAT)

    def items_after(self):
        """The current creature's item list after: the indexes in list order."""
        out = []
        seg, off = self.ptrs[0][0], 0
        o, s = struct.unpack('<HH', self.e.rb(lin(self.ptrs[0]) + 0x14D, 4))
        while (s, o) != (0, 0) and len(out) < 40:
            out.append(self.item_index(s, o))
            o, s = struct.unpack('<HH', self.e.rb(s * 16 + o + 0x2A, 4))
        return out


def creature(rng, current=True):
    r = bytearray(REC)
    r[0] = rng.randrange(1, 15)
    r[1:1 + r[0]] = b'N' * r[0]
    r[0x74] = rng.choice([7, 7, 7, rng.randrange(8)])
    r[0x75] = rng.choice([3, 3, rng.randrange(12)])
    for k in range(8):
        r[0x109 + k] = rng.choice([0, 0, 0, rng.randrange(1, 13), rng.randrange(256)])
        r[0x111 + k] = rng.choice([0, 0, 0, 0, rng.randrange(1, 13), rng.randrange(256)])
    r[0xE6] = rng.choice([0, rng.randrange(1, 13), rng.randrange(256)])
    r[0x195] = rng.choice([0, 0, 0, 1, 4, rng.randrange(256)])
    r[0x196] = rng.choice([1, 1, 0])
    r[0xF7] = rng.choice([0, 0, 0x80, rng.randrange(256)])
    r[0x191] = rng.choice([0, 0, 1, 2, rng.randrange(256)])
    r[0x198] = rng.choice([0, 0, 1])
    r[0x11B] = rng.randrange(9)
    for k in range(7):
        if rng.random() < 0.15:
            w = rng.choice([1, rng.randrange(65536)])
            r[0xFB + 2 * k:0xFD + 2 * k] = struct.pack('<H', w)
    if rng.random() < 0.6:
        for k in range(84):
            if rng.random() < 0.05:
                r[0x1E + k] = rng.randrange(1, 0x65)
    r[0x78] = rng.randrange(256)
    r[0x1A4] = rng.randrange(256)
    return r


def random_item(rng, o, scroll=None):
    it = bytearray(ITEM)
    if scroll is None:
        scroll = rng.random() < 0.3
    it[0x2E] = rng.choice(o.scrolls) if scroll and o.scrolls else rng.randrange(128)
    it[0x30] = rng.choice([0xD2, 0xD3, 0xD4, rng.randrange(256)])
    it[0x34] = rng.choice([0, 1, 1])
    it[0x39] = rng.choice([0, 1, 1, 2, 5])
    it[0x3C] = rng.choice([0, 0, 1, 2, rng.randrange(256)])
    # the power (low 7 bits) stays within the 100-entry spell table, as the shipped items' (past it the program
    # reads the bytes after the table)
    it[0x3D] = rng.choice([0, rng.randrange(1, 0x65), 0x80 | rng.randrange(0, 0x65)])
    it[0x3E] = rng.choice([0, 0, rng.randrange(1, 16), 0x80 | rng.randrange(16), rng.randrange(256)])
    if scroll:
        for k in (0x3C, 0x3D, 0x3E):
            it[k] = rng.choice([0, rng.randrange(1, 0x65), 0x80 | rng.randrange(1, 0x65)])
    return it


def case_of(kind, recs, items, mode, **kw):
    c = {'kind': kind, 'mode': mode, 'records': [sparse(r, POINTERS) for r in recs],
         'items': [sparse(it, ITEM_POINTERS) for it in items]}
    c.update(kw)
    return c


def results(o, case, recs, items):
    case['recordsAfter'] = {str(i): diff(recs[i], o.record(i), POINTERS) for i in range(len(recs))
                            if diff(recs[i], o.record(i), POINTERS)}
    case['itemsAfter'] = {str(i): diff(items[i], o.item(i), ITEM_POINTERS) for i in range(len(items))
                          if diff(items[i], o.item(i), ITEM_POINTERS)}
    case['list'] = o.items_after()
    case['log'] = o.log


# ---- view / items ---------------------------------------------------------------------------------------------------

def screens_traps(o):
    e = o.e

    def menu(em):
        # tpov_0104:03d8: the line at arg 14..16 (Pascal string)
        sg, off = em.arg(16), em.arg(14)
        line = em.rb(sg * 16 + off + 1, em.rb(sg * 16 + off)[0]).decode('latin-1')
        o.log.append(['menu', line])
        em.wb(em.arg(2) * 16 + em.arg(0), [0])
        em.pop_ret(22, 0)
    o.trap(0x104, 0x03D8, menu)

    def list_menu(em):
        # tpov_0104:0e9f: 40 bytes of arguments, the line at arg 32..34
        sg, off = em.arg(34), em.arg(32)
        line = em.rb(sg * 16 + off + 1, em.rb(sg * 16 + off)[0]).decode('latin-1')
        o.log.append(['list', line])
        em.pop_ret(40, 0)
    o.trap(0x104, 0x0E9F, list_menu)
    o.trap(0xED, 0x2345, o.has_effect)


def view_case(o, rng, kind):
    recs = [creature(rng)]
    items = [random_item(rng, o) for _ in range(rng.choice([0, 0, 1, 2, 3]))]
    recs[0][0x14C] = rng.choice([len(items), len(items), 0, rng.randrange(1, 20)])
    if kind == 'items':
        if not items and rng.random() < 0.8:
            items = [random_item(rng, o) for _ in range(rng.randint(1, 4))]
        recs[0][0x14C] = rng.choice([len(items), len(items), rng.randrange(1, 20)]) if items else 0
        # (a count above 0 with no list loops for ever, as PoR's page: original-bugs.md "Items page endless loop")
    mode = rng.choice([1, 2, 3, 4, 5, 5, 6, 0])
    o.st = {'effects': {0: set(x for x in (0x8C, 0x8D) if rng.random() < 0.3)}}
    zone_word = rng.choice([0, 0, 0, 1, 0x100])
    o.build(recs, items, mode)
    e = o.e
    e.wb(lin(o.zone) + 0x1CA, struct.pack('<H', zone_word))
    e.wb(lin(o.combats[0]) + 2, [rng.choice([0, 1])])
    combat2 = e.rb(lin(o.combats[0]) + 2)[0]
    done = e.alloc(2)
    e.call(o.ovr(0xAF, 0x0B70 if kind == 'view' else 0x1583), [done[0], done[1]])
    case = case_of(kind, recs, items, mode, effects=sorted(o.st['effects'][0]), zone=zone_word, combat2=combat2)
    results(o, case, recs, items)
    return case


def install_screen_quiet(o):
    e = o.e
    def redraw(em):
        o.disp.append(['redraw'])
        em.pop_ret(0)
    o.trap(0xED, 0x2A29, redraw)
    for unit, off, n in ((0x121, 0x0130, 0), (0x121, 0x00F2, 0), (0xED, 0x0466, 16),
                         (0xED, 0x18A2, 10), (0xED, 0x0C20, 4)):
        o.quiet(unit, off, n)

    def page(em):
        # tpov_00af:0081, the page: its one store beyond the display, DS:4B0C = the current creature
        em.set_dsptr(0x4B0C, em.dsptr(CURRENT))
        o.disp.append(['page'])
        em.pop_ret(0)
    o.trap(0xAF, 0x0081, page)


# ---- item use -------------------------------------------------------------------------------------------------------

def use_traps(o):
    def scroll_spell(em):
        o.log.append(['scrollSpell'])
        em.pop_ret(12, o.st['scrollSpell'])
    o.e.trap_ovr(o.ovr(0xAF, 0x347C), scroll_spell)

    def cast(em):
        # tpov_00c2:12e1(spell, ai, 0, done far): Ghidra (done, 0, ai, spell)
        done_seg, done_off = em.arg(2), em.arg(0)
        o.log.append(['cast', em.arg(8) & 0xFF, em.arg(6) & 0xFF, em.arg(4) & 0xFF])
        em.wb(done_seg * 16 + done_off, [o.st['castDone']])
        em.pop_ret(10)
    o.trap(0xC2, 0x12E1, cast)

    def message(em):
        # tpov_00ed:1788(creature far, text far, row, pause): Ghidra (pause, row, text, creature)
        o.log.append(['msg', em.arg(0) & 0xFF])
        o.disp.append(['panel', o.index(em.arg(10), em.arg(8)), o.pstr(em.arg(6), em.arg(4)), em.arg(2) & 0xFF,
                       em.arg(0) & 0xFF])
        em.pop_ret(12)
    o.trap(0xED, 0x1788, message)

    def removed(em):
        # tpov_00ed:159c: Ghidra (item far, creature far), the item at arg 0..2
        o.log.append(['removeItem', o.item_index(em.arg(2), em.arg(0))])
        em.pop_ret(8)
    o.trap(0xED, 0x159C, removed)
    for unit, off, n in ((0xED, 0x0466, 16), (0xED, 0x186F, 0), (0xED, 0x2DC0, 0)):
        o.quiet(unit, off, n)
    o.e.trap_start(0, 0x5029, Emu.ret(12))
    o.e.trap_start(0, 0x57F9, Emu.ret(0))


def use_case(o, rng):
    recs = [creature(rng)]
    if rng.random() < 0.5:  # a non-caster, sometimes a high thief
        for k in range(8):
            recs[0][0x109 + k] = 0
            recs[0][0x111 + k] = 0
        recs[0][0x109 + rng.choice([1, 2, 3, 4, 6, 6])] = rng.randrange(1, 15)
        if rng.random() < 0.3:
            recs[0][0x111 + rng.choice([0, 1, 5, 6])] = rng.randrange(1, 15)
        if rng.random() < 0.4:  # a thief of level 10 and up: the scroll roll
            recs[0][0x74] = 7
            recs[0][0x10F] = rng.randrange(10, 20)
    items = [random_item(rng, o) for _ in range(rng.randrange(1, 4))]
    which = rng.randrange(len(items))
    items[which] = random_item(rng, o, scroll=rng.random() < 0.5)
    recs[0][0x14C] = len(items)
    o.st = {'scrollSpell': rng.choice([0, rng.randrange(1, 0x65)]), 'castDone': rng.choice([0, 1]), 'effects': {}}
    if rng.random() < 0.6:
        it = items[which]
        if it[0x2E] in o.scrolls:
            o.st['scrollSpell'] = rng.choice([it[0x3C] & 0x7F, it[0x3D] & 0x7F, it[0x3E] & 0x7F, o.st['scrollSpell']])
    o.build(recs, items, 5)
    e = o.e
    seed = rng.randrange(2 ** 32)
    e.set_dsw(SEED, seed & 0xFFFF)
    e.set_dsw(SEED + 2, seed >> 16)
    combat = bytes(rng.choice([0, 1, rng.randrange(256)]) for _ in range(0x16))
    e.wb(lin(o.combats[0]), combat)
    done = e.alloc(2)
    e.wb(lin(done), [0])
    e.call(o.ovr(0xAF, 0x2478), [o.item_ptrs[which][0], o.item_ptrs[which][1], done[0], done[1]])
    case = case_of('use', recs, items, 5, which=which, scrollSpell=o.st['scrollSpell'], castDone=o.st['castDone'],
                   seed=seed, combat=combat.hex())
    case['done'] = e.rb(lin(done))[0]
    case['seedAfter'] = e.dsw(SEED) | e.dsw(SEED + 2) << 16
    case['combatAfter'] = o.combat(0)[:0x16].hex()
    results(o, case, recs, items)
    return case


# ---- the item handler ----------------------------------------------------------------------------------------------

def handler_traps(o):
    def call(em):
        # tpov_00e3:00c7: Ghidra (removed, item far, creature far, kind)
        o.log.append(['handler', em.arg(10) & 0xFF, em.arg(0) & 0xFF])
        em.pop_ret(12)
    o.trap(0xE3, 0x00C7, call)
    o.logged(0xE3, 0x18D9, 'recalc', 6, args=(0,))
    o.logged(0xFE, 0x0AEA, 'thief', 4)
    o.logged(0xE3, 0x1FBA, 'damage', 10, args=(4,))
    o.logged(0xE3, 0x010A, 'remove', 10, args=(4,))
    o.quiet(0xED, 0x2DC0, 0)


def handler_case(o, rng):
    recs = [creature(rng)]
    r = recs[0]
    for k in range(5):
        r[0x137 + k] = rng.choice([0, 1, 2, 3, rng.randrange(256)])
    if rng.random() < 0.5:
        r[0x10E] = rng.choice([1, 2, 5, 9, 12, rng.randrange(256)])
        r[0x116] = rng.choice([0, 0, rng.randrange(1, 13)])
    for k in range(84):
        r[0x1E + k] = 0
        if rng.random() < 0.25:
            r[0x1E + k] = rng.choice([rng.randrange(1, 0x65), rng.randrange(1, 0x65), 0x80 | rng.randrange(1, 0x65)])
            # pending 0x89 / 0xAA read entries past the table whose class byte is 2: the program counts them at
            # levels 20 / 3, the first writing into its own stack frame (original-bugs.md); not run here
            if r[0x1E + k] in (0x89, 0xAA):
                r[0x1E + k] = 0x88
    it = random_item(rng, o, scroll=False)
    it[0x3E] = rng.choice([0x80] + [0x81] * 6 + [0x82, 0x83, 0x84, 0x84, 0x85, 0x86, 0x87, 0x88, 0x89, 0x8A, 0x8B, 0x8C,
                           0x8D, 0x8E, 0x8F, rng.randrange(256)])
    if it[0x3E] & 0x7F == 8:
        it[0x3D] = rng.choice([0, 1, 2, 3, 4, 5, 6, rng.randrange(256)])
    readied = rng.choice([0, 1])
    mode = rng.choice([1, 5])
    o.st = {'effects': {}}
    o.build(recs, [it], mode)
    e = o.e
    for cell in (0x759C, 0x6FB8, 0x6FAF):
        e.set_dsb(cell, 0)
    e.call(o.ovr(0xAF, 0x1B04), [o.item_ptrs[0][0], o.item_ptrs[0][1], readied])
    case = case_of('handler', recs, [it], mode, readied=readied)
    case['cells'] = [e.dsb(0x759C), e.dsb(0x6FB8), e.dsb(0x6FAF)]
    results(o, case, recs, [it])
    return case


# ---- the thief skills ------------------------------------------------------------------------------------------------

class ThiefOracle(Oracle):
    """A second program image: 18d9 and 0aea run (the handler kind's oracle traps them)."""

    def __init__(self, gamedir):
        super().__init__(gamedir)
        self.trap(0xE3, 0x00C7, lambda em: (self.log.append(['handler', em.arg(10) & 0xFF, em.arg(0) & 0xFF]), em.pop_ret(12)))
        self.logged(0xE3, 0x1FBA, 'damage', 10, args=(4,))
        self.logged(0xE3, 0x010A, 'remove', 10, args=(4,))
        self.quiet(0xED, 0x2DC0, 0)
        e = self.e

        def getmem(em):  # System.GetMem from the oracle's heap (18d9 adds effect 0x3E at Constitution 20 and above)
            p = e.alloc(em.arg(0))
            em.pop_ret(2, p[1])
            em.uc.reg_write(UC_X86_REG_DX, p[0])
        e.trap_start(0, 0x91AF, getmem)
        self.last = {}
        self.seen = None
        self.poke = None
        self.inv = {v: k for k, v in e.unitseg.items()}

        def on_write(uc, _access, addr, size, _value, _ud):
            w = (uc.reg_read(UC_X86_REG_CS), uc.reg_read(UC_X86_REG_IP))
            for k in range(size):
                self.last[addr + k] = w
        e.uc.hook_add(UC_HOOK_MEM_WRITE, on_write, begin=STACKSEG * 16 + 0xF000, end=STACKSEG * 16 + 0xFFFF)
        entry = e.unit_linear(self.ovr(0xFE, 0x0AEA))[0]

        def on_entry(uc, _addr, _size, _ud):
            # at the entry SP points at the far return address: after PUSH BP / MOV BP,SP the local [bp-2] is SP - 4
            slot = uc.reg_read(UC_X86_REG_SS) * 16 + uc.reg_read(UC_X86_REG_SP) - 4
            if self.poke is not None:
                e.wb(slot, [self.poke])
                return
            w = self.last.get(slot)
            self.seen = {'local': e.rb(slot)[0], 'handlerBp': uc.reg_read(UC_X86_REG_BP),
                         'writer': None if w is None else ['%04x' % self.inv.get(w[0], w[0]), w[1]]}
        e.uc.hook_add(UC_HOOK_CODE, on_entry, begin=entry, end=entry)


def thief_creature(rng):
    r = creature(rng)
    r[0x74] = rng.randrange(8)
    r[0x17] = rng.choice([rng.randrange(3, 26), rng.randrange(3, 26), rng.randrange(0, 26)])
    r[0x10F] = rng.choice([0, rng.randrange(1, 13), rng.randrange(1, 13), rng.randrange(1, 13), rng.randrange(13, 40)])
    r[0x117] = rng.choice([0, 0, rng.randrange(1, 13)])
    for k in range(8):
        r[0xEA + k] = rng.randrange(256)
    return r


def thief_case(o, rng):
    recs = [thief_creature(rng)]
    items = []
    for _ in range(rng.choice([0, 1, 1, 2, 3])):
        it = random_item(rng, o, scroll=False)
        it[0x3E] = rng.choice([0x8B, 0x8B, 0x82, 0x82, 0x0B, 0x02, 0x81, 0x80, rng.randrange(256)])
        items.append(it)
    o.st = {'effects': {}}
    o.build(recs, items, rng.choice([1, 5]))
    o.poke = rng.choice([0, 0, 5, 7, 0xE4, 0xEE, rng.randrange(256)])
    o.e.call(o.ovr(0xFE, 0x0AEA), [o.ptrs[0][0], o.ptrs[0][1]])
    case = case_of('thief', recs, items, o.e.dsb(MODE), local=o.poke)
    results(o, case, recs, items)
    return case


def thiefsite_case(o, rng):
    recs = [thief_creature(rng)]
    it = random_item(rng, o, scroll=False)
    it[0x3E] = rng.choice([0x82, 0x8B])
    it[0x34] = 1
    readied = rng.choice([0, 1])
    o.st = {'effects': {}}
    o.build(recs, [it], rng.choice([1, 5]))
    e = o.e
    for cell in (0x759C, 0x6FB8, 0x6FAF):
        e.set_dsb(cell, 0)
    o.poke, o.seen = None, None
    o.last.clear()
    sp = 0xFFF0 - 2 * rng.randrange(0, 200)
    e.call(o.ovr(0xAF, 0x1B04), [o.item_ptrs[0][0], o.item_ptrs[0][1], readied], sp=sp)
    after = o.record(0)
    case = case_of('thiefsite', recs, [it], e.dsb(MODE), readied=readied, sp=sp, dex=after[0x17],
                   skills=list(after[0xEA:0xF2]))
    case.update(o.seen)
    case['log'] = []
    return case


def handlerfull_case(o, rng):
    r = thief_creature(rng)
    for i in range(6):
        v = rng.choice([3, 8, 12, 15, 16, 17, 18, 18, 19, 20, 21, 22, 24, 25])
        r[0x10 + 2 * i] = v
        r[0x11 + 2 * i] = v if rng.random() < 0.7 else rng.randrange(3, 26)
    r[0x17] = r[0x16]
    r[0x1D] = rng.choice([0, 0, 50, 99, 100])
    r[0x1C] = r[0x1D] if rng.random() < 0.7 else rng.choice([0, 30, 100])
    for k in range(8):
        r[0x109 + k] = rng.choice([0, 0, rng.randrange(1, 16)])
        r[0x111 + k] = rng.choice([0, 0, 0, rng.randrange(1, 14)])
    # 18d9's Constitution branch divides by the number of classes whose level is above the level at the class change
    # (+0xE6): with none the program stops with a run-time error, so every case has one
    r[0xE6] = rng.choice([0, 0, 0, rng.randrange(1, 10)])
    if not any(v > r[0xE6] for v in r[0x109:0x111]):
        r[0x109 + rng.randrange(8)] = r[0xE6] + rng.randrange(1, 6)
    r[0x78] = rng.randrange(4, 80)
    r[0x12C] = rng.randrange(0, r[0x78] + 1)
    r[0x1A4] = rng.randrange(1, r[0x78] + 1)
    for k in range(5):
        r[0x137 + k] = rng.choice([0, 1, 2, 3])
    for k in range(84):
        r[0x1E + k] = rng.choice([0] * 6 + [rng.randrange(1, 0x65)])
    items = []
    for _ in range(rng.choice([1, 1, 2, 3])):
        it = random_item(rng, o, scroll=False)
        it[0x3E] = rng.choice([0x81, 0x82, 0x85, 0x86, 0x88, 0x8A, 0x8B, 0x8C, 0x8D, 0x80, 0x05])
        it[0x3D] = rng.choice([0, 1, 2, 3, 4, 5, 6, 7])
        items.append(it)
    readied = rng.choice([0, 1])
    o.st = {'effects': {}}
    o.build([r], items, rng.choice([1, 5]))
    e = o.e
    for cell in (0x759C, 0x6FB8, 0x6FAF):
        e.set_dsb(cell, 0)
    o.poke = 0
    e.call(o.ovr(0xAF, 0x1B04), [o.item_ptrs[0][0], o.item_ptrs[0][1], readied])
    case = case_of('handlerfull', [r], items, e.dsb(MODE), readied=readied)
    case['cells'] = [e.dsb(0x759C), e.dsb(0x6FB8), e.dsb(0x6FAF)]
    results(o, case, [r], items)
    case['effectsAfter'] = []  # the effect list after: [id, minutes (2 bytes), param, flag] per node
    off, seg = struct.unpack('<HH', e.rb(lin(o.ptrs[0]) + 0xF2, 4))
    while (off, seg) != (0, 0):
        node = e.rb(seg * 16 + off, 9)
        case['effectsAfter'].append(list(node[:5]))
        off, seg = struct.unpack('<HH', node[5:9])
    return case


# ---- Heal / Cure ----------------------------------------------------------------------------------------------------

def ability_traps(o):
    def pick(em):
        # tpov_00ed:2e23(prompt far, 1, out far): the out pointer pushed last
        t = o.st['pick']
        out = em.arg(2) * 16 + em.arg(0)
        start = struct.unpack('<HH', bytes(em.rb(out, 4)))
        o.disp.append(['pick', o.pstr(em.arg(8), em.arg(6)), em.arg(4) & 0xFF, o.index(start[1], start[0])])
        em.wb(out, ptrb(o.ptrs[t] if t >= 0 else None))
        o.log.append(['pick'])
        em.pop_ret(10)
    o.trap(0xED, 0x2E23, pick)

    def heal(em):
        # tpov_00e3:23d5(target far, amount, 0): Ghidra (0, amount, target)
        o.log.append(['heal', o.index(em.arg(6), em.arg(4)), em.arg(2) & 0xFF, em.arg(0) & 0xFF])
        em.pop_ret(8, o.st['healed'])
    o.trap(0xE3, 0x23D5, heal)

    def add(em):
        # tpov_00e3:13f0(creature far, id, minutes, param, flag): Ghidra (flag, param, minutes, id, creature)
        o.log.append(['add', o.index(em.arg(10), em.arg(8)), em.arg(6) & 0xFF, em.arg(4), em.arg(2) & 0xFF,
                      em.arg(0) & 0xFF])
        em.pop_ret(12)
    o.trap(0xE3, 0x13F0, add)

    def remove(em):
        # tpov_00e3:010a(creature far, id, 0L): Ghidra (0L, id, creature)
        o.log.append(['remove', o.index(em.arg(8), em.arg(6)), em.arg(4) & 0xFF])
        em.pop_ret(10)
    o.trap(0xE3, 0x010A, remove)

    def yes_no(em):
        # tpov_0104:11e4(text far, a, b, c): Ghidra (c, b, a, text)
        o.log.append(['ask'])
        o.disp.append(['ask', o.pstr(em.arg(8), em.arg(6)), em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0) & 0xFF])
        em.pop_ret(10, o.st['answer'])
    o.trap(0x104, 0x11E4, yes_no)

    def row24(em):
        # tpov_00ed:172c(text far): row 24 in colour 10, the game-speed pause, row 24 cleared
        o.disp.append(['row24', o.pstr(em.arg(2), em.arg(0))])
        em.pop_ret(4)
    o.trap(0xED, 0x172C, row24)

    def clear(em):
        o.disp.append(['clear'])
        em.pop_ret(0)
    o.trap(0xED, 0x186F, clear)


def ability_case(o, rng, kind):
    n = rng.randint(1, 6)
    recs = [creature(rng) for _ in range(n)]
    recs[0][0x10C] = rng.choice([0, rng.randrange(1, 16), rng.randrange(256)])
    recs[0][0x114] = rng.choice([0, rng.randrange(1, 16), rng.randrange(256)])
    pick = rng.choice([-1] + list(range(n)) * 3)
    effects = {}
    for i in range(n):
        s = set()
        for d in (0x1F, 0x22, 0x2B, 0x2C, 0x32, 0x39, 0x8C, 0x8D, 0x10):
            if rng.random() < 0.08:
                s.add(d)
        effects[i] = s
    o.st = {'pick': pick, 'healed': rng.choice([0, 1]), 'answer': rng.choice([ord('Y'), ord('N')]),
            'effects': effects}
    o.build(recs, [], 1)
    o.e.set_dsb(0x6FB6, 0)
    o.e.call(o.ovr(0xAF, 0x36D7 if kind == 'heal' else 0x37EC), [o.ptrs[0][0], o.ptrs[0][1]])
    case = case_of(kind, recs, [], 1, pick=pick, healed=o.st['healed'], answer=o.st['answer'],
                   effects={str(i): sorted(s) for i, s in effects.items()})
    case['cell6fb6'] = o.e.dsb(0x6FB6)
    case['display'] = o.disp
    results(o, case, recs, [])
    return case


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 300
    o = Oracle(gamedir)
    screens_traps(o)
    install_screen_quiet(o)
    use_traps(o)
    handler_traps(o)
    ability_traps(o)
    rng = random.Random(0xA11E5)
    cases = []
    for _ in range(count):
        cases.append(handler_case(o, rng))
    for _ in range(count):
        cases.append(use_case(o, rng))
    for kind in ('heal', 'cure'):
        for _ in range(count):
            cases.append(ability_case(o, rng, kind))
    for kind in ('view', 'items'):
        for _ in range(count):
            cases.append(view_case(o, rng, kind))
    ot = ThiefOracle(gamedir)  # after the others, so their cases stay as they were
    for _ in range(count * 2):
        cases.append(thief_case(ot, rng))
    for _ in range(count):
        cases.append(thiefsite_case(ot, rng))
    for _ in range(count * 2):
        cases.append(handlerfull_case(ot, rng))
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, separators=(',', ':'))
    for k in ('handler', 'use', 'heal', 'cure', 'view', 'items', 'thief', 'thiefsite', 'handlerfull'):
        cs = [c for c in cases if c['kind'] == k]
        print('%s: %d cases, %d with a log' % (k, len(cs), sum(1 for c in cs if c['log'])))


if __name__ == '__main__':
    main()
