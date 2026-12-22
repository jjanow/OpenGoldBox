#!/usr/bin/env python3
"""DKoK v1.10's effect engine, common fight rules and combat map from the program itself, for DkkCommonProgramTests.

    python3 -P -E dkk_common_oracle.py GAMEDIR OUT.json

Engine (tpov_00c5, tpov_00cf): "classes" the ids tpov_00c5:055b hands on per trigger class; "resist" magic resistance :04c9 (the
casting level tpov_00cf:2c33 answered); "save" :10f8 with the robe's moon and effect 0x39; "drop" :140c with the real removal
:01c6; "damage" :1c52 with the real tpov_00cf:2715; "status" :00c8; "heal" :206f; "gain" :1f86 with the real :1257 and :01c6;
"yell" :0000; "ammo" tpov_00cf:318c, :31cf, :3206, :325a on a made-up item type table.
Map (tpov_0102, tpov_00fd, tpov_00cf), on random ground with bodies and clouds: "map" the probe :0e33 in every direction, the
ground :152e, the distance tpov_00cf:2acf, the direction :35f7, the count of enemies :2913, then a placing :12a9 and a fall :0fbd.
Shared (tpov_00cf, tpov_00fd; s232 lane D): "side" the enemy's side :2897, the team counts :28bb, the end of actions :2bac, Guard :2bf2
and Bandage :3326 on a list; "healed" the line of :2813; "caster" the casting level :2c33; "name" the item name :047f (the words
are given by number, so no game text is stored); "cone" tpov_00fd:0545; "sight" the line walk :03ec with its :01a0, :0247; "list"
the area search :08d6 with its cone and sort :002e.
Drawing, waiting and lines are trapped. Nothing from the game is stored: inputs are random, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import dkk_effects_oracle as fx  # noqa: E402
from dkk_effects_oracle import begin, record  # noqa: E402

REC, COMBAT = fx.REC, 0xBD
ARENA, SLOTS, OWNERS, BODIES, NBODIES, CLOUDS = 0xBD7A, 0xB58B, 0xBC1D, 0xBD3A, 0xBD79, 0xC443
FOUND, NFOUND, YELLER, ITEMS = 0xC473, 0xBD7E, 0xC4CE, 0x9AA6
IDLE = [5, 12, 14, 16, 19, 24, 38, 43, 44]  # ids whose handler is empty
WIDTH, HEIGHT = 50, 25
NAMES, WORDS = 0x37EA, 125  # the item words, string[20] each


class Dkk(fx.Dkk):
    def __init__(self, game, real=()):
        super().__init__(game)
        self.real(*real)
        self.trap_ovr(self.at(0xCF, 0x2C33), lambda e: e.pop_ret(2, e.t['level']))
        self.trap_ovr(self.at(0x102, 0x0FBD), Dkk.falls)
        self.classes = self.unit_linear(self.at(0xC5, 0x055B))[0]
        self._trap(self.classes, Dkk.trigger)
        self.trigger_trap = self.traps[self.classes]
        for off, nb in ((0x5DC0, 2), (0x36C3, 0), (0x94CC, 2), (0x2D8E, 16)):
            self.trap_start(0, off, Emu.ret(nb))

    def real(self, *names):
        for name, unit, off, _ in fx.TRAPS:
            if name in names:
                self.traps.pop(self.unit_linear(self.at(unit, off))[0], None)

    def falls(self):
        self.t['calls'].append(['falls', self.who(self.arg(2), self.arg(0))])
        self.pop_ret(4)

    def trigger(self):  # (class, var creature)
        self.t['calls'].append(['class', self.arg(4) & 0xFF])
        self.pop_ret(6)

    def chain(self, i, nodes):
        """Gives record i the effect nodes [id, minutes, parameter, flag]."""
        at = self.lin(self.ptrs[i]) + 0x3A
        for n in nodes:
            p = self.alloc(16)
            self.wb(self.lin(p), struct.pack('<BHBB', *n) + bytes(4))
            self.wb(at, struct.pack('<HH', p[1], p[0]))
            at = self.lin(p) + 5

    def effects(self, i):
        out, at = [], self.lin(self.ptrs[i]) + 0x3A
        while True:
            o, s = struct.unpack('<HH', self.rb(at, 4))
            if not (o or s) or len(out) > 30:
                return out
            out.append(list(struct.unpack('<BHBB', self.rb(s * 16 + o, 5))))
            at = s * 16 + o + 5

    def combat(self, i, data):
        cs = self.alloc(0x20)
        self.wb(self.lin(cs), data)
        self.wb(self.lin(self.ptrs[i]) + COMBAT, struct.pack('<HH', cs[1], cs[0]))
        return cs


def changed(e, recs):
    return [[p for p in row if not 0x3A <= p[0] < 0x3E] for row in e.back(recs)]


def nodes(rng, pool, n):
    return [[rng.choice(pool), rng.choice([0, 0, rng.randrange(1, 900)]), rng.randrange(256), 0] for _ in range(rng.randrange(n + 1))]


def classes_(e, rng):
    e.traps.pop(e.classes)
    out = []
    e.trap_ovr(e.at(0xC5, 0x0327), lambda m: (m.t['calls'].append(m.arg(0) & 0xFF), m.pop_ret(6))[1])
    e.trap_ovr(e.at(0xC5, 0x04C9), lambda m: (m.t['calls'].append('resist'), m.pop_ret(4))[1])
    for cls in range(26):
        p = e.place([record(rng)], 0)
        t = begin(e, rng)
        cell = e.alloc(4)
        e.wb(e.lin(cell), struct.pack('<HH', p[0][1], p[0][0]))
        e.run(e.at(0xC5, 0x055B), [cls, cell[0], cell[1]])
        out.append(dict(kind='classes', cls=cls, ids=t['calls']))
    for off in (0x0327, 0x04C9):
        e.traps.pop(e.unit_linear(e.at(0xC5, off))[0])
    e.traps[e.classes] = e.trigger_trap
    return out


def resist(e, rng):
    r = record(rng)
    r[0xC1] = rng.choice([0, 5, 20, 50, 80, 100, rng.randrange(256)])
    p = e.place([r], 0)
    cells = [rng.choice([0, 0x5B, 0x52, 0x10, rng.randrange(256)]), rng.choice([0, 0, rng.randrange(256)]), rng.choice([0, 8, 9, 1, rng.randrange(256)])]
    e.wb(e.ds(0xBE6B), cells)
    e.set_dsb(0xBE70, rng.randrange(1, 100))
    t = begin(e, rng, level=rng.randrange(0, 20))
    e.run(e.at(0xC5, 0x04C9), [p[0][0], p[0][1]])
    return dict(kind='resist', recs=[r.hex()], cells=cells, level=t['level'], calls=t['calls'], out=list(e.rb(e.ds(0xBE6B), 3)))


def save(e, rng):
    r = record(rng)
    r[0x24], r[0x4A] = rng.randrange(4), rng.choice([0, 1, 5, 9, 0xF0])
    for k in range(5):
        r[0x2A + k] = rng.randrange(1, 24)
    r[0xB6] = rng.choice([0, 1, 3, 0xFE])
    p = e.place([r], 0)
    eff = nodes(rng, IDLE + [0x39], 2)
    e.chain(0, eff)
    phases = [rng.randrange(4) for _ in range(4)]
    area = e.alloc(0x400)
    e.wb(e.lin(area) + 0x1F8, phases)
    e.set_dsptr(0x8C2D, area)
    kind, bonus = rng.randrange(5), rng.choice([0, 0, 2, 0xFC])
    t = begin(e, rng)
    ax = e.run(e.at(0xC5, 0x10F8), [p[0][0], p[0][1], kind, bonus])
    return dict(kind='save', recs=[r.hex()], effects=eff, phases=phases, type=kind, bonus=bonus, calls=t['calls'], saved=ax & 0xFF,
                out=[e.dsb(0xBE6A), e.dsb(0xBE81)])


def drop(e, rng):
    r = record(rng)
    r[0x3E], r[0xC9] = rng.choice([0xB3, 0xB3, 0, 0xB2]), 1
    p = e.place([r], 0)
    pool = [3, 6, 0x0B, 0x15, 0x17, 0x1B, 0x1E, 0x1F, 0x23, 0x34, 0x35, 0x4D, 0x4D, 0x6A, 0x6B, 0x6F, 0x76, 1, 8, 0x33, 0x36, 0x5B]
    eff = [n for _ in range(3) for n in nodes(rng, pool, 6)]
    e.chain(0, eff)
    t = begin(e, rng)
    e.run(e.at(0xC5, 0x140C), [p[0][0], p[0][1]])
    return dict(kind='drop', recs=[r.hex()], effects=eff, calls=t['calls'], after=e.effects(0), out=changed(e, [r]))


def standing(rng):
    r = record(rng)
    r[0xD6], r[0x28] = rng.randrange(1, 60), rng.randrange(40, 90)
    r[0xC7], r[0xC8] = rng.choice([0, 0, 0, 1, 4, 5, 6, 7, 8, 10]), rng.choice([1, 1, 1, 0])
    return r


def damage(e, rng):
    r = standing(rng)
    p = e.place([r], 0)
    comb = bytearray(rng.randrange(256) for _ in range(0x20))
    comb[0] = rng.choice([0, 0, rng.randrange(1, 100)])
    cs = e.combat(0, comb)
    fight = rng.choice([0, 5, 5])
    e.set_dsb(0x8C4E, fight)
    e.wb(e.ds(0xBE68), [6, 6])
    e.set_dsb(0xBE6D, rng.randrange(256))
    dmg, cut, saved = rng.choice([0, 1, 2, rng.randrange(80), rng.randrange(80)]), rng.randrange(3), rng.randrange(2)
    t = begin(e, rng)
    e.run(e.at(0xC5, 0x1C52), [p[0][0], p[0][1], dmg, cut, saved])
    return dict(kind='damage', recs=[r.hex()], combat=comb.hex(), fight=fight, damage=dmg, cut=cut, saved=saved, calls=t['calls'],
                out=changed(e, [r]), outcombat=e.rb(e.lin(cs), 0x20).hex(), teams=list(e.rb(e.ds(0xBE68), 2)))


def status(e, rng):
    r = standing(rng)
    p = e.place([r], 0)
    e.set_dsb(0x8C4E, 5)
    s = rng.choice([4, 6, 7, 8, 10])
    t = begin(e, rng)
    e.run(e.at(0xC5, 0x00C8), [p[0][0], p[0][1], s, 0x0BCE, 0x0100])
    return dict(kind='status', recs=[r.hex()], status=s, calls=t['calls'], out=changed(e, [r]))


def heal(e, rng):
    r = standing(rng)
    if rng.randrange(4) == 0:
        r[0xD6] = r[0x28]
    if r[0xC7] in (4, 5) and rng.randrange(3):
        r[0xC8] = 0
    p = e.place([r], 0)
    fight = rng.choice([0, 5])
    e.set_dsb(0x8C4E, fight)
    amount, below = rng.randrange(60), rng.randrange(2)
    begin(e, rng)
    ax = e.run(e.at(0xC5, 0x206F), [p[0][0], p[0][1], amount, below])
    return dict(kind='heal', recs=[r.hex()], fight=fight, amount=amount, below=below, done=ax & 0xFF, out=changed(e, [r]))


def gain(e, rng):
    r = record(rng)
    r[0xC1] = 0
    p = e.place([r], 0)
    eff = nodes(rng, IDLE, 4)
    e.chain(0, eff)
    n = dict(id=rng.choice(IDLE), minutes=rng.randrange(900), param=rng.randrange(256), flag=0, negates=rng.randrange(2), saved=rng.randrange(2))
    t = begin(e, rng)
    e.run(e.at(0xC5, 0x1F86), [p[0][0], p[0][1], n['id'], n['minutes'], n['param'], n['flag'], n['negates'], n['saved'], 0x0BCE, 0x0100])
    return dict(kind='gain', recs=[r.hex()], effects=eff, calls=t['calls'], after=e.effects(0), **n)


def yell(e, rng):
    recs = [record(rng) for _ in range(6)]
    for r in recs:
        r[0xC7], r[0x13] = rng.choice([0, 0, 0, 1, 4]), rng.randrange(2, 9)
    p = e.place(recs, 0)
    helpless = list(e.rb(e.ds(0x455A), 3))
    eff = [nodes(rng, IDLE + helpless + [0x33], 2) for _ in recs]
    for i, n in enumerate(eff):
        e.chain(i, n)
    t = begin(e, rng)
    e.run(e.at(0xC5, 0x0000), [p[0][0], p[0][1]])
    return dict(kind='yell', recs=[r.hex() for r in recs], effects=eff, calls=[c[:7] for c in t['calls']],
                yeller=e.who(*e.dsptr(YELLER)))


def ammo(e, rng):
    r = record(rng)
    p = e.place([r], 0)
    table = bytearray(rng.choice([0, 1, 2, 3, 8, 9, 10, 0x10, 0x14, 0x88, 0x18, rng.randrange(256)]) for _ in range(16 * 128))
    types = {0: rng.choice([0x43, 0x10, 0x11, 0x12]), 11: 0x1E, 12: 0x0C}
    for slot, ty in types.items():
        table[16 * ty] = slot
    keep = e.rb(e.ds(ITEMS), len(table))
    e.wb(e.ds(ITEMS), table)
    items, where = [], {}
    for slot, ty in types.items():
        if rng.randrange(4):
            it = bytearray(rng.randrange(256) for _ in range(0x3F))
            it[0x2E], it[0x34] = ty, 1
            it[0x2A:0x2E] = bytes(4)
            q = e.alloc(0x40)
            e.wb(e.lin(q), it)
            e.wb(e.lin(p[0]) + 0x81 + 4 * slot, struct.pack('<HH', q[1], q[0]))
            where[q] = len(items)
            items.append(it.hex())
    begin(e, rng)
    a = [p[0][0], p[0][1]]
    cell = e.alloc(4)
    ranged, c43, thrown = (e.run(e.at(0xCF, o), a) & 0xFF for o in (0x318C, 0x31CF, 0x3206))
    found = e.run(e.at(0xCF, 0x325A), a + [cell[0], cell[1]]) & 0xFF
    o, s = struct.unpack('<HH', e.rb(e.lin(cell), 4))
    e.wb(e.ds(ITEMS), keep)
    return dict(kind='ammo', recs=[r.hex()], table=table.hex(), items=items, ranged=ranged, type43=c43, thrown=thrown, found=found,
                which=where.get((s, o), -1))


def clouds(e, rng, ground, near):
    """The cloud list DS:C443 on the ground (0-based squares): nodes with next +4, under +8.., used +0x11.., x +0x1A, y +0x1B."""
    cells, dx, dy = (list(e.rb(e.ds(o), n)) for o, n in ((0x5843, 10), (0x4412, 9), (0x441B, 9)))
    sb = lambda v: v - 256 if v > 127 else v  # noqa: E731
    out, at = [], e.ds(CLOUDS)
    e.wb(at, bytes(4))
    for _ in range(rng.randrange(3)):
        x, y, tile = near[0] + rng.randint(-2, 2), near[1] + rng.randint(-2, 2), rng.choice([0x1C, 0x1D])
        node = bytearray(0x20)
        node[0x1A], node[0x1B] = x & 0xFF, y & 0xFF
        for i in range(1, 10):
            a, b = x + sb(dx[cells[i]]), y + sb(dy[cells[i]])
            if rng.randrange(4) and 0 <= a < WIDTH and 0 <= b < HEIGHT and ground[b * WIDTH + a] < 0x1C:
                node[0x10 + i], node[7 + i] = 1, ground[b * WIDTH + a]
                ground[b * WIDTH + a] = tile
        q = e.alloc(0x20)
        e.wb(e.lin(q), node)
        e.wb(at, struct.pack('<HH', q[1], q[0]))
        at = e.lin(q) + 4
        out.append([x, y, list(node[0x11:0x1A]), list(node[8:0x11])])
    return out


def map_(e, rng):
    n = rng.randint(3, 7)
    recs = []
    for i in range(n):
        r = record(rng)
        r[0xC8], r[0xC7], r[0xC9] = 1, 0, rng.randrange(2)
        r[0x29] = rng.choice([1, 1, 1, 2, 4]) | rng.choice([0, 0, 0x80])
        recs.append(r)
    ptrs = e.place(recs, 0)
    e.set_dsb(0x8C4E, 5)
    combats = []
    for i in range(n):
        c = bytearray(rng.randrange(256) for _ in range(0x20))
        c[0x13] = rng.choice([0, 0, 0, 1])
        combats.append(c)
        c_at = e.combat(i, c)
        combats[-1] = (c, c_at)
    eff = [nodes(rng, IDLE + [0x5B, 0x5B], 2) for _ in recs]
    for i, k in enumerate(eff):
        e.chain(i, k)
    arena = e.alloc(0x500)
    e.set_dsptr(ARENA, arena)
    header = bytes([rng.randrange(1, 40), 0, 0, 0, 0, 1, 0])
    e.wb(e.lin(arena), header)
    ground = bytearray(rng.choice([5, 5, 5, 5, 9, 11, 13, 1, 0x17, rng.randrange(0x1C)]) for _ in range(WIDTH * HEIGHT))
    cx, cy = rng.randrange(4, 46), rng.randrange(4, 21)
    bodies = []
    e.wb(e.ds(BODIES), bytes(63))
    for k in range(rng.randrange(3)):
        x, y = cx + rng.randint(-3, 3), cy + rng.randint(-3, 3)
        dead = e.alloc(REC)
        bodies.append([x, y, ground[y * WIDTH + x]])
        e.wb(e.ds(BODIES + 7 * (k + 1)), struct.pack('<HHBBB', dead[1], dead[0], x, y, ground[y * WIDTH + x]))
        ground[y * WIDTH + x] = 0x1F
    e.set_dsb(NBODIES, len(bodies))
    cl = clouds(e, rng, ground, (cx, cy))
    e.wb(e.lin(arena) + 7, ground)
    e.wb(e.ds(SLOTS), bytes(4 * 73))
    e.wb(e.ds(OWNERS), bytes(4 * 73))
    slots, used = [], set()
    for i, r in enumerate(recs):
        while True:
            x, y = cx + rng.randint(-3, 3), cy + rng.randint(-3, 3)
            if (x, y) not in used:
                break
        used.add((x, y))
        slots.append([x, y, r[0x29] & 0x7F])
        e.wb(e.ds(SLOTS + 4 * (i + 1)), [x, y, 0, r[0x29] & 0x7F])
        e.set_dsptr(OWNERS + 4 * (i + 1), ptrs[i])
    e.set_dsb(SLOTS + 3, n)
    begin(e, rng)
    e.run(e.at(0x102, 0x05B2), [])
    yeller = rng.randrange(n)
    e.set_dsptr(YELLER, ptrs[yeller])
    k = dict(kind='map', recs=[r.hex() for r in recs], effects=eff, combats=[c[0].hex() for c in combats], header=header.hex(), ground=ground.hex(),
             bodies=bodies, clouds=cl, slots=slots, yeller=yeller)
    a, b = rng.sample(range(n), 2)
    pa, pb = ptrs[a], ptrs[b]
    out = e.alloc(16)
    probes = []
    for d in range(9):
        e.wb(e.lin(out), bytes(16))
        e.run(e.at(0x102, 0x0E33), [pa[0], pa[1], d, out[0], 0, out[0], 1, out[0], 2, out[0], 3])
        probes.append(list(e.rb(e.lin(out), 4)))  # other, terrain, cloud 0x1D, cloud 0x1C
    k.update(a=a, b=b, probes=probes)
    k['under'] = [[x, y, e.run(e.at(0x102, 0x152E), [x, y]) & 0xFF] for x in range(cx - 3, cx + 4) for y in range(cy - 3, cy + 4)]
    k['distance'] = e.run(e.at(0xCF, 0x2ACF), [pa[0], pa[1], pb[0], pb[1]]) & 0xFF
    k['direction'] = e.run(e.at(0xCF, 0x35F7), [pa[0], pa[1], pb[0], pb[1]]) & 0xFF
    rng_ = rng.choice([1, 1, 2, 5, 12, 255])
    cnt = e.run(e.at(0xCF, 0x2913), [pa[0], pa[1], rng_, 0]) & 0xFF
    k.update(range=rng_, found=list(e.rb(e.ds(FOUND), cnt)))
    cnt = e.run(e.at(0xCF, 0x2913), [pa[0], pa[1], rng_, 1]) & 0xFF
    k['own'] = list(e.rb(e.ds(FOUND), cnt))
    x, y, moving = cx + rng.randint(-3, 3), cy + rng.randint(-3, 3), rng.randrange(2)
    placed = e.run(e.at(0x102, 0x12A9), [pb[0], pb[1], x, y, moving]) & 0xFF

    def state():
        g = e.rb(e.lin(arena) + 7, WIDTH * HEIGHT)
        nb = e.dsb(NBODIES)
        return dict(ground=[[i, g[i]] for i in range(len(g)) if g[i] != ground[i]],
                    slots=[list(e.rb(e.ds(SLOTS + 4 * (i + 1)), 4)) for i in range(n)],
                    bodies=[[e.who(*e.dsptr(BODIES + 7 * j))] + list(e.rb(e.ds(BODIES + 7 * j + 4), 3)) for j in range(1, nb + 1)],
                    combats=[e.rb(e.lin(c[1]), 0x20).hex() for c in combats])
    k['place'] = dict(x=x, y=y, moving=moving, ok=placed, **state())
    e.traps.pop(e.fall)
    e.run(e.at(0x102, 0x0FBD), [pa[0], pa[1]])
    e.traps[e.fall] = Dkk.falls
    k['fall'] = state()
    return k


def side(e, rng):
    recs = [record(rng) for _ in range(rng.randint(1, 7))]
    for r in recs:
        r[0xC7], r[0xC8], r[0xC9] = rng.choice([0, 5, 5, 4, 6, 7]), rng.choice([0, 1, 1, 0xFF]), rng.choice([0, 0, 1])
    ptrs = e.place(recs, 0)
    combats = [bytearray(rng.randrange(256) for _ in range(0x20)) for _ in recs]
    for c in combats:
        c[0x10], c[0x13] = rng.choice([0, 0, 1]), rng.choice([0, 0, 0, 1])
    at = [e.combat(i, c) for i, c in enumerate(combats)]
    e.set_dsb(0x8C4E, 5)
    begin(e, rng)
    who = rng.randrange(len(recs))
    p = [ptrs[who][0], ptrs[who][1]]
    k = dict(kind='side', recs=[r.hex() for r in recs], combats=[c.hex() for c in combats], who=who)
    k['enemy'] = e.run(e.at(0xCF, 0x2897), p) & 0xFF
    e.wb(e.ds(0xBE68), [9, 9])
    e.run(e.at(0xCF, 0x28BB), [])
    k['teams'] = list(e.rb(e.ds(0xBE68), 2))
    k['find'] = e.run(e.at(0xCF, 0x3326), [0]) & 0xFF
    k['said'] = []
    e.trap_ovr(e.at(0xCF, 0x1A21), lambda m: (k['said'].append(m.who(m.arg(10), m.arg(8))), m.pop_ret(12))[1])
    e.run(e.at(0xCF, 0x3326), [1])
    k['bandaged'] = [changed(e, recs), [e.rb(e.lin(a), 0x20).hex() for a in at]]
    k['guard'] = rng.randrange(2)
    lines = []
    e.trap_ovr(e.at(0xCF, 0x19C5), lambda m: (lines.append(1), m.pop_ret(4))[1])
    e.run(e.at(0xCF, 0x2BF2 if k['guard'] else 0x2BAC), p)
    k.update(line=len(lines), ended=e.rb(e.lin(at[who]), 0x20).hex())
    return k


def healed(e, rng):
    r = standing(rng)
    r[0xD6] = rng.choice([r[0x28], r[0x28] - 1, rng.randrange(256)])
    p = e.place([r], 0)
    said = []

    def line(m):
        at = m.arg(6) * 16 + m.arg(4)
        said.append(m.rb(at + 1, m.rb(at)[0]).decode('latin-1').strip())
        m.pop_ret(12)
    e.trap_ovr(e.at(0xCF, 0x1A21), line)
    e.trap_ovr(e.at(0xCF, 0x0959), Emu.ret(6))
    begin(e, rng)
    e.run(e.at(0xCF, 0x2813), [p[0][0], p[0][1]])
    return dict(kind='healed', recs=[r.hex()], fully=[int('fully' in s) for s in said])


def caster(e, rng):
    """Levels are signed bytes in the program: 0 to 127 here, as no record has more."""
    r = record(rng)
    for k in range(8):
        r[0x45 + k] = rng.choice([0, 0, 0, rng.randrange(1, 13), rng.randrange(1, 19), rng.randrange(128)])
    r[0x24] = rng.randrange(4)
    e.place([r], 0)
    eff = nodes(rng, IDLE + [0x4E], 2)
    e.chain(0, eff)
    phases = [rng.randrange(4) for _ in range(4)]
    area = e.alloc(0x400)
    e.wb(e.lin(area) + 0x1F8, phases)
    e.set_dsptr(0x8C2D, area)
    spell, cls, item = rng.choice([7, 0x2F, 0x2F, 0x51]), rng.randrange(5), rng.choice([0, 0, 0, 1])
    at = e.ds(0x6A80 + 16 * spell)
    keep = e.rb(at, 1)
    e.wb(at, [cls])
    e.set_dsb(0xC447, item)
    begin(e, rng)
    level = e.run(e.at(0xCF, 0x2C33), [spell]) & 0xFF
    e.wb(at, keep)
    e.set_dsb(0xC447, 0)
    return dict(kind='caster', recs=[r.hex()], effects=eff, phases=phases, spell=spell, cls=cls, item=item, level=level)


def name(e, rng, one):
    """The words' table holds "<n>" for word n here."""
    recs = [record(rng) for _ in range(rng.randrange(1, 4))]
    p = e.place(recs, 0)
    detect = rng.choice([0, 0, 1])
    if detect:
        e.chain(rng.randrange(len(recs)), [[5, 1, 0, 0]])
    item = bytearray.fromhex(one['item'])
    for k in (0x2F, 0x30, 0x31):
        item[k] = item[k] if item[k] <= WORDS else item[k] % WORDS + 1
    q = e.alloc(0x40)
    e.wb(e.lin(q), item)
    begin(e, rng)
    e.run(e.at(0xCF, 0x047F), [p[0][0], p[0][1], q[0], q[1], 0, 0, one['column'], 0])
    b = e.rb(e.lin(q), 0x29)
    return dict(kind='name', item=item.hex(), detect=detect, column=one['column'], name=b[1:1 + b[0]].decode('latin-1'))


