#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the round start tpov_00c9:0000 (OVR 0x14EEA) run under unicorn on made-up records.

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    sotsb_round_oracle.py GAMEDIR [N] > round.json
    sotsb_round_oracle.py GAMEDIR --movement [N] > round-movement.json
    sotsb_round_oracle.py GAMEDIR --squares 1000 > round-squares.json
    sotsb_round_oracle.py GAMEDIR --order 600 > round-order.json
    sotsb_round_oracle.py GAMEDIR --turn 600 > round-turn.json
    sotsb_round_oracle.py GAMEDIR --endround 600 > round-end.json
    sotsb_round_oracle.py GAMEDIR --step 1000 > round-step.json
    sotsb_round_oracle.py GAMEDIR --dispel 600 > round-dispel.json
    sotsb_round_oracle.py GAMEDIR --free 800 > round-free.json
    sotsb_round_oracle.py GAMEDIR --guards 600 > round-guards.json
    sotsb_round_oracle.py GAMEDIR --flee 600 > round-flee.json
    sotsb_round_oracle.py GAMEDIR --swallow 600 > round-swallow.json
    sotsb_round_oracle.py GAMEDIR --dispel-pass 600 > round-dispel-pass.json
    sotsb_round_oracle.py GAMEDIR --dice 1000 > round-dice.json
    sotsb_round_oracle.py GAMEDIR --attack 1000 > round-attack.json
    sotsb_round_oracle.py GAMEDIR --aim 1000 > round-aim.json
    sotsb_round_oracle.py GAMEDIR --acquire 1000 > round-acquire.json
    sotsb_round_oracle.py GAMEDIR --postpone 1000 > round-postpone.json
    sotsb_round_oracle.py GAMEDIR --terrain 1000 > round-terrain.json
    sotsb_round_oracle.py GAMEDIR --aistep 1000 > round-aistep.json

``--free`` / ``--guards`` / ``--flee`` (s156): the free attacks tpov_00c9:0902, the guards :060e and the flee :0d3b on
a real map (MovesOracle): a mover and 1-7 creatures around it, the grid rebuilt by the program, the target lists, cone,
helpless test, effect searches and movement run as they are; attack, note, trigger 1 (``block``), out of play, end of
actions and display trapped and logged.

``--dispel`` (s156): Dispel Magic tpov_0113:3337 with no targets and the three cloud lists (DS:8D95 0x1B, DS:8D8D 0x1A,
DS:8D91 0x1D) made up around the aimed square, every roll failing (DispelOracle): the tried flags and the generator.

