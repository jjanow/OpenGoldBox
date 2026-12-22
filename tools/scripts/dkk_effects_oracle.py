#!/usr/bin/env python3
"""DKoK v1.10's effect handlers (docs/re/dkk-effects.md) from the program itself, for DkkEffectsTests.

    python3 -P -E dkk_effects_oracle.py GAMEDIR OUT.json [IDS]

The program's own installer tpov_0068:2948 fills the handler table DS:BE7E + 4 x id; "handlers": each id's routine (var c,
node, removed) is far-called on three random 216-byte records [c, current, other] with random cells DS:BE6A..BE81, a combat
record (c +0xBD) and the area list (other, current) the area search tpov_00fd:08d6 answers. "drain": tpov_0068:14c7 with the
real hit points and spell trim, on records with class levels. "terrain": tpov_00c5:0c65 with the probe answering the flags.
"ability": tpov_00c5:16d8 without items or effects. "gaps" and
the kinds after it (more()): the handlers' rare branches, with items, effects and distances set up for them, and the engine
routines of tpov_00c5 with the effect list running for real. "save": tpov_00c5:10f8. Routines that draw, wait or change state elsewhere
are trapped and logged in order (TRAPS). Nothing from the game is stored: records are random bytes, the output is the
program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu, STACKSEG  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC, NEXT, HEAD, CUR, CASTER = 0xD8, 0xB9, 0xA2C6, 0xA2C2, 0xDC
CELLS, NCELLS = 0xBE6A, 0x18
ELSEWHERE = {67, 68, 78, 81, 85, 90, 100, 104}  # the drain; a spell cast, a pick, a cone (the fight's own tests)
TRAPS = [  # (name, unit, offset, argument bytes)
    ('add', 0xC5, 0x1257, 12), ('save', 0xC5, 0x10F8, 8), ('status', 0xC5, 0x00C8, 10), ('remove', 0xC5, 0x01C6, 10),
    ('damage', 0xC5, 0x1C52, 10), ('line', 0xCF, 0x1A21, 12), ('message', 0xCF, 0x24BC, 10), ('distance', 0xCF, 0x2ACF, 8),
    ('find', 0xCF, 0x2687, 10), ('handler', 0xC5, 0x0185, 12), ('addmsg', 0xC5, 0x1F86, 20), ('heal', 0xC5, 0x206F, 8),
    ('healed', 0xCF, 0x2813, 4), ('recalc', 0xCF, 0x0E46, 4), ('clear', 0xCF, 0x1B08, 0), ('show', 0xCF, 0x0C44, 4),
    ('drop', 0xCF, 0x1824, 8), ('drop2', 0xCF, 0x18FB, 8), ('07ba', 0xCF, 0x0959, 6), ('forget', 0xCF, 0x17C4, 6),
    ('end', 0xCF, 0x2BAC, 4), ('pos', 0x102, 0x0D61, 4), ('pos2', 0x102, 0x0D89, 4), ('pos3', 0x102, 0x0DB1, 4),
    ('pos4', 0x102, 0x0DD9, 4), ('screen', 0xCF, 0x39BD, 6), ('area', 0xFD, 0x08D6, 14), ('class', 0xE5, 0x050B, 4),
    ('onscreen', 0x102, 0x08C6, 6), ('redraw', 0x102, 0x0B0E, 8), ('probe', 0x102, 0x0E33, 22), ('picture', 0xCF, 0x1D0B, 2),
    ('flight', 0xCF, 0x1DA5, 12),
]
QUIET = {'clear', 'show', 'pos', 'pos2', 'pos3', 'pos4', 'screen', 'area', 'onscreen', 'redraw', 'probe', 'find', 'distance',
         'picture', 'flight'}
POINTERS = ((0x3A, 4), (0x7D, 4), (0x81, 0x34), (NEXT, 0xC6 - NEXT))  # effects, items, readied, next / combat / caster
SMALL = [0, 0, 1, 2, 3, 5, 6, 0x0A, 0x12, 0x80, 0xFF]


class Dkk(Emu):
    def __init__(self, game):
        rd = lambda n: open(os.path.join(game, n), 'rb').read()  # noqa: E731
        super().__init__(rd('START.EXE'), rd('GAME.OVR'))
        self.call(self.at(0x68, 0x2948))
        self.table = {i: self.dsptr(0xBE7E + 4 * i) for i in range(1, 122)}
        self.t = None
        for name, unit, off, nb in TRAPS:
            self.trap_ovr(self.at(unit, off), self.logger(name, nb))
        for off in (0x11E8, 0x1233):
            self.trap_ovr(self.at(0xC5, off), Dkk.dice)
        self.trap_start(0, 0x5996, Emu.ret(0))
        self.trap_start(0, 0xA2AF, Dkk.getmem)  # System GetMem, FreeMem: the private heap
        self.trap_start(0, 0xA2C4, Emu.ret(6))

    def getmem(self):
        seg, off = self.alloc(self.arg(0))
        self.uc.reg_write(UC_X86_REG_DX, seg)
        self.pop_ret(2, off)

    def at(self, unit, off):
        return self.stubs[unit][0] + off

    def lin(self, p):
        return p[0] * 16 + p[1]

    def dice(self):
        t = self.t
        sides, count = self.arg(0) & 0xFF, self.arg(2) & 0xFF
        d = [t['rng'].randrange(1, sides + 1) if sides else 0 for _ in range(count)]
        if t.get('force'):
            d = [t['force'].pop(0)]
        t['calls'].append(['dice', sides, count, d])
        self.pop_ret(4, sum(d) & 0xFF)

    def who(self, seg, off):
        return self.t['ptrs'].index((seg, off)) if (seg, off) in self.t['ptrs'] else -1

    def logger(self, name, nb):
        def fn(e):
            t = e.t
            a = [e.arg(k) for k in range(0, nb, 2)]
            ax = 0
            w = e.who(a[-1], a[-2]) if nb >= 4 else -1
            row = [name, w]
            if name == 'save':
                ax = t['rng'].randrange(2)
                row += [a[1] & 0xFF, a[0] & 0xFF, ax]
            elif name == 'add':
                row += [a[3] & 0xFF, a[2], a[1] & 0xFF, a[0] & 0xFF]
            elif name == 'addmsg':  # id, minutes, param, on-remove, save negates, saved, text
                row += [a[7] & 0xFF, a[6], a[5] & 0xFF, a[4] & 0xFF, a[3] & 0xFF, a[2] & 0xFF, a[0]]
                if t.get('sticks') and not (a[3] & 0xFF and a[2] & 0xFF):
                    t['have'].add(a[7] & 0xFF)
            elif name == 'find':
                ax = int((a[2] & 0xFF) in t['have'])
            elif name == 'distance':
                ax = t.get('dist', 3)
            elif name == 'heal':
                row += [a[1] & 0xFF, a[0] & 0xFF]
                ax = 1
            elif name == 'status':
                row += [a[2] & 0xFF, a[0]]
            elif name == 'remove':
                row += [a[2] & 0xFF]
            elif name == 'damage':
                row += [a[2] & 0xFF, a[1] & 0xFF, a[0] & 0xFF]
            elif name in ('line', 'message'):
                row += [a[0 if name == 'message' else 2]]
            elif name == 'handler':
                row += [a[5] & 0xFF, a[0] & 0xFF]
            elif name == 'forget':
                row += [a[0] & 0xFF]
            elif name == 'drop2':
                row += [e.rb(a[1] * 16 + a[0], 0x3F).hex()]
            elif name == 'area':
                e.set_dsb(0xBD7E, 3)
                for i in range(3):
                    e.set_dsb(0xBD7C + 3 * (i + 1), i + 1)
                    e.set_dsptr(0xBC1D + 4 * (i + 1), t['ptrs'][i])
            elif name == 'onscreen':
                ax = 1
            elif name == 'probe':  # (terrain under, stinking flag, ..., deadly flag): flags[&local_e], [&local_f]
                e.wb(a[1] * 16 + a[0], [t['deadly']])
                e.wb(a[3] * 16 + a[2], [t['stinking']])
            if name not in QUIET:
                t['calls'].append(row)
            e.pop_ret(nb, ax)
        return fn

    def place(self, recs, current=1):
        self.reset_heap()
        self.ptrs = [self.alloc(REC) for _ in recs]
        self.casters = [self.alloc(CASTER) if len(r) > REC else (0, 0) for r in recs]
        for i, r in enumerate(recs):
            nxt = self.ptrs[i + 1] if i + 1 < len(recs) else (0, 0)
            self.wb(self.lin(self.ptrs[i]), r[:REC])
            self.wb(self.lin(self.ptrs[i]) + NEXT, struct.pack('<HH', nxt[1], nxt[0]))
            self.wb(self.lin(self.ptrs[i]) + 0xC2, struct.pack('<HH', self.casters[i][1], self.casters[i][0]))
            if len(r) > REC:
                self.wb(self.lin(self.casters[i]), r[REC:])
        self.set_dsptr(HEAD, self.ptrs[0])
        self.set_dsptr(CUR, self.ptrs[current])
        return self.ptrs

    def back(self, recs):
        out = []
        for i, r in enumerate(recs):
            new = self.rb(self.lin(self.ptrs[i]), REC)
            if len(r) > REC:
                new += self.rb(self.lin(self.casters[i]), CASTER)
            out.append([[k, new[k]] for k in range(len(r)) if new[k] != r[k] and not (NEXT <= k < 0xC6)])
        return out

    def run(self, where, args):
        self.wb(STACKSEG * 16 + 0xF000, bytes(0xFF0))
        return self.call(where, args, limit=2_000_000)[0]


def record(rng):
    b = bytearray(rng.choice(SMALL) if rng.randrange(3) else rng.randrange(256) for _ in range(REC))
    for off, n in POINTERS:
        b[off:off + n] = bytes(n)
    b[0xC9] = rng.randrange(2)
    b[0x48] &= 0x7F  # handler 110 divides the paladin's level unsigned
    return b


def begin(e, rng, **kw):
    e.t = dict(rng=rng, calls=[], have=set(), ptrs=e.ptrs, **kw)
    return e.t


def handler_trial(e, rng, rid):
    recs = [record(rng) for _ in range(3)]
    ptrs = e.place(recs)
    combat = bytearray(rng.randrange(256) if rng.randrange(3) else 0 for _ in range(0x20))
    combat[0x0A:0x0E] = struct.pack('<HH', ptrs[2][1], ptrs[2][0])
    cs = e.alloc(0x20)
    e.wb(e.lin(cs), combat)
    e.wb(e.lin(ptrs[0]) + 0xBD, struct.pack('<HH', cs[1], cs[0]))
    cell = e.alloc(4)
    e.wb(e.lin(cell), struct.pack('<HH', ptrs[0][1], ptrs[0][0]))
    node = bytearray(rng.randrange(256) for _ in range(0x40))
    node[0] = rid
    node[3] = rng.choice(SMALL + [rng.randrange(256)])
    ns = e.alloc(0x40)
    e.wb(e.lin(ns), node)
    cells = bytearray(rng.choice(SMALL) if rng.randrange(2) else rng.randrange(256) for _ in range(NCELLS))
    cells[5] = cells[4]  # two cells here, one in Core
    if rid in (59, 63, 48, 71):
        cells[6] = rng.randrange(0, 115)
    e.wb(e.ds(CELLS), cells)
    fight = rng.choice([0, 5, 5])
    e.set_dsb(0x8C4E, fight)
    e.set_dsb(0xC466, rng.randrange(1, 256))
    rnd = rng.choice([0, 0, 1, 2, rng.randrange(256)])
    e.set_dsb(0xC471, rnd)
    removed = rng.randrange(2)
    t = begin(e, rng, sticks=rid == 72)  # the terror looks for its effect afterwards
    out = dict(kind='handlers', id=rid, removed=removed, fight=fight, round=rnd, recs=[r.hex() for r in recs],
               combat=combat.hex(), node=node.hex(), cells=cells.hex())
    try:
        e.run(e.table[rid], [cell[0], cell[1], ns[0], 0, removed])
    except Exception as x:  # noqa: BLE001
        return dict(out, error=str(x)[:120], calls=t['calls'])
    return dict(out, calls=t['calls'], out=e.back(recs), outcells=e.rb(e.ds(CELLS), NCELLS).hex(),
                outcombat=e.rb(e.lin(cs), 0x20).hex(), outnode=e.rb(e.lin(ns), 0x40).hex())


def member(rng):
    """A record with class levels a party member can have, and its caster part."""
    b = bytearray(rng.randrange(256) for _ in range(REC + CASTER))
    for off, n in POINTERS:
        b[off:off + n] = bytes(n)
    b[0x45:0x55] = bytes(16)
    for k in rng.sample([0, 2, 3, 4, 5, 6, 7], rng.choice([1, 1, 1, 2, 2, 3])):
        b[0x45 + k] = rng.randint(1, 14)
        b[0x4D + k] = rng.choice([0, 0, rng.randint(0, 14)])
    b[0x18], b[0x19] = [rng.randint(3, 19)] * 2
    b[0x22], b[0x23], b[0x24] = rng.randint(1, 3), rng.randint(0, 6), rng.randint(1, 2)
    b[0x28] = rng.randint(30, 200)
    b[0x6C] = rng.randint(1, b[0x28])
    b[0xD6] = rng.randint(1, b[0x28])
    b[0x6A] = rng.choice([0, 255, rng.randrange(256)])
    b[0x62:0x66] = struct.pack('<I', rng.randrange(0, 3_000_000))
    b[0x66:0x6A] = struct.pack('<I', rng.choice([0, rng.randrange(0, 3_000_000)]))
    for i in range(74):
        b[REC + i] = 0 if rng.randrange(2) else rng.randint(1, 100) | rng.choice([0, 0, 0x80])
    for i in range(32):
        b[REC + 0xBC + i] = rng.choice([0, 0, 1, 2, 3])
    return b


def drain_trial(e, rng):
    recs = [member(rng)]
    if rng.randrange(8) == 0:
        lvl = next(k for k in range(8) if recs[0][0x45 + k])
        recs[0][0x45:0x4D] = bytes(8)
        recs[0][0x45 + lvl] = 1
    ptrs = e.place(recs, 0)
    levels, moon = rng.randint(1, 2), rng.choice([0, 1, 2, 3])
    area = e.alloc(0x400)
    e.wb(e.lin(area) + 0x1F8, [0] + [moon] * 7)
    e.set_dsptr(0x8C2D, area)
    t = begin(e, rng)
    e.run(e.at(0x68, 0x14C7), [ptrs[0][0], ptrs[0][1], levels])
    return dict(kind='drain', levels=levels, moon=moon, recs=[recs[0].hex()], calls=t['calls'], out=e.back(recs))


def terrain_trial(e, rng):
    recs = [record(rng)]
    recs[0][0x31] = rng.choice([0, 0, 0, 3])
    recs[0][0x30] = rng.choice([0, 3, 4, 5, 5, 6, 6, 7, 12, 0xFF])
    recs[0][0xC8] = rng.choice([1, 1, 1, 0])
    ptrs = e.place(recs, 0)
    cs = e.alloc(0x20)
    spell = rng.choice([0, 9])
    e.wb(e.lin(cs), [spell])
    e.wb(e.lin(ptrs[0]) + 0xBD, struct.pack('<HH', cs[1], cs[0]))
    moved, stink, deadly, sticks = rng.randrange(2), int(rng.randrange(3) > 0), rng.randrange(2), rng.randrange(2)
    have = rng.choice([[], [], [], [0x1F], [0x63]])
    t = begin(e, rng, stinking=stink, deadly=deadly, sticks=sticks)
    t['have'] = set(have)
    e.run(e.at(0xC5, 0x0C65), [ptrs[0][0], ptrs[0][1], moved])
    return dict(kind='terrain', moved=moved, stinking=stink, deadly=deadly, sticks=sticks, have=have, spell=spell,
                recs=[recs[0].hex()], calls=t['calls'], out=e.back(recs))


def ability_trial(e, rng):
    recs = [member(rng)[:REC]]
    con = rng.randint(3, 25)
    recs[0][0x18] = con
    ptrs = e.place(recs, 0)
    ability = rng.choice([0, 1, 2, 3, 4, 4, 4, 4, 5])
    t = begin(e, rng)
    e.run(e.at(0xC5, 0x16D8), [ptrs[0][0], ptrs[0][1], ability])
    return dict(kind='ability', ability=ability, recs=[recs[0].hex()], calls=t['calls'], out=e.back(recs))


# ---- the branches the random trials above never reach, and the engine routines (s232) ----

ITEMS, AREA2, FOUND, CLOUDS, ARENA, BODIES, NBODIES = 0x9AA6, 0x8C31, 0xC31C, 0xC443, 0xBD7A, 0xBD3A, 0xBD79
WIDTH, HEIGHT, SEED = 50, 25, 0x84AC  # DKoK's RandSeed
SLOTTYPE = {0: 0x43, 11: 0x1E, 12: 0x0C}  # equipment slot: the item type the trials put there
IDLE = [5, 12, 14, 16, 19, 24, 38, 43, 44]  # ids whose handler is empty


class Gap(Dkk):
    """The effect list, its adds, removals, messages and the statuses run for real; the handlers are the trials' own."""
    def __init__(self, game, *real):
        super().__init__(game)
        for name, unit, off, _ in TRAPS:
            if name in real:
                self.traps.pop(self.unit_linear(self.at(unit, off))[0], None)
        for off, nb in ((0x5DC0, 2), (0x36C3, 0), (0x94CC, 2), (0x2D8E, 16)):
            self.trap_start(0, off, Emu.ret(nb))
        self.trap_ovr(self.at(0x102, 0x0FBD), Gap.falls)
        self.trap_ovr(self.at(0xCF, 0x1824), Gap.drop)
        if 'handler' not in real:
            self.trap_ovr(self.at(0xC5, 0x0185), Gap.handler)

    def handler(self):
        """[handler, whose, id, removed, the node's parameter]"""
        a = [self.arg(k) for k in range(0, 12, 2)]
        o, s = struct.unpack('<HH', self.rb(a[4] * 16 + a[3], 4))
        self.t['calls'].append(['handler', self.who(s, o), a[5] & 0xFF, a[0] & 0xFF, self.rb(a[2] * 16 + a[1], 4)[3] if a[1] or a[2] else -1])
        self.pop_ret(12)

    def drop(self):
        """[drop, whose, which of the items]"""
        w = self.who(self.arg(6), self.arg(4))
        self.t['calls'].append(['drop', w, self.t['items'][w].index((self.arg(2), self.arg(0)))])
        self.pop_ret(8)

    def falls(self):
        self.t['calls'].append(['falls', self.who(self.arg(2), self.arg(0))])
        self.pop_ret(4)

    def chain(self, i, nodes):
        """Gives record i the effect nodes [id, minutes, parameter, flag]."""
        at = self.lin(self.ptrs[i]) + 0x3A
        out = []
        for n in nodes:
            p = self.alloc(16)
            self.wb(self.lin(p), struct.pack('<BHBB', *n) + bytes(4))
            self.wb(at, struct.pack('<HH', p[1], p[0]))
            at = self.lin(p) + 5
            out.append(p)
        return out

    def effects(self, i):
        out, at = [], self.lin(self.ptrs[i]) + 0x3A
        while True:
            o, s = struct.unpack('<HH', self.rb(at, 4))
            if not (o or s) or len(out) > 30:
                return out
            out.append(list(struct.unpack('<BHBB', self.rb(s * 16 + o, 5))))
            at = s * 16 + o + 5

    def items(self, i, items):
        """The items [bytes, slot or -1] linked to record i; its slot pointers set."""
        at, out = self.lin(self.ptrs[i]) + 0x7D, []
        for it, slot in items:
            q = self.alloc(0x40)
            self.wb(self.lin(q), it)
            self.wb(at, struct.pack('<HH', q[1], q[0]))
            at = self.lin(q) + 0x2A
            if slot >= 0:
                self.wb(self.lin(self.ptrs[i]) + 0x81 + 4 * slot, struct.pack('<HH', q[1], q[0]))
            out.append(q)
        return out

    def combat(self, i, data):
        cs = self.alloc(0x20)
        self.wb(self.lin(cs), data)
        self.wb(self.lin(self.ptrs[i]) + 0xBD, struct.pack('<HH', cs[1], cs[0]))
        return cs

    def var(self, i):
        cell = self.alloc(4)
        self.wb(self.lin(cell), struct.pack('<HH', self.ptrs[i][1], self.ptrs[i][0]))
        return cell

    def varwho(self, cell):
        o, s = struct.unpack('<HH', self.rb(self.lin(cell), 4))
        return self.who(s, o)

    def diff(self, recs):
        return [[p for p in row if not 0x3A <= p[0] < 0x3E and not 0x7D <= p[0] < 0xB5] for row in self.back(recs)]


