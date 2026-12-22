#!/usr/bin/env python3
"""CoK v1.2's area handlers and the routines around them under emulation, for CokEffectsAreaProgramTests (s227 lane E;
docs/re/cok-effects.md section 2):

    python3 -P -E cok_effects_area_oracle.py [GAMEDIR] OUT.json

The arenas of cok_effects_d7_oracle.py, most of them crowded; every record has a combat record (+0x183, random). The
map reads tpov_0116:0bcb / 0bf3 / 0c1b / 0493, the area search tpov_0111:08d8 and the distance tpov_00e6:2888 run for
real. Trapped and logged in order: the line tpov_00e6:1883, the message :228c, the dice tpov_00db:1261 and :1216
(answered), the save :113a (answered), the damage :1db7 (a scripted one takes a creature out of play, +0x189 = 0), the
status :00eb (status and in play 0), the add :1285, the removal :01e9, the death throes :2375. Kinds:
- 15cd (id 48), 18b9 (id 60), 1c54 (id 66), 1f97 (id 68, the count DS:6B95 from the case), 34f9 (id 107, both ways),
  0208 (id 7, with and without a readied weapon; the Strength and Dexterity routines run for real), 176b (id 54): the
  handler (cell, node, removed).
- 1330(cell, chance), 00ba(cell, id, param, minutes) with the lock DS:6B38, 2888(a, b).
- 39bb(x, y, damage, save type, last slot, var rebound) with the area word 0x1CC ($4BE6).
- 320f (and 26a5, id 74, which calls it through the table DS:6EDE): the removal 01e9 runs for real (its handler call
  :01a8 and recount :1743 trapped), as do the casting level tpov_00e6:29fe and the cloud roll :3151; one to three
  clouds (DS:7111), their cells terrain 0x1E; the redraw tpov_0116:096b is logged.
Nothing from the game is stored but the texts the handlers print.
"""
import base64
import json
import os
import random
import struct
import sys
import zlib

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_effects_d7_oracle import UBA, UDB, UE6, U116, AIMX, AIMY, ARENA_PTR, ELEMENT, TCOUNT, pstr, retf_bytes  # noqa: E402
from cok_effects_d8_oracle import EFFECTS, SPELL, U65, Oracle as D8  # noqa: E402

LOCK, DAMAGE, ROLL, HITS, SAVEROLL, SAVED_GAME = 0x6B38, 0x6B30, 0x6B3B, 0x6B3C, 0x6B2E, 0x5885
QCOUNT, QUEUE, CLOUDS, AREA, DISPEL = 0x6B95, 0x6B41, 0x7111, 0x4B28, 0x6EDE
CELL_X, CELL_Y, CLOUD_CELLS = 0x1ED6, 0x1EDF, 0x2091


class Crowd(random.Random):
    """The arena's random numbers, with the spread of the creatures (D7's choice of 3, 5, 8) mostly 1 or 2."""
    def choice(self, seq):
        return super().choice([1, 1, 1, 2, 5]) if seq == [3, 5, 8] else super().choice(seq)


