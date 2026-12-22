# Survey: Death Knights of Krynn (DOS, 1991): formats, ECL, program

Status: **survey (G1)**. No rules work, no importer; the only code is the `--vm dkk` table of `tools/scripts/ecl.py`.
Its job is to say which ported game each file and routine is nearest to and what is new. Facts are read from the files
and the program; each names its offset or tool. Anything not checked is marked `[?]`.

Main target: **v1.10** (1992-08, two 720K images, TOSEC `[m]`). Compared: **v1.0** (1991-02) and the German **v1.05**
(1991-10), see "Versions". Amiga v1.0 has its own section. Sources: `reverse-engineering/dos/original-images/SOURCES.txt`
and `reverse-engineering/amiga/original-images/SOURCES.txt` (game `dkok`): the sha256 of all 18 DOS and 9 Amiga master
files matches a SOURCES line. Unpacked copies only.

Offsets: "DS:NNNN" is the program's data segment (paragraph **0x0BCE**, image 0xBCE0 in the EXEPACK-unpacked
`START.EXE`). Unit addresses `tpov_NNNN:off` are the dkok110 Ghidra project's (section 7). "rec" is the main character
record, "wiz" its caster part (section 5).

**Nearest game: Champions of Krynn (CoK) for the rules and the program, Pools of Darkness (PoD) for the way it is
stored.** The program pairs best with cok12 (719 routines, 236 with the same body; PoD 531 / 173, section 7). But the
walls (one 256-tile set, 2,340-byte wall sets, BACK and SKYGRND), `ITEM0`, the split character record, the byte-wide VM
cells and ten opcodes' operand counts are not CoK's but PoD's or new. CoK's importer reads almost none of the new files unchanged; PoD's readers with
EGA pictures are the start for walls, maps and records.

## Sources

- DOS v1.10: `INSTALL.EXE` 36,253 (1992-08-10, LZEXE), `DISK1.ARJ` 622,605 (1992-08-12), `SAVE.ARJ` 3,854 (1992-08-07).
- DOS v1.0 and v1.05: `INSTALL.COM` 6,098, `DISK1.EXE` and `DISK2.EXE` (PKZIP self-extractors, 7z reads them). The
  3.5" and 5.25" sets hold the same files byte for byte, for both versions.
- Amiga v1.0 (SPS 0987): `amiga/original-images/dkok/v1.0-en-sps0987-ipf/derived-adf/` (2 ADFs).
- Manuals: `docs/manuals/dkok/`. Not read for this survey.

## 1. File inventory (v1.10, 78 files after 7z of DISK1.ARJ + SAVE.ARJ)

`dax.py` / the DOS DAX reader takes every `.DAX` file. "Digit" is the number in the file name.

| Family | Files | Blocks / raw sizes | Nearest |
|---|---|---|---|
| Program | `START.EXE` 74,299 (EXEPACK, TP 6.0), `GAME.OVR` 252,469 (FBOV) | 35 overlay units | CoK (section 7) |
| ECL | `ECL1–3` | 1: 2,16,17,32–36; 2: 48–51,64–67; 3: 80–84,96–99 (25 blocks) | PoD's table with changes (section 3) |
| Maps | `GEO1–3` | 1: 32,33,34,36; 2: 48–51,64–67; 3: 80,82,83,96–99; all 1,026 bytes | the same block size as every game |
| Walls | `WALLDEF1–5` | ids 1; 3,4; 5,6; 2; 7; each 2,340 bytes (3 × 780) | PoD |
| Font + tiles | `8X8D1–5` | 8X8D1: 201 (1,416), 202, 203 (1,457), 204 (49), wall set 1; the others one block per wall set; 8,209 bytes = 17 + 256 tiles × 32 | layout PoD, pixels EGA; blocks 201 and 203 are CoK's bytes |
| Backdrops | `BACK1–5` (3,889 each, ids = wall set ids), `SKYGRND` 1 (1,953), 2 (3,889) | | PoD's families; CoK's `SKY` is gone |
| Pictures | `PIC1–7` (6/10/14/3/4/5/1 blocks), `SPRIT1–4` (2/3/7/4), `CPIC1` (106), `BIGPIC1–3` (112, 113; 114; 115: 18,257) | | CoK's EGA format; no `HEAD` / `BODY` |
| Combat art | `CBODY` 128, `CHEAD` 56, `COMSPR` 44 (0–21, 128–149), `DUNGCOM`, `WILDCOM` | | CBODY, CHEAD, DUNGCOM = CoK's files; no `RANDCOM`, no `CURSOR` |
| Title | `TITLE` | 4 blocks: 32,017 × 2, 12,817, 14,097 | CoK's shape |
| Monsters | `MON1CHA` (64 × 216), `MON1WIZ` (14 × 220), `MON1ITM` (× 63), `MON1SPC` (× 9) | one bank | PoD's split |
| Items | `ITEM0` (1 block, 1,632 = 96 templates × 17), `ITEMS` 2,050 | | PoD; `ITEMS` is CoK's but for 2 bytes (section 7.2) |
| Sound | `SOUND` 14,064 (unused), `MUSIC` (8 blocks) | section 4 | SOUND = CoK's file; MUSIC = PoD's driver and format; no `MIDI` |
| Shipped party | `CHRDATA1–6.GAM` 216, `.WIZ` 220, `.JNK` 252, `.EFF` 9/18/27 (none for 1), `SAVGAMA.PTY` 2,913, `VAULTA.DAT` 12 | | PoD's scheme (section 6) |

