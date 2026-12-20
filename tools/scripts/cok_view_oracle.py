#!/usr/bin/env python3
"""Champions of Krynn v1.2: the ECL character-view reader (GAME.OVR 0x921A, tpov_004e:07d9) and writer (0x9641,
tpov_004e:0c00) run by the program itself (por_emu.py, unicorn) on made-up 409-byte party records, for the view
tests (docs/re/cok-view.md).

Usage: python3 -P cok_view_oracle.py GAMEDIR OUT.json   (GAMEDIR: the CoK v1.2 files; needs unicorn 2.x, which is in
the user site-packages here, so -P rather than -I)

Each trial is a party list of 1-6 records of random bytes (record 0x5A forced to 6 in every third trial, so the
level pair flag tpov_00f7:0efb is exercised; record 0x188 cycles 0-8 for the k = 0x100 map; record 0x1B spans
2-26 for the k = 0x2CF table), a current member, the "member missing" byte DS:8855 and the disk byte DS:5782.
``reads``: every offset k = 0 ... 0x3FF of $7C00 whose case the reader handles, with the value it returns (cases that
set no value return whatever the emulated stack held; a test skips those). ``writes``: offsets 0 ... 0x12F and the
disk / wall-set cells with a few values each: the record bytes the writer changed, the disk bytes DS:5782 / DS:5783,
DS:883B and the wall-set loads (tpov_010b:1025, OVR 0x3E2BB, trapped; logged as [set, slot]). por_emu works for
CoK's Turbo Pascal 6.0 START.EXE / GAME.OVR as is. The seed is fixed (1). Nothing from the game is stored: the
records are random and the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x199
NEXT = 0x17F                       # far pointer to the next party member (offset, segment)
READER, WRITER, WALL_LOADER = 0x921A, 0x9641, 0x3E2BB
CUR, HEAD, AREA = 0x6096, 0x609A, 0x4B2C
DISK, OLD_DISK, MISSING, REMOVE = 0x5782, 0x5783, 0x8855, 0x883B
TRIALS = 12
WRITE_KS = list(range(0, 0x130)) + [0x312, 0x322, 0x324, 0x326]


def main(game, out):
    e = Emu(open(os.path.join(game, 'START.EXE'), 'rb').read(), open(os.path.join(game, 'GAME.OVR'), 'rb').read())
    rng = random.Random(1)
    walls = []

    def wall_trap(em):
        walls.append([em.arg(2), em.arg(0)])  # (set, slot): Pascal pushes the set first (Ghidra lists it second)
        em.pop_ret(4)
    e.trap_ovr(WALL_LOADER, wall_trap)

    def setup(recs, pos, disk):
        e.reset_heap()
        ptrs = [e.alloc(REC) for _ in recs]
        for i, (seg, off) in enumerate(ptrs):
            e.wb(seg * 16 + off, recs[i])
            nxt = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            e.wb(seg * 16 + off + NEXT, struct.pack('<HH', nxt[1], nxt[0]))
        e.set_dsptr(HEAD, ptrs[0])
        e.set_dsptr(CUR, ptrs[pos])
        area = e.alloc(0x800)
        e.set_dsptr(AREA, area)
        e.wb(area[0] * 16 + 0x67C, struct.pack('<H', 0x1234))  # $7F3E
        e.set_dsb(DISK, disk)
        e.set_dsb(OLD_DISK, 0)
        e.set_dsb(REMOVE, 0)
        return ptrs

    trials = []
    for trial in range(TRIALS):
        count = rng.randint(1, 6)
        pos = rng.randrange(count)
        pool = [0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8, 13, 20, 0x7F, 0x80, 0xFF]
        recs = [bytearray(rng.choice(pool + [rng.randrange(256)]) for _ in range(REC)) for _ in range(count)]
        if trial % 3 == 0:
            recs[pos][0x5A] = 6
        if trial in (3, 6):  # L's scan: the seventh class byte 0xFF (trial 3), the fallback 0x100 (trial 6)
            recs[pos][0xF9:0x100] = bytes(6) + bytes([9 if trial == 3 else 0])
            recs[pos][0x100], recs[pos][0xD7], recs[pos][0x106] = 9, 3, 7
        recs[pos][0x188] = trial % 9
        recs[pos][0x1B] = rng.randint(2, 26)
        # the record bytes that are the link are rewritten by setup; keep the stored copy equal
        for r in recs:
            r[NEXT:NEXT + 4] = bytes(4)
        recs = [bytes(r) for r in recs]
        missing, disk = rng.randint(0, 1), rng.randint(1, 3)
        ptrs = setup(recs, pos, disk)
        recs = [e.rb(s * 16 + o, REC) for s, o in ptrs]  # with the links as the program sees them
        e.set_dsb(MISSING, missing)
        flag = e.alloc(2)
        reads = []
        for k in range(0x400):
            e.wb(flag[0] * 16, b'\x55')
            ax, _ = e.call(READER, [0x7C00 + k, flag[0], flag[1]])
            if e.rb(flag[0] * 16)[0]:
                reads.append([k, ax])
        writes = []
        for k in WRITE_KS:
            for v in (0, 1, 0x80, 0x81, 0xB3, 0xFF, rng.randrange(0x10000)):
                ptrs = setup(recs, pos, disk)
                walls.clear()
                e.call(WRITER, [0x7C00 + k, v])
                seg, off = ptrs[pos]
                after = e.rb(seg * 16 + off, REC)
                diff = [[i, after[i]] for i in range(REC) if after[i] != recs[pos][i]]
                writes.append([k, v, diff, e.dsb(DISK), e.dsb(OLD_DISK), e.dsb(REMOVE), walls[:]])
        trials.append(dict(recs=[r.hex() for r in recs], pos=pos, missing=missing, disk=disk, reads=reads,
                           writes=writes))
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump(dict(program='CoK v1.2 GAME.OVR', reader=READER, writer=WRITER, trials=trials), f)
    print(TRIALS, 'trials,', sum(len(t['reads']) for t in trials), 'reads,', sum(len(t['writes']) for t in trials),
          'writes')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