``--step`` (s156): the AI's step test tpov_0090:06bb on a --squares map (its own seed) with the record's highest level
+0xEE, effects +0xFB (0x1E / 0x3F / 0x39 / 0x63 and Curse's ids), the combat record's movement +6, forced flee +0x10 and
step row +0x15, the attempt and base direction; the saving throw tpov_0145:1137 trapped (answers ``save``, logged).

``--turn`` and ``--endround`` (s156) are two more case sets, their own seeds, for the turn tpov_0089:089e and the end
of round tpov_0089:0f61: every callee trapped and logged in order (TurnOracle), the traps applying the case's writes
(an effect at trigger 7 / 0x0F / 0x13 that ends the turn, sets initiative 0x14 or makes a creature dying; a
recalculation that changes the spell byte; a terrain check that takes a creature out of play), the end of round's
HP percentage tpov_00c9:2a58, dying check tpov_0151:35cb(0) and team count tpov_0151:2b1c run as they are; the
yes/no question answers the case's key.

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
import struct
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


# ---- --turn / --endround (s156): the turn tpov_0089:089e and the end of round tpov_0089:0f61 ----------------------------
TURN = 0xBC89             # tpov_0089:089e
T_VISIBLE = 0x41EAD       # tpov_018b:06dd (byte, creature): a cell in view
T_VIEW = 0x42AD7          # tpov_018b:1307 (1, 2, creature)
T_RECALC = 0x3A292        # tpov_0151:2141 (creature)
T_PANEL = 0x38DE0         # tpov_0151:0c8f (creature)
T_MENU = 0xBDF0           # tpov_0089:0a05 (creature)
T_AI = 0xCF91             # tpov_0090:000f (creature)
T_X, T_Y = 0x42380, 0x423A8   # tpov_018b:0bb0 / :0bd8 (creature): its x / y
T_CELL = 0x41A6D          # tpov_018b:029d (y, x): the cell redrawn
END_ROUND = 0xC34C        # tpov_0089:0f61
E_CLOCK = 0x2BA0D         # tpov_010c:033b (1, 1)
E_TERRAIN = 0x36A3A       # tpov_0145:0c52 (flag, creature)
E_PRINT = 0x39834         # tpov_0151:16e3 (text)
E_REDRAW = 0x42129        # tpov_018b:0959 (8, 0xFF, y, x)
E_ASK = 0x3EA58           # tpov_016b:1885 (2, 15, 10, 13, text): the yes/no question


class TurnOracle(RoundOracle):
    """Every callee of the turn / the end of round trapped and logged; the traps apply the case's writes (an effect
    that ends the turn, a recalculation that changes the spell byte, a terrain check that kills) so the order of the
    steps shows in the results. The end of round's own helpers (the HP percentage tpov_00c9:2a58, the dying check
    tpov_0151:35cb(0), the team count tpov_0151:2b1c) run as they are."""

    def __init__(self, gamedir):
        super().__init__(gamedir, trap_scan=True)
        e = self.e
        e.trap_ovr(TRIGGER, self._trigger)
        e.trap_ovr(T_VISIBLE, lambda e: self._log(e, ['visible'], 6, self.case.get('visible', 0)))
        e.trap_ovr(T_VIEW, lambda e: self._log(e, ['view', e.arg(0) & 0xFF, e.arg(2) & 0xFF], 8))
        e.trap_ovr(T_RECALC, lambda e: self._log(e, ['recalc'], 4, writes='recalc'))
        e.trap_ovr(T_PANEL, lambda e: self._log(e, ['panel', e.dsb(0x8E28)], 4))
        e.trap_ovr(T_MENU, lambda e: self._log(e, ['menu', self._combat(0)], 4))
        e.trap_ovr(T_AI, lambda e: self._log(e, ['ai', self._combat(0)], 4))
        e.trap_ovr(T_X, Emu.ret(4, 0x11))
        e.trap_ovr(T_Y, Emu.ret(4, 0x07))
        e.trap_ovr(T_CELL, lambda e: self._log(e, ['cell', e.arg(2) & 0xFF, e.arg(0) & 0xFF], 4))
        e.trap_ovr(E_CLOCK, lambda e: self._log(e, ['clock', e.arg(2) & 0xFF, e.arg(0) & 0xFF], 4))
        e.trap_ovr(E_TERRAIN, self._terrain)
        e.trap_ovr(E_PRINT, lambda e: self._log(e, ['print'], 4))
        e.trap_ovr(E_REDRAW, lambda e: self._log(e, ['redraw'], 8))
        e.trap_ovr(E_ASK, lambda e: self._log(e, ['ask'], 12, self.case.get('answer', 0x4E)))

    def _log(self, e, entry, nbytes, ax=None, writes=None):
        self.log.append(entry)
        if writes:
            self._apply(self.case.get(writes, []), 0)
        e.pop_ret(nbytes, ax)

    def _who(self, seg, off):
        return self.index.get((seg, off), -1)

    def _combat(self, i):
        seg, off = self.combats[i]
        return bytes(self.e.rb(seg * 16 + off, 22)).hex()

    def _apply(self, writes, i):
        """[where, offset, value]: where 'c' the combat record, 'r' the creature record of creature i."""
        for where, off, v in writes:
            seg, o = self.combats[i] if where == 'c' else self.recs[i]
            self.e.wb(seg * 16 + o + off, [v & 0xFF])

    def _trigger(self, e):
        # (var creature pointer, id): Ghidra's first parameter is the last pushed, arg(0)
        poff, pseg = e.arg(0), e.arg(2)
        off, seg = struct.unpack('<HH', e.rb(pseg * 16 + poff, 4))
        i, tid = self._who(seg, off), e.arg(4) & 0xFF
        self.log.append(['trig', tid, i])
        self._apply(self.case.get('trig', {}).get('%d:%d' % (tid, i), []), i)
        e.pop_ret(6)

    def _terrain(self, e):
        i = self._who(e.arg(4), e.arg(2))
        self.log.append(['terrain', e.arg(0) & 0xFF, i])
        self._apply(self.case.get('terr', {}).get(str(i), []), i)
        e.pop_ret(6)

    def _build(self, case):
        e = self.e
        e.reset_heap()
        self.case, self.log, self.recs, self.combats, self.index = case, [], [], [], {}
        for r, c in zip(case['records'], case['combat']):
            rec, cr = e.alloc(REC), e.alloc(22)
            data = bytearray(bytes.fromhex(r))
            data[COMBAT:COMBAT + 4] = cr[1].to_bytes(2, 'little') + cr[0].to_bytes(2, 'little')
            e.wb(rec[0] * 16, data)
            e.wb(cr[0] * 16, bytes.fromhex(c))
            self.index[(rec[0], rec[1])] = len(self.recs)
            self.recs.append(rec)
            self.combats.append(cr)
        for i, rec in enumerate(self.recs):
            nxt = self.recs[i + 1] if i + 1 < len(self.recs) else (0, 0)
            e.wb(rec[0] * 16 + 0x19D, nxt[1].to_bytes(2, 'little') + nxt[0].to_bytes(2, 'little'))
        e.set_dsptr(0x7D3C, self.recs[0])
        e.set_dsw(0x599C, case['seed'] & 0xFFFF)
        e.set_dsw(0x599E, case['seed'] >> 16)

    def _after(self, case):
        e = self.e
        out = dict(case)
        out['log'] = self.log
        out['combat_after'] = [self._combat(i) for i in range(len(self.recs))]
        out['status_after'] = [e.rb(s * 16 + 0x1A6)[0] for s, _ in self.recs]
        out['inplay_after'] = [e.rb(s * 16 + 0x1A7)[0] for s, _ in self.recs]
        return out

    def run_turn(self, case):
        e = self.e
        self._build(case)
        e.set_dsb(0x8E29, 0xEE)
        e.set_dsb(0x8E28, 0x77)
        e.set_dsw(0x7D38, 0)
        e.set_dsw(0x7D3A, 0)
        e.call(TURN, [self.recs[0][0], self.recs[0][1]])
        out = self._after(case)
        out['current'] = self._who(e.dsw(0x7D3A), e.dsw(0x7D38))
        out['ds8e29'] = e.dsb(0x8E29)
        out['ds8e28'] = e.dsb(0x8E28)
        return out

    def run_end(self, case):
        e = self.e
        self._build(case)
        e.set_dsb(0x8DC7, case['round'])
        e.set_dsb(0x8DC8, case['limit'])
        e.set_dsb(0x67E9, case['demo'])
        e.set_dsb(0x8E13, 0xEE)
        done = e.alloc(2)
        e.wb(done[0] * 16, [case['done_in']])
        e.call(END_ROUND, [done[0], done[1]])
        out = self._after(case)
        out['done'] = e.rb(done[0] * 16)[0]
        out['round_after'] = e.dsb(0x8DC7)
        out['hp_percent'] = e.dsb(0x8E13)
        out['teams'] = [e.dsb(0x87CC), e.dsb(0x87CD)]
        return out


def turn_cases(n):
    rng = random.Random(0x5E3D0156)
    out = []
    for _ in range(n):
        rec = bytearray(rng.getrandbits(8) for _ in range(REC))
        rec[0x1A8] = rng.choice([0, 1])
        rec[0x1A9] = rng.choice([0, 1])
        cr = bytearray(rng.getrandbits(8) for _ in range(22))
        cr[3] = rng.choice([0, 0x80, 0xFF, 0xFD, 1, 2, 0x13, 0x14, 0x14, 0x15, rng.randint(0, 0x30)])
        cr[0] = rng.choice([0, 0, rng.getrandbits(8)])
        trig = {}
        # trigger 7: an effect may end the turn or set the quick initiative; 0x0F: the spell byte or the initiative
        if rng.random() < 0.25:
            trig['7:0'] = [['c', 3, rng.choice([0, 0xFF, 0x14, 5])]]
        if rng.random() < 0.3:
            trig['15:0'] = [['c', rng.choice([0, 3]), rng.choice([0, 1, 0x14])]]
        recalc = [['c', 0, rng.choice([0, 7])]] if rng.random() < 0.25 else []
        out.append({'seed': rng.getrandbits(32), 'records': [rec.hex()], 'combat': [cr.hex()], 'trig': trig,
                    'recalc': recalc, 'visible': rng.choice([0, 1])})
    return out


def end_cases(n):
    rng = random.Random(0x5E3D0F61)
    out = []
    for _ in range(n):
        count = rng.randint(1, 8)
        recs, crs, trig, terr = [], [], {}, {}
        for i in range(count):
            rec = bytearray(rng.getrandbits(8) for _ in range(REC))
            rec[0x1A6] = rng.choice([0, 0, 4, 5, 5, 5, 6, 7, 8])
            rec[0x1A7] = rng.choice([0, 1, 1])
            rec[0x1A8] = rng.choice([0, 0, 1, 1])
            rec[0x1B5] = rng.getrandbits(8) if rng.random() < 0.8 else 0
            rec[0x70] = rng.choice([rng.getrandbits(8), 0, rec[0x1B5]])
            cr = bytearray(rng.getrandbits(8) for _ in range(22))
            cr[0x13] = rng.choice([0, 0, 1])
            cr[0x0E] = rng.choice([rng.randint(0, 12), 9, 8, 0xFF])
            recs.append(rec.hex())
            crs.append(cr.hex())
            if rng.random() < 0.15:  # trigger 0x13 makes the creature dying, or stands it up
                trig['19:%d' % i] = [['r', 0x1A6, rng.choice([5, 0])]]
            if rng.random() < 0.15:  # the terrain check takes it out of play, dead or dying
                terr[str(i)] = [['r', 0x1A7, 0], ['r', 0x1A6, rng.choice([6, 5])]]
        if rng.random() < 0.4:  # the enemy side gone (the continue question), or the party side
            side = rng.choice([1, 1, 0])
            for i, r in enumerate(recs):
                rec = bytearray.fromhex(r)
                if rec[0x1A8] == side:
                    rec[0x1A7] = 0
                    recs[i] = rec.hex()
        rnd = rng.getrandbits(8)
        out.append({'seed': rng.getrandbits(32), 'records': recs, 'combat': crs, 'trig': trig, 'terr': terr,
                    'round': rnd, 'limit': rng.choice([(rnd + 1) & 0xFF, (rnd + 2) & 0xFF, (rnd + 9) & 0xFF,
                                                       rng.getrandbits(8)]),
                    'demo': rng.choice([0, 0, 1]), 'answer': rng.choice([0x59, 0x4E]), 'done_in': 0})
    return out


# ---- --step (s156): the AI's step test tpov_0090:06bb (OVR 0xD63D) ------------------------------------------------------
STEP_TEST = 0xD63D        # tpov_0090:06bb (var edge, base direction, attempt, creature)
SAVE = 0x36F1F            # tpov_0145:1137 (type, modifier, creature): the saving throw
AI_STEPS = 0x032C         # DS:032C + 5 x combat +0x15 + attempt: the direction offset


class StepOracle(RoundOracle):
    """--step: a --squares map (the scan runs as it is), the creature's effect list +0xFB (the searches
    tpov_0151:28c8 run as they are) and the saving throw trapped: it answers the case's ``save`` and is logged, so a
    roll the test short-circuits shows."""

    def __init__(self, gamedir):
        super().__init__(gamedir, trap_scan=False)
        self.e.trap_ovr(SAVE, self._save)

    def _save(self, e):
        self.saves.append([e.arg(0) & 0xFF, e.arg(2) & 0xFF])
        e.pop_ret(8, self.case['save'])

    def run_step(self, case):
        e = self.e
        self.case, self.saves = case, []
        e.reset_heap()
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
        e.wb(e.ds(SLOTS), bytes([x0, y0, 0, case['count']]))
        for k, (x, y, size) in enumerate(case['slots'], 1):
            e.wb(e.ds(SLOTS + 4 * k), bytes([x, y, 0, size]))
        self.squares_arena = arena
        rec, cr = e.alloc(REC), e.alloc(22)
        data = bytearray(bytes.fromhex(case['record']))
        data[COMBAT:COMBAT + 4] = cr[1].to_bytes(2, 'little') + cr[0].to_bytes(2, 'little')
        data[0xFB:0xFF] = self._chain([bytes([x]) for x in case['effects']], 9, 5)
        e.wb(rec[0] * 16, data)
        e.wb(cr[0] * 16, bytes.fromhex(case['combat']))
        self._squares_pointers(case, rec)
        out_b = e.alloc(2)
        e.wb(out_b[0] * 16, [0xEE])
        combat = bytes.fromhex(case['combat'])
        off = e.dsb(AI_STEPS + combat[0x15] * 5 + case['attempt'])
        ax, _ = e.call(STEP_TEST, [rec[0], rec[1], case['attempt'], case['basedir'], out_b[0], out_b[1]])
        out = dict(case)
        out['dir'] = (case['basedir'] + off) % 8
        out['result'] = ax & 0xFF
        out['edge'] = e.rb(out_b[0] * 16)[0]
        out['saves'] = self.saves
        return out


def step_cases(n, seed=15601):
    rng = random.Random(seed)
    out = []
    for c in squares_cases(n, seed):
        r = bytearray(bytes.fromhex(c['record']))
        r[0xEE] = rng.choice([rng.randrange(0, 10), 6, 7, rng.randrange(256)])     # highest level (signed)
        combat = bytearray(bytes.fromhex(c['combat']))
        combat[6] = rng.choice([rng.randrange(0, 12), 2, 3, 4, 6, rng.randrange(256)])  # movement left
        combat[0x10] = rng.choice([0, 0, 0, 1])                                    # forced to flee
        combat[0x15] = rng.randrange(0, 4)                                         # step row
        effects = [rng.choice([0x1E, 0x3F, 0x39, 0x63, 0x7D, 0x20, 0x6F, 0x81, 0x85, rng.randrange(256)])
                   for _ in range(rng.choice([0, 0, 0, 1, 2]))]
        c.update(record=r.hex(), combat=combat.hex(), effects=effects, basedir=rng.randrange(8),
                 attempt=rng.randrange(5), save=rng.choice([0, 1]))
        out.append(c)
    return out


# ---- --dispel (s156): Dispel Magic's square test tpov_0113:3337 (OVR 0x2F982), failing rolls only -----------------------
DISPEL = 0x2F982          # tpov_0113:3337
D_LEVEL = 0x3AFD7         # tpov_0151:2e86 (spell): the casting level
D_REMOVE = 0x35E8E        # tpov_0145:00a6 (record, id, creature): an effect removed (never reached: every roll fails)
D_REDRAW = 0x42129        # tpov_018b:0959 (8, 3, y, x)
D_LISTS = ((0x8D95, 0x1B), (0x8D8D, 0x1A), (0x8D91, 0x1D))   # the cloudkill, third and stinking lists


class DispelOracle(RoundOracle):
    """--dispel: no targets (DS:8C66 = 0), the three cloud lists made up around the aimed square with their squares typed
    on the arena, every cloud's caster of magic-user level (+0x116) the dispeller's level + 25 and no old level
    (+0x11D = 0), so the roll tpov_0113:3285 (run as it is, the dice on RandSeed) always fails (chance 0): the walk,
    the terrain-to-list choice, the cell placement DS:349F + i and the order of the rolls show in each node's tried
    flag +0x1D and the generator after. The map read tpov_018b:0483 runs as it is."""

    def __init__(self, gamedir):
        super().__init__(gamedir, trap_scan=True)
        e = self.e
        e.trap_ovr(D_LEVEL, lambda e: e.pop_ret(2, self.case['level']))
        e.trap_ovr(D_REMOVE, self._remove)
        e.trap_ovr(D_REDRAW, lambda e: (self.log.append(['redraw', e.arg(2) & 0xFF, e.arg(4) & 0xFF]), e.pop_ret(8)))

    def _remove(self, e):
        self.log.append(['remove'])
        e.pop_ret(10)

    def run_dispel(self, case):
        e = self.e
        self.case, self.log = case, []
        e.reset_heap()
        e.set_dsb(0x8C66, 0)
        e.set_dsb(0x8D8B, case['aim'][0])
        e.set_dsb(0x8D8C, case['aim'][1])
        cur = e.alloc(REC)
        e.set_dsptr(0x7D38, cur)
        casters = []
        for ci, lv in enumerate(case['casters']):
            rec = e.alloc(REC)
            e.wb(rec[0] * 16 + 0x116, [lv])
            effs = case.get('effects', {}).get(str(ci), [])
            e.wb(rec[0] * 16 + 0xFB, self._chain([bytes([i, 0, 0, prm, onr]) for i, prm, onr in effs], 9, 5))
            casters.append(rec)
        self.casters = casters
        arena = bytearray([case['base']]) * (ARENA_W * ARENA_H)
        for x, y, t in case['cells']:
            arena[y * ARENA_W + x] = t
        a = e.alloc(7 + ARENA_W * ARENA_H)
        e.wb(a[0] * 16 + 7, arena)
        e.set_dsptr(ARENA_PTR, a)
        e.wb(e.ds(GRID), bytes(ARENA_W * ARENA_H))
        nodes = []
        for (head, _), clouds in zip(D_LISTS, case['lists']):
            ptr = bytes(4)
            made = []
            for k in reversed(clouds):
                n = e.alloc(0x1E)
                buf = bytearray(0x1E)
                c = casters[k['caster']]
                buf[0:4] = c[1].to_bytes(2, 'little') + c[0].to_bytes(2, 'little')
                buf[4:8] = ptr
                buf[0x1A], buf[0x1B], buf[0x1C], buf[0x1D] = k['x'], k['y'], k['index'], k['tried']
                for i, (u, t) in enumerate(zip(k.get('used', []), k.get('under', [])), 1):
                    buf[7 + i], buf[0x10 + i] = t, u
                e.wb(n[0] * 16, buf)
                ptr = n[1].to_bytes(2, 'little') + n[0].to_bytes(2, 'little')
                made.append(n)
            e.wb(e.ds(head), ptr)
            nodes.append(list(reversed(made)))
        self.nodes = nodes
        e.set_dsw(0x599C, case['seed'] & 0xFFFF)
        e.set_dsw(0x599E, case['seed'] >> 16)
        e.call(DISPEL)
        out = dict(case)
        out['tried_after'] = [[e.rb(n[0] * 16 + 0x1D)[0] for n in lst] for lst in nodes]
        out['seed_after'] = e.dsw(0x599C) | e.dsw(0x599E) << 16
        out['log'] = self.log
        return out


def dispel_cases(n, seed=15602):
    rng = random.Random(seed)
    cells1 = [8, 2, 3, 4]                        # DS:349F + 1..4 (stinking)
    cells2 = [8, 0, 1, 2, 3, 4, 5, 6, 7]         # DS:34A3 + 1..9 (cloudkill)
    dx = [0, 1, 1, 1, 0, -1, -1, -1, 0]
    dy = [-1, -1, 0, 1, 1, 1, 0, -1, 0]
    out = []
    for _ in range(n):
        level = rng.randrange(1, 30)
        ax, ay = rng.randrange(3, 47), rng.randrange(3, 22)
        casters = [level + 25 for _ in range(rng.randint(1, 3))]
        cells = {}
        lists = []
        for li, (cellset, t) in enumerate(((cells2, 0x1B), ([8], 0x1A), (cells1, 0x1D))):
            clouds = []
            for _ in range(rng.choice([0, 0, 1, 1, 2, 3])):
                x, y = ax + rng.randrange(-2, 3), ay + rng.randrange(-2, 3)
                clouds.append({'caster': rng.randrange(len(casters)), 'x': x, 'y': y, 'index': rng.randrange(4),
                               'tried': rng.choice([0, 0, 0, 1])})
                for d in cellset:
                    if rng.randrange(6):
                        cells[(x + dx[d], y + dy[d])] = t
            lists.append(clouds)
        for _ in range(rng.choice([0, 2, 5])):    # stray squares of the three types and other terrain
            cells[(ax + rng.randrange(-2, 3), ay + rng.randrange(-2, 3))] = rng.choice([0x1B, 0x1A, 0x1D, 0x17, 0x1C])
        out.append({'seed': rng.getrandbits(32), 'level': level, 'aim': [ax, ay], 'casters': casters,
                    'base': rng.choice([0x17, 0x17, 1]), 'cells': [[x, y, t] for (x, y), t in cells.items()],
                    'lists': lists})
    return out


# ---- --free / --guards / --flee (s156): the step's routines in tpov_00c9 on a real map ------------------------------------
FREE = 0x157EC            # tpov_00c9:0902 (direction, mover)
GUARDS = 0x154F8          # tpov_00c9:060e (mover)
FLEE = 0x15C25            # tpov_00c9:0d3b (mover)
M_NOTE = 0x16522          # tpov_00c9:1638 (defender, attacker): the defender notes the attack
M_ATTACK = 0x165B1        # tpov_00c9:16c7 (var done, ammo, from behind, defender, attacker)
M_OUT = 0x370CD           # tpov_0145:12e5 (text, status, creature): out of play
M_END = 0x3AF3D           # tpov_0151:2dec (creature): the end of actions
M_GRID = 0x41B38          # tpov_018b:0368: the slot grid rebuilt
M_PANEL = 0x38DE0         # tpov_0151:0c8f
M_PRINT = 0x39834         # tpov_0151:16e3
M_REDRAW = 0x42129        # tpov_018b:0959
ITEM_TABLE = 0x7524


class MovesOracle(RoundOracle):
    """A real map: the creatures' slots (DS:7EDF + 4k: x, y, -, size; slot 0's size byte = the count), pointers
    DS:8571 + 4k, the arena behind DS:86CE (one terrain plus cells), the grid rebuilt by tpov_018b:0368 itself; the
    image's own terrain and icon tables (dumped into each case for the engine). The target lists tpov_0151:2b70 /
    tpov_0186:08d1, the helpless test, the cone tpov_0186:0543, the effect searches and the movement tpov_0151:25ea run
    as they are; the attack, the note, the trigger, the out-of-play routine, the end of actions and the display are
    trapped and logged (the trigger answers the case's ``block`` list per call; an attack may take the mover out of
    play, ``kill``)."""

    def __init__(self, gamedir):
        super().__init__(gamedir, trap_scan=False)
        e = self.e
        e.trap_ovr(TRIGGER, self._trig)
        e.trap_ovr(M_ATTACK, self._attack)
        e.trap_ovr(M_NOTE, lambda e: (self.log.append(['note', self._who(e.arg(2), e.arg(0)),
                                                       self._who(e.arg(6), e.arg(4))]), e.pop_ret(8)))
        e.trap_ovr(M_OUT, lambda e: (self.log.append(['out', e.arg(4) & 0xFF, self._who(e.arg(8), e.arg(6))]),
                                     e.pop_ret(10)))
        e.trap_ovr(M_END, lambda e: (self.log.append(['end', self._who(e.arg(2), e.arg(0))]), e.pop_ret(4, 1)))
        e.trap_ovr(M_PANEL, lambda e: (self.log.append(['panel']), e.pop_ret(4)))
        e.trap_ovr(M_PRINT, lambda e: (self.log.append(['print']), e.pop_ret(4)))
        e.trap_ovr(M_REDRAW, lambda e: e.pop_ret(8))

    def _who(self, seg, off):
        return self.index.get((seg, off), -1)

    def _trig(self, e):
        poff, pseg = e.arg(0), e.arg(2)
        off, seg = struct.unpack('<HH', e.rb(pseg * 16 + poff, 4))
        tid = e.arg(4) & 0xFF
        self.log.append(['trig', tid, self._who(seg, off)])
        if tid == 1:
            k = self.trig_calls
            self.trig_calls += 1
            if k in self.case.get('block', []):
                e.set_dsb(0x87DB, 1)
        e.pop_ret(6)

    def _attack(self, e):
        d, a = self._who(e.arg(12), e.arg(10)), self._who(e.arg(16), e.arg(14))
        cseg, coff = self.combats[a]
        self.log.append(['attack', a, d, e.arg(8) & 0xFF, e.rb(cseg * 16 + coff + 4)[0]])
        self.attacks += 1
        if self.attacks == self.case.get('kill'):
            s, _ = self.recs[0]
            e.wb(s * 16 + 0x1A7, [0])
        # the attack's own write the caller relies on: +0x0A = the defender (put back by the free attacks)
        ds, do = self.recs[d]
        e.wb(cseg * 16 + coff + 0x0A, do.to_bytes(2, 'little') + ds.to_bytes(2, 'little'))
        e.pop_ret(18)

    def setup(self, case):
        e = self.e
        e.reset_heap()
        self.case, self.log, self.trig_calls, self.attacks = case, [], 0, 0
        self.recs, self.combats, self.index = [], [], {}
        view = e.alloc(0x800)
        e.set_dsptr(0x67CA, view)
        e.wb(view[0] * 16 + 0x6E4, case.get('party_move', 0).to_bytes(2, 'little'))
        for t in range(128):
            e.wb(e.ds(ITEM_TABLE + 16 * t), bytes(16))
        for t, entry in case.get('item_table', {}).items():
            e.wb(e.ds(ITEM_TABLE + 16 * int(t)), bytes.fromhex(entry))
        arena = bytearray([case['base']]) * (ARENA_W * ARENA_H)
        for x, y, t in case.get('cells', []):
            arena[y * ARENA_W + x] = t
        a = e.alloc(7 + ARENA_W * ARENA_H)
        e.wb(a[0] * 16 + 7, arena)
        e.set_dsptr(ARENA_PTR, a)
        for k in range(16):
            e.wb(e.ds(SLOTS + 4 * k), bytes(4))
            e.wb(e.ds(POINTERS + 4 * k), bytes(4))
        for i, cr in enumerate(case['creatures']):
            rec, cb = e.alloc(REC), e.alloc(22)
            data = bytearray(bytes.fromhex(cr['record']))
            data[COMBAT:COMBAT + 4] = cb[1].to_bytes(2, 'little') + cb[0].to_bytes(2, 'little')
            items = [bytes.fromhex(x) for x in cr.get('items', [])]
            data[0x161:0x165] = self._chain(items, 0x40, 0x2A)
            data[0x165:0x169] = data[0x161:0x165] if cr.get('weapon') else bytes(4)
            if cr.get('armour'):    # readied slot 2 (body armour, +0x16D): the list's first item
                data[0x16D:0x171] = data[0x161:0x165]
            data[0xFB:0xFF] = self._chain([bytes([x]) for x in cr.get('effects', [])], 9, 5)
            e.wb(rec[0] * 16, data)
            e.wb(cb[0] * 16, bytes.fromhex(cr['combat']))
            self.index[(rec[0], rec[1])] = i
            self.recs.append(rec)
            self.combats.append(cb)
            x, y, size = cr['at']
            e.wb(e.ds(SLOTS + 4 * (i + 1)), bytes([x, y, 0, size]))
            e.wb(e.ds(POINTERS + 4 * (i + 1)), rec[1].to_bytes(2, 'little') + rec[0].to_bytes(2, 'little'))
        e.wb(e.ds(SLOTS + 3), [len(case['creatures'])])
        for i, rec in enumerate(self.recs):
            nxt = self.recs[i + 1] if i + 1 < len(self.recs) else (0, 0)
            e.wb(rec[0] * 16 + 0x19D, nxt[1].to_bytes(2, 'little') + nxt[0].to_bytes(2, 'little'))
        e.set_dsptr(0x7D3C, self.recs[0])
        e.set_dsptr(0x7D38, self.recs[0])
        e.call(M_GRID)
        e.set_dsw(0x599C, case['seed'] & 0xFFFF)
        e.set_dsw(0x599E, case['seed'] >> 16)

    def after(self, case):
        e = self.e
        out = dict(case)
        out['tables'] = bytes(e.rb(e.ds(TABLES), TABLES_LEN)).hex()
        out['log'] = self.log
        out['combat_after'] = [bytes(e.rb(s * 16, 22)).hex() for s, _ in self.combats]
        out['records_after'] = [{'%X' % k: e.rb(s * 16 + k)[0] for k in (0x1A7, 0x1AD, 0x1AE, 0x1B6)}
                                for s, _ in self.recs]
        out['seed_after'] = e.dsw(0x599C) | e.dsw(0x599E) << 16
        return out

    def run_free(self, case):
        self.setup(case)
        s, o = self.recs[0]
        self.e.call(FREE, [s, o, case['dir']])
        return self.after(case)

    def run_guards(self, case):
        self.setup(case)
        s, o = self.recs[0]
        self.e.call(GUARDS, [s, o])
        return self.after(case)

    def run_flee(self, case):
        self.setup(case)
        s, o = self.recs[0]
        self.e.call(FLEE, [s, o])
        return self.after(case)


def moves_cases(n, seed, kind):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        mx, my = rng.randrange(5, 44), rng.randrange(5, 19)
        count = rng.randint(1, 7)
        used = {(mx, my)}
        creatures, item_table = [], {}
        for i in range(count + 1):
            r = bytearray(REC)
            cb = bytearray(rng.getrandbits(8) for _ in range(22))
            if i == 0:
                at = [mx, my, 1]
                r[0x1A8] = rng.choice([0, 1])
            else:
                while True:
                    reach = 1 if kind != 'flee' else rng.choice([1, 2, 4, 9])
                    x = min(49, max(0, mx + rng.randint(-reach, reach)))
                    y = min(24, max(0, my + rng.randint(-reach, reach)))
                    if (x, y) not in used:
                        break
                used.add((x, y))
                at = [x, y, rng.choice([1, 1, 1, 0, 2, 3, 4])]
                r[0x1A8] = rng.choice([1 - creatures[0]['side'], 1 - creatures[0]['side'], creatures[0]['side']])
            r[0x1A7] = 1 if i == 0 else rng.choice([1, 1, 1, 0])
            r[0x121] = rng.choice([0, 1, 2])
            r[0x1AD], r[0x1AE] = rng.choice([0, 0, 1, 2]), rng.choice([0, 1, 2])
            r[0xED] = rng.choice([6, 9, 12, 12, 15])
            r[0x11] = rng.choice([10, 16, 18])
            r[0x19B:0x19D] = rng.randrange(0x500).to_bytes(2, 'little')
            cb[3] = rng.choice([0, 0xFF, 1, 5, 0x80])
            cb[9] = rng.randrange(8)
            cb[0x0F] = rng.choice([0, 0, 1, 2])
            cb[0x10] = rng.choice([0, 0, 0, 1])
            cb[7] = rng.choice([0, 0, 1])
            effects = [rng.choice([0x1F, 0x33, 0x27, 0x2A, 0x10]) for _ in range(rng.choice([0, 0, 0, 1]))]
            items, weapon = [], False
            if i and rng.random() < 0.4:
                t = rng.randrange(1, 128)
                it = bytearray(0x3E)
                it[0x2E] = t
                it[0x34] = 1
                items.append(it.hex())
                weapon = True
                ent = bytearray(16)
                ent[0] = 0
                ent[12] = rng.choice([0, 1, 2, 5])
                ent[14] = rng.choice([0, 0x14, 0x04, 0x10, 0xFF])
                item_table[str(t)] = ent.hex()
            creatures.append({'record': r.hex(), 'combat': cb.hex(), 'at': at, 'effects': effects, 'items': items,
                              'weapon': weapon, 'side': r[0x1A8]})
        walls = [[min(49, max(0, mx + rng.randint(-6, 6))), min(24, max(0, my + rng.randint(-6, 6))),
                  rng.choice([1, 2, 6, 0x10, 5])] for _ in range(rng.choice([0, 0, 3, 8, 20]))]
        walls = [w for w in walls if (w[0], w[1]) not in used]
        case = {'seed': rng.getrandbits(32), 'base': 0x17, 'creatures': creatures, 'item_table': item_table,
                'cells': walls,
                'dir': rng.randrange(8), 'block': [k for k in range(8) if rng.random() < 0.15],
                'kill': rng.choice([None, None, 1, 2]), 'party_move': rng.choice([0, 0, 2, 0xFFFE])}
        out.append(case)
    return out


# ---- --swallow (s156): effect 0x42's handler tpov_00a4:1c26 (OVR 0x128F1) ---------------------------------------------
SWALLOW = 0x128F1         # tpov_00a4:1c26 (removed, effect record, var creature)
S_LINE = 0x39890          # tpov_0151:173f (pause, row, text, creature)
S_DROP = 0x371D1          # tpov_0145:13e9 (creature): the drop list
S_CELL = 0x41CC2          # tpov_018b:04f2 (slot, 0, 0): a slot's cell redrawn
S_INVIEW = 0x41E7C        # tpov_018b:06ac (x, y): a square in view (0: no picture drawn)
S_AFTER = 0x39978         # tpov_0151:1827
S_VISIBLE = 0x41EAD       # tpov_018b:06dd


class FleeOracle(MovesOracle):
    """--flee: MovesOracle with the out-of-play routine tpov_0145:12e5, the end of actions tpov_0151:2dec and the drop
    list tpov_0145:13e9 (with the effect removal tpov_0145:00a6) run as they are; their line and view trapped."""

    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        for off in (M_OUT, M_END):
            del e.traps[e.unit_linear(off)[0]]
        e.trap_ovr(0x39890, lambda e: (self.log.append(['line', self._who(e.arg(10), e.arg(8))]), e.pop_ret(12)))
        e.trap_ovr(0x42AD7, lambda e: e.pop_ret(8))      # tpov_018b:1307, the view
        e.trap_ovr(0x41CC2, lambda e: e.pop_ret(6))      # tpov_018b:04f2, a slot's cell drawn
        e.trap_start(0, 0xC911, lambda e: e.pop_ret(6))  # FreeMem: the effect record keeps its bytes

    def run_flee(self, case):
        out = super().run_flee(case)
        e = self.e
        s, _ = self.recs[0]
        out['mover'] = [e.rb(s * 16 + k)[0] for k in (0x1A6, 0x1A7, 0x1B5, 0x1A8)]
        out['mover_size'] = e.dsb(SLOTS + 4 + 3)
        ids = []
        o_, s_ = struct.unpack('<HH', e.rb(s * 16 + 0xFB, 4))
        while (s_, o_) != (0, 0) and len(ids) < 20:
            ids.append(e.rb(s_ * 16 + o_)[0])
            o_, s_ = struct.unpack('<HH', e.rb(s_ * 16 + o_ + 5, 4))
        out['mover_effects'] = ids
        return out


class SwallowOracle(MovesOracle):
    """--swallow: MovesOracle's map, creature 0 the carrier with creature ``victim`` as its target (+0x0A), the attack
    roll DS:87DF and the removal flag from the case; the lines, the drop list and the display trapped and logged; the
    dice, the grid rebuild and the body list run as they are."""

    def __init__(self, gamedir):
        super().__init__(gamedir)
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            self.ovr = f.read()
        e = self.e
        e.trap_ovr(S_LINE, lambda e: (self.log.append(['line', e.arg(0) & 0xFF, self._who(e.arg(10), e.arg(8)),
                                                       self._text(e.arg(6), e.arg(4))]), e.pop_ret(12)))
        e.trap_ovr(S_DROP, lambda e: (self.log.append(['drop', self._who(e.arg(2), e.arg(0))]), e.pop_ret(4)))
        e.trap_ovr(S_CELL, lambda e: e.pop_ret(6))
        e.trap_ovr(S_INVIEW, lambda e: e.pop_ret(4, 0))
        e.trap_ovr(S_AFTER, lambda e: e.pop_ret(0))
        e.trap_ovr(S_VISIBLE, lambda e: e.pop_ret(6, 1))

    # the handler's four lines by their place in GAME.OVR (the oracle logs which one, not the text)
    LINES = {0x128A6: 'swallowed', 0x128B9: 'killed', 0x128C3: 'belches', 0x128DB: 'digested'}

    def _text(self, seg, off):
        e = self.e
        n = e.rb(seg * 16 + off)[0]
        got = bytes(e.rb(seg * 16 + off, n + 1))
        for at, name in self.LINES.items():
            if self.ovr[at:at + n + 1] == got:
                return name
        return '?'

    def run_swallow(self, case):
        e = self.e
        self.setup(case)
        e.set_dsb(0x86CD, 0)
        cs, co = self.combats[0]
        vs, vo = self.recs[case['victim']]
        e.wb(cs * 16 + 0x0A, vo.to_bytes(2, 'little') + vs.to_bytes(2, 'little'))
        e.set_dsb(0x87DF, case['roll'])
        var = e.alloc(4)
        os_, oo = self.recs[0]
        e.wb(var[0] * 16, oo.to_bytes(2, 'little') + os_.to_bytes(2, 'little'))
        node = e.alloc(16)
        e.call(SWALLOW, [var[0], var[1], node[0], node[1], case['removed']])
        out = self.after(case)
        out['victim_record'] = [e.rb(vs * 16 + k)[0] for k in (0x1A6, 0x1A7, 0x1B5)]
        out['bodies'] = [list(e.rb(e.ds(0x8692 + 7 * k), 7)) for k in range(1, e.dsb(0x86CD) + 1)]
        x, y, _ = case['creatures'][0]['at']
        out['arena_at_carrier'] = e.rb(e.dsptr(ARENA_PTR)[0] * 16 + e.dsptr(ARENA_PTR)[1] + 7 + y * ARENA_W + x)[0]
        k = case['victim'] + 1
        out['victim_slot'] = list(e.rb(e.ds(SLOTS + 4 * k), 4))
        return out


def swallow_cases(n, seed=15606):
    rng = random.Random(seed)
    out = []
    for c in moves_cases(n, seed, 'free'):
        c['victim'] = rng.randrange(1, len(c['creatures']))
        c['roll'] = rng.choice([100, 100, 100, 0x4A, 0x4B, 20, 0x90])
        c['removed'] = rng.choice([0, 0, 0, 0, 1])
        v = c['creatures'][c['victim']]
        cb = bytearray.fromhex(v['combat'])
        cb[0x13] = rng.choice([0, 0, 1])
        v['combat'] = cb.hex()
        if rng.random() < 0.3:
            x, y, _ = c['creatures'][0]['at']
            c['cells'] = c['cells'] + [[x, y, rng.choice([0x1D, 0x1B, 0x05])]]
        out.append(c)
    return out


# ---- --dispel-pass (s156): Dispel Magic's square test with rolls that pass: the clouds end through their handlers ---------
DISPEL_IDS = (0x5B, 0x64, 0x28)


class DispelPassOracle(DispelOracle):
    """--dispel-pass: as --dispel, but the casters' levels let rolls pass, every cloud's caster carries the cloud's effect
    (id of its list, param number x 16 + level, removal flag 1) and the clouds' nodes their kept terrain and clouded
    flags; the effect removal tpov_0145:00a6 and the clouds' handlers run as they are (the handler table built first by
    tpov_00a4:3969), FreeMem trapped (a freed node keeps its bytes, as the program reads it), the lines and the
    display trapped. DS:67E7 (the game mode) stays 0, so the third list's handler tpov_00a4:30b1 does nothing."""

    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.call(0x14634)                                # tpov_00a4:3969, the handler table DS:87E6
        del e.traps[e.unit_linear(D_REMOVE)[0]]
        e.trap_ovr(0x39890, lambda e: (self.log.append(['line']), e.pop_ret(12)))
        e.trap_ovr(0x39978, lambda e: e.pop_ret(0))
        e.trap_start(0, 0xC911, lambda e: (self.log.append(['free']), e.pop_ret(6)))
        e.trap_start(0, 0x5FF7, Emu.ret(0))

    def run_dispel(self, case):
        self.e.set_dsb(0x67E7, case.get('mode', 0))
        out = super().run_dispel(case)
        e = self.e
        remaining = []
        for (head, _), lst in zip(D_LISTS, self.nodes):
            index = {(s, o): i for i, (s, o) in enumerate(lst)}
            o_, s_ = struct.unpack('<HH', e.rb(e.ds(head), 4))
            got = []
            while (s_, o_) != (0, 0) and len(got) < 20:
                got.append(index.get((s_, o_), -1))
                o_, s_ = struct.unpack('<HH', e.rb(s_ * 16 + o_ + 4, 4))
            remaining.append(got)
        out['remaining'] = remaining
        ax, ay = case['aim']
        a = e.dsptr(ARENA_PTR)
        out['arena'] = [e.rb(a[0] * 16 + a[1] + 7 + (ay + dy) * ARENA_W + ax + dx)[0]
                        for dy in range(-3, 4) for dx in range(-3, 4)]
        out['effects_after'] = []
        for s, _ in self.casters:
            ids = []
            o_, s_ = struct.unpack('<HH', e.rb(s * 16 + 0xFB, 4))
            while (s_, o_) != (0, 0) and len(ids) < 20:
                ids.append(e.rb(s_ * 16 + o_)[0])
                o_, s_ = struct.unpack('<HH', e.rb(s_ * 16 + o_ + 5, 4))
            out['effects_after'].append(ids)
        return out


def dispel_pass_cases(n, seed=15607):
    rng = random.Random(seed)
    cells1 = [8, 2, 3, 4]
    cells2 = [8, 0, 1, 2, 3, 4, 5, 6, 7]
    dx = [0, 1, 1, 1, 0, -1, -1, -1, 0]
    dy = [-1, -1, 0, 1, 1, 1, 0, -1, 0]
    out = []
    for c in dispel_cases(n, seed):
        c['level'] = rng.randrange(8, 20)
        c['casters'] = [rng.randrange(0, 25) for _ in c['casters']]
        effs = {}
        cells = {(x, y): t for x, y, t in c['cells']}
        for li, (lst, cellset, t) in enumerate(zip(c['lists'], (cells2, [8], cells1), (0x1B, 0x1A, 0x1D))):
            for k in lst:
                k['used'] = [rng.choice([0, 1, 1, 1]) for _ in cellset]
                k['under'] = [rng.choice([0x17, 0x17, 0x05, 0x1C]) for _ in cellset]
                for i, d in enumerate(cellset):
                    if k['used'][i]:
                        cells[(k['x'] + dx[d], k['y'] + dy[d])] = t
                if rng.random() < 0.9:
                    effs.setdefault(str(k['caster']), []).append([DISPEL_IDS[li], (k['index'] << 4) | 3, 1])
        c['cells'] = [[x, y, t] for (x, y), t in cells.items()]
        c['effects'] = effs
        c['mode'] = 5 if not c['lists'][1] else 0
        out.append(c)
    return out


# ---- --dice (s156): tpov_0145:1211 (OVR 0x36FF9) -------------------------------------------------------------------------
DICE_COUNT = 0x36FF9      # tpov_0145:1211 (sides, count): DS:87D9 = count, then tpov_0145:11c6 (sides, count)


def dice_cases(n, seed=15608):
    rng = random.Random(seed)
    return [{'seed': rng.getrandbits(32), 'sides': rng.choice([2, 4, 6, 6, 8, 10, 20, 100, rng.randrange(256)]),
             'count': rng.choice([0, 1, 2, 3, 10, 20, rng.randrange(256)])} for _ in range(n)]


def run_dice(o, case):
    e = o.e
    e.set_dsw(0x599C, case['seed'] & 0xFFFF)
    e.set_dsw(0x599E, case['seed'] >> 16)
    e.set_dsb(0x87D9, 0xEE)
    ax, _ = e.call(DICE_COUNT, [case['count'], case['sides']])
    out = dict(case)
    out['result'] = ax
    out['ds87d9'] = e.dsb(0x87D9)
    out['seed_after'] = e.dsw(0x599C) | e.dsw(0x599E) << 16
    return out


# ---- --attack (s156): the attack tpov_00c9:16c7 (OVR 0x165B1) and the note :1638 (OVR 0x16522) -------------------------
A_NAME = 0x399AD          # tpov_0151:185c (0, 12, 23, creature): a name printed
A_ICON = 0x43047          # tpov_0195:04d5: an icon drawn
A_MISSILE = 0x1775C       # tpov_00c9:2872 (item, defender, attacker): the missile's flight
A_RECALC = 0x3A292        # tpov_0151:2141 (creature)


from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402


class AttackOracle(MovesOracle):
    """--attack: MovesOracle's map; creature 0 attacks creature ``defender`` (the note :1638 first when ``note``), with
    ``ammo`` (an item of the attacker's list) or none, from behind or not. Everything of the game runs as it is: the
    attack roll tpov_0145:103a, the damage :014c, the hit :02d5 with the damage tpov_0151:2953, the spell loss
    :149f, the drop list tpov_0145:13e9, the map removal tpov_018b:0deb, the backstab :2783, the range penalty :1a82,
    the directions tpov_0151:38c8, the target lists, the item leaving its list tpov_0151:151b, the dice. Trapped and logged: the
    triggers, the stat recalculation tpov_0151:2141, the missile flight; trapped: the lines, names, view, panel,
    icons and visibility (``visible``), GetMem (the emulator's heap) and FreeMem (no-op)."""

    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        for off in (M_ATTACK, M_NOTE, M_END):
            del e.traps[e.unit_linear(off)[0]]
        e.trap_ovr(0x39890, lambda e: e.pop_ret(12))          # tpov_0151:173f, a line
        e.trap_ovr(A_NAME, lambda e: e.pop_ret(10))
        e.trap_ovr(0x42AD7, lambda e: e.pop_ret(8))            # tpov_018b:1307, the view
        e.trap_ovr(0x41CC2, lambda e: e.pop_ret(6))            # tpov_018b:04f2
        e.trap_ovr(0x41EAD, lambda e: e.pop_ret(6, self.case.get('visible', 0)))  # tpov_018b:06dd
        e.trap_ovr(0x41E7C, lambda e: e.pop_ret(4, 0))         # tpov_018b:06ac
        e.trap_ovr(A_ICON, lambda e: e.pop_ret(10))
        e.trap_ovr(0x39978, lambda e: e.pop_ret(0))            # tpov_0151:1827
        e.trap_ovr(A_MISSILE, lambda e: (self.log.append(['missile']), e.pop_ret(12)))
        e.trap_ovr(A_RECALC, lambda e: (self.log.append(['recalc', self._who(e.arg(2), e.arg(0))]), e.pop_ret(4)))
        e.trap_start(0, 0xC8F9, self._getmem)
        e.trap_start(0, 0xC911, lambda e: e.pop_ret(6))
        # the delay root:ba2e(n) (it runs real time: a 1000-case run hung), the pause root:5ff7, the flush root:3cc4
        e.trap_start(0, 0xBA2E, Emu.ret(2))
        e.trap_start(0, 0x5FF7, Emu.ret(0))
        e.trap_start(0, 0x3CC4, Emu.ret(0))

    def _getmem(self, e):
        p = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, p[0])
        e.pop_ret(2, p[1])

    def run_attack(self, case):
        e = self.e
        self.setup(case)
        e.set_dsb(0x8DC7, case['round'])
        e.set_dsb(0x8DC8, 0)
        e.set_dsb(0x67E7, 5)
        e.set_dsb(0x67EF, 0)
        e.set_dsw(0x87C8, 0)
        e.set_dsw(0x87CA, 0)
        e.set_dsw(0x7D40, 0)
        e.set_dsw(0x7D42, 0)
        e.set_dsb(0x87CC, case['teams'][0])
        e.set_dsb(0x87CD, case['teams'][1])
        e.set_dsb(0x86CD, 0)
        a, d = self.recs[0], self.recs[case['defender']]
        if case['note']:
            e.call(M_NOTE, [a[0], a[1], d[0], d[1]])
        ammo = (0, 0)
        if case['ammo'] is not None:
            # the ammunition is the attacker's item number ``ammo`` in its list +0x161 (next +0x2A)
            o_, s_ = struct.unpack('<HH', e.rb(a[0] * 16 + 0x161, 4))
            for _ in range(case['ammo']):
                o_, s_ = struct.unpack('<HH', e.rb(s_ * 16 + o_ + 0x2A, 4))
            ammo = (s_, o_)
        done = e.alloc(2)
        e.wb(done[0] * 16, [0xEE])
        e.call(M_ATTACK, [a[0], a[1], d[0], d[1], case['behind'], ammo[0], ammo[1], done[0], done[1]])
        out = self.after(case)
        out['done'] = e.rb(done[0] * 16)[0]
        out['limit'] = e.dsb(0x8DC8)
        out['teams_after'] = [e.dsb(0x87CC), e.dsb(0x87CD)]
        out['records_full'] = [{'%X' % k: e.rb(s * 16 + k)[0] for k in
                                (0x1A6, 0x1A7, 0x1B5, 0x1AD, 0x1AE, 0x1AF, 0x1B0, 0x1B1, 0x1B2, 0x1B3, 0x1B4, 0x1A9)}
                               for s, _ in self.recs]
        ds, _ = d
        out['def_spells'] = list(e.rb(ds * 16 + 0x1E, 75))
        out['effects_after'] = []
        out['items_after'] = []
        for s, _ in self.recs:
            ids = []
            o_, s_ = struct.unpack('<HH', e.rb(s * 16 + 0xFB, 4))
            while (s_, o_) != (0, 0) and len(ids) < 20:
                ids.append(e.rb(s_ * 16 + o_)[0])
                o_, s_ = struct.unpack('<HH', e.rb(s_ * 16 + o_ + 5, 4))
            out['effects_after'].append(ids)
            items = []
            o_, s_ = struct.unpack('<HH', e.rb(s * 16 + 0x161, 4))
            while (s_, o_) != (0, 0) and len(items) < 20:
                items.append([e.rb(s_ * 16 + o_ + 0x2E)[0], e.rb(s_ * 16 + o_ + 0x39)[0]])
                o_, s_ = struct.unpack('<HH', e.rb(s_ * 16 + o_ + 0x2A, 4))
            out['items_after'].append(items)
        treasure = []
        o_, s_ = struct.unpack('<HH', e.rb(e.ds(0x87C8), 4))
        while (s_, o_) != (0, 0) and len(treasure) < 20:
            treasure.append([e.rb(s_ * 16 + o_ + 0x2E)[0], e.rb(s_ * 16 + o_ + 0x34)[0]])
            o_, s_ = struct.unpack('<HH', e.rb(s_ * 16 + o_ + 0x2A, 4))
        out['treasure'] = treasure
        out['bodies'] = [list(e.rb(e.ds(0x8692 + 7 * k), 3)) for k in range(1, e.dsb(0x86CD) + 1)]
        out['slots'] = [list(e.rb(e.ds(SLOTS + 4 * (i + 1)), 4)) for i in range(len(self.recs))]
        return out


