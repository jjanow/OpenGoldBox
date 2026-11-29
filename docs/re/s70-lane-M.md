# s70 lane M: the Amiga item record's name cache and pads, Amiga box blanks, the fight page's box texts

Scope: the [release] Amiga leftovers of PLAN "Next" (s69 M / A / D): the Amiga 65-byte item record's pad bytes and name
cache `[?]`, the Amiga text-box blanks after a 38-character line (s69 A modelled only the end game), and the fight
page's box texts under the Amiga per-word print wait (s69 D, never seen in FS-UAE). Game texts are described here,
never quoted.

## Set-up and method

- **retrore on the Amiga program**: retrore loads the AmigaDOS hunk file (`retrore info` / `load`: format HUNK, 41
  hunks, RELOC32 applied). New Ghidra project `~/snap/ghidra/common/poramiga10/proj` (README beside it: units are the
  hunks, `h13:3812` = "hunk 13 +0x3812"; flat address = image offset + 0x10000). All 1461 functions decompiled once
  with `retrore batch` into a scratch file and searched there; capstone listings (m68k) for the exact instructions and a
  sweep of every code hunk for field accesses; unicorn m68k for the oracle (the `por_amiga_campdisplay_oracle.py`
  pattern).
- **FS-UAE** 3.2.35 (A500, Kickstart 1.3) through phantasie-remaster's `fsuae_run.sh` / `fsuae_drive.py` on Xvfb :211
  and :212, sound to `agents_mute`, `zoom = 640x400`, `keyboard_key_insert = action_key_alt_left`, disk B copies in
  df1. Disk A copy with the code-wheel patch (`program` file 0x40076 `6626` → `4e71`) and two test saves by
  `por_amiga_test_saves.py`: B = `code:frame-spill` (new test code, below), H = `code:money-shop-fight --scroll
  H:6=15,9*` (s69 M).
- **Exact frames**: FS-UAE's own screenshot (`fsuae_drive.py ashot`), compared with the Client's frame (`client_xvfb.sh
  shot`, 3 host px per pixel sampled at the centre) at the offset (−2, +1) found by the compare (as s69 A). Sequences:
  x11grab at 50 fps of the window (what is drawn and in which frame; no pixel counts from them).
