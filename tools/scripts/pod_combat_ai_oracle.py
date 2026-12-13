#!/usr/bin/env python3
"""Pools of Darkness v1.10: the fight's AI aiming, target pick and their helpers run by the program itself (por_emu.py,
unicorn) on made-up records, for GoldBox.Core's PodCombatAiProgramTests (docs/re/pod-combat-ai.md).

Usage (run with ``python3 -P -E``; unicorn comes from the user site; inputs are untrusted data):
    pod_combat_ai_oracle.py GAMEDIR KIND OUT.json [N]

Records are 510 bytes (0x1FE; the case gives the fields read, every other byte 0): effect list +0x143 (id +0, next +5), next creature +0x1E3, combat record +0x1E7
(target +9), in play +0x1EE, side +0x1EF. The creature list head DS:9CF2, the current creature DS:9CEE, the slots
DS:A583 + 4k (pointers) and DS:9EF1 + 4k (x, y, -, size; the count DS:9EF4), the area search's list DS:A6E2 + 3k
(slot first; count DS:A6E4), the spell table DS:651A + 16 x id (made up per case), RandSeed DS:7DD8.
Kinds:
- worth: tpov_00a1:3e58 (target, spell, side), the AI's worth of a creature as a spell's target (signed: -10 another
  side, 1 worth it, 0 not). The effect search tpov_00ec:27c1 runs as it is; the enemies-within-range count
  tpov_00ec:2a6f is trapped (logged, scripted answer).
- area: tpov_00a1:41ef (target, spell), the range tpov_00bb:0d5b trapped (logged, scripted): the worth of the target or, for a spell with an area, of everyone the area
  search tpov_0130:08d7 lists around it (trapped: logged, scripted list) until one is worth it.
- grid: tpov_00a1:4334 (var result, spell), the AI's aim at the best square for an area spell (table byte 6 in 8..0x0E
  here 8..0x0B): the worth :3e58 summed over a 37 x 37 grid, the sight check tpov_0130:03ec trapped (logged; open unless
  (31x + 17y + salt) mod 5 = 0), the range trapped, the 25% tie chance tpov_00ec:0000 as it is. DS:0A92..0AAA (the
  shape table DS:0A9E, read at 0A9E + 3j + r for r 0..3) is written to the output once ('shape'): program data the test needs.
- gridsight: grid with the sight walk tpov_0130:03ec as it is (logged only) on a made-up arena and terrain rows 1..15
  (pod_combat_map_oracle.py's), end to end.
- pick: tpov_00a1:1f46 (var found, ai, spell), the fight's target pick, with its aim :1e3e, the AI's :1cf8 and
  :4334 as they are; the player's Aim :3713 and the target search :3b4f trapped and answered from the case's script
  in call order (null: not done / none), the view centring tpov_0135:0429, the line tpov_00ec:1aac (logged by which
  of the two texts at CS:1F19 / CS:1F2F) and the casting level tpov_00ec:2d90 trapped. The list DS:AD3B + 4k (count
  DS:AD3A), DS:A7DC, the aimed square DS:AE5B / AE5C and the current creature's target after.
- search: tpov_00a1:3b4f (own side, new target, relaxed, range, creature) as it is, with its target test :0fae; the list
  tpov_00ec:2a6f trapped (logged with the arena's obstacle byte [DS:A6E0] + 6; the case's lists per call written to
  DS:AE8E), the effect trigger tpov_00e2:04dd trapped (logged: id, creature, current creature, its target; the
  case's 'blocks' calls set DS:A7DA = 1).
- lead: tpov_00a1:4943 at the fight start (with its nested chance :48b2): who of the party side is under the AI
  (+0x1F0); the class level tpov_0102:1276 trapped (logged; the case's paladin levels), the dice as they are.
- near: tpov_00ec:2a6f (own side, range, creature) as it is, the area search trapped (scripted list): the count,
  the list DS:A6E2 kept to one side, its slots in DS:AE8E (the lure DS:AEEA first for a carrier of 0x5B).
- small: by the case's kind, tpov_00a1:2939 (the enemy side's HP percentage DS:AED9), :29d4 (creature: the fastest
  enemy's movement / 2; the movement tpov_00ec:12e6 trapped, scripted) or :2a57 (attacker, defender: the ally check,
  the question tpov_0108:2254 trapped and answered with DS:5362 or not; DS:AE8C, global byte 0x35).
- slots: tpov_0135:04f4, the cell -> slot map DS:A0A5 (50 x 25) rebuilt from the slots with the icon cell table
  DS:3FC6 + 12 x size + 2k (dx, dy; k 0..5; dx below 0 = none; tpov_0135:0000) and the slots' screen offsets
  DS:A014 / A05C (square - the view's origin [DS:A6E0] + 2 / + 3). The table (72 bytes) is written once
  ('icon_cells'): program data the test needs. Then tpov_0135:006a alone on fresh offsets ('screen_all').
Out: the case and the program's answer and log. Nothing from the game is stored: the records and table rows are made
up and the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

BASE = {'tpov_00a1': 0x1E642, 'tpov_00ec': 0x33E9E, 'tpov_0130': 0x3D945, 'tpov_0135': 0x3E4F5}


def ovr(unit, off):
    return BASE[unit] + off


WORTH = ovr('tpov_00a1', 0x3E58)
AREA_WORTH = ovr('tpov_00a1', 0x41EF)
EFFECT_SEARCH = ovr('tpov_00ec', 0x27C1)
ENEMIES_NEAR = ovr('tpov_00ec', 0x2A6F)
AREA_SEARCH = ovr('tpov_0130', 0x08D7)
AREA_AIM = ovr('tpov_00a1', 0x4334)
SIGHT = ovr('tpov_0130', 0x03EC)
PICK = ovr('tpov_00a1', 0x1F46)
PLAYER_AIM = ovr('tpov_00a1', 0x3713)
SEARCH = ovr('tpov_00a1', 0x3B4F)
VIEW = ovr('tpov_0135', 0x0429)
MESSAGE = ovr('tpov_00ec', 0x1AAC)
CAST_LEVEL = ovr('tpov_00ec', 0x2D90)
LEAD = ovr('tpov_00a1', 0x4943)
CLASS_LEVEL = 0x392EE           # tpov_0102:1276(class, creature): the level in a class
HP_PERCENT, FASTEST, ALLY = ovr('tpov_00a1', 0x2939), ovr('tpov_00a1', 0x29D4), ovr('tpov_00a1', 0x2A57)
MOVEMENT = ovr('tpov_00ec', 0x12E6)  # (creature): its movement
ASK = 0x3B66D                   # tpov_0108:2254: the yes / no question
HP_CELL, ALLY_CELL = 0xAED9, 0xAE8C
SLOT_MAP_BUILD = ovr('tpov_0135', 0x04F4)
SCREEN_ONLY = ovr('tpov_0135', 0x006A)
ICON_CELLS, SLOT_MAP, SCREEN_X, SCREEN_Y = 0x3FC6, 0xA0A5, 0xA014, 0xA05C
TRIGGER = 0x31CED               # tpov_00e2:04dd(var creature, trigger)
ARENA, NEAR_LIST, BLOCKED, LURE = 0xA6E0, 0xAE8E, 0xA7DA, 0xAEEA
PICK_LIST, PICK_COUNT, MULTI, AIM_X, AIM_Y = 0xAD3B, 0xAD3A, 0xA7DC, 0xAE5B, 0xAE5C
GLOBAL = 0x87F8                # far pointer to the 1,024-byte global area (byte 0x21 read)
SHAPE = 0xA92                  # DS:0A92..0AAA: the area shape table DS:0A9E as 4334 reads it for r 0..3 (0A9E + 3j + r)
RANGE = 0x2AA8F                # tpov_00bb:0d5b(spell): the spell's range
REC, EFFECTS, NEXT, COMBAT, SIDE, IN_PLAY = 0x1FE, 0x143, 0x1E3, 0x1E7, 0x1EF, 0x1EE
HEAD, CURRENT, SLOT_PTRS, SLOTS, SLOT_COUNT = 0x9CF2, 0x9CEE, 0xA583, 0x9EF1, 0x9EF4
LIST, LIST_COUNT, SPELLS, SEED = 0xA6E2, 0xA6E4, 0x651A, 0x7DD8
# the spells 3e58 names (its case chain) and the effects it searches
NAMED = [1, 0x2A, 3, 0x3A, 0x47, 0x24, 0x60, 10, 0x41, 0x0F, 0x15, 0x17, 0x31, 0x25, 0x2B, 0x2F, 0x40, 0x4A, 0x73, 0x33,
         0x4C, 0x6E, 0x3D, 0x44, 0x5E, 0x78, 0x51, 0x52, 0x54, 0x5B]
EFFECT_IDS = [1, 0x31, 0x11, 0x35, 0x34, 0x21, 0x24, 0x5D, 6, 0x5C, 0x39, 0x3F, 0x5B, 0x44, 0x07, 0x20]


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
            data = f.read()
        self.e = e = Emu(exe, data)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        self.log = []
        self.case = None
        e.trap_ovr(ENEMIES_NEAR, self._enemies)
        e.trap_ovr(AREA_SEARCH, self._area)
        e.trap_ovr(RANGE, self._range)
        e.trap_ovr(SIGHT, self._sight)
        e.trap_ovr(PLAYER_AIM, self._player_aim)
        e.trap_ovr(SEARCH, self._search)
        e.trap_ovr(VIEW, self._view)
        e.trap_ovr(MESSAGE, self._message)
        e.trap_ovr(CAST_LEVEL, self._cast_level)
        lin = e.unit_linear(PICK)[0] - 0x1F46
        self.lines = {e.rb(lin + 0x1F19, 0x16): 0x1F19, e.rb(lin + 0x1F2F, 0x16): 0x1F2F}
        e.trap_start(0, 0x848F, self._getmem)   # System GetMem(size): the emulator's arena
        e.trap_start(0, 0x84A4, Emu.ret(6))     # FreeMem(p, size): nothing

    def _getmem(self, e):
        from unicorn.x86_const import UC_X86_REG_DX
        p = e.alloc(e.arg(0))
        e.wb(p[0] * 16, bytes([0x5A]) * e.arg(0))  # not zeroed, as the heap would not be
        e.uc.reg_write(UC_X86_REG_DX, p[0])
        e.pop_ret(2, p[1])

    # ---- traps ----
    def _who(self, seg, off):
        for i, p in enumerate(self.recs):
            if p == (seg, off):
                return i
        return -1

    def _enemies(self, e):
        # (creature far, side flag, range): pushed creature first; arg(0) the last pushed
        who = self._who(e.arg(6), e.arg(4))
        self.log.append(['enemies', who, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(8, self.case['enemies'][who])

    def _next(self, kind):
        q = self.case['script']
        k = self.script_at
        self.script_at += 1
        return q[k] if k < len(q) else None

    def _player_aim(self, e):
        # tpov_00a1:3713(current, range, 0, area, takes a creature, var done, var result), retf 0x14
        self.log.append(['aim', e.arg(8) & 0xFF, e.arg(10) & 0xFF, e.arg(14) & 0xFF])
        a = self._next('aim')
        res = e.arg(2) * 16 + e.arg(0)
        if a is None:
            e.wb(e.arg(6) * 16 + e.arg(4), [0])
            e.wb(res, b'\0' * 7)
        else:
            e.wb(e.arg(6) * 16 + e.arg(4), [1])
            e.wb(res, ptrb(self.recs[a[0]]) + bytes([a[1], a[2]]))
        e.pop_ret(0x14)

    def _search(self, e):
        # tpov_00a1:3b4f(creature, range, 0, 1, own side), retf 0xC: found sets the creature's target (+9)
        who = self._who(e.arg(10), e.arg(8))
        self.log.append(['search', who, e.arg(6) & 0xFF, e.arg(0) & 0xFF])
        a = self._next('search')
        if a is None:
            e.pop_ret(0xC, 0)
            return
        comb = struct.unpack('<HH', e.rb(self.recs[who][0] * 16 + COMBAT, 4))
        e.wb(comb[1] * 16 + comb[0] + 9, ptrb(self.recs[a]))
        e.pop_ret(0xC, 1)

    def _near(self, e):
        # tpov_00ec:2a6f(creature, range, own side) as the search reads it: the list DS:AE8E, the count in AL
        who = self._who(e.arg(6), e.arg(4))
        arena = e.dsptr(ARENA)
        ign = e.rb(arena[0] * 16 + arena[1] + 6)[0]
        self.log.append(['near', who, e.arg(2) & 0xFF, e.arg(0) & 0xFF, ign])
        lists = self.case['near']
        lst = lists[self.near_at] if self.near_at < len(lists) else []
        self.near_at += 1
        for k, w in enumerate(lst):
            e.set_dsb(NEAR_LIST + 1 + k, self.slot_of[w])
        e.pop_ret(8, len(lst))

    def _trigger(self, e):
        p = struct.unpack('<HH', e.rb(e.arg(2) * 16 + e.arg(0), 4))
        who = self._who(p[1], p[0])
        cur = self._who(*reversed(struct.unpack('<HH', e.rb(e.ds(CURRENT), 4))))
        comb = struct.unpack('<HH', e.rb(self.recs[who][0] * 16 + COMBAT, 4))
        t = struct.unpack('<HH', e.rb(comb[1] * 16 + comb[0] + 9, 4))
        self.log.append(['trig', e.arg(4) & 0xFF, who, cur, self._who(t[1], t[0]) if t != (0, 0) else -1])
        if self.trig_at in self.case['blocks']:
            e.set_dsb(BLOCKED, 1)
        self.trig_at += 1
        e.pop_ret(6)

    def _class_level(self, e):
        who = self._who(e.arg(4), e.arg(2))
        self.log.append(['level', who, e.arg(0) & 0xFF])
        e.pop_ret(6, self.case['paladin'][who])

    def _view(self, e):
        self.log.append(['view', e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(4)

    def _message(self, e):
        text = e.rb(e.arg(2) * 16 + e.arg(0), 0x16)
        self.log.append(['line', self.lines.get(text, 0)])
        e.pop_ret(4)

    def _cast_level(self, e):
        self.log.append(['level', e.arg(2) & 0xFF])  # (spell, 0): the spell pushed first
        e.pop_ret(4, self.case['level'])

    def _sight(self, e):
        # tpov_0130:03ec(x, y, var from x, var from y, var range): pushed x first
        x, y = e.arg(14) & 0xFF, e.arg(12) & 0xFF
        fx = e.rb(e.arg(10) * 16 + e.arg(8))[0]
        fy = e.rb(e.arg(6) * 16 + e.arg(4))[0]
        rng = struct.unpack('<H', e.rb(e.arg(2) * 16 + e.arg(0), 2))[0]
        self.log.append(['sight', x, y, fx, fy, rng])
        if self.case.get('arena') is not None:
            return  # gridsight: the program's own sight walk on the case's arena
        e.pop_ret(16, 1 if sight_open(self.case['salt'], x, y) else 0)

    def _range(self, e):
        self.log.append(['range', e.arg(0) & 0xFF])
        e.pop_ret(2, self.case['range'])

    def _area(self, e):
        # tpov_0130:08d7(y, x, radius, 0xFF, size): pushed x? logged raw, last pushed first
        args = [e.arg(k) & 0xFF for k in (0, 2, 4, 6, 8)]
        self.log.append(['area'] + args)
        lst = self.case['area_list']
        for k, who in enumerate(lst):
            e.wb(e.ds(LIST + 3 * (k + 1)), [self.slot_of[who], 0, 0])
        e.set_dsb(LIST_COUNT, len(lst))
        e.pop_ret(10)

    # ---- world ----
    def build(self, case):
        e = self.e
        e.reset_heap()
        self.case = case
        self.log = []
        self.recs = []
        cr = case['creatures']
        for c in cr:
            self.recs.append(e.alloc(REC))
        self.slot_of = {}
        for i, c in enumerate(cr):
            data = bytearray(REC)
            for k, v in c['fields'].items():
                data[int(k, 16)] = v
            data[NEXT:NEXT + 4] = ptrb(self.recs[i + 1] if i + 1 < len(cr) else None)
            comb = e.alloc(0x20)
            e.wb(comb[0] * 16 + 9, ptrb(self.recs[c['target']] if c.get('target', -1) >= 0 else None))
            data[COMBAT:COMBAT + 4] = ptrb(comb)
            head = None
            for eff in reversed(c['effects']):
                node = e.alloc(9)
                e.wb(node[0] * 16, bytes([eff, 0, 0, 0, 0]) + ptrb(head))
                head = node
            data[EFFECTS:EFFECTS + 4] = ptrb(head)
            e.wb(self.recs[i][0] * 16, data)
            slot = i + 1
            self.slot_of[i] = slot
            e.wb(e.ds(SLOT_PTRS + 4 * slot), ptrb(self.recs[i]))
            e.wb(e.ds(SLOTS + 4 * slot), [c['x'], c['y'], 0, c['size']])
        e.set_dsb(SLOT_COUNT, len(cr))
        e.wb(e.ds(HEAD), ptrb(self.recs[0]))
        e.wb(e.ds(CURRENT), ptrb(self.recs[case['current']]))
        for sp, row in case['spells'].items():
            e.wb(e.ds(SPELLS + 16 * int(sp)), bytes.fromhex(row))
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)

    def finish(self, out):
        out['log'] = self.log
        out['seed_after'] = self.e.dsw(SEED) | self.e.dsw(SEED + 2) << 16
        return out

    def run_worth(self, case):
        self.build(case)
        t = self.recs[case['who']]
        self.e.call(WORTH, [t[0], t[1], case['spell'], case['side']])
        from unicorn.x86_const import UC_X86_REG_AX
        out = dict(case)
        out['result'] = self.e.uc.reg_read(UC_X86_REG_AX) & 0xFF
        return self.finish(out)

    def run_grid(self, case, built=False):
        if not built:
            self.build(case)
        e = self.e
        g = e.alloc(0x400)
        e.wb(g[0] * 16 + 0x21, [case['g21']])
        e.set_dsptr(GLOBAL, g)
        out_p = e.alloc(8)
        e.wb(out_p[0] * 16, b'\xaa' * 6)
        e.call(AREA_AIM, [case['spell'], out_p[0], out_p[1]])
        from unicorn.x86_const import UC_X86_REG_AX
        out = dict(case)
        out['result'] = e.uc.reg_read(UC_X86_REG_AX) & 0xFF
        out['out'] = e.rb(out_p[0] * 16, 6).hex()
        return self.finish(out)

    def run_gridsight(self, case):
        # the area aim with the real sight walk tpov_0130:03ec on a made-up arena (DS:A6E0) and terrain rows (DS:3EBA)
        e = self.e
        a = case['arena']
        self.build(case)
        arena = e.alloc(7 + 50 * 25)
        cells = bytearray([a['ground']]) * (50 * 25)
        for x, y, t in a['squares']:
            cells[y * 50 + x] = t
        e.wb(arena[0] * 16 + 6, bytes([a['mode']]) + bytes(cells))
        e.set_dsptr(ARENA, arena)
        saved = e.rb(e.ds(0x3EBA), 64)
        e.wb(e.ds(0x3EBA), bytes.fromhex(a['terrain']))
        try:
            return self.run_grid(case, built=True)
        finally:
            e.wb(e.ds(0x3EBA), saved)

    def run_pick(self, case):
        self.build(case)
        self.script_at = 0
        e = self.e
        g = e.alloc(0x400)
        e.set_dsptr(GLOBAL, g)
        found = e.alloc(2)
        e.wb(e.ds(PICK_LIST), b'\xcc' * 0x120)
        e.set_dsb(PICK_COUNT, 0xCC)
        e.call(PICK, [case['spell'], case['ai'], found[0], found[1]])
        out = dict(case)
        out['found'] = e.rb(found[0] * 16)[0]
        out['count'] = e.dsb(PICK_COUNT)
        out['list'] = [self._who(*reversed(struct.unpack('<HH', e.rb(e.ds(PICK_LIST + 4 * k), 4))))
                       for k in range(min(out['count'], 20))]
        out['multi'] = e.dsb(MULTI)
        out['aim'] = [e.dsb(AIM_X), e.dsb(AIM_Y)]
        cur = self.recs[case['current']]
        comb = struct.unpack('<HH', e.rb(cur[0] * 16 + COMBAT, 4))
        t = struct.unpack('<HH', e.rb(comb[1] * 16 + comb[0] + 9, 4))
        out['target_after'] = self._who(t[1], t[0]) if t != (0, 0) else None
        return self.finish(out)

    def run_search(self, case):
        self.build(case)
        e = self.e
        self.near_at = self.trig_at = 0
        arena = e.alloc(0x10)
        e.set_dsptr(ARENA, arena)
        e.set_dsb(BLOCKED, 0x55)
        c = self.recs[case['who']]
        e.call(SEARCH, [c[0], c[1], case['range'], case['relaxed'], case['force'], case['own']])
        from unicorn.x86_const import UC_X86_REG_AX
        out = dict(case)
        out['result'] = e.uc.reg_read(UC_X86_REG_AX) & 0xFF
        comb = struct.unpack('<HH', e.rb(c[0] * 16 + COMBAT, 4))
        t = struct.unpack('<HH', e.rb(comb[1] * 16 + comb[0] + 9, 4))
        out['target_after'] = self._who(t[1], t[0]) if t != (0, 0) else None
        out['ignore_after'] = e.rb(arena[0] * 16 + arena[1] + 6)[0]
        out['blocked_after'] = e.dsb(BLOCKED)
        return self.finish(out)

    def run_lead(self, case):
        self.build(case)
        self.e.call(LEAD, [])
        out = dict(case)
        out['autocombat'] = [self.e.rb(p[0] * 16 + 0x1F0)[0] for p in self.recs]
        return self.finish(out)

    def run_near(self, case):
        self.build(case)
        e = self.e
        e.wb(e.ds(LURE), ptrb(self.recs[case['lure']] if case['lure'] >= 0 else None))
        for k in range(1, 12):
            e.set_dsb(NEAR_LIST + k, 0xEE)
        c = self.recs[case['who']]
        e.call(ENEMIES_NEAR, [c[0], c[1], case['range'], case['own']])
        from unicorn.x86_const import UC_X86_REG_AX
        out = dict(case)
        out['result'] = e.uc.reg_read(UC_X86_REG_AX) & 0xFF
        n = e.dsb(LIST_COUNT)
        slot_who = {v: k for k, v in self.slot_of.items()}
        out['list'] = [slot_who.get(e.dsb(LIST + 3 * k), -1) for k in range(1, n + 1)]
        out['near'] = [slot_who.get(e.dsb(NEAR_LIST + k), -1) for k in range(1, out['result'] + 1)]
        return self.finish(out)

    def _movement(self, e):
        who = self._who(e.arg(2), e.arg(0))
        self.log.append(['move', who])
        e.pop_ret(4, self.case['moves'][who])

    def _ask(self, e):
        self.log.append(['ask'])
        e.pop_ret(6, e.dsb(0x5362) if self.case['yes'] else (e.dsb(0x5362) ^ 0x20) or 1)

    def run_small(self, case):
        self.build(case)
        e = self.e
        g = e.alloc(0x400)
        e.set_dsptr(GLOBAL, g)
        e.set_dsb(HP_CELL, 0xCC)
        e.set_dsb(ALLY_CELL, 0xCC)
        from unicorn.x86_const import UC_X86_REG_AX
        out = dict(case)
        a, b = self.recs[case['who']], self.recs[case['other']]
        if case['kind'] == 'hp':
            e.call(HP_PERCENT, [])
        elif case['kind'] == 'fast':
            e.call(FASTEST, [a[0], a[1]])
        else:
            e.call(ALLY, [b[0], b[1], a[0], a[1]])
        out['result'] = e.uc.reg_read(UC_X86_REG_AX) & 0xFF
        out['hp_cell'] = e.dsb(HP_CELL)
        out['ally_cell'] = e.dsb(ALLY_CELL)
        out['global35'] = e.rb(g[0] * 16 + 0x35)[0]
        return self.finish(out)

    def run_slots(self, case):
        e = self.e
        e.reset_heap()
        self.case, self.log = case, []
        arena = e.alloc(0x10)
        e.wb(arena[0] * 16 + 2, [case['view'][0] & 0xFF, case['view'][1] & 0xFF])
        e.set_dsptr(ARENA, arena)
        e.wb(e.ds(SLOT_MAP), b'\x77' * 0x4E2)
        e.wb(e.ds(SCREEN_X), b'\x66' * 0x48)
        e.wb(e.ds(SCREEN_Y), b'\x66' * 0x48)
        for k, (x, y, size) in enumerate(case['slots']):
            e.wb(e.ds(SLOTS + 4 * (k + 1)), [x & 0xFF, y & 0xFF, 0, size])
        e.set_dsb(SLOT_COUNT, len(case['slots']))
        e.call(SLOT_MAP_BUILD, [])
        out = dict(case)
        m = e.rb(e.ds(SLOT_MAP), 0x4E2)
        out['cells'] = {str(i): m[i] for i in range(0x4E2) if m[i]}
        n = len(case['slots'])
        out['screen'] = [[e.dsb(SCREEN_X + k), e.dsb(SCREEN_Y + k)] for k in range(1, n + 1)]
        e.wb(e.ds(SCREEN_X), b'\x66' * 0x48)
        e.wb(e.ds(SCREEN_Y), b'\x66' * 0x48)
        e.call(SCREEN_ONLY, [])
        out['screen_all'] = [[e.dsb(SCREEN_X + k), e.dsb(SCREEN_Y + k)] for k in range(1, n + 1)]
        out['log'] = []
        out['seed_after'] = 0
        return out

    def run_area(self, case):
        self.build(case)
        t = self.recs[case['who']]
        self.e.call(AREA_WORTH, [t[0], t[1], case['spell']])
        from unicorn.x86_const import UC_X86_REG_AX
        out = dict(case)
        out['result'] = self.e.uc.reg_read(UC_X86_REG_AX) & 0xFF
        return self.finish(out)


# ---- cases ----
def record(r):
    """The record's fields the routines read (offset in hex: value); every other byte is 0."""
    d = {}
    d[SIDE] = r.choice([0, 1, 0, 1, 2])
    d[IN_PLAY] = r.choice([0, 1, 1, 1])
    d[0x1FC] = r.choice([0, 1, 5, 10, 30, 60, 200])
    d[0xB2] = r.choice([1, 5, 10, 30, 60, 200, d[0x1FC]])
    d[0xAD] = r.choice([0, 1, 3, 5, 6, 7, 0x80, 0xFF])
    d[0x138] = r.choice([0, 1, 3, 4, 5, 6, 7, 12])
    d[0x1EB] = r.choice([0, 10, 0x32, 0x33, 0x80])
    d[0x1A4] = r.randrange(256)
    d[0x1A5] = r.randrange(256)
    return {'%X' % k: v for k, v in d.items()}


