#!/usr/bin/env python3
"""Pools of Darkness v1.10: Add tpov_0075:34c0 (GAME.OVR 0x175A0) and Drop tpov_0075:23ca (GAME.OVR 0x164AA), with
the party list removal tpov_0075:3770 and the join tpov_006e:1ea6 run for real, by the program itself
(pod_party_emu.py, unicorn) on made-up parties, for GoldBox.Core's PodAddTests (docs/re/pod-start-menu.md
sections 1.1-1.3).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_add_oracle.py GAMEDIR [N] > add.json

Add cases: a party of 0..8 records (name, NPC byte 0x147, ranger level 0x155) chained from DS:9CF2, the party size
global byte 0x1F, DS:AE83, the source menu's answer, the files (display name, NPC byte, ranger level), and the picks
(answer 0 / 1 / extended Escape, position). Trapped: the window root:1637, tpov_0108:00cb, the menus :1009 and :1d45,
the list tpov_006e:033c (the nodes made here), :167d, GetMem root:848f, the load tpov_006e:10ba (the record from the
case), the icon tpov_006e:07ff, the message tpov_00ec:1aac, FreeMem root:84a4, :2363, the class recalculation
tpov_0102:02f5. Drop cases: a party, the current member, the gate, two answers, the in-play byte 0x1EE. Trapped:
the gate tpov_00aa:3594, the question tpov_0108:2254, the message tpov_00ec:1aac, the erase tpov_006e:09f2, the
record free tpov_0075:0015, the icon release tpov_013e:0101, the party redraw tpov_00ec:07c0.
Out: the log, the party's names in order, the current member's name, the global byte 0x1F, DS:AE83, the display names.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import REC, PodEmu  # noqa: E402

ADD, DROP = 'tpov_0075:34c0', 'tpov_0075:23ca'
CUR, PARTY, GLOBALS, AE83, AAE6 = 0x9CEE, 0x9CF2, 0x87F8, 0xAE83, 0xAAE6


class Oracle:
    def __init__(self, gamedir):
        self.p = p = PodEmu(gamedir)
        self.e = e = p.e
        log = lambda *a: p.log.append(list(a))  # noqa: E731

        def simple(where, tag, ax=None, row=None):
            n = p.retf_size(where)
            p.trap(where, lambda e: (log(tag, *(row(e) if row else [])), e.pop_ret(n, ax(e) if callable(ax) else ax)))

        simple('root:1637', 'clear', row=lambda e: [e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        simple('tpov_0108:00cb', 'window', row=lambda e: [e.arg(0) & 0xFF])
        simple('tpov_0108:167d', 'picked')
        simple('tpov_0108:2363', 'free')
        simple('tpov_006e:07ff', 'icon', row=lambda e: [e.arg(0) & 0xFF])
        simple('tpov_0102:02f5', 'recalc')
        texts = {}
        for off, tag in [(0x238F, 'dumped'), (0x239A, 'farewell'), (0x23AE, 'relief'), (0x34A6, 'rangers')]:
            lin = p.linear('tpov_0075:%04x' % off)
            texts[e.rb(lin + 1, e.rb(lin)[0]).decode('latin-1')] = tag
        simple('tpov_00ec:1aac', 'say', row=lambda e: [next((t for k, t in texts.items() if p.pstr(0).endswith(k)), '?')])
        simple('tpov_00aa:3594', 'gate', ax=lambda e: self.case['gate'])
        simple('tpov_006e:09f2', 'erase', row=lambda e: [self.name_at(e.arg(2), e.arg(0))])
        simple('tpov_013e:0101', 'iconfree', row=lambda e: [e.arg(0) & 0xFF])
        simple('tpov_00ec:07c0', 'redraw')
        simple('tpov_0075:0015', 'freerec')
        n = p.retf_size('root:84a4')
        p.trap('root:84a4', lambda e: (log('freemem', self.name_at(e.arg(4), e.arg(2))), e.pop_ret(n)))
        p.trap('root:848f', lambda e: (setattr(self, 'mem', e.alloc(e.uc.reg_read(UC_AX))),
                                       e.uc.reg_write(UC_DX, self.mem[0]), e.pop_ret(0, 0)))
        n = p.retf_size('tpov_0108:1009')
        p.trap('tpov_0108:1009', lambda e: (log('source'), e.set_dsb(AAE6, self.case['source'][1]),
                                            e.pop_ret(n, self.case['source'][0])))
        n = p.retf_size('tpov_006e:033c')
        p.trap('tpov_006e:033c', lambda e: self._lists(e, n))
        self.n1d45 = p.retf_size('tpov_0108:1d45')
        p.trap('tpov_0108:1d45', self._pick)
        n = p.retf_size('tpov_006e:10ba')
        p.trap('tpov_006e:10ba', lambda e: self._load(e, n))
        n = p.retf_size('tpov_0108:2254')
        p.trap('tpov_0108:2254', lambda e: self._ask(e, n))

    def name_at(self, seg, off):
        lin = seg * 16 + off
        return self.e.rb(lin + 1, self.e.rb(lin)[0]).decode('latin-1')

    def _ask(self, e, n):
        k = self.asked
        self.asked += 1
        self.p.log.append(['ask'])
        a = self.case['answers'][k] if k < len(self.case['answers']) else 0
        e.pop_ret(n, e.dsb(0x5362) if a else e.dsb(0x5363))

    def _chain(self, items, size):
        head = (0, 0)
        nodes = []
        for s in reversed(items):
            node = self.e.alloc(size)
            self.e.wb(node[0] * 16, bytes([len(s)]) + s.encode('latin-1'))
            self.e.wb(node[0] * 16 + 0x2A, struct.pack('<HH', head[1], head[0]))
            head = node
            nodes.insert(0, node)
        return head, nodes

    def _lists(self, e, n):
        self.p.log.append(['list', e.dsb(AE83)])
        files = self.case['files']
        if files:
            dh, self.disp = self._chain([f[0] for f in files], 0x2E)
            fh, _ = self._chain(['F%d' % i for i in range(len(files))], 0x2E)
        else:
            dh = fh = (0, 0)
            self.disp = []
        e.wb(e.arg(6) * 16 + e.arg(4), struct.pack('<HH', dh[1], dh[0]))
        e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', fh[1], fh[0]))
        e.pop_ret(n)

    def _pick(self, e):
        k = self.picks_used
        self.picks_used += 1
        if k >= len(self.case['picks']):
            ans, ext, idx = 1, 0, 0
        else:
            ans, ext, idx = self.case['picks'][k]
        self.p.log.append(['pick', [self.name_at(*s) for s in self.disp]])
        e.set_dsb(AAE6, ext)
        e.wb(e.arg(6) * 16 + e.arg(4), struct.pack('<H', idx))
        node = self.disp[idx]
        e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', node[1], node[0]))
        e.pop_ret(self.n1d45, ans)

    def _load(self, e, n):
        fname = self.name_at(e.arg(10), e.arg(8))
        i = int(fname[1:])
        name, npc, ranger = self.case['files'][i]
        rec = (e.arg(6), e.arg(4))
        lin = rec[0] * 16 + rec[1]
        self.p.log.append(['load', fname, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.wb(lin, bytes(REC))
        e.wb(lin, bytes([len(name.strip())]) + name.strip().encode())
        e.wb(lin + 0x147, [npc])
        e.wb(lin + 0x155, [ranger])
        e.wb(lin + 0x19C, [0xFF])
        e.pop_ret(n)

    def party(self):
        e = self.e
        names = []
        s, o = e.dsptr(PARTY)
        while (s, o) != (0, 0):
            names.append(self.name_at(s, o))
            o, s = struct.unpack('<HH', e.rb(s * 16 + o + 0x1E3, 4))
        return names

    def run(self, case):
        e, p = self.e, self.p
        self.case = case
        self.asked = self.picks_used = 0
        self.disp = []
        p.log = []
        e.reset_heap()
        recs = []
        for name, npc, ranger, slot in case['party']:
            rp = e.alloc(REC)
            e.wb(rp[0] * 16, bytes([len(name)]) + name.encode())
            e.wb(rp[0] * 16 + 0x147, [npc])
            e.wb(rp[0] * 16 + 0x155, [ranger])
            e.wb(rp[0] * 16 + 0x19C, [slot])
            e.wb(rp[0] * 16 + 0x1EE, [case.get('inplay', 1)])
            recs.append(rp)
        for i, rp in enumerate(recs):
            nxt = recs[i + 1] if i + 1 < len(recs) else (0, 0)
            e.wb(rp[0] * 16 + 0x1E3, struct.pack('<HH', nxt[1], nxt[0]))
        e.set_dsptr(PARTY, recs[0] if recs else (0, 0))
        cur = case.get('current')
        e.set_dsptr(CUR, recs[cur] if cur is not None and recs else (0, 0))
        gs, go = e.dsptr(GLOBALS)
        g = gs * 16 + go
        e.wb(g + 0x1F, [case['size']])
        e.set_dsb(AE83, case['ae83'])
        e.set_dsb(AAE6, 0)
        out = dict(case)
        try:
            e.call(p.ovr(case['routine']), limit=5_000_000)
        except Exception as ex:  # noqa: BLE001
            out['out'] = {'error': str(ex).split(' at ')[0], 'log': p.log}
            return out
        cs, co = e.dsptr(CUR)
        out['out'] = {'log': p.log, 'party': self.party(), 'current': self.name_at(cs, co) if (cs, co) != (0, 0) else None,
                      'size': e.rb(g + 0x1F)[0], 'ae83': e.dsb(AE83),
                      'display': [self.name_at(*s) for s in self.disp]}
        return out


NAMES = ['ANNA', 'BO', 'CY', 'DEE', 'ED', 'FAY', 'GUS', 'HAL', 'IVY', 'JO']


def add_case(rng):
    n = rng.choice([0, 1, 2, 3, 4, 5, 6, 7, 8, 6, 5])
    names = rng.sample(NAMES, n)
    party = [(nm, rng.choice([0, 0, 0, 0x80, 0x7F]), rng.choice([0, 0, 0, 3]), i) for i, nm in enumerate(names)]
    nfiles = rng.choice([0, 1, 3, 5, 8])
    files = [(rng.choice(NAMES + ['KIM', 'LEE', 'MO']).ljust(15), rng.choice([0, 0, 0, 0x80]), rng.choice([0, 0, 2]))
             for _ in range(nfiles)]
    picks = []
    for _ in range(rng.randrange(1, 9)):
        ans = rng.choice([0, 0, 0, 0, 1, 0x1B])
        ext = 1 if ans == 0x1B else rng.choice([0, 0, 0, 1])
        picks.append([ans, ext, rng.randrange(max(nfiles, 1))])
    src = rng.choice([[0, 0], [0, 0], [1, 0], [2, 0], [0x1B, 1], [0x1B, 0], [5, 0]])
    return {'routine': ADD, 'party': party, 'size': rng.choice([n, n, n, rng.randrange(10)]), 'ae83': rng.choice([0, 1]),
            'source': src, 'files': files, 'picks': picks}


def drop_case(rng):
    n = rng.choice([0, 1, 2, 3, 5])
    names = rng.sample(NAMES, n)
    party = [(nm, 0, 0, i) for i, nm in enumerate(names)]
    return {'routine': DROP, 'party': party, 'current': rng.randrange(n) if n and rng.random() < 0.9 else None,
            'size': rng.choice([n, rng.randrange(10)]), 'ae83': 0, 'gate': rng.choice([1, 1, 1, 0]),
            'answers': [rng.choice([1, 1, 0]), rng.choice([1, 1, 0])], 'inplay': rng.choice([0, 1, 1])}


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 600
    o = Oracle(gamedir)
    rng = random.Random(17633)
    cases = [add_case(rng) if i % 3 else drop_case(rng) for i in range(n)]
    res = [o.run(c) for c in cases]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': [ADD, DROP], 'cases': res}, sys.stdout,
              separators=(',', ':'))


if __name__ == '__main__':
    from unicorn.x86_const import UC_X86_REG_AX as UC_AX, UC_X86_REG_DX as UC_DX  # noqa: E402
    main()