Byte comparison with CoK v1.2: `CBODY`, `CHEAD`, `DUNGCOM` and `SOUND` are identical files. Block by block, only 8X8D1
201 and 203 and the bodies of MON1SPC 31 and 32 (CoK's MON2SPC 28) recur. No map, script, wall set, picture or monster
record is shared. In `COMSPR`, CoK's blocks 3, 5, 8 and 25 (and +128) recur here as 3, 5, 8 and 15 (16 for CoK 153).

## 2. Maps (GEO)

19 blocks of 1,026 bytes, the size of every other Gold Box map block; four planes of 256 behind a first word the loader ignores (`dkk-records.md` "GEO").

## 3. ECL

- Every block starts with 0x1388, the base is $8000 and vector 4 (init, counted from 0) points to $8014 in every
  block, as in CoK.
- `ecl.py check --vm cok` and `--vm sotsb` **fail** (wrong operand counts at block 17). `--vm dkk` (added for this
  survey) takes all 25 blocks: 142,756 bytes, 98.8% on hard paths, "hard paths decode cleanly, no overlaps". The v1.0 and
  v1.05 scripts give the same result. `--vm pod` also ends with no error, but that proves nothing: its 21 and 37 rows take one
  operand too few, and the stray third operand's type byte 0 then reads as EXIT. The counts below rest on the handlers'
  loader calls.
- **So G2 starts from PoD's profile (`pod-ecl.md`), not CoK's**, with CoK's address map.

### 3.1 Program

VM unit `tpov_0041`, handlers `tpov_002f`. **Dispatcher `tpov_002f:2a54`** (selector DS:C60D): 0x00–0x41 all have a
handler, 0x1F included; 0x42–0xFF do nothing. Run loop `:2cd5`, script switch `:2d28`, area loop `:2e06`. Operand loader
`tpov_0041:0000`, value fetch `:0136`, script init `:01c1`, IF handler `:0cdc`, IF-skip `:1b48`, ECL loader `:0313`.

Handlers in `tpov_002f` (case chain read with `retrore case-chain`):

00 :0000, 01 :009b, 02 :00b8, 03 :00cd, 04–07 :014a, 08 :01fb, 09 :025d, 0A :02af, 0B :0472, 0C :038f, 0D :0916,
0E :096c, 0F :0a3b, 10 :0a85, 11/12 :0afd, 13 :0b99, 14 :0bed, 15 :1068, 16–1B `tpov_0041:0cdc`, 1C :1376, 1D :1b5f,
1E :1452, 1F :279f, 20 :0d52, 21/37 :0daa, 22 :1b9e, 23 :2859, 24 :16ec, 25/26 :189e, 27 :1933, 28 :1a76, 29 :28c9,
2A :0fb2, 2B/31 :11fd, 2C :2878, 2D :2294, 2E :1ca2, 2F/30 :0f3f, 32 :1bdd, 33 :202d, 34 :1ff8, 35 :1018, 36 :210f,
38 :23dd, 39 :20a9, 3A :1c90, 3B :2177, 3C :28d2, 3D :2056, 3E :2487, 3F :24b6, 40 :250a, 41 :25f1.

### 3.2 Opcodes whose operand count differs from CoK

Counts from the handlers' loader calls (capstone scan of every handler). All other opcodes take CoK's counts.

| Op | CoK | DKoK | What it does here |
|---|---|---|---|
| 0C SETUPMON | 3 | **4** | monster DS:C60F, distance (view byte $7EC0), picture DS:C610, 4th = side mask DS:C4CC |
| 1D | 1 | **0** | wait for a key |
| 1F | no handler | **1** | journal-entry line, then a key |
| 22 | 2 | **0** | Yes / No, answer in the = / ≠ flags |
| 23 | 4 | **0** | clear the text, refresh the view (`tpov_0041:1dd9`), EXIT |
| 27 TREASURE | 8 | **4 + n** | three dwords added to the pool (DS:BE58, BE5C, BE60), a count, then n template ids of `ITEM0` (17-byte rows at DS:A2B8). PoD's "255 = random item" is not here |
| 29 | 14 | **0** | nothing (PC + 1) |
| 2C | 6 | **1** | operand ≥ 0x80: music piece (operand & 0x7F) by root:5dfd; 1–6: sound effect, the byte at DS:0001 + operand |
| 31 | 0 | **2 + n** | HMENU that clears the text window first (the same routine as 2B) |
| 3C | 0 (stub) | **1** | fills the shop with stock list 1–8 (first index DS:0008, count DS:0010, ids DS:0018), then the shop `tpov_003e:06f3` |

Same count, changed meaning:
- **21 / 37 LOADFILES / LOADPIECES** (:0daa): map id at $4BC5, wall flags $4BE7 / $4BE8, 3D flag $4BE6. Wall sets go into
  four slots (k = 0..3, table DS:C078); one set of 2,340 bytes fills three from slot 1 on (code call `tpov_00f7:0ec5`).
  With two sets the operand-to-slot order is in `dkk-ecl.md`.
- **24 COMBAT** with no monsters: $4D00 = 1 opens the vault (`tpov_0032:000e`), view $7F6C = 1 the shop, $7EE2 = 1 the
  temple (`tpov_0038:07d3`), else the after-combat screen (`tpov_003b:1318`). A fight is `tpov_004b:00ec`.
- **38 PROGRAM**: 0 the start menu (`tpov_0061:010b`), 9 camp (:237e), then EXIT only while $4CF7 = 1.
- **2D CALL** (:2294): keys 0x2DCB view refresh (SotSB's key; CoK's is 0x2E10), 0xB203 sound, 0xC01E step, 0xC018 wall
  ahead, 0x6803 next picture frame.
- **41 ADDEP** (:25f1): operand 1 not 0: each member with rec 0xC8 set gets operand 2 (a word) divided by its number
  of classes with a level (rec 0x45–0x4C), added to rec 0x62; operand 1 = 0: the selected member only. **3B SPELL** (:2177) searches 74 memorised slots (wiz 0–0x49).

**IF-skip table** (`tpov_0041:1b48`): 1 operand: 01, 02, 0A, 0E, 11, 12, 1F, 20, 2C, 2D, 32, 34, 36, 38, 39, 3C, 3F, 40; 2:
03, 08, 09, 0F, 10, 41; 3: 04–07, 0B, 0C, 21, 28, 2A, 2F, 30, 35, 37, 3B; 4: 14; 5: 2E; 6: 1E; the rest 0. Against the loader it
mis-skips 0C (3, takes 4), 34 and 36 (1, take 2) and the variable ones 15, 25, 26, 27, 2B, 31.

Not used by any script: 15 VMENU, 32 FINDITEM, 34 CLOCK, 3F FINDSPECIAL, 40 DESTROYITEMS. Used often: ADDEP 62, YESNO
159, HMENU 40, 31 71 times, 1D 1,024 times, 3C 8 times.

**Against PoD's profile** (what G2 changes in it): 21 takes 3 operands (PoD 2); 37 is LOADPIECES with 3 (PoD FINDCHAR,
2); the IF-skip of 0C is 3 (PoD 4) and of 21 and 37 is 3 (PoD 2); TREASURE has no 255 case; the shop lists sit at other
addresses and hold first index and count (each first + count is the next list's first; PoD's hold first and last); the
addresses are CoK's, not PoD's.

