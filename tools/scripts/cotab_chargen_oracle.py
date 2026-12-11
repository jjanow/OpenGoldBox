#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the start menu's Create tpov_00a7:0752 (OVR 0x20739), with the Train routine
tpov_00a7:4d07 it calls, run by the program itself (por_emu.py, unicorn), for GoldBox.Characters'
CotabCharacterCreation (CotabCharacterCreationProgramTests; docs/re/cotab-start-menu.md "Create").

Usage (run with ``python3 -I``; needs unicorn 2.x and capstone; inputs are untrusted data):
    cotab_chargen_oracle.py GAMEDIR OUT.json            Create
    cotab_chargen_oracle.py GAMEDIR OUT.json train      the hall's Train
    cotab_chargen_oracle.py GAMEDIR OUT.json train-debug  the same with the debug flag DS:75A1 = 1 (J with the word)
    cotab_chargen_oracle.py GAMEDIR OUT.json modify     Modify

Modify (tpov_00a7:2830): records made by Create here (now and then given other XP, or a class-change level 0xE6, so
the routine refuses), then a key sequence: the field menu tpov_0104:03d8 (answers a key and its extended flag) and, on
the name field, KeyPressed root:86eb / ReadKey root:6812 (an extended key is 0 then its scan code; Escape 0x1B). The
last key is K (Keep). The refusal message root:579f is logged; the record after is recorded.

