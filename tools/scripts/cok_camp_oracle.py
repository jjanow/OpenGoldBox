#!/usr/bin/env python3
"""Champions of Krynn v1.2: the camp's moon and memorise rules run by the program itself (por_emu.py, unicorn) on
made-up inputs, for the CokMoons / CokCampSpells tests (docs/re/cok-camp.md, cok-moons.md).

Usage: python3 -P cok_camp_oracle.py GAMEDIR OUT.json   (GAMEDIR: the CoK v1.2 files; needs unicorn 2.x)

- ``moons``: random phases ($4CF9-$4CFB, area 0x3F2-0x3F6) and day counters ($4CFC-$4CFE, 0x3F8-0x3FC), then the
  midnight advance tpov_00af:0143 (OVR 0x2A9A1): the words after it and the icon redraws (tpov_01c3:01ab, OVR 0x4195A,
  trapped; logged as [icon, x]).
- ``clock``: a seven-word clock with random cells pushed to or over the limits, normalised by tpov_00af:0459 (OVR
  0x2ACB7), with a one-member party (record word 0x60, the age): the words after it, the moons and the age.
- ``slots``: tpov_009a:0700 (OVR 0x1AD6E)(level, class, var count) on random records: AL and the count byte.
- ``bonus``: tpov_009a:0b24 (OVR 0x1B192), the Memorize screen's table: its flag (AL) and the moon bonus DS:7144, on
  random records and moon phases.
- ``check``: tpov_009a:08d8 (OVR 0x1AF46)(activity), the camp's refusal check, on random records (status +0x188,
  in play +0x189) and area words [DS:4B28]+0x1CA: AL and whether the refusal line tpov_00e6:1883 (OVR 0x37E29,
  trapped) was shown. Added s222; its own seed (222) after the other parts, so their cases are unchanged.
The seed is fixed (1). Nothing from the game is stored: inputs are random and the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC, NEXT = 0x199, 0x17F
AREA_PTR, CUR, HEAD = 0x4B28, 0x6096, 0x609A
ADVANCE, NORMALISE, ICON = 0x2A9A1, 0x2ACB7, 0x4195A
SLOTS_LEFT, TABLE, CHECK = 0x1AD6E, 0x1B192, 0x1AF46
LINE = 0x365A6 + 0x1883
COUNT_CELL = 0xFF00  # a DS byte for 0700's near var count; the routines run here do not read it
BONUS = 0x7144
PHASE, COUNTER = 0x3F2, 0x3F8


def main(game, out):
    e = Emu(open(os.path.join(game, 'START.EXE'), 'rb').read(), open(os.path.join(game, 'GAME.OVR'), 'rb').read())
    rng = random.Random(1)
    icons = []

    def icon_trap(em):
        icons.append([em.arg(k) for k in range(0, 10, 2)])  # the five argument words, last pushed first
        em.pop_ret(10)
    e.trap_ovr(ICON, icon_trap)

    def area():
        e.reset_heap()
        a = e.alloc(0x800)
        e.set_dsptr(AREA_PTR, a)
        return a[0] * 16 + a[1]

    def words(lin, n):
        return list(struct.unpack('<%dH' % n, e.rb(lin, 2 * n)))

    def member(rec):
        p = e.alloc(REC)
        lin = p[0] * 16 + p[1]
        e.wb(lin, bytes(rec[:NEXT]) + bytes(4) + bytes(rec[NEXT + 4:]))
        e.set_dsptr(HEAD, p)
        e.set_dsptr(CUR, p)
        return lin

    moons = []
    for _ in range(40):
        a = area()
        ph = [rng.choice([0, 1, 2, 3, rng.randrange(8)]) for _ in range(3)]
        ct = [rng.choice([0, 1, 5, 6, 7, 8, 9, rng.randrange(12)]) for _ in range(3)]
        e.wb(a + PHASE, struct.pack('<3H', *ph))
        e.wb(a + COUNTER, struct.pack('<3H', *ct))
        icons.clear()
        e.call(ADVANCE)
        moons.append({'phases': ph, 'counters': ct, 'phasesAfter': words(a + PHASE, 3),
                      'countersAfter': words(a + COUNTER, 3), 'icons': list(icons)})

    clock = []
    limits = [10, 10, 6, 24, 30, 12, 256]
    for _ in range(40):
        a = area()
        ph = [rng.randrange(4) for _ in range(3)]
        ct = [rng.randrange(10) for _ in range(3)]
        e.wb(a + PHASE, struct.pack('<3H', *ph))
        e.wb(a + COUNTER, struct.pack('<3H', *ct))
        t = [rng.choice([lim - 1, lim, lim + 1, rng.randrange(lim + 3)]) for lim in limits]
        age = rng.randrange(400)
        rec = bytearray(REC)
        rec[0x60:0x62] = struct.pack('<H', age)
        mlin = member(rec)
        tp = e.alloc(14)
        e.wb(tp[0] * 16 + tp[1], struct.pack('<7H', *t))
        icons.clear()
        e.call(NORMALISE, args=(tp[0], tp[1]))
        clock.append({'clock': t, 'phases': ph, 'counters': ct, 'age': age,
                      'clockAfter': words(tp[0] * 16 + tp[1], 7), 'phasesAfter': words(a + PHASE, 3),
                      'countersAfter': words(a + COUNTER, 3), 'ageAfter': words(mlin + 0x60, 1)[0],
                      'icons': list(icons)})

    def random_record():
        pool = [0, 0, 0, 1, 2, 3, 4, 5, 6, 0x80, 0xFF]
        rec = bytearray(rng.choice(pool + [rng.randrange(256)]) for _ in range(REC))
        for i in range(0x1E, 0x58):  # memorised slots: spells 1..0x6B, some pending (+0x80), some empty
            rec[i] = rng.choice([0, 0, rng.randrange(1, 0x6C), rng.randrange(1, 0x6C) | 0x80, rng.randrange(256)])
        for i in range(0x11C, 0x130):
            rec[i] = rng.choice([0, 0, 1, 2, 3, 4])
        return rec

    slots = []
    for _ in range(25):
        area()
        rec = random_record()
        member(rec)
        for cls in range(4):
            for lvl in range(1, 6):
                # Pascal order (level, class, var count): [BP+0Ch] level, [BP+0Ah] class, LES DI,[BP+6] the
                # count's far pointer; RETF 8
                e.set_dsb(COUNT_CELL, 0xEE)
                ax, _ = e.call(SLOTS_LEFT, args=(lvl, cls, e.dseg, COUNT_CELL))
                slots.append({'record': rec.hex(), 'class': cls, 'level': lvl, 'al': ax & 0xFF,
                              'count': e.dsb(COUNT_CELL)})

    bonus = []
    for trial in range(150):
        a = area()
        rec = random_record()
        rec[0xFE] = rng.choice([0, 1, 5, 9, 0x80])
        rec[0x5E] = rng.choice([0, 1, 2, 3])
        if trial % 3:  # few memorised spells, so the bonus is not used up
            for i in range(0x1E, 0x58):
                rec[i] = 0 if rng.random() < 0.95 else rng.randrange(1, 0x6C) | rng.choice([0, 0x80])
        member(rec)
        ph = [rng.randrange(4) for _ in range(3)]
        e.wb(a + PHASE, struct.pack('<3H', *ph))
        e.set_dsb(BONUS, 0xEE)
        ax, _ = e.call(TABLE)
        bonus.append({'record': rec.hex(), 'phases': ph, 'al': ax & 0xFF, 'bonus': e.dsb(BONUS)})

    lines = []

    def line_trap(em):
        lines.append(1)
        em.pop_ret(12)
    e.trap_ovr(LINE, line_trap)
    rng2 = random.Random(222)
    check = []
    for _ in range(200):
        a = area()
        word = rng2.choice([0, 0, 1, 0x8000, 0xFFFF, rng2.randrange(0x10000)])
        e.wb(a + 0x1CA, struct.pack('<H', word))
        rec = bytearray(REC)
        rec[0x188] = rng2.choice([0, 1, 1, 2, 3, rng2.randrange(256)])
        rec[0x189] = rng2.choice([0, 1, 1, 1, rng2.randrange(256)])
        member(rec)
        act = rng2.choice([0, 1, 1, 1, 2, 2, 3, 3, 4])
        lines.clear()
        ax, _ = e.call(CHECK, args=(act,))
        check.append({'activity': act, 'area': word, 'status': rec[0x188], 'inPlay': rec[0x189],
                      'al': ax & 0xFF, 'line': len(lines)})

    json.dump({'moons': moons, 'clock': clock, 'slots': slots, 'bonus': bonus, 'check': check}, open(out, 'w'),
              indent=0)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
