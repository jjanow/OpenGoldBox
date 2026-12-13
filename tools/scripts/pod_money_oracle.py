#!/usr/bin/env python3
"""Pools of Darkness v1.10: the money routines of unit tpov_00b5 under unicorn on made-up parties.

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_money_oracle.py GAMEDIR [N] > pod_money.json

Kinds (docs/re/pod-town.md section 8; each routine called directly):
  over     :005e(member, n, room)    the carry test
  addplat  :010d(n)                  platinum to DS:9CEE, the rest to the pool
  trade    :0368(from, to, n, kind)  Trade's coins (pointers to pointers)
  pool     :0453                     Pool, the party list DS:9CF2 (link +0x1E3)
  share    :0567                     Share
  drop     :0966(member, n, kind)    coins dropped (DS:880C the screen)
  take     :09f5(member, n, kind)    Take from the pool
The strength allowance tpov_00ec:178d answers each member's case value; the message box tpov_00ec:1aac and the root
routines 047f:0d1a, 0670:0311 after it are logged. A member is a zero record but for the money words 0x14B..0x150, the
weight 0x1E1 and the NPC byte 0x147. Output: JSON {"cases": [...]}; nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U00B5, U00EC = 0x285CF, 0x33E9E
ALLOW, BOX = U00EC + 0x178D, U00EC + 0x1AAC
REC = 0x1FE
ENTRY = {'over': 0x005E, 'addplat': 0x010D, 'trade': 0x0368, 'pool': 0x0453, 'share': 0x0567, 'drop': 0x0966,
         'take': 0x09F5}


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class MoneyOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        e.trap_ovr(ALLOW, self._allow)
        e.trap_ovr(BOX, self._log('box', 4))
        e.trap_start(0x47F, 0xD1A, self._log('root:550a', 0))
        e.trap_start(0x670, 0x311, self._log('root:6a11', 0))

    def _log(self, name, nbytes):
        def f(e):
            self.calls.append(name)
            e.pop_ret(nbytes)
        return f

    def _allow(self, e):
        m = self.recs.index((e.arg(2), e.arg(0)))
        e.pop_ret(4, self.members[m]['allow'] & 0xFFFF)

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.calls, self.members = [], c['members']
        self.recs = [e.alloc(REC) for _ in self.members]
        for i, (r, m) in enumerate(zip(self.recs, self.members)):
            b = bytearray(REC)
            struct.pack_into('<3H', b, 0x14B, *m['coins'])
            struct.pack_into('<H', b, 0x1E1, m['weight'])
            b[0x147] = m['npc']
            nxt = self.recs[i + 1] if i + 1 < len(self.recs) else (0, 0)
            struct.pack_into('<HH', b, 0x1E3, nxt[1], nxt[0])
            e.wb(r[0] * 16, b)
        e.set_dsptr(0x9CF2, self.recs[0])
        e.set_dsptr(0x9CEE, self.recs[0])
        for k in range(3):
            e.set_dsw(0xA7BE + 4 * k, c['pool'][k] & 0xFFFF)
            e.set_dsw(0xA7C0 + 4 * k, c['pool'][k] >> 16)
        e.set_dsb(0x880C, c.get('screen', 0))
        e.set_dsb(0xAE62, 0xEE)
        n, kind = c.get('n', 0), c.get('kind_', 0)
        r0 = self.recs[0]
        k = c['kind']
        at = U00B5 + ENTRY[k]
        out = dict(c)
        if k == 'over':
            room = e.alloc(4)
            ax, _ = e.call(at, [r0[0], r0[1], n >> 16, n & 0xFFFF, room[0], room[1]])
            out['ret'] = ax & 0xFF
            out['room'] = struct.unpack('<I', e.rb(room[0] * 16, 4))[0]
        elif k == 'addplat':
            e.call(at, [n & 0xFFFF])
        elif k == 'trade':
            pp = e.alloc(8)
            e.wb(pp[0] * 16, struct.pack('<HHHH', 0, self.recs[0][0], 0, self.recs[1][0]))
            e.call(at, [pp[0], 0, pp[0], 4, n >> 16, n & 0xFFFF, kind])
        elif k in ('pool', 'share'):
            e.call(at)
        else:  # drop, take
            e.call(at, [r0[0], r0[1], n >> 16, n & 0xFFFF, kind])
        out['after'] = [list(struct.unpack('<3H', e.rb(r[0] * 16 + 0x14B, 6))) +
                        [struct.unpack('<H', e.rb(r[0] * 16 + 0x1E1, 2))[0]] for r in self.recs]
        out['pool_after'] = [e.dsw(0xA7BE + 4 * k2) | e.dsw(0xA7C0 + 4 * k2) << 16 for k2 in range(3)]
        out['flag'] = e.dsb(0xAE62)
        out['calls'] = self.calls
        return out


def rnd_member(rng):
    coins = [rng.choice([0, 0, 1, 5, 100, 1000, 30000, rng.randrange(0x10000)]) for _ in range(3)]
    allow = rng.choice([0, 100, 500, 1000, 2000, 5000, 64000, rng.randrange(0x10000)])
    weight = rng.choice([sum(coins) & 0xFFFF, rng.randrange(0x10000), (allow + 1500) & 0xFFFF,
                         ((allow + 1500) - rng.randrange(0, 50)) & 0xFFFF, rng.randrange(0, 3000)])
    npc = rng.choice([0, 0, 0, 0xB3, 0x80, 0x81, 0xFF, 1, 0x7F])
    return {'coins': coins, 'weight': weight, 'allow': allow, 'npc': npc}


def rnd_dword(rng):
    return rng.choice([0, 1, 2, 7, 50, 999, 0xFFFF, 0x10000, 0x7FFFFFFF, 0x80000000, 0xFFFFFFFF,
                       rng.randrange(0x10000), rng.randrange(1 << 32)])


def cases(n, seed=17631):
    rng = random.Random(seed)
    kinds = list(ENTRY)
    out = []
    for i in range(n):
        k = kinds[i % len(kinds)]
        c = {'kind': k, 'pool': [rnd_dword(rng) for _ in range(3)], 'n': rnd_dword(rng), 'kind_': rng.randrange(3),
             'screen': rng.choice([0, 1, 6, 10, 2])}
        if k in ('addplat', 'drop', 'take') or rng.random() < 0.5:
            c['n'] = rng.choice([0, 1, 5, 100, 1500, 0xFFFF, rng.randrange(0x10000)])
        if k == 'share' and rng.random() < 0.7:
            c['pool'] = [rng.randrange(0, 20000) for _ in range(3)]
        c['members'] = [rnd_member(rng) for _ in range(2 if k == 'trade' else rng.randrange(1, 7))]
        if k == 'share' and not any(m['npc'] in (0, 0xB3) for m in c['members']):
            c['members'][0]['npc'] = 0
        out.append(c)
    return out


def main(argv):
    gamedir = argv[1]
    n = int(argv[2]) if len(argv) > 2 else 700
    o = MoneyOracle(gamedir)
    json.dump({'cases': [o.run(c) for c in cases(n)]}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
