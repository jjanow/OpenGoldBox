#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: every effect handler of the table DS:6FC4 (built by tpov_0064:2ad8, the eight monster
specials 0x53, 0x56, 0x58, 0x5A, 0x7E, 0x80, 0x83, 0x84 by tpov_00c2:658f) run by the program itself (por_emu.py, unicorn) on made-up creatures, for GoldBox.Core's CotabHandlerTableTests
(docs/re/cotab-spells.md §10).

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_handler_oracle.py GAMEDIR OUT.json [N]

N scales the number of cases per handler (default 1: 12 per id). Each case has three made-up 0x1A6-byte creatures
(cotab_spell_oracle.py's records: list DS:6524, combat records +0x18D, effects +0xF2, items +0x14D): the current
character DS:6520 (index 0 or 1), the carrier (index 1, the record the handler gets) and another (index 2); each combat
record's other creature (+0x0A / +0x0C) points at a creature of the case. All three stand on a combat map (an open
arena DS:6EAC, slots DS:66BD, pointers DS:6D4F, the grid rebuilt by tpov_0121:03e7; squares by the real tpov_0121:0c32 /
0c5a). The cells DS:6FAC (save roll), 6FAD (effect pending), 6FAE (damage), 6FAF (element mask), 6FB0 (rate), 6FB1
(spell), 6FB2 (damage dice), 6FB4 (movement count), 6FB5 (no target), 6FB6 (lock), 6FB7 (single / several
targets), 6FB9 (attack roll), 6FBA / 6FBB (hits in phase 1 / 2), 6FC1 (save type), 6FC2 (last save) and DS:4FD3 (5 = a fight) are random. The handler is called through tpov_00e3:00c7(id, creature,
record, removed) with DS:759C = 0; the target pick DS:72BA entry 0 is the fight's tpov_008d:2231 in a fight, the camp's
tpov_00c2:114d outside. The specials and the rays 0x57 run in a fight with the carrier current (their monster's turn),
plus 36 cases each with the carrier against two enemies 1..8 squares away, and 36 each outside a fight (the camp
pick tpov_00c2:114d with its member pick tpov_00ed:2e23 answered, the yes/no of :12e1's camp branch answered, the
aim and round counter given; the list DS:744E / 744F and DS:756F after recorded). Trapped besides cotab_spell_oracle's: the
effect message tpov_00ed:218a (logged), START's Delay 083f:029c and the downed blit root:2c23 (they run for ever on the
made-up screen state); the aim tpov_008d:201c runs for the AI (ai = 1) and is answered from the case for the player;
the cone's sight walk gets range 0xFFFF (its word is stack residue). Cases kept with no state after: a divide error
(0x8D, the game stops: 'divideError'), a read through a nil record or creature ('nilRead'), 0x93's call through
garbage ('undefined'). Out: the cells, the three combat records, the records' changed bytes, effect lists
and items, the log (trapped display routines, the recalculation tpov_00ed:0c20, the actions end) and RandSeed. The
output goes in tests/fixtures-private/cotab.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cotab_spell_oracle as so  # noqa: E402
from por_emu import Emu  # noqa: E402
from cotab_spell_oracle import Oracle, creature, effect, item, pack, lin, ptrb, COMBAT, U_E3, MODE, CURRENT  # noqa: E402

TABLE = 0x6FC4
WALK = 0x3F876  # tpov_011c:03f1, the sight walk
CELLS = [0x6FAC, 0x6FAD, 0x6FAE, 0x6FAF, 0x6FB0, 0x6FB1, 0x6FB2, 0x6FB4, 0x6FB5, 0x6FB6, 0x6FB7, 0x6FB9, 0x6FBA,
         0x6FBB, 0x6FC1, 0x6FC2]
# effects a carrier may hold besides the handler's own (the ones its handler searches or removes among them)
OPEN = bytes([23] * 1250).hex()
POOL = [0x04, 0x0F, 0x16, 0x18, 0x19, 0x1B, 0x23, 0x2A, 0x32, 0x36, 0x37, 0x44, 0x4A, 0x50, 0x79, 0x8E, 0x89, 0x91]


