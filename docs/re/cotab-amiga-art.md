# Curse of the Azure Bonds Amiga v1.0: art libraries (`*.TLB`)

Status 2026-12-09 (s140; palettes, sprites, the font and the backdrop s142). Read from the two disks of Curse Amiga v1.0 (SPS 0982, derived ADFs; disk 1 `DISKA/`,
disk 2 `DISKB/`) and the program `Curse` on disk 1 (3 hunks; A4 small data, every call `jsr d16(a4)` through a
`jmp abs.l` table in h1, see `sound.md` section 8). Ghidra: `~/snap/ghidra/common/cotabamiga10` (`h0:XXXX` = hunk 0
offset); Ghidra has few of these routines, so they were read with capstone and the A4-table resolver. Every entry of
every library decodes (2209 pictures, 4 palette entries); items that were open are settled in place (s151).

Readers (C#, `src/GoldBox.Data/Dax/`): `CotabAmigaLibrary` (container, LZW), `CotabAmigaTile` (pictures,
palettes), `CotabAmigaArt` (walk of a folder, palette choice). Dump: `goldbox-tools cotab-amiga-art DIR OUT`
(every picture as an indexed PNG, holes clear, plus `inventory.json` / `inventory.md`). Comparison with DOS:
`tools/scripts/cotab_amiga_art_compare.py` (section 5). Tests: `tests/GoldBox.Core.Tests/CotabAmigaArtTests.cs`.
The art is the DOS art redrawn into Amiga containers, not PoR Amiga's formats (`por-art-formats.md`): no DAX, no
ByteKiller, no 12-byte picture blocks.

## 1. Container: GLIB

All multi-byte values big-endian. A library is

| offset | size | field |
|---|---|---|
| 0 | 4 | "GLIB" |
| 4 | 4 | size of the whole library, unpacked |
| 8 | 2 | entry count n |
| 10 | 1 | compression: 0 none, 3 LZW (section 2); the unpacker `h0:3d1b6` also has 1 PackBits (`h0:406ce`) and 2 a table code (`h0:4065c`, its table at A4 `-$4838`), not used on the disks |
| 11 | 1 | index flag: 1 = entry 0 is an index |
| 12 | 4 | type: "TILE" (pictures), "GLIB" or "HLIB" (libraries of libraries; both decode the same way, the reader treats them alike; settled s151), "DIG8" (`SOUNDS.GLB`) |
| 16 | 4 (n + 1) | offsets from the library's start; the last = the size |

Entries follow. The **index** entry is a u16 count and that many (u16 id, u16 entry) pairs; the ids are the DOS
block ids (section 5). An index can give one entry two ids (HEAD: 449 and 50 → entry 28) and one id two entries (HEAD: 65
→ 10 and 33); which one the program uses does not matter (duplicates hold the same picture; the reader keeps the first; settled s151). Nested libraries are complete GLIBs,
each with its own compression and index. The program checks "GLIB" on load (`h0:3cd4e`), unpacks a compressed
library in place after reading its header (`h0:3d2ca` → `h0:3d1b6`, then clears byte 10), and builds empty TILE
libraries in memory (`h0:3d6ee`, `h0:1c7fe`). `.TLB` names are built from "%s.tlb" (`h0:1c722`).

## 2. LZW (compression 3)

Layout: the 16-byte header as above; a u16 at +16 (0–0x87 on the disks; added to the in-place move distance, a
slack bytes are ignored by the decoder; settled s151); the code stream from +18. The output (size − 16 bytes) replaces everything after the header.

- Made in **0x2000-byte chunks** (`h0:3d1b6`): each chunk starts a fresh bit reader with a 16-bit word whose top
  10 bits are the first code (6 bits stay buffered); a chunk's last string may run past the chunk, and the next
  chunk overwrites the overrun. The dictionary carries over between chunks; it is built once per library
  (`h0:3d4f0`).
