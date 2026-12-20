#!/usr/bin/env python3
"""Champions of Krynn v1.2 turn undead oracle (lane T, s220): the turning tpov_0088:12b7 (GAME.OVR 0x16021) with its
target search tpov_0088:14a2 run as the program has them, under unicorn (cok_oracle.CokEmu), on random parties.

Run for real: the turning, the target search, the dice tpov_00db:1216 (the RandSeed is compared), the second-class
test tpov_00f7:0efb and the string copies. Trapped and logged (each the fight's own port in C#):
- tpov_00e6:26e2(0xFF, cleric), the enemy list: the case's enemies still in play, in order, written to DS:714C[1..n]
  (slot numbers) with their far pointers at DS:68D1 + 4 x slot; "count".
- tpov_00e6:1883(0, 10, text, creature), a line: "line I" (I = the creature's index, 0 = the cleric).
- tpov_0116:12ef(0, 3, t), the target marked: "show I"; tpov_00e6:0af6(t), the panel: "panel I".
- tpov_0116:0e08(t), off the map: "remove I".
- tpov_00db:133c(text, 3, t), out of play with status 3 (Curse's tpov_00e3:14a7, FightMoves.PutOutOfPlay): "fled I 3";
  the trap does what the routine does to the record when it is in play (+0x189 = 0, +0x188 = 3).
- tpov_00e6:1827(text): "nothing"; tpov_00e6:268a: "teams"; tpov_00e6:2964(c), end of actions: "end I" (returns 1).
- Display only, not logged: tpov_00fd:0c7b, START 0521:0B4B (linear 0x5D5B), tpov_00e6:196a.
The table DS:0444 (13-byte rows) is random per case and stored with it.

Output per case: the records (the non-zero bytes, offset in hex: value), combat +0x10 / +0x11 (the rest zero), the enemy order, the table, the seed in; the log, each creature's
status / in play and combat +0x10 / +0x11, and the seed out.

Usage: python3 -P -E cok_turn_oracle.py OUT.json [GAMEDIR]
Nothing from the game is stored: records and tables are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402
from por_emu import Emu  # noqa: E402

TURN = 0x16021      # tpov_0088:12b7, retf 4
ENEMIES = 0x38C88   # tpov_00e6:26e2, retf 6
LINE = 0x37E29      # tpov_00e6:1883, retf 12
MARK = 0x405FF      # tpov_0116:12ef, retf 8
PANEL = 0x3709C     # tpov_00e6:0af6, retf 4
REMOVE = 0x40118    # tpov_0116:0e08, retf 4
FLEE = 0x352E7      # tpov_00db:133c, retf 10
NOTHING = 0x37DCD   # tpov_00e6:1827, retf 4
TEAMS = 0x38C30     # tpov_00e6:268a, retf 0
END = 0x38F0A       # tpov_00e6:2964, retf 4
SHOWN = 0x37F10     # tpov_00e6:196a, retf 0
PAUSE = 0x3BABA     # tpov_00fd:0c7b, retf 0
TABLE, ROWS = 0x0444, 13 * 13
LIST, PTRS = 0x714C, 0x68D1
COMBAT = 0x183
STATUS, IN_PLAY, ROW = 0x188, 0x189, 0xDA


class St:
    pass


def run(out, game):
    e = CokEmu(game)
    rng = random.Random(2200088)
    st = St()

    def who(em, k):
        lin = em.arg(k + 2) * 16 + em.arg(k)
        for i in range(len(em.ptrs)):
            if em.rec_lin(i) == lin:
                return i
        return -1

    def enemies(em):
        st.log.append('count')
        live = [i for i in st.order if em.rb(em.rec_lin(i) + IN_PLAY)[0] != 0]
        for n, i in enumerate(live, 1):
            slot = st.slots[i]
            em.set_dsb(LIST + n, slot)
            seg, off = em.ptrs[i]
            em.set_dsptr(PTRS + 4 * slot, (seg, off))
        em.pop_ret(6, len(live))

    def line(em):
        st.log.append('line %d' % who(em, 8))
        em.pop_ret(12)

    def mark(em):
        st.log.append('show %d' % who(em, 4))
        em.pop_ret(8)

    def panel(em):
        st.log.append('panel %d' % who(em, 0))
        em.pop_ret(4)

    def remove(em):
        st.log.append('remove %d' % who(em, 0))
        em.pop_ret(4)

    def flee(em):
        i = who(em, 6)
        s = em.arg(4) & 0xFF
        st.log.append('fled %d %d' % (i, s))
        lin = em.rec_lin(i)
        if em.rb(lin + IN_PLAY)[0] != 0:
            em.wb(lin + IN_PLAY, b'\x00')
            em.wb(lin + STATUS, bytes([s]))
        em.pop_ret(10)

    def nothing(em):
        st.log.append('nothing')
        em.pop_ret(4)

    def teams(em):
        st.log.append('teams')
        em.pop_ret(0)

    def end(em):
        st.log.append('end %d' % who(em, 0))
        em.pop_ret(4, 1)

    for off, fn in ((ENEMIES, enemies), (LINE, line), (MARK, mark), (PANEL, panel), (REMOVE, remove), (FLEE, flee),
                    (NOTHING, nothing), (TEAMS, teams), (END, end), (SHOWN, Emu.ret(0)), (PAUSE, Emu.ret(0))):
        e.trap_ovr(off, fn)
    e.trap_start(0, 0x5D5B, Emu.ret(0))

    cases = []
    for t in range(1200):
        n = rng.choice([0, 1, 2, 3, 4, 5, 6, 8])
        recs = []
        for i in range(n + 1):
            r = bytearray(REC)  # zero but the bytes the turning reads (the turning reads no others)
            r[0x5A] = rng.choice([0, 1, 6, 6])
            r[0xD7] = rng.choice([0, 1, 3, 0x90])
            r[0xF9:0x100] = bytes(rng.choice([0, 0, 0, 2, 5]) for _ in range(7))
            r[STATUS] = rng.choice([0, 0, 1, 3])
            r[IN_PLAY] = rng.choice([1, 1, 1, 1, 0]) if i else 1
            r[ROW] = rng.choice([0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 12, 0x80, 0xF5]) if i else r[ROW]
            r[0x17F:0x183] = bytes(4)
            recs.append(r)
        cl = recs[0]
        cl[0xF9] = rng.randint(0, 8)
        cl[0x101] = rng.randint(0, 2)
        cl[0x5D] = rng.choice([0, 1, 2, 2, 3])
        ptrs = e.place([bytes(r) for r in recs])
        combats = []
        for i in range(n + 1):
            seg, off = e.alloc(0x20)
            comb = bytearray(0x20)
            comb[0x10] = rng.choice([0, 0, 0, 1])
            comb[0x11] = rng.choice([0, 1, 2])
            e.wb(seg * 16, bytes(comb))
            e.wb(e.rec_lin(i) + COMBAT, struct.pack('<HH', off, seg))
            combats.append(bytes(comb))
        e.placed = [e.rb(e.rec_lin(i), REC) for i in range(n + 1)]
        st.order = list(range(1, n + 1))
        rng.shuffle(st.order)
        slots = rng.sample(range(1, 40), n + 1)
        st.slots = {i: slots[i] for i in range(n + 1)}
        table = bytes(rng.choice([0, 1, 5, 10, 15, 19, 20, 21, 0xFF, 0xF6, 0xEC, 0xEB, 0x80]) for _ in range(ROWS))
        e.wb(e.ds(TABLE), table)
        seed = rng.getrandbits(32)
        e.set_randseed(seed)
        st.log = []
        e.call(TURN, [ptrs[0][0], ptrs[0][1]])
        creatures = []
        for i in range(n + 1):
            rec = e.rb(e.rec_lin(i), REC)
            cseg, coff = struct.unpack('<HH', rec[COMBAT:COMBAT + 4])[::-1]
            comb = e.rb(cseg * 16 + coff, 0x20)
            creatures.append([rec[STATUS], rec[IN_PLAY], comb[0x10], comb[0x11]])
        sparse = [{'%x' % k: v for k, v in enumerate(e.placed[i]) if v and not COMBAT <= k < COMBAT + 4}
                  for i in range(n + 1)]
        cases.append(dict(records=sparse, combats=[[c[0x10], c[0x11]] for c in combats],
                          order=st.order, table=table.hex(), seed=seed,
                          out=dict(log=st.log, creatures=creatures, seed=e.randseed())))
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump(dict(program='CoK v1.2 GAME.OVR', routine='tpov_0088:12b7', offset=TURN, cases=cases), f)
    print(len(cases), 'cases')


if __name__ == '__main__':
    a = sys.argv[1:]
    if len(a) not in (1, 2):
        raise SystemExit(__doc__)
    run(a[0], a[1] if len(a) == 2 else None)