def item(rng, kind, **at):
    it = bytearray(rng.randrange(256) for _ in range(0x3F))
    it[0x2A:0x2E] = bytes(4)
    it[0x2E], it[0x34] = kind, 1
    for k, v in at.items():
        it[int(k[1:], 16)] = v
    return it


def weapons(rng, plus):
    """A readied weapon and, now and then, its ammunition; the type table's byte 14 says which one makes the blow."""
    out = [[item(rng, SLOTTYPE[0], x32=rng.choice(plus)), 0]]
    for slot in (11, 12):
        if rng.randrange(2):
            out.append([item(rng, SLOTTYPE[slot], x32=rng.choice(plus)), slot])
    return out


def gap_trial(e, rng, rid, case):
    """One handler call with what its rare branch needs (GAPS); everything the trial set is in the output."""
    recs = [record(rng) for _ in range(3)]
    for r in recs:
        r[0xC1] = 0
    node = bytearray(rng.randrange(256) for _ in range(9))
    node[0], node[5:9] = rid, bytes(4)
    cells = bytearray(rng.choice(SMALL) if rng.randrange(2) else rng.randrange(256) for _ in range(NCELLS))
    cells[5], cells[6], cells[0x0B] = cells[4], rng.randrange(1, 115), 0
    g = dict(removed=0, fight=5, round=rng.choice([0, 1, 7]), dist=3, current=1, force=[], have=[[], [], []], items=[[], [], []], targets=None)
    case(e, rng, recs, node, cells, g)
    ptrs = e.place(recs, g['current'])
    combat = bytearray(rng.randrange(256) if rng.randrange(3) else 0 for _ in range(0x20))
    combat[0x0A:0x0E] = struct.pack('<HH', ptrs[2][1], ptrs[2][0])
    combats = [e.combat(0, combat)] + [e.combat(i, bytes(0x20)) for i in (1, 2)]
    for i in range(3):
        e.chain(i, g['have'][i])
    items = [e.items(i, g['items'][i]) for i in range(3)]
    table = bytearray(rng.choice([0, 1, 2, 3, 0x10, 0x18, 8, 9, 0x88, 0x99]) for _ in range(16 * 128))
    e.wb(e.ds(ITEMS), table)
    ns = e.alloc(0x10)
    e.wb(e.lin(ns), node)
    e.wb(e.ds(CELLS), cells)
    for a, v in ((0x8C4E, g['fight']), (0xC466, 1), (0xC471, g['round'])):
        e.set_dsb(a, v)
    e.set_dsptr(0xC443, (0, 0))
    if g['targets'] is not None:
        e.set_dsb(FOUND, len(g['targets']))
        for k, w in enumerate(g['targets']):
            e.set_dsptr(FOUND + 1 + 4 * k, ptrs[w])
    cell = e.var(0)
    t = begin(e, rng, dist=g['dist'], force=list(g['force']), items=items)
    e.run(e.table[rid], [cell[0], cell[1], ns[0], 0, g['removed']])
    left = [[items[i].index(q) if q in items[i] else 99 for q in walk(e, i)] for i in range(3)]
    k = dict(kind='gaps', id=rid, recs=[r.hex() for r in recs], combat=combat.hex(), node=node.hex(), cells=cells.hex(), table=table.hex(), **g)
    k['items'] = [[[it.hex(), slot] for it, slot in row] for row in g['items']]
    del k['force']
    k.update(calls=t['calls'], out=e.diff(recs), outcells=e.rb(e.ds(CELLS), NCELLS).hex(), outcombat=e.rb(e.lin(combats[0]), 0x20).hex(),
             outnode=e.rb(e.lin(ns), 5).hex(), after=[e.effects(i) for i in range(3)], var=e.varwho(cell), left=left)
    if g['targets'] is not None:
        k['outtargets'] = [e.who(*e.dsptr(FOUND + 1 + 4 * i)) for i in range(len(g['targets']))]
    return k


