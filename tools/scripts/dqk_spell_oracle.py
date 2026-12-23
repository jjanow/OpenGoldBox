#!/usr/bin/env python3
"""Dark Queen's spell unit against ours: made-up cases run by DQK.EXE v1.1's own routines (s236).

    dqk_spell_oracle.py FLAT.EXE OUT.json.gz [--cases N] [--spell ID] [--jobs 4]

Kinds: "level" (0x0B4E0), "can" (0x5A311), "range" (0x5B214), "duration" (0x5B2FB), "routine" (0x5C495, the routine and the blasts after it, in a
fight on a made-up map and outside one; Dispel Magic also over a cloud a spell has just made), "cast" (0x5B73B whole in a fight, the pick
DS:C6ED answered from the case). Stubbed on both sides: the effect handlers 0x53775, the recalculations 0x08AEC and 0x0A7C2, leaving the
map 0x2B075; pictures, sounds and waits do nothing. Everything else (the saves, the touch, damage, status, effects, area searches, the bolt) is
the program's. DqkSpellProgramTests compares.
"""
import argparse
import gzip
import json
import multiprocessing
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from dqk_emu import Dqk, DS  # noqa: E402

REC, SLOTS = 0x19E, 137
UNUSED = {65, 95, 97, 99}
QUIET = [0x23CAF, 0x23C23, 0x2AB66, 0x249BF, 0x24B98, 0x12636, 0x0B245, 0x0D369, 0x0D380, 0x0E554, 0x2A57D, 0x30F35, 0x3110B, 0x0CA66,
         0x108BA, 0x0E51C, 0x0A43F, 0x247E1, 0x0E1F7, 0x2A7F4]
EFFECTS = [1, 3, 0x0B, 0x0C, 0x0F, 0x14, 0x19, 0x1B, 0x1F, 0x21, 0x22, 0x26, 0x2B, 0x2C, 0x33, 0x35, 0x37, 0x39, 0x3F, 0x44, 0x48, 0x4D, 0x4F, 0x6F,
           0x73, 0x76, 0x7E, 0x96, 0x96, 0xAC, 0xB9, 0xD7]


