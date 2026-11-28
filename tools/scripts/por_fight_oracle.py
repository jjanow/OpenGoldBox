#!/usr/bin/env python3
"""The fight's top level and its small units run by the program itself (v1.3, por_emu.py / unicorn), for GoldBox.Core's
FightProgramTests (docs/re/combat-format.md "The fight", combat-menu.md).

Usage: python3 -I por_fight_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

Set-up as por_round_oracle.py (its RoundOracle: creatures, combat records, the combat map on floor cells, DS:5582 from
ITEMS, START 0x1758 / 0x2233 / 0x1583 and 0x319D2 / 0x310D0 trapped by the spell oracle's base). Cases (fixed seeds):
- fight: the fight 0x9881 whole on 2-10 creatures (party 0x10E = 0 first, monsters 1) with the start of round
  0x127FB, the picks 0x9938, the turn 0x99FD, the end of round 0xA087, the teams START 0x2F7B, the triggers 0x2B1E4,
  the handlers 0x2AEEA, the terrain 0x2B9D1, the enemy HP percent 0x15074 and the dying check 0xA806 run for real.
  Trapped: the fight start 0xE402 (DS:6814 / 6815 counted by START 0x2F7B before the call, as it leaves them), the
  fight's end 0x9807 (memory release), the clock 0x241A1 (logged), the continue question 0x2D9A0 (scripted Y / N,
  logged), the dying message START 0x2233 (logged), the cell redraw 0x30A0F, and the two controllers: the AI turn 0xABCF
  and the player's menu 0x9B21, which log the creature and do one scripted action (end, delay, Alt-Q's 20, guard, a
  kill or a fall to dying of another creature). The log holds every trigger (class, creature), handler call, START
  0x1758, the view 0x319D2, the controllers, the clock and the questions in the program's order.
- quick: 0xAA32 on a creature and its remembered target (+0x0A) of either side or none.
- bandage: 0xA806(flag) over 0-8 creatures (status, hostile, combat +0x13 varied); START 0x16EC trapped (logged).
- hits: 0x2BB39(creature, bonus): the to-hit with the trigger-0x10 effects run for real (DS:6822, result).
- campPick: DS:6B84 entry 0 outside a fight, 0x27AA9(spell, ai, var done): the member pick START 0x37E8 scripted (a
  member of the list or nil), the camp redraw START 0x27D9 trapped; DS:6DB5, the target list DS:6C94 / 6C95, done.
Roots (e.call): 0x9881, 0xAA32, 0xA806, 0x2BB39, 0x27AA9; START 0x2F7B (set-up). The output holds creature bytes made
up here and base item entries read from ITEMS; it belongs in tests/fixtures-private only.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import por_spell_oracle as so  # noqa: E402
from por_round_oracle import RoundOracle, round_creature, weapon_types, FLOOR  # noqa: E402
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_BP, UC_X86_REG_SS  # noqa: E402

FIGHT, FIGHT_START, FIGHT_END, TURN, END_ROUND, AI_TURN, MENU = 0x9881, 0xE402, 0x9807, 0x99FD, 0xA087, 0xABCF, 0x9B21
TRIGGER, CLOCK, YESNO, MARK_CELL, TEAMS = 0x2B1E4, 0x241A1, 0x2D9A0, 0x30A0F, 0x2F7B
QUICK, BANDAGE, HITS = 0xAA32, 0xA806, 0x2BB39
MEMBER_PICK, CAMP_REDRAW = 0x37E8, 0x27D9
VIEW, RECALC, MESSAGE_ROW, MESSAGE = 0x319D2, 0x1758, 0x2233, 0x228C


class FightOracle(RoundOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        self.log = []
        self.zone1_ptr = lambda: e.dsptr(0x49D6)
        # the spell oracle's traps on START 0x1758 / 0x2233 / 0x16EC and 0x319D2 return at once: log them as well
        e.traps[RECALC] = self._logged('recalc', 4)
        # 0xA134: the end of round's teammate-dying message (START 0x2233 there), marked; the texts themselves stay
        # trapped by the base (handlers print through them too)
        e.trap_ovr(0xA134, lambda em: self.log.append(['dying']))
        e.trap_ovr(0xA888, lambda em: self.log.append(['bandaged']))  # 0xA806's message (START 0x16EC there)
        e.trap_ovr(VIEW, self._logged('view', 8, at=4))
        e.trap_ovr(MARK_CELL, Emu.ret(4))
        e.trap_ovr(FIGHT_START, self._note('fightStart', 0))
        e.trap_ovr(FIGHT_END, self._note('fightEnd', 0))
        e.trap_ovr(CLOCK, self._clock)
        e.trap_ovr(YESNO, self._yesno)
        e.trap_ovr(TRIGGER, self._trigger)
        e.trap_ovr(AI_TURN, lambda em: self._controller(em, 'ai'))
        e.trap_ovr(MENU, lambda em: self._controller(em, 'menu'))
        self.ptrs = []
        self.script = None

    def index(self, p):
        return self.ptrs.index(p) if p in self.ptrs else -1

    def _logged(self, name, nbytes, who=True, at=0):
        def f(em):
            if who:
                self.log.append([name, self.index((em.arg(at + 2), em.arg(at)))])
            else:
                self.log.append([name])
            em.pop_ret(nbytes)
        return f

    def _note(self, name, nbytes):
        def f(em):
            self.log.append([name])
            em.pop_ret(nbytes)
        return f

    def _clock(self, em):
        self.log.append(['clock', em.arg(2) & 0xFF, em.arg(0) & 0xFF])
        em.pop_ret(4)

    def _yesno(self, em):
        s = self.script
        ans = ord('Y') if s['continues'] < s['maxContinues'] and s['rnd'].random() < 0.5 else ord('N')
        if ans == ord('Y'):
            s['continues'] += 1
        self.log.append(['continue', ans])
        em.pop_ret(10, ans)

    def _trigger(self, em):
        # 0x2B1E4(trigger, creature): logged, then it runs (handlers through 0x2AEEA, logged by RoundOracle._dispatch)
        self.log.append(['trigger', em.arg(4) & 0xFF, self.index((em.arg(2), em.arg(0)))])

    def _controller(self, em, kind):
        s = self.script
        c = (em.arg(2), em.arg(0))
        i = self.index(c)
        r = s['rnd']
        e = self.e
        cb = self.combat(c)
        rnd_key = (s['round'], i)
        others = [j for j, p in enumerate(self.ptrs) if j != i and e.rb(self.lin(p) + 0x10D, 1)[0]]
        choices = ['end', 'end', 'kill', 'kill', 'dying', 'guard']
        if rnd_key not in s['delayed']:
            choices += ['delay', 'alt20']
        if s['turns'] > s['killAfter']:
            choices = ['kill']
        act = r.choice(choices)
        if act in ('kill', 'dying') and not others:
            act = 'end'
        target, status = None, None
        if act in ('kill', 'dying'):
            target = r.choice(others)
            tl = self.lin(self.ptrs[target])
            if act == 'kill':
                e.wb(tl + 0x10D, [0])
                status = r.choice([6, 6, 3, 7])
                e.wb(tl + 0x10C, [status])
            else:
                e.wb(tl + 0x10D, [0])
                e.wb(tl + 0x10C, [5])
                e.wb(tl + 0x11B, [0])
        if act == 'delay':
            s['delayed'].add(rnd_key)
            e.wb(cb + 3, [1])
        elif act == 'alt20':
            s['delayed'].add(rnd_key)
            e.wb(cb + 3, [20])
        elif act == 'guard':
            e.wb(cb + 3, [0])
            e.wb(cb + 7, [1])
        else:
            e.wb(cb + 3, [0])
        s['turns'] += 1
        self.log.append([kind, i, act, target] + ([status] if status is not None else []))
        em.pop_ret(4)

    def _round_marker(self, em):
        self.script['round'] += 1


def fight_cases(o, rnd, n):
    e = o.e
    kinds = weapon_types(o.base)
    # each round starts with START 0x2F7B at 0x98BA: count the rounds there
    e.trap_ovr(0x98BA, o._round_marker)
    out = []
    for i in range(n):
        k = rnd.randint(2, 10)
        party = rnd.randint(1, k - 1)
        cs = [round_creature(rnd, kinds, 0 if j < party else 1) for j in range(k)]
        for c in cs:  # status 5 creatures are dying: out of play
            r = bytearray.fromhex(c['record'])
            if r[0x10D] == 0 and r[0x10E] == 0 and rnd.random() < 0.4:
                r[0x10C] = 5
            c['record'] = r.hex()
        ptrs = o.build(cs)
        o.ptrs = ptrs
        for p in ptrs:
            o.set_equipment(p)
        taken = set()
        places = []
        for j in range(k):
            while True:
                x, y = rnd.randrange(2, 48), rnd.randrange(2, 23)
                if (x, y) not in taken:
                    taken.add((x, y))
                    break
            places.append((x, y, 1))
        o.map_mode = True
        o.setup_map({'cells': bytes([FLOOR] * 1250).hex(), 'places': places}, ptrs)
        combats = []
        for p in ptrs:
            cb = bytearray(0x16)
            cb[0x13] = rnd.choice([0, 0, 0, 1])
            cb[0x0E] = rnd.choice([0, 0, 3, 9])
            cb[6] = rnd.choice([0, 6, 12])
            e.wb(o.combat(p), bytes(cb))
            combats.append(bytes(cb).hex())
        surprise, partymove = rnd.choice([0, 0, 1, 2]), rnd.choice([0, 0, 1])
        o.fresh_zone1(surprise, partymove)
        e.set_dsb(0x6DE3, rnd.randrange(4))
        e.set_dsb(0x49F3, 0)
        no_question = rnd.choice([0, 0, 1])
        e.set_dsb(0x49F4, no_question)
        e.set_dsb(0x681F, 0)
        e.set_dsb(0x6DBF, 0)
        counter = e.dsb(0x6DE3)
        e.call((0xBA, TEAMS - 0xBA0))
        o.script = {'rnd': random.Random(rnd.getrandbits(32)), 'round': 0, 'delayed': set(), 'turns': 0,
                    'killAfter': rnd.choice([4, 10, 25]), 'continues': 0, 'maxContinues': rnd.choice([0, 1, 2])}
        o.log = []
        o.handlers = []
        seed = rnd.getrandbits(32)
        e.set_randseed(seed)
        e.call(FIGHT)
        out.append({'creatures': cs, 'combat': combats, 'places': places, 'surprise': surprise, 'partyMove': partymove,
                    'roundCounter': counter, 'noQuestion': no_question, 'seed': seed,
                    'log': o.log, 'handlers': [[hid, o.index(c), rec != (0, 0), rm] for hid, c, rec, rm in o.handlers],
                    'rounds': o.script['round'],
                    'after': [o.read_creature(p) for p in ptrs], 'afterCombat': [o.read_combat(p) for p in ptrs],
                    'roundCounterAfter': e.dsb(0x6DE3), 'teams': [e.dsb(0x6814), e.dsb(0x6815)],
                    'ds49f3': e.dsb(0x49F3), 'hpPercent': e.dsb(0x6E2F), 'seedAfter': e.randseed()})
    e.traps.pop(e.unit_linear(0x98BA)[0])
    return out


def quick_cases(o, rnd, n):
    """0xAA32(creature): 0x10F := 1; the remembered target +0x0A forgotten when on the creature's side."""
    e = o.e
    out = []
    for _ in range(n):
        cs = [{'record': bytes(so.REC).hex(), 'effects': [], 'items': []} for _ in range(3)]
        for c in cs:
            r = bytearray.fromhex(c['record'])
            r[0x10E] = rnd.choice([0, 1, 1, 0xFF, 2])
            r[0x10F] = rnd.choice([0, 1, 7])
            c['record'] = r.hex()
        ptrs = o.build(cs)
        other = rnd.choice([None, 1, 2, 0])
        cb = o.combat(ptrs[0])
        e.wb(cb + 0x0A, struct.pack('<HH', ptrs[other][1], ptrs[other][0]) if other is not None else bytes(4))
        e.call(QUICK, list(ptrs[0]))
        off, sg = struct.unpack('<HH', e.rb(cb + 0x0A, 4))
        out.append({'creatures': cs, 'other': other, 'after': o.read_creature(ptrs[0])['record'],
                    'otherAfter': ptrs.index((sg, off)) if (sg, off) in ptrs else None})
    return out


