#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: run the party opcodes' own handlers under unicorn on made-up parties.

Usage (run with ``python3 -I``; inputs are untrusted data):
    cotab_party_oracle.py GAMEDIR [N] > party-oracle.json

Handlers (tpov_003c, docs/re/cotab-ecl.md section 5): PARTYSTR OVR 0x1BB2, CHKPARTY 0x1D5D, PSURPRISE 0x1F87,
ROB 0x287F, DAMAGE 0x3261, SPELL 0x373C. ADDNPC (0x36D3) loads files and is left to unit tests.

The operand loader tpov_004c:0032 is skipped; the value fetch tpov_004c:0168(k) returns the case's value k; the raw
fetch tpov_004c:06d7(lo, hi) returns the word; the writer tpov_004c:0d52(v, a) is logged. DAMAGE's hit
tpov_004c:2200 (text, HP) is logged as (member, damage) and returns; the effect trigger tpov_00e3:0414 returns (no
creature carries an effect). ROB's item removal tpov_00ed:159c is logged and returns (the loop already holds the next
item). The dice tpov_00e3:1381 and the money arithmetic run as they are, on Turbo Pascal's generator (RandSeed DS:47F0).

Output: JSON {"cases": [...]}; each case has the opcode, operands, seed, the member records (hex, 0x1A6 bytes) and
item weights in, and the writes, member records out, removed items, hits and the seed after.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1A6
HANDLER = {'PARTYSTR': 0x1BB2, 'CHKPARTY': 0x1D5D, 'PSURPRISE': 0x1F87, 'ROB': 0x287F, 'DAMAGE': 0x3261,
           'SPELL': 0x373C}
OPS = {'PARTYSTR': 0x1D, 'CHKPARTY': 0x1E, 'PSURPRISE': 0x22, 'ROB': 0x28, 'DAMAGE': 0x2E, 'SPELL': 0x3B}
U4C = 0x80D8      # tpov_004c base (GAME.OVR)
U00E3 = 0x35022   # tpov_00e3 base
DEST = 0x4B10     # destination cells ($4B00 word region)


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
        e.trap_ovr(U4C + 0x0032, Emu.ret(2))
        e.trap_ovr(U4C + 0x0168, self._value)
        e.trap_ovr(U4C + 0x06D7, self._raw)
        e.trap_ovr(U4C + 0x0D52, self._write)
        e.trap_ovr(U4C + 0x2200, self._hit)
        e.trap_ovr(U00E3 + 0x0414, Emu.ret(6))
        e.trap_ovr(0x38C41, self._drop)  # tpov_00ed:159c
        e.trap_start(0, 0x561A, Emu.ret(8))  # text line (display)

    def _value(self, e):
        k = e.arg(0) & 0xFF
        e.pop_ret(2, self.values[k - 1] & 0xFFFF)

    def _raw(self, e):
        hi, lo = e.arg(0) & 0xFF, e.arg(2) & 0xFF
        e.pop_ret(4, lo | hi << 8)

    def _write(self, e):
        self.writes.append([e.arg(2), e.arg(0)])  # (address, value): the address is pushed first
        e.pop_ret(4)

    def _hit(self, e):
        off, seg, dmg = e.arg(0), e.arg(2), e.arg(4)  # the damage is pushed first
        self.hits.append([self.index[(seg, off)], dmg])
        e.pop_ret(6)

    def _drop(self, e):
        off, seg = e.arg(0), e.arg(2)  # (character, item): the item is pushed last
        self.drops.append(list(self.items[(seg, off)]))
        e.pop_ret(8)

    def run(self, case):
        e = self.e
        e.reset_heap()
        self.values = case['values']
        self.writes, self.hits, self.drops = [], [], []
        self.index, self.items = {}, {}
        # operands: types DS:769F + k, low bytes DS:771F + k, high bytes DS:76DF + k
        for k, (t, w) in enumerate(case['operands'], 1):
            e.set_dsb(0x769F + k, t)
            e.set_dsb(0x771F + k, w & 0xFF)
            e.set_dsb(0x76DF + k, w >> 8)
        view = e.alloc(0x800)
        e.set_dsptr(0x4FB6, view)
        recs = [e.alloc(REC) for _ in case['members']]
        for i, (r, hexrec) in enumerate(zip(recs, case['members'])):
            b = bytearray(bytes.fromhex(hexrec))
            nxt = recs[i + 1] if i + 1 < len(recs) else (0, 0)
            struct.pack_into('<HH', b, 0x189, nxt[1], nxt[0])
            struct.pack_into('<HH', b, 0x14D, 0, 0)
            struct.pack_into('<HH', b, 0xF2, 0, 0)
            prev = (0, 0)
            weights = case['items'][i]
            its = [e.alloc(0x3F) for _ in weights]
            for j in reversed(range(len(its))):
                ib = bytearray(0x3F)
                struct.pack_into('<H', ib, 0x37, weights[j])
                struct.pack_into('<HH', ib, 0x2A, prev[1], prev[0])
                e.wb(its[j][0] * 16, ib)
                self.items[its[j]] = (i, j)
                prev = its[j]
            struct.pack_into('<HH', b, 0x14D, prev[1], prev[0])
            e.wb(r[0] * 16, b)
            self.index[r] = i
        head = recs[0] if recs else (0, 0)
        e.set_dsptr(0x6524, head)
        cur = recs[case['current']] if recs else (0, 0)
        e.set_dsptr(0x6520, cur)
        e.wb(view[0] * 16 + 0x67C, struct.pack('<H', len(recs)))
        e.set_dsw(0x47F0, case['seed'] & 0xFFFF)
        e.set_dsw(0x47F2, case['seed'] >> 16)
        e.call(HANDLER[case['op']])
        out = dict(case)
        out['writes'] = self.writes
        out['hits'] = self.hits
        out['drops'] = self.drops
        out['after'] = [e.rb(r[0] * 16, REC).hex() for r in recs]
        out['seed_after'] = e.dsw(0x47F0) | e.dsw(0x47F2) << 16
        out['current_after'] = self.index.get(e.dsptr(0x6520), -1)
        return out


