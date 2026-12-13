#!/usr/bin/env python3
"""Pools of Darkness v1.10: the join tpov_006e:1ea6(record) (GAME.OVR 0x122EF) run by the program itself (por_emu.py,
unicorn) on made-up parties, for GoldBox.Core's PodJoinTests (docs/re/pod-characters.md section 3).

Usage (``python3 -P -E``; needs unicorn 2.x; inputs are untrusted data):
    pod_join_oracle.py GAMEDIR [N] > join.json

Per case: a party of 0..9 records (only the icon slot 0x19C, the NPC byte 0x147 and the next pointer 0x1E3 matter)
chained from DS:9CF2, a new record, the global area (DS:87F8) with a random party-size byte 0x1F. The class
recalculation tpov_0102:02f5 (OVR 0x3836D, retf 4) is trapped and logged. Out: every member's icon slot after, the
new record's, the list order (indexes), DS:9CEE (current), the global byte, the recalculation calls.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

JOIN, CLASS = 0x10849 + 0x1EA6, 0x3836D
REC = 0x1FE


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 400
    with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    calls = []

    def cls(em):
        calls.append([em.arg(2), em.arg(0)])
        em.pop_ret(4)
    e.trap_ovr(CLASS, cls)
    rng = random.Random(1766)
    out = []
    for _ in range(n):
        e.reset_heap()
        calls.clear()
        g, _ = e.alloc(0x400)
        gb = rng.randrange(256)
        e.wb(g * 16 + 0x1F, [gb])
        e.set_dsptr(0x87F8, (g, 0))
        size = rng.choice([0, 1, 2, 3, 5, 7, 8, 8, 9, rng.randrange(10)])
        members = []
        for _ in range(size):
            s, _ = e.alloc(REC)
            slot = rng.choice([rng.randrange(8), rng.randrange(8), rng.randrange(256), 0xFF])
            e.wb(s * 16 + 0x19C, [slot])
            members.append((s, slot))
        for i, (s, _) in enumerate(members):
            nxt = members[i + 1][0] if i + 1 < len(members) else 0
            e.wb(s * 16 + 0x1E3, struct.pack('<HH', 0, nxt))
        e.set_dsptr(0x9CF2, (members[0][0], 0) if members else (0, 0))
        e.set_dsptr(0x9CEE, (0, 0))
        new, _ = e.alloc(REC)
        npc = rng.choice([0, 0, 0x80, 0x7F, rng.randrange(256)])
        e.wb(new * 16 + 0x147, [npc])
        e.wb(new * 16 + 0x19C, [rng.randrange(256)])
        e.call(JOIN, [new, 0], limit=2_000_000)
        segs = [s for s, _ in members] + [new]
        order = []
        seg, _off = e.dsptr(0x9CF2)
        while seg and len(order) < 20:
            order.append(segs.index(seg))
            o, s2 = struct.unpack('<HH', e.rb(seg * 16 + 0x1E3, 4))
            seg = s2
        cur = e.dsptr(0x9CEE)[0]
        out.append({'slots': [sl for _, sl in members], 'npc': npc, 'global': gb,
                    'after': [e.rb(s * 16 + 0x19C)[0] for s in segs], 'order': order,
                    'current': segs.index(cur) if cur in segs else None, 'globalAfter': e.rb(g * 16 + 0x1F)[0],
                    'classRecalc': len(calls)})
    json.dump({'game': 'pod', 'routines': ['tpov_006e:1ea6'], 'cases': out}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