def bandage_cases(o, rnd, n):
    """0xA806(flag) over 0-8 creatures: status, hostile and combat +0x13 / +0x0E varied; START 0x16EC logged."""
    e = o.e
    out = []
    for _ in range(n):
        cs = []
        for _ in range(rnd.randint(0, 8)):
            r = bytearray(so.REC)
            r[0x10E] = rnd.choice([0, 0, 0, 1])
            r[0x10C] = rnd.choice([0, 4, 5, 5, 5, 6])
            cs.append({'record': r.hex(), 'effects': [], 'items': []})
        ptrs = o.build(cs)
        if not ptrs:
            e.set_dsptr(0x5D96, (0, 0))
        combats = []
        for p in ptrs:
            b = bytes([0] * 0x0E + [rnd.randrange(12)] + [0] * 4 + [rnd.choice([0, 0, 0, 1])] + [0, 0])
            e.wb(o.combat(p), b)
            combats.append(b.hex())
        flag = rnd.choice([0, 1])
        o.ptrs = ptrs
        o.log = []
        al, _ = e.call(BANDAGE, [flag])
        out.append({'creatures': cs, 'combat': combats, 'flag': flag, 'result': al & 0xFF, 'log': list(o.log),
                    'after': [o.read_creature(p)['record'] for p in ptrs], 'afterCombat': [o.read_combat(p) for p in ptrs]})
    return out


