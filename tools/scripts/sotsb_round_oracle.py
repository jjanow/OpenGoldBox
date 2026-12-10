#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the round start tpov_00c9:0000 (OVR 0x14EEA) run under unicorn on made-up records.

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    sotsb_round_oracle.py GAMEDIR [N] > round.json
    sotsb_round_oracle.py GAMEDIR --movement [N] > round-movement.json
    sotsb_round_oracle.py GAMEDIR --squares 1000 > round-squares.json
    sotsb_round_oracle.py GAMEDIR --order 600 > round-order.json

``--order`` (s155) is a fourth case set, its own seed, for the fight loop's turn order tpov_0089:0741 (OVR 0xBB2C): a
creature list DS:7D3C of 1-80 made-up records (link +0x19D, combat pointer +0x1A1, the initiative at combat +3: values
drawn from a few, so ties are common, sometimes negative), the 72 slots DS:8E2A - 4 + 4k read back after as list
indices (-1 empty), with RandSeed before and after (the 1d2 of a tie draws).

``--squares`` (s154) is a third case set, its own seed, for the square scan tpov_018b:0c80: the scan is not trapped;
each case pokes a made-up map (see TABLES below) and the round start runs whole, then the scan is called once more on
its own with four separate out bytes and the case's direction 0-8 (``scan``: slot, terrain, stinking 0x1D, cloudkill
0x1B). A creature with no slot gets a count of at most 7 (its icon size is the count; past 7 the program reads the DS
data after the icon cells).

``--movement`` (s153) is a second case set, its own seed, for the movement tpov_0151:25ea: Str 0x11 in 0-25 and
exceptional Str 0x1C in 0-100 (the strength code tpov_0151:11fe defined), an item list at +0x161 (0-4 items: next
+0x2A, type +0x2E, plus +0x32, readied +0x34, weight word +0x37) with the item table's class byte DS:7524 + 16 x type
poked per case (the table is loaded at run time: zero in the image), and an effect list at +0xFB (id +0, next +5) drawn
from 0x27 / 0x2A / 0x4A and others. The readied pointers +0x165.. stay null, so the attacks keep the proven path.

