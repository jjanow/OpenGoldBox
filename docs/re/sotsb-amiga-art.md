# Secret of the Silver Blades Amiga v1.0: art libraries (what differs from Curse's)

Status 2026-12-10 (s160, PLAN step 2 G8). Read from the two disks of SotSB Amiga v1.0 (SPS 0983, derived ADFs; disk 1
`DISK1/`, disk 2 `DISK2/`; `tools/scripts/test_data.sh` unpacks both into `GOLDBOX_SOTSB_AMIGA_DIR`) and the program
`Secret` on disk 1 (3 hunks, h0 code 312,208 bytes, h1 data, h2 bss; A4 small data = h1 + 0x7FFE, set by `h0:49502`;
every call `jsr d16(a4)` through a `jmp abs.l` stub table in h1, as Curse's). Ghidra: `~/snap/ghidra/common/sotsbamiga10`
(`h0:XXXX` = hunk 0 offset; flat = h0 + 0x10000); its routines were found by Curse's byte patterns and read with
capstone, as Curse's were.

**It is Curse's format** (`cotab-amiga-art.md`): the GLIB container, the TILE header and kinds 0–3 and 8, the index of
DOS block ids, the game palette in the same EGA order. The readers are Curse's (`CotabAmigaLibrary`,
`CotabAmigaTile`, `CotabAmigaArt`, `goldbox-tools cotab-amiga-art DIR OUT`); the differences below are handled in
them and in `CotabAmigaArtImport`'s SotSB profile (`CotabAmigaArtImport.Sotsb`). Every entry of every library decodes:
13 libraries, 2,072 tiles (2,025 pictures, 47 palettes). Tests: `tests/GoldBox.Core.Tests/SotsbAmigaArtTests.cs`.

## 1. Compression 5: LZ77 (new)

The unpacker `h0:417a4` (Curse's `h0:3d1b6`; called from the library load `h0:41902`, Curse's `h0:3d2ca`) dispatches on
the compression byte through a table at `h0:418b8`: 1 PackBits (via A4 −0x7626), 2 the table code `h0:45086` (table A4
−0x30BA), 3 Curse's LZW (`h0:41baa`, dictionary `h0:41b3c`), 4 the table code with tables built by `h0:41754`, and
**5 `h0:4178e` → `h0:454f2`**, the only one used on the disks: `ALWAYS.TLB` and `TITLE.TLB` at the top level and every
nested library of 8X8D (both disks), BIGPIC, PIC and SPRIT. Layout as Curse's LZW: the 16-byte header, a u16 at +16
(slack for the in-place move), the stream from +18; the output replaces everything after the header.

`h0:454f2`(source, destination) runs until an end token and returns the source position; `h0:417a4` calls it once per
0x2000-byte output chunk, the source carrying on (a chunk's last copy may run past the chunk; the next chunk
overwrites it). Tokens (t the first byte):

| t | more bytes | meaning |
|---|---|---|
| `0ooooooo` | b | `(b >> 3) & 3` literals, then copy `(b & 7) + 3` bytes from distance `((b >> 5) << 7 | t) + 1` |
| `10oooooo` | b1, b2 | `b2 & 3` literals, then copy `(b1 & 0x1F) + 3` bytes from distance `((b2 >> 2) << 9 | (b1 >> 5) << 6 | t & 0x3F) + 1` |
| `1100nnnn` | | `4 (n + 1)` literals |
| `1101nnnn` | | `n` literals |
| `111xxxxx` | | end of the chunk |

Ported: `CotabAmigaLibrary.Lz`.

## 2. Palettes

