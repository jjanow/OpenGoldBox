#!/usr/bin/env python3
"""Pools of Darkness v1.10: the shop's Buy, the carry test and ROB under unicorn on made-up states.

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_shop_oracle.py GAMEDIR [N] > pod_shop.json

Kinds (docs/re/pod-town.md):
  carry  tpov_00aa:2dd0 (OVR 0x26661), pushed (record, stack flag, item): the carry test every Buy and Take runs. The
         stat recalculation tpov_00ec:0ebf it calls first is stubbed (the record's item count 0x1A6 and carried weight
         0x1E1 are the case's); the strength allowance tpov_00ec:178d and the strength code run.
  rob    the ROB handler tpov_0040:1556 (OVR 0x179C): the operand loader tpov_0055:0000 and the operand reads
         tpov_0055:0136 answer the case's (who, pct, chance); the money routine tpov_0055:1314 and the item routine
         tpov_0055:1399 run; the dice tpov_00e2:1374 (pushed (1, 100)) answers the case's rolls in order; the unready
         tpov_00aa:1845 and the removal tpov_00ec:18ef are logged (member, item index) and return.
  buy    Buy tpov_0052:0484 (OVR 0x6080) on DS:9CEE's record: the list tpov_0052:00d2 answers the case's stock item
         (63 bytes) with Return, then Escape (DS:AAE6 = 1); the header :0020, the copy step :035e (answer: refused or
         not), the "not enough" box tpov_00ec:1aac and root:14f4 are logged. Global byte 0x27 ($0028) is the price
         class; DS:A7BE the pool's platinum (dword).
Output: JSON {"cases": [...]} with each case's inputs and the program's answers. Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U0040, U0052, U0055, U00AA, U00E2, U00EC = 0x246, 0x5BFC, 0x65EB, 0x23891, 0x31810, 0x33E9E
CARRY = U00AA + 0x2DD0
RECALC = U00EC + 0x0EBF
ROB = U0040 + 0x1556
OPLOAD, OPREAD = U0055 + 0x0000, U0055 + 0x0136
DICE = U00E2 + 0x1374
UNREADY, REMOVE = U00AA + 0x1845, U00EC + 0x18EF
BUY, HEADER, LIST, COPY = U0052 + 0x0484, U0052 + 0x0020, U0052 + 0x00D2, U0052 + 0x035E
POOR = U00EC + 0x1AAC
REC, ITEM, GLOBAL = 0x1FE, 0x3F, 0x400


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class ShopOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        e.trap_ovr(RECALC, self._log('recalc', 4))
        e.trap_ovr(OPLOAD, self._log('opload', 2))
        e.trap_ovr(OPREAD, self._opread)
        e.trap_ovr(DICE, self._dice)
        e.trap_ovr(UNREADY, self._item('unready', 4))
        e.trap_ovr(REMOVE, self._item('remove', 8))
        e.trap_ovr(HEADER, self._log('header', 0))
        e.trap_ovr(LIST, self._list)
        e.trap_ovr(COPY, self._copy)
        e.trap_ovr(POOR, self._log('poor', 4))
        e.trap_start(0, 0x14F4, self._log('root:14f4', 2))

    def _log(self, name, nbytes):
        def f(e):
            self.calls.append([name])
            e.pop_ret(nbytes)
        return f

    def _opread(self, e):
        k = e.arg(0) & 0xFF
        self.calls.append(['opread', k])
        e.pop_ret(2, self.operands[k - 1])

    def _dice(self, e):
        n, s = e.arg(2) & 0xFF, e.arg(0) & 0xFF  # pushed (1, 100) as bytes (AH is left over)
        r = self.rolls.pop(0) if self.rolls else 1
        self.calls.append(['dice', n, s, r])
        e.pop_ret(4, r)

    def _where(self, ptr):
        for mi, items in enumerate(self.items):
            for ii, it in enumerate(items):
                if it == ptr:
                    return mi, ii
        return -1, -1

    def _item(self, name, nbytes):
        def f(e):
            ptr = (e.arg(2), e.arg(0))
            self.calls.append([name, *self._where(ptr)])
            e.pop_ret(nbytes)
        return f

    def _list(self, e):
        e2 = self.e
        ss = e2.uc.reg_read(__import__('unicorn').x86_const.UC_X86_REG_SS)
        key_off, item_off = e.arg(12), e.arg(8)
        if self.listed == 0:
            e2.wb(ss * 16 + item_off, struct.pack('<HH', self.stock[1], self.stock[0]))
            e2.wb(ss * 16 + key_off, [0x0D])
        else:
            e2.wb(ss * 16 + key_off, [0x1B])
        self.listed += 1
        self.calls.append(['list'])
        e.pop_ret(16)

    def _copy(self, e):
        e2 = self.e
        ss = e2.uc.reg_read(__import__('unicorn').x86_const.UC_X86_REG_SS)
        res_off = e.arg(0)
        e2.wb(ss * 16 + res_off, [self.refuse])
        self.calls.append(['copy', self.refuse])
        e.pop_ret(8)

    def _chain(self, rec, items):
        """Write items (lists of 63 bytes) as rec's item list; returns their pointers."""
        e = self.e
        ptrs = [e.alloc(ITEM + 1) for _ in items]
        for i, (p, b) in enumerate(zip(ptrs, items)):
            b = bytearray(b)
            nxt = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            struct.pack_into('<HH', b, 0x2A, nxt[1], nxt[0])
            e.wb(p[0] * 16, b)
        head = ptrs[0] if ptrs else (0, 0)
        e.wb(rec[0] * 16 + 0x1A7, struct.pack('<HH', head[1], head[0]))
        return ptrs

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.calls, self.rolls, self.listed, self.items = [], list(c.get('rolls', [])), 0, []
        g = e.alloc(GLOBAL + 16)
        e.set_dsptr(0x87F8, g)
        out = dict(c)
        if c['kind'] == 'carry':
            rec = e.alloc(REC)
            e.wb(rec[0] * 16, bytes.fromhex(c['record']))
            self.items = [self._chain(rec, [bytes.fromhex(x) for x in c['items']])]
            it = e.alloc(ITEM + 1)
            e.wb(it[0] * 16, bytes.fromhex(c['item']))
            ax, _ = e.call(CARRY, [rec[0], rec[1], c['flag'], it[0], it[1]])
            out['refused'] = ax & 0xFF
        elif c['kind'] == 'rob':
            recs = [e.alloc(REC) for _ in c['members']]
            for i, (r, m) in enumerate(zip(recs, c['members'])):
                b = bytearray(bytes.fromhex(m['record']))
                nxt = recs[i + 1] if i + 1 < len(recs) else (0, 0)
                struct.pack_into('<HH', b, 0x1E3, nxt[1], nxt[0])
                e.wb(r[0] * 16, b)
                self.items.append(self._chain(r, [bytes.fromhex(x) for x in m['items']]))
            e.set_dsptr(0x9CF2, recs[0])
            e.set_dsptr(0x9CEE, recs[c['current']])
            self.operands = [c['who'], c['pct'], c['chance']]
            e.call(ROB)
            out['money'] = [[struct.unpack('<H', e.rb(r[0] * 16 + 0x14B + 2 * k, 2))[0] for k in range(3)]
                            for r in recs]
        else:  # buy
            g_lin = g[0] * 16
            e.wb(g_lin + 0x27, [c['class']])
            rec = e.alloc(REC)
            e.wb(rec[0] * 16, bytes.fromhex(c['record']))
            e.set_dsptr(0x9CEE, rec)
            self.stock = e.alloc(ITEM + 1)
            e.wb(self.stock[0] * 16, bytes.fromhex(c['item']))
            e.set_dsw(0xA7CA, 0)
            e.set_dsw(0xA7CC, 0)
            e.set_dsw(0xA7BE, c['pool'] & 0xFFFF)
            e.set_dsw(0xA7C0, c['pool'] >> 16)
            e.set_dsb(0xAAE6, 1)
            self.refuse = c['refuse']
            e.call(BUY)
            out['member'] = struct.unpack('<H', e.rb(rec[0] * 16 + 0x14B, 2))[0]
            out['pool_after'] = e.dsw(0xA7BE) | e.dsw(0xA7C0) << 16
        out['calls'] = self.calls
        return out


