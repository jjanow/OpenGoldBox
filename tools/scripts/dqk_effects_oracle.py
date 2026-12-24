#!/usr/bin/env python3
"""Dark Queen's effect handlers under emulation: every routine of the handler table (ids 1 to 215) on made-up creatures, for DqkEffectHandlerTests.

    python3 tools/scripts/dqk_effects_oracle.py FLAT.EXE OUT.json.gz [--cases N] [--jobs N] [--ids 1,2,...]

The handlers' unit (0x4DE90 to 0x54DD0) runs as it is; every routine it calls outside is answered at random and logged with its arguments (the names below;
drawing, sound and delays are answered but not logged). Kept are the cases that reach new code, then others up to N an id. A case: the cells (hers,
by data segment address), five creatures (record bytes, combat record in Pools' form, items in Pools' form), the log, and what changed. Ids 91, 117
and 124 are spells and rays of other units. The texts named by the C# side are in "strings".
"""
import argparse
import gzip
import json
import multiprocessing
import os
import random
import re
import struct
import sys

from unicorn import UC_HOOK_BLOCK, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_AX, UC_X86_REG_CS, UC_X86_REG_DX, UC_X86_REG_IP, UC_X86_REG_SP

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from dqk_emu import DS, STACK, Dqk, lin  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
UNIT, UNIT_END, SECOND_SEG = lin(0x4DE90), lin(0x4DE90) + 0x6F40, 0x7592
REC, COMBAT, ITEM, NODE = 414, 0x20, 0x40, 0x10
ELSEWHERE = {91, 117, 124}
WORDS = {0xBEBD, 0xAE55}
CELLS = [0xB2E7, 0xB181, 0xBEBD, 0xB182, 0xB184, 0xAE55, 0xB7F4, 0xBEC5, 0xAE66, 0xAE4C, 0xBCDF, 0xB2EF, 0xB1C6, 0xAE61, 0xC2DE, 0xC280, 0xAE57, 0xB2EA,
         0xB7F2, 0xB7F3, 0xB7F5, 0xB7FB, 0xB257, 0xC6F2, 0xC6F3, 0xC2EB]
FIELDS = [0x58, 0x5C, 0x64, 0x66, 0x79, 0x7B, 0x7D, 0x7F, 0x81, 0x83, 0x87, 0x89, 0x90, 0x91, 0x92, 0x9B, 0xAA, 0xBE, 0xC7, 0xC8, 0xC9, 0x18B, 0x18C, 0x18D,
          0x18E, 0x18F, 0x190, 0x192, 0x194, 0x196, 0x198, 0x199, 0x19D]
NATIVE = {lin(a) for a in (0x05916, 0x05CD9, 0x12D45, 0x05BE2, 0x057AC, 0x056D4, 0x10883, 0x2488F)}  # the last: has a ranged weapon (reads the item's type)
PICK = 0xF0000  # where the pick pointer DS:C6ED leads
WINDOW = 0x0CD31  # text in a window: seven bytes and the text (called by 116 at 0x4FE8F)


def table():
    ids = {}
    for line in open(ROOT + '/docs/re/dqk-routine-ledger.md'):
        m = re.match(r'\| 0x([0-9A-F]{5}) \|[^|]*\|[^|]*\| ((?:effects? [0-9, ]+(?:and [0-9]+)?)) *\|', line)
        if m:
            for n in re.findall(r'\d+', m[2]):
                ids[int(n)] = int(m[1], 16)
    return ids


