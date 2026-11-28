#!/usr/bin/env python3
"""The camp menu (GAME.OVR 0x196A0) run by the program itself (por_emu.py, unicorn) on scripted keys, for
GoldBox.Client's CampMenuProgramTests (docs/re/camp.md "The camp menu").

Usage: python3 -I por_campmenu_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

The set-up is por_partymenu_oracle.py's (a generated party as DS:5D96 / DS:5D92, the menu read 0x2CC8C answered from
the script and logging nothing but the key, the yes/no 0x2D9A0 answered from the script, the quit 0899:0000 stopping
the run, View 0x21AED and the game save 0x1FD3E trapped and logged). Also trapped and logged: Magic 0x18C22, Rest
0x17FAB and Alter 0x1948A (their interrupted flag left 0), the redraws START 0x3379 / 0x34AB / 0x2383. The pending
reset 0x17A45 and the member step 0x23819 run as they are. Each case logs the entries run, the state at each menu
read, DS:49F3 / DS:6DD8 / the remembered target DS:6DB5 at the end. Out: tests/fixtures-private.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import por_partymenu_oracle as pm  # noqa: E402

CAMP = 0x196A0
MAGIC, REST, ALTER = 0x18C22, 0x17FAB, 0x1948A
VIEW = 0x21AED
CAST, MEMORIZE, SCRIBE, DISPLAY = 0x17CD2, 0x1813B, 0x1838C, 0x187ED
ORDER, DROP, SPEED, ICON = 0x18FB1, 0x19116, 0x192C8, 0x1D1AC
REDRAWS = [(0xBA, 0x27D9), (0xBA, 0x290B), (0xBA, 0x17E3), (0x3F1, 0x137)]


class CampMenuOracle(pm.PartyMenuOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e

        def sub(name, nbytes):
            def f(em):
                self.log.append({'call': name, 'state': self.state()})
                em.pop_ret(nbytes)
            return f

        self.make_sub = sub
        self.subs = {}
        for name, off in (('magic', MAGIC), ('rest', REST), ('alter', ALTER), ('cast', CAST), ('memorize', MEMORIZE),
                          ('scribe', SCRIBE), ('display', DISPLAY), ('order', ORDER), ('drop', DROP), ('speed', SPEED),
                          ('icon', ICON)):
            self.subs[off] = sub(name, pm.retf_o(self, off))
            e.trap_ovr(off, self.subs[off])
        def member_message(em):
            self.log.append({'message': True, 'state': self.state()})
            em.pop_ret(self.r_member)

        self.r_member = self.retf(0xBA, 0x16EC)
        e.trap_start(0xBA, 0x16EC, member_message)
        e.trap_start(0x709, 0x626, Emu.ret(self.retf(0x709, 0x626)))
        for d in REDRAWS:
            e.trap_start(*d, Emu.ret(self.retf(*d)))
        # the loop's key set CS:0x1E3B of the camp unit (a Pascal set of 32 bytes)
        lin = e.unit_linear(CAMP)[1] * 16 + 0x1E3B
        bits = e.rb(lin, 32)
        self.loop_set = [c for c in range(256) if bits[c >> 3] >> (c & 7) & 1]

    def view_setup(self):
        e = self.e
        e.traps.pop(e.unit_linear(VIEW)[0], None)
        for name, off in (('items', 0x21F32), ('trade', 0x23190), ('dropMoney', 0x234E1)):
            e.trap_ovr(off, self.make_sub(name, pm.retf_o(self, off)))
        r = pm.retf_o(self, 0x239D6)

        def spells(em):
            self.log.append({'call': 'spells'})
            em.pop_ret(r, 0)
        e.trap_ovr(0x239D6, spells)
        for off in (0x21547, 0x3083F, 0x3081D):
            e.trap_ovr(off, Emu.ret(pm.retf_o(self, off)))
        r_page = pm.retf_o(self, 0x21084)

        def page(em):
            # the page 0x21084 (drawing only) first sets DS:4716 := DS:5D92, the record the View loop reads
            em.wb(em.ds(0x4716), em.rb(em.ds(0x5D92), 4))
            self.log.append({'page': True})
            em.pop_ret(r_page)
        e.trap_ovr(0x21084, page)

    def state(self):
        st = super().state()
        st['pics'] = self.e.dsb(0x49F5)
        st['msgs'] = self.e.dsb(0x49F6)
        st['speed'] = self.e.dsb(0x49E2)
        return st

    def submenu_case(self, rnd, kind, root, letters):
        e = self.e
        self.fresh(rnd)
        n = rnd.choice([1, 2, 3, 4, 6])
        recs = self.build_party(rnd, n, rnd.randrange(n))
        e.set_dsb(0x49F5, rnd.choice([0, 1]))
        e.set_dsb(0x49F6, rnd.choice([0, 1]))
        keys = []
        for _ in range(rnd.randint(1, 9)):
            if rnd.random() < 0.8:
                keys.append((ord(rnd.choice(letters)), 0))
            else:
                keys.append((rnd.choice([0x47, 0x4F, 0x48, 0x50] if kind == 'speed' else [0x47, 0x4F]), 1))
        self.script = list(keys)
        self.answers = []
        self.e.traps[self.e.unit_linear(root)[0]] = lambda em: None
        e.set_dsb(0x49E2, rnd.choice([0, 1, 2, 3, 4, 5, 6, 9, 10]))
        self.answers = [rnd.choice([0, 1, 1]) for _ in range(10)]
        answers = list(self.answers)
        flag = e.alloc(2)
        e.call(root, list(flag) if root == MAGIC else [])
        self.e.traps[self.e.unit_linear(root)[0]] = self.subs[root]
        if not any('end' in x or 'quit' in x for x in self.log):
            self.log.append({'returned': True, 'state': self.state()})
        return {'kind': kind, 'members': recs, 'keys': keys, 'answers': answers, 'log': self.log, 'end': self.state()}

    def view_case(self, rnd):
        """0x21AED (View) on a generated character: items, memorised bytes, coins, NPC / in-play / status made up; its
        entries Items 0x21F32, Spells 0x239D6, Trade 0x23190, Drop 0x234E1 trapped and logged, the page 0x21084 and
        the money lines 0x21547 trapped, the fight's 0x2C1DB / 0x2C1B9 pair (DS:49F3 = 5) trapped."""
        e = self.e
        self.fresh(rnd)
        rec = self.record(rnd)
        for i in range(21):
            rec[0x17 + i] = rnd.choice([0] * 12 + [3, 0x83])
        for kk in range(7):
            struct.pack_into('<H', rec, 0x88 + 2 * kk, rnd.choice([0] * 5 + [1, 300]))
        rec[0x84] = rnd.choice([0, 0x80, 0x81])
        rec[0x10C] = rnd.choice([0, 1, 4])
        items = [self.item(rnd, j) for j in range(rnd.choice([0, 0, 1, 3]))]
        p, _ = self.place(rec, items)
        self.members = [p]
        e.wb(self.lin(p) + 0x104, bytes(4))
        e.set_dsptr(0x5D96, p)
        e.set_dsptr(0x5D92, p)
        ctx = rnd.choice([0, 1, 2, 3, 4, 5, 6])
        e.set_dsb(0x49F3, ctx)
        keys = [(ord(rnd.choice('ISTDEXIST')), 0) for _ in range(rnd.randint(1, 6))]
        self.script = list(keys)
        self.answers = []
        flag = e.alloc(2)
        e.call(VIEW, list(flag))
        if not any('end' in x for x in self.log):
            self.log.append({'returned': True})
        return {'kind': 'view', 'record': bytes(rec).hex(), 'items': len(items), 'context': ctx, 'keys': keys,
                'log': self.log}

    def camp_case(self, rnd):
        e = self.e
        self.fresh(rnd)
        n = rnd.choice([1, 2, 3, 4, 6])
        cur = rnd.randrange(n)
        recs = self.build_party(rnd, n, cur)
        before = rnd.choice([0, 1, 2, 3, 4])
        e.set_dsb(0x49F3, before)
        e.set_dsb(0x6DD8, rnd.choice([0, 1]))
        target = self.members[rnd.randrange(n)]
        e.set_dsptr(0x6DB5, target)
        keys = []
        for _ in range(rnd.randint(1, 9)):
            r = rnd.random()
            if r < 0.75:
                keys.append((rnd.choice([ord(c) for c in 'SVMRAEXQSVMRA'] + [0x20, 13, 0]), 0))
            else:
                keys.append((rnd.choice([0x47, 0x4F]), 1))
        self.script = list(keys)
        self.answers = [rnd.choice([0, 1, 1]) for _ in range(40)]
        answers = list(self.answers)
        flag = e.alloc(2)
        e.call(CAMP, list(flag))
        if not any('end' in x or 'quit' in x for x in self.log):
            self.log.append({'returned': True, 'state': self.state()})
        return {'kind': 'camp', 'members': recs, 'keys': keys, 'answers': answers, 'iface': before, 'log': self.log,
                'end': self.state(), 'ifaceAfter': e.dsb(0x49F3), 'target6DB5': list(e.dsptr(0x6DB5)),
                'flag': e.rb(self.lin(flag), 1)[0]}


