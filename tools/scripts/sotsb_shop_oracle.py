#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the shop's Buy run by the program itself (por_emu.py, unicorn), for GoldBox.Core's
SotsbShopProgramTests (docs/re/sotsb-town.md §4).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    sotsb_shop_oracle.py GAMEDIR OUT.json [N]

Each case: one made-up 0x1B7-byte record (the current member DS:7D38; items at +0x161 in 0x43-byte nodes linked at
+0x2A, coins at +0x103), the pool DS:87AC (seven dwords), a stock list DS:87C8 of 1..8 made-up 0x43-byte nodes with
names, value words (+0x3A, 0 included) and counts (+0x39), the price class at [DS:67CA]+0x6DA ($7F6D; the scripts' 8,
16, 32, 64, the others Buy knows, and classes it does not). Then Buy tpov_0079:0469 (OVR 0x8974) runs with the stock
page :0033, the copy step :0338, the member's gold tpov_0100:3a8e, the pool's tpov_013c:00e9 and the payments
tpov_013c:0164 / :01b9 as they are. Scripted: the list routine tpov_016b:13ee (a key B, Return or another and a row;
logged with the rows the page wrote into the stock names and the position word passed in), the carry test
tpov_0100:392a (0 = may carry). Trapped and logged: the row-24 message tpov_0151:16e3 (its text), the stat
recalculation tpov_0151:2141; trapped silently: the frame root:19d0 and the naming routine tpov_0151:0438 (it puts the
item's own name back, as the program's rebuilds it). GetMem (START 0xC8F9) comes from a private arena.
Out: the record, its items, the pool and the stock after, and the log. The records are made up here; the output goes
in tests/fixtures-private/sotsb/program-v1.30.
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
CURRENT, POOL, STOCK, AREA, FLAG = 0x7D38, 0x87AC, 0x87C8, 0x67CA, 0x59C4
BUY = 0x8974
LIST, NAMING, ROW24, CARRY, RECALC = 0x3E5C1, 0x38589, 0x39834, 0x2AA8B, 0x3A292
GETMEM, FRAME = 0xC8F9, 0x19D0
CLASSES = [1, 2, 4, 8, 16, 32, 64, 128, 8, 16, 32, 64, 16, 16]
OTHER_CLASSES = [0, 3, 200, 256]


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(start, ovr)
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_start(0, FRAME, Emu.ret(2))
        e.trap_ovr(LIST, self._list)
        e.trap_ovr(NAMING, self._naming)
        e.trap_ovr(ROW24, self._row24)
        e.trap_ovr(CARRY, self._carry)
        e.trap_ovr(RECALC, self._recalc)
        self.log, self.picks, self.carry, self.names = [], [], [], {}

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _row24(self, e):
        off, seg = e.arg(0), e.arg(2)
        n = e.rb(seg * 16 + off)[0]
        self.log.append(['row24', e.rb(seg * 16 + off + 1, n).decode('latin-1')])
        e.pop_ret(4)

    def _recalc(self, e):
        self.log.append(['recalc'])
        e.pop_ret(4)

    def _carry(self, e):
        a = self.carry.pop(0) if self.carry else 0
        self.log.append(['carry', a])
        e.pop_ret(8, a)

    def _naming(self, e):
        # tpov_0151:0438(0, 0, item: pointer, 0, 0, 0, 0): the item pointer at [sp+4+8]; its own name back
        off, seg = e.arg(8), e.arg(10)
        if (seg, off) in self.names:
            e.wb(seg * 16 + off, self.names[(seg, off)])
        e.pop_ret(0x10)

    def _list(self, e):
        # tpov_016b:13ee(var entry: pointer (last pushed), var position: word, var flag: byte, flag: byte, list: pointer,
        # …): returns the key
        eoff, eseg = struct.unpack('<HH', e.rb(e.stack() + 4, 4))
        poff, pseg = struct.unpack('<HH', e.rb(e.stack() + 8, 4))
        loff, lseg = e.arg(0xE), e.arg(0x10)
        rows, nodes = [], []
        off, seg = loff, lseg
        while (off or seg) and len(rows) < 64:
            n = e.rb(seg * 16 + off)[0]
            rows.append(e.rb(seg * 16 + off + 1, n).decode('latin-1'))
            nodes.append((seg, off))
            off, seg = struct.unpack('<HH', e.rb(seg * 16 + off + 0x2A, 4))
        pos = struct.unpack('<H', e.rb(pseg * 16 + poff, 2))[0]
        key, row = self.picks.pop(0) if self.picks else (ord('E'), 0)
        self.log.append(['list', rows, pos, key, row])
        if nodes:
            r = min(row, len(nodes) - 1)
            e.wb(eseg * 16 + eoff, struct.pack('<HH', nodes[r][1], nodes[r][0]))
            e.wb(pseg * 16 + poff, struct.pack('<H', r))
        e.pop_ret(0x28, key)

    def chain(self, head):
        out = []
        off, seg = head[1], head[0]
        while (off or seg) and len(out) < 64:
            out.append(self.e.rb(seg * 16 + off, ITEM).hex())
            off, seg = struct.unpack('<HH', self.e.rb(seg * 16 + off + 0x2A, 4))
        return out

    def buy(self, c):
        e = self.e
        e.reset_heap()
        self.log, self.names = [], {}
        self.picks = [tuple(p) for p in c['picks']]
        self.carry = list(c['carry'])
        view = e.alloc(0x800)
        e.wb(lin(view), bytes(0x800))
        e.wb(lin(view) + 0x6DA, struct.pack('<H', c['priceClass']))
        e.set_dsptr(AREA, view)
        rp = e.alloc(REC)
        r = bytearray.fromhex(c['record'])
        r[0x161:0x165] = bytes(4)
        e.wb(lin(rp), r)
        e.set_dsptr(CURRENT, rp)
        sp = [e.alloc(ITEM) for _ in c['stock']]
        for k, (p, it) in enumerate(zip(sp, c['stock'])):
            b = bytearray.fromhex(it)
            nxt = sp[k + 1] if k + 1 < len(sp) else (0, 0)
            b[0x2A:0x2E] = struct.pack('<HH', nxt[1], nxt[0])
            e.wb(lin(p), b)
            self.names[p] = bytes(b[:0x29])
        e.set_dsptr(STOCK, sp[0] if sp else (0, 0))
        e.wb(e.ds(POOL), struct.pack('<7I', *c['pool']))
        e.set_dsb(FLAG, 0)
        e.call(BUY)
        rec = e.rb(lin(rp), REC)
        items_head = struct.unpack('<HH', rec[0x161:0x165])
        return {'record': rec.hex(), 'items': self.chain((items_head[1], items_head[0])),
                'pool': list(struct.unpack('<7I', e.rb(e.ds(POOL), 28))),
                'stock': self.chain(e.dsptr(STOCK)), 'log': self.log}


