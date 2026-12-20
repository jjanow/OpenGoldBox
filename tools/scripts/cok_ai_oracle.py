#!/usr/bin/env python3
"""Champions of Krynn v1.2 monster AI oracle (lane B2, s219): two of the AI unit tpov_005b's routines run under
unicorn (cok_oracle.CokEmu) on random records, their callees trapped so each case pins only the routine's own logic.

- ``--step``: the step test tpov_005b:0743 (GAME.OVR 0xCC6A; Curse tpov_005a:073b, MonsterAi.CanStepCok). The probe
  tpov_0116:0c9d, the effect lookup tpov_00e6:2447 and the saving throw tpov_00db:113a are trapped: the probe hands
  back the case's terrain, slot and the two flags (0x1E, 0x1C), the lookup answers from the case's effect list, the
  throw from the case's save bit. The terrain cost table DS:1EE4 (4 bytes a row) and the step table DS:0396 (5 a row)
  are random per case. Output: the answer, the edge flag, the direction the probe got, the effect ids asked in order
  and the number of throws.
- ``--gate``: the turn-undead gate tpov_005b:024b (GAME.OVR 0xC772; Curse tpov_005a:024b). The target test
  tpov_0088:14a2 and the turn tpov_0088:12b7 are trapped. Output: the answer, whether the target test and the turn
  ran.

Ghidra lists the parameters last-pushed first: the probe's stack holds the 0x1C flag, the 0x1E flag, the terrain,
the slot (far pointers), the direction and the creature, from the top.

Usage: python3 -P -E cok_ai_oracle.py --step|--gate OUT.json [GAMEDIR]
Nothing from the game is stored: records and tables are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402

STEP = 0xCC6A          # tpov_005b:0743
GATE = 0xC772          # tpov_005b:024b
PROBE = 0x3FFAD        # tpov_0116:0c9d, retf 0x16
LOOKUP = 0x389ED       # tpov_00e6:2447, retf 0x0A
SAVE = 0x350E5         # tpov_00db:113a, retf 0x08
TARGET = 0x1620C       # tpov_0088:14a2, retf 0x0C
TURN = 0x16021         # tpov_0088:12b7, retf 0x04
COMBAT = 0x183         # far pointer to the combat record
COST, STEPS, UNDEAD = 0x1EE4, 0x0396, 0x8859
LEVEL_HIGHEST, CLERIC, AT_CHANGE, OLD_CLERIC = 0xD6, 0xF9, 0xD7, 0x101
IDS = [0x20, 0x1E, 0x63, 0x3F, 0x6F, 0x7D, 0x81, 0x85]


class Case:
    pass


def setup(e, rng, rec):
    """Place one record with a fresh combat record; returns the combat record's linear address."""
    rec[0x17F:0x183] = bytes(4)
    e.place([bytes(rec)])
    seg, off = e.alloc(0x20)
    comb = bytes(rng.randrange(256) for _ in range(0x20))
    e.wb(seg * 16 + off, comb)
    e.wb(e.rec_lin(0) + COMBAT, struct.pack('<HH', off, seg))
    e.placed = [e.rb(e.rec_lin(0), REC)]
    return seg * 16 + off