def creatures(r, n):
    out = []
    used = set()
    for i in range(n):
        while True:
            x, y = r.randrange(50), r.randrange(24)
            if (x, y) not in used:
                used.add((x, y))
                break
        out.append({'fields': record(r), 'effects': r.sample(EFFECT_IDS, r.choice([0, 0, 1, 2, 3])),
                    'x': x, 'y': y, 'size': r.choice([1, 1, 2]), 'target': -1})
    return out


def spell_row(r, spell):
    row = bytearray(r.randrange(256) for _ in range(16))
    row[1] = r.choice([0, 1, 3, 4, 5, 7])
    row[4 + 6] = r.choice([0, 0] + EFFECT_IDS)
    row[6] = r.choice([0, 0, 1, 8, 9, 0x0F, 0x15, 0x82])
    row[14] = r.choice([0, 1])
    return row


def worth_cases(n, seed, area=False):
    r = random.Random(seed)
    out = []
    for i in range(n):
        k = r.randrange(2, 7)
        cr = creatures(r, k)
        spell = r.choice(NAMED + NAMED + [r.randrange(1, 0x7F)])
        case = {'creatures': cr, 'current': r.randrange(k), 'who': r.randrange(k), 'spell': spell,
                'side': None, 'spells': {str(spell): spell_row(r, spell).hex()},
                'enemies': [r.choice([0, 0, 1, 2]) for _ in range(k)], 'seed': r.getrandbits(32)}
        who_side = cr[case['who']]['fields']['%X' % SIDE]
        case['side'] = who_side if r.random() < 0.7 else r.choice([0, 1, 2])
        case['range'] = r.choice([0, 1, 2, 3, 6, 12])
        if area:
            case['area_list'] = r.sample(range(k), r.randrange(0, k + 1))
        out.append(case)
    return out


