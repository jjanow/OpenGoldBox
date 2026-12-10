#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the start menu's Create tpov_00ef:07c6 (OVR 0x1DD62), with the Train routine
tpov_00ef:4a8e it runs in creation mode, run by the program itself (por_emu.py, unicorn), for GoldBox.Core's
SotsbCharacterCreation (SotsbCharacterCreationTests; docs/re/sotsb-start-menu.md "Create").

Usage (run with ``python3 -P -E``: ``-I`` hides a user-site unicorn; needs unicorn 2.x; inputs are untrusted data):
    sotsb_create_oracle.py GAMEDIR [N] > create.json          Create
    sotsb_create_oracle.py GAMEDIR modify [N] > modify.json   Modify

Modify (tpov_00ef:2653, OVR 0x1FBEF): records made by Create here (now and then given other XP or a dual-class byte
0xEF, so the routine refuses, or levels around the name levels), then (the character gate tpov_0100:40c8 trapped: true) a key sequence: the menu tpov_016b:03c9 (answers a key and its extended flag) off
the name field and, on it, KeyPressed root:7299 / ReadKey root:7133 (an extended key is 0 then its code; Escape 0x1B).
The last key is K (Keep). The refusal root:5f9d is logged; the record after is recorded.

Each case starts Create from a set RandSeed (DS:599C) and answers its four lists (race 1..6, gender, class,
alignment: 1-based positions) through the list routine tpov_016b:13ee (the position written to its var word, the key
S), then the question tpov_016b:1885: "Y" (reroll) a number of times, "N", then the save question (Y, or N for a few
cases: nothing is written). The name prompt root:5b48 answers ORACLE; the icon editor tpov_00ef:3dfc is trapped (no
keys). The roster writer tpov_00f8:0da0 records the 0x1B7-byte record and the effect list (far pointer 0xFB, nodes
of 5 data bytes and the next pointer).

