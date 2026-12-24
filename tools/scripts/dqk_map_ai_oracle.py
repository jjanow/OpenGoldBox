#!/usr/bin/env python3
"""The Dark Queen of Krynn v1.1: her fight maps, the start of a fight, the squares of the fallen and the computer's choices with items and
spells, run by the program itself (unicorn), for GoldBox.Core's DqkFightProgramTests.MapAi.cs (docs/re/dqk-routine-ledger.md "Combat").

Usage: python3 -P -E dqk_map_ai_oracle.py FLAT.EXE GAMEDIR OUT.json.gz [COUNT] [--jobs N] [--only KIND]

On dqk_fight_oracle.py's machine and made-up creatures; here the recalculation 0x0A7C2 and the readying 0x5E515 run too. Kinds:
- dungeon: 0x2C397 (with 0x2BCF0, 0x2BD62, 0x2BDDF, 0x2BE3E, 0x2BEEB, 0x2BF75, 0x2C18E) on every map of GEO.GLB, the party in many squares.
- wild: 0x2CB2B (with 0x2C49E, 0x2C550, 0x2C6D7, 0x2C869, 0x2C9D3) for every kind of ground, with and without a river.
- start: 0x2DAC7, the whole start of a fight, in the dungeon and outdoors; the effect triggers are written down, not run.
- squares: falls 0x2B075 and placings 0x2B3DD in a row, on acid, clouds, bodies and plain ground.
- keys: 0x2EE60, the keys during the computer's turn.
- ready: 0x2F1A6, readying, with weapons, shields, missiles, wands and scrolls, above and under water.
- choose: 0x2E116, the spell (0x2F92E) and the rolls; 0x272A3 answers from the case.
- arms: 0x2DE10, a whole turn of the computer with items and memorised spells. Only spells that take time (0x272A3 begins them) or
  fail under water: what a spell does is the spells' oracle.
"""
import base64
import gzip
import json
import multiprocessing
import os
import random
import struct
import sys
import zlib

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dqk_fight_oracle as fight  # noqa: E402
from dqk_fight_oracle import COMB, DS, EFFECTS, ITEMS, SIDE, STATUS, sparse  # noqa: E402
from ecl import DqkEcl  # noqa: E402

KINDS = ['dungeon', 'wild', 'start', 'squares', 'keys', 'ready', 'choose', 'arms']
fight.QUIET = [a for a in fight.QUIET if a not in (0x0A7C2, 0x07202, 0x107EB)] + [
    0x24864, 0x275E8, 0x0A43F, 0x0C011, 0x0C01C, 0x0C9CC, 0x0C6C1, 0x0BE49, 0x128C7]
NO_WATER = [0x4A, 9, 0x2F, 0x76, 0x73, 0x7C]
GUARDS = [0x7D, 0x3C, 0x50, 0x51, 0x67, 0x29, 0x42, 0x43]