def walk(e, i):
    at, out = e.lin(e.ptrs[i]) + 0x7D, []
    while len(out) < 30:
        o, s = struct.unpack('<HH', e.rb(at, 4))
        if not (o or s):
            break
        out.append((s, o))
        at = s * 16 + o + 0x2A
    return out


def gap_cases():
    def blow(e, rng, recs, node, cells, g):  # the weapon in the carrier's hand, near and far
        g['items'][0], g['dist'] = weapons(rng, [0, 1, 2, 3, 5, 0xFF]), rng.choice([0, 1, 1, 2, 9])
        for a in (0x11, 0x17):
            recs[0][a] = rng.randrange(3, 26)

    def charm(e, rng, recs, node, cells, g):
        node[3], recs[0][0x3E], g['removed'] = rng.randrange(256) & (0xDF if rng.randrange(4) else 0xFF), rng.choice([0, 5, 0x7F, 0x80, 0xB3]), rng.randrange(2)

    def camp(e, rng, recs, node, cells, g):
        g['fight'], g['current'], recs[0][0xD6] = 0, rng.randrange(2), rng.choice([1, 2, 9, 200])

    def bolt(e, rng, recs, node, cells, g):
        cells[6] = rng.choice([0x0F, 0x0F, 0x10])

    def poison(e, rng, recs, node, cells, g):
        g['have'][0] = [[i, 0, 255, 0] for i in rng.sample([0x37, 0x0F, 0x10], 2)]
        recs[0][0xC8], recs[0][0xC7] = rng.randrange(2), rng.choice([0, 4, 6])

    def hammer(e, rng, recs, node, cells, g):
        g['removed'], recs[0][0x7C] = rng.randrange(2), rng.choice([3, 15, 16, 20])
        row = [[item(rng, rng.choice([6, 6, 9]), x31=rng.choice([0x79, 0x79, 1])), -1] for _ in range(rng.randrange(4))]
        g['items'][0] = row

    def image(e, rng, recs, node, cells, g):
        node[3], cells[6], cells[0x0C] = rng.choice([1, 0x11, 0x20, 0x34, 0x71, 0xF5]), rng.choice([0, 0, 9]), rng.randrange(2)
        g['have'][0] = [[0x1C, 9, 3, 0]]

    def cough(e, rng, recs, node, cells, g):
        g['current'] = 0

    def confused(e, rng, recs, node, cells, g):
        g['force'], g['have'][0] = [rng.choice([1, 5, 10, 10, 11, 60, 61, 80, 81, 100])], [[0x23, 7, 0, 0], [0x10, 1, 0, 0]]
        recs[0][0x3E], g['removed'] = rng.choice([0, 0x7F, 0x80]), 0

    def missile(e, rng, recs, node, cells, g):  # the attacker's weapon, which the defender's effect looks at
        g['items'][1], g['dist'] = weapons(rng, [0, 0, 1, 2, 3, 4, 0x80]) if rng.randrange(6) else [], rng.choice([1, 2, 5])
        recs[1][0x20], recs[1][0x30], cells[2] = rng.choice([1, 6, 7, 9]), rng.choice([1, 3, 4, 12]), rng.randrange(1, 200)

    def pray(e, rng, recs, node, cells, g):
        cells[6] = rng.randrange(115)

    def venom(e, rng, recs, node, cells, g):
        g['have'][2] = [[i, 0, rng.choice([1, 2, 4]), 0] for i in rng.sample([0x74, 0x10, 5], 2)]
        recs[2][0x7B] = rng.choice([0, 0, 0, 8])
        recs[2][0xC8], recs[2][0xC7] = 1, 0

    def turning(e, rng, recs, node, cells, g):
        g['targets'] = [rng.randrange(3) for _ in range(rng.randint(1, 5))]
        g['force'], g['current'] = [rng.choice([1, 1, 2, 10])], 1
        cells[6] = rng.randrange(1, 115)

    def rage(e, rng, recs, node, cells, g):
        g['removed'], g['fight'] = rng.randrange(2), rng.choice([0, 5])
        recs[0][0x3E] = rng.choice([0, 0x7F, 0x80, 0xB2, 0xB3, 0xB3])

    def mends(e, rng, recs, node, cells, g):
        recs[0][0x28] = rng.randrange(10, 250)
        recs[0][0xD6] = recs[0][0x28] - rng.randrange(6)

    def first(e, rng, recs, node, cells, g):
        g['round'], cells[0x0E] = rng.choice([0, 0, 1]), rng.choice([0, 0, 5])

    def health(e, rng, recs, node, cells, g):
        recs[0][0x19], cells[0x16] = rng.randrange(4, 21), rng.randrange(5)

    def element(e, rng, recs, node, cells, g):
        cells[3], recs[0][0x28] = rng.choice([0x0C, 0x0C, 9, 10, 4, 8]), rng.randrange(20, 120)
        recs[0][0xD6] = rng.randint(1, recs[0][0x28])

    def leaves(e, rng, recs, node, cells, g):
        g['removed'], recs[0][0x3E] = 1, rng.choice([0xB3, 0xB3, 0xB2, 0])

    def shield(e, rng, recs, node, cells, g):
        g['dist'] = rng.choice([0, 1, 1, 2])
    return [((7,), blow, 32), ((11,), charm, 24), ((15,), camp, 16), ((17,), bolt, 8), ((22,), poison, 16), ((23,), hammer, 40),
            ((28,), image, 32), ((30,), cough, 12), ((35,), confused, 40), ((41, 42, 47), missile, 16), ((48,), pray, 24), ((64, 86), venom, 24),
            ((66, 93, 103), missile, 32), ((71,), turning, 60), ((77, 107), rage, 40), ((84,), mends, 16), ((89,), first, 16),
            ((94,), health, 40), ((101,), element, 40), ((111,), leaves, 12), ((112,), shield, 16)]


