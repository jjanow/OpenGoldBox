#!/usr/bin/env python3
"""Pools of Darkness v1.10: the round start tpov_00a1:0000 (OVR 0x1E642) run whole under unicorn (por_emu.py) on
made-up creatures, for GoldBox.Core's PodRoundStartProgramTests (docs/re/pod-combat.md section 5).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    pod_roundstart_oracle.py GAMEDIR [N, default 800] > roundstart.json

Each case: one 510-byte record (memorised spells +0x1E..+0xAA, strength / dexterity, base attacks +0x168 / +0x169,
attacks left +0x1F4, movement base +0x137, carried weight +0x1E1, in play +0x1EE, side +0x1EF), its items (0x3F
bytes, linked at +0x2A from +0x1A7; type +0x2E, plus +0x32, readied +0x34, weight +0x37, count +0x39) with the readied
pointers +0x1AB (weapon) / +0x1D7 (arrows) / +0x1DB (bolts) set by the stat recalculation's rule, a made-up base item
table (DS:94D6 + 16 t), its 0x16-byte combat record (junk bytes, +7 attacked), the global area (DS:87F8: byte 0x1B
the party's movement change, byte 0x2D the surprise mask), the round counter DS:AE8D and RandSeed DS:7DD8.
Run for real: the attacks left :0e67 (ranged tests tpov_00ec:3280 / :330e), :0f85, the dexterity adjustment
tpov_00ec:1560, the 1d6 tpov_00e2:1374, the movement tpov_00ec:12e6 (item :0226, weight cap :03e2 with the strength
allowance :178d). Trapped: the square scan tpov_0135:0d94 (answers the case's special square), the class dispatch
tpov_00e2:04dd (logged; class 0x12 adds the case's delta to DS:A7D3) and the effect test tpov_00ec:27c1 (answers
from the case's effect ids). About a third of the cases call the attacks left :0e67 alone (``direct``: the round start clears +7 before its call,
so only these reach the attacked branch). Out: the combat record, record bytes +0x1F4 / +0x1F5 / +0x1FD, DS:A7D3 / A7D4 / A7E8,
RandSeed, the classes and effect ids asked. Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC, ITEM, CREC = 0x1FE, 0x3F, 0x16
ROUND_START = 0x1E642           # tpov_00a1:0000
ATTACKS_LEFT = 0x1F4A9          # tpov_00a1:0e67
SCAN, DISPATCH, EFFECT = 0x3F289, 0x31CED, 0x3665F   # tpov_0135:0d94, tpov_00e2:04dd, tpov_00ec:27c1
SEED, GLOBALS, ROUND, ITEMS = 0x7DD8, 0x87F8, 0xAE8D, 0x94D6
RATE, MOVE, CALC = 0xA7D3, 0xA7D4, 0xA7E8
ARROW, BOLT = 0x1E, 0x0C
# made-up base item types: 1..5 weapons (slot 0), 6..8 body armour (slot 2), 9 a ring (slot 9), arrows / bolts (slot 11)
TYPES = [1, 2, 3, 4, 5, 6, 7, 8, 9, ARROW, BOLT]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def item_table(rng):
    t = {}
    for ty in TYPES:
        e = [0] * 16
        e[0] = 0 if ty <= 5 else 2 if ty <= 8 else 9 if ty == 9 else 11
        e[5] = rng.choice([0, 1, 2, 3, 4, 6, rng.randrange(256)])                  # rate of fire
        e[12] = rng.choice([0, 1, 2, 6]) if ty <= 5 else rng.randrange(3)         # range
        e[14] = rng.choice([0, 0x08 | 0x01, 0x08 | 0x80, 0x10, 0x14, 0x0A, 0x09 | 0x80, rng.randrange(256)]) if ty <= 5 else 0
        t[ty] = e
    return t


def cases(n):
    rng = random.Random(0x0D0000)
    out = []
    for _ in range(n):
        spells = [0] * 141
        kind = rng.choice(['none', 'high', 'one', 'many'])
        if kind == 'high':
            for _ in range(rng.randint(1, 5)):
                spells[rng.randrange(141)] = rng.randint(0x80, 0xFF)
        elif kind == 'one':
            spells[rng.choice([0, 140, rng.randrange(141)])] = rng.randint(1, 0x7F)
        elif kind == 'many':
            for _ in range(rng.randint(2, 20)):
                spells[rng.randrange(141)] = rng.randrange(256)
        items = []
        for _ in range(rng.choice([0, 1, 2, 3, 4, 5])):
            items.append({'type': rng.choice(TYPES), 'plus': rng.choice([0, 0, 1, 3]), 'ready': rng.choice([0, 1, 1]),
                          'weight': rng.choice([0, 50, 0x96, 0x97, 200, 399, 400, 1000, rng.randrange(65536)]),
                          'count': rng.choice([0, 1, 2, 5, 20, rng.randrange(256)])})
        out.append({
            'spells': bytes(spells).hex(), 'items': items, 'table': item_table(rng),
            'str': rng.randint(1, 25), 'strx': rng.choice([0, 0, 50, 99, 100, rng.randrange(256)]),
            'dex': rng.choice([rng.randint(0, 25), 2, 3, 5, 15, 16, 18, 19, 23, 25, rng.randrange(256)]),
            'base1': rng.choice([1, 2, 3, 4, rng.randrange(256)]), 'base2': rng.choice([0, 1, 2, 3, rng.randrange(256)]),
            'left': rng.choice([0, 1, 2, 3, 5, rng.randrange(256)]),
            'movebase': rng.choice([6, 9, 12, 15, rng.randrange(256)]),
            'carried': rng.choice([0, 100, 600, 900, 1100, 2000, rng.randrange(65536)]),
            'inplay': rng.choice([1, 1, 1, 0]), 'side': rng.choice([0, 0, 1, 1, 2]),
            'combat': [rng.randrange(256) for _ in range(CREC)],
            'made': rng.choice([0, 0, 1, rng.randrange(256)]),
            'special': rng.choice([0, 0, 0, 0x1B, 0x1C, 0x1D]),
            'g1b': rng.choice([0, 0, 1, 2, 0xFF, 0xFE, 0xF0, 0x80, rng.randrange(256)]),
            'g2d': rng.choice([0, 0, 1, 2, 3, rng.randrange(256)]),
            'round': rng.choice([0, 1, 2, 3, rng.randrange(256)]),
            'delta': rng.choice([0, 0, 1, 2, 0xFF]),
            'effects': rng.sample([0x27, 0x2A, 0x4A, 0x10, 0x3F], rng.choice([0, 0, 1, 2, 3])),
            'seed': rng.randrange(2 ** 32),
            'direct': 1 if rng.random() < 0.35 else 0,
        })
    return out


def equipment(items, table):
    """The readied pointers (stat recalculation rule, FightRules.Equipment with SotSB's arrow / bolt types)."""
    slots = {}
    for k, it in enumerate(items):
        if not it['ready']:
            continue
        s = table[it['type']][0]
        if s <= 8:
            slots[s] = k
        elif s == 9:
            if 9 not in slots:
                slots[9] = k
            elif 10 not in slots:
                slots[10] = k
        if it['type'] == ARROW:
            slots[11] = k
        if it['type'] == BOLT:
            slots[12] = k
    return slots


class RoundStartOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise RuntimeError('not PoD v1.10 (data segment %#x)' % e.dseg)
        self.ds0 = e.rb(e.ds(0), 0x10000)
        e.trap_ovr(SCAN, self._scan)
        e.trap_ovr(DISPATCH, self._dispatch)
        e.trap_ovr(EFFECT, self._effect)

    def _scan(self, em):
        # tpov_0135:0d94(creature far, dir, var slot, var terrain, var special), retf 0x12
        off, seg = em.arg(0), em.arg(2)
        self.scans.append(em.arg(12))
        em.wb(seg * 16 + off, [self.case['special']])
        em.pop_ret(0x12)

    def _dispatch(self, em):
        # tpov_00e2:04dd(var creature far, class), retf 6
        cls = em.arg(4) & 0xFF
        self.classes.append(cls)
        if cls == 0x12:
            em.set_dsb(RATE, em.dsb(RATE) + self.case['delta'])
        em.pop_ret(6)

    def _effect(self, em):
        # tpov_00ec:27c1(creature far, id, var buffer far), retf 10
        eid = em.arg(4) & 0xFF
        self.asked.append(eid)
        em.pop_ret(10, 1 if eid in self.case['effects'] else 0)

    def run(self, case):
        e = self.e
        self.case, self.classes, self.asked, self.scans = case, [], [], []
        e.reset_heap()
        e.wb(e.ds(0), self.ds0)
        for ty, ent in case['table'].items():
            e.wb(e.ds(ITEMS + 16 * int(ty)), ent)
        g = e.alloc(0x100)
        e.wb(g[0] * 16 + 0x1B, [case['g1b']])
        e.wb(g[0] * 16 + 0x2D, [case['g2d']])
        e.set_dsptr(GLOBALS, g)
        e.set_dsb(ROUND, case['round'])
        rec, cr = e.alloc(REC), e.alloc(CREC)
        ptrs = [e.alloc(ITEM) for _ in case['items']]
        for k, (it, p) in enumerate(zip(case['items'], ptrs)):
            b = bytearray(ITEM)
            nxt = ptrs[k + 1] if k + 1 < len(ptrs) else (0, 0)
            b[0x2A:0x2E] = struct.pack('<HH', nxt[1], nxt[0])
            b[0x2E], b[0x32], b[0x34] = int(it['type']), it['plus'], it['ready']
            b[0x37:0x39] = struct.pack('<H', it['weight'])
            b[0x39] = it['count']
            e.wb(p[0] * 16, b)
        d = bytearray(REC)
        d[0x1E:0x1E + 141] = bytes.fromhex(case['spells'])
        d[0x11], d[0x1C], d[0x17] = case['str'], case['strx'], case['dex']
        d[0x168], d[0x169], d[0x1F4] = case['base1'], case['base2'], case['left']
        d[0x137] = case['movebase']
        d[0x1E1:0x1E3] = struct.pack('<H', case['carried'])
        d[0x1EE], d[0x1EF] = case['inplay'], case['side']
        if ptrs:
            d[0x1A7:0x1AB] = struct.pack('<HH', ptrs[0][1], ptrs[0][0])
        for s, k in equipment(case['items'], {int(t): v for t, v in case['table'].items()}).items():
            d[0x1AB + 4 * s:0x1AF + 4 * s] = struct.pack('<HH', ptrs[k][1], ptrs[k][0])
        d[0x1E7:0x1EB] = struct.pack('<HH', cr[1], cr[0])
        e.wb(rec[0] * 16, d)
        comb = bytearray(case['combat'])
        comb[7] = case['made']
        e.wb(cr[0] * 16, comb)
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        e.call(ATTACKS_LEFT if case['direct'] else ROUND_START, [rec[0], rec[1]])
        out = dict(case)
        out['table'] = {str(k): v for k, v in case['table'].items()}
        after = e.rb(rec[0] * 16, REC)
        out['out'] = {
            'combat': list(e.rb(cr[0] * 16, CREC)), 'left': after[0x1F4], 'left2': after[0x1F5], 'move': after[0x1FD],
            'rate': e.dsb(RATE), 'movecell': e.dsb(MOVE), 'calc': e.dsb(CALC),
            'seed': e.dsw(SEED) | e.dsw(SEED + 2) << 16, 'classes': self.classes, 'asked': self.asked,
            'scandir': self.scans,
        }
        return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 800
    o = RoundStartOracle(gamedir)
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': ['tpov_00a1:0000', 'tpov_00a1:0e67',
              'tpov_00a1:0f85', 'tpov_00ec:12e6', 'tpov_00ec:1560'], 'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
