#!/usr/bin/env python3
"""Gateway DOS party recalculation, from both installed games.

python3 tools/scripts/gtsf_party_oracle.py DIR12 DIR100 > fresh.json
Compare with tests/fixtures-private/gtsf/party-oracle.json. Needs unicorn 2.x.
Only the records we make here and their changed fields go into the fixture.
"""
import json
import sys
from pathlib import Path

from por_emu import Emu


def characters():
    # Training limits at DS:1498, for the seven playable classes.
    for job, limit in enumerate((6, 6, 8, 8, 7, 6, 8)):
        for level in range(1, limit + 1):
            for wisdom in (12, 18):
                yield job, level, wisdom, None, 0
    for old, new in ((0, 2), (2, 5), (5, 2), (6, 5)):
        for level in (4, 5, 6):
            yield new, level, 18, old, 5


def run(folder, unit):
    exe, overlay = ((Path(folder) / name).read_bytes() for name in ("GAME.EXE", "GAME.OVR"))
    em = Emu(exe, overlay)
    entry = em.stubs[unit][0] + 0x03bf
    for job, level, wisdom, old, previous in characters():
        record = bytearray(0x1a6)
        record[0x74] = 7
        record[0x15] = wisdom
        record[0x109 + job] = level
        record[0xe6] = previous
        if old is not None:
            record[0x111 + old] = previous
        ptr = em.alloc(len(record))
        address = ptr[0] * 16 + ptr[1]
        em.wb(address, bytes(record))
        em.call(entry, ptr, limit=100_000)
        after = em.rb(address, len(record))
        yield dict(job=job, level=level, wisdom=wisdom, old=old, previous=previous,
                   attack=after[0x73], saves=list(after[0xdf:0xe4]), highest=after[0xe5],
                   attacks=after[0x11c], mask=after[0x12b], slots=list(after[0x12d:0x13c]))


if __name__ == "__main__":
    current, first = sys.argv[1:]
    cases = list(run(current, 0x010f))
    for a, b in zip(cases, run(first, 0x010d), strict=True):
        if a != b:
            raise ValueError((a, b))
    print("[" + ",\n".join(json.dumps(c, separators=(",", ":")) for c in cases) + "]")
