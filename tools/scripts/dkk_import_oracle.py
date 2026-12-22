#!/usr/bin/env python3
"""Death Knights of Krynn v1.10: the character load tpov_005a:10d7, for a Champions of Krynn character (DS:C468 = 0, the
import) and for the game's own files (1), run by the program itself (por_emu.py, unicorn), for GoldBox.Core's
DkkCokImportTests (docs/re/dkk-cok-import.md).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E dkk_import_oracle.py GAMEDIR OUT.json

Each case: a made-up record file (random bytes; class 0-16, race 0-7 and an age around the caps), 0-8 items whose types are often
those the import leaves behind, 0-3 effects, for the own game sometimes a caster file. Traps: the file routines of the root
(open 62f4, exists 6516, block read b997, close b92d, the disk-error switch 51aa, 6e60), GetMem a2af / FreeMem a2c4, the
item node 6ece, and the three recalculations at the end (tpov_00cf:0e46, tpov_00c5:16d8, tpov_00e5:050b), whose order and
arguments are recorded. Output: the 216-byte record with the caster pointer as 0 / 1, the caster part, the item and effect
lists. Every input byte is made up, so nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

LOAD = 0x10D7
RECALCS = [(0xCF, 0x0E46, 4, 'stat'), (0xC5, 0x16D8, 6, 'strength'), (0xE5, 0x050B, 4, 'class')]
CASES = 240
DROPPED = [42, 47, 58, 60, 63, 69, 72]


def main(game, out):
    e = Emu(open(os.path.join(game, 'START.EXE'), 'rb').read(), open(os.path.join(game, 'GAME.OVR'), 'rb').read())
    if e.dseg != 0xBCE:
        raise SystemExit('not Death Knights v1.10 (data segment %#x)' % e.dseg)

    def unit(p):
        return next(fo for fo, _, q in e.units if q == p)

    def lin(k):
        return e.arg(k + 2) * 16 + e.arg(k)

    def string(at):
        return e.rb(at + 1, e.rb(at)[0]).decode('latin1').upper()

    files, open_file, calls = {}, [b'', 0], []

    def reset(em):
        open_file[:] = [files[string(lin(10))], 0]
        em.pop_ret(14, 0)

    def read(em):
        data = open_file[0][open_file[1]:open_file[1] + em.arg(4)]
        open_file[1] += len(data)
        em.wb(lin(6), data)
        em.wb(lin(0), struct.pack('<H', len(data)))
        em.pop_ret(14)

    def pointer(em, size, args):
        seg, off = em.alloc(size)
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(args, off)

    def recalc(name, args):
        def f(em):
            calls.append([name] + ([em.arg(0) & 0xFF] if args == 6 else []))
            em.pop_ret(args)
        return f

    e.trap_start(0, 0x62F4, reset)
    e.trap_start(0, 0x6516, lambda em: em.pop_ret(4, 1 if string(lin(0)) in files else 0))
    e.trap_start(0, 0xB997, read)
    e.trap_start(0, 0xB92D, Emu.ret(4))
    e.trap_start(0, 0x51AA, Emu.ret(12))
    e.trap_start(0, 0x6E60, Emu.ret(0))
    e.trap_start(0, 0xA2AF, lambda em: pointer(em, em.arg(0), 2))
    e.trap_start(0, 0xA2C4, Emu.ret(6))
    e.trap_start(0, 0x6ECE, lambda em: pointer(em, 0x3F, 0))
    for p, off, args, name in RECALCS:
        e.trap_ovr(unit(p) + off, recalc(name, args))

    def chain(at, size, nxt):
        nodes = []
        while True:
            off, seg = struct.unpack('<HH', e.rb(at, 4))
            if not (off or seg):
                return nodes
            nodes.append(e.rb(seg * 16 + off, size).hex())
            at = seg * 16 + off + nxt

    rng = random.Random(231)
    cases = []
    for i in range(CASES):
        own = i % 4 == 3
        rec = bytearray(rng.randrange(256) for _ in range(0xD8 if own else 0x199))
        race, cls, age = rng.randrange(8), rng.randrange(17), rng.choice([20, 49, 50, 51, 199, 200, 201, 299, 300, 301, 1199, 1200, 1201, 5000])
        at = (0x20, 0x21, 0x26) if own else (0x5A, 0x5B, 0x60)
        rec[at[0]], rec[at[1]] = race, cls
        rec[at[2]:at[2] + 2] = struct.pack('<H', age)
        items = bytearray(rng.randrange(256) for _ in range(63 * rng.randrange(9)))
        for k in range(0x2E, len(items), 63):
            items[k] = rng.choice(DROPPED) if rng.random() < 0.4 else rng.randrange(256)
        effects = bytes(rng.randrange(256) for _ in range(9 * rng.randrange(4)))
        wiz = bytes(rng.randrange(256) for _ in range(0xDC)) if own and rng.random() < 0.6 else None
        if i % 11 == 0:
            items += bytes(5)  # a short tail ends the list
        stem = 'HERO'
        files.clear()
        files[stem + ('.GAM' if own else '.SAV')] = bytes(rec)
        if items:
            files[stem + ('.JNK' if own else '.STF')] = bytes(items)
        if effects:
            files[stem + ('.EFF' if own else '.SFX')] = effects
        if wiz:
            files[stem + '.WIZ'] = wiz
        e.reset_heap()
        calls.clear()
        e.set_dsb(0xC468, 1 if own else 0)
        name = e.alloc(16)
        path = (stem + ('.GAM' if own else '.SAV')).encode()
        e.wb(name[0] * 16, bytes([len(path)]) + path)
        r = e.alloc(0xD8)
        e.call(unit(0x5A) + LOAD, [name[0], name[1], r[0], r[1], 1, 1])
        got = bytearray(e.rb(r[0] * 16, 0xD8))
        item_list, effect_list = chain(r[0] * 16 + 0x7D, 63, 0x2A), chain(r[0] * 16 + 0x3A, 9, 5)
        off, seg = struct.unpack_from('<HH', got, 0xC2)
        caster = None
        # the own record's saved pointer without a .WIZ file stays (nothing is there): only a part read or made counts
        if (wiz is not None) if own else (off or seg):
            caster = e.rb(seg * 16 + off, 0xDC).hex()
        for k in (0x7D, 0x3A):
            got[k:k + 4] = bytes(4)
        got[0xC2:0xC6] = bytes([1 if caster else 0, 0, 0, 0])

        def ended(nodes, k):  # the lists' own pointers: 0
            return [n[:2 * k] + '00000000' + n[2 * k + 8:] for n in nodes]
        cases.append(dict(own=own, record=bytes(rec).hex(), items=bytes(items).hex(), effects=effects.hex(), wiz=wiz and wiz.hex(),
                          out=got.hex(), outWiz=caster, outItems=ended(item_list, 0x2A), outEffects=ended(effect_list, 5), calls=calls[:]))
    with open(out, 'w') as f:
        json.dump(dict(program='Death Knights v1.10 GAME.OVR', cases=cases), f)
    print(CASES, 'cases,', sum(len(c['outItems']) for c in cases), 'items kept of',
          sum(len(c['items']) // 126 for c in cases), sorted({json.dumps(c['calls']) for c in cases}))


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
