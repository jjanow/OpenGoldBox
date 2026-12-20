# Pools of Darkness (DOS v1.10) art: the VGA 256-colour blocks

Status 2026-12-12. Read from the program (`GAME.EXE` + `GAME.OVR`, Ghidra project of `pod110.export`, see
`/home/administrator/snap/ghidra/common/pod110/README.md`) and checked against every block of every art file of the
v1.10 install. Addresses: `SSSS:OOOO` is a segment of the loaded image (`root` segments as loaded at base 0, overlay
units at their `tpov_NNNN` segment), DS is paragraph 0x9E7. Engine code: `src/GoldBox.Data/Pod/PodArt.cs`
(decoders and encoders), `src/GoldBox.Data/Module/Pod/PodArtImport.cs` (the module's `art/dos/`). Tests:
`tests/GoldBox.Core.Tests/PodArtTests.cs`. The DAX container is PoR's (`dax-format.md`); everything below is about the
bytes of one unpacked block. Survey context: `survey-pod.md` section 4, `dos-graphics-survey.md`.

PoD ships **one** art set, VGA 8-bit. The EGA and Tandy modes reduce it at load time with a per-block table (section 4).

## 1. Families

| File | Blocks | Format | Shape | Colours (first..last) |
|---|---|---|---|---|
| `PIC1` | 49 | animation | 88 × 88, 1–8 frames | 32..255 (224) |
| `SPRIT1` | 29 | animation | 88 × 88, 3 frames | 32..255 (224) |
| `BIGPIC1` | 7 | still | 304 × 120 | 32..255 (224) |
| `CPIC1` | 244 | still | 24 × 24, 48 × 24, 24 × 48, 48 × 48, 72 × 48 | 144..255 (112) |
| `CHEAD` | 28 | still | 24 × 10, 24 × 8 | 96..143 (48) |
| `CBODY` | 128 | still | 24 × 24 | 96..143 (48) |
| `COMSPR` | 44 | still | 24 × 24 | 64..95 (32) |
| `DUNGCOM` | 6 | still | 26 items of 24 × 24 | 32..63 (32) |
| `WILDCOM` | 3 | still | 40 items of 24 × 24 | 32..63 (32) |
| `BACK1` | 6 | still | 88 × 88 | 144..175 (32) |
| `SKYGRND` | 4 | still | 88 × 88 | 144..175 (32) |
| `BORDERS` | 4 | still | 11 items of 8 × 8 | 16..31 (16) |
| `CURSOR` | 1 | still | 8 × 8 | 0..15 (16) |
| `TITLE` | 3 | still | 320 × 200 | 0..255 (256) |
| `8X8D0` | 2 | block 201 font, block 202 still (20 items of 8 × 8) | | 202: 0..15 |
| `8X8D1` | 6 | still, 32-byte tail (below) | 256 items of 8 × 8 | 32..143 (112) |
| `WALLDEF1` | 6 | not art: 2,340-byte wall-set records (kept raw) | | |

570 blocks in the 17 files. The colours a block owns are a range of the 256-entry screen palette; its pixels may also
use colours outside it, mostly 0–15 (the EGA set, which `CURSOR`'s and `8X8D0` 202's palettes hold: the standard EGA
colours in 6-bit form) and 16–31 (`BORDERS`). Pixel values are screen indices, never relative to the range.

## 2. Still blocks (every family but PIC, SPRIT and the font)

Read by `root:1CE9` (= `01C3:00B9`), called only from the still loader `01C3:0352` (name, id, transparent colour,
flags; it fetches the block through `05C3:0915`). Its callers, by the name string loaded before each call: `title`
(`tpov_003d`, three calls), `cursor` (`tpov_0079`, transparent 13), `bigpic1` (`tpov_0111`), `skygrnd` and `back1`
(`tpov_012a`), `CBODY`, `CHEAD`, `CPIC1` (`tpov_013e`, transparent 8 or 0), `8x8d1` / `8x8d0` / `borders`
(`tpov_017e:004B`, transparent 13, flag 1). `DungCom` (and by the same path `WildCom`, its name not traced: presentation, not chased s193) goes
through `tpov_013e:0022` and `COMSPR` through `tpov_013e:0182`, which reach `01C3:0352` in the same unit.
Little-endian:

| Offset | Size | Field |
|---|---|---|
| 0 | u8 | height (rows) |
| 1 | u8 | width / 8 |
| 2 | i16 | x (stored in the picture at +4) |
| 4 | i16 | y (+6) |
| 6 | u16 | item count |
| 8 | u8 | first colour f |
| 9 | u8 | colour count − 1 (n = value + 1, so 256 fits) |
| 10 | 3n | palette: 6-bit R, G, B for colours f..f+n−1, copied to the screen palette shadow DS:D51E + 3f |
| 10+3n | n/2 | EGA remap: byte k gives colour f+2k (high nibble) and f+2k+1 (low nibble) an EGA colour, stored in DS:D81E[f..] |
| 10+3n+n/2 | 4 (32 when f = 32 and n = 112) | tail, skipped by the loader (presentation, not chased: s193) |
| … | count × height × width | items, chunky 8-bit, row by row, items back to back |

- The tail is skipped, not read: the loader advances 5 past the last remap byte, or 0x21 when `f = 0x20` and
  `n = 0x70` (exactly the `8X8D1` wall-tile blocks, which is the survey's "28 bytes longer"). Its values: all
  zero except `CURSOR` (`4E 22 2D 9F`) and the six 8X8D1 blocks (32 bytes each, varied).
  `00 55 AA FF` in the animations' tail reads as a 2-bit-per-colour ramp, so the tail may be a CGA map (PoD has no
  CGA mode; presentation, not chased: s193). The module keeps it as-is.
- VGA mode (DS:8834 = 2): `01C3:03FF` copies each item's `height × width` bytes unchanged (`01C3:0752`).
- Every still block of the 16 art files matches this layout to the byte (no bytes left over).

## 3. Animations (`PIC1`, `SPRIT1`)

Read inline by the encounter-picture loader `tpov_0111:01F1` (the name's first letter `S` sets DS:AA15, the sprite
flag). Little-endian:

| Offset | Size | Field |
|---|---|---|
| 0 | u16 | height |
| 2 | u16 | width / 8 |
| 4 | i16 | x |
| 6 | i16 | y |
| 8 | u8 | frame count − 1 (DS:AA33, capped at 8 by the loader) |
| 9 | u8 | first colour f |
| 10 | u8 | colour count n (not n − 1) |
| 11 | 3n | palette, as for stills (DS:D51E + 3f) |
| 11+3n | n/2 | EGA remap, as for stills |
| … | 4 | tail, skipped (presentation, not chased: s193; `00 55 AA FF`, `08 95 AA FF`, `00 55 AA FC`) |
| … | u8 | base frame b (DS:AA31) |
| … | u8 | loop frame (DS:AA32): after the last frame the animation goes on from this one (`tpov_0040:1E4A`) |
| … | (frames) × 3 | per frame: u16 packed size (DS:AA1F[i]), u8 delay (DS:AA16[i]; where it is read was not traced, unit not chased: presentation, s193) |
| … | sizes | the frames' packed bytes, back to back |

- Each frame unpacks (`0116:00FF`) to exactly `height × width` bytes. The base frame is the picture; every other
  frame is an XOR delta: shown frame i = unpack(i) XOR unpack(b) (`0116:00D7`, applied by `0116:0000` in VGA mode or
  ahead of time for sprites and the EGA/Tandy modes).
- The frame packing is **not** the DAX container's: control byte c ≤ 0x7F copies c + 1 bytes; c ≥ 0x80 repeats the
  next byte **257 − c** times (c = 0x82 → 127).
- Re-packing: the encoder that reproduces all 168 frames of the 78 blocks byte for byte is: a run of 2 or more equal
  bytes (at most 127) becomes a repeat, everything else literals of at most 128, and the frame's last byte, when it
  is not part of a run, goes out as a literal of its own. That is inferred from the data, not read from SSI's packer;
  a block that would not re-pack the same is kept raw.
- Sprites: after composing, the loader swaps colours 0 and 13 (`tpov_0111:07FA`), so 13 is the see-through key on
  screen; the module stores the bytes as on disk.

## 4. The EGA / Tandy reduction (`egaFallback`)

The remap nibbles of a block are written to DS:D81E[f + i]. In EGA mode (DS:8834 = 0) `01C3:03FF` builds the four
bit planes of each 8-pixel group from DS:D81E[pixel]; in Tandy mode (1) it packs two DS:D81E[pixel] nibbles per byte.
The colours 0–15 map to themselves (`CURSOR`'s remap is `01 23 … EF`). The module stores the nibbles per colour as
`egaFallback` (colour f + i → entry i).

- **Checked (s176, lane B2):** PoD has an EGA mode (POOL4.CFG's graphics letter `E`, DS:8834 = 0); in DOSBox-X
  (`MACHINE=ega`) slot A's welcome picture PIC 148 is its composed base frame through DS:D81E, 0 of 7,744 pixels
  different (`PodEgaTable` (removed s194), `PodEgaTests`, frame `ega_welcome`). The text window and the menu row are the same cells
  as in VGA (the glyph routine's EGA branch root `5827` takes EGA colours). The window frame (layout `root:153b`,
  BORDERS 0) through its remap equals DOSBox-X's EGA frame cells, every pixel. Before any load DS:D81E holds 0..15
  for 0..15 (CURSOR) and 0 elsewhere (BSS) (presentation, not chased: s193). Tandy mode (1) was not run.

## 5. The font (`8X8D0` block 201)

Loaded by `047F:017C` (block 0xC9 of `8X8d0.dax`) into the buffer at DS:9D86, unchanged. `047F:01DF` draws character c
from the 8 bytes at 8 × c (after upper-casing and taking it modulo 64 when its first argument is set): 177 glyphs of
8 × 8, one byte per row, bit 7 the left pixel (from rendering the glyphs, which read as letters only that way; the
drivers' glyph draw was not read). The module writes it as 177 items of 8 × 8 with 1 where a bit is set.

## 6. The module (`PodArtImport.Import`)

`art/dos/<container>/<bank>/<id>.png` + `.json` (docs/module-format.md section 10), container and bank split from the
file name as for PoR (`ArtDocument.SplitName`: `PIC1` → `pic/1`, `8X8D0` → `8x8d/0`, `CHEAD` → `chead/0`), which is
how `GameModule` looks art up; PoD's digit is fixed, so each container has one bank. The shared reader
`PorArtCodec.Block` hands documents with a `format` to `PodArtImport.Block`, and `PorArtCodec.ReadFrames` returns null
for them (they are not EGA frames).
- Pictures are 8-bit indexed PNG with a 256-entry palette: the block's own colours at f..f+n−1 (6-bit v written as
  `v << 2 | v >> 4`), the standard EGA colours at 0–15 when outside the range, black elsewhere. `paletteRange` [f,
  f+n−1] says which entries the asset owns. Stills: one PNG, items stacked top to bottom. Animations: `<id>/<k>.png`
  per frame as stored (the base frame whole, the others the XOR delta), `delta: "xor"`, `baseFrame`, `loopFrame`,
  per frame `delay`.
- `egaFallback` (remap nibbles), `paletteTail` (the skipped tail bytes), `format` (`vga-still`, `vga-animation`,
  `font`) make the round trip: every block rebuilds to its bytes, else it is written raw.

## 7. Drawing in VGA (s176, `pod-view3d.md`)

- The loader's VGA branch (`root:202f`, DS:8834 = 2) copies each item's bytes unchanged and builds no mask; the
  see-through colour argument is stored at picture + 0x16. The masked draws (`root:23f4` → `root:448b`, `root:24f0`
  → `root:4541` → `root:4731`, flags bit 0 set) skip pixels equal to it; the plain draws (`root:43e8`, `root:46d2`)
  copy every byte, colour 13 included (unlike the EGA branch, which stores 13 as 0 under a mask). Checked pixel for
  pixel against DOSBox-X on the 3D view (`PodView3dTests`; code `VgaDraw`).
- A load writes the block's colours to the shadow DS:D51E only; what reaches the DAC, and when, goes through the
  per-screen copies DS:D21E (the 3D screen), DS:CC1E (the encounter picture), DS:CF1E (combat), DS:C61E / C91E (the
  backdrops): the table in `pod-view3d.md` section 4. The Client's model is `VgaPalette` (256 6-bit entries; 8-bit
  value v·4 + v/16, as DOSBox-X shows them).
- Colour cycling: the per-picture table DS:0CB0 (15 entries of four ranges: first, count, rate), picked by the picture
  id in `tpov_0111:0000`, rotated by `tpov_0111:0bd8` on the wait loop's clock: `pod-view3d.md` section 7 (oracle
  `pod_colour_cycle_oracle.py`). The rate counts hundredths of a second (`root:539d`, section 9).

## 8. Text in VGA (s176, lane B2; `PodText`)

- **Glyph** PoD `root:49cf(col, row, fg, bg, count, ch, upper)` (push order): nothing when col > 39 or row > 24, or no
  font loaded (DS:9D86); the glyph is ch, or with the flag UpCase(ch) (a–z only) mod 64; drawn count times from the
  column on (a byte, no further check). VGA branch PoD `root:5996`: the 8 × 8 cell at A000:(row · 320 + col) · 8
  (16-bit), font bit 7 the left pixel, set bits fg, clear bits bg (every pixel written). EGA `root:5827`, Tandy
  `root:5887` the same cells.
- **String at a cell** PoD `root:4b44(col, row, fg, bg, text)`: nothing when col > 39 or row > 39; each character
  through the glyph routine (count 1, upper case), the column a byte. The cursor is not moved.
- **Text-window print** PoD `root:4c88(x0, y0, x1, y1, fg, bg, clear, text)` with `:4bd3` (word) and `:4c4e` (space
  skip): PoR's / Curse's print (`TextWindow.PrintDos`) with the colours as arguments, the background included, and y0
  limited to 24. Delimiters DS:0E04 = ! , - . : ; ?; the cursor DS:9D92 / DS:9D93; the page prompt PoD `root:5715`
  (key flush, row 24 blanked, the prompt DS:0E12 at (0, 24) in 15 on 0 through `root:531e`, a key of CS:0B0E, row 24
  cleared); typing (DS:8815): Delay(3 × global byte 0x11) after each glyph. The branch at `:4e43` (drop a word's
  trailing space) is dead: it tests equality right after a greater-than. A word ending at character 255 hangs (the
  byte counter wraps), as PoR's: fixed by the PoR rule (`OriginalWordEndHang`).
- **PRINT / PRINTCLR** PoD `tpov_0040:09e9`: box (1, 17, 38, 22), fg = global byte 0x38 ($0039; 0 or above 15 → 10),
  bg 0; PRINT (opcode 0x11) keeps the cursor and does not clear; PRINTCLR sets the cursor to (1, 17) and clears.
- **Menu line** PoD `tpov_0108:025a` (nested in the menu routine `tpov_0108:1009`): the line from the first column
  (the prompt's length) on row 24 (row 23 when the line holds '@', `:1041`); '@' clears the rest of the row (CLEARBOX)
  and starts the next; the current entry's range in 0 on DS:AB38 (15) when DS:AB38 ≠ 0; hotkeys ('0'–'9', 'A'–'Z',
  CS:023A) in DS:AB38 on 0; the rest in DS:AB36 (10) on 0; CLEARBOX to column 39 after the line. Ranges
  `tpov_0108:0135`: the first hotkey starts entry 1, every later hotkey ends the entry two characters before it and
  starts the next, the last ends at the line's end; the count at [bp−0x17A], the '@' entry at [bp−0x188].
- **Page prompt** PoD `root:5715`: row 24 blanked (40 spaces, 0 on 0), the prompt DS:0E12 in **0 on 15** (inverse:
  `root:531e` hands its 0, 15 to `root:4b44` as fg, bg), a key of CS:0B0E (Return, Escape), row 24 cleared. The menu's
  prompt is drawn by `root:4b44(0, 24, DS:AB37, 0, prompt)`; the menu's current entry DS:AAE5 is 1-based (`MenuLine`
  takes it − 1).