# the monsters' specials (class 14) and the rays 0x57 (class 3 and 14) run on a monster's turn in a fight only, the
# monster being the current character DS:6520: their cases are all in a fight with the carrier current (the draws are
# still made, so the other cases stay as they were)
IN_FIGHT = {0x53, 0x56, 0x57, 0x58, 0x5A, 0x7E, 0x80, 0x83, 0x84}


def new_oracle(gamedir):
    """cotab_spell_oracle's Oracle with the effect message tpov_00ed:218a(text, flag, creature) trapped and logged: in a
    fight it draws the creature's flash and waits (START's Delay loops and blits, which run for ever under emulation
    with the made-up screen state); it changes nothing else."""
    o = Oracle(gamedir)

    def message(em):
        o.log.append(['effectMessage'])
        em.pop_ret(10)
    o.e.trap_ovr(so.U_ED + 0x218A, message)
    # START 083f:029c, the CRT unit's Delay(ms): its calibrated busy loop (083f:02bf) never ends here (the map removal
    # tpov_0121:0e6f and the attack's display wait through it); a wait changes nothing
    o.e.trap_start(0x083F, 0x029C, Emu.ret(2))
    # START root:2c23, the picture blit the map removal's downed flash draws with (16 bytes of arguments): with the
    # made-up screen pointers it reads past memory or loops; it draws only
    o.e.trap_start(0, 0x2C23, Emu.ret(0x10))
    # the aim tpov_008d:201c(spell, ai, mode, var target): answered from the case's aims for the player (ai = 0), run
    # as it is for the AI (the target search tpov_008d:3e44 and the sight walk), as the specials' and 0x57's casts pick
    answered = o.e.traps[o.e.unit_linear(so.AIM)[0]]

    def aim(em):
        if em.arg(6) & 0xFF == 0:
            answered(em)
        else:
            o.log.append(['aimAi', em.arg(8) & 0xFF])
    o.e.trap_ovr(so.AIM, aim)
    # the cone tpov_00c2:17cf's sight walk tpov_011c:03f1 (called at :1917) reads a range word the cone never sets
    # (stack residue; cotab-spells.md §15 `[?]`): made 0xFFFF (no limit, as Core walks and as cotab_spell_oracle's
    # cone cases fill it), so a cast from 0x57 or a cone breath does not hang on the emulator's residue
    cone_ret = (o.e.unitseg[next(p for fo, size, p in o.e.units if fo <= so.U_C2 < fo + size)], 0x191C)

    def walk(em):
        ip, cs = struct.unpack('<HH', em.rb(em.stack(), 4))
        if (cs, ip) == cone_ret:
            em.wb(em.arg(6) * 16 + em.arg(4), b'\xff\xff')
    o.e.trap_ovr(WALK, walk)
    # the camp pick tpov_00c2:114d (DS:72BA entry 0 outside a fight), target mode 2: the redraw tpov_00ed:2a29 (it
    # sets DS:759A = 1 and draws) and the member pick tpov_00ed:2e23(var target, 1, prompt), answered from the case's
    # 'member' (a creature index, or -1: given up, the target nil)
    def redraw(em):
        o.log.append(['redraw'])
        em.set_dsb(0x759A, 1)
        em.pop_ret(0)
    o.e.trap_ovr(so.U_ED + 0x2A29, redraw)

    def member(em):
        a = o.member
        o.log.append(['member', a])
        em.wb(em.arg(8) * 16 + em.arg(6), ptrb(o.ptrs[a]) if a >= 0 else b'\0\0\0\0')
        em.pop_ret(10)
    o.e.trap_ovr(so.U_ED + 0x2E23, member)
    o.member = -1
    return o


def table_ids(o):
    """The ids of DS:6FC4 (1..147): tpov_0064:2ad8 sets 139 of them and tpov_00c2:658f the other eight (0x53, 0x56, 0x58,
    0x5A, 0x7E, 0x80, 0x83, 0x84: the monsters' specials of class 14; docs/re/cotab-spells.md §10)."""
    return list(range(1, 148))


