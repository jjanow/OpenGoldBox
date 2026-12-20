#!/usr/bin/env python3
"""Champions of Krynn v1.2: small record routines run by the program itself (por_emu.py, unicorn) on made-up 409-byte
records, for CokRecordRulesTests (docs/re/cok-rules.md "Record helpers"):

  tpov_00e6:1276 (OVR 0x3781C) AC from Dexterity rec 0x17        tpov_00e6:12f8 (0x3789E) missile bonus of Dexterity
  tpov_00e6:2666 (0x38C0C) rec 0x18A = 0 (the side test)          tpov_00e6:3043 (0x395E9) a ranged weapon readied
  tpov_00e6:30bd (0x39663) a throwable weapon readied             tpov_00f7:0df3 (0x3AD03) first old class (0x101..)
  tpov_00f7:0e4f (0x3AD5F) first current class (0xF9..)

Usage: python3 -P -E cok_record_oracle.py GAMEDIR OUT.json [N]   (needs unicorn 2.x; inputs are untrusted data)

Each case: a record (race 0x5A, Dexterity 0x17, levels 0xF9.. / 0x101.., side 0x18A, the weapon pointer 0x147 to a
63-byte item or nil) and the ITEMS table entry of the weapon's type (+0x2E; 16 bytes at DS:5886 + 16 × type, made up).
Out: each routine's AL. Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC, ITEM, ITEMS = 0x199, 0x3F, 0x5886
ROUTINES = {'dexac': 0x3781C, 'dexmissile': 0x3789E, 'side': 0x38C0C, 'ranged': 0x395E9, 'throwable': 0x39663,
            'oldclass': 0x3AD03, 'class': 0x3AD5F}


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
    rng = random.Random(0xC0C8)
    cases = []
    for _ in range(count):
        e.reset_heap()
        rec = bytearray(rng.randrange(256) for _ in range(REC))
        rec[0x5A] = rng.choice([0, 1, 2, 3, 4, 5, 6, 6, 6, 7, rng.randrange(256)])
        rec[0x17] = rng.choice([rng.randrange(0, 26), rng.randrange(0, 26), rng.randrange(256)])
        rec[0x18A] = rng.choice([0, 0, 1, rng.randrange(256)])
        for base in (0xF9, 0x101):
            for k in range(8):
                rec[base + k] = rng.choice([0, 0, 0, rng.randrange(1, 12), rng.randrange(256)])
        entry = bytearray(rng.randrange(256) for _ in range(16))
        entry[0xC] = rng.choice([0, 1, 2, 5, rng.randrange(256)])
        entry[0xE] = rng.choice([0x14, 0x10, 0x04, 0x1C, rng.randrange(256)])
        item = None
        if rng.random() < 0.85:
            item = bytearray(rng.randrange(256) for _ in range(ITEM))
            item[0x2E] = rng.choice([0x43, 0x43, rng.randrange(0x80)])
            seg, off = e.alloc(ITEM)
            e.wb(seg * 16 + off, item)
            rec[0x147:0x14B] = struct.pack('<HH', off, seg)
            e.wb(e.ds(ITEMS + 16 * item[0x2E]), entry)
        else:
            rec[0x147:0x14B] = b'\0\0\0\0'
        rseg, roff = e.alloc(REC)
        e.wb(rseg * 16 + roff, rec)
        got = {}
        for name, where in ROUTINES.items():
            ax, _ = e.call(where, [rseg, roff])
            got[name] = ax & 0xFF
        if e.rb(rseg * 16 + roff, REC) != rec:
            raise RuntimeError('a routine wrote the record')
        cases.append({'record': bytes(rec).hex(), 'item': bytes(item).hex() if item else None,
                      'entry': bytes(entry).hex(), **got})
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump({'program': 'CoK v1.2 GAME.OVR', 'routines': {k: hex(v) for k, v in ROUTINES.items()},
                   'cases': cases}, f, indent=0)
    print(len(cases), 'cases')


if __name__ == '__main__':
    main()
