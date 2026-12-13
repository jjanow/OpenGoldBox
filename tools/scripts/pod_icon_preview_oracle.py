#!/usr/bin/env python3
"""Pools of Darkness v1.10: the icon editor's preview tpov_0075:3a62 run by the program itself (pod_party_emu.py,
unicorn), for GoldBox.Core's PodIconEditorTests (docs/re/pod-start-menu.md section 3).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_icon_preview_oracle.py GAMEDIR > icon_preview.json

Per case the three argument words (pushed in order) and the calls the routine makes, each with its argument words in
the caller's push order: the picture blit root:3727, the icon draw tpov_013e:04b3 and the screen update root:2d2d
(all trapped, returning at once).
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import PodEmu  # noqa: E402


def main():
    p = PodEmu(sys.argv[1])
    e = p.e
    log = []
    for where in ('root:3727', 'tpov_013e:04b3', 'root:2d2d'):
        n = p.retf_size(where)
        p.trap(where, (lambda w, n: lambda e: (log.append([w] + [e.arg(k) for k in range(n - 2, -1, -2)]),
                                               e.pop_ret(n)))(where, n))
    rng = random.Random(176062)
    cases = []
    for _ in range(200):
        args = [rng.randrange(0x10000), rng.choice([0, 1, 3, 6, 9, 12, 255, rng.randrange(256)]),
                rng.choice([0, 1, 3, 8, 13, 255, rng.randrange(256)])]
        log.clear()
        e.call(p.ovr('tpov_0075:3a62'), args)
        cases.append({'args': args, 'calls': [list(x) for x in log]})
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': ['tpov_0075:3a62'], 'cases': cases},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
