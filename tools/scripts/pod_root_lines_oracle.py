#!/usr/bin/env python3
"""Pools of Darkness v1.10: the small screen-line routines of root segments 0142 and 047F run by the program itself
(pod_party_emu.py, unicorn), for GoldBox.Core's PodBottomLineTests (docs/re/pod-start-menu.md section 11).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_root_lines_oracle.py GAMEDIR > root_lines.json

Routines: root:15e7 and root:160f (the window cleared, the frame), root:56f7(a, b, c, d), root:578d, root:5715,
root:5754 (bottom-row lines) with every far call they make trapped and logged (argument words in the caller's push
order; root:4b44 with its string), and root:57e0(width, string) (the string padded on the left) run for real on
made-up strings. Out: per case the calls, and for root:57e0 the string after.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import PodEmu  # noqa: E402

TRAPS = ['root:6e21', 'root:6e00', 'root:1637', 'root:14e6', 'root:5524', 'root:6a11', 'root:531e', 'root:4b44']
SEGS = {0x15e7: 0x142, 0x160f: 0x142, 0x56f7: 0x47F, 0x578d: 0x47F, 0x5715: 0x47F, 0x5754: 0x47F, 0x57e0: 0x47F}


def main():
    p = PodEmu(sys.argv[1])
    e = p.e
    log = []
    for where in TRAPS:
        n = p.retf_size(where)

        def f(e, w=where, n=n):
            words = [e.arg(k) for k in range(n - 2, -1, -2)]
            if w == 'root:4b44':
                words = words[:4] + [p.pstr(0)]
            elif w == 'root:531e':
                words = words[:2] + [p.pstr(0)]  # the two bytes, then the text (DS:0E12, pushed last)
            log.append([w] + [x & 0xFF if isinstance(x, int) and w in ('root:4b44', 'root:1637', 'root:5524', 'root:531e')
                              else x for x in words])
            e.pop_ret(n)
        p.trap(where, f)

    def call(off, args=()):
        seg = SEGS[off]
        log.clear()
        e.call((seg, off - seg * 16), list(args))
        return [list(x) for x in log]
    cases = []
    for off in (0x15e7, 0x160f, 0x578d, 0x5715, 0x5754):
        cases.append({'routine': 'root:%04x' % off, 'args': [], 'calls': call(off)})
    rng = random.Random(176056)
    for _ in range(100):
        a = [rng.randrange(256) for _ in range(4)]
        cases.append({'routine': 'root:56f7', 'args': a, 'calls': call(0x56f7, a)})
    for _ in range(200):
        s = ''.join(rng.choice('AB 12-') for _ in range(rng.randrange(0, 45)))[:40]
        width = rng.choice([0, 1, 5, 10, 20, 40, rng.randrange(41)])  # past 40 the loop never ends
        seg, _ = e.alloc(64)
        e.wb(seg * 16, bytes([len(s)]) + s.encode() + bytes(64 - 1 - len(s)))
        call(0x57e0, [seg, 0, width])
        n = e.rb(seg * 16)[0]
        cases.append({'routine': 'root:57e0', 'args': [width], 'text': s, 'out': e.rb(seg * 16 + 1, n).decode('latin-1')})
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.EXE', 'cases': cases}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
