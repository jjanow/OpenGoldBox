#!/usr/bin/env python3
"""The start-up configuration (START 0x4354) run by the program itself with POOL.CFG served (por_emu.py, unicorn),
for GoldBox.Core's ConfigProgramTests (docs/re/start-menu.md §1, sound.md).

Usage: python3 -I por_config_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

The routine opens the overlay file (retried while IOResult is not 0), reads POOL.CFG: the video letter (E: EGA,
DS:4A1E = 1, mode 0x0D and the EGA palette; T: Tandy, 2, mode 9; anything else: CGA, 0, mode 4), checks memory, reads
the sound letter (T -> DS:5372 = 0, P -> 1, anything else 2) and starts the sound unit (START 0x8C5B), two strings
(DS:547C, DS:537A) and the installer letter (DS:49D1 = 1 for F). The Turbo Pascal file calls are trapped and served
from a made-up POOL.CFG (lines per case), as are the overlay init, the video-mode set START 0x470F (logged), the
palette calls, the memory queries (enough memory) and the sound init (logged). Out: per case the lines, the log and
the bytes set.

Ledger entry. Root: START 0x4354 (S:4354). Trapped: S:8232, S:AA32 (OvrInit), S:C362 / S:C390 / S:C411 (the overlay
file), S:B422 (IOResult 0), S:B477 / S:B4E7 / S:B818 / S:B79C / S:B861 / S:B541 (POOL.CFG: assign, reset, read char,
read line, read string, close; served), S:A32B, S:470F (video mode, logged), S:7101 / S:7130 (palette, logged),
S:B21C / S:AC12 / S:ABC3 (memory), S:8C5B (sound init, logged), S:B899 / S:B7CA / S:89E9 / S:B069 / S:473F / S:B92F
(the error paths, logged; a case reaching one ends there).
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_AX, UC_X86_REG_DX  # noqa: E402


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
    st = {}

    def lin(seg, off):
        return seg * 16 + off

    def t(name, n, ax=None, dx=None, fn=None):
        def f(em):
            if fn:
                fn(em)
            if name:
                st['log'].append([name] + [em.arg(k) & 0xFFFF for k in range(0, n, 2)])
            if dx is not None:
                em.uc.reg_write(UC_X86_REG_DX, dx)
            em.pop_ret(n, ax)
        return f

    def read_char(em):
        line = st['lines'][st['line']] if st['line'] < len(st['lines']) else ''
        c = line[st['col']] if st['col'] < len(line) else '\r'
        st['col'] += 1
        em.uc.reg_write(UC_X86_REG_AX, ord(c))
        em.pop_ret(0)

    def read_line(em):
        st['line'] += 1
        st['col'] = 0
        em.pop_ret(4)

    def read_string(em):
        line = st['lines'][st['line']] if st['line'] < len(st['lines']) else ''
        s = line[st['col']:][:em.arg(0)].encode('latin-1')
        st['col'] = len(line)
        em.wb(lin(em.arg(4), em.arg(2)), bytes([len(s)]) + s)
        em.pop_ret(6)

    def stop(name):
        def f(em):
            st['log'].append([name])
            em.uc.emu_stop()
        return f
    traps = {(0x802, 0x212): t(None, 0), (0xAA2, 0x12): t(None, 4), (0xAF8, 0x13E2): t(None, 8),
             (0xAF8, 0x1410): t(None, 6), (0xAF8, 0x4A2): t(None, 0, ax=0), (0xAF8, 0x1491): t(None, 4),
             (0xAF8, 0x4F7): t(None, 8), (0xAF8, 0x567): t(None, 4), (0xAF8, 0x5C1): t('close', 4),
             (0xA32, 0xB): t(None, 0), (0x464, 0xCF): t('video', 2), (0x709, 0x71): t('palette1', 2),
             (0x709, 0xA0): t('palette2', 2), (0xAF8, 0x29C): t(None, 0, ax=0xFFFF, dx=0x7FFF),
             (0xAA2, 0x1F2): t(None, 0, ax=0), (0xAA2, 0x1A3): t(None, 4), (0x8AE, 0x17B): t('sound', 0),
             (0xAF8, 0x898): read_char, (0xAF8, 0x81C): read_line, (0xAF8, 0x8E1): read_string}
    for (sg, of), fn in traps.items():
        e.trap_start(sg, of, fn)
    for sg, of in ((0xAF8, 0x919), (0xAF8, 0x84A), (0x899, 0x59), (0xAF8, 0xE9), (0x464, 0xFF), (0xAF8, 0x9AF)):
        e.trap_start(sg, of, stop('error %04X:%04X' % (sg, of)))
    cases = []
    for video in ['E', 'T', 'C', 'e', 'X', '']:
        for sound in ['T', 'P', 'N', 't', 'p', '']:
            for last in ['F', 'N', 'f', '']:
                lines = [video, sound, 'C:\\POOL', 'POOLSAVE', last]
                st.update(lines=lines, line=0, col=0, log=[])
                e.set_dsb(0x43DC, 0)
                for a in (0x4A1E, 0x5372, 0x49D1):
                    e.set_dsb(a, 0xA5)
                try:
                    e.call((0x42B, 0xA4))
                except RuntimeError:
                    pass
                pstr = lambda a: e.rb(e.ds(a + 1), e.dsb(a)).decode('latin-1')  # noqa: E731
                cases.append({'lines': lines, 'log': st['log'], 'display': e.dsb(0x4A1E), 'sound': e.dsb(0x5372),
                              'installer': e.dsb(0x49D1), 'path': pstr(0x547C), 'saves': pstr(0x537A)})
    with open(out, 'w') as f:
        json.dump({'source': 'START.EXE v1.3 0x4354 under unicorn (tools/scripts/por_config_oracle.py)',
                   'cases': cases}, f, indent=0)
    print(len(cases), 'cases;', sorted({(c['lines'][0], c['display'], tuple(l[0] for l in c['log'])[:2]) for c in cases}))
    return 0


if __name__ == '__main__':
    sys.exit(main())
