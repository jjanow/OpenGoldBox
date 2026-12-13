#!/usr/bin/env python3
"""Pools of Darkness v1.10: the after-combat step, unit tpov_004f (GAME.OVR 0x4509), run under unicorn (por_emu.py) on
made-up creature lists, for GoldBox.Core's PodAfterCombatProgramTests (docs/re/pod-after-combat.md).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    pod_after_combat_oracle.py GAMEDIR [N per kind, default 300] > after_combat.json

Kinds (each case runs one routine): bundle :0000, share :0247, award :051d, results :072b, summary :0b99, loot :107c,
monsters :1308, driver :145f (end to end). A case: 1..12 creatures (510-byte records linked at +0x1E3 from DS:9CF2,
combat records of 0x16 bytes at +0x1E7, raw +0x12 = not party, a few nil; items of 63 bytes linked at +0x2A from
+0x1A7), the global area DS:87F8 (an allocated 0x400 block), the treasure pool (DS:A7BE three dwords, DS:A7CA items,
DS:9CFA the last thrown item), the current creature DS:9CEE and the cells the unit writes (random first, so every write
shows). Run as they are: System's longint maths, GetMem, Move, Str, FillChar, the pool check tpov_00b5:0e45. Trapped and
logged (answers from the case): the effect removal tpov_00e2:0104, item naming tpov_00ec:0484, tpov_00ec:38fa (answers
a byte made from the record), the recalculation tpov_00ec:0ebf, the creature removal tpov_0075:3770 (done here as the
routine does it: off the list, DS:9CEE, the party count), tpov_00ec:3e0e, the screens and menus. A longint division by 0
(run-time error 200 in the original) is answered 0 and logged ``div0``: the fixed program (original-bugs.md).
Out: the log, the creatures' bytes, the list order, the pool, the cells, the global bytes (text calls are logged by
their DS offset only), and under ``texts`` the step's own texts (the fixture is private: tests compare, never quote).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_BX, UC_X86_REG_CX, UC_X86_REG_DX  # noqa: E402

REC, CREC, ITEM = 0x1FE, 0x16, 0x3F
BASE = 0x4509
ROUTINES = {'bundle': 0x0000, 'share': 0x0247, 'award': 0x051D, 'results': 0x072B, 'summary': 0x0B99,
            'loot': 0x107C, 'monsters': 0x1308, 'driver': 0x145F}
LIST, CUR, MONEY, POOL, THROWN, GLOB = 0x9CF2, 0x9CEE, 0xA7BE, 0xA7CA, 0x9CFA, 0x87F8
CELLS = {'8814': 0x8814, '7ff4': 0x7FF4, '7ff5': 0x7FF5, '7ff6': 0x7FF6, '7ff7': 0x7FF7, 'c57a': 0xC57A,
         'c57f': 0xC57F, '8815': 0x8815, '880c': 0x880C, '9d92': 0x9D92, '9d93': 0x9D93, 'aae5': 0xAAE5}
GBYTES = [0x00, 0x14, 0x1B, 0x1C, 0x1D, 0x1E, 0x1F, 0x2E]
KEYS = (0x1B, 0x48, 0x50)
RET_LOOT, RET_TAKE, RET_WAIT = 0x11BA, 0x0FCF, 0x0D7F   # 0108:1009's return offsets in the unit


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


# ---- cases ----

def gen_item(rng, tpl):
    b = bytearray(tpl)
    if rng.random() < 0.3:
        b[0x39] = rng.choice([0, 1, 3, 100, 200, 255])
    if rng.random() < 0.2:
        b[0x34] = rng.randint(0, 1)
    if rng.random() < 0.15:
        b[rng.choice([0x3C, 0x3D, 0x3E])] = rng.randint(0, 3)
    if rng.random() < 0.1:
        b[rng.choice([0x2F, 0x32, 0x37])] ^= 1
    return b


def gen_template(rng):
    b = bytearray(rng.randrange(256) for _ in range(ITEM))
    b[0x2A:0x2E] = bytes(4)
    b[0x2E] = rng.choice([0x49, 1, 2, 0x10, 0x4D, 0x2C])
    b[0x2F], b[0x30], b[0x31] = rng.randint(0, 3), rng.randint(0, 3), rng.randint(0, 3)
    b[0x32] = rng.choice([0, 0, 1, 2, 3, 5, 0xFF, 90, 127, 0x80])
    b[0x33] = rng.randint(0, 2)
    b[0x34] = rng.randint(0, 1)
    b[0x36] = rng.randint(0, 2)
    b[0x37], b[0x38] = rng.choice([(0, 0), (1, 0), (5, 1)])
    b[0x39] = rng.choice([0, 0, 1, 1, 2, 10, 120, 200, 255])
    b[0x3C] = rng.choice([0, 0, 1, 2])
    b[0x3D], b[0x3E] = rng.randint(0, 1), rng.randint(0, 1)
    return b


def gen_case(rng, kind):
    tpls = [gen_template(rng) for _ in range(rng.choice([1, 2, 3]))]
    n = rng.randint(1, 12)
    party = rng.randint(1, min(n, 8))
    recs = []
    for i in range(n):
        is_party = i < party
        r = {'status': rng.choice([0, 0, 0, 1, 2, 3, 4, 5, 6, 9, 9]),
             'inplay': rng.choice([0, 1, 1, 1, 2]),
             'hostile': (0 if is_party else 1) if rng.random() < 0.85 else rng.choice([0, 1, 2]),
             'notparty': (0 if is_party else 1) if rng.random() < 0.95 else rng.choice([0, 1, 2]),
             'npc': rng.choice([0, 0, 0, 0x80, 0x85, 0x7F, 0x32, 0xB2]) if is_party else rng.choice([0, 0x80, 0x32]),
             'class': rng.randint(-2, 18) & 0xFF,
             'ab': [rng.randint(3, 19) for _ in range(4)],
             'xp': rng.randint(0, 0xFFFFFFFF) if rng.random() < 0.2 else rng.randint(0, 3000000),
             'xpv': rng.choice([0, rng.randint(0, 500), rng.randint(0, 65535)]),
             'money': [rng.choice([0, 0, rng.randint(0, 300), rng.randint(0, 65535)]) for _ in range(3)],
             'hp': rng.choice([0, 0, 1, 5]),
             'crec': rng.random() > 0.04,
             'spells': [rng.choice([0, 0, 0, 0, 1, 5, 0x0B, 0x4D, 0x22]) if rng.random() < 0.05 else 0
                        for _ in range(0x8D)],
             'items': [gen_item(rng, rng.choice(tpls)).hex() for _ in range(rng.choice([0, 0, 1, 2, 3]))]}
        recs.append(r)
    glob = {g: rng.choice([0, 0, 1, 2]) for g in GBYTES}
    glob[0x1F] = party if rng.random() < 0.85 else rng.randint(0, 9)
    glob[0x1C] = rng.choice([0, 0, 1])
    glob[0x1D] = rng.choice([0, 0, 0, 1, 2])
    glob[0x1E] = rng.choice([0, 0, 0, 1])
    pool = [gen_item(rng, rng.choice(tpls)).hex() for _ in range(rng.choice([0, 0, 1, 2, 4]))]
    money = [rng.choice([0, 0, 0, rng.randint(0, 1000), rng.randint(0, 0x7FFFFFFF), rng.randint(0, 0xFFFFFFFF)])
             for _ in range(3)]
    cells = {k: rng.choice([0, 1, 2, 0x5A]) for k in CELLS}
    case = {'kind': kind, 'records': recs, 'globals': {str(k): v for k, v in glob.items()}, 'pool': pool,
            'money': money, 'thrown': rng.choice([-1, -1] + list(range(len(pool)))),
            'cur': rng.randrange(n), 'demo': 1 if rng.random() < (0.08 if kind in ('driver', 'results') else 0) else 0,
            'share_in': rng.randint(-5000, 900000), 'cells': cells,
            'answers': {'loot': [rng.choice([0, 1, 1, 2, 3, 4, 5, 5, 0x1B, 0x48, 0x50, 7])
                                 for _ in range(rng.randint(0, 6))],
                        'take': [rng.choice([0, 1, 1, 2, 0x1B, 0x48]) for _ in range(rng.randint(0, 4))],
                        'pick': [[1 if rng.random() < 0.2 else 0, rng.randint(0, 7)] for _ in range(rng.randint(0, 5))],
                        'give': [rng.choice([0, 0, 1]) for _ in range(rng.randint(0, 4))],
                        'yes': [rng.random() < 0.5 for _ in range(rng.randint(0, 3))]}}
    if kind == 'bundle':
        case['pool'] = [gen_item(rng, rng.choice(tpls)).hex() for _ in range(rng.randint(1, 8))]
        case['target'] = rng.randrange(len(case['pool']))
        case['thrown'] = -1
    if kind == 'award':
        case['share_in'] = rng.choice([0, 7, 99, 1234, rng.randint(-100000, 2000000)])
    if kind == 'summary':
        for k in ('7ff4', '7ff5', 'c57f'):
            cells[k] = rng.choice([0, 0, 1])
    if kind in ('share', 'results', 'driver') and rng.random() < 0.15:
        cells['c57a'] = glob[0x1F] if kind == 'share' else cells['c57a']   # some zero divisors
    return case


# ---- the oracle ----

class AfterCombatOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise RuntimeError('not PoD v1.10 (data segment %#x)' % e.dseg)
        self.ds0 = e.rb(e.ds(0), 0x10000)
        self.yes = e.dsb(0x5363)
        t = e.trap_start
        L = self._log
        t(0x0052, 0x2A, self._give)
        t(0x0075, 0x2A, self._leave)
        t(0x00AA, 0x39, lambda e: L(e, ['view'], 4))
        t(0x00AA, 0x4D, lambda e: L(e, ['move', e.arg(0) & 0xFF], 2))
        t(0x00B5, 0x2A, lambda e: L(e, ['poolmoney'], 0))
        t(0x00B5, 0x2F, lambda e: L(e, ['sharemoney'], 0))
        t(0x00B5, 0x34, lambda e: L(e, ['takemoney'], 0))
        t(0x00BB, 0x39, lambda e: L(e, ['detect', e.arg(8) & 0xFF], 10))
        t(0x00E2, 0x2F, lambda e: L(e, ['effect', self._rec(e.arg(8), e.arg(6)), e.arg(4) & 0xFF], 10))
        t(0x00EC, 0x2A, self._name)
        t(0x00EC, 0x2F, lambda e: L(e, ['refresh', self._rec(e.arg(2), e.arg(0))], 4))
        t(0x00EC, 0x34, lambda e: L(e, ['mark', e.arg(0) & 0xFF, self._rec(e.arg(4), e.arg(2))], 6))
        t(0x00EC, 0x4D, lambda e: L(e, ['recalc', self._rec(e.arg(2), e.arg(0))], 4))
        t(0x00EC, 0xDE, lambda e: L(e, ['redraw'], 0))
        t(0x00EC, 0x10B, self._ready)
        t(0x00EC, 0x11A, lambda e: L(e, ['end'], 0))
        t(0x0108, 0x2A, self._entry)
        t(0x0108, 0x2F, lambda e: L(e, ['menu', e.arg(0) & 0xFF], 2))
        t(0x0108, 0x34, self._ask)
        t(0x0108, 0x3E, self._pick)
        t(0x0108, 0x43, self._yesno)
        t(0x0142, 0xD4, lambda e: L(e, ['clear'], 2))
        t(0x047F, 0x354, lambda e: L(e, ['text', self._str(e), e.arg(8) & 0xFF], 12))
        t(0x047F, 0x498, lambda e: L(e, ['text2', self._str(e)], 18))
        t(0x047F, 0xB2E, lambda e: L(e, ['text3', self._str(e)], 8))
        t(0x047F, 0xF07, lambda e: L(e, ['clearask'], 8))
        t(0x0670, 0x3ED, lambda e: e.pop_ret(4))                         # an item's Dispose
        t(0x0825, 0x23F, self._getmem)
        t(0x0825, 0x254, lambda e: L(e, ['freerec', self._crec_owner(e.arg(4), e.arg(2))], 6))
        t(0x0825, 0x173D, lambda e: self.log.append(['shown', self._s32(e.arg(8) | e.arg(10) << 16)]))  # Str: runs on
        t(0x0825, 0x9DA, self._div)

    @staticmethod
    def _s32(v):
        return v - (1 << 32) if v >= 1 << 31 else v

    def _log(self, e, entry, nbytes, ax=None):
        self.log.append(entry)
        e.pop_ret(nbytes, ax)

    def _str(self, e):
        return e.arg(0) if e.arg(2) == e.dseg else -1

    def _rec(self, seg, off):
        return self.index.get((seg, off), -1)

    def _crec_owner(self, seg, off):
        return self.crecs.get((seg, off), -1)

    def _next(self, p):
        o, s = struct.unpack('<HH', self.e.rb(p[0] * 16 + p[1] + 0x1E3, 4))
        return s, o

    def _pool_items(self):
        out, p = [], self.e.dsptr(POOL)
        while p != (0, 0):
            out.append(p)
            o, s = struct.unpack('<HH', self.e.rb(p[0] * 16 + p[1] + 0x2A, 4))
            p = (s, o)
        return out

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _div(self, e):
        if e.uc.reg_read(UC_X86_REG_CX) == 0 and e.uc.reg_read(UC_X86_REG_BX) == 0:
            self.log.append(['div0'])
            e.uc.reg_write(UC_X86_REG_DX, 0)
            e.pop_ret(0, 0)

    def _name(self, e):
        item, owner = (e.arg(10), e.arg(8)), (e.arg(14), e.arg(12))
        if owner == (0, 0):
            pool = self._pool_items()
            self.log.append(['name', -1, pool.index(item) if item in pool else -1])
        else:
            self.log.append(['name', self._rec(*owner), self.items.get(item, -1)])
        e.pop_ret(16)

    def _ready(self, e):
        p = (e.arg(2), e.arg(0))
        rec = e.rb(p[0] * 16 + 0x172, 4)
        self.log.append(['ready', self._rec(*p)])
        e.pop_ret(4, (rec[0] ^ rec[1] ^ 0x5A) & 0xFF)

    def _leave(self, e):
        # tpov_0075:3770 (free icon = last pushed, keep count = first pushed) as the routine does it, frees aside
        icon, keep = e.arg(0) & 0xFF, e.arg(2) & 0xFF
        cur, head = e.dsptr(CUR), e.dsptr(LIST)
        self.log.append(['leave', self._rec(*cur), icon, keep])
        gl = self.glob[0] * 16 + 0x1F
        if head != (0, 0):
            if head == cur:
                nxt = self._next(cur)
                e.set_dsptr(LIST, nxt)
                e.set_dsptr(CUR, nxt)
                if keep == 0:
                    e.wb(gl, [(e.rb(gl)[0] - 1) & 0xFF])
            else:
                p = head
                while self._next(p) != cur and self._next(p) != (0, 0):
                    p = self._next(p)
                if self._next(p) != (0, 0):
                    n = self._next(cur)
                    e.wb(p[0] * 16 + p[1] + 0x1E3, struct.pack('<HH', n[1], n[0]))
                    e.set_dsptr(CUR, p)
                    if keep == 0:
                        e.wb(gl, [(e.rb(gl)[0] - 1) & 0xFF])
            if e.dsptr(CUR) == (0, 0):
                e.set_dsptr(CUR, e.dsptr(LIST))
        e.pop_ret(4)

    def _entry(self, e):
        self.offered.append(e.arg(4) & 0xFF)
        self._log(e, ['entry', e.arg(4) & 0xFF], 6)

    def _ask(self, e):
        ret = struct.unpack('<H', e.rb(e.stack(), 2))[0]
        kind = {RET_LOOT: 'loot', RET_TAKE: 'take', RET_WAIT: 'wait'}.get(ret, 'other')
        q = self.case['answers'].get(kind, [])
        if kind == 'wait':
            v = 0
        elif self.asked[kind] < len(q):
            v = q[self.asked[kind]]
        else:
            v = 5 if kind == 'loot' else 2
        self.asked[kind] = self.asked.get(kind, 0) + 1
        if kind == 'loot' and v in (1, 3, 4) and v not in self.offered:
            v = 7                                           # a menu only returns what it offers
        self.offered = []
        e.set_dsb(0xAAE6, 1 if v in KEYS else 0)            # the menu: 1 = a key came back, not an entry
        self.log.append(['ask', kind, v])
        e.pop_ret(12, v)

    def _pick(self, e):
        q = self.case['answers']['pick']
        k = self.asked['pick']
        self.asked['pick'] = k + 1
        ex, idx = q[k] if k < len(q) else (1, 0)
        pool = self._pool_items()
        if not pool:
            ex = 1
        if not ex:
            it = pool[idx % len(pool)]
            e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', it[1], it[0]))
        self.log.append(['pick', ex, -1 if ex else idx % len(pool)])
        e.pop_ret(36, ex)

    def _give(self, e):
        q = self.case['answers']['give']
        k = self.asked['give']
        self.asked['give'] = k + 1
        fail = q[k] if k < len(q) else 0
        pool = self._pool_items()
        item = (e.arg(6), e.arg(4))
        self.log.append(['give', self._rec(*e.dsptr(CUR)), pool.index(item) if item in pool else -1])
        e.wb(e.arg(2) * 16 + e.arg(0), [fail])
        e.pop_ret(8)

    def _yesno(self, e):
        q = self.case['answers']['yes']
        k = self.asked['yes']
        self.asked['yes'] = k + 1
        y = q[k] if k < len(q) else True
        self.log.append(['yesno'])
        e.pop_ret(6, self.yes if y else (self.yes ^ 0xFF))

    def _alloc_item(self, hexs):
        p = self.e.alloc(ITEM)
        self.e.wb(p[0] * 16, bytes.fromhex(hexs))
        return p

    def _link_items(self, ptrs):
        for i, p in enumerate(ptrs):
            n = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            self.e.wb(p[0] * 16 + 0x2A, struct.pack('<HH', n[1], n[0]))

    def run(self, case):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(0), self.ds0)
        self.case, self.log, self.index, self.crecs, self.items = case, [], {}, {}, {}
        self.asked = {'loot': 0, 'take': 0, 'pick': 0, 'give': 0, 'yes': 0, 'wait': 0, 'other': 0}
        self.offered = []
        self.glob = e.alloc(0x400)
        for k, v in case['globals'].items():
            e.wb(self.glob[0] * 16 + int(k), [v])
        e.set_dsptr(GLOB, self.glob)
        recs = []
        for i, r in enumerate(case['records']):
            p = e.alloc(REC)
            d = bytearray(REC)
            d[0x1ED], d[0x1EE], d[0x1EF], d[0x147], d[0xAE] = r['status'], r['inplay'], r['hostile'], r['npc'], r['class']
            d[0x11], d[0x13], d[0x15], d[0x17] = r['ab']
            struct.pack_into('<I', d, 0x172, r['xp'])
            struct.pack_into('<H', d, 0x198, r['xpv'])
            struct.pack_into('<3H', d, 0x14B, *r['money'])
            d[0x1FC] = r['hp']
            d[0x1E:0x1E + 0x8D] = bytes(r['spells'])
            if r['crec']:
                c = e.alloc(CREC)
                e.wb(c[0] * 16 + 0x12, [r['notparty']])
                struct.pack_into('<HH', d, 0x1E7, c[1], c[0])
                self.crecs[c] = i
            its = [self._alloc_item(h) for h in r['items']]
            for j, it in enumerate(its):
                self.items[it] = j
            if its:
                struct.pack_into('<HH', d, 0x1A7, its[0][1], its[0][0])
            e.wb(p[0] * 16, d)
            self._link_items(its)
            self.index[p] = i
            recs.append(p)
        for i, p in enumerate(recs):
            n = recs[i + 1] if i + 1 < len(recs) else (0, 0)
            e.wb(p[0] * 16 + 0x1E3, struct.pack('<HH', n[1], n[0]))
        e.set_dsptr(LIST, recs[0])
        e.set_dsptr(CUR, recs[case['cur']])
        pool = [self._alloc_item(h) for h in case['pool']]
        self._link_items(pool)
        e.set_dsptr(POOL, pool[0] if pool else (0, 0))
        e.set_dsptr(THROWN, pool[case['thrown']] if case['thrown'] >= 0 else (0, 0))
        for k in range(3):
            e.wb(e.ds(MONEY + 4 * k), struct.pack('<I', case['money'][k]))
        for k, a in CELLS.items():
            e.set_dsb(a, case['cells'][k])
        for k in range(6):
            e.set_dsb(0xB01E + k, 0x33)
        e.set_dsb(0x880E, case['demo'])
        e.wb(e.ds(0xC57B), struct.pack('<i', case['share_in']))
        e.set_dsb(0xAAE6, 0)
        kind = case['kind']
        where = BASE + ROUTINES[kind]
        if kind == 'bundle':
            t = pool[case['target']]
            args = (t[0], t[1])
        elif kind == 'share':
            args = (e.dseg, 0xC57B)
        elif kind in ('award', 'summary'):
            v = case['share_in'] & 0xFFFFFFFF
            args = (v >> 16, v & 0xFFFF)
        else:
            args = ()
        e.call(where, args)
        out = dict(case)
        after = []
        for p in recs:
            b = e.rb(p[0] * 16, REC)
            after.append({'status': b[0x1ED], 'inplay': b[0x1EE], 'hp': b[0x1FC],
                          'xp': struct.unpack_from('<I', b, 0x172)[0], 'ready': b[0x1EC],
                          'crec': struct.unpack_from('<I', b, 0x1E7)[0] != 0})
        out['after'] = after
        order, p = [], e.dsptr(LIST)
        while p != (0, 0) and len(order) < 20:
            order.append(self.index.get(p, -1))
            p = self._next(p)
        out['order'] = order
        out['cur_after'] = self._rec(*e.dsptr(CUR))
        items = []
        for it in self._pool_items():
            b = bytearray(e.rb(it[0] * 16, ITEM))
            b[0x2A:0x2E] = bytes(4)
            items.append(b.hex())
        out['pool_after'] = items
        out['money_after'] = [struct.unpack('<I', e.rb(e.ds(MONEY + 4 * k), 4))[0] for k in range(3)]
        out['cells_after'] = {k: e.dsb(a) for k, a in CELLS.items()}
        out['b01e_after'] = list(e.rb(e.ds(0xB01E), 6))
        out['share_after'] = struct.unpack('<i', e.rb(e.ds(0xC57B), 4))[0]
        out['globals_after'] = {str(g): e.rb(self.glob[0] * 16 + g)[0] for g in GBYTES}
        out['log'] = self.log
        return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 300
    o = AfterCombatOracle(gamedir)
    rng = random.Random(0x004F)
    res = []
    for kind in ROUTINES:
        for _ in range(n * 2 if kind == 'driver' else n):
            res.append(o.run(gen_case(rng, kind)))
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'unit': 'tpov_004f', 'texts': texts(o, gamedir),
               'cases': res}, sys.stdout, separators=(',', ':'))


def texts(o, gamedir):
    """The step's own texts, read here from the files (the host reads them through PodHostScreens.AfterCombatTextsOf):
    DS strings by their offset, the unit's CS strings by theirs (s183)."""
    ovr = open(os.path.join(gamedir, [f for f in os.listdir(gamedir) if f.upper() == 'GAME.OVR'][0]), 'rb').read()

    def cs(off):
        return ovr[BASE + off + 1:BASE + off + 1 + ovr[BASE + off]].decode('latin1')

    def ds(a):
        b = o.e.rb(o.e.ds(a), 256)
        return b[1:1 + b[0]].decode('latin1')
    return {'lootWords': ds(0x311B), 'treasureLeft': ds(0x2525), 'claimIt': ds(0x254E), 'takePrompt': cs(0x0F5F),
            'takeWords': cs(0x0F66), 'listHeading': ds(0x2AC0), 'listWord': ds(0x30C9), 'defeat': cs(0x140E),
            'pressKey': cs(0x1445)}


if __name__ == '__main__':
    main()
