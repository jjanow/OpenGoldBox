#!/usr/bin/env python3
"""Pools of Darkness v1.10: one pass of the party menu tpov_0075:011f (GAME.OVR 0x141FF) run by the program itself
(pod_party_emu.py, unicorn) on made-up states, for GoldBox.Core's PodStartMenuTests (docs/re/pod-start-menu.md
section 1).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_menu_oracle.py GAMEDIR [N] > menu.json

Per case: the 13 enabled bytes before (random: the routine never writes Create, Add and Exit), the current character
(nil, a party member or a record outside the party) and the party (0..4 records; only the name and the NPC byte 0x147
matter), DS:880C / 880D / 880E / 8811 / AAD5 / 94D5 / C594, the global bytes 0x23 / 0x2F, the pick (a position in the
listed entries, or -1: a node holding a name no command has), the answers of the gate tpov_00aa:3594, the class
change tpov_0102:0e0c, the effect test tpov_00ec:27c1 and the questions tpov_0108:2254, and whether Drop / Remove
leave no current character and no party. Real: the list fill (the run-time library's string copy and compare).
Trapped and logged (each with its arguments): the list build tpov_0108:22b0 (nodes made here) and free :2363, the
window :00cb, the list :1d45 (the names in the list and the kept position [bp-0x20] it gets, written back from the
case; the second call ends the case), every command routine and every
routine the menu calls. Output per case: the log and DS after (the enabled bytes, 94D5, C5C3, 880C, 880D, C594, the
global byte 0x2F).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import REC, PodEmu  # noqa: E402

MENU = 'tpov_0075:011f'
NAMES, ENABLED, STRIDE = 0x11B9, 0x11E2, 0x2A
CUR, PARTY, GLOBALS = 0x9CEE, 0x9CF2, 0x87F8
CELLS = [0x880C, 0x880D, 0x880E, 0x8811, 0xAAD5, 0x94D5, 0xC594, 0xC5C3]


class Stop(Exception):
    pass


class Oracle:
    def __init__(self, gamedir):
        self.p = p = PodEmu(gamedir)
        self.e = e = p.e
        self.names = [p.e.rb(e.ds(NAMES + STRIDE * k) + 1, e.dsb(NAMES + STRIDE * k)).decode('latin-1')
                      for k in range(13)]
        log = lambda *a: p.log.append(list(a))  # noqa: E731

        def simple(where, tag, ax=None, args=()):
            n = p.retf_size(where)
            p.trap(where, lambda e: (log(tag, *[e.arg(k) & 0xFF for k in args]),
                                     e.pop_ret(n, ax(e) if callable(ax) else ax)))

        for where, tag in [('tpov_0075:06df', 'create'), ('tpov_0075:2668', 'modify'), ('tpov_0075:4638', 'train'),
                           ('tpov_0075:34c0', 'add'), ('tpov_0075:4e86', 'input'), ('tpov_00aa:0c9d', 'view'),
                           ('root:1557', 'start1557'), ('root:153b', 'start153b'), ('tpov_00ec:07c0', 'redraw'),
                           ('tpov_00ec:301c', 'position'), ('tpov_0108:167d', 'p167d'), ('tpov_0079:08a7', 'newgame'),
                           ('root:14f4', 'frame')]:
            simple(where, tag)
        simple('tpov_0108:00cb', 'window', args=(0,))
        simple('tpov_006e:203e', 'load', args=(0,))
        simple('tpov_006e:2989', 'save', args=(2, 0))
        simple('tpov_006e:0ad8', 'writeout')
        simple('tpov_00e2:0104', 'unaffect', args=(4,))
        simple('tpov_00e2:13e5', 'affect', args=(6, 4, 2, 0))
        simple('tpov_0108:2363', 'free')
        simple('tpov_00aa:3594', 'gate', ax=lambda e: self.case['gate'])
        simple('tpov_0102:0e0c', 'classchange', ax=lambda e: self.case['class'])
        simple('tpov_00ec:27c1', 'has', ax=lambda e: self.case['has'][(e.arg(4) & 0xFF) == 0x69], args=(4,))
        n_ask = p.retf_size('tpov_0108:2254')
        p.trap('tpov_0108:2254', self._ask(n_ask))
        p.trap('tpov_0075:23ca', self._leave('drop', p.retf_size('tpov_0075:23ca')))
        n3770 = p.retf_size('tpov_0075:3770')
        p.trap('tpov_0075:3770', lambda e: (log('remove', e.arg(0) & 0xFF, e.arg(2) & 0xFF),
                                            self._clear(), e.pop_ret(n3770)))
        n22b0 = p.retf_size('tpov_0108:22b0')
        p.trap('tpov_0108:22b0', lambda e: self._build(e, n22b0))
        p.trap('tpov_0108:1d45', self._list)
        p.trap('root:6700', lambda e: (log('quit', e.arg(0) & 0xFF), self._stop()))

    def _stop(self):
        self.stopped = True
        self.e.uc.emu_stop()

    def _clear(self):
        if self.case['clears']:
            self.e.set_dsptr(CUR, (0, 0))
            self.e.set_dsptr(PARTY, (0, 0))

    def _leave(self, tag, n):
        def f(e):
            self.p.log.append([tag])
            self._clear()
            e.pop_ret(n)
        return f

    def _ask(self, n):
        def f(e):
            k = self.asked
            self.asked += 1
            self.p.log.append(['ask', e.arg(2), e.arg(0) & 0xFF])
            a = self.case['answers'][k] if k < len(self.case['answers']) else 0
            e.pop_ret(n, e.dsb(0x5362) if a == 1 else e.dsb(0x5363) if a == 0 else 0x20)
        return f

    def _build(self, e, n):
        count = e.arg(4) & 0xFFFF
        if count & 0x8000:
            count -= 0x10000
        self.p.log.append(['build', count])
        head = (0, 0)
        for _ in range(max(count, 0)):
            node = e.alloc(0x2E)
            e.wb(node[0] * 16 + 0x2A, struct.pack('<HH', head[1], head[0]))
            head = node
        e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', head[1], head[0]))
        self.nodes = head
        e.pop_ret(n)

    def _list(self, e):
        if self.listed is not None:
            self.p.log.append(['list2', struct.unpack('<H', e.rb(e.arg(6) * 16 + e.arg(4), 2))[0]])
            self._stop()
            return
        lo, ls = e.arg(16), e.arg(18)
        names = []
        while (lo, ls) != (0, 0):
            lin = ls * 16 + lo
            names.append(e.rb(lin + 1, e.rb(lin)[0]).decode('latin-1'))
            lo, ls = struct.unpack('<HH', e.rb(lin + 0x2A, 4))
        self.listed = names
        pos = struct.unpack('<H', e.rb(e.arg(6) * 16 + e.arg(4), 2))[0]  # [bp-0x20], the kept position
        self.p.log.append(['list', names, e.arg(20), e.arg(22), e.arg(24), e.arg(26), pos])
        e.wb(e.arg(6) * 16 + e.arg(4), struct.pack('<H', self.case['position']))
        pick = self.case['pick']
        lo, ls = e.arg(16), e.arg(18)
        if pick < 0 or pick >= len(names):
            junk = e.alloc(0x2E)
            e.wb(junk[0] * 16, b'\x03Zzz')
            ls, lo = junk
        else:
            for _ in range(pick):
                lo, ls = struct.unpack('<HH', e.rb(ls * 16 + lo + 0x2A, 4))
        e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', lo, ls))
        e.pop_ret(self.n1d45, 0)

    def record(self, name, npc):
        rp = self.e.alloc(REC)
        self.e.wb(rp[0] * 16, bytes([len(name)]) + name.encode())
        self.e.wb(rp[0] * 16 + 0x147, [npc])
        return rp

    def run(self, case):
        e, p = self.e, self.p
        self.n1d45 = p.retf_size('tpov_0108:1d45')
        self.case = case
        self.asked = 0
        self.listed = None
        self.stopped = False
        p.log = []
        e.reset_heap()
        for k in range(13):
            e.set_dsb(ENABLED + STRIDE * k, case['enabled'][k])
        recs = [self.record(n, npc) for n, npc in case['party']]
        for i, rp in enumerate(recs):
            nxt = recs[i + 1] if i + 1 < len(recs) else (0, 0)
            e.wb(rp[0] * 16 + 0x1E3, struct.pack('<HH', nxt[1], nxt[0]))
        e.set_dsptr(PARTY, recs[0] if recs else (0, 0))
        cur = case['current']
        if cur is None:
            e.set_dsptr(CUR, (0, 0))
        elif cur >= 0:
            e.set_dsptr(CUR, recs[cur])
        else:
            e.set_dsptr(CUR, self.record('OUTSIDER', case['outsider_npc']))
        for at, v in zip(CELLS, case['cells']):
            e.set_dsb(at, v)
        gs, go = e.dsptr(GLOBALS)
        g = gs * 16 + go
        e.wb(g + 0x23, [case['g23']])
        e.wb(g + 0x2F, [case['g2f']])
        out = dict(case)
        try:
            e.call(p.ovr(MENU), limit=5_000_000)
            ended = 'returned'
        except Exception as ex:  # noqa: BLE001
            if not self.stopped:
                out['out'] = {'error': str(ex).split(' at ')[0], 'log': p.log}
                return out
            ended = 'stopped'
        out['out'] = {'log': p.log, 'ended': ended,
                      'enabled': [e.dsb(ENABLED + STRIDE * k) for k in range(13)],
                      'cells': [e.dsb(at) for at in CELLS], 'g2f': e.rb(g + 0x2F)[0]}
        return out


def case(rng):
    nparty = rng.choice([0, 0, 1, 2, 3, 4])
    party = [(rng.choice(['ANNA', 'BO', 'CY', 'DEE', 'ED']) + str(i), rng.choice([0, 0, 0, 0x80, 0x7F, 0xFF]))
             for i in range(nparty)]
    cur = rng.choice([None, -1] + list(range(nparty)) * 3) if nparty else rng.choice([None, None, -1])
    return {'enabled': [rng.choice([0, 1, 1, 1]) for _ in range(13)], 'party': party, 'current': cur,
            'outsider_npc': rng.choice([0, 0x80]),
            'cells': [rng.choice([0, 0, 1, 3, 3, 4, 2, rng.randrange(256)]),  # 880C
                      rng.choice([0, 1, 3, 3, 4, 2, rng.randrange(256)]),     # 880D
                      rng.choice([0, 0, 1]), rng.choice([0, 1]), rng.choice([0, 9, 9, rng.randrange(256)]),
                      rng.choice([0, 1]), rng.choice([0, 1]), rng.choice([0, 1])],
            'g23': rng.choice([0, 1, 1, 2]), 'g2f': rng.choice([0, 0, 1, 0xFF, rng.randrange(256)]),
            'pick': rng.choice([-1] + list(range(13)) * 2), 'position': rng.randrange(12),
            'gate': rng.choice([1, 1, 1, 0]),
            'class': rng.choice([0x11, 3, 4, 0, 1, 2, 5, 6, rng.randrange(256)]),
            'has': [rng.choice([0, 1]), rng.choice([0, 1])],
            'answers': [rng.choice([1, 1, 0, 2]) for _ in range(2)], 'clears': rng.choice([0, 1])}


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 800
    o = Oracle(gamedir)
    rng = random.Random(17611)
    res = [o.run(case(rng)) for _ in range(n)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': [MENU], 'names': o.names,
               'yes': o.e.dsb(0x5362), 'no': o.e.dsb(0x5363), 'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