def sight_open(salt, x, y):
    """The scripted answer of the trapped sight check (the test answers the same)."""
    return (x * 31 + y * 17 + salt) % 5 != 0


def grid_cases(n, seed):
    r = random.Random(seed)
    out = []
    for i in range(n):
        k = r.randrange(1, 9)
        cr = creatures(r, k)
        # crowd them around a point so the areas overlap
        cx, cy = r.randrange(50), r.randrange(24)
        used = set()
        for c in cr:
            while True:
                x = max(0, min(49, cx + r.randrange(-6, 7)))
                y = max(0, min(23, cy + r.randrange(-6, 7)))
                if (x, y) not in used:
                    used.add((x, y))
                    break
            c['x'], c['y'] = x, y
        cur = r.randrange(k)
        spell = r.choice([0x22, 0x65, 0x5B, 0x2F, 0x73, 0x22, 0x5B] + [r.randrange(1, 0x7F) for _ in range(5)])
        row = spell_row(r, spell)
        row[6] = r.choice([8, 8, 9, 9, 10, 11])  # r 0..3: the game's rows are 9..0x0B; 12..14 read past the table
        if spell in (0x2F, 0x73) and row[6] == 8:
            row[6] = 9  # 8 would make r = -1 there (the grid read past its end); the game's rows are 0x0B
        cr[cur]['target'] = r.choice([-1] + list(range(k)))
        case = {'creatures': cr, 'current': cur, 'spell': spell, 'spells': {str(spell): row.hex()},
                'enemies': [r.choice([0, 0, 1]) for _ in range(k)], 'seed': r.getrandbits(32),
                'range': r.choice([0, 1, 2, 3, 6, 10, 12, 15]), 'g21': r.choice([0, 1]), 'salt': r.randrange(5)}
        out.append(case)
    return out


