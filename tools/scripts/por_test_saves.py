#!/usr/bin/env python3
"""Test saves for screen checks in DOSBox-X and the Client (Pool of Radiance DOS v1.3).

    python3 -I por_test_saves.py GAMEDIR [SLOT=NAME ...]

Writes SAVGAMB..I.DAT into a scratch game copy (never a master; existing files of those slots are replaced), each
being SAVGAMA.DAT with its script area (save offset 5121 = $9900) replaced: vectors 1-4 point at an EXIT at $991F,
vector 0 (one step forward) at the test code at $9920. Vector 4 does not run LOADPIECES, so both the program and the
Client (since s23) show the saved wall sets. Slots (docs/re/start-menu.md §8,
training.md, combat-format.md, ecl-format.md "DAMAGE"):

    B  DAMAGE 0xE0, 1, 1, 200, 0: the whole party killed by the script (six lines, the wipe window)
    C  DAMAGE 0xE0, 1, 1, 0, 0 (1 point to everyone), then PROGRAM 0 (the training hall)
    D  a 1-HP copy of save A's party (CHRDATD1-6) against eight goblin guards: the party destroyed after a fight
    E  ADDNPC 73 (a gnoll, share 7), TREASURE 100 copper, COMBAT with no monsters: the NPC share window, the summary
    F  PICTURE 2, CLRMON, TREASURE (no items), SAVE 1 -> $6E6C, COMBAT: a shop
    G  CLRMON, SAVE 1 -> $6DE2, COMBAT: a temple
    H  PROGRAM 8: the end game (FINAL5.DAX is copied to FINAL2.DAX when missing)
    I  PRINT, PROGRAM 0, PRINT, a one-word HMENU: the text box and cursor after the hall

SLOT=NAME writes the named save into slot B..I instead (the program loads A..J; A and J are the release's own):

    loot-shop    CLRMON, TREASURE 100 copper, COMBAT (a loot), then TREASURE (no items), SAVE 1 -> $6E6C, COMBAT: a shop
    loot-temple  the same loot, then SAVE 1 -> $6DE2, COMBAT: a temple
    inputstr     PRINT a question, INPUTSTR into $9F00, PRINT, a one-word HMENU: the text input's screen
    loot-full    CLRMON, TREASURE 100 copper, 2 gems, 1 jewel and one random item, COMBAT (a loot with the Take: menu:
                 money and items), then TREASURE (no items), SAVE 1 -> $6E6C, COMBAT: a shop to Appraise the gems in
    shop-stock   CLRMON, TREASURE (three random items), SAVE 1 -> $6E6C, COMBAT: a shop with stock to Buy
    shop-42, shop-51  the same with the stock of ITEM<disk>.DAX block 42 (disk 2, save A's: the one-spell scroll, a
                 30-letter name) or 51 (disks 3 and 4 only, the Amiga's item.dax: the 32-letter sword): Buy rows of
                 long names (s72)
    long-text    PRINTCLR of a 255-character text, then a one-word HMENU: the text routine's 255 case (START 0x77F8)
    frame-spill  PRINTCLR of a 38-character text (its last glyph on column 38), a one-word HMENU, PRINTCLR of a short
                 text, the HMENU again: the Amiga box clear's pass-2 pixels on the frame (s70)
    hmenu-three  four times: PRINTCLR of a short text, a three-word HMENU (ALPHA BETA GAMMA), then PRINTCLR of the
                 word answered ("BETA PICKED.") and a one-word HMENU: the menu's keys (the lit word's moves, space,
                 the digits; s131)
    money-temple CLRMON, TREASURE 20 copper, silver, electrum and gold and 250 platinum, COMBAT (a loot to Take every
                 coin kind from), then SAVE 1 -> $6DE2, COMBAT: a temple (250 platinum pay a 1000-gold cure; s68)
    money-fight  money-temple's loot, then CLRMON, LOADMON 2 x8, COMBAT: save D's goblin guards with every coin kind
                 in hand (the fight's View -> Drop amount question; s69)
    money-shop-fight  the same loot, then a shop (slot F's), then $6E6C := 0 and money-fight's fight: one load for
                 the shop's Sell and the fight's Drop (s69)
    entry-page   one step on runs NEWECL 98, a script this tool adds to the copy's ECL2.DAX (save A's disk): its
                 vector 4 runs LOADFILES 9 and LOADPIECES 1 / 9 / 23 (script 9's own map and wall sets), PRINTCLR and
                 a one-word HMENU: an entry page waiting before the switch's view redraw (0x3FF5), the old script's
                 view still in the window (s124); its other vectors are an EXIT
    overland-page  one step on runs NEWECL 26 against a block 26 of our own that this tool adds to the copy's
                 ECL2.DAX (save A's disk has none): vector 4 stores $49E6 = 0, vector 0 is PRINTCLR and a one-word
                 HMENU. The switch 0x3EFA goes from view mode 1 to 3 and draws no view (0x3FD2-0x3FF5): the old
                 script's 3D view stays under the page until the overland command routine draws its screen (s125)
    overland-text  the same switch to block 26 (vector 4 stores $49E6 = 0); its vector 0 PRINTCLRs a short text (no
                 menu) on the first overland move only ($9F10 counts the runs; the switch's own run prints nothing): a
                 script's text at the overland's command read, for the arrows' clear (DS:84E4, DS:49FA 2-4; s130).
                 Not together with overland-page (one block 26)
    load-text    vector 4 (run by the load, not vector 0) is a PRINTCLR of a short text and no menu (s127: the
                 program's window is empty at the command line after the load)
    step-text    the first step on prints a short text (PRINTCLR, no menu) and sets $9F10; later steps print
                 nothing: the text stands in the text window at the command line until the command read clears it
                 (0x17054 / DS:84E4; s127)
    step-call    one step on runs CALL $C01E (one square forward), PRINTCLR of a short text and a one-word HMENU: what the
                 window and the position line show between a script's step and the next redraw (s130)
    camp-wipe    vector 2 (pre-camp, not vector 0) is slot B's DAMAGE: Encamp destroys the party, then the camp menu
                 opens all the same (0x3B19 / 0x196A0 do not test DS:49FF; s60)
    camp-program one step on prints a short text (PRINTCLR) and runs PROGRAM 9 (the camp from a script, as New Phlan's
                 inn at ECL3 block 0 $A1AD; 0x3B56 then EXIT): the camp's way out and the position line it redraws
                 (0x197F2 / 0x197F5; s134)
    sprite-D-S   a two-frame sprite (s66): the save moved to disk D's 3D map (D 6: map 28 at 2,2 E, wall sets 1 / 2 / 9;
                 D 8: map 16 at 3,4 E, wall sets 9 / 20 / 23), one step on runs SETUPMON S, 2, P (P = PIC 12 on
                 disk 6, 27 on disk 8), a one-word HMENU, APPROACH, HMENU, APPROACH, HMENU: SPRIT<D> block S at
                 distance 2, 1, then the close-up. S is 10, 67, 74 or 119 on disk 6, 113 or 116 on disk 8;
                 sprite-6-4 is a three-frame control (its far frame at distance 2)

Options (after the slots; each names a slot written above and member N, 1-6, of save A's party):

    --scroll SLOT:N=SPELLS   member N carries one more item: a magic-user scroll (type 61, identified) with the spell
                             ids SPELLS (1-3, comma-separated; a trailing * flags that spell for scribing, bit 7),
                             e.g. --scroll F:5=15*. The slot's members get files of their own (CHRDAT<SLOT><n>.*,
                             copies of save A's; not for slot D, whose members are
                             its own) so save A is untouched; the record's name stays empty (composed)
    --item SLOT:N=FIELDS     member N carries one more item, any record: FIELDS is TYPE,W2F,W30,W31,PLUS,WEIGHT,VALUE
                             [,P0,P1,P2] (decimal; words 0x2F, 0x30, 0x31, identified, not readied), e.g. an item
                             record read with gbitem.py; the same file handling as --scroll
    --effect SLOT:N=IDS      member N carries more effects: IDS is a comma-separated list of effect ids (IDxK: K of
                             them), each a permanent 9-byte record (minutes 0, param 255) appended to its .SPC, e.g.
                             --effect F:1=7,31x3 (camp Display's long list, s72); the same file handling as --scroll
    --name SLOT:N=NAME       member N's name (upper case, at most 15 letters), e.g. to match an Amiga party's name

The texts written by I are this tool's own. Nothing from the game is stored in this file.
The folder can stay GOLDBOX_POR_DIR afterwards: the tests that count the release's files read a copy without these.
"""
import shutil
import struct
import sys
from pathlib import Path

