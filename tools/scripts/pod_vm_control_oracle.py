#!/usr/bin/env python3
"""Pools of Darkness v1.10: run small ECL scripts through the program's own run loop tpov_0040:290d under unicorn, for
the handlers the s176 lanes read but had not run (docs/re/pod-explore.md section 14): GOTO, GOSUB, RETURN, PRINTRET,
DELAY, CLEARBOX, JOURNAL, PARTYSTR, CALL 1 / 2 / 3 and PICTURE.

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages,
so run with python3 -P -E):
    pod_vm_control_oracle.py GAMEDIR > vm-control.json

Each script is written at $8014 of a random 7,680-byte script buffer (DS:87FC) with a random global area (DS:87F8),
a party of three records (DS:9CF2, DS:9CEE the first) and the view flags at made-up values; the run loop runs from
$8014. Every call that leaves tpov_0040 and tpov_0055 (an overlay routine of another unit, or a trapped START.EXE
routine) is logged with its pushed words and answers 0 (the menus answer the case's keys). The dispatcher's entry
logs each PC and opcode. Output: the steps, the calls, and DS cells after. Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_CS, UC_X86_REG_IP  # noqa: E402

T0040, T0055, T0068 = 0x246, 0x65EB, 0xD577
GLOBAL, SCRIPT, REC = 0x400, 0x1E00, 0x1FE
OWN = (0x40, 0x55)
CELLS = [0x880A, 0x880F, 0xC583, 0x9D93, 0x9D92, 0xC584, 0xC586, 0xC588, 0xC589, 0xC58B, 0xC56E, 0xC56F, 0xAE7E,
         0xD91E, 0xAA08, 0xC58F, 0xC582, 0xA9F2, 0xA9F3, 0xA9F4, 0xA9F5, 0xA9F7, 0x7DE6]
# START.EXE routines the handlers call that touch the screen, the keyboard or the clock: (seg, off, retf bytes)
ROOT = {(0x741, 0x029C): ('root:76ac Delay', 2), (0x47F, 0x0498): ('root:4c88 window text', 18),
        (0x47F, 0x0F07): ('root:56f7', 8), (0x142, 0x011B): ('root:153b frame', 0),
        (0x47F, 0x0CC0): ('root:54b0 notice', 8), (0x142, 0x0217): ('root:1637', 0)}


class HookEmu(Emu):
    pre = None

    def _intr(self, uc, intno, ud):
        if self.pre and self.pre(uc, intno):
            return
        super()._intr(uc, intno, ud)


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            self.ovr = f.read()
        self.e = e = HookEmu(exe, self.ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        e.pre = self._pre
        self.retbytes = {}
        self.log = []
        self.keys = []
        e.trap_ovr(T0040 + 0x2685, self._step)
        e.trap_ovr(T0055 + 0x367, self._loadmon)
        e.trap_start(0x825, 0x23F, self._getmem)
        e.trap_start(0x825, 0x254, self._root('FreeMem', 6))
        for (seg, off), (name, n) in ROOT.items():
            e.trap_start(seg, off, self._root(name, n))
        self.snapshot = e.rb(0, 0x100000)
        self.heap = e.heap

    def _step(self, e):
        pc = e.dsw(0x880A)
        self.log.append(['step', '%04x' % pc, e.dsb(0xB025)])
        if len(self.log) > 400:
            raise RuntimeError('runaway')

    def _chain(self, blobs, size, nxt):
        e = self.e
        ptrs = [e.alloc(size) for _ in blobs]
        for k, (p, b) in enumerate(zip(ptrs, blobs)):
            e.wb(p[0] * 16, b)
            n = ptrs[k + 1] if k + 1 < len(ptrs) else (0, 0)
            e.wb(p[0] * 16 + nxt, struct.pack('<HH', n[1], n[0]))
        return ptrs[0] if ptrs else (0, 0)

    def _loadmon(self, e):
        """tpov_0055:0367(id, var record, var items, var effects): the case's record with its lists (LOADMON)."""
        c = self.case
        self.log.append(['tpov_0055:0367', e.arg(12) & 0xFF])
        rec = e.alloc(REC)
        e.wb(rec[0] * 16, bytes.fromhex(c['monster']))
        items = self._chain([bytes.fromhex(x) for x in c['items']], 0x3F, 0x2A)
        effects = self._chain([bytes.fromhex(x) for x in c['effects']], 9, 5)
        e.wb(rec[0] * 16 + 0x1A7, struct.pack('<HH', items[1], items[0]))
        e.wb(rec[0] * 16 + 0x143, struct.pack('<HH', effects[1], effects[0]))
        e.wb(rec[0] * 16 + 0x1E3, bytes(4))
        for off, ptr in ((8, rec), (4, items), (0, effects)):
            e.wb(e.arg(off + 2) * 16 + e.arg(off), struct.pack('<HH', ptr[1], ptr[0]))
        e.pop_ret(14)

    def lists(self):
        """The party list's records after the first three: their item and effect lists in list order."""
        e = self.e
        out = []
        p = e.dsptr(0x9CF2)
        k = 0
        while p != (0, 0) and k < 80:
            base = p[0] * 16 + p[1]
            if k >= 3:
                rec = {'items': [], 'effects': []}
                o, sg = struct.unpack('<HH', e.rb(base + 0x1A7, 4))
                while (sg, o) != (0, 0) and len(rec['items']) < 50:
                    b = e.rb(sg * 16 + o, 0x3F)
                    rec['items'].append(b[:0x2A].hex() + b[0x2E:].hex())
                    o, sg = struct.unpack_from('<HH', b, 0x2A)
                o, sg = struct.unpack('<HH', e.rb(base + 0x143, 4))
                while (sg, o) != (0, 0) and len(rec['effects']) < 50:
                    b = e.rb(sg * 16 + o, 9)
                    rec['effects'].append(b[:5].hex())
                    o, sg = struct.unpack_from('<HH', b, 5)
                out.append(rec)
            o, sg = struct.unpack('<HH', e.rb(base + 0x1E3, 4))
            p = (sg, o)
            k += 1
        return out

    def _getmem(self, e):
        from unicorn.x86_const import UC_X86_REG_DX
        size = e.arg(0)
        seg, off = e.alloc(max(size, 1))
        self.log.append(['GetMem', size])
        e.pop_ret(2, off)
        e.uc.reg_write(UC_X86_REG_DX, seg)

    def _root(self, name, n):
        def f(e):
            self.log.append([name] + [e.arg(k) for k in range(n - 2, -2, -2)])
            e.pop_ret(n, 0)
        return f

    def args_bytes(self, ovroff):
        if ovroff in self.retbytes:
            return self.retbytes[ovroff]
        o = self.ovr
        for i in range(ovroff, ovroff + 0x4000):
            if o[i] == 0x5D and o[i + 1] == 0xCA:
                self.retbytes[ovroff] = o[i + 2] | o[i + 3] << 8
                return self.retbytes[ovroff]
            if o[i] == 0x5D and o[i + 1] == 0xCB:
                self.retbytes[ovroff] = 0
                return 0
        raise RuntimeError('no retf for %#x' % ovroff)

    def _pre(self, uc, intno):
        e = self.e
        cs = uc.reg_read(UC_X86_REG_CS)
        ip = uc.reg_read(UC_X86_REG_IP)
        if intno != 0x3F or cs not in e.stubs or cs in OWN:
            return False
        r = struct.unpack('<H', uc.mem_read(cs * 16 + ip, 2))[0]
        name = 'tpov_%04x:%04x' % (cs, r)
        n = self.args_bytes(e.stubs[cs][0] + r)
        words = [e.arg(k) for k in range(n - 2, -2, -2)]
        ans = 0
        if name in ('tpov_0108:1009', 'tpov_0108:1d45', 'tpov_0108:2254'):
            if not self.keys and self.case.get('name') == 'command':
                raise RuntimeError('out of keys')
            if not self.keys:
                self.keys = [0]
            k = self.keys.pop(0)
            ans, ext = (k[0], k[1]) if isinstance(k, list) else (k, 0)
            e.set_dsb(0xAAE6, ext)
        self.log.append([name] + words)
        e.pop_ret(n, ans)
        return True

    def run(self, c):
        e = self.e
        e.wb(0, self.snapshot)
        e.heap = self.heap
        self.log = []
        self.case = c
        self.keys = list(c.get('keys', []))
        rng = random.Random(c['seed'])
        g = e.alloc(GLOBAL)
        e.wb(g[0] * 16, bytes(rng.randrange(256) for _ in range(GLOBAL)))
        for k, v in c.get('g', {}).items():
            e.wb(g[0] * 16 + int(k, 16), [v])
        e.set_dsptr(0x87F8, g)
        s = e.alloc(SCRIPT)
        body = bytes.fromhex(c['script'])
        e.wb(s[0] * 16, bytes(rng.randrange(256) for _ in range(SCRIPT)))
        e.wb(s[0] * 16 + 0x14, body)
        e.set_dsptr(0x87FC, s)
        recs = [e.alloc(REC) for _ in range(3)]
        for i, r in enumerate(recs):
            e.wb(r[0] * 16, bytes(rng.randrange(256) for _ in range(REC)))
            nxt = recs[i + 1] if i + 1 < len(recs) else (0, 0)
            e.wb(r[0] * 16 + 0x1E3, struct.pack('<HH', nxt[1], nxt[0]))
        e.set_dsptr(0x9CF2, recs[0])
        e.set_dsptr(0x9CEE, recs[0])
        for a in CELLS:
            e.set_dsb(a, rng.choice([0, 0, 1]))
        for k, v in c.get('ds', {}).items():
            e.set_dsb(int(k, 16), v)
        e.set_dsb(0x8814, 0)
        e.set_dsb(0xC594, 0)
        if c['name'] == 'command':
            ax, _ = e.call(T0068 + 0x214, limit=5_000_000)
            g = self.e.rb(self.e.dsptr(0x87F8)[0] * 16, 0x40)
            return {'log': self.log, 'ax': ax & 0xFF, 'g02': g[2], 'g18': g[0x18],
                    'cells': {'%04x' % a: e.dsb(a) for a in CELLS + [0xC612, 0xC591]}, 'pc': '%04x' % e.dsw(0x880A),
                    'v1': '%04x' % e.dsw(0x8802), 'left': len(self.keys)}
        if c['name'] == 'encounter':
            e.call(T0055 + 0x46D, [c['sprite'], c['picture'], c['distance'], e.dseg, 0xC56E], limit=5_000_000)
        else:
            e.call(T0040 + 0x290D, [0x8014], limit=20_000_000)
        if c['name'] == 'loadmon':
            return {'log': self.log, 'added': self.lists(), 'c595': e.dsb(0xC595)}
        return {'log': self.log, 'cells': {'%04x' % a: e.dsb(a) for a in CELLS}, 'pc': '%04x' % e.dsw(0x880A)}


