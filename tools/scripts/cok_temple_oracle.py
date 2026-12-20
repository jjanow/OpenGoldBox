#!/usr/bin/env python3
"""Oracle for CoK v1.2's temple cures (GAME.OVR tpov_0044) and the money totals (tpov_00a8:3424, tpov_00b3:00d3).

Runs the program's own routines under unicorn (por_emu) on random cases (fixed seed):
- total: the current character's steel total tpov_00a8:3424 (five coin words +0xEB..+0xF3) and the pool's
  tpov_00b3:00d3 (five dwords DS:6B0C..), both returned as DX:AX.
- cure: one heal entry (:027f blindness, :0323 disease, :044c(1..4) cure light / serious / critical / heal, :0688
  raise dead, :0924 poison, :0a44 remove curse, :0b32 stone to flesh) called directly on a made-up record (random
  bytes, then the fields the entries read), with the cure-anyway question :0045 and the pay question :00f2 run for
  real, as are the money routines (:3424, :00d3, :0155, :018f) and the number formatting.
  Scripted: the yes / no question tpov_00fd:177f (answers from the case, logged), the effect search tpov_00e6:2447
  (found when the id is in the case's set), the dice tpov_00db:1216 (the case's value, logged with sides / count).
  Trapped and logged: the member message tpov_00e6:1883 (its first argument), the clear tpov_00e6:196a, the
  row-24 message tpov_00e6:1827, the price box root:56bc (the number in it), the effect removal tpov_00db:01e9 (id and
  the lock DS:6B38), the recalculation tpov_00db:1743 (its argument), the heal tpov_00db:21ea (the amount), the
  remove-curse routine tpov_00ba:35f5 (whether DS:6FEB holds the member).
Output: JSON {"totals": [...], "cures": [...]}; records and pools after, the logs. Nothing from the game is stored.

usage: python3 -P -E cok_temple_oracle.py COK_DIR [N] > temple.json
"""
import json
import os
import random
import re
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U0044, U00A8, U00B3, U00E6, U00FD, U00DB, U00BA = 0x5135, 0x26D6B, 0x2B8F2, 0x365A6, 0x3AE3F, 0x33FAB, 0x2DC0B
REC, ITEM = 0x199, 0x3F
CUR, POOL, LOCK, CURSED_MEMBER = 0x6096, 0x6B0C, 0x6B38, 0x6FEB
BOX = (0x521, 0x4AC)  # root:56bc
ENTRIES = {'blindness': (0x027F, None), 'disease': (0x0323, None), 'light': (0x044C, 1), 'serious': (0x044C, 2),
           'critical': (0x044C, 3), 'heal': (0x044C, 4), 'raise': (0x0688, None), 'poison': (0x0924, None),
           'curse': (0x0A44, None), 'stone': (0x0B32, None)}
