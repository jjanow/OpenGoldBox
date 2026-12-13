#!/usr/bin/env python3
"""Pools of Darkness v1.10: the player's turn menu tpov_005f:09c4 (OVR 0x8C2E) run whole under unicorn (por_emu.py)
on made-up fights, with its own routines real: the menu line :0de4, the speed menu :15d0 and "make quick" :16bd; and
the Move's undo :111a (nested in the Move :11d4) called on a made-up frame. For GoldBox.Core's PodFightMenuProgramTests
(docs/re/pod-combat.md section 6, "Turn menu").

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_fight_menu_oracle.py GAMEDIR [N, default 900] > fight-menu.json

menu cases: 1..5 creatures (510-byte records linked at +0x1E3 from DS:9CF2, combat records of 0x16 bytes at +0x1E7)
with random bytes the menu reads (in play +0x1EE, the memorised spells +0x1E.., items +0x1A6, NPC +0x147, side
+0x1EF, quick +0x1F0; combat +0 spell begun, +1 may cast, +3 initiative, +5 movement, +9 target, +0x10 turned), the
turn order DS:AEED + 4k with DS:B011 on the creature, DS:AEDA (quick magic), DS:C592, the globals' bytes 1 and 0x11.
Trapped and logged, each with its arguments: every routine out of the unit and the Move :11d4; the menu routine
tpov_0108:1009 answers the case's keys in turn (DS:AAE6 set for an extended one) and the case ends when they run out
(or the routine returns); tpov_0108:00ab logs the words offered. Out: the log, every creature's +0x1F0, combat
record and target, the turn order, DS:B011 / AEDA / AEEF / AAE5 and the globals' bytes 1 and 0x11.

undo cases: :111a on a frame holding the saved movement, facing and square; tpov_0135:122b (the creature put back)
answers the case's value. Out: the log, combat +5 / +8, the done byte, the key [bp-7].

Nothing from the game is stored: the inputs are random, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import PodEmu  # noqa: E402

REC, CREC = 0x1FE, 0x16
LIST, GLOBALS, TABLE, SLOT, TMP, MAGIC, C592, AEEF, AAE5, AAE6 = (0x9CF2, 0x87F8, 0xAEED, 0xB011, 0xB16D, 0xAEDA,
                                                                  0xC592, 0xAEEF, 0xAAE5, 0xAAE6)
STACKSEG = 0x2000


class Stop(Exception):
    pass


class Oracle:
    def __init__(self, gamedir):
        self.p = p = PodEmu(gamedir)
        self.e = e = p.e
        self.ds0 = e.rb(e.ds(0), 0x10000)

        def t(where, fn):
            n = p.retf_size(where)
            p.trap(where, lambda e: fn(e, n))

        def plain(where, tag, ax=None, args=()):
            t(where, lambda e, n: (self.log.append([tag] + [a(e) for a in args]),
                                   e.pop_ret(n, ax(e) if callable(ax) else ax)))

        who = lambda k: (lambda e: self.who(e.arg(k + 2), e.arg(k)))  # noqa: E731
        word = lambda k: (lambda e: e.arg(k) & 0xFF)  # noqa: E731
        # done pointers: the routine writes the case's answer through them
        for where, tag, at, extra in [('tpov_00a1:3713', 'aim', 4, [word(8), word(10), word(12), word(14), who(16)]),
                                      ('tpov_00aa:1067', 'use', 0, []), ('tpov_00aa:0c9d', 'view', 0, []),
                                      ('tpov_00a1:24cd', 'cast', 0, [word(4), word(6)]),
                                      ('tpov_005f:11d4', 'move', 0, [who(4)]),
                                      ('tpov_00bb:121c', 'spellnow', 0, [word(4), word(6), word(8)])]:
            t(where, self._done(tag, at, extra))
        plain('tpov_00ec:2cf6', 'end', 1, [who(0)])
        plain('tpov_00ec:2d45', 'guard', 1, [who(0)])
        plain('tpov_0102:1276', 'level', lambda e: self.case['levels'][1 if e.arg(0) & 0xFF == 3 else 0],
              [who(2), word(0)])
        plain('tpov_00ec:3280', 'ranged', lambda e: self.case['ranged'], [who(0)])
        plain('tpov_00ec:32c3', 'thrown', lambda e: self.case['thrown'], [who(0)])
        plain('tpov_00ec:33e6', 'bandage', lambda e: self.case['bandage'], [word(0)])
        plain('tpov_00a1:0e67', 'recount', None, [who(0)])
        plain('tpov_00ec:324c', 'redraw')
        plain('tpov_00a1:10d8', 'turn', None, [who(0)])
        plain('tpov_0108:167d', 'viewnow')
        plain('root:6a11', 'flush')
        plain('root:76ac', 'pause', None, [lambda e: e.arg(0)])
        plain('tpov_0062:000f', 'ai', None, [who(0)])
        plain('tpov_00ec:1aac', 'line', None, [self._text])
        plain('tpov_00a1:3d7e', 'gods', lambda e: self.case['gods'])
        plain('tpov_0135:141f', 'panel', None, [who(4), word(2), word(0)])
        plain('tpov_00ec:0c95', 'show', None, [who(0)])
        plain('root:1637', 'row', None, [word(6), word(4), word(2), word(0)])
        t('tpov_0108:00ab', self._offer)
        t('tpov_0108:1009', self._menu)
        # the undo's calls
        plain('tpov_0135:0d1a', 'icon', 0x77, [who(0)])
        plain('tpov_0135:067c', 'iconoff', None, [word(4), word(2), word(0)])
        plain('tpov_0135:122b', 'place', lambda e: self.case['place'], [who(6), word(4), word(2), word(0)])
        plain('tpov_0135:0ca2', 'x', lambda e: self.case['now'][0], [who(0)])
        plain('tpov_0135:0cca', 'y', lambda e: self.case['now'][1], [who(0)])
        plain('tpov_0135:0a4d', 'scroll', None, [word(6), word(4), word(2), word(0)])

    # ---- traps ----
    def who(self, seg, off):
        if (seg, off) == (0, 0):
            return -1
        for i, r in enumerate(self.recs):
            if r == (seg, off):
                return i
        return -2

    def _text(self, e):
        """The line's source (no game text is kept): a DS offset, or the CS string it was copied from."""
        seg, off = e.arg(2), e.arg(0)
        if seg == e.dseg:
            return 'ds:%04X' % off
        lin = self.p.linear('tpov_005f:09b2')
        n = e.rb(lin)[0] + 1
        if e.rb(seg * 16 + off, n) == e.rb(lin, n):
            return 'tpov_005f:09b2'
        return '?'

    def _done(self, tag, at, extra):
        def f(e, n):
            self.log.append([tag] + [a(e) for a in extra])
            k = self.dones
            self.dones += 1
            v = self.case['dones'][k % len(self.case['dones'])]
            e.wb(e.arg(at + 2) * 16 + e.arg(at), [v])
            e.pop_ret(n)
        return f

    def _offer(self, e, n):
        word = e.arg(4) & 0xFF
        self.offered.append(word)
        lin = e.arg(2) * 16 + e.arg(0)
        e.wb(lin, [(e.rb(lin)[0] + 1) & 0xFF])
        e.pop_ret(n)

    def _menu(self, e, n):
        words = e.arg(4)
        self.log.append(['menu', 'main' if words == 0x2F8C else 'speed' if words == 0x2F11 else words,
                         e.arg(2) & 0xFF, e.arg(0) & 0xFF, self.offered])
        self.offered = []
        if self.keys >= len(self.case['keys']):
            self.stopped = True
            e.uc.emu_stop()
            return
        key, ext = self.case['keys'][self.keys]
        self.keys += 1
        e.set_dsb(AAE6, ext)
        e.pop_ret(n, key)

    # ---- cases ----
    def _setup(self, case):
        e = self.e
        e.wb(e.ds(0), self.ds0)
        e.reset_heap()
        self.case, self.log, self.offered, self.keys, self.dones, self.stopped = case, [], [], 0, 0, False
        self.recs, self.crecs = [], []
        for c in case['creatures']:
            rp = e.alloc(REC)
            cp = e.alloc(CREC)
            base = rp[0] * 16
            e.wb(base + 0x1E7, struct.pack('<HH', cp[1], cp[0]))
            for off, v in c['bytes']:
                e.wb(base + off, [v])
            e.wb(cp[0] * 16, bytes(c['combat']))
            self.recs.append(rp)
            self.crecs.append(cp)
        for i, rp in enumerate(self.recs):
            nxt = self.recs[i + 1] if i + 1 < len(self.recs) else (0, 0)
            e.wb(rp[0] * 16 + 0x1E3, struct.pack('<HH', nxt[1], nxt[0]))
        e.set_dsptr(LIST, self.recs[0] if self.recs else (0, 0))
        for i, c in enumerate(case['creatures']):
            tgt = c['target']
            e.wb(self.crecs[i][0] * 16 + 9, struct.pack('<HH', *((self.recs[tgt][1], self.recs[tgt][0])
                                                                 if tgt >= 0 else (0, 0))))

    def run_menu(self, case):
        e = self._setup(case) or self.e
        for k in range(0x49):  # slots 0..0x48; DS:B011 follows
            e.wb(e.ds(TABLE + 4 * k), bytes(4))
        for k, i in enumerate(case['order']):
            e.wb(e.ds(TABLE + 4 * (k + 1)), struct.pack('<HH', self.recs[i][1], self.recs[i][0]))
        e.set_dsb(SLOT, case['slot'])
        e.set_dsb(MAGIC, case['magic'])
        e.set_dsb(C592, case['c592'])
        e.set_dsb(AEEF, 0)
        e.set_dsb(AAE5, 0)
        gs, go = e.dsptr(GLOBALS)
        g = gs * 16 + go
        e.wb(g + 1, [case['g01']])
        e.wb(g + 0x11, [case['g11']])
        me = self.recs[case['me']]
        out = dict(case)
        try:
            e.call(self.p.ovr('tpov_005f:09c4'), args=(me[0], me[1]), limit=20_000_000)
            ended = 'returned'
        except Exception as ex:  # noqa: BLE001
            if not self.stopped:
                out['out'] = {'error': str(ex).split(' at ')[0], 'log': self.log}
                return out
            ended = 'stopped'
        order = []
        for k in range(1, 0x49):
            o, s = struct.unpack('<HH', e.rb(e.ds(TABLE + 4 * k), 4))
            if (s, o) == (0, 0):
                break
            order.append(self.who(s, o))
        creatures = []
        for i, rp in enumerate(self.recs):
            cl = self.crecs[i][0] * 16
            o, s = struct.unpack('<HH', e.rb(cl + 9, 4))
            creatures.append({'quick': e.rb(rp[0] * 16 + 0x1F0)[0], 'combat': list(e.rb(cl, CREC)),
                              'target': self.who(s, o)})
        out['out'] = {'log': self.log, 'ended': ended, 'creatures': creatures, 'order': order,
                      'slot': e.dsb(SLOT), 'magic': e.dsb(MAGIC), 'aeef': e.dsb(AEEF), 'aae5': e.dsb(AAE5),
                      'g01': e.rb(g + 1)[0], 'g11': e.rb(g + 0x11)[0]}
        return out

    def run_undo(self, case):
        e = self.e
        self._setup(case)
        frame = 0xE000
        ss = STACKSEG * 16
        done = e.alloc(2)
        me = self.recs[0]
        e.wb(ss + frame - 7, bytes(7))
        e.wb(ss + frame - 1, [case['saved_move']])
        e.wb(ss + frame - 2, [case['saved_facing']])
        e.wb(ss + frame - 3, [case['start'][0]])
        e.wb(ss + frame - 4, [case['start'][1]])
        e.wb(ss + frame + 6, struct.pack('<HHHH', done[1], done[0], me[1], me[0]))
        e.wb(done[0] * 16, [case['done_before']])
        out = dict(case)
        e.call(self.p.ovr('tpov_005f:111a'), args=(frame,), limit=1_000_000, sp=0xD000)
        cl = self.crecs[0][0] * 16
        out['out'] = {'log': self.log, 'move': e.rb(cl + 5)[0], 'facing': e.rb(cl + 8)[0],
                      'done': e.rb(done[0] * 16)[0], 'key': e.rb(ss + frame - 7)[0]}
        return out


