#!/usr/bin/env python3
"""Pools of Darkness v1.10: the attack rows of unit tpov_00a1 and their helpers run under unicorn (por_emu.py) on
made-up creatures, for GoldBox.Core's PodAttackProgramTests (docs/re/pod-combat.md section 6).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    pod_attack_oracle.py GAMEDIR MODE [N] > MODE.json

Modes:
- direction: tpov_00ec:36c5(from, to), the direction from one creature's square to another's, with the squares
  tpov_0135:0ca2 / :0cca and the slot search :0d1a as they are (slots DS:9EF1 + 4k, pointers DS:A583 + 4k). Every
  pair of offsets -12..12 around a few origins (signed bytes). Out: the direction.
- note: tpov_00a1:182a(attacker, defender): the defender's combat record +0x0E + 1 and +0x11 = (+0x11 + the folded
  angle from its facing +8 to the attacker) mod 8, the direction as it is.
- attacks: tpov_00a1:1403(attacker, defender, from behind, var done, ammo), the attacks, with the range penalty :1c3e
  and the direction tpov_00ec:36c5 as they are; trapped and logged (answers from the case, in call order): the
  helpless test tpov_00ec:0e7a, the recalculation :0ebf, the class dispatch tpov_00e2:04dd, the backstab test :2720,
  the distance tpov_00ec:2c22, the ranged test :3280, the roll tpov_00e2:11c2, the damage :019c (DS:A7D8 from the
  case), the hit :0321 (it takes the defender or attacker out of play when the case says so), the invisibility
  tpov_00e2:1568, the sound root 05A0:0000 and the end of actions tpov_00ec:2cf6. Made-up item table rows DS:94D6.
- hit: tpov_00a1:0321(attacker, defender, manner, damage, shown, hit) with the damage tpov_00ec:2851 as it is; the
  lines, the spell loss tpov_00ec:186d, the end of actions :2cf6, the drop list tpov_00e2:15a0, the class dispatch
  :04dd (it may put the defender back in play) and the map removal tpov_0135:0f14 trapped and logged.
- terrain: tpov_00e2:0caf(end of round, save, creature), the terrain check, with the dice tpov_00e2:1374 / :13bf as
  they are (RandSeed from the case); trapped and logged: the scan tpov_0135:0d94 (the case's square), the view, the
  save :12c9 (answers in order), the effect add with message :2039 (the effect joins unless the case blocks it), the
  effect search tpov_00ec:27c1 (on the made-up effect list), the handler :00bd, the lines tpov_00ec:1b08, the spell
  loss :186d, the end of actions :2cf6, the effect add :13e5, the status :0000, the class dispatch :04dd (DS:A7D8 = 0
  when the case says so) and the damage :1d19.
- free: tpov_00a1:0979(direction, mover), the free attacks before a step, with the slot search tpov_0135:0d1a and
  FillChar as they are; trapped and logged (answers from the case): the enemy count tpov_00ec:2a6f (the case's lists
  written to DS:AE8E; the mover's square logged), the helpless test :0e7a, the effect search :27c1 (0x1B), the target
  test tpov_00a1:0fae, the weapon tests tpov_00ec:3280 / :32c3, the cone tpov_0130:0549 (answers in call order), the
  attack tpov_00a1:18b9 (the attacker's phase and attacks logged; it may take the mover out of play) and the panel
  tpov_00ec:0c95.
- guards: tpov_00a1:067f(mover), the guards after a step, with the squares tpov_0135:0ca2 / :0cca as they are;
  trapped and logged (answers from the case): the enemy count tpov_00ec:2a6f (the case's list, DS:AE8E), the helpless
  test :0e7a, the view tpov_0135:0a4d, the note tpov_00a1:182a and the attack :18b9 (it may take the mover out of play).
- flee: tpov_00a1:0daa(creature) with the dice tpov_00e2:1374 as they are; the count tpov_00ec:2a6f, the movement
  :12e6, the fastest enemy tpov_00a1:29d4 (answers from the case), the lines, the flight tpov_00e2:149c and the end of
  actions tpov_00ec:2cf6 trapped and logged.
- roll: tpov_00e2:11c2(defense, defender, attacker), the attack roll, with the dice :1374 as they are; the
  invisibility :1568 and the class dispatch :04dd trapped and logged (class 10 adds the case's delta to the roll
  DS:A7DE); the global bytes +0, +0x26, +0x2E behind DS:87F8 from the case. Out: the answer, DS:A7DE, DS:A7E9, RandSeed.
- attack: tpov_00a1:18b9(var done, ammo, from behind, defender, attacker), the attack, with the directions
  tpov_00ec:36c5 and GetMem / Move as they are; trapped and logged (answers from the case): in view tpov_0135:0805, the
  redraw :0baf (it stores the facing, as the routine does), the panel tpov_00ec:0c95, the delay, the missile
  tpov_00a1:27fa, the attacks :1403 (done and DS:AED7 from the case), the throwable test tpov_00ec:32c3, the item's
  leaving :18ef, the recalculation :0ebf and the end of actions :2cf6. A made-up treasure list DS:A7CA and last
  thrown DS:9CFA.
- turn: tpov_00a1:10d8(cleric), turn undead, with its target :1329, the dice tpov_00e2:1374 and the table DS:09FB as
  they are; trapped and logged (answers from the case): the enemy count tpov_00ec:2a6f (the case's list, DS:AE8E), the
  class levels tpov_0102:1276, the lines, the show tpov_0135:141f, the panel, the flight tpov_00e2:149c, the map
  removal tpov_0135:0f14, the team count tpov_00ec:2a17 and the end of actions :2cf6; the global byte +0x0E behind
  DS:87F8 from the case. The table's 256 bytes are in the fixture (game data, private).
Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

T00A1, T00EC, T00E2 = 0x1E642, 0x33E9E, 0x31810
DIRECTION = T00EC + 0x36C5
NOTE = T00A1 + 0x182A
REC, COMBAT = 0x1FE, 0x1E7
ATTACKS, HIT, RANGE = T00A1 + 0x1403, T00A1 + 0x0321, T00A1 + 0x1C3E
HELPLESS, RECALC, ENDACT, DISTANCE, RANGED = T00EC + 0x0E7A, T00EC + 0x0EBF, T00EC + 0x2CF6, T00EC + 0x2C22, T00EC + 0x3280
CLASS, ROLL, INVIS, DROP = T00E2 + 0x04DD, T00E2 + 0x11C2, T00E2 + 0x1568, T00E2 + 0x15A0
BACKSTAB, DAMAGE = T00A1 + 0x2720, T00A1 + 0x019C
LINE1, LINE2, NUM, PANEL, SPELL_GONE = T00EC + 0x1B08, T00EC + 0x1C22, T00EC + 0x142F, T00EC + 0x1BEF, T00EC + 0x186D
REMOVE = 0x3E4F5 + 0x0F14
ITEMROWS = 0x94D6
SEED = 0x7DD8
SLOT_PTRS, SLOTS, SLOT_COUNT = 0xA583, 0x9EF1, 0x9EF4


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
            raise RuntimeError('not PoD v1.10 (data segment %#x)' % e.dseg)
        self.ds0 = e.rb(e.ds(0), 0x10000)
        self.log = []

    def fresh(self):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(0), self.ds0)
        self.log = []

    def creatures(self, specs):
        """specs: list of dicts with x, y and optional raw record bytes / combat record bytes. Returns (rec, combat)
        pointers per creature, placed in slots 1.."""
        e = self.e
        out = []
        for i, c in enumerate(specs):
            rec, cmb = e.alloc(REC), e.alloc(0x40)
            data = bytearray(REC)
            for off, v in c.get('rec', {}).items():
                data[int(off)] = v & 0xFF
            data[COMBAT:COMBAT + 4] = ptrb(cmb)
            e.wb(rec[0] * 16, data)
            cd = bytearray(0x40)
            for off, v in c.get('combat', {}).items():
                cd[int(off)] = v & 0xFF
            e.wb(cmb[0] * 16, cd)
            e.wb(e.ds(SLOT_PTRS + 4 * (i + 1)), ptrb(rec))
            e.wb(e.ds(SLOTS + 4 * (i + 1)), [c['x'] & 0xFF, c['y'] & 0xFF, 0, 1])
            out.append((rec, cmb))
        e.set_dsb(SLOT_COUNT, len(specs))
        return out

    # ---- direction ----
    def direction(self, case):
        self.fresh()
        (a, _), (b, _) = self.creatures([{'x': case['x0'], 'y': case['y0']}, {'x': case['x1'], 'y': case['y1']}])
        ax, _ = self.e.call(DIRECTION, [a[0], a[1], b[0], b[1]])
        return dict(case, out=ax & 0xFF)

    # ---- note ----
    def note(self, case):
        self.fresh()
        e = self.e
        cr = self.creatures([{'x': case['ax'], 'y': case['ay']},
                             {'x': case['dx'], 'y': case['dy'],
                              'combat': {8: case['facing'], 0x0E: case['count'], 0x11: case['angle']}}])
        (a, _), (d, dc) = cr
        e.call(NOTE, [a[0], a[1], d[0], d[1]])
        c = e.rb(dc[0] * 16, 0x20)
        return dict(case, out={'count': c[0x0E], 'angle': c[0x11], 'facing': c[8]})


class AttackOracle(Oracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        self.recs = []
        e.trap_ovr(HELPLESS, lambda e: self._ans(e, 'helpless', 4, ['helpless', self.who(e, 0)]))
        e.trap_ovr(RECALC, lambda e: self._log(e, 4, ['recalc', self.who(e, 0)]))
        e.trap_ovr(CLASS, self._class)
        e.trap_ovr(BACKSTAB, lambda e: self._fixed(e, 'backstab', 8, ['backstab', self.who(e, 4), self.who(e, 0)]))
        e.trap_ovr(DISTANCE, lambda e: self._fixed(e, 'distance', 8, ['distance', self.who(e, 4), self.who(e, 0)]))
        e.trap_ovr(RANGED, lambda e: self._fixed(e, 'ranged', 4, ['ranged', self.who(e, 0)]))
        e.trap_ovr(ROLL, lambda e: self._ans(e, 'rolls', 10, ['roll', e.arg(0) & 0xFF]))
        e.trap_ovr(DAMAGE, self._damage)
        e.trap_ovr(HIT, self._hit)
        e.trap_ovr(INVIS, lambda e: self._log(e, 4, ['invis', self.who(e, 0)]))
        e.trap_ovr(ENDACT, lambda e: self._log(e, 4, ['end', self.who(e, 0)], 1))
        e.trap_start(0x5A0, 0, lambda e: self._log(e, 2, ['sound', 'hit' if e.arg(0) == e.dsw(0x3DF8) else
                                                         'miss' if e.arg(0) == e.dsw(0x3DFC) else e.arg(0)]))

    def who(self, e, k):
        seg = e.arg(k + 2)
        for i, (r, _) in enumerate(self.recs):
            if r[0] == seg:
                return i
        return -1

    def _log(self, e, n, entry, ax=None):
        self.log.append(entry)
        e.pop_ret(n, ax)

    def _fixed(self, e, key, n, entry):
        self.log.append(entry)
        e.pop_ret(n, self.case[key])

    def _ans(self, e, key, n, entry):
        q = self.queues[key]
        v = q.pop(0) if q else 0
        entry.append(v)
        self.log.append(entry)
        e.pop_ret(n, v)

    def _class(self, e):
        cls = e.arg(4) & 0xFF
        o, sg = struct.unpack('<HH', e.rb((e.arg(2) * 16 + e.arg(0)) & 0xFFFFF, 4))
        who = next((i for i, (r, _) in enumerate(self.recs) if r[0] == sg), -1)
        self.log.append(['class', cls, who])
        e.pop_ret(6)

    def _damage(self, e):
        q = self.queues['damages']
        v = q.pop(0) if q else 0
        self.log.append(['damage', e.arg(0) & 0xFF, v])
        e.set_dsw(0xA7D8, v)
        e.pop_ret(10)

    def _hit(self, e):
        entry = ['hit', e.arg(0) & 0xFF, e.arg(2), e.arg(4), e.arg(6) & 0xFF]
        self.log.append(entry)
        q = self.queues['downs']
        v = q.pop(0) if q else 0
        if v & 1:
            e.wb(self.recs[1][0][0] * 16 + 0x1EE, b'\0')
        if v & 2:
            e.wb(self.recs[0][0][0] * 16 + 0x1EE, b'\0')
        e.pop_ret(16)

    def attacks(self, case):
        self.fresh()
        e = self.e
        self.case = case
        self.queues = {k: list(case[k]) for k in ('helpless', 'rolls', 'damages', 'downs')}
        self.recs = self.creatures(case['creatures'])
        (a, ac), (d, dc) = self.recs
        if case['weapon'] is not None:
            it = e.alloc(0x40)
            e.wb(it[0] * 16 + 0x2E, bytes([case['weapon']]))
            e.wb(a[0] * 16 + 0x1AB, ptrb(it))
            e.wb(e.ds(ITEMROWS + 16 * case['weapon']), bytes(case['row']))
        done = e.alloc(2)
        e.wb(done[0] * 16, [0xEE])
        ammo = e.alloc(0x40) if case['ammo'] else (0, 0)
        for k in (0xA7DF, 0xA7E0, 0xAED7, 0xAED8):
            e.set_dsb(k, 0x55)
        e.set_dsw(0xA7D8, 0x5555)
        e.call(ATTACKS, [a[0], a[1], d[0], d[1], case['behind'], done[0], done[1], ammo[0], ammo[1]])
        ra, rd = e.rb(a[0] * 16, REC), e.rb(d[0] * 16, REC)
        out = {'log': self.log, 'done': e.rb(done[0] * 16)[0],
               'cells': [e.dsb(0xA7DF), e.dsb(0xA7E0), e.dsb(0xAED7), e.dsb(0xAED8), e.dsw(0xA7D8)],
               'att': list(ra[0x1F4:0x1FC]), 'att_combat': list(e.rb(ac[0] * 16, 0x16)),
               'in_play': [ra[0x1EE], rd[0x1EE]]}
        return dict(case, out=out)

    # ---- hit ----
    def hit(self, case):
        self.fresh()
        e = self.e
        self.case = case
        self.queues = {}
        self.recs = self.creatures(case['creatures'])
        (a, ac), (d, dc) = self.recs
        e.set_dsb(0x880C, 5)
        e.set_dsb(0xA7CE, 5)
        e.set_dsb(0xA7CF, 5)
        e.call(HIT, [a[0], a[1], d[0], d[1], case['manner'], case['damage'], case['shown'], case['hit']])
        rd = e.rb(d[0] * 16, REC)
        out = {'log': self.log, 'def': [rd[0x1ED], rd[0x1EE], rd[0x1FC]], 'def_combat': list(e.rb(dc[0] * 16, 0x16)),
               'teams': [e.dsb(0xA7CE), e.dsb(0xA7CF)]}
        return dict(case, out=out)


class HitOracle(AttackOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        del e.traps[e.unit_linear(HIT)[0]]
        for off, n in ((LINE1, 10), (NUM, 2), (PANEL, 0)):
            e.trap_ovr(off, Emu.ret(n))
        e.trap_ovr(LINE2, lambda e: e.pop_ret(10))
        e.trap_ovr(SPELL_GONE, lambda e: self._log(e, 6, ['spell', self.who(e, 2), e.arg(0) & 0xFF]))
        e.trap_ovr(DROP, lambda e: self._log(e, 4, ['drop', self.who(e, 0)]))
        e.trap_ovr(REMOVE, lambda e: self._log(e, 4, ['remove', self.who(e, 0)]))
        e.trap_ovr(CLASS, self._class_hit)
        for off, n in ((0x498, 18), (0xD1A, 0), (0x354, 0)):
            e.trap_start(0x47F, off, Emu.ret(n))

    def _class_hit(self, e):
        cls = e.arg(4) & 0xFF
        self.log.append(['class', cls])
        if self.case['revive']:
            e.wb(self.recs[1][0][0] * 16 + 0x1EE, b'\x01')
        e.pop_ret(6)


T0135 = 0x3E4F5
SCAN, INVIEW, VIEWDRAW = T0135 + 0x0D94, T0135 + 0x0805, T0135 + 0x0A4D
TERRAIN = T00E2 + 0x0CAF
SAVE, ADDMSG, FIND, HANDLER, ADD, STATUS, NWDAMAGE = (T00E2 + 0x12C9, T00E2 + 0x2039, T00EC + 0x27C1, T00E2 + 0x00BD,
                                                     T00E2 + 0x13E5, T00E2 + 0x0000, T00E2 + 0x1D19)


class TerrainOracle(Oracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_ovr(SCAN, self._scan)
        e.trap_ovr(INVIEW, Emu.ret(6, 1))
        e.trap_ovr(VIEWDRAW, Emu.ret(8))
        e.trap_ovr(SAVE, self._save)
        e.trap_ovr(ADDMSG, self._addmsg)
        e.trap_ovr(FIND, self._find)
        e.trap_ovr(HANDLER, lambda e: self._log(e, 12, ['handler', e.arg(10) & 0xFF, 'nil' if e.arg(2) == e.arg(4) == 0
                                                          else 'node']))
        e.trap_ovr(LINE1, lambda e: self._log(e, 12, ['line', e.arg(2) & 0xFF]))
        e.trap_ovr(SPELL_GONE, lambda e: self._log(e, 6, ['spell', e.arg(0) & 0xFF]))
        e.trap_ovr(ENDACT, lambda e: self._log(e, 4, ['end'], 1))
        e.trap_ovr(ADD, lambda e: self._log(e, 12, ['add', e.arg(6) & 0xFF, e.arg(4), e.arg(2) & 0xFF, e.arg(0) & 0xFF]))
        e.trap_ovr(STATUS, lambda e: self._log(e, 10, ['status', e.arg(4) & 0xFF]))
        e.trap_ovr(CLASS, self._class)
        e.trap_ovr(NWDAMAGE, lambda e: self._log(e, 10, ['damage', e.arg(4), e.dsb(0xA7D2)]))
        e.trap_start(0x47F, 0xD1A, Emu.ret(0))

    def _log(self, e, n, entry, ax=None):
        self.log.append(entry)
        e.pop_ret(n, ax)

    def _scan(self, e):
        e.wb((e.arg(2) * 16 + e.arg(0)) & 0xFFFFF, bytes([self.case['kind']]))
        self.log.append(['scan', e.arg(12) & 0xFF])
        e.pop_ret(18)

    def _save(self, e):
        v = self.saves.pop(0) if self.saves else 0
        self.log.append(['save', e.arg(2) & 0xFF, e.arg(0) & 0xFF, v])
        e.pop_ret(8, v)

    def _addmsg(self, e):
        idx = e.arg(14) & 0xFF
        self.log.append(['addmsg', idx, e.arg(12), e.arg(10) & 0xFF, e.arg(4) & 0xFF])
        if not self.case['block']:
            self.effects.append(idx)
        e.pop_ret(20)

    def _find(self, e):
        idx = e.arg(4) & 0xFF
        found = idx in self.effects
        node = self.node if found else (0, 0)
        e.wb((e.arg(2) * 16 + e.arg(0)) & 0xFFFFF, ptrb(node) if found else b'\0\0\0\0')
        e.pop_ret(10, 1 if found else 0)

    def _class(self, e):
        self.log.append(['class', e.arg(4) & 0xFF])
        if self.case['zero']:
            e.set_dsw(0xA7D8, 0)
        e.pop_ret(6)

    def terrain(self, case):
        self.fresh()
        e = self.e
        self.case = case
        self.saves = list(case['saves'])
        self.effects = list(case['effects'])
        self.node = e.alloc(16)
        (c, cc), = self.creatures([case['creature']])
        e.set_dsw(SEED, case['seed'] & 0xFFFF)          # PoD's RandSeed DS:7DD8
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        for k, v in ((0xA7D5, 0x55), (0xA7D2, 0x55), (0xA7DC, 0x55)):
            e.set_dsb(k, v)
        e.set_dsw(0xA7D8, 0x5555)
        e.call(TERRAIN, [c[0], c[1], case['save'], case['end']])
        out = {'log': self.log, 'cells': [e.dsb(0xA7D5), e.dsb(0xA7D2), e.dsw(0xA7D8), e.dsb(0xA7DC)],
               'seed': e.dsw(SEED) | e.dsw(SEED + 2) << 16}
        return dict(case, out=out)


def terrain_cases(n):
    r = random.Random(0x0CAF)
    out = []
    for _ in range(n):
        rec = {0x1EE: r.choice([1, 1, 1, 1, 0]), 0x13A: r.choice([0, 0, 0, 1]), 0x1A5: r.choice([0, 0, 0, 8, 0x10, 0x18]),
               0x138: r.choice([0, 3, 4, 5, 5, 6, 6, 7, 9, 0x80])}
        out.append({'creature': {'x': 3, 'y': 3, 'rec': rec, 'combat': {0: r.choice([0, 5])}},
                    'kind': r.choice([0, 0x1B, 0x1C, 0x1D, 0x1D, 0x1D, 0x17]), 'end': r.choice([0, 0, 1]), 'save': r.choice([0, 1]),
                    'saves': [r.choice([0, 1]) for _ in range(3)], 'effects': r.choice([[], [], [0x1F], [0x1E]]),
                    'block': r.choice([0, 0, 0, 1]), 'zero': r.choice([0, 0, 1]), 'seed': r.getrandbits(32)})
    return out


FREE, FLEE, CANTARGET, CONE, PANELSHOW = T00A1 + 0x0979, T00A1 + 0x0DAA, T00A1 + 0x0FAE, 0x3D945 + 0x0549, T00EC + 0x0C95
COUNT, MOVEMENT, FASTEST, FLED, LINE0 = T00EC + 0x2A6F, T00EC + 0x12E6, T00A1 + 0x29D4, T00E2 + 0x149C, T00EC + 0x1AAC
ATTACK = T00A1 + 0x18B9
GUARDS, VIEW0A4D = T00A1 + 0x067F, 0x3E4F5 + 0x0A4D


class MoveOracle(AttackOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_ovr(COUNT, self._count)
        e.trap_ovr(HELPLESS, lambda e: self._per(e, 'helpless', 4, 0))
        e.trap_ovr(FIND, self._find1b)
        e.trap_ovr(CANTARGET, lambda e: self._per(e, 'target', 10, 6))
        e.trap_ovr(RANGED, lambda e: self._per(e, 'ranged', 4, 0))
        e.trap_ovr(0x37161, lambda e: self._per(e, 'thrown', 4, 0))   # tpov_00ec:32c3
        e.trap_ovr(CONE, self._cone)
        e.trap_ovr(ATTACK, self._attack)
        e.trap_ovr(PANELSHOW, lambda e: self._log(e, 4, ['panel', self.who(e, 0)]))
        e.trap_ovr(MOVEMENT, lambda e: self._fixed(e, 'movement', 4, ['movement', self.who(e, 0)]))
        e.trap_ovr(FASTEST, lambda e: self._fixed(e, 'fastest', 4, ['fastest', self.who(e, 0)]))
        e.trap_ovr(FLED, lambda e: self._log(e, 10, ['fled', self.who(e, 6), e.arg(4) & 0xFF]))
        e.trap_ovr(LINE0, lambda e: self._log(e, 4, ['line']))
        e.trap_ovr(ENDACT, lambda e: self._log(e, 4, ['end', self.who(e, 0)], 1))

    def _per(self, e, key, n, k):
        i = self.who(e, k)
        v = self.case[key][i] if 0 <= i < len(self.case[key]) else 0
        self.log.append([key, i, v])
        e.pop_ret(n, v)

    def _find1b(self, e):
        i = self.who(e, 6)
        v = self.case['fx1b'][i] if e.arg(4) & 0xFF == 0x1B else 0
        self.log.append(['effect', i, e.arg(4) & 0xFF, v])
        e.pop_ret(10, v)

    def _count(self, e):
        k = self.counts
        self.counts += 1
        lists = self.case['lists']
        lst = lists[k] if k < len(lists) else []
        for j, i in enumerate(lst):
            e.wb(e.ds(0xAE8E + 1 + j), bytes([i + 1]))
        sq = list(e.rb(e.ds(SLOTS + 4), 2))
        self.log.append(['count', e.arg(0) & 0xFF, e.arg(2) & 0xFF, self.who(e, 4), sq[0], sq[1]])
        e.pop_ret(8, len(lst))

    def _cone(self, e):
        v = self.cones.pop(0) if self.cones else 0
        self.log.append(['cone', e.arg(0) & 0xFF, v])
        e.pop_ret(10, v)

    def _attack(self, e):
        i = self.who(e, 14)
        r = self.recs[i][0]
        cb = self.recs[i][1]
        att = list(e.rb(r[0] * 16 + 0x1F4, 2))
        self.log.append(['attack', i, self.who(e, 10), e.arg(8) & 0xFF, e.rb(cb[0] * 16 + 4)[0], att[0], att[1]])
        e.wb(cb[0] * 16 + 9, b'\x11\x22\x33\x44')    # the attack sets +9; the free attacks put it back
        if self.attacks in self.case['downs']:
            e.wb(self.recs[0][0][0] * 16 + 0x1EE, b'\0')
        self.attacks += 1
        e.pop_ret(0x12)

    def free(self, case):
        self.fresh()
        e = self.e
        self.case, self.counts, self.attacks = case, 0, 0
        self.cones = list(case['cones'])
        self.recs = self.creatures(case['creatures'])
        m = self.recs[0][0]
        e.call(FREE, [m[0], m[1], case['dir']])
        out = {'log': self.log,
               'records': [list(e.rb(r[0] * 16 + 0x1F4, 2)) + list(e.rb(cb[0] * 16, 0x16)) for r, cb in self.recs],
               'mover': list(e.rb(e.ds(SLOTS + 4), 2))}
        return dict(case, out=out)

    def guards(self, case):
        self.fresh()
        e = self.e
        self.case, self.counts, self.attacks = case, 0, 0
        e.trap_ovr(VIEW0A4D, lambda e: self._log(e, 8, ['view', e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF,
                                                        e.arg(0) & 0xFF]))
        e.trap_ovr(NOTE, lambda e: self._log(e, 8, ['note', self.who(e, 4), self.who(e, 0)]))
        self.recs = self.creatures(case['creatures'])
        m = self.recs[0][0]
        e.call(GUARDS, [m[0], m[1]])
        out = {'log': self.log,
               'records': [list(e.rb(r[0] * 16 + 0x1EE, 1)) + list(e.rb(cb[0] * 16, 0x16)) for r, cb in self.recs]}
        return dict(case, out=out)

    def flee(self, case):
        self.fresh()
        e = self.e
        self.case, self.counts = case, 0
        self.recs = self.creatures(case['creatures'])
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        m = self.recs[0][0]
        ax, _ = e.call(FLEE, [m[0], m[1]])
        out = {'log': self.log, 'ax': ax & 0xFF, 'seed': e.dsw(SEED) | e.dsw(SEED + 2) << 16}
        return dict(case, out=out)


def free_cases(n):
    r = random.Random(0x0979)
    out = []
    for _ in range(n):
        k = r.randint(2, 6)
        cr = []
        for i in range(k):
            rec = {0x1EE: 1, 0x168: r.choice([0, 1]), 0x1F4: r.choice([0, 0, 1, 2]), 0x1F5: r.choice([0, 0, 1])}
            cb = {8: r.randrange(8), 3: r.choice([0, 0, 1, 0xFF, 5]), 0x0E: r.choice([0, 1, 2]), 0x0F: r.choice([0, 0, 0, 1]),
                  4: r.choice([0, 1, 2])}
            cr.append({'x': 10 + i, 'y': 10, 'rec': rec, 'combat': cb})
        others = list(range(1, k))
        near = r.sample(others, r.randint(0, len(others)))
        after = [i for i in near if r.random() < 0.3] + [i for i in others if i not in near and r.random() < 0.2]
        out.append({'creatures': cr, 'dir': r.randrange(8), 'lists': [near, after],
                    'helpless': [r.choice([0, 0, 0, 0, 1]) for _ in range(k)],
                    'fx1b': [r.choice([0, 0, 0, 0, 1]) for _ in range(k)],
                    'target': [r.choice([1, 1, 1, 0]) for _ in range(k)],
                    'ranged': [r.choice([0, 0, 0, 1]) for _ in range(k)],
                    'thrown': [r.choice([0, 1]) for _ in range(k)],
                    'cones': [r.choice([0, 0, 1]) for _ in range(30)],
                    'downs': [r.choice([0, 1, 2, 9]) for _ in range(1)]})
    return out


def guard_cases(n):
    r = random.Random(0x067F)
    out = []
    for _ in range(n):
        k = r.randint(2, 6)
        cr = []
        for i in range(k):
            rec = {0x1EE: 1 if i == 0 else r.choice([0, 1, 1])}
            cb = {6: r.choice([0, 1, 1, 2, 0xFF]) if i else 0, 8: r.randrange(8), 4: r.choice([0, 1, 2])}
            cr.append({'x': 10 + i, 'y': 10 + r.randrange(2), 'rec': rec, 'combat': cb})
        others = list(range(1, k))
        near = r.sample(others, r.randint(0, len(others)))
        out.append({'creatures': cr, 'lists': [near], 'helpless': [r.choice([0, 0, 0, 1]) for _ in range(k)],
                    'downs': [r.choice([0, 1, 2, 9])]})
    return out


def flee_cases(n):
    r = random.Random(0x0DAA)
    out = []
    for _ in range(n):
        out.append({'creatures': [{'x': 3, 'y': 3, 'rec': {0x1EE: r.choice([1, 1, 0])}}],
                    'lists': [[0] * r.choice([0, 1, 3])], 'movement': r.choice([0, 6, 12, 13, 24, 255]),
                    'fastest': r.choice([0, 3, 6, 12, 127]), 'seed': r.getrandbits(32)})
    return out


class RollOracle(Oracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_ovr(INVIS, lambda e: (self.log.append(['invis']), e.pop_ret(4)))
        e.trap_ovr(CLASS, self._class)

    def _class(self, e):
        cls = e.arg(4) & 0xFF
        self.log.append(['class', cls])
        if cls == 10:
            e.set_dsb(0xA7DE, (e.dsb(0xA7DE) + self.case['delta']) & 0xFF)
        e.pop_ret(6)

    def roll(self, case):
        self.fresh()
        e = self.e
        self.case = case
        (a, _), (d, _) = self.creatures(case['creatures'])
        g = e.alloc(0x400)
        e.wb(g[0] * 16, bytes([case['g0']]))
        e.wb(g[0] * 16 + 0x26, bytes([case['g26']]))
        e.wb(g[0] * 16 + 0x2E, bytes([case['g2e']]))
        e.set_dsptr(0x87F8, g)
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        e.set_dsb(0xA7E9, case['high'])
        ax, _ = e.call(ROLL, [a[0], a[1], d[0], d[1], case['defense']])
        out = {'log': self.log, 'hit': ax & 0xFF, 'roll': e.dsb(0xA7DE), 'high': e.dsb(0xA7E9),
               'seed': e.dsw(SEED) | e.dsw(SEED + 2) << 16}
        return dict(case, out=out)


def roll_cases(n):
    r = random.Random(0x11C2)
    out = []
    for _ in range(n):
        out.append({'creatures': [{'x': 1, 'y': 1, 'rec': {0x1EF: r.choice([0, 1]), 0x1F1: r.choice([40, 50, 55, 60, 200])}},
                                  {'x': 2, 'y': 1, 'rec': {}}],
                    'defense': r.choice([0, 50, 60, 65, 70, 75, 80, 250]), 'g0': r.choice([0, 1, 0xFE]),
                    'g26': r.choice([0, 1, 2, 3, 4, 5]), 'g2e': r.choice([0, 2, 0xFD]), 'delta': r.choice([0, 0, 3, 0xF0]),
                    'high': r.choice([0, 1]), 'seed': r.getrandbits(32)})
    return out


ATTACKS_TRAP = ATTACKS
REDRAW, FREEITEM = T0135 + 0x0BAF, T00EC + 0x18EF
MISSILE = T00A1 + 0x27FA


class AttackWholeOracle(AttackOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_ovr(INVIEW, lambda e: self._per1(e, 'view', 6, 2))
        e.trap_ovr(REDRAW, self._redraw)
        e.trap_ovr(PANELSHOW, lambda e: self._log(e, 4, ['panel', self.who(e, 0)]))
        e.trap_ovr(MISSILE, lambda e: self._log(e, 12, ['missile', self.item(e, 0), self.who(e, 4), self.who(e, 8)]))
        e.trap_ovr(ATTACKS_TRAP, self._attacks)
        e.trap_ovr(0x37161, lambda e: self._fixed(e, 'thrown', 4, ['thrown', self.who(e, 0)]))   # tpov_00ec:32c3
        e.trap_ovr(FREEITEM, lambda e: self._log(e, 8, ['free', self.item(e, 0), self.who(e, 4)]))
        e.trap_start(0x741, 0x29C, Emu.ret(2))
        e.trap_start(0x825, 0x23F, self._getmem)

    def item(self, e, k):
        p = (e.arg(k + 2), e.arg(k))
        return self.items.index(p) if p in self.items else -1

    def _getmem(self, e):
        from unicorn.x86_const import UC_X86_REG_DX
        p = e.alloc(e.arg(0))
        self.items.append(p)
        e.uc.reg_write(UC_X86_REG_DX, p[0])
        e.pop_ret(2, p[1])

    def _per1(self, e, key, n, k):
        i = self.who(e, k)
        v = self.case[key][i] if 0 <= i < len(self.case[key]) else 0
        e.pop_ret(n, v)

    def _redraw(self, e):
        i = self.who(e, 6)
        self.log.append(['redraw', e.arg(0) & 0xFF, e.arg(2) & 0xFF, e.arg(4) & 0xFF, i])
        e.wb(self.recs[i][1][0] * 16 + 8, bytes([e.arg(4) & 0xFF]))
        e.pop_ret(10)

    def _attacks(self, e):
        self.log.append(['attacks', self.who(e, 14), self.who(e, 10), e.arg(8) & 0xFF, self.item(e, 0)])
        e.wb((e.arg(6) * 16 + e.arg(4)) & 0xFFFFF, bytes([self.case['done']]))
        e.set_dsb(0xAED7, self.case['made'])
        e.pop_ret(0x12)

    def attack(self, case):
        self.fresh()
        e = self.e
        self.case = case
        self.recs = self.creatures(case['creatures'])
        (a, ac), (d, dc) = self.recs
        self.items = []
        weapon = e.alloc(0x40)
        e.wb(weapon[0] * 16 + 0x2E, bytes([case['weapon']]))
        e.wb(a[0] * 16 + 0x1AB, ptrb(weapon))
        self.items.append(weapon)                     # item 0: the readied weapon
        ammo = (0, 0)
        if case['ammo'] is not None:
            ammo = e.alloc(0x40)
            am = bytearray(0x40)
            am[0x2E], am[0x34], am[0x39], am[0x3D] = case['ammo'][0], 1, case['ammo'][1], case['ammo'][2]
            e.wb(ammo[0] * 16, am)
        self.items.append(ammo)                       # item 1: the ammunition
        prev = None
        nodes = []
        for t in case['treasure']:
            it = e.alloc(0x40)
            e.wb(it[0] * 16 + 0x2E, bytes([t]))
            e.wb(it[0] * 16 + 0x34, b'\x01')
            nodes.append(it)
            self.items.append(it)                     # items 2..: the treasure list
            if prev:
                e.wb(prev[0] * 16 + 0x2A, ptrb(it))
            prev = it
        e.set_dsptr(0xA7CA, nodes[0] if nodes else (0, 0))
        last = case['last']
        e.set_dsptr(0x9CFA, nodes[last] if last is not None else (0, 0))
        e.set_dsb(0xAE8D, case['round'])
        e.set_dsb(0xAE8E, 0)
        e.set_dsptr(0x9CEE, (0x1234, 0x5678))
        done = e.alloc(2)
        e.wb(done[0] * 16, [0xEE])
        e.call(ATTACK, [a[0], a[1], d[0], d[1], case['behind'], ammo[0], ammo[1], done[0], done[1]])
        lst = []
        p = e.dsptr(0xA7CA)
        while p != (0, 0) and len(lst) < 10:
            idx = self.items.index(p) if p in self.items else -1      # GetMem's copies come after the treasure
            lst.append([idx, e.rb(p[0] * 16 + 0x2E)[0], e.rb(p[0] * 16 + 0x34)[0], e.rb(p[0] * 16 + 0x39)[0]])
            o, sg = struct.unpack('<HH', e.rb(p[0] * 16 + p[1] + 0x2A, 4))
            p = (sg, o)
        lt = e.dsptr(0x9CFA)
        out = {'log': self.log, 'done': e.rb(done[0] * 16)[0], 'limit': e.dsb(0xAE8E),
               'facing': [e.rb(dc[0] * 16 + 8)[0], e.rb(ac[0] * 16 + 8)[0]],
               'other': self.who_ptr(e.rb(ac[0] * 16 + 9, 4)), 'treasure': lst,
               'last': -1 if lt == (0, 0) else self.items.index(lt) if lt in self.items else -2,
               'ammo_count': e.rb(ammo[0] * 16 + 0x39)[0] if case['ammo'] is not None else None,
               'current': list(e.rb(e.ds(0x9CEE), 4)), 'display': [e.dsb(0xAEF0), e.dsb(0xAEEF)]}
        return dict(case, out=out)

    def who_ptr(self, b):
        o, sg = struct.unpack('<HH', b)
        return next((i for i, (r, _) in enumerate(self.recs) if r[0] == sg), -1)


def attack_whole_cases(n):
    r = random.Random(0x18B9)
    out = []
    for _ in range(n):
        x, y = r.randrange(3, 30), r.randrange(3, 20)
        ax, ay = x + r.choice([-3, -1, 0, 1, 2]), y + r.choice([-2, -1, 0, 1])
        if (ax, ay) == (x, y):
            ax += 1
        att = {'x': ax, 'y': ay, 'rec': {0x1F4: r.choice([0, 1, 2]), 0x1F5: r.choice([0, 0, 1])},
               'combat': {8: r.randrange(8)}}
        dfd = {'x': x, 'y': y, 'rec': {0x1EE: 1}, 'combat': {8: r.randrange(8), 0x0E: r.choice([0, 1, 1, 2, 3])}}
        k = r.choice([0, 1, 2, 3])
        out.append({'creatures': [att, dfd], 'weapon': r.choice([3, 0x1C, 0x1D, 0x20]),
                    'ammo': r.choice([None, None, [0x1E, r.choice([0, 1, 2, 3]), r.choice([0, 0x17])]]),
                    'behind': r.choice([0, 0, 1]), 'view': [r.choice([0, 1]), r.choice([0, 1])],
                    'done': r.choice([0, 1]), 'made': r.choice([0, 1, 2]), 'thrown': r.choice([0, 1, 1]),
                    'treasure': [r.choice([1, 2, 0x1E]) for _ in range(k)],
                    'last': r.choice([None] + list(range(k))), 'round': r.randrange(200)})
    return out


TURN, LEVEL = T00A1 + 0x10D8, 0x392EE


class TurnOracle(AttackOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_ovr(COUNT, self._count)
        e.trap_ovr(LEVEL, lambda e: self._level(e))
        e.trap_ovr(LINE1, lambda e: self._log(e, 12, ['line', self.who(e, 8)]))
        e.trap_ovr(LINE0, lambda e: self._log(e, 4, ['nothing']))
        e.trap_ovr(0x39419 + 0x167D, Emu.ret(0))
        e.trap_start(0x47F, 0xD1A, Emu.ret(0))
        e.trap_ovr(0x3E4F5 + 0x141F, lambda e: self._log(e, 8, ['show', self.who(e, 4)]))
        e.trap_ovr(PANELSHOW, lambda e: self._log(e, 4, ['panel', self.who(e, 0)]))
        e.trap_ovr(FLED, self._fled)
        e.trap_ovr(REMOVE, lambda e: self._log(e, 4, ['remove', self.who(e, 0)]))
        e.trap_ovr(T00EC + 0x2A17, lambda e: self._log(e, 0, ['teams']))
        e.trap_ovr(T00EC + 0x1BEF, Emu.ret(0))
        e.trap_ovr(ENDACT, lambda e: self._log(e, 4, ['end', self.who(e, 0)], 1))

    def _fled(self, e):
        i = self.who(e, 6)
        self.log.append(['fled', i, e.arg(4) & 0xFF])
        e.wb(self.recs[i][0][0] * 16 + 0x1ED, bytes([e.arg(4) & 0xFF, 0]))   # as :149c: the status, out of play
        e.pop_ret(10)

    def _level(self, e):
        cls = e.arg(0) & 0xFF
        v = self.case['levels'].get(str(cls), 0)
        self.log.append(['level', cls])
        e.pop_ret(6, v)

    def _count(self, e):
        lst = [i for i in self.case['list'] if self.e.rb(self.recs[i][0][0] * 16 + 0x1EE)[0]]
        for j, i in enumerate(lst):
            e.wb(e.ds(0xAE8E + 1 + j), bytes([i + 1]))
        self.log.append(['count', e.arg(2) & 0xFF])
        e.pop_ret(8, len(lst))

    def turn(self, case):
        self.fresh()
        e = self.e
        self.case = case
        self.recs = self.creatures(case['creatures'])
        g = e.alloc(0x400)
        e.wb(g[0] * 16 + 0x0E, bytes([case['g0e']]))
        e.set_dsptr(0x87F8, g)
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        c = self.recs[0][0]
        e.call(TURN, [c[0], c[1]])
        out = {'log': self.log, 'aedb': e.dsb(0xAEDB), 'seed': e.dsw(SEED) | e.dsw(SEED + 2) << 16,
               'creatures': [[e.rb(r[0] * 16 + 0x1ED)[0], e.rb(r[0] * 16 + 0x1EE)[0], e.rb(cb[0] * 16 + 0x10)[0]]
                             for r, cb in self.recs]}
        return dict(case, out=out)


def turn_cases(n):
    r = random.Random(0x10D8)
    out = []
    for _ in range(n):
        k = r.randint(1, 7)
        cr = [{'x': 1, 'y': 1, 'rec': {0x1EE: 1}, 'combat': {0x10: r.choice([0, 1, 2])}}]
        for i in range(k):
            cr.append({'x': 2 + i, 'y': 1, 'rec': {0x1EE: 1, 0x13A: r.choice([0, 0, 1, 2, 3, 5, 7, 9, 11, 12, 13, 14, 0x80])},
                       'combat': {0x0F: r.choice([0, 0, 0, 1])}})
        out.append({'creatures': cr, 'list': list(range(1, k + 1)),
                    'levels': {'0': r.choice([0, 1, 3, 5, 8, 9, 12, 14, 20]), '3': r.choice([0, 0, 2, 4, 9, 16])},
                    'g0e': r.choice([0, 0, 1, 3, 12]), 'seed': r.getrandbits(32)})
    return out


def direction_cases(_n):
    out = []
    for (x0, y0) in [(0, 0), (5, 7), (20, 3), (-3, 12), (30, 30), (120, -100)]:
        for dx in range(-12, 13):
            for dy in range(-12, 13):
                out.append({'x0': x0, 'y0': y0, 'x1': x0 + dx, 'y1': y0 + dy})
    return out


def note_cases(n):
    r = random.Random(0x182A)
    out = []
    for _ in range(n):
        x, y = r.randrange(0, 30), r.randrange(0, 20)
        out.append({'ax': x + r.randrange(-4, 5), 'ay': y + r.randrange(-4, 5), 'dx': x, 'dy': y,
                    'facing': r.randrange(0, 8), 'count': r.choice([0, 1, 2, 0xFF]),
                    'angle': r.choice([0, 1, 3, 5, 7, 8, 0xFE])})
    return out


def attack_cases(n):
    r = random.Random(0x1403)
    out = []
    for _ in range(n):
        x, y = r.randrange(3, 30), r.randrange(3, 20)
        att = {'x': x + r.choice([-2, -1, 0, 1, 2]), 'y': y + r.choice([-1, 0, 1, 2]), 'rec': {}, 'combat': {}}
        if (att['x'], att['y']) == (x, y):
            att['x'] += 1
        dfd = {'x': x, 'y': y, 'rec': {}, 'combat': {}}
        a, d = att['rec'], dfd['rec']
        # the attack calls the attacks only with attacks left (+0x1F4 or +0x1F5), in phase 1 or 2 (the round start's 2)
        a[0x1F4], a[0x1F5] = r.choice([0, 1, 1, 2, 3]), r.choice([0, 0, 1, 2])
        if a[0x1F4] == a[0x1F5] == 0:
            a[0x1F4] = 1
        a[0x1F6], a[0x1F7], a[0x1F8], a[0x1F9] = r.randint(1, 3), r.randint(0, 2), r.choice([4, 6, 8]), 4
        a[0x1FA], a[0x1FB] = r.choice([0, 1, 2, 0xFF]), 0
        a[0x1EE], d[0x1EE] = 1, 1
        a[0x1EF], d[0x1EF] = r.choice([0, 1]), r.choice([0, 1])
        d[0x131] = r.choice([0, 1, 1, 2, 3, 0x81, 0x80])
        d[0x1F2], d[0x1F3] = r.randrange(40, 70), r.randrange(40, 70)
        d[0x1FC] = r.choice([5, 20, 255, 251])
        att['combat'][4] = r.choice([1, 2, 2, 2]) if a[0x1F4] else 2   # phase 1 only while it has attacks
        dfd['combat'][0x0E] = r.choice([0, 1, 2, 3])
        dfd['combat'][8] = r.randrange(8)
        dfd['combat'][0x11] = r.randrange(8)
        weapon = r.choice([None, None, 3, 0x1C, 0x20])
        row = [r.randrange(256) for _ in range(16)]
        row[0x0C] = r.choice([1, 2, 7, 10, 13])
        n_calls = 8
        out.append({'creatures': [att, dfd], 'weapon': weapon, 'row': row, 'ammo': r.choice([0, 0, 1]),
                    'behind': r.choice([0, 0, 0, 1]), 'backstab': r.choice([0, 0, 0, 1]),
                    'distance': r.choice([1, 1, 2, 3, 5, 9]), 'ranged': r.choice([0, 0, 1]) if weapon else 0,
                    'helpless': [r.choice([0, 0, 0, 0, 0, 1]) for _ in range(n_calls)],
                    'rolls': [r.choice([0, 1, 1]) for _ in range(n_calls)],
                    'damages': [r.choice([0, 1, 4, 9, 300, 0xFFFE]) for _ in range(n_calls)],
                    'downs': [r.choice([0, 0, 0, 0, 1, 2]) for _ in range(n_calls)]})
    return out


def hit_cases(n):
    r = random.Random(0x0321)
    out = []
    for _ in range(n):
        d = {0x1ED: r.choice([0, 0, 0, 1, 5, 0x0A]), 0x1EE: r.choice([1, 1, 1, 0]), 0x1EF: r.choice([0, 1]),
             0x1FC: r.choice([0, 1, 5, 9, 30, 200, 255]), 0x1A5: r.choice([0, 8, 0x18])}
        if d[0x1ED] == 0x0A:
            d[0x1EE] = 0
        cb = {0: r.choice([0, 0, 3]), 1: 1, 3: 9, 0x0D: 0x44}
        dmg = r.choice([0, 1, 4, 9, 10, 20, 255, 256, 300, 600])
        out.append({'creatures': [{'x': 3, 'y': 3, 'rec': {}}, {'x': 4, 'y': 3, 'rec': d, 'combat': cb}],
                    'manner': r.choice([0, 1, 2, 3]), 'damage': dmg, 'shown': r.choice([dmg, 1, 0]),
                    'hit': r.choice([1, 1, 0]), 'revive': r.choice([0, 0, 1])})
    return out


MODES = {'direction': ('direction', direction_cases, ['tpov_00ec:36c5', 'tpov_0135:0ca2', 'tpov_0135:0cca']),
         'note': ('note', note_cases, ['tpov_00a1:182a', 'tpov_00ec:36c5']),
         'attacks': ('attacks', attack_cases, ['tpov_00a1:1403', 'tpov_00a1:1c3e', 'tpov_00ec:36c5']),
         'hit': ('hit', hit_cases, ['tpov_00a1:0321', 'tpov_00ec:2851']),
         'turn': ('turn', turn_cases, ['tpov_00a1:10d8', 'tpov_00a1:1329', 'tpov_00e2:1374']),
         'attack': ('attack', attack_whole_cases, ['tpov_00a1:18b9', 'tpov_00ec:36c5']),
         'roll': ('roll', roll_cases, ['tpov_00e2:11c2', 'tpov_00e2:1374']),
         'free': ('free', free_cases, ['tpov_00a1:0979']),
         'guards': ('guards', guard_cases, ['tpov_00a1:067f']),
         'flee': ('flee', flee_cases, ['tpov_00a1:0daa', 'tpov_00e2:1374']),
         'terrain': ('terrain', terrain_cases, ['tpov_00e2:0caf', 'tpov_00e2:1374', 'tpov_00e2:13bf'])}


def main():
    gamedir, mode = sys.argv[1], sys.argv[2]
    n = int(sys.argv[3]) if len(sys.argv) > 3 else 400
    meth, gen, routines = MODES[mode]
    o = {'attacks': AttackOracle, 'hit': HitOracle, 'terrain': TerrainOracle,
         'free': MoveOracle, 'flee': MoveOracle, 'guards': MoveOracle, 'roll': RollOracle,
         'attack': AttackWholeOracle, 'turn': TurnOracle}.get(mode, Oracle)(gamedir)
    res = [getattr(o, meth)(c) for c in gen(n)]
    doc = {'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'mode': mode, 'routines': routines, 'cases': res}
    if mode == 'turn':
        doc['table'] = o.e.rb(o.e.ds(0x09FB), 0x100).hex()   # DS:09FB, game data (private fixture)
    json.dump(doc, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
