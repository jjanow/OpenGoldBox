#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the spell unit tpov_0113 run by the program itself under unicorn (por_emu.py) on
made-up characters, for GoldBox.Core's SotsbSpell*Tests (docs/re/sotsb-spells.md).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    sotsb_cast_oracle.py GAMEDIR OUT.json [N]

N scales the number of cases per kind (default 1). Kinds:
The effect handler table DS:87E6 is built first (tpov_00a4:3969, as sotsb_handler_oracle.py), so the routines' effect
adds run their class-9 handlers.
- table: after the routine-table builder tpov_0113:67a1 (OVR 0x32DEC): the spell table DS:449D + 16·id (ids 1..117),
  the names DS:348B + 35·id, the routine table DS:8A8E + 4·id (ids 0..117, each the routine's tpov_0113 offset through
  its overlay stub) and the learn table DS:5851 + 11·level + k (levels 1..7, k 1..11).
- cancast: tpov_0113:0000(creature, id, scroll) with DS:67E7 = 0 or 5 (a fight): 1 or 0.
- level: the casting level tpov_0151:2e86(id) on DS:7D38 with DS:8D99 (an item casts) 0 or 1, the range
  tpov_0113:0ee1(id) and the duration tpov_0113:0f97(id) (its dice tpov_0145:11c6 on RandSeed DS:599C: seed before
  and after).
- list: tpov_0113:0b3e(mode) for modes 0, 1, 4, 5 on DS:7D38 (75 memorised slots +0x1E, the book +0x70 + id, the
  mage slot bytes +0x147..+0x14D): the answer, the ids DS:60E9 and counts DS:5D00 (126 each) and the node list DS:5CFC
  (text, heading flag +0x29).
- cast: the cast tpov_0113:1403(spell, ai, announce, var done) outside a fight (DS:67E7 = 0) on a party list DS:7D3C
  (link +0x19D) with DS:7D38 the caster, the routines of the table run for real. Trapped and logged: the text and
  window routines (root:575d, root:1ee9, root:5ff7, root:7e60, tpov_0151:173f / :185c / :16e3 / :1827 / :3031), the
  yes/no tpov_016b:1885 (answered from the case), the member pick tpov_0151:36a2 (answered from the case: a list
  index or none); the recalculation tpov_0151:2141 runs. Out: done, the records' changed bytes, their effect lists
  (9-byte nodes at +0xFB, link +5), DS:8D87, the target list DS:8C66 / DS:8C67 + 4·k, RandSeed after, the log.
- routine: each DS:8A8E routine called alone outside a fight (routine()), with an area block at DS:67CA whose
  +0x6E0 / +0x6E2 / +0x6E4 are the case's mods ($7F70..$7F72: the touch roll's side modifiers, the recalculation's
  party movement) and the touch roll's display tpov_019a:0939 trapped.
Output holds only the program's answers and the made-up records (no game text but the spell names of the table kind,
which stay in the private fixture).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX, UC_X86_REG_EFLAGS  # noqa: E402

REC, EFFECT, ITEM = 0x1B7, 9, 0x43
U113, U151, U145, U16B = 0x2C64B, 0x38151, 0x35DE8, 0x3D1D3
BUILD = U113 + 0x67A1
HANDLERS = 0x14634  # tpov_00a4:3969, the effect handler table DS:87E6 (sotsb_handler_oracle.py)
HANDLER_TABLE = 0x87E6
ROUND = 0x8DC7  # the round counter (the breath's param reset)
CANCAST, LIST, RANGE, DURATION, CAST = U113 + 0x0000, U113 + 0x0B3E, U113 + 0x0EE1, U113 + 0x0F97, U113 + 0x1403
LEVEL = U151 + 0x2E86
SPELLS, NAMES, ROUTINES, LEARN = 0x449D, 0x348B, 0x8A8E, 0x5851
CURRENT, HEAD, MODE, ITEMUSE, SEED = 0x7D38, 0x7D3C, 0x67E7, 0x8D99, 0x599C
IDS, COUNTS, NODES = 0x60E9, 0x5D00, 0x5CFC
REMEMBERED, TCOUNT, TLIST, SPELL, MULTI = 0x8D87, 0x8C66, 0x8C67, 0x87D8, 0x87DD
GETMEM, FREEMEM = 0xC8F9, 0xC911
# display / window routines: (START offset or OVR offset, argument bytes)
START_TRAPS = {0x575D: 12, 0x1EE9: 8, 0x5FF7: 0, 0x7E60: 2}
OVR_TRAPS = {U151 + 0x173F: 12, U151 + 0x185C: 10, U151 + 0x16E3: 4, U151 + 0x1827: 0, U151 + 0x3031: 0}
YESNO, MEMBER = U16B + 0x1885, U151 + 0x36A2
LETTERS = U16B + 0x03C9  # tpov_016b:03c9(var extended, 0, 0, 15, 10, 13, words, prompt): a word's letter (s157)
U19A = 0x431CE
U18B = 0x417D0
# the fight kind: the combat map (sotsb_ai_oracle.py's place): arena [DS:86CE] + 7 (50 × 25), the grid DS:8093, the slot
# table DS:7EDF + 4·k (x, y, 0, size; count DS:7EE2), the creature pointers DS:8571 + 4·k, the bodies DS:868E + 7·k
# (count DS:86CD), the cloud lists DS:8D91 / 8D95 / 8D8D, the aim DS:8D8B / 8D8C
ARENA_PTR, GRID, SLOTS, POINTERS, BODIES, BODY_COUNT = 0x86CE, 0x8093, 0x7EDF, 0x8571, 0x868E, 0x86CD
CLOUDS, AIM_X, AIM_Y, W, H = (0x8D91, 0x8D95, 0x8D8D), 0x8D8B, 0x8D8C, 50, 25
U13C = 0x339C1
FIGHT_TRAPS = {U18B + 0x0959: 8,  # the map redraw tpov_018b:0959(direction, ?, y, x)
               U151 + 0x1A11: 2,  # the delay tpov_0151:1a11(tenths)
               U18B + 0x04F2: 6,  # the view centred tpov_018b:04f2 (display)
               U151 + 0x270F: 10,  # the effect message with the creature's flash tpov_0151:270f(text, flag, creature)
               U151 + 0x1A5E: 12,  # the missile tpov_0151:1a5e (display)
               U151 + 0x0C8F: 4,  # the panel redrawn tpov_0151:0c8f(creature) (the breath)
               U18B + 0x0AB9: 10}  # the icon turned tpov_018b:0ab9(0, 1, direction, creature) (the breath)