class Oracle(Dqk):
    def __init__(self, path):
        super().__init__(path)
        self.rnd, self.log, self.native, self.stray = random.Random(), [], None, None
        self.traps = {lin(0x107DD), lin(0x1068C), lin(0x10751), PICK}
        self.ds0 = self.rb(DS * 16, 0xED00)
        self.creatures = [self.alloc(REC + 16) for _ in range(5)]
        self.combat = [self.alloc(COMBAT) for _ in range(5)]
        self.pool = [self.alloc(ITEM) for _ in range(12)]
        self.nodes = [self.alloc(NODE) for _ in range(2)]
        self.types, self.map, self.globals = self.alloc(16 * 128), self.alloc(50 * 25 + 9), self.alloc(0x400)
        rnd = random.Random(7)
        self.type_bytes = bytes(rnd.choice([0, 1, 1, 2, 2, 2, 5, 128]) for _ in range(16 * 128))
        self.wb(self.types, self.type_bytes)
        spells = self.rb(self.ds(0x27E9), 0x16 * 141)  # a word of class and a byte of level each
        self.castable = [k for k in range(1, 0x7F) if struct.unpack_from('<H', spells, 0x16 * k)[0] <= 3 and 1 <= spells[0x16 * k + 2] <= 9]
        self.wb(PICK, b'\xcb')
        self.name = {}
        for k, c in enumerate(self.creatures):
            self.name[c] = 'c%d' % k
        for k, c in enumerate(self.pool):
            self.name[c] = 'i%d' % k
        self.name[self.nodes[0]], self.name[self.nodes[1]] = 'node', 'found'
        self.seen = set()
        self.uc.hook_add(UC_HOOK_BLOCK, self._inside, None, UNIT, UNIT_END - 1)
        self.uc.hook_add(UC_HOOK_CODE, self._outside, None, 0, UNIT - 1)
        self.uc.hook_add(UC_HOOK_CODE, self._outside, None, UNIT_END, STACK * 16 - 1)  # the overlays lie above DS; an end below the start would mean every address
        self.answers()

    def _outside(self, uc, a, _s, _u):
        """Code outside the unit: a trap, one of the runtime's routines (let through until it returns), or a call nobody has named."""
        if a in self.traps:
            return
        if self.img[a] == 0xEA:  # the overlay manager's far jump to the routine: judged where it lands
            return
        if self.native is not None:
            if a == self.native:
                self.native = None
            return
        if a in NATIVE:
            sp = STACK * 16 + uc.reg_read(UC_X86_REG_SP)
            ip, cs = struct.unpack('<2H', uc.mem_read(sp, 4))
            back = cs * 16 + ip
            self.native = back if not UNIT <= back < UNIT_END else -1
            return
        self.stray = self.stray or '%05X' % a
        uc.emu_stop()

    def _inside(self, _uc, a, _s, _u):
        """A block of the unit: note it; a runtime routine let through has returned."""
        self.seen.add(a)
        self.native = None

    # ---- arguments
    def who(self, k):
        p = self.farg(k)
        return self.name.get(p, 'nil' if p == 0 else 'p%05X' % p)

    def text(self, k):
        p = self.farg(k)
        return self.rb(p, 80).split(b'\0')[0].decode('latin1')

    def b(self, k):
        return self.arg(k) & 0xFF

    def add(self, *entry):
        self.log.append(list(entry))

    def on(self, at, f):
        self.traps.add(lin(at))
        self.trap(at, f)

    def roll(self, count, sides):
        r = self.rnd.random()
        lo, hi = count, count * sides
        if sides == 100:
            return self.rnd.randint(1, 100)
        return (lo if r < .15 else hi if r < .3 else self.rnd.randint(lo, hi)) & 0xFF

    def random(self, n):
        v = self.rnd.randrange(n) if n else 0
        self.add('random', n, v)
        return v

    def answers(self):
        r = lambda: self.rnd  # noqa: E731

        def logged(name, spec, answer=lambda: 0):
            def f(_):
                args, k = [], 0
                for s in spec:
                    if s == 'c':
                        args.append(self.who(k)); k += 2
                    elif s == 's':
                        args.append(self.text(k)); k += 2
                    elif s == 'w':
                        args.append(self.arg(k)); k += 1
                    elif s == '-':
                        k += 1
                    else:
                        args.append(self.b(k)); k += 1
                v = answer()
                self.add(name, *args, v)
                return v if isinstance(v, int) else 0
            return f
        bit = lambda p=.5: lambda: int(self.rnd.random() < p)  # noqa: E731
        for at, name, spec, answer in (
                (0x0B14E, 'message', 'csbb', lambda: 0), (0x06DC4, 'line', 'cbs', lambda: 0), (0x06E6D, 'remove', 'cbc', lambda: 0),
                (0x086B2, 'add', 'cbwbb', lambda: 0), (0x0921C, 'give', 'cbwbbbbs', lambda: 0), (0x08576, 'save', 'cbb', bit()),
                (0x246F6, 'distance', 'cc', lambda: self.rnd.choice([0, 1, 1, 1, 2, 3, 9])), (0x24301, 'effect', 'cbs', lambda: 0),
                (0x0B45A, 'healed', 'c', lambda: 0), (0x092E7, 'heal', 'cbb', bit()), (0x093B1, 'stand', 'cbs', bit(.7)),
                (0x0A7C2, 'recalc', 'c', lambda: 0), (0x5E515, 'ready', 'c', lambda: 0), (0x0AF26, 'forget', 'cb', lambda: 0),
                (0x244F0, 'teams', '', lambda: 0), (0x247E1, 'end', 'c', lambda: 0), (0x2B075, 'leave', 'c', lambda: 0),
                (0x5A2EC, 'blasts', '', lambda: 0), (0x0A63F, 'movement', 'c', lambda: self.rnd.randrange(30)),
                (0x0ADD9, 'strength', 'c', lambda: self.rnd.choice([0, 1, 3, 7, 0xFF])), (0x0AD48, 'hit', 'c', lambda: self.rnd.choice([0, 1, 3, 0xFE])),
                (0x0AC2D, 'missile', 'c', lambda: self.rnd.choice([0, 1, 3, 0xFE])), (0x0BE14, 'level', 'cb', lambda: self.rnd.randrange(12)),
                (0x53775, 'call', 'bccb', lambda: 0), (0x603BE, 'lost', 'cbbb', lambda: 0), (0x624E1, 'class', 'c', lambda: 0),
                (0x50A0E, 'acid', 'wwc', lambda: 0), (0x0A43F, 'panel', 'c', lambda: 0), (0x30F35, 'status', 'cb', lambda: 0)):
            self.on(at, logged(name, spec, answer))

        def dice(count_cell):
            def f(_):
                n, s = self.b(0), self.b(1)
                v = self.roll(n, s)
                if count_cell:
                    self.set(0xB7F4, bytes([n]))
                self.add('dice2' if count_cell else 'dice', n, s, v)
                return v
            return f
        self.on(0x08658, dice(False))
        self.on(0x0868E, dice(True))

        def damage(_):
            c = self.farg(0)
            hp, down, taken = r().choice([0, 1, 10]), r().random() < .3, r().choice([0, 5])
            status = r().choice([3, 4, 5, 6]) if down else 0
            self.set(0xAE55, struct.pack('<H', taken))
            self.wb(c + 0x198, [hp])
            self.wb(c + 0x18B, [0 if down else 1])
            self.wb(c + 0x64, [status])
            self.add('damage', self.who(0), self.arg(2), self.b(3), self.b(4), [taken, hp, 0 if down else 1, status])
        self.on(0x08F04, damage)

        def attack(_):
            t = self.farg(2)
            stands = int(r().random() < .5)
            self.wb(t + 0x18B, [stands])
            self.add('attack', self.who(0), self.who(2), stands)
        self.on(0x26636, attack)

        def has(_):
            v, param = int(r().random() < .3), r().choice([0, 2, 4])
            self.wb(self.nodes[1], [self.b(2), 0, 0, param, 0])
            self.wb(self.farg(3), self.ptr(self.nodes[1]) if v else bytes(4))
            self.add('has', self.who(0), self.b(2), v, param)
            return v
        self.on(0x0B314, has)

        def ammo(_):
            i = r().choice([None, None, 10, 11])
            if i is not None:
                self.wb(self.farg(2), self.ptr(self.pool[i]))
            self.add('ammo', self.who(0), 'nil' if i is None else 'i%d' % i)
            return int(i is not None)
        self.on(0x24C93, ammo)

        def xp(_):
            v = r().choice([0, 1500, 3000, 90000, 250000])
            self.uc.reg_write(UC_X86_REG_DX, v >> 16)
            self.add('xp', self.who(0), self.b(2), self.b(3), v)
            return v & 0xFFFF
        self.on(0x62B8C, xp)

        at = lambda k: self.creatures.index(self.farg(k))  # noqa: E731
        self.on(0x2AE0A, lambda _: self.square[at(0)][0])
        self.on(0x2AE39, lambda _: self.square[at(0)][1])
        self.on(0x2AE69, lambda _: 8 + at(0))
        self.on(0x244CD, lambda _: 0 if self.rb(self.farg(0) + 0x66, 1)[0] else 1)

        def index(_):
            self.add('index', self.who(0), at(0) + 1)
            return at(0) + 1
        self.on(0x2AE99, index)

        def near(_):
            c = self.square.index((self.b(0), self.b(1)))
            least = int(self.b(2) == 0xFF)  # the whole field: the callers read the second creature unasked
            found = [c] + r().sample([k for k in range(5) if k != c], r().randrange(least, 5))
            for k, o in enumerate(found):
                self.set(0xC2F3 + 3 * (k + 1), [o + 1, k, 0])
            self.set(0xC2DD, [len(found)])
            size = self.b(4)
            assert self.b(3) == 0xFF, 'near filter'
            self.add('near', 'c%d' % c, self.b(2), 0 if size == 8 + c else size, found)
        self.on(0x30177, near)

        def targets():
            found = r().sample(range(5), r().choice([0, 1, 1, 2, 3]))
            if r().random() < .6:  # the enemies only
                side = self.rb(self.creatures[0] + 0x66, 1)
                found = [k for k in found if self.rb(self.creatures[k] + 0x66, 1) != side]
            self.set(0xC5E3, b''.join(self.ptr(self.creatures[k]) for k in found) + bytes(4 * (6 - len(found))))
            self.set(0xC6F4, [len(found)])
            return found

        def pick(_uc, _a, _s, _u):
            chosen = targets()
            found = int(bool(chosen) and r().random() < .85)
            self.wb(self.farg(2), [found])
            self.set(0xBD2C, [44])
            self.set(0xBD49, [22])
            assert self.b(1) == 1
            self.add('pick', self.b(0), found, chosen)
        self.uc.hook_add(UC_HOOK_CODE, pick, None, PICK, PICK)

        def cone(_):
            c = self.square.index((self.b(0), self.b(1)))
            assert (self.b(2), self.b(3)) == (44, 22)
            self.add('cone', 'c%d' % c, self.b(4), self.b(5), targets())
        self.on(0x5BCDF, cone)

        def unlink(c, i):
            prev, p = c + 8, self.far(c + 8)
            while p and p != i:
                prev, p = p, self.far(p)  # an item's first four bytes lead to the next
            if p:
                self.wb(prev, self.rb(p, 4))
                self.wb(p, bytes(4))

        def remove(_):
            self.add('drop', self.who(0), self.who(2))
            unlink(self.farg(0), self.farg(2))
        self.on(0x0AFB2, remove)

        def give(_):
            c, i = self.farg(0), self.farg(2)
            b = self.rb(i, 0x39)
            self.add('take', self.who(0), [b[k] for k in ITEM_FIELDS])
            new = self.pool[9]
            self.wb(new, bytes(4) + b[4:])
            p, last = self.far(c + 8), c + 8
            while p:
                last, p = p, self.far(p)
            self.wb(last, self.ptr(new))
        self.on(0x0B08A, give)
        self.on(0x249BF, lambda _: self.add('burst', self.get(0xBD2C), self.get(0xBD49), self.b(0), self.b(1), self.b(2)))
        for quiet in (0x2B9FD, 0x2ACCB, 0x23CAF, 0x23C23, 0x0D369, 0x0B245):  # drawing, sound, waits; the last clears the text window
            self.on(quiet, lambda _: 0)

        def window(_):
            self.add('window', *[self.b(k) for k in range(7)], self.text(7))
        self.on(WINDOW, window)

    # ---- a case
    def run(self, id_, at, seed):
        rnd = self.rnd = random.Random('%d/%d' % (id_, seed))
        self.log, self.native, self.stray = [], None, None
        self.wb(DS * 16, self.ds0)
        pick = rnd.choice
        case = {'id': id_, 'removed': int(rnd.random() < .3), 'node': [id_, 0, 0, pick([0, 0, 1, 1, 2, 3, 4, 5, 32, 33, 64, 96, 128, 160, 255, rnd.randrange(256)]), 1]}
        cells = {0xB2E7: rnd.randrange(1, 21), 0xB181: pick([0, 11, 0x23, 0x34, 0x35, 0x37, 0x1B, 0x18, 0x0F, 0x3A, rnd.randrange(1, 216)]),
                 0xBEBD: pick([0, 1, 2, 4, 8, 9, 10, 12, 16, 32, 0x21, 3, 0x40, 0x80, 9]), 0xB182: rnd.randrange(2), 0xB184: int(rnd.random() < .2),
                 0xAE55: pick([0, 1, 3, 6, 9, 12, 15, 16, 30, 33, 100, 300]), 0xB7F4: pick([1, 2, 6]), 0xBEC5: rnd.randrange(1, 21), 0xAE66: 0,
                 0xAE4C: pick([0, 1, 5, 6, 12]), 0xBCDF: pick([1, 2, 2, 2, 3]), 0xB2EF: rnd.randrange(8), 0xB1C6: rnd.randrange(30), 0xAE61: rnd.randrange(30),
                 0xC2DE: rnd.randrange(100), 0xC280: pick([0, 0, 1]), 0xAE57: pick([5, 5, 5, 5, 4]), 0xB2EA: pick([0, 0, 0, rnd.randrange(1, 127)]),
                 0xB7F2: pick([0, 3, 6]), 0xB7F3: pick([0, 3, 6]), 0xB7F5: rnd.randrange(2), 0xB7FB: int(rnd.random() < .2),
                 0xB257: int(rnd.random() < .1), 0xC6F2: int(rnd.random() < .1), 0xC6F3: int(rnd.random() < .1), 0xC2EB: rnd.randrange(2)}
        for k, v in cells.items():
            self.set(k, struct.pack('<H', v) if k in WORDS else [v])
        case['cells'] = [cells[k] for k in CELLS]
        x, y = pick([(20, 10), (20, 10), (0, 0), (45, 20)])
        self.square = [(x + k, y + k % 5) for k in range(5)] if x != 0 else [(k, k) for k in range(5)]
        self.wb(self.globals, bytes(0x400))
        case['moon'] = [pick([0, 1, 2, 3]) for _ in range(4)]
        self.wb(self.globals + 0x1F9, case['moon'])
        ground = bytes(pick([0, 1, 1, 1, 2, 9, 0x17]) for _ in range(50 * 25))
        self.wb(self.map + 9, ground)
        self.set(0xBEDB, self.ptr(self.map))
        self.set(0xB20F, self.ptr(self.globals))
        self.set(0xAE3E, self.ptr(self.types))
        self.set(0xC6ED, struct.pack('<2H', PICK & 15, PICK >> 4))
        cost = [self.get(0x6197 + 4 * t) for t in range(256)]
        case['square'] = list(self.square[0])
        case['floor'] = [dx * 10 + dy for dx in range(3) for dy in range(3)
                         if 0 <= self.square[0][0] + dx - 1 < 50 and 0 <= self.square[0][1] + dy - 1 < 25
                         and cost[ground[(self.square[0][1] + dy - 1) * 50 + self.square[0][0] + dx - 1]] == 1]
        before, creatures, free = [], [], list(range(9))
        rnd.shuffle(free)
        for i, p in enumerate(self.pool):
            weapon = [pick([1, 6, 0x23, 0x24, 0x26, 0x12, rnd.randrange(1, 100)]), pick([0, 6]), pick([0x79, 1]), pick([0, 0, 1, 2, 3, 0xFF]), 0, int(rnd.random() < .6),
                      int(rnd.random() < .2), pick([0, 0x17, 0x96, 26]), pick([0, 0x80])]
            b = bytearray(0x39)
            for k, v in zip(ITEM_FIELDS, weapon):
                b[k] = v
            self.wb(p, bytes(b) + bytes(ITEM - 0x39))
        for k, p in enumerate(self.creatures):
            f = {0x58: pick([0, 6, 7]), 0x5C: pick([0, 0, 1]), 0x64: pick([0, 0, 0, 1, 4, 5, 6]), 0x66: rnd.randrange(2), 0x79: pick([3, 4, 12, 18]), 0x7B: 12, 0x7D: 12,
                 0x7F: pick([3, 10, 18]), 0x81: 11, 0x83: pick([2, 3, 4, 5, 12]), 0x87: 40, 0x89: pick([0, 20, 60]), 0x90: 12, 0x91: pick([0, 1, 4, 6, 7, 12]),
                 0x92: pick([0, 3, 6]), 0x9B: pick([0, 0x32, 0xB3, 0xB2, 0x80]), 0xBE: pick([0, 40, 60]), 0xC7: pick([0, 8, 0x20]), 0xC8: pick([0, 1, 4, 0x80, 0x85]),
                 0xC9: pick([2, 15, 16]), 0x18B: pick([0, 1, 1, 1]), 0x18C: rnd.randrange(2), 0x18D: 42, 0x18E: pick([3, 50, 60]), 0x18F: 48, 0x190: 2, 0x192: 1,
                 0x194: 8, 0x196: pick([0, 3, 0xFF]), 0x198: pick([0, 1, 5, 20, 20, 60]), 0x199: 12, 0xAA: 0, 0x19D: rnd.randrange(4)}
            rec = bytearray(REC)
            for a, v in f.items():
                rec[a] = v
            levels = [0] * 7
            for c in rnd.sample(range(7), pick([0, 1, 1, 2])):
                levels[c] = pick([1, 2, 3, 7, 7, 12])
            rec[0xA5:0xAC] = bytes(levels)
            rec[0x9E:0xA5] = bytes(pick([0, v, v + 1]) if v else 0 for v in levels)
            struct.pack_into('<2I', rec, 0x44, pick([0, 5000, 400000]), pick([0, 5000, 400000]))
            if id_ in (68, 101, 102, 152):
                for a in range(0xCE, 0x157):
                    rec[a] = pick([0, 0, 0, 1, 2, 3, 15, 28, 0x81, 0x9C, rnd.randrange(1, 100)])
                rec[0x167:0x18B] = bytes(pick([0, 1, 2, 5]) for _ in range(36))
            if id_ in (101, 102):  # the drain counts the spells anew (0x4F41D): only what a creature can have
                for a in range(0xCE, 0x157):
                    if rec[a] & 0x7F and rec[a] & 0x7F not in self.castable:
                        rec[a] = rec[a] & 0x80 | pick(self.castable)
                if not any(levels):
                    rec[0xA5], rec[0x9E] = 7, 7
                if not rec[0xAA]:
                    rec[0x167 + 18:0x167 + 27] = bytes(9)
            rec[0x68:0x6B] = b'N%d\0' % k
            before.append(bytes(rec))
            mine = [free.pop() for _ in range(rnd.randrange(3)) if free]
            armed = id_ == 131 and k == 0  # without a weapon its bonus is whatever the stack holds
            if armed and not mine:
                mine = [free.pop()]
            hand = pick(mine) if mine and (armed or rnd.random() < .8) else None
            packed = bytearray(rec)
            packed[0x0C:0x10] = self.ptr(self.pool[hand]) if hand is not None else bytes(4)
            packed[8:12] = self.ptr(self.pool[mine[0]]) if mine else bytes(4)
            for a, n in zip(mine, mine[1:] + [None]):
                self.wb(self.pool[a], self.ptr(self.pool[n]) if n is not None else bytes(4))
            packed[0x40:0x44] = self.ptr(self.combat[k])
            packed[0:4] = self.ptr(self.creatures[k + 1]) if k < 4 else bytes(4)
            self.wb(p, packed)
            self.set(0xB2F8 + 4 * (k + 1), self.ptr(p))
            other = pick([None, 1, 1, 1, 1, 2]) if k == 0 else pick([0, 0, 3, None])
            raw = [pick([0, 0, 5]), rnd.randrange(2), rnd.randrange(2), pick([0, 5]), 0, 9, 0, 0, 3]
            self.wb(self.combat[k], bytes(COMBAT))
            self.wb(self.combat[k], bytes(raw[:4] + [0, 0, 0, 9, 3]))
            self.wb(self.combat[k] + 0xB, self.ptr(self.creatures[other]) if other is not None else bytes(4))
            creatures.append({'rec': {a: v for a, v in enumerate(rec) if v}, 'items': mine, 'hand': hand, 'fight': raw[:4], 'other': other})
        case['creatures'] = creatures
        case['pool'] = [[self.rb(p + a, 1)[0] for a in ITEM_FIELDS] for p in self.pool]
        # an index 1 to 5 where the param is one (179)
        if id_ == 179:
            case['node'][3] = pick([1, 2, 2, 3, 4])
        current = pick([0, 0, 1, 1, 2])
        case['current'] = current
        self.set(0xAD67, self.ptr(self.creatures[current]))
        self.set(0xC6E5, self.ptr(self.creatures[0]))
        self.wb(self.nodes[0], bytes(case['node']) + bytes(NODE - 5))
        item = bytearray(ITEM)
        if id_ == 127:
            item[0x37] = case['effect'] = pick([0x96, 26, 5])
            self.wb(self.nodes[0], bytes(item))
        elif not reads_other(id_):
            pass
        else:
            for k in {0, current} if id_ == 212 else (0,):
                if creatures[k]['other'] is None:
                    creatures[k]['other'] = 0 if k else 1
                    self.wb(self.combat[k] + 0xB, self.ptr(self.creatures[creatures[k]['other']]))
        self.seen.clear()
        c, n = self.ptr(self.creatures[0]), self.ptr(self.nodes[0])
        a = lin(at)
        self.segs[a] = 0x7000 if a < SECOND_SEG * 16 else SECOND_SEG
        self.call(at, *struct.unpack('<2H', c), *struct.unpack('<2H', n), case['removed'], limit=400_000)
        # after
        case['log'] = self.log
        case['after'] = [struct.unpack('<H', self.rb(self.ds(k), 2))[0] if k in WORDS else self.get(k) for k in CELLS]
        p = self.far(self.ds(0xBCE3))
        case['third'] = self.name.get(p, 'nil')
        case['nodeAfter'] = list(self.rb(self.nodes[0], 5)) if id_ != 127 else None
        out = []
        for k, p in enumerate(self.creatures):
            rec = self.rb(p, REC)
            skip = set(range(0, 0x10)) | set(range(0x40, 0x44))
            fight = self.rb(self.combat[k], COMBAT)
            o = self.far(self.combat[k] + 0xB)
            items, q = [], self.far(p + 8)
            while q:
                items.append(self.name[q])
                q = self.far(q)
            hand = self.far(p + 0xC)
            out.append({'rec': {a: rec[a] for a in range(REC) if a not in skip and rec[a] != before[k][a]}, 'items': items, 'hand': self.name.get(hand),
                        'fight': [fight[0], fight[1], fight[2], fight[3], fight[7], fight[0x11]], 'other': self.name.get(o)})
        case['out'] = out
        case['poolAfter'] = [[self.rb(p + a, 1)[0] for a in ITEM_FIELDS] for p in self.pool]
        lists = {}
        for k, count, at_ in ((154, 0xBD4C, 0xC282), (188, 0xAD6E, 0xAD70), (189, 0xAD6F, 0xADC4)):
            if self.get(count):
                lists[k] = [self.name.get(self.far(self.ds(at_ + 4 * (i + 1)))) or self.name.get(self.far(self.ds(at_ + 4 * i))) for i in range(self.get(count))]
        case['blasts'] = lists
        return case, frozenset(self.seen)


