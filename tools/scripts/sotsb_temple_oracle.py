#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the temple's entries run by the program itself (por_emu.py, unicorn), for
GoldBox.Core's SotsbTempleProgramTests (docs/re/sotsb-town.md §5).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    sotsb_temple_oracle.py GAMEDIR OUT.json [N]

Each case: one made-up 0x1B7-byte record (the current member DS:7D38; items at +0x161 in 0x43-byte nodes linked at
+0x2A, some with the cursed byte +0x36), a set of effect ids the member carries, RandSeed DS:599C, then one entry of the
heal list tpov_006c:09c5 called directly: :0016 blindness, :00a3 disease, :0201(1..4) the cure-wounds rows and Heal,
:0732 poison, :04c7 Raise Dead, :0846 Remove Curse, :092b stone to flesh. Run as they are: the dice tpov_0145:11c6
and the heal tpov_0145:21bf. Scripted: the effect search tpov_0151:28c8 (answers from the case's set). Trapped and
logged: the removal tpov_0145:00a6 (id, the lock DS:87DC), the ability recalculation tpov_0145:16c0 (kind), the stat
recalculation tpov_0151:2141, Remove Curse's routine tpov_0113:376b (DS:8C67 = the member), the member message
tpov_0151:173f (mode, row, text). Out: the record and RandSeed after, the log, and the disease table DS:1B3E.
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

REC, ITEM = 0x1B7, 0x43
CURRENT, SEED, LOCK, CURSE_TARGET, DISEASES = 0x7D38, 0x599C, 0x87DC, 0x8C67, 0x1B3E
ENTRIES = {'blindness': (0x5B14, None), 'disease': (0x5BA1, None), 'cureLight': (0x5CFF, 1), 'cureSerious': (0x5CFF, 2),
           'cureCritical': (0x5CFF, 3), 'heal': (0x5CFF, 4), 'poison': (0x6230, None), 'raiseDead': (0x5FC5, None),
           'removeCurse': (0x6344, None), 'stoneToFlesh': (0x6429, None)}
FIND, REMOVE, ABILITIES, RECALC, REMOVE_CURSE, MESSAGE = 0x3AA19, 0x35E8E, 0x374A8, 0x3A292, 0x2FDB6, 0x39890
GETMEM = 0xC8F9
EFFECT_IDS = [0x21, 0x44, 0x1F, 0x22, 0x2B, 0x2C, 0x32, 0x39, 0x37, 0x16, 0x0F, 0x24, 0x05]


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
        e.trap_ovr(RECALC, self._recalc)
        e.trap_ovr(REMOVE_CURSE, self._remove_curse)
        e.trap_ovr(MESSAGE, self._message)
        self.log, self.effects = [], set()

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _find(self, e):
        # tpov_0151:28c8(var found: pointer (last pushed), id: byte, creature: pointer): AL = found
        id_ = e.arg(4) & 0xFF
        self.log.append(['has', id_])
        e.pop_ret(10, 1 if id_ in self.effects else 0)

    def _remove(self, e):
        id_ = e.arg(4) & 0xFF
        self.log.append(['remove', id_, e.dsb(LOCK)])
        self.effects.discard(id_)
        e.pop_ret(10)

    def _abilities(self, e):
        self.log.append(['abilities', e.arg(0) & 0xFF])
        e.pop_ret(6)

    def _recalc(self, e):
        self.log.append(['recalc'])
        e.pop_ret(4)

    def _remove_curse(self, e):
        self.log.append(['removeCurse', int(e.dsptr(CURSE_TARGET) == self.rp)])
        e.pop_ret(0)

    def _message(self, e):
        off, seg = e.arg(4), e.arg(6)
        n = e.rb(seg * 16 + off)[0]
        self.log.append(['message', e.arg(0) & 0xFF, e.arg(2) & 0xFF, e.rb(seg * 16 + off + 1, n).decode('latin-1')])
        e.pop_ret(12)

    def run(self, c):
        e = self.e
        e.reset_heap()
        self.log = []
        self.effects = set(c['effects'])
        rp = e.alloc(REC)
        self.rp = rp
        r = bytearray.fromhex(c['record'])
        ip = [e.alloc(ITEM) for _ in c['items']]
        r[0x161:0x165] = struct.pack('<HH', ip[0][1], ip[0][0]) if ip else bytes(4)
        r[0xFB:0xFF] = bytes(4)
        e.wb(lin(rp), r)
        for k, (p, it) in enumerate(zip(ip, c['items'])):
            b = bytearray.fromhex(it)
            nxt = ip[k + 1] if k + 1 < len(ip) else (0, 0)
            b[0x2A:0x2E] = struct.pack('<HH', nxt[1], nxt[0])
            e.wb(lin(p), b)
        e.set_dsptr(CURRENT, rp)
        e.set_dsb(LOCK, 0)
        e.set_dsptr(CURSE_TARGET, (0, 0))
        e.set_dsw(SEED, c['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, c['seed'] >> 16)
        e.set_dsb(0x67E7, 1)
        where, arg = ENTRIES[c['entry']]
        e.call(where, () if arg is None else (arg,))
        return {'record': e.rb(lin(rp), REC).hex(), 'log': self.log,
                'seed': e.dsw(SEED) | e.dsw(SEED + 2) << 16}


def rnd_record(rng):
    r = bytearray(rng.randrange(256) for _ in range(REC))
    r[0x1A6] = rng.choice([0, 0, 0, 1, 4, 5, 6, 6, 7, 7, 8, rng.randrange(256)])
    r[0x1A7] = rng.choice([0, 1, 1, rng.randrange(256)])
    hpmax = rng.choice([rng.randrange(1, 120), rng.randrange(256)])
    r[0x70] = hpmax
    r[0x1B5] = rng.choice([hpmax, hpmax, 0, rng.randrange(256), max(0, hpmax - rng.randrange(1, 20))])
    r[0x131] = rng.choice([rng.randrange(256), max(0, hpmax - rng.randrange(0, 40))])
    r[0x19] = rng.choice([0, 1, 13, 14, 15, 16, 17, 18, rng.randrange(3, 26), rng.randrange(256)])
    r[0x6B] = rng.choice([1, 1, rng.randrange(0, 8), 6])
    for k in range(8):
        r[0x111 + k] = rng.choice([0, 0, rng.randrange(1, 15), rng.randrange(128, 256)])
    r[0xEF] = rng.choice([0, rng.randrange(1, 15), rng.randrange(256)])
    return bytes(r)


def rnd_item(rng):
    b = bytearray(rng.randrange(256) for _ in range(ITEM))
    b[0x36] = rng.choice([0, 0, 0, 0, 1, rng.randrange(256)])
    return b.hex()


LIKELY = {'blindness': [0x21], 'disease': [0x1F, 0x22, 0x2B, 0x2C], 'poison': [0x37], 'removeCurse': [0x24],
          'heal': [0x21, 0x44, 0x22]}


def case(rng, entry):
    rec = bytearray(rnd_record(rng))
    if entry == 'raiseDead' and rng.random() < 0.7:
        rec[0x1A6] = 6
        rec[0x6B] = rng.choice([1, 2, 3, 4, 5, 6])
    if entry == 'stoneToFlesh' and rng.random() < 0.5:
        rec[0x1A6] = 7
    effects = {rng.choice(EFFECT_IDS) for _ in range(rng.choice([0, 0, 1, 2, 3, 5]))}
    if entry in LIKELY and rng.random() < 0.5:
        effects.add(rng.choice(LIKELY[entry]))
    return {'entry': entry, 'seed': rng.randrange(2 ** 32), 'record': rec.hex(),
            'items': [rnd_item(rng) for _ in range(rng.choice([0, 0, 1, 2, 4]))], 'effects': sorted(effects)}


def main(argv):
    gamedir, out = argv[1], argv[2]
    n = int(argv[3]) if len(argv) > 3 else 100
    rng = random.Random(1560)
    o = Oracle(gamedir)
    cases = []
    for entry in ENTRIES:
        for _ in range(n):
            c = case(rng, entry)
            c['out'] = o.run(c)
            cases.append(c)
    diseases = list(o.e.rb(o.e.ds(DISEASES), 4))
    with open(out, 'w') as f:
        json.dump({'program': 'SotSB v1.30 START.EXE / GAME.OVR', 'unit': 'tpov_006c', 'diseases': diseases,
                   'cases': cases}, f)
    print('%d cases -> %s; diseases DS:1B3E %s' % (len(cases), out, [hex(d) for d in diseases]))


if __name__ == '__main__':
    main(sys.argv)
