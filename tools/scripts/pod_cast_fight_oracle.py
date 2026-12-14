#!/usr/bin/env python3
"""Pools of Darkness v1.10: the cast tpov_00bb:121c(spell, ai, announce, var done) in a fight (DS:880C = 5), run by
the program itself under unicorn, for GoldBox.Core's PodCastFightTests (s187 lane X). The half outside a fight is
pod_spell_routines_oracle.py's kind "cast"; this builds on its set-up (pod_spell_oracle.Oracle: the handler table,
the routine table builder, the traps of the lines, the wait and the panel redraw).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_cast_fight_oracle.py GAMEDIR OUT.json [ROUNDS]

Each case: a caster DS:9CEE (creature 0 of a party DS:9CF2 along 0x1E3) with a combat record (+0x1E7, its facing +8),
DS:AE61 (an item's cast), the spell id 1..126, ai and announce. Answered from the case (logged): the pick DS:AB3E
entry 0 (tpov_00bb:10e6: one answer per call, its done byte and the aim DS:AE5B / AE5C), the yes / no tpov_0108:2254
(one answer per call), the caster's square tpov_0135:0ca2 / :0cca, the redraw test tpov_0135:0805. Trapped and logged:
the announce :6cf9, the icon cell root:3d50, the icon's facing tpov_00ec:3e76, the icon set tpov_0135:0baf (it writes
the facing +8 as the program does), the sound root:5a00, the flight tpov_00ec:1f07, the burst tpov_00ec:3b46, the
line tpov_00ec:1aac, the window clear root:1637, the spell's routine (with DS:A7D5 at its call). Run as they are: the
direction test tpov_0130:0549, the set test root:8f74, the invisibility tpov_00e2:1568, the memorised copy
tpov_00ec:186d. The aim stays on the map (off it the direction loop never ends). A case the emulation cannot finish
is kept with its error.
Out: done, the caster's changed record bytes and effect list, the facing +8 after, the log.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import pod_spell_oracle as P  # noqa: E402
import pod_spell_routines_oracle as R  # noqa: E402

U_BB, U_EC, U_E2 = P.U_BB, P.U_EC, P.U_E2
U_0135 = 0x3E4F5
AIMX, AIMY = 0xAE5B, 0xAE5C
COMBAT = 0x40  # bytes allocated for the combat record (+8 the facing)


class CastFight(R.Routines):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        t = e.trap_ovr
        t(P.PICK, self._pick)
        t(R.YESNO, self._yesno)
        t(R.ANNOUNCE, self._log('announce', 10, [8, 6]))
        t(U_0135 + 0x0CA2, self._pos(0))
        t(U_0135 + 0x0CCA, self._pos(1))
        t(U_0135 + 0x0805, self._redraw)
        t(U_0135 + 0x0BAF, self._iconset)
        t(U_EC + 0x3E76, self._log('facepic', 4, [2, 0]))
        t(U_EC + 0x1F07, self._log('flight', 12, [10, 8, 6, 4, 2, 0]))
        t(U_EC + 0x3B46, self._log('burst', 6, [4, 2, 0]))
        t(U_EC + 0x1AAC, self._log('line', 4, [0]))
        e.trap_start(0, 0x3D50, self._log('cell', 2, [0]))
        e.trap_start(0, 0x5A00, self._log('sound', 2, [0]))
        e.trap_start(0, 0x1637, self._log('clear', 8, [6, 4, 2, 0]))
        e.trap_start(0x47F, 0x354, Emu.ret(12))  # a window line (root:047f:0354)
        e.trap_ovr(U_EC + 0x2ED1, Emu.ret(0))
        self.routine_at = {}
        for i in range(1, P.LAST + 1):
            off, seg = struct.unpack('<HH', e.rb(e.ds(P.ROUTINES + 4 * i), 4))
            if seg in e.stubs:
                target = struct.unpack('<H', e.rb(seg * 16 + off + 2, 2))[0]
                lin = e.unitseg[seg] * 16 + target
            else:
                lin = seg * 16 + off
            self.routine_at.setdefault(lin, i)
            e._trap(lin, self._routine)
        self.case = None

    def _log(self, name, n, words):
        def f(em):
            self.log.append(' '.join([name] + [str(em.arg(w) & 0xFF) for w in words]))
            em.pop_ret(n)
        return f

    def _pick(self, em):
        done_o, done_s, ai, spell = em.arg(0), em.arg(2), em.arg(4), em.arg(6)
        k = self.picks
        self.picks += 1
        ans = self.case['picks'][k] if k < len(self.case['picks']) else 0
        em.wb(done_s * 16 + done_o, [ans])
        if ans:
            self.e.set_dsb(AIMX, self.case['aim'][0])
            self.e.set_dsb(AIMY, self.case['aim'][1])
        self.log.append('pick %d %d %d' % (spell & 0xFF, ai & 0xFF, ans))
        em.pop_ret(8)

    def _yesno(self, em):
        yes = self.e.dsb(0x5362)
        k = self.asks
        self.asks += 1
        a = self.case['yes'][k] if k < len(self.case['yes']) else 1
        self.log.append('yesno %d' % a)
        em.pop_ret(6, yes if a else (yes + 1) & 0xFF)

    def _pos(self, which):
        def f(em):
            em.pop_ret(4, self.case['at'][which])
        return f

    def _redraw(self, em):
        self.log.append('redraw? %d' % (em.arg(4) & 0xFF))
        em.pop_ret(6, self.case['redraw'])

    def _iconset(self, em):
        # tpov_0135:0baf(var creature, facing, b, a): Pascal order, a pushed last
        a, b, d, o, s = em.arg(0) & 0xFF, em.arg(2) & 0xFF, em.arg(4) & 0xFF, em.arg(6), em.arg(8)
        co, cs = struct.unpack('<HH', em.rb(s * 16 + o + 0x1E7, 4))
        em.wb(cs * 16 + co + 8, [d])
        self.log.append('iconset %d %d %d' % (a, b, d))
        em.pop_ret(10)

    def _routine(self, em):
        self.log.append('routine %d' % self.e.dsb(P.SPELL))
        em.pop_ret(0)

    def run(self, case):
        e = self.e
        self.case, self.log, self.calls, self.picks, self.asks = case, [], [], 0, 0
        ptrs = self.build(case['creatures'])
        for a, b in zip(ptrs, ptrs[1:] + [None]):
            e.wb(P.lin(a) + 0x1E3, struct.pack('<HH', b[1], b[0]) if b else bytes(4))
        e.set_dsptr(P.HEAD, ptrs[0])
        self.cindex = {p: i for i, p in enumerate(ptrs)}
        rec = e.alloc(COMBAT)
        e.wb(P.lin(rec), bytes.fromhex(case['combat']))
        e.wb(P.lin(ptrs[0]) + 0x1E7, struct.pack('<HH', rec[1], rec[0]))
        before = e.rb(P.lin(ptrs[0]), P.REC)
        area = e.alloc(1024)
        e.wb(P.lin(area) + 0x21, [case['area21']])  # the global area DS:87F8: only +0x21 (outdoors) is read here
        e.set_dsptr(P.AREA, area)
        e.set_dsptr(P.CURRENT, ptrs[0])
        e.set_dsb(P.MODE, 5)
        e.set_dsb(P.ITEMUSE, case['item'])
        e.set_dsb(AIMX, case['aimBefore'][0])
        e.set_dsb(AIMY, case['aimBefore'][1])
        done = e.alloc(2)
        e.call(R.CAST, [case['spell'], case['ai'], case['announce'], done[0], done[1]], limit=50_000_000)
        r = e.rb(P.lin(ptrs[0]), P.REC)
        return {'done': e.rb(P.lin(done), 1)[0], 'facing': e.rb(P.lin(rec) + 8, 1)[0], 'log': self.log,
                'changed': [[i, r[i]] for i in range(P.REC) if r[i] != before[i]
                            and not 0x143 <= i < 0x147 and not 0x1E3 <= i < 0x1EB],
                'effects': self.effects(ptrs[0]), 'a7d5': e.dsb(P.SPELL), 'a7dc': e.dsb(0xA7DC)}


PICKS = [([1], []), ([0], [1]), ([0], [0]), ([0, 1], [0]), ([0, 0, 1], [0, 0]), ([0, 0], [0, 1])]


def cases(rng, rounds):
    out = []
    for _ in range(rounds):
        for spell in range(1, P.LAST + 1):
            n = 1  # the caster alone: the pick is answered, nothing else walks the party
            cs = []
            for _ in range(n):
                c = P.creature(rng)
                c[0x1EB] = 0
                for i in range(141):
                    c[0x1E + i] = rng.choice([0, 0, 0, rng.randrange(1, P.LAST + 1), spell, spell | 0x80])
                ef = []
                for _ in range(rng.choice([0, 0, 1, 2])):
                    ef.append(bytes([rng.choice(R.LOOKED_FOR + [0x19, 0x19]), rng.randrange(256), 0,
                                     rng.randrange(256), rng.choice([0, 0, 1])]).hex())
                cs.append({'record': bytes(c).hex(), 'effects': ef})
            at = [rng.randrange(0, 50), rng.randrange(0, 25)]
            aim = rng.choice([at, [rng.randrange(0, 50), rng.randrange(0, 25)],
                              [min(49, max(0, at[0] + rng.randrange(-3, 4))), min(24, max(0, at[1] + rng.randrange(-3, 4)))]])
            combat = bytearray(rng.getrandbits(8) for _ in range(COMBAT))
            combat[8] = rng.randrange(0, 8)
            ai = rng.choice([0, 1])
            picks, yes = rng.choice(PICKS) if ai == 0 else rng.choice([([1], []), ([0], [])])
            out.append({'spell': spell, 'ai': ai, 'announce': rng.choice([0, 1]), 'item': rng.choice([0, 0, 0, 1]),
                        'creatures': cs, 'at': at, 'aim': aim, 'aimBefore': [rng.randrange(0, 50), rng.randrange(0, 25)],
                        'picks': picks, 'yes': yes, 'redraw': rng.choice([0, 1]), 'combat': bytes(combat).hex(),
                        'area21': rng.choice([0, 0, 1, rng.randrange(256)])})
    return out


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = CastFight(argv[1])
    rounds = int(argv[3]) if len(argv) == 4 else 4
    rng = random.Random(20261214)
    every = cases(rng, rounds)
    out, errors = [], 0
    for c in every:
        c['seed'] = o.fresh(rng)
        try:
            c['result'] = o.run(c)
        except Exception as x:  # kept with its error: the test lists them
            errors += 1
            c['result'] = {'error': str(x)[:200], 'log': o.log}
        out.append(c)
    table = o.table()
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / GAME.EXE v1.10 run under unicorn (tools/scripts/pod_cast_fight_oracle.py)',
                   'spells': table['spells'], 'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases, %d not finished' % (len(out), errors))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
