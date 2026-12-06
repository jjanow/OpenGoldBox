#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the fight's Aim (unit tpov_008d) run by the program itself (por_emu.py, unicorn) on
made-up records and combat maps, for GoldBox.Core's CotabAimProgramTests (docs/re/cotab-fight.md "Aim").

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_aim_oracle.py GAMEDIR OUT.json [N]

OUT.json gets the cases of seeds 0xA131-3; OUT-extra.json (beside it) those of seeds 0xA134-6, the same three kinds
with creatures off screen (the in-view test tpov_0121:0761 answers 0 for the creatures of "offscreen"; logged
[off, creature]), the attack oracle's scripted knock-out of the aimer (a hit's trigger 2 / 3) and revival of creature 1
(trigger 0x0D), mostly attacks, and keys that take Target more often.

The world, the records, the items, the scripted trigger dispatcher and the traps are cotab_attack_oracle.py's (its
"attack" kind: the whole attack runs as it is). Kinds, N cases each (creature 0 aims):
- target: tpov_008d:31d8 (creature, target, attack mode 1, var done, var result) on any other creature, in or out of
  range: the ally check :2f1f, the sweep :0f3d, the note :194d, the ammunition tests and the attack :19db as they are.
- walk: tpov_008d:3395 (creature, start, range, attack mode, square mode, creature target, var done, var result),
  the cursor walk, started on any creature; some cases have a party member's body (ground 0x1F, the list DS:6E6C).
- aim: tpov_008d:3b25 (creature, range, attack mode, square mode, creature target, var done, var result) whole: the
  candidate list :388f / :3932, the Aim menu :3027, Target and the walk.
