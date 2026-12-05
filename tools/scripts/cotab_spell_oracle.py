#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the spells run by the program itself (por_emu.py, unicorn) on made-up creatures, for
GoldBox.Core's CotabSpellProgramTests (docs/re/cotab-spells.md).

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_spell_oracle.py GAMEDIR OUT.json [N] [--only KIND]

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
- highroutine: the routines of ids 65 and up as routine, with the area word +0x1CC (DS:4FB2), the caster's last
  target (combat +0x0A), DS:6FAD, the letter menu tpov_0104:03d8 (answered, logged) and, for the cone (84, 92, 98), a
  combat map (arena DS:6EAC, slots DS:66BD, pointers DS:6D4F, grid rebuilt) and the target list after.
- highhandler: Curse's effect handlers through tpov_00e3:00c7(id, creature, record, removed), cells and combat after.
- playercone: the cone spells (84, 92, 98) cast whole through tpov_00c2:12e1(spell, ai, 1, var done) in a fight on a
  made-up combat map, with the fight's pick tpov_008d:2231 (DS:72BA entry 0 in a fight) and its aim tpov_008d:201c run
  for real: the player's Aim :3b25 (ai 0; its letter menu tpov_0104:03d8 answered from the case's keys, the key
  flush root:6952 and the delay root:868c returning at once) or the computer's (ai 1). Logged: the cone's range word
  (the word tpov_011c:03f1 reads through its range pointer when the cone tpov_00c2:17cf calls it: the stack residue
  of cotab-spells.md section 15 step 3) and the aim at the cone's entry; the target list and the aim after.