Runs as it is: the record set-up, the list builders tpov_016b:18f5 / :0000 / :19a4, the race and class effects
tpov_0145:1235, the class routines (tpov_0164:0ac6 / :07f9 / :062c), the dice tpov_0145:11c6, the hit points
tpov_00ef:4840, the Train loop (:4a8e with DS:67F7 = 1), the icon defaults :39e7, and the page tpov_0100:0041 /
:078e (which runs the stat recalculation tpov_0151:2141). Trapped: GetMem / FreeMem (a private arena), the text and
window primitives in START (root:575d, 1ee9, 1e40, 19d0, 5f9d). Nothing from the game is stored by this script; the
output holds the records it computed and, in its header, DS:0000-5FFF (the tables the routine reads): the
fixture is private.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC = 0x1B7
CREATE = 0x1DD62
LIST, QUESTION, ICON, ROSTER = 0x3E5C1, 0x3EA58, 0x21398, 0x2468D
GETMEM, FREEMEM, READSTR = 0xC8F9, 0xC911, 0x5B48
ROOT_DRAW = {0x575D: 0xC, 0x1EE9: 8, 0x1E40: 0, 0x19D0: 0}
SAY = 0x5F9D
MODIFY, MENU, KEYPRESSED, READKEY, GATE = 0x1FBEF, 0x3D59C, 0x7299, 0x7133, 0x2B229
CURRENT, VIEW, CREATING, FREE, OUT = 0x7D38, 0x67CA, 0x67F7, 0x8DBC, 0x8DBB
SEED = 0x599C
CLASSES_BY_RACE, ALIGNMENTS_BY_CLASS = 0x4DFF, 0x4FAB


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(start, ovr)
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_start(0, FREEMEM, Emu.ret(6))
        e.trap_start(0, READSTR, self._readstr)
        for off, n in ROOT_DRAW.items():
            e.trap_start(0, off, Emu.ret(n))
        e.trap_ovr(LIST, self._list)
        e.trap_ovr(QUESTION, self._question)
        e.trap_ovr(ICON, Emu.ret(0))
        e.trap_ovr(ROSTER, self._roster)
        e.trap_start(0, SAY, self._say)
        e.trap_ovr(MENU, self._menu)
        e.trap_ovr(GATE, Emu.ret(0, 1))  # the character gate tpov_0100:40c8: the current member picked
        e.trap_start(0, KEYPRESSED, Emu.ret(0, 1))
        e.trap_start(0, READKEY, self._readkey)
        self.keys, self.pending, self.used, self.said = [], [], [], []

    def _say(self, e):
        n = e.rb(e.arg(6) * 16 + e.arg(4))[0]
        self.said.append([e.arg(2) & 0xFF, e.rb(e.arg(6) * 16 + e.arg(4) + 1, n).decode('latin-1')])
        e.pop_ret(8)

    def _menu(self, e):
        # tpov_016b:03c9(var extended: boolean (last pushed), …): the key in AL
        if not self.keys:
            raise RuntimeError('keys used up at the menu')
        ext, code = self.keys.pop(0)
        self.used.append(['menu', ext, code])
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 4, 4))
        e.wb(seg * 16 + off, bytes([1 if ext else 0]))
        e.pop_ret(0x16, 0 if code == 'esc' else code)

    def _readkey(self, e):
        if self.pending:
            e.pop_ret(0, self.pending.pop(0))
            return
        if not self.keys:
            raise RuntimeError('keys used up at the name')
        ext, code = self.keys.pop(0)
        self.used.append(['raw', ext, code])
        if ext:
            self.pending.append(code)
            e.pop_ret(0, 0)
        else:
            e.pop_ret(0, 0x1B if code == 'esc' else code)

    def modify(self, rec, keys):
        e = self.e
        e.reset_heap()
        view = e.alloc(0x800)
        e.set_dsptr(VIEW, view)
        r = e.alloc(REC)
        e.wb(r[0] * 16, rec)
        e.set_dsptr(CURRENT, r)
        e.set_dsb(0xA603, 0)
        self.keys = list(keys)
        self.pending = []
        self.used = []
        self.said = []
        e.call(MODIFY, limit=50_000_000)
        return {'after': e.rb(r[0] * 16, REC).hex(), 'said': self.said, 'used': self.used}

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _list(self, e):
        # tpov_016b:13ee(var node (last pushed, [sp+4]), var position (word, [sp+8]), …): the key S
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 8, 4))
        e.wb(seg * 16 + off, struct.pack('<H', self.picks.pop(0)))
        e.pop_ret(0x28, ord('S'))

    def _question(self, e):
        off, seg = e.arg(8), e.arg(10)
        n = e.rb(seg * 16 + off)[0]
        self.questions.append(e.rb(seg * 16 + off + 1, n).decode('latin-1'))
        e.pop_ret(12, ord(self.answers.pop(0)))

    def _readstr(self, e):
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 4 + 0xA, 4))
        name = b'ORACLE'
        e.wb(seg * 16 + off, bytes([len(name)]) + name)
        e.pop_ret(0xA)

    def _roster(self, e):
        # tpov_00f8:0da0(stem, record): the record pushed first, under the stem
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 8, 4))
        rec = e.rb(seg * 16 + off, REC)
        effects = []
        eoff, eseg = struct.unpack('<HH', rec[0xFB:0xFF])
        while (eoff or eseg) and len(effects) < 32:
            node = e.rb(eseg * 16 + eoff, 9)
            effects.append(node[:5].hex())
            eoff, eseg = struct.unpack('<HH', node[5:9])
        self.saved = {'record': rec.hex(), 'effects': effects}
        e.pop_ret(8)

    def run(self, seed, picks, rerolls, keep):
        e = self.e
        e.reset_heap()
        view = e.alloc(0x800)
        e.set_dsptr(VIEW, view)
        e.wb(view[0] * 16 + 0x550, [0x71, 0])
        e.set_dsptr(CURRENT, (0, 0))
        e.set_dsb(CREATING, 0)
        e.set_dsb(FREE, 0)
        e.set_dsb(OUT, 0)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        self.picks = list(picks)
        self.answers = ['Y'] * rerolls + ['N', 'Y' if keep else 'N']
        self.questions = []
        self.saved = None
        e.call(CREATE, limit=50_000_000)
        out = dict(self.saved or {})
        out['seedAfter'] = e.dsw(SEED) | e.dsw(SEED + 2) << 16
        out['questions'] = self.questions
        # the hall byte put back as a word (its high byte cleared)
        out['hall'] = e.rb(view[0] * 16 + 0x550, 2).hex()
        return out


