#!/usr/bin/env python3
"""Pools of Darkness v1.10: the AI's step test tpov_0062:05e2 (OVR 0xA0A7) with PoD's square scan tpov_0135:0d94,
after the slot grid rebuilt by tpov_0135:04f4, all run under unicorn (por_emu.py) on made-up arenas, for GoldBox.Core's
PodStepProgramTests (docs/re/pod-combat.md section 4).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    pod_step_oracle.py GAMEDIR [N, default 1200] > step.json

Each case: a 50 x 25 arena (DS:A6E0) of terrain from a small pool (open ground, walls, costly squares, the special
squares 0x1B / 0x1C / 0x1D) with off-arena steps near the edges; up to 12 slots (x, y, size 1..7, DS:9EF1 + 4k,
pointers DS:A583 + 4k, count DS:9EF4); the creature in slot 1 with its record byte +0x1A5 and its combat record (raw
+5 movement left, +0x0F forced to flee, +0x14 step row) made up; the effect test tpov_00ec:27c1 trapped: it answers
from the case's effect ids and is logged. The step test is called (var edge, base direction, attempt, creature).
Out: the direction, the answer, the edge flag and the effect ids asked. Nothing from the game is stored.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1FE
STEP_TEST = 0xA0A7       # tpov_0062:05e2
ARENA_PTR, SLOTS, POINTERS = 0xA6E0, 0x9EF1, 0xA583
AI_STEPS = 0x08E8
COMBAT = 0x1E7
W, H = 50, 25
POOL = [0x17, 0x17, 0x17, 0x17, 0x01, 0x02, 0x05, 0x0E, 0x16, 0x23, 0x2C, 0x34, 0x38, 0x45, 0x1B, 0x1C, 0x1D, 0x1F]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def cases(n):
    rng = random.Random(0x0D05E2)
    out = []
    for _ in range(n):
        dens = rng.choice([0.1, 0.3, 0.6])
        arena = [rng.choice(POOL) if rng.random() < dens else 0x17 for _ in range(W * H)]
        x, y = rng.choice([(rng.randrange(W), rng.randrange(H)), (rng.choice([0, 1, W - 2, W - 1]), rng.randrange(H)),
                           (rng.randrange(W), rng.choice([0, 1, H - 2, H - 1]))])
        slots = [[x, y, rng.choice([1, 1, 1, 2, 2, 3, rng.randint(1, 7)])]]
        for _ in range(rng.choice([0, 1, 3, 6, 11])):
            slots.append([(x + rng.randint(-3, 3)) % W, (y + rng.randint(-3, 3)) % H, rng.choice([1, 1, 2, 0])])
        out.append({
            'arena': bytes(arena).hex(), 'slots': slots,
            'b1a5': rng.choice([0, 0, 0x08, 0x10, 0x18, rng.randrange(256)]),
            'movement': rng.choice([rng.randrange(0, 12), 2, 3, 4, 6, 8, rng.randrange(256)]),
            'flee': rng.choice([0, 0, 0, 1]), 'row': rng.randrange(0, 6),
            'effects': [rng.choice([0x1E, 0x3F, 0x39, 0x63, rng.randrange(256)]) for _ in range(rng.choice([0, 0, 1, 2]))],
            'basedir': rng.randrange(8), 'attempt': rng.randrange(5),
        })
    return out


class StepOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise RuntimeError('not PoD v1.10 (data segment %#x)' % e.dseg)
        self.ds0 = e.rb(e.ds(0), 0x10000)
        e.trap_ovr(EFFECT_OVR, self._effect)

    def _effect(self, em):
        # tpov_00ec:27c1 (creature far, id, var buffer far), retf 10
        eid = em.arg(4) & 0xFF
        self.asked.append(eid)
        em.pop_ret(10, 1 if eid in self.case['effects'] else 0)

    def run(self, case):
        e = self.e
        self.case, self.asked = case, []
        e.reset_heap()
        e.wb(e.ds(0), self.ds0)
        ar = e.alloc(0x4E9)
        e.wb(ar[0] * 16 + 7, bytes.fromhex(case['arena']))
        e.set_dsptr(ARENA_PTR, ar)
        rec, cr = e.alloc(REC), e.alloc(0x16)
        data = bytearray(REC)
        data[0x1A5] = case['b1a5']
        data[COMBAT:COMBAT + 4] = cr[1].to_bytes(2, 'little') + cr[0].to_bytes(2, 'little')
        e.wb(rec[0] * 16, data)
        comb = bytearray(0x16)
        comb[5], comb[0x0F], comb[0x14] = case['movement'], case['flee'], case['row']
        e.wb(cr[0] * 16, comb)
        others = [e.alloc(REC) for _ in case['slots'][1:]]
        ptrs = [rec] + others
        for k, ((x, y, size), p) in enumerate(zip(case['slots'], ptrs), 1):
            e.wb(e.ds(SLOTS + 4 * k), bytes([x, y, k, size]))
            e.set_dsptr(POINTERS + 4 * k, p)
        e.set_dsb(SLOTS + 3, len(case['slots']))
        e.call(REBUILD_OVR)
        out_b = e.alloc(2)
        e.wb(out_b[0] * 16, [0xEE])
        off = e.dsb(AI_STEPS + case['row'] * 5 + case['attempt'])
        ax, _ = e.call(STEP_TEST, [rec[0], rec[1], case['attempt'], case['basedir'], out_b[0], out_b[1]])
        out = dict(case)
        out['dir'] = (case['basedir'] + off) % 8
        out['result'] = ax & 0xFF
        out['edge'] = e.rb(out_b[0] * 16)[0]
        out['asked'] = self.asked
        return out


REBUILD_OVR, EFFECT_OVR = 0x3E9E9, 0x3665F   # tpov_0135:04f4, tpov_00ec:27c1


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 1200
    o = StepOracle(gamedir)
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': ['tpov_0062:05e2', 'tpov_0135:0d94',
              'tpov_0135:04f4'], 'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
