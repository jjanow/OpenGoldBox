#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the start menu's H, the human's class change tpov_0164:0f49 (OVR 0x3CD94), run
by the program itself (por_emu.py, unicorn) on made-up 439-byte records, for GoldBox.Core's SotsbClassChangeTests
(docs/re/sotsb-start-menu.md "H").

Usage (run with ``python3 -P -E``: ``-I`` hides a user-site unicorn; needs unicorn 2.x; inputs are untrusted data):
    sotsb_classchange_oracle.py GAMEDIR [N] > classchange.json

Real: the routine, its tests tpov_0164:0d49 / 0c4d / 0ca3 / 0cf9 / 0d97, the class routines tpov_0164:0366 / 062c /
07be / 07f9 / 0ac6, the name compare and the list's free tpov_016b:19a4. Trapped: GetMem / FreeMem (a private arena),
the bottom-line message root:5f9d (logged: colours and text) and the list menu tpov_016b:13ee (logged: the rows after
the heading; it answers the case's row with 'S', or 0). The record is DS:7D38 too (the routine's first test reads the
current character). Items: 0..3 nodes (0x43 bytes, next +0x2A) with their ITEMS entries poked at DS:7524 + 16·type.
Output per case: the log, the record after, each item's readied byte 0x34 after and the routine's answer (AL).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC, ITEM = 0x1B7, 0x43
CHANGE, LISTMENU = 0x3CD94, 0x3E5C1
SAY, GETMEM, FREEMEM = 0x5F9D, 0xC8F9, 0xC911
CURRENT, ITEMS_DS = 0x7D38, 0x7524
DUMP_BASE, DUMP_LEN = 0x0000, 0x6000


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
        self.e = e = Emu(start, ovr)
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_start(0, FREEMEM, lambda e: e.pop_ret(6))
        # arguments: arg(0) is the parameter Ghidra lists first (the last one pushed)
        e.trap_start(0, SAY, lambda e: self._said(e))
        e.trap_ovr(LISTMENU, self._list)

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _pstr(self, lin):
        n = self.e.rb(lin)[0]
        return self.e.rb(lin + 1, n).decode('latin-1')

    def _said(self, e):
        self.log.append(['say', e.arg(0) & 0xFF, e.arg(2) & 0xFF, self._pstr(e.arg(6) * 16 + e.arg(4))])
        e.pop_ret(8)

    def _list(self, e):
        # tpov_016b:13ee(var node, var row, var flag, b, head, ...): the rows after the heading
        head = (e.arg(16), e.arg(14))
        nodes = []
        p = head
        while p != (0, 0):
            lin = p[0] * 16 + p[1]
            if e.rb(lin + 0x29)[0] == 0:
                nodes.append((p, self._pstr(lin)))
            o, s = struct.unpack('<HH', e.rb(lin + 0x2A, 4))
            p = (s, o)
        self.log.append(['list'] + [t for _, t in nodes])
        pick = self.case['pick']
        if pick < 0 or not nodes:
            e.pop_ret(0x28, 0)
            return
        (seg, off), _ = nodes[pick % len(nodes)]
        e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', off, seg))
        e.pop_ret(0x28, ord('S'))

    def run(self, case):
        e = self.e
        self.case = case
        self.log = []
        e.reset_heap()
        e.wb(e.ds(ITEMS_DS), bytes(0x800))
        for t, entry in case['table'].items():
            e.wb(e.ds(ITEMS_DS + 16 * int(t)), bytes.fromhex(entry))
        rp = e.alloc(REC)
        r = bytearray.fromhex(case['record'])
        addrs = [e.alloc(ITEM) for _ in case['items']]
        head = bytes(4)
        for p, it in reversed(list(zip(addrs, case['items']))):
            b = bytearray.fromhex(it)
            b[0x2A:0x2E] = head
            e.wb(p[0] * 16, b)
            head = struct.pack('<HH', p[1], p[0])
        r[0x161:0x165] = head
        e.wb(rp[0] * 16, r)
        e.set_dsptr(CURRENT, rp)
        out = dict(case)
        ax, _ = e.call(CHANGE, [rp[0], rp[1]], limit=20_000_000)
        out['out'] = {'log': self.log, 'record': e.rb(rp[0] * 16, REC).hex(), 'answer': ax & 0xFF,
                      'readied': [e.rb(p[0] * 16 + 0x34)[0] for p in addrs]}
        return out


def cases(n, seed):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = bytearray(rng.randrange(256) for _ in range(REC))
        r[0xFB:0xFF] = bytes(4)
        r[0x161:0x199] = bytes(0x38)
        r[0x19D:0x1A5] = bytes(8)
        r[0x6B] = rng.choice([6] * 8 + [rng.randrange(1, 7)])
        name = bytes(rng.randrange(0x41, 0x5B) for _ in range(rng.randrange(1, 15)))
        r[0:1 + len(name)] = bytes([len(name)]) + name
        high = rng.random() < 0.7
        for a in range(6):
            r[0x10 + 2 * a] = (rng.choice([17, 18, 18, 17, 16, 15, rng.randrange(13, 19)]) if high
                               else rng.choice([rng.randrange(3, 19), rng.randrange(13, 19), 15, 17, rng.randrange(256)]))
            r[0x11 + 2 * a] = r[0x10 + 2 * a] if rng.random() < 0.8 else rng.randrange(3, 19)
        r[0x1C] = rng.choice([0, rng.randrange(101)])
        r[0x120] = rng.choice([rng.randrange(9), rng.randrange(9), rng.randrange(9), rng.randrange(256)])
        for k in range(7):
            r[0x111 + k] = 0
            r[0x118 + k] = 0
        if rng.random() < 0.9:
            r[0x111 + rng.randrange(7)] = rng.choice([rng.randrange(1, 20), 1, rng.randrange(256)])
        if rng.random() < 0.15:
            r[0x118 + rng.randrange(7)] = rng.randrange(1, 15)
        if rng.random() < 0.1:
            r[0x111 + rng.randrange(7)] = rng.randrange(1, 10)
        types = [rng.randrange(128) for _ in range(3)]
        table = {}
        for t in types:
            ent = bytearray(rng.randrange(256) for _ in range(16))
            ent[13] = rng.choice([0xFF, 0, rng.randrange(256)])
            table[str(t)] = ent.hex()
        items = []
        for _ in range(rng.choice([0, 0, 1, 2, 3])):
            it = bytearray(rng.randrange(256) for _ in range(ITEM))
            it[0x2E] = rng.choice(types)
            it[0x34] = rng.choice([0, 1, 1])
            it[0x36] = rng.choice([0, 0, 1])
            it[0x3E] = rng.choice([0, 0, 0x81, 0x86, rng.randrange(256)])
            items.append(it.hex())
        out.append({'record': r.hex(), 'items': items, 'table': table, 'pick': rng.choice([0, 0, 1, 2, 3, -1])})
    return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 800
    o = Oracle(gamedir)
    dump = o.e.rb(o.e.ds(DUMP_BASE), DUMP_LEN).hex()
    res = [o.run(c) for c in cases(n, 15603)]
    json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routines': ['tpov_0164:0f49'],
               'ds_base': DUMP_BASE, 'ds': dump, 'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
