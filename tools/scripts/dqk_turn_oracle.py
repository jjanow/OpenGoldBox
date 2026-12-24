#!/usr/bin/env python3
"""The Dark Queen of Krynn v1.1: the player's turn, his aim and the round loop, run by the program itself (unicorn) on made-up
creatures, for GoldBox.Core's DqkFightProgramTests (docs/re/dqk-routine-ledger.md "Combat").

Usage: python3 -P -E dqk_turn_oracle.py FLAT.EXE GAMEDIR OUT.json.gz [COUNT] [--jobs N]

The scene is dqk_fight_oracle.py's (its Program); here every creature may also carry a weapon, arrows and bolts, and the dead may lie
as bodies or statues. Kinds, by file offset of DQK.EXE: arms 0x2488F, 0x248CE and 0x24C93; menu 0x22CCF (with 0x230D7, 0x23B91);
one 0x22B8B; loop 0x2299D (with 0x2336C, 0x27751, 0x22847); ally 0x2784F; bump 0x239A3; move 0x23499; cast 0x272A3; aim 0x2853D
(with 0x278C0, 0x27AA6, 0x27BFC, 0x281C5, 0x28426); sweep 0x2A044; near 0x2A215; worthy 0x294E9; ray 0x29C92; gods 0x28D4B
(alone, or by key 0xD7 through the computer's 0x2EE60; the third start word is one of the case's, the word itself set up by 0x37CA0).
The player's keys are drawn from the words the program offers and kept with the case. Trapped: what dqk_fight_oracle.py traps, the
menus, the questions, and per kind the routines named in ON (each logged). The output holds made-up creatures and the game's answers,
nothing from its files. About a minute.
"""
import gzip
import json
import multiprocessing
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dqk_fight_oracle as F  # noqa: E402
from unicorn import UC_HOOK_CODE  # noqa: E402
from unicorn.x86_const import UC_X86_REG_AX, UC_X86_REG_CS, UC_X86_REG_IP, UC_X86_REG_SP  # noqa: E402

KINDS = ['arms', 'menu', 'one', 'loop', 'ally', 'bump', 'move', 'cast', 'aim', 'sweep', 'near', 'worthy', 'ray', 'gods']
STACK, DS = F.STACK, F.DS
# the fight oracle's silent ones the switch needs: the text copy and 'is a key down' (0 to every kind that doesn't name them)
SILENT = {0x056D4, 0x107EB}
F.QUIET = [a for a in F.QUIET if a not in SILENT]
RACE_KENDER = 5
# drawing and waits the player's side adds
QUIET = [0x0A43F, 0x1321A, 0x2A404, 0x12E60, 0x0E554, 0x0E587, 0x0F5CE, 0x23CAF, 0x275E8, 0x1F5EA, 0x12D5D, 0x23BD5, 0x18B6E, 0x1642C,
         0x24864]
MORE = {'menu': 2, 'move': 3, 'aim': 3, 'sweep': 2, 'bump': 2}  # times COUNT
DIRS = [0x88, 0x81, 0x82, 0x83, 0x84, 0x85, 0x86, 0x87]  # the cursor keys, by direction
WEAPONS = [0x43, 0x43, 0x43, 3, 4, 5, 5, 6, 7, 0x16, 0x1A, 0x1B, 0x1C, 0x1D, 0x38, 0x58, 0x3F, 1, 2, 8, 0x11]