### 3.3 Memory: CoK's addresses, one byte each

The classifier `tpov_0041:0679` has CoK's ranges: $4B00–$4EFF globals, $7C00–$7FFF view, $7A00–$7BFF, $8000–$9DFF
script. **But one address is one byte of storage** (areas 0x400, 0x400, 0x200 and 0x1E00 bytes at DS:8C2D, 8C31, 8C35,
8C39); CoK keeps a word per address. The operand type gives the width: below 2 one byte, else two bytes from
consecutive addresses (reader `:0d85`, writer `:0bc1`). An unmapped read gives 0.

Special cells, against CoK:
- Reads: $4BEA facing DS:C075, **$4CF8 always 1**, $033D facing, $C04B / $C04C x / y, $C04D facing (halved in 3D), $C04E,
  $C04F DS:C076 / C077. CoK's $00B1, $00FB, $00FC are gone.
- Writes: $4BFD, $4BFE set DS:DB77; a change of $4BE6 sets game mode DS:8C4E to 3 (0) or 4; $C059 DS:C5F6, $C05F
  DS:C5F7. CoK's $03DE, $00B8, $00B9 are gone.
- View fields ($7C00 + n, reader `:073a`, writer `:0a9a`) keep CoK's numbers on the new record: 0x1B–0x64 are the 74
  memorised spells in wiz, 0xEB a class mask built from the levels.