- **Client**: `client_xvfb.sh` on :213, `--art amiga --amiga <disk A program, intro, fonts + disk B .dax>
  --sound off`, DOS saves by `por_test_saves.py B=frame-spill C=money-shop-fight --scroll C:5=15,9* --name
  C:5=MELCAR` (s69 M's set-up).
- Speeds: disk A's save H has game speed 1 ($49FC), the DOS save speed 4; the per-word wait is speed × 40 ms, so the
  pace is compared by rule (one wait per word), not by frame count. Timing not judged otherwise (host load).

## Results

| Item | Outcome |
|---|---|
| Amiga naming routine (hunk 13 +0x3812) | **exec** (oracle, 3000 records): DOS's routine but for two **original bugs, fixed** (plural, cut) |
| Name cache (+0) | **settled**: rebuilt at every naming call, read only to show it; every list composes first |
| Pad bytes +0x37, +0x3B | **settled**: never read or written by field; zero from the clears, carried by copies |
| Amiga box blank after a column-38 line | **read**: one shared routine; **fixed**: the Client's spill is one path for every blank |
| PRINTCLR after a 38-character text (FS-UAE) | **seen**, 0 px (text box and frame, both PRINTCLRs) |
| The fight's item Drop text (Amiga per-word wait) | **seen**: same words, one per wait; final prefix and question 0 px |
| The fight's scroll-drop warning (Amiga per-word wait) | **seen**: same draw order and waits; rows 20–23 0 px, row 24 but pointer / pressed gadget |

### 1. The Amiga item record: naming routine, name cache, pads

**The routine.** The Items page, the pool and Take lists and the shop stock call one routine (hunk 13 +0x3812, Ghidra
`FUN_0002ec62`; about a dozen callers) with (creature, item, column, row, show ready, print). It is DOS's 0x0FE2 step for
step (item-format.md "Amiga item record", Name cache): +0 := empty, the ready column (two 6-character texts), the
detect marker, the count, the visible words 0x31, 0x30, 0x2F each with its plural letter or a space, and with print
set the name drawn at (column, row) in pen 28. The words come from hunk 31 +0x383 + 21 w (DOS's words byte for byte,
s43); the appends go through the length-limited join hunk 27 +0x6F4E (limit 40), the count through the number text
hunk 13 +0x4322.

**Oracle.** `tools/scripts/por_amiga_itemname_oracle.py` runs +0x3812 whole under unicorn (the joins, the number
text, multiply and divide inside; the effect test hunk 13 +0x5598 and the print +0x636A trapped) on 3000 random
records (types including 0x56, 0x49, 0x1C; words 0–255 and 0xB1; hidden bits; plus, save bonus, cursed; counts 0–255;
ready and detect on and off), with 0xEE in the name bytes, 0xCC in +0x29 and 0xDD guards after the record. Fixture
`tests/fixtures-private/por/amiga-v1.0/item_names.json`. A Python model with the Amiga's join and plural test matches
all 3000; `ItemNames.Compose` (with the ready column) matches 2867.

**The two differences, original bugs (fixed, `original-bugs.md`).**
- *Plural*: the visible-word mask is built with `1 << k` (bits 1–3; DOS `1 << (k − 1)`) but DOS's constant `vis > 4`
  is kept, and the second word's test compiles as `(vis == 0) % 2` (hunk 13 +0x39F2–0x3A06: `tst.b; seq; neg` then
  the signed divide hunk 0 +0x1574 by 2, remainder in d1), which is never true while a word is visible. With a count
  of 2 or more, not ammunition, not type 0x56: words 0x31 + 0x30 shown give no plural (DOS: on 0x30) and words 0x30 +
  0x2F give one on 0x2F (DOS: none). 125 of the 3000 records.
- *Cut*: the join copies a string up to the limit and drops its last character, but appends a single character (the
  space after a word) whenever the length is at most 40; so a word is cut at 40, the space still added (41 characters,
  the NUL in +0x29), and a later word cuts the name back to 39. 8 records.
The Client already composes every name as DOS under every art setting; `AmigaItemNameProgramTests` pins that nothing
else differs (each mismatch must be one of the two kinds, and every plural case must differ).

**Name cache.** Written only by the routine (cleared, rebuilt at every call; a 41-character name puts its NUL in
+0x29, byte29, which is 0 in every record anyway). Read only to show it: the list routine hunk 13 +0x2B76 shows +0 of
each node; every caller composes the list first (Items page hunk 10 +0x5660 per row, pool / Take hunk 19 +0x07B6,
+0x0000, hunk 22 +0x5662, the shop stock hunk 16 +0x3552 at load). The shop's Buy rows (hunk 22 +0x531E) build each
row from the stock's cached name and compose again after the list, as DOS's (`Trading.StoredItemName`). So the `[?]`
goes: no path shows a stale cache that the Client would draw otherwise.

**Pads.** No instruction reads or writes +0x37 or +0x3B by field: a capstone sweep of every code hunk for
`$37(An)` / `$3B(An)`, word and long accesses over them, `lea` and indexed modes found only stack locals, the scroll
props' `$3D(An, Dn)` (Dn 1–3) and a character's spell book `$32(An, Dn)`; the two hunk-27 hits are data decoded as
code. Every record is either cleared whole (generator hunk 19 +0x3D0C; Appraise's Keep hunk 19 +0x46A4: 0x41 bytes for
a gem, 0x42 for a jewel, a harmless slip) or copied whole (hunk 0 +0xABC, 0x41 bytes: Take, Trade, Halve, the pool,
the shop stock, monster items, the loader); GetMem is Lattice's free-list malloc (not cleared). So the pads hold 0 or
whatever the copied bytes held, and the save writes them out. Settled; `item-format.md` updated.

