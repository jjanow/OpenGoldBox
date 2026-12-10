#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the effect handler table and the trigger classes, read off the program itself
under unicorn (por_emu.py), for GoldBox.Core's SotsbEffectTableTests (docs/re/sotsb-party.md §6).

Usage (needs unicorn 2.x; inputs are untrusted data):
    sotsb_handler_oracle.py GAMEDIR > handlers.json

- table: DS:87E6 + 4·id after the builder tpov_00a4:3969 (OVR 0x14634) and the spell-table builder tpov_0113:67a1
  (OVR 0x32DEC), which sets ids 0x53 and 0x68. Each entry is a far pointer to an overlay stub entry; the stub's word
  gives the routine (unit:offset). An id no builder sets stays 0000:0000 (null).
- override: DS:89C6, the item-effect handler the dispatcher tpov_0145:0423 calls instead while DS:8DB8 is set.
- classes: tpov_0145:0466(class, creature) for every class 0..255 with the per-id trigger tpov_0145:0287 (OVR 0x3606F)
  trapped and logged (the ids in order) and tpov_0145:01e1 (OVR 0x35FC9, magic resistance) logged as -1.
- auraSet: the 32-byte Pascal set at tpov_0145:0267 (OVR 0x3604F): the ids whose trigger also looks for the effect
  on the other members of the party list (tpov_0145:0287).
Output holds only the program's addresses and numbers, no game data.
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

TABLE, OVERRIDE = 0x87E6, 0x89C6
BUILD, SPELLS = 0x14634, 0x32DEC
DISPATCH, TRIGGER, RESIST, AURASET = 0x3624E, 0x3606F, 0x35FC9, 0x3604F


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def main():
    gamedir = sys.argv[1]
    with open(find(gamedir, 'START.EXE'), 'rb') as f:
        start = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(start, ovr)
    e.call(BUILD)
    e.call(SPELLS)
    if len(sys.argv) > 2 and sys.argv[2] == '--late':
        json.dump(late(e), sys.stdout, indent=0)
        return
    seg_unit = {}
    for p, seg in e.unitseg.items():
        seg_unit[seg] = p

    def routine(off, seg):
        if (off, seg) == (0, 0):
            return None
        if seg not in e.stubs:
            return '%04x:%04x' % (seg, off)
        r = struct.unpack('<H', e.rb(seg * 16 + off + 2, 2))[0]
        return 'tpov_%04x:%04x' % (seg, r)

    table = {}
    for i in range(1, 141):
        off, seg = struct.unpack('<HH', e.rb(e.ds(TABLE + 4 * i), 4))
        table[i] = routine(off, seg)
    override = routine(*struct.unpack('<HH', e.rb(e.ds(OVERRIDE), 4)))

    log = []
    e.trap_ovr(TRIGGER, lambda em: (log.append(em.arg(0) & 0xFF), em.pop_ret(6)))
    e.trap_ovr(RESIST, lambda em: (log.append(-1), em.pop_ret(4)))
    rp = e.alloc(0x1B7)
    classes = {}
    for cls in range(256):
        log.clear()
        e.call(DISPATCH, [cls, rp[0], rp[1]])
        if log:
            classes[cls] = list(log)
    lin = e.unit_linear(AURASET)[0]
    bits = e.rb(lin, 32)
    aura = [i for i in range(256) if bits[i >> 3] >> (i & 7) & 1]
    out = {'table': table, 'override': override, 'classes': classes, 'auraSet': aura}
    out['cases'] = handler_cases(e, table, classes[12], int(sys.argv[2]) if len(sys.argv) > 2 else 60)
    more(e, out, int(sys.argv[2]) if len(sys.argv) > 2 else 60)
    json.dump(out, sys.stdout, indent=0)


# The cells the class-12 handlers read and write (docs/re/sotsb-party.md §6): save roll, pending effect, damage,
# element mask, rate, DS:87D7 [?], spell, damage dice, attack roll, save type, last save. DS:7523 (the game-saved flag)
# is read by handler 0x36 in place of DS:87E8 (Curse's bug, fixed in Core): the cases set it equal to DS:87E8.
CELLS = [0x87D2, 0x87D3, 0x87D4, 0x87D5, 0x87D6, 0x87D7, 0x87D8, 0x87D9, 0x87DF, 0x87E7, 0x87E8]
REC = 0x1B7


def handler_cases(e, table, ids, n):
    """Each class-12 handler called directly through its table entry (creature var, record, removed = 0) on a random
    creature (the carrier), a random current character DS:7D38 and a random 9-byte effect record; the cells random."""
    import random
    rng = random.Random(155)
    cases = []
    crea, cur, node, var = e.alloc(REC), e.alloc(REC), e.alloc(9), e.alloc(4)
    for hid in ids:
        for k in range(n):
            c = bytearray(rng.randrange(256) for _ in range(REC))
            u = bytearray(rng.randrange(256) for _ in range(REC))
            # the bytes the handlers test, in their ranges most of the time: alignment, side, Constitution (the band
            # edges included), the save type 0..4, the last save 0 / 1, the spell 0x0F, the element bits
            if k % 4 != 3:
                u[0x120] = rng.randrange(9)
                c[0x1A8] = rng.randrange(2)
                c[0x19] = rng.choice([3, 4, 6, 7, 10, 11, 13, 14, 17, 18, 20, 21, rng.randrange(25)])
            r = bytearray(rng.randrange(256) for _ in range(9))
            r[0] = hid
            cells = [rng.randrange(256) for _ in CELLS]
            if k % 3 == 0:
                cells[CELLS.index(0x87D8)] = 0x0F
            if k % 4 != 3:
                cells[CELLS.index(0x87E7)] = rng.randrange(5)
                cells[CELLS.index(0x87E8)] = rng.randrange(2)
                cells[CELLS.index(0x87D5)] = rng.randrange(16)
            e.wb(crea[0] * 16, c)
            e.wb(cur[0] * 16, u)
            e.wb(node[0] * 16, r)
            e.wb(var[0] * 16, struct.pack('<HH', 0, crea[0]))
            e.set_dsptr(0x7D38, cur)
            for a, v in zip(CELLS, cells):
                e.set_dsb(a, v)
            e.set_dsb(0x7523, cells[CELLS.index(0x87E8)])
            off, seg = struct.unpack('<HH', e.rb(e.ds(TABLE + 4 * hid), 4))
            e.call((seg, off), [var[0], 0, node[0], 0, 0])
            after = e.rb(crea[0] * 16, REC)
            cases.append({'id': hid, 'creature': c.hex(), 'current': u.hex(), 'record': r.hex(), 'cells': cells,
                          'cellsAfter': [e.dsb(a) for a in CELLS],
                          'changed': [[i, after[i]] for i in range(REC) if after[i] != c[i]],
                          'recordAfter': e.rb(node[0] * 16, 9).hex()})
    return cases


