#!/usr/bin/env python3
"""The after-combat summary 0x5E94 run by the program itself (v1.3, por_emu.py / unicorn), for GoldBox.Client's
SummaryProgramTests (docs/re/combat-format.md "After combat"; s64 lane R).

Usage: python3 -I por_summary_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

Cases (fixed seed): 0x5E94(share) for every combination of DS:443A (a hostile creature that did not flee), DS:84D4
(duel), DS:443B (the party fled) and DS:84DA (the duel's winner), with shares 0..2^31 (the number text START 0xC2E6 and
the string routines run). Trapped and logged: the window START 0x41F8 (03F1:02E8: its six numbers), the fixed-cell text
START 0x76B6 (0709:0626: column, row, colour, string) and the menu routine 0x2CC8C (its text; answers Return).
Roots (e.call): 0x5E94. Traps: START 0x41F8, 0x76B6; GAME.OVR 0x2CC8C. The output holds the program's texts: it
belongs in tests/fixtures-private only.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from por_spell_oracle import find  # noqa: E402

SUMMARY, WINDOW, TEXT, MENU = 0x5E94, 0x41F8, 0x76B6, 0x2CC8C


def main(argv):
    if len(argv) != 3:
        print(__doc__)
        return 2
    with open(find(argv[1], 'START.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(argv[1], 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    log = []

    def pstr(seg, off):
        b = e.rb(seg * 16 + off, 256)
        return b[1:1 + b[0]].decode('latin-1')

    def window(em):  # (left, top, right, bottom, ?, ?, title) pushed in that order
        log.append(['window', [em.arg(k) & 0xFF for k in (14, 12, 10, 8, 6, 4)], pstr(em.arg(2), em.arg(0))])
        em.pop_ret(16)

    def text(em):
        log.append(['text', em.arg(8) & 0xFF, em.arg(6) & 0xFF, em.arg(4) & 0xFF, pstr(em.arg(2), em.arg(0))])
        em.pop_ret(10)

    def menu(em):
        log.append(['menu', pstr(em.arg(16), em.arg(14))])
        em.wb(em.arg(2) * 16 + em.arg(0), [0])
        em.pop_ret(22, 13)
    e.trap_start(0, WINDOW, window)
    e.trap_start(0, TEXT, text)
    e.trap_ovr(MENU, menu)
    rnd = random.Random(0x5E94)
    out = []
    for flags in range(16):
        for _ in range(12):
            hostile, duel, fled, winner = flags & 1, flags >> 1 & 1, flags >> 2 & 1, flags >> 3 & 1
            share = rnd.choice([0, 1, 9, 10, 99, 250, 1000, 65535, 65536, 999999, 0x7FFFFFFF, rnd.randrange(1 << 31)])
            e.set_dsb(0x443A, hostile)
            e.set_dsb(0x84D4, duel)
            e.set_dsb(0x443B, fled)
            e.set_dsb(0x84DA, winner)
            log.clear()
            e.call(SUMMARY, [share >> 16, share & 0xFFFF])  # a longint value: high word pushed first
            out.append({'hostile': hostile, 'duel': duel, 'fled': fled, 'winner': winner, 'share': share,
                        'log': list(log)})
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/por_summary_oracle.py)',
                   'summary': out}, f, indent=0)
    print('summary %d' % len(out))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