EFFECTS = [0x21, 0x1F, 0x22, 0x2B, 0x2C, 0x32, 0x39, 0x37, 0x24, 0x44, 0x20, 0x16, 0x0F]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class TempleOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        e.trap_ovr(U00FD + 0x177F, self._yesno)
        e.trap_ovr(U00E6 + 0x2447, self._has)
        e.trap_ovr(U00DB + 0x1216, self._dice)
        e.trap_ovr(U00E6 + 0x1883, self._member)
        e.trap_ovr(U00E6 + 0x196A, self._logged('clear', 0))
        e.trap_ovr(U00E6 + 0x1827, self._logged('message', 4))
        e.trap_ovr(U00DB + 0x01E9, self._remove)
        e.trap_ovr(U00DB + 0x1743, self._recalc)
        e.trap_ovr(U00DB + 0x21EA, self._heal)
        e.trap_ovr(U00BA + 0x35F5, self._curse)
        e.trap_start(*BOX, self._box)

    def _logged(self, name, nbytes):
        def f(e):
            self.log.append([name])
            e.pop_ret(nbytes)
        return f

    def _text(self, off, seg):
        e = self.e
        n = e.rb(seg * 16 + off, 1)[0]
        return e.rb(seg * 16 + off + 1, n).decode('latin-1')

    def _yesno(self, e):
        a = self.answers.pop(0) if self.answers else 'N'
        self.log.append(['yesno', a])
        e.pop_ret(10, ord(a))

    def _has(self, e):
        e.pop_ret(10, 1 if (e.arg(4) & 0xFF) in self.effects else 0)

    def _dice(self, e):
        self.log.append(['dice', e.arg(0) & 0xFF, e.arg(2) & 0xFF])
        e.pop_ret(4, self.dice)

    def _member(self, e):
        self.log.append(['member', e.arg(0) & 0xFF])
        e.pop_ret(12)

    def _remove(self, e):
        self.log.append(['remove', e.arg(4) & 0xFF, e.dsb(LOCK)])
        e.pop_ret(10)

    def _recalc(self, e):
        self.log.append(['recalc', e.arg(0) & 0xFF])
        e.pop_ret(6)

    def _heal(self, e):
        self.log.append(['heal', e.arg(2) & 0xFF])
        e.pop_ret(8, 0)

    def _curse(self, e):
        self.log.append(['curse', list(self.e.dsptr(CURSED_MEMBER)) == list(self.rec)])
        e.pop_ret(0)

    def _box(self, e):
        m = re.search(r'(\d+)', self._text(e.arg(0), e.arg(2)))
        self.log.append(['price', int(m.group(1)) if m else -1])
        e.pop_ret(18)

    def place(self, c):
        e = self.e
        e.reset_heap()
        self.log = []
        self.rec = rec = e.alloc(REC)
        b = bytearray.fromhex(c['record'])
        prev = None
        for it in reversed(c.get('items', [])):
            p = e.alloc(ITEM)
            ib = bytearray.fromhex(it)
            struct.pack_into('<HH', ib, 0x2A, *(prev[1], prev[0]) if prev else (0, 0))
            e.wb(p[0] * 16, ib)
            prev = p
        struct.pack_into('<HH', b, 0x143, *(prev[1], prev[0]) if prev else (0, 0))
        e.wb(rec[0] * 16, b)
        e.set_dsptr(CUR, rec)
        e.wb(e.ds(POOL), struct.pack('<5I', *c['pool']))
        e.set_dsb(LOCK, 0)
        return rec

    def total(self, c):
        rec = self.place(c)
        ax, dx = self.e.call(U00A8 + 0x3424, [rec[0], rec[1]])
        pax, pdx = self.e.call(U00B3 + 0x00D3, [self.e.dseg, POOL])
        out = dict(c)
        out['character'] = ax | dx << 16
        out['pool_total'] = pax | pdx << 16
        return out

    def cure(self, c):
        e = self.e
        rec = self.place(c)
        self.answers, self.effects, self.dice = list(c['answers']), set(c['effects']), c['dice']
        off, arg = ENTRIES[c['entry']]
        e.call(U0044 + off, [] if arg is None else [arg])
        out = dict(c)
        out['record_after'] = e.rb(rec[0] * 16, REC).hex()
        out['pool_after'] = list(struct.unpack('<5I', e.rb(e.ds(POOL), 20)))
        out['log'] = self.log
        return out


def rnd_record(rng):
    b = bytearray(rng.randrange(256) for _ in range(REC))
    for k in range(5):
        struct.pack_into('<H', b, 0xEB + 2 * k, rng.choice([0, 0, 3, 40, 1000, 30000, rng.randrange(65536)]))
    b[0x188] = rng.choice([0, 0, 1, 4, 6, 6, 7, rng.randrange(256)])
    b[0x5A] = rng.choice([0, 1, 2, 3, 5, rng.randrange(256)])
    b[0x19] = rng.choice([0, 3, 13, 14, 15, 16, 17, 18, rng.randrange(256)])
    b[0x62] = rng.choice([10, 40, 90, rng.randrange(256)])
    b[0x197] = rng.choice([0, 1, b[0x62], b[0x62] - 3 & 0xFF, rng.randrange(256)])
    b[0x11B] = rng.choice([5, 30, rng.randrange(256)])
    for k in range(8):
        b[0xF9 + k] = rng.choice([0, 0, 1, 5, 12, rng.randrange(256)])
    return b.hex()


def rnd_item(rng):
    b = bytearray(rng.randrange(256) for _ in range(ITEM))
    b[0x36] = rng.choice([0, 0, 1])
    return b.hex()


def rnd_pool(rng):
    return [rng.choice([0, 0, 5, 100, 70000, rng.randrange(1 << 32)]) for _ in range(5)]


def cases(n, seed=0x0044):
    rng = random.Random(seed)
    totals = [{'record': rnd_record(rng), 'pool': rnd_pool(rng)} for _ in range(n // 4)]
    cures = []
    for k in range(n):
        entry = list(ENTRIES)[k % len(ENTRIES)]
        cures.append({'entry': entry, 'record': rnd_record(rng), 'pool': rnd_pool(rng),
                      'items': [rnd_item(rng) for _ in range(rng.choice([0, 0, 1, 2]))],
                      'effects': sorted(rng.sample(EFFECTS, rng.choice([0, 0, 1, 2, 4]))),
                      'answers': ''.join(rng.choice('YYYN') for _ in range(2)),
                      'dice': rng.randrange(1, 25)})
    return totals, cures


def main(argv):
    o = TempleOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 400
    totals, cures = cases(n)
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_0044, tpov_00a8:3424, tpov_00b3:00d3',
               'totals': [o.total(c) for c in totals], 'cures': [o.cure(c) for c in cures]}, sys.stdout,
              separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