def pick_cases(n, seed):
    r = random.Random(seed)
    out = []
    for i in range(n):
        k = r.randrange(1, 7)
        cr = creatures(r, k)
        cur = r.randrange(k)
        mode = r.choice([0, 5, 5, 8, 9, 10, 11, 0x0F, 0x0F, 1, 2, 3, 4, 6, 7])
        spell = r.choice([0x4F, 0x17, 0x31, 0x5E, 0x53] + [r.randrange(1, 0x7F) for _ in range(5)])
        if mode == 5 and r.random() < 0.4:
            spell = 0x4F
        row = spell_row(r, spell)
        row[6] = mode | (r.randrange(4) << 4 if mode == 0x0F else 0)
        if spell in (0x2F, 0x73) and row[6] == 8:
            row[6] = 9
        ai = r.choice([0, 1, 1])
        cr[cur]['target'] = r.choice([-1, -1] + list(range(k)))
        script = []
        for _ in range(r.randrange(0, 9)):
            if r.random() < 0.15:
                script.append(None)
            elif ai:
                script.append(r.randrange(k))
            else:
                w = r.randrange(k)
                script.append([w, cr[w]['x'], cr[w]['y']])
        case = {'creatures': cr, 'current': cur, 'spell': spell, 'ai': ai, 'spells': {str(spell): row.hex()},
                'enemies': [r.choice([0, 0, 1]) for _ in range(k)], 'seed': r.getrandbits(32),
                'range': r.choice([0, 1, 2, 3, 6, 10]), 'salt': r.randrange(5), 'script': script,
                'area_list': r.sample(range(k), r.randrange(0, k + 1)), 'level': r.choice([0, 1, 3, 6, 10])}
        out.append(case)
    return out


