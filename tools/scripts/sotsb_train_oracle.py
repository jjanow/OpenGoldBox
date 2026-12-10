#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the training routine tpov_00ef:4a8e run by the program itself (por_emu.py,
unicorn) on made-up 439-byte records, for GoldBox.Core's SotsbTrainingTests (docs/re/sotsb-town.md §8).

Usage (run with ``python3 -P -E``: ``-I`` hides a user-site unicorn; needs unicorn 2.x; inputs are untrusted data):
    sotsb_train_oracle.py GAMEDIR [N] > train.json

The routine (OVR 0x2202A) as the start menu's Train calls it (DS:67F7 = 0, the hall) and as Create calls it (DS:67F7 =
1: no gate, no page, no question). Inputs per case: the record (as DS:7D38, the current character), the hall's mask byte
([DS:67CA] + 0x550), free training DS:8DBC, the creation flag DS:67F7, the RandSeed, the answer to the question and the
learn list's answers. Real: the class recalculation tpov_0164:0366, the dice tpov_0145:11c6, the hit-point roll
tpov_00ef:4840, the class test tpov_0164:0d6b. Trapped and logged: the gate tpov_0100:40c8 (true), the messages
root:5f9d and tpov_0151:16e3, the window root:1ee9, the name tpov_0151:185c, the page lines root:575d, the question
tpov_016b:1885, the learn list tpov_0100:3b5a, the effect search tpov_0151:28c8 (not found) and the effect add
tpov_0145:1235. Output per case: the log, the record after, DS:8DBB and the RandSeed after. The header holds DS:0000-5FFF
(the tables the routine reads): the fixture is private.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1B7
TRAIN = 0x2202A
GATE, NAME, QUESTION, MESSAGE, LEARN, FIND, ADD = 0x2B229, 0x399AD, 0x3EA58, 0x39834, 0x2ACBB, 0x3AA19, 0x3701D
SAY, CLEAR, LINE = 0x5F9D, 0x1EE9, 0x575D
GETMEM, FREEMEM = 0xC8F9, 0xC911
LIST = 0x2D189  # tpov_0113:0b3e
LIST_IDS = 0x60E9  # the list's spell ids in order (tpov_0113:05d3)
CURRENT, VIEW, CREATING, FREE, OUT = 0x7D38, 0x67CA, 0x67F7, 0x8DBC, 0x8DBB
CLASS_BITS, XP = 0x4C99, 0x5064
SEED = 0x599C  # SotSB's RandSeed (System's, as sotsb_temple_oracle.py)
DUMP_BASE, DUMP_LEN = 0x0000, 0x6000


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(start, ovr)
        e.trap_ovr(GATE, self._gate)
        e.trap_ovr(NAME, lambda e: self._log(['name'], 10))
        e.trap_ovr(QUESTION, self._question)
        e.trap_ovr(MESSAGE, lambda e: self._log(['message', self._str(0)], 4))
        e.trap_ovr(LEARN, self._learn)
        e.trap_ovr(FIND, self._find)
        e.trap_ovr(ADD, self._add)
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_start(0, FREEMEM, lambda e: e.pop_ret(6))
        # Arguments: arg(0) is the parameter Ghidra lists first (the last one pushed).
        e.trap_start(0, SAY, lambda e: self._log(['say', e.arg(2) & 0xFF, self._str(4)], 8))
        e.trap_start(0, CLEAR, lambda e: self._log(['clear'], 8))
        e.trap_start(0, LINE, lambda e: self._log(['line', e.arg(8) & 0xFF, e.arg(10) & 0xFF, e.arg(6) & 0xFF,
                                                   self._str(0)], 12))
        self.log = []

    def _str(self, k):
        e = self.e
        off, seg = e.arg(k), e.arg(k + 2)
        n = e.rb(seg * 16 + off)[0]
        return e.rb(seg * 16 + off + 1, n).decode('latin-1')

    def _log(self, row, nbytes, ax=None):
        self.log.append(row)
        self.e.pop_ret(nbytes, ax)

    def _gate(self, e):
        self.log.append(['gate'])
        e.pop_ret(0, 1)

    def _question(self, e):
        self.log.append(['question', self._str(8)])
        e.pop_ret(12, ord(self.case['answer']))

    def _learn(self, e):
        # tpov_0100:3b5a(4, 4, var picked: word, var more: byte) in push order (tpov_00ef:52ba): the case's answers in
        # turn (spell, more); after them 0, 0
        picks = self.case['learn']
        k = sum(1 for r in self.log if r[0] == 'learn')
        spell, more = picks[k] if k < len(picks) else (0, 0)
        self.log.append(['learn', e.arg(8) & 0xFF, e.arg(10) & 0xFF])
        e.wb(e.arg(2) * 16 + e.arg(0), [more])
        e.pop_ret(12, spell)

    def _find(self, e):
        self.log.append(['has', e.arg(4) & 0xFF])
        e.pop_ret(10, 1 if (e.arg(4) & 0xFF) in self.case['effects'] else 0)

    def _add(self, e):
        self.log.append(['add', e.arg(6) & 0xFF])
        e.pop_ret(12)

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        from unicorn.x86_const import UC_X86_REG_DX
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def learn_list(self, record):
        """tpov_0113:0b3e(4) on the record: the ids DS:60E9 holds after it (the list's order)."""
        e = self.e
        e.reset_heap()
        rp = e.alloc(REC)
        e.wb(rp[0] * 16, bytes.fromhex(record))
        e.set_dsptr(CURRENT, rp)
        e.wb(e.ds(LIST_IDS), bytes(0x7E))
        e.call(LIST, [4], limit=5_000_000)
        ids = e.rb(e.ds(LIST_IDS), 0x7E)
        return [b for b in ids[:ids.index(0)]] if 0 in ids else list(ids)

    def run(self, case):
        e = self.e
        self.case = case
        self.log = []
        e.reset_heap()
        view = e.alloc(0x800)
        e.set_dsptr(VIEW, view)
        e.wb(view[0] * 16 + 0x550, [case['hall']])
        rp = e.alloc(REC)
        r = bytearray.fromhex(case['record'])
        e.wb(rp[0] * 16, r)
        e.set_dsptr(CURRENT, rp)
        e.set_dsb(CREATING, case['creating'])
        e.set_dsb(FREE, case['free'])
        e.set_dsb(OUT, 0)
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        out = dict(case)
        try:
            e.call(TRAIN, limit=5_000_000)
        except Exception as ex:  # noqa: BLE001 - a run that does not return (a division by zero's int 0) is kept
            out['out'] = {'error': str(ex).split(' at ')[0], 'log': self.log}
            return out
        out['out'] = {'log': self.log, 'record': e.rb(rp[0] * 16, REC).hex(), 'out': e.dsb(OUT), 'seed': e.dsw(SEED) | e.dsw(SEED + 2) << 16}
        return out