- Script init sets $7ED2 and $7ED3 to 0; unless a save is loading it also clears $4C00–$4C1F and $7F79–$7F82.
- NEWECL keeps the current id in $4BF2 (position in $4BF0 / $4BF1). A new game starts at block 16, the demo at block 2.
- Moon phases are at CoK's cells $4CF9–$4CFB (byte 0x1F9–0x1FB), the day counters at $4CFC–$4CFE, stepped by
  `tpov_009a:0117` with CoK's limits 8, 1, 6.

## 4. Art and sound

- **EGA 16 only.** `gbpic.py` decodes every picture block of all 32 art files with no error (8X8D1's font blocks
  skipped as in CoK); a sheet of titles, backdrops, the overland and combat tiles was looked at and has the right
  colours. `BIGPIC` 112 is the overland map. There is no VGA file.
- **8X8D wall tiles**: 17-byte header, then 256 tiles of 32 bytes (4 planes); `gbpic.py` writes no picture for them.
  CoK's blocks have 70 tiles (2,257 bytes). `WALLDEF` bytes are tile numbers, as PoD (`pod-view3d.md`).
- **BACK / SKYGRND**: full backdrops of the 3D view (sky and ground, or a room), one `BACK` per wall set. How the
  program chooses between them: `dkk-amiga-art.md` section 5.
- **SOUND.DAX** is CoK's file and looks like a dead leftover: the program has the name string "MUSIC" (root:5e76,
  root:5f55) but none for "SOUND" or "MIDI", and there is no `MIDI.DAX` with its drivers.
- **MUSIC.DAX**: block 0 (12,528 bytes) is **PoD's music driver byte for byte** (compared with PoD v1.10's `MUSIC.DAX`
  block 0 and `SOUND.COM`); blocks 1–7 are GLBR songs in PoD's format (5,098 / 1,268 / 1,086 / 712 / 982 / 858 / 5,116
  bytes), none of them a PoD song. `PodMusic` should play them as they are (they do, s231).
- The setup texts (DS:2744 on) offer CGA, EGA and Tandy, and C/MS, AdLib, Tandy, PC speaker or silence.

## 5. Records

| Record | CoK | **DKoK** | PoD | Where checked |
|---|---|---|---|---|
| Character / monster | 409 | **216** (0xD8) + caster part **220** (0xDC) | split too | `.GAM` / `.WIZ`, every `MON1CHA` / `MON1WIZ` block |
| Item | 63 | **63** | | `.JNK` 252 = 4 × 63, `MON1ITM` |
| Effect | 9 | **9** | 9 | `.EFF`, `MON1SPC` |
| Item template | none | **17** (96 in `ITEM0`) | | `ITEM0` 1,632 |

The caster part hangs at far pointer rec 0xC2. It is absent for class 2, 6 and 0x0E (fighter, thief, fighter/thief).

Field map, read from the CoK import's copy table (`tpov_005a:10d7`), CoK offset → DKoK:

