#!/usr/bin/env python3
"""Pools of Darkness v1.10: the combat view and square routines of unit tpov_0135 run by the program itself (por_emu.py,
unicorn) on made-up fights, for GoldBox.Core's PodCombatViewProgramTests (docs/re/pod-combat-ai.md section 22).

Usage (run with ``python3 -P -E``; unicorn comes from the user site; inputs are untrusted data):
    pod_combat_view_oracle.py GAMEDIR KIND OUT.json [N]

Every case starts from the program's own data segment. The world: the arena behind DS:A6E0 (view origin +2 / +3,
cursor flag +4, cursor size +5, line mode +6, squares +7 + 50y + x), slots DS:9EF1 + 4k (x, y, -, size; count DS:9EF4)
with their creatures DS:A583 + 4k (510-byte records: icon +0x19C, size +0x131, status +0x1ED, in play +0x1EE, the
combat record +0x1E7 with PoD's raw bytes), the bodies DS:A6A0 + 7k (creature, x, y, ground; count DS:A6DF), the cloud
list DS:AE5D (0x1E-byte nodes: next +4, ground +7 + i, used +0x10 + i, square +0x1A / +0x1B), the game mode DS:880C and
the drawing flag DS:AEF0. The slot map DS:A0A5 and the screen offsets DS:A014 / DS:A05C are built by the program's own
tpov_0135:04f4 before the call. The picture pointers (the tiles DS:9DC0, the table DS:9DC4 + 8i, the downed frames
DS:9E74 + 4j) are made-up far pointers whose offset is their DS offset, so a drawing call logs which one it got.
Trapped and logged (Ghidra's parameter order, the first parameter first): the drawing root 0000:23f4 / 0000:24f0
(mode, index, row · 3, column · 3 and the picture's DS offset), the creature icon tpov_013e:04b3 (icon, mode, facing,
screen y, screen x), the screen flush root 0000:2d2d, the delay root 0000:76ac, the sound root 0000:5a00 / 0000:550a.
Kinds (each answer and the world after: arena squares changed, slot sizes / squares, screen offsets, bodies, combat
bytes, the log):
- dir: tpov_0135:1602(y, x, ty, tx) on squares, and tpov_0135:17f9(a, b) on two slots.
- ground: tpov_0135:14a9(y, x).
- tile: tpov_0135:010a(y, x, row, column).  square: :0429(y, x).  cursor: :02ac(y, x).
- redraw: :067c(slot, row, column).  step: :0a4d(direction, margin, y, x).  turn: :0baf(all, mode, facing, creature).
- panel: :141f(cursor, margin, creature).  down: :0f14(creature).  place: :122b(lay, y, x, creature).
Out: the case and the program's answers. Nothing from the game is stored but the terrain table, the icon cells and the
cloud cell directions.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

T0135 = 0x3E4F5
DIR, DIR2, GROUND, TILE, SQUARE, CURSOR, REDRAW, STEP, TURN, PANEL, DOWN, PLACE, SLOTMAP = (
    T0135 + o for o in (0x1602, 0x17F9, 0x14A9, 0x010A, 0x0429, 0x02AC, 0x067C, 0x0A4D, 0x0BAF, 0x141F, 0x0F14,
                        0x122B, 0x04F4))
ICON = 0x4021A                  # tpov_013e:04b3
REC, COMBAT, ICON_F, SIZE_F, STATUS_F, IN_PLAY_F = 0x1FE, 0x1E7, 0x19C, 0x131, 0x1ED, 0x1EE
ARENA, TERRAIN, ICON_CELLS, CLOUD_DIRS = 0xA6E0, 0x3EBA, 0x3FC6, 0x53E5
SLOTS, SLOT_COUNT, SLOT_PTRS, SCREEN_X, SCREEN_Y, SLOT_MAP = 0x9EF1, 0x9EF4, 0xA583, 0xA014, 0xA05C, 0xA0A5
BODIES, BODY_COUNT, CLOUDS, MODE, DRAW = 0xA6A0, 0xA6DF, 0xAE5D, 0x880C, 0xAEF0
PICTURES = [0x9DC0] + [0x9DC4 + 8 * i for i in range(0x60)] + [0x9E74, 0x9E78]
W, H = 50, 25
COMBAT_BYTES = 0x16


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else b'\0\0\0\0'


def s16(v):
    return v - 0x10000 if v & 0x8000 else v


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            data = f.read()
        self.e = e = Emu(exe, data)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        self.ds0 = e.rb(e.ds(0), 0x10000)
        self.log = []
        e.trap_start(0, 0x23F4, lambda m: self._blit(m, 'blit'))
        e.trap_start(0, 0x24F0, lambda m: self._blit(m, 'blit2'))
        e.trap_start(0, 0x2D2D, lambda m: (self.log.append(['flush']), m.pop_ret(0)))
        e.trap_start(0, 0x76AC, lambda m: (self.log.append(['delay', s16(m.arg(0))]), m.pop_ret(2)))
        e.trap_start(0, 0x5A00, lambda m: (self.log.append(['sound', m.arg(0)]), m.pop_ret(2)))
        e.trap_start(0, 0x550A, lambda m: (self.log.append(['soundEnd']), m.pop_ret(0)))
        e.trap_ovr(ICON, lambda m: (self.log.append(['icon'] + [m.arg(k) & 0xFF for k in (0, 2, 4, 6, 8)]),
                                    m.pop_ret(10)))

    def _blit(self, m, name):
        # Ghidra (dest, dest seg, picture far, mode, index, row·3, column·3): the first parameter is the last pushed
        pic_off, pic_seg = m.arg(4), m.arg(6)
        self.log.append([name, pic_off if pic_seg == 0xF000 else -1, m.arg(8) & 0xFF, m.arg(10) & 0xFF,
                         s16(m.arg(12)), s16(m.arg(14))])
        m.pop_ret(16)

    def build(self, case):
        e = self.e
        e.wb(e.ds(0), self.ds0)
        e.reset_heap()
        self.log = []
        for off in PICTURES:
            e.wb(e.ds(off), struct.pack('<HH', off, 0xF000))
        a = case['arena']
        self.arena = arena = e.alloc(7 + W * H)
        cells = bytearray([a['ground']]) * (W * H)
        for x, y, t in a['squares']:
            cells[y * W + x] = t
        e.wb(arena[0] * 16, bytes([0, 0, a['origin'][0] & 0xFF, a['origin'][1] & 0xFF, a['cursor'][0],
                                   a['cursor'][1], a['mode']]) + bytes(cells))
        e.set_dsptr(ARENA, arena)
        self.recs, self.combats = [], []
        for c in case['creatures']:
            rec, comb = e.alloc(REC), e.alloc(0x20)
            data = bytearray(REC)
            data[ICON_F], data[SIZE_F], data[STATUS_F], data[IN_PLAY_F] = c['icon'], c['size'], c['status'], c['inPlay']
            data[COMBAT:COMBAT + 4] = ptrb(comb)
            e.wb(rec[0] * 16, data)
            e.wb(comb[0] * 16, bytes(c['combat']))
            self.recs.append(rec)
            self.combats.append(comb)
        slots = case['slots']
        for k, (who, x, y, size) in enumerate(slots):
            e.wb(e.ds(SLOTS + 4 * (k + 1)), [x & 0xFF, y & 0xFF, 0, size])
            e.wb(e.ds(SLOT_PTRS + 4 * (k + 1)), ptrb(self.recs[who] if who >= 0 else None))
        e.set_dsb(SLOT_COUNT, len(slots))
        e.wb(e.ds(SLOTS), [0, 0, 0])            # slot 0's square (a creature with no slot reads it)
        e.wb(e.ds(SCREEN_X), bytes(0x48))       # the screen offsets: a slot with no size keeps its old ones
        e.wb(e.ds(SCREEN_Y), bytes(0x48))
        for k, (who, x, y, t) in enumerate(case['bodies']):
            e.wb(e.ds(BODIES + 7 * (k + 1)), ptrb(self.recs[who] if who >= 0 else None) + bytes([x & 0xFF, y & 0xFF, t]))
        e.set_dsb(BODY_COUNT, case['bodyCount'])
        head = None
        for cl in reversed(case['clouds']):
            node = e.alloc(0x1E)
            d = bytearray(0x1E)
            d[4:8] = ptrb(head)
            for i in range(9):
                d[8 + i] = cl['under'][i]
                d[0x11 + i] = cl['used'][i]
            d[0x1A], d[0x1B] = cl['x'] & 0xFF, cl['y'] & 0xFF
            e.wb(node[0] * 16, d)
            head = node
        e.wb(e.ds(CLOUDS), ptrb(head))
        e.set_dsb(MODE, case['mode'])
        e.set_dsb(DRAW, case['draw'])
        e.call(SLOTMAP, [])
        self.before = e.rb(arena[0] * 16, 7 + W * H)

    def world(self):
        e = self.e
        after = e.rb(self.arena[0] * 16, 7 + W * H)
        n = e.dsb(SLOT_COUNT)
        out = {
            'header': list(after[:7]),
            'changed': [[i % W, i // W, after[7 + i]] for i in range(W * H) if after[7 + i] != self.before[7 + i]],
            'slots': [list(e.rb(e.ds(SLOTS + 4 * k), 4)) for k in range(1, len(self.case['slots']) + 1)],
            'slotCount': n,
            'screen': [[e.dsb(SCREEN_X + k), e.dsb(SCREEN_Y + k)] for k in range(1, len(self.case['slots']) + 1)],
            'bodyCount': e.dsb(BODY_COUNT),
            'combat': [list(e.rb(c[0] * 16, COMBAT_BYTES)) for c in self.combats],
            'log': self.log,
        }
        bodies = []
        for k in range(1, max(e.dsb(BODY_COUNT), len(self.case['bodies'])) + 1):
            if k > 8:
                break
            raw = e.rb(e.ds(BODIES + 7 * k), 7)
            off, seg = struct.unpack('<HH', raw[:4])
            who = next((i for i, r in enumerate(self.recs) if r == (seg, off)), -1 if (seg, off) == (0, 0) else -2)
            bodies.append([who, raw[4], raw[5], raw[6]])
        out['bodies'] = bodies
        return out

    def ptr(self, who):
        r = self.recs[who]
        return [r[0], r[1]]

    def run(self, kind, case):
        self.case = case
        self.build(case)
        a = case.get('args')
        e = self.e
        if kind == 'dir':
            ax, _ = e.call(DIR, [v & 0xFFFF for v in reversed(a)])
            ax2, _ = e.call(DIR2, self.ptr(case['who'][1]) + self.ptr(case['who'][0]))
            return dict(case, result=ax & 0xFF, result2=ax2 & 0xFF)
        if kind == 'ground':
            ax, _ = e.call(GROUND, [a[1] & 0xFF, a[0] & 0xFF])
            return dict(case, result=ax & 0xFF)
        if kind in ('tile', 'redraw', 'step'):
            e.call({'tile': TILE, 'redraw': REDRAW, 'step': STEP}[kind], [v & 0xFF for v in reversed(a)])
        elif kind in ('square', 'cursor'):
            e.call(SQUARE if kind == 'square' else CURSOR, [a[1] & 0xFF, a[0] & 0xFF])
        elif kind == 'turn':
            e.call(TURN, self.ptr(case['who']) + [a[2], a[1], a[0]])
        elif kind == 'panel':
            e.call(PANEL, self.ptr(case['who']) + [a[1], a[0]])
        elif kind == 'down':
            e.call(DOWN, self.ptr(case['who']))
        elif kind == 'place':
            ax, _ = e.call(PLACE, self.ptr(case['who']) + [a[2], a[1], a[0]])
            return dict(case, result=ax & 0xFF, world=self.world())
        return dict(case, world=self.world())


def creature(r):
    combat = [r.randrange(256) if r.random() < 0.3 else 0 for _ in range(COMBAT_BYTES)]
    combat[8] = r.randrange(8) if r.random() < 0.9 else r.randrange(256)
    combat[0x12] = r.choice([0, 0, 1, r.randrange(256)])
    return {'icon': r.randrange(256), 'size': r.choice([1, 1, 2, 3, 4, 5, 0x81, 0x85]),  # icon sizes 1..5 (past 5 the table is read past its end)
            'status': r.choice([0, 0, 0, 7, 8, r.randrange(256)]), 'inPlay': r.choice([1, 1, 0]), 'combat': combat}


def world(r, near=None):
    # the view stays on the map (the scroll keeps it there; squares off the arena read past it, machine residue)
    o = [r.randrange(0, 44), r.randrange(0, 19)]
    ground = r.choice([0x15, 0x16, 0x17, r.randrange(1, 0x46)])
    pool = [0, 0x1B, 0x1C, 0x1D, 0x1E, 0x1F, 0x1F, 0x45]  # the terrain table's 70 entries + [r.randrange(1, 0x46) for _ in range(6)]
    cx, cy = o[0] + 3, o[1] + 3
    sq = []
    for _ in range(r.choice([5, 20, 60])):
        x = min(W - 1, max(0, cx + r.randrange(-6, 7))) if r.random() < 0.8 else r.randrange(W)
        y = min(H - 1, max(0, cy + r.randrange(-6, 7))) if r.random() < 0.8 else r.randrange(H)
        sq.append([x, y, r.choice(pool)])
    nc = r.randrange(1, 9)
    crs = [creature(r) for _ in range(nc)]
    slots = []
    for i in range(nc):
        if r.random() < 0.9:
            # icons stay inside the map: the slot map tpov_0135:04f4 keeps no bounds and would write over the slot
            # pointers DS:A583 past its end (machine residue, never reached in play)
            x = min(W - 3, max(0, cx + r.randrange(-5, 6) if r.random() < 0.8 else r.randrange(W)))
            y = min(H - 2, max(0, cy + r.randrange(-5, 6) if r.random() < 0.8 else r.randrange(H)))
            slots.append([i, x, y, r.choice([0, 1, 1, 1, 2, 3, 4, 5])])
    if not slots:
        slots.append([0, cx, cy, 1])
    bodies = []
    # at most 7: a ninth body entry would be written over the count DS:A6DF and the arena pointer DS:A6E0 (an overrun,
    # rule (b); here the list grows)
    for _ in range(r.choice([0, 0, 1, 3, 7])):
        who = r.randrange(-1, nc)
        if r.random() < 0.6 and sq:
            x, y, _t = r.choice(sq)
        else:
            x, y = cx + r.randrange(-4, 5), cy + r.randrange(-4, 5)
        # an emptied entry (root 0000:6b6e) is all zero: no creature, square (0, 0), ground 0
        bodies.append([who, x, y, r.choice([0x15, 0x17, 0x1F, 0x1E, r.randrange(256)])] if who >= 0 else [-1, 0, 0, 0])
    body_count = len(bodies)  # entries past the count are the program's zeros
    clouds = []
    for _ in range(r.choice([0, 0, 1, 2])):
        clouds.append({'x': cx + r.randrange(-4, 5), 'y': cy + r.randrange(-4, 5),
                       'used': [r.choice([0, 1, 1]) for _ in range(9)], 'under': [r.randrange(256) for _ in range(9)]})
    return {'arena': {'origin': o, 'cursor': [r.choice([0, 0, 1]), r.choice([1, 1, 2, 3, 4, 5])],
                      'mode': r.choice([0, 0, 1]), 'ground': ground, 'squares': sq},
            'creatures': crs, 'slots': slots, 'bodies': bodies, 'bodyCount': body_count, 'clouds': clouds,
            'mode': r.choice([5, 5, 5, 0]), 'draw': r.choice([1, 1, 0])}


def square_near(r, w):
    o = w['arena']['origin']
    if r.random() < 0.5 and w['arena']['squares']:
        x, y, _ = r.choice(w['arena']['squares'])
        return x, y
    return min(W - 1, max(0, o[0] + 3 + r.randrange(-6, 7))), min(H - 1, max(0, o[1] + 3 + r.randrange(-6, 7)))


def cases(kind, n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        w = world(r)
        slot_who = [s[0] for s in w['slots']]
        if kind == 'dir':
            if r.random() < 0.8:
                x, y = r.randrange(-3, 53), r.randrange(-3, 28)
                tx, ty = x + r.randrange(-7, 8), y + r.randrange(-7, 8)
            else:
                x, y, tx, ty = (r.randrange(-128, 128) for _ in range(4))
            w['args'] = [ty, tx, y, x]
            w['who'] = [r.choice(slot_who), r.choice(slot_who)]
        elif kind in ('ground', 'square', 'cursor'):
            x, y = square_near(r, w)
            if kind == 'ground' and w['clouds'] and r.random() < 0.5:
                cl = r.choice(w['clouds'])
                x, y = cl['x'] + r.randrange(-1, 2), cl['y'] + r.randrange(-1, 2)
            if kind == 'ground' and w['bodies'] and r.random() < 0.3:
                _, x, y, _ = r.choice(w['bodies'])
            w['args'] = [y, x]
        elif kind == 'tile':
            x, y = square_near(r, w)
            w['args'] = [y, x, r.randrange(-1, 8), r.randrange(-1, 8)]
        elif kind == 'redraw':
            w['args'] = [r.choice([0, 0] + list(range(1, len(w['slots']) + 1))), r.randrange(-1, 8), r.randrange(-1, 8)]
        elif kind == 'step':
            x, y = square_near(r, w)
            w['args'] = [r.choice([0, 1, 2, 3, 4, 5, 6, 7, 8, 8, 8]), r.choice([0, 1, 2, 3, 0xFF]), y, x]
        elif kind == 'turn':
            w['who'] = r.choice(slot_who)
            w['args'] = [r.choice([0, 0, 1]), r.choice([0, 0, 1, 2]), r.randrange(8)]
        elif kind == 'panel':
            w['who'] = r.choice(slot_who)
            w['args'] = [r.choice([0, 1]), r.choice([0, 1, 3, 0xFF])]
        elif kind == 'down':
            w['who'] = r.choice(slot_who) if r.random() < 0.95 else r.randrange(len(w['creatures']))
            if w['bodies'] and r.random() < 0.15:
                b = r.choice(w['bodies'])
                b[0] = w['who']
        elif kind == 'place':
            w['who'] = r.choice(slot_who) if r.random() < 0.9 else r.randrange(len(w['creatures']))
            x, y = square_near(r, w)
            if w['bodies'] and r.random() < 0.4:
                b = r.choice(w['bodies'])
                if r.random() < 0.5:
                    b[0] = w['who']
            w['args'] = [r.choice([0, 1, 1]), y & 0xFF, x & 0xFF]
        out.append(w)
    return out


def main():
    gamedir, kind, path = sys.argv[1], sys.argv[2], sys.argv[3]
    n = int(sys.argv[4]) if len(sys.argv) > 4 else 400
    o = Oracle(gamedir)
    seed = 0x135000 + sum(map(ord, kind))
    res = [o.run(kind, c) for c in cases(kind, n, seed)]
    e = o.e
    with open(path, 'w') as f:
        json.dump({'kind': kind, 'terrain': o.ds0[TERRAIN:TERRAIN + 70 * 4].hex(),
                   'icon_cells': o.ds0[ICON_CELLS:ICON_CELLS + 72].hex(),
                   'cloud_dirs': o.ds0[CLOUD_DIRS + 1:CLOUD_DIRS + 10].hex(),
                   'dir_dx': o.ds0[0x3EAC:0x3EAC + 9].hex(), 'dir_dy': o.ds0[0x3EB5:0x3EB5 + 9].hex(),
                   'cases': res}, f)
    print('%s: %d cases' % (kind, len(res)))


if __name__ == '__main__':
    main()
