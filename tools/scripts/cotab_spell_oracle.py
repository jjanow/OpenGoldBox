#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the spells run by the program itself (por_emu.py, unicorn) on made-up creatures, for
GoldBox.Core's CotabSpellProgramTests (docs/re/cotab-spells.md).

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_spell_oracle.py GAMEDIR OUT.json [N]

N scales the number of cases per kind (default 1). Every case has made-up 0x1A6-byte records in the creature list
(DS:6524, links +0x189, combat records +0x18D), their effects (+0xF2, 9-byte nodes) and items (+0x14D, 0x3F bytes);
DS:6520 is the current character, RandSeed (DS:47F0) random. Kinds:
- level: tpov_00ed:286f (casting level), tpov_00c2:0de5 (range) and :0e92 (duration) for one spell, DS:757D (an item
  in use) 0 / 1.
- cancast: tpov_00c2:001e(spell, creature), DS:4FD3 5 or not.
- list: tpov_00c2:0a74(0), the Cast list: DS:4BB4 (ids) and DS:4B60 (counts) after; the row texts and nodes are the
  program's (GetMem served from the emulator's arena).
- remove: tpov_00ed:1520(spell, creature).
- abil: tpov_00e3:18d9(ability, creature), the ability recalculation, for abilities 0..5 with readied special items
  and the effects it reads (Constitution reads the class table DS:3EBB).
