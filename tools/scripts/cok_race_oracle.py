#!/usr/bin/env python3
"""Champions of Krynn v1.2: the thief skills routine tpov_00f7:0b9f (GAME.OVR 0x3AAAF) run by the program itself
(por_emu.py, unicorn) on made-up 409-byte records, for CokExploreProgramTests.Thief_skills_match_the_program (CokRecalc
with its Faithful switches; docs/re/cok-explore.md section 3).

Usage: python3 -P -E cok_race_oracle.py GAMEDIR OUT.json [N]   (needs unicorn 2.x; inputs are untrusted data)

Each case: a record with race (0x5A, 0..7 and odd bytes), Dexterity (0x17), thief level (0xFF), old thief level
(0x107), the level pair bytes the pair flag tpov_00f7:0efb reads (0xF9.., 0xD7) and an item list (far pointer at
0x143, 63-byte items linked at +0x2A, readied +0x34, kind +0x3E) with kinds 0x82 / 0x8B and others, readied or not.
Out: the record's eight skill bytes 0xDB..0xE2 after (the routine writes 0xDB + k, k = 1..8). The program's tables
(DS:3908, DS:3970, DS:397B) are read where they are; nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_BP, UC_X86_REG_SS  # noqa: E402


def s8(v):
    return v - 256 if v > 127 else v

REC, ITEM = 0x199, 0x3F
THIEF = 0x3AAAF
PAIRFLAG = THIEF - 0xB9F + 0xEFB  # tpov_00f7:0efb


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 600
    with open(find(gamedir, 'START.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    rng = random.Random(0xC0C7)
    cases = []
    for n in range(count):
        e.reset_heap()
        rec = bytearray(rng.randrange(256) for _ in range(REC))
        rec[0x5A] = rng.choice([0, 1, 2, 3, 4, 5, 6, 6, 7, rng.randrange(256)])
        rec[0x17] = rng.choice([rng.randrange(3, 19), 9, 18, rng.randrange(256)])
        rec[0xFF] = rng.choice([0, rng.randrange(1, 19), rng.randrange(1, 4), rng.randrange(256)])
        rec[0x107] = rng.choice([0, 0, rng.randrange(1, 10), rng.randrange(256)])
        for k in range(8):
            rec[0xF9 + k] = rng.choice([0, 0, rng.randrange(1, 12), rng.randrange(256)]) if k != 6 else rec[0xFF]
        rec[0xFF] = rec[0xF9 + 6]
        rec[0xD7] = rng.choice([0, rng.randrange(1, 12), rng.randrange(256)])
        items = []
        for _ in range(rng.choice([0, 0, 1, 2, 3, 5])):
            it = bytearray(rng.randrange(256) for _ in range(ITEM))
            it[0x3E] = rng.choice([0x82, 0x8B, 0x82, 0x8B, 0x02, 0x0B, 0x80, rng.randrange(256)])
            it[0x34] = rng.choice([0, 1, 1, rng.randrange(256)])
            items.append(it)
        ptrs = [e.alloc(ITEM) for _ in items]
        for i, (seg, off) in enumerate(ptrs):
            nxt = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            items[i][0x2A:0x2E] = struct.pack('<HH', nxt[1], nxt[0])
            e.wb(seg * 16 + off, items[i])
        head = ptrs[0] if ptrs else (0, 0)
        rec[0x143:0x147] = struct.pack('<HH', head[1], head[0])
        rseg, roff = e.alloc(REC)
        e.wb(rseg * 16 + roff, rec)
        # the bonus byte [bp-2] (Ghidra local_4) is only set by a readied kind-0xB item; otherwise it is what the stack held there
        # (Curse's tpov_00fe:0aea too). The pair flag tpov_00f7:0efb, called before any skill, is trapped: it puts
        # the case's residue in the caller's [bp-2] and returns the flag (human race 6: first non-zero level of
        # 0xF9..0xFF, else 0x100, above the signed 0xD7; else 0 above the signed 0xD7)
        residue = rng.choice([0, 0, 7, 5, rng.randrange(256)])

        def pair(em, residue=residue, rec=rec):
            bp = em.uc.reg_read(UC_X86_REG_BP)
            em.wb(em.uc.reg_read(UC_X86_REG_SS) * 16 + bp - 2, bytes([residue]))
            level = 0
            if rec[0x5A] == 6:
                i = 0
                while i < 7 and rec[0xF9 + i] == 0:
                    i += 1
                level = s8(rec[0xF9 + i])
            em.pop_ret(4, 1 if s8(rec[0xD7]) < level else 0)
        e.trap_ovr(PAIRFLAG, pair)
        e.call(THIEF, [rseg, roff])
        after = e.rb(rseg * 16 + roff, REC)
        changed = [i for i in range(REC) if after[i] != rec[i] and not 0xDB <= i <= 0xE2]
        cases.append({'record': bytes(rec).hex(), 'items': [bytes(i).hex() for i in items],
                      'residue': residue, 'skills': after[0xDB:0xE3].hex(), 'other': changed})
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump({'program': 'CoK v1.2 GAME.OVR', 'routine': 'tpov_00f7:0b9f', 'cases': cases}, f, indent=0)
    print(len(cases), 'cases;', sum(1 for c in cases if c['other']), 'touched bytes outside 0xDB..0xE2')


if __name__ == '__main__':
    main()
