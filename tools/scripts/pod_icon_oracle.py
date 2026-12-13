#!/usr/bin/env python3
"""Pools of Darkness v1.10: the icon editor tpov_0075:3d36 (GAME.OVR 0x17E16) with its menu switch :39a6 and the
recolour :3b04 run by the program itself (pod_party_emu.py, unicorn) on made-up records and answer lists, for
GoldBox.Core's PodIconEditorTests (docs/re/pod-start-menu.md section 3).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_icon_oracle.py GAMEDIR [N] > icon.json

Per case: the record's icon bytes 0x19A..0x1A3 (as DS:9CEE), a list of menu answers (word position, extended flag
DS:AAE6) read in turn by the horizontal menu tpov_0108:1009, and the closing question's answers. With the list used
up the menu answers its Exit word (main: 4, Parts 2, Colours 7, Size and Step 3) and the question Yes. Trapped and
logged: the menu (its state from the line DS:3191 + 0x2E * state), the window tpov_0108:00cb, the icon build
tpov_006e:07ff, the preview tpov_0075:3a62, the question tpov_0108:2254, the recolour's map (root:3051's argument);
graphics (root:3b54, :14f4, :4b44, :9cac, tpov_013e:0182 / :0101, tpov_0108:167d) are stubbed. Out: the log and the
icon bytes after.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import REC, PodEmu  # noqa: E402

ICON = 'tpov_0075:3d36'
EXITS = {1: 4, 2: 2, 3: 7, 4: 3, 5: 3}
WORDS = {1: 5, 2: 3, 3: 8, 4: 4, 5: 4}


class Oracle:
    def __init__(self, gamedir):
        self.p = p = PodEmu(gamedir)
        self.e = e = p.e
        log = lambda *a: p.log.append(list(a))  # noqa: E731

        def simple(where, tag=None, row=None, ax=None):
            n = p.retf_size(where)
            p.trap(where, lambda e: ((log(tag, *(row(e) if row else [])) if tag else None),
                                     e.pop_ret(n, ax(e) if callable(ax) else ax)))

        for where in ('tpov_013e:0182', 'root:3b54', 'root:14f4', 'root:4b44', 'root:9cac', 'tpov_013e:0101',
                      'tpov_0108:167d'):
            simple(where)
        simple('tpov_0108:00cb', 'window', row=lambda e: [e.arg(0) & 0xFF])
        simple('tpov_006e:07ff', 'build', row=lambda e: [e.arg(0) & 0xFF])
        simple('tpov_0075:3a62', 'preview', row=lambda e: [e.arg(4) & 0xFF, e.arg(2) & 0xFF])
        n = p.retf_size('root:3051')
        p.trap('root:3051', lambda e: (log('map', list(e.rb(e.arg(10) * 16 + e.arg(8), 16))), e.pop_ret(n)))
        self.n_menu = p.retf_size('tpov_0108:1009')
        p.trap('tpov_0108:1009', self._menu)
        n = p.retf_size('tpov_0108:2254')
        p.trap('tpov_0108:2254', lambda e: self._ask(e, n))

    def _menu(self, e):
        state = (e.arg(4) - 0x3191) // 0x2E
        k = self.used
        self.used += 1
        if k < len(self.case['answers']):
            a, ext = self.case['answers'][k]
            if not ext:  # the menu answers one of its words
                a %= WORDS.get(state, 5)
        else:
            a, ext = EXITS.get(state, 4), 0
        if self.used > 400:
            raise RuntimeError('menu loop')
        self.p.log.append(['menu', state])
        e.set_dsb(0xAAE6, ext)
        e.pop_ret(self.n_menu, a)

    def _ask(self, e, n):
        k = self.asked
        self.asked += 1
        self.p.log.append(['ask', e.arg(2)])
        a = self.case['ok'][k] if k < len(self.case['ok']) else 1
        e.pop_ret(n, e.dsb(0x5362) if a else e.dsb(0x5363))

    def run(self, case):
        e, p = self.e, self.p
        self.case = case
        self.used = self.asked = 0
        p.log = []
        e.reset_heap()
        rec = bytearray(REC)
        rec[0x19A:0x1A4] = bytes.fromhex(case['icon'])
        rp = p.record(bytes(rec))
        out = dict(case)
        try:
            e.call(p.ovr(ICON), limit=20_000_000)
        except Exception as ex:  # noqa: BLE001
            out['out'] = {'error': str(ex).split(' at ')[0], 'log': p.log}
            return out
        out['out'] = {'log': p.log, 'icon': e.rb(rp[0] * 16 + 0x19A, 10).hex()}
        return out


def case(rng):
    icon = bytes([rng.randrange(14), rng.randrange(32), 0, rng.choice([1, 2])] + [rng.randrange(256) for _ in range(6)])
    answers = []
    for _ in range(rng.randrange(2, 40)):
        x = rng.random()
        if x < 0.8:
            answers.append([rng.choice([0, 0, 1, 1, 2, 3, 4, 5, 6, 7, 2, 3]), 0])
        elif x < 0.9:
            answers.append([rng.choice([0x1B, 0x48, 0]), 1])
        else:
            answers.append([rng.choice([8, 9, 4, 0x41]), 0])
    return {'icon': icon.hex(), 'answers': answers, 'ok': [rng.choice([1, 1, 0]) for _ in range(3)]}


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 600
    o = Oracle(gamedir)
    rng = random.Random(17646)
    res = [o.run(case(rng)) for _ in range(n)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': [ICON],
               'ds6ddd': list(o.e.rb(o.e.ds(0x6DDD), 8)), 'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
