# s71 lane M: the Amiga list rows on column 38, the fight page's per-word pace at the same speeds

Scope: PLAN's "[release] s70 M leftovers" (`s70-lane-M.md` "What remains"): (1) the Amiga full-page list rows that
end on column 38 beside the frame column x 312, not modelled `[?]`, and the spill's lifetime against the Client's
other redraw points; (2) the fight page's per-word print pace, compared by rule only in s70, now by frame count with
both machines at the same game speeds. Game texts are described here, never quoted.

## Set-up and method

- **retrore** on the Amiga program (`~/snap/ghidra/common/poramiga10`, README there): the list routine hunk 13
  +0x2B76 and its helpers (+0x3006 page draw, +0x30DE lit row, +0x32A4 unlit row, +0x3404 / +0x34A6 paging and
  stepping), the string routine hunk 25 +0xC3C, the Items page hunk 10 +0x5660, the row builders of every caller
  (hunk 13 +0x3812 naming, hunk 22 +0x531E Buy, hunk 19 +0x07B6 pool / Take, hunk 1 +0x42C6 camp Display, hunk 22
  +0x1D4E spell lists, hunk 25 +0x408E temple, hunk 4 +0x1A4C the script's list); capstone (m68k) for each call's
  window arguments. The Amiga font's glyphs with their last column set were listed from `fonts/poolrad/8`.
- **Real item names**: `gbitem.py items` over every `MON?ITM.DAX` / `ITEM?.DAX` of a v1.3 copy: the longest names are
  the identified two-handed sword +1 +3 vs undead (32 letters, `ITEM3.DAX` block 51) and the magic-user scrolls (30
  and 31 letters identified).
- **Test saves**: new option `--item SLOT:N=TYPE,W2F,W30,W31,PLUS,WEIGHT,VALUE[,P0,P1,P2]` in `por_test_saves.py`
  and `por_amiga_test_saves.py` (any item record for a member). Amiga disk A copy with the code-wheel patch: save B =
  `code:frame-spill --item B:1=38,253,162,38,1,250,3500,0,3,136` (Sarwan carries the sword), save C = the same plus
  `--scroll C:1=15,9*` (and a flagged scroll). DOS saves B (the same item, Thrender Grone) and C / E =
  `money-shop-fight --scroll 5=15,9* --name 5=MELCAR` with $49FC patched to 1 and 9.
- **FS-UAE** 3.2.35 (A500, Kickstart 1.3) through phantasie-remaster's `fsuae_run.sh` / `fsuae_drive.py` on Xvfb
  :231 and :233, sound to `agents_mute`, `zoom = 640x400`, disk B in df1. Exact frames by `ashot` (Amiga pixels at
  the s70 offset (−2, +1)); sequences by x11grab of the window at 50 fps (FFV1), each frame's lit pixel count in the
  box rows 21–22 giving the frame each word appears in.
- **Client**: `client_xvfb.sh` on :232, `--art amiga --amiga <disk A program, intro, fonts + disk B .dax> --sound
  off`, the DOS saves above, the same x11grab.

## Results

| Item | Outcome |
|---|---|
| List routine's page draw and rows (hunk 13 +0x3006, string routine, cut at column 38) | **read** |
| Which lists reach column 38 | **read**: the Items page (the 32-letter sword; 30-letter scroll names with detect magic), camp Display's longest line |
| Items page: a blanked column-38 row's pass-2 pixels at x 312 | **seen** (FS-UAE), **built**, Client 0 px on those pixels |
| Their lifetime (Items page frame redraws) | **read** and **seen** (gone after leaving and entering Items) |
| Paged lists (camp Display): the same on Next / Prev | **built** by the same rule, not seen |
| The lit bar of a full row reaches one cell into the frame and stays | **seen**; **original bug, fixed** (`original-bugs.md`) |
| The explore step's `Text.Clear` against the spill | **checked**: no reachable spill crosses it; no change |
| Per-word pace, both sides at speeds 1 and 9 | **measured**: the program's wait 40 ms per speed step on both; equal, no change |

### 1. The Amiga list rows on column 38

**The routine.** The list routine (hunk 13 +0x2B76, Ghidra `FUN_0002dfc6`; DOS 0x2D669) draws a page at +0x3006:
the cell blank hunk 25 +0x197A of its window (RectFill of x 8·l to 8·(r + 1) − 1), then each node's +0 text from the
window's top through the **string routine** hunk 25 +0xC3C (pen 28, labels 26), which clamps the length to 0x27 −
column, so a row is cut at column 38. (s70 called these "the menu routine's glyphs"; they are the string routine's
whole strings.) The lit row (+0x30DE): leading blanks skipped, a bar in pen 28 from x + 1 to x + 8 · length − 1, rows
y to y + 6, the text in pen 14 at x and pen 15 at x + 1; the row unlit again (+0x32A4) through the string routine.
Paging (+0x3404) draws the page again; stepping (+0x34A6) only moves the highlight.

**Which rows reach column 38.** Every caller but three small windows has right edge 38 (window arguments from the
call sites): the Items page (1, 5)–(38, 22), View's lists (hunk 10 +0x0C3E family, (1, 2)), pool / Take (1, 4), Buy
(1, 4), camp Display (1, 4), the temple (2, 4)–(38, 15), the spell lists (1, 5), the script's list (hunk 4 +0x1ADC,
the script's window). The row builders:
- **Items page**: the naming routine with the ready column: " Yes  " or " No   " (6), the detect mark "* " (2) when
  detect magic is on and the item is magic, the count, each visible word followed by a space or its plural letter.
  So the row reaches column 38 with a name of 32 letters (the identified sword: the row is 39 characters with the
  trailing space, cut to 38, ending on the last letter) or 30 with the detect mark (the identified scrolls).
- **camp Display**: " " + the effect text; the manual's training line is 37 letters, so the row ends on column 38.
- Pool / Take: the name without the ready column, 33 characters at most (column 33). Buy: the name copied over a
  30-cell template with the price right-aligned, a longer name running over the price (column 35 at most for the
  sword). Spell, temple, roster and coin rows are far shorter. The script's lists take the script's texts: not
  surveyed `[?]` (the Client's rule would apply the same if one did).
Of the font's glyphs, all letters but I and J have their last column set (and `# * / \`).

**Lifetime.** The pixels at x 312 go only when the window routine hunk 25 +0x19F4 draws the frame. The Items page
(hunk 10 +0x5660) does that on entry, after Trade (whatever happened), after a Use of a readied usable item (the
scroll test hunk 22 +0x4EBA or power / kind +0x3F / +0x40) and when its flag hunk 32 +0x14E3 is set
(written only by hunk 22 +0x5074, called only from hunk 25 +0x12A8). Ready, Drop, Halve, Join, Sell and Id redraw the
rows only (the list routine's entry with its redraw flag), but a Ready whose item handler prints draws the text
window (1, 17)–(38, 22) through the window routine (START 0x16EC's counterpart, s70), so the frame column of rows
16–23 is drawn again there. Paged lists keep them across Next / Prev until their caller
draws its window again.

**FS-UAE (seen).** Save B, View → Items: the sword's row shows its last letter's pass-2 pixels on the frame column.
With the shield above it unreadied and dropped (Yes), the list is drawn again with the sword one row up, and the old
row keeps three pixels at x 312 (rows 2–4 of the cell) in the row's pass-2 pen. E then I (the page entered again):
the frame column is clean. The lit bar of the sword's row runs one cell into the frame, and when the cursor moves off
it an 8 × 7 block of pen 28 stays on the frame (also gone after entering Items again).

**Client (built).** `TextWindow` gains `KeepsFrameSpill` (an area other than the script box that keeps
`FrameSpill` on its Amiga blanks) and `ListRows` (the list routine's page: the window blanked through `ClearRect`,
then each row as a whole string cut at column 38). Under the Amiga pages the Items page keeps its list cells
(`CombatPage.ListCells`, built in `ItemsPages.Build`) and carries them while the loop only redraws rows:
`TradeContext.ItemsFrameDrawn` (CharacterView's Items loop calls it on entry, after Trade and after a usable Use;
`PartyMenuFlow` drops its cells there; a handler's framed text, `TextOverPageFramed`, drops rows 16–23) and, in a
fight, `CombatChooser` carries them while the Items page is still the page on screen and not after Exit or a usable
Use. `PageChrome.DrawBody` draws the kept pass-2 pixels after the frame and before the rows. Paged lists on
the spell-page layout (`ListPage`, camp Display among them) keep cells per request and blank them on Next / Prev the
same way. Same keys in the Client (Thrender Grone's banded mail dropped, the sword moving up): the three pixels at x
312 equal FS-UAE's; entering Items again leaves the frame clean. DOS draws nothing extra.

**The lit bar (bug).** The lit row's length counts the name's trailing space and is not cut to the window (DOS's
highlight trims both ends), so a full row's bar covers the frame cell and the unlit row, cut at column 38, leaves it
there. Under the s65 rule (display glitches are fixed) the Client keeps the bar inside the window, as DOS; logged in
`original-bugs.md` (Amiga). The row's own pass-2 pixels on x 312 are the font's two passes, kept as before (s69 / s70).

**The explore step's `Text.Clear`.** The explore screen draws the script box's spill only; a spill there comes from a
fixed-cell string on column 38 (the end game's lines, s69 / s70) and no explore-screen text puts one there (the print
ends letters on column 37; the camp's and the area's fixed strings are shorter). So no reachable spill crosses the
step's clear (itself still marked `[?]` for when the original clears the box; not this lane's question). No change.

### 2. The fight page's per-word print pace

Both machines at the same speeds, every word of a text averaged (first glyph of the first word to the first glyph of
the last word, divided by the waits between):

| Text | FS-UAE speed 1 | FS-UAE speed 9 | Client speed 1 | Client speed 9 |
|---|---|---|---|---|
| Items page gone-forever text (11 words) | 3.8 frames / word | 19.9 | 2.0 | 18.0 |
| Scribe warning before it | 3.7 | (not taken: the camp clears the flag) | 2.0 | (same code path) |

The slope is 2.0 frames (40 ms) per speed step on both: the program's Delay(speed · 2 ticks) after every word (hunk
25 +0x1286) is what the Client waits (`TextWindow.AmigaWordDelay`). FS-UAE's extra ~1.8 frames (~36 ms) per word are
the 68000 drawing each glyph in two passes, machine time the Client does not copy (s40 rule); each word appears glyph
by glyph over those frames on the Amiga, at once in the Client. The FS-UAE runs were on the Items page of the
explore and camp View: the same hunk 10 +0x5660 routine the fight's Use / View opens, so the same print and wait;
the Client side was the fight page (`CombatChooser.ConfirmLoseScroll` / `ConfirmDrop`, Melcar's scroll at speed 1,
Phineas's dagger at speed 9). Equal; no change. FS-UAE ran at real time (host load average 6 of 16 cores; the
speed-9 intervals were 19–21 frames).

## Fixes (commits on this lane)

- `TextWindow.KeepsFrameSpill`, `TextWindow.ListRows`; `CombatPage.ListCells`, `ItemsPages.Build(…, listCells)`,
  `PageChrome.DrawBody` (the kept pixels); `TradeContext.ItemsFrameDrawn`, `CharacterView.ProgramItems`,
  `PartyMenuFlow.ItemsFrameDrawn`, `ClientPlayer.ItemsFrame` (wired in `Program`), `CombatChooser` (carry while the
  page is up); `ListPage` (paged lists).
- `original-bugs.md`: the lit list row over the frame (Amiga).
- Tools: `--item` in `por_test_saves.py` and `por_amiga_test_saves.py`.
- Specs: `por-art-formats.md` "Text routines" (the list routine's rows on column 38, replacing the `[?]`; the per-word
  pace at the same speeds).

## Tests

- New: `AmigaTextRunTests.The_fights_items_page_carries_the_kept_frame_pixels_only_within_one_visit`,
  `AmigaTextRunTests.The_items_page_keeps_a_blanked_column_38_row_s_pass_2_pixels_on_the_frame_until_the_frame_is_drawn`,
  `AmigaTextRunTests.A_paged_amiga_list_keeps_a_column_38_row_s_pass_2_pixels_on_the_frame_after_next`.
- Suites (GOLDBOX_POR_DIR and GOLDBOX_POR_AMIGA_DIR set): Core 1342 passed, 3 skipped (the SotSB tests; 1345); Client
  654 passed (654).

## Questions for the user

None. (The lit bar over the frame is treated as an obvious original bug under the s65 rule, as s70's naming bugs; if
the user wants the Amiga's block on the frame reproduced under Amiga art, it would be an option.)

## What remains

- The script's own lists (hunk 4 +0x1ADC: the script's window and texts) were not surveyed for rows on column 38 `[?]`;
  the Client's VMENU path does not keep cells.
- Paged lists' spill (camp Display) built by the same rule, not seen in FS-UAE (needs more than 19 effect rows with
  the manual's training line).
- The Buy list's row for a name over 29 letters runs over its price (hunk 22 +0x531E copies the name into a 30-cell
  template without a bound): read, not compared with the Client.

## Ledger evidence

- Amiga hunk 13 +0x2B76 (list routine), +0x3006 (page), +0x30DE (lit row), +0x32A4 (unlit row) → read; seen FS-UAE s71
  (Items page, the pixels at x 312 and the lit bar).
- Amiga hunk 25 +0xC3C (string routine's clamp to 0x27 − column) → read.
- Amiga hunk 10 +0x5660 (Items page loop: frame on entry, Trade, usable Use, flag hunk 32 +0x14E3) → read; seen FS-UAE
  s71 (frame clean after entering again).
- Amiga hunk 25 +0x1286 (per-word Delay) → seen FS-UAE s71 at speeds 1 and 9 (40 ms per step, ~36 ms machine time).