| CoK | bytes | DKoK | holds |
|---|---|---|---|
| 0x00 | 30 | rec 0x00 | name, abilities (0x10 on) |
| 0x58 | 11 | rec 0x1E | race 0x20, class 0x21, knight order 0x22, deity 0x23, robe 0x24, age 0x26, HP maximum 0x28 |
| 0xCF | 8 | rec 0x29 | |
| 0xDA | 12 | rec 0x31 | effects pointer 0x3A |
| 0xF3 | 39 | rec 0x3F | steel, gems, jewelry; levels 0x45–0x4C; old levels 0x4D; gender 0x55; alignment 0x56; experience 0x62 |
| 0x11A | 2 | rec 0x6B | |
| 0x130 | 3 | rec 0x6D | |
| 0x135 | 12 | rec 0x70 | icon 0x72 |
| 0x142 | 70 | rec 0x7C | items pointer 0x7D, next member 0xB9 |
| 0x188 | 17 | rec 0xC7 | status bytes 0xC7, 0xC8 |
| 0x1E | 58 | wiz 0x00 | memorised spells (room for 74) |
| 0x63 | 107 | wiz 0x4A | known spells (room for 114) |
| 0x11C | 4 × 5 | wiz 0xBC | spell slots, now 4 lists × 8 levels (cleric, druid, special, mage: `dkk-camp.md` section 1) |

**Money**: only steel, gems and jewelry are left; the silver, copper, bronze and platinum words are not imported. NPC
flag byte: rec 0x3E.

### 5.1 The import of CoK characters

- The load menu (`tpov_005a:1ef0`) asks which game (DS:3337); DS:C468 is 0 for a CoK character, 1 for the game's own.
  CoK's saves are looked for in the folder at DS:99A4. A whole CoK save can be loaded; members whose NPC byte is over
  0x7F should be dropped, but the byte tested is one the import never fills, so CoK's NPCs come along (an original bug, fixed;
  `dkk-cok-import.md`, which has the whole import). Single characters come in from `.who` / `.sav` with `.stf` and `.sfx`.
- `tpov_005a:10d7` copies the fields above, clears the pointers, and changes the age: races 0 and 1 to at most
  1,200, race 2 at most 200, races 3 and 4 at most 300, kender (5) over 199 to 70, humans (6) over 50 to 50.
- Items (loop `:16d5`–`:180d`): all are taken **except types 42, 47, 58, 60, 63, 69 and 72** (item byte 0x2E, set at
  `:10b7`). Effects are all taken.
- Then the derived values are worked out again: `tpov_00cf:0e46`, `tpov_00c5:16d8`, `tpov_00e5:050b`.
- Experience and levels stay. Position, quests and script cells of the CoK save are not used.

## 6. Save game

Files: party `SAVGAM<slot>.PTY`, members `CHRDAT<slot><n>.GAM / .WIZ / .JNK / .EFF`, `VAULT<slot>.DAT`; working vault
`tmpvault.dat`; roster `<name>.PC`. Save `tpov_005a:2808`, load `:1ef0`, characters `:0abc` / `:0e0c`, monsters `:19a2`,
vault read `:2e1d` and write `:302d`.

`SAVGAMA.PTY` is 2,913 bytes (offsets checked on the shipped save):

| Offset | Bytes | Holds |
|---|---|---|
| 0 | 1 | disk digit (DS:98A2) |
| 0x001 | 0x400 | globals $4B00 |
| 0x401 | 0x400 | view $7C00 |
| 0x801 | 0x200 | $7A00 |
| 0xA01 | 5 | position DS:C073 (`07 0d 00 …`) |
| 0xA06 | 2 | previous and current game mode |
| 0xA08 | 16 | 4 wall slots × 2 words (CoK has 3 slots) |
| 0xA18 | 1 | party count (6) |
| 0xA19 | 8 × 41 | member file names |

`VAULTA.DAT` is 12 zero bytes in the shipped set: the vault's money; its items follow (`dkk-save.md`).

## 7. The program and the Ghidra project

- Ghidra: `~/snap/ghidra/common/dkok110/proj.gpr` (README beside it), made exactly as cok12 (stock `retrore load`: root + 35
  units, 475 stubs, 631 relocations; 1,617 functions). `bin/dkokaddr` maps OVR offsets, `tpov_NNNN:off` and DS.
