#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the after-combat step tpov_0072:17b8 run by the program itself (por_emu.py,
unicorn) on made-up records, for GoldBox.Core's SotsbAfterCombatProgramTests (docs/re/sotsb-town.md §3).
cotab_after_oracle.py's pattern on SotSB's offsets.

Usage (run with ``python3 -P -E``; needs unicorn 2.x; inputs are untrusted data):
    sotsb_after_oracle.py GAMEDIR OUT.json [N]

Root: tpov_0072:17b8 (GAME.OVR 0x8230) on a list DS:7D3C (next +0x19D) of 1-6 party members (combat record +0x1A1,
+0x13 = 0) and 0-6 monsters (+0x13 = 1; some hostile party members too), 0x1B7-byte records with statuses +0x1A6,
in-play +0x1A7, hostile +0x1A8, the NPC byte +0xFF, class +0x6C, abilities, coins +0x103, experience +0x12C, the
experience fields +0x14E / +0x131 / +0x150, items (0x43 bytes, next +0x2A, some of types 0x37-0x39) and effects (9 bytes,
next +5); the pool DS:87AC, the treasure list DS:87C8 (DS:7D40, the last thrown item, sometimes in it), DS:A4BA
(duel), DS:67E9 (demo), the share DS:A4BC, DS:7D38 (current), the area cells [DS:67CA] + 0x58E ($7EC7), 0x590
($7EC8), 0x5C6 ($7EE3), 0x5CC ($7EE6), 0x67C ($7F3E), 0x6E0-0x6E4 ($7F70-$7F72) and the globals [DS:67C6] + 0x3EA
($4CF5), 0x3F0 ($4CF8). Run for real: the results :0518, the share :0000, the award :032b, the removal :12b1 with the
creature removal tpov_00ef:38a4, the ammunition sweep :13e9, the summary :09d7 (with tpov_013c:105c).
Trapped and logged: the effect removal tpov_0145:00a6 (creature, id), the stat recalculation tpov_0151:2141, the NPC
share :152b (the pool it sees), the loot menu :0fb0 (the treasure list and the pool it sees), the text root:575d (row
and text), the defeat lines root:58b9 / root:5e1d, the key line tpov_016b:03c9. Not logged: the item naming
tpov_0151:0438, the icon free tpov_0195:014e, the record free tpov_00ef:0015, the window root:19d0 (all return).
GetMem / FreeMem from a private arena. Out: the list left (input indices), every record left and its effects, the pool,
the treasure list, the cells, the DS bytes, current, the log, RandSeed.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC, COMBAT, ITEM, EFFECT = 0x1B7, 0x17, 0x43, 9
ROOT, LOOT, NPC = 0x8230, 0x7A28, 0x7FA3
RECALC, NAMING, REMOVE, ICON_FREE, RECORD_FREE, KEYLINE = 0x3A292, 0x38589, 0x35E8E, 0x42CC0, 0x1D5B1, 0x3D59C
GETMEM, FREEMEM, TEXT, WINDOW, LINE, LINE2 = 0xC8F9, 0xC911, 0x575D, 0x19D0, 0x58B9, 0x5E1D
SEED, HEAD, CURRENT, POOL, TREASURE, THROWN = 0x599C, 0x7D3C, 0x7D38, 0x87AC, 0x87C8, 0x7D40
AREA, GLOBALS = 0x67CA, 0x67C6
CELLS = {'7EC7': 0x58E, '7EC8': 0x590, '7EE3': 0x5C6, '7EE6': 0x5CC, '7F3E': 0x67C,
         '7F70': 0x6E0, '7F71': 0x6E2, '7F72': 0x6E4}