class Program(fight.Program):
    def __init__(self, path, folder):
        super().__init__(path, folder)
        self.key, self.cast, self.triggers = 0, None, []
        for at, f in ((0x107EB, lambda *_: int(self.key != 0)), (0x12DA8, lambda *_: self.key), (0x07202, self.trigger)):
            self.uc.hook_add(fight.UC_HOOK_CODE, self.hook, f, fight.linear(at), fight.linear(at))
        name = next(os.path.join(d, f) for d, _, fs in os.walk(folder) for f in fs if f.upper() == 'GEO.GLB')
        self.maps = {i: b[2:] for i, b in DqkEcl(name).blocks()}
        self.slow = [k for k in range(1, 127) if self.data[0x27FA + 22 * k] >= 3 and self.data[0x27F8 + 22 * k]]
        self.castable = [k for k in range(1, 127) if self.data[0x27F8 + 22 * k]]
        self.kinds = [t for t in range(1, 0x6A) if any(self.types[16 * t:16 * t + 16])]

    def trigger(self, number, offset, segment, *_):
        at = self.lfar(segment * 16 + offset)
        self.triggers.append([number & 255, self.recs.index(at) if at in self.recs else -1])
        return 0

    def begins(self):
        """0x272A3 answers from the case (kind choose; a shard runs one kind): the spell asked for is written down."""
        if hasattr(self, 'answering'):
            return
        self.answering = True

        def answer(spell, _flag, offset, segment, *_):
            self.asked.append(spell & 255)
            self.uc.mem_write(segment * 16 + offset, bytes([self.cast]))
            return 0
        self.uc.hook_add(fight.UC_HOOK_CODE, self.hook, answer, fight.linear(0x272A3), fight.linear(0x272A3))

    # ---- the scene ----
    def blank(self):
        self.uc.mem_write(DS * 16, self.data)
        self.at, self.log = fight.HEAP, []
        self.world, self.arena = self.take(0x400), self.take(0x500)
        self.wfar(0xB20F, self.world)
        self.wfar(0xBEDB, self.arena)

    def land(self, rng, number=None):
        """A map of the game as its loader leaves it: eight header bytes, four planes of 0x310."""
        number = rng.choice(sorted(self.maps)) if number is None else number
        b = self.maps[number]
        high, wide = b[0], b[1]
        at = self.take(0xC48)
        self.uc.mem_write(at, b[:8])
        for k in range(4):
            self.uc.mem_write(at + 8 + 0x310 * k, b[8 + k * high * wide:8 + (k + 1) * high * wide])
        self.wfar(0xCA08, at)
        x, y = rng.randrange(wide), rng.randrange(high)
        if rng.random() < 0.3:
            x = rng.choice([0, 1, wide - 2, wide - 1])
        if rng.random() < 0.3:
            y = rng.choice([0, 1, high - 2, high - 1])
        self.wb(0xC9F0, x, y)
        return dict(map=number, x=x, y=y)

    def ground_now(self):
        return base64.b64encode(zlib.compress(self.r(self.arena + 9, 1250), 9)).decode()

    def give(self, i, c, items=None, effects=None):
        """Items and effects for creature i, in the case and in the program's memory."""
        if effects is not None:
            c['effects'][i] = effects
            nodes = [self.take(9) for _ in effects]
            for k, e in enumerate(effects):
                self.uc.mem_write(nodes[k], bytes([e, 0, 0, 0xFF, 0]))
                self.wp(nodes[k] + 5, nodes[k + 1] if k + 1 < len(nodes) else 0)
            self.wp(self.recs[i] + EFFECTS, nodes[0] if nodes else 0)
        if items is not None:
            c['items'][i] = [bytes(b).hex() for b in items]
            at = [self.take(0x3D) for _ in items]
            for k, b in enumerate(items):
                self.uc.mem_write(at[k], bytes(b))
                self.wp(at[k], at[k + 1] if k + 1 < len(at) else 0)
            self.wp(self.recs[i] + ITEMS, at[0] if at else 0)
            self.own[i] = at

    def pack(self, rng, mask):
        """What one carries: weapons, missiles, shields, armour, scrolls and wands, some readied as the program would allow."""
        def of(test):
            return [t for t in self.kinds if test(self.types[16 * t:16 * t + 16])]
        melee, bows = of(lambda r: r[0] == 0 and not r[14] & 8), of(lambda r: r[0] == 0 and r[14] & 8)
        thrown, shields = of(lambda r: r[0] == 0 and r[14] & 0x10), of(lambda r: r[0] == 1)
        rest = [t for t in self.kinds if self.types[16 * t]]
        out, hands, slots = [], 0, set()
        for _ in range(rng.choice([1, 2, 3, 4, 6, 8])):
            group = rng.choice([melee, melee, bows, bows, thrown, shields, [0x1E, 0x0C, 0x4A], [0x1E, 0x0C, 0x4A], rest])
            t = rng.choice(group)
            r = self.types[16 * t:16 * t + 16]
            b = bytearray(0x3D)
            b[0x28] = t
            b[0x30] = rng.choice([0, 0, 1, 2, 3, 5, 0xFF])
            b[0x34] = rng.choice([0] * 9 + [1])
            b[0x35] = rng.choice([1, 2, 20, 40]) if t in (0x1E, 0x0C, 0x4A) or r[14] & 0x10 and rng.random() < 0.6 else 0
            b[0x2C] = rng.choice([1, 10, 10, 60])
            slot = r[0] if r[0] < 9 else 'a' if t == 0x1E else 'b' if t in (0x0C, 0x4A) else None
            if slot is not None and slot not in slots and hands + r[1] <= 2 and r[13] & mask and rng.random() < 0.6:
                b[0x32] = 1
                slots.add(slot)
                hands += r[1]
            out.append(b)
        return out

    def armed(self, rng, everybody):
        """A scene of the fight oracle, everybody (or the first alone) with a pack; the stats recalculated."""
        c = self.build(rng, 'act')
        self.own = {}
        for i, p in enumerate(self.recs):
            r = bytearray(self.r(p, fight.REC))
            r[0xBF] = rng.choice([0xFF, 0xFF, 0xFF, 0x08, 0x02, 0x01, 0x40, 0x04])
            r[0xB5], r[0xB7], r[0xB9] = rng.choice([1, 1, 2, 3]), rng.choice([2, 2, 4, 8]), rng.choice([0, 0, 1, 4, 0xFF])
            r[0x87], r[0xBB] = rng.randint(30, 60), rng.randint(40, 70)
            self.uc.mem_write(p, bytes(r))
            if i == 0 or everybody:
                self.give(i, c, items=self.pack(rng, r[0xBF]))
            self.give(i, c, effects=c['effects'][i] + [e for e in GUARDS if rng.random() < 0.08])
        self.links = [self.r(p, 12) + self.r(p + COMB, 4) for p in self.recs]
        c['water'] = rng.choice([0, 0, 1])
        self.uc.mem_write(self.world + 0x3C, bytes([c['water']]))
        c['g'] = sparse(self.r(self.world, 0x400))
        c['recs'] = [self.plain(p) for p in self.recs]
        for p in self.recs:
            self.call(0x0A7C2, p)
        return c

    def plain(self, p):
        """A record without its pointers."""
        b = bytearray(self.r(p, fight.REC))
        b[0:0x44] = bytes(0x44)
        return sparse(b)

    def carried(self, i):
        """Creature i's items: which one, readied, how many."""
        out, p = [], self.lfar(self.recs[i] + ITEMS)
        while p:
            out.append([self.own[i].index(p) if p in self.own[i] else -1, self.r(p + 0x32)[0], self.r(p + 0x35)[0]])
            p = self.lfar(p)
        return out

    def stats(self, i):
        r = self.r(self.recs[i], fight.REC)
        return [r[0xCA], *r[0x18D:0x190], *r[0x190:0x19A]]

    # ---- the kinds ----
    def run(self, rng, kind, number=None):
        self.triggers, self.key, self.cast, self.asked = [], 0, None, []
        c = getattr(self, 'do_' + kind)(rng, number)
        c['kind'], c['end'] = kind, self.seed
        return c

    def do_dungeon(self, rng, number):
        self.blank()
        numbers = sorted(self.maps)
        c = self.land(rng, numbers[number % len(numbers)])
        self.call(0x2C397)
        return dict(c, out=self.ground_now())

    def do_wild(self, rng, number):
        self.blank()
        c = dict(ground=number % 32, river=rng.choice([0, 1]), seed=rng.getrandbits(31))
        self.uc.mem_write(self.world + 0x1A2, bytes([c['ground']]))
        self.uc.mem_write(self.world + 0x33, bytes([c['river']]))
        self.seed = c['seed']
        self.call(0x2CB2B)
        return dict(c, out=self.ground_now())

    def do_start(self, rng, _):
        c = self.build(rng, 'place')
        self.own = {}
        c.update(self.land(rng))
        g = bytearray(self.r(self.world, 0x400))
        g[0x22], g[0x37] = rng.choice([0, 1, 1]), rng.choice([0, 1, 2])
        g[0x33], g[0x1A2] = rng.choice([0, 0, 1]), rng.randrange(32)
        g[0x20] = rng.randint(1, min(8, len(self.recs)))
        self.uc.mem_write(self.world, bytes(g))
        for i, p in enumerate(self.recs):
            self.uc.mem_write(p + COMB, bytes(4))
            if i < g[0x20]:
                self.uc.mem_write(p + SIDE, b'\0\0')
        for i, p in enumerate(self.recs):
            self.uc.mem_write(p + STATUS, bytes([rng.choice([0, 0, 0, 0, 1, 4, 6, 7, 8, 9]) if i else 0, 0]))
            self.uc.mem_write(p + 0x18B, bytes([int(self.r(p + STATUS)[0] in (0, 1))]))
        c['sides'] = rng.choice([0, 0, 0, 1, 2, 5, 0x0F, 0x20])
        if c['sides'] == 0x20 and sum(self.r(p + SIDE)[0] for p in self.recs) > 6:
            c['sides'] = 3
        self.wb(0xC2E7, c['sides'], 0)
        c['g'], c['recs'] = sparse(g), [self.plain(p) for p in self.recs]
        self.wb(0xC2DE, 77)
        self.wb(0xB1CB, 1)
        self.wb(0xC5D3, 5)
        self.call(0x2DAC7)
        left, p = [], self.far(0xC6E5)
        while p:
            left.append(self.recs.index(p))
            p = self.lfar(p)
        slots = []
        for k in range(1, self.b(0xC3EF)):
            d = self.r(DS * 16 + 0xC3F1 + 6 * k, 6)
            slots.append([self.recs.index(self.far(0xB2F8 + 4 * k)), d[0], d[2], d[5]])
        c['cells'], c['out'] = [], self.ground_now()
        c['left'], c['slots'], c['bodies'], c['triggers'] = left, slots, self.bodies(), self.triggers
        c['combs2'] = [self.r(self.lfar(self.recs[i] + COMB), 0x18).hex() for i in left]
        c['after'] = [[self.r(self.recs[i] + 0x9B)[0], self.r(self.recs[i] + 0x18B)[0], self.effects(self.recs[i])] for i in left]
        c['state'] = [self.b(0xC6B8), self.b(0xB1CB), self.b(0xAE4C), self.b(0xB45A), self.r(self.arena + 2)[0], self.r(self.arena + 4)[0]]
        return c

    def bodies(self):
        out = []
        for k in range(1, self.b(0xC5D3) + 1):
            d, p = self.r(DS * 16 + 0xC526 + 9 * k, 9), self.far(0xC526 + 9 * k)
            out.append([self.recs.index(p), d[4], d[6], d[8]] if p else [-1])
        return out

    def do_squares(self, rng, _):
        c = self.build(rng, 'act')
        cells = bytearray(self.r(self.arena + 9, 1250))
        for x, y in c['places']:
            if rng.random() < 0.6:
                cells[y * 50 + x] = rng.choice([0x46, 0x46, 0x1B, 0x1C, 0x1D, *rng.sample(fight.TILES, 4)])
        for i, p in enumerate(self.recs):
            self.uc.mem_write(p + STATUS, bytes([rng.choice([0, 3, 4, 5, 6, 7, 8]), 0]))
            self.uc.mem_write(self.combs[i] + 0x14, bytes([rng.choice([0, 0, 0, 1])]))
        self.wfar(0xC2D6, 0)
        if rng.random() < 0.6:                          # a cloud of the list, its nine squares by DS:6341
            x, y = rng.choice(c['places'])
            node = bytearray(0x20)
            node[0x1C], node[0x1D], tile = x, y, rng.choice([0x1B, 0x1C, 0x1D, 0x46])
            for k in range(1, 10):
                d = self.b(0x6341 + k)
                at = (y + struct.unpack('b', self.r(DS * 16 + 0x6192 + d))[0]) * 50 + x + struct.unpack('b', self.r(DS * 16 + 0x6189 + d))[0]
                if rng.random() < 0.8:
                    node[8 + k], node[0x12 + k], cells[at] = cells[at], 1, tile
            at = self.take(0x20)
            self.uc.mem_write(at, bytes(node))
            self.wfar(0xC2D6, at)
            c['cloud'] = [x, y, list(node[9:0x12]), list(node[0x13:0x1C])]
        self.uc.mem_write(self.arena + 9, bytes(cells))
        c['cells'] = [[i, v] for i, v in enumerate(cells) if v != 0x17]
        c['recs'], c['combs'] = [self.plain(p) for p in self.recs], [sparse(self.r(q, 0x18)) for q in self.combs]
        self.wb(0xC5D3, 0)
        c['steps'], c['out'] = [], []
        for _ in range(rng.randint(1, 9)):
            i, (x, y) = rng.randrange(len(self.recs)), rng.choice(c['places'])
            if self.b(0xC5D3) < 8 and rng.random() < 0.55:
                c['steps'].append([i])
                self.call(0x2B075, self.recs[i])
                ok = 1
            else:
                x, y, lay = x + rng.choice([0, 0, 1, -1]), y + rng.choice([0, 0, 1]), rng.choice([0, 1, 1])
                c['steps'].append([i, x, y, lay])
                ok = self.call(0x2B3DD, self.recs[i], x, y, lay) & 255
            slots = []
            for k in range(1, len(self.recs) + 1):
                d = self.r(DS * 16 + 0xC3F1 + 6 * k, 6)
                slots.append([d[0], d[2], d[5]])
            d = self.r(self.combs[i], 0x18)
            c['out'].append([ok, self.ground_now(), slots, self.bodies(), [d[3], d[7], d[8]]])
        return c

    def do_keys(self, rng, _):
        c = self.build(rng, 'act')
        for p in self.recs:
            self.uc.mem_write(p + 0x18C, bytes([rng.choice([0, 1, 1])]))
            self.uc.mem_write(p + 0x9B, bytes([rng.choice([0, 0x7F, 0x80, 0xB2])]))
        c['recs'] = [self.plain(p) for p in self.recs]
        c['key'], c['magic'] = rng.choice([0, 0x20, 0x20, 0xCC, 0xCC, 0x41]), rng.choice([0, 1])
        self.key = c['key']
        self.wb(0xB1CB, c['magic'])
        done = self.call(0x2EE60, self.recs[0]) & 255
        c['out'] = [done, self.b(0xB1CB), self.r(self.combs[0] + 3)[0], [self.r(p + 0x18C)[0] for p in self.recs]]
        return c

    def do_ready(self, rng, _):
        c = self.armed(rng, False)
        c['target'] = rng.choice([-1, *range(1, len(self.recs))])
        self.call(0x2F1A6, self.recs[0], *([self.recs[c['target']]] if c['target'] >= 0 else [0, 0]))
        c['out'] = [self.carried(0), self.stats(0)]
        return c

    def memorise(self, rng, p, spells):
        own = bytearray(0x89)
        for _ in range(rng.choice([1, 3, 8, 30])):
            own[rng.randrange(0x89)] = rng.choice(spells) | rng.choice([0, 0, 0, 0x80])
        self.uc.mem_write(p + 0xCE, bytes(own))

    def do_choose(self, rng, _):
        c = self.build(rng, 'act')
        me = self.recs[0]
        self.memorise(rng, me, self.castable)
        for k in range(7):
            self.uc.mem_write(me + 0xA5 + k, bytes([rng.choice([0, 0, 0, 1, 5, 9])]))
        self.uc.mem_write(me + 0x9B, bytes([rng.choice([0, 0x7E, 0x7F, 0xB2, 0xB2, 0xB2])]))
        self.uc.mem_write(self.combs[0] + 1, bytes([rng.choice([0, 1, 1, 1, 1])]))
        self.uc.mem_write(self.combs[0] + 0x15, bytes([rng.choice([0, 0, 0, 0, 0, 1])]))
        self.uc.mem_write(self.world + 2, bytes([rng.choice([0] * 9 + [1])]))
        c['g'], c['recs'], c['combs'] = sparse(self.r(self.world, 0x400)), [self.plain(p) for p in self.recs], [sparse(self.r(q, 0x18)) for q in self.combs]
        c['magic'], c['cast'] = rng.choice([0, 1]), rng.choice([0, 1])
        self.wb(0xB1CB, c['magic'])
        self.cast = c['cast']
        self.begins()
        done = self.call(0x2E116, me) & 255
        c['out'] = [done, self.asked]
        return c

    def do_arms(self, rng, _):
        c = self.armed(rng, True)
        me = self.recs[0]
        for p in self.recs:
            self.uc.mem_write(p + 0xCE, bytes(0x89))
        if rng.random() < 0.5:
            self.memorise(rng, me, self.slow + (NO_WATER * 6 if c['water'] else []))
        self.lure(c, rng)
        self.aimed(c, rng, me)
        self.uc.mem_write(me + 0x18C, b'\1')
        self.uc.mem_write(me + 0x9B, bytes([rng.choice([0, 0x7F, 0xB2])]))
        self.uc.mem_write(self.combs[0] + 0x16, b'\1')
        c['recs2'] = [self.plain(p) for p in self.recs]
        c['combs'] = [sparse(self.r(q, 0x18)[:0xB] + bytes(4) + self.r(q + 0xF, 9)) for q in self.combs]
        order = [0] + rng.sample(range(1, len(self.recs)), len(self.recs) - 1)
        c['order'] = order
        for k in range(0x40):
            self.wfar(0xBD99 + 4 * k, self.recs[order[k - 1]] if 1 <= k <= len(order) else 0)
        self.wb(0xBD2D, 1)
        self.call(0x2DE10, me, count=60_000_000)
        squares = []
        for k in range(1, len(self.recs) + 1):
            d = self.r(DS * 16 + 0xC3F1 + 6 * k, 6)
            squares.append([d[0], d[2], d[5]])
        c['out'] = [[self.r(p + STATUS)[0], self.r(p + 0x18B)[0], self.r(p + 0x198)[0]] for p in self.recs]
        c['combs2'] = [[d[0], d[3], d[7], d[8], d[9], d[0xA], d[0x10], d[0x13], d[0x15]] for d in (self.r(q, 0x18) for q in self.combs)]
        c['squares'], c['aim'], c['slot'] = squares, self.target(me), self.b(0xBD2D)
        c['items2'], c['stats'] = [self.carried(i) for i in range(len(self.recs))], self.stats(0)
        c['order2'] = [self.recs.index(p) for k in range(1, len(order) + 1) if (p := self.far(0xBD99 + 4 * k))]
        return c


