#!/usr/bin/env python3
"""Pools of Darkness v1.10: every routine of the spell table DS:AB3E (tpov_00bb, docs/re/pod-spells.md) called alone
outside a fight by the program itself under unicorn, for GoldBox.Core's PodSpellRoutineTests (s176, lane E2). Builds on
pod_spell_oracle.py's Oracle (the same set-up: the handler table, the routine table builder, the traps of the effect
message, the line, the wait, the panel redraw and the hold).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_spell_routines_oracle.py GAMEDIR OUT.json [N]

Kind ``routine``: the routine of id (DS:AB3E + 4·id) with DS:A7D5 = id, DS:9CEE the caster (creature 0), the target
list DS:AD3A / DS:AD3B + 4·k, a party DS:9CF2 along 0x1E3 (every creature), DS:880C = 0, the global area DS:87F8 (1024
random bytes). Logged: the handler call tpov_00e2:00bd(id, creature, node, removed) (the body then runs). Trapped and
logged besides pod_spell_oracle's traps: the
recalculation tpov_00e2:186e(flag, creature) (lane R's), the heal message tpov_00ec:296e(creature), the redraw tpov_00ec:07c0(creature),
the yes / no and menus found as needed. A case the emulation cannot finish is kept with its error (not dropped).
Out: each creature's changed record bytes and effect list, RandSeed after, DS:A7DC / A7DE / A7E9 / A7D6, the log.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import pod_spell_oracle as P  # noqa: E402

U_E2, U_EC, U_BB = P.U_E2, P.U_EC, P.U_BB
EXTRA_TRAPS = {  # OVR offset: (name, argument bytes, the creature's argument word, other byte arguments' words)
    U_E2 + 0x186E: ('e2:186e', 6, 2, [0]),  # the recalculation (creature, flag): lane R's
    U_E2 + 0x212C: ('e2:212c', 8, 4, [2, 0]),  # the heal (creature, amount, flag): lane R's; answers 1
    U_EC + 0x296E: ('ec:296e', 4, 0, []),  # a message with the creature's name
    U_EC + 0x07C0: ('ec:07c0', 4, 0, []),  # the screen redraw after a status change outside a fight (tpov_00e2:0000)
}


class Routines(P.Oracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        for off, (nm, n, ci, more) in EXTRA_TRAPS.items():
            self.e.trap_ovr(off, self._logc(nm, n, ci, more))
        self.e.trap_ovr(P.CALL_HANDLER, self._handler)
        self.cindex, self.nindex, self.calls = {}, {}, []

    def _logc(self, name, n, ci, more):
        def f(em):
            o, s = em.arg(ci), em.arg(ci + 2)
            self.log.append(' '.join([name, str(self.cindex.get((s, o), -2))] + [str(em.arg(a) & 0xFF) for a in more]))
            em.pop_ret(n, 1)
        return f

    def _handler(self, em):
        removed, node_o, node_s, cr_o, cr_s, hid = (em.arg(0), em.arg(2), em.arg(4), em.arg(6), em.arg(8), em.arg(10))
        po, ps = struct.unpack('<HH', em.rb(cr_s * 16 + cr_o, 4))
        self.calls.append([hid & 0xFF, self.cindex.get((ps, po), -2), removed & 0xFF])
        self.log.append('handler %d' % (hid & 0xFF))  # logged; the handler body runs (lane F's port is merged)

    def _member(self, em):
        o, sg = em.arg(0), em.arg(2)
        a = self.member_answer
        em.wb(sg * 16 + o, struct.pack('<HH', a[1], a[0]) if a else bytes(4))
        self.log.append('member')
        em.pop_ret(12)

    def _yesno(self, em):
        yes = self.e.dsb(0x5362)
        self.log.append('yesno')
        em.pop_ret(6, yes if self.yes else (yes + 1) & 0xFF)

    def cast(self, case):
        """tpov_00bb:121c(spell, ai 0, announce, var done) outside a fight (DS:880C = 0) on a party DS:9CF2 (link 0x1E3)
        with DS:9CEE the caster: the lines root:047f:0354 trapped, the yes / no tpov_0108:2254 answered from the case,
        the announce tpov_00bb:6cf9 trapped, the member pick tpov_00ec:3497 answered, the redraw :2ed1 trapped."""
        e = self.e
        self.log, self.calls = [], []
        ptrs = self.build(case['creatures'])
        for a, b in zip(ptrs, ptrs[1:] + [None]):
            e.wb(P.lin(a) + 0x1E3, struct.pack('<HH', b[1], b[0]) if b else bytes(4))
        e.set_dsptr(P.HEAD, ptrs[0])
        self.cindex = {p: i for i, p in enumerate(ptrs)}
        before = [e.rb(P.lin(p), P.REC) for p in ptrs]
        area = e.alloc(1024)
        e.wb(P.lin(area), bytes.fromhex(case['area']))
        e.set_dsptr(P.AREA, area)
        e.set_dsptr(P.CURRENT, ptrs[case['current']])
        e.set_dsptr(P.REMEMBERED, ptrs[case['remembered']] if case['remembered'] >= 0 else (0, 0))
        e.set_dsb(P.MODE, 0)
        e.set_dsb(P.ITEMUSE, case['item'])
        self.member_answer = ptrs[case['member']] if case['member'] >= 0 else None
        self.yes = case['yes']
        e.trap_start(0x47F, 0x354, Emu.ret(12))  # a window line (root:047f:0354)
        e.trap_ovr(YESNO, self._yesno)
        e.trap_ovr(ANNOUNCE, self._rec_announce)
        e.trap_ovr(U_EC + 0x2ED1, Emu.ret(0))
        e.trap_ovr(U_EC + 0x3497, self._member)
        done = e.alloc(2)
        e.wb(P.lin(done), b'\0\0')
        e.call(CAST, [case['spell'], 0, case['announce'], done[0], done[1]], limit=50_000_000)
        res = {'done': e.rb(P.lin(done), 1)[0], 'creatures': [], 'seedAfter': self.seed(), 'log': self.log,
               'remembered': self.cindex.get(e.dsptr(P.REMEMBERED), -1), 'a7dc': e.dsb(0xA7DC)}
        for p, b in zip(ptrs, before):
            rec = e.rb(P.lin(p), P.REC)
            res['creatures'].append({'changed': [[i, rec[i]] for i in range(P.REC) if rec[i] != b[i]
                                                 and not 0x143 <= i < 0x147 and not 0x1E3 <= i < 0x1E7],
                                     'effects': self.effects(p)})
        return res

    def items(self, p, its):
        """Chains made-up 63-byte items at the creature's list 0x1A7 (link +0x2A)."""
        e = self.e
        ptrs = []
        for it in its:
            q = e.alloc(0x3F)
            e.wb(P.lin(q), bytes.fromhex(it))
            ptrs.append(q)
        for a, b in zip(ptrs, ptrs[1:] + [None]):
            e.wb(P.lin(a) + 0x2A, struct.pack('<HH', b[1], b[0]) if b else bytes(4))
        e.wb(P.lin(p) + 0x1A7, struct.pack('<HH', ptrs[0][1], ptrs[0][0]) if ptrs else bytes(4))
        return ptrs

    def chain(self, p):
        e = self.e
        out = []
        o, sg = struct.unpack('<HH', e.rb(P.lin(p) + 0x1A7, 4))
        while (o, sg) != (0, 0) and len(out) < 20:
            out.append(e.rb(sg * 16 + o, 0x3F).hex())
            o, sg = struct.unpack('<HH', e.rb(sg * 16 + o + 0x2A, 4))
        return out

    def scroll(self, case):
        """tpov_00bb:09de(mode) for the scroll modes 2, 3, 6, 7 on DS:9CEE with an item list; DS:AB3A the item of
        mode 2. Out: the node list (heading level / row star), the ids DS:83BF, the item list DS:844C + 4·k (count
        DS:8510) as item indexes, and the items after (their +0x35)."""
        e = self.e
        self.log = []
        p = self.build(case['creatures'])[0]
        e.set_dsptr(P.CURRENT, p)
        its = self.items(p, case['items'])
        e.set_dsptr(0xAB3A, its[case['one']] if case['one'] >= 0 and its else (0, 0))
        e.set_dsb(0x8510, 0)
        heads = [e.rb(e.ds(P.HEADINGS + 0x29 * lv), 0x29) for lv in range(10)]
        res = {'ok': e.call(P.LIST, [case['mode']])[0] & 0xFF}
        nodes = []
        o, sg = e.dsw(P.NODES), e.dsw(P.NODES + 2)
        while (o, sg) != (0, 0) and len(nodes) < 300:
            b = e.rb(sg * 16 + o, 0x2E)
            text = bytes(b[1:1 + b[0]])
            if b[0x29]:
                lv = [k for k, h in enumerate(heads) if bytes(h[1:1 + h[0]]) == text]
                nodes.append(['h', lv[0] if lv else -1])
            else:
                nodes.append(['r', 1 if text.startswith(b' *') or text.endswith(b' *') or b'*' in text[:3] else 0])
            o, sg = struct.unpack('<HH', b[0x2A:0x2E])
        res['nodes'] = nodes
        res['ids'] = list(e.rb(e.ds(P.IDS), 20))
        res['count'] = e.dsb(0x8510)
        idx = {q: i for i, q in enumerate(its)}
        res['rowItems'] = [idx.get((e.dsw(0x844E + 4 * k), e.dsw(0x844C + 4 * k)), -1) for k in range(res['count'])]
        res['items'] = self.chain(p)
        return res

    def spend(self, case):
        """tpov_00bb:6c6b(character, item, spell), the spend after a scroll is read; tpov_00ec:18ef (the item leaves
        the list) runs. Out: the list after."""
        e = self.e
        self.log = []
        p = self.build(case['creatures'])[0]
        its = self.items(p, case['items'])
        e.call(U_BB + 0x6C6B, [p[0], p[1], its[case['one']][0], its[case['one']][1], case['spell']])
        return {'items': self.chain(p)}

    def _rec_announce(self, em):
        self.log.append('announce')
        em.pop_ret(10)

    def routine_id(self, case):
        e = self.e
        self.log, self.calls = [], []
        ptrs = self.build(case['creatures'])
        for a, b in zip(ptrs, ptrs[1:] + [None]):
            e.wb(P.lin(a) + 0x1E3, struct.pack('<HH', b[1], b[0]) if b else bytes(4))
        e.set_dsptr(P.HEAD, ptrs[0])
        self.cindex = {p: i for i, p in enumerate(ptrs)}
        before = [e.rb(P.lin(p), P.REC) for p in ptrs]
        area = e.alloc(1024)
        e.wb(P.lin(area), bytes.fromhex(case['area']))
        e.set_dsptr(P.AREA, area)
        e.set_dsptr(P.CURRENT, ptrs[0])
        e.set_dsb(P.MODE, 0)
        e.set_dsb(P.ITEMUSE, case.get('item', 0))
        e.set_dsb(P.SPELL, case['spell'])
        tg = case['targets']
        e.set_dsb(P.TCOUNT, len(tg))
        for k, t in enumerate(tg):
            e.wb(e.ds(P.TLIST + 4 * k), struct.pack('<HH', ptrs[t][1], ptrs[t][0]) if t >= 0 else bytes(4))
        e.call(U_BB + self.routines[case['spell']], limit=50_000_000)
        res = {'creatures': [], 'seedAfter': self.seed(), 'log': self.log, 'calls': self.calls,
               'a7dc': e.dsb(0xA7DC), 'a7e9': e.dsb(0xA7E9), 'a7de': e.dsb(0xA7DE), 'a7d6': e.dsb(0xA7D6),
               'tcount': e.dsb(P.TCOUNT)}
        for p, b in zip(ptrs, before):
            rec = e.rb(P.lin(p), P.REC)
            res['creatures'].append({'changed': [[i, rec[i]] for i in range(P.REC) if rec[i] != b[i]
                                                 and not 0x143 <= i < 0x147 and not 0x1E3 <= i < 0x1E7],
                                     'effects': self.effects(p)})
        return res