GCELLS = {'4CF5': 0x3EA, '4CF8': 0x3F0}
DSB = (0x59C0, 0x59C1, 0x59C2, 0x59C3, 0xA4BA, 0xA4BB, 0xA4C0, 0x67E9, 0x67F5, 0x67E7, 0x67F8)
ENDED = [0x03, 0x0B, 0x15, 0x17, 0x1B, 0x23, 0x28, 0x1F, 0x33, 0x34, 0x35]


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
        self.log, self.ptrs, self.effects = [], [], []
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_start(0, FREEMEM, Emu.ret(6))
        e.trap_start(0, WINDOW, Emu.ret(2))
        e.trap_start(0, TEXT, self._text)
        e.trap_start(0, LINE, lambda em: (self.log.append(['line']), em.pop_ret(18)))
        e.trap_start(0, LINE2, lambda em: (self.log.append(['line2']), em.pop_ret(8)))
        e.trap_ovr(KEYLINE, lambda em: em.pop_ret(22))
        e.trap_ovr(RECALC, lambda em: (self.log.append(['recalc', self.index((em.arg(2), em.arg(0)))]), em.pop_ret(4)))
        e.trap_ovr(NAMING, Emu.ret(16))
        e.trap_ovr(ICON_FREE, Emu.ret(2))
        e.trap_ovr(RECORD_FREE, Emu.ret(4))
        e.trap_ovr(REMOVE, self._remove)
        e.trap_ovr(NPC, lambda em: (self.log.append(['npc', self.pool()]), em.pop_ret(0)))
        e.trap_ovr(LOOT, lambda em: (self.log.append(['loot', self.treasure(), self.pool()]), em.pop_ret(0)))

    def _getmem(self, em):
        p = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, p[0])
        em.pop_ret(2, p[1])

    def _text(self, em):
        # root:575d(s far, b, b, b, b): the last four pushed bytes in order (x, y, colour…) and the text
        off, seg = em.arg(0), em.arg(2)
        n = em.rb(seg * 16 + off)[0]
        s = em.rb(seg * 16 + off + 1, n).decode('latin-1')
        self.log.append(['text', em.arg(4) & 0xFF, em.arg(6) & 0xFF, em.arg(8) & 0xFF, em.arg(10) & 0xFF, s])
        em.pop_ret(12)

    def _remove(self, em):
        # tpov_0145:00a6(nil, id, creature): the first effect of the id leaves (its handler not run here)
        who, id_ = self.index((em.arg(8), em.arg(6))), em.arg(4) & 0xFF
        if who >= 0:
            p = self.ptrs[who]
            prev, q = None, rdptr(self.e.rb(lin(p) + 0xFB, 4), 0)
            while q != (0, 0):
                b = self.e.rb(lin(q), EFFECT)
                if b[0] == id_:
                    nxt = b[5:9]
                    self.e.wb(lin(prev) + 5 if prev else lin(p) + 0xFB, nxt)
                    self.log.append(['remove', who, id_])
                    break
                prev, q = q, rdptr(b, 5)
        em.pop_ret(10)

    def index(self, p):
        return self.ptrs.index(p) if p in self.ptrs else -1

    def pool(self):
        return list(struct.unpack('<7I', self.e.rb(self.e.ds(POOL), 28)))

    def treasure(self):
        out = []
        p = self.e.dsptr(TREASURE)
        while p != (0, 0) and len(out) < 80:
            b = self.e.rb(lin(p), ITEM)
            out.append(b.hex())
            p = rdptr(b, 0x2A)
        return out

    def seed(self):
        return self.e.dsw(SEED) | self.e.dsw(SEED + 2) << 16


def item(rnd):
    b = bytearray(rnd.randrange(256) for _ in range(ITEM))
    b[0x2E] = rnd.choice([0x37, 0x38, 0x39, 1, 2, 0x27, 0x49, rnd.randrange(0x80)])
    b[0x32] = rnd.choice([0, 0, 1, 2, 3, 0xFF, 0x85, 81, 82, 100, 127])
    b[0x34] = rnd.choice([0, 1])
    b[0x3F:0x43] = bytes(4)
    return b


def effect(rnd):
    b = bytearray(rnd.randrange(256) for _ in range(EFFECT))
    b[0] = rnd.choice(ENDED + ENDED + [0x0C, 0x0E, 0x26, 0x92, 0x05, 0x19, 0x40, 0x7F, 0x0D, 0x3A])
    b[4] = rnd.choice([0, 0, 1, 2])
    return b


