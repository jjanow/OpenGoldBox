#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: LoadChar's two recalculations run by the program itself (por_emu.py, unicorn) on
made-up 439-byte records, for GoldBox.Core's SotsbRecalcTests (docs/re/sotsb-save.md "The recalculations").

Usage (run with ``python3 -P -E``: ``-I`` hides a user-site unicorn; needs unicorn 2.x; inputs are untrusted data):
    sotsb_recalc_oracle.py GAMEDIR [N] > recalc.json

Routines: the stat recalculation tpov_0151:2141 (OVR 0x3A292: item count, weights, equipment pointers, THAC0 and
damage from the weapon and Strength, AC, the movement tpov_0151:25ea, 0xE6) and the class recalculation
tpov_0164:0366 (OVR 0x3C1B1: THAC0 over the classes, the spell slots :0000, the saves :07f9, the thief skills :0ac6,
the usability mask 0x130 and the unreadying of items the classes cannot use). Three modes, N cases each (default
300): ``stat`` (2141 alone), ``class`` (0366 alone, the equipment pointers null as on a record read from a file) and
``load`` (2141 then 0366, as LoadChar tpov_00f8:1ceb runs them). Nothing is trapped: neither routine draws, waits or
draws a random number.

Each case: the record (random bytes; the list pointers 0xFB, 0x161, 0x165-0x198, 0x19D, 0x1A1 null; Str 3-25 and
exceptional Str 0-100, so the strength code tpov_0151:11fe never returns its stray stack byte), 0-6 items (0x43
bytes; next +0x2A), their item-table entries (DS:7524 + 16 x type, poked per case over the image's zeros), 0-3 effects
(9 bytes, next +5) and the party movement modifier [DS:67CA] + 0x6E4. Output per case: the record bytes changed, each
item's readied byte +0x34 after, and the global DS:64DA (the readied weight 2141 sums). The header holds the program's
DS:4000-5FFF, the tables the routines read (levels outside the tables read neighbouring DS bytes; the test needs
them to answer the same): the fixture is private.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1B7
ITEM = 0x43
STAT, CLASS = 0x3A292, 0x3C1B1
ITEMS_DS = 0x7524
DUMP_BASE, DUMP_LEN = 0x4000, 0x2000
NULLED = [(0xFB, 4), (0x161, 4), (0x165, 52), (0x19D, 4), (0x1A1, 4)]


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
        view = e.alloc(0x800)
        e.set_dsptr(0x67CA, view)
        e.wb(view[0] * 16 + 0x6E4, case['party_move'].to_bytes(2, 'little'))
        e.wb(e.ds(ITEMS_DS), bytes(0x800))
        for t, entry in case['table'].items():
            e.wb(e.ds(ITEMS_DS + 16 * int(t)), bytes.fromhex(entry))
        e.set_dsw(0x64DA, 0xEEEE)
        data = bytearray(bytes.fromhex(case['record']))
        items = [bytes.fromhex(x) for x in case['items']]
        data[0x161:0x165] = self._chain(items, ITEM, 0x2A)
        data[0xFB:0xFF] = self._chain([bytes([x]) + bytes(8) for x in case['effects']], 9, 5)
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
        p = struct.unpack_from('<HH', after, 0x161)
        while p != (0, 0):
            addrs.append(p)
            p = struct.unpack('<HH', e.rb(p[1] * 16 + p[0] + 0x2A, 4))
        for k in range(13):
            q = struct.unpack_from('<HH', after, 0x165 + 4 * k)
            if q != (0, 0):
                ptrs[str(k)] = addrs.index(q)
        out['equipment'] = ptrs
        skip = set(range(0x161, 0x199)) | set(range(0xFB, 0xFF))
        out['record_changed'] = {'%X' % i: after[i] for i in range(REC) if after[i] != data[i] and i not in skip}
        out['readied_after'] = [e.rb(a[1] * 16 + a[0] + 0x34)[0] for a in addrs]
        out['ds64da'] = e.dsw(0x64DA)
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
        r[0x6B] = rng.choice([rng.randrange(0, 8), rng.randrange(1, 7), 6, rng.randrange(256)])  # race
        for k in range(7):
            r[0x111 + k] = rng.choice([0, 0, 0, rng.randrange(1, 19), rng.randrange(1, 19), rng.randrange(1, 13),
                                       0xFF, rng.randrange(256)])
            r[0x118 + k] = rng.choice([0, 0, 0, 0, rng.randrange(1, 19), rng.randrange(256)])
        r[0xEE] = rng.choice([0, rng.randrange(0, 19), rng.randrange(256)])
        r[0xEF] = rng.choice([0, rng.randrange(0, 19), rng.randrange(256)])
        r[0x12A] = rng.choice([0, 1, 1, rng.randrange(256)])
        r[0x1A8] = rng.choice([0, 0, 1, 0xFF, rng.randrange(256)])                       # hostile
        for k in range(7):                                                               # the coin words 0x103..
            r[0x103 + 2 * k:0x105 + 2 * k] = rng.choice([0, rng.randrange(100), rng.randrange(0x10000)]
                                                        ).to_bytes(2, 'little')
        types = [rng.randrange(128) for _ in range(4)] + [0x1E, 0x0C, 0x49, rng.choice([0x12, 0x13, 0x16, 0x1A])]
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
            it[0x3E] = rng.choice([0, 0, 0x81, 0x86, 0x80, 0x80 | rng.randrange(128), rng.randrange(256)])
            it[0x3F:0x43] = bytes(4)
            items.append(it.hex())
        effects = [rng.choice([0x27, 0x2A, 0x4A, rng.randrange(256)]) for _ in range(rng.choice([0, 0, 0, 1, 2, 3]))]
        out.append({'mode': mode, 'record': r.hex(), 'items': items, 'table': table, 'effects': effects,
                    'party_move': rng.choice([0, 0, 1, 2, 0xFF, rng.randrange(0x10000)])})
    return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 300
    o = Oracle(gamedir)
    dump = o.e.rb(o.e.ds(DUMP_BASE), DUMP_LEN).hex()
    res = []
    for k, mode in enumerate(('stat', 'class', 'load')):
        res += [o.run(c) for c in cases(n, mode, 15501 + k)]
    json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routines': ['tpov_0151:2141', 'tpov_0164:0366'],
               'ds_base': DUMP_BASE, 'ds': dump, 'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
