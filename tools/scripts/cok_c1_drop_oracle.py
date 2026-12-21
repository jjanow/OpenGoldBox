#!/usr/bin/env python3
"""Champions of Krynn v1.2: the spent-ammunition part of the attack tpov_0088:1a45 run by the program itself
(por_emu.py, unicorn) on made-up records, for GoldBox.Core's CokDropProgramTests (s222 lane C1).

Usage: python3 -P -E cok_c1_drop_oracle.py GAMEDIR OUT.json [COUNT]   (needs unicorn 2.x; inputs are untrusted data)

tpov_0088:1a45(var done, ammo, behind, defender, attacker) is called with the attack body :1579 trapped (does
nothing), the display (tpov_0116:06ef in view = 0, :0ad8, tpov_00e6:0af6, the missile :2beb, the delay root:98bc),
the direction tpov_00e6:34e9 (0), the recalculation tpov_00e6:0d20 (logged) and the attacks-left test :2964 trapped.
What runs for real: the type-0x43 gate tpov_00e6:3086 (readied weapon rec 0x147), the count 0x39 less DS:7195, the
throwable test :30bd, the copy into the treasure list DS:6B28 after the last thrown item DS:60A2 and the removal
tpov_00e6:1697 from the attacker's item list rec 0x143 (63-byte items linked at +0x2A, type +0x2E, readied +0x34).
Out per case: the ammunition's count after, the attacker's list and the treasure list as input indices ("c" for the
new copy, its bytes given), DS:60A2 as an index ("c", "x" for the outside item, -1 nil), the log.
The seed is fixed. Nothing from the game is stored: inputs are random, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC, COMBAT, ITEM = 0x199, 0x20, 0x3F
U0088, U0116, U00E6 = 0x14D6A, 0x3F310, 0x365A6
ATTACK, BODY, MISSILE = U0088 + 0x1A45, U0088 + 0x1579, U0088 + 0x2BEB
IN_VIEW, ICON = U0116 + 0x06EF, U0116 + 0x0AD8
PANEL, DIRECTION, RECALC, LEFT = U00E6 + 0x0AF6, U00E6 + 0x34E9, U00E6 + 0x0D20, U00E6 + 0x2964
DELAY = (0, 0x98BC)
ITEMS, MADE, TREASURE, LAST = 0x5886, 0x7195, 0x6B28, 0x60A2


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        self.log = []
        e.trap_ovr(BODY, Emu.ret(18))
        with open(find(gamedir, 'ITEMS'), 'rb') as f:
            self.table = f.read()[2:]  # the ITEMS file past its two-byte header, as the game loads it to DS:5886
        e.wb(e.ds(ITEMS), self.table)
        e.trap_ovr(MISSILE, Emu.ret(12))
        e.trap_ovr(IN_VIEW, Emu.ret(6, 0))
        e.trap_ovr(ICON, Emu.ret(10))
        e.trap_ovr(PANEL, Emu.ret(4))
        e.trap_ovr(DIRECTION, Emu.ret(8, 0))
        e.trap_ovr(RECALC, self._recalc)
        e.trap_ovr(LEFT, Emu.ret(4, 0))
        e.trap_start(*DELAY, Emu.ret(2))
        e.trap_start(0, 0xA69F, self._getmem)  # System GetMem (int 0x21 otherwise): a block from the private arena
        e.trap_start(0, 0xA6B4, Emu.ret(6))  # System FreeMem: kept (the arena is reset per case)
        self.weapon_types = [t for t in range(len(self.table) // 16) if self.table[16 * t] == 0]
        t = self.table
        self.throwable = [k for k in self.weapon_types if t[16 * k + 12] > 1 and t[16 * k + 14] & 0x14 == 0x14]
        self.other_types = [t for t in range(len(self.table) // 16) if self.table[16 * t] != 0]

    @staticmethod
    def _getmem(em):
        seg, off = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(2, off)

    def _recalc(self, em):
        self.log.append('recalc')
        em.pop_ret(4)

    def chain(self, head):
        out, p = [], head
        while p != (0, 0) and len(out) < 40:
            out.append(p)
            off, seg = struct.unpack('<HH', self.e.rb(lin(p) + 0x2A, 4))
            p = (seg, off)
        return out

    def link(self, ptrs):
        e = self.e
        for k, p in enumerate(ptrs):
            nxt = ptrs[k + 1] if k + 1 < len(ptrs) else (0, 0)
            e.wb(lin(p) + 0x2A, struct.pack('<HH', nxt[1], nxt[0]))

    def item(self, rng, t):
        b = bytearray(rng.randrange(256) for _ in range(ITEM))
        b[0x2E] = t
        b[0x34] = 0
        return b

    def case(self, rng):
        e = self.e
        e.reset_heap()
        self.log = []
        att, dfd = e.alloc(REC), e.alloc(REC)
        for p in (att, dfd):
            r = bytearray(rng.randrange(256) for _ in range(REC))
            cp = e.alloc(COMBAT)
            e.wb(lin(cp), bytes(rng.randrange(256) for _ in range(COMBAT)))
            r[0x183:0x187] = struct.pack('<HH', cp[1], cp[0])
            r[0x18F], r[0x190] = rng.choice([(1, 0), (0, 1), (2, 1)])
            r[0xE3:0xE7] = bytes(4)
            e.wb(lin(p), r)
        n = rng.randint(1, 5)
        items = []
        for _ in range(n):
            t = rng.choice(self.weapon_types + [0x43] * 4 if rng.random() < 0.7 else self.other_types)
            b = self.item(rng, t)
            b[0x39] = rng.choice([0, 1, 1, 2, 3, 5, 0xFF])
            if rng.random() < 0.2:
                b[0x3D] = 0x17
            items.append(b)
        ptrs = [e.alloc(ITEM) for _ in items]
        readied = rng.choice([-1] + [k for k in range(n) if items[k][0x2E] in self.weapon_types or items[k][0x2E] == 0x43])
        if readied >= 0:
            items[readied][0x2E] = rng.choice(self.weapon_types)  # the weapon slot
            if rng.random() < 0.5:
                items[readied][0x2E] = rng.choice(self.throwable)
            if rng.random() < 0.2:
                items[readied][0x2E] = 0x43 if 0x43 in self.weapon_types else items[readied][0x2E]
            items[readied][0x34] = 1
        for p, b in zip(ptrs, items):
            e.wb(lin(p), b)
        self.link(ptrs)
        r = ptrs[readied] if readied >= 0 else (0, 0)
        head = ptrs[0]
        e.wb(lin(att) + 0x143, struct.pack('<HH', head[1], head[0]))
        e.wb(lin(att) + 0x147, struct.pack('<HH', r[1], r[0]))
        ammo = readied if readied >= 0 and rng.random() < 0.5 else rng.randrange(n)
        m = rng.choice([0, 0, 1, 2, 3])
        treasure = [self.item(rng, rng.randrange(256)) for _ in range(m)]
        tptrs = [e.alloc(ITEM) for _ in treasure]
        for p, b in zip(tptrs, treasure):
            e.wb(lin(p), b)
        self.link(tptrs)
        th = tptrs[0] if tptrs else (0, 0)
        e.set_dsptr(TREASURE, th)
        outside = e.alloc(ITEM)
        e.wb(lin(outside), self.item(rng, 1))
        last = rng.choice([-1, 'x'] + list(range(m)))
        lp = (0, 0) if last == -1 else outside if last == 'x' else tptrs[last]
        e.set_dsptr(LAST, lp)
        made = rng.choice([0, 1, 1, 2, 3])
        e.set_dsb(MADE, made)
        done = e.alloc(2)
        a = ptrs[ammo]
        e.call(ATTACK, [att[0], att[1], dfd[0], dfd[1], rng.choice([0, 1]), a[0], a[1], done[0], done[1]])
        names = {p: k for k, p in enumerate(ptrs)}
        tnames = {p: k for k, p in enumerate(tptrs)}
        hp = e.rb(lin(att) + 0x143, 4)
        alist = self.chain((struct.unpack('<H', hp[2:])[0], struct.unpack('<H', hp[:2])[0]))
        tl = e.rb(e.ds(TREASURE), 4)
        tlist = self.chain((struct.unpack('<H', tl[2:])[0], struct.unpack('<H', tl[:2])[0]))
        lb = e.rb(e.ds(LAST), 4)
        lp2 = (struct.unpack('<H', lb[2:])[0], struct.unpack('<H', lb[:2])[0])
        copy = [p for p in tlist if p not in tnames]
        cp = copy[0] if copy else None

        def tname(p):
            return 'c' if p == cp else tnames.get(p, '?')

        return {
            'items': [bytes(b).hex() for b in items], 'readied': readied, 'ammo': ammo,
            'treasure': [bytes(b).hex() for b in treasure], 'last': last, 'made': made,
            'countAfter': e.rb(lin(a) + 0x39)[0],
            'itemsAfter': [names.get(p, '?') for p in alist],
            'treasureAfter': [tname(p) for p in tlist],
            'copy': e.rb(lin(cp), ITEM).hex() if cp else None,
            'lastAfter': -1 if lp2 == (0, 0) else 'x' if lp2 == outside else tname(lp2),
            'log': self.log,
        }


def main():
    gamedir, outp = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 800
    o = Oracle(gamedir)
    rng = random.Random(0xC1D0)
    cases = [o.case(rng) for _ in range(count)]
    with open(outp, 'w') as f:
        json.dump({'program': 'CoK v1.2 GAME.OVR tpov_0088:1a45 (the spent-ammunition part)', 'cases': cases}, f,
                  indent=0)
    print('cases %d, removed %d, copied %d (after the last thrown %d), gated %d' % (
        len(cases), sum(1 for c in cases if c['ammo'] not in c['itemsAfter']),
        sum(1 for c in cases if c['copy']),
        sum(1 for c in cases if c['copy'] and isinstance(c['last'], int) and c['last'] >= 0),
        sum(1 for c in cases if c['readied'] >= 0 and bytes.fromhex(c['items'][c['readied']])[0x2E] == 0x43)))


if __name__ == '__main__':
    main()
