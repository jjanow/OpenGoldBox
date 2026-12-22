#!/usr/bin/env python3
"""Death Knights of Krynn v1.10: the attack and the sweep run by the program itself (por_emu.py, unicorn) on the made-up
scenes of dkk_fight2_oracle.py, for GoldBox.Core's DkkAttackProgramTests (docs/re/dkk-combat.md).

Usage (needs unicorn 2.x and capstone; inputs are untrusted data):
    python3 -P -E dkk_attack_oracle.py GAMEDIR OUT.json [COUNT]

Kinds of case (unit 0089):
- strike: the attack 0089:1954 whole, with the rolls :148f, the range :1ceb, the damage :014f, the backstab :27c1, the hit
  :0230, the missile :28a0, the attack roll 00c5:1010, the wound 00cf:2715, the lost spell 00cf:17c4 and the spent
  weapon 00cf:1824 and the body 0102:0fbd run for real; before it the direction note :18c5, as every caller but the
  free attacks (from behind) has it.
- sweep: 0089:0eaf among creatures of level 0; its attacks are the scripted ones of the fight2 oracle.
- yell: the kender's yell 00c5:0000 with the helpless test 00cf:0e01 run for real; the saving throw 00c5:10f8 is scripted
  and the effect add 00c5:1f86 logged.
- missiles (their own list): 0089:28a0's pictures, sounds and hold for every item type and direction.
Trapped: drawing, texts, sounds, delays, the triggers 00c5:055b and the dropped effects 00c5:140c.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from dkk_fight_oracle import CASTER, CASTER_PTR, COMBAT  # noqa: E402
from dkk_fight2_oracle import BODIES, BODY_COUNT, ITEMS, Scene, XY, lin, sparse  # noqa: E402

FLOOR = 0xBE64               # the items on the ground
MADE, HITS = 0xC4BB, 0xBE79  # attacks and hits by phase 1, 2
YELLER = 0xC4CE              # the kender who yelled
HELPLESS = (0x33, 0x34, 0x35, 0x1F)


class Strike(Scene):
    def __init__(self, game):
        super().__init__(game)
        self.quiet(('root', 0x2D8E), ('root', 0x5996))

    REAL = {(0x89, 0x1954), (0x102, 0x0FBD), (0xCF, 0x17C4), (0xCF, 0x1824)}

    def quiet(self, *places):
        super().quiet(*(p for p in places if p not in self.REAL))

    def on(self, unit, off, fn):
        if (unit, off) not in self.REAL:
            super().on(unit, off, fn)

    def record(self, rng, first):
        r = super().record(rng, first)
        r[0x4B] = rng.choice([0, 0, 1, 5, 9, 13])               # thief: the backstab
        r[0x29] = rng.choice([1, 1, 2, 3, 4, 0x81])
        r[0xC7], r[0xC8] = 0, 1
        r[0xCE], r[0xCF] = rng.choice([0, 1, 1, 2, 3]), rng.choice([0, 0, 1, 2])
        return r

    def combat(self, rng):
        c = super().combat(rng)
        c[0], c[4] = 0, rng.choice([1, 2, 2])
        c[0xF], c[0x12] = rng.choice([0, 1, 2, 3]), rng.randrange(8)
        return c

    def scene(self, rng, kind):
        c = super().scene(rng, kind)
        for i, caster in enumerate(c['casters']):               # some are casting a spell they know
            known = [caster[k + 3:k + 5] for k in range(0, len(caster or ''), 5) if int(caster[k + 3:k + 5], 16) < 0x80]
            if known and rng.random() < 0.6:
                p = pointer(self.rec(i)[COMBAT:COMBAT + 4])
                self.wb(lin(p), [int(rng.choice(known), 16)])
                c['combats'][i] = sparse(self.comb(i)[:22], [(0xA, 0xE)])
        return c


class Sweep(Scene):
    def record(self, rng, first):
        r = super().record(rng, first)
        r[0x30] = rng.choice([0, 0, 0, 1])
        r[0xC9] = 0 if first else rng.choice([1, 1, 1, 0])
        r[0xCE] = rng.choice([0, 1, 1, 2])
        return r

    def combat(self, rng):
        c = super().combat(rng)
        c[5] = rng.choice([0, 1, 2, 3, 5, 8])
        return c


class Yell(Scene):
    def __init__(self, game):
        super().__init__(game)
        self.saves = []
        self.on(0xC5, 0x10F8, self.save)
        self.on(0xC5, 0x1F86, lambda em: self.note('add', self.who(16), em.arg(14) & 0xFF, em.arg(12), *(em.arg(k) & 0xFF for k in (10, 8, 6, 4))))

    def save(self, em):
        i = self.who(4)
        self.note('save', i, em.arg(2) & 0xFF, em.arg(0) & 0xFF)
        return self.saves[i]

    def record(self, rng, first):
        r = super().record(rng, first)
        r[0x13] = rng.choice([1, 3, 4, 5, 10, 18])
        r[0xC7] = rng.choice([0, 0, 0, 0, 1, 5, 6])
        return r


class Missile(Scene):
    """0089:28a0 by itself: the pictures (00cf:1bd5 one, 00cf:1d0b a group of four), the sounds and the flight's hold."""
    REAL = {(0x89, 0x28A0), (0xCF, 0x1BD5)}
    way = 0

    def __init__(self, game):
        super().__init__(game)
        self.on(0xCF, 0x35F7, lambda em: self.way)
        self._trap(self.unit_linear(self.at(0xCF, 0x1BD5))[0], lambda em: (self.note('frame', *(em.arg(k) & 0xFF for k in (6, 4, 2, 0))), em.pop_ret(8)))
        self.on(0xCF, 0x1D0B, lambda em: self.note('group', em.arg(0) & 0xFF))
        self.on(0xCF, 0x1DA5, lambda em: self.note('hold', em.arg(0) & 0xFF, em.arg(2) & 0xFF))
        self._trap(0x5DC0, lambda em: (self.note('sound', em.arg(0)), em.pop_ret(2)))

    def quiet(self, *places):
        super().quiet(*(p for p in places if p not in self.REAL and p != ('root', 0x5DC0)))


