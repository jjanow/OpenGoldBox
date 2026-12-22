#!/usr/bin/env python3
"""DKoK v1.10's effect handlers (docs/re/dkk-effects.md) from the program itself, for DkkEffectsTests.

    python3 -P -E dkk_effects_oracle.py GAMEDIR OUT.json [IDS]

The program's own installer tpov_0068:2948 fills the handler table DS:BE7E + 4 x id; "handlers": each id's routine (var c,
node, removed) is far-called on three random 216-byte records [c, current, other] with random cells DS:BE6A..BE81, a combat
record (c +0xBD) and the area list (other, current) the area search tpov_00fd:08d6 answers. "drain": tpov_0068:14c7 with the
real hit points and spell trim, on records with class levels. "terrain": tpov_00c5:0c65 with the probe answering the flags.
"ability": tpov_00c5:16d8 without items or effects. "save": tpov_00c5:10f8. Routines that draw, wait or change state elsewhere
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
    ('drop', 0xCF, 0x1824, 8), ('drop2', 0xCF, 0x18FB, 8), ('07ba', 0xCF, 0x0959, 4), ('forget', 0xCF, 0x17C4, 6),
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
                ax = 3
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
    with open(args[1], 'w') as f:
        json.dump(dict(source='dkk_effects_oracle.py', trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials; class bits', bits, '; errors:',
          sorted({(t['id'], t['error']) for t in trials if 'error' in t}))


if __name__ == '__main__':
    main()