# ---- the other classes' handlers (read s156) -------------------------------------------------------------------------
# The ids below are run straight through their table entry like the class-12 ones, on a carrier with its effect list
# (+0xFB, 9-byte nodes, next at +5) and combat record (+0x1A1; +0x0A the other creature), the current character DS:7D38
# (the carrier itself in a quarter of the cases) with its readied weapon and ammunition pointers (+0x165, +0x191, +0x195,
# filled as Core's FightRules.Equipment reads the item list), and an other creature. Run for real: the effect nullify
# tpov_00a4:007f, the first-record search tpov_0151:28c8, the combat-record clear tpov_0151:2dec, the weapon pick
# tpov_00a4:1381 / tpov_0151:34fd. Trapped: the dice tpov_0145:11c6 (answered from the case, logged).
MORE_IDS = [0x01, 0x02, 0x04, 0x06, 0x07, 0x12, 0x19, 0x1A, 0x1B, 0x1D, 0x1F, 0x25, 0x2A, 0x2F, 0x30, 0x33, 0x34, 0x35,
            0x39, 0x3C, 0x3F, 0x45, 0x47, 0x49, 0x4A, 0x59, 0x5A, 0x5C, 0x5D, 0x5F, 0x60, 0x62, 0x63, 0x67, 0x6A,
            0x0B, 0x15, 0x27]
# the handlers with call-outs (read s156): every call-out trapped and logged with its arguments, the creatures as
# indexes (0 the carrier, 1 the current character, 2 the other creature, -1 nil), the saving throws and distances
# answered from the case
CALLOUT_IDS = [0x03, 0x1C, 0x1E, 0x20, 0x23, 0x29, 0x38, 0x40, 0x41, 0x4B, 0x4F, 0x52, 0x56, 0x58, 0x69, 0x6C, 0x70,
               0x43, 0x4D, 0x6B, 0x3A, 0x46, 0x51, 0x50,
               0x0F, 0x16, 0x22, 0x2B, 0x2C, 0x3E, 0x44, 0x61, 0x6E, 0x6F, 0x71, 0x78]
MORE_IDS += CALLOUT_IDS
SAVE, REMOVE, STATUS, ADD, ADDMSG, DAMAGE = 0x36F1F, 0x35E8E, 0x35DE8, 0x3701D, 0x37EB0, 0x37B6C
MESSAGE, CLEAR, DISTANCE, RECALC, REDISPLAY, CALL = 0x3A860, 0x39978, 0x3AE61, 0x3A292, 0x38DE0, 0x3620B
POOL2 = [0x40, 0x37, 0x5C, 0x6F, 0x18, 0x01]
# display only (not logged): the delay tpov_0151:1a11, the missile :1a5e, the squares tpov_018b:0bb0 / :0bd8 / :0c00;
# the foe search tpov_0186:08d1 (logged, answered with the other creature in the slot list's pick DS:86D6)
DISPLAY = {0x39B62: 2, 0x39BAF: 12, 0x42380: 4, 0x423A8: 4, 0x423D0: 4}
FOE = 0x414F2
# also trapped for 0x0B / 0x15 / 0x27 (read s156): the message line tpov_0151:173f(pause, row, text, creature) and
# the team count tpov_0151:2b1c, both logged; 0x0B's cases are half of them a removal (removed = 1)
LINE, TEAMS = 0x39890, 0x3AC6D
# DS cells: 87D2..87E2 (save roll .. morale), 87E7 save type, 87E8 last save, 8DC7 (handler 0x59's test), 7D44
MORE_CELLS = list(range(0x87D2, 0x87E3)) + [0x87E7, 0x87E8, 0x8DC7, 0x7D44]  # 7D44: Haste sets it
DICE = 0x36FAE
ITEM = 0x43
COMBAT = 22
POOL = [0x18, 0x40, 0x37, 0x0B, 0x1C, 0x23, 0x6F, 0x01]


