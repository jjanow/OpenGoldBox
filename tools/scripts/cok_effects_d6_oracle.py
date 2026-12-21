#!/usr/bin/env python3
"""CoK v1.2 effect handler 76 (tpov_0065:272a, the waiting creatures gated in around the foes) run under emulation
(cok_oracle.py) on random states, for CokEffectsD6Tests (s221 lane D6; docs/re/cok-effects.md section 2):

    python3 -P -E cok_effects_d6_oracle.py [GAMEDIR] OUT.json

Each trial links 3..8 zeroed 0x199-byte records (DS:609A, link +0x17F; c, the handler's creature, at a random
place) with random sides (+0x18A), status (+0x188, 9 = waiting), maximum HP (+0x62) and icon byte (+0xCF); c's HP
(+0x197) random up to its maximum. The list always holds a foe of c and ends on a creature of c's side (the foe walk
past the list's end reads the nil record: an original bug, fixed in the port). Each record has slot k + 1 and a few
blocker slots follow; the slot table DS:623F / 6240 / 6242 + 4 x slot (x, y, size) holds their squares, inside
1..48 x 1..23, so no neighbour cell leaves the map (the program hangs on one: an original bug, fixed in the port).
Trapped: tpov_0116:0bcb / 0bf3 (the creature's x / y: its slot's entry), :0c43 (its slot), :0493 (the cell probe:
the slot standing there in a grid built once from the slots with a size, later slots on top, and the trial's
terrain), tpov_00db:22b7 (the entry into the fight: logged with its hit points and text, the answer random) and
:01e9 (the effect removal, logged). A trial where the program gates a creature that is not waiting (the failed
gate-in at the walk's end: an original bug, fixed in the port) is flagged "bug". Nothing from the game is stored
but the text the handler prints.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu  # noqa: E402

U65 = 0x10BE8   # GAME.OVR file offset of unit tpov_0065
UDB = 0x33FAB   # tpov_00db
U116 = 0x3F310  # tpov_0116
HANDLER = U65 + 0x272A
TABLE = 0x623F
TERRAINS = [0x17, 0x17, 0x17, 0x17, 0x05, 0x1E, 0x1F]


def pstr(e, seg, off):
    lin = seg * 16 + off
    n = e.rb(lin)[0]
    return e.rb(lin + 1, n).decode('latin-1')


def trial(e, rng):
    n = rng.randrange(3, 9)
    ci = rng.randrange(n)
    recs = [bytearray(0x199) for _ in range(n)]
    side = rng.randrange(2)
    for k, r in enumerate(recs):
        r[0x18A] = rng.choice([side, 1 - side])
        r[0x188] = rng.choice([0, 0, 9, 9, 9, 1, 2])
        r[0x62] = rng.randrange(1, 80)
        r[0xCF] = rng.randrange(256)
    recs[ci][0x18A] = side
    recs[-1][0x18A] = side
    if all(r[0x18A] == side for r in recs):
        recs[rng.randrange(n - 1)][0x18A] = 1 - side
        recs[ci][0x18A] = side
        if all(r[0x18A] == side for r in recs):
            recs[(ci + 1) % (n - 1)][0x18A] = 1 - side
    c = recs[ci]
    c[0x62] = rng.randrange(2, 80)
    c[0x197] = rng.randrange(0, c[0x62] + 1) if rng.random() < 0.85 else c[0x62]
    ptrs = e.place([bytes(r) for r in recs], current=ci)

    def who(seg, off):
        return ptrs.index((seg, off)) if (seg, off) in ptrs else -1

    blockers = rng.randrange(7)
    slots = n + blockers
    cx, cy = rng.randrange(8, 42), rng.randrange(5, 19)
    table = []
    for k in range(slots):
        x = min(48, max(1, cx + rng.randrange(-4, 5)))
        y = min(23, max(1, cy + rng.randrange(-3, 4)))
        size = (rng.choice([0, 0, 1]) if recs[k][0x188] == 9 else 1) if k < n else 1
        table.append([x, y, size])
        e.wb(e.ds(TABLE + 4 * (k + 1)), bytes([x, y, rng.randrange(256), size]))
    grid = {}
    for k, (x, y, size) in enumerate(table, 1):
        if size:
            grid[(x, y)] = k
    terrain = {(x, y): rng.choice(TERRAINS) for x in range(50) for y in range(25)}

    calls = []
    flags = {'bug': False}

    def make(name, nbytes):
        def trap(em):
            a = [em.arg(k) for k in range(0, nbytes, 2)]
            ret = 0
            if name in ('x', 'y', 'slot'):
                w = who(a[1], a[0])
                k = w + 1 if w >= 0 else 0
                ret = k if name == 'slot' else em.rb(em.ds(TABLE + 4 * k + (0 if name == 'x' else 1)))[0]
                if w < 0:
                    flags['bug'] = True
            elif name == 'probe':
                y, x = a[4] & 0xFF, a[5] & 0xFF
                em.wb(a[1] * 16 + a[0], bytes([terrain.get((x, y), 0)]))
                em.wb(a[3] * 16 + a[2], bytes([grid.get((x, y), 0)]))
            elif name == 'gate':
                w = who(a[4], a[3])
                if w < 0 or recs[w][0x188] != 9:
                    flags['bug'] = True
                ret = rng.choice([1, 1, 1, 0])
                calls.append(['gate', w, a[2] & 0xFF, pstr(em, a[1], a[0]), ret])
            elif name == 'remove':
                calls.append(['remove', who(a[4], a[3]), a[2] & 0xFF, a[1], a[0]])
            em.pop_ret(nbytes, ret)
        return trap

    for name, off, nb in [('x', U116 + 0x0BCB, 4), ('y', U116 + 0x0BF3, 4), ('slot', U116 + 0x0C43, 4),
                          ('probe', U116 + 0x0493, 12), ('gate', UDB + 0x22B7, 10), ('remove', UDB + 0x01E9, 10)]:
        e.trap_ovr(off, make(name, nb))

    cell, _ = e.alloc(4)
    e.wb(cell * 16, struct.pack('<HH', ptrs[ci][1], ptrs[ci][0]))
    nseg, _ = e.alloc(0x10)
    e.run(HANDLER, args=[cell, 0, nseg, 0, rng.randrange(2)], limit=20_000_000)
    after = [list(e.rb(e.ds(TABLE + 4 * (k + 1)), 4)) for k in range(slots)]
    return dict(recs=[bytes(x).hex() for x in recs], c=ci, n=n, slots=[t for t in table],
                terrain=bytes(terrain[(x, y)] for y in range(25) for x in range(50)).hex(),
                bug=flags['bug'], out=dict(calls=calls, slots=[[t[0], t[1], t[3]] for t in after]))


def main():
    args = sys.argv[1:]
    out = args.pop()
    game = args[0] if args else None
    e = CokEmu(game)
    dirs = [list(e.rb(e.ds(0x1ED6), 8)), list(e.rb(e.ds(0x1EDF), 8))]
    rng = random.Random(2216)
    trials = [trial(e, rng) for _ in range(300)]
    with open(out, 'w') as f:
        json.dump(dict(source='cok_effects_d6_oracle.py', dirs=dirs, trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials;', sum(t['bug'] for t in trials), 'on the bug path;',
          sum(any(c[0] == 'gate' for c in t['out']['calls']) for t in trials), 'gated')


if __name__ == '__main__':
    main()
