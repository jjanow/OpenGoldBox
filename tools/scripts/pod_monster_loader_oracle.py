#!/usr/bin/env python3
"""Pools of Darkness v1.10: LOADMON's monster loader tpov_0055:0367 (GAME.OVR 0x6952) and the record loader it calls,
tpov_006e:1aa3(record, 0, id) (GAME.OVR 0x122EC), run by the program itself (por_emu.py, unicorn) on made-up DAX
blocks, for GoldBox.Core's PodMonsterLoaderProgramTests (docs/re/pod-combat.md, "Hosting").

Usage (run with ``python3 -P -E``; needs unicorn 2.x; inputs are untrusted data):
    pod_monster_loader_oracle.py GAMEDIR [N] | gzip -9 > monster_loader.json.gz

The DAX block loader root 05c3:0915(ptr*, size*, id) is trapped: its three calls in order are MON1CHA, MON1SPC and
MON1ITM block id (the name the routine builds from the constants '1', 'MON', 'CHA' / 'SPC' / 'ITM', '.dax'); each
answers the case's block (size 0 = absent). A block lies in a zeroed buffer 0x400 bytes longer than itself, so a
short record or a partial effect / item reads zeros past its end (the program reads heap bytes there). GetMem
(0825:023F) gives zeroed arena memory, FreeMem (05C0:0000) and the key flush (0670:0311) return at once; the
message (047F:0B2E) and the halt (0670:0000) on a missing MON1CHA block end the case as "halt". DS:6DB2 (the class
item bits) is the program's (kept as "classBits", the private fixture's only program bytes). Output: JSON {"cases": [...]}: the blocks, the out pointers' targets (the record, the
item chain from +0x1A7 linked at +0x2A, the effect chain from +0x143 linked at +5), DS:94D4 after. The outputs
are the program's on random inputs; nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

LOADER = 0x65EB + 0x0367
GETMEM, FREEMEM, FLUSH, DAX, MSG, HALT = (0x825, 0x23F), (0x5C0, 0), (0x670, 0x311), (0x5C3, 0x915), (0x47F, 0xB2E), (0x670, 0)
REC, ITEM, EFX, FITEM = 0x1FE, 0x3F, 9, 0x11


class Halt(Exception):
    pass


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

        def getmem(em):
            seg, off = em.alloc(em.arg(0))
            em.uc.reg_write(UC_X86_REG_DX, seg)
            em.pop_ret(2, off)
        e.trap_start(*GETMEM, getmem)
        e.trap_start(*FREEMEM, Emu.ret(6))
        e.trap_start(*FLUSH, Emu.ret(0))
        e.trap_start(*DAX, self._dax)

        def halt(em):
            raise Halt()
        e.trap_start(*MSG, halt)
        e.trap_start(*HALT, halt)

    def _dax(self, em):
        # stack at entry: ret (4), ptr* (off, seg), size* (off, seg), id
        poff, pseg, soff, sseg, bid = (em.arg(k) for k in (0, 2, 4, 6, 8))
        kind = ('cha', 'spc', 'itm')[self.daxn]
        self.daxn += 1
        self.ids.append(bid & 0xFF)
        blk = bytes.fromhex(self.case[kind]) if self.case[kind] is not None else b''
        seg = 0
        if blk:
            seg, _ = em.alloc(len(blk) + 0x400)
            em.wb(seg * 16, blk)
        em.wb(pseg * 16 + poff, struct.pack('<HH', 0, seg))
        em.wb(sseg * 16 + soff, struct.pack('<H', len(blk)))
        em.pop_ret(10)

    def walk(self, ptr, nxt, size):
        out = []
        off, seg = ptr
        while (seg or off) and len(out) < 300:
            lin = seg * 16 + off
            out.append(self.e.rb(lin, size).hex())
            off, seg = struct.unpack('<HH', self.e.rb(lin + nxt, 4))
        return out

    def run(self, case):
        e = self.e
        e.reset_heap()
        e.set_dsb(0x94D4, 0x5A)
        self.case, self.daxn, self.ids = case, 0, []
        outs, _ = e.alloc(16)
        base = outs * 16
        e.wb(base, b'\xcc' * 12)
        # Pascal order: id, record out (far), items out (far), effects out (far)
        try:
            e.call(LOADER, [case['id'], outs, 8, outs, 4, outs, 0], limit=5_000_000)
        except Halt:
            case['halt'] = True
            case['ids'] = self.ids
            return case
        eo, es, io, iseg, ro, rs = struct.unpack('<6H', e.rb(base, 12))
        rec = e.rb(rs * 16 + ro, REC)
        o, s = struct.unpack_from('<HH', rec, 0x1A7)
        assert (o, s) == (io, iseg)
        o, s = struct.unpack_from('<HH', rec, 0x143)
        assert (o, s) == (eo, es)
        case['ids'] = self.ids
        case['result'] = {'record': rec.hex(), 'items': self.walk((io, iseg), 0x2A, ITEM),
                          'effects': self.walk((eo, es), 5, EFX), 'ds94d4': e.dsb(0x94D4)}
        return case


def cases(n, seed):
    rng = random.Random(seed)
    out = []

    def rnd(k):
        return bytes(rng.randrange(256) for _ in range(k))
    for i in range(n):
        cha = bytearray(rnd(REC))
        for k in range(7):
            cha[0x151 + k] = rng.choice([0, 0, 0, rng.randrange(1, 30), rng.randrange(256)])
        r = rng.random()
        if r < 0.05:
            cha = None
        elif r < 0.12:
            cha = cha[:rng.randrange(1, REC)]
        spc = None
        if rng.random() < 0.7:
            spc = rnd(EFX * rng.randrange(1, 7) + rng.choice([0, 0, 0, rng.randrange(1, EFX)])).hex()
        itm = None
        if rng.random() < 0.8:
            itm = rnd(FITEM * rng.randrange(1, 10) + rng.choice([0, 0, 0, rng.randrange(1, FITEM)])).hex()
        out.append({'id': rng.randrange(256), 'cha': None if cha is None else bytes(cha).hex(), 'spc': spc, 'itm': itm})
    return out


def main():
    o = Oracle(sys.argv[1])
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 400
    res = [o.run(c) for c in cases(n, 17606)]
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.EXE / GAME.OVR', 'routines': ['tpov_0055:0367', 'tpov_006e:1aa3'],
               'classBits': o.e.rb(o.e.ds(0x6DB2), 7).hex(), 'cases': res}, sys.stdout, separators=(',', ':'))


from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

if __name__ == '__main__':
    main()