def more(e, out, n):
    import random
    rng = random.Random(156)
    out['spells'] = e.rb(e.ds(0x449D), 16 * 256).hex()
    out['items'] = e.rb(e.ds(0x7524), 0x800).hex()
    items = e.rb(e.ds(0x7524), 0x800)
    weapons = [t for t in range(1, 0x80) if items[16 * t] == 0]
    dice = []
    log = []

    def dice_trap(em):
        a0, a2 = em.arg(0) & 0xFF, em.arg(2) & 0xFF
        v = dice.pop(0) if dice else 1
        log.append(['dice', a2, a0, v])
        em.pop_ret(4, v)
    e.trap_ovr(DICE, dice_trap)
    crea, cur, oth = e.alloc(REC), e.alloc(REC), e.alloc(REC)
    crec, urec, orec = e.alloc(COMBAT + 10), e.alloc(COMBAT + 10), e.alloc(COMBAT + 10)
    nodes = [e.alloc(16) for _ in range(4)]
    onodes = [e.alloc(16) for _ in range(2)]
    answers = {'saves': [], 'dists': [], 'picks': [], 'dirs': [], 'heals': []}

    def who(em, k):
        off, seg = em.arg(k), em.arg(k + 2)
        if (seg, off) == (0, 0):
            return -1
        if off != 0:
            return -2
        return {crea[0]: 0, cur[0]: 1, oth[0]: 2}.get(seg, -2)

    def node_at(em, k):
        off, seg = em.arg(k), em.arg(k + 2)
        if (seg, off) == (0, 0):
            return -1
        return next((i for i, q in enumerate(nodes) if q[0] == seg and off == 0), -2)

    def answer(key, em, nargs):
        v = answers[key].pop(0) if answers[key] else 0
        em.pop_ret(nargs, v)
        return v

    def t(entry, nargs, ax=None):
        def f(em):
            log.append(entry(em))
            em.pop_ret(nargs, ax)
        return f
    e.trap_ovr(LINE, t(lambda em: ['line', em.arg(0) & 0xFF, em.arg(2) & 0xFF, who(em, 8)], 12))
    e.trap_ovr(TEAMS, t(lambda em: ['teams'], 0))
    e.trap_ovr(REMOVE, t(lambda em: ['remove', em.arg(4) & 0xFF, who(em, 6), node_at(em, 0)], 10))
    e.trap_ovr(STATUS, t(lambda em: ['status', em.arg(4) & 0xFF, who(em, 6)], 10))
    e.trap_ovr(ADD, t(lambda em: ['add', em.arg(6) & 0xFF, em.arg(4), em.arg(2) & 0xFF, em.arg(0) & 0xFF,
                                  who(em, 8)], 12))
    e.trap_ovr(ADDMSG, t(lambda em: ['addmsg', em.arg(14) & 0xFF, em.arg(12), em.arg(10) & 0xFF, em.arg(8) & 0xFF,
                                     em.arg(4) & 0xFF, em.arg(6) & 0xFF, who(em, 16)], 20))
    e.trap_ovr(DAMAGE, t(lambda em: ['damage', em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0) & 0xFF, who(em, 6)], 10))
    e.trap_ovr(MESSAGE, t(lambda em: ['msg', em.arg(4) & 0xFF, who(em, 6)], 10))
    e.trap_ovr(CLEAR, t(lambda em: ['clear'], 0))
    e.trap_ovr(RECALC, t(lambda em: ['recalc', who(em, 0)], 4))
    e.trap_ovr(REDISPLAY, t(lambda em: ['redisplay', who(em, 0)], 4))

    def call(em):
        off, seg = em.arg(6), em.arg(8)
        cr_ = struct.unpack('<HH', em.rb(seg * 16 + off, 4))
        w = {crea[0]: 0, cur[0]: 1, oth[0]: 2}.get(cr_[1], -2) if cr_[0] == 0 else -2
        log.append(['call', em.arg(10) & 0xFF, w, em.arg(0) & 0xFF])
        em.pop_ret(12)
    e.trap_ovr(CALL, call)

    def save(em):
        log.append(['save', em.arg(2) & 0xFF, em.arg(0) & 0xFF, who(em, 4)])
        answer('saves', em, 8)

    def dist(em):
        log.append(['dist', who(em, 0), who(em, 4)])
        answer('dists', em, 8)
    for a, nb in DISPLAY.items():
        e.trap_ovr(a, Emu.ret(nb, 0))

    def foe(em):
        log.append(['foe'])
        em.set_dsb(0x86D6, 1)
        em.wb(em.ds(0x8571 + 4), ptr(oth))
        em.pop_ret(14)
    e.trap_ovr(FOE, foe)

    # the target pick DS:8A8E(var found, 1, spell) (the routine the spell-table builder set): answered from the case,
    # the target DS:8C67 the other creature
    def pick(em):
        log.append(['pick', em.arg(6) & 0xFF])
        em.wb(em.arg(2) * 16 + em.arg(0), bytes([answers['picks'].pop(0) if answers['picks'] else 0]))
        em.wb(em.ds(0x8C67), ptr(oth))
        em.pop_ret(8)
    # the direction tpov_0151:38c8(to, from) (answered) and the turn tpov_018b:0ab9(0, 1, direction, creature): its
    # rules part (combat record +9 := direction) done here, its display left out
    def direction(em):
        log.append(['dir', who(em, 4), who(em, 0)])
        answer('dirs', em, 8)

    def face(em):
        log.append(['face', who(em, 6), em.arg(4) & 0xFF])
        off, seg = em.arg(6), em.arg(8)
        ro, rs = struct.unpack('<HH', em.rb(seg * 16 + off + 0x1A1, 4))
        em.wb(rs * 16 + ro + 9, bytes([em.arg(4) & 0xFF]))
        em.pop_ret(10)
    e.trap_ovr(0x3BA19, direction)
    # the panel tpov_0151:0987(current, creature), the healing tpov_0145:21bf(only below maximum, amount, creature)
    # (answered), its line tpov_0151:2a75(creature), the spell lost tpov_0151:149f(spell, creature)
    e.trap_ovr(0x38AD8, t(lambda em: ['panel', who(em, 2), em.arg(0) & 0xFF], 6))

    def heal(em):
        log.append(['heal', em.arg(2) & 0xFF, em.arg(0) & 0xFF, who(em, 4)])
        answer('heals', em, 8)
    e.trap_ovr(0x37FA7, heal)
    e.trap_ovr(0x3ABC6, t(lambda em: ['healed', who(em, 0)], 4))
    e.trap_ovr(0x395F0, t(lambda em: ['losespell', em.arg(0) & 0xFF, who(em, 2)], 6))
    e.trap_ovr(0x42289, face)
    poff, pseg = struct.unpack('<HH', e.rb(e.ds(0x8A8E), 4))
    e.trap_start(pseg, poff, pick)
    e.trap_ovr(SAVE, save)
    e.trap_ovr(DISTANCE, dist)
    its = [e.alloc(ITEM + 13) for _ in range(3)]
    var = e.alloc(4)

    def lin(p):
        return p[0] * 16

    def ptr(p):
        return struct.pack('<HH', 0, p[0]) if p else b'\0\0\0\0'
    cases = []
    for hid in MORE_IDS:
        for k in range(n):
            same = k % 4 == 0
            c = bytearray(rng.randrange(256) for _ in range(REC))
            u = c if same else bytearray(rng.randrange(256) for _ in range(REC))
            o = bytearray(rng.randrange(256) for _ in range(REC))
            # the flag bytes the handlers test, the race and the highest level
            for x in (c, u, o):
                if rng.random() < 0.6:
                    x[0x15D] = rng.choice([0, 1, 4, 0x20, 0x40, 0x80, 0x45, 0xFF])
                    x[0x15E] = rng.choice([0, 4, 0xFF])
                x[0x6B] = rng.choice([0, 1, 3, 6, 7, rng.randrange(256)])
                x[0xEE] = rng.choice([0, 3, 4, 10, 0x80, rng.randrange(256)])
            # effect list: the handler's own record among up to three others
            ef = [bytes([x]) + bytes(rng.randrange(256) for _ in range(8))
                  for x in rng.sample(POOL, rng.choice([0, 1, 2, 3]))]
            at = rng.randrange(len(ef) + 1)
            ef.insert(at, bytes([hid]) + bytes(rng.randrange(256) for _ in range(8)))
            # the current character's items: a weapon (ITEMS slot 0) and arrows / bolts, each readied or not
            ulist = []
            if rng.random() < 0.8:
                w = bytearray(rng.randrange(256) for _ in range(ITEM))
                w[0x2E] = rng.choice(weapons)
                w[0x34] = rng.choice([1, 1, 1, 0])
                w[0x32] = rng.choice([0, 1, 2, 3, 4, 0xFF, 0xFE, rng.randrange(256)])
                ulist.append(w)
            for t in (0x49, 0x1C):
                if rng.random() < 0.3:
                    a = bytearray(rng.randrange(256) for _ in range(ITEM))
                    a[0x2E] = t
                    a[0x34] = rng.choice([1, 0])
                    a[0x32] = rng.choice([0, 1, 3, 0xFF])
                    ulist.append(a)
            cells = [rng.randrange(256) for _ in MORE_CELLS]
            if k % 3 == 0:
                cells[MORE_CELLS.index(0x87D8)] = rng.choice([0, rng.randrange(1, 0x76)])
            if k % 4 != 3:
                cells[MORE_CELLS.index(0x87D5)] = rng.randrange(64)
                cells[MORE_CELLS.index(0x87E7)] = rng.randrange(5)
                cells[MORE_CELLS.index(0x8DC7)] = rng.choice([0, 0, 1])
                cells[MORE_CELLS.index(0x87DF)] = rng.choice([0, rng.randrange(256)])
                cells[MORE_CELLS.index(0x87D3)] = rng.choice([0, 0x0B, 0x35, 0x34, 0x37, 0x6F, hid, rng.randrange(256)])
            cr = bytearray(rng.randrange(256) for _ in range(COMBAT))
            ur = bytearray(rng.randrange(256) for _ in range(COMBAT))
            if rng.random() < 0.5:
                cr[3] = 0
            if k % 3 == 0:
                cr[2] = 0  # item use not allowed: Silence 0x15 shows no message
            dice[:] = [rng.randrange(1, 101) for _ in range(4)]
            removed = 1 if hid == 0x0B and k % 2 == 1 else 0
            if hid in (0x6E, 0x6F, 0x78) and k % 2 == 0:
                removed = 1  # they act on removal only
            if hid in (0x03, 0x1C, 0x38, 0x4F, 0x4D, 0x6B) and k % 3 == 2:
                removed = 1  # 0x03 and 0x4F run removed or not; 0x38 removes its record in a fight
            if hid == 0x0B and rng.random() < 0.4:
                c[0xFF] = rng.choice([0xB3, 0x7F, 0x80, 0])
            # the call-out handlers' own draws (their own seed: the cases above stay as they were)
            extra = {}
            if hid in CALLOUT_IDS:
                r2 = random.Random(hid * 1000 + k)
                answers['saves'] = [r2.randrange(2) for _ in range(6)]
                answers['dists'] = [r2.choice([0, 1, 1, 2, 3, 5, 10, 11, 12]) for _ in range(4)]
                answers['picks'] = [r2.choice([0, 1, 1]) for _ in range(2)]
                answers['dirs'] = [r2.randrange(8) for _ in range(2)]
                answers['heals'] = [r2.randrange(2) for _ in range(2)]
                extra = {'saves': list(answers['saves']), 'dists': list(answers['dists']), 'picks': list(answers['picks']), 'dirs': list(answers['dirs']), 'heals': list(answers['heals']),
                         'mode': r2.choice([5, 5, 0]),
                         'otherEffects': [bytes([x]) .hex() + bytes(r2.randrange(256) for _ in range(8)).hex()
                                          for x in r2.sample(POOL2, r2.choice([0, 1, 1, 2]))]}
                for x in (c, o) if same else (c, u, o):
                    x[0x15D] = r2.choice([0, 1, 8, 9, 0xFF, r2.randrange(256)])
                    x[0x15E] = r2.choice([0, 1, 0xFF, r2.randrange(256)])
                    x[0x1A8] = r2.randrange(2)
                    x[0xEE] = r2.choice([0, 4, 5, 0x80, r2.randrange(256)])
                c[0x1AD], c[0x1AE] = r2.randrange(4), r2.randrange(4)
                if hid == 0x3A:  # the gaze's mirror: 0x3B on the carrier, 0x48 on the target
                    if len(ef) < 4 and r2.random() < 0.6:
                        ef.append(bytes([0x3B]) + bytes(r2.randrange(256) for _ in range(8)))
                    if len(extra['otherEffects']) < 2 and r2.random() < 0.6:
                        extra['otherEffects'].append(bytes([0x48]).hex() + bytes(r2.randrange(256) for _ in range(8)).hex())
                ef[at] = ef[at][:3] + bytes([r2.choice([0x10, 0x20, 0x31, 0x45, r2.randrange(256)])]) + ef[at][4:]
                cr[2] = r2.choice([0, 1])
                if hid == 0x43:
                    c[0x121] = r2.choice([0, 1, 2, 4])
                    cells[MORE_CELLS.index(0x8DC7)] = r2.choice([0, 1, 2, 3, 5])
                if hid in (0x4D, 0x6B, 0x6F):
                    c[0xFF] = r2.choice([0, 0x7F, 0x80, 0xB2, 0xB3, 0xFF])
                if hid in (0x0F, 0x2B, 0x2C, 0x3E):
                    cells[MORE_CELLS.index(0x87DC)] = r2.choice([0, 0, 1])  # the lock
                    c[0x1B5] = r2.choice([0, 1, 2, 5])
                    c[0x11] = r2.choice([2, 3, 4, 10])
            case = {**extra, 'removed': removed, 'id': hid, 'same': int(same), 'creature': c.hex(), 'current': u.hex(), 'other': o.hex(),
                    'combat': cr.hex(), 'currentCombat': ur.hex(), 'effects': [x.hex() for x in ef], 'node': at,
                    'items': [x.hex() for x in ulist], 'cells': cells, 'dice': list(dice)}
            up = crea if same else cur
            for i, x in enumerate(ef):
                e.wb(lin(nodes[i]), bytearray(x[:5]) + (ptr(nodes[i + 1]) if i + 1 < len(ef) else b'\0\0\0\0'))
            c2 = bytearray(c)
            c2[0xFB:0xFF] = ptr(nodes[0])
            c2[0x1A1:0x1A5] = ptr(crec)
            if same:
                u2 = c2
            else:
                u2 = bytearray(u)
                u2[0x1A1:0x1A5] = ptr(urec)
                u2[0xFB:0xFF] = b'\0\0\0\0'
            slots = [None] * 13
            for i, it in enumerate(ulist):
                e.wb(lin(its[i]), it)
                if it[0x34]:
                    s = items[16 * (it[0x2E] & 0x7F)]
                    if s <= 8:
                        slots[s] = its[i]
                    elif s == 9:
                        if slots[9] is None:
                            slots[9] = its[i]
                        elif slots[10] is None:
                            slots[10] = its[i]
                    if it[0x2E] == 0x49:
                        slots[11] = its[i]
                    if it[0x2E] == 0x1C:
                        slots[12] = its[i]
            for s in range(13):
                u2[0x165 + 4 * s:0x169 + 4 * s] = ptr(slots[s])
            o2 = bytearray(o)
            o2[0xFB:0xFF] = b'\0\0\0\0'
            oef = [bytes.fromhex(x) for x in extra.get('otherEffects', [])]
            for i, x in enumerate(oef):
                e.wb(lin(onodes[i]), bytearray(x[:5]) + (ptr(onodes[i + 1]) if i + 1 < len(oef) else b'\0\0\0\0'))
            if oef:
                o2[0xFB:0xFF] = ptr(onodes[0])
            o2[0x1A1:0x1A5] = ptr(orec)
            # the party list DS:7D3C: carrier, current character, other creature (next at +0x19D)
            chain = [crea, oth] if same else [crea, cur, oth]
            for x, nxt in zip([c2, o2] if same else [c2, u2, o2], chain[1:] + [None]):
                x[0x19D:0x1A1] = ptr(nxt)
            e.set_dsptr(0x7D3C, crea)
            if 'mode' in extra:
                e.set_dsb(0x67E7, extra['mode'])
            e.wb(lin(crea), c2)
            if not same:
                e.wb(lin(cur), u2)
            e.wb(lin(oth), o2)
            cr2 = bytearray(cr)
            cr2[0x0A:0x0E] = ptr(oth)
            e.wb(lin(crec), cr2)
            ur2 = bytearray(ur)
            ur2[0x0A:0x0E] = ptr(crea)
            e.wb(lin(urec), ur2)
            orr = bytearray(ur)  # the other creature's combat record: the current character's bytes, +0x0A the carrier
            orr[0x0A:0x0E] = ptr(crea)
            e.wb(lin(orec), orr)
            e.wb(lin(var), ptr(crea))
            e.set_dsptr(0x7D38, up)
            for a, v in zip(MORE_CELLS, cells):
                e.set_dsb(a, v)
            e.wb(e.ds(0x87E3), b'\0\0\0\0')
            # no ITEMS entry of v1.30 has byte 7 bit 7 (handler 0x5A's test): half of 0x5A's cases set it on the
            # weapon's or the ammunition's type for the call (the case's 'itemPatch': type, value), then put it back
            patch = None
            if hid == 0x5A and ulist and k % 2 == 0:
                t = rng.choice(ulist)[0x2E] & 0x7F
                patch = [t, items[16 * t + 7] | 0x80]
                e.set_dsb(0x7524 + 16 * t + 7, patch[1])
                case['itemPatch'] = patch
            log.clear()
            off, seg = struct.unpack('<HH', e.rb(e.ds(TABLE + 4 * hid), 4))
            # the item-effect routine 0x78 gets an item record (67 bytes, its effect at +0x3D)
            recp = nodes[at]
            if hid == 0x78:
                itm = bytearray(random.Random(k).randrange(256) for _ in range(ITEM))
                e.wb(lin(its[2]), itm)
                recp = its[2]
                case['item'] = itm.hex()
            e.call((seg, off), [var[0], 0, recp[0], 0, removed])
            if patch:
                e.set_dsb(0x7524 + 16 * patch[0] + 7, items[16 * patch[0] + 7])
            skip = set(range(0xFB, 0xFF)) | set(range(0x1A1, 0x1A5)) | set(range(0x165, 0x199)) | set(range(0x19D, 0x1A1))

            def diff(before, p):
                a = e.rb(lin(p), REC)
                return [[i, a[i]] for i in range(REC) if a[i] != before[i] and i not in skip]
            res = {'cells': [e.dsb(a) for a in MORE_CELLS], 'creature': diff(c2, crea), 'other': diff(o2, oth),
                   'log': list(log)}
            if not same:
                res['current'] = diff(u2, cur)
            res['combat'] = e.rb(lin(crec), COMBAT).hex()
            q = e.rb(lin(crec) + 0x0A, 4)
            res['combatOther'] = 1 if q == ptr(oth) else (0 if q == b'\0\0\0\0' else -1)
            q = e.rb(e.ds(0x87E3), 4)
            res['otherCell'] = 1 if q == ptr(oth) else (0 if q == b'\0\0\0\0' else -1)
            res['effects'] = [e.rb(lin(nodes[i]), 5).hex() for i in range(len(ef))]
            if hid in CALLOUT_IDS:
                res['otherEffects'] = [e.rb(lin(onodes[i]), 5).hex() for i in range(len(oef))]
                for key, p in (('currentCombat', urec), ('otherCombat', orec)):
                    b = e.rb(lin(p), COMBAT)
                    res[key] = b.hex()
                    res[key + 'Other'] = 1 if b[0x0A:0x0E] == ptr(crea) else (0 if b[0x0A:0x0E] == b'\0\0\0\0' else -1)
            case['result'] = res
            cases.append(case)
    out['more'] = cases
    out['resist'] = resist_cases(e, rng, crea, cur, log, dice, 10 * n)
    out['addmsg'] = addmsg_cases(e, crea, cur, nodes, log, 10 * n)