def main_modify(o, rng, n):
    menu_keys = [(0, ord('A')), (0, ord('S')), (1, 0x48), (1, 0x50), (1, 0x53), (0, 0x0D), (0, 0x08), (0, ord('E')),
                 (0, 'esc'), (0, ord('X')), (1, 0x47), (1, 0x4B)]
    cases = []
    while len(cases) < n:
        race = rng.randrange(1, 7)
        e = o.e
        cl = [e.dsb(CLASSES_BY_RACE + 14 * race + k) for k in range(1, e.dsb(CLASSES_BY_RACE + 14 * race) + 1)]
        c = rng.randrange(1, len(cl) + 1)
        made = o.run(rng.randrange(1 << 32), [race, rng.randrange(1, 3), c,
                                               rng.randrange(1, e.dsb(ALIGNMENTS_BY_CLASS + 10 * cl[c - 1]) + 1)], 0, True)
        rec = bytearray.fromhex(made['record'])
        rec[0xFB:0xFF] = bytes(4)
        k = rng.randrange(12)
        if k == 0:
            struct.pack_into('<i', rec, 0x12C, rng.choice([0, 66667, 100000, 200000, 1, 25000, 250000]))
        elif k == 1:
            rec[0xEF] = rng.randrange(1, 5)
        elif k <= 4:
            # the held classes around and past their name levels DS:4CA9 (the XP kept: still allowed), so the HP
            # bounds :4655 / :457c and Keep take their name-level branches
            for c in range(7):
                if 0 < rec[0x111 + c] < 0x80:
                    nl = e.dsb(0x4CA9 + c)
                    rec[0x111 + c] = rng.randrange(max(1, nl - 3), nl + 8)
        keys = []
        for _ in range(rng.randrange(1, 60)):
            if rng.randrange(3) == 0:
                keys += [rng.choice(menu_keys[:2])] * rng.randrange(2, 25)
            elif rng.randrange(4) == 0:
                keys.append((0, rng.choice(b'abcdefxyzABCDJS 0123-\\9')))
            elif rng.randrange(40) == 0:
                keys.append(rng.choice(menu_keys[7:9]))
            else:
                keys.append(rng.choice(menu_keys[:7] + menu_keys[9:]))
        keys.append((0, ord('K')))
        try:
            r = o.modify(bytes(rec), keys)
        except RuntimeError as err:
            raise RuntimeError('case %d: %s' % (len(cases), err))
        r.update({'before': bytes(rec).hex(), 'keys': [[x, y] for x, y in keys]})
        cases.append(r)
    json.dump({'ds_base': 0, 'ds': o.e.rb(o.e.ds(0), 0x6000).hex(), 'cases': cases}, sys.stdout, indent=0)
    print('%d cases' % len(cases), file=sys.stderr)


def main(argv):
    o = Oracle(argv[1])
    if len(argv) > 2 and argv[2] == 'modify':
        return main_modify(o, random.Random(2653), int(argv[3]) if len(argv) > 3 else 700)
    e = o.e
    rng = random.Random(1561)

    def classes(race):  # DS:4DFF + 14 * race: count, then the class codes
        return [e.dsb(CLASSES_BY_RACE + 14 * race + k) for k in range(1, e.dsb(CLASSES_BY_RACE + 14 * race) + 1)]

    def alignments(code):  # DS:4FAB + 10 * class: count, then the alignments
        return e.dsb(ALIGNMENTS_BY_CLASS + 10 * code)

    plan = []
    for race in range(1, 7):
        for gender in (1, 2):
            for c, code in enumerate(classes(race), 1):
                for a in range(1, alignments(code) + 1):
                    plan.append((race, gender, c, a, rng.randrange(3), True))
    for _ in range(300):
        race = rng.randrange(1, 7)
        cl = classes(race)
        c = rng.randrange(1, len(cl) + 1)
        plan.append((race, rng.randrange(1, 3), c, rng.randrange(1, alignments(cl[c - 1]) + 1), rng.randrange(6),
                     rng.randrange(8) != 0))
    if len(argv) > 2:
        plan = plan[:int(argv[2])]
    cases = []
    for race, gender, cls, align, rerolls, keep in plan:
        seed = rng.randrange(1 << 32)
        r = o.run(seed, [race, gender, cls, align], rerolls, keep)
        r.update({'seed': seed, 'picks': [race, gender, cls, align], 'rerolls': rerolls, 'keep': keep})
        cases.append(r)
    json.dump({'ds_base': 0, 'ds': e.rb(e.ds(0), 0x6000).hex(), 'cases': cases}, sys.stdout, indent=0)
    print('%d cases' % len(cases), file=sys.stderr)


if __name__ == '__main__':
    main(sys.argv)