class Oracle(D8):
    def __init__(self, game):
        super().__init__(game)
        for off, name in {UDB + 0x1216: 'roll', UDB + 0x1DB7: 'damage', UDB + 0x00EB: 'status', UDB + 0x1285: 'adds',
                          UDB + 0x2375: 'throes', UE6 + 0x228C: 'message', U116 + 0x096B: 'redraw'}.items():
            self.e.trap_ovr(off, self.make9(name, retf_bytes(self.ovr, off)))
        self.real_remove = self.e.unit_linear(UDB + 0x01E9)[0]
        self.log_remove = self.make('remove', retf_bytes(self.ovr, UDB + 0x01E9))
        self.log_hit = self.e.unit_linear(UBA + 0x39BB)[0]
        self.e.traps[self.log_hit] = None
        stub = next(p for p, (fo, _) in self.e.stubs.items() if fo == UBA)
        assert self.e.rb(stub * 16 + 0x101, 4) == b'\xcd\x3f\x0f\x32'  # GAME.OVR 0x33728: DS:6EDE := 00ba:0101 = :320f
        self.dispel = (stub, 0x101)

    def make9(self, name, nbytes):
        def trap(e):
            w = [e.arg(k) for k in range(0, nbytes, 2)]
            ret = 0
            if name == 'roll':
                ret = self.answers.pop(0) if self.answers else self.rng.randint(1, w[0] & 0xFF or 1)
                self.calls.append(['roll', w[1] & 0xFF, w[0] & 0xFF, ret])
            elif name == 'damage':
                self.calls.append(['damage', self.who(w[4], w[3]), w[2] & 0xFF, w[1] & 0xFF, w[0] & 0xFF])
                if self.kills:
                    k = self.kills.pop(0)
                    if k is not None:
                        e.wb(self.rec(k) + 0x189, b'\0')
            elif name == 'status':
                self.calls.append(['status', self.who(w[4], w[3]), w[2] & 0xFF, pstr(e, w[1], w[0])])
                e.wb(w[4] * 16 + w[3] + 0x188, bytes([w[2] & 0xFF, 0]))
            elif name == 'adds':
                self.calls.append(['adds', self.who(w[5], w[4]), w[3] & 0xFF, w[2], w[1] & 0xFF, w[0] & 0xFF])
            elif name == 'message':
                self.calls.append(['message', self.who(w[4], w[3])])
            elif name == 'redraw':
                self.calls.append(['redraw', w[0] & 0xFF, w[1] & 0xFF])
            else:
                self.calls.append([name])
            e.pop_ret(nbytes, ret)
        return trap

    def trial(self, rng, kind):
        e = self.e
        self.rng = rng
        self.calls, self.answers, self.kills = [], [], []
        self.e.traps[self.real_remove] = None if kind in ('320f', '26a5') else self.log_remove
        t = self.lay(rng)
        t['kind'] = kind
        n = len(t['places'])
        self.combat = []
        for k in range(n):
            p = e.alloc(0x20)
            b = bytearray(rng.randrange(256) for _ in range(0x16))
            e.wb(p[0] * 16 + p[1], bytes(b))
            self.put_ptr(self.rec(k) + 0x183, p)
            self.combat.append((p, b))
        self.saves = [rng.randrange(2) for _ in range(12)]
        c = t['carrier'] = rng.randrange(n)
        cell, _ = e.alloc(4)
        self.put_ptr(cell * 16, self.ptrs[c])
        node, _ = e.alloc(16)
        for off in (DAMAGE, ROLL, HITS, SAVEROLL):
            e.set_dsb(off, rng.randrange(256))
        getattr(self, 'k_' + kind)(rng, t, n, c, cell, node)
        return t

    def handler(self, off, cell, node=0, removed=0):
        self.e.call(U65 + off, [cell, 0, node, 0, removed], limit=50_000_000)

    def k_15cd(self, rng, t, n, c, cell, node):
        self.kills = t['kills'] = [rng.randrange(n) if rng.random() < 0.2 else None for _ in range(12)]
        self.kills = self.kills[:]
        out = [k for k in range(n) if rng.random() < 0.15]
        for k in out:
            self.e.wb(self.rec(k) + 0x189, b'\0')
        t['downed'] = out
        t['removed'] = int(rng.random() < 0.8)
        self.handler(int(t['kind'], 16), cell, node, t['removed'])
        p, before = self.combat[c]
        now = self.e.rb(p[0] * 16 + p[1], 0x16)
        t['out'] = dict(calls=self.calls, listed=self.e.dsb(0x6A32), combat=[[i, now[i]] for i in range(0x16) if now[i] != before[i]])

    k_18b9 = k_1c54 = k_15cd

    def k_1f97(self, rng, t, n, c, cell, node):
        e = self.e
        t['count'] = rng.choice([0, 1, 5, 18, 19, 20])
        t['inplay'] = int(rng.random() < 0.2)
        e.wb(self.rec(c) + 0x189, bytes([t['inplay']]))
        e.set_dsb(QCOUNT, t['count'])
        e.wb(e.ds(QUEUE + 4), bytes(80))
        self.handler(0x1F97, cell, node)
        slots = [self.who(*self.get_ptr(e.ds(QUEUE + 4 + 4 * k))) for k in range(20)]
        t['out'] = dict(calls=self.calls, count=e.dsb(QCOUNT), slots=[[k, s] for k, s in enumerate(slots) if s >= 0],
                        status=e.rb(self.rec(c) + 0x188, 1)[0])

    def k_34f9(self, rng, t, n, c, cell, node):
        e = self.e
        t['removed'] = int(rng.random() < 0.3)
        t['npc'] = rng.choice([0xB3, 0xB2, 0, rng.randrange(256)])
        t['param'] = rng.randrange(256)
        e.wb(self.rec(c) + 0xE7, bytes([t['npc']]))
        e.wb(node * 16, bytes([107, 0, 0, t['param'], 1, 0, 0, 0, 0]))
        self.handler(0x34F9, cell, node, t['removed'])
        p, _ = self.combat[c]
        t['out'] = dict(calls=self.calls, npc=e.rb(self.rec(c) + 0xE7, 1)[0], side=e.rb(self.rec(c) + 0x18A, 1)[0],
                        auto=e.rb(self.rec(c) + 0x18B, 1)[0], other=self.who(*self.get_ptr(p[0] * 16 + p[1] + 10)),
                        listed=e.dsb(0x6A32))

    def weapon(self, rng, t, k, chance):
        item = None
        if rng.random() < chance:
            item = bytes(rng.randrange(256) for _ in range(0x3F))
            p = self.e.alloc(0x40)
            self.e.wb(p[0] * 16 + p[1], item)
            self.put_ptr(self.rec(k) + 0x147, p)
        t['weapon'] = item.hex() if item else None

    def k_0208(self, rng, t, n, c, cell, node):
        e = self.e
        self.weapon(rng, t, c, 0.8)
        o = t['other'] = rng.choice([k for k in range(n) if k != c])
        p, _ = self.combat[c]
        self.put_ptr(p[0] * 16 + p[1] + 10, self.ptrs[o])
        stats = bytes(rng.randrange(1, 26) for _ in range(0x0C)) + bytes(rng.choice([0, 1, 50, 75, 90, 99, 100]) for _ in range(2))
        e.wb(self.rec(c) + 0x10, stats)
        e.wb(self.rec(c) + 0x59, bytes([rng.randrange(20, 60)]))
        e.wb(self.rec(c) + 0x114, bytes([rng.choice([0, 1, 1, 1])]))
        t['rec'] = e.rb(self.rec(c), 0x199).hex()
        self.handler(0x0208, cell, node)
        t['out'] = dict(calls=self.calls, damage=e.dsb(DAMAGE), thac0=e.rb(self.rec(c) + 0x18C, 1)[0])

    def k_176b(self, rng, t, n, c, cell, node):
        e = self.e
        t['flags'], t['game_saved'] = rng.randrange(256), rng.randrange(2)
        t['before'] = [e.dsb(DAMAGE), e.dsb(SAVEROLL)]
        e.set_dsb(ELEMENT, t['flags'])
        e.set_dsb(SAVED_GAME, t['game_saved'])
        self.handler(0x176B, cell, node)
        t['out'] = dict(damage=e.dsb(DAMAGE), roll=e.dsb(SAVEROLL))

    def k_1330(self, rng, t, n, c, cell, node):
        e = self.e
        self.weapon(rng, t, 0, 0.8)
        t['chance'] = rng.choice([0x32, 0x3C, 100])
        t['hits'] = e.dsb(HITS)
        t['before'] = [e.dsb(DAMAGE), e.dsb(ROLL)]
        e.call(U65 + 0x1330, [cell, 0, t['chance']], limit=50_000_000)
        t['out'] = dict(calls=self.calls, damage=e.dsb(DAMAGE), roll=e.dsb(ROLL), hits=e.dsb(HITS))

    def k_00ba(self, rng, t, n, c, cell, node):
        t['lock'] = rng.choice([0, 0, 1])
        t['args'] = [rng.randrange(1, 121), rng.randrange(256), rng.randrange(1000)]
        self.e.set_dsb(LOCK, t['lock'])
        ax, _ = self.e.call(U65 + 0x00BA, [cell, 0] + t['args'])
        self.e.set_dsb(LOCK, 0)
        t['out'] = dict(calls=self.calls, ret=ax & 0xFF)

    def k_2888(self, rng, t, n, c, cell, node):
        o = t['other'] = rng.randrange(n)
        ax, _ = self.e.call(UE6 + 0x2888, [*self.ptrs[c], *self.ptrs[o]], limit=50_000_000)
        t['out'] = dict(distance=ax & 0xFF)

    def area(self):
        p = self.e.alloc(0x400)
        self.e.set_dsptr(AREA, p)
        return p[0] * 16 + p[1]

    def k_39bb(self, rng, t, n, c, cell, node):
        e = self.e
        t['cell4BE6'] = rng.choice([0, 1, 1])
        e.wb(self.area() + 0x1CC, struct.pack('<H', t['cell4BE6']))
        x, y = t['places'][c][:2]
        if rng.random() < 0.5:
            x, y = x + rng.randint(-2, 2), y + rng.randint(-2, 2)
        t['x'], t['y'] = x, y
        terrain = rng.choice([None, 0, 1, 5, 10, 26, 40])
        if terrain is not None and 0 <= x < 50 and 0 <= y < 25:
            cells = bytearray.fromhex(t['cells'])
            cells[y * 50 + x] = terrain
            t['cells'] = cells.hex()
            p = self.get_ptr(e.ds(ARENA_PTR))
            e.wb(p[0] * 16 + p[1] + 7, bytes(cells))
        t['rebound'] = rng.choice([0, 0, 1])
        t['last'] = rng.choice([0, 0, rng.randint(1, n)])
        t['type'], t['damage'] = rng.randrange(5), rng.randrange(1, 100)
        e.wb(node * 16, bytes([t['rebound']]))
        e.call(UBA + 0x39BB, [x & 0xFF, y & 0xFF, t['damage'], t['type'], t['last'], node, 0], limit=50_000_000)
        t['out'] = dict(calls=self.calls, rebound=e.rb(node * 16, 1)[0])

    def chain(self, k, effects):
        nodes = [self.e.alloc(16) for _ in effects]
        for j, eff in enumerate(effects):
            nxt = nodes[j + 1] if j + 1 < len(effects) else None
            self.e.wb(nodes[j][0] * 16, bytes([eff[0], 0, 0, eff[1], eff[2]]) + (struct.pack('<HH', nxt[1], nxt[0]) if nxt else bytes(4)))
        self.put_ptr(self.rec(k) + EFFECTS, nodes[0] if effects else None)
        return nodes

    def k_320f(self, rng, t, n, c, cell, node):
        e = self.e
        t['spell'] = rng.choice([0, 0x29, 0x29, rng.randrange(1, 0x60)])
        e.set_dsb(SPELL, t['spell'])
        ax, ay = t['aim']
        e.set_dsb(AIMX, ax)
        e.set_dsb(AIMY, ay)
        # the clouds: a 2 x 2 block each from its square, near the aim, owned by any creature
        cells = bytearray.fromhex(t['cells'])
        offs = [(e.rb(e.ds(CELL_X + d))[0], e.rb(e.ds(CELL_Y + d))[0]) for d in e.rb(e.ds(CLOUD_CELLS + 1), 4)]
        offs = [((a ^ 0x80) - 0x80, (b ^ 0x80) - 0x80) for a, b in offs]
        clouds, ptrs = [], []
        for k in range(rng.choice([0, 1, 1, 2, 3])):
            x, y = max(0, min(48, ax + rng.randint(-2, 1))), max(0, min(23, ay + rng.randint(-2, 1)))
            clouds.append([rng.randrange(n), x, y, k + 1 if rng.random() < 0.8 else rng.randrange(16), int(rng.random() < 0.15)])
            for dx, dy in offs:
                if rng.random() < 0.9:
                    cells[(y + dy) * 50 + x + dx] = 0x1E
            ptrs.append(e.alloc(0x20))
        t['cells'], t['clouds'] = cells.hex(), clouds
        p = self.get_ptr(e.ds(ARENA_PTR))
        e.wb(p[0] * 16 + p[1] + 7, bytes(cells))
        for (who, x, y, number, tried), p, nxt in zip(clouds, ptrs, ptrs[1:] + [None]):
            b = bytearray(0x20)
            b[0:4] = struct.pack('<HH', self.ptrs[who][1], self.ptrs[who][0])
            b[4:8] = struct.pack('<HH', nxt[1], nxt[0]) if nxt else bytes(4)
            b[0x1A], b[0x1B], b[0x1C], b[0x1D] = x, y, number, tried
            e.wb(p[0] * 16 + p[1], bytes(b))
        self.put_ptr(e.ds(CLOUDS), ptrs[0] if ptrs else None)
        # levels, race and drain level (tpov_00f7:0efb), effects
        t['levels'], t['effects'] = [], []
        self.nodes = []
        for k in range(n):
            lv = [rng.choice([0, 0, rng.randrange(1, 15)]) for _ in range(8)] + [rng.choice([0, 0, rng.randrange(1, 10)]) for _ in range(8)]
            race, drain = rng.choice([1, 6, 6]), rng.randrange(8)
            e.wb(self.rec(k) + 0xF9, bytes(lv))
            e.wb(self.rec(k) + 0x5A, bytes([race]))
            e.wb(self.rec(k) + 0xD7, bytes([drain]))
            t['levels'].append([bytes(lv).hex(), race, drain])
            eff = [[rng.choice([0x05, 0x10, 0x21, 0x28, 0x92, 0x4E]), rng.choice([0xFF, rng.randrange(256), rng.randrange(16)]), rng.randrange(2)]
                   for _ in range(rng.randint(0, 3))]
            eff += [[0x28, number << 4 | rng.randrange(16), 1] for who, _, _, number, _ in clouds if who == k and rng.random() < 0.9]
            rng.shuffle(eff)
            t['effects'].append(eff)
            self.nodes += self.chain(k, eff)
        listed = [rng.randrange(n) for _ in range(rng.randint(0, 3))]
        t['listed'] = listed
        e.set_dsb(TCOUNT, len(listed))
        for k, i in enumerate(listed):
            self.put_ptr(e.ds(TCOUNT + 1 + 4 * k), self.ptrs[i])
        e.set_dsptr(DISPEL, self.dispel)
        if t['kind'] == '26a5':
            self.answers = [rng.choice([1, 1, rng.randint(1, 20)])]
            self.handler(0x26A5, cell, node)
        else:
            e.call(UBA + 0x320F, [], limit=50_000_000)
        left = []
        for k in range(n):
            p = self.get_ptr(self.rec(k) + EFFECTS)
            while p != (0, 0) and len(left) < 100:
                left.append(self.node_of(*p))
                p = self.get_ptr(p[0] * 16 + p[1] + 5)
        t['out'] = dict(calls=self.calls, left=left, tried=[e.rb(p[0] * 16 + p[1] + 0x1D, 1)[0] for p in ptrs])

    k_26a5 = k_320f


COUNTS = {'15cd': 120, '18b9': 120, '1c54': 120, '1f97': 80, '34f9': 160, '0208': 250, '176b': 60, '1330': 160,
          '00ba': 40, '2888': 250, '39bb': 250, '320f': 250, '26a5': 80}


def main():
    args = sys.argv[1:]
    out = args.pop()
    o = Oracle(args[0] if args else None)
    trials = []
    for i, (kind, count) in enumerate(COUNTS.items()):
        rng = Crowd(2270 + i)
        ts = [o.trial(rng, kind) for _ in range(count)]
        for t in ts:  # the arena's 1250 cells and the records, packed
            t['z'] = base64.b64encode(zlib.compress(bytes.fromhex(t.pop('cells') + ''.join(t.pop('recs'))), 9)).decode()
        trials += ts
        print(kind, len(ts), 'trials,', sum(bool(t['out'].get('calls')) for t in ts), 'with calls')
    with open(out, 'w') as f:
        json.dump(dict(source='cok_effects_area_oracle.py', trials=trials), f, separators=(',', ':'))


if __name__ == '__main__':
    main()