- **Codes** are 10 bits, MSB first (`h0:3dae2`): with b bits buffered, b ≠ 0 shifts in one byte (b − 2 left), b = 0
  reads two bytes (6 left). Codes < 0x100 are bytes; others are prefix + suffix (`h0:3da8c`, recursive, returns the
  string's first byte).
- After each code (not the chunk's first): the previous code is marked used (flag 1), a new entry (previous code,
  first byte of this string) goes into the next free slot (flag 0xFF), and the next free slot is the next one with
  flag 0. No special case for a code not yet defined: the program outputs whatever the slot holds.
- **Full** (next free = 0x400, `h0:3d472`): every entry ≥ 0x100 not marked used and not the previous code is freed,
  used marks are reset to 0xFF, then the prefixes of the surviving entries are marked used; repeated until at least
  85 entries were freed; the lowest freed slot is next.

102 nested libraries are compressed (disk 2's 8X8D 18, PIC 44, SPRIT 40; no top-level file is); every unpack ends at its
stated size and the offsets inside are consistent.

## 3. Pictures ("TILE" entries)

Header (8 bytes, read by `h0:3b622` for `h0:3bc1e`): u16 **height**, i16 **row offset**, i16 **column offset**
(both subtracted from the draw position, the column in pixels), u8 **row bytes** (width = 8 × row bytes), u8
**mode**. The drawer `h0:3b9c8`: bit 7 of the mode → one plane (else the screen's depth, 4), low nibble = kind;
bits 4–6 are not read there (0xD2 is the only mode with them; settled s151: no shipped picture is affected). Four planes, plane k = bit k of the colour.

| kind | name | payload | routines |
|---|---|---|---|
| 0 | planar | 4 planes of height × row bytes, one after another | `h0:3b772` |
| 1 | masked | a mask plane (stored 1 = hole; inverted after load, `h0:3b6aa`), then 4 planes | `h0:3b772`, blits `h0:3f51a` / `h0:3f9a8` |
| 2 | PackBits | per row, PackBits (`h0:406ce`: c ≥ 0 copies c + 1, c < 0 repeats −c + 1, 0x80 = 129 times) to 4 × row bytes: 4-bit chunky pixels, high nibble first (`h0:405a0` turns them into planes); with bit 7 the four plane rows in turn | `h0:3b89c` |
| 3 | sparse | u16 control length, u16 plane length, the control bytes, 4 planes of that length (see below) | `h0:3b65e`, `h0:3f57e` |
| 8 | palette | 16 × (R, G, B) bytes; each becomes the OCS level (v + 8) / 17 (`h0:3f2d6`, loaded with LoadRGB4 `h0:3f24a`) | |
| 9 | composite | 6-byte records (entry, count, row, column) drawing other entries of the library; no picture on either disk is of this kind, so nothing reaches it (not ported) | `h0:3bc1e` |
| 10 | split | a two-part draw around a screen row (A4 `-$496c`); no picture on either disk is of this kind (not ported) | `h0:3ba2e` |

**Sparse** control stream, read again for each plane (each plane has its own data pointer), row by row over byte
columns: `00` ends the row (the rest is clear); `00nnnnnn` skips n bytes; `01nnnnnn` draws n plane bytes through the
next n control bytes as masks (1 = drawn); `10nnnnnn` repeats one plane byte n times; `11nnnnnn` copies n plane
bytes. Rows are padded so the stream length is even. Animation frames after a PackBits base are sparse overlays of
the changed pixels (PIC); monster sprites are sparse and cropped to their drawn rows (the row offset places them).

Palette entries on the disks: ALWAYS.TLB 0 (the game palette; the dump's default), ALWAYS.TLB 87 (the fight palette:
colours 0 and 8 traded, so the ground shows dark grey and EGA 8 black, as DOS's EGA registers 0 and 8 in a fight, and
EGA 6 (197, 127, 53) for (197, 101, 0)), TITLE.TLB 0 (the game palette with EGA 6 (197, 117, 53)), and an empty one
(8 bytes) in BIGPIC.TLB 122. **Which palette is set (s142):** the only routine that loads a palette is `h0:3bf62`(library
slot, entry, flag) (an entry of kind 8 through `h0:3f2d6`, the OCS levels, and LoadRGB4 `h0:3f24a`, or with the flag
`h0:3f33a`, the other display buffer's copy), and it has three callers: start-up `h0:1d50c` (ALWAYS.TLB 0, right after
the library is loaded; then sprite colours 17–19), `h0:35476` (ALWAYS.TLB 87, flag 1; called by the fight set-up
`h0:15f02` and two paths in game mode 5, `h0:1be44` and `h0:22164`) and `h0:35498` (ALWAYS.TLB 0 again, after the fight
and from five other places). The picture drawer `h0:3bc1e` never loads a palette, so TITLE.TLB 0 and BIGPIC.TLB 122's
entry are never set: every library is shown under the game palette, fights under 87. The dump uses the library's
own palette entry when it has one, else ALWAYS.TLB 0; the import writes both palettes (section 6). The game palette's order is not EGA's: Amiga index i shows EGA colour
`0 15 4 12 14 10 9 1 8 7 13 6 2 3 5 11` (nearest colour).

## 4. The libraries

Entries = pictures and palettes (index entries not counted). Kinds: P planar, M masked, B PackBits, S sparse, Pal.

| disk | file | layout | entries | kinds, sizes |
|---|---|---|---|---|
| 1 | 8X8D.TLB | HLIB, index; 2 TILE (ids 202, 203) | 65 | P 20 + M 45, 8×8 |
| 1 | ALWAYS.TLB | TILE | 109 | M 59, S 20, P 15, B (0xD2) 13, Pal 2: interface (frames, bars, buttons, compass and menu icons, 320-wide strips) |
| 1 | COMSPR.TLB | TILE, index | 26 | M, 24×24 |
| 1 | SKY.TLB | TILE | 3 | S: 88×16, 24×24, 88×48 |
| 2 | 8X8D.TLB | GLIB, index; 18 LZW TILE of 70 | 1260 | M, 8×8 (walls) |
| 2 | BIGPIC.TLB | GLIB, index; 4 TILE (120–123) | 15 | B 304×120 each; 122 adds 10 M (10–27 rows) and an empty palette |
| 2 | BODY.TLB | TILE, index | 26 | B 88×48 |
| 2 | CBODY.TLB | TILE, index | 128 | M 24×24 |
| 2 | CHEAD.TLB | TILE, index | 56 | M 24×10 (28), 24×8 (28) |
| 2 | CPIC.TLB | TILE, index | 132 | M 24×24, 48×24, 24×48, 48×48 |
| 2 | DUNGCOM.TLB | TILE | 25 | P 24×24 |
| 2 | HEAD.TLB | TILE, index | 35 | B 88×40 |
| 2 | PIC.TLB | GLIB, index; 44 LZW TILE (1–8 frames) | 119 | B 88×88 base + S overlays (one P, one M base) |
| 2 | RANDCOM.TLB | TILE | 6 | P 24×24 |
| 2 | SPRIT.TLB | GLIB, index; 40 LZW TILE of 3 | 120 | S, three distances, cropped |
| 2 | TILES.TLB | HLIB, index; 2 TILE (ids 1, 2) | 48 | P 24×24 (26 + 22) |
| 2 | TITLE.TLB | TILE | 6 | Pal (0), B (0xD2) 320×200 (1, 2), S 240×105 at row offset −7 (3), S 320×95 at −14 (4), B (0xD2) 320×200 (5) |
| 2 | WILDCOM.TLB | TILE | 34 | P 24×24 |

Not art: `DISKA/CURSE.FON` (768 bytes: the text font, below), `STRINGS.GLB`, `ITEMS.DAT`, `CURSE.SLB` / `SOUNDS.GLB`
(`sound.md` section 8); `DISKB/*.GLB` (ECL, GEO, ITEM, MONCHA/MONITM/MONSPC, WALLDEF: the game data, not read here: the Amiga data is not imported; settled s151).

**`CURSE.FON` (s142):** the 8×8 text font, loaded at start-up by `h0:3ebd0`("curse": the name + "FON", through the
disk-requester load `h0:3b256`) to A4 −0x5545 (0x300 bytes). The character drawer `h0:3ec64`(row, column in pixels,
character, pen …): glyph = (character − 0x20) × 8 bytes, one byte per row, bit 7 the left pixel; a character below 0x20
is glyph character + 0x40 when the flag A4 −0x5546 is set, else the space; drawn on the four planes, byte-aligned.
96 glyphs for 0x20–0x7F; **every glyph is one of DOS's 8X8D1 201** (the 1-bit font the DOS program draws text with:
0x40–0x5F are its glyphs 0–31, 0x20–0x3F its 32–63, and the lower case 0x60–0x7F are the capitals' glyphs again, as
DOS shows lower case). So the Amiga's text is DOS's text in other pens: the Client's DOS font draws the same pixels,
and nothing is imported.

**The 3D backdrop (s142):** `h0:375ba` fills three bands with `h0:1caf8`(column 2, row, 11 cells, rows, pen): the sky
44 rows from y 16 (pen A4 −0x2FFE), 2 rows from y 60 (−0x2497) and the ground 42 rows from y 62 (−0x2FFD), DOS's EGA
branch exactly (`cotab-program-tables.md` section 4b). The sky pen comes from the table h1:0E48 = 0, 1, 2, 15, 10, 12, 6, 4
(twice) by the same area words (`h0:bf06` / `h0:bf20`, the event byte above 0x7F choosing the second), the ground pen is
8 (`h0:bf26`): through the game palette's EGA order these are DOS's DS:0A8A (0, 15, 4, 11, 13, 2, 9, 14) and DOS's 8.
So the bands are DOS's colours in the Amiga's palette; the Client fills them in the SKY pictures' run under the Amiga
art (`PorGame.DrawCotabBackdrop`).

## 5. DOS ↔ Amiga

Matched by DOS block id (the Amiga index ids; DOS files numbered 1–6 merged, the first copy of an id compared).
"Exact" = every drawn Amiga pixel, through its palette to the nearest EGA colour, equals DOS. DOS animation frames
after the first are XOR deltas over the first; Amiga frames are overlays on the base: both compared composed.

| category | Amiga | DOS | ids / counts | pixel check (same-size pairs) |
|---|---|---|---|---|
| walls | 2 8X8D.TLB (18 sets) | 8X8D2–6 | 1–13, 16, 141, 142, 171, 172 on both (3 and 8 in several DOS files) | 1217 of 1221 exact, min 0.953 |
| wall/interface tiles | 1 8X8D.TLB | 8X8D1 202, 203 | DOS 202 has 40 items, Amiga 20 (the DOS file is the target; settled s151); DOS 201 (the 1-bit font) only DOS | 63 of 63 exact |
| sky | 1 SKY.TLB | SKY.DAX 250–252 | 3 ↔ 3, by position | 3 exact |
| area tiles | 2 TILES.TLB | TILES.DAX 1, 2 | 26 + 22 on both | 22 of 48 exact, median 0.958 |
| combat backgrounds | DUNGCOM / WILDCOM / RANDCOM.TLB | the same DAX, one block of N items | 25, 34, 6 on both | 25 / 29 of 34 / 6 exact |
| big pictures | 2 PIC.TLB | PIC1–6 | 44 ids on both (1 and 29 in all six DOS files); 119 tiles ↔ 119 items | 107 of 118 exact, min 0.854 |
| large pictures | 2 BIGPIC.TLB | BIGPIC1, 2, 6 | 120–123; Amiga 122 has 10 extra masked parts (only Amiga) | 4 exact |
| portraits | 2 HEAD.TLB, BODY.TLB | HEAD2–6, BODY2–6 | DOS 49 differs between files 4 and 5 → Amiga 449, 549; DOS HEAD 50 shares Amiga entry 28 with 449 | HEAD 24 of 32, BODY 22 of 24 exact, min 0.957 / 0.888 |
| character combat icons | 2 CBODY.TLB, CHEAD.TLB | CBODY, CHEAD | 128, 56 on both | CBODY all exact; CHEAD 48 of 56 |
| monster combat icons | 2 CPIC.TLB | CPIC1–6 | 132 on both | 79 of 132 exact, median 1.0, min 0.647 |
| monster sprites (3D view) | 2 SPRIT.TLB | SPRIT1–6 | 40 ids each side; DOS 2 (files 1, 2) → Amiga 102, 202; DOS 9 → Amiga 209; DOS 35 has no Amiga id (DOS draws it) | cropped tiles; placed as the program draws them (section 6, row term fixed s161): DOS's pictures drawn 8 rows higher (86 % of the Amiga's pixels equal DOS's 8 rows lower) |
| combat sprites | 1 COMSPR.TLB | COMSPR.DAX | 26 on both | 24 of 26 exact (139: 0.45) |
| title | 2 TITLE.TLB | TITLE.DAX 1–4 | tile k = DOS block k (no index; entry 0 the palette); Amiga 3, 4 (240×105, 320×95, sparse) drawn 7 and 14 rows into DOS 3, 4's rectangles (240×112, 320×112); Amiga 5 ("Amiga version by", 320×200) only Amiga | 1, 2 exact; 3, 4 as the Amiga screen shows them: section 6a (corrected s170: s140 numbered them off by one) |
| interface, frames, fonts | 1 ALWAYS.TLB, CURSE.FON | none (DOS draws these from the program and 8X8D1 201) | only Amiga | — |

Below 1.0 means a redrawn picture, not a decode error (the decoders are exact on 1500+ pictures). The low ones:
CHEAD 6, 66, 194; CPIC (53 not exact); COMSPR 139; TILES; PIC 7 frames; BODY 51.

## 6. Into the module (s141)

`CotabAmigaArtImport` (docs/module-format.md section 10 "Curse Amiga art") writes 478 documents from these libraries, laid
out as the DOS blocks (EGA order as in section 5, holes as DOS's see-through: 13 on walls and sky, 0 on the combat icons,
measured: every hole of CBODY/CHEAD/COMSPR and 99.6 % of CPIC's sits on DOS 0, every wall and sky hole on DOS 13).
Left to DOS: 8X8D 202 (20 tiles, DOS 40), CPIC1 8 and 136 (DOS file 1 holds another picture there; the Amiga's
matches file 2 exactly, file 1 at 0.753). DOS HEAD/BODY 49 of files 4 and 5 are Amiga 449 and 549. TITLE is imported since
s170 (section 6a). Not imported: ALWAYS.TLB's interface (the Client draws Curse's DOS frame), CURSE.FON (DOS's glyphs,
section 4). The palettes (s142): every document carries the game palette, and
`art/amiga/cotab-palettes.json` holds the game and fight palettes in EGA order (`CotabAmigaArtImport.Palettes`); the
Client's combat art takes the fight palette in place of the game palette (`CombatArt.UseArt`), as the program sets
ALWAYS.TLB 87 for the fight.

**SPRIT (s142).** The sprite draw `h0:2cdc0`(distance 1–3, set) draws tile distance − 1 through `h0:1c968` at text
row 3 and text column 5 + distance (+1 at distance 1: 7, 7, 8); the drawer `h0:3bc1e` takes the position in its
cell code (`h0:3e520`: a value above 0x1770 is 0x1F40 + 4 × cell, 2 pixels a unit) and subtracts the tile's row and
column offsets. DOS draws the frame at its cells (X, Y) of the view box, whose top-left is the Amiga screen's (24, 24).
So a tile pixel (x, y) is DOS frame pixel (x + 8 × column − column offset − 24 − 8X, **y − row offset − 8Y**)
(`CotabAmigaArtImport.SpriteOffset`). s142 read the row term as 8(Y − 1), which put the sprites 8 rows lower than the
Amiga draws them; fixed s161: text row 3 is the view's top. Evidence: SotSB's sprite draw is this code (s161,
normalised disassembly, addresses and A4 offsets masked: `h0:2cdc0` / SotSB `h0:2fb06` differ only in the column, both
push row 3; the cell code `h0:1c968` / `h0:1c860`, its call `h0:3bcf8` / `h0:3ff36`, the drawer `h0:3bc1e` /
`h0:3fe5c`, the cell conversion `h0:3e520` / `h0:42d3a`, `h0:3b622` / `h0:3f818` and the tile drawer `h0:3b9c8` /
`h0:3fbec` equal up to their first return), and FS-UAE proved it on SotSB's demo dragon (s160); Curse's own demo shows no 3D-view sprite (FS-UAE s161, A500 PAL, Kickstart
1.3, both disks, D at the title menu: the town picture, the black view at 7,13 N, the camp picture, the dragons' fight),
but its camp picture fills Amiga screen rows and columns 24–111, the view where the Client puts DOS's frames (the
Client draws a frame at the view's (8X, 8Y)). Fitting each tile to its DOS frame (s142) found Amiga = DOS's picture:
so the Amiga draws Curse's sprites 8 rows higher than DOS, as SotSB's (most 8 rows higher, FS-UAE s160). Re-checked
s161 by script on the import (all 43 sets' frames against DOS's): 44,836 of 52,090 Amiga-drawn pixels equal DOS's 8
rows lower, 9,405 in place; no tile reaches above DOS's frame (the clipped pixels stay the 432 of s142, all at the sides).
s142's fit: 21,676 of 26,008 pixels drawn by both agree, most frames exactly; the rest are redrawn pictures (8 0,
25 0, 41, 52, 65, 70, 71, 202, 209). The import writes each set in
DOS's frames (sizes, cells, delays), a hole as 0 (DOS's see-through) and black as 13 (DOS's outline colour, which its
loader draws black; no Amiga sprite uses EGA 13), and leaves out the 432 pixels that fall outside DOS's frame (seven
sets, named in the report). 43 documents (521 in all with the rest).