def cone(e, rng):
    a = []
    for _ in range(200):
        x, y = rng.randrange(50), rng.randrange(25)
        v = [x, y, max(0, x + rng.randint(-8, 8)), max(0, y + rng.randint(-8, 8)), rng.choice([0, 1, 2, 3, 4, 5, 6, 7, 8, 255])]
        if rng.randrange(20) == 0:
            v[rng.randrange(4)] = rng.choice([50, 25, 255, 128, 0])
        a.append(v + [e.run(e.at(0xFD, 0x0545), v) & 0xFF])
    return dict(kind='cone', calls=a)


def sight(e, rng):
    arena, ground = field(e, rng)
    cells = e.alloc(16)
    walks, base = [], e.lin(cells)
    for _ in range(60):
        x, y = rng.randrange(WIDTH), rng.randrange(HEIGHT)
        tx, ty = min(WIDTH - 1, max(0, x + rng.randint(-14, 14))), min(HEIGHT - 1, max(0, y + rng.randint(-9, 9)))
        far, mode = rng.choice([1, 2, 5, 12, 0xFF]), rng.choice([0, 0, 1])
        e.wb(e.lin(arena) + 6, [mode])
        e.wb(base, struct.pack('<HBB', far, tx, ty))
        s, o = cells
        ok = e.run(e.at(0xFD, 0x03EC), [x, y, s, o + 2, s, o + 3, s, o, arena[0], arena[1]]) & 0xFF
        walks.append([x, y, tx, ty, far, mode, ok] + list(struct.unpack('<HBB', e.rb(base, 4))))
    return dict(kind='sight', ground=ground.hex(), walks=walks)