FIGHT_START_TRAPS = {0x35A3: 16, 0x3CC4: 0, 0xBA2E: 2,  # the body placement's drawing (tpov_018b:0deb)
                     0x600E: 8}  # a window cleared (the blast handler tpov_00a4:30b1)
CLOCK = 0x2BA0D  # tpov_010c:033b(unit, count): the clock and the effect timeout tpov_010c:0000 (s157)
NUMBER = U13C + 0x02CC  # tpov_013c:02cc(10, prompt, 50): a number typed (Delayed Blast Fireball's delay)
FIGHT_IDS = [34, 47, 51, 60, 64, 79, 81, 83, 91, 115, 23, 49, 94,
             20, 84, 92, 116, 68, 113,  # appended s156 (lane V3): the earlier cases keep their draws
             9, 10, 12, 13, 15, 21, 27, 28, 56, 70, 73, 76, 82, 86, 93, 96, 110, 111, 112, 114, 117]
# the touch roll's display tpov_019a:0939(modifier, AC, THAC0, text)
OVR_TRAPS[U19A + 0x0939] = 10
AREA = 0x67CA  # far pointer to the area block: +0x6E0 / +0x6E2 the side modifiers ($7F70 / $7F71), +0x6E4 the party
# movement modifier ($7F72) the recalculation tpov_0151:2141 reads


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
        self.e = e = Emu(exe, ovr)
        # the unit offsets above are checked against the stubs: each must fall inside a unit
        for off in (CANCAST, LEVEL, YESNO):
            e.unit_linear(off)
        self.log = []
        self.pick_case, self.pick_trapped = None, False
        self.answers = []
        self.members = []
        self.ptrs = []
        for off, n in START_TRAPS.items():
            e.trap_start(0, off, self._rec('S%04x' % off, n))
        for off, n in OVR_TRAPS.items():
            e.trap_ovr(off, self._rec('O%05x' % off, n))
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_start(0, FREEMEM, Emu.ret(6))
        e.trap_ovr(YESNO, self._yesno)
        e.trap_ovr(MEMBER, self._member)
        self.letters = None
        e.trap_ovr(LETTERS, self._letter)
        e.call(HANDLERS)
        e.call(BUILD)
        self.heap_mark = e.heap
        # every case starts from this data segment (a routine's cells must not reach the next case)
        self.ds_snapshot = e.rb(e.ds(0), 0x10000)
        # the whole address space, put back after a case the emulation could not finish (it may have written anywhere,
        # the overlay code included)
        self.mem_snapshot = e.rb(0, 0x100000)

    def restore(self):
        self.e.wb(0, self.mem_snapshot)

    def _rec(self, name, n):
        def f(em):
            self.log.append(['call', name])
            em.pop_ret(n)
        return f

    def _getmem(self, em):
        size = em.arg(0)
        seg, off = em.alloc(max(size, 1))
        em.pop_ret(2, off)
        em.uc.reg_write(UC_X86_REG_DX, seg)

    def _yesno(self, em):
        a = self.answers.pop(0) if self.answers else ord('Y')
        self.log.append(['yesno', a])
        em.pop_ret(12, a)

    def _member(self, em):
        # tpov_0151:36a2(var target, 1, 1, prompt): the target pointer is written; the case answers a list index or -1
        k = self.members.pop(0) if self.members else -1
        self.log.append(['member', k])
        p = ptrb(self.ptrs[k]) if 0 <= k < len(self.ptrs) else b'\0\0\0\0'
        # arguments (last pushed first): var target (4), 1, 1, prompt (4)
        off, seg = em.arg(0), em.arg(2)
        em.wb(seg * 16 + off, p)
        em.pop_ret(12)

    def _letter(self, em):
        """The menu routine tpov_016b:03c9, answered from the case's ``letters`` (Fire Shield's two questions: the
        prompt's words logged as 0 "Hot Cold" or 1 "Yes No"); a case without letters runs the routine."""
        if self.letters is None:
            return
        o_, s_ = em.arg(14), em.arg(16)
        words = em.rb(s_ * 16 + o_ + 1, em.rb(s_ * 16 + o_)[0]).decode('latin-1')
        a = self.letters.pop(0) if self.letters else ord('Y')
        self.log.append(['menu', 0 if words.startswith('Hot') else 1 if words.startswith('Yes') else words, a])
        em.wb(em.arg(2) * 16 + em.arg(0), [0])
        em.pop_ret(22, a)

    def _pick(self, em):
        """The breath kind's target pick DS:8A8E(var found, 1, spell), answered from the case; other kinds run it."""
        if self.pick_case is None:
            return
        (found, tgt, ax, ay), ptrs = self.pick_case
        self.log.append(['pick', em.arg(6) & 0xFF])
        em.wb(em.arg(2) * 16 + em.arg(0), bytes([found]))
        if found:
            em.set_dsb(TCOUNT, 1)
            em.wb(em.ds(TLIST), ptrb(ptrs[tgt]))
            em.set_dsb(AIM_X, ax)
            em.set_dsb(AIM_Y, ay)
        em.pop_ret(8)

    def _number(self, em):
        n = self.numbers.pop(0) if self.numbers else 0
        self.log.append(['number', n])
        em.pop_ret(10, n)

    def fresh(self, rng):
        e = self.e
        e.heap = self.heap_mark
        e.wb(e.ds(0), self.ds_snapshot)
        e.uc.reg_write(UC_X86_REG_EFLAGS, 2)  # a case left unfinished must not leave its flags (DF) behind
        seed = rng.randrange(2 ** 32)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        self.log.clear()
        for off in (MODE, ITEMUSE, SPELL, MULTI, TCOUNT):
            e.set_dsb(off, 0)
        # the effect engine's cells DS:87D2..87E8 (save roll, pending effect, damage, element mask …) start at 0, as
        # Core's do: a case must not see the previous one's
        e.wb(e.ds(0x87D2), bytes(0x87E9 - 0x87D2))
        e.wb(e.ds(REMEMBERED), b'\0\0\0\0')
        e.wb(e.ds(NODES), b'\0\0\0\0')
        e.wb(e.ds(IDS), bytes(126))
        e.wb(e.ds(COUNTS), bytes(126))
        return seed

    def seed(self):
        return self.e.dsw(SEED) | self.e.dsw(SEED + 2) << 16

    def build(self, creatures, readied=False):
        """The records at fresh addresses, their pointers cleared (effects +0xFB, items +0x161, link +0x19D, combat
        +0x1A1, and the readied pointers +0x165.. unless <readied>: the castable test only compares them with nil)."""
        e = self.e
        ptrs = []
        for c in creatures:
            r = e.alloc(REC)
            rb = bytearray(bytes.fromhex(c['record']))
            for o, n in ((0xFB, 4), (0x161, 4), (0x165, 0 if readied else 52), (0x19D, 4), (0x1A1, 4)):
                rb[o:o + n] = bytes(n)
            e.wb(lin(r), rb)
            prev = None
            for eff in c.get('effects', []):
                n = e.alloc(EFFECT)
                e.wb(lin(n), bytes.fromhex(eff)[:5] + b'\0\0\0\0')
                e.wb(lin(prev) + 5 if prev else lin(r) + 0xFB, ptrb(n))
                prev = n
            prev = None
            for it in c.get('items', []):  # SotSB's 67-byte items, link +0x2A, the chain +0x3F cleared
                n = e.alloc(ITEM)
                b = bytearray(bytes.fromhex(it))
                b[0x2A:0x2E] = bytes(4)
                b[0x3F:0x43] = bytes(4)
                e.wb(lin(n), b)
                e.wb(lin(prev) + 0x2A if prev else lin(r) + 0x161, ptrb(n))
                prev = n
            ptrs.append(r)
        for a, b in zip(ptrs, ptrs[1:] + [None]):
            e.wb(lin(a) + 0x19D, ptrb(b))
        e.set_dsptr(HEAD, ptrs[0] if ptrs else (0, 0))
        self.ptrs = ptrs
        return ptrs

    def read_creature(self, ptr):
        e = self.e
        rec = e.rb(lin(ptr), REC)
        effects = []
        o, s = struct.unpack('<HH', rec[0xFB:0xFF])
        while (o, s) != (0, 0) and len(effects) < 64:
            b = e.rb(s * 16 + o, EFFECT)
            effects.append(b[:5].hex())
            o, s = struct.unpack('<HH', b[5:9])
        items = []
        o, s = struct.unpack('<HH', rec[0x161:0x165])
        while (o, s) != (0, 0) and len(items) < 64:
            b = e.rb(s * 16 + o, ITEM)
            items.append(b.hex())
            o, s = struct.unpack('<HH', b[0x2A:0x2E])
        self.items = items
        return rec, effects

    def index_of(self, seg, off):
        for i, p in enumerate(self.ptrs):
            if p == (seg, off):
                return i
        return -1 if (seg, off) == (0, 0) else -2

    # ---- kinds ----
    def table(self):
        e = self.e
        routines = []
        for i in range(118):
            off, seg = struct.unpack('<HH', e.rb(e.ds(ROUTINES + 4 * i), 4))
            routines.append(struct.unpack('<H', e.rb(seg * 16 + off + 2, 2))[0] if seg in e.stubs else None)
        names = []
        for i in range(1, 118):
            b = e.rb(e.ds(NAMES + 35 * i), 35)
            names.append(b[1:1 + b[0]].decode('latin-1'))
        return {'spells': e.rb(e.ds(SPELLS + 16), 16 * 117).hex(), 'names': names, 'routines': routines,
                'learn': e.rb(e.ds(LEARN), 11 * 8).hex()}

    def cancast(self, case):
        e = self.e
        ptrs = self.build(case['creatures'], readied=True)
        e.set_dsb(MODE, 5 if case['fight'] else 0)
        p = ptrs[0]
        return {'answer': e.call(CANCAST, [p[0], p[1], case['id'], case['scroll']])[0] & 0xFF}

    def level(self, case):
        e = self.e
        ptrs = self.build(case['creatures'])
        e.set_dsptr(CURRENT, ptrs[0])
        e.set_dsb(ITEMUSE, case['item'])
        lv = e.call(LEVEL, [case['id']])[0] & 0xFF
        rg = e.call(RANGE, [case['id']])[0] & 0xFF
        du = e.call(DURATION, [case['id']])[0]
        return {'level': lv, 'range': rg, 'duration': du, 'seedAfter': self.seed()}

    def list(self, case):
        e = self.e
        ptrs = self.build(case['creatures'])
        e.set_dsptr(CURRENT, ptrs[0])
        res = {'ok': e.call(LIST, [case['mode']])[0] & 0xFF}
        nodes = []
        o, s = e.dsw(NODES), e.dsw(NODES + 2)
        while (o, s) != (0, 0) and len(nodes) < 200:
            b = e.rb(s * 16 + o, 0x2E)
            nodes.append([bytes(b[1:1 + b[0]]).decode('latin-1'), b[0x29]])
            o, s = struct.unpack('<HH', b[0x2A:0x2E])
        res['nodes'] = nodes
        res['ids'] = list(e.rb(e.ds(IDS), 126))
        res['counts'] = list(e.rb(e.ds(COUNTS), 126))
        return res

    def cast(self, case):
        e = self.e
        ptrs = self.build(case['creatures'])
        before = [e.rb(lin(p), REC) for p in ptrs]
        e.set_dsptr(CURRENT, ptrs[case['current']])
        e.set_dsb(ITEMUSE, case.get('item', 0))
        if case.get('remembered', -1) >= 0:
            e.set_dsptr(REMEMBERED, ptrs[case['remembered']])
        self.answers = list(case.get('answers', []))
        self.members = list(case.get('members', []))
        done = e.alloc(2)
        e.wb(lin(done), b'\0')
        e.call(CAST, [case['spell'], case.get('ai', 0), case.get('announce', 1), done[0], done[1]])
        res = {'done': e.rb(lin(done), 1)[0], 'creatures': []}
        for p, b in zip(ptrs, before):
            rec, effects = self.read_creature(p)
            res['creatures'].append({'changed': [[i, rec[i]] for i in range(REC) if rec[i] != b[i]
                                                 and not 0xFB <= i < 0xFF], 'effects': effects})
        o, s = struct.unpack('<HH', e.rb(e.ds(REMEMBERED), 4))
        res['remembered'] = self.index_of(s, o)
        n = e.dsb(TCOUNT)
        res['targets'] = [self.index_of(*reversed(struct.unpack('<HH', e.rb(e.ds(TLIST + 4 * k), 4))))
                          for k in range(n)]
        res['spellCell'] = e.dsb(SPELL)
        res['seedAfter'] = self.seed()
        res['log'] = list(self.log)
        return res

    def routine(self, case):
        """The spell's routine (DS:8A8E + 4·id) called alone, outside a fight: DS:7D38 the caster, the target list
        DS:8C66 / DS:8C67 + 4·k the case's, DS:87D8 the spell, DS:8D99 the item flag; each record gets a zeroed
        combat record (+0x1A1)."""
        e = self.e
        ptrs = self.build(case['creatures'])
        for p in ptrs:
            cb = e.alloc(0x30)
            e.wb(lin(p) + 0x1A1, ptrb(cb))
        before = [e.rb(lin(p), REC) for p in ptrs]
        e.set_dsptr(CURRENT, ptrs[case['current']])
        e.set_dsb(ITEMUSE, case.get('item', 0))
        e.set_dsb(SPELL, case['spell'])
        area = e.alloc(0x700)
        e.wb(lin(area) + 0x6E0, struct.pack('<HHH', *case['mods']))
        e.set_dsptr(AREA, area)
        ts = case['targets']
        e.set_dsb(TCOUNT, len(ts))
        for k, t in enumerate(ts):
            e.wb(e.ds(TLIST + 4 * k), ptrb(ptrs[t]))
        self.answers = list(case.get('answers', []))
        self.members = list(case.get('members', []))
        self.letters = list(case['letters']) if 'letters' in case else None
        off, seg = struct.unpack('<HH', e.rb(e.ds(ROUTINES + 4 * case['spell']), 4))
        try:
            e.call((seg, off), [], limit=20_000_000)
        finally:
            self.letters = None
        res = {'creatures': []}
        for p, b in zip(ptrs, before):
            rec, effects = self.read_creature(p)
            res['creatures'].append({'changed': [[i, rec[i]] for i in range(REC) if rec[i] != b[i]
                                                 and not 0xFB <= i < 0xFF and not 0x1A1 <= i < 0x1A5], 'effects': effects,
                                     'items': list(self.items)})
        n = e.dsb(TCOUNT)
        res['targets'] = [self.index_of(*reversed(struct.unpack('<HH', e.rb(e.ds(TLIST + 4 * k), 4))))
                          for k in range(n)]
        res['seedAfter'] = self.seed()
        res['log'] = list(self.log)
        return res

    def fight(self, case):
        """The routine in a fight (DS:67E7 = 5) on a made-up combat map: creature k in slot k + 1 at the case's square,
        the arena the case's terrain, no bodies, no clouds; the aim the case's square; otherwise as routine()."""
        ptrs, before, a, arena = self._fight_setup(case)
        if case['spell'] == 68:
            # the current creature's combat record +0x0A (the creature it faces): the first target
            cb = struct.unpack('<HH', self.e.rb(lin(ptrs[case['current']]) + 0x1A1, 4))
            self.e.wb(cb[1] * 16 + cb[0] + 0x0A, ptrb(ptrs[case['targets'][0]]))
        if case['spell'] == 113:
            # a creature turned to stone lies as a body (DS:868E + 7·k: creature, x, y, the terrain under it), its square
            # typed 0x1C; it stays in the slot table and the grid
            k = 0
            for i, p in enumerate(ptrs):
                if bytes.fromhex(case['creatures'][i]['record'])[0x1A6] == 7:
                    k += 1
                    x, y = case['squares'][i]
                    under = self.e.rb(lin(a) + 7 + y * W + x, 1)[0]
                    self.e.wb(self.e.ds(BODIES + 7 * k), ptrb(p) + bytes([x, y, under]))
                    self.e.wb(lin(a) + 7 + y * W + x, b'\x1c')
                    arena[y * W + x] = 0x1C
            self.e.set_dsb(BODY_COUNT, k)
        if case['spell'] in (47, 64):
            # Fireball's area test: the word [DS:67C6] + 0x1CC ($4BE6), 0 (the area search) or 1 by the seed's low bit;
            # the other spells keep DS:67C6 nil (the word read from 0000:01CC)
            blk = self.e.alloc(0x200)
            case['area1CC'] = case['seed'] & 1
            self.e.wb(lin(blk) + 0x1CC, struct.pack('<H', case['area1CC']))
            self.e.set_dsptr(0x67C6, blk)
        off, seg = struct.unpack('<HH', self.e.rb(self.e.ds(ROUTINES + 4 * case['spell']), 4))
        self.e.call((seg, off), [], limit=20_000_000)
        return self._fight_result(ptrs, before, a, arena)

    def blast(self, case):
        """Delayed Blast Fireball (115) cast for real in a fight, once per entry of the case's casts (caster, aim,
        delay typed), then the handler of 0x64 tpov_00a4:30b1 (DS:87E6 + 4·0x64)(removed, record, var creature) on the
        case's creature with its k-th 0x64 record (none: a made-up record with the case's param). Bodies DS:868E + 7·k
        from the case. Out as fight()."""
        e = self.e
        ptrs, before, a, arena = self._fight_setup(case)
        for k, (bc, bx, by, bt) in enumerate(case.get('bodies', []), 1):
            e.wb(e.ds(BODIES + 7 * k), ptrb(ptrs[bc]) + bytes([bx, by, bt]))
        e.set_dsb(BODY_COUNT, len(case.get('bodies', [])))
        off, seg = struct.unpack('<HH', e.rb(e.ds(ROUTINES + 4 * 115), 4))
        for ci, (ax, ay), n in case['casts']:
            e.set_dsptr(CURRENT, ptrs[ci])
            e.set_dsb(AIM_X, ax)
            e.set_dsb(AIM_Y, ay)
            e.set_dsb(SPELL, 115)
            self.numbers = [n]
            e.call((seg, off), [], limit=20_000_000)
        h = case['handler']
        rec = None
        o, sg = struct.unpack('<HH', e.rb(lin(ptrs[h]) + 0xFB, 4))
        k = 0
        while (o, sg) != (0, 0):
            b = e.rb(sg * 16 + o, EFFECT)
            if b[0] == 0x64:
                if k == case['node']:
                    rec = (sg, o)
                    break
                k += 1
            o, sg = struct.unpack('<HH', b[5:9])
        if rec is None:
            r = e.alloc(EFFECT)
            e.wb(lin(r), bytes([0x64, 1, 0, case['param'], 1, 0, 0, 0, 0]))
            rec = r
        var = e.alloc(4)
        e.wb(lin(var), ptrb(ptrs[h]))
        hoff, hseg = struct.unpack('<HH', e.rb(e.ds(HANDLER_TABLE + 4 * 0x64), 4))
        e.call((hseg, hoff), [var[0], var[1], rec[0], rec[1], case['removed']], limit=20_000_000)
        return self._fight_result(ptrs, before, a, arena)

    def clock(self, case):
        """Delayed Blast Fireball's beads taken through the end of round's minute (s157): the blast kind's casts, then
        the clock tpov_010c:033b(1, 1) (the game clock words [DS:67C6] + 0x180.., then the effect timeout
        tpov_010c:0000 over DS:7D3C: a 0x64 record with one minute left is removed and its handler sets the bead off)
        ``ticks`` times; after each the number of beads on DS:8D8D. Out as fight() plus ``beads``."""
        e = self.e
        ptrs, before, a, arena = self._fight_setup(case)
        e.set_dsb(BODY_COUNT, 0)
        blk = e.alloc(0x200)
        e.set_dsptr(0x67C6, blk)
        off, seg = struct.unpack('<HH', e.rb(e.ds(ROUTINES + 4 * 115), 4))
        for ci, (ax, ay), n in case['casts']:
            e.set_dsptr(CURRENT, ptrs[ci])
            e.set_dsb(AIM_X, ax)
            e.set_dsb(AIM_Y, ay)
            e.set_dsb(SPELL, 115)
            self.numbers = [n]
            e.call((seg, off), [], limit=20_000_000)
        beads = []
        for t in range(case['ticks']):
            self.log.append(['tick', t])
            e.call(CLOCK, [1, 1], limit=20_000_000)
            k, p = 0, e.dsptr(CLOUDS[2])
            while p != (0, 0) and k < 100:
                k += 1
                node = e.rb(lin(p), 8)
                p = (struct.unpack('<H', node[6:8])[0], struct.unpack('<H', node[4:6])[0])
            beads.append(k)
        res = self._fight_result(ptrs, before, a, arena)
        res['beads'] = beads
        return res

    def breath(self, case):
        """The monsters' breath, handler 0x53 / 0x68 tpov_0113:61ae (DS:87E6 + 4·id)(removed 0, record, var creature),
        on the fight kind's map: the carrier the case's creature with the breath record (its effect list's k-th), the
        round counter DS:8DC7 and DS:7D38 the case's; the target pick DS:8A8E(var DS:90AA, 1, 0x3D) trapped and answered
        from the case (found, DS:8C66 = 1 and DS:8C67 the target, the aim DS:8D8B / 8D8C). Out as fight()."""
        e = self.e
        ptrs, before, a, arena = self._fight_setup(case)
        self.pick_case = (case['pick'], ptrs)
        poff, pseg = struct.unpack('<HH', e.rb(e.ds(ROUTINES), 4))
        if not self.pick_trapped:  # one trap (a second hook on the address would run it twice)
            e.trap_start(pseg, poff, self._pick)
            self.pick_trapped = True
        e.set_dsb(ROUND, case['round'])
        e.set_dsptr(CURRENT, ptrs[case['current']])
        h = case['carrier']
        o, sg = struct.unpack('<HH', e.rb(lin(ptrs[h]) + 0xFB, 4))
        for _ in range(case['node']):
            o, sg = struct.unpack('<HH', e.rb(sg * 16 + o + 5, 4))
        rec = (sg, o)
        bid = e.rb(lin(rec), 1)[0]
        var = e.alloc(4)
        e.wb(lin(var), ptrb(ptrs[h]))
        hoff, hseg = struct.unpack('<HH', e.rb(e.ds(HANDLER_TABLE + 4 * bid), 4))
        try:
            e.call((hseg, hoff), [var[0], var[1], rec[0], rec[1], 0], limit=20_000_000)
        finally:
            self.pick_case = None
        return self._fight_result(ptrs, before, a, arena)

    def _fight_setup(self, case):
        e = self.e
        for off, n in FIGHT_TRAPS.items():
            e.trap_ovr(off, self._rec('O%05x' % off, n))
        e.trap_ovr(NUMBER, self._number)
        for off, n in FIGHT_START_TRAPS.items():
            e.trap_start(0, off, self._rec('S%04x' % off, n))
        self.numbers = list(case.get('numbers', []))
        e.set_dsb(MODE, 5)
        ptrs = self.build(case['creatures'])
        for p in ptrs:
            cb = e.alloc(0x30)
            e.wb(lin(p) + 0x1A1, ptrb(cb))
        arena = bytearray([case['base']]) * (W * H)
        for x, y, t in case['cells']:
            arena[y * W + x] = t
        grid = bytearray(W * H)
        for k in range(1, 16):
            e.wb(e.ds(SLOTS + 4 * k), bytes(4))
            e.wb(e.ds(POINTERS + 4 * k), bytes(4))
        for k, (p, (x, y)) in enumerate(zip(ptrs, case['squares']), 1):
            e.wb(e.ds(SLOTS + 4 * k), bytes([x, y, 0, 1]))
            e.wb(e.ds(POINTERS + 4 * k), ptrb(p))
            grid[y * W + x] = k
        e.wb(e.ds(SLOTS), bytes([0, 0, 0, len(ptrs)]))
        a = e.alloc(7 + W * H)
        e.wb(lin(a) + 7, bytes(arena))
        e.set_dsptr(ARENA_PTR, a)
        e.wb(e.ds(GRID), bytes(grid))
        e.set_dsb(BODY_COUNT, 0)
        for c in CLOUDS:
            e.wb(e.ds(c), bytes(4))
        e.set_dsb(AIM_X, case['aim'][0])
        e.set_dsb(AIM_Y, case['aim'][1])
        before = [e.rb(lin(p), REC) for p in ptrs]
        e.set_dsptr(CURRENT, ptrs[case['current']])
        e.set_dsb(ITEMUSE, case.get('item', 0))
        e.set_dsb(SPELL, case['spell'])
        area = e.alloc(0x700)
        e.wb(lin(area) + 0x6E0, struct.pack('<HHH', *case['mods']))
        e.set_dsptr(AREA, area)
        ts = case['targets']
        e.set_dsb(TCOUNT, len(ts))
        for k, t in enumerate(ts):
            e.wb(e.ds(TLIST + 4 * k), ptrb(ptrs[t]))
        self.answers = list(case.get('answers', []))
        self.members = list(case.get('members', []))
        return ptrs, before, a, arena

    def _fight_result(self, ptrs, before, a, arena):
        e = self.e
        res = {'creatures': []}
        for p, b in zip(ptrs, before):
            rec, effects = self.read_creature(p)
            res['creatures'].append({'changed': [[i, rec[i]] for i in range(REC) if rec[i] != b[i]
                                                 and not 0xFB <= i < 0xFF and not 0x1A1 <= i < 0x1A5], 'effects': effects,
                                     'items': list(self.items)})
        n = e.dsb(TCOUNT)
        res['targets'] = [self.index_of(*reversed(struct.unpack('<HH', e.rb(e.ds(TLIST + 4 * k), 4))))
                          for k in range(n)]
        after = e.rb(lin(a) + 7, W * H)
        res['arena'] = [[i % W, i // W, after[i]] for i in range(W * H) if after[i] != arena[i]]
        clouds = []
        for c in CLOUDS:
            nodes, p = [], e.dsptr(c)
            while p != (0, 0) and len(nodes) < 20:
                node = e.rb(lin(p), 0x1E)
                nodes.append([self.index_of(*reversed(struct.unpack('<HH', node[0:4])))] + list(node[7:0x1D]))
                p = (struct.unpack('<H', node[6:8])[0], struct.unpack('<H', node[4:6])[0])
            clouds.append(nodes)
        res['clouds'] = clouds
        res['bodies'] = [[self.index_of(*reversed(struct.unpack('<HH', e.rb(e.ds(BODIES + 7 * k), 4))))]
                         + list(e.rb(e.ds(BODIES + 7 * k) + 4, 3)) for k in range(1, e.dsb(BODY_COUNT) + 1)]
        res['seedAfter'] = self.seed()
        res['log'] = list(self.log)
        return res


def blast_cases(rng, scale):
    """Delayed Blast Fireball's bead and its blast: 120 × scale fight cases of spell 115 (as fight_cases), the magic-user
    levels sometimes 16 or more and the status sometimes 7, then 1..3 casts (a caster, an aimed square: a creature's
    or one near, some twice; a delay typed 0..50), the handler on a caster (its first or second 0x64 record, or a
    made-up one), mostly for the removal, sometimes a body on a bead's square."""
    out = []
    for c in fight_cases(rng, 10 * scale, ids=[115]):
        cs = c['creatures']
        n = len(cs)
        for cr in cs:
            r = bytearray.fromhex(cr['record'])
            if rng.random() < 0.7:
                r[0x116] = rng.choice([16, 17, rng.randrange(1, 16), rng.randrange(1, 16)])
            if rng.random() < 0.15:
                r[0x1A6] = 7
            r[0x1A7] = 1
            r[0x1A5] = 0  # no magic resistance: its test tpov_0145:01e1 (classes 6, 9) is not ported [?]
            cr['record'] = r.hex()
            if rng.random() < 0.25:  # 0x3D's class-6 handler reads the damage dice DS:87D9
                cr['effects'] = list(cr['effects']) + [effect(0x3D, rng.randrange(1, 100))]
        c['kind'] = 'blast'
        sq = [tuple(q) for q in c['squares']]
        aims = []
        for _ in range(rng.choice([1, 1, 2, 3])):
            if aims and rng.random() < 0.3:
                aims.append(rng.choice(aims))
            else:
                x, y = rng.choice(sq)
                aims.append((min(49, max(0, x + rng.randint(-2, 2))), min(24, max(0, y + rng.randint(-2, 2)))))
        cur = c['current']
        c['casts'] = [[rng.choice([cur, cur, rng.randrange(n)]), list(a),
                       rng.choice([5, 10, 15, 25, 50, rng.randrange(51), 0])] for a in aims]
        c['handler'] = rng.choice([c['casts'][0][0], c['casts'][0][0], c['casts'][-1][0], rng.randrange(n)])
        c['node'] = rng.choice([0, 0, 0, 0, 1, 2])
        c['param'] = rng.randrange(256)
        c['removed'] = rng.choice([1, 1, 1, 1, 0])
        c['bodies'] = [[rng.randrange(n), a[0], a[1], rng.choice([0x17, 0x1C, 0x1E, rng.randrange(1, 0x40)])]
                       for a in aims if rng.random() < 0.25]
        out.append(c)
    return out


def clock_cases(rng, scale):
    """The beads through the clock (s157): blast_cases' fights and casts (delays 5..50 mostly: 1..5 minutes), no
    bodies, then ticks = the longest bead's minutes + 1 (40 × scale cases)."""
    out = []
    for c in blast_cases(rng, scale)[:40 * scale]:
        c['kind'] = 'clock'
        for cast in c['casts']:
            cast[2] = rng.choice([5, 10, 14, 15, 20, 25, 34, 35, 50, rng.randrange(51)])
        c['bodies'] = []
        c['ticks'] = max((n + 5) // 10 for _, _, n in c['casts']) + 1
        out.append(c)
    return out


def breath_cases(rng, scale):
    """The monsters' breath: the fight cases (as fight_cases, 120 × scale less those of one creature), the carrier (mostly the current creature) with
    an 'S' (0x53) or 'h' (0x68) record (param 0..5) last on its effect list, its +0x70, the sides +0x1A8 mostly
    opposite, the round counter 0..3, the pick found or not with a target (mostly a foe) and the aim its square,
    magic resistance +0x1A5 = 0 (its test is not ported [?])."""
    out = []
    for c in fight_cases(rng, 10 * scale, ids=[0x3D]):
        cs = c['creatures']
        n = len(cs)
        if n < 2:  # a breath needs someone to breathe on
            continue
        cur = c['current']
        h = cur if rng.random() < 0.8 else rng.randrange(n)
        side = rng.choice([0, 1])
        for i, cr in enumerate(cs):
            r = bytearray.fromhex(cr['record'])
            r[0x1A5] = 0
            r[0x1A7] = 1
            r[0x1A8] = side if i == h else (1 - side if rng.random() < 0.8 else side)
            if i == h:
                r[0x70] = rng.randrange(1, 120)
            cr['record'] = r.hex()
        bid = rng.choice([0x53, 0x68])
        cs[h]['effects'] = list(cs[h]['effects']) + [effect(bid, rng.randrange(0, 40), rng.choice([0, 1, 2, 3, 3, 5]))]
        c['kind'] = 'breath'
        c['carrier'] = h
        c['node'] = len(cs[h]['effects']) - 1
        c['round'] = rng.choice([0, 1, 1, 2, 3])
        foes = [i for i in range(n) if i != h]
        t = rng.choice(foes) if foes else h
        x, y = c['squares'][t]
        c['pick'] = [1 if rng.random() < 0.85 else 0, t, x, y]
        out.append(c)
    return out


def fight_cases(rng, scale, ids=FIGHT_IDS):
    """FIGHT_IDS, 12 × scale cases each: 1..6 creatures on squares around the caster (some anywhere), targets as
    routine_cases, the aim the first target's square."""
    out = []
    for spell in ids:
        for c in [c for c in routine_cases(rng, scale, ids=[spell])]:
            n = len(c['creatures'])
            x0, y0 = rng.randrange(3, 47), rng.randrange(3, 22)
            cells = [(x0 + dx, y0 + dy) for dx in (-2, -1, 0, 1, 2) for dy in (-2, -1, 0, 1, 2) if (dx, dy) != (0, 0)]
            rng.shuffle(cells)
            sq = [(x0, y0)] + cells[:n - 1]
            cur = c['current']
            sq[0], sq[cur] = sq[cur], sq[0]
            c['kind'] = 'fight'
            c['targets'] = c['targets'][:4]  # a pick gives at most 4 (Hold Person's budget)
            c['squares'] = [list(q) for q in sq]
            c['base'] = rng.choice([0x17, 0x17, rng.randrange(1, 0x1B)])
            c['cells'] = [[x0 + rng.randint(-3, 3), y0 + rng.randint(-3, 3), rng.choice([0, 0x17, rng.randrange(1, 0x40)])]
                          for _ in range(rng.randint(0, 10))]
            c['cells'] = [q for q in c['cells'] if 0 <= q[0] < W and 0 <= q[1] < H and tuple(q[:2]) not in sq]
            c['aim'] = list(sq[c['targets'][0]])
            if spell == 83 and rng.random() < 0.7:  # Dimension Door: mostly a free square
                c['aim'] = list(cells[n - 1 + rng.randrange(4)])
            c['numbers'] = [rng.choice([0, 4, 5, 14, 15, 25, 50, rng.randrange(51)])]
            out.append(c)
    return out


def routine_cases(rng, scale, ids=range(1, 118)):
    """Every routine id 1..117, 12 × scale cases each: 1..6 creatures, a caster, 1..n targets (distinct), effects
    from a pool the routines test (poison 0x16, curse 0x24, blindness 0x21, disease 0x22, Bless 0x01 …)."""
    cases = []
    for spell in ids:
        for _ in range(12 * scale):
            n = rng.randrange(1, 7)
            cs = []
            for _ in range(n):
                c = creature(rng)
                c[0x1B5] = rng.choice([0, 1, rng.randrange(1, 60), c[0x70]])
                c[0x1A6] = rng.choice([0, 0, 0, 1, 4, 5, 6, rng.randrange(8)])
                c[0x18] = rng.choice([0, rng.randrange(3, 19)])
                ef = []
                for _ in range(rng.choice([0, 0, 1, 2, 3])):
                    ef.append(effect(rng.choice([0x01, 0x05, 0x0C, 0x0D, 0x0F, 0x16, 0x19, 0x1F, 0x21, 0x22, 0x24,
                                                 0x27, 0x2B, 0x2C, 0x34, 0x37, 0x3F, 0x44, 0x49]),
                                     rng.choice([0, rng.randrange(1, 300)]), rng.choice([0xFF, rng.randrange(256)])))
                its = []
                for _ in range(rng.choice([0, 0, 1, 2])):
                    it = bytearray(rng.randrange(256) for _ in range(ITEM))
                    it[0x36] = rng.choice([0, 0, 1])
                    it[0x34] = rng.choice([0, 1])
                    it[0x3E] = rng.choice([0, rng.randrange(256)])
                    it[0x2E] &= 0x7F  # a type in the item table DS:7524 (128 × 16), not the variables past it
                    its.append(it.hex())
                cs.append({'record': bytes(c).hex(), 'effects': ef, 'items': its})
            ts = rng.sample(range(n), rng.randrange(1, n + 1))
            cases.append({'kind': 'routine', 'spell': spell, 'current': rng.randrange(n), 'creatures': cs,
                          'targets': ts, 'item': 1 if rng.random() < 0.1 else 0,
                          'answers': [rng.choice([ord('Y'), ord('N')])], 'members': [rng.randrange(n)]})
    # the area modifiers from their own generator (the cases above keep their draws)
    mrng = random.Random(20261212)
    for c in cases:
        c['mods'] = [mrng.choice([0, 0, mrng.randrange(-6, 7) & 0xFFFF]) for _ in range(3)]
    return cases


def menu_cases(rng, scale):
    """Fire Shield (85) by a player-run caster (+0x1A9 = 0), its letter menu answered (s157): H, C, or another letter
    then the second question's Y (no shield) or another letter (back to the first); 24 × scale cases, kind routine."""
    out = []
    seqs = [[0x48], [0x43], [0x58, 0x59], [0x58, 0x4E, 0x48], [0x58, 0x4E, 0x43], [0x20, 0x4E, 0x58, 0x59],
            [0x58, 0x4E, 0x58, 0x4E, 0x43], [0x63, 0x59], [0x68, 0x4E, 0x48]]
    for k in range(24 * scale):
        c = routine_cases(rng, 1, ids=[85])[0]
        c['letters'] = seqs[k % len(seqs)] if k < len(seqs) else rng.choice(seqs)
        cur = bytearray.fromhex(c['creatures'][c['current']]['record'])
        cur[0x1A9] = 0
        if k % 4:  # no magic resistance and no effects, so the class-9 test of tpov_0145:20c8 lets the shield on
            cur[0x1A5] = 0
            c['creatures'][c['current']]['effects'] = []
        c['creatures'][c['current']]['record'] = cur.hex()
        out.append(c)
    return out


def creature(rng):
    """A made-up 439-byte record: abilities 3..18 (current and permanent), class levels 0..18 (some negative or
    dual-class), race 0..7, the level at the change +0xEF, memorised slots, book bytes, Hp."""
    c = bytearray(rng.randrange(256) for _ in range(REC))
    for i in range(0x10, 0x1C):
        c[i] = rng.randrange(3, 19)
    c[0x1C] = rng.choice([0, 0, rng.randrange(101)])
    for i in range(7):
        c[0x111 + i] = rng.choice([0, 0, 0, rng.randrange(1, 19), rng.choice([0x80, 0xFF])])
        c[0x118 + i] = rng.choice([0, 0, 0, 0, rng.randrange(1, 19)])
    c[0x6B] = rng.choice([6, 6, rng.randrange(8)])
    c[0xEF] = rng.choice([0, rng.randrange(19), 0x90])
    c[0x1B5] = rng.randrange(1, 60)
    c[0x70] = rng.randrange(1, 60)  # HpMax shares +0x70 with the book's id 0
    c[0x1A6] = rng.choice([0, 0, 0, rng.randrange(1, 8)])
    c[0x1A7] = 1
    return c


def effect(eid, minutes=0, param=0xFF, flag=0):
    return bytes([eid, minutes & 0xFF, minutes >> 8, param, flag]).hex()


def pack(c, ef=()):
    return {'record': bytes(c).hex(), 'effects': list(ef)}


def table_ids(spells):
    return [i for i in range(1, 118)]


def make_cases(rng, scale, table):
    spells = bytes.fromhex(table['spells'])
    tgt = {i: spells[16 * (i - 1) + 7] for i in range(1, 118)}
    camp = [i for i in range(1, 118) if tgt[i] != 0]
    cases = []
    for _ in range(300 * scale):
        c = creature(rng)
        if rng.random() < 0.5:
            c[0x16D:0x171] = bytes(4)
        cases.append({'kind': 'cancast', 'id': rng.randrange(0, 256), 'scroll': rng.choice([0, 1]),
                      'fight': rng.choice([0, 1]), 'creatures': [pack(c)]})
    for _ in range(300 * scale):
        c = creature(rng)
        cases.append({'kind': 'level', 'id': rng.randrange(1, 118), 'item': rng.choice([0, 0, 1]),
                      'creatures': [pack(c)]})
    pool = list(range(1, 118))
    for mode in (0, 1, 4, 5):
        for _ in range(60 * scale):
            c = creature(rng)
            for i in range(75):
                c[0x1E + i] = rng.choice([0, 0, 0, rng.choice(pool), rng.choice(pool) | 0x80])
            for i in range(1, 118):
                c[0x70 + i] = rng.choice([0, 0, 0, 1])
            for i in range(0x147, 0x14E):
                c[i] = rng.choice([0, 0, 1, 2])
            cases.append({'kind': 'list', 'mode': mode, 'creatures': [pack(c)]})
    for _ in range(10 * scale):
        for spell in camp + [rng.choice([i for i in range(1, 118) if tgt[i] == 0]) for _ in range(6)]:
            n = rng.randrange(1, 7)
            cs = []
            for _ in range(n):
                c = creature(rng)
                for i in range(75):
                    c[0x1E + i] = rng.choice([0, 0, spell, rng.randrange(1, 118)])
                ef = []
                if rng.random() < 0.15:
                    ef.append(effect(0x44))
                if rng.random() < 0.3:
                    ef.append(effect(0x19, rng.randrange(1, 100)))
                if rng.random() < 0.3:
                    ef.append(effect(rng.choice([0x01, 0x05, 0x08, 0x0C, 0x16, 0x27, 0x3F]), rng.randrange(1, 300)))
                cs.append(pack(c, ef))
            cur = rng.randrange(n)
            cases.append({'kind': 'cast', 'spell': spell, 'current': cur, 'creatures': cs,
                          'item': 1 if rng.random() < 0.15 else 0, 'announce': rng.choice([0, 1]),
                          'remembered': rng.choice([-1, rng.randrange(n)]),
                          'answers': [rng.choice([ord('Y'), ord('N')])],
                          'members': [rng.choice([-1, rng.randrange(n), rng.randrange(n)])]})
    return cases


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = Oracle(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    rng = random.Random(20261210)
    table = o.table()
    out = []
    errors = 0
    # the routine cases come last, from their own generator, so the earlier cases keep their seeds
    rrng = random.Random(20261211)
    frng, srng = random.Random(20261213), random.Random(20261214)
    kinds = os.environ.get('SOTSB_CAST_KINDS')  # a comma list to run only those kinds (development)
    brng, bsrng = random.Random(20261215), random.Random(20261216)
    hrng, hsrng = random.Random(20261217), random.Random(20261218)
    crng = random.Random(20261221)
    every = (make_cases(rng, scale, table) + routine_cases(rrng, scale) + fight_cases(frng, scale)
             + blast_cases(brng, scale) + breath_cases(hrng, scale)
             + menu_cases(random.Random(20261219), scale)
             + clock_cases(random.Random(20261220), scale))  # s157: the routine seeds after every earlier case's
    for i, c in enumerate(every):
        if kinds and c['kind'] not in kinds.split(','):
            continue
        c['seed'] = o.fresh({'routine': rrng, 'fight': srng, 'blast': bsrng, 'breath': hsrng,
                             'clock': crng}.get(c['kind'], rng))
        try:
            c['result'] = getattr(o, c['kind'])(c)
        except Exception as x:  # a case the emulation cannot finish is reported, not kept
            o.restore()
            errors += 1
            print('case %d %s %s: %s' % (i, c['kind'], c.get('spell', c.get('id', '')), x), file=sys.stderr)
            continue
        out.append(c)
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.30 run under unicorn (tools/scripts/sotsb_cast_oracle.py)',
                   'table': table, 'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases, %d not finished' % (len(out), errors))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