def addmsg_cases(e, crea, cur, nodes, log, n):
    """The effect add with its message tpov_0145:20c8(text, saved, negates, on removal, param, minutes, id, creature)
    run for real (its trap lifted), with the class run tpov_0145:0466 real on a creature with no class-9 effect and no
    magic resistance; the record add tpov_0145:1235, the line, the message and the clear stay trapped and logged."""
    import random
    rng = random.Random(1560)
    e.traps[e.unit_linear(ADDMSG)[0]] = lambda em: None
    pool = [0x18, 0x01, 0x0B, 0x23, 0x6F, 0x37, 0x34]
    text = e.alloc(16)
    cases = []
    for k in range(n):
        c = bytearray(rng.randrange(256) for _ in range(REC))
        c[0x1A5] = 0
        ids = rng.sample(pool, rng.choice([0, 1, 2, 3]))
        ef = [bytes([x, rng.choice([0, 0, 5, 30, 200]), rng.choice([0, 0, 1]), rng.randrange(256), rng.randrange(2)])
              for x in ids]
        args = {'id': rng.choice([0] + ids + [rng.choice(pool)]), 'minutes': rng.choice([0, 1, 10, 30, 300]),
                'param': rng.randrange(256), 'onRemove': rng.randrange(2), 'saved': rng.randrange(2),
                'negates': rng.choice([0, 1, 2]), 'text': rng.choice([0, 3])}
        for i, x in enumerate(ef):
            e.wb(nodes[i][0] * 16, x + (struct.pack('<HH', 0, nodes[i + 1][0]) if i + 1 < len(ef) else b'\0\0\0\0'))
        c2 = bytearray(c)
        c2[0xFB:0xFF] = struct.pack('<HH', 0, nodes[0][0]) if ef else b'\0\0\0\0'
        e.wb(crea[0] * 16, c2)
        e.set_dsptr(0x7D38, crea)
        e.wb(text[0] * 16, bytes([args['text']]) + b'abc')
        log.clear()
        e.call(ADDMSG, [crea[0], 0, args['id'], args['minutes'], args['param'], args['onRemove'], args['negates'],
                        args['saved'], text[0], 0])
        cases.append({'effects': [x.hex() for x in ef], **args,
                      'result': {'log': list(log), 'pending': e.dsb(0x87D3),
                                 'effects': [e.rb(nodes[i][0] * 16, 5).hex() for i in range(len(ef))]}})
    return cases