def sotsb_direction(x, y, tx, ty):
    """tpov_0151:38c8 (CombatMap.DirectionTowardSotsb): the direction 0-7 from (x, y) towards (tx, ty)."""
    dx, dy = abs(tx - x), abs(ty - y)
    a, b = dx * 0x26A // 0x100, dx * 0x6A // 0x100
    diag = b <= dy <= a
    tests = [ty <= y and dy >= a, ty < y and tx > x and diag, tx >= x and dy <= b, ty > y and tx > x and diag,
             ty >= y and dy >= a, ty > y and tx < x and diag, tx <= x and dy <= b, ty < y and tx < x and diag]
    return next((d for d, ok in enumerate(tests) if ok), 0)


def attack_cases(n, seed=15609):
    rng = random.Random(seed)
    out = []
    for c in moves_cases(n, seed, 'flee'):              # 'flee': creatures up to 9 squares out (range penalty)
        cr = c['creatures']
        for x in cr:
            # a big icon near the bottom or right edge: the grid rebuild tpov_018b:0368 has no bounds check and its
            # cells past row 24 land in the slot pointers DS:8571 (a placement the game never makes): size 1 there
            if x['at'][2] > 1 and (x['at'][0] > 46 or x['at'][1] > 22):
                x['at'][2] = 1
        c['defender'] = rng.randrange(1, len(cr))
        c['party_move'] = 0
        c['round'] = rng.randrange(200)
        c['note'] = rng.choice([0, 1, 1])
        c['behind'] = rng.choice([0, 0, 0, 1])
        c['visible'] = rng.choice([0, 1])
        c['teams'] = [5, 5]
        for i, x in enumerate(cr):
            r = bytearray.fromhex(x['record'])
            cb = bytearray.fromhex(x['combat'])
            r[0x1A6] = rng.choice([0, 0, 0, 1])
            r[0x1A7] = 1
            r[0x1AA] = rng.randrange(40, 70)             # THAC0 (60 - x)
            r[0x1AB] = rng.randrange(45, 70)
            r[0x1AC] = rng.randrange(45, 70)
            r[0x1B5] = rng.choice([rng.randrange(1, 12), rng.randrange(1, 60), 1])
            r[0x1AF], r[0x1B0] = rng.randint(1, 3), rng.randint(0, 2)
            r[0x1B1], r[0x1B2] = rng.choice([4, 6, 8]), rng.choice([4, 6])
            r[0x1B3], r[0x1B4] = rng.choice([0, 1, 2, 0xFF]), 0
            r[0xE7] = rng.choice([1, 1, 2, 0x81, 3])
            r[0x117] = rng.choice([0, 0, 3, 9])
            r[0x11E] = rng.choice([0, 0, 4])
            r[0x6B] = rng.choice([6, 1])
            r[0x111:0x117] = bytes(rng.choice([0, 0, 5]) for _ in range(6))
            r[0xEF] = rng.choice([0, 3])
            cb[4] = rng.choice([1, 2, 2])
            cb[0x0F] = rng.choice([0, 1, 2, 3])
            cb[0x12] = rng.randrange(8)
            cb[0] = rng.choice([0, 0, 0, 0x11])
            if cb[0]:
                r[0x1E + rng.randrange(5)] = cb[0]
            if rng.random() < 0.3:
                cb[0x13] = 0                               # a party member: a body on its square when it drops
            x['record'] = r.hex()
            x['combat'] = cb.hex()
        a = cr[0]
        items, weapon = [], False
        if rng.random() < 0.6:
            t = rng.choice([3, 4, 0x11, 0x42, 0x1C, 0x20, 0x43, 0x1E])
            it = bytearray(0x3E)
            it[0x2E] = t
            it[0x34] = 1
            it[0x39] = rng.choice([0, 1, 2, 5])
            it[0x3D] = rng.choice([0, 0x17])
            items.append(it.hex())
            weapon = True
            ent = bytearray(16)
            ent[0] = 0
            ent[2], ent[3], ent[4] = rng.randint(1, 2), rng.choice([6, 8, 12]), rng.choice([0, 1])
            ent[9], ent[10], ent[11] = 1, 6, rng.choice([0, 1])
            ent[12] = rng.choice([0, 1, 2, 7, 12])
            ent[14] = rng.choice([0, 0x14, 0x04])
            c['item_table'][str(t)] = ent.hex()
        a['items'], a['weapon'] = items, weapon
        c['ammo'] = 0 if items and rng.random() < 0.4 else None
        if rng.random() < 0.25:
            # a backstab set-up: a thief attacker, the defender attacked twice already, small, facing away
            d = cr[c['defender']]
            r = bytearray.fromhex(a['record'])
            r[0x117] = rng.choice([1, 5, 9])
            a['record'] = r.hex()
            r = bytearray.fromhex(d['record'])
            r[0xE7] = rng.choice([1, 0x81])
            d['record'] = r.hex()
            cb = bytearray.fromhex(d['combat'])
            cb[0x0F] = 2
            cb[9] = sotsb_direction(a['at'][0], a['at'][1], d['at'][0], d['at'][1])
            d['combat'] = cb.hex()
        c['effects_note'] = None
        out.append(c)
    return out