SCRIPT = 5121      # save offset of $9900
STEMS = 12809      # 8 x string[40]: the members' file stems
DAMAGE, PROGRAM, CLRMON, LOADMON, COMBAT, TREASURE, ADDNPC, SAVE, PICTURE, PRINT, HMENU = (
    0x2E, 0x38, 0x1C, 0x0B, 0x24, 0x27, 0x36, 0x09, 0x0E, 0x11, 0x2B)
INPUTSTR, PRINTCLR = 0x10, 0x12


def imm(*vals):
    """Type-0 (8-bit immediate) operands."""
    return b''.join(b'\x00' + bytes([v]) for v in vals)


def text(s):
    """A type-0x80 inline text: 6-bit codes, most significant bit first (docs/re/ecl-format.md)."""
    codes = [ord(c) - 64 if ord(c) >= 0x40 else ord(c) for c in s]
    bits = ''.join(format(c, '06b') for c in codes)
    bits += '0' * (-len(bits) % 8)
    b = bytes(int(bits[i:i + 8], 2) for i in range(0, len(bits), 8))
    return b'\x80' + bytes([len(b)]) + b


LOOT = bytes([CLRMON, TREASURE]) + imm(100, 0, 0, 0, 0, 0, 0, 255) + bytes([COMBAT])
NAMED = {
    'loot-shop': LOOT + bytes([TREASURE]) + imm(0, 0, 0, 0, 0, 0, 0, 255) + bytes([SAVE]) + imm(1) + b'\x01\x6c\x6e'
    + bytes([COMBAT]),
    'loot-temple': LOOT + bytes([SAVE]) + imm(1) + b'\x01\xe2\x6d' + bytes([COMBAT]),
    'loot-full': bytes([CLRMON, TREASURE]) + imm(100, 0, 0, 0, 0, 2, 1, 129) + bytes([COMBAT, TREASURE])
    + imm(0, 0, 0, 0, 0, 0, 0, 255) + bytes([SAVE]) + imm(1) + b'\x01\x6c\x6e' + bytes([COMBAT]),
    'shop-stock': bytes([CLRMON, TREASURE]) + imm(0, 0, 0, 0, 0, 0, 0, 131) + bytes([SAVE]) + imm(1) + b'\x01\x6c\x6e'
    + bytes([COMBAT]),
    'shop-42': bytes([CLRMON, TREASURE]) + imm(0, 0, 0, 0, 0, 0, 0, 42) + bytes([SAVE]) + imm(1) + b'\x01\x6c\x6e'
    + bytes([COMBAT]),
    'shop-51': bytes([CLRMON, TREASURE]) + imm(0, 0, 0, 0, 0, 0, 0, 51) + bytes([SAVE]) + imm(1) + b'\x01\x6c\x6e'
    + bytes([COMBAT]),
    'inputstr': bytes([PRINT]) + text('A QUESTION ABOVE THE TEXT INPUT.') + bytes([INPUTSTR]) + imm(40) + b'\x01\x00\x9f'
    + bytes([PRINT]) + text('DONE.') + bytes([HMENU]) + b'\x01\x82\x6e' + imm(1) + text('WAIT'),
    'step-call': bytes([0x2D, 0x01, 0x1E, 0xC0, PRINTCLR]) + text('THE SCRIPT STEPPED.') + bytes([HMENU]) + b'\x01\x82\x6e'
    + imm(1) + text('WAIT'),
    'long-text': bytes([PRINTCLR]) + text(('LONG TEST TEXT FOR THE PRINT ' * 9)[:255]) + bytes([HMENU]) + b'\x01\x82\x6e'
    + imm(1) + text('WAIT'),
    'hmenu-three': (bytes([PRINTCLR]) + text('PICK A WORD.') + bytes([HMENU]) + b'\x01\x82\x6e' + imm(3) + text('ALPHA')
                    + text('BETA') + text('GAMMA') + b''.join(b'\x03\x01\x82\x6e' + imm(i) + b'\x16' + bytes([PRINTCLR])
                                                              + text(w + ' PICKED.') for i, w in enumerate(('ALPHA', 'BETA', 'GAMMA')))
                    + bytes([HMENU]) + b'\x01\x82\x6e' + imm(1) + text('WAIT')) * 4,
    'load-text': bytes([PRINTCLR]) + text('A TEXT THE LOAD PRINTED.'),
    'step-text': b'\x03\x01\x10\x9f' + imm(0) + b'\x16' + bytes([PRINTCLR]) + text('A TEXT THE STEP PRINTED.')
    + bytes([SAVE]) + imm(1) + b'\x01\x10\x9f',
    'camp-wipe': bytes([DAMAGE]) + imm(0xE0, 1, 1, 200, 0),
    'camp-program': bytes([PRINTCLR]) + text('THE SCRIPT CAMPS.') + bytes([PROGRAM]) + imm(9),
    'frame-spill': bytes([PRINTCLR]) + text('THE FIRST TEXT LINE ENDS ON COLUMN 38M') + bytes([HMENU]) + b'\x01\x82\x6e'
    + imm(1) + text('WAIT') + bytes([PRINTCLR]) + text('SECOND TEXT.') + bytes([HMENU]) + b'\x01\x82\x6e' + imm(1)
    + text('WAIT'),
    'money-temple': bytes([CLRMON, TREASURE]) + imm(20, 20, 20, 20, 250, 0, 0, 255) + bytes([COMBAT, SAVE]) + imm(1)
    + b'\x01\xe2\x6d' + bytes([COMBAT]),
    'money-fight': bytes([CLRMON, TREASURE]) + imm(20, 20, 20, 20, 250, 0, 0, 255) + bytes([COMBAT, CLRMON, LOADMON])
    + imm(2, 8, 2) + bytes([COMBAT]),
    'money-shop-fight': bytes([CLRMON, TREASURE]) + imm(20, 20, 20, 20, 250, 0, 0, 255) + bytes([COMBAT, TREASURE])
    + imm(0, 0, 0, 0, 0, 0, 0, 255) + bytes([SAVE]) + imm(1) + b'\x01\x6c\x6e' + bytes([COMBAT, SAVE]) + imm(0)
    + b'\x01\x6c\x6e' + bytes([CLRMON, LOADMON]) + imm(2, 8, 2) + bytes([COMBAT]),
}
ENTRY_BLOCK = 98   # the script 'entry-page' adds to ECL2.DAX
NEWECL, LOADFILES, LOADPIECES = 0x20, 0x21, 0x37
NAMED['entry-page'] = bytes([NEWECL]) + imm(ENTRY_BLOCK)
ENTRY_CODE = (bytes([LOADFILES]) + imm(9, 2, 255) + bytes([LOADPIECES]) + imm(1, 9, 23) + bytes([PRINTCLR])
              + text('ENTRY PAGE OF THE TEST SCRIPT.') + bytes([HMENU]) + b'\x01\x82\x6e' + imm(1) + text('WAIT'))