def step(out, game):
    e = CokEmu(game)
    rng = random.Random(2190743)
    st = Case()

    def probe(em):
        st.dir = em.arg(16)
        for k, v in ((12, st.slot), (8, st.terrain), (4, st.f1e), (0, st.f1c)):
            em.wb(em.arg(k + 2) * 16 + em.arg(k), bytes([v]))
        em.pop_ret(0x16, 0)

    def lookup(em):
        i = em.arg(4) & 0xFF
        st.asked.append(i)
        em.pop_ret(0x0A, 1 if i in st.effects else 0)

    def save(em):
        st.saves += 1
        em.pop_ret(0x08, st.save)

    e.trap_ovr(PROBE, probe)
    e.trap_ovr(LOOKUP, lookup)
    e.trap_ovr(SAVE, save)
    cases = []
    for t in range(1500):
        rec = bytearray(rng.randrange(256) for _ in range(REC))
        rec[LEVEL_HIGHEST] = rng.choice([0, 3, 6, 7, 9, 0x80, 0xF0])
        lin = setup(e, rng, rec)
        comb = bytearray(e.rb(lin, 0x20))
        comb[6] = rng.choice([0, 1, 2, 3, 4, 6, 8, 12, 0xFE])
        comb[0x10] = rng.choice([0, 0, 0, 1])
        comb[0x15] = rng.randint(0, 6)
        e.wb(lin, bytes(comb))
        costs = bytes(rng.choice([0, 1, 1, 2, 3, 0xFF]) for _ in range(16))
        for i in range(16):
            e.set_dsb(COST + 4 * i, costs[i])
        steps = bytes(rng.randrange(8) for _ in range(35))
        e.wb(e.ds(STEPS), steps)
        st.terrain = rng.choice([0, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15])
        st.slot = rng.choice([0, 0, 0, 0, 3])
        st.f1e = rng.choice([0, 0, 1])
        st.f1c = rng.choice([0, 0, 1])
        st.save = rng.choice([0, 1])
        st.effects = set(i for i in IDS if rng.random() < 0.12)
        st.asked, st.saves, st.dir = [], 0, -1
        base, attempt = rng.randrange(8), rng.randint(1, 5)
        eseg, eoff = e.alloc(2)
        e.wb(eseg * 16 + eoff, b'\xEE')
        seg, off = e.ptrs[0]
        r = e.call(STEP, [seg, off, attempt, base, eseg, eoff])
        cases.append(dict(record=bytes(rec).hex(), combat=bytes(comb[:22]).hex(), costs=costs.hex(), steps=steps.hex(),
                          base=base, attempt=attempt, terrain=st.terrain, slot=st.slot, has1e=st.f1e, has1c=st.f1c,
                          save=st.save, effects=sorted(st.effects), result=r[0] & 0xFF,
                          edge=e.rb(eseg * 16 + eoff)[0], dir=st.dir, asked=st.asked, saves=st.saves))
    dump(out, 'tpov_005b:0743', STEP, cases)


def gate(out, game):
    e = CokEmu(game)
    rng = random.Random(2190249)
    st = Case()

    def target(em):
        st.targeted += 1
        em.pop_ret(0x0C, st.found)

    def turn(em):
        st.turned += 1
        em.pop_ret(0x04, 0)

    e.trap_ovr(TARGET, target)
    e.trap_ovr(TURN, turn)
    cases = []
    for t in range(800):
        rec = bytearray(rng.randrange(256) for _ in range(REC))
        rec[CLERIC] = rng.choice([0, 0, 1, 5, 0x80, 0xFF])
        rec[AT_CHANGE] = rng.choice([0, 1, 4, 9, 0x90])
        rec[OLD_CLERIC] = rng.choice([0, 2, 5, 10, 0x81])
        lin = setup(e, rng, rec)
        comb = bytearray(e.rb(lin, 0x20))
        comb[0x11] = rng.choice([0, 0, 1, 2, 3, 0x80])
        e.wb(lin, bytes(comb))
        undead = rng.choice([0, 1, 2, 3, 0x81])
        e.set_dsb(UNDEAD, undead)
        st.found = rng.choice([0, 1])
        st.targeted = st.turned = 0
        seg, off = e.ptrs[0]
        r = e.call(GATE, [seg, off])
        cases.append(dict(record=bytes(rec).hex(), combat=bytes(comb[:22]).hex(), limit=undead, found=st.found,
                          result=r[0] & 0xFF, targeted=st.targeted, turned=st.turned))
    dump(out, 'tpov_005b:024b', GATE, cases)


def dump(out, name, off, cases):
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump(dict(program='CoK v1.2 GAME.OVR', routine=name, offset=off, cases=cases), f)
    print(len(cases), 'cases')


if __name__ == '__main__':
    a = sys.argv[1:]
    if len(a) not in (2, 3) or a[0] not in ('--step', '--gate'):
        raise SystemExit(__doc__)
    (step if a[0] == '--step' else gate)(a[1], a[2] if len(a) == 3 else None)
