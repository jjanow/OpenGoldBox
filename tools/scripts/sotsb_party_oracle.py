#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: run the party opcodes' own handlers under unicorn on made-up parties.

Usage (run with ``python3 -I``; inputs are untrusted data):
    sotsb_party_oracle.py GAMEDIR [N] > party.json

Handlers (tpov_0050, docs/re/sotsb-party.md): PARTYSTR OVR 0x1F87, CHKPARTY 0x212C, PSURPRISE 0x2507, ROB 0x2FDC,
DAMAGE 0x398D, SPELL 0x3EC5. ADDNPC (0x3E52) loads files and is left to unit tests. A second mode, APPLY, calls
DAMAGE's hit routine tpov_007d:210d (OVR 0xB180, with tpov_0151:2953) on one record with a status 0..7, its HP and a
damage, and records the status, in-play byte and HP after it.

The operand loader tpov_007d:0000 is skipped; the value fetch tpov_007d:0138(k) returns the case's value k; the raw
fetch tpov_007d:06b4 runs on the operand arrays (types DS:8FE9 + k, low bytes DS:9069 + k, high bytes DS:9029 + k);
the writer tpov_007d:0ec7 is logged. DAMAGE's hit routine is logged as (member, damage) and returns; the effect
trigger tpov_0145:0466 returns (no creature carries an effect). ROB's unready tpov_0100:1c0f and item removal
tpov_0151:151b are logged and return. SPELL's debug line tpov_019a:0939 returns. The text routines (START 0x19D0,
0x58B9, 0xBA2E, 0x5E1D, 0x600E) return. The dice tpov_0145:11c6 and the money arithmetic run as they are, on Turbo
Pascal's generator (RandSeed DS:599C).

Output: JSON {"cases": [...]}; each case has the opcode, operands, seed, the member records (hex, 0x1B7 bytes) and
item weights / readied bytes in, and the writes, member records out, unreadied and removed items, hits, DS:67F5 and
the seed after. Nothing from the game is stored: the records are random and the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1B7
HANDLER = {'PARTYSTR': 0x1F87, 'CHKPARTY': 0x212C, 'PSURPRISE': 0x2507, 'ROB': 0x2FDC, 'DAMAGE': 0x398D,
           'SPELL': 0x3EC5}
