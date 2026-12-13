#!/usr/bin/env python3
"""Pools of Darkness v1.10: the temple's entries (unit tpov_004c) under unicorn on made-up states.

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_temple_oracle.py GAMEDIR [N] > pod_temple.json

Each case calls one entry directly with DS:9CEE = the member (docs/re/pod-town.md section 7):
  row 0..10  the heal list's dispatch (:062e): 0 :0053, 1 :00c4, 2..5 :0199(1..4), 6 :03de, 7 :02fd, 8 :04b0,
             9 :054e, 10 :05a9
  repair     :0921 on the party list DS:9CF2 (1-4 members, link +0x1E3)
  heal       the heal tpov_00e2:212c(flag, amount, member) itself, run (not trapped), DS:880C = the case's screen
Trapped and logged: the effect test tpov_00ec:27c1 (answers from the case's effect set), the removal tpov_00e2:0104
(takes the id out of the set; logs DS:A7DB), the recalculation tpov_00e2:186e, the heal tpov_00e2:212c (amount only,
HP untouched), the dice tpov_00e2:1374 (the case's rolls in order), the question :0000 (the case's answer; logs the
text's offset), the line tpov_00ec:1b08 (stub 00ec:0084), Remove Curse's routine tpov_00bb:3336, and the spell pointers [DS:AC6A]
[DS:ACD6] [DS:ACE2] (logs DS:A7D5; Restoration 0x66 sets the seven ability bytes 0x151.. to their maxima 0x15F..,
so Repair's loop ends). Output: JSON {"cases": [...]}; nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U004C, U00BB, U00E2, U00EC = 0x386C, 0x29D34, 0x31810, 0x33E9E
HAS, REMOVE, RECALC, HEAL, DICE = U00EC + 0x27C1, U00E2 + 0x0104, U00E2 + 0x186E, U00E2 + 0x212C, U00E2 + 0x1374
SAY, CURSE, ASK = U00EC + 0x1B08, U00BB + 0x3336, U004C + 0x0000
ROWS = [0x0053, 0x00C4, 0x0199, 0x0199, 0x0199, 0x0199, 0x03DE, 0x02FD, 0x04B0, 0x054E, 0x05A9]
REPAIR = 0x0921
REC, ITEM = 0x1FE, 0x3F
EFFECTS = [0x21, 0x1F, 0x22, 0x2B, 0x2C, 0x37, 0x16, 0x0F, 0x44, 0x24, 0x05]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class TempleOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        e.trap_ovr(HAS, self._has)
        e.trap_ovr(REMOVE, self._remove)
        e.trap_ovr(RECALC, self._recalc)
        e.trap_ovr(HEAL, self._heal)
        e.trap_ovr(DICE, self._dice)
        e.trap_ovr(SAY, self._say)
        e.trap_ovr(CURSE, self._curse)
        e.trap_ovr(ASK, self._ask)

    def _member(self, seg, off):
        return self.recs.index((seg, off))

    def _has(self, e):
        m, i = self._member(e.arg(8), e.arg(6)), e.arg(4) & 0xFF
        e.pop_ret(10, 1 if i in self.effects[m] else 0)

    def _remove(self, e):
        m, i = self._member(e.arg(8), e.arg(6)), e.arg(4) & 0xFF
        self.calls.append(['remove', m, i, e.dsb(0xA7DB)])
        self.effects[m].discard(i)
        e.pop_ret(10)

    def _recalc(self, e):
        self.calls.append(['recalc', self._member(e.arg(4), e.arg(2)), e.arg(0) & 0xFF])
        e.pop_ret(6)

    def _heal(self, e):
        self.calls.append(['heal', self._member(e.arg(6), e.arg(4)), e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(8, 1)

    def _dice(self, e):
        n, s = e.arg(2) & 0xFF, e.arg(0) & 0xFF
        r = self.rolls.pop(0) if self.rolls else n
        self.calls.append(['dice', s, n, r])
        e.pop_ret(4, r)

    def _say(self, e):
        self.calls.append(['say', self._member(e.arg(10), e.arg(8))])
        e.pop_ret(12)

    def _curse(self, e):
        s, o = e.dsptr(0xAD3B)
        self.calls.append(['curse', self._member(s, o)])
        e.pop_ret(0)

    def _ask(self, e):
        self.calls.append(['ask', e.arg(0)])
        e.pop_ret(4, e.dsb(0x5362) if self.answer else e.dsb(0x5363))

    def _spell(self, e):
        s, o = e.dsptr(0xAD3B)
        m, sp = self._member(s, o), e.dsb(0xA7D5)
        self.calls.append(['spell', m, sp])
        if sp == 0x66:
            r = self.recs[m]
            e.wb(r[0] * 16 + 0x151, e.rb(r[0] * 16 + 0x15F, 7))
        e.pop_ret(0)

    def call_heal(self, c, r0):
        e = self.e
        f = e.traps.pop(e.unit_linear(HEAL)[0])  # run the heal itself; the hook stays but finds no trap
        try:
            return e.call(HEAL, [r0[0], r0[1], c['amount'], c['flag']])  # pushed (member, amount, flag)
        finally:
            e.traps[e.unit_linear(HEAL)[0]] = f

    def _chain(self, rec, items):
        e = self.e
        ptrs = [e.alloc(ITEM + 1) for _ in items]
        for i, (p, b) in enumerate(zip(ptrs, items)):
            b = bytearray(b)
            nxt = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            struct.pack_into('<HH', b, 0x2A, nxt[1], nxt[0])
            e.wb(p[0] * 16, b)
        head = ptrs[0] if ptrs else (0, 0)
        e.wb(rec[0] * 16 + 0x1A7, struct.pack('<HH', head[1], head[0]))

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.calls, self.rolls, self.answer = [], list(c['rolls']), c['answer']
        stub = e.alloc(16)
        e.wb(stub[0] * 16, b'\xcb')
        e._trap(stub[0] * 16, self._spell)
        for p in (0xAC6A, 0xACD6, 0xACE2):
            e.set_dsptr(p, stub)
        e.set_dsb(0xA7DB, 0)
        ms = c['members']
        self.recs = [e.alloc(REC) for _ in ms]
        self.effects = [set(m['effects']) for m in ms]
        for i, (r, m) in enumerate(zip(self.recs, ms)):
            b = bytearray(bytes.fromhex(m['record']))
            nxt = self.recs[i + 1] if i + 1 < len(self.recs) else (0, 0)
            struct.pack_into('<HH', b, 0x1E3, nxt[1], nxt[0])
            e.wb(r[0] * 16, b)
            self._chain(r, [bytes.fromhex(x) for x in m['items']])
        e.set_dsptr(0x9CF2, self.recs[0])
        e.set_dsptr(0x9CEE, self.recs[0])
        if c['kind'] == 'heal':
            e.set_dsb(0x880C, c['screen'])
            ax, _ = self.call_heal(c, self.recs[0])
            out_ret = ax & 0xFF
        elif c['kind'] == 'repair':
            e.call(U004C + REPAIR)
        else:
            row = c['row']
            e.call(U004C + ROWS[row], [row - 1] if 2 <= row <= 5 else [])
        out = dict(c)
        if c['kind'] == 'heal':
            out['ret'] = out_ret
        out['changed'] = []  # per member: [offset, value] for each record byte that changed (the links +0x1A7 and +0x1E3 aside)
        for r, m in zip(self.recs, ms):
            old, new = bytes.fromhex(m['record']), e.rb(r[0] * 16, REC)
            out['changed'].append([[k, new[k]] for k in range(REC) if new[k] != old[k] and not 0x1E3 <= k < 0x1E7 and not 0x1A7 <= k < 0x1AB])
        out['effects_after'] = [sorted(s) for s in self.effects]
        out['calls'] = self.calls
        return out


def rnd_record(rng):
    b = bytearray(rng.randrange(256) for _ in range(REC))
    b[0x1ED] = rng.choice([0, 0, 1, 4, 6, 6, 7, 7, 8, rng.randrange(256)])
    b[0xAD] = rng.choice([0, 1, 2, 3, 0x80, 0xFF, rng.randrange(256)])
    b[0xB2] = rng.choice([1, 10, 40, 80, 250, rng.randrange(256)])
    b[0x1FC] = rng.choice([0, 1, b[0xB2], max(0, b[0xB2] - rng.randrange(1, 6)), rng.randrange(256)])
    for k in range(7):
        b[0x15F + k] = rng.randrange(3, 26)
        b[0x151 + k] = b[0x15F + k] if rng.random() < 0.8 else rng.randrange(0, 26)
    return b


def rnd_member(rng):
    items = []
    for _ in range(rng.choice([0, 0, 1, 2, 3])):
        it = bytearray(rng.randrange(256) for _ in range(ITEM))
        it[0x36] = rng.choice([0, 0, 0, 1, rng.randrange(256)])
        items.append(it.hex())
    eff = [x for x in EFFECTS if rng.random() < 0.25]
    return {'record': rnd_record(rng).hex(), 'effects': eff, 'items': items}


def cases(n, seed=17621):
    rng = random.Random(seed)
    out = []
    for i in range(n):
        c = {'answer': rng.random() < 0.5, 'rolls': [rng.randrange(1, 25) for _ in range(3)]}
        if i >= n - 200:
            c['kind'] = 'heal'
            c['members'] = [rnd_member(rng)]
            c['members'][0]['effects'] = []
            c['flag'], c['amount'], c['screen'] = rng.choice([0, 0, 1]), rng.choice([0, 1, 8, 27, 100, 255, rng.randrange(256)]), rng.choice([0, 1, 5])
            r = bytearray(bytes.fromhex(c['members'][0]['record']))
            r[0x1EE] = rng.choice([0, 1])
            r[0x1ED] = rng.choice([0, 1, 4, 5, 6, 7, 8, 2])
            r[0x1FC] = rng.choice([r[0xB2], max(0, r[0xB2] - 3), 250, 0, rng.randrange(256)])
            c['members'][0]['record'] = r.hex()
        elif i % 12 == 11:
            c['kind'] = 'repair'
            c['members'] = [rnd_member(rng) for _ in range(rng.randrange(1, 5))]
        else:
            c['kind'] = 'row'
            c['row'] = i % 11 if i % 12 != 11 else 0
            c['members'] = [rnd_member(rng)]
        out.append(c)
    return out


def main(argv):
    gamedir = argv[1]
    n = int(argv[2]) if len(argv) > 2 else 800
    o = TempleOracle(gamedir)
    json.dump({'cases': [o.run(c) for c in cases(n)]}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
