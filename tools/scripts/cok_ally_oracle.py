#!/usr/bin/env python3
"""CoK v1.2 program oracle for the attack-ally check tpov_0088:2f12 (GAME.OVR 0x17C7C; Curse tpov_008d:2f1f), s221
lane F1c, for GoldBox.Core's CokAllyProgramTests.

2f12(attacker, defender), Pascal order: yes at once when the defender's enemy side (tpov_00e6:2666, run as it is)
equals the attacker's +0x18A or the attacker's +0x18B is set; else the question tpov_00fd:177f (trapped: the case's
answer, logged); 'Y' -> DS:714A = 1, the area word [DS:4B2C]+0x666 = 1, and every record with +0x188 = 0, +0xE7 > 0x7F
and +0xE7 != 0xB3 (CoK's new test) gets +0x18A = 1 and its combat dword +0x0A = 0; then tpov_00e6:268a (the team
count, trapped and logged). Records and combat records are random bytes; nothing from the game files is written.

Usage: source /tmp/.../env.sh; cok_ally_oracle.py OUT.json [GAMEDIR]
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402

ALLY = 0x14D6A + 0x2F12      # tpov_0088:2f12
U00E6, U00FD = 0x365A6, 0x3AE3F
COMBAT = 0x183


def main(out, game):
    e = CokEmu(game)
    rng = random.Random(2210212)
    log = []
    st = {}

    def yesno(em):
        log.append(['yesno'])
        em.pop_ret(10, st['answer'])

    def teams(em):
        log.append(['teams'])
        em.pop_ret(0)

    e.trap_ovr(U00FD + 0x177F, yesno)
    e.trap_ovr(U00E6 + 0x268A, teams)
    vm = struct.unpack('<HH', e.rb(e.ds(0x4B2C), 4))
    vm_lin = vm[1] * 16 + vm[0]
    cases = []
    for t in range(600):
        n = rng.randint(2, 7)
        recs = []
        for i in range(n):
            r = bytearray(rng.randrange(256) for _ in range(REC))
            r[0x18A] = rng.choice([0, 0, 1, 1, 2])
            r[0x18B] = rng.choice([0, 0, 0, 1, rng.randrange(256)])
            r[0x188] = rng.choice([0, 0, 0, 1, 6, rng.randrange(256)])
            r[0xE7] = rng.choice([0, 0x7F, 0x80, 0xB3, 0xB3, 0xB2, 0xB4, 0xFF, rng.randrange(256)])
            recs.append(bytes(r))
        e.place(recs)
        combs = []
        for i in range(n):
            seg, off = e.alloc(0x16)
            comb = bytes(rng.randrange(256) for _ in range(0x16))
            e.wb(seg * 16 + off, comb)
            e.wb(e.rec_lin(i) + COMBAT, struct.pack('<HH', off, seg))
            combs.append((seg, off, comb))
        e.placed = [e.rb(e.rec_lin(i), REC) for i in range(n)]
        cell = rng.choice([0, 0, 1, rng.randrange(0x10000)])
        e.wb(vm_lin + 0x666, struct.pack('<H', cell))
        st['answer'] = rng.choice([ord('Y'), ord('Y'), ord('N'), ord('y'), 0x1B])
        log.clear()
        d = rng.randrange(n)
        a, b = e.ptrs[0], e.ptrs[d]
        ax, _ = e.call(ALLY, [a[0], a[1], b[0], b[1]])
        cases.append(dict(defender=d, answer=st['answer'], cell=cell, recs=[r.hex() for r in e.placed],
                          combat=[c[2].hex() for c in combs], al=ax & 0xFF, log=list(log),
                          recsAfter=[e.rb(e.rec_lin(i), REC).hex() for i in range(n)],
                          combatAfter=[e.rb(c[0] * 16 + c[1], 0x16).hex() for c in combs],
                          cellAfter=struct.unpack('<H', e.rb(vm_lin + 0x666, 2))[0]))
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump(dict(program='CoK v1.2 GAME.OVR', routines=['tpov_0088:2f12'], cases=cases), f)
    print('cases', len(cases), 'yes', sum(c['al'] for c in cases), 'asked', sum(1 for c in cases if c['log']),
          'B3 kept', sum(1 for c in cases if c['log'] == [['yesno'], ['teams']]
                         and any(bytes.fromhex(r)[0xE7] == 0xB3 and bytes.fromhex(r)[0x188] == 0 for r in c['recs'])))


if __name__ == '__main__':
    a = sys.argv[1:]
    if len(a) not in (1, 2):
        raise SystemExit(__doc__)
    main(a[0], a[1] if len(a) == 2 else None)