Scripted: the menu routine tpov_0104:03d8 answers as the routine can (docs/re/cotab-fight.md "The menu routine"): the
hotkey of a word on the line it was given, space, Escape (0), or an extended key (a cursor scan code, or another one);
it sets DS:72AF and its var byte. The yes / no question tpov_0104:11e4 (the ally question) answers Y or N. Each menu
call is logged: [aim, the creature on the panel, the "Range = n" printed (-1 none), Target on the line, key, extended]
or [walk, x, y, the creature on the panel (-1 none), range, Target on the line, key, extended]; the question as
[ask, answer]; the cursor box's flight tpov_00ed:1aa4 between two different squares as [fly, x, y, x, y]. The panel
tpov_00ed:0a2d, the clears root:17fd / tpov_00ed:1924, the print root:5029 and the redraws only draw.
Out: as the attack kind's (records, combat records, cells, items, effects, DS cells, RandSeed after), and done, the
result (creature, x, y), the arena's cursor byte +4, the "attacked allies" word.
The output goes in tests/fixtures-private/cotab (aim-oracle.json, aim-oracle-extra.json).
"""
import json
import os
import random
import struct
import sys

from unicorn.x86_const import UC_X86_REG_BP, UC_X86_REG_SS

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import cotab_attack_oracle as at  # noqa: E402

TARGET, WALK, AIM = 0x16540, 0x166FD, 0x16E8D
AIM_MENU = (0x3027, 0x31D8)            # the Aim menu's code, unit offsets (the menu routine's caller)
MENU_READ, YESNO = 0x3C465, 0x3D271
CLEAR_1924, FLY, REDRAW_CELL, DRAW_1356 = 0x38FC9, 0x39149, 0x40358, 0x41392
EXTENDED, BODY_LIST, ALLIES = 0x72AF, 0x6E6C, 0x666
SCANS = [0x48, 0x49, 0x4D, 0x51, 0x50, 0x4F, 0x4B, 0x47]   # directions 0-7 (north, clockwise)
DX = [0, 1, 1, 1, 0, -1, -1, -1]
DY = [-1, -1, 0, 1, 1, 1, 0, -1]
MAX_MENUS = 16


class AimOracle(at.Oracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        self.shown, self.range_shown, self.menus, self.rng = -1, -1, 0, None
        self.goal = None
        self.max_menus = MAX_MENUS

        def panel(em):
            self.shown = self.index.get(em.arg(2), -1) if em.arg(0) == 0 else -1
            em.pop_ret(4)
        e.trap_ovr(at.PANEL, panel)

        def clear(em):
            if em.arg(0) == 0x15:      # the panel's rows: no creature under the cursor
                self.shown = -1
            else:                      # row 0x17: no "Range = n"
                self.range_shown = -1
            em.pop_ret(8)
        e.trap_start(0, 0x17FD, clear)

        def text(em):
            for k in (8, 0):
                sg, off = em.arg(k + 2), em.arg(k)
                s = em.rb(sg * 16 + off + 1, em.rb(sg * 16 + off)[0])
                if s.startswith(b'Range = '):
                    self.range_shown = int(s[8:].split()[0])
                    break
            em.pop_ret(12)
        e.trap_start(0, 0x5029, text)

        def menu(em):
            sg, off = em.arg(16), em.arg(14)
            line = em.rb(sg * 16 + off + 1, em.rb(sg * 16 + off)[0]).decode('latin-1')
            ip = struct.unpack('<H', em.rb(em.stack(), 2))[0]
            offered = int('Target' in line)
            self.menus += 1
            if AIM_MENU[0] <= ip < AIM_MENU[1]:
                key, ext = self.aim_key(offered)
                self.log.append(['aim', self.shown, self.range_shown, offered, key, ext])
            else:
                bp = em.uc.reg_read(UC_X86_REG_SS) * 16 + em.uc.reg_read(UC_X86_REG_BP)
                x, y = em.rb(bp - 0x33)[0], em.rb(bp - 0x34)[0]
                key, ext = self.walk_key(offered, x, y)
                self.log.append(['walk', x, y, self.shown, self.range_shown, offered, key, ext])
            em.wb(em.arg(2) * 16 + em.arg(0), [ext])
            em.set_dsb(EXTENDED, ext)
            em.pop_ret(22, key)
        e.trap_ovr(MENU_READ, menu)

        def yesno(em):
            a = self.rng.choice('YYN')
            self.log.append(['ask', a])
            em.pop_ret(10, ord(a))
        e.trap_ovr(YESNO, yesno)

        def in_view(em):
            # the "extra" cases: the creatures of self.offscreen are off screen (tpov_0121:0761 answers 0 for them)
            c = self.index.get(em.arg(4), -1) if em.arg(2) == 0 else -1
            seen = 0 if c in self.offscreen else 1
            self.log.append(['view', c, em.arg(0) & 0xFF])
            if not seen:
                self.log.append(['off', c])
            em.pop_ret(6, seen)
        self.offscreen = set()
        self.eager = False
        e.trap_ovr(at.IN_VIEW, in_view)

        def fly(em):
            # (from x, from y, to x, to y, 1, 0): Ghidra's first parameter is the last pushed
            sq = [em.arg(k) & 0xFF for k in (10, 8, 6, 4)]
            if sq[:2] != sq[2:] and self.menus > 0:
                self.log.append(['fly'] + sq)
            em.pop_ret(12)
        e.trap_ovr(FLY, fly)
        for a, n in ((CLEAR_1924, 8), (REDRAW_CELL, 4), (DRAW_1356, 8)):
            e.trap_ovr(a, Emu.ret(n))
        e.trap_start(0, 0x6952, Emu.ret(0))

    # ---- the scripted keys ----
    def aim_key(self, offered):
        r = self.rng
        if self.menus >= self.max_menus:
            return ord('E'), 0
        if self.eager and offered and r.random() < 0.6:
            return ord('T'), 0
        x = r.random()
        if x < 0.28:
            return ord('N'), 0
        if x < 0.44:
            return ord('P'), 0
        if x < 0.66:
            return (ord('T'), 0) if offered else (ord('N'), 0)
        if x < 0.76:
            return ord('M'), 0
        if x < 0.84:
            return r.choice(SCANS), 1
        if x < 0.88:
            return ord('C'), 0
        if x < 0.91:
            return r.choice([(0x20, 0), (0x20, 1), (0x37, 1), (0x3B, 1), (0x54, 1), (0x32, 1)])
        return r.choice([(ord('E'), 0), (0, 0)])

    def walk_key(self, offered, x, y):
        r = self.rng
        if self.menus >= self.max_menus:
            return ord('E'), 0
        v = r.random()
        if offered and (v < 0.3 or self.eager and r.random() < 0.5):
            return ord('T'), 0
        if v < 0.82:
            if self.goal and r.random() < 0.75:
                gx, gy = self.goal
                want = (gx > x) - (gx < x), (gy > y) - (gy < y)
                for d in range(8):
                    if (DX[d], DY[d]) == want:
                        return SCANS[d], 1
                self.goal = r.choice(self.goals)
            return r.choice(SCANS), 1
        if v < 0.87:
            return ord('C'), 0
        if v < 0.91:
            return r.choice([(0x20, 0), (0x20, 1), (0x37, 1), (0x3B, 1), (0x43, 1)])
        if v < 0.93:
            return 0x54, 1             # Shift-F1's scan code: the walk does not look at the extended flag
        return r.choice([(ord('E'), 0), (0, 0)])


def build(o, rng, kind, body=False, extra=False):
    """The attack kind's set-up; creature 0 aims. Returns case, recs, combats, ptrs."""
    e = o.e
    spread = rng.choice([1, 2, 4, 7])
    case, recs, combats = at.common(o, rng, kind, far=rng.random() < 0.4, spread=spread, most=8)
    n = len(recs)
    recs[0][0x198] = rng.choice([0, 0, 0, 0, 1])
    for r in recs[1:]:
        r[0x196] = rng.choice([1] * 9 + [0])
    its, _widx, _ = at.items_for(o, rng, recs[0], None)
    places = at.case_places(case)
    cells = bytearray(bytes.fromhex(case['cells']))
    if rng.random() < 0.35:            # a wall near the aimer: lines that do not get through
        (ax, ay, _s) = places[0]
        taken = {(p[0], p[1]) for p in places}
        for _ in range(rng.randint(1, 5)):
            wx, wy = ax + rng.randint(-2, 2), ay + rng.randint(-2, 2)
            if (wx, wy) not in taken and 0 <= wx < 50 and 0 <= wy < 25:
                cells[wy * 50 + wx] = rng.choice([0, 0, 1, 5, 0x1C])
    bodies = []
    if body and n > 2:
        b = rng.randrange(1, n)
        x, y, _s = places[b]
        places[b] = (x, y, 0)
        recs[b][0x195] = rng.choice([3, 4, 5, 6])
        recs[b][0x196] = 0
        recs[b][0x197] = rng.choice([0, 0, recs[0][0x197]])
        combats[b][0x13] = 0
        if rng.random() < 0.85:
            cells[y * 50 + x] = 0x1F
        bodies.append([b, x, y, 23])
    case['places'] = [list(p) for p in places]
    case['cells'] = bytes(cells).hex()
    e.wb(at.lin(o.arena) + 7, cells)
    ptrs = at.write_world(o, places, recs, combats)
    at.write_items(o, its, recs, ptrs)
    case.update(at.setup_ds(o, rng, recs))
    e.set_dsb(at.BODIES, len(bodies))
    for i, (b, x, y, t) in enumerate(bodies, 1):
        e.wb(e.ds(BODY_LIST + 7 * i), at.ptrb(ptrs[b][0]) + bytes([x, y, t]))
    case['bodies'] = bodies
    case['dsBefore']['%04X' % at.BODIES] = len(bodies)
    at.finish(o, case, recs, combats, ptrs)
    case['items'] = [bytes(x).hex() for x in its]
    o.state['view'] = 1
    o.state['knock'] = o.state['revive'] = False
    o.offscreen = set()
    o.eager = extra
    case.update({'view': 1, 'knock': False, 'revive': False})
    if extra:
        # the attack oracle's scripted handlers (a hit's trigger 2 / 3 takes the aimer out of play, trigger 0x0D puts
        # creature 1 back in play) and creatures off screen
        o.state['knock'] = rng.random() < 0.5
        o.state['revive'] = rng.random() < 0.5
        x = rng.random()
        o.offscreen = set(range(1, n)) if x < 0.3 else {i for i in range(n) if rng.random() < 0.5} if x < 0.85 else set()
        case.update({'knock': o.state['knock'], 'revive': o.state['revive'], 'offscreen': sorted(o.offscreen)})
    if rng.random() < 0.3:
        case['blocks'] = o.state['blocks'] = at.blocks_for(rng, n, 0)
    e.set_dsptr(at.CURRENT, ptrs[0][0])
    e.wb(at.lin(o.view) + ALLIES, [0, 0])
    o.shown, o.range_shown, o.menus, o.rng = -1, -1, 0, rng
    o.goals = [(p[0], p[1]) for p in places]
    o.goal = rng.choice(o.goals)
    o.max_menus = MAX_MENUS
    if kind == 'walk' and rng.random() < 0.15:   # a long walk to the arena's edge or corner
        ax, ay, _s = places[0]
        o.goal = rng.choice([(0, ay), (49, ay), (ax, 0), (ax, 24), (0, 0), (49, 24), (0, 24), (49, 0)])
        o.max_menus = 70
    return case, recs, combats, ptrs


