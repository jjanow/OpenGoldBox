#!/usr/bin/env python3
"""CoK v1.2's damage core run whole under emulation (cok_oracle.py) on made-up fights, for CokDamageProgramTests (s227
lane P; docs/re/cok-effects.md):

    python3 -P -E cok_damage_oracle.py [GAMEDIR] OUT.json

The arena, records and slots are laid as cok_effects_d7_oracle.py does. The records get random sides, HP, undead bytes,
saves, memorised spells, effect chains and combat records (+0x183); the fight mode DS:4B49 is 5. The program's own dice
run (RandSeed DS:43AE from the case), its own handlers, saves, removals and map: only drawing, sound, waiting, the heap
the recount tpov_00db:1743 and the item recalculation tpov_00e6:0d20 are trapped. Kinds:
- dmg: tpov_00db:1db7(creature, damage, reduction, saved), with a pending effect DS:6B2F, spell :6B33, elements :6B31
  and magic resistance +0x187 (so tpov_00db:04f3 runs in it).
- terr: the terrain tpov_00db:0dc3(creature, moved) on squares of 0x1D, 0x1E and others.
- out: tpov_00db:133c(creature, status, text).
- add: tpov_00db:1285(creature, id, minutes, parameter, on-remove).
- throes: tpov_00db:2375 with 1..4 creatures waiting (status 10, out of play, DS:6B41 / 6B95).
Out: the records' and combat records' bytes after, the effect chains (id, minutes, parameter, flag), the slot sizes,
the bodies DS:69EE, the arena cells changed, the side counts DS:6B2C, DS:6B2F / 6B30 / 6B31 / 6B95 and the seed.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_effects_d7_oracle import ARENA_PTR, SLOTS, U116, UBA, UDB, UE6, retf_bytes  # noqa: E402
from cok_effects_d8_oracle import EFFECTS, Oracle as D8  # noqa: E402

MODE = 0x4B49
BODIES, BODY_COUNT, TEAMS = 0x69EE, 0x6A2D, 0x6B2C
PENDING, DAMAGE, FLAGS, SPELL = 0x6B2F, 0x6B30, 0x6B31, 0x6B33
THROES, THROES_N, THROES_BUSY = 0x6B41, 0x6B95, 0x6B96
CLOUDS, POOLS = 0x7111, 0x7115
CB = 0x16
# ids with handlers that hold no pointer of their own and no equipment (not 0x43, 0x47: they read items and lists)
IDS = [0x44, 0x46, 0x44, 0x46, 0x32, 0x36, 0x0A, 0x14, 0x3D, 0x1C, 0x11, 0x66, 0x3B, 0x0D, 0x20, 0x1E, 0x1F, 0x63,
       0x0E, 0x0C, 0x26, 0x4E, 0x05, 0x10, 0x35, 0x4A, 0x62, 0x49, 0x3F]
PLAIN = [0x44, 0x46, 0x0E, 0x0C, 0x26, 0x4E, 0x05, 0x10, 0x4A]


class Oracle(D8):
    def __init__(self, game):
        super().__init__(game)
        e = self.e
        for off in (UDB + 0x1DB7, UDB + 0x113A, UDB + 0x1261, UDB + 0x1216, UE6 + 0x2964, UDB + 0x20F7, UDB + 0x01A8):
            e.traps[e.unit_linear(off)[0]] = None
        for off, ax in ((U116 + 0x06EF, 1), (U116 + 0x0500, 0), (U116 + 0x06BE, 0), (U116 + 0x12EF, 0),
                        (UE6 + 0x1883, 0), (UE6 + 0x0D20, 0), (UE6 + 0x228C, 0), (UE6 + 0x196A, 0), (UE6 + 0x1827, 0)):
            e.trap_ovr(off, e.ret(retf_bytes(self.ovr, off), ax))
        for seg, off in ((0x7E8, 0x20), (0x521, 0xB4B), (0x27F, 0x12E8), (0x962, 0x29C)):
            e.trap_start(seg, off, e.ret(retf_bytes(e.rb(seg * 16 + off, 0x800), 0), 0))
        e.call(0x144D2)          # tpov_0065:38ea and tpov_00ba:58ed: the handler table DS:6B94, the spell table
        e.call(UBA + 0x58ED)
        self.start = e.rb(e.ds(0), 0x10000)

    def chain(self, k, effects):
        e = self.e
        nodes = [e.alloc(16) for _ in effects]
        for j, (eid, minutes, param, flag) in enumerate(effects):
            e.wb(nodes[j][0] * 16, struct.pack('<BHBB', eid, minutes, param, flag))
            self.put_ptr(nodes[j][0] * 16 + 5, nodes[j + 1] if j + 1 < len(nodes) else None)
        self.put_ptr(self.rec(k) + EFFECTS, nodes[0] if nodes else None)

    def read_chain(self, k):
        e, out = self.e, []
        p = self.get_ptr(self.rec(k) + EFFECTS)
        while p != (0, 0) and len(out) < 30:
            lin = p[0] * 16 + p[1]
            out.append(list(struct.unpack('<BHBB', e.rb(lin, 5))))
            p = self.get_ptr(lin + 5)
        return out

    def trial(self, rng, kind):
        e = self.e
        e.wb(e.ds(0), self.start)
        self.rng, self.calls, self.rolls, self.saves, self.nodes = rng, [], [], [], []
        t = self.lay(rng)
        t['kind'] = kind
        n = len(t['places'])
        recs, combat, chains = [], [], []
        for k in range(n):
            r = bytearray(bytes.fromhex(t['recs'][k]))
            r[0x18A] = rng.randrange(2)
            r[0x62] = rng.randrange(1, 60)
            r[0x197] = rng.randint(1, r[0x62])
            if rng.random() < 0.5:
                r[0x197] = min(r[0x62], rng.randint(1, 6))
            r[0x188] = rng.choice([0] * 6 + [1])
            r[0xDA] = rng.choice([0, 0, 0, 3])
            for i in range(5):
                r[0xD0 + i] = rng.randrange(3, 19)
            r[0x187] = rng.choice([0, 0, 20, 50, 100, 0x90])
            r[0xCF] = t['places'][k][2]
            r[0xE7] = rng.choice([0, 0, 0xB3])
            for i in range(4):
                r[0x1E + rng.randrange(58)] = rng.randrange(1, 60)
            if kind == 'dmg' and rng.random() < 0.08:
                r[0x189] = 0
            ids = PLAIN if kind == 'throes' else IDS
            fx = [[rng.choice(ids), rng.choice([0, 1, 10, 300]), rng.choice([0xFF, 1, 3, 12]),
                   1 if kind != 'throes' and rng.random() < 0.05 else 0] for _ in range(rng.choice([0, 0, 1, 1, 2, 4]))]
            for f in fx:
                if f[0] in (0x44, 0x46):
                    f[3] = 0  # their handlers remove the id themselves: with the flag they would call each other for ever
            cb = bytearray(CB)
            cb[1], cb[2], cb[3] = 1, 1, rng.randrange(1, 12)
            cb[4:8] = bytes(rng.randrange(4) for _ in range(4))
            cb[0x13] = rng.randrange(2)
            if rng.random() < 0.3:
                spells = [b for b in r[0x1E:0x58] if b]
                cb[0] = rng.choice(spells)
            recs.append(r)
            combat.append(cb)
            chains.append(fx)
        waiting = []
        if kind == 'throes':
            waiting = rng.sample(range(n), rng.randint(1, min(n, 4)))
            for k in waiting:
                recs[k][0x188], recs[k][0x189], recs[k][0x197] = 10, 0, 0
                chains[k] = [c for c in chains[k] if c[0] != 0x44]
        t['cellsat'] = []
        if kind == 'terr':
            arena = e.dsptr(ARENA_PTR)
            for k, (x, y, _s) in enumerate(t['places']):
                if rng.random() < 0.8:
                    v = rng.choice([0x1D, 0x1D, 0x1E, 0x1E, 0x1C, 0x1F])
                    e.wb(arena[0] * 16 + arena[1] + 7 + 50 * y + x, bytes([v]))
                    t['cellsat'].append([x, y, v])
        for k in range(n):
            keep = e.rb(self.rec(k) + 0x17F, 4)
            r = recs[k]
            r[0x17F:0x183] = keep
            cp = e.alloc(0x20)
            r[0x183:0x187] = struct.pack('<HH', cp[1], cp[0])
            e.wb(cp[0] * 16, bytes(combat[k]))
            e.wb(self.rec(k), bytes(r))
            self.chain(k, chains[k])
        t['recs'] = [[[i, b] for i, b in enumerate(r) if b and not 0x17F <= i < 0x187] for r in recs]
        t['cells'] = [[i, b] for i, b in enumerate(bytes.fromhex(t['cells'])) if b != 23]
        t['combat'] = [bytes(c).hex() for c in combat]
        t['chains'] = chains
        t['waiting'] = waiting
        e.set_dsb(MODE, 5)
        e.set_dsb(BODY_COUNT, 0)
        e.wb(e.ds(BODIES), bytes(7 * 9))
        teams = [rng.randint(5, 20), rng.randint(5, 20)]
        e.set_dsb(TEAMS, teams[0])
        e.set_dsb(TEAMS + 1, teams[1])
        t['teams'] = teams
        cells = dict(pending=rng.choice([0, 0, 1, 0x35, 0x5B, 0x52]), flags=rng.choice([0, 0, 1, 2, 4, 8, 0x10, 9]),
                     spell=rng.choice([0, 0, rng.randrange(1, 60)]))
        t['pre'] = cells
        e.set_dsb(PENDING, cells['pending'])
        e.set_dsb(FLAGS, cells['flags'])
        e.set_dsb(SPELL, cells['spell'])
        e.set_dsb(DAMAGE, 0x55)
        e.wb(e.ds(CLOUDS), bytes(4))
        e.wb(e.ds(POOLS), bytes(8))
        e.wb(e.ds(THROES + 4), bytes(0x50))
        for j, k in enumerate(waiting, 1):
            self.put_ptr(e.ds(THROES + 4 * j), self.ptrs[k])
        e.set_dsb(THROES_N, len(waiting))
        e.set_dsb(THROES_BUSY, 0)
        t['seed'] = rng.randrange(1 << 32)
        e.set_randseed(t['seed'])
        k = rng.randrange(n)
        seg, off = self.ptrs[k]
        t['who'] = k
        before = e.rb(e.dsptr(ARENA_PTR)[0] * 16 + 7, 1250)
        sizes0 = [e.dsb(SLOTS + 4 * (j + 1) + 3) for j in range(n)]
        assert sizes0 == [p[2] for p in t['places']], (sizes0, t['places'])
        if kind == 'dmg':
            hp = recs[k][0x197]
            a = [rng.choice([0, 1, hp, hp + rng.randint(1, 9), hp + 10, rng.randrange(1, 60)]) & 0xFF,
                 rng.randrange(3), rng.randrange(2)]
            t['args'] = a
            e.call(UDB + 0x1DB7, [seg, off] + a)
        elif kind == 'terr':
            t['args'] = [rng.choice([0, 1, 1])]
            e.call(UDB + 0x0DC3, [seg, off] + t['args'])
        elif kind == 'out':
            t['args'] = [rng.choice([3, 3, 4, 6, 8])]
            text = e.alloc(16)
            e.wb(text[0] * 16, b'\x04gone')
            e.call(UDB + 0x133C, [seg, off] + t['args'] + [text[0], text[1]])
        elif kind == 'add':
            t['args'] = [rng.choice(IDS), rng.choice([0, 7, 300, 0xFFFF]), rng.randrange(256), rng.randrange(2)]
            e.call(UDB + 0x1285, [seg, off] + t['args'])
        else:
            t['args'] = []
            e.call(UDB + 0x2375, [])
        arena = e.rb(e.dsptr(ARENA_PTR)[0] * 16 + 7, 1250)
        bodies = []
        for j in range(1, e.dsb(BODY_COUNT) + 1):
            p = self.get_ptr(e.ds(BODIES + 7 * j))
            bodies.append([self.who(*p)] + list(e.rb(e.ds(BODIES + 7 * j + 4), 3)))
        recs2 = []
        for j in range(n):
            b = bytearray(e.rb(self.rec(j), 0x199))
            b[EFFECTS:EFFECTS + 4] = bytes(4)
            b[0x17F:0x187] = bytes(8)
            recs2.append(b)
        t['out'] = dict(
            recs=[[[i, b] for i, b in enumerate(r) if b != (0 if 0x17F <= i < 0x187 else recs[j][i])]
                  for j, r in enumerate(recs2)],
            combat=[e.rb(struct.unpack_from('<H', recs[j], 0x185)[0] * 16, CB).hex() for j in range(n)],
            chains=[self.read_chain(j) for j in range(n)],
            sizes=[e.dsb(SLOTS + 4 * (j + 1) + 3) for j in range(n)], bodies=bodies,
            arena=[[i, b] for i, (a, b) in enumerate(zip(before, arena)) if a != b],
            teams=[e.dsb(TEAMS), e.dsb(TEAMS + 1)], pending=e.dsb(PENDING), damage=e.dsb(DAMAGE), flags=e.dsb(FLAGS),
            waiting=e.dsb(THROES_N), seed=e.randseed())
        return t


def main():
    args = sys.argv[1:]
    out = args.pop()
    o = Oracle(args[0] if args else None)
    rng = random.Random(2271)
    trials = []
    for kind, count in (('dmg', 500), ('terr', 300), ('out', 80), ('add', 40), ('throes', 200)):
        ts = [o.trial(rng, kind) for _ in range(count)]
        print(kind, len(ts), 'trials,', sum(1 for t in ts if t['out']['bodies']), 'with a body,',
              sum(1 for t in ts if t['out']['seed'] != t['seed']), 'with dice,',
              sum(1 for t in ts if any(t['out']['recs'])), 'with a record changed')
        trials += ts
    with open(out, 'w') as f:
        json.dump(dict(source='cok_damage_oracle.py', trials=trials), f, separators=(',', ':'))


if __name__ == '__main__':
    main()
