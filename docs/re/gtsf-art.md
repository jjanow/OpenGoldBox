# Gateway to the Savage Frontier: DOS art

DOS v1.2, read from `GAME.OVR` (Ghidra project `gtsf12`), s244. Code: `DaxPicture.Planes.cs`, tests `GtsfArtTests`.

## 1. The block

`tpov_0149:0c10` (one picture) and `tpov_011e:0166` (PIC animations) read the header, `tpov_0149:044b` the flag and maps, `tpov_0149:09aa` the pixels in VGA mode.

| Offset | Field |
|---|---|
| 0, 2 | u16 height, u16 width / 8 |
| 4, 6 | i16 x, i16 y |
| 8 | u8 count of items |
| 9 | flag byte, when any of its bits 0xCC is set; else the block is the 16-colour one of every other game (8-byte CGA map here, then packed nibbles) |
| then | bit 0: CGA map, 8 bytes (2 bits a colour); bit 1: EGA map, 16 bytes (4 bits a colour); bit 3: colours 16 to 31, 24 bytes |
| then | the items: bit 2 set, five planes of width / 8 bytes for each row, plane 0 first; clear, packed nibbles |

Flags on the disks: 12, 14 and 15, and 4 in the later frames of an animation. Those are XOR deltas against the first frame and use its colours and maps.
All 538 pictures decode and encode back to the same bytes. `WALLDEF` and the font are as in Curse.

## 2. The colours

Colours 0 to 15 are the EGA ones. Colour 16 + i has red, green and blue in bytes 3i, 3i + 1, 3i + 2 of the 24: low nibbles for colours 16 to 23, high nibbles for 24 to 31
(`tpov_0149:025d`). The upload `tpov_0150:17ce` waits for the retrace and writes nibble x 4 into the 6-bit DAC from colour 18 on, 14 colours. It is skipped when the
colours are the ones loaded last. Colours 16 and 17 are the same two golds, F3C341 and F39241, in every file, and the running game shows them: DOSBox-X, v1.2, title
page 4, has the gold frame in exactly F3C341. So they are loaded once, somewhere not found. (Read wrongly before as "never loaded, black and dark grey".)

The card holds one such set: the last picture drawn decides it. The files are made for that: one set for all combat icons (`CPIC`), three for walls (`8X8D`), one for
heads and bodies but the last few, and one for each encounter picture (`PIC`). The Client keeps the sets of walls, icons and the current picture apart,
so nothing on screen changes colour when a picture appears.

EGA, Tandy and CGA modes map the 32 colours down with the header's maps, or by a rule on the guns (`tpov_0149:010e`) without one. Not used: the module shows the VGA set.

The combat icons' loader (`tpov_0138:0000`) swaps colours 0 and 8 and makes 8 see-through; `ICON` alone also turns 13 into 0 (`:028b`). Under water only
palette entry 8 turns blue (`tpov_012f:0180`, put back by `:01d5`; $4CF7).

## 3. The Amiga's art (imported s246)

`*.TLB` libraries as Curse's, with five planes and 32 colours of 4 bits a gun: the depth of the DOS VGA art. Compared by drawing (each DOS colour against the
pen that stands in its place): PIC 71 of 73 the same, HEAD 20 of 20, BODY 13 of 17 (4 have no DOS block), CPIC 117 of 130, COMSPR 24 of 26, CBODY 128 of 128, BIGPIC 5 of 12 (its
frames are drawn anew). The encounter pictures' own colours differ by rounding only, so "Best" is the DOS art and ART: AMIGA shows the Amiga's.

- **Import** `GtsfAmigaArtImport` (over `CotabAmigaArtImport`'s library reader): the blocks under their DOS names and numbers, the pens moved to the DOS order.
- **Palettes** in the program `h0`, as displacements from A4, 32 words each: fight -$7494; heads and bodies below 50 -$7434, from 50 on -$73D4; 3D view -$7374; overland
  -$7314; BIGPIC 120 and 121 -$7254, 122 -$71F4, 123 -$7194, 124 -$7134, 125 -$70D4, 126 to 131 -$72B4; title -$5E52 (its pages patch single pens).
- **Fight pens** the program sets at the start (`h0:28`): under water (+$99EE) pen 0 blue, 13 magenta; in the wilderness (+$97CC = 0) pen 0 brown, 13 blue; else
  pen 0 $303030, 13 magenta. The Client has one fight palette with the brown at 13 and picks the ground (`CombatArt.AmigaPen0`, `CombatScreen.BlueGround`).
- **Left out, the DOS block is drawn:** PIC 29, BIGPIC 126 and 131, BODY 1, 7, 50, 52, CPIC 149, 161, 178 and bank 6 of 209. `SPRIT.TLB` and `TILES.TLB` have no DOS counterpart.
  Entry 209 of wall sets 15, 30, 31, 36 and the common set's entry 202 are filled with the DOS tiles.
- Seen in the Client: all title pages, the opening, streets of twelve towns, the overland, camp, encounters, and fights in a maze, in the wild and under water; ART switched while playing.

## 4. Walls, the overland and the pictures' files

- **The overland view** `tpov_0123:0ae6` and `:0049`: 11 by 11 squares, left and top = position less 5, kept in 0 to 5. A square shows symbol plane 0 + 0x2E, drawn
  whole; the arrow is 0x100 + facing / 2, see-through.
- **Wide wall sets:** with $4BE7 and $4BE8 both not 0 the loader `tpov_0123:133f` loads one set of 210 tiles in place of three of 70 (`:06a3`, `tpov_0146:013e`). On
  the overland it loads the tile blocks only.
- **Which file:** `tpov_0168:0ae6` tries the name without a digit first, then the one with the current disk's.
- **The small picture in a menu** (`tpov_00fe:2f74`): camp PIC 29, treasure PIC 1. Shop, temple and vault keep the first frame of the script's picture, or its head and body.
- Title `tpov_003d:0085`.