OPS = {'PARTYSTR': 0x1D, 'CHKPARTY': 0x1E, 'PSURPRISE': 0x22, 'ROB': 0x28, 'DAMAGE': 0x2E, 'SPELL': 0x3B}
APPLY = 0xB180     # tpov_007d:210d
DEST = 0x4B10      # destination cells ($4B00 word region)
NEXT, ITEMS, EFFECTS = 0x19D, 0x161, 0xFB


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
        e.trap_ovr(0x9073, Emu.ret(2))            # operand loader
        e.trap_ovr(0x91AB, self._value)            # value fetch
        e.trap_ovr(0x9F3A, self._write)            # writer
        e.trap_ovr(APPLY, self._hit)               # DAMAGE's hit (replaced by the APPLY mode's own call)
        e.trap_ovr(0x3624E, Emu.ret(6))            # effect trigger (creature, class)
        e.trap_ovr(0x28D70, self._unready)         # unready (item)
        e.trap_ovr(0x3966C, self._drop)            # item removal (item, character)
        e.trap_ovr(0x43B07, Emu.ret(10))           # SPELL's debug line
        e.trap_ovr(0x38915, Emu.ret(4))            # party list redraw
        for off, n in ((0x19D0, 2), (0x58B9, 18), (0xBA2E, 2), (0x5E1D, 8), (0x600E, 8)):
            e.trap_start(0, off, Emu.ret(n))
        self.apply_mode = False

    def _value(self, e):
        k = e.arg(0) & 0xFF
        e.pop_ret(2, self.values[k - 1] & 0xFFFF)

    def _write(self, e):
        self.writes.append([e.arg(2), e.arg(0)])  # (address, value): the address is pushed first
        e.pop_ret(4)

    def _hit(self, e):
        if self.apply_mode:
            return  # run the routine itself
        off, seg, dmg = e.arg(0), e.arg(2), e.arg(4)  # (damage, creature): the damage is pushed first
        self.hits.append([self.index.get((seg, off), -1), dmg])
        e.pop_ret(6)

    def _unready(self, e):
        off, seg = e.arg(0), e.arg(2)
        self.unready.append(list(self.items[(seg, off)]))
        e.pop_ret(4)

    def _drop(self, e):
        # (item, character): the character is pushed first
        off, seg = e.arg(0), e.arg(2)
        self.drops.append(list(self.items[(seg, off)]))
        e.pop_ret(8)

    def _common(self, case):
        e = self.e
        e.reset_heap()
        self.values = case.get('values', [])
        self.writes, self.hits, self.drops, self.unready = [], [], [], []
        self.index, self.items = {}, {}
        for k, (t, w) in enumerate(case.get('operands', []), 1):
            e.set_dsb(0x8FE9 + k, t)
            e.set_dsb(0x9069 + k, w & 0xFF)
            e.set_dsb(0x9029 + k, w >> 8)
        view = e.alloc(0x800)
        e.set_dsptr(0x67CA, view)
        recs = [e.alloc(REC) for _ in case['members']]
        for i, (r, hexrec) in enumerate(zip(recs, case['members'])):
            b = bytearray(bytes.fromhex(hexrec))
            nxt = recs[i + 1] if i + 1 < len(recs) else (0, 0)
            struct.pack_into('<HH', b, NEXT, nxt[1], nxt[0])
            struct.pack_into('<HH', b, EFFECTS, 0, 0)
            prev = (0, 0)
            effs = case.get('effects', [[]] * len(recs))[i]
            nodes = [e.alloc(9) for _ in effs]
            for j in reversed(range(len(nodes))):
                eb = bytearray(9)
                eb[0] = effs[j]
                struct.pack_into('<HH', eb, 5, prev[1], prev[0])
                e.wb(nodes[j][0] * 16, eb)
                prev = nodes[j]
            struct.pack_into('<HH', b, EFFECTS, prev[1], prev[0])
            prev = (0, 0)
            its = case.get('items', [[]] * len(recs))[i]
            nodes = [e.alloc(0x43) for _ in its]
            for j in reversed(range(len(nodes))):
                weight, readied = its[j]
                ib = bytearray(0x43)
                struct.pack_into('<H', ib, 0x37, weight)
                ib[0x34] = readied
                struct.pack_into('<HH', ib, 0x2A, prev[1], prev[0])
                e.wb(nodes[j][0] * 16, ib)
                self.items[nodes[j]] = (i, j)
                prev = nodes[j]
            struct.pack_into('<HH', b, ITEMS, prev[1], prev[0])
            e.wb(r[0] * 16, b)
            self.index[r] = i
        head = recs[0] if recs else (0, 0)
        e.set_dsptr(0x7D3C, head)
        cur = recs[case['current']] if recs and case['current'] >= 0 else (0, 0)
        e.set_dsptr(0x7D38, cur)
        e.wb(view[0] * 16 + 0x67C, struct.pack('<H', case.get('size', len(recs))))
        e.set_dsw(0x599C, case['seed'] & 0xFFFF)
        e.set_dsw(0x599E, case['seed'] >> 16)
        e.set_dsb(0x67E7, 0)  # game mode: not combat
        e.set_dsb(0x67EF, 0)
        e.set_dsb(0x67F5, 0xEE)
        e.set_dsb(0x7DD5, 0)
        return recs

    def run(self, case):
        e = self.e
        recs = self._common(case)
        if case['op'] == 'APPLY':
            self.apply_mode = True
            e.call(APPLY, [case['damage'], recs[0][0], recs[0][1]])
            self.apply_mode = False
        else:
            e.call(HANDLER[case['op']])
        out = dict(case)
        out['writes'] = self.writes
        out['hits'] = self.hits
        out['drops'] = self.drops
        out['unready'] = self.unready
        out['after'] = [e.rb(r[0] * 16, REC).hex() for r in recs]
        out['seed_after'] = e.dsw(0x599C) | e.dsw(0x599E) << 16
        out['current_after'] = self.index.get(e.dsptr(0x7D38), -1)
        out['killed'] = e.dsb(0x67F5)
        return out