- Oracle `pod_text_oracle.py`: 150 glyph draws (screen SHA-256), 403 prints (44 hanging), 100 strings, the page prompt
  run whole, 150 menu lines with their ranges equal `PodText` (`PodTextTests`); DOSBox-X: slot A's welcome text and YES / NO menu (rows 17–22 and 24) 0 pixels
  different in VGA and EGA.
- Seams for the Client: the menu routine's idle timeout (DS:AAE8 / AAEA hundredths → answer DS:AAEC), its key and
  mouse handling, and the line builder `tpov_0108:0e07` (entries filtered through the key table DS:AB0E) are not ported.

## 9. Picture animation and sprites (s176, lane B2)

- **Clock** (`PodPictureAnimation`): the menu routine `tpov_0108:1009` plays the encounter picture while it waits. At
  its start the time is taken (`root:539d`: DOS GetTime as hundredths since midnight, h · 360000 + m · 6000 + s · 100 +
  hundredths); a sprite (DS:AA15) never animates; with the animate argument set and the current frame DS:AA34 > 0 that
  frame is drawn again (`tpov_0111:00a8`) and a picture with DS:AA33 < 2 stops (with frame 0 the check is skipped).
  Each pass of the key wait: when the time since the last step is at least delay[AA34] × 10 hundredths, AA34 + 1 (past
  AA33 the loop frame AA32), drawn, time taken; a frame whose delay is 99 stops it until the next menu. So the
  per-frame byte counts **tenths of a second**. The loader `tpov_0111:01f1` clears DS:AA16..AA34 first (AA34 = 0).
  DOSBox-X: PIC 7 (delays 10, 3, 3, base 1, loop 0) shown in the welcome's place (PIC1.DAX index entry 148 aimed at
  block 7): its three frames equal the composed frames (0 of 7,744 pixels each) and 30 shots 0.21 s apart fit the
  rule on DOS's 18.2 Hz clock (29 of 30, the shot times jitter; a ×1 or loop-to-base model fits far fewer)
  (`PodAnimationTests`). ECL CALL's picture step `tpov_0040:1e4a` (CALL answer 3) draws the current frame and steps it
  with no clock (`CallStep`).
