# Secret of the Silver Blades (DOS v1.30): the 3D view

Status: **read and ported** (s155).
- The composer runs under unicorn and matches `View3D` on 400 random cases (38,935 symbols).
- The tables, wall sets, tiles, font and sky pictures load from SotSB's own files.
- The backdrop and the whole picture: **checked against DOSBox-X (s156)**. Recipe: `sotsb_dosbox_game.py` copy (EGA,
  10000 cycles) with the fixture saves; `sotsb_test_save.py SAVE B H --script 34 --disk 1 --pos 7,7,0` (set 7 with
  set 19 in slot 3, a corridor under a blue sky with clouds) and `B I --script 80 --disk 3 --pos 7,7,0 --no-walls`
  with the save's wall slot 0 set to 13 (bytes 5128–5131 = `0d 00 01 00`: set 13, a wall row under a white sky);
  boot keys as `tests/fixtures-private/sotsb/dosbox-v1.3/README.md`; the Client on the same files (`--module` of
  `goldbox-import sotsb`, `--unplayable --save FILE --scale 2`). The view's 88 × 88 pixels at (24, 24), mapped to
  EGA indices: **0 of 7,744 differ** for both. (A save with no wall set in slot 0 reads no map; the program then
  draws the backdrop over its old map buffer, the Client draws "NO VIEW": a test-save artifact, no real save
  has slot 0 empty.) The frame around the view is still Curse's in the Client (not this item).

Notation: as `sotsb-party.md`. "OVR 0xNNNN" is a `GAME.OVR` file offset, `tpov_NNNN:oooo` the `sotsb13` project's
unit address, "DS:NNNN" the data segment (paragraph 0x0DE2, image offset 0xDE20 + NNNN). Ghidra lists a routine's
parameters in reverse push order; calls below are in Ghidra's order. PoR's view: `view3d.md`. Curse's backdrop:
`cotab-program-tables.md` section 4b.

Code:
- `SotsbProgram.ViewTables`, `SotsbGameDirectory.ViewTables`, `SotsbProgramImport` (writes `rules/view.json`).
- `PorViewArt.Load` / `FontFile` (wall slots, tiles, font).
- `PorGame.DrawView` / `UsesSkyPictures` (the SKY backdrop for SotSB as for Curse).
- Oracle: `tools/scripts/sotsb_view3d_oracle.py`. Tests: `SotsbView3dTests`, `SotsbImporterTests`.

## 1. Summary

SotSB's 3D view is Curse's, which is PoR's, with these differences:
- the tables sit at other DS offsets;
- START.EXE is EXEPACKed over the tables;
- the font is in `8X8D5`;
- no wall-tile block 1 exists.

Nothing in the composer, the piece drawer, the area map, the wall-set rebasing or the symbol numbering differs.

The backlog's "no view table found in START.EXE" was a search of the packed file. In the expanded image, PoR's
structure search (`PorStartExe.FindLayout`) finds the table exactly once.

## 2. Program tables (expanded START.EXE image)

