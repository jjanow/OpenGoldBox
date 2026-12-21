#!/usr/bin/env python3
"""Oracle for CoK v1.2 Id on the Items page, GAME.OVR tpov_00a8:2a59 (item far ptr, var flag far ptr).

Runs the program's own routine under unicorn (por_emu) on random cases: the current character's five coin words
+0xEB..+0xF3, the pool's five coin dwords DS:6B0C..6B1C, the item's identify bits +0x35 and the answer to
"Is It a Deal? " (tpov_00fd:177f, trapped). The money routines run as the program has them (tpov_00a8:3424,
tpov_00b3:00d3 / :0155 / :018f). Trapped and logged: the boxes root:56bc (a code: offer, nothing-new, looks-like),
the message tpov_00e6:1827 (no money), the naming tpov_00e6:0488, the redraw root:b4b. Output: JSON {"cases": [...]}
with the record, the pool and the item after and the var flag; nothing from the game is stored beyond the codes.

usage: python3 -P -E cok_identify_oracle.py COK_DIR [N] > identify.json
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U00A8, U00E6, U00FD = 0x26D6B, 0x365A6, 0x3AE3F
REC, ITEM = 0x199, 0x3F
CUR, POOL = 0x6096, 0x6B0C
BOX, CLEAR, REDRAW = (0x521, 0x4AC), (0x128, 0x7E6), (0x521, 0xB4B)


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class IdentifyOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        e.trap_ovr(U00E6 + 0x1827, self._message)
        e.trap_ovr(U00E6 + 0x0488, self._name)
        e.trap_ovr(U00FD + 0x177F, self._ask)
        e.trap_start(*BOX, self._box)
        e.trap_start(*CLEAR, Emu.ret(8))
        e.trap_start(*REDRAW, self._redraw)

    def _text(self, off, seg):
        e = self.e
        n = e.rb(seg * 16 + off, 1)[0]
        return e.rb(seg * 16 + off + 1, n).decode('latin-1')

    def _message(self, e):
        t = self._text(e.arg(0), e.arg(2))
        self.calls.append(['message', 'nomoney' if 'enough' in t.lower() else '?'])
        e.pop_ret(4)

    def _name(self, e):
        self.calls.append(['name'])
        e.pop_ret(16)

    def _ask(self, e):
        e.pop_ret(10, self.answer)

    def _redraw(self, e):
        self.calls.append(['redraw'])
        e.pop_ret(0)

    def _box(self, e):
        t = self._text(e.arg(0), e.arg(2)).lower()
        code = 'offer' if 'identify' in t else 'nothing' if 'new' in t else 'looks' if 'looks' in t else '?'
        self.calls.append(['box', code])
        e.pop_ret(18)

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.calls = []
        self.answer = ord(c['answer'])
        rec = e.alloc(REC)
        b = bytearray.fromhex(c['record'])
        for k, v in enumerate(c['coins']):
            struct.pack_into('<H', b, 0xEB + 2 * k, v)
        e.wb(rec[0] * 16, b)
        e.set_dsptr(CUR, rec)
        e.wb(e.ds(POOL), struct.pack('<5I', *c['pool']))
        it = e.alloc(ITEM + 1)
        e.wb(it[0] * 16, bytes.fromhex(c['item']))
        fl = e.alloc(2)
        e.wb(fl[0] * 16, bytes([c['flag']]))
        e.call(U00A8 + 0x2A59, [it[0], it[1], fl[0], fl[1]])
        r = e.rb(rec[0] * 16, REC)
        out = dict(c)
        out['record_after'] = r.hex()
        out['pool_after'] = list(struct.unpack('<5I', e.rb(e.ds(POOL), 20)))
        out['item_after'] = e.rb(it[0] * 16, ITEM).hex()
        out['flag_after'] = e.rb(fl[0] * 16, 1)[0]
        out['calls'] = self.calls
        return out


def cases(n, seed=0x2A59):
    rng = random.Random(seed)
    out = []
    small = lambda: rng.choice([0, 1, 49, 50, 99, 100, 101, 250, 5000, 4999, 5050, rng.randrange(65536)])  # noqa: E731
    for _ in range(n):
        it = bytearray(rng.randrange(256) for _ in range(ITEM))
        it[0x35] = rng.choice([0, 0, 1, 7, 8, 0xF8, 0xF9, rng.randrange(256)])
        coins = [rng.choice([0, 0, small()]) for _ in range(5)]
        pool = [rng.choice([0, 0, small(), rng.randrange(1 << 32)]) for _ in range(5)]
        out.append({'record': bytes(rng.randrange(256) for _ in range(REC)).hex(), 'item': it.hex(), 'coins': coins,
                    'pool': pool, 'flag': rng.choice([0, 0, 1, 2]), 'answer': rng.choice('YYYYN')})
    return out


def main(argv):
    o = IdentifyOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 400
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00a8:2a59', 'cases': [o.run(c) for c in cases(n)]}, sys.stdout,
              separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
