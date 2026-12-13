#!/usr/bin/env python3
"""Pools of Darkness v1.10: the Items page's let-go test, Join, Sell and Id (unit tpov_00aa) under unicorn.

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_items_oracle.py GAMEDIR [N] > pod_items.json

Kinds (docs/re/pod-town.md section 9), on DS:9CEE = the member (a zero record but for platinum 0x14B, weight 0x1E1
and the item list +0x1A7):
  letgo  :0f54(item)       the scroll test tpov_00bb:6c36 answers the case's flag, the question the case's answer
  join   :1c04(item)       the removal tpov_00ec:18ef logged (item index); the counts +0x39 read after
  sell   :21e2(item)       the question answers the case's; the carry test :005e runs (allowance tpov_00ec:178d = case)
  id     :2564(flag, item) the question answers the case's
  appraise  tpov_00b5:0eb7: the menus tpov_0108:1009 answer the case's (gems 0 / jewelry 1, then Sell 0 / Keep 1, then
         Exit 2); the dice tpov_00e2:1374 the case's d100; Random (root) runs from the case's seed; the new item's
         allocation root 6a7f and FillChar root 6b6e are emulated; the recount tpov_00ec:0ebf is logged
Drawing (root 4c88, 1637, 550a), the naming tpov_00ec:0484, the number text tpov_00ec:146b and the message box
tpov_00ec:1aac are trapped. Output: JSON {"cases": [...]}; nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U00AA, U00B5, U00BB, U00EC, U0108 = 0x23891, 0x285CF, 0x29D34, 0x33E9E, 0x39419
ENTRY = {'letgo': 0x0F54, 'join': 0x1C04, 'sell': 0x21E2, 'id': 0x2564, 'appraise': None}
REC, ITEM, SEED = 0x1FE, 0x3F, 0x7DD8


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class ItemsOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        e.trap_ovr(U00EC + 0x178D, lambda e: e.pop_ret(4, self.allow))
        e.trap_ovr(U00EC + 0x1AAC, self._log('box', 4))
        e.trap_ovr(U00EC + 0x0484, self._log(None, 16))
        e.trap_ovr(U00EC + 0x146B, self._number)
        e.trap_ovr(U00EC + 0x18EF, self._remove)
        e.trap_ovr(U00BB + 0x6C36, lambda e: e.pop_ret(4, self.scroll))
        e.trap_ovr(U0108 + 0x2254, self._ask)
        e.trap_start(0x47F, 0x498, self._log(None, 18))
        e.trap_start(0x142, 0x217, self._log(None, 8))
        e.trap_start(0x47F, 0xD1A, self._log(None, 0))
        e.trap_start(0x670, 0x311, self._log(None, 0))
        e.trap_ovr(U00EC + 0x1C22, self._log(None, 10))
        e.trap_ovr(U0108 + 0x1009, self._menu)
        e.trap_ovr(U0108 + 0x00AB, self._log(None, 6))
        e.trap_ovr(U00EC + 0x0EBF, self._log('recount', 4))
        e.trap_ovr(0x31810 + 0x1374, self._dice)
        e.trap_start(0x47F, 0xF07, self._log(None, 8))
        e.trap_start(0x47F, 0x354, self._log(None, 12))
        e.trap_start(0x670, 0x37F, self._getmem)
        e.trap_start(0x670, 0x46E, self._fill)

    def _menu(self, e):
        e.pop_ret(12, self.menu.pop(0) if self.menu else 2)

    def _dice(self, e):
        self.calls.append(['dice', e.arg(0) & 0xFF, e.arg(2) & 0xFF])
        e.pop_ret(4, self.roll)

    def _getmem(self, e):
        p = e.alloc(0x40)
        e.wb(p[0] * 16, b'\xee' * 0x40)
        self.newitem = p
        e.uc.reg_write(__import__('unicorn').x86_const.UC_X86_REG_DX, p[0])
        e.pop_ret(0, p[1])

    def _fill(self, e):
        n, off, seg = e.arg(0), e.arg(2), e.arg(4)
        e.wb(seg * 16 + off, bytes(n))
        e.pop_ret(6)

    def _log(self, name, nbytes):
        def f(e):
            if name:
                self.calls.append([name])
            e.pop_ret(nbytes)
        return f

    def _number(self, e):
        # the result string's far pointer sits above the word parameter: write an empty string there
        off, seg = e.arg(2), e.arg(4)
        e.wb(seg * 16 + off, [0])
        e.pop_ret(2)

    def _remove(self, e):
        # pushed (member, item): the item is the lower far pointer
        self.calls.append(['remove', self.ptrs.index((e.arg(2), e.arg(0)))])
        e.pop_ret(8)

    def _ask(self, e):
        self.calls.append(['ask'])
        e.pop_ret(6, e.dsb(0x5362) if self.answer else e.dsb(0x5363))

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.calls, self.answer, self.scroll, self.allow = [], c['answer'], c.get('scroll', 0), c.get('allow', 0)
        rec = e.alloc(REC)
        b = bytearray(REC)
        struct.pack_into('<H', b, 0x14B, c['platinum'])
        struct.pack_into('<H', b, 0x1E1, c['weight'])
        items = [bytes.fromhex(x) for x in c['items']]
        self.ptrs = [e.alloc(ITEM + 1) for _ in items]
        for i, (p, it) in enumerate(zip(self.ptrs, items)):
            it = bytearray(it)
            nxt = self.ptrs[i + 1] if i + 1 < len(self.ptrs) else (0, 0)
            struct.pack_into('<HH', it, 0x2A, nxt[1], nxt[0])
            e.wb(p[0] * 16, it)
        head = self.ptrs[0] if self.ptrs else (0, 0)
        struct.pack_into('<HH', b, 0x1A7, head[1], head[0])
        b[0x1A6] = len(items)
        e.wb(rec[0] * 16, b)
        e.set_dsptr(0x9CEE, rec)
        e.set_dsptr(0x82DE, rec)
        e.set_dsw(0xA7BE, c['pool'] & 0xFFFF)
        e.set_dsw(0xA7C0, c['pool'] >> 16)
        k = c['kind']
        it = self.ptrs[c['pick']] if self.ptrs else (0, 0)
        out = dict(c)
        if k == 'appraise':
            self.menu, self.roll, self.newitem = [c['which'], c['keep'], 2], c['roll'], None
            b2 = bytearray(e.rb(rec[0] * 16, REC))
            struct.pack_into('<HH', b2, 0x14D, c['gems'], c['jewelry'])
            b2[0x1A6] = c['count']
            e.wb(rec[0] * 16, b2)
            e.set_dsw(SEED, c['seed'] & 0xFFFF)  # PoD's RandSeed (not PoR's DS:4428)
            e.set_dsw(SEED + 2, c['seed'] >> 16)
            fp = e.alloc(2)
            e.call(U00B5 + 0x0EB7, [fp[0], fp[1]])
            out['gems_after'], out['jewelry_after'] = struct.unpack('<HH', e.rb(rec[0] * 16 + 0x14D, 4))
            out['seed_after'] = e.dsw(SEED) | e.dsw(SEED + 2) << 16
            out['new'] = e.rb(self.newitem[0] * 16, ITEM).hex() if self.newitem else None
            chain, p = [], struct.unpack('<HH', e.rb(rec[0] * 16 + 0x1A7, 4))
            while p != (0, 0) and len(chain) < 20:
                chain.append(p[1])
                p = struct.unpack('<HH', e.rb(p[1] * 16 + p[0] + 0x2A, 4))
            out['chain'] = [self.ptrs.index((sg, 0)) if (sg, 0) in self.ptrs else -1 for sg in chain]
        elif k == 'id':
            flag = e.alloc(2)
            ax, _ = e.call(U00AA + ENTRY[k], [it[0], it[1], flag[0], flag[1]])
            out['flag'] = e.rb(flag[0] * 16, 1)[0]
        else:
            ax, _ = e.call(U00AA + ENTRY[k], [it[0], it[1]])
            out['ret'] = ax & 0xFF
        out['platinum_after'] = struct.unpack('<H', e.rb(rec[0] * 16 + 0x14B, 2))[0]
        out['weight_after'] = struct.unpack('<H', e.rb(rec[0] * 16 + 0x1E1, 2))[0]
        out['pool_after'] = e.dsw(0xA7BE) | e.dsw(0xA7C0) << 16
        out['counts_after'] = [e.rb(p[0] * 16 + 0x39, 1)[0] for p in self.ptrs]
        out['hidden_after'] = [e.rb(p[0] * 16 + 0x35, 1)[0] for p in self.ptrs]
        out['calls'] = self.calls
        return out


def rnd_item(rng, like=None):
    if like is not None and rng.random() < 0.7:
        b = bytearray(like)
        for _ in range(rng.choice([0, 0, 1])):
            b[rng.choice([0x2E, 0x2F, 0x35, 0x36, 0x37, 0x3C, 0x3D, 0x3E, 0x34, 0x3A])] ^= rng.choice([1, 0x80])
    else:
        b = bytearray(rng.randrange(256) for _ in range(ITEM))
        b[0x2E] = rng.choice([0x1E, 0x0C, 0x1E, 5, rng.randrange(256)])
        b[0x3C] = rng.choice([0, 1, 2, 0x80, rng.randrange(256)])
        b[0x34] = rng.choice([0, 0, 0, 1])
        b[0x35] = rng.choice([0, 0, 1, 7, 8, 0xF8, rng.randrange(256)])
        struct.pack_into('<H', b, 0x3A, rng.choice([0, 1, 2, 3, 100, 1001, 0xFFFF, rng.randrange(0x10000)]))
    b[0x39] = rng.choice([0, 1, 2, 3, 20, 100, 200, 255, rng.randrange(256)])
    return bytes(b)


def cases(n, seed=17641):
    rng = random.Random(seed)
    kinds = list(ENTRY)
    out = []
    for i in range(n):
        k = kinds[i % len(kinds)]
        first = bytearray(rnd_item(rng))
        if k == 'join' and rng.random() < 0.8:
            first[0x3C] = rng.choice([0, 1])
        first = bytes(first)
        items = [first] + [rnd_item(rng, first) for _ in range(rng.randrange(0, 6))]
        if k == 'appraise' and rng.random() < 0.25:
            items = []
        allow = rng.choice([0, 100, 1000, 5000, rng.randrange(0x10000)])
        out.append({'kind': k, 'answer': rng.random() < 0.6, 'scroll': rng.choice([0, 1]), 'allow': allow,
                    'platinum': rng.choice([0, 5, 19, 20, 21, 1000, rng.randrange(0x10000)]),
                    'weight': rng.choice([0, 500, (allow + 1500) & 0xFFFF, rng.randrange(0x10000)]),
                    'pool': rng.choice([0, 1, 15, 19, 20, 5000, 0x7FFFFFFF, 0x80000000, rng.randrange(1 << 32)]),
                    'items': [x.hex() for x in items], 'pick': rng.randrange(max(1, len(items))),
                    'which': rng.randrange(2), 'keep': rng.randrange(2), 'roll': rng.randrange(1, 101),
                    'gems': rng.choice([0, 1, 5, 300]), 'jewelry': rng.choice([0, 1, 7, 2000]),
                    'count': rng.choice([0, 3, 15, 16, 17]), 'seed': rng.randrange(1 << 32)})
        a = out[-1]
        if a['which'] == 0 and a['gems'] == 0:
            a['gems'] = 1
        if a['which'] == 1 and a['jewelry'] == 0:
            a['jewelry'] = 1
    return out


def main(argv):
    gamedir = argv[1]
    n = int(argv[2]) if len(argv) > 2 else 800
    o = ItemsOracle(gamedir)
    json.dump({'cases': [o.run(c) for c in cases(n)]}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
