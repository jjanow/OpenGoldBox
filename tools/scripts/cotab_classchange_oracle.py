#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the start menu's entry H, the human's class change tpov_00fe:0eed (OVR 0x3BB4D)
with its qualification test tpov_00fe:0d3e, run by the program itself (por_emu.py, unicorn), for GoldBox.Characters'
CotabClassChange (CotabClassChangeProgramTests; docs/re/cotab-start-menu.md "H").

Usage (run with ``python3 -I``; needs unicorn 2.x and capstone; inputs are untrusted data):
    cotab_classchange_oracle.py GAMEDIR OUT.json

Each case takes a record Create made here (cotab_chargen_oracle.py's Oracle; mostly a human), then changes it: the
six abilities (the permanent bytes 0x10 + 2i and the current ones 0x11 + 2i, now and then unequal), the alignment,
the class level, the level bytes all 0 or another race in a few cases, random memorised spells (0x1E..0x71) and slots,
and an item list of 0..4 nodes (type, readied 0x34, cursed 0x36, special 0x3E) with the readied pointers 0x151 + 4·slot
set as the stat routine tpov_00ed:0c20 leaves them. The base item table DS:5D10 is the folder's ITEMS.

The list menu tpov_0104:0e9f is trapped: it logs the classes offered (the nodes after the heading, matched to the
class names DS:0CB8 + 27·code and written as codes) and answers one of them ('S', the entry pointer set) or 0
(Escape) in one case of ten. The bottom-line message root:579f is logged by its call site (the return offset in
tpov_00fe: one for "does not qualify", one for the change) with its two colour bytes.

Runs as it is: the routine, tpov_00fe:0d3e / 1306 / 1362, the class routines tpov_00fe:03c6 / 0686 / 07fb / 0aea,
the list builder's free tpov_0104:1306. Nothing from the game is stored by this script; the output holds only
records it computed.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cotab_chargen_oracle as cg  # noqa: E402

CHANGE = 0x3BB4D
ITEM = 0x3F
BASE_ITEMS = 0x5D10
CLASS_NAMES = 0x0CB8


class Oracle(cg.Oracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        with open(cg.find(gamedir, 'ITEMS'), 'rb') as f:
            self.base = f.read()[2:2 + 0x810]

    def _message(self, e):
        ip, _cs = struct.unpack('<HH', e.rb(e.stack(), 4))
        # root:579f(text, a, b): the two byte parameters as pushed (b last)
        self.messages.append([ip, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(8)

    def _list(self, e):
        # tpov_0104:0e9f: var entry pointer [sp+4], var position [sp+8], …, the list head (far pointer) [sp+0x12]
        if self.change is None:
            return super()._list(e)
        names = [e.rb(e.ds(CLASS_NAMES + 27 * c), 27) for c in range(18)]
        names = [n[:n[0] + 1] for n in names]
        off, seg = struct.unpack('<HH', e.rb(e.stack() + 0x12, 4))
        nodes = []
        while (off, seg) != (0, 0):
            node = e.rb(seg * 16 + off, 0x2E)
            nodes.append((seg, off, node[:node[0] + 1], node[0x29]))
            off, seg = struct.unpack('<HH', node[0x2A:0x2E])
        offered = [(s, o, names.index(n)) for s, o, n, head in nodes if not head]
        self.offered = [c for _, _, c in offered]
        self.asked += 1
        if self.asked > 3:
            raise RuntimeError('the class list keeps coming back')
        pick = self.change % len(offered) if offered else None
        if pick is None or self.escape:
            self.picked = -1
            e.pop_ret(0x28, 0)
            return
        s, o, c = offered[pick]
        self.picked = c
        poff, pseg = struct.unpack('<HH', e.rb(e.stack() + 4, 4))
        e.wb(pseg * 16 + poff, struct.pack('<HH', o, s))
        e.pop_ret(0x28, ord('S'))

    def change_class(self, rec, items, change, escape):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(BASE_ITEMS), self.base)
        view = e.alloc(0x800)
        e.set_dsptr(0x4FB6, view)
        r = e.alloc(cg.REC)
        rec = bytearray(rec)
        ptrs = []
        for it in items:
            p = e.alloc(ITEM)
            e.wb(p[0] * 16, it)
            ptrs.append(p)
        for k, p in enumerate(ptrs):
            nxt = ptrs[k + 1] if k + 1 < len(ptrs) else (0, 0)
            e.wb(p[0] * 16 + 0x2A, struct.pack('<HH', nxt[1], nxt[0]))
        head = ptrs[0] if ptrs else (0, 0)
        struct.pack_into('<HH', rec, 0x14D, head[1], head[0])
        # the readied pointers as tpov_00ed:0c20 leaves them (Core's CotabPorImport.Equipment)
        slots = [(0, 0)] * 13
        for it, p in zip(items, ptrs):
            if not it[0x34]:
                continue
            s = self.base[16 * it[0x2E]]
            if s <= 8:
                slots[s] = p
            elif s == 9:
                if slots[9] == (0, 0):
                    slots[9] = p
                elif slots[10] == (0, 0):
                    slots[10] = p
            if it[0x2E] == 0x49:
                slots[11] = p
            if it[0x2E] == 0x1C:
                slots[12] = p
        for k, p in enumerate(slots):
            struct.pack_into('<HH', rec, 0x151 + 4 * k, p[1], p[0])
        e.wb(r[0] * 16, rec)
        e.set_dsptr(0x6520, r)
        self.change, self.escape = change, escape
        self.offered, self.picked, self.asked = [], None, 0
        self.messages = []
        e.call(CHANGE, (r[0], r[1]))
        self.change = None
        return {'before': bytes(rec).hex(), 'items': [bytes(it).hex() for it in items], 'offered': self.offered,
                'picked': self.picked, 'messages': self.messages, 'after': e.rb(r[0] * 16, cg.REC).hex(),
                'readied': [e.rb(p[0] * 16 + 0x34, 1)[0] for p in ptrs]}


def main(argv):
    gamedir, out = argv[1], argv[2]
    o = Oracle(gamedir)
    o.change = None
    e = o.e
    rng = random.Random(1989)

    def classes(race):
        return [e.dsb(0x3FFA + 14 * race + k) for k in range(1, e.dsb(0x3FFA + 14 * race) + 1)]

    cases = []
    while len(cases) < 900:
        n = len(cases)
        pick = 6 if n % 9 else rng.randrange(1, 6)  # the race list's position 6 is human (7)
        cl = classes(7 if pick == 6 else pick)
        c = rng.randrange(1, len(cl) + 1)
        made = o.run(rng.randrange(1 << 32), [pick, rng.randrange(1, 3), c, rng.randrange(1, e.dsb(0x41DA + 10 * cl[c - 1]) + 1)],
                     0, True)
        rec = bytearray.fromhex(made['record'])
        rec[0xF2:0xF6] = bytes(4)
        for a in range(6):
            v = rng.choice([9, 12, 14, 15, 15, 16, 16, 17, 17, 17, 18, 18, 18, 18])
            rec[0x10 + 2 * a] = v
            rec[0x11 + 2 * a] = v if rng.randrange(12) else rng.choice([9, 14, 15, 16, 17, 18])
        if rng.randrange(4) == 0:
            rec[0x11B] = rng.randrange(9)
        held = [k for k in range(8) if rec[0x109 + k]]
        if held and rng.randrange(3):
            lvl = rng.randrange(1, 10)
            rec[0x109 + held[0]] = lvl
            rec[0xE5] = max(lvl, max(rec[0x109 + k] for k in held))
        if n % 31 == 7:
            rec[0x109:0x111] = bytes(8)
        if n % 23 == 5:
            rec[0x111 + rng.randrange(8)] = rng.randrange(1, 9)  # an old class already (the menu does not offer H)
            rec[0xE6] = rng.randrange(0, 9)
        for k in range(0x1E, 0x72):
            rec[k] = rng.randrange(1, 100) if rng.randrange(6) == 0 else 0
        for k in range(0x12D, 0x13C):
            rec[k] = rng.randrange(0, 5)
        struct.pack_into('<i', rec, 0x127, rng.randrange(0, 400000))
        items = []
        for _ in range(rng.choice([0, 0, 1, 2, 3, 4])):
            it = bytearray(ITEM)
            it[0x2E] = rng.randrange(0, 0x80)
            it[0x34] = 1 if rng.randrange(3) else 0
            it[0x36] = 1 if rng.randrange(5) == 0 else 0
            it[0x3E] = rng.choice([0, 0, 0, 0, 0, 0x81, 0x86, 0x8B, 0x82, 0x01, 0x8A])
            items.append(it)
        try:
            r = o.change_class(rec, items, rng.randrange(64), rng.randrange(10) == 0)
        except RuntimeError as err:
            raise RuntimeError('case %d: %s' % (n, err))
        cases.append(r)
    with open(out, 'w') as f:
        json.dump({'cases': cases}, f, indent=0)
    print('%d cases: %d changed, %d not qualified, %d escaped' % (
        len(cases), sum(1 for c in cases if c['picked'] is not None and c['picked'] >= 0),
        sum(1 for c in cases if c['picked'] is None), sum(1 for c in cases if c['picked'] == -1)))


if __name__ == '__main__':
    main(sys.argv)
