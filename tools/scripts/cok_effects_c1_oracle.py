#!/usr/bin/env python3
"""CoK v1.2 effect handlers 73, 74 and 75 (docs/re/cok-effects.md section 2, lane C1 s221) run under emulation
(cok_oracle.py) on random records and DS cells, for CokEffectsC1Tests.

    python3 -P -E cok_effects_c1_oracle.py [GAMEDIR] OUT.json

Each trial places three zeroed 0x199-byte records [c (the carrier), current, other], gives c a combat record
(c+0x183) whose +0x0A/+0x0C points at other, sets the fields the handler reads to random values and the DS cells
6B2E..6B44 at random, then far-calls the handler (var c, node, removed). Trapped and logged with their argument
words: the dice tpov_00db:1216 (answers the trial's scripted roll), tpov_00e6:1883 / :228c (text lines),
tpov_00db:00eb (status). Id 74's spell routine table entry 41 (the far pointer DS:6EDE) is pointed at a trapped
stub that logs the call; the pointer DS:6EDE holds as loaded is given in the output (table41). Nothing from the
game is stored: records are random bytes, the output is the program's answers.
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
UE6 = 0x365A6   # tpov_00e6

HANDLERS = {73: 0x2665, 74: 0x26A5, 75: 0x26BF}
SIDES = {74: 20, 75: 12}

TRAPS = [  # (name, file offset, argument bytes)
    ('status', UDB + 0x00EB, 10), ('line', UE6 + 0x1883, 12), ('message', UE6 + 0x228C, 10),
]


def fields(rng, rid):
    """The (record index, offset, value) writes of a trial: 0 = c, 2 = other."""
    w = []
    if rid == 75:
        w += [(2, 0x140, rng.choice([0, 1, rng.randrange(256)])),
              (0, 0x11, rng.choice([18, 18, rng.randrange(3, 26), rng.randrange(256)])),
              (0, 0x1C, rng.choice([0, rng.randrange(1, 101), rng.randrange(256)])),
              (0, 0x114, rng.choice([0, 1, 1, rng.randrange(256)]))]
    return w


def trial(e, rng, rid):
    recs = [bytearray(0x199) for _ in range(3)]
    for who, off, v in fields(rng, rid):
        recs[who][off] = v
    ptrs = e.place([bytes(r) for r in recs], current=1)
    combat = bytearray(rng.randrange(256) for _ in range(0x20))
    combat[0x0A:0x0E] = struct.pack('<HH', ptrs[2][1], ptrs[2][0])
    cseg, _ = e.alloc(0x20)
    e.wb(cseg * 16, bytes(combat))
    e.wb(e.rec_lin(0) + 0x183, struct.pack('<HH', 0, cseg))
    cell, _ = e.alloc(4)
    e.wb(cell * 16, struct.pack('<HH', ptrs[0][1], ptrs[0][0]))
    node = bytearray(rng.randrange(256) for _ in range(0x40))
    nseg, _ = e.alloc(0x40)
    e.wb(nseg * 16, bytes(node))
    cells = bytearray(rng.randrange(256) for _ in range(0x17))
    if rid == 73:
        cells[3] = rng.choice([0x20, 0, rng.randrange(256)])
    e.wb(e.ds(0x6B2E), bytes(cells))
    fight = rng.choice([0, 5, 5])
    e.set_dsb(0x4B49, fight)
    removed = rng.randrange(2)
    sides = SIDES.get(rid, 0)
    roll = rng.choice([1, 1, rng.randrange(1, sides + 1)]) if sides else 0
    calls = []

    def make(name, nbytes):
        def fn(em):
            calls.append([name] + [em.arg(k) for k in range(0, nbytes, 2)])
            em.pop_ret(nbytes, 0)
        return fn

    for name, off, nb in TRAPS:
        e.trap_ovr(off, make(name, nb))

    def dice(em):
        calls.append(['dice', em.arg(0) & 0xFF, em.arg(2) & 0xFF])
        em.pop_ret(4, roll)
    e.trap_ovr(UDB + 0x1216, dice)

    stub, _ = e.alloc(16)
    e.wb(stub * 16, b'\xcb')  # retf

    def entry41(em):
        calls.append(['table41'])
        em.pop_ret(0, 0)
    e.trap_start(stub, 0, entry41)
    e.wb(e.ds(0x6EDE), struct.pack('<HH', 0, stub))

    r = e.run(U65 + HANDLERS[rid], args=[cell, 0, nseg, 0, removed], ds=[(0x6B2E, 0x17)])
    return dict(id=rid, removed=removed, fight=fight, roll=roll,
                recs=[bytes(x).hex() for x in recs], combat=bytes(combat).hex(), node=bytes(node).hex(),
                cells=bytes(cells).hex(),
                out=dict(recs=r['recs'], ds=r['ds'], calls=calls))


def main():
    args = sys.argv[1:]
    out = args.pop()
    game = args[0] if args else None
    e = CokEmu(game)
    rng = random.Random(221)
    table41 = e.rb(e.ds(0x6EDE), 4).hex()  # the pointer as loaded (the program fills the table at run time)
    trials = [trial(e, rng, rid) for rid in HANDLERS for _ in range(40)]
    with open(out, 'w') as f:
        json.dump(dict(source='cok_effects_c1_oracle.py', table41=table41, trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials')


if __name__ == '__main__':
    main()