OVERLAND_BLOCK = 26   # the wilderness script 'overland-page' adds to ECL2.DAX: (vector 4 code, vector 0 code)
NAMED['overland-page'] = bytes([NEWECL]) + imm(OVERLAND_BLOCK)
NAMED['overland-text'] = NAMED['overland-page']
OVERLAND_CODE = {  # name -> (vector 4 code, vector 0 code)
    'overland-page': (bytes([SAVE]) + imm(0) + b'\x01\xe6\x49',
                      bytes([PRINTCLR]) + text('NO REDRAW PAGE OF THE TEST SCRIPT.') + bytes([HMENU]) + b'\x01\x82\x6e'
                      + imm(1) + text('WAIT')),
    # vector 0 runs in the switch ($9F10 0 -> 1), on the first overland move (prints, $9F10 := 2), then never prints
    'overland-text': (bytes([SAVE]) + imm(0) + b'\x01\xe6\x49',
                      b'\x03\x01\x10\x9f' + imm(1) + b'\x16' + bytes([PRINTCLR]) + text('A TEXT THE MOVE PRINTED.')
                      + b'\x03\x01\x10\x9f' + imm(1) + b'\x16' + bytes([SAVE]) + imm(2) + b'\x01\x10\x9f'
                      + b'\x03\x01\x10\x9f' + imm(0) + b'\x16' + bytes([SAVE]) + imm(1) + b'\x01\x10\x9f'),
}


