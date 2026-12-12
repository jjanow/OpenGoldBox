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
(`tpov_017e:004B`, transparent 13, flag 1). `DungCom` (and by the same path `WildCom` `[?]`, its name not traced) goes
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
| 10+3n+n/2 | 4 (32 when f = 32 and n = 112) | tail, skipped by the loader `[?]` |
| … | count × height × width | items, chunky 8-bit, row by row, items back to back |

- The tail is skipped, not read: the loader advances 5 past the last remap byte, or 0x21 when `f = 0x20` and
  `n = 0x70` (exactly the `8X8D1` wall-tile blocks, which is the survey's "28 bytes longer" `[?]`). Its values: all
  zero except `CURSOR` (`4E 22 2D 9F`) and the six 8X8D1 blocks (32 bytes each, varied).
  `00 55 AA FF` in the animations' tail reads as a 2-bit-per-colour ramp, so the tail may be a CGA map (PoD has no
  CGA mode) `[?]`. The module keeps it as-is.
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
| … | 4 | tail, skipped `[?]` (`00 55 AA FF`, `08 95 AA FF`, `00 55 AA FC`) |
| … | u8 | base frame b (DS:AA31) |
| … | u8 | loop frame (DS:AA32): after the last frame the animation goes on from this one (`tpov_0040:1E4A`) |
| … | (frames) × 3 | per frame: u16 packed size (DS:AA1F[i]), u8 delay (DS:AA16[i]; where it is read was not traced, unit `[?]`) |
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

## Open `[?]`

- The tail after the remap (4 bytes; 32 in 8X8D1): skipped by every loader read so far; a CGA-like 2-bit map.
- The per-frame byte of the animations (delay): read into DS:AA16, its use and unit not traced.
- `INTRO.BMA`/`.ACF` and `FINAL.BMA`/`.ACF` (VACE animations, played by `VACE.EXE`): not decoded, out of scope here.
- `VGA.DRV`/`EGA.DRV`/`TGA.DRV` draw the converted pictures; their drawing code was not needed for the decode.
