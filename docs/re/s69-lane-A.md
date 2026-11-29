# s69 lane A: the Amiga's own camp Display, the end-game frame pixels, left Alt on the 3D command line

Scope: three Amiga [release] items from PLAN "Next": the s64 leftover (the Amiga program's own camp Display, never
run), the end game's two pass-2 pixels at x 312 (`[?]` from s68 lane M section 10), and left Alt on the 3D command
line. Game texts are described, never quoted.

## Set-up

- Amiga program: disk A's `program` (v1.0), hunks numbered from 0 in file order, loaded with relocations as in
  `por_amiga_sound_oracle.py` and disassembled with capstone (m68k). unicorn / capstone in a scratch venv.
- FS-UAE 3.2.35 (A500, Kickstart 1.3) through phantasie-remaster's `fsuae_run.sh` / `fsuae_drive.py` on Xvfb :192 and
  :193, sound to `agents_mute`; config lines `zoom = 640x400`, `keyboard_key_insert = action_key_alt_left`,
  `floppy_drive_1 = <disk B copy>`. Disk A copy with the code-wheel patch (`program` file offset 0x40076 `6626` →
  `4e71`) and save B = `code:H` (PROGRAM 8) written by `por_amiga_test_saves.py`. Exact frames from FS-UAE's own
  screenshot (`ashot`); the crop stands (−2, +1) from the Client's frame (found by matching the frames: 94 % equal at
  that offset, the rest the picture and pointer).
- The Client through `client_xvfb.sh` on :191 (`--art amiga`, DOS save H for the end game, then its camp).

## Results

| Item | Outcome |
|---|---|
| Amiga camp Display (hunk 1 +0x42C6) | **exec** (oracle, 300 parties, 4195 rows); **fixed** (row indent, label pen); **seen** in FS-UAE |
| End game's pixels at x 312 | **settled** (code read + FS-UAE); **fixed**: the box region 0 px in both blocks |
| Left Alt on the 3D command line | **seen** in FS-UAE, equal to the Client |

### 1. The Amiga camp Display: run under emulation, two fixes, seen

Found by its strings (hunk 2 +0x548–+0x64C: the Funky prefix, the 14 fixed effect texts, the none text, the title,
the menu word) referenced only from hunk 1. Display is hunk 1 +0x42C6, its nested append +0x426A (the copy of DOS
0x187ED / 0x18668), read whole:

- Head GetMem(0x41), each entry GetMem(0x2E); text copied by the C string copy hunk 27 +0x6F10 (at most 39 characters;
  a value below 0x100 is stored as that single character), flag +0x29, next +0x2A, appended at the tail.
- The party from hunk 32 +0xAEE, next member +0x106; the effect list at record +0x80, node id +0, next +6.
- Per member: the name (flag 1); per effect, the ids 1, 2, 5, 8–14, 16, 17, 19–25, 28, 29, 32–34, 36–39, 41, 42, 45,
  46, 49, 51–53 by the first spell 1..56 whose table byte (hunk 31 +0x30DC + 16 s, +10) is the id, name at hunk 31
  +0x27CB + 41 s, or the Funky prefix joined to the id's digits (hunk 13 +0x4322); the ids 4, 7, 27, 31, 35, 44, 50, 54,
  55, 59, 61, 71, 72, 89 by their fixed texts; each shown effect is ' ' joined to its text (hunk 27 +0x6F96). The none
  text (its own leading space) when none; then ' '. The head is ' ' too. All as DOS.
- Window hunk 25 +0x19F4 (1, 1, 38, 22, 0, 15, the title), the list routine hunk 13 +0x2B76 (empty prompt and word,
  pens 28 / 28 / 16, 1, the window (1, 4)–(38, 22), the redraw flag 1, position 0), the free hunk 19 +0x59F2, the
  camp redraw hunk 13 +0x5B16.
- The spell table bytes and names, the fixed texts and the none text are DOS's bytes exactly (compared with the s64
  DOS fixture: all 56 spells equal).

**Oracle**: `tools/scripts/por_amiga_campdisplay_oracle.py` runs +0x42C6 whole under unicorn's m68k with the append,
the string copies, the number text and the multiply inside; GetMem, the window, the list routine (every node's text
and flag walked from the head), the free and the redraw trapped. 300 random parties (mixed-case names, 0–5 effects of
ids 0–99). Fixture `tests/fixtures-private/por/amiga-v1.0/camp_display.json`.

**Difference 1 (fixed)**: the Client under the Amiga pages built the rows without the leading space (s64 kept the old
rows for the Amiga as unrun), so 2641 rows of the 300 cases differed (every effect row and blank entry).
`CampScreens.Display` now uses the space under every art. `AmigaCampDisplayProgramTests` (ordinal comparison, labels,
title, position): 0 differences after the fix, 2641 before.

**Difference 2 (fixed)**: the list routine passes its three pens to the menu routine (hunk 19 +0x4DD6: prompt, words,
capitals); it draws every label in its own pen 26 (hunk 13 +0x309C) and the plain rows in 28 (+0x30C0). FS-UAE showed
the names in the peach pen 26; the Client drew Display's labels in DOS colour 11, whose pen is 28 (green). Under the
Amiga pages Display's labels now take colour 13 (pen 26), as every other list's. The test checks it; the Client re-run
after the fix (`--art amiga`, save A, Encamp, Magic, Display) draws the names in the same two colours as FS-UAE.