ITEM_FIELDS = [0x28, 0x2A, 0x2B, 0x30, 0x31, 0x32, 0x34, 0x37, 0x38]
READS_OTHER = {32, 65, 75, 170, 184, 211, 132, 155, 139, 64, 88, 105, 199, 186, 86, 129, 131, 147, 201, 206, 212}


def reads_other(id_):
    return id_ in READS_OTHER


def work(args):
    path, ids, cases, tries = args
    em = Oracle(path)
    out, problems = [], {}
    for id_, at in ids:
        reached, spare, kept = set(), [], []
        for seed in range(tries):
            try:
                case, seen = em.run(id_, at, seed)
            except Exception as e:  # noqa: BLE001 - a case the program itself does not survive (a nil pointer) or a call without a name
                key = '%d: %s%s' % (id_, em.stray + ' ' if em.stray else '', str(e)[:60])
                problems[key] = problems.get(key, 0) + 1
                continue
            new = seen - reached
            if new:
                reached |= seen
                kept.append(case)
            elif len(spare) < cases:
                spare.append(case)
        out += kept + spare[:max(0, cases - len(kept))]
    return out, problems


def main():
    p = argparse.ArgumentParser()
    p.add_argument('exe')
    p.add_argument('out')
    p.add_argument('--cases', type=int, default=24)
    p.add_argument('--tries', type=int, default=300)
    p.add_argument('--jobs', type=int, default=4)
    p.add_argument('--ids')
    a = p.parse_args()
    ids = [(i, at) for i, at in sorted(table().items()) if i not in ELSEWHERE]
    if a.ids:
        ids = [x for x in ids if x[0] in map(int, a.ids.split(','))]
    with multiprocessing.Pool(a.jobs) as pool:
        parts = pool.map(work, [(a.exe, [x], a.cases, a.tries) for x in ids], chunksize=1)
    cases = [c for part, _ in parts for c in part]
    for _, bad in parts:
        for k, n in bad.items():
            print('dropped', n, k)
    em = Dqk(a.exe)
    core = open(ROOT + '/src/GoldBox.Core/Game/EffectHandlers.DqkUnit1.cs').read()
    places = set(re.findall(r'"([0-9a-f]{4})(?:\.1)?"', core[core.index('Lines ='):core.index('];', core.index('Lines ='))]))
    places |= {m.lower() for m in re.findall(r'\(0x([0-9A-F]{4}), \d\)', open(ROOT + '/src/GoldBox.Data/Dqk/DqkTextCatalog.Effects.cs').read())}
    strings = {s: em.rb(em.ds(int(s, 16)), 80).split(b'\0')[0].decode('latin1') for s in sorted(places)}
    spells = em.rb(em.ds(0x27E9), 0x16 * 141).hex()
    bits = em.rb(em.ds(0x63FA), 8).hex()
    types = Oracle(a.exe).type_bytes.hex()
    with gzip.GzipFile(a.out, 'wb', mtime=0) as f:
        f.write(json.dumps({'cells': ['%04X' % c for c in CELLS], 'strings': strings, 'spells': spells, 'classBits': bits, 'types': types, 'cases': cases},
                           separators=(',', ':')).encode())
    print(len(cases), 'cases of', len({c['id'] for c in cases}), 'ids;', os.path.getsize(a.out), 'bytes')


if __name__ == '__main__':
    main()
