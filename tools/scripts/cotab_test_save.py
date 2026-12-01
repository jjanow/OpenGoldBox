#!/usr/bin/env python3
"""Write a Curse of the Azure Bonds v1.3 test save that starts in a chosen script (DOSBox-X trace runs).

    python3 -I cotab_test_save.py GAMEDIR SAVEDIR LETTER --script N --pos X,Y,F
                                  [--cell ADDR=VALUE ...] [--code ADDR=HEX ...] [--vector K=ADDR ...]

Reads SAVEDIR/SAVGAMA.DAT (the shipped new-game save) and writes SAVEDIR/SAVGAM<LETTER>.DAT (13,149 bytes,
docs/re/cotab-ecl.md section 7) with:
- the script area = ECL block N of GAMEDIR (its disk found by id; the 2-byte prefix dropped, the rest zero),
- $4BF2 = N, the disk byte (offset 0) and the disk cell $7F12 = its disk, so Load uses these script bytes
  (the area loop reloads only when $4BF2 = 0, OVR 0x40A2) and runs the script's init and vector 4,
- the position (x, y, facing 0/2/4/6) at offset 12801; the wall ahead and event byte from GEO<disk> block $4BC5
  when --map M is given, else 0,
- VM cells of the word areas ($4B00-$4EFF, $7C00-$7FFF, $7A00-$7BFF) and script bytes ($8000-$9DFF) as given.
The members stay CHRDATA1-6 (the save names its member files), so the slot loads the shipped party.
No game data in this file: everything is read from the player's files.
"""
import argparse
import pathlib
import struct
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from dax import DaxFile  # noqa: E402

SIZE = 13149
AREAS = [(0x4B00, 0x4EFF, 1), (0x7C00, 0x7FFF, 2049), (0x7A00, 0x7BFF, 4097)]
SCRIPT = 5121


def num(s):
    return int(s, 0)


def find_block(game, script):
    for disk in range(1, 7):
        p = next((q for q in game.iterdir() if q.name.upper() == f'ECL{disk}.DAX'), None)
        if p is None:
            continue
        blocks = dict(DaxFile(str(p)).blocks())
        if script in blocks:
            return disk, blocks[script]
    sys.exit(f'script {script} not in ECL1-6.DAX')


def set_cell(d, addr, value):
    for lo, hi, off in AREAS:
        if lo <= addr <= hi:
            struct.pack_into('<H', d, off + 2 * (addr - lo), value & 0xFFFF)
            return
    if 0x8000 <= addr <= 0x9DFF:
        d[SCRIPT + addr - 0x8000] = value & 0xFF
        return
    sys.exit(f'${addr:04X} is not a saved cell')


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('game')
    ap.add_argument('savedir')
    ap.add_argument('letter')
    ap.add_argument('--script', type=int, required=True)
    ap.add_argument('--pos', required=True)
    ap.add_argument('--map', type=int)
    ap.add_argument('--cell', action='append', default=[])
    ap.add_argument('--code', action='append', default=[])
    ap.add_argument('--vector', action='append', default=[])
    a = ap.parse_args()
    game, sd = pathlib.Path(a.game), pathlib.Path(a.savedir)
    d = bytearray((sd / 'SAVGAMA.DAT').read_bytes())
    if len(d) != SIZE:
        sys.exit('SAVGAMA.DAT is not a 13,149-byte Curse v1.3 save')
    disk, block = find_block(game, a.script)
    body = block[2:]
    d[SCRIPT:SCRIPT + 7680] = (body + bytes(7680))[:7680]
    d[0] = disk
    set_cell(d, 0x4BF2, a.script)
    set_cell(d, 0x7F12, disk)
    x, y, f = (num(v) for v in a.pos.split(','))
    wall = event = 0
    if a.map is not None:
        geo = next(q for q in game.iterdir() if q.name.upper() == f'GEO{disk}.DAX')
        g = dict(DaxFile(str(geo)).blocks())[a.map][2:]
        i = y * 16 + x
        wall = {0: g[i] >> 4, 2: g[i] & 15, 4: g[256 + i] >> 4, 6: g[256 + i] & 15}[f]
        event = g[512 + i]
        set_cell(d, 0x4BC5, a.map)
    d[12801:12806] = bytes([x, y, f, wall, event])
    for c in a.cell:
        k, v = c.split('=')
        set_cell(d, num(k), num(v))
    for c in a.code:
        k, v = c.split('=')
        for j, b in enumerate(bytes.fromhex(v)):
            set_cell(d, num(k) + j, b)
    for c in a.vector:
        k, v = c.split('=')
        k = num(k)
        d[SCRIPT + 4 * k + 2:SCRIPT + 4 * k + 4] = struct.pack('<H', num(v))
    out = sd / f'SAVGAM{a.letter.upper()}.DAT'
    out.write_bytes(d)
    print(f'{out}: script {a.script} on disk {disk}, at {x},{y} facing {f}, wall {wall}, event {event:02X}')


if __name__ == '__main__':
    main()