- **The game palette** is `ALWAYS.TLB` entry 0, the only palette in it (Curse's has a second one, 87, for fights). Its
  EGA order is Curse's: Amiga index i shows EGA `0 15 4 12 14 10 9 1 8 7 13 6 2 3 5 11`.
- **No fight palette.** The palette setter `h0:401b2` (Curse's `h0:3bf62`; the only routine that checks for kind 8,
  through the stub A4 −0x7746) is called three times, each with library slot 0 and entry 0 (`h0:1ca32`, `h0:1ca6c` and
  start-up `h0:1d72e`, after `always` is loaded). A fight keeps the game palette. With bit 6 of the mode it takes a
  0x300-byte palette instead (`h0:43db2`); no entry on the disks has it.
- **A picture's own palette (new).** Every PIC and BIGPIC nested library starts with a palette entry (mode 8, 16
  colours), then the picture. The picture display `h0:2fb66` draws the picture (tile 1, at text column 1, row 1,
  through `h0:1c860`) and calls `h0:1c8ea`(the picture's library), which copies that library's entry 0 colours to A4
  −0x3770 and marks the palette changed; `h0:1c954` (38 callers) then builds the screen palette from the game palette
  with **only pens 3, 10, 11, 12 and 14** taken from the picture's (the loop at `h0:1c9b2`: 3, then 10–12, then 14) and
  loads it (A4 −0x7668 with a fade, else −0x766e). So a picture shows in the game palette with five pens of its own;
  through the game palette's order those are EGA 12, 13, 6, 2 and 5. The other screen pens are the game palette's,
  but pens 3, 10, 11, 12 and 14 change on the whole screen while the picture shows (the interface's pens in those
  slots with them). **The Client gives the five colours to the picture only** (the module's document palette); the
  rest of the screen keeps the game palette (machine artifact, s126 (b): one 16-colour screen). The ~40 picture
  palettes exceed the Client's 15 palette runs: past 14 they share the last run, rewritten whenever a picture asks for
  its palette (`ScreenPalette.Base`, s160), as the Amiga reloads the pens for each picture.

## 3. The libraries and DOS ↔ Amiga

Kinds: P planar, M masked, B PackBits, S sparse, Pal palette. DOS is SotSB v1.3.

| disk | file | layout | tiles | kinds, sizes |
|---|---|---|---|---|
| 1 | 8X8D.TLB | GLIB, index; 2 LZ TILE (ids 202, 203) | 65 | P 20 + M 45, 8×8 |
| 1 | ALWAYS.TLB | TILE, LZ | 73 | interface: M 36, P 13, B (0xD2) 23, Pal 1 (the game palette) |
| 1 | COMSPR.TLB | TILE, index | 26 | M 22 + P 4, 24×24 |
| 1 | SKY.TLB | TILE | 3 | S 88×16, S 24×15 (row offset −5), P 88×45 (row offset −3) |
| 2 | 8X8D.TLB | GLIB, index; 19 LZ TILE | 1330 | M, 8×8 (walls) |
| 2 | BIGPIC.TLB | GLIB, index; 8 LZ TILE (112–119) | 8 + 8 Pal | Pal + B 304×120 each |
| 2 | CBODY.TLB | TILE, index | 128 | M 24×24 |
| 2 | CHEAD.TLB | TILE, index | 56 | M 24×8 / 9 / 10 |
| 2 | CPIC.TLB | TILE, index | 106 | M 24×24, 48×24, 24×48, 48×48 |
| 2 | DUNGCOM.TLB | TILE | 30 | P 24×24 |
| 2 | PIC.TLB | GLIB, index; 38 LZ TILE (1–8 pictures) | 94 + 38 Pal | Pal + B 88×88 base + S overlays |
| 2 | SPRIT.TLB | GLIB, index; 34 LZ TILE of 3 | 102 | M, three distances, cropped; 19 sets have an empty 8×1 tile at distance 1 |
| 2 | TITLE.TLB | TILE, index, LZ | 5 | B (0xD2): ids 1, 2 320×200, 3 288×88, 4 248×88, 5 256×161 at offsets (−14 rows, −32 columns) |

No HEAD / BODY (SotSB DOS has no portraits either), TILES, WILDCOM or RANDCOM. Not art: `DISK1/SECRET.FON`
(768 bytes, the text font, as Curse's `CURSE.FON`; compared glyph by glyph s173: unlike `CURSE.FON`, whose
96 glyphs are all DOS's 8X8D1 201, `SECRET.FON` has its own glyphs for 0x24, 0x25, 0x34, 0x3A, 0x3B and 0x40–0x7E (a
slanted face; SotSB's DOS 8X8D5 201 is byte for byte Curse's), imported s173 into
`art/amiga/sotsb-font.json` (`CotabAmigaArtImport.SotsbFont`), and the Client draws SotSB's text with these glyphs
under the Amiga art (`TextFont.AmigaOwnGlyphs`; tests `SotsbAmigaFontTests`, `The_import_carries_secret_fons_own_glyphs`)), `SECRET.SLB`, `SECRET.MX`,
`sounds.glb` (section 5), `ITEMS.DAT`; `DISK2/*.GLB` (game data, type "DATA"; not imported, as Curse's).

**DOS ↔ Amiga** (`tools/scripts/cotab_amiga_art_compare.py --sotsb DOSDIR ARTDIR`, s160): matched by DOS block id;
each Amiga index goes through the game palette's EGA order (not the PNG's palette); "exact" = every drawn pixel equals
DOS. "Fixed / picture pens" = the share of drawn pixels that agree on the 11 game-palette pens and on pens 3, 10, 11,
12, 14 (a recoloured DOS drawing keeps the fixed pens, a redrawn picture loses both).

| category | Amiga | DOS | pairs | result |
|---|---|---|---|---|
| walls | 2 8X8D.TLB (19 sets) | 8X8D2, 3, 5 | 1328 tiles | all exact; DOS 202 / 203 only in 8X8D1 |
| wall/interface tiles | 1 8X8D.TLB | 8X8D1 202, 203 | 63 | all exact; DOS 202 has 101 items, Amiga 20 (left to DOS); DOS 19, 71, 72, 101, 102, 211–213 only DOS |
| sky | 1 SKY.TLB | SKY.DAX 250–252 | 3, by position | 250 exact; 251 / 252 cropped tiles, exact at their offsets (rows 5 and 3 of DOS's 24×24 and 88×48; DOS's rows outside are all see-through 13) |
| combat ground | 2 DUNGCOM.TLB | DUNGCOM 1 (30 items) | 30 | all exact |
| combat icons | CBODY, CHEAD, CPIC, COMSPR | the same DAX | 128, 56, 106, 26 | CBODY all exact; CHEAD 46, CPIC 69, COMSPR 22 exact (COMSPR 153 redrawn, 0.118) |
| pictures | 2 PIC.TLB | PIC1–5 | 38 ids, 81 frames of the same size | 11 frames exact (ids 1, 8, 27, 77, 88 whole); fixed pens 0.795, picture pens 0.482: most pictures recoloured with the five pens, several redrawn (86, 90–95 are other pictures) |
| big pictures | 2 BIGPIC.TLB | BIGPIC1–3 | 8 (112–119) | none exact; fixed pens 0.941, picture pens 0.304 (recoloured; 115 and 119 redrawn, 119 in snow) |
| monster sprites (3D view) | 2 SPRIT.TLB | SPRIT1 | 34 ids | cropped tiles (section 4) |
| title | 2 TITLE.TLB | TITLE.DAX 1–4 | 4 same size + Amiga 5 ("Amiga version by", only Amiga) | 0.967–1.0 (Amiga 3 exact); imported s170 (section 5a) |
| interface, font | 1 ALWAYS.TLB, SECRET.FON | none | only Amiga | — |

**PIC frames:** ten ids have another frame count than DOS: 86, 90, 92, 94, 95, 91 (Amiga 3 tiles, DOS 2), 40, 41
(4 vs 3), 59 (4 vs 1), 60 (3 vs 1): the Amiga's own animations of redrawn pictures; they are left to DOS. The ids with
DOS's count compose each overlay on the base (8 and 27 exact on every frame), as Curse's.

**Where the Amiga's PIC animation takes its delays (s160): nowhere per frame.** The PIC load `h0:2f780`(name, id,
struct) builds the file name ("PIC" + the disk string), loads the library and keeps a 6-byte struct (A4 −0x2D90:
frame count = tiles − 1, the palette entry not counted; animation flag 1 for PIC; the library). The wait loop
`h0:29d20` (game modes 2, 7, 12, 13) draws frame A4 −0x2D8F (1 … count) through A4 −0x7A5E at cell (3, 3) and moves to
the next one, back to 1 after the last, **once 30 hundredths of a second have passed** since the last step
(`h0:29db0`: the clock A4 −0x7CB0 = `h0:1d52a`, timer.device's seconds × 72 + microseconds / 13,888, times 100 / 72 =
hundredths, minus the last step's time, against 0x1E). Every frame of every picture holds 0.30 s; the tiles carry no
delay and the DOS delays (per frame in the DAX) are not used. A second stepper (`h0:20cc8`) advances one frame per
call with no clock. The imported documents keep DOS's frames and delays (DOS layout, s141's rule: the drawings the
DOS way); the Amiga's own fixed 0.30 s rate would be an Amiga-timing option, not taken.