class Machine(Dqk):
    def __init__(self, path):
        super().__init__(path)
        self.log, self.menu, self.recs = [], 0, []
        for at in QUIET:
            self.trap(at, lambda em: 0)
        self.trap(0x2A946, lambda em: 1)
        self.trap(0x0E5D4, lambda em: em.yes())
        self.trap(0x0FFD9, lambda em: em.menu)
        self.picked, self.facing = 1, None
        self.trap(0x2ACCB, self._pose)  # it sets the caster's facing and draws him
        self.trap(0x5B63E, self._picked)
        self.trap(0x53775, self._handler)
        self.trap(0x08AEC, lambda em: em.note('recalc %d %d' % (em.arg(2) & 0xFF, em.who(em.farg(0)))))
        self.trap(0x0A7C2, lambda em: em.note('stat %d' % em.who(em.farg(0))))
        self.trap(0x2B075, lambda em: em.note('leave %d' % em.who(em.farg(0))))
        self.trap(0x0B14E, lambda em: em.say(em.farg(0), em.farg(2)))
        self.trap(0x24301, lambda em: em.say(em.farg(0), em.farg(3)) if em.arg(2) & 0xFF else 0)
        self.trap(0x0B11C, lambda em: em.say(em.farg(0) and 0, em.farg(0)))
        self.trap(0x0B45A, lambda em: em.note('healed %d' % em.who(em.farg(0))))
        self.call(0x59F52)
        self.reversed = [i for i in range(1, 141) if self.word(self.ds(0x27E9 + 22 * i)) == 0xFF]
        for i in self.reversed:  # no casting class: 0x0B4E0 would return what its stack held; ours takes the cleric's level
            self.set(0x27E9 + 22 * i, bytes(2))
        self.clean = self.rb(DS * 16, 0xF000)
        self.base = self.at

    def _pose(self, em):
        if self.facing is None:
            self.facing = self.arg(2) & 0xFF
        return 0

    def _picked(self, em):
        self.wb(self.farg(2), bytes([self.picked]))
        return 0

    def yes(self):
        return 1

    def note(self, s):
        self.log.append(s)
        return 0

    def who(self, p):
        return self.recs.index(p) if p in self.recs else -1

    def say(self, who, text):
        b = self.rb(text, 80)
        self.log.append('say %d %s' % (self.who(who), b[:b.index(0)].decode('latin1')))
        return 0

    def _handler(self, em):
        return self.note('handler %d %d %d' % (self.arg(0) & 0xFF, self.who(self.farg(1)), self.arg(5) & 0xFF))

    def setup(self, k):
        self.wb(DS * 16, self.clean)
        self.at, self.log, self.recs, self.menu = self.base, [], [], k.get('menu', 0)
        g = self.alloc(0x410)
        for i, v in k['globals']:
            self.wb(g + i, bytes([v]))
        self.set(0xB20F, self.ptr(g))
        self.combat = []
        for c in k['creatures']:
            p = self.alloc(REC)
            self.recs.append(p)
            self.combat.append(self.alloc(24))
            self.wb(p, bytes.fromhex(c['record']))
        for i, c in enumerate(k['creatures']):
            p = self.recs[i]
            self.wb(p, self.ptr(self.recs[i + 1] if i + 1 < len(self.recs) else 0))
            prev = p + 4
            self.wb(prev, bytes(4))
            for e in c['effects']:
                n = self.alloc(9)
                self.wb(n, bytes.fromhex(e) + bytes(4))
                self.wb(prev, self.ptr(n))
                prev = n + 5
            self.wb(p + 0x40, self.ptr(self.combat[i] if k['fight'] else 0))
            if c.get('other') is not None:
                self.wb(self.combat[i] + 0xB, self.ptr(self.recs[c['other']]))
        self.set(0xC6E5, self.ptr(self.recs[0]))
        self.set(0xAD67, self.ptr(self.recs[k['current']]))
        self.set(0xAE57, struct.pack('<H', 5 if k['fight'] else 4))
        self.set(0xB7FC, bytes([k['item']]))
        self.set(0xB2EA, struct.pack('<H', k['spell']))
        if k['fight']:
            arena = self.alloc(9 + 50 * 25)
            self.arena = arena + 9
            self.wb(self.arena, bytes([k['ground']]) * (50 * 25))
            for x, y, t in k['cells']:
                self.wb(self.arena + y * 50 + x, bytes([t]))
            self.set(0xBEDB, self.ptr(arena))
            self.set(0xB7FD, bytes(50 * 25))
            self.set(0xC3EF, bytes([len(self.recs)]))
            for i, (x, y) in enumerate(k['squares']):
                self.set(0xC3F1 + 6 * (i + 1), struct.pack('<hhBB', x, y, 0, 1))
                self.set(0xB2F8 + 4 * (i + 1), self.ptr(self.recs[i]))
                if self.rb(self.recs[i] + 0x64, 1)[0] != 9:  # one who waits outside the fight (126) has a slot but no square
                    self.set(0xB7FD + y * 50 + x, bytes([i + 1]))
            self.set(0xBD2C, bytes([k['aim'][0]]))
            self.set(0xBD49, bytes([k['aim'][1]]))
        self.set(0xC6F4, bytes([len(k['targets'])]))
        for i, t in enumerate(k['targets']):
            self.set(0xC5E3 + 4 * i, self.ptr(self.recs[t]))
        for kind, (lst, count) in enumerate(((0xC282, 0xBD4C), (0xAD70, 0xAD6E), (0xADC4, 0xAD6F))):
            for n, t in enumerate(k['blasts'][kind]):
                self.set(lst + 4 * (n + 1), self.ptr(self.recs[t]))
            self.set(count, bytes([len(k['blasts'][kind])]))
        self.seed = k['seed']

    def result(self, k):
        out = []
        for c, p in zip(k['creatures'], self.recs):
            was, now = bytes.fromhex(c['record']), self.rb(p, REC)
            changed = [[j, now[j]] for j in range(REC) if j >= 0x44 and now[j] != was[j]]
            fx, n, guard = [], self.far(p + 4), 0
            while n and guard < 60:
                fx.append(self.rb(n, 5).hex())
                n, guard = self.far(n + 5), guard + 1
            out.append({'changed': changed, 'effects': fx})
        r = {'creatures': out, 'log': self.log, 'seed': self.seed}
        if k['fight']:
            a = self.rb(self.arena, 1250)
            was = bytearray([k['ground']]) * 1250
            for x, y, t in k['cells']:
                was[y * 50 + x] = t
            r['slots'] = [list(struct.unpack('<hhBB', self.rb(self.ds(0xC3F1 + 6 * (i + 1)), 6))) for i in range(len(self.recs))]
            r['arena'] = [[i % 50, i // 50, a[i]] for i in range(1250) if a[i] != was[i]]
        return r


def creature(r, i):
    b = bytearray(REC)
    b[0x0C:0x58] = bytes(0x4C)
    struct.pack_into('<H', b, 0x58, r.choice([6, 6, 7, 7, 0, 1, 2, 3, 4, 5]))
    b[0x5A] = r.choice([0, 5, 2, 3])
    struct.pack_into('<H', b, 0x64, r.choice([0] * 9 + [1, 4, 5, 6, 7, 10]))
    struct.pack_into('<H', b, 0x66, r.choice([0, 1]))
    for j in range(0x79, 0x87):
        b[j] = r.randint(3, 20)
    b[0x89] = r.choice([r.randint(1, 40), r.randint(20, 150)])
    b[0x198] = r.randint(0 if r.random() < 0.05 else 1, b[0x89])
    for j in range(5):
        b[0x8B + j] = r.randint(2, 19)
    b[0x8A] = 1
    b[0x91] = r.randint(0, 14)
    b[0x9B] = r.choice([0, 0, 0xB3, 0x40])
    for j in range(7):
        b[0xA5 + j] = r.choice([0, 0, r.randint(1, 20)])
        b[0xAC + j] = r.choice([0, 0, 0, r.randint(1, 9)])
    b[0xCB] = r.choice([0, 0, 1, 2])
    b[0xC7] = r.choice([0, 0x40, 0x42, 0xFF, r.randint(0, 255)])
    b[0xC8] = r.choice([0, 2, 8, 0xFF, r.randint(0, 255)])
    b[0xCC] = r.choice([0, 0, 0, 0, 50])
    b[0x93] = 0
    for j in range(SLOTS):
        b[0xCE + j] = r.choice([0, 0, 0, r.randint(1, 126), r.randint(1, 126) | 0x80])
    b[0x18B] = 1 if struct.unpack_from('<H', b, 0x64)[0] == 0 else 0
    b[0x18C] = r.choice([0, 1])
    b[0x18D] = r.randint(0, 40)
    b[0x18E] = r.randint(20, 60)
    b[0x18F] = b[0x18E]
    struct.pack_into('<H', b, 0x19B, r.choice([4, 4, 0, 1, 2, 3, 5, 6, 7]))
    b[0x19D] = r.randint(0, 3)
    fx = [struct.pack('<BHBB', r.choice(EFFECTS), r.choice([0, 5, 100]), r.randint(0, 255), r.choice([0, 1])).hex() for _ in range(r.choice([0, 1, 2, 4]))]
    return {'record': b.hex(), 'effects': fx, 'other': None}


def case(r, kind, spell, n):
    count = r.randint(3, 7)
    fight = kind == 'cast' or kind == 'routine' and (n % 3 != 2 or spell in (34, 91, 101, 51, 129, 84, 92, 124, 83, 138, 60, 126))
    k = {'kind': kind, 'spell': spell, 'fight': fight, 'seed': r.getrandbits(32), 'current': r.randrange(count), 'item': r.choice([0, 0, 0, 1]),
         'creatures': [creature(r, i) for i in range(count)], 'menu': r.choice([0, 1]),
         'globals': [[0x3C, r.choice([0, 0, 1])], [0x22, r.choice([0, 1])], [1, r.choice([0, 2, 255])], [0x2F, r.choice([0, 1, 254])],
                     [0x27, r.randint(1, 5)]] + [[0x1F9 + i, r.randint(0, 3)] for i in range(1, 4)]}
    others = [i for i in range(count) if i != k['current']]
    if spell == 102:  # Restoration: people with a real race, class and order, some levels lost
        for c in k['creatures']:
            rec, a = bytearray.fromhex(c['record']), r.choice([[0], [1], [2], [3], [4], [5], [6], [0, 2], [2, 5], [0, 5], [5, 6], [2, 5, 6]])
            for i in range(7):
                rec[0xA5 + i] = r.choice([1, 3, 8, 11, 12, 17, 18, 25]) if i in a else 0
                rec[0x9E + i] = rec[0xA5 + i] + r.choice([0, 1, 1, 2, 4]) if i in a and n % 4 else 0
            rec[0x81] = r.randint(3, 18)
            struct.pack_into('<H', rec, 0x58, r.randint(1, 6))
            rec[0x19A] = r.randint(1, 3)
            rec[0x89] = r.randint(10, 120)
            rec[0xBE], rec[0xC0], rec[0x198] = rec[0x89] + r.choice([0, 5, 21, 40]), r.randint(5, 80), r.randint(1, rec[0x89])
            struct.pack_into('<II', rec, 0x44, r.choice([0, 9000, 400000, 3000000]), r.choice([0, 50000, 900000, 5000000]))
            c['record'] = rec.hex()
    k['creatures'][k['current']]['other'] = r.choice(others + [None])
    k['targets'] = r.sample(range(count), 1 if n % 2 == 0 else r.randint(1, min(count, 4) if spell in (23, 49, 94) else count))
    k['blasts'] = [[], [], []]
    if kind == 'cast':
        k['pick'] = int(n % 4 != 3)
        rec = bytearray.fromhex(k['creatures'][k['current']]['record'])
        rec[0xCE + r.randrange(SLOTS)] = spell & 0x7F
        k['creatures'][k['current']]['record'] = rec.hex()
        if n % 3 == 1:  # a feebleminded caster is not refused
            k['creatures'][k['current']]['effects'].append('4405000301')
    if spell in (41, 46) and fight and kind == 'routine' and n % 2:
        k['before'] = r.choice([34, 101])
    if fight:
        k['ground'] = r.choice([5, 9, 0x17, 0x17, 0x2D, 1])
        cx, cy = r.randint(3, 46), r.randint(3, 21)
        free = [(x, y) for x in range(max(0, cx - 5), min(50, cx + 6)) for y in range(max(0, cy - 4), min(25, cy + 5))]
        k['squares'] = r.sample(free, count)
        k['cells'] = [[x, y, r.choice([1, 2, 5, 9, 0x2D])] for x, y in r.sample(free, 6) if (x, y) not in k['squares']]
        k['aim'] = k['squares'][others[0]] if spell in (84, 92) else r.choice([k['squares'][k['targets'][0]], r.choice(free)])
        if spell == 126:
            k['ground'] = r.choice([0x17, 0x45, 0x45, 0x17, 5])
            inner = [(x, y) for x, y in free if 2 <= x <= 47 and 2 <= y <= 22]  # at the map's edge the program never ends (fixed in ours)
            k['squares'] = r.sample(inner, count)
            for d in r.sample(others, r.choice([0, 1, 1, 2, 2, len(others)])):
                rec = bytearray.fromhex(k['creatures'][d]['record'])
                struct.pack_into('<H', rec, 0x64, 9)
                rec[0x18B] = 0
                k['creatures'][d]['record'] = rec.hex()
        if spell == 0:
            dead = r.sample(range(count), r.randint(1, 3))
            for d in dead:
                k['blasts'][r.randrange(3)].append(d)
                rec = bytearray.fromhex(k['creatures'][d]['record'])
                struct.pack_into('<H', rec, 0x64, 10)
                rec[0x18B] = 0
                k['creatures'][d]['record'] = rec.hex()
    return k


def shard(job):
    path, todo = job
    em, out = Machine(path), []
    for kind, spell, n in todo:
        k = case(random.Random('%s %d %d' % (kind, spell, n)), kind, spell, n)
        em.setup(k)
        p = em.recs[k['current']]
        try:
            if kind == 'cast':
                em.set(0xC6ED, struct.pack('<2H', 0x0FD1, 0x1D99))
                em.picked, em.facing, done = k['pick'], None, em.alloc(2)
                em.call(0x5B73B, spell, 1, 0, 0, done >> 4)
                k['result'] = em.result(k)
                k['result']['facing'] = em.facing or 0
            elif kind == 'routine':
                if 'before' in k:
                    em.set(0xB2EA, struct.pack('<H', k['before']))
                    em.call(0x5C495, k['before'])
                    em.set(0xB2EA, struct.pack('<H', spell))
                if spell == 102:  # the class pass teaches by the table's own classes; no casting level is asked
                    for i in em.reversed:
                        em.set(0x27E9 + 22 * i, struct.pack('<H', 0xFF))
                em.call(0x5C495 if spell else 0x5A2EC, *([spell] if spell else []))
                k['result'] = em.result(k)
            elif kind == 'can':
                k['fight'] = bool(n % 2)
                em.set(0xAE57, struct.pack('<H', 5 if k['fight'] else 4))
                k['scroll'] = n // 2 % 2
                for i in em.reversed:
                    em.set(0x27E9 + 22 * i, struct.pack('<H', 0xFF))
                k['result'] = em.call(0x5A311, 0, p >> 4, spell, k['scroll']) & 0xFF
            else:
                at, args = {'level': (0x0B4E0, [spell, n % 2]), 'range': (0x5B214, [spell]), 'duration': (0x5B2FB, [spell])}[kind]
                v = em.call(at, *args)
                k['result'] = [v & (0xFFFF if kind == 'duration' else 0xFF), em.seed]
        except Exception as x:  # the case is reported, not dropped
            k['result'] = {'error': str(x)}
        k['n'] = n
        out.append(k)
    return out


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument('flat')
    a.add_argument('out')
    a.add_argument('--cases', type=int, default=24)
    a.add_argument('--spell', type=int)
    a.add_argument('--jobs', type=int, default=4)
    o = a.parse_args()
    ids = [i for i in range(1, 141) if i not in UNUSED] if o.spell is None else [o.spell]
    todo = [('routine', i, n) for i in ids + ([0] if o.spell is None else []) for n in range(o.cases * (2 if i in (84, 92) else 1))]
    todo += [('cast', i, n) for i in ids for n in range(4)]
    todo += [(kind, i, n) for kind in ('level', 'can', 'range', 'duration') for i in ids for n in range(8)]
    with multiprocessing.Pool(o.jobs) as pool:
        cases = [k for part in pool.imap(shard, [(o.flat, todo[i::o.jobs * 4]) for i in range(o.jobs * 4)]) for k in part]
    cases.sort(key=lambda k: (k['kind'], k['spell'], k['n']))
    em = Machine(o.flat)
    table = em.rb(em.ds(0x27E9), 22 * 141).hex()
    bad = [k for k in cases if isinstance(k['result'], dict) and 'error' in k['result']]
    print('%d cases, %d failed' % (len(cases), len(bad)), *sorted({'%s %d: %s' % (k['kind'], k['spell'], k['result']['error']) for k in bad})[:20], sep='\n')
    with gzip.GzipFile(o.out, 'wb', mtime=0) as f:
        f.write(json.dumps({'table': table, 'cases': cases}, separators=(',', ':')).encode())


if __name__ == '__main__':
    main()