def xp(e, k, level):
    return struct.unpack('<i', e.rb(e.ds(XP + k * 0xBB + level * 4), 4))[0]


def cases(e, n, seed):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = bytearray(rng.randrange(256) for _ in range(REC))
        r[0xFB:0xFF] = bytes(4)
        r[0x161:0x199] = bytes(0x38)
        r[0x19D:0x1A5] = bytes(8)
        r[0x6B] = rng.choice([rng.randrange(1, 7), rng.randrange(1, 7), rng.randrange(0, 8), rng.randrange(256)])
        r[0x11] = rng.choice([rng.randrange(3, 19), 17, 18, 17, 16, rng.randrange(3, 26)])
        r[0x13] = rng.choice([rng.randrange(3, 19), 17, 18, 16, rng.randrange(3, 26)])
        r[0x1C] = rng.choice([0, rng.randrange(101)])
        r[0x19] = rng.choice([rng.randrange(3, 19), 17, 18, 19, 20, rng.randrange(21, 26), rng.randrange(3, 26)])
        r[0x15] = rng.choice([rng.randrange(3, 19), rng.randrange(9, 19)])
        held = rng.sample(range(7), rng.choice([1, 1, 2, 2, 3, rng.randrange(0, 8)]))
        for k in range(7):
            r[0x111 + k] = 0
            r[0x118 + k] = rng.choice([0, 0, 0, 0, rng.randrange(1, 12)])
        for k in held:
            r[0x111 + k] = rng.choice([rng.randrange(1, 10), rng.randrange(1, 19), rng.randrange(5, 13), 1, 2,
                                       rng.randrange(1, 30)])
        if rng.random() < 0.05:
            r[0x111 + rng.randrange(7)] = rng.randrange(256)
        # the XP: about the next level's threshold of one held class (below, at, between, two levels on)
        if held and rng.random() < 0.9:
            k = rng.choice(held)
            lv = r[0x111 + k]
            lv = lv - 256 if lv >= 128 else lv
            a = xp(e, k, lv + 1) if 0 <= lv + 1 < 46 else rng.randrange(1 << 20)
            b = xp(e, k, lv + 2) if 0 <= lv + 2 < 46 else a * 2
            v = rng.choice([a - 1, a, a + 1, (a + b) // 2, b - 1, b, b + 1, b * 2 + 7, rng.randrange(max(1, a)),
                            rng.randrange(1 << 24)])
        else:
            v = rng.choice([0, rng.randrange(1 << 20), rng.randrange(1 << 31), -rng.randrange(1 << 20)])
        r[0x12C:0x130] = struct.pack('<i', max(-(1 << 31), min((1 << 31) - 1, v)))
        r[0x1A6] = rng.choice([0, 0, 0, 0, rng.randrange(1, 10)])
        r[0xF0] = rng.choice([0, 0, 0, rng.randrange(1, 6), rng.randrange(256)])
        r[0xF1] = rng.randrange(256)
        creating = rng.random() < 0.3
        out.append({
            'record': r.hex(), 'creating': int(creating),
            'hall': rng.choice([0xFF, 0xFF, 0x7F, 1 << rng.randrange(8), rng.randrange(256), 0]),
            'free': rng.choice([0, 0, 0, 0, 1, rng.randrange(256)]),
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
    res = [o.run(c) for c in cases(o.e, n, 15601)]
    rng = random.Random(15602)
    lists = []
    for _ in range(n // 4):
        r = bytearray(rng.randrange(256) for _ in range(REC))
        for k in range(0x70, 0xE6):
            r[k] = rng.choice([0, 0, 0, 1])
        for k in range(0x147, 0x14E):
            r[k] = rng.choice([0, 0, 1, rng.randrange(256)])
        lists.append({'record': r.hex(), 'list': o.learn_list(r.hex())})
    json.dump({'learn': lists, 'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routines': ['tpov_00ef:4a8e'],
               'ds_base': DUMP_BASE, 'ds': dump, 'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
