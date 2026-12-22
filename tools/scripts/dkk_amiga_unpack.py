#!/usr/bin/env python3
"""Unpacks Death Knights of Krynn Amiga v1.0's program (`game`, disk A): a self-extracting hunk executable. Its hunk 0
is the start code, hunks 1..118 are empty (BSS) places for the program's own hunks, hunk 119 the unpacker, hunk 120 the packed
data, hunk 121 its window. The start code runs here under unicorn as the system would start it, twice, with every hunk at another address the
second time: the longs that moved with a hunk are its relocations, so the result is a plain hunk executable.

Usage: python3 -P -E dkk_amiga_unpack.py GAME OUT.hunk
"""
import struct
import sys

from unicorn import Uc, UcError, UC_ARCH_M68K, UC_MODE_BIG_ENDIAN, UC_HOOK_CODE
from unicorn.m68k_const import UC_CPU_M68K_M68000, UC_M68K_REG_A7, UC_M68K_REG_PC

EXEC, STACK, RET = 0x2000, 0x20000, 0x3000


def hunks(d):
    """[(kind, size, bytes)] of a load file without relocations (the packed program has none)."""
    long = lambda p: struct.unpack_from('>I', d, p)[0]
    if long(0) != 0x3F3 or long(4) != 0:
        raise SystemExit('not an AmigaDOS hunk executable')
    n, p = long(8), 20
    sizes = [(long(p + 4 * i) & 0x3FFFFFFF) * 4 for i in range(n)]
    flags = [long(p + 4 * i) >> 30 for i in range(n)]
    p += 4 * n
    out = []
    while len(out) < n:
        kind = long(p) & 0x3FFFFFFF
        if kind in (0x3E9, 0x3EA):
            size = long(p + 4) * 4
            out.append((kind, d[p + 8:p + 8 + size]))
            p += 8 + size
        elif kind == 0x3EB:
            out.append((kind, b''))
            p += 8
        elif kind == 0x3F2:
            p += 4
        else:
            raise SystemExit('hunk type %x at %x: not the packed program' % (kind, p))
    return sizes, flags, out


def run(d, first, gap):
    sizes, _, parts = hunks(d)
    uc = Uc(UC_ARCH_M68K, UC_MODE_BIG_ENDIAN)
    uc.ctl_set_cpu_model(UC_CPU_M68K_M68000)
    uc.mem_map(0, 0x800000)
    bases, at = [], first
    for s in sizes:
        bases.append(at + 8)
        at = (at + 8 + s + 0xF & ~0xF) + gap
    for i, (b, s) in enumerate(zip(bases, sizes)):
        nxt = (bases[i + 1] - 4) >> 2 if i + 1 < len(bases) else 0
        uc.mem_write(b - 8, struct.pack('>II', s + 8, nxt))
        uc.mem_write(b, parts[i][1])
    uc.mem_write(4, struct.pack('>I', EXEC))
    uc.mem_write(EXEC - 0xD2, b'\x4e\x75')      # FreeMem: nothing
    uc.mem_write(STACK, struct.pack('>I', RET))
    uc.reg_write(UC_M68K_REG_A7, STACK)
    entry = []

    def code(u, addr, _size, _):
        if addr == bases[0] + 0x3A:             # the start code's rts: into the unpacked program
            entry.append(struct.unpack('>I', bytes(u.mem_read(u.reg_read(UC_M68K_REG_A7), 4)))[0])
            u.emu_stop()

    uc.hook_add(UC_HOOK_CODE, code, None, bases[0] + 0x3A, bases[0] + 0x3A)
    try:
        uc.emu_start(bases[0], RET, count=400_000_000)
    except UcError as e:
        raise SystemExit('%s at %x (unpacker %x)' % (e, uc.reg_read(UC_M68K_REG_PC), bases[-3]))
    if not entry:
        raise SystemExit('the unpacker did not finish (pc %x)' % uc.reg_read(UC_M68K_REG_PC))
    n = len(sizes) - 3                          # all but the unpacker, its data and its window
    return entry[0], bases[:n], sizes[:n], [bytes(uc.mem_read(b, s)) for b, s in zip(bases[:n], sizes[:n])]


def has_code(b):
    """An rts at an even offset: the packed file no longer says which hunks were code."""
    return any(b[i:i + 2] == b'\x4e\x75' for i in range(0, len(b), 2))


def main(argv):
    d = open(argv[0], 'rb').read()
    ea, ba, sizes, a = run(d, 0x100000, 0)
    eb, bb, _, b = run(d, 0x120040, 0x1230)
    flags = hunks(d)[1]
    first = ba.index(ea)
    assert first == bb.index(eb) == 1, 'the program starts at hunk 1'
    out, stats = [], [0, 0]
    for x, y in zip(a[1:], b[1:]):
        rel, plain, i = {}, bytearray(x), 0
        while i + 4 <= len(x):
            if x[i:i + 4] == y[i:i + 4]:
                i += 2
                continue
            va, vb = struct.unpack_from('>I', x, i)[0], struct.unpack_from('>I', y, i)[0]
            t = [k for k in range(1, len(ba)) if vb - va == bb[k] - ba[k] and 0 <= va - ba[k] <= sizes[k]]
            if len(t) != 1:
                i += 2                          # the long starts one word on
                continue
            struct.pack_into('>I', plain, i, va - ba[t[0]])
            rel.setdefault(t[0] - 1, []).append(i)
            i += 4
        z = bytearray(y)
        for t, offs in rel.items():
            for o in offs:
                struct.pack_into('>I', z, o, struct.unpack_from('>I', y, o)[0] - bb[t + 1])
        assert z == plain, 'a difference that is no relocation'
        out.append((bytes(plain), rel))
        stats[0] += sum(map(len, rel.values()))
    f = bytearray(struct.pack('>IIIII', 0x3F3, 0, len(out), 0, len(out) - 1))
    for k, (p, _) in enumerate(out):
        f += struct.pack('>I', len(p) // 4 | flags[k + 1] << 30)
    for k, (p, rel) in enumerate(out):
        kind = 0x3EB if not any(p) else 0x3E9 if k == 0 or has_code(p) else 0x3EA
        stats[1] += kind == 0x3E9
        f += struct.pack('>II', kind, len(p) // 4)
        if kind != 0x3EB:
            f += p
        if rel:
            f += struct.pack('>I', 0x3EC)
            for t in sorted(rel):
                f += struct.pack('>II%dI' % len(rel[t]), len(rel[t]), t, *rel[t])
            f += struct.pack('>I', 0)
        f += struct.pack('>I', 0x3F2)
    with open(argv[1], 'wb') as h:
        h.write(f)
    print('%d hunks (%d code), %d bytes, %d relocations' % (len(out), stats[1], len(f), stats[0]))


if __name__ == '__main__':
    main(sys.argv[1:])