- **Sprites:** SPRIT 27 frame 1 at Kuto's gate (the `dragons` save) equals DOSBox-X on all 3,184 drawn pixels after
  the swap `tpov_0111:07fa` (without it more than 1,000 differ) (`PodSpriteTests`). The distance n = param + 1 comes
  from `tpov_0055:046d` (not ported).
- **Fades:** none. Every DAC load is `root:3b54` (a straight copy through `root:47bd`), none in a stepping loop.

## 10. Combat icons, unit `tpov_013e` (s176, lane B2; `PodCombatIcons`)

- Table DS:9DC4: per icon slot two far pointers (pose 0 at + 8 · slot, pose 1 at + 4), freed by `tpov_013e:0101`.
- **Loader** `tpov_013e:0182(name, block, slot)`: a name starting "CHEAD" / "CBODY": a last character 'T' (upper-cased)
  adds 0x40 to the block, the last character is dropped; pose 0 = the block (see-through 8), pose 1 = the same block
  for "CHEAD", else block + 0x80. "COMSPR", "ICON", "CPIC" ("CPIC1"): block and block + 0x80, see-through 8; "CPIC"
  then keeps the colours 144..255 for the fight (`root:3acd(DS:CF1E, 0x90, 0x70)`). Any other name: name + "1",
  block and block + 0x80, see-through 0, each recoloured by root `3051` with the maps DS:3DC8 → DS:3DD8. All loads
  through the still loader root `1f82` with flags 1.