## 4. Sprites

The sprite draw `h0:2fb06` (Curse's `h0:2cdc0`, same code) draws tile distance − 1 through `h0:1c860` (Curse's
`h0:1c968`, the same cell code) at **text column 8 for every distance** (Curse: 7, 7, 8), row 3; the drawer `h0:3fe5c`
and the tile drawer `h0:3fbec` are Curse's `h0:3bc1e` / `h0:3b9c8` instruction for instruction (only their A4 offsets
differ). So a tile pixel (x, y) lands on screen at (8 × 8 − column offset + x, 24 − row offset + y).

**FS-UAE (s160, `:1607`, A500 PAL, Kickstart 1.3, both disks, no input but DEMO on the title):** the demo walks up to
a red dragon (SPRIT 6) at distances 3 and 2 before its picture. Every Amiga sprite tile fitted against those frames:
SPRIT 6's distance-3 and distance-2 tiles match the screen on every drawn pixel exactly at the position above (434 and
1,210 pixels; no other tile or shift comes close), and the view's sky starts at screen row 24, the view's top. The
Client draws a DOS frame at the view's (8X, 8Y) (`ViewPictures.Blit`), so a tile pixel is DOS frame pixel
(x + 40 − column offset − 8X, **y − row offset − 8Y**): the row term is 8Y, not Curse's s142 reading 8(Y − 1)
(`CotabAmigaArtImport.SpriteOffset`; Curse's the same since s161). With it the import's documents, drawn the
Client's way, equal the FS-UAE frames on all 1,644 pixels, only 2 Amiga pixels fall outside DOS's frames (SPRIT 38;
was 3,180 with the 8(Y − 1) term), and 6 frames grow one row down to hold the Amiga's lowest row (SPRIT 20, 28, 35,
45, 46, 66; `Profile.SpritesGrowDown`, never past the view). The 19 empty 8×1 tiles sit where DOS's frame is an 88×88
block of see-through 0 (no sprite at distance 1): the import writes the same empty frame. Placed so, 21,374 of 49,765
drawn pixels equal DOS's in place: the Amiga draws its sprites a few rows off DOS's (most 8 rows higher), as seen.
**Sprites join Best** (s142's rule).

Curse: its program is the same code and the Client draws its frames the same way, so its s142 term 8(Y − 1) put
Curse's Amiga sprites 8 rows lower than its Amiga draws them; fixed s161 to 8Y (one row term for both games, the
`SpriteRowCells` knob dropped). Curse's demo has no 3D-view sprite; its FS-UAE frames put the view at the Amiga
screen's (24, 24) as here (`cotab-amiga-art.md` section 6).

