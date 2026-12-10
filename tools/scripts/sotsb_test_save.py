#!/usr/bin/env python3
"""Write a Secret of the Silver Blades v1.3 test save that starts in any script (DOSBox-X trace rig).

    python3 -I sotsb_test_save.py SAVEDIR BASE LETTER --script N --disk D [--pos X,Y,F] [--map M] [--cell A=V ...]
        [--item N=scroll:TYPE:S1,S2,S3[:HIDDEN] ...] [--item N=bundle:TYPE:S1,S2,S3/S1,S2,S3[/...] ...]
        [--set N=OFFSET:VALUE ...]

Private test-rig helper. SAVEDIR is the test copy's SAVE folder; BASE the slot letter of a save there (e.g. B, a
save made in the game); LETTER the new slot. Layout (docs/re/survey-sotsb.md §6): byte 0 the disk (DS:7420), then
the word areas $4B00 (1,024 words), $7C00 (1,024), $7A00 (512), the position at 5121 (x, y, facing, wall ahead,
event byte), the mode bytes, the wall-set slots (two words each), the party count at 5140 and 8 x 41-byte member file names.

SotSB saves no script bytes: the area loop reloads script $4BF2 from ECL<disk> and runs its init and vector 4. The
tool sets $4BF2 = N, the disk byte and $7F12 = D, $4BC5 = M (the map; default N), the position (wall and event
bytes 0: the program reads them from the map), and any VM word cells. The members' files CHRDAT<BASE>n.SAV / .SFX
are copied to CHRDAT<LETTER>n and the names in the save changed to match.

--item N=… appends an item to member N's (1-based, party order) CHRDAT<LETTER>N.STF, the 67-byte records of
docs/re/sotsb-save.md §2 (a base .STF is copied first when there is one). `scroll:TYPE:S1,S2,S3[:HIDDEN]`: a scroll
as the game's treasures hold them (TYPE 0x27 mage or 0x28 cleric; name "Mage Scroll" / "Cler Scroll", +0x2F = 99 +
the number of spells, +0x30 / +0x31 = 0x27 and 0x28 / 0x26, weight 10, value 3000, +0x35 = HIDDEN, default 0, i.e.
identified; 4 is the treasures' unidentified mark), the spell ids in +0x3C..+0x3E. `bundle:TYPE:A/B/…`: a bundle as
the items menu's join builds it (tpov_0100:2230): a copy of the first piece with type 0x49, +0x39 = +0x30 = the
pieces, name parts 0x27 / 1 / 0x4D, +0x34 / +0x35 / +0x3C..+0x3E = 0, value the pieces' sum, weight the pieces' sum
(`[?]` the join's weight rule not read), followed by its pieces (scrolls as above, +0x3F zero: the loader chains them).
--set N=OFFSET:VALUE writes one byte of member N's 439-byte record CHRDAT<LETTER>N.SAV (e.g. 2=0x115:9, a ranger
level 9; the load recalculates the derived fields).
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


ITEM = 0x43


def scroll(typ, spells, hidden=0):
    b = bytearray(ITEM)
    name = b'Mage Scroll' if typ == 0x27 else b'Cler Scroll'
    b[0] = len(name)
    b[1:1 + len(name)] = name
    b[0x2E] = typ
    b[0x2F] = 99 + sum(1 for s in spells if s)
    b[0x30], b[0x31] = 0x27, 0x28 if typ == 0x27 else 0x26
    b[0x32] = 2
    b[0x35] = hidden
    b[0x37:0x39] = (10).to_bytes(2, 'little')
    b[0x3A:0x3C] = (3000).to_bytes(2, 'little')
    b[0x3C:0x3C + len(spells)] = bytes(spells)
    return b


def item_records(what):
    kind, typ, rest = what.split(':', 2)
    typ = int(typ, 0)
    if kind == 'scroll':
        sp, _, hid = rest.partition(':')
        return scroll(typ, [int(v, 0) for v in sp.split(',')], int(hid or '0', 0))
    if kind == 'bundle':
        pieces = [scroll(typ, [int(v, 0) for v in p.split(',')]) for p in rest.split('/')]
        b = bytearray(pieces[0])
        b[0x2E] = 0x49
        b[0x39] = b[0x30] = len(pieces)
        b[0x2F], b[0x31] = 0x27, 0x4D
        b[0x34] = b[0x35] = 0
        b[0x3C:0x3F] = bytes(3)
        b[0x37:0x39] = sum(int.from_bytes(p[0x37:0x39], 'little') for p in pieces).to_bytes(2, 'little')
        b[0x3A:0x3C] = sum(int.from_bytes(p[0x3A:0x3C], 'little') for p in pieces).to_bytes(2, 'little')
        return b + b''.join(pieces)
    raise SystemExit(f'--item {what}: scroll or bundle')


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
    ap.add_argument('--item', action='append', default=[], help='N=scroll:TYPE:S1,S2,S3[:HIDDEN] or N=bundle:TYPE:A/B/…')
    ap.add_argument('--set', action='append', default=[], help='N=OFFSET:VALUE, a byte of member N\'s .SAV record')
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
    for spec in a.set:
        n, _, what = spec.partition('=')
        k = int(n)
        if not 1 <= k <= d[5140]:
            raise SystemExit(f'--set {spec}: no member {k}')
        o = 5141 + 41 * (k - 1)
        sav = sd / (d[o + 1:o + 1 + d[o]].decode('ascii') + '.SAV')
        off, val = (int(v, 0) for v in what.split(':'))
        r = bytearray(sav.read_bytes())
        r[off] = val
        sav.write_bytes(r)
    stf = {}
    for spec in a.item:
        n, _, what = spec.partition('=')
        k = int(n)
        if not 1 <= k <= d[5140]:
            raise SystemExit(f'--item {spec}: no member {k}')
        o = 5141 + 41 * (k - 1)
        stem = d[o + 1:o + 1 + d[o]].decode('ascii')
        if stem not in stf:
            src = sd / f'CHRDAT{base}{stem[7:]}.STF'  # the base save's items, not an older test save's
            stf[stem] = bytearray(src.read_bytes()) if src.exists() else bytearray()
        stf[stem] += item_records(what)
    for stem, b in stf.items():
        (sd / f'{stem}.STF').write_bytes(b)
        print(f'{stem}.STF: {len(b) // ITEM} records')
    (sd / f'SAVGAM{new}.DAT').write_bytes(d)
    print(f'SAVGAM{new}.DAT: script {a.script}, disk {a.disk}, map {a.map if a.map is not None else a.script}')


if __name__ == '__main__':
    main()