def creature(rnd, mon):
    r = bytearray(rnd.randrange(256) for _ in range(REC))
    r[0] &= 0x0F
    r[0x1A8] = (1 if rnd.random() < 0.9 else 0) if mon else (1 if rnd.random() < 0.08 else 0)
    r[0x1A6] = rnd.choice([0, 0, 0, 1, 3, 4, 5, 6, 7, 8] if not mon else [0, 0, 1, 3, 4, 5, 6, 6, 6])
    r[0x1A7] = 1 if r[0x1A6] in (0, 1) and rnd.random() < 0.9 else rnd.choice([0, 0, 1, 2])
    r[0x1B5] = rnd.choice([0, 0, 1, 7, 200])
    r[0xFF] = rnd.choice([0, 0, 0, 0x80, 0xB3]) if not mon else rnd.choice([0, 0x80])
    r[0x6C] = rnd.choice(list(range(18)) + [0x80, 0xFF, 7])
    for a in (0x11, 0x13, 0x15, 0x17):
        r[a] = rnd.choice([14, 15, 16, 18, 3, 25])
    r[0xEE] = rnd.choice([1, 5, 12, 0x90])
    for k in range(7):
        struct.pack_into('<H', r, 0x103 + 2 * k, rnd.choice([0, 0, 0, 5, 100, 3000, 0xFFFF]))
    struct.pack_into('<I', r, 0x12C, rnd.choice([0, 15, 300, 7000, 0xFFFFFFF0]))
    struct.pack_into('<H', r, 0x14E, rnd.choice([0, 10, 650, 9000, 0xFFFF]))
    r[0x131] = rnd.choice([0, 3, 40, 255])
    r[0x150] = rnd.choice([0, 1, 5, 200])
    return r


def chain(e, blobs, nextoff):
    ptrs = [e.alloc(len(b)) for b in blobs]
    for i, b in enumerate(blobs):
        b = bytearray(b)
        b[nextoff:nextoff + 4] = ptrb(ptrs[i + 1] if i + 1 < len(ptrs) else None)
        e.wb(lin(ptrs[i]), b)
    return ptrs


def read_chain(e, head, size, nextoff, limit=80):
    out, p = [], head
    while p != (0, 0) and len(out) < limit:
        b = e.rb(lin(p), size)
        out.append(b)
        p = rdptr(b, nextoff)
    return out


