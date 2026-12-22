# Death Knights of Krynn, Amiga v1.0: the art

Read s231 (lane AA) in the unpacked program (118 hunks, `hN:offset` as in the project `dkokamiga10`). The disks are unpacked
into `GOLDBOX_DKK_AMIGA_DIR` by `tools/scripts/test_data.sh`. Code: `DkkAmigaArt` (pens, tiles) over Champions' decoder
`CokAmigaArt`, `DkkAmigaArtImport` (module); tests `DkkAmigaArtTests`. What is not said here is as in `cok-amiga-art.md`.

## 1. Containers and unpackers

- `.DAA` as Champions': 9-byte index entries (DAX rule), 6-byte ones for PIC and SPRIT (IFF ByteRun1). The two unpackers
  are Champions' own code: `h93:c` (ByteRun1) equals its `h88:c` byte for byte, `h6:bac` (DAX rule) its `h28:9dc` but for 9
  bytes of relocated addresses. So Champions' oracle (`cok_amiga_art_oracle.py`) stands for both; every block here unpacks to
  exactly its stated size.
- One set of banks: every id has one picture. PIC 5, 24, 60, 78 and 96 are on both disks, the same; so are the common files.
- Not art: `pointers.daa` (mouse pointers), `gothic.lbm` (font), `globals.daa` (the packed start values of the program's
  global data hunk h4, 0x7FEA bytes, unpacked at start-up from `h6:69e`: where to find the program's tables).

## 2. Picture layouts

- Stills (`h25:99e`): 9-byte header, 32 colours, five planes. Unlike Champions' this holds for the 8X8D tiles too.
- Animated (`h49:31a`, header `h49:7a0`): the header is 94 bytes, with ten packed sizes (Champions 86 and six). PIC's later
  frames are XORed onto the first (`h49:2d0`); SPRIT's are whole pictures (`h49:cf0` skips the XOR).
- Titles: ILBM, five planes: `Title0` = DOS TITLE 1, `Title1` = 2, `Title1A` = 3, `Title1B` = 4. The last three share a palette.
  1A has 88 rows where DOS has 80, its lettering four rows lower; both go to screen row 88 (`h9:b36` on), and all 88 are kept.

## 3. Pens and palettes

- Pen 0 black; 16 see-through (chosen in `h49:90a` and by the callers of `h25:99e`); 17 to 31 the EGA colours 8, 7, 15, 4, 5, 6, 2, 1, 9,
  10, 11, 12, 13, 14, 3 on every picture; 1 to 15 the picture's own.
- 8X8D, BACK and the party icons use EGA pens only: their documents have DOS's numbers and palette (see-through 13 in walls).
- The other families keep their 32 colours. See-through moves to 0 where DOS has it (CPIC, COMSPR, SPRIT); black then stands at 16,
  in a sprite at 13, which the drawers turn black.
- CPIC, COMSPR, DUNGCOM and WILDCOM share one set of colours: all fights use at most three palettes with the
  party's (a test holds it), inside the Client's six runs.

## 4. Ids against DOS

| Family | Pairing |
|---|---|
| 8X8D | DOS set n (1 to 7, 256 tiles) = blocks n, n + 20, n + 40, n + 60. The same pixels but 7, all in the last byte of the 256th tile. 202 differs in places, 203 has a tile more, 204 is the same; 201 (font) is not there |
| WALLDEF | all 7 records are DOS's byte for byte: no layout documents |
| BACK, SKYGRND | in `BACK1.DAA`: BACK 1, 2, 3, 4, 5, 6, 7 = 1, 3, 4, 6, 8, 9, 10; SKYGRND 1, 2 = 11, 0. Pixel for pixel, but BACK 6 has other ground under the same sky. Amiga only: 2, 5, 7, 12 |
| PIC | all 42. Other frame counts (Amiga, DOS): 7 (6, 7), 9 (6, 8), 16 (3, 4), 24 (3, 4), 26 (4, 3), 29 (6, 4), 30 (3, 4), 76 (6, 7) |
| BIGPIC | 112 to 115 |
| SPRIT | 15; DOS's 72 is not on the disks. The door 98 has 3 frames, DOS 1: the likest is taken. A frame is the whole 88 x 88 view |
| CPIC | all 106. 0 is 48 wide (last column empty, DOS 40); 45, 49, 173, 177 have 24 rows (DOS 25) and are redrawn |
| COMSPR | all 44 |
| DUNGCOM, WILDCOM | DUNGCOM item for item; WILDCOM has 45 items, DOS 38 (the first 38 pair up; the rest are a table, chair, clouds, statue, bodies) |
| CHEAD, CBODY | `chars.lbm` (small), `chart.lbm` (large), Champions' cells (`cok-amiga-art.md` 5a). Every body and attack fits its own cell best; heads 1, 7, 13 of the large sheet stand a pixel left of DOS's. No cell: ids 0, small heads 12 and 13 |

- Party icon builder `h69:e5a` (loader `h6:dbc`): head = record +0x79, cell n + 62; weapon = +0x7A, cell n, attacking n + 31; size = +0x7C (1 =
  `charS`, else `charT`); 0 is raised to 1 in the record; weapons from 0x20 up are whole figures from `charT` (`h69:1166`), which DOS lacks.
  The mask is made from pen 16 (`h69:1156`, `h25:6f6`), so pen 0 is drawn. The colour bytes from +0x7E replace pens as 16 + nibble,
  so they count in the Amiga's pen order [?] (the table of replaced pens, `h4:6634`, is in the packed data and was not read); the
  documents have DOS's numbers and are recoloured by DOS's rule.
- There are no HEAD, BODY or RANDCOM files. `BORDER` 99 is not used (the shell's frame stays).
- DOS's 8X8D 1 to 7 count 255 tiles and hold 256, so `PorArtCodec` keeps them as data blocks and there is nothing to
  overlay: the import lists them and DOS's (same) tiles are drawn. If the DOS import writes them as pictures, documents follow by themselves.

## 5. Behaviour that differs from DOS (not taken over)

- Backdrop (`h14:594`, `h14:1274`): indoors by wall set 1, 2, 3, 4, 5, 6, 7 = block 1, 4, 3, 4, 8, 6, 10, so sets 2, 3, 4 and 6 show
  another picture than DOS, which takes the BACK block of the set's number; outdoors block 0, with the stars 12 over it from
  hour 14. DOS (`tpov_00f7:0177`): SKYGRND 2, with SKYGRND 1 over it after hour 13. The module keeps DOS's choice.
- Delays: the program waits a frame's delay (x 10 - 10 ticks, `h10:7fc`) before showing it, DOS after, so the import moves each one
  frame back. All are stored as 1 (at once) but PIC 96's (1, 20, 10); "at once" lasts as long as drawing took on
  the machine, so these frames take the delay of the DOS frame they are most like. That choice is ours. [?] the real Amiga pace.
  The unit is DOS's: PIC 96's three frames have 20, 10, at once here and 20, 8, 2 on DOS.

## 6. "Best" (sheets of DOS beside Amiga, s231)

| Category | Best | Why |
|---|---|---|
| picture | Amiga | repainted in 32 colours: faces, dragons and skies shaded, where DOS dithers |
| sprite | Amiga | the same figures, shaded |
| icon | Amiga | shaded, some redrawn; party icons with a black outline |
| combatGround | Amiga | stone and trees in natural colours |
| title | Amiga | clearly finer |
| wall | Amiga | DOS's pictures; only BACK 6's ground and a few tiles of 202 differ |