### 2. The Amiga text-box blank after a 38-character line

**Callers.** Every blank of text cells goes through hunk 25 +0x197A (`FUN_0004663a`), a RectFill of x 8·l to
8·(r + 1) − 1: about 50 call sites, among them the print itself (hunk 25 +0x112E, the clear before a PRINTCLR, and
+0x1228, the page-full clear), the area script's box (hunk 16 +0x2AE2, +0x47E4, +0x5508, +0x5640), the camp and
View (hunk 1 +0x34BA, +0x3A4A, +0x4FA2; hunk 10 +0x5576 … +0x634E: the Items page box (1, 21)–(38, 22)), the
end game (hunk 13 +0x26AE, three times), the menu routine's row 24 (hunk 19 +0x4DD6) and the full-page blanks
(1, 1)–(38, 22). Its only frame-drawing counterpart is the window routine hunk 25 +0x19F4 (`FUN_000466b4`), which
blanks one cell wider and lower and draws the frame: START 0x16EC's text-box frame and the full redraw hunk 13
+0x5B16 (through +0x5A82: the windows (1, 1)–(38, 22), (1, 17)–(38, 22), (1, 1)–(15, 15), (3, 3)–(13, 13)).
So the behaviour is the shared routine's, not the end game's: any glyph with its last column set left on column 38
keeps its pass-2 pixel at x 312 through every blank until a window frame is drawn.

**Which drawers reach column 38.** The print (hunk 25 +0x10EC) counts a word's space, delimiter or NUL against the
edge (count > right + 1 wraps), so its letters end on column 37 at most; a delimiter can land on 38 but no delimiter
glyph of `poolrad/8` has its last column set (every letter but I and J, in both cases, does). So PRINT / PRINTCLR text never
spills, except a single word longer than the box. A fixed-cell string (hunk 25 +0xC3C) does when it ends on column 38:
the end game's two 38-character lines; the camp's fixed strings in the box are all shorter (checked: rest, camp, speed,
memorise / scribe lines). The full-page lists (menu routine, glyph by glyph) can end a row on column 38 beside the same
frame column: not modelled (What remains).