def encounter_cases(rng, n):
    """tpov_0055:046d(sprite, picture, distance, var DS:C56E) called alone on random flags."""
    out = []
    for _ in range(n):
        ds = {'%04x' % a: rng.choice([0, 0, 1]) for a in (0xC56E, 0xC56F, 0xA9F2, 0xC584, 0xC586, 0xAE7E, 0xD91E)}
        ds['880c'] = rng.choice([3, 4, 4, 2])
        out.append({'name': 'encounter', 'seed': rng.randrange(1 << 30), 'ds': ds,
                    'g': {'21': rng.choice([0, 1, 1])},
                    'sprite': rng.choice([0xFF, 0, 5, 0x20, rng.randrange(256)]),
                    'picture': rng.choice([0xFF, 0, 7, rng.randrange(256)]),
                    'distance': rng.choice([0, 0, 1, 2, 5, 255])})
    return out


# (name, script bytes at $8014, extra state): the C# tests' scripts and a few more
SCRIPTS = [
    ('gosub-return', '0201198000' + '0e0020' + '13', {}),  # 8014 GOSUB 8019; 8018 EXIT; 8019 PICTURE 0x20; RETURN
    ('goto-call1', '01011b800e00202d0101002d01010000', {'ds': {'880c': 4}}),
    ('printret-delay-clearbox', '333a3d00', {}),
    ('journal', '1f00070000', {}),
    ('journal-var', '1f01120000', {'g': {'11': 42}}),  # $0012 is the global byte 0x11
    ('partystr', '1d00', {}),
    ('call3', '2d0103000000', {}),
] + [('call2-facing%d' % f, '2d0102000000', {'ds': {'880c': 4, 'a9f3': 5, 'a9f4': 7, 'a9f5': f}}) for f in range(8)] + [
    ('call2-edge%d-%d-%d' % (f, x, y), '2d0102000000', {'ds': {'880c': 4, 'a9f3': x, 'a9f4': y, 'a9f5': f}})
    for f in (0, 2, 4, 6) for x in (0, 15, 16, 0xFF) for y in (0, 15, 16, 0xFF)] + [
    ('call-other', '2d0107000000', {}),
    ('return-empty', '13', {}),
    # 8014 GOSUB 801A; 8018 EXIT; 801A GOSUB 8020; 801E RETURN; 8020 RETURN
    ('gosub-twice', '02011a800000' + '02012080' + '1300' + '13', {}),
]