# ---- --pick (s156): the target pick DS:8A8E in a fight, tpov_00c9:1fa1, with its aim :1d7c ---------------------------
PICK = 0x16E8B            # tpov_00c9:1fa1 (spell, ai, var found)
P_ACQUIRE = 0x18ADB       # tpov_00c9:3bf1 (creature, range, 0, 1): the AI's target search (scripted)
P_AIM = 0x186C5           # tpov_00c9:37db: Aim (scripted)
P_LINE = 0x39834          # tpov_0151:16e3 (text): a line
P_SHOW = 0x41A6D          # tpov_018b:029d (y, x): a square shown
SPELLS = 0x449D           # the spell table, DS:449D + 16 * id (byte 6 at DS:44A3: the pick mode)
P_LIST = 0x8C63           # DS:8C63 + 4k, k = 1..DS:8C66: the targets


class PickOracle(MovesOracle):
    """--pick: the fight's target pick tpov_00c9:1fa1 (spell, ai, var found) for creature 0 (DS:7D38) on MovesOracle's
    map, the spell's table row written (pick mode byte 6, effect byte 10, offensive byte 14). Run as they are: the aim
    tpov_00c9:1d7c, the area search tpov_0186:08d1, the helpless test tpov_0151:0e75, the cure target :1b5d, the
    casting level tpov_0151:2e86, the dice, the range tpov_0113:0ee1. Scripted: the AI's search :3bf1 (``acquire``: per
    call a creature put in the caster's +0x0A, or none) and Aim :37db (``aims``: per call a creature and its square, or
    not done). Logged: the lines (their text's length), the searches and the aims with their arguments."""

    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_ovr(P_ACQUIRE, self._acquire)
        e.trap_ovr(P_AIM, self._aim)
        e.trap_ovr(P_LINE, self._line)
        e.trap_ovr(P_SHOW, lambda e: e.pop_ret(4))
        self.refused = list(e.rb(e.ds(0x1B3B), 4))
        # the image's own rows of the handlers' pick spells 0x3D / 0x44 (``image`` cases)
        self.image_rows = {sp: bytes(e.rb(e.ds(SPELLS + 16 * sp), 16)) for sp in (0x3D, 0x44)}

    def _line(self, e):
        o_, s_ = e.arg(0), e.arg(2)
        self.log.append(['line', e.rb(s_ * 16 + o_)[0]])
        e.pop_ret(4)

    def _acquire(self, e):
        k = self.calls
        self.calls += 1
        script = self.case['acquire']
        who = script[k] if k < len(script) else None
        self.log.append(['acquire', e.arg(4) & 0xFF])
        if who is not None:
            cs, co = self.combats[0]
            ts, to = self.recs[who]
            e.wb(cs * 16 + co + 0x0A, to.to_bytes(2, 'little') + ts.to_bytes(2, 'little'))
        e.pop_ret(10, 1 if who is not None else 0)

    def _aim(self, e):
        k = self.calls
        self.calls += 1
        script = self.case['aims']
        a = script[k] if k < len(script) else None
        self.log.append(['aim', e.arg(8) & 0xFF, e.arg(10) & 0xFF, e.arg(12) & 0xFF])
        ro, rs, do_, ds_ = e.arg(0), e.arg(2), e.arg(4), e.arg(6)
        if a is None:
            e.wb(rs * 16 + ro, bytes(7))                 # Aim clears its result and done first (tpov_00c9:37db)
            e.wb(ds_ * 16 + do_, [0])
        else:
            who, x, y = a
            ts, to = self.recs[who] if who is not None else (0, 0)
            e.wb(rs * 16 + ro, to.to_bytes(2, 'little') + ts.to_bytes(2, 'little') + bytes([x, y, 0]))
            e.wb(ds_ * 16 + do_, [1])
        e.pop_ret(20)

    def run_pick(self, case):
        e = self.e
        self.setup(case)
        self.calls = 0
        e.set_dsb(0x67E7, 5)
        e.set_dsb(0x8C66, 0x55)
        e.set_dsb(0x87DD, 0x55)
        for k in range(1, 12):
            e.wb(e.ds(P_LIST + 4 * k), bytes(4))
        if case.get('image'):
            row = self.image_rows[case['spell']]
        else:
            row = bytearray(16)
            row[6], row[10], row[14] = case['mode'], case['effect'], case['offensive']
        e.wb(e.ds(SPELLS + 16 * case['spell']), row)
        cs, co = self.combats[0]
        other = case['other']
        ts, to = self.recs[other] if other is not None else (0, 0)
        e.wb(cs * 16 + co + 0x0A, to.to_bytes(2, 'little') + ts.to_bytes(2, 'little'))
        found = e.alloc(2)
        e.wb(found[0] * 16, [0xEE])
        e.call(PICK, [case['spell'], case['ai'], found[0], found[1]])
        out = self.after(case)
        out['found'] = e.rb(found[0] * 16)[0]
        out['count'] = e.dsb(0x8C66)
        out['list'] = [self._who(*reversed(struct.unpack('<HH', e.rb(e.ds(P_LIST + 4 * k), 4))))
                       for k in range(1, min(out['count'], 11) + 1)]
        out['multi'] = e.dsb(0x87DD)
        out['aim_square'] = [e.dsb(0x8D8B), e.dsb(0x8D8C)]
        o_, s_ = struct.unpack('<HH', e.rb(cs * 16 + co + 0x0A, 4))
        out['other_after'] = self._who(s_, o_) if (s_, o_) != (0, 0) else None
        out['refused'] = self.refused
        out['row'] = bytes(row).hex()
        return out