def search_cases(n, seed):
    r = random.Random(seed)
    out = []
    for i in range(n):
        k = r.randrange(1, 8)
        cr = creatures(r, k)
        who = r.randrange(k)
        cr[who]['target'] = r.choice([-1, -1] + list(range(k)))
        near = []
        for _ in range(2):
            others = [j for j in range(k) if j != who]
            near.append(r.sample(others, r.randrange(0, len(others) + 1)) if others else [])
        case = {'creatures': cr, 'current': r.randrange(k), 'who': who, 'spells': {},
                'range': r.choice([1, 2, 6, 0x7F]), 'relaxed': r.choice([0, 1]), 'force': r.choice([0, 0, 1]),
                'own': r.choice([0, 0, 1]), 'near': near, 'enemies': [0] * k, 'seed': r.getrandbits(32),
                'blocks': sorted(r.sample(range(30), r.randrange(0, 12)))}
        out.append(case)
    return out


def lead_cases(n, seed):
    r = random.Random(seed)
    out = []
    for i in range(n):
        k = r.randrange(1, 9)
        cr = []
        for j in range(k):
            f = {'%X' % SIDE: r.choice([0, 0, 0, 1]), '147': r.choice([0, 0x7F, 0x80, 0xFF]),
                 '1ED': r.choice([0, 0, 0, 1, 2]), '13': r.choice([3, 4, 9, 18]), '1B': r.choice([3, 13, 14, 16, 18, 25]),
                 '1F0': r.choice([0, 1, 0x55])}
            cr.append({'fields': f, 'effects': [], 'x': j, 'y': 0, 'size': 1, 'target': -1})
        case = {'creatures': cr, 'current': 0, 'spells': {}, 'enemies': [0] * k, 'seed': r.getrandbits(32),
                'paladin': [r.choice([0, 0, 1, 2, 3, 9]) for _ in range(k)]}
        out.append(case)
    return out


