#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the camp's Fix tpov_00e1:2f86 run by the program itself (por_emu.py, unicorn),
for GoldBox.Core's SotsbCampFixProgramTests (docs/re/sotsb-town.md §2, "Fix").

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    sotsb_fix_oracle.py GAMEDIR OUT.json [N]

Each case: a made-up party of 1..6 0x1B7-byte records linked at +0x19D (DS:7D3C the first, DS:7D38 the current one),
a set of effect ids per member, RandSeed DS:599C, the rest time DS:8D9C (14 bytes) and the answers of the two rests
(interrupted or not), then Fix called directly with its var flag. Run as they are: Fix's own routines :0000 :2139
:215c :2291 :2377 :23d1 :25ec :27c2 :28fe :2e41, the dice tpov_0145:11c6, the heal tpov_0145:21bf, Move.
Scripted: the effect search tpov_0151:28c8 (answers from the member's set). Trapped and logged: the rest loop
tpov_010c:0d25 (the rest time DS:8D9C it is given; it answers the case's flag), the removal tpov_0145:00a6 (member,
id, the lock DS:87DC), the ability recalculation tpov_0145:16c0 (member, kind), Remove Curse's routine
tpov_0113:376b (DS:8C67's member), the member message tpov_0151:173f (member, mode, row, text), the party list
tpov_0151:07c4 and the position line tpov_0151:316a. Out: the records, the flag, RandSeed and the rest time after.
The records are made up here; the output goes in tests/fixtures-private/sotsb/program-v1.30.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC = 0x1B7
HEAD, CURRENT, SEED, LOCK, CURSE_TARGET, REST_TIME, MODE = 0x7D3C, 0x7D38, 0x599C, 0x87DC, 0x8C67, 0x8D9C, 0x67E7
FIX = 0x1CFEB  # tpov_00e1:2f86
FIND, REMOVE, ABILITIES, REMOVE_CURSE, MESSAGE = 0x3AA19, 0x35E8E, 0x374A8, 0x2FDB6, 0x39890
REST, PARTY_LIST, POSITION = 0x2C3F7, 0x38915, 0x3B2BB
GETMEM = 0xC8F9
EFFECT_IDS = [0x21, 0x22, 0x44, 0x1F, 0x2B, 0x2C, 0x37, 0x16, 0x0F, 0x24, 0x05]
CURES = [3, 0x62, 0x3A, 0x47, 0x24, 0x43, 0x4B, 0x2B, 0x59, 0x71, 0x25, 0x27]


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
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_ovr(FIND, self._find)
        e.trap_ovr(REMOVE, self._remove)
        e.trap_ovr(ABILITIES, self._abilities)
        e.trap_ovr(REMOVE_CURSE, self._remove_curse)
        e.trap_ovr(MESSAGE, self._message)
        e.trap_ovr(REST, self._rest)
        e.trap_ovr(PARTY_LIST, self._party_list)
        e.trap_ovr(POSITION, self._position)
        self.log, self.effects, self.ptrs, self.rests = [], [], [], []

    def _who(self, off, seg):
        return self.ptrs.index((seg, off)) if (seg, off) in self.ptrs else -1

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _find(self, e):
        # tpov_0151:28c8(var found, id: byte, creature): AL = found
        who, id_ = self._who(e.arg(6), e.arg(8)), e.arg(4) & 0xFF
        self.log.append(['has', who, id_])
        e.pop_ret(10, 1 if who >= 0 and id_ in self.effects[who] else 0)

    def _remove(self, e):
        who, id_ = self._who(e.arg(6), e.arg(8)), e.arg(4) & 0xFF
        self.log.append(['remove', who, id_, e.dsb(LOCK)])
        if who >= 0:
            self.effects[who].discard(id_)
        e.pop_ret(10)

    def _abilities(self, e):
        self.log.append(['abilities', self._who(e.arg(2), e.arg(4)), e.arg(0) & 0xFF])
        e.pop_ret(6)

    def _remove_curse(self, e):
        p = e.dsptr(CURSE_TARGET)
        self.log.append(['removeCurse', self.ptrs.index(p) if p in self.ptrs else -1])
        e.pop_ret(0)

    def _message(self, e):
        off, seg = e.arg(4), e.arg(6)
        n = e.rb(seg * 16 + off)[0]
        self.log.append(['message', self._who(e.arg(8), e.arg(10)), e.arg(0) & 0xFF, e.arg(2) & 0xFF,
                         e.rb(seg * 16 + off + 1, n).decode('latin-1')])
        e.pop_ret(12)

    def _rest(self, e):
        t = [e.dsw(REST_TIME + 2 * k) for k in range(7)]
        flag = self.rests.pop(0) if self.rests else 0
        self.log.append(['rest', e.arg(0) & 0xFF] + t)
        e.pop_ret(2, flag)

    def _party_list(self, e):
        self.log.append(['partyList', self._who(e.arg(0), e.arg(2))])
        e.pop_ret(4)

    def _position(self, e):
        self.log.append(['position'])
        e.pop_ret(0)

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.log = []
        self.effects = [set(s) for s in c['effects']]
        self.rests = list(c['rests'])
        self.ptrs = [e.alloc(REC) for _ in c['records']]
        for k, (p, h) in enumerate(zip(self.ptrs, c['records'])):
            r = bytearray.fromhex(h)
            r[0x161:0x165] = bytes(4)
            r[0xFB:0xFF] = bytes(4)
            nxt = self.ptrs[k + 1] if k + 1 < len(self.ptrs) else (0, 0)
            r[0x19D:0x1A1] = struct.pack('<HH', nxt[1], nxt[0])
            e.wb(lin(p), r)
        e.set_dsptr(HEAD, self.ptrs[0])
        e.set_dsptr(CURRENT, self.ptrs[c['current']])
        e.set_dsb(LOCK, 0)
        e.set_dsptr(CURSE_TARGET, (0, 0))
        e.set_dsw(SEED, c['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, c['seed'] >> 16)
        e.set_dsb(MODE, 2)
        for k, w in enumerate(c['restTime']):
            e.set_dsw(REST_TIME + 2 * k, w)
        flag = e.alloc(16)
        e.wb(lin(flag), b'\x5a')
        e.call(FIX, (flag[0], flag[1]))
        recs = []
        for p in self.ptrs:
            r = bytearray(e.rb(lin(p), REC))
            r[0x19D:0x1A1] = bytes(4)
            recs.append(r.hex())
        return {'records': recs, 'log': self.log, 'interrupted': e.rb(lin(flag))[0],
                'seed': e.dsw(SEED) | e.dsw(SEED + 2) << 16,
                'restTime': [e.dsw(REST_TIME + 2 * k) for k in range(7)]}


def rnd_record(rng):
    r = bytearray(rng.randrange(256) for _ in range(REC))
    r[0x1A6] = rng.choice([0, 0, 0, 0, 0, 1, 4, 5, 6, 6, 7, 7, 8, rng.randrange(256)])
    r[0x1A7] = rng.choice([0, 1, 1, rng.randrange(256)])
    hpmax = rng.choice([rng.randrange(1, 120), rng.randrange(256)])
    r[0x70] = hpmax
    r[0x1B5] = rng.choice([hpmax, hpmax, 0, rng.randrange(256), max(0, hpmax - rng.randrange(1, 40))])
    r[0x131] = rng.choice([rng.randrange(256), max(0, hpmax - rng.randrange(0, 40))])
    r[0x15] = rng.choice([3, 4, rng.randrange(3, 19), rng.randrange(256)])
    r[0x19] = rng.choice([0, 1, 13, 14, 15, 16, 17, 18, rng.randrange(3, 26), rng.randrange(256)])
    r[0x6B] = rng.choice([1, 2, rng.randrange(0, 8), 3])
    for k in range(8):
        r[0x111 + k] = rng.choice([0, 0, rng.randrange(1, 15), rng.randrange(128, 256)])
    r[0xEF] = rng.choice([0, rng.randrange(1, 15), rng.randrange(256)])
    for k in range(0x4B):
        r[0x1E + k] = rng.choice([0, 0, 0, rng.choice(CURES), rng.choice(CURES) | 0x80, rng.randrange(256)])
    for o in range(0x132, 0x14E):
        r[o] = rng.choice([0, 0, rng.randrange(1, 4), rng.randrange(1, 9), rng.randrange(256)])
    return bytes(r)


def case(rng):
    n = rng.choice([1, 2, 3, 4, 5, 6, 6])
    recs = [bytearray(rnd_record(rng)) for _ in range(n)]
    if rng.random() < 0.15:  # nobody hurt
        for r in recs:
            r[0x1B5] = r[0x70]
    effects = []
    for _ in range(n):
        s = {rng.choice(EFFECT_IDS) for _ in range(rng.choice([0, 0, 0, 1, 2, 3]))}
        effects.append(sorted(s))
    rests = [rng.choice([0, 0, 0, 1]), rng.choice([0, 0, 0, 1])]
    return {'seed': rng.randrange(2 ** 32), 'current': rng.randrange(n), 'records': [r.hex() for r in recs],
            'effects': effects, 'rests': rests, 'restTime': [rng.choice([0, rng.randrange(60)]) for _ in range(7)]}


def main(argv):
    gamedir, out = argv[1], argv[2]
    n = int(argv[3]) if len(argv) > 3 else 600
    rng = random.Random(1570)
    o = Oracle(gamedir)
    cases, dropped = [], 0
    while len(cases) < n:
        c = case(rng)
        try:
            c['out'] = o.run(c)
        except RuntimeError as err:  # a division by zero (int 0) in :23d1 [?]: logged, not kept
            dropped += 1
            print('dropped:', err, file=sys.stderr)
            continue
        cases.append(c)
    with open(out, 'w') as f:
        json.dump({'program': 'SotSB v1.30 START.EXE / GAME.OVR', 'unit': 'tpov_00e1', 'routine': '2f86',
                   'cases': cases}, f)
    print('%d cases -> %s (%d dropped)' % (len(cases), out, dropped))


if __name__ == '__main__':
    main(sys.argv)
