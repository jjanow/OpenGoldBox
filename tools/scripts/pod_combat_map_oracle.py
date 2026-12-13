#!/usr/bin/env python3
"""Pools of Darkness v1.10: the combat map's unit tpov_0130 run by the program itself (por_emu.py, unicorn) on made-up
arenas and slots, for GoldBox.Core's PodCombatMapProgramTests (docs/re/pod-combat-ai.md section 10).

Usage (run with ``python3 -P -E``; unicorn comes from the user site; inputs are untrusted data):
    pod_combat_map_oracle.py GAMEDIR KIND OUT.json [N]

The arena is a made-up block behind the far pointer DS:A6E0 (line mode +6, squares +7 + 50y + x): a ground terrain
and a few squares of other terrains. The terrain table DS:3EBA (4 bytes per terrain: cost, sight height, blocking
height, tile) gets made-up rows 1..15 per case (the arena uses only rows 0..15; row 0 stays the program's
01 00 FF 00: its bytes are also the cone's dy table DS:3EB5 + 5..8). Slots DS:9EF1 + 4k (x, y, -, size; count
DS:9EF4), the icon cell table DS:3FC6 as the program has it (written once to the output, 'icon_cells').
Kinds:
- cone: tpov_0130:0549(x, y, tx, ty, dir): is (tx, ty) in the cone of dir seen from (x, y) (0 off the map).
- sight: tpov_0130:03ec(x, y, var tx, var ty, var range): the sight walk; the answer and the three vars after.
- search: tpov_0130:08d7(x, y, range, filter, size), the area search with its sort tpov_0130:002e: the list DS:A6E2 +
  3i (slot, distance, direction), count DS:A6E4.
- dirs: tpov_0130:01a0 / :0247, a line walked to its end: each step's answer and its cell, distance and direction
  (+0x17, DS:3DAE).
- view: tpov_0135:08bf(x, y, margin), the view scroll: the origin (arena +2 / +3) after and the answer; the tile drawing
  tpov_0135:010a and the screen offsets :006a trapped (logged).
- inview: tpov_0135:0805(creature, all), an icon in the view: the slot found by :0d1a, its size DS:9EF4 + 4k, its cells
  :0000 at the screen offsets DS:A014 / A05C + slot.
Out: the case and the program's answer. Nothing from the game is stored but the icon cell table.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

T0130 = 0x3D945
CONE, SIGHT, SEARCH, LINE_START, LINE_STEP = (T0130 + o for o in (0x0549, 0x03EC, 0x08D7, 0x01A0, 0x0247))
ARENA, TERRAIN, ICON_CELLS = 0xA6E0, 0x3EBA, 0x3FC6
SLOTS, SLOT_COUNT, LIST, LIST_COUNT = 0x9EF1, 0x9EF4, 0xA6E2, 0xA6E4
W, H = 50, 25


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            data = f.read()
        self.e = Emu(exe, data)
        if self.e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % self.e.dseg)

    def world(self, case):
        e = self.e
        e.reset_heap()
        a = case['arena']
        arena = e.alloc(7 + W * H)
        cells = bytearray([a['ground']]) * (W * H)
        for x, y, t in a['squares']:
            cells[y * W + x] = t
        e.wb(arena[0] * 16 + 6, bytes([a['mode']]) + bytes(cells))
        e.set_dsptr(ARENA, arena)
        e.wb(e.ds(TERRAIN), bytes.fromhex(a['terrain']))
        for k, (x, y, size) in enumerate(case.get('slots', [])):
            e.wb(e.ds(SLOTS + 4 * (k + 1)), [x & 0xFF, y & 0xFF, 0, size])
        e.set_dsb(SLOT_COUNT, len(case.get('slots', [])))

    def run_cone(self, case):
        self.world(case)
        x, y, tx, ty, d = case['args']
        ax, _ = self.e.call(CONE, [x & 0xFF, y & 0xFF, tx & 0xFF, ty & 0xFF, d])
        return dict(case, result=ax & 0xFF)

    def run_sight(self, case):
        self.world(case)
        e = self.e
        v = e.alloc(16)
        x, y, tx, ty, rng = case['args']
        e.wb(v[0] * 16, bytes([tx & 0xFF, ty & 0xFF]) + struct.pack('<H', rng))
        ax, _ = e.call(SIGHT, [x & 0xFF, y & 0xFF, v[0], 0, v[0], 1, v[0], 2])
        b = e.rb(v[0] * 16, 4)
        return dict(case, result=ax & 0xFF, tx=b[0], ty=b[1], range=struct.unpack('<H', b[2:4])[0])

    def run_search(self, case):
        self.world(case)
        e = self.e
        e.wb(e.ds(LIST + 3), b'\x55' * (3 * 40))  # entries 1..: DS:A6E2..A6E3 is the arena pointer's segment
        x, y, rng, flt, size = case['args']
        e.call(SEARCH, [x & 0xFF, y & 0xFF, rng, flt, size])
        n = e.dsb(LIST_COUNT)
        lst = [list(e.rb(e.ds(LIST + 3 * i), 3)) for i in range(1, n + 1)]
        return dict(case, count=n, list=lst)

    def run_dirs(self, case):
        e = self.e
        e.reset_heap()
        rec = e.alloc(0x20)
        e.wb(rec[0] * 16, struct.pack('<4h', *case['args']))
        e.call(LINE_START, [rec[0], 0])
        steps = []
        for _ in range(80):
            ax, _ = e.call(LINE_STEP, [rec[0], 0])
            b = e.rb(rec[0] * 16, 0x18)
            cx, cy = struct.unpack('<2h', b[0x0E:0x12])
            steps.append([ax & 0xFF, cx, cy, b[0x16], b[0x17]])
            if ax & 0xFF == 0:
                break
        return dict(case, steps=steps)


T0135 = 0x3E4F5
SCROLL, TILE, OFFSETS, ICON_IN_VIEW = T0135 + 0x08BF, T0135 + 0x010A, T0135 + 0x006A, T0135 + 0x0805
SLOT_PTRS, SCREEN_X, SCREEN_Y = 0xA583, 0xA014, 0xA05C


def run_view(o, case):
    e = o.e
    e.reset_heap()
    log = []
    arena = e.alloc(0x10)
    e.wb(arena[0] * 16 + 2, [case['origin'][0] & 0xFF, case['origin'][1] & 0xFF])
    e.set_dsptr(ARENA, arena)
    e.trap_ovr(TILE, lambda m: (log.append(['tile'] + [m.arg(k) & 0xFF for k in (0, 2, 4, 6)]), m.pop_ret(8)))
    e.trap_ovr(OFFSETS, lambda m: (log.append(['offsets']), m.pop_ret(0)))
    x, y, margin = case['args']
    ax, _ = e.call(SCROLL, [x & 0xFF, y & 0xFF, margin])
    b = e.rb(arena[0] * 16 + 2, 2)
    return dict(case, result=ax & 0xFF, origin_after=[b[0], b[1]], log=log)


def run_inview(o, case):
    e = o.e
    e.reset_heap()
    recs = []
    for k, (size, sx, sy) in enumerate(case['slots']):
        p = e.alloc(16)
        recs.append(p)
        e.wb(e.ds(SLOT_PTRS + 4 * (k + 1)), struct.pack('<HH', p[1], p[0]))
        e.wb(e.ds(SLOTS + 4 * (k + 1)), [0, 0, 0, size])
        e.set_dsb(SCREEN_X + k + 1, sx & 0xFF)
        e.set_dsb(SCREEN_Y + k + 1, sy & 0xFF)
    e.set_dsb(SLOT_COUNT, len(case['slots']))
    c = recs[case['who']]
    ax, _ = e.call(ICON_IN_VIEW, [c[0], c[1], case['all']])
    return dict(case, result=ax & 0xFF)


def view_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        o = [r.randrange(-3, 46), r.randrange(-3, 22)]
        k = r.choice([1, 3, 6, 30])
        out.append({'origin': o, 'args': [o[0] + 3 + r.randrange(-k, k + 1), o[1] + 3 + r.randrange(-k, k + 1),
                                          r.choice([0, 1, 2, 3, 0xFF])]})
    return out


def inview_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        k = r.randrange(1, 6)
        out.append({'slots': [[r.choice([0, 1, 2, 3, 4, 5, 5]), r.randrange(-3, 9), r.randrange(-3, 9)] for _ in range(k)],
                    'who': r.randrange(k), 'all': r.choice([0, 1])})
    return out


def arena(r):
    terrain = bytearray(b'\x01\x00\xff\x00') + bytearray(60)  # row 0 kept: DS:3EBA..3EBD are also DS:3EB5's dy 5..8
    for t in range(1, 16):
        terrain[4 * t:4 * t + 4] = bytes([r.randrange(1, 4), r.randrange(1, 4), r.choice([0, 0, 1, 1, 2, 3, 4]), r.randrange(0, 40)])
    sq = []
    for _ in range(r.choice([0, 3, 10, 30, 80])):
        sq.append([r.randrange(W), r.randrange(H), r.randrange(16)])
    return {'mode': r.choice([0, 0, 0, 1]), 'ground': r.randrange(1, 16), 'squares': sq, 'terrain': terrain.hex()}


def near(r, x, y, k):
    return x + r.randrange(-k, k + 1), y + r.randrange(-k, k + 1)


def cone_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        x, y = r.randrange(-2, 52), r.randrange(-2, 27)
        tx, ty = near(r, x, y, r.choice([1, 2, 4, 10]))
        out.append({'arena': arena(r), 'args': [x, y, tx, ty, r.choice(list(range(9)) + [0xFF])]})
    return out


def sight_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        x, y = r.randrange(W), r.randrange(H)
        tx, ty = near(r, x, y, r.choice([1, 3, 8, 20]))
        tx, ty = min(max(tx, 0), W - 1), min(max(ty, 0), H - 1)
        rng = r.choice([0, 1, 2, 3, 5, 8, 12, 0xFF, 0x7FFF, 0x8000, 0xFFFF])
        out.append({'arena': arena(r), 'args': [x, y, tx, ty, rng]})
    return out


def search_cases(n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        x, y = r.randrange(-1, W), r.randrange(-1, H)
        k = r.randrange(0, 12)
        slots = []
        for _ in range(k):
            sx, sy = near(r, x, y, r.choice([2, 5, 12, 30]))
            slots.append([min(max(sx, -1), W), min(max(sy, -1), H), r.choice([0, 1, 1, 1, 2, 3, 4, 5])])
        rng = r.choice([1, 2, 3, 4, 6, 10, 0xFF])
        flt = r.choice([0xFF, 0xFF, 0xFF] + list(range(8)))
        out.append({'arena': arena(r), 'slots': slots, 'args': [x, y, rng, flt, r.choice([1, 1, 2, 3, 4, 5])]})
    return out


def dirs_cases(n, seed):
    r = random.Random(seed)
    return [{'args': [r.randrange(-5, 55), r.randrange(-5, 30), r.randrange(-5, 55), r.randrange(-5, 30)]}
            for _ in range(n)]


def main():
    gamedir, kind, path = sys.argv[1], sys.argv[2], sys.argv[3]
    n = int(sys.argv[4]) if len(sys.argv) > 4 else 600
    o = Oracle(gamedir)
    if kind == 'view':
        res = [run_view(o, c) for c in view_cases(n, 17615)]
    elif kind == 'inview':
        res = [run_inview(o, c) for c in inview_cases(n, 17616)]
    if kind in ('view', 'inview'):
        with open(path, 'w') as f:
            json.dump({'kind': kind, 'icon_cells': o.e.rb(o.e.ds(ICON_CELLS), 72).hex(), 'cases': res}, f)
        print('%s: %d cases' % (kind, len(res)))
        return
    run, cases = {'cone': (o.run_cone, cone_cases(n, 17611)), 'sight': (o.run_sight, sight_cases(n, 17612)),
                  'search': (o.run_search, search_cases(n, 17613)), 'dirs': (o.run_dirs, dirs_cases(n, 17614))}[kind]
    res = [run(c) for c in cases]
    with open(path, 'w') as f:
        json.dump({'kind': kind, 'icon_cells': o.e.rb(o.e.ds(ICON_CELLS), 72).hex(), 'cases': res}, f)
    print('%s: %d cases' % (kind, len(res)))


if __name__ == '__main__':
    main()
