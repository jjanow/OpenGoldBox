# Pools of Darkness (DOS v1.10): the 3D view in VGA

Status: **read, ported and confirmed** (s176, lane B).
- The composer PoD `tpov_012a:0737` and the area map PoD `tpov_012a:0000` run under unicorn and equal
  `PodView3D.Compose` / `ComposeAreaMap` on 400 random cases (38,687 symbol puts, in order, masked flag included).
- The backdrop PoD `tpov_012a:019d` equals `PodBackdrop.Redraw` on 300 random states (fills, loads, frees, palette
  copies, the picture drawn, DS:C612 / C613 / C615 after).
- **DOSBox-X (VGA) pixel for pixel**: nine frames of map 16 (four facings, the area map, SKYGRND 1–4, BACK1 1):
  0 of 7,744 view pixels differ in each, through the DAC as the program leaves it, from the game folder and from the
  imported module. Recipe and frames: `tests/fixtures-private/pod/dosbox-v1.10/view/README.md`.

Notation: as `pod-art.md` (DS = paragraph 0x9E7; `root:XXXX` linear in the expanded GAME.EXE image; overlay units
`tpov_NNNN:oooo` as in the `pod110` Ghidra project). Ghidra lists a routine's parameters last-pushed first; below
they are in Pascal (push) order. SotSB's view, which PoD's composer equals: `sotsb-view3d.md`.

Code:
- Core: `PodView3D` (composer, area map), `PodSymbolBlocks`, `PodBackdrop`, `VgaPalette`, `VgaDraw`
  (`src/GoldBox.Core/Explore/PodView3D.cs`, `VgaPalette.cs`).
- Data: `PodView.Tables`, `PodViewArt`, `PodViewScreen`, `PodViewImport` (`src/GoldBox.Data/Pod/PodView.cs`);
  `PodProgramImport` writes `rules/view.json` through `PodViewImport.Write`.
- Oracles: `tools/scripts/pod_view3d_oracle.py`, `tools/scripts/pod_backdrop_oracle.py` (fixtures
  `tests/fixtures-private/pod/program-v1.10/view3d.json`, `backdrop.json`). Tests: `PodView3dTests`.

## 1. Summary

PoD's view is SotSB's (and so Curse's and PoR's) composer on VGA art:
- the same 11 × 11 grid of 8 × 8 symbols, the same piece table values, the same draw order and wall accessor;
- one wall-tile block of 256 tiles (8X8D1) instead of five symbol blocks, so the WALLDEF bytes are tile numbers as
  they are (no rebasing);
