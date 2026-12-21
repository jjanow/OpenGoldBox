#!/usr/bin/env python3
"""Champions of Krynn v1.2: the attacks tpov_0088:1579 (GAME.OVR 0x162E3; Curse tpov_008d:14eb) run by the program
itself (cok_oracle.CokEmu, unicorn) on random records, for GoldBox.Core's CokAttacksProgramTests (lane F1b, s221).

Run as it is: the routine, the backstab test tpov_0088:2af0, the range penalty tpov_0088:1ddc (with the ranged-weapon
test tpov_00e6:3043), the weapon damage tpov_0088:01ba (dice tpov_00db:1261 on RandSeed DS:43AE) and the done step
tpov_00e6:2964. Trapped, answered by the case and logged:
- the distance tpov_00e6:2888 (the case's value) and the direction tpov_00e6:34e9 (one value from the attacker
  toward the defender, another the other way, so the argument order shows);
- the attack roll tpov_00db:1062 (attacker, defender, defense): the case's next answer; logged with the defense;
- the helpless test tpov_00e6:0cdb (defender): the case's answer;
- the recalculation tpov_00e6:0d20, the trigger tpov_00db:057c (trigger 4 bumps DS:6B30 by the case's bump and sets
  DS:6B31 = 7; with "knock" a trigger 2 / 3 takes the attacker out of play, +0x189 = 0);
- the hit tpov_0088:033e (attacker, defender, manner, damage, shown, hit): logged; the case's "kill" (1-based count of
  hits with hit = 1) takes the defender out of play there;
- the death throes tpov_00db:2375, tpov_00db:1408 (attacker) and the sound START 0000:7EA0 (word DS:1E56 or DS:1E5A).

Records are random 0x199-byte records with the fields the routines read picked from small sets (as
cok_backstab_oracle.py, plus in play +0x189, attacks +0x18F/+0x190, damage bytes +0x191..+0x196, AC +0x18D/+0x18E,
the attack phase combat +4). The weapon type's ITEMS row (DS:5886 + 16 x type) gets random large dice / sides /
bonus / small bonus / range bytes (+2, +3, +4, +0x0B, +0x0C).

Usage: python3 -P -E cok_attacks_oracle.py OUT.json [GAMEDIR]
Nothing from the game is stored: records are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402

ATTACKS = 0x162E3      # tpov_0088:1579, retf 0x12
DISTANCE = 0x38E2E     # tpov_00e6:2888, retf 8
DIRECTION = 0x39A8F    # tpov_00e6:34e9, retf 8
TRIGGER = 0x34527      # tpov_00db:057c, retf 6
ROLL = 0x3500D         # tpov_00db:1062, retf 10
HELPLESS = 0x37281     # tpov_00e6:0cdb, retf 4
RECALC = 0x372C6       # tpov_00e6:0d20, retf 4
HIT = 0x150A8          # tpov_0088:033e, retf 0x10
THROES = 0x36320       # tpov_00db:2375, retf 0
UNINVIS = 0x353B3      # tpov_00db:1408, retf 4
SOUND = 0x7EA0         # START 0000:7EA0, retf 2
ITEMS = 0x5886
COMBAT, WEAPON, INPLAY = 0x183, 0x147, 0x189
CELLS = [0x6B30, 0x6B31, 0x6B3C, 0x6B3D, 0x7194, 0x7195, 0x7196]
TYPES = [0x43, 3, 4, 0x11, 0x12, 0x13, 0x61, 7, 8, 0x23, 0x24, 0x10, 0x14, 0x42, 0x44, 2, 5, 0x1E, 0x0C]


class Case:
    pass


def main(out, game):
    e = CokEmu(game)
    rng = random.Random(2211579)
    st = Case()

    def who(seg, off):
        return e.ptrs.index((seg, off)) if (seg, off) in e.ptrs else -1

    def distance(em):
        em.pop_ret(8, st.dist)

    def direction(em):
        em.pop_ret(8, st.dir if who(em.arg(6), em.arg(4)) == 0 else st.dir2)

    def trigger(em):
        var = em.arg(2) * 16 + em.arg(0)
        off, seg = struct.unpack('<HH', em.rb(var, 4))
        w = who(seg, off)
        tid = em.arg(4) & 0xFF
        st.log.append(['trig', w, tid])
        if tid == 4:
            em.set_dsb(0x6B30, (em.dsb(0x6B30) + st.bump) & 0xFF)
            em.set_dsb(0x6B31, 7)
        if tid in (2, 3) and w == 0 and st.knock:
            em.wb(e.rec_lin(0) + INPLAY, b'\0')
        em.pop_ret(6, 0)

    def roll(em):
        st.log.append(['roll', em.arg(0) & 0xFF])
        ans = st.rolls[st.nroll % len(st.rolls)]
        st.nroll += 1
        em.pop_ret(10, ans)

    def helpless(em):
        em.pop_ret(4, st.helpless)

    def recalc(em):
        st.log.append(['recalc', who(em.arg(2), em.arg(0))])
        em.pop_ret(4)

    def hit(em):
        h, shown, dmg, manner = em.arg(0) & 0xFF, em.arg(2) & 0xFF, em.arg(4) & 0xFF, em.arg(6) & 0xFF
        st.log.append(['hit', h, manner, dmg, shown])
        if h:
            st.nhit += 1
            if st.nhit == st.kill:
                em.wb(e.rec_lin(1) + INPLAY, b'\0')
        em.pop_ret(0x10)

    def throes(em):
        st.log.append(['throes'])
        em.pop_ret(0)

    def uninvis(em):
        st.log.append(['uninvis', who(em.arg(2), em.arg(0))])
        em.pop_ret(4)

    def sound(em):
        v = em.arg(0)
        st.log.append(['snd', 'Impact' if v == em.dsw(0x1E56) else 'Miss' if v == em.dsw(0x1E5A) else v])
        em.pop_ret(2)

    e.trap_ovr(DISTANCE, distance)
    e.trap_ovr(DIRECTION, direction)
    e.trap_ovr(TRIGGER, trigger)
    e.trap_ovr(ROLL, roll)
    e.trap_ovr(HELPLESS, helpless)
    e.trap_ovr(RECALC, recalc)
    e.trap_ovr(HIT, hit)
    e.trap_ovr(THROES, throes)
    e.trap_ovr(UNINVIS, uninvis)
    e.trap_start(0, SOUND, sound)
    if e.dsw(0x1E56) == e.dsw(0x1E5A):
        e.set_dsw(0x1E56, 0x1111)
        e.set_dsw(0x1E5A, 0x2222)
    cases = []
    for t in range(800):
        recs = []
        for i in range(2):
            rec = bytearray(rng.randrange(256) for _ in range(REC))
            rec[0xFF] = rng.choice([0, 1, 4, 9, 0x80])
            rec[0x107] = rng.choice([0, 0, 2, 7, 0x81])
            rec[0x5A] = rng.choice([6, 6, 1, 0])
            for k in range(8):
                rec[0xF9 + k] = rng.choice([0, 0, 0, 1, 5, 12])
            rec[0xD7] = rng.choice([0, 1, 4, 9, 0x90])
            rec[0xCF] = rng.choice([0, 1, 1, 2, 3, 0x81, 0x7F])
            rec[INPLAY] = rng.choice([1, 1, 1, 1, 0]) if i == 1 else rng.choice([1, 1, 1, 0])
            rec[0x18D] = rng.randrange(256)
            rec[0x18E] = rng.choice([rng.randrange(1, 256), 0x40, 0x3C])
            rec[0x18F] = rng.choice([0, 1, 1, 2, 3])
            rec[0x190] = rng.choice([0, 0, 1, 2])
            for k in range(6):
                rec[0x191 + k] = rng.choice([0, 0, 1, 2, 3, 6, 8])
            recs.append(rec)
        e.place([bytes(r) for r in recs])
        combs = []
        for i in range(2):
            seg, off = e.alloc(0x20)
            comb = bytearray(rng.randrange(256) for _ in range(0x16))
            comb[0x0F] = rng.choice([0, 1, 2, 2, 3])
            comb[9] = rng.randrange(8)
            comb[0x12] = rng.randrange(8)
            comb[4] = rng.choice([0, 1, 2, 2, 2])
            e.wb(seg * 16 + off, bytes(comb))
            e.wb(e.rec_lin(i) + COMBAT, struct.pack('<HH', off, seg))
            combs.append(comb)
        wtype = rng.choice(TYPES)
        row = bytearray(16)
        for k in (2, 3, 4, 0x0B):
            row[k] = rng.choice([0, 1, 2, 3, 4, 6, 10, 0xFE])
        row[0x0C] = rng.choice([1, 1, 2, 3, 7])
        e.wb(e.ds(ITEMS + 16 * wtype), bytes(row))
        item = None
        if rng.random() < 0.7:
            seg, off = e.alloc(0x3F)
            item = bytearray(rng.randrange(256) for _ in range(0x3F))
            item[0x2E] = wtype
            e.wb(seg * 16 + off, bytes(item))
            e.wb(e.rec_lin(0) + WEAPON, struct.pack('<HH', off, seg))
        else:
            e.wb(e.rec_lin(0) + WEAPON, bytes(4))
        e.placed = [e.rb(e.rec_lin(i), REC) for i in range(2)]
        st.dist = rng.choice([0, 1, 1, 1, 2, 3, 5])
        st.dir = combs[1][9] if rng.random() < 0.6 else rng.randrange(8)
        st.dir2 = rng.randrange(8)
        st.bump = rng.choice([0, 0, 3, 200])
        st.knock = rng.random() < 0.15
        st.helpless = 1 if rng.random() < 0.15 else 0
        st.rolls = [rng.choice([0, 1]) for _ in range(rng.choice([1, 2, 3, 5]))]
        st.kill = rng.choice([0, 0, 1, 2])
        st.nroll = st.nhit = 0
        st.log = []
        cells = {c: rng.randrange(256) for c in CELLS}
        for c, v in cells.items():
            e.set_dsb(c, v)
        seed = rng.randrange(1 << 32)
        e.set_randseed(seed)
        behind = rng.choice([0, 0, 1])
        vseg, voff = e.alloc(2)
        e.wb(vseg * 16 + voff, b'\x55\x55')
        a, d = e.ptrs[0], e.ptrs[1]
        e.call(ATTACKS, [a[0], a[1], d[0], d[1], behind, vseg, voff, 0, 0])
        cases.append(dict(
            attacker=bytes(e.placed[0]).hex(), defender=bytes(e.placed[1]).hex(),
            acombat=bytes(combs[0]).hex(), dcombat=bytes(combs[1]).hex(),
            weapon=bytes(item).hex() if item else None, row=bytes(row).hex(), type=wtype,
            dist=st.dist, dir=st.dir, dir2=st.dir2, bump=st.bump, knock=st.knock, helpless=st.helpless,
            rolls=st.rolls, kill=st.kill, seed=seed, behind=behind, cells={'%04X' % c: v for c, v in cells.items()},
            attackerAfter=e.rb(e.rec_lin(0), REC).hex(), defenderAfter=e.rb(e.rec_lin(1), REC).hex(),
            acombatAfter=e.rb(seg_lin(e, 0), 0x16).hex(), dcombatAfter=e.rb(seg_lin(e, 1), 0x16).hex(),
            cellsAfter={'%04X' % c: e.dsb(c) for c in CELLS}, done=e.rb(vseg * 16 + voff)[0],
            seedAfter=e.randseed(), log=st.log))
        e.wb(e.ds(ITEMS + 16 * wtype), bytes(16))
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump(dict(program='CoK v1.2 GAME.OVR', routines=['tpov_0088:1579'], cases=cases), f)
    print(len(cases), 'cases', sum(1 for c in cases if c['helpless']), 'helpless',
          sum(1 for c in cases if any(x[0] == 'hit' and x[1] for x in c['log'])), 'with hits',
          sum(1 for c in cases if c['defenderAfter'][2 * INPLAY:2 * INPLAY + 2] == '00'), 'defender out')


def seg_lin(e, i):
    off, seg = struct.unpack('<HH', e.rb(e.rec_lin(i) + COMBAT, 4))
    return seg * 16 + off


if __name__ == '__main__':
    a = sys.argv[1:]
    if len(a) not in (1, 2):
        raise SystemExit(__doc__)
    main(a[0], a[1] if len(a) == 2 else None)
