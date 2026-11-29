# s72 lane M: the script's lists on column 38, camp Display's paged spill seen, the Amiga Buy row's overrun

Scope: the three items left by s71 lane M (`s71-lane-M.md` "What remains"; PLAN "[release] s70 M leftovers"): (1) the
script's own lists (Amiga hunk 4 +0x1ADC) not surveyed for rows on column 38 `[?]`; (2) the paged lists' spill
(camp Display) built in the Client by the Items page's rule, not seen in FS-UAE; (3) the Amiga Buy row of a name over
29 letters running over its price (hunk 22 +0x531E), read only. Game texts are described here, never quoted.

## Set-up and method

- **retrore** on the Amiga program (`~/snap/ghidra/common/poramiga10`): VMENU's handler hunk 16 +0x2AE2, its list
  call hunk 4 +0x1A4C (the call at +0x1ADC) and the hotkey pass +0x176E; the Buy row builder hunk 22 +0x531E (disassembly,
  stack offsets), its number routine hunk 0 +0x227C (FUN_0001227c) and the template string (hunk 23 +0x550); the
  character load hunk 16 +0x07FE (the `.spc` read). `retrore bytes` on the export for the template.
- **Scripts**: `ecl.py dis` over every block of a v1.3 copy and of the Amiga `ecl.dax` (one file, read as `ECL1.DAX`;
  `ecl.py check` decodes both cleanly, 15 VMENUs each), each VMENU's choices measured (quote count checked per line).
- **Items**: `gbitem.py items` over every `ITEM?.DAX`; `dax.py list` over the Amiga `item.dax` (one file, every block).
- **Test saves** (new in this lane): `por_test_saves.py` codes `shop-42` / `shop-51` (CLRMON, TREASURE with the
  stock of ITEM block 42 or 51, SAVE 1 → $6E6C, COMBAT) and the option `--effect SLOT:N=IDS` (permanent effects
  appended to a member's `.SPC`; `IDxK` for K of one); `por_amiga_test_saves.py` the same `--effect` as 10-byte Amiga
  records (the load reads 10 bytes per record, next at +6; disk A's own `.spc` files show id, pad, minutes word,
  param 255 at +4). Saves: Amiga disk A copy (code-wheel patch) B = `shop-42`, C = `shop-51`, E = `shop-42` with
  member 1 carrying effects 7, 31 by turns × 10 (the 37-letter training text, an 8-letter one); DOS B and E alike.
- **FS-UAE** 3.2.35 (A500, Kickstart 1.3) through phantasie-remaster's `fsuae_run.sh` / `fsuae_drive.py` on Xvfb
  :241 and :243, sound off (agents_mute), `zoom = 640x400`, disk B in df1. Exact frames by `ashot` (Amiga pixel
  (x, y) = shot pixel (x − 2, y + 1), s70's offset).
- **Client**: `client_xvfb.sh` on :242, `--art amiga --amiga <disk A program, intro, fonts + disk B .dax> --sound
  off --save E`, the built Debug dll through `CLIENT_PROGRAM` under nice / ionice.

## Results

| Item | Outcome |
|---|---|
| Script's lists (VMENU, hunk 4 +0x1A4C): rows on column 38 | **read**: none reaches it (37 characters at most in both versions); `[?]` settled, no change |
| Paged list spill (camp Display): Next / Prev / Exit | **seen** (FS-UAE), Client **equal** (x 312 on every row, all three states) |
| Amiga Buy row of a name of 31+ characters | **read** and **seen**: runs on into the value's digits; **original bug, fixed** (the Client keeps DOS's row), logged |

### 1. The script's lists

The script's list is VMENU's alone: hunk 4 +0x1A4C (the copy of DOS 0x8C5B) has one caller, the jump stub hunk 16
+0x5472, called only from VMENU's handler hunk 16 +0x2AE2 (+0x2C2C). The handler prints the prompt in (1, 17)–(38, 22),
copies each choice's text (the 255-byte slots from hunk 32 +0x1A75 on, stride 0xFF) into a list node as it stands, and
passes the window (1, prompt row + 1)–(38, 22). +0x1A4C copies the empty prompt, runs the hotkey pass +0x176E on that
copy only (the `~` hotkey marks, case), and calls the list routine hunk 13 +0x2B76 (+0x1ADC). So each row is drawn from
column 1 as the choice is written, and reaches column 38 only with a choice of 38 characters or more.

Survey: the v1.3 scripts and the Amiga `ecl.dax` have the same 15 VMENUs with the same 48 choices, all literal texts
(no variable operands). The longest has 37 characters (ECL5 block 4; Amiga block 4): it ends on column 37, its last
glyph's pass 2 at x 304, inside the cell blank (x 8–311); the lit bar has no trailing space (x 303 at most). So no
script list leaves pixels on the frame column; the `[?]` in `por-art-formats.md` is settled. No Client change (a
module's VMENU choice of 38 characters or more under Amiga art would spill, and the Client's VMENU path keeps no cells:
noted in the spec).

### 2. camp Display's paged spill (seen)

Save E (both machines): member 1 with 20 effects, the training text (37 letters, a row of 38 with the leading blank)
and a short one by turns, the other five members with none: 38 rows, so Next moves the top by 19 (an odd step, so the
second page's training rows fall on the first page's short rows and the reverse).

| State | FS-UAE x 312 (rows with a pixel; each at row 6 of the cell) | Client |
|---|---|---|
| Page 1 | 6, 8, 10, …, 22 (the training rows) | same |
| Next (top 19) | 5 (its own training row) and 6, 8, …, 22 (all nine kept beside short rows and blank rows) | same |
| Prev (top 0) | 5 (kept from page 2) and 6, 8, …, 22 | same |
| Exit (the camp redraw) | none | none |

Pixel compare of the three Display states (FS-UAE shot shifted to the Client's frame): every effect row, the blank and
none rows and column 312 0 px off; only the name rows (different parties: Sarwan's on the Amiga disk, Thrender Grone's
in the DOS save), the pointer's corner and row 24 (the Client's pressed gadget, user s39) differ. So the s71 build
(`ListPage` keeping the cells per request and blanking them on Next / Prev) holds; no change. The page's lit row after
Next is a short row (top 19 is a short effect), so the lit bar's bug (s71) did not show here.

### 3. The Amiga Buy row (read, seen, fixed)

**Read** (hunk 22 +0x531E, disassembly): for each stock node, strncpy(A5 − 0x38, 30 spaces + NUL, 31); the value word
(node +0x3C; 0 made 1 first, as DOS) to decimal at A5 − 0x19 (hunk 0 +0x227C, zero-extended so unsigned); its L digits
copied to cells 30 − L..29 of the template; then the cached name (node +0) copied byte by byte to cells 0..n − 1 with
no bound; strncpy(node, template, 40). The digits' buffer starts at cell 31, just past the template's NUL (cell 30). So:
- n ≤ 30: DOS's row (the name over the value, length 30);
- n = 31 (30 letters and the naming routine's space): only the NUL is covered, the row runs on into the whole value;
- n ≥ 32: the first n − 31 digits are covered too, the row shows the rest (a wrong price);
- n ≥ 32 + L: the digits' NUL is covered and the row would run into stack bytes (`[?]`, not modelled; the game's
  longest name, n = 33, would need a one-digit value). The writes stay below the loop's locals at A5 − 0x8.

**Seen** (FS-UAE): `shop-42` (ITEM block 42, on DOS disk 2 where save A stands, and in the Amiga `item.dax`): the
one-spell magic-user scroll's row is its name, the space and its whole value 300 (to column 34), the lit bar over all
of it; the shield's row as DOS (value at columns 27–30). `shop-51` (Amiga only: block 51 is on DOS disks 3 and 4): the
32-letter two-handed sword's row is its name, the space and 00 (of 3500, to column 35); the four cleric scrolls (29
letters and the space) as DOS, the value hidden. Both exactly as the read predicts.

