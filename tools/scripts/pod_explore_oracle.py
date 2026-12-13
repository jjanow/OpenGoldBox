#!/usr/bin/env python3
"""Pools of Darkness v1.10: run the exploring routines under unicorn on made-up states (docs/re/pod-explore.md).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages,
so run with python3 -P -E):
    pod_explore_oracle.py GAMEDIR [N] > explore.json

Routines (GAME.OVR offsets from retrore address-map):
  clock    tpov_00b2:02e7(unit, count): the seven counters at global bytes 4-10, the carry pass tpov_00b2:01e9 (ages
           at record +0xB0 on the year), the effect countdown tpov_00b2:0000 (effect removal tpov_00e2:0104 logged).
  overland tpov_0068:0153: the overland move (the marker routines root:6e21 / root:6e00 / tpov_00ff:00cc /
           tpov_00ff:0000 stubbed), then the clock (3, 12).
  forward  tpov_0068:0000: the forward key's edge clamp, global byte 0x20.
  move3d   tpov_0068:00a4: the 3D move (the sound root:5a00 and the delay root:76ac stubbed), the map reads, the clock.
  step     tpov_0068:0664: the step by game mode and $0003 (the redraw tpov_00ec:301c and tpov_0111:096e stubbed).

State per case: the 1,024-byte global area at DS:87F8 (one of eight random bases, the bytes the routines read
overridden per case), one of eight random 16 x 16 maps (four planes) at DS:A9EA, the
position DS:A9F3-A9F5, the modes, DS:C580, and a party of 0-4 records (list DS:9CF2, next at +0x1E3) with 0-3 effects
each (list at +0x143, 9 bytes: id, word duration at +1, next at +5). Output: the case and the program's results.
Nothing from the game is stored: the states are random, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

T0068, T00B2, T012A, T00EC, T0111, T00FF, T00E2 = 0xD577, 0x2780D, 0x3C671, 0x36EBA - 0x301C, 0x3C282 - 0x96E, 0x37F6B, 0x31914 - 0x104
CLOCK, OVERLAND, FORWARD, MOVE3D, STEP = T00B2 + 0x2E7, T0068 + 0x153, T0068 + 0x0, T0068 + 0xA4, T0068 + 0x664
REC, GLOBAL, NEXT, EFFECTS, BASES = 0x1FE, 0x400, 0x1E3, 0x143, 8


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        for off, n in ((0x5A00, 2), (0x76AC, 2), (0x6E21, 0), (0x6E00, 0)):
            e.trap_start(0, off, self._stub('root:%04x' % off, n))
        e.trap_ovr(T00FF + 0xCC, self._stub('tpov_00ff:00cc', 0))
        e.trap_ovr(T00FF, self._stub('tpov_00ff:0000', 0))
        e.trap_ovr(T00EC + 0x301C, self._stub('tpov_00ec:301c', 0))
        e.trap_ovr(T0111 + 0x96E, self._stub('tpov_0111:096e', 0))
        e.trap_ovr(T00E2 + 0x104, self._expire)

    def _stub(self, name, n):
        def f(e):
            self.calls.append(name)
            e.pop_ret(n)
        return f

    def _expire(self, e):
        # tpov_00e2:0104: on the stack the effect (off, seg) nearest, then the id word, then the member (off, seg).
        # Stubbed as the list removal (the spells' side of it is another lane's): the effect is unlinked, logged.
        eff = (e.arg(2), e.arg(0))
        member = (e.arg(8), e.arg(6))
        m = self.members.index(member)
        k = self.effects[m].index(eff)
        self.calls.append('expire %d %d' % (m, k))
        prev, cur = None, self._ptr(member[0] * 16 + EFFECTS)
        while cur != (0, 0) and cur != eff:
            prev, cur = cur, self._ptr(cur[0] * 16 + cur[1] + 5)
        nxt = self._ptr(eff[0] * 16 + eff[1] + 5)
        at = member[0] * 16 + EFFECTS if prev is None else prev[0] * 16 + prev[1] + 5
        e.wb(at, struct.pack('<HH', nxt[1], nxt[0]))
        e.pop_ret(10)

    def _ptr(self, lin):
        o, sg = struct.unpack('<HH', self.e.rb(lin, 4))
        return sg, o

    def setup(self, c):
        e = self.e
        e.reset_heap()
        self.calls = []
        g = e.alloc(GLOBAL)
        e.set_dsptr(0x87F8, g)
        gb = bytearray(bytes.fromhex(self.bases[c['base']]))
        for k, v in c['g'].items():
            gb[int(k, 16)] = v
        e.wb(g[0] * 16, bytes(gb))
        self.g = g
        mp = e.alloc(0x400)
        e.wb(mp[0] * 16, bytes.fromhex(self.maps[c['map']]))
        e.set_dsptr(0xA9EA, mp)
        for k, v in (('A9F3', c['x']), ('A9F4', c['y']), ('A9F5', c['facing']), ('A9F6', 0x77), ('A9F7', 0x77),
                     ('880C', c['mode']), ('C580', c['script'])):
            e.set_dsb(int(k, 16), v & 0xFF)
        e.wb(e.ds(0x82E6), bytes(c.get('flags', [0] * 8)) + bytes(0x48 - len(c.get('flags', [0] * 8))))
        self.members, self.effects = [], []
        for p in c['party']:
            self.members.append(e.alloc(REC))
            self.effects.append([e.alloc(9) for _ in p['effects']])
        for i, p in enumerate(c['party']):
            b = bytearray(REC)
            struct.pack_into('<H', b, 0xB0, p['age'])
            nxt = self.members[i + 1] if i + 1 < len(self.members) else (0, 0)
            struct.pack_into('<HH', b, NEXT, nxt[1], nxt[0])
            head = self.effects[i][0] if self.effects[i] else (0, 0)
            struct.pack_into('<HH', b, EFFECTS, head[1], head[0])
            e.wb(self.members[i][0] * 16, b)
            for k, (eid, dur) in enumerate(p['effects']):
                eb = bytearray(9)
                eb[0] = eid
                struct.pack_into('<H', eb, 1, dur)
                nx = self.effects[i][k + 1] if k + 1 < len(self.effects[i]) else (0, 0)
                struct.pack_into('<HH', eb, 5, nx[1], nx[0])
                e.wb(self.effects[i][k][0] * 16, eb)
        e.set_dsptr(0x9CF2, self.members[0] if self.members else (0, 0))

    def run(self, c):
        e = self.e
        self.setup(c)
        r = {'routine': c['routine']}
        if c['routine'] == 'clock':
            e.call(CLOCK, [c['count'], c['unit']])  # pushed count, then unit (Ghidra's param_1 is the last pushed)
        else:
            e.call({'overland': OVERLAND, 'forward': FORWARD, 'move3d': MOVE3D, 'step': STEP}[c['routine']])
        g = e.rb(self.g[0] * 16, GLOBAL)
        r['globals'] = {'%x' % i: g[i] for i in list(range(2, 0x0B)) + [0x16, 0x17, 0x20, 0x24, 0x25]}
        r['pos'] = [e.dsb(0xA9F3 + k) for k in range(5)]
        r['ages'] = [struct.unpack('<H', e.rb(m[0] * 16 + 0xB0, 2))[0] for m in self.members]
        r['durations'] = [[struct.unpack('<H', e.rb(x[0] * 16 + 1, 2))[0] for x in xs] for xs in self.effects]
        r['flags'] = list(e.rb(e.ds(0x82E6), 8))
        r['calls'] = self.calls
        return r


def rmap(rng):
    walls = [rng.choice([0, 0, 0, rng.randrange(256)]) for _ in range(512)]
    ev = [rng.randrange(256) for _ in range(256)]
    bars = [rng.randrange(256) for _ in range(256)]
    return bytes(walls + ev + bars).hex()


def case(rng, routine):
    g = {}
    for k, lim in enumerate([10, 10, 6, 24, 30, 12, 100]):
        g['%x' % (4 + k)] = rng.choice([rng.randrange(lim), lim - 1, lim, rng.randrange(256)]) if rng.random() < 0.3 else rng.randrange(lim)
    g['2'] = rng.choice([0, 0xFF, rng.randrange(256)])
    g['18'] = rng.randrange(256)
    g['24'] = rng.choice([rng.randrange(38), 0, 37, rng.randrange(256)])
    g['25'] = rng.choice([rng.randrange(15), 0, 14, rng.randrange(256)])
    party = []
    for _ in range(rng.choice([0, 1, 2, 3, 4]) if routine == 'clock' else rng.choice([0, 1, 2])):
        party.append({'age': rng.choice([rng.randrange(0x10000), 0xFFFF, 20]),
                      'effects': [(rng.randrange(256), rng.choice([0, 1, 5, 9, 10, 11, 60, 600, rng.randrange(0x10000)]))
                                  for _ in range(rng.randrange(4))]})
    c = {'routine': routine, 'base': rng.randrange(BASES), 'g': g, 'map': rng.randrange(BASES), 'party': party,
         'x': rng.choice([rng.randrange(16), 0, 15, 0xFF, 16]) if routine == 'forward' else rng.randrange(16),
         'y': rng.choice([rng.randrange(16), 0, 15, 0xFF, 16]) if routine == 'forward' else rng.randrange(16),
         'facing': rng.choice([0, 2, 4, 6]) if routine != 'overland' else rng.randrange(9),
         'mode': rng.choice([4, 4, 3, 2, 1]) if routine == 'step' else (rng.choice([4, 4, 3, 2]) if routine == 'clock' else (3 if routine == 'overland' else 4)),
         'script': rng.choice([0, 0x50, 16, 17, rng.randrange(1, 90)])}
    if routine == 'step' and c['mode'] == 3:
        c['facing'] = rng.randrange(9)
    if c['mode'] == 2:
        c['flags'] = [rng.choice([0, 1]) for _ in range(8)]
    if routine == 'clock':
        c['unit'] = rng.randrange(7)
        c['count'] = rng.choice([1, 1, 2, 12, rng.randrange(1, 40)])

    return c


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 200
    o = Oracle(sys.argv[1])
    rng = random.Random(1760)
    o.bases = [bytes(rng.randrange(256) for _ in range(GLOBAL)).hex() for _ in range(BASES)]
    o.maps = [rmap(rng) for _ in range(BASES)]
    out = []
    for routine in ('clock', 'overland', 'forward', 'move3d', 'step'):
        for _ in range(n):
            c = case(rng, routine)
            c['result'] = o.run(c)
            out.append(c)
    json.dump({'bases': o.bases, 'maps': o.maps, 'cases': out}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