- selfcone: the same casts aimed at the caster's own square (Aim > Manual, Return or Target on the caster): the
  cone's path is empty (section 15 step 2). Also logged: the frame under the cone at its entry (conePath), the
  aim after step 2 (coneEnd) and the cone's frame then (coneFrame); the fixture's head carries DS:2696.. (dirTables).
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
MENU = U_0104 + 0x03D8  # the letter menu (Fire Shield's choice), answered from the case's 'menu' list
AREA = 0x4FB2  # the region's VM memory: word +0x1CC (VM $4BE6) is Entangle's outdoor test
ARENA_PTR, SLOTS, PTRS, REBUILD = 0x6EAC, 0x66BD, 0x6D4F, 0x40423  # highcone's map; tpov_0121:03e7 rebuilds the grid
U_008D = 0x13368
FIGHTCAST, LISTPICK, ACTIONSEND = U_008D + 0x276D, U_00AF + 0x347C, U_ED + 0x27E4
PICK, AIM = U_008D + 0x2231, U_008D + 0x201C  # the fight's target pick and its aim
SIGHT_WALK, CONE = 0x3F485 + 0x03F1, U_C2 + 0x17CF  # tpov_011c:03f1, the cone tpov_00c2:17cf
DELAY, KEY_FLUSH = 0x868C, 0x6952  # root: Delay(ms), the key flush (KeyPressed / ReadKey loop)
BUILD_HANDLERS = 0x129BF  # tpov_0064:2ad8, the effect handler table DS:6FC4
GETMEM, FREEMEM = 0x91AF, 0x91C4
SEED = 0x47F0
HEAD, CURRENT, SPELL, MULTI, TCOUNT, TLIST = 0x6524, 0x6520, 0x6FB1, 0x6FB7, 0x744E, 0x744F
AIMX, AIMY, ITEMUSE, MODE, ROUTINES = 0x7573, 0x7574, 0x757D, 0x4FD3, 0x72BA
G1, G2 = 0x4CCD, 0x4CCE
# display / sound routines that return at once (GAME.OVR offset or (seg, off) in START; argument bytes)
OVR_TRAPS = {U_ED + 0x1788: 12, U_ED + 0x172C: 4, U_ED + 0x186F: 0, U_ED + 0x1A59: 2, U_ED + 0x1AA4: 12,
             U_ED + 0x0A2D: 4, U_ED + 0x2DC0: 0, U_C2 + 0x648D: 10, U_0121 + 0x1356: 8,
             U_ED + 0x218A: 10}  # tpov_00ed:218a, a creature's icon animation (reached by the playercone kind only)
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
        # highcone: the creature's square from the case's places (tpov_0121:0c32 x, :0c5a y), else 5 / 7 as above
        self.places = {}
        for off, k, dflt in ((U_0121 + 0x0C32, 0, 5), (U_0121 + 0x0C5A, 1, 7)):
            e.trap_ovr(off, self._square(k, dflt))
        e.trap_ovr(FACE, self._face)
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_start(0, FREEMEM, Emu.ret(6))
        e.trap_ovr(YESNO, self._yesno)
        e.trap_ovr(MENU, self._menu)
        e.trap_ovr(CAST, self._cast)
        e.trap_ovr(ACTIONSEND, self._actions_end)
        e.trap_ovr(LISTPICK, self._listpick)
        e.trap_ovr(RECALC, self._recalc)
        low_traps(self)
        # the pick kind: tpov_008d:201c(spell, ai, mode, var target) answered from the case's aims, the cursor
        # tpov_0121:031c(x, y) a drawing
        self.aims = []
        self.aim_real = False  # playercone: the pick's aim runs (Aim's letter menu answered from self.keys)
        self.keys = []
        self.in_cone = False
        self.self_cone = False
        e.trap_ovr(AIM, self._aim)
        e.trap_start(0, KEY_FLUSH, Emu.ret(0))
        e.trap_start(0, DELAY, Emu.ret(2))
        e.trap_ovr(SIGHT_WALK, self._sight_walk)
        e.trap_ovr(CONE, self._cone)
        e.trap_ovr(U_0121 + 0x031C, Emu.ret(4))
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
        # playercone: the cast's fight branch between the pick and the routine runs for real (tpov_00ed:1a59, the
        # facing tpov_0121:0b3f, the view test :0761, the draw :09dd and the flight tpov_00ed:1aa4, whose dead frame
        # holds the cone's range word); only the drawing leaves under them return at once
        for off in (U_ED + 0x1A59, U_ED + 0x1AA4, U_0121 + 0x0B3F, U_0121 + 0x0761, U_0121 + 0x09DD):
            self._real_when_aiming(e.unit_linear(off)[0])
        u12a = next(fo for fo, _size, p in e.units if p == 0x12A)
        for where, n in ((U_ED + 0x1924, 8), (u12a + 0x0504, 10), (u12a + 0x00F7, 8)):
            e.trap_ovr(where, self._leaf(n))
        for off, n in ((0x2C23, 16), (0x3548, 0)):
            e.trap_start(0, off, self._leaf(n))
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

    def _square(self, k, dflt):
        def f(em):
            p = (em.arg(2), em.arg(0))
            em.pop_ret(4, self.places[p][k] if p in self.places else dflt)
        return f

    def _real_when_aiming(self, lin_):
        # the trap already there stays for every other kind; playercone runs the routine itself
        old = self.e.traps[lin_]

        def f(em):
            if not self.aim_real:
                old(em)
        self.e._trap(lin_, f)

    def _leaf(self, n):
        # a drawing routine under the playercone branch: returns at once there (never reached by the other kinds)
        def f(em):
            if self.aim_real:
                em.pop_ret(n)
        return f

    def _sight_walk(self, em):
        # playercone: the range word tpov_011c:03f1 reads when the cone calls it (its 2nd parameter, a far pointer)
        if self.in_cone:
            seg, off = em.arg(6), em.arg(4)
            self.log.append(['coneRange', struct.unpack('<H', em.rb(seg * 16 + off, 2))[0]])
            # the byte after it (the cone's BP - 0x76): the side lines' direction as the cast left it (step 5)
            self.log.append(['coneDir', em.rb(seg * 16 + off + 2, 1)[0]])
            if self.self_cone:  # the aim after the cone's step 2 (its 3rd and 4th parameters: var y, var x)
                self.log.append(['coneEnd', em.rb(em.arg(14) * 16 + em.arg(12), 1)[0],
                                 em.rb(em.arg(10) * 16 + em.arg(8), 1)[0]])
                # the cone's frame from its path (BP - 0x55) to its last parameter (BP + 0x11) after step 2; the
                # range word is its BP - 0x7A
                self.log.append(['coneFrame', bytes(em.rb(seg * 16 + off + 0x7A - 0x55, 0x67)).hex()])
            self.in_cone = False

    def _cone(self, em):
        if self.aim_real:
            self.in_cone = True
            self.log.append(['coneAim', em.dsb(AIMX), em.dsb(AIMY)])
            if self.self_cone:  # the frame the cone's path lies on (its BP - 0x55 .. BP - 1; BP = SP - 2 at the entry), as the cast left it
                self.log.append(['conePath', bytes(em.rb(em.stack() - 2 - 0x55, 0x55)).hex()])

    def _menu(self, em):
        # tpov_0104:03d8(text, text, five bytes, var key): 22 bytes of arguments; the letter is returned in AL
        if self.aim_real:
            # Aim's menus and the manual walk's: (key, extended); the extended flag goes to its var and DS:72AF
            k, x = self.keys.pop(0) if self.keys else (ord('E'), 0)  # E: Exit (Aim's and the walk's)
            self.log.append(['key', k, x])
            em.wb(em.arg(2) * 16 + em.arg(0), [x])
            em.set_dsb(0x72AF, x)
            em.pop_ret(22, k)
            return
        a = self.answers.pop(0) if self.answers else ord('Y')
        self.log.append(['menu', a])
        em.pop_ret(22, a)

    def high_setup(self, case, ptrs, cur):
        """highroutine extras: the area word +0x1CC (DS:4FB2), the caster's combat record +0x0A (its last target),
        the menu letters."""
        e = self.e
        area = e.alloc(0x400)
        e.wb(lin(area) + 0x1CC, [case.get('area', 1), 0])
        e.set_dsptr(AREA, area)
        if 'other' in case:
            cb = struct.unpack('<HH', e.rb(lin(cur) + 0x18D, 4))
            e.wb(cb[1] * 16 + cb[0] + 0x0A, ptrb(ptrs[case['other']]))
        self.answers = [ord(a) for a in case.get('menu', '')]
        e.set_dsb(0x6FAD, case.get('pend', 0))  # the effect being added (Slay Living's immunities read it as left)
        e.set_dsb(0x6FAF, 0)  # the element mask (item power 98's damage reads it as left)
        self.places = {}
        if 'places' in case:  # highcone: the combat map (arena DS:6EAC, slots DS:66BD, pointers DS:6D4F, grid rebuilt)
            arena = e.alloc(0x4E9)
            e.set_dsptr(ARENA_PTR, arena)
            e.wb(lin(arena) + 6, [case.get('linemode', 0)])
            e.wb(lin(arena) + 7, bytes.fromhex(case['cells']))
            for k, ((x, y, size), p) in enumerate(zip(case['places'], ptrs), 1):
                e.wb(e.ds(SLOTS + 4 * k), [x & 0xFF, y & 0xFF, k, size])
                e.wb(e.ds(PTRS + 4 * k), ptrb(p))
                self.places[(p[0], p[1])] = (x, y)
            n = len(case['places'])
            e.set_dsb(SLOTS + 3, n + 1)
            e.wb(e.ds(SLOTS + 4 * (n + 1)), [0, 0, 0, 0])
            e.wb(e.ds(PTRS + 4 * (n + 1)), b'\0\0\0\0')
            e.call(REBUILD)
            # the cone's sight walk reads a range word the program never sets (stack residue): 0xFF below the stack
            # makes it unlimited, as Core walks
            sp = e.stack()
            e.wb(sp - 0x800, b'\xff' * 0x800)

    def _aim(self, em):
        if self.aim_real:
            return
        a = self.aims.pop(0) if self.aims else -1
        self.log.append(['aim', em.arg(8) & 0xFF, em.arg(6) & 0xFF, em.arg(4) & 0xFF, a])
        if a >= 0:
            em.wb(em.arg(2) * 16 + em.arg(0), ptrb(self.ptrs[a]))
        em.pop_ret(10, 1 if a >= 0 else 0)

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
        if hasattr(self, 'arena'):  # the cloud lists, the bodies and the arena of the map cases (low_traps)
            for off in (CLOUDS1, CLOUDS2):
                e.wb(e.ds(off), b'\0\0\0\0')
            e.set_dsb(BODY_COUNT, 0)
            e.wb(lin(self.arena), bytes(0x4E9))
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
        elif k in ('routine', 'lowroutine', 'highroutine'):
            self.state = dict(case.get('script', {})) if k == 'lowroutine' else {}
            if k == 'highroutine':
                self.high_setup(case, ptrs, cur)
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
            if k == 'lowroutine':
                low_map_setup(self, case, ptrs)
            e.call(self.routines[sp])
            res['g'] = [e.dsb(G1), e.dsb(G2)]
            res['multi'] = e.dsb(MULTI)
            if k == 'lowroutine':
                low_map_after(self, case, ptrs, res)
            if k == 'highroutine':  # the target list after (the cone rebuilds it): creature indices, -1 for others
                res['tlist'] = [ptrs.index(q) if q in ptrs else -1
                                for q in (e.dsptr(TLIST + 4 * i) for i in range(e.dsb(TCOUNT)))]
        elif k == 'pick':
            # tpov_008d:2231(spell, ai, var picked) in a fight; the aims answered from the case (creature index, -1
            # none), the squares tpov_0121:0c32 / 0c5a from its places
            self.state = {}
            self.places = {ptrs[i]: tuple(pl) for i, pl in enumerate(case['places'])}
            self.aims = list(case['aims'])
            e.set_dsb(TCOUNT, 0x55)
            picked = e.alloc(2)
            e.wb(lin(picked), [0x55])
            e.call(PICK, [sp, case['ai'], picked[0], picked[1]])
            res['picked'] = e.rb(lin(picked), 1)[0]
            res['tlist'] = [ptrs.index(q) if q in ptrs else -1
                            for q in (e.dsptr(TLIST + 4 * i) for i in range(e.dsb(TCOUNT)))]
            res['multi'] = e.dsb(MULTI)
            res['aim'] = [e.dsb(AIMX), e.dsb(AIMY)]
            res['aimsLeft'] = len(self.aims)
            self.aims = []
            self.places = {}
        elif k == 'race':
            # tpov_00ed:3138(creature, class), the race level limit, run itself
            self.state = {'race': True}
            res['stops'] = e.call(RACE_LIMIT, [cur[0], cur[1], case['cls']])[0] & 0xFF
            self.state = {}
        elif k == 'lowroutine-handler':
            # an effect handler of the table DS:6FC4 called directly: (creature, node, removed); DS:6FB1 / 6FB7 / 6FB6
            e.set_dsb(SPELL, case['cells'][0])
            e.set_dsb(MULTI, case['cells'][1])
            e.set_dsb(0x6FB6, case['cells'][2])
            node = struct.unpack('<HH', e.rb(lin(cur) + 0xF2, 4))
            for _i in range(case['node']):
                node = struct.unpack('<HH', e.rb(node[1] * 16 + node[0] + 5, 4))
            e.call(LOW_HANDLERS[case['handler']], [cur[0], cur[1], node[1], node[0], case['removed']])
            res['g'] = [e.dsb(G1), e.dsb(G2)]
            res['multi'] = e.dsb(MULTI)
            e.set_dsb(0x6FB6, 0)
        elif k == 'highhandler':
            # tpov_00e3:00c7(id, creature, record, removed) -> the handler DS:6FC4 + 4 (id - 1); DS:759C = 0
            who = ptrs[case['who']]
            cb = struct.unpack('<HH', e.rb(lin(who) + 0x18D, 4))
            cb = cb[1] * 16 + cb[0]
            e.wb(cb, bytes.fromhex(case['combat']))
            for off, v in case['cells'].items():
                e.set_dsb(int(off), v)
            e.set_dsb(0x759C, 0)
            node = (0, 0)
            if case['node'] >= 0:
                o, sg = struct.unpack('<HH', e.rb(lin(who) + 0xF2, 4))
                for _i in range(case['node']):
                    o, sg = struct.unpack('<HH', e.rb(sg * 16 + o + 5, 4))
                node = (sg, o)
            e.call(U_E3 + 0xC7, [case['id'], who[0], who[1], node[0], node[1], case['removed']])
            res['cells'] = {off: e.dsb(int(off)) for off in case['cells']}
            res['combat'] = e.rb(cb, COMBAT).hex()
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
        elif k in ('playercone', 'selfcone'):
            # the whole cast in a fight: 12e1 with the fight's pick (DS:72BA entry 0 = tpov_008d:2231) and its aim
            self.high_setup(case, ptrs, cur)
            self.state = {'map': True}
            e.set_dsb(MODE, 5)
            saved = e.dsptr(ROUTINES)
            e.set_dsptr(ROUTINES, e.unit_linear(PICK)[1:])
            self.aim_real = True
            self.self_cone = k == 'selfcone'
            self.keys = [tuple(x) for x in case['keys']]
            done = e.alloc(2)
            e.wb(lin(done), [0])
            try:
                e.call(CAST, [sp, case['ai'], 1, done[0], done[1]])
            finally:
                e.set_dsptr(ROUTINES, saved)
                self.aim_real = False
                self.in_cone = False
                self.state = {}
            res['done'] = e.rb(lin(done), 1)[0]
            res['keysLeft'] = len(self.keys)
            res['aim'] = [e.dsb(AIMX), e.dsb(AIMY)]
            res['tlist'] = [ptrs.index(q) if q in ptrs else -1
                            for q in (e.dsptr(TLIST + 4 * i) for i in range(e.dsb(TCOUNT)))]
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
    low_routine_cases(rng, scale, add)
    low_handler_cases(rng, scale, add)
    cast_cases(rng, scale, add)
    for _ in range(200 * scale):  # the fight's Cast tpov_008d:276d with the spell known
        comb = bytearray(rng.randrange(256) for _i in range(COMBAT))
        comb[3] = rng.choice([rng.randrange(256), rng.randrange(0, 12), 0x80, 0x7F])
        add('fight', rng.randrange(1, 101), [pack(creature(rng))], fight=1, ai=rng.choice([0, 1]), combat=comb.hex())
    # the routines from id 65 up, last and with their own generator, so the cases above stay as they were
    high_cases(random.Random(20261206), scale, add)
    # the two combat-map routines (83, 91), after those with their own generator again
    map_spell_cases(random.Random(20261207), scale, add)
    pick_cases(random.Random(20261208), scale, add)
    race_cases(random.Random(20261209), scale, add)
    player_cone_cases(random.Random(20261210), scale, add)
    self_cone_cases(random.Random(20261305), scale, add)
    return cases


