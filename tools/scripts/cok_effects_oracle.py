#!/usr/bin/env python3
"""Oracle for CoK v1.2's effect dispatcher and ability recalculation (GAME.OVR tpov_00db).

Runs the program's own routines under unicorn (por_emu) on random cases (fixed seed):
- classes: the dispatcher tpov_00db:057c(creature, class) for classes 0..31 on a made-up record, with the magic
  resistance tpov_00db:04f3 run for real (record 0x187, the cells DS:6B2F effect, DS:6B30 damage, DS:6B31 element
  flags, DS:6B33 spell). Scripted: the per-id trigger tpov_00db:0352 (logged: the id), the casting level
  tpov_00e6:29fe (the case's level, logged with its spell), the dice tpov_00db:1216 (the case's roll, logged).
- abilities: the recalculation tpov_00db:1743(ability, creature) for abilities 0..5 on a made-up record with items
  (+0x34 readied, +0x3D power, +0x3E kind) and effects. Scripted: the effect search tpov_00e6:2447 (the case's
  nodes: id, value at +3), the removal tpov_00db:01e9 (logged: id and its two other words) and the add
  tpov_00db:1285 (logged: id, minutes, value, removal flag).
  The class table DS:3903 is read by the routine itself and given in the output (classLevels).
Output: JSON {"classLevels": [...], "classes": [...], "abilities": [...]}; records and cells after, the logs.
Nothing from the game is stored but the eight bytes of DS:3903.

usage: python3 -P -E cok_effects_oracle.py COK_DIR [N] > effects.json
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U00DB, U00E6 = 0x33FAB, 0x365A6
REC, ITEM, NODE = 0x199, 0x3F, 9
EFFECT, DAMAGE, FLAGS, SPELL = 0x6B2F, 0x6B30, 0x6B31, 0x6B33
CLASS_LEVELS = 0x3903
EFFECT_IDS = [0x26, 0x71, 0x0C, 0x3E, 0x0E]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class DispatchOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        e.trap_ovr(U00DB + 0x0352, self._trigger)
        e.trap_ovr(U00E6 + 0x29FE, self._level)
        e.trap_ovr(U00DB + 0x1216, self._dice)
        e.trap_ovr(U00E6 + 0x2447, self._find)
        e.trap_ovr(U00DB + 0x01E9, self._remove)
        e.trap_ovr(U00DB + 0x1285, self._add)
        self.log, self.nodes = [], {}

    def _trigger(self, e):
        self.log.append(['id', e.arg(0) & 0xFF])
        e.pop_ret(6)

    def _level(self, e):
        self.log.append(['level', e.arg(0) & 0xFF])
        e.pop_ret(2, self.level & 0xFF)

    def _dice(self, e):
        self.log.append(['dice', e.arg(0) & 0xFF, e.arg(2) & 0xFF])
        e.pop_ret(4, self.dice)

    def _find(self, e):
        node = self.nodes.get(e.arg(4) & 0xFF)
        if node is not None:
            e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', node[1], node[0]))
        e.pop_ret(10, 1 if node is not None else 0)

    def _remove(self, e):
        self.log.append(['remove', e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(10)

    def _add(self, e):
        self.log.append(['add', e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(12)

    def place(self, c):
        e = self.e
        e.reset_heap()
        self.log = []
        rec = e.alloc(REC)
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
        self.nodes = {}
        for nid, value in c.get('effects', []):
            if nid in self.nodes:
                continue  # the search returns the first
            p = e.alloc(NODE)
            e.wb(p[0] * 16, bytes([nid, 0, 0, value, 0, 0, 0, 0, 0]))
            self.nodes[nid] = p
        return rec

    def classes(self, c):
        e = self.e
        rec = self.place(c)
        self.level, self.dice = c['level'], c['dice']
        e.set_dsb(EFFECT, c['effect'])
        e.set_dsb(DAMAGE, c['damage'])
        e.set_dsb(FLAGS, c['flags'])
        e.set_dsb(SPELL, c['spell'])
        # The creature is a var parameter: 057c gets a pointer to the far pointer (0352 is handed the same
        # pointer, 04f3 the record itself, tpov_00db:071e).
        cell = e.alloc(4)
        e.wb(cell[0] * 16, struct.pack('<HH', rec[1], rec[0]))
        e.call(U00DB + 0x057C, [c['class'], cell[0], cell[1]])
        out = dict(c)
        out['after'] = [e.dsb(EFFECT), e.dsb(DAMAGE)]
        out['log'] = self.log
        return out

    def ability(self, c):
        e = self.e
        rec = self.place(c)
        e.call(U00DB + 0x1743, [rec[0], rec[1], c['ability']])
        out = dict(c)
        out['record_after'] = e.rb(rec[0] * 16, REC).hex()
        out['log'] = self.log
        return out


def rnd_record(rng):
    b = bytearray(rng.randrange(256) for _ in range(REC))
    for k in range(6):
        b[0x10 + 2 * k] = rng.choice([3, 6, 7, 12, 13, 14, 15, 16, 17, 18, 18, 19, 20, 21, 24, 25, rng.randrange(256)])
        b[0x11 + 2 * k] = rng.choice([b[0x10 + 2 * k], rng.randrange(256)])
    b[0x1C] = rng.choice([0, 50, 99, 100, rng.randrange(256)])
    b[0x1D] = rng.choice([0, 50, 99, 100, rng.randrange(256)])
    for k in range(8):
        b[0xF9 + k] = rng.choice([0, 0, 0, 1, 3, 9, 12, 20, rng.randrange(256)])
        b[0x101 + k] = rng.choice([0, 0, 0, 0, 2, 7, rng.randrange(256)])
    b[0xD7] = rng.choice([0, 0, 1, 4, rng.randrange(256)])
    b[0x62] = rng.choice([10, 40, 90, rng.randrange(256)])
    b[0x197] = rng.choice([0, 1, b[0x62], b[0x62] - 3 & 0xFF, rng.randrange(256)])
    b[0x11B] = rng.choice([5, 30, rng.randrange(256)])
    b[0x187] = rng.choice([0, 0, 5, 30, 0x80, rng.randrange(256)])
    return b.hex()


def rnd_item(rng):
    b = bytearray(rng.randrange(256) for _ in range(ITEM))
    b[0x34] = rng.choice([0, 1, 1, 1])
    b[0x3E] = rng.choice([0x80 + rng.randrange(0x10), 0x80 + rng.randrange(0x10), rng.randrange(256)])
    b[0x3D] = rng.choice([rng.randrange(8), rng.randrange(256)])
    return b.hex()


def cases(n, seed=0x00DB):
    rng = random.Random(seed)
    classes = []
    for k in range(n):
        classes.append({'class': k // 2 % 32 if k % 2 else rng.choice([6, 9]), 'record': rnd_record(rng),
                        'effect': rng.choice([0, 0x5B, 0x52, 0x10, rng.randrange(256)]),
                        'damage': rng.choice([0, 0, 7, rng.randrange(256)]),
                        'flags': rng.choice([0, 8, rng.randrange(256)]),
                        'spell': rng.randrange(256), 'level': rng.choice([1, 5, 9, 12, 20, rng.randrange(256)]),
                        'dice': rng.randrange(1, 101)})
    abilities = []
    for k in range(n * 2):
        effects = [[i, rng.choice([0x60, 0x65, 0x66, 0x70, 0x75, 0x80, 0xE5, rng.randrange(256)])]
                   for i in rng.sample(EFFECT_IDS, rng.choice([0, 0, 1, 2, 3]))]
        abilities.append({'ability': k % 6 if k % 13 else 6 + k % 3, 'record': rnd_record(rng),
                          'items': [rnd_item(rng) for _ in range(rng.choice([0, 1, 2, 3, 4]))],
                          'effects': effects})
    return classes, abilities


def main(argv):
    o = DispatchOracle(argv[1])
    n = int(argv[2]) if len(argv) > 2 else 400
    classes, abilities = cases(n)
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00db:057c, tpov_00db:04f3, tpov_00db:1743',
               'classLevels': list(o.e.rb(o.e.ds(CLASS_LEVELS), 8)),
               'classes': [o.classes(c) for c in classes], 'abilities': [o.ability(c) for c in abilities]},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
