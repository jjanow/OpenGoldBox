# Death Knights of Krynn v1.10: art files, wall sets, 3D view, backdrops

Read s231 from the dkok110 project (`tpov_NNNN:off`; DS is paragraph 0x0BCE). The engine side is `DkkPictures` (Core), `PorViewArt.Dkk.cs`,
`PorGame.DkkView.cs`, `DkkView` and `DkkArtImport`. The view is PoR's composer (`view3d.md`) on 256-tile wall sets. EGA only.

**Checked**: 400 made-up maps through the program's own routines (`tools/scripts/dkk_view3d_oracle.py`: 40,221 symbols, 1,446 backdrop
calls, all equal), and two DOSBox-X screens on every one of the view's 7,744 pixels (map 36, set 1: 6,8 E outdoors, 6,9 S indoors).

## 1. Program tables

| What | DS | Value |
|---|---|---|
| Piece start, width, height, column, row | 06C6, 06D0, 06DA, 06E4 (words), 06F8 (words) | PoR's |
| Sky colours | 0696, 16 bytes | 0, 15, 4, 11, 13, 2, 9, 14, twice |
| dx, dy by facing | 4412, 441B | PoR's |
| Tile block first symbol / last symbol | 43FA / 4404, words | 0, 46, 116, 186, 256 / 255, 115, 185, 255, 300 |
| Explore command line | 3421 | a Pascal string of 0x26 characters (Champions' is in its overlay) |

## 2. Wall sets and tiles

- 8X8D wall blocks 1 to 7: a 17-byte header and 256 tiles of 32 bytes. The count byte is **0xFF and means 256** (root:265a takes it as signed,
  -1 as 0x100). `DaxPicture` reads it so only when the data is exactly 256 items long.
- The tile put `tpov_0184:01f5` takes the first block whose last symbol is not below the symbol, so 1 to 255 are always block 0's tiles and
  256 to 300 are block 4's (8X8D1 202, the area map). Symbol 0 is never drawn. See-through colour 13 (block 4: 0).
- WALLDEF blocks are 2,340 bytes (3 x 780). The slot loader `tpov_00f7:0ec5` works out PoR's shift of the wall bytes and never uses it.
- Slots: `dkk-ecl.md` "Wall slots". The scripts load only slot 0. The engine's `LoadWallSet` takes the **program's slot number, 0 to 3**, for this
  game; the four save words are `PorViewArt.DkkWallSlots`.
- GEO blocks: the loader `tpov_00f7:111b` checks the size 0x402 and ignores the first word, which is not 0x0400 here (as Pools of Darkness).

### Which file holds a block

| Kind | File |
|---|---|
| WALLDEF, BACK, 8X8D in slot 0 | by the set: 1 -> 1, 2 -> 4, 3 and 4 -> 2, 5 and 6 -> 3, 7 -> 5 |
| PIC (`tpov_00f2:00a4`) | 3B, 3C, 4E -> 4; 05, 18, 4D, 60 -> 5; 10, 11, 13, 4A, 50 -> 6; 53 -> 7 (hex); else the disk byte DS:98A2 |
| SPRIT | 2, 64, 66, 70 (decimal) -> 4; else the disk byte |
| BIGPIC (`tpov_00f2:0712`), GEO, 8X8D in slots 1 to 4 | the disk byte, 5 -> 1 |
| CPIC | always 1 |
| COMSPR, CHEAD, CBODY, DUNGCOM, WILDCOM, SKYGRND, TITLE | no digit |

SOUND.DAX is never opened. Fonts and small tiles in 8X8D1: 201 font (1 bit), 202 area map (45), 203 (45), 204 the overland marker (1).

## 3. Backdrop, `tpov_00f7:0177`

1. Fills, 11 cells wide from column 2: DS:C06E (sky) 44 rows from y 16; DS:C070 (0) 2 rows from y 60; DS:C071 (8) 42 rows from y 62.
2. Event byte DS:C077 with bit 7 set: BACK of the last wall set loaded (DS:C088). Clear: SKYGRND 2, and when the hour (global 0xC9) is over 13
   also SKYGRND 1 (the night sky, the top 44 rows). All are 88 pixels wide at cell (2, 2), copied without a see-through colour.

The redraw `tpov_00ef:00a6` reads the event byte from the map again and sets DS:C06E from the sky list at $4BFE (event below 0x80) or $4BFD
(the other games have the two cells the other way round). The pictures cover it.

## 4. Area map and overland

- Area map `tpov_00f7:0000` (DS:C072 not 0): an 11 x 11 window clamped to 0..5; square 0x119 + N 1, E 2, S 4, W 8; arrow 0x129 + facing / 2;
  drawn unmasked.
- Overland: BIGPIC 0x70 at cell (1, 1); marker `tpov_00e2:0000` = 8X8D1 block 204, see-through 13, at cell ($4BC3 + 1, $4BC4 + 1).
  The step `tpov_0054:018e` is Champions'.

## 5. Recolours

- CPIC and the party's merged icons: 8 -> 0 on EGA (DS:42DE -> DS:42EE), SotSB's rule. The fight does **not** swap colours 0 and 8: the ground is
  the tiles' own 8, the panel black (DOSBox-X s231, the first fight).
- PIC and SPRIT: 13 -> 0 (DS:06A6 -> DS:06B6).

## 6. Checked with the program, s232

- `tools/scripts/dkk_view3d_oracle.py`, `DkkArtTests.Wall_slots_and_symbol_pictures_match_the_program`: 80 lists of wall-set loads (slot, block, tile
  block) through `tpov_00f7:0ec5`, `tpov_0184:002f` and `tpov_00f7:0e4e`, and the picture symbols 0 to 320 draw (`tpov_0184:01f5`).
- The redraw over a CLEARBOX blank (`ClientPlayer.RestoreView`): the view redraws of Curse `tpov_010d:00ba`, Secret `tpov_0174:0034`, Champions
  `tpov_0102:00ba` and Death Knights `tpov_00ef:00a6` test no "blanked" flag. When they run they draw the whole 88 x 88 view or the big picture,
  so the blank ends; when they do not (leave flag, no redraw flag, outdoors without the big-picture flag) it stays, and the Client does not
  call `RestoreView`. Right for all four as it stands.

Night sky and wall sets against DOSBox-X, s233: one view each, the 88 x 88 view of the program and of the Client with `--art dos`
(saves from `dkk_test_save.py` with `event=`, `wallset=` and `pos=`). All eight: 0 of 7,744 pixels differ. One place per set, so tiles
that view does not show are not covered.

| Script | Set | Place | Hour | Sky |
|---|---|---|---|---|
| 36 | 1 | 3,4 S | 20 | night |
| 48 | 2 | 1,1 W | 9 | indoors |
| 49 | 3 | 1,1 N | 9 | indoors |
| 64 | 4 | 5,5 E | 9 | indoors |
| 64 | 4 | 0,4 E | 22 | night |
| 83 | 5 | 4,4 N | 9 | indoors |
| 82 | 6 | 1,5 W | 9 | day |
| 96 | 7 | 1,2 W | 9 | indoors |

## 7. Not checked

- The area map against a DOSBox-X screen (the program's routines agree).
- Slots 1 to 3 with a set: the walls load, the tiles go into blocks no wall symbol reaches. No shipped script does it.
