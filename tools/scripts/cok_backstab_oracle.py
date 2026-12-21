#!/usr/bin/env python3
"""Champions of Krynn v1.2: the backstab test tpov_0088:2af0 and the weapon damage tpov_0088:01ba run by the program
itself (cok_oracle.CokEmu, unicorn) on random records, for GoldBox.Core's CokBackstabProgramTests (lane F1, s221).

- backstab: tpov_0088:2af0 (GAME.OVR 0x1785A; Curse tpov_008d:28d7) (attacker, defender) -> 0 / 1. The distance
  tpov_00e6:2888 and the direction tpov_00e6:34e9 are trapped and answer the case's values (logged with their
  arguments); the second-class test tpov_00f7:0efb runs as it is.
- range: tpov_0088:1ddc (GAME.OVR 0x16B46; Curse tpov_008d:1ced) (attacker, defender, var defense): the distance
  trapped as above, the ranged-weapon test tpov_00e6:3043 run as it is on the case's range byte (DS:5892 + 16 × type).
- damage: tpov_0088:01ba (GAME.OVR 0x14F24; Curse tpov_008d:0192) (attacker, defender, phase): the dice
  tpov_00db:1261 run as they are on RandSeed DS:43AE; the trigger tpov_00db:057c is trapped and logged (creature,
  trigger); trigger 4 adds the case's "bump" to the damage DS:6B30 and sets DS:6B31 to 7, so the output pins the order
  of the triggers, the backstab and the DS:6B31 reset. :2af0 runs as it is with the same traps.

Records are random 0x199-byte records with the fields the routines read picked from small sets: thief level +0xFF,
old thief level +0x107, race +0x5A, levels +0xF9..+0x100, the level at the class change +0xD7, size +0xCF, the
combat record (+0x183, 0x16 bytes: +0x0F attacks on it this turn, +0x09 facing), the readied weapon (+0x147, a
0x3F-byte item, type +0x2E) or none, the damage bytes +0x190..+0x195.

Usage: python3 -P -E cok_backstab_oracle.py OUT.json [GAMEDIR]
Nothing from the game is stored: records are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402

BACKSTAB = 0x1785A     # tpov_0088:2af0
DAMAGE = 0x14F24       # tpov_0088:01ba
RANGE = 0x16B46        # tpov_0088:1ddc
ITEM_RANGE = 0x5892    # DS: ITEMS +0x0C of type 0 (16 bytes a type)
DISTANCE = 0x38E2E     # tpov_00e6:2888, retf 8
DIRECTION = 0x39A8F    # tpov_00e6:34e9, retf 8
TRIGGER = 0x34527      # tpov_00db:057c, retf 6
COMBAT, WEAPON = 0x183, 0x147
PENDING, FLAGS = 0x6B30, 0x6B31
TYPES = [0x43, 3, 4, 0x11, 0x12, 0x13, 0x61, 7, 8, 0x23, 0x24, 0x10, 0x14, 0x42, 0x44, 2, 5, 0x1E, 0x0C]


class Case:
    pass


def main(out, game):
    e = CokEmu(game)
    rng = random.Random(2210288)
    st = Case()

    def distance(em):
        st.log.append(['dist', em.arg(6), em.arg(4), em.arg(2), em.arg(0)])
        em.pop_ret(8, st.dist)

    def direction(em):
        st.log.append(['dir', em.arg(6), em.arg(4), em.arg(2), em.arg(0)])
        em.pop_ret(8, st.dir)

    def trigger(em):
        var = em.arg(2) * 16 + em.arg(0)
        off, seg = struct.unpack('<HH', em.rb(var, 4))
        who = e.ptrs.index((seg, off)) if (seg, off) in e.ptrs else -1
        tid = em.arg(4) & 0xFF
        st.log.append(['trig', who, tid])
        if tid == 4:
            em.set_dsb(PENDING, (em.dsb(PENDING) + st.bump) & 0xFF)
            em.set_dsb(FLAGS, 7)
        em.pop_ret(6, 0)

    e.trap_ovr(DISTANCE, distance)
    e.trap_ovr(DIRECTION, direction)
    e.trap_ovr(TRIGGER, trigger)
    cases = []
    for t in range(1200):
        kind = 'backstab' if t % 2 == 0 else 'damage'
        recs, combs = [], []
        for i in range(2):
            rec = bytearray(rng.randrange(256) for _ in range(REC))
            rec[0xFF] = rng.choice([0, 1, 4, 9, 0x80])
            rec[0x107] = rng.choice([0, 0, 2, 7, 0x81])
            rec[0x5A] = rng.choice([6, 6, 1, 0])
            for k in range(8):
                rec[0xF9 + k] = rng.choice([0, 0, 0, 1, 5, 12])
            rec[0xD7] = rng.choice([0, 1, 4, 9, 0x90])
            rec[0xCF] = rng.choice([0, 1, 1, 2, 3, 0x81, 0x7F])
            for k in range(6):
                rec[0x190 + k] = rng.choice([0, 1, 2, 3, 6, 8, 0xFE])
            recs.append(rec)
        has_weapon = rng.random() < 0.7
        wtype = rng.choice(TYPES)
        e.place([bytes(r) for r in recs])
        for i in range(2):
            seg, off = e.alloc(0x20)
            comb = bytearray(rng.randrange(256) for _ in range(0x16))
            comb[0x0F] = rng.choice([0, 1, 2, 2, 3])
            comb[9] = rng.randrange(8)
            e.wb(seg * 16 + off, bytes(comb))
            e.wb(e.rec_lin(i) + COMBAT, struct.pack('<HH', off, seg))
            combs.append(comb)
        item = None
        if has_weapon:
            seg, off = e.alloc(0x3F)
            item = bytearray(rng.randrange(256) for _ in range(0x3F))
            item[0x2E] = wtype
            e.wb(seg * 16 + off, bytes(item))
            e.wb(e.rec_lin(0) + WEAPON, struct.pack('<HH', off, seg))
        else:
            e.wb(e.rec_lin(0) + WEAPON, bytes(4))
        e.placed = [e.rb(e.rec_lin(i), REC) for i in range(2)]
        st.dist = rng.choice([0, 1, 1, 1, 2, 3])
        st.dir = combs[1][9] if rng.random() < 0.6 else rng.randrange(8)
        st.bump = rng.choice([0, 0, 3, 200])
        st.log = []
        seed = rng.randrange(1 << 32)
        e.set_randseed(seed)
        e.set_dsb(PENDING, 0x5A)
        e.set_dsb(FLAGS, 0x33)
        a, d = e.ptrs[0], e.ptrs[1]
        case = dict(kind=kind, attacker=bytes(e.placed[0]).hex(), defender=bytes(e.placed[1]).hex(),
                    acombat=bytes(combs[0]).hex(), dcombat=bytes(combs[1]).hex(),
                    weapon=bytes(item).hex() if item else None, dist=st.dist, dir=st.dir, bump=st.bump, seed=seed)
        if kind == 'backstab':
            ax, _ = e.call(BACKSTAB, [a[0], a[1], d[0], d[1]])
            case['result'] = ax & 0xFF
        else:
            phase = rng.choice([1, 2])
            case['phase'] = phase
            e.call(DAMAGE, [a[0], a[1], d[0], d[1], phase])
            case['damage'] = e.dsb(PENDING)
            case['flags'] = e.dsb(FLAGS)
            case['seedAfter'] = e.randseed()
        case['log'] = st.log
        case['aptr'], case['dptr'] = list(a), list(d)
        cases.append(case)
    rng = random.Random(22111)
    for t in range(400):
        recs = [bytes(rng.randrange(256) for _ in range(REC)) for _ in range(2)]
        e.place(recs)
        wtype = rng.choice(TYPES)
        rng_byte = rng.choice([0, 1, 2, 3, 4, 7, 10, 13, 0x80])
        e.set_dsb(ITEM_RANGE + 16 * wtype, rng_byte)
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
        if item is not None and rng_byte == 0:
            e.set_dsb(ITEM_RANGE + 16 * wtype, 1)   # range 0 with a weapon divides by 3 with a borrow (rule (b))
            rng_byte = 1
        st.dist = rng.choice([0, 1, 2, 3, 4, 5, 7, 9, 12, 20])
        st.log = []
        defense = rng.randrange(256)
        vseg, voff = e.alloc(2)
        e.wb(vseg * 16 + voff, bytes([defense, 0]))
        a, d = e.ptrs[0], e.ptrs[1]
        e.call(RANGE, [a[0], a[1], d[0], d[1], vseg, voff])
        cases.append(dict(kind='range', attacker=bytes(e.placed[0]).hex(), defender=bytes(e.placed[1]).hex(),
                          weapon=bytes(item).hex() if item else None, range=rng_byte, dist=st.dist, defense=defense,
                          result=e.rb(vseg * 16 + voff)[0], log=st.log))
        e.set_dsb(ITEM_RANGE + 16 * wtype, 0)
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump(dict(program='CoK v1.2 GAME.OVR', routines=['tpov_0088:2af0', 'tpov_0088:01ba', 'tpov_0088:1ddc'], cases=cases), f)
    print(len(cases), 'cases', sum(1 for c in cases if c.get('result') == 1), 'backstabs')


if __name__ == '__main__':
    a = sys.argv[1:]
    if len(a) not in (1, 2):
        raise SystemExit(__doc__)
    main(a[0], a[1] if len(a) == 2 else None)
