#!/usr/bin/env python3
"""The temple's pay question and the shop's Buy run by the program itself (v1.3, por_emu.py / unicorn), for
GoldBox.Core's ShopProgramTests (docs/re/shop-format.md "Temple", "Buy").

Usage: python3 -I por_shop_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

Set-up as por_trade_oracle.py (its TradeOracle: the game's characters with money and items made up, GetMem / FreeMem
from the emulator's arena, START 0x2233 counted as the row-24 message). Cases (fixed seed):
- pay: 0x4636(text, price) on DS:5D92 with the coins and the pool DS:67F4 varied; the yes/no 0x2D9A0 answers Y or N;
  the character's gold 0x2128BE, the pool total 0x24D31, the two payers 0x24DB9 / 0x24E0E and the text building run;
  the text routine START 0x77F8, the row clear START 0x2383 and START 0x228C are trapped. Out: the answer, the
  record, the pool, the messages.
- buy: Buy 0x7035 on DS:5D92 with a stock list DS:6810 of 1-5 items; the page 0x6D04 is scripted (an item and a key
  B, Return or E, logged), the copy step 0x6F0D and the payers run for real. Out: the log, the record, its items, the
  pool, the stock.
Roots (e.call): 0x4636, 0x7035. The output belongs in tests/fixtures-private.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_trade_oracle import TradeOracle, ITEM, REC  # noqa: E402
from por_emu import Emu  # noqa: E402

PAY, BUY, PAGE, YESNO = 0x4636, 0x7035, 0x6D04, 0x2D9A0


class ShopOracle(TradeOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        self.answer = ord('Y')
        self.state = {}
        e.trap_ovr(YESNO, lambda em: em.pop_ret(10, self.answer))
        e.trap_start(0, 0x77F8, Emu.ret(16))
        e.trap_start(0, 0x2383, Emu.ret(0))
        e.trap_start(0, 0x228C, Emu.ret(12))
        e.trap_ovr(PAGE, self._page)

    def _page(self, em):
        s = self.state
        r = s['rnd']
        stock = s['stock']
        if s['passes'] >= s['limit']:
            key, row = ord('E'), None
        else:
            key, row = r.choice([ord('B'), ord('B'), 13, ord('E')]), r.randrange(len(stock))
        s['passes'] += 1
        s['log'].append([key, row])
        if row is not None:
            p = stock[row]
            em.wb(em.arg(10) * 16 + em.arg(8), struct.pack("<HH", p[1], p[0]))  # (var position, list, item, key): key pushed first
        em.wb(em.arg(14) * 16 + em.arg(12), [key])
        em.pop_ret(16)

    def money(self, rnd, c):
        for k in range(7):
            struct.pack_into('<H', c, 0x88 + 2 * k, rnd.choice([0, 0, 0, 1, 10, 300, 2000, 65535]))

    def pool(self, rnd):
        if rnd.random() < 0.3:
            pool = [0] * 7
        else:
            pool = [rnd.choice([0, 0, 1, 50, 199, 5000, 70000, 0x80000000]) for _ in range(7)]
        self.e.wb(self.e.ds(0x67F4), struct.pack('<7I', *pool))
        return pool

    def pay_cases(self, rnd, n):
        e = self.e
        out = []
        for _ in range(n):
            e.reset_heap()
            c = self.record(rnd)
            self.money(rnd, c)
            cp, _ = self.place(c, [])
            e.set_dsptr(0x5D92, cp)
            pool = self.pool(rnd)
            price = rnd.choice([0, 1, 10, 100, 199, 200, 500, 1000, 5000, 65535])
            self.answer = rnd.choice([ord('Y'), ord('Y'), ord('N')])
            self.messages = 0
            text = e.alloc(16)
            e.wb(self.lin(text), b'\x04Heal')
            al, _ = e.call(PAY, [text[0], text[1], price])  # (text, price): the price is pushed last
            out.append({'record': c.hex(), 'pool': pool, 'price': price, 'answer': self.answer,
                        'result': al & 0xFF, 'messages': self.messages, 'after': e.rb(self.lin(cp), REC).hex(),
                        'poolAfter': list(struct.unpack('<7I', e.rb(e.ds(0x67F4), 28)))})
        return out

    def buy_cases(self, rnd, n):
        e = self.e
        out = []
        for i in range(n):
            e.reset_heap()
            c = self.record(rnd)
            self.money(rnd, c)
            if i % 2 == 0:
                c[0x115:0x11B] = b'\xee' * 6
                c[0x11C] = 0xEE
            ci = [self.item(rnd) for _ in range(rnd.choice([0, 1, 3, 15, 16]))]
            cp, _ = self.place(c, ci)
            e.set_dsptr(0x5D92, cp)
            pool = self.pool(rnd)
            items = []
            for _ in range(rnd.randint(1, 5)):
                it = self.item(rnd)
                struct.pack_into('<H', it, 0x3A, rnd.choice([0, 1, 10, 150, 1000, 30000]))
                items.append(it)
            stock = [e.alloc(ITEM) for _ in items]
            for p, it, nxt in zip(stock, items, stock[1:] + [(0, 0)]):
                b = bytearray(it)
                b[0x2A:0x2E] = struct.pack('<HH', nxt[1], nxt[0])
                e.wb(self.lin(p), bytes(b))
            e.set_dsptr(0x6810, stock[0])
            self.state = {'rnd': random.Random(rnd.getrandbits(32)), 'stock': stock, 'passes': 0,
                          'limit': rnd.randint(1, 4), 'log': []}
            self.messages = 0
            e.call(BUY)
            out.append({'record': c.hex(), 'items': [bytes(x).hex() for x in ci], 'pool': pool,
                        'stock': [bytes(x).hex() for x in items], 'log': self.state['log'], 'messages': self.messages,
                        'after': e.rb(self.lin(cp), REC).hex(), 'itemsAfter': [x.hex() for x in self.items_of(cp)],
                        'poolAfter': list(struct.unpack('<7I', e.rb(e.ds(0x67F4), 28))),
                        'stockAfter': [e.rb(self.lin(p), ITEM).hex() for p in stock]})
        return out


def main(argv):
    if len(argv) != 3:
        print(__doc__)
        return 2
    o = ShopOracle(argv[1])
    out = {'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/por_shop_oracle.py)',
           'items_5582': o.base_items.hex(),
           'pay': o.pay_cases(random.Random(0x4636), 500), 'buy': o.buy_cases(random.Random(0x7035), 400)}
    with open(argv[2], 'w') as f:
        json.dump(out, f, separators=(',', ':'))
    print('pay %d, buy %d' % (len(out['pay']), len(out['buy'])))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
