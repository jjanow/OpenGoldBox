#!/usr/bin/env python3
"""Pools of Darkness v1.10: the spell unit tpov_00bb run by the program itself under unicorn (por_emu.py) on made-up
characters, for GoldBox.Core's PodSpellProgramTests (docs/re/pod-spells.md).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    pod_spell_oracle.py GAMEDIR OUT.json [N]

N scales the number of cases per kind (default 1). Kinds:
- table: after the routine-table builder tpov_00bb:6dfb (OVR 0x30B2F): the spell table DS:651A + 16·id (ids 1..126)
  and the routine table DS:AB3E + 4·id (ids 0..126, each the routine's tpov_00bb offset through its overlay stub).
- cancast: tpov_00bb:0000(creature, id, scroll) with DS:880C = 0 or 5 (a fight): 1 or 0.
- level: the casting level tpov_00ec:2d90(id, cap) on DS:9CEE with DS:AE61 (an item casts) 0 or 1 and cap 0 / 1, the
  range tpov_00bb:0d5b(id) and the duration tpov_00bb:0e1d(id) (its dice tpov_00e2:1374 on RandSeed DS:7DD8: seed
  before and after).
- list: tpov_00bb:09de(mode) for modes 0, 1, 4, 5 on DS:9CEE (141 memorised slots +0x1E, the book +0xB2 + id, the slot
  bytes +0x17D..): the answer, the ids DS:83BF and counts DS:8332 (141 each) and the node list DS:832E (heading flag
  +0x29, and for a heading row its level; no text is kept).
- routine: a plain DS:AB3E routine (the resolution tpov_00bb:0ed6 with strength, damage and element 0), or one of MORE
  (the resolution with the routine's own damage or strength; DS:A7DC after), called alone
  outside a fight (DS:880C = 0) with DS:A7D5 = the spell, DS:9CEE the caster, the target list DS:AD3A (count) / DS:AD3B
  + 4·k, the global area DS:87F8 (1024 random bytes: the touch roll's modifiers +0x00 / +0x26 / +0x2E). Trapped: the
  effect message tpov_00ec:2601, the line tpov_00ec:1b08, the wait :1bef, the panel redraw :0c95 and the hold
  047F:0D1A (display, machine time), and the stat recalculation tpov_00ec:0ebf (logged: Core's PoD recalculation is another lane's). The creatures have no magic resistance (record
  0x1EB = 0) and earlier effect records only of ids no class of tpov_00e2:04dd runs (the handlers: another lane's). Out: each creature's effect list (9-byte nodes
  at 0x143: id, minutes, param, flag), its changed record bytes, RandSeed after, the log.
- pick: DS:AB3E entry 0, the target pick tpov_00bb:10e6(spell, ai 0, var done) outside a fight on a party DS:9CF2 (link
  0x1E3) with DS:9CEE the caster and the remembered target DS:9CE6; the redraw tpov_00ec:2ed1 trapped and the member
  pick tpov_00ec:3497(var target, 1, 1, prompt) answered from the case (a member or nil). Out: done, DS:9CE6, the
  list DS:AD3A / DS:AD3B + 4·k as member indexes.
- trigger: the class dispatch tpov_00e2:04dd(class, var creature) outside a fight on a party DS:9CF2 (link 0x1E3) with
  random effect records, DS:A7D1 (the effect pending), DS:A7D2 (element bits), DS:A7D8 (damage), DS:A7D5 (the spell),
  DS:9CEE (the current character, for the magic-resistance test :0406's casting level) and record 0x1EB (magic
  resistance) / 0x1A5 (:0487's bits). The handler call tpov_00e2:00bd(id, creature, node, removed) is trapped and logged
  (the handlers are another lane's). Out: the calls [id, creature, node index, removed], DS:A7D1, DS:A7D8, RandSeed.
- save: the saving throw tpov_00e2:12c9(creature, type, modifier) on records with or without effect 0x76 (and class
  0x0C ids; the handler call :00bd trapped and logged): the answer, DS:A7D0 (the roll), the calls, RandSeed.
- dice: tpov_00e2:1374(count, sides) on RandSeed (Pascal order: count pushed first).
Output holds only the program's answers and the made-up records (no game text).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1FE
U_BB, U_EC, U_E2 = 0x29D34, 0x33E9E, 0x31810
BUILD = U_BB + 0x6DFB
CANCAST, LIST, RANGE, DURATION = U_BB + 0x0000, U_BB + 0x09DE, U_BB + 0x0D5B, U_BB + 0x0E1D
LEVEL = U_EC + 0x2D90
DICE = U_E2 + 0x1374
SPELLS, ROUTINES = 0x651A, 0xAB3E
CURRENT, MODE, ITEMUSE, SEED = 0x9CEE, 0x880C, 0xAE61, 0x7DD8
IDS, COUNTS, NODES = 0x83BF, 0x8332, 0x832E
HEADINGS = 0x0AAC  # the heading strings DS:0AAC + 0x29·level (the node's text is compared to find its level)
GETMEM, FREEMEM = 0x848F, 0x84A4
SPELL, TCOUNT, TLIST, AREA = 0xA7D5, 0xAD3A, 0xAD3B, 0x87F8
U_EC_TRAPS = {0x2601: 10, 0x1B08: 12, 0x1BEF: 0, 0x0EBF: 4, 0x0C95: 4}  # 0c95: the icon and status panel redraw
PLAIN = [0x1E55, 0x1E8F, 0x1ECE, 0x22E9, 0x250F, 0x2548, 0x275E, 0x2797, 0x2833, 0x2ED5, 0x3446, 0x347F, 0x3CB6, 0x4457,
         0x4ABA, 0x4AF4, 0x4CAC, 0x4DCB, 0x4E8B, 0x59AD, 0x59E7]
# the routines of the resolution with their own damage or strength (s176): 4, 9, 15, 20, 65, 66, 72, 74, 87, 42, 32
MORE = [0x1E12, 0x1EFC, 0x2284, 0x2317, 0x3DEF, 0x3E29, 0x40E3, 0x418B, 0x4A71, 0x32C8, 0x27D2]
# s176 lane A3: 73 Dispel Evil (an effect add on the current member, then the plain resolution); its cases come last
EXTRA = [0x412A]
ROUTINES_RUN = PLAIN + MORE + EXTRA
EFFECT = 9
PICK, HEAD, REMEMBERED = U_BB + 0x10E6, 0x9CF2, 0x9CE6
DISPATCH, CALL_HANDLER = U_E2 + 0x04DD, U_E2 + 0x00BD
PENDING, ELEMENT, DAMAGE = 0xA7D1, 0xA7D2, 0xA7D8
HANDLERS = 0x1AA42 + 0x32F6  # tpov_007c:32f6, the effect handler table (the handlers on removal and by class run)
LAST = 126


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not v1.10 (data segment %#x)' % e.dseg)
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_start(0, FREEMEM, Emu.ret(6))
        self.log = []
        for off, n in U_EC_TRAPS.items():
            e.trap_ovr(U_EC + off, self._rec('ec:%04x' % off, n))
        e.trap_start(0x47F, 0xD1A, self._rec('root:047f:0d1a', 0))  # the hold: global byte +0x11 × 100 ms (Delay)
        e.call(HANDLERS)
        e.call(BUILD)
        self.heap_mark = e.heap
        self.mem_snapshot = e.rb(0, 0x100000)

    def _getmem(self, em):
        from unicorn.x86_const import UC_X86_REG_DX
        size = em.arg(0)
        seg, off = em.alloc(max(size, 1))
        em.pop_ret(2, off)
        em.uc.reg_write(UC_X86_REG_DX, seg)

    def _rec(self, name, n):
        def f(em):
            self.log.append(name)
            em.pop_ret(n)
        return f

    def fresh(self, rng):
        e = self.e
        e.wb(0, self.mem_snapshot)
        e.heap = self.heap_mark
        seed = rng.getrandbits(32)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        return seed

    def seed(self):
        return self.e.dsw(SEED) | self.e.dsw(SEED + 2) << 16

    def build(self, recs):
        e = self.e
        ptrs = []
        for r in recs:
            p = e.alloc(REC)
            e.wb(lin(p), bytes.fromhex(r['record']))
            prev = None
            for ef in r.get('effects', []):
                q = e.alloc(EFFECT)
                e.wb(lin(q), bytes.fromhex(ef) + bytes(4))
                if prev is None:
                    e.wb(lin(p) + 0x143, struct.pack('<HH', q[1], q[0]))
                else:
                    e.wb(lin(prev) + 5, struct.pack('<HH', q[1], q[0]))
                prev = q
            ptrs.append(p)
        return ptrs

    def effects(self, p):
        e = self.e
        out = []
        o, s = struct.unpack('<HH', e.rb(lin(p) + 0x143, 4))
        while (o, s) != (0, 0) and len(out) < 50:
            b = e.rb(s * 16 + o, EFFECT)
            out.append(b[:5].hex())
            o, s = struct.unpack('<HH', b[5:9])
        return out

    def routine(self, case):
        e = self.e
        self.log = []
        ptrs = self.build(case['creatures'])
        before = [e.rb(lin(p), REC) for p in ptrs]
        area = e.alloc(1024)
        e.wb(lin(area), bytes.fromhex(case['area']))
        e.set_dsptr(AREA, area)
        e.set_dsptr(CURRENT, ptrs[0])
        e.set_dsb(MODE, 0)
        e.set_dsb(ITEMUSE, 0)
        e.set_dsb(SPELL, case['spell'])
        tg = case['targets']
        e.set_dsb(TCOUNT, len(tg))
        for k, t in enumerate(tg):
            e.wb(e.ds(TLIST + 4 * k), struct.pack('<HH', ptrs[t][1], ptrs[t][0]) if t >= 0 else bytes(4))
        e.call(U_BB + ROUTINES_RUN[case['routine']], limit=50_000_000)
        res_a7dc = e.dsb(0xA7DC)
        cells = {'a7e9': e.dsb(0xA7E9), 'a7de': e.dsb(0xA7DE), 'a7d6': e.dsb(0xA7D6)}
        res = {'creatures': [], 'seedAfter': self.seed(), 'log': self.log, 'a7dc': res_a7dc, **cells}
        for p, b in zip(ptrs, before):
            rec = e.rb(lin(p), REC)
            res['creatures'].append({'changed': [[i, rec[i]] for i in range(REC) if rec[i] != b[i]
                                                 and not 0x143 <= i < 0x147],
                                     'effects': self.effects(p)})
        return res

    def table(self):
        e = self.e
        routines = []
        for i in range(LAST + 1):
            off, seg = struct.unpack('<HH', e.rb(e.ds(ROUTINES + 4 * i), 4))
            routines.append(struct.unpack('<H', e.rb(seg * 16 + off + 2, 2))[0] if seg in e.stubs else None)
        return {'spells': e.rb(e.ds(SPELLS + 16), 16 * LAST).hex(), 'routines': routines}

    def cancast(self, case):
        e = self.e
        p = self.build(case['creatures'])[0]
        e.set_dsb(MODE, 5 if case['fight'] else 0)
        return {'answer': e.call(CANCAST, [p[0], p[1], case['id'], case['scroll']])[0] & 0xFF}

    def level(self, case):
        e = self.e
        p = self.build(case['creatures'])[0]
        e.set_dsptr(CURRENT, p)
        e.set_dsb(ITEMUSE, case['item'])
        lv = e.call(LEVEL, [case['id'], case['cap']])[0] & 0xFF
        rg = e.call(RANGE, [case['id']])[0] & 0xFF
        du = e.call(DURATION, [case['id']])[0]
        return {'level': lv, 'range': rg, 'duration': du, 'seedAfter': self.seed()}

    def _member(self, em):
        o, sg = em.arg(0), em.arg(2)
        a = self.member_answer
        em.wb(sg * 16 + o, struct.pack('<HH', a[1], a[0]) if a else bytes(4))
        em.pop_ret(12)

    def pick(self, case):
        e = self.e
        ptrs = self.build(case['creatures'])
        for a, b in zip(ptrs, ptrs[1:] + [None]):
            e.wb(lin(a) + 0x1E3, struct.pack('<HH', b[1], b[0]) if b else bytes(4))
        e.set_dsptr(HEAD, ptrs[0])
        e.set_dsptr(CURRENT, ptrs[case['current']])
        e.set_dsptr(REMEMBERED, ptrs[case['remembered']] if case['remembered'] >= 0 else (0, 0))
        self.member_answer = ptrs[case['member']] if case['member'] >= 0 else None
        e.trap_ovr(U_EC + 0x2ED1, Emu.ret(0))
        e.trap_ovr(U_EC + 0x3497, self._member)
        done = e.alloc(2)
        e.call(PICK, [case['spell'], 0, done[0], done[1]])

        def index(p):
            return ptrs.index(p) if p in ptrs else (-1 if p == (0, 0) else -2)
        n = e.dsb(TCOUNT)
        return {'done': e.rb(lin(done), 1)[0], 'remembered': index(e.dsptr(REMEMBERED)),
                'targets': [index(e.dsptr(TLIST + 4 * k)) for k in range(n)]}

    def _handler(self, em):
        # tpov_00e2:00bd(id, var creature, node, removed): Pascal order, removed pushed last
        removed, node_o, node_s, cr_o, cr_s, hid = (em.arg(0), em.arg(2), em.arg(4), em.arg(6), em.arg(8), em.arg(10))
        # the creature argument is the address of the caller's far pointer to it (a var parameter)
        po, ps = struct.unpack('<HH', em.rb(cr_s * 16 + cr_o, 4))
        self.calls.append([hid & 0xFF, self.cindex.get((ps, po), -2), self.nindex.get((node_s, node_o), [-2, -2]),
                           removed & 0xFF])
        em.pop_ret(12)

    def trigger(self, case):
        e = self.e
        ptrs = self.build(case['creatures'])
        for a, b in zip(ptrs, ptrs[1:] + [None]):
            e.wb(lin(a) + 0x1E3, struct.pack('<HH', b[1], b[0]) if b else bytes(4))
        e.set_dsptr(HEAD, ptrs[0])
        e.set_dsptr(CURRENT, ptrs[case['current']])
        e.set_dsb(MODE, 0)
        e.set_dsb(ITEMUSE, 0)
        e.set_dsb(PENDING, case['pending'])
        e.set_dsb(ELEMENT, case['element'])
        e.set_dsw(DAMAGE, case['damage'])
        e.set_dsb(SPELL, case['spell'])
        self.cindex = {p: i for i, p in enumerate(ptrs)}
        self.nindex = {}
        for i, p in enumerate(ptrs):
            o, sg = struct.unpack('<HH', e.rb(lin(p) + 0x143, 4))
            k = 0
            while (o, sg) != (0, 0):
                self.nindex[(sg, o)] = [i, k]
                o, sg = struct.unpack('<HH', e.rb(sg * 16 + o + 5, 4))
                k += 1
        self.calls = []
        e.trap_ovr(CALL_HANDLER, self._handler)
        var = e.alloc(4)
        t = ptrs[case['target']]
        e.wb(lin(var), struct.pack('<HH', t[1], t[0]))
        e.call(DISPATCH, [case['class'], var[0], var[1]])
        return {'calls': self.calls, 'pending': e.dsb(PENDING), 'damage': e.dsw(DAMAGE), 'seedAfter': self.seed()}

    def save(self, case):
        e = self.e
        ptrs = self.build(case['creatures'])
        self.cindex = {p: i for i, p in enumerate(ptrs)}
        self.nindex = {}
        self.calls = []
        e.trap_ovr(CALL_HANDLER, self._handler)
        p = ptrs[0]
        ans = e.call(U_E2 + 0x12C9, [p[0], p[1], case['type'], case['mod']])[0] & 0xFF
        return {'answer': ans, 'roll': e.dsb(0xA7D0), 'calls': [c[0] for c in self.calls], 'seedAfter': self.seed()}

    def dice(self, case):
        e = self.e
        v = e.call(DICE, [case['count'], case['sides']])[0] & 0xFF
        return {'value': v, 'seedAfter': self.seed()}

    def list(self, case):
        e = self.e
        p = self.build(case['creatures'])[0]
        e.set_dsptr(CURRENT, p)
        heads = [e.rb(e.ds(HEADINGS + 0x29 * lv), 0x29) for lv in range(10)]
        res = {'ok': e.call(LIST, [case['mode']])[0] & 0xFF}
        nodes = []
        o, s = e.dsw(NODES), e.dsw(NODES + 2)
        while (o, s) != (0, 0) and len(nodes) < 300:
            b = e.rb(s * 16 + o, 0x2E)
            text = bytes(b[1:1 + b[0]])
            if b[0x29]:
                lv = [k for k, h in enumerate(heads) if bytes(h[1:1 + h[0]]) == text]
                nodes.append(['h', lv[0] if lv else -1])
            else:
                nodes.append(['r', 1 if text.startswith(b' *') or text.endswith(b' *') or b'*' in text[:3] else 0])
            o, s = struct.unpack('<HH', b[0x2A:0x2E])
        res['nodes'] = nodes
        res['ids'] = list(e.rb(e.ds(IDS), 141))
        res['counts'] = list(e.rb(e.ds(COUNTS), 141))
        return res


def creature(rng):
    c = bytearray(rng.getrandbits(8) for _ in range(REC))
    for o in (0x143, 0x1A7, 0x1E3, 0x1E7):
        c[o:o + 4] = bytes(4)
    c[0x1AB:0x1DF] = bytes(52)
    if rng.random() < 0.5:  # a readied body armour pointer (only compared with nil)
        c[0x1B3:0x1B7] = bytes([rng.randrange(1, 256), 0, rng.randrange(1, 256), 0])
    for o in range(0x10, 0x1E):
        c[o] = rng.choice([3, 8, 9, 10, 12, 15, 18, rng.randrange(0, 256)])
    c[0xAD] = rng.choice([5, 5, rng.randrange(0, 8)])
    for o in range(0x151, 0x15F):
        c[o] = rng.choice([0, 0, 0, 1, 6, 7, 8, 9, 10, 11, 14, 20, 31, 35, rng.randrange(0, 256)])
    c[0x139] = rng.choice([0, 0, 3, 8, 12, rng.randrange(0, 256)])
    return c


def pack(c):
    return {'record': bytes(c).hex()}


def make_cases(rng, scale, table):
    spells = bytes.fromhex(table['spells'])
    cases = []
    for _ in range(400 * scale):
        c = creature(rng)
        cases.append({'kind': 'cancast', 'id': rng.randrange(0, 256), 'scroll': rng.choice([0, 1]),
                      'fight': rng.choice([0, 1]), 'creatures': [pack(c)]})
    for _ in range(400 * scale):
        c = creature(rng)
        cases.append({'kind': 'level', 'id': rng.choice([rng.randrange(1, LAST + 1), 0x1A, 0x39, 0x3B, 0x3D, 0x79,
                                                         0x7A, 0x7D]),
                      'item': rng.choice([0, 0, 1]), 'cap': rng.choice([0, 1]), 'creatures': [pack(c)]})
    for _ in range(100 * scale):
        cases.append({'kind': 'dice', 'sides': rng.randrange(0, 21), 'count': rng.randrange(0, 10)})
    for mode in (0, 1, 4, 5):
        for _ in range(60 * scale):
            c = creature(rng)
            for i in range(141):
                c[0x1E + i] = rng.choice([0, 0, 0, rng.randrange(1, LAST + 1), rng.randrange(1, LAST + 1) | 0x80])
            for i in range(1, LAST + 1):
                c[0xB2 + i] = rng.choice([0, 0, 0, 1])
            for i in range(0x17D, 0x198):
                c[i] = rng.choice([0, 0, 1, 2])
            cases.append({'kind': 'list', 'mode': mode, 'creatures': [pack(c)]})
    return cases


# the ids tpov_00e2:04dd runs by class (classes 1..0x18): an earlier record of one of them would run its handler
# (another lane's port), so the routine cases add earlier records only of other ids
CLASSED = {0x19, 0x45, 0x25, 0x56, 0x65, 0x66, 0x79, 0x41, 0x73, 0x20, 0x58, 0x40, 0x68, 0x6C, 0x1D, 0x69, 0x78, 0x4B,
           0x74, 0x1C, 0x29, 0x3C, 0x42, 0x43, 0x50, 0x51, 0x70, 0x52, 0x67, 0x7D, 0x0A, 0x11, 0x14, 0x3F, 0x39, 0x06,
           0x28, 0x32, 0x36, 0x3D, 0x49, 0x4F, 0x5D, 0x62, 0x77, 0x03, 0x1B, 0x1F, 0x34, 0x35, 0x6A, 0x33, 0x38, 0x59,
           0x64, 0x12, 0x4C, 0x5C, 0x5F, 0x7B, 0x01, 0x02, 0x1A, 0x21, 0x24, 0x31, 0x04, 0x08, 0x09, 0x0D, 0x1E, 0x2D,
           0x2E, 0x76, 0x47, 0x7A, 0x5E, 0x61, 0x7E, 0x46, 0x53, 0x54, 0x55, 0x5A, 0x5B, 0x60, 0x3A, 0x75, 0x0B, 0x15,
           0x44, 0x2F, 0x30, 0x4A, 0x27, 0x2A, 0x63, 0x17, 0x23}


def routine_cases(rng, scale, table, base=0, which=PLAIN, rounds=10):
    spells = bytes.fromhex(table['spells'])
    routines = table['routines']
    cases = []
    for _ in range(rounds * scale):
        for ri, r in enumerate(which, base):
            for spell in [i for i in range(1, LAST + 1) if routines[i] == r]:
                n = rng.randrange(1, 5)
                cs = []
                for _ in range(n):
                    c = creature(rng)
                    for o in range(0x132, 0x137):  # saves around the 1d20
                        c[o] = rng.randrange(2, 22)
                    c[0x1E0] = rng.choice([0, 0, 1, 2, 0xFE])
                    c[0x1F2] = rng.randrange(0, 40)
                    c[0x1F1] = rng.randrange(0, 40)
                    c[0x1EF] = rng.choice([0, 0, 1])
                    c[0x1ED] = rng.choice([0, 0, 0, 0, 1, 2, 3, 4, 5, 6])  # status (0 okay)
                    c[0x1FC] = rng.choice([1, 2, 5, 10, 20, 40, rng.randrange(0, 256)])  # HP
                    c[0x1EB] = 0  # no magic resistance (tpov_00e2:0406, the class dispatch's: another lane's port)
                    ef = []
                    eff = spells[16 * (spell - 1) + 10]
                    if eff and eff not in CLASSED and rng.random() < 0.3:  # an earlier record of the spell's own effect (flag 0)
                        ef.append(bytes([eff, rng.choice([0, 0, 5, 300]) & 0xFF, 0, rng.randrange(256), 0]).hex())
                    cs.append({'record': bytes(c).hex(), 'effects': ef})
                targets = [rng.randrange(n) for _ in range(rng.randrange(0, 4))]
                cases.append({'kind': 'routine', 'routine': ri, 'spell': spell, 'creatures': cs, 'targets': targets,
                              'area': bytes(rng.choice([0, 0, 1, 2, 3, 4, 5, rng.randrange(256)])
                                            for _ in range(1024)).hex()})
    return cases


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = Oracle(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    rng = random.Random(20261212)
    table = o.table()
    out, errors = [], 0
    prng = random.Random(20261215)
    picks = []
    for _ in range(3 * scale):
        for spell in range(1, LAST + 1):
            n = prng.randrange(1, 7)
            picks.append({'kind': 'pick', 'spell': spell, 'current': prng.randrange(n),
                          'remembered': prng.choice([-1, prng.randrange(n)]), 'member': prng.choice([-1, prng.randrange(n)]),
                          'creatures': [{'record': bytes(creature(prng)).hex()} for _ in range(n)]})
    trng = random.Random(20261216)
    triggers = []
    pool = sorted(CLASSED | {0x15, 0x2D, 0x2E, 0x31})
    for _ in range(600 * scale):
        n = trng.randrange(1, 5)
        cs = []
        for _ in range(n):
            c = creature(trng)
            c[0x1EB] = trng.choice([0, 0, 0, 5, 30, 60, 100, trng.randrange(256)])
            c[0x1A5] = trng.choice([0, 0, 8, 0x10, 0x18, trng.randrange(256)])
            ef = [bytes([trng.choice(pool), trng.randrange(256), trng.choice([0, 0, 1]), trng.randrange(256),
                         trng.choice([0, 1])]).hex() for _ in range(trng.choice([0, 2, 4, 8, 12]))]
            cs.append({'record': bytes(c).hex(), 'effects': ef})
        triggers.append({'kind': 'trigger', 'class': trng.choice(list(range(0, 0x1A)) + [6, 9, 6, 9]),
                         'target': trng.randrange(n), 'current': trng.randrange(n),
                         'pending': trng.choice([0, 0x5B, 0x52, trng.randrange(256)]),
                         'element': trng.choice([0, 8, 0x40, 0x80, 0xC8, trng.randrange(256)]),
                         'damage': trng.choice([0, 5, 30, trng.randrange(65536)]),
                         'spell': trng.randrange(1, LAST + 1), 'creatures': cs})
    srng = random.Random(20261217)
    saves = []
    for _ in range(400 * scale):
        c = creature(srng)
        for off in range(0x132, 0x137):
            c[off] = srng.randrange(0, 24)
        c[0x1E0] = srng.choice([0, 0, 1, 3, 0xFE, srng.randrange(256)])
        ef = []
        if srng.random() < 0.3:
            ef.append(bytes([0x76, 5, 0, 0, 0]).hex())
        if srng.random() < 0.3:
            ef.append(bytes([srng.choice([0x08, 0x09, 0x0A, 0x0D, 0x11, 0x31, 0x7E, 0x33]), 5, 0, srng.randrange(256),
                             0]).hex())
        saves.append({'kind': 'save', 'type': srng.randrange(0, 5), 'mod': srng.choice([0, 0, 2, 0xFE, 0xFC, 4]),
                      'creatures': [{'record': bytes(c).hex(), 'effects': ef}]})
    every = (make_cases(rng, scale, table) + routine_cases(random.Random(20261213), scale, table)
             + routine_cases(random.Random(20261214), scale, table, len(PLAIN), MORE, 25) + picks + triggers + saves
             + routine_cases(random.Random(20261218), scale, table, len(PLAIN) + len(MORE), EXTRA, 25))
    for i, c in enumerate(every):
        c['seed'] = o.fresh(rng)
        try:
            c['result'] = getattr(o, c['kind'])(c)
        except Exception as x:  # a case the emulation cannot finish is reported, not kept
            errors += 1
            print('case %d %s: %s' % (i, c['kind'], x), file=sys.stderr)
            continue
        out.append(c)
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / GAME.EXE v1.10 run under unicorn (tools/scripts/pod_spell_oracle.py)',
                   'table': table, 'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases, %d not finished' % (len(out), errors))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