def add_ecl_block(path, block_id, script):
    """Appends (or replaces) a block in a DOS DAX file: 9-byte index entries (id, offset from the data's start, raw
    size, packed size), the data packed as literal runs of up to 128 bytes (docs/re/dax-format.md)."""
    data = path.read_bytes()
    n = struct.unpack_from('<H', data, 0)[0]
    ents = [struct.unpack_from('<BiHH', data, 2 + k) for k in range(0, n, 9)]
    body = data[2 + n:]
    kept = [(i, body[off:off + comp], raw) for i, off, raw, comp in ents if i != block_id]
    raw = b'\x00\x00' + script   # the 2-byte prefix the loader drops
    packed = b''.join(bytes([len(raw[k:k + 128]) - 1]) + raw[k:k + 128] for k in range(0, len(raw), 128))
    kept.append((block_id, packed, len(raw)))
    index, blob = b'', b''
    for i, comp, rawsize in kept:
        index += struct.pack('<BiHH', i, len(blob), rawsize, len(comp))
        blob += comp
    path.write_bytes(struct.pack('<H', len(index)) + index + blob)


VECTOR = {'camp-wipe': 2, 'load-text': 4}  # the vector that runs the test code (0 unless named here)
SETUPMON, APPROACH = 0x0C, 0x0D
WAIT = bytes([HMENU]) + b'\x01\x82\x6e' + imm(1) + text('WAIT')
# disk -> (map, wall-set ids, x, y, facing, close-up PIC) for the sprite-D-S saves: a corridor with two open squares
# ahead after the step (geo.py ascii), the wall sets the map's own vector loads
PLACES = {6: (28, (1, 2, 9), 2, 2, 2, 12), 8: (16, (9, 20, 23), 3, 4, 2, 27)}
for _d, _blocks in ((6, (4, 10, 67, 74, 119)), (8, (113, 116))):
    for _b in _blocks:
        NAMED['sprite-%d-%d' % (_d, _b)] = (bytes([SETUPMON]) + imm(_b, 2, PLACES[_d][5]) + WAIT + bytes([APPROACH])
                                           + WAIT + bytes([APPROACH]) + WAIT)


