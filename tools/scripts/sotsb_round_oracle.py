#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the round start tpov_00c9:0000 (OVR 0x14EEA) run under unicorn on made-up records.

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    sotsb_round_oracle.py GAMEDIR [N] > round.json
    sotsb_round_oracle.py GAMEDIR --movement [N] > round-movement.json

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
NULLED = [(0xFB, 4), (0x161, 4), (0x165, 52), (0x19D, 4)]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class RoundOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(start, ovr)
        e.trap_ovr(TRIGGER, Emu.ret(6))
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

    def run(self, case):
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
        e.call(ROUND_START, [rec[0], rec[1]])
        out = dict(case)
        out['combat_after'] = e.rb(cr[0] * 16, 22).hex()
        after = e.rb(rec[0] * 16, REC)
        out['record_changed'] = {'%X' % i: after[i] for i in range(REC) if after[i] != data[i]}
        out['ds87d6'] = e.dsb(0x87D6)
        out['ds87d7'] = e.dsb(0x87D7)
        out['seed_after'] = e.dsw(0x599C) | e.dsw(0x599E) << 16
        return out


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


def main():
    gamedir = sys.argv[1]
    movement = '--movement' in sys.argv[2:]
    rest = [a for a in sys.argv[2:] if a != '--movement']
    n = int(rest[0]) if rest else 400
    o = RoundOracle(gamedir)
    res = [o.run(c) for c in (movement_cases(n) if movement else cases(n))]
    json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routine': 'tpov_00c9:0000', 'cases': res},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
