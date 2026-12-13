#!/usr/bin/env python3
"""Pools of Darkness v1.10: combat rows of unit tpov_00ec run by the program itself (por_emu.py, unicorn) on made-up
records, for GoldBox.Core's PodCombatRowsProgramTests (docs/re/pod-combat-ai.md section 23).

Usage (run with ``python3 -P -E``; unicorn comes from the user site; inputs are untrusted data):
    pod_combat_rows_oracle.py GAMEDIR KIND OUT.json [N]

Every case starts from the program's own data segment. Records are 510 bytes (the case's fields, every other byte 0)
with a combat record (+0x1E7, PoD's raw 0x16 bytes), an item list (+0x1A7: 0x3D-byte items, next +0x2A, type +0x2E,
readied +0x34) and an effect list (+0x143: 9-byte entries, id +0, next +5). Kinds:
- dist: tpov_00ec:2c22(a, b), the distance: the area search tpov_0130:08d7 as it is on a made-up arena (line mode
  forced to 1), slots DS:9EF1 + 4k with their creatures DS:A583 + 4k; the list DS:A6E2 + 3i made up before (the program
  puts the entries back, not the count DS:A6E4). Out: the answer, the count and the 72 entries after.
- dir: tpov_00ec:36c5(a, b), the direction between two creatures' slot squares.
- weapon: tpov_00ec:0ebf(c) (the stat recalculation, run as it is: it fills the readied pointers +0x1AB + 4k from the
  item list), then :3280(c), :32c3(c) and :330e(c, var item). The base item table DS:94D6 + 16·type (slot +0, range
  +12, flags +14) gets made-up rows for the types used. Out: each readied slot's item (index in the list, -1 nil) and
  the three answers (the ammunition's index).
- helpless: tpov_00ec:0e7a(c) on an effect list (ids DS:400E..4011 written out: 'helpless_ids').
- ends: tpov_00ec:2cf6(c): the combat bytes after and the answer.
- damage: tpov_00ec:2851(damage, c): HP +0x1FC, status +0x1ED, in play +0x1EE, side +0x1EF, the combat bytes, the team
  counts DS:A7CE / A7CF, the game mode DS:880C.
- teams: tpov_00ec:2a17 on the creature list DS:9CF2 (next +0x1E3): DS:A7CE / A7CF after; tpov_00ec:29f3 of each.
Out: the case and the program's answers; nothing from the game is stored but 'helpless_ids'.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

T00EC = 0x33E9E
DIST, DIR, RECALC, RANGED, THROWN, AMMO, HELPLESS, ENDS, DAMAGE, TEAMS, SIDE = (
    T00EC + o for o in (0x2C22, 0x36C5, 0x0EBF, 0x3280, 0x32C3, 0x330E, 0x0E7A, 0x2CF6, 0x2851, 0x2A17, 0x29F3))
SLOTMAP = 0x3E4F5 + 0x04F4
REC, COMBAT, ITEMS, EFFECTS, NEXT = 0x1FE, 0x1E7, 0x1A7, 0x143, 0x1E3
ARENA, SLOTS, SLOT_COUNT, SLOT_PTRS, LIST, LIST_COUNT = 0xA6E0, 0x9EF1, 0x9EF4, 0xA583, 0xA6E2, 0xA6E4
ITEM_TABLE, HEAD, TEAM, MODE, HELPLESS_IDS = 0x94D6, 0x9CF2, 0xA7CE, 0x880C, 0x400E
W, H = 50, 25


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else b'\0\0\0\0'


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

    def build(self, case):
        e = self.e
        e.wb(e.ds(0), self.ds0)
        e.reset_heap()
        self.recs, self.combats, self.items = [], [], []
        for c in case['creatures']:
            self.recs.append(e.alloc(REC))
        for i, c in enumerate(case['creatures']):
            data = bytearray(REC)
            for k, v in c.get('fields', {}).items():
                data[int(k, 16)] = v
            comb = e.alloc(0x20)
            e.wb(comb[0] * 16, bytes(c['combat']))
            data[COMBAT:COMBAT + 4] = ptrb(comb)
            items, head = [], None
            for it in reversed(c.get('items', [])):
                p = e.alloc(0x40)
                d = bytearray(0x40)
                d[0x2A:0x2E] = ptrb(head)
                d[0x2E], d[0x34] = it[0], it[1]
                e.wb(p[0] * 16, d)
                head = p
                items.insert(0, p)
            data[ITEMS:ITEMS + 4] = ptrb(head)
            head = None
            for eff in reversed(c.get('effects', [])):
                p = e.alloc(0x10)
                d = bytearray(0x10)
                d[0] = eff
                d[5:9] = ptrb(head)
                e.wb(p[0] * 16, d)
                head = p
            data[EFFECTS:EFFECTS + 4] = ptrb(head)
            nxt = self.recs[i + 1] if i + 1 < len(self.recs) else None
            data[NEXT:NEXT + 4] = ptrb(nxt)
            e.wb(self.recs[i][0] * 16, data)
            self.combats.append(comb)
            self.items.append(items)
        e.wb(e.ds(HEAD), ptrb(self.recs[0] if self.recs else None))
        if 'arena' in case:
            a = case['arena']
            arena = e.alloc(7 + W * H)
            cells = bytearray([a['ground']]) * (W * H)
            for x, y, t in a['squares']:
                cells[y * W + x] = t
            e.wb(arena[0] * 16 + 2, bytes([a['origin'][0], a['origin'][1], 0, 1, a['mode']]) + bytes(cells))
            e.set_dsptr(ARENA, arena)
            e.wb(e.ds(SLOTS), [0, 0, 0])
            for k, (who, x, y, size) in enumerate(case['slots']):
                e.wb(e.ds(SLOTS + 4 * (k + 1)), [x & 0xFF, y & 0xFF, 0, size])
                e.wb(e.ds(SLOT_PTRS + 4 * (k + 1)), ptrb(self.recs[who]))
            e.set_dsb(SLOT_COUNT, len(case['slots']))
            e.call(SLOTMAP, [])
        if 'list' in case:
            e.wb(e.ds(LIST + 3), bytes(b for ent in case['list'] for b in ent))
            e.set_dsb(LIST_COUNT, case['listCount'])
        for t, row in case.get('itemTable', {}).items():
            e.wb(e.ds(ITEM_TABLE + 16 * int(t)), bytes(row))
        if 'teams' in case:
            e.wb(e.ds(TEAM), bytes(case['teams']))
        if 'mode' in case:
            e.set_dsb(MODE, case['mode'])

    def ptr(self, who):
        r = self.recs[who]
        return [r[0], r[1]]

    def item_index(self, who, off, seg):
        if (seg, off) == (0, 0):
            return -1
        return next((i for i, p in enumerate(self.items[who]) if p == (seg, off)), -2)

    def run(self, kind, case):
        e = self.e
        self.build(case)
        if kind == 'dist':
            ax, _ = e.call(DIST, self.ptr(case['who'][1]) + self.ptr(case['who'][0]))
            return dict(case, result=ax & 0xFF, count=e.dsb(LIST_COUNT),
                        after=[list(e.rb(e.ds(LIST + 3 * i), 3)) for i in range(1, 73)])
        if kind == 'dir':
            ax, _ = e.call(DIR, self.ptr(case['who'][1]) + self.ptr(case['who'][0]))
            return dict(case, result=ax & 0xFF)
        if kind == 'weapon':
            e.call(RECALC, self.ptr(0))
            r = self.recs[0][0] * 16
            slots = []
            for k in range(13):
                off, seg = struct.unpack('<HH', e.rb(r + 0x1AB + 4 * k, 4))
                slots.append(self.item_index(0, off, seg))
            ranged, _ = e.call(RANGED, self.ptr(0))
            thrown, _ = e.call(THROWN, self.ptr(0))
            out = e.alloc(4)
            ammo, _ = e.call(AMMO, self.ptr(0) + [out[0], out[1]])
            off, seg = struct.unpack('<HH', e.rb(out[0] * 16, 4))
            return dict(case, slots=slots, ranged=ranged & 0xFF, thrown=thrown & 0xFF, ammo=ammo & 0xFF,
                        ammoItem=self.item_index(0, off, seg))
        if kind == 'helpless':
            ax, _ = e.call(HELPLESS, self.ptr(0))
            return dict(case, result=ax & 0xFF)
        if kind == 'ends':
            ax, _ = e.call(ENDS, self.ptr(0))
            return dict(case, result=ax & 0xFF, combat=list(e.rb(self.combats[0][0] * 16, 0x16)))
        if kind == 'damage':
            e.call(DAMAGE, self.ptr(0) + [case['damage']])
            r = self.recs[0][0] * 16
            return dict(case, hp=e.rb(r + 0x1FC)[0], status=e.rb(r + 0x1ED)[0], inPlay=e.rb(r + 0x1EE)[0],
                        teamsAfter=list(e.rb(e.ds(TEAM), 2)), combat=list(e.rb(self.combats[0][0] * 16, 0x16)))
        if kind == 'teams':
            e.call(TEAMS, [])
            sides = [e.call(SIDE, self.ptr(i))[0] & 0xFF for i in range(len(self.recs))]
            return dict(case, teamsAfter=list(e.rb(e.ds(TEAM), 2)), sides=sides)
        raise ValueError(kind)


def combat(r):
    return [r.randrange(256) if r.random() < 0.5 else 0 for _ in range(0x16)]


def cases(kind, n, seed):
    r = random.Random(seed)
    out = []
    for _ in range(n):
        if kind in ('dist', 'dir'):
            o = [r.randrange(0, 44), r.randrange(0, 19)]
            nc = r.randrange(1, 9)
            crs = [{'combat': combat(r)} for _ in range(nc)]
            slots = []
            for i in range(nc):
                if r.random() < 0.9 or not slots:
                    slots.append([i, r.randrange(0, W - 2), r.randrange(0, H - 1), r.choice([1, 1, 1, 2, 3, 4, 5])])
            sq = [[r.randrange(W), r.randrange(H), r.randrange(1, 0x46)] for _ in range(r.choice([0, 10, 60]))]
            # who[1] (the one searched from) has a slot: with none its size would be the slot count, past the icon
            # cell table's six sizes (read past its end, machine residue); who[0] may have none (the last entry stands)
            who = [r.choice(slots)[0] if r.random() < 0.9 else r.randrange(nc), r.choice(slots)[0]]
            c = {'creatures': crs, 'slots': slots, 'who': who,
                 'arena': {'origin': o, 'mode': r.choice([0, 0, 1]), 'ground': r.randrange(1, 0x46), 'squares': sq}}
            if kind == 'dir' and r.random() < 0.7:
                # near pairs: the band's edges (dy = 0 with dx 1..2, dy = dx · 0x26A / 0x100) are where the rules differ
                a = next(sl for sl in slots if sl[0] == who[1])
                for sl in slots:
                    if sl[0] == who[0] and sl is not a:
                        sl[1] = min(W - 3, max(0, a[1] + r.randrange(-3, 4)))
                        sl[2] = min(H - 2, max(0, a[2] + r.randrange(-3, 4)))
            if kind == 'dist':
                c['list'] = [[r.randrange(256) for _ in range(3)] for _ in range(72)]
                c['listCount'] = r.randrange(0, 20)
            out.append(c)
        elif kind == 'weapon':
            types = [r.randrange(1, 0x7F) for _ in range(5)] + [0x1E, 0x0C, 0x4A]
            items = [[r.choice(types), r.choice([0, 1, 1])] for _ in range(r.choice([0, 1, 3, 6, 10]))]
            table = {}
            for t in set(it[0] for it in items):
                row = [0] * 16
                row[0] = r.choice([0, 0, 1, 2, 9, 9, r.randrange(256)])
                row[12] = r.choice([0, 1, 2, 3, 6, r.randrange(256)])
                row[14] = r.choice([0, 0x0A, 0x10, 0x14, 0x08, 0x09, 0x88, 0x18, 0x19, r.randrange(256)])
                table[str(t)] = row
            out.append({'creatures': [{'combat': combat(r), 'items': items}], 'itemTable': table})
        elif kind == 'helpless':
            effs = [r.choice([0x33, 0x34, 0x35, 0x1F, 0x1E, 0x36, r.randrange(256)]) for _ in range(r.choice([0, 1, 2, 5]))]
            out.append({'creatures': [{'combat': combat(r), 'effects': effs}]})
        elif kind == 'ends':
            out.append({'creatures': [{'combat': combat(r)}]})
        elif kind == 'damage':
            hp = r.choice([0, 1, 5, 10, 50, r.randrange(256)])
            f = {'1fc': hp, '1ed': r.choice([0, 0, 1, 1, 2, 4, 5, 6, r.randrange(256)]), '1ee': r.choice([1, 1, 0]),
                 '1ef': r.choice([0, 1])}
            dmg = r.choice([0, hp, hp + 1, hp + 9, hp + 10, hp - 1, r.randrange(0, 300)]) & 0xFFFF
            if dmg > 0x7FFF:
                dmg = 0
            out.append({'creatures': [{'combat': combat(r), 'fields': f}], 'damage': dmg,
                        'teams': [r.randrange(0, 10), r.randrange(0, 10)], 'mode': r.choice([5, 5, 0])})
        elif kind == 'teams':
            crs = [{'combat': combat(r), 'fields': {'1ee': r.choice([0, 1, 1]), '1ef': r.choice([0, 1, 1])}}
                   for _ in range(r.randrange(1, 12))]
            out.append({'creatures': crs})
    return out


def main():
    gamedir, kind, path = sys.argv[1], sys.argv[2], sys.argv[3]
    n = int(sys.argv[4]) if len(sys.argv) > 4 else 400
    o = Oracle(gamedir)
    res = [o.run(kind, c) for c in cases(kind, n, 0xEC000 + sum(map(ord, kind)))]
    with open(path, 'w') as f:
        json.dump({'kind': kind, 'icon_cells': o.ds0[0x3FC6:0x3FC6 + 72].hex(),
                   'terrain': o.ds0[0x3EBA:0x3EBA + 70 * 4].hex(),
                   'helpless_ids': list(o.ds0[HELPLESS_IDS:HELPLESS_IDS + 4]), 'cases': res}, f)
    print('%s: %d cases' % (kind, len(res)))


if __name__ == '__main__':
    main()
