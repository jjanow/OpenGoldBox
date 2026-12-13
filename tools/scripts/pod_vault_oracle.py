#!/usr/bin/env python3
"""Pools of Darkness v1.10: the vault's menu loop tpov_0046:000e under unicorn, every call out trapped and logged
(docs/re/pod-town.md section 4):

    vault  tpov_0046:000e  the start (mode 10, the clears, the party list, the save-folder test, the treasure list
                           freed, the vault read), the menu (View, Take while the pool holds money or items, Pool,
                           Money while the member has coins, Items while he has items, Exit), Up / Down, Escape, the
                           entries trapped, the exit (DS:93D4 + "tmpvault.dat" to the writer, the treasure reset)

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_vault_oracle.py GAMEDIR [N] > pod_vault.json

The traps, the logging and the menu answers [key, lit, extended] are pod_shop_loops_oracle.py's (ShopOracle). The case's
items are split: the first `old` on the treasure list DS:A7CA (freed by the routine), the next `vault` put there by the
trapped vault read (with the pool `vpool`), the rest the current member's (DS:9CEE, member 0). The entries' effects
that steer the menu are scripted: Take empties the pool and the list (`takeall`), Money clears the member's coin words
(`dropall`), the Items page takes his items (`itemsall`). The program's texts go into the fixture ("texts") so the
exported test quotes none.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_view_oracle import ITEM, record  # noqa: E402
from pod_shop_loops_oracle import ShopOracle, stock_item  # noqa: E402

U0046 = 0x3253
COINS = (0x14B, 0x14D, 0x14F)


class VaultOracle(ShopOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        t = e.trap_start
        extra = {
            (0x6E, 0x2A): (0, self._folder),
            (0xEC, 0x11A): (0, lambda e: self.log('reset')),
            (0x6E, 0x5C): (8, self._vault_read),
            (0x4F, 0x2A): (8, self._take),
            (0xAA, 0x70): (2, self._drop),
            (0xAA, 0x3E): (4, self._items),
            (0x6E, 0x61): (4, lambda e: self.log('write', self.pstr_arg(0))),
        }
        for (seg, off), (n, fn) in extra.items():
            self.stubs[(seg, off)] = (n, fn)
            t(seg, off, (lambda n, fn: lambda e: self._stub(e, n, fn))(n, fn))
        # root: the item free 0670:03ED(var p) and the zero fill 0670:046E(p, n), logged
        t(0x670, 0x3ED, lambda e: self._stub(e, 4, self._free))
        t(0x670, 0x46E, lambda e: self._stub(e, 6, self._fill))

    def _menu(self, e):
        lit = self.e.dsb(0xAAE5)
        self.log('menu', self.pstr_arg(8), self.pstr_arg(4), e.arg(2) & 0xFF, e.arg(0) & 0xFF, lit)
        key, newlit, ext = self.take('menu', [5, lit, 0])
        e.set_dsb(0xAAE5, newlit)
        e.set_dsb(0xAAE6, ext)
        return key

    def _folder(self, e):
        ok = self.take('folder', 1)
        self.log('folder')
        return ok

    def _free(self, e):
        v = self.farg(0)
        self.log('free', self.item_index(self.ptr_at(v[0] * 16 + v[1])))

    def _fill(self, e):
        p, n = self.farg(2), e.arg(0)
        self.log('fill', '%04x' % p[1], n)
        e.wb(p[0] * 16 + p[1], bytes(n))

    def _set_list(self, ptrs):
        e = self.e
        for i, p in enumerate(ptrs):
            nxt = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            e.wb(p[0] * 16 + p[1] + 0x2A, struct.pack('<HH', nxt[1], nxt[0]))
        head = ptrs[0] if ptrs else (0, 0)
        e.wb(e.ds(0xA7CA), struct.pack('<HH', head[1], head[0]))

    def _vault_read(self, e):
        a, b = self.farg(4), self.farg(0)
        self.log('vaultread')
        self._set_list(self.vault)
        for k in range(3):
            self.pool_set(k, self.vpool[k])
        e.wb(a[0] * 16 + a[1], [0x77])
        e.wb(b[0] * 16 + b[1], [0x77])

    def _take(self, e):
        self.log('take')
        if self.take('takeall', 0):
            self._set_list([])
            for k in range(3):
                self.pool_set(k, 0)

    def _drop(self, e):
        self.log('dropmoney', e.arg(0) & 0xFF)
        if self.take('dropall', 0):
            m = self.members[0]
            for off in COINS:
                e.wb(m[0] * 16 + m[1] + off, bytes(2))

    def _items(self, e):
        v = self.farg(0)
        self.log('items')
        e.wb(v[0] * 16 + v[1], [self.take('itemsdone', 0)])
        if self.take('itemsall', 0):
            self.set_items(self.members[0], [])

    def setup(self, c):
        super().setup(c)
        e = self.e
        old, nv = c['old'], c['vault']
        self._set_list(self.itemptrs[:old])
        self.vault = self.itemptrs[old:old + nv]
        self.set_items(self.members[0], self.itemptrs[old + nv:])
        self.vpool = c['vpool']
        path = c['path'].encode('latin1')
        e.wb(e.ds(0x93D4), bytes([len(path)]) + path)
        e.set_dsb(0x880C, c.get('mode', 1))
        e.set_dsb(0xAE62, 0x77)

    def finish(self, c, out):
        out = super().finish(c, out)
        out['c578_after'] = self.e.dsb(0xC578)
        return out

    def run(self, c):
        e = self.e
        self.setup(c)
        out = dict(c)
        e.call(U0046 + 0x000E, [], limit=20_000_000)
        return self.finish(c, out)


def cases(n, seed=4611):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        party = [record(rng) for _ in range(rng.choice([1, 2, 3]))]
        m0 = bytearray(party[0])
        for off in COINS:
            struct.pack_into('<H', m0, off, rng.choice([0, 0, 0, 1, 500, 65535]))
        party[0] = m0
        old, nv, mine = rng.choice([0, 0, 1, 3]), rng.choice([0, 0, 1, 2]), rng.choice([0, 0, 1, 3])
        items = [stock_item(rng) for _ in range(old + nv + mine)]
        menu = [[rng.choice([0, 1, 2, 3, 4, 5, 5, 6, 9, 0x1B, 0x48, 0x50, 0x47]), rng.choice([0, 1, 3, 5]),
                 rng.choice([0, 0, 1])] for _ in range(rng.choice([1, 2, 3, 4, 6, 8]))]
        out.append({'kind': 'vault', 'party': [p.hex() for p in party], 'items': items,
                    'old': old, 'vault': nv, 'pool': [0, 0, 0],
                    'vpool': [rng.choice([0, 0, 75, -1]), rng.choice([0, 0, 3]), rng.choice([0, 0, 9])],
                    'path': rng.choice(['', 'C:\\POD\\', 'SAVE\\']), 'mode': rng.choice([0, 1, 2, 5]),
                    'lit': rng.choice([0, 2]), 'aae6': rng.choice([0, 1]),
                    'script': {'folder': [rng.choice([1, 1, 1, 1, 0])], 'menu': menu,
                               'viewdone': [rng.choice([0, 1]) for _ in range(3)],
                               'itemsdone': [rng.choice([0, 1]) for _ in range(3)],
                               'takeall': [rng.choice([0, 1]) for _ in range(3)],
                               'dropall': [rng.choice([0, 1]) for _ in range(3)],
                               'itemsall': [rng.choice([0, 1]) for _ in range(3)],
                               'poolpool': [rng.choice([0, 0, 40])]}})
    return out


def main(argv):
    gamedir = argv[1]
    n = int(argv[2]) if len(argv) > 2 else 400
    o = VaultOracle(gamedir)

    def ds(a):
        b = o.e.rb(o.e.ds(a), 256)
        return b[1:1 + b[0]].decode('latin1')
    ovr = open(os.path.join(gamedir, [f for f in os.listdir(gamedir) if f.upper() == 'GAME.OVR'][0]), 'rb').read()
    texts = {'words': ds(0x3196), 'file': ovr[U0046 + 2:U0046 + 2 + ovr[U0046 + 1]].decode('latin1')}
    cases_ = [o.run(c) for c in cases(n)]
    json.dump({'texts': texts, 'cases': cases_}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