def rnd_item(rng):
    b = bytearray(rng.randrange(256) for _ in range(ITEM))
    struct.pack_into('<H', b, 0x37, rng.choice([0, 1, 5, 24, 25, 60, 100, 255, 256, 1000, 3000, rng.randrange(0x10000)]))
    b[0x39] = rng.choice([0, 0, 0, 1, 2, 10, 20, 255])
    b[0x3C] = rng.choice([0, 1, 2, rng.randrange(256)])
    struct.pack_into('<H', b, 0x3A, rng.choice([0, 1, 7, 15, 16, 100, 1000, 0x7FFF, 0x8000, rng.randrange(0x10000)]))
    return b


def rnd_record(rng):
    b = bytearray(rng.randrange(256) for _ in range(REC))
    b[0x11] = rng.choice([3, 5, 7, 9, 12, 14, 16, 17, 18, 18, 18, 19, 22, 25])
    b[0x1C] = rng.choice([0, 1, 50, 51, 75, 76, 90, 91, 99, 100])
    return b


def cases(n, seed=17601):
    rng = random.Random(seed)
    out = []
    for i in range(n):
        k = ('carry', 'rob', 'buy')[i % 3]
        if k == 'carry':
            r = rnd_record(rng)
            r[0x1A6] = rng.choice([0, 5, 14, 15, 16, 17, 20])
            struct.pack_into('<H', r, 0x1E1, rng.choice([0, 100, 500, 1000, 1500, 2000, 5000, 9000, 12000,
                                                         rng.randrange(0x10000)]))
            it = rnd_item(rng)
            items = []
            for _ in range(rng.randrange(5)):
                x = rnd_item(rng)
                if rng.random() < 0.4:  # a stack partner: the compared fields equal
                    for o in (0x2E, 0x2F, 0x30, 0x31, 0x32, 0x33, 0x36, 0x37, 0x38, 0x3C, 0x3D, 0x3E):
                        x[o] = it[o]
                    if rng.random() < 0.3:
                        x[rng.choice([0x2E, 0x30, 0x36, 0x3C, 0x3E])] ^= 1
                items.append(x.hex())
            out.append({'kind': 'carry', 'record': r.hex(), 'items': items, 'item': it.hex(),
                        'flag': rng.choice([0, 1])})
        elif k == 'rob':
            ms = []
            for _ in range(rng.randrange(1, 4)):
                r = rnd_record(rng)
                items = []
                for _ in range(rng.randrange(6)):
                    x = rnd_item(rng)
                    x[0x34] = rng.choice([0, 0, 1])
                    items.append(x.hex())
                ms.append({'record': r.hex(), 'items': items})
            nitems = sum(len(m['items']) for m in ms)
            out.append({'kind': 'rob', 'members': ms, 'current': rng.randrange(len(ms)),
                        'who': rng.choice([0, 1, 1, 255]),
                        'pct': rng.choice([0, 1, 10, 25, 33, 50, 67, 99, 100, rng.randrange(101), 150, 255]),
                        'chance': rng.choice([0, 10, 50, 51, 60, 90, 91, 100, 140, 180, 200, 255]),
                        'rolls': [rng.randrange(1, 101) for _ in range(nitems)]})
        else:
            r = rnd_record(rng)
            struct.pack_into('<H', r, 0x14B, rng.choice([0, 1, 5, 50, 199, 200, 1000, 0x7FFF, 0xFFFF,
                                                         rng.randrange(0x10000)]))
            out.append({'kind': 'buy', 'record': r.hex(), 'item': rnd_item(rng).hex(),
                        'class': rng.choice([1, 2, 4, 8, 16, 16, 32, 64, 128, 0, 3, 17]),
                        'pool': rng.choice([0, 0, 1, 10, 100, 1000, 0xFFFF, 0x10000, 0x12345, rng.randrange(1 << 32)]),
                        'refuse': rng.choice([0, 0, 0, 1])})
    return out


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    n = int(argv[2]) if len(argv) > 2 else 900
    o = ShopOracle(argv[1])
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'cases': res}, sys.stdout, indent=None)
    sys.stdout.write('\n')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
