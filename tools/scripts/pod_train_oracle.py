#!/usr/bin/env python3
"""Pools of Darkness v1.10: the training routine tpov_0075:4638 (GAME.OVR 0x18718) run by the program itself
(pod_party_emu.py, unicorn) on made-up 510-byte records, for GoldBox.Core's PodTrainingTests
(docs/re/pod-start-menu.md section 5).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_train_oracle.py GAMEDIR [N] > train.json

As the start menu's Train calls it (DS:AE87 = 0) and as Create calls it (DS:AE87 = 1: no gate, no page, no
question). Inputs per case: the record (as DS:9CEE, the current character), the creation flag, the RandSeed, the
gate's answer, the question's answer, the learn list's answers and the effects the member carries. Real: the
experience table tpov_0102:12d1 (and the long multiply root:8c0f), the dual-class test tpov_0102:0c12, the hit-point
roll tpov_00aa:36ba with the dice tpov_00e2:1374 and the Constitution bonus tpov_00aa:363b, the can-train test
tpov_00ec:38fa. Trapped and logged: the gate tpov_00aa:3594, the class recalculation tpov_0102:02f5 (not in this
lane's units: a seam), the bottom-line message root:54b0, the window root:1637, the name tpov_00ec:1c22, the page lines
root:4b44, the question tpov_0108:2254, the message tpov_00ec:1aac, the learn list tpov_00aa:30f3, the effect search
tpov_00ec:27c1 and the effect add tpov_00e2:13e5. Output per case: the log, the record after, DS:AE84 and the
RandSeed after. The header holds DS:0000-8FFF (the tables the routines read): the fixture is private.
"""
import json
import random
import struct
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import REC, PodEmu  # noqa: E402

TRAIN = 'tpov_0075:4638'
CREATING, OUT, YES = 0xAE87, 0xAE84, 0x5362
CLASS_BITS = 0x6DB9
DUMP_BASE, DUMP_LEN = 0x0000, 0x9000


