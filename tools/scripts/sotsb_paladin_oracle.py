#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: View's paladin entries Heal tpov_0100:3dc0 and Cure tpov_0100:3eea run by the
program itself (por_emu.py, unicorn), for GoldBox.Core's SotsbPaladinProgramTests (docs/re/sotsb-party.md §8).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    sotsb_paladin_oracle.py GAMEDIR OUT.json [N]

Each case: two made-up 0x1B7-byte records, the paladin and a second member (the party list DS:7D3C, linked at
+0x19D), each with a set of effect ids it carries; the pick tpov_0151:36a2 answers the case's ``target`` (the paladin,
the other member or none), the yes/no tpov_016b:1885 the case's ``answer``. Run as they are: the heal tpov_0145:21bf,
the second-class test tpov_0164:0d6b. Scripted: the effect search tpov_0151:28c8 (answers from the creature's set).
Trapped and logged: the pick (its prompt), the effect removal tpov_0145:00a6 (id, the lock DS:87DC), the effect add
tpov_0145:1235 (on-remove flag, param, minutes, id, creature), the row-24 line tpov_0151:16e3 (text), the member line
tpov_0151:173f (pause, row, text, creature), the question (text), the clear tpov_0151:1827, the redraw tpov_0151:3031
and the page tpov_0100:0041. Out: both records after and the log.
The records are made up here; the output goes in tests/fixtures-private/sotsb/program-v1.30.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1B7
HEAL, CURE = 0x2AF21, 0x2B04B                       # tpov_0100:3dc0 / :3eea (paladin)
PICK, LINE, MEMBER, ASK, CLEAR, REDRAW, PAGE = 0x3B7F3, 0x39834, 0x39890, 0x3EA58, 0x39978, 0x3B182, 0x271A2
FIND, REMOVE, ADD = 0x3AA19, 0x35E8E, 0x3701D        # tpov_0151:28c8, tpov_0145:00a6, tpov_0145:1235
LOCK, HEAD = 0x87DC, 0x7D3C
EFFECT_IDS = [0x1F, 0x22, 0x2B, 0x2C, 0x6D, 0x6E, 0x05, 0x21]


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(start, ovr)
        e.trap_ovr(PICK, self._pick)
        e.trap_ovr(LINE, lambda e: (self.log.append(['line', self._str(e.arg(2), e.arg(0))]), e.pop_ret(4)))
        e.trap_ovr(MEMBER, lambda e: (self.log.append(['member', e.arg(0) & 0xFF, e.arg(2) & 0xFF,
                                                       self._str(e.arg(6), e.arg(4)), self._who(e.arg(10), e.arg(8))]),
                                      e.pop_ret(12)))
        e.trap_ovr(ASK, self._ask)
        e.trap_ovr(CLEAR, lambda e: (self.log.append(['clear']), e.pop_ret(0)))
        e.trap_ovr(REDRAW, lambda e: (self.log.append(['redraw']), e.pop_ret(0)))
        e.trap_ovr(PAGE, lambda e: (self.log.append(['page']), e.pop_ret(0)))
        e.trap_ovr(FIND, self._find)
        e.trap_ovr(REMOVE, self._remove)
        e.trap_ovr(ADD, self._add)

    def _str(self, seg, off):
        n = self.e.rb(seg * 16 + off)[0]
        return self.e.rb(seg * 16 + off + 1, n).decode('latin-1')

    def _who(self, seg, off):
        return self.index.get((seg, off), -1)

    def _pick(self, e):
        # (var creature (last pushed), 0, 1, prompt)
        self.log.append(['pick', self._str(e.arg(10), e.arg(8)), self._who(*struct.unpack('<HH', e.rb(e.arg(2) * 16 + e.arg(0), 4))[::-1])])
        t = self.case['target']
        p = self.recs[t] if t is not None else (0, 0)
        e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', p[1], p[0]))
        e.pop_ret(12)

    def _ask(self, e):
        self.log.append(['ask', self._str(e.arg(10), e.arg(8))])
        e.pop_ret(12, ord('Y') if self.case['answer'] else ord('N'))

    def _find(self, e):
        # tpov_0151:28c8(var found (last pushed), id, creature): AL = found
        id_, who = e.arg(4) & 0xFF, self._who(e.arg(8), e.arg(6))
        self.log.append(['has', id_, who])
        e.pop_ret(10, 1 if id_ in self.effects[who] else 0)

    def _remove(self, e):
        # tpov_0145:00a6(record, id, creature)
        id_, who = e.arg(4) & 0xFF, self._who(e.arg(8), e.arg(6))
        self.log.append(['remove', id_, who, e.dsb(LOCK)])
        self.effects[who].discard(id_)
        e.pop_ret(10)

    def _add(self, e):
        # tpov_0145:1235(creature, id, minutes, param, on remove): the flag pushed last
        who = self._who(e.arg(10), e.arg(8))
        self.log.append(['add', e.arg(0) & 0xFF, e.arg(2) & 0xFF, e.arg(4), e.arg(6) & 0xFF, who])
        e.pop_ret(12)

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.case, self.log = c, []
        self.effects = [set(x) for x in c['effects']]
        self.recs, self.index = [], {}
        for r in c['records']:
            p = e.alloc(REC)
            self.index[p] = len(self.recs)
            self.recs.append(p)
        for k, (p, r) in enumerate(zip(self.recs, c['records'])):
            b = bytearray.fromhex(r)
            nxt = self.recs[k + 1] if k + 1 < len(self.recs) else (0, 0)
            b[0x19D:0x1A1] = struct.pack('<HH', nxt[1], nxt[0])
            b[0xFB:0xFF] = bytes(4)
            b[0x161:0x165] = bytes(4)
            e.wb(lin(p), b)
        e.set_dsptr(HEAD, self.recs[0])
        e.set_dsptr(0x7D38, self.recs[c['paladin']])
        e.set_dsb(LOCK, 0)
        e.set_dsb(0x67E7, 1)
        pal = self.recs[c['paladin']]
        e.call(HEAL if c['entry'] == 'heal' else CURE, (pal[0], pal[1]))
        return dict(c, after=[e.rb(lin(p), REC).hex() for p in self.recs], log=self.log)


def rnd_record(rng):
    r = bytearray(rng.randrange(256) for _ in range(REC))
    name = ''.join(rng.choice('ABCDEFGHIJKLMNOP') for _ in range(rng.randint(3, 15)))
    r[0] = len(name)
    r[1:1 + len(name)] = name.encode()
    r[0x1A6] = rng.choice([0, 0, 0, 1, 4, 5, 6, 7])
    hpmax = rng.choice([rng.randrange(1, 120), rng.randrange(256)])
    r[0x70] = hpmax
    r[0x1B5] = rng.choice([hpmax, 0, rng.randrange(256), max(0, hpmax - rng.randrange(1, 20))])
    r[0x114] = rng.choice([0, 1, 5, 9, 15, rng.randrange(256)])
    r[0x11B] = rng.choice([0, 0, 3, 9, rng.randrange(256)])
    r[0x6D] = rng.choice([0, 1, 2, 5])
    for k in range(8):
        r[0x111 + k] = rng.choice([r[0x111 + k], 0, rng.randrange(1, 15)])
    return r


def cases(n, seed=15614):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        recs = [rnd_record(rng).hex() for _ in range(2)]
        out.append({'entry': rng.choice(['heal', 'cure', 'cure']), 'records': recs,
                    'paladin': rng.randrange(2), 'target': rng.choice([0, 1, 1, None]),
                    'answer': rng.choice([0, 1]),
                    'effects': [sorted(set(rng.choice(EFFECT_IDS) for _ in range(rng.choice([0, 0, 1, 2, 3]))))
                                for _ in range(2)]})
    return out


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    n = int(sys.argv[3]) if len(sys.argv) > 3 else 800
    o = Oracle(gamedir)
    res = [o.run(c) for c in cases(n)]
    with open(out, 'w') as f:
        json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routines': ['tpov_0100:3dc0', 'tpov_0100:3eea'],
                   'cases': res}, f, separators=(',', ':'))


if __name__ == '__main__':
    main()
