#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the character page tpov_0100:0041 (OVR 0x271A2) run by the program itself
(por_emu.py, unicorn) on made-up records, for GoldBox.Client's SotsbSheetProgramTests (docs/re/sotsb-town.md Y2,
src/GoldBox.Client/Play/SotsbSheet.cs).

Usage (run with ``python3 -P -E``: ``-I`` hides a user-site unicorn; inputs are untrusted data):
    sotsb_sheet_oracle.py GAMEDIR OUT.json [N]

Each case: one made-up 0x1B7-byte record as the current member DS:7D38 and the game mode DS:67E7. The cases aim at
the page's branches: a human with a former class (0x118 + k above 0, below or above the current level
tpov_0164:0cf9) and the multi-class levels, hit points below / at / above the maximum, Strength 18 with an
exceptional part 1..100 (and 0), current abilities different from the permanent ones (the "*"), the armour class
0x1AB over the whole byte (negative AC above 60), the damage bonus 0x1B3 positive / negative / 0, the coins, the
readied weapon / body armour pointers 0x165 / 0x16D set or nil. Everything the page calls runs as it is, except:
the frame root:1e40 and the box clears root:1ee9 (logged), the stat recalculation tpov_0151:2141 and the movement
tpov_0151:25ea (return; the page draws the record's 0x1B6), and the item routine's effect search tpov_0151:28c8 (the
case's answer: a party member under Detect Magic or none; DS:7D3C is the record alone). The item naming
tpov_0151:0438 runs on made-up items (words, hidden bits, counts, plus / save bonus / cursed bytes). The text routine
root:575d is logged: (column, row, colour, text). Output: the cases with their records and the program's texts.
Nothing from the game is stored but the strings the program itself draws (the output is private).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1B7
PAGE = 0x271A2
NAMING, RECALC, MOVE, EFFECT = 0x38589, 0x3A292, 0x3A73B, 0x3AA19
TEXT, FRAME, CLEAR = 0x575D, 0x1E40, 0x1EE9
CURRENT, MODE = 0x7D38, 0x67E7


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
            ovrb = f.read()
        self.e = e = Emu(start, ovrb)
        self.log = []
        e.trap_start(0, TEXT, self._text)
        e.trap_start(0, FRAME, self._frame)
        e.trap_start(0, CLEAR, self._clear)
        e.trap_ovr(RECALC, Emu.ret(4))
        e.trap_ovr(MOVE, Emu.ret(4, 0))
        e.trap_ovr(EFFECT, self._effect)

    def _text(self, e):
        # stack (Ghidra's parameter order): the string (offset, segment), 0, colour, row, column
        off, seg = e.arg(0), e.arg(2)
        colour, row, col = e.arg(6) & 0xFF, e.arg(8) & 0xFF, e.arg(10) & 0xFF
        lin = seg * 16 + off
        n = e.rb(lin)[0]
        s = e.rb(lin + 1, n).decode('latin-1') if n else ''
        self.log.append(['text', col, row, colour, s])
        e.pop_ret(12)

    def _frame(self, e):
        self.log.append(['frame'])
        e.pop_ret(0)

    def _clear(self, e):
        self.log.append(['clear', e.arg(0) & 0xFF, e.arg(2) & 0xFF, e.arg(4) & 0xFF, e.arg(6) & 0xFF])
        e.pop_ret(8)

    def _effect(self, e):
        # tpov_0151:28c8(var node, id, creature): the item routine's search for effect 5 (Detect Magic) on DS:7D3C's
        # list; answered from the case (found or not)
        self.log.append(['effect', e.arg(4) & 0xFF])
        e.pop_ret(10, self.detect)

    def run(self, case):
        e = self.e
        e.reset_heap()
        self.log = []
        data = bytearray(bytes.fromhex(case['record']))
        for k, hexitem in case['equipment'].items():
            it = e.alloc(0x43)
            e.wb(it[0] * 16 + it[1], bytes.fromhex(hexitem))
            data[0x165 + 4 * int(k):0x169 + 4 * int(k)] = struct.pack('<HH', it[1], it[0])
        data[0x19D:0x1A1] = bytes(4)
        rec = e.alloc(REC)
        e.wb(rec[0] * 16 + rec[1], data)
        e.set_dsptr(CURRENT, rec)
        self.detect = case['detect']
        e.set_dsptr(0x7D3C, rec)
        e.set_dsb(MODE, case['mode'])
        e.call(PAGE, [])
        out = dict(case)
        out['log'] = self.log
        return out


def name(rng):
    n = rng.randrange(1, 15)
    return bytes([n]) + bytes(rng.choice(b'ABCDEFGHIJKLMNOPQRSTUVWXYZ ') for _ in range(n)) + bytes(15 - n)


def cases(n, seed):
    rng = random.Random(seed)
    out = []
    for i in range(n):
        r = bytearray(rng.randrange(256) for _ in range(REC))
        r[0:16] = name(rng)
        kind = i % 6
        r[0x6B] = 6 if kind in (0, 1, 2) else rng.randrange(8)
        r[0x6C] = rng.randrange(17)
        r[0x11F] = rng.randrange(2)
        r[0x120] = rng.randrange(9)
        r[0x1A6] = rng.randrange(9)
        levels = [0] * 7
        former = [0] * 7
        if kind in (0, 1):  # dual-class human: a current class, a former one below / above / at its level
            cur = rng.randrange(7)
            levels[cur] = rng.randrange(1, 20)
            k = rng.randrange(7)
            former[k] = rng.choice([rng.randrange(1, 20), levels[cur] - 1 if levels[cur] > 1 else 1, levels[cur]])
            if rng.random() < 0.3:
                former[rng.randrange(7)] = rng.randrange(1, 20)
            if rng.random() < 0.2:
                levels[rng.randrange(7)] = rng.randrange(1, 20)
        elif kind in (2, 3):  # multi-class or single
            for k in rng.sample(range(7), rng.randrange(1, 4)):
                levels[k] = rng.randrange(1, 20)
        else:  # raw bytes (negative levels included)
            levels = [rng.choice([0, 0, rng.randrange(256)]) for _ in range(7)]
            former = [rng.choice([0, 0, rng.randrange(256)]) for _ in range(7)]
        r[0x111:0x118] = bytes(levels)
        r[0x118:0x11F] = bytes(former)
        # abilities: current 0x11 + 2k, permanent 0x10 + 2k; Strength 18 with an exceptional part 0x1C / 0x1D
        for k in range(6):
            v = rng.choice([rng.randrange(3, 26), rng.randrange(3, 10), 18])
            r[0x11 + 2 * k] = v
            r[0x10 + 2 * k] = v if rng.random() < 0.6 else rng.randrange(3, 26)
        if rng.random() < 0.6:
            r[0x11] = 18
            r[0x1C] = rng.choice([0, 1, 5, 9, 10, 50, 99, 100, rng.randrange(256)])
            r[0x1D] = r[0x1C] if rng.random() < 0.6 else rng.randrange(101)
        hpmax = rng.randrange(256)
        r[0x70] = hpmax
        r[0x1B5] = rng.choice([hpmax, rng.randrange(256), max(hpmax - 1, 0), min(hpmax + 1, 255)])
        r[0x1AB] = rng.choice([0, 1, 0x32, 0x33, 0x3C, 0x3D, 0x45, 0x46, 0xFF, rng.randrange(256), rng.randrange(40, 80)])
        r[0x1AA] = rng.randrange(256)
        r[0x1B3] = rng.choice([0, rng.randrange(1, 128), rng.randrange(128, 256)])
        for k in range(7):
            r[0x103 + 2 * k:0x105 + 2 * k] = struct.pack('<H', rng.choice([0, 0, rng.randrange(1, 1000),
                                                                          rng.randrange(65536)]))
        r[0x12C:0x130] = struct.pack('<I', rng.choice([0, rng.randrange(1000), rng.randrange(1 << 20),
                                                       rng.randrange(1 << 32)]))
        r[0x165:0x199] = bytes(52)
        eq = {}
        for k in (0, 1, 2, 3, 5):
            if rng.random() < 0.4:
                it = bytearray(rng.randrange(256) for _ in range(0x43))
                it[0x2A:0x2E] = bytes(4)
                it[0x2E] = rng.choice([0x1E, 0x05, 0x0C, 0x49, rng.randrange(0x60)])
                for w in (0x2F, 0x30, 0x31):
                    it[w] = rng.choice([0, 0, rng.randrange(1, 124)])  # the word table DS:0F0D holds 1..123
                if rng.random() < 0.1:
                    it[0x31] = 0x5D
                it[0x35] = rng.choice([0, 0, rng.randrange(8)])
                it[0x39] = rng.choice([0, 0, 1, 2, 5, 30, rng.randrange(256)])
                it[0x32] = rng.choice([0, rng.randrange(256)])
                it[0x33] = rng.choice([0, rng.randrange(256)])
                it[0x36] = rng.choice([0, 0, 1])
                eq[str(k)] = it.hex()
        r[0x1A7] = rng.choice([0, 1, rng.randrange(256)])
        r[0x1A8] = rng.choice([0, 1, 2])
        out.append({'record': r.hex(), 'equipment': eq, 'mode': rng.choice([5, 5, 0, 1, 3, 4]),
                    'detect': rng.choice([0, 1])})
    return out


def main():
    gamedir, path = sys.argv[1], sys.argv[2]
    n = int(sys.argv[3]) if len(sys.argv) > 3 else 600
    o = Oracle(gamedir)
    res = [o.run(c) for c in cases(n, 15701)]
    with open(path, 'w') as f:
        json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routine': 'tpov_0100:0041', 'cases': res},
                  f, separators=(',', ':'))


if __name__ == '__main__':
    main()
