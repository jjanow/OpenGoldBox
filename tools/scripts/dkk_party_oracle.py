#!/usr/bin/env python3
"""Death Knights of Krynn v1.10: the record recalculations, Train, the knight orders, the hit point routines, Create and
Modify run by the program itself (por_emu.py, unicorn) on made-up records, for GoldBox.Core's DkkRecalcProgramTests and
DkkPartyProgramTests (docs/re/dkk-party.md).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E dkk_party_oracle.py GAMEDIR OUTDIR [recalc] [train] [create] [modify] [ability]      (default: all)

A record is our joined form: the program's 216 bytes, then its 220-byte caster part (the far pointer at 0xC2; zero = none).
- recalc.json: tpov_00cf:0e46 (stat; movement :1241 with effects and the party's cell DS:0862) and tpov_00e5:050b (class:
  THAC0, attacks, slots :0000 with Wisdom :071e, saves :08ff, thief skills :0b3d, item mask). Nothing is trapped.
- train.json: Train tpov_0061:43b6, the order change :4da1 and the order page :4ea4, the hit point gain and loss
  tpov_0092:3193, the most :3454 and the least hit points :42d4, the check "able to train" tpov_00cf:38c7. Trapped: the member
  pick, texts, windows, yes / no, the spell pick, the dice tpov_00c5:11e8 (the case's rolls, logged).
- create.json: Create tpov_0061:05c7 from a set RandSeed (DS:84AC) and list picks; the roster writer tpov_005a:0abc records the
  result. Trapped: GetMem / FreeMem, lists, yes / no, the name prompt, the icon editor, drawing. The dice run for real.
- modify.json: Modify tpov_0061:25d4 on a created record: menu answers 0 add, 1 subtract, 2 keep, 3 exit, or 0x100 | scan code.
The tables go in as the program holds them (the fixtures are private); no text is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

CHAR, CASTER = 0xD8, 0xDC
REC = CHAR + CASTER
ITEMS_DS, ITEM, TEMPLATES, POOL = 0x9AA6, 0x3F, 0xA2B9, 0xDBB9
CUR, AREA, CREATING, DEBUG, NOTHING, SEED = 0xA2C2, 0x8C31, 0x8C5C, 0xC46A, 0xC469, 0x84AC
HALL, MOVE = 0x2A8, 0x372  # the words at DS:0836 and DS:0862
DUMPS = [(0x0584, 0xE4), (0x7100, 0x1300)]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return open(os.path.join(gamedir, f), 'rb').read()
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        self.e = e = Emu(find(gamedir, 'START.EXE'), find(gamedir, 'GAME.OVR'))
        if e.dseg != 0xBCE:
            raise SystemExit('not Death Knights v1.10 (data segment %#x)' % e.dseg)
        if e.dsw(0x836) != HALL or e.dsw(0x862) != MOVE:
            raise SystemExit('area cells moved')
        self.unit = {p: fo for fo, _, p in e.units}
        self.log, self.keys, self.pending = [], [], None
        o = self.ovr
        o(0x92, 0x3067, Emu.ret(0, 1))
        e.trap_start(0, 0x5934, self._refuse)
        e.trap_start(0, 0x1674, Emu.ret(8))
        o(0xCF, 0x1B3B, Emu.ret(10))
        e.trap_start(0, 0x51AA, Emu.ret(12))
        e.trap_start(0, 0x10F0, Emu.ret(2))
        o(0xCF, 0x19C5, self._message)
        o(0xE9, 0x2048, self._yesno)
        o(0xE9, 0x00CB, Emu.ret(2))
        o(0xE9, 0x0F1B, self._menu)
        o(0x92, 0x2D2A, self._pick)
        e.trap_start(0, 0xA2AF, self._getmem)
        e.trap_start(0, 0xA2C4, Emu.ret(6))
        o(0xE9, 0x20A3, self._newlist)
        o(0xE9, 0x0000, self._entry)
        o(0xE9, 0x2156, Emu.ret(4))
        o(0xE9, 0x1B82, self._list)
        o(0x92, 0x006E, Emu.ret(0))
        o(0x92, 0x0AAE, Emu.ret(4))
        o(0x92, 0x0751, Emu.ret(0))
        o(0x92, 0x05FF, Emu.ret(0))
        e.trap_start(0, 0x556D, self._readstr)
        o(0x61, 0x3CAC, Emu.ret(0))
        o(0x5A, 0x0ABC, self._roster)
        o(0x61, 0x249A, Emu.ret(4))
        e.trap_start(0, 0x6DC6, Emu.ret(0, 1))
        e.trap_start(0, 0x6C84, self._readkey)

    def at(self, unit, off):
        return self.unit[unit] + off

    def ovr(self, unit, off, fn):
        self.e.trap_ovr(self.at(unit, off), fn)

    # ---- traps
    def _refuse(self, e):
        off, seg = e.arg(4), e.arg(6)
        self.log.append(['refuse', {0x1561: 'hall', 0x1412: 'xp', 0x1542: 'status'}.get(off, 'other')
                         if seg == e.dseg else 'other'])
        e.pop_ret(8)

    def _message(self, e):
        self.log.append(['message'])
        e.pop_ret(4)

    def _yesno(self, e):
        a = self.answers.pop(0) if self.answers else 'N'
        self.log.append(['yesno', a])
        e.pop_ret(6, e.dsb(0x57C0 if a == 'Y' else 0x57C1))

    def _menu(self, e):
        k = self.keys.pop(0) if self.keys else self.menuend
        e.set_dsb(0xC0F8, 1 if k >= 0x100 or k == 0x1B else 0)
        self.log.append(['menu', k])
        e.pop_ret(12, k & 0xFF)

    def _readkey(self, e):
        if self.pending is not None:
            k, self.pending = self.pending, None
        else:
            k = self.keys.pop(0) if self.keys else 0x148
            if k >= 0x100:
                self.pending, k = k & 0xFF, 0
        e.pop_ret(0, k)

    def _pick(self, e):
        s, more = self.picks.pop(0) if self.picks else (0, 0)
        e.wb(e.arg(2) * 16 + e.arg(0), [more])
        self.log.append(['pick', s, more])
        e.pop_ret(12, s)

    def _dice(self, e):
        sides, count = e.arg(0) & 0xFF, e.arg(2) & 0xFF
        r = self.rolls.pop(0) if self.rolls else count
        self.log.append(['dice', sides, count, r])
        e.pop_ret(4, r)

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _newlist(self, e):
        p = e.alloc(0x40)
        e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', p[1], p[0]))
        e.pop_ret(6)

    def _entry(self, e):
        off, seg = e.arg(0), e.arg(2)
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(6, off)

    def _list(self, e):
        # (var entry, var position, var flag, ...): the first parameter is pushed last
        p = self.lists.pop(0)
        self.log.append(['list', p])
        e.wb(e.arg(6) * 16 + e.arg(4), struct.pack('<H', p))
        e.pop_ret(0x24, 0)

    def _readstr(self, e):
        # root:556d, a string function: its result's address lies under the arguments and stays on the stack
        e.wb(e.arg(12) * 16 + e.arg(10), b'\x06ORACLE')
        e.pop_ret(10)

    def _roster(self, e):
        # tpov_005a:0abc(record, stem): the record is the current one
        self.saved = self.take((e.dsw(CUR + 2), e.dsw(CUR)))
        self.log.append(['roster'])
        e.pop_ret(8)

    # ---- records
    def put(self, data, items=(), effects=()):
        e = self.e
        nxt = b'\0\0\0\0'
        for node in reversed(items):
            seg, _ = e.alloc(ITEM)
            b = bytearray(node)
            b[0x2A:0x2E] = nxt
            e.wb(seg * 16, b)
            nxt = struct.pack('<HH', 0, seg)
        d = bytearray(data)
        d[0x7D:0x81] = nxt
        nxt = b'\0\0\0\0'
        for node in reversed(effects):
            seg, _ = e.alloc(9)
            b = bytearray(node[:5]) + nxt
            e.wb(seg * 16, b)
            nxt = struct.pack('<HH', 0, seg)
        d[0x3A:0x3E] = nxt
        rec = e.alloc(CHAR)
        if any(d[0xC2:0xC6]):
            c = e.alloc(CASTER)
            e.wb(c[0] * 16, d[CHAR:])
            d[0xC2:0xC6] = struct.pack('<HH', 0, c[0])
        e.wb(rec[0] * 16, d[:CHAR])
        return rec

    def raw(self, rec):
        e = self.e
        r = bytearray(e.rb(rec[0] * 16 + rec[1], CHAR))
        o, s = struct.unpack_from('<HH', r, 0xC2)
        r += e.rb(s * 16 + o, CASTER) if o or s else bytes(CASTER)
        r[0xC2:0xC6] = b'\1\0\0\0' if o or s else bytes(4)
        return r

    def chain(self, ptr, size, nxt):
        out, (off, seg) = [], ptr
        while (off or seg) and len(out) < 40:
            node = self.e.rb(seg * 16 + off, size)
            out.append((node, (off, seg)))
            off, seg = struct.unpack_from('<HH', node, nxt)
        return out

    def take(self, rec):
        r = self.raw(rec)
        eff = [n[:5].hex() for n, _ in self.chain(struct.unpack_from('<HH', r, 0x3A), 9, 5)]
        items = [n.hex() for n, _ in self.chain(struct.unpack_from('<HH', r, 0x7D), ITEM, 0x2A)]
        for a, b in ((0x3A, 4), (0x7D, 56), (0xB9, 8)):
            r[a:a + b] = bytes(b)
        return {'record': r.hex(), 'effects': eff, 'items': items}

    def fresh(self, hall=0, move=0):
        e = self.e
        e.reset_heap()
        self.log = []
        area = e.alloc(0x800)
        e.set_dsptr(AREA, area)
        e.wb(area[0] * 16 + HALL, [hall])
        e.wb(area[0] * 16 + MOVE, [move])
        for off in (CREATING, DEBUG, NOTHING, 0xC0F8):
            e.set_dsb(off, 0)
        return area

    # ---- recalc
    def recalc(self, case):
        e = self.e
        self.fresh(move=case['move'])
        e.wb(e.ds(ITEMS_DS), bytes(0x800))
        for t, entry in case['table'].items():
            e.wb(e.ds(ITEMS_DS + 16 * int(t)), bytes.fromhex(entry))
        data = bytes.fromhex(case['record'])
        rec = self.put(data, [bytes.fromhex(x) for x in case['items']], [bytes.fromhex(x) for x in case['effects']])
        if case['mode'] in ('stat', 'load'):
            e.call(self.at(0xCF, 0x0E46), rec)
        if case['mode'] in ('class', 'load'):
            e.call(self.at(0xE5, 0x050B), rec)
        after = self.raw(rec)
        nodes = [p for _, p in self.chain(struct.unpack_from('<HH', after, 0x7D), ITEM, 0x2A)]
        eq = {}
        for k in range(13):
            q = struct.unpack_from('<HH', after, 0x81 + 4 * k)
            if q != (0, 0):
                eq[str(k)] = nodes.index(q)
        out = dict(case)
        out['equipment'] = eq
        out['changed'] = self.changed(data, after)
        out['readied_after'] = [e.rb(s * 16 + o + 0x34)[0] for o, s in nodes]
        out['weight'] = e.dsw(0x8956)
        return out

    @staticmethod
    def changed(before, after):
        skip = set(range(0x7D, 0xB5)) | set(range(0x3A, 0x3E)) | set(range(0xC2, 0xC6))
        return {'%X' % i: after[i] for i in range(REC) if after[i] != before[i] and i not in skip}

    # ---- one ability (tpov_00c5:16d8)
    def ability(self, case):
        self.fresh()
        rec = self.put(bytes.fromhex(case['record']), [bytes.fromhex(x) for x in case['items']],
                       [bytes.fromhex(x) for x in case['effects']])
        self.e.call(self.at(0xC5, 0x16D8), [rec[0], rec[1], case['ability']])
        after = self.take(rec)
        out = dict(case)
        out['changed'] = self.changed(bytes.fromhex(case['record']), bytes.fromhex(after['record']))
        out['effectsAfter'] = after['effects']
        return out

    # ---- train and the hit points
    def train(self, case):
        e = self.e
        self.fresh(hall=case.get('hall', 0))
        self.ovr(0xC5, 0x11E8, self._dice)
        self.answers = list(case.get('answers', []))
        self.keys = list(case.get('keys', []))
        self.menuend = 1
        self.picks = [tuple(p) for p in case.get('picks', [])]
        self.rolls = list(case.get('rolls', []))
        data = bytes.fromhex(case['record'])
        rec = self.put(data)
        e.set_dsptr(CUR, rec)
        e.set_dsb(CREATING, case.get('creating', 0))
        mode, ax = case['mode'], None
        out = dict(case)
        if mode == 'train':
            e.call(self.at(0x61, 0x43B6))
        elif mode == 'knight':
            e.call(self.at(0x61, 0x4EA4))
        elif mode == 'advance':
            e.call(self.at(0x61, 0x4DA1), rec)
        elif mode == 'hp':
            e.call(self.at(0x92, 0x3193), [rec[0], rec[1], case['mask'], case['classes'], case['gain']])
        elif mode == 'limits':
            out['most'] = e.call(self.at(0x92, 0x3454), rec)[0] & 0xFFFF
            out['least'] = e.call(self.at(0x61, 0x42D4), rec)[0] & 0xFF
            out['able'] = e.call(self.at(0xCF, 0x38C7), rec)[0] & 0xFF
        out['changed'] = self.changed(data, self.raw(rec))
        out['nothing'] = e.dsb(NOTHING)
        out['log'] = self.log
        return out

    # ---- create, modify
    def create(self, seed, picks, rerolls, keep):
        e = self.e
        self.fresh(hall=0x34)
        lin = self.e.unit_linear(self.at(0xC5, 0x11E8))[0]
        self.e.traps.pop(lin, None)
        e.wb(e.ds(POOL), bytes(0x3F * 129))
        e.set_dsptr(CUR, (0, 0))
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        self.lists = list(picks)
        self.answers = ['Y'] * rerolls + ['N', 'Y' if keep else 'N']
        self.saved = None
        e.call(self.at(0x61, 0x05C7))
        if self.lists or self.answers:
            raise RuntimeError('unused picks %r answers %r' % (self.lists, self.answers))
        out = dict(self.saved or {})
        out['seedAfter'] = e.dsw(SEED) | e.dsw(SEED + 2) << 16
        return out

    def modify(self, made, keys):
        e = self.e
        self.fresh()
        rec = self.put(bytes.fromhex(made['record']), [bytes.fromhex(x) for x in made['items']],
                       [bytes.fromhex(x) for x in made['effects']])
        e.set_dsptr(CUR, rec)
        self.keys, self.pending, self.menuend = list(keys), None, 3
        e.call(self.at(0x61, 0x25D4))
        return self.take(rec)['record'], len(self.keys)


# ---- cases -----------------------------------------------------------------------------------------------------------
def blank(rng, caster):
    r = bytearray(rng.randrange(256) for _ in range(REC))
    for off, size in ((0x3A, 4), (0x7D, 56), (0xB9, 8), (0xC2, 4)):
        r[off:off + size] = bytes(size)
    if caster:
        r[0xC2] = 1
    else:
        r[CHAR:] = bytes(CASTER)
    return r


def recalc_cases(n, mode, seed):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = blank(rng, rng.random() < 0.8)
        r[0x11] = rng.choice([rng.randrange(3, 19), 18, 18, rng.randrange(3, 26)])
        r[0x1C] = rng.choice([0, rng.randrange(0, 101), 100])
        for o in (0x13, 0x15, 0x17, 0x19):
            r[o] = rng.choice([rng.randrange(3, 26), rng.randrange(3, 19), rng.randrange(3, 19)])
        r[0x20] = rng.choice([rng.randrange(0, 8), rng.randrange(0, 7), 6, 0, 1, 5])
        r[0x22] = rng.choice([0, 1, 2, 3, rng.randrange(256)])
        r[0x23] = rng.choice([0, 3, 6, rng.randrange(0, 8), rng.randrange(256)])
        r[0x24] = rng.choice([0, 1, 2, 3, rng.randrange(256)])
        for k in range(8):
            r[0x45 + k] = rng.choice([0, 0, 0, 0, rng.randrange(1, 19 if k == 6 else 15), rng.randrange(1, 15), 0xFF])
        r[0x60] = rng.choice([0, 1, 1])
        for k in range(3):
            r[0x3F + 2 * k:0x41 + 2 * k] = rng.choice([0, rng.randrange(100), rng.randrange(3000)]).to_bytes(2, 'little')
        r[0x2F] = rng.choice([12, 12, 9, 6, rng.randrange(256)])
        r[0xC9] = rng.choice([0, 0, 1])
        types = [rng.randrange(128) for _ in range(4)] + [0x1E, 0x0C, 0x43, rng.choice([0x12, 0x13, 0x16, 0x1A])]
        table = {}
        for t in types:
            ent = bytearray(rng.randrange(256) for _ in range(16))
            ent[0] = rng.choice([0, 0, 1, 2, 2, 3, 9, 9, rng.randrange(4, 9), rng.randrange(10, 14), rng.randrange(256)])
            ent[1] = rng.choice([0, 1, 2, rng.randrange(256)])
            ent[6] = rng.choice([0, 0x80, 0x80 | rng.randrange(1, 10), rng.randrange(256)])
            ent[13] = rng.choice([0xFF, rng.randrange(256), 0])
            ent[14] = rng.choice([0, 1, 2, 4, 6, 0x80, 0x84, rng.randrange(256)])
            table[str(t)] = ent.hex()
        items = []
        for _ in range(rng.choice([0, 1, 2, 3, 4, 6])):
            it = bytearray(rng.randrange(256) for _ in range(ITEM))
            it[0x2A:0x2E] = bytes(4)
            it[0x2E] = rng.choice(types)
            it[0x32] = rng.choice([0, 0, 1, 2, 3, 0xFF])
            it[0x33] = rng.choice([0, rng.randrange(10), rng.randrange(256)])
            it[0x34] = rng.choice([0, 1, 1, 1])
            it[0x36] = rng.choice([0, 0, 1])
            it[0x37:0x39] = rng.choice([rng.randrange(0x97), rng.randrange(0x97, 400), rng.randrange(400, 2000),
                                        rng.randrange(50)]).to_bytes(2, 'little')
            it[0x39] = rng.choice([0, 0, 1, 2])
            it[0x3E] = rng.choice([0, 0, 0x81, 0x86, 0x8B, 0x82, 0x80, 0x80 | rng.randrange(128)])
            items.append(it.hex())
        effects = [bytes([rng.choice([0x27, 0x2A, 9, 5, 0x12, rng.randrange(1, 119)]), 0, 0, 0xFF, 0]).hex()
                   for _ in range(rng.choice([0, 0, 1, 2]))]
        out.append({'mode': mode, 'record': r.hex(), 'items': items, 'table': table, 'effects': effects,
                    'move': rng.choice([0, 0, 3, 6, 0xFD])})
    return out


ROWS = {2: 2, 3: 10, 4: 6, 6: 9}


def row_of(r, k):
    if k == 0:
        return 1 if r[0x23] > 4 else 0
    if k == 5:
        return 7 if r[0x24] == 1 else 8
    if k == 7:
        return {1: 3, 2: 4, 3: 5}[r[0x22]]
    return ROWS[k]


def member(rng):
    classes = rng.sample([0, 2, 3, 4, 5, 6, 7], rng.choice([1, 1, 1, 2, 2, 3]))
    r = blank(rng, any(k in (0, 3, 4, 5, 7) for k in classes))
    for o in range(0x10, 0x1C):
        r[o] = rng.randrange(3, 19)
    r[0x1C] = rng.choice([0, rng.randrange(0, 101)])
    r[0x19] = rng.choice([rng.randrange(3, 19), rng.randrange(3, 8), rng.randrange(15, 20)])
    r[0x20] = rng.randrange(0, 7)
    r[0x22] = rng.choice([1, 2, 3])
    r[0x23] = rng.randrange(0, 8)
    r[0x24] = rng.choice([1, 2])
    r[0x45:0x55] = bytes(16)
    for k in classes:
        r[0x45 + k] = rng.choice([rng.randrange(1, 14), rng.randrange(1, 4), rng.randrange(7, 13)])
    r[0x28] = rng.randrange(20, 200)
    r[0x6C] = rng.randrange(5, r[0x28])
    r[0xD6] = rng.choice([r[0x28], rng.randrange(1, r[0x28] + 1)])
    r[0xC7] = rng.choice([0] * 9 + [rng.randrange(1, 9)])
    return r


def train_cases(o, n, seed):
    e, rng, out = o.e, random.Random(seed), []

    def xp(row, lv):
        return struct.unpack('<i', e.rb(e.ds(0x7638 + row * 0xCC + 4 * lv), 4))[0]
    for _ in range(n):
        r = member(rng)
        k = rng.choice([k for k in range(8) if r[0x45 + k]])
        row, lv = row_of(r, k), r[0x45 + k]
        want = xp(row, lv + 1)
        r[0x62:0x66] = struct.pack('<i', max(0, rng.choice([want, want - 1, want, want * 2 + 1, xp(row, lv + 2),
                                                             want + rng.randrange(0, 5000), rng.randrange(3000000)])))
        bits = [2, 2, 8, 16, 32, 1, 4, 16]
        creating = 1 if rng.random() < 0.3 else 0
        out.append({'mode': 'train', 'record': r.hex(), 'creating': creating,
                    'hall': rng.choice([0xFF, 0x7F, 0, bits[k], rng.randrange(256)]), 'answers': [rng.choice('YYYN')],
                    'picks': [[0, 1]] * rng.randrange(0, 3) + [[rng.randrange(1, 0x73), 0]],
                    'rolls': [rng.randrange(1, 21) for _ in range(12)]})
    for i in range(n):
        r = member(rng)
        for k in (3, 7):
            r[0x45 + k] = 0
        r[0xC2] = 1
        r[0x4C] = rng.choice([rng.randrange(1, 15), rng.randrange(2, 6), rng.randrange(8, 13)])
        r[0x22] = rng.choice([1, 2])
        if i % 3 == 0:
            r[0x22] = rng.choice([0, 1, 2, 3])
            r[0x4C] = rng.choice([0, r[0x4C]])
        near = rng.random() < 0.7
        for j in range(6):
            low = e.dsb((0x5A4 if r[0x22] == 1 else 0x5AA) + j)
            r[0x10 + 2 * j] = low + rng.choice([0, 1, 2, 3] + [-1] * (rng.random() < 0.2)) if near else rng.randrange(3, 19)
        r[0x62:0x66] = struct.pack('<i', rng.choice([xp(4, 3), xp(4, 3) - 1, xp(5, 4), xp(5, 4) - 1, rng.randrange(60000),
                                                     rng.randrange(3000000)]))
        out.append({'mode': 'knight' if i % 2 else 'advance', 'record': r.hex(), 'keys': [rng.choice([0, 0, 1])]}
                   if r[0x22] in (1, 2) and r[0x4C] else {'mode': 'knight', 'record': r.hex(), 'keys': [1]})
    for _ in range(n):
        r = member(rng)
        out.append({'mode': 'hp', 'record': r.hex(), 'gain': rng.choice([0, 1]), 'classes': rng.choice([1, 1, 2, 3, 0]),
                    'mask': rng.choice([0xFF, 0xFF, 1 << rng.randrange(6)]), 'rolls': [rng.randrange(1, 21) for _ in range(12)]})
    for _ in range(n):
        r = member(rng)
        k = rng.choice([k for k in range(8) if r[0x45 + k]])
        want = xp(row_of(r, k), r[0x45 + k] + 1)
        r[0x62:0x66] = struct.pack('<i', max(0, rng.choice([want, want - 1, rng.randrange(3000000)])))
        out.append({'mode': 'limits', 'record': r.hex()})
    return out


def ability_cases(n, seed):
    rng, out = random.Random(seed), []
    for i in range(n):
        r = member(rng)
        r[0x1C] = rng.choice([0, r[0x1D], rng.randrange(0, 101)])
        r[0x1D] = rng.choice([0, 0, rng.randrange(1, 101)])
        r[0x18] = rng.choice([r[0x18], rng.randrange(13, 19), rng.randrange(18, 27)])
        r[0x4D:0x55] = bytes(rng.choice([0, 0, rng.randrange(1, 15)]) for _ in range(8))
        items = []
        for _ in range(rng.choice([0, 1, 1, 2, 3])):
            it = bytearray(ITEM)
            it[0x34] = rng.choice([0, 1, 1, 1])
            it[0x3D] = rng.randrange(0, 7)
            it[0x3E] = 0x80 | rng.choice([2, 3, 5, 6, 8, 8, 10, 12, 13, rng.randrange(0, 20)])
            items.append(it.hex())
        effects = [bytes([rng.choice([0x26, 0x71, 0x0C, 0x0E, 0x3E, 0x26]), 10, 0, rng.choice([rng.randrange(1, 9),
                   rng.randrange(256)]), 0]).hex() for _ in range(rng.choice([0, 1, 1, 2]))]
        out.append({'ability': i % 6, 'record': r.hex(), 'items': items, 'effects': effects})
    return out


def create_cases(o, n, seed, modify):
    e, rng, out = o.e, random.Random(seed), []
    # made-up item templates (the ITEM0 file's place): type and word bytes that name the id
    for i in range(1, 97):
        e.wb(e.ds(TEMPLATES + 17 * i), [i] + [(i * 7 + k) & 0x7F for k in range(1, 17)])
    e.wb(e.ds(ITEMS_DS), bytes((t * 5 + k * 3) & 0x7F if k in (6, 9, 10, 11, 14) else (t % 9 if k == 0 else 0xFF if k == 13 else 1)
                               for t in range(128) for k in range(16)))
    while len(out) < n:
        race = rng.randrange(7)
        count = e.dsb(0x7423 + 15 * race)
        c = rng.randrange(1, count + 1)
        code = e.dsb(0x7423 + 15 * race + c)
        picks, mask = [race + 1, rng.randrange(1, 3), c], 0xFF
        if code in (0, 8, 9, 10, 11, 12):
            deity = 6 if race in (3, 4) else rng.randrange(1, 8)
            picks.append(1 if race in (3, 4) else deity)
            mask = 0x15 if deity <= 4 else 0x2E
        aligns = sum(1 for b in range(6) if (e.dsb(0x7618 + code) & mask) >> b & 1)
        if aligns == 0:
            continue
        picks.append(rng.randrange(1, aligns + 1))
        seed, rerolls, keep = rng.randrange(1 << 32), rng.randrange(3), modify or rng.randrange(8) != 0
        r = o.create(seed, picks, rerolls, keep)
        case = {'seed': seed, 'picks': picks, 'rerolls': rerolls, 'keep': keep}
        if not modify:
            out.append({**case, **r})
            continue
        made = {k: r[k] for k in ('record', 'effects', 'items')}
        if rng.randrange(10) == 0:
            b = bytearray.fromhex(made['record'])
            b[0x62] ^= 0x40
            made['record'] = b.hex()
        # the field is tracked: menu answers off the name, letters and Backspace / Delete on it
        keys, field = [], 0
        for _ in range(rng.randrange(1, 60)):
            x = rng.randrange(20)
            if x < 3:
                keys.append(rng.choice([0x150, 0x148]))
                field = (field + (1 if keys[-1] == 0x150 else 7)) % 8
            elif field == 6:
                keys.append(rng.choice([ord('A'), ord('K'), ord('S'), ord('E'), ord('b'), ord(' '), 8, 0x153, 0x1B, 0x0D]))
            else:
                keys += [rng.randrange(2)] * rng.choice([1, 1, 2, 6])
        if field == 6:
            keys.append(0x148)
        keys.append(rng.choice([2, 2, 2, 3, 0x1B]))
        after, left = o.modify(made, keys)
        out.append({**case, 'before': made['record'], 'effects': made['effects'], 'items': made['items'], 'keys': keys,
                    'record': after, 'left': left})
    return out


def main(argv):
    o, outdir, what = Oracle(argv[1]), argv[2], argv[3:] or ['recalc', 'train', 'create', 'modify', 'ability']
    e = o.e
    os.makedirs(outdir, exist_ok=True)
    dump = {'%X' % a: e.rb(e.ds(a), n).hex() for a, n in DUMPS}
    dump['6A80'] = e.rb(e.ds(0x6A80), 0x680).hex()
    for w in what:
        if w == 'recalc':
            cases = [o.recalc(c) for k, m in enumerate(('stat', 'class', 'load')) for c in recalc_cases(300, m, 2310 + k)]
        elif w == 'train':
            cases = [o.train(c) for c in train_cases(o, 400, 2314)]
        elif w == 'ability':
            cases = [o.ability(c) for c in ability_cases(600, 2316)]
        else:
            cases = create_cases(o, 400, 2315, w == 'modify')
        doc = {'program': 'DKoK v1.10 GAME.OVR', 'ds': dump, 'cases': cases}
        if w in ('create', 'modify'):
            doc['templates'] = e.rb(e.ds(TEMPLATES + 17), 17 * 96).hex()
            doc['itemTable'] = e.rb(e.ds(ITEMS_DS), 0x800).hex()
        with open(os.path.join(outdir, w + '.json'), 'w') as f:
            json.dump(doc, f, separators=(',', ':'))
        print(w, len(cases))


if __name__ == '__main__':
    main(sys.argv)