def case(o, rnd):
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
    if rnd.random() < 0.15:  # both sides standing
        for r in recs:
            r[0x1A6], r[0x1A7] = 0, 1
    ptrs = [e.alloc(REC) for _ in recs]
    o.ptrs = ptrs
    for j, r in enumerate(recs):
        cb = e.alloc(COMBAT)
        e.wb(lin(cb), bytes(0x13) + bytes([notparty[j]]) + bytes(COMBAT - 0x14))
        r[0x19D:0x1A1] = ptrb(ptrs[j + 1] if j + 1 < len(ptrs) else None)
        r[0x1A1:0x1A5] = ptrb(cb)
        ip = chain(e, items[j], 0x2A)
        r[0x161:0x165] = ptrb(ip[0] if ip else None)
        ep = chain(e, effects[j], 5)
        r[0xFB:0xFF] = ptrb(ep[0] if ep else None)
        e.wb(lin(ptrs[j]), r)
    e.set_dsptr(HEAD, ptrs[0])
    cur0 = rnd.randrange(len(ptrs))
    e.set_dsptr(CURRENT, ptrs[cur0])
    zone, glob = e.alloc(0x800), e.alloc(0x800)
    e.set_dsptr(AREA, zone)
    e.set_dsptr(GLOBALS, glob)
    cells = {k: rnd.choice([0, 0, 0x55]) for k in CELLS}
    cells['7EE3'] = rnd.choice([0, 0, 1, 2])
    cells['7EE6'] = rnd.choice([0, 0, 0, 1, 2])
    out_of_play = sum(1 for r in recs[:party] if r[0x1A7] == 0 or r[0x1A6] == 1)
    size = party + rnd.choice([0, 0, 1, -1])
    if (size - out_of_play) & 0xFFFF == 0:
        size += 1  # the share divides by $7F3E minus the members out of play (0: run-time error 200)
    cells['7F3E'] = size & 0xFFFF
    for k, v in cells.items():
        e.wb(lin(zone) + CELLS[k], struct.pack('<H', v))
    gcells = {'4CF5': rnd.choice([0, 0, 0, 1]), '4CF8': rnd.choice([0, 0, 7])}
    for k, v in gcells.items():
        e.wb(lin(glob) + GCELLS[k], struct.pack('<H', v))
    pool = [rnd.choice([0, 0, 0, 7, 1000, 0x7FFFFFF0, 0xFFFFFFF0]) for _ in range(7)]
    e.wb(e.ds(POOL), struct.pack('<7I', *pool))
    treasure = [item(rnd) for _ in range(rnd.choice([0, 0, 1, 3]))]
    tp = chain(e, treasure, 0x2A)
    e.set_dsptr(TREASURE, tp[0] if tp else (0, 0))
    thrown = rnd.randrange(len(tp)) if tp and rnd.random() < 0.4 else -1
    e.set_dsptr(THROWN, tp[thrown] if thrown >= 0 else (0, 0))
    duel = 1 if rnd.random() < 0.12 else 0
    demo = 1 if rnd.random() < 0.06 else 0
    e.set_dsb(0xA4BA, duel)
    e.set_dsb(0x67E9, demo)
    share0 = rnd.choice([0, 0, 77, 123456])
    e.wb(e.ds(0xA4BC), struct.pack('<I', share0))
    for a in DSB:
        if a not in (0xA4BA, 0x67E9):
            e.set_dsb(a, rnd.choice([0, 1, 5]))
    ds0 = {('%04X' % a): e.dsb(a) for a in DSB}
    seed = rnd.getrandbits(32)
    e.set_dsw(SEED, seed & 0xFFFF)
    e.set_dsw(SEED + 2, seed >> 16)
    e.call(ROOT)
    left = []
    p = e.dsptr(HEAD)
    while p != (0, 0) and len(left) < 20:
        left.append(o.index(p))
        p = rdptr(e.rb(lin(p), REC), 0x19D)
    after, effects_after = [], []
    for j in left:
        b = e.rb(lin(ptrs[j]), REC)
        after.append(b.hex())
        effects_after.append([x.hex() for x in read_chain(e, rdptr(b, 0xFB), EFFECT, 5)])
    return {'records': [bytes(r).hex() for r in recs], 'notParty': notparty,
            'items': [[bytes(x).hex() for x in it] for it in items],
            'effects': [[bytes(x).hex() for x in ef] for ef in effects],
            'cells': cells, 'globals': gcells, 'duel': duel, 'demo': demo, 'pool': pool,
            'treasure': [bytes(t).hex() for t in treasure], 'thrown': thrown, 'share': share0,
            'currentBefore': cur0, 'dsBefore': ds0, 'seed': seed,
            'left': left, 'after': after, 'effectsAfter': effects_after,
            'current': o.index(e.dsptr(CURRENT)),
            'poolAfter': o.pool(), 'treasureAfter': o.treasure(),
            'cellsAfter': {k: struct.unpack('<H', e.rb(lin(zone) + v, 2))[0] for k, v in CELLS.items()},
            'globalsAfter': {k: struct.unpack('<H', e.rb(lin(glob) + v, 2))[0] for k, v in GCELLS.items()},
            'ds': {('%04X' % a): e.dsb(a) for a in DSB},
            'shareAfter': struct.unpack('<i', e.rb(e.ds(0xA4BC), 4))[0],
            'log': o.log, 'seedAfter': o.seed()}


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = Oracle(argv[1])
    n = int(argv[3]) if len(argv) == 4 else 600
    rnd = random.Random(0x17B8)
    cases, errors = [], 0
    while len(cases) < n:
        try:
            cases.append(case(o, rnd))
        except RuntimeError as x:
            errors += 1
            print('not finished: %s' % x, file=sys.stderr)
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.30 (SotSB) run under unicorn (tools/scripts/sotsb_after_oracle.py)',
                   'after': cases}, f, separators=(',', ':'))
    print('after %d (%d not finished)' % (len(cases), errors))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
