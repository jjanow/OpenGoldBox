#!/usr/bin/env python3
"""Test saves for FS-UAE screen checks (Pool of Radiance Amiga v1.0), written into a copy of disk A.

    python3 -I por_amiga_test_saves.py DISK_A_COPY.adf LETTER=SPEC [LETTER=SPEC ...] [options]

Each save is disk A's own save/savgamA.dat (read from the ADF) with changes, written back as save/savgam<L>.dat
(L = B..J) with its letter added to the 10-byte letter file save/save. Never run this on a master image: the ADF is
changed in place (xdftool, run from its pipx venv as installed).

Layout (save-format.md "Amiga"): the $4900 area at 0, the $6B00 area at 2048, the $9700 area at 4096, one big-endian
word per address; the ECL area (7680) at 5120; x, y, facing at 12800; the location type at 12810. Disk A's save A is
in block 0 at 0,4 facing W: one step forward (keypad 8) runs vector 0.

SPEC is one of:
    code:NAME        vectors 1-4 -> EXIT, vector 0 -> the test code NAME at $9920 (por_test_saves.py's codes:
                     B, C, E, F, G, H by letter, e.g. code:E, code:fight (save D's
                     fight with the disk's own party), or a NAMED one, e.g. code:money-temple)
    dos:FILE         take the ECL area and the $4900 cells 49C3, 49C4, 49C5, 49E6, 4A00-4A1F, 4AA2, 4AB3, the
                     position and the location type from a DOS save (e.g. one written by goldbox-tools save-overland)

Options (each applies to the save named by its letter):
    --cell L:ADDR=VAL    a $4900 / $6B00 / $9700 area word (hex address, decimal value)
    --pos L:X,Y,F        the position bytes
    --loc L:TYPE         the location type byte
    --scroll L:N=SPELLS  member N (1-6) carries one more item: a magic-user scroll with the spell ids SPELLS
                         (por_test_saves.py's --scroll: 1-3 ids, a trailing * flags one for scribing), as the 65-byte
                         Amiga record (docs/re/item-format.md "Amiga item record"); the member's .sav/.itm/.spc are
                         copied to save/CHRDAT<L><N>.* with the scroll appended and the item count (+0xC9) raised,
                         and save L's stem N points there, so save A is untouched
    --item L:N=FIELDS    member N carries one more item, any record (por_test_saves.py's --item: TYPE,W2F,W30,W31,
                         PLUS,WEIGHT,VALUE[,P0,P1,P2]), as the 65-byte Amiga record; files as --scroll
    --effect L:N=IDS     member N carries more effects (por_test_saves.py's --effect: ids, IDxK for K of them), as
                         permanent 10-byte Amiga records appended to its .spc (made when it has none); files as
                         --scroll, the item count unchanged

No game data is stored in this file; the codes are por_test_saves.py's own test scripts.
"""
import os
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import por_test_saves as T  # noqa: E402

XDFTOOL = os.environ.get('XDFTOOL', 'xdftool')
SCRIPT, POS, LOC, STEMS = 5120, 12800, 12810, 12813
AREAS = ((0x4900, 0, 1024), (0x6B00, 2048, 1024), (0x9700, 4096, 512))
DOS_SCRIPT, DOS_POS, DOS_LOC, DOS_4900 = 5121, 12801, 12806, 1

CODES = {
    'B': bytes([T.DAMAGE]) + T.imm(0xE0, 1, 1, 200, 0),
    'C': bytes([T.DAMAGE]) + T.imm(0xE0, 1, 1, 0, 0) + bytes([T.PROGRAM]) + T.imm(0),
    'E': bytes([T.CLRMON, T.ADDNPC]) + T.imm(73, 100) + bytes([T.TREASURE]) + T.imm(100, 0, 0, 0, 0, 0, 0, 255)
    + bytes([T.COMBAT]),
    'F': bytes([T.PICTURE]) + T.imm(2) + bytes([T.CLRMON, T.TREASURE]) + T.imm(0, 0, 0, 0, 0, 0, 0, 255)
    + bytes([T.SAVE]) + T.imm(1) + b'\x01\x6c\x6e' + bytes([T.COMBAT]),
    'G': bytes([T.CLRMON, T.SAVE]) + T.imm(1) + b'\x01\xe2\x6d' + bytes([T.COMBAT]),
    'H': bytes([T.PROGRAM]) + T.imm(8),
    'fight': bytes([T.CLRMON, T.LOADMON]) + T.imm(2, 8, 2) + bytes([T.COMBAT]),  # save D's goblin guards, full party
}
CODES.update(T.NAMED)


def cell(d, addr, value):
    for base, off, n in AREAS:
        if base <= addr < base + n:
            struct.pack_into('>H', d, off + 2 * (addr - base), value & 0xFFFF)
            return
    raise ValueError('no area holds $%04X' % addr)


def xdf(adf, *args):
    subprocess.run([XDFTOOL, str(adf), *args], check=True, stdout=subprocess.DEVNULL)