def near_cases(n, seed):
    r = random.Random(seed)
    out = []
    for i in range(n):
        k = r.randrange(1, 9)
        cr = creatures(r, k)
        who = r.randrange(k)
        if r.random() < 0.4:
            cr[who]['effects'] = cr[who]['effects'] + [0x5B]
        case = {'creatures': cr, 'current': r.randrange(k), 'who': who, 'spells': {}, 'enemies': [0] * k,
                'range': r.choice([1, 2, 6, 0x7F]), 'own': r.choice([0, 0, 1]), 'seed': r.getrandbits(32),
                'area_list': r.sample(range(k), r.randrange(0, k + 1)), 'lure': r.choice([-1] + list(range(k)))}
        out.append(case)
    return out


def small_cases(n, seed):
    r = random.Random(seed)
    out = []
    for i in range(n):
        k = r.randrange(1, 8)
        cr = creatures(r, k)
        for c in cr:
            f = c['fields']
            f['1ED'] = r.choice([0, 0, 1, 9])
            f['1FC'] = r.choice([0, 3, 40, 120, 255])
            f['B2'] = r.choice([0, 3, 40, 120, 255])
            f['1F0'] = r.choice([0, 0, 1])
        case = {'creatures': cr, 'current': 0, 'spells': {}, 'enemies': [0] * k, 'seed': r.getrandbits(32),
                'kind': ['hp', 'fast', 'ally'][i % 3], 'who': r.randrange(k), 'other': r.randrange(k),
                'moves': [r.choice([0, 1, 6, 9, 12, 24, 255]) for _ in range(k)], 'yes': r.choice([0, 1])}
        out.append(case)
    return out


