#!/usr/bin/env python3
"""Champions of Krynn v1.2: the fight start tpov_005e:1c58 run whole under unicorn (cok_oracle.py) on made-up parties,
monsters and maps, for GoldBox.Core's CokFightStartProgramTests (s227 lane P; SotSB's: sotsb_fightstart_oracle.py).

Usage (``python3 -P -E``; GOLDBOX_COK_DIR set): cok_fightstart_oracle.py OUT.json [N]

Run for real: the arena tpov_005e:1029 (3D or outdoors by the area word +0x1CC), the combat records :10d9, the placement
:17f7 with its search :1379 and square test :122c, the grid rebuild tpov_0116:0375 and probe :0c9d, the creature removal
tpov_00a4:3b0a, the view origin and the hit-point percentage tpov_0088:2df3. Trapped: screen, sound and text calls, the
tile files (tpov_011f:002c), the debug line tpov_0124:093e, GetMem; trapped and logged: the recalculation
tpov_00e6:0d20, the trigger tpov_00db:057c (creature, class, combat +0x11 then), the record release tpov_00a4:003c.
The cells the start resets (clouds, pools, round, death throes ...) hold rubbish before. Nothing from the game is stored.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_effects_d7_oracle import retf_bytes  # noqa: E402
from cok_oracle import CokEmu, CUR, HEAD, NEXT, REC  # noqa: E402
from sotsb_fightstart_oracle import planes  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

START = 0xE19A + 0x1C58
RECALC, TRIGGER, FREE = 0x365A6 + 0x0D20, 0x33FAB + 0x057C, 0x20209 + 0x003C
SILENT_OVR = (0x3C985 + 0x0537, 0x3AE3F + 0x0C7B, 0x4069A + 0x002C, 0x365A6 + 0x300F, 0x40CCF + 0x093E)
SILENT_ROOT = ((0x27F, 0x1CF6), (0x521, 0xB4B), (0x521, 0x353), (0x614, 0x479), (0x27F, 0x1C2F))
GETMEM = (0xA46, 0x23F)
GLOBALS, AREA, ARENA_PTR = 0x4B28, 0x4B2C, 0x6A2E
MAP_PTR, PX, PY, FACING, SCRIPT, DUEL = 0x6D7C, 0x6D85, 0x6D86, 0x6D87, 0x8846, 0x883E
SLOTS, COUNT, POINTERS, BODIES, BODY_COUNT, PERCENT = 0x623F, 0x6242, 0x68D1, 0x69EE, 0x6A2D, 0x7197
# cells the start writes: (offset, bytes)
RESET = ((0x4B49, 1), (0x4B59, 1), (0x6B3B, 1), (0x6B45, 0x50), (0x6B95, 1), (0x6B96, 1), (0x7111, 4), (0x7115, 4),
         (0x7119, 4), (0x714B, 1), (0x714C, 1), (0x7198, 1), (0x71A5, 1), (0x71A6, 1), (0x71A7, 4), (0x8858, 1))
W, H = 50, 25


def creature(rng, hostile, party):
    alive = rng.random() < 0.8
    status = rng.choice([0, 0, 0, 1]) if alive else rng.choice([4, 5, 6, 6, 7, 7, 8, 2, 3])
    if rng.random() < 0.07:
        status = 9
    in_play = 1 if alive else rng.choice([0, 0, 0, 1])
    size = rng.choice([1, 1, 1, 2, 2, 3, 4, 0, rng.randrange(256)])
    npc = rng.choice([0, 0, 0x80, rng.randrange(256), 0x67, 0x66, 0xE6, 0xE7])
    hp_max = rng.randrange(1, 120)
    hp = rng.randrange(0, hp_max + 1) if in_play else rng.choice([0, rng.randrange(256)])
    return dict(hostile=hostile, status=status, inPlay=in_play, size=size, npc=npc, hpMax=hp_max, hp=hp)


def cases(n):
    rng = random.Random(0xC0F1)
    for _ in range(n):
        party, allies = rng.randint(1, 8), rng.choice([0, 0, 0, 1, 2])
        monsters = rng.choice([rng.randint(0, 6), rng.randint(1, 20), rng.randint(20, 0x47 - party - allies)])
        crs = [creature(rng, 0, True) for _ in range(party)] + [creature(rng, 0, False) for _ in range(allies)]
        crs += [creature(rng, 1, False) for _ in range(monsters)]
        if rng.random() < 0.1:
            crs[rng.randrange(len(crs))]['hostile'] ^= 1
        yield dict(creatures=crs, partySize=party if rng.random() < 0.85 else rng.randint(1, min(8, len(crs))),
                   distance=rng.choice([0, 1, 2, 2, 3, rng.randint(0, 6)]),
                   morale=rng.choice([0, 50, 100, 101, 150, 255, rng.randrange(256)]), facing=rng.choice([0, 2, 4, 6]),
                   x=rng.choice([0, 15, rng.randrange(16), rng.randrange(16)]),
                   y=rng.choice([0, 15, rng.randrange(16), rng.randrange(16)]),
                   script=rng.choice([0x50, 0, rng.randrange(1, 100), rng.randrange(1, 100)]),
                   view=0 if rng.random() < 0.25 else 1, duel=1 if rng.random() < 0.1 else 0,
                   planes=planes(rng).hex(), seed=rng.randrange(2 ** 32))


class Oracle:
    def __init__(self):
        self.e = e = CokEmu()
        with open(os.path.join(os.environ['GOLDBOX_COK_DIR'], 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        for off in SILENT_OVR:
            e.trap_ovr(off, e.ret(retf_bytes(ovr, off), 0))
        for seg, off in SILENT_ROOT:
            e.trap_start(seg, off, e.ret(retf_bytes(e.rb(seg * 16 + off, 0x1000), 0), 0))
        e.trap_start(*GETMEM, self._getmem)
        e.trap_ovr(RECALC, self._recalc)
        e.trap_ovr(TRIGGER, self._trigger)
        e.trap_ovr(FREE, self._free)

    def _getmem(self, em):
        p = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, p[0])
        em.pop_ret(2, p[1])

    def _ptr(self, lin):
        b = self.e.rb(lin, 4)
        return b[2] | b[3] << 8, b[0] | b[1] << 8

    def _who(self, p):
        return self.e.ptrs.index(p) if p in self.e.ptrs else -1

    def _recalc(self, em):
        self.log.append(['recalc', self._who((em.arg(2), em.arg(0)))])
        em.pop_ret(4)

    def _trigger(self, em):
        p = self._ptr(em.arg(2) * 16 + em.arg(0))
        c = self._ptr(p[0] * 16 + p[1] + 0x183)
        self.log.append(['trigger', self._who(p), em.arg(4) & 0xFF, em.rb(c[0] * 16 + c[1] + 0x11)[0]])
        em.pop_ret(6)

    def _free(self, em):
        self.log.append(['free', self._who(self._ptr(em.arg(2) * 16 + em.arg(0)))])
        em.pop_ret(4)

    def run(self, case):
        e, self.log = self.e, []
        recs = []
        for c in case['creatures']:
            b = bytearray(REC)
            b[0x188], b[0x189], b[0x18A], b[0xCF] = c['status'], c['inPlay'], c['hostile'], c['size']
            b[0xE7], b[0x62], b[0x197] = c['npc'], c['hpMax'], c['hp']
            recs.append(b)
        e.place(recs)
        for i in range(len(recs)):
            p = e.alloc(0x16)
            e.wb(e.rec_lin(i) + 0x183, [0, 0, p[0] & 0xFF, p[0] >> 8])
            e.wb(p[0] * 16, b'\xA5' * 0x16)
        for off, n in RESET:
            e.wb(e.ds(off), b'\xA5' * n)
        glob, area, mp = e.alloc(0x800), e.alloc(0x800), e.alloc(0x400)
        e.wb(glob[0] * 16 + 0x1CC, [case['view'], 0])
        for off, key in ((0x582, 'distance'), (0x58C, 'morale'), (0x67C, 'partySize')):
            e.wb(area[0] * 16 + off, case[key].to_bytes(2, 'little'))
        e.wb(area[0] * 16 + 0x666, b'\xA5\xA5')
        e.wb(mp[0] * 16, bytes.fromhex(case['planes']))
        e.set_dsptr(GLOBALS, glob)
        e.set_dsptr(AREA, area)
        e.set_dsptr(MAP_PTR, mp)
        for off, v in ((PX, case['x']), (PY, case['y']), (FACING, case['facing']), (SCRIPT, case['script']),
                       (DUEL, case['duel']), (PERCENT, 0)):
            e.set_dsb(off, v)
        e.set_randseed(case['seed'])
        e.call(START)
        out = dict(case)
        a = e.dsptr(ARENA_PTR)
        out['arena'] = e.rb(a[0] * 16 + a[1] + 7, W * H).hex()
        out['header'] = list(e.rb(a[0] * 16 + a[1], 7))
        out['slots'] = [list(e.rb(e.ds(SLOTS + 4 * k), 4)) + [self._who(e.dsptr(POINTERS + 4 * k))]
                        for k in range(1, e.dsb(COUNT) + 1)]
        out['bodies'] = [list(e.rb(e.ds(BODIES + 4 + 7 * k), 3)) + [self._who(e.dsptr(BODIES + 7 * k))]
                         for k in range(1, e.dsb(BODY_COUNT) + 1)]
        after, p = [], e.dsptr(HEAD)
        while p != (0, 0):
            after.append(self._who(p))
            if len(after) > len(recs):
                raise RuntimeError('list loops')
            p = self._ptr(p[0] * 16 + p[1] + NEXT)
        out['listAfter'] = after
        out['current'] = self._who(e.dsptr(CUR))
        out['records'] = []
        for i in range(len(recs)):
            c = self._ptr(e.rec_lin(i) + 0x183)
            out['records'].append(dict(combat=e.rb(c[0] * 16 + c[1], 0x16).hex(), npc=e.rb(e.rec_lin(i) + 0xE7)[0],
                                       inPlay=e.rb(e.rec_lin(i) + 0x189)[0]))
        out['partySizeAfter'] = int.from_bytes(e.rb(area[0] * 16 + 0x67C, 2), 'little')
        out['attackedAllies'] = int.from_bytes(e.rb(area[0] * 16 + 0x666, 2), 'little')
        out['cells'] = {'%04X' % off: e.rb(e.ds(off), n).hex() for off, n in RESET}
        out['hpPercent'], out['seedAfter'], out['log'] = e.dsb(PERCENT), e.randseed(), self.log
        return out


def main():
    o = Oracle()
    res = [o.run(c) for c in cases(int(sys.argv[2]) if len(sys.argv) > 2 else 400)]
    with open(sys.argv[1], 'w') as f:
        json.dump(dict(routines=['tpov_005e:1c58', '17f7', '1379', '122c'], cases=res), f, separators=(',', ':'))
    print('%d cases, %d outdoors, %d with bodies, %d with removals, cells %s' % (
        len(res), sum(not c['view'] for c in res), sum(bool(c['bodies']) for c in res),
        sum(len(c['listAfter']) < len(c['creatures']) for c in res), res[0]['cells']))


if __name__ == '__main__':
    main()