HIT_EFFECTS = [0x19, 0x47, 0x25, 0x2F, 0x30, 0x59, 0x0B, 0x21, 0x31, 0x3A]


def hits_cases(o, rnd, n):
    """0x2BB39(creature, bonus) outside a fight: 1d20, DS:6822, the trigger-0x10 effects run for real."""
    e = o.e
    out = []
    for _ in range(n):
        cs = []
        for _ in range(rnd.randint(1, 3)):
            r = so.creature(rnd)
            r[0x111] = rnd.choice([0, 5, 10, 15, 20, 25, 0x80, 0xF0, rnd.randrange(256)])
            r[0x10D], r[0x10C] = 1, 0
            effs = [so.effect(rnd.choice(HIT_EFFECTS), rnd.choice([0, 5]), rnd.choice([0xFF, 0, 2, 5, 0x10]))
                    for _ in range(rnd.choice([0, 0, 1, 2, 3]))]
            cs.append({'record': bytes(r).hex(), 'effects': effs, 'items': []})
        ptrs = o.build(cs)
        o.map_mode = False
        e.set_dsb(0x49F3, 0)
        e.set_dsb(0x681F, 0)
        e.set_dsptr(0x5D92, ptrs[0])
        bonus = rnd.choice([0, 1, 5, 10, 19, 20, 30, 100, 0xFF, rnd.randrange(256)])
        seed = rnd.getrandbits(32)
        e.set_randseed(seed)
        e.set_dsb(0x6822, 0xEE)
        al, _ = e.call(HITS, [ptrs[0][0], ptrs[0][1], bonus])
        out.append({'creatures': cs, 'bonus': bonus, 'seed': seed, 'result': al & 0xFF, 'roll': e.dsb(0x6822),
                    'after': [o.read_creature(p) for p in ptrs], 'seedAfter': e.randseed()})
    return out