| DS | Size | Content | Read by |
|---|---|---|---|
| 0AA8 | 16 bytes | Sky colour list: the same 16 EGA colours as Curse's DS:0A8A, 48 bytes before the piece table (PoR's sits 102 bytes before, Curse's 80) | redraw `tpov_0174:0034`: DS:89D2 = DS:0AA8[area word 0x1FA] (event byte < 0x80) or [0x1FC] |
| 0AD8 | 10 bytes | Piece start in the 156-byte wall record | piece drawer `tpov_017e:0429` |
| 0AE2 | 10 bytes | Piece width in cells | `tpov_017e:0429` |
| 0AEC | 10 bytes | Piece height in cells | `tpov_017e:0429` |
| 0AF6 | 10 words | Piece column | Draw3DView `tpov_017e:0815` |
| 0B0A | 10 words | Piece row | `tpov_017e:0815` |
| 1A7C | 5 words | First symbol of blocks 0–4: 1, 46, 116, 186, 256 (PoR's) | wall-set loader `tpov_017e:101b` (delta = DS:1A7C[slot] − DS:1A7E) |
| 1A86 | byte | Rebasing threshold 45 (PoR's) | `tpov_017e:101b` |
| 1A90 / 1A99 | 9 bytes each | dx / dy by facing 0–8 | `tpov_017e:0815`, movement |

The piece table's values equal Curse's and PoR's, value for value (`The_view_tables_are_curses`). The importer writes
all of this as `rules/view.json`, Curse's document (`ViewTablesDocument`): `start`, `width`, `height`, `column`,
`row`, `skyColours` and `exploreCommands`.

**Command line.** The 3D area's command line is a Pascal string of seven words in GAME.OVR at 0x198E2
(`tpov_00d6:088e`). The explore loop `tpov_00d6:08c3` pushes it at OVR 0x1995E (`mov di,088e / push cs / push di`).

PoR's structure search does not work here:
- SotSB has no overland line after the 3D line in the image.
- Run on the image, the search takes an item name instead.

So `SotsbProgram.ExploreCommandLine` reads the string at its fixed v1.3 offset, as the text catalogue does. On
another overlay it gives null.

## 3. Wall sets and tiles

**The loader `tpov_017e:101b`** (OVR 0x4077E, called with set and slot) is Curse's `tpov_0116:1025`:
- It reads WALLDEF<DS:7420> record `set`.
- The record must exist and its k = size / 780 blocks must fit from the slot (slot + k ≤ 4). Otherwise the program
  stops with a fatal error.
- Bytes ≥ DS:1A86 get DS:1A7C[slot] − DS:1A7E added; every block uses the first slot's delta.
- For each block: the slot's cache words become 0xFFFF, then the tile block goes in through `tpov_020c:004d(slot,
  tile)`. The tile is `set` for a one-block record, and `set·10 + f` for block f of a k-block record.
- Last, the first slot's cache words DS:89DC + 4·slot become (set, slot): the set as is, not 10 → 0
  (`StoresTenAsZero = false`, as Curse).
- (Unreachable, G9 s160.) PoR counts set 0 as 10 for the tile number. SotSB's code multiplies the set as it is, so set 0 would read
  tiles f. SotSB has no WALLDEF block 0 and no LOADPIECES 127 in slot 1, so this is never reached;
  `PorViewArt.LoadWallSet` keeps PoR's rule.

**The tile-block loader `tpov_020c:004d`** (OVR 0x43D5D), called with symbol block and DAX id, is PoR's 0x32270:
- It reads 8X8D<disk> with see-through colour 13 and a mask.
- Disk 5 is read as disk 1.
- It is fatal when the block is missing.

The start-up `tpov_00a1:0027` loads block 202 (area map) into symbol block 4 and block 203 (common tiles) into
symbol block 0, as PoR does.

**SotSB's blocks.**

| File | Blocks |
|---|---|
| WALLDEF1 | 7 (2 blocks), 10 (2), 19 (1), 21 (3) |
| WALLDEF2 | 1 (2), 6 (1), 9 (1), 15 (2) |
| WALLDEF3 | 3 (3), 13 (2) |
| 8X8D1 | 202, 203, 19, 71/72, 101/102, 211–213 |
| 8X8D2 | 6, 9, 11/12, 151/152 |
| 8X8D3 | 31–33, 131/132 |
| 8X8D5 | 201 only |

- Every wall-tile block is 2,257 bytes (70 tiles). Block 203 holds 45 tiles, as in PoR and Curse.
- Block 202 is larger than Curse's (3,249 bytes against 1,297; display, G9 s160) (only the first 20 symbols, the arrows and
  squares, are drawn: rule (b), the rest of the block is never drawn).
- No block 1 exists, because set 1 is a two-block record. `PorViewArt.Load` therefore sizes the wall slots from the
  lowest one-picture 8X8D block under 201: block 6 here, block 1 in PoR and Curse.
- The resulting bases equal DS:1A7C (`The_symbol_bases_follow_from_the_tile_counts`).

**Cross-slot symbols.** The second block of sets 7, 13 and 15 uses symbols 186–255. Sets 7 and 13 use the same
twelve symbols, the same number of times each; their bytes differ. Those symbols belong to slot 3's tiles:
- Script 34 loads set 7 with set 19 in slot 3 (7, 8, 19). Scripts 64–68 load set 15 with set 9 in slot 3
  (15, 16, 9).
- Script 32 (7, 8, 127) and the disk-3 scripts (13, 14, 127) name sets that do not exist (8, 14, 16 and 2 for 1,
  2, 127; 11 for 10, 11, 19). The program would stop on them. The two-flag rule of `DoLoadPiecesSotsb` ($4BE7 /
  $4BE8 set, $4BE9 = 0) skips slot 2 and empties slot 3 on 127. That those flags are set there is inferred, not
  checked in the scripts (rule (b): the VM runs the scripts with the program's rule, so the Client takes whatever
  branch the program takes; G9 s160).
- An emptied slot keeps its tiles, so those walls draw whatever tiles slot 3 last received. For set 13 this is set
  3's third block (8X8D3 33) when coming from scripts 80 / 82 (read, not walked in DOSBox-X: `PorViewArt` keeps an emptied slot's tiles as the program does; display, G9 s160).
- `PorViewArt` behaves the same way: an emptied slot keeps its tiles.

**The font.** Block 201 is opened by name from `8X8D5` (START image 0x557A; survey section 1), and `PorViewArt.FontFile`
picks that file for SotSB. The module keeps block 201 as a data block under `8X8D5`.

## 4. The composer (Draw3DView `tpov_017e:0815`, area map `tpov_017e:0000`)

**Draw3DView** is called with facing, y and x (the party square DS:89D7 x, DS:89D8 y, facing DS:89D9). It is
`View3D.Compose` step for step:
- the far fronts with corner piece 9;
- the far sides with the one-column step;
- the middle and near rows.

The wall accessor `tpov_017e:0697` is called with direction, y and x:
- It reads the map at the far pointer DS:89CE: plane 0 for N / E, plane 1 for S / W.
- An off-map coordinate gives 0 while the running script DS:A4C2 is 0 or 80. Otherwise > 15 becomes 0 and < 0
  becomes 15: `AreaMap.Bounded`, not a modulo.

The piece drawer `tpov_017e:0429` is called with piece, wall type, row and column:
- It walks rows, then columns, over the piece's cells, clipped to 0..10.
- It skips symbol 0.
- It puts the rest masked with `tpov_020c:01c4(1, 1, symbol, row + 2, col + 2)`, reading the wall buffer at the far
  pointer DS:89CA, (type − 1)·156 + start.

When DS:89D6 ≠ 0, the A command's area map runs instead (`tpov_017e:0000`, `View3D.ComposeAreaMap`):
- The window is clamped to 0..5.
- Square symbols are 0x104 + N/E/S/W bits, and the arrow is 0x100 + facing / 2.
- It draws unmasked (flag 0).

**Oracle.** `sotsb_view3d_oracle.py` runs `tpov_017e:0815` on 400 made-up maps and wall buffers. The cases cover
scripts 0, 80 and three wrapping ones, edge squares and 50 area-map cases. The traps:
- the backdrop `tpov_017e:017b` and the screen flush root 3cc4 return at once;
- every put is recorded.

`The_composer_draws_what_the_program_draws`: every put, in order, equals `View3D`'s list with SotSB's tables,
including the masked flag. Byte parameters are pushed as words with AH undefined, so only their low byte counts.

## 5. The redraw and the backdrop

**The redraw `tpov_0174:0034`** (Curse `tpov_010d:00ba`):
- Everything runs only while DS:67F5 = 0 (the leave flag: `EclAreaLoopRules.RedrawSkippedOnLeaveArea`, `sotsb-party.md` section 4a; G9 s160).
- It draws only when area word 0x1CC or 0x270 is ≠ 0: the area pointer DS:67C6 is the globals area $4B00, so these
  are **$4BE6 and $4C38** (s156; +0x1FA / 0x1FC are the sky cells $4BFD / $4BFE, +0x1F6 $4BFB, +0x3FA $4CFD).
  `EclAreaLoopRules.SecondViewFlag` = $4C38 (`AreaLoop.Draws3D`, `SotsbViewRedrawTests`). $4C38 is also the EXIT
  guard (`ProgramExitGuardCell`) and the start menu's frame test (`sotsb-save.md` section 4); what the scripts mean by it is
  not read (a name only: the engine tests it as the program does, G9 s160). With both 0 and DS:8DB6 set, `tpov_0178:0910` runs instead (DS:8DB6 is cleared when DS:8A52 = 9
  and after each redraw; the big picture: display, G9 s160).
- It stores DS:89DB = the event byte of the party's square and DS:89D2 = the sky colour (section 2).
- CGA (DS:6816 = 0):
  - with DS:A4CB = 0, the ground DS:89D5 = 8;
  - otherwise horizon 1 DS:89D3 comes from `tpov_0174:0000(DS:8F4D)`, DS:89D4 = DS:89D5 = 3, and they are stored
    through `tpov_017e:015a`.
  - This branch differs from Curse's (DS:8B81, two maps) and is not ported. The Client has no CGA mode (not play, G9 s160).
- It clears DS:89D6 (back from the area map) when area word 0x1F6 ≠ 0 or word 0x3FA ≠ 0xFF (ported: `AreaLoop.AreaMapKept`, G9 s160).
- Last, it calls Draw3DView.

**The backdrop `tpov_017e:017b`.** In EGA / Tandy (DS:6816 ≠ 0):
- It fills the sky DS:89D2 for 44 rows from y 16, DS:89D4 for 2 rows from y 60 and DS:89D5 for 42 rows from y 62.
- Then, on a square with event byte < 0x80 and sky colour 0x0B, it draws the sun DS:89EC by the hour (area word
  0x192) and the facing DS:89D9. This uses Curse's table (`cotab-program-tables.md` section 4b, `CotabBackdrop`): facing
  east hours 1–5, south 3–5 and 13–15, west 13–18, the same (row, column) formulas.
- It draws the clouds DS:89E8 at (2, 2) facing north, and always the ground DS:89F0 at (7, 2), all masked.

**The sky pictures.** The start-up `tpov_00a1:0027` loads them (OVR 0x10910–0x10990), only when DS:6816 ≠ 0, through
the root picture loader with see-through colour 13:

| Cell | SKY block | Content |
|---|---|---|
| DS:89E8 | 250 | clouds |
| DS:89EC | 251 | sun |
| DS:89F0 | 252 | ground |

This matches Curse's DS:723A / 723E / 7242. On EGA the redraw does not set DS:89D4 / 89D5; SKY 252, drawn on every
backdrop at (7, 2), covers those bands as in Curse (settled by the s156 DOSBox-X comparison of the whole picture,
section 1).

## 6. What the Client needs (module keys)

- **`rules/view.json`** (`GameModule.ViewTables()` → `PorViewTables`): the piece layout, `skyColours` (DS:0AA8) and
  `exploreCommands` (seven words).
- **`art/dos` blocks:**
  - `8x8d1` 202 / 203 (start-up symbol blocks 4 / 0);
  - the wall tiles in `8x8d1–3` (id i, or i·10 + f);
  - `walldef1–3` (data blocks);
  - `8x8d5` 201 (font, data block; `PorViewArt.FontFile`);
  - `sky` 250 / 251 / 252.
- **`PorViewArt.Load(module)` works for SotSB** (`SotsbImporterTests`), and the host's `LoadSotsbSave` /
  `SotsbNewGame` already drive its `WallCache` and `LoadWallSet`.
- **The backdrop is Curse's.** The Client draws the view through `PorGame.DrawView` (`ExploreScreen`).
  `UsesSkyPictures` now takes the SKY-picture branch for SotSB as for Curse:
  - the sky index comes from `EclMemory.SkyCell` ($4BFD / $4BFE: the globals start $4B00 + 0xFD) and the map's
    event byte;
  - the pictures are `CotabBackdrop.Pictures(video 1, sky, event, facing, hour $4BC9)`;
  - Curse's sky latch (`LatchSky`) applies to SotSB too (read s173, sotsb13; ported s173): `tpov_0174:0034` stores
    the sky DS:89D2 from $4BFD / $4BFE and the square's event byte on each redraw with the 3D view up, and the backdrop
    `tpov_017e:017b` fills from DS:89D2, so a store into the cells shows only at the next redraw
    (`SotsbPictures.LatchSky`, from `AreaLoop.Redraw` and `SotsbPictures.ViewRedraw`; test `SotsbSkyLatchTests`).
- **What a frame needs:**
  - the party square and facing from DS:89D7–89D9 (`EclMemory.Position`);
  - `AreaMap.Bounded` from `NoWrapOffMap` (scripts 0, 80);
  - the redraw's 0x1CC / 0x270 test ($4BE6 / $4C38, done s156).
- **Still open for the Playable gate (not this lane):**
  - the loader's recalculations (`tpov_0151:2141`, `tpov_0164:0366`);
  - the Client's SotSB path (front end, screens);
  - `GameModule.Playable` (still false for SotSB).