def field(e, rng):
    e.reset_heap()
    arena = e.alloc(0x500)
    e.set_dsptr(ARENA, arena)
    ground = bytearray(rng.choice([5, 5, 5, 5, 9, 11, 13, 1, 0x17, rng.randrange(0x1C)]) for _ in range(WIDTH * HEIGHT))
    e.wb(e.lin(arena), bytes([5, 0, 0, 0, 0, 1, 0]))
    e.wb(e.lin(arena) + 7, ground)
    return arena, ground


def list_(e, rng):
    arena, ground = field(e, rng)
    n, slots = rng.randint(3, 20), []
    e.wb(e.ds(SLOTS), bytes(4 * 73))
    for i in range(n):
        slots.append([rng.randrange(12, 34), rng.randrange(4, 20), rng.choice([0, 1, 1, 1, 2, 3, 4])])
        e.wb(e.ds(SLOTS + 4 * (i + 1)), [slots[-1][0], slots[-1][1], 0, slots[-1][2]])
    e.set_dsb(SLOTS + 3, n)
    out = []
    for _ in range(4):
        s = rng.choice(slots)
        x, y, size = s[0], s[1], rng.choice([1, max(1, s[2])])
        far, cut, mode = rng.choice([1, 2, 5, 12, 0xFF]), rng.choice([255, 255, *range(8)]), rng.choice([0, 0, 1])
        e.wb(e.lin(arena) + 6, [mode])
        e.run(e.at(0xFD, 0x08D6), [x, y, far, cut, size, arena[0], arena[1]])
        m = e.dsb(0xBD7E)
        out.append([x, y, far, cut, size, mode, [list(e.rb(e.ds(0xBD7C + 3 * i), 3)) for i in range(1, m + 1)]])
    return dict(kind='list', ground=ground.hex(), slots=slots, searches=out)