The routine runs whole on a 439-byte record with no items (item list +0x161 and readied +0x165.. null) and no effects
(+0xFB null): the attacks-left recalculation tpov_00c9:0df9, whole attacks tpov_00c9:0f12, the Dexterity adjustment
tpov_0151:117c, the dice tpov_0145:11c6 on Turbo Pascal's generator (RandSeed DS:599C), the movement
tpov_0151:25ea with the encumbrance cap tpov_0151:0396 and the effect searches tpov_0151:28c8 as they are. Trapped:
the effect trigger tpov_0145:0466 (returns; no creature carries an effect) and the square scan tpov_018b:0c80
(OVR 0x42450, the cast-allowed source: its second out byte is the case's ``square`` flag, the others 0). The surprise
mask is the word [DS:67CA] + 0x596 ($7ECB); the round counter DS:8DC7; the party movement modifier [DS:67CA] + 0x6E4.

Output: JSON {"cases": [...]}; each case has the record in (hex), seed, mask, round counter, party movement modifier,
square flag, and after the call: the combat record (22 bytes hex), the record bytes it changed, DS:87D6 / DS:87D7 and the seed.
Nothing from the game is stored: the records are random and the output is the program's answers.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1B7
ROUND_START = 0x14EEA     # tpov_00c9:0000
SQUARE_SCAN = 0x42450     # tpov_018b:0c80
TRIGGER = 0x3624E         # tpov_0145:0466
COMBAT = 0x1A1
# --squares: the scan's tables (made-up per case, poked over the image's): the terrain entries DS:1A9E + 4t (the move
# cost first) from t = 1 (entry 0 is the direction table's dy 5-8, DS:1A99 + 9 overlaps it; terrain 0 never reaches the
# cost test) running on into the icon cells DS:1B12 (size x 8 + cell x 2: dx, dy), as in the program; the
# slots DS:7EDF + 4k (x, y, -, size; slot 0's size byte DS:7EE2 is the count), the creature pointers DS:8571 + 4k,
# the slot grid DS:8093 (50 x 25) and the arena behind the far pointer DS:86CE (+7, 50 x 25).
TABLES, TABLES_LEN = 0x1AA2, 0x70 + 64
SLOTS, POINTERS, GRID, ARENA_PTR = 0x7EDF, 0x8571, 0x8093, 0x86CE
ARENA_W, ARENA_H = 50, 25
NULLED = [(0xFB, 4), (0x161, 4), (0x165, 52), (0x19D, 4)]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class RoundOracle:
    def __init__(self, gamedir, trap_scan=True):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(start, ovr)
        e.trap_ovr(TRIGGER, Emu.ret(6))
        if trap_scan:
            e.trap_ovr(SQUARE_SCAN, self._scan)
        self.square = 0

    def _scan(self, e):
        # (creature, 8, &a, &a, &cast_blocker, &other): the last pushed is arg(0)
        def put(k, v):
            off, seg = e.arg(k), e.arg(k + 2)
            e.wb(seg * 16 + off, [v])
        put(0, 0)
        put(4, self.square)
        put(8, 0x17)
        put(12, 0)
        e.pop_ret(22)

    def _chain(self, nodes, size, nxt):
        """A far-pointer list of nodes (each padded to size, link at +nxt); returns the head pointer's 4 bytes."""
        e = self.e
        head = bytes(4)
        for node in reversed(nodes):
            seg, off = e.alloc(size)
            buf = bytearray(size)
            buf[:len(node)] = node
            buf[nxt:nxt + 4] = head
            e.wb(seg * 16 + off, buf)
            head = off.to_bytes(2, 'little') + seg.to_bytes(2, 'little')
        return head

    def run(self, case, before_call=None):
        e = self.e
        e.reset_heap()
        view = e.alloc(0x800)
        e.set_dsptr(0x67CA, view)
        vlin = view[0] * 16 + view[1]
        e.wb(vlin + 0x596, case['mask'].to_bytes(2, 'little'))
        e.wb(vlin + 0x6E4, case['party_move'].to_bytes(2, 'little'))
        e.set_dsb(0x8DC7, case['round'])
        rec = e.alloc(REC)
        cr = e.alloc(22)
        data = bytearray(bytes.fromhex(case['record']))
        data[COMBAT:COMBAT + 4] = cr[1].to_bytes(2, 'little') + cr[0].to_bytes(2, 'little')
        for t in range(128):
            e.set_dsb(0x7524 + 16 * t, 0)
        for t, cls in case.get('classes', {}).items():
            e.set_dsb(0x7524 + 16 * int(t), cls)
        data[0x161:0x165] = self._chain([bytes.fromhex(x) for x in case.get('items', [])], 0x40, 0x2A)
        data[0xFB:0xFF] = self._chain([bytes([x]) for x in case.get('effects', [])], 9, 5)
        e.wb(rec[0] * 16, data)
        e.wb(cr[0] * 16, bytes.fromhex(case['combat']))
        self.square = case['square']
        e.set_dsw(0x599C, case['seed'] & 0xFFFF)
        e.set_dsw(0x599E, case['seed'] >> 16)
        self.rec = rec
        if before_call:
            before_call(case, rec)
        e.call(ROUND_START, [rec[0], rec[1]])
        out = dict(case)
        out['combat_after'] = e.rb(cr[0] * 16, 22).hex()
        after = e.rb(rec[0] * 16, REC)
        out['record_changed'] = {'%X' % i: after[i] for i in range(REC) if after[i] != data[i]}
        out['ds87d6'] = e.dsb(0x87D6)
        out['ds87d7'] = e.dsb(0x87D7)
        out['seed_after'] = e.dsw(0x599C) | e.dsw(0x599E) << 16
        return out

    def run_squares(self, case):
        """--squares: the map the scan reads set up from the case, then the round start whole (the scan not trapped)
        and the scan itself called once more with four separate out bytes and the case's direction."""
        e = self.e
        e.wb(e.ds(TABLES), bytes.fromhex(case['tables']))
        arena = bytearray([case['base']]) * (ARENA_W * ARENA_H)
        grid = bytearray(ARENA_W * ARENA_H)
        for x, y, t, k in case['cells']:
            arena[y * ARENA_W + x] = t
            grid[y * ARENA_W + x] = k
        e.wb(e.ds(GRID), grid)
        for k in range(1, 16):
            e.wb(e.ds(SLOTS + 4 * k), bytes(4))
            e.wb(e.ds(POINTERS + 4 * k), (0x100 + k).to_bytes(2, 'little') + (0x7000 + k).to_bytes(2, 'little'))
        x0, y0 = case['slot0']
        e.wb(e.ds(SLOTS), bytes([x0, y0, 0, case['count']]))   # slot 0's size byte is the count DS:7EE2
        for k, (x, y, size) in enumerate(case['slots'], 1):
            e.wb(e.ds(SLOTS + 4 * k), bytes([x, y, 0, size]))
        self.squares_arena = arena
        out = self.run(case, before_call=self._squares_pointers)
        # the scan on its own: (creature, dir, &slot, &terrain, &type 0x1D, &type 0x1B)
        outs = e.alloc(16)
        e.wb(outs[0] * 16, b'\xee' * 4)
        rec = self.rec
        e.call(SQUARE_SCAN, [rec[0], rec[1], case['dir'], outs[0], 0, outs[0], 1, outs[0], 2, outs[0], 3])
        out['scan'] = list(e.rb(outs[0] * 16, 4))
        return out

    def _squares_pointers(self, case, rec):
        e = self.e
        if case['me']:
            e.wb(e.ds(POINTERS + 4 * case['me']), rec[1].to_bytes(2, 'little') + rec[0].to_bytes(2, 'little'))
        a = e.alloc(7 + ARENA_W * ARENA_H)
        e.wb(a[0] * 16 + 7, self.squares_arena)
        e.set_dsptr(ARENA_PTR, a)


def cases(n, seed=13201):
    rng = random.Random(seed)
    out = []
    for i in range(n):
        r = bytearray(rng.randrange(256) for _ in range(REC))
        for off, size in NULLED:
            r[off:off + size] = bytes(size)
        r[COMBAT:COMBAT + 4] = bytes(4)
        if i % 4:
            r[0x17] = rng.choice([rng.randrange(0, 26), rng.randrange(256)])   # Dex, mostly in the table's range
        r[0x1A7] = rng.choice([0, 1, 1, 1, rng.randrange(256)])                # in play
        r[0x1A8] = rng.choice([0, 1, 2, 0xFF, rng.randrange(256)])             # hostile
        r[0x19B:0x19D] = rng.randrange(0x500).to_bytes(2, 'little')            # encumbrance word
        combat = bytearray(rng.randrange(256) for _ in range(22))
        if rng.randrange(2):
            combat[8] = 0
        out.append({'record': r.hex(), 'combat': combat.hex(), 'seed': rng.randrange(1 << 32),
                    'mask': rng.choice([0, 0, 1, 2, 3, rng.randrange(1 << 16)]), 'round': rng.randrange(256),
                    'party_move': rng.randrange(1 << 16), 'square': rng.choice([0, 0, 0, 1])})
    return out


def movement_cases(n, seed=15301):
    rng = random.Random(seed)
    out = []
    for c in cases(n, seed):
        r = bytearray(bytes.fromhex(c['record']))
        r[0x11] = rng.choice([rng.randrange(0, 26), 18, 18, rng.randrange(3, 19)])     # Str
        r[0x1C] = rng.choice([0, rng.randrange(0, 101), 100])                       # exceptional Str
        r[0xED] = rng.choice([12, 9, 6, 15, rng.randrange(256)])                   # base movement
        r[0x19B:0x19D] = rng.choice([rng.randrange(0x600), rng.randrange(0x4000), rng.randrange(0x10000)]
                                    ).to_bytes(2, 'little')
        if rng.randrange(3) == 0:
            r[0x1A8] = 0                                                           # party side (the modifier)
        items, classes = [], {}
        for _ in range(rng.choice([0, 1, 1, 2, 3, 4])):
            it = bytearray(0x3E)
            t = rng.randrange(128)
            it[0x2E] = t
            it[0x32] = rng.choice([0, 0, 1, 2, rng.randrange(256)])
            it[0x34] = rng.choice([0, 1, 1, rng.randrange(256)])
            it[0x37:0x39] = rng.choice([rng.randrange(0x97), rng.randrange(0x97, 400), rng.randrange(400, 0x10000),
                                        0x96, 0x97, 399, 400]).to_bytes(2, 'little')
            classes[str(t)] = rng.choice([2, 2, 2, 0, 1, 9])
            items.append(it.hex())
        effects = [rng.choice([0x27, 0x2A, 0x4A, rng.randrange(256)]) for _ in range(rng.choice([0, 0, 1, 2, 3]))]
        c.update(record=r.hex(), items=items, classes=classes, effects=effects)
        out.append(c)
    return out


def squares_cases(n, seed=15401):
    rng = random.Random(seed)
    out = []
    for c in cases(n, seed):
        tables = bytearray(rng.randrange(256) for _ in range(TABLES_LEN))
        for t in range(TABLES_LEN // 4):   # terrain t + 1
            tables[4 * t] = rng.choice([0, 1, 1, 2, 3, 5, 0xFF, rng.randrange(256)])
        for size in range(1, 8):
            for i in range(4):
                o = 0x70 + size * 8 + i * 2
                odd = rng.randrange(10) == 0
                tables[o] = rng.choice([0xFF, 2, rng.randrange(256)]) if odd and i else rng.choice([0, 1, 1, 0xFF] if i else [0])
                tables[o + 1] = rng.choice([0xFF, 2, rng.randrange(256)]) if odd else rng.choice([0, 1])
        count = rng.choice([1, 2, 3, 4, 6, 9, 12])
        me = rng.choice([0] + [rng.randrange(1, count + 1)] * 6)
        if me == 0:
            # no slot: the icon size is the count, and past 7 the program reads the DS data after the icon cells
            # (the engine's table stops there, [?]): kept within 1-7
            count = min(count, rng.randrange(1, 8))
        slots = []
        for k in range(1, count + 1):
            x = rng.randrange(1, 48) if rng.randrange(5) else rng.choice([0, 48, 49, 50, 0xFF, rng.randrange(256)])
            y = rng.randrange(1, 23) if rng.randrange(5) else rng.choice([0, 23, 24, 25, 0xFF, rng.randrange(256)])
            slots.append([x, y, rng.choice([0, 1, 1, 2, 3, 4, 4, 4, 4, 5, 6, 7])])
        slot0 = [rng.choice([0, rng.randrange(50)]), rng.choice([0, rng.randrange(25)])]
        cx, cy = slots[me - 1][:2] if me else slot0
        terrains = [0, 0x17, 0x1B, 0x1B, 0x1D, 0x1D, 0x1D, 0x1C, 0x1E]
        cells = {}
        for _ in range(rng.choice([0, 2, 6, 12, 20])):
            x, y = (cx + rng.randrange(-2, 4)) & 0xFF, (cy + rng.randrange(-2, 4)) & 0xFF
            if x < ARENA_W and y < ARENA_H:
                k = rng.choice([0, 0, 0, me, me, rng.randrange(1, count + 1), rng.randrange(256)])
                cells[(x, y)] = [x, y, rng.choice(terrains + [rng.randrange(1, TABLES_LEN // 4 + 1)]), k]
        c.update(tables=tables.hex(), base=rng.choice([0x17, 0x17, 0x1D, 0x1B, 0, rng.randrange(1, TABLES_LEN // 4 + 1)]),
                 cells=list(cells.values()), count=count, me=me, slots=slots, slot0=slot0, dir=rng.randrange(9))
        out.append(c)
    return out


ORDER = 0xBB2C            # tpov_0089:0741
ORDER_SLOTS = 0x8E2A        # DS:8E2A - 4 + 4k, k = 1..0x48 (far pointers)


def order_cases(n):
    rng = random.Random(0x5E3D0141)
    out = []
    for _ in range(n):
        count = rng.choice([1, 2, 3, rng.randint(4, 12), rng.randint(10, 40), rng.randint(60, 80)])
        pool = rng.sample(range(-3, 21), rng.choice([1, 2, 3, 6]))
        inits = [rng.choice(pool) for _ in range(count)]
        out.append({'seed': rng.getrandbits(32), 'initiatives': inits})
    return out


def run_order(o, case):
    e = o.e
    e.reset_heap()
    ptrs = []
    for v in case['initiatives']:
        rec = e.alloc(REC)
        cr = e.alloc(22)
        e.wb(cr[0] * 16 + cr[1], bytes(22))
        e.wb(cr[0] * 16 + cr[1] + 3, [v & 0xFF])
        ptrs.append(rec)
        e.wb(rec[0] * 16 + rec[1] + COMBAT, cr[1].to_bytes(2, 'little') + cr[0].to_bytes(2, 'little'))
    for i, rec in enumerate(ptrs):
        nxt = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
        e.wb(rec[0] * 16 + rec[1] + 0x19D, nxt[1].to_bytes(2, 'little') + nxt[0].to_bytes(2, 'little'))
    e.set_dsptr(0x7D3C, ptrs[0])
    for k in range(0x48):  # garbage the routine must clear
        e.set_dsw(ORDER_SLOTS + 4 * k, 0x1234)
        e.set_dsw(ORDER_SLOTS + 4 * k + 2, 0x5678)
    e.set_dsw(0x599C, case['seed'] & 0xFFFF)
    e.set_dsw(0x599E, case['seed'] >> 16)
    e.call(ORDER)
    index = {(seg, off): i for i, (seg, off) in enumerate(ptrs)}
    slots = []
    for k in range(0x48):
        off, seg = e.dsw(ORDER_SLOTS + 4 * k), e.dsw(ORDER_SLOTS + 4 * k + 2)
        slots.append(-1 if (off, seg) == (0, 0) else index.get((seg, off), -2))
    out = dict(case)
    out['slots'] = slots
    out['seed_after'] = e.dsw(0x599C) | e.dsw(0x599E) << 16
    return out


def main():
    gamedir = sys.argv[1]
    if '--order' in sys.argv[2:]:
        rest = [a for a in sys.argv[2:] if a != '--order']
        o = RoundOracle(gamedir)
        res = [run_order(o, c) for c in order_cases(int(rest[0]) if rest else 600)]
        json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routine': 'tpov_0089:0741', 'cases': res},
                  sys.stdout, separators=(',', ':'))
        return
    movement = '--movement' in sys.argv[2:]
    squares = '--squares' in sys.argv[2:]
    rest = [a for a in sys.argv[2:] if a not in ('--movement', '--squares')]
    n = int(rest[0]) if rest else 400
    o = RoundOracle(gamedir, trap_scan=not squares)
    if squares:
        res = [o.run_squares(c) for c in squares_cases(n)]
    else:
        res = [o.run(c) for c in (movement_cases(n) if movement else cases(n))]
    json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routine': 'tpov_00c9:0000', 'cases': res},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
