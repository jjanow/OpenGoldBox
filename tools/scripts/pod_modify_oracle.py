#!/usr/bin/env python3
"""Pools of Darkness v1.10: Modify, tpov_0075:2668 (GAME.OVR 0x16748), run by the program itself (pod_party_emu.py,
unicorn) on made-up current characters and input sequences, for GoldBox.Core's PodModifyTests
(docs/re/pod-start-menu.md section 4).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_modify_oracle.py GAMEDIR [N] > modify.json

Inputs per case: the record (as DS:9CEE), the gate's answer, the mouse flags (DS:C5C5, the clicked field DS:AB0C)
and one input list read in turn by the menu tpov_0108:1009 (a value below 0x100 is a word: 0 raise, 1 lower, 2 Keep,
3 Exit, with DS:AAE6 = 0; 0x100 + k is the extended key k with DS:AAE6 = 1; 0x200 + f a click on field f:
DS:AB0C := f and Home) and by the name field's ReadKey root:6887
(raw keys). With the list used up the menu answers Exit and ReadKey 0 then Down. Real: the fewest / most hit points
tpov_0075:441e / tpov_00aa:3975 with their Constitution routines, the magic-user's spells tpov_0075:24e6 / :21ee, the
run-time library. Trapped and logged: the gate tpov_00aa:3594, the page tpov_00aa:0041 and :0791, the field drawing
tpov_0075:2526 (with the field it draws), tpov_00ec:0ebf, tpov_0102:0000, the window tpov_0108:00cb, the menu, the
bottom-line message root:54b0, ParamStr root:9ce3 (empty). Output per case: the log and the record after. The
header holds DS:0000-8FFF: the fixture is private.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import REC, PodEmu  # noqa: E402

from unicorn.x86_const import UC_X86_REG_SS  # noqa: E402

MODIFY = 'tpov_0075:2668'
MOUSE_ON, CLICKED, MENU_KEY = 0xC5C5, 0xAB0C, 0xAAE6
DUMP_BASE, DUMP_LEN = 0x0000, 0x9000


class Oracle:
    def __init__(self, gamedir):
        self.p = p = PodEmu(gamedir)
        self.e = e = p.e
        p.trap('tpov_00aa:3594', lambda e: (p.log.append(['gate']), e.pop_ret(0, self.case['gate'])))
        p.stub('tpov_00aa:0041', lambda e: ['page'])
        p.stub('tpov_00aa:0791', lambda e: ['page 0791'])
        p.stub('tpov_0075:2526', self._draw)
        p.stub('tpov_00ec:0ebf', lambda e: ['recalc'])
        p.stub('tpov_0102:0000', lambda e: ['kept'])
        p.stub('tpov_0108:00cb', lambda e: ['window', e.arg(0) & 0xFF])
        p.stub('root:54b0', lambda e: ['say', e.arg(2) & 0xFF, e.arg(0) & 0xFF, p.pstr(4)])
        p.trap('tpov_0108:1009', self._menu)
        p.stub('root:6977', ax=1)
        p.trap('root:6887', self._readkey)
        n9 = p.retf_size('root:9ce3')
        p.trap('root:9ce3', lambda e: (e.wb(e.arg(n9 + 2) * 16 + e.arg(n9), [0]), e.pop_ret(n9)))
        self.n_menu = p.retf_size('tpov_0108:1009')

    def _draw(self, e):
        bp = e.arg(0)
        field = e.rb(e.uc.reg_read(UC_X86_REG_SS) * 16 + ((bp - 0x38) & 0xFFFF))[0]
        return ['draw', field, e.arg(2) & 0xFF]

    def _next(self):
        k = self.used
        self.used += 1
        return self.case['inputs'][k] if k < len(self.case['inputs']) else None

    def _menu(self, e):
        v = self._next()
        if v is None:
            v = 3
        self.p.log.append(['menu'])
        if v >= 0x200:  # a mouse click on field v - 0x200: DS:AB0C, then Home
            e.set_dsb(CLICKED, v - 0x200)
            v = 0x147
        e.set_dsb(MENU_KEY, 1 if v >= 0x100 else 0)
        e.pop_ret(self.n_menu, v & 0xFF)

    def _readkey(self, e):
        v = self._next()
        if v is None:
            v = 0x50 if self.last_key == 0 else 0
        self.last_key = v
        self.p.log.append(['key'])
        e.pop_ret(0, v)

    def run(self, case):
        e, p = self.e, self.p
        self.case = case
        self.used = 0
        self.last_key = None
        p.log = []
        e.reset_heap()
        rp = p.record(bytes.fromhex(case['record']))
        e.set_dsb(MOUSE_ON, case['mouse'])
        e.set_dsb(CLICKED, 0)
        e.set_dsb(MENU_KEY, 0)
        out = dict(case)
        try:
            e.call(p.ovr(MODIFY), limit=20_000_000)
        except Exception as ex:  # noqa: BLE001
            out['out'] = {'error': str(ex).split(' at ')[0], 'log': p.log}
            return out
        out['out'] = {'log': p.log, 'record': e.rb(rp[0] * 16, REC).hex(), 'clicked': e.dsb(CLICKED)}
        return out


def record(rng, ds):
    r = bytearray(rng.randrange(256) for _ in range(REC))
    race = rng.randrange(6)
    r[0xAD] = race
    r[0x166] = rng.randrange(2)
    n = ds[0x6F57 + 14 * race]
    code = ds[0x6F57 + 14 * race + 1 + rng.randrange(n)]
    r[0xAE] = code
    for k in range(7):
        r[0x151 + k] = 0
        r[0x158 + k] = 0 if rng.random() < 0.85 else rng.randrange(1, 12)
    held = {0: [0], 1: [1], 2: [2], 3: [3], 4: [4], 5: [5], 6: [6], 8: [0, 2], 9: [0, 2, 5], 10: [0, 4], 11: [0, 5],
            12: [0, 6], 13: [2, 5], 14: [2, 6], 15: [2, 5, 6], 16: [5, 6]}.get(code, [rng.randrange(7)])
    for k in held:
        r[0x151 + k] = rng.choice([rng.randrange(1, 16), rng.randrange(1, 30), rng.randrange(8, 14)])
    r[0x139] = 0 if rng.random() < 0.8 else rng.randrange(1, 15)
    for s in range(6):
        r[0x11 + 2 * s] = rng.choice([rng.randrange(3, 19), 3, 18, 17, 19, rng.randrange(3, 26)])
    r[0x1C] = rng.choice([0, 0, rng.randrange(1, 101)])
    # Con 3..19: outside it tpov_00ec:3d89 returns an unset local (stack residue; the port gives 0)
    r[0x19] = rng.choice([3, 4, 15, 16, 17, 18, 19, rng.randrange(3, 20)])
    xp = rng.choice([1500001, 750000, 500000, 1500001, 750000, rng.randrange(1 << 24)])
    r[0x172:0x176] = struct.pack('<i', xp)
    r[0xB2] = rng.randrange(1, 200)
    r[0x17D] = rng.choice([0, 0, 2, rng.randrange(256)])
    for at in range(0x192, 0x198):  # the magic-user's slots 4..7 and 0x197 (tpov_0075:21ee's branches)
        if rng.random() < 0.5:
            r[at] = 0
    name = ''.join(rng.choice('ABCDEFGHIJ ') for _ in range(rng.randrange(1, 16)))
    r[0:16] = bytes([len(name)]) + name.encode() + bytes(15 - len(name))
    return r


def inputs(rng):
    out = []
    for _ in range(rng.randrange(3, 30)):
        x = rng.random()
        if x < 0.45:
            out.append(rng.choice([0, 0, 1, 1, 0, 1]))
        elif x < 0.75:
            out.append(0x100 + rng.choice([0x50, 0x50, 0x48, 0x47]))
        elif x < 0.92:
            out.append(rng.choice([0x41, 0x42, 0x20, 8, 0x7A, 0x7B, 0x31, 0x38, 0x5C, 0x35, 0, 0x53, 0, 0x50, 0x1B]))
        else:
            out.append(rng.choice([0x11B, 0x153, 2, 3, 0x48, 0x50, 0x200 + rng.randrange(8)]))
    if rng.random() < 0.6:
        out.append(2)  # Keep
    return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 900
    o = Oracle(gamedir)
    ds = o.e.rb(o.e.ds(0), 0x9000)
    rng = random.Random(17604)
    cases = [{'record': record(rng, ds).hex(), 'gate': rng.choice([1, 1, 1, 1, 0]), 'mouse': rng.choice([0, 0, 1]),
              'inputs': inputs(rng)} for _ in range(n)]
    res = [o.run(c) for c in cases]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': [MODIFY], 'ds_base': DUMP_BASE,
               'ds': o.e.rb(o.e.ds(DUMP_BASE), DUMP_LEN).hex(), 'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