Train (tpov_00a7:4d07 called alone, DS:4FE1 = 0): records made by Create here, then changed (XP, coins, the drain
bytes 0xE7 / 0xE8, now and then the status 0x195), the hall byte [DS:4FB6]+0x550 (a hall's mask or a random byte) and
the free flag DS:8B89. The yes / no answers Y or N; the bottom-line message root:579f is logged by its call site (the
return offset in tpov_00a7, one per refusal); the spell list's choice tpov_00c2:0211 is trapped: it logs the list the
routine built (the spell ids DS:4BB4..) and answers one of them, or 0 (Escape) first in some cases;
once the given choices are used up, the list's first spell.

Each case starts Create from a set RandSeed (DS:47F0) and answers its four lists (race, gender, class, alignment:
1-based positions) through the list menu tpov_0104:0e9f, then the yes / no tpov_0104:11e4: "Y" (roll again) a number
of times, then "N", then the save question (Y, or N for a few cases: nothing is written). The name prompt root:53f6
answers ORACLE; the icon editor tpov_00a7:3ec6 is trapped (it owns 0x141 / 0x142 / 0x144 / 0x145.. only when keys are
given, and none are). The roster writer tpov_00a1:0dfc records the 0x1A6-byte record, the effect list (far pointer
0xF2, 9-byte nodes, next at +5) and RandSeed.

Runs as it is: the record set-up, the race effects tpov_00e3:13f0, the class routines (tpov_00fe:0686 / 07fb / 0aea /
03c6), the dice tpov_00e3:1381, the HP routines :49e0 / :45c1, the Train loop (:4d07 with DS:4FE1 = 1), the stat
page's recalculation tpov_00ed:0c20 (called by tpov_00af:0697), the list builders tpov_0104:1253 / 000f / 1306.
Trapped: GetMem / FreeMem (a private arena), text and window output (root:5029, 1330, 17fd, 579f), the picture
tpov_00ed:18a2, the coin list tpov_00af:0596 (display only), the message tpov_00ed:172c. Nothing from the game is
stored by this script; the output holds only records it computed.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC = 0x1A6
CREATE = 0x20739
LISTMENU, YESNO, ICON, ROSTER = 0x3CF2C, 0x3D271, 0x23EAD, 0x1C52D
COINS, PICTURE, MESSAGE = 0x275F3, 0x38F47, 0x38DD1
GETMEM, FREEMEM, READSTR = 0x91AF, 0x91C4, 0x53F6
ROOT_DRAW = {0x5029: 0xC, 0x1330: 0, 0x17FD: 8, 0x15C2: 0, 0x17BD: 0}
MESSAGE_LINE = 0x579F
TRAIN, CHOOSE = 0x24CEE, 0x2E1C6
MODIFY, MENU = 0x22817, 0x3C465
KEYPRESSED, READKEY, CURSOR = 0x86EB, 0x6812, 0x4FEA
SEED = 0x47F0


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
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
        e.trap_ovr(LISTMENU, self._list)
        e.trap_ovr(YESNO, self._yesno)
        e.trap_ovr(ICON, Emu.ret(0))
        e.trap_ovr(ROSTER, self._roster)
        e.trap_ovr(COINS, Emu.ret(0))
        e.trap_ovr(PICTURE, Emu.ret(0xA))
        e.trap_ovr(MESSAGE, Emu.ret(4))
        e.trap_start(0, MESSAGE_LINE, self._message)
        e.trap_ovr(CHOOSE, self._choose)
        e.trap_ovr(MENU, self._menu)
        e.trap_start(0, KEYPRESSED, Emu.ret(0, 1))
        e.trap_start(0, READKEY, self._readkey)
        e.trap_start(0, CURSOR, Emu.ret(8))
        self.keys = []
        self.pending = []
        self.used = []
        self.messages = []
        self.lists = []
        self.choices = []

    def _message(self, e):
        ip, _cs = struct.unpack('<HH', e.rb(e.stack(), 4))
        self.messages.append(ip)
        e.pop_ret(8)

    def _menu(self, e):
        # tpov_0104:03d8(var extended: boolean (last pushed), …): the key in AL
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
        e.set_dsptr(0x4FB6, view)
        r = e.alloc(REC)
        e.wb(r[0] * 16, rec)
        e.set_dsptr(0x6520, r)
        self.keys = list(keys)
        self.pending = []
        self.used = []
        self.messages = []
        e.call(MODIFY)
        return {'after': e.rb(r[0] * 16, REC).hex(), 'messages': self.messages, 'used': self.used}

    def _choose(self, e):
        ids = [e.dsb(0x4BB4 + k) for k in range(0x54)]
        lst = [x for x in ids if x]
        self.lists.append(lst)
        if len(self.lists) > 8:
            raise RuntimeError('the spell list keeps coming back')
        # when the given choices are used up, the list's first spell
        e.pop_ret(6, self.choices.pop(0) if self.choices else (lst[0] if lst else 0))

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _list(self, e):
        # var parameters: the entry pointer (last pushed, [sp+4]), the position (var word, [sp+8])
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 8, 4))
        e.wb(seg * 16 + off, struct.pack('<H', self.picks.pop(0)))
        e.pop_ret(0x28, ord('S'))

    def _yesno(self, e):
        a = self.answers.pop(0)
        self.questions += 1
        e.pop_ret(0xA, ord(a))

    def _readstr(self, e):
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 4 + 0xA, 4))
        name = b'ORACLE'
        e.wb(seg * 16 + off, bytes([len(name)]) + name)
        e.pop_ret(0xA)

    def _roster(self, e):
        # roster writer (record, stem): the record is pushed first, under the stem
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 8, 4))
        rec = e.rb(seg * 16 + off, REC)
        effects = []
        eoff, eseg = struct.unpack('<HH', rec[0xF2:0xF6])
        while (eoff or eseg) and len(effects) < 32:
            node = e.rb(eseg * 16 + eoff, 9)
            effects.append(node[:5].hex())
            eoff, eseg = struct.unpack('<HH', node[5:9])
        self.saved = {'record': rec.hex(), 'effects': effects}
        e.pop_ret(8)

    def train(self, rec, seed, hall, free, answer, choices, debug=0):
        e = self.e
        e.reset_heap()
        view = e.alloc(0x800)
        e.set_dsptr(0x4FB6, view)
        e.wb(view[0] * 16 + 0x550, struct.pack('<H', hall))
        r = e.alloc(REC)
        e.wb(r[0] * 16, rec)
        e.set_dsptr(0x6520, r)
        e.set_dsb(0x75A1, debug)
        e.set_dsb(0x4FE1, 0)
        e.set_dsb(0x75A0, 0)
        e.set_dsb(0x8B89, free)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        self.answers = [answer]
        self.questions = 0
        self.messages = []
        self.lists = []
        self.choices = list(choices)
        e.call(TRAIN)
        return {'after': e.rb(r[0] * 16, REC).hex(), 'questions': self.questions, 'messages': self.messages,
                'lists': self.lists, 'seedAfter': e.dsw(SEED) | e.dsw(SEED + 2) << 16, 'done': e.dsb(0x75A0)}

    def run(self, seed, picks, rerolls, keep):
        e = self.e
        e.reset_heap()
        view = e.alloc(0x800)
        e.set_dsptr(0x4FB6, view)
        e.set_dsptr(0x6520, (0, 0))
        e.set_dsb(0x75A1, 0)
        e.set_dsb(0x4FE1, 0)
        e.set_dsb(0x8B89, 0)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        self.picks = list(picks)
        self.answers = ['Y'] * rerolls + ['N', 'Y' if keep else 'N']
        self.questions = 0
        self.saved = None
        e.call(CREATE)
        out = dict(self.saved or {})
        out['seedAfter'] = e.dsw(SEED) | e.dsw(SEED + 2) << 16
        out['questions'] = self.questions
        return out


def main(argv):
    gamedir, out = argv[1], argv[2]
    o = Oracle(gamedir)
    e = o.e
    rng = random.Random(1301)

    def race_of(pick):  # the race list skips half-orc: position 6 is human (7)
        return 7 if pick == 6 else pick

    def classes(pick):  # DS:3FFA + 14 * race: count, then the class codes
        r = race_of(pick)
        return [e.dsb(0x3FFA + 14 * r + k) for k in range(1, e.dsb(0x3FFA + 14 * r) + 1)]

    def alignments(code):  # DS:41DA + 10 * class: count, then the alignments
        return e.dsb(0x41DA + 10 * code)

    if len(argv) > 3 and argv[3] == 'modify':
        return main_modify(o, out, rng, classes, alignments)
    if len(argv) > 3 and argv[3] in ('train', 'train-debug'):
        return main_train(o, out, rng, classes, alignments, 1 if argv[3] == 'train-debug' else 0)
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
    cases = []
    for race, gender, cls, align, rerolls, keep in plan:
        seed = rng.randrange(1 << 32)
        r = o.run(seed, [race, gender, cls, align], rerolls, keep)
        r.update({'seed': seed, 'picks': [race, gender, cls, align], 'rerolls': rerolls, 'keep': keep})
        cases.append(r)
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, indent=0)
    print('%d cases' % len(cases))


