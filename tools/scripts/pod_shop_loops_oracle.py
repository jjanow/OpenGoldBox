#!/usr/bin/env python3
"""Pools of Darkness v1.10: the shop's menu loop and Buy's loop under unicorn, every call out trapped and logged
(docs/re/pod-town.md section 17):

    shop   tpov_0052:071e   the shop's menu loop (Buy, View, Take, Pool, Share, Appraise trapped; the flags :0e45 run)
    buy    tpov_0052:0484   Buy's loop with the funds lines :0020 and the list :00d2 running (the copy :035e trapped)

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_shop_loops_oracle.py GAMEDIR [N] > pod_shop_loops.json

The traps, the logging and the scripts are pod_view_oracle.py's (ViewOracle), with these additions: the menu's
answers are [key, lit, extended] (DS:AAE6 set by the menu, as its widget does for Up / Down / Escape), the list's
[key, row, redraw, top, lit, extended], and the list logs the node it was handed (Buy keeps the lit row between
passes). The shop's stock is the treasure list DS:A7CA (the case's items), the current member DS:9CEE is member 0.
Appraise's flag [bp-8] is read by Pool before any Appraise wrote it (stack residue): seeded 0 at the entry.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_view_oracle import ViewOracle, REC, ITEM, record  # noqa: E402

U0052 = 0x5BFC


class ShopOracle(ViewOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        t = e.trap_start
        extra = {
            (0xEC, 0xDE): (0, lambda e: self.log('clear', e.dsb(0xC578))),
            (0xEC, 0x2F): (4, lambda e: self.log('party', self.who(self.farg(0)))),
            (0xAA, 0x4D): (2, lambda e: self.log('memberkey', e.arg(0) & 0xFF)),
            (0xAA, 0x39): (4, self._view),
            (0xB5, 0x34): (0, lambda e: self._entry('take')),
            (0xB5, 0x2A): (0, lambda e: self._entry('pool')),
            (0xB5, 0x2F): (0, lambda e: self._entry('share')),
            (0xB5, 0x52): (4, self._appraise),
            (0x47F, 0xF07): (8, lambda e: self.log('clearbox2', e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF,
                                                   e.arg(0) & 0xFF)),
        }
        for (seg, off), (n, fn) in extra.items():
            self.stubs[(seg, off)] = (n, fn)
            t(seg, off, (lambda n, fn: lambda e: self._stub(e, n, fn))(n, fn))

    # the menu and list answers also set DS:AAE6 (the widget's extended-key flag)
    def _menu(self, e):
        lit = self.e.dsb(0xAAE5)
        self.log('menu', self.pstr_arg(8), self.pstr_arg(4), e.arg(2) & 0xFF, e.arg(0) & 0xFF, lit)
        key, newlit, ext = self.take('menu', [6, lit, 0])
        e.set_dsb(0xAAE5, newlit)
        e.set_dsb(0xAAE6, ext)
        return key

    def _list(self, e):
        picked_var = self.farg(0)
        handed = self.ptr_at(picked_var[0] * 16 + picked_var[1])
        self.log('handed', self.item_index(handed))
        default = [0x1B, -1, 0, 0, e.dsb(0xAAE5), 1]
        q = self.script.get('list', [])
        ans = q.pop(0) if q else default
        e.set_dsb(0xAAE6, ans[5])
        self.script['list'] = [ans[:5]] + q
        return super()._list(e)

    def _view(self, e):
        v = self.farg(0)
        self.log('view')
        e.wb(v[0] * 16 + v[1], [self.take('viewdone', 0)])

    def _entry(self, name):
        self.log(name)
        p = self.take(name + 'pool', None)
        if p is not None:
            self.pool_set(0, p)

    def _appraise(self, e):
        v = self.farg(0)
        self.log('appraise')
        e.wb(v[0] * 16 + v[1], [self.take('appraise', 0)])

    def _copy(self, e):
        # :035e(var refused, item): logged; refused from the script (the copy itself is PodShop.Copy, confirmed elsewhere)
        it, v = self.farg(4), self.farg(0)
        self.log('copy', self.item_index(it))
        e.wb(v[0] * 16 + v[1], [self.take('copy', 0)])
        e.pop_ret(8)

    def setup(self, c):
        super().setup(c)
        e = self.e
        m0 = self.members[0]
        self.set_items(m0, [])
        for i, p in enumerate(self.itemptrs):  # the stock on the treasure list DS:A7CA
            nxt = self.itemptrs[i + 1] if i + 1 < len(self.itemptrs) else (0, 0)
            e.wb(p[0] * 16 + p[1] + 0x2A, struct.pack('<HH', nxt[1], nxt[0]))
        head = self.itemptrs[0] if self.itemptrs else (0, 0)
        e.wb(e.ds(0xA7CA), struct.pack('<HH', head[1], head[0]))
        g = e.dsptr(0x87F8)
        e.wb(g[0] * 16 + g[1] + 0x27, [c.get('cls', 16)])
        e.set_dsb(0x880D, 0x55)
        e.set_dsb(0xC578, 7)
        e.set_dsb(0x7FF8, 0)

    def finish(self, c, out):
        out = super().finish(c, out)
        e = self.e
        out['mode_after'] = e.dsb(0x880C)
        out['stock_after'] = [e.rb(p[0] * 16 + p[1], ITEM).hex() for p in self.itemptrs]
        out['aae6_after'] = e.dsb(0xAAE6)
        out['redraw_after'] = e.dsb(0x7FF8)
        return out

    def run(self, c):
        e = self.e
        self.setup(c)
        out = dict(c)
        self.kind = c['kind']
        L = 20_000_000
        e.trap_ovr(U0052 + 0x035E, self._copy)
        if self.kind == 'shop':
            self.unit_trap(U0052, 0x0484, 'buy', 0)
            e.trap_ovr(U0052 + 0x071E, lambda e: e.wb(e.stack() - 2 - 8, [0]))
            e.call(U0052 + 0x071E, [], limit=L)
        else:
            e.trap_ovr(U0052 + 0x0484, lambda e: None)
            e.call(U0052 + 0x0484, [], limit=L)
        return self.finish(c, out)


NAMES = [b'Long Sword', b'Arrow', b'Splint Mail', b'Potion of Extra Healing', b'Wand of Magic Missiles and More',
         b'Shield', b'X', b'An Item Name Well Over Thirty Chars']


def stock_item(rng):
    it = bytearray(rng.randrange(256) for _ in range(ITEM))
    name = rng.choice(NAMES)
    it[0] = len(name)
    it[1:1 + len(name)] = name
    struct.pack_into('<H', it, 0x3A, rng.choice([0, 1, 5, 10, 100, 2000, 40000, 65535]))
    it[0x39] = rng.choice([0, 0, 1, 2, 10, 20, 200])
    return it.hex()


def cases(n, seed=5211):
    rng = random.Random(seed)
    out = []
    per = max(1, n // 2)
    for _ in range(per):  # Buy
        party = [record(rng) for _ in range(rng.choice([1, 2, 3]))]
        struct.pack_into('<H', party[0], 0x14B, rng.choice([0, 1, 5, 100, 3000, 65535]))
        items = [stock_item(rng) for _ in range(rng.choice([1, 1, 2, 3, 5]))]
        lst = [[rng.choice([0, 0, 0, 0, 1, 0x1B]), rng.choice([0, 0, 1, 2, 4, -1]), rng.choice([0, 1]),
                rng.choice([0, 1, 2]), rng.choice([0, 1]), rng.choice([0, 0, 1])]
               for _ in range(rng.choice([1, 2, 3, 4]))]
        for a in lst:  # a word with no node only from an empty list (not reached here): every answer has a row
            if a[1] < 0 or a[1] >= len(items):
                a[1] = 0
            if a[0] == 0x1B and a[5] == 1:
                a[1] = -1
        lst.append([0x1B, -1, 0, 0, 0, 1])
        out.append({'kind': 'buy', 'party': [p.hex() for p in party], 'items': items,
                    'pool': [rng.choice([0, 0, 50, 5000, 70000, -3, 2 ** 31 + 5]), 0, 0],
                    'cls': rng.choice([1, 2, 4, 8, 16, 16, 32, 64, 128, 3]), 'aae6': 0, 'lit': rng.choice([0, 1]),
                    'script': {'list': lst, 'copy': [rng.choice([0, 0, 1]) for _ in range(6)]}})
    for _ in range(n - per):  # the shop's menu
        party = [record(rng) for _ in range(rng.choice([1, 2, 3]))]
        items = [stock_item(rng) for _ in range(rng.choice([0, 1, 2]))]
        menu = [[rng.choice([0, 1, 2, 3, 4, 5, 6, 6, 0x1B, 0x48, 0x50, 0x47, 9]), rng.choice([0, 1, 3]),
                 rng.choice([0, 1])] for _ in range(rng.choice([1, 2, 3, 4, 6]))]
        out.append({'kind': 'shop', 'party': [p.hex() for p in party], 'items': items,
                    'pool': [rng.choice([0, 0, 0, 7, -1]), rng.choice([0, 0, 3]), rng.choice([0, 0, 9])],
                    'mode': rng.choice([0, 2, 5, 10]), 'lit': rng.choice([0, 2]),
                    'script': {'menu': menu, 'yesno': [rng.choice([0, 1]) for _ in range(6)],
                               'viewdone': [rng.choice([0, 1])],
                               'appraise': [rng.choice([0, 1]) for _ in range(4)],
                               'poolpool': [rng.choice([0, 0, 40])], 'takepool': [rng.choice([0, 0, 1])],
                               'sharepool': [rng.choice([0, 3])]}})
    return out


def main(argv):
    gamedir = argv[1]
    n = int(argv[2]) if len(argv) > 2 else 600
    o = ShopOracle(gamedir)
    ovr = open(os.path.join(gamedir, [f for f in os.listdir(gamedir) if f.upper() == 'GAME.OVR'][0]), 'rb').read()

    def cs(off):
        return ovr[U0052 + off + 1:U0052 + off + 1 + ovr[U0052 + off]].decode('latin1')

    def ds(a):
        b = o.e.rb(o.e.ds(a), 256)
        return b[1:1 + b[0]].decode('latin1')
    texts = {'personal': cs(0), 'pooled': cs(0x10)}
    texts.update({k: ds(a) for k, a in (('buysCounted', 0x2297), ('buys', 0x22C0), ('notEnough', 0x22E9),
                                         ('leftMoney', 0x2312), ('goBack', 0x2363))})
    cases_ = [o.run(c) for c in cases(n)]
    json.dump({'texts': texts, 'cases': cases_}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