def through_trial(e, rng, rid):
    """67 and 68: the drain on the carrier's other creature, one level and two."""
    recs = [record(rng) + bytes(CASTER), member(rng)]
    ptrs = e.place(recs, 0)
    cell, moon = e.var(0), rng.randrange(4)
    combat = bytearray(0x20)
    combat[0x0A:0x0E] = struct.pack('<HH', ptrs[1][1], ptrs[1][0])
    e.combat(0, combat)
    area = e.alloc(0x400)
    e.wb(e.lin(area) + 0x1F8, [0] + [moon] * 7)
    e.set_dsptr(0x8C2D, area)
    t = begin(e, rng)
    e.run(e.table[rid], [cell[0], cell[1], 0, 0, 0])
    return dict(kind='through', id=rid, moon=moon, recs=[r.hex() for r in recs], calls=t['calls'], out=e.back(recs))


def fate_trial(e, rng):
    """tpov_00c5:00c8 outside a fight (dkk_common_oracle.py has it inside one)."""
    r = record(rng)
    r[0xC7], r[0xC8], r[0xC1] = rng.choice([0, 0, 1, 4, 6, 7, 8]), 1, 0
    e.place([r], 0)
    e.set_dsb(0x8C4E, 0)
    status, text = rng.choice([1, 4, 5, 6, 7, 8]), e.alloc(16)
    t = begin(e, rng)
    e.run(e.at(0xC5, 0x00C8), [e.ptrs[0][0], e.ptrs[0][1], status, text[0], text[1]])
    return dict(kind='fate', status=status, recs=[r.hex()], calls=t['calls'], out=e.diff([r]))


