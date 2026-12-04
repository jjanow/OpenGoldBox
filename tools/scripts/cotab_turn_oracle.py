#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: turn undead (tpov_008d:1228 with its target test :1433) run by the program itself
(por_emu.py, unicorn) on made-up records and combat maps, for GoldBox.Core's CotabTurnProgramTests
(docs/re/cotab-fight.md "Turn undead").

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_turn_oracle.py GAMEDIR OUT.json [N]

The world (arena, slot table, creature pointers, cell grid) is cotab_ai_oracle.py's. The turning runs whole with
the target test :1433, the enemies-in-range count tpov_00ed:25e0 with the area search tpov_011c:08d8, the side test
tpov_00ed:2564, the second-class test tpov_00fe:13d1, the dice and the end of actions tpov_00ed:27e4 as they are;
trapped and logged: the messages (tpov_00ed:1788, :218a, :172c), the take-off-the-map tpov_0121:0e6f and the team count
tpov_00ed:2588; trapped (display only): tpov_0104:07ee, root:57f9, tpov_0121:1356, tpov_00ed:0a2d, :186f. The cleric is
creature 0. Out: the bytes changed, the log, DS:75F5 / DS:75FF and RandSeed after.
"""
import json
import os
import random
import struct
import sys

from unicorn.x86_const import UC_X86_REG_CS, UC_X86_REG_IP, UC_X86_REG_SP

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import cotab_ai_oracle as ai  # noqa: E402

TURN, TARGET = 0x14590, 0x1479B
MSG, TURNED_MSG, NOTE = 0x38E2D, 0x3982F, 0x38DD1
OFF_MAP, TEAMS = 0x40EAB, 0x39C2D
QUIET = [(0x3C87B, 0), (0x41392, 8), (0x380D2, 4), (0x38F14, 0)]   # tpov_0104:07ee, tpov_0121:1356, 00ed:0a2d, :186f
ROOT_QUIET = [((0, 0x57F9), 0)]


class TurnOracle(ai.Oracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        # cotab_ai_oracle traps these for its own kinds: here they run as they are
        for off in (ai.UNDEAD_TARGET, ai.TURN, ai.TARGET_LIST, ai.END_ACTIONS):
            e.traps[e.unit_linear(off)[0]] = lambda _e: None

        def index(em, k):
            p = (em.arg(k + 2), em.arg(k))
            return self.ptr_index.get(p, -1)

        def msg(em):
            self.log.append(['msg', index(em, 8)])
            em.pop_ret(12)
        e.trap_ovr(MSG, msg)

        def turned(em):
            self.log.append(['turned', index(em, 6)])
            em.pop_ret(10)
        e.trap_ovr(TURNED_MSG, turned)

        def note(em):
            self.log.append(['note'])
            em.pop_ret(4)
        e.trap_ovr(NOTE, note)

        rebuild_lin, rebuild_seg, rebuild_off = e.unit_linear(ai.REBUILD)

        def off_map(em):
            # what the routine does to the fight beyond the display: the slot's size byte 0, the combat record's
            # bytes 0, 3, 6 and 7 cleared, the cell grid rebuilt (tpov_0121:03e7, entered here in its place)
            i = index(em, 0)
            self.log.append(['offMap', i])
            seg, off = em.arg(2), em.arg(0)
            slot = next(k for k in range(1, 9) if (em.dsw(ai.PTRS + 4 * k + 2), em.dsw(ai.PTRS + 4 * k)) == (seg, off))
            em.set_dsb(ai.SLOTS + 4 * slot + 3, 0)
            rec = seg * 16 + off
            co, cs = struct.unpack('<HH', em.rb(rec + 0x18D, 4))
            for b in (0, 3, 6, 7):
                em.wb(cs * 16 + co + b, [0])
            uc = em.uc
            sp = uc.reg_read(UC_X86_REG_SP)
            ret = em.rb(em.stack(), 4)
            uc.reg_write(UC_X86_REG_SP, sp + 4)
            em.wb(em.stack(), ret)
            uc.reg_write(UC_X86_REG_CS, rebuild_seg)
            uc.reg_write(UC_X86_REG_IP, rebuild_off)
        e.trap_ovr(OFF_MAP, off_map)

        def teams(em):
            self.log.append(['teams'])
            em.pop_ret(0)
        e.trap_ovr(TEAMS, teams)
        for off, n in QUIET:
            e.trap_ovr(off, Emu.ret(n))
        for (seg, o), n in ROOT_QUIET:
            e.trap_start(seg, o, Emu.ret(n))
        self.ptr_index = {}


def turn_case(o, rng):
    n = rng.randint(1, 8)
    case, recs, combats, ptrs = ai.common(o, rng, 'turn', n)
    o.ptr_index = {p[0]: i for i, p in enumerate(ptrs)}
    me, c = recs[0], combats[0]
    me[0x196] = 1
    me[0x197] = rng.choice([0, 0, 1])
    me[0x74] = rng.choice([7, 7, rng.randrange(8)])
    for k in range(8):
        me[0x109 + k] = rng.choice([0, 0, 0, rng.randrange(1, 16), rng.randrange(256)])
        me[0x111 + k] = rng.choice([0, 0, 0, rng.randrange(1, 16), rng.randrange(256)])
    if rng.random() < 0.3:  # a former cleric
        me[0x109] = 0
        me[0x111] = rng.randrange(1, 14)
    me[0xE6] = rng.choice([0, rng.randrange(1, 16), rng.randrange(256)])
    c[0x11] = rng.choice([0, 1])
    for r, cc in zip(recs[1:], combats[1:]):
        r[0xE9] = rng.choice([0, 0, rng.randrange(1, 11), rng.randrange(1, 11), 13, rng.randrange(13, 256)])
        r[0x196] = rng.choice([1, 1, 1, 0])
        cc[0x10] = rng.choice([0, 0, 0, 1])
    o.write(recs, combats, ptrs)
    ai.finish_case(o, case, recs, combats, ptrs)
    e = o.e
    e.set_dsb(0x75F5, 0xEE)
    e.set_dsb(0x75FF, 0)
    e.call(TURN, [ptrs[0][0][0], ptrs[0][0][1]])
    case.update({'done': e.dsb(0x75F5), 'panel': e.dsb(0x75FF)})
    ai.after(o, case, recs, combats, ptrs)
    return case


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 400
    o = TurnOracle(gamedir)
    rng = random.Random(0x7E12)
    cases = [turn_case(o, rng) for _ in range(count)]
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, indent=0)
    hits = sum(1 for c in cases if any(x[0] in ('turned', 'offMap') for x in c['log']))
    print('turn: %d cases, %d turned or destroyed something' % (len(cases), hits))


if __name__ == '__main__':
    main()
