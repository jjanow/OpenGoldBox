#!/usr/bin/env python3
"""The temple and shop menu loops, the heal list, the cure-anyway question, the shop's stock page and the camp's Cast
menu from the program itself (v1.3, por_emu.py / unicorn), for GoldBox.Client's VenueMenuProgramTests
(docs/re/shop-format.md "Temple", "Buy", "Extended keys in the venue menus"; camp.md "View from the camp, shop, temple
and loot menu").

Usage: python3 -I por_venuemenu_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

Set-up as por_venue_oracle.py (its VenueOracle on por_spell_oracle.py's Oracle: GetMem from the emulator's arena, the
effect handlers built). Sections (fixed seeds):
- temple / shop: the loops 0x5280 / 0x7212 on a party of 1-6 (list DS:5D96, current DS:5D92). The menu routine 0x2CC8C
  is scripted (a hotkey of the line it is given, or an extended key with the keypad's scan code; E at the end) and
  logged with the line, the key and the current member. Trapped and logged: View 0x21AED, Take 0x25974, Pool 0x25191
  (it puts made-up money in the pool DS:67F4, so the seven-word line and the exit question come up), Share 0x252C3
  (empties the pool), Buy 0x7035, the heal list's entries (0x47C0, 0x4864, 0x4978, 0x4CC8, 0x4A87, 0x4DB1, 0x4E9F),
  the exit question 0x8B57 (scripted 0 / 1), the text routine START 0x77F8 (string, colour), the box clear START 0x7E63,
  the redraw START 0x3379, the party list START 0x1307, the windows START 0x41F8, the fixed-cell text START 0x76B6,
  the naming routine START 0x0FE2 (counted). Run for real: the pool test 0x25C07, the party selection 0x23819 (Home /
  End), the appraiser 0x2663B (its own menu answered E), the heal list 0x4F4E with its list routine 0x2D669 scripted
  (a key H, Return or 0 and a row; logged with the rows, the position word passed in, the title and the word).
  Events inside the heal list and the appraiser are tagged so the loop's own calls stand apart.
- cureAnyway: the heal list's entries called on a character without the condition, so 0x458A runs for real: its
  member text START 0x228C (text, member, row / pause bytes), its question through the yes/no 0x2D9A0 (prompt and
  colours, scripted Y / N), START 0x2383; the pay question 0x4636 trapped (logged, answers N).
- page: the stock page 0x6D04(var position, var list, var item, var key) called directly on a stock list DS:6810 of 1-24
  items with names cached in them; the list routine 0x2D669 scripted and logged (rows, position, prompt, word, window),
  the window START 0x41F8 logged, START 0x0FE2 counted. Out: the stock before / after, the item and key returned.
- campCast: the camp's Cast 0x17CD2 with its check 0x17B9D (scripted 0 / 1), the spell page 0x239D6 (scripted: a spell
  of the member's memorised list or 0, the not-empty byte; its position word logged), the cast 0x27C38, START 0x228C,
  0x3F10, 0x4047 and 0x3379 trapped and logged; DS:6DB5 logged after.
The output holds the program's texts and belongs in tests/fixtures-private only.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from por_venue_oracle import VenueOracle, TEMPLE_ENTRIES, ITEM  # noqa: E402

TEMPLE, SHOP, HEAL, CURE_ANYWAY, PAY, PAGE, BUY = 0x5280, 0x7212, 0x4F4E, 0x458A, 0x4636, 0x6D04, 0x7035
MENU, LIST, YESNO, HELPER = 0x2CC8C, 0x2D669, 0x2D9A0, 0x8B57
VIEW, TAKE, POOL, SHARE, APPRAISE, SELECT, POOLTEST = 0x21AED, 0x25974, 0x25191, 0x252C3, 0x2663B, 0x23819, 0x25C07
CAST_MENU, CHECK, SPELL_PAGE, CAST = 0x17CD2, 0x17B9D, 0x239D6, 0x27C38
# START linear addresses (segment 0)
TEXT, CLEAR, REDRAW, ROSTER, WINDOW, FIXED, NAME = 0x77F8, 0x7E63, 0x3379, 0x1307, 0x41F8, 0x76B6, 0x0FE2
MESSAGE, ROW_CLEAR, FRAME, BOX = 0x228C, 0x2383, 0x3F10, 0x4047
ENTRY_OFFS = sorted({w for w, _ in TEMPLE_ENTRIES})
NAMES = ['ANNA', 'BEN', 'CORWIN', 'DELIA', 'EMBER', 'FARAMOND WISE']


def pstr(e, seg, off):
    b = e.rb(seg * 16 + off, 256)
    return b[1:1 + b[0]].decode('latin-1')


def pstr_arg(em, k):
    return pstr(em, em.arg(k + 2), em.arg(k))


class MenuOracle(VenueOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        self.st = {'ctx': [], 'log': []}

    def untrap(self, ovroff):
        self.e.traps.pop(self.e.unit_linear(ovroff)[0], None)

    def log(self, *x):
        self.st['log'].append(list(x))

    def ctx(self):
        return self.st['ctx'][-1][0] if self.st['ctx'] else ''

    def leave(self, em):
        # the instruction after the call can also be a join point of the caller: leave only once the stack is back
        sp = em.stack()
        while self.st['ctx'] and self.st['ctx'][-1][1] < sp:
            self.st['ctx'].pop()

    def enter(self, name, sub=None):
        """Logged on entry, then runs: the context is set until the routine returns to its caller."""
        def f(em):
            if sub:
                self.log('sub', sub, self.cur())
            ip, cs = struct.unpack('<HH', em.rb(em.stack(), 4))
            lin = cs * 16 + ip
            self.st['ctx'].append((name, em.stack()))
            if lin not in em.traps:
                em._trap(lin, self.leave)
        return f

    def cur(self):
        p = self.e.dsptr(0x5D92)
        return self.st['ptrs'].index(p) if p in self.st['ptrs'] else -1

    def party(self, rnd, size):
        members = []
        for k in range(size):
            rec = self.record(rnd)
            nm = NAMES[k].encode()
            rec[0:16] = bytes([len(nm)]) + nm + bytes(15 - len(nm))
            struct.pack_into('<H', rec, 0x92, rnd.choice([0, 0, 0, 1, 3]))
            struct.pack_into('<H', rec, 0x94, rnd.choice([0, 0, 0, 2]))
            members.append({'record': rec.hex(), 'effects': [], 'items': []})
        return members

    # ---- temple and shop loops ------------------------------------------------------------------------------------
    def loops(self, rnd, n, shop):
        e = self.e
        st = self.st
        log = self.log

        def menu(em):
            line = pstr_arg(em, 14)
            if self.ctx() == 'appraise':
                key, ext = ord('E'), 0
                log('appraiseMenu', line)
            else:
                r = st['rnd']
                words = line.split()
                if st['passes'] >= st['limit']:
                    key, ext = ord('E'), 0
                elif r.random() < 0.3:
                    key, ext = r.choice([0x42, 0x56, 0x54, 0x53, 0x41, 0x47, 0x4F, 0x48, 0x50, 0x47, 0x4F]), 1
                else:
                    key, ext = ord(r.choice(words)[0].upper()), 0
                st['passes'] += 1
                log('menu', line, key, ext, self.cur(), list(struct.unpack('<7I', em.rb(em.ds(0x67F4), 28))))
            em.wb(em.arg(2) * 16 + em.arg(0), [ext])
            em.pop_ret(22, key)

        def sub(name, nbytes, pool=None):
            def f(em):
                log('sub', name, self.cur())
                if pool is not None:
                    p = pool()
                    em.wb(em.ds(0x67F4), struct.pack('<7I', *p))
                    log('pool', p)
                em.pop_ret(nbytes)
            return f

        def made_pool():
            r = st['rnd']
            return [r.choice([0, 0, 1, 50, 300, 70000]) for _ in range(7)] if r.random() < 0.8 else [0] * 7

        def entry(k, nbytes):
            def f(em):
                log('cure', k if nbytes == 0 else k + em.arg(0) - 1, self.cur())
                em.pop_ret(nbytes)
            return f

        def lst(em):
            # 0x2D669(var item, var position, var flag, 1/0, list, bottom, right, top, left, 15, 10, 13, word, prompt)
            off, sg = em.arg(14), em.arg(16)
            rows, nodes = [], []
            while (sg, off) != (0, 0) and len(rows) < 64:
                rows.append(pstr(em, sg, off))
                nodes.append((sg, off))
                off, sg = struct.unpack('<HH', em.rb(sg * 16 + off + 0x2A, 4))
            pos = struct.unpack('<H', em.rb(em.arg(6) * 16 + em.arg(4), 2))[0]
            r = st['rnd']
            if st['hpasses'] >= st['hlimit'] or r.random() < 0.15:
                key, row = r.choice([0, 0, 13]), (9 if r.random() < 0.5 else None)
                if row is None:
                    key = 0
            else:
                key, row = r.choice([ord('H'), 13]), r.randrange(len(rows))
            st['hpasses'] += 1
            log('page', rows, pos, st.get('title', ''), pstr_arg(em, 32), pstr_arg(em, 36),
                [em.arg(k) & 0xFF for k in (24, 22, 20, 18)], key, row)
            if row is not None:
                em.wb(em.arg(2) * 16 + em.arg(0), struct.pack('<HH', nodes[row][1], nodes[row][0]))
                em.wb(em.arg(6) * 16 + em.arg(4), struct.pack('<H', row))
            em.pop_ret(40, key)

        def fixed(em):
            if self.ctx() == 'heal':
                st['title'] = pstr_arg(em, 0)
            em.pop_ret(10)

        def tagged(name, nbytes):
            def f(em):
                c = self.ctx()
                log(name if not c else c + ':' + name)
                em.pop_ret(nbytes)
            return f

        def text(em):
            # START 0x77F8 as Ghidra lists it (text, clear, colour, top, right, bottom, left): the text pushed last
            log('text', pstr_arg(em, 0), em.arg(4) & 0xFF, em.arg(6) & 0xFF)
            em.pop_ret(16)

        def helper(em):
            a = st['rnd'].choice([0, 1, 1]) if st['passes'] < st['limit'] + 2 else 1
            log('exitq', pstr_arg(em, 10), a)
            em.pop_ret(18, a)

        e.trap_ovr(MENU, menu)
        e.trap_ovr(VIEW, sub('VIEW', 4))
        e.trap_ovr(TAKE, sub('TAKE', 0, lambda: [0] * 7 if st['rnd'].random() < 0.5
                             else list(struct.unpack('<7I', e.rb(e.ds(0x67F4), 28)))))
        e.trap_ovr(POOL, sub('POOL', 0, made_pool))
        e.trap_ovr(SHARE, sub('SHARE', 0, lambda: [0] * 7))
        e.trap_ovr(BUY, sub('BUY', 0))
        for w, a in TEMPLE_ENTRIES:
            if a is None or a == 1:
                e.trap_ovr(w, entry([x for x, _ in TEMPLE_ENTRIES].index(w), 0 if a is None else 2))
        e.trap_ovr(HELPER, helper)
        e.trap_ovr(LIST, lst)
        e.trap_ovr(HEAL, self.enter('heal', 'HEAL'))
        e.trap_ovr(APPRAISE, self.enter('appraise', 'APPRAISE'))
        e.trap_ovr(SELECT, self.enter('select'))
        e.trap_start(0, TEXT, text)
        e.trap_start(0, CLEAR, tagged('clear', 8))
        e.trap_start(0, REDRAW, tagged('redraw', 0))
        e.trap_start(0, ROSTER, tagged('roster', 4))
        e.trap_start(0, WINDOW, tagged('window', 16))
        e.trap_start(0, FIXED, fixed)
        e.trap_start(0xBA, 0x1816, Emu.ret(10))
        out = []
        for _ in range(n):
            size = rnd.randint(1, 6)
            members = self.party(rnd, size)
            ptrs = self.build(members)
            cur = rnd.randrange(size)
            e.set_dsptr(0x5D92, ptrs[cur])
            pool = [rnd.choice([0, 5, 70000]) for _ in range(7)]
            e.wb(e.ds(0x67F4), struct.pack('<7I', *pool))
            items = []
            for _ in range(rnd.choice([0, 0, 1, 3])):
                items.append(e.alloc(ITEM))
            for a, b in zip(items, items[1:] + [None]):
                e.wb(self.lin(a) + 0x2A, struct.pack('<HH', b[1], b[0]) if b else b'\0\0\0\0')
            e.set_dsptr(0x6810, items[0] if items else (0, 0))
            e.set_dsb(0x49F3, 0)
            e.set_dsb(0x6DC0, 0xEE)
            st.update(ctx=[], log=[], ptrs=ptrs, passes=0, limit=rnd.randint(1, 12), hpasses=0, hlimit=rnd.randint(1, 5),
                      rnd=random.Random(rnd.getrandbits(32)), title='')
            self.counts = {}
            e.call(SHOP if shop else TEMPLE)
            out.append({'members': members, 'current': cur, 'pool': pool, 'items': len(items), 'log': list(st['log']),
                        'names': self.counts.get('name', 0), 'mode': e.dsb(0x49F3), 'b6dc0': e.dsb(0x6DC0),
                        'currentAfter': self.cur(),
                        'poolAfter': list(struct.unpack('<7I', e.rb(e.ds(0x67F4), 28)))})
        return out

    # ---- the cure-anyway question --------------------------------------------------------------------------------
    def cure_anyway(self, rnd, n):
        e = self.e
        st = self.st
        log = self.log
        self.untrap(CURE_ANYWAY)

        def message(em):
            # START 0x16EC(member, text, row, pause): the pause byte pushed last
            log('message', pstr_arg(em, 4), em.arg(2) & 0xFF, em.arg(0) & 0xFF, int((em.arg(10), em.arg(8)) == st['who']))
            em.pop_ret(12)

        def yesno(em):
            # 0x2D9A0(prompt, 13, 10, 15) in push order: the 15 pushed last
            a = st['answers'].pop(0) if st['answers'] else ord('N')
            log('yesno', pstr_arg(em, 6), [em.arg(k) & 0xFF for k in (4, 2, 0)], a)
            em.pop_ret(10, a)

        def pay(em):
            log('pay')
            em.pop_ret(6, 0)

        e.trap_start(0, MESSAGE, message)
        e.trap_start(0, ROW_CLEAR, lambda em: (log('rowClear'), em.pop_ret(0)))
        e.trap_ovr(YESNO, yesno)
        e.trap_ovr(PAY, pay)
        out = []
        # entries with an absent-condition test: 0 blindness, 1 disease, 5 poison, 6 raise, 7 curse, 8 stone
        for i in range(n):
            entry = [0, 1, 5, 6, 7, 8][i % 6]
            rec = self.record(rnd)
            rec[0x10C] = 0 if rnd.random() < 0.8 else rnd.choice([1, 4, 5])
            rec[0x10D] = 1
            effects = []
            if rnd.random() < 0.3:
                x = rnd.choice([33, 31, 34, 55, 22, 15, 32, 8, 1])
                effects.append(bytes([x, 10, 0, 0, 1]).hex())
            ptrs = self.build([{'record': rec.hex(), 'effects': effects, 'items': []}])
            e.set_dsptr(0x5D92, ptrs[0])
            e.set_dsb(0x49F3, 1)
            e.set_dsb(0x681F, 0)
            e.set_dsptr(0x6C95, (0, 0))
            answers = [rnd.choice([ord('Y'), ord('N')])]
            st.update(log=[], answers=list(answers), who=ptrs[0])
            where, arg = TEMPLE_ENTRIES[entry]
            e.call(where, [arg] if arg is not None else [])
            out.append({'entry': entry, 'record': rec.hex(), 'effects': effects, 'answers': answers,
                        'log': list(st['log'])})
        return out

    # ---- the shop's stock page ------------------------------------------------------------------------------------
    def page(self, rnd, n):
        e = self.e
        st = self.st
        log = self.log

        def lst(em):
            off, sg = em.arg(14), em.arg(16)
            rows, nodes = [], []
            while (sg, off) != (0, 0) and len(rows) < 64:
                rows.append(pstr(em, sg, off))
                nodes.append((sg, off))
                off, sg = struct.unpack('<HH', em.rb(sg * 16 + off + 0x2A, 4))
            pos = struct.unpack('<H', em.rb(em.arg(6) * 16 + em.arg(4), 2))[0]
            r = st['rnd']
            key = r.choice([ord('B'), 13, 0, ord('E')])
            row = r.randrange(len(rows))
            log('list', rows, pos, pstr_arg(em, 32), pstr_arg(em, 36), [em.arg(k) & 0xFF for k in (24, 22, 20, 18)],
                em.arg(12) & 0xFF, key, row)
            em.wb(em.arg(2) * 16 + em.arg(0), struct.pack('<HH', nodes[row][1], nodes[row][0]))
            em.wb(em.arg(6) * 16 + em.arg(4), struct.pack('<H', row))
            em.pop_ret(40, key)

        def window(em):
            log('window', pstr_arg(em, 0), [em.arg(k) & 0xFF for k in (4, 6, 8, 10, 12, 14)])
            em.pop_ret(16)

        e.trap_ovr(LIST, lst)
        e.trap_start(0, WINDOW, window)
        out = []
        letters = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ +-'
        for _ in range(n):
            e.reset_heap()
            stock = []
            for _ in range(rnd.choice([1, 1, 2, 5, 19, 20, 24])):
                it = bytearray(ITEM)
                ln = rnd.choice([0, 1, 5, 12, 20, 28, 29, 30, 31, 40])
                nm = ''.join(rnd.choice(letters) for _ in range(ln)).encode()
                it[0] = ln
                it[1:1 + ln] = nm
                it[0x2E] = rnd.randrange(1, 100)
                struct.pack_into('<H', it, 0x3A, rnd.choice([0, 0, 1, 9, 10, 150, 1000, 9999, 30000, 65535]))
                stock.append(it)
            ptrs = [e.alloc(ITEM) for _ in stock]
            for p, it, nxt in zip(ptrs, stock, ptrs[1:] + [None]):
                b = bytearray(it)
                b[0x2A:0x2E] = struct.pack('<HH', nxt[1], nxt[0]) if nxt else b'\0\0\0\0'
                e.wb(self.lin(p), bytes(b))
            e.set_dsptr(0x6810, ptrs[0])
            var = e.alloc(16)
            position = rnd.choice([0, 1, 1, 2, len(stock) - 1, 0xFFFF])
            e.wb(self.lin(var), struct.pack('<HIIB', position, 0xEEEEEEEE, 0xEEEEEEEE, 0xEE))
            st.update(log=[], rnd=random.Random(rnd.getrandbits(32)))
            self.counts = {}
            vs, vo = var
            # (var position, var list, var item, var key): the key is pushed first
            e.call(PAGE, [vs, vo + 10, vs, vo + 6, vs, vo + 2, vs, vo])
            b = e.rb(self.lin(var), 11)
            item = struct.unpack('<HH', b[6:10])
            out.append({'stock': [bytes(x).hex() for x in stock], 'position': position, 'log': list(st['log']),
                        'positionAfter': struct.unpack('<H', b[0:2])[0], 'key': b[10],
                        'item': ptrs.index((item[1], item[0])) if (item[1], item[0]) in ptrs else -1,
                        'names': self.counts.get('name', 0),
                        'stockAfter': [e.rb(self.lin(p), ITEM).hex() for p in ptrs]})
        return out

    # ---- the camp's Cast menu ----------------------------------------------------------------------------------------
    def camp_cast(self, rnd, n):
        e = self.e
        st = self.st
        log = self.log

        def check(em):
            a = st['check']
            log('check', em.arg(0) & 0xFF, a)
            em.pop_ret(2, a)

        def spell_page(em):
            # 0x239D6(var notEmpty, var position, 1, 0): the not-empty var is pushed last
            pos = struct.unpack('<H', em.rb(em.arg(6) * 16 + em.arg(4), 2))[0]
            mem = st['memorised']
            r = st['rnd']
            if not mem or st['passes'] >= st['limit'] or r.random() < 0.2:
                spell = 0
            else:
                spell = r.choice(mem)
            st['passes'] += 1
            em.wb(em.arg(2) * 16 + em.arg(0), [1 if mem else 0])
            log('page', pos, em.arg(8) & 0xFF, em.arg(10) & 0xFF, spell, 1 if mem else 0)
            em.pop_ret(12, spell)

        def cast(em):
            log('cast', em.arg(8) & 0xFF, em.arg(6) & 0xFF, em.arg(4) & 0xFF)
            em.pop_ret(10)

        def message(em):
            log('message', pstr_arg(em, 4), em.arg(2) & 0xFF, em.arg(0) & 0xFF)
            em.pop_ret(12)

        e.trap_ovr(CHECK, check)
        e.trap_ovr(SPELL_PAGE, spell_page)
        e.trap_ovr(CAST, cast)
        e.trap_start(0, MESSAGE, message)
        e.trap_start(0, FRAME, lambda em: (log('frame', [em.arg(k) & 0xFF for k in (0, 2, 4, 6, 8)]), em.pop_ret(10)))
        e.trap_start(0, BOX, lambda em: (log('box', [em.arg(k) & 0xFF for k in (0, 2, 4, 6)]), em.pop_ret(8)))
        e.trap_start(0, REDRAW, lambda em: (log('redraw'), em.pop_ret(0)))
        out = []
        for _ in range(n):
            members = self.party(rnd, 1)
            ptrs = self.build(members)
            e.set_dsptr(0x5D92, ptrs[0])
            e.set_dsptr(0x6DB5, ptrs[0])
            mem = [] if rnd.random() < 0.3 else [rnd.choice([1, 2, 3, 5, 0x21, 0x22, 0x23, 0x24]) for _ in range(rnd.randint(1, 5))]
            st.update(log=[], check=rnd.choice([1, 1, 1, 0]), memorised=mem, passes=0, limit=rnd.randint(0, 4),
                      rnd=random.Random(rnd.getrandbits(32)))
            e.call(CAST_MENU)
            out.append({'members': members, 'memorised': mem, 'log': list(st['log']), 'remembered': list(e.dsptr(0x6DB5))})
        return out


def main(argv):
    if len(argv) != 3:
        print(__doc__, file=sys.stderr)
        return 2
    data = {'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/por_venuemenu_oracle.py)'}
    data['temple'] = MenuOracle(argv[1]).loops(random.Random(0x5280), 400, shop=False)
    data['shop'] = MenuOracle(argv[1]).loops(random.Random(0x7212), 400, shop=True)
    data['cureAnyway'] = MenuOracle(argv[1]).cure_anyway(random.Random(0x458A), 300)
    data['page'] = MenuOracle(argv[1]).page(random.Random(0x6D04), 300)
    data['campCast'] = MenuOracle(argv[1]).camp_cast(random.Random(0x17CD2), 300)
    with open(argv[2], 'w') as f:
        json.dump(data, f, separators=(',', ':'))
    for k, v in data.items():
        if isinstance(v, list):
            print(k, len(v))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
