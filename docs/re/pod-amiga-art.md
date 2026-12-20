# Pools of Darkness Amiga v1.0: art libraries (what differs from Curse's and SotSB's)

Status 2026-12-12 (s176, PLAN step 3 G8). Read from the three disks of PoD Amiga v1.0 (SPS 0984, derived ADFs; disk 1
`DISK1/`, disk 2 `Disk2/`, disk 3 `Disk3/`; `tools/scripts/test_data.sh` unpacks them into `GOLDBOX_POD_AMIGA_DIR`)
and the program `Pools of Darkness` on disk 1 (3 hunks: h0 code 316,128 bytes, h1 data 32,732, h2 bss 4; A4 small
data = linear 0x652DE = h1 + 0x7FFE, `lea` at `h0:4a4ce`; every call `jsr d16(a4)` through `jmp abs.l` stubs in h1, as
Curse's and SotSB's). Ghidra: `~/snap/ghidra/common/podamiga10` (README there; `h0:XXXX` = hunk 0 offset, flat = h0 +
0x10000); its routines were found by SotSB's byte patterns and read with capstone. DOS is PoD v1.10 (VGA,
`pod-art.md`).

**It is Curse's container** (`cotab-amiga-art.md`): GLIB libraries, the TILE header, the kinds 0–3 (planar, masked,
PackBits, sparse) and 8 (palette), the index of DOS block ids, SotSB's LZ77 compression 5 (`sotsb-amiga-art.md`
section 1) on the nested libraries. Read by the same code (`CotabAmigaLibrary`, `CotabAmigaTile`, `CotabAmigaArt`,
`goldbox-tools cotab-amiga-art DIR OUT`): 19 libraries, 2,741 entries (2,599 pictures, 142 palettes), every one
decodes. Tests: `tests/GoldBox.Core.Tests/PodAmigaArtTests.cs`.

## 1. Five planes, 32 colours (new)

PoD's Amiga screen is 32 colours. Every tile's mode byte has the high nibble 0xE (modes E0, E1, E2, E3, E8). The tile
drawer `h0:4024e` (new; called by `h0:4050c`, SotSB's `h0:3fe5c`) takes the plane count from that nibble: **0 → 4
planes, 0xE → 5, anything else 1** (`h0:4029c`–`402c2`), then strips it (`andi.b #$f`) and dispatches on the kind as
Curse's drawer:
- planar (0) and masked (1): `h0:3ff78`, the planes one after another (the mask first for kind 1), 5 planes;
- PackBits (2): `h0:4011a`, each row unpacked to row bytes × planes and drawn as the planes' rows in turn (the
  4-plane chunky path of Curse is only for a 4-plane tile); so a PoD PackBits row is five plane rows whatever bit 7;
- sparse (3): `h0:4417a` per plane through Curse's control stream, five planes;
- 7 and 0xA (a composite split) are in the drawer but on no disk entry (not read).
- A palette entry (E8) holds 32 colours (96 bytes); the setter `h0:40890` copies 0x300 bytes and loads 32 pens
  (`h0:43e88`, fade `h0:43e98`; 16 when A4 −0x471C is clear, the 4-plane screen, `h0:43f22`) through Curse's
  converter (v + 8) / 17 (`h0:43e28`). Five palettes (`ALWAYS.TLB` 0, `FRAME.TLB` 1–4) have 0x100 in the header's
  column offset word; the setter does not read it `[?]`.