def member_scroll(adf, tmp, d, letter, n, spells, record=None, effects=None):
    o = STEMS + 41 * (n - 1)
    stem = bytes(d[o:o + 41]).split(b'\0')[0].decode()
    new = 'CHRDAT%s%d' % (letter, n)
    for ext in ('sav', 'itm', 'spc'):
        f = tmp / (new + '.' + ext)
        try:
            xdf(adf, 'read', 'save/%s.%s' % (stem, ext), str(f))
        except subprocess.CalledProcessError:
            if ext == 'sav':
                raise
            if ext == 'spc' and not effects:
                continue
            f.write_bytes(b'')
        if effects:
            if ext == 'spc':
                f.write_bytes(f.read_bytes() + effects)
        elif ext == 'sav':
            rec = bytearray(f.read_bytes())
            rec[0xC9] += 1  # item count
            f.write_bytes(rec)
        elif ext == 'itm':
            f.write_bytes(f.read_bytes() + (record or T.scroll_record(spells, amiga=True)))
        try:
            xdf(adf, 'delete', 'save/%s.%s' % (new, ext))
        except subprocess.CalledProcessError:
            pass
        xdf(adf, 'write', str(f), 'save/%s.%s' % (new, ext))
    d[o:o + 41] = new.encode() + bytes(41 - len(new))
    print('save', letter, 'member', n, stem, '->', new, 'effects' if effects else 'item' if record else 'scroll', spells)


def main(argv):
    if len(argv) < 3:
        print(__doc__, file=sys.stderr)
        return 2
    adf = Path(argv[1])
    specs, cells, pos, loc, scrolls = {}, [], {}, {}, []
    a = argv[2:]
    while a:
        x = a.pop(0)
        if x in ('--cell', '--pos', '--loc', '--scroll', '--item', '--effect'):
            letter, val = a.pop(0).split(':', 1)
            if x in ('--scroll', '--item', '--effect'):
                n, spells = val.split('=', 1)
                if not 1 <= int(n) <= 6:
                    sys.exit(x + ' L:N=...: member 1-6')
                scrolls.append((letter, int(n), spells, T.item_record(spells, amiga=True) if x == '--item' else None,
                                T.effect_records(spells, amiga=True) if x == '--effect' else None))
            elif x == '--cell':
                addr, v = val.split('=')
                cells.append((letter, int(addr, 16), int(v)))
            elif x == '--pos':
                pos[letter] = [int(n) for n in val.split(',')]
            else:
                loc[letter] = int(val)
        else:
            letter, spec = x.split('=', 1)
            if len(letter) != 1 or letter not in 'BCDEFGHIJ':
                sys.exit('letter must be B..J: ' + x)
            specs[letter] = spec
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        xdf(adf, 'read', 'save/savgamA.dat', str(tmp / 'base.dat'))
        xdf(adf, 'read', 'save/save', str(tmp / 'letters'))
        base = (tmp / 'base.dat').read_bytes()
        assert len(base) == 13141, len(base)
        letters = bytearray((tmp / 'letters').read_bytes())
        for letter, spec in specs.items():
            d = bytearray(base)
            kind, name = spec.split(':', 1)
            if kind == 'code':
                code = CODES[name]
                vectors = b''.join(b'\x01\x01' + struct.pack('<H', 0x9920 if k == 0 else 0x991F) for k in range(5))
                area = vectors + bytes(0x1F - 0x14) + b'\x00' + code + b'\x00'
                d[SCRIPT:SCRIPT + 7680] = area + bytes(7680 - len(area))
            elif kind == 'dos':
                s = Path(name).read_bytes()
                d[SCRIPT:SCRIPT + 7680] = s[DOS_SCRIPT:DOS_SCRIPT + 7680]
                for c in [0x49C3, 0x49C4, 0x49C5, 0x49E6, 0x4AA2, 0x4AB3, *range(0x4A00, 0x4A20)]:
                    cell(d, c, struct.unpack_from('<H', s, DOS_4900 + 2 * (c - 0x4900))[0])
                d[POS:POS + 3] = s[DOS_POS:DOS_POS + 3]
                d[LOC] = s[DOS_LOC]
            else:
                sys.exit('unknown spec ' + spec)
            for lt, addr, v in cells:
                if lt == letter:
                    cell(d, addr, v)
            if letter in pos:
                d[POS:POS + 3] = bytes(pos[letter])
            if letter in loc:
                d[LOC] = loc[letter]
            for lt, n, spells, record, effects in scrolls:
                if lt == letter:
                    member_scroll(adf, tmp, d, letter, n, spells, record, effects)
            out = tmp / ('savgam%s.dat' % letter)
            out.write_bytes(d)
            try:
                xdf(adf, 'delete', 'save/savgam%s.dat' % letter)
            except subprocess.CalledProcessError:
                pass
            xdf(adf, 'write', str(out), 'save/savgam%s.dat' % letter)
            i = ord(letter) - ord('A')
            letters[i] = ord(letter)
            print('save', letter, spec)
        (tmp / 'letters').write_bytes(letters)
        xdf(adf, 'delete', 'save/save')
        xdf(adf, 'write', str(tmp / 'letters'), 'save/save')
    print('letters:', bytes(letters))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