def creature(rng, n, menu):
    b = [(0x1EE, 0 if rng.random() < 0.05 else 1), (0x1A6, rng.choice([0, 0, 1, 5])),
         (0x147, rng.choice([0, 0, 0x80, 0x7F, 0xFF])), (0x1EF, rng.choice([0, 0, 1])),
         (0x1F0, rng.choice([0, 1, 1, 0xFF]))]
    if menu:
        for _ in range(rng.choice([0, 0, 1, 2])):
            b.append((0x1E + rng.choice([0, 1, 0x4A, 0x4B, 0x8B, 0x8C, 0x8D, rng.randrange(0x8E)]),
                      rng.choice([1, 0x80, 0x81, 2])))
    combat = [0] * CREC
    combat[0] = rng.choice([3, 0x41]) if rng.random() < 0.08 else 0
    combat[1] = rng.choice([0, 1, 1])
    combat[3] = rng.choice([rng.randrange(1, 21), 0x14, 0])
    combat[5] = rng.choice([0, 1, 2, 12, 24])
    combat[0x10] = rng.choice([0, 0, 1, 2, 5])
    for k in (2, 4, 6, 7, 8, 0xD, 0xF, 0x12):
        combat[k] = rng.choice([0, 0, rng.randrange(256)])
    tgt = rng.choice([-1, -1] + list(range(n)))
    return {'bytes': b, 'combat': combat, 'target': tgt}