def camp_pick_cases(o, rnd, n):
    """0x27AA9(spell, ai, var done) outside a fight: START 0x37E8 answers a member or nil, START 0x27D9 trapped."""
    e = o.e
    state = {}

    def pick(em):
        s, off = em.arg(2), em.arg(0)
        cur = struct.unpack('<HH', em.rb(s * 16 + off, 4))
        state['asked'] = o.index((cur[1], cur[0]))
        ans = state['answer']
        p = o.ptrs[ans] if ans is not None else (0, 0)
        em.wb(s * 16 + off, struct.pack('<HH', p[1], p[0]))
        em.pop_ret(6)
    e.trap_start(0, MEMBER_PICK, pick)
    e.trap_start(0, CAMP_REDRAW, Emu.ret(0))
    out = []
    for _ in range(n):
        k = rnd.randint(1, 6)
        ptrs = o.build([{'record': bytes(so.REC).hex(), 'effects': [], 'items': []} for _ in range(k)])
        o.ptrs = ptrs
        cur = rnd.randrange(k)
        e.set_dsptr(0x5D92, ptrs[cur])
        rem = rnd.choice([None, None, rnd.randrange(k)])
        e.set_dsptr(0x6DB5, ptrs[rem] if rem is not None else (0, 0))
        e.set_dsb(0x6C94, 0xEE)
        spell = rnd.randrange(1, 0x44)
        state.update(asked=None, answer=rnd.choice([None, rnd.randrange(k), rnd.randrange(k)]))
        done = e.alloc(2)
        e.wb(o.lin(done), b'\xee')
        e.call(o.routines[0], [spell, rnd.randrange(2), done[0], done[1]])
        cnt = e.dsb(0x6C94)
        lst = [o.index(e.dsptr(0x6C95 + 4 * j)) for j in range(min(cnt, 8))]
        off, sg = struct.unpack('<HH', e.rb(e.ds(0x6DB5), 4))
        out.append({'size': k, 'current': cur, 'remembered': rem, 'spell': spell, 'answer': state['answer'],
                    'asked': state['asked'], 'done': e.rb(o.lin(done), 1)[0], 'count': cnt, 'targets': lst,
                    'rememberedAfter': o.index((sg, off)) if (sg, off) != (0, 0) else None})
    return out


