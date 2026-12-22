#!/usr/bin/env python3
"""Champions of Krynn v1.2: the round start, attacks left, casting time, cure target, AI aim, spell target pick and hit
of tpov_0088, run by the program itself (cok_oracle.py, unicorn), for GoldBox.Core's CokSpellPickProgramTests (s227 H).

Usage: python3 -P -E cok_h_oracle.py OUT.json [GAMEDIR]

- postpone  28bd whole on made-up turn orders (DS:71AA + 4k, the slot DS:72CE); spell bytes DS:31BE / 31BF set by the case;
            the spell list, the display and the cast now tpov_00ba:1415 trapped and logged. Full orders of 0x48 have a
            made-up creature where slot 0x49 (DS:72CE-72D1) points.
- recalc    0e80 on random records with items in the weapon, arrow and bolt slots; item table rows set by the case; the
            trigger tpov_00db:057c logged and answered.
- round     0000 on a map scene (cok_map_oracle.py's), everything below it real save the trigger.
- cure      1eed on the same scenes with bodies.
- pick      2337 with ai = 1 for every spell id, :210b and all below real; only the target search :3f9f is answered by
            the case (a creature index or none) and logged with its range.
- hit       033e: the display, the trigger and the map removal :0e08 trapped; damage, spell loss, end of actions and
            the effect drop real.
Nothing from the game is stored: records are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC, CUR, HEAD  # noqa: E402
import cok_map_oracle as cmap  # noqa: E402

U88, UE6, UDB, U116, UBA = 0x14D6A, 0x365A6, 0x33FAB, 0x3F310, 0x2DC0B
COMBAT, NEXT = 0x183, 0x17F
VM = 0x4B2C
ITEMS, SPELLS = 0x5886, 0x31B3
SPELL_IDS = 0x6D  # the table's rows 1..0x6C


def signed(v):
    return v - 256 if v > 127 else v


class Oracle:
    def __init__(self, game):
        self.e = e = CokEmu(game)
        self.log = []
        self.recs = []
        self.bump = 0
        self.zero = None
        ret = CokEmu.ret
        e.trap_ovr(UDB + 0x057C, self._trigger)
        e.trap_ovr(0x26D6B + 0x34EC, lambda em: (self.log.append(['ask']), em.pop_ret(12, 0)))
        e.trap_ovr(UE6 + 0x1827, lambda em: (self.log.append(['print']), em.pop_ret(4)))
        e.trap_ovr(UE6 + 0x300F, ret(0))
        e.trap_ovr(U116 + 0x12EF, ret(8))
        e.trap_ovr(UE6 + 0x0AF6, ret(4))
        e.trap_ovr(UE6 + 0x1883, lambda em: (self.log.append(['line']), em.pop_ret(12)))
        e.trap_ovr(UBA + 0x1415, lambda em: (self.log.append(['castnow', em.arg(8) & 0xFF, em.arg(6) & 0xFF,
                                                              em.arg(4) & 0xFF]), em.pop_ret(10)))
        e.trap_ovr(U88 + 0x3F9F, self._search)
        e.trap_ovr(U116 + 0x02AA, ret(4))
        e.trap_ovr(UE6 + 0x199D, ret(10))
        e.trap_ovr(UE6 + 0x196A, ret(0))
        e.trap_ovr(U116 + 0x0E08, lambda em: (self.log.append(['off', self.who(em.arg(2), em.arg(0))]), em.pop_ret(4)))
        e.trap_start(0, 0x56BC, ret(0x12))
        e.trap_start(0, 0x5D5B, ret(0))
        e.trap_start(0, 0x5563, ret(12))
        o, s = struct.unpack('<HH', e.rb(e.ds(VM), 4))
        self.vm = s * 16 + o

    def who(self, seg, off):
        return self.recs.index((seg, off)) if (seg, off) in self.recs else -1

    def _trigger(self, em):
        off, seg = struct.unpack('<HH', em.rb(em.arg(2) * 16 + em.arg(0), 4))
        tid = em.arg(4) & 0xFF
        w = self.who(seg, off)
        self.log.append(['trig', w, tid])
        if tid == 0x12:
            em.set_dsb(0x6B32, (em.dsb(0x6B32) + self.bump) & 0xFF)
        elif tid == 0x0D and self.zero is not None:
            em.wb(seg * 16 + off + 0x188, bytes(self.zero))
        em.pop_ret(6)

    def _search(self, em):
        w = self.who(em.arg(8), em.arg(6))
        self.log.append(['search', w, em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0) & 0xFF])
        a = self.answers[self.nanswer] if self.nanswer < len(self.answers) else -1
        self.nanswer += 1
        p = self.recs[a] if a >= 0 else (0, 0)
        co, cs = struct.unpack('<HH', em.rb(em.arg(8) * 16 + em.arg(6) + COMBAT, 4))
        em.wb(cs * 16 + co + 0x0A, struct.pack('<HH', p[1], p[0]))
        em.pop_ret(10, 1 if a >= 0 else 0)

    def lin(self, i):
        return self.recs[i][0] * 16 + self.recs[i][1]

    # ---- postpone ----
    def postpone(self, case):
        e = self.e
        e.reset_heap()
        self.log = []
        recs, combs = [], []
        for v in case['initiatives']:
            rec, cr = e.alloc(REC), e.alloc(22)
            c = bytearray(22)
            c[3], c[0] = v & 0xFF, 0xEE
            e.wb(cr[0] * 16 + cr[1], bytes(c))
            e.wb(rec[0] * 16 + rec[1] + COMBAT, struct.pack('<HH', cr[1], cr[0]))
            recs.append(rec)
            combs.append(cr)
        self.recs = recs
        for k in range(1, 0x49):
            p = recs[k - 1] if k <= len(recs) else (0, 0)
            e.wb(e.ds(0x71AA + 4 * k), struct.pack('<HH', p[1], p[0]))
        slot = case['slot']
        # slot 0x49 is DS:72CE-72D1 (offset 72CE / 72CF, segment 72D0 / 72D1), slot 0x4A DS:72D2-72D5
        e.wb(e.ds(0x72CE), bytes([slot]) + bytes(7))
        if 'stray' in case:
            seg = e.alloc(REC + 0x50)[0]
            sc = e.alloc(22)
            c = bytearray(22)
            c[3] = case['stray'] & 0xFF
            e.wb(sc[0] * 16 + sc[1], bytes(c))
            e.wb(seg * 16 + slot + COMBAT, struct.pack('<HH', sc[1], sc[0]))
            e.wb(e.ds(0x72D0), struct.pack('<H', seg))
        e.set_dsptr(CUR, recs[slot - 1])
        row = e.ds(SPELLS + 16 * case['spell'])
        keep = e.rb(row, 16)
        e.wb(row + 11, bytes([case['usable'], case['time']]))
        e.set_randseed(case['seed'])
        res = e.alloc(2)
        e.wb(res[0] * 16 + res[1], b'\xEE')
        e.call(U88 + 0x28BD, [case['spell'], case['flag'], res[0], res[1]])
        e.wb(row, keep)
        slots = []
        for k in range(1, 0x49):
            off, seg = struct.unpack('<HH', e.rb(e.ds(0x71AA + 4 * k), 4))
            slots.append(-1 if (off, seg) == (0, 0) else recs.index((seg, off)) if (seg, off) in recs else -2)
        return dict(case, log=self.log, result=e.rb(res[0] * 16 + res[1], 1)[0], slots_after=slots,
                    slot_after=e.dsb(0x72CE), combat_after=[e.rb(s * 16 + o, 22).hex() for s, o in combs],
                    seed_after=e.randseed())

    # ---- recalc ----
    def arm(self, rng, i, limit_types=(2, 0x1E, 0x0C)):
        """Weapon, arrows, bolts (types 2, 0x1E, 0x0C) or none; the rows."""
        e = self.e
        items = []
        for k, (at, slot) in enumerate(((0x147, 0), (0x173, 10), (0x177, 10))):
            row = bytearray(rng.randrange(256) for _ in range(16))
            row[0], row[5] = slot, rng.choice([0, 1, 2, 3, 4, 5, 6, 8, 12, 40])
            row[12] = rng.choice([0, 1, 1, 2, 3, 10, 200])
            row[14] = rng.choice([0, 0x10, 0x0A, 0x08, 0x09, 0x88, 0x89, 0x99, 0x18, rng.randrange(256)])
            e.wb(e.ds(ITEMS + 16 * limit_types[k]), bytes(row))
            item = None
            if rng.random() < 0.8:
                b = bytearray(rng.randrange(256) for _ in range(0x3F))
                b[0x2E], b[0x34] = limit_types[k], 1
                b[0x39] = rng.choice([0, 0, 1, 1, 2, 3, 10, 200])
                item = bytes(b)
                p = e.alloc(0x50)
                e.wb(p[0] * 16 + p[1], item)
                e.wb(self.lin(i) + at, struct.pack('<HH', p[1], p[0]))
            else:
                e.wb(self.lin(i) + at, bytes(4))
            items.append([bytes(row).hex(), item.hex() if item else None])
        return items

    def recalc(self, rng):
        e = self.e
        r = bytearray(rng.randrange(256) for _ in range(REC))
        r[0x18F] = rng.choice([0, 1, 2, 3, 5, rng.randrange(256)])
        r[0x10B] = rng.choice([1, 2, 3, 4, 5, 6, rng.randrange(256)])
        e.place([bytes(r)])
        self.recs = e.ptrs
        items = self.arm(rng, 0)
        s, o = e.alloc(22)
        comb = bytearray(rng.randrange(256) for _ in range(22))
        comb[8] = rng.choice([0, 0, 1, 1, 7])
        e.wb(s * 16 + o, bytes(comb))
        e.wb(self.lin(0) + COMBAT, struct.pack('<HH', o, s))
        rnd = rng.randrange(256)
        e.set_dsb(0x714B, rnd)
        e.set_dsb(0x6B36, 7)
        self.bump, self.log = rng.choice([0, 0, 0, 1, 2, 200]), []
        before = e.rb(self.lin(0), REC)
        e.call(U88 + 0x0E80, [self.recs[0][0], self.recs[0][1]])
        after = e.rb(self.lin(0), REC)
        assert all(before[i] == after[i] for i in range(REC) if i != 0x18F) and e.rb(s * 16 + o, 22) == bytes(comb)
        return dict(rec=before.hex(), combat=bytes(comb).hex(), items=items, round=rnd, bump=self.bump, log=self.log,
                    attacks=after[0x18F], rate=e.dsb(0x6B32), moving=e.dsb(0x6B36))

    # ---- scenes ----
    def scene(self, rng):
        """cok_map_oracle's random scene; its records become the list, each with random bytes and a combat record."""
        e = self.e
        c = cmap.probe_case(e, rng)
        n = len(c['places'])
        self.recs = []
        for k in range(1, n + 1):
            o, s = struct.unpack('<HH', e.rb(e.ds(cmap.PTRS + 4 * k), 4))
            self.recs.append((s, o))
        self.combs = []
        for i in range(n):
            r = bytearray(rng.randrange(256) for _ in range(REC))
            r[0x188], r[0x189], r[0x18A] = 0, 1, rng.choice([0, 0, 1])
            r[0x62], r[0x197] = rng.choice([10, 20, 40]), rng.choice([1, 5, 7, 8, 9, 10, 20, 39, 40])
            r[0xE3:0xE7] = bytes(4)
            r[0x143:0x147] = bytes(4)
            r[0x147:0x17B] = bytes(0x34)
            nx = self.recs[i + 1] if i + 1 < n else (0, 0)
            r[NEXT:NEXT + 4] = struct.pack('<HH', nx[1], nx[0])
            s, o = e.alloc(22)
            comb = bytes(rng.randrange(256) for _ in range(0x0A)) + bytes(12)
            e.wb(s * 16 + o, comb)
            r[COMBAT:COMBAT + 4] = struct.pack('<HH', o, s)
            e.wb(self.lin(i), bytes(r))
            self.combs.append((s, o))
        e.set_dsptr(HEAD, self.recs[0])
        e.set_dsptr(CUR, self.recs[0])
        self.log = []
        return dict(cells=c['cells'], places=c['places'])

    def records(self):
        return [self.e.rb(self.lin(i), REC).hex() for i in range(len(self.recs))]

    def combats(self):
        return [self.e.rb(s * 16 + o, 22).hex() for s, o in self.combs]

    def level_bytes(self, rng, i):
        """Sane class levels (+0xF9..+0x100), no old ones."""
        lv = [rng.choice([0, 0, rng.randint(1, 14)]) for _ in range(8)]
        self.e.wb(self.lin(i) + 0xF9, bytes(lv) + bytes(8))

    def round(self, rng):
        e = self.e
        c = self.scene(rng)
        self.e.wb(self.lin(0) + 0x189, [rng.choice([1, 1, 1, 0])])
        self.e.wb(self.lin(0) + 0x18A, [rng.choice([0, 1])])
        self.e.wb(self.lin(0) + 0x17, [rng.randint(3, 25)])
        c['items'] = self.arm(rng, 0)
        c['round'] = rng.randrange(256)
        c['surprise'] = rng.choice([0, 0, 1, 2, 3])
        c['party'] = rng.choice([0, 0, 3])
        c['seed'] = rng.getrandbits(32)
        e.set_dsb(0x714B, c['round'])
        e.wb(self.vm + 0x596, struct.pack('<H', c['surprise']))
        e.wb(self.vm + 0x6E4, struct.pack('<H', c['party']))
        self.bump = c['bump'] = rng.choice([0, 0, 1, 2])
        c['rec'], c['combat'] = self.records()[0], self.combats()[0]
        e.set_randseed(c['seed'])
        e.call(U88, [self.recs[0][0], self.recs[0][1]], limit=50_000_000)
        c.update(log=self.log, recAfter=self.records()[0], combatAfter=self.combats()[0], seedAfter=e.randseed())
        return c

    def cure(self, rng):
        e = self.e
        c = self.scene(rng)
        x0, y0 = c['places'][0][:2]
        # bodies on some of the squares round the caster, ground 0x1F under most of them
        arena = struct.unpack('<HH', e.rb(e.ds(cmap.ARENA_PTR), 4))
        base = arena[1] * 16 + arena[0] + 7
        cells = bytearray(bytes.fromhex(c['cells']))
        bodies = []
        for _ in range(rng.choice([0, 1, 2, 4])):
            x, y = x0 + rng.randint(-1, 1), y0 + rng.randint(-1, 1)
            if not (0 <= x < 50 and 0 <= y < 25):
                continue
            if rng.random() < 0.85:
                cells[y * 50 + x] = 0x1F
            bodies.append([x, y, rng.choice([1, 2, 3, 4, 5, 6, 7, 8, 9, 10]), rng.random() < 0.9])
        e.wb(base, bytes(cells))
        c['cells'] = bytes(cells).hex()
        e.set_dsb(0x6A2D, len(bodies))
        blist = []
        for k, (x, y, status, there) in enumerate(bodies, 1):
            p = e.alloc(REC)
            e.wb(p[0] * 16 + p[1] + 0x188, [status])
            blist.append(p)
            q = p if there else (0, 0)
            e.wb(e.ds(0x69EE + 7 * k), struct.pack('<HH', q[1], q[0]) + bytes([x, y, 0]))
        e.call(cmap.REBUILD)
        c['bodies'] = bodies
        c['hp'] = [[r[0x18A], r[0x197], r[0x62]] for r in (bytes.fromhex(h) for h in self.records())]
        out = e.alloc(4)
        ax, _ = e.call(U88 + 0x1EED, [self.recs[0][0], self.recs[0][1], out[0], out[1]], limit=50_000_000)
        o, s = struct.unpack('<HH', e.rb(out[0] * 16 + out[1], 4))
        w = self.who(s, o)
        c['al'] = ax & 0xFF
        c['result'] = None if (s, o) == (0, 0) else ['c', w] if w >= 0 else ['b', blist.index((s, o))]
        e.set_dsb(0x6A2D, 0)
        return c

    def pick(self, rng, spell):
        e = self.e
        c = self.scene(rng)
        n = len(self.recs)
        for i in range(n):
            self.e.wb(self.lin(i) + 0xCF, [rng.choice([0, 1, 1, 2, 3, 4, 5])])
            self.e.wb(self.lin(i) + 0xD6, [rng.choice([0, 1, 2, 3, 4, 9, 0xFF])])
        self.level_bytes(rng, 0)
        self.e.wb(self.lin(0) + 0x5E, [0])
        c['helpless'] = []
        for i in range(n):
            if rng.random() < 0.25:
                s, o = e.alloc(16)
                e.wb(s * 16 + o, bytes([0x33, 0, 0, 0xFF, 0, 0, 0, 0, 0]))
                e.wb(self.lin(i) + 0xE3, struct.pack('<HH', o, s))
                c['helpless'].append(i)
        some = [rng.randrange(n) for _ in range(rng.choice([1, 2, 8]))]
        self.answers = [rng.choice(some) if rng.random() < 0.9 else -1 for _ in range(12)]
        self.nanswer = 0
        c['spell'], c['answers'], c['seed'] = spell, self.answers, rng.getrandbits(32)
        rs = [bytes.fromhex(h) for h in self.records()]
        c['rec'] = rs[0].hex()
        c['sides'], c['sizes'], c['levels'] = [r[0x18A] for r in rs], [r[0xCF] for r in rs], [r[0xD6] for r in rs]
        c['hps'] = [[r[0x197], r[0x62]] for r in rs]
        e.set_randseed(c['seed'])
        e.wb(e.ds(0x6FEB), bytes(4 * 0x49))
        e.set_dsb(0x711D, 0)
        # the caster's last target (+0x0A) from before the pick, which mode 0x0F reads
        c['other'] = rng.choice([-1, rng.randrange(n)])
        cs, co = self.combs[0]
        p = self.recs[c['other']] if c['other'] >= 0 else (0, 0)
        e.wb(cs * 16 + co + 0x0A, struct.pack('<HH', p[1], p[0]))
        done = e.alloc(2)
        e.wb(done[0] * 16 + done[1], b'\xEE')
        e.call(U88 + 0x2337, [spell, 1, done[0], done[1]], limit=80_000_000)
        cnt = e.dsb(0x6FEA)
        tg = []
        for k in range(1, cnt + 1):
            o, s = struct.unpack('<HH', e.rb(e.ds(0x6FE7 + 4 * k), 4))
            tg.append(self.who(s, o))
        c.update(log=self.log, picked=e.rb(done[0] * 16 + done[1], 1)[0], targets=tg, multi=e.dsb(0x6B39),
                 aim=[e.dsb(0x710F), e.dsb(0x7110)], mode=e.dsb(SPELLS + 16 * spell + 6) & 0x0F, seedAfter=e.randseed())
        return c

    def hit(self, rng):
        e = self.e
        c = self.scene(rng)
        while len(self.recs) < 2:
            c = self.scene(rng)
        lin = self.lin(1)
        hp = rng.randint(1, 30)
        e.wb(lin + 0x197, [hp])
        for k in range(0x3A):
            e.wb(lin + 0x1E + k, [rng.choice([0, 0, rng.randint(1, 20)])])
        spell = rng.choice([0, 0, rng.randint(1, 20), rng.randint(1, 20)])
        s, o = self.combs[1]
        e.wb(s * 16 + o, [spell])
        dmg = rng.choice([0, rng.randint(1, 12), hp, hp + 5, hp + 9, hp + 10, hp + 30])
        c.update(manner=rng.choice([0, 1, 2, 3]), damage=dmg, shown=rng.choice([1, dmg]), hit=1 if rng.random() < 0.85 else 0)
        # what trigger 0x0D leaves in status / in play: nothing, up again, waiting for its death throes
        self.zero = c['zero'] = rng.choice([None, None, [0, 1], [10, 0], [10, 0], [6, 0]])
        before = self.records(), self.combats()
        c['recs'], c['combats'] = before[0][:2], before[1][:2]
        e.set_dsb(0x4B49, 5)
        a, d = self.recs[0], self.recs[1]
        e.call(U88 + 0x033E, [a[0], a[1], d[0], d[1], c['manner'], c['damage'], c['shown'], c['hit']], limit=50_000_000)
        self.zero = None
        after = self.records(), self.combats()
        assert before[0][2:] == after[0][2:] and before[1][2:] == after[1][2:]
        c.update(log=[x for x in self.log if x[0] != 'line'], recsAfter=after[0][:2], combatsAfter=after[1][:2])
        return c