def dispatch_trial(e, rng):
    """tpov_00c5:0185: the id's own handler, or the item power's (121) while DS:C466 is set."""
    r = record(rng)
    e.place([r], 0)
    e.set_dsb(0x8C4E, 0)
    rid, power = rng.choice([57, 60, 13]), rng.randrange(2)
    e.set_dsb(0xC466, power)
    cell, ns = e.var(0), e.alloc(0x40)
    t = begin(e, rng)
    e.run(e.at(0xC5, 0x0185), [rid, cell[0], cell[1], ns[0], 0, 0])
    return dict(kind='dispatch', id=rid, power=power, recs=[r.hex()], calls=t['calls'], out=e.diff([r]))


STRENGTHS = [0x0C, 0x26, 0x71]


def worn_trial(e, rng, girdle=None):
    """tpov_00c5:16d8 with worn magic items and the Strength, Friends and 0x3E effects."""
    r = member(rng)[:REC]
    for a in range(0x10, 0x1C, 2):
        r[a] = rng.choice([rng.randint(3, 19), 6, 13, 17, 18])
    r[0x1D] = rng.choice([0, 0, 50, 100, rng.randrange(101)]) if r[0x10] == 18 else 0
    r[0x1C] = r[0x1D]
    r[0xD6] = rng.choice([r[0xD6], r[0xD6], 1, 3])
    e.place([r], 0)
    ability = rng.choice([0, 0, 0, 1, 2, 3, 4, 5])
    its = [[item(rng, 1, x34=rng.choice([1, 1, 1, 0]), x3E=rng.choice([1, 8, 8] + [[3, 5, 5, 5, 13], [12, 13], [8], [2, 10], [6], [6]][ability] + [rng.randrange(1, 14)]) | rng.choice([0x80, 0x80, 0x80, 0]),
                 x3D=rng.choice([ability, ability, 0, rng.randrange(8)])), -1] for _ in range(rng.randrange(5))]
    if girdle is not None:  # each Strength 18/00..24 of item power 5
        ability, its = 0, [[item(rng, 1, x34=1, x3E=0x85, x3D=girdle), -1]]
    e.items(0, its)
    code = lambda: rng.choice([rng.randrange(1, 0x65), 0x65 + rng.randrange(1, 14), 100 + rng.randrange(1, 26)]) | rng.choice([0, 0x80])  # noqa: E731
    have = [[i, 5, code() if i != 0x0E else rng.randrange(1, 9), 0] for i in rng.sample(STRENGTHS + [0x0E, 0x3E, 5], rng.randrange(4))]
    e.chain(0, have)
    t = begin(e, rng)
    e.run(e.at(0xC5, 0x16D8), [e.ptrs[0][0], e.ptrs[0][1], ability])
    return dict(kind='worn', ability=ability, recs=[r.hex()], items=[i.hex() for i, _ in its], have=have, calls=t['calls'], out=e.diff([r]),
                after=e.effects(0))


