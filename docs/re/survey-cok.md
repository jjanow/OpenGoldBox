# Survey: Champions of Krynn (DOS, 1990): formats and ECL file side

Status: **survey (G1, s215)**. Formats only, no rules work, no ECL profile, no importer. Its job is to say which
ported game each file and routine is nearest to and what is new for Krynn. Facts are read from the files and the
program; each names its offset or tool. Anything not checked is marked `[?]`.

Main target: **v1.2** (WizardWorks AD&D Collectors Edition vol. 2, one 1.44M image, CLEAN). Compared: **v1.1**
(1990-07, two 720K images) and the **TGOD v1.2** copy ("Versions"). Amiga v1.0 has its own section. Sources:
`reverse-engineering/dos/original-images/SOURCES.txt` and `reverse-engineering/amiga/original-images/SOURCES.txt`
(game `cok`); every master's sha256 matches its SOURCES line (checked s215). Unpacked copies only.

Offsets: "OVR 0xNNNN" is a file offset in `GAME.OVR`. "image 0xNNNN" is an offset in the EXEPACK-unpacked
`START.EXE` load image. "DS:NNNN" is the program's data segment (paragraph **0x0BC6**, image 0xBC60). Unit addresses
`tpov_NNNN:off` are the cok12 Ghidra project's (section 7).

