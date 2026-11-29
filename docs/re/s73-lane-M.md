# s73 lane M: the Amiga Aim's end, the lit bar on a paged list, the Buy row's stack residue

Scope: the three Amiga `[?]` items left by s72 (`s72-lane-D.md` and `s72-lane-M.md` "What remains"): (1) the Amiga
program's end of Aim (the code for DOS 0x15D53, whose end 0x15FC2–0x15FD4 clears row 23 in attack mode) not read, so
`Fight.AimEnded` under Amiga art was assumed as DOS; (2) s71's lit-bar bug not exercised on a paged list; (3) the
Amiga Buy row of a name covering the value's digits and their NUL (hunk 22 +0x531E), "runs into stack bytes" `[?]`.
Game texts are described here, never quoted.

## Set-up and method

- **retrore** on the Amiga program (`~/snap/ghidra/common/poramiga10`): the range line's string traced to hunk 5
  +0x23C, its only reader hunk 4 +0x48C6 (the Aim prompt routine), its only caller hunk 4 +0x5110 (Aim); the clear
  routine hunk 25 +0x197A; the list routine hunk 13 +0x2B76 with its lit and unlit rows (+0x30DE, +0x32A4); camp
  Display's builder hunk 1 +0x42C6; the Buy row builder hunk 22 +0x531E, the number routine hunk 0 +0x227C and the
  bounded copy hunk 27 +0x6F10 (disassembly for the stack offsets and the tail of Aim).
- **FS-UAE** 3.2.35 (A500, Kickstart 1.3) through phantasie-remaster's `fsuae_run.sh` / `fsuae_drive.py` on Xvfb
  :261, sound off, `zoom = 640x400`, disk A copy with the code-wheel patch, disk B in df1. Save B
  (`por_amiga_test_saves.py`: `code:shop-42 --effect B:1=7x20`): member 1 with 20 copies of the manual's training
  effect. Exact frames by `ashot` (Amiga pixel (x, y) = shot pixel (x − 2, y + 1)).
- **Client**: `client_xvfb.sh` on :262, `--art amiga --amiga <disk A program, intro, fonts + disk B .dax> --sound off
  --save E` (DOS save E = `shop-42 --effect E:1=7x20`), the Debug build under nice / ionice.

## Results

| Item | Outcome |
|---|---|
| 1. The Amiga Aim's end | **read**: clears (0, 23)–(39, 23) in attack mode after the key loop, whatever ended it, as DOS; `AimEnded` holds under every art, `[?]` removed |
| 2. The lit bar on a paged list | **read and seen** (FS-UAE): no paged list has a row long enough; camp Display's longest row lit on page 1, after Next and after Prev ends its bar at x 311; Client equal |
| 3. The Buy row's stack residue | **read**: bounded at cell 38 by the copy to the node; the bytes are the digit area's, an earlier longer value of the same list or stale stack from earlier calls; not modelled, `[?]` closed |

### 1. Aim