def record(rng, op):
    b = bytearray(rng.randrange(256) for _ in range(REC))
    if op == 'SPELL':
        for i in range(0x1E, 0x84):
            b[i] = rng.choice([0, 0, 0, rng.randrange(1, 40)])
    if op == 'DAMAGE':
        b[0x195] = 0
        b[0x196] = 1
        b[0x1A4] = 255  # a hit never kills, so a C# replay that applies hits sees the same targets
    if op == 'PARTYSTR':
        b[0x74] = rng.choice([7, 7, rng.randrange(8)])
        for i in range(0x109, 0x111):
            b[i] = rng.choice([0, 0, rng.randrange(1, 12)])
        b[0xE6] = rng.randrange(12)
    if op == 'PSURPRISE':
        b[0x75] = rng.randrange(13)
    return bytes(b)


def cases(n, seed=6403):
    rng = random.Random(seed)
    out = []
    ops = list(HANDLER)
    for k in range(n):
        op = ops[k % len(ops)]
        count = rng.randrange(1, 7)
        c = {'op': op, 'seed': rng.randrange(1 << 32), 'current': rng.randrange(count)}
        c['members'] = [record(rng, op).hex() for _ in range(count)]
        c['items'] = [[] for _ in range(count)]
        if op == 'PARTYSTR':
            c['operands'] = [(1, DEST)]
            c['values'] = []
        elif op == 'PSURPRISE':
            c['operands'] = [(1, DEST), (1, DEST + 1)]
            c['values'] = []
        elif op == 'CHKPARTY':
            sel = rng.choice([0x809E, 0x80A4 + rng.randrange(8), 0x7CA5, 0x7D1B, rng.randrange(0x10000)])
            c['operands'] = [(1, sel), (0, 0), (1, DEST), (1, DEST + 1), (1, DEST + 2), (1, DEST + 3)]
            c['values'] = [sel, 0]
            c['operands'][1] = (0, 0)
        elif op == 'SPELL':
            c['operands'] = [(0, 0), (1, DEST), (1, DEST + 1)]
            c['values'] = [rng.randrange(1, 40)]
        elif op == 'ROB':
            c['items'] = [[rng.choice([0, 10, 24, 25, 200, 255, 256, 1000]) for _ in range(rng.randrange(5))]
                          for _ in range(count)]
            c['operands'] = [(0, 0)] * 3
            c['values'] = [rng.choice([0, 1]), rng.choice([0, 10, 25, 50, 90, 100, rng.randrange(256)]),
                           rng.choice([0, 30, 60, 100, rng.randrange(256)])]
        elif op == 'DAMAGE':
            f = rng.choice([rng.randrange(1, 4), 0x80 | rng.randrange(0x80)])
            t = rng.choice([rng.randrange(256), rng.randrange(8), 0x80 | rng.randrange(8)])
            c['operands'] = [(0, 0)] * 5
            c['values'] = [f, rng.randrange(1, 4), rng.choice([4, 6, 8, 10]), rng.randrange(6), t]
        out.append(c)
    return out


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    n = int(argv[2]) if len(argv) > 2 else 120
    o = PartyOracle(argv[1])
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'cotab', 'opcodes': OPS, 'cases': res}, sys.stdout, indent=None)
    sys.stdout.write('\n')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