class Oracle:
    def __init__(self, gamedir):
        self.p = p = PodEmu(gamedir)
        self.e = e = p.e
        p.trap('tpov_00aa:3594', self._gate)
        p.stub('tpov_0102:02f5', lambda e: ['recalc'])
        p.stub('root:54b0', lambda e: ['say', e.arg(2) & 0xFF, e.arg(0) & 0xFF, p.pstr(4)])
        p.stub('root:1637', lambda e: ['window', e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        p.stub('tpov_00ec:1c22', lambda e: ['name', e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        p.stub('root:4b44', lambda e: ['line', e.arg(10) & 0xFF, e.arg(8) & 0xFF, e.arg(6) & 0xFF, e.arg(4) & 0xFF,
                                       p.pstr(0)])
        p.trap('tpov_0108:2254', self._question)
        p.stub('tpov_00ec:1aac', lambda e: ['message', p.pstr(0)])
        p.trap('tpov_00aa:30f3', self._learn)
        p.trap('tpov_00ec:27c1', self._find)
        p.stub('tpov_00e2:13e5', lambda e: ['add', e.arg(6) & 0xFF])
        self.n_learn = p.retf_size('tpov_00aa:30f3')
        self.n_find = p.retf_size('tpov_00ec:27c1')
        self.n_question = p.retf_size('tpov_0108:2254')

    def _gate(self, e):
        self.p.log.append(['gate'])
        e.pop_ret(0, self.case['gate'])

    def _question(self, e):
        self.p.log.append(['question', self.p.pstr(2), e.arg(0) & 0xFF])
        e.pop_ret(self.n_question, e.dsb(YES) if self.case['answer'] == 'Y' else 0x4E)

    def _learn(self, e):
        # tpov_00aa:30f3(var more: byte, var picked: word, 4, 4) as tpov_0075:4d33 pushes it: the case's answers in
        # turn (spell, more); after them 0, 0
        picks = self.case['learn']
        k = sum(1 for r in self.p.log if r[0] == 'learn')
        spell, more = picks[k] if k < len(picks) else (0, 0)
        self.p.log.append(['learn', e.arg(10) & 0xFF, e.arg(8) & 0xFF])
        e.wb(e.arg(2) * 16 + e.arg(0), [more])
        e.pop_ret(self.n_learn, spell)

    def _find(self, e):
        self.p.log.append(['has', e.arg(4) & 0xFF])
        e.pop_ret(self.n_find, 1 if (e.arg(4) & 0xFF) in self.case['effects'] else 0)

    def run(self, case):
        e, p = self.e, self.p
        self.case = case
        p.log = []
        e.reset_heap()
        rp = p.record(bytes.fromhex(case['record']))
        e.set_dsb(CREATING, case['creating'])
        e.set_dsb(OUT, 0)
        p.set_seed(case['seed'])
        out = dict(case)
        try:
            e.call(p.ovr(TRAIN), limit=5_000_000)
        except Exception as ex:  # noqa: BLE001 - a run that does not return (a division's int 0) is kept
            out['out'] = {'error': str(ex).split(' at ')[0], 'log': p.log}
            return out
        out['out'] = {'log': p.log, 'record': e.rb(rp[0] * 16, REC).hex(), 'out': e.dsb(OUT), 'seed': p.seed()}
        return out


def xp(o, k, level):
    """tpov_0102:12d1(class, level) by the program."""
    ax, dx = o.e.call(o.p.ovr('tpov_0102:12d1'), [0, 0, level, k], limit=100_000)  # pushed (record, level, class)
    return struct.unpack('<i', struct.pack('<HH', ax, dx))[0]


def cases(o, n, seed):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = bytearray(rng.randrange(256) for _ in range(REC))
        r[0x1A7:0x1AB] = bytes(4)
        r[0x1AB:0x1DF] = bytes(0x34)
        r[0xAD] = rng.choice([rng.randrange(0, 6), rng.randrange(0, 6), rng.randrange(0, 7), rng.randrange(256)])
        if 35 <= r[0xAD] < 128:
            # races 35..127 make the can-train flag's table DS:7CDE + race * 7 + class reach RandSeed (DS:7DD8): left out
            r[0xAD] = rng.randrange(35)
        r[0x11] = rng.choice([rng.randrange(3, 19), 17, 18, 17, 16, rng.randrange(3, 26)])
        r[0x13] = rng.choice([rng.randrange(3, 19), 17, 18, 16, rng.randrange(3, 26)])
        r[0x19] = rng.choice([rng.randrange(3, 19), 17, 18, 19, 20, rng.randrange(21, 26), rng.randrange(3, 26)])
        held = rng.sample(range(7), rng.choice([1, 1, 2, 2, 3, rng.randrange(0, 8)]))
        for k in range(7):
            r[0x151 + k] = 0
            r[0x158 + k] = rng.choice([0, 0, 0, 0, rng.randrange(1, 12)])
        for k in held:
            r[0x151 + k] = rng.choice([rng.randrange(1, 10), rng.randrange(1, 19), rng.randrange(5, 13), 1, 2,
                                       rng.randrange(1, 41), 39, 40, rng.randrange(1, 30)])
        if rng.random() < 0.05:
            r[0x151 + rng.randrange(7)] = rng.randrange(256)
        r[0x139] = rng.choice([0, 0, 0, rng.randrange(1, 12), rng.randrange(256)])
        r[0x138] = rng.choice([max(r[0x151:0x158]), rng.randrange(256)])
        if held and rng.random() < 0.9:
            k = rng.choice(held)
            lv = r[0x151 + k]
            a = xp(o, k, (lv + 1) & 0xFF)
            b = xp(o, k, (lv + 2) & 0xFF)
            v = rng.choice([a - 1, a, a + 1, (a + b) // 2, b - 1, b, b + 1, b * 2 + 7, rng.randrange(max(1, a)),
                            rng.randrange(1 << 24)])
        else:
            v = rng.choice([0, rng.randrange(1 << 20), rng.randrange(1 << 31), -rng.randrange(1 << 20)])
        r[0x172:0x176] = struct.pack('<i', max(-(1 << 31), min((1 << 31) - 1, v)))
        r[0x1ED] = rng.choice([0, 0, 0, 0, rng.randrange(1, 10)])
        r[0x155] = r[0x155] if rng.random() < 0.7 else rng.randrange(256)
        creating = rng.random() < 0.3
        out.append({
            'record': r.hex(), 'creating': int(creating),
            'gate': rng.choice([1, 1, 1, 1, 0]),
            'seed': rng.randrange(1 << 32),
            'answer': rng.choice('YYYYN'),
            'learn': rng.choice([[], [[rng.randrange(1, 60), 0]], [[0, 1], [rng.randrange(1, 60), 0]], [[0, 0]],
                                 [[0, 1], [0, 1], [rng.randrange(256), 1]]]),
            'effects': rng.choice([[], [8], [0x69], [8, 0x69]]),
        })
    return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 1000
    o = Oracle(gamedir)
    dump = o.e.rb(o.e.ds(DUMP_BASE), DUMP_LEN).hex()
    res = [o.run(c) for c in cases(o, n, 17601)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': [TRAIN], 'ds_base': DUMP_BASE, 'ds': dump,
               'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