def outs(o):
    e = o.e
    done, result = e.alloc(2), e.alloc(8)
    e.wb(at.lin(done), [0xEE])
    e.wb(at.lin(result), [0xEE] * 7)
    return done, result


def finish(o, case, recs, combats, ptrs, done, result):
    e = o.e
    r = e.rb(at.lin(result), 7)
    off, seg = struct.unpack('<HH', r[:4])
    who = -1 if (off, seg) == (0, 0) else o.index.get(seg, -2) if off == 0 else -2
    case.update({'done': e.rb(at.lin(done), 1)[0], 'result': [who, r[4], r[5]],
                 'cursor': e.rb(at.lin(o.arena) + 4, 1)[0],
                 'attackedAllies': struct.unpack('<H', e.rb(at.lin(o.view) + ALLIES, 2))[0],
                 'itemsAfter': at.item_list(o, ptrs[0][0])})
    after_ptrs = at.item_ptrs(o, ptrs[0][0])
    case['readied'] = []
    for k in range(13):
        q = struct.unpack('<HH', e.rb(at.lin(ptrs[0][0]) + 0x151 + 4 * k, 4))
        q = (q[1], q[0])
        case['readied'].append(-1 if q == (0, 0) else after_ptrs.index(q) if q in after_ptrs else -2)
    tp = e.dsptr(at.TREASURE)
    case['treasure'] = e.rb(at.lin(tp), at.ITEM).hex() if tp != (0, 0) else None
    case['thrownSet'] = e.dsptr(at.THROWN) != (0, 0)
    at.after(o, case, recs, combats, ptrs)
    return case