def ready_slots(o, p):
    """The readied-item pointers +0x151 + 4·slot (13 slots) as Core's FightRules.Equipment reads the item list: each
    readied item (+0x34) in its base slot (ITEMS byte 0 at DS:5D10 + 16·type; 0..8 one each, the last one wins; 9 the
    first two), arrows 0x49 slot 11, bolts 0x1C slot 12."""
    e = o.e
    slots = [(0, 0)] * 13
    o_, sg = struct.unpack('<HH', e.rb(lin(p) + 0x14D, 4))
    while (o_, sg) != (0, 0):
        it = e.rb(sg * 16 + o_, so.ITEM)
        if it[0x34]:
            s = e.rb(e.ds(0x5D10 + 16 * it[0x2E]), 1)[0]
            if s <= 8:
                slots[s] = (sg, o_)
            elif s == 9:
                if slots[9] == (0, 0):
                    slots[9] = (sg, o_)
                elif slots[10] == (0, 0):
                    slots[10] = (sg, o_)
            if it[0x2E] == 0x49:
                slots[11] = (sg, o_)
            if it[0x2E] == 0x1C:
                slots[12] = (sg, o_)
        o_, sg = struct.unpack('<HH', it[0x2A:0x2E])
    for k, q in enumerate(slots):
        e.wb(lin(p) + 0x151 + 4 * k, ptrb(q))


def kept(i):
    """Record bytes not compared: the list pointers and the readied-item pointers."""
    return so.pointer(i) or 0x151 <= i < 0x185


def watch_nil(o):
    """A read or write of linear 0..0x4FF (the interrupt table and the BIOS data) during the handler: a nil record or
    creature used, or the nil arena outside a fight (0x4E9 bytes from 0000:0000)."""
    o.nil_read = False
    if getattr(o, 'nil_hook', False):
        return
    from unicorn import UC_HOOK_MEM_READ, UC_HOOK_MEM_WRITE

    def hook(uc, access, address, size, value, user):
        o.nil_read = True
    o.e.uc.hook_add(UC_HOOK_MEM_READ | UC_HOOK_MEM_WRITE, hook, begin=0, end=0x4FF)
    o.nil_hook = True


