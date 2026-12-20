#!/usr/bin/env python3
"""CoK v1.2 effect handlers of group D2 (docs/re/cok-effects.md section 4, lane D2 s220) run under emulation
(cok_oracle.py) on random records and DS cells, for CokEffectsD2Tests.

    python3 -P -E cok_effects_d2_oracle.py [GAMEDIR] OUT.json

Each trial places three zeroed 0x199-byte records [c (the carrier), current, other], gives c a combat record
(c+0x183) whose +0x0A/+0x0C points at other, sets the fields the handler reads to random values and the DS cells
6B2E..6B44 at random, then far-calls the handler (var c, node, removed). Routines that draw, wait or change state
elsewhere are trapped and logged with their argument words: tpov_00db:1285 (add effect), :113a (saving throw,
answers the trial's "save"), :00eb (status with text), :01e9 (remove effect), :1db7 (non-weapon damage),
tpov_00e6:1883 / :228c (text lines), :2964 (actions end), :2888 (distance). Nothing from the game is stored: records
are random bytes, the output is the program's answers.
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

# id -> (tpov_0065 routine offset, record fields of c / other randomised: [(who, offset, values)])
HANDLERS = {
    81: 0x3009, 86: 0x31BC, 87: 0x31CF, 88: 0x31E2, 91: 0x3258, 94: 0x32A8, 102: 0x3449, 105: 0x349C,
    108: 0x3619, 109: 0x363C, 110: 0x3643, 111: 0x3692, 114: 0x376F, 115: 0x37B0, 116: 0x37E8, 117: 0x37FC,
    118: 0x386A, 119: 0x3876, 120: 0x3888,
}
SAVES = {81, 86, 87, 88}

TRAPS = [  # (name, file offset, argument bytes)
    ('add', UDB + 0x1285, 12), ('save', UDB + 0x113A, 8), ('status', UDB + 0x00EB, 10), ('remove', UDB + 0x01E9, 10),
    ('damage', UDB + 0x1DB7, 10), ('line', UE6 + 0x1883, 12), ('message', UE6 + 0x228C, 10),
    ('endactions', UE6 + 0x2964, 4), ('distance', UE6 + 0x2888, 8),
]


def fields(rng, rid):
    """The (record index, offset, value) writes of a trial: 0 = c, 2 = other."""
    b = lambda: rng.randrange(256)  # noqa: E731
    w = []
    if rid in (81, 88):
        w += [(2, 0x5A, rng.choice([0, 1, 2, 5, 0x80, 0xFF, b()]))]
    if rid == 94:
        w += [(0, 0x19, rng.randrange(4, 26))]  # below 4 the program adds an unset local (original bug)
    if rid == 105:
        w += [(2, 0x13F, b()), (0, 0xFD, b())]
    if rid == 110:
        w += [(0, 0x100, rng.randrange(1, 100)), (0, 0x108, rng.randrange(0, 100)), (0, 0x5F, b()),
              (0, 0x5A, rng.choice([6, 6, b()])), (0, 0xD7, rng.randrange(0, 20))]
        w += [(0, 0xF9 + k, rng.choice([0, 0, rng.randrange(1, 30)])) for k in range(7)]
    if rid == 111:
        w += [(0, 0xE7, rng.choice([0xB3, 0xB3, b()])), (0, 0x18B, b())]
    if rid == 114:
        w += [(2, 0x140, b()), (0, 0x197, b())]
    if rid in (115, 117):
        w += [(2, 0x13F, b()), (2, 0xDA, rng.choice([0, b()]))]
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
    node[0x3D] = rng.randrange(1, 121)
    nseg, _ = e.alloc(0x40)
    e.wb(nseg * 16, bytes(node))
    cells = bytes(rng.randrange(256) for _ in range(0x17))
    cells = bytearray(cells)
    if rid == 94:
        cells[0x6B43 - 0x6B2E] = rng.randrange(0, 6)
    e.wb(e.ds(0x6B2E), bytes(cells))
    fight = rng.choice([0, 5, 5])
    e.set_dsb(0x4B49, fight)
    e.set_dsb(0x713C, rng.randrange(1, 256))
    removed = rng.randrange(2)
    save = rng.randrange(2)
    calls = []

    def who(seg, off):
        return ptrs.index((seg, off)) if (seg, off) in ptrs else -1

    def make(name, nbytes):
        def fn(em):
            a = [em.arg(k) for k in range(0, nbytes, 2)]
            if name == 'add':
                calls.append([name, who(a[5], a[4]), a[3] & 0xFF, a[2], a[1] & 0xFF, a[0] & 0xFF])
                em.pop_ret(nbytes, 0)
            elif name == 'save':
                calls.append([name, who(a[3], a[2]), a[1] & 0xFF, a[0] & 0xFF])
                em.pop_ret(nbytes, save)
            elif name == 'distance':
                calls.append([name])
                em.pop_ret(nbytes, 3)
            else:
                calls.append([name] + a)
                em.pop_ret(nbytes, 0)
        return fn

    for name, off, nb in TRAPS:
        e.trap_ovr(off, make(name, nb))
    r = e.run(U65 + HANDLERS[rid], args=[cell, 0, nseg, 0, removed], ds=[(0x6B2E, 0x17), (0x713C, 1)])
    return dict(id=rid, removed=removed, fight=fight, save=save,
                recs=[bytes(x).hex() for x in recs], combat=bytes(combat).hex(), node=bytes(node).hex(),
                cells=bytes(cells).hex(),
                out=dict(recs=r['recs'], ds=r['ds'], combat=e.rb(cseg * 16, 0x20).hex(), calls=calls))


def main():
    args = sys.argv[1:]
    out = args.pop()
    game = args[0] if args else None
    e = CokEmu(game)
    rng = random.Random(220)
    trials = [trial(e, rng, rid) for rid in HANDLERS for _ in range(12)]
    with open(out, 'w') as f:
        json.dump(dict(source='cok_effects_d2_oracle.py', trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials')


if __name__ == '__main__':
    main()