def player_cone_cases(rng, scale, add):
    """playercone (s116): the cones cast whole through 12e1 by the player (Aim's keys) or the computer, so the cone's
    range word is what the program's own pick leaves (cotab-spells.md section 15 step 3). Some aims on row 0 (the
    word gives a limit there for Cone of Cold) and some aimed cells of a terrain other than the floor (Fear's word)."""
    terrains = [23] * 14 + [0, 1, 5, 10, 26, 27, 30, 31, 36, 40, 50, 56, 60, 62, 64, 65, 0x3B, 0x3C, 0x40]
    seqs = [[('N', 0), ('T', 0)], [('N', 0), ('N', 0), ('T', 0)], [('P', 0), ('T', 0)],
            [('M', 0), (0x4D, 1), ('T', 0)], [('M', 0), (0x50, 1), (0x50, 1), (0x0D, 0)],
            [('M', 0), (0x48, 1), (0x48, 1), (0x4B, 1), ('T', 0)], [(0x4B, 1), (0x48, 1), ('T', 0)], None]
    for sp in (84, 92, 98):
        for _ in range(40 * scale):
            obst = rng.choice([0.0, 0.05, 0.2])
            cells = bytearray(rng.choice(terrains) if rng.random() < obst else 23 for _i in range(1250))
            row0 = rng.random() < 0.3
            cx, cy = rng.randrange(1, 49), (rng.randrange(1, 4) if row0 else rng.randrange(1, 24))
            places, taken = [(cx, cy, 1)], {(cx, cy)}
            for i in range(rng.choice([2, 3, 5, 8])):
                for _t in range(100):
                    x, y = cx + rng.randint(-6, 6), cy + rng.randint(-6, 6)
                    if row0 and i == 0:
                        y = 0
                    if 0 <= x < 50 and 0 <= y < 25 and (x, y) not in taken:
                        break
                taken.add((x, y))
                places.append((x, y, 1))
            if rng.random() < 0.3:  # the aimed creatures' cells on another terrain (the sight height there)
                for x, y, _s in places[1:]:
                    cells[y * 50 + x] = rng.choice(terrains)
            caster = creature(rng, levels=[0, 0, 0, 0, 0, rng.randrange(5, 15), 0, 0], status=0, inplay=1, hostile=0)
            caster[0x1E] = sp
            ts = [pack(creature(rng, hostile=1, inplay=1, status=0)) for _i in places[1:]]
            seq = rng.choice(seqs)
            keys = [] if seq is None else [[ord(k) if isinstance(k, str) else k, x] for k, x in seq]
            add('playercone', sp, [pack(caster)] + ts, targets=[], places=places, cells=cells.hex(), fight=1,
                ai=1 if seq is None else 0, keys=keys, linemode=rng.choice([0, 0, 0, 1]),
                g=[rng.randrange(256), rng.randrange(256)], mods=[0, 0])


def self_cone_cases(rng, scale, add):
    """selfcone (s121): the cones cast whole as playercone does, aimed at the caster's own square (Aim > Manual, the
    cursor left on the caster or walked away and back, then Return / Target): the path of cotab-spells.md section 15
    step 2 is empty, and the cone reads its first direction from a byte it never set."""
    seqs = [[('M', 0), (0x0D, 0)], [('M', 0), ('T', 0)], [('M', 0), (0x4D, 1), (0x4B, 1), (0x0D, 0)],
            [('M', 0), (0x50, 1), (0x48, 1), ('T', 0)]]
    for sp in (84, 92, 98):
        for _ in range(12 * scale):
            cx, cy = rng.randrange(1, 49), rng.randrange(1, 24)
            places, taken = [(cx, cy, 1)], {(cx, cy)}
            for _i in range(rng.choice([2, 3, 5, 8])):
                for _t in range(100):
                    x, y = cx + rng.randint(-4, 4), cy + rng.randint(-4, 4)
                    if 0 <= x < 50 and 0 <= y < 25 and (x, y) not in taken:
                        break
                taken.add((x, y))
                places.append((x, y, 1))
            caster = creature(rng, levels=[0, 0, 0, 0, 0, rng.randrange(5, 15), 0, 0], status=0, inplay=1, hostile=0)
            caster[0x1E] = sp
            ts = [pack(creature(rng, hostile=1, inplay=1, status=0)) for _i in places[1:]]
            keys = [[ord(k) if isinstance(k, str) else k, x] for k, x in rng.choice(seqs)]
            add('selfcone', sp, [pack(caster)] + ts, targets=[], places=places, cells=(bytes([23]) * 1250).hex(),
                fight=1, ai=0, keys=keys, linemode=rng.choice([0, 0, 0, 1]),
                g=[rng.randrange(256), rng.randrange(256)], mods=[0, 0])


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


