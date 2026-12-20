#!/usr/bin/env python3
"""Champions of Krynn v1.2: run the party opcodes' own handlers under unicorn (por_emu.py) on made-up parties.

Usage: python3 -P -E cok_ecl_party_oracle.py GAMEDIR [N] > party.json
(GAMEDIR: the CoK v1.2 files; unicorn 2.x sits in the user site-packages here, so -P rather than -I.)

Handlers (tpov_003e, GAME.OVR base 0x96C; docs/re/cok-ecl.md section 7): PARTYSTR :136c, CHKPARTY :1517,
PSURPRISE :17b6, ROB :229e, DAMAGE :2c80, SPELL :318b, DESTROY ITEMS :35a3, ADD EP :36dc.

Traps (tpov_004e base 0x8A41): the operand loader :0032 is skipped; the value fetch :0168(k) returns the case's value
k; the raw fetch :06cc returns the operand word; the writer :0e06(value, address) is logged. DAMAGE's hit :20a6 is
logged as (member, damage) and returns. The to-hit tpov_00db:0ffb (OVR 0x34FA6) and the saving throw tpov_00db:113a
(OVR 0x350E5) belong to the combat lane's port: they are trapped, logged with their arguments and answer from a
script drawn here (not from the game's generator), so the C# replay feeds the same answers to its seams. CHKPARTY's
effect search tpov_00e6:2447 answers from the case's effect ids. Item removal tpov_00e6:1697, the stat recalculation
tpov_00e6:0d20, the ready / unready routine tpov_00a8:1ea7 (OVR 0x28C12, CALLF 3000:f9f7) and the trace
tpov_0124:093e are logged and return; text (root:56bc, 5d5b, 1280, 98bc, 5b7c) returns. The dice tpov_00db:1216 and
ROB's money arithmetic run as they are, on Turbo Pascal's generator (RandSeed DS:43AE).

Output: JSON {"cases": [...]}: per case the opcode, operands, values, seed, member records (hex, 0x199 bytes), items
(type +0x2E, readied +0x34, weight +0x37), effect ids and answers in; writes, member records out, hits, drops,
unreadies, recalcs, save / to-hit calls, DS:4B57 and the seed after. Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x199
U3E, U4E = 0x96C, 0x8A41
HANDLER = {'PARTYSTR': 0x136C, 'CHKPARTY': 0x1517, 'PSURPRISE': 0x17B6, 'ROB': 0x229E, 'DAMAGE': 0x2C80,
           'SPELL': 0x318B, 'DESTROY': 0x35A3, 'ADDEP': 0x36DC}
OPS = {'PARTYSTR': 0x1D, 'CHKPARTY': 0x1E, 'PSURPRISE': 0x22, 'ROB': 0x28, 'DAMAGE': 0x2E, 'SPELL': 0x3B,
       'DESTROY': 0x40, 'ADDEP': 0x41}
TOHIT, SAVE = 0x34FA6, 0x350E5
FIND_EFFECT, DROP, RECALC = 0x365A6 + 0x2447, 0x365A6 + 0x1697, 0x365A6 + 0x0D20
UNREADY, TRACE = 0x28C12, 0x4160D
CUR, HEAD, AREA, KILLED, SEED = 0x6096, 0x609A, 0x4B2C, 0x4B57, 0x43AE
DEST = 0x4B10


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class PartyOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(start, ovr)
        e.trap_ovr(U4E + 0x0032, Emu.ret(2))
        e.trap_ovr(U4E + 0x0168, self._value)
        e.trap_ovr(U4E + 0x06CC, self._raw)
        e.trap_ovr(U4E + 0x0E06, self._write)
        e.trap_ovr(U4E + 0x20A6, self._hit)
        e.trap_ovr(TOHIT, self._tohit)
        e.trap_ovr(SAVE, self._save)
        e.trap_ovr(FIND_EFFECT, self._find)
        e.trap_ovr(DROP, self._drop)
        e.trap_ovr(RECALC, self._recalc)
        e.trap_ovr(UNREADY, self._unready)
        e.trap_ovr(TRACE, Emu.ret(0xA))
        e.trap_start(0, 0x56BC, Emu.ret(0x12))
        e.trap_start(0, 0x5D5B, Emu.ret(0))
        e.trap_start(0, 0x1280, Emu.ret(2))
        e.trap_start(0, 0x98BC, Emu.ret(2))
        e.trap_start(0, 0x5B7C, Emu.ret(8))

    def _value(self, e):
        k = e.arg(0) & 0xFF
        e.pop_ret(2, self.values[k - 1] & 0xFFFF)

    def _raw(self, e):
        lo, hi = e.arg(0) & 0xFF, e.arg(2) & 0xFF  # DS:73AD + k pushed last, DS:73ED + k first
        e.pop_ret(4, lo | hi << 8)

    def _write(self, e):
        self.writes.append([e.arg(2), e.arg(0)])  # (address, value): the address is pushed first
        e.pop_ret(4)

    def _member(self, off, seg):
        return self.index[(seg, off)]

    def _hit(self, e):
        self.hits.append([self._member(e.arg(0), e.arg(2)), e.arg(4)])
        e.pop_ret(6)

    def _answer(self):
        a = self.answers[self.used] if self.used < len(self.answers) else 0
        self.used += 1
        return a

    def _tohit(self, e):
        self.calls.append(['hit', self._member(e.arg(2), e.arg(4)), e.arg(0) & 0xFF])
        e.pop_ret(6, self._answer())

    def _save(self, e):
        self.calls.append(['save', self._member(e.arg(4), e.arg(6)), e.arg(0) & 0xFF, e.arg(2) & 0xFF])
        e.pop_ret(8, self._answer())

    def _find(self, e):
        m = self._member(e.arg(6), e.arg(8))
        e.pop_ret(10, 1 if (e.arg(4) & 0xFF) in self.effects[m] else 0)

    def _drop(self, e):
        self.drops.append(list(self.items[(e.arg(2), e.arg(0))]))
        e.pop_ret(8)

    def _recalc(self, e):
        self.recalcs.append(self._member(e.arg(0), e.arg(2)))
        e.pop_ret(4)

    def _unready(self, e):
        self.unreadies.append(list(self.items[(e.arg(2), e.arg(0))]))
        e.pop_ret(4)

    def run(self, case):
        e = self.e
        e.reset_heap()
        self.values = case['values']
        self.answers, self.used = case['answers'], 0
        self.effects = case['effects']
        self.writes, self.hits, self.drops, self.recalcs, self.unreadies, self.calls = [], [], [], [], [], []
        self.index, self.items = {}, {}
        # operands: types DS:736D + k, low bytes DS:73AD + k, high bytes DS:73ED + k
        for k, (t, w) in enumerate(case['operands'], 1):
            e.set_dsb(0x736D + k, t)
            e.set_dsb(0x73AD + k, w & 0xFF)
            e.set_dsb(0x73ED + k, w >> 8)
        area = e.alloc(0x800)
        e.set_dsptr(AREA, area)
        recs = [e.alloc(REC) for _ in case['members']]
        for i, (r, hexrec) in enumerate(zip(recs, case['members'])):
            b = bytearray(bytes.fromhex(hexrec))
            nxt = recs[i + 1] if i + 1 < len(recs) else (0, 0)
            struct.pack_into('<HH', b, 0x17F, nxt[1], nxt[0])
            prev = (0, 0)
            its = case['items'][i]
            ptrs = [e.alloc(0x3F) for _ in its]
            for j in reversed(range(len(ptrs))):
                ib = bytearray(0x3F)
                typ, ready, weight = its[j]
                ib[0x2E], ib[0x34] = typ, ready
                struct.pack_into('<H', ib, 0x37, weight)
                struct.pack_into('<HH', ib, 0x2A, prev[1], prev[0])
                e.wb(ptrs[j][0] * 16 + ptrs[j][1], ib)
                self.items[ptrs[j]] = (i, j)
                prev = ptrs[j]
            struct.pack_into('<HH', b, 0x143, prev[1], prev[0])
            e.wb(r[0] * 16 + r[1], b)
            self.index[r] = i
        e.set_dsptr(HEAD, recs[0] if recs else (0, 0))
        e.set_dsptr(CUR, recs[case['current']] if recs else (0, 0))
        e.wb(area[0] * 16 + area[1] + 0x67C, struct.pack('<H', len(recs)))
        e.set_dsb(KILLED, 0)
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        e.call(U3E + HANDLER[case['op']])
        out = dict(case)
        out.update(writes=self.writes, hits=self.hits, drops=self.drops, recalcs=self.recalcs,
                   unreadies=self.unreadies, calls=self.calls)
        out['after'] = [e.rb(r[0] * 16 + r[1], REC).hex() for r in recs]
        out['seed_after'] = e.dsw(SEED) | e.dsw(SEED + 2) << 16
        out['current_after'] = self.index.get(e.dsptr(CUR), -1)
        out['killed'] = e.dsb(KILLED)
        return out


def record(rng, op):
    b = bytearray(rng.randrange(256) for _ in range(REC))
    b[0:16] = bytes([rng.randrange(1, 16)]) + bytes(rng.randrange(65, 91) for _ in range(15))  # a name (Pascal string)
    if op == 'SPELL':
        for i in range(0x1E, 0x5A):
            b[i] = rng.choice([0, 0, 0, rng.randrange(1, 40)])
    if op == 'DAMAGE':
        b[0x188] = 0
        b[0x189] = rng.choice([0, 1, 1, 1])
        b[0x197] = 255  # a hit never kills, so a C# replay that applies hits sees the same targets
    if op == 'PARTYSTR':
        b[0x5A] = rng.choice([6, 6, rng.randrange(8)])
        for i in range(0xF9, 0x109):
            b[i] = rng.choice([0, 0, rng.randrange(1, 12)])
    if op == 'PSURPRISE':
        b[0x5B] = rng.randrange(13)
    if op == 'ADDEP':
        for i in range(0xF9, 0x101):
            b[i] = rng.choice([0, 0, 0, rng.randrange(1, 12), rng.randrange(0x80, 0x100)])
        b[0xF9 + rng.randrange(8)] = rng.randrange(1, 12)  # k >= 1: k = 0 divides by zero in the program
        b[0x189] = rng.choice([0, 1, 1])
    return bytes(b)


def cases(n, seed=6427):
    rng = random.Random(seed)
    out = []
    ops = list(HANDLER)
    for k in range(n):
        op = ops[k % len(ops)]
        count = rng.randrange(1, 7)
        c = {'op': op, 'seed': rng.randrange(1 << 32), 'current': rng.randrange(count)}
        c['members'] = [record(rng, op).hex() for _ in range(count)]
        c['items'] = [[] for _ in range(count)]
        c['effects'] = [[] for _ in range(count)]
        c['answers'] = [rng.randrange(2) for _ in range(16)]
        if op == 'PARTYSTR':
            c['operands'], c['values'] = [(1, DEST)], []
        elif op == 'PSURPRISE':
            c['operands'], c['values'] = [(1, DEST), (1, DEST + 1)], []
        elif op == 'CHKPARTY':
            sel = rng.choice([0, 0x7C00, 0x7C19, 0x7C9F, 0x7CA5 + rng.randrange(8), 0x7D1B, 0x80A4,
                              rng.randrange(0x10000)])
            eff = rng.randrange(1, 8)
            c['effects'] = [[x for x in range(1, 8) if rng.random() < 0.15] for _ in range(count)]
            t1 = rng.choice([0, 1])
            c['operands'] = [(t1, sel), (0, 0), (1, DEST), (1, DEST + 1), (1, DEST + 2), (1, DEST + 3)]
            c['values'] = [sel if t1 == 0 else rng.randrange(0x10000), eff]
        elif op == 'SPELL':
            c['operands'], c['values'] = [(0, 0), (1, DEST), (1, DEST + 1)], [rng.randrange(1, 40)]
        elif op in ('ROB', 'DESTROY'):
            c['items'] = [[(rng.randrange(1, 6), rng.choice([0, 0, 1]),
                            rng.choice([0, 10, 24, 25, 200, 255, 256, 1000])) for _ in range(rng.randrange(5))]
                          for _ in range(count)]
            if op == 'ROB':
                c['operands'] = [(0, 0)] * 3
                c['values'] = [rng.choice([0, 1]), rng.choice([0, 10, 25, 50, 90, 100, rng.randrange(256)]),
                               rng.choice([0, 30, 60, 100, rng.randrange(256)])]
            else:
                c['operands'], c['values'] = [(0, 0)], [rng.randrange(1, 6)]
        elif op == 'DAMAGE':
            f = rng.choice([rng.randrange(1, 4), 0x80 | rng.randrange(0x80)])
            t = rng.choice([rng.randrange(256), rng.randrange(8), 0x80 | rng.randrange(8)])
            c['operands'] = [(0, 0)] * 5
            c['values'] = [f, rng.randrange(1, 4), rng.choice([4, 6, 8, 10]), rng.randrange(6), t]
        elif op == 'ADDEP':
            c['operands'] = [(0, 0)] * 2
            c['values'] = [rng.choice([0, 1]), rng.choice([rng.randrange(0x10000), rng.randrange(1000)])]
        out.append(c)
    return out


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    n = int(argv[2]) if len(argv) > 2 else 160
    o = PartyOracle(argv[1])
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'cok', 'opcodes': OPS, 'cases': res}, sys.stdout, indent=None)
    sys.stdout.write('\n')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
