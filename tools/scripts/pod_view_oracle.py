#!/usr/bin/env python3
"""Pools of Darkness v1.10: View's command loops and the routines behind its entries, under unicorn, with every call out
trapped and logged (docs/re/pod-town.md section 20):

    parse   tpov_00b5:0af2   the coin row parser (kind and the amount question's label)
    redraw  tpov_00ec:324c   Use's first call in a fight
    tradei  tpov_00aa:1a95   Trade an item
    lay     tpov_00aa:3332   the paladin's Lay (heal) prompt
    cure    tpov_00aa:3455   the paladin's Cure prompt
    tradem  tpov_00aa:274e   Trade money
    dropm   tpov_00aa:2a8a   Drop / Deposit money
    take    tpov_00b5:0b93   Take (the list, the parser, the question, the move)
    view    tpov_00aa:0c9d   View's loop (Lay / Cure tests :3249 / :32af running)
    items   tpov_00aa:1067   the Items page's loop (the vault's Deposit running)

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_view_oracle.py GAMEDIR [N] > pod_view.json

Each case has a script: per call kind a list of answers (the member pick, the menus' keys and lit word, the list
window's key / picked row / redraw / top, the number question, yes / no, whether a money move fits, ...), consumed in
order; when a list runs out the answer is the way out (Exit, nobody, nothing picked). The money moves, the heal, the
effect lookup, the item routines and the recount are trapped (each confirmed elsewhere) and their effect on the
coin words / item list applied here as the C# fake does. Strings are logged as their text. Output: JSON {"cases": [...]}.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

PASS = object()

U00AA, U00B5, U00EC = 0x23891, 0x285CF, None
REC, ITEM, NODE = 0x1FE, 0x3F, 0x2E
YES, NO = 0x59, 0x4E


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class ViewOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        self.u00ec = [fo for fo, s, p in e.units if p == 0xEC][0]
        t = e.trap_start
        st = {
            (0xEC, 0xDE): (0, lambda e: self.log('clear')),
            (0xEC, 0xD9): (12, self._pick),
            (0xEC, 0x7F): (4, lambda e: self.log('msg', self.pstr_arg(0))),
            (0xEC, 0x84): (12, lambda e: self.log('who', self.who(self.farg(8)), self.pstr_arg(4), e.arg(2) & 0xFF,
                                                  e.arg(0) & 0xFF)),
            (0xEC, 0x89): (0, lambda e: self.log('whoend')),
            (0xEC, 0x8E): (10, lambda e: self.log('nameline', self.who(self.farg(6)), e.arg(4) & 0xFF, e.arg(2) & 0xFF,
                                                  e.arg(0) & 0xFF)),
            (0xEC, 0x2A): (16, self._name),
            (0xEC, 0x34): (6, lambda e: self.log('hpline', self.who(self.farg(2)), e.arg(0) & 0xFF)),
            (0xEC, 0x75): (8, self._remove),
            (0xEC, 0x7A): (8, lambda e: self.log('give', self.who(self.farg(4)), self.item_index(self.farg(0)))),
            (0xEC, 0x4D): (4, self._recount),
            (0xEC, 0xA7): (10, self._find),
            (0xE2, 0x7F): (8, self._heal),
            (0xE2, 0x57): (12, lambda e: self.log('effect', self.who(self.farg(8)), e.arg(6) & 0xFF, e.arg(4),
                                                  e.arg(2) & 0xFF, e.arg(0) & 0xFF)),
            (0x108, 0x2A): (6, lambda e: self.log('add', e.arg(4) & 0xFF)),
            (0x108, 0x2F): (2, lambda e: self.log('listinit', e.arg(0) & 0xFF)),
            (0x108, 0x34): (12, self._menu),
            (0x108, 0x3E): (36, self._list),
            (0x108, 0x43): (6, self._yesno),
            (0x108, 0x4D): (4, lambda e: self.log('free')),
            (0xB5, 0x3E): (10, self._number),
            (0xB5, 0x43): (14, self._trade_coins),
            (0xB5, 0x48): (10, self._drop_coins),
            (0xBB, 0x3E): (4, lambda e: (self.log('scroll', self.item_index(self.farg(0))), self.take('scroll', 0))[1]),
            (0x135, 0x39): (0, lambda e: self.log('fightscreen')),
            (0x135, 0x5C): (8, lambda e: self.log('scroll_view', e.arg(6), e.arg(4), e.arg(2) & 0xFF, e.arg(0) & 0xFF)),
            (0x142, 0x17B): (0, lambda e: self.log('fightframe')),
            (0x142, 0x1EF): (0, lambda e: self.log('cls')),
            (0x142, 0xD4): (2, lambda e: self.log('screen', e.arg(0) & 0xFF)),
            (0x142, 0x217): (8, lambda e: self.log('clearbox', e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF,
                                                   e.arg(0) & 0xFF)),
            (0x47F, 0x354): (12, lambda e: self.log('text', self.pstr_arg(0), e.arg(10) & 0xFF, e.arg(8) & 0xFF,
                                                    e.arg(6) & 0xFF, e.arg(4) & 0xFF)),
            (0x47F, 0x498): (18, lambda e: self.log('box', self.pstr_arg(0), *[e.arg(k) & 0xFF for k in (16, 14, 12, 10, 8, 6, 4)])),
            (0x47F, 0xD1A): (0, lambda e: self.log('wait')),
            (0x825, 0x23F): (2, self._getmem),
        }
        self.stubs = st
        for (seg, off), (n, fn) in st.items():
            t(seg, off, (lambda n, fn: lambda e: self._stub(e, n, fn))(n, fn))
        # near-unit far routines of tpov_00aa / tpov_00b5 trapped per run (see run())
        self.unit_traps = {}

    # ---- helpers ----
    def _stub(self, e, n, fn):
        r = fn(e)
        if r is PASS:
            return
        if isinstance(r, tuple):
            e.pop_ret(n, r[0])
            e.uc.reg_write(UC_X86_REG_DX, r[1])
        else:
            e.pop_ret(n, r)

    def log(self, *a):
        self.calls.append(','.join(str(x) for x in a))

    def farg(self, k):
        e = self.e
        return e.arg(k + 2), e.arg(k)

    def pstr(self, seg, off):
        b = self.e.rb(seg * 16 + off, 256)
        return b[1:1 + b[0]].decode('latin1')

    def pstr_arg(self, k):
        return self.pstr(*self.farg(k))

    def ptr_at(self, lin):
        o, s = struct.unpack('<HH', self.e.rb(lin, 4))
        return s, o

    def who(self, p):
        if p == (0, 0):
            return -1
        return self.members.index(p) if p in self.members else 'x%04x:%04x' % p

    def item_index(self, p):
        return self.itemptrs.index(p) if p in self.itemptrs else ('nil' if p == (0, 0) else 'x%04x:%04x' % p)

    def take(self, kind, default):
        q = self.script.get(kind, [])
        return q.pop(0) if q else default

    # ---- the member's item list ----
    def items_of(self, m):
        e = self.e
        out = []
        p = self.ptr_at(m[0] * 16 + m[1] + 0x1A7)
        while p != (0, 0) and len(out) < 40:
            out.append(p)
            p = self.ptr_at(p[0] * 16 + p[1] + 0x2A)
        return out

    def set_items(self, m, ptrs):
        e = self.e
        for i, p in enumerate(ptrs):
            nxt = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            e.wb(p[0] * 16 + p[1] + 0x2A, struct.pack('<HH', nxt[1], nxt[0]))
        head = ptrs[0] if ptrs else (0, 0)
        e.wb(m[0] * 16 + m[1] + 0x1A7, struct.pack('<HH', head[1], head[0]))

    # ---- stubs ----
    def _getmem(self, e):
        n = e.arg(0)
        p = e.alloc(n + 1)
        return (p[1], p[0])

    def _pick(self, e):
        var = self.farg(0)
        start = self.ptr_at(var[0] * 16 + var[1])
        self.log('pick', self.pstr_arg(8), e.arg(6) & 0xFF, e.arg(4) & 0xFF, self.who(start))
        k = self.take('pick', -1)
        p = self.members[k] if k >= 0 else (0, 0)
        e.wb(var[0] * 16 + var[1], struct.pack('<HH', p[1], p[0]))

    def _name(self, e):
        it = self.farg(8)
        k = self.item_index(it)
        self.log('name', k, e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF)
        name = ('ITEM%s' % k).encode('latin1')
        e.wb(it[0] * 16 + it[1], bytes([len(name)]) + name)

    def _remove(self, e):
        m, it = self.farg(4), self.farg(0)
        self.log('remove', self.who(m), self.item_index(it))
        lst = [p for p in self.items_of(m) if p != it]
        self.set_items(m, lst)

    def _recount(self, e):
        m = self.farg(0)
        self.log('recount', self.who(m))
        n = len(self.items_of(m))
        e.wb(m[0] * 16 + m[1] + 0x1A6, [n])

    def _find(self, e):
        if self.kind != 'cure':
            return PASS  # the effect lookup runs (View's Lay / Cure tests)
        m = self.farg(6)
        self.log('find', self.who(m), e.arg(4) & 0xFF)
        return self.take('find', 0)

    def _heal(self, e):
        self.log('heal', self.who(self.farg(4)), e.arg(2) & 0xFF, e.arg(0) & 0xFF)
        return self.take('heal', 0)

    def _menu(self, e):
        lit = self.e.dsb(0xAAE5)
        self.log('menu', self.pstr_arg(8), self.pstr_arg(4), e.arg(2) & 0xFF, e.arg(0) & 0xFF, lit)
        key, newlit = self.take('menu', [7, lit])
        e.set_dsb(0xAAE5, newlit)
        return key

    def _list(self, e):
        # 1d45(heading, words, l, t, r, b, list, f1, f2, var redraw, var top, var picked)
        picked_var, top_var, redraw_var = self.farg(0), self.farg(4), self.farg(8)
        f2, f1 = e.arg(12) & 0xFF, e.arg(14) & 0xFF
        lst = self.farg(16)
        b, r, t, l = (e.arg(k) & 0xFF for k in (20, 22, 24, 26))
        words, heading = self.pstr_arg(28), self.pstr_arg(32)
        rows, p = [], lst
        while p != (0, 0) and len(rows) < 40:
            rows.append(p)
            p = self.ptr_at(p[0] * 16 + p[1] + 0x2A)
        texts = [self.pstr(*q)[:0x28] for q in rows]
        rd = e.rb(redraw_var[0] * 16 + redraw_var[1])[0]
        top = struct.unpack('<H', e.rb(top_var[0] * 16 + top_var[1], 2))[0]
        lit = e.dsb(0xAAE5)
        self.log('list', heading, words, l, t, r, b, f1, f2, rd, top, lit, '|'.join(texts))
        key, row, rd2, top2, lit2 = self.take('list', [9, -1, rd, top, lit])
        p = rows[row] if 0 <= row < len(rows) else (0, 0)
        e.wb(picked_var[0] * 16 + picked_var[1], struct.pack('<HH', p[1], p[0]))
        e.wb(redraw_var[0] * 16 + redraw_var[1], [rd2])
        e.wb(top_var[0] * 16 + top_var[1], struct.pack('<H', top2))
        e.set_dsb(0xAAE5, lit2)
        return key

    def _yesno(self, e):
        self.log('yesno', self.pstr_arg(2), e.arg(0) & 0xFF)
        return YES if self.take('yesno', 0) else NO

    def _number(self, e):
        mx = e.arg(6) | e.arg(8) << 16
        self.log('number', self.pstr_arg(2), e.arg(0) & 0xFF, mx)
        return self.take('number', 0)

    def coin(self, m, k):
        return struct.unpack('<H', self.e.rb(m[0] * 16 + m[1] + 0x14B + 2 * k, 2))[0]

    def set_coin(self, m, k, v):
        self.e.wb(m[0] * 16 + m[1] + 0x14B + 2 * k, struct.pack('<H', v & 0xFFFF))

    def _trade_coins(self, e):
        # 0368(var from, var to, n, kind)
        kind, n = e.arg(0) & 0xFF, e.arg(2) | e.arg(4) << 16
        tv, fv = self.farg(6), self.farg(10)
        to, fr = self.ptr_at(tv[0] * 16 + tv[1]), self.ptr_at(fv[0] * 16 + fv[1])
        self.log('tradecoins', kind, n, self.who(to), self.who(fr))
        if self.take('move', 1):
            self.set_coin(fr, kind, self.coin(fr, kind) - n)
            self.set_coin(to, kind, self.coin(to, kind) + n)

    def _drop_coins(self, e):
        kind, n, m = e.arg(0) & 0xFF, e.arg(2) | e.arg(4) << 16, self.farg(6)
        self.log('dropcoins', kind, n, self.who(m))
        self.set_coin(m, kind, self.coin(m, kind) - n)

    def _take_coins(self, e):
        kind, n, m = e.arg(0) & 0xFF, e.arg(2) | e.arg(4) << 16, self.farg(6)
        self.log('takecoins', kind, n, self.who(m))
        if self.take('move', 1):
            pool = self.pool_get(kind)
            if pool < n:
                n = pool & 0xFFFFFFFF
            self.pool_set(kind, pool - n)
            self.set_coin(m, kind, self.coin(m, kind) + n)
        e.pop_ret(10)

    def pool_get(self, k):
        v = struct.unpack('<I', self.e.rb(self.e.ds(0xA7BE + 4 * k), 4))[0]
        return v - (1 << 32) if v & 0x80000000 else v

    def pool_set(self, k, v):
        self.e.wb(self.e.ds(0xA7BE + 4 * k), struct.pack('<I', v & 0xFFFFFFFF))

    def unit_trap(self, unit, off, name, nbytes, fn=None):
        e = self.e

        def h(e):
            r = fn(e) if fn else self.log(name)
            e.pop_ret(nbytes, r)
        e.trap_ovr(unit + off, h)

    # ---- set-up ----
    def setup(self, c):
        e = self.e
        self.kind = c['kind']
        e.reset_heap()
        self.calls = []
        self.script = {k: [list(x) if isinstance(x, list) else x for x in v] for k, v in c['script'].items()}
        self.members = []
        for k, rec in enumerate(c['party']):
            m = e.alloc(REC)
            b = bytearray.fromhex(rec)
            e.wb(m[0] * 16, b)
            self.members.append(m)
        self.itemptrs = []
        m0 = self.members[0]
        for it in c.get('items', []):
            p = e.alloc(ITEM + 1)
            e.wb(p[0] * 16, bytes.fromhex(it))
            self.itemptrs.append(p)
        self.set_items(m0, self.itemptrs)
        if 'effect' in c:  # the Lay / Cure tests' effect list (+0x143) and the combat record (+0x1E7)
            eff = (0, 0)
            if c['effect'] is not None:
                eff = e.alloc(16)
                e.wb(eff[0] * 16, bytes([c['effect'], 0, 0, 0, 0, 0, 0, 0, 0]))
            e.wb(m0[0] * 16 + 0x143, struct.pack('<HH', eff[1], eff[0]))
        cr = e.alloc(16)
        e.wb(cr[0] * 16, bytes([0, 0, c.get('fight', 0), 0]))
        e.wb(m0[0] * 16 + 0x1E7, struct.pack('<HH', cr[1], cr[0]))
        e.set_dsptr(0x9CEE, m0)
        e.set_dsptr(0x82DE, m0)
        e.set_dsptr(0x82E2, self.members[c.get('sel', 0)])
        e.set_dsptr(0x9CF2, self.members[c.get('head', 0)])
        g = e.alloc(0x400)
        e.wb(g[0] * 16 + 1, [c.get('g1', 0)])
        e.wb(g[0] * 16 + 0x13, [c.get('g13', 0)])
        e.set_dsptr(0x87F8, g)
        e.set_dsb(0x880C, c.get('mode', 1))
        e.set_dsb(0xAAE6, c.get('aae6', 0))
        e.set_dsb(0xA7DD, c.get('a7dd', 0))
        e.set_dsb(0xAAE5, c.get('lit', 0))
        e.set_dsb(0xAE62, 0x77)
        e.set_dsb(0x5362, YES)
        e.set_dsb(0x5363, NO)
        e.wb(e.ds(0xA7CA), bytes(4))
        for k in range(3):
            self.pool_set(k, c.get('pool', [0, 0, 0])[k])
        a6 = e.alloc(16)
        e.wb(a6[0] * 16, bytes(c.get('a6e0', [0, 0, 0, 0])))
        e.set_dsptr(0xA6E0, a6)

    def finish(self, c, out):
        e = self.e
        out['calls'] = self.calls
        out['party_after'] = [e.rb(m[0] * 16, REC).hex() for m in self.members]
        out['items_after'] = [self.item_index(p) for p in self.items_of(self.members[0])]
        out['sel_after'] = self.who(e.dsptr(0x82E2))
        out['pool_after'] = [self.pool_get(k) for k in range(3)]
        vault, p = [], self.ptr_at(e.ds(0xA7CA))
        while p != (0, 0) and len(vault) < 40:
            vault.append(e.rb(p[0] * 16 + p[1], ITEM).hex())
            p = self.ptr_at(p[0] * 16 + p[1] + 0x2A)
        out['vault_after'] = vault
        out['ae62'] = e.dsb(0xAE62)
        out['lit_after'] = e.dsb(0xAAE5)
        return out

    def run(self, c):
        e = self.e
        self.setup(c)
        out = dict(c)
        kind = self.kind = c['kind']
        L = 20_000_000
        if kind == 'parse':
            s = e.alloc(256)
            row = c['row'].encode('latin1')
            e.wb(s[0] * 16, bytes([len(row)]) + row)
            lab = e.alloc(256)
            e.wb(lab[0] * 16, b'\x03old')
            ax, _ = e.call(U00B5 + 0x0AF2, [s[0], s[1], lab[0], lab[1]], limit=L)
            out['kind_after'] = ax & 0xFF
            out['label'] = self.pstr(*lab)
            return self.finish(c, out)
        if kind == 'redraw':
            e.call(self.u00ec + 0x324C, [], limit=L)
            return self.finish(c, out)
        # the unit's own far routines that the routines under test call (trapped; the routine under test itself gets a
        # pass-through trap, since traps stay from earlier cases). Trade money's flag0 cases: [bp-0x13c] (its "done") is
        # not written before the first coin list is left: seeded 0 at the entry (else the stack's 0xEE)
        for off, name, n in ((0x0041, 'page', 0), (0x063D, 'money', 0), (0x274E, 'trademoney', 0),
                             (0x1845, 'ready', 4), (0x1B54, 'halve', 4), (0x1C04, 'join', 4), (0x21E2, 'sell', 4)):
            if kind == 'tradem' and off == 0x274E:
                e.trap_ovr(U00AA + off, (lambda e: e.wb(e.stack() - 2 - 0x13C, [0])) if c.get('flag0') else (lambda e: None))
            else:
                self.unit_trap(U00AA, off, name, n, (lambda name: lambda e: self.log(name, *(
                    [self.item_index(self.farg(0))] if name in ('ready', 'halve', 'join', 'sell') else [])))(name))
        if kind != 'dropm':
            self.unit_trap(U00AA, 0x2A8A, 'dropmoney', 2, lambda e: self.log('dropmoney', e.arg(0) & 0xFF))
        else:
            e.trap_ovr(U00AA + 0x2A8A, lambda e: None)
        if kind != 'tradei':
            self.unit_trap(U00AA, 0x1A95, 'tradeitem', 4, lambda e: self.log('tradeitem', self.item_index(self.farg(0))))
        else:
            e.trap_ovr(U00AA + 0x1A95, lambda e: None)
        for off, name in ((0x3332, 'lay'), (0x3455, 'cure')):
            if kind not in ('lay', 'cure'):
                self.unit_trap(U00AA, off, name, 4, (lambda name: lambda e: self.log(name, self.who(self.farg(0))))(name))
            else:
                e.trap_ovr(U00AA + off, lambda e: None)
        if kind != 'items':
            self.unit_trap(U00AA, 0x1067, 'items', 4, self._items_page)
        else:
            e.trap_ovr(U00AA + 0x1067, lambda e: None)
        self.unit_trap(U00AA, 0x30F3, 'spells', 12, lambda e: (self.log('spells', e.arg(10) & 0xFF, e.arg(8) & 0xFF),
                                                                self.take('spells', 0))[1])
        self.unit_trap(U00AA, 0x0F54, 'letgo', 4, lambda e: (self.log('letgo', self.item_index(self.farg(0))),
                                                              self.take('letgo', 1))[1])
        self.unit_trap(U00AA, 0x1E0A, 'use', 8, self._use)
        self.unit_trap(U00AA, 0x2564, 'id', 8, self._id)
        self.unit_trap(U00AA, 0x2DD0, 'over', 10, lambda e: (self.log('over', self.who(self.farg(6)), e.arg(4) & 0xFF,
                                                                       self.item_index(self.farg(0))), self.take('over', 0))[1])
        e.trap_ovr(U00B5 + 0x09F5, self._take_coins)
        e.trap_ovr(U00B5 + 0x019B, lambda e: e.pop_ret(10, self._number(e)))  # Take's near call
        m0 = self.members[0]
        if kind == 'tradei':
            it = self.itemptrs[c['item']]
            e.call(U00AA + 0x1A95, [it[0], it[1]], limit=L)
        elif kind in ('lay', 'cure'):
            e.call(U00AA + (0x3332 if kind == 'lay' else 0x3455), [m0[0], m0[1]], limit=L)
        elif kind == 'tradem':
            e.call(U00AA + 0x274E, [], limit=L)
        elif kind == 'dropm':
            e.call(U00AA + 0x2A8A, [c['flag']], limit=L)
        elif kind == 'take':
            e.call(U00B5 + 0x0B93, [], limit=L)
        elif kind in ('view', 'items'):
            done = e.alloc(2)
            e.wb(done[0] * 16, [0])
            e.call(U00AA + (0x0C9D if kind == 'view' else 0x1067), [done[0], done[1]], limit=L)
            out['done_after'] = e.rb(done[0] * 16)[0]
        return self.finish(c, out)

    def _items_page(self, e):
        v = self.farg(0)
        self.log('items')
        e.wb(v[0] * 16 + v[1], [self.take('itemsdone', 0)])

    def _use(self, e):
        v = self.farg(0)
        self.log('use', self.item_index(self.farg(4)), e.rb(v[0] * 16 + v[1])[0])
        e.wb(v[0] * 16 + v[1], [self.take('use', 0)])

    def _id(self, e):
        v = self.farg(0)
        self.log('id', self.item_index(self.farg(4)), e.rb(v[0] * 16 + v[1])[0])
        e.wb(v[0] * 16 + v[1], [self.take('id', 0)])


COINS = ('Platinum', 'Gems', 'Jewelry')


def record(rng, coins=True):
    r = bytearray(REC)
    if coins:
        for k in range(3):
            struct.pack_into('<H', r, 0x14B + 2 * k, rng.choice([0, 0, 1, 7, 500, 65535]))
    name = rng.choice([b'BINKY', b'AL', b'SOMEBODYLONG'])
    r[0] = len(name)
    r[1:1 + len(name)] = name
    return r


def cases(n, seed=3311):
    rng = random.Random(seed)
    out = []
    per = max(1, n // 10)
    for _ in range(per):  # parse
        lead = ' ' * rng.choice([0, 0, 1, 3])
        word = rng.choice(['Platinum', 'Gems', 'Jewelry', 'Gold', 'Pearls', 'Junk'])
        if word in ('Gold', 'Pearls', 'Junk') and rng.random() < 0.8:
            word = rng.choice(['Platinum', 'Gems', 'Jewelry'])
        if word in ('Gold', 'Pearls', 'Junk'):
            word = 'G' + word[1:] if word[0] == 'G' else 'P' + word[1:]
        out.append({'kind': 'parse', 'row': lead + word + ' ' * rng.randrange(6) + str(rng.randrange(70000)),
                    'party': [bytes(REC).hex()], 'script': {}})
    for _ in range(per // 2):  # redraw
        out.append({'kind': 'redraw', 'party': [bytes(REC).hex()], 'script': {},
                    'a6e0': [rng.randrange(256) for _ in range(4)]})
    for _ in range(per):  # trade an item
        party = [record(rng).hex() for _ in range(rng.choice([2, 3, 4]))]
        items = [bytes(rng.randrange(256) for _ in range(ITEM)).hex() for _ in range(rng.choice([1, 2, 3]))]
        out.append({'kind': 'tradei', 'party': party, 'items': items, 'item': rng.randrange(len(items)),
                    'sel': rng.randrange(len(party)),
                    'script': {'pick': [rng.choice([-1, 0, 1, len(party) - 1])], 'over': [rng.choice([0, 1])]}})
    for kind in ('lay', 'cure'):
        for _ in range(per):
            party = [record(rng) for _ in range(3)]
            party[0][0xAE] = rng.choice([3, 3, 0])
            party[0][0x15B] = rng.choice([0, 5, 9])
            party[0][0x151 + 3] = rng.choice([0, 1, 7, 12])
            party[0][0xAF] = rng.choice([0, 1, 2])
            out.append({'kind': kind, 'party': [p.hex() for p in party], 'head': rng.randrange(3),
                        'script': {'pick': [rng.choice([-1, 0, 1, 2])], 'heal': [rng.choice([0, 1])],
                                   'find': [rng.choice([0, 1])], 'yesno': [rng.choice([0, 1])]}})
    for kind in ('tradem', 'dropm', 'take'):
        for _ in range(per):
            party = [record(rng) for _ in range(3)]
            if kind != 'take' and all(struct.unpack_from('<H', party[0], 0x14B + 2 * k)[0] == 0 for k in range(3)):
                struct.pack_into('<H', party[0], 0x14B, 10)
            pool = [rng.choice([0, 0, 5, 300, -4, 100000]) for _ in range(3)]
            if kind == 'take' and all(p <= 0 for p in pool):
                pool[rng.randrange(3)] = 50
            sc = {'pick': [rng.choice([-1, 1, 2, 0]) for _ in range(rng.choice([1, 2, 3]))],
                  'list': [[rng.choice([0, 0, 0, 1, 0x1B, 13]), rng.choice([-1, 0, 1, 2, 0]), rng.choice([0, 1]),
                            rng.choice([0, 1]), rng.choice([0, 1, 4])] for _ in range(rng.choice([1, 2, 3, 4]))],
                  'number': [rng.choice([0, 1, 5, 7, 500]) for _ in range(4)],
                  'move': [rng.choice([1, 1, 0]) for _ in range(4)]}
            c = {'kind': kind, 'party': [p.hex() for p in party], 'pool': pool, 'mode': rng.choice([1, 10, 6, 2]),
                 'aae6': rng.choice([0, 1]), 'script': sc}
            if kind == 'dropm':
                c['flag'] = rng.choice([0, 1])
            if kind == 'tradem':
                c['flag0'] = rng.random() < 0.3
            out.append(c)
    for _ in range(per * 2):  # View
        r = record(rng)
        if rng.random() < 0.4:
            r[0x1E + rng.randrange(0x8D)] = rng.choice([0x80, 0x81, 5])
        r[0x147] = rng.choice([0, 0x80, 0xB3])
        r[0x1EE] = rng.choice([0, 1])
        r[0x1ED] = rng.choice([0, 0, 1])
        r[0xAE] = rng.choice([3, 3, 0])
        r[0x15B] = rng.choice([0, 5])
        r[0xAF] = rng.choice([0, 1])
        nitems = rng.choice([0, 1, 2])
        r[0x1A6] = nitems
        items = [bytes(rng.randrange(256) for _ in range(ITEM)).hex() for _ in range(nitems)]
        menu = [[rng.choice([0, 1, 2, 3, 4, 5, 6, 0x1B, 7]), rng.choice([0, 1, 2, 5])]
                for _ in range(rng.choice([1, 2, 3, 4]))]
        out.append({'kind': 'view', 'party': [r.hex(), record(rng).hex()], 'items': items,
                    'mode': rng.choice([1, 2, 5, 10, 6]), 'aae6': rng.choice([0, 1]), 'lit': rng.choice([0, 3]),
                    'effect': rng.choice([None, None, 0x6D]), 'fight': rng.choice([0, 1]),
                    'script': {'menu': menu, 'itemsdone': [rng.choice([0, 0, 1])], 'spells': [rng.choice([0, 3])]}})
    for _ in range(per * 3):  # the Items page
        r = record(rng)
        r[0x147] = rng.choice([0, 0x80])
        r[0x1EE] = rng.choice([0, 1])
        r[0x1ED] = rng.choice([0, 1])
        nitems = rng.choice([1, 2, 3, 5])
        r[0x1A6] = nitems
        items = []
        for _ in range(nitems):
            it = bytearray(rng.randrange(256) for _ in range(ITEM))
            it[0x34] = rng.choice([0, 1])
            it[0x3D] = rng.choice([0, 5, 0x85])
            it[0x3E] = rng.choice([0, 0x80])
            items.append(it.hex())
        lst = [[rng.choice([0, 1, 1, 2, 3, 4, 4, 5, 6, 7, 8, 0x1B, 9, 13]), rng.choice([-1, 0, 0, 1, 2]),
                rng.choice([0, 1]), rng.choice([0, 1, 2]), rng.choice([0, 1, 4])]
               for _ in range(rng.choice([1, 2, 3, 4, 5]))]
        out.append({'kind': 'items', 'party': [r.hex(), record(rng).hex()], 'items': items,
                    'mode': rng.choice([1, 1, 2, 3, 5, 10, 10]), 'aae6': rng.choice([0, 1]),
                    'a7dd': rng.choice([0, 1]), 'lit': rng.choice([0, 2]), 'fight': rng.choice([0, 1]),
                    'g1': rng.choice([0, 0, 1]), 'g13': rng.choice([0, 1]),
                    'script': {'list': lst, 'letgo': [rng.choice([1, 1, 0]) for _ in range(6)],
                               'scroll': [], 'use': [rng.choice([0, 1]) for _ in range(6)],
                               'yesno': [rng.choice([0, 1]) for _ in range(6)],
                               'id': [rng.choice([0, 1]) for _ in range(6)]}})
    return out


def main(argv):
    gamedir = argv[1]
    n = int(argv[2]) if len(argv) > 2 else 1000
    o = ViewOracle(gamedir)
    res = []
    for c in cases(n):
        res.append(o.run(c))
    json.dump({'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main(sys.argv)
