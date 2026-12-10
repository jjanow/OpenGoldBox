#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the cloud spells Stinking Cloud tpov_0113:29c5 (OVR 0x2F010) and Cloud Kill
tpov_0113:4f39 (OVR 0x31584) run under unicorn (por_emu.py) on made-up combat maps, for GoldBox.Core's
SotsbCloudProgramTests (docs/re/sotsb-party.md §4b "The cloud spells").

Usage (needs unicorn 2.x; inputs are untrusted data):
    sotsb_cloud_oracle.py GAMEDIR [N] > clouds.json

Each case: a 50 x 25 arena behind the far pointer DS:86CE (+7) of one base terrain with up to 24 cells around the aimed
square of other terrains (0, the clouds 0x1D / 0x1B, the bodies 0x1C / 0x1E, others up to 0x40 as the cost table
reads them), slots 1-12 on the grid DS:8093 with made-up creatures behind the pointers DS:8571 + 4k, 0-5 bodies
(DS:8692 + 7k: x, y, terrain; count DS:86CD), 0-3 clouds already on each list (DS:8D91 stinking, 4 cells; DS:8D95
cloudkill, 9 cells; 0x1E-byte nodes: +0 caster, +4 next, +7 + i kept terrain, +0x10 + i clouded, +0x1A / +0x1B the
square, +0x1C the number), the current character DS:7D38 and the aim DS:8D8B / 8D8C. The routine runs whole; trapped:
the casting level tpov_0151:2e86 (answers the case's level), the effect add tpov_0145:1235 (logged), the message
tpov_0151:173f, the drawing tpov_018b:0959, the pause root:5ff7, tpov_0151:1827, GetMem root:c8f9 (the emulator's
arena) and the terrain check tpov_0145:0c52 (logged: the creature's slot). The map read tpov_018b:0483 and FillChar run
as they are. Out: the arena cells changed, the new node's bytes and the log. Nothing from the game is stored.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC = 0x1B7
SPELLS = {'stinking': 0x2F010, 'kill': 0x31584}
LEVEL, ADD_EFFECT, MESSAGE, DRAW, AFTER, TERRAIN = 0x3AFD7, 0x3701D, 0x39890, 0x42129, 0x39978, 0x36A3A
PAUSE, GETMEM = 0x5FF7, 0xC8F9
ARENA_PTR, GRID, POINTERS, BODIES, BODY_COUNT = 0x86CE, 0x8093, 0x8571, 0x8692, 0x86CD
LIST1, LIST2, CURRENT, AIM_X, AIM_Y, SPELL_ID = 0x8D91, 0x8D95, 0x7D38, 0x8D8B, 0x8D8C, 0x87D8
W, H = 50, 25
CELLS1 = [8, 2, 3, 4]
CELLS2 = [8, 0, 1, 2, 3, 4, 5, 6, 7]
DX = [0, 1, 1, 1, 0, -1, -1, -1, 0]
DY = [-1, -1, 0, 1, 1, 1, 0, -1, 0]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def cases(n):
    rng = random.Random(0xC10D5)
    out = []
    special = [0, 0x1D, 0x1D, 0x1B, 0x1B, 0x1C, 0x1E, 0x1C, 0x1E]
    for i in range(n):
        kind = 'stinking' if i % 2 == 0 else 'kill'
        ax = rng.choice([rng.randint(0, W - 1), rng.choice([0, 1, W - 2, W - 1])])
        ay = rng.choice([rng.randint(0, H - 1), rng.choice([0, 1, H - 2, H - 1])])
        base = rng.randint(1, 0x1A)
        cells = []
        for _ in range(rng.randint(0, 24)):
            x, y = ax + rng.randint(-2, 2), ay + rng.randint(-2, 2)
            if 0 <= x < W and 0 <= y < H:
                t = rng.choice(special + [rng.randint(1, 0x40), rng.randint(1, 0x1C)])
                cells.append([x, y, t])
        slots = []
        for k in range(1, rng.randint(1, 12) + 1):
            x, y = ax + rng.randint(-2, 2), ay + rng.randint(-2, 2)
            if 0 <= x < W and 0 <= y < H:
                slots.append([x, y, k])
        bodies = []
        for _ in range(rng.choice([0, 0, rng.randint(1, 5)])):
            bodies.append([ax + rng.randint(-2, 2), ay + rng.randint(-2, 2), rng.randint(1, 0x1C)])
        nslot = max([s[2] for s in slots], default=0)

        def clouds(ncells):
            res = []
            for _ in range(rng.choice([0, 0, 1, 2, 3])):
                res.append({
                    'caster': rng.choice([0, 0, rng.randint(1, max(1, nslot))]),
                    'x': ax + rng.randint(-2, 2), 'y': ay + rng.randint(-2, 2), 'index': rng.randint(0, 2),
                    'used': [rng.choice([0, 1, 1]) for _ in range(ncells)],
                    'under': [rng.choice([0x1D, 0x1B, rng.randint(1, 0x1C)]) for _ in range(ncells)],
                })
            return res
        out.append({'kind': kind, 'aim': [ax, ay], 'base': base, 'cells': cells, 'slots': slots, 'bodies': bodies,
                    'clouds1': clouds(4), 'clouds2': clouds(9), 'level': rng.randint(1, 20)})
    return out


class CloudOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(start, ovr)
        self.log = []
        e.trap_ovr(LEVEL, lambda em: em.pop_ret(2, self.level))
        e.trap_ovr(ADD_EFFECT, self._effect)
        e.trap_ovr(MESSAGE, Emu.ret(0xC))
        e.trap_ovr(DRAW, Emu.ret(8))
        e.trap_ovr(AFTER, Emu.ret(0))
        e.trap_ovr(TERRAIN, self._terrain)
        e.trap_start(0, PAUSE, Emu.ret(0))
        e.trap_start(0, GETMEM, self._getmem)

    def _getmem(self, em):
        p = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, p[0])
        em.pop_ret(2, p[1])

    def _effect(self, em):
        # (creature far, id, minutes, param, on-remove): the last pushed is arg(0)
        who = (em.arg(10), em.arg(8))
        self.log.append(['effect', self.index.get(who, -1), em.arg(6) & 0xFF, em.arg(4), em.arg(2) & 0xFF,
                         em.arg(0) & 0xFF])
        em.pop_ret(0xC)

    def _terrain(self, em):
        who = (em.arg(4), em.arg(2))
        self.log.append(['terrain', self.index.get(who, -1), em.arg(0) & 0xFF])
        em.pop_ret(6)

    def _node(self, cl, ncells, cells, nxt):
        e = self.e
        seg, off = e.alloc(0x1E)
        buf = bytearray(0x1E)
        caster = self.recs[cl['caster']]
        buf[0:4] = caster[1].to_bytes(2, 'little') + caster[0].to_bytes(2, 'little')
        buf[4:8] = nxt
        for i in range(ncells):
            buf[8 + i] = cl['under'][i]
            buf[0x11 + i] = cl['used'][i]
        buf[0x1A], buf[0x1B], buf[0x1C] = cl['x'] & 0xFF, cl['y'] & 0xFF, cl['index']
        e.wb(seg * 16 + off, buf)
        return off.to_bytes(2, 'little') + seg.to_bytes(2, 'little')

    def run(self, case):
        e = self.e
        e.reset_heap()
        self.log = []
        self.level = case['level']
        arena = e.alloc(0x4E9)
        alin = arena[0] * 16 + arena[1]
        grid = bytearray(W * H)
        terr = bytearray([case['base']] * (W * H))
        for x, y, t in case['cells']:
            terr[y * W + x] = t
        e.wb(alin + 7, bytes(terr))
        e.set_dsptr(ARENA_PTR, arena)
        nslot = max([s[2] for s in case['slots']], default=0)
        # creature 0 is the current character (on no slot); creatures 1..nslot sit in slots 1..nslot
        self.recs = [e.alloc(REC) for _ in range(max(nslot, 1) + 1)]
        self.index = {r: i for i, r in enumerate(self.recs)}
        for k in range(1, 0x41):
            p = self.recs[k] if k <= nslot else (0, 0)
            e.set_dsptr(POINTERS + 4 * k, p)
        for x, y, k in case['slots']:
            grid[y * W + x] = k
        e.wb(e.ds(GRID), bytes(grid))
        e.set_dsb(BODY_COUNT, len(case['bodies']))
        for k, (x, y, t) in enumerate(case['bodies'], 1):
            e.wb(e.ds(BODIES + 7 * k), bytes([x & 0xFF, y & 0xFF, t]))
        for head, key, ncells, cells in ((LIST1, 'clouds1', 4, CELLS1), (LIST2, 'clouds2', 9, CELLS2)):
            nxt = bytes(4)
            for cl in reversed(case[key]):
                nxt = self._node(cl, ncells, cells, nxt)
            e.wb(e.ds(head), nxt)
        e.set_dsptr(CURRENT, self.recs[0])
        e.set_dsb(AIM_X, case['aim'][0])
        e.set_dsb(AIM_Y, case['aim'][1])
        e.set_dsb(SPELL_ID, 34 if case['kind'] == 'stinking' else 91)
        e.call(SPELLS[case['kind']])
        after = e.rb(alin + 7, W * H)
        out = dict(case)
        out['arena_changed'] = [[i % W, i // W, after[i]] for i in range(W * H) if after[i] != terr[i]]
        # the new node: the last of its list
        p = e.dsptr(LIST1 if case['kind'] == 'stinking' else LIST2)
        node = None
        while p != (0, 0):
            node = e.rb(p[0] * 16 + p[1], 0x1E)
            p = (int.from_bytes(node[6:8], 'little'), int.from_bytes(node[4:6], 'little'))
        out['node'] = bytes(node).hex()
        out['log'] = self.log
        return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 800
    o = CloudOracle(gamedir)
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routines': ['tpov_0113:29c5', 'tpov_0113:4f39'],
               'cases': res}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