def main(argv):
    if len(argv) != 3:
        print(__doc__, file=sys.stderr)
        return 2
    o = CampMenuOracle(argv[1])
    rnd = random.Random(64019)
    o.rnd = rnd
    cases = [o.camp_case(rnd) for _ in range(500)]
    cases += [o.submenu_case(rnd, 'magic', MAGIC, 'CMSDREXCMSDR') for _ in range(300)]
    cases += [o.submenu_case(rnd, 'alter', ALTER, 'ODSIPEXODSIPPMMPE') for _ in range(300)]
    # Alter's own entries run whole (their menus and yes/no scripted, the member message START 0x228C logged)
    cases += [o.submenu_case(rnd, 'order', ORDER, 'SPEXSPPS') for _ in range(200)]
    cases += [o.submenu_case(rnd, 'speed', SPEED, 'FSEFFSSX') for _ in range(200)]
    cases += [o.submenu_case(rnd, 'drop', DROP, 'E') for _ in range(200)]
    o.view_setup()
    cases += [o.view_case(rnd) for _ in range(400)]
    data = {'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/por_campmenu_oracle.py)',
            'loopSet': o.loop_set, 'cases': cases}
    with open(argv[2], 'w') as f:
        json.dump(data, f, indent=0)
    calls = {}
    for c in cases:
        for x in c['log'][:-1] if c['kind'] != 'camp' else c['log']:
            for t in ('call', 'quit', 'yesno', 'returned', 'end'):
                if t in x:
                    nm = x['call'] if t == 'call' else t
                    calls[nm] = calls.get(nm, 0) + 1
    print(len(cases), sorted(calls.items()), 'loop set', [chr(c) if 32 < c < 127 else c for c in o.loop_set][:40])
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
