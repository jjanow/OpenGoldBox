#!/usr/bin/env python3
"""Pair every routine of Champions of Krynn v1.2 with Curse v1.3 or SotSB v1.3 (s217, CoK ledger G3).

pod_match.py's driver (cotab_match.py's pairing: inventory, normalisation, passes, data map, grades, confidence)
with CoK's defaults: target tag `cok`, DS paragraph 0x0BC6 (cok12 README). Run twice, base Curse (with
`--base-ledger docs/re/cotab-routine-ledger.md`) and base SotSB; never against PoD. Arguments as pod_match.py's;
`--target-tag` / `--target-ds` default to CoK's. Output JSON (scratch only, not the repo): the base under 'por', CoK
under 'cotab' (historical helper names). The full recipe is in docs/re/cok-routine-ledger.md "How to rebuild".
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pod_match as pm  # noqa: E402

# Hand-set pairs and Ghidra entries that are no routine, for CoK (none read yet).
pm.OVERRIDES.setdefault('cok', [])
pm.NOT_ROUTINES.setdefault('cok', [])

if __name__ == '__main__':
    argv = sys.argv[1:]
    if '--target-tag' not in argv:
        argv += ['--target-tag', 'cok']
    if '--target-ds' not in argv:
        argv += ['--target-ds', '0x0BC6']
    sys.argv = [sys.argv[0]] + argv
    pm.main()
