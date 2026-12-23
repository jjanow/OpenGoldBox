#!/usr/bin/env python3
"""Dark Queen's cast outside a fight (0x5B73B with the pick 0x5B63E) and the computer's choice of spell (0x2F92E), run by DQK.EXE v1.1 (s236).

    dqk_cast_oracle.py FLAT.EXE OUT.json [--cases N]

"cast": the member pick 0x60695, the yes/no 0x0E5D4 and the routine call 0x5C495 are answered from the case and logged; the lost spell, the
invisibility and the answers to "Lose it?" and "Use it?" are the program's. "choice": a creature's memorised spells against made-up worths of 0x294E9.
Records and the emulator are dqk_spell_oracle.py's. DqkCastProgramTests compares.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from dqk_spell_oracle import Machine, REC, SLOTS, UNUSED, creature  # noqa: E402


class Cast(Machine):
    def __init__(self, path):
        super().__init__(path)
        self.picks, self.answers, self.worth = [], [], {}
        self.trap(0x60695, self._pick)
        self.trap(0x0B6B1, lambda em: 0)
        self.trap(0x59C97, lambda em: em.note('announce %d' % (em.arg(4) & 0xFF)))
        self.trap(0x5C495, self._routine)
        self.trap(0x294E9, self._worth)
        self.pick = struct.pack('<2H', 0x0FD1, 0x1D99)  # DS:C6ED outside a fight (0x22401 puts it back): the stub of 0x5B63E

    def yes(self):
        text = self.rb(self.farg(0), 40)
        self.note('ask ' + text[:text.index(0)].decode('latin1').strip())
        return self.answers.pop(0) if self.answers else 1

    def _pick(self, em):
        at = [k for k in range(8) if self.arg(k) == 0xC5E3][0]
        was = self.who(self.far(self.ds(0xC5E3)))
        who = self.picks.pop(0) if self.picks else 0
        self.note('pick %d %d' % (was, who))
        assert at >= 0
        self.set(0xC5E3, self.ptr(self.recs[who]) if who >= 0 else bytes(4))
        return 0

    def _routine(self, em):
        n = self.get(0xC6F4)
        return self.note('routine %d on %s' % (self.arg(0) & 0xFF, ' '.join(str(self.who(self.far(self.ds(0xC5E3 + 4 * i)))) for i in range(n))))

    def _worth(self, em):
        s = self.arg(2) & 0xFF
        self.note('worth %d' % s)
        return self.worth.get(s, 0) & 0xFF


def main():
    path, out = sys.argv[1:3]
    n = int(sys.argv[sys.argv.index('--cases') + 1]) if '--cases' in sys.argv else 3
    em, cases = Cast(path), []
    for spell in [i for i in range(1, 141) if i not in UNUSED]:
        for k in range(n):
            r = random.Random('cast %d %d' % (spell, k))
            c = {'kind': 'cast', 'spell': spell, 'fight': False, 'seed': 1, 'item': int(spell > 126 or r.random() < 0.3), 'globals': [], 'targets': [],
                 'blasts': [[], [], []], 'creatures': [creature(r, i) for i in range(r.randint(2, 5))]}
            c['current'] = r.randrange(len(c['creatures']))
            rec = bytearray.fromhex(c['creatures'][c['current']]['record'])
            for at in r.sample(range(SLOTS), 2):
                rec[0xCE + at] = spell & 0x7F
            c['creatures'][c['current']]['record'] = rec.hex()
            c['picks'] = [r.choice([-1, r.randrange(len(c['creatures']))]) for _ in range(6)]
            c['answers'] = [r.randint(0, 1) for _ in range(6)]
            c['remembered'] = r.choice([-1, r.randrange(len(c['creatures']))])
            c['announce'] = r.randint(0, 1)
            em.setup(c)
            em.set(0xC6ED, em.pick)
            em.set(0xC3EB, em.ptr(em.recs[c['remembered']]) if c['remembered'] >= 0 else bytes(4))
            em.picks, em.answers = list(c['picks']), list(c['answers'])
            done = em.alloc(2)
            em.call(0x5B73B, spell, 0, c['announce'], 0, done >> 4)
            c['result'] = em.result(c)
            c['result']['done'] = em.rb(done, 1)[0]
            c['result']['remembered'] = em.who(em.far(em.ds(0xC3EB)))
            cases.append(c)
    for k in range(150):
        r = random.Random('choice %d' % k)
        rec = bytearray(REC)
        few = [r.randint(1, 126) for _ in range(r.randint(1, 12))]
        for at in r.sample(range(SLOTS), r.choice([0, 1, 6, 30, SLOTS])):
            rec[0xCE + at] = r.choice(few) | r.choice([0, 0, 0, 0x80])
        c = {'kind': 'choice', 'spell': 0, 'fight': False, 'seed': 1, 'item': 0, 'globals': [], 'targets': [], 'blasts': [[], [], []], 'current': 0,
             'creatures': [{'record': rec.hex(), 'effects': [], 'other': None}], 'worth': {s: r.choice([0, 0, 0, -1, 1, 7]) for s in sorted(set(few))}}
        em.setup(c)
        em.worth = c['worth']
        c['result'] = {'spell': em.call(0x2F92E, 0, em.recs[0] >> 4) & 0xFF, 'log': em.log}
        cases.append(c)
    json.dump({'cases': cases}, open(out, 'w'), separators=(',', ':'))
    print(len(cases), 'cases;', sum(len(c['result']['log']) > 3 for c in cases), 'with more than 3 calls')
    for c in cases[5:7] + cases[-2:]:
        print(c['spell'], c['item'], c['picks'] if 'picks' in c else '', c['result']['log'][:8], c['result'].get('done'), c['result'].get('spell'))


if __name__ == '__main__':
    main()