def missiles(game):
    """Every item type in every direction: [type, direction, the calls]."""
    e, rng, out = Missile(game), random.Random(2320105), []
    while e.scene(rng, 'missile') is None or len(e.ptrs) < 2:
        pass
    sounds = {e.dsw(at): i for i, at in enumerate((0x4318, 0x4312, 0x430C))}
    for t in range(128):
        for way in range(8):
            e.log.clear()
            e.way = way
            item = e.alloc(0x40)
            e.wb(lin(item) + 0x2E, [t])
            e.call(e.at(0x89, 0x28A0), [*e.ptrs[0], *e.ptrs[1], *item], limit=2_000_000)
            out.append([t, way, [['sound', sounds[x[1]]] if x[0] == 'sound' else x for x in map(list, e.log)]])
            if len(out) % 64 == 0:
                e.scene(rng, 'missile')
                while len(e.ptrs) < 2:
                    e.scene(rng, 'missile')
    return out


def items_of(e, p):
    """The items linked from a pointer: the bytes without the links."""
    out = []
    while p != (0, 0) and len(out) < 40:
        b = bytearray(e.rb(lin(p), 0x3F))
        off, seg = struct.unpack('<HH', b[0x2A:0x2E])
        b[0x2A:0x2E] = bytes(4)
        out.append(bytes(b).hex())
        p = (seg, off)
    return out


def pointer(b):
    off, seg = struct.unpack('<HH', b)
    return seg, off