def high_cases(rng, scale, add):
    """highroutine: the routines of ids 65 and up (cotab-spells.md §8, the rows from :414a on)."""
    pool = [0x0C, 0x0E, 0x26, 0x35, 0x21, 0x2A, 0x27, 0x0B, 0x01, 0x16, 0x24, 0x44, 0x32, 0x37, 0x0F, 0x20, 0x69, 0x6D]

    def levels():
        lv = [0] * 8
        for k in rng.sample(range(8), rng.choice([1, 1, 2])):
            lv[k] = rng.randrange(1, 16)
        return lv

    def target(ef_pool=pool, **kw):
        kw.setdefault('levels', levels())
        ef = [effect(x, rng.randrange(0, 60), rng.choice([0xFF, rng.randrange(0, 0x80)]), rng.choice([0, 1]))
              for x in rng.sample(ef_pool, rng.choice([0, 0, 1, 2]))]
        it = [item(rng) for _ in range(rng.choice([0, 0, 1, 2]))]
        return pack(creature(rng, **kw), ef, it)

    def case(sp, n=None, caster=None, ts=None, **kw):
        caster = caster or pack(creature(rng, levels=levels()))
        if ts is None:
            ts = [target() for _i in range(n or rng.choice([1, 1, 1, 2, 3]))]
        add('highroutine', sp, [caster] + ts, targets=list(range(1, len(ts) + 1)),
            g=[rng.randrange(256), rng.randrange(256)], mods=[rng.choice([0, 0, 1, 0xFE]), rng.choice([0, 0, 1, 0xFF])],
            **kw)

    for sp in (65, 66, 72, 74, 80, 87, 88, 95, 96, 97):  # the resolution with damage or an effect
        for _ in range(10 * scale):
            case(sp)
    for sp in (71, 99):  # heals (tpov_00e3:23d5): status, HP, in play, rot 0x32
        for _ in range(14 * scale):
            ef = [effect(0x32, 10)] if rng.random() < 0.3 else []
            t = creature(rng, levels=levels(), status=rng.choice([0, 0, 1, 2, 4, 5, 6]), inplay=rng.choice([0, 1, 1]))
            case(sp, ts=[pack(t, ef)])
    for _ in range(20 * scale):  # Raise Dead: status, permanent Constitution, race; 0x20 and 0x37 with their flags
        t = creature(rng, levels=levels(), status=rng.choice([6, 6, 1, 0, 4]), race=rng.choice([1, 2, 3, 7]),
                     abil={4: rng.choice([0, 1, 9, 15, 16, 18])})
        ef = [effect(x, rng.randrange(0, 30), 0xFF, rng.choice([0, 1])) for x in (0x20, 0x37) if rng.random() < 0.5]
        case(75, ts=[pack(t, ef)])
    for _ in range(20 * scale):  # Neutralize Poison: status 1, poison 0x37 (one or two), 0x16, 0x0F, HP 0
        t = creature(rng, levels=levels(), status=rng.choice([0, 0, 1, 6]), hp=rng.choice([0, 1, 5]))
        ef = []
        for x in (0x37, 0x16, 0x0F, 0x37):
            if rng.random() < 0.5:
                ef.append(effect(x, rng.randrange(0, 30), 0xFF, rng.choice([0, 1])))
        case(67, ts=[pack(t, ef)])
    for _ in range(20 * scale):  # Poison: the caster's last target (combat +0x0A) and its immunities (class 9)
        ts = [target(ef_pool=[0x69, 0x6D, 0x6F, 0x37, 0x40, 0x01]) for _i in range(rng.choice([1, 2]))]
        case(68, ts=ts, other=rng.randrange(1, len(ts) + 1))
    for _ in range(14 * scale):  # Sticks to Snakes: the target's level byte +0xE5, effect 3 there before
        t = creature(rng, levels=levels(), hd=rng.choice([0, 3, 5, 6, 9, 0x80, 0xF0]))
        ef = [effect(3, 5, 2)] if rng.random() < 0.3 else []
        case(70, ts=[pack(t, ef)])
    for _ in range(12 * scale):  # Dispel Evil: effect 4 on the caster, then the resolution
        case(73)
    for _ in range(16 * scale):  # Slay Living: the immunities (class 9), the save, death or 2d8 + 1
        case(76, ts=[target(ef_pool=[0x69, 0x6A, 0x6D, 0x6F, 0x7C, 0x7D, 0x0B])], pend=rng.choice([0, 0, 0x6D, 0x40]))
    for _ in range(14 * scale):  # Entangle: outdoors (the area word +0x1CC) or not, several targets
        case(78, area=rng.choice([0, 0, 0, 1]))
    for sp in (79, 81):  # Faerie Fire, Charm Monsters (tpov_00c2:1b24): types, sizes, charms 0x0B
        for _ in range(16 * scale):
            ts = [target(ef_pool=[0x0B, 0x0B, 0x01, 0x16], type=rng.choice([0, 0, 0, 1, 2]), size=rng.choice([1, 1, 1, 2]))
                  for _i in range(rng.choice([2, 3, 4]))]
            case(sp, ts=ts)
    for _ in range(14 * scale):  # Confusion: 2d8 caps the count
        case(82, n=rng.choice([1, 2, 4, 8, 12]))
    for _ in range(14 * scale):  # Fire Shield: the caster's AI byte +0x198, the menu letters
        c = creature(rng, levels=levels())
        c[0x198] = rng.choice([0, 0, 1])
        case(85, caster=pack(c), menu=rng.choice(['H', 'C', 'XH', 'XYC', 'NY', 'Y']))
    for _ in range(14 * scale):  # Fumble
        case(86, ts=[target(ef_pool=[0x1B, 0x2A, 0x0B, 0x16])])
    for _ in range(14 * scale):  # Feeblemind: the class byte +0x75 and the save +0xE3
        t = creature(rng, levels=levels())
        t[0x75] = rng.choice([0, 5, 1, 2])
        case(93, ts=[pack(t, [effect(0x44, 5, 0xFF)] if rng.random() < 0.3 else [])])
    cone_cases(rng, scale, add, target, levels)
    for hid in (0x03, 0x1B, 0x44, 0x07, 0x45, 0x49, 0x88, 0x8E):  # Curse's handlers ported for these spells
        for _ in range(12 * scale):
            cur = creature(rng, levels=levels(), type=rng.choice([0, 0x13, 0x13, 2]))
            ef0 = [effect(0x18, 5)] if rng.random() < 0.4 else []
            t = creature(rng, levels=levels(), npc=rng.choice([0, 0x80, 0xB3, 0xB3]))
            t[0x19A], t[0x19B] = rng.choice([3, 0x39, 0x3A, 0x50]), rng.choice([0, 0x38, 0x3B])
            t[0x19C], t[0x19D] = rng.randrange(0, 4), rng.randrange(0, 3)
            t[0x198] = rng.choice([0, 1])
            ef = [effect(x, rng.randrange(0, 30), rng.randrange(0, 12), rng.choice([0, 1]))
                  for x in rng.sample([hid, hid, 0x16, 0x44], rng.choice([0, 1, 2]))]
            node = next((i for i, x in enumerate(ef) if int(x[:2], 16) == hid), -1) if rng.random() < 0.8 else -1
            comb = bytearray(COMBAT)
            comb[0] = rng.choice([0, 0, 15, 23])
            comb[1], comb[6], comb[0x10] = rng.randrange(2), rng.randrange(12), rng.randrange(2)
            t[0x1E + rng.randrange(84)] = comb[0] or 1
            add('highhandler', hid, [pack(cur, ef0), pack(t, ef)], id=hid, who=1, node=node, removed=rng.choice([0, 1]),
                combat=comb.hex(), fight=1 if hid == 0x44 and rng.random() < 0.5 else 0,
                cells={str(0x6FB5): rng.randrange(2), str(0x6FB9): rng.randrange(256), str(0x6FAD): rng.choice([0, 0x0B]),
                       str(0x6FAE): rng.randrange(40), str(0x6FAF): rng.choice([0, 0x20, 0x28, 8])})


def cone_cases(rng, scale, add, target, levels):
    """highcone: Fear 84, Cone of Cold 92, item power 98 (the cone tpov_00c2:17cf) on a made-up combat map."""
    terrains = [23] * 14 + [0, 1, 5, 10, 26, 27, 30, 31, 36, 40, 50, 56, 60, 62, 64, 65, 0x3B, 0x3C, 0x40]
    for sp in (84, 92, 98):
        for _ in range(30 * scale):
            obst = rng.choice([0.0, 0.05, 0.2])
            cells = bytearray(rng.choice(terrains) if rng.random() < obst else 23 for _i in range(1250))
            cx, cy = rng.randrange(1, 49), rng.randrange(1, 24)
            places, taken = [(cx, cy, 1)], {(cx, cy)}
            for _i in range(rng.choice([2, 3, 5, 8])):
                for _t in range(100):
                    x, y = cx + rng.randint(-6, 6), cy + rng.randint(-6, 6)
                    if 0 <= x < 50 and 0 <= y < 25 and (x, y) not in taken:
                        break
                taken.add((x, y))
                big = rng.random() >= 0.8 and x < 49 and y < 24
                places.append((x, y, rng.choice([2, 3, 4]) if big else 1))
            ax, ay = rng.choice(places[1:])[:2] if rng.random() < 0.8 else (rng.randrange(50), rng.randrange(25))
            if (ax, ay) == (cx, cy):
                ax = cx + 1 if cx < 49 else cx - 1
            caster = creature(rng, levels=levels())
            ts = []
            for _i in places[1:]:
                kw = {'type': rng.choice([0, 0, 0x12, 2])} if sp == 98 else {}
                ts.append(target(**kw))
            add('highroutine', sp, [pack(caster)] + ts, targets=[1], places=places, cells=cells.hex(), aim=[ax, ay],
                linemode=rng.choice([0, 0, 0, 1]), g=[rng.randrange(256), rng.randrange(256)],
                mods=[rng.choice([0, 0, 1, 0xFE]), rng.choice([0, 0, 1, 0xFF])])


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

# ---- lane s106-A: the routines of ids below 65 (kind lowroutine; cotab-spells.md §8) -----------------------------

PARTY_PANEL, RACE_LIMIT, CLASS_RECALC = U_ED + 0x0798, U_ED + 0x3138, 0x3B026  # tpov_00fe:03c6
ARENA_PTR, AREA_PTR, SLOTS, PTRS, REBUILD = 0x6EAC, 0x4FB2, 0x66BD, 0x6D4F, 0x40423
CLOUDS1, CLOUDS2, BODY_COUNT, TERRAIN_CHECK = 0x7575, 0x7579, 0x6EAB, U_E3 + 0x0E47


