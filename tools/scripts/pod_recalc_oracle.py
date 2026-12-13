#!/usr/bin/env python3
"""Pools of Darkness v1.10: the four record recalculations run by the program itself (pod_party_emu.py, unicorn) on
made-up 510-byte records, for GoldBox.Core's PodRecalcTests (docs/re/pod-characters.md section 7).

Usage (run with ``python3 -P -E``: ``-I`` hides a user-site unicorn; needs unicorn 2.x; inputs are untrusted data):
    pod_recalc_oracle.py GAMEDIR [N] | gzip -9 > recalc.json.gz

Routines (PoD addresses): the ability recalculation tpov_00e2:186e(record, mode) (modes 0..5; mode 4 the hit-point
recount, which may add or remove effect 0x3E through tpov_00e2:13e5 / :0104), the stat recalculation tpov_00ec:0ebf
(equipment pointers, weights, THAC0, damage, AC, movement), the class recalculation tpov_0102:02f5 (THAC0 base, slots,
known spells, saves, thief skills, usability, unreadying) and the heal tpov_00e2:212c(record, amount, flag). Modes
``abilities``, ``stat``, ``class``, ``load`` (0ebf then 02f5, as the import's tail and the join run them), ``heal``
and ``restore`` (Restoration, spell 102: tpov_00bb:4eb8 on the target DS:AD3B, one drained level back),
N cases each (default 300).

Real: the effect search tpov_00ec:27c1, add :13e5, remove :0104 (GetMem / FreeMem from the emulator's arena). Trapped
and logged: the effect undo dispatch tpov_00e2:00bd (its handler table DS:A7E6 is filled at start-up; not here), as
["undo", id]. A divide error (mode 4 with no class level: tpov_00e2:1b2a) is kept as the case's "fault".

Each case: the record (random bytes, the far pointers 0x143, 0x1A7, 0x1AB-0x1DE, 0x1E3, 0x1E7 null; Str 3-25 and
exceptional Str 0-100, so the strength code tpov_00ec:15e2 never returns its stray stack byte), 0-6 items (63 bytes,
next +0x2A), up to 4 item-table entries poked over the ITEMS table at DS:94D6 ("table"), 0-4 effects (9 bytes, next
+5), the party modifier (global byte 0x1B of DS:87F8's area), DS:880C (5 = in a fight) and the heal's arguments. Output
per case: the record after (the pointer bytes replaced by the equipment slots' item indexes), the items after, the
effects after (next pointers zeroed), the log, AL (heal), DS:8514 and DS:A7D4. The header holds the program's DS
(0x0000-0xFFFF after the ITEMS table is loaded): the fixture is private.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import PodEmu, find  # noqa: E402
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC, ITEM, EFX = 0x1FE, 0x3F, 9
ITEMS_DS = 0x94D6
GETMEM, FREEMEM = (0x825, 0x23F), (0x825, 0x254)
ABIL, STAT, CLASS, HEAL = 'tpov_00e2:186e', 'tpov_00ec:0ebf', 'tpov_0102:02f5', 'tpov_00e2:212c'
RESTORE = 'tpov_00bb:4eb8'
NULLED = [(0x143, 4), (0x1A7, 4), (0x1AB, 52), (0x1E3, 4), (0x1E7, 4)]


class Oracle:
    def __init__(self, gamedir):
        self.p = p = PodEmu(gamedir)
        self.e = e = p.e
        with open(find(gamedir, 'ITEMS'), 'rb') as f:
            self.items_table = f.read()[:0x800]
        e.wb(e.ds(ITEMS_DS), self.items_table)

        def getmem(em):
            seg, off = em.alloc(em.arg(0))
            em.uc.reg_write(UC_X86_REG_DX, seg)
            em.pop_ret(2, off)
        e.trap_start(*GETMEM, getmem)
        e.trap_start(*FREEMEM, Emu.ret(6))
        p.stub('tpov_00e2:00bd', lambda em: ['undo', em.arg(10) & 0xFF, em.arg(0) & 0xFF])
        self.ds = e.rb(e.ds(0), 0x10000)

    def _chain(self, nodes, size, nxt):
        e = self.e
        head = bytes(4)
        for node in reversed(nodes):
            seg, off = e.alloc(size)
            buf = bytearray(node)
            buf[nxt:nxt + 4] = head
            e.wb(seg * 16 + off, buf)
            head = off.to_bytes(2, 'little') + seg.to_bytes(2, 'little')
        return head

    def _walk(self, head, nxt, size):
        out, addrs = [], []
        off, seg = head
        while (seg or off) and len(out) < 64:
            lin = seg * 16 + off
            b = bytearray(self.e.rb(lin, size))
            addrs.append((off, seg))
            off, seg = struct.unpack_from('<HH', b, nxt)
            b[nxt:nxt + 4] = bytes(4)
            out.append(b.hex())
        return out, addrs

    def run(self, case):
        e, p = self.e, self.p
        e.reset_heap()
        e.wb(e.ds(0), self.ds)
        for t, entry in case['table'].items():
            e.wb(e.ds(ITEMS_DS + 16 * int(t)), bytes.fromhex(entry))
        g = e.alloc(0x400)
        e.wb(g[0] * 16, bytes(0x400))
        e.wb(g[0] * 16 + 0x1B, bytes([case['party_move']]))
        e.set_dsptr(0x87F8, g)
        e.set_dsb(0x880C, case['dsb880c'])
        e.set_dsw(0x8514, 0xEEEE)
        e.set_dsb(0xA7D4, 0xEE)
        data = bytearray(bytes.fromhex(case['record']))
        data[0x1A7:0x1AB] = self._chain([bytes.fromhex(x) for x in case['items']], ITEM, 0x2A)
        data[0x143:0x147] = self._chain([bytes.fromhex(x) for x in case['effects']], EFX, 5)
        rseg, roff = e.alloc(REC)
        lin = rseg * 16
        e.wb(lin, data)
        p.log = []
        out = dict(case)
        mode = case['mode']
        al = None
        try:
            if mode == 'abilities':
                e.call(p.ovr(ABIL), [rseg, 0, case['ability']])
            if mode in ('stat', 'load'):
                e.call(p.ovr(STAT), [rseg, 0])
            if mode in ('class', 'load'):
                e.call(p.ovr(CLASS), [rseg, 0])
            if mode == 'restore':
                e.set_dsptr(0xAD3B, (rseg, 0))
                e.call(p.ovr(RESTORE), [])
            if mode == 'heal':
                al = e.call(p.ovr(HEAL), [rseg, 0, case['amount'], case['flag']])[0] & 0xFF
        except RuntimeError as x:
            out['fault'] = str(x).split(' (')[0]
            return out
        after = bytearray(e.rb(lin, REC))
        items, iaddrs = self._walk(struct.unpack_from('<HH', after, 0x1A7), 0x2A, ITEM)
        effects, _ = self._walk(struct.unpack_from('<HH', after, 0x143), 5, EFX)
        eq = {}
        for k in range(13):
            q = struct.unpack_from('<HH', after, 0x1AB + 4 * k)
            if q != (0, 0):
                eq[str(k)] = iaddrs.index(q)
        for off, size in NULLED:
            after[off:off + size] = bytes(size)
        out['after'] = after.hex()
        out['equipment'] = eq
        out['items_after'] = items
        out['effects_after'] = effects
        out['log'] = p.log
        out['al'] = al
        out['ds8514'] = e.dsw(0x8514)
        out['dsa7d4'] = e.dsb(0xA7D4)
        return out


EFFECT_IDS = [0x26, 0x71, 0x0C, 0x0E, 0x44, 0x3E, 0x27, 0x2A, 0x4A]


def cases(n, mode, seed):
    rng = random.Random(seed)
    out = []
    for i in range(n):
        r = bytearray(rng.randrange(256) for _ in range(REC))
        for off, size in NULLED:
            r[off:off + size] = bytes(size)
        r[0x11] = rng.choice([rng.randrange(3, 19), 18, 18, rng.randrange(3, 26)])      # Str
        r[0x1C] = rng.choice([0, rng.randrange(0, 101), 100])                            # exceptional Str
        r[0x10] = rng.choice([r[0x11], rng.randrange(3, 26), 18])                         # permanent Str
        r[0x1D] = rng.choice([0, rng.randrange(0, 101), 100])
        for o in (0x12, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1B):
            r[o] = rng.choice([rng.randrange(3, 26), rng.randrange(3, 19), rng.randrange(0, 26), rng.randrange(256)])
        r[0xAD] = rng.choice([rng.randrange(0, 7), 5, 5, rng.randrange(256)])          # race
        none = rng.random() < 0.04
        for k in range(7):
            r[0x151 + k] = 0 if none else rng.choice([0, 0, 0, rng.randrange(1, 19), rng.randrange(1, 31),
                                                      rng.randrange(1, 13), 0xFF, rng.randrange(256)])
            r[0x158 + k] = rng.choice([0, 0, 0, 0, rng.randrange(1, 19), rng.randrange(256)])
        if not none and not any(r[0x151:0x158]) and rng.random() < 0.9:
            r[0x151 + rng.randrange(7)] = rng.randrange(1, 20)
        r[0x138] = rng.choice([0, rng.randrange(0, 19), rng.randrange(256)])
        r[0x139] = rng.choice([0, rng.randrange(0, 19), rng.randrange(256)])
        r[0x1EF] = rng.choice([0, 0, 1, 0xFF, rng.randrange(256)])                       # hostile
        r[0x1ED] = rng.choice([0, 1, 4, 5, rng.randrange(0, 8), rng.randrange(256)])     # status
        r[0x1EE] = rng.choice([0, 1, rng.randrange(256)])                                # in play
        if rng.random() < 0.5:
            r[0x1FC] = rng.randrange(r[0xB2] + 1)
        for k in range(3):                                                               # money words 0x14B..
            r[0x14B + 2 * k:0x14D + 2 * k] = rng.choice([0, rng.randrange(100), rng.randrange(0x10000)]
                                                        ).to_bytes(2, 'little')
        types = [rng.randrange(128) for _ in range(4)] + [0x1E, 0x0C, 0x4A, rng.choice([0x12, 0x13, 0x16, 0x1A]),
                                                          rng.randrange(128)]
        table = {}
        for t in rng.sample(types, rng.choice([0, 2, 4])):
            ent = bytearray(rng.randrange(256) for _ in range(16))
            ent[0] = rng.choice([0, 0, 1, 2, 2, 3, 7, 9, 9, rng.randrange(4, 9), rng.randrange(10, 14), rng.randrange(256)])
            ent[1] = rng.choice([0, 1, 2, rng.randrange(256)])
            ent[6] = rng.choice([0, 0x80, 0x80 | rng.randrange(1, 10), rng.randrange(256)])
            ent[13] = rng.choice([0xFF, rng.randrange(256), 0])
            ent[14] = rng.choice([0, 1, 2, 4, 6, 0x80, 0x84, rng.randrange(256)])
            table[str(t)] = ent.hex()
        items = []
        for _ in range(rng.choice([0, 1, 2, 3, 4, 6])):
            it = bytearray(rng.randrange(256) for _ in range(ITEM))
            it[0x2A:0x2E] = bytes(4)
            it[0x2E] = rng.choice(types)
            it[0x32] = rng.choice([0, 0, 1, 2, 3, 0xFF, rng.randrange(256)])
            it[0x33] = rng.choice([0, rng.randrange(10), rng.randrange(256)])
            it[0x34] = rng.choice([0, 1, 1, 1, rng.randrange(256)])
            it[0x36] = rng.choice([0, 0, 1, rng.randrange(256)])
            it[0x37:0x39] = rng.choice([rng.randrange(0x97), rng.randrange(0x97, 400), rng.randrange(400, 0x10000),
                                        rng.randrange(50)]).to_bytes(2, 'little')
            it[0x39] = rng.choice([0, 0, 1, 2, rng.randrange(256)])
            it[0x3D] = rng.choice([0, 1, 2, 3, 4, 5, 6, rng.randrange(256)])
            it[0x3E] = rng.choice([0, 0, 0x81, 0x83, 0x85, 0x86, 0x80, 0x80 | rng.randrange(128), rng.randrange(256)])
            items.append(it.hex())
        effects = []
        for _ in range(rng.choice([0, 0, 1, 2, 3, 4])):
            ef = bytearray(rng.randrange(256) for _ in range(EFX))
            ef[0] = rng.choice(EFFECT_IDS + [rng.randrange(256)])
            ef[3] = rng.choice([rng.randrange(1, 0x6C), rng.randrange(0x66, 0x6F), rng.randrange(256)])
            ef[4] = rng.choice([0, 0, 1, rng.randrange(256)])
            ef[5:9] = bytes(4)
            effects.append(ef.hex())
        c = {'mode': mode, 'record': r.hex(), 'items': items, 'table': table, 'effects': effects,
             'party_move': rng.choice([0, 0, 1, 2, 0xFF, 0xFE, rng.randrange(256)]),
             'dsb880c': rng.choice([0, 0, 5, rng.randrange(256)])}
        if mode == 'abilities':
            c['ability'] = [0, 0, 4, 4, 4, 1, 2, 3, 5, 5][i % 10]
        if mode == 'restore':
            # Restoration: some classes below their level before the drain (0x15F + k), Constitution 3..19 (the
            # Constitution part tpov_00ec:3d89 returns a byte it never set outside that), the old maximum HP 0x17A
            r[0x19] = rng.randrange(3, 20)
            for k in range(7):
                r[0x151 + k] = rng.choice([0, 0, rng.randrange(1, 20), rng.randrange(1, 41)])
                r[0x15F + k] = rng.choice([0, r[0x151 + k], r[0x151 + k] + rng.randrange(1, 4), rng.randrange(0, 41)]) & 0xFF
            r[0x17A] = rng.choice([r[0xB2], (r[0xB2] + rng.randrange(1, 60)) & 0xFF, rng.randrange(256)])
            r[0x172:0x176] = rng.randrange(0, 4000000).to_bytes(4, 'little')
            r[0x176:0x17A] = rng.choice([rng.randrange(0, 4000000), int.from_bytes(r[0x172:0x176], 'little')]
                                        ).to_bytes(4, 'little')
            c['record'] = r.hex()
        if mode == 'heal':
            c['amount'] = rng.choice([1, rng.randrange(1, 9), rng.randrange(256)])
            c['flag'] = rng.choice([0, 1, rng.randrange(256)])
        out.append(c)
    return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 300
    o = Oracle(gamedir)
    res = []
    for k, mode in enumerate(('abilities', 'stat', 'class', 'load', 'heal', 'restore')):
        res += [o.run(c) for c in cases(n * 2 if mode == 'abilities' else n, mode, 17601 + k)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.EXE / GAME.OVR',
               'routines': [ABIL, STAT, CLASS, HEAL, RESTORE], 'ds': o.ds.hex(), 'cases': res}, sys.stdout,
              separators=(',', ':'))


if __name__ == '__main__':
    main()
