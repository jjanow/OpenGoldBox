#!/usr/bin/env python3
"""Pools of Darkness v1.10: the spell list's menu tpov_00bb:0123(action, var index) run by the program itself under
unicorn, for GoldBox.Core's PodSpellMenuProgramTests (s185 lane B; docs/re/pod-spells.md section 4). Builds on
pod_spell_oracle.py's Oracle (the program loaded, its start-up run, the state restored per case).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_spell_menu_oracle.py GAMEDIR OUT.json [N]

Each case: the list DS:832E (0x2E-byte nodes, the label byte +0x29, the next pointer +0x2A; built here), the spell
ids DS:83BF + k and the scroll items DS:844C + 4k (random), DS:AE88, DS:AB3A, the index word and the action (0..7,
0xFF). Trapped and logged: the word table's reset tpov_0108:00cb(n), the list tpov_0108:1d45 (its prompt, words,
box, list pointer = DS:832E, exit flag, last word, the redraw and index it was handed; answered from the case's
script: [answer, picked node position (-1 nil, -2 left as it was), index after, redraw after]; once the script is
used up Escape 0x1B with nothing picked) and the release tpov_0108:2363. Out: AL, the index word, DS:AAE5, DS:AB3A /
AB3C, the log.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pod_spell_oracle as P  # noqa: E402

T0108 = 0x394E4 - 0x00CB  # GAME.OVR offset of unit tpov_0108
MENU = P.U_BB + 0x0123
LIST, SPELLS, ITEMS, AE88, AB3A, LIT = 0x832E, 0x83BF, 0x844C, 0xAE88, 0xAB3A, 0xAAE5


def far(p):
    return struct.pack('<HH', p[1], p[0]) if p else bytes(4)


class Menu(P.Oracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_ovr(T0108 + 0x00CB, self._init)
        e.trap_ovr(T0108 + 0x1D45, self._list)
        e.trap_ovr(T0108 + 0x2363, self._release)

    def pstr(self, seg, off):
        n = self.e.rb(seg * 16 + off)[0]
        return self.e.rb(seg * 16 + off + 1, n).decode('latin-1')

    def _init(self, em):
        self.log.append('00cb %d' % (em.arg(0) & 0xFF))
        em.pop_ret(2)

    def _release(self, em):
        self.log.append('2363')
        em.pop_ret(4)

    def _list(self, em):
        a = em.arg
        rs, ro = a(10), a(8)
        is_, io = a(6), a(4)
        ps, po = a(2), a(0)
        lst = (a(18), a(16))
        redraw = em.rb(rs * 16 + ro)[0]
        index = struct.unpack('<h', em.rb(is_ * 16 + io, 2))[0]
        self.log.append('1d45 %r %r %d %d %d %d %d %d %d %d %d' % (
            self.pstr(a(34), a(32)), self.pstr(a(30), a(28)), a(26) & 0xFF, a(24) & 0xFF, a(22) & 0xFF, a(20) & 0xFF,
            int(lst == self.e.dsptr(LIST)), a(14) & 0xFF, a(12) & 0xFF, redraw, index))
        ans = self.script.pop(0) if self.script else [0x1B, -1, index, redraw]
        key, pick, idx, rd = ans
        if pick != -2:
            em.wb(ps * 16 + po, far(self.nodes[pick] if 0 <= pick < len(self.nodes) else None))
        em.wb(is_ * 16 + io, struct.pack('<h', idx))
        em.wb(rs * 16 + ro, [rd & 0xFF])
        em.pop_ret(36, key)

    def run(self, case):
        e = self.e
        self.log, self.script = [], [list(s) for s in case['script']]
        self.nodes = []
        for lab in case['labels']:
            p = e.alloc(0x2E)
            node = bytearray(0x2E)
            text = b'Spell row'
            node[0] = len(text)
            node[1:1 + len(text)] = text
            node[0x29] = lab
            e.wb(P.lin(p), bytes(node))
            self.nodes.append(p)
        for p, q in zip(self.nodes, self.nodes[1:] + [None]):
            e.wb(P.lin(p) + 0x2A, far(q))
        e.wb(e.ds(LIST), far(self.nodes[0] if self.nodes else None))
        e.wb(e.ds(SPELLS), bytes.fromhex(case['spells']))
        e.wb(e.ds(ITEMS), bytes.fromhex(case['items']))
        e.set_dsb(AE88, case['ae88'])
        e.wb(e.ds(AB3A), struct.pack('<I', case['ab3a']))
        e.set_dsb(LIT, case['lit'])
        iv = e.alloc(2)
        e.wb(P.lin(iv), struct.pack('<h', case['index']))
        ax, _ = e.call(MENU, [case['action'], iv[0], iv[1]], limit=20_000_000)
        return {'al': ax & 0xFF, 'index': struct.unpack('<h', e.rb(P.lin(iv), 2))[0], 'lit': e.dsb(LIT),
                'ab3a': struct.unpack('<I', e.rb(e.ds(AB3A), 4))[0], 'log': self.log}


def cases(rng, n):
    out = []
    for _ in range(n):
        labels = [1 if rng.random() < 0.3 else 0 for _ in range(rng.choice([0, 1, 2, 3, 5, 8, 12, 20]))]
        script = []
        for _ in range(rng.choice([0, 1, 1, 1, 2, 3])):
            key = rng.choice([0, 0, 0, 0x1B, 0x1B, 1, 2, 3])
            pick = rng.choice([-1, -2] + list(range(len(labels))) * 3) if labels else rng.choice([-1, -2])
            script.append([key, pick, rng.choice([0, 1, 2, 5, -1, 300]), rng.choice([0, 1, 2])])
        out.append({'action': rng.choice([0, 1, 2, 3, 3, 4, 5, 6, 7, 0xFF]), 'labels': labels, 'script': script,
                    'spells': bytes(rng.randrange(256) for _ in range(64)).hex(),
                    'items': bytes(rng.randrange(256) for _ in range(256)).hex(),
                    'ae88': rng.choice([0, 1, 2, 0xFF]), 'ab3a': rng.getrandbits(32), 'lit': rng.randrange(256),
                    'index': rng.choice([-1, -2, -0x8000, 0, 1, 3, 7, 0x7FFF])})
    return out


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = Menu(argv[1])
    rng = random.Random(20261385)
    every = cases(rng, int(argv[3]) if len(argv) == 4 else 400)
    errors = 0
    for c in every:
        o.fresh(rng)
        try:
            c['result'] = o.run(c)
        except Exception as x:  # kept with its error: the test lists them
            errors += 1
            c['result'] = {'error': str(x)[:200], 'log': o.log}
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / GAME.EXE v1.10 run under unicorn (tools/scripts/pod_spell_menu_oracle.py)',
                   'cases': every}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases, %d not finished' % (len(every), errors))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
