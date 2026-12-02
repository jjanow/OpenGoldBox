#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the monster AI's decision routines (overlay unit tpov_005a) run by the program itself
(por_emu.py, unicorn) on made-up records and combat maps, for GoldBox.Core's CotabAiProgramTests
(docs/re/cotab-fight.md "The monster AI").

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_ai_oracle.py GAMEDIR OUT.json [N]

Every case has made-up 0x1A6-byte records (combat record pointer +0x18D) placed on a combat map: the arena (pointer
DS:6EAC, 50 x 25 cells from +7) with random terrain (0, 0x1C, 0x1E and costly terrain mixed in), the slot table
(DS:66BD + 4k: x, y, -, size; the count DS:66C0), the creature pointers DS:6D4F + 4k and the cell grid DS:6871 built by
the program's own tpov_0121:03e7. RandSeed (DS:47F0) is random. Kinds:
- probe: tpov_0121:0d04 (OVR 0x40D40) for a creature and a direction 0..8: slot, terrain and the 0x1E / 0x1C flags.
- dir: tpov_008d:29bc (OVR 0x15D24), the direction from the creature to another (or to nil).
- step: tpov_005a:073b (OVR 0xC176), the step test, with the probe as it is, the effect search tpov_00ed:2345 trapped
  (it answers from the case's effect list, logged) and the effect dispatcher tpov_00e3:0414 trapped (no effects); the
  saving throw tpov_00e3:12f1 and the dice run as they are.
- area: tpov_005a:02af (OVR 0xBCEA), the spell area test, with the target list builder tpov_011c:08d8 trapped to give
  the case's list (DS:6EB0 count, slots at DS:6EAE + 3k); the current creature DS:6520; the saves run.
- undead: tpov_005a:024b (OVR 0xBC86) with the target test tpov_008d:1433 trapped (scripted answer) and the turning
  tpov_008d:1228 trapped (logged).
- move: tpov_005a:09d1 (OVR 0xC40C), one AI step, with the key check :1269 (no key), the finish :11f7, the flee
  tpov_008d:0d1b, the target search tpov_008d:3e44, the end of actions tpov_00ed:27e4, the view test tpov_0121:0761
  (not in view), the facing tpov_0121:0b3f, the free attacks tpov_008d:0954, the move tpov_008d:0748, tpov_00e3:0e47
  and the prompt's printer root:5029 trapped and logged; the step test, the probe, the dice and the direction
  tpov_008d:29bc run as they are. DS:4808 / 4809 (last direction, blocks) set per case.
- cast: tpov_005a:060b (OVR 0xC046), the spell choice, with the should-cast test :03b1 trapped (it accepts the case's
  spells, logged) and the cast tpov_008d:276d trapped (logged, scripted result); DS:75F4 quick magic, the team counts
  DS:6FAA.
Out: what each routine returns, the bytes it changed, the logged calls and RandSeed after. The records are made up
here; the output goes in tests/fixtures-private/cotab.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC, COMBAT = 0x1A6, 0x40
PROBE, CAN_STEP, AREA, UNDEAD, MOVE, CAST = 0x40D40, 0xC176, 0xBCEA, 0xBC86, 0xC40C, 0xC046
REBUILD = 0x40423                    # tpov_0121:03e7 (PoR 0x30ADA)
DISPATCH, HAS_EFFECT, TARGET_LIST = 0x35436, 0x399EA, 0x3FD5D
UNDEAD_TARGET, TURN = 0x1479B, 0x14590
KEY, FINISH, FLEE, ACQUIRE, END_ACTIONS = 0xCCA4, 0xCC32, 0x14083, 0x171AC, 0x39E89
IN_VIEW, FACE, FREE_ATTACKS, MOVE_ONE, AFTER_STEP = 0x4079D, 0x40B7B, 0x13CBC, 0x13AB0, 0x35E69
SHOULD_CAST, CAST_AUTO = 0xBDEC, 0x15AD5
DIRECTION = 0x15D24                  # tpov_008d:29bc (target, creature)
PRINT = (0, 0x5029)
SEED = 0x47F0
ARENA_PTR, SLOTS, PTRS, GRID, CURRENT, HEAD = 0x6EAC, 0x66BD, 0x6D4F, 0x6871, 0x6520, 0x6524
TERRAINS = [23] * 14 + [0, 0x1C, 0x1C, 0x1E, 0x1E, 1, 5, 10, 26, 27, 30, 31, 36, 40, 50, 56, 60, 62, 64, 65,
            0x3B, 0x3C, 0x40]
EFFECTS = [0x20, 0x1E, 0x6F, 0x7D, 0x81, 0x3F, 0x85, 0x33]


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else b'\0\0\0\0'


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        with open(find(gamedir, 'ITEMS'), 'rb') as f:
            items = f.read()[2:2 + 16 * 128]
        self.armour = [t for t in range(1, 128) if items[16 * t] == 2]
        self.e = e = Emu(exe, ovr)
        self.log = []
        self.state = {}
        e.trap_ovr(DISPATCH, Emu.ret(6))

        def has_effect(em):
            eid = em.arg(4) & 0xFF
            self.log.append(['has', eid])
            em.pop_ret(10, 1 if eid in self.state.get('effects', ()) else 0)
        e.trap_ovr(HAS_EFFECT, has_effect)

        def target_list(em):
            sl = self.state['list']
            e.set_dsb(0x6EB0, len(sl))
            for k, s in enumerate(sl, 1):
                e.set_dsb(0x6EAE + 3 * k, s)
            em.pop_ret(14)
        e.trap_ovr(TARGET_LIST, target_list)

        def logged(name, nbytes, ax=None, arg=None):
            def f(em):
                entry = [name] if arg is None else [name, em.arg(arg) & 0xFF]
                self.log.append(entry)
                em.pop_ret(nbytes, self.state.get(name, ax) if ax is not None or name in self.state else ax)
            return f
        e.trap_ovr(UNDEAD_TARGET, logged('undeadTarget', 8, 0))
        e.trap_ovr(TURN, logged('turn', 4, 0))
        e.trap_ovr(KEY, Emu.ret(4, 0))
        e.trap_ovr(FINISH, logged('finish', 4, 1))
        e.trap_ovr(FLEE, logged('flee', 4, 1))
        e.trap_ovr(ACQUIRE, logged('acquire', 10, 0))
        e.trap_ovr(END_ACTIONS, logged('end', 4, 1))
        e.trap_ovr(IN_VIEW, Emu.ret(6, 0))
        e.trap_ovr(FACE, logged('face', 10, 0, arg=4))
        e.trap_ovr(FREE_ATTACKS, logged('freeAttacks', 6, 0, arg=0))
        e.trap_ovr(MOVE_ONE, logged('move', 6, 0, arg=0))
        e.trap_ovr(AFTER_STEP, logged('after', 6, 0, arg=0))
        e.trap_start(*PRINT, Emu.ret(12))

        def should_cast(em):
            # :03b1(c far, spell, priority): Ghidra's param_1 = priority (pushed last), param_2 = spell
            pr, sp = em.arg(0) & 0xFF, em.arg(2) & 0xFF
            self.log.append(['should', sp, pr])
            em.pop_ret(8, 1 if sp in self.state['accept'] else 0)
        e.trap_ovr(SHOULD_CAST, should_cast)

        def cast_auto(em):
            res = em.arg(2) * 16 + em.arg(0)
            self.log.append(['cast', em.arg(6) & 0xFF, em.arg(4) & 0xFF])
            e.wb(res, [self.state['castResult']])
            em.pop_ret(8)
        e.trap_ovr(CAST_AUTO, cast_auto)

    def fresh(self, rng):
        e = self.e
        e.reset_heap()
        self.arena = e.alloc(0x4E9)
        e.set_dsptr(ARENA_PTR, self.arena)
        seed = rng.randrange(2 ** 32)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        self.log.clear()
        self.state.clear()
        return seed

    def seed(self):
        return self.e.dsw(SEED) | self.e.dsw(SEED + 2) << 16

    def world(self, rng, n, centre_size=1, special=0.0):
        """n creatures around a centre; returns (cells, records, combat records, places, pointers)."""
        e = self.e
        obst = rng.choice([0.05, 0.2, 0.5])
        cells = bytearray(rng.choice(TERRAINS) if rng.random() < obst else 23 for _ in range(1250))
        if rng.random() < 0.3:  # the creature near an edge
            cx, cy = rng.choice([0, 1, 48, 49, rng.randrange(50)]), rng.choice([0, 1, 23, 24, rng.randrange(25)])
        else:
            cx, cy = rng.randrange(2, 48), rng.randrange(2, 23)
        for yy in range(max(0, cy - 3), min(25, cy + 4)):
            for xx in range(max(0, cx - 3), min(50, cx + 4)):
                if rng.random() < special:
                    cells[yy * 50 + xx] = rng.choice([0x1C, 0x1E])
        places = [(cx, cy, centre_size)]
        taken = {(cx, cy)}
        for _ in range(n - 1):
            for _t in range(100):
                x, y = cx + rng.randint(-2, 2), cy + rng.randint(-2, 2)
                if 0 <= x < 50 and 0 <= y < 25 and (x, y) not in taken:
                    break
            taken.add((x, y))
            # a footprint past the arena's last row or column would write past the cell grid DS:6871 (into the
            # pointer table DS:6D4F): the program never places one there, so neither do the cases
            big = rng.random() >= 0.85 and x < 49 and y < 24
            places.append((x, y, rng.choice([2, 3, 4]) if big else 1))
        e.wb(lin(self.arena) + 7, cells)
        recs, combats, ptrs = [], [], []
        for _ in places:
            r = bytearray(rng.randrange(256) for _ in range(REC))
            c = bytearray(COMBAT)
            recs.append(r)
            combats.append(c)
            ptrs.append((e.alloc(REC), e.alloc(COMBAT)))
        for k, ((x, y, size), (rp, _cp)) in enumerate(zip(places, ptrs), 1):
            e.wb(e.ds(SLOTS + 4 * k), [x & 0xFF, y & 0xFF, k, size])
            e.wb(e.ds(PTRS + 4 * k), ptrb(rp))
        e.set_dsb(SLOTS + 3, len(places) + 1)
        e.wb(e.ds(SLOTS + 4 * (len(places) + 1)), [0, 0, 0, 0])
        e.wb(e.ds(PTRS + 4 * (len(places) + 1)), b'\0\0\0\0')
        return cells, recs, combats, places, ptrs

    def write(self, recs, combats, ptrs):
        e = self.e
        for i, (r, c, (rp, cp)) in enumerate(zip(recs, combats, ptrs)):
            r = bytearray(r)
            r[0x189:0x18D] = ptrb(ptrs[i + 1][0] if i + 1 < len(ptrs) else None)
            r[0x18D:0x191] = ptrb(cp)
            r[0xF2:0xF6] = b'\0\0\0\0'   # no effect list (the search is trapped)
            r[0x14D:0x151] = b'\0\0\0\0'  # no item list
            recs[i][:] = r
            e.wb(lin(rp), r)
            e.wb(lin(cp), c)
        e.set_dsptr(HEAD, ptrs[0][0])
        e.call(REBUILD)

    def rec(self, ptrs, i):
        return self.e.rb(lin(ptrs[i][0]), REC)

    def combat(self, ptrs, i):
        return self.e.rb(lin(ptrs[i][1]), COMBAT)


def creature_bytes(rng, r, c):
    r[0x196] = rng.choice([1, 1, 1, 0])
    r[0x197] = rng.choice([0, 1, 1, 2])
    r[0x186] = rng.choice([0, 0, rng.randrange(256)])
    for k in range(5):
        r[0xDF + k] = rng.choice([rng.randrange(2, 21), rng.randrange(256)])
    r[0xE5] = rng.choice([rng.randrange(0, 12), rng.randrange(256)])
    c[0x06] = rng.choice([0, 1, 2, 3, 6, 9, 12, rng.randrange(256)])
    c[0x10] = rng.choice([0, 0, 0, 1])
    c[0x15] = rng.randrange(1, 7)


def common(o, rng, kind, n, special=0.0):
    seed = o.fresh(rng)
    cells, recs, combats, places, ptrs = o.world(rng, n, special=special)
    for r, c in zip(recs, combats):
        creature_bytes(rng, r, c)
    if special:
        combats[0][0x06] = rng.choice([6, 9, 12, 20, 40, rng.randrange(256)])
    return {'kind': kind, 'seed': seed, 'cells': bytes(cells).hex(), 'places': [list(p) for p in places]}, \
        recs, combats, ptrs


def finish_case(o, case, recs, combats, ptrs):
    case['records'] = [bytes(r).hex() for r in recs]
    case['combats'] = [bytes(c).hex() for c in combats]


def after(o, case, recs, combats, ptrs):
    case['recordsAfter'] = {str(i): o.rec(ptrs, i).hex() for i in range(len(ptrs)) if o.rec(ptrs, i) != bytes(recs[i])}
    case['combatsAfter'] = {str(i): o.combat(ptrs, i).hex() for i in range(len(ptrs))
                            if o.combat(ptrs, i) != bytes(combats[i])}
    case['log'] = [list(x) for x in o.log]
    case['seedAfter'] = o.seed()


def probe_case(o, rng):
    case, recs, combats, ptrs = common(o, rng, 'probe', rng.randint(1, 8))
    o.write(recs, combats, ptrs)
    finish_case(o, case, recs, combats, ptrs)
    e = o.e
    out = e.alloc(4)
    d = rng.randrange(9)
    p, s = lin(out), out[0]
    e.call(PROBE, [ptrs[0][0][0], ptrs[0][0][1], d, s, 0, s, 1, s, 2, s, 3])
    case['dir'] = d
    case['result'] = list(e.rb(p, 4))   # slot, terrain, 0x1E, 0x1C
    after(o, case, recs, combats, ptrs)
    return case


def dir_case(o, rng):
    case, recs, combats, ptrs = common(o, rng, 'dir', rng.randint(2, 6))
    o.write(recs, combats, ptrs)
    finish_case(o, case, recs, combats, ptrs)
    t = rng.randrange(len(ptrs) + 1)  # len(ptrs): a nil target
    tp = ptrs[t][0] if t < len(ptrs) else (0, 0)
    al = o.e.call(DIRECTION, [ptrs[0][0][0], ptrs[0][0][1], tp[0], tp[1]])[0] & 0xFF
    case.update({'target': t if t < len(ptrs) else -1, 'result': al})
    after(o, case, recs, combats, ptrs)
    return case


def step_case(o, rng):
    case, recs, combats, ptrs = common(o, rng, 'step', rng.randint(1, 6), special=rng.choice([0.0, 0.4, 0.8]))
    effects = [x for x in EFFECTS if rng.random() < 0.1]
    o.state['effects'] = effects
    case['effects'] = effects
    o.write(recs, combats, ptrs)
    finish_case(o, case, recs, combats, ptrs)
    e = o.e
    edge = e.alloc(2)
    e.wb(lin(edge), [0xEE])
    attempt, base = rng.randint(1, 5), rng.randrange(8)
    al = e.call(CAN_STEP, [ptrs[0][0][0], ptrs[0][0][1], attempt, base, edge[0], edge[1]])[0] & 0xFF
    case.update({'attempt': attempt, 'base': base, 'result': al, 'edge': e.rb(lin(edge), 1)[0]})
    after(o, case, recs, combats, ptrs)
    return case


def area_case(o, rng):
    case, recs, combats, ptrs = common(o, rng, 'area', rng.randint(2, 8))
    o.write(recs, combats, ptrs)
    finish_case(o, case, recs, combats, ptrs)
    e = o.e
    n = len(ptrs)
    sl = [rng.randrange(1, n + 1) for _ in range(rng.randint(0, 6))]
    o.state['list'] = sl
    cur = rng.randrange(n)
    e.set_dsptr(CURRENT, ptrs[cur][0])
    spell = rng.randrange(1, 101)
    al = e.call(AREA, [rng.randrange(50), rng.randrange(25), spell, 0xFFEE])[0] & 0xFF
    case.update({'list': sl, 'current': cur, 'spell': spell, 'result': al})
    after(o, case, recs, combats, ptrs)
    return case


def undead_case(o, rng):
    case, recs, combats, ptrs = common(o, rng, 'undead', 1)
    r, c = recs[0], combats[0]
    c[0x11] = rng.choice([0, 0, 1])
    r[0x109] = rng.choice([0, 0, rng.randrange(1, 12), rng.randrange(128, 256)])
    r[0xE6] = rng.choice([0, rng.randrange(1, 12), rng.randrange(256)])
    r[0x111] = rng.choice([0, rng.randrange(1, 12), rng.randrange(256)])
    o.write(recs, combats, ptrs)
    finish_case(o, case, recs, combats, ptrs)
    o.state['undeadTarget'] = rng.choice([0, 1])
    al = o.e.call(UNDEAD, [ptrs[0][0][0], ptrs[0][0][1]])[0] & 0xFF
    case.update({'target': o.state['undeadTarget'], 'result': al})
    after(o, case, recs, combats, ptrs)
    return case


def move_case(o, rng):
    case, recs, combats, ptrs = common(o, rng, 'move', rng.randint(1, 6), special=rng.choice([0.0, 0.0, 0.3]))
    r, c = recs[0], combats[0]
    effects = [x for x in EFFECTS if rng.random() < 0.08]
    o.state['effects'] = effects
    case['effects'] = effects
    r[0xF7] = rng.choice([0, 0x10, 0x80, 0x80 + rng.randrange(0x80)])
    r[0x75] = rng.choice([5, 5, rng.randrange(8)])
    armour = rng.choice(o.armour) if o.armour and rng.random() < 0.4 else 0
    r[0x159:0x15D] = b'\x01\x00\x00\x00' if armour else b'\0\0\0\0'
    case['armour'] = armour
    c[0x03] = rng.choice([0, 1, 5, 19, 20, rng.randrange(256)])
    c[0x06] = rng.choice([0, 1, 2, 4, 6, 8, 12, rng.randrange(256)])
    c[0x14] = rng.choice([0, 0, 1])
    target = rng.randrange(1, len(ptrs)) if len(ptrs) > 1 else None
    if target is not None and rng.random() < 0.9:
        c[0x0A:0x0E] = ptrb(ptrs[target][0])
    else:
        target = None
    case['target'] = -1 if target is None else target
    o.write(recs, combats, ptrs)
    finish_case(o, case, recs, combats, ptrs)
    e = o.e
    morale, pct, facing = rng.randrange(0, 103), rng.randrange(0, 101), rng.choice([0, 2, 4, 6])
    last, blocks = rng.choice([8, rng.randrange(8)]), rng.choice([0, 0, 2])
    e.set_dsb(0x6FBC, morale)
    e.set_dsb(0x75F3, pct)
    e.set_dsb(0x722B, facing)
    e.set_dsb(0x4808, last)
    e.set_dsb(0x4809, blocks)
    e.set_dsb(0x75FE, 0)
    e.call(MOVE, [ptrs[0][0][0], ptrs[0][0][1]])
    case.update({'morale': morale, 'hpPct': pct, 'facing': facing, 'last': last, 'blocks': blocks,
                 'lastAfter': e.dsb(0x4808), 'blocksAfter': e.dsb(0x4809)})
    after(o, case, recs, combats, ptrs)
    return case


def cast_case(o, rng):
    case, recs, combats, ptrs = common(o, rng, 'cast', 1)
    r, c = recs[0], combats[0]
    c[0x01] = rng.choice([0, 1, 1, 1])
    for s in range(84):
        r[0x1E + s] = rng.choice([0] * 12 + [rng.randrange(1, 101)])
    r[0x1E] = rng.choice([0, rng.randrange(1, 101)])
    r[0xF7] = rng.choice([0, 0x80 + rng.randrange(0x80)])
    o.write(recs, combats, ptrs)
    finish_case(o, case, recs, combats, ptrs)
    e = o.e
    quick, teams = rng.choice([0, 1]), [rng.choice([0, 1, 3]), rng.choice([0, 1, 3])]
    e.set_dsb(0x75F4, quick)
    e.set_dsb(0x6FAA, teams[0])
    e.set_dsb(0x6FAB, teams[1])
    accept = [s for s in range(1, 101) if s != 3 and rng.random() < 0.2]
    o.state['accept'] = accept
    o.state['castResult'] = rng.choice([0, 1])
    al = e.call(CAST, [ptrs[0][0][0], ptrs[0][0][1]])[0] & 0xFF
    case.update({'quick': quick, 'teams': teams, 'accept': accept, 'castResult': o.state['castResult'], 'result': al})
    after(o, case, recs, combats, ptrs)
    return case


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 300
    o = Oracle(gamedir)
    rng = random.Random(0xC07A1)
    cases = []
    for fn in (probe_case, dir_case, step_case, area_case, undead_case, move_case, cast_case):
        for _ in range(count):
            cases.append(fn(o, rng))
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, indent=0)
    for k in ('probe', 'dir', 'step', 'area', 'undead', 'move', 'cast'):
        cs = [c for c in cases if c['kind'] == k]
        print('%s: %d cases, %d result ≠ 0' % (k, len(cs), sum(1 for c in cs if c.get('result') not in (0, None))))


if __name__ == '__main__':
    main()