def make_cases(rng, ids, scale):
    cases = []
    for hid in ids:
        for _ in range(12 * scale):
            cs = []
            for k in range(3):
                lv = [0] * 8
                for j in rng.sample(range(8), rng.choice([1, 1, 2])):
                    lv[j] = rng.randrange(1, 16)
                c = creature(rng, levels=lv, type=rng.choice([0, 0, 1, 2, 10, 0x13, 0x12]),
                             npc=rng.choice([0, 0x80, 0xB3, 0xB2]), status=rng.choice([0, 0, 0, 1, 4, 5]),
                             inplay=rng.choice([1, 1, 1, 0]))
                c[0x14B] = rng.choice([0, 0, 1, 2, 4, 8, 3])
                c[0x198] = rng.choice([0, 1])
                c[0x19A], c[0x19B] = rng.choice([3, 0x39, 0x3A, 0x50]), rng.choice([0, 0x38, 0x3B])
                c[0x19C], c[0x19D] = rng.randrange(0, 4), rng.randrange(0, 3)
                cs.append(c)
            ids = rng.sample(POOL, rng.choice([0, 0, 1, 2]))
            ids.insert(rng.randrange(len(ids) + 1), hid)  # the handler's own record, with others around it
            ef = [effect(x, rng.randrange(0, 30), rng.choice([0xFF, rng.randrange(0, 0x80), rng.randrange(0, 16)]),
                         rng.choice([0, 1])) for x in ids]
            node = next((i for i, x in enumerate(ef) if int(x[:2], 16) == hid), -1) if rng.random() < 0.85 else -1
            if hid == 3 and node < 0:  # handler 3 reads the record's param (a nil record reads 0000:0003)
                ef.append(effect(3, 5, rng.randrange(0, 8)))
                node = len(ef) - 1
            ef1 = [effect(x, rng.randrange(0, 30), 0xFF, rng.choice([0, 1]))
                   for x in rng.sample(POOL, rng.choice([0, 0, 1, 2]))]
            packs = [pack(cs[0], ef1, [item(rng) for _i in range(rng.choice([0, 1, 2]))]),
                     pack(cs[1], ef, [item(rng) for _i in range(rng.choice([0, 1, 2]))]),
                     pack(cs[2], [], [item(rng) for _i in range(rng.choice([0, 1]))])]
            combats = []
            for _k in range(3):
                b = bytearray(COMBAT)
                b[0] = rng.choice([0, 0, 15, 23])
                b[1], b[3], b[6] = rng.randrange(2), rng.choice([0, 0, 1, 5, 20]), rng.randrange(12)
                b[0x0F], b[0x10], b[0x12] = rng.randrange(3), rng.randrange(2), rng.randrange(6)
                combats.append(b.hex())
            others = [rng.choice([1, 2]), rng.choice([0, 2, 2]), rng.choice([0, 1])]
            # an open map (every cell terrain 23): the three on squares near each other
            x0, y0 = rng.randrange(5, 45), rng.randrange(5, 20)
            places, taken = [], set()
            for _k in range(3):
                for _t in range(200):
                    x, y = x0 + rng.randint(-3, 3), y0 + rng.randint(-3, 3)
                    if (x, y) not in taken:
                        break
                taken.add((x, y))
                places.append([x, y, 1])
            cells_ = {str(0x6FAC): rng.randrange(256), str(0x6FAD): rng.choice([0, hid, 0x0B, 0x6D]),
                      str(0x6FAE): rng.randrange(40), str(0x6FAF): rng.choice([0, 1, 2, 4, 8, 0x10, 0x20, 0x28, 0x40]),
                      str(0x6FB0): rng.randrange(30), str(0x6FB1): rng.choice([0, 0, rng.randrange(1, 101)]),
                      str(0x6FB4): rng.randrange(2), str(0x6FB5): rng.randrange(2), str(0x6FB6): rng.choice([0, 0, 0, 1]),
                      str(0x6FB7): rng.randrange(2), str(0x6FB9): rng.randrange(256), str(0x6FC2): rng.randrange(2),
                      str(0x6FB2): rng.randrange(0, 5), str(0x6FBA): rng.randrange(0, 4), str(0x6FBB): rng.randrange(0, 4),
                      str(0x6FC1): rng.randrange(0, 5)}
            cur = rng.choice([0, 0, 1])
            cases.append({'kind': 'handler', 'spell': 0, 'id': hid, 'creatures': packs,
                          'current': 1 if hid in IN_FIGHT else cur,
                          'who': 1, 'node': node, 'removed': rng.choice([0, 0, 1]), 'combats': combats,
                          'others': others, 'cells': cells_, 'places': places,
                          'fight': 1 if hid in IN_FIGHT else rng.choice([0, 1, 1])})
    return cases


def make_special_cases(rng, scale):
    """36 more cases for each special and 0x57 (appended, from their own seed, so the cases above stay): the carrier
    on one side, the other two in play on the other, at 1..8 squares, so each ray, breath and cast branch is met."""
    cases = []
    for c in make_cases(rng, sorted(IN_FIGHT), 3 * scale):
        side = rng.randrange(2)
        for k, p in enumerate(c['creatures']):
            r = bytearray.fromhex(p['record'])
            r[0x197] = side if k == 1 else 1 - side
            r[0x196], r[0x195] = 1, 0
            p['record'] = r.hex()
        x0, y0 = c['places'][1][:2]
        taken = {(x0, y0)}
        for k in (0, 2):
            for _t in range(200):
                d = rng.randint(1, 8)
                x, y = x0 + rng.choice([-d, d, rng.randint(-d, d)]), y0 + rng.choice([-d, d, rng.randint(-d, d)])
                if (x, y) not in taken and 0 <= x < 50 and 0 <= y < 25:
                    break
            taken.add((x, y))
            c['places'][k] = [x, y, 1]
        c['node'] = c['node'] if c['node'] >= 0 else next(
            (i for i, e in enumerate(c['creatures'][1]['effects']) if int(e[:2], 16) == c['id']), -1)
        cases.append(c)
    return cases


