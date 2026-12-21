#!/usr/bin/env python3
"""Champions of Krynn v1.2: the spell lists tpov_00ba:0b21(mode) (GAME.OVR 0x2E72C) run by the program itself
(cok_oracle.CokEmu, unicorn) on made-up characters, for GoldBox.Core's CokSpellListProgramTests (docs/re/cok-spells.md).

Usage: python3 -P cok_spelllist_oracle.py [GAMEDIR] OUT.json   (GAMEDIR or $GOLDBOX_COK_DIR; needs unicorn 2.x)

Modes 0 (in memory), 5 (to memorise) and 1 (in the book): each case is one random record as the current one
(DS:6096) with memorised bytes +0x1E..+0x57 (ids 1..0x6B, some with 0x80), book bytes +0x63..+0xCD, INT +0x13 and
WIS +0x15, small signed levels +0xF9..+0x108, the race +0x5A (6 sometimes), the armour words +0x14F/+0x151 (mostly
0) and +0xD7 (the second class test); DS:4B49 is 0 or 5 (a fight). Out: 0b21's AL, the nodes from DS:46FC (text,
heading flag +0x29), the ids DS:473A and counts DS:4700 (0x3A bytes each). Nothing from the game is stored: inputs
are random and the output is the program's answers (the node text is reduced to "H<digit>" or "*"/count).

Scroll modes 2, 3 and 6 (s226, :0981 / :0a6f): each case adds the reader's item list (+0x143, 0x3F bytes an item,
linked at +0x2A; types 0x27/0x28 mostly, random +0x35 and spell bytes +0x3C..+0x3E), the reader's effect list (+0xE3,
ids only), +0x5E (1, 2 or other) and the class byte of each type used (ITEMS byte 0, DS:5886 + 16·type, made up); mode
2 reads the first item through DS:6E36. Out as above, plus each row's item (DS:4774, an index into the case's items;
modes 3 and 6) and every item's +0x35 afterwards.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC, NEXT  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

LIST = 0x2DC0B + 0xB21
ITEM, ITEMS, EFFECTS, ITEMTABLE, CURITEM, ROWITEMS = 0x3F, 0x143, 0xE3, 0x5886, 0x6E36, 0x4774
NODES, IDS, COUNTS, FIGHT = 0x46FC, 0x473A, 0x4700, 0x4B49
GETMEM = 0xA69F     # START.EXE root:a69f, served from the emulator's arena (as cok_items_oracle.py)


def getmem(em):
    seg, off = em.alloc(max(em.arg(0), 1))
    em.pop_ret(2, off)
    em.uc.reg_write(UC_X86_REG_DX, seg)


def record(rng):
    r = bytearray(rng.randrange(256) for _ in range(REC))
    r[NEXT:NEXT + 4] = bytes(4)
    for i in range(0x3A):
        r[0x1E + i] = rng.choice([0, 0, 0, rng.randrange(1, 0x6C), rng.randrange(1, 0x6C) | 0x80,
                                  rng.randrange(0x65, 0x6C)])
    for i in range(1, 0x6C):
        r[0x62 + i] = rng.choice([0, 0, 0, 1])
    r[0x13], r[0x15] = rng.randrange(3, 19), rng.randrange(3, 19)
    for i in range(0xF9, 0x109):
        r[i] = rng.choice([0, 0, rng.randrange(1, 12), rng.randrange(1, 12), 0xFF])
    r[0x5A] = rng.choice([0, 1, 2, 6, 6, rng.randrange(256)])
    for o in (0x14F, 0x151):
        r[o:o + 2] = struct.pack('<H', rng.choice([0, 0, 0, rng.randrange(1, 0x10000)]))
    r[0xD7] = rng.choice([0, rng.randrange(1, 12), 0xFF, rng.randrange(256)])
    return bytes(r)


def scroll_case(rng, least):
    rec = bytearray(record(rng))
    rec[0x5E] = rng.choice([1, 2, 1, 2, 0, 3])
    for o in (0xF9, 0x101, 0xD7):
        rec[o] = rng.choice([0, 0, 1, 5, 0xFF, rng.randrange(256)])
    items = []
    for _ in range(max(least, rng.choice([0, 1, 1, 2, 3, 4, 6]))):
        it = bytearray(rng.randrange(256) for _ in range(ITEM))
        it[0x2E] = rng.choice([0x27, 0x28, 0x27, 0x28, rng.randrange(256)])
        it[0x35] = rng.choice([0, 0x20, 0x10, 0x30, 0x21, 0x14, 0x28, rng.randrange(256)])
        for k in range(3):
            it[0x3C + k] = rng.choice([0, 0, rng.randrange(1, 0x6C), rng.randrange(1, 0x6C), rng.randrange(1, 0x6C) | 0x80,
                                       0x80])
        items.append(bytes(it))
    fx = [rng.choice([0x10, rng.randrange(1, 0x40)]) for _ in range(rng.choice([0, 0, 1, 2]))]
    classes = {t: rng.choice([12, 12, rng.randrange(0, 20)]) for t in sorted({i[0x2E] for i in items})}
    return bytes(rec), items, fx, classes


def run_scrolls(e, mode, rec, items, fx, classes):
    e.place([rec])
    base = e.rec_lin(0)
    ptrs = [e.alloc(ITEM) for _ in items]
    for i, it in enumerate(items):
        b = bytearray(it)
        nxt = ptrs[i + 1] if i + 1 < len(items) else (0, 0)
        struct.pack_into('<HH', b, 0x2A, nxt[1], nxt[0])
        e.wb(ptrs[i][0] * 16, b)
    head = ptrs[0] if ptrs else (0, 0)
    e.wb(base + ITEMS, struct.pack('<HH', head[1], head[0]))
    nodes = [e.alloc(9) for _ in fx]
    for i, fid in enumerate(fx):
        nxt = nodes[i + 1] if i + 1 < len(fx) else (0, 0)
        e.wb(nodes[i][0] * 16, bytes([fid, 0, 0, 0, 0]) + struct.pack('<HH', nxt[1], nxt[0]))
    fh = nodes[0] if nodes else (0, 0)
    e.wb(base + EFFECTS, struct.pack('<HH', fh[1], fh[0]))
    for t, v in classes.items():
        e.set_dsb(ITEMTABLE + 16 * t, v)
    e.set_dsptr(CURITEM, head)
    e.wb(e.ds(ROWITEMS), bytes(0x31 * 4))
    e.set_dsb(0x4838, 0)
    e.set_dsb(FIGHT, 0)
    ok = e.call(LIST, [mode])[0] & 0xFF
    res = dict(ok=ok, nodes=nodes_of(e), ids=list(e.rb(e.ds(IDS), 0x3A)))
    rows = []
    for k in range(e.dsb(0x4838)):
        o, s = struct.unpack('<HH', e.rb(e.ds(ROWITEMS + 4 * k), 4))
        rows.append(ptrs.index((s, o)) if (s, o) in ptrs else -1)
    res['rowitems'] = rows
    res['hidden'] = [e.rb(p[0] * 16 + 0x35)[0] for p in ptrs]
    return res


def nodes_of(e):
    nodes = []
    o, s = e.dsw(NODES), e.dsw(NODES + 2)
    while (o, s) != (0, 0) and len(nodes) < 200:
        b = e.rb(s * 16 + o, 0x2E)
        t = bytes(b[1:1 + b[0]]).decode('latin-1')
        if b[0x29]:
            nodes.append('H' + (t[0] if t[:1].isdigit() else '0'))
        else:
            n = int(t[t.rindex('(') + 1:-1]) if t.endswith(')') else 1
            nodes.append(('*' if t.startswith('*') or t.startswith(' *') else '') + 'x%d' % n)
        o, s = struct.unpack('<HH', b[0x2A:0x2E])
    return nodes


def run(e, rec, mode, fight):
    e.place([rec])
    e.set_dsb(FIGHT, fight)
    e.wb(e.ds(COUNTS), bytes(0x3A))
    ok = e.call(LIST, [mode])[0] & 0xFF
    return dict(ok=ok, nodes=nodes_of(e), ids=list(e.rb(e.ds(IDS), 0x3A)), counts=list(e.rb(e.ds(COUNTS), 0x3A)))


def main(argv):
    if len(argv) not in (2, 3):
        print(__doc__)
        return 2
    e = CokEmu(argv[1] if len(argv) == 3 else None)
    e.trap_start(0, GETMEM, getmem)
    rng = random.Random(224)
    cases = []
    for mode in (0, 5, 1):
        for _ in range(80):
            rec = record(rng)
            fight = rng.choice([0, 0, 5])
            cases.append(dict(mode=mode, fight=fight, rec=rec.hex(), result=run(e, rec, mode, fight)))
    rng = random.Random(226)
    for mode, n in ((2, 60), (3, 100), (6, 160)):
        for _ in range(n):
            rec, items, fx, classes = scroll_case(rng, 1 if mode == 2 else 0)   # mode 2 reads an item
            cases.append(dict(mode=mode, fight=0, rec=rec.hex(), items=[i.hex() for i in items], fx=fx,
                              classes={str(t): v for t, v in classes.items()},
                              result=run_scrolls(e, mode, rec, items, fx, classes)))
    with open(argv[-1], 'w') as f:
        json.dump(dict(program='CoK v1.2 GAME.OVR', routine='tpov_00ba:0b21 (scroll modes: :0981, :0a6f)', offset=LIST, cases=cases), f,
                  separators=(',', ':'))
        f.write('\n')
    print(len(cases), 'cases;', sum(1 for c in cases if c['result']['ok']), 'non-empty')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