LOOKED_FOR = [0x0B, 0x0C, 0x0E, 0x1F, 0x21, 0x22, 0x26, 0x2B, 0x2C, 0x33, 0x35, 0x37, 0x39, 0x3F, 0x44, 0x71, 0x0A, 0x0D]


CAST = U_BB + 0x121C
ANNOUNCE = U_BB + 0x6CF9
YESNO = 0x3B66D  # tpov_0108:2254(text, the yes letter DS:5362): the yes / no question


def cast_cases(rng, table, ids, rounds):
    out = []
    for _ in range(rounds):
        for spell in ids:
            n = rng.randrange(1, 5)
            cs = []
            for _ in range(n):
                c = P.creature(rng)
                for o in range(0x132, 0x137):
                    c[o] = rng.randrange(2, 22)
                c[0x1EB] = 0
                c[0x1ED] = rng.choice([0, 0, 0, 1, 4])
                c[0x1EE] = rng.choice([0, 1, 1, 1])
                for i in range(141):
                    c[0x1E + i] = rng.choice([0, 0, 0, rng.randrange(1, P.LAST + 1), spell, spell | 0x80])
                ef = []
                for _ in range(rng.choice([0, 0, 1, 2])):
                    ef.append(bytes([rng.choice(LOOKED_FOR + [0x19, 0x19]), rng.randrange(256), 0, rng.randrange(256),
                                     rng.choice([0, 0, 1])]).hex())
                cs.append({'record': bytes(c).hex(), 'effects': ef})
            out.append({'kind': 'cast', 'spell': spell, 'item': rng.choice([0, 0, 0, 1]), 'creatures': cs,
                        'current': rng.randrange(n), 'announce': rng.choice([0, 1]), 'yes': rng.choice([0, 1]),
                        'remembered': rng.choice([-1, rng.randrange(n)]), 'member': rng.choice([-1, rng.randrange(n)]),
                        'area': bytes(rng.choice([0, 0, 1, 2, 3, 4, 5, rng.randrange(256)]) for _ in range(1024)).hex()})
    return out