## 6a. The title pictures (s170)

**The introduction `h0:21242`** (read s170 with capstone over `cotabamiga10.export/image.bin`; "title" at `h0:21561`,
pushed by `pea (pc)` six times; the loader `h0:1c680`(name, tile, 0, 0, &library), the drawer `h0:1c936`(column, row,
library) at a text cell through the cell code, the free `h0:1c5ec`, the wait `h0:20e88`(n): n × 100 hundredths of the
clock `h0:1d304` or a key (`h0:39c98`), as DOS's `tpov_0039:0000`):

1. `h0:3a528`(0x1FA0, 0); tile 1 at (0, 0); `Sound(13)` (`h0:2ed98`, the title song: `sound.md` section 8.1); wait 5. If the byte A4 −0x1C2B is 0 the routine
   ends here (DOS's intro letter, DS:4FB1).
2. Tile 2 at (0, 0); wait 1; then (`h0:3eb5a`(0), `h0:3e85c`) tile 3 at cell (6, 11) and `h0:3e7fe`; wait 10.
3. Tile 2 again at (0, 0), tile 4 at cell (0, 11), `h0:3e7fe`, `h0:3eb5a`(1); wait 10.
4. The credits page `h0:20ede` (the program's own text layout, strings from `h0:213d4`); wait 10.
5. `h0:3eb5a`(0), **tile 5** at (0, 0), `h0:3e7fe`, `h0:3eb5a`(1); wait 10; `h0:3a58c`.

So the pages are DOS's (same cells, same 5 / 10 / 10 / 10 s waits; DOS draws block 4 over 2 and 3, the Amiga redraws
2 first, and block 4's rectangle covers 3's, so the pages agree), plus the Amiga's own page (tile 5, "Amiga version by"
MicroMagic) after the credits. Differences not taken: the tune starts with the logo (DOS: tune 12 before block 4); the
1 s with tile 2 alone before tile 3; the Amiga's own credits text layout (the Client draws DOS's).

