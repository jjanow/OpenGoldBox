#!/usr/bin/env python3
"""Pools of Darkness v1.10: Human Change Classes tpov_0102:0e0c (with :0af3, :0b4a, :0ba1, :0bf2, :0c3b) under unicorn.

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_classchange_oracle.py GAMEDIR [N] > pod_classchange.json

Each case: DS:9CEE = a record (race 0xAD, status 0x1ED, abilities 0x10 + 2i, alignment 0x167, levels 0x151.. and
0x158.., the slots and spells) with items whose ITEMS class bits and cursed byte decide the unready; :0e0c(record).
The list menu (stub 0108:003E) is answered from the case's script (each entry: 0 with the picked line k, or 1 = Exit,
or 2 = another key), DS:AAE6 = 0; the allocation (root 0825:023F) is emulated; the list free (0108:004D), the bottom
line (047F:0CC0, its text classified) and the five recalculations :02f5 :0594 :06d7 :0738 :0970 are trapped and logged.
Output: JSON {"cases": [...]} with the list's lines (class indices of the names shown), the record and items after.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import unicorn.x86_const as X  # noqa: E402

U0102 = 0x38078
REC, ITEM = 0x1FE, 0x3F
NAMES = 0x0E57


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def pstr(b):
    return bytes(b[1:1 + b[0]])


class ClassChangeOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            self.ovr = f.read()
        with open(find(gamedir, 'ITEMS'), 'rb') as f:
            items_table = f.read()[:0x800]
        self.e = e = Emu(exe, self.ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        e.wb(e.ds(0x94D6), items_table)
        self.cs = {a: pstr(self.ovr[U0102 + a:U0102 + a + 64]) for a in (0xDAB, 0xDCC, 0xDF5, 0xE0A)}
        self.names = [pstr(e.rb(e.ds(NAMES + k * 27), 27)) for k in range(8)]
        e.trap_start(0x825, 0x23F, self._getmem)
        e.trap_start(0x108, 0x3E, self._menu)
        e.trap_start(0x108, 0x4D, self._free)
        e.trap_start(0x47F, 0xCC0, self._line)
        for a in (0x02F5, 0x0594, 0x06D7, 0x0738, 0x0970):
            e.trap_ovr(U0102 + a, self._recalc(a))

    def _recalc(self, a):
        def f(e):
            self.calls.append(['recalc', '%04x' % a])
            e.pop_ret(4)
        return f

    def _getmem(self, e):
        n = e.arg(0)
        p = e.alloc(n + 2)
        e.wb(p[0] * 16, b'\xee' * n)
        e.uc.reg_write(X.UC_X86_REG_DX, p[0])
        e.pop_ret(2, 0)

    def _free(self, e):
        self.calls.append(['free'])
        e.pop_ret(4)

    def lines(self, head):
        out, p = [], head
        while p != (0, 0) and len(out) < 20:
            b = e_rb = self.e.rb(p[0] * 16 + p[1], 0x2E)
            name = pstr(b)
            out.append((p, b[0x29], self.names.index(name) if name in self.names else -1))
            p = struct.unpack('<HH', b[0x2A:0x2E])[::-1]
        return out

    def _menu(self, e):
        head = (e.arg(18), e.arg(16))
        ls = self.lines(head)
        self.calls.append(['menu', [k for _, hdr, k in ls[1:]], ls[0][1] if ls else -1])
        a = self.script.pop(0) if self.script else [1]
        if a[0] == 0:
            pick = ls[min(1 + a[1], len(ls) - 1)][0]
            off, seg = e.arg(0), e.arg(2)
            e.wb(seg * 16 + off, struct.pack('<HH', pick[1], pick[0]))
        e.pop_ret(28, a[0])

    def _line(self, e):
        off, seg = e.arg(4), e.arg(6)
        n = e.rb(seg * 16 + off, 1)[0]
        t = e.rb(seg * 16 + off + 1, n)
        name = pstr(self.rec_bytes)
        tag = ['other', t.hex()]
        if t == self.cs[0xDAB]:
            tag = ['conscious']
        elif t == name + self.cs[0xDCC]:
            tag = ['noqualify']
        else:
            for k, nm in enumerate(self.names):
                if t == name + self.cs[0xDF5] + nm + self.cs[0xE0A]:
                    tag = ['now', k]
                    break
        self.calls.append(['line'] + tag + [e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(8)

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.calls, self.script = [], [list(x) for x in c['script']]
        e.set_dsb(0xAAE6, 0)
        rec = e.alloc(REC)
        b = bytearray.fromhex(c['record'])
        self.rec_bytes = bytes(b)
        items = [bytes.fromhex(x) for x in c['items']]
        ptrs = [e.alloc(ITEM + 1) for _ in items]
        for i, (p, it) in enumerate(zip(ptrs, items)):
            it = bytearray(it)
            nxt = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            struct.pack_into('<HH', it, 0x2A, nxt[1], nxt[0])
            e.wb(p[0] * 16, it)
        head = ptrs[0] if ptrs else (0, 0)
        struct.pack_into('<HH', b, 0x1A7, head[1], head[0])
        e.wb(rec[0] * 16, b)
        e.set_dsptr(0x9CEE, rec)
        ax, _ = e.call(U0102 + 0x0E0C, [rec[0], rec[1]])
        out = dict(c)
        out['answer'] = ax & 0xFF
        out['record_after'] = e.rb(rec[0] * 16, REC).hex()
        out['readied_after'] = [e.rb(p[0] * 16 + 0x34, 1)[0] for p in ptrs]
        out['calls'] = self.calls
        return out


def cases(n, seed=3596):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = bytearray(rng.randrange(256) for _ in range(REC))
        r[0] = rng.randrange(1, 15)
        for i in range(1, 16):
            r[i] = rng.randrange(0x41, 0x5B)
        r[0xAD] = rng.choice([5] * 8 + [0, 1, 2, 3, 4, 6])
        r[0x1ED] = rng.choice([0] * 12 + [1, 2])
        for a in range(6):
            r[0x10 + 2 * a] = rng.choice([3, 9, 12, 14, 15, 16, 17, 17, 18, 18, 18, 18, 18, 19, 25])
        r[0x167] = rng.choice([0, 1, 2, 3, 4, 4, 4, 5, 6, 7, 8, rng.randrange(256)])
        for k in range(7):
            r[0x151 + k] = 0
            r[0x158 + k] = 0
        cur = rng.choice([0, 1, 2, 3, 4, 5, 6, 6, None])
        if cur is not None:
            r[0x151 + cur] = rng.choice([1, 5, 9, 12, 20, 0x80, 0xFF])
        if rng.random() < 0.08:
            r[0x158 + rng.randrange(7)] = rng.choice([1, 9])
        nitems = rng.randrange(0, 6)
        items = []
        for _ in range(nitems):
            it = bytearray(rng.randrange(256) for _ in range(ITEM))
            it[0x34] = rng.choice([0, 1, 1])
            it[0x36] = rng.choice([0, 0, 1])
            items.append(it.hex())
        script = []
        for _ in range(rng.choice([1, 1, 1, 2, 3])):
            a = rng.random()
            script.append([0, rng.randrange(4)] if a < 0.65 else [1] if a < 0.85 else [2])
        out.append({'record': r.hex(), 'items': items, 'script': script})
    return out


def main(argv):
    gamedir = argv[1]
    n = int(argv[2]) if len(argv) > 2 else 800
    o = ClassChangeOracle(gamedir)
    json.dump({'cases': [o.run(c) for c in cases(n)]}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
