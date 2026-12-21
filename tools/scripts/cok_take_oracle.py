#!/usr/bin/env python3
"""Oracle for CoK v1.2 Take, GAME.OVR tpov_00b3:0a81 (with its overload check :006d, carry limit :0019 and weight add
:0053), and the money / items check tpov_00b3:0fb1.

Runs the program's own routines under unicorn (por_emu) on random cases: the current character's record (coin words
+0xEB + 2k, k = 0..6, weight word +0x17D), the strength allowance (the return of tpov_00e6:153b, trapped), the pool's
seven coin dwords DS:6B0C, a coin kind and an amount. Trapped and logged: the message box tpov_00e6:1827 (a code:
overloaded), the redraw START 521:b4b and root 614:45c. Then :0fb1 on the pool as Take left it and a stock list head
DS:6B28 (null or not). Output: JSON {"cases": [...]} with the record, pool, flags after; no game text is stored.

usage: python3 -P -E cok_take_oracle.py COK_DIR [N] > take.json
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U00B3, U00E6 = 0x2B8F2, 0x365A6
REC = 0x199
CUR, POOL, STOCK = 0x6096, 0x6B0C, 0x6B28


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class TakeOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        e.trap_ovr(U00E6 + 0x1827, self._box)
        e.trap_ovr(U00E6 + 0x153B, self._strength)
        e.trap_start(0x521, 0xB4B, self._redraw)
        e.trap_start(0x614, 0x45C, self._root)

    def _text(self, off, seg):
        e = self.e
        n = e.rb(seg * 16 + off, 1)[0]
        return e.rb(seg * 16 + off + 1, n).decode('latin-1')

    def _box(self, e):
        t = self._text(e.arg(0), e.arg(2))
        self.calls.append(['box', 'overloaded' if t.startswith('Overl') else '?'])
        e.pop_ret(4)

    def _strength(self, e):
        e.pop_ret(4, self.allowance)

    def _redraw(self, e):
        self.calls.append(['redraw'])
        e.pop_ret(0)

    def _root(self, e):
        self.calls.append(['root'])
        e.pop_ret(0)

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.calls = []
        self.allowance = c['allowance']
        rec = e.alloc(REC)
        e.wb(rec[0] * 16, bytes.fromhex(c['record']))
        e.set_dsptr(CUR, rec)
        e.wb(e.ds(POOL), struct.pack('<7I', *c['pool']))
        e.call(U00B3 + 0x0A81, [rec[0], rec[1], c['amount'], c['kind']])
        out = dict(c)
        out['record_after'] = e.rb(rec[0] * 16, REC).hex()
        out['pool_after'] = list(struct.unpack('<7I', e.rb(e.ds(POOL), 28)))
        out['calls'] = self.calls
        e.wb(e.ds(STOCK), struct.pack('<HH', *((0x10, 0x2000) if c['stock'] else (0, 0))))
        flags = e.alloc(4)
        e.wb(flags[0] * 16, b'\x55\x55\x55\x55')
        e.call(U00B3 + 0x0FB1, [flags[0], flags[1], flags[0], flags[1] + 2])
        f = e.rb(flags[0] * 16, 4)
        out['has_money'], out['has_items'] = f[0], f[2]
        return out


def cases(n, seed=0x0A81):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        rec = bytearray(rng.randrange(256) for _ in range(REC))
        for k in range(7):
            struct.pack_into('<H', rec, 0xEB + 2 * k, rng.choice([0, 3, 65500, rng.randrange(65536)]))
        allowance = rng.choice([0, 500, 1000, rng.randrange(3000)])
        limit = allowance + 1500
        weight = rng.choice([0, limit - rng.randrange(200), limit, limit + 10, rng.randrange(5000), rng.randrange(65536)])
        struct.pack_into('<H', rec, 0x17D, weight & 0xFFFF)
        pool = [rng.choice([0, 0, 0, 5, 100, 70000, 0xFFFFFFF0, rng.randrange(1 << 32)]) for _ in range(7)]
        if rng.random() < 0.15:
            pool = [0] * 7
        out.append({'record': rec.hex(), 'allowance': allowance, 'pool': pool, 'kind': rng.randrange(7),
                    'amount': rng.choice([0, 1, 7, 100, 1000, 65535, rng.randrange(65536)]),
                    'stock': rng.random() < 0.5})
    return out


def main(argv):
    o = TakeOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 400
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00b3:0a81, :0fb1', 'cases': [o.run(c) for c in cases(n)]},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