class Turns(F.Program):
    def __init__(self, path, folder):
        super().__init__(path, folder)
        # their unit's segment: dqk_fight_oracle's search does not know 0x23499's short jump (its key table is at CS:11B5)
        self.segments.update({F.linear(at): 0x4100 for at in (0x2336C, 0x23499, 0x239A3)})
        self.on = {}
        spots = {0x0F745, 0x0FFD9, 0x0FA12, 0x0E5D4, 0x2853D, 0x5DAF1, 0x5D6BC, 0x272A3, 0x25E77, 0x2DE10, 0x23A6C, 0x23499, 0x28D4B,
                 0x5B73B, 0x230D7, 0x22CCF, 0x22B8B, 0x24D64, 0x2DAC7, 0x29B32, 0x061AD, 0x09507, 0x07F9B, 0x2252F, 0x22401, 0x5C360,
                 0x12DA8} | SILENT
        for at in QUIET:
            self.uc.hook_add(UC_HOOK_CODE, self.hook, lambda *_: 0, F.linear(at), F.linear(at))
        for at in spots:
            self.uc.hook_add(UC_HOOK_CODE, self.maybe, at, F.linear(at), F.linear(at))

    def maybe(self, uc, _a, _s, at):
        """A routine trapped only by the kinds that name it; a trap answering None lets it run."""
        if at not in self.on and at not in SILENT:
            return
        sp = STACK * 16 + uc.reg_read(UC_X86_REG_SP)
        ip, cs, *args = struct.unpack('<12H', uc.mem_read(sp, 24))
        ax = self.on.get(at, lambda *_: 0)(*args)
        if ax is None:
            return
        uc.reg_write(UC_X86_REG_AX, ax & 0xFFFF)
        uc.reg_write(UC_X86_REG_SP, uc.reg_read(UC_X86_REG_SP) + 4)
        uc.reg_write(UC_X86_REG_CS, cs)
        uc.reg_write(UC_X86_REG_IP, ip)

    # 0x07202, 0x0A7C2 and 0x0B11C are QUIET's: what they are asked is logged by the kinds that want it
    def hook(self, uc, a, s, f):
        if self.spy:
            at = self.spy.get(a)
            if at:
                sp = STACK * 16 + uc.reg_read(UC_X86_REG_SP)
                at(*struct.unpack('<7H', uc.mem_read(sp + 4, 14)))
        super().hook(uc, a, s, f)

    spy = {}

    def who(self, off, seg):
        at = seg * 16 + off
        return self.recs.index(at) if at in self.recs else -1

    def done(self, off, seg, v):
        self.uc.mem_write(seg * 16 + off, bytes([v]))

    # ---- the scene ----
    def scene(self, rng, kind):
        c = self.build(rng, 'act')
        c['kind'] = kind
        self.on, self.spy, self.bodies = {}, {}, []
        c['items'] = [self.arm(rng, i) for i in range(len(self.recs))]
        if kind in ('aim', 'bump', 'move'):
            self.lay(c, rng)
        self.aimed(c, rng, self.recs[0])
        self.lure(c, rng)
        self.call(0x244F0)
        return c

    def arm(self, rng, i):
        """A weapon in hand, arrows and bolts; the readied pointers as the recalculation 0x0A7C2 leaves them."""
        items, at = [], []
        kinds = []
        if rng.random() < 0.8:
            kinds.append(rng.choice(WEAPONS))
        if rng.random() < 0.5:
            kinds.append(0x1E)
        if rng.random() < 0.4:
            kinds.append(rng.choice([0x0C, 0x4A]))
        for t in kinds:
            b = bytearray(0x3D)
            b[0x28], b[0x32], b[0x2C] = t, 1, 10
            b[0x35] = rng.choice([0, 1, 2, 20])
            items.append(bytes(b).hex())
            at.append(self.take(0x3D))
            self.uc.mem_write(at[-1], bytes(b))
        rec = self.recs[i]
        for k, p in enumerate(at):
            self.wp(p, at[k + 1] if k + 1 < len(at) else 0)
            t = kinds[k]
            if self.types[16 * t] == 0 and t not in (0x1E, 0x0C, 0x4A):
                self.wp(rec + F.WEAPON, p)
            if t == 0x1E:
                self.wp(rec + 0x38, p)
            if t in (0x0C, 0x4A):
                self.wp(rec + 0x3C, p)
        self.wp(rec + F.ITEMS, at[0] if at else 0)
        return items

    def lay(self, c, rng):
        """The dead lie where they fell, as a body (0x1F) or a statue (0x1E)."""
        c['bodies'] = []
        for i, p in enumerate(self.recs):
            if self.r(p + 0x18B)[0] or rng.random() < 0.3:
                continue
            tile, (x, y) = rng.choice([0x1F, 0x1E]), c['places'][i]
            k = len(c['bodies']) + 1
            at = DS * 16 + 0xC526 + 9 * k
            self.wp(at, p)
            self.uc.mem_write(at + 4, struct.pack('<2HB', x, y, 0x17))
            self.uc.mem_write(self.arena + 9 + y * 50 + x, bytes([tile]))
            c['bodies'].append([i, x, y])
            c['cells'].append([y * 50 + x, tile])
        self.wb(0xC5D3, len(c['bodies']))
        self.call(0x2A650)

    def state(self):
        """What a turn leaves: the creatures, their fight records, squares, aims and belongings."""
        out = []
        for i, p in enumerate(self.recs):
            d, s = self.r(self.combs[i], 0x18), self.r(DS * 16 + 0xC3F1 + 6 * (i + 1), 6)
            things, q = [], self.lfar(p + F.ITEMS)
            while q:
                things += [self.r(q + 0x28)[0], self.r(q + 0x35)[0]]
                q = self.lfar(q)
            out.append([self.r(p + 0x64)[0], self.r(p + 0x66)[0], self.r(p + 0x18B)[0], self.r(p + 0x18C)[0], self.r(p + 0x198)[0],
                        *self.r(p + 0x190, 2), d[0], d[3], d[7], d[8], d[9], d[0xA], d[0x10], d[0x13], s[0], s[2], s[5], self.target(p), things])
        return out

    def order(self, c, rng):
        """The turn order, the creature whose turn it is somewhere in it."""
        n = len(self.recs)
        c['order'] = rng.sample(range(n), n)
        self.uc.mem_write(DS * 16 + 0xBD99, bytes(0x4A * 4))
        for k, i in enumerate(c['order']):
            self.wfar(0xBD99 + 4 * (k + 1), self.recs[i])
        c['slot'] = c['order'].index(0) + 1
        self.wb(0xBD2D, c['slot'])

    def order_now(self):
        out = [self.far(0xBD99 + 4 * k) for k in range(1, len(self.recs) + 2)]
        return [self.recs.index(p) if p in self.recs else -1 for p in out], self.b(0xBD2D)

    def offered(self):
        out = []
        for k in range(16):
            v = self.b(0xAF15 + 2 * k)
            if v == 0xFF:
                break
            out.append(v)
        return out

    def key(self, k, extended):
        self.wb(0xC2F5, int(extended))
        return k

    def ask(self, c, rng):
        def f(*_):
            v = rng.choice([0, 1])
            c.setdefault('answers', []).append(v)
            return v
        self.on[0x0E5D4] = f

    # ---- the kinds ----
    def do_arms(self, c, rng, me, last):
        c['out'] = []
        for p in self.recs:
            at = self.take(16)
            found = self.call(0x24C93, p, at) & 255
            q, n, k = self.lfar(p + F.ITEMS), -1, 0
            while q:
                if q == self.lfar(at) and not self.r(self.world + 0x3C)[0]:
                    n = k
                q, k = self.lfar(q), k + 1
            armed = self.lfar(p + F.WEAPON) != 0
            c['out'].append([self.call(0x2488F, p) & 255, self.call(0x248CE, p) & 255 if armed else 0, found, n])

    def do_menu(self, c, rng, me, last):
        self.order(c, rng)
        self.uc.mem_write(self.combs[0], bytes([rng.choice([0, 0, 0, 0, 0, 5, 0x57])]))
        self.uc.mem_write(me + 0x18B, bytes([rng.choice([1] * 9 + [0])]))
        self.uc.mem_write(me + 0x58, struct.pack('<H', rng.choice([1, 2, RACE_KENDER, RACE_KENDER])))
        self.uc.mem_write(me + 0xC9, bytes([rng.choice([0, 1, 7])]))
        self.uc.mem_write(me + 0xA5, bytes([rng.choice([0, 0, 9])]))
        self.uc.mem_write(me + 0xA8, bytes([rng.choice([0, 1, 2, 3, 9])]))
        self.uc.mem_write(self.combs[0] + 0x12, bytes([rng.choice([0, 1, 2])]))
        self.uc.mem_write(self.world + 2, bytes([rng.choice([0, 0, 0, 1])]))
        c['me'] = {'spell': self.r(self.combs[0])[0], 'play': self.r(me + 0x18B)[0], 'race': self.r(me + 0x58)[0], 'items': self.r(me + 0xC9)[0],
                   'cleric': self.r(me + 0xA5)[0], 'paladin': self.r(me + 0xA8)[0], 'turned': self.r(self.combs[0] + 0x12)[0],
                   'noCast': self.r(self.world + 2)[0]}
        c['undead'], c['quickMagic'] = rng.choice([0, 1, 2, 3]), rng.choice([0, 1])
        self.wb(0xC2ED, c['undead'])
        self.wb(0xB1CB, c['quickMagic'])
        if rng.random() < 0.7:
            self.wfar(0xB45B, 0)
            c['lure'] = -1
        log, c['keys'], c['dones'], left = [], [], [], rng.randint(1, 6)
        fresh = [False]

        def done(name, at):
            def f(*a):
                v = rng.choice([0, 0, 1])
                c['dones'].append(v)
                self.done(a[at], a[at + 1], v)
                log.append(name)
                return 0
            return f

        def plain(name, v=0):
            def f(*_):
                log.append(name)
                return v() if callable(v) else v
            return f

        def gods():
            c['gods'] = c.get('gods', []) + [rng.choice([0, 1])]
            return c['gods'][-1]

        def pick(*_):
            words = self.offered()
            log.append(['words', *words] if fresh[0] else 'again')
            fresh[0] = False
            if len(c['keys']) >= left:
                k = (12, 0)
            elif rng.random() < 0.6:
                k = (rng.choice(words), 0)
            else:
                k = (rng.choice([0xC0, 0xCC, 0xD0, 0xD7, 0xD7, 0xCC, 0x3B, *DIRS]), 1)
            c['keys'].append(k)
            return self.key(*k)

        def lines(*_):
            fresh[0] = True

        self.on = {0x230D7: lines, 0x0F745: pick, 0x2853D: done('aim', 6), 0x5DAF1: done('use', 0), 0x5D6BC: done('view', 0),
                   0x272A3: done('cast', 2), 0x23499: done('move', 3), 0x25E77: plain('turn'), 0x2DE10: plain('ai'), 0x23A6C: plain('speed'),
                   0x28D4B: plain('gods', gods), 0x5B73B: lambda s, *_: log.append(['now', s & 255]) or 0}
        self.call(0x22CCF, me)
        c['log'], c['out'] = log, self.state()
        c['after'] = [*self.order_now(), self.b(0xB1CB), self.who(self.w(0xB45B), self.w(0xB45D)), [self.effects(p) for p in self.recs]]

    def do_one(self, c, rng, me, last):
        log = []
        self.uc.mem_write(self.combs[0] + 3, struct.pack('<h', rng.choice([-3, 0, 1, 9, 0x13, 0x14, 0x14])))
        self.uc.mem_write(self.combs[0], bytes([rng.choice([0, 0, 5])]))
        self.uc.mem_write(me + 0x18C, bytes([rng.choice([0, 1])]))
        c['me'] = [struct.unpack('<h', self.r(self.combs[0] + 3, 2))[0], self.r(self.combs[0])[0], self.r(me + 0x18C)[0]]
        c['does'] = {str(k): [rng.choice([-1, -1, 0, 7]), rng.choice([-1, -1, -1, 0, 3])] for k in (7, 0x0F, 0x15)}

        def trigger(cls, off, seg, *_):
            o, s = struct.unpack('<2H', self.uc.mem_read(seg * 16 + off, 4))
            log.append(['class', cls & 255, self.who(o, s)])
            init, spell = c['does'].get(str(cls & 255), (-1, -1))
            if init >= 0:
                self.uc.mem_write(self.combs[0] + 3, struct.pack('<h', init))
            if spell >= 0:
                self.uc.mem_write(self.combs[0], bytes([spell]))

        def acts(name):
            def f(*a):
                log.append([name, self.who(a[0], a[1]), self.who(self.w(0xAD67), self.w(0xAD69)), self.r(self.combs[0] + 3)[0]])
                self.uc.mem_write(self.combs[0] + 3, b'\0\0')
                return 0
            return f
        self.spy = {F.linear(0x07202): trigger, F.linear(0x0A7C2): lambda *_: log.append(['recalculated'])}
        self.on = {0x22CCF: acts('player'), 0x2DE10: acts('computer')}
        self.call(0x22B8B, me)
        c['log'], c['out'] = log, list(self.r(self.combs[0], 0x18))[:0x14]

    def do_loop(self, c, rng, me, last):
        log, turns = [], [0]
        for i, p in enumerate(self.recs):
            self.uc.mem_write(self.combs[i] + 3, struct.pack('<h', rng.randrange(0, 12)))
            self.uc.mem_write(self.combs[i] + 0xF, bytes([rng.choice([0, 3, 8, 9])]))
        c['inits'] = [[self.r(q + 3)[0], self.r(q + 0xF)[0]] for q in self.combs]
        c['round'], c['limit'] = rng.choice([0, 0, 3]), rng.choice([15, 15, 2, 4, 5])
        self.wb(0xAE4C, c['round'])
        self.wb(0xB45A, c['limit'])
        self.wb(0xBCE7, 0)
        self.wb(0xAE59, 0)
        c['does'], again = {}, [3]
        c['gone'] = [i for i in range(1, len(self.recs)) if rng.random() < 0.2]   # status 9: left out of the hit points
        for i in c['gone']:
            self.uc.mem_write(self.recs[i] + 0x64, b'\x09')
            self.uc.mem_write(self.recs[i] + 0x18B, b'\0')
        if rng.random() < 0.15:                      # a side already empty
            c['alone'] = 1
            for p in self.recs[1:]:
                self.uc.mem_write(p + 0x18B, b'\0')

        def trigger(cls, off, seg, *_):
            o, s = struct.unpack('<2H', self.uc.mem_read(seg * 16 + off, 4))
            log.append(['class', cls & 255, self.who(o, s)])

        def turn(off, seg, *_):
            who, n = self.who(off, seg), turns[0]
            turns[0] += 1
            log.append(['turn', who])
            r = rng.random()
            if n > 24:                               # somebody has to win
                for p in self.recs[1:]:
                    self.uc.mem_write(p + 0x18B, b'\0')
                c['does'][str(n)] = ['end']
            elif r < 0.2:
                k = rng.randrange(len(self.recs))
                self.uc.mem_write(self.recs[k] + 0x18B, b'\0')
                c['does'][str(n)] = ['down', k]
            elif r < 0.27 and again[0]:
                again[0] -= 1
                self.wb(0xBD2D, self.b(0xBD2D) - 1)
                c['does'][str(n)] = ['again']
            return 0

        def said(name, *keep):
            def f(*a):
                log.append([name, *(v & 255 for v in a[:len(keep)])] if keep else [name])
                return 0
            return f

        def start(off, seg, *_):
            log.append(['start', self.who(off, seg)])
            return 0

        def terrain(off, seg, a, b, *_):
            log.append(['terrain', self.who(off, seg), a & 255, b & 255])
            return 0
        self.spy = {F.linear(0x07202): trigger, F.linear(0x0B11C): said('line'), F.linear(0x097A8): said('blasts')}
        self.on = {0x29B32: said('leads'), 0x2DAC7: lambda *_: self.count() or 0, 0x24D64: start, 0x22B8B: turn, 0x061AD: said('clock', 1, 1),
                   0x09507: said('clouds', 0), 0x07F9B: terrain, 0x2252F: said('age'), 0x22401: said('clean')}
        self.ask(c, rng)
        self.call(0x2299D)
        c['log'] = log
        c['out'] = [self.b(0xAE4C), self.b(0xB7F2), self.b(0xB7F3), self.b(0xC6B8), self.r(self.world + 0x2E)[0],
                    [[self.r(p + 0x64)[0], self.r(q + 0xF)[0]] for p, q in zip(self.recs, self.combs)]]

    def count(self):
        n = [0, 0]
        for p in self.recs:
            if self.r(p + 0x18B)[0] and self.r(p + 0x64)[0] != 9:
                n[self.r(p + 0x66)[0]] += 1
        self.wb(0xB7F2, *n)

    def do_ally(self, c, rng, me, last):
        self.ask(c, rng)
        self.uc.mem_write(me + 0x18C, bytes([rng.choice([0, 0, 1])]))
        c['auto'], c['on'] = self.r(me + 0x18C)[0], rng.randrange(len(self.recs))
        c['out'] = [self.call(0x2784F, me, self.recs[c['on']]) & 255, self.r(self.world + 0x36)[0]]

    def beside(self, c, rng):
        """One of the others stands next to the first creature."""
        self.uc.mem_write(self.recs[0] + 0x18C, b'\0')
        for i in rng.sample(range(1, len(self.recs)), len(self.recs) - 1):
            if self.r(self.recs[i] + 0x18B)[0]:
                x, y = c['places'][0]
                for dx, dy in rng.sample([(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1)], 6):
                    p = [x + dx, y + dy]
                    if p not in [list(q) for q in c['places']] and self.r(self.arena + 9 + p[1] * 50 + p[0])[0] == 0x17:
                        c['places'][i] = p
                        self.wb(0xC3F1 + 6 * (i + 1), p[0], 0, p[1], 0)
                        self.call(0x2A650)
                        return i
        return None

    def do_bump(self, c, rng, me, last):
        self.ask(c, rng)
        c['on'] = self.beside(c, rng) or len(self.recs) - 1
        done = self.take(16)
        c['done0'] = 0
        self.call(0x239A3, me, self.recs[c['on']], done)
        c['out'] = [self.r(done)[0], self.state()]

    def do_move(self, c, rng, me, last):
        """Walks; one in five stands at the edge of the field."""
        self.ask(c, rng)
        by, goal = self.beside(c, rng) if rng.random() < 0.6 else None, None
        if by is not None:
            goal = (c['places'][by][0] - c['places'][0][0], c['places'][by][1] - c['places'][0][1])
        elif rng.random() < 0.5:
            goal = (-1, 0)
            p = [0, c['places'][0][1]]
            c['places'][0] = p
            self.wb(0xC3F1 + 6, p[0], 0, p[1], 0)
            for k in range(2):
                self.uc.mem_write(self.arena + 9 + p[1] * 50 + k, b'\x17')
            c['cells'] = [v for v in c['cells'] if v[0] not in (p[1] * 50, p[1] * 50 + 1)]
            self.call(0x2A650)
        self.uc.mem_write(me + 0x18C, b'\0')
        self.uc.mem_write(self.combs[0] + 7, bytes([rng.choice([0, 1, 2, 3, 6, 12, 24])]))
        c['moves'] = self.r(self.combs[0] + 7)[0]
        first, c['keys'], left = rng.randrange(8), [], rng.randint(1, 7)
        if goal and rng.random() < 0.7:
            first = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)].index(goal)
        way = [first, first, (first + 1) % 8, (first + 7) % 8, rng.randrange(8)]
        c['keys'].append(first)

        def pick(*_):
            r = rng.random()
            k = 'done' if len(c['keys']) >= left else 'undo' if r < 0.06 else 'escape' if r < 0.12 else rng.choice(way)
            c['keys'].append(k)
            return self.key(1, 0) if k == 'done' else self.key(0, 0) if k == 'undo' else self.key(0x1B, 1) if k == 'escape' else self.key(DIRS[k], 1)
        self.on[0x0F745] = pick
        self.wb(0xC2F5, 1)
        done = self.take(16)
        self.call(0x23499, me, DIRS[first], done)
        c['out'] = [self.r(done)[0], self.state()]

    def do_cast(self, c, rng, me, last):
        self.order(c, rng)
        c['flag'], log = rng.choice([0, 1]), []
        for i, q in enumerate(self.combs):
            self.uc.mem_write(q + 3, struct.pack('<h', rng.randrange(1, 9)))
        c['inits'] = [self.r(q + 3)[0] for q in self.combs]
        c['spell'], c['menu'] = rng.choice([0, 1]), rng.choice([0x4A, 9, 0x2F, 0x76, 0x73, 0x7C] if rng.random() < 0.3 else [0, *range(1, 139)])
        if c['spell']:
            c['spell'], c['menu'] = c['menu'], 0

        def now(spell, flag, one, off, seg, *_):
            log.append(['now', spell & 255, flag & 255, one & 255])
            return 0
        self.spy = {F.linear(0x0B11C): lambda *_: log.append(['line']), F.linear(0x0B14E): lambda *_: log.append(['begins'])}
        self.on = {0x5C360: lambda *_: log.append(['menu']) or c['menu'], 0x5B73B: now}
        done = self.take(16)
        self.call(0x272A3, c['spell'], c['flag'], done)
        c['log'] = log
        c['out'] = [self.r(done)[0], *self.order_now(), [[self.r(q)[0], self.r(q + 3)[0]] for q in self.combs]]

    def do_aim(self, c, rng, me, last):
        self.ask(c, rng)
        if rng.random() < 0.5:
            self.beside(c, rng)
        attack = rng.choice([1, 1, 0])
        self.uc.mem_write(me + 0x18C, bytes([rng.choice([0, 0, 0, 1])]))
        c['auto'] = self.r(me + 0x18C)[0]
        c['args'] = [0xFF, 1, 0, 1] if attack else [rng.choice([1, 3, 8, 20]), 0, *rng.choice([(0, 1), (1, 1), (1, 0)])]
        log, c['keys'], left = [], [], rng.randint(1, 9)
        x, y = c['places'][0]
        # the walk goes towards somebody, more often than not
        gx, gy = c['places'][rng.randrange(1, len(self.recs))]
        cursor = [x, y]

        def menu(*_):
            words = self.offered()
            log.append(['aim', *words])
            r = rng.random()
            if len(c['keys']) >= left:
                k = 3 if 3 in words else 5
            elif r < 0.12:
                k = 'escape' if r < 0.02 else rng.randrange(8) + 100
            else:
                k = rng.choice([w for w in words if w != 5] + [2])
            c['keys'].append(k)
            return self.key(0x1B, 1) if k == 'escape' else self.key(DIRS[k - 100], 1) if isinstance(k, int) and k >= 100 else self.key(k, 0)

        def walk(*_):
            words = self.offered()
            log.append(['walk', *words])
            cx, cy = self.w(0xA943) & 255, self.w(0xA945) & 255
            toward = {(0, -1): 0, (1, -1): 1, (1, 0): 2, (1, 1): 3, (0, 1): 4, (-1, 1): 5, (-1, 0): 6, (-1, -1): 7}.get(
                ((gx > cx) - (gx < cx), (gy > cy) - (gy < cy)), 8)
            r = rng.random()
            if len(c['keys']) >= left + 12:
                k = 2
            elif toward == 8 or r < 0.06:
                k = 0 if 0 in words else 2
            elif r < 0.1:
                k = 'escape'
            elif r < 0.14:
                k = 1
            else:
                k = 100 + (toward if r < 0.9 else rng.randrange(8))
            c['keys'].append(k)
            return self.key(0x1B, 1) if k == 'escape' else self.key(DIRS[k - 100], 1) if isinstance(k, int) and k >= 100 else self.key(k, 0)
        self.on[0x0FFD9], self.on[0x0FA12] = menu, walk
        done, result = self.take(16), self.take(16)
        self.call(0x2853D, me, *c['args'], done, result)
        ok = self.r(done)[0]
        o, s, rx, ry = struct.unpack('<4H', self.r(result, 8))
        c['log'], c['end'] = log, self.seed
        c['out'] = [ok, [self.who(o, s), rx, ry] if ok and not attack else [], self.state()]

    def do_sweep(self, c, rng, me, last):
        """Weak enemies all round; combat byte 6 is set here, the program itself never writes it."""
        x, y = c['places'][0]
        ring = rng.sample([(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)], 8)
        c['weak'] = []
        for i, p in enumerate(self.recs):
            if i:
                q = [x + ring[i - 1][0], y + ring[i - 1][1]]
                c['places'][i] = q
                self.wb(0xC3F1 + 6 * (i + 1), q[0], 0, q[1], 0)
                self.uc.mem_write(p + 0x91, bytes([rng.choice([0, 0, 0, 0, 2])]))
                self.uc.mem_write(p + 0x66, bytes([rng.choice([0, 1, 1, 1, 1])]))
            self.uc.mem_write(self.arena + 9 + c['places'][i][1] * 50 + c['places'][i][0], b'\x17')
            c['weak'].append([self.r(p + 0x91)[0], self.r(p + 0x66)[0]])
        near = {(y + dy) * 50 + x + dx for dx in (-1, 0, 1) for dy in (-1, 0, 1)}
        for k in near:
            self.uc.mem_write(self.arena + 9 + k, b'\x17')
        c['cells'] = [v for v in c['cells'] if v[0] not in near]
        self.call(0x2A650)
        c['budget'], c['attacks'] = rng.choice([0, 1, 2, 3, 5, 9]), rng.choice([0, 1, 1, 2])
        self.uc.mem_write(self.combs[0] + 6, bytes([c['budget']]))
        self.uc.mem_write(me + 0x190, bytes([c['attacks']]))
        c['on'] = rng.randrange(1, len(self.recs))
        c['out'] = [self.call(0x2A044, me, self.recs[c['on']]) & 255, self.state()]

    def do_near(self, c, rng, me, last):
        c['reach'] = rng.choice([1, 2, 5, 0xFF])
        n = self.call(0x2A215, me, c['reach']) & 255
        c['out'] = [self.b(0xBCE8 + k) - 1 for k in range(n)]

    def do_worthy(self, c, rng, me, last):
        c['spell'] = rng.randrange(1, 139)
        c['out'] = self.call(0x294E9, me, c['spell']) & 255

    def do_ray(self, c, rng, me, last):
        c['fresh'] = rng.choice([0, 1])
        reach, blocked = self.take(16), self.take(16)
        self.uc.mem_write(reach, struct.pack('<H', 0xFFFF))
        self.call(0x29C92, c['fresh'], reach, me, blocked)
        c['out'] = [self.r(blocked)[0], self.target(me)]

    def do_gods(self, c, rng, me, last):
        """The switch: 'word' says how the third start word stands to the program's own (none: fewer words given)."""
        self.on = {0x056D4: lambda *_: None}
        self.call(0x37CA0)
        own = bytes(self.r(DS * 16 + 0xAE28, 32)).split(b'\0')[0]
        assert own, 'no word'
        c['word'] = rng.choice(['same', 'same', 'lower', 'upper', 'longer', 'shorter', 'none'])
        third = {'lower': own.lower(), 'upper': own.upper(), 'longer': own + b'x', 'shorter': own[:-1]}.get(c['word'], own)
        words = [b'DQK', b'a', b'b', third][:3 if c['word'] == 'none' else 4]
        table = self.take(16)
        for k, w in enumerate(words):
            at = self.take(32)
            self.uc.mem_write(at, w + b'\0')
            self.wp(table + 4 * k, at)
        self.wfar(0xA7C0, table)
        self.uc.mem_write(DS * 16 + 0xA7BA, struct.pack('<H', len(words)))
        for i, q in enumerate(self.combs):
            self.uc.mem_write(q + 3, struct.pack('<h', rng.randrange(1, 9)))
        c['inits'] = [self.r(q + 3)[0] for q in self.combs]
        log = []
        self.spy = {F.linear(0x0B11C): lambda *_: log.append('line')}
        c['computer'] = rng.choice([0, 1])
        self.on = {0x056D4: lambda *_: None, 0x107EB: lambda *_: 1, 0x12DA8: lambda *_: 0xD7}
        c['answer'] = self.call(0x2EE60 if c['computer'] else 0x28D4B, *([me] if c['computer'] else [])) & 255
        c['log'], c['out'] = log, self.state()

    def run(self, rng, kind):
        c = self.scene(rng, kind)
        getattr(self, 'do_' + kind)(c, rng, self.recs[0], self.recs[-1])
        c['end'] = self.seed
        return c


