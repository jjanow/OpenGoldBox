#!/usr/bin/env python3
"""Champions of Krynn v1.2: run LOADMON, CLRMON and TREASURE's own handlers under unicorn (por_emu.py) on made-up
monsters and treasure.

Usage: python3 -P -E cok_ecl_monster_oracle.py GAMEDIR [N] > monster.json

Handlers (tpov_003e, GAME.OVR base 0x96C; docs/re/cok-ecl.md sections 7.4, 7.12, 7.14): LOADMON :0465, CLRMON :12fe,
TREASURE :1d21.

Traps: the operand loader tpov_004e:0032 is skipped and the value fetch :0168(k) answers the case's value k. LOADMON's
monster loader tpov_004e:0437 hands back the case's record, item list (0x3F bytes, next +0x2A) and effect list
(9 bytes, next +5); the combat icon load tpov_011f:01d0 is logged. TREASURE's block reader root:724e hands back the
case's block (n · 0x3F bytes; n = 0 is the empty block), the halt root:6140 ends the run (logged), the item maker
tpov_00b3:1039(buffer, type) is logged and fills the buffer with a made-up pattern of the type, the naming pass
tpov_00e6:0488 is logged (item index). GetMem (root:a69f) answers from the oracle's heap, FreeMem (root:a6b4) is logged.
The dice tpov_00db:1216 run as they are, on Turbo Pascal's generator (RandSeed DS:43AE).

Output: JSON {"cases": [...]}: per case the kind, values and inputs; out: the records appended after the party head
(record bytes with the pointer fields zeroed, item and effect bytes with their next pointers zeroed), the treasure list
(head first), money, DS:43BE, DS:72EB, DS:8851, DS:8859, DS:4B43 (script PC, "tick"), icon / maker / naming / free calls, halt, seed after.
Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu, SENT_SEG  # noqa: E402
from unicorn.x86_const import UC_X86_REG_CS, UC_X86_REG_DX, UC_X86_REG_IP  # noqa: E402

REC, ITEM, EFF = 0x199, 0x3F, 9
U3E, U4E, U11F, UB3, UE6 = 0x96C, 0x8A41, 0x4069A, 0x2B8F2, 0x365A6
HANDLER = {'LOADMON': 0x0465, 'CLRMON': 0x12FE, 'TREASURE': 0x1D21}
CUR, HEAD, GLOBALS, SEED = 0x6096, 0x609A, 0x4B28, 0x43AE
COUNT, SLOT, LOADED, UNDEAD, TICK, MONEY, TLIST = 0x43BE, 0x72EB, 0x8851, 0x8859, 0x4B43, 0x6B0C, 0x6B28
REC_PTRS = (0xE3, 0xE4, 0xE5, 0xE6, 0x143, 0x144, 0x145, 0x146, 0x17F, 0x180, 0x181, 0x182)


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


class MonsterOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(start, ovr)
        e.trap_ovr(U4E + 0x0032, Emu.ret(2))
        e.trap_ovr(U4E + 0x0168, self._value)
        e.trap_ovr(U4E + 0x0437, self._loader)
        e.trap_ovr(U11F + 0x01D0, self._icon)
        e.trap_ovr(UB3 + 0x1039, self._make)
        e.trap_ovr(UE6 + 0x0488, self._name)
        e.trap_start(0, 0x724E, self._block)
        e.trap_start(0, 0x6140, self._halt)
        e.trap_start(0, 0x5B7C, Emu.ret(8))
        e.trap_start(0, 0xA69F, self._getmem)
        e.trap_start(0, 0xA6B4, self._freemem)

    # ---- traps ----
    def _value(self, e):
        e.pop_ret(2, self.values[(e.arg(0) & 0xFF) - 1] & 0xFFFF)

    def _getmem(self, e):
        p = e.alloc(e.arg(0))
        e.pop_ret(2, p[1])
        e.uc.reg_write(UC_X86_REG_DX, p[0])

    def _freemem(self, e):
        self.frees.append(e.arg(4))
        e.pop_ret(6)

    def _chain(self, nodes, size, nxt):
        """Allocate a list of nodes (bytes) linked through next offset nxt; return the head pointer."""
        ptrs = [self.e.alloc(size) for _ in nodes]
        for i, (p, b) in enumerate(zip(ptrs, nodes)):
            b = bytearray(b)
            n = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            struct.pack_into('<HH', b, nxt, n[1], n[0])
            self.e.wb(lin(p), b)
        return ptrs[0] if ptrs else (0, 0)

    def _loader(self, e):
        c = self.case
        rec = e.alloc(REC)
        e.wb(lin(rec), bytes.fromhex(c['monster']))
        items = self._chain([bytes.fromhex(h) for h in c['monster_items']], ITEM, 0x2A)
        effs = self._chain([bytes.fromhex(h) for h in c['monster_effects']], EFF, 5)
        # the loader's record carries its lists (+0x143 items, +0xE3 effects), as the ones it hands back
        e.wb(lin(rec) + 0x143, struct.pack('<HH', items[1], items[0]))
        e.wb(lin(rec) + 0xE3, struct.pack('<HH', effs[1], effs[0]))
        for argoff, p in ((8, rec), (4, items), (0, effs)):  # pushed: id, &record, &items, &effects
            e.wb(e.arg(argoff + 2) * 16 + e.arg(argoff), struct.pack('<HH', p[1], p[0]))
        self.loads.append(e.arg(12) & 0xFF)
        e.pop_ret(14)

    def _icon(self, e):
        name = e.rb(e.arg(6) * 16 + e.arg(4), 13)  # stack: slot, picture, name
        self.icons.append([e.arg(0) & 0xFF, e.arg(2) & 0xFF, name[1:1 + name[0]].hex()])
        e.pop_ret(8)

    def _block(self, e):
        c = self.case
        data = b''.join(bytes.fromhex(h) for h in c['block'])
        p = e.alloc(max(len(data), 1))
        e.wb(lin(p), data)
        e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', p[1], p[0]))  # pushed: names, k, &size, &pointer
        e.wb(e.arg(6) * 16 + e.arg(4), struct.pack('<H', len(data)))
        self.blocks.append(e.arg(8) & 0xFF)
        e.pop_ret(18)

    def _halt(self, e):
        self.halted = True
        e.uc.reg_write(UC_X86_REG_CS, SENT_SEG)
        e.uc.reg_write(UC_X86_REG_IP, 0)

    def _make(self, e):
        t = e.arg(4) & 0xFF  # stack: buffer, type
        self.made.append(t)
        b = bytes(((t * 7 + i * 13 + len(self.made)) & 0xFF) for i in range(ITEM))
        e.wb(e.arg(2) * 16 + e.arg(0), b)
        e.pop_ret(6)

    def _name(self, e):
        p = (e.arg(6), e.arg(4))
        self.names.append(self.tindex.get(p, -1))
        e.pop_ret(16)

    # ---- run ----
    def _list(self, head, size, nxt):
        out = []
        while head != (0, 0) and len(out) < 200:
            b = bytearray(self.e.rb(lin(head), size))
            n = struct.unpack_from('<HH', b, nxt)
            b[nxt:nxt + 4] = bytes(4)
            out.append((head, bytes(b)))
            head = (n[1], n[0])
        return out

    def run(self, case):
        e = self.e
        e.reset_heap()
        self.case = case
        self.values = case['values']
        self.loads, self.icons, self.blocks, self.made, self.names, self.frees = [], [], [], [], [], []
        self.halted = False
        g = e.alloc(0x800)
        e.set_dsptr(GLOBALS, g)
        e.wb(lin(g) + 0x3E8, struct.pack('<H', case.get('level', 0)))
        # the party: one record (the head), the current record
        party = e.alloc(REC)
        e.wb(lin(party), bytes(REC))
        e.set_dsptr(HEAD, party)
        e.set_dsptr(CUR, party)
        for off, key in ((COUNT, 'count'), (SLOT, 'slot'), (LOADED, 'loaded'), (UNDEAD, 'undead'), (TICK, 'tick')):
            e.set_dsb(off, case[key])
        for i, m in enumerate(case['money']):
            e.wb(e.ds(MONEY + 4 * i), struct.pack('<I', m))
        thead = self._chain([bytes.fromhex(h) for h in case['treasure']], ITEM, 0x2A)
        e.set_dsptr(TLIST, thead)
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        if case['kind'] == 'TREASURE':
            # index the list nodes the naming pass meets: walk after the run instead (nodes are new allocations)
            pass
        self.tindex = {}
        orig_name = self._name

        def name_after(em):
            # number the node by its place in the list at this moment (head = 0)
            head = e.dsptr(TLIST)
            k, p = 0, head
            while p != (0, 0) and p != (em.arg(10), em.arg(8)):  # stack: 4 flags, item, current
                n = struct.unpack('<HH', e.rb(lin(p) + 0x2A, 4))
                p, k = (n[1], n[0]), k + 1
            self.names.append(k if p != (0, 0) else -1)
            em.pop_ret(16)
        e.trap_ovr(UE6 + 0x0488, name_after)
        e.call(U3E + HANDLER[case['kind']])
        e.trap_ovr(UE6 + 0x0488, orig_name)
        out = dict(case)
        recs = []
        for p, b in self._list(e.dsptr(HEAD), REC, 0x17F)[1:]:
            b = bytearray(b)
            items = [h.hex() for _, h in self._list(tuple(reversed(struct.unpack_from('<HH', b, 0x143))), ITEM, 0x2A)]
            effs = [h.hex() for _, h in self._list(tuple(reversed(struct.unpack_from('<HH', b, 0xE3))), EFF, 5)]
            for o in REC_PTRS:
                b[o] = 0
            recs.append({'record': bytes(b).hex(), 'items': items, 'effects': effs})
        out.update(appended=recs, loads=self.loads, icons=self.icons, blocks=self.blocks, made=self.made,
                   names=self.names, frees=self.frees, halted=self.halted)
        out['treasure_after'] = [h.hex() for _, h in self._list(e.dsptr(TLIST), ITEM, 0x2A)]
        out['money_after'] = [struct.unpack('<I', e.rb(e.ds(MONEY + 4 * i), 4))[0] for i in range(7)]
        for off, key in ((COUNT, 'count'), (SLOT, 'slot'), (LOADED, 'loaded'), (UNDEAD, 'undead'), (TICK, 'tick')):
            out[key + '_after'] = e.dsb(off)
        out['seed_after'] = e.dsw(SEED) | e.dsw(SEED + 2) << 16
        out['current_restored'] = e.dsptr(CUR) == party
        return out


def rnd(rng, n):
    return bytes(rng.randrange(256) for _ in range(n))


def monster(rng):
    b = bytearray(rnd(rng, REC))
    b[0x18A] = rng.choice([1, 1, 1, 0, 2])
    for o in (0x197, 0x62):
        b[o] = rng.choice([0, 1, 2, 3, rng.randrange(256), rng.randrange(256), 200, 255])
    b[0xDA] = rng.choice([0, 0, rng.randrange(1, 256)])
    return bytes(b).hex()


def cases(n, seed=9173, deep=60):
    """n mixed cases, then `deep` TREASURE cases with k = 0xFE (126 random items each), so every leaf of the
    type table is rolled many times."""
    rng = random.Random(seed)
    out = []
    kinds = ['LOADMON', 'LOADMON', 'TREASURE', 'TREASURE', 'CLRMON']
    for k in range(n + deep):
        kind = kinds[k % len(kinds)] if k < n else 'TREASURE'
        c = {'kind': kind, 'seed': rng.randrange(1 << 32),
             'count': rng.choice([0, 0, 3, 10, 60, 61, 62, 63, 64]), 'slot': rng.choice([8, 9, 12, 200]),
             'loaded': rng.randrange(2), 'undead': rng.choice([0, 1, 2, 3, 255]), 'tick': rng.randrange(256),
             'money': [rng.choice([0, rng.randrange(1 << 32)]) for _ in range(7)],
             'treasure': [rnd(rng, ITEM).hex() for _ in range(rng.choice([0, 0, 1, 2]))],
             'monster': '', 'monster_items': [], 'monster_effects': [], 'block': []}
        if kind == 'LOADMON':
            c['level'] = rng.choice([0, 1, 2, 3, 4, 5, 6, rng.randrange(0x10000)])
            c['monster'] = monster(rng)
            c['monster_items'] = [rnd(rng, ITEM).hex() for _ in range(rng.choice([0, 1, 2, 3]))]
            c['monster_effects'] = [rnd(rng, EFF).hex() for _ in range(rng.choice([0, 1, 2]))]
            hi = rng.choice([0, 0, 0, rng.randrange(1, 256) << 8])  # high bytes: the handler keeps the low byte
            c['values'] = [hi | rng.randrange(1, 200), hi | rng.choice([0, 1, 2, 3, 5, 8]), hi | rng.randrange(256)]
        elif kind == 'TREASURE':
            item = rng.choice([0x80 + rng.randrange(0, 9), 0x80 + rng.randrange(0, 9), 0xFF, rng.randrange(0x80)])
            if k >= n:
                item = 0xFE
            elif rng.randrange(8) == 0:
                item |= rng.randrange(1, 256) << 8
            if item < 0x80:
                c['block'] = [rnd(rng, ITEM).hex() for _ in range(rng.choice([0, 1, 1, 2, 3]))]
            c['values'] = [rng.choice([0, rng.randrange(0x10000)]) for _ in range(7)] + [item]
        else:
            c['values'] = []
        out.append(c)
    return out


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    n = int(argv[2]) if len(argv) > 2 else 200
    o = MonsterOracle(argv[1])
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'cok', 'cases': res}, sys.stdout, indent=None)
    sys.stdout.write('\n')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
