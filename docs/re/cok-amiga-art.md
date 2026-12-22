# Champions of Krynn, Amiga v1.0: the art

Read s228 (lane AA) in the program `game` (101 hunks; addresses are `hN:offset`). Disks: `Disk One` (program, title
screens, common files), `Disk Two` (files numbered 1), `Disk Three` (files numbered 2); `tools/scripts/test_data.sh` unpacks
them into `GOLDBOX_COK_AMIGA_DIR`. Code: `CokAmigaArt` (decoder), `CokAmigaArtImport` (module), `ScreenPalette.Wide` (Client).

## 1. Containers and unpackers

- `.DAA`, big-endian: u16 index size n (itself included), entries, data from n. `h28:dd8` loads a block, `h28:b80` opens the
  file (the `.dax` data files go the same way with byte swaps, `h31:12` / `h31:3e`).
- Most files: 9-byte entries u8 id, u32 offset, u16 raw size, u16 packed size. Unpacker `h28:9dc` (the DAX rule): code
  0x00–0x7E copies code + 1 bytes, 0x7F–0xFE repeats the next byte 256 − code times. 0xFF fits neither test, so the previous
  code's case runs again: after a literal it copies 256 bytes. Blocks often close with `FF 00`; the first byte is the right
  one and the other 255 land in the 0x100 bytes of slack the loader adds.
- `PIC1/2`, `SPRIT1/2`: 6-byte entries u8 id, u8 0, u32 offset; parts packed with `h88:c` (IFF ByteRun1: 0–0x7F copies
  c + 1, 0x81–0xFF repeats 257 − c times, 0x80 nothing).