**Seen in FS-UAE** (disk A's save A, Encamp, Magic, Display): the window, the title, the empty and none rows and the
frame **0 px** against the Client (the parties differ, so the names were compared by pen only). Then Laurann cast
Protection from Evil in camp and Display showed it one column right of the name (first set pixel x 19 against the
name's x 10: column 2), as the oracle. Row 24: the Amiga's Exit unpressed, the Client's pressed gadget (the user's s39
decision, a Client-only addition).

### 2. The end game's pixels at x 312: settled and fixed

Read (hunk 13 +0x26AE–+0x2870): each line is drawn by the string routine hunk 25 +0xC3C at column 1 in pen 28 (pass 1,
then pass 2 one pixel right). The two 38-character lines (second block row 19, third block row 18) end in glyphs with
their last column set, so pass 2 puts two pixels each at x 312, on the frame. Between blocks the box is blanked by hunk
25 +0x197A over cells (1, 17)–(38, 22): a RectFill of x 8–311 only, through the same rastport (hunk 32 +0x24) as the
text. Nothing redraws the frame until the closing redraw hunk 13 +0x5B16 (the screen copy hunk 25 +0x896 between frames
copies only the picture's rows). So the second block's pixels stay through the third block.

FS-UAE (disk A, save B = PROGRAM 8; 30 exact shots): during the second block two pixels at x 312 (Client y 153, 157);
during the third block four (144, 150 of row 18 and still 153, 157 of row 19); none after the closing redraw. The
Client (before the fix) drew the second block's pair while its line stood and only row 18's pair in the third block:
that is the two pixels s68 saw.

**Fix**: `TextWindow.ClearKeepingFrameSpill` (the Amiga sequence's blanking, `HallScreens.EndGameSequence` under the
Amiga end game) keeps the whole strings that ended on column 38 (`TextWindow.FrameSpill`) until the next `Clear` (the
closing redraw); `ExploreScreen.DrawTextWindow` draws their pass-2 pixels right of the box with the new
`TextFont.DrawPassTwoFrom`. After the fix, rows 16–23 over the full width **0 px** against FS-UAE in both blocks (Client
frames from `client_xvfb.sh frames`, FS-UAE `ashot`s). Tests: `HallPlayTests.Amiga_end_game_keeps_a_38_character_lines_frame_pixels_until_its_end`,
`AmigaTextRunTests.A_blanked_whole_string_on_the_last_column_keeps_its_pass_2_pixels_on_the_frame`. Spec: training.md
"End game" (settled), the `[?]` removed. Not an original bug (a display leftover of the program's own order; it is what
the Amiga shows).

### 3. Left Alt on the 3D command line: seen

FS-UAE, disk A's save A on the 3D command line: Insert (mapped to the Amiga's left Alt) lit Stonebeard, then Goldleaf;
left Shift went back to Stonebeard. The Client on the 3D command line (`--art amiga`, after save H's end game): left Alt
twice from the first member gave the second and third, left Shift the second again; the lit bar the same. Spec
combat-menu.md and the `ActionInput.AmigaMemberKeys` comment: the `[?]` removed.

## Fixes (commits on this lane)

- `CampScreens.Display`: the one-space rows under every art; under the Amiga pages the labels in colour 13 (pen 26).
- `TextWindow.ClearKeepingFrameSpill` / `FrameSpill`, `TextFont.DrawPassTwoFrom`, `ExploreScreen.DrawTextWindow`,
  `HallScreens.EndGameSequence`: the end game's frame pixels.
- Tool: `tools/scripts/por_amiga_campdisplay_oracle.py` (new), fixture `amiga-v1.0/camp_display.json`.
- Specs: camp.md "Display" (Amiga), training.md (end game), combat-menu.md (left Alt).

No original bug found; `original-bugs.md` unchanged.

## Tests

New: `AmigaCampDisplayProgramTests.The_Amiga_Display_lists_what_the_Amiga_program_lists` (300 cases),
`HallPlayTests.Amiga_end_game_keeps_a_38_character_lines_frame_pixels_until_its_end`,
`AmigaTextRunTests.A_blanked_whole_string_on_the_last_column_keeps_its_pass_2_pixels_on_the_frame`. `HallPlayTests`
joined the `AmigaViewStatic` collection (its new test sets `AmigaView.On`). Full suites with GOLDBOX_POR_DIR and GOLDBOX_POR_AMIGA_DIR set: Client 636 passed; Core 1339 passed, 3 skipped (the SotSB tests, no GOLDBOX_SOTSB_DIR), 0 failed.

## Questions for the user

None.

## What remains

- Other Amiga clears of the text box (the area script's PRINTCLR, the camp's messages) may leave pass-2 pixels of a
  line ending on column 38 on the frame the same way; only the end game's path was read and modelled.
- Display's Escape on the Amiga did not leave the list in FS-UAE (Return did): the uninitialised-byte quirk the user
  decided not to follow (s61, Escape always leaves); no change.

## Ledger evidence

- Amiga hunk 1 +0x42C6 (camp Display) and +0x426A (its append) → exec: `por_amiga_campdisplay_oracle.py`,
  `AmigaCampDisplayProgramTests`; seen FS-UAE s69.
- Amiga hunk 13 +0x2B76 (list routine): label pen 26 (+0x309C), plain 28 (+0x30C0), the three pens are the menu's
  → read; seen FS-UAE s69 (Display).
- Amiga hunk 13 +0x26AE (end game's text) with hunk 25 +0x197A (box blank) → read; seen FS-UAE s69 (x 312 pixels).
- Amiga left Alt on the 3D command line (hunk 20 +0x629 table → keypad 1) → seen FS-UAE s69.