def resist_cases(e, rng, crea, cur, log, dice, n):
    """The magic resistance tpov_0145:01e1(creature) (classes 6 and 9 run it first) called directly, its trap of the
    class run lifted: the creature's 0x1A5, the cells 87D3 / 87D4 / 87D5 / 87D8, the current character's levels
    0x111..0x11D, 0xEF and race 0x6B (the casting level tpov_0151:2e86 and its old-class test tpov_0164:0d6b), DS:8D99
    random; the 1d100 answered from the case."""
    e.traps[e.unit_linear(RESIST)[0]] = lambda em: None
    cells_at = [0x87D3, 0x87D4, 0x87D5, 0x87D8, 0x8D99]
    cases = []
    for k in range(n):
        same = k % 5 == 0
        c = bytearray(rng.randrange(256) for _ in range(REC))
        u = c if same else bytearray(rng.randrange(256) for _ in range(REC))
        c[0x1A5] = rng.choice([0, 5, 10, 20, 35, 50, 90, 100, rng.randrange(256)])
        for i in range(0x111, 0x11F):
            u[i] = rng.choice([0, 0, 1, 3, 7, 8, 9, 12, 15, rng.randrange(256)])
        u[0x6B] = rng.choice([6, 6, 1, rng.randrange(256)])
        u[0xEF] = rng.choice([0, 1, 5, 9, 12, rng.randrange(256)])
        cells = [rng.choice([0, 0x5B, 0x52, rng.randrange(1, 256)]), rng.choice([0, 0, rng.randrange(256)]),
                 rng.choice([0, 8, rng.randrange(256)]), rng.choice([0, rng.randrange(1, 0x76), rng.randrange(256)]),
                 rng.choice([0, 0, 1])]
        dice[:] = [rng.randrange(1, 101)]
        e.wb(crea[0] * 16, c)
        if not same:
            e.wb(cur[0] * 16, u)
        e.set_dsptr(0x7D38, crea if same else cur)
        for a, v in zip(cells_at, cells):
            e.set_dsb(a, v)
        log.clear()
        e.call(RESIST, [crea[0], 0])
        cases.append({'same': int(same), 'creature': c[0x1A5], 'levels': u[0x111:0x11F].hex(), 'race': u[0x6B],
                      'levelAtChange': u[0xEF], 'cells': cells,
                      'dice': dice_used(log), 'cellsAfter': [e.dsb(a) for a in cells_at]})
    return cases