def removal_trial(e, rng):
    """tpov_00c5:01c6 and :1479 (the cure, its line): the first of the id or a node given, its handler, the recounts; 13d4 (every 0x19)."""
    r = member(rng)[:REC]
    r[0x10], r[0x1A] = rng.randint(3, 18), rng.randint(3, 18)
    e.place([r], 0)
    have = [[rng.choice([0x0E, 0x0C, 0x26, 0x71, 0x19, 0x19, 5, 7]), rng.randrange(900), rng.randrange(1, 0x65), rng.randrange(2)] for _ in range(rng.randrange(6))]
    ps = e.chain(0, have)
    what = rng.choice(['remove', 'remove', 'cured', 'unseen'])
    rid, given, al = rng.choice([0x0E, 0x0C, 0x26, 0x71, 0x19, 5, 9]), -1, 0
    t = begin(e, rng)
    p = [e.ptrs[0][0], e.ptrs[0][1]]
    if what == 'remove':
        if have and rng.randrange(2):
            given = rng.randrange(len(have))
            rid = have[given][0]
        n = ps[given] if given >= 0 else (0, 0)
        e.run(e.at(0xC5, 0x01C6), p + [rid, n[0], n[1]])
    elif what == 'cured':
        al = e.run(e.at(0xC5, 0x1479), p + [rid]) & 0xFF
    else:
        e.run(e.at(0xC5, 0x13D4), p)
    return dict(kind='removal', what=what, id=rid, given=given, al=al, recs=[r.hex()], have=have, calls=t['calls'], out=e.diff([r]), after=e.effects(0))


def aura_trial(e, rng, rid=None):
    """tpov_00c5:0327: the creature's own effect, else a carrier's within reach (all of them outside a fight)."""
    recs = [record(rng) for _ in range(rng.randint(2, 5))]
    e.place(recs, 0)
    sweep = rid is not None
    rid = rid if sweep else rng.choice([0x15, 0x2D, 0x2E, 0x31, 0x31, 0x18, 7, 0x1B])
    fight, who = 0 if sweep else rng.choice([0, 5, 5]), rng.randrange(len(recs))
    have = [[[rid, 0, 50 + i, 0]] if (sweep and i != who) or (not sweep and rng.randrange(3) == 0) else [[5, 0, 1, 0]] for i in range(len(recs))]
    for i, h in enumerate(have):
        e.chain(i, h)
    e.set_dsb(0x8C4E, fight)
    reach = [rng.randrange(2) for _ in recs]
    t = begin(e, rng, reach=reach, target=who)
    cell = e.var(who)
    e.run(e.at(0xC5, 0x0327), [cell[0], cell[1], rid])
    return dict(kind='aura', id=rid, fight=fight, who=who, have=have, reach=reach, recs=[r.hex() for r in recs], calls=t['calls'])


