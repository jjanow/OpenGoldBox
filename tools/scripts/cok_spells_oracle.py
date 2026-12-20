#!/usr/bin/env python3
"""Oracle for CoK v1.2's spell-routine variants ported by lane s220-E (GAME.OVR unit tpov_00ba, FightSpells.CokE.cs).

Runs each routine under unicorn (cok_oracle.CokEmu) on a made-up caster and target (random bytes, then the fields
the routine reads) with every routine it calls trapped and logged in order, with its arguments:
- dice tpov_00db:1216 / :1261 (count, sides): the case's per-die values summed, so a test can replay them die by die;
- heal tpov_00db:21ea (flag, amount): returns 1; message tpov_00e6:25f9 / :1883;
- resolution tpov_00ba:1071 (its five byte arguments); effect search tpov_00e6:2447 (found when the id is in the
  case's set); effect add tpov_00db:1285 (removal, param, minutes, id); raise tpov_00db:1592 (writes the case's code,
  returns the case's answer); recalculation tpov_00db:1743; casting level tpov_00e6:29fe (the case's level);
  bolt hit tpov_00ba:39bb and bolt tpov_00ba:3a6f with the element DS:6B31 at the call.
Routines: 1f57 (id 3), 3ddc (58), 4026 (66), 26eb (26), 3d04 (51), 3ed8 (60), 3e53 (59), 42a7 (71); and 279a
(id 27 Snake Charm, lane E2) on a list of 1 + 2..6 creatures (cases with "snakes": each creature's HP, flags +0x13F,
in play +0x189 and charmed (effect 0x33 found); the creatures taken, by list index, and the budget DS:4839 after).
Output: JSON {"cases": [...]}: inputs, the call log, the target record bytes changed, DS:6FEB/6FED after, DS:6B31
after. Nothing from the game is stored.

usage: python3 -P -E cok_spells_oracle.py [COK_DIR] > spells.json
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402

U00BA, U00DB, U00E6 = 0x2DC0B, 0x33FAB, 0x365A6
TCOUNT, TFIRST, ELEMENT, CUR = 0x6FEA, 0x6FEB, 0x6B31, 0x6096
DEITY, STATUS, INPLAY, HP = 0x5D, 0x188, 0x189, 0x197
FLAGS, BUDGET = 0x13F, 0x4839
ROUTINES = {'1f57': 3, '3ddc': 58, '4026': 66, '26eb': 26, '3d04': 51, '3ed8': 60, '3e53': 59, '42a7': 71}


def retf_bytes(ovr, off):
    """The argument bytes of the routine at GAME.OVR file offset off: its first retf imm16."""
    from capstone import Cs, CS_ARCH_X86, CS_MODE_16
    for ins in Cs(CS_ARCH_X86, CS_MODE_16).disasm(ovr[off:off + 0x800], off):
        if ins.mnemonic == 'retf':
            return int(ins.op_str, 16) if ins.op_str else 0
    raise ValueError('no retf at %#x' % off)


class SpellOracle:
    def __init__(self, game):
        game = game or os.environ.get('GOLDBOX_COK_DIR')
        self.e = e = CokEmu(game)
        self.charmed = None
        with open(os.path.join(game, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        traps = {
            U00DB + 0x1216: self._dice, U00DB + 0x1261: self._dice, U00DB + 0x21EA: self._heal,
            U00E6 + 0x25F9: self._log('healed'), U00E6 + 0x1883: self._log('message'), U00BA + 0x1071: self._resolve,
            U00E6 + 0x2447: self._has, U00DB + 0x1285: self._add, U00DB + 0x1592: self._raise,
            U00DB + 0x1743: self._log('recalc'), U00E6 + 0x29FE: self._level, U00BA + 0x39BB: self._hit,
            U00BA + 0x3A6F: self._bolt,
        }
        self.nargs = {}
        for off, fn in traps.items():
            self.nargs[off] = retf_bytes(ovr, off)
            e.trap_ovr(off, self._wrap(off, fn))

    def _wrap(self, off, fn):
        def f(e):
            ax = fn(e)
            e.pop_ret(self.nargs[off], ax)
        return f

    def _words(self, n):
        """The routine's word arguments in Ghidra's parameter order (the last pushed first; a far pointer is offset,
        segment)."""
        return [self.e.arg(2 * i) for i in range(n // 2)]

    def _log(self, name):
        def f(e):
            self.log.append([name])
            return 0
        return f

    def _dice(self, e):
        sides, count = e.arg(0) & 0xFF, e.arg(2) & 0xFF
        dice = [self.rolls.pop(0) if self.rolls else 1 for _ in range(count)]
        self.log.append(['dice', count, sides, dice])
        return sum(dice) & 0xFF

    def _heal(self, e):
        self.log.append(['heal', e.arg(0) & 0xFF, e.arg(2) & 0xFF])  # flag, amount (then the far pointer)
        return 1

    def _resolve(self, e):
        w = self._words(self.nargs[U00BA + 0x1071])
        self.log.append(['resolve'] + [x & 0xFF for x in w[2:]])  # after the far string pointer: five bytes
        return 0

    def _has(self, e):
        if self.charmed is not None:  # Snake Charm: effect 0x33 on the creature the far pointer names
            i = self.e.ptrs.index((e.arg(8), e.arg(6)))  # the record's far pointer: the first argument
            self.log.append(['has', e.arg(4) & 0xFF, i])
            return 1 if (e.arg(4) & 0xFF) == 0x33 and i in self.charmed else 0
        return 1 if (e.arg(4) & 0xFF) in self.effects else 0

    def _add(self, e):
        w = self._words(self.nargs[U00DB + 0x1285])
        self.log.append(['add'] + w[:4])  # removal, param, minutes, id (then the far pointer)
        return 0

    def _raise(self, e):
        w = self._words(self.nargs[U00DB + 0x1592])
        off, seg = w[0], w[1]
        e.wb(seg * 16 + off, bytes([self.code]))
        self.log.append(['raise'] + [x & 0xFF for x in w[2:4]])
        return self.raised

    def _level(self, e):
        self.log.append(['level'])
        return self.level

    def _hit(self, e):
        w = self._words(self.nargs[U00BA + 0x39BB])
        self.log.append(['hit', e.dsb(ELEMENT)] + [x & 0xFF for x in w[2:]])
        return 0

    def _bolt(self, e):
        w = self._words(self.nargs[U00BA + 0x3A6F])
        self.log.append(['bolt', e.dsb(ELEMENT)] + [x & 0xFF for x in w])
        return 0

    def snakes(self, rng):
        """tpov_00ba:279a (id 27) on the caster (current, list index 0) and 2..6 other creatures."""
        e = self.e
        n = rng.randint(3, 7)
        recs = [bytearray(rng.randbytes(REC)) for _ in range(n)]
        for r in recs:
            r[HP] = rng.choice([0, 1, 5, 9, 14, 22, 40, rng.randint(0, 255)])
            r[FLAGS] = (r[FLAGS] & ~0x10) | (0x10 if rng.random() < 0.6 else 0)
            r[INPLAY] = 0 if rng.random() < 0.2 else rng.choice([1, 1, 2])
        recs[0][HP] = rng.choice([10, 25, 40, 60, rng.randint(0, 255)])
        e.place([bytes(r) for r in recs], current=0)
        self.charmed = {i for i in range(n) if rng.random() < 0.2}
        e.set_dsb(TCOUNT, 0x77)
        self.log = []
        e.run(U00BA + 0x279A)
        self.charmed, charmed = None, self.charmed
        taken = [e.ptrs.index(e.dsptr(TFIRST + 4 * k)) for k in range(e.dsb(TCOUNT))]
        return dict(routine='279a', spell=27, snakes=[dict(hp=r[HP], flags=r[FLAGS], inplay=r[INPLAY], charmed=i in charmed)
                                                      for i, r in enumerate(recs)],
                    taken=taken, budget=e.dsb(BUDGET), log=self.log)

    def case(self, rng, routine):
        e = self.e
        caster, target = bytearray(rng.randbytes(REC)), bytearray(rng.randbytes(REC))
        caster[DEITY] = rng.choice([4, 4, 2, 0, 1, 3])
        target[STATUS] = rng.choice([0, 0, 0, 1, 4, 5])
        target[HP] = rng.choice([0, 0, 3, 17])
        e.place([bytes(caster), bytes(target)], current=0)
        self.rolls = [rng.randint(1, 8) for _ in range(8)]
        rolls = list(self.rolls)
        self.effects = {0x37} if rng.random() < 0.7 else set()
        self.code, self.raised, self.level = rng.randint(100, 121), rng.randint(0, 1), rng.randint(1, 12)
        count = 0 if rng.random() < 0.15 else 1
        e.set_dsb(TCOUNT, count)
        e.set_dsptr(TFIRST, e.ptrs[1])
        e.set_dsb(ELEMENT, 0x55)
        self.log = []
        r = e.run(U00BA + int(routine, 16), ds=[(TFIRST, 4)])
        return dict(routine=routine, spell=ROUTINES[routine], deity=caster[DEITY], status=target[STATUS],
                    hp=target[HP], count=count, rolls=rolls, poisoned=0x37 in self.effects, code=self.code,
                    raised=self.raised, level=self.level, log=self.log, target=r['recs'][1], caster=r['recs'][0],
                    first_cleared=e.dsptr(TFIRST) == (0, 0), element=e.dsb(ELEMENT))


def main():
    game = sys.argv[1] if len(sys.argv) > 1 else None
    o = SpellOracle(game)
    rng = random.Random(220)
    cases = [o.case(rng, r) for r in ROUTINES for _ in range(12)]
    srng = random.Random(2201)
    cases += [o.snakes(srng) for _ in range(40)]
    json.dump({'cases': cases}, sys.stdout, indent=None, separators=(',', ':'))


if __name__ == '__main__':
    main()