def dice_used(log):
    return [x[3] for x in log if x[0] == 'dice']


# ---- the handlers read s156 (lane X): 0x17, 0x42, 0x64, 0x53 / 0x68, and the damage tpov_0145:1d84 --------------------
# sotsb_handler_oracle.py GAMEDIR --late > handlers_late.json (private fixture sotsb/program-v1.30/handlers_late.json)
GETMEM, FREEMEM = 0xC8F9, 0xC911  # START: System.GetMem(size) -> far pointer, System.FreeMem(var p, size)
READY, LOSE_ITEM, ADD_ITEM = 0x28D70, 0x3966C, 0x3979F  # tpov_0100:1c0f, tpov_0151:151b, tpov_0151:164e


def late(e):
    import random
    log = []

    def getmem(em):
        seg, off = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(2, off)
    e.trap_start(0, GETMEM, getmem)
    e.trap_start(0, FREEMEM, Emu.ret(6))
    out = {'hammer': hammer_cases(e, random.Random(1561), log, 400)}
    out['damage'] = damage_cases(e, random.Random(1562), log, 1200)
    return out


DROP_EFFECTS, LEAVE_MAP, PAUSE = 0x371D1, 0x425BB, 0x5FF7  # tpov_0145:13e9, tpov_018b:0deb, root:5ff7