**FS-UAE (seen).** Save B (`frame-spill`: PRINTCLR of a 38-character text ending in a letter with its last column set,
HMENU, PRINTCLR of a short text, HMENU): the Amiga wraps the last word to row 18 (the print's rule), nothing at x 312;
after the second PRINTCLR the box is blank and the frame clean. The Client, same keys: rows 16–23 (box, frames and
the frame column x 312) **0 px** in both shots.

**Client (fixed as one path).** `TextWindow.ClearRect` under the Amiga pages keeps every run (fixed-cell string or
printed glyph) that ended on the script box's column 38 in the blanked rows (`FrameSpill`), until the window routine's
counterpart `TradeContext.FrameTextBox` (`TextWindow.DropFrameSpill`) or a full `Clear`; the end game's blank
(`ClearKeepingFrameSpill`) now uses the same collection. A printed glyph on column 38 counts too (the glyph routine
also draws pass 2 one pixel right); the s69 test was changed to expect it. DOS unchanged. Specs: por-art-formats.md
"Text routines" (new bullet), training.md (end game).

### 3. The fight page's box texts under the Amiga per-word wait

FS-UAE save H's goblin fight against the Client's DOS save C (same fight, Melcar renamed in the DOS save):

- **Item Drop** (FS-UAE: Goldleaf's broad sword unreadied, then Drop; Client: Phineas's dagger): the gone-forever text
  in pen 24 on row 21, drawn **word by word**, the first word with the box (no wait before it), one wait after each
  word and after the last (the NUL's word) before the question. FS-UAE 4 frames per word at speed 1 (40 ms Delay
  plus ~40 ms of glyph drawing, s46's machine time), the Client 8 frames at speed 4 (160 ms). Final frame: the common
  prefix and the question 0 px (the item names differ).
- **Scroll-drop warning** (Melcar's flagged scroll on both): the name at once in its colour, then the warning printed
  from column name length + 2: its leading space is a word of its own on the Amiga too (one wait before the first
  letter on both: FS-UAE ~2 frames, Client 8), then a word per wait, the last word on row 22, the question after one
  more wait. Final frame rows 20–23 **0 px**; row 24 differs only by the pointer and the pressed gadget on the lit
  answer (decided s39).

Equal; no change.

## Fixes (commits on this lane)

- `TextWindow.ClearRect` / `KeepFrameSpill` / `DropFrameSpill`, `ClientPlayer` (`FrameTextBox` drops the spill): the
  Amiga box blank's frame pixels as one path (task 2); `ClearKeepingFrameSpill` uses it.
- No Client change for task 1 (names already composed as DOS); the two Amiga naming bugs logged in
  `original-bugs.md` (Amiga section) and `item-format.md`.
- Tools: `tools/scripts/por_amiga_itemname_oracle.py` (new), `por_test_saves.py` code `frame-spill` (new; usable by
  `por_amiga_test_saves.py code:frame-spill`). Outside the repo: the retrore project `~/snap/ghidra/common/poramiga10`.

## Tests

- New: `AmigaItemNameProgramTests.The_Amiga_names_items_as_DOS_but_for_its_plural_and_length_bugs` (Core, private
  fixture + GOLDBOX_POR_DIR), `AmigaTextRunTests.Every_Amiga_blank_of_the_box_keeps_the_frame_pixels_until_the_frame_is_drawn_again`.
- Changed: `AmigaTextRunTests.A_blanked_whole_string_on_the_last_column_keeps_its_pass_2_pixels_on_the_frame` (a printed
  glyph on column 38 is kept too); `AmigaTextRunTests` joined the `AmigaViewStatic` collection.
- Suites (GOLDBOX_POR_DIR and GOLDBOX_POR_AMIGA_DIR set): Core 1341 passed, 3 skipped (the SotSB tests; 1344); Client 649 passed (649).

## Questions for the user

None. (The Amiga naming differences are treated as obvious original bugs under the s65 rule: a translation slip with
DOS's numbers kept and a never-true test; the Client keeps composing as DOS. If the user prefers the Amiga's plurals
under Amiga art, that would be an option to add.)

## What remains

- The full-page lists' rows ending on column 38 (menu routine glyphs, e.g. a 38-character item row) beside the frame
  column x 312 are not modelled in the Client `[?]` (por-art-formats.md "Text routines"); not seen in FS-UAE.
- The frame spill's lifetime is mapped to `FrameTextBox` and full `Clear`; other Client redraw points that stand for
  the window routine (a step's `Text.Clear` on the explore screen) drop it as the old code did. Only the end game
  produces a spill in practice, so no other path was seen.
- Pace compared by rule (one wait per word); a same-speed frame count against FS-UAE not taken.

## Ledger evidence

- Amiga hunk 13 +0x3812 (item naming) → exec: `por_amiga_itemname_oracle.py`, `AmigaItemNameProgramTests` (3000).
- Amiga hunk 27 +0x6F4E (length-limited join), +0x6F10 (copy), +0x6F96 (joining copy) → exec (inside the oracle).
- Amiga item record pads +0x37 / +0x3B → read (capstone sweep of every code hunk; allocation sites hunk 0 +0x241C).
- Amiga hunk 25 +0x197A (cell blank) and +0x19F4 (window) → read; seen FS-UAE s70 (PRINTCLR after a 38-character text).
- Amiga hunk 10 +0x5576 / +0x6158 … (Items page box texts, per-word wait in a fight) → seen FS-UAE s70.
