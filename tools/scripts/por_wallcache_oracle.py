#!/usr/bin/env python3
"""The wall-set cache DS:6AAE + 4*slot / DS:6AB0 + 4*slot as the wall-set loader (GAME.OVR 0x2F6FF) leaves it, run by
the program itself under unicorn on random call sequences, for GoldBox.Core.Tests PictureLoadProgramTests
(docs/re/view3d.md "Wall sets"; the game save copies these cells into $4AFA-$4AFF, 0x1FE70).

Usage: python3 -I por_wallcache_oracle.py GAMEDIR OUT.json   (GAMEDIR: the PoR v1.3 files; unicorn 2.x)

The set-up is por_picture_oracle.py's (the DAX read START 0802:0716 served from the game copy, GetMem / FreeMem
0AF8:023F / 0AF8:0254 on the arena, the key flush 0899:0104 logged, the fatal path's first call 0464:00FF logged as
"fatal" and ending the run). Per disk one machine (the wall buffer DS:6A58, the symbol slots DS:5E3A and the cache
carry over; the cache starts zeroed; the arena is started again before each call and the symbol slots set nil, which
the cache does not depend on), 250 calls (slot, set): slots 1-3 mostly, 0 and 4 now and then (refused), every
WALLDEF record of the disk, a missing one now and then (fatal). Per call: the 8 words DS:6AAE..6ABD (slots 0..3) and
whether the run was fatal. Out: tests/fixtures-private.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dax  # noqa: E402
from por_picture_oracle import DISK, SLOTS, WALLBUF, WALLCELLS, WALLS, PictureOracle  # noqa: E402


def run(gamedir, seed=64170):
    rnd = random.Random(seed)
    out = []
    for disk in range(1, 9):
        stem = 'WALLDEF%d' % disk
        o = PictureOracle(gamedir)
        if stem + '.DAX' not in o.files:
            continue
        ids = [bid for bid, _ in dax.DaxFile(o.files[stem + '.DAX']).blocks()]
        missing = next(i for i in range(250, 0, -1) if i not in ids)
        buf = o.galloc(3 * 780)
        o.set_dsptr(WALLBUF, buf)
        for s in range(5):
            o.set_dsptr(SLOTS + 4 * s, (0, 0))
        o.set_dsb(DISK, disk)
        mark = o.big
        calls = []
        for _ in range(250):
            r = rnd.random()
            slot = rnd.choice([0, 4]) if r < 0.04 else rnd.choice([1, 1, 2, 3])
            st = missing if rnd.random() < 0.03 else rnd.choice(ids)
            # the bump arena never frees: start it again after the wall buffer, the symbol slots nil (no stale frees);
            # neither touches the cache
            o.big = mark
            for s in range(5):
                o.set_dsptr(SLOTS + 4 * s, (0, 0))
            o.call(WALLS, [st, slot])
            log = o.take_log()
            calls.append({'slot': slot, 'set': st, 'fatal': ['fatal'] in [list(x) for x in log],
                          'cells': [o.dsw(WALLCELLS + 2 * i) for i in range(8)]})
        out.append({'disk': disk, 'calls': calls})
    return out


def main(argv):
    if len(argv) != 3:
        print(__doc__, file=sys.stderr)
        return 2
    res = {'source': 'GAME.OVR v1.3 0x2F6FF under unicorn (tools/scripts/por_wallcache_oracle.py)',
           'walls': run(argv[1])}
    with open(argv[2], 'w') as f:
        json.dump(res, f, indent=0)
    calls = [c for d in res['walls'] for c in d['calls']]
    ffff = sum(1 for c in calls if 0xFFFF in c['cells'][2:])
    print('calls', len(calls), 'fatal', sum(c['fatal'] for c in calls), 'with a 0xFFFF slot', ffff)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