def damage_cases(e, rng, log, n):
    """The non-weapon damage tpov_0145:1d84(saved, reduction, damage, creature) called directly. Run for real: the
    damage itself tpov_0151:2953, the combat-record clear tpov_0151:2dec, the strings. Trapped and logged: the class
    runs tpov_0145:0466 (class), the message tpov_0151:270f, the line tpov_0151:173f, the spell lost tpov_0151:149f, the
    effect drop tpov_0145:13e9, the map removal tpov_018b:0deb, the pause root:5ff7, the clear tpov_0151:1827. The
    creature: HP 0x1B5, status 0x1A6, in play 0x1A7, side 0x1A8 and its combat record (+0 spell, +1 cast allowed, +3
    initiative, +6, +7, +0x0E) random; DS:67E7 0 or 5; the team counts DS:87CC / 87CD; the element mask DS:87D5."""
    crea = e.alloc(REC)
    crec = e.alloc(COMBAT + 10)
    var = e.alloc(4)
    e.e_crea = crea

    def who(em, k):
        off, seg = em.arg(k), em.arg(k + 2)
        return 0 if (seg, off) == (crea[0], 0) else -2

    def cls(em):
        off, seg = em.arg(2), em.arg(4)
        p = struct.unpack('<HH', em.rb(seg * 16 + off, 4))
        log.append(['class', em.arg(0) & 0xFF, 0 if p == (0, crea[0]) else -2])
        em.pop_ret(6)
    e.trap_ovr(DISPATCH, cls)
    e.trap_ovr(MESSAGE, lambda em: (log.append(['msg', em.arg(4) & 0xFF, who(em, 6)]), em.pop_ret(10)))
    e.trap_ovr(LINE, lambda em: (log.append(['line', em.arg(0) & 0xFF, em.arg(2) & 0xFF, who(em, 8)]), em.pop_ret(12)))
    e.trap_ovr(0x395F0, lambda em: (log.append(['losespell', em.arg(0) & 0xFF, who(em, 2)]), em.pop_ret(6)))
    e.trap_ovr(DROP_EFFECTS, lambda em: (log.append(['drop', who(em, 0)]), em.pop_ret(4)))
    e.trap_ovr(LEAVE_MAP, lambda em: (log.append(['leave', who(em, 0)]), em.pop_ret(4)))
    e.trap_ovr(CLEAR, lambda em: (log.append(['clear']), em.pop_ret(0)))
    e.trap_start(0, PAUSE, lambda em: (log.append(['pause']), em.pop_ret(0)))
    cases = []
    for k in range(n):
        c = bytearray(rng.randrange(256) for _ in range(REC))
        c[0x1B5] = rng.choice([0, 1, 5, 10, 30, 100, rng.randrange(256)])
        c[0x1A6] = rng.choice([0, 0, 0, 1, 4, 5, 6, 10, rng.randrange(256)])
        c[0x1A7] = rng.choice([1, 1, 1, 0])
        c[0x1A8] = rng.choice([0, 1])
        c[0xFB:0xFF] = b'\0\0\0\0'
        c[0x1A1:0x1A5] = struct.pack('<HH', 0, crec[0])
        r = bytearray(rng.randrange(256) for _ in range(COMBAT))
        r[0] = rng.choice([0, 0, 5, 0x20])
        args = {'damage': rng.choice([0, 1, 2, 5, 9, 10, 20, 40, rng.randrange(256)]), 'reduction': rng.choice([0, 1, 2, 3]),
                'saved': rng.choice([0, 1]), 'mode': rng.choice([0, 5, 5]), 'teams': [rng.randrange(1, 9), rng.randrange(1, 9)],
                'mask': rng.choice([0, 1, 2, 4, 8, 9, 0x10, 0x11, rng.randrange(256)])}
        e.wb(crea[0] * 16, c)
        e.wb(crec[0] * 16, r)
        e.set_dsb(0x67E7, args['mode'])
        e.set_dsb(0x87CC, args['teams'][0])
        e.set_dsb(0x87CD, args['teams'][1])
        e.set_dsb(0x87D5, args['mask'])
        e.set_dsb(0x7DD5, 10)
        log.clear()
        e.call(DAMAGE, [crea[0], 0, args['damage'], args['reduction'], args['saved']])
        after = e.rb(crea[0] * 16, REC)
        cases.append({**args, 'hp': c[0x1B5], 'status': c[0x1A6], 'inPlay': c[0x1A7], 'side': c[0x1A8],
                      'combat': r.hex(),
                      'result': {'log': list(log), 'hp': after[0x1B5], 'status': after[0x1A6], 'inPlay': after[0x1A7],
                                 'combat': e.rb(crec[0] * 16, COMBAT).hex(), 'pending': e.dsb(0x87D4),
                                 'teams': [e.dsb(0x87CC), e.dsb(0x87CD)]}})
    return cases