def menu_key(rng):
    r = rng.random()
    if r < 0.55:
        return [rng.choice(range(12)), 0]
    if r < 0.6:
        return [rng.choice([0xC, 0x20, 0x41, 0xFF]), 0]
    return [rng.choice([0x10, 0x13, 0x1E, 0x20, 0x2D, 0x32, 0x32, 0x48, 0x01, 0x1B]), 1]


def menu_case(rng):
    n = rng.randint(1, 5)
    cs = [creature(rng, n, True) for _ in range(n)]
    me = rng.randrange(n)
    order = list(range(n))
    rng.shuffle(order)
    if rng.random() < 0.15:
        order += [rng.randrange(n) for _ in range(rng.choice([1, 3, 0x48 - n]))]
    order = order[:0x48]
    slot = order.index(me) + 1 if rng.random() < 0.9 else rng.randint(1, len(order))
    keys = []
    for _ in range(rng.choice([1, 2, 3, 4, 6, 8])):
        k = menu_key(rng)
        keys.append(k)
        if k == [10, 0]:  # the speed menu's picks
            for _ in range(rng.choice([1, 2, 3, 5])):
                keys.append(rng.choice([[0, 0], [1, 0], [1, 0], [2, 0], [5, 0], [1, 1], [0x48, 1]]))
    return {'creatures': cs, 'me': me, 'order': order, 'slot': slot, 'magic': rng.choice([0, 1]),
            'c592': rng.choice([0, 1, 2, 3, 6]), 'g01': rng.choice([0, 0, 0, 1]),
            'g11': rng.choice([0, 1, 4, 8, 9, 9, 10, 0xFF]), 'levels': [rng.choice([0, 0, 1, 5, 0x80]),
                                                                        rng.choice([0, 2, 3, 7, 0x80])],
            'ranged': rng.choice([0, 0, 1]), 'thrown': rng.choice([0, 1]), 'bandage': rng.choice([0, 0, 1]),
            'gods': rng.choice([0, 1]), 'keys': keys, 'dones': [rng.choice([0, 0, 1]) for _ in range(4)]}


def undo_case(rng):
    return {'creatures': [creature(rng, 1, False)], 'saved_move': rng.randrange(256),
            'saved_facing': rng.randrange(8) if rng.random() < 0.9 else rng.randrange(256),
            'start': [rng.randrange(50), rng.randrange(25)], 'now': [rng.randrange(50), rng.randrange(25)],
            'place': rng.choice([0, 1, 1, 2]), 'done_before': rng.choice([0, 1])}


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 900
    o = Oracle(gamedir)
    rng = random.Random(0x5F09C4)
    menu = [o.run_menu(menu_case(rng)) for _ in range(n)]
    undo = [o.run_undo(undo_case(rng)) for _ in range(max(n // 4, 50))]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR',
               'routines': ['tpov_005f:09c4', 'tpov_005f:0de4', 'tpov_005f:15d0', 'tpov_005f:16bd', 'tpov_005f:111a'],
               'menu': menu, 'undo': undo}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
