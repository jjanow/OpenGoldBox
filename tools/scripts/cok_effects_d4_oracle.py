#!/usr/bin/env python3
"""CoK v1.2 effect handlers of group D4 (s221 lane D4; docs/re/cok-effects.md section 2) run under emulation
(cok_oracle.py) on random records, for CokEffectsD4Tests:

    python3 -P -E cok_effects_d4_oracle.py [GAMEDIR] OUT.json

Handlers: id 4 tpov_00ba:4ab8, 72 tpov_0065:24f4, 77 :29d5, 79 :2b5f, 82 :303c; and tpov_00ba:575d (the scroll spell
removal). Each trial places five zeroed 0x199-byte records [c (the carrier), current, a, b, d] (list DS:609A in that
order), each with a combat record (+0x183), random sides (+0x18A), levels (+0xD6), NPC bytes (+0xE7), auto-combat
(+0x18B) and in-play bytes (+0x189), and a random set of carried effects among 0x5C, 0x6F, 0x76, 0x77 (answered by
the trapped lookup tpov_00e6:2447; the adds below join the set). Trapped and logged with their arguments:
tpov_00db:113a (save, a random answer), :1216 / :1261 (dice, random answers), :1db7 (damage), :20f7 (effect add with
its text), :1285 (effect add), tpov_00e6:1883 (line), :228c (effect message), :2964 (actions end), :1b5b / :1ba6
(flight), :1697 (item leaves); tpov_0116:0bcb / 0bf3 / 0c1b (x, y, icon size: 0, 0, 1); tpov_0111:08d8 (the area
search: a random list, c first, written to DS:6A30 / 6A32 / 68D1); the pick CALLF [DS:6E3A] (a random target and done
flag to DS:6FEB / DS:742E). Nothing from the game is stored: records are random bytes, the output is the program's
answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu  # noqa: E402

U65 = 0x10BE8   # GAME.OVR file offset of unit tpov_0065
UBA = 0x2DC0B   # tpov_00ba
UDB = 0x33FAB   # tpov_00db
UE6 = 0x365A6   # tpov_00e6

HANDLERS = {4: UBA + 0x4AB8, 72: U65 + 0x24F4, 77: U65 + 0x29D5, 79: U65 + 0x2B5F, 82: U65 + 0x303C}
EFFECTS = [0x5C, 0x6F, 0x76, 0x77]
N = 5

TRAPS = [  # (name, file offset, argument bytes)
    ('save', UDB + 0x113A, 8), ('dice', UDB + 0x1216, 4), ('ddice', UDB + 0x1261, 4), ('damage', UDB + 0x1DB7, 10),
    ('add', UDB + 0x20F7, 20), ('add1285', UDB + 0x1285, 12), ('line', UE6 + 0x1883, 12),
    ('message', UE6 + 0x228C, 10), ('end', UE6 + 0x2964, 4), ('cell', UE6 + 0x1B5B, 2), ('fly', UE6 + 0x1BA6, 12),
    ('find', UE6 + 0x2447, 10), ('x', 0x3FEDB, 4), ('y', 0x3FF03, 4), ('size', 0x3FF2B, 4), ('search', 0x3F031, 14),
    ('drop', UE6 + 0x1697, 8),
]


def pstr(e, seg, off):
    lin = seg * 16 + off
    n = e.rb(lin)[0]
    return e.rb(lin + 1, n).decode('latin-1')


def trial(e, rng, rid):
    b = lambda: rng.randrange(256)  # noqa: E731
    recs = [bytearray(0x199) for _ in range(N)]
    for r in recs:
        r[0x18A] = rng.randrange(2)
        r[0xD6] = rng.choice([0, 1, 2, 3, 4, 7, 0xFF, 0x80, b()])
        r[0xE7] = rng.choice([0, 0x7F, 0x80, 0xB2, 0xB3, b()])
        r[0x18B] = b()
        r[0x189] = rng.choice([0, 1, 1])
    ptrs = e.place([bytes(r) for r in recs], current=1)
    combats = []
    for i in range(N):
        cseg, _ = e.alloc(0x20)
        combat = bytearray(b() for _ in range(0x20))
        combat[0x0A:0x0E] = bytes(4)
        e.wb(cseg * 16, bytes(combat))
        e.wb(e.rec_lin(i) + 0x183, struct.pack('<HH', 0, cseg))
        combats.append((cseg, bytes(combat)))
    e.placed = [e.rb(e.rec_lin(i), 0x199) for i in range(N)]
    has = {(i, x) for i in range(N) for x in EFFECTS if rng.random() < 0.2}
    has0 = sorted(has)
    cell, _ = e.alloc(4)
    e.wb(cell * 16, struct.pack('<HH', ptrs[0][1], ptrs[0][0]))
    node = bytearray(b() for _ in range(0x10))
    node[3] = rng.choice([0, 1, 3, b()])
    nseg, _ = e.alloc(0x10)
    e.wb(nseg * 16, bytes(node))
    fight = rng.choice([0, 5, 5])
    e.set_dsb(0x4B49, fight)
    rc = rng.choice([0, 0, 1, 2])
    e.set_dsb(0x714B, rc)
    removed = rng.randrange(2)
    others = list(range(1, N))
    rng.shuffle(others)
    # 77 reads the second slot whatever the count (a stale one with one listed): give it two at least
    listed = [0] + others[:rng.randrange(1 if rid == 77 else 0, N)]
    picks = [(rng.choice([None, 2, 3, 4, 1]), rng.choice([0, 1, 1, 1])) for _ in range(3)]
    pick_i = [0]
    calls = []
    dice = []

    def who(seg, off):
        return ptrs.index((seg, off)) if (seg, off) in ptrs else -1

    def make(name, nbytes):
        def fn(em):
            a = [em.arg(k) for k in range(0, nbytes, 2)]
            ret = 0
            if name == 'save':
                ret = rng.randrange(2)
                calls.append([name, who(a[3], a[2]), a[1] & 0xFF, a[0] & 0xFF, ret])
            elif name in ('dice', 'ddice'):
                count, sides = (a[1] & 0xFF, a[0] & 0xFF) if name == 'dice' else (a[1] & 0xFF, a[0] & 0xFF)
                ret = rng.randrange(1, sides * max(count, 1) + 1) if sides else 0
                dice.append([name, a[1] & 0xFF, a[0] & 0xFF, ret])
            elif name == 'damage':
                calls.append([name, who(a[4], a[3]), a[2] & 0xFF, a[1] & 0xFF, a[0] & 0xFF])
            elif name == 'add':
                t = who(a[9], a[8])
                calls.append([name, t, a[7] & 0xFF, a[6], a[5] & 0xFF, a[4] & 0xFF, a[3] & 0xFF, a[2] & 0xFF,
                              pstr(em, a[1], a[0])])
                has.add((t, a[7] & 0xFF))
            elif name == 'add1285':
                t = who(a[5], a[4])
                calls.append([name, t, a[3] & 0xFF, a[2], a[1] & 0xFF, a[0] & 0xFF])
                has.add((t, a[3] & 0xFF))
            elif name == 'line':
                calls.append([name, who(a[5], a[4]), pstr(em, a[3], a[2]), a[1] & 0xFF, a[0] & 0xFF])
            elif name == 'message':
                calls.append([name, who(a[4], a[3]), pstr(em, a[1], a[0])])
            elif name == 'end':
                calls.append([name, who(a[1], a[0])])
            elif name == 'find':
                ret = 1 if (who(a[4], a[3]), a[2] & 0xFF) in has else 0
            elif name == 'size':
                ret = 1
            elif name == 'search':
                calls.append([name, a[4], a[3] & 0xFF, a[2] & 0xFF])
                e.set_dsb(0x6A32, len(listed))
                for k, i in enumerate(listed, 1):
                    e.set_dsb(0x6A30 + 3 * k, k)
                    e.set_dsptr(0x68D1 + 4 * k, ptrs[i])
            elif name == 'drop':
                calls.append([name, who(a[1], a[0])])
            em.pop_ret(nbytes, ret)
        return fn

    for name, off, nb in TRAPS:
        e.trap_ovr(off, make(name, nb))

    pseg, _ = e.alloc(16)
    e.wb(pseg * 16, b'\xcb')

    def pick(em):
        a = [em.arg(k) for k in range(0, 8, 2)]
        t, done = picks[min(pick_i[0], len(picks) - 1)]
        pick_i[0] += 1
        calls.append(['pick', a[3] & 0xFF, a[2] & 0xFF, -1 if t is None else t, done])
        e.set_dsptr(0x6FEB, (0, 0) if t is None else ptrs[t])
        em.wb(a[1] * 16 + a[0], bytes([done]))
        em.pop_ret(8, 0)
    e.trap_start(pseg, 0, pick)
    e.set_dsptr(0x6E3A, (pseg, 0))

    r = e.run(HANDLERS[rid], args=[cell, 0, nseg, 0, removed], ds=[(0x6B2E, 0x17)])
    out_comb = []
    for cseg, before in combats:
        now = e.rb(cseg * 16, 0x20)
        o_off, o_seg = struct.unpack('<HH', now[0x0A:0x0E])
        out_comb.append([who(o_seg, o_off) if (o_seg or o_off) else None, now[1], now[0x10],
                         int(now[0x0A:0x0E] != before[0x0A:0x0E])])
    return dict(id=rid, removed=removed, fight=fight, round=rc, recs=[bytes(x).hex() for x in recs],
                combat=[c.hex() for _, c in combats], has=has0, listed=listed, picks=picks,
                node=bytes(node).hex(), dice=dice,
                out=dict(recs=r['recs'], node=e.rb(nseg * 16, 0x10).hex(), combat=out_comb, calls=calls))


def scroll_trial(e, rng):
    """tpov_00ba:575d(spell, item, creature): the item's spell bytes +0x3C..+0x3E, the count +0x2F."""
    ptrs = e.place([bytes(0x199)], current=0)
    item = bytearray(rng.randrange(256) for _ in range(0x40))
    spell = rng.randrange(1, 0x80)
    for k in range(3):
        item[0x3C + k] = rng.choice([spell, spell | 0x80, rng.randrange(256)])
    item[0x2F] = rng.choice([99, 100, 101, 0, rng.randrange(256)])
    iseg, _ = e.alloc(0x40)
    e.wb(iseg * 16, bytes(item))
    calls = []
    e.trap_ovr(UE6 + 0x1697, lambda em: (calls.append(['drop']), em.pop_ret(8, 0)))
    seg, off = ptrs[0]
    e.run(UBA + 0x575D, args=[seg, off, iseg, 0, spell])
    return dict(spell=spell, item=bytes(item).hex(), out=dict(item=e.rb(iseg * 16, 0x40).hex(), calls=calls))


def main():
    args = sys.argv[1:]
    out = args.pop()
    game = args[0] if args else None
    e = CokEmu(game)
    rng = random.Random(221)
    trials = [trial(e, rng, rid) for rid in HANDLERS for _ in range(200 if rid == 4 else 60)]
    scrolls = [scroll_trial(e, rng) for _ in range(80)]
    with open(out, 'w') as f:
        json.dump(dict(source='cok_effects_d4_oracle.py', trials=trials, scrolls=scrolls), f, separators=(',', ':'))
    print(len(trials), 'trials', len(scrolls), 'scrolls')


if __name__ == '__main__':
    main()