def target_case(o, rng, extra=False):
    case, recs, combats, ptrs = build(o, rng, 'target', extra=extra)
    t = 1 if rng.random() < 0.5 else rng.randrange(1, len(ptrs))   # creature 1 is mostly an enemy
    done, result = outs(o)
    a, d = ptrs[0][0], ptrs[t][0]
    o.e.call(TARGET, [a[0], a[1], d[0], d[1], 1, done[0], done[1], result[0], result[1]])
    case['target'] = t
    return finish(o, case, recs, combats, ptrs, done, result)


def modes(rng, extra=False):
    """(range, attack mode, square mode, creature target): the turn menu's (0xFF, 1, 0, 1) and the cast's."""
    x = rng.random()
    if extra and x < 0.8:              # the extra cases: mostly attacks, most with a long reach
        return rng.choice([0xFF, 5, 0x7F, 0x7F]), 1, 0, 1
    if x < 0.45:
        return rng.choice([0xFF, 0xFF, 1, 2, 5, 0x7F]), 1, 0, 1
    if x < 0.5:
        return 0xFF, 1, 0, 0
    return (rng.choice([0, 1, 2, 3, 6, 12, 0x7F, 0xFF]), 0, rng.choice([0, 1]), rng.choice([1, 1, 1, 0]))


