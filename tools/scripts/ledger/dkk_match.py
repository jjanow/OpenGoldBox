#!/usr/bin/env python3
"""Pair every routine of Death Knights of Krynn v1.10 with Champions v1.2 or Pools of Darkness v1.10 (s231, G3).

pod_match.py's driver (cotab_match.py's pairing) with DKoK's defaults: target tag `dkk`, DS paragraph 0x0BCE.
Run twice, base CoK (--base-tag cok --base-ds 0x0BC6) and base PoD (--base-tag pod --base-ds 0x09E7). The function
lists come from the decompiled text dumps (dkk_ledger.py's --funcs step), so no Ghidra is needed. Output JSON
(scratch only): the base under 'por', DKoK under 'cotab' (historical helper names). The recipe is in
docs/re/dkk-routine-ledger.md "How to rebuild".
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pod_match as pm  # noqa: E402

pm.OVERRIDES.setdefault('cok', [])
pm.NOT_ROUTINES.setdefault('dkk', [])

if __name__ == '__main__':
    argv = sys.argv[1:]
    if '--target-tag' not in argv:
        argv += ['--target-tag', 'dkk']
    if '--target-ds' not in argv:
        argv += ['--target-ds', '0x0BCE']
    sys.argv = [sys.argv[0]] + argv
    pm.main()
