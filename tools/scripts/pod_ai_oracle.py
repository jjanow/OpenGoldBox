#!/usr/bin/env python3
"""Pools of Darkness v1.10: the fight AI's unit tpov_0062 (docs/re/pod-combat-ai.md sections 12-20) run by the program
itself (por_emu.py, unicorn) on made-up creatures, for GoldBox.Core's PodAiProgramTests.

Usage (run with ``python3 -P -E``; unicorn comes from the user site; inputs are untrusted data):
    pod_ai_oracle.py GAMEDIR KIND OUT.json [N]

Every routine of tpov_0062 runs as it is; every call out of the unit is trapped, logged with its arguments (creatures
as their list index, items as (owner, index)) and answered from the case's script (``ans``: per call name a list of
answers taken in order, then the fixture's ``defaults``). The dice tpov_00e2:1374, the effect search tpov_00ec:27c1,
the end of actions tpov_00ec:2cf6 and the guard tpov_00ec:2d45 run as they are (RandSeed DS:7DD8 random per case; effect list +0x143: id +0, next +5). The step test tpov_0062:05e2
(pinned by pod_step_oracle.py) is trapped in the kinds that call it. Records are 510 bytes (0x1FE; the case gives the
fields read, every other byte 0), the combat record 0x16 raw bytes (far pointer +0x1E7), items 0x40 bytes in the list
+0x1A7 (next +0x2A), readied pointers +0x1AB weapon, +0x1AF off hand, +0x1D7 arrows, +0x1DB bolts; base item rows
DS:94D6 + 16 x type and spell rows DS:651A + 16 x id are made up per case; the global area [DS:87F8] (bytes 1 and 0x1A
read). Kinds:
- ready: tpov_0062:14e5 (creature, target), with its weapon worth :135f (each return logged: 'worth' item, value).
- cast: tpov_0062:04e4 (creature) with :0471 / :02e8 / :03ed (the worth round a target tpov_00a1:41ef trapped).
- morale: tpov_0062:11e7 (creature).
- keys: tpov_0062:10d1 (creature): KeyPressed root:6977 / ReadKey root:6887 trapped (the case's key, one per key check;
  0x32 / 0x2D are also the Alt-M / Alt-X scan codes the program reads after a 0), root:6a11 logged.
- finish: tpov_0062:105f (creature).
- heal: tpov_0062:024f (creature).
- step: tpov_0062:07e7 (creature), the step test :05e2 trapped.
- attack: tpov_0062:0c1a (creature), the step :07e7 and readying :14e5 as they are, :05e2 trapped.
- turn: tpov_0062:000f (creature), everything below it as it is, :05e2 trapped.
Out: the case, the log, the creatures' records and combat records after (changed bytes), the DS cells and RandSeed after.
Nothing from the game is stored: messages are logged by the name of the text's source (CS offset in tpov_0062).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

BASE = {'tpov_0062': 0x9AC5, 'tpov_00a1': 0x1E642, 'tpov_00aa': 0x23891, 'tpov_00bb': 0x29D34, 'tpov_00e2': 0x31810,
        'tpov_00ec': 0x33E9E, 'tpov_0102': 0x38078, 'tpov_0108': 0x39419, 'tpov_0130': 0x3D945, 'tpov_0135': 0x3E4F5}

REC, COMBAT, CREC, ITEM = 0x1FE, 0x1E7, 0x16, 0x40
EFFECTS, NEXT, ITEMS, ITEM_NEXT = 0x143, 0x1E3, 0x1A7, 0x2A
READIED = {'weapon': 0x1AB, 'off': 0x1AF, 'arrows': 0x1D7, 'bolts': 0x1DB}
SEED, HEAD, GLOBAL, ARENA = 0x7DD8, 0x9CF2, 0x87F8, 0xA6E0
ITEM_ROWS, SPELL_ROWS, NEAR_LIST, SLOT_PTRS = 0x94D6, 0x651A, 0xAE8E, 0xA583
# the DS cells the unit reads or writes
CELLS = {'quick': 0xAEDA, 'morale': 0xA7E1, 'hp': 0xAED9, 'c592': 0xC592, 'facing': 0xA9F5, 'last_dir': 0x7FFA,
         'blocked': 0x7FFB, 'c7ffc': 0x7FFC, 'attacking': 0xAEEE, 'aef0': 0xAEF0}
# texts by their CS offset in tpov_0062 (the source of the program's string copy)
TEXTS = {('tpov_0062', 0x0000): 'panic', ('tpov_0062', 0x10BE): 'magic_on', ('tpov_0062', 0x10C7): 'magic_off',
         ('tpov_0062', 0x11CA): 'forced', ('tpov_0062', 0x11DC): 'surrender', ('tpov_00ec', 0x2D3C): 'guard'}
STEPS = 0x08E8          # the AI's step rows (5 bytes a row), written to the fixture: program data the port needs

ROUTINES = {'ready': 0x14E5, 'cast': 0x04E4, 'morale': 0x11E7, 'keys': 0x10D1, 'finish': 0x105F, 'heal': 0x024F,
            'step': 0x07E7, 'attack': 0x0C1A, 'turn': 0x000F}
WORTH_RET = 0x14E2      # :135f's retf 6 (AL = the worth)
STEP_TEST = 0x05E2

# The answers a call gives when the case's script has none left (written into the fixture).
DEFAULTS = {'search': -1, 'level': 0, 'healt': 0, 'areaw': 0, 'castai': 0, 'fast': 0, 'move': 0,
            'near': [], 'dirto': 0, 'stept': [0, 0], 'flee': 1, 'seen': 0, 'helpless': 0, 'ranged': 0, 'thrown': 0,
            'any_enemy': 0, 'cantarget': 0, 'sight': [0, 0], 'dist': 2, 'ammo': -1, 'hit': 0,
            'gods': 0, 'xy': [0, 0]}


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else b'\0\0\0\0'


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        self.ds0 = e.rb(e.ds(0), 0x10000)
        self.texts = {}
        for (unit, off), name in TEXTS.items():
            lin = e.unit_linear(BASE[unit])[0] + off
            self.texts[e.rb(lin, 1 + e.rb(lin)[0])] = name
        t = self.trap
        t('tpov_00a1', 0x3B4F, 'search', 0xC, 'cbbbb', self._search)
        e.trap_start(0, 0x6977, self._keypressed)
        e.trap_start(0, 0x6887, self._readkey)
        e.trap_start(0, 0x6A11, self._flush)
        t('tpov_00ec', 0x1AAC, 'line', 4, 't')
        t('tpov_00a1', 0x3D7E, 'gods', 0, '', ans=True)
        t('tpov_0108', 0x167D, 'view', 0, '')
        t('tpov_00ec', 0x1BEF, 'clear', 0, '')
        t('tpov_00ec', 0x1B08, 'say', 0xC, 'ctbb')
        t('tpov_00bb', 0x121C, 'castnow', 0xA, 'bbbv')
        t('tpov_0102', 0x1276, 'level', 6, 'cb', self._level)
        t('tpov_00a1', 0x1329, 'healt', 0xC, 'cvv', self._healt)
        t('tpov_00a1', 0x10D8, 'heal', 4, 'c')
        t('tpov_00a1', 0x41EF, 'areaw', 6, 'cb', ans=True)
        t('tpov_00a1', 0x24CD, 'castai', 8, 'bbv', self._castai)
        t('tpov_00e2', 0x04DD, 'trig', 6, 'bv', self._trig)
        t('tpov_00a1', 0x29D4, 'fast', 4, 'c', ans=True)
        t('tpov_00ec', 0x12E6, 'move', 4, 'c', ans=True)
        t('tpov_00e2', 0x149C, 'surr', 0xA, 'cbt')
        t('tpov_00aa', 0x1845, 'toggle', 4, 'i')
        t('tpov_00ec', 0x0EBF, 'recalc', 4, 'c')
        t('tpov_00a1', 0x0E67, 'attleft', 4, 'c')
        t('tpov_00ec', 0x0C95, 'panel', 4, 'c')
        t('tpov_00ec', 0x2A6F, 'near', 8, 'cbb', self._near)
        t('tpov_00ec', 0x36C5, 'dirto', 8, 'cc', ans=True)
        t('tpov_00a1', 0x0DAA, 'flee', 4, 'c', ans=True)
        t('tpov_0135', 0x0805, 'seen', 6, 'cb', ans=True)
        t('tpov_0135', 0x0BAF, 'face', 0xA, 'cbbb')
        t('tpov_00a1', 0x0979, 'moved', 6, 'cb', self._moved)
        t('tpov_00a1', 0x076D, 'after', 6, 'cb')
        t('tpov_00ec', 0x0E7A, 'helpless', 4, 'c', ans=True)
        t('tpov_00e2', 0x0CAF, 'terrain', 8, 'cbb')
        t('tpov_00ec', 0x3280, 'ranged', 4, 'c', ans=True)
        t('tpov_00ec', 0x33E6, 'any_enemy', 2, 'b', ans=True)
        t('tpov_00a1', 0x0FAE, 'cantarget', 0xA, 'ccb', ans=True)
        t('tpov_0135', 0x0CA2, 'x', 4, 'c', self._x)
        t('tpov_0135', 0x0CCA, 'y', 4, 'c', self._y)
        t('tpov_0130', 0x03EC, 'sight', 0x10, 'bbvvv', self._sight)
        t('tpov_00ec', 0x32C3, 'thrown', 4, 'c', ans=True)
        t('tpov_00ec', 0x2C22, 'dist', 8, 'cc', ans=True)
        t('tpov_0135', 0x0A4D, 'scroll', 8, 'bbbb')
        t('tpov_00a1', 0x182A, 'sweep', 8, 'cc')
        t('tpov_00ec', 0x330E, 'ammo', 8, 'cv', self._ammo)
        t('tpov_00a1', 0x18B9, 'hit', 0x12, 'ccbiv', self._hit)
        e.trap_ovr(BASE['tpov_00ec'] + 0x142F, self._prompt_n)  # an observer: Str() runs as it is
        e.trap_start(0, 0x4B44, lambda em: em.pop_ret(0xC))
        e.trap_ovr(BASE['tpov_0062'] + WORTH_RET, self._worth)
        # :07e7 reads its done flag [bp-5] at the end without having set it when it skipped the step (movement / 2 or
        # initiative used up, an NPC that holds back, a magic-user): a stale stack byte (original-bugs.md "PoD AI step's
        # stale done flag"). The port reads 0 there; so does the oracle (the byte is cleared at the routine's entry).
        e.trap_ovr(BASE['tpov_0062'] + 0x07E7, lambda em: em.wb(em.stack() - 7, [0]))

    # ---- traps ----
    def trap(self, unit, off, name, nret, fmt, fn=None, ans=False):
        def handler(em):
            args = self.args(fmt) if fmt is not None else []
            if fn is not None:
                fn(em, name, nret, args)
                return
            entry = [name] + args
            self.log.append(entry)
            if ans:
                em.pop_ret(nret, self.answer(name) & 0xFFFF)
            else:
                em.pop_ret(nret)
        self.e.trap_ovr(BASE[unit] + off, handler)

    def args(self, fmt):
        """Decode the stack arguments by fmt (first parameter first): c creature, i item, b byte, t text, v var."""
        sizes = {'c': 4, 'i': 4, 'b': 2, 't': 4, 'v': 4}
        k = sum(sizes[f] for f in fmt)
        out = []
        for f in fmt:
            k -= sizes[f]
            if f == 'b':
                out.append(self.e.arg(k) & 0xFF)
            elif f == 'c':
                out.append(self.who((self.e.arg(k + 2), self.e.arg(k))))
            elif f == 'i':
                out.append(self.item_of((self.e.arg(k + 2), self.e.arg(k))))
            elif f == 't':
                lin = self.e.arg(k + 2) * 16 + self.e.arg(k)
                s = self.e.rb(lin, 1 + self.e.rb(lin)[0])
                out.append(self.texts.get(s, 'text?'))
            elif f == 'v':
                self.vars.append(self.e.arg(k + 2) * 16 + self.e.arg(k))
        return out

    def answer(self, name):
        q = self.case['ans'].get(name, [])
        i = self.at.get(name, 0)
        self.at[name] = i + 1
        return q[i] if i < len(q) else DEFAULTS[name]

    def who(self, p):
        if p == (0, 0):
            return -1
        for i, r in enumerate(self.recs):
            if r == p:
                return i
        return -2

    def item_of(self, p):
        if p == (0, 0):
            return -1
        for (o, k), q in self.items.items():
            if q == p:
                return o * 100 + k
        return -2

    def comb(self, i):
        return self.combs[i][0] * 16

    def _search(self, em, name, nret, a):
        self.log.append([name] + a)
        t = self.answer(name)
        if t >= 0:
            em.wb(self.comb(a[0]) + 9, ptrb(self.recs[t]))
        em.pop_ret(nret, 1 if t >= 0 else 0)

    def _keypressed(self, em):
        k = self.answer_key(peek=True)
        em.pop_ret(0, 1 if k else 0)

    def _readkey(self, em):
        em.pop_ret(0, self.answer_key(peek=False))

    def answer_key(self, peek):
        q = self.case['ans'].get('key', [])
        i = self.at.get('key', 0)
        return q[i] if i < len(q) else 0

    def _flush(self, em):
        self.log.append(['flush'])
        self.at['key'] = self.at.get('key', 0) + 1   # one scripted key per key check, read or not
        em.pop_ret(0)

    def _level(self, em, name, nret, a):
        self.log.append([name] + a)
        em.pop_ret(nret, self.case['levels'][a[0]][a[1]] if a[1] < len(self.case['levels'][a[0]]) else 0)

    def _healt(self, em, name, nret, a):
        self.log.append([name, a[0], em.rb(self.vars[-1])[0]])
        em.pop_ret(nret, self.answer(name))

    def _castai(self, em, name, nret, a):
        self.log.append([name] + a)
        em.wb(self.vars[-1], [self.answer(name)])
        em.pop_ret(nret)

    def _trig(self, em, name, nret, a):
        p = struct.unpack('<HH', em.rb(self.vars[-1], 4))
        who = self.who((p[1], p[0]))
        self.log.append([name, who, a[0], em.dsb(CELLS['morale'])])
        q = self.case['ans'].get('trig', [])
        i = self.at.get('trig', 0)
        self.at['trig'] = i + 1
        if i < len(q) and q[i] >= 0:
            em.set_dsb(CELLS['morale'], q[i])
        em.pop_ret(nret)

    def _near(self, em, name, nret, a):
        self.log.append([name] + a)
        lst = self.answer(name)
        for k, w in enumerate(lst):
            em.set_dsb(NEAR_LIST + 1 + k, w + 1)
        em.pop_ret(nret, len(lst))

    def _moved(self, em, name, nret, a):
        self.log.append([name] + a)
        q = self.case['ans'].get('moved', [])
        i = self.at.get('moved', 0)
        self.at['moved'] = i + 1
        if i < len(q):
            mv, inplay = q[i]
            em.wb(self.recs[a[0]][0] * 16 + 0x1EE, [inplay])
        else:   # past the script a step costs 2 (so a fleeing creature's steps come to an end)
            mv = max(0, em.rb(self.comb(a[0]) + 5)[0] - 2)
        em.wb(self.comb(a[0]) + 5, [mv])
        em.pop_ret(nret)

    def _x(self, em, name, nret, a):
        self.log.append([name] + a)
        em.pop_ret(nret, self.case['xy'][a[0]][0])

    def _y(self, em, name, nret, a):
        self.log.append([name] + a)
        em.pop_ret(nret, self.case['xy'][a[0]][1])

    def _sight(self, em, name, nret, a):
        fx, fy, rng = self.vars[-3], self.vars[-2], self.vars[-1]
        self.log.append([name] + a + [em.rb(fx)[0], em.rb(fy)[0], struct.unpack('<H', em.rb(rng, 2))[0]])
        ok, length = self.answer(name)
        em.wb(rng, struct.pack('<H', length))
        em.pop_ret(nret, ok)

    def _ammo(self, em, name, nret, a):
        self.log.append([name] + a)
        t = self.answer(name)
        if t >= 0:
            em.wb(self.vars[-1], ptrb(self.items[(a[0], t)]))
        em.pop_ret(nret, 1 if t >= 0 else 0)

    def _hit(self, em, name, nret, a):
        self.log.append([name] + a)
        em.wb(self.vars[-1], [self.answer(name)])
        em.pop_ret(nret)

    def _prompt_n(self, em):
        self.log.append(['prompt', em.arg(0) & 0xFF])

    def _stept(self, em):
        # tpov_0062:05e2 (creature, attempt, base direction, var edge), retf 0xC
        a = self.args('cbbv')
        self.log.append(['stept'] + a)
        ok, edge = self.answer('stept')
        em.wb(self.vars[-1], [edge])
        em.pop_ret(0xC, ok)

    def _worth(self, em):
        from unicorn.x86_const import UC_X86_REG_AX
        sp = em.stack()
        p = struct.unpack('<HH', em.rb(sp + 4 + 2, 4))   # the item (offset, segment) above the return and parent bp
        self.log.append(['worth', self.item_of((p[1], p[0])), em.uc.reg_read(UC_X86_REG_AX) & 0xFF])

    # ---- world ----
    def build(self, case):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(0), self.ds0)
        self.case, self.log, self.at, self.vars = case, [], {}, []
        cr = case['creatures']
        self.recs = [e.alloc(REC) for _ in cr]
        self.combs = [e.alloc(CREC) for _ in cr]
        self.items = {}
        for i, c in enumerate(cr):
            for k in range(len(c.get('items', []))):
                self.items[(i, k)] = e.alloc(ITEM)
        for i, c in enumerate(cr):
            data = bytearray(REC)
            for k, v in c['fields'].items():
                data[int(k, 16)] = v
            data[NEXT:NEXT + 4] = ptrb(self.recs[i + 1] if i + 1 < len(cr) else None)
            data[COMBAT:COMBAT + 4] = ptrb(self.combs[i])
            head = None
            for eff in reversed(c.get('effects', [])):
                node = e.alloc(9)
                e.wb(node[0] * 16, bytes([eff, 0, 0, 0, 0]) + ptrb(head))
                head = node
            data[EFFECTS:EFFECTS + 4] = ptrb(head)
            its = c.get('items', [])
            data[ITEMS:ITEMS + 4] = ptrb(self.items[(i, 0)] if its else None)
            for k, it in enumerate(its):
                b = bytearray(bytes.fromhex(it))
                b[ITEM_NEXT:ITEM_NEXT + 4] = ptrb(self.items[(i, k + 1)] if k + 1 < len(its) else None)
                e.wb(self.items[(i, k)][0] * 16, b)
            for slot, off in READIED.items():
                k = c.get('readied', {}).get(slot, -1)
                data[off:off + 4] = ptrb(self.items[(i, k)] if k >= 0 else None)
            e.wb(self.recs[i][0] * 16, data)
            comb = bytes.fromhex(c['combat'])
            t = c.get('target', -1)
            e.wb(self.combs[i][0] * 16, comb)
            e.wb(self.combs[i][0] * 16 + 9, ptrb(self.recs[t] if t >= 0 else None))
            e.wb(e.ds(SLOT_PTRS + 4 * (i + 1)), ptrb(self.recs[i]))
        e.wb(e.ds(HEAD), ptrb(self.recs[0]))
        glob = e.alloc(0x400)
        for k, v in case['global'].items():
            e.wb(glob[0] * 16 + int(k, 16), [v])
        e.set_dsptr(GLOBAL, glob)
        arena = e.alloc(0x10)
        e.wb(arena[0] * 16 + 6, [0xEE])
        e.set_dsptr(ARENA, arena)
        e.wb(e.ds(ITEM_ROWS), bytes(16 * 0x80))     # rows a case does not give are 0, as in the test's tables
        e.wb(e.ds(SPELL_ROWS), bytes(16 * 0x80))
        for t, row in case.get('item_rows', {}).items():
            e.wb(e.ds(ITEM_ROWS + 16 * int(t)), bytes.fromhex(row))
        for s, row in case.get('spell_rows', {}).items():
            e.wb(e.ds(SPELL_ROWS + 16 * int(s)), bytes.fromhex(row))
        for name, v in case['cells'].items():
            e.set_dsb(CELLS[name], v)
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)

    def run(self, kind, case):
        from unicorn.x86_const import UC_X86_REG_AX
        e = self.e
        self.build(case)
        me = self.recs[case['me']]
        args = [me[0], me[1]]
        if kind == 'ready':
            t = case['creatures'][case['me']].get('target', -1)
            tp = self.recs[t] if t >= 0 else (0, 0)
            args = [me[0], me[1], tp[0], tp[1]]
        e.call(BASE['tpov_0062'] + ROUTINES[kind], args, limit=20_000_000)
        out = dict(case)
        out['result'] = e.uc.reg_read(UC_X86_REG_AX) & 0xFF
        out['log'] = self.log
        after = []
        for i, c in enumerate(case['creatures']):
            rec = e.rb(self.recs[i][0] * 16, REC)
            comb = e.rb(self.comb(i), CREC)
            p = struct.unpack('<HH', e.rb(self.comb(i) + 9, 4))
            changed = {'%X' % k: rec[k] for k in range(REC) if k not in (NEXT, NEXT + 1, NEXT + 2, NEXT + 3)
                       and not COMBAT <= k < COMBAT + 4 and not EFFECTS <= k < EFFECTS + 4 and not ITEMS <= k < ITEMS + 4
                       and not any(o <= k < o + 4 for o in READIED.values())
                       and rec[k] != int(c['fields'].get('%X' % k, 0))}
            after.append({'fields': changed, 'combat': comb.hex(), 'target': self.who((p[1], p[0]))})
        out['after'] = after
        out['cells_after'] = {n: e.dsb(off) for n, off in CELLS.items()}
        out['arena6'] = e.rb(e.dsptr(ARENA)[0] * 16 + 6)[0]
        out['seed_after'] = e.dsw(SEED) | e.dsw(SEED + 2) << 16
        return out


# ---- cases ----
def rows_items(r, n_items):
    rows, items = {}, []
    for _ in range(n_items):
        t = r.choice([1, 2, 3, 5, 0x0C, 0x1E, 0x20, 0x31, 0x40, 0x55, r.randrange(0x7F)])
        if str(t) not in rows:
            row = bytearray(16)
            row[0] = r.choice([0, 0, 0, 1, 1, 2, 3])            # slot
            row[1] = r.choice([0, 1, 1, 2, 3])                  # hands
            row[5] = r.choice([0, 1, 2, 3])                     # rate
            row[7] = r.choice([0, 1, 2, 0x80, 0xFF, r.randrange(256)])
            row[9], row[10] = r.randrange(0, 5), r.randrange(0, 12)
            row[11] = r.choice([0, 0, 1, 2, 0xFE])
            row[12] = r.choice([0, 1, 1, 2, 5, 0xFF])          # range
            row[13] = r.choice([0, 0xFF, 0x01, 0x02, 0x10, r.randrange(256)])  # class mask
            row[14] = r.choice([0, 0, 8, 0x10, 0x14, 0x18, 0x09, 0x88, 0x0A, r.randrange(256)])  # flags
            rows[str(t)] = row.hex()
        it = bytearray(ITEM)
        it[0x2E] = t
        it[0x32] = r.choice([0, 0, 1, 2, 3, 0xFF, 0xFE, 5])
        it[0x34] = 0
        it[0x36] = r.choice([0, 0, 0, 0, 1])
        it[0x3D] = r.choice([0, 0, 0x53, 0x12, r.randrange(256)])
        it[0x3E] = r.choice([0, 0, 0x84, r.randrange(256)])
        items.append(it)
    return rows, items


def creature(r, n, i, combat=None):
    f = {'147': r.choice([0, 0x10, 0x7F, 0x80, 0x85, 0xB3, 0xFF]), '1EE': r.choice([1, 1, 1, 0]),
         '1EF': r.choice([0, 1]), '1F0': r.choice([0, 1]), '1ED': r.choice([0, 1, 9]),
         'B2': r.choice([1, 8, 40, 120, 255]), '1FC': r.choice([0, 1, 8, 30, 120, 200]), '13': r.choice([3, 5, 6, 12]),
         'AE': r.choice([0, 1, 2, 3, 5, 5]), '1DF': r.choice([0, 1, 2, 3]), '16A': r.randrange(0, 4),
         '16C': r.randrange(0, 10), '16E': r.choice([0, 1, 0xFF]), '17B': r.choice([0xFF, 0x01, 0x02, 0x10]),
         '167': r.randrange(0, 9)}
    comb = bytearray(CREC)
    comb[0] = r.choice([0, 0, 0, 3, 0x21])
    comb[1] = r.choice([0, 1, 1])
    comb[3] = r.choice([0, 1, 5, 12, 20, 0xFB])
    comb[5] = r.choice([0, 1, 2, 6, 12, 24])
    comb[8] = r.randrange(8)
    comb[0x0F] = r.choice([0, 0, 0, 1])
    comb[0x10] = r.randrange(0, 6)
    comb[0x13] = r.choice([0, 0, 1])
    comb[0x14] = r.choice([0, 1, 2, 4, 5, 6, 7])
    if combat:
        for k, v in combat.items():
            comb[k] = v
    eff = [r.choice([0x7D, 0x3C, 0x50, 0x51, 0x67, 0x29, 0x42, 0x43, 0x11, r.randrange(256)])
           for _ in range(r.choice([0, 0, 1, 2, 3]))]
    return {'fields': f, 'combat': comb.hex(), 'effects': eff, 'target': r.choice([-1] + list(range(n)))}


def base_case(r, n=None):
    n = n or r.randint(1, 5)
    cr = [creature(r, n, i) for i in range(n)]
    glob = {'1': r.choice([0, 0, 0, 1]), '1A': r.choice([0, 10, 50, 90, 100])}
    cells = {'quick': r.choice([0, 0, 1]), 'morale': r.randrange(0, 120), 'hp': r.choice([0, 5, 30, 55, 100]),
             'c592': r.choice([0, 2, 5, 9]), 'facing': r.randrange(8), 'last_dir': r.randrange(9),
             'blocked': r.choice([0, 1, 2]), 'c7ffc': 0, 'attacking': r.choice([0, 1]), 'aef0': 0}
    return {'creatures': cr, 'me': 0, 'global': glob, 'cells': cells, 'seed': r.getrandbits(32),
            'levels': [[r.choice([0, 0, 1, 3, 7]) for _ in range(8)] for _ in range(n)], 'ans': {},
            'xy': [[r.randrange(50), r.randrange(25)] for _ in range(n)]}


def add_items(r, case, who, k):
    rows, items = rows_items(r, k)
    case.setdefault('item_rows', {}).update(rows)
    c = case['creatures'][who]
    c['items'] = [it.hex() for it in items]
    rd = {}
    rows_all = case['item_rows']
    for slot in ('weapon', 'off', 'arrows', 'bolts'):
        if items and r.random() < 0.6:
            rd[slot] = r.randrange(len(items))
    for slot, k2 in rd.items():
        b = bytearray(bytes.fromhex(c['items'][k2]))
        b[0x34] = 1
        c['items'][k2] = b.hex()
    c['readied'] = rd
    if rd.get('weapon', -1) >= 0 and str(items[rd['weapon']][0x2E]) not in rows_all:
        pass


def script(r, case, names, length=6):
    for name in names:
        d = DEFAULTS[name]
        if isinstance(d, list):
            continue
        n = len(case['creatures'])
        case['ans'][name] = [r.choice([0, 1, 1, 2, 0xFF] if name != 'search' else [-1] + list(range(n)) * 2)
                             for _ in range(length)]


def ready_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        c = base_case(r)
        add_items(r, c, 0, r.choice([0, 2, 4, 6, 8, 10]))
        c['creatures'][0]['fields']['17B'] = r.choice([0xFF, 0xFF, 0x01, 0x10])
        c['creatures'][0]['fields']['1DF'] = r.choice([0, 0, 1, 2, 3, 4])
        c['ans']['near'] = [[0] if r.random() < 0.4 else []]
        out.append(c)
    return out


def add_spells(r, c, many=True):
    me = c['creatures'][0]
    spells = [r.choice([1, 2, 3, 0x0F, 0x2A, 0x40, 0x41, 0x52, 0x60, r.randrange(1, 0x80)]) for _ in range(12)]
    rows = {}
    for s in set(spells):
        row = bytearray(16)
        row[0x0B] = r.choice([0, 1, 1, 1, 2])
        row[0x0D] = r.choice([0, 1, 2, 3, 5, 7, 9])
        rows[str(s)] = row.hex()
    c.setdefault('spell_rows', {}).update(rows)
    for k in range(r.choice([0, 3, 8, 20, 60] if many else [0, 2, 6])):
        slot = r.randrange(1, 0x8D)
        me['fields']['%X' % (0x1E + slot)] = r.choice(spells + [0, 0x85, 0xFF])
    c['ans']['areaw'] = [r.choice([0, 0, 1, 0xFF, 0xF6]) for _ in range(30)]
    c['ans']['castai'] = [r.choice([0, 1])]


def cast_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        c = base_case(r)
        me = c['creatures'][0]
        me['fields']['147'] = r.choice([0x10, 0x7E, 0x7F, 0x80, 0xB3, 0xB3])
        c['global']['1'] = r.choice([0, 0, 0, 0, 1])
        c['levels'][0] = [r.choice([0, 0, 0, 1, 2, 9]) for _ in range(8)]
        comb = bytearray(bytes.fromhex(me['combat']))
        comb[1] = r.choice([0, 1, 1, 1, 1])
        comb[0x13] = r.choice([0, 0, 0, 0, 1])
        me['combat'] = comb.hex()
        add_spells(r, c)
        out.append(c)
    return out


def morale_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        c = base_case(r)
        me = c['creatures'][0]
        me['fields']['147'] = r.choice([0x10, 0x80, 0x81, 0x85, 0x9A, 0xB3, 0xFF])
        me['fields']['1FC'] = r.choice([0, 1, 5, 20, 60, 120, 255])
        comb = bytearray(bytes.fromhex(me['combat']))
        comb[0x0F] = r.choice([0, 0, 0, 0, 1])
        me['combat'] = comb.hex()
        c['ans']['trig'] = [r.choice([-1, -1, 0, 10, 50, 99, 150]) for _ in range(2)]
        c['ans']['fast'] = [r.randrange(0, 10)]
        c['ans']['move'] = [r.choice([0, 3, 6, 12, 24, 255])]
        out.append(c)
    return out


def keys_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        c = base_case(r)
        c['ans']['key'] = [r.choice([0, 0x32, 0x20, 0x2D, 0x41, 0x20])]
        c['ans']['gods'] = [r.choice([0, 1])]
        out.append(c)
    return out


def small_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        c = base_case(r)
        script(r, c, ['helpless', 'ranged', 'healt'])
        out.append(c)
    return out


def step_cases(n, seed, attack=False):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        c = base_case(r)
        me = c['creatures'][0]
        comb = bytearray(bytes.fromhex(me['combat']))
        comb[5] = r.choice([0, 1, 2, 4, 8, 12, 30])
        comb[3] = r.choice([0, 1, 5, 12, 20, 0xFB])
        comb[0x14] = r.randrange(0, 7)    # the step row: 0..6 (1..6 in play; past 6 the program reads a stale byte)
        me['combat'] = comb.hex()
        script(r, c, ['flee', 'seen', 'helpless', 'ranged', 'thrown', 'any_enemy', 'cantarget',
                      'dist', 'dirto', 'search'], 8)
        c['ans']['stept'] = [[r.choice([0, 0, 1]), r.choice([0, 0, 0, 1])] for _ in range(40)]
        c['ans']['moved'] = [[r.choice([0, 1, 3, 8]), r.choice([1, 1, 1, 0])] for _ in range(8)]
        c['ans']['key'] = [r.choice([0, 0, 0, 0, 0x20, 0x32]) for _ in range(6)]
        c['ans']['dirto'] = [r.randrange(8) for _ in range(8)]
        c['ans']['areaw'] = [r.choice([0, 1])] * 4
        c['cells']['blocked'] = r.choice([0, 0, 1, 1, 2])
        if r.random() < 0.3:
            c['cells']['last_dir'] = (c['ans']['dirto'][0] + 4 + r.randrange(-1, 2)) % 8
        if r.random() < 0.3:
            add_spells(r, c, many=False)
        if r.random() < 0.2:   # the skip path with the cast: movement 1, not fleeing, an NPC allowed to cast
            comb = bytearray(bytes.fromhex(me['combat']))
            comb[5], comb[0x13], comb[1] = 1, 0, 1
            me['combat'] = comb.hex()
            me['fields']['147'] = 0xB3
            c['global']['1'] = 0
            c['levels'][0] = [0] * 8
            add_spells(r, c)
            c['ans']['areaw'] = [1] * 4
        if r.random() < 0.15:  # a second block: the step test fails five times
            c['cells']['blocked'] = 1
            c['ans']['stept'] = [[0, 0]] * 5 + c['ans']['stept']
        if attack:
            n = len(c['creatures'])
            c['ans']['near'] = [[w for w in r.choice([[], [1], [1, 2], [0, 1, 2], [2, 1]]) if w < n] for _ in range(6)]
            c['ans']['sight'] = [[r.choice([0, 1]), r.randrange(0, 12)] for _ in range(6)]
            c['ans']['ammo'] = [r.choice([-1, 0]) for _ in range(6)]
            c['ans']['hit'] = [r.choice([0, 0, 1]) for _ in range(12)]
            c['ans']['any_enemy'] = [r.choice([0, 1])]
            if r.random() < 0.5:
                add_items(r, c, 0, r.randint(0, 4))
            if not c['creatures'][0].get('items'):
                c['ans']['ammo'] = [-1] * 6
        out.append(c)
    return out


KINDS = {'ready': ready_cases, 'cast': cast_cases, 'morale': morale_cases, 'keys': keys_cases, 'finish': small_cases,
         'heal': small_cases, 'step': step_cases, 'attack': lambda n, s: step_cases(n, s, True),
         'turn': lambda n, s: step_cases(n, s, True)}


def main():
    gamedir, kind, path = sys.argv[1], sys.argv[2], sys.argv[3]
    n = int(sys.argv[4]) if len(sys.argv) > 4 else 600
    o = Oracle(gamedir)
    if kind in ('step', 'attack', 'turn'):
        o.e.trap_ovr(BASE['tpov_0062'] + STEP_TEST, o._stept)
    seed = 17620 + list(KINDS).index(kind)
    res = [o.run(kind, c) for c in KINDS[kind](n, seed)]
    with open(path, 'w') as f:
        json.dump({'kind': kind, 'program': 'PoD v1.10 GAME.OVR', 'routine': 'tpov_0062:%04x' % ROUTINES[kind],
                   'defaults': DEFAULTS, 'steps': o.e.rb(o.e.ds(STEPS), 40).hex(), 'cases': res}, f, separators=(',', ':'))
    print('%s: %d cases' % (kind, len(res)))


if __name__ == '__main__':
    main()