def attack_trial(e, rng):
    """tpov_00c5:1010 (attacker, defender, armour class): the roll, the classes 10 and 16 (which may change it), the area's bonus."""
    recs = [record(rng) for _ in range(2)]
    ptrs = e.place(recs, 0)
    e.chain(0, [[0x19, 0, 255, 0]] * rng.randrange(3))
    area = e.alloc(0x800)
    w = [rng.choice([0, 0, 1, 2, 0xFE]), rng.choice([0, 0, 1, 3, 0xFF])]
    at = [struct.unpack('<H', e.rb(e.ds(a), 2))[0] for a in (0x085E, 0x0860)]  # the monsters', the party's
    for a, v in zip(at, w):
        e.wb(e.lin(area) + a, [v])
    e.set_dsptr(AREA2, area)
    ac = rng.randrange(20, 70)
    recs[0][0xCB] = rng.randrange(20, 62)
    e.wb(e.lin(ptrs[0]) + 0xCB, [recs[0][0xCB]])
    t = begin(e, rng, moves=[rng.choice([-1, -1, -1, rng.randrange(256)]) for _ in range(2)])
    moves = list(t['moves'])
    al = e.run(e.at(0xC5, 0x1010), [ptrs[0][0], ptrs[0][1], ptrs[1][0], ptrs[1][1], ac]) & 0xFF
    return dict(kind='attack', recs=[r.hex() for r in recs], cells=at, monsters=w[0], party=w[1], ac=ac, moves=moves, al=al, roll=e.dsb(0xBE78),
                calls=t['calls'], after=e.effects(0))


def dice_trial(e, rng):
    """tpov_00c5:1233 (the dice counted in DS:BE71) and :11e8 on the program's own generator."""
    seed, sides, count, plain = rng.randrange(1 << 32), rng.choice([1, 4, 6, 8, 10, 20, 100, rng.randrange(1, 256)]), rng.randrange(0, 20), rng.randrange(2)
    e.set_dsw(SEED, seed & 0xFFFF)
    e.set_dsw(SEED + 2, seed >> 16)
    e.set_dsb(0xBE71, 0)
    e.place([bytearray(REC)], 0)
    begin(e, rng)
    al = e.run(e.at(0xC5, 0x11E8 if plain else 0x1233), [count, sides]) & 0xFF
    return dict(kind='dice', seed=seed, sides=sides, count=count, plain=plain, al=al, dice=e.dsb(0xBE71), after=e.dsw(SEED) | e.dsw(SEED + 2) << 16)


def out_trial(e, rng):
    """tpov_00c5:1308: a creature leaves the fight with a status (3 fled keeps its hit points)."""
    r = record(rng)
    r[0xC8] = rng.choice([1, 1, 1, 0])
    e.place([r], 0)
    data = bytearray(rng.randrange(256) for _ in range(0x20))
    cs = e.combat(0, data)
    have = [[rng.choice([3, 6, 0x0B, 0x15, 0x17, 0x1B, 0x6F, 0x76, 5, 0x10]), 3, 0, 0] for _ in range(rng.randrange(5))]
    e.chain(0, have)
    text = e.alloc(16)
    e.wb(e.lin(text), b'\x03abc')
    slot = 1
    e.wb(e.ds(0xB58B), bytes(4 * 73))
    e.wb(e.ds(0xB58B + 4), [9, 9, 0, 1])
    e.set_dsptr(0xBC1D + 4, e.ptrs[0])
    e.set_dsb(0xB58B + 3, 1)
    status = rng.choice([3, 3, 4, 5, 6, 8])
    t = begin(e, rng, slot=slot)
    e.run(e.at(0xC5, 0x1308), [e.ptrs[0][0], e.ptrs[0][1], status, text[0], text[1]])
    return dict(kind='out', status=status, recs=[r.hex()], combat=data.hex(), have=have, calls=t['calls'], out=e.diff([r]),
                outcombat=e.rb(e.lin(cs), 0x20).hex(), after=e.effects(0), size=e.dsb(0xB58B + 4 + 3))


def strength_trial(e, rng):
    """tpov_00c5:154a (the raise) with :14d2 (its code) run inside."""
    r = bytearray(REC)
    pick = lambda: (lambda s: (s, rng.choice([0, 1, 50, 75, 99, 100]) if s == 18 else 0))(rng.choice([3, 9, 16, 17, 18, 18, 18, 19, 20, 25]))  # noqa: E731
    (r[0x10], r[0x1D]), (s, x) = pick(), pick()
    e.place([r], 0)
    begin(e, rng)
    out = e.alloc(4)
    e.wb(e.lin(out), [0xEE])
    al = e.run(e.at(0xC5, 0x154A), [e.ptrs[0][0], e.ptrs[0][1], s, x, out[0], out[1]]) & 0xFF
    return dict(kind='strength', recs=[r.hex()], str=s, exc=x, al=al, code=e.rb(e.lin(out), 1)[0])


