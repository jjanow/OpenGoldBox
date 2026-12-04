#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the temple's heal list and cures, the pay question and the shop's Buy run by the
program itself (por_emu.py, unicorn), for GoldBox.Core's CotabVenueProgramTests (docs/re/cotab-shops.md).

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_venue_oracle.py GAMEDIR OUT.json [N]

Cases (fixed seed), on one character of 0x1A6 bytes made up here (random bytes, then the list pointers: effects at
+0xF2 in 9-byte nodes linked at +5, items at +0x14D in 0x3F-byte nodes linked at +0x2A), the current member DS:6520,
the pool DS:6F8A (seven dwords), RandSeed DS:47F0, DS:4FD3 = 1 (as the temple sets it):
- cure: one of the heal list's entries (tpov_0042:027e, :0322, :043b(1..4), :088b, :0636, :0974, :0a62) called
  directly, with the cure-anyway question :0045 and the pay question :00f1 run for real. Scripted: the yes / no
  question tpov_0104:11e4 (Y / N, logged). Trapped and logged: the member message tpov_00ed:1788 (row, pause), the
  row-24 message :172c, the box clear :186f, the effect message :218a, the text window root:5178; trapped silently:
  the other display routines the effect handlers reach (as cotab_spell_oracle.py). Run for real: the effect handlers
  (the table DS:6FC4 built by tpov_0064:2ad8, the item handler DS:720C through DS:759C), the effect search
  tpov_00ed:2345, the removal tpov_00e3:010a, the dice :1381, the heal :23d5, the ability recalculation :18d9, the
  remove-curse routine tpov_00c2:3605 with :164d, the money routines. GetMem / FreeMem come from a private arena.
