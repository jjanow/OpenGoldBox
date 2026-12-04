#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the after-combat step (overlay unit tpov_0045) run by the program itself (por_emu.py,
unicorn) on made-up records, for GoldBox.Core's CotabAfterCombatProgramTests (docs/re/cotab-after-combat.md).

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_after_oracle.py GAMEDIR OUT.json [N]
    cotab_after_oracle.py --divzero GAMEDIR      (the share's division by 0: the program halts, run-time error 200)

Root: tpov_0045:17a2 (GAME.OVR 0x741F) on a list of 1-6 party members (combat record +0x13 = 0) and 0-6 monsters
(+0x13 = 1, some hostile party members too), 0x1A6-byte records with statuses, in-play bytes, NPC bytes, classes and
current abilities, coins, experience fields, items (0x3F bytes, next +0x2A) and effects (9 bytes, next +5); the coin
pool DS:6F8A, the treasure list DS:6FA6 (DS:6528, the last thrown item, sometimes in it), DS:8B70 (duel), DS:4FD5
(demo), DS:8B72 (the share left from before), DS:6520 (current) and the area cells $7EC7, $7EC8, $7EE3, $7EE6, $7F3E,
$7F70-$7F72 ([DS:4FB6] + 0x58E ...). Run for real: the results :0556, the share :0037, the award :036a, the removal
:13c7, the NPC share :150e, the summary :0abc, the creature removal tpov_00a7:3a25, the effect removal tpov_00e3:010a.
The NPC share's lines are logged with the his / her constant they carry. Trapped and logged: the stat recalculation tpov_00ed:0c20, the item naming tpov_00ed:0466, the effect handler
tpov_00e3:00c7, the icon free tpov_012a:0156, the record free tpov_00a7:003c, the loot menu :10c3 (the treasure list
and pool it sees), the text routines root:5029 / 5178 / 561a (the 5029 lines of the summary by their GAME.OVR offset),
the window root:1330 and the menu routine tpov_0104:03d8, Str's value in the summary (root:a700, the share shown);
GetMem / FreeMem from a private arena. Out: the list left (input indices), every record left and its effects, the pool,
the treasure list, the cells, DS:4FE0 / 4804 / 4805 / 8B71 / 8B72 / 8B76 / 4FD3 / 4FE2, current, the log, RandSeed.
The records are made up here; the output goes in tests/fixtures-private/cotab.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_AX, UC_X86_REG_DX  # noqa: E402

REC, COMBAT, ITEM, EFFECT = 0x1A6, 0x16, 0x3F, 9
ROOT = 0x741F                         # tpov_0045:17a2
LOOT = 0x6D40                         # tpov_0045:10c3
UNIT = (0x5C7D, 0x75F4)               # tpov_0045 in GAME.OVR
RECALC, NAMING, HANDLER = 0x382C5, 0x37B0B, 0x350E9
ICON_FREE, RECORD_FREE, MENU, ABILITY = 0x41593, 0x20023, 0x3C465, 0x368FB
GETMEM, FREEMEM = 0x91AF, 0x91C4
TEXT, WINDOW, LINE, LINE2, STR = 0x5029, 0x1330, 0x5178, 0x561A, 0xA700
SEED = 0x47F0
HEAD, CURRENT, POOL, TREASURE, THROWN = 0x6524, 0x6520, 0x6F8A, 0x6FA6, 0x6528
CELLS = {'7EC7': 0x58E, '7EC8': 0x590, '7EE3': 0x5C6, '7EE6': 0x5CC, '7F3E': 0x67C,
         '7F70': 0x6E0, '7F71': 0x6E2, '7F72': 0x6E4}
ENDED = [0x03, 0x0B, 0x0D, 0x15, 0x17, 0x1B, 0x23, 0x28, 0x33, 0x34, 0x35, 0x3A, 0x5B, 0x88, 0x89, 0x8B, 0x8E, 0x90, 0x1F]


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else b'\0\0\0\0'


def rdptr(b, off):
    o, s = struct.unpack_from('<HH', b, off)
    return (s, o)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            self.ovr = f.read()
        self.e = e = Emu(exe, self.ovr)
        self.log = []
        self.ptrs = []
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_start(0, FREEMEM, Emu.ret(6))
        e.trap_start(0, WINDOW, lambda em: (self.log.append(['window']), em.pop_ret(0)))
        e.trap_start(0, TEXT, self._text)
        e.trap_start(0, LINE, self._line)
        e.trap_start(0, LINE2, lambda em: (self.log.append(['line2', self._caller()]), em.pop_ret(8)))
        e.trap_start(0, STR, self._str)  # logged, then runs
        e.trap_ovr(MENU, lambda em: (self.log.append(['menu', self._caller()]), em.pop_ret(22, 0)))
        e.trap_ovr(RECALC, lambda em: (self.log.append(['recalc', self.index((em.arg(2), em.arg(0)))]), em.pop_ret(4)))
        e.trap_ovr(NAMING, Emu.ret(16))
        e.trap_ovr(HANDLER, self._handler)
        e.trap_ovr(ICON_FREE, Emu.ret(2))
        e.trap_ovr(RECORD_FREE, Emu.ret(4))
        e.trap_ovr(ABILITY, lambda em: (self.log.append(['ability', em.arg(4) & 0xFF]), em.pop_ret(6)))
        e.trap_ovr(LOOT, self._loot)

    def _caller(self):
        ip, cs = struct.unpack('<HH', self.e.rb(self.e.stack(), 2 * 2))
        return ip

    def _getmem(self, em):
        n = em.arg(0)
        p = em.alloc(n)
        em.uc.reg_write(UC_X86_REG_DX, p[0])
        em.pop_ret(2, p[1])

    def _text(self, em):
        # root:5029(s far, b, b, b, b): the string's GAME.OVR offset when it is one of the unit's constants (the far
        # pointer is the last argument pushed, so it is the first word above the return address)
        off, seg = em.arg(0), em.arg(2)
        s = em.rb(seg * 16 + off, 1)
        s = em.rb(seg * 16 + off, 1 + s[0])
        at = self.ovr.find(s, UNIT[0], UNIT[1]) if len(s) > 1 else -1
        self.log.append(['text', at])
        em.pop_ret(12)

    def _line(self, em):
        # root:5178(s far, ...): for the NPC share's line, which of :150e's two middle constants (CS:14DA, by +0x119 = 0,
        # or CS:14E6) the built string carries: 'm' / 'f' ('' for any other line)
        off, seg = em.arg(0), em.arg(2)
        n = em.rb(seg * 16 + off, 1)[0]
        s = em.rb(seg * 16 + off + 1, n)
        his, her = (self.ovr[UNIT[0] + o + 1:UNIT[0] + o + 1 + self.ovr[UNIT[0] + o]] for o in (0x14DA, 0x14E6))
        mid = self.ovr[UNIT[0] + 0x14C9:UNIT[0] + 0x14C9 + self.ovr[UNIT[0] + 0x14C8]]
        sex = 'm' if mid + his in s else 'f' if mid + her in s else ''
        self.log.append(['line', self._caller(), sex])
        em.pop_ret(18)

    def _str(self, em):
        v = em.arg(8) | em.arg(10) << 16
        self.log.append(['shown', v - (1 << 32) if v >= 1 << 31 else v])

    def _handler(self, em):
        # tpov_00e3:00c7: words above the return address 1, node (off, seg), creature (off, seg), id
        self.log.append(['handler', em.arg(10) & 0xFF, self.index((em.arg(8), em.arg(6)))])
        em.pop_ret(12)

    def index(self, p):
        return self.ptrs.index(p) if p in self.ptrs else -1

    def treasure(self):
        e = self.e
        out = []
        p = e.dsptr(TREASURE)
        while p != (0, 0) and len(out) < 80:
            b = e.rb(lin(p), ITEM)
            out.append(b.hex())
            p = rdptr(b, 0x2A)
        return out

    def _loot(self, em):
        self.log.append(['loot', self.treasure(), list(struct.unpack('<7I', em.rb(em.ds(POOL), 28)))])
        em.pop_ret(0)

    def seed(self):
        return self.e.dsw(SEED) | self.e.dsw(SEED + 2) << 16


def item(rnd):
    b = bytearray(rnd.randrange(256) for _ in range(ITEM))
    b[0x32] = rnd.choice([0, 0, 1, 2, 3, 0xFF, 0x85, 81, 82, 100, 127])  # 82 and up: 400 x plus passes 32767
    b[0x34] = rnd.choice([0, 1])
    return b


def effect(rnd):
    b = bytearray(rnd.randrange(256) for _ in range(EFFECT))
    b[0] = rnd.choice(ENDED + ENDED + [0x0C, 0x0E, 0x26, 0x92, 0x05, 0x19, 0x40, 0x7F])
    b[4] = rnd.choice([0, 0, 1, 2])
    return b


def creature(rnd, mon):
    r = bytearray(rnd.randrange(256) for _ in range(REC))
    r[0] &= 0x0F  # the name's length: a name of up to 15 (a long one cuts the NPC share's line short)
    r[0x197] = (1 if rnd.random() < 0.9 else 0) if mon else (1 if rnd.random() < 0.08 else 0)
    r[0x195] = rnd.choice([0, 0, 0, 1, 3, 4, 5, 6, 7, 8] if not mon else [0, 0, 1, 3, 4, 5, 6, 6, 6])
    r[0x196] = 1 if r[0x195] in (0, 1) and rnd.random() < 0.9 else rnd.choice([0, 0, 1, 2])
    r[0x1A4] = rnd.choice([0, 0, 1, 7, 200])
    r[0xF7] = rnd.choice([0, 0, 0, 0x80, 0xB3]) if not mon else rnd.choice([0, 0x80])
    r[0xF8] = rnd.randrange(16)
    r[0x119] = rnd.choice([0, 1])
    r[0x75] = rnd.choice(list(range(18)) + [0x80, 0xFF, 7])
    for a in (0x11, 0x13, 0x15, 0x17):
        r[a] = rnd.choice([15, 16, 18, 3, 25])
    r[0xE5] = rnd.choice([1, 5, 12, 0x90])
    for k in range(7):
        struct.pack_into('<H', r, 0xFB + 2 * k, rnd.choice([0, 0, 0, 5, 100, 3000, 0xFFFF]))
    struct.pack_into('<I', r, 0x127, rnd.choice([0, 15, 300, 7000, 0xFFFFFFF0]))
    struct.pack_into('<H', r, 0x13C, rnd.choice([0, 10, 650, 9000, 0xFFFF]))
    r[0x12C] = rnd.choice([0, 3, 40, 255])
    r[0x13E] = rnd.choice([0, 1, 5, 200])
    return r


def chain(e, blobs, nextoff):
    """Write blobs as a list (each its own arena block), returns the pointers (first = head)."""
    ptrs = [e.alloc(len(b)) for b in blobs]
    for i, b in enumerate(blobs):
        b = bytearray(b)
        b[nextoff:nextoff + 4] = ptrb(ptrs[i + 1] if i + 1 < len(ptrs) else None)
        e.wb(lin(ptrs[i]), b)
    return ptrs


def read_chain(e, head, size, nextoff, limit=80):
    out = []
    p = head
    while p != (0, 0) and len(out) < limit:
        b = e.rb(lin(p), size)
        out.append(b)
        p = rdptr(b, nextoff)
    return out


def case(o, rnd, divzero=False):
    e = o.e
    e.reset_heap()
    o.log = []
    party = rnd.randint(1, 6)
    monsters = rnd.choice([0, 0, 1, 2, 3, 4, 6])
    recs, notparty, items, effects = [], [], [], []
    for j in range(party + monsters):
        mon = j >= party
        recs.append(creature(rnd, mon))
        notparty.append(1 if mon else 0)
        items.append([item(rnd) for _ in range(rnd.choice([0, 0, 1, 2, 4]))])
        effects.append([effect(rnd) for _ in range(rnd.choice([0, 0, 1, 3, 6]) if not mon else rnd.choice([0, 1]))])
    if divzero:  # every member animated (won, yet all out of play): $7F3E - DS:8B71 = 0
        for r in recs[:party]:
            r[0x195] = 1
    # a fight that ended by the no-attack limit: both sides standing
    elif rnd.random() < 0.15:
        for j, r in enumerate(recs):
            r[0x195], r[0x196] = 0, 1
    ptrs = [e.alloc(REC) for _ in recs]
    o.ptrs = ptrs
    for j, r in enumerate(recs):
        cb = e.alloc(COMBAT)
        e.wb(lin(cb), bytes(0x13) + bytes([notparty[j]]) + bytes(2))
        r[0x189:0x18D] = ptrb(ptrs[j + 1] if j + 1 < len(ptrs) else None)
        r[0x18D:0x191] = ptrb(cb)
        ip = chain(e, items[j], 0x2A)
        r[0x14D:0x151] = ptrb(ip[0] if ip else None)
        r[0x14C] = len(ip)
        ep = chain(e, effects[j], 5)
        r[0xF2:0xF6] = ptrb(ep[0] if ep else None)
        e.wb(lin(ptrs[j]), r)
    e.set_dsptr(HEAD, ptrs[0])
    cur0 = rnd.randrange(len(ptrs))
    e.set_dsptr(CURRENT, ptrs[cur0])
    zone = e.alloc(0x800)
    e.set_dsptr(0x4FB6, zone)
    cells = {k: rnd.choice([0, 0, 0x55]) for k in CELLS}
    cells['7EE3'] = rnd.choice([0, 0, 1, 2])
    cells['7EE6'] = rnd.choice([0, 0, 0, 1, 2])
    out_of_play = sum(1 for r in recs[:party] if r[0x196] == 0 or r[0x195] == 1)
    size = party + rnd.choice([0, 0, 1, -1])
    if divzero:
        size = party
        cells['7EE6'] = 0
    elif (size - out_of_play) & 0xFFFF == 0:
        size += 1  # the share divides by $7F3E minus the members out of play (0: run-time error 200)
    cells['7F3E'] = size & 0xFFFF
    for k, v in cells.items():
        e.wb(lin(zone) + CELLS[k], struct.pack('<H', v))
    pool = [rnd.choice([0, 0, 0, 7, 1000, 0x7FFFFFF0, 0xFFFFFFF0]) for _ in range(7)]
    e.wb(e.ds(POOL), struct.pack('<7I', *pool))
    treasure = [item(rnd) for _ in range(rnd.choice([0, 0, 1, 3]))]
    tp = chain(e, treasure, 0x2A)
    e.set_dsptr(TREASURE, tp[0] if tp else (0, 0))
    thrown = rnd.randrange(len(tp)) if tp and rnd.random() < 0.4 else -1
    e.set_dsptr(THROWN, tp[thrown] if thrown >= 0 else (0, 0))
    duel = 1 if rnd.random() < 0.12 and not divzero else 0
    demo = 1 if rnd.random() < 0.06 and not divzero else 0
    e.set_dsb(0x8B70, duel)
    e.set_dsb(0x4FD5, demo)
    share0 = rnd.choice([0, 0, 77, 123456])
    e.wb(e.ds(0x8B72), struct.pack('<I', share0))
    for a in (0x4FE0, 0x4804, 0x4805, 0x8B71, 0x8B76, 0x4FE2, 0x4FD3):
        e.set_dsb(a, rnd.choice([0, 1, 5]))
    ds0 = {('%04X' % a): e.dsb(a) for a in (0x4FE0, 0x4804, 0x4805, 0x8B71, 0x8B76, 0x4FE2, 0x4FD3)}
    seed = rnd.getrandbits(32)
    e.set_dsw(SEED, seed & 0xFFFF)
    e.set_dsw(SEED + 2, seed >> 16)
    e.call(ROOT)
    left = []
    p = e.dsptr(HEAD)
    while p != (0, 0) and len(left) < 20:
        left.append(o.index(p))
        p = rdptr(e.rb(lin(p), REC), 0x189)
    after, effects_after = [], []
    for j in left:
        b = e.rb(lin(ptrs[j]), REC)
        after.append(b.hex())
        effects_after.append([x.hex() for x in read_chain(e, rdptr(b, 0xF2), EFFECT, 5)])
    return {'records': [bytes(r).hex() for r in recs], 'notParty': notparty,
            'items': [[bytes(x).hex() for x in it] for it in items],
            'effects': [[bytes(x).hex() for x in ef] for ef in effects],
            'cells': cells, 'duel': duel, 'demo': demo, 'pool': pool, 'treasure': [bytes(t).hex() for t in treasure],
            'thrown': thrown, 'share': share0, 'currentBefore': cur0, 'dsBefore': ds0, 'seed': seed,
            'left': left, 'after': after, 'effectsAfter': effects_after,
            'current': o.index(e.dsptr(CURRENT)),
            'poolAfter': list(struct.unpack('<7I', e.rb(e.ds(POOL), 28))),
            'treasureAfter': o.treasure(),
            'cellsAfter': {k: struct.unpack('<H', e.rb(lin(zone) + v, 2))[0] for k, v in CELLS.items()},
            'ds': {('%04X' % a): e.dsb(a) for a in (0x4FE0, 0x4804, 0x4805, 0x8B71, 0x8B76, 0x4FE2, 0x4FD3)},
            'shareAfter': struct.unpack('<i', e.rb(e.ds(0x8B72), 4))[0],
            'log': o.log, 'seedAfter': o.seed()}


def divzero(gamedir):
    """One case with every member animated and $7F3E = the party: the share's long division (tpov_0045:0355, the
    System helper 08F7:0A2D) by 0. The helper tests the divisor itself (08F7:0A32) and goes to RunError with AX = 200
    (08F7:0A95); its Halt restores the interrupt vectors (INT 21h AH = 25h, 08F7:0164), where the emulator stops."""
    o = Oracle(gamedir)
    try:
        case(o, random.Random(0x17A2), divzero=True)
        print('no divide fault')
        return 1
    except RuntimeError as x:
        ax = o.e.uc.reg_read(UC_X86_REG_AX)
        print('%s, AX %04X: %s' % (x, ax, 'Halt after RunError 200' if ax >> 8 == 0x25 else '?'))
        return 0 if ax >> 8 == 0x25 else 1


def main(argv):
    if len(argv) == 3 and argv[1] == '--divzero':
        return divzero(argv[2])
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = Oracle(argv[1])
    n = int(argv[3]) if len(argv) == 4 else 600
    rnd = random.Random(0x17A2)
    out = {'source': 'GAME.OVR / START.EXE v1.3 (Curse) run under unicorn (tools/scripts/cotab_after_oracle.py)',
           'after': [case(o, rnd) for _ in range(n)]}
    with open(argv[2], 'w') as f:
        json.dump(out, f, separators=(',', ':'))
    print('after %d' % len(out['after']))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