def rnd_record(rng):
    r = bytearray(rng.randrange(256) for _ in range(REC))
    name = ''.join(rng.choice('ABCDEFGHIJKLMNOPQRSTUVWXYZ ') for _ in range(rng.randrange(1, 16)))
    r[0:16] = bytes([len(name)]) + name.encode() + bytes(15 - len(name))
    for k in range(7):  # coins: small, zero or large
        v = rng.choice([0, 0, rng.randrange(0, 50), rng.randrange(0, 2000), rng.randrange(0, 65536)])
        r[0x103 + 2 * k:0x105 + 2 * k] = struct.pack('<H', v)
    return bytes(r)


def rnd_item(rng):
    b = bytearray(rng.randrange(256) for _ in range(ITEM))
    name = ''.join(rng.choice('ABCDEFGHIJKLMNOPQRSTUVWXYZ +') for _ in range(rng.randrange(1, 41)))
    b[0:0x2A] = bytes([len(name)]) + name.encode() + bytes(41 - len(name))
    b[0x39] = rng.choice([0, 0, 0, 1, rng.randrange(256)])
    v = rng.choice([0, 1, rng.randrange(2, 100), rng.randrange(100, 5000), rng.randrange(5000, 65536), 0xFFFF, 0x8000])
    b[0x3A:0x3C] = struct.pack('<H', v)
    return b.hex()


def rnd_pool(rng):
    return [rng.choice([0, 0, rng.randrange(0, 100), rng.randrange(0, 70000), rng.randrange(2 ** 32)]) for _ in range(7)]


def buy_case(rng):
    stock = [rnd_item(rng) for _ in range(rng.randrange(1, 9))]
    picks = []
    for _ in range(rng.randrange(0, 4)):
        picks.append((rng.choice([ord('B'), ord('B'), 13]), rng.randrange(len(stock))))
    picks.append((rng.choice([ord('E'), 0, 27]), 0))
    cls = rng.choice(CLASSES)
    return {'seed': 0, 'record': rnd_record(rng).hex(), 'stock': stock, 'pool': rnd_pool(rng), 'priceClass': cls,
            'picks': picks, 'carry': [rng.choice([0, 0, 0, 1]) for _ in range(len(picks))]}


def list_case(rng):
    """A class Buy does not know: only the list (the price is the stack's residue, an original bug)."""
    c = buy_case(rng)
    c['priceClass'] = rng.choice(OTHER_CLASSES)
    c['picks'] = [(ord('E'), 0)]
    c['carry'] = []
    return c


def main(argv):
    gamedir, out = argv[1], argv[2]
    n = int(argv[3]) if len(argv) > 3 else 600
    rng = random.Random(156)
    o = Oracle(gamedir)
    cases = []
    for i in range(n):
        c = list_case(rng) if i % 10 == 9 else buy_case(rng)
        c['out'] = o.buy(c)
        cases.append(c)
    with open(out, 'w') as f:
        json.dump({'program': 'SotSB v1.30 START.EXE / GAME.OVR', 'routine': 'tpov_0079:0469', 'cases': cases}, f)
    print('%d cases -> %s' % (len(cases), out))


if __name__ == '__main__':
    main(sys.argv)