**Decision**: an obvious display bug (the row reads past its own buffer and shows a wrong price), so under the s65 rule
it is fixed, as the Amiga naming routine's bugs (s70): the Client builds DOS's row under every art
(`VenueScreens.PriceRow`, unchanged). The original is ported as `VenueScreens.AmigaPriceRow` (the stack layout above,
null for the stack-residue case), used by the test only. The Client's `--art amiga` Buy page against FS-UAE (save B
both sides): 0 px off but row 5's columns 31–34 (the Amiga's " 300" and its bar), the pointer's corner and row 24's
gadget. Logged in `original-bugs.md` (Amiga). No shipped shop's fixed stock (ITEM blocks 52–55, the TREASUREs before
SAVE 1 → $6E6C) holds a name of 30 letters or more; those names are in loot blocks (26, 42, 51), so the bug is reached
only when a shop's stock is such a list.

## Fixes (commits on this lane)

- `VenueScreens.AmigaPriceRow` (the original's row, kept for the record and the test); `PriceRow`'s doc names the fix.
- `original-bugs.md`: long names in the shop's Buy list (Amiga).
- Tools: `por_test_saves.py` codes `shop-42`, `shop-51` and `--effect`; `por_amiga_test_saves.py` `--effect`.
- Specs: `por-art-formats.md` "Text routines" (the script's list settled; the paged spill seen; the Buy row's note),
  `shop-format.md` "Buy" (the Amiga row).

## Tests

- New: `VenueListWindowTests.The_amiga_buy_row_runs_a_long_name_into_the_value_and_the_client_keeps_dos_s_row`.
- Suites (GOLDBOX_POR_DIR and GOLDBOX_POR_AMIGA_DIR set): Core 1344 passed, 3 skipped (the SotSB tests; 1347); Client
  659 passed (659).

## Questions for the user

None. (The Buy row is treated as an obvious original bug under the s65 rule, as s70's naming bugs and s71's lit bar.)

## What remains

- The Buy row's stack-residue case (a name covering the value's digits and their NUL) is `[?]`; no game record reaches it.
- The lit bar over the frame (s71's bug) was not exercised on a paged list (the lit row after Next was short).

## Ledger evidence

- Amiga hunk 16 +0x2AE2 (VMENU), hunk 4 +0x1A4C / +0x176E → read s72; the choices surveyed in both script sets.
- Amiga hunk 13 +0x3006 (page draw) under Next / Prev with column-38 rows → seen FS-UAE s72 (camp Display, 38 rows).
- Amiga hunk 22 +0x531E (Buy rows) → read; seen FS-UAE s72 (block 42 scroll, block 51 sword).
- Amiga hunk 16 +0x07FE (character load: `.spc` 10-byte records, next at +6) → read s72.