def walk_case(o, rng, extra=False):
    case, recs, combats, ptrs = build(o, rng, 'walk', body=rng.random() < 0.25, extra=extra)
    places = at.case_places(case)
    start = rng.choice([i for i, p in enumerate(places) if p[2] != 0])
    rg, attack, square, takes = modes(rng, extra)
    if rg in (0, 0xFF):                # Aim has made these 1 before it calls the walk
        rg = 1 if not attack else rng.choice([1, 3, 8])
    done, result = outs(o)
    a, s = ptrs[0][0], ptrs[start][0]
    o.e.call(WALK, [a[0], a[1], s[0], s[1], rg, attack, square, takes, done[0], done[1], result[0], result[1]])
    case.update({'start': start, 'range': rg, 'attack': attack, 'square': square, 'takes': takes})
    return finish(o, case, recs, combats, ptrs, done, result)


def aim_case(o, rng, extra=False):
    case, recs, combats, ptrs = build(o, rng, 'aim', body=rng.random() < 0.1, extra=extra)
    rg, attack, square, takes = modes(rng, extra)
    done, result = outs(o)
    a = ptrs[0][0]
    o.e.call(AIM, [a[0], a[1], rg, attack, square, takes, done[0], done[1], result[0], result[1]])
    case.update({'range': rg, 'attack': attack, 'square': square, 'takes': takes})
    return finish(o, case, recs, combats, ptrs, done, result)


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 400
    o = AimOracle(gamedir)
    cases = []
    for fn, seed in ((target_case, 0xA131), (walk_case, 0xA132), (aim_case, 0xA133)):
        rng = random.Random(seed)
        cases += [fn(o, rng) for _ in range(count)]
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, separators=(',', ':'))
    base = len(cases)
    # the extra cases (s125): off-screen creatures, the scripted knock-out of the aimer and revival of creature 1
    for fn, seed in ((target_case, 0xA134), (walk_case, 0xA135), (aim_case, 0xA136)):
        rng = random.Random(seed)
        cases += [fn(o, rng, extra=True) for _ in range(count)]
    with open(out[:-5] + '-extra.json', 'w') as f:
        json.dump({'cases': cases[base:]}, f, separators=(',', ':'))
    for k in ('target', 'walk', 'aim'):
        cs = [c for c in cases if c['kind'] == k]
        menus = sum(1 for c in cs for x in c['log'] if x[0] in ('aim', 'walk'))
        ex = [c for c in cs if 'offscreen' in c]
        print('%s: %d cases, %d done, %d menus, %d questions, %d attacks; extra %d: %d knocked out, %d revived, '
              '%d turns off screen' % (
            k, len(cs), sum(1 for c in cs if c['done'] == 1), menus,
            sum(1 for c in cs for x in c['log'] if x[0] == 'ask'),
            sum(1 for c in cs if any(x[0] == 'trig' and x[2] in (2, 3, 5) for x in c['log'])), len(ex),
            sum(1 for c in ex if ['out', 0] in c['log']), sum(1 for c in ex if ['in', 1] in c['log']),
            sum(1 for c in ex for x in c['log'] if x[0] == 'off')))


if __name__ == '__main__':
    main()