**Nearest game: SotSB** on the file side (three data disks with a digit in every name, `.SAV/.STF/.SFX` member
files, the 5,469-byte save without script bytes, SotSB's ECL opcode table with ADD EP, CHEAD/CBODY byte-identical to
SotSB's). The **program is about equally near Curse and SotSB**, and identical bodies follow the compiler
(`retrore compare`, pairs / same body, root and overlay split in section 7): v1.2 (TP 6.0, like Curse v1.3) pairs
817 / 212 with cotab13 and 713 / 152 with sotsb13 (TP 5.5); v1.1 (TP 5.5, like SotSB) pairs 751 / 144 with cotab13
and 767 / 203 with sotsb13. por13 into v1.2: 561 / 143. G2 should read both cotab13's and sotsb13's routine maps.
The character record (409 bytes) is CoK's own, aligned against SotSB's in section 5.

## Sources

- DOS v1.2 WW: `dos/original-images/cok/v1.2_1992_wizardworks-ce-vol2_3.5in-1.44M/` (INSTALL.EXE 68,613,
  DISK1.ARJ 726,434, SAVE.ARJ 3,202; label COKHDVER1_2, files dated 1992-08-11/12).
- DOS TGOD v1.2: the same three files, byte-identical (sha256 `025080b6…`, `f496a9d6…`, `b36cbed5…`).
- DOS v1.1: `dos/original-images/cok/v1.1_1990-07_3.5in-720K/` (two images, loose files plus `SAVE\`).
- Amiga v1.0 (U.S. Gold, SPS 0986): `amiga/original-images/cok/v1.0-en-sps0986-ipf/derived-adf/` (3 ADFs),
  WHDLoad lha/rar under `whdload-secondary/` (not opened).
- Manuals: `docs/manuals/cok/` (manual, Adventurer's Journal, data card, clue book). Not read for this survey; the
  moon and Knight rules are there (G3).

## 1. File inventory (v1.2, 75 files after 7z of DISK1.ARJ + SAVE.ARJ)

The install is a hard-disk one; the digit names a data set (v1.1 ships the same `*1–3` files on two 720K images).
The program still asks "Insert disk 2/3/4 in drive" (DS:1E69), so some release split them one data disk per digit
(the 5.25" release `[?]`). Every family is a DOS DAX (PoR's container, `dax.py list` reads all).

| Family | Files | Blocks / sizes | Nearest |
|---|---|---|---|
| Program | `START.EXE` 61,607 (EXEPACK, TP 6.0), `GAME.OVR` 269,031 (FBOV) | root and 35 overlays | Curse and SotSB about equally (section 7) |
| ECL | `ECL1–3` | 1: 16,17,18,32,33,34,36; 2: 48,49,50,57,64,66,67,68; 3: 80,81,82,96,97,98,99 | SotSB (section 3) |
| Maps | `GEO1–3` | 1: 32,34; 2: 48,49,50,64,66,67,68; 3: 80,81,82,96,97,99; all 1,026 bytes | the same block size as every game (layout not checked) |
| Walls | `WALLDEF1–3` | blocks of 780 / 1,560 bytes | Curse / SotSB |
| Font + tiles | `8X8D1–3` | `8X8D1` holds the font blocks 201–203 plus tiles | SotSB (font in a numbered file) |
| Pictures | `PIC1–3`, `SPRIT1–3`, `CPIC1–3`, `BIGPIC1–3` (ids 112–121, 18,257), `HEAD2–3`, `BODY2–3` | PIC raw 3,894…31,145; CPIC 305/593/1,169 | PoR EGA formats |
| Combat art | `CBODY`, `CHEAD`, `COMSPR`, `DUNGCOM`, `WILDCOM`, `RANDCOM`, `SKY`, `CURSOR` (1 block, 49) | | CBODY, CHEAD = SotSB's bytes; COMSPR = PoR's = Curse's = SotSB's; SKY = Curse's = SotSB's |
| Title | `TITLE` | 4 blocks: 320×200 ×2, 240×88, 320×88 | |
| Monsters | `MON1–3CHA`, `MON1–3ITM`, `MON1–3SPC` | CHA blocks 409 each, ITM multiples of 63, SPC multiples of 9 | SotSB's split, CoK's record |
| Items | `ITEM1–3` (multiples of 63), `ITEMS` 2,050 | | Curse / SotSB |
| Sound | `SOUND` (1 block, 14,064), `MIDI` (5 blocks) | section 4.1 | new (Curse has neither) |
| Leftover | `TILES` (blocks 1–2) | byte-identical to Curse's `TILES` | no "tiles" name in the program (the only hit is "vs Reptiles"): dead file |
| Shipped party | `CHRDATA1–6.SAV` (409), `.STF` (189/315/252), `.SFX` (9/18/27), `SAVGAMA.DAT` (5,469) | | SotSB (section 6) |
| Batch | `HD35.BAT`, `COPYSAVE.BAT` | | |

## 2. Maps (GEO)

Every GEO block is 1,026 bytes, the size of every other Gold Box map block; the layout was not decoded further
here (checked in play since G2).

## 3. ECL (file side only)

- Blocks start with 0x1388 and the base is $8000, as in Curse and SotSB; vector 4 (init, counted from 0 as in the
  other surveys) is $8014 in every block.
- `ecl.py check --vm sotsb` on `ECL1–3` (22 blocks, 128,279 bytes, 95.7% on hard paths): "hard paths decode
  cleanly, no overlaps"; it counts ADDEP (0x41) 33×, DESTROYITEMS 12×, DUMP 4×. `--vm cotab` decodes the same bytes
  with no decode error or overlap but finds "reachable opcodes with no handler: 33", the same count as the ADDEP
  uses (Curse has no 0x41). The default PoR table fails at once.
- The program's opcode name table (`tpov_0124`, OVR 0x40D0F / 0x40EAD) names SAVE TABLE and PROTECTION.
- So CoK's ECL uses SotSB's opcode table (CoK had it first). The VM memory map, the per-opcode handlers and any
  CoK-only opcodes: `cok-ecl.md`.

## 4. Art

Every picture family is **PoR's DOS EGA format**: `gbpic.py` decodes every block of `PIC1–3` (88×88),
`BIGPIC1–3` (304×120), `CPIC1–3`, `SPRIT1–3`, `HEAD2–3`, `BODY2–3`, `CHEAD`, `CBODY`, `COMSPR`, `DUNGCOM`, `WILDCOM`,
`RANDCOM`, `SKY`, `TILES`, `TITLE`, `CURSOR` and `8X8D1–3` with no error (`8X8D1` font block skipped as in PoR).
EGA 16 only. The 3D view tables: `cok-view3d.md`.

**Art (s218).** `CokArtImport` (step 4 G5) writes every art block through PoR's codec (`DaxImport.Art`, as SotSB) to
`art/dos/<container>/<digit>/<id>`; the manifest's art is `["dos"]`. 534 blocks: 518 pictures, 16 data (WALLDEF1–3's
15 and the font, 8X8D1 201). Per family: 8X8D 8/9/9, BIGPIC 4/2/3, PIC 17/26/24, CPIC 52/60/44, SPRIT 5/17/12,
HEAD2–3 2/2, BODY2–3 1/1, WALLDEF 3/5/7, CHEAD 56, CBODY 128, COMSPR 26, SKY 3, TITLE 4, CURSOR, DUNGCOM, WILDCOM,
RANDCOM 1 each.
- Banked (ids repeated across the disk digits, kept apart by the digit in the path): 8X8D (11, 23: `tile`), PIC and
  CPIC (`picture`), SPRIT (`sprite`), HEAD and BODY (68, 69; no kind name), WALLDEF (23: `wallset`). BIGPIC repeats
  none. The profile `ecl-cok-1.2` lists `tile`, `picture`, `sprite`. Every
  name builder uses the disk byte DS:5782 (read s228: PIC and SPRIT `tpov_0105:00e4`, HEAD and BODY `:05b9` / `:07ed`,
  CPIC `tpov_011f:01d0`). No art
  lookup goes through the profile's banks today (`GameModule` reads them for monsters and treasure only).
- Three ids appear twice inside one file: PIC1 34 and SPRIT3 35 (both entries byte-identical, compressed), SPRIT2 14
  (two different sprites, 4,028 and 3,968 bytes). The import keeps the first, as `DaxFile.Block` reads it, with a report note; so does the program's
  loader (root:724e stops at the first index entry with the id, read s228).
- Not imported: `TILES.DAX` (byte-identical to Curse's `TILES`, no program use: a dead leftover; report note) and the
  sound files `MIDI.DAX` / `SOUND.DAX` (section 4.1, another G5 part). Tests: `CokArtTests` (counts per family, round
  trip of every block and picture through `GameModule`).

### 4.1 Sound (new against Curse)

- `MIDI.DAX`: 5 driver blocks (2,045 / 889 / 2,151 / 1,617 / 1,066), each starting with a 6-entry `e9` jump
  table; block 2 holds "*ELECTRONIC ARTS*". Block = krynn.cfg sound byte + 1 (C/MS, Roland, AdLib, Tandy, speaker; s218,
  sound.md section 13).
- `SOUND.DAX`: one block of 14,064 bytes, song data without GLBR/SLBR (SotSB's `SOUND` is a driver plus a GLBR/SLBR
  song). A MIDI-like event list with a 0x7D-byte per-device header, the title song only (s218, sound.md section 13).
- The root code names both files (image 0x6610 "midi" + ".dax", 0x6752 "sound" + ".dax"). Curse has neither file.

## 5. Records

| Record | PoR | Curse | **CoK** | SotSB | Where checked |
|---|---|---|---|---|---|
| Character / monster | 285 | 422 | **409** (0x199) | 439 | `CHRDATA1–6.SAV`, every `MON1–3CHA` block; `mov ax,0x199` in `tpov_009e`, `tpov_00a4`, `tpov_003e`, `tpov_004e` |
| Item, in DAX and `.STF` | 63 | 63 | **63** | 63 in DAX, 67 in `.STF` | `ITEM1–3`, `MON*ITM` and `.STF` sizes (189/315/252 = 3/5/4 items × 63) |
| Effect | 9 | 9 | **9** | 9 | `.SFX` 9/18/27 |

Character record: name as a Pascal string[15] at 0, stats from 0x10 (as Curse / SotSB). The full map is `cok-records.md`
(s217). Against SotSB's 439 the shift runs 0, −17, −14, −24, −23, −22, −28, −30; the "0x5D ↔ 0x6A (−13)" and
"0x12C ↔ 0x14B (−31)" runs above were chance matches (base THAC0 is 0x59 ↔ 0x6A; 0x12B ↔ 0x147 are the magic-user
slots). Krynn fields: knight order 0x5C, deity 0x5D, robe 0x5E. No moon byte in the record (s218: the moons are script globals, `cok-moons.md`).

### 5.1 New for Krynn (from the program's tables)

- **Classes** (string[26] from DS:0F5A): Cleric, Druid, Fighter, Paladin, Ranger, Mage, Thief, **Knight**, then the
  multi-class names C/F, C/F/M, C/R, C/M, C/T, F/M, F/T, F/M/T, M/T. No monk. The menu has "Knight Change Classes"
  (DS:0921); Knight orders "Knight Of The Sword / Rose" with "too inexperienced" / "does not qualify"
  (OVR 0x25980–0x25A08, `tpov_00a4:57c9`).
- **Races** (string[15] from DS:1140): Silvanesti Elf, Qualinesti Elf, Half-elf, Mountain Dwarf, Hill Dwarf,
  Kender, Human, Monster; index 0 is Silvanesti (the character sheet, s217). "Usable Only By Kender" (OVR 0x28BFD).
- **Deities** (string[11] from DS:1259): None, Paladine, Majere, Kiri-Jolith, Mishakal, Sirrion, Reorx, Shinare.
  Creation asks Race, Gender, Class, God, Alignment (OVR 0x20857).
- **Mage robes** (string[5], DS:12B9 base, 1 White, 2 Red, 3 Black; rec 0x5E): "Wrong Magical Order" (OVR 0x28BE9).
- **Money** (DS:12E3, s217): Silver, Copper, Bronze, Platinum, Steel, Gems, Jewelry, words at rec 0xEB + 2i; steel is the currency ("steel pieces").
- **Moons** (s218, `cok-moons.md`): phases are script globals $4CF9–$4CFB (save offsets 0x3F3–0x3F7), stepped once
  a day by `tpov_00af:0143`; saves, bonus spells and caster level read them by robe.
- **Class bits** (s218, DS:38EA, `cok-records.md` section 5): "Wrong Magical Order" and "Usable Only By Kender" are
  item-type code in the ready check `tpov_00a8:1ea8` (types 0x27 and 0x43), not item bits.
- Spell names: string[40] from DS:20A0.

## 6. Save game

`SAVGAMA.DAT` is **5,469 bytes, SotSB's layout** (`sotsb-save.md`): disk byte at 0 (1), then the three VM blocks,
position at 5121 (`07 0d 00 …`), wall-set slots at 5128, party count at 5140 (6), 8 × 41-byte names at 5141
("CHRDATA1"–"CHRDATA6"). VM words in the shipped save: $4BF2 = 0, $4BE6 = 1, $4BFC = 4, $7F12 = 1. CoK is the
earliest game found that drops the script bytes (Curse's save is 13,149); the Amiga v1.0 save (5,481, dated
1990-04-25) has the same shape. Save writer around `tpov_009e:221e`
(".dat" pool at OVR 0x1F8F9), loader around `:1ac1` (OVR 0x1F19C). Member files `CHRDATxn.SAV/.STF/.SFX`; roster
`*.who` (OVR 0x1DB29); save-disk label "CHAMP" (OVR 0x1DBB2).

## 7. The program and the Ghidra project

- `START.EXE` (EXEPACK, Turbo Pascal 6.0) + `GAME.OVR` (FBOV overlays). Entry root:003f; System init at root:a460
  loads DS = 0x0BC6.
- Ghidra: `~/snap/ghidra/common/cok12/proj.gpr` (README beside it), made like cotab13:
  `retrore load START.EXE --base-segment 0 --overlay GAME.OVR -o cok12.export`, then
  `retrore ghidra import cok12.export proj` (36 units, 506 stubs, 621 relocations, 1,627 functions).
  `bin/cokaddr` maps OVR offsets ↔ `tpov_NNNN:off` ↔ DS (cotab13's `cotabaddr` with DS 0x0BC6).
- Units by string pool (routine starts are leads): `tpov_009e` save/load and character files (Curse's
  `tpov_00a1`; monster loader around :15ef, `.who/.stf/.sfx` :0a72); `tpov_004e:0358` ECL loader; `tpov_003e:1cff`
  ITEM; `tpov_010b` GEO (:12e3) and WALLDEF (:0fd8); `tpov_0105` HEAD/BODY (:05a0) and BIGPIC (:07e6);
  `tpov_01c3:0030` 8x8d; `tpov_003b:0636` title; `tpov_005e:1012` combat backdrops; `tpov_0061:004f` start-up
  (COMSPR, sky, cursor, ITEMS); `tpov_00a4` creation and menus (krynn.cfg and mouse/joystick at :5c61).
- Routine pairing (`retrore compare BEFORE AFTER --limit 1000`), same body / changed, root then overlays:

  | Into | From | Functions (from / into) | Root same / changed | Overlay same / changed |
  |---|---|---|---|---|
  | cok12 (v1.2, TP 6.0) | cotab13 (TP 6.0) | 1,680 / 1,627 | 113 / 120 | 99 / 485 |
  | cok12 | sotsb13 (TP 5.5) | 1,935 / 1,627 | 104 / 139 | 48 / 422 |
  | cok11 (v1.1, TP 5.5) | cotab13 | 1,680 / 1,980 | 93 / 125 | 51 / 482 |
  | cok11 | sotsb13 | 1,935 / 1,980 | 128 / 125 | 75 / 439 |

  cok11 was imported in scratch only, with sotsb13's `bin/load_sotsb.py load …` (stock `retrore load` rejects the
  TP 5.5 overlay descriptors, as for SotSB); not kept.
- Copy protection: a word lookup ("what is word # … of journal entry # …", journal, rule book, tavern tale) at
  `tpov_0041:00cd` (OVR 0x4D46) and `tpov_009a:02f4` (OVR 0x1A962). The port has no such question.
- `KRYNN.CFG` (mouse / joystick settings) is read at `tpov_00a4:5c61`; v1.1 ships an empty one, v1.2 none.

## Versions

- **WW v1.2 = TGOD v1.2**, byte for byte (the three disk files).
- **v1.1 → v1.2**: only the program changed. `START.EXE` 74,064 (not packed, TP 5.5, 1990-07-13) → 61,607
  (EXEPACK, TP 6.0); `GAME.OVR` 267,908 (TPOV) → 269,031 (FBOV). The title strings at image 0 read
  "Champions of Krynn v1.1" / "v1.2" (with "Play Demo"). Every data file, the shipped party, `HD35.BAT` and
  `COPYSAVE.BAT` are byte-identical (only dates differ). `KRYNN.CFG` (0 bytes) is on v1.1 only.

### DOS program comparison (s250)

**List navigation.** In v1.1 the previous and next commands wrap at the ends of the displayed rows. On a
short final page the cursor can land past the list. In v1.2 both the initial move and the loop that skips
unavailable rows also check the count. Moving forward past the last entry returns to the page start.
Moving back from the first entry stops on the last real one. For example, with three entries and room for
five, the previous command at index 0 wraps to 2 in v1.2. The v1.1 initial move gives 4 before checking
the row. Compare v1.1 `tpov_0164:122d` / `:10bb` inside `:12bb` with v1.2 `tpov_00fd:1293` / `:10d1` inside `:1368`.
The new checks use the entry count at frame −0x57 in addition to the row count at −0x5A.

**Cursor check.** Ran the two move routines and their skip loops in 16-bit emulation on a synthetic list.
Set the page start (DS:6E03 / 6E0D) to zero, pass the caller's frame at +6 and direction at +8 (0 back,
1 forward). Put the cursor pointer at caller frame +0x0A. Stub only the row lookup (`:0011` / `:000f`) to
log the index and return a row with its unavailable flag at +0x29. The numbers are the indices queried,
in order. The last index is the result.

| Entries / rows | Start and move | Unavailable | v1.1 | v1.2 |
|---|---|---|---|---|
| 3 / 5 | 0 back | none | 4 | 2 |
| 3 / 5 | 2 forward | none | 3 | 0 |
| 3 / 5 | 1 forward | 2 | 2, 3 | 2, 0 |
| 3 / 5 | 1 back | 0 | 0, 4 | 0, 2 |
| 5 / 5 | 0 back | none | 4 | 4 |

**Heap allocation.** The heap error handler moved from `tpov_003b:0042` to `tpov_0038:0042`.
TP 5.5 calls it on failure (root image 0xBFF4). In TP 6 the path at 0xA7E7 checks the proposed heap
top against the limit. When it fits, the runtime advances the top and calls the handler with zero at
0xA817. On failure it passes the requested size at 0xA823. The new guard at `:0048` returns immediately on
zero. Both games offer a retry on failure.

**Scope.** Load both DOS programs as in section 7. Compare the first 0x4370 bytes of initialised data
at expanded image 0xD3C0 and 0xBC60 respectively. They match byte for byte, including the spell and
level tables. Of the 36 units, one is the root. Pair the other 35 by file order, ignoring the loader
stubs. Each pair has the same count of Pascal frame starts (827 per build across the overlays). Use the
standard 16-bit frame prologue as the anchor. Compare in order, normalising call and jump destinations
and large operands. Stop at the first return or the
next frame start, then check changes to comparisons, branches and call counts at their original offsets.
Some routines have no frame and some intervals contain inline data. In the root, spot-check the runtime
and compare call counts and small comparison constants in the first 78 framed intervals after the header.
The compiler also splits far pointer loads and replaces some multiplies with shifts. No rule change
turned up in the compared bodies. The rules base stays v1.2.

## Amiga v1.0 (SPS 0986)

Three disks: disk 1 program and shared art, disks 2 and 3 data (the DOS disks 1–3 regrouped into two). Read with
`xdftool unpack` from copies of the derived ADFs.

- **Program**: `game` (479,844, AmigaOS hunk executable); `hdinstall`; `s/startup-sequence`. No Ghidra project made
  (later work, `[?]`).
- **Data `.DAX` files are DOS DAX, little-endian, unchanged**: `ECL1–2`, `GEO1–2`, `ITEM1–2`, `MON1–2CHA/ITM/SPC`,
  `WALLDEF1–2`, `8X8D1.DAX` (= the DOS file byte for byte). Amiga `ECL1` = DOS `ECL1` + DOS `ECL2` 48–50, Amiga
  `ECL2` = the rest of DOS `ECL2` + `ECL3` (the same split for GEO, ITEM, MON, WALLDEF). Block by block against DOS:
  21 of 22 ECL blocks identical (block 32: 7,607 vs DOS 7,611 bytes `[?]`), every GEO and ITEM block identical,
  13 of 14 WALLDEF (block 17 differs, same size `[?]`); every one of the 147 Amiga MON blocks (CHA, ITM, SPC) is
  byte-identical to a DOS block of the same id, and 20 of DOS's 167 have no Amiga copy. `items` = DOS `ITEMS`.
- **Art `.DAA` files: a new container**, unlike PoR Amiga's (`AmigaDaxFile`, 10-byte entries, ByteKiller) and
  Curse / SotSB Amiga's `.TLB` (LZW). Big-endian `u16` index size, then 9-byte entries `u8 id, u32 offset,
  u16 raw, u16 comp` (DOS's order, big-endian; checked on `comspr.daa`, the combat files, `8X8D*`, `HEAD`, `BODY`,
  `SKY`, `BIGPIC*`, `SPRIT*`, `CPIC*`; `pic1/2.daa` do not fit that form `[?]`). Block compression is neither
  ByteKiller nor DOS RLE `[?]`. `comspr.daa` has 32 blocks of raw 553 against DOS's 26 of 305 (picture layout `[?]`).
  Also IFF ILBM screens (`scrn1b`, `scrn2`, `text1/2`, `charS`, `charT`, `gothic`) and `pointers.daa`, `BORDER.DAA`.
- **Sound**: `Sound/` holds IFF files (samples, `soundData` a library of samples, envelopes and instruments, the song
  `krynn`) and `periodTable`, for a Paula player of the program's own, not Curse / SotSB Amiga's `SOUNDS.GLB` / `.SLB`.
  Read and ported: sound.md section 14.
- **Save** (disk 3 `save/`, dated 1990-04-25): `CHRDATAn.sav` 426, `.swg` (items, 72 bytes each: 216/360/288),
  `.fx` (effects, 10 bytes each), `savgamA.dat` 5,481. Big-endian words, C strings instead of Pascal ones
  ("SIR STRONGSWORD\0" at 0 against DOS's length byte), even-aligned fields: the DOS records re-laid for the
  68000, the same idea as the other Amiga ports. Field maps `[?]`.

## Other platforms (listed only)

- C64: retail (English), 6 disk sides (`c64/original-images/SOURCES.txt`).
- Apple II: v1.0 and v1.1 WOZ sets plus a cracked `.dsk` (`apple2/original-images/SOURCES.txt`).
- PC-98: Pony Canyon 1992 (NeoKobe HDM).

## 8. Importer and module implications

- Data files: the PoR/SotSB DAX reader takes every file; art goes through the PoR EGA path unchanged; GEO as every
  game.
- ECL: a CoK profile starts from SotSB's opcode table (G2), not Curse's.
- Records: a fourth character layout (409); items and effects as Curse (63 / 9, also in `.STF`, unlike SotSB's 67).
- Save: SotSB's 5,469-byte reader with CoK's record size.
- Character schema (section 5 of the plan): Knight class and orders, Krynn races (two elves, two dwarves, kender),
  deities, mage robe colours, steel currency, moons (`cok-records.md`, `cok-moons.md`).
- Sound: `SOUND.DAX` / `MIDI.DAX` are new for DOS; the Amiga needs readers for `.DAA`, its samples and its saves.

## Test-data recipe (note only; `test_data.sh` unchanged)

`GOLDBOX_COK_DIR`: `mcopy -s -i <WW .ima> ::* SCRATCH/disk`, then `7z x SCRATCH/disk/DISK1.ARJ` and
`7z x SCRATCH/disk/SAVE.ARJ` into one folder (75 files, uppercase names, the shipped party included). The Amiga set:
`xdftool <copy of each derived ADF> unpack DIR`.

## Open at the survey (s215)

The DOS points below are answered since: see `cok-g9-gate.md`. The Amiga ones belong to `cok-amiga-art.md`.

GEO layout; the ECL VM memory, handlers and CoK-only opcodes (G2); the 409-byte field map and the Krynn fields; the
moons; the coin list; race index 0; `SOUND.DAX` format and `MIDI.DAX` device blocks; `TILES` use; what v1.2 fixed
over v1.1; Amiga `.DAA` compression and picture layout, `pic*.daa` index, sound and save formats, ECL block 32 and
WALLDEF block 17 differences; an Amiga program project.
