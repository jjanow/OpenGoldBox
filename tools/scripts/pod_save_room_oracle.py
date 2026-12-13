#!/usr/bin/env python3
"""Pools of Darkness v1.10: the save writer's room test tpov_006e:2823 (GAME.OVR 0x1306C, nested: retf 2 drops the
static link) run by the program itself (por_emu.py, unicorn) on made-up party lists (DS:9CF2, next 0x1E3; items
0x1A7 / +0x2A, effects 0x143 / +5), for GoldBox.Data's PodSaveRulesTests (docs/re/pod-characters.md section 4).

Usage: python3 -P -E pod_save_room_oracle.py GAMEDIR [N] > save_room.json
Out per case: each member's item and effect counts and the word the routine returns (AX).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

ROOM = 0x10849 + 0x2823


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def chain(e, count, size, nxt):
    head = (0, 0)
    for _ in range(count):
        s, _ = e.alloc(size)
        e.wb(s * 16 + nxt, struct.pack('<HH', head[1], head[0]))
        head = (s, 0)
    return head


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 300
    with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    rng = random.Random(28230)
    out = []
    for _ in range(n):
        e.reset_heap()
        members = [(rng.choice([0, rng.randrange(20), rng.randrange(200)]), rng.choice([0, rng.randrange(8), rng.randrange(90)]))
                   for _ in range(rng.randrange(9))]
        recs = []
        for items, effects in members:
            s, _ = e.alloc(0x1FE)
            hi = chain(e, items, 0x3F, 0x2A)
            he = chain(e, effects, 9, 5)
            e.wb(s * 16 + 0x1A7, struct.pack('<HH', hi[1], hi[0]))
            e.wb(s * 16 + 0x143, struct.pack('<HH', he[1], he[0]))
            recs.append(s)
        for i, s in enumerate(recs):
            nxt = recs[i + 1] if i + 1 < len(recs) else 0
            e.wb(s * 16 + 0x1E3, struct.pack('<HH', 0, nxt))
        e.set_dsptr(0x9CF2, (recs[0], 0) if recs else (0, 0))
        ax, _ = e.call(ROOM, [0], limit=5_000_000)
        out.append({'members': members, 'room': ax})
    json.dump({'game': 'pod', 'routines': ['tpov_006e:2823'], 'cases': out}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
