# Survey: Gateway to the Savage Frontier (DOS, 1991): formats, ECL, program

Status: **survey (G1)**. No rules work, no importer; the only code is the `--vm gtsf` table of `tools/scripts/ecl.py`. It says which
ported game each file and routine is nearest to and what is new. Facts come from the files and the program; anything not
checked is marked `[?]`, and "Open" at the end lists what was not read.

Main target: **v1.2** (1992 release). Compared: **v1.00** (1991-07), see "Versions". Sources: `reverse-engineering/dos/original-images/SOURCES.txt`
and the Amiga one (game `gtsf`). Unpacked copies only.

"DS:NNNN" is the data segment (paragraph **0x04C7**, image 0x4C70 of the unpacked `GAME.EXE`); `tpov_NNNN:off` are units of the
gtsf12 Ghidra project (section 7); "rec" is the 422-byte character record.

**Nearest game: Curse of the Azure Bonds**, for the program, the records, the rules tables and the scripts. The pictures (32 colours),
the vault, the difficulty levels, the digitized sound and a few screens are new or like Treasures of the Savage Frontier (TotSF).

## Sources

- DOS v1.2 (WizardWorks Collector's Edition vol. 3, 1.44M): `DISK1.ARJ` 1,005,392 (1992-08-27), `INSTALL.EXE` 19,891, `SAVE.ARJ` 2,392.
- DOS v1.00: a 720K pair and a 1.2M set, identical once unpacked. PKZIP archives named `.EXE` (7z reads them) and `INSTALL.EXE`.
- Amiga v1.00 (SPS 2160, 3 disks). C64: listed in `reference.md`, not looked at.
- Manuals: `docs/manuals/gtsf/` (rule book, journal, clue book, data cards).

## 1. File inventory (v1.2)

| Family | Files | Blocks / raw sizes | Nearest |
|---|---|---|---|
| Program | `GAME.EXE` 36,603 (EXEPACK, TP 6.0), `GAME.OVR` 347,622 (FBOV) | root and 51 overlay units | Curse (section 7) |
| Start | `START.BAT`, `START1.EXE` (setup, writes `game.cfg` and `go.bat`), sound drivers `TANSLTL`, `NOSOUND`, `ADLIB`, `IBMSND`, `SBLASTER` | runs the driver, then `game UseStart` | new |
| ECL | `ECL2–6` | 2: 1–4, 82; 3: 5–7, 9, 14, 15; 4: 8, 10–13; 5: 16–19, 98, 99; 6: 20, 21, 27, 28 (26 blocks, 145,035 bytes) | Curse (section 3) |
| Maps | `GEO2–6` | 2: 1–4; 3: 5–7, 9, 14, 15; 4: 8, 10–13; 5: 16–19; 6: 20–30 (30 maps, 1,026 each) | every game |
| Walls | `WALLDEF` 5, 15, 30; `WALLDEF2–5` | 2: 3, 4, 12, 16, 31, 36; 3: 2, 3, 4, 9, 12, 36; 4: 3, 4, 8, 9, 16, 31; 5: 4, 7, 9, 16; 780 each | Curse, most blocks the same |
| Wall tiles | `8X8D` 5, 15, 30; `8X8D2–5` (as the wall sets, `8X8D5` also 5); `8X8D6` 18, 50–61 (2,858 each) | 2,257 (EGA) or 8,458 (five planes) | layout Curse, pixels partly new |
| Font | `8X8D1` 201–203 | 1,416 / 1,650 / 1,457 | Curse |
| Portraits | `HEAD` 20, `BODY` 13 blocks | 2,258 / 2,250 or 2,690 | Curse's families in five planes |
| Pictures | `PIC` 17, `PIC2–6` 15 / 11 / 10 / 9 / 12; `BIGPIC` 120, `BIGPIC1` 126–131, `3` 121, 125, `4` 122, `5` 123, 124 | frames 4,895 / 4,879 | five planes; **no `SPRIT` file** |
| Combat art | `CBODY` 128, `CHEAD` 56 | the same files as PoR's and Curse's | |
| | `COMSPR` 28 blocks | 26 shared, 254 and 255 new | |
| | `CPIC2–6` 30 / 28 / 22 / 26 / 48 | five planes | new |
| | `DUNGCOM`, `WILDCOM`, `RANDCOM`, `SKY` | Curse's files | |
| Title | `TITLE` 1–5 | 40,050 each | five planes |
| Monsters | `MON2–6` `CHA` 15 / 13 / 10 / 14 / 20, `ITM` 12 / 8 / 5 / 4 / 13, `SPC` 3 / 6 / 5 / 7 / 13 | 422 / n × 63 / n × 9 | Curse's sizes |
| Items | `ITEM2–6` | loot blocks; one block recurs in `ITEM2–5` and is Curse's | Curse |
| | `ITEMS.1` 3,074 | 2 + 128 × 24; Curse's `ITEMS` is 2 + 128 × 16 | the first 16 bytes of a row are Curse's; six types differ (`gtsf-tables.md`) |
| Sound | `MUSIC` 0 (driver, 12,540), 1 (3,502, one song) | | PoD's format |
| | `ZOUNDS` 2, 4, 5, 7–12 | raw digitized samples | PoD's kind, 1 shared |
| Shipped party | 6 characters, `.GUY` 422, `.SWG` n × 63, `.FX` n × 9 | roster files, no saved game | Curse's sizes and extensions |

There is no disk-digit 1 for ECL, GEO or MON.

## 2. Maps (GEO)

30 maps of 1,026 bytes, the common block. The overland is script block 21 with the maps 21–26 of `GEO6`; scripts 27 and 28 use maps
27–30. When the cells $4BE7 and $4BE8 are both nonzero one set of 210 tiles is loaded in place of three of 70
(`gtsf-art.md` section 4).

## 3. ECL

- Base $8000, prefix 0x1388. Vector 4 is $8014 in most blocks (18: $8175; 27 and 28: $806A). Block 1 is the start script, 82 the demo,
  98 and 99 tests, 21 the overland hub (its `NEWECL`s lead to every town).
- **Check:** `python3 tools/scripts/ecl.py check DIR --vm gtsf`: v1.2 and v1.00 decode with no hard error and no overlap; v1.2: 13,891
  instructions, 99.3% of the bytes on hard paths. PoR's table decodes nothing.

### 3.1 Program

Handlers `tpov_0040`, dispatcher `:393b` (selector DS:8927), opcodes 0x00–0x41 but 0x1F; run loop `:3bb2`, script switch `:3c2f`, area
loop `:3d17`. VM core `tpov_0053`: operand loader `:0000`, script start `:01c6`, script load `:038f`, address class `:07ad`, reader
`:0ffc`, writer `:0e5e`, character cells `:087e` (read) and `:0c08` (write), IF-skip `:2107`.

| Op | Handler | Op | Handler | Op | Handler | Op | Handler |
|---|---|---|---|---|---|---|---|
| 00 | 0000 | 01 | 00a2 | 02 | 00c6 | 03 | 00e2 |
| 04–07 | 0167 | 08 | 0212 | 09 | 0278 | 0A | 02ce |
| 0B | 0469 | 0C | 03b6 | 0D | 0927 | 0E | 096c |
| 0F | 0a6e | 10 | 0aca | 11, 12 | 0b4a | 13 | 0be4 |
| 14 | 0c3f | 15 | 103c | 16–1B | 0cac | 1C | 13a3 |
| 1D | 1414 | 1E | 15ce | 20 | 0da3 | 21, 37 | 0de0 |
| 22 | 1800 | 23 | 18a8 | 24 | 1976 | 25, 26 | 1bd0 |
| 27 | 1c90 | 28 | 2071 | 29 | 21c0 | 2A | 0f82 |
| 2B | 120f | 2C | 28a8 | 2D | 3150 | 2E | 2b03 |
| 2F, 30 | 0f0b | 31 | 2eba | 32 | 29bd | 33 | 2f22 |
| 34 | 2ee5 | 35 | 0fe8 | 36 | 2fc7 | 38 | 349f |
| 39 | 2f85 | 3A | 2aaf | 3B | 3038 | 3C | 354d |
| 3D | 2f37 | 3E | 3587 | 3F | 35c3 | 40 | 361f |
| 41 | 3767 | | | | | | |

### 3.2 Opcodes: Curse's table and these differences

- **32 FINDITEM and 40 DESTROYITEMS take 4 operands** (Curse: 1): the item type (0 = any) and three values matched against the item's
  name parts (`:294f`). 40 removes only the first match. Used twice and once, in blocks 4 and 6.
- **41 ADDEP exists** (Curse: no handler): who (0 = the current character, else all) and an amount, divided by the number of
  classes with a level, added to the experience of members whose rec 0x196 is nonzero, with a message. Its one use is in test block 99.
- **IF-skip is Curse's chain unchanged**, so a skipped 32 or 40 moves 1 operand instead of 4 and a skipped 41 none. No shipped
  script has one of them behind an IF (the check's line for that is 0).
- **24 COMBAT without monsters** picks a venue: $4CFC = 1 vault (`tpov_0044:0076`, new), $7F6C shop, $7EE2 temple, else after-combat.
- **0B LOADMON** scales enemies' (rec 0x197 = 1) hit points by the **difficulty level $4CF4** (0–4): HP × (level + 2) / 4, at least 1.
- **27 TREASURE**: 8 operands, seven money words and the item block (below 0x80 a file block, from 0x80 that many random items, 0xFF none).
- **38 PROGRAM**: 0 start menu, 3 stop flag, 6 `tpov_00cb:0000(3)`, 8 the ending (`tpov_00bd:03ab`; the script goes on), 9 camp and then EXIT, 0x11 clear the screen, 0x12 heal the party (`:33f9`).
- **3C PROTECT** calls the journal-word check (`tpov_0047:00d1`); no shipped script uses it.
- Never used by the scripts: 0D, 14, 15, 1D, 1E, 22, 23, 26, 28, 29, 2C, 31, 3C, 3F.
- **CALL (2D)**, uses in the scripts: $0809 (458), $2E10 view refresh (125), $080C (81), $C01E a step (41), $080F `tpov_00cb:0000(3)` (26). Handled but
  unused: $8000, $8001, $B200 (sound), $C01A (wall ahead), $6803 (next picture frame). $0809 waits for Return, $080C is a yes / no
  question (`gtsf-scripts.md` section 3).

### 3.3 Memory

A word for each cell, as in Curse. $4B00–$4EFF globals (DS:5D68), $7A00–$7BFF (DS:5D70), $7C00–$7FFF view and current character
(DS:5D6C), $8000–$9DFF the script itself (bytes, DS:5D74); anything else is a special cell:

| Cell | Read | Written |
|---|---|---|
| $00B1, $00FB, $00FC | DS:8916, 8912, 8914 | ignored |
| $00B8, $00B9, $03DE | not handled | DS:9E76, 9E78, 9E74 |
| $033D | facing (0, 2, 4, 6) | ignored |
| $03B2, $C04D | facing / 2 | facing, taken modulo 4 |
| $C04B, $C04C | position x, y | position, marks a redraw |
| $C04E, $C04F | DS:8503, 8504 | ignored |
| $C059, $C05F | not handled | DS:8910, 8911 |

The view's character cells ($7C00 + n) read and write the record: n 0x14–0x19 abilities (rec 0x11, step 2), 0x20–0x70 rec 0x1E on, 0x72 / 0x73
rec 0x74 / 0x75, 0xA5–0xAC thief skills, 0xBB–0xC7 (odd) the seven coins (rec 0xFB on), 0xC9–0xD0 class levels, 0xF7 rec 0x13C, 0x100
health (rec 0x195, 0x196), 0x10C side and control (rec 0x197, 0x198), 0x2B1 / 0x2B4 place in the party, 0x2CF a value by rec 0x1B, 0x312, 0x33E.
Writing 0x322, 0x324, 0x326 above 0x80 loads wall set 1, 2, 3. Where they differ from Curse's: `gtsf-scripts.md` section 4.

## 4. Art and sound

- `dos-graphics-survey.md` has the picture work: 32 colours, the 16 EGA colours and 16 of each picture's own. The five-plane format has a flag byte
  (bit 0 CGA map, bit 1 EGA map, bit 3 a 24-byte palette of 4 bits a gun).
- Five planes: all `PIC` blocks but one EGA block (3,894 bytes) in `PIC3`, `HEAD`, `BODY`, `BIGPIC`, `CPIC`, `TITLE` and 20 of 42 wall tile blocks. EGA: the
  other 22, `CBODY`, `CHEAD`, `COMSPR`, `SKY` and the three combat floors.
- Sound is played by a resident driver started before the game (PC speaker, two Tandy kinds, AdLib, Sound Blaster, none); samples in
  `ZOUNDS`, one song in `MUSIC` through PoD's kind of driver block.

## 5. Records and rules tables

Character, item and effect records are Curse's sizes (422, 63, 9). Program tables against Curse v1.3, byte for byte:

| Table | GtSF | Curse | Result |
|---|---|---|---|
| Spell names, 41 × id | DS:3341 | DS:27BF | equal for ids 1–100 |
| Spell table, 16 × id | DS:435E | DS:37DC | **6 bytes in 4 spells**, below |
| Class bits, thief tables, from DS:4A3E for 221 bytes | DS:4A3E | DS:3EBB | equal |
| Class minimums, alignments, class choices | DS:4D14, 4D7A, 4B9A | DS:4174, 41DA, 3FFA | equal |
| Experience and spell gains, 99 × class | DS:4E34 | DS:4293 | equal, all eight classes (one byte before level 1 aside) |
| Creation table (coin values and on) | DS:17B0 | DS:0CA4 | equal at the start |

Spell table changes (field = byte of the 16, Curse → GtSF): 35 Strength 11: 0 → 2; 42 Prayer 6: 0 → 3; 45 Blink 7: 0 → 1 and 11: 1 → 2;
50 Invisibility 10' Radius 2: 0 → 1 and 6: 9 → 14. No new spell.

**New: experience for the levels above 12**, seven longs at DS:4B1C, one a class (cleric 225,000, druid 750,000, fighter 250,000, paladin 350,000, ranger 325,000,
magic-user 375,000, thief 220,000). `tpov_010f:14e9` gives the experience a level needs: the table's row up to level 12, from 13 to 40 the row of
level 12 plus (level − 12) × that long, and "never" from 41. Training stops at the level per class at DS:1498, then at race limits in code (`gtsf-tables.md`).

The races include the half-orc; the classes are Curse's. Difficulty: five levels.

## 6. Save game

Written by `tpov_00b0:3e11`, slots A–J, `savgam` + letter + `.dat`, in this order:

| Bytes | What |
|---|---|
| 1 | DS:6B4E, the game area |
| 0x800 | globals (DS:5D68) |
| 0x800 | view and current character cells (DS:5D6C) |
| 0x400 | DS:5D70 |
| 0x1E00 | the script (DS:5D74) |
| 5 | DS:8500: x, y, facing and two more |
| 1, 1 | DS:5D8B, DS:5D8A |
| 3 × (2 + 2) | the three wall sets |

12,820 bytes up to here. The party follows as `CHRDAT` + letter + number files (character writer `:0b14`, 422 / n × 63 / n × 9); the main file lists the names (`gtsf-save.md` section 1). Last,
the vault is copied from `vault.dat` to `vault.` + letter. No save ships with the game.
Its Add reads Pool of Radiance and Hillsfar characters too (`gtsf-save.md` section 1); they go on to TotSF.

## 7. The program and the Ghidra project

`~/snap/ghidra/common/gtsf12/` (its `README.md` has recipe and address tool; decompiled text in `decomp/`): root 41,168 bytes, 51 overlay units, 1,957
functions. **Every routine starts with Turbo Pascal's stack check**, which no other game here has; the stock `retrore compare` therefore finds few pairs
(TotSF 437, Curse 200) and ranks the games wrongly. With the check stripped, of the 1,077 routines of 8 or more instructions:

| Against | Pairs ≥ 0.95 | ≥ 0.8 | ≥ 0.6 | Instructions at ≥ 0.6 (of 120,166) |
|---|---|---|---|---|
| **Curse v1.3** | 299 | 467 | 641 | **57,259** |
| CoK v1.2 | 166 | 273 | 427 | 36,393 |
| TotSF v1.00 | 116 | 185 | 342 | 28,158 |
| SotSB v1.3 | 83 | 173 | 308 | 25,441 |
| DKoK v1.10 | 123 | 190 | 313 | 22,996 |
| PoD v1.10 | 104 | 166 | 288 | 20,644 |

### 7.1 Unit map

Percent = instructions with a Curse pair of 0.6 or more.

| Unit | Role | Curse | % |
|---|---|---|---|
| 0040 | ECL handlers | 003c | 56 |
| 0053 | VM core | 004c | 85 |
| 004a | temple | 0042 | 61 |
| 004d | after combat | 0045 | 51 |
| 0050 | shop | 0048 | 61 |
| 005e | fight start and menu | 0057 | 62 |
| 0061 | computer's turns | 005a | 75 |
| 0064 | combat map | 005d | 92 |
| 0067 | start-up | 0060 | 15 |
| 006a | effect handlers | 0064 | 70 |
| 0097 | combat turn | 008d | 46 |
| 00a3 | exploring | 0099 | 45 |
| 00ac | camp | 009d | 61 |
| 00b0 | save, load, characters | 00a1 | 26 |
| 00b6 | creation, menus, training | 00a7 | 19 |
| 00c0 | character view, items | 00af | 31 |
| 00c7 | clock, rest | 00b6 | 42 (TotSF 73) |
| 00cb | money | 00ba | 36 |
| 00d3 | spells | 00c2 | 72 |
| 00f4 | effect dispatch, damage | 00e3 | 92 |
| 00fe | party | 00ed | 75 |
| 010f | class change | 00fe | 69 |
| 0116 | text and menus | 0104 | 24 |
| 011b | view redraw | 010d | 100 |
| 011e | pictures | 0110 | 22 |
| 0123 | map and walls | 0116 | 39 (TotSF 66) |
| 012a | area search | 011c | 40 (TotSF 64) |
| 012f | 3D view | 0121 | 93 |
| 0138 | combat icons | 012a | 91 |
| 013d | opcode names for debugging | 0130 | 100 |

No Curse partner: 0044 vault; 0047 journal-word check; 00a6 a debug menu (add items, teleport, change a character, disable combat; TotSF 0071 35%); 00a9 a map
editor (TotSF 006e 78%); 00ba joystick and mouse set-up (TotSF 0083 45%); 00bd the ending; 0037 and 003a set-up and save prompts; 0146 `8X8D` tiles; 0160 the
song; 0177 joystick. 0149, 0150, 0157, 0168, 016d and other small ones are Curse's root code moved into overlays `[?]`.

### 7.2 New against Curse, seen so far

The vault (coins and items, its own file with each save), difficulty levels, bandaging and speed in the fight menu, a joystick and mouse, five-plane pictures, digitized
sound. The debug menu and the map editor are left over from development; how they are reached is not read.

## Versions

| File | v1.2 sha256 | v1.00 sha256 |
|---|---|---|
| `GAME.EXE` | `97fdc658a0939a24…` | `3d8cc7c48c961975…` |
| `GAME.OVR` | `c2e64df225bf8002…` | `dba35f4ef6c0a1ae…` |

v1.2 also changes the three sound programs, scripts 2, 3, 4, 6, 11, 13, 14, 15, 20, 21 and 27, item block 30 of `ITEM6`, and many monsters in
`MON2–6` (rebalanced; items and effects added). `GO.BAT` is only in v1.2. Everything else is identical. **Base for the rules: v1.2.**

See [the comparison of both DOS programs](gtsf-verification.md) for raw overlay addresses, original-program runs and Client scenes.

v1.00 is imported too (s246): v1.2's rules, its own words, scripts and monsters; how its program is read: `gtsf-tables.md` section 7. Rules of v1.2 it does not
have in its program: no fireball under water, effect 0xA1 (a hit point back each round; no monster of v1.00 has it).

## Amiga v1.00 (SPS 2160)

Program `GateWay` 290,908 on disk A, with `Always`, `ComSpr`, `Sky`, `Walls` `.tlb`, `Sounds` and `Strings` `.glb`, `Items.dat` 2,048, and `Save/` with six `.guy` (566–708 bytes)
**and a saved game** `savgamA.dat` (16,621). Disk B: portraits, `Cpic`, `Pic`, `Title` and the combat floors as `.tlb`, `Item`, `MonCha`, `MonItm`, `MonSpc` as `.glb`. Disk C:
`BigPic`, `Sprit`, `Tiles`, `Walls` `.tlb`, `ECL`, `Geo`, `WallDef` `.glb`. The same library kinds as Curse's and Silver Blades' Amiga versions. Art
and sounds are imported (s246; `gtsf-art.md` section 3, `sound.md` section 17).

## 8. Work list, in order

- **G2, ECL profile** (small): Curse's profile with 32, 40 and 41, the venues of 24, the difficulty in 0B, the cells of 3.3 against Curse's, the CALL ids.
- **G3, records and tables** (small): Curse's readers; `ITEMS.1` with 128 rows of 24 bytes; experience above level 12; the level limits; the spell changes.
- **G4, import, saves and the vault** (as Curse): the save of section 6, checked on saves made by the program.
- **G5, art and sound** (larger than Curse's): the five-plane decoder with palettes, `ZOUNDS`, the song.
- **G6, ledger and host** (the main part): 641 of 1,077 routines have a Curse pair to start from. Read first: 00b6 creation and training, 0097 combat turn, 00b0, 00c0, 00cb, 0044.
- **G7, screens and tools**: the shell's vault, difficulty and FIX exist already; community reports GSF-B1 to B6 (`community-issues.md`).
- **G8, Amiga**: the library readers exist; records and save to compare.
- **G9, gate**.

## Test-data recipe (built by `test_data.sh` as `gtsf` and `gtsf-amiga`)

`mcopy -s` the v1.2 image into a scratch folder, then `7z x DISK1.ARJ` and `7z x SAVE.ARJ` into one folder. Amiga: `xdftool <copy of each ADF> unpack DIR`.

## Open

Which rules in 006a, 00d3 and 0097 changed; the vault file's layout; the name list in the save; the meaning of bytes 15 to 23 of an `ITEMS.1` row; palette expansion and colours 16–17 (`dos-graphics-survey.md`);
units 0149, 0150, 0157, 0168, 016d; how the debug menu is reached; the Amiga blocks against DOS; what v1.2 changed in the program.
