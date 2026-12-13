#!/usr/bin/env python3
"""Pools of Darkness v1.10: Modify's field drawing tpov_0075:2526(lit, parent frame) (GAME.OVR 0x16606) run by the
program itself (pod_party_emu.py, unicorn) on made-up fields, names and cursors, for GoldBox.Core's
PodModifyFieldTests (docs/re/pod-start-menu.md section 4).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_modify_field_oracle.py GAMEDIR [N] > modify_field.json

Per case: the field ([bp-0x38] of Modify's frame, 0..8), lit, the name cursor ([bp-0x40]) and the name (record
0..15 as DS:9CEE). Trapped and logged: the ability line tpov_00aa:0ae5, the hit-point field tpov_00ec:0baa, the row
blank root:4afb and the string draw root:4b44 (with their byte arguments and the string).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import REC, PodEmu  # noqa: E402

from unicorn.x86_const import UC_X86_REG_SS  # noqa: E402

FIELD = 'tpov_0075:2526'


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 300
    p = PodEmu(gamedir)
    e = p.e

    def trap(where, tag, words, string=False):
        k = p.retf_size(where)
        base = 4 if string else 0

        def f(e):
            # the byte arguments in the order the caller pushes them, then the string (pushed last)
            row = [tag] + [e.arg(base + 2 * i) & 0xFF for i in reversed(range(words))]
            if string:
                row.append(p.pstr(0))
            p.log.append(row)
            e.pop_ret(k)
        p.trap(where, f)

    trap('tpov_00aa:0ae5', 'ability', 2)
    trap('tpov_00ec:0baa', 'hp', 4)  # the record (pushed first) above the four bytes
    trap('root:4afb', 'blank', 4)
    trap('root:4b44', 'text', 4, string=True)
    rng = random.Random(17652)
    out = []
    for _ in range(n):
        e.reset_heap()
        name = ''.join(rng.choice('ABC DEF ') for _ in range(rng.randrange(0, 16)))
        rec = bytearray(REC)
        rec[0:1 + len(name)] = bytes([len(name)]) + name.encode()
        p.record(bytes(rec))
        case = {'field': rng.choice([0, 1, 2, 3, 4, 5, 6, 6, 6, 7, 7, 8]), 'lit': rng.choice([0, 1]),
                'cursor': rng.randrange(1, 17), 'name': name}
        frame = 0xE000
        ss = 0x2000
        e.wb(ss * 16 + frame - 0x38, [case['field']])
        e.wb(ss * 16 + frame - 0x40, [case['cursor']])
        p.log = []
        e.call(p.ovr(FIELD), args=[case['lit'], frame], limit=1_000_000)
        case['out'] = p.log
        out.append(case)
    json.dump({'game': 'pod', 'routines': [FIELD], 'cases': out}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
