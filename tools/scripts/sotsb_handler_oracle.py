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


if __name__ == '__main__':
    main()
