#!/usr/bin/env python3
"""The monster loader (GAME.OVR 0x1EEAA) run by the program itself (por_emu.py, unicorn), for GoldBox.Core's
MonsterLoadProgramTests (docs/re/ecl-format.md "Encounters", LOADMON).

Usage: python3 -I por_monster_oracle.py GAMEDIR OUT.json.gz     (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

0x1EEAA(id, record) with the disk byte DS:5376 = d for every block id of every MON<d>CHA.DAX, twice with different
RandSeeds: it reads MON<d>CHA (the record), MON<d>SPC (effects, 9-byte entries) and MON<d>ITM (items, 63-byte
entries), sets the icon size byte by race and rolls the five icon colours (the dice 0x2BCCD as they are). The DAX
reader START 0x8736 is trapped and serves the player's blocks (dax.py) from the emulator's arena, as do GetMem /
FreeMem. Out: the record, the effect and item lists and RandSeed; the data is the player's, so the output goes in
tests/fixtures-private.

Ledger entry. Roots: 0x1EEAA, 0x1F248 (ADDNPC; 0x1EEAA inside it), 0x2F9BE (the GEO loader, every block). Trapped: O:1F42C and O:1E468 (in the ADDNPC cases), S:8736 (START 0802:0716, DAX block read), S:B1BF / S:B1D4 (GetMem / FreeMem),
S:8A94 (START 0899:0104), S:7C85 and S:8990 (the missing-file message and halt; never reached here).
"""
import gzip
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import dax  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

LOADER = 0x1EEAA


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name.upper():
            return os.path.join(dirpath, f)
    return None


def pstr(em, seg, off):
    b = em.rb(seg * 16 + off, 256)
    return b[1:1 + b[0]].decode('latin-1')


def main():
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    gamedir, out = sys.argv[1], sys.argv[2]
    with open(find(gamedir, 'START.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    files = {}

    def blocks(name):
        if name not in files:
            p = find(gamedir, name)
            files[name] = dict(dax.DaxFile(p).blocks()) if p else {}
        return files[name]

    reads = []

    def read(em):
        name = pstr(em, em.arg(16), em.arg(14)) + pstr(em, em.arg(12), em.arg(10))
        bid = em.arg(8) & 0xFF
        data = blocks(name).get(bid)
        reads.append([name, bid, len(data) if data else 0])
        size = (em.arg(6), em.arg(4))
        ptr = (em.arg(2), em.arg(0))
        if data:
            seg, off = em.alloc(len(data))
            em.wb(seg * 16 + off, data)
            em.wb(ptr[0] * 16 + ptr[1], struct.pack('<HH', off, seg))
        em.wb(size[0] * 16 + size[1], struct.pack('<H', len(data) if data else 0))
        em.pop_ret(0x12)

    def getmem(em):
        seg, off = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(2, off)

    def halt(em):
        raise RuntimeError('missing file: %s' % reads[-1:])
    e.trap_start(0x802, 0x716, read)
    e.trap_start(0xAF8, 0x23F, getmem)
    e.trap_start(0xAF8, 0x254, Emu.ret(6))
    e.trap_start(0x899, 0x104, Emu.ret(0))
    e.trap_start(0x709, 0xBF5, halt)
    e.trap_start(0x899, 0x0, halt)

    def chain(p, nxt, size):
        out = []
        o, s = struct.unpack('<HH', e.rb(p, 4))
        while (s, o) != (0, 0) and len(out) < 64:
            out.append(e.rb(s * 16 + o, size).hex())
            o, s = struct.unpack('<HH', e.rb(s * 16 + o + nxt, 4))
        return out

    rnd = random.Random(20261128)
    cases = []
    for d in range(1, 9):
        cha = blocks('MON%dCHA.DAX' % d)
        for bid in sorted(cha):
            for _ in range(2):
                e.reset_heap()
                rec = e.alloc(0x11D)
                e.wb(rec[0] * 16, bytes(rnd.randrange(256) for _ in range(0x11D)))
                e.set_dsb(0x5376, d)
                seed = rnd.randrange(1 << 32)
                e.set_randseed(seed)
                reads.clear()
                e.call(LOADER, (bid, rec[0], rec[1]))
                lin = rec[0] * 16 + rec[1]
                cases.append({'disk': d, 'id': bid, 'seed': seed, 'reads': list(reads),
                              'record': e.rb(lin, 0x11D).hex(), 'effects': chain(lin + 0x7F, 5, 9),
                              'items': chain(lin + 0xC8, 0x2A, 63), 'seedAfter': e.randseed()})
    # ADDNPC 0x1F248(id): the party-size guard ($6E3E < 8), GetMem, 0x1EEAA, morale Random(256) at +0xAB, the class
    # pick and the body / head bytes from the DS tables; 0x1F42C (the append) and 0x1E468 trapped, the record logged.
    npc = []
    added = []
    e.trap_ovr(0x1F42C, lambda em: (added.append((em.arg(2), em.arg(0))), em.pop_ret(4)))
    e.trap_ovr(0x1E468, Emu.ret(2))
    for d in range(1, 9):
        cha = blocks('MON%dCHA.DAX' % d)
        for bid in sorted(cha):
            for rep in range(3):
                e.reset_heap()
                zone1 = e.alloc(0x800)
                e.set_dsptr(0x49D6, zone1)
                size = rnd.choice([0, 1, 5, 7, 7, 8, 9]) if rep == 2 else rnd.randrange(8)
                e.wb(zone1[0] * 16 + 0x67C, struct.pack('<H', size))
                e.set_dsb(0x5376, d)
                seed = rnd.randrange(1 << 32)
                e.set_randseed(seed)
                added.clear()
                e.call(0x1F248, (bid,))
                rec = e.rb(added[0][0] * 16 + added[0][1], 0x11D).hex() if added else None
                npc.append({'disk': d, 'id': bid, 'size': size, 'seed': seed, 'record': rec, 'seedAfter': e.randseed()})
    # The GEO loader 0x2F9BE(id): GEO<d> block id (must be 0x402 bytes) into the map buffer DS:6A5C, $49C5 := id.
    geo = []
    for d in range(1, 9):
        for bid in sorted(blocks('GEO%d.DAX' % d)):
            e.reset_heap()
            zone0 = e.alloc(0x800)
            e.set_dsptr(0x49D2, zone0)
            mp = e.alloc(0x400)
            e.wb(mp[0] * 16, bytes(rnd.randrange(256) for _ in range(0x400)))
            e.set_dsptr(0x6A5C, mp)
            e.set_dsb(0x5376, d)
            if len(blocks('GEO%d.DAX' % d)[bid]) != 0x402:
                continue
            e.call(0x2F9BE, (bid,))
            geo.append({'disk': d, 'id': bid, 'planes': e.rb(mp[0] * 16, 0x400).hex(),
                        'cell49C5': struct.unpack('<H', e.rb(zone0[0] * 16 + 0x18A, 2))[0]})
    with gzip.open(out, 'wt') as f:
        json.dump({'source': 'GAME.OVR v1.3 0x1EEAA / 0x1F248 under unicorn (tools/scripts/por_monster_oracle.py)',
                   'cases': cases, 'npc': npc, 'geo': geo}, f)
    print('%d cases, %d with effects, %d with items' % (len(cases), sum(1 for c in cases if c['effects']),
                                                         sum(1 for c in cases if c['items'])))
    return 0


if __name__ == '__main__':
    sys.exit(main())
