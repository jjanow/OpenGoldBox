#!/usr/bin/env python3
"""Read Curse of the Azure Bonds (DOS v1.3) state out of a DOSBox-X save state.

    python3 -I cotab_dosbox_state.py STATE.sav [CELL ...]     CELL = a VM word cell ($4BF2, 0x7EA8) or DS:xxxx[:size]

Prints the position DS:7229 (x, y, facing, wall ahead, event byte), the mode bytes DS:4FD4 / 4FD3, the loaded-game
flag DS:4FDB, the running script id DS:8B78 and the cells asked for. A state is taken as dosbox_state.py says (F12+S
with `savefile=` and `compresssaveparts=false`). DS = START's PSP + 0x10 + 0x0ABE; the word areas are read through
the far pointers DS:4FB2 ($4B00), DS:4FB6 ($7C00), DS:4FBA ($7A00), the script through DS:4FBE ($8000)
(docs/re/cotab-ecl.md section 3). No game data in this file.
"""
import struct
import sys
import zipfile

HEADER = 0x88
AREAS = [(0x4B00, 0x4EFF, 0x4FB2), (0x7C00, 0x7FFF, 0x4FB6), (0x7A00, 0x7BFF, 0x4FBA)]


def main(argv):
    z = zipfile.ZipFile(argv[1])
    ram = z.read('Memory')[HEADER:HEADER + 0x100000]
    ds = None
    for a in range(0, 0xA0000, 16):
        if ram[a] in (0x4D, 0x5A):
            owner = struct.unpack_from('<H', ram, a + 1)[0]
            if owner == a // 16 + 1 and ram[a + 8:a + 13] == b'START' and ram[a + 13] in (0, 0x2E):
                ds = (owner + 0x10 + 0x0ABE) << 4
                break
    if ds is None:
        sys.exit('START.EXE not found in the DOS memory chain')

    def u(off, size=1):
        return int.from_bytes(ram[ds + off:ds + off + size], 'little')

    def far(off):
        o, s = struct.unpack_from('<HH', ram, ds + off)
        return (s << 4) + o

    x, y, f, wall, event = ram[ds + 0x7229:ds + 0x722E]
    print(f'position {x},{y} facing {f} wall {wall} event {event:02X}')
    print(f'DS:4FD4 {u(0x4FD4)} DS:4FD3 {u(0x4FD3)} DS:4FDB {u(0x4FDB)} DS:8B78 {u(0x8B78)}')
    for c in argv[2:]:
        if c.upper().startswith('DS:'):
            p = c[3:].split(':')
            n = int(p[1]) if len(p) > 1 else 1
            print(f'DS:{p[0].upper()} = {u(int(p[0], 16), n):#x}')
            continue
        addr = int(c.lstrip('$'), 16)
        for lo, hi, ptr in AREAS:
            if lo <= addr <= hi:
                v = struct.unpack_from('<H', ram, far(ptr) + 2 * (addr - lo))[0]
                print(f'${addr:04X} = {v:#x}')
                break
        else:
            if 0x8000 <= addr <= 0x9DFF:
                print(f'${addr:04X} = {ram[far(0x4FBE) + addr - 0x8000]:#x}')
            else:
                sys.exit(f'${addr:04X} is not a stored cell')


if __name__ == '__main__':
    main(sys.argv)