def scroll_spells(spec):
    """'15*,9' -> [0x8F, 9, 0]: spell ids, * = flagged for scribing (bit 7)."""
    ids = [int(x.rstrip('*')) | (0x80 if x.endswith('*') else 0) for x in spec.split(',')]
    if not 1 <= len(ids) <= 3 or any(not 1 <= (i & 0x7F) <= 56 for i in ids):
        sys.exit('SPELLS: one to three spell ids 1-56: ' + spec)
    return ids + [0] * (3 - len(ids))


SCROLL = dict(type=61, weight=10, value=300)  # words 209 (the scroll) and 209 + n (its n spells), as ITEM2.DAX's


def scroll_record(spec, amiga=False):
    """A magic-user scroll: the 63-byte DOS record (docs/re/item-format.md), or the 65-byte Amiga one (big-endian
    words at 0x38 / 0x3C, props at 0x3E)."""
    props = scroll_spells(spec)
    n = sum(1 for p in props if p)
    r = bytearray(65 if amiga else 63)
    r[0x2E] = SCROLL['type']
    r[0x2F:0x32] = bytes([0, 209 + n, 209])
    if amiga:
        struct.pack_into('>H', r, 0x38, SCROLL['weight'])
        struct.pack_into('>H', r, 0x3C, SCROLL['value'])
        r[0x3E:0x41] = bytes(props)
    else:
        struct.pack_into('<H', r, 0x37, SCROLL['weight'])
        struct.pack_into('<H', r, 0x3A, SCROLL['value'])
        r[0x3C:0x3F] = bytes(props)
    return bytes(r)


def item_record(spec, amiga=False):
    """Any item: TYPE,W2F,W30,W31,PLUS,WEIGHT,VALUE[,P0,P1,P2] as the 63-byte DOS record or the 65-byte Amiga one."""
    v = [int(x) for x in spec.split(',')]
    if len(v) not in (7, 10):
        sys.exit('--item: TYPE,W2F,W30,W31,PLUS,WEIGHT,VALUE[,P0,P1,P2]')
    props = bytes(v[7:10]) if len(v) == 10 else bytes(3)
    r = bytearray(65 if amiga else 63)
    r[0x2E] = v[0]
    r[0x2F:0x33] = bytes(v[1:5])
    if amiga:
        struct.pack_into('>H', r, 0x38, v[5])
        struct.pack_into('>H', r, 0x3C, v[6])
        r[0x3E:0x41] = props
    else:
        struct.pack_into('<H', r, 0x37, v[5])
        struct.pack_into('<H', r, 0x3A, v[6])
        r[0x3C:0x3F] = props
    return bytes(r)


