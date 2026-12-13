#!/usr/bin/env python3
"""Pools of Darkness v1.10: the damage of a hit tpov_00a1:019c (OVR 0x1E7DE) run whole under unicorn (por_emu.py) on
made-up attackers, for GoldBox.Core's PodDamageProgramTests (docs/re/pod-combat.md section 6).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    pod_damage_oracle.py GAMEDIR [N, default 800] > damage.json

Each case: the attacker's phase dice (+0x1F6 / +0x1F7 counts, +0x1F8 / +0x1F9 sides, +0x1FA / +0x1FB signed bonuses),
the phase, RandSeed. Run as they are: the dice tpov_00e2:13bf / :1374. Trapped: the class dispatch tpov_00e2:04dd
(logged; class 4 adds the case's delta to DS:A7D8), the backstab test :2720 and the class level tpov_0102:1276
(answer from the case, logged). Out: DS:A7D8 (word), DS:A7D6, DS:A7D2, RandSeed, the log. Nothing from the game is
stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1FE
DAMAGE = 0x1E7DE                      # tpov_00a1:019c
UNIT = 0x1E642                        # tpov_00a1:0000
T_TRIG, LEVEL_OVR = 0x31CED, 0x392EE   # tpov_00e2:04dd, tpov_0102:1276
SEED = 0x7DD8


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def cases(n):
    rng = random.Random(0x0D019C)
    out = []
    for _ in range(n):
        out.append({'phase': rng.choice([1, 2]),
                    'dice': [rng.choice([0, 1, 1, 2, 3, 6]) for _ in range(2)],
                    'sides': [rng.choice([0, 1, 4, 6, 8, 10, 12, 20]) for _ in range(2)],
                    'bonus': [rng.choice([0, 0, 1, 3, 0xFF, 0xFD, 0xF0, 20]) for _ in range(2)],
                    'delta': rng.choice([0, 0, 0, 2, 0xFFFF]),
                    'backstab': rng.choice([0, 0, 1]), 'level': rng.choice([0, 1, 2, 4, 5, 9, 12, 16, 20, 30]),
                    'seed': rng.getrandbits(32)})
    return out


class DamageOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise RuntimeError('not PoD v1.10 (data segment %#x)' % e.dseg)
        self.ds0 = e.rb(e.ds(0), 0x10000)
        e.trap_ovr(T_TRIG, self._trigger)
        e.trap_ovr(UNIT + 0x2720, self._backstab)
        e.trap_ovr(LEVEL_OVR, self._level)

    def _trigger(self, e):
        cls = e.arg(4) & 0xFF
        self.log.append(['trig', cls])
        if cls == 4:
            e.set_dsw(0xA7D8, e.dsw(0xA7D8) + self.case['delta'])
        e.pop_ret(6)

    def _backstab(self, e):
        self.log.append(['backstab'])
        e.pop_ret(8, self.case['backstab'])

    def _level(self, e):
        self.log.append(['level', e.arg(0) & 0xFF])
        e.pop_ret(6, self.case['level'])

    def run(self, case):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(0), self.ds0)
        self.case, self.log = case, []
        att, dfd = e.alloc(REC), e.alloc(REC)
        d = bytearray(REC)
        d[0x1F6:0x1F8] = bytes(case['dice'])
        d[0x1F8:0x1FA] = bytes(case['sides'])
        d[0x1FA:0x1FC] = bytes(case['bonus'])
        e.wb(att[0] * 16, d)
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        e.set_dsb(0xA7D2, 0x77)
        e.call(DAMAGE, [att[0], att[1], dfd[0], dfd[1], case['phase']])
        out = dict(case)
        out['out'] = {'damage': e.dsw(0xA7D8), 'count': e.dsb(0xA7D6), 'flags': e.dsb(0xA7D2),
                      'seed': e.dsw(SEED) | e.dsw(SEED + 2) << 16, 'log': self.log}
        return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 800
    o = DamageOracle(gamedir)
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': ['tpov_00a1:019c', 'tpov_00e2:13bf'],
               'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
