#!/usr/bin/env python3
"""CoK v1.2's handlers tpov_0065:1dc5 (id 67, loses weapon, with its blow weapon tpov_0065:13a9) and :23a4 (id 71,
reflects the spell) and the effect removal tpov_00db:01e9 under emulation (cok_oracle.py), for CokEffectsD8Tests (s221
lane D7b; docs/re/cok-effects.md section 2):

    python3 -P -E cok_effects_d8_oracle.py [GAMEDIR] OUT.json

The combat map and records are laid as cok_effects_d7_oracle.py does (record 0 the current creature DS:6096).
- 13a9: the striker's readied weapon +0x147 and ammunition slots +0x173 / +0x177 (far pointers to 0x3F-byte items, or
  nil), the item table byte DS:5894 + 16 * type set by the case; tpov_00e6:3111 runs for real. Out: which item.
- 1dc5: handler (cell -> carrier record 1); the striker is record 0. The roll tpov_00db:1216 is the case's; the distance
  tpov_00e6:2888, 13a9, the heap and the copy run for real; trapped and logged: the line tpov_00e6:1883, the ready /
  unready tpov_00a8:1ea7 (OVR 0x28C12), the unlink tpov_00e6:1697; the panel :0af6 does nothing. DS:6B33 and DS:6B96
  from the case; the held list DS:609E empty or one node. Out: the calls, the held list (item bytes, owner), +0x147.
- 23a4: handler (cell -> carrier record k); DS:6B33 a spell (its table byte DS:31B9 + 16 * spell read, not set), the
  roll the case's, the list DS:6FEA from the case. Trapped: the line, the sound :1b5b, the bolt :1ba6. Out: the calls,
  the list, the aim, the cell (the caller's var creature).
- 01e9: (node nil, id, creature): the creature's chain +0xE3 of 9-byte records (id, -, -, -, flag, next) from the case;
  trapped: the handler call tpov_00db:01a8 (logged: id, removed, node index) and the recount :1743 (logged: mode).
  Out: the calls, the chain left (node indices).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_effects_d7_oracle import Oracle as D7, UDB, UE6, retf_bytes  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

U65 = 0x10BE8
UNREADY = 0x28C12
ITEMTAB, SPELLTAB, SPELL, THROES, HELD = 0x5894, 0x31B9, 0x6B33, 0x6B96, 0x609E
TCOUNT, AIMX, AIMY = 0x6FEA, 0x710F, 0x7110
EFFECTS = 0xE3
IDS = [0x0E, 0x0C, 0x26, 0x92, 0x4E, 0x05, 0x10, 0x21, 0x0E, 0x26]


class Oracle(D7):
    def __init__(self, game):
        super().__init__(game)
        for off, name in {UDB + 0x1216: 'roll', UNREADY: 'unready', UE6 + 0x1697: 'unlink', UDB + 0x01A8: 'handler',
                          UDB + 0x1743: 'recount', UE6 + 0x1B5B: 'sound', UE6 + 0x1BA6: 'bolt2'}.items():
            self.e.trap_ovr(off, self.make8(name, retf_bytes(self.ovr, off)))
        self.e.traps[self.e.unit_linear(UDB + 0x01E9)[0]] = None   # D7's trap: here the removal runs
        self.e.trap_start(0, 0xA69F, self.getmem)                   # System GetMem: the private arena
        self.e.trap_start(0, 0xA6B4, self.freemem)                  # System FreeMem: logged
        self.nodes = []
        self.items = []

    def getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        self.calls.append(['getmem', e.arg(0)])
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def freemem(self, e):
        self.calls.append(['freemem', e.arg(0), self.node_of(e.arg(4), e.arg(2))])
        e.pop_ret(6)

    def make8(self, name, nbytes):
        def trap(e):
            w = [e.arg(k) for k in range(0, nbytes, 2)]
            ret = 0
            if name == 'roll':
                ret = self.rolls.pop(0)
                self.calls.append(['roll', w[0] & 0xFF, w[1] & 0xFF, ret])
            elif name == 'unready':
                self.calls.append(['unready', self.item_of(w[1], w[0])])
            elif name == 'unlink':
                self.calls.append(['unlink', self.item_of(w[1], w[0]), self.who(w[3], w[2])])
            elif name == 'handler':
                # 01a8 in Ghidra's order: removed, node (off, seg), var creature (off, seg), id
                self.calls.append(['handler', w[5] & 0xFF, self.node_of(w[2], w[1]), w[0] & 0xFF])
            elif name == 'recount':
                self.calls.append(['recount', w[0] & 0xFF, self.who(w[2], w[1])])
            elif name == 'sound':
                self.calls.append(['sound', w[0] & 0xFF])
            e.pop_ret(nbytes, ret)
        return trap

    def item_of(self, seg, off):
        return self.items.index((seg, off)) if (seg, off) in self.items else -1

    def node_of(self, seg, off):
        return self.nodes.index((seg, off)) if (seg, off) in self.nodes else -1

    def rec(self, i):
        seg, off = self.ptrs[i]
        return seg * 16 + off

    def put_ptr(self, lin, p):
        self.e.wb(lin, struct.pack('<HH', p[1], p[0]) if p else bytes(4))

    def get_ptr(self, lin):
        off, seg = struct.unpack('<HH', self.e.rb(lin, 4))
        return seg, off

    def arm(self, rng, t):
        """The striker's (record 0) weapon and ammunition: items 0..2, each a 0x3F-byte block or nil."""
        e = self.e
        self.items = []
        items = []
        for k in range(3):
            if k > 0 and rng.random() < 0.3 or k == 0 and rng.random() < 0.1:
                items.append(None)
                self.items.append(None)
                continue
            b = bytearray(rng.randrange(256) for _ in range(0x3F))
            b[0x2E] = rng.choice([6, 6, rng.randrange(0x80)])
            b[0x31] = rng.choice([0x79, 0x79, 0, rng.randrange(256)])
            b[0x36] = rng.choice([0, 0, 0, 1])
            p = e.alloc(0x40)
            e.wb(p[0] * 16 + p[1], bytes(b))
            items.append(b.hex())
            self.items.append(p)
            flags = rng.choice([0, 0x10, 0x18, 0x19, 0x98, 0x89, 0x0A, 0x08, rng.randrange(256)])
            e.wb(e.ds(ITEMTAB + 16 * b[0x2E]), bytes([flags]))
        for k, lin in enumerate((0x147, 0x173, 0x177)):
            self.put_ptr(self.rec(0) + lin, self.items[k])
        t['items'] = items
        t['flags'] = [self.e.dsb(ITEMTAB + 16 * bytes.fromhex(i)[0x2E]) if i else None for i in items]

    def trial(self, rng, kind):
        e = self.e
        self.rng = rng
        self.calls = []
        self.rolls = []
        self.saves = []
        t = self.lay(rng)
        t['kind'] = kind
        n = len(t['places'])
        if kind == '13a9':
            self.arm(rng, t)
            ax, dx = e.call(U65 + 0x13A9, [self.ptrs[0][0], self.ptrs[0][1]])
            t['out'] = dict(item=self.item_of(dx, ax) if (dx, ax) != (0, 0) else None)
            return t
        cell, _ = e.alloc(4)
        if kind == '1dc5':
            self.arm(rng, t)
            # the carrier: mostly the record nearest the striker, so the distance test passes often enough
            pl = t['places']
            near = min(range(1, n), key=lambda i: max(abs(pl[i][0] - pl[0][0]), abs(pl[i][1] - pl[0][1])))
            carrier = near if rng.random() < 0.8 else rng.randrange(1, n)
            t['carrier'] = carrier
            t['roll'] = rng.randint(1, 20)
            self.rolls = [t['roll']]
            t['spell'] = rng.choice([0, 0, 0, 5])
            t['throes'] = rng.choice([0, 0, 0, 1])
            e.set_dsb(SPELL, t['spell'])
            e.set_dsb(THROES, t['throes'])
            dex = rng.choice([3, 10, 15, 18, 20, 25])
            e.wb(self.rec(0) + 0x17, bytes([dex]))
            t['dex'] = dex
            held = None
            if rng.random() < 0.4:
                held = bytes(rng.randrange(256) for _ in range(0x3F))
                p = e.alloc(0x50)
                e.wb(p[0] * 16, held + struct.pack('<HHHH', self.ptrs[2 % n][1], self.ptrs[2 % n][0], 0, 0))
                self.put_ptr(e.ds(HELD), p)
                self.held0 = p
            else:
                self.put_ptr(e.ds(HELD), None)
            t['held'] = held.hex() if held else None
            e.wb(cell * 16, struct.pack('<HH', self.ptrs[carrier][1], self.ptrs[carrier][0]))
            e.call(U65 + 0x1DC5, [cell, 0, 0, 0, 0], limit=50_000_000)
            out = []
            p = self.get_ptr(e.ds(HELD))
            while p != (0, 0):
                lin = p[0] * 16 + p[1]
                owner = self.get_ptr(lin + 0x3F)
                out.append([e.rb(lin, 0x3F).hex(), self.who(*owner)])
                p = self.get_ptr(lin + 0x43)
            w = self.get_ptr(self.rec(0) + 0x147)
            t['out'] = dict(calls=self.calls, held=out, weapon=self.item_of(*w) if w != (0, 0) else None)
            return t
        if kind == '23a4':
            carrier = rng.randrange(1, n)
            t['carrier'] = carrier
            t['roll'] = rng.randint(1, 10)
            if rng.random() < 0.5:
                t['roll'] = 1
            self.rolls = [t['roll']]
            t['spell'] = rng.randrange(1, 0x60)
            e.set_dsb(SPELL, t['spell'])
            t['area'] = e.dsb(SPELLTAB + 16 * t['spell'])
            others = list(range(n))
            rng.shuffle(others)
            listed = others[:rng.randint(0, n)]
            if rng.random() < 0.6 and carrier not in listed:
                listed.insert(rng.randrange(len(listed) + 1), carrier)
            t['listed'] = listed
            e.set_dsb(TCOUNT, len(listed))
            for k, i in enumerate(listed):
                e.wb(e.ds(TCOUNT + 1 + 4 * k), struct.pack('<HH', self.ptrs[i][1], self.ptrs[i][0]))
            e.set_dsb(AIMX, 0x77)
            e.set_dsb(AIMY, 0x77)
            e.wb(cell * 16, struct.pack('<HH', self.ptrs[carrier][1], self.ptrs[carrier][0]))
            e.call(U65 + 0x23A4, [cell, 0, 0, 0, 0], limit=50_000_000)
            off, seg = struct.unpack('<HH', e.rb(cell * 16, 4))
            t['out'] = dict(calls=self.calls, listed=self.listed(), aim=[e.dsb(AIMX), e.dsb(AIMY)],
                            cell=self.who(seg, off))
            return t
        # 01e9: the chain of record k
        k = rng.randrange(n)
        t['who'] = k
        chain = [[rng.choice(IDS), rng.choice([0, 0, 1])] for _ in range(rng.randint(0, 5))]
        self.nodes = [e.alloc(16) for _ in chain]
        for j, (eid, flag) in enumerate(chain):
            nxt = self.nodes[j + 1] if j + 1 < len(chain) else None
            e.wb(self.nodes[j][0] * 16, bytes([eid, 0, 0, 0, flag]) + (struct.pack('<HH', nxt[1], nxt[0]) if nxt else bytes(4)))
        self.put_ptr(self.rec(k) + EFFECTS, self.nodes[0] if chain else None)
        t['chain'] = chain
        t['id'] = rng.choice(IDS + [c[0] for c in chain])
        e.call(UDB + 0x01E9, [self.ptrs[k][0], self.ptrs[k][1], t['id'], 0, 0], limit=50_000_000)
        left = []
        p = self.get_ptr(self.rec(k) + EFFECTS)
        while p != (0, 0) and len(left) < 10:
            left.append(self.node_of(*p))
            p = self.get_ptr(p[0] * 16 + p[1] + 5)
        t['out'] = dict(calls=self.calls, left=left)
        return t


def main():
    args = sys.argv[1:]
    out = args.pop()
    o = Oracle(args[0] if args else None)
    rng = random.Random(2218)
    trials = []
    for kind, count in (('13a9', 200), ('1dc5', 300), ('23a4', 150), ('01e9', 200)):
        trials += [o.trial(rng, kind) for _ in range(count)]
    with open(out, 'w') as f:
        json.dump(dict(source='cok_effects_d8_oracle.py', trials=trials), f, separators=(',', ':'))


if __name__ == '__main__':
    main()