def shared(game):
    """tpov_00cf's and tpov_00fd's shared routines, on an engine of their own."""
    from pod_names_oracle import cases
    rng = random.Random(0x232D)
    e = Dkk(game, ('find', 'end'))
    e.traps.pop(e.unit_linear(e.at(0xCF, 0x2C33))[0])
    trials = [side(e, rng) for _ in range(300)]
    trials += [caster(e, rng) for _ in range(1500)]
    e = Dkk(game, ('find', 'healed'))
    trials += [healed(e, rng) for _ in range(60)]
    e = Dkk(game, ('find',))
    for w in range(1, WORDS + 1):
        t = b'<%d>' % w
        e.wb(e.ds(NAMES + 21 * w), bytes([len(t)]) + t)
    trials += [name(e, rng, c) for c in cases(1000, 0x047F)]
    e = Dkk(game, ('area',))
    return trials + [f(e, rng) for f, n in ((cone, 20), (sight, 40), (list_, 80)) for _ in range(n)]


def main():
    game, out = sys.argv[1:3]
    rng, trials = random.Random(0x6B2), []
    e = Dkk(game, ('find', 'addmsg', 'add', 'heal', 'remove', 'save', 'status', 'damage'))
    trials += classes_(e, rng)
    for fn, n in ((resist, 300), (save, 300), (drop, 200), (damage, 400), (status, 150), (heal, 200), (gain, 200)):
        trials += [fn(e, rng) for _ in range(n)]
    e = Dkk(game, ('find',))
    trials += [fn(e, rng) for fn, n in ((yell, 200), (ammo, 200)) for _ in range(n)]
    e = Dkk(game, ('find', 'area', 'distance', 'pos', 'pos2', 'pos3', 'pos4', 'probe'))
    e.trap_ovr(e.at(0x102, 0x073D), Emu.ret(6))
    e.trap_ovr(e.at(0x102, 0x0895), Emu.ret(4, 0))
    e.fall = e.unit_linear(e.at(0x102, 0x0FBD))[0]
    trials += [map_(e, rng) for _ in range(250)]
    trials += shared(game)
    with open(out, 'w') as f:
        json.dump(dict(source='dkk_common_oracle.py', trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials')


if __name__ == '__main__':
    main()
