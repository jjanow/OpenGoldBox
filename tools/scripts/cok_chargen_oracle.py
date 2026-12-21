#!/usr/bin/env python3
"""Champions of Krynn v1.2: the start menu's Create tpov_00a4:06dd (OVR 0x208E6) and Modify tpov_00a4:28fa
(OVR 0x22B03), run by the program itself (por_emu.py, unicorn), for GoldBox.Core's CokCharacterCreation /
CokCharacterModify (CokCreateProgramTests; docs/re/cok-party.md "Create", "Modify").

Usage (``python3 -P -E``; needs unicorn 2.x; the game files are untrusted data):
    cok_chargen_oracle.py GAMEDIR OUT.json            Create
    cok_chargen_oracle.py GAMEDIR OUT.json modify     Modify

Create: each case starts from a set RandSeed (DS:43AE) and answers the lists (race, gender, class, then the deity
list when the class has a cleric level and the race is not 3 / 4, then the alignment; 1-based positions) through the
list menu tpov_00fd:1368 (its position is the var word at [sp+0x24]; it answers 'S'), the yes / no tpov_00fd:177f
("Y" = roll again a number of times, then "N", then the save question Y or N). The name prompt root:5949 answers
ORACLE; the icon editor :408b is trapped. The roster writer tpov_009e:0bed records the 409-byte record, the effect
list (far pointer +0xE3, 9-byte nodes, next at +5) and the item list (+0x143, 0x3F-byte nodes, next at +0x2A).
Runs as it is: the record set-up, the effect add tpov_00db:1285, the class routines tpov_00f7:0722 / 08a6 / 0b9f /
0eab, the dice tpov_00db:1216, the HP routine :4b3a, Train :4d9e (DS:4B58 = 1, the hall byte 0xFF) and its class
recalculation, the colours :3c61 and the knight's gear :5534. Trapped: GetMem / FreeMem (root:a69f / a6b4, a private
arena), the list builders tpov_00fd:17ee / 000f / 18a1, the text and window output and the stat page's drawing.
Modify: records made by Create here, then a key sequence (see main_modify). Nothing from the game is stored: the
output holds only records the program computed.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC = 0x199
U009E, U00A4, U00A8, U00E6, U00FD = 0x1D6DB, 0x20209, 0x26D6B, 0x365A6, 0x3AE3F
CREATE, MODIFY = U00A4 + 0x06DD, U00A4 + 0x28FA
SEED, CUR, AREA, CREATING, DEBUG, NOTHING = 0x43AE, 0x6096, 0x4B2C, 0x4B58, 0x7140, 0x713F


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
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        e.trap_start(0, 0xA69F, self._getmem)
        e.trap_start(0, 0xA6B4, Emu.ret(6))
        # list builders: a window record (0x2E bytes) the routine only fills with text
        e.trap_ovr(U00FD + 0x17EE, self._newlist)
        e.trap_ovr(U00FD + 0x000F, self._entry)
        e.trap_ovr(U00FD + 0x18A1, Emu.ret(4))
        e.trap_ovr(U00FD + 0x1368, self._list)
        e.trap_ovr(U00FD + 0x177F, self._yesno)
        e.trap_start(0, 0x5949, self._readstr)
        e.trap_ovr(U00A4 + 0x408B, Emu.ret(0))
        e.trap_ovr(U009E + 0x0BED, self._roster)
        # drawing
        e.trap_start(0, 0x5563, Emu.ret(12))
        e.trap_start(0, 0x1A66, Emu.ret(8))
        e.trap_start(0, 0x1280, Emu.ret(2))
        e.trap_start(0, 0x187C, Emu.ret(0))
        e.trap_start(0, 0x5D01, Emu.ret(8))
        e.trap_ovr(U00E6 + 0x199D, Emu.ret(10))
        e.trap_ovr(U00A8 + 0x00A3, Emu.ret(0))
        e.trap_ovr(U00A8 + 0x0B50, Emu.ret(4))
        e.trap_ovr(U00A8 + 0x0667, Emu.ret(0))
        e.trap_ovr(U00E6 + 0x0A0D, Emu.ret(10))
        e.trap_ovr(U00E6 + 0x0984, Emu.ret(6))
        self.log = []

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _newlist(self, e):
        # tpov_00fd:17ee(var list: pointer, count): a fresh 0x2E-byte head
        # Pascal pushes left to right, so the first parameter sits on top: list pointer at sp+4, count at sp+8
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 4, 4))
        p = e.alloc(0x2E)
        e.wb(seg * 16 + off, struct.pack('<HH', p[1], p[0]))
        e.pop_ret(6)

    def _entry(self, e):
        # tpov_00fd:000f(list, k): the k-th entry: the head itself serves (text only)
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 4, 4))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(6, off)

    def _list(self, e):
        # (var entry, var position, ...): the position pointer at sp+8
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 8, 4))
        if not self.picks:
            raise RuntimeError('picks used up')
        p = self.picks.pop(0)
        ro, rs = struct.unpack('<HH', e.rb(e.stack(), 4))
        self.log.append(['list', p, '%04x:%04x' % (rs, ro)])
        e.wb(seg * 16 + off, struct.pack('<H', p))
        e.pop_ret(0x28, ord('S'))

    def _yesno(self, e):
        a = self.answers.pop(0)
        self.log.append(['yesno', a])
        e.pop_ret(0xA, ord(a))

    def _readstr(self, e):
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 4 + 0xA, 4))
        name = b'ORACLE'
        e.wb(seg * 16 + off, bytes([len(name)]) + name)
        e.pop_ret(0xA)

    def _chain(self, ptr, size, nxt):
        out = []
        off, seg = ptr
        while (off or seg) and len(out) < 32:
            node = e_rb(self.e, seg * 16 + off, size)
            out.append(node[:nxt].hex() if size == 9 else node.hex())
            off, seg = struct.unpack('<HH', node[nxt:nxt + 4])
        return out

    def _roster(self, e):
        # roster writer: the stem pointer sits at sp+4, the record far pointer below it at sp+8
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 8, 4))
        rec = e.rb(seg * 16 + off, REC)
        effects = self._chain(struct.unpack('<HH', rec[0xE3:0xE7]), 9, 5)
        items = self._chain(struct.unpack('<HH', rec[0x143:0x147]), 0x3F, 0x2A)
        self.saved = {'record': rec.hex(), 'effects': effects, 'items': items}
        e.pop_ret(8)

    def run(self, seed, picks, rerolls, keep):
        e = self.e
        e.reset_heap()
        area = e.alloc(0x800)
        e.set_dsptr(AREA, area)
        e.wb(area[0] * 16 + 0x550, struct.pack('<H', 0x1234))
        e.set_dsptr(CUR, (0, 0))
        e.set_dsb(DEBUG, 0)
        e.set_dsb(CREATING, 0)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        self.picks = list(picks)
        self.answers = ['Y'] * rerolls + ['N', 'Y' if keep else 'N']
        self.saved = None
        self.log = []
        e.call(CREATE)
        if self.picks or self.answers:
            raise RuntimeError('unused picks %r answers %r' % (self.picks, self.answers))
        out = dict(self.saved or {})
        out['seedAfter'] = e.dsw(SEED) | e.dsw(SEED + 2) << 16
        out['log'] = self.log
        out['hallAfter'] = struct.unpack('<H', e.rb(area[0] * 16 + 0x550, 2))[0]
        return out


def e_rb(e, lin, n):
    return e.rb(lin, n)


def main(argv):
    gamedir, out = argv[1], argv[2]
    o = Oracle(gamedir)
    e = o.e
    rng = random.Random(1201)
    mode = argv[3] if len(argv) > 3 else 'create'
    n = int(argv[4]) if len(argv) > 4 else 400

    def classes(race):  # DS:3A50 + 15 * race: count, then the class codes
        return [e.dsb(0x3A50 + 15 * race + k) for k in range(1, e.dsb(0x3A50 + 15 * race) + 1)]

    cases = []
    while len(cases) < n:
        race = rng.randrange(7)
        cl = classes(race)
        if not cl:
            continue
        c = rng.randrange(1, len(cl) + 1)
        code = cl[c - 1]
        # deity (cleric level, race not 3 / 4) then alignment: generous positions, clipped by the oracle
        picks = [race + 1, rng.randrange(1, 3), c]
        mask = 0xFF
        if code in (0, 8, 9, 10, 11, 12):
            deity = 6 if race in (3, 4) else rng.randrange(1, 8)
            picks.append(1 if race in (3, 4) else deity)
            mask = 0x15 if deity <= 4 else 0x2E
        # the alignment list: the bits 0..5 of DS:3C45[class] & the deity's mask
        count = sum(1 for b in range(6) if (e.dsb(0x3C45 + code) & mask) >> b & 1)
        if count == 0:
            continue
        picks.append(rng.randrange(1, count + 1))
        seed = rng.randrange(1 << 32)
        rerolls = rng.randrange(3)
        keep = rng.randrange(8) != 0
        try:
            r = o.run(seed, picks, rerolls, keep)
        except RuntimeError as err:
            raise RuntimeError('case %d %r: %s' % (len(cases), picks, err))
        r.update({'seed': seed, 'picks': picks, 'rerolls': rerolls, 'keep': keep})
        cases.append(r)
    with open(out, 'w') as f:
        # the tables the routines read (dice DS:0B6E-0B89; names DS:0F5A-12FF; class, race, age and ability tables
        # DS:3882-423F), dumped as the program holds them
        json.dump({'source': 'cok_chargen_oracle.py', 'dice_base': 0xB6E, 'dice': e.rb(e.ds(0xB6E), 0x1C).hex(),
                   'ds_base': 0xB00, 'ds': e.rb(e.ds(0xB00), 0x3800).hex(), 'cases': cases}, f, separators=(',', ':'))
    print('%d cases' % len(cases))


if __name__ == '__main__':
    main(sys.argv)
