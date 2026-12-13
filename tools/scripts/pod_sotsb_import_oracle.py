#!/usr/bin/env python3
"""Pools of Darkness v1.10: the import of a Secret of the Silver Blades character, tpov_006e:10ba (GAME.OVR 0x11903)
with DS:AE83 = 0 (the loader's SotSB branch), run by the program itself (por_emu.py, unicorn) over an in-memory DOS
file store (por_dosfs.py) holding made-up SotSB files, for GoldBox.Core's PodSotsbImportTests
(docs/re/pod-characters.md section 2).

Usage (run with ``python3 -P -E``: ``-I`` hides a user-site unicorn; needs unicorn 2.x; inputs are untrusted data):
    pod_sotsb_import_oracle.py GAMEDIR [N] | gzip -9 > sotsb_import.json.gz
    pod_sotsb_import_oracle.py GAMEDIR --files NAME.WHO... > sotsb_add.json   (given SotSB files, .STF / .SFX beside)
    pod_sotsb_import_oracle.py GAMEDIR --saved [N] | gzip -9 > member_load.json.gz   (the save-game branch, DS:AE83 = 1)

Per case: TEST.WHO (the 439-byte record, sometimes short), TEST.STF (67-byte items: bundles of type 0x49 with their
contents, types 0x2D / 0x3A / 0, a short tail; sometimes absent) and TEST.SFX (9-byte effects, sometimes absent) are
put in the store; the routine runs as tpov_006e:10ba('TEST.WHO', record, 0, 1). GetMem / FreeMem come from the
emulator's arena, the "Loading" line root:4b44 (retf 0xC) and the key flush root:6a11 return at once, the item pool DS:D8EB + 0x3F·k (k = 1..0x8A,
free while byte +0x2E is 0) starts empty, the ITEMS table is at DS:94D6 as the program loads it, and the global area
(DS:87F8) is 1,024 zero bytes, as at the start menu.

The three recalculations the routine calls (tpov_00e2:186e(record, mode), tpov_00ec:0ebf(record),
tpov_0102:02f5(record)) run as the program has them; the record and both lists are snapshot at each one's entry
and return ("calls"), so the port's import logic is checked with those steps replayed. On every fourth case the
first tpov_00e2:186e (mode 4) is replaced by a scripted drop of HP max 0xB2 ("drop"), to take the HP branch
(`:14ec`: the loss added to 0x17C and a second mode-4 call, which runs).

Output: JSON {"cases": [...]}, each with the input files (hex, null when absent), the drop, the calls and the final
record / items / effects. Nothing from the game is stored: the inputs are random and the output is the program's.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from por_dosfs import DosFs  # noqa: E402

IMPORT = 0x11903
UNIT = 0x10849                      # tpov_006e's GAME.OVR offset
ABIL, STATS, CLASS = 0x3307E, 0x34D5D, 0x3836D
RETURNS = {0x14DE: 'abilities', 0x1516: 'abilities', 0x1A56: 'stats', 0x1A64: 'abilities', 0x1A6F: 'classStats'}
GETMEM, FREEMEM, LOADING, FLUSH = (0x825, 0x23F), (0x825, 0x254), (0x47F, 0x354), (0x670, 0x311)
REC, WHO, STF, ITEM, EFX = 0x1FE, 0x1B7, 0x43, 0x3F, 9
POOL, POOL_N = 0xD8EB, 0x8A


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        # the item types table the program reads from ITEMS at start-up (tpov_0079:0837, 0x800 bytes to DS:94D6;
        # pod-records.md section 2): the recalculations read it
        with open(find(gamedir, 'ITEMS'), 'rb') as f:
            e.wb(e.ds(0x94D6), f.read()[:0x810])
        self.fs = DosFs(None)
        self.fs.install(e)

        def getmem(em):
            seg, off = em.alloc(em.arg(0))
            em.uc.reg_write(UC_X86_REG_DX, seg)
            em.pop_ret(2, off)
        e.trap_start(*GETMEM, getmem)
        e.trap_start(*FREEMEM, Emu.ret(6))
        e.trap_start(*LOADING, Emu.ret(0xC))
        e.trap_start(*FLUSH, Emu.ret(0))
        e.trap_ovr(ABIL, self._abilities)
        e.trap_ovr(STATS, self._enter('stats'))
        e.trap_ovr(CLASS, self._enter('classStats'))
        for off, name in RETURNS.items():
            e.trap_ovr(UNIT + off, self._leave(name))

    # ---- snapshots ----
    def walk(self, head, nxt, size):
        out = []
        seg, off = head
        while (seg or off) and len(out) < 300:
            lin = seg * 16 + off
            out.append(self.e.rb(lin, size).hex())
            o, s = struct.unpack('<HH', self.e.rb(lin + nxt, 4))
            seg, off = s, o
        return out

    def state(self):
        e, r = self.e, self.rec
        rec = e.rb(r, REC)
        o, s = struct.unpack_from('<HH', rec, 0x1A7)
        items = self.walk((s, o), 0x2A, ITEM)
        o, s = struct.unpack_from('<HH', rec, 0x143)
        effects = self.walk((s, o), 5, EFX)
        return {'record': rec.hex(), 'items': items, 'effects': effects}

    def _enter(self, name):
        def f(em):
            self.calls.append({'call': name, 'before': self.state()})
        return f

    def _abilities(self, em):
        mode = em.arg(0) & 0xFF
        call = {'call': 'abilities', 'mode': mode, 'before': self.state()}
        self.calls.append(call)
        if self.drop is not None and not self.dropped:
            self.dropped = True
            em.wb(self.rec + 0xB2, [self.drop])
            call['after'] = self.state()
            call['scripted'] = True
            em.pop_ret(6)

    def _leave(self, name):
        def f(em):
            c = self.calls[-1]
            assert c['call'] == name, (c['call'], name)
            if 'after' not in c:
                c['after'] = self.state()
        return f

    def run(self, case):
        e = self.e
        e.reset_heap()
        e.wb(e.ds(POOL), bytes(ITEM * (POOL_N + 1)))
        kind = case.get('kind', 0)
        e.set_dsb(0xAE83, kind)
        ext = ('.WHO', '.STF', '.SFX') if kind == 0 else ('.SAV', '.THG', '.EFX')
        e.set_dsb(0x92D4, 0)
        e.set_dsb(0x93D4, 0)
        self.fs.files.clear()
        self.fs.handles.clear()
        self.fs.put('TEST' + ext[0], bytes.fromhex(case['who']))
        if case['stf'] is not None:
            self.fs.put('TEST' + ext[1], bytes.fromhex(case['stf']))
        if case['sfx'] is not None:
            self.fs.put('TEST' + ext[2], bytes.fromhex(case['sfx']))
        # the global area (far pointer DS:87F8, 1,024 bytes, zero at the start menu): the stat recalculation's
        # movement adds the party modifier global byte 0x1B (tpov_00ec:13e2)
        gseg, _ = e.alloc(0x400)
        e.set_dsptr(0x87F8, (gseg, 0))
        rseg, _ = e.alloc(REC)
        self.rec = rseg * 16
        e.wb(self.rec, bytes([0xA5]) * REC)
        nseg, _ = e.alloc(256)
        name = b'TEST' + ext[0].encode()
        e.wb(nseg * 16, bytes([len(name)]) + name)
        self.calls, self.drop, self.dropped = [], case['drop'], False
        try:
            e.call(IMPORT, [nseg, 0, rseg, 0, 0, 1], limit=50_000_000)
        except RuntimeError as x:
            # a recalculation faults on a record no game makes (a divide by zero): the case is dropped
            case['fault'] = [str(x).split(' (')[0], self.calls[-1]['call'] if self.calls else None]
            return case
        case['calls'] = self.calls
        case['result'] = self.state()
        return case


def item(rng, kind=None):
    b = bytearray(rng.randrange(256) for _ in range(STF))
    b[0x2E] = kind if kind is not None else rng.choice([rng.randrange(1, 0x60), 0x2D, 0x3A, 0, rng.randrange(256)])
    return b


def cases(n, seed):
    rng = random.Random(seed)
    out = []
    for i in range(n):
        w = bytearray(rng.randrange(256) for _ in range(WHO))
        w[0x6B] = rng.choice([6, 6, rng.randrange(8), rng.randrange(1, 8), 0, rng.randrange(256)])
        for k in range(7):
            w[0x118 + k] = rng.choice([0, 0, rng.randrange(1, 20), rng.randrange(256)])
        if rng.random() < 0.05:
            w = w[:rng.randrange(WHO)]
        stf = None
        if rng.random() < 0.85:
            body = bytearray()
            for _ in range(rng.randrange(0, 12)):
                if rng.random() < 0.15:
                    b = item(rng, 0x49)
                    cnt = rng.randrange(0, 5)
                    b[0x39] = cnt
                    body += b
                    for _ in range(cnt):
                        body += item(rng)
                else:
                    body += item(rng)
            if rng.random() < 0.15:
                body += bytes(rng.randrange(256) for _ in range(rng.randrange(1, STF)))
            stf = body.hex()
        sfx = None
        if rng.random() < 0.8:
            body = bytes(rng.randrange(256) for _ in range(EFX * rng.randrange(0, 6) + rng.choice([0, 0, 0, 4])))
            sfx = body.hex()
        drop = None
        if i % 4 == 3:
            drop = rng.randrange(256)
        out.append({'who': bytes(w).hex(), 'stf': stf, 'sfx': sfx, 'drop': drop})
    return out


def file_cases(paths):
    out = []
    for who in paths:
        stem = os.path.splitext(who)[0]

        def opt(ext):
            for p in (stem + ext, stem + ext.lower()):
                if os.path.exists(p):
                    with open(p, 'rb') as f:
                        return f.read().hex()
            return None
        with open(who, 'rb') as f:
            out.append({'name': os.path.basename(stem), 'who': f.read().hex(), 'stf': opt('.STF'), 'sfx': opt('.SFX'),
                        'drop': None})
    return out


def saved_cases(n, seed):
    """The save-game branch (DS:AE83 = 1): TEST.SAV (510 bytes, sometimes short), TEST.THG (63-byte items, type 0
    now and then, a short tail), TEST.EFX."""
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = bytearray(rng.randrange(256) for _ in range(REC))
        if rng.random() < 0.05:
            r = r[:rng.randrange(REC)]
        thg = None
        if rng.random() < 0.85:
            body = bytearray()
            for _ in range(rng.randrange(0, 12)):
                it = bytearray(rng.randrange(256) for _ in range(ITEM))
                it[0x2E] = rng.choice([rng.randrange(1, 0x60), 0, 0x49, rng.randrange(256)])
                body += it
            if rng.random() < 0.15:
                body += bytes(rng.randrange(256) for _ in range(rng.randrange(1, ITEM)))
            thg = body.hex()
        efx = None
        if rng.random() < 0.8:
            efx = bytes(rng.randrange(256) for _ in range(EFX * rng.randrange(0, 6) + rng.choice([0, 0, 0, 4]))).hex()
        out.append({'kind': 1, 'who': bytes(r).hex(), 'stf': thg, 'sfx': efx, 'drop': None})
    return out


def main():
    gamedir = sys.argv[1]
    o = Oracle(gamedir)
    if len(sys.argv) > 2 and sys.argv[2] == '--saved':
        n = int(sys.argv[3]) if len(sys.argv) > 3 else 300
        res = [o.run(c) for c in saved_cases(n, 17605)]
    elif len(sys.argv) > 2 and sys.argv[2] == '--files':
        res = [o.run(c) for c in file_cases(sys.argv[3:])]
    else:
        n = int(sys.argv[2]) if len(sys.argv) > 2 else 400
        res = [o.run(c) for c in cases(n, 17604)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.EXE / GAME.OVR', 'routines': ['tpov_006e:10ba'],
               'cases': res}, sys.stdout, separators=(',', ':'))


from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

if __name__ == '__main__':
    main()
