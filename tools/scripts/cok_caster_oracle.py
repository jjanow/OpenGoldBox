#!/usr/bin/env python3
"""Champions of Krynn v1.2: the casting level tpov_00e6:29fe(spell) (GAME.OVR 0x38FA4) run by the program itself
(por_emu.py, unicorn) on made-up current characters, for CokCasterLevelTests (FightSpells.CokCasterLevel).

The routine reads the current character DS:6096 (levels 0xF9.., old levels 0x101.., race 0x5A, 0xD7 through
tpov_00f7:0efb, robe 0x5E), the spell's casting class DS:31B3 + 16 x spell, the item-in-use word DS:711D and, for a
magic-user with a robe, the moon phase word at the globals area (DS:4B28 far pointer) + 0x3F0 + 2 x robe ($4CF8 + robe).

Usage: python3 -P -E cok_caster_oracle.py GAMEDIR OUT.json [N]   (needs unicorn 2.x; inputs are untrusted data)

Each case: the record, the spell's class byte, the item word, the robe's phase word; out: AL. Nothing from the game
is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x199
LEVEL = 0x38FA4  # tpov_00e6:29fe
CUR, GLOBALS, SPELLS, ITEM = 0x6096, 0x4B28, 0x31B3, 0x711D
SPELL = 7        # any id: its class byte is the case's


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 800
    with open(find(gamedir, 'START.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    if e.dseg != 0xBC6:
        raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
    rng = random.Random(0xC0C29F)
    cases = []
    for _ in range(count):
        e.reset_heap()
        rec = bytearray(rng.randrange(256) for _ in range(REC))
        rec[0x5A] = rng.choice([0, 1, 2, 6, 6, 6, rng.randrange(256)])
        rec[0xD7] = rng.choice([0, 1, 5, rng.randrange(256)])
        for base in (0xF9, 0x101):
            for k in range(8):
                rec[base + k] = rng.choice([0, 0, 0, rng.randrange(1, 13), rng.randrange(1, 13), rng.randrange(256)])
        rec[0x5E] = rng.choice([0, 1, 2, 3, rng.randrange(256)])
        cls = rng.choice([0, 1, 2, 3, 3, 3, 4])
        item = rng.choice([0, 0, 0, 0, 1, 0x100])
        phase = rng.choice([0, 1, 2, 3, rng.randrange(0x10000)])
        rseg, roff = e.alloc(REC)
        e.wb(rseg * 16 + roff, rec)
        e.set_dsptr(CUR, (rseg, roff))
        gseg, goff = e.alloc(0x800)
        e.set_dsptr(GLOBALS, (gseg, goff))
        e.wb(gseg * 16 + goff + ((0x3F0 + 2 * rec[0x5E]) & 0xFFFF), struct.pack('<H', phase))
        e.set_dsb(SPELLS + 16 * SPELL, cls)
        e.set_dsw(ITEM, item)
        ax, _ = e.call(LEVEL, [SPELL])
        cases.append({'record': bytes(rec).hex(), 'class': cls, 'item': item, 'phase': phase, 'level': ax & 0xFF})
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump({'program': 'CoK v1.2 GAME.OVR', 'routine': 'tpov_00e6:29fe', 'cases': cases}, f, indent=0)
    print(len(cases), 'cases')


if __name__ == '__main__':
    main()
