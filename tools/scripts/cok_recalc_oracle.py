#!/usr/bin/env python3
"""Champions of Krynn v1.2: the two record recalculations run by the program itself (por_emu.py, unicorn) on made-up
409-byte records, for GoldBox.Core's CokRecalcTests (docs/re/cok-rules.md "The recalculations").

Usage (run with ``python3 -P -E``: ``-I`` hides a user-site unicorn; needs unicorn 2.x; inputs are untrusted data):
    cok_recalc_oracle.py GAMEDIR [N] > recalc.json

Routines: the stat recalculation tpov_00e6:0d20 (OVR 0x372C6: item count, weights, equipment pointers, hands, THAC0
and damage from the weapon :0023 and Strength :1412 / :14b5, the armour movement :0240, AC :02c8, the encumbrance
:03e6, the sweep level 0xCE) and the class recalculation tpov_00f7:0433 (OVR 0x3A343: THAC0 over the eight classes,
the highest level, the attack byte, the spell slots :000f with the Wisdom bonus :0722, the saves :08a6, the thief
skills :0b9f, the usability mask 0x11A and the unreadying of items the classes cannot use). Three modes, N cases each
(default 300): ``stat``, ``class`` (equipment pointers null, as on a record read from a file) and ``load`` (both).
Nothing is trapped: neither routine draws, waits or draws a random number.

Each case: the record (random bytes; the pointers 0xE3, 0x143, 0x147-0x17A, 0x17F, 0x183 null; Str 3-25 with an
exceptional Str 0-100, so the strength code tpov_00e6:137a never returns its stray stack byte), 0-6 items (63 bytes;
next +0x2A) and their item-table entries (DS:5886 + 16 x type, poked over the image's zeros). Output per case: the
record bytes changed, the equipment pointers as item indices, each item's readied byte +0x34 after, and DS:483C (the
readied weight). The header holds the program's DS:3000-47FF (the tables the class routines read; levels outside
them read neighbouring bytes): the fixture is private.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x199
ITEM = 0x3F
STAT, CLASS = 0x372C6, 0x3A343
ITEMS_DS = 0x5886
DUMP_BASE, DUMP_LEN = 0x3000, 0x1800
NULLED = [(0xE3, 4), (0x143, 4), (0x147, 52), (0x17F, 4), (0x183, 4)]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = Emu(start, ovr)

    def _chain(self, nodes, size, nxt):
        e = self.e
        head = bytes(4)
        for node in reversed(nodes):
            seg, off = e.alloc(size)
            buf = bytearray(size)
            buf[:len(node)] = node
            buf[nxt:nxt + 4] = head
            e.wb(seg * 16 + off, buf)
            head = off.to_bytes(2, 'little') + seg.to_bytes(2, 'little')
        return head

    def run(self, case):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(ITEMS_DS), bytes(0x800))
        for t, entry in case['table'].items():
            e.wb(e.ds(ITEMS_DS + 16 * int(t)), bytes.fromhex(entry))
        e.set_dsw(0x483C, 0xEEEE)
        data = bytearray(bytes.fromhex(case['record']))
        items = [bytes.fromhex(x) for x in case['items']]
        data[0x143:0x147] = self._chain(items, ITEM, 0x2A)
        rec = e.alloc(REC)
        lin = rec[0] * 16
        e.wb(lin, data)
        if case['mode'] in ('stat', 'load'):
            e.call(STAT, [rec[0], rec[1]])
        if case['mode'] in ('class', 'load'):
            e.call(CLASS, [rec[0], rec[1]])
        after = e.rb(lin, REC)
        out = dict(case)
        # the pointers are the emulator's addresses: only whether each one is set, and to which item
        ptrs = {}
        addrs = []
        p = struct.unpack_from('<HH', after, 0x143)
        while p != (0, 0):
            addrs.append(p)
            p = struct.unpack('<HH', e.rb(p[1] * 16 + p[0] + 0x2A, 4))
        for k in range(13):
            q = struct.unpack_from('<HH', after, 0x147 + 4 * k)
            if q != (0, 0):
                ptrs[str(k)] = addrs.index(q)
        out['equipment'] = ptrs
        skip = set(range(0x143, 0x17B))
        out['record_changed'] = {'%X' % i: after[i] for i in range(REC) if after[i] != data[i] and i not in skip}
        out['readied_after'] = [e.rb(a[1] * 16 + a[0] + 0x34)[0] for a in addrs]
        out['ds483c'] = e.dsw(0x483C)
        return out


def cases(n, mode, seed):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = bytearray(rng.randrange(256) for _ in range(REC))
        for off, size in NULLED:
            r[off:off + size] = bytes(size)
        r[0x11] = rng.choice([rng.randrange(3, 19), 18, 18, rng.randrange(3, 26)])      # Str
        r[0x1C] = rng.choice([0, rng.randrange(0, 101), 100])                            # exceptional Str
        for o in (0x13, 0x15, 0x17, 0x19):                                               # Int, Wis, Dex, Con
            r[o] = rng.choice([rng.randrange(3, 26), rng.randrange(3, 19), rng.randrange(0, 26), rng.randrange(256)])
        r[0x5A] = rng.choice([rng.randrange(0, 8), rng.randrange(0, 7), 6, 0, 1, 5, rng.randrange(256)])  # race
        r[0x5C] = rng.choice([0, 1, 2, 3, rng.randrange(256)])                            # knight order
        r[0x5D] = rng.choice([0, 3, 6, rng.randrange(0, 8), rng.randrange(256)])         # deity
        r[0x5E] = rng.choice([0, 1, 2, 3, rng.randrange(256)])                            # robe
        for k in range(8):
            r[0xF9 + k] = rng.choice([0, 0, 0, rng.randrange(1, 19), rng.randrange(1, 19), rng.randrange(1, 13),
                                      0xFF, rng.randrange(256)])
            r[0x101 + k] = rng.choice([0, 0, 0, 0, rng.randrange(1, 19), rng.randrange(256)])
        r[0xD6] = rng.choice([0, rng.randrange(0, 19), rng.randrange(256)])
        r[0xD7] = rng.choice([0, rng.randrange(0, 19), rng.randrange(256)])
        r[0x114] = rng.choice([0, 1, 1, rng.randrange(256)])
        for k in range(7):                                                               # the coin words 0xEB..
            r[0xEB + 2 * k:0xED + 2 * k] = rng.choice([0, rng.randrange(100), rng.randrange(0x10000)]
                                                       ).to_bytes(2, 'little')
        types = [rng.randrange(128) for _ in range(4)] + [0x1E, 0x0C, 0x43, rng.choice([0x12, 0x13, 0x16, 0x1A])]
        table = {}
        for t in types:
            ent = bytearray(rng.randrange(256) for _ in range(16))
            ent[0] = rng.choice([0, 0, 1, 2, 2, 3, 9, 9, rng.randrange(4, 9), rng.randrange(10, 14), rng.randrange(256)])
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
            it[0x3E] = rng.choice([0, 0, 0x81, 0x86, 0x8B, 0x82, 0x80, 0x80 | rng.randrange(128), rng.randrange(256)])
            items.append(it.hex())
        out.append({'mode': mode, 'record': r.hex(), 'items': items, 'table': table})
    return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 300
    o = Oracle(gamedir)
    dump = o.e.rb(o.e.ds(DUMP_BASE), DUMP_LEN).hex()
    res = []
    for k, mode in enumerate(('stat', 'class', 'load')):
        res += [o.run(c) for c in cases(n, mode, 21901 + k)]
    json.dump({'game': 'cok', 'program': 'CoK v1.2 GAME.OVR', 'routines': ['tpov_00e6:0d20', 'tpov_00f7:0433'],
               'ds_base': DUMP_BASE, 'ds': dump, 'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