- Checked: `tools/scripts/cok_amiga_art_oracle.py` runs both routines under emulation on every block of disks 2 and 3; all 560
  outputs equal the port's (`CokAmigaArtTests`). The one exception is 8X8D1 id 201, whose packed bytes are all zero: a blanked
  block (DOS's 201 is the font).
- `pointers.daa` holds the mouse pointers (12 records of 10 bytes, 2 planes, read by `h29:234`), no art. `8X8D0` equals `8X8D1`.

## 2. Picture layouts

- `h29:a0e` (all but PIC / SPRIT): u16 rows, u16 width in bytes, u16 column, u16 row, u8 item count; then 32 colour words
  (12-bit 0RGB) unless the name starts with 8X8; then the planes one after the other (`h29:91e`; 4 for 8X8D, else 5), all
  items side by side in one bitmap, rows padded to a word. The loader stores column and row in the same field
  (`h29:b52` / `h29:b58`), an original quirk.
- `h42:40c` (PIC, FINAL, SPRIT): u16 packed header length, the header (86 bytes: rows, width in bytes, column, row, frame
  count, 32 colours, six packed sizes), then per frame its packed planes and a u16 delay. Later frames are XORed onto the
  first (`h42:3bc`, blitter minterm 0x60). Every picture is 88 × 88; a sprite frame is the whole view window (`h42:f50`
  draws at the view's corner), where DOS crops it to a text cell.
- Title: IFF ILBM on disk 1, five planes: `scrn1b` = DOS TITLE 1, `scrn2` = 2, `text1` = 3, `text2` = 4 (a row more than
  DOS's, left out). `scrn2` has a mask plane; two files have an odd chunk without its pad byte.

## 3. See-through pens (`h29:766` builds the mask from the pen the caller names)

| Family | Amiga | DOS | Import |
|---|---|---|---|
| 8X8D | 13 | 13 | as is |
| SKY 250, 251 | 0 | 13 | traded |
| SKY 252 | 13 | 13 | as is |
| CPIC | 0 | 0 | as is |
| COMSPR (and ICON), `h35:246` | 8 | 0 | traded; pen 8 is then black |
| SPRIT, `h42:88e` | 13 | 0 | traded; the drawers turn 13 black |
| RANDCOM on the sheet, `h35:40` | 8 | none | opaque, as DOS |

## 4. Palettes

- Pens 0–15 are the EGA colours in DOS's order on every picture (CPIC and most COMSPR blocks use a slightly darker set,
  BIGPIC 119 another pen 9). Pens 16–31 are the picture's own: 63 different sets; the fight's families share one.
- `h29:a0e` keeps the last picture's colours at `h5:522e`, the screen's are at `h5:52ae`; `h22:84` loads the pens
  (LoadRGB4). PIC, SPRIT and BIGPIC / HEAD / BODY are shown with their own 32 colours (`h42:254`, `h42:f50`, `h42:10dc`,
  `h42:ed0`), colour 0 forced black. The fight's frame `h44:586` loads the 32 of the last picture read, and swaps no 0 and 8
  as DOS does.
- Which low half a fight shows (read s228): the start of a fight `h95:249c` reads the ground after the monsters
  (`h95:1630`: DUNGCOM or WILDCOM, then RANDCOM), but only when the kind of ground is not the one in memory (`h95` a4 - 0x340,
  0 at the program's start). So the first fight, and each after a change of ground, shows the ground's half, the exact EGA
  colours; a fight on the same ground again shows its last icon's, which has 14 for 15 and brown A40 for A50. The two are a step
  of 1/15 apart and only the order of the fights picks one, so the module keeps each picture's own.
- The icon recolour tables `h5:3da2` / `h5:3d92` are the identity (`h4:1a10`): no EGA-to-pen table for monster icons.
- The Client gives a 32-colour palette a run of 32 of its 256; the fight's runs are pinned for good, the others
  reused. That is safe because all the fight's documents share three palettes (a test holds it), not by the palette code.

## 5. Ids against DOS

- Every DOS block has an Amiga picture of the same id but CPIC 57 and 185 (DOS draws them). Amiga only: COMSPR 26–28 and
  154–156, BORDER 99 (the shell's frame stays).
- The two disks differ on CPIC 19 / 147 (DOS has one picture), CPIC 48 / 176, SPRIT 48 (disk Two = DOS disk 2, Three = 3) and
  8X8D 11 (Two = DOS disk 1, Three = 3): the module has one document per DOS disk there, else one for all.
- Frame counts differ on PIC 22, 23 (6, DOS 8), 26 (4, DOS 6) and 59, the camp fire (4, DOS a still). The module keeps the
  Amiga's frames and delays; delays agree with DOS's where the counts do.
- WALLDEF (plain DAX, `Disk Two/WALLDEF1.DAX`, `Disk Three/WALLDEF2.DAX`): every record is DOS's but block 17, 36 of whose symbols
  differ, all in its first 780-byte set: the Amiga rearranged the tiles of 8X8D 171 and 172. With the Amiga tiles the Amiga's
  layout must be used (with DOS's, 12 foliage symbols draw as grate and post tiles; scripts 97 and 99 load the set). The import
  writes the record under `art/amiga/walldef/3/17`; `GameModule.WallLayout` gives it with the Amiga walls. The set's fifth
  wall (planks with rivets, area 99) has a barred window on the Amiga only: 20 of the 36 symbols are its own drawing, not an error.
- The 16 whole-figure icons from 0x20 up have no CBODY block on DOS and nothing in the DOS content reaches them: not imported.
- Party icons: section 5a. The cursor stays DOS's.

## 5a. Party icons (read s228: loader `h28:d36`, builder `h66:e5a`)

- Two sheets on every disk, 320 x 200, in cells of 24 x 24, 12 a row: `charS` for icon size 1 (record +0x144), `charT` else.
  Cells count from 1 (`h66:d2a`): weapon (+0x142) n = cell n, attacking n + 31, head (+0x141) n = n + 62, one head for both
  poses. These are DOS's CBODY / CHEAD ids, the same drawings with a black outline (every CBODY id fits its own cell best,
  `CokAmigaArtTests`). A head or weapon 0 is raised to 1 in the record: the Amiga has no cell for DOS's 0.
- Planes 0-3 are the pen, plane 4 is the see-through mask (copied inverted). The head is ORed into the body, pens and mask
  (`h66:bac`, minterm 0xE0). The colour bytes +0x146 to +0x14B then replace pens 1, 2, 3, 4, 6, 7 (low nibble) and those + 8 (high),
  `h5:5228`, `h29:efe`: DOS's rule.
- Heads 12 and 13 are empty on `charS`. The import stops at head 13 because DOS has no more and other figures follow on
  the sheet; the builder itself has no upper limit for a head.
- Weapons 0x20 and up are whole figures from `charT` with no head and no recolour (`h66:10bc`): size 1 up to 0x23 row
  2(n - 0x20) of column 12, the attack a row below, the rest of size 1 rows 6 and 7 of column 11; other sizes row 6 from column
  2(n - 0x20) + 3, going on in row 7. DOS has no CBODY block for them; not imported.
- Import: 0 is see-through and a drawn pixel is pen + 16, the 16 EGA colours standing twice in the palette, so the drawn black is
  kept apart. Ids 0 and the two empty heads have no document: DOS draws the whole member.

## 6. "Best" (sheets of DOS beside Amiga, s228)

| Category | Best | Why |
|---|---|---|
| picture, portrait | Amiga | the same drawings with 16 more colours: skin, sky and metal shaded, less dither; BIGPIC 112 has place names |
| sprite | Amiga | the same figures, shaded |
| icon (CPIC, COMSPR) | Amiga | shaded, a few redrawn (11, 12–14, 19, 21, 29); party icons with a black outline |
| combatGround | Amiga | brick and stone in earth colours, where DOS has white and grey |
| title | Amiga | repainted, clearly finer |
| wall (8X8D, SKY) | Amiga | pen for pen DOS's but for two blocks and a redrawn sky: no difference to speak of |
