#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: Ready / unready tpov_0100:1c0f (OVR 0x28D70) run by the program itself
(por_emu.py, unicorn) on made-up records and items, for GoldBox.Core's SotsbReadyTests (docs/re/sotsb-save.md §2b
"Ready / unready").

Usage (run with ``python3 -P -E``: ``-I`` hides a user-site unicorn; needs unicorn 2.x; inputs are untrusted data):
    sotsb_ready_oracle.py GAMEDIR [N] > ready.json

The routine works on the current character DS:7D38 (hands 0x199, class mask 0x130, computer-controlled 0x1A9, the
equipment pointers 0x165 + 4k), the item (+0x2E type, +0x34 readied, +0x36 cursed, +0x3E handler kind), the item
table DS:7524 (+0 slot, +1 hands, +13 usability) and the context DS:67E7. Trapped: the message calls tpov_0151:16e3
(far calls at :1c58 cursed, :1da1 wrong class, :1e04 already using, :1e30 hands full; skipped, the routine's frame
restores the stack), the item-name call tpov_0151:0438 at :1dd6 (skipped; the pointer it gets is recorded) and the
item handler tpov_0100:1a23 (its flag and item recorded, returned at once). Output per case: +0x34 after, the
message sites, the handler calls, the slot whose item 0438 named.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_IP  # noqa: E402

REC = 0x1B7
ITEM = 0x43
UNIT = 0x1C0F
READY = 0x28D70
ITEMS_DS = 0x7524
MSG = {0x1C58: 'cursed', 0x1DA1: 'wrongClass', 0x1E04: 'alreadyUsing', 0x1E30: 'handsFull'}
NAME_CALL = 0x1DD6
HANDLER = 0x28D70 + 0x1A23 - UNIT


def ovr(x):
    return READY + x - UNIT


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
            ovrb = f.read()
        self.e = Emu(start, ovrb)
        self.events = []
        for site, name in MSG.items():
            self.e.trap_ovr(ovr(site), self._skip(name))
        self.e.trap_ovr(ovr(NAME_CALL), self._name)
        self.e.trap_ovr(HANDLER, self._handler)

    def _skip(self, name):
        def f(e):
            self.events.append(['msg', name])
            e.uc.reg_write(UC_X86_REG_IP, e.uc.reg_read(UC_X86_REG_IP) + 5)
        return f

    def _name(self, e):
        words = struct.unpack('<8H', e.rb(e.stack(), 16))
        self.events.append(['name', list(words)])
        e.uc.reg_write(UC_X86_REG_IP, e.uc.reg_read(UC_X86_REG_IP) + 5)

    def _handler(self, e):
        # pushed: the item (seg, off), then the flag: [sp+4] flag, [sp+6] offset, [sp+8] segment
        self.events.append(['handler', e.arg(0) & 0xFF, e.arg(2), e.arg(4)])
        e.pop_ret(6)

    def run(self, case):
        e = self.e
        e.reset_heap()
        self.events = []
        e.wb(e.ds(ITEMS_DS), bytes(0x800))
        for t, entry in case['table'].items():
            e.wb(e.ds(ITEMS_DS + 16 * int(t)), bytes.fromhex(entry))
        e.set_dsb(0x67E7, case['context'])
        data = bytearray(bytes.fromhex(case['record']))
        slots = {}
        for k, hexitem in case['equipment'].items():
            seg, off = e.alloc(ITEM)
            e.wb(seg * 16 + off, bytes.fromhex(hexitem))
            data[0x165 + 4 * int(k):0x169 + 4 * int(k)] = struct.pack('<HH', off, seg)
            slots[(off, seg)] = int(k)
        rec = e.alloc(REC)
        e.wb(rec[0] * 16 + rec[1], data)
        e.set_dsptr(0x7D38, rec)
        it = e.alloc(ITEM)
        lin = it[0] * 16 + it[1]
        e.wb(lin, bytes.fromhex(case['item']))
        e.call(READY, [it[0], it[1]])
        out = dict(case)
        out['readied_after'] = e.rb(lin + 0x34)[0]
        events = []
        for ev in self.events:
            if ev[0] == 'name':
                w = ev[1]
                named = [slots[(w[i], w[i + 1])] for i in range(0, 7) if (w[i], w[i + 1]) in slots]
                events.append(['name', named[0] if named else -1])
            elif ev[0] == 'handler':
                events.append(['handler', ev[1], (ev[2], ev[3]) == (it[1], it[0])])
            else:
                events.append(ev)
        out['events'] = events
        return out


def cases(n, seed):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = bytearray(rng.randrange(256) for _ in range(REC))
        r[0x165:0x199] = bytes(52)
        r[0x199] = rng.choice([0, 0, 1, 1, 2, 3, rng.randrange(256)])
        r[0x130] = rng.choice([0xFF, 0, rng.randrange(256), 1 << rng.randrange(8)])
        r[0x1A9] = rng.choice([0, 0, 1, rng.randrange(256)])
        types = [rng.randrange(128) for _ in range(3)] + [0x1E, 0x0C, 0x49, 0x1C]
        table = {}
        for t in types:
            ent = bytearray(rng.randrange(256) for _ in range(16))
            ent[0] = rng.choice([0, 1, 2, 3, 9, 9, rng.randrange(4, 9), rng.randrange(10, 14), rng.randrange(256)])
            ent[1] = rng.choice([0, 1, 2, rng.randrange(256)])
            ent[13] = rng.choice([0xFF, rng.randrange(256), 0, 1 << rng.randrange(8)])
            table[str(t)] = ent.hex()
        eq = {}
        for k in range(13):
            if rng.random() < 0.3:
                x = bytearray(rng.randrange(256) for _ in range(ITEM))
                x[0x2A:0x2E] = bytes(4)
                eq[str(k)] = x.hex()
        it = bytearray(rng.randrange(256) for _ in range(ITEM))
        it[0x2A:0x2E] = bytes(4)
        it[0x2E] = rng.choice(types)
        it[0x34] = rng.choice([0, 0, 1, rng.randrange(256)])
        it[0x36] = rng.choice([0, 0, 1, rng.randrange(256)])
        it[0x3E] = rng.choice([0, 0x81, 0x80, 0x89, 0x80 | rng.randrange(128), rng.randrange(256)])
        out.append({'record': r.hex(), 'table': table, 'equipment': eq, 'item': it.hex(),
                    'context': rng.choice([5, 5, 0, 1, 2, 3, 6, rng.randrange(256)])})
    return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 1000
    o = Oracle(gamedir)
    res = [o.run(c) for c in cases(n, 15601)]
    json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routine': 'tpov_0100:1c0f', 'cases': res},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
