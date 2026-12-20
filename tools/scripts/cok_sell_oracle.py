#!/usr/bin/env python3
"""Oracle for CoK v1.2 Sell, GAME.OVR tpov_00a8:2822 (with its overload check tpov_00b3:006d and carry limit :0019).

Runs the program's own routine under unicorn (por_emu) on random cases: an item (value word +0x3A, count +0x39,
type +0x2E), the current character's steel word +0xF3 and weight word +0x17D, the strength allowance (the return of
tpov_00e6:153b, trapped), the pool's steel dword DS:6B1C and the answer to "Is It a Deal?" (tpov_00fd:177f, trapped).
Trapped and logged: the offer box root:56bc (only the number offered is kept), the message box tpov_00e6:1827 (a
code: sold / overloaded), the item removal tpov_00e6:1697, the naming tpov_00e6:0488. Output: JSON {"cases": [...]}
with the steel word, the pool dword and the weight word after; nothing from the game is stored beyond the codes.

usage: python3 -P -E cok_sell_oracle.py COK_DIR [N] > sell.json
"""
import json
import os
import random
import re
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U00A8, U00E6, U00FD = 0x26D6B, 0x365A6, 0x3AE3F
REC, ITEM = 0x199, 0x3F
CUR, POOL = 0x6096, 0x6B1C
OFFER, CLEAR = (0x521, 0x4AC), (0x128, 0x7E6)


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class SellOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        e.trap_ovr(U00E6 + 0x1827, self._box)
        e.trap_ovr(U00E6 + 0x0488, self._name)
        e.trap_ovr(U00E6 + 0x153B, self._strength)
        e.trap_ovr(U00E6 + 0x1697, self._removed)
        e.trap_ovr(U00FD + 0x177F, self._ask)
        e.trap_start(*OFFER, self._offer)
        e.trap_start(*CLEAR, Emu.ret(8))

    def _text(self, off, seg):
        e = self.e
        n = e.rb(seg * 16 + off, 1)[0]
        return e.rb(seg * 16 + off + 1, n).decode('latin-1')

    def _box(self, e):
        t = self._text(e.arg(0), e.arg(2))
        self.calls.append(['box', 'sold' if t.startswith('Sold') else 'overloaded' if t.startswith('Overl') else '?'])
        e.pop_ret(4)

    def _name(self, e):
        e.pop_ret(16)

    def _strength(self, e):
        self.calls.append(['allowance'])
        e.pop_ret(4, self.allowance)

    def _removed(self, e):
        self.calls.append(['remove'])
        e.pop_ret(8)

    def _ask(self, e):
        e.pop_ret(10, self.answer)

    def _offer(self, e):
        m = re.search(r'(\d+)', self._text(e.arg(0), e.arg(2)))
        self.calls.append(['offer', int(m.group(1)) if m else -1])
        e.pop_ret(18)

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.calls = []
        self.allowance, self.answer = c['allowance'], ord(c['answer'])
        rec = e.alloc(REC)
        b = bytearray.fromhex(c['record'])
        struct.pack_into('<H', b, 0xF3, c['steel'])
        struct.pack_into('<H', b, 0x17D, c['weight'])
        e.wb(rec[0] * 16, b)
        e.set_dsptr(CUR, rec)
        e.wb(e.ds(POOL), struct.pack('<I', c['pool']))
        it = e.alloc(ITEM + 1)
        e.wb(it[0] * 16, bytes.fromhex(c['item']))
        e.call(U00A8 + 0x2822, [it[0], it[1]])
        r = e.rb(rec[0] * 16, REC)
        out = dict(c)
        out['record_after'] = r.hex()
        out['steel_after'] = struct.unpack_from('<H', r, 0xF3)[0]
        out['weight_after'] = struct.unpack_from('<H', r, 0x17D)[0]
        out['pool_after'] = struct.unpack('<I', e.rb(e.ds(POOL), 4))[0]
        out['calls'] = self.calls
        return out


def cases(n, seed=0x2822):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        it = bytearray(rng.randrange(256) for _ in range(ITEM))
        it[0] = 0
        it[0x2E] = rng.choice([0x1E, 0x0C, 0x49, 0x1C, rng.randrange(0x80)])
        it[0x39] = rng.choice([0, 1, 1, 2, 5, 20, 40, rng.randrange(256)])
        struct.pack_into('<H', it, 0x3A, rng.choice([0, 1, 2, 3, 10, 150, 2000, 30000, rng.randrange(65536)]))
        allowance = rng.choice([0, 500, 1000, rng.randrange(3000)])
        limit = allowance + 1500
        weight = rng.choice([0, limit - rng.randrange(50), limit, limit + 10, rng.randrange(5000), rng.randrange(65536)])
        out.append({'record': bytes(rng.randrange(256) for _ in range(REC)).hex(), 'item': it.hex(), 'steel': rng.choice([0, 5, 65000, rng.randrange(65536)]),
                    'weight': weight & 0xFFFF, 'allowance': allowance,
                    'pool': rng.choice([0, 7, 0xFFFFFF00, rng.randrange(1 << 32)]),
                    'answer': rng.choice('YYYN')})
    return out


def main(argv):
    o = SellOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 400
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00a8:2822', 'cases': [o.run(c) for c in cases(n)]}, sys.stdout,
              separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
