#!/usr/bin/env python3
"""Oracle for CoK v1.2's shop Buy (GAME.OVR tpov_004a:0484 with its copy step :034c).

Runs the program's Buy loop under unicorn (por_emu) on random cases (fixed seed): the price by the shop's price class
(the word at far DS:4B2C + 0x6DA), the character's total tpov_00a8:3424, the pool's tpov_00b3:00d3, the payment
tpov_00b3:0155 / :018f and the copy :034c (the item appended at the end of the character's list 0x143) run for real.
Scripted: the stock list :004e (a nested procedure; trapped: the first call picks the case's stock item with key 'B'
after setting a value 0 to 1 as the list does, the second exits with 'E'), the carry check tpov_00a8:32b0 (the case's
answer, logged), the cursor call root:1280 (skipped), System GetMem a46:023f (a private arena). Logged: the row-24 messages tpov_00e6:1827, the recalculation
tpov_00e6:0d20. Output: JSON {"cases": [...]}: the record, item list and pool after, the logs. Nothing from the game
is stored (random bytes).

usage: python3 -P -E cok_buy_oracle.py COK_DIR [N] > buy.json
"""
import json
import os
import random
import struct
import sys

from unicorn.x86_const import UC_X86_REG_DX

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_temple_oracle import TempleOracle, rnd_record, rnd_item, rnd_pool, U00A8, U00E6, ITEM, REC  # noqa: E402

U004A = 0x7F62
STOCK, SHOP = 0x6B28, 0x4B2C
CLASSES = [1, 2, 4, 8, 16, 32, 64, 128]


class BuyOracle(TempleOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_ovr(U004A + 0x004E, self._list)
        e.trap_ovr(U00A8 + 0x32B0, self._carry)
        e.trap_ovr(U00E6 + 0x0D20, self._logged('recalc', 4))
        e.trap_start(0x128, 0, lambda em: em.pop_ret(2))
        e.trap_start(0xA46, 0x23F, self._getmem)  # System GetMem

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _list(self, e):
        key_off, key_seg = e.arg(12), e.arg(14)
        item_off, item_seg = e.arg(8), e.arg(10)
        if self.calls == 0:
            p = self.stock
            if struct.unpack('<H', e.rb(p[0] * 16 + 0x3A, 2))[0] == 0:
                e.wb(p[0] * 16 + 0x3A, struct.pack('<H', 1))
            e.wb(item_seg * 16 + item_off, struct.pack('<HH', p[1], p[0]))
            e.wb(key_seg * 16 + key_off, b'B')
        else:
            e.wb(key_seg * 16 + key_off, b'E')
        self.calls += 1
        e.pop_ret(16)

    def _carry(self, e):
        self.log.append(['carry'])
        e.pop_ret(8, 0 if self.can_carry else 1)

    def buy(self, c):
        e = self.e
        rec = self.place(c)
        self.calls, self.can_carry = 0, c['can_carry']
        self.stock = p = e.alloc(ITEM)
        ib = bytearray.fromhex(c['stock'])
        struct.pack_into('<HH', ib, 0x2A, 0, 0)
        e.wb(p[0] * 16, ib)
        e.wb(e.ds(STOCK), struct.pack('<HH', p[1], p[0]))
        shop = e.alloc(0x700)
        e.wb(shop[0] * 16 + 0x6DA, struct.pack('<H', c['class']))
        e.set_dsptr(SHOP, shop)
        e.call(U004A + 0x0484, [])
        out = dict(c)
        out['record_after'] = e.rb(rec[0] * 16, REC).hex()
        out['pool_after'] = list(struct.unpack('<5I', e.rb(e.ds(0x6B0C), 20)))
        items, q = [], struct.unpack('<HH', e.rb(rec[0] * 16 + 0x143, 4))
        while q != (0, 0):
            b = bytearray(e.rb(q[1] * 16 + q[0], ITEM))
            q = struct.unpack('<HH', bytes(b[0x2A:0x2E]))
            b[0x2A:0x2E] = b'\0\0\0\0'
            items.append(bytes(b).hex())
        out['items_after'] = items
        out['log'] = self.log
        return out


def cases(n, seed=0x004A):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        st = bytearray.fromhex(rnd_item(rng))
        struct.pack_into('<H', st, 0x3A, rng.choice([0, 1, 10, 100, 2000, 40000, rng.randrange(65536)]))
        st[0x39] = rng.choice([0, 0, 1, 20])
        out.append({'record': rnd_record(rng), 'pool': rnd_pool(rng), 'stock': st.hex(),
                    'items': [rnd_item(rng) for _ in range(rng.choice([0, 1, 2]))],
                    'class': rng.choice(CLASSES), 'can_carry': rng.random() < 0.8})
    return out


def main(argv):
    o = BuyOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 400
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_004a:0484', 'cases': [o.buy(c) for c in cases(n)]}, sys.stdout,
              separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