- **Draw** `tpov_013e:04b3(row, col, facing, pose, icon)`: a null pose draws nothing; facing < 4 as it is, else a
  mirrored copy (root `35d4` alloc, root `263c` VGA: each row reversed; the see-through byte copied); root `24f0`
  masked at cell (3 · col, 3 · row), i.e. pixel (8 + 24 · col, 8 + 24 · row).
- Oracle `pod_combat_icon_oracle.py`: 300 loads, 200 draws equal. DOSBox-X (`dragons_fight`): the terrain DUNGCOM 1
  items 3 / 4 on that grid (seven cells, 0 differ) and a party head CHEAD 70 mirrored at cell (1, 0) (0 differ). The
  bodies are recoloured per member (root `3051` with the member's map): the build below (s183); the fight map's drawing
  is the Client's `PodCombatDrawer`.
- **Member icon build** `tpov_006e:07ff(flag)` (s183, lane X2; `PodMemberIcon.Build`) on the current record DS:9CEE:
  the loader `tpov_013e:0182` puts "CHEAD" + DS:09B5[+0x19D] (01 'S' 'T' 04: only size 2 reads 'T'), block +0x19A, in
  slot 11, and "CBODY" + the same letter, block +0x19B, in the record's slot +0x19C; per pose the merge
  `tpov_006e:0723(body, head)`: over the head's item size, in VGA each head byte other than the head's see-through
  byte (+0x16) is copied into the body, in EGA / Tandy ORed into it, and the masks ANDed when the body has one; then
  with a flag other than 0 both body poses are recoloured by root `3051(picture, 0, 0, to, from)` with from = 0..15,
  to = 0..15 but to[DS:6DDD[i]] := the low nibble, to[DS:6DDD[i] + 8] := the high nibble of +0x19D + i (i = 1..6,
  DS:6DDD = 1 2 3 4 6 7); slot 11 freed (`tpov_013e:0101`), the key buffer flushed (root `6a11`).
- **Recolour** root `3051(picture, random, index, to, from)` (`PodMemberIcon.Recolour`): the item at index (a negative
  index is 0: the "< 0, every item" test is made again inside the colour loop after the index was set to 0, so only
  item 0 is recoloured and copied back) is read as it was and written to a copy (root `35d4`, zeroed), moved back at the
  end, so the colours do not chain. For each i with from[i] ≠ to[i]: mode 0 (DS:8834, planar, the plane bits DS:3DBC =
  1 2 4 8): per group of 4 plane bytes a mask 0xFF or (random) Random(256) AND Random(256), the pixels of colour from[i]
  take to[i]'s bits; mode 1 (two pixels a byte): each nibble equal to from[i] (random: and Random(4) = 0, drawn only on a
  match) becomes to[i]; mode 2 (VGA): each byte equal to from[i] becomes to[i] unless from[i] equals the copy's +0x16,
  which is 0: colour 0 is never recoloured; no random draws. DS:B16D := the index when some entry differs. Curse's
  `root:3853` had CGA, EGA and Tandy; PoD drops CGA and adds VGA.