def one(e, rng, kind):
    c = e.scene(rng, kind)
    n = len(c['records'])
    if n < 2:
        return None
    if kind == 'yell':
        e.saves = c['saves'] = [rng.randrange(2) for _ in range(n)]
        e.set_dsptr(YELLER, (0, 0))
        e.call(e.at(0xC5, 0x0000), [*e.ptrs[0]], limit=12_000_000)
        c['yellerAfter'] = e.ptrs.index(e.dsptr(YELLER))
        return e.finish(c)
    x, y = c['places'][0][:2]
    near = [i for i in range(1, n) if max(abs(c['places'][i][0] - x), abs(c['places'][i][1] - y)) == 1]
    c['other'] = d = rng.choice(near) if near and rng.random() < 0.7 else rng.randrange(1, n)
    if kind == 'strike':
        done = e.alloc(2)
        c.update(behind=rng.choice([0, 0, 0, 1]), ammo=-1)
        if e.items[0] and rng.random() < 0.6:
            c['ammo'] = rng.randrange(len(e.items[0]))
        ammo = e.items[0][c['ammo']] if c['ammo'] >= 0 else (0, 0)
        e.set_dsptr(FLOOR, (0, 0))
        e.set_dsptr(0xB3A8, (0, 0))
        for at in (MADE, MADE + 1, HITS, HITS + 1):
            e.set_dsb(at, 0)
        e.wb(e.ds(BODIES + 7), bytes(8 * 7))                    # no bodies and no clouds, as 0051:1e41 starts a fight
        e.set_dsptr(0xC443, (0, 0))
        e.set_dsb(0x8C4E, 5)                                    # in a fight
        if not c['behind']:
            e.call(e.at(0x89, 0x18C5), [*e.ptrs[0], *e.ptrs[d]])
        e.call(e.at(0x89, 0x1954), [*e.ptrs[0], *e.ptrs[d], c['behind'], *ammo, *done], limit=20_000_000)
        c.update(done=e.rb(lin(done))[0], made=[e.dsb(MADE), e.dsb(MADE + 1)], hits=[e.dsb(HITS), e.dsb(HITS + 1)],
                 floor=items_of(e, e.dsptr(FLOOR)), sizes=[e.dsb(XY + 4 * i + 3) for i in range(1, n + 1)],
                 bodiesAfter=[[e.ptrs.index(e.dsptr(BODIES + 7 * k)), *e.rb(e.ds(BODIES + 7 * k) + 4, 3)] for k in range(1, e.dsb(BODY_COUNT) + 1)])
    else:
        c['ax'] = e.call(e.at(0x89, 0x0EAF), [*e.ptrs[0], *e.ptrs[d]], limit=12_000_000)[0] & 0xFF
    e.finish(c)
    c['readied'] = [None] * n                                    # the items whole instead
    c['itemsAfter'] = [items_of(e, pointer(e.rec(i)[ITEMS:ITEMS + 4])) for i in range(n)]
    c['castersAfter'] = [None if p == (0, 0) else sparse(e.rb(lin(p), CASTER)) for i in range(n) for p in [pointer(e.rec(i)[CASTER_PTR:CASTER_PTR + 4])]]
    return c


def main(game, out, count=1000):
    cases = []
    for k, (kind, cls) in enumerate((('strike', Strike), ('sweep', Sweep), ('yell', Yell))):
        e, rng, part = cls(game), random.Random(2320100 + k), []
        while len(part) < count:
            c = one(e, rng, kind)
            if c is not None:
                part.append(c)
        if kind == 'strike':
            print(kind, len(part), 'hit', sum(sum(c['hits']) > 0 for c in part), 'down', sum(any(x[:2] == ['trig', 13] for x in c['log']) for c in part),
                  'helpless', sum(any(x in HELPLESS for x in c['effects'][c['other']]) for c in part), 'missiles', sum(any(x[0] == 'fly' for x in c['log']) for c in part),
                  'ground', sum(bool(c['floor']) for c in part), 'spells lost', sum(a != b for c in part for a, b in zip(c['casters'], c['castersAfter'])))
        elif kind == 'yell':
            print(kind, len(part), 'saves', sum(sum(x[0] == 'save' for x in c['log']) for c in part), 'adds', sum(sum(x[0] == 'add' for x in c['log']) for c in part))
        else:
            print(kind, len(part), 'swept', sum(c['ax'] for c in part), 'attacks', sum(sum(x[0] == 'attack' for x in c['log']) for c in part))
        cases += part
    with open(out, 'w') as f:
        json.dump(dict(program='Death Knights v1.10 GAME.OVR', cases=cases, missiles=missiles(game)), f, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], *map(int, sys.argv[3:]))