- the area map numbers its squares 0x100 + wall bits and its arrows 0x110 + facing / 2;
- the backdrop is one 88 × 88 picture: SKYGRND (outdoors, four kinds) or BACK1 (indoors, the wall set's), each
  owning colours 144..175, swapped into the DAC at the end of the view.

## 2. Program tables

| Where | Size | Content | Read by |
|---|---|---|---|
| DS:0D64 / 0D6E / 0D78 | 10 bytes each | piece start, width, height (PoR's values) | piece drawer PoD `tpov_012a:034b` |
| DS:0D82 / 0D96 | 10 words each | piece column, row | Draw3DView PoD `tpov_012a:0737` |
| DS:3EAC / 3EB5 | 9 bytes each | dx / dy by facing 0–8 | `tpov_012a:0737`, the overland step |
| DS:3EA0 | 3 words | first symbol of blocks 0–2: 0, 256, 296 | symbol put PoD `tpov_017e:0157` |
| DS:3EA6 | 3 words | last symbol of blocks 0–2: 255, 275, 307 | `tpov_017e:0157` |
| `tpov_012a:0175` | 32 bytes | Pascal set of global byte 0x39 values: {0, 4} | backdrop PoD `tpov_012a:019d` |
| DS:2F3A | Pascal string | the 3D command line, seven words (walking mode's line: DS:2F63) | explore loop PoD `tpov_0068:0214` (`:0259`, `:0544`) |

The importer writes them as `rules/view.json` (`ViewTablesDocument`): `start` … `row`, `skyColours` empty (PoD
has no sky colour list), `exploreCommands`, and the PoD fields `symbolBases`, `symbolLimits`, `skySet`.

## 3. Wall sets, tiles and the composer

**The wall-set loader PoD `tpov_012a:0fdc(set, slot)`** (read; LOADFILES and the reload after a load pass slot 0,
`pod-ecl.md`):
- WALLDEF1 record `set`; k = size / 780 blocks; k + slot > 4 is fatal. Every PoD record has three blocks (15 walls).
- Block i (1..k) is copied unchanged to the wall buffer (far pointer DS:A9E6) at (slot + i − 1)·780.
- `tpov_017e:004b(set, slot)` loads the tiles; `:0f5f(set)` loads BACK1 block `set` (DS:C616, flags 0, its colours
  kept in DS:C91E, DS:C612 := 1); `root:3acd(DS:D21E, first 0x20, count 0x73)` copies the loaded colours 32..146 to
  the screen copy; DS:D91E := 1 (the screen colours are due: read by the redraw `tpov_010e:0069`, section 4); DS:A9F8 := set,
  **DS:A9FA := slot** (pod-save.md's once-open second argument: it is the wall slot, always 0).

**The tile loader PoD `tpov_017e:004b(block, slot)`** (slot in 0..2, the Pascal set at `tpov_017e:0000`): file
`8x8d1` (slot 0), `8x8d0` (1) or `borders` (2), through the still loader `root:1f82` with see-through colour 13 and
flags 1 into DS:9DA8 + 4·slot. Callers: the wall-set loader (8X8D1 `set`, slot 0); the start-up `tpov_0079:07ae`
(8X8D0 202 into slot 1) and `:07b9` (BORDERS 0 into slot 2); `tpov_006e:27c0` (a load) and the VM writer PoD
`tpov_0055:0766` (a write of $003A below 5): BORDERS block = global byte 0x39, 0 when it is 4. So global byte 0x39
picks the window frame (section 5) as well as the backdrop kind.

**The symbol put PoD `tpov_017e:0157(masked, kind, symbol, row, col)`**: the block is the first k with DS:3EA6[k] ≥
symbol; symbol 0, k ≥ 3 or an empty block draw nothing; the item is symbol − DS:3EA0[k]. Kind 1 draws through
`root:23f4` (masked when bit 0 of `masked` is set: in VGA every pixel but the picture's see-through colour, picture
+ 0x16 = 13; unmasked a plain copy that keeps colour 13), kind 0 through `root:2b1b` (the window frame, section 5).

**Draw3DView PoD `tpov_012a:0737(x, y, facing)`**: with DS:A9F2 ≠ 0 the area map runs instead. Otherwise:
DS:AA08 := 0, the backdrop (section 4), then SotSB's composer step for step (`sotsb-view3d.md` section 4) with
PoD's tables: the wall accessor PoD `tpov_012a:05b9(direction, y, x)` (planes at the far pointer DS:A9EA; off the
map 0 while the running script DS:C580 is 0 or 80, else > 15 → 0 and < 0 → 15) and the range test PoD
`tpov_012a:0459`; the piece drawer PoD `tpov_012a:034b(piece, type, row, col)` reads (type − 1)·156 + start and
puts each non-zero byte masked (`tpov_017e:0157(1, 1, …)`). Then the screen flush `root:2d2d` and the palette step
(section 4).

**The area map PoD `tpov_012a:0000(x, y, facing)`**: the window's left / top square clamped to 0..5; per square
0x100, + 1 (N wall), + 2 (E), + 4 (S), + 8 (W); then the arrow 0x110 + facing / 2 at the party's square; all
unmasked (`tpov_017e:0157(0, 1, …)`); then the flush. Symbols 0x100..0x113 are items 0..19 of 8X8D0 202.

## 4. The backdrop (PoD `tpov_012a:019d`) and its colours

1. Three fills `root:3727` of 11 cells from column 2: DS:A9EE over 44 rows from y 16, DS:A9F0 over 2 rows from y 60,
   DS:A9F1 over 42 rows from y 62. The cells are set only by `tpov_012a:0156`, called once at start-up (`root:0271`)
   with their own values: 0 in v1.10 (BSS). The picture covers them.
2. Event byte DS:A9F7 bit 7 clear (outdoors): DS:C614 := DS:C615; the kind is 1; with global byte 0x39 in the set
   {0, 4}, global byte 7 ≥ 14 makes it 2, else a non-zero global byte 0x3A makes it 3; outside the set it is 4.
   A new kind: free DS:C61A, load SKYGRND block kind (see-through 13, flags 0), keep its colours
   (`root:3acd(DS:C61E, first 0x90, count 0x20)`), DS:C613 := 1. Then, when DS:C613 ≠ 0: DS:C612 := 1, DS:C613 := 0.
   Draw DS:C61A at cell (2, 2) unmasked (`root:24f0(…, 0, 0, 2, 2)`).
3. Bit 7 set (indoors): load BACK1 DS:A9F8 when DS:C616 is empty (`:0f5f`); draw DS:C616 at (2, 2) unmasked; when
   DS:C613 = 0: DS:C612 := 1, DS:C613 := 1.
4. At the end of Draw3DView, when DS:C612 ≠ 0: `root:3b54` loads colours 144..175 into the DAC from DS:C91E
   (C613 set) or DS:C61E, `root:3b11` copies them into DS:D21E, DS:C612 := 0.

What the kinds mean (global bytes 7, 0x39, 0x3A) was not read (presentation, s193); the DOSBox-X frames show 1 a day sky, 2 a
night sky with stars (byte 7 = 14), 3 dark clouds, 4 a red sky (with BORDERS 1's frame).

**Palette buffers** (callers found by the far-call bytes; first / count as pushed):

| Buffer | Holds | Filled by | Pushed to the DAC by |
|---|---|---|---|
| DS:D51E | the loader's shadow: every still / animation load writes its colours there (`root:1ce9`) | every load | `root:3b54(D51E, …)`: the title (`tpov_003d`), start-up 0..15 (`tpov_0079:026d`), BORDERS 16..31 (`tpov_0055:08ba`, `tpov_006e:2809`, `tpov_0079:07dc`), COMSPR 64..95 (`tpov_0075:3d65`), pictures (`tpov_0111:0b9f`) |
| DS:D21E | the 3D screen's colours | 0..15 / 16..31 (start-up, BORDERS loads), 32..146 (wall set), 144..175 (`root:3b11` at the end of the view) | `root:3b54(D21E, 0x20, count 0x94)` in the redraw PoD `tpov_010e:007d` (colours 32..179); 16 colours from 0x10 at `root:017f` / `:01ce` |
| DS:CC1E | the encounter picture's (PIC 32..255, SPRIT 176..255) | `tpov_0111:092c` / `:0951` / `:0b8d` / `:0c87` | `tpov_0111:0262` / `:0276` / `:093e` / `:0963` / `:0b44`; the colour cycling `tpov_0111:0bd8` (`:0c9d`) |
| DS:CF1E | combat's | `tpov_0065:1ca0`, `tpov_0079:024b`, `tpov_013e:00e6` / `:03bf` | `tpov_0065:1dad` |
| DS:C61E / C91E | SKYGRND's / BACK1's 144..175 | section 4 | the end of Draw3DView |

So the 3D screen's DAC is DS:D21E, and a picture over it changes 32..255 until the redraw PoD `tpov_010e:0000` puts
32..179 back: in 3D (DS:880C = 4) it runs Draw3DView and then, when DS:D91E ≠ 0, `root:3b54(D21E, first 0x20, count
0x94)` and DS:D91E := 0 (`:0069`–`:0082`). DS:D91E is set by the wall-set loader (`tpov_012a:10f1`) and around the
PICTURE paths (`tpov_0040:07ea`, `:084a`, `:0897`, `:08bf`, `:121b`, `tpov_0055:04a6`, `:055c`, `tpov_00ec:2f6e`,
`:2ffa`). Checked as one sequence against DOSBox-X (`PodPictureTests.The_view_after_the_picture_gets_its_colours_back`,
section 7): the welcome picture with its colours, then the view with its own again (`PodViewScreen.Redraw`,
`ShowPictureColours`).

## 5. The window frame and CLEARBOX

- **A run** PoD `tpov_017e:02e6(col1, row1, col2, row2, start, end)` with PoD `tpov_017e:0246`: horizontal when row1 =
  row2 (columns from the lower to the higher, signed bytes), else vertical; n = cells. Pieces: `start` at the first
  cell, the middle piece (4 across, 5 down) while the count left is above 2, one more middle at 2, `end` at 1: a run
  of n ≥ 3 is start, n − 2 middles, end (n = 2: start and a middle; n = 1: start and a middle one cell on). Each piece
  is the symbol put `tpov_017e:0157(0, 0, 296 + piece, row, col)` (kind 0: a plain copy of BORDERS item `piece` at
  pixel (8·col, 8·row), without the 8-pixel origin of the view's tiles).
- **The lists** PoD `root:1420`: 6-byte runs (col1, row1, col2, row2, start, end) up to 0xFE, at DS:0DAA (the outer
  frame: four runs, corners 0–3), DS:0DC4 (the 3D view's box, cells 2..14, and the column-16 divider), DS:0DE4 (a
  frame with a row-22 bottom and a column-22 divider).
- **The layouts:** PoD `root:14e6` the outer frame; `root:14f4` CLEARBOX (0, 0, 38, 22) then the outer frame;
  `root:1557` CLEARBOX (1, 1, 38, 22), the outer frame, the row-16 divider `root:1519` = run (0, 16, 39, 16, 9, 7),
  text window DS:9D97–9D9A := (1, 17, 38, 22); `root:153b` = `root:1557` + the list DS:0DC4 (the 3D screen);
  `root:159b` CLEARBOX (1, 1, 38, 21), the list DS:0DE4, CLEARBOX (0, 23, 39, 23), text window (23, 1, 23, 21).
- **CLEARBOX** PoD `root:1637(x1, y1, x2, y2)` in VGA: screen bytes of cells x1..x2, pixel rows 8·y1..8·(y2 + 1) − 1
  set to 0 (it waits for the vertical retrace first, `root:1c30` / `root:1c3f`: machine timing, rule (b)).
- The BORDERS block is global byte 0x39 (0 when 4), section 3; its colours are 16..31.
- Oracle `pod_frame_oracle.py`: 200 random runs and the five layouts (puts in order, CLEARBOXes, text window) equal
  `PodFrame` (`PodFrameTests.The_frames_are_the_programs`); the 3D screen's frame (layout `root:153b`) with BORDERS 0
  and 1 equals DOSBox-X in every frame cell (`The_frame_matches_dosbox`).

## 6. Evidence

- `PodView3dTests.The_composer_draws_what_the_program_draws`: 400 cases, scripts 0 / 80 / 1 / 17 / 48, edge squares,
  50 area-map cases.
- `The_backdrop_chooses_what_the_program_chooses`: 300 random states.
- `The_view_matches_dosbox`: nine DOSBox-X frames, each 0 of 7,744 pixels different (a wrong facing differs in more
  than 500, the area map's arrow in more than 4: the comparison sees a wrong view).
- `The_module_draws_the_same_view`: the same through `goldbox-import pod`'s module.

## 7. Encounter pictures (part)

- Slot A's welcome (script 16's PICTURE) is PIC 148: its base frame drawn as it is at (24, 24), 88 × 88, through a DAC
  holding the block's colours 32..255 (the loader's DS:CC1E, pushed by `tpov_0111:0276`) and the EGA colours 0..15,
  equals DOSBox-X in three frames 0.7 s apart (0 of 7,744 pixels; PIC 148 is a still: one frame, so no playback is
  checked). After Return the view is drawn with the 3D screen's colours again (0 differ):
  `PodPictureTests`, frames `welcome_*`.
- **Colour cycling.** PoD `tpov_0111:0000(id)` sets DS:AA08 := 1 and copies the 12-byte entry DS:0CB0 + 12k to DS:AA09
  for ids 7, 0x80, 0x85, 0x88, 0x89, 0x8B, 0x8E, 0x95 (k = 0..7) and 0xF0..0xF6 (k = 8..14); else DS:AA08 := 0. An
  entry is four ranges (first, count, rate); count 0 is unused. The wait loop PoD `tpov_0108:1240`..`:1309` turns
  range i when its rate is not 0 and the time since its last turn (root `539d`: DOS GetTime as hundredths of a second
  since midnight, read s176) exceeds the rate, or 5 × the rate while DS:92C0 = 2 (a song loaded and playing,
  `sound.md` section 11.3; the test at `tpov_0108:1229`, the multiply `:1269`..`:126d`). Why (read s187): the music
  driver's function 0 (block 0 CS:02F0) sets PIT channel 0 to divisor 4000h (72.8 Hz) and hooks INT 1Ch (CS:2BA9: the
  sequencer and the old 1Ch every second tick); the BIOS's INT 8 still counts every tick, so DOS's clock runs 4 × fast
  until function 3 (CS:031D) writes divisor 0 back, which is exactly while DS:92C0 = 2. The × 5 is the program's
  compensation, a little over: in real time a range turns every 1.25 × its rate while a song is loaded. A machine
  artifact (rule (b)): the Client's clock is real time and every range turns at its rate. PoD `tpov_0111:0bd8(i)`
  rotates the range in the picture's colours DS:CC1E by one entry upwards (the last to the first; through the shadow
  DS:D51E), and loads it into the DAC. Oracle `pod_colour_cycle_oracle.py`: all 256 ids and 200 random rotations equal
  `PodColourCycling` (`The_colour_cycling_is_the_programs`).
- Sprites (`PodSprite`; checked against DOSBox-X s176, `pod-art.md` section 9): after composing, `tpov_0111:07fa` swaps colours 0 and 13
  over the 0x1E40 bytes (13 becomes the see-through key); the renderer `tpov_0111:0a91(n)` draws sprite frame n − 1
  (n = 1..3, else a fatal message) at cell (2, 2) masked, then the flush.
- Frame timing (DS:AA16, tenths of a second) and playback: `pod-art.md` section 9 (`PodPictureAnimation`, DOSBox-X).
- Not ported: the loader `tpov_0111:01f1` beyond the decode (`pod-art.md` section 3), `:00a8`,
  `:096e` (frees), `:0b1c` / `:0baf` (the big picture).

## Open (presentation, not chased: s193)

- Global byte 7 is the clock's hour (the fourth clock byte, carry limit 24; `pod-camp.md` section 2): the stars from
  hour 14 on as the program tests it (`< 0x0E`). Global byte 0x39 ($003A) is the region's art set: a script write
  below 5 reloads the frame (BORDERS 0x39, 0 for 4) and the backdrop (`pod-ecl.md` $003A, `tpov_0055:0766`). Global
  byte 0x3A ($003B): only read here (clouds when non-zero); who sets it not traced (presentation, s193).