def pick_cases(n, seed=15610):
    rng = random.Random(seed)
    out = []
    for c in moves_cases(n, seed, 'flee'):
        cr = c['creatures']
        for x in cr:
            if x['at'][2] > 1 and (x['at'][0] > 46 or x['at'][1] > 22):
                x['at'][2] = 1
            r = bytearray.fromhex(x['record'])
            r[0xE7] = rng.choice([0, 1, 2, 3, 4, 5])
            r[0xEE] = rng.choice([0, 1, 2, 3, 4, 7, 0xFF])
            r[0x1A6] = rng.choice([0, 0, 0, 1, 2])
            x['record'] = r.hex()
        c['spell'] = rng.choice([3, 0x17, 0x31, 0x5E, 0x4F, 0x53, 0x20, 0x44, 0x3D, 0x10])
        c['mode'] = rng.choice([0, 1, 2, 3, 4, 5, 5, 6, 7, 8, 9, 0x0A, 0x0B, 0x0E, 0x0F, 0x0F, 0x13, 0x22])
        c['effect'] = rng.choice([0, 0x33, 0x34, 0x35, 0x1F, 0x12, 0x2C])
        c['offensive'] = rng.choice([0, 1, 1, 1])
        c['ai'] = rng.choice([1, 1, 1, 0])
        c['other'] = rng.choice([None, None, rng.randrange(len(cr))])
        k = len(cr)
        c['acquire'] = [rng.choice([None] + [rng.randrange(k) for _ in range(4)]) for _ in range(12)]
        c['aims'] = [rng.choice([None] + [(rng.randrange(k), rng.randrange(50), rng.randrange(25))
                                          for _ in range(4)]) for _ in range(12)]
        if rng.random() < 0.2:
            # the handlers' pick: spell 0x3D or 0x44 with the image's own table row, the AI's (DS:8A8E(found, 1, spell))
            c['spell'], c['image'], c['ai'] = rng.choice([0x3D, 0x44]), 1, 1
        out.append(c)
    return out


# ---- --target (s156): Aim's attack tpov_00c9:2e7c (attack mode) with the ally check :2b73 and the sweep :0f46 -----------
TARGET = 0x17D66          # tpov_00c9:2e7c (creature, target, attack mode, var done, var result)
T_ASK = 0x3EA58           # tpov_016b:1885: the yes/no question (scripted)


class TargetOracle(MovesOracle):
    """--target: Aim's attack tpov_00c9:2e7c in attack mode for creature 0 against creature ``target``. Run as they
    are: the ally check :2b73 (the question tpov_016b:1885 answered by ``answer``), the team count tpov_0151:2b1c, the
    sweep :0f46 with its list tpov_0151:2b70 and distance tpov_0151:2d10, the ranged-weapon tests tpov_0151:3466 /
    :34a9 and the ammunition :34fd. Trapped and logged (MovesOracle): the note :1638, the attack :16c7 (with its
    ammunition: the attacker's item number, -1 none), the end of actions, the lines."""

    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_ovr(T_ASK, self._ask)
        e.trap_ovr(0x39890, lambda e: (self.log.append(['line']), e.pop_ret(12)))   # tpov_0151:173f

    def _ask(self, e):
        self.log.append(['ask'])
        e.pop_ret(12, ord('Y') if self.case['answer'] else ord('N'))

    def _attack(self, e):
        a = self._who(e.arg(16), e.arg(14))
        ao, as_ = e.arg(4), e.arg(6)
        k, o_, s_ = -1, *struct.unpack('<HH', e.rb(self.recs[a][0] * 16 + 0x161, 4))
        i = 0
        while (s_, o_) != (0, 0) and i < 20:
            if (s_, o_) == (as_, ao):
                k = i
            o_, s_ = struct.unpack('<HH', e.rb(s_ * 16 + o_ + 0x2A, 4))
            i += 1
        self.log.append(['ammo', k if (as_, ao) != (0, 0) else -1])
        super()._attack(e)

    def run_target(self, case):
        e = self.e
        self.setup(case)
        e.set_dsb(0x67E7, 5)
        view = e.dsptr(0x67CA)
        e.wb(view[0] * 16 + view[1] + 0x666, bytes(2))
        e.set_dsb(0x87CC, 5)
        e.set_dsb(0x87CD, 5)
        c, t = self.recs[0], self.recs[case['target']]
        # the readied arrows / bolts +0x191 / +0x195 (SotsbRecalc's types 0x1E / 0x0C), as the recalculation sets them
        o_, s_ = struct.unpack('<HH', e.rb(c[0] * 16 + 0x161, 4))
        while (s_, o_) != (0, 0):
            t_ = e.rb(s_ * 16 + o_ + 0x2E)[0]
            if t_ in (0x1E, 0x0C):
                e.wb(c[0] * 16 + (0x191 if t_ == 0x1E else 0x195), o_.to_bytes(2, 'little') + s_.to_bytes(2, 'little'))
            o_, s_ = struct.unpack('<HH', e.rb(s_ * 16 + o_ + 0x2A, 4))
        done, res = e.alloc(2), e.alloc(8)
        e.wb(done[0] * 16, [0xEE])
        e.call(TARGET, [c[0], c[1], t[0], t[1], 1, done[0], done[1], res[0], res[1]])
        out = self.after(case)
        out['done'] = e.rb(done[0] * 16)[0]
        o_, s_ = struct.unpack('<HH', e.rb(res[0] * 16, 4))
        out['result'] = [self._who(s_, o_) if (s_, o_) != (0, 0) else None] + list(e.rb(res[0] * 16 + 4, 2))
        out['allies_cell'] = e.rb(view[0] * 16 + view[1] + 0x666)[0]
        out['teams_after'] = [e.dsb(0x87CC), e.dsb(0x87CD)]
        out['hostile'] = [e.rb(s * 16 + 0x1A8)[0] for s, _ in self.recs]
        return out


