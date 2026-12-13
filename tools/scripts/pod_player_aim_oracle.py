#!/usr/bin/env python3
"""Pools of Darkness v1.10: the player's aim family of unit tpov_00a1 run by the program itself (por_emu.py, unicorn)
on made-up records, for GoldBox.Core's PodPlayerAimProgramTests (docs/re/pod-combat-ai.md section 11).

Usage (run with ``python3 -P -E``; unicorn comes from the user site; inputs are untrusted data):
    pod_player_aim_oracle.py GAMEDIR KIND OUT.json [N]

Records are 510 bytes (the case's fields, every other byte 0); the combat record (+0x1E7) holds the facing +8 and the
attacks taken +0x0E; the readied weapon +0x1AB points to an item whose type is +0x2E.
Kinds:
- backstab: tpov_00a1:2720(attacker, defender); the class level tpov_0102:1276, the distance tpov_00ec:2c22 and the
  direction tpov_00ec:36c5 trapped (logged, scripted answers); the weapon set test (CS:2700) as it is.
- aim: tpov_00a1:3713(creature, range, attack mode, squares allowed, creatures allowed, var done, var result), the
  player's Aim with its nested list :3586, step :3344, menu :2abb, walk :2de8 and attack :2ca5 as they are; the cone,
  sight walk and area search of tpov_0130, the square read tpov_0135:060f, the slots and the target test :0fae (its
  effect triggers tpov_00e2:04dd trapped, no block) and the ally check :2a57 (its question tpov_0108:2254 scripted)
  as they are. Trapped and logged: the menu (tpov_0108:00ab adds an entry, :1009 runs it: the case's keys in order,
  each a key and the extended flag DS:AAE6; past the script Escape, extended), the view tpov_0135:0429, the square
  drawing :0a4d, the panel :141f, the creature shown tpov_00ec:0c95, the cursor flight :1f07, the printed range text
  (root 047F:0354, its digits), the text clear (root 0142:0217); answered from the case: the ranged weapon :3280, the
  ammunition :330e, the throwable :32c3, the enemies near :2a6f, the distance :2c22; the attack set-up
  tpov_00a1:182a and the attack :18b9 logged (the latter's done from the case). Out: done, the result (creature,
  x, y), DS:AAE5, DS:AB0D and the log. The arena (DS:A6E0: view origin +2 / +3, squares +7) and terrain rows 1..0x1F
  are made up, bodies DS:A6DF / DS:A6A0 + 7k; the weapon range DS:94E2 + 16 x type is written per case.
- cast: tpov_00a1:24cd(spell, flag, var done), the fight's Cast, on the current creature DS:9CEE and the turn order
  DS:AEED + 4k (index DS:B011); the spell menu tpov_00aa:30f3, the messages tpov_00ec:1aac / :1b08, the cast screen
  tpov_00ec:324c with the panel and the creature shown, the cast tpov_00bb:121c, the after-cast tpov_00ec:2cf6 and
  the 1d2 tpov_00e2:1374 trapped (logged; answers from the case). Spell rows DS:651A + 16 x id (bytes 0x0B, 0x0C)
  made up. Out: done, the order, DS:B011, the caster's combat +0 and +3.
- missile: tpov_00a1:27fa(attacker, defender, item), a missile's flight: the direction tpov_00ec:36c5 (scripted), the
  pictures tpov_00ec:3e76 / :1e6d / :1cbc, the sound root 05A0:0000 and the flight :1f07 trapped (logged); the
  squares tpov_0135:0ca2 / :0cca as they are (slots DS:9EF1 + 4k).
- rays: tpov_00a1:4c33(…, var creature), the eye rays, with :4aee and :4a85 as they are and the sight walk
  tpov_0130:03ec on a made-up arena; trapped (logged, answers from the case): the target search :3b4f (the case's
  targets in order, -1 none), the distance tpov_00ec:2c22, the message :1b08, the picture :1e6d and flight :1f07,
  the save tpov_00e2:12c9, the status :0000, the dice :13bf, the damage :1d19 and the cast tpov_00bb:121c (the done
  byte logged). Out: DS:A7D2, DS:A7D5 and the creature's target after.
- altx: tpov_00a1:3d7e, Alt-X in a fight: ParamStr (root 0825:1A93) trapped to give the case's parameter (the word at
  CS:3D65 or another); the message tpov_00ec:1aac, the after-action :2cf6 and the drawing tpov_0135:0a4d logged; the
  slot search tpov_0135:0d1a as it is. Out: the answer, each creature's in play, status and slot size.
Out: the case, the program's answer and the log of trapped calls. Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

T00A1, T00EC = 0x1E642, 0x33E9E
BACKSTAB = T00A1 + 0x2720
CLASS_LEVEL = 0x392EE          # tpov_0102:1276(class, creature)
DISTANCE = T00EC + 0x2C22      # (attacker, defender)
SEARCH = T00A1 + 0x3B4F        # (creature, range, relaxed, new target, own side)
DIRECTION = T00EC + 0x36C5     # (attacker, defender)
REC, COMBAT, WEAPON = 0x1FE, 0x1E7, 0x1AB
T0108, T0130, T0135 = 0x39419, 0x3D945, 0x3E4F5
AIM = T00A1 + 0x3713
MENU_ADD, MENU_RUN, ASK = T0108 + 0x00AB, T0108 + 0x1009, T0108 + 0x2254
VIEW, DRAW, PANEL, SLOT_MAP_BUILD = T0135 + 0x0429, T0135 + 0x0A4D, T0135 + 0x141F, T0135 + 0x04F4
SHOW, SOUND, FLIGHT = T00EC + 0x0C95, T00EC + 0x1CBC, T00EC + 0x1F07
RANGED, AMMO, THROW, NEAR = T00EC + 0x3280, T00EC + 0x330E, T00EC + 0x32C3, T00EC + 0x2A6F
PREP, ATTACK = T00A1 + 0x182A, T00A1 + 0x18B9
TRIGGER = 0x31CED                # tpov_00e2:04dd
EXTENDED, STATE, AB0D, BODIES, BODY_COUNT = 0xAAE6, 0xAAE5, 0xAB0D, 0xA6A0, 0xA6DF
ARENA, TERRAIN, ITEMS, GLOBAL = 0xA6E0, 0x3EBA, 0x94E2, 0x87F8
SLOT_PTRS, SLOTS, SLOT_COUNT, HEAD = 0xA583, 0x9EF1, 0x9EF4, 0x9CF2
NEXT, SIDE, IN_PLAY, AUTO = 0x1E3, 0x1EF, 0x1EE, 0x1F0
W, H = 50, 25
CAST = T00A1 + 0x24CD
T00AA, T00BB, T00E2 = 0x23891, 0x29D34, 0x31810
SPELL_MENU, CAST_NOW, D2 = T00AA + 0x30F3, T00BB + 0x121C, T00E2 + 0x1374
MSG1, MSG2, SCREEN, AFTER = T00EC + 0x1AAC, T00EC + 0x1B08, T00EC + 0x324C, T00EC + 0x2CF6
ORDER, ORDER_AT, CURRENT, SPELLS = 0xAEED, 0xB011, 0x9CEE, 0x651A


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
        e.trap_ovr(CLASS_LEVEL, self._level)
        e.trap_ovr(DISTANCE, self._distance)
        e.trap_ovr(DIRECTION, self._direction)

    def _who(self, seg, off):
        for i, p in enumerate(self.recs):
            if p == (seg, off):
                return i
        return -1

    def _level(self, e):
        who = self._who(e.arg(4), e.arg(2))
        self.log.append(['level', who, e.arg(0) & 0xFF])
        e.pop_ret(6, self.case['level'])

    def _distance(self, e):
        self.log.append(['distance', self._who(e.arg(6), e.arg(4)), self._who(e.arg(2), e.arg(0))])
        e.pop_ret(8, self.case['distance'])

    def _direction(self, e):
        self.log.append(['direction', self._who(e.arg(6), e.arg(4)), self._who(e.arg(2), e.arg(0))])
        e.pop_ret(8, self.case['direction'])

    def aim_traps(self):
        e = self.e
        from por_emu import Emu as E
        e.trap_ovr(MENU_ADD, lambda m: (self.entries.append(m.arg(4) & 0xFF), m.pop_ret(6)))
        e.trap_ovr(MENU_RUN, self._menu)
        e.trap_ovr(ASK, self._ask)
        e.trap_ovr(VIEW, lambda m: (self.log.append(['view', m.arg(2) & 0xFF, m.arg(0) & 0xFF]), m.pop_ret(4)))
        e.trap_ovr(DRAW, lambda m: (self.log.append(['draw', m.arg(6) & 0xFF, m.arg(4) & 0xFF, m.arg(2) & 0xFF,
                                                     m.arg(0) & 0xFF]), m.pop_ret(8)))
        e.trap_ovr(PANEL, lambda m: (self.log.append(['panel', self._who(m.arg(6), m.arg(4)), m.arg(2) & 0xFF,
                                                      m.arg(0) & 0xFF]), m.pop_ret(8)))
        e.trap_ovr(SHOW, lambda m: (self.log.append(['show', self._who(m.arg(2), m.arg(0)), m.dsb(0xAEEF)]),
                                    m.pop_ret(4)))
        e.trap_ovr(SOUND, lambda m: m.pop_ret(8))
        e.trap_ovr(FLIGHT, lambda m: (self.log.append(['flight'] + [m.arg(k) & 0xFF for k in (10, 8, 6, 4, 2, 0)]),
                                      m.pop_ret(12)))
        e.trap_ovr(RANGED, lambda m: self._answer(m, 'ranged', 4))
        e.trap_ovr(THROW, lambda m: self._answer(m, 'throw', 4))
        e.trap_ovr(AMMO, self._ammo)
        e.trap_ovr(NEAR, self._near)
        e.trap_ovr(DISTANCE, lambda m: (self.log.append(['dist', self._who(m.arg(6), m.arg(4)),
                                                         self._who(m.arg(2), m.arg(0))]),
                                        m.pop_ret(8, self.case['dist'])))
        e.trap_ovr(PREP, lambda m: (self.log.append(['prep', self._who(m.arg(6), m.arg(4)),
                                                     self._who(m.arg(2), m.arg(0))]), m.pop_ret(8)))
        e.trap_ovr(ATTACK, self._attack)
        e.trap_ovr(TRIGGER, lambda m: m.pop_ret(6))
        e.trap_start(0x142, 0x217, lambda m: (self.log.append(['clear'] + [m.arg(k) & 0xFF for k in (6, 4, 2, 0)]),
                                              m.pop_ret(8)))
        e.trap_start(0x47F, 0x354, self._print)
        e.trap_start(0x670, 0x311, E.ret(0))
        e.trap_ovr(T00A1 + 0x2CA5, self._spy_attack)  # a spy: the attack :2ca5 runs on

    def _spy_attack(self, m):
        if m.arg(10) == 0 and m.arg(12) == 0:
            self.flags.add('nil_attack')

    def _answer(self, m, what, n):
        who = self._who(m.arg(2), m.arg(0))
        self.log.append([what, who])
        m.pop_ret(n, self.case[what])

    def _ammo(self, m):
        who = self._who(m.arg(6), m.arg(4))
        self.log.append(['ammo', who])
        has, item = self.case['ammo']
        if has:
            m.wb(m.arg(2) * 16 + m.arg(0), struct.pack('<HH', 0x10 * item, 0x0123))
        m.pop_ret(8, 1 if has else 0)

    def _near(self, m):
        self.log.append(['near', self._who(m.arg(6), m.arg(4)), m.arg(2) & 0xFF, m.arg(0) & 0xFF])
        m.pop_ret(8, self.case['near'])

    def _attack(self, m):
        # 18b9(creature, cand, 0, ammo, var done)
        ammo = struct.unpack('<HH', bytes([m.arg(4) & 0xFF, m.arg(4) >> 8, m.arg(6) & 0xFF, m.arg(6) >> 8]))
        item = ammo[0] // 0x10 if ammo[1] == 0x0123 else 0
        done_at = m.arg(2) * 16 + m.arg(0)
        self.log.append(['attack', self._who(m.arg(16), m.arg(14)), self._who(m.arg(12), m.arg(10)), m.arg(8) & 0xFF,
                         item, m.rb(done_at)[0]])
        m.wb(done_at, [self.case['attack_done']])
        m.pop_ret(0x12)

    def _ask(self, m):
        self.log.append(['ask'])
        m.pop_ret(6, m.dsb(0x5362) if self.case['yes'] else (m.dsb(0x5362) ^ 0x20) or 1)

    def _print(self, m):
        p = m.rb(m.arg(2) * 16 + m.arg(0), 256)
        txt = bytes(p[1:1 + p[0]])
        self.log.append(['print', int(b''.join(bytes([c]) for c in txt if 0x30 <= c <= 0x39) or b'-1')])
        m.pop_ret(12)

    def _menu(self, m):
        if len(self.entries) >= 5 and 3 in self.entries and self.case['attack'] and (not self.log or self.log[-1][0] != 'show'):
            self.flags.add('nil_offered')
        keys = self.case['keys']
        k = keys[self.key_at] if self.key_at < len(keys) else [0x1B, 1]
        self.key_at += 1
        self.log.append(['menu'] + self.entries + ['key', k[0], k[1]])
        self.entries = []
        m.set_dsb(EXTENDED, k[1])
        m.pop_ret(12, k[0])

    def build(self, case):
        e = self.e
        e.reset_heap()
        self.case, self.log, self.recs = case, [], []
        for c in case['creatures']:
            self.recs.append(e.alloc(REC))
        for i, c in enumerate(case['creatures']):
            data = bytearray(REC)
            for k, v in c['fields'].items():
                data[int(k, 16)] = v
            comb = e.alloc(0x20)
            e.wb(comb[0] * 16, bytes(c['combat']))
            data[COMBAT:COMBAT + 4] = ptrb(comb)
            if c.get('weapon') is not None:
                item = e.alloc(0x40)
                e.wb(item[0] * 16 + 0x2E, [c['weapon']])
                data[WEAPON:WEAPON + 4] = ptrb(item)
            e.wb(self.recs[i][0] * 16, data)

    def run_aim(self, case):
        e = self.e
        e.reset_heap()
        self.case, self.log, self.recs, self.entries, self.key_at, self.flags = case, [], [], [], 0, set()
        cr = case['creatures']
        for _ in cr:
            self.recs.append(e.alloc(REC))
        for i, c in enumerate(cr):
            data = bytearray(REC)
            for k, v in c['fields'].items():
                data[int(k, 16)] = v
            data[NEXT:NEXT + 4] = ptrb(self.recs[i + 1] if i + 1 < len(cr) else None)
            comb = e.alloc(0x20)
            if c.get('target', -1) >= 0:
                e.wb(comb[0] * 16 + 9, ptrb(self.recs[c['target']]))
            data[COMBAT:COMBAT + 4] = ptrb(comb)
            if c.get('weapon') is not None:
                item = e.alloc(0x40)
                e.wb(item[0] * 16 + 0x2E, [c['weapon']])
                data[WEAPON:WEAPON + 4] = ptrb(item)
            e.wb(self.recs[i][0] * 16, data)
            e.wb(e.ds(SLOT_PTRS + 4 * (i + 1)), ptrb(self.recs[i]))
            e.wb(e.ds(SLOTS + 4 * (i + 1)), [c['x'] & 0xFF, c['y'] & 0xFF, 0, c['size']])
        e.set_dsb(SLOT_COUNT, len(cr))
        e.wb(e.ds(HEAD), ptrb(self.recs[0]))
        a = case['arena']
        arena = e.alloc(7 + W * H)
        cells = bytearray([a['ground']]) * (W * H)
        for x, y, t in a['squares']:
            cells[y * W + x] = t
        e.wb(arena[0] * 16, bytes([0, 0, a['view'][0] & 0xFF, a['view'][1] & 0xFF, 0, 0, 0]) + bytes(cells))
        e.set_dsptr(ARENA, arena)
        e.wb(e.ds(TERRAIN), bytes.fromhex(a['terrain']))
        for k, (who, x, y) in enumerate(case['bodies']):
            e.wb(e.ds(BODIES + 7 * (k + 1)), ptrb(self.recs[who]) + bytes([x, y, 0]))
        e.set_dsb(BODY_COUNT, len(case['bodies']))
        for t, rng in case['item_ranges'].items():
            e.set_dsb(ITEMS + 16 * int(t), rng)
        g = e.alloc(0x400)
        e.set_dsptr(GLOBAL, g)
        e.set_dsb(STATE, 0xCC)
        e.set_dsb(AB0D, 0xCC)
        e.call(SLOT_MAP_BUILD, [])
        res = e.alloc(16)
        done = e.alloc(16)
        e.wb(res[0] * 16, b'\x99' * 7)
        e.wb(done[0] * 16, b'\x99')
        me = self.recs[case['who']]
        e.call(AIM, [me[0], me[1], case['range'], case['attack'], case['squares'], case['creatures_ok'], done[0], 0,
                     res[0], 0])
        r = e.rb(res[0] * 16, 7)
        who = self._who(r[2] | r[3] << 8, r[0] | r[1] << 8) if r[0:4] != b'\0\0\0\0' else -1
        return dict(case, done=e.rb(done[0] * 16)[0], result=[who, r[4], r[5]], state=e.dsb(STATE), ab0d=e.dsb(AB0D),
                    log=self.log, flags=sorted(self.flags))

    def cast_traps(self):
        e = self.e
        e.trap_ovr(SPELL_MENU, lambda m: (self.log.append(['menu']), m.pop_ret(12, self.case['menu'])))
        e.trap_ovr(MSG1, lambda m: (self.log.append(['cannot']), m.pop_ret(4)))
        e.trap_ovr(MSG2, lambda m: (self.log.append(['begins', self._who(m.arg(10), m.arg(8)), m.arg(2) & 0xFF,
                                                      m.arg(0) & 0xFF]), m.pop_ret(12)))
        e.trap_ovr(SCREEN, lambda m: (self.log.append(['screen', m.dsb(0xAEF0)]), m.pop_ret(0)))
        e.trap_ovr(PANEL, lambda m: (self.log.append(['panel', self._who(m.arg(6), m.arg(4)), m.arg(2) & 0xFF,
                                                      m.arg(0) & 0xFF]), m.pop_ret(8)))
        e.trap_ovr(SHOW, lambda m: (self.log.append(['show', self._who(m.arg(2), m.arg(0)), m.dsb(0xAEEF),
                                                     m.dsb(0xAEF0)]), m.pop_ret(4)))
        e.trap_ovr(CAST_NOW, lambda m: (self.log.append(['now', m.arg(8) & 0xFF, m.arg(6) & 0xFF, m.arg(4) & 0xFF]),
                                        m.pop_ret(10)))
        e.trap_ovr(AFTER, lambda m: (self.log.append(['after', self._who(m.arg(2), m.arg(0))]),
                                     m.pop_ret(4, self.case['after'])))
        e.trap_ovr(D2, self._d2)

    def _d2(self, m):
        q = self.case['d2']
        v = q[self.d2_at] if self.d2_at < len(q) else 2
        self.d2_at += 1
        self.log.append(['d2', m.arg(2) & 0xFF, m.arg(0) & 0xFF])
        m.pop_ret(4, v)

    def run_cast(self, case):
        e = self.e
        e.reset_heap()
        self.case, self.log, self.recs, self.d2_at = case, [], [], 0
        for c in case['creatures']:
            self.recs.append(e.alloc(REC))
            comb = e.alloc(0x20)
            e.wb(comb[0] * 16, bytes([c['spell'], 0, 0, c['init'] & 0xFF]))
            e.wb(self.recs[-1][0] * 16 + COMBAT, ptrb(comb))
        for k in range(0x30):
            e.wb(e.ds(ORDER + 4 * k), b'\0\0\0\0')
        for k, who in enumerate(case['order']):
            e.wb(e.ds(ORDER + 4 * (k + 1)), ptrb(self.recs[who]))
        e.set_dsb(ORDER_AT, case['at'])
        e.wb(e.ds(CURRENT), ptrb(self.recs[case['who']]))
        for sp, row in case['spells'].items():
            e.wb(e.ds(SPELLS + 16 * int(sp)), bytes.fromhex(row))
        e.set_dsb(0xAEF0, 0xCC)
        e.set_dsb(0xAEEF, 0xCC)
        done = e.alloc(16)
        e.wb(done[0] * 16, b'\x99')
        e.call(CAST, [case['spell'], case['flag'], done[0], 0])
        order = []
        for k in range(len(case['order']) + 1):
            p = struct.unpack('<HH', e.rb(e.ds(ORDER + 4 * (k + 1)), 4))
            order.append(self._who(p[1], p[0]) if p != (0, 0) else -1)
        me = self.recs[case['who']]
        comb = struct.unpack('<HH', e.rb(me[0] * 16 + COMBAT, 4))
        cb = e.rb(comb[1] * 16 + comb[0], 4)
        return dict(case, done=e.rb(done[0] * 16)[0], order_after=order, at_after=e.dsb(ORDER_AT), spell_after=cb[0],
                    init_after=cb[3], log=self.log)

    def missile_traps(self):
        e = self.e
        from por_emu import Emu as E
        e.trap_ovr(DIRECTION, lambda m: (self.log.append(['dir', self._who(m.arg(6), m.arg(4)), self._who(m.arg(2), m.arg(0))]),
                                         m.pop_ret(8, self.case['dir'])))
        e.trap_ovr(T00EC + 0x3E76, lambda m: (self.log.append(['turned', m.arg(2) & 0xFF, m.arg(0) & 0xFF]), m.pop_ret(4)))
        e.trap_ovr(T00EC + 0x1E6D, lambda m: (self.log.append(['picture', m.arg(0) & 0xFF]), m.pop_ret(2)))
        e.trap_ovr(SOUND, lambda m: (self.log.append(['frame'] + [m.arg(k) & 0xFF for k in (6, 4, 2, 0)]), m.pop_ret(8)))
        e.trap_ovr(FLIGHT, lambda m: (self.log.append(['fly'] + [m.arg(k) & 0xFF for k in (10, 8, 6, 4, 2, 0)]),
                                      m.pop_ret(12)))
        e.trap_start(0x5A0, 0, lambda m: (self.log.append(['sound', m.arg(0)]), m.pop_ret(2)))

    def run_missile(self, case):
        e = self.e
        e.reset_heap()
        self.case, self.log, self.recs = case, [], []
        for i, (x, y) in enumerate(case['squares']):
            self.recs.append(e.alloc(REC))
            e.wb(e.ds(SLOT_PTRS + 4 * (i + 1)), ptrb(self.recs[i]))
            e.wb(e.ds(SLOTS + 4 * (i + 1)), [x & 0xFF, y & 0xFF, 0, 1])
        e.set_dsb(SLOT_COUNT, len(case['squares']))
        item = e.alloc(0x40)
        e.wb(item[0] * 16 + 0x2E, [case['type']])
        a, d = self.recs[0], self.recs[1]
        e.call(T00A1 + 0x27FA, [a[0], a[1], d[0], d[1], item[0], 0])
        return dict(case, log=self.log)

    def ray_traps(self):
        e = self.e
        e.trap_ovr(SEARCH, self._ray_search)
        e.trap_ovr(DISTANCE, lambda m: self._seq(m, 'dist', 8, [self._who(m.arg(6), m.arg(4)), self._who(m.arg(2), m.arg(0))]))
        e.trap_ovr(MSG2, lambda m: (self.log.append(['msg', self._who(m.arg(10), m.arg(8)), m.arg(2) & 0xFF,
                                                     m.arg(0) & 0xFF]), m.pop_ret(12)))
        e.trap_ovr(T00EC + 0x1E6D, lambda m: (self.log.append(['picture', m.arg(0) & 0xFF]), m.pop_ret(2)))
        e.trap_ovr(FLIGHT, lambda m: (self.log.append(['fly'] + [m.arg(k) & 0xFF for k in (10, 8, 6, 4, 2, 0)]),
                                      m.pop_ret(12)))
        e.trap_ovr(T00E2 + 0x12C9, lambda m: self._seq(m, 'save', 8, [self._who(m.arg(6), m.arg(4)), m.arg(2) & 0xFF,
                                                                    m.arg(0) & 0xFF]))
        e.trap_ovr(T00E2 + 0x0000, lambda m: (self.log.append(['status', self._who(m.arg(8), m.arg(6)), m.arg(4) & 0xFF]),
                                              m.pop_ret(10)))
        e.trap_ovr(T00E2 + 0x13BF, lambda m: (self.log.append(['dice', m.arg(2) & 0xFF, m.arg(0) & 0xFF]),
                                              m.pop_ret(4, self.case['dice'])))
        e.trap_ovr(T00E2 + 0x1D19, lambda m: (self.log.append(['damage', self._who(m.arg(8), m.arg(6)), m.arg(4) & 0xFF,
                                                               m.arg(2) & 0xFF, m.arg(0) & 0xFF]), m.pop_ret(10)))
        e.trap_ovr(CAST_NOW, lambda m: (self.log.append(['cast', m.arg(8) & 0xFF, m.arg(6) & 0xFF, m.arg(4) & 0xFF,
                                                         m.rb(m.arg(2) * 16 + m.arg(0))[0]]), m.pop_ret(10)))

    def _seq(self, m, what, n, logged):
        q = self.case[what]
        at = self.at.get(what, 0)
        self.at[what] = at + 1
        self.log.append([what] + logged)
        m.pop_ret(n, q[at] if at < len(q) else q[-1])

    def _ray_search(self, m):
        # 3b4f(creature, range, relaxed, new, own): pushed creature first; retf 0xC
        who = self._who(m.arg(10), m.arg(8))
        self.log.append(['search', who, m.arg(6) & 0xFF, m.arg(4) & 0xFF, m.arg(2) & 0xFF, m.arg(0) & 0xFF])
        q = self.case['targets']
        at = self.at.get('targets', 0)
        self.at['targets'] = at + 1
        t = q[at] if at < len(q) else -1
        comb = struct.unpack('<HH', m.rb(self.recs[who][0] * 16 + COMBAT, 4))
        if t >= 0:
            m.wb(comb[1] * 16 + comb[0] + 9, ptrb(self.recs[t]))
        m.pop_ret(0xC, 1 if t >= 0 else 0)

    def run_rays(self, case):
        e = self.e
        e.reset_heap()
        self.case, self.log, self.recs, self.at = case, [], [], {}
        for i, (x, y) in enumerate(case['squares']):
            self.recs.append(e.alloc(REC))
            comb = e.alloc(0x20)
            e.wb(comb[0] * 16 + 9, b'\x11\x22\x33\x44')
            e.wb(self.recs[i][0] * 16 + COMBAT, ptrb(comb))
            e.wb(e.ds(SLOT_PTRS + 4 * (i + 1)), ptrb(self.recs[i]))
            e.wb(e.ds(SLOTS + 4 * (i + 1)), [x, y, 0, 1])
        e.set_dsb(SLOT_COUNT, len(case['squares']))
        a = case['arena']
        arena = e.alloc(7 + W * H)
        cells = bytearray([a['ground']]) * (W * H)
        for x, y, t in a['squares']:
            cells[y * W + x] = t
        e.wb(arena[0] * 16, bytes(7) + bytes(cells))
        e.set_dsptr(ARENA, arena)
        e.wb(e.ds(TERRAIN), bytes.fromhex(a['terrain']))
        e.set_dsb(0xA7D2, 0xCC)
        e.set_dsb(0xA7D5, 0xCC)
        var = e.alloc(16)
        e.wb(var[0] * 16, ptrb(self.recs[0]))
        e.call(T00A1 + 0x4C33, [var[0], 0, 0, 0, 0])  # the var creature at bp+0x0C; bp+6..0x0B unread
        comb = struct.unpack('<HH', e.rb(self.recs[0][0] * 16 + COMBAT, 4))
        t = struct.unpack('<HH', e.rb(comb[1] * 16 + comb[0] + 9, 4))
        return dict(case, a7d2=e.dsb(0xA7D2), a7d5=e.dsb(0xA7D5), target=self._who(t[1], t[0]) if t != (0, 0) else -1,
                    log=self.log)

    def run_altx(self, case):
        e = self.e
        e.reset_heap()
        self.case, self.log, self.recs = case, [], []
        for c in case['creatures']:
            self.recs.append(e.alloc(REC))
        for i, c in enumerate(case['creatures']):
            data = bytearray(REC)
            data[SIDE], data[IN_PLAY], data[0x1ED] = c['side'], 1, 0
            data[NEXT:NEXT + 4] = ptrb(self.recs[i + 1] if i + 1 < len(self.recs) else None)
            e.wb(self.recs[i][0] * 16, data)
            if c['slot']:
                e.wb(e.ds(SLOT_PTRS + 4 * (i + 1)), ptrb(self.recs[i]))
            else:
                e.wb(e.ds(SLOT_PTRS + 4 * (i + 1)), b'\0\0\0\0')
            e.wb(e.ds(SLOTS + 4 * (i + 1)), [c['x'], c['y'], 0, 1])
        e.set_dsb(SLOT_COUNT, len(case['creatures']))
        e.wb(e.ds(HEAD), ptrb(self.recs[0]))
        arena = e.alloc(0x10)
        e.wb(arena[0] * 16 + 2, [case['view'][0] & 0xFF, case['view'][1] & 0xFF])
        e.set_dsptr(ARENA, arena)
        ax, _ = e.call(T00A1 + 0x3D7E, [])
        out = []
        for i, p in enumerate(self.recs):
            r = e.rb(p[0] * 16, REC)
            out.append([r[IN_PLAY], r[0x1ED], e.dsb(SLOTS + 4 * (i + 1) + 3)])
        return dict(case, result=ax & 0xFF, after=out, log=self.log)

    def altx_traps(self):
        e = self.e
        lin = e.unit_linear(T00A1 + 0x3D65)[0]
        self.word = bytes(e.uc.mem_read(lin + 1, e.uc.mem_read(lin, 1)[0]))

        def param(m):
            p = self.word if self.case['right'] else self.case['other'].encode()
            m.wb(m.arg(4) * 16 + m.arg(2), bytes([len(p)]) + p)
            m.pop_ret(2)
        e.trap_start(0x825, 0x1A93, param)
        e.trap_ovr(MSG1, lambda m: (self.log.append(['msg']), m.pop_ret(4)))
        e.trap_ovr(AFTER, lambda m: (self.log.append(['after', self._who(m.arg(2), m.arg(0))]), m.pop_ret(4, 0)))
        e.trap_ovr(DRAW, lambda m: (self.log.append(['draw', m.arg(6) & 0xFF, m.arg(4) & 0xFF, m.arg(2) & 0xFF,
                                                     m.arg(0) & 0xFF]), m.pop_ret(8)))

    def run_backstab(self, case):
        self.build(case)
        a, d = self.recs[0], self.recs[1]
        ax, _ = self.e.call(BACKSTAB, [a[0], a[1], d[0], d[1]])
        return dict(case, result=ax & 0xFF, log=self.log)


def backstab_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        cr = []
        for _ in range(2):
            combat = [0] * 0x16
            combat[8] = r.randrange(0, 9)
            combat[0x0E] = r.choice([0, 1, 2, 2, 3, 0x80])
            cr.append({'fields': {'131': r.choice([0, 1, 1, 1, 2, 0x81, 0x82])},
                       'combat': combat,
                       'weapon': r.choice([None, None, 3, 4, 0x11, 0x12, 0x13, 0x3F, 0x43, 1, 2, 5, 0x10, 0x14, 0x40, 0x42,
                                           0x44, 0xBF])})
        d = cr[1]['combat'][8] if r.random() < 0.6 else r.randrange(0, 9)
        out.append({'creatures': cr, 'level': r.choice([0, 1, 5, 0x80]), 'distance': r.choice([0, 1, 1, 2, 3]),
                    'direction': d})
    return out


def aim_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        k = r.randrange(2, 8)
        cr = []
        taken = set()
        for i in range(k):
            while True:
                x, y = r.randrange(0, W - 2), r.randrange(0, H - 2)
                if (x, y) not in taken:
                    break
            taken.add((x, y))
            fields = {'1ef': r.choice([0, 0, 1, 1, 1]), '1ee': r.choice([1, 1, 1, 0]), '1f0': r.choice([0, 0, 1])}
            cr.append({'fields': fields, 'x': x, 'y': y, 'size': r.choice([1, 1, 1, 1, 2, 3, 4, 5]),
                       'target': r.choice([-1, -1] + list(range(k))),
                       'weapon': r.choice([None, None, 1, 2, 3])})
        terrain = bytearray(b'\x01\x00\xff\x00') + bytearray(0x7C)
        for t in range(1, 0x20):
            sight = r.randrange(1, 4)
            # rows 1..15 (the ground, and where creatures stand) no higher than their sight; 16..30 walls
            block = r.randrange(0, sight + 1) if t < 16 else r.choice([0, 2, 4, 9])
            terrain[4 * t:4 * t + 4] = bytes([r.choice([1, 1, 2, 0xFF]), sight, block, 0])
        near_cr = {(c['x'] + dx, c['y'] + dy) for c in cr for dx in range(3) for dy in range(2)}
        squares = []
        for _ in range(r.choice([0, 5, 20, 40])):
            x, y = r.randrange(W), r.randrange(H)
            if (x, y) not in near_cr:
                squares.append([x, y, r.randrange(1, 31)])
        bodies = []
        for _ in range(r.choice([0, 0, 1, 2])):
            bx, by = r.randrange(W), r.randrange(H)
            if (bx, by) in near_cr:
                continue
            squares.append([bx, by, 0x1F])
            bodies.append([r.randrange(k), bx, by])
        keys = []
        for _ in range(r.randrange(1, 14)):
            c = r.random()
            if c < 0.55:
                keys.append([r.choice([0, 0, 1, 2, 3, 3, 4, 5]), 0])
            elif c < 0.85:
                keys.append([r.choice([0x48, 0x49, 0x4D, 0x51, 0x50, 0x4F, 0x4B, 0x47, 0x47, 0x4D, 0x20]), 1])
            else:
                keys.append([r.choice([0x1B, 0x1B, 0x41, 0x0D]), r.choice([0, 1])])
        out.append({'creatures': cr, 'who': r.randrange(k), 'range': r.choice([0, 1, 2, 3, 6, 0x7F, 0xFF, 0xFF]),
                    'attack': r.choice([0, 0, 1, 1, 2]), 'squares': r.choice([0, 1]), 'creatures_ok': r.choice([0, 1, 1]),
                    'arena': {'ground': r.randrange(1, 16), 'mode': 0, 'squares': squares, 'terrain': terrain.hex(),
                              'view': [r.randrange(-3, 40), r.randrange(-3, 20)]},
                    'bodies': bodies, 'item_ranges': {'1': r.choice([0, 1, 4]), '2': 0xFF, '3': r.randrange(2, 12)},
                    'keys': keys, 'ranged': r.choice([0, 0, 1]), 'ammo': [r.choice([0, 1, 1]), r.randrange(1, 9)],
                    'throw': r.choice([0, 1]), 'near': r.choice([0, 0, 1, 2]), 'dist': r.choice([1, 1, 2, 3]),
                    'yes': r.choice([0, 1]), 'attack_done': r.choice([0, 1, 1])})
    return out


def cast_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        k = r.randrange(1, 9)
        cr = [{'spell': r.choice([0, 0, 5]), 'init': r.choice([-3, 0, 1, 2, 3, 4, 5, 6, 8, 10, 12, 20])} for _ in range(k)]
        order = list(range(k))
        r.shuffle(order)
        at = r.randrange(1, k + 1)
        who = order[at - 1] if r.random() < 0.9 else r.randrange(k)
        spells = {}
        for sp in (1, 2, 3, 0x30):
            row = bytearray(r.randrange(256) for _ in range(16))
            row[0x0B] = r.choice([0, 1, 1, 2])
            row[0x0C] = r.choice([0, 1, 2, 3, 5, 6, 9, 12, 30])
            spells[str(sp)] = row.hex()
        out.append({'creatures': cr, 'order': order, 'at': at, 'who': who, 'spell': r.choice([0, 1, 2, 3, 0x30]),
                    'flag': r.choice([0, 0, 1]), 'menu': r.choice([0, 1, 2, 3, 0x30]), 'after': r.choice([0, 1]),
                    'd2': [r.choice([1, 2]) for _ in range(10)], 'spells': spells})
    return out


def missile_cases(n, seed):
    r = random.Random(seed)
    types = [5, 7, 0x0C, 0x1E, 0x42, 0x4A, 4, 2, 3, 6, 0x1C, 0x1D, 0x43, 0, 1, 8, 0x1F, 0x41, 0x44, 0x80, 0xFF]
    return [{'squares': [[r.randrange(-1, 50), r.randrange(-1, 25)] for _ in range(r.randrange(2, 5))],
             'type': r.choice(types), 'dir': r.randrange(0, 9)} for _ in range(n)]


def ray_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        k = r.randrange(2, 6)
        sq, taken = [], set()
        while len(sq) < k:
            x, y = r.randrange(W), r.randrange(H)
            if (x, y) not in taken:
                taken.add((x, y))
                sq.append([x, y])
        terrain = bytearray(b'\x01\x00\xff\x00') + bytearray(0x7C)
        for t in range(1, 0x20):
            sight = r.randrange(1, 4)
            block = r.randrange(0, sight + 1) if t < 16 else r.choice([2, 4, 9])
            terrain[4 * t:4 * t + 4] = bytes([1, sight, block, 0])
        walls = [[r.randrange(W), r.randrange(H), r.randrange(16, 31)] for _ in range(r.choice([0, 10, 40]))]
        walls = [w for w in walls if (w[0], w[1]) not in taken]
        out.append({'squares': sq, 'arena': {'ground': r.randrange(1, 16), 'squares': walls, 'terrain': terrain.hex()},
                    'targets': [r.choice([-1] + list(range(1, k)) * 3) for _ in range(8)],
                    'dist': [r.choice([0, 1, 2, 2, 3, 3, 4, 4, 5, 6, 8]) for _ in range(6)],
                    'save': [r.choice([0, 1]) for _ in range(6)], 'dice': r.randrange(2, 17)})
    return out


def altx_cases(n, seed):
    r = random.Random(seed)
    return [{'creatures': [{'side': r.choice([0, 1, 1, 2]), 'slot': r.random() < 0.9, 'x': r.randrange(50), 'y': r.randrange(25)}
                           for _ in range(r.randrange(1, 9))],
             'right': r.random() < 0.7, 'other': r.choice(['', 'X', 'ABCD', 'PoD']),
             'view': [r.randrange(-3, 40), r.randrange(-3, 20)]} for _ in range(n)]


def main():
    gamedir, kind, path = sys.argv[1], sys.argv[2], sys.argv[3]
    n = int(sys.argv[4]) if len(sys.argv) > 4 else 600
    o = Oracle(gamedir)
    if kind == 'aim':
        o.aim_traps()
    if kind == 'missile':
        o.missile_traps()
    if kind == 'rays':
        o.ray_traps()
    if kind == 'altx':
        o.altx_traps()
    if kind == 'cast':
        o.cast_traps()
    run, cases = {'backstab': (o.run_backstab, backstab_cases(n, 17621)), 'aim': (o.run_aim, aim_cases(n, 17622)),
                  'cast': (o.run_cast, cast_cases(n, 17623)),
                  'missile': (o.run_missile, missile_cases(n, 17624)),
                  'rays': (o.run_rays, ray_cases(n, 17625)),
                  'altx': (o.run_altx, altx_cases(n, 17626))}[kind]
    res = [run(c) for c in cases]
    with open(path, 'w') as f:
        json.dump({'kind': kind, 'cases': res}, f)
    print('%s: %d cases' % (kind, len(res)))


if __name__ == '__main__':
    main()
