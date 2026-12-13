#!/usr/bin/env python3
"""Pools of Darkness v1.10: run the camp's rest unit tpov_00b2 under unicorn on made-up parties.

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_camp_oracle.py GAMEDIR [N] > camp_rest.json

Routines (docs/re/pod-camp.md):
  clock  tpov_00b2:02e7 (unit, count): the game clock (global bytes 4..10) advanced with its carry :01e9, then the
         effect timeout :0000 (unit, count).
  dec    tpov_00b2:038a (unit, count): the rest time DS:AE65 lowered, with the carry :02b5.
  rest   tpov_00b2:0b81 (display): the rest loop, with the heal tick :0705, the preparation ticks :09d8 / :0a8f and
         the finishing steps :07c4 / :08a2.
  magic  the camp unit tpov_006b's spell bookkeeping on the first member (also the current one, DS:9CEE):
         prepmin :0000 (preparation minutes, record 0xAB), clear :0165 (Memorize's No), clearscroll :01a9,
         slotsleft :025f (var count, class, level), sort :086a, preprest :07c0 (the rest for preparation, display on;
         the redraw tpov_00ec:301c trapped).
  menus  the rest-time menu tpov_00b2:05f1, the game speed menu tpov_006b:15fa (global 0x11) and the difficulty
         menu :156e (global 0x26), the picks of the menu tpov_0108:1009 (with DS:AAE6, the extended-key flag) given
         by the case; the list builder tpov_0108:00ab, the window :00cb, the portrait tpov_00ec:0987 and the hot key
         tpov_00aa:2f7b trapped.
  fix    PoD's FIX tpov_006b:26f2 (var interrupted) whole, with its rests run for real; trapped: the effect test
         tpov_00ec:27c1 (the member's list), the spell dispatcher [DS:ACD6] (Restoration: one level back on the first
         drained class, the seam's model), the remove-curse routine tpov_00bb:3336 (logged), tpov_00e2:186e
         (logged), the member messages tpov_00ec:1b08 (logged by which of FIX's seven texts), the heal
         tpov_00e2:212c (answer from the case; HP + n up to the maximum when it heals).
  camp   the camp menu tpov_006b:2829 (var ended): its commands Magic :10ac, Rest :07c0, Fix :26f2 and Alter :172b
         stubbed (each sets the var from the case), Save tpov_006e:2989, View tpov_00aa:0c9d, the quit root 0670:0000
         logged; alter: the Alter menu :172b with Order :1445, Speed :15fa and Difficulty :156e stubbed, the drop
         tpov_0075:23ca and tpov_0075:3d36 logged; check: tpov_006b:03be (activity) on the current character.

Trapped (logged, answered from the case): the heal tpov_00e2:212c (per member), the dice tpov_00e2:1374, the
effect removal tpov_00e2:0104 (the record is taken off its list here, as the C# seam does), the scroll test tpov_00bb:6c36
(the case's flag per item), the scroll spend tpov_00bb:6c6b (the byte holding the spell cleared), the spell
message tpov_00bb:6cf9, the party redraw tpov_00ec:07c0, the pause tpov_00ec:1bef, the rest-time display :04fd,
the rest-time menu :05f1, the key test root 0670:0277, the stop question tpov_0108:2254 and the root text and
window routines 047F:0354 / 0D1A / 0F07 / 0F9D. The root string routines (0825:xxxx) run.

Output: JSON {"levels": [...], "cases": [...]}: each case's inputs and the program's state after it and its log.
Nothing from the game is stored but the spell classes and levels DS:651A / 651B + 16 id (numbers).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

UNIT = 0x2780D
CLOCK, DEC, REST = UNIT + 0x2E7, UNIT + 0x38A, UNIT + 0xB81
SHOW, MENU = UNIT + 0x4FD, UNIT + 0x5F1
CAMP = 0xDCC8                  # tpov_006b
MAGIC = {'prepmin': CAMP + 0x0000, 'clear': CAMP + 0x0165, 'clearscroll': CAMP + 0x01A9, 'slotsleft': CAMP + 0x025F,
         'sort': CAMP + 0x086A, 'preprest': CAMP + 0x07C0}
FIX_ROUTINE = CAMP + 0x26F2
FIX_TEXTS = [0x203F, 0x2049, 0x2062, 0x2070, 0x2085, 0x20A3, 0x20BA]
MENUS = {'restmenu': UNIT + 0x5F1, 'speed': CAMP + 0x15FA, 'difficulty': CAMP + 0x156E, 'alter': CAMP + 0x172B}
CAMPMENU, CHECK = CAMP + 0x2829, CAMP + 0x03BE
# camp-menu commands run as stubs in the 'camp' and 'alter' cases: name -> (OVR offset, retf bytes, var arg)
SUBS = {'magic': (CAMP + 0x10AC, 4, True), 'preprest': (CAMP + 0x07C0, 4, True), 'fixcmd': (CAMP + 0x26F2, 4, True),
        'altermenu': (CAMP + 0x172B, 0, False), 'order': (CAMP + 0x1445, 0, False),
        'speedmenu': (CAMP + 0x15FA, 0, False), 'diffmenu': (CAMP + 0x156E, 0, False)}
REC, NEXT, EFF_HEAD, ITEM_HEAD, ITEM_NEXT = 0x200, 0x1E3, 0x143, 0x1A7, 0x2A
GLOBAL = 0x400
REST_TIME, TIMERS, HEAL, RESTING, INTERVAL, MODE, FIX, FLAGS, YEAR = (
    0xAE65, 0xAE72, 0xAE7B, 0xAE7D, 0x8812, 0x880C, 0xAE64, 0x82E5, 0x9CFE)
LIMITS = [10, 10, 6, 24, 30, 12, 100]
REC_SIZE = 0x1FE


def LINKS(i):
    return EFF_HEAD <= i < EFF_HEAD + 4 or ITEM_HEAD <= i < ITEM_HEAD + 4 or NEXT <= i < NEXT + 4


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class CampOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        t = e.trap_start
        t(0xE2, 0x7F, self._heal)
        t(0xE2, 0x4D, self._dice)
        t(0xE2, 0x2F, self._remove)
        t(0xBB, 0x3E, self._readable)
        t(0xBB, 0x43, self._spend)
        t(0xBB, 0x48, self._spellmsg)
        t(0xEC, 0x2F, self._log('redraw', 4))
        t(0xEC, 0x89, self._log('pause', 0))
        t(0x47F, 0x354, self._text)
        t(0x47F, 0xD1A, self._log('d1a', 0))
        t(0x47F, 0xF07, self._log('window', 8))
        t(0x47F, 0xF9D, self._log('f9d', 0))
        t(0x670, 0x277, self._key)
        t(0x108, 0x43, self._ask)
        e.trap_ovr(SHOW, self._show)
        t(0x108, 0x34, self._pick)
        t(0x108, 0x2F, self._log('menuwin', 2))
        t(0x108, 0x2A, self._listadd)
        t(0xEC, 0x34, self._log('portrait', 6))
        t(0xAA, 0x4D, self._hotkey)
        t(0xEC, 0xA7, self._hasfx)
        t(0x6E, 0x52, self._log('save', 4))
        t(0xAA, 0x39, self._log('view', 4))
        t(0x75, 0x34, self._log('drop', 0))
        t(0x75, 0x2F, self._log('alter3', 0))
        t(0xEC, 0xDE, self._log('ec_2ed1', 0))
        t(0x670, 0, self._log('quit', 2))
        t(0x108, 0x39, self._log('menuclose', 0))
        t(0x142, 0x217, self._log('title', 8))
        for name, (off, n, var) in SUBS.items():
            e.trap_ovr(off, self._sub(name, n, var))
        t(0xBB, 0x4D, self._uncurse)
        t(0xE2, 0x89, self._e2_186e)
        t(0xEC, 0x84, self._fixmsg)
        self.castseg = e.alloc(16)[0]
        e.wb(self.castseg * 16, b'\xcb')
        t(self.castseg, 0, self._cast)
        cs = e.unit_linear(CAMP)[0]
        self.fixtexts = []
        for off in FIX_TEXTS:  # PoD's FIX messages (compared, never stored)
            n = e.rb(cs + off)[0]
            self.fixtexts.append(e.rb(cs + off, n + 1))
        e.trap_ovr(MENU, self._menu)
        t(0xEC, 0xE3, self._log('redrawall', 0))
        self.levels = [e.dsb(0x651B + 16 * i) for i in range(128)]
        self.classes = [e.dsb(0x651A + 16 * i) for i in range(128)]

    # ---- traps ----
    def _log(self, name, n):
        def f(e):
            self.calls.append([name])
            e.pop_ret(n)
        return f

    def member(self, seg):
        return [m[0] for m in self.members].index(seg)

    def _heal(self, e):
        i = self.member(e.arg(6))
        n = e.arg(2) & 0xFF
        ans = self.case['heal'][i]
        self.calls.append(['heal', i] if self.case['op'] != 'fix' else ['heal', i, n])
        if ans:  # the seam's model: HP + n up to the maximum
            base = self.members[i][0] * 16
            hp, mx = e.rb(base + 0x1FC)[0], e.rb(base + 0xB2)[0]
            e.wb(base + 0x1FC, [min(hp + n, mx)])
        e.pop_ret(8, ans)

    def _hasfx(self, e):
        mi = self.member(e.arg(8))
        typ = e.arg(4) & 0xFF
        e.pop_ret(10, 1 if typ in self.effect_types(mi) else 0)

    def effect_types(self, mi):
        e = self.e
        out = []
        cur = struct.unpack('<HH', e.rb(self.members[mi][0] * 16 + EFF_HEAD, 4))
        while cur != (0, 0):
            o, s = cur
            out.append(e.rb(s * 16 + o)[0])
            cur = struct.unpack('<HH', e.rb(s * 16 + o + 5, 4))
        return out

    def _cast(self, e):
        rec = e.dsptr(0xAD3B)
        mi = self.member(rec[0])
        spell = e.dsb(0xA7D5)
        self.calls.append(['cast', mi, spell])
        base = self.members[mi][0] * 16
        for k in range(7):  # the seam's model of Restoration: one level back on the first drained class
            cur, hi = e.rb(base + 0x151 + k)[0], e.rb(base + 0x15F + k)[0]
            if cur < hi:
                e.wb(base + 0x151 + k, [cur + 1])
                break
        e.pop_ret(0)

    def _uncurse(self, e):
        self.calls.append(['uncurse', self.member(e.dsptr(0xAD3B)[0])])
        e.pop_ret(0)

    def _e2_186e(self, e):
        self.calls.append(['recalc', self.member(e.arg(4)), e.arg(0) & 0xFF])
        e.pop_ret(6)

    def _fixmsg(self, e):
        who = self.member(e.arg(10))
        buf = e.rb(e.arg(6) * 16 + e.arg(4), 256)
        text = buf[:buf[0] + 1]
        kind = self.fixtexts.index(text) if text in self.fixtexts else -1
        self.calls.append(['fixmsg', who, kind])
        e.pop_ret(12)

    def _dice(self, e):
        self.calls.append(['dice', e.arg(2), e.arg(0)])
        v = self.case['dice'][self.dice_i % len(self.case['dice'])]
        self.dice_i += 1
        e.pop_ret(4, v)

    def _remove(self, e):
        eff = (e.arg(2), e.arg(0))
        mi = self.member(e.arg(8))
        typ = e.arg(4) & 0xFF
        if eff == (0, 0):  # by type: the first record of that type, if any
            cur = struct.unpack('<HH', e.rb(self.members[mi][0] * 16 + EFF_HEAD, 4))
            while cur != (0, 0):
                o, sg = cur
                if e.rb(sg * 16 + o)[0] == typ:
                    eff = (sg, o)
                    break
                cur = struct.unpack('<HH', e.rb(sg * 16 + o + 5, 4))
        self.calls.append(['remove', mi, self.effid.get(eff, -1), typ])
        if eff != (0, 0):
            self.detach(mi, eff)
        e.pop_ret(10)

    def _readable(self, e):
        item = (e.arg(2), e.arg(0))
        e.pop_ret(4, 1 if self.readable[item] else 0)

    def _spend(self, e):
        rec, item, sp = e.arg(8), (e.arg(4), e.arg(2)), e.arg(0) & 0xFF
        mi = self.member(rec)
        self.calls.append(['spend', mi, self.itemid[item], sp])
        base = item[0] * 16 + item[1]
        for k in range(3):
            b = e.rb(base + 0x3C + k)[0]
            if b & 0x7F == sp:
                e.wb(base + 0x3C + k, [0])
                break
        e.pop_ret(10)

    def _spellmsg(self, e):
        self.calls.append(['spellmsg', self.member(e.arg(8)), e.arg(0) & 0xFF])
        e.pop_ret(10)

    def _text(self, e):
        self.calls.append(['text'])
        e.pop_ret(12)

    def _key(self, e):
        k = self.case['keys'][self.key_i] if self.key_i < len(self.case['keys']) else 0
        self.key_i += 1
        e.pop_ret(0, k)

    def _ask(self, e):
        yes = self.case['stop'][self.ask_i % len(self.case['stop'])]
        self.ask_i += 1
        self.calls.append(['ask', yes])
        d = e.dsb(0x5362)
        e.pop_ret(6, d if yes else (d ^ 1))

    def _show(self, e):
        self.calls.append(['show', e.arg(0) & 0xFF] if self.case['op'] == 'restmenu' else ['show'])
        e.pop_ret(2)

    def _pick(self, e):
        seq = self.case.get('picks', [])
        al, ext = seq[self.pick_i] if self.pick_i < len(seq) else (self.case['exit'], 0)
        self.pick_i += 1
        if self.case['op'] in ('speed', 'camp') and not ext and al not in self.offered:
            al = self.case['exit']  # only the words on the menu can be picked
        self.offered = []
        self.calls.append(['pick', al, ext])
        e.set_dsb(0xAAE6, ext)
        e.pop_ret(12, al)

    def _listadd(self, e):
        self.calls.append(['item', e.arg(4) & 0xFF])
        self.offered.append(e.arg(4) & 0xFF)
        e.pop_ret(6)

    def _hotkey(self, e):
        self.calls.append(['hotkey', e.arg(0) & 0xFF])
        e.pop_ret(2)

    def _sub(self, name, n, var):
        def f(e):
            op = self.case['op']
            if not ((op == 'camp' and name in ('magic', 'preprest', 'fixcmd', 'altermenu')) or
                    (op == 'alter' and name in ('order', 'speedmenu', 'diffmenu'))):
                return  # run it
            self.calls.append([name])
            if var:  # the command's var flag (an interrupted rest ends the camp)
                ends = self.case.get('ends', {}).get(name, 0)
                e.wb(e.arg(2) * 16 + e.arg(0), [ends])
            e.pop_ret(n)
        return f

    def _menu(self, e):
        if self.case['op'] == 'restmenu':
            return  # run the menu itself
        self.calls.append(['menu'])
        e.pop_ret(0, self.case['menu'])

    # ---- state ----
    def detach(self, mi, eff):
        e = self.e
        m = self.members[mi][0] * 16
        prev = None
        cur = struct.unpack('<HH', e.rb(m + EFF_HEAD, 4))
        while cur != (0, 0):
            o, s = cur
            if (s, o) == eff:
                nxt = e.rb(s * 16 + o + 5, 4)
                if prev is None:
                    e.wb(m + EFF_HEAD, nxt)
                else:
                    e.wb(prev + 5, nxt)
                return
            prev = s * 16 + o
            cur = struct.unpack('<HH', e.rb(prev + 5, 4))

    def setup(self, c):
        e = self.e
        e.reset_heap()
        self.case = c
        self.calls, self.dice_i, self.key_i, self.ask_i, self.pick_i, self.offered = [], 0, 0, 0, 0, []
        g = bytearray(GLOBAL + 16)
        for k, v in c['g'].items():
            g[int(k, 16)] = v
        self.g = e.alloc(len(g))
        e.wb(self.g[0] * 16, g)
        e.set_dsptr(0x87F8, self.g)
        self.members, self.effid, self.itemid, self.readable, self.before = [], {}, {}, {}, []
        for p in c['party']:
            self.members.append(e.alloc(REC))
        for i, p in enumerate(c['party']):
            r = bytearray(REC)
            for k, v in p['rec'].items():
                r[int(k, 16)] = v
            nxt = self.members[i + 1] if i + 1 < len(self.members) else (0, 0)
            struct.pack_into('<HH', r, NEXT, nxt[1], nxt[0])
            effs = [e.alloc(16) for _ in p['effects']]
            for j, (typ, mins) in enumerate(p['effects']):
                n = effs[j + 1] if j + 1 < len(effs) else (0, 0)
                e.wb(effs[j][0] * 16, struct.pack('<BHBBHH', typ, mins, 0, 0, n[1], n[0]))
                self.effid[effs[j]] = j
            if effs:
                struct.pack_into('<HH', r, EFF_HEAD, 0, effs[0][0])
            items = [e.alloc(0x40) for _ in p['items']]
            for j, it in enumerate(p['items']):
                b = bytearray(0x40)
                n = items[j + 1] if j + 1 < len(items) else (0, 0)
                struct.pack_into('<HH', b, ITEM_NEXT, n[1], n[0])
                b[0x3C:0x3F] = bytes(it['scroll'])
                e.wb(items[j][0] * 16, b)
                self.itemid[items[j]] = j
                self.readable[items[j]] = it['readable']
            if items:
                struct.pack_into('<HH', r, ITEM_HEAD, 0, items[0][0])
            e.wb(self.members[i][0] * 16, r)
            self.before.append(bytes(r))
        e.set_dsptr(0x9CF2, self.members[0] if self.members else (0, 0))
        e.set_dsptr(0x9CEE, self.members[0] if self.members else (0, 0))
        for o in (MODE, FIX, RESTING, YEAR):  # every case starts from the same program bytes
            e.set_dsb(o, 0)
        for i in range(8):
            e.set_dsb(TIMERS + 1 + i, 0)
        for k, v in c['ds'].items():
            e.set_dsb(int(k, 16), v)
        for i, w in enumerate(c['rest']):
            e.set_dsw(REST_TIME + 2 * i, w)
        e.set_dsw(HEAL, c['healTicks'])
        e.set_dsw(INTERVAL, c['interval'])
        for i, f in enumerate(c['flags']):
            e.set_dsb(FLAGS + 1 + i, f)
        for i, t in enumerate(c['timers']):
            e.set_dsb(TIMERS + 1 + i, t)

    def state(self):
        e = self.e
        out = {'mode': e.dsb(MODE), 'clock': list(e.rb(self.g[0] * 16 + 4, 7)), 'speed': e.rb(self.g[0] * 16 + 0x11)[0],
               'difficulty': e.rb(self.g[0] * 16 + 0x26)[0],
               'rest': [e.dsw(REST_TIME + 2 * i) for i in range(7)],
               'healTicks': e.dsw(HEAL), 'interval': e.dsw(INTERVAL), 'resting': e.dsb(RESTING),
               'year': e.dsb(YEAR), 'flags': e.rb(e.ds(FLAGS + 1), 72).hex(),
               'timers': [e.dsb(TIMERS + 1 + i) for i in range(len(self.members))], 'party': []}
        for m in self.members:
            base = m[0] * 16
            r = e.rb(base, REC)
            effs = []
            cur = struct.unpack('<HH', r[EFF_HEAD:EFF_HEAD + 4])
            while cur != (0, 0):
                o, s = cur
                b = e.rb(s * 16 + o, 9)
                effs.append([self.effid[(s, o)], b[0], struct.unpack_from('<H', b, 1)[0]])
                cur = struct.unpack_from('<HH', b, 5)
            items = []
            cur = struct.unpack('<HH', r[ITEM_HEAD:ITEM_HEAD + 4])
            while cur != (0, 0):
                o, s = cur
                b = e.rb(s * 16 + o, 0x40)
                items.append(list(b[0x3C:0x3F]))
                cur = struct.unpack_from('<HH', b, ITEM_NEXT)
            row = {'age': struct.unpack_from('<H', r, 0xB0)[0], 'prep': r[0xAB], 'effects': effs, 'items': items}
            if self.case['op'] == 'fix':  # the record bytes that changed (links left out)
                before = self.before[len(out['party'])]
                row['recdiff'] = {'%x' % i: r[i] for i in range(REC_SIZE) if r[i] != before[i] and not LINKS(i)}
            elif self.case['op'] not in ('clock', 'dec', 'restmenu', 'speed', 'difficulty'):
                row['memorised'] = r[0x1E:0x1E + 141].hex()
                row['known'] = [i for i in range(1, 0x76) if r[0xB2 + i]]
            out['party'].append(row)
        return out

    def run(self, c):
        self.setup(c)
        e = self.e
        if c['op'] == 'clock':
            e.call(CLOCK, [c['count'], c['unit']])  # pushed (count, unit)
            ax = 0
        elif c['op'] == 'dec':
            e.call(DEC, [c['count'], c['unit']])  # pushed (count, unit)
            ax = 0
        elif c['op'] == 'rest':
            ax, _ = e.call(REST, [c['display']])
        else:
            m = self.members[0]
            if c['op'] == 'slotsleft':
                var = e.alloc(2)
                ax, _ = e.call(MAGIC['slotsleft'], [c['level'], c['cls'], var[0], var[1]])
                c = dict(c, var=e.rb(var[0] * 16, 1)[0])
            elif c['op'] == 'preprest':
                var = e.alloc(2)
                e.call(MAGIC['preprest'], [var[0], var[1]])
                ax = e.rb(var[0] * 16, 1)[0]
            elif c['op'] == 'sort':
                ax, _ = e.call(MAGIC['sort'])
            elif c['op'] == 'fix':
                e.set_dsptr(0xACD6, (self.castseg, 0))
                var = e.alloc(2)
                e.call(FIX_ROUTINE, [var[0], var[1]])
                ax = e.rb(var[0] * 16, 1)[0]
            elif c['op'] == 'camp':
                var = e.alloc(2)
                e.call(CAMPMENU, [var[0], var[1]])
                ax = e.rb(var[0] * 16, 1)[0]
            elif c['op'] == 'check':
                ax, _ = e.call(CHECK, [c['activity']])
                ax &= 0xFF
            elif c['op'] in MENUS:
                ax, _ = e.call(MENUS[c['op']])
            else:
                ax, _ = e.call(MAGIC[c['op']], [m[0], m[1]])
            ax &= 0xFFFF
            out = dict(c)
            out['after'] = self.state()
            out['result'] = ax
            out['calls'] = self.calls
            return out
        out = dict(c)
        out['after'] = self.state()
        out['result'] = ax & 0xFF
        out['calls'] = self.calls
        return out


def party(rng, n, rest):
    out = []
    for _ in range(n):
        rec = {'b0': rng.randrange(256), 'b1': rng.randrange(256)}
        if rest:
            rec['ab'] = rng.choice([0, 0, 0, 1, 2, 3, 0xFF, 0x80])
            rec['1ee'] = rng.choice([0, 1, 1, 1])
            for i in range(141):
                if rng.random() < 0.08:
                    rec['%x' % (0x1E + i)] = rng.randrange(1, 127) | (0x80 if rng.random() < 0.5 else 0)
            for i in range(1, 0x76):
                if rng.random() < 0.05:
                    rec['%x' % (0xB2 + i)] = 1
        effs = [(rng.randrange(1, 256), rng.choice([0, 1, 4, 5, 9, 10, 11, 30, 60, 300, rng.randrange(0x10000)]))
                for _ in range(rng.choice([0, 0, 1, 2, 3, 5]))]
        items = []
        if rest:
            for _ in range(rng.choice([0, 1, 2, 3])):
                items.append({'readable': rng.random() < 0.6,
                              'scroll': [rng.choice([0, 0x80, rng.randrange(1, 127), rng.randrange(0x81, 0xFF)])
                                         for _ in range(3)]})
        out.append({'rec': {k: v for k, v in rec.items()}, 'effects': effs, 'items': items})
    return out


def clock_case(rng):
    n = rng.randrange(1, 7)
    g = {'%x' % (4 + i): rng.randrange(LIMITS[i] + (1 if rng.random() < 0.1 else 0)) for i in range(7)}
    if rng.random() < 0.2:
        g['a'] = 99
    g['1f'] = rng.choice([n, n, n - 1 if n > 1 else n, n + 1])
    mode = rng.choice([2, 2, 1, 4, 0])
    return {'op': 'clock', 'unit': rng.choice([1, 1, 1, 2, 3, 4, 5, 6]),
            'count': rng.choice([0, 1, 5, 5, 10, 11, 12, 30, 59, 60, 100, 255, rng.randrange(256)]),
            'g': g, 'party': party(rng, n, False), 'ds': {'%x' % MODE: mode},
            'rest': [0] * 7, 'healTicks': 0, 'interval': 0,
            'flags': [rng.choice([0, 1]) for _ in range(72)], 'timers': [],
            'heal': [], 'dice': [1], 'keys': [], 'stop': [0], 'menu': 1}


def dec_case(rng):
    rest = [rng.randrange(10), rng.choice([0, rng.randrange(10)]), rng.choice([0, rng.randrange(6)]),
            rng.choice([0, rng.randrange(24)]), rng.choice([0, 0, rng.randrange(100)]), rng.choice([0, 0, 1]), 0]
    if rng.random() < 0.1:
        rest = [0] * 7
    return {'op': 'dec', 'unit': rng.choice([1, 1, 2, 3, 4]), 'count': rng.choice([1, 5, 5, 9, 10, 25, 200, 255]),
            'g': {'1f': 1}, 'party': party(rng, 1, False), 'ds': {}, 'rest': rest, 'healTicks': 0, 'interval': 0,
            'flags': [0] * 72, 'timers': [], 'heal': [], 'dice': [1], 'keys': [], 'stop': [0], 'menu': 1}


def rest_case(rng):
    n = rng.randrange(1, 7)
    display = rng.choice([0, 0, 1])
    rest = [0, rng.randrange(10), rng.randrange(6), rng.choice([0, 1, 2, 5, 8, 23]), rng.choice([0, 0, 1, 2]), 0, 0]
    if rest[1:5] == [0, 0, 0, 0]:
        rest[3] = 1
    g = {'%x' % (4 + i): rng.randrange(LIMITS[i]) for i in range(7)}
    g['1f'] = n
    g['2a'] = rng.choice([0, 0, 1, 6, 12, 48])
    g['2b'] = rng.choice([0, 5, 10, 50, 100])
    return {'op': 'rest', 'display': display, 'g': g, 'party': party(rng, n, True),
            'ds': {'%x' % MODE: 2, '%x' % FIX: rng.choice([0, 0, 0, 1])},
            'rest': rest, 'healTicks': rng.choice([0, 100, 287, 250]), 'interval': rng.choice([0, 3, 40]),
            'flags': [rng.choice([0, 1]) for _ in range(72)], 'timers': [rng.randrange(256) for _ in range(n)],
            'heal': [rng.choice([0, 1]) for _ in range(n)], 'dice': [rng.randrange(1, 101) for _ in range(5)],
            'keys': [rng.choice([0, 0, 0, 0, 0, 0, 0, 0, 0, 1]) for _ in range(40)] if display else [],
            'stop': [rng.choice([0, 1])], 'menu': rng.choice([1, 1, 1, 0])}


def magic_case(rng):
    op = rng.choice(['prepmin', 'clear', 'clearscroll', 'slotsleft', 'sort', 'preprest'])
    n = rng.randrange(1, 5) if op == 'preprest' else 1
    p = party(rng, n, True)
    for m in p:
        if rng.random() < 0.3:  # dense lists: many memorised spells, some pending
            for i in range(141):
                if rng.random() < 0.5:
                    m['rec']['%x' % (0x1E + i)] = rng.randrange(1, 127) | (0x80 if rng.random() < 0.3 else 0)
        for j in range(0x17D, 0x198):
            m['rec']['%x' % j] = rng.choice([0, 0, 1, 2, 3, 5, 9])
    c = {'op': op, 'display': 1, 'g': {'1f': n, '2a': 0, '2b': 0}, 'party': p, 'ds': {'%x' % MODE: 2},
         'rest': [0] * 7, 'healTicks': rng.randrange(288), 'interval': 0, 'flags': [0] * 72, 'timers': [0] * n,
         'heal': [0] * n, 'dice': [100], 'keys': [], 'stop': [0], 'menu': rng.choice([0, 1, 1])}
    if op == 'slotsleft':
        c['cls'] = rng.choice([0, 0, 1, 2, 2])
        c['level'] = rng.randrange(1, 10)
    return c


def menu_case(rng):
    op = rng.choice(['restmenu', 'restmenu', 'speed', 'difficulty'])
    if op == 'restmenu':
        codes, exitc = [(i, 0) for i in range(6)] * 3 + [(0x48, 1), (0x50, 1), (0x4B, 1), (0x4D, 1), (0x47, 1)], 6
    elif op == 'speed':
        codes, exitc = [(0, 0), (1, 0), (0, 0), (1, 0), (0x48, 1), (0x50, 1), (0x48, 1), (0x50, 1), (0x1B, 1)], 2
    else:
        codes, exitc = [(i, 0) for i in range(6)] + [(i, 1) for i in (0x3B, 0x44, 0x47)], 5
    picks = [list(rng.choice(codes)) for _ in range(rng.randrange(0, 25))]
    c = magic_case(rng)
    c.update(op=op, picks=picks, exit=exitc)
    c['rest'] = [0, rng.randrange(10), rng.randrange(6), rng.randrange(24), rng.choice([0, 1, 29, 98, 99]), 0, 0]
    c['g']['11'] = rng.randrange(10)
    c['g']['26'] = rng.randrange(1, 6)
    return c


SPELLS = [3, 36, 37, 43, 58, 67, 71, 75, 89, 102, 105, 113]


def fix_case(rng):
    n = rng.randrange(1, 7)
    p = []
    for _ in range(n):
        rec = {}
        mx = rng.randrange(1, 120)
        rec['b2'] = mx
        rec['1fc'] = rng.choice([mx, 0, rng.randrange(mx + 1), rng.randrange(mx + 1)])
        rec['1ed'] = rng.choice([0, 0, 0, 0, 6, 6, 7, 1, 2])
        rec['1ee'] = rng.choice([0, 1, 1])
        rec['ad'] = rng.choice([0, 1, 5, 5])
        rec['15'] = rng.choice([3, 4, 9, 18])
        rec['19'] = rng.choice([0, 3, 13, 14, 15, 16, 17, 18])
        rec['17c'] = rng.randrange(0, mx + 10)
        for k in range(7):
            hi = rng.choice([0, 0, 1, 5, 12])
            rec['%x' % (0x15F + k)] = hi
            rec['%x' % (0x151 + k)] = rng.choice([hi, hi, max(0, hi - 1), max(0, hi - 3)])
        for o in list(range(0x17D, 0x184)) + [0x187, 0x191, 0x192, 0x194]:
            rec['%x' % o] = rng.choice([0, 0, 1, 2, 4])
        for sp in SPELLS:
            if rng.random() < 0.6:
                rec['%x' % (0xB2 + sp)] = 1
        rec['b2'] = mx  # max HP shares 0xB2 with the known-spell list's id 0 (never a spell)
        effs = [(rng.choice([0x21, 0x24, 0x37, 0x16, 0x0F, 0x44, 0x2B, 9, 0x50]), rng.choice([0, 30, 300]))
                for _ in range(rng.choice([0, 0, 1, 2, 3]))]
        p.append({'rec': rec, 'effects': effs, 'items': []})
    if rng.random() < 0.35:  # directed: a dead member, Raise Dead known, no Resurrection (the Raised branch)
        caster = p[0]['rec']
        caster['1ed'] = 0
        caster['%x' % (0xB2 + 75)] = 1
        caster['%x' % (0xB2 + 105)] = 0
        caster['17e'] = caster['17f'] = caster['180'] = 0
        caster['181'] = rng.choice([1, 2])
        caster['182'] = caster['183'] = 0
        for m in p[1:] if len(p) > 1 else p:
            m['rec']['1ed'] = 6
            m['rec']['ad'] = rng.choice([1, 5])
            m['rec']['19'] = rng.randrange(12, 19)
            m['rec']['1fc'] = 0
            for k in range(7):
                m['rec']['%x' % (0x151 + k)] = rng.choice([0, 0, rng.randrange(1, 15)])
    g = {'%x' % (4 + i): rng.randrange(LIMITS[i]) for i in range(7)}
    g.update({'1': rng.choice([0, 0, 0, 0, 0, 0, 0, 0, 0, 1]), '1f': n, '2a': rng.choice([0, 0, 0, 4]),
              '2b': rng.choice([0, 30])})
    return {'op': 'fix', 'g': g, 'party': p, 'ds': {'%x' % MODE: 2}, 'rest': [0, 3, 0, 1, 0, 0, 0],
            'healTicks': rng.choice([0, 200]), 'interval': 0, 'flags': [0] * 72, 'timers': [0] * n,
            'heal': [rng.choice([0, 1, 1]) for _ in range(n)], 'dice': [rng.randrange(1, 9) for _ in range(7)],
            'keys': [], 'stop': [0], 'menu': 1}


def camp_case(rng):
    c = magic_case(rng)
    op = rng.choice(['camp', 'camp', 'alter', 'check', 'check'])
    c['op'] = op
    for m in c['party']:
        for it in m['items']:
            it['scroll'] = [b | (0x80 if rng.random() < 0.5 else 0) for b in it['scroll']]
    c['rest'] = [0, rng.randrange(10), 0, rng.randrange(24), 0, 0, 0]
    c['healTicks'] = rng.randrange(288)
    c['g']['2a'] = rng.choice([0, 1, 1, 2])
    c['g']['2b'] = rng.choice([0, 50, 99, 100, 200])
    c['g']['1'] = rng.choice([0, 0, 1])
    c['ds']['%x' % MODE] = rng.choice([1, 4, 5])
    if op == 'camp':
        codes, c['exit'] = [(i, 0) for i in range(7)] * 2 + [(0x1B, 1), (0x3B, 1)], 6
        c['ends'] = {k: rng.choice([0, 0, 0, 1]) for k in ('magic', 'preprest', 'fixcmd')}
        c['stop'] = [rng.choice([0, 1])]
    elif op == 'alter':
        codes, c['exit'] = [(i, 0) for i in range(6)] * 2 + [(0x1B, 1), (0x3B, 1)], 5
    else:
        codes, c['exit'] = [], 0
        c['activity'] = rng.choice([1, 1, 2, 3, 0, 4])
        m = c['party'][0]['rec']
        m['1ed'] = rng.choice([0, 0, 1, 2])
        m['1ee'] = rng.choice([0, 1, 1])
    c['picks'] = [list(rng.choice(codes)) for _ in range(rng.randrange(0, 12))] if codes else []
    return c


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 300
    rng = random.Random(176)
    o = CampOracle(gamedir)
    cases = []
    for i in range(n):
        k = i % 7
        c = (clock_case(rng) if k == 0 else dec_case(rng) if k == 1 else rest_case(rng) if k == 2 else
             magic_case(rng) if k == 3 else menu_case(rng) if k == 4 else fix_case(rng) if k == 5 else camp_case(rng))
        cases.append(o.run(c))
    json.dump({'levels': o.levels, 'classes': o.classes, 'cases': cases}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
