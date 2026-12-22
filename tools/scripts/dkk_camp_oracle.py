#!/usr/bin/env python3
"""Death Knights of Krynn v1.10: the camp's rules (units tpov_0057 and tpov_009a) and the party's steps (tpov_0054) run by
the program itself (por_emu.py, unicorn) on made-up parties, for DkkCampProgramTests (docs/re/dkk-camp.md).

    python3 -P -E dkk_camp_oracle.py GAMEDIR OUT.json [N]

Parts (N trials each, some fewer):
- ``prep``: tpov_0057:0023(rec): the preparation minutes (AX) and the hours byte +0x1E; no items.
- ``sort``: tpov_0057:0e9b on the current record: the 74 memorised bytes.
- ``slots``: tpov_0057:0664(level, class, var count): AL and the count.
- ``bonus``: tpov_0057:09c7: AL (anything to memorize) and the moon bonus DS:C46E.
- ``check``: tpov_0057:07ff(activity): AL.
- ``rest``: the rest loop tpov_009a:0d51(0) with the clock, the moons, the effect timers, the heal tick and the preparation
  ticks; ``fixFlag`` is DS:C46F (FIX sets it).
- ``fix``: FIX tpov_0057:2fd4(var interrupted).
- ``step``: tpov_0054:018e (overland) and :00d4 (3D): the square, the from-cells and the clock.
- ``forward``: tpov_0054:0000: the square and the off-the-map cell.
Trapped and logged: the dice tpov_00c5:11e8 (scripted), the effect removal tpov_00c5:01c6 (the node leaves the list, no
handler), Remove Curse's routine tpov_00a3:311b, the member messages tpov_00cf:1a21 (their length only) and
tpov_00a3:552a, the text line root:51aa, the moon icon tpov_0184:01f5, in ``fix`` the rest loop; display routines return at
once. Records are the joined 436 bytes (character 216, caster part 220) with list pointers cleared. Nothing from the game is
stored: records are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

CHAR, CASTER = 216, 220
SIZE = CHAR + CASTER
HEAD, CUR, GLOBALS, VIEW, MODE = 0xA2C6, 0xA2C2, 0x8C2D, 0x8C31, 0x8C4E
REST_TIME, TIMERS, HEAL, INTERVAL, FIXING, BONUS = 0xC44A, 0xC458, 0xC460, 0x8C58, 0xC46F, 0xC46E
CLOCK, PHASE, COUNTER, NO_MAGIC = 0xC6, 0x1F9, 0x1FC, 0xE5
SAFE, PERCENT, COUNT = 0x2D2, 0x2D3, 0x33E
POS = 0xC073
SCRATCH = 0xFF00  # a DS byte no routine run here reads
EFFECTS, ITEMS, NEXT, COMBAT, CASTER_PTR = 0x3A, 0x7D, 0xB9, 0xBD, 0xC2
CURES = [3, 0x3A, 0x47, 0x35, 0x43, 0x4B, 0x2B, 0x59, 0x42, 0x25]
FIX_EFFECTS = [0x3D, 0x21, 0x24, 0x37, 0x16, 0x0F]


class Oracle:
    def __init__(self, game):
        self.e = e = Emu(open(os.path.join(game, 'START.EXE'), 'rb').read(), open(os.path.join(game, 'GAME.OVR'), 'rb').read())
        if e.dseg != 0xBCE:
            raise SystemExit('not Death Knights v1.10 (data segment %#x)' % e.dseg)
        u = self.u = {p: next(fo for fo, _, q in e.units if q == p) for p in (0x54, 0x57, 0x9A, 0xA3, 0xC5, 0xCF, 0xE2, 0x184)}
        self.log, self.rng, self.ptrs, self.rests = [], None, [], []
        e.trap_ovr(u[0xC5] + 0x11E8, self._dice)
        e.trap_ovr(u[0xC5] + 0x01C6, self._remove)
        e.trap_ovr(u[0xA3] + 0x311B, self._curse)
        e.trap_ovr(u[0xA3] + 0x552A, self._memorised)
        e.trap_ovr(u[0xCF] + 0x1A21, self._said)
        e.trap_ovr(u[0xCF] + 0x07A5, self._list)
        for off in (0x2EEA, 0x1B08):
            e.trap_ovr(u[0xCF] + off, Emu.ret(0))
        e.trap_ovr(u[0x9A] + 0x0733, Emu.ret(2))
        e.trap_ovr(u[0x184] + 0x01F5, self._icon)
        e.trap_ovr(u[0xE2] + 0x0000, Emu.ret(0))
        e.trap_ovr(u[0xE2] + 0x00DA, Emu.ret(0))
        e.trap_start(0, 0x51AA, self._text)
        e.trap_start(0, 0x5996, Emu.ret(0))
        e.trap_start(0, 0x59AB, Emu.ret(8))
        e.trap_start(0, 0x1674, Emu.ret(8))
        e.trap_start(0, 0x5DC0, Emu.ret(2))
        e.trap_start(0, 0x94CC, Emu.ret(2))
        for off in (0x8878, 0x8854):
            e.trap_start(0, off, Emu.ret(0))

    # ---- traps ----
    def who(self, seg, off):
        return self.ptrs.index((seg, off)) if (seg, off) in self.ptrs else -1

    def _dice(self, em):
        sides, count = em.arg(0) & 0xFF, em.arg(2) & 0xFF
        d = [self.rng.randrange(1, sides + 1) for _ in range(count)]
        self.log.append(['dice', sides, count, d])
        em.pop_ret(4, sum(d))

    def _remove(self, em):
        off, seg, eid, roff, rseg = (em.arg(k) for k in (0, 2, 4, 6, 8))
        at = rseg * 16 + roff + EFFECTS
        while True:
            o, s = struct.unpack('<HH', em.rb(at, 4))
            if (o, s) == (0, 0):
                break
            lin = s * 16 + o
            if (o, s) == (off, seg) if (off, seg) != (0, 0) else em.rb(lin)[0] == eid & 0xFF:
                em.wb(at, em.rb(lin + 5, 4))
                self.log.append(['gone', self.who(rseg, roff), eid & 0xFF, em.dsb(0xBE75)])
                break
            at = lin + 5
        em.pop_ret(10)

    def _curse(self, em):
        o, s = em.dsw(0xC31D), em.dsw(0xC31F)
        self.log.append(['curse', self.who(s, o)])
        em.pop_ret(0)

    def _memorised(self, em):
        self.log.append(['mem', self.who(em.arg(8), em.arg(6)), em.arg(0) & 0xFF])
        em.pop_ret(10)

    def _said(self, em):
        self.log.append(['said', self.who(em.arg(10), em.arg(8)), em.rb(em.arg(6) * 16 + em.arg(4))[0]])
        em.pop_ret(12)

    def _list(self, em):
        self.log.append(['list'])
        em.pop_ret(4)

    def _icon(self, em):
        self.log.append(['icon', em.arg(4), em.arg(8) & 0xFF])
        em.pop_ret(10)

    def _text(self, em):
        self.log.append(['healed' if em.dsw(HEAL) > 0x11F else 'text'])
        em.pop_ret(12)

    def _rest(self, em):
        flag = self.rests.pop(0) if self.rests else 0
        self.log.append(['rest', em.arg(0) & 0xFF, [em.dsw(REST_TIME + 2 * k) for k in range(7)], flag, em.dsb(FIXING)])
        em.pop_ret(2, flag)

    # ---- set-up ----
    def place(self, recs, effects=None, current=0):
        """The joined records as the program keeps them: character part, caster block behind +0xC2, effect nodes."""
        e = self.e
        e.reset_heap()
        self.ptrs = [e.alloc(CHAR) for _ in recs]
        for i, r in enumerate(recs):
            lin = self.lin(i)
            e.wb(lin, r[:CHAR])
            for off in (EFFECTS, ITEMS, NEXT, COMBAT):
                e.wb(lin + off, bytes(4))
            if i + 1 < len(recs):
                e.wb(lin + NEXT, struct.pack('<HH', 0, self.ptrs[i + 1][0]))
            if any(r[CASTER_PTR:CASTER_PTR + 4]):
                c = e.alloc(CASTER)
                e.wb(c[0] * 16, r[CHAR:])
                e.wb(lin + CASTER_PTR, struct.pack('<HH', 0, c[0]))
            at = lin + EFFECTS
            for n in (effects[i] if effects else []):
                p = e.alloc(9)
                e.wb(p[0] * 16, bytes(n[:5]) + bytes(4))
                e.wb(at, struct.pack('<HH', 0, p[0]))
                at = p[0] * 16 + 5
        e.set_dsptr(HEAD, self.ptrs[0])
        e.set_dsptr(CUR, self.ptrs[current])
        g, v = e.alloc(0x400), e.alloc(0x400)
        e.set_dsptr(GLOBALS, g)
        e.set_dsptr(VIEW, v)
        self.g, self.v = g[0] * 16, v[0] * 16
        e.wb(self.v + COUNT, [len(recs)])
        e.set_dsb(MODE, 2)
        e.set_dsb(FIXING, 0)
        self.log = []

    def lin(self, i):
        return self.ptrs[i][0] * 16 + self.ptrs[i][1]

    def back(self):
        """The joined records and their effect lists after a run."""
        e, recs, effects = self.e, [], []
        for i in range(len(self.ptrs)):
            r = bytearray(e.rb(self.lin(i), CHAR))
            o, s = struct.unpack_from('<HH', r, CASTER_PTR)
            r += e.rb(s * 16 + o, CASTER) if s or o else bytes(CASTER)
            nodes = []
            o2, s2 = struct.unpack_from('<HH', r, EFFECTS)
            while o2 or s2:
                n = e.rb(s2 * 16 + o2, 9)
                nodes.append(list(n[:5]))
                o2, s2 = struct.unpack_from('<HH', n, 5)
            for off in (EFFECTS, ITEMS, NEXT, COMBAT):
                r[off:off + 4] = bytes(4)
            r[CASTER_PTR:CASTER_PTR + 4] = bytes([1 if s or o else 0, 0, 0, 0])
            recs.append(r.hex())
            effects.append(nodes)
        return dict(recs=recs, effects=effects)

    def call(self, p, off, args=()):
        return self.e.call(self.u[p] + off, args=args)[0] & 0xFFFF


def record(rng, spells=None, caster=0.85):
    r = bytearray(rng.randrange(256) for _ in range(SIZE))
    for off, n in ((EFFECTS, 4), (ITEMS, 4), (0x81, 52), (NEXT, 4), (COMBAT, 4)):
        r[off:off + n] = bytes(n)
    r[0xC7] = rng.choice([0, 0, 0, 0, 0, 1, 4, 5, 6, 7, rng.randrange(9)])
    r[0xC8] = rng.choice([0, 1, 1, 1, 1])
    r[0x1E] = rng.choice([0, 0, 0, 1, 2, rng.randrange(8), rng.randrange(256)])
    hpmax = rng.randrange(1, 120)
    r[0x28], r[0x6C] = hpmax, rng.choice([hpmax, max(0, hpmax - rng.randrange(40)), rng.randrange(256)])
    r[0xD6] = rng.choice([hpmax, hpmax, 0, max(0, hpmax - rng.randrange(1, 40))])
    r[0x20] = rng.randrange(1, 8)
    r[0x15], r[0x19] = rng.randrange(1, 20), rng.randrange(3, 20)
    for k in range(8):
        r[0x45 + k] = rng.choice([0, 0, 0, rng.randrange(1, 15)])
    fill = rng.choice([0.05, 0.3, 0.8])
    for k in range(74):
        b = rng.choice(spells) if spells and rng.random() < 0.7 else rng.randrange(1, 0x73)
        r[CHAR + k] = b | (0x80 if rng.random() < 0.4 else 0) if rng.random() < fill else 0
    for k in range(32):
        r[CHAR + 0xBC + k] = rng.choice([0, 0, 0, 1, 2, rng.randrange(1, 6), rng.randrange(1, 10)])
    has = rng.random() < caster
    r[CASTER_PTR:CASTER_PTR + 4] = bytes([1 if has else 0, 0, 0, 0])
    if not has:
        r[CHAR:] = bytes(CASTER)
    return r


def moons(o, rng):
    ph, ct = [rng.randrange(4) for _ in range(3)], [rng.randrange(10) for _ in range(3)]
    o.e.wb(o.g + PHASE, ph)
    o.e.wb(o.g + COUNTER, ct)
    return ph, ct


def clock(o, rng):
    c = [rng.randrange(m) for m in (10, 10, 6, 24, 30, 12, 256)]
    if rng.random() < 0.3:
        c = [9, 9, 5, 23, rng.choice([29, 3]), 11, rng.choice([255, 7])]
    o.e.wb(o.g + CLOCK, c)
    return c


def main():
    game, out = sys.argv[1], sys.argv[2]
    n = int(sys.argv[3]) if len(sys.argv) > 3 else 300
    o = Oracle(game)
    e = o.e
    rng = random.Random(0xD110)
    res = {k: [] for k in ('prep', 'sort', 'slots', 'bonus', 'check', 'rest', 'fix', 'step', 'forward')}

    for _ in range(n // 3):
        r = record(rng)
        o.place([r])
        ax = o.call(0x57, 0x23, o.ptrs[0])
        res['prep'].append(dict(rec=r.hex(), minutes=ax, hours=e.rb(o.lin(0) + 0x1E)[0]))
    for _ in range(n // 6):
        r = record(rng, caster=1)
        o.place([r])
        o.call(0x57, 0x0E9B)
        res['sort'].append(dict(rec=r.hex(), after=o.back()['recs'][0][2 * CHAR:2 * CHAR + 148]))
    for _ in range(n // 10):
        r = record(rng)
        if rng.random() < 0.6:  # few special spells, and a cleric of a known deity
            r[0x45], r[0x23] = rng.randrange(1, 12), rng.choice([1, 2, 3, 4, 5, 6, 7])
        o.place([r])
        cells = []
        for cls in range(4):
            for lvl in range(1, 9):
                e.set_dsb(SCRATCH, 0xEE)
                ax = o.call(0x57, 0x0664, (lvl, cls, e.dseg, SCRATCH))
                cells.append([cls, lvl, ax & 0xFF, e.dsb(SCRATCH)])
        res['slots'].append(dict(rec=r.hex(), cells=cells))
    for k in range(n // 2):
        r = record(rng)
        r[0x24] = rng.choice([0, 1, 2, 3])
        r[0x4A] = rng.choice([0, 1, 5, 9, 0x80])
        if k % 3 == 0:
            r[0x45] = 0
        if k % 2:  # few spells and slots, so the bonus is not used up and some have none
            for i in range(74):
                r[CHAR + i] = 0 if rng.random() < 0.97 else r[CHAR + i]
        if k % 5 == 0:
            r[CHAR + 0xBC:CHAR + 0xDC] = bytes(32)
        o.place([r])
        ph, _ = moons(o, rng)
        e.set_dsb(BONUS, 0xEE)
        ax = o.call(0x57, 0x09C7)
        res['bonus'].append(dict(rec=r.hex(), phases=ph, any=ax & 0xFF, bonus=e.dsb(BONUS)))
    for _ in range(n // 3):
        r = record(rng)
        o.place([r])
        area = rng.choice([0, 0, 1, 0x80, 0xFF])
        e.wb(o.g + NO_MAGIC, [area])
        act = rng.choice([0, 1, 1, 1, 2, 3, 4])
        e.trap_ovr(o.u[0xCF] + 0x1A21, Emu.ret(12))
        ax = o.call(0x57, 0x07FF, (act,))
        e.trap_ovr(o.u[0xCF] + 0x1A21, o._said)
        res['check'].append(dict(rec=r.hex(), activity=act, area=area, al=ax & 0xFF))

    for _ in range(n):
        recs = [record(rng) for _ in range(rng.choice([1, 2, 3, 6]))]
        eff = [[[rng.randrange(1, 0x60)] + list(struct.pack('<H', rng.choice([0, rng.randrange(1, 60), rng.randrange(1, 900)])))
                + [rng.randrange(256), 1] for _ in range(rng.choice([0, 0, 1, 2, 4]))] for _ in recs]
        o.place(recs, eff)
        ph, ct = moons(o, rng)
        t = dict(recs=[r.hex() for r in recs], effects=eff, phases=ph, counters=ct, clock=clock(o, rng),
                 safe=rng.choice([0, 0, 1, rng.randrange(1, 20), 96, rng.randrange(256)]),
                 percent=rng.choice([0, 5, 10, 50, 100, rng.randrange(256)]),
                 restTime=[0, rng.choice([0, 5, rng.randrange(10)]), rng.randrange(6), rng.choice([0, 1, rng.randrange(24)]),
                           rng.choice([0, 0, 0, 1]), 0, 0],
                 heal=rng.choice([0, rng.randrange(0x120), 0x11F - rng.randrange(30)]), interval=0,
                 fixFlag=rng.choice([0, 0, 1]))
        t['interval'] = rng.randrange(max(1, t['safe']))
        e.wb(o.v + SAFE, [t['safe'], t['percent']])
        for k, w in enumerate(t['restTime']):
            e.set_dsw(REST_TIME + 2 * k, w)
        e.set_dsw(HEAL, t['heal'])
        e.set_dsb(INTERVAL, t['interval'])
        e.set_dsb(FIXING, t['fixFlag'])
        o.rng = random.Random(rng.randrange(1 << 30))
        ax = o.call(0x9A, 0x0D51, (0,))
        t['out'] = dict(o.back(), ax=ax & 0xFF, restTime=[e.dsw(REST_TIME + 2 * k) for k in range(7)],
                        clock=list(e.rb(o.g + CLOCK, 7)), phases=list(e.rb(o.g + PHASE, 3)), counters=list(e.rb(o.g + COUNTER, 3)),
                        heal=e.dsw(HEAL), interval=e.dsb(INTERVAL), timers=list(e.rb(e.ds(TIMERS), len(recs))), log=o.log)
        res['rest'].append(t)

    e.trap_ovr(o.u[0x9A] + 0x0D51, o._rest)
    for _ in range(n):
        recs = [record(rng, CURES) for _ in range(rng.choice([1, 2, 3, 4, 6]))]
        if rng.random() < 0.5:  # few slots, so the second round has something left to do
            for r in recs:
                r[CHAR + 0xBC:CHAR + 0xDC] = bytes(rng.choice([0, 0, 0, 1]) if any(r[CASTER_PTR:CASTER_PTR + 4]) else 0
                                                   for _ in range(32))
        if rng.random() < 0.08:
            for r in recs:
                r[0xD6] = r[0x28]
        eff = [[[i, 0, 0, rng.randrange(256), 0] for i in FIX_EFFECTS if rng.random() < 0.2] for _ in recs]
        cur = rng.randrange(len(recs))
        o.place(recs, eff, cur)
        area = 1 if rng.random() < 0.05 else 0
        e.wb(o.g + NO_MAGIC, [area])
        rt = [rng.choice([0, 0, rng.randrange(10)]) for _ in range(7)]
        for k, w in enumerate(rt):
            e.set_dsw(REST_TIME + 2 * k, w)
        o.rng = random.Random(rng.randrange(1 << 30))
        rests = [rng.choice([0, 0, 0, 0, 1]), rng.choice([0, 0, 0, 0, 1])]
        o.rests = list(rests)
        t = dict(recs=[r.hex() for r in recs], effects=eff, current=cur, area=area, restTime=rt, rests=rests)
        e.set_dsb(SCRATCH, 0x5A)
        try:
            o.call(0x57, 0x2FD4, (e.dseg, SCRATCH))
        except Exception as x:  # noqa: BLE001  the divide error of :2537 (capacity div missing a multiple of 256)
            t['error'] = str(x)[:100]
            res['fix'].append(t)
            continue
        t['out'] = dict(o.back(), flag=e.dsb(SCRATCH), restTime=[e.dsw(REST_TIME + 2 * k) for k in range(7)], log=o.log)
        res['fix'].append(t)

    for k in range(n // 2):
        o.place([record(rng)])
        moons(o, rng)
        t = dict(kind='overland' if k % 2 else 'map', facing=rng.choice([0, 1, 2, 3, 4, 5, 6, 7] if k % 2 else [0, 2, 4, 6]),
                 clock=clock(o, rng), search=rng.randrange(2))
        t['at'] = [rng.choice([0, 37, rng.randrange(38)]), rng.choice([0, 14, rng.randrange(15)])] if k % 2 else \
            [rng.choice([0, 15, rng.randrange(16)]), rng.choice([0, 15, rng.randrange(16)])]
        geo = e.alloc(1024)
        e.set_dsptr(0xC06A, geo)
        e.set_dsb(POS + 2, t['facing'])
        if k % 2:
            e.set_dsb(MODE, 3)
            e.wb(o.g + 0xC3, t['at'])
            o.call(0x54, 0x018E)
            t['after'], t['from'] = list(e.rb(o.g + 0xC3, 2)), list(e.rb(o.g + 0xF0, 2))
        else:
            e.set_dsb(MODE, 4)
            e.wb(e.ds(POS), t['at'])
            e.wb(o.v + 0x2CA, [t['search']])
            o.call(0x54, 0x00D4)
            t['after'] = list(e.rb(e.ds(POS), 2))
        t['clockAfter'] = list(e.rb(o.g + CLOCK, 7))
        res['step'].append(t)
    for _ in range(n // 3):
        o.place([record(rng)])
        geo = e.alloc(1026)
        planes = bytes(rng.choice([0, 0, 0x11, rng.randrange(256)]) for _ in range(1024))
        e.wb(geo[0] * 16, planes)
        e.set_dsptr(0xC06A, geo)
        e.set_dsb(MODE, 4)
        e.set_dsb(0xDB6C, 17)
        at = [rng.choice([0, 15, rng.randrange(16)]), rng.choice([0, 15, rng.randrange(16)])]
        f = rng.choice([0, 2, 4, 6])
        e.wb(e.ds(POS), at + [f])
        e.wb(o.v + 0x2D5, [0xEE])
        o.call(0x54, 0x0000)
        res['forward'].append(dict(planes=planes.hex(), at=at, facing=f, after=list(e.rb(e.ds(POS), 2)), edge=e.rb(o.v + 0x2D5)[0]))

    with open(out, 'w') as f:
        json.dump(dict(source='dkk_camp_oracle.py', **res), f, separators=(',', ':'))
    print({k: len(v) for k, v in res.items()}, 'fix errors', sum('error' in t for t in res['fix']))


if __name__ == '__main__':
    main()
