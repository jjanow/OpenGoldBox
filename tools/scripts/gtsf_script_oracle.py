#!/usr/bin/env python3
"""Gateway to the Savage Frontier v1.2: the script handlers that are not Curse's (unit tpov_0040) run by the program itself
(por_emu.py, unicorn) on made-up parties, for GoldBox.Core's GtsfScriptProgramTests (docs/re/gtsf-scripts.md).

Usage (needs unicorn 2.x; inputs are untrusted data):
    gtsf_script_oracle.py GAMEDIR OUT.json [N]
    The same command takes a DOS v1.00 installation (its own unmodified overlay).

The party is a list of 0x1A6-byte records (head DS:77C4, current DS:77C0, next +0x189, items +0x14D as 0x3F-byte nodes
linked at +0x2A). The operand loader tpov_0053:0000 and the value fetch :013e are trapped: the fetch answers from the
case's "ops" (words). Kinds (N cases each, default 60):
- find / destroy: FINDITEM tpov_0040:29bd, DESTROYITEMS :361f (matcher :294f and the unlinking tpov_00fe:1a22 run as they
  are; the recalculation tpov_00fe:1081 is logged with its member): the flags DS:8920..8925, each member's items after.
- addep: tpov_0040:3767, its message routines trapped: every record's experience after.
- loadmon: tpov_0040:0469 with the record loader tpov_0053:046d answering a made-up record and the icon loader
  tpov_0138:028b quiet: +0xF7, +0x78, +0x1A4 of the first record and of its copy, for the level $4CF4.
- coins: tpov_00cb:0000(3); heal: PROGRAM 0x12's tpov_0040:33f9 (party list redraw quiet), with the flags.
- spell: tpov_0040:3038: the two values it stores through tpov_0053:0e5e.
- compare: tpov_0053:1b39, ops pushed in order: the flags.
- viewread / viewwrite: tpov_0053:087e (address, out pushed) and :0c08 (address, value) on every offset of the $7C00 view the
  program treats differently from Curse's (0x14..0x19, 0x20..0x70, 0xBB..0xD0, 0x100).
Records are sparse [offset, byte] lists.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402
from por_emu import Emu  # noqa: E402

REC, ITEM = 0x1A6, 0x3F
CURRENT, HEAD, FLAGS, GLOBALS, VIEW = 0x77C0, 0x77C4, 0x8920, 0x5D68, 0x5D6C
POINTERS = set(range(0x14D, 0x151)) | set(range(0x189, 0x18D))


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else b'\0\0\0\0'


def sparse(b):
    return [[i, v] for i, v in enumerate(b) if v and i not in POINTERS]


def diff(a, b):
    return [[i, b[i]] for i in range(len(a)) if a[i] != b[i] and i not in POINTERS]


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = Emu(exe, ovr)
        self.first = self.e.dseg == 0x04C5
        if not self.first and self.e.dseg != 0x04C7:
            raise ValueError("unknown Gateway data segment")
        system = 0x341 if self.first else 0x343
        # 1.00's party and game pointers are two bytes later. Its VM flags
        # and encounter state are six bytes earlier (see the handlers themselves).
        self.party_shift = 2 if self.first else 0
        self.vm_shift = -6 if self.first else 0
        self.ops, self.recalc, self.stored, self.loader = [], [], [], None
        self.trap(0x53, 0x0000, Emu.ret(2))
        self.trap(0x53, 0x013E, lambda em: em.pop_ret(2, self.ops[(em.arg(0) & 0xFF) - 1]))
        self.trap(0x53, 0x046D, self.load)
        self.trap(0xFE, 0x1081, lambda em: (self.recalc.append(self.ptrs.index((em.arg(2), em.arg(0)))), em.pop_ret(4)))
        self.trap(0xFE, 0x08C5, Emu.ret(4))
        self.trap(0xFE, 0x157B, self.number)
        self.trap(0x157, 0x0717, Emu.ret(18))
        self.trap(0x157, 0x0D46, Emu.ret(0))
        self.trap(0x138, 0x028B, Emu.ret(8))
        self.e.trap_start(system, 0x023F, self.get_mem)
        self.e.trap_start(system, 0x0254, Emu.ret(6))  # FreeMem

    def get_mem(self, em):
        seg, off = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(2, off)

    def at(self, unit, off):
        if self.first:
            # The smaller dispatcher and missing effect in 1.00 move later stubs.
            if unit == 0x40 and off >= 0x3F72:
                raise ValueError("outside the shared part of the dispatcher")
            if unit > 0x40:
                unit -= 2 if unit > 0x6A else 1
        return self.e.stubs[unit][0] + off

    def trap(self, unit, off, fn):
        self.e.trap_ovr(self.at(unit, off), fn)

    def call(self, unit, off, args=()):
        return self.e.call(self.at(unit, off), args)

    def number(self, em):
        em.wb(em.arg(4) * 16 + em.arg(2), b'\0')  # an empty string; the result pointer stays on the stack
        em.pop_ret(2)

    def load(self, em):
        # (id, out record, out items, out effects), the last at the lowest address: no lists
        for k, p in ((0, None), (4, None), (8, self.loader)):
            em.wb(em.arg(k + 2) * 16 + em.arg(k), ptrb(p))
        em.pop_ret(14)

    def party(self, recs, items, current):
        e = self.e
        e.reset_heap()
        self.recalc, self.stored = [], []
        self.ptrs = [e.alloc(REC) for _ in recs]
        self.iptrs = [[e.alloc(ITEM) for _ in l] for l in items]
        for i, r in enumerate(recs):
            b = bytearray(r)
            b[0x189:0x18D] = ptrb(self.ptrs[i + 1] if i + 1 < len(recs) else None)
            b[0x14D:0x151] = ptrb(self.iptrs[i][0] if self.iptrs[i] else None)
            e.wb(lin(self.ptrs[i]), b)
            for k, it in enumerate(items[i]):
                n = bytearray(it)
                n[0x2A:0x2E] = ptrb(self.iptrs[i][k + 1] if k + 1 < len(items[i]) else None)
                e.wb(lin(self.iptrs[i][k]), n)
        e.set_dsptr(HEAD + self.party_shift, self.ptrs[0])
        e.set_dsptr(CURRENT + self.party_shift, self.ptrs[current])
        self.glob, self.view = e.alloc(0x800), e.alloc(0x800)
        e.set_dsptr(GLOBALS + self.party_shift, self.glob)
        e.set_dsptr(VIEW + self.party_shift, self.view)

    def recs(self):
        return [self.e.rb(lin(p), REC) for p in self.ptrs]

    def items_left(self):
        out = []
        for i, p in enumerate(self.ptrs):
            o, s = struct.unpack('<HH', self.e.rb(lin(p) + 0x14D, 4))
            got = []
            while (o, s) != (0, 0):
                got.append(self.iptrs[i].index((s, o)))
                o, s = struct.unpack('<HH', self.e.rb(s * 16 + o + 0x2A, 4))
            out.append(got)
        return out

    def flags(self):
        return list(self.e.rb(self.e.ds(FLAGS + self.vm_shift), 6))


def record(rng):
    r = bytearray(rng.randrange(256) for _ in range(REC))
    r[0] = 3
    r[1:4] = b'ABC'
    for k in range(8):
        r[0x109 + k] = rng.choice([0, 0, 0, 1, 5, 12, 0xFF])
        r[0x111 + k] = rng.choice([0, 0, 0, 3, 0xFE])
    r[0x74] = rng.choice([7, 7, 2])
    r[0xE6] = rng.choice([0, 1, 5, 0xFF])
    r[0x196] = rng.choice([0, 1, 1])
    r[0x197] = rng.choice([0, 1, 1])
    return r


def items(rng):
    out = []
    for _ in range(rng.randrange(4)):
        b = bytearray(ITEM)
        b[0x2E] = rng.choice([0, 66, 70])
        for k in (0x2F, 0x30, 0x31):
            b[k] = rng.choice([0, 1, 2])
        out.append(b)
    return out


def case(o, rng, kind):
    n = rng.randrange(1, 5)
    recs = [record(rng) for _ in range(n)]
    its = [items(rng) for _ in range(n)] if kind in ('find', 'destroy') else [[] for _ in range(n)]
    cur = rng.randrange(n)
    c = {'kind': kind, 'current': cur}
    if kind in ('find', 'destroy'):
        ops = [rng.choice([0, 66, 70]), rng.choice([0, 1, 1, 2]), rng.randrange(3), rng.randrange(3)]
        recs = [bytearray(REC) for _ in range(n)]
    elif kind == 'addep':
        for r in recs:
            r[0x109] = r[0x109] if any(0 < v < 128 for v in r[0x109:0x110]) else 4
        ops = [rng.choice([0, 1, 0x100, 7]), rng.randrange(0x10000)]
    elif kind == 'spell':
        ops = [rng.randrange(256), 0, 0]
        for r in recs:
            for k in range(0x1E, 0x74):
                r[k] = r[k] if r[k] != ops[0] else 0
            if rng.random() < 0.4:
                r[rng.choice([0x1E, 0x1F, 0x6D, 0x6E, 0x6F, rng.randrange(0x1E, 0x74)])] = ops[0]
    elif kind == 'heal':
        ops = []
        for r in recs:
            if rng.random() < 0.7:
                r[0x1A4], r[0x196] = r[0x78], 1
    elif kind == 'coins':
        ops = []
        for r in recs:
            for k in range(7):
                struct.pack_into('<H', r, 0xFB + 2 * k, rng.choice([0, 1, 9, 10, rng.randrange(300)]))
    elif kind == 'loadmon':
        ops = [9, 2, 1]
        recs = recs[:1]
        its = its[:1]
        c['current'] = cur = 0
    elif kind == 'compare':
        ops = [rng.randrange(3), rng.randrange(3)]
    else:
        ks = [*range(0x14, 0x1A), *range(0x20, 0x71), *range(0xBB, 0xD1, 1), 0x100, 0x100, 0x100]
        ks = [k for k in ks if not 0xBB <= k <= 0xC8 or k & 1]
        if kind == 'viewwrite':
            ks = [k for k in ks if 0x20 <= k <= 0x70 or 0xBB <= k <= 0xC7 or k == 0x100]
        k = rng.choice([0x100, rng.choice(ks), rng.choice([x for x in ks if x > 0x70]), rng.choice(ks)])
        v = rng.choice([rng.randrange(9), 0x80 + rng.randrange(9), rng.randrange(0x10000)])
        ops = [0x7C00 + k, v]
    c['records'] = [sparse(r) for r in recs]
    c['items'] = [[[b[0x2E], b[0x2F], b[0x30], b[0x31]] for b in l] for l in its]
    c['ops'] = ops
    o.party(recs, its, cur)
    o.ops = ops
    e = o.e
    if kind in ('find', 'destroy'):
        e.wb(e.ds(FLAGS + o.vm_shift), [9] * 6)
        o.call(0x40, 0x29BD if kind == 'find' else 0x361F)
        c['flags'], c['left'], c['recalc'] = o.flags(), o.items_left(), o.recalc
    elif kind == 'addep':
        o.call(0x40, 0x3767)
    elif kind == 'spell':
        o.stored = []
        o.trap(0x53, 0x0751, Emu.ret(4, 0))
        o.trap(0x53, 0x0E5E, lambda em: (o.stored.append(em.arg(0)), em.pop_ret(4)))
        o.call(0x40, 0x3038)
        c['stored'] = o.stored
    elif kind == 'heal':
        o.call(0x40, 0x33F9)
        c['flags'] = o.flags()
    elif kind == 'coins':
        o.call(0xCB, 0, [3])
    elif kind == 'compare':
        o.call(0x53, 0x1B39, ops)
        c['flags'] = o.flags()
    elif kind == 'loadmon':
        level = rng.choice([0, 1, 2, 3, 4, 5, 300])
        r = record(rng)
        r[0xF7] = rng.choice([0x80, 0x80, 0x81, 5])
        r[0x78] = rng.choice([0, 1, 2, rng.randrange(256)])
        r[0x1A4] = rng.choice([0, 1, 2, r[0x78], rng.randrange(256)])
        o.loader = e.alloc(REC)
        e.wb(lin(o.loader), r)
        e.wb(lin(o.loader) + 0x189, b'\0' * 4)
        e.wb(lin(o.loader) + 0x14D, b'\0' * 4)
        e.wb(lin(o.glob) + 1000, struct.pack('<H', level))
        e.set_dsb(0x56A7, 1)
        e.set_dsb(0x892B + o.vm_shift, 8)
        e.wb(e.ds(0x7890 + o.party_shift + 64), b'\1' * 8)
        o.call(0x40, 0x0469)
        after = e.rb(lin(o.loader), REC)
        p2 = struct.unpack('<HH', after[0x189:0x18D])
        copy = e.rb(p2[1] * 16 + p2[0], REC)
        c['level'], c['monster'] = level, sparse(r)
        c['after'] = [[after[0xF7], after[0x78], after[0x1A4]], [copy[0xF7], copy[0x78], copy[0x1A4]]]
    elif kind == 'viewread':
        out = e.alloc(16)
        c['value'], c['handled'] = o.call(0x53, 0x087E, [ops[0], out[0], out[1]])[0], e.rb(lin(out))[0]
    else:
        e.set_dsb(0x9E7A + o.vm_shift, 0)
        o.call(0x53, 0x0C08, [ops[0], ops[1]])
        c['armed'] = e.dsb(0x9E7A + o.vm_shift)
    if kind in ('addep', 'heal', 'coins', 'viewwrite'):
        c['after'] = [diff(a, b) for a, b in zip(recs, o.recs())]
    return c


KINDS = ('find', 'destroy', 'addep', 'loadmon', 'coins', 'heal', 'spell', 'compare', 'viewread', 'viewwrite')


def main():
    gamedir, out = sys.argv[1:3]
    n = int(sys.argv[3]) if len(sys.argv) > 3 else 60
    o = Oracle(gamedir)
    rng = random.Random(0x6757)
    cases = [case(o, rng, k) for k in KINDS for _ in range(n * 4 if k.startswith('view') else n)]
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, separators=(',', ':'))
    print(len(cases), 'cases')


if __name__ == '__main__':
    main()