def shard(job):
    path, folder, kind, start, step, count = job
    p, out, bad = Program(path, folder), [], 0
    for i in range(start, count, step):
        try:
            out.append((i, p.run(random.Random('%s %d' % (kind, i)), kind, i)))
        except Exception as e:  # noqa: BLE001
            bad += 1
            print(kind, i, repr(e)[:200], flush=True)
            p = Program(path, folder)
    return kind, bad, out


def main(argv):
    jobs, only, rest = 3, None, []
    argv = iter(argv)
    for a in argv:
        if a == '--jobs':
            jobs = int(next(argv))
        elif a == '--only':
            only = next(argv).split(',')
        else:
            rest.append(a)
    count = int(rest[3]) if len(rest) > 3 else 150
    work = [(rest[0], rest[1], kind, k, jobs, count) for kind in only or KINDS for k in range(jobs)]
    found = {}
    with multiprocessing.Pool(jobs) as pool:
        for kind, bad, out in pool.imap_unordered(shard, work):
            found.setdefault(kind, []).extend(out)
    cases = [c for kind in only or KINDS for _, c in sorted(found[kind], key=lambda v: v[0])]
    with gzip.GzipFile(rest[2], 'wb', 9, mtime=0) as f:
        f.write(json.dumps({'program': 'dqk 1.1', 'cases': cases}, separators=(',', ':')).encode())
    print({k: sum(c['kind'] == k for c in cases) for k in KINDS})


if __name__ == '__main__':
    main(sys.argv[1:])