def shard(job):
    path, folder, kinds, count = job
    p, out = Turns(path, folder), []
    for kind in kinds:
        bad = 0
        for i in range(count * MORE.get(kind, 1)):
            try:
                out.append(p.run(random.Random('turn %s %d' % (kind, i)), kind))
            except Exception as e:  # noqa: BLE001
                bad += 1
                if bad < 3:
                    print(kind, i, repr(e)[:200], flush=True)
        if bad:
            print(kind, bad, 'cases failed', flush=True)
    return out


def main(argv):
    n = 3
    if '--jobs' in argv:
        k = argv.index('--jobs')
        n = int(argv[k + 1])
        argv = argv[:k] + argv[k + 2:]
    kinds = KINDS
    if len(argv) > 4:
        kinds = argv[4].split(',')
    count = int(argv[3]) if len(argv) > 3 else 150
    jobs = [(argv[0], argv[1], kinds[k::n], count) for k in range(n) if kinds[k::n]]
    with multiprocessing.Pool(len(jobs)) as pool:
        cases = [c for part in pool.map(shard, jobs) for c in part]
    with gzip.GzipFile(argv[2], 'w', mtime=0) as f:
        f.write(json.dumps({'program': 'dqk 1.1', 'cases': cases}, separators=(',', ':')).encode())
    print({k: sum(c['kind'] == k for c in cases) for k in kinds})


if __name__ == '__main__':
    main(sys.argv[1:])