def item_bytes(rng, spells):
    it = bytearray(rng.getrandbits(8) for _ in range(0x3F))
    it[0x2E] = rng.choice([0x27, 0x28, 0x27, 0x28, rng.randrange(256)])
    it[0x2F] = rng.choice([100, 101, 120, 99, rng.randrange(256)])
    it[0x35] = rng.choice([0, 0, 0, rng.randrange(256)])
    for k in range(3):
        it[0x3C + k] = rng.choice([0, rng.choice(spells), rng.choice(spells) | 0x80, 0x80, rng.randrange(256)])
    return bytes(it).hex()


def scroll_cases(rng, rounds):
    out = []
    for _ in range(rounds):
        for mode in (2, 3, 6, 7):
            c = P.creature(rng)
            if rng.random() < 0.3:
                pass
            ef = [bytes([0x10, 5, 0, 0, 0]).hex()] if rng.random() < 0.3 else []
            spells = [rng.randrange(1, P.LAST + 1) for _ in range(3)]
            its = [item_bytes(rng, spells) for _ in range(rng.randrange(0, 6))]
            out.append({'kind': 'scroll', 'mode': mode, 'creatures': [{'record': bytes(c).hex(), 'effects': ef}],
                        'items': its, 'one': rng.randrange(len(its)) if its else -1})
    for _ in range(rounds * 2):
        c = P.creature(rng)
        spells = [rng.randrange(1, P.LAST + 1) for _ in range(3)]
        its = [item_bytes(rng, spells) for _ in range(rng.randrange(1, 4))]
        out.append({'kind': 'spend', 'creatures': [{'record': bytes(c).hex()}], 'items': its,
                    'one': rng.randrange(len(its)), 'spell': rng.choice(spells + [rng.randrange(1, P.LAST + 1)])})
    return out