- **Flight picture** root `3d50(slot)` / `3ba2(mirror, item, pose, slot)` (`PodCombatIcons.Compose`): neither tests
  a nil pose or a pose of another size than DS:AEE0's items, and shipped data never gives one (s214): `3d50` is called
  only for slots 0x11 (`tpov_00bb:137d`, `:1b57`), 0x12 (`:3775`, `:3789`) and 0x1E (`:1373`, `:5f73`); the fight start
  `tpov_0065:1c1e` (loop `:1c64`-`:1c92`) loads COMSPR block i and i + 0x80 into slot 0x0D + i for i = 0..0x15; DS:AEE0
  is made at `:1d43`-`:1d57` as 4 items of 24 rows × 3 groups (576 bytes each), and all 44 shipped COMSPR blocks are
  24 × 3, one item. Not an original bug in play (a latent missing check); the port's nil / short-pose handling is
  defined behaviour for module data.
- Oracle `pod_member_icon_oracle.py` (GetMem handing out 0xEE-filled memory): 400 recolours (modes 0..2, random on /
  off, negative indices on pictures of 1..3 items) and 200 builds (modes 0..2, flags, masks) equal
  (`PodMemberIconProgramTests`). DOSBox-X (`dragons_fight`): the members' icons built with the flag set equal the
  original's cells (`PodCombatDrawerTests`).

## Open (presentation, not chased: s193)

- The tail after the remap (4 bytes; 32 in 8X8D1): skipped by every loader read so far; a CGA-like 2-bit map.
- `INTRO.BMA`/`.ACF` and `FINAL.BMA`/`.ACF` (VACE animations, played by `VACE.EXE`): not decoded, out of scope here.
- `VGA.DRV`/`EGA.DRV`/`TGA.DRV` draw the converted pictures; their drawing code was not needed for the decode.
- EGA: Tandy mode not run; DS:D81E's content before any load (beyond CURSOR's 0..15) not checked.
- Sprites: only SPRIT frame 1 (the nearest) compared with DOSBox-X; frames 2 and 3 (distances) not.
- Combat: the caller that runs `tpov_006e:07ff` with the flag set before a fight not read (the DOSBox-X frame shows the
  flag set); the menu routine's line builder `tpov_0108:0e07` and idle answer not ported.
