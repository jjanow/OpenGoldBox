#!/usr/bin/env python3
"""Write a Death Knights of Krynn test save: a copy of a save's files with some cells and the position changed.

    python3 -I dkk_test_save.py SRCDIR SLOT OUTDIR [CELL=VALUE...] [pos=X,Y,FACING] [event=B] [mode=PREV,CUR] [disk=N]
                              [wallset=N]

SRCDIR holds SAVGAM<SLOT>.PTY, CHRDAT<SLOT>n.* and VAULT<SLOT>.DAT (the game folder for the shipped slot A). CELL is a VM
address in hex ($4B00-$4EFF, $7C00-$7FFF, $7A00-$7BFF), VALUE one byte (decimal or 0x..). Facing is 0, 2, 4, 6 (N E S W);
mode 3 is the overland, 4 the 3D map, 2 camp. $4BF2 is the script the load starts (0 = a new game), $4BC5 its map,
event the square's event byte, wallset the set in wall slot 0. File layout:
docs/re/survey-dkk.md section 6. For the trace rig only (dkk_trace_boot.sh, its SAVEDIR argument).
"""
import pathlib
import shutil
import sys

AREAS = ((0x4B00, 0x400, 0x001), (0x7C00, 0x400, 0x401), (0x7A00, 0x200, 0x801))


def main():
    src, slot, out = pathlib.Path(sys.argv[1]), sys.argv[2].upper(), pathlib.Path(sys.argv[3])
    out.mkdir(parents=True, exist_ok=True)
    for f in sorted(src.iterdir()):
        n = f.name.upper()
        if n.startswith((f'SAVGAM{slot}.', f'CHRDAT{slot}', f'VAULT{slot}.')):
            shutil.copyfile(f, out / n)
    p = out / f'SAVGAM{slot}.PTY'
    d = bytearray(p.read_bytes())
    for a in sys.argv[4:]:
        k, v = a.split('=')
        v = [int(x, 0) for x in v.split(',')]
        if k == 'pos':
            d[0xA01:0xA04] = bytes(v)
        elif k == 'event':
            d[0xA05] = v[0]
        elif k == 'wallset':
            d[0xA08:0xA0C] = bytes((v[0], 0, 0, 0))
        elif k == 'mode':
            d[0xA06:0xA08] = bytes(v)
        elif k == 'disk':
            d[0] = v[0]
        else:
            c = int(k.lstrip('$'), 16)
            at = next(o + c - b for b, n, o in AREAS if b <= c < b + n)
            d[at] = v[0]
    p.write_bytes(d)
    print(f'{p}: script {d[1 + 0xF2]}, position {d[0xA01]},{d[0xA02]} facing {d[0xA03]}, mode {d[0xA07]}')


if __name__ == '__main__':
    main()
