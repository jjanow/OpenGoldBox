#!/usr/bin/env python3
"""Death Knights of Krynn v1.10: the camp's menus run whole by the program itself (por_emu.py, unicorn) on made-up parties and
key scripts, for the Client's DkkCampMenuProgramTests (docs/re/dkk-camp.md).

    python3 -P -E dkk_camp_menu_oracle.py GAMEDIR OUT.json

- ``up`` / ``down``: the moves tpov_0057:1b21 / :1c79 alone; ``order``: Order :1d98 with them and the member pick tpov_0092:2bb2;
  ``drop``: Drop :1f14 with the removal tpov_0061:36ee; ``level``: :2045 (area byte 500 = $4CF4); ``speed``: :20d3 (DS:8C3D).
- ``scribe``: :115d with the scroll test tpov_00a3:547c and the reset :05b0; ``memorize``: :0f67 with :09c7, :0664, :0e9b, :0556.
- ``save``: the camp menu :3106 with Save and Exit keys: the count (area byte 0x1F6 = $4CF6) and the game mode the writer sees.
- ``vault``: the vault's menu tpov_0032:000e with the option builder tpov_00e9:00ab and the money and item test tpov_009d:0d6e.
Trapped: the menu tpov_00e9:0f1b (scripted: only options the routine put on the line are picked), the yes / no :2048, the
spell list's window tpov_00a3:016e (the list tpov_0092:2d2a and its builder :0a4e are real), the check :07ff (yes), the member line tpov_00cf:1a21 and row text :19c5 (logged by length), the save
writer, the vault files, the vault's commands (logged), the word question, FreeMem and drawing. Records are random bytes:
nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402
from dkk_camp_oracle import CHAR, COUNT, CUR, HEAD, ITEMS, MODE, NEXT, PHASE, Oracle, record  # noqa: E402

EXT, LIT, OPTIONS, SPEED, YES, NO, SCHOOL = 0xC0F8, 0xC0F7, 0xC120, 0x8C3D, 0x57C0, 0x57C1, 0xC46C
PREV = 0x8C4F  # the previous game mode
LIST, ROWS, ROWITEMS, SCROLLROWS, READING = 0x87F6, 0x8844, 0x888E, 0x8952, 0xC14C  # the spell list's rows and scrolls
POOL, TREASURE, ITEM, SPELLS = 0xBE58, 0xBE64, 0x3F, 0x6A80
UP, DOWN, ENTER, ESC = 0x48, 0x50, 0, 0x1B
KEYS = [UP, DOWN, UP, DOWN, 0x47, 0x4F, 0x3B]


class Menus(Oracle):
    def __init__(self, game):
        super().__init__(game)
        e = self.e
        u = self.all = {q: fo for fo, _, q in e.units}
        for p, off, fn in (
                (0xE9, 0x0F1B, self._menu), (0xE9, 0x2048, self._yesno), (0x92, 0x2D2A, self._kind), (0xA3, 0x016E, self._pick),
                (0xCF, 0x1B3B, Emu.ret(10)),
                (0x57, 0x07FF, Emu.ret(2, 1)), (0xCF, 0x1A21, self._say), (0xCF, 0x19C5, self._row),
                (0xCF, 0x0959, Emu.ret(6)), (0xCF, 0x07A5, Emu.ret(4)), (0xCF, 0x2DB0, Emu.ret(0)),
                (0xE9, 0x00CB, Emu.ret(2)), (0xE9, 0x145D, Emu.ret(0)), (0x10B, 0x00EE, Emu.ret(2)),
                (0xF2, 0x00A4, Emu.ret(12)), (0x57, 0x0337, Emu.ret(0, 1)), (0x5A, 0x2808, self._save), (0x5A, 0x0443, Emu.ret(0, 1)),
                (0x5A, 0x2E1D, self.did('read', 8)), (0x5A, 0x302D, self.did('write', 4)), (0x92, 0x0C66, self.did('view', 4)),
                (0x3B, 0x0DFC, self.did('take', 8)), (0x9D, 0x03B9, self.did('pool', 0)), (0x92, 0x26D0, self.did('money', 2)),
                (0x92, 0x0FFA, self.did('items', 4))):
            e.trap_ovr(u[p] + off, fn)
        e.trap_start(0, 0x51AA, Emu.ret(12))
        e.trap_start(0, 0x13E8, Emu.ret(0))
        e.trap_start(0, 0x1627, Emu.ret(0))
        e.trap_start(0, 0xA2C4, Emu.ret(6))
        e.trap_start(0, 0xA2AF, self._getmem)
        e.trap_start(0, 0x6AB0, self._quit)
        e.trap_start(0, 0x6F3C, Emu.ret(4))

    def _getmem(self, em):
        seg, off = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(2, off)

    def did(self, what, nb):
        def f(em):
            self.log.append([what])
            em.pop_ret(nb)
        return f

    def _menu(self, em):
        offered = []
        for k in range(20):
            b = em.dsb(OPTIONS + 2 * k)
            if b == 0xFF or k and b <= offered[-1]:
                break
            offered.append(b)
        if self.kind in ('level', 'save'):
            offered = list(range(5 if self.kind == 'level' else 7))
        while self.keys:
            key, ext = self.keys.pop(0)
            if ext or key in offered:
                break
        else:
            key, ext = (ESC, 1)
        self.log.append(['key', key, ext, offered])
        em.set_dsb(EXT, ext)
        em.pop_ret(12, key)

    def _yesno(self, em):
        a = self.rng.randrange(2) if self.kind != 'save' else 0
        self.log.append(['yesno', a])
        em.pop_ret(6, em.dsb(YES if a else NO))

    def _say(self, em):
        self.log.append(['say', em.rb(em.arg(6) * 16 + em.arg(4))[0], em.arg(0) & 0xFF])
        em.pop_ret(12)

    def _row(self, em):
        self.log.append(['row', em.rb(em.arg(2) * 16 + em.arg(0))[0]])
        em.pop_ret(4)

    def _save(self, em):
        self.log.append(['save', em.rb(self.g + 0x1F6)[0], em.dsb(MODE), em.dsb(PREV)])
        em.pop_ret(0)

    def _quit(self, em):
        self.log.append(['quit'])
        em.uc.emu_stop()

    def _kind(self, em):
        """The spell list tpov_0092:2d2a runs on with its builder tpov_00a3:0a4e; an empty list never reaches the pick."""
        self.listing = em.arg(10) & 0xFF

    def _pick(self, em):
        """The list window tpov_00a3:016e (var place, mode): a random row, 0 for the way out."""
        kind, mode = self.listing, em.arg(4) & 0xFF
        n = em.dsb(SCROLLROWS) if kind in (3, 6) else 0x4A
        ids = list(em.rb(em.ds(ROWS), n))
        ids = ids if kind in (3, 6) else ids[:ids.index(0)]
        at = self.rng.randrange(len(ids)) if (mode or kind == 5) and self.rng.random() < (0.3 if kind == 5 else 0.85) else None
        place = em.arg(2) * 16 + em.arg(0)
        if em.rb(place, 2)[1] & 0x80:
            em.wb(place, bytes(2))
        if mode == 3:
            em.wb(em.ds(READING), em.rb(em.ds(ROWITEMS) + 4 * (at or 0), 4))
        em.wb(em.ds(LIST), bytes(4))
        pick = 0 if at is None else ids[at]
        self.log.append(['list', kind, mode, ids, pick])
        em.pop_ret(6, pick)

    def items(self, at=None):
        out, at = [], self.lin(0) + ITEMS if at is None else at
        while len(out) < 99:
            o, s = struct.unpack('<HH', self.e.rb(at, 4))
            if not (o or s):
                return out
            out.append(self.e.rb(s * 16 + o, ITEM))
            at = s * 16 + o + 0x2A
        raise RuntimeError('list')

    def link(self, at, items):
        for b in items:
            p = self.e.alloc(ITEM)
            self.e.wb(p[0] * 16, b[:0x2A] + bytes(4) + b[0x2E:])
            self.e.wb(at, struct.pack('<HH', 0, p[0]))
            at = p[0] * 16 + 0x2A

    def state(self):
        e, out, p = self.e, [], self.e.dsptr(HEAD)
        while p != (0, 0) and len(out) < 9:
            out.append(self.ptrs.index(p))
            o, s = struct.unpack('<HH', e.rb(p[0] * 16 + p[1] + NEXT, 4))
            p = (s, o)
        cur = e.dsptr(CUR)
        return dict(order=out, current=self.who(*cur), speed=e.dsb(SPEED), level=e.rb(self.g + 500)[0], count=e.rb(self.v + COUNT)[0],
                    saves=e.rb(self.g + 0x1F6)[0], mode=e.dsb(MODE), previous=e.dsb(PREV))

    def party(self, kind, rng):
        n = 1 if kind in ('scribe', 'memorize') or kind == 'drop' and rng.random() < 0.15 else rng.randrange(1, 9)
        recs = [record(rng, caster=0.93 if kind == 'memorize' else 1) for _ in range(n)]
        for r in recs:
            if kind in ('scribe', 'memorize'):
                r[0xC7], r[0xC8], r[0x24] = 0, 1, rng.choice([1, 1, 2, 2, 0])  # the camp's check :07ff is trapped: a member it lets in
                r[0xD8:0xD8 + 74] = bytes(rng.choice([0, 0, 0, 5, 0x85, rng.randrange(1, 0x73), rng.randrange(0x81, 0xF3)]) for _ in range(74))
                for i in range(1, 0x73):
                    r[0xD8 + 0x49 + i] = rng.random() < 0.3
                if not r[0xC2]:
                    r[0xD8:] = bytes(0xDC)
            for k in (0x3F, 0x41, 0x43):
                r[k:k + 2] = struct.pack('<H', rng.choice([0, 0, 0, 5]))
        self.rng = rng
        self.place(recs, current=rng.randrange(n))
        return recs

    def run(self, kind, seed):
        rng = random.Random(seed)
        e, self.kind = self.e, kind
        recs = self.party(kind, rng)
        e.wb(self.g, bytes(0x400))
        e.wb(self.g + 500, [rng.randrange(1, 6)])
        e.wb(self.g + 0x1F6, [rng.choice([0, 1, 7, 8, 9])])
        e.set_dsb(SPEED, rng.randrange(10))
        e.set_dsb(PREV, seed % 11)
        e.set_dsb(EXT, 0)
        options = dict(order=[0, 1, 1, 2], speed=[0, 1, 0, 1, 2], level=[0, 1, 2, 3, 4], save=[0, 0, 0, 6], vault=[0, 1, 2, 3, 4, 5]).get(kind, [])
        ext = {'save': 0, 'vault': 0.3, 'speed': 0.4}.get(kind, 0.55)
        pad = [UP, DOWN, ESC, 0x3B] if kind == 'vault' else KEYS
        self.keys = [[rng.choice(pad), 1] if rng.random() < ext else [rng.choice(options), 0] for _ in range(rng.randrange(1, 14))] if options else []
        t = dict(kind=kind)
        if kind in ('up', 'down', 'order', 'drop', 'level', 'speed', 'save'):
            t.update(play=[r[0xC8] for r in recs], start=self.state())
        elif kind == 'vault':
            t.update(start=self.state(), coins=[[int(any(r[0x3F:0x41])), int(any(r[0x41:0x43])), int(any(r[0x43:0x45]))] for r in recs],
                     pool=[rng.choice([0, 0, 1]) for _ in range(3)], stored=rng.choice([0, 0, 2]), carried=[rng.choice([0, 2]) for _ in recs])
            e.wb(e.ds(POOL), bytes(12))
            e.wb(e.ds(TREASURE), bytes(4))
            stock = lambda n: [bytes(ITEM)] * n  # noqa: E731
            for i, n in enumerate(t['carried']):
                self.link(self.lin(i) + ITEMS, stock(n))
            # what the vault file holds comes with the reader
            def read(em, t=t):
                self.log.append(['read'])
                em.wb(em.ds(POOL), struct.pack('<3I', *t['pool']))
                self.link(em.ds(TREASURE), stock(t['stored']))
                em.pop_ret(8)
            e.trap_ovr(self.all[0x5A] + 0x2E1D, read)
        else:
            if kind == 'scribe':
                self.link(self.lin(0) + ITEMS, [self.scroll(rng) for _ in range(rng.randrange(6))])
            phases = [rng.randrange(4) for _ in range(3)]
            e.wb(self.g + PHASE, phases)
            t.update(rec=self.back()['recs'][0], items=[i.hex() for i in self.items()], phases=phases)
        unit, off = dict(up=(0x57, 0x1B21), down=(0x57, 0x1C79), order=(0x57, 0x1D98), drop=(0x57, 0x1F14), level=(0x57, 0x2045), speed=(0x57, 0x20D3),
                         scribe=(0x57, 0x115D), memorize=(0x57, 0x0F67), save=(0x57, 0x3106), vault=(0x32, 0x000E))[kind]
        args = ()
        if kind == 'save':
            args = e.alloc(16)
        try:
            e.call(self.all[unit] + off, args)
        except RuntimeError:
            if ['quit'] not in self.log:
                print(kind, hex(seed), self.log[-5:], file=sys.stderr)
                raise
        if 'start' in t:
            t['end'] = self.state()
        else:
            t.update(recAfter=self.back()['recs'][0], itemsAfter=[i[:0x2A].hex() + '00000000' + i[0x2E:].hex() for i in self.items()])
            t['items'] = [i[:84] + '00000000' + i[92:] for i in t['items']]
        t['log'] = self.log
        return t

    def scroll(self, rng):
        """A made-up item, often a scroll; its spells are of the four classes with slots (others read past the slot table)."""
        real = [i for i in range(1, 0x73) if self.e.rb(self.e.ds(SPELLS + 16 * i))[0] < 4]
        b = bytearray(rng.randrange(256) for _ in range(ITEM))
        b[0x2E] = rng.choice([0x27, 0x27, 0x28, 0x28, 0x26, 0x29, rng.randrange(128)])
        b[0x35] = rng.choice([0x30, 0x30, 0x20, 0x10, 0x31, b[0x35]])  # whose scroll, and what is still hidden
        for j in range(3):
            sp = rng.choice([7, 9, 15, 21, 33, rng.choice(real)])
            b[0x3C + j] = rng.choice([0, sp, sp, sp | 0x80, 0x80])
        return bytes(b)


def main():
    o = Menus(sys.argv[1])
    counts = dict(up=60, down=60, order=200, drop=120, level=60, speed=100, scribe=300, memorize=300, save=80, vault=200)
    trials = [o.run(kind, 0x57000000 + (i << 16) + k) for i, (kind, n) in enumerate(counts.items()) for k in range(n)]
    with open(sys.argv[2], 'w') as f:
        json.dump(dict(source='dkk_camp_menu_oracle.py', trials=trials), f, separators=(',', ':'))
    print(counts)


if __name__ == '__main__':
    main()
