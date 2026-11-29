#!/usr/bin/env python3
"""Secret of the Silver Blades v1.3 (= v1.30): LOADMON (GAME.OVR 0x1019) run by the program itself (por_emu.py,
unicorn) at each difficulty level, for GoldBox.Core's DifficultyProgramTests (docs/re/sotsb-difficulty.md).

Usage: python3 -I sotsb_difficulty_oracle.py GAMEDIR OUT.json     (GAMEDIR: the SotSB v1.3 files; needs unicorn 2.x)

The level is the word at globals +1000 ($4CF4; the area pointer DS:67C6). The monster loader (OVR 0x947F) is trapped
and hands LOADMON a made-up 439-byte record (random bytes, with the hostile byte 0x1A8, maximum HP 0x70 and current HP
0x1B5 set per case); the operand fetches (OVR 0x9073, 0x91AB) and the combat-icon load (OVR 0x42D41) are trapped too.
After the call the records LOADMON appended to the combat list are read back (one, or three for every 16th case:
the copies): each one's maximum and current HP, and every byte of the first that changed.
Nothing from the game is stored: the records are random and the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

REC = 0x1B7
LOADMON, OPERANDS, OPERAND, MONSTER_LOADER, ICON_LOADER = 0x1019, 0x9073, 0x91AB, 0x947F, 0x42D41
GETMEM = 0xC8F9  # START: System.GetMem (size) -> far pointer
LEVELS = [0, 1, 2, 3, 4, 5, 6, 0xFFFF]


def main(game, out):
    e = Emu(open(os.path.join(game, 'START.EXE'), 'rb').read(), open(os.path.join(game, 'GAME.OVR'), 'rb').read())
    rng = random.Random(7)
    state = {}

    e.trap_ovr(OPERANDS, Emu.ret(2))
    e.trap_ovr(OPERAND, lambda em: em.pop_ret(2, {1: 5, 2: state['count'], 3: 9}[em.arg(0) & 0xFF]))
    e.trap_ovr(ICON_LOADER, Emu.ret(8))

    def getmem(em):
        seg, off = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(2, off)
    e.trap_start(0, GETMEM, getmem)

    def loader(em):
        # (id, var record ptr, var items, var effects): Pascal pushes the first parameter first
        seg, off = em.alloc(REC)
        em.wb(seg * 16 + off, state['rec'])
        rec_off, rec_seg = em.arg(8), em.arg(10)
        em.wb(rec_seg * 16 + rec_off, struct.pack('<HH', off, seg))
        for k in (0, 4):  # item and effect lists: none
            o, s = em.arg(k), em.arg(k + 2)
            em.wb(s * 16 + o, b'\0\0\0\0')
        state['ptr'] = (seg, off)
        em.pop_ret(14)
    e.trap_ovr(MONSTER_LOADER, loader)

    cases = []
    hp_pairs = [(m, m) for m in range(256)] + [(rng.randrange(256), rng.randrange(256)) for _ in range(64)]
    for level in LEVELS:
        for hostile in (0, 1, 2):
            for n, (mx, cur) in enumerate(hp_pairs):
                state['count'] = 3 if n % 16 == 0 else 1
                rec = bytearray(rng.randrange(256) for _ in range(REC))
                rec[0x1A8], rec[0x70], rec[0x1B5] = hostile, mx, cur
                rec[0x19D:0x1A1] = b'\0\0\0\0'
                state['rec'] = bytes(rec)
                e.reset_heap()
                area = e.alloc(0x800)
                e.wb(area[0] * 16 + 1000, struct.pack('<H', level))
                e.set_dsptr(0x67C6, area)
                head = e.alloc(REC)
                e.set_dsptr(0x7D3C, head)
                e.set_dsptr(0x7D38, head)
                e.set_dsb(0x59BA, 0)
                e.call(LOADMON)
                # every record LOADMON appended after the list head: [max HP 0x70, current HP 0x1B5] each,
                # and for the first the bytes that changed (besides the icon slot 0x155 and the next pointer 0x19D)
                ptr, hp, diff = head, [], None
                while True:
                    nxt_off, nxt_seg = struct.unpack('<HH', e.rb(ptr[0] * 16 + ptr[1] + 0x19D, 4))
                    if nxt_off == 0 and nxt_seg == 0:
                        break
                    ptr = (nxt_seg, nxt_off)
                    after = e.rb(nxt_seg * 16 + nxt_off, REC)
                    hp.append([after[0x70], after[0x1B5]])
                    if diff is None:
                        diff = [[i, after[i]] for i in range(REC) if after[i] != rec[i] and i not in (0x155, 0x19D, 0x19E, 0x19F, 0x1A0)]
                cases.append([level, hostile, mx, cur, state['count'], hp, diff])
    with open(out, 'w') as f:
        json.dump(dict(program='SotSB v1.3 GAME.OVR', loadmon=LOADMON, cases=cases), f)
    print(len(cases), 'cases')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
