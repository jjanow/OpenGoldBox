#!/usr/bin/env python3
"""The main program (START 0x0006) run by the program itself as a dispatch oracle (por_emu.py, unicorn), for
GoldBox.Client's MainProgramProgramTests (docs/re/start-menu.md §1, Program.cs).

Usage: python3 -I por_main_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

From the entry point START 0000:0006 with a made-up PSP (DS:4422 = its segment; the DOS command tail at PSP:0080):
every far call the main program makes is trapped and logged in order (the unit inits START 0x0006-0x00F1, the
configuration START 0x4354 among them, the start-up 0xE600, the introduction 0x06FB, the code wheel 0x0AA9, the party
menu 0x19AE0, the view colours 0x2EA4C(11, 0, 7, 6), the area loop 0x403E, the exit 0899:0000), except ParamStr
(START 0AF8:16BC, reading the made-up PSP) and the string compare (START 0AF8:0C10), which run. The run ends at the
exit START 0899:0000 (logged). Cases: command tails with and without the program's word, in other cases, with
other words, leading blanks, tabs and longer tails. Out: per tail the call log.

Ledger entry. Root: START 0x0006 (S:0006). Trapped (logged, returned): every lcall target of S:0006-S:014C except
S:C63C (ParamStr) and S:BB90 (compare), i.e. S:AF80, S:A400, S:A310, S:8CB2, S:8ACC, S:8988, S:8012, S:708A, S:4354,
S:4277, S:3ED0, S:3DA0, S:3C3E, the overlay unit inits O:324E2 ... O:B4, O:E600, O:6FB, O:AA9, O:19AE0, O:2EA4C,
O:403E; S:8990 (the exit, ends the run) and S:B069 (Halt).
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from capstone import Cs, CS_ARCH_X86, CS_MODE_16  # noqa: E402

PSP = 0x3E00
RUN = {0xC63C, 0xBB90}
ARGS = {('O', 0x2EA4C): 8}
NAMES = {('S', 0x4354): 'config', ('O', 0xE600): 'startup', ('O', 0x6FB): 'intro', ('O', 0xAA9): 'codewheel',
         ('O', 0x19AE0): 'partymenu', ('O', 0x2EA4C): 'colours', ('O', 0x403E): 'arealoop', ('S', 0x8990): 'exit',
         ('S', 0xB069): 'halt'}


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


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
    stubs = {p: fo for fo, size, p in e.units}
    targets = []
    for i in Cs(CS_ARCH_X86, CS_MODE_16).disasm(e.S[0x6:0x151], 0x6):
        if i.mnemonic == 'lcall':
            sg, of = [int(x, 16) for x in i.op_str.split(',')]
            if sg in stubs and e.S[sg * 16 + of:sg * 16 + of + 2] == b'\xcd\x3f':
                targets.append(('O', stubs[sg] + struct.unpack_from('<H', e.S, sg * 16 + of + 2)[0], sg, of))
            else:
                targets.append(('S', sg * 16 + of, sg, of))
    log = []

    def trap(kind, addr):
        name = NAMES.get((kind, addr), '%s:%X' % (kind, addr))

        def f(em):
            log.append(name)
            if name in ('exit', 'halt'):
                em.uc.emu_stop()
                return
            em.pop_ret(ARGS.get((kind, addr), 0))
        return f
    for kind, addr, sg, of in targets:
        if kind == 'S' and addr in RUN:
            continue
        # trap at the stub entry for overlay routines (the far call lands there before the INT 3Fh)
        e.trap_start(sg, of, trap(kind, addr))
    tails = ['', ' STING', ' sting', ' Sting', ' STING X', '   STING', '\tSTING', ' STINGS', ' STIN', ' X STING',
             ' STING\t2', ' /STING', ' STING' + ' ' * 40, ' ' + 'A' * 60, ' STIN G']
    cases = []
    for tail in tails:
        log.clear()
        e.wb(PSP * 16, bytes(0x100))
        b = tail.encode('latin-1')
        e.wb(PSP * 16 + 0x80, bytes([len(b)]) + b + b'\r')
        e.set_dsw(0x4422, PSP)
        try:
            e.call((0, 6), limit=5_000_000)
        except RuntimeError:
            pass
        cases.append({'tail': tail, 'log': list(log)})
    with open(out, 'w') as f:
        json.dump({'source': 'START.EXE v1.3 0x0006 under unicorn (tools/scripts/por_main_oracle.py)',
                   'cases': cases}, f, indent=0)
    for c in cases:
        print(repr(c['tail']), [n for n in c['log'] if ':' not in n])
    return 0


if __name__ == '__main__':
    sys.exit(main())
