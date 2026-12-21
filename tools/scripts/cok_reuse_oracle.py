"""Champions of Krynn v1.2: five tpov_0088 routines whose code is Curse's with CoK offsets, run by the program itself
(cok_oracle.CokEmu, unicorn) on random 0x199-byte records, for GoldBox.Core's CokReusedPortsProgramTests (lane F1b,
s221). They prove the shared Curse ports read CoK's record offsets the program reads.

- movement tpov_0088:014d (GAME.OVR 0x14EB7; Curse tpov_008d:0124): record +0x198, + the party modifier (the word
  at far DS:4B2C + 0x6E4 = VM $7F72) on side +0x18A = 0; outside 1..0x60 it is 1; x 2 into DS:6B32 with DS:6B36 = 1
  around the trigger 0x12; returns DS:6B32. The trigger tpov_00db:057c is trapped: it adds the case's bump to DS:6B32.
- attacks from a rate tpov_0088:0f9e (0x15D08; Curse :0f0d): (rate + (DS:714B & 1)) >> 1.
- attack direction note tpov_0088:19b6 (0x16720; Curse :194d): the direction tpov_00e6:34e9 is trapped (one value
  from record 0 toward record 1, another the other way).
- highest enemy movement tpov_0088:2e82 (0x17BEC; Curse :2e8f): the list walk, the side test tpov_00e6:2666 and the
  movement 014d run as they are; the trigger is trapped as above.
- may target tpov_0088:11d4 (0x15F3E; Curse :1143): the trigger is trapped; trigger 1 (on the target) and trigger 0
  (on the attacker, logged with who its combat +0x0A points at) set DS:6B37 to the case's answers.

Usage: python3 -P -E cok_reuse_oracle.py OUT.json [GAMEDIR]
Nothing from the game is stored: records are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402

MOVE, RATE, NOTE, ENEMY, TARGET = 0x14EB7, 0x15D08, 0x16720, 0x17BEC, 0x15F3E
TRIGGER, DIRECTION = 0x34527, 0x39A8F
COMBAT = 0x183
PARTYMOVE = 0x6E4    # far DS:4B2C + 0x6E4
CELLS = [0x6B32, 0x6B36, 0x6B37, 0x714B]


class St:
    pass


def main(out, game):
    e = CokEmu(game)
    rng = random.Random(2210088)
    st = St()

    def who(seg, off):
        return e.ptrs.index((seg, off)) if (seg, off) in e.ptrs else -1

    def trigger(em):
        var = em.arg(2) * 16 + em.arg(0)
        off, seg = struct.unpack('<HH', em.rb(var, 4))
        w = who(seg, off)
        tid = em.arg(4) & 0xFF
        entry = ['trig', w, tid]
        if tid == 0x12:
            entry.append(em.dsb(0x6B36))
            em.set_dsb(0x6B32, (em.dsb(0x6B32) + st.bump) & 0xFF)
        elif tid in (0, 1):
            if tid == 0:
                coff, cseg = struct.unpack('<HH', em.rb(e.rec_lin(w) + COMBAT, 4))
                o, s = struct.unpack('<HH', em.rb(cseg * 16 + coff + 10, 4))
                entry.append(who(s, o))
            em.set_dsb(0x6B37, st.block[tid])
        st.log.append(entry)
        em.pop_ret(6, 0)

    def direction(em):
        em.pop_ret(8, st.dir if who(em.arg(6), em.arg(4)) == 0 else st.dir2)

    e.trap_ovr(TRIGGER, trigger)
    e.trap_ovr(DIRECTION, direction)
    vm = struct.unpack('<HH', e.rb(e.ds(0x4B2C), 4))
    vm_lin = vm[1] * 16 + vm[0]
    cases = []
    for t in range(600):
        kind = ['move', 'rate', 'note', 'enemy', 'target'][t % 5]
        n = rng.randint(2, 6) if kind == 'enemy' else 2
        recs = []
        for i in range(n):
            r = bytearray(rng.randrange(256) for _ in range(REC))
            r[0x18A] = rng.choice([0, 0, 1, 1, 2])
            r[0x189] = rng.choice([1, 1, 1, 0])
            r[0x198] = rng.choice([0, 1, 6, 9, 12, 0x30, 0x60, 0x61, 0xF0])
            recs.append(bytes(r))
        e.place(recs)
        combs = []
        for i in range(n):
            seg, off = e.alloc(0x16)
            comb = bytearray(rng.randrange(256) for _ in range(0x16))
            comb[9] = rng.randrange(8)
            comb[0x12] = rng.randrange(8)
            comb[0x0F] = rng.choice([0, 1, 2, 0xFF])
            e.wb(seg * 16 + off, bytes(comb))
            e.wb(e.rec_lin(i) + COMBAT, struct.pack('<HH', off, seg))
            combs.append((seg, off, bytes(comb)))
        e.placed = [e.rb(e.rec_lin(i), REC) for i in range(n)]
        party = rng.choice([0, 0, 1, 3, 0x50, 0xFE, 0x1FF])
        e.wb(vm_lin + PARTYMOVE, struct.pack('<H', party))
        cells = {c: rng.randrange(256) for c in CELLS}
        for c, v in cells.items():
            e.set_dsb(c, v)
        st.bump = rng.choice([0, 0, 2, 200])
        st.block = [rng.choice([0, 0, 1]), rng.choice([0, 0, 1])]
        st.dir, st.dir2 = rng.randrange(8), rng.randrange(8)
        st.log = []
        arg = None
        p0, p1 = e.ptrs[0], e.ptrs[1]
        if kind == 'move':
            ax, _ = e.call(MOVE, [p0[0], p0[1]])
        elif kind == 'rate':
            arg = rng.randrange(256)
            ax, _ = e.call(RATE, [arg])
        elif kind == 'note':
            ax, _ = e.call(NOTE, [p0[0], p0[1], p1[0], p1[1]])
        elif kind == 'enemy':
            ax, _ = e.call(ENEMY, [p0[0], p0[1]])
        else:
            arg = rng.choice(['other', 'other', 'other', 'self', 'null'])
            tgt = {'other': p1, 'self': p0, 'null': (0, 0)}[arg]
            ax, _ = e.call(TARGET, [p0[0], p0[1], tgt[0], tgt[1]])
        cases.append(dict(
            kind=kind, arg=arg, party=party, bump=st.bump, block=st.block, dir=st.dir, dir2=st.dir2,
            cells={'%04X' % c: v for c, v in cells.items()},
            recs=[bytes(r).hex() for r in e.placed], combat=[c[2].hex() for c in combs],
            al=ax & 0xFF, log=st.log,
            recsAfter=[e.rb(e.rec_lin(i), REC).hex() for i in range(n)],
            combatAfter=[e.rb(c[0] * 16 + c[1], 0x16).hex() for c in combs],
            cellsAfter={'%04X' % c: e.dsb(c) for c in CELLS}))
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump(dict(program='CoK v1.2 GAME.OVR',
                       routines=['tpov_0088:014d', 'tpov_0088:0f9e', 'tpov_0088:19b6', 'tpov_0088:2e82',
                                 'tpov_0088:11d4'], cases=cases), f)
    for k in ['move', 'rate', 'note', 'enemy', 'target']:
        cs = [c for c in cases if c['kind'] == k]
        print(k, len(cs), 'distinct al', len({c['al'] for c in cs}))


if __name__ == '__main__':
    a = sys.argv[1:]
    if len(a) not in (1, 2):
        raise SystemExit(__doc__)
    main(a[0], a[1] if len(a) == 2 else None)