## 5. Into the module (s160)

`goldbox-import sotsb GAMEDIR OUTDIR --amiga DIR` (`SotsbImporter.Import`, `CotabAmigaArtImport` with `Sotsb`):
410 documents laid out as the DOS block of the same id (`"layout": "dos"`, the game palette's EGA order, holes on
DOS's see-through: 13 walls / sky, 0 icons and sprites), PIC overlays as DOS's XOR deltas; each PIC / BIGPIC document
carries its own palette (section 2: the game palette with the picture's five pens), every other the game palette. Left to
DOS (11, named in the report): 8X8D 202 and the ten PIC ids of section 3. No palettes document (no fight palette). Round
trip in the importer's verify: `CotabAmigaArtImport.Check`, 410 identical. TITLE is imported since s170
(section 5a). Not imported: ALWAYS.TLB's interface. `SECRET.FON`: `art/amiga/sotsb-font.json` (s173, section 1).

**Best defaults** (decisions-log s141's rule, by rule, s160): Amiga for every category the import writes: wall,
picture, icon, combatGround, sprite (FS-UAE s160, section 4); DOS fills the gaps. The pictures are the most changed: recoloured with five pens
of their own and some redrawn, which is the Amiga's art, not an error.

## 5a. The title pictures (s170)

**The title `h0:21be4`** (read s170 with capstone over `sotsbamiga10.export/image.bin`; "title" at `h0:22011`; the
loader `h0:1c594`(name, id, 3, 0, &library) by the index id, the drawer `h0:1c82e`(column, row, library) at a text cell,
the wait `h0:218fa`(n): n × 100 hundredths of the clock `h0:1d52a`, a key other than Space returns 1 and the title
ends at once through `h0:2197c`, as DOS's):

1. `h0:3e5ee`(0x1FA0, 0), `h0:172c2`(5), the music `h0:31c2c`(14), the palette `h0:1c8ea`(0) + `h0:1c954`; the fade
   `h0:1ca7a`(2), id 1 at (0, 0), `h0:1ca7a`(1); wait 5.
2. `h0:1ca7a`(0), id 2 at (0, 0), `h0:1ca7a`(1); wait 5.
3. `h0:4345e`(0), `h0:430ec`, id 3 at cell (2, 5), `h0:43300`; wait 5.
4. Id 2 again, id 4 at cell (5, 5), `h0:43300`; wait 6.
5. `h0:4345e`(1), the credits page `h0:21990` (the Amiga's own layout over a stone frame); wait 10.
6. `h0:3da6c`, **id 5** at (0, 0) less its offsets, i.e. at (32, 14) over what the credits page left, `h0:1c954`; wait 10;
   `h0:2197c`.

So DOS's pages and cells (`SotsbTitle`), the Amiga's waits 5 / 5 / 5 / 6 / 10 s (DOS 15 / 50 / 50 / 60 / 80 on its
fast clock, not taken), plus the Amiga's own page after the credits.

**FS-UAE (s170, `:174`, A500 PAL, Kickstart 1.3, both disks, no input):** pages 1–4 equal the module's blocks composed
the Client's way on all 64,000 pixels, page 5 on all 41,216 pixels of the tile's rectangle; around it the screen keeps
the credits page's stone frame (`ALWAYS.TLB` interface art, not imported: the Client clears it to colour 0). Frames:
`tests/fixtures-private/sotsb/amiga-v1.0/title/page1–5.png`. **Two pens show one OCS level lower than `ALWAYS.TLB` 0
gives at (v + 8) / 17**: EGA 6 (Amiga pen 11, raw (197, 117, 53)) shows (187, 119, 51), the import (204, 119, 51); EGA 9
(pen 6, raw (112, 80, 240)) shows (102, 85, 238), the import (119, 85, 238); every other pen equal. They stay so on the
start menu. **Why (read s170): the fade stops one step short when the machine runs late.** The converter is Curse's
(`h0:43cca`: (v + 8) / 17, as `h0:3f2d6`); the title's fade `h0:1ca7a`(1) runs `h0:3e91c`(from, to, 72 steps): step d
sets from + (to − from) × d / 72, and when the clock (`h0:44264`) is already past the next tick it adds 2 to d, so d can
jump from 71 to 73 and the loop (`d ≤ 72`) ends without setting the last step. At 71/72 of the target exactly these two
pens fall a level (112 → 110 → 6, 197 → 194 → 11; 117 → 115 still 7), and the palette stays so until the next load.
FS-UAE ran slowly under `nice`, so it missed the last step; a full-speed A500 may not. A machine artifact (s126 (b)):
the import keeps `ALWAYS.TLB` 0 (the fade's target).

**Into the module** (`CotabAmigaArtImport`, shape `Title`, category `title`, Amiga under Best): ids 1–4 as DOS's blocks
(same sizes, opaque PackBits tiles; 3 and 4 cut from the screen at their cells, which is the tile itself); id 5 (no
DOS block) the whole screen, the tile at (32, 14) on colour 0. The Client (`ClientArt.CotabIntroBlocks`,
`SotsbTitleScreen`) draws them under Best / Amiga and adds the page after the credits (`SotsbTitleStep.AmigaCredits`,
10 s on the Amiga's clock; a key ends the title); the main menu's title picture is block 2. Test:
`SotsbAmigaArtTests.The_title_pages_equal_the_FS_UAE_frames`.

## 6. In the Client (s160)

The player's folders: `--game SOTSB --amiga SOTSB_AMIGA` (or the AMIGA FOLDER setting) imports the overlay into the
cache (`PorModuleCache.Ensure`; the key covers the art libraries, `SotsbSourceKey(game, amiga)`); a folder that is not
SotSB's Amiga disks leaves DOS art (Program.cs). Checked on Xvfb `:1605`: the same screen as `--module`, 0 pixels apart.
`GameModule.ArtCategory` takes SotSB's categories (`CotabAmigaArtImport.Category(c, Sotsb)`), so Best picks the Amiga
documents; Curse's DosLayout paths draw them unchanged (the picture's palette is its own run). Checked on Xvfb
(`:1601`–`:1604`; module `goldbox-import sotsb … --amiga`, `--art dos` vs `--art best`, screenshots compared by
script at 320 × 200 × 3):
- save A's opening big picture (BIGPIC 119): under Best the picture box equals the Amiga document pixel for pixel
  (36,480 of 36,480); nothing outside the box differs from Original DOS;
- the town greeter (PIC 80) and script 16's assassins (`--area 16 --at 15,11,S`, one step: PIC 72): equal to the
  documents (7,744 of 7,744 each); the loot picture is DOS's under both (an id left to DOS or the same pixels);
- the first 3D view: the same drawing in the Amiga's colours (6 colours, every pixel follows one colour map);
- the assassins' fight: icons and ground in the Amiga's colours. First run: 2,160 icon pixels showed EGA 8 (dark grey,
  the ground's colour) where Original DOS draws black: DOS's icon load recolours 8 → 0 on EGA (`CombatArt.SotsbIcon`,
  `sotsb-party.md`) and the Client skipped it for art in a palette run. Fixed (s141's rule: DOS-layout art drawn the
  DOS way, as the party icons' build already did): `SotsbIcon(p, run)`. Rerun: every pixel follows one colour map
  but 54 (an Amiga icon redrawn where DOS has colour 13). **The Amiga program recolours too (s160):** its icon load
  `h0:38512`(name, tile, slot) copies the tile and its attack pose (+0x80) into the icon library (slots n and n + 26)
  and, unless the name is COMSPR and the tile 0x19, recolours both through `h0:1cb00` → `h0:4036e` (the planes, the
  mask kept) with the table at A4 −0x5012: the identity but 8 → 0 (Amiga index 8 is EGA 8, 0 is EGA 0). DOS does it
  only on EGA (`root:3fd8`); the Amiga always. So the Client's recolour is the Amiga's own.

The backdrop bands: `h0:3b312` fills Curse's three bands (y 16 / 44 rows, y 60 / 2, y 62 / 42, through `h0:1cc16`,
Curse's `h0:1caf8`) with pens from A4 −0x16B9, −0x687, −0x16B8 (set by `h0:3b2d2`); the Client's Curse rule (the
bands in the SKY pictures' run) is used. **The pens (s160):** `h0:fb40` sets the sky pen from the table at A4 −0x7052
(h1:0FAC) = 0, 1, 2, 15, 10, 12, 6, 4 (twice), indexed by the area word at game state +0x97FA, or +0x97FC when the
square's event byte has bit 7, and the ground pen 8: Curse's h1:0E48 and rule exactly, so the bands are DOS's DS
table's colours through the game palette's EGA order, as the Client draws them.

## 7. Amiga sound (s160: read here; ported, `sound.md` section 10)

Ported in s160 (`SotsbMxPlayer`, `SotsbAmigaSound`, `audio/amiga/sotsb-sound.json`): `SECRET.MX`'s format and player
are read in `sound.md` section 10, which supersedes the "not read" marker below.


- `DISK1/sounds.glb` is **byte for byte Curse's `SOUNDS.GLB`** (GLIB "DIG8", the same 11 samples).
- `DISK1/SECRET.SLB` is Curse's song library format ("SLBR", the size, the song count byte at 8 = **1**; Curse's has
  3); its loader `h0:3eb36` matches Curse's `h0:3a9b6`.
- `DISK1/SECRET.MX` (20,164 bytes, "MXTX") has no Curse counterpart: a new music format (read in `sound.md` section 10).
- The dispatcher `h0:31c2c` (its start matches Curse's `h0:2ed98`) takes words 0–0x14 and 0xFF (Curse 0–0x12); its
  switch `h0:31ce4`: words **3–13 play sample word − 3** of `sounds.glb` (the library at A4 −0x34CE, entry through
  A4 −0x7704, played by A4 −0x7518 with 1; Curse: words 2–12, word − 2), **words 14–20 call `h0:31bb0`(word − 14)**:
  with the music flag A4 −0x34CF set, stop the current tune (A4 −0x7536 / −0x7542 / −0x753c), load track word − 14
  (A4 −0x745e; an error string `h0:31e94` when it fails) and start it (A4 −0x746a), flag A4 −0x34D0 = playing;
  without it, word 14 → A4 −0x7788(0) and words 15–20 a beep (A4 −0x77fa(6) between two −0x751e calls). Words 0, 1
  and 2 (`h0:31c62` / `31c72` / `31c82`, 2 also `h0:31b84`: stop the tune) and 0xFF (`h0:31c5a`) are the stop /
  restart cases. Curse's 3-voice sequencer (`h0:3a266`, `h0:3a2b0`, `h0:3a354`, `h0:3a6dc` …) and its waveform /
  period reads (`h0:422c6` …) were **not found by byte prefix** in `Secret` (a prefix miss is not proof: routines can
  move registers); the tracks words 14–20 load are `SECRET.MX`'s (settled s163 onward).
- **Settled since (sound.md section 10):** the track loader / player behind A4 −0x745e / −0x746a and the `SECRET.MX`
  format are read and ported (`SotsbAmigaMusic`); A4 −0x7788 is the no-music path, `SECRET.SLB`'s one song through
  Curse's sequencer, played only when `SECRET.MX` failed to load; the sample cues are ported (`SotsbAmigaSound`). SOUND
  AMIGA is offered for SotSB modules.

## 8. Keys and the joystick (s163)

Details and addresses: `sotsb-g9-gate.md` "Result" item 1. Menus are gadget lists (h0:482e2; gadget 0 a key filter,
then the words); the event wait h0:29cce loops on h0:4856e, which offers each waiting key to the gadgets in order
and beeps on a key none takes. The member-pick helper h0:11510 always builds its menus with the filter h0:295aa (0x101–0x108, Escape,
backtick, 1–0x1A), so the cursor keys and keypad 7 / 8 / 1 / 2 reach the pick h0:24b6a; keypad 5 / 0 (0x100 / 0x109)
are refused. **Menu words are buttons** (read s173, seen in FS-UAE on the title's "Play Demo Quit"): start-up
(h0:1d75c → h0:292f4) puts the class h0:290f4 over gadget type 1; the word gadgets set flag bit 5, so each word draws as
`ALWAYS.TLB` 25 (left cap, the cell before the word), 26 / 27 per letter, 28 (right cap, the cell after it), 29–32 when
lit, with the text at the word's own column (pens 0x17, first letter 0x12, lit 0x19). Pieces past the screen's edge are
clipped, so a word ending at column 39 loses its right cap and a word past it keeps an open box to the edge and loses
its letters past x 312. Details: `shop-format.md` "Past column 39".
Not built in the Client (`ALWAYS.TLB`'s interface is not imported). The joystick block h0:44b6e–44e10 (`gameport.device` unit 1, the 3×3 direction table A4 − 0x4655) has no
caller for its opener h0:44c62 and h0 reads no joystick register, so in v1.0 the stick does nothing; the Client's pad layer is its own.