def low_traps(o):
    """The routines of the low ids call: the party panel tpov_00ed:0798 (display), the race level limit
    tpov_00ed:3138(creature, class) (answered from the case's script 'raceLimit': the classes it stops; logged) and the
    class recalculation tpov_00fe:03c6 (logged; Core's EffectHandlers.LevelStats). DS:6EAC gets an arena of terrain 0
    (the probe tpov_0121:0505 then finds nothing) unless the case sets one."""
    e = o.e
    o.state = {}
    e.trap_ovr(PARTY_PANEL, Emu.ret(4))

    def race(em):
        # (creature, class): Pascal pushes the pointer first, so the class lies lowest; the kind race runs it
        if o.state.get('race'):
            return
        p = (em.arg(4), em.arg(2))
        cls = em.arg(0) & 0xFF
        stop = cls in o.state.get('raceLimit', ())
        o.log.append(['raceLimit', o.ptrs.index(p) if p in o.ptrs else -1, cls])
        em.pop_ret(6, 1 if stop else 0)
    e.trap_ovr(RACE_LIMIT, race)

    def classrecalc(em):
        p = (em.arg(2), em.arg(0))
        o.log.append(['levelStats', o.ptrs.index(p) if p in o.ptrs else -1])
        em.pop_ret(4)
    e.trap_ovr(CLASS_RECALC, classrecalc)
    o.arena = e.alloc(0x4E9)
    e.wb(lin(o.arena), bytes(0x4E9))
    e.set_dsptr(ARENA_PTR, o.arena)
    o.area = e.alloc(0x800)  # the area DS:4FB2 (VM $4B00..): its word +0x1CC ($4BE6) is Fireball's and the bolt's test
    e.wb(lin(o.area), bytes(0x800))
    e.set_dsptr(AREA_PTR, o.area)

    def square(k, ax):
        # tpov_0121:0c32 / 0c5a: on a map case the real routines (the creature's slot square); else the highcone
        # cases' places, or the stand-ins 5 / 7 (Oracle._square)
        stand_in = o._square(k, ax)

        def f(em):
            if o.state.get('map'):
                return
            stand_in(em)
        return f
    e.trap_ovr(U_0121 + 0x0C32, square(0, 5))
    e.trap_ovr(U_0121 + 0x0C5A, square(1, 7))

    def flight(em):
        # tpov_00ed:1aa4(x0, y0, x1, y1, frames, delay): the moving icon; logged on a map case (the bolt's path)
        if o.state.get('map'):
            sb = [(em.arg(k) & 0xFF) - (256 if em.arg(k) & 0x80 else 0) for k in (10, 8, 6, 4)]
            o.log.append(['flight'] + sb)
        else:
            o.log.append(['call', U_ED + 0x1AA4])
        em.pop_ret(12)
    e.trap_ovr(U_ED + 0x1AA4, flight)

    def cone(em):
        # tpov_011c:054a, the cone test (FIGHT_TRAPS answers 1 for the cast's facing): real on a map case
        if o.state.get('map'):
            return
        em.pop_ret(10, 1)
    e.trap_ovr(0x3F9CF, cone)

    def terrain(em):
        # tpov_00e3:0e47(creature, moved): logged on a map case (CotabMovesProgramTests confirms it); else it runs
        if not o.state.get('map'):
            return
        p = (em.arg(4), em.arg(2))
        o.log.append(['terrain', o.ptrs.index(p) if p in o.ptrs else -1, em.arg(0) & 0xFF])
        em.pop_ret(6)
    e.trap_ovr(TERRAIN_CHECK, terrain)

    def draw(em):
        o.log.append(['draw', em.arg(6) & 0xFF, em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0) & 0xFF])
        em.pop_ret(8)
    e.trap_ovr(U_0121 + 0x09DD, draw)
    e.trap_start(0, 0x57F9, Emu.ret(0))
    # tpov_0121:0572(slot, x, y): redraws a slot's cells (Dimension Door's old square); drawing only
    e.trap_ovr(U_0121 + 0x0572, Emu.ret(6))


def cloud_bytes(o, ptrs, cl):
    node = bytearray(0x1E)
    node[0:4] = ptrb(ptrs[cl['caster']])
    for i in range(9):
        node[8 + i] = cl['under'][i]
        node[0x11 + i] = cl['used'][i]
    node[0x1A], node[0x1B], node[0x1C], node[0x1D] = cl['x'] & 0xFF, cl['y'] & 0xFF, cl['index'], cl.get('tried', 0)
    return node


def low_map_setup(o, case, ptrs):
    """A map case: the arena cells, the creatures on their slots (DS:66BD + 4k, pointers DS:6D4F + 4k, the grid rebuilt
    by tpov_0121:03e7), the cloud lists DS:7575 / DS:7579, the area word $4BE6; else an empty arena and lists."""
    e = o.e
    # the highroutine cases point DS:6EAC and DS:4FB2 at their own blocks: back to these (map_spell_cases run later)
    e.set_dsptr(ARENA_PTR, o.arena)
    e.set_dsptr(AREA_PTR, o.area)
    for off in (CLOUDS1, CLOUDS2):
        e.wb(e.ds(off), b'\0\0\0\0')
    e.set_dsb(BODY_COUNT, 0)
    e.wb(lin(o.area) + 0x1CC, struct.pack('<H', case.get('area1cc', 1)))
    if 'cells' not in case:
        o.state.pop('map', None)
        e.wb(lin(o.arena), bytes(0x4E9))
        return
    o.state['map'] = True
    e.wb(lin(o.arena), bytes(7) + bytes.fromhex(case['cells']))
    places = case['places']
    for k, (x, y, size) in enumerate(places, 1):
        e.wb(e.ds(SLOTS + 4 * k), [x & 0xFF, y & 0xFF, k, size])
        e.wb(e.ds(PTRS + 4 * k), ptrb(ptrs[k - 1]))
    e.set_dsb(SLOTS + 3, len(places) + 1)
    e.wb(e.ds(SLOTS + 4 * (len(places) + 1)), [0, 0, 0, 0])
    e.wb(e.ds(PTRS + 4 * (len(places) + 1)), b'\0\0\0\0')
    e.call(REBUILD)
    bodies = case.get('bodies', [])
    for k, (who, bx, by, terr) in enumerate(bodies, 1):
        e.wb(e.ds(0x6E6C + 7 * k), ptrb(ptrs[who]) + bytes([bx, by, terr]))
    e.set_dsb(BODY_COUNT, len(bodies))
    for head, key in ((CLOUDS1, 'clouds1'), (CLOUDS2, 'clouds2')):
        prev = None
        for cl in case.get(key, []):
            p = e.alloc(0x1E)
            e.wb(lin(p), cloud_bytes(o, ptrs, cl))
            if prev is None:
                e.set_dsptr(head, p)
            else:
                e.wb(lin(prev) + 4, ptrb(p))
            prev = p


def low_map_after(o, case, ptrs, res):
    e = o.e
    if 'cells' not in case:
        return
    res['cells'] = e.rb(lin(o.arena) + 7, 1250).hex()
    for head, key in ((CLOUDS1, 'clouds1'), (CLOUDS2, 'clouds2')):
        out = []
        off, seg = e.dsw(head), e.dsw(head + 2)
        while (off, seg) != (0, 0) and len(out) < 32:
            b = e.rb(seg * 16 + off, 0x1E)
            c = struct.unpack('<HH', b[0:4])
            who = (c[1], c[0])
            out.append({'caster': ptrs.index(who) if who in ptrs else -1, 'x': b[0x1A], 'y': b[0x1B],
                        'index': b[0x1C], 'tried': b[0x1D], 'under': list(b[8:0x11]), 'used': list(b[0x11:0x1A])})
            off, seg = struct.unpack('<HH', b[4:8])
        res[key] = out
    n = e.dsb(TCOUNT)
    tl = []
    for i in range(n):
        p = e.dsptr(TLIST + 4 * i)
        tl.append(ptrs.index(p) if p in ptrs else -1)
    res['targetsAfter'] = tl
    # the slots after (DS:66BD + 4k: x, y, size +3), for Dimension Door's move
    res['slots'] = [list(e.rb(e.ds(SLOTS + 4 * k), 4)) for k in range(1, len(case['places']) + 1)]
    o.state.pop('map', None)


# Curse's handlers (DS:6FC4 + 4·(id − 1)) of the effects these spells add that differ from PoR's: Mirror Image 0x1C
# (tpov_0064:073f), Animated 0x20 (tpov_0064:089e)
LOW_HANDLERS = {0x1C: 0x10626, 0x20: 0x10785}


def low_handler_cases(rng, scale, add):
    for _ in range(30 * scale):
        c = creature(rng)
        param = rng.randrange(1, 5) << 4 | rng.randrange(0, 13)
        if rng.random() < 0.2:
            param = rng.choice([0x01, 0x10, 0x11, 0x20, 0x40])
        ef = [effect(0x1C, rng.randrange(1, 30), param, 1)]
        if rng.random() < 0.4:
            ef.insert(0, effect(rng.choice([0x01, 0x35, 0x0C]), 5, 3))
        add('lowroutine-handler', 0, [pack(c, ef)], handler=0x1C, node=len(ef) - 1, removed=0,
            cells=[rng.choice([0, 0, 15, 32]), rng.choice([0, 0, 1]), 0])
    for _ in range(20 * scale):
        lv, old = [0] * 8, [0] * 8
        lv[rng.choice([2, 0, 5])] = rng.randrange(0, 12)
        if rng.random() < 0.5:
            old[2] = rng.randrange(1, 12)
        c = creature(rng, levels=lv, old=old, atchange=rng.choice([0, 0, 3, 9]), npc=rng.choice([0xB3, 0xB2, 0x80, 0]),
                     status=rng.choice([1, 1, 0]), inplay=rng.choice([1, 0]))
        c[0x74] = rng.choice([7, 7, 1, 2])  # human for the old class test tpov_00fe:13d1
        ef = [effect(0x20, 0, rng.randrange(256), 1)]
        add('lowroutine-handler', 0, [pack(c, ef)], handler=0x20, node=0, removed=rng.choice([0, 1]),
            cells=[0, 0, rng.choice([0, 0, 1])])


