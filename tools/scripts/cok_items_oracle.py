#!/usr/bin/env python3
"""Oracle for CoK v1.2's Halve (tpov_00a8:2234), Join (tpov_00a8:22e4) and Appraise (tpov_00b3:1929).

Runs the program's own routines under unicorn (por_emu) on random cases (fixed seed), on a made-up current character
(DS:6096) whose item list (+0x143, linked by +0x2A/+0x2C) is built from the case:
- halve: Halve on the list item `at`; GetMem (root:a69f) gives a block from the private arena; the row-24 message
  tpov_00e6:1827 is logged.
- join: Join on the list item `at`; the list removal tpov_00e6:1697 runs for real, its FreeMem (root:a6b4) is trapped.
- appraise: Appraise with the menu tpov_00fd:03e2 answering from the case's keys (logged), the dice tpov_00db:1216
  (the case's rolls, logged with sides / count), Random root:b5d9 (the case's draws, logged with n; root:b5b3 / b5b7
  that convert it run for real), the strength allowance tpov_00e6:153b (the case's), the recount tpov_00e6:0d20, the
  member line tpov_00e6:199d, the window root:5d70, the text root:5563 and the overload key wait root:5d5b / root:659c
  trapped (logged where they matter); the overload check tpov_00b3:006d and the add-steel tpov_00b3:01f2 run for real.
Output: JSON {"halve": [...], "join": [...], "appraise": [...]}: the list after (each node's bytes with the link words
cleared, and which case item it is, or -1 for a new one), the record and pool after, the logs. Nothing from the game
is stored.

usage: python3 -P -E cok_items_oracle.py COK_DIR [N] > item_screens.json
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu, UC_X86_REG_DX  # noqa: E402
from cok_temple_oracle import find, rnd_record, rnd_pool, U00A8, U00B3, U00E6, U00FD, U00DB, REC, ITEM, CUR, POOL  # noqa: E402,E501

U00FD_MENU = U00FD + 0x03E2


class ItemsOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        e.trap_start(0, 0xA69F, self._getmem)
        e.trap_start(0, 0xA6B4, self._freemem)
        e.trap_ovr(U00E6 + 0x1827, self._logged('message', 4))
        e.trap_ovr(U00FD_MENU, self._menu)
        e.trap_ovr(U00DB + 0x1216, self._dice)
        e.trap_start(0, 0xB5D9, self._random)
        e.trap_ovr(U00E6 + 0x153B, self._strength)
        e.trap_ovr(U00E6 + 0x0D20, self._logged('recount', 4))
        e.trap_ovr(U00E6 + 0x199D, Emu.ret(10))
        e.trap_start(0, 0x5D70, Emu.ret(8))
        e.trap_start(0, 0x5563, Emu.ret(12))
        e.trap_start(0, 0x5D5B, self._logged('overloaded', 0))
        e.trap_start(0, 0x659C, Emu.ret(0, 0))

    def _logged(self, name, nbytes):
        def f(e):
            self.log.append([name])
            e.pop_ret(nbytes)
        return f

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _freemem(self, e):
        self.log.append(['free'])
        e.pop_ret(6)

    def _menu(self, e):
        k = self.keys.pop(0) if self.keys else 'E'
        self.log.append(['menu', k])
        e.pop_ret(22, 0 if k == '0' else ord(k))  # '0' in a case: the menu's 0 (Escape), which leaves as E does

    def _dice(self, e):
        self.log.append(['dice', e.arg(0) & 0xFF, e.arg(2) & 0xFF])
        e.pop_ret(4, self.rolls.pop(0) if self.rolls else 1)

    def _random(self, e):
        n = e.arg(0)
        r = self.draws.pop(0) % n if self.draws else 0
        self.log.append(['random', n, r])
        e.uc.reg_write(UC_X86_REG_DX, 0)
        e.pop_ret(2, r)

    def _strength(self, e):
        e.pop_ret(4, self.allowance)

    def place(self, c):
        e = self.e
        e.reset_heap()
        self.log = []
        self.rec = rec = e.alloc(REC)
        b = bytearray.fromhex(c['record'])
        self.nodes = []
        prev = None
        for it in reversed(c['items']):
            p = e.alloc(ITEM)
            ib = bytearray.fromhex(it)
            struct.pack_into('<HH', ib, 0x2A, *(prev[1], prev[0]) if prev else (0, 0))
            e.wb(p[0] * 16, ib)
            prev = p
            self.nodes.insert(0, p)
        struct.pack_into('<HH', b, 0x143, *(prev[1], prev[0]) if prev else (0, 0))
        e.wb(rec[0] * 16, b)
        e.set_dsptr(CUR, rec)
        e.wb(e.ds(POOL), struct.pack('<5I', *c.get('pool', [0] * 5)))
        return rec

    def after(self, out):
        e, rec = self.e, self.rec
        r = e.rb(rec[0] * 16, REC)
        off, seg = struct.unpack_from('<HH', r, 0x143)
        lst = []
        while (off or seg) and len(lst) < 40:
            ib = bytearray(e.rb(seg * 16 + off, ITEM))
            nxt = struct.unpack_from('<HH', ib, 0x2A)
            struct.pack_into('<HH', ib, 0x2A, 0, 0)
            src = [k for k, p in enumerate(self.nodes) if p == (seg, off)]
            lst.append({'from': src[0] if src else -1, 'item': ib.hex()})
            off, seg = nxt
        r = bytearray(r)
        struct.pack_into('<HH', r, 0x143, 0, 0)
        out['record_after'] = r.hex()
        out['list_after'] = lst
        out['pool_after'] = list(struct.unpack('<5I', e.rb(e.ds(POOL), 20)))
        out['log'] = self.log
        return out

    def halve(self, c):
        self.place(c)
        seg, off = self.nodes[c['at']]
        self.e.call(U00A8 + 0x2234, [seg, off])
        return self.after(dict(c))

    def join(self, c):
        self.place(c)
        seg, off = self.nodes[c['at']]
        self.e.call(U00A8 + 0x22E4, [seg, off])
        return self.after(dict(c))

    def appraise(self, c):
        e = self.e
        self.place(c)
        self.keys, self.rolls, self.draws = list(c['keys']), list(c['rolls']), list(c['draws'])
        self.allowance = c['allowance']
        res = e.alloc(2)
        e.wb(res[0] * 16, b'\xee')
        e.call(U00B3 + 0x1929, [res[0], res[1]])
        out = dict(c)
        out['result'] = e.rb(res[0] * 16, 1)[0]
        return self.after(out)


def rnd_item(rng, like=None):
    if like is not None and rng.random() < 0.6:
        b = bytearray.fromhex(like)
        for k in rng.sample([0x00, 0x10, 0x34, 0x35, 0x3A, 0x3D, 0x3E] + [rng.choice([0x2E, 0x2F, 0x31, 0x36, 0x37, 0x38])]
                            * rng.choice([0, 0, 0, 1]), 3):
            b[k] = rng.randrange(256)
        b[0x3C] = rng.choice([0, 1, 1, 2, b[0x3C]])
    else:
        b = bytearray(rng.randrange(256) for _ in range(ITEM))
        b[0x3C] = rng.choice([0, 0, 1, 5, 200])
    b[0x39] = rng.choice([0, 1, 2, 3, 10, 100, 128, 200, 255, rng.randrange(256)])
    return b.hex()


def rnd_list(rng):
    n = rng.choice([1, 1, 2, 3, 4, 6, 9])
    first = rnd_item(rng)
    return [first] + [rnd_item(rng, first) for _ in range(n - 1)]


def cases(n, seed=0x2234):
    rng = random.Random(seed)
    halve, join, appraise = [], [], []
    for _ in range(n):
        items = rnd_list(rng)
        halve.append({'record': rnd_record(rng), 'items': items, 'at': rng.randrange(len(items))})
        items = rnd_list(rng)
        rng.shuffle(items)
        join.append({'record': rnd_record(rng), 'items': items, 'at': rng.randrange(len(items))})
        rec = bytearray.fromhex(rnd_record(rng))
        struct.pack_into('<H', rec, 0xF5, rng.choice([0, 0, 1, 2, 5, rng.randrange(65536)]))
        struct.pack_into('<H', rec, 0xF7, rng.choice([0, 0, 1, 3, rng.randrange(65536)]))
        allowance = rng.choice([0, 500, 1000, rng.randrange(3000)])
        limit = allowance + 1500
        struct.pack_into('<H', rec, 0x17D, rng.choice([0, 100, limit - 1, limit, limit - rng.randrange(3000) & 0xFFFF,
                                                       rng.randrange(65536)]))
        rec[0x142] = rng.choice([0, 3, 3, 15, 16, rng.randrange(256)])
        appraise.append({'record': rec.hex(), 'pool': rnd_pool(rng),
                         'items': [rnd_item(rng) for _ in range(rng.choice([0, 1, 2, 3]))],
                         'keys': ''.join(rng.choice('GGJJKKKSE0') for _ in range(rng.choice([1, 2, 4, 8]))),
                         'rolls': [rng.choice([1, 25, 26, 50, 51, 70, 71, 90, 91, 99, 100, 10, 11, 20, 21, 40, 41,
                                               rng.randrange(1, 101)]) for _ in range(8)],
                         'draws': [rng.randrange(65536) for _ in range(8)], 'allowance': allowance})
    return halve, join, appraise


def main(argv):
    o = ItemsOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 300
    h, j, a = cases(n)
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00a8:2234 / 22e4, tpov_00b3:1929',
               'halve': [o.halve(c) for c in h], 'join': [o.join(c) for c in j],
               'appraise': [o.appraise(c) for c in a]}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
