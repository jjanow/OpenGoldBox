#!/usr/bin/env python3
"""Write a Secret of the Silver Blades v1.3 test save that starts in any script (DOSBox-X trace rig).

    python3 -I sotsb_test_save.py SAVEDIR BASE LETTER --script N --disk D [--pos X,Y,F] [--map M] [--cell A=V ...]

Private test-rig helper. SAVEDIR is the test copy's SAVE folder; BASE the slot letter of a save there (e.g. B, a
save made in the game); LETTER the new slot. Layout (docs/re/survey-sotsb.md §6): byte 0 the disk (DS:7420), then
the word areas $4B00 (1,024 words), $7C00 (1,024), $7A00 (512), the position at 5121 (x, y, facing, wall ahead,
event byte), the mode bytes, the wall-set slots (two words each), the party count at 5140 and 8 x 41-byte member file names.

SotSB saves no script bytes: the area loop reloads script $4BF2 from ECL<disk> and runs its init and vector 4. The
tool sets $4BF2 = N, the disk byte and $7F12 = D, $4BC5 = M (the map; default N), the position (wall and event
bytes 0: the program reads them from the map), and any VM word cells. The members' files CHRDAT<BASE>n.SAV / .SFX
are copied to CHRDAT<LETTER>n and the names in the save changed to match.
"""
import argparse
import pathlib
import shutil

AREAS = ((0x4B00, 1, 1024), (0x7C00, 2049, 1024), (0x7A00, 4097, 512))


def cell_offset(addr):
    for base, off, words in AREAS:
        if base <= addr < base + words:
            return off + 2 * (addr - base)
    raise SystemExit(f'${addr:04X} is in no saved word area')


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('savedir')
    ap.add_argument('base')
    ap.add_argument('letter')
    ap.add_argument('--script', type=int, required=True)
    ap.add_argument('--disk', type=int, required=True)
    ap.add_argument('--pos')
    ap.add_argument('--map', type=int)
    ap.add_argument('--cell', action='append', default=[])
    ap.add_argument('--no-walls', action='store_true',
                    help='empty the three wall-set slots (5128: 0xFFFF words): the base save\'s sets are on its disk')
    a = ap.parse_args()
    sd = pathlib.Path(a.savedir)
    base, new = a.base.upper(), a.letter.upper()
    d = bytearray((sd / f'SAVGAM{base}.DAT').read_bytes())
    if len(d) != 5469:
        raise SystemExit('not a 5,469-byte SotSB save')

    def put(addr, v):
        o = cell_offset(addr)
        d[o:o + 2] = (v & 0xFFFF).to_bytes(2, 'little')

    d[0] = a.disk
    put(0x4BF2, a.script)
    put(0x7F12, a.disk)
    put(0x4BC5, a.map if a.map is not None else a.script)
    if a.pos:
        x, y, f = (int(v, 0) for v in a.pos.split(','))
        d[5121:5126] = bytes((x, y, f, 0, 0))
    if a.no_walls:
        d[5128:5140] = b'\xff' * 12
    for c in a.cell:
        k, v = c.split('=')
        put(int(k, 16), int(v, 0))
    for k in range(d[5140]):
        o = 5141 + 41 * k
        name = d[o + 1:o + 1 + d[o]].decode('ascii')
        if not name.startswith(f'CHRDAT{base}'):
            raise SystemExit(f'member file {name} is not CHRDAT{base}n')
        nn = f'CHRDAT{new}' + name[7:]
        d[o + 1:o + 1 + len(nn)] = nn.encode('ascii')
        for ext in ('SAV', 'SFX'):
            src = sd / f'{name}.{ext}'
            if src.exists():
                shutil.copyfile(src, sd / f'{nn}.{ext}')
    (sd / f'SAVGAM{new}.DAT').write_bytes(d)
    print(f'SAVGAM{new}.DAT: script {a.script}, disk {a.disk}, map {a.map if a.map is not None else a.script}')


if __name__ == '__main__':
    main()