def cases(rng, table, ids, rounds):
    spells = bytes.fromhex(table['spells'])
    out = []
    for _ in range(rounds):
        for spell in ids:
            n = rng.randrange(1, 5)
            cs = []
            for _ in range(n):
                c = P.creature(rng)
                for o in range(0x132, 0x137):
                    c[o] = rng.randrange(2, 22)
                c[0x1E0] = rng.choice([0, 0, 1, 2, 0xFE])
                c[0x1F2] = rng.randrange(0, 40)
                c[0x1F1] = rng.randrange(0, 40)
                c[0x1EF] = rng.choice([0, 0, 1])
                c[0x1ED] = rng.choice([0, 0, 0, 0, 1, 2, 3, 4, 5, 6])
                c[0x1EE] = rng.choice([0, 1, 1, 1])
                c[0x1FC] = rng.choice([1, 2, 5, 10, 20, 40, rng.randrange(0, 256)])
                c[0x1FD] = rng.choice([c[0x1FC], rng.randrange(0, 256)])
                c[0x1EB] = 0
                ef = []
                eff = spells[16 * (spell - 1) + 10]
                if eff and rng.random() < 0.3:
                    ef.append(bytes([eff, rng.choice([0, 0, 5, 300]) & 0xFF, 0, rng.randrange(256), 0]).hex())
                # the effects the routines look for or remove (the handler bodies run: lane F's port is merged)
                for _ in range(rng.choice([0, 0, 1, 2])):
                    ef.append(bytes([rng.choice(LOOKED_FOR), rng.randrange(256), 0, rng.randrange(256),
                                     rng.choice([0, 0, 1])]).hex())
                cs.append({'record': bytes(c).hex(), 'effects': ef})
            targets = [rng.randrange(n) for _ in range(rng.randrange(0, 4))]
            out.append({'kind': 'routine', 'spell': spell, 'item': rng.choice([0, 0, 0, 1]), 'creatures': cs,
                        'targets': targets,
                        'area': bytes(rng.choice([0, 0, 1, 2, 3, 4, 5, rng.randrange(256)]) for _ in range(1024)).hex()})
    return out


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = Routines(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    table = o.table()
    o.routines = table['routines']
    done = set(P.PLAIN + P.MORE)
    ids = [i for i in range(1, P.LAST + 1) if table['routines'][i] not in done]
    if len(argv) == 4 and os.environ.get('POD_IDS'):
        ids = [int(x) for x in os.environ['POD_IDS'].split(',')]
    rng = random.Random(20261218)
    every = cases(rng, table, ids, 20 * scale)
    if not os.environ.get('POD_IDS'):
        every += cast_cases(random.Random(20261219), table, range(1, P.LAST + 1), 4 * scale)
        every += scroll_cases(random.Random(20261220), 60 * scale)
    out, errors = [], 0
    for i, c in enumerate(every):
        c['seed'] = o.fresh(rng)
        try:
            c['result'] = getattr(o, {'routine': 'routine_id'}.get(c['kind'], c['kind']))(c)
        except Exception as x:  # kept with its error: the test lists them
            errors += 1
            c['result'] = {'error': str(x)[:200], 'log': o.log}
        out.append(c)
    # the handler table DS:A7E6 + 4·id after the spell-table builder: the ids whose handler is in tpov_00bb
    hs = {}
    for i in range(0x80):
        off, sg = struct.unpack('<HH', o.e.rb(o.e.ds(0xA7E6 + 4 * i), 4))
        if sg in o.e.stubs and o.e.stubs[sg][0] == U_BB:
            hs[str(i)] = struct.unpack('<H', o.e.rb(sg * 16 + off + 2, 2))[0]
    table['spellUnitHandlers'] = hs
    table['itemClasses'] = list(o.e.rb(o.e.ds(0x94D6), 16 * 256)[::16])  # the item table's class byte DS:94D6 + 16·type
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / GAME.EXE v1.10 run under unicorn (tools/scripts/pod_spell_routines_oracle.py)',
                   'table': table, 'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases, %d not finished' % (len(out), errors))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