def done_cases(o, rnd, n):
    """The Done menu 0xA64C(var done, creature) with the Speed menu 0xA8FD, START 0x3226 / 0x31D7, 0xA806 and START
    0x39A3 / 0x39E6 run for real; the menu routine 0x2CC8C answers a word of the line it is given (logged with the
    line and DS:49E2), Exit after eight passes. Out: done, the records, the combat records, DS:49E2."""
    e = o.e
    kinds = weapon_types(o.base)
    state = {}

    def menu(em):
        s, off = em.arg(16), em.arg(14)
        line = em.rb(s * 16 + off + 1, em.rb(s * 16 + off)[0]).decode('latin-1')
        words = [w for w in line.split() if w[:1].isalpha()]
        if state['passes'] >= 8 or not words:
            key = ord('E')
        else:
            key = ord(state['rnd'].choice(words)[0].upper())
        state['passes'] += 1
        state['log'].append([line, key, em.dsb(0x49E2)])
        em.wb(em.arg(2) * 16 + em.arg(0), [0])
        em.pop_ret(22, key)
    e.trap_ovr(0x2CC8C, menu)
    out = []
    for _ in range(n):
        k = rnd.randint(1, 5)
        cs = [round_creature(rnd, kinds, 0 if j < k - 1 or rnd.random() < 0.5 else 1) for j in range(k)]
        for c in cs[1:]:
            r = bytearray.fromhex(c['record'])
            if rnd.random() < 0.3:
                r[0x10C], r[0x10D] = 5, 0
            c['record'] = r.hex()
        for c in cs:
            c['effects'] = []
        ptrs = o.build(cs)
        o.ptrs = ptrs
        for p in ptrs:
            o.set_equipment(p)
        combats = []
        for p in ptrs:
            b = bytearray(rnd.randrange(256) for _ in range(0x16))
            b[0x0A:0x0E] = bytes(4)
            b[0x13] = rnd.choice([0, 0, 1])
            e.wb(o.combat(p), bytes(b))
            combats.append(bytes(b).hex())
        speed = rnd.choice([0, 1, 4, 8, 9])
        e.set_dsb(0x49E2, speed)
        e.set_dsb(0x49F3, 5)
        state.update(passes=0, rnd=random.Random(rnd.getrandbits(32)), log=[])
        done = e.alloc(2)
        e.wb(o.lin(done), b'\xee')
        before = [o.read_creature(p) for p in ptrs]
        e.call(0xA64C, [ptrs[0][0], ptrs[0][1], done[0], done[1]])  # (creature, var done)
        out.append({'creatures': before, 'combat': combats, 'speed': speed,
                    'log': list(state['log']), 'done': e.rb(o.lin(done), 1)[0], 'speedAfter': e.dsb(0x49E2),
                    'after': [o.read_creature(p)['record'] for p in ptrs],
                    'afterCombat': [o.read_combat(p) for p in ptrs]})
    return out