MAP_TERRAINS = [23] * 14 + [0, 0x1C, 0x1E, 0x1F, 1, 5, 10, 26, 27, 30, 31, 36, 40, 50, 56, 60, 62, 64, 65, 0x3B]


def low_world(rng, n, near=2):
    """An aimed square and n creatures around it (slot k = creature k − 1, size 1 mostly), cells mostly 23."""
    if rng.random() < 0.15:
        ax, ay = rng.choice([0, 1, 48, 49]), rng.choice([0, 1, 23, 24])
    else:
        ax, ay = rng.randrange(2, 48), rng.randrange(2, 23)
    obst = rng.choice([0.05, 0.2, 0.4])
    cells = bytearray(rng.choice(MAP_TERRAINS) if rng.random() < obst else 23 for _ in range(1250))
    places, taken = [], set()
    for _ in range(n):
        for _t in range(200):
            x, y = ax + rng.randint(-near, near), ay + rng.randint(-near, near)
            if 0 <= x < 50 and 0 <= y < 25 and (x, y) not in taken:
                break
        taken.add((x, y))
        places.append([x, y, 1 if rng.random() < 0.9 or x >= 49 or y >= 24 else rng.choice([2, 3])])
    return (ax, ay), cells, places


def low_cloud(rng, caster, x, y, index, ncells):
    return {'caster': caster, 'x': x, 'y': y, 'index': index, 'tried': rng.choice([0, 0, 0, 1]),
            'under': [rng.choice([23, 23, 0x1F, 0x1E, rng.randrange(66)]) for _ in range(9)],
            'used': [rng.choice([0, 1, 1]) if i < ncells else rng.choice([0, 1]) for i in range(9)]}


def low_map_cases(rng, scale, add, caster, target, eff):
    from_dir = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, 0)]
    cells1, cells2 = [8, 2, 3, 4], [8, 0, 1, 2, 3, 4, 5, 6, 7]
    # 34 Stinking Cloud: the new node on the first list, its cells, the terrain under each, the terrain checks
    for _ in range(40 * scale):
        n = rng.randint(1, 6)
        (ax, ay), cells, places = low_world(rng, n, near=rng.choice([1, 2]))
        clouds = []
        for _i in range(rng.choice([0, 0, 1, 2, 3])):
            cx, cy = ax + rng.randint(-1, 1), ay + rng.randint(-1, 1)
            cl = low_cloud(rng, rng.choice([0, 0, rng.randrange(n)]), cx, cy, rng.randrange(3), 4)
            clouds.append(cl)
            for i, d in enumerate(cells1):
                dx, dy = from_dir[d]
                if cl['used'][i] and 0 <= cx + dx < 50 and 0 <= cy + dy < 25 and rng.random() < 0.8:
                    cells[(cy + dy) * 50 + cx + dx] = 0x1E
        bodies = []
        for k in range(rng.choice([0, 0, 1, 2])):
            bx, by = ax + rng.randint(0, 1), ay + rng.randint(0, 1)
            if 0 <= bx < 50 and 0 <= by < 25:
                cells[by * 50 + bx] = 0x1F
                bodies.append([rng.randrange(n), bx, by, rng.choice([23, 0x1E, 5])])
        cs = [caster()] + [target(eff(n=rng.choice([0, 0, 1]))) for _i in range(n - 1)]
        add('lowroutine', 34, cs, targets=[], aim=[ax & 0xFF, ay & 0xFF], cells=bytes(cells).hex(), places=places,
            clouds1=clouds, bodies=bodies)
    # 41, 46 Dispel Magic with clouds on and around the aimed square (both lists; the casters carry 0x28 / 0x5B)
    for sp in (41, 46):
        for _ in range(16 * scale):
            n = rng.randint(1, 4)
            (ax, ay), cells, places = low_world(rng, n)
            ax, ay = max(2, min(47, ax)), max(2, min(22, ay))
            effs = [[] for _i in range(n)]
            lists = {'clouds1': [], 'clouds2': []}
            for key, cls, tid, terr in (('clouds1', cells1, 0x28, 0x1E), ('clouds2', cells2, 0x5B, 0x1C)):
                for _i in range(rng.choice([0, 1, 2])):
                    who = rng.randrange(n)
                    idx = rng.randrange(3)
                    cx, cy = ax + rng.randint(-2, 2), ay + rng.randint(-2, 2)
                    cl = low_cloud(rng, who, cx, cy, idx, len(cls))
                    lists[key].append(cl)
                    for i, d in enumerate(cls):
                        dx, dy = from_dir[d]
                        if cl['used'][i] and 0 <= cx + dx < 50 and 0 <= cy + dy < 25:
                            cells[(cy + dy) * 50 + cx + dx] = terr
                    if rng.random() < 0.8:
                        effs[who].append(effect(tid, rng.randrange(1, 10), idx << 4 | rng.randrange(1, 12), 1))
            cs = []
            for i in range(n):
                lv = [0] * 8
                lv[5] = rng.randrange(0, 14)
                old = [0] * 8
                if rng.random() < 0.3:
                    old[5] = rng.randrange(1, 10)
                cs.append(pack(creature(rng, levels=lv, old=old, race=rng.choice([7, 7, 1])), effs[i]))
            nt = rng.choice([0, 1, 1, 2])
            add('lowroutine', sp, cs, targets=list(range(nt)), aim=[ax, ay], cells=bytes(cells).hex(), places=places,
                g=[rng.randrange(256), rng.randrange(256)], **lists)
    # 51 Lightning Bolt, 60: the bolt from the aimed square away from the caster (creature 0 on slot 1, the current
    # character), walls (move cost 0xFF: 1, 10, 32) to rebound from when $4BE6 = 1, rough ground (26, 60), cells off
    for sp in (51, 60):
        for _ in range(30 * scale):
            n = rng.randint(2, 7)
            (ax, ay), cells, places = low_world(rng, n, near=rng.choice([2, 3]))
            for i in range(1250):
                if rng.random() < rng.choice([0.05, 0.15]):
                    cells[i] = rng.choice([1, 10, 32, 26, 60, 0, 23])
            # the caster at 1..4 squares from the aim (places[0] is the caster's square)
            for _t in range(50):
                cx, cy = ax + rng.randint(-4, 4), ay + rng.randint(-4, 4)
                if (cx, cy) != (ax, ay) and 0 <= cx < 50 and 0 <= cy < 25 and [cx, cy] not in [p[:2] for p in places[1:]]:
                    break
            places[0] = [cx, cy, 1]
            # most creatures along the bolt's way (aim + k·(aim − caster)), a wall across it now and then
            dx, dy = ax - cx, ay - cy
            taken = {(cx, cy)}
            for i in range(1, n):
                if rng.random() < 0.8:
                    k = rng.randrange(0, 8)
                    px, py = ax + dx * k // max(1, max(abs(dx), abs(dy))), ay + dy * k // max(1, max(abs(dx), abs(dy)))
                    px, py = px + rng.choice([0, 0, 0, 1, -1]), py + rng.choice([0, 0, 0, 1, -1])
                    if 0 <= px < 50 and 0 <= py < 25 and (px, py) not in taken:
                        places[i] = [px, py, 1]
                taken.add(tuple(places[i][:2]))
            if rng.random() < 0.6:
                k = rng.randrange(2, 9)
                m = max(1, max(abs(dx), abs(dy)))
                for wx, wy in ((ax + dx * k // m, ay + dy * k // m), (ax + dx * k // m + 1, ay + dy * k // m)):
                    if 0 <= wx < 50 and 0 <= wy < 25 and (wx, wy) not in taken:
                        cells[wy * 50 + wx] = rng.choice([1, 10, 32])
            cs = [caster(hp=200, hpmax=200)] + [target(eff(n=rng.choice([0, 0, 1])), hpmax=rng.randrange(5, 60))
                                               for _i in range(n - 1)]
            add('lowroutine', sp, cs, targets=[], aim=[ax & 0xFF, ay & 0xFF], cells=bytes(cells).hex(), places=places,
                area1cc=rng.choice([0, 1, 1]))
    # 47, 64 Fireball: $4BE6 = 0 rebuilds the target list around the aimed square (tpov_011c:08d8, range 2)
    for sp in (47, 64):
        for _ in range(14 * scale):
            n = rng.randint(1, 7)
            (ax, ay), cells, places = low_world(rng, n, near=3)
            cs = [caster()] + [target(eff(n=rng.choice([0, 0, 1])), hpmax=rng.randrange(5, 60)) for _i in range(n - 1)]
            ts = rng.sample(range(n), rng.randint(0, n))
            add('lowroutine', sp, cs, targets=ts, aim=[ax & 0xFF, ay & 0xFF], cells=bytes(cells).hex(), places=places,
                area1cc=rng.choice([0, 0, 1, 2]))


def map_spell_cases(rng, scale, add):
    """83 Dimension Door and 91 Cloud Kill (lowroutine map cases, DS:4FD3 = 5): the caster is creature 0 on slot 1."""
    from_dir = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, 0)]
    cells1, cells2 = [8, 2, 3, 4], [8, 0, 1, 2, 3, 4, 5, 6, 7]

    def caster(**kw):
        lv = [0] * 8
        for k in rng.sample(range(8), rng.choice([1, 1, 2])):
            lv[k] = rng.randrange(1, 16)
        return creature(rng, levels=lv, **kw)

    def clouds(n, ax, ay, cells, spread):
        lists = {'clouds1': [], 'clouds2': []}
        for key, cls, terr in (('clouds1', cells1, 0x1E), ('clouds2', cells2, 0x1C)):
            for _i in range(rng.choice([0, 0, 1, 2, 3])):
                cx, cy = ax + rng.randint(-spread, spread), ay + rng.randint(-spread, spread)
                cl = low_cloud(rng, rng.choice([0, 0, rng.randrange(n)]), cx, cy, rng.randrange(3), len(cls))
                cl['under'] = [rng.choice([23, 23, 0x1F, 0x1E, 0x1C, rng.randrange(66)]) for _ in range(9)]
                lists[key].append(cl)
                for i, d in enumerate(cls):
                    dx, dy = from_dir[d]
                    if cl['used'][i] and 0 <= cx + dx < 50 and 0 <= cy + dy < 25 and rng.random() < 0.85:
                        cells[(cy + dy) * 50 + cx + dx] = terr
        return lists

    # 91 Cloud Kill: the new node on the second list, the nine cells, the terrain under each (clouds of both lists,
    # bodies), the terrain checks (big creatures over several cells)
    for _ in range(40 * scale):
        n = rng.randint(1, 6)
        (ax, ay), cells, places = low_world(rng, n, near=rng.choice([1, 2]))
        lists = clouds(n, ax, ay, cells, 1)
        bodies = []
        for k in range(rng.choice([0, 0, 1, 2])):
            bx, by = ax + rng.randint(-1, 1), ay + rng.randint(-1, 1)
            if 0 <= bx < 50 and 0 <= by < 25:
                cells[by * 50 + bx] = 0x1F
                bodies.append([rng.randrange(n), bx, by, rng.choice([23, 0x1E, 0x1C, 5])])
        cs = [pack(caster(), [effect(0x5B, 3, rng.randrange(256), 1)] if rng.random() < 0.3 else [])]
        cs += [pack(creature(rng)) for _i in range(n - 1)]
        add('lowroutine', 91, cs, targets=[], aim=[ax & 0xFF, ay & 0xFF], cells=bytes(cells).hex(), places=places,
            bodies=bodies, fight=1, **lists)
    # 83 Dimension Door: the caster (slot 1) held or drained (0x3A) by creatures next to it (0x90 / 0x8B, param the
    # holder's victim slot; removal flag 1 as the hug and the engulf add them (tpov_008d:480c / :4032), so the removal
    # runs their handlers tpov_008d:46fc / :45c6, which free the victim), then moved to the aimed square: free, taken,
    # off the map, a wall, a cloud
    for _ in range(40 * scale):
        n = rng.randint(1, 6)
        (cx, cy), cells, places = low_world(rng, n, near=1)
        size = rng.choice([1, 1, 1, 2, 3])
        if cx >= 48 or cy >= 23:
            size = 1
        places[0] = [cx, cy, size]
        for i in range(1, n):
            if places[i][:2] == [cx, cy]:
                places[i] = [min(49, cx + 2), cy, 1]
        lists = clouds(n, cx, cy, cells, 4)
        kind = rng.choice(['free', 'free', 'taken', 'off', 'wall', 'cloud', 'any'])
        for _t in range(100):
            ax, ay = rng.randrange(0, 50), rng.randrange(0, 25)
            if abs(ax - cx) < 12 and abs(ay - cy) < 8:
                break
        if kind == 'taken' and n > 1:
            ax, ay = places[rng.randrange(1, n)][:2]
        elif kind == 'off':
            ax, ay = rng.choice([(ax, ay), (49, ay), (ax, 24), (-1 & 0xFF, ay)])
            if 0 <= ax < 50 and 0 <= ay < 25:
                cells[ay * 50 + ax] = 0
        elif kind == 'wall':
            cells[ay * 50 + ax] = rng.choice([1, 10, 32])
        elif kind == 'cloud':
            cells[ay * 50 + ax] = rng.choice([0x1C, 0x1E])
        elif kind == 'free':
            cells[ay * 50 + ax] = 23
        ef0 = [effect(0x3A, 0, 0xFF, 0)] if rng.random() < 0.75 else []
        if rng.random() < 0.2:
            ef0.insert(0, effect(rng.choice([0x0D, 0x01, 0x22]), 5, 3, 0))
        cs = [pack(caster(size=size), ef0)]
        for i in range(1, n):
            ef = []
            for eid in rng.sample([0x90, 0x8B, 0x01], rng.choice([0, 1, 1, 2, 3])):
                ef.append(effect(eid, rng.randrange(0, 200), rng.choice([1, 1, 1, rng.randrange(0, n + 2)]), int(eid != 0x01)))
            cs.append(pack(creature(rng), ef))
        add('lowroutine', 83, cs, targets=rng.choice([[], [0]]), aim=[ax & 0xFF, ay & 0xFF], cells=bytes(cells).hex(),
            places=places, fight=1, **lists)