- routine: (mods: the attack roll's modifier cells, party / monster, in the VM memory DS:4FB6 + 0x6E2 / 0x6E0) the spell's routine (DS:72BA + 4·id, the table built by tpov_00c2:658f) with DS:6FB1 = id and the target
  list DS:744E / 744F set; outside a fight (DS:4FD3 = 0).
- fight: tpov_008d:276d(spell, ai, var done), the fight's Cast, with the cast :12e1 and the actions end
  tpov_00ed:27e4 trapped and logged (the latter answers 1); the caster's combat record after.
- cast: tpov_00c2:12e1(spell, ai, announce, var done) with the target pick (DS:72BA entry 0) and the spell's routine
  replaced by logged stubs, the yes/no tpov_0104:11e4 answered from the case; the miscast test (effect 0x4A, 1d2)
  runs, and so does the memorised-spell removal.
The stat recalculation tpov_00ed:0c20 is trapped and logged (Core's Fight.Recalculate). Text, sound and drawing routines are trapped (they return at once). Out: the records' changed bytes, effect lists and
items after,
the cells named per kind, the log and RandSeed after. The output goes in tests/fixtures-private/cotab.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC, COMBAT, EFFECT, ITEM = 0x1A6, 0x40, 9, 0x3F
U_C2, U_E3, U_ED, U_0104, U_0121, U_00AF = 0x2DFB5, 0x35022, 0x376A5, 0x3C08D, 0x4003C, 0x2705D
LEVEL, RANGE, DURATION = U_ED + 0x286F, U_C2 + 0x0DE5, U_C2 + 0x0E92
ABIL = U_E3 + 0x18D9
RECALC = U_ED + 0x0C20  # the stat recalculation (logged with the creature's index; Core's Fight.Recalculate)
CANCAST, LIST, REMOVE, CAST, BUILD = U_C2 + 0x001E, U_C2 + 0x0A74, U_ED + 0x1520, U_C2 + 0x12E1, U_C2 + 0x658F
YESNO = U_0104 + 0x11E4
U_008D = 0x13368
FIGHTCAST, LISTPICK, ACTIONSEND = U_008D + 0x276D, U_00AF + 0x347C, U_ED + 0x27E4
BUILD_HANDLERS = 0x129BF  # tpov_0064:2ad8, the effect handler table DS:6FC4
GETMEM, FREEMEM = 0x91AF, 0x91C4
SEED = 0x47F0
HEAD, CURRENT, SPELL, MULTI, TCOUNT, TLIST = 0x6524, 0x6520, 0x6FB1, 0x6FB7, 0x744E, 0x744F
AIMX, AIMY, ITEMUSE, MODE, ROUTINES = 0x7573, 0x7574, 0x757D, 0x4FD3, 0x72BA
G1, G2 = 0x4CCD, 0x4CCE
# display / sound routines that return at once (GAME.OVR offset or (seg, off) in START; argument bytes)
OVR_TRAPS = {U_ED + 0x1788: 12, U_ED + 0x172C: 4, U_ED + 0x186F: 0, U_ED + 0x1A59: 2, U_ED + 0x1AA4: 12,
             U_ED + 0x0A2D: 4, U_ED + 0x2DC0: 0, U_C2 + 0x648D: 10, U_0121 + 0x1356: 8}
START_TRAPS = {0x5029: 12, 0x17FD: 8, 0x69B0: 2}
# the cast's fight branch (DS:4FD3 = 5): the caster's square x / y, the direction search, the view test (answered)
# and the facing tpov_0121:0b3f (logged: its args)
FIGHT_TRAPS = {U_0121 + 0x0C32: (4, 5), U_0121 + 0x0C5A: (4, 7), 0x3F9CF: (10, 1), U_0121 + 0x0761: (6, 0)}
FACE = U_0121 + 0x0B3F


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def pointer(i):
    return 0xF2 <= i < 0xF6 or 0x14D <= i < 0x151 or 0x189 <= i < 0x191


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
            items = f.read()[2:2 + 16 * 128]
        self.e = e = Emu(exe, ovr)
        e.wb(e.ds(0x5D10), items)  # the base item table (slot, hands, class mask) Ready reads, as the game loads it
        self.log = []
        self.answers = []
        for off, n in OVR_TRAPS.items():
            e.trap_ovr(off, self._rec(off, n))
        for off, n in START_TRAPS.items():
            e.trap_start(0, off, self._rec(off, n))
        for off, (n, ax) in FIGHT_TRAPS.items():
            e.trap_ovr(off, Emu.ret(n, ax))
        e.trap_ovr(FACE, self._face)
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_start(0, FREEMEM, Emu.ret(6))
        e.trap_ovr(YESNO, self._yesno)
        e.trap_ovr(CAST, self._cast)
        e.trap_ovr(ACTIONSEND, self._actions_end)
        e.trap_ovr(LISTPICK, self._listpick)
        e.trap_ovr(RECALC, self._recalc)
        self.ptrs = []
        self.trap_cast = False
        e.call(BUILD_HANDLERS)
        e.call(BUILD)
        self.routines = [e.dsptr(ROUTINES + 4 * i) for i in range(101)]
        # the VM memory DS:4FB6: the attack roll tpov_00e3:1245 reads its modifier cells +0x6E2 (party) / +0x6E0
        self.view = e.alloc(0x800)
        e.set_dsptr(0x4FB6, self.view)
        self.pick_stub = e.alloc(16)
        self.routine_stub = e.alloc(16)
        e.wb(lin(self.pick_stub), b'\xcb' * 16)
        e.wb(lin(self.routine_stub), b'\xcb' * 16)
        e._trap(lin(self.pick_stub), self._pick)
        e._trap(lin(self.routine_stub), self._routine)
        self.heap_mark = e.heap

    def _rec(self, off, n):
        def f(em):
            self.log.append(['call', off])
            em.pop_ret(n)
        return f

    def _face(self, em):
        self.log.append(['face', em.arg(8) & 0xFF, em.arg(6) & 0xFF, em.arg(4) & 0xFF])
        em.pop_ret(10)

    def _getmem(self, em):
        size = em.arg(0)
        seg, off = em.alloc(max(size, 1))
        em.pop_ret(2, off)
        em.uc.reg_write(UC_X86_REG_DX, seg)

    def _yesno(self, em):
        a = self.answers.pop(0) if self.answers else ord('Y')
        self.log.append(['yesno', a])
        em.pop_ret(10, a)

    def _cast(self, em):
        # only for the fight kind: 12e1(spell, ai, announce, var done) logged, done left as it is
        if not self.trap_cast:
            return
        self.log.append(['cast', em.arg(8) & 0xFF, em.arg(6) & 0xFF, em.arg(4) & 0xFF])
        em.pop_ret(10)

    def _recalc(self, em):
        p = (em.arg(2), em.arg(0))
        self.log.append(['recalc', self.ptrs.index(p) if p in self.ptrs else -1])
        em.pop_ret(4)

    def _actions_end(self, em):
        self.log.append(['actionsEnd'])
        em.pop_ret(4, 1)

    def _listpick(self, em):
        self.log.append(['listPick'])
        em.pop_ret(12, 0)

    def _pick(self, em):
        # DS:72BA entry 0: (spell, ai, var done); the case's answer is written to done
        got = self.picked.pop(0) if self.picked else 0
        self.log.append(['pick', em.arg(6) & 0xFF, em.arg(4) & 0xFF])
        em.wb(em.arg(2) * 16 + em.arg(0), [got])
        em.pop_ret(8)

    def _routine(self, em):
        self.log.append(['routine', em.dsb(SPELL)])
        em.pop_ret(0)

    def fresh(self, rng):
        e = self.e
        e.heap = self.heap_mark
        seed = rng.randrange(2 ** 32)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        self.log.clear()
        e.set_dsb(ITEMUSE, 0)
        e.set_dsb(MODE, 0)
        e.set_dsb(SPELL, 0)
        e.set_dsb(MULTI, 0)
        e.set_dsb(TCOUNT, 0)
        e.set_dsw(G1, 0x6412)
        return seed

    def seed(self):
        return self.e.dsw(SEED) | self.e.dsw(SEED + 2) << 16

    def build(self, creatures):
        e = self.e
        ptrs = []
        for c in creatures:
            r = e.alloc(REC)
            cb = e.alloc(COMBAT)
            rb = bytearray(bytes.fromhex(c['record']))
            rb[0x18D:0x191] = ptrb(cb)
            rb[0xF2:0xF6] = b'\0\0\0\0'
            rb[0x14D:0x151] = b'\0\0\0\0'
            e.wb(lin(r), rb)
            prev = None
            for eff in c['effects']:
                n = e.alloc(EFFECT)
                e.wb(lin(n), bytes.fromhex(eff)[:5] + b'\0\0\0\0')
                e.wb(lin(prev) + 5 if prev else lin(r) + 0xF2, ptrb(n))
                prev = n
            prev = None
            for it in c['items']:
                n = e.alloc(ITEM)
                b = bytearray(bytes.fromhex(it))
                b[0x2A:0x2E] = b'\0\0\0\0'
                e.wb(lin(n), b)
                e.wb(lin(prev) + 0x2A if prev else lin(r) + 0x14D, ptrb(n))
                prev = n
            ptrs.append(r)
        for a, b in zip(ptrs, ptrs[1:] + [None]):
            e.wb(lin(a) + 0x189, ptrb(b))
        e.set_dsptr(HEAD, ptrs[0] if ptrs else (0, 0))
        return ptrs

    def read_creature(self, ptr):
        e = self.e
        rec = e.rb(lin(ptr), REC)
        effects, items = [], []
        o, s = struct.unpack('<HH', rec[0xF2:0xF6])
        while (o, s) != (0, 0) and len(effects) < 64:
            b = e.rb(s * 16 + o, EFFECT)
            effects.append(b[:5].hex())
            o, s = struct.unpack('<HH', b[5:9])
        o, s = struct.unpack('<HH', rec[0x14D:0x151])
        while (o, s) != (0, 0) and len(items) < 64:
            b = e.rb(s * 16 + o, ITEM)
            items.append(b.hex())
            o, s = struct.unpack('<HH', b[0x2A:0x2E])
        return {'record': rec.hex(), 'effects': effects, 'items': items}

    def run(self, case):
        e = self.e
        ptrs = self.ptrs = self.build(case['creatures'])
        cur = ptrs[case['current']]
        e.set_dsptr(CURRENT, cur)
        e.set_dsb(MODE, 5 if case.get('fight') else 0)
        party, monster = case.get('mods', (0, 0))
        e.wb(lin(self.view) + 0x6E2, [party, 0])
        e.wb(lin(self.view) + 0x6E0, [monster, 0])
        e.set_dsb(ITEMUSE, case.get('item', 0))
        if 'g' in case:
            e.set_dsb(G1, case['g'][0])
            e.set_dsb(G2, case['g'][1])
        k = case['kind']
        sp = case['spell']
        res = {}
        # Pascal pushes the first parameter first: (creature, spell) routines get the pointer (segment, offset) first,
        # so the byte lies lowest (Ghidra's param_1)
        if k == 'level':
            res['level'] = e.call(LEVEL, [sp])[0] & 0xFF
            res['range'] = e.call(RANGE, [sp])[0] & 0xFF
            res['duration'] = e.call(DURATION, [sp])[0]
        elif k == 'cancast':
            res['can'] = e.call(CANCAST, [cur[0], cur[1], sp])[0] & 0xFF
        elif k == 'list':
            e.wb(e.ds(0x4B60), bytes(0x54))
            res['ok'] = e.call(LIST, [0])[0] & 0xFF
            res['ids'] = list(e.rb(e.ds(0x4BB4), 0x54))
            res['counts'] = list(e.rb(e.ds(0x4B60), 0x54))
        elif k == 'remove':
            e.call(REMOVE, [cur[0], cur[1], sp])
        elif k == 'abil':
            e.call(ABIL, [cur[0], cur[1], case['ability']])
        elif k == 'routine':
            e.set_dsb(SPELL, sp)
            e.set_dsb(MULTI, 0)
            if 'aim' in case:
                e.set_dsb(AIMX, case['aim'][0])
                e.set_dsb(AIMY, case['aim'][1])
            e.set_dsb(TCOUNT, len(case['targets']))
            for i, t in enumerate(case['targets']):
                e.set_dsptr(TLIST + 4 * i, ptrs[t])
            if 'stale' in case:
                e.set_dsptr(TLIST, ptrs[case['stale']])
            e.call(self.routines[sp])
            res['g'] = [e.dsb(G1), e.dsb(G2)]
            res['multi'] = e.dsb(MULTI)
        elif k == 'fight':
            combat = struct.unpack('<HH', e.rb(lin(cur) + 0x18D, 4))
            cb = combat[1] * 16 + combat[0]
            e.wb(cb, bytes.fromhex(case['combat']))
            done = e.alloc(2)
            e.wb(lin(done), [0x55])
            self.trap_cast = True
            try:
                e.call(FIGHTCAST, [sp, case['ai'], done[0], done[1]])
            finally:
                self.trap_cast = False
            res['done'] = e.rb(lin(done), 1)[0]
            res['combat'] = e.rb(cb, COMBAT).hex()
        elif k == 'cast':
            saved = [e.dsptr(ROUTINES), e.dsptr(ROUTINES + 4 * sp)]
            e.set_dsptr(ROUTINES, self.pick_stub)
            e.set_dsptr(ROUTINES + 4 * sp, self.routine_stub)
            self.picked = list(case['picked'])
            self.answers = [ord(a) for a in case.get('answers', '')]
            done = e.alloc(2)
            e.wb(lin(done), [0])
            try:
                # 12e1(spell, ai, announce, var done): Pascal pushes the first parameter first (spell at BP+0xE)
                e.call(CAST, [sp, case['ai'], case['announce'], done[0], done[1]])
            finally:
                e.set_dsptr(ROUTINES, saved[0])
                e.set_dsptr(ROUTINES + 4 * sp, saved[1])
            res['done'] = e.rb(lin(done), 1)[0]
        # the records after as their changed bytes (the list pointers +0xF2, +0x14D, +0x189, +0x18D left out), the
        # effect and item lists whole
        res['after'] = []
        for c, p in zip(case['creatures'], ptrs):
            a = self.read_creature(p)
            before, rec = bytes.fromhex(c['record']), bytes.fromhex(a['record'])
            a['record'] = [[i, rec[i]] for i in range(REC) if rec[i] != before[i] and not pointer(i)]
            res['after'].append(a)
        res['seedAfter'] = self.seed()
        res['log'] = [list(x) for x in self.log]
        return res


# ---- made-up creatures -------------------------------------------------------------------------------------------

def creature(rng, **kw):
    r = bytearray(REC)
    name = b'C%d' % rng.randrange(100)
    r[0] = len(name)
    r[1:1 + len(name)] = name
    for i in range(6):
        p = kw.get('abil', {}).get(i, rng.randrange(3, 19))
        r[0x10 + 2 * i] = p
        r[0x11 + 2 * i] = p if rng.random() < 0.7 else rng.randrange(3, 26)
    r[0x1D] = kw.get('excp', rng.choice([0, 0, 50, 99, 100]))
    r[0x1C] = kw.get('exc', r[0x1D] if rng.random() < 0.7 else rng.choice([0, 30, 100]))
    for i in range(84):
        r[0x1E + i] = rng.choice([0] * 6 + [rng.randrange(1, 101), rng.randrange(1, 101) | 0x80])
    r[0x74] = kw.get('race', rng.randrange(0, 8))
    r[0x75] = rng.randrange(0, 16)
    hpmax = kw.get('hpmax', rng.randrange(4, 80))
    r[0x78] = hpmax
    r[0x12C] = rng.randrange(0, hpmax + 1)
    r[0x1A4] = kw.get('hp', rng.randrange(1, hpmax + 1))
    for i in range(5):
        r[0xDF + i] = rng.randrange(4, 18)
    r[0xDE] = kw.get('size', rng.choice([1, 1, 2]))
    r[0xE5] = kw.get('hd', rng.randrange(0, 12))
    r[0xE6] = kw.get('atchange', rng.choice([0, 0, 0, rng.randrange(1, 10)]))
    levels = kw.get('levels')
    if levels is None:
        levels = [0] * 8
        for k in rng.sample(range(8), rng.choice([1, 1, 2, 3])):
            levels[k] = rng.choice([rng.randrange(1, 16), rng.randrange(1, 16), rng.randrange(256)])
    for i, v in enumerate(levels):
        r[0x109 + i] = v & 0xFF
    old = kw.get('old', [0] * 8 if rng.random() < 0.6 else [rng.choice([0, 0, rng.randrange(1, 14)]) for _ in range(8)])
    for i, v in enumerate(old):
        r[0x111 + i] = v & 0xFF
    r[0x11A] = kw.get('type', rng.choice([0, 0, 1, 2, 4, 10]))
    r[0x14B] = rng.choice([0, 0, 1, 8])
    r[0xF7] = kw.get('npc', rng.choice([0, 0x80, 0xB3]))
    r[0x195] = kw.get('status', 0)
    r[0x196] = kw.get('inplay', 1)
    r[0x197] = kw.get('hostile', rng.randrange(2))
    if rng.random() < 0.4:  # body armour readied (readied pointer slot 2): a non-nil stale pointer
        r[0x159:0x15D] = b'\x10\x00\x00\x30'
    return r


def effect(eid, minutes=0, param=0xFF, flag=0):
    return bytes([eid, minutes & 0xFF, minutes >> 8, param, flag]).hex()


def item(rng, kind=None, power=None, readied=None):
    b = bytearray(ITEM)
    b[0x2E] = rng.randrange(1, 0x60)
    b[0x34] = (1 if rng.random() < 0.7 else 0) if readied is None else readied
    b[0x3D] = rng.randrange(0, 8) if power is None else power
    b[0x3E] = rng.choice([0, 0x80, 0x82, 0x85, 0x86, 0x88, 0x8A, 0x8C, 0x8D, 0x81]) if kind is None else kind
    return b.hex()


def pack(c, ef=(), it=()):
    return {'record': bytes(c).hex(), 'effects': list(ef), 'items': list(it)}


def make_cases(rng, scale):
    cases = []

    def add(kind, spell, creatures, current=0, **kw):
        c = {'kind': kind, 'spell': spell, 'creatures': creatures, 'current': current}
        c.update(kw)
        cases.append(c)

    for _ in range(300 * scale):  # casting level, range, duration
        lv = None
        if rng.random() < 0.3:  # the "no casting class" rule's edges
            lv = [0] * 8
            lv[3] = rng.choice([0, 8, 9, 10])
            lv[4] = rng.choice([0, 7, 8, 9])
        c = creature(rng, levels=lv)
        add('level', rng.randrange(1, 101), [pack(c)], item=rng.choice([0, 0, 0, 1]), fight=rng.choice([0, 1]))
    for _ in range(300 * scale):  # castable
        c = creature(rng)
        add('cancast', rng.randrange(1, 101) | rng.choice([0, 0, 0x80]), [pack(c)], fight=rng.choice([0, 1]))
    for _ in range(150 * scale):  # the Cast list
        c = creature(rng)
        for i in range(84):
            if rng.random() < 0.3:
                c[0x1E + i] = rng.choice([1, 3, 9, 15, 21, 23, 47, 51, 58, 81, 82, 85, 94])
        add('list', 0, [pack(c)], fight=rng.choice([0, 1]))
    for _ in range(100 * scale):  # the removal
        c = creature(rng)
        held = [x for x in c[0x1E:0x72] if x]
        sp = rng.choice(held) if held and rng.random() < 0.7 else rng.randrange(0, 256)
        add('remove', sp, [pack(c)])
    abil_cases(rng, scale, add)
    routine_cases(rng, scale, add)
    cast_cases(rng, scale, add)
    for _ in range(200 * scale):  # the fight's Cast tpov_008d:276d with the spell known
        comb = bytearray(rng.randrange(256) for _i in range(COMBAT))
        comb[3] = rng.choice([rng.randrange(256), rng.randrange(0, 12), 0x80, 0x7F])
        add('fight', rng.randrange(1, 101), [pack(creature(rng))], fight=1, ai=rng.choice([0, 1]), combat=comb.hex())
    return cases


def abil_cases(rng, scale, add):
    pool = [0x26, 0x92, 0x0C, 0x0E, 0x44, 0x3E, 0x19]
    kinds = [0x82, 0x85, 0x86, 0x88, 0x8A, 0x8C, 0x8D, 0x81, 0x80, 0x05, 0x88]
    for _ in range(100 * scale):
        for ab in range(6):
            lv = [0] * 8
            for k in rng.sample(range(8), rng.choice([1, 1, 2, 3])):
                lv[k] = rng.choice([rng.randrange(1, 21), rng.randrange(1, 21), rng.randrange(1, 256)])
            abil = {i: rng.choice([3, 8, 12, 15, 16, 17, 18, 18, 19, 20, 21, 22, 24, 25]) for i in range(6)}
            c = creature(rng, levels=lv, abil=abil)
            ef = []
            for x in rng.sample(pool, rng.choice([0, 1, 1, 2, 3])):
                param = rng.choice([0xFF, rng.randrange(0, 0x80), rng.choice([1, 0x33, 0x64, 0x76, 0x77, 0x7A, 2, 8])])
                ef.append(effect(x, rng.randrange(0, 60), param, rng.choice([0, 1])))
            it = [item(rng, kind=rng.choice(kinds), power=rng.choice([0, 1, 2, 3, 4, 5, 6, 7]))
                  for _i in range(rng.choice([0, 1, 1, 2, 3]))]
            add('abil', 0, [pack(c, ef, it)], ability=ab)


def routine_cases(rng, scale, add):
    pool = [0x0C, 0x0E, 0x26, 0x92, 0x35, 0x37, 0x21, 0x2A, 0x27, 0x0B, 0x01, 0x16, 0x24, 0x44]

    def target(**kw):
        ef = [effect(x, rng.randrange(0, 60), rng.choice([0xFF, rng.randrange(0, 0x80)]), rng.choice([0, 1]))
              for x in rng.sample(pool, rng.choice([0, 0, 1, 2]))]
        it = [item(rng) for _ in range(rng.choice([0, 0, 1, 2, 3]))]
        return pack(creature(rng, **kw), ef, it)

    ids = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 22, 24, 25, 28, 29, 30, 31, 33,
           37, 38, 40, 42, 44, 45, 50, 52, 53, 54, 57, 61, 63, 69, 77, 100, 26, 27, 48, 55]
    for sp in ids:
        for _ in range(8 * scale):
            caster = pack(creature(rng))
            n = rng.choice([1, 1, 1, 2, 3])
            ts = [target() for _i in range(n)]
            add('routine', sp, [caster] + ts, targets=list(range(1, n + 1)), g=[rng.randrange(256), rng.randrange(256)],
                mods=[rng.choice([0, 0, 1, 2, 0xFE]), rng.choice([0, 0, 1, 0xFF])])
    for _ in range(40 * scale):  # Enlarge: casting levels 1..12
        lv = [0] * 8
        lv[rng.choice([0, 3, 4, 5])] = rng.randrange(1, 14)
        t = creature(rng, abil={0: rng.choice([3, 10, 16, 17, 18, 18, 19, 20])}, excp=rng.choice([0, 0, 40, 90, 100]))
        add('routine', 12, [pack(creature(rng, levels=lv)), pack(t, [], [item(rng) for _ in range(rng.choice([0, 1, 2]))])],
            targets=[1], g=[rng.randrange(256), rng.randrange(256)])
    for _ in range(40 * scale):  # Reduce: the first target with an Enlarge (0x0C) or not
        t = creature(rng)
        ef = [effect(0x0C, 30, rng.choice([1, 0x33, 100, 0x77, 0x7A]), rng.choice([0, 1]))] if rng.random() < 0.7 else []
        if rng.random() < 0.3:
            ef.insert(0, effect(0x26, 20, rng.choice([1, 0x40, 0x64, 0x76])))
        add('routine', 13, [pack(creature(rng)), pack(t, ef, [item(rng) for _ in range(rng.choice([0, 1, 2]))])],
            targets=[1])
    for _ in range(40 * scale):  # Friends: the caster's Charisma
        c = creature(rng)
        ef = [effect(0x0E, 5, rng.randrange(2, 9))] if rng.random() < 0.4 else []
        add('routine', 14, [pack(c, ef, [item(rng) for _ in range(rng.choice([0, 1, 2]))]), target()], targets=[1])
    for _ in range(40 * scale):  # Magic Missile at every level
        lv = [0] * 8
        lv[5] = rng.randrange(0, 16)
        add('routine', 15, [pack(creature(rng, levels=lv)), target(hpmax=rng.randrange(10, 60))], targets=[1])
    for _ in range(16 * scale):  # Spiritual Hammer on its caster: Ready (tpov_00af:1ed6) tests the current character
        c = creature(rng)
        c[0x12B] = rng.choice([0xFF, 0xFF, 0x00, 0x01, 0x02])  # the class mask Ready tests
        c[0x185] = rng.choice([0, 0, 1, 2])  # hands in use
        it = [item(rng) for _i in range(rng.choice([0, 0, 1, 2]))]
        if rng.random() < 0.3:  # a hammer already there
            h = bytearray(ITEM)
            h[0x2E], h[0x30], h[0x31], h[0x32], h[0x3D], h[0x3E] = 0x14, 0x14, 0xF3, 1, 0x17, 0xA0
            it.append(bytes(h).hex())
        add('routine', 28, [pack(c, [], it)], targets=[0], fight=rng.choice([0, 1]))
    for sp in (3, 13, 14):  # no target
        add('routine', sp, [pack(creature(rng))], targets=[])


def cast_cases(rng, scale, add):
    for _ in range(200 * scale):
        c = creature(rng)
        sp = rng.choice([1, 3, 5, 10, 15, 21, 23, 31, 36, 47, 58, 81, 95])
        if rng.random() < 0.8:
            c[0x1E + rng.randrange(84)] = sp
        ef = [effect(0x4A, 10)] if rng.random() < 0.5 else []
        for _i in range(rng.choice([0, 0, 1, 2])):  # Invisibility (0x19), every copy leaves a cast (tpov_00e3:1573)
            ef.insert(rng.randrange(len(ef) + 1), effect(0x19, rng.randrange(0, 60), 0xFF, rng.choice([0, 1])))
        # the picks one after another (0 = given up; the fight's menu asks whether to lose the spell, N picks again)
        picked = rng.choice([[0], [1], [1], [0, 1], [0, 0, 1], [0, 0]])
        add('cast', sp, [pack(c, ef)], fight=rng.choice([0, 1]), item=rng.choice([0, 0, 0, 1]),
            ai=rng.choice([0, 1]), announce=rng.choice([0, 1]), picked=picked,
            answers=rng.choice(['Y', 'N', 'YY', 'NY', 'NN', 'NNY']))


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = Oracle(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    rng = random.Random(20261203)
    cases = make_cases(rng, scale)
    out = []
    for i, c in enumerate(cases):
        c['seed'] = o.fresh(rng)
        try:
            c['result'] = o.run(c)
        except Exception as x:
            raise RuntimeError('case %d %s %d: %s' % (i, c['kind'], c['spell'], x)) from x
        out.append(c)
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/cotab_spell_oracle.py)',
                   'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases' % len(out))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
