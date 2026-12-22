#!/usr/bin/env python3
"""Death Knights of Krynn v1.10: the fight's own rules run by the program itself (por_emu.py, unicorn) on made-up records,
maps and tables, for GoldBox.Core's DkkFightProgramTests (docs/re/dkk-combat.md).

Usage (needs unicorn 2.x and capstone; inputs are untrusted data):
    python3 -P -E dkk_fight_oracle.py GAMEDIR OUT.json

Kinds of case:
- turn: turn undead tpov_0089:119b with its search :13bc; the screen, the enemy list and the removals are trapped and logged.
- worth: the worth of a spell on one creature, :3fd5; only the enemy count tpov_00cf:2913 is trapped.
- order: the computer's spell list tpov_004e:056c (with :03ee, :04f2); the area worth tpov_0089:43ea is trapped: it logs the
  spell and answers 0, or 1 at the case's n-th call.
- round: the round start tpov_0089:0000; the probe, the triggers, the attack count :0d69 and the movement are trapped.
- lead: the leadership tpov_0089:4acf (with :4a25); the text routines are trapped.
- stab: the weapon damage tpov_0089:014f with the backstab :27c1; distance, direction and triggers are trapped.
- age: the ageing tpov_004b:0264; the text routines are trapped, "dies" (tpov_00c5:00c8) is logged.
- dungeon, wild: the arenas tpov_0051:0892 and :107e, nothing trapped.
Nothing from the game is stored: the inputs are made up, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from capstone import CS_ARCH_X86, CS_MODE_16, Cs  # noqa: E402
from por_emu import Emu  # noqa: E402

SEED = 0x84AC
REC, CASTER = 0xD8, 0xDC
HEAD, CUR = 0xA2C6, 0xA2C2
NEXT, COMBAT, CASTER_PTR, WEAPON = 0xB9, 0xBD, 0xC2, 0x81
SPELLS = 0x6A80          # 16 bytes a spell: +1 level, +0xA effect, +0xB when cast, +0xD priority
GLOBALS, AREA = 0x8C2D, 0x8C31
SURPRISE = 0x846         # DS: the word index of the surprise byte in the area
DAMAGE, FLAGS = 0xBE6C, 0xBE6D
LEVELS, UNDEAD, EFFECTS = 0x45, 0x31, 0x3A
LIST, SLOTS = 0xC472, 0xBC1D  # tpov_00cf:2913's list of slots (from 1), the creatures' pointers by slot
TURN_TABLE = 0x5A5       # 11 bytes a row
NUMBER = 0xC471          # the round


class Dkk(Emu):
    def __init__(self, game):
        with open(os.path.join(game, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(os.path.join(game, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        super().__init__(start, ovr)
        if self.dseg != 0xBCE:
            raise SystemExit('not Death Knights v1.10')
        self.md = Cs(CS_ARCH_X86, CS_MODE_16)
        self.log = []

    def at(self, unit, off):
        return next(fo for fo, _, p in self.units if p == unit) + off

    def size(self, lin):
        """The argument bytes a far routine drops, from its retf."""
        for i in self.md.disasm(self.rb(lin, 0x900), 0):
            if i.mnemonic == 'retf':
                return int(i.op_str, 16) if i.op_str else 0
        raise SystemExit('no retf at %#x' % lin)

    def quiet(self, *places):
        for p in places:
            lin = p[1] if p[0] == 'root' else self.unit_linear(self.at(*p))[0]
            self._trap(lin, Emu.ret(self.size(lin)))

    def on(self, unit, off, fn):
        lin = self.unit_linear(self.at(unit, off))[0]
        n = self.size(lin)

        def run(em):
            ax = fn(em)
            em.pop_ret(n, ax)
        self._trap(lin, run)

    def randseed(self):
        return self.dsw(SEED) | self.dsw(SEED + 2) << 16

    def set_randseed(self, v):
        self.set_dsw(SEED, v & 0xFFFF)
        self.set_dsw(SEED + 2, v >> 16)

    def place(self, recs, combats, casters=None):
        self.reset_heap()
        self.ptrs = [self.alloc(REC) for _ in recs]
        for i, r in enumerate(recs):
            nxt = self.ptrs[i + 1] if i + 1 < len(recs) else (0, 0)
            r[NEXT:NEXT + 4] = struct.pack('<HH', nxt[1], nxt[0])
            comb = self.alloc(0x20)
            self.wb(comb[0] * 16, combats[i])
            r[COMBAT:COMBAT + 4] = struct.pack('<HH', comb[1], comb[0])
            if casters and casters[i] is not None:
                c = self.alloc(CASTER)
                self.wb(c[0] * 16, casters[i])
                r[CASTER_PTR:CASTER_PTR + 4] = struct.pack('<HH', c[1], c[0])
            self.wb(self.ptrs[i][0] * 16, r)
        self.set_dsptr(HEAD, self.ptrs[0])
        self.set_dsptr(CUR, self.ptrs[0])

    def rec(self, i):
        return self.rb(self.ptrs[i][0] * 16, REC)

    def comb(self, i):
        off, seg = struct.unpack('<HH', self.rec(i)[COMBAT:COMBAT + 4])
        return self.rb(seg * 16 + off, 0x20)

    def who(self, k):
        p = (self.arg(k + 2), self.arg(k))
        return self.ptrs.index(p) if p in self.ptrs else -1

    def effects(self, i, ids):
        """Links effect records (9 bytes: id, .., the next pointer at +5) onto creature i."""
        nxt = (0, 0)
        for x in reversed(ids):
            p = self.alloc(9)
            self.wb(p[0] * 16, bytes([x, 0, 0, 0, 0]) + struct.pack('<HH', nxt[1], nxt[0]))
            nxt = p
        self.wb(self.ptrs[i][0] * 16 + EFFECTS, struct.pack('<HH', nxt[1], nxt[0]))


def sparse(b):
    return {'%x' % k: v for k, v in enumerate(b) if v and not (NEXT <= k < NEXT + 8 or CASTER_PTR <= k < CASTER_PTR + 4)}


def turn(e, rng, n):
    st = {}

    def enemies(em):
        e.log.append('count')
        live = [i for i in st['order'] if em.rec(i)[0xC8]]
        for k, i in enumerate(live, 1):
            em.set_dsb(LIST + k, st['slots'][i])
            em.set_dsptr(SLOTS + 4 * st['slots'][i], em.ptrs[i])
        return len(live)

    def say(name, k, ax=None):
        def f(em):
            e.log.append('%s %d' % (name, em.who(k)))
            return ax
        return f

    def flee(em):
        i, s = em.who(6), em.arg(4) & 0xFF
        e.log.append('fled %d %d' % (i, s))
        if em.rec(i)[0xC8]:
            em.wb(em.ptrs[i][0] * 16 + 0xC7, [s, 0])
    e.on(0xCF, 0x2913, enemies)
    e.on(0xCF, 0x1A21, say('line', 8))
    e.on(0x102, 0x14A4, say('show', 4))
    e.on(0xCF, 0x0C44, say('panel', 0))
    e.on(0x102, 0x0FBD, say('remove', 0))
    e.on(0xC5, 0x1308, flee)
    e.on(0xCF, 0x19C5, lambda em: e.log.append('nothing'))
    e.on(0xCF, 0x28BB, lambda em: e.log.append('teams'))
    e.on(0xCF, 0x2BAC, say('end', 0, 1))
    e.quiet((0xCF, 0x1B08), (0xE9, 0x145D), ('root', 0x4E40 + 0xB56))
    out = []
    for _ in range(n):
        recs, combats = [], []
        for i in range(rng.choice([1, 2, 3, 4, 5, 6, 8, 9])):
            r = bytearray(REC)
            r[0x20] = rng.randrange(8)
            r[0xC7], r[0xC8] = rng.choice([0, 0, 1, 3]), 1 if not i else rng.choice([1, 1, 1, 0])
            r[UNDEAD] = rng.choice([0, 1, 2, 3, 5, 7, 9, 11, 12, 12, 0x80, 0xF5]) if i else 0
            recs.append(r)
            combats.append(bytes([0] * 0x10 + [rng.choice([0, 0, 0, 1]), rng.randrange(3)] + [0] * 14))
        recs[0][LEVELS] = rng.choice([0, 1, 3, 7, 9, 12, 13, 14, 15, 20, 0x7F])
        recs[0][LEVELS + 3] = rng.choice([0, 0, 1, 2, 3, 9, 11, 15, 17])
        recs[0][0x23] = rng.choice([0, 1, 2, 2, 3])
        e.place(recs, combats)
        order = list(range(1, len(recs)))
        rng.shuffle(order)
        st['order'], st['slots'] = order, rng.sample(range(1, 40), len(recs))
        table = bytes(rng.choice([0, 1, 5, 10, 15, 19, 20, 21, 0xFF, 0xF6, 0xEC, 0xEB, 0x80]) for _ in range(11 * 14))
        e.wb(e.ds(TURN_TABLE), table)
        harder, seed = rng.choice([0, 0, 1, 3, 9, 0xFF]), rng.getrandbits(32)
        glob = e.alloc(0x400)
        e.wb(glob[0] * 16 + 0x1FF, [harder])
        e.set_dsptr(GLOBALS, glob)
        e.set_randseed(seed)
        e.log.clear()
        e.call(e.at(0x89, 0x119B), e.ptrs[0])
        out.append(dict(kind='turn', records=[sparse(r) for r in recs], combats=[list(c[0x10:0x12]) for c in combats],
                        order=order, table=table.hex(), harder=harder, seed=seed, log=e.log[:], after=e.randseed(),
                        creatures=[list(e.rec(i)[0xC7:0xC9]) + list(e.comb(i)[0x10:0x12]) for i in range(len(recs))]))
    return out


def worth(e, rng, n):
    st = {}
    e.on(0xCF, 0x2913, lambda em: st['near'])
    ids = [1, 0x11, 0x21, 0x24, 0x31, 0x34, 0x35, 0x3B, 0x3F, 0x41, 0x4C, 0x50, 0x5C, 0x60, 0x61, 0x63]
    out = []
    for k in range(n):
        spell = 1 + k % 0x74
        t, c = bytearray(REC), bytearray(REC)
        t[0xC9] = rng.choice([0, 0, 0, 1])
        t[0x20], t[0x28], t[0xD6] = rng.choice([1, 6, 7, 0x80]), rng.choice([20, 200, 255]), rng.choice([10, 20, 200, 255])
        t[0x29], t[0x30] = rng.choice([1, 2, 0x81]), rng.choice([1, 4, 5, 6, 0xFE])
        t[0x7A], t[0x7B], t[0xC1] = rng.randrange(256), rng.randrange(256), rng.choice([0, 0, 0x32, 0x33, 100])
        e.place([c, t], [bytes(32)] * 2)
        eff = sorted(rng.sample(ids, rng.choice([0, 0, 1, 2, 4])))
        cur = [0x31] if rng.random() < 0.5 else []
        e.effects(1, eff)
        e.effects(0, cur)
        level, effect = rng.choice([1, 3, 4, 5, 9]), rng.choice([0] + ids)
        e.set_dsb(SPELLS + 16 * spell + 1, level)
        e.set_dsb(SPELLS + 16 * spell + 0xA, effect)
        st['near'] = rng.choice([0, 0, 2])
        ax = e.call(e.at(0x89, 0x3FD5), [*e.ptrs[1], spell, 0])[0] & 0xFF
        out.append(dict(kind='worth', target=sparse(t), effects=eff, current=cur, spell=spell, level=level, effect=effect,
                        near=st['near'], worth=ax))
    return out


def order(e, rng, n):
    st = {}

    def area(em):
        e.log.append(em.arg(0) & 0xFF)
        return 1 if len(e.log) == st['yes'] else rng.choice([0, 0xF6])
    e.on(0x89, 0x43EA, area)
    out = []
    for _ in range(n):
        cast = bytearray(CASTER)
        for k in range(0x4A):
            if rng.random() < 0.4:
                cast[k] = rng.choice([rng.randrange(1, 0x74), rng.randrange(1, 9), 0x80 | rng.randrange(1, 0x74)])
        spells = [[rng.choice([0, 1, 1, 2]), rng.randrange(6)] for _ in range(0x74)]
        for s, (when, prio) in enumerate(spells):
            e.set_dsb(SPELLS + 16 * s + 0xB, when)
            e.set_dsb(SPELLS + 16 * s + 0xD, prio)
        e.place([bytearray(REC)], [bytes(32)], [cast])
        st['yes'] = rng.choice([0, 1, 3, 8])
        e.log.clear()
        # (caster, an address the routine never writes): the second parameter is unused
        ax = e.call(e.at(0x4E, 0x056C), [*e.ptrs[0], *e.alloc(4)])[0] & 0xFF
        out.append(dict(kind='order', caster=cast.hex(), spells=spells, yes=st['yes'], asked=e.log[:], spell=ax))
    return out


def round_(e, rng, n):
    st = {}

    def probe(em):
        for k in (0, 4, 8, 12):
            em.wb(em.arg(k + 2) * 16 + em.arg(k), [0])
        em.wb(em.arg(st['flag'] + 2) * 16 + em.arg(st['flag']), [st['cloud']])

    e.on(0x102, 0x0E33, probe)
    e.on(0xC5, 0x055B, lambda em: None)
    e.on(0x89, 0x0D69, lambda em: None)
    e.on(0xCF, 0x1241, lambda em: 0x55)
    st['flag'] = 4
    out = []
    for _ in range(n):
        r = bytearray(REC)
        r[0xC8], r[0xC9], r[0x16], r[0x19], r[0x58] = rng.choice([1, 1, 1, 0]), rng.randrange(2), 0, 0, rng.randrange(7)
        for k in range(0x10, 0x1E):  # the abilities, current and full
            r[k] = rng.randrange(3, 26)
        comb = bytes(rng.randrange(256) for _ in range(32))
        e.place([r], [comb])
        area = e.alloc(0x1000)
        surprise, st['cloud'], number, seed = rng.randrange(4), rng.randrange(2), rng.randrange(1, 6), rng.getrandbits(32)
        e.wb(area[0] * 16 + e.dsw(SURPRISE), [surprise])
        e.set_dsptr(AREA, area)
        e.set_dsb(NUMBER, number)
        e.set_randseed(seed)
        e.call(e.at(0x89, 0), e.ptrs[0])
        out.append(dict(kind='round', record=sparse(r), combat=comb.hex(), surprise=surprise, cloud=st['cloud'], round=number,
                        seed=seed, after=e.randseed(), second=e.rec(0)[0xCF], out=e.comb(0).hex()))
    return out


def lead(e, rng, n):
    e.quiet(('root', 0x10F0), ('root', 0x52EB), ('root', 0x57AA))
    out = []
    for _ in range(n):
        recs = []
        for _ in range(rng.randrange(1, 9)):
            r = bytearray(REC)
            r[0xC9], r[0x3E], r[LEVELS + 7] = rng.choice([0, 0, 0, 1]), rng.choice([0, 0, 0x7F, 0x80, 0xB2]), rng.choice([0, 1, 9, 0x80])
            r[0xC7], r[0x22], r[0x1B] = rng.choice([0, 0, 0, 4]), rng.randrange(1, 4), rng.randrange(3, 26)
            r[0x13], r[0xCA] = rng.choice([2, 3, 4, 12]), rng.randrange(2)
            recs.append(r)
        e.place(recs, [bytes(32)] * len(recs))
        seed = rng.getrandbits(32)
        e.set_randseed(seed)
        e.call(e.at(0x89, 0x4ACF))
        out.append(dict(kind='lead', records=[sparse(r) for r in recs], seed=seed, after=e.randseed(),
                        auto=[e.rec(i)[0xCA] for i in range(len(recs))]))
    return out


def stab(e, rng, n):
    st = {}

    def trigger(em):
        off, seg = struct.unpack('<HH', em.rb(em.arg(2) * 16 + em.arg(0), 4))
        e.log.append([e.ptrs.index((seg, off)), em.arg(4) & 0xFF])
        if e.log[-1][1] == 4:
            em.set_dsb(DAMAGE, em.dsb(DAMAGE) + st['bump'])
            em.set_dsb(FLAGS, 7)
    e.on(0xC5, 0x055B, trigger)
    e.on(0xCF, 0x2ACF, lambda em: st['dist'])
    e.on(0xCF, 0x35F7, lambda em: st['dir'])
    out = []
    for _ in range(n):
        recs, combats = [], []
        for i in range(2):
            r = bytearray(REC)
            r[LEVELS + 6] = rng.choice([0, 1, 4, 5, 9, 13, 0x80])
            r[0x29] = rng.choice([1, 1, 2, 0x81])
            for k in (1, 2):
                r[0xCF + k], r[0xD1 + k], r[0xD3 + k] = rng.choice([0, 1, 2, 3]), rng.choice([1, 3, 6, 8]), rng.choice([0, 2, 5, 0xFE])
            recs.append(r)
            comb = bytearray(32)
            comb[0xF], comb[9] = rng.randrange(4), rng.randrange(8)
            combats.append(bytes(comb))
        e.place(recs, combats)
        weapon = rng.choice([None, 0x43, 3, 4, 0x10, 0x11, 0x12, 0x13, 0x14, 0x61, 7, 0x42])
        if weapon is not None:
            it = e.alloc(0x3F)
            e.wb(it[0] * 16 + 0x2E, [weapon])
            e.wb(e.ptrs[0][0] * 16 + WEAPON, struct.pack('<HH', it[1], it[0]))
        st.update(dist=rng.choice([0, 1, 1, 1, 2]), dir=combats[1][9] if rng.random() < 0.8 else rng.randrange(8), bump=rng.choice([0, 0, 3, 200]))
        phase, seed = rng.randrange(1, 3), rng.getrandbits(32)
        e.set_randseed(seed)
        e.log.clear()
        e.call(e.at(0x89, 0x014F), [*e.ptrs[0], *e.ptrs[1], phase])
        out.append(dict(kind='stab', records=[sparse(r) for r in recs], combats=[c.hex() for c in combats], weapon=weapon, phase=phase,
                        seed=seed, **st, damage=e.dsb(DAMAGE), flags=e.dsb(FLAGS), after=e.randseed(), log=e.log[:]))
    return out


def age(e, rng, n):
    def dies(em):
        e.log.append(['dies', em.who(6), em.arg(4) & 0xFF])
        em.wb(em.ptrs[em.who(6)][0] * 16 + 0xC7, [em.arg(4), 0])
    e.on(0xCF, 0x1A21, lambda em: e.log.append(['warn', em.who(8)]))
    e.on(0xC5, 0x00C8, dies)
    e.quiet(('root', 0x1674), ('root', 0x52EB), ('root', 0x57AA))
    limits = [1600, 1600, 325, 525, 525, 199, 120]
    out = []
    for _ in range(n):
        recs, combats = [], []
        for _ in range(3):
            r = bytearray(REC)
            race = rng.randrange(8)
            r[0x20], r[0xC7], r[0xC8] = race, rng.choice([0, 0, 5, 6, 8]), 1
            r[0x26:0x28] = struct.pack('<H', (limits[race] if race < 7 else 500) + rng.choice([-11, -10, -9, -1, 0, 1, 50]))
            recs.append(r)
            combats.append(bytes([0] * 0x13 + [rng.choice([0, 0, 1])] + [0] * 12))
        e.place(recs, combats)
        e.set_dsb(0xC463, 1)
        e.log.clear()
        e.call(e.at(0x4B, 0x0264))
        out.append(dict(kind='age', records=[sparse(r) for r in recs], single=[c[0x13] for c in combats], log=e.log[:]))
    return out


def arena(e, rng, n):
    out = []
    for k in range(n):
        e.reset_heap()
        buf = e.alloc(0x4E9)
        e.set_dsptr(0xBD7A, buf)
        seed = rng.getrandbits(32)
        e.set_randseed(seed)
        if k % 3:
            walls, marks = rng.choice([0.2, 0.5, 0.8]), rng.choice([0, 0.5, 1])
            p = bytearray(0x400)
            for i in range(0x200):
                p[i] = (rng.randrange(1, 16) if rng.random() < walls else 0) << 4 | (rng.randrange(1, 16) if rng.random() < walls else 0)
            for i in range(0x100):
                p[0x200 + i] = (rng.randrange(256) & 0xBF) | (0x40 if rng.random() < marks else 0)
                p[0x300 + i] = rng.choice([0, 0x55, 0xFF, rng.randrange(256)])
            geo = e.alloc(0x400)
            e.wb(geo[0] * 16, p)
            e.set_dsptr(0xC06A, geo)
            c = dict(kind='dungeon', planes=p.hex(), x=rng.choice([0, 15, rng.randrange(16)]), y=rng.choice([0, 15, rng.randrange(16)]),
                     script=rng.choice([0, 0x50, 10, 0x10]))
            e.set_dsb(0xC073, c['x'])
            e.set_dsb(0xC074, c['y'])
            e.set_dsb(0xDB6C, c['script'])
            e.call(e.at(0x51, 0x0892))
        else:
            glob = e.alloc(0x400)
            c = dict(kind='wild', river=rng.choice([0, 1]))
            e.wb(glob[0] * 16 + 0xF3, [c['river']])
            e.set_dsptr(GLOBALS, glob)
            e.call(e.at(0x51, 0x107E))
        c.update(seed=seed, after=e.randseed(), arena=e.rb(buf[0] * 16 + 7, 1250).hex())
        out.append(c)
    return out


def main(game, out):
    cases, seed = [], 2310089
    for fn, n in ((turn, 500), (worth, 116 * 12), (order, 200), (round_, 300), (lead, 300), (stab, 500), (age, 300), (arena, 120)):
        e = Dkk(game)
        seed += 1
        part = fn(e, random.Random(seed), n)
        print(fn.__name__, len(part))
        cases += part
    with open(out, 'w') as f:
        json.dump(dict(program='Death Knights v1.10 GAME.OVR', cases=cases), f)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