def hammer_cases(e, rng, log, n):
    """Handler 0x17 tpov_00a4:080a (Spiritual Hammer's item) straight through its table entry: the creature's item list
    (0x161, next at +0x2A; count 0x160) of 0..17 items, the hammer (type 6, +0x31 = 0x79) among them or not, decoys
    (type 6 with another +0x31, another type with 0x79), the weapon slot 0x165 nil or an item; removed 0 / 1. Run for
    real: the item search, the add tpov_0151:164e (GetMem from the arena), the removal tpov_0151:151b (FreeMem a no-op).
    Trapped and logged: Ready tpov_0100:1c0f (the item's index in the list after the call, and DS:7D38: 0 the
    creature, 1 the current character), the line tpov_0151:173f, the recalculation tpov_0151:2141."""
    crea, cur = e.alloc(REC), e.alloc(REC)
    var = e.alloc(4)
    lists = []

    def ptr(p):
        return struct.pack('<HH', 0, p[0]) if p else b'\0\0\0\0'

    def walk():
        res = []
        off, seg = struct.unpack('<HH', e.rb(crea[0] * 16 + 0x161, 4))
        while (off, seg) != (0, 0):
            res.append((seg, off))
            off, seg = struct.unpack('<HH', e.rb(seg * 16 + off + 0x2A, 4))
        return res

    def who(em, k):
        off, seg = em.arg(k), em.arg(k + 2)
        return {(crea[0], 0): 0, (cur[0], 0): 1, (0, 0): -1}.get((seg, off), -2)

    def ready(em):
        off, seg = em.arg(0), em.arg(2)
        lst = walk()
        d = struct.unpack('<HH', em.rb(em.ds(0x7D38), 4))
        log.append(['ready', lst.index((seg, off)) if (seg, off) in lst else -1,
                    {(0, crea[0]): 0, (0, cur[0]): 1}.get(d, -2)])
        em.pop_ret(4)
    e.trap_ovr(READY, ready)
    e.trap_ovr(LINE, lambda em: (log.append(['line', em.arg(0) & 0xFF, em.arg(2) & 0xFF, who(em, 8)]), em.pop_ret(12)))
    e.trap_ovr(RECALC, lambda em: (log.append(['recalc', who(em, 0)]), em.pop_ret(4)))
    off, seg = struct.unpack('<HH', e.rb(e.ds(TABLE + 4 * 0x17), 4))
    cases = []
    for k in range(n):
        c = bytearray(rng.randrange(256) for _ in range(REC))
        count = rng.choice([0, 1, 2, 3, 5, 15, 16, 17])
        items = []
        for i in range(count):
            it = bytearray(rng.randrange(256) for _ in range(ITEM))
            kind = rng.random()
            if kind < 0.15:
                it[0x2E], it[0x31] = 6, 0x79
            elif kind < 0.3:
                it[0x2E] = 6
                it[0x31] = rng.choice([0x78, 0x7A, 0, 0xF3])
            elif kind < 0.45:
                it[0x31] = 0x79
                it[0x2E] = rng.choice([0x14, 5, 7, 0x86])
            items.append(it)
        c[0x160] = rng.choice([count, count, min(count, 15), 16])
        removed = rng.choice([0, 0, 1])
        e.reset_heap()
        crea, cur = e.alloc(REC), e.alloc(REC)
        var = e.alloc(4)
        cells = [e.alloc(ITEM) for _ in items]
        for i, it in enumerate(items):
            b = bytearray(it)
            b[0x2A:0x2E] = ptr(cells[i + 1]) if i + 1 < len(items) else b'\0\0\0\0'
            e.wb(cells[i][0] * 16, b)
        c2 = bytearray(c)
        c2[0x161:0x165] = ptr(cells[0]) if items else b'\0\0\0\0'
        weapon = rng.choice([-1, -1] + list(range(len(items))))
        c2[0x165:0x169] = ptr(cells[weapon]) if weapon >= 0 else b'\0\0\0\0'
        e.wb(crea[0] * 16, c2)
        e.wb(cur[0] * 16, bytearray(rng.randrange(256) for _ in range(REC)))
        e.wb(var[0] * 16, ptr(crea))
        e.set_dsptr(0x7D38, cur)
        e.set_dsb(0x67E7, rng.choice([0, 5]))
        log.clear()
        e.call((seg, off), [var[0], 0, 0, 0, removed])
        after = [e.rb(s_ * 16 + o_, ITEM) for s_, o_ in walk()]
        d = struct.unpack('<HH', e.rb(e.ds(0x7D38), 4))
        cases.append({'items': [x.hex() for x in items], 'count': c2[0x160], 'weapon': weapon, 'removed': removed,
                      'mode': e.dsb(0x67E7),
                      'result': {'log': list(log), 'items': [x[:0x2A].hex() + x[0x2E:].hex() for x in after],
                                 'count': e.rb(crea[0] * 16 + 0x160, 1)[0],
                                 'current': {(0, crea[0]): 0, (0, cur[0]): 1}.get(d, -2)}})
    return cases


if __name__ == '__main__':
    main()
