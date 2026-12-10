#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the fight start tpov_0097:1564 (OVR 0x10029) run whole under unicorn (por_emu.py)
on made-up parties, monsters and 3D maps, for GoldBox.Core's SotsbFightStartProgramTests (docs/re/sotsb-party.md §4c).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    sotsb_fightstart_oracle.py GAMEDIR [N] > fightstart.json

Each case: a creature list (DS:7D3C, 439-byte records linked at +0x19D) of party members, party-side NPCs and monsters
with made-up status (+0x1A6), in play (+0x1A7), hostile (+0x1A8), icon size (+0xE7), morale (+0xFF), hit points (+0x1B5)
and maximum (+0x70); the character-view area [DS:67CA] with the distance (+0x582, $7EC1), the morale threshold (+0x58C,
$7EC6) and the party size (+0x67C, $7F3E); the globals [DS:67C6] with the view flag (+0x1CC, $4BE6) = 1; a 16 x 16 map
of four planes behind DS:89CE with the party's square DS:89D7 / 89D8 and facing DS:89D9; the running script DS:A4C2;
RandSeed DS:599C. The routine runs whole: the arena (tpov_0097:094b, 3D builder :0875), the records (:09bf), the
placement (:10dc with :0c60 and tpov_018b:0368), the creature removal tpov_00ef:38a4, the view origin and the enemy
hit-point percentage tpov_00c9:2a58. Trapped: the screen and text calls (root:46cc, root:575d, root:460b, root:735c,
tpov_0178:05ed, tpov_016b:0d08, tpov_0151:3430), the ground tile load tpov_0195:0022, the debug line tpov_019a:0939,
GetMem root:c8f9 (the emulator's zeroed arena), and logged: the stat recalculation tpov_0151:2141 (creature), the
effect trigger tpov_0145:0466 (creature, trigger, combat +0x11 then) and the record release tpov_00ef:0015 (creature).
Out: the arena, its header bytes 2 / 3, the slots (DS:7EDF + 4k: x, y, id, size; count DS:7EE2; DS:8571 + 4k), the
bodies (DS:8692 + 7k; count DS:86CD), each creature's combat record (0x17 bytes) and +0xFF, the list after, DS:7D38,
DS:8E13, RandSeed and the log. Nothing from the game is stored.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC = 0x1B7
START = 0x10029
RECALC, TRIGGER, FREE = 0x3A292, 0x3624E, 0x1D5B1
SILENT_OVR = {0x3F37C: 4, 0x3DEDB: 0, 0x42B94: 10, 0x3B581: 0, 0x43B07: 10}
SILENT_ROOT = {0x46CC: 4, 0x575D: 12, 0x460B: 12, 0x735C: 0}
GETMEM = 0xC8F9
LIST, CURRENT, GLOBALS, CHARVIEW = 0x7D3C, 0x7D38, 0x67C6, 0x67CA
MAP_PTR, PX, PY, FACING, SCRIPT, SEED = 0x89CE, 0x89D7, 0x89D8, 0x89D9, 0xA4C2, 0x599C
ARENA_PTR, SLOTS, POINTERS, BODIES, BODY_COUNT, HP_PERCENT = 0x86CE, 0x7EDF, 0x8571, 0x8692, 0x86CD, 0x8E13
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
    status = rng.choice([0, 0, 0, 1]) if alive else rng.choice([4, 5, 6, 6, 7, 7, 8, 2, 3])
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
    rng = random.Random(0xF1857)
    out = []
    for i in range(n):
        party = rng.randint(1, 8)
        allies = rng.choice([0, 0, 0, 1, 2])
        monsters = rng.choice([rng.randint(0, 6), rng.randint(1, 20), rng.randint(20, 0x47 - party - allies)])
        crs = [creature(rng, 0, True) for _ in range(party)]
        crs += [creature(rng, 0, False) for _ in range(allies)]
        crs += [creature(rng, 1, False) for _ in range(monsters)]
        if rng.random() < 0.1:  # a hostile creature inside the party's count, or an odd hostile byte
            k = rng.randrange(len(crs))
            crs[k]['hostile'] = rng.choice([1, 0])
        # at most 8 (a party's most): the body list DS:8692 holds 8, a ninth body overwrites DS:86CD and the arena pointer
        size_cell = party if rng.random() < 0.85 else rng.randint(0, min(8, len(crs)))
        out.append({
            'creatures': crs, 'partySize': size_cell,
            'distance': rng.choice([0, 1, 2, 2, 3, rng.randint(0, 6)]),
            'morale': rng.choice([0, 50, 100, 101, 150, 255, rng.randrange(256)]),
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
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(start, ovr)
        for off, n in SILENT_OVR.items():
            e.trap_ovr(off, Emu.ret(n))
        for off, n in SILENT_ROOT.items():
            e.trap_start(0, off, Emu.ret(n))
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_ovr(RECALC, self._recalc)
        e.trap_ovr(TRIGGER, self._trigger)
        e.trap_ovr(FREE, self._free)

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
        # tpov_0097:16a8: push the trigger (AL = 8), then SS and the offset of the local holding the creature
        lin = em.arg(2) * 16 + em.arg(0)
        b = em.rb(lin, 4)
        seg, off = b[2] | b[3] << 8, b[0] | b[1] << 8
        rec = em.rb(seg * 16 + off + 0x1A1, 4)
        cseg, coff = rec[2] | rec[3] << 8, rec[0] | rec[1] << 8
        self.log.append(['trigger', self._who(seg, off), em.arg(4) & 0xFF, em.rb(cseg * 16 + coff + 0x11)[0]])
        em.pop_ret(6)

    def _free(self, em):
        lin = em.arg(2) * 16 + em.arg(0)
        b = em.rb(lin, 4)
        self.log.append(['free', self._who(b[2] | b[3] << 8, b[0] | b[1] << 8)])
        em.pop_ret(4)

    def run(self, case):
        e = self.e
        e.reset_heap()
        self.log = []
        crs = case['creatures']
        recs = [e.alloc(REC) for _ in crs]
        self.index = {r: i for i, r in enumerate(recs)}
        for i, (c, (seg, off)) in enumerate(zip(crs, recs)):
            lin = seg * 16 + off
            buf = bytearray(REC)
            buf[0x1A6], buf[0x1A7], buf[0x1A8] = c['status'], c['inPlay'], c['hostile']
            buf[0xE7], buf[0xFF], buf[0x70], buf[0x1B5] = c['size'], c['npc'], c['hpMax'], c['hp']
            nxt = recs[i + 1] if i + 1 < len(recs) else (0, 0)
            buf[0x19D:0x1A1] = nxt[1].to_bytes(2, 'little') + nxt[0].to_bytes(2, 'little')
            e.wb(lin, buf)
        e.set_dsptr(LIST, recs[0])
        e.set_dsptr(CURRENT, recs[0])
        glob = e.alloc(0x800)
        e.wb(glob[0] * 16 + 0x1CC, b'\x01\x00')
        e.set_dsptr(GLOBALS, glob)
        view = e.alloc(0x800)
        vlin = view[0] * 16
        e.wb(vlin + 0x582, case['distance'].to_bytes(2, 'little'))
        e.wb(vlin + 0x58C, case['morale'].to_bytes(2, 'little'))
        e.wb(vlin + 0x67C, case['partySize'].to_bytes(2, 'little'))
        e.set_dsptr(CHARVIEW, view)
        mp = e.alloc(0x400)
        e.wb(mp[0] * 16, bytes.fromhex(case['planes']))
        e.set_dsptr(MAP_PTR, mp)
        e.set_dsb(PX, case['x'])
        e.set_dsb(PY, case['y'])
        e.set_dsb(FACING, case['facing'])
        e.set_dsw(SCRIPT, case['script'])
        e.set_dsb(0x67EF, 0)
        e.set_dsb(HP_PERCENT, 0)  # the last fight's value stays when no hostile creature has maximum hit points
        e.set_dsw(SEED, case['seed'] & 0xFFFF)
        e.set_dsw(SEED + 2, case['seed'] >> 16)
        e.call(START)
        out = dict(case)
        arena = e.dsptr(ARENA_PTR)
        alin = arena[0] * 16 + arena[1]
        out['arena'] = e.rb(alin + 7, W * H).hex()
        out['header'] = list(e.rb(alin, 7))
        count = e.dsb(0x7EE2)
        slots = []
        for k in range(1, count + 1):
            x, y, ident, size = e.rb(e.ds(SLOTS + 4 * k), 4)
            p = e.dsptr(POINTERS + 4 * k)
            slots.append([x, y, ident, size, self.index.get(p, -1)])
        out['slots'] = slots
        out['bodies'] = [list(e.rb(e.ds(BODIES + 7 * k), 3)) + [self.index.get(e.dsptr(BODIES - 4 + 7 * k), -1)]
                         for k in range(1, e.dsb(BODY_COUNT) + 1)]
        after = []
        p = e.dsptr(LIST)
        while p != (0, 0):
            after.append(self.index.get(p, -1))
            lin = p[0] * 16 + p[1]
            o, s = e.rb(lin + 0x19D, 2), e.rb(lin + 0x19F, 2)
            p = (int.from_bytes(s, 'little'), int.from_bytes(o, 'little'))
            if len(after) > len(crs):
                raise RuntimeError('list loops')
        out['listAfter'] = after
        out['current'] = self.index.get(e.dsptr(CURRENT), -1)
        recout = []
        for (seg, off) in recs:
            lin = seg * 16 + off
            cp = e.rb(lin + 0x1A1, 4)
            cseg, coff = cp[2] | cp[3] << 8, cp[0] | cp[1] << 8
            recout.append({'combat': e.rb(cseg * 16 + coff, 0x17).hex() if (cseg, coff) != (0, 0) else None,
                           'npc': e.rb(lin + 0xFF)[0]})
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
    json.dump({'game': 'sotsb', 'program': 'SotSB v1.30 GAME.OVR', 'routines': ['tpov_0097:1564'], 'cases': res},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