def record(rng, op):
    b = bytearray(rng.randrange(256) for _ in range(REC))
    if op == 'SPELL':
        for i in range(0x1E, 0x70):
            b[i] = rng.choice([0, 0, 0, rng.randrange(1, 40)])
    if op == 'DAMAGE':
        b[0x1A6] = rng.choice([0, 0, 0, 1, 6, 7])
        b[0x1A7] = rng.choice([0, 1, 1, 1])
        b[0x1B5] = 255
    if op in ('PARTYSTR', 'CHKPARTY'):
        b[0x6B] = rng.choice([6, 6, rng.randrange(8)])
        for i in range(0x111, 0x11F):
            b[i] = rng.choice([0, 0, rng.randrange(1, 12), rng.randrange(256)])
        b[0xEF] = rng.choice([rng.randrange(12), rng.randrange(256)])
    if op == 'PSURPRISE':
        b[0x6C] = rng.randrange(13)
    return bytes(b)


def cases(n, seed=6404):
    rng = random.Random(seed)
    out = []
    ops = list(HANDLER) + ['APPLY']
    for k in range(n):
        op = ops[k % len(ops)]
        count = rng.randrange(1, 7)
        c = {'op': op, 'seed': rng.randrange(1 << 32), 'current': rng.randrange(count)}
        c['members'] = [record(rng, op).hex() for _ in range(count)]
        if op == 'PARTYSTR':
            c['operands'] = [(1, DEST)]
        elif op == 'PSURPRISE':
            c['operands'] = [(1, DEST), (1, DEST + 1)]
        elif op == 'CHKPARTY':
            sel = rng.choice([0, 0x7C19, 0x7C72, 0x7C9F, 0x7CA5 + rng.randrange(8),
                              rng.choice([0x7CC9, 0x7CCA, 0x7CCB, 0x7CCC, 0x7CCF, 0x7CD0]),
                              rng.choice([0x7CC9, 0x7CCA, 0x7CCB, 0x7CCC, 0x7CCF, 0x7CD0]),
                              0x7D1B, rng.randrange(0x10000)])
            v2 = rng.choice([0, 1, 3, rng.randrange(256)])
            typ = rng.choice([1, 1, 0])
            c['operands'] = [(typ, sel), (0, 0), (1, DEST), (1, DEST + 1), (1, DEST + 2), (1, DEST + 3)]
            c['values'] = [sel, v2]
            c['effects'] = [[rng.choice([1, 2, 3, 0x30, v2 & 0xFF]) for _ in range(rng.randrange(3))]
                            for _ in range(count)]
        elif op == 'SPELL':
            c['operands'] = [(0, 0), (1, DEST), (1, DEST + 1)]
            c['values'] = [rng.randrange(1, 40)]
            if rng.randrange(10) == 0:
                c['members'], c['current'] = [], -1
        elif op == 'ROB':
            c['items'] = [[[rng.choice([0, 10, 24, 25, 200, 255, 256, 1000]), rng.choice([0, 0, 1])]
                           for _ in range(rng.randrange(5))] for _ in range(count)]
            c['operands'] = [(0, 0)] * 3
            c['values'] = [rng.choice([0, 1]), rng.choice([0, 10, 25, 50, 90, 100, rng.randrange(256)]),
                           rng.choice([0, 30, 60, 100, rng.randrange(256)])]
        elif op == 'DAMAGE':
            f = rng.choice([rng.randrange(1, 4), 0x80 | rng.randrange(0x80)])
            t = rng.choice([rng.randrange(256), rng.randrange(8), 0x80 | rng.randrange(8)])
            c['operands'] = [(0, 0)] * 5
            c['values'] = [f, rng.randrange(1, 4), rng.choice([4, 6, 8, 10]), rng.randrange(6), t]
            c['size'] = count
        elif op == 'APPLY':
            b = bytearray(bytes.fromhex(c['members'][0]))
            b[0x1A6] = rng.randrange(8)
            b[0x1B5] = rng.choice([0, 1, 5, 10, rng.randrange(256)])
            c['members'] = [bytes(b).hex()]
            c['current'] = 0
            c['damage'] = rng.choice([0, 1, 5, 9, 10, 11, 20, rng.randrange(300)])
        out.append(c)
    return out


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    n = int(argv[2]) if len(argv) > 2 else 140
    o = PartyOracle(argv[1])
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'opcodes': OPS, 'cases': res}, sys.stdout,
              indent=None)
    sys.stdout.write('\n')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
