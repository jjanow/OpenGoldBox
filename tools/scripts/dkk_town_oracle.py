#!/usr/bin/env python3
"""Death Knights of Krynn v1.10: money, shop, temple and after-combat routines run by the program itself (por_emu.py,
unicorn) on made-up records, for GoldBox.Core's DkkTownProgramTests (rows: docs/re/dkk-routine-ledger.md, lane T).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E dkk_town_oracle.py GAMEDIR OUTDIR

Writes town.json, one list per routine. A record is the program's 216 bytes (the caster part is not read here).
- buy tpov_003e:0453 (with the price list :00b1 and the copy :033b), sell tpov_0092:2077, identify :21d3;
- pool tpov_009d:03b9, share :04dc, appraise :0dc2 (one stone, then Exit);
- cures: the temple's entries tpov_0038:0053 to :045f with spells tpov_00a3:4196 (raise) and :2326 (restoration);
  resurrection tpov_00a3:1f70;
- sharexp tpov_003b:0000, award :02fa (with tpov_00cf:38c7, able to train), summary :09b7.
Trapped: texts, menus, yes / no, the item namer, memory (GetMem, item nodes), the ability recalculation tpov_00cf:0e46 and the
class one tpov_00e5:050b (their own oracle: dkk_party_oracle.py), effect removal, the heal, the dice (the case's rolls).
No game text is stored: a line is its DS offset. The class tables go in as the program holds them (private fixture).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC, ITEM = 0xD8, 0x3F
CUR, HEAD, MODE, AREA, GLOBALS = 0xA2C2, 0xA2C6, 0x8C4E, 0x8C31, 0x8C2D
POOL, LIST, THROWN, DUEL, OUT, WON, FOUND, FLED = 0xBE48, 0xBE64, 0xB3A8, 0xDB64, 0xDB65, 0xDB6A, 0x84C0, 0x84C1
RESULT, NOITEMS, MIRROR, SIZE, CLASS = 0x83E, 0x852, 0x854, 0x858, 0x85C   # DS words: a cell's offset in the area
DUMPS = [(0x0584, 0xE4), (0x7100, 0x1300)]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            with open(os.path.join(gamedir, f), 'rb') as h:
                return h.read()
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        self.e = e = Emu(find(gamedir, 'START.EXE'), find(gamedir, 'GAME.OVR'))
        if e.dseg != 0xBCE:
            raise SystemExit('not Death Knights v1.10 (data segment %#x)' % e.dseg)
        self.unit = {p: fo for fo, _, p in e.units}
        self.rng = random.Random(23100)
        self.log, self.rolls, self.menus, self.answers, self.lists = [], [], [], '', []
        o = self.ovr
        for off, n in ((0x51AA, 12), (0x10F0, 2), (0x52EB, 16), (0x1674, 8), (0x59AB, 8), (0x57AA, 8), (0x5996, 0), (0x6E60, 0),
                       (0xA2C4, 6)):
            e.trap_start(0, off, Emu.ret(n))
        e.trap_start(0, 0x51AA, self._text)
        e.trap_start(0, 0xA2AF, self._getmem)
        e.trap_start(0, 0x6ECE, self._newitem)
        e.trap_start(0, 0x6F3C, Emu.ret(4))
        o(0xCF, 0x047F, Emu.ret(0x10))
        o(0xCF, 0x19C5, self._message)
        o(0xCF, 0x1A21, self._member)
        o(0xCF, 0x1B08, Emu.ret(0))
        o(0xCF, 0x1B3B, Emu.ret(10))
        o(0xCF, 0x0E46, Emu.ret(4))
        o(0xE5, 0x050B, lambda m: (self.log.append('class'), m.pop_ret(4)))
        o(0xC5, 0x01C6, self._remove)
        o(0xC5, 0x206F, lambda m: (self.log.append('heal %d' % (m.arg(2) & 0xFF)), m.pop_ret(8, 0)))
        o(0xC5, 0x16D8, lambda m: (self.log.append('recalc %d' % (m.arg(0) & 0xFF)), m.pop_ret(6)))
        o(0xC5, 0x11E8, self._dice)
        o(0xA3, 0x311B, lambda m: (self.log.append('curse'), m.pop_ret(0)))
        o(0xE9, 0x2048, self._yesno)
        o(0xE9, 0x00CB, Emu.ret(2))
        o(0xE9, 0x0F1B, self._menu)
        o(0xE9, 0x1B82, self._list)

    def at(self, unit, off):
        return self.unit[unit] + off

    def ovr(self, unit, off, fn):
        self.e.trap_ovr(self.at(unit, off), fn)

    # ---- traps (arg(0) is the last parameter pushed)
    def _text(self, e):
        # root:51aa(col, row, colour, back, text): the text's far pointer is pushed last
        off, seg = e.arg(0), e.arg(2)
        s = e.rb(seg * 16 + off, 1 + e.rb(seg * 16 + off)[0])[1:]
        tail = s.split(b' ')[-1]
        self.log.append([e.arg(8) & 0xFF, off if seg == e.dseg else -1,
                         int(tail) if seg != e.dseg and tail.isdigit() else None])
        e.pop_ret(12)

    def _message(self, e):
        self.log.append('message %X' % e.arg(0) if e.arg(2) == e.dseg else 'message')
        e.pop_ret(4)

    def _member(self, e):
        self.log.append('member')
        e.pop_ret(12)

    def _yesno(self, e):
        a = self.answers[:1] or 'N'
        self.answers = self.answers[1:]
        self.log.append('yesno ' + a)
        e.pop_ret(6, e.dsb(0x57C0 if a == 'Y' else 0x57C1))

    def _menu(self, e):
        k = self.menus.pop(0) if self.menus else 0x1B
        e.set_dsb(0xC0F8, 1 if k == 0x1B else 0)
        e.pop_ret(12, k)

    def _list(self, e):
        p = self.lists.pop(0) if self.lists else None
        e.set_dsb(0xC0F8, 1 if p is None else 0)
        if p is not None:
            e.wb(self.pick_at(e), struct.pack('<HH', p[1], p[0]))
        e.pop_ret(0x24, 0x1B if p is None else 0x42)

    def pick_at(self, e):
        # the variables of tpov_003e:0453 the list writes: the selected node (the first parameter but one)
        return e.arg(2) * 16 + e.arg(0)

    def _remove(self, e):
        self.log.append('remove %d %d' % (e.arg(4) & 0xFF, e.dsb(0xBE75)))
        e.pop_ret(10)

    def _dice(self, e):
        r = self.rolls.pop(0)
        self.log.append('dice %d %d' % (e.arg(2) & 0xFF, e.arg(0) & 0xFF))
        e.pop_ret(4, r)

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _newitem(self, e):
        seg, off = e.alloc(ITEM)
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(0, off)

    # ---- memory
    def chain(self, nodes, size, nxt):
        ptrs = [self.e.alloc(size) for _ in nodes]
        for i, n in enumerate(nodes):
            b = bytearray(n)
            p = ptrs[i + 1] if i + 1 < len(nodes) else (0, 0)
            b[nxt:nxt + 4] = struct.pack('<HH', p[1], p[0])
            self.e.wb(ptrs[i][0] * 16, b)
        return ptrs

    def walk(self, ds_or_ptr, size, nxt):
        seg, off = ds_or_ptr
        out = []
        while (seg or off) and len(out) < 60:
            n = bytearray(self.e.rb(seg * 16 + off, size))
            off, seg = struct.unpack_from('<HH', n, nxt)
            n[nxt:nxt + 4] = bytes(4)
            out.append(bytes(n))
        return out

    def fresh(self, party, items=None, effects=None, mode=1, pool=(0, 0, 0), stock=()):
        """Places the case: the party linked at rec +0xB9, item and effect chains, the pool, the treasure list."""
        e = self.e
        e.reset_heap()
        self.log, self.menus, self.answers, self.lists, self.rolls = [], [], '', [], []
        self.area, self.globals = e.alloc(0x800), e.alloc(0x800)
        e.set_dsptr(AREA, self.area)
        e.set_dsptr(GLOBALS, self.globals)
        self.recs = [e.alloc(REC) for _ in party]
        self.nodes = []
        for i, d in enumerate(party):
            d = bytearray(d)
            its = self.chain(items[i] if items else [], ITEM, 0x2A)
            efs = self.chain([bytes([x, 0, 0, 0, 0, 0, 0, 0, 0]) for x in (effects or [])], 9, 5)
            self.nodes.append(its)
            nx = self.recs[i + 1] if i + 1 < len(party) else (0, 0)
            for at, p in ((0x7D, its[0] if its else (0, 0)), (0x3A, efs[0] if efs else (0, 0)), (0xB9, nx)):
                d[at:at + 4] = struct.pack('<HH', p[1], p[0])
            e.wb(self.recs[i][0] * 16, d)
        e.set_dsptr(CUR, self.recs[0])
        e.set_dsptr(HEAD, self.recs[0])
        e.set_dsb(MODE, mode)
        e.wb(e.ds(POOL), bytes(28))
        e.wb(e.ds(POOL + 16), struct.pack('<3I', *pool))
        self.stock = self.chain(list(stock), ITEM, 0x2A)
        e.set_dsptr(LIST, self.stock[0] if self.stock else (0, 0))
        e.set_dsptr(THROWN, (0, 0))
        for off in (DUEL, OUT, WON, FOUND, FLED, 0xBE75, 0xC0F8):
            e.set_dsb(off, 0)

    def cell(self, word, v):
        self.e.wb(self.area[0] * 16 + self.e.dsw(word), [v & 0xFF])

    def record(self, i=0):
        r = bytearray(self.e.rb(self.recs[i][0] * 16, REC))
        items = self.walk((r[0x7F] | r[0x80] << 8, r[0x7D] | r[0x7E] << 8), ITEM, 0x2A)
        for a in (0x3A, 0x7D, 0xB9):
            r[a:a + 4] = bytes(4)
        return bytes(r).hex(), [x.hex() for x in items]

    def pool(self):
        return list(struct.unpack('<3I', self.e.rb(self.e.ds(POOL + 16), 12)))

    # ---- made-up data
    def rec(self):
        g = self.rng
        r = bytearray(g.randrange(256) for _ in range(REC))
        for a in range(0x10, 0x1E):
            r[a] = g.choice([3, 5, 9, 14, 15, 16, 17, 18, 19])
        r[0x1C], r[0x1D] = g.randrange(101), g.randrange(101)
        r[0x11] = g.choice([3, 8, 12, 16, 17, 18, 18, 19, 22, 25])
        r[0x20], r[0x21] = g.randrange(7), g.randrange(17)
        r[0x22], r[0x23], r[0x24] = g.choice([1, 2, 3]), g.randrange(8), g.randrange(3)
        r[0x3E] = g.choice([0, 0, 0, 0xB3, 0x80, 0x10])
        for a in (0x3F, 0x41, 0x43):
            r[a:a + 2] = struct.pack('<H', g.choice([0, 1, g.randrange(300), g.randrange(9000)]))
        for k in range(8):      # no druid (k = 1): the program has no experience row for one and reads an unset byte
            r[0x45 + k] = g.choice([0, 0, g.randrange(1, 19)]) if k != 1 else 0
            r[0x4D + k] = r[0x45 + k]
        r[0x62:0x66] = struct.pack('<I', g.choice([0, 5000, 100000, 900000, 3000000]) + g.randrange(4000))
        r[0x7C] = g.choice([0, 3, 15, 16])
        r[0xB7:0xB9] = struct.pack('<H', g.choice([0, 300, 1400, 1500, 2100, 3000, g.randrange(9000)]))
        r[0xC7], r[0xC8] = g.choice([0, 0, 1, 3, 4, 6, 7]), g.choice([0, 1, 1])
        return r

    def item(self, kinds=3):
        g = self.rng
        b = bytearray(ITEM)
        b[0] = 1
        b[0x2E] = g.choice([1, 9, 28][:kinds])
        b[0x32] = g.choice([0, 0, 1])
        b[0x34], b[0x35], b[0x36] = g.randrange(2), g.choice([0, 1, 6, 0xFF, 0x87]), g.choice([0, 0, 1])
        b[0x37:0x39] = struct.pack('<H', g.choice([1, 10, 100, 600]))
        b[0x39] = g.choice([0, 0, 1, 20, 200, 254])
        b[0x3A:0x3C] = struct.pack('<H', g.choice([0, 1, 7, 100, 3000, 40000]))
        return b

    def money(self):
        g = self.rng
        return [g.choice([0, 1, g.randrange(500), g.randrange(100000)]) for _ in range(3)]

    # ---- cases
    def shop(self, n):
        g, out = self.rng, {'buy': [], 'sell': [], 'identify': []}
        for _ in range(n):
            for op in out:
                r, its, pool = self.rec(), [self.item() for _ in range(g.randrange(4))], self.money()
                c = dict(record=bytes(r).hex(), items=[bytes(i).hex() for i in its], pool=pool)
                if op == 'buy':
                    it = bytearray(g.choice(its)) if its and g.random() < 0.4 else self.item()
                    c['item'], c['cls'] = bytes(it).hex(), g.choice([1, 2, 4, 8, 16, 32, 64, 128])
                    self.fresh([r], [its], pool=pool, stock=[it])
                    self.cell(CLASS, c['cls'])
                    self.lists = [self.stock[0]]
                    self.e.call(self.at(0x3E, 0x0453))
                    c['log'] = [x for x in self.log if isinstance(x, str)]
                else:
                    if not its:
                        its = [self.item()]
                        c['items'] = [bytes(i).hex() for i in its]
                    k = c['at'] = g.randrange(len(its))
                    self.fresh([r], [its], pool=pool)
                    self.answers = c['answer'] = g.choice('YYYN')
                    p = self.nodes[0][k]
                    if op == 'sell':
                        self.e.call(self.at(0x92, 0x2077), p)
                    else:
                        flag = self.e.alloc(2)
                        self.e.call(self.at(0x92, 0x21D3), [*p, *flag])
                        c['flag'] = self.e.rb(flag[0] * 16)[0]
                c['after'], c['items_after'] = self.record()
                c['pool_after'] = self.pool()
                out[op].append(c)
        return out

    def coins(self, n):
        g, out = self.rng, {'pool': [], 'share': []}
        for _ in range(n):
            for op, off in (('pool', 0x03B9), ('share', 0x04DC)):
                party, pool = [self.rec() for _ in range(g.randint(1, 6))], self.money()
                if op == 'share' and not any(r[0x3E] in (0, 0xB3) for r in party):
                    party[0][0x3E] = 0      # nobody: the program divides by 0
                self.fresh(party, pool=pool)
                self.e.call(self.at(0x9D, off))
                out[op].append(dict(records=[bytes(r).hex() for r in party], pool=pool, pooled=self.e.dsb(0xC448),
                                    after=[self.record(i)[0] for i in range(len(party))], pool_after=self.pool()))
        return out

    def appraise(self, n):
        g, out = self.rng, []
        for _ in range(n):
            r, its, pool = self.rec(), [self.item() for _ in range(g.randrange(3))], self.money()
            r[0x41:0x45] = struct.pack('<2H', g.randint(1, 9), g.randint(1, 9))
            self.fresh([r], [its], pool=pool)
            jewel, keep, roll, seed = g.randrange(2), g.randrange(2), g.choice([1, 25, 26, 50, 51, 70, 71, 90, 91, 99, 100, g.randint(1, 100)]), \
                g.randrange(1 << 32)
            self.rolls, self.menus = [roll], [jewel, keep, 2]
            self.e.wb(self.e.ds(0x84AC), struct.pack('<I', seed))
            self.e.call(self.at(0x9D, 0x0DC2), self.e.alloc(2))
            after, items = self.record()
            out.append(dict(record=bytes(r).hex(), items=[bytes(i).hex() for i in its], pool=pool, jewelry=jewel, keep=keep,
                            roll=roll, seed=seed, after=after, items_after=items, pool_after=self.pool()))
        return out

    def cures(self, n):
        g, out = self.rng, []
        rows = [('blindness', 0x0053, ()), ('light', 0x00B0, (1,)), ('serious', 0x00B0, (2,)), ('critical', 0x00B0, (3,)),
                ('heal', 0x00B0, (4,)), ('poison', 0x02A0, ()), ('raise', 0x01FC, ()), ('curse', 0x0368, ()), ('stone', 0x0404, ()),
                ('restoration', 0x045F, ()), ('disease', 0x00AB, ()), ('resurrection', None, ())]
        for _ in range(n):
            for name, off, args in rows:
                r = self.rec()
                r[0x28] = g.randint(1, 200)
                r[0xD6] = g.randint(0, r[0x28])
                r[0x18] = g.choice([0, 1, 12, 18])
                r[0x20] = g.choice([0, 1, 2, 3, 6])
                r[0x19] = g.choice([3, 5, 12, 15, 16, 17, 18, 19])
                r[0xC7] = g.choice([0, 1, 6, 6, 7, 7])
                if name == 'restoration' and g.random() < 0.85:
                    for k in range(8):
                        if r[0x4D + k] and g.random() < 0.6:
                            r[0x45 + k] = max(0, r[0x4D + k] - g.randint(1, 3))
                r[0x6A] = min(255, r[0x28] + g.choice([0, 0, g.randrange(40)]))
                r[0x6C] = g.randint(0, r[0x28])
                r[0x66:0x6A] = struct.pack('<I', g.choice([0, 200000, 4000000]))
                if not any(r[0x4D:0x55]):
                    r[0x47] = r[0x4F] = 5
                its = [self.item() for _ in range(g.randrange(3))]
                eff = [x for x in (0x21, 0x37, 0x24, 0x16) if g.random() < 0.5]
                self.fresh([r], [its], eff)
                for ptr, spell in ((0xC194, 0x2326), (0xC27C, 0x4196)):
                    _, seg, o = self.e.unit_linear(self.at(0xA3, spell))
                    self.e.set_dsptr(ptr, (seg, o))
                self.e.set_dsptr(0xC31D, self.recs[0])
                self.answers = ans = g.choice('YN')
                dice = g.randint(1, 24) if name != 'heal' else g.randint(1, 4)
                self.rolls = [dice]
                self.e.call(self.at(0x38, off) if off is not None else self.at(0xA3, 0x1F70), args)
                out.append(dict(entry=name, record=bytes(r).hex(), items=[bytes(i).hex() for i in its], effects=eff, answer=ans,
                                dice=dice, log=list(self.log), after=self.record()[0]))
        return out

    def fight(self, n):
        g, e, out = self.rng, self.e, {'sharexp': [], 'award': [], 'summary': []}
        for _ in range(n):
            party = [self.rec() for _ in range(g.randint(1, 6))]
            for r in party:
                r[0xC9] = g.choice([0, 1, 1, 2])
                r[0xC7] = g.randrange(9)
            nps = [g.randrange(2) for _ in party]
            its = [[self.item() for _ in range(g.choice([0, 0, 1, 2]))] for _ in party]
            stock, pool = [self.item() for _ in range(g.randrange(3))], self.money()
            self.fresh(party, its, mode=6, pool=pool, stock=stock)
            for i, np in enumerate(nps):
                p = e.alloc(0x20)
                e.wb(p[0] * 16 + 0x13, [np])
                e.wb(self.recs[i][0] * 16 + 0xBD, struct.pack('<HH', p[1], p[0]))
            thrown = g.choice([-1] + list(range(len(stock))))
            if thrown >= 0:
                e.set_dsptr(THROWN, self.stock[thrown])
            size, noitems, duel = g.randint(1, 8), g.choice([0, 0, 1]), int(g.random() < 0.08)
            notin = g.randrange(size)
            self.cell(NOITEMS, noitems)
            self.cell(SIZE, size)
            e.set_dsb(OUT, notin)
            e.set_dsb(DUEL, duel)
            res = e.alloc(4)
            e.call(self.at(0x3B, 0x0000), res)
            out['sharexp'].append(dict(
                records=[bytes(r).hex() for r in party], notparty=nps, items=[[bytes(i).hex() for i in l] for l in its],
                treasure=[bytes(i).hex() for i in stock], thrown=thrown, pool=pool, noitems=noitems, size=size, notinplay=notin,
                duel=duel, share=struct.unpack('<i', e.rb(res[0] * 16, 4))[0], pool_after=self.pool(), found=e.dsb(FOUND),
                treasure_after=[x.hex() for x in self.walk((e.dsw(LIST + 2), e.dsw(LIST)), ITEM, 0x2A)]))

            party = [self.rec() for _ in range(g.randint(1, 6))]
            self.fresh(party, mode=6)
            noexp, share = g.choice([0, 0, 0, 1]), g.choice([0, g.randrange(100), g.randrange(40000), g.randrange(1 << 21)])
            e.wb(self.globals[0] * 16 + 0x1F5, [noexp])
            e.call(self.at(0x3B, 0x02FA), [share >> 16, share & 0xFFFF])
            out['award'].append(dict(records=[bytes(r).hex() for r in party], noexp=noexp, share=share,
                                     after=[self.record(i)[0] for i in range(len(party))]))

            stock, pool = [self.item() for _ in range(g.randrange(2))], g.choice([[0, 0, 0], self.money()])
            self.fresh([self.rec()], mode=6, pool=pool, stock=stock)
            f = dict(found=g.randrange(2), fled=g.randrange(2), duel=g.randrange(2), won=g.randrange(2), mirror=g.choice([0, 0, 1]),
                     noexp=g.choice([0, 0, 1]), share=share, pool=pool, treasure=len(stock))
            if f['fled']:       # the step :1318 has emptied the list by then
                e.set_dsptr(LIST, (0, 0))
                f['treasure'] = 0
            for off, k in ((FOUND, 'found'), (FLED, 'fled'), (DUEL, 'duel'), (WON, 'won')):
                e.set_dsb(off, f[k])
            self.cell(MIRROR, f['mirror'])
            self.cell(RESULT, 7)
            e.wb(self.globals[0] * 16 + 0x1F5, [f['noexp']])
            e.call(self.at(0x3B, 0x09B7), [share >> 16, share & 0xFFFF])
            f['lines'], f['pool_after'] = list(self.log), self.pool()
            f['result'] = e.rb(self.area[0] * 16 + e.dsw(RESULT))[0]
            out['summary'].append(f)
        return out


def main(gamedir, outdir):
    o = Oracle(gamedir)
    d = {'program': 'DKoK v1.10', 'ds': {'%X' % a: o.e.rb(o.e.ds(a), n).hex() for a, n in DUMPS}}
    d.update(o.shop(120))
    d.update(o.coins(120))
    d['appraise'] = o.appraise(150)
    d['cures'] = o.cures(60)
    d.update(o.fight(200))
    os.makedirs(outdir, exist_ok=True)
    with open(os.path.join(outdir, 'town.json'), 'w') as f:
        json.dump(d, f, separators=(',', ':'))
    print({k: len(v) for k, v in d.items() if isinstance(v, list)})


if __name__ == '__main__':
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    main(sys.argv[1], sys.argv[2])
