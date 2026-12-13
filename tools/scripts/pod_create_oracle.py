#!/usr/bin/env python3
"""Pools of Darkness v1.10: Create, tpov_0075:06df (GAME.OVR 0x147BF), run by the program itself (pod_party_emu.py,
unicorn) from the first list to the saved record, for GoldBox.Core's PodCharacterCreationTests
(docs/re/pod-start-menu.md section 2).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_create_oracle.py GAMEDIR [N] > create.json

Inputs per case: the RandSeed, the picks in the race, gender, class and alignment lists (1-based, as the list window
tpov_0108:1d45 returns them; 0: Exit), the answers to "Reroll stats?" (Y while rerolling, then N), the names typed
(asked again while refused), the answer to "Save NAME?", and one of four made-up item template tables (ITEM0's 254 × 17 bytes,
as DS:9CFF points to it). Real: the list building tpov_0108:22b0 / :0000 / :2363, the dice tpov_00e2:1374 and
System's Random, the hit-point roll tpov_00aa:36ba, Train tpov_0075:4638 in creation mode with the can-train flag
tpov_00ec:38fa, the icon defaults tpov_0075:38c5, the magic-user's spells tpov_0075:21ee, the starting items
tpov_0075:5478, the strings and sets of the run-time library. Trapped and logged: the effect add tpov_00e2:13e5, the
class rules tpov_0102:0970 / :0738 / :0594 / :02f5, the page tpov_00aa:0041 and its parts :0791 / :063d, the ability
step tpov_00aa:0ae5, the item step tpov_00ec:0ebf, the list window, the window tpov_0108:00cb, the line root:4b44,
the questions tpov_0108:2254, the name input root:4f01, the icon editor tpov_0075:3d36, the free tpov_0075:0015 and
the save tpov_006e:0ad8 (where the record and its item list are taken). GetMem / FreeMem / New are served from the
emulator's heap. Output per case: the log, the record and items at the save, the RandSeed after. The header holds
DS:0000-8FFF (the tables the routines read): the fixture is private.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import REC, PodEmu  # noqa: E402

from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

CREATE = 'tpov_0075:06df'
GLOBAL, TEMPLATES, YES, NO, MOUSE = 0x87F8, 0x9CFF, 0x5362, 0x5363, 0xAAE6
DUMP_BASE, DUMP_LEN = 0x0000, 0x9000


class Oracle:
    def __init__(self, gamedir):
        self.p = p = PodEmu(gamedir)
        self.e = e = p.e
        p.trap('root:848f', self._getmem)
        p.stub('root:84a4')
        p.trap('root:6a7f', self._new)
        p.stub('tpov_00e2:13e5', lambda e: ['effect', e.arg(6) & 0xFF])
        for w, name in (('tpov_0102:0970', 'thief'), ('tpov_0102:0738', 'saves'), ('tpov_0102:0594', 'slots'),
                        ('tpov_0102:02f5', 'recalc'), ('tpov_00ec:0ebf', 'items')):
            p.stub(w, (lambda n: lambda e: [n])(name))
        p.stub('tpov_00aa:0041', lambda e: ['page'])
        p.stub('tpov_00aa:0791', lambda e: ['page 0791'])
        p.stub('tpov_00aa:063d', lambda e: ['page 063d'])
        p.stub('tpov_00aa:0ae5', lambda e: ['ability', e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        p.stub('tpov_0108:00cb', lambda e: ['window', e.arg(0) & 0xFF])
        p.stub('root:4b44', lambda e: ['line', e.arg(10) & 0xFF, e.arg(8) & 0xFF, e.arg(6) & 0xFF, e.arg(4) & 0xFF,
                                       p.pstr(0)])
        p.trap('tpov_0108:1d45', self._list)
        p.trap('tpov_0108:2254', self._question)
        p.trap('root:4f01', self._input)
        p.stub('tpov_0075:3d36', lambda e: ['icons'])
        p.stub('tpov_0075:0015', lambda e: ['free'])
        p.trap('tpov_006e:0ad8', self._save)
        self.n_list = p.retf_size('tpov_0108:1d45')
        self.n_question = p.retf_size('tpov_0108:2254')
        self.n_input = p.retf_size('root:4f01')
        self.n_save = p.retf_size('tpov_006e:0ad8')

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _new(self, e):
        seg, off = e.alloc(0x3F)
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(0, off)

    def _list(self, e):
        k = sum(1 for r in self.p.log if r[0] == 'list')
        pick = self.case['picks'][k] if k < len(self.case['picks']) else 0
        self.p.log.append(['list'])
        if pick:
            e.wb(e.arg(6) * 16 + e.arg(4), [pick & 0xFF, pick >> 8])
        e.pop_ret(self.n_list, 0 if pick else 1)

    def _question(self, e):
        k = sum(1 for r in self.p.log if r[0] == 'question')
        answers = self.case['answers']
        a = answers[k] if k < len(answers) else 'N'
        self.p.log.append(['question', self.p.pstr(2)])
        e.pop_ret(self.n_question, e.dsb(YES) if a == 'Y' else e.dsb(NO))

    def _input(self, e):
        k = sum(1 for r in self.p.log if r[0] == 'input')
        names = self.case['names']
        name = names[k] if k < len(names) else 'X'
        self.p.log.append(['input', self.p.pstr(6), e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        res = e.arg(self.n_input + 2) * 16 + e.arg(self.n_input)  # the result string above the arguments
        e.wb(res, bytes([len(name)]) + name.encode('latin-1'))
        e.pop_ret(self.n_input)

    def _save(self, e):
        seg, off = e.arg(6), e.arg(4)
        rec = e.rb(seg * 16 + off, REC)
        items = []
        o, s = int.from_bytes(rec[0x1A7:0x1A9], 'little'), int.from_bytes(rec[0x1A9:0x1AB], 'little')
        while (o or s) and len(items) < 20:
            it = e.rb(s * 16 + o, 0x3F)
            items.append(it.hex())
            o, s = int.from_bytes(it[0x2A:0x2C], 'little'), int.from_bytes(it[0x2C:0x2E], 'little')
        self.saved = {'record': rec.hex(), 'items': items}
        self.p.log.append(['save', self.p.pstr(0)])
        e.pop_ret(self.n_save)

    def run(self, case):
        e, p = self.e, self.p
        self.case = case
        self.saved = None
        p.log = []
        e.reset_heap()
        g = e.alloc(0x400)
        e.set_dsptr(GLOBAL, g)
        t = e.alloc(254 * 17)
        e.wb(t[0] * 16, bytes.fromhex(self.templates[case['templates']]))
        e.set_dsptr(TEMPLATES, t)
        e.set_dsb(YES, ord('Y'))
        e.set_dsb(NO, ord('N'))
        e.set_dsb(MOUSE, 0)
        e.set_dsb(0xAE87, 0)
        cur = e.alloc(REC)
        e.set_dsptr(0x9CEE, cur)
        p.set_seed(case['seed'])
        out = dict(case)
        try:
            e.call(p.ovr(CREATE), limit=50_000_000)
        except Exception as ex:  # noqa: BLE001
            out['out'] = {'error': str(ex).split(' at ')[0], 'log': p.log}
            return out
        out['out'] = {'log': p.log, 'saved': self.saved, 'seed': p.seed(),
                      'global2f': e.rb(g[0] * 16 + 0x2F)[0]}
        return out


def cases(o, n, seed):
    rng = random.Random(seed)
    ds = o.e.rb(o.e.ds(0), 0x9000)
    out = []
    for _ in range(n):
        race = rng.randrange(1, 7)
        classes = ds[0x6F57 + 14 * (race - 1)]
        cls = rng.randrange(1, classes + 1)
        code = ds[0x6F57 + 14 * (race - 1) + cls]
        aligns = ds[0x70F5 + 10 * code]
        picks = [race, rng.randrange(1, 3), cls, rng.randrange(1, max(1, aligns) + 1)]
        if rng.random() < 0.04:
            picks[rng.randrange(4)] = 0  # Exit at one of the lists
        answers = ['Y'] * rng.choice([0, 0, 1, 1, 2, 3]) + ['N', rng.choice('YYYN')]
        names = rng.choice([['BOB'], ['', 'ANNA'], ['1X', 'LONGNAME_IS_LONGER'], ['Z9']])
        out.append({'seed': rng.randrange(1 << 32), 'picks': picks, 'answers': answers, 'names': names,
                    'templates': rng.randrange(4)})
    return out


def template_sets(seed):
    rng = random.Random(seed)
    sets = []
    for _ in range(4):
        t = bytearray(rng.randrange(256) for _ in range(254 * 17))
        for i in range(254):
            if rng.random() < 0.15:
                t[i * 17] = 0xFF
        sets.append(t.hex())
    return sets


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 800
    o = Oracle(gamedir)
    o.templates = template_sets(17603)
    dump = o.e.rb(o.e.ds(DUMP_BASE), DUMP_LEN).hex()
    res = [o.run(c) for c in cases(o, n, 17602)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': [CREATE], 'templates': o.templates, 'ds_base': DUMP_BASE, 'ds': dump,
               'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
