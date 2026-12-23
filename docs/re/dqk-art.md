# The Dark Queen of Krynn: art

DOS v1.1. Addresses are retrore's (project `dqk`), "0x5B0F" style ones flat in the same project. The container and the part
kinds: `survey-dqk.md` section 5. Code: `src/GoldBox.Data/Dqk/DqkArt.cs` (decoder), `src/GoldBox.Data/Module/Dqk/DqkArtImport.cs`
(module). Tests: `DqkArtTests`, `DqkArtImportTests`.

## 1. Where a part is drawn

- The part header's two words are **y, then x**, and the drawer `1000:744c` subtracts them from the place it is given: a part with
  (-60, -8) belongs 60 down and 8 across. The survey had them the other way round.
- **Kind 0x19 is a list** (`1000:744c` calls itself for it): rows of 6 bytes, u8 part, u8 count, i16 y, i16 x, each drawn from the
  list's own place. The count is read again with every row. Four frames of PICC 160 are lists of its part 2 (the same frame
  shown again); FRAME 20, 21, 22 are the three upright bars made of 8 x 8 pieces.
- **Look-up by id** (`1000:9809`): the first directory entry with the id. CPIC lists 87 and 215 twice with other pictures: the
  second pair is never shown. A name's trailing digit d is a second try at id + 100 d (`0000:9a8b`).
- **Part 1 of a library with a directory** is not in the directory and holds the file's own colours: COMSPR 64..95, CBODY
  96..143, CPIC 144..255 (Pools' ranges; DUNGCOM and WILDCOM hold the same colours there). In PICA, PICB and PICC it is a small
  library with a frame colour set.
- **Colours**: the program keeps the upper six bits of each gun (`1000:6261`). See-through is 0xFF in every kind.

## 2. Colour cycles (`1000:676e`)

At most twelve ranges are active. A range turns by one colour every *speed* ticks of the 72 Hz clock (`0000:af99` makes
hundredths of a second from it: x 100 / 72), starting at a random moment: flag bit 0 clear, the last colour comes to the front; set,
the first goes to the end.

## 3. Pictures and sprites

- **PIC** (`5000:5938`, drawn by `5000:58cc` at cell 3, 3): part 1 is the picture; frame k is part k + 1 drawn over part 1. The wait
  loop `0000:cdb8` steps a frame every 50 hundredths of a second, all pictures the same. After the last frame it goes on from frame
  0, or from 5 (PIC 14, 135), 1 (70), 3 (161): numbers in the loader's code (0x5B0F-0x5B51). Those with parts of 96 or 104 pixels
  (14, 70, 135) lap over the view's frame, which the wait loop then draws again.
- **BIGPIC**: ids 240 up (`5000:12f0`: a picture number below 0xF0 is a PIC).
- **SPRIT** (`5000:5ba5`): part distance + 1 at cell 3, 3, no animation.
- **BACK** at the same place. **TOPVIEW** (`8000:3d3d`, the area map): 1 + north 1, east 2, south 4, west 8 (walls), then four
  arrows from 17 by facing / 2.

## 4. Walls (`8X8DB` sets 1-9, `8X8DC` sets 10-17)

A set is 47 pieces of the finished view, not 8 x 8 tiles with a layout record. Three sets are loaded at a time; set s's colours 32..68
move up by 37 s (0x84F6C). The piece drawer `8000:4076(x, y, wall, place)` with wall 1..15 and place 0..9:
- set = (wall - 1) / 5, kind = (wall - 1) mod 5;
- p = place + 1; place 9 is p = 0, and kinds 2 to 4 use kind 0 there;
- kind 0, 1: part 10 kind + p + 1;
- kind 2, 3, 4 (doors, torches, openings): kind 0's part p + 1 first, then part 9 kind + p + 2 over it.

## 5. Titles and the ending

- **TITLE** (`5000:7df5`, `5000:7b6f`): eight screens of 8 seconds each. Screens 1, 2, 3 are TITLE 1 with 2, 3, 4 over it; screens 4 to
  8 are TITLE 5 with 6, 7, 8, 9, 10 over it. The later one's colours count. The space bar goes to the next screen, any other key ends them all.
- **FINAL** (`5000:7e7b`), at cell 1, 1; every step draws part 1, then the parts named; the unit is 0.36 s. The libraries
  play in the order 1, 3, 2.
  - Library 1: part 1, then 2 to 16, one unit each, one more at the end.
  - Library 3: 1 (2 units); 2 to 6 (2 each); 5 (1); 7 (2); 8 to 15 without a wait; three times 16 (1), 17 (1); 16 (3).
  - Library 2: a base with walkers 1, 2, 3 in turn and 4 to 14 beside them.

## 6. In the module

`art/dos/<container>/<bank>/<id>`, Pools' names (`pod-art.md` section 6), so `GameModule.ArtData` gives blocks `PodStill` and `PodAnimation` read:

| Files | Module | Format | Notes |
|---|---|---|---|
| PICA, PICB, PICC | `pic/1` | `vga-animation` | whole frames, x and y = where the picture starts from its cell, delay 5 tenths, `loopFrame` |
| SPRIT | `sprit/1` | `vga-animation` | on the 88 x 88 view |
| CPIC, CBODY, COMSPR | `cpic/1`, `cbody/0`, `comspr/0` | `vga-still` | pose 2 at id + 128 |
| DUNGCOM, WILDCOM, BACK, BIGPIC, TOPVIEW, GEN | `dungcom/0`, `wildcom/0`, `back/1`, `bigpic/1`, `topview/0`, `gen/0` | `vga-still` | |
| TITLE | `title/0` | `vga-still` | 320 x 200, see-through where the screen under it stays |
| 8X8DB, 8X8DC | `8x8d/1` | `vga-parts` | no WALLDEF: section 4 |
| FINAL, FRAME, ALWAYS | `final/0`, `frame/0`, `always/0` | `vga-parts` | FRAME's parts 41-44 are its other colours: `paletteSets` |
| GAME.FON | `8x8d/0/201` | `font` | 144 glyphs |

- `transparent`: the colour of see-through pixels, 255 unless a picture shows 255 itself. Pools' screens know theirs as constants (8, 13, 0):
  the Dark Queen's must read the sidecar (`GameModule.ArtSidecar`).
- `cycles` (from, to, rate in 1/72 s, down); `paletteBits` 8: the PNG has the file's full colours, a Pools block the upper six bits.
- `vga-parts`: one PNG a part, `<id>/<part>.png`; `ArtData` gives an HLIB library again.
- Left out: CPIC's second 87 and 215 (never shown) and the frame colour set in PICA, PICB and PICC. Everything else of the 19 files is in,
  and `DqkArtImport.Check` compares each part's pixels with the file.
- Mended: three places (`original-bugs.md`).