def main(argv):
    if len(argv) != 2:
        print(__doc__)
        return 2
    o = Oracle(argv[1])
    out = []
    for name, script, extra in SCRIPTS:
        for seed in range(3):
            c = {'name': name, 'script': script, 'seed': 1000 + seed, **extra}
            try:
                c['result'] = o.run(c)
            except Exception as x:  # reported, not kept
                print('%s %d: %s' % (name, seed, x), file=sys.stderr)
                continue
            out.append(c)
    lrng = random.Random(20261222)
    for k in range(40):
        c = {'name': 'loadmon', 'seed': 2000 + k, 'ds': {'c595': lrng.choice([0, 0, 10, 45, 47, 48, 60, 62])},
             'script': '0b00%02x00%02x00%02x00' % (lrng.randrange(1, 200), lrng.choice([0, 1, 2, 3, 6, 20]), lrng.randrange(256)),
             'monster': bytes(lrng.randrange(256) for _ in range(REC)).hex(),
             'items': [bytes(lrng.randrange(256) for _ in range(0x3F)).hex() for _ in range(lrng.choice([0, 1, 2, 4]))],
             'effects': [bytes(lrng.randrange(256) for _ in range(9)).hex() for _ in range(lrng.choice([0, 1, 3]))]}
        c['result'] = o.run(c)
        out.append(c)
    crng = random.Random(20261223)
    # each ends in a word that returns: Encamp (4), Look (6) or Up in the move mode
    sequences = [[[1, 0], [4, 0]], [[1, 0], [1, 0], [4, 0]], [[4, 0]], [[5, 0], [4, 0]], [[5, 0], [5, 0], [6, 0]],
                 [[6, 0]], [[2, 0], [4, 0]], [[3, 0], [4, 0]], [[0x48, 1], [4, 0]], [[0x50, 1], [4, 0]],
                 [[0, 0], [0x48, 1]], [[0, 0], [0x4B, 1], [0x1B, 1], [4, 0]], [[0, 0], [0x4D, 1], [0x48, 1]],
                 [[0, 0], [0x50, 1], [0x1B, 1], [4, 0]], [[0, 0], [0x1B, 1], [4, 0]], [[0, 0], [0, 0], [4, 0]]]
    for seq in sequences:
        for g19 in (0, 1):
            c = {'name': 'command', 'seed': crng.randrange(1 << 30), 'script': '', 'keys': seq,
                 'ds': {'880c': 4, 'c591': 0, 'a9f3': 5, 'a9f4': 7, 'a9f5': crng.choice([0, 2, 4, 6]), 'a9f2': crng.choice([0, 1]),
                        'aae5': 0}, 'g': {'19': g19, '18': crng.choice([0, 1, 2, 3]), '11': 4}}
            try:
                c['result'] = o.run(c)
            except Exception as x:
                print('command %s: %s' % (seq, x), file=sys.stderr)
                continue
            out.append(c)
    for c in encounter_cases(random.Random(20261221), 300):
        c['result'] = o.run({**c, 'script': ''})
        out.append(c)
    json.dump({'source': 'GAME.OVR / GAME.EXE v1.10 run under unicorn (tools/scripts/pod_vm_control_oracle.py)',
               'cases': out}, sys.stdout, separators=(',', ':'))
    sys.stdout.write('\n')
    print('%d cases' % len(out), file=sys.stderr)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