def slots_cases(n, seed):
    r = random.Random(seed)
    out = []
    for i in range(n):
        k = r.randrange(0, 12)
        slots = [[r.randrange(0, 48), r.randrange(0, 23), r.choice([0, 1, 1, 2, 3, 4, 5])] for _ in range(k)]
        out.append({'slots': slots, 'view': [r.randrange(-3, 40), r.randrange(-3, 20)]})
    return out


def main():
    gamedir, kind, path = sys.argv[1], sys.argv[2], sys.argv[3]
    n = int(sys.argv[4]) if len(sys.argv) > 4 else 600
    o = Oracle(gamedir)
    if kind == 'worth':
        res = [o.run_worth(c) for c in worth_cases(n, 17601)]
    elif kind in ('grid', 'gridsight'):
        if kind == 'grid':
            res = [o.run_grid(c) for c in grid_cases(n, 17603)]
        else:
            from pod_combat_map_oracle import arena as made_arena
            cases = grid_cases(n, 17623)
            r = random.Random(17624)
            for c in cases:
                c['arena'] = made_arena(r)
            res = [o.run_gridsight(c) for c in cases]
        shape = o.e.rb(o.e.ds(SHAPE), 25).hex()
        with open(path, 'w') as f:
            json.dump({'kind': kind, 'shape': shape, 'cases': res}, f)
        print('%s: %d cases' % (kind, len(res)))
        return
    elif kind == 'pick':
        res = [o.run_pick(c) for c in pick_cases(n, 17604)]
    elif kind == 'search':
        o.e.trap_ovr(ENEMIES_NEAR, o._near)
        o.e.trap_ovr(TRIGGER, o._trigger)
        o.e.traps.pop(o.e.unit_linear(SEARCH)[0], None)  # the search runs as it is here
        res = [o.run_search(c) for c in search_cases(n, 17605)]
    elif kind == 'lead':
        o.e.trap_ovr(CLASS_LEVEL, o._class_level)
        res = [o.run_lead(c) for c in lead_cases(n, 17606)]
    elif kind == 'near':
        o.e.traps.pop(o.e.unit_linear(ENEMIES_NEAR)[0], None)  # runs as it is here
        res = [o.run_near(c) for c in near_cases(n, 17607)]
    elif kind == 'small':
        o.e.trap_ovr(MOVEMENT, o._movement)
        o.e.trap_ovr(ASK, o._ask)
        res = [o.run_small(c) for c in small_cases(n, 17608)]
    elif kind == 'slots':
        res = [o.run_slots(c) for c in slots_cases(n, 17609)]
        cells = o.e.rb(o.e.ds(ICON_CELLS), 72).hex()
        with open(path, 'w') as f:
            json.dump({'kind': kind, 'icon_cells': cells, 'cases': res}, f)
        print('%s: %d cases' % (kind, len(res)))
        return
    elif kind == 'area':
        res = [o.run_area(c) for c in worth_cases(n, 17602, area=True)]
    else:
        raise SystemExit('kinds: worth, area')
    with open(path, 'w') as f:
        json.dump({'kind': kind, 'cases': res}, f)
    print('%s: %d cases' % (kind, len(res)))


if __name__ == '__main__':
    main()