def target_cases(n, seed=15611):
    rng = random.Random(seed)
    out = []
    for c in moves_cases(n, seed, 'flee'):              # targets up to 9 squares out
        cr = c['creatures']
        for x in cr:
            if x['at'][2] > 1 and (x['at'][0] > 46 or x['at'][1] > 22):
                x['at'][2] = 1                          # the grid rebuild's edge (see attack_cases)
        c['target'] = rng.randrange(1, len(cr))
        c['answer'] = rng.choice([0, 1])
        c['kill'] = None
        for i, x in enumerate(cr):
            r = bytearray.fromhex(x['record'])
            cb = bytearray.fromhex(x['combat'])
            r[0x1A6] = rng.choice([0, 0, 0, 1])
            r[0xEE] = rng.choice([0, 0, 1, 3])
            r[0xFF] = rng.choice([0, 0x80, 0x81, 0xB3, 0xFF])
            if i == 0:
                r[0x1A9] = rng.choice([0, 0, 1])
                r[0x1AD] = rng.choice([0, 1, 2])
                cb[5] = rng.choice([0, 1, 2, 4])
            x['record'] = r.hex()
            x['combat'] = cb.hex()
        a = cr[0]
        items, weapon = [], False
        if rng.random() < 0.6:
            t = rng.choice([0x20, 0x43, 0x30, 0x31])
            it = bytearray(0x3E)
            it[0x2E] = t
            it[0x34] = 1
            items.append(it.hex())
            weapon = True
            ent = bytearray(16)
            ent[12] = rng.choice([0, 1, 2, 7])
            ent[14] = rng.choice([0, 0x14, 0x10, 0x1C, 0x09, 0x88, 0x0A])
            c['item_table'][str(t)] = ent.hex()
            for at in (0x1E, 0x0C):
                if rng.random() < 0.5:
                    am = bytearray(0x3E)
                    am[0x2E] = at
                    am[0x34] = 1
                    am[0x39] = rng.randint(1, 5)
                    items.append(am.hex())
                    ament = bytearray(16)
                    ament[0] = 11                           # not a hand slot (the engine's equipment reads byte 0)
                    c['item_table'][str(at)] = ament.hex()
        a['items'], a['weapon'] = items, weapon
        out.append(c)
    return out


# ---- --aim (s156): Aim tpov_00c9:37db whole with its cursor walk :302d and the menu routine scripted ------------------
AIM = 0x186C5             # tpov_00c9:37db (creature, range, attack mode, squares, creatures, var done, var result)
AIM_MENU = 0x3D59C        # tpov_016b:03c9 (var extended, ..., words, prompt): scripted (the menu routine's answer)
AIM_TEXT = 0x575D         # root:575d (text, ...): a line ("Range = n" logged)
AIM_CLEAR = 0x1EE9        # root:1ee9 (4 bytes): a window cleared
AIM_START = 0x39A36       # tpov_0151:18e5 (4 bytes)
AIM_CELL = 0x41A6D        # tpov_018b:029d (y, x): a cell redrawn
AIM_VIEW = 0x42AD7        # tpov_018b:1307 (1, 3, creature)
AIM_FLIGHT = 0x39BAF      # tpov_0151:1a5e (delay, frames, from, to): the cursor's flight (logged)
AIM_BODIES = 0x868E       # DS:868E + 7k (k = 1..DS:86CD): a body's creature (far pointer), x, y, terrain
# the menu routine's answers (byte, extended flag) for the keys a player presses; the walk's menu has one word
# ("Target" or "Exit"), the aim's "Next Prev Manual [Target] Center Exit"
AIM_KEYS = {'N': (0x4E, 0), 'P': (0x50, 0), 'M': (0x4D, 0), 'T': (0x54, 0), 'C': (0x43, 0), 'E': (0x45, 0),
            'Esc': (0, 0), 'Down': (0x50, 1), 'Up': (0x48, 1), 'PgUp': (0x49, 1), 'Right': (0x4D, 1),
            'PgDn': (0x51, 1), 'End': (0x4F, 1), 'Left': (0x4B, 1), 'Home': (0x47, 1), 'Space': (0x20, 0),
            'Bs': (0x37, 1), 'Ret': None}


def aim_answer(key, walk, offered):
    """What the menu routine tpov_016b:03c9 returns for ``key`` (None: it reads on). The walk's one word: Return is
    its hotkey (T or E), a letter only that hotkey; the aim's words: Return is not scripted (the lit entry is the
    Client's), T only when Target is shown."""
    if key == 'Ret':
        return ((0x54, 0) if offered else (0x45, 0)) if walk else None
    if key == 'T' and not offered:
        return None
    if walk and key == 'E' and offered:
        return None
    if walk and key in ('N', 'P', 'M', 'C'):
        return None
    return AIM_KEYS[key]


class AimOracle(MovesOracle):
    """--aim: Aim tpov_00c9:37db for creature 0 run whole on a MovesOracle map (the list :353b, the step :3610, the
    menu :2c85, the walk :302d, the target test :1144 with its trigger, the path tpov_0186:03e3, the ranged-weapon,
    ammunition and enemy tests), the menu routine tpov_016b:03c9 scripted from the case's ``keys`` (aim_answer: keys
    it would not return are skipped; past the script Escape). Aim's attack :2e7c trapped: logged with its target and
    answering ``attack_done``. Logged: the menus (the aim's with Target shown or not; the walk's with its cursor
    DS:8E1F / 8E20), the panels (the creature), the "Range = n" lines, the attacks."""

    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_ovr(AIM_MENU, self._menu)
        e.trap_ovr(TARGET, self._target)
        e.trap_ovr(M_PANEL, lambda e: (self.log.append(['panel', self._who(e.arg(2), e.arg(0))]), e.pop_ret(4)))
        e.trap_ovr(AIM_START, lambda e: e.pop_ret(8))
        e.trap_ovr(AIM_CELL, lambda e: e.pop_ret(4))
        e.trap_ovr(AIM_VIEW, lambda e: e.pop_ret(8))
        e.trap_start(0, AIM_TEXT, self._text)
        e.trap_start(0, AIM_CLEAR, Emu.ret(8))
        e.trap_start(0, 0x733F, Emu.ret(0))
        e.trap_ovr(AIM_FLIGHT, lambda e: (self.log.append(['fly']), e.pop_ret(12)))

    def _text(self, e):
        o_, s_ = e.arg(0), e.arg(2)              # (…, text): the text pushed last
        n = e.rb(s_ * 16 + o_)[0]
        t = e.rb(s_ * 16 + o_ + 1, n).decode('latin-1')
        self.texts.append(t)
        if t.startswith('Range'):
            self.log.append(['range', int(t.split('=')[1])])
        e.pop_ret(12)

    def _menu(self, e):
        o_, s_ = e.arg(14), e.arg(16)
        words = e.rb(s_ * 16 + o_ + 1, e.rb(s_ * 16 + o_)[0]).decode('latin-1')
        walk = e.dsb(0x8E21) == 1
        offered = 'Target' in words
        if walk:
            self.log.append(['walk', int(offered), e.dsb(0x8E1F), e.dsb(0x8E20)])
        else:
            self.log.append(['aim', int(offered)])
        ans = (0, 0)
        while self.key < len(self.case['keys']):
            k = self.case['keys'][self.key]
            self.key += 1
            # an extended key with the byte of N, P or T (Down: 0x50) on a menu with no creature makes Aim read the
            # square of a nil creature (slot 0: a machine artifact, not ported): not sent
            a = None if (k == "Down" and not walk and self.log[-2][0] != "panel") else aim_answer(k, walk, offered)
            if a is not None:
                ans = a
                break
        self.menus += 1
        if self.menus > 200:
            ans = (0, 0)
        e.wb(e.arg(2) * 16 + e.arg(0), [ans[1]])
        e.set_dsb(0x8A62, ans[1])                       # the routine's end: DS:8A62 = the extended flag
        e.pop_ret(22, ans[0])

    def _target(self, e):
        self.log.append(['attack', self._who(e.arg(12), e.arg(10))])
        e.wb(e.arg(6) * 16 + e.arg(4), [self.case['attack_done']])
        e.pop_ret(18)

    def run_aim(self, case):
        e = self.e
        self.setup(case)
        self.key, self.menus, self.texts = 0, 0, []
        e.set_dsb(0x67E7, 5)
        e.set_dsb(0x8E21, 0)
        e.set_dsb(0x8A61, 1)
        e.set_dsb(0x8A62, 0)
        e.set_dsb(0x8E28, 0)
        bodies = case.get('bodies', [])
        e.set_dsb(0x86CD, len(bodies))
        for k, (who, x, y) in enumerate(bodies, 1):
            s_, o_ = self.recs[who]
            e.wb(e.ds(AIM_BODIES + 7 * k), o_.to_bytes(2, 'little') + s_.to_bytes(2, 'little') + bytes([x, y, 0]))
        c = self.recs[0]
        o_, s_ = struct.unpack('<HH', e.rb(c[0] * 16 + 0x161, 4))
        while (s_, o_) != (0, 0):
            t_ = e.rb(s_ * 16 + o_ + 0x2E)[0]
            if t_ in (0x1E, 0x0C):
                e.wb(c[0] * 16 + (0x191 if t_ == 0x1E else 0x195), o_.to_bytes(2, 'little') + s_.to_bytes(2, 'little'))
            o_, s_ = struct.unpack('<HH', e.rb(s_ * 16 + o_ + 0x2A, 4))
        done, res = e.alloc(2), e.alloc(8)
        e.wb(done[0] * 16, [0xEE])
        e.wb(res[0] * 16, bytes([0xEE] * 7))
        e.call(AIM, [c[0], c[1], case['range'], case['attack'], case['squares'], case['takes'],
                     done[0], done[1], res[0], res[1]])
        out = self.after(case)
        out['done'] = e.rb(done[0] * 16)[0]
        o_, s_ = struct.unpack('<HH', e.rb(res[0] * 16, 4))
        out['result'] = [self._who(s_, o_) if (s_, o_) != (0, 0) else None] + list(e.rb(res[0] * 16 + 4, 2))
        out['lit'] = e.dsb(0x8A61)
        out['texts'] = self.texts
        return out


def aim_cases(n, seed=15612):
    rng = random.Random(seed)
    out = []
    walk_keys = ['Up', 'PgUp', 'Right', 'PgDn', 'Down', 'End', 'Left', 'Home']
    for c in target_cases(n, seed):
        cr = c['creatures']
        mx, my = cr[0]['at'][0], cr[0]['at'][1]
        c['range'] = rng.choice([0xFF, 0xFF, 1, 2, 3, 6, 12, 0])
        c['attack'] = rng.choice([1, 1, 0])
        c['squares'] = rng.choice([0, 0, 1])
        c['takes'] = rng.choice([1, 1, 1, 0])
        c['attack_done'] = rng.choice([0, 1])
        # bodies on body ground (0x1E / 0x1C) near the aimer, some under a creature's square
        bodies = []
        for _ in range(rng.choice([0, 0, 1, 3])):
            x = min(49, max(0, mx + rng.randint(-4, 4)))
            y = min(24, max(0, my + rng.randint(-4, 4)))
            bodies.append([rng.randrange(len(cr)), x, y])
            c['cells'].append([x, y, rng.choice([0x1E, 0x1C])])
        c['bodies'] = bodies
        keys = []
        for _ in range(rng.randint(1, 12)):
            r = rng.random()
            if r < 0.25:
                keys.append(rng.choice(['N', 'P', 'N', 'C', 'Down', 'Space', 'T']))
            elif r < 0.45:
                keys.append('M')
                for _ in range(rng.randint(0, 10)):
                    keys.append(rng.choice(walk_keys + walk_keys + ['Space', 'Bs', 'T', 'E']))
                keys.append(rng.choice(['T', 'Ret', 'Esc', 'E', 'Ret']))
            else:
                keys.append(rng.choice(['T', 'N', 'P', 'M']))
        keys.append(rng.choice(['T', 'E', 'Esc']))
        c['keys'] = keys
        out.append(c)
    return out


# ---- --acquire (s156): the AI's target search tpov_00c9:3bf1 ----------------------------------------------------------
ACQUIRE = 0x18ADB         # tpov_00c9:3bf1 (creature, range, relaxed, force new): found


class AcquireOracle(MovesOracle):
    """--acquire: the AI's target search tpov_00c9:3bf1 for creature 0 run whole on a MovesOracle map: the clearing of
    its +0x0A (force new, or the remembered one on its side, out of play or refused by :1144), the enemy list
    tpov_0151:2b70 (the lure DS:8E23 first for a carrier of 0x5B), the 20 tries of 1d(count) (the lure's first try
    without dice), the second pass with the arena's +6 set, the target test :1144 with its trigger (logged)."""

    def run_acquire(self, case):
        e = self.e
        self.setup(case)
        cs, co = self.combats[0]
        other = case['other']
        ts, to = self.recs[other] if other is not None else (0, 0)
        e.wb(cs * 16 + co + 0x0A, to.to_bytes(2, 'little') + ts.to_bytes(2, 'little'))
        lure = case['lure']
        ls, lo = self.recs[lure] if lure is not None else (0, 0)
        e.set_dsw(0x8E23, lo)
        e.set_dsw(0x8E25, ls)
        c = self.recs[0]
        found = e.call(ACQUIRE, [c[0], c[1], case['range'], case['relaxed'], case['force']])[0] & 0xFF
        out = self.after(case)
        out['found'] = found
        o_, s_ = struct.unpack('<HH', e.rb(cs * 16 + co + 0x0A, 4))
        out['other_after'] = self._who(s_, o_) if (s_, o_) != (0, 0) else None
        out['line_mode'] = e.rb(e.dsptr(ARENA_PTR)[0] * 16 + e.dsptr(ARENA_PTR)[1] + 6)[0]
        return out


def acquire_cases(n, seed=15613):
    rng = random.Random(seed)
    out = []
    for c in moves_cases(n, seed, 'flee'):
        cr = c['creatures']
        k = len(cr)
        c['range'] = rng.choice([1, 2, 4, 9, 0xFF])
        c['relaxed'] = rng.choice([0, 1])
        c['force'] = rng.choice([0, 0, 1])
        c['other'] = rng.choice([None, None, rng.randrange(k)])
        c['lure'] = rng.choice([None, None, rng.randrange(k)])
        if rng.random() < 0.4:
            cr[0]['effects'] = cr[0]['effects'] + [0x5B]
        out.append(c)
    return out

