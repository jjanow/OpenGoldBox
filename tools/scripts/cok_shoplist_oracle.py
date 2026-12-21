#!/usr/bin/env python3
"""Oracle for CoK v1.2's shop stock list, GAME.OVR tpov_004a:004e (four far var pointers).

Runs the program's routine under unicorn (por_emu) on random cases (fixed seed): a stock list of 1..5 items (next
pointer +0x2A, value word +0x3A, the stored name +0 with random letters) at DS:6B28 and the shop's price class (the word
at far DS:4B2C + 0x6DA). The routine writes each row (the price by the class, a value 0 first set to 1) into the
item's name field, then runs the list menu tpov_00fd:1368 (trapped: the rows are read from the items there, then it
returns 'E'); the naming tpov_00e6:0488 that builds the names again after it is trapped (skipped). Output: JSON
{"cases": [...]}: the items before, the rows shown and the value words after. Nothing from the game is stored
(random bytes and letters).

usage: python3 -P -E cok_shoplist_oracle.py COK_DIR [N] > shoplist.json
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U004A, U00E6, U00FD = 0x7F62, 0x365A6, 0x3AE3F
ITEM = 0x3F
STOCK, SHOP = 0x6B28, 0x4B2C
CLASSES = [1, 2, 4, 8, 16, 32, 64, 128]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class ShopListOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        e.trap_ovr(U00FD + 0x1368, self._menu)
        e.trap_ovr(U00E6 + 0x0488, Emu.ret(16))

    def _menu(self, e):
        for seg in self.items:
            n = e.rb(seg * 16, 1)[0]
            self.rows.append(e.rb(seg * 16 + 1, n).decode('latin-1'))
        e.pop_ret(32, ord('E'))

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.rows = []
        shop = e.alloc(0x6DC)
        e.wb(shop[0] * 16 + 0x6DA, struct.pack('<H', c['class']))
        e.set_dsptr(SHOP, shop)
        self.items = []
        blocks = [e.alloc(ITEM + 1) for _ in c['items']]
        for k, h in enumerate(c['items']):
            b = bytearray.fromhex(h)
            nxt = blocks[k + 1] if k + 1 < len(blocks) else (0, 0)
            struct.pack_into('<HH', b, 0x2A, nxt[1], nxt[0])
            e.wb(blocks[k][0] * 16 + blocks[k][1], b)
            self.items.append(blocks[k][0])
        e.set_dsptr(STOCK, blocks[0])
        args = []
        for _ in range(4):
            p = e.alloc(8)
            args += [p[0], p[1]]
        e.call(U004A + 0x004E, args)
        out = dict(c)
        out['rows'] = self.rows
        out['values_after'] = [struct.unpack('<H', e.rb(s * 16 + 0x3A, 2))[0] for s in self.items]
        return out


def cases(n, seed=0x004E):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        items = []
        for _ in range(rng.randrange(1, 6)):
            it = bytearray(rng.randrange(256) for _ in range(ITEM))
            name = ''.join(rng.choice('ABCDEFGHIJKLMNOPQRSTUVWXYZ +') for _ in range(rng.choice([0, 3, 10, 20, 25, 29, 30, rng.randrange(41)])))
            it[0] = len(name)
            it[1:1 + len(name)] = name.encode('latin-1')
            struct.pack_into('<H', it, 0x3A, rng.choice([0, 0, 1, 7, 15, 16, 100, 2000, 65535, rng.randrange(65536)]))
            items.append(it.hex())
        cls = rng.choice(CLASSES + [0, 3, 256, rng.randrange(65536)])
        out.append({'class': cls, 'items': items})
    return out


def main(argv):
    o = ShopListOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 300
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_004a:004e', 'cases': [o.run(c) for c in cases(n)]}, sys.stdout,
              separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