def main_modify(o, out, rng, classes, alignments):
    menu_keys = [(1, 0x4B), (1, 0x4D), (1, 0x47), (1, 0x4F), (1, 0x53), (0, 0x0D), (0, 0x08), (0, ord('E')),
                 (0, 'esc'), (0, ord('X'))]
    cases = []
    while len(cases) < 700:
        race = rng.randrange(1, 7)
        cl = classes(race)
        c = rng.randrange(1, len(cl) + 1)
        made = o.run(rng.randrange(1 << 32), [race, rng.randrange(1, 3), c, rng.randrange(1, alignments(cl[c - 1]) + 1)],
                     0, True)
        rec = bytearray.fromhex(made['record'])
        rec[0xF2:0xF6] = bytes(4)
        k = rng.randrange(12)
        if k == 0:
            struct.pack_into('<i', rec, 0x127, rng.choice([0, 8333, 12500, 25000, 1, 30000]))
        elif k == 1:
            rec[0xE6] = rng.randrange(1, 5)
        keys = []
        for _ in range(rng.randrange(1, 60)):
            if rng.randrange(3) == 0:
                # a run on one key (stepping a value up or down far)
                keys += [rng.choice(menu_keys[:2])] * rng.randrange(2, 25)
            elif rng.randrange(4) == 0:
                keys.append((0, rng.choice(b'abcdefxyzABCDJ 0123-')))
            elif rng.randrange(40) == 0:
                keys.append(rng.choice(menu_keys[7:9]))  # E, Escape: leave putting the old values back
            else:
                keys.append(rng.choice(menu_keys[:7] + menu_keys[9:]))
        keys.append((0, ord('K')))
        try:
            r = o.modify(bytes(rec), keys)
        except RuntimeError as err:
            raise RuntimeError('case %d: %s' % (len(cases), err))
        r.update({'before': bytes(rec).hex(), 'keys': [[x, y] for x, y in keys]})
        cases.append(r)
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, indent=0)
    print('%d cases' % len(cases))


def main_train(o, out, rng, classes, alignments, debug=0):
    halls = [113, 114, 116, 120, 0xFF]
    cases = []
    while len(cases) < 900:
        race = rng.randrange(1, 7)
        cl = classes(race)
        c = rng.randrange(1, len(cl) + 1)
        made = o.run(rng.randrange(1 << 32), [race, rng.randrange(1, 3), c, rng.randrange(1, alignments(cl[c - 1]) + 1)],
                     0, True)
        rec = bytearray.fromhex(made['record'])
        rec[0xF2:0xF6] = bytes(4)
        # XP: around the next levels' (often enough for one or two), sometimes far above or below
        xp = struct.unpack_from('<i', rec, 0x127)[0]
        xp = max(0, int(xp * rng.choice([0.5, 1, 1.5, 2, 2.5, 3, 4, 6, 10, 40])) + rng.randrange(-2000, 2000))
        struct.pack_into('<i', rec, 0x127, xp)
        for k in range(5):
            struct.pack_into('<H', rec, 0xFB + 2 * k, rng.choice([0, 0, rng.randrange(50), rng.randrange(1000),
                                                                  rng.randrange(65536)]))
        if rng.randrange(6) == 0:
            rec[0xE7] = rng.randrange(1, 4)
            rec[0xE8] = rng.randrange(0, 30)
        if rng.randrange(15) == 0:
            rec[0x195] = rng.randrange(1, 9)
        hall = rng.choice(halls) if rng.randrange(5) else rng.randrange(256)
        free = 1 if rng.randrange(10) == 0 else 0
        answer = 'Y' if rng.randrange(6) else 'N'
        choices = ([0] if rng.randrange(4) == 0 else []) + [rng.randrange(256) for _ in range(3)]
        seed = rng.randrange(1 << 32)
        # a choice is a position in the list the routine logs: map it to a spell id there
        o.choices = []
        r = o.train(bytes(rec), seed, hall, free, answer, [], debug)
        if r['lists'] and r['lists'][0]:
            lst = r['lists'][0]
            picks = [0 if ch == 0 else lst[ch % len(lst)] for ch in choices]
            r = o.train(bytes(rec), seed, hall, free, answer, picks, debug)
        else:
            picks = []
        r.update({'before': bytes(rec).hex(), 'seed': seed, 'hall': hall, 'free': free, 'answer': answer,
                  'choices': picks, 'debug': debug})
        cases.append(r)
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, indent=0)
    print('%d cases' % len(cases))


if __name__ == '__main__':
    main(sys.argv)