def pick_cases(rng, scale, add):
    """The budget pick (tpov_008d:2231, mode 5) of 79 Faerie Fire and 81 Charm Monsters, player and AI: the caster
    (creature 0) and up to 8 others of all sizes and level bytes, aimed in a random order with repeats."""
    for sp in (79, 81):
        for ai in (0, 1):
            for _ in range(30 * scale):
                n = rng.randint(1, 9)
                cs = []
                for i in range(n):
                    lv = None
                    if i == 0:
                        lv = [0] * 8
                        # casting class 1 (druid spells) goes by the ranger level − 7; no cleric / magic-user level → 6
                        lv[rng.choice([0, 4, 4, 4, 5])] = rng.choice([0, 1, 3, 8, 9, 10, 11, 12, 14])
                    c = creature(rng, levels=lv, size=rng.choice([1, 1, 1, 2, 3, 4, 0, 5]),
                                 hd=rng.choice([0, 1, 2, 3, 4, 7, 0x80, 0xFF, rng.randrange(256)]))
                    cs.append(pack(c))
                aims = [rng.randrange(n) for _i in range(rng.randint(0, 14))]
                if rng.random() < 0.5:
                    aims.append(-1)
                places = [[rng.randrange(50), rng.randrange(25)] for _i in range(n)]
                add('pick', sp, cs, ai=ai, aims=aims, places=places, fight=1)


def race_cases(rng, scale, add):
    """The race level limit tpov_00ed:3138(creature, class): races 0..7, the limits' levels and Strength around 17."""
    for _ in range(300 * scale):
        c = creature(rng, race=rng.choice([1, 2, 3, 4, 5, rng.randrange(8)]))
        cls = rng.choice([0, 2, 2, rng.randrange(8)])
        c[0x109 + cls] = rng.choice([4, 5, 6, 7, 8, 9, 0, 0xFF, rng.randrange(256)])
        c[0x11] = rng.choice([16, 17, 17, 18, rng.randrange(3, 26)])
        add('race', 0, [pack(c)], cls=cls)


LOW_POOL = [0x0C, 0x0E, 0x26, 0x92, 0x35, 0x37, 0x21, 0x2A, 0x27, 0x0B, 0x01, 0x16, 0x24, 0x44, 0x22, 0x2B, 0x2C,
            0x1F, 0x32, 0x39]