# ---- --postpone (s161): the casting time tpov_00c9:2558 (OVR 0x17442) ---------------------------------------------------
POSTPONE = 0x17442        # tpov_00c9:2558 (spell, flag, var result)
P_ASK = 0x2ACBB           # tpov_0100:3b5a: the spell list (spell 0 only)
P_PRINT = 0x39834         # tpov_0151:16e3 (text): the camp-only message
P_CLEAR = 0x3B581         # tpov_0151:3430
P_VIEW = 0x42AD7          # tpov_018b:1307 (1, 3, creature)
P_PANEL = 0x38DE0         # tpov_0151:0c8f (creature)
P_CAST_NOW = 0x2DA4E      # tpov_0113:1403 (spell, flag, 1, var result)
P_LINE = 0x39890          # tpov_0151:173f (1, 10, text, creature): "begins casting"
SPELLS_DS = 0x449D        # the spell table, 16 bytes per id: +11 usable in a fight (DS:44A8), +12 the casting time


class PostponeOracle(RoundOracle):
    """--postpone: the casting time tpov_00c9:2558 run whole on a turn order of made-up creatures: slot k (1-based) at
    DS:8E26 + 4k, DS:8F4A the slot being played (the caster's, DS:7D38), the spell table's two bytes poked per case;
    the end of actions tpov_0151:2dec and the dice tpov_0145:11c6 run as they are; the spell list, the messages, the
    display and the cast now tpov_0113:1403 trapped and logged."""

    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_ovr(P_ASK, lambda e: (self.log.append(['ask']), e.pop_ret(12, 0)))
        e.trap_ovr(P_PRINT, lambda e: (self.log.append(['print']), e.pop_ret(4)))
        e.trap_ovr(P_CLEAR, lambda e: (self.log.append(['clear']), e.pop_ret(0)))
        e.trap_ovr(P_VIEW, lambda e: (self.log.append(['view']), e.pop_ret(8)))
        e.trap_ovr(P_PANEL, lambda e: (self.log.append(['panel']), e.pop_ret(4)))
        e.trap_ovr(P_CAST_NOW, lambda e: (self.log.append(['castnow', e.arg(8) & 0xFF, e.arg(6) & 0xFF,
                                                           e.arg(4) & 0xFF]), e.pop_ret(10)))
        e.trap_ovr(P_LINE, lambda e: (self.log.append(['line']), e.pop_ret(12)))

    def run_postpone(self, case):
        e = self.e
        e.reset_heap()
        self.log = []
        recs, combats = [], []
        for v in case['initiatives']:
            rec, cr = e.alloc(REC), e.alloc(22)
            c = bytearray(22)
            c[3] = v & 0xFF
            c[0] = 0xEE
            e.wb(cr[0] * 16, c)
            e.wb(rec[0] * 16 + COMBAT, cr[1].to_bytes(2, 'little') + cr[0].to_bytes(2, 'little'))
            recs.append(rec)
            combats.append(cr)
        for k in range(1, 0x49):
            p = recs[k - 1] if k <= len(recs) else (0, 0)
            e.wb(e.ds(0x8E26 + 4 * k), p[1].to_bytes(2, 'little') + p[0].to_bytes(2, 'little'))
        slot = case['slot']
        e.set_dsb(0x8F4A, slot)
        # slot 0x49 (s162) is DS:8F4A-8F4D: offset DS:8F4A / 8F4B, segment DS:8F4C / 8F4D (two game bytes, 0x41 / 0x09
        # at a new game); slot 0x4A is DS:8F4E-8F51. Set every case: an order of 0x48 reads slot 0x49 and may write it.
        e.wb(e.ds(0x8F4B), bytes(7))
        if 'stray' in case:
            # a made-up creature where DS:8F4C:8F4A points (offset = the slot, DS:8F4B = 0), its combat +3 = stray
            seg = e.alloc(REC + 0x50)[0]
            scr = e.alloc(22)
            c = bytearray(22)
            c[3] = case['stray'] & 0xFF
            e.wb(scr[0] * 16, c)
            e.wb(seg * 16 + slot + COMBAT, scr[1].to_bytes(2, 'little') + scr[0].to_bytes(2, 'little'))
            e.wb(e.ds(0x8F4C), seg.to_bytes(2, 'little'))
        e.set_dsptr(0x7D38, recs[slot - 1])
        spell = case['spell']
        e.set_dsb(SPELLS_DS + 16 * spell + 11, case['usable'])
        e.set_dsb(SPELLS_DS + 16 * spell + 12, case['time'])
        e.set_dsw(0x599C, case['seed'] & 0xFFFF)
        e.set_dsw(0x599E, case['seed'] >> 16)
        res = e.alloc(2)
        e.wb(res[0] * 16, [0xEE])
        e.call(POSTPONE, [spell, case['flag'], res[0], res[1]])
        index = {(s, o): i for i, (s, o) in enumerate(recs)}
        slots = []
        for k in range(1, 0x49):
            off, seg = e.dsw(0x8E26 + 4 * k), e.dsw(0x8E28 + 4 * k)
            slots.append(-1 if (off, seg) == (0, 0) else index.get((seg, off), -2))
        out = dict(case)
        out['log'] = self.log
        out['result'] = e.rb(res[0] * 16)[0]
        out['slots_after'] = slots
        out['ds8f4a_after'] = e.dsb(0x8F4A)
        out['ds8f46_after'] = bytes(e.rb(e.ds(0x8F46), 12)).hex()   # slot 0x48, DS:8F4A-8F4D, slot 0x4A
        out['combat_after'] = [bytes(e.rb(s * 16, 22)).hex() for s, _ in combats]
        out['seed_after'] = e.dsw(0x599C) | e.dsw(0x599E) << 16
        return out


# ---- --terrain (s161): the terrain check tpov_0145:0c52 (OVR 0x36A3A) --------------------------------------------------
TERRAIN_CHECK = 0x36A3A   # tpov_0145:0c52 (flag, creature)
TC_SAVE = 0x36F1F         # tpov_0145:1137 (creature, type, modifier): the saving throw
TC_ADD_MSG = 0x37EB0      # tpov_0145:20c8 (creature, id, minutes, param, on-remove, save negates, saved, text)
TC_HANDLER = 0x3620B      # tpov_0145:0423 (id, var creature, record, removed): the effect's handler
TC_ADD = 0x3701D          # tpov_0145:1235 (creature, id, minutes, param, on-remove)
TC_DIES = 0x35DE8         # tpov_0145:0000 (creature, status, text)
TC_LINE = 0x39890         # tpov_0151:173f (creature, text, row 10, pause 0): "is poisoned"
TC_PAUSE = 0x5FF7         # root:5ff7
STINKING_LIST = 0x8D91    # the stinking cloud's list (0x1E-byte nodes: caster +0, next +4, kept terrain +8 + i,
                          # clouded +0x10 + i, square +0x1A / +0x1B, number +0x1C)


class TerrainOracle(MovesOracle):
    """--terrain: the terrain check tpov_0145:0c52 run whole on MovesOracle's map: the square scan tpov_018b:0c80, the
    effect searches tpov_0151:28c8, the slot's x / y tpov_018b:0bb0 / :0bd8, the cloud's caster tpov_0145:0b15 (on the
    stinking list DS:8D91 built per case) and the dice as they are; the saving throw (scripted, logged), the effect with
    its message (logged with the current creature DS:7D38; it appends the node so the later search finds it), the
    handler call (logged: whether its record is nil), the line, the pause, the effect add and the death trapped and
    logged."""

    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e

        def save(em):
            self.log.append(['save', self._who(em.arg(6), em.arg(4)), em.arg(2) & 0xFF, em.arg(0) & 0xFF])
            saves = self.case.get('saves', [])
            r = saves[self.saves] if self.saves < len(saves) else 0
            self.saves += 1
            em.pop_ret(8, r)
        e.trap_ovr(TC_SAVE, save)

        def add_msg(em):
            c = self._who(em.arg(18), em.arg(16))
            eid, minutes = em.arg(14) & 0xFF, em.arg(12)
            self.log.append(['add', c, eid, minutes, em.arg(10) & 0xFF, em.arg(8) & 0xFF, em.arg(6) & 0xFF,
                             em.arg(4) & 0xFF, self._who(em.dsw(0x7D3A), em.dsw(0x7D38))])
            self._append(c, [eid, minutes & 0xFF, minutes >> 8, em.arg(10) & 0xFF, 0])
            em.pop_ret(20)
        e.trap_ovr(TC_ADD_MSG, add_msg)

        def handler(em):
            vs, vo = em.arg(8), em.arg(6)
            off, seg = struct.unpack('<HH', em.rb(vs * 16 + vo, 4))
            self.log.append(['handler', self._who(seg, off), em.arg(10) & 0xFF,
                             0 if (em.arg(4), em.arg(2)) == (0, 0) else 1])
            em.pop_ret(12)
        e.trap_ovr(TC_HANDLER, handler)
        e.trap_ovr(TC_LINE, lambda em: (self.log.append(['say', self._who(em.arg(10), em.arg(8))]), em.pop_ret(12)))
        e.trap_start(0, TC_PAUSE, lambda em: em.pop_ret(0))
        e.trap_ovr(TC_ADD, lambda em: (self.log.append(['addEffect', self._who(em.arg(10), em.arg(8)), em.arg(6) & 0xFF,
                                                         em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0) & 0xFF]),
                                       em.pop_ret(12)))
        e.trap_ovr(TC_DIES, lambda em: (self.log.append(['dies', self._who(em.arg(8), em.arg(6)), em.arg(4) & 0xFF]),
                                        em.pop_ret(10)))

    def _append(self, i, node):
        e = self.e
        seg, off = self.recs[i]
        at = seg * 16 + off + 0xFB
        while True:
            o, s = struct.unpack('<HH', e.rb(at, 4))
            if (o, s) == (0, 0):
                break
            at = s * 16 + o + 5
        p = e.alloc(9)
        e.wb(p[0] * 16, bytes(node) + bytes(4))
        e.wb(at, p[1].to_bytes(2, 'little') + p[0].to_bytes(2, 'little'))

    def run_terrain(self, case):
        e = self.e
        self.setup(case)
        self.saves = 0
        head = (0, 0)
        for caster, node in reversed(list(zip(case['clouds_casters'], case['clouds']))):
            p = e.alloc(0x1E)
            b = bytearray(bytes.fromhex(node))
            s, o = self.recs[caster]
            b[0:4] = o.to_bytes(2, 'little') + s.to_bytes(2, 'little')
            b[4:8] = head[1].to_bytes(2, 'little') + head[0].to_bytes(2, 'little')
            e.wb(p[0] * 16, b)
            head = p
        e.set_dsptr(STINKING_LIST, head)
        e.set_dsptr(0x7D38, self.recs[case['current']])
        s, o = self.recs[0]
        e.call(TERRAIN_CHECK, [s, o, case['flag']])
        out = self.after(case)
        out['current_after'] = self._who(e.dsw(0x7D3A), e.dsw(0x7D38))
        out['mover_effects'] = []
        o_, s_ = struct.unpack('<HH', e.rb(s * 16 + 0xFB, 4))
        while (s_, o_) != (0, 0) and len(out['mover_effects']) < 20:
            out['mover_effects'].append(e.rb(s_ * 16 + o_)[0])
            o_, s_ = struct.unpack('<HH', e.rb(s_ * 16 + o_ + 5, 4))
        return out


def terrain_cases(n, seed=16102):
    """MovesOracle's creatures (the mover 0 with an icon of 1-4 cells), the squares around it typed 0x1D (stinking
    cloud), 0x1B (cloudkill), 0x1A (the third list's / the arena feature centre) or plain; 0-3 stinking clouds on the
    list near it, each with some cells clouded; the mover's +0xF2, +0x15E bit 3, highest level +0xEE (signed) and the
    effects 0x1F / 0x63 / 0x1E drawn per case; the flag 0 / 1; the two saving throws scripted."""
    rng = random.Random(seed)
    out = []
    for c in moves_cases(n, seed, 'flee'):
        cr = c['creatures']
        me = cr[0]
        mx, my, _ = me['at']
        me['at'] = [mx, my, rng.choice([1, 1, 1, 2, 3, 4])]
        r = bytearray(bytes.fromhex(me['record']))
        r[0x1A7] = rng.choice([1, 1, 1, 1, 1, 0])
        r[0xF2] = rng.choice([0, 0, 0, 0, 1, rng.randrange(256)])
        r[0x15E] = rng.choice([0, 0, 0, 8, rng.randrange(256)])
        r[0xEE] = rng.choice([0, 1, 3, 4, 4, 5, 5, 5, 6, 6, 6, 7, 8, 12, 0xFF, 0x80, rng.randrange(256)])
        me['record'] = r.hex()
        me['effects'] = [rng.choice([0x1F, 0x63, 0x1E, 0x10, 0x27]) for _ in range(rng.choice([0, 0, 0, 0, 1, 2]))]
        mix = rng.choice([[0x1D], [0x1B], [0x1A], [0x1D, 0x1B], [0x1D, 0x1B, 0x1A, 0x17], [0x1B, 0x1A, 0x17]])
        cells = [w for w in c['cells'] if abs(w[0] - mx) > 3 or abs(w[1] - my) > 3]
        for yy in range(my - 1, my + 3):
            for xx in range(mx - 1, mx + 3):
                if 0 <= xx < ARENA_W and 0 <= yy < ARENA_H and rng.random() < (0.85 if mx <= xx <= mx + 1 and my <= yy <= my + 1 else 0.4):
                    cells.append([xx, yy, rng.choice(mix)])
        c['cells'] = cells
        clouds, casters = [], []
        for _ in range(rng.choice([0, 1, 1, 2, 3])):
            node = bytearray(0x1E)
            node[0x1A] = (mx + rng.randint(-2, 1)) & 0xFF
            node[0x1B] = (my + rng.randint(-2, 1)) & 0xFF
            node[0x1C] = rng.randrange(4)
            for i in range(1, 5):
                node[0x10 + i] = rng.choice([0, 1, 1])
                node[8 + i] = rng.choice([0x17, 0x1D, 0x1B, 0x1E])
            clouds.append(node.hex())
            casters.append(rng.randrange(len(cr)))
        c.update(clouds=clouds, clouds_casters=casters, current=rng.randrange(len(cr)), flag=rng.choice([0, 1, 1]),
                 saves=[rng.choice([0, 1]) for _ in range(2)])
        out.append(c)
    return out


