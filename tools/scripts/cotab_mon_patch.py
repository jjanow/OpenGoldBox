#!/usr/bin/env python3
"""Patch bytes of one block of a DOS DAX file in a scratch game copy (test rigs: e.g. a monster's turn-undead row).

    python3 -I cotab_mon_patch.py DAXFILE BLOCK OFFSET=VALUE [OFFSET=VALUE ...]

Rewrites DAXFILE in place (a scratch copy, never a master) with every block stored as literal runs (the DOS RLE's
count bytes below 0x80: count + 1 literal bytes), the given bytes of block BLOCK changed, and the index (offsets,
packed sizes) rebuilt. A block id that occurs twice is patched in each. The program reads such a file as any other.

Curse of the Azure Bonds ships no monster with a turn-undead row (record +0xE9 is 0 in every MON<n>CHA.DAX block),
so Turn Undead's turned / destroyed lines need one: e.g. `MON1CHA.DAX 83 0xE9=1` (row 1, the skeleton's) and
`MON1CHA.DAX 86 0xE9=7`. Patch the DOSBox-X copy and the folder the module is imported from alike.
No game data in this file.
"""
import pathlib
import struct
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from dax import DaxFile  # noqa: E402


def literal(raw):
    out = bytearray()
    for i in range(0, len(raw), 64):  # a count byte of 0x7F hangs the program's decoder: short runs
        run = raw[i:i + 64]
        out.append(len(run) - 1)
        out += run
    return bytes(out)


def main(argv):
    if len(argv) < 4:
        sys.exit(__doc__)
    path = pathlib.Path(argv[1])
    block = int(argv[2], 0)
    edits = [tuple(int(v, 0) for v in a.split('=')) for a in argv[3:]]
    dax = DaxFile(str(path))
    if dax.variant != 'dos':
        sys.exit('not a DOS DAX file')
    index = bytearray()
    body = bytearray()
    hit = 0
    for e in dax.entries:
        raw = bytearray(dax.block(e))
        if e.id == block:
            hit += 1
            for off, val in edits:
                print(f'block {e.id} +0x{off:X}: {raw[off]} -> {val}')
                raw[off] = val
        comp = literal(bytes(raw))
        index += struct.pack('<BiHH', e.id, len(body), len(raw), len(comp))
        body += comp
    if not hit:
        sys.exit(f'block {block} not in {path}')
    path.write_bytes(struct.pack('<H', len(index)) + bytes(index) + bytes(body))
    check = dict(DaxFile(str(path)).blocks())
    assert all(check[block][off] == val for off, val in edits)


if __name__ == '__main__':
    main(sys.argv)
