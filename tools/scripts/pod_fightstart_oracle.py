#!/usr/bin/env python3
"""Pools of Darkness v1.10: the fight start tpov_0065:1c1e (OVR 0xD304) run whole under unicorn (por_emu.py) on
made-up parties, monsters, 3D maps and outdoor arenas, for GoldBox.Core's PodFightStartProgramTests
(docs/re/pod-combat.md section 2).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    pod_fightstart_oracle.py GAMEDIR [N] > fightstart.json

Each case: a creature list (DS:9CF2, 510-byte records linked at +0x1E3) of party members, party-side NPCs and monsters
with made-up status (+0x1ED), in play (+0x1EE), hostile (+0x1EF), icon size (+0x131), morale (+0x147), hit points
(+0x1FC) and maximum (+0xB2); the global area [DS:87F8] with the party size (byte 0x1F, $0020), the 3D flag (byte 0x21,
$0022: the dungeon arena, else the outdoor one), the river flag (byte 0x32, $0033), the distance (byte 0x36, $0037) and
the ground set (byte 0x39); SETUPMON's sides DS:AEE8; a 16 x 16 map of four planes behind DS:A9EA with the party's
square DS:A9F3 / A9F4 and facing DS:A9F5; the running script DS:C580; RandSeed DS:7DD8. The routine runs whole: the
arena (tpov_0065:0ead: the 3D builder :065f or the outdoor builder :0e34), the records (:0f66), the placement (:184c
with :1687 and :1209), the creature removal tpov_0075:3770, the view origin (tpov_0135:0ca2 / :0cca) and the enemy
hit-point percentage tpov_00a1:2939. Trapped: the screen, text and picture calls (root:36b3, root:3acd, root:3b54,
root:35d4, root:4b44, tpov_0111:096e, tpov_0108:167d, tpov_013e:0182, tpov_013e:0022, tpov_013e:0101,
tpov_00ec:324c), the key check root:6a2e (no key), GetMem root:848f (the emulator's zeroed arena), and logged: the stat
recalculation tpov_00ec:0ebf (creature), the effect trigger tpov_00e2:04dd (creature, trigger, combat +0x10 then) and
the record release tpov_0075:0015 (creature). Out: the arena, its header bytes 2 / 3, the slots (DS:9EF4 + 4k: x, y,
id, size; count DS:9EF4; pointers DS:A583 + 4k), the bodies (DS:A6A0 + 7k; count DS:A6DF), each creature's combat
record (0x16 bytes) and +0x147, the list after, DS:AED9 (the enemy hit-point percentage), RandSeed and the log. Nothing from the game is stored.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_AX, UC_X86_REG_DX  # noqa: E402

REC = 0x1FE
START = 0xD304                  # tpov_0065:1c1e
RECALC, TRIGGER, FREE = 0x34D5D, 0x31CED, 0x140F5   # tpov_00ec:0ebf, tpov_00e2:04dd, tpov_0075:0015
SILENT_OVR = {0x3C282: 0, 0x3AA96: 0, 0x3FEE9: 8, 0x3FD89: 10, 0x370EA: 0, 0x3FE68: 2}
SILENT_ROOT = {0x36B3: 4, 0x3ACD: 8, 0x3B54: 8, 0x35D4: 12, 0x4B44: 12}
KEY = 0x6A2E                    # root: KeyPressed / ReadKey, AL = 0
GETMEM = 0x848F
LIST, CURRENT, GLOBALS = 0x9CF2, 0x9CEE, 0x87F8
MAP_PTR, PX, PY, FACING, SCRIPT, SEED, SIDES = 0xA9EA, 0xA9F3, 0xA9F4, 0xA9F5, 0xC580, 0x7DD8, 0xAEE8
ARENA_PTR, SLOT_COUNT, BODY_COUNT, HP_PERCENT = 0xA6E0, 0x9EF4, 0xA6DF, 0xAED9
NEXT, COMBAT = 0x1E3, 0x1E7
W, H = 50, 25


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def planes(rng):
    walls = rng.choice([0.0, 0.2, 0.5, 0.8])
    p = bytearray(0x400)
    for i in range(0x200):
        hi = rng.randrange(1, 16) if rng.random() < walls else 0
        lo = rng.randrange(1, 16) if rng.random() < walls else 0
        p[i] = hi << 4 | lo
    marks = rng.choice([0.0, 0.5, 1.0])
    for i in range(0x100):
        p[0x200 + i] = (rng.randrange(256) & 0xBF) | (0x40 if rng.random() < marks else 0)
        p[0x300 + i] = rng.choice([0x00, 0x00, 0x55, 0xFF, rng.randrange(256)])
    return bytes(p)


def creature(rng, hostile, party):
    alive = rng.random() < 0.8
    status = rng.choice([0, 0, 0, 1]) if alive else rng.choice([4, 5, 6, 6, 7, 7, 8, 8, 9, 9, 2, 3])
    in_play = 1 if alive else rng.choice([0, 0, 0, 1])
    if rng.random() < 0.05:
        in_play = 1 - in_play
    size = rng.choice([1, 1, 1, 2, 2, 0, rng.randrange(256)])
    npc = rng.choice([0, 0, 0x80, rng.randrange(256), 0x67, 0x66, 0xE6, 0xE7])
    hp_max = rng.randrange(1, 120)
    hp = rng.randrange(0, hp_max + 1) if in_play else rng.choice([0, rng.randrange(256)])
    return {'hostile': hostile, 'status': status, 'inPlay': in_play, 'size': size, 'npc': npc, 'hpMax': hp_max,
            'hp': hp, 'party': party}


def cases(n):
    rng = random.Random(0xF0D57)
    out = []
    for i in range(n):
        party = rng.randint(1, 8)
        allies = rng.choice([0, 0, 0, 1, 2])
        monsters = rng.choice([rng.randint(0, 6), rng.randint(1, 20), rng.randint(20, 0x47 - party - allies)])
        crs = [creature(rng, 0, True) for _ in range(party)]
        crs += [creature(rng, 0, False) for _ in range(allies)]
        crs += [creature(rng, 1, False) for _ in range(monsters)]
        if rng.random() < 0.1:
            k = rng.randrange(len(crs))
            crs[k]['hostile'] = rng.choice([1, 0])
        size_cell = party if rng.random() < 0.85 else rng.randint(0, min(8, len(crs)))
        sides = rng.choice([0, 0, 0, 1, 2, 4, 8, 5, 10, 15, rng.randrange(256)])
        if sides & 0xF == 0:
            sides = 0  # high bits only: the placement's side search tpov_0065:19c9 never ends (excluded)
        out.append({
            'creatures': crs, 'partySize': size_cell,
            'dungeon': 1 if i % 2 == 0 else rng.choice([0, 0, 0, 2]),
            'river': rng.choice([0, 0, 1, rng.randrange(256)]),
            'distance': rng.choice([0, 0, 1, 2, 2, 3, rng.randint(0, 6)]),
            'ground': rng.choice([0, 1, 2, 3, rng.randrange(256)]),
            'sides': sides,
            'facing': rng.choice([0, 2, 4, 6]),
            'x': rng.choice([0, 15, rng.randrange(16), rng.randrange(16)]),
            'y': rng.choice([0, 15, rng.randrange(16), rng.randrange(16)]),
            'script': rng.choice([0x50, 0, rng.randrange(1, 100), rng.randrange(1, 100)]),
            'planes': planes(rng).hex(),
            'seed': rng.randrange(2 ** 32),
        })
    return out


class FightStartOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise RuntimeError('not PoD v1.10 (data segment %#x)' % e.dseg)
        for off, n in SILENT_OVR.items():
            e.trap_ovr(off, Emu.ret(n))
        for off, n in SILENT_ROOT.items():
            e.trap_start(0, off, Emu.ret(n))
        e.trap_start(0, KEY, Emu.ret(0, 0))
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_ovr(RECALC, self._recalc)
        e.trap_ovr(TRIGGER, self._trigger)
        e.trap_ovr(FREE, self._free)
        # every case starts from the program's own data segment (no slot, body or arena left from the case before)
        self.ds0 = e.rb(e.ds(0), 0x10000)

    def _getmem(self, em):
        p = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, p[0])
        em.pop_ret(2, p[1])

    def _who(self, seg, off):
        return self.index.get((seg, off), -1)

    def _recalc(self, em):
        self.log.append(['recalc', self._who(em.arg(2), em.arg(0))])
        em.pop_ret(4)

    def _trigger(self, em):
        # tpov_0065:1dc7: push the trigger (AL = 8), then SS and the offset of the local holding the creature
        lin = em.arg(2) * 16 + em.arg(0)
        b = em.rb(lin, 4)
        seg, off = b[2] | b[3] << 8, b[0] | b[1] << 8
        rec = em.rb(seg * 16 + off + COMBAT, 4)
        cseg, coff = rec[2] | rec[3] << 8, rec[0] | rec[1] << 8
        self.log.append(['trigger', self._who(seg, off), em.arg(4) & 0xFF, em.rb(cseg * 16 + coff + 0x10)[0]])
        em.pop_ret(6)

    def _free(self, em):
        lin = em.arg(2) * 16 + em.arg(0)
        b = em.rb(lin, 4)
        self.log.append(['free', self._who(b[2] | b[3] << 8, b[0] | b[1] << 8)])
        em.pop_ret(4)

    def run(self, case):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(0), self.ds0)
        self.log = []
        crs = case['creatures']
        recs = [e.alloc(REC) for _ in crs]
        self.index = {r: i for i, r in enumerate(recs)}
        for i, (c, (seg, off)) in enumerate(zip(crs, recs)):
            lin = seg * 16 + off
            buf = bytearray(REC)
            buf[0x1ED], buf[0x1EE], buf[0x1EF] = c['status'], c['inPlay'], c['hostile']
            buf[0x131], buf[0x147], buf[0xB2], buf[0x1FC] = c['size'], c['npc'], c['hpMax'], c['hp']
            nxt = recs[i + 1] if i + 1 < len(recs) else (0, 0)
            buf[NEXT:NEXT + 4] = nxt[1].to_bytes(2, 'little') + nxt[0].to_bytes(2, 'little')
            e.wb(lin, buf)
        e.set_dsptr(LIST, recs[0])
        e.set_dsptr(CURRENT, recs[0])
        glob = e.alloc(0x400)
        g = glob[0] * 16
        e.wb(g + 0x1F, [case['partySize']])
        e.wb(g + 0x21, [case['dungeon']])
        e.wb(g + 0x32, [case['river']])
        e.wb(g + 0x36, [case['distance']])
        e.wb(g + 0x39, [case['ground']])
        e.set_dsptr(GLOBALS, glob)
        mp = e.alloc(0x400)
        e.wb(mp[0] * 16, bytes.fromhex(case['planes']))
        e.set_dsptr(MAP_PTR, mp)
        e.set_dsb(PX, case['x'])
        e.set_dsb(PY, case['y'])
        e.set_dsb(FACING, case['facing'])
        e.set_dsb(SIDES, case['sides'])
        e.set_dsb(SCRIPT, case['script'])
        e.set_dsb(HP_PERCENT, 0)
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        e.call(START)
        out = dict(case)
        arena = e.dsptr(ARENA_PTR)
        alin = arena[0] * 16 + arena[1]
        out['arena'] = e.rb(alin + 7, W * H).hex()
        out['header'] = list(e.rb(alin, 7))
        count = e.dsb(SLOT_COUNT)
        slots = []
        for k in range(1, count + 1):
            x, y, ident, size = e.rb(e.ds(SLOT_COUNT + 4 * k - 3), 4)
            p = e.dsptr(0xA583 + 4 * k)
            slots.append([x, y, ident, size, self.index.get(p, -1)])
        out['slots'] = slots
        out['facingAfter'] = e.dsb(FACING)
        out['bodies'] = [list(e.rb(e.ds(0xA6A0 + 7 * k + 4), 3)) + [self.index.get(e.dsptr(0xA6A0 + 7 * k), -1)]
                         for k in range(1, e.dsb(BODY_COUNT) + 1)]
        after = []
        p = e.dsptr(LIST)
        while p != (0, 0):
            after.append(self.index.get(p, -1))
            lin = p[0] * 16 + p[1]
            o, s = e.rb(lin + NEXT, 2), e.rb(lin + NEXT + 2, 2)
            p = (int.from_bytes(s, 'little'), int.from_bytes(o, 'little'))
            if len(after) > len(crs):
                raise RuntimeError('list loops')
        out['listAfter'] = after
        out['current'] = self.index.get(e.dsptr(CURRENT), -1)
        recout = []
        for (seg, off) in recs:
            lin = seg * 16 + off
            cp = e.rb(lin + COMBAT, 4)
            cseg, coff = cp[2] | cp[3] << 8, cp[0] | cp[1] << 8
            recout.append({'combat': e.rb(cseg * 16 + coff, 0x16).hex() if (cseg, coff) != (0, 0) else None,
                           'npc': e.rb(lin + 0x147)[0], 'inPlay': e.rb(lin + 0x1EE)[0]})
        out['records'] = recout
        out['hpPercent'] = e.dsb(HP_PERCENT)
        out['seedAfter'] = e.dsw(SEED) | e.dsw(SEED + 2) << 16
        out['log'] = self.log
        return out


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 600
    o = FightStartOracle(gamedir)
    res = [o.run(c) for c in cases(n)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': ['tpov_0065:1c1e'], 'cases': res},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
