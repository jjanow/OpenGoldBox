#!/usr/bin/env python3
"""CoK v1.2 spell routines of lane s221-S1 (GAME.OVR unit tpov_00ba) run under emulation (cok_oracle.py), for
CokS1OracleTests.

    python3 -P -E cok_s1_oracle.py [GAMEDIR] OUT.json

Parts (each trial a JSON object with "part"):
- spell: the routine (ROUTINES: routine -> the spell ids the dispatch table DS:6E3A gives it) with the caster current
  (record 0), 0..4 targets (records 1..n) in DS:6FEA / DS:6FEB and one more record. The caster's level bytes
  (+0xF9..+0x110, old levels 0, robe +0x5E 0, item DS:711D 0) are random so the casting level tpov_00e6:29fe runs as
  it is; the side tpov_00e6:2666, the strength raise tpov_00db:1592 (permanent strength +0x10, exceptional +0x1D
  random), the duration tpov_00ba:0f78 and the helpers :1e34, :3080, :3865 run as they are.
  Trapped and logged in order (["name", words...], a far pointer to a record given as "R<index>"):
  resolution tpov_00ba:1071 (logged as ["resolve", element, damage, removal, strength, spell, [target records in
  DS:6FEB at the call]]), dice tpov_00db:1216 / :1261 (["dice", sides, count, [dice]], the dice random),
  has-and-remove tpov_00db:14b7 and effect search tpov_00e6:2447 (found when the trial's "effects" holds
  [id, record]; 14b7 then drops it, as the program's removal would), add tpov_00db:1285, add with message :20f7,
  recalculation :1743, removal :01e9, save :113a (the trial's scripted
  answers), heal :21ea (answers 1), trigger :057c (["trigger", class, the record in the slot]), the area count tpov_00e6:26e2 (answers the trial's "near"),
  messages tpov_00e6:1883, :228c, :25f9.
- duration: tpov_00ba:0f78(spell) for every id, the fight flag DS:4B49 0 or 5, with the dice trapped as above.
- range: tpov_00ba:0ecb(spell) for every id, item DS:711D 0 or 1.
Nothing from the game is stored: records are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402
from cok_spells_oracle import retf_bytes  # noqa: E402

U00BA, U00DB, U00E6 = 0x2DC0B, 0x33FAB, 0x365A6
TCOUNT, TFIRST, SPELL, FIGHT, ITEM = 0x6FEA, 0x6FEB, 0x6B33, 0x4B49, 0x711D
HOSTILE, ROBE, STR, EXC = 0x18A, 0x5E, 0x10, 0x1D
TABLE = 0x31B3
PICKED = 0x710B   # DS: the remembered target (Curse's DS:756F)
ROUTINES = {
    '1efb': [1, 105], '1f2c': [2], '1fc2': [4], '2004': [5, 11, 18, 22, 29, 77, 103],
    '203e': [6, 7, 16, 17, 52, 53, 54, 69, 101], '207d': [8], '20ab': [9], '21d7': [12], '230c': [13],
    '23ac': [14], '23f3': [15], '2456': [19], '2484': [20], '2679': [24], '26b2': [25, 102], '28c7': [30, 50],
    '2900': [31], '293b': [32], '2999': [33], '300d': [37], '3053': [38], '3107': [39], '3124': [40], '358a': [42],
    '3705': [44, 100], '373e': [45], '3991': [48], '3d5e': [55], '3d9b': [57], '3f2c': [61], '3f63': [62],
    '3fbd': [63], '3feb': [65], '4914': [87], '4957': [88], '49a3': [95], '49d1': [96], '49ff': [97], '4a40': [99],
    '2e4e': [35],
    # s221 lane S3: these ran into the overlay loader / a wild jump in lane S2's runs; now answered (traps 2c17, 32c7)
    '4098': [67], '4214': [70], '464d': [85], '35f5': [43, 89, 104], '4382': [82],
    # 320f (Dispel Magic) is left out: it walks the target's effect list +0xE3, which the oracle does not build (random
    # bytes), and its removals tpov_00db:01e9 are trapped, so later passes re-roll records the port has removed
}
# s222 lane S1: run after every other trial on their own rng (Random(2222)), so the trials above stay as they were
LATE = {'24d8': [21], '4801': [86]}
# 44ed (Fear) is left out: its cone tpov_00ba:1903 walks the map, which this oracle does not build (no targets);
# cok_effects_d7_oracle.py runs it on made-up maps (s226, the 'fear' trials);
# 4446 reaches video / map code: cok_dimdoor_oracle.py runs it with the redraw, draw and line traps (s226);
# 29de reaches video / map code (int 0x10) the oracle does not trap
# routines whose odd trial still leaves the emulator (an unmapped read): the trial is dropped and counted
STOPS = {}
# routines that read more of the targets' records (2e4e: levels, current Strength): the whole records go in
ITEMS, ITEM_LEN = 0x143, 0x40  # a record's item list (far pointer); the bytes placed per item
RAW = {'2e4e', '4098', '4214', '464d', '35f5', '4382', '24d8', '4801'}
# effect ids the routines ask about (14b7 / 2447)
ASKED = [0x0C, 0x21, 0x22, 0x27, 0x2A, 0x2B, 0x32]
# and per routine: 4098 Neutralize Poison asks 0x37 (and removes 0x16, 0x0F), 4214 Sticks to Snakes 0x03
ASKED_MORE = {'4098': [0x37, 0x16, 0x0F], '4214': [0x03]}


class S1Oracle:
    def __init__(self, game):
        game = game or os.environ.get('GOLDBOX_COK_DIR')
        self.e = e = CokEmu(game)
        with open(os.path.join(game, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        t = {
            U00BA + 0x1071: ('resolve', self._resolve), U00DB + 0x1216: ('dice', self._dice),
            U00DB + 0x1261: ('dice', self._dice), U00DB + 0x14B7: ('has', self._has14b7),
            U00E6 + 0x2447: ('search', self._search), U00DB + 0x1285: ('add', None), U00DB + 0x20F7: ('addmsg', None),
 U00DB + 0x1743: ('recalc', None), U00DB + 0x01E9: ('remove', None),
            U00DB + 0x113A: ('save', self._save), U00DB + 0x21EA: ('heal', lambda e: 1),
            U00DB + 0x057C: ('trigger', self._trigger), U00E6 + 0x26E2: ('near', lambda e: self.near),
            U00E6 + 0x1883: ('msg', None), U00E6 + 0x228C: ('msg228c', None), U00E6 + 0x25F9: ('msg25f9', None),
            U00E6 + 0x2C17: ('redraw', None), U00DB + 0x01A8: ('handler', None), U00E6 + 0x32C7: ('member', self._member),
        }
        for off, (name, fn) in t.items():
            e.trap_ovr(off, self._wrap(name, retf_bytes(ovr, off), fn))
        self.log = []
        self.irng = random.Random(2214)  # the 35f5 item lists

    def _wrap(self, name, n, fn):
        def f(e):
            words = [e.arg(2 * i) for i in range(n // 2)]
            entry = [name] + self._named(words)
            self.log.append(entry)
            ax = fn(e) if fn else 0
            if name in ('resolve', 'dice', 'has', 'search', 'save', 'trigger', 'member'):
                entry[:] = self.log.pop()  # the handler logged its own form
            e.pop_ret(n, ax)
        return f

    def _named(self, words):
        """Words in Ghidra's order; a far pointer to a record (offset, segment) becomes "R<i>"."""
        out, i = [], 0
        while i < len(words):
            if i + 1 < len(words) and (words[i + 1], words[i]) in self.e.ptrs:
                out.append('R%d' % self.e.ptrs.index((words[i + 1], words[i])))
                i += 2
            else:
                out.append(words[i])
                i += 1
        return out

    def who(self, seg, off):
        try:
            return self.e.ptrs.index((seg, off))
        except ValueError:
            return -1 if (seg, off) != (0, 0) else None

    def _slots(self):
        e = self.e
        return [self.who(*e.dsptr(TFIRST + 4 * k)) for k in range(e.dsb(TCOUNT))]

    def _resolve(self, e):
        self.log.append(['resolve'] + [e.arg(k) & 0xFF for k in (4, 6, 8, 10, 12)] + [self._slots()])
        return 0

    def _dice(self, e):
        sides, count = e.arg(0) & 0xFF, e.arg(2) & 0xFF
        dice = [self.rng.randint(1, max(sides, 1)) for _ in range(count)]
        self.log.append(['dice', sides, count, dice])
        return sum(dice) & 0xFF

    def _has14b7(self, e):
        rid, i = e.arg(0) & 0xFF, self.who(e.arg(4), e.arg(2))
        found = [rid, i] in self.effects
        if found:
            self.effects.remove([rid, i])
        self.log.append(['has', rid, i, int(found)])
        return int(found)

    def _search(self, e):
        rid, i = e.arg(4) & 0xFF, self.who(e.arg(8), e.arg(6))
        found = [rid, i] in self.effects
        if found:
            e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', 0x10 + rid, 0x7000))
        self.log.append(['search', rid, i, int(found)])
        return int(found)

    def _save(self, e):
        r = self.saves.pop(0) if self.saves else 0
        self.log.append(['save', e.arg(0) & 0xFF, e.arg(2) & 0xFF, self.who(e.arg(6), e.arg(4)), r])
        return r

    def _trigger(self, e):
        o, sg = struct.unpack('<HH', e.rb(e.arg(2) * 16 + e.arg(0), 4))
        self.log.append(['trigger', e.arg(4) & 0xFF, self.who(sg, o)])
        return 0

    def spell(self, rng, routine):
        e = self.e
        self.rng = rng
        spell = rng.choice(ROUTINES.get(routine) or LATE[routine])
        n = rng.choice([0, 1, 1, 2, 3, 4])
        recs = [bytearray(rng.randbytes(REC)) for _ in range(n + 2)]  # caster, targets, other
        for r in recs:
            r[HOSTILE] = rng.choice([0, 0, 1, 1, rng.randrange(256)])
            r[STR] = rng.choice([3, 12, 18, 18, 19, 20, 21, 22, rng.randrange(256)])
            r[EXC] = rng.choice([0, 1, 50, 51, 76, 91, 99, 100, rng.randrange(256)])
        if routine == '24d8':  # Sleep: the level byte +0xD6 (costs 1..20), race +0x5A (7 at level 5), status +0x188
            for r in recs:
                r[0xD6] = rng.choice([0, 1, 2, 3, 4, 5, 5, 5, 6, 0xFF, rng.randrange(256)])
                r[0x5A] = rng.choice([7, 7, 0, rng.randrange(256)])
                r[0x188] = rng.choice([0, 0, 1, rng.randrange(256)])
        c = recs[0]
        c[0xF9:0x111] = bytes(0x18)
        for o in (0xF9, 0xFD, 0xFE, 0x100):
            c[o] = rng.choice([0, 0, rng.randint(1, 18)])
        c[ROBE] = 0
        if routine == '35f5':  # the item lists +0x143: empty, then items placed below (their own rng, the trials of
            for r in recs:     # the other routines stay as they were)
                r[ITEMS:ITEMS + 4] = bytes(4)
        e.place([bytes(r) for r in recs], current=0)
        items = self._items(recs, n) if routine == '35f5' else None
        e.set_dsb(TCOUNT, n)
        for k in range(4):
            e.set_dsptr(TFIRST + 4 * k, e.ptrs[1 + k] if k < n else (0, 0))
        fight = rng.choice([0, 5])
        e.set_dsb(SPELL, spell)
        e.set_dsb(FIGHT, fight)
        e.set_dsb(ITEM, 0)
        self.near = rng.randrange(2)
        self.saves = [rng.randrange(2) for _ in range(4)]
        self.effects = [[rid, i] for i in range(1, n + 2) for rid in ASKED + ASKED_MORE.get(routine, []) if rng.random() < 0.3]
        effects, saves = [list(x) for x in self.effects], list(self.saves)
        self.log = []
        raw = [bytes(r).hex() for r in recs] if routine in RAW else None
        out = e.run(U00BA + int(routine, 16))
        return dict(part='spell', **({'raw': raw} if raw else {}), **({'items': items} if items is not None else {}),
                    routine=routine, spell=spell, n=n, fight=fight, near=self.near,
                    saves=saves, effects=effects,
                    levels=bytes(c[0xF9:0x111]).hex(), hostile=[r[HOSTILE] for r in recs],
                    str=[[r[STR], r[EXC]] for r in recs],
                    table=e.rb(e.ds(TABLE + 16 * spell), 16).hex(), log=self.log,
                    count=e.dsb(TCOUNT), slots=[self.who(*e.dsptr(TFIRST + 4 * k)) for k in range(4)],
                    recs=out['recs'])

    def _items(self, recs, n):
        """0..3 items (ITEM_LEN bytes, random) on each target's list +0x143, linked through +0x2A; readied +0x34,
        cursed +0x36 and kind +0x3E drawn from the values Remove Curse (tpov_00ba:35f5) tests. Returns
        [[record, hex], ...] in list order."""
        e, rng, out = self.e, self.irng, []
        for i in range(1, n + 1):
            its = [bytearray(rng.randbytes(ITEM_LEN)) for _ in range(rng.choice([0, 1, 2, 3]))]
            ptrs = [e.alloc(ITEM_LEN) for _ in its]
            for k, it in enumerate(its):
                it[0x34] = rng.choice([0, 1])
                it[0x36] = rng.choice([0, 0, 1, rng.randrange(256)])
                it[0x3E] = rng.choice([0x10, 0x7F, 0x80, 0xC3, rng.randrange(256)])
                nxt = ptrs[k + 1] if k + 1 < len(its) else (0, 0)
                it[0x2A:0x2E] = struct.pack('<HH', nxt[1], nxt[0])
                e.wb(ptrs[k][0] * 16 + ptrs[k][1], bytes(it))
                out.append([i, bytes(it).hex()])
            head = ptrs[0] if its else (0, 0)
            e.wb(e.rec_lin(i) + ITEMS, struct.pack('<HH', head[1], head[0]))
            e.placed[i] = e.rb(e.rec_lin(i), REC)
        return out

    def _member(self, e):
        # tpov_00e6:32c7(var who, 1, 1, prompt): the member pick, answered nil or a record
        var = e.arg(2) * 16 + e.arg(0)
        old = struct.unpack('<HH', e.rb(var, 4))
        ans = self.answer
        e.wb(var, struct.pack('<HH', *((0, 0) if ans is None else (e.ptrs[ans][1], e.ptrs[ans][0]))))
        self.log.append(['member', self.who(old[1], old[0]), e.arg(4), e.arg(6), ans])
        return 0

    def pick(self, rng, spell):
        """tpov_00ba:127e(spell, ai, var done), DS:6E3A entry 0: the camp pick (Curse's tpov_00c2:114d)."""
        e = self.e
        self.rng = rng
        n = rng.randint(1, 6)
        recs = [bytearray(rng.randbytes(REC)) for _ in range(n)]
        cur = rng.randrange(n)
        e.place([bytes(r) for r in recs], current=cur)
        mode = rng.choice([0, 1, 2, 2, 3, 4, 4, 5, rng.randrange(256)])
        e.set_dsb(TABLE + 16 * spell + 7, mode)
        remembered = rng.choice([None, None, rng.randrange(n)])
        e.set_dsptr(PICKED, (0, 0) if remembered is None else e.ptrs[remembered])
        self.answer = rng.choice([None, rng.randrange(n), rng.randrange(n)])
        e.set_dsb(TCOUNT, 0x55)
        done = e.alloc(2)
        e.wb(done[0] * 16 + done[1], b'\xee\xee')
        ai = rng.choice([0, 1, 0x10F])
        self.log = []
        e.run(U00BA + 0x127E, args=[spell, ai, done[0], done[1]])
        return dict(part='pick', spell=spell, n=n, current=cur, mode=mode, remembered=remembered, answer=self.answer,
                    ai=ai, table=e.rb(e.ds(TABLE + 16 * spell), 16).hex(), log=self.log,
                    done=e.rb(done[0] * 16 + done[1], 1)[0], count=e.dsb(TCOUNT), slots=self._slots(),
                    first=self.who(*e.dsptr(TFIRST)), picked=self.who(*e.dsptr(PICKED)))

    def duration(self, rng, spell):
        e = self.e
        self.rng = rng
        c = bytearray(rng.randbytes(REC))
        c[0xF9:0x111] = bytes(0x18)
        for o in (0xF9, 0xFD, 0xFE, 0x100):
            c[o] = rng.choice([0, 0, rng.randint(1, 18)])
        c[ROBE] = 0
        e.place([bytes(c)], current=0)
        fight = rng.choice([0, 5])
        e.set_dsb(FIGHT, fight)
        e.set_dsb(ITEM, 0)
        self.log = []
        out = e.run(U00BA + 0x0F78, args=[spell])
        return dict(part='duration', spell=spell, fight=fight, levels=bytes(c[0xF9:0x111]).hex(),
                    table=e.rb(e.ds(TABLE + 16 * spell), 16).hex(), log=self.log, ax=out['ax'])

    def range_(self, rng, spell):
        e = self.e
        c = bytearray(rng.randbytes(REC))
        c[0xF9:0x111] = bytes(0x18)
        for o in (0xF9, 0xFD, 0xFE, 0x100):
            c[o] = rng.choice([0, 0, rng.randint(1, 18)])
        c[ROBE] = 0
        e.place([bytes(c)], current=0)
        item = rng.randrange(2)
        e.set_dsb(ITEM, item)
        self.log = []
        out = e.run(U00BA + 0x0ECB, args=[spell])
        return dict(part='range', spell=spell, item=item, levels=bytes(c[0xF9:0x111]).hex(),
                    table=e.rb(e.ds(TABLE + 16 * spell), 16).hex(), log=[], ax=out['ax'] & 0xFF)


def main():
    args = sys.argv[1:]
    out = args.pop()
    o = S1Oracle(args[0] if args else None)
    rng = random.Random(2211)
    trials = []
    for r in ROUTINES:
        for _ in range(40):
            try:
                trials.append(o.spell(rng, r))
            except Exception as x:  # noqa: BLE001 - the emulator left the program (see STOPS)
                STOPS[r] = STOPS.get(r, 0) + 1
                print(r, 'dropped:', str(x)[:60], file=sys.stderr)
    trials += [o.duration(rng, s) for s in range(1, 108) for _ in range(3)]
    trials += [o.range_(rng, s) for s in range(1, 108) for _ in range(2)]
    trials += [o.pick(rng, rng.randrange(1, 108)) for _ in range(120)]
    late = random.Random(2222)
    for r in LATE:
        for _ in range(40):
            trials.append(o.spell(late, r))
    with open(out, 'w') as f:
        json.dump(dict(source='cok_s1_oracle.py', trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials')


if __name__ == '__main__':
    main()