def effect_ids(spec):
    """'7,31x3' -> [7, 31, 31, 31]."""
    out = []
    for x in spec.split(','):
        i, _, k = x.partition('x')
        if not 1 <= int(i) <= 127:
            sys.exit('--effect: ids 1-127: ' + spec)
        out += [int(i)] * int(k or 1)
    return out


def effect_records(spec, amiga=False):
    """Permanent effects (docs/re/item-format.md "Effect record"): DOS 9 bytes (id, minutes word, param, remove,
    next); the Amiga's 10 (hunk 16 +0x07FE reads 10-byte records, next at +6: id, a pad, the minutes word, param,
    remove, next)."""
    out = b''
    for i in effect_ids(spec):
        r = bytearray(10 if amiga else 9)
        r[0] = i
        r[4 if amiga else 3] = 255
        out += bytes(r)
    return out


def own_members(game, slot):
    """Gives slot SLOT's save its own copies of save A's members (CHRDAT<SLOT><n>.*) and points its stems at them."""
    for i in range(1, 7):
        for ext in ('SAV', 'ITM', 'SPC'):
            src = game / ('CHRDATA%d.%s' % (i, ext))
            if src.exists():
                shutil.copyfile(src, game / ('CHRDAT%s%d.%s' % (slot, i, ext)))
    f = game / ('SAVGAM%s.DAT' % slot)
    d = bytearray(f.read_bytes())
    for i in range(6):
        stem = ('CHRDAT%s%d' % (slot, i + 1)).encode()
        o = STEMS + 41 * i
        d[o:o + 41] = bytes([len(stem)]) + stem + bytes(40 - len(stem))
    f.write_bytes(d)


def member_edits(game, edits):
    """edits: [(option, slot, member, value)] for --scroll / --item / --name."""
    for slot in sorted({e[1] for e in edits}):
        own_members(game, slot)
    for opt, slot, n, value in edits:
        sav = game / ('CHRDAT%s%d.SAV' % (slot, n))
        rec = bytearray(sav.read_bytes())
        if opt == '--effect':
            spc = game / ('CHRDAT%s%d.SPC' % (slot, n))
            spc.write_bytes((spc.read_bytes() if spc.exists() else b'') + effect_records(value))
        elif opt in ('--scroll', '--item'):
            itm = game / ('CHRDAT%s%d.ITM' % (slot, n))
            record = scroll_record(value) if opt == '--scroll' else item_record(value)
            itm.write_bytes((itm.read_bytes() if itm.exists() else b'') + record)
            rec[0xC7] += 1  # item_count
        else:
            name = value.upper().encode()
            if not 1 <= len(name) <= 15:
                sys.exit('NAME: 1-15 letters')
            rec[0:16] = bytes([len(name)]) + name + bytes(15 - len(name))
        sav.write_bytes(rec)
        print(opt, 'slot', slot, 'member', n, value)