Ported: `CotabAmigaTile.FivePlanes` / `PlaneCount` (mode high nibble 0xE; Curse's and SotSB's modes 0x0_, 0x82, 0xD2
keep four planes), `PaletteRgb` 32 colours for E8. `PodAmigaArt.IsPod(dir)` (disk 1's `pod.mx` / `pod.fon`).

## 2. Palettes

- **The game palette** is `ALWAYS.TLB` entry 0 (32 colours). Its pens 19–31 are the combat colours: the DUNGCOM and
  WILDCOM palette entries equal it everywhere but pens 6 and 16.
- **A picture's own palette:** `h0:1c57e`(library) copies the library's entry 0 (all 32 colours) to A4 −0x32E6 (14
  callers: PIC load `h0:2d894`, BIGPIC `h0:2db6a`, the sprite draw `h0:2da94`, …); `h0:1c5e8` (34 callers) builds the
  screen palette from the game palette (library slot 0, entry 0) with **pens 1, 2, 3 and 19–31** from A4 −0x32E6 (the
  loop at `h0:1c632`: d2 = 1, 2, 3, then 0x13 … 0x1F) and loads it (fade `h0:43e98` or `h0:40890`). SotSB took pens 3,
  10, 11, 12, 14 (`sotsb-amiga-art.md` section 2). `PodAmigaArt.PicturePens`. `h0:1c6f0` / `h0:1c76c` load a whole
  32-colour palette (with or without the 72-step fade `h0:3eece`). **The title pages show in their own whole palette:**
  FS-UAE (s176, `:68`, A500 PAL, Kickstart 1.3, the three disks, no input) shows TITLE 129 (the SSI page) equal to the
  tile in its preceding palette entry on all 64,000 pixels (`fixtures-private/pod/amiga-v1.0/title/page1.png`; the
  FS-UAE crop at row 0 here). The introduction (INTRO 129–137, framed by FRAME art, with text) and the credits
  pages follow; callers of `h0:1c6f0` / `h0:1c76c` not traced.
- **The 3D view, icons and combat grounds show in the game palette:** the view's set-up `h0:3b374` calls `h0:1c57e`(0)
  (no picture palette: `h0:1c5e8` then loads the game palette alone). The wall, BACK and SKYGRND tiles use only pens 0
  and 4–18; their libraries' own palette entries (one per id) differ from the game palette in nearly every pen and
  are not set by any path read (against DOS, the game palette is also the closer: walls mean difference 39.5 against
  44.5 with their own). **Pens 6 and 16:** `ALWAYS.TLB` 0 has (0x88, 0x88, 0x88) and (0x77, 0x55, 0x55) there,
  while every in-game library's palette has (0xAA, 0xAA, 0xAA) in pen 6 and its own pen 16 (DUNGCOM 1–6: 775555,
  665533, 444444, 444455, 775566, 552200; WILDCOM 335533, 553333; FRAME 777777, 77FF77, 7711FF: a ground / frame
  colour per set, as Curse's ground pen 8). Who sets them in play was not found (the one-pen setter `h0:43dee`, which
  writes A4 −0x4672[pen] and reloads, has no caller and no stub). **Settled as presentation (s193 rule, s215):** every
  imported document's pen 6 is (0xAA, 0xAA, 0xAA), the in-game libraries' grey, and pen 16 is the combat ground's own
  (DUNGCOM / WILDCOM entry for that id), else `ALWAYS.TLB` 0's (`PodAmigaArtImport.SetPens6And16`).
  Whether an area changes other pens of the view is not read `[?]`.