- Texts moved from the overlay units to the data segment (DS:0868 to about DS:7200).
- Routine pairing (`retrore compare BEFORE dkok110 --limit 1000`):

  | From | Functions | Pairs | Root same / changed | Overlay same / changed | Instructions in pairs |
  |---|---|---|---|---|---|
  | **cok12** | 1,627 | **719** | 123 / 121 | 113 / 362 | **56,422** |
  | cotab13 | 1,680 | 543 | 116 / 122 | 65 / 240 | 38,567 |
  | pod110 | 1,718 | 531 | 105 / 99 | 68 / 259 | 37,944 |
  | sotsb13 (TP 5.5) | 1,935 | 428 | 94 / 126 | 47 / 161 | 31,253 |

  328 routines of 20 instructions or more (46,228 instructions) have no CoK pair. An unpaired routine is not
  necessarily new: the split record and moved texts change the shape of many that do what CoK's or PoD's do.

### 7.1 Unit map

Percent = share of the unit's instructions in CoK pairs.

| DKoK | CoK | PoD | % | What |
|---|---|---|---|---|
| 0029 | 0038 | | | low-memory warning |
| 002c | 003b | | | title and credits |
| 002f | 003e | 0040 | 76 | ECL handlers |
| **0032** | none | 0046 | 0 | **vault** |
| 0035 | 0041 | | 73 | copy-protection word lookup |
| 0038 | 0044 | 004c | 0 | temple |
| 003b | 0047 | 004f | 0 | after-combat |
| 003e | 004a | 0052 | 0 | shop |
| 0041 | 004e | 0055 | 82 | VM core |
| 004b | 0058 | 005f | 49 | fight start, encounter |
| 004e | 005b | 0062 | 43 | combat AI (71% paired with PoD) |
| 0051 | 005e | 0065 | 53 | combat map, placement |
| 0054 | 0092 | 0068 | | exploring: steps, doors, explore commands (91% paired with PoD) |
| 0057 | 009a | 006b | 59 | camp |
| 005a | 009e | 006e | 43 | save, load, characters |
| 0061 | 00a4 | 0075 | 27 | creation, menus, training |
| 0065 | 0061 | | | start-up (ITEM0, COMSPR, 8X8D1, SKYGRND, ITEMS) |
| 0068 | 0065 | 007c | 19 | effect handlers (69 routines unpaired) |
| 0089 | 0088 | 00a1 | 16 | combat turn, attack, cast |
| 0092 | 00a8 | 00aa | 39 | character view, items |
| 009a | 00af | | 100 | clock, moons |
| 009d | 00b3 | 00b5 | 64 | money: pool, share, take, appraise |
| 00a3 | 00ba | 00bb | 43 | spells, monster specials (70 routines unpaired) |
| 00c5 | 00db | 00e2 | 90 | effect dispatch and checks |
| 00cf | 00e6 | 00ec | 85 | party and common routines |
| 00e2 | 0096 | | 84 | overland |
| 00e5 | 00f7 | | 30 | class recalculation |
| 00e9 | 00fd | 0108 | 43 | text and menus |
| 00ef | 0102 | | 100 | view and overland redraw |
| 00f2 | 0105 | 0111 | 89 | pictures |
| 00f7 | 010b | 012a | 35 | map and wall sets |
| 00fd | 0111 | 0130 | 100 | fight: area search, line walk |
| 0102 | 0116 | 0135 | 76 | 3D view |
| 010b | 011f | | 100 | combat icons |
| 0184 | 01c3 | | 32 | 8x8 tiles |

