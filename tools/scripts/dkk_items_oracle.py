#!/usr/bin/env python3
"""Death Knights of Krynn v1.10: items, coins, loot and the step after a fight, run by the program itself (por_emu.py,
unicorn) on made-up records, for GoldBox.Core's DkkItemsProgramTests (rows: docs/re/dkk-routine-ledger.md, lane T2).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E dkk_items_oracle.py GAMEDIR OUTDIR

Writes items.json, one list per routine (the class Oracle and its made-up records are dkk_town_oracle.py's):
- ready tpov_0092:1717 with its item handler :15f2 (and a sweep of the 128 ITEMS types), use :1dd7, letgo :0efb,
  halve :1aff, join :1be6, trade :1a28 (with the carry test :2a0a), heal :2f47 with :2e95, view :0c66 and items :0ffa
  (their entries), money trade :23a0, drop :26d0;
- give tpov_009d:0306, drop :0891, take :0912 (coins);
- takeitems tpov_003b:0ce8, loot :0eed (its entries and the Detect spell), after :1318 with :0506 and :11bc;
- display tpov_0057:15aa;
- sheet tpov_0092:006e with :06cc, :0751, :0aae and :05ff (every text it writes: row, column, colour, text).
Trapped: texts, menus and lists (the case's picks), yes / no, the namer, the ability recalculation, effect handlers, the cast.
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dkk_town_oracle as town  # noqa: E402
from dkk_town_oracle import (AREA, CUR, DUEL, FOUND, GLOBALS, HEAD, ITEM, LIST, MIRROR, MODE, NOITEMS, REC, RESULT, SIZE,  # noqa: E402
                             find)
from por_emu import Emu  # noqa: E402

CASTER = 0xDC
TARGET, ITEMS_DS, NAMES, SPELLS = 0xA2BE, 0x9AA6, 0x5825, 0x6A80
COUNT, CELLS = 0x840, (0x85E, 0x860, 0x862, 0x852, 0x854)


class Oracle(town.Oracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e, o = self.e, self.ovr
        self.table = find(gamedir, 'ITEMS')[2:2 + 0x800]
        e.wb(e.ds(ITEMS_DS), self.table)
        self.entries, self.picks, self.shown, self.amounts, self.cast_done, self.scroll = [], [], [], [], 0, 0
        for off, n in ((0x5160, 8), (0x1627, 0), (0x57AA, 8)):
            e.trap_start(0, off, Emu.ret(n))
        o(0xCF, 0x047F, self._name)
        o(0xCF, 0x33C9, self._pick)
        o(0xCF, 0x2DB0, Emu.ret(0))
        o(0xCF, 0x0E46, lambda m: (self.log.append('stat %d' % self.who(m.arg(0), m.arg(2))), m.pop_ret(4)))
        o(0xCF, 0x07A5, Emu.ret(4))
        o(0xCF, 0x0959, Emu.ret(6))
        o(0xCF, 0x3158, Emu.ret(0))
        o(0xCF, 0x2BAC, lambda m: (self.log.append('end'), m.pop_ret(4, 1)))
        o(0xCF, 0x1A21, self._said)
        o(0xC5, 0x0185, self._effect)
        o(0xE9, 0x00AB, self._entry)
        o(0xE9, 0x2156, Emu.ret(4))
        o(0x92, 0x006E, Emu.ret(0))
        o(0x92, 0x05FF, Emu.ret(0))
        o(0x92, 0x2D2A, lambda m: (self.log.append('scrollspell'), m.pop_ret(12, self.scroll)))
        o(0xA3, 0x1298, self._cast)
        o(0x102, 0x00E8, Emu.ret(0))
        o(0x102, 0x00E3, Emu.ret(0))
        o(0x10B, 0x00EE, Emu.ret(2))
        o(0x61, 0x0000, self._freed)
        o(0x9D, 0x0149, self._amount)
        del e.traps[e.unit_linear(self.at(0xC5, 0x206F))[0]]      # the heal runs

    # ---- traps
    def who(self, off, seg):
        return next((i for i, p in enumerate(self.recs) if p == (seg, off)), -1)

    def which(self, off, seg):
        return next((i for i, p in enumerate(self.nodes[0]) if p == (seg, off)), -1)

    def _text(self, e):
        e.pop_ret(12)

    def _name(self, e):
        self.log.append('name %d' % self.which(e.arg(8), e.arg(10)))
        e.pop_ret(0x10)

    def _pick(self, e):
        p = self.picks.pop(0) if self.picks else -1
        ptr = self.recs[p] if p >= 0 else (0, 0)
        e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', ptr[1], ptr[0]))
        e.pop_ret(12)

    def _message(self, e):
        n = e.rb(e.arg(2) * 16 + e.arg(0))[0]
        text = e.rb(e.arg(2) * 16 + e.arg(0) + 1, n).decode('latin-1')
        self.log.append('box ' + (text[:13] if text.startswith('already using') else text))
        e.pop_ret(4)

    def _said(self, e):
        n = e.rb(e.arg(6) * 16 + e.arg(4))[0]
        self.log.append('say ' + e.rb(e.arg(6) * 16 + e.arg(4) + 1, n).decode('latin-1').strip())
        e.pop_ret(12)

    def _effect(self, e):
        self.log.append('effect %d %d %d' % (e.arg(10) & 0xFF, self.which(e.arg(2), e.arg(4)), e.arg(0) & 0xFF))
        e.pop_ret(12)

    def _entry(self, e):
        p = e.arg(2) * 16 + e.arg(0)
        self.entries.append(e.arg(4) & 0xFF)
        e.wb(p, [e.rb(p)[0] + 1 & 0xFF])
        e.pop_ret(6)

    def _cast(self, e):
        self.log.append('cast %d %d' % (e.arg(8) & 0xFF, e.arg(6) & 0xFF))
        e.wb(e.arg(2) * 16 + e.arg(0), [self.cast_done])
        e.pop_ret(10)

    def _freed(self, e):
        p = e.arg(2) * 16 + e.arg(0)
        off, seg = struct.unpack('<HH', e.rb(p, 4))
        self.log.append('freed %d' % self.who(off, seg))
        e.wb(p, bytes(4))
        e.pop_ret(4)

    def _amount(self, e):
        self.log.append('max %d' % e.arg(6))
        e.pop_ret(8, min(self.amounts.pop(0), e.arg(6)))

    def _list(self, e):
        p = self.lists.pop(0) if self.lists else None
        head = e.arg(16), e.arg(18)
        self.shown = [bytes(x) for x in self.walk((head[1], head[0]), 0x2E, 0x2A)]
        if isinstance(p, int):      # the row of a list the routine made
            seg, off = head[1], head[0]
            for _ in range(p):
                off, seg = struct.unpack('<HH', e.rb(seg * 16 + off + 0x2A, 4))
            p = seg, off
        e.set_dsb(0xC0F8, 1 if p is None else 0)
        e.wb(self.pick_at(e), struct.pack('<HH', p[1], p[0]) if p else bytes(4))     # Escape: no row
        e.pop_ret(0x24, 0x1B if p is None else 0)

    # ---- the case
    def fresh(self, party, items=None, effects=None, mode=1, pool=(0, 0, 0), stock=(), casters=None):
        super().fresh(party, items, effects, mode, pool, stock)
        e = self.e
        self.entries, self.picks, self.shown = [], [], []
        self.casters = []
        for i, r in enumerate(self.recs):
            c = e.alloc(CASTER)
            e.wb(c[0] * 16, casters[i] if casters else bytes(CASTER))
            e.wb(r[0] * 16 + 0xC2, struct.pack('<HH', c[1], c[0]))
            fight = e.alloc(0x20)
            e.wb(r[0] * 16 + 0xBD, struct.pack('<HH', fight[1], fight[0]))
            self.casters.append(c)
        e.set_dsptr(TARGET, (0, 0))
        e.set_dsptr(0x87AA, self.recs[0])

    def record(self, i=0):
        r, items = super().record(i)
        r = bytearray.fromhex(r)
        r[0xC2:0xC6] = bytes(4)
        for a in list(range(0x81, 0x81 + 13 * 4)) + list(range(0xBD, 0xC1)):
            r[a] = 0
        return bytes(r).hex(), items

    def effects(self, i=0):
        at = self.recs[i][0] * 16 + 0x3A
        off, seg = struct.unpack('<HH', self.e.rb(at, 4))
        return [x.hex() for x in self.walk((seg, off), 9, 5)]

    def member(self):
        """A record the program could hold where a loop or a sum needs it (counts, the item number)."""
        r = self.rec()
        r[0xC2:0xC6] = bytes(4)
        return r

    def full(self, r, its):
        r[0x7C] = len(its)
        return dict(record=bytes(r).hex(), items=[bytes(i).hex() for i in its])

    # ---- the Items page
    def ready(self, n):
        g, out = self.rng, []
        types = [0x27, 0x27, 0x43, 0x43, 0x1E, 0x0C, 0x49, 0x1C, 0x4A]
        cases = []
        for _ in range(n):
            r = bytearray(g.randrange(256) for _ in range(REC))
            r[0xB6] = g.choice([0, 0, 1, 2, 3, g.randrange(256)])
            r[0x20], r[0x21] = g.choice([0, 1, 2, 5, 6, g.randrange(256)]), g.randrange(17)
            r[0x24] = g.choice([0, 1, 1, 2, 2, 3, g.randrange(256)])
            for a in range(0x45, 0x55):
                r[a] = g.choice([0, 0, 1, 5, 9, 10, 12, 0xFF])
            its = []
            for _ in range(g.randint(1, 7)):
                it = bytearray(g.randrange(256) for _ in range(ITEM))
                it[0x2E] = g.choice(types + [g.randrange(0x80) for _ in range(3)])
                it[0x34], it[0x36] = g.choice([0, 0, 1]), g.choice([0, 0, 1])
                it[0x35] = g.choice([0, 0x10, 0x20, 0x30, g.randrange(256)])
                it[0x3E] = g.choice([0x80, 0x81, 0x82, 0x83, 0x84, 0x85, 0x86, 0x88, 0x89, 0x89, 0, 1, g.randrange(256)])
                its.append(it)
            cases.append((r, its, [g.randrange(len(its)) if g.random() < 0.25 else -1 for _ in range(13)],
                          g.randrange(len(its)), g.choice([0, 5, 5, 1])))
        for t in range(0x80):
            r, its, eq, pick, mode = cases[t]
            its = [bytearray(i) for i in its]
            its[pick][0x2E], its[pick][0x34] = t, 0
            cases.append((r, its, eq, pick, mode))
        for r, its, eq, pick, mode in cases:
            c = dict(self.full(r, its), equipment=eq, pick=pick, mode=mode)
            self.fresh([r], [its], mode=mode)
            for k, j in enumerate(eq):
                p = self.nodes[0][j] if j >= 0 else (0, 0)
                self.e.wb(self.recs[0][0] * 16 + 0x81 + 4 * k, struct.pack('<HH', p[1], p[0]))
            self.e.call(self.at(0x92, 0x1717), self.nodes[0][pick])
            c['log'] = list(self.log)
            c['after'], c['items_after'] = self.record()
            out.append(c)
        return out

    def scrollish(self):
        """An item for Use, Drop and Trade: a third of them scrolls (ITEMS row byte the program tests)."""
        g = self.rng
        it = bytearray(self.item())
        it[0x2E] = g.choice([0x3D, 0x3E, 0x3F, 0x27, 0x4C, g.randrange(0x80), 1, 9])
        it[0x3C], it[0x3D] = g.choice([0, 1, 2, 5, 0x91]), g.choice([0, 1, 9, 0x31, 0x44, 0xA0, 0x40])
        it[0x3E] = g.choice([0, 1, 2, 5, 0x80, 0x83])
        return it

    def use(self, n):
        g, e, out = self.rng, self.e, []
        for _ in range(n):
            r = self.member()
            its = [self.scrollish() for _ in range(g.randint(1, 3))]
            r[0x45], r[0x4A], r[0x4B] = g.choice([0, 0, 0, 3, 0xFF]), g.choice([0, 0, 0, 7]), g.choice([0, 9, 10, 12, 12, 0xFF])
            r[0xCA] = g.randrange(2)
            k, mode = g.randrange(len(its)), g.choice([2, 4, 5, 5])
            c = dict(self.full(r, its), pick=k, mode=mode)
            self.fresh([r], [its], mode=mode)
            self.scroll = c['scroll'] = g.choice([0, 1, 3, 9, 0x31]) if 0x3C <= its[k][0x2E] else g.choice([1, 3])
            self.cast_done = c['castdone'] = g.randrange(2)
            self.rolls = [g.choice([1, 74, 75, 76, 77, 100])]
            c['roll'] = self.rolls[0]
            done = e.alloc(2)
            e.call(self.at(0x92, 0x1DD7), [*self.nodes[0][k], *done])
            c['done'], c['log'] = e.rb(done[0] * 16)[0], list(self.log)
            c['after'], c['items_after'] = self.record()
            out.append(c)
        return out

    def letgo(self, n):
        g, e, out = self.rng, self.e, []
        for _ in range(n):
            r, it = self.member(), self.scrollish()
            it[0x34] = g.choice([0, 0, 0, 1])
            it[0x3C:0x3F] = bytes(g.choice([0, 1, 0x85, 0x7F]) for _ in range(3))
            self.fresh([r], [[it]])
            self.answers = a = g.choice('YN')
            ok = e.call(self.at(0x92, 0x0EFB), self.nodes[0][0])
            out.append(dict(self.full(r, [it]), answer=a, log=list(self.log), ok=ok[0] & 0xFF))
        return out

    def piles(self, n):
        g, e, out = self.rng, self.e, {'halve': [], 'join': []}
        for _ in range(n):
            for op, off in (('halve', 0x1AFF), ('join', 0x1BE6)):
                r, base = self.member(), self.item()
                its = []
                for _ in range(g.randint(1, 6)):
                    it = bytearray(base) if g.random() < 0.8 else self.item()
                    it[0x39] = g.choice([0, 1, 2, 3, 20, 100, 200, 254, 255])
                    it[0x34], it[0x3C] = g.randrange(2), g.choice([0, 0, 0, 1, 2])
                    if g.random() < 0.1:
                        it[g.choice([0x2F, 0x30, 0x31, 0x2E, 0x32, 0x33, 0x36, 0x37, 0x3D, 0x3E])] ^= 1
                    its.append(it)
                k = g.randrange(len(its))
                c = dict(self.full(r, its), pick=k)
                self.fresh([r], [its])
                e.call(self.at(0x92, off), self.nodes[0][k])
                c['log'] = list(self.log)
                c['after'], c['items_after'] = self.record()
                out[op].append(c)
        return out

    def trade(self, n):
        g, e, out = self.rng, self.e, []
        for _ in range(n):
            party = [self.member() for _ in range(2)]
            its = [[self.item() for _ in range(g.randint(1, 4))], [self.item() for _ in range(g.choice([0, 1, 15, 16]))]]
            if g.random() < 0.3 and its[1]:
                its[1][0] = bytearray(its[0][0])
            for r, l in zip(party, its):
                r[0x7C] = len(l)
            k, to = g.randrange(len(its[0])), g.choice([-1, 0, 1, 1, 1, 1, 1])
            self.fresh(party, its)
            self.picks = [to]
            c = dict(members=[self.full(r, l) for r, l in zip(party, its)], pick=k, to=to)
            e.call(self.at(0x92, 0x1A28), self.nodes[0][k])
            c['log'] = list(self.log)
            c['target'] = self.who(e.dsw(TARGET), e.dsw(TARGET + 2))
            c['after'] = [self.record(i) for i in range(2)]
            out.append(c)
        return out

    def heal(self, n):
        g, e, out = self.rng, self.e, []
        for _ in range(n):
            party = [self.member() for _ in range(2)]
            for r in party:
                r[:16] = b'\x04NAME' + bytes(11)
                r[0x28], r[0xC7] = g.randint(1, 250), g.choice([0, 0, 0, 1, 4, 6, 7])
                r[0xD6] = g.choice([r[0x28], g.randint(0, r[0x28]), max(0, r[0x28] - 1)])
                r[0x21], r[0x48] = g.choice([3, 3, 0, 8]), g.choice([1, 5, 9, 14, 18])
            eff, mode, to = g.choice([[], [], [0x6D], [5, 0x6D], [5]]), g.choice([2, 4, 5, 1]), g.choice([-1, 0, 1])
            self.fresh(party, effects=eff, mode=mode)
            c = dict(records=[bytes(r).hex() for r in party], effects=eff, mode=mode, to=to)
            c['shown'] = e.call(self.at(0x92, 0x2E95), self.recs[0])[0] & 0xFF if self.gated(party[0], eff, mode) else 0
            self.picks = [to]
            e.call(self.at(0x92, 0x2F47), self.recs[0])
            c['log'] = list(self.log)
            c['after'], c['effects_after'] = [self.record(i)[0] for i in range(2)], [self.effects(i) for i in range(2)]
            out.append(c)
        return out

    @staticmethod
    def gated(r, eff, mode):
        """:2e95 leaves AL unset when its test fails: only the answer it does write is kept."""
        return r[0x21] == 3 and mode != 5 and r[0xC7] == 0 and 0x6D not in eff

    def caster(self, ids):
        g = self.rng
        b = bytearray(CASTER)
        for _ in range(g.choice([0, 1, 2, 6])):
            b[g.randrange(0x4A)] = g.choice(ids)
        b[0x4A] = g.choice([0, 1, 5])
        return b

    def pages(self, n):
        g, e, out = self.rng, self.e, {'view': [], 'page': []}
        for _ in range(n):
            for op, off in (('view', 0x0C66), ('page', 0x0FFA)):
                r, b = self.member(), self.caster([1, 0x81, 0x85, 5, 0x31])
                for a in (0x3F, 0x41, 0x43):
                    r[a:a + 2] = struct.pack('<H', g.choice([0, 0, 0, 7]))
                its = [self.item() for _ in range(g.choice([0, 1, 3]) if op == 'view' else g.choice([1, 15, 16]))]
                r[0x21], r[0x25] = g.choice([3, 3, 0]), g.choice([0, 0, 2])
                mode, use, eff, off5 = g.choice([0, 1, 2, 3, 4, 5, 6, 7]), g.randrange(2), g.choice([[], [0x6D]]), g.choice([0, 0, 1])
                c = dict(self.full(r, its), caster=bytes(b).hex(), mode=mode, use=use, effects=eff, nouse=off5)
                self.fresh([r], [its], eff, mode=mode, casters=[b])
                f = struct.unpack('<HH', e.rb(self.recs[0][0] * 16 + 0xBD, 4))
                e.wb(f[1] * 16 + f[0] + 2, [use])
                e.wb(self.globals[0] * 16 + 0xE5, [off5])
                self.menus = [7]
                done = e.alloc(2)
                e.call(self.at(0x92, off), done)
                c['entries'] = list(self.entries)
                out[op].append(c)
        return out

    # ---- coins
    def coins(self, n):
        g, e = self.rng, self.e
        out = {'give': [], 'dropcoins': [], 'takecoins': [], 'trademoney': [], 'dropmoney': []}
        for _ in range(n):
            for op in out:
                party, pool, mode = [self.member() for _ in range(2)], self.money(), g.choice([1, 2, 5, 6, 7])
                for r in party:
                    for a in (0x3F, 0x41, 0x43):
                        r[a:a + 2] = struct.pack('<H', g.choice([0, 1, g.randrange(300), g.randrange(3000)]))
                kind = g.choice([4, 5, 6])
                have = struct.unpack_from('<H', party[0], 0x37 + 2 * kind)[0]
                self.fresh(party, mode=mode, pool=pool)
                c = dict(records=[bytes(r).hex() for r in party], pool=pool, mode=mode, kind=kind)
                if op == 'give':
                    a = c['amount'] = g.randint(0, have)
                    p, q = e.alloc(4), e.alloc(4)
                    for v, r in ((p, self.recs[0]), (q, self.recs[1])):
                        e.wb(v[0] * 16, struct.pack('<HH', r[1], r[0]))
                    e.call(self.at(0x9D, 0x0306), [*p, *q, a, kind])
                elif op == 'dropcoins':
                    a = c['amount'] = g.randint(0, have)
                    e.call(self.at(0x9D, 0x0891), [*self.recs[0], a, kind])
                elif op == 'takecoins':
                    a = c['amount'] = min(65535, g.choice([0, pool[kind - 4], g.randrange(3000), pool[kind - 4] + 1]))
                    e.call(self.at(0x9D, 0x0912), [*self.recs[0], a, kind])
                else:
                    held = [k for k in (4, 5, 6) if struct.unpack_from('<H', party[0], 0x37 + 2 * k)[0]]
                    if not held:
                        continue    # the routines are entered with coins only
                    row = g.randrange(len(held))
                    self.lists, self.amounts = [row, None], [g.choice([0, 1, 40, 9999])]
                    self.picks = [1, -1]
                    c.update(row=row, amount=self.amounts[0], kind=held[row])
                    if op == 'trademoney':
                        e.call(self.at(0x92, 0x23A0))
                    else:
                        e.call(self.at(0x92, 0x26D0), [1])
                c['log'] = list(self.log)
                c['after'], c['pool_after'] = [self.record(i)[0] for i in range(2)], self.pool()
                out[op].append(c)
        return out

    def take(self, n):
        """The Take loop tpov_009d:0ac4: a row (the list has the kinds with money), the amount asked with the pool's low word as
        its limit, the take, and the list again until the pool is empty or Escape."""
        g, e, out = self.rng, self.e, []
        while len(out) < n:
            r, pool = self.member(), self.money()
            held = [k for k in (4, 5, 6) if pool[k - 4]]
            if not held:
                continue
            for a in (0x3F, 0x41, 0x43):
                r[a:a + 2] = struct.pack('<H', g.choice([0, 1, g.randrange(300)]))
            self.fresh([r], mode=6, pool=pool)
            c = dict(record=bytes(r).hex(), pool=pool)
            self.amounts = [g.choice([0, 1, 40, 700, 65535]) for _ in range(3)]
            c['amounts'] = list(self.amounts)
            self.lists, rows, plain = [g.randrange(len(held)), None], [], self._list
            # every list is noted; its first row is picked again and again (the pick of a row no longer there would fault)

            def listed(m, plain=plain, rows=rows):
                if len(rows) == 3:
                    self.lists = [None]
                elif rows:
                    self.lists = [0]
                plain(m)
                rows.append([x[1:1 + x[0]].decode('latin-1') for x in self.shown])
            self.ovr(0xE9, 0x1B82, listed)
            c['first'] = self.lists[0]
            e.call(self.at(0x9D, 0x0AC4))
            self.ovr(0xE9, 0x1B82, plain)
            c['rows'], c['log'] = rows, list(self.log)
            (c['after'], _), c['pool_after'] = self.record(), self.pool()
            out.append(c)
        return out

    def shoploop(self):
        """The shop's loop tpov_003e:06f3: the pool emptied at the entry, the words each time round, Pool and Share, and the way out
        with money left (No leaves, Yes goes back)."""
        e, out = self.e, []
        for coins, menus, answers in ((100, [6], ''), (0, [3, 6], ''), (100, [3, 6], 'N'), (100, [3, 6, 6], 'YN'),
                                      (100, [3, 4, 6], ''), (100, [3, 4, 3, 0x1B], 'N'), (100, [3, 2, 6], 'N')):
            party = [self.member() for _ in range(2)]
            for r in party:
                r[0x3F:0x45] = struct.pack('<3H', coins, coins, coins)
                r[0x3E], r[0xC7], r[0xC8] = 0, 0, 1     # both pool: Share and Take are offered when the case picks them
            self.fresh(party, pool=[500, 7, 9])
            words, now = [], []
            self.menus, self.answers, self.lists = list(menus), answers, [None]

            def few(m, now=now):
                now.append(m.arg(4) & 0xFF)
                m.pop_ret(6)

            def every(m, now=now):
                now[:] = range((m.arg(0) & 0xFF) + 1)
                m.pop_ret(2)

            def menu(m, now=now, words=words):
                words.append([list(now), self.pool()])
                now.clear()
                self._menu(m)
            self.ovr(0xE9, 0x00AB, few)
            self.ovr(0xE9, 0x00CB, every)
            self.ovr(0xE9, 0x0F1B, menu)
            e.call(self.at(0x3E, 0x06F3))
            self.ovr(0xE9, 0x00AB, self._entry)
            self.ovr(0xE9, 0x00CB, Emu.ret(2))
            self.ovr(0xE9, 0x0F1B, self._menu)
            out.append(dict(records=[bytes(r).hex() for r in party], menus=menus, answers=answers, words=words,
                            after=[self.record(i)[0] for i in range(2)], pool_after=self.pool()))
        return out

    # ---- loot
    def loot(self, n):
        g, e, out = self.rng, self.e, {'takeitems': [], 'loot': []}
        for _ in range(n):
            r, stock = self.member(), [self.item() for _ in range(g.randint(1, 4))]
            its = [self.item() for _ in range(g.choice([0, 2, 14, 15, 16]))]
            if its and g.random() < 0.3:
                stock[0] = bytearray(its[0])
            c = self.full(r, its)
            c['treasure'] = [bytes(i).hex() for i in stock]
            self.fresh([r], [its], mode=6, stock=stock)
            order = g.sample(range(len(stock)), g.randint(1, len(stock)))
            c['picks'] = order
            self.lists = [self.stock[i] for i in order] + [None]
            e.call(self.at(0x3B, 0x0CE8))
            c['log'] = [x for x in self.log if x.startswith('box')]
            c['after'], c['items_after'] = self.record()
            c['treasure_after'] = [x.hex() for x in self.walk((e.dsw(LIST + 2), e.dsw(LIST)), ITEM, 0x2A)]
            out['takeitems'].append(c)

            r, b = self.member(), self.caster([5, 0x0B, 0x4D, 0x67, 0x85, 0x67, 3])
            stock, pool = [self.item() for _ in range(g.choice([0, 1, 2]))], g.choice([[0, 0, 0], self.money()])
            self.fresh([r], [[]], mode=6, pool=pool, stock=stock, casters=[b])
            r[0x7C] = 0
            c = dict(record=bytes(r).hex(), caster=bytes(b).hex(), pool=pool, treasure=len(stock))
            self.menus, self.answers = [5], 'N'     # a first pass finds out whether the line has Detect
            e.call(self.at(0x3B, 0x0EED))
            c['entries'] = list(self.entries)
            if 4 in c['entries']:
                self.entries, self.log, self.answers, self.menus = [], [], 'N', [4, 5]
                e.call(self.at(0x3B, 0x0EED))
                c['cast'] = int(next(x for x in self.log if x.startswith('cast')).split()[1])
            else:
                c['cast'] = 0
            out['loot'].append(c)
        return out

    def after(self, n):
        g, e, out = self.rng, self.e, []
        ids = self.ended = list(e.rb(e.ds(0x455D), 0x13))
        for _ in range(n):
            members, monsters = g.randint(1, 4), g.randint(0, 3)
            party = [self.member() for _ in range(members + monsters)]
            alive = g.random() < 0.6    # the size is above the members: with none in play the program divides by 0
            for i, r in enumerate(party):
                r[0xC7] = g.choice([0, 0, 1, 3, 4, 5, 6, 7, 8]) if alive or i >= members else g.choice([4, 5, 6, 7, 8, 3])
                r[0xC8] = int(r[0xC7] in (0, 1)) if g.random() < 0.9 else g.randrange(2)
                r[0xC9] = g.choice([0, 0, 0, 0, 1]) if i < members else g.choice([1, 1, 1, 0])
                r[0x3E] = g.choice([0, 0, 0, 0xB3]) if i < members else g.choice([0x80, 0xB3, 0])
                r[0x28], r[0xD6] = g.randint(1, 200), g.choice([0, 0, 5, 60])
            its = [[self.item() for _ in range(g.choice([0, 0, 1]))] for _ in party]
            stock, pool = [self.item() for _ in range(g.randrange(2))], self.money()
            self.fresh(party, its, mode=5, pool=pool, stock=stock)
            nps = [int(i >= members) for i in range(len(party))]
            for i, np in enumerate(nps):
                f = struct.unpack('<HH', e.rb(self.recs[i][0] * 16 + 0xBD, 4))
                e.wb(f[1] * 16 + f[0] + 0x13, [np])
            c = dict(records=[bytes(r).hex() for r in party], items=[[bytes(i).hex() for i in l] for l in its], notparty=nps,
                     treasure=[bytes(i).hex() for i in stock], pool=pool, mirror=g.choice([0, 0, 0, 1]),
                     noitems=g.choice([0, 0, 1]), size=members + g.choice([1, 1, 2]), duel=int(g.random() < 0.06),
                     noexp=g.choice([0, 0, 0, 1]))
            for w, k in ((MIRROR, 'mirror'), (NOITEMS, 'noitems'), (SIZE, 'size')):
                self.cell(w, c[k])
            for w in (RESULT, COUNT, 0x85E, 0x860, 0x862):
                self.cell(w, 9)
            e.set_dsb(DUEL, c['duel'])
            e.set_dsb(0x8C50, 0)
            for a, v in ((0x1F5, c['noexp']), (0x1F8, 0)):
                e.wb(self.globals[0] * 16 + a, [v])
            self.menus, self.answers = [5], 'N'
            e.call(self.at(0x3B, 0x1318))
            c['removed'] = [x for x in self.log if x.startswith('remove')]
            c['recalculated'] = [int(x.split()[1]) for x in self.log if x.startswith('stat')]
            c['loot'] = list(self.entries)
            order, p = [], (e.dsw(HEAD), e.dsw(HEAD + 2))
            while p != (0, 0):
                order.append(self.who(*p))
                p = struct.unpack('<HH', e.rb(p[1] * 16 + p[0] + 0xB9, 4))
            c['left'], c['current'] = order, self.who(e.dsw(CUR), e.dsw(CUR + 2))
            c['after'] = [self.record(i) for i in order]
            c['pool_after'] = self.pool()
            c['cells'] = {'%X' % w: e.rb(self.area[0] * 16 + e.dsw(w))[0] for w in (RESULT, COUNT, SIZE, *CELLS)}
            c['globals'] = [e.rb(self.globals[0] * 16 + a)[0] for a in (0x1F5, 0x1F8)]
            c['leave'], c['found'], c['mode_after'] = e.dsb(0x8C5A), e.dsb(FOUND), e.dsb(MODE)
            c['treasure_after'] = len(self.walk((e.dsw(LIST + 2), e.dsw(LIST)), ITEM, 0x2A))
            out.append(c)
        return out

    def display(self):
        """Every effect id, eight to a member, and one member without effects."""
        e, out = self.e, []
        for first in list(range(0, 256, 8)) + [None]:
            ids = [] if first is None else list(range(first, first + 8))
            r = self.member()
            r[0], r[1:16] = 4, b'NAME' + bytes(11)
            self.fresh([r], effects=ids, mode=2)
            e.call(self.at(0x57, 0x15AA))
            out.append(dict(effects=ids, rows=[[x[1:1 + x[0]].decode('latin-1'), x[0x29]] for x in self.shown]))
        return out


    def sheet(self, n):
        """The character page: its texts, and the record after (the page recalculates the movement 0xD7)."""
        e, g, out, said = self.e, self.rng, [], []
        kept = dict(e.traps)
        for unit, off in ((0x92, 0x006E), (0x92, 0x05FF)):
            del e.traps[e.unit_linear(self.at(unit, off))[0]]

        def text(m):
            p = m.arg(2) * 16 + m.arg(0)
            said.append([m.arg(8) & 0xFF, m.arg(10) & 0xFF, m.arg(6) & 0xFF, m.rb(p + 1, m.rb(p)[0]).decode('latin-1')])
            m.pop_ret(12)
        e.trap_start(0, 0x51AA, text)
        for _ in range(n):
            r = self.member()
            r[0], r[1:16] = 4, b'NAME' + bytes(11)
            r[0x20], r[0x21], r[0x55], r[0x56] = g.randrange(1, 7), g.randrange(17), g.randrange(2), g.randrange(9)
            r[0x22], r[0x23], r[0x24] = g.randrange(4), g.randrange(1, 8), g.randrange(3)
            for a in range(0x45, 0x4D):
                r[a] = g.choice([0, 0, 0, 1, 9, 14, 0xFF])
            r[0xC7] = g.randrange(9)
            r[0xC9] = g.choice([0, 1])
            for a in range(0x81, 0x81 + 13 * 4):
                r[a] = 0
            eff = g.sample([0x27, 0x2A, 9, 3], g.randrange(3))
            c = dict(record=bytes(r).hex(), effects=eff)
            self.fresh([r], effects=eff, mode=2)
            said.clear()
            e.call(self.at(0x92, 0x006E))
            c['texts'], c['after'] = [list(x) for x in said], self.record()[0]
            out.append(c)
        e.traps.clear()
        e.traps.update(kept)
        return out


def main(gamedir, outdir):
    o = Oracle(gamedir)
    e = o.e
    d = {'program': 'DKoK v1.10'}
    d['ready'] = o.ready(600)
    d['use'] = o.use(500)
    d['letgo'] = o.letgo(200)
    d.update(o.piles(200))
    d['trade'] = o.trade(200)
    d['heal'] = o.heal(150)
    d.update(o.pages(200))
    d.update(o.coins(150))
    d.update(o.loot(200))
    d['after'] = o.after(300)
    d['ended'] = o.ended
    d['display'] = o.display()
    d['sheet'] = o.sheet(200)
    d['take'] = o.take(150)
    d['shoploop'] = o.shoploop()
    d['area'] = {'%X' % w: e.dsw(w) for w in (RESULT, COUNT, SIZE, *CELLS)}
    os.makedirs(outdir, exist_ok=True)
    with open(os.path.join(outdir, 'items.json'), 'w') as f:
        json.dump(d, f, separators=(',', ':'))
    print({k: len(v) for k, v in d.items() if isinstance(v, list)})


if __name__ == '__main__':
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    main(sys.argv[1], sys.argv[2])