Hunk 4 +0x5110 is the copy of 0x15D53: the same key loop (Next / Prev move the box, Manual, Target, Center, Exit),
the prompt routine hunk 4 +0x48C6 (the copy of 0x1529B) writing the range line at (0, 23) only when its attack-mode
argument is set. After the loop (+0x53D0–0x53E4): `tst.b d6` (the attack-mode flag), and when set the clear routine
hunk 25 +0x197A with (0, 23, 39, 23) (SetAPen 0, RectFill x 0–319, y 184–191), whatever ended the loop (Exit, a
target taken, Escape). That is DOS's START 0x4047(0, 23, 39, 23) at 0x15FC2–0x15FD4. So the Client's `AimEnded`
(row 23 cleared at Aim's end in attack mode) is right under Amiga art too; nothing to change. Notes added to
`combat-menu.md` and `CombatPlayer.AimEnded`.

### 2. The lit bar on a paged list

**Read.** The lit row (hunk 13 +0x30DE) skips the row's leading blanks and draws the bar from x 8 · (column + blanks)
+ 1 to x 8 · (column + blanks + length) − 1, length = the rest of the row; the unlit row (+0x32A4) is drawn back
through the string routine, cut at column 38. The bar crosses the frame (x 312) only when column + blanks + length ≥
40, i.e. a row of 39 characters from column 1. Rows by caller (all with window column 1 but the temple's 2):
- the Items page: the ready column, a 32-letter name and the naming routine's space: 39 (s71's case); the page holds
  at most 16 items in 18 rows and never pages;
- camp Display (hunk 1 +0x42C6): each effect row is a blank and the effect's text, no trailing space; the longest is
  the manual's training text (37), a row of 38; name rows and the empty-effects row shorter;
- pool / Take 33 at most, Buy 35 (39 only in item 3's residue case, which no PoR item reaches), the spell, temple,
  roster and VMENU rows shorter (VMENU 37 at most, s72).
So s71's bug cannot show on a paged list in PoR.

**Seen** (FS-UAE, save B, camp → Magic → Display, 38 rows): the list opens with the blank top row lit (no bar: the
row has no text after its blanks). Keypad 2 lights the first training row (row 6): bar x 17–311, the lit text's
pass-2 pixel (pen 15) on x 312 at the cell's row 6; keypad 2 again: row 6 drawn back with its pass-2 pixel in the
row's pen, nothing else on the frame. Next (top 19): the cursor lands on the blank row after the effects; keypad 8
up through the three training rows of page 2 (rows 6, 5, 4): bar to x 311 on each, no block left behind. Prev:
the cursor's row lit on page 1 (a training row, bar to x 311). In all 13 states the frame column x 312–319 holds only
the rows' own pass-2 pixels (s72's spill) and the lit row's pen-15 pixel.

**Client.** The same keys (Down / Up for keypad 2 / 8) on the DOS party with the same effects: the window rows 4–22
equal FS-UAE's in all 13 states but the party's name rows (Sarwan's party on the Amiga disk, Thrender Grone's in the
DOS save), the frame column and the lit rows included. No change.

### 3. The Buy row's residue

Frame of hunk 22 +0x531E (`link a5, −0x3C`): the 30-space template at A5 − 0x38 (cells 0–29, its NUL cell 30), the
value's digits at A5 − 0x19 (cell 31 on, written by hunk 0 +0x227C: the digits and a NUL, its own scratch below SP),
the node pointer at A5 − 0x8. The name is copied into cells 0..n − 1 with no bound; then the row goes to the node
through hunk 27 +0x6F10 with 40: a copy that stops after a NUL or at 40 bytes and writes the last byte copied as NUL,
so the row ends by cell 38 (39 characters) whatever follows. With n ≥ 32 + L (the digits' NUL covered) the row runs on
through cells n..38, which lie in the digit area (A5 − 0x19 + (n − 31) up to A5 − 0x12): the digits of an earlier,
longer value of the same list where one was drawn (the number routine writes only L + 1 bytes each time), and past
those whatever earlier calls left on the stack at that depth. Stale bytes, not modelled: `AmigaPriceRow` keeps
returning null there and its comment says why; the Client builds DOS's row under every art (s72's fix), and no PoR
item reaches the case (the longest name, 33 with the space, would need a one-digit value). `shop-format.md` updated.

## Fixes

None needed (documentation only): `combat-menu.md` (the Amiga Aim's end), `por-art-formats.md` (which rows reach the
frame, FS-UAE s73), `original-bugs.md` (the lit row: Items page only), `shop-format.md` and
`VenueScreens.AmigaPriceRow` (the residue bound and contents), `CombatPlayer.AimEnded` (comment).

## Tests

No new tests (no behaviour changed). Full suites with `GOLDBOX_POR_DIR` and `GOLDBOX_POR_AMIGA_DIR` set: Core 1345
passed + 3 skipped (the SotSB ones), Client 660 passed.

## Questions for the user

None.

## What remains

Nothing from these three items.

## Ledger evidence

- Amiga hunk 4 +0x5110 (Aim, the copy of 0x15D53) → read whole s73; its end +0x53D0–0x53E4 clears row 23 in attack
  mode, as DOS.
- Amiga hunk 4 +0x48C6 (Aim's prompt and range line, the copy of 0x1529B) → read s73.
- Amiga hunk 25 +0x197A (clear cells to pen 0) → read s73.
- Amiga hunk 13 +0x2B76 (list routine), +0x30DE (lit row) → read again s73; seen FS-UAE s73 on a paged list (camp
  Display: Next, Prev, keypad 2 / 8).
- Amiga hunk 1 +0x42C6 (camp Display's rows) → read s73 (a blank and the text, no trailing space).
- Amiga hunk 22 +0x531E (Buy rows), hunk 0 +0x227C (number to digits), hunk 27 +0x6F10 (bounded copy) → read s73.
