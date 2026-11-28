#!/usr/bin/env python3
"""The icon loader (GAME.OVR 0x31C34) run by the program itself (por_emu.py via por_picture_oracle.py, unicorn, EGA),
for GoldBox.Client's IconLoadProgramTests (docs/re/por-art-formats.md, start-menu.md "3. Create").

Usage: python3 -I por_iconload_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

0x31C34(name, block, slot) loads two pictures into icon slot `slot` (DS:5E5A + 8 slot: the pose, then block + 0x80
at +4) through the picture read START 0x4751 (colour 0 see-through, mask on), choosing by the name:
- CHEAD / CBODY with a size letter (S, T: T adds 0x40 to the block), the letter dropped; no recolour;
- COMSPR and ICON as named; ICON recoloured through START 0x649C with the maps DS:0CD2 -> DS:0CF2;
- any other name (CPIC) with the disk digit DS:5376 appended; both recoloured DS:0CD2 -> DS:0CE2.
Cases: every block below 0x80 of CPIC<d> (d = 1..8), COMSPR, ICON, CHEAD and CBODY (S and T where the block exists),
into slots 0..12 in turn. Out: per case the two slot records (header numbers, the SHA-1 of the EGA planes and of the
mask) and the DAX reads. START 0x4751, its decode and mask, 0x6BD5 and 0x649C run as they are.

Ledger entry. Root: 0x31C34. Trapped (por_picture_oracle.PictureOracle): S:8736 (START 0802:0716, the DAX read, served
from the game copy), S:B1BF / S:B1D4 (GetMem / FreeMem), S:8A94 (START 0899:0104, flush, logged) and
S:473F (START 0464:00FF, the fatal path's video restore, logged as fatal).
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dax  # noqa: E402
from por_picture_oracle import PictureOracle  # noqa: E402

LOADER = 0x31C34
SLOTS = 0x5E5A


def main():
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    gamedir, out = sys.argv[1], sys.argv[2]
    o = PictureOracle(gamedir)
    files = {n.upper(): os.path.join(gamedir, n) for n in os.listdir(gamedir)}

    def ids(stem):
        p = files.get(stem + '.DAX')
        return sorted(e.id for e in dax.DaxFile(p).entries) if p else []
    cases = []
    slot = 0

    def run(name, block, disk=1):
        nonlocal slot
        o.reset()
        o.set_dsb(0x5376, disk)
        o.wb(o.ds(SLOTS), bytes(8 * 26))
        np = o.name_ptr(name)
        s = slot % 13
        slot += 1
        o.call(LOADER, [np[0], np[1], block, s])
        lin = o.ds(SLOTS + 8 * s)
        cases.append({'name': name, 'block': block, 'disk': disk, 'slot': s, 'pose': o.record(lin),
                      'attack': o.record(lin + 4), 'log': o.take_log()})
    for d in range(1, 9):
        for b in ids('CPIC%d' % d):
            if b < 0x80:
                run('CPIC', b, d)
    for stem in ('COMSPR', 'ICON'):
        for b in ids(stem):
            if b < 0x80:
                run(stem, b)
    for stem in ('CHEAD', 'CBODY'):
        have = set(ids(stem))
        for b in sorted(have):
            if b < 0x40:
                run(stem + 'S', b)
                if b + 0x40 in have:
                    run(stem + 'T', b)
    with open(out, 'w') as f:
        json.dump({'source': 'GAME.OVR v1.3 0x31C34 under unicorn (tools/scripts/por_iconload_oracle.py)',
                   'cases': cases}, f, indent=0)
    print('%d cases, %d fatal' % (len(cases), sum(1 for c in cases if any(e[0] == 'fatal' for e in c['log']))))
    return 0


if __name__ == '__main__':
    sys.exit(main())