def make_camp_cases(rng, scale):
    """36 more cases for each special and 0x57 outside a fight (DS:4FD3 not 5; appended, from their own seed): the
    pick is the camp's tpov_00c2:114d (its target mode, DS:37E3 + 16·spell: 0 for 0x41, 0x33 and 0x3D, 4 for 0x24),
    0x57's casts take :12e1's camp branch (mode 0: the two lines and the yes/no, answered from 'answers'). The
    remembered target DS:756F ('remembered', a creature index or -1 = nil), the pick's list DS:744E / 744F and
    DS:756F after are recorded. Outside a fight the slots DS:66BD and their creatures DS:6D4F and the combat
    records are as the last fight left them (the cases keep the fight cases'), but the arena DS:6EAC is nil (freed by
    tpov_0057:004b): a special that reads it (the distance, the flight, the bolt, the search) is a nil read."""
    cases = []
    for c in make_special_cases(rng, scale):
        c['fight'] = 0
        c['current'] = rng.choice([0, 1, 1])
        c['remembered'] = rng.choice([-1, -1, 0, 1, 2])
        c['member'] = rng.choice([-1, 0, 1, 2])
        c['answers'] = ''.join(rng.choice('YN') for _i in range(3))
        # the aim DS:7573 / 7574 and the round counter DS:75A7 as the last fight left them (the camp pick sets
        # neither; the lightning breath and the thrown lightning fire at that aim)
        x0, y0 = c['places'][1][:2]
        c['aim'] = [(x0 + rng.randint(-6, 6)) & 0xFF, (y0 + rng.randint(-6, 6)) & 0xFF]
        c['round'] = rng.choice([0, 0, 1, 3, 4, 7])
        c['camp'] = 1
        cases.append(c)
    return cases


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = new_oracle(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    ids = table_ids(o)
    rng = random.Random(20261204)
    cases = make_cases(rng, ids, scale) + make_special_cases(random.Random(20261205), scale) + \
        make_camp_cases(random.Random(20261206), scale)
    out, bad = [], {}
    for i, c in enumerate(cases):
        c['seed'] = o.fresh(rng)
        try:
            c['result'] = run_case(o, c)
        except Exception as x:
            if 'int 0x0' in str(x):
                # the CPU's divide error (INT 0): in the game Turbo Pascal's runtime error 200 ends the program
                # (0x8D's original bug, docs/re/original-bugs.md); kept with no state after, Core's fix is checked
                c['result'] = {'divideError': 1}
            elif getattr(o, 'nil_read', False):
                # it read through a nil record or creature (low memory) and then a pointer it found there: the
                # machine's data, kept as a nil read (not compared)
                c['result'] = {'nilRead': 1}
            elif c['id'] == 0x93:
                # the item handler given an effect record reads +0x3D past its 9 bytes and calls that handler id
                # (tpov_00e3:00c7 past DS:6FC4's 147 entries jumps into other data): undefined, not compared
                c['result'] = {'undefined': 1}
            else:  # a handler that does not return under these traps: reported, left out
                bad.setdefault(c['id'], str(x)[:120])
                o = new_oracle(argv[1])  # an aborted routine leaves the machine's state behind: start afresh
                continue
            o = new_oracle(argv[1])
        out.append(c)
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/cotab_handler_oracle.py)',
                   'ids': ids, 'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases, %d ids' % (len(out), len(ids)))
    for k, v in sorted(bad.items()):
        print('id 0x%02X left out: %s' % (k, v))
    return 0


def run_case(o, case):
    """The creatures built and placed on the case's arena (low_map_setup reads it from 'cells'), then the handler."""
    ptrs = o.ptrs = o.build(case['creatures'])
    for p in ptrs:
        ready_slots(o, p)
    o.state = {}
    # the slot pointers DS:6D4F (up to the bodies DS:6E6C) cleared, so a hold's param past the case's creatures reads
    # a nil creature (left out as a nil read), not a stale pointer of an earlier case
    o.e.wb(o.e.ds(so.PTRS), bytes(0x6E6C - so.PTRS))
    so.low_map_setup(o, dict(case, cells=OPEN), ptrs)
    return run_after_map(o, case, ptrs)