def main(argv):
    edits, rest = [], []
    a = list(argv[2:])
    while a:
        x = a.pop(0)
        if x in ('--scroll', '--item', '--name', '--effect') and a:
            slot, val = a.pop(0).split(':', 1)
            n, v = val.split('=', 1)
            if len(slot) != 1 or slot not in 'BCEFGHI' or not 1 <= int(n) <= 6:
                sys.exit(x + ' SLOT:N=...: slot B, C, E-I, member 1-6')
            edits.append((x, slot, int(n), v))
        else:
            rest.append(x)
    argv = argv[:2] + rest
    named = [a.split('=', 1) for a in argv[2:]]
    if len(argv) < 2 or any(len(n) != 2 or len(n[0]) != 1 or n[0] not in 'BCDEFGHI' or n[1] not in NAMED
                            for n in named):
        print(__doc__, file=sys.stderr)
        return 2
    game = Path(argv[1])
    base = (game / 'SAVGAMA.DAT').read_bytes()

    def cell(d, area, base_addr, addr, value):
        struct.pack_into('<H', d, area + 2 * (addr - base_addr), value)

    def save(slot, code, chars=None, vector=0, place=None):
        d = bytearray(base)
        if place:  # docs/re/save-format.md: disk byte, $49C5 map, $4AFA-$4AFF wall sets, $6E12, position
            disk, (m, walls, x, y, facing, _) = place, PLACES[place]
            d[0] = disk
            cell(d, 1, 0x4900, 0x49C5, m)
            for i, w in enumerate(walls):
                cell(d, 1, 0x4900, 0x4AFA + i, w)
                cell(d, 1, 0x4900, 0x4AFD + i, i + 1)
            cell(d, 2049, 0x6B00, 0x6E12, disk)
            d[12801:12806] = bytes([x, y, facing, 0, 0])
        vectors = b''.join(b'\x01\x01' + struct.pack('<H', 0x9920 if k == vector else 0x991F) for k in range(5))
        area = vectors + bytes(0x1F - 0x14) + b'\x00' + code + b'\x00'
        d[SCRIPT:SCRIPT + 7680] = area + bytes(7680 - len(area))
        if chars:
            for i in range(6):
                stem = ('CHRDAT%s%d' % (chars, i + 1)).encode()
                o = STEMS + 41 * i
                d[o:o + 41] = bytes([len(stem)]) + stem + bytes(40 - len(stem))
        (game / ('SAVGAM%s.DAT' % slot)).write_bytes(d)

    save('B', bytes([DAMAGE]) + imm(0xE0, 1, 1, 200, 0))
    save('C', bytes([DAMAGE]) + imm(0xE0, 1, 1, 0, 0) + bytes([PROGRAM]) + imm(0))
    for i in range(1, 7):
        for ext in ('SAV', 'ITM', 'SPC'):
            src = game / ('CHRDATA%d.%s' % (i, ext))
            if src.exists():
                shutil.copyfile(src, game / ('CHRDATD%d.%s' % (i, ext)))
        rec = bytearray((game / ('CHRDATD%d.SAV' % i)).read_bytes())
        rec[0x11B] = 1  # current HP
        (game / ('CHRDATD%d.SAV' % i)).write_bytes(rec)
    save('D', bytes([CLRMON, LOADMON]) + imm(2, 8, 2) + bytes([COMBAT]), chars='D')
    save('E', bytes([CLRMON, ADDNPC]) + imm(73, 100) + bytes([TREASURE]) + imm(100, 0, 0, 0, 0, 0, 0, 255)
         + bytes([COMBAT]))
    save('F', bytes([PICTURE]) + imm(2) + bytes([CLRMON, TREASURE]) + imm(0, 0, 0, 0, 0, 0, 0, 255) + bytes([SAVE])
         + imm(1) + b'\x01\x6c\x6e' + bytes([COMBAT]))
    save('G', bytes([CLRMON, SAVE]) + imm(1) + b'\x01\xe2\x6d' + bytes([COMBAT]))
    save('H', bytes([PROGRAM]) + imm(8))
    if not (game / 'FINAL2.DAX').exists():
        shutil.copyfile(game / 'FINAL5.DAX', game / 'FINAL2.DAX')
    save('I', bytes([PRINT]) + text('FIRST TEXT BEFORE THE HALL.') + bytes([PROGRAM]) + imm(0) + bytes([PRINT])
         + text('SECOND.') + bytes([HMENU]) + b'\x01\x82\x6e' + imm(1) + text('WAIT'))
    if any(name == 'entry-page' for _, name in named):
        ecl = next(q for q in game.iterdir() if q.name.upper() == 'ECL2.DAX')
        vectors = b''.join(b'\x01\x01' + struct.pack('<H', 0x9920 if k == 4 else 0x991F) for k in range(5))
        add_ecl_block(ecl, ENTRY_BLOCK, vectors + bytes(0x1F - 0x14) + b'\x00' + ENTRY_CODE + b'\x00')
    for oname in sorted({name for _, name in named if name in OVERLAND_CODE}):
        ecl = next(q for q in game.iterdir() if q.name.upper() == 'ECL2.DAX')
        init, step = OVERLAND_CODE[oname]
        at0 = 0x9920 + len(init) + 1
        vectors = b''.join(b'\x01\x01' + struct.pack('<H', {4: 0x9920, 0: at0}.get(k, 0x991F)) for k in range(5))
        add_ecl_block(ecl, OVERLAND_BLOCK, vectors + bytes(0x1F - 0x14) + b'\x00' + init + b'\x00' + step + b'\x00')
    for slot, name in named:
        place = int(name.split('-')[1]) if name.startswith('sprite-') else None
        save(slot, NAMED[name], vector=VECTOR.get(name, 0), place=place)
        print(name, 'in slot', slot)
    member_edits(game, edits)
    print('saves B-I written to', game)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
