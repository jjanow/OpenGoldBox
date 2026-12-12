#!/usr/bin/env python3
"""Pools of Darkness v1.10: run the ECL VM's memory reader and writer under unicorn on made-up states.

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_vm_memory_oracle.py GAMEDIR [N] > vm_memory.json

Routines (docs/re/pod-ecl.md section 1): the reader tpov_0055:0929 (OVR 0x6F14), pushed (address, type), returns
the value in AX; the writer tpov_0055:0766 (OVR 0x6D51), pushed (address, value, type), which runs the region
classifier (OVR 0x6B9E), the special cells and the character-window whitelist (OVR 0x6C3F).

State: one random base (the 1,024-byte global area at DS:87F8, the 510-byte current record at DS:9CEE, the 7,680-byte
script buffer at DS:87FC, and the program bytes DS:A9F2-A9F8, DS:880C/880D, DS:C589) that every case starts from.
The $0010 read walks a party of three records (the first is the current one); the effect test tpov_00ec:27c1
(OVR 0x3665F) is replaced by the case's answer per member. The redraw tpov_010e:0000, the picture-set load
tpov_017e:004b, the palette calls root:3acd / root:3b54 and tpov_00ec:2ed1 are logged and return.

Excluded (not original-defined): character-window reads at record offset 0x1FE or above (word reads at 0x1FD too),
which read the reader's stack, and word accesses at $0400 and $9DFF, which touch one byte past a heap block.

Output: JSON {"base": {...}, "cases": [...]}; a read case gives the value, a write case the changed bytes of the
global area, record and script (offset: [before, after]), the program bytes after, and the logged calls. Nothing
from the game is stored: the states are random and the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

READER, WRITER = 0x6F14, 0x6D51
EFFECT_TEST = 0x3665F          # tpov_00ec:27c1 (record, effect, buffer), retf 10
REDRAW = 0x3B877               # tpov_010e:0000
PICSET = 0x40422               # tpov_017e:004b, retf 4
AFTER_PICSET = 0x36D6F         # tpov_00ec:2ed1
PALETTE = (0x3ACD, 0x3B54)     # root, retf 8
REC, GLOBAL, SCRIPT = 0x1FE, 0x400, 0x1E00
NEXT = 0x1E3
PROG = {'A9F2': 1, 'A9F3': 1, 'A9F4': 1, 'A9F5': 1, 'A9F6': 1, 'A9F7': 1, 'A9F8': 2, '880C': 1, '880D': 1,
        'C589': 1}
TYPES = [0, 1, 2, 3, 0x80, 0x81]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class MemoryOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        e.trap_ovr(EFFECT_TEST, self._effect)
        e.trap_ovr(REDRAW, self._log('redraw', 0))
        e.trap_ovr(PICSET, self._picset)
        e.trap_ovr(AFTER_PICSET, self._log('tpov_00ec:2ed1', 0))
        for off in PALETTE:
            e.trap_start(0, off, self._log('root:%04x' % off, 8))

    def _log(self, name, nbytes):
        def f(e):
            self.calls.append([name])
            e.pop_ret(nbytes)
        return f

    def _picset(self, e):
        self.calls.append(['tpov_017e:004b', e.arg(2), e.arg(0)])  # pushed (v, 2)
        e.pop_ret(4)

    def _effect(self, e):
        rec = (e.arg(8), e.arg(6))
        i = self.members.index(rec)
        self.calls.append(['effect_test', i, e.arg(4) & 0xFF])
        e.pop_ret(10, self.effects[i])

    def setup(self, base):
        e = self.e
        e.reset_heap()
        self.g = e.alloc(GLOBAL + 16)
        self.s = e.alloc(SCRIPT + 16)
        self.members = [e.alloc(REC) for _ in range(3)]
        e.set_dsptr(0x87F8, self.g)
        e.set_dsptr(0x87FC, self.s)
        e.wb(self.g[0] * 16, bytes.fromhex(base['global']))
        e.wb(self.s[0] * 16, bytes.fromhex(base['script']))
        for i, m in enumerate(self.members):
            b = bytearray(bytes.fromhex(base['record']) if i == 0 else bytes(REC))
            nxt = self.members[i + 1] if i + 1 < len(self.members) else (0, 0)
            struct.pack_into('<HH', b, NEXT, nxt[1], nxt[0])
            e.wb(m[0] * 16, b)
        e.set_dsptr(0x9CF2, self.members[0])
        e.set_dsptr(0x9CEE, self.members[0])
        for k, n in PROG.items():
            v = base['prog'][k]
            (e.set_dsb if n == 1 else e.set_dsw)(int(k, 16), v)

    def override(self, case):
        e = self.e
        for k, v in case.get('state', {}).items():
            if k.startswith('g'):
                e.wb(self.g[0] * 16 + int(k[1:], 16), [v])
            else:
                (e.set_dsb if PROG[k] == 1 else e.set_dsw)(int(k, 16), v)

    def snapshot(self):
        e = self.e
        return (e.rb(self.g[0] * 16, GLOBAL), e.rb(self.members[0][0] * 16, REC), e.rb(self.s[0] * 16, SCRIPT))

    def prog(self):
        e = self.e
        return {k: (e.dsb if n == 1 else e.dsw)(int(k, 16)) for k, n in PROG.items()}

    def run(self, base, case):
        e = self.e
        self.setup(base)
        self.override(case)
        self.calls = []
        self.effects = case.get('effects', [0, 0, 0])
        out = dict(case)
        if case['op'] == 'read':
            ax, _ = e.call(READER, [case['addr'], case['type']])
            out['value'] = ax
        else:
            before = self.snapshot()  # after the case's overrides
            e.call(WRITER, [case['addr'], case['value'], case['type']])
            after = self.snapshot()
            for name, b, a in zip(('global', 'record', 'script'), before, after):
                out[name] = {'%x' % i: [b[i], a[i]] for i in range(len(b)) if b[i] != a[i]}
            out['prog'] = self.prog()
        out['calls'] = self.calls
        return out


def make_base(rng):
    g = bytearray(rng.randrange(256) for _ in range(GLOBAL))
    g[0x21] = rng.choice([0, 1])     # $0022 view mode
    g[0x39] = rng.randrange(5)       # $003A picture set
    return {
        'global': g.hex(),
        'record': bytes(rng.randrange(256) for _ in range(REC)).hex(),
        'script': bytes(rng.randrange(256) for _ in range(SCRIPT)).hex(),
        'prog': {'A9F2': 1, 'A9F3': 7, 'A9F4': 0xF3, 'A9F5': 4, 'A9F6': 0x21, 'A9F7': 0x42, 'A9F8': 9,
                 '880C': 4, '880D': 3, 'C589': 0},
    }


SPECIAL = [0x10, 0x11, 0x1A, 0x22, 0x23, 0x2D, 0x32, 0x34, 0x35, 0x3A]
WHITE = [0x1E, 0x1F, 0x50, 0xAA, 0xAB, 0xAF, 0xB0, 0xB1, 0x137, 0x14A, 0x14B, 0x14C, 0x14D, 0x14E, 0x14F, 0x150,
         0x151, 0x167, 0x170, 0x1EB, 0x1EC, 0x1ED, 0x1EE, 0x1EF, 0x1FC, 0x1FD, 0x00, 0x1D, 0x172]


def address(rng, op, width2):
    r = rng.random()
    if r < 0.3:
        a = rng.choice(SPECIAL)
        return a + rng.choice([0, 0, 0, -1, 1]) if a > 1 else a
    if r < 0.6:
        off = rng.choice(WHITE) if rng.random() < 0.7 else rng.randrange(0x1FE)
        if op == 'read' and off + (2 if width2 else 1) > 0x1FE:
            off = 0x1FC - (1 if width2 else 0)
        return 0x401 + off
    if r < 0.8:
        a = rng.choice([1, 2, 0x15, 0x16, 0x3FF, 0x400, rng.randrange(1, 0x401)])
    elif r < 0.9:
        a = rng.choice([0x8000, 0x8001, 0x9DFE, 0x9DFF, rng.randrange(0x8000, 0x9E00)])
    else:
        a = rng.choice([0, 0x801, 0x7FFF, 0x9E00, 0xFFFF, rng.randrange(0x10000)])
    if width2 and a in (0x400, 0x9DFF):
        a -= 1
    return a


def cases(n, seed=7403):
    rng = random.Random(seed)
    out = []
    for i in range(n):
        op = 'read' if i % 2 == 0 else 'write'
        t = rng.choice(TYPES) if rng.random() < 0.9 else rng.randrange(256)
        c = {'op': op, 'type': t, 'addr': address(rng, op, t >= 2)}
        if op == 'write':
            c['value'] = rng.choice([0, 1, 2, 3, 4, 5, 6, 7, 0xFF, 0x100, 0x1234, 0xFFFF, rng.randrange(0x10000)])
        if c['addr'] == 0x10:
            c['effects'] = [rng.choice([0, 0, 1]) for _ in range(3)]
        if rng.random() < 0.5:
            c['state'] = {'g21': rng.choice([0, 1, 2]), 'g39': rng.choice([0, 2, 4, 7]),
                          'A9F2': rng.choice([0, 1]), 'A9F5': rng.choice([0, 2, 4, 6])}
        out.append(c)
    # directed cases for the state-dependent branches (1.3, 1.4)
    for g21 in (0, 1, 2):
        for f in (0, 2, 4, 6):
            out.append({'op': 'read', 'type': 0, 'addr': 0x11, 'state': {'g21': g21, 'A9F5': f}})
        for v in (0, 1, 2, 0x100):
            out.append({'op': 'write', 'type': 0, 'addr': 0x22, 'value': v, 'state': {'g21': g21}})
    for a9f2 in (0, 1):
        for v in (0, 5, 0x100):
            out.append({'op': 'write', 'type': 1, 'addr': 0x1A, 'value': v, 'state': {'A9F2': a9f2}})
    for g39 in (0, 2, 4, 7):
        for v in (0, 2, 4, 5, 0x102):
            out.append({'op': 'write', 'type': 1, 'addr': 0x3A, 'value': v, 'state': {'g39': g39}})
    return out


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    n = int(argv[2]) if len(argv) > 2 else 1200
    o = MemoryOracle(argv[1])
    base = make_base(random.Random(7401))
    res = [o.run(base, c) for c in cases(n)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'reader': 'OVR 0x6F14', 'writer': 'OVR 0x6D51',
               'base': base, 'cases': res}, sys.stdout, indent=None)
    sys.stdout.write('\n')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
