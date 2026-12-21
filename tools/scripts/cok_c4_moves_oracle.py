#!/usr/bin/env python3
"""Champions of Krynn v1.2: the fight's one-square move and the enemy count run by the program itself (por_emu.py,
unicorn) on made-up records and combat maps, for GoldBox.Core's CokMovesProgramTests (s221 lane C4).

Usage: python3 -P -E cok_c4_moves_oracle.py GAMEDIR OUT.json [COUNT]   (needs unicorn 2.x; inputs are untrusted data)

Records are made-up 0x199-byte CoK creatures (combat record pointer +0x183, in play +0x189, side +0x18A, autocombat
+0x18B, effect list +0xE3 of 9-byte nodes linked at +5) placed on a random arena (DS:6A2E, terrain bytes 0..15), slots
DS:623F + 4k (x, y, -, size; the count is slot 0's size byte DS:6242), record pointers DS:68D1 + 4k, the grid DS:63F3
rebuilt by tpov_0116:0375. The display flag DS:71AD is 0. DS:71A7 (the kender who yelled) is a random record or nil.
Kinds:
- count: tpov_00e6:26e2(range, creature): the enemies within range (tpov_0111:08d8 target list, side test
  tpov_00e6:2666), then with effect 0x5B on the creature the yeller DS:71A7 moved to the front. Out: the count and the
  slots DS:714C + i.
- move: tpov_0088:077a(dir, creature), the one-square move: cost DS:1EE4 (the game's table) of the destination's
  terrain, x 3 odd / x 2, the slot moved, the rebuild, combat +0x0F/+0x12 = 0, the step sound root:7EA0 (trapped), the
  guards tpov_0088:068f run for real with the note tpov_0088:19b6 and the attack tpov_0088:1a45 trapped (logged; the
  attack scribbles the attacker's combat +0x0A..+0x0D; with "kill" it drops the mover); the display tpov_0116:06be /
  096b / 0500 trapped; the helpless test tpov_00e6:0cdb and the effect search run.
- free: tpov_0088:0986(dir, creature), the free attacks before a step (s222 lane C1): the same scene, each record's
  readied weapon +0x147 nil or a made-up 63-byte item (type +0x2E of the weapon slot, readied +0x34 = 1, also the
  record's item list +0x143) so the weapon tests tpov_00e6:3043 / :30bd run; combat +0x10 mostly 0, facing +9 0..7;
  the attack :1a45 trapped as in move, the
  mover's panel tpov_00e6:0af6 trapped (logged).
The seed is fixed. Nothing from the game is stored: inputs are random, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC, COMBAT, NODE = 0x199, 0x20, 9
U0088, U0116, U00E6 = 0x14D6A, 0x3F310, 0x365A6
MOVE, NOTE, ATTACK = U0088 + 0x077A, U0088 + 0x19B6, U0088 + 0x1A45
COUNT = U00E6 + 0x26E2
FREE, PANEL = U0088 + 0x0986, U00E6 + 0x0AF6
ITEM, ITEMS = 0x3F, 0x5886
IN_VIEW, DRAW, REDRAW = U0116 + 0x06BE, U0116 + 0x096B, U0116 + 0x0500
SOUND = (0, 0x7EA0)
ARENA_PTR, SLOTS, PTRS, LIST, YELLER, SHOWN = 0x6A2E, 0x623F, 0x68D1, 0x714C, 0x71A7, 0x71AD
EFFECT_POOL = [0x33, 0x34, 0x35, 0x1F, 0x5B, 0x5B, 0x0B, 0x22, 0x4A, 0x4B, 0x01]


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        self.log, self.state, self.ptrs = [], {}, []
        e.trap_ovr(IN_VIEW, Emu.ret(4, 1))
        e.trap_ovr(DRAW, Emu.ret(8))
        e.trap_ovr(REDRAW, Emu.ret(6))
        e.trap_start(*SOUND, Emu.ret(2))
        e.trap_ovr(NOTE, self._note)
        e.trap_ovr(ATTACK, self._attack)
        e.trap_ovr(PANEL, self._panel)
        with open(find(gamedir, 'ITEMS'), 'rb') as f:
            self.table = f.read()[2:]  # the ITEMS file past its two-byte header, as the game loads it to DS:5886
        e.wb(e.ds(ITEMS), self.table)
        self.weapon_types = [t for t in range(len(self.table) // 16) if self.table[16 * t] == 0]

    def _panel(self, em):
        self.log.append(['panel', self.who(em.arg(2), em.arg(0))])
        em.pop_ret(4)

    def who(self, seg, off):
        for i, (rp, _cp) in enumerate(self.ptrs):
            if rp == (seg, off):
                return i
        return -1

    def _note(self, em):
        # tpov_0088:19b6(mover, guard): Ghidra's first parameter is the last pushed (the top of the stack)
        self.log.append(['note', self.who(em.arg(6), em.arg(4)), self.who(em.arg(2), em.arg(0))])
        em.pop_ret(8)

    def _attack(self, em):
        # tpov_0088:1a45(var done, nil, behind, defender, attacker): attacker deepest (args 14/16)
        e = self.e
        i = self.who(em.arg(16), em.arg(14))
        rp, cp = self.ptrs[i]
        self.log.append(['attack', i, self.who(em.arg(12), em.arg(10)), em.arg(8) & 0xFF, e.rb(lin(cp) + 4)[0],
                         e.rb(lin(rp) + 0x18F)[0], e.rb(lin(rp) + 0x190)[0]])
        e.wb(lin(cp) + 0x0A, b'\x5a\xa5\x33\xcc')
        if self.state.get('kill') == i:
            e.wb(lin(self.ptrs[0][0]) + 0x189, b'\0')
        e.wb(em.arg(2) * 16 + em.arg(0), b'\0')
        em.pop_ret(18)

    def rec(self, i):
        return self.e.rb(lin(self.ptrs[i][0]), REC)

    def combat(self, i):
        return self.e.rb(lin(self.ptrs[i][1]), COMBAT)

    def scene(self, rng, n):
        e = self.e
        e.reset_heap()
        self.log, self.state = [], {}
        arena = e.alloc(0x4E9)
        e.set_dsptr(ARENA_PTR, arena)
        cells = bytes(rng.choice([5, 5, 5, 5, 5, 9, 11, 13, 1, rng.randrange(16)]) for _ in range(1250))
        e.wb(lin(arena) + 7, cells)
        cx, cy = rng.randrange(3, 47), rng.randrange(3, 22)
        places, used = [], set()
        while len(places) < n:
            x, y = cx + rng.randint(-2, 2), cy + rng.randint(-2, 2)
            if (x, y) in used:
                continue
            used.add((x, y))
            places.append((x, y, rng.choice([1, 1, 1, 2])))
        recs, combats, effs = [], [], []
        self.ptrs = [(e.alloc(REC), e.alloc(COMBAT)) for _ in range(n)]
        for i in range(n):
            r = bytearray(rng.randrange(256) for _ in range(REC))
            c = bytearray(rng.randrange(256) for _ in range(COMBAT))
            r[0x189] = rng.choice([1, 1, 1, 1, 0])
            r[0x18A] = 0 if i == 0 else rng.choice([0, 1, 1, 1]) if rng.random() < 0.5 else rng.choice([0, 1])
            if i == 0:
                r[0x18A] = rng.choice([0, 1])
            r[0x18B] = rng.choice([0, 0, 1])
            c[0x06] = rng.choice([0, 1, 2, 3, 6, 9, 12, rng.randrange(256)])
            c[0x07] = rng.choice([0, 0, 1, 2])
            c[0x0F] = rng.choice([0, 0, 1, 2])
            c[0x12] = rng.choice([0, 0, 1])
            ids = [rng.choice(EFFECT_POOL) for _ in range(rng.choice([0, 0, 0, 1, 2]))]
            nodes = [e.alloc(NODE) for _ in ids]
            for k, p in enumerate(nodes):
                node = bytearray(rng.randrange(256) for _ in range(NODE))
                node[0] = ids[k]
                nxt = nodes[k + 1] if k + 1 < len(nodes) else (0, 0)
                node[5:9] = struct.pack('<HH', nxt[1], nxt[0])
                e.wb(lin(p), node)
            head = nodes[0] if nodes else (0, 0)
            r[0xE3:0xE7] = struct.pack('<HH', head[1], head[0])
            nxt = self.ptrs[i + 1][0] if i + 1 < n else (0, 0)
            r[0x17F:0x183] = struct.pack('<HH', nxt[1], nxt[0])
            cp = self.ptrs[i][1]
            r[0x183:0x187] = struct.pack('<HH', cp[1], cp[0])
            e.wb(lin(self.ptrs[i][0]), r)
            e.wb(lin(cp), c)
            recs.append(r)
            combats.append(c)
            effs.append([[x for x in e.rb(lin(p), 5)] for p in nodes])
        for k, ((x, y, s), (rp, _cp)) in enumerate(zip(places, self.ptrs), 1):
            e.wb(e.ds(SLOTS + 4 * k), [x, y, k, s])
            e.wb(e.ds(PTRS + 4 * k), struct.pack('<HH', rp[1], rp[0]))
        e.wb(e.ds(SLOTS), [0, 0, 0, n + 1])
        e.wb(e.ds(SLOTS + 4 * (n + 1)), [0xFF, 0xFF, 0, 0])
        e.wb(e.ds(PTRS + 4 * (n + 1)), bytes(4))
        e.call(U0116 + 0x0375)  # the grid DS:63F3 from the slots
        yeller = rng.choice([-1, -1] + list(range(n)))
        e.set_dsptr(YELLER, self.ptrs[yeller][0] if yeller >= 0 else (0, 0))
        e.set_dsb(SHOWN, 0)
        return {'cells': cells.hex(), 'places': [list(p) for p in places], 'records': [bytes(r).hex() for r in recs],
                'combats': [bytes(c).hex() for c in combats], 'effects': effs, 'yeller': yeller}


def count_case(o, rng):
    case = o.scene(rng, rng.randint(1, 8))
    rng_range = rng.choice([1, 1, 2, 3, 0xFF])
    p = o.ptrs[0][0]
    r = o.e.call(COUNT, [p[0], p[1], rng_range])[0] & 0xFF
    case.update(range=rng_range, result=r, slots=[o.e.dsb(LIST + i) for i in range(1, r + 1)])
    return case


def move_case(o, rng):
    n = rng.randint(1, 6)
    case = o.scene(rng, n)
    x, y, _s = case['places'][0]
    d = rng.randrange(8)
    case['dir'] = d
    if n > 1 and rng.random() < 0.2:
        o.state['kill'] = case['kill'] = rng.randrange(1, n)
    recs = [bytes.fromhex(h) for h in case['records']]
    combats = [bytes.fromhex(h) for h in case['combats']]
    p = o.ptrs[0][0]
    o.e.call(MOVE, [p[0], p[1], d])
    case['recordsAfter'] = {str(i): o.rec(i).hex() for i in range(n) if o.rec(i) != recs[i]}
    case['combatsAfter'] = {str(i): o.combat(i).hex() for i in range(n) if o.combat(i) != combats[i]}
    case['placesAfter'] = [[o.e.dsb(SLOTS + 4 * k), o.e.dsb(SLOTS + 4 * k + 1)] for k in range(1, n + 1)]
    case['log'] = o.log
    return case


def free_case(o, rng):
    n = rng.randint(2, 6)
    case = o.scene(rng, n)
    e = o.e
    weapons = {}
    for i in range(n):
        rp = o.ptrs[i][0]
        w = (0, 0)
        if i > 0 and rng.random() < 0.6:
            w = e.alloc(ITEM)
            item = bytearray(rng.randrange(256) for _ in range(ITEM))
            item[0x2E] = rng.choice([0x43] + o.weapon_types) if rng.random() < 0.8 else rng.choice(o.weapon_types)
            item[0x34] = 1
            item[0x2A:0x2E] = bytes(4)
            e.wb(lin(w), item)
            weapons[str(i)] = bytes(item).hex()
        for off in (0x143, 0x147):
            e.wb(lin(rp) + off, struct.pack('<HH', w[1], w[0]))
        c = bytearray.fromhex(case['combats'][i])
        c[0x10] = rng.choice([0, 0, 0, 1])  # turned (forced to flee)
        c[0x09] = rng.randrange(8)
        e.wb(lin(o.ptrs[i][1]), c)
        case['combats'][i] = bytes(c).hex()
        r = bytearray.fromhex(case['records'][i])
        r[0x143:0x147] = r[0x147:0x14B] = struct.pack('<HH', w[1], w[0])
        case['records'][i] = bytes(r).hex()
    case['weapons'] = weapons
    case['types'] = {str(t): e.rb(e.ds(ITEMS + 16 * t), 16).hex() for t in
                     sorted({int(h[0x2E * 2:0x2E * 2 + 2], 16) for h in weapons.values()})}
    d = rng.randrange(8)
    case['dir'] = d
    if rng.random() < 0.2:
        o.state['kill'] = case['kill'] = rng.randrange(1, n)
    recs = [bytes.fromhex(h) for h in case['records']]
    combats = [bytes.fromhex(h) for h in case['combats']]
    p = o.ptrs[0][0]
    e.call(FREE, [p[0], p[1], d])
    case['recordsAfter'] = {str(i): o.rec(i).hex() for i in range(n) if o.rec(i) != recs[i]}
    case['combatsAfter'] = {str(i): o.combat(i).hex() for i in range(n) if o.combat(i) != combats[i]}
    case['placesAfter'] = [[e.dsb(SLOTS + 4 * k), e.dsb(SLOTS + 4 * k + 1)] for k in range(1, n + 1)]
    case['log'] = o.log
    return case


def main():
    gamedir, outp = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 600
    o = Oracle(gamedir)
    rng = random.Random(0xC4C4)
    costs = [o.e.dsb(0x1EE4 + 4 * t) for t in range(16)]
    counts = [count_case(o, rng) for _ in range(count)]
    moves = [move_case(o, rng) for _ in range(count)]
    frees = [free_case(o, rng) for _ in range(count)]
    with open(outp, 'w') as f:
        json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00e6:26e2, tpov_0088:077a (guards tpov_0088:068f), tpov_0088:0986',
                   'costs': costs, 'count': counts, 'move': moves, 'free': frees}, f, indent=0)
    print('free %d (attacks %d, weapons %d)' % (len(frees), sum(1 for m in frees for x in m['log'] if x[0] == 'attack'),
                                               sum(len(m['weapons']) for m in frees)))
    print('count %d (front swaps %d), move %d (guarded %d, attacks %d), costs %s' % (
        len(counts), sum(1 for c in counts if c['yeller'] >= 0 and c['result'] > 1), len(moves),
        sum(1 for m in moves if m['log']), sum(1 for m in moves for x in m['log'] if x[0] == 'attack'), costs))


if __name__ == '__main__':
    main()