def postpone_cases(rng):
    out = []
    for _ in range(700):
        count = rng.choice([1, 2, 3, rng.randint(4, 10), rng.randint(4, 10), rng.randint(10, 0x47)])
        pool = rng.sample(range(-3, 21), rng.choice([1, 2, 3, 5]))
        inits = [rng.choice(pool) for _ in range(count)]
        slot = rng.randint(1, count)
        if rng.random() < 0.8:
            inits[slot - 1] = rng.choice([v for v in pool if v > 0] or [rng.randint(1, 19)])
        time = rng.choice([0, 1, 2, 3, 3, 6, 9, 12, 15, 30, 60, rng.randrange(256)])
        if rng.random() < 0.5 and time // 3 and slot < count:
            inits[slot - 1] = max(1, min(127, inits[rng.randint(slot, count - 1)] + time // 3))
        out.append(dict(seed=rng.getrandbits(32), initiatives=inits, slot=slot, flag=rng.choice([0, 1]),
                        spell=rng.randint(1, 100), usable=rng.choice([0, 1, 1, 1, 1, rng.randrange(256)]), time=time))
    for _ in range(200):
        slot = rng.choice([1, 2, rng.randint(1, 0x48), rng.randint(0x40, 0x48), 0x48])
        init = rng.randint(1, 20)
        time = rng.choice([3, 6, 9, 15, 30, 60, rng.randrange(3, 256)])
        new = init - time // 3 if time // 3 < init else 1
        later = [min(127, new + rng.choice([0, 1, 1, 2, 5])) for _ in range(0x48 - slot)]
        inits = [rng.randint(-3, 20) for _ in range(slot - 1)] + [init] + later
        kind = rng.choice(['below', 'below', 'equal', 'above'])
        stray = max(-128, min(127, new + {'below': -rng.randint(1, 5), 'equal': 0, 'above': rng.randint(1, 5)}[kind]))
        out.append(dict(seed=rng.getrandbits(32), initiatives=inits, slot=slot, flag=rng.choice([0, 1]),
                        spell=rng.randint(1, 100), usable=1, time=time, stray=stray, stray_kind=kind))
    return out


def main(out, game=None):
    o = Oracle(game)
    rng = random.Random(2270088)
    res = dict(program='CoK v1.2 GAME.OVR',
               routines=['tpov_0088:' + r for r in ('0000', '033e', '0e80', '1eed', '210b', '2337', '28bd')])
    res['postpone'] = [o.postpone(c) for c in postpone_cases(rng)]
    res['recalc'] = [o.recalc(rng) for _ in range(800)]
    res['round'] = [o.round(rng) for _ in range(300)]
    res['cure'] = [o.cure(rng) for _ in range(500)]
    res['pick'] = [o.pick(rng, 1 + k % (SPELL_IDS - 1)) for k in range((SPELL_IDS - 1) * 6)]
    res['pick'] += [o.pick(rng, rng.choice([0x17, 0x31])) for _ in range(60)]
    res['pick'] += [o.pick(rng, rng.choice([0x4F, 0x51])) for _ in range(300)]
    res['pick'] += [o.pick(rng, 3) for _ in range(80)]
    res['hit'] = [o.hit(rng) for _ in range(500)]
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump(res, f, separators=(',', ':'))
    for k, v in res.items():
        if k not in ('program', 'routines'):
            print(k, len(v))


if __name__ == '__main__':
    a = sys.argv[1:]
    if len(a) not in (1, 2):
        raise SystemExit(__doc__)
    main(a[0], a[1] if len(a) == 2 else None)