- buy: Buy tpov_0048:0474 on a stock list DS:6FA6 of 1-8 items and a price class at area +0x6DA (DS:4FB6), with the
  stock page :004e and the copy step :034c run for real. Scripted: the list routine tpov_0104:0e9f (a key B, Return
  or another and a row; logged with the rows, the position word passed in, DS:4806 and DS:72AE), the carry test
  tpov_00af:324b (0 = may carry). Trapped: the naming routine tpov_00ed:0466 (it puts the item's own name back, as
  the program's rebuilds it), the stat recalculation tpov_00ed:0c20 (logged), the frame root:1330, the row-24 message.
- loop: the shop tpov_0048:06e7 / the temple tpov_0042:0dd9 with the menu routine tpov_0104:03d8 scripted, Buy / the
  heal list run for real on the program's own stack: Buy's price word [bp-8] for a class outside 1, 2, 4, 8, 32, 64,
  128 and the heal list's position word [bp-0xE] are what the menu call left there (SS is logged).
- heallist: the heal list tpov_0042:0b11 with the list routine scripted (a key H, Return, 0 or another and a row;
  logged with the rows and the position word) and the entries trapped (logged with the entry and its argument).
Out: the record, items, effects, pool, lock DS:6FB6, DS:759C and RandSeed after, and the logs. The output goes in
tests/fixtures-private/cotab.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX, UC_X86_REG_SS  # noqa: E402

REC, ITEM, EFF = 0x1A6, 0x3F, 9
SEED, CURRENT, POOL, LOCK, MODE, AREA, STOCK = 0x47F0, 0x6520, 0x6F8A, 0x6FB6, 0x4FD3, 0x4FB6, 0x6FA6
GETMEM, FREEMEM = 0x91AF, 0x91C4
ENTRIES = [(0x4DF1, None), (0x4E95, None), (0x4FAE, 1), (0x4FAE, 2), (0x4FAE, 3), (0x4FAE, 4), (0x53FE, None),
           (0x51A9, None), (0x54E7, None), (0x55D5, None)]
BUY, HEAL_LIST, SHOP, TEMPLE, MENU, EXIT_MENU = 0x7B6F, 0x5684, 0x7DE2, 0x594C, 0x3C465, 0x9882
YESNO, HANDLER, MESSAGE, ROW24, CLEAR, EFFECT_MSG = 0x3D271, 0x350E9, 0x38E2D, 0x38DD1, 0x38F14, 0x3982F
LIST, CARRY, NAMING, RECALC, REDRAW, PARTY = 0x3CF2C, 0x2A2A8, 0x37B0B, 0x382C5, 0x3A0CE, 0x37E3D
ROOT = {0x5178: 0x12, 0x1330: 0, 0x1582: 0, 0x580E: 8, 0x5029: 0xC}
BUILD_HANDLERS = 0x129BF  # tpov_0064:2ad8: the effect handler table DS:6FC4 and the item handler DS:720C
U_ED, U_C2, U_0121 = 0x376A5, 0x2DFB5, 0x4003C
# display routines the effect handlers reach, returned at once (as cotab_spell_oracle.py): GAME.OVR offset: arg bytes
SILENT_OVR = {U_ED + 0x1A59: 2, U_ED + 0x1AA4: 12, U_ED + 0x0A2D: 4, U_ED + 0x2DC0: 0, U_C2 + 0x648D: 10,
              U_0121 + 0x1356: 8}
SILENT_START = {0x17FD: 8, 0x69B0: 2}
FLAG759C = 0x759C


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(start, ovr)
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_start(0, FREEMEM, Emu.ret(6))
        for off, n in ROOT.items():
            e.trap_start(0, off, self._logged('root%x' % off, n))
        e.trap_ovr(YESNO, self._yesno)
        for off, n in SILENT_OVR.items():
            e.trap_ovr(off, Emu.ret(n))
        for off, n in SILENT_START.items():
            e.trap_start(0, off, Emu.ret(n))
        e.trap_ovr(MESSAGE, self._message)
        e.trap_ovr(ROW24, self._logged('row24', 4))
        e.trap_ovr(CLEAR, self._logged('clear', 0))
        e.trap_ovr(EFFECT_MSG, self._logged('effectMessage', 0xA))
        e.trap_ovr(LIST, self._list)
        e.trap_ovr(CARRY, self._carry)
        e.trap_ovr(NAMING, self._naming)
        e.trap_ovr(RECALC, self._logged('recalc', 4))
        e.trap_ovr(REDRAW, self._logged('redraw', 0))
        e.trap_ovr(PARTY, self._logged('party', 4))
        e.trap_ovr(MENU, self._menu)
        e.trap_ovr(EXIT_MENU, self._logged('exitMenu', 0x12, 1))
        e.call(BUILD_HANDLERS)
        self.answers, self.log, self.picks, self.carry, self.names = [], [], [], [], {}
        self.member = (0, 0)
        self.entry_traps = False
        self.keys = []

    # ---- traps ----
    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _logged(self, name, nbytes, ax=None):
        def f(e):
            self.log.append([name])
            e.pop_ret(nbytes, ax)
        return f

    def _menu(self, e):
        # tpov_0104:03d8(var ext: byte (last pushed), …, var lit: byte): the key in AL
        key = self.keys.pop(0) if self.keys else ord('E')
        self.log.append(['menu', key])
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 4, 4))
        e.wb(seg * 16 + off, b'\x00')
        e.pop_ret(0x16, key)

    def _yesno(self, e):
        a = self.answers.pop(0) if self.answers else 'N'
        self.log.append(['yesno', a])
        e.pop_ret(0xA, ord(a))

    def effects_of(self, rp):
        out = []
        off, seg = struct.unpack('<HH', self.e.rb(lin(rp) + 0xF2, 4))
        while (off or seg) and len(out) < 64:
            out.append((seg, off))
            off, seg = struct.unpack('<HH', self.e.rb(seg * 16 + off + 5, 4))
        return out

    def _message(self, e):
        # tpov_00ed:1788(creature: pointer, text: string, row: byte, pause: byte): pause at [sp+4], then the row
        self.log.append(['message', e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(0xC)

    def _list(self, e):
        # tpov_0104:0e9f(var entry: pointer (last pushed), var position: word, var flag: byte, flag: byte, list: pointer,
        # x2, y2, x1, y1, colours…, word, prompt): returns the key
        eoff, eseg = struct.unpack('<HH', e.rb(e.stack() + 4, 4))
        poff, pseg = struct.unpack('<HH', e.rb(e.stack() + 8, 4))
        loff, lseg = e.arg(0xE), e.arg(0x10)
        rows, nodes = [], []
        off, seg = loff, lseg
        while (off or seg) and len(rows) < 64:
            n = e.rb(seg * 16 + off)[0]
            rows.append(e.rb(seg * 16 + off + 1, n).decode('latin-1'))
            nodes.append((seg, off))
            off, seg = struct.unpack('<HH', e.rb(seg * 16 + off + 0x2A, 4))
        pos = struct.unpack('<H', e.rb(pseg * 16 + poff, 2))[0]
        key, row = self.picks.pop(0) if self.picks else (0, 0)
        self.log.append(['list', rows, pos, e.dsb(0x4806), e.dsb(0x72AE), key, row])
        if nodes:
            r = min(row, len(nodes) - 1)
            e.wb(eseg * 16 + eoff, struct.pack('<HH', nodes[r][1], nodes[r][0]))
            e.wb(pseg * 16 + poff, struct.pack('<H', r))
        e.pop_ret(0x28, key)

    def _carry(self, e):
        a = self.carry.pop(0) if self.carry else 0
        self.log.append(['carry', a])
        e.pop_ret(8, a)

    def _naming(self, e):
        # tpov_00ed:0466(…, item: pointer, four bytes): the item pointer at [sp+4+8]; its own name back
        off, seg = e.arg(8), e.arg(10)
        if (seg, off) in self.names:
            e.wb(seg * 16 + off, self.names[(seg, off)])
        e.pop_ret(0x10)

    def _entry(self, name, nbytes):
        def f(e):
            self.log.append(['entry', name, e.arg(0) & 0xFF if nbytes else -1])
            e.pop_ret(nbytes)
        return f

    # ---- set-up ----
    def place(self, rec, items, effects):
        e = self.e
        e.reset_heap()
        view = e.alloc(0x800)
        e.set_dsptr(AREA, view)
        self.view = view
        rp = e.alloc(REC)
        r = bytearray(rec)
        r[0x189:0x18D] = bytes(4)
        r[0x18D:0x191] = bytes(4)
        ip = [e.alloc(ITEM) for _ in items]
        ep = [e.alloc(EFF) for _ in effects]
        r[0x14D:0x151] = struct.pack('<HH', ip[0][1], ip[0][0]) if ip else bytes(4)
        r[0xF2:0xF6] = struct.pack('<HH', ep[0][1], ep[0][0]) if ep else bytes(4)
        e.wb(lin(rp), r)
        for k, (p, it) in enumerate(zip(ip, items)):
            b = bytearray(it)
            nxt = ip[k + 1] if k + 1 < len(ip) else (0, 0)
            b[0x2A:0x2E] = struct.pack('<HH', nxt[1], nxt[0])
            e.wb(lin(p), b)
        for k, (p, ef) in enumerate(zip(ep, effects)):
            b = bytearray(ef)
            nxt = ep[k + 1] if k + 1 < len(ep) else (0, 0)
            b[5:9] = struct.pack('<HH', nxt[1], nxt[0])
            e.wb(lin(p), b)
        e.set_dsptr(CURRENT, rp)
        self.member = rp
        return rp

    def items_of(self, head_lin):
        out = []
        off, seg = struct.unpack('<HH', self.e.rb(head_lin, 4))
        while (off or seg) and len(out) < 64:
            b = self.e.rb(seg * 16 + off, ITEM)
            out.append(b.hex())
            off, seg = struct.unpack('<HH', b[0x2A:0x2E])
        return out

    def state(self, rp):
        e = self.e
        return {
            'record': e.rb(lin(rp), REC).hex(),
            'items': self.items_of(lin(rp) + 0x14D),
            'effects': [e.rb(lin(p), 5).hex() for p in self.effects_of(rp)],
            'pool': [struct.unpack('<I', e.rb(e.ds(POOL + 4 * k), 4))[0] for k in range(7)],
            'lock': e.dsb(LOCK),
            'flag759c': e.dsb(FLAG759C),
            'seed': e.dsw(SEED) | e.dsw(SEED + 2) << 16,
        }

    def common(self, seed, pool):
        e = self.e
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        for k in range(7):
            e.wb(e.ds(POOL + 4 * k), struct.pack('<I', pool[k]))
        e.set_dsb(LOCK, 0)
        e.set_dsb(FLAG759C, 0)
        e.set_dsb(MODE, 1)
        self.log = []

    def cure(self, c):
        rp = self.place(bytes.fromhex(c['record']), [bytes.fromhex(x) for x in c['items']],
                        [bytes.fromhex(x) + bytes(4) for x in c['effects']])
        self.common(c['seed'], c['pool'])
        self.answers = list(c['answers'])
        where, arg = ENTRIES[c['entry']]
        self.e.call(where, () if arg is None else (arg,))
        out = self.state(rp)
        out['log'] = self.log
        out['answersLeft'] = len(self.answers)
        return out

    def buy(self, c):
        e = self.e
        rp = self.place(bytes.fromhex(c['record']), [bytes.fromhex(x) for x in c['items']], [])
        self.common(c['seed'], c['pool'])
        e.wb(lin(self.view) + 0x6DA, struct.pack('<H', c['priceClass']))
        sp = [e.alloc(ITEM) for _ in c['stock']]
        self.names = {}
        for k, (p, it) in enumerate(zip(sp, c['stock'])):
            b = bytearray(bytes.fromhex(it))
            nxt = sp[k + 1] if k + 1 < len(sp) else (0, 0)
            b[0x2A:0x2E] = struct.pack('<HH', nxt[1], nxt[0])
            e.wb(lin(p), b)
            self.names[p] = bytes(b[:0x29])
        e.set_dsptr(STOCK, sp[0] if sp else (0, 0))
        e.set_dsb(0x4806, 0xEE)
        self.picks = [tuple(x) for x in c['picks']]
        self.carry = list(c['carry'])
        e.call(BUY)
        out = self.state(rp)
        out['stock'] = [e.rb(lin(p), ITEM).hex() for p in sp]
        out['log'] = self.log
        return out

    def loop(self, c):
        """The shop (Buy for real, its page scripted) or the temple (the heal list for real, its entries trapped) on
        the program's own stack: the words the menu call leaves are what Buy's price and the heal list's position
        word read before they are set."""
        e = self.e
        rp = self.place(bytes.fromhex(c['record']), [], [])
        self.common(c['seed'], [0] * 7)
        e.wb(lin(self.view) + 0x6DA, struct.pack('<H', c['priceClass']))
        sp = [e.alloc(ITEM) for _ in c['stock']]
        self.names = {}
        for k, (p, it) in enumerate(zip(sp, c['stock'])):
            b = bytearray(bytes.fromhex(it))
            nxt = sp[k + 1] if k + 1 < len(sp) else (0, 0)
            b[0x2A:0x2E] = struct.pack('<HH', nxt[1], nxt[0])
            e.wb(lin(p), b)
            self.names[p] = bytes(b[:0x29])
        e.set_dsptr(STOCK, sp[0] if sp else (0, 0))
        self.keys = list(c['keys'])
        self.picks = [tuple(x) for x in c['picks']]
        self.carry = [0] * 16
        e.call(SHOP if c['venue'] == 'shop' else TEMPLE)
        out = self.state(rp)
        out['log'] = self.log
        out['ss'] = e.uc.reg_read(UC_X86_REG_SS)
        return out

    def heallist(self, c):
        e = self.e
        if not self.entry_traps:
            names = ['blindness', 'disease', 'cure', 'poison', 'raise', 'curse', 'stone']
            for (where, arg), name in zip([ENTRIES[0], ENTRIES[1], ENTRIES[2], ENTRIES[6], ENTRIES[7], ENTRIES[8],
                                           ENTRIES[9]], names):
                e.trap_ovr(where, self._entry(name, 0 if arg is None else 2))
            self.entry_traps = True
        rp = self.place(bytes.fromhex(c['record']), [], [])
        self.common(c['seed'], [0] * 7)
        self.picks = [tuple(x) for x in c['picks']]
        e.call(HEAL_LIST)
        return {'log': self.log, 'picksLeft': len(self.picks)}


def rnd_record(rng):
    r = bytearray(rng.randrange(256) for _ in range(REC))
    r[0] = rng.randrange(1, 16)
    r[0x195] = rng.choice([0, 0, 0, 1, 2, 3, 4, 5, 6, 6, 7, 7, 8, rng.randrange(256)])
    r[0x196] = rng.choice([0, 1, 1, rng.randrange(256)])
    mx = rng.choice([rng.randrange(1, 120), 255, 1, rng.randrange(256)])
    r[0x78] = mx
    r[0x1A4] = rng.choice([mx, rng.randrange(mx + 1), 0, rng.randrange(256)])
    r[0x12C] = rng.choice([rng.randrange(mx + 1), mx, rng.randrange(256)])
    for k in range(6):  # ability pairs: permanent, current
        v = rng.choice([rng.randrange(3, 19), rng.randrange(3, 26), rng.randrange(256)])
        r[0x10 + 2 * k] = v
        r[0x11 + 2 * k] = rng.choice([v, rng.randrange(256)])
    r[0x1C] = rng.choice([0, rng.randrange(101), rng.randrange(256)])
    r[0x1D] = rng.choice([0, rng.randrange(101), 100, rng.randrange(256)])
    for k in range(8):
        r[0x109 + k] = rng.choice([0, 0, 0, rng.randrange(1, 15), 0x80 | rng.randrange(4), rng.randrange(256)])
        r[0x111 + k] = rng.choice([0, 0, 0, rng.randrange(1, 15), rng.randrange(256)])
    r[0xE6] = rng.choice([0, 0, rng.randrange(1, 12), rng.randrange(256)])
    r[0x75] = rng.choice([0, 1, 2, 3, 4, 5, rng.randrange(256)])
    for k in range(7):  # money words +0xFB
        w = rng.choice([0, rng.randrange(50), rng.randrange(2000), rng.randrange(65536)])
        r[0xFB + 2 * k:0xFD + 2 * k] = struct.pack('<H', w)
    return bytes(r)


def rnd_item(rng, kind=None):
    b = bytearray(rng.randrange(256) for _ in range(ITEM))
    name = ''.join(rng.choice('ABCDEFGHIJ KLMNOP') for _ in range(rng.choice([4, 10, 20, 29, 30, 31, 35, 40])))
    b[0] = len(name)
    b[1:1 + len(name)] = name.encode()
    b[0x34] = rng.choice([0, 0, 1, rng.randrange(256)])
    b[0x36] = rng.choice([0, 0, 0, 1, rng.randrange(256)])
    if kind == 'ability':
        b[0x3E] = 0x80 | rng.choice([2, 5, 6, 8, 8, 8, 10, 12, 13])
        b[0x3D] = rng.choice([0, 1, 2, 3, 4, 5, 6, rng.randrange(256)])
        b[0x34] = rng.choice([1, 1, 0])
    else:
        b[0x3E] = rng.choice([0, rng.randrange(0x80), rng.randrange(256)])
    v = rng.choice([0, 1, rng.randrange(100), rng.randrange(5000), rng.randrange(65536)])
    b[0x3A:0x3C] = struct.pack('<H', v)
    return bytes(b)


EFFECT_IDS = {0: [33], 1: [31, 34, 43, 44, 50, 57], 2: [], 3: [], 4: [], 5: [33, 31, 34, 43, 44, 50, 57, 68],
              6: [55, 22, 15], 7: [32, 55], 8: [36], 9: []}
OTHER_IDS = [12, 14, 38, 68, 146, 1, 2, 5, 9, 36, 55]


def rnd_effect(rng, entry):
    ids = EFFECT_IDS[entry] + OTHER_IDS
    b = bytearray(5)
    b[0] = rng.choice(ids + EFFECT_IDS[entry] * 2 if EFFECT_IDS[entry] else ids)
    b[1] = rng.randrange(256)
    b[2] = rng.randrange(256)
    b[3] = rng.choice([rng.randrange(256), rng.randrange(18, 26), 100 + rng.randrange(6)])
    b[4] = rng.choice([0, 0, 0, 1])
    return bytes(b).hex()


def pool(rng):
    return [rng.choice([0, 0, rng.randrange(100), rng.randrange(100000), rng.randrange(2 ** 32)]) for _ in range(7)]


def cure_case(rng, entry):
    n_items = rng.choice([0, 0, 1, 2, 3, 5])
    items = [rnd_item(rng, 'ability' if rng.random() < 0.4 else None) for _ in range(n_items)]
    effects = [rnd_effect(rng, entry) for _ in range(rng.choice([0, 1, 2, 3, 5, 8]))]
    if entry == 8 and items:
        # Remove Curse: cursed items (often two), some with a kind above 0x7F whose effect id +0x3D is on the list
        for k in range(len(items)):
            if rng.random() < 0.5:
                b = bytearray(items[k])
                b[0x36] = rng.choice([1, 1, rng.randrange(1, 256)])
                if rng.random() < 0.6:
                    b[0x3E] = 0x80 | rng.randrange(0x80)
                    b[0x3D] = bytes.fromhex(rng.choice(effects))[0] if effects and rng.random() < 0.6 \
                        else rng.choice([12, 14, 38, 146, 68, 1, 9])
                items[k] = bytes(b)
    items = [x.hex() for x in items]
    answers = [rng.choice('YYN') for _ in range(2)]
    return {'kind': 'cure', 'entry': entry, 'seed': rng.randrange(2 ** 32), 'pool': pool(rng),
            'record': rnd_record(rng).hex(), 'items': items, 'effects': effects, 'answers': answers}


def buy_case(rng):
    stock = [rnd_item(rng).hex() for _ in range(rng.randrange(1, 9))]
    picks = []
    for _ in range(rng.randrange(0, 5)):
        picks.append([rng.choice([ord('B'), ord('B'), 13]), rng.randrange(len(stock))])
    picks.append([rng.choice([0, ord('E'), ord('X')]), 0])
    return {'kind': 'buy', 'seed': rng.randrange(2 ** 32), 'pool': pool(rng), 'record': rnd_record(rng).hex(),
            'items': [rnd_item(rng).hex() for _ in range(rng.choice([0, 1, 4, 15, 16]))],
            'stock': stock, 'priceClass': rng.choice([1, 2, 4, 8, 32, 64, 128, 1, 2, 8, 32, 128]),  # Buy's own classes
            'picks': picks, 'carry': [rng.choice([0, 0, 0, 1]) for _ in picks]}


def heal_case(rng):
    picks = []
    for _ in range(rng.randrange(0, 6)):
        picks.append([rng.choice([ord('H'), 13, ord('H'), ord('X'), ord('E')]), rng.randrange(10)])
    picks.append([0, rng.randrange(10)])
    return {'kind': 'heallist', 'seed': rng.randrange(2 ** 32), 'record': rnd_record(rng).hex(), 'picks': picks}


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 2
    n = int(argv[3]) if len(argv) > 3 else 600
    o = Oracle(argv[1])
    rng = random.Random(4211)
    cases = []
    for k in range(n):
        c = cure_case(rng, k % 10)
        c['out'] = o.cure(c)
        cases.append(c)
    for _ in range(n // 2):
        c = buy_case(rng)
        c['out'] = o.buy(c)
        cases.append(c)
    for k in range(40):
        venue = 'shop' if k % 2 == 0 else 'temple'
        c = {'kind': 'loop', 'venue': venue, 'seed': rng.randrange(2 ** 32), 'record': rnd_record(rng).hex(),
             'stock': [rnd_item(rng).hex() for _ in range(3)], 'priceClass': rng.choice([16, 16, 0, 3, 1, 8, 64]),
             'keys': ([ord('B')] if venue == 'shop' else [ord('H')]) * rng.randrange(1, 3) + [ord('E')],
             'picks': [[ord('B') if venue == 'shop' else ord('X'), rng.randrange(3)], [0, 0]] * 3}
        c['out'] = o.loop(c)
        cases.append(c)
    for _ in range(60):
        c = heal_case(rng)
        c['out'] = o.heallist(c)
        cases.append(c)
    with open(argv[2], 'w') as f:
        json.dump({'game': 'cotab', 'cases': cases}, f, indent=None)
        f.write('\n')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