**FS-UAE (s170, `:173`, A500 PAL, Kickstart 1.3, both disks, no input, F12+S screenshots halved):** every page equals
the module's blocks composed the Client's way on all 64,000 pixels (pages 1–5; the screen colours equal the game
palette `ALWAYS.TLB` 0 exactly: EGA 6 shows (204, 102, 0), not TITLE.TLB 0's (204, 119, 51), so TITLE.TLB's own
palette entry is never set, as section 3 read; the frames are `tests/fixtures-private/cotab/amiga-v1.0-title/page1–5.png`). The row
offsets −7 and −14 are subtracted from the draw position (tiles 3 and 4 sit 7 and 14 rows below their cells), and the
sparse tiles' holes show tile 2.

**Into the module** (`CotabAmigaArtImport`, shape `Title`, category `title`, Amiga under Best): blocks 1 and 2 whole;
blocks 3 and 4 as DOS's rectangles (240×112 at (48, 88), 320×112 at (0, 88)) cut from tile 2 with the tile drawn over
it; block 5 (no DOS block) the whole screen. The Client (`ClientArt.CotabIntroBlocks`, `CotabIntroScreen`) draws them
in place of DOS's under Best / Amiga, adds the Amiga page after the credits (`CotabIntroStep.AmigaCredits`, 10 s, a key
ends it), and the main menu's title picture is block 2 (`MenuTitles.Pick`). Tests: `CotabAmigaArtImportTests.
The_title_pages_equal_the_FS_UAE_frames`, `CotabIntroTests`, `ArtSettingTests`, `MainMenuScreenTests`.

## 7. The menu helper's member keys (s163)

Not art, but kept with Curse's other Amiga program notes. Read with capstone (CS_MODE_M68K_000) over
`~/snap/ghidra/common/cotabamiga10/cotabamiga10.export/image.bin` (flat = h0 + 0x10000; calls are `jsr d16(a4)` to
`jmp abs.l` stubs, read at h1 + 0x7FFE + d16). Not run in FS-UAE.

- **The helper** h0:d74c (HMENU / ENCMENU / PARLEY; ENCMENU and PARLEY call it at h0:1f8f8 / h0:1fd98): in game mode 3
  (`-0x42a8(a4)`, the overland) it reads the menu through h0:29300 and goes straight to the answer test (letters,
  digits, Return): no flag test, no pick. Otherwise the menu routine h0:29122 (stub `-0x7ac4`, its argument 4 = 1),
  and a flagged answer goes to the pick h0:237a2 (stub `-0x7bc6`, at h0:d826), the party list is drawn again and the
  menu runs again.
- **The pick** h0:237a2: empty list nothing; 0x85 the current member's link, or the head from the last; 0x87 from the
  head the last, else the member whose link is the current one; any other code the head (DOS's shape).
- **The menu routine** h0:29122 → h0:289c8: with no gadget the key word `-0x4c8a(a4)`; above 0xFF it gives
  0x80 + its low 7 bits, else its low byte; Escape and backtick give 0; the flag is set for a code above 0x7F or below
  0x20. (With the menu's input-mode word `-0x63da(a4)` = 1 or 4, set by h0:28be2, not the game mode, gadget offsets
  1–8 give 0x86 0x88 0x82 0x84 0x87 0x81 0x83 0x85 with the flag.) The menu builder h0:28370 registers the key filter
  h0:2819c (as an event element, h0:43576 kind 7) when argument 4 is set (the helper's case): it takes 0x101–0x108,
  Escape, backtick and 1–0x1A (else h0:281fe: Escape and backtick only). Gadget words take their first letter
  (h0:282a8). The event wait h0:437f8 offers a key to the elements in order, the filter (element 0) first, and
  answers the taker's index, so a key the filter takes reads as "no gadget" and the core reads the key word (traced
  s164, section 7.3). Return (0x0D) is taken by the filter and comes back flagged (section 7.3); the routine's own path returns
  0x0D unflagged only for the string at h0:29663, "press <enter>/<return> to continue".
- **The key reader** h0:3e178 (as SotSB's h0:42992): 0x7F → 0x10A; CSI A / B / C / D → 0x108 / 0x104 / 0x102 /
  0x106, CSI T / S (Shift-Up / Down) → 0x108 / 0x104, CSI " @" / " A" (Shift-Right / Left) → 0x102 / 0x106; a byte
  with bit 7 over a digit → 0 0x109, 1 0x105, 2 0x104, 3 0x103, 4 0x106, 5 0x100, 6 0x102, 7 0x107, 8 0x108, 9 0x101.
- **The keymap** h0:3e320: CD_ASKKEYMAP (command 9), then for the raw keys at `-0x568a(a4)` (0x0F 0x1D 0x1E 0x1F
  0x2D 0x2E 0x2F 0x3D 0x3E 0x3F, keypad 0–9) both low bytes of the entry set to 0xB0–0xB9, CD_SETKEYMAP (10). The
  rest is the system's keymap: bare qualifiers give nothing.

- **Other menus**: the camp menu (h0:ebc, "Cast Memorize Scribe Display Rest Exit"), Alter (h0:138a, "Order Drop Speed
  Icon Exit") and Magic (h0:1818, "Save View Magic Rest Alter Fix Exit") call h0:29122 with argument 4 = 1 and send a
  flagged answer to the pick (h0:ed2 / 13a0 / 182e): the same keys. The pick's other callers and the fixed codes:
  section 7.2 (s164). The shop / temple / loot / "Take:" / Appraise menus: section 7.3.

**So** (under the filter link above): keypad 7 the previous member, keypad 1 the next (both wrap); the cursor keys
(Shift with them too), keypad 2 / 3 / 4 / 6 / 8 / 9, Escape, backtick and the control codes (Tab, Backspace,
Ctrl-letters) the head; keypad 5 and 0 nothing (the filter); the digits' row a plain digit (it answers the menu, no
pick); on the overland nothing at all. PoR's Amiga mapping, which the Client used before s163, picked with the digits'
row too (1 next, 7 previous, the others the head) and keypad 5 gave the head. Client (`ExploreScreen.
CotabAmigaMemberAnswer` on every Curse menu that passes keys to the pick, under the Amiga keys whatever the art;
`ChoiceRequest.CotabOverlandHelper` from `ClientPlayer.MenuHelperLoop` in game mode 3): keypad 7 / 1 previous / next,
keypad 3 / 9, Tab, Backspace and backtick the head, nothing else, none on the overland. The s50 rule keeps the keys
with a Client meaning: the arrows and keypad 8 / 2 / 4 / 6 (bound to Forward and the turns; on these horizontal menus
they do nothing), Return and Escape. Ctrl-letters give the head, as in the program (s173 read; ported s173: `ExploreScreen.CtrlLetter` in `CotabAmigaMemberAnswer` / `CotabAmigaCommandPick`, tests `CotabAmigaMemberKeysTests`, `CotabAmigaCommandLineTests`). The Client's Home / End, the pad's
shoulders and PoR's left Shift / left Alt (`ActionInput.AmigaMemberKeys`; a bare qualifier gives Curse nothing) stay
Client keys, on the overland too (SotSB's rule, s162). The 3D command line: section 7.2 (s164). Test: `CotabAmigaMemberKeysTests`. Game mode = `-0x42a8(a4)` (writers h0:1782, 191c, 2a42, 5644,
ced4 …; 3 the overland per Lane C s163).

### 7.2 The command line (s164)

Read with capstone over the same image (the scan for callers took `jsr d16(a4)` through the stubs, `jsr` / `bsr.w`
pc-relative and `pea` / `lea` pc-relative; the relocation list in `map.json` has no absolute call into h0:237a2). The
retrore project has no function at h0:2bcc4 (`no_function`), so the reading is capstone's only. Not run in FS-UAE.

**Every caller of the pick h0:237a2** (stub `-0x7bc6`, 16 sites, all `jsr -0x7bc6(a4)`):

| Site | Routine | What reaches it |
|---|---|---|
| h0:ed2, 13a0, 182e | camp, Alter, Magic menus | any flagged answer (section 7) |
| h0:10a0 | Order h0:1020 ("Party Order:", h0:29122 arg 4 = 1) | Select mode: any flagged answer; Place mode (h0:e = `-0x5002(a4)` set) 0x85 → h0:fb2 (down one), 0x87 → h0:f2e (up one), other flagged nothing |
| h0:d826 | the helper h0:d74c | any flagged answer, not in game mode 3 (section 7) |
| h0:17312 | the start menu's key hook h0:17230 | keypad 7 / 1 (0x107 / 0x105 → 0x87 / 0x85) |
| h0:28526 | the party-list click h0:284ac | 0x85, stepped until the clicked row is current |
| h0:2bf30 | the 3D command line h0:2bcc4 | every flagged code but 0x82 / 0x84 / 0x86 / 0x88 |
| h0:2d864 / 2d872 | the loot's "Take:" (Money Items Exit, h0:29122) | 0x87 / 0x85 only (a flagged 0 exits) |
| h0:2db0e / 2db24, 2ebf4 / 2ec02, 37162 / 37170 | the loot, the shop and the temple menus (h0:29122) | 0x87 / 0x85 only (section 7.3) |

The venue menus call h0:29122 themselves (section 7.3); the helper calls near them (h0:2dad8, 2ebbe, 3712c) are their exit
questions.

- **The 3D command line** h0:2bcc4 (called from the area loop h0:20b80 / 20c44): game mode `-0x42a8(a4)` 4 runs the
  loop, 3 (the overland) leaves at once (h0:2bf70), so the overland has no command line here and no member keys. The
  menu is h0:291fe (its only caller h0:2bd02), which sets the input mode word to 1 (h0:28be2; the arrow gadgets, offsets
  1–8 → 0x86 0x88 0x82 0x84 0x87 0x81 0x83 0x85) and passes argument 4 = 1 (its `$17(a5)`, through h0:28756 to the
  builder h0:28370's `$19(a5)`), so the key filter h0:2819c is registered as on the helper's menus: 0x101–0x108,
  Escape, backtick and 1–0x1A reach the key word, others nothing. A plain letter runs A / C / E / L / S / V (h0:2be0e);
  any other plain key nothing. A flagged answer goes to the switch h0:2bf4e (table h0:2bf40, base h0:2bf60): 0x82 turn
  right (+2), 0x84 turn around (+4), 0x86 turn left (+6), 0x88 a step (h0:2bb3c); every other code (0x81, 0x83, 0x85,
  0x87, Escape's and backtick's 0, the control codes) goes to the pick with its code, then the current member is drawn
  (h0:1a02c) and the line runs again. **So**: keypad 7 the previous member, keypad 1 the next, keypad 3 / 9, Tab,
  Backspace, backtick, Escape and the Ctrl-letters the head; keypad 5 / 0, Del and the digits' row nothing; keypad 8 /
  2 / 4 / 6 and the arrows step and turn. Unlike SotSB's line (h0:2ea50, no head) Curse's gives the head (its pick is
  DOS's). PoR's Amiga rule, which the Client used before, picked with the digits' row and gave keypad 5 the head.
- **The start menu's hook** h0:17230 (registered at h0:17614 as an event element, kind 7; the menu is a gadget screen
  of 12 entries, table `-0x7172(a4)`, 6 bytes each, enable byte +4): nothing without a current member (h0:17266). J / j
  toggles `-0x2484(a4)` (DOS's DS:75A1) and shows "training on" / "training off" with **no command-word test** (DOS asks
  for ParamStr(2) = DS:8C94), then with the hall word (`+0xfd50`) 0 clears Train's byte; keypad 7 / 1 give the pick
  0x87 / 0x85, the member is drawn and `-0x247f(a4)` set when Human Change Class's test (h0:39826 and h0:39732 = 0x11,
  as h0:17748) changed and the hall word is set (the menu drawn again). `-0x2484` is cleared at each entry (h0:176d6),
  offers Train (h0:17728) and Human Change Class (h0:17742) without the hall, and Train's tests skip on it: the status
  refusal (h0:168fa), the 1000 gp fee (h0:1692a), the class / experience tests (h0:16b6c, 16b94, 16d26, 16d86,
  16f18). The digits' row is a plain digit (no entry's letter): nothing.
- **The party-list click** h0:284ac (the menu core's gadget): the clicked row from h0:3e562, the current member's
  index counted from the head; a click on the current member sets `-0x63d6(a4)` (answered as 0x53 in input modes 7 /
  0xd, h0:28b2e) and signals 0x14; else 0x85 to the pick (or, in Order's Place mode, h0:fb2: the member down one, the
  last to the head) until the clicked row is current, then the same redraw flag as the hook. Not after an action: section 7's
  "after an action" was wrong. Select mode: the Client's click picks by name (same result). **Place mode, settled
  s164**: the member is stepped down (wrapping) until it stands on the clicked row, so one click puts it there (the
  others keep their order); the Client's own click moved it one place towards the row. Ported under the Amiga art
  (`CampScreens.Order`).

**Ported (s126 (a))**, under the Amiga keys whatever the art: `ExploreScreen.CotabAmigaCommandPick` from `PickMember`
(keypad 7 / 1 previous / next, keypad 3 / 9, Tab, Backspace, backtick the head, nothing else; keys with a Client
meaning keep it, the s50 rule: Escape, Return, the arrows and keypad 8 / 2 / 4 / 6); `ChoiceRequest.CotabAmigaPlaceKeys`
(Order in Place mode, `CampScreens.Order`, `ExploreScreen.CotabAmigaPlaceAnswer`: keypad 7 / 1 move the member up /
down); the start menu (`PartyMenuScreen`, Curse under the Amiga keys): keypad 7 / 1 only, not the digits' row. Home /
End, the pad's shoulders and PoR's left Shift / left Alt stay Client keys. Tests: `CotabAmigaCommandLineTests`,
`PartyMenuScreenTests.Cotab_amiga_start_menu_picks_with_the_keypad_only`.
- **Return on the command line, settled s164** (with section 7.3's filter link): the filter takes 0x0D first and the core
  hands it back flagged, so the switch h0:2bf4e sends it to the pick: on the Amiga, Return on the 3D line makes the
  first member current and runs no command. The Client keeps Return's own meaning (the s50 rule: the lit word).
- **No current member, settled s164**: the hook tests the current member first (h0:17266), so with members but none
  current keypad 7 / 1 and J do nothing; the Client's start menu does the same under the Amiga keys (whether the
  program can reach that state is not read; the guard costs nothing).
- **J, ported s164** (the s163 rule, as SotSB's): under the Amiga keys J / j toggles free training with no word, with
  a current member only (`PartyMenuFlow.CotabAmigaFreeTraining`, `RunCotab`); it offers Train and Human Change Class
  without the hall and is cleared at each entry. Train with it (`CotabTraining.Check(amigaFree)` / `Train`, h0:168e8):
  no status refusal, no gold check and no fee, a held class short of its next level trained with its XP raised to that
  level's (h0:16bfa, then the two-levels-up cap as before), no hall test (the trained class whatever the hall, the
  second pass still keeps one class). DOS's debug flag (DS:75A1, J with the word) does the same in `tpov_00a7:4d07`
  (read s165, `cotab-start-menu.md` section 3 J) and the Client trains with it the same way. Tests: `CotabAmigaFreeTrainingTests`,
  `PartyMenuScreenTests.Cotab_amiga_start_menu_picks_with_the_keypad_only`,
  `CotabAmigaCommandLineTests.Place_click_moves_the_member_to_the_clicked_row_on_the_amiga`.

### 7.3 Shop, temple, loot, Return and the filter link (s164)

Read with capstone over the same image; not run in FS-UAE.

- **The filter link** (settles section 7's `[?]`). h0:28756 resets the element list (h0:4355e: count `-0x4608(a4)` = 0) and
  calls the builder h0:28370, which registers the filter first: h0:43576(7, filter, 0x14, 0). h0:43576 reads a tag
  list (table h0:436dc, tags below 0x2B): tags 1–8 open a new 0x20-byte element of that kind (handler from the table
  at `-0x502c(a4)`; kind 7 takes one long, the filter, into +4), 0x10–0x16 set bit (tag − 0x10) of +0x1C, 0x18–0x1E
  clear it, 0 ends. So the filter is element 0 with bit 4 set; the words follow (h0:282a8). The event wait h0:437f8
  reads a waiting key (h0:41ef0 / 41ef8) and sends it (message 5) to each element in index order; the kind-7 handler
  h0:434f0 calls the filter(index, key) when the element is not off (+0x1C bits 0–1 clear); the first taker gets
  messages 0x13 / 1 / 4 / 0x1B and, with bit 4, its index is the answer. A key no element takes beeps (h0:426a2:
  channel 0, period 0x2F8, volume 0x7F, 8 ticks) and the wait goes on (h0:28806 loops while the answer is below 0,
  running the menu's animation meanwhile). A key the filter takes therefore answers 0, h0:289c8 reads the key word
  `-0x4c8a(a4)` the filter stored, as SotSB's h0:29cce → h0:4856e (settled there s163).
- **The menu routine's arguments** h0:29122(prompt, words, b3, b4, b5, b6, b7, &flag): b3–b6 go to the builder by
  reference, b6 (the "argument 4" of section 7) picks the filter h0:2819c (non-zero) or h0:281fe; b7 goes to h0:289c8 →
  h0:28806 as the animation flag (the loot 1, the shop 0). h0:29300 (Appraise, the overland helper) builds the same way.
- **Return** (0x0D, 1–0x1A): the filter is offered the key before any word, and takes it; the words take their own
  first letter, so none would. The core reads 0x0D, sets the flag (below 0x20). The helper h0:d74c then hands it to
  the pick (the head, section 7); the venue loops below have no 0x0D case: Return does nothing in any of them, as Escape in
  the shop and temple (DOS's "a pass that runs nothing", `shop-format.md`). Client: Return keeps its s48 / s50 meaning
  (the lit word), on the exit questions too.
- **The venue menus** all call h0:29122 with (3, 5, 1, 1), so the filter is in force, and switch on the byte without
  testing the flag (P, and the temple's H, test the variable the flag pointer names, as DOS's plain-key test):

  | Menu | Call | b7 | Cases |
  |---|---|---|---|
  | Shop h0:2ea60 | h0:2eaee | 0 | A B E P S T V, 0x85 / 0x87 → pick (h0:2ec02 / 2ebf4) |
  | Temple h0:37004 | h0:37054 | 0 | A E H P S T V, 0x85 / 0x87 → pick (h0:37170 / 37162) |
  | Loot h0:2d8d2 | h0:2d9ea | 1 | 0 and E Exit, D P S T V, 0x85 / 0x87 → pick, party list after (h0:2db24 / 2db0e) |
  | "Take:" h0:2d7fc | h0:2d83a | 1 | 0 and E leave, I M, 0x85 / 0x87 → pick (h0:2d872 / 2d864) |
  | Appraise (gems / jewels) | h0:2ad94 (h0:29300) | 0 | 0 and E leave, G J; no pick |

  A flagged byte is 0x80 + the low bits (or 0 for Escape / backtick, or a control code), never a letter, so no
  extended key answers as a letter (DOS's s51 / s53 rules are off), and the keys are: keypad 7 (0x87) the previous
  member, keypad 1 (0x85) the next (both wrap, h0:237a2); every other direction, Tab, Backspace and the Ctrl-letters
  nothing (no head, unlike the helper); Escape and backtick (0) leave the loot, "Take:" and Appraise (the loot's
  question first when treasure is left), nothing in the shop and temple; plain G / O and the digits' row are no
  element's key (the beep). The exit questions ("~Yes ~No": shop h0:2ebbe, temple h0:3712c, loot h0:2dad8) go through
  the helper h0:d74c, so section 7's keys hold there.
- **The Select / Exit pick** h0:1be70(prompt, b, &pick) (callers: Heal Whom h0:23a94, Cure Whom h0:23b5e, Trade
  h0:22b4e / "Trade to?" h0:232d6, "Cast Spell on whom" h0:3039a, all b = 1; "Who will try to disarm?" h0:20214,
  b = 0): the words "Select Exit" through h0:29090 (as h0:29122, input mode 7, (3, 5, 1, 1), the filter; animation
  in game mode 2 or 6). A flagged answer: 0x85 the lit member's link, else the head; 0x87 from the head the last,
  else the member whose link is the lit one (both wrap, as h0:237a2); every other flagged code nothing. A plain E
  (b = 1) clears the pick. The loop ends on E, S or Return (0x0D, flagged, after its pass changed nothing: the pick
  kept); the 0x1B / 0x60 tests are dead (the routine gives 0), so Escape and backtick (0) do nothing: no clearing,
  unlike DOS's Escape (00BA:2DD6). With b = 0 E ends with the pick kept: the only b = 0 caller is ECL WHO.
- **WHO, read s165** (h0:201bc, capstone): the ECL handler. The text box cleared ((1, 17)–(38, 22) via A4 −0x7c32);
  the script's string, compared (A4 −0x74ee) with the trap script's 36-character disarm question (h0:20e49), is
  swapped for the program's own 23-character one (h0:20e6e) when equal; then the pick h0:1be70(prompt, 0, &current)
  and the party list. So the disarm question is the script's (ECL4 block 33 $8EC7, its WHO), which DOS asks too:
  there the 36 characters, a space and the lit SELECT cut at the screen's edge ("SEL" in columns
  37–39, DOSBox-X s165, test save `cotab_test_save.py GAME GAME/SAVE B --script 33 --pos 0,0,0 --vector 4=0x8EC7`, Load
  B, Begin); the Amiga shortened it so "Select Exit" fits. **Client**: the WHO is the DOS one (`ClientPlayer.PickCharacter`);
  Curse's menu line now cuts a word at column 40 as DOS (`ExploreScreen.DrawLine`; it dropped it), the same screen as
  DOSBox-X on that save (the Amiga's own menu line differs at the edge, read s173: each word is one `ALWAYS.TLB` button,
  tile 0x20 + 2 · length, 0x58 / 0x5A for 19–22 / longer, + 1 lit, its text centred in the button clipped to the clip
  box (at its own column until the box passes x 320), so a word ending at column 39 or later moves left and a word
  from column 41 is not drawn; `shop-format.md` "Past
  column 39"; not built, the Amiga interface art is not imported); under the Amiga keys E ends the pick with the member kept (`ChoiceRequest.EndsOnE`,
  `CotabAmigaShopKeysTests.Who_ends_on_e_with_the_pick_kept_under_the_amiga_keys_only`). The Amiga's wording is not
  imported (Curse's Amiga import reads no program text: every Curse text is DOS's).
- **Client** (under the Amiga keys, Curse): `ExploreScreen.CotabAmigaVenueAnswer` on these six menus (keypad 7 / 1
  on the five that pick, backtick the cancel entry where `ChoiceRequest.ZeroLeaves`: the loot, "Take:", Appraise),
  and their DOS extended-key letters, G / O and the digits' row off. The s50 rule keeps the Client's Return, Escape,
  arrows and Home / End: in the Select / Exit pick Escape still clears the pick (`MemberPick`, DOS's meaning; the
  Amiga's does nothing). Tests: `CotabAmigaShopKeysTests`. DOS unchanged.