def low_routine_cases(rng, scale, add):
    def eff(pool=LOW_POOL, n=None):
        k = rng.choice([0, 1, 1, 2, 3]) if n is None else n
        return [effect(x, rng.randrange(0, 60), rng.choice([0xFF, rng.randrange(0, 0x80), rng.randrange(0, 16)]),
                       rng.choice([0, 1])) for x in rng.sample(pool, k)]

    def target(ef=None, it=None, **kw):
        ef = eff() if ef is None else ef
        it = [item(rng) for _ in range(rng.choice([0, 0, 1, 2]))] if it is None else it
        return pack(creature(rng, **kw), ef, it)

    def caster(**kw):
        lv = [0] * 8
        for k in rng.sample(range(8), rng.choice([1, 1, 2])):
            lv[k] = rng.randrange(1, 16)
        return pack(creature(rng, levels=lv, **kw))

    def one(sp, ts, n_cases=1, **kw):
        for _ in range(n_cases * scale):
            t = ts()
            add('lowroutine', sp, [caster()] + t, targets=list(range(1, len(t) + 1)),
                g=[rng.randrange(256), rng.randrange(256)], **kw)

    # 21 Sleep: the cost by the level byte +0xE5, the race +0x74 for 5, animated (status 1) or asleep (0x35) leave
    for _ in range(16 * scale):
        ts = []
        for _i in range(rng.randint(1, 5)):
            ef = [effect(0x35, 5)] if rng.random() < 0.2 else eff(n=rng.choice([0, 0, 1]))
            ts.append(target(ef, hd=rng.choice([0, 1, 2, 3, 4, 5, 5, 6, 9, 0x80, 0xFF]),
                             race=rng.choice([0, 0, 1, 3]), status=rng.choice([0, 0, 0, 1, 4])))
        add('lowroutine', 21, [caster()] + ts, targets=list(range(1, len(ts) + 1)),
            g=[rng.randrange(256), rng.randrange(256)])
    # 23, 49, 94 Hold Person (tpov_00c2:2444 → :1b24): 1..4 targets, type +0x11A / size +0xDE above 1
    for sp in (23, 49, 94):
        for _ in range(12 * scale):
            n = rng.choice([1, 1, 2, 3, 4])
            ts = [target(type=rng.choice([0, 0, 1, 2, 5]), size=rng.choice([0, 1, 1, 2])) for _i in range(n)]
            add('lowroutine', sp, [caster()] + ts, targets=list(range(1, n + 1)))
    one(32, lambda: [target()], 10)  # Mirror Image
    # 35 Strength: classes current or old (above the level at the change +0xE6); every case has a gain
    for _ in range(24 * scale):
        lv, old = [0] * 8, [0] * 8
        for k in rng.sample([0, 2, 5, 6, 3, 4], rng.choice([1, 1, 2])):
            if rng.random() < 0.7:
                lv[k] = rng.randrange(1, 12)
            else:
                old[k] = rng.randrange(1, 12)
        at = rng.choice([0, 0, 3, 8])
        if not any(lv[k] > 0 or old[k] > at for k in (0, 2, 5, 6)):
            lv[rng.choice([0, 2, 5, 6])] = rng.randrange(1, 10)
        t = creature(rng, levels=lv, old=old, atchange=at, abil={0: rng.choice([3, 10, 15, 16, 17, 18, 18])},
                     exc=rng.choice([0, 0, 30, 90, 100]))
        add('lowroutine', 35, [caster(), pack(t, eff(n=rng.choice([0, 0, 1])))], targets=[1])
    # 36, 90 Animate Dead: the creature list with dead (status 6) creatures of type 0, outside a fight
    for sp in (36, 90):
        for _ in range(12 * scale):
            cs = [caster()]
            for _i in range(rng.randint(1, 6)):
                cs.append(target(status=rng.choice([6, 6, 6, 0, 1]), type=rng.choice([0, 0, 0, 1, 4]),
                                 npc=rng.choice([0, 0x80, 0xB3, 0x40]), hostile=rng.choice([0, 1, 2])))
            add('lowroutine', sp, cs, targets=[1])
    one(39, lambda: [target(eff([0x22, 0x2B, 0x2C, 0x1F, 0x32, 0x39, 0x37], rng.randint(0, 4)))], 12)  # Cure Disease
    # 41, 46 Dispel Magic: effects with a level in the param's low nibble; the first target read each time
    for sp in (41, 46):
        for _ in range(16 * scale):
            n = rng.choice([1, 1, 2, 3])
            ts = [target(eff(n=rng.randint(0, 4))) for _i in range(n)]
            add('lowroutine', sp, [caster()] + ts, targets=list(range(1, n + 1)), g=[rng.randrange(256), rng.randrange(256)])
    # 43, 89 Remove Curse: effect 0x24, cursed items (+0x36), kinds above 0x7F
    for sp in (43, 89):
        for _ in range(12 * scale):
            its = []
            for _i in range(rng.randint(0, 3)):
                b = bytearray.fromhex(item(rng, kind=rng.choice([0, 0x80, 0x86, 0x88, 0x8C, 5]),
                                           power=rng.choice([0, 1, 0x0C, 0x26])))
                b[0x36] = rng.choice([0, 0, 1, 0x80])
                its.append(bytes(b).hex())
            ef = eff([0x24, 0x0C, 0x26, 0x0E, 0x01], rng.choice([0, 1, 1, 2]))
            add('lowroutine', sp, [caster(), target(ef, its)], targets=[1])
    # 56 Restoration: drained levels +0xE7, drained HP +0xE8, the race limit scripted
    for _ in range(20 * scale):
        lv = [0] * 8
        for k in rng.sample(range(8), rng.choice([0, 1, 1, 2, 3])):
            lv[k] = rng.choice([rng.randrange(1, 14), 13, 14, 0x80])
        sure = rng.choice([0, 2, 5, 6])  # a class the race allows with a threshold: the no-class path is [?]
        lv[sure] = rng.randrange(1, 11)
        c = creature(rng, levels=lv)
        c[0xE7] = rng.choice([0, 1, 1, 2, 3])
        c[0xE8] = rng.randrange(0, 40)
        c[0x127:0x12B] = struct.pack('<I', rng.choice([0, 1000, 50000, 2000000, 20000000]))
        script = {'raceLimit': [k for k in rng.sample(range(8), rng.choice([0, 0, 1, 2])) if k != sure]}
        add('lowroutine', 56, [caster(), pack(c, eff(n=0))], targets=[1], script=script)
    for sp in (58, 62):  # the heals 2d8 + 1 and 2d4 + 2 (tpov_00e3:23d5, no rot test)
        for _ in range(12 * scale):
            hpmax = rng.randrange(5, 60)
            t = target(eff([0x32, 0x37, 0x01], rng.choice([0, 1])), hpmax=hpmax,
                       hp=rng.choice([0, 1, hpmax, rng.randrange(0, hpmax + 1)]),
                       status=rng.choice([0, 0, 1, 4, 5, 6]), inplay=rng.choice([1, 1, 0]))
            add('lowroutine', sp, [caster(), t], targets=[1])
        add('lowroutine', sp, [caster()], targets=[])
    low_map_cases(rng, scale, add, caster, target, eff)
    for _ in range(12 * scale):  # 59: Strength 21 (effect 0x92, 1d4 × 10 + 40 minutes)
        t = creature(rng, abil={0: rng.choice([3, 15, 18, 19, 20, 17])}, excp=rng.choice([0, 50, 100]))  # 21 up: [?]
        add('lowroutine', 59, [caster(), pack(t, eff([0x92, 0x26, 0x0C], rng.choice([0, 0, 1])))], targets=[1])


def main(argv):
    only = None
    if '--only' in argv:  # one kind into its own fixture (the other kinds' cases are made and dropped)
        i = argv.index('--only')
        only = argv[i + 1]
        argv = argv[:i] + argv[i + 2:]
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = Oracle(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    rng = random.Random(20261203)
    cases = make_cases(rng, scale)
    if only:
        cases = [c for c in cases if c['kind'] == only]
    out = []
    for i, c in enumerate(cases):
        c['seed'] = o.fresh(rng)
        try:
            c['result'] = o.run(c)
        except Exception as x:
            raise RuntimeError('case %d %s %d: %s' % (i, c['kind'], c['spell'], x)) from x
        out.append(c)
    with open(argv[2], 'w') as f:
        head = {'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/cotab_spell_oracle.py)'}
        if only in ('playercone', 'selfcone'):  # DS:0A12.. read past the four 8-byte side tables by an unset direction (0..255)
            head['sideTables'] = bytes(o.e.dsb(0x0A12 + i) for i in range(0x118)).hex()
            # DS:2696 / 269F, the two 9-entry step tables, read with any byte by a cone aimed at the caster's square
            head['dirTables'] = bytes(o.e.dsb(0x2696 + i) for i in range(0x110)).hex()
        json.dump({**head, 'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases' % len(out))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
