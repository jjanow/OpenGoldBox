#!/usr/bin/env python3
"""Pools of Darkness v1.10: run COMBAT's terrain fighters tpov_0055:1740 under unicorn (docs/re/pod-explore.md
section 13).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages,
so run with python3 -P -E):
    pod_fight_setup_oracle.py GAMEDIR [N] > fight-setup.json

The loader tpov_0055:0367 is stubbed: it hands back the case's random record with its random item list (63-byte
items, next at +0x2A) and effect list (9-byte records, next at +5), hooked to the record at 0x1A7 / 0x143 as the
program's loader does. tpov_013e:0182 (the combat icon) is stubbed and logged; GetMem gives fresh memory; Move runs.
The party list DS:9CF2 holds 1-6 random members (next at 0x1E3), the current DS:9CEE one of them; DS:C595, DS:B029 and
the global byte 0x39 random. Output: the calls, the records after the party (bytes with the list pointers zeroed,
their item and effect lists in list order; a copy's
bytes as 'same' when they equal the first's), DS:C595, DS:B029 and the current member. Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

T0055 = 0x65EB
U013E = 0x3FEE9 - 0x182  # tpov_013e's GAME.OVR offset
REC, ITEM, EFFECT = 0x1FE, 0x3F, 9
AREA, HEAD, CURRENT, LOADED, SLOT = 0x87F8, 0x9CF2, 0x9CEE, 0xC595, 0xB029
POINTERS = [(0x143, 4), (0x1A7, 4), (0x1E3, 4)]


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        e.trap_start(0x825, 0x23F, self._getmem)
        e.trap_ovr(T0055 + 0x367, self._load)
        e.trap_ovr(U013E + 0x182, self._icon)
        self.snapshot = e.rb(0, 0x100000)
        self.heap = e.heap

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.pop_ret(2, off)
        from unicorn.x86_const import UC_X86_REG_DX
        e.uc.reg_write(UC_X86_REG_DX, seg)

    def chain(self, blobs, size, nxt):
        ptrs = [self.e.alloc(size) for _ in blobs]
        for k, (p, b) in enumerate(zip(ptrs, blobs)):
            self.e.wb(lin(p), b)
            n = ptrs[k + 1] if k + 1 < len(ptrs) else (0, 0)
            self.e.wb(lin(p) + nxt, struct.pack('<HH', n[1], n[0]))
        return ptrs[0] if ptrs else (0, 0)

    def _load(self, e):
        c = self.case
        self.calls.append(['tpov_0055:0367', e.arg(12) & 0xFF])
        rec = e.alloc(REC)
        e.wb(lin(rec), bytes.fromhex(c['monster']))
        items = self.chain([bytes.fromhex(x) for x in c['items']], ITEM, 0x2A)
        effects = self.chain([bytes.fromhex(x) for x in c['effects']], EFFECT, 5)
        e.wb(lin(rec) + 0x1A7, struct.pack('<HH', items[1], items[0]))
        e.wb(lin(rec) + 0x143, struct.pack('<HH', effects[1], effects[0]))
        e.wb(lin(rec) + 0x1E3, bytes(4))
        for off, ptr in ((8, rec), (4, items), (0, effects)):
            vo, vs = e.arg(off), e.arg(off + 2)
            e.wb(vs * 16 + vo, struct.pack('<HH', ptr[1], ptr[0]))
        e.pop_ret(14)

    def _icon(self, e):
        self.calls.append(['tpov_013e:0182', e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(4)

    def walk(self, p, nxt, size):
        out = []
        while p != (0, 0) and len(out) < 100:
            b = self.e.rb(lin(p), size)
            out.append(b)
            o, s = struct.unpack_from('<HH', b, nxt)
            p = (s, o)
        return out

    def run(self, c):
        e = self.e
        e.wb(0, self.snapshot)
        e.heap = self.heap
        self.case, self.calls = c, []
        area = e.alloc(0x400)
        e.wb(lin(area) + 0x39, [c['terrain']])
        e.set_dsptr(AREA, area)
        party = [e.alloc(REC) for _ in range(c['members'])]
        for k, p in enumerate(party):
            n = party[k + 1] if k + 1 < len(party) else (0, 0)
            e.wb(lin(p) + 0x1E3, struct.pack('<HH', n[1], n[0]))
        e.set_dsptr(HEAD, party[0])
        e.set_dsptr(CURRENT, party[c['current']])
        e.set_dsb(LOADED, c['loaded'])
        e.set_dsb(SLOT, c['slot'])
        e.call(T0055 + 0x1740)
        recs = []
        p = e.dsptr(HEAD)  # recs[0]['record'] stays the full bytes
        k = 0
        while p != (0, 0) and k < 80:
            b = bytearray(e.rb(lin(p), REC))
            if k >= len(party):
                ip = struct.unpack_from('<HH', b, 0x1A7)
                ep = struct.unpack_from('<HH', b, 0x143)
                items = [x[:0x2A].hex() + x[0x2E:].hex() for x in self.walk((ip[1], ip[0]), 0x2A, ITEM)]
                effects = [x[:5].hex() for x in self.walk((ep[1], ep[0]), 5, EFFECT)]
                nxt = struct.unpack_from('<HH', b, 0x1E3)
                for off, n in POINTERS:
                    b[off:off + n] = bytes(n)
                # the first added record in full; a copy as 'same' when its bytes are the first's (the fixture's size)
                same = bool(recs) and recs[0]['record'] == bytes(b).hex()
                recs.append({'record': 'same' if same else bytes(b).hex(), 'items': items, 'effects': effects})
            else:
                nxt = struct.unpack_from('<HH', b, 0x1E3)
            p = (nxt[1], nxt[0])
            k += 1
        cur = e.dsptr(CURRENT)
        return {'calls': self.calls, 'added': recs, 'loaded': e.dsb(LOADED), 'slot': e.dsb(SLOT),
                'current': party.index(cur) if cur in party else -1}


def make_cases(rng, scale):
    cases = []
    for _ in range(300 * scale):
        n = rng.randrange(1, 7)
        cases.append({'terrain': rng.choice([0, 1, 2, 3, 4]), 'members': n, 'current': rng.randrange(n),
                      'loaded': rng.choice([0, 0, 5, 20, 47, 53, 54, 55, 60, 62, 63, 64, rng.randrange(256)]),
                      'slot': rng.choice([8, 9, 12, rng.randrange(256)]),
                      'monster': bytes(rng.randrange(256) for _ in range(REC)).hex(),
                      'items': [bytes(rng.randrange(256) for _ in range(ITEM)).hex() for _ in range(rng.choice([0, 1, 2, 3, 5]))],
                      'effects': [bytes(rng.randrange(256) for _ in range(EFFECT)).hex() for _ in range(rng.choice([0, 1, 2, 4]))]})
    return cases


def main(argv):
    if len(argv) not in (2, 3):
        print(__doc__)
        return 2
    o = Oracle(argv[1])
    scale = int(argv[2]) if len(argv) == 3 else 1
    out = []
    for c in make_cases(random.Random(20261220), scale):
        c['result'] = o.run(c)
        out.append(c)
    json.dump({'source': 'GAME.OVR / GAME.EXE v1.10 run under unicorn (tools/scripts/pod_fight_setup_oracle.py)',
               'cases': out}, sys.stdout, separators=(',', ':'))
    sys.stdout.write('\n')
    print('%d cases' % len(out), file=sys.stderr)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
