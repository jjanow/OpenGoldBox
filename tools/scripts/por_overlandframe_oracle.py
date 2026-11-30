#!/usr/bin/env python3
"""The overland interface's window layout (GAME.OVR 0x2E03F) run by the program itself on por_textdraw_oracle.py's EGA model
(por_textdraw_oracle.py), for GoldBox.Client's OverlandFrameProgramTests (geo-format.md "Overland view, move and entry").

Usage: python3 -I por_overlandframe_oracle.py GAMEDIR OUT.json   (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

0x2E03F draws three windows through START 0x41F8: (1, 1)-(15, 15), (17, 1)-(38, 15), (1, 17)-(38, 22), each blanked
(0x4047) and framed (0x3F10, its 8 x 8 symbols through GAME.OVR 0x32392, trapped and logged). Cases: the oracle's
patterned screen with several seeds. Out: the cells written and the symbol log, as por_textdraw_oracle.py's cases.

Ledger entry. Root: 0x2E03F. Trapped (por_textdraw_oracle.Oracle): O:32392 (symbols, logged), S:A69C (Delay), S:89E9
(GetKey); the EGA model serves the planes. Untrapped: S:41F8, S:4047, S:3F10, S:76B6 and the text routines.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_textdraw_oracle import Oracle  # noqa: E402


def main():
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    gamedir, out = sys.argv[1], sys.argv[2]
    rng = random.Random(20261128)
    o = Oracle(gamedir, rng)
    cases = [dict(o.run(0x2E03F, (), seed)) for seed in range(16)]
    with open(out, 'w') as f:
        json.dump({'source': 'GAME.OVR v1.3 0x2E03F under unicorn (tools/scripts/por_overlandframe_oracle.py)',
                   'cases': cases}, f, indent=0)
    print('%d cases, errors %s, cells %d, symbols %d' % (len(cases), [c['error'] for c in cases if c['error']],
                                                        len(cases[0]['cells']), sum(1 for e in cases[0]['events'] if e[0] == 's')))
    return 0


if __name__ == '__main__':
    sys.exit(main())
