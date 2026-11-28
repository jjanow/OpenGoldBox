#!/usr/bin/env python3
"""The land's recovery after Yarash (GAME.OVR 0x20D50) run by the program itself (por_emu.py, unicorn), for GoldBox.Core's
RecoveryProgramTests (docs/re/geo-format.md "The land recovers").

Usage: python3 -I por_recovery_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

0x20D50(animated) for animated = 0 (a Load) and 1 (the script switch): every call it makes is trapped and logged in
order: the recolour START 0x649C (tile sheet DS:5E52 / 5E56, random flag, tile, from / to colour maps), the overland
view 0x2DE38 (x, y), the redraw START 0x6192 and PauseOnly START 0x7E4E. The recolour itself is checked by
OverlandRecoveryTests (por_recolour_oracle.py); this compares the routine's own sequence: lists, flags, maps, frames
and pauses. Out holds DS offsets and tile numbers only.

Ledger entry. Root: 0x20D50. Trapped: S:649C (START 0464:1E5C), O:2DE38, S:6192 (START 0464:1B52), S:7E4E.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

RECOVERY, VIEW = 0x20D50, 0x2DE38


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def main():
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    gamedir, out = sys.argv[1], sys.argv[2]
    with open(find(gamedir, 'START.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    log = []
    sheets = {}

    def recolour(em):
        sheet = (em.arg(2), em.arg(0))
        log.append(['recolour', sheets.get(sheet, '?'), em.arg(4) & 0xFF, em.arg(6) & 0xFF, em.arg(12), em.arg(8)])
        em.pop_ret(0x10)
    e.trap_start(0x464, 0x1E5C, recolour)
    e.trap_ovr(VIEW, lambda em: (log.append(['view', em.arg(2) & 0xFF, em.arg(0) & 0xFF]), em.pop_ret(4)))
    e.trap_start(0x464, 0x1B52, lambda em: (log.append(['redraw']), em.pop_ret(0)))
    e.trap_start(0x7E4, 0xE, lambda em: (log.append(['pause']), em.pop_ret(0)))
    e.set_dsptr(0x5E52, (0x5000, 0x10))
    e.set_dsptr(0x5E56, (0x5100, 0x20))
    sheets[(0x5000, 0x10)] = 'low'
    sheets[(0x5100, 0x20)] = 'high'
    cases = []
    for animated in (0, 1):
        log = []
        e.call(RECOVERY, (animated,))
        cases.append({'animated': animated, 'log': log})
    with open(out, 'w') as f:
        json.dump({'source': 'GAME.OVR v1.3 0x20D50 under unicorn (tools/scripts/por_recovery_oracle.py)',
                   'cases': cases}, f, indent=0)
    print(' '.join('%d: %d calls' % (c['animated'], len(c['log'])) for c in cases))
    return 0


if __name__ == '__main__':
    sys.exit(main())
