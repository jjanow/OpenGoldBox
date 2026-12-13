#!/usr/bin/env python3
"""Pools of Darkness v1.10: the camp's Magic menu and Order under unicorn (docs/re/pod-camp.md section 9).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_camp_magic_oracle.py GAMEDIR [N] > camp_magic.json

Built on pod_camp_oracle.CampOracle (the same party set-up, traps and state), with its own cases and seed. Ops:
  moveup / movedown  tpov_006b:11ce / :1326 on a party of 1..8 with a current member: the order after.
  order     :1445 with the menu picks given (tpov_0108:1009 trapped), the moves run; the member message
            tpov_00ec:1b08, the window clear :1bef, the party redraw :07c0 and the hot key logged.
  line      tpov_00b2:04fd(highlight) run (lane G trapped it): every text call root 047F:0354 (x, y, colour, text;
            a label is logged as 'label').
  slots     :05c9 on the current member: the text calls and the result.
  cast / memorize / scribe  :04f2 / :0920 / :0b69 with the spell list tpov_00aa:30f3 answered from the case
            (spell, more, index) and logged (mode, action, index in); the activity check :03be, the slot table :05c9,
            the slots left :025f, the pending clear :0165, the sort :086a, the marks off :01a9 run; the cast
            tpov_00bb:121c, the messages tpov_00ec:1b08 / :1aac (by text offset), the question tpov_0108:2254 and the
            redraw :2ed1 logged.
  display   :0ee9: the list handed to tpov_0108:1d45, read node by node (blank, a member's name, an effect id, none).
            Effect names DS:4061 + 38 id and member names are made up here (E<id>, M<n>).
  magic     :10ac with the menu picks; Cast, Memorize, Scribe, Display and the rest :07c0 stubbed (logged).
  scrolls   tpov_00bb:09de(3 or 6): rows (ids DS:83BF, nodes DS:832E: heading level or row, item DS:844C + 4 row)
            and the items' +0x35 after; the effect test tpov_00ec:27c1 and tpov_0102:1276 answered from the case; the
            item classes DS:94D6 + 16 type, spell names DS:53CD + 35 id and headings DS:0AAC + 41 level made up.
  spend     tpov_00bb:6c6b(spell, item, member) run; the free tpov_00ec:18ef modelled (unlinked, link nilled).
  rest      the rest loop tpov_00b2:0b81 as pod_camp_oracle's, but with the scroll spend :6c6b run for real and
            :18ef modelled (lane G's trap cleared the first byte and never dropped an item).

Output: JSON {"levels", "classes", "cases"}. Nothing from the game is stored but the spell classes and levels.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pod_camp_oracle as base  # noqa: E402
from pod_camp_oracle import CAMP, UNIT, REC, NEXT, ITEM_HEAD, ITEM_NEXT, LIMITS  # noqa: E402

BB = 0x29D34                     # tpov_00bb
ROUT = {'moveup': CAMP + 0x11CE, 'movedown': CAMP + 0x1326, 'order': CAMP + 0x1445, 'line': UNIT + 0x4FD,
        'slots': CAMP + 0x05C9, 'cast': CAMP + 0x04F2, 'memorize': CAMP + 0x0920, 'scribe': CAMP + 0x0B69,
        'display': CAMP + 0x0EE9, 'magic': CAMP + 0x10AC, 'scrolls': BB + 0x09DE, 'spend': BB + 0x6C6B}
MAGIC_SUBS = {'cast': CAMP + 0x04F2, 'memorize': CAMP + 0x0920, 'scribe': CAMP + 0x0B69, 'display': CAMP + 0x0EE9}
CS_TEXTS = [0x04DA, 0x0905, 0x0AF2, 0x0B0A, 0x0B26, 0x0B4A]   # tpov_006b's messages (compared, never stored)
DS_TEXTS = [0x20FD]


class MagicOracle(base.CampOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        t = e.trap_start
        e.trap_ovr(base.SHOW, self._pass)            # :04fd runs ('line'); the rest's display is the same routine
        t(0x47F, 0x354, self._text2)
        t(0xAA, 0x52, self._list)
        t(0xBB, 0x39, self._cast)
        t(0xEC, 0x84, self._mmsg)
        t(0xEC, 0x7F, self._msg)
        t(0x108, 0x3E, self._dlist)
        t(0x108, 0x4D, self._log('release', 4))
        t(0x142, 0xD4, self._log('d4', 2))
        t(0xEC, 0x2F, self._redraw)
        t(0x108, 0x34, self._pick)
        t(0xEC, 0x75, self._free)
        t(0xBB, 0x43, self._spend2)
        t(0x102, 0x48, self._f1276)
        t(0x825, 0x23F, self._getmem)               # the heap: GetMem from the emulator's arena, FreeMem a no-op
        t(0x825, 0x254, lambda em: em.pop_ret(6))
        for name, off in MAGIC_SUBS.items():
            e.trap_ovr(off, self._msub(name))
        e.trap_ovr(CAMP + 0x07C0, self._prest)
        cs = e.unit_linear(CAMP)[0]
        self.texts = {}
        for off in CS_TEXTS:
            n = e.rb(cs + off)[0]
            self.texts[e.rb(cs + off, n + 1)] = off
        for off in DS_TEXTS:
            n = e.dsb(off)
            self.texts[e.rb(e.ds(off), n + 1)] = off
        n = e.rb(cs + 0xED5)[0]
        self.none = e.rb(cs + 0xED5, n + 1)

    # ---- traps ----
    def _getmem(self, e):
        from unicorn.x86_const import UC_X86_REG_DX
        seg, off = e.alloc(max(e.arg(0), 1))
        e.pop_ret(2, off)
        e.uc.reg_write(UC_X86_REG_DX, seg)

    def _pass(self, e):
        if self.case['op'] != 'line':
            self._show(e)  # lane G's trap (the rest's display)

    def _pick(self, e):
        if self.case['op'] == 'magic':
            seq = self.case.get('picks', [])
            if self.pick_i < len(seq) and not seq[self.pick_i][1] and seq[self.pick_i][0] not in self.offered:
                seq[self.pick_i] = [self.case['exit'], 0]  # only the words on the menu can be picked
        super()._pick(e)

    def _pstr(self, seg, off):
        n = self.e.rb(seg * 16 + off)[0]
        return self.e.rb(seg * 16 + off, n + 1)

    def _text2(self, e):
        s = self._pstr(e.arg(2), e.arg(0))[1:]
        if self.case['op'] == 'rest':
            self.calls.append(['text'])
            e.pop_ret(12)
            return
        txt = s.decode('latin-1') if all(c in b' 0123456789' for c in s) else 'label'
        self.calls.append(['text', e.arg(10) & 0xFF, e.arg(8) & 0xFF, e.arg(6) & 0xFF, txt])
        e.pop_ret(12)

    def _list(self, e):
        more_p, idx_p = (e.arg(2), e.arg(0)), (e.arg(6), e.arg(4))
        mode, action = e.arg(10) & 0xFF, e.arg(8) & 0xFF
        lists = self.case['lists']
        sp, more, idx = lists[self.list_i] if self.list_i < len(lists) else (0, 0, -1)
        self.list_i += 1
        old = struct.unpack('<h', e.rb(idx_p[0] * 16 + idx_p[1], 2))[0]
        self.calls.append(['list', mode, action, old])
        e.wb(more_p[0] * 16 + more_p[1], [more])
        if idx != -2:  # -2: the index var left as it was
            e.wb(idx_p[0] * 16 + idx_p[1], struct.pack('<h', idx))
        e.pop_ret(12, sp)

    def _cast(self, e):
        self.calls.append(['cast', e.arg(8) & 0xFF])  # (spell, 0, 1, var)
        e.pop_ret(10)

    def _textid(self, seg, off):
        return self.texts.get(self._pstr(seg, off), -1)

    def _mmsg(self, e):
        self.calls.append(['mmsg', self.member(e.arg(10)), self._textid(e.arg(6), e.arg(4)), e.arg(2) & 0xFF,
                           e.arg(0) & 0xFF])
        e.pop_ret(12)

    def _msg(self, e):
        self.calls.append(['msg', self._textid(e.arg(2), e.arg(0))])
        e.pop_ret(4)

    def _redraw(self, e):
        if self.case['op'] == 'rest':
            self.calls.append(['redraw'])
            e.pop_ret(4)
            return
        self.calls.append(['partyredraw', self.member(e.arg(2))])
        e.pop_ret(4)

    def _dlist(self, e):
        cur = (e.arg(18), e.arg(16))
        out = []
        while cur != (0, 0):
            lin = cur[0] * 16 + cur[1]
            b = e.rb(lin, 0x2E)
            txt, flag = b[:b[0] + 1], b[0x29]
            if txt == b'\x01 ':
                ent = ['blank']
            elif txt in self.names:
                ent = ['name', self.names.index(txt)]
            elif txt == self.none:
                ent = ['none']
            elif txt[1:2] == b' ' and txt[2:3] == b'E':
                ent = ['effect', int(txt[3:].decode())]
            else:
                ent = ['?', txt.hex()]
            out.append(ent + [flag])
            cur = struct.unpack_from('<HH', b, 0x2A)[::-1]
        self.calls.append(['dlist', out])
        e.pop_ret(36, 0)

    def _free(self, e):
        item = (e.arg(2), e.arg(0))
        mi = self.member(e.arg(6))
        self.calls.append(['free', mi, self.itemid[item]])
        m = self.members[mi][0] * 16
        prev, cur = m + ITEM_HEAD - ITEM_NEXT, struct.unpack('<HH', e.rb(m + ITEM_HEAD, 4))
        while cur != (0, 0):
            o, s = cur
            if (s, o) == item:
                e.wb(prev + ITEM_NEXT, e.rb(s * 16 + o + ITEM_NEXT, 4))
                e.wb(s * 16 + o + ITEM_NEXT, bytes(4))
                break
            prev = s * 16 + o
            cur = struct.unpack('<HH', e.rb(prev + ITEM_NEXT, 4))
        e.pop_ret(8)

    def _spend2(self, e):
        self.calls.append(['spend', self.member(e.arg(8)), self.itemid[(e.arg(4), e.arg(2))], e.arg(0) & 0xFF])

    def _f1276(self, e):
        self.calls.append(['f1276'])
        e.pop_ret(6, self.case.get('f1276', 0))

    def _msub(self, name):
        def f(e):
            if self.case['op'] != 'magic':
                return
            self.calls.append([name])
            e.pop_ret(0)
        return f

    def _prest(self, e):
        if self.case['op'] != 'magic':
            return
        self.calls.append(['preprest'])
        e.wb(e.arg(2) * 16 + e.arg(0), [self.case.get('ends', 0)])
        e.pop_ret(4)

    # ---- cases ----
    def setup(self, c):
        super().setup(c)
        e = self.e
        self.list_i = 0
        self.names = []
        for i, m in enumerate(self.members):
            nm = b'\x02M' + bytes([0x30 + i])
            self.names.append(nm)
            if c['op'] != 'rest':
                e.wb(m[0] * 16, nm)
        if c['op'] in ('display', 'scrolls'):  # made-up names (the spell names end where the spell table starts)
            for i in range(1, 128):
                e.wb(e.ds(0x4061 + 38 * i), b'\x04E%03d' % i)
            for i in range(0, 127):
                e.wb(e.ds(0x53CD + 35 * i), b'\x04S%03d' % i)
            for lv in range(0, 10):
                e.wb(e.ds(0xAAC + 41 * lv), b'\x02H%d' % lv)
        for t_, v in c.get('types', {}).items():
            e.set_dsb(0x94D6 + 16 * int(t_), v)
        # the items' other bytes (type, name code, +0x35) and the current member
        for i, p in enumerate(c['party']):
            cur = struct.unpack('<HH', e.rb(self.members[i][0] * 16 + ITEM_HEAD, 4))
            for it in p['items']:
                o, s = cur
                for k, v in it.get('b', {}).items():
                    e.wb(s * 16 + o + int(k, 16), [v])
                cur = struct.unpack('<HH', e.rb(s * 16 + o + ITEM_NEXT, 4))
        if self.members:
            e.set_dsptr(0x9CEE, self.members[c.get('cur', 0)])

    def items(self, mi):
        e = self.e
        out = []
        cur = struct.unpack('<HH', e.rb(self.members[mi][0] * 16 + ITEM_HEAD, 4))
        while cur != (0, 0):
            o, s = cur
            b = e.rb(s * 16 + o, 0x40)
            out.append([self.itemid[(s, o)], b[0x2F], b[0x35]] + list(b[0x3C:0x3F]))
            cur = struct.unpack_from('<HH', b, ITEM_NEXT)
        return out

    def order(self):
        e = self.e
        out = []
        cur = e.dsptr(0x9CF2)
        while cur != (0, 0) and len(out) < 9:
            out.append(self.member(cur[0]))
            o, s = struct.unpack('<HH', e.rb(cur[0] * 16 + cur[1] + NEXT, 4))
            cur = (s, o)
        return out

    def run(self, c):
        if c['op'] == 'rest':
            out = super().run(c)
            out['items'] = [self.items(i) for i in range(len(self.members))]
            return out
        self.setup(c)
        e = self.e
        op = c['op']
        var = e.alloc(2)
        if op == 'line':
            ax, _ = e.call(ROUT[op], [c['highlight']])
        elif op == 'magic':
            ax, _ = e.call(ROUT[op], [var[0], var[1]])
            ax = e.rb(var[0] * 16, 1)[0]
        elif op == 'scrolls':
            ax, _ = e.call(ROUT[op], [c['mode']])
        elif op == 'spend':
            m = self.members[c.get('cur', 0)]
            it = [k for k, v in self.itemid.items() if v == c['item'] and self.member(self._owner(k)) == c.get('cur', 0)]
            ax, _ = e.call(ROUT[op], [m[0], m[1], it[0][0], it[0][1], c['spell']])
        else:
            ax, _ = e.call(ROUT[op])
        out = dict(c)
        st = {'order': self.order(), 'cur': self.member(e.dsptr(0x9CEE)[0]) if self.members else -1, 'party': []}
        for i in range(len(self.members)):
            r = e.rb(self.members[i][0] * 16, REC)
            st['party'].append({'memorised': r[0x1E:0x1E + 141].hex(), 'items': self.items(i)})
        if op == 'scrolls':
            n = e.dsb(0x8510)
            st['ids'] = [e.dsb(0x83BF + i) for i in range(n)]
            st['rowitems'] = []
            for i in range(n):
                o, s = struct.unpack('<HH', e.rb(e.ds(0x844C + 4 * i), 4))
                st['rowitems'].append(self.itemid.get((s, o), -1))
            nodes = []
            cur = e.dsptr(0x832E)
            while cur != (0, 0) and len(nodes) < 200:
                b = e.rb(cur[0] * 16 + cur[1], 0x2E)
                txt = b[1:b[0] + 1]
                nodes.append([b[0x29], txt.decode('latin-1')])
                o, s = struct.unpack_from('<HH', b, 0x2A)
                cur = (s, o)
            st['nodes'] = nodes
        out['after'] = st
        out['result'] = ax & 0xFF
        out['calls'] = self.calls
        return out

    def _owner(self, item):
        for i, m in enumerate(self.members):
            cur = struct.unpack('<HH', self.e.rb(m[0] * 16 + ITEM_HEAD, 4))
            while cur != (0, 0):
                o, s = cur
                if (s, o) == item:
                    return m[0]
                cur = struct.unpack('<HH', self.e.rb(s * 16 + o + ITEM_NEXT, 4))
        return -1


# ---- case makers ----
SPELLS = list(range(1, 127))


def mkparty(rng, n, spells=True):
    out = []
    for _ in range(n):
        rec = {'1ee': rng.choice([1, 1, 1, 1, 0]), '1ed': rng.choice([0, 0, 0, 0, 1])}
        if spells:
            for i in range(141):
                if rng.random() < 0.06:
                    rec['%x' % (0x1E + i)] = rng.choice(SPELLS) | (0x80 if rng.random() < 0.3 else 0)
            for i in range(1, 127):
                if rng.random() < 0.15:
                    rec['%x' % (0xB2 + i)] = 1
            for cls in range(3):
                if rng.random() < 0.7:
                    for lv in range(1, 10):
                        if rng.random() < 0.6:
                            rec['%x' % (0x17C + 9 * cls + lv)] = rng.choice([1, 1, 2, 3, 5, 12, 120])
        effs = [(rng.choice([1, 2, 3, 4, 10, 16, 18, 41, 63, 64, 89, 126, rng.randrange(1, 256)]), 5)
                for _ in range(rng.choice([0, 0, 1, 2, 4]))]
        items = []
        for _ in range(rng.choice([0, 1, 2, 3, 4])):
            sc = [rng.choice([0, 0x80, rng.choice(SPELLS), rng.choice(SPELLS) | 0x80]) for _ in range(3)]
            typ = rng.choice([0x27, 0x28, 0x27, 0x10])
            items.append({'readable': typ in (0x27, 0x28), 'scroll': sc,  # as tpov_00bb:6c36 reads the type
                          'b': {'2e': typ, '2f': rng.choice([100, 101, 102, 99, 0xD3]),
                                '35': rng.choice([0, 0, 0, 0, 1, 4, 0x10])}})
        out.append({'rec': rec, 'effects': effs, 'items': items})
    return out


def common(rng, op, n):
    g = {'1f': n, '2a': rng.choice([0, 1, 1, 6]), '2b': rng.choice([0, 50, 100, 120])}
    if rng.random() < 0.15:
        g['1'] = rng.choice([1, 2, 3])
    return {'op': op, 'g': g, 'party': mkparty(rng, n), 'ds': {'%x' % base.MODE: 2}, 'rest': [0] * 7,
            'healTicks': 0, 'interval': 0, 'flags': [0] * 72, 'timers': [0] * n, 'heal': [0] * n, 'dice': [50],
            'keys': [], 'stop': [rng.choice([0, 1]) for _ in range(4)], 'menu': 1, 'cur': rng.randrange(n)}


def lists(rng, n):
    out = []
    for i in range(n):
        more = rng.choice([0, 1] if i == 0 else [0, 1, 1, 1])
        sp = rng.choice(SPELLS) if more and rng.random() < 0.75 else 0
        out.append([sp, more, rng.choice([-1, -2, 0, 1, 3])])
    return out


def picks(rng, words, ext_keys, n):
    return [[rng.choice(ext_keys), 1] if rng.random() < 0.3 else [rng.choice(words), 0] for _ in range(n)]


def make(rng, op):
    n = rng.randrange(1, 9) if op in ('moveup', 'movedown', 'order', 'display') else rng.randrange(1, 4)
    c = common(rng, op, n)
    if op == 'order':
        c['picks'] = picks(rng, [0, 1, 0, 1, 2], [0x48, 0x50, 0x48, 0x50, 0x3B, 0x1B], rng.randrange(1, 14))
        c['exit'] = 2
    elif op == 'line':
        c['highlight'] = rng.choice([0, 1, 2, 3, 4, 5, 6, 2, 3, 4])
        c['rest'] = [0, rng.randrange(10), rng.randrange(6), rng.randrange(24), rng.choice([0, 1, 9, 10, 99, 300]),
                     0, 0]
        if rng.random() < 0.2:
            c['rest'][1], c['rest'][2] = rng.randrange(0x10000), rng.randrange(0x10000)
    elif op in ('cast', 'memorize', 'scribe'):
        c['lists'] = lists(rng, rng.randrange(1, 9))
        p = c['party'][c['cur']]
        if op == 'memorize':  # mostly spells of the book, the first list (pending) mostly answered No
            pool = [int(k, 16) - 0xB2 for k in p['rec'] if 0xB3 <= int(k, 16) <= 0xB2 + 126]
            p['rec']['1ed'], p['rec']['1ee'] = rng.choice([0, 0, 0, 1]), rng.choice([1, 1, 1, 0])
            if rng.random() < 0.7:
                c['lists'][0][0] = 0
        else:
            pool = [b & 0x7F for it in p['items'] for b in it['scroll'] if b & 0x7F]
        for li in c['lists'][1:]:
            if li[0] and pool and rng.random() < 0.7:
                li[0] = rng.choice(pool)
    elif op == 'magic':
        c['picks'] = picks(rng, [0, 1, 2, 3, 4, 5, 9], [0x3B, 0x1B, 0x48], rng.randrange(1, 8))
        c['exit'] = 5
        c['ends'] = rng.choice([0, 0, 1])
    elif op == 'scrolls':
        c['mode'] = rng.choice([3, 6])
        c['types'] = {str(t): rng.choice([0, 0, 0x0C]) for t in (0x27, 0x28)}
        c['f1276'] = rng.choice([0, 0, 1])
        its = c['party'][c['cur']]['items']
        while len(its) < 2:
            its.append({'readable': True, 'scroll': [rng.choice(SPELLS) | rng.choice([0, 0x80]) for _ in range(3)],
                        'b': {'2e': rng.choice([0x27, 0x28]), '2f': 100, '35': rng.choice([0, 0, 2])}})
        if rng.random() < 0.3:
            c['party'][c['cur']]['effects'].append((0x10, 5))
    elif op == 'spend':
        cur = c['cur']
        its = c['party'][cur]['items']
        if not its:
            its.append({'readable': True, 'scroll': [5, 6, 5], 'b': {'2e': 0x27, '2f': 100}})
        c['item'] = rng.randrange(len(its))
        sc = its[c['item']]['scroll']
        c['spell'] = rng.choice([s & 0x7F for s in sc] + [rng.choice(SPELLS)])
    return c


def rest_case(rng):
    c = base.rest_case(rng)
    for p in c['party']:
        for it in p['items']:
            it['b'] = {'2e': 0x27, '2f': rng.choice([100, 101, 102, 99])}
            if rng.random() < 0.5:
                it['scroll'] = [rng.randrange(0x81, 0xFF) if rng.random() < 0.6 else rng.randrange(0, 127)
                                for _ in range(3)]
    return c


OPS = ['moveup', 'movedown', 'order', 'line', 'slots', 'cast', 'memorize', 'scribe', 'display', 'magic', 'scrolls',
       'spend', 'rest']


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 1300
    rng = random.Random(1762)
    o = MagicOracle(gamedir)
    cases = []
    for i in range(n):
        op = OPS[i % len(OPS)]
        c = rest_case(rng) if op == 'rest' else make(rng, op)
        cases.append(o.run(c))
    json.dump({'levels': o.levels, 'classes': o.classes, 'cases': cases}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