The units with little or no CoK pairing, and where to look first: 0032, 0038, 003b, 003e (PoD's vault, temple, treasure,
shop), 0068 and 00a3 (new effects and spells), 0089 (combat on the split record), 0061 and 00e5 (the longer tables), 00f7
and 0184 (PoD's wall sets).

### 7.2 New rules (what CoK does not have)

- **Level caps** (experience table DS:7638, 10 rows of 0xCC bytes): every class stops at **level 14** and the **thief at
  18**; CoK's stop at 7 to 9. CoK's thresholds are unchanged where both have them.
- **Longer tables**: spell-slot gains 17 levels × 8 spell levels (CoK 11 × 5), with changed mage rows and ranger spells
  from level 8 on; THAC0 19 bytes per class (from about DS:71F1); saves DS:7ED3 with 18 levels × 5; thief skills
  DS:72AB to level 18. The hit-dice, constitution, dexterity, start-age, age-category and placement tables compared equal.
- **New characters** start with 210,003 experience, two classes 105,002, three classes 70,001 (`tpov_0061:0ba7`–`:0e1c`;
  CoK 1,251 to 5,000).
- **Changed creation rules**: one race limit (DS:73B3, row 1, byte 8: 3 → 6); paladin added to three rows of the class list
  (DS:7423); higher class minimums (about DS:75B2); wider alignment sets for paladin and ranger (`dkk-party.md`).
- **Spells**: 114 (CoK 107), dispatch DS:C150, table DS:6A80 + 16 × id, names DS:5825 + 41 × id. New ids: 108 Delayed Blast
  Fireball, 109 Mass Invisibility, 110 Power Word Stun, 111 Mass Charm, 112 Mind Blank, 113 Otto's Irresistible
  Dance, 114 Power Word Blind. CoK ids now used for others: 2 Barkskin, 4 Charm Person or Mammal, 7 Resurrection, 17
  Restoration, 36 empty, 40 Harm, 53 Heal, 56 Death Spell, 60 Disintegrate, 63 Globe of Invulnerability, 66 Stone to
  Flesh, 72 Flesh to Stone, 90 Iron Skin, 98 Fire Touch. Rows 42, 45, 48, 50, 73, 97, 105 and 107 also differ from CoK's. Many of the new
  spells are in PoD or SotSB (`dkk-program-tables.md`). An imported character's known list needs an id check: CoK's
  107 known bytes are copied in place, so a replaced id becomes the new spell.
- **Effects**: 124 handlers in the dispatch table DS:BE7E: ids 1–121, 127, 128, 130 (CoK 122: 1–120, 126, 128). Which ids
  changed meaning: `dkk-effects.md`.
- **Turning** (table near DS:05A4) differs from CoK's (`dkk-combat.md` section 6).
- **Vault and bank** (`tpov_0032`; a fee is taken on a bank withdrawal), item appraisal, five named difficulty levels, a demo
  entry in the menu.
- **Items**: `ITEMS` differs from CoK's in row 39 byte 15 and row 45 byte 8 (16-byte rows counted from the file's start).
- **Moons**: CoK's rules carry over (section 3.3).
- **Knight orders**: the same three and the same "change order" step; the sword and rose tables now run to level 14.

## Versions

- **v1.0 → v1.10**: only the program changed, exactly as CoK v1.1 → v1.2 and in the same week of August 1992. `START.EXE`
  77,137 (TP 5.5) → 74,299 (TP 6.0, EXEPACK); `GAME.OVR` 258,772 (TPOV, 1991-02-27) → 252,469 (FBOV, 1992-08-12). The
  other 76 files are byte-identical. What the program change fixes was not compared: v1.10 is the rules base.
- **v1.0 → German v1.05**: `ECL1–3`, `GAME.OVR` 259,931, `START.EXE` 92,144 and `MON1CHA/ITM/SPC/WIZ` differ; everything
  else is identical.
- **What TOSEC's `[m]` is**: only the disk level. The boot sector's OEM name is `Z DS3.2` (a Zenith DOS format), there is no
  volume label, and the root directory has one deleted 27-byte `?HKLIST.CPS`, an anti-virus checklist. The two FATs agree;
  one free cluster (651) has remnants of a directory, the other 63 are zero. All three files are whole archives (`7z t` clean) and
  the 76 data files equal the clean v1.0's. There is no sign of a patched program, but **no second v1.10 copy exists here to
  prove it**.
- **Compilations**: Collectors Edition vol. 2 (1994) ships v1.0 (the same image as the clean one), so it is no cleaner v1.10.
- **Rules base: v1.10.** It is the last program, its data is the clean v1.0's, it is TP 6.0 like cok12 and cotab13 (so routines
  pair and the stock loader reads it). v1.0 is the check if a routine looks tampered with.

  | File | v1.10 sha256 | v1.0 | v1.05 |
  |---|---|---|---|
  | `START.EXE` | `5426c2098b92eb07…` | `2c2549c8ca3bf967…` | `1e3d6546be754e63…` |
  | `GAME.OVR` | `fdbe7265ac9b04c6…` | `3d4b3b794676657d…` | `67ba3e9671166f85…` |

## Amiga v1.0 (SPS 0987)

Two disks, read with `xdftool unpack` from copies of the ADFs. Disk 1 holds the program, titles and data set 1; disk 2 data
sets 2 and 3, the shared files again and `Save/`.