def run_after_map(o, case, ptrs):
    e = o.e
    cur = ptrs[case['current']]
    e.set_dsptr(CURRENT, cur)
    e.set_dsb(MODE, 5 if case.get('fight') else 0)
    # the target pick DS:72BA entry 0: the fight's tpov_008d:2231 (stub 008d:0066, set with DS:4FD3 = 5 by the fight
    # tpov_0057:0100), else the camp's tpov_00c2:114d (stub 00c2:0034, put back by tpov_0057:004b)
    e.set_dsptr(so.ROUTINES, (0x8D, 0x66) if case.get('fight') else (0xC2, 0x34))
    cbs = []
    for i, p in enumerate(ptrs):
        cb = struct.unpack('<HH', e.rb(lin(p) + 0x18D, 4))
        cb = cb[1] * 16 + cb[0]
        b = bytearray.fromhex(case['combats'][i])
        b[0x0A:0x0E] = ptrb(ptrs[case['others'][i]])
        e.wb(cb, b)
        cbs.append(cb)
    for off, v in case['cells'].items():
        e.set_dsb(int(off), v)
    e.set_dsb(0x759C, 0)
    e.wb(e.ds(0x6FBD), b'\0\0\0\0')  # the other creature DS:6FBD: nil
    camp = case.get('camp')
    if camp:
        # the camp pick's state: the remembered target DS:756F, the list DS:744E / 744F cleared, the member pick's
        # answer, the yes/no answers
        r = case['remembered']
        e.set_dsptr(0x756F, ptrs[r] if r >= 0 else (0, 0))
        e.wb(e.ds(so.TCOUNT), bytes(1 + 4 * 16))
        o.member = case['member']
        e.set_dsb(so.AIMX, case['aim'][0])
        e.set_dsb(so.AIMY, case['aim'][1])
        e.set_dsb(0x75A7, case['round'])
        o.answers = [ord(a) for a in case['answers']]
        # the arena DS:6EAC / 6EAE: freed and made nil by the fight's end tpov_0057:004b (allocated again only by
        # tpov_005d:1030 when the next fight starts), so outside a fight a handler that reads the arena reads the
        # interrupt table (a nil read); the slots DS:66BD / 66C0 and their creatures DS:6D4F stay as the last fight
        # left them (here the case's)
        e.wb(e.ds(0x6EAC), b'\0\0\0\0')
    watch_nil(o)
    who = ptrs[case['who']]
    node = (0, 0)
    if case['node'] >= 0:
        o_, sg = struct.unpack('<HH', e.rb(lin(who) + 0xF2, 4))
        for _i in range(case['node']):
            o_, sg = struct.unpack('<HH', e.rb(sg * 16 + o_ + 5, 4))
        node = (sg, o_)
    try:
        e.call(U_E3 + 0xC7, [case['id'], who[0], who[1], node[0], node[1], case['removed']])
    finally:
        o.state.pop('map', None)
    res = {'cells': {off: e.dsb(int(off)) for off in case['cells']}}
    if o.nil_read:  # the handler read through a nil pointer (low memory: what lies there is the machine's)
        res['nilRead'] = 1
    oth = (e.dsw(0x6FBF), e.dsw(0x6FBD))
    res['other'] = ptrs.index(oth) if oth in ptrs else (-2 if oth == (0, 0) else -1)
    res['combats'] = [e.rb(cb, COMBAT).hex() for cb in cbs]
    res['combatOthers'] = []
    for cb in cbs:
        q = struct.unpack('<HH', e.rb(cb + 0x0A, 4))
        q = (q[1], q[0])
        res['combatOthers'].append(ptrs.index(q) if q in ptrs else (-2 if q == (0, 0) else -1))
    res['after'] = []
    for c, p in zip(case['creatures'], ptrs):
        a = o.read_creature(p)
        before, rec = bytes.fromhex(c['record']), bytes.fromhex(a['record'])
        a['record'] = [[i, rec[i]] for i in range(so.REC) if rec[i] != before[i] and not kept(i)]
        res['after'].append(a)
    if camp:
        def index(q):
            return ptrs.index(q) if q in ptrs else (-2 if q == (0, 0) else -1)
        n = e.dsb(so.TCOUNT)
        res['targets'] = [index(e.dsptr(so.TLIST + 4 * i)) for i in range(min(n, 16))]
        res['remembered'] = index(e.dsptr(0x756F))
        o.answers = []
    res['seedAfter'] = o.seed()
    res['log'] = [list(x) for x in o.log]
    return res


if __name__ == '__main__':
    sys.exit(main(sys.argv))