- No fight palette (as SotSB's).

## 3. The libraries

| disk | file | DOS | ids | tiles | notes |
|---|---|---|---|---|---|
| 1 | 8X8DA.TLB | 8X8D0 202 | 202 | 20 × 8×8 | interface pieces, as DOS's 20 items |
| 1 | ALWAYS.TLB | none | — | 29 + game palette | interface (16×16 arrows, 8×8, bars) |
| 1 | COMSPR.TLB | COMSPR | 0–43 | 44 × 24×24 | |
| 1 | INTRO.TLB | INTRO.BMA (VACE) | 129–137 | 9 PackBits, 232–312 × 177–193 | each with its own palette; DOS's VACE animation is not decoded (`pod-art.md`) |
| 1 | TITLE.TLB | TITLE (3 blocks) | 129–133 | 5 × 320×200 PackBits | each with its own palette |
| 2 | 8X8D.TLB | 8X8D1 1–6 | 1–6 | 6 × 256 × 8×8 | the wall sets |
| 2 | BACK.TLB | BACK1 | 1–6 | 88×88 | |
| 2 | BIGPIC.TLB | BIGPIC1 | 240–246 | 304×120 PackBits | own palettes |
| 2 | CPIC.TLB | CPIC1 | 244 ids | 24×24 … 72×48 | |
| 2 | DUNGCOM.TLB | DUNGCOM | 1–6 | 26 × 24×24 each | |
| 2 | PIC.TLB | PIC1 | 49 ids | 72 × 88×88 | own palettes; every tile a whole frame (no overlays, unlike SotSB) |
| 2 | SKYGRND.TLB | SKYGRND | 1–4 | 88×88 | |
| 2 | SPRIT.TLB | SPRIT1 | 29 ids | 3 each, cropped | own palettes |
| 2 | WILDCOM.TLB | WILDCOM | 0–2 | 40 × 24×24 each | |
| 3 | CBODY.TLB | CBODY | 0–127 | 24×24 | |
| 3 | CHEAD.TLB | CHEAD | 0–27 | 24×10 / 24×8 | |
| 3 | FINAL.TLB | FINAL.BMA (VACE) | 129–139 | 11 × 232×162 | the end; own palettes |
| 3 | FRAME.TLB | BORDERS (other art) | 1–4 | 96 pieces | window frames, own palettes |
| 3 | GEN.TLB | none | — | 320×90 | |

Not art: `DISK1/pod.fon` (768 bytes, the font; not compared), `pod.mx` and `SOUNDS.GLB` (sound, `sound.md` section
12), `ITEM.DAT`, `ITEMS.DAT`, `Disk2/*.GLB`, `Disk3/*.GLB` (game data, "DATA"). The program loads `8x8DA%d` for ids
of 200 and up and `8x8D%d` below (`h0:37084`), `skygrnd1`, `back1`, `bigpic%d`, `frame`, `gen`, `final`, `intro`,
`title`, `CBODY%c` / `CHEAD%c`, `CPIC`, `COMSPR`, `DungCom1`, `WildCom1`.

## 4. DOS (VGA) and Amiga by block id: VGA wins every category

`tools/scripts/pod_amiga_art_compare.py DOSART ARTDIR OUT.json --crops DIR` (numbers and crops:
`tests/fixtures-private/pod/amiga-v1.0/compare/`). Each Amiga picture coloured as the program shows it (section 2);
DOS frames composed (frame i = PNG i XOR the base frame, `pod-art.md` section 3). Every Amiga id has a DOS block of
the same id and size. **Purity** = the share of pixels whose Amiga pen is the most common one for their DOS colour
(1.0: the same drawing, recoloured); **mad** = mean absolute RGB difference per channel (0–255); colours = mean
distinct colours per picture.

| category | libraries | pictures | purity | mad | colours DOS / Amiga |
|---|---|---|---|---|---|
| wall | 8X8D, 8X8DA, BACK, SKYGRND | 1,548 | 0.98–1.0 | 9–46 (walls 39.5, sky 46.4) | walls 7.6 / 4.9, sky 22.2 / 7.0, back 10.5 / 3.2 |
| picture | PIC, BIGPIC | 79 (+ 4 ids of another frame count) | 0.96, 0.999 | 14.5, 9.9 | 93 / 22, 125 / 23 |
| sprite | SPRIT | 87 | 0.997 | 11.0 | 30.5 / 14.9 |
| icon | CPIC, CHEAD, CBODY, COMSPR | 444 | 0.93–1.0 | 12–45 | CPIC 29 / 16 |
| combatGround | DUNGCOM, WILDCOM | 276 | 0.995–0.998 | 23, 26 | 13 / 6, 11.5 / 8.4 |

**The Amiga's art is DOS's VGA drawings reduced to 32 colours** (purity 0.93–1.0 in every library: one Amiga pen per
VGA colour), not redrawn: the pictures keep a quarter of their colours (BIGPIC 240's lake loses its gradients, the
crops), the 3D view's walls and sky are drawn in the 19 fixed pens of the game palette (sky mean difference 46). The
icon colours are recoloured per character in play, so their difference says little. **Best defaults (s141's rule,
the better-looking set per category): DOS's VGA for every category**, on the colour counts and the purity (the same
drawings with fewer colours), which hold whatever pens 6 and 16 show in play (section 2) (`PodAmigaArtImport.BestDefaults`); the Amiga
documents are an option. Amiga-only pictures with no DOS block in the module: TITLE 129–133 (DOS's title has 3
blocks), INTRO 129–137 and FINAL 129–139 (DOS plays VACE animations, not decoded), FRAME, GEN, ALWAYS (interface):
not imported (a later step may use INTRO / FINAL as the Amiga's introduction and end).

**PIC frames:** four ids have fewer Amiga frames than DOS: 43 (3 v 6: DOS frames 0, 2, 4), 44 (6 v 8), 47 (3 v 4),
137 (5 v 8: DOS 0, 3, 5, 6, 7); left to DOS. Every other id's tile k is DOS frame k (frame-by-frame purity 0.99–1.0).

## 5. Sprites

The sprite draw `h0:2da52`(distance 1–3) draws tile `distance` (tile 0 of the nested library is its palette) of the
sprite library (A4 −0xBC8) at **text cell (3, 3)** through the cell drawer `h0:1c4f8` (less the tile's offsets), then
`h0:1c57e` with that library (its own palette, section 2), waits 300 and `h0:1c5e8`. SotSB drew at column 8 (`h0:2fb06`).
The tiles are cropped; tile k is DOS's frame k (the nearest first), placed at **minus its column and row offsets in
DOS's 88 × 88 frame**: fitted by mask on all 87 tiles, 86 fit there exactly and one (SPRIT 17, the middle distance)
one column off. Since the PIC window is the same cell (3, 3), the frame's origin is the picture's.
FS-UAE screen check `[?]`: the run above (no input) plays the title, the introduction and the credits, then waits at
"INSERT DISK 3 AND PRESS A KEY" before the title menu (Play / Demo / Quit); no 3D view was reached, so the placement
rests on the program read and the mask fit. A second run (Return and D sent on a fixed schedule) sent its keys before
the prompt under a slower emulator and stopped at the same prompt. Next try: wait for the prompt by a screenshot diff,
then a key, then D on the title menu.

## 6. Into the module (s176)

`goldbox-import pod GAMEDIR OUTDIR --amiga DIR` (`PodAmigaArtImport.Import`; the round trip in the importer's verify,
`PodAmigaArtImport.Check`): **551 documents** under `art/amiga/<container>/<bank>/<id>` in DOS's layout (`"layout":
"dos"`: DOS's frames, sizes, items, positions, delays, base and loop frame) with `"format": "amiga-32"`: 8-bit indexed
PNGs whose 33 palette entries are the document's 32 pens (the game palette, PIC / BIGPIC / SPRIT with their pens 1–3
and 19–31) and index 32, see-through (tRNS), every animation frame whole (no XOR delta), `paletteRange` [0, 31].
Round trip: 551 identical. Left to DOS: the four PIC ids of section 4. Best = DOS for every category; the Client
draws them with `--art amiga` (section 7).

## 7. In the Client (s215)

`--art amiga` (default and Best: DOS) draws the Amiga documents in PoD's Client. `PodModule.Open` imports them into
the cached module beside `pod-sound.json` when `--amiga DIR` is given and `art/amiga` is missing ("Amiga art: 551
pictures"). `PodAmigaArtBlocks` (GoldBox.Data, Module/Pod) turns each document back into the DOS block shape the PoD
drawers read (`PodStill` / `PodAnimation`), so no drawer changed:
- The DOS block's header, position, colour range and delays stay; pixels become `first + pen` in DOS's range (32
  pens; the range needs 32 colours or more, else the block stays DOS), its colours the document's palette (6-bit).
- The see-through hole (index 32): 13 for walls (8X8D1–6), 8 for icons (CPIC, CBODY, CHEAD), else the range's first
  pen. PIC frames after 0 fill their holes from frame 0, then are XORed against the DOS base frame as DOS stores them.
- **Member icons (CBODY, CHEAD)** are recoloured per character, so they go back to EGA colours 0–15 through the Amiga
  program's own EGA-to-pen table, 16 bytes at file offset 0x4FD16 of `Pools of Darkness` v1.0 (00 11 05 1F 19 0D 13 06
  04 12 0B 0A 1C 1B 09 0F; every icon pen co-occurs 1:1 with that DOS colour). The fight recolours them as DOS
  (`PodMemberIcon`), then `PodAmigaArtBlocks.MemberPens` maps EGA c (not 8, the see-through) to `first + table[c]`, so
  the member colours land on the Amiga pens of the icon's palette.
- Stay DOS: 8X8D0 202 (the area map's 16-colour pieces), SPRIT (not drawn by the PoD Client), the four PIC ids of
  section 4, anything whose size differs. The choice is read when a block first loads (no live toggle for PoD yet).
- Seen on Xvfb (s215): save `final_fights` with `--art amiga` against `--art dos` (same seeds): every pixel outside the
  view window equal; pictures, the explore view and the fight (ground, member icons) in Amiga colours.
