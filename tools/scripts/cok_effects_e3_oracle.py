#!/usr/bin/env python3
"""CoK v1.2 effect handlers of unit tpov_0065 (lane s221 E3): one table-driven oracle over the handler table DS:6B94,
run under emulation (cok_oracle.py) on random records and DS cells, for CokEffectsE3Tests.

    python3 -P -E cok_effects_e3_oracle.py [GAMEDIR] OUT.json [IDS]

Each trial places three 0x199-byte records [c (the carrier), current, other] of random bytes (the far pointers
+0xE3 effects, +0x143 items, +0x147.. readied, +0x17F next and +0x183 combat zeroed), gives c a combat record
(c+0x183) whose +0x0A/+0x0C points at other, sets the DS cells 6B2E..6B44, the fight flag DS:4B49, DS:713C and the
round counter DS:714B at random, then far-calls the handler's routine (var c, node, removed). Routines that draw,
wait or change state elsewhere are trapped and logged in order with their argument words: tpov_00db:1285 (add
effect), :113a (saving throw, answers the trial's "save"), :00eb (status with text), :01e9 (remove effect), :1db7
(non-weapon damage), :1216 (dice: answers the sum of the trial's scripted draws, logged), tpov_00e6:1883 / :228c (text
lines), :2964 (actions end), :2888 (distance, answers 3), :2447 (effect search, answers not found), tpov_00db:01a8 (handler call), :20f7 (add with message), :21ea (heal,
answers 1), :1261 (dice as :1216), tpov_00e6:25f9 / :0d20 / :196a / :0af6 / :1697 / :07ba, :178b (append item: the item's bytes), System GetMem /
FreeMem (a private heap), tpov_00db:22b7 and
tpov_0116:0bcb / :0bf3 / :0c1b (display and list calls, logged). Anything else runs for
real; a trial that stops (an interrupt, no return) is kept with its error. The DS bytes 6B45..6BFF are watched too
(writes there are cells Core may not model). Nothing from the game is stored: records are random bytes, the output is
the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu  # noqa: E402
from por_emu import STACKSEG  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

U65 = 0x10BE8   # GAME.OVR file offset of unit tpov_0065
UDB = 0x33FAB   # tpov_00db
UE6 = 0x365A6   # tpov_00e6

# CoK id -> tpov_0065 routine offset (EffectHandlers.CokHandlers; the ids lanes D2 / C1 / D5 / S1 cover are left out)
HANDLERS = {
    1: 0x0124, 2: 0x0134, 3: 0x016A, 5: 0x3881, 7: 0x0208, 8: 0x0344, 9: 0x0379, 10: 0x03AE, 11: 0x03CD,
    12: 0x04B1, 13: 0x04C2, 14: 0x05BC, 15: 0x05C3, 16: 0x0625, 17: 0x062C, 18: 0x065D, 20: 0x0681, 21: 0x06B2,
    22: 0x0725, 23: 0x07B5, 25: 0x09B3, 26: 0x09E8, 27: 0x00F7, 31: 0x00F7, 51: 0x00F7, 52: 0x00F7, 53: 0x00F7, 28: 0x0A2F, 29: 0x0AB8, 30: 0x0AE0, 32: 0x0BC9,
    33: 0x0CF0, 34: 0x0D19, 35: 0x0D7C, 36: 0x0F3F, 37: 0x0F50, 39: 0x0F78, 40: 0x0FF7, 41: 0x1412, 42: 0x144C,
    43: 0x1469, 44: 0x1504, 47: 0x15A3, 48: 0x15CD, 49: 0x16EF, 50: 0x173A, 54: 0x176B, 55: 0x179C, 56: 0x17A3,
    57: 0x17C6, 58: 0x17EA, 59: 0x1891, 60: 0x18B9, 61: 0x1A72, 62: 0x1ACD, 63: 0x1B18, 64: 0x1C21, 65: 0x1C34,
    66: 0x1C54, 68: 0x1F97, 69: 0x200B, 89: 0x320F, 93: 0x325F, 95: 0x3328, 96: 0x334C, 97: 0x3361, 98: 0x336F,
    99: 0x3386, 100: 0x33A7, 101: 0x3406, 103: 0x3450, 106: 0x34DB, 107: 0x34F9, 112: 0x36E1, 113: 0x3768,
}

TRAPS = [  # (name, unit, offset, argument bytes)
    ('add', 0xDB, 0x1285, 12), ('save', 0xDB, 0x113A, 8), ('status', 0xDB, 0x00EB, 10), ('remove', 0xDB, 0x01E9, 10),
    ('damage', 0xDB, 0x1DB7, 10), ('line', 0xE6, 0x1883, 12), ('message', 0xE6, 0x228C, 10),
    ('distance', 0xE6, 0x2888, 8), ('find', 0xE6, 0x2447, 10),
    ('handler', 0xDB, 0x01A8, 12), ('addmsg', 0xDB, 0x20F7, 20), ('heal', 0xDB, 0x21EA, 8), ('healed', 0xE6, 0x25F9, 4),
    ('recalc', 0xE6, 0x0D20, 4), ('clear', 0xE6, 0x196A, 0), ('pos', 0x116, 0x0BCB, 4), ('pos2', 0x116, 0x0BF3, 4),
    ('pos3', 0x116, 0x0C1B, 4), ('show', 0xE6, 0x0AF6, 4), ('drop', 0xE6, 0x1697, 8), ('drop2', 0xE6, 0x178B, 8),
    ('22b7', 0xDB, 0x22B7, 10), ('07ba', 0xE6, 0x07BA, 4),
]
DICE = [(0xDB, 0x1216), (0xDB, 0x1261)]
POINTERS = [(0xE3, 4), (0x143, 4), (0x147, 0x34), (0x17F, 4), (0x183, 4)]
SMALL = [0, 0, 1, 2, 3, 5, 6, 0x0A, 0x12, 0x80, 0xFF]


def record(rng):
    b = bytearray(rng.choice(SMALL) if rng.randrange(3) else rng.randrange(256) for _ in range(0x199))
    for off, n in POINTERS:
        b[off:off + n] = bytes(n)
    b[0x18A] = rng.randrange(2)  # hostile: the side index DS:6B2C + side (tpov_00e6:268a) is 0 or 1 in play
    return b


def trial(e, rng, rid):
    recs = [record(rng) for _ in range(3)]
    ptrs = e.place([bytes(r) for r in recs], current=1)
    combat = bytearray(rng.randrange(256) for _ in range(0x20))
    combat[0x0A:0x0E] = struct.pack('<HH', ptrs[2][1], ptrs[2][0])
    cseg, _ = e.alloc(0x20)
    e.wb(cseg * 16, bytes(combat))
    e.wb(e.rec_lin(0) + 0x183, struct.pack('<HH', 0, cseg))
    cell, _ = e.alloc(4)
    e.wb(cell * 16, struct.pack('<HH', ptrs[0][1], ptrs[0][0]))
    node = bytearray(rng.randrange(256) for _ in range(0x40))
    node[3] = rng.choice(SMALL + [rng.randrange(256)])
    node[0x3D] = rng.randrange(1, 121)
    nseg, _ = e.alloc(0x40)
    e.wb(nseg * 16, bytes(node))
    cells = bytearray(rng.choice(SMALL) if rng.randrange(2) else rng.randrange(256) for _ in range(0x17))
    e.wb(e.ds(0x6B2E), bytes(cells))
    fight = rng.choice([0, 5, 5])
    e.set_dsb(0x4B49, fight)
    e.set_dsb(0x713C, rng.randrange(1, 256))
    e.set_dsb(0x714B, rng.choice([0, 0, 1, 2, rng.randrange(256)]))
    removed = rng.randrange(2)
    save = rng.randrange(2)
    calls = []
    draws = []

    def who(seg, off):
        return ptrs.index((seg, off)) if (seg, off) in ptrs else -1

    def make(name, nbytes):
        def fn(em):
            a = [em.arg(k) for k in range(0, nbytes, 2)]
            if name == 'add':
                calls.append([name, who(a[5], a[4]), a[3] & 0xFF, a[2], a[1] & 0xFF, a[0] & 0xFF])
                em.pop_ret(nbytes, 0)
            elif name == 'save':
                calls.append([name, who(a[3], a[2]), a[1] & 0xFF, a[0] & 0xFF, save])
                em.pop_ret(nbytes, save)
            elif name == 'distance':
                calls.append([name])
                em.pop_ret(nbytes, 3)
            elif name == 'find':
                calls.append([name, a[2] & 0xFF, who(a[4], a[3])])
                em.pop_ret(nbytes, 0)
            elif name == 'heal':
                calls.append([name, a[0] & 0xFF, a[1] & 0xFF, who(a[3], a[2])])
                em.pop_ret(nbytes, 1)
            elif name == 'handler':
                calls.append([name, a[5] & 0xFF, a[0] & 0xFF])
                em.pop_ret(nbytes, 0)
            elif name == 'drop2':  # tpov_00e6:178b(item, var record): the appended item's 0x3F bytes (s222 S2)
                calls.append([name, em.rb(a[1] * 16 + a[0], 0x3F).hex(), who(a[3], a[2])])
                em.pop_ret(nbytes, 0)
            elif name in ('status', 'remove', 'damage'):
                calls.append([name] + a + [who(a[-1], a[-2])])
                em.pop_ret(nbytes, 0)
            else:
                calls.append([name] + a)
                em.pop_ret(nbytes, 0)
        return fn

    for name, unit, off, nb in TRAPS:
        e.trap_ovr(e.stubs[unit][0] + off, make(name, nb))

    def dice(em):
        sides, count = em.arg(0) & 0xFF, em.arg(2) & 0xFF
        d = [rng.randrange(1, sides + 1) if sides else 0 for _ in range(count)]
        calls.append(['dice', sides, count, d])
        draws.extend(d)
        em.pop_ret(4, sum(d) & 0xFF)
    for unit, off in DICE:
        e.trap_ovr(e.stubs[unit][0] + off, dice)

    # System GetMem / FreeMem (START 0:A69F / 0:A6B4, as cok_effects_d5_oracle.py): a private heap, the block zeroed
    # (no draw, so the other trials keep their random stream); FreeMem logged (s222 S2, Spiritual Hammer id 23).
    def getmem(em):
        seg, off = em.alloc(em.arg(0))
        em.wb(seg * 16, bytes(em.arg(0)))
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(2, off)

    def freemem(em):
        calls.append(['free', em.arg(0)])
        em.pop_ret(6)
    e.trap_start(0, 0xA69F, getmem)
    e.trap_start(0, 0xA6B4, freemem)
    out = dict(id=rid, removed=removed, fight=fight, save=save,
               recs=[bytes(x).hex() for x in recs], combat=bytes(combat).hex(), node=bytes(node).hex(),
               cells=bytes(cells).hex(), round=e.dsb(0x714B), dsb713c=e.dsb(0x713C))
    # The stack reads 0 below the call: an unset local reads 0 (tpov_0065:0208's bonus without a weapon,
    # docs/re/original-bugs.md), not what the last trial left.
    e.wb(STACKSEG * 16 + 0xF000, bytes(0xFF0))
    try:
        r = e.run(U65 + HANDLERS[rid], args=[cell, 0, nseg, 0, removed],
                  ds=[(0x6B2C, 0x19), (0x6B45, 0xBB), (0x713C, 1), (0x714B, 1)], limit=2_000_000)
    except Exception as x:  # noqa: BLE001
        out['error'] = str(x)[:120]
        out['out'] = dict(calls=calls)
        return out
    out['out'] = dict(recs=r['recs'], ds=r['ds'], combat=e.rb(cseg * 16, 0x20).hex(), calls=calls, ax=r['ax'])
    return out


def main():
    args = sys.argv[1:]
    ids = None
    if args and all(a.isdigit() or ',' in a for a in args[-1:]) and not args[-1].endswith('.json'):
        ids = [int(x) for x in args.pop().split(',')]
    out = args.pop()
    game = args[0] if args else None
    rng = random.Random(0xE3)
    trials = []
    for rid in ids or HANDLERS:
        e = CokEmu(game)  # a fresh machine per handler and after a trial that stops (it may have written anywhere)
        for _ in range(40):
            t = trial(e, rng, rid)
            trials.append(t)
            if 'error' in t:
                e = CokEmu(game)
    with open(out, 'w') as f:
        json.dump(dict(source='cok_effects_e3_oracle.py', trials=trials), f, separators=(',', ':'))
    bad = sorted({t['id'] for t in trials if 'error' in t})
    print(len(trials), 'trials; errors in ids', bad)


if __name__ == '__main__':
    main()
