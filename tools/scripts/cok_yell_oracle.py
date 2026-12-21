#!/usr/bin/env python3
"""Champions of Krynn v1.2: the kender's yell tpov_00db:0023(yeller) (GAME.OVR 0x33FCE) run by the program itself
(por_emu.py, unicorn) on made-up fight lists, for CokYellTests (Fight.CokYellTargets / Fight.CokYell).

The routine walks the creature list from DS:609A (next pointer at record +0x17F) and stores the yeller in DS:71A7 on
every step. Run for real: the helpless test tpov_00e6:0cdb (the ids DS:200C..200F through the effect search
tpov_00e6:2447 over the record's effect list +0xE3, node id +0, next +5). Scripted: the saving throw
tpov_00db:113a(bonus, type, creature) (the case's answer per creature, logged) and the effect add
tpov_00db:20f7(text, ..., id, creature) (logged: the creature, its byte and word arguments and the text).

Usage: python3 -P -E cok_yell_oracle.py GAMEDIR OUT.json [N]   (needs unicorn 2.x; inputs are untrusted data)

Each case: the records' status 0x188, Intelligence 0x13, side 0x18A, effect ids and name, the yeller's index, the
save answers; out: the log of saves and adds and DS:71A7. Nothing from the game is stored but the text the program
composes ("wants to kill " is its own string at CS:0014 of the unit: [?] kept out, the log stores only its length
and the yeller's name part).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC, NODE = 0x199, 9
YELL, SAVE, ADD = 0x33FAB + 0x0023, 0x33FAB + 0x113A, 0x33FAB + 0x20F7
HEAD, YELLER = 0x609A, 0x71A7
IDS = [0x33, 0x34, 0x35, 0x1F, 0x5B, 0x0B, 0x22, 0x01]


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        e.trap_ovr(SAVE, self._save)
        e.trap_ovr(ADD, self._add)
        self.log, self.where, self.saves = [], {}, []

    def _who(self, seg, off):
        return self.where.get((seg, off), -1)

    def _save(self, e):
        who = self._who(e.arg(6), e.arg(4))
        self.log.append(['save', who, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(8, 1 if self.saves[who] else 0)

    def _add(self, e):
        # Pascal order (first pushed deepest): creature (arg 16/18), id (14), minutes word (12), parameter (10), three
        # flag bytes (8, 6, 4), the text (arg 0/2).
        who = self._who(e.arg(18), e.arg(16))
        text = e.rb(e.arg(2) * 16 + e.arg(0), 256)
        name = text[1 + text[0] - 15:1 + text[0]]
        self.log.append(['add', who, e.arg(14) & 0xFF, e.arg(12), e.arg(10) & 0xFF, e.arg(8) & 0xFF, e.arg(6) & 0xFF,
                         e.arg(4) & 0xFF, name.hex()])
        e.pop_ret(20)

    def run(self, rng):
        e = self.e
        e.reset_heap()
        n = rng.randrange(1, 7)
        recs, ptrs = [], []
        for i in range(n):
            rec = bytearray(rng.randrange(256) for _ in range(REC))
            name = bytes(rng.randrange(0x41, 0x5B) for _ in range(15))
            rec[0:16] = bytes([15]) + name
            rec[0x188] = rng.choice([0, 0, 0, 1, rng.randrange(256)])
            rec[0x13] = rng.choice([3, 4, 12, 18, rng.randrange(256)])
            rec[0x18A] = rng.choice([0, 0, 1, 1, rng.randrange(256)])
            recs.append(rec)
            ptrs.append(e.alloc(REC))
        effects = []
        for i in range(n):
            ids = [rng.choice(IDS) for _ in range(rng.choice([0, 0, 1, 2, 3]))]
            effects.append(ids)
            nodes = [e.alloc(NODE) for _ in ids]
            for k, (seg, off) in enumerate(nodes):
                node = bytearray(NODE)
                node[0] = ids[k]
                nseg, noff = nodes[k + 1] if k + 1 < len(nodes) else (0, 0)
                node[5:9] = struct.pack('<HH', noff, nseg)
                e.wb(seg * 16 + off, node)
            hseg, hoff = nodes[0] if nodes else (0, 0)
            recs[i][0xE3:0xE7] = struct.pack('<HH', hoff, hseg)
            nseg, noff = ptrs[i + 1] if i + 1 < n else (0, 0)
            recs[i][0x17F:0x183] = struct.pack('<HH', noff, nseg)
            e.wb(ptrs[i][0] * 16 + ptrs[i][1], recs[i])
        self.where = {p: i for i, p in enumerate(ptrs)}
        self.saves = [rng.random() < 0.4 for _ in range(n)]
        yeller = rng.randrange(n)
        e.set_dsptr(HEAD, ptrs[0])
        e.set_dsptr(YELLER, (0, 0))
        self.log = []
        e.call(YELL, [ptrs[yeller][0], ptrs[yeller][1]])
        seg, off = e.dsptr(YELLER)
        return {'records': [{'status': r[0x188], 'int': r[0x13], 'side': r[0x18A], 'name': bytes(r[1:16]).hex(),
                             'effects': effects[i]} for i, r in enumerate(recs)],
                'yeller': yeller, 'saves': self.saves, 'log': self.log, 'yellerCell': self._who(seg, off)}


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 600
    o = Oracle(gamedir)
    rng = random.Random(0xC0C0023)
    cases = [o.run(rng) for _ in range(count)]
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump({'program': 'CoK v1.2 GAME.OVR', 'routine': 'tpov_00db:0023', 'cases': cases}, f, indent=0)
    print(len(cases), 'cases')


if __name__ == '__main__':
    main()