MENU_SUBS = {0xA1E6: ('move', 8, 0), 0x21AED: ('view', 4, 0), 0x15D53: ('aim', 0x12, 4), 0x21F32: ('use', 4, 0),
             0x14C0F: ('cast', 8, 0), 0xA64C: ('done', 8, 0)}  # name, retf bytes, offset of the var done's pointer


def menu_cases(o, rnd, n):
    """The player's menu 0x9B21(creature) with the main menu 0x9E6D (trigger 0x0F, the entries, the keypad filter)
    run for real and its menu routine 0x2CC8C scripted: a word of the line it is given, or Alt-M / space / Alt-Q /
    Alt-X, an arrow (extended, filtered out to 0) or a letter on no entry. The key 0x9E6D returns is logged (0x9B9E).
    Sub-routines trapped and logged, with a scripted done: Move 0xA1E6, View 0x21AED, Aim 0x15D53, Use 0x21F32, Cast
    0x14C0F, Done 0xA64C; turn undead 0x13965, the AI 0xABCF, Alt-X 0x1638E, the begun spell's cast 0x27C38 logged;
    START 0x3728 (redraw), 0x2CFCA, START 0x8A94, START 0xA69C (delay) trapped. START 0x31D7, 0xAA32 and 0x1351E run.
    Out: the log, the records, the combat records, DS:6E30."""
    e = o.e
    kinds = weapon_types(o.base)
    st = {}

    def menu(em):
        sg, off = em.arg(16), em.arg(14)
        line = em.rb(sg * 16 + off + 1, em.rb(sg * 16 + off)[0]).decode('latin-1')
        words = [w for w in line.split() if w[:1].isalpha()]
        r = st['rnd']
        x = r.random()
        if st['menus'] >= 12:
            key, ext = ord('Q'), 0
        elif x < 0.6 and words:
            key, ext = ord(r.choice(words)[0].upper()), 0
        elif x < 0.85:
            key, ext = r.choice([(0x32, 1), (0x20, 0), (0x10, 1), (0x32, 0)])  # (Alt-X: por_altx_oracle.py)
        else:
            key, ext = r.choice([(0x48, 1), (0x50, 1), (ord('X'), 0), (ord('Z'), 0), (0x3B, 1)])
        st['menus'] += 1
        st['log'].append(['menu', line, key, ext])
        em.wb(em.arg(2) * 16 + em.arg(0), [ext])
        em.pop_ret(22, key)

    def sub(name, nbytes, at):
        def f(em):
            d = 1 if st['subs'] >= 5 else st['rnd'].choice([0, 1])
            st['subs'] += 1
            st['log'].append(['sub', name, d])
            em.wb(em.arg(at + 2) * 16 + em.arg(at), [d])
            em.pop_ret(nbytes)
        return f

    def note(name, nbytes):
        def f(em):
            st['log'].append(['call', name])
            em.pop_ret(nbytes)
        return f

    e.trap_ovr(0x2CC8C, menu)
    for a, (name, nb, at) in MENU_SUBS.items():
        e.trap_ovr(a, sub(name, nb, at))
    e.trap_ovr(0x13965, note('turn', 4))
    e.trap_ovr(AI_TURN, note('ai', 4))
    e.trap_ovr(0x1638E, note('altX', 0))
    e.trap_ovr(0x27C38, note('castBegun', 10))
    e.trap_start(0, 0x3728, note('redraw', 0))
    e.trap_ovr(0x2CFCA, Emu.ret(0))
    e.trap_start(0, 0x8A94, Emu.ret(0))
    e.trap_start(0, 0xA69C, Emu.ret(2))
    e.traps.pop(e.unit_linear(MENU)[0], None)  # the fight cases' controller trap: 0x9B21 runs here

    def key(em):  # 0x9B9E: the key 0x9E6D returned, [bp-1]
        bp = em.uc.reg_read(UC_X86_REG_BP)
        st['log'].append(['key', em.rb(em.uc.reg_read(UC_X86_REG_SS) * 16 + bp - 1)[0]])
    e.trap_ovr(0x9B9E, key)
    out = []
    for _ in range(n):
        k = rnd.randint(1, 5)
        cs = [round_creature(rnd, kinds, 0 if j < k - 1 else rnd.randrange(2)) for j in range(k)]
        for c in cs:
            c['effects'] = []
        r0 = bytearray.fromhex(cs[0]['record'])
        r0[0x10D] = 1 if rnd.random() < 0.92 else 0
        r0[0xC7] = rnd.choice([0, 0, 1, 3])
        r0[0x96] = rnd.choice([0, 0, 1, 5, 0x80])
        r0[0x17:0x2C] = bytes(rnd.choice([0, 0, 0, 0, 5]) for _ in range(21))
        cs[0]['record'] = r0.hex()
        ptrs = o.build(cs)
        o.ptrs = ptrs
        for p in ptrs:
            o.set_equipment(p)
        combats = []
        for j, p in enumerate(ptrs):
            b = bytearray(0x16)
            b[0] = 0  # (a begun spell is cast through 0x27C38: the cast oracles)
            b[1] = rnd.choice([0, 1])
            b[3] = rnd.choice([5, 10, 20])
            b[6] = rnd.choice([0, 6, 12])
            b[0x11] = rnd.choice([0, 0, 1])
            e.wb(o.combat(p), bytes(b))
            combats.append(bytes(b).hex())
        zone0 = e.alloc(0x800)
        e.set_dsptr(0x49D2, zone0)
        nomagic = rnd.choice([0, 0, 0, 1])
        e.wb(o.lin(zone0) + 0x1CA, struct.pack('<H', nomagic))
        quickmagic = rnd.choice([0, 1])
        e.set_dsb(0x6E30, quickmagic)
        e.set_dsb(0x49F3, 5)
        st.update(rnd=random.Random(rnd.getrandbits(32)), log=[], menus=0, subs=0)
        e.call(MENU, list(ptrs[0]))
        out.append({'creatures': cs, 'combat': combats, 'noMagic': nomagic, 'quickMagic': quickmagic,
                    'log': list(st['log']), 'quickMagicAfter': e.dsb(0x6E30),
                    'after': [o.read_creature(p)['record'] for p in ptrs],
                    'afterCombat': [o.read_combat(p) for p in ptrs]})
    return out


def main(argv):
    if len(argv) != 3:
        print(__doc__)
        return 2
    o = FightOracle(argv[1])
    out = {'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/por_fight_oracle.py)',
           'items_5582': o.base.hex()}
    out['fight'] = fight_cases(o, random.Random(0x9881), int(os.environ.get("FIGHT_N", 300)))
    out['quick'] = quick_cases(o, random.Random(0xAA32), 200)
    out['bandage'] = bandage_cases(o, random.Random(0xA806), 300)
    out['hits'] = hits_cases(o, random.Random(0x2BB39), 400)
    out['campPick'] = camp_pick_cases(o, random.Random(0x27AA9), 400)
    out['done'] = done_cases(o, random.Random(0xA64C), 400)
    out['menu'] = menu_cases(FightOracle(argv[1]), random.Random(0x9B21), 400)
    with open(argv[2], 'w') as f:
        json.dump(out, f, separators=(',', ':'))
    print(', '.join('%s %d' % (k, len(v)) for k, v in out.items() if isinstance(v, list)))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