def clouds_trial(e, rng):
    """tpov_00c5:21ec (flag 0 the end of round, 1 Dispel Magic) with the redraw :213c: clouds over ground, some with a body on it."""
    sb = lambda v: v - 256 if v > 127 else v  # noqa: E731
    r = record(rng)
    e.place([r], 0)
    arena = e.alloc(0x500)
    e.set_dsptr(ARENA, arena)
    ground = bytearray(rng.randrange(1, 0x1C) for _ in range(WIDTH * HEIGHT))
    cells, dx, dy = (list(e.rb(e.ds(o), n)) for o, n in ((0x5843, 10), (0x4412, 9), (0x441B, 9)))
    cx, cy = rng.randrange(5, 45), rng.randrange(5, 20)
    e.wb(e.ds(BODIES), bytes(63))
    bodies = []
    for k in range(rng.randrange(5)):
        x, y, there = cx + rng.randint(-2, 2), cy + rng.randint(-2, 2), rng.randrange(4) > 0
        dead = e.alloc(16) if there else (0, 0)
        bodies.append([int(there), x, y])
        e.wb(e.ds(BODIES + 7 * (k + 1)), struct.pack('<HHBBB', dead[1], dead[0], x, y, 1))
    e.set_dsb(NBODIES, len(bodies))
    at, out, nodes = e.ds(CLOUDS), [], []
    e.wb(at, bytes(4))
    for _ in range(rng.randrange(1, 5)):
        x, y, tile, rounds = cx + rng.randint(-2, 2), cy + rng.randint(-2, 2), rng.choice([0x1C, 0x1D]), rng.choice([0, 1, 2, 3, 9, 0xFF, 0xFF, 0x80])
        node = bytearray(0x20)
        node[0x1A], node[0x1B], node[0x1C], node[0x1E] = x, y, rounds, tile
        for i in range(1, 10):
            if rng.randrange(4):
                a = (y + sb(dy[cells[i]])) * WIDTH + x + sb(dx[cells[i]])
                node[0x10 + i], node[7 + i] = 1, ground[a]
                ground[a] = tile
        q = e.alloc(0x20)
        e.wb(e.lin(q), node)
        e.wb(at, struct.pack('<HH', q[1], q[0]))
        at = e.lin(q) + 4
        nodes.append(q)
        out.append([x, y, rounds, tile, list(node[0x11:0x1A]), list(node[8:0x11])])
    e.wb(e.lin(arena) + 7, ground)
    flag = rng.randrange(2)
    t = begin(e, rng)
    e.run(e.at(0xC5, 0x21EC), [flag])
    g = e.rb(e.lin(arena) + 7, WIDTH * HEIGHT)
    left, p = [], e.dsptr(CLOUDS)
    while p != (0, 0) and len(left) < 9:
        left.append([nodes.index(p), e.rb(e.lin(p) + 0x1C, 1)[0]])
        o, s = struct.unpack('<HH', e.rb(e.lin(p) + 4, 4))
        p = (s, o)
    return dict(kind='clouds', recs=[r.hex()], flag=flag, ground=ground.hex(), bodies=bodies, clouds=out, left=left, cells=[[i, g[i]] for i in range(len(g)) if g[i] != ground[i]],
                calls=t['calls'])


def more(game, trials):
    rng = random.Random(0xE232)
    lists = ('find', 'add', 'remove', 'addmsg', 'status')
    e = Gap(game, *lists)
    for ids, case, n in gap_cases():
        for rid in ids:
            trials += [gap_trial(e, rng, rid, case) for _ in range(n)]
    e = Gap(game)
    trials += [through_trial(e, rng, rid) for rid in (67, 68) for _ in range(40)]
    e = Gap(game, 'find', 'handler')
    trials += [dispatch_trial(e, rng) for _ in range(24)]
    e = Gap(game, *lists)
    trials += [worn_trial(e, rng) for _ in range(800)] + [removal_trial(e, rng) for _ in range(300)] + [fate_trial(e, rng) for _ in range(40)]
    e.trap_ovr(e.at(0x102, 0x0DD9), lambda m: m.pop_ret(4, 0x40))
    for off in (0x0D61, 0x0D89, 0x0DB1):
        e.trap_ovr(e.at(0x102, off), Gap_position)
    e.trap_ovr(e.at(0xFD, 0x08D6), Gap_area)
    trials += [aura_trial(e, rng) for _ in range(300)] + [aura_trial(e, rng, rid) for rid in range(1, 122)]
    e = Gap(game, *lists)
    e.trap_ovr(e.at(0xC5, 0x055B), Gap_class)
    trials += [attack_trial(e, rng) for _ in range(300)]
    e = Gap(game, *lists)
    for off in (0x11E8, 0x1233):
        e.traps.pop(e.unit_linear(e.at(0xC5, off))[0])
    trials += [dice_trial(e, rng) for _ in range(200)]
    e = Gap(game, *lists, 'end', 'pos4')
    e.trap_ovr(e.at(0x102, 0x14A4), Emu.ret(8))
    e.trap_ovr(e.at(0x102, 0x073D), Emu.ret(6))
    e.trap_ovr(e.at(0x102, 0x05B2), Emu.ret(0))
    trials += [out_trial(e, rng) for _ in range(120)] + [strength_trial(e, rng) for _ in range(300)]
    e.trap_ovr(e.at(0xCF, 0x19C5), lambda m: (m.t['calls'].append(['clears']), m.pop_ret(4))[1])
    trials += [clouds_trial(e, rng) for _ in range(200)]
    e = Gap(game, *lists)
    trials += [worn_trial(e, rng, k) for k in range(8)]


def Gap_position(e):
    e.t['carrier'] = e.who(e.arg(2), e.arg(0))
    e.pop_ret(4, 9)


def Gap_area(e):
    """The combat map's list from the carrier just asked for: the target's slot 0x40 is in it or not."""
    t = e.t
    t['calls'].append(['area', t['carrier'], e.arg(8) & 0xFF])
    e.set_dsb(0xBD7E, 2)
    e.set_dsb(0xBD7C + 3, 0x41)
    e.set_dsb(0xBD7C + 6, 0x40 if t['reach'][t['carrier']] else 0x42)
    e.pop_ret(14)


def Gap_class(e):
    t = e.t
    m = t['moves'].pop(0)
    o, s = struct.unpack('<HH', e.rb(e.arg(2) * 16 + e.arg(0), 4))
    t['calls'].append(['class', e.who(s, o), e.arg(4) & 0xFF, m])
    if m >= 0:
        e.set_dsb(0xBE78, m)
    e.pop_ret(6)


def main():
    args = sys.argv[1:]
    ids = [int(x) for x in args[2].split(',')] if len(args) > 2 else [i for i in range(1, 122) if i not in ELSEWHERE]
    e, rng, trials = Dkk(args[0]), random.Random(0xE1), []
    for rid in ids:
        for _ in range(16):
            trials.append(handler_trial(e, rng, rid))
            if 'error' in trials[-1]:
                e = Dkk(args[0])
    for fn, n in ((drain_trial, 200), (terrain_trial, 200), (ability_trial, 120)):
        for _ in range(n):
            trials.append(fn(e, rng))
    bits = e.rb(e.ds(0x7293), 8).hex()
    if len(args) < 3:
        more(args[0], trials)
    with open(args[1], 'w') as f:
        json.dump(dict(source='dkk_effects_oracle.py', trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials; class bits', bits, '; errors:',
          sorted({(t.get('id'), t['error']) for t in trials if 'error' in t}))


if __name__ == '__main__':
    main()