# ---- --aistep (s161): one AI step tpov_0090:08ce (OVR 0xD850) -----------------------------------------------------------
AI_STEP = 0xD850          # tpov_0090:08ce (creature)
AS_KEY = 0xE119           # tpov_0090:1197 (creature): the key check (no key)
AS_TERRAIN = 0x36A3A      # tpov_0145:0c52 (flag, creature)
AS_CLEAR = 0x39978        # tpov_0151:1827
AS_VISIBLE = 0x41EAD      # tpov_018b:06dd (byte, creature)
AS_INVIEW = 0x41E7C       # tpov_018b:06ac (x, y)
AS_ICON = 0x43047         # tpov_0195:04d5 (5 bytes): the icon drawn
AI_STEPS_DS = 0x32C       # DS:032C + 5 x row + attempt: the step offsets


class AiStepOracle(FleeOracle):
    """--aistep: one AI step tpov_0090:08ce run whole for creature 0 on FleeOracle's map: the finish :1125 (with the
    helpless test, the ranged test tpov_0151:3466, the guard tpov_0151:2e3b and the end of actions), the second-class
    test tpov_0164:0d6b, the direction tpov_0151:38c8, the step test :06bb, the flee tpov_00c9:0d3b, the target search
    tpov_00c9:3bf1, the facing tpov_018b:0ab9, the free attacks tpov_00c9:0902, the move tpov_00c9:06f7 (with the guards
    :060e), the helpless test tpov_0151:0e75 and the dice as they are; the key check (no key), the display, the attack
    (MovesOracle: an attack may take the mover out of play, ``kill``) and the terrain check tpov_0145:0c52 trapped and
    logged (with the mover's initiative, movement and in-play byte at the call; ``terr_out`` takes it out of play
    there). DS:59C6 / 59C7 (last direction, blocks), DS:87E2 (morale), DS:8E13 (enemy-side HP %), DS:89D9 (the party's
    facing) per case; DS:8E27 = 0."""

    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_start(0, 0x575D, Emu.ret(12))
        e.trap_start(0, 0x3CC4, Emu.ret(0))
        e.trap_start(0, 0x7E60, Emu.ret(2))
        e.trap_ovr(AS_KEY, Emu.ret(4, 0))
        e.trap_ovr(AS_CLEAR, Emu.ret(0))
        e.trap_ovr(AS_VISIBLE, lambda em: em.pop_ret(6, self.case.get('visible', 0)))
        e.trap_ovr(AS_INVIEW, Emu.ret(4, 0))
        e.trap_ovr(AS_ICON, Emu.ret(10))

        def terrain(em):
            i = self._who(em.arg(4), em.arg(2))
            cs, co = self.combats[i]
            rs, ro = self.recs[i]
            self.log.append(['terrain', em.arg(0) & 0xFF, i, em.rb(cs * 16 + co + 3)[0], em.rb(cs * 16 + co + 6)[0],
                             em.rb(rs * 16 + ro + 0x1A7)[0]])
            if self.case.get('terr_out'):
                em.wb(rs * 16 + ro + 0x1A7, [0])
            em.pop_ret(6)
        e.trap_ovr(AS_TERRAIN, terrain)

    def run_aistep(self, case):
        e = self.e
        self.setup(case)
        cs, co = self.combats[0]
        other = case['other']
        ts, to = self.recs[other] if other is not None else (0, 0)
        e.wb(cs * 16 + co + 0x0A, to.to_bytes(2, 'little') + ts.to_bytes(2, 'little'))
        e.set_dsb(0x59C6, case['last'])
        e.set_dsb(0x59C7, case['blocks'])
        e.set_dsb(0x87E2, case['morale'])
        e.set_dsb(0x8E13, case['hp_pct'])
        e.set_dsb(0x89D9, case['facing'])
        e.set_dsb(0x8E27, 0)
        e.set_dsptr(0x7D38, self.recs[0])
        s, o = self.recs[0]
        e.call(AI_STEP, [s, o])
        out = self.after(case)
        out['steps'] = bytes(e.rb(e.ds(AI_STEPS_DS), 40)).hex()
        out['last_after'] = e.dsb(0x59C6)
        out['blocks_after'] = e.dsb(0x59C7)
        o_, s_ = struct.unpack('<HH', e.rb(cs * 16 + co + 0x0A, 4))
        out['other_after'] = self._who(s_, o_) if (s_, o_) != (0, 0) else None
        out['slots_after'] = [list(e.rb(e.ds(SLOTS + 4 * (i + 1)), 4)) for i in range(len(self.recs))]
        out['status_after'] = [e.rb(rs * 16 + 0x1A6)[0] for rs, _ in self.recs]
        return out


def aistep_cases(n, seed=16103):
    rng = random.Random(seed)
    arm = random.Random(seed + 1)
    out = []
    for c in moves_cases(n, seed, 'flee'):
        cr = c['creatures']
        me = cr[0]
        r = bytearray(bytes.fromhex(me['record']))
        cb = bytearray(bytes.fromhex(me['combat']))
        r[0xFF] = rng.choice([0, 0, 0x10, 0x80, 0x80 + rng.randrange(0x80)])
        r[0x6C] = rng.choice([5, 5, 0, 2, rng.randrange(8)])
        cb[3] = rng.choice([0, 1, 5, 5, 12, 0x13, 0x80, 0xFF])
        cb[6] = rng.choice([0, 1, 2, 3, 4, 6, 8, 12, 12, 24, rng.randrange(256)])
        cb[0x14] = rng.choice([0, 0, 0, 1])
        cb[0x15] = rng.choice([0, 1, 2, 3, 4, 5, 6])
        me['record'] = r.hex()
        me['combat'] = cb.hex()
        if rng.random() < 0.15:
            me['effects'] = me['effects'] + [0x33]   # helpless (tpov_0151:0e75)
        if rng.random() < 0.3:
            # fleeing at the arena's edge: the step test's edge flag sends it to the flee tpov_00c9:0d3b
            used = {(x, y) for x, y, _ in (o['at'] for o in cr[1:])}
            for _ in range(20):
                at = rng.choice([[0, rng.randrange(25)], [49, rng.randrange(25)], [rng.randrange(50), 0],
                                 [rng.randrange(50), 24], [1, rng.randrange(25)], [rng.randrange(50), 1]])
                if tuple(at) not in used:
                    me['at'] = at + [1]
                    break
            cb[0x14] = 1
            cb[3] = rng.choice([1, 5, 12])
            cb[6] = rng.choice([2, 4, 6, 12])
            me['combat'] = cb.hex()
            c['cells'] = [w for w in c['cells'] if (w[0], w[1]) != tuple(me['at'][:2])]
        c.update(other=rng.choice([None] + list(range(1, len(cr))) * 3), last=rng.choice([0, 1, 4, 7, rng.randrange(8)]),
                 blocks=rng.choice([0, 0, 1, 2]), morale=rng.choice([0, 10, 50, rng.randrange(101)]),
                 hp_pct=rng.choice([0, 50, 100, rng.randrange(101)]), facing=rng.randrange(8),
                 visible=rng.choice([0, 1]), terr_out=rng.choice([0, 0, 0, 1]))
        # s162: a magic-user (+0x6C = 5) not fleeing, with body armour readied (+0x16D, the program's test) or carried
        # unreadied (the port reads the item list): the stay test's armour branch. Its own generator, so the cases
        # above keep their draws.
        if arm.random() < 0.4:
            r = bytearray(bytes.fromhex(me['record']))
            cb = bytearray(bytes.fromhex(me['combat']))
            r[0x6C] = 5
            if arm.random() < 0.8:
                cb[0x14] = 0
            t = arm.choice([t for t in range(1, 128) if str(t) not in c['item_table']])
            ent = bytearray(16)
            ent[0] = 2
            c['item_table'][str(t)] = ent.hex()
            it = bytearray(0x3E)
            it[0x2E] = t
            readied = arm.random() < 0.5
            it[0x34] = 1 if readied else 0
            me['items'] = [it.hex()]
            me['armour'] = readied
            me['record'] = r.hex()
            me['combat'] = cb.hex()
        out.append(c)
    return out


def postpone_cases(n, seed=16101):
    """Orders of 1-0x47 creatures; initiatives drawn from a few values so ties are common, some negative. Then (s162)
    n * 3 / 10 full orders of 0x48 (full_postpone_cases)."""
    return postpone_short_cases(n, seed) + full_postpone_cases(n * 3 // 10, seed + 1)


def full_postpone_cases(n, seed):
    """Full orders of 0x48: past slot 0x48 the walk reads slot 0x49, which is DS:8F4A-8F4D (the slot counter, a zero
    byte and two game bytes), as a creature pointer. The case puts a made-up creature there (``stray``: its
    initiative) below, equal to or above the caster's new one; most orders let the caster walk to slot 0x48."""
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        slot = rng.choice([1, 2, rng.randint(1, 0x48), rng.randint(0x40, 0x48), 0x48])
        init = rng.randint(1, 20)
        time = rng.choice([3, 6, 9, 15, 30, 60, rng.randrange(3, 256)])
        new = init - time // 3 if time // 3 < init else 1
        if rng.random() < 0.8:
            # every later creature above the caster's new initiative, or equal (the 1d2 then)
            later = [min(127, new + rng.choice([0, 1, 1, 2, 5])) for _ in range(0x48 - slot)]
        else:
            pool = rng.sample(range(-3, 21), rng.choice([1, 2, 3, 5]))
            later = [rng.choice(pool) for _ in range(0x48 - slot)]
        inits = [rng.randint(-3, 20) for _ in range(slot - 1)] + [init] + later
        kind = rng.choice(['below', 'below', 'below', 'equal', 'above'])
        stray = max(-128, min(127, new + {'below': -rng.randint(1, 5), 'equal': 0, 'above': rng.randint(1, 5)}[kind]))
        out.append({'seed': rng.getrandbits(32), 'initiatives': inits, 'slot': slot, 'flag': rng.choice([0, 1]),
                    'spell': rng.randint(1, 100), 'usable': 1, 'time': time, 'stray': stray, 'stray_kind': kind})
    return out


def postpone_short_cases(n, seed):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        count = rng.choice([1, 2, 3, rng.randint(4, 10), rng.randint(4, 10), rng.randint(10, 0x47)])
        pool = rng.sample(range(-3, 21), rng.choice([1, 2, 3, 5]))
        inits = [rng.choice(pool) for _ in range(count)]
        slot = rng.randint(1, count)
        if rng.random() < 0.8:
            inits[slot - 1] = rng.choice([v for v in pool if v > 0] or [rng.randint(1, 19)])
        time = rng.choice([0, 1, 2, 3, 3, 6, 9, 12, 15, 30, 60, rng.randrange(256)])
        if rng.random() < 0.5 and time // 3 and slot < count:
            # the new initiative (initiative - time div 3) equal to a later creature's: the 1d2 of a tie
            inits[slot - 1] = max(1, min(127, inits[rng.randint(slot, count - 1)] + time // 3))
        out.append({'seed': rng.getrandbits(32), 'initiatives': inits, 'slot': slot, 'flag': rng.choice([0, 1]),
                    'spell': rng.randint(1, 100), 'usable': rng.choice([0, 1, 1, 1, 1, rng.randrange(256)]),
                    'time': time})
    return out


def main():
    gamedir = sys.argv[1]
    if '--dice' in sys.argv[2:]:
        rest = [a for a in sys.argv[2:] if a != '--dice']
        o = RoundOracle(gamedir)
        res = [run_dice(o, c) for c in dice_cases(int(rest[0]) if rest else 1000)]
        json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routine': 'tpov_0145:1211', 'cases': res},
                  sys.stdout, separators=(',', ':'))
        return
    if '--order' in sys.argv[2:]:
        rest = [a for a in sys.argv[2:] if a != '--order']
        o = RoundOracle(gamedir)
        res = [run_order(o, c) for c in order_cases(int(rest[0]) if rest else 600)]
        json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routine': 'tpov_0089:0741', 'cases': res},
                  sys.stdout, separators=(',', ':'))
        return
    for flag, runner, gen, routine, default in (('--turn', 'run_turn', turn_cases, 'tpov_0089:089e', 600),
                                                ('--endround', 'run_end', end_cases, 'tpov_0089:0f61', 600),
                                                ('--step', 'run_step', step_cases, 'tpov_0090:06bb', 1000),
                                                ('--dispel', 'run_dispel', dispel_cases, 'tpov_0113:3337', 600),
                                                ('--free', 'run_free', lambda n: moves_cases(n, 15603, 'free'),
                                                 'tpov_00c9:0902', 800),
                                                ('--guards', 'run_guards', lambda n: moves_cases(n, 15604, 'guards'),
                                                 'tpov_00c9:060e', 600),
                                                ('--flee', 'run_flee', lambda n: moves_cases(n, 15605, 'flee'),
                                                 'tpov_00c9:0d3b', 600),
                                                ('--swallow', 'run_swallow', swallow_cases, 'tpov_00a4:1c26', 600),
                                                ('--dispel-pass', 'run_dispel', dispel_pass_cases, 'tpov_0113:3337', 600),
                                                ('--attack', 'run_attack', attack_cases, 'tpov_00c9:16c7', 1000),
                                                ('--pick', 'run_pick', pick_cases, 'tpov_00c9:1fa1', 1200),
                                                ('--target', 'run_target', target_cases, 'tpov_00c9:2e7c', 1000),
                                                ('--aim', 'run_aim', aim_cases, 'tpov_00c9:37db', 1000),
                                                ('--acquire', 'run_acquire', acquire_cases, 'tpov_00c9:3bf1', 1000),
                                                ('--postpone', 'run_postpone', postpone_cases, 'tpov_00c9:2558', 1000),
                                                ('--terrain', 'run_terrain', terrain_cases, 'tpov_0145:0c52', 1000),
                                                ('--aistep', 'run_aistep', aistep_cases, 'tpov_0090:08ce', 1000)):
        if flag in sys.argv[2:]:
            rest = [a for a in sys.argv[2:] if a != flag]
            o = {'--step': StepOracle, '--dispel': DispelOracle, '--free': MovesOracle, '--guards': MovesOracle,
                 '--flee': FleeOracle, '--swallow': SwallowOracle,
                 '--dispel-pass': DispelPassOracle, '--attack': AttackOracle,
                 '--pick': PickOracle, '--target': TargetOracle, '--aim': AimOracle, '--acquire': AcquireOracle,
                 '--postpone': PostponeOracle, '--terrain': TerrainOracle, '--aistep': AiStepOracle}.get(flag, TurnOracle)(gamedir)
            res = [getattr(o, runner)(c) for c in gen(int(rest[0]) if rest else default)]
            json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routine': routine, 'cases': res},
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