- **Program**: `game` 193,208 bytes (AmigaOS hunk executable; CoK's is 479,844), `HDInstall`. No Ghidra project made.
- **`.DAX` files are DOS DAX, little-endian.** Blocks equal to DOS v1.10: WALLDEF 7 of 7, GEO 18 of 19 (33 differs in 5
  bytes), ITEM0 and `ITEMS`, ECL 9 of 25 (the others differ by up to 17 bytes in length: small script changes), MON1CHA
  56 of 64, MON1ITM 11 of 17, MON1SPC 50 of 52, MON1WIZ 12 of 14. In the four monster records looked at (25, 42, 50, 97),
  the bytes that differ are pointers, except experience in 25, 42 and 97.
- **Art**: `.DAA` files (one wall-tile file `8x8d1.daa` for all sets, one `BACK1`, one `CPIC1`, `PIC1–2`, `BIGPIC1–2`, `SPRIT1`,
  `globals`), and ILBM titles. The index has CoK's 9-byte entries, 6-byte ones for PIC and SPRIT (`dkk-amiga-art.md`; `8x8d1.daa`: 0x0119 bytes, id 1, raw
  0x4905). Start from `cok-amiga-art.md`.
- **Sound**: `sound/` has IFF samples, `soundData`, `periodTable` and `.smu` songs (`krynn`, `action`, `horror`, `lordsoth`,
  `sorrow`, `undead`, `victory`); `krynn.smu` is a standard IFF SMUS file. CoK's Amiga player (sound.md section 14) is the lead.
- **Save**: `.gam` 232, `.wiz` 220, `.jnk` 72 per item, `.eff` 10 each, `savgamA.pty` 2,925, `vaultA.dat` 12: the DOS records
  re-laid as in CoK's port. Field maps not read: saves come from the DOS version (not play).
- Also held: a WHDLoad v1.1 archive and disk 2 only of a German v1.2; neither was opened.

## Other platforms

C64 and PC-98 versions exist; see the `SOURCES.txt` files. Not looked at.

## 8. Work list, in order

Size against CoK's same step.

- **G2, ECL profile** (about 1.5 × CoK). Start from PoD's profile: PoD's opcode table with the rows of section 3.2, CoK's
  address ranges with byte cells, the skip table, 1F / 2C / 3C / 31, the four-slot wall loader. Oracles over the 66
  opcodes; the walk through all 25 blocks.
- **G3, records and program tables** (about 1.5 ×). The 216 + 220 split record, `ITEM0` templates, every table to 14 / 18
  levels, turning, spells to 114, effect ids; Core's schema needs spell levels to 8 for Krynn classes (PoD already goes
  further).
- **G4, saves and the CoK import** (about the same). `.PTY` / `.GAM` / `.WIZ` / `.JNK` / `.EFF`, the vault file; section
  5.1's conversion, with fixtures made by the program from CoK's shipped party. This is the campaign link, new against CoK.
- **G5, art, walls and sound** (less, about 0.7 ×). CoK's EGA codec for pictures; PoD's wall sets, BACK and SKYGRND with EGA
  tiles; `MUSIC.DAX` through PoD's player.
- **G6, the routine ledger and the game host** (about 1.2 ×). 719 routines have a CoK pair to start from; 328 larger ones
  need reading: spells and effects first (0068, 00a3), then the combat turn (0089), creation and training (0061, 00e5),
  and the PoD-like screens (0032, 0038, 003b, 003e).
- **G7, screens and tools** (less). Overland, camp, moons, knights and deities carry over from CoK; vault from PoD.
- **G8, Amiga** (about the same as CoK's). `.DAA` reader, SMUS songs, saves. Do it last.

In all, near CoK's own size, **not a cheap sequel**: the rules carry over but the storage, a third of the larger routines and
the high-level spells do not.

## Test-data recipe (note only; `test_data.sh` unchanged)

`GOLDBOX_DKK_DIR`: `mcopy -s` both v1.10 images into one scratch folder, then `7z x DISK1.ARJ` and `7z x SAVE.ARJ` into one
folder (78 files, uppercase names, the shipped party included). Amiga: `xdftool <copy of each ADF> unpack DIR`.

## Open

GEO layout; the two-set form of 21 / 37 (slot order); effect ids whose meaning changed; the turn table; creation class
minimums and alignment bits; which new spells are PoD's or SotSB's routines; `VAULT` items; the choice of BACK or
SKYGRND; what v1.10 fixed; units 009d, 00ef, 00fd; the wiz slot list 2; Amiga `.DAA`
details and save fields.
