# Survey: Curse of the Azure Bonds (DOS v1.3): file formats for an importer

Status: **survey**. File side only: what a Curse importer must read, placed against Pool of Radiance (PoR). The ECL
VM is not covered here (memory map, opcodes, handlers: `cotab-ecl.md`); section 3 gives only the script blocks per
file. Facts are read from the files and the program; each one names its offset or tool. Anything not
checked is marked `[?]` (s151: the items below are read or settled where they stand; the list at the end is the record).

Main target: **v1.3** (WizardWorks AD&D Collectors Edition vol. 1, 1992, one 720K disk). It is the build of
`GOLDBOX_COTAB_DIR` (`cotab-test-data` recipe: `DISK1.ARJ` + `SAVE.ARJ` into one folder). v1.0, v1.1 and v1.2 (four
360K disks each) were compared against it ("7. Versions"). Sources: `reverse-engineering/dos/original-images/SOURCES.txt`
(game `cotab`). Unpacked copies only; the masters were not touched.

Offsets: "OVR 0xNNNN" is a file offset in v1.3 `GAME.OVR`; `tpov_NNNN:off` is the same place in the `cotab13`
Ghidra project (`bin/cotabaddr` converts). "root:NNNN" is an offset in the EXEPACK-expanded `START.EXE` image (62,432
bytes); "DS:NNNN" is the data segment (paragraph 0x0ABE of that image).

## Sources

- The v1.0–v1.3 files. Read with `tools/scripts/dax.py`, `geo.py`, `gbpic.py`, `gbitem.py`, `gbchar_cotab.py` (all
  unchanged except a small `gbchar_cotab.py check` extension, section 5) and `ecl.py --vm sotsb` (Curse's tables are
  SotSB's minus 0x41, with 0x3C taking 1 operand; good enough for the cross-references below, not a VM).
- The decompile dump of the v1.3 program (`retrore batch` over the `cotab13` project; not in the repo) and the
  EXEPACK routine in `gbitem.py` for `START.EXE`. Picture checks rendered to PNG in scratch (not in the repo).
- Our PoR specs (`dax-format.md`, `geo-format.md`, `item-format.md`, `save-format.md`, `character-format.md`) and the
  Curse record spec `cotab-character-format.md`, which this survey does not repeat.
- The PoR importer (`src/GoldBox.Data/Por/*`, `src/GoldBox.Data/Module/Por/PorImporter.cs`) for section 8.

## 1. File inventory

The 720K disk holds `INSTALL.EXE` and two ARJ archives: `DISK1.ARJ` (90 files) and `SAVE.ARJ` (11 files: the shipped
save in slot A). 7-Zip lists and extracts both; the recipe's folder is byte-identical to a fresh extraction (101
files compared). The four-disk releases ship the same data files loose (A: program, B: disks 1–2, C: disks
3–4 plus `SAVE\`, D: disks 5–6) and four batch files for the hard-disk copy; v1.3 drops the batch files, nothing else.

| File(s) | Holds | PoR | Container |
|---|---|---|---|
| `START.EXE` (57,789) | Program root, overlay stubs | 65,231 | MZ, **EXEPACK** (v1.0–v1.2: not packed, 483–484 relocations) |
| `GAME.OVR` (272,137) | Turbo Pascal overlay file, 36 units | 206,105 | header `FBOV` (v1.0–v1.2: `TPOV`) |
| `ECL1–6` | 25 scripts (section 3) | `ECL1–8` | DAX |
| `GEO2–6` | 16 maps; **no `GEO1`** | `GEO1–8` | DAX |
| `WALLDEF2–6`, `8X8D1–6` | Wall sets, 8×8 wall tiles; **no `WALLDEF1`**; `8X8D1` holds only blocks 201–203 | 1–8 each | DAX |
| `PIC1–6`, `SPRIT1–6`, `CPIC1–6` | Encounter pictures, approach sprites, combat icons | 1–8 | DAX |
| `HEAD2–6`, `BODY2–6` | Portrait halves (no disk 1) | `HEAD1–8`, `BODY1–8` | DAX |
| `BIGPIC1`, `BIGPIC2`, `BIGPIC6` | 304×120 pictures (the overland map is BIGPIC1 121) | none | DAX |
| `CHEAD`, `CBODY`, `COMSPR` | Combat heads, bodies, combat sprites | same files, **byte-identical** | DAX |
| `DUNGCOM`, `WILDCOM`, `RANDCOM` | Combat ground tiles | same names, other content | DAX |
| `SKY` | Sky pictures (EGA/Tandy, section 4) | none | DAX |
| `TILES` | Translation-wheel glyphs (copy protection, section 4) | none | DAX |
| `TITLE` | Title screens | same name, other content | DAX |
| `MON1–6CHA/ITM/SPC` | Monsters (422-byte records), their items and effects | `MON1–8…` | DAX |
| `ITEM1–6` | Placed treasure (63-byte item records) | `ITEM1–8` | DAX |
| `ITEMS` | Base item table, 2,050 bytes | same size and layout | raw |
| `SAVGAMA.DAT`, `CHRDATA1–6.SAV`, `CHRDATA1–4.FX` | Shipped party in slot A (section 6) | `.SAV/.ITM/.SPC` | raw |
| `COPYCURS.EXE` | Stand-alone utility that copies character files between PoR, Curse and Hillsfar save folders; the game does not open it | none | MZ |

PoR files with no Curse counterpart: `BACPAC`, `SQRPACI`, `ICON`, `FINAL5`, `POOL.CFG` (Curse: `CURSE.CFG`, written by
the program). The Curse program still holds the names `FINAL` (OVR 0x3D790, beside `PIC`) and `ICON` (OVR 0x41609,
beside `CHEAD`/`CBODY`/`COMSPR`) as string constants; whether any caller passes them is not known (unused constants; settled s151: no play effect; none of the loader
callers in section 1.1 does).

**DAX container: unchanged from PoR.** `dax.py` lists and extracts every block: **86 DAX files, 824 blocks, 0 failures**
(each block decodes to exactly its index size). Block totals by family: ECL 25, GEO 16, WALLDEF 20, 8X8D 25, PIC 56,
SPRIT 46, CPIC 156, HEAD 40, BODY 31, BIGPIC 4, CHEAD 56, CBODY 128, COMSPR 26, MON CHA 81 / ITM 44 / SPC 39, ITEM 19,
TITLE 4, SKY 3, TILES 2, DUNGCOM / WILDCOM / RANDCOM 1 each.

**Does the recipe hold every file the game needs?** Yes, as far as the program's loaders and the scripts can reach:
- **Disk 1 has no 3D map by design.** Its scripts are 80 and 81 (the overland; they `NEWECL` to every region's
  entry script and back) and 82 (the unattended start, 1.1). All three run `LOADFILES 127, 127, 127` (no map; the
  overland branch of LOADFILES then loads BIGPIC 121, section 2) and no `LOADPIECES`. No script on any disk names a
  map or wall set on disk 1, and `8X8D1` holds no WALLDEF tile blocks (only 201–203, section 2).
  v1.0–v1.2 have no `GEO1`/`WALLDEF1` either.
- **LoadGame never asks for a map on disk 1.** It sets the disk from the saved $7F12, then: when $4BE6 = 0 (not 3D) it
  loads only BIGPIC 121; when 3D (and the interface byte DS:4FD3 ≠ 0) it reloads the map $4BC5 only when slot 1's
  saved WALLDEF id (DS:722E) is above 0, and each slot's wall set only when that slot's id is above 0
  (`tpov_00a1:37b5`, OVR 0x1EEE6, the block after the party icons; read from the decompile). The shipped save has
  slot 1 = id 0 and $4BF2 = 0, so it loads no map and starts script 1 (1.1).
- **BIGPIC 121 only on disk 1.** No script on disks 2–6 writes $4BE6 (scan of the 22 listings); only the overland
  scripts do (0 on the overland, 1 before each `NEWECL` into a region). So a save made on disks 2–6 has $4BE6 = 1, and
  LoadGame's BIGPIC 121 (present only in `BIGPIC1`) is asked for only with disk 1 current.
- **The second ids of the double wall sets** (LOADPIECES 14, 15 in scripts 51 and 53; 17, 18 in 64 and 69; there is
  no WALLDEF 15 or 18) are never loaded: each of the four scripts sets $4BE7 and $4BE8 non-zero in the instructions
  just before, so the handler loads only slots 1 and 3 (section 2).
- **Every immediate id the 3D disks' scripts name exists on the script's own disk**: PICTURE, SETUPMON sprite and
  picture (picture ids looked up in `PIC<d>` or `HEAD<d>`), LOADMON monster (`MON<d>CHA`) and icon (`CPIC<d>`), and
  TREASURE blocks below 0x80 (`ITEM<d>`). Scratch scan over the `ecl.py dis` listings of all 22 disk 2–6 scripts:
  0 missing. Computed operands were not followed (a variable operand names whatever the script stored; settled s151: the Client loads by name on demand, so no import list needs it).
- **Disk 1 exception (settled s151)**: the overland scripts' SETUPMON operands name sprites 18 and 53 and pictures 4, 35 and 53,
  which `SPRIT1`/`PIC1`/`HEAD1` lack. The approach routine (`tpov_004c:0580`, OVR 0x8658) loads the sprite only while
  $4BE6 ≠ 0, so outdoors the sprite is never read; whether the picture is (a missing `PIC` block is a load failure in
  `tpov_0110:0103`, OVR 0x3D7A9) was not settled. Each case is SETUPMON directly before a COMBAT.
- **Also open**: the program's own fixed-id picture loads (HEAD/BODY 65, BIGPIC 122; section 4) exist only on some
  disks; which disk is current when they run needs no answer (s151): the loaders take the file of the current disk, and a block the file lacks takes the error path below.

### 1.1 The disk digit

The current disk is the byte **DS:5C08** (PoR: DS:5376, SotSB: DS:7420). Every disk-file loader appends
`Str(DS:5C08)`:

| File | Loader | Name built | Missing block |
|---|---|---|---|
| `ECL<d>` | `tpov_004c:036c` (OVR 0x8444) | `ECL` + d + `.dax` (constants OVR 0x843B) | retried in a loop while the block is under 2 bytes, as SotSB |
| `GEO<d>` | `tpov_0116:130d` (OVR 0x3F2CF) | `GEO` + d (OVR 0x3F2A5) | error and halt; **size must be 0x402** |
| `WALLDEF<d>` | `tpov_0116:1025` (OVR 0x3EFE7) | `WALLDEF` + d (OVR 0x3EF9A) | error and halt; size a multiple of 0x30C (section 2) |
| `8X8D<d>` | `tpov_019c:0045` (OVR 0x42456) | `8x8d` + d (OVR 0x42437) | error and halt |
| `MON<d>CHA`, `SPC`, `ITM` | `tpov_00a1:329c` (OVR 0x1E9CD) | `MON` + d + `CHA` / `SPC` / `ITM` (OVR 0x1E9A1–0x1E9CC) | CHA: error and halt; SPC/ITM: optional |
| `ITEM<d>` | TREASURE handler `tpov_003c:1b9d` (OVR 0x24A6) | `ITEM` + d (OVR 0x247D), when operand 8 < 0x80 | error and halt |
| `PIC<d>`, `SPRIT<d>` | `tpov_0110:0103` (OVR 0x3D7A9), name passed in (`tpov_004c:0580`) | name + d | read s151: a block of size 0 (not found) prints the loader's message (root:561a) and loads nothing; the shipped files hold every id the scripts name |
| `HEAD<d>`, `BODY<d>` | `tpov_0110:05d8` (OVR 0x3DC7E) | `HEAD`/`BODY` + d (OVR 0x3DC65) | same loader pattern, not read line by line; settled s151 (s126 b): shipped data carries every id asked (scan: 0 missing) |
| `BIGPIC<d>` | `tpov_0110:080c` (OVR 0x3DEB2) | `bigpic` + d (OVR 0x3DEAB) | same loader pattern, not read line by line; settled s151 (s126 b): shipped data carries every id asked (scan: 0 missing) |
| `CPIC<d>` | `tpov_012a:01d0` (OVR 0x4160D) | the name + d, unless it is `CHEAD`/`CBODY`/`COMSPR` (no digit) | same loader pattern, not read line by line; settled s151 (s126 b): shipped data carries every id asked (scan: 0 missing) |

- **The monster files take the digit.** Unlike SotSB (always `MON1`), Curse reads `MON<d>CHA`. The ids repeat across
  disks with **different** records (1, 16, 17, 32, 53, 60, 67, 89 differ between their disks; section 5), so the disk is
  part of a monster's key, as in PoR.
- **Fixed names** (no digit): the font `8X8d1` block 201 at start-up (root:4e5c, constant root:4E51); `COMSPR` blocks
  0–11, +0x80 and 25, `sky` 250–252 and `ITEMS` in the start-up routine `tpov_0060:0054` (OVR 0xF5BC, constants
  OVR 0xF5AA–0xF5BB); `CHEAD`, `CBODY` (combat icons); `DungCom`, `WildCom`, `RandCom` (fight start, section 2);
  `tiles` (copy protection, section 4); `title`; save files (section 6).
- **Who sets the digit.** A VM write to **$7F12** calls root:66dc, which keeps the old digit in DS:5C09 and stores the
  value **as is** (`tpov_004c:0b4f` case 0x312, OVR 0x8C27); a read of $7F12 returns DS:5C08 (`tpov_004c:07e4`, OVR
  0x88BC). The scripts write the disk number itself before `NEWECL` (e.g. `SAVE #5, [$7F12]` then `NEWECL #49` in
  ECL1 block 80). **SotSB differs**: its writer stores (v + 1) div 2. LoadGame copies the saved $7F12 into DS:5C08,
  SaveGame the other way (`tpov_00a1:37b5` / `:3f5e`). Start-up sets 1 (`tpov_0060:0054`); the main loop then sets
  **2** for a game, or **1** with game speed DS:4FC2 = 9 when DS:4FD5 is set (root:002f). DS:4FD5 is set when the
  title's timed key wait returns 0x44, which is also the default it returns when the wait (DS:72B0 = 3000) runs out:
  the unattended run (the attract-mode demo; settled s151: the Client has no demo, so the title's timed default is not modelled).
- **Start script.** The area loop (`tpov_003c:3758`, OVR 0x4061) runs the script in $4BF2; when $4BF2 = 0 it starts
  **script 1** (disk 2) for a game, or **script 82** (0x52, disk 1) for the unattended run. When a save was just loaded
  (DS:4FDB) and $4BF2 ≠ 0, the script bytes come from the save and no block is loaded. SotSB's equivalent picks 3 or 17.
- **Ids by disk.** Scripts and maps use groups of 16: disk 2 → 1–15, 3 → 16–31, 4 → 32–47, 5 → 48–63, 6 → 64–79,
  disk 1 → 80–95. Script and map ids are unique over the disks; every other kind repeats ids (section 4, 5).
- **Floppy prompts.** DS:25B0 is a 30-byte-per-disk table read by the file opener (root:6390): entry d is a string[29]
  prompt naming the master disk that holds disk d (B for 1–2, C for 3–4, D for 5–6). Hard-disk installs never see it.

## 2. Maps

- **GEO: PoR's layout.** All 16 blocks are 1,026 bytes, prefix **u16 0x0400**, then the four 256-byte planes. `geo.py
  list` reads them unchanged (wall sides 415–602 per map, locked/barred sides 0–116, one-way edges 0–39). The loader
  refuses any other size (`tpov_0116:130d`: the block must be 0x402 bytes) and stores the id in $4BC5. Wall types use
  slots 1–3 as in PoR: the highest slot each map uses is always one its script loads (scratch check over `geo.py dump
  --json`).
- **Script ↔ map.** Same id in most areas. Exceptions: script 2 loads map 1; script 34 loads map 33; script 49 loads
  map 50; scripts 18, 33, 35 and 48 load no map (they keep the previous one; 33 only re-loads wall sets); disk 1's 80,
  81, 82 load none (`geo.py refs` / `ecl.py list --vm sotsb`). There is no map 2, 18, 34, 35, 48, 49.
- **LOADFILES / LOADPIECES** share one handler, `tpov_003c:0c41` (OVR 0x154A), as in PoR and SotSB.
  LOADFILES: o1 not 255/127 and $4BE6 ≠ 0 → map o1 from `GEO<d>`; **o3 ≠ 255, $4BE6 = 0 and DS:72A4 ≠ 0x50 → BIGPIC
  121** (the overland map, `tpov_0110:080c(0x79)`; DS:72A4 is the id of the last picture `tpov_0110:0103` loaded).
  This replaces PoR's outdoor branch (BACPAC). LOADPIECES: o1 = 127 → WALLDEF block 0 into slot 1 (no Curse WALLDEF
  file has a block 0, and no script passes 127 there); with $4BE7 and $4BE8 both ≠ 0 only slots 1 and 3 are loaded
  (o1, o3, each unless 255); otherwise each slot k gets o_k, 255 empties it (no 127 rule for slots 2, 3).
- **Wall sets: PoR's.** A WALLDEF block is k × 780 bytes (five walls × 156 tile numbers); the loader copies set j of
  the block into slot `slot + j − 1`, refuses a block that would pass slot 3, rebases the tile numbers per slot
  (DS:2682 table) and loads the tiles from `8X8D<d>` block **id** for a one-set block, **id·10 + j** for a multi-set
  one (`tpov_0116:1025`). Curse has two 1,560-byte blocks: WALLDEF5 14 (tiles 141, 142) and WALLDEF6 17 (171, 172);
  their scripts pass the second set's id as o2 (`LOADPIECES 14, 15, …` after setting $4BE7/$4BE8, so only slots 1 and
  3 load). PoR has the same scheme (WALLDEF4 21 and WALLDEF5 24 are 1,560 bytes, WALLDEF3 0 is 2,340). Every WALLDEF
  block has its tile blocks (id, or id·10 + j) in `8X8D` of the same disk (scratch check).
- **8X8D** blocks are 2,257 bytes (70 tiles of 8×8) except `8X8D1`: 201 (the 1-bit font, 1,416 bytes, as PoR's
  8X8D1 201), 202 (40 tiles; PoR's 202 has 31: the area map's set plus interface arrows and frame pieces, loaded
  into symbol block 4 at start-up, `tpov_0060:0054` → `tpov_019c:0045(4, 0xCA)`) and 203 (45 common tiles, as PoR's
  203, into symbol block 0: `tpov_019c:0045(0, 0xCB)`). Roles as PoR's (`view3d.md`); both are read with the
  current disk, which is 1 at that point. So `8X8D1` has no WALLDEF tile blocks, only these three.
- **Combat ground** (fight start `tpov_005d:1030`, OVR 0xE751): $4BE6 = 0 → `WildCom` block 1, else `DungCom` block 1,
  then `RandCom` block 1, each through `tpov_012a:002c(count, first, block, name)` (OVR 0x41469), which copies
  **count** items of the block to tile **first**: WildCom (0x21, 0), DungCom (0x19, 0), RandCom (6, 0x22). PoR's
  scheme (`combat-menu.md`) with the 3D test on $4BE6 instead of PoR's DS:49FA, but with **fixed counts**: WILDCOM
  holds 34 items and only 33 are copied, so tile 0x21 is never set from WILDCOM (PoR's reading fills 0–0x21 from its
  34 items). Curse has no `SQRPACI`/`BACPAC`, so in a dungeon fight tiles 0x19–0x21 hold whatever an earlier load left
  there (the program's own leftovers; settled s151, rule (b): not copied, the Client draws the dungeon ground from its own tiles). DUNGCOM has 25 items, RANDCOM 6, all 24×24, as PoR's (content differs).
- **Overland.** Curse has no PoR-style overland tile map in the files: the overland is scripts 80/81 with
  $4BE6 = 0 and the BIGPIC 121 picture (a region map drawn as one 304×120 picture). Travel is by menus between
  named locations in those scripts, with no positions or terrain (`cotab-program-tables.md` §6).
- **No-wrap edge rule** (PoR: scripts 0 and 10; SotSB: 0 and 80): Curse keeps PoR's 0 and 10, which no Curse block
  uses, so every Curse map wraps (`cotab-ecl.md` §7, which keeps the step logic open).

## 3. ECL, file side

| File | Blocks (id: raw bytes) |
|---|---|
| ECL1 | 80: 7,516 · 81: 7,594 · 82: 924 |
| ECL2 | 1: 7,624 · 2: 3,550 · 3: 7,235 · 4: 5,972 |
| ECL3 | 16: 7,665 · 17: 6,432 · 18: 7,360 · 21: 3,332 |
| ECL4 | 32: 7,419 · 33: 5,456 · 34: 5,396 · 35: 2,899 · 37: 5,600 |
| ECL5 | 48: 585 · 49: 3,778 · 50: 6,106 · 51: 7,392 · 53: 6,800 |
| ECL6 | 64: 7,148 · 66: 6,300 · 67: 5,363 · 69: 2,934 |

- 25 blocks, 138,380 bytes. Every block starts with u16 **0x1388** and five `01 01 lo hi` vectors; vector 4 is $8014
  in all 25; the rest of the block is loaded at **$8000** (the loader clears 0x1E00 bytes, then copies from block
  offset 2: `tpov_004c:036c`). The largest block (7,665 bytes) fits the 7,680-byte area.
- `ecl.py check --vm sotsb` decodes all 25 with 0 errors, 0 overlaps, 0 IF-skip hazards; 96.9 % on hard paths. Its one
  complaint is PROTECT (0x3C) at $9B6F in block 80, which the SotSB table stubs; Curse's PROTECT takes 1 operand.
  Opcode 0x41 is never used. Curse's own profile `ecl-cotab-1.3` decodes the same blocks with no complaint (97.0 %;
  `cotab-ecl.md` §8).

## 4. Art

**Every picture block decodes with `gbpic.py` unchanged**: 579 of 580 blocks in the 46 art DAX files (all but the
1-bit font, 8X8D1 201, skipped as in PoR). DOS EGA formats only; no new rule. Shapes (per-block report in scratch; one
of each kind rendered to PNG and looked at):

| Kind | Shape | Same as PoR |
|---|---|---|
| PIC | animation wrapper, 88×88, 1–8 frames | yes |
| SPRIT | animation wrapper, 3 distance frames, 24–88 wide × 73–80 | yes |
| HEAD / BODY | 88×40 / 88×48, one item | yes |
| BIGPIC | 304×120, one item | PoR has no BIGPIC; same block header |
| CPIC | 24×24, 48×24, 24×48, 48×48 | yes |
| CHEAD / CBODY / COMSPR | 24×10 + 24×8 / 24×24 / 24×24 | byte-identical files |
| DUNGCOM / WILDCOM / RANDCOM | one block of 25 / 34 / 6 tiles 24×24 | yes |
| 8X8D | 70 tiles 8×8 (8X8D1: 40 and 45, plus the font) | yes |
| TITLE | blocks 1, 2: 320×200; 3: 240×112; 4: 320×112 (the last two are partial overlays, x = y = 0 in their headers; partial overlays drawn over the full title; their placement is the header's x = y = 0, settled s151) | PoR's two are 320×200 |
| SKY | 250: 88×16 (sky band), 251: 24×24 (sun), 252: 88×48 (ground) | new file |
| TILES | block 1: 26 items, block 2: 22 items, 24×24 | new file |

- **SKY** is loaded at start-up only when the video byte DS:5000 ≠ 0 (`tpov_0060:0054`): DS:5000 is 1 for EGA, 2 for
  Tandy, 0 otherwise (CGA), from the video letter DS:4CD6 (root:1c7c). The 3D view's sky draw (`tpov_0116:0184`, OVR
  0x3E146) fills colour bands from DS:7224–7227 when DS:5000 = 0 (PoR's way) and draws the SKY pictures otherwise
  (read s151, `tpov_0116:0184`: with DS:5000 = 0 four bands of colours DS:7224/25/26/27 of 0x2B/1/2/0x2A rows; else bands of 0x2C, 2 and 0x2A rows plus the SKY pictures: sun/moon and ground pieces chosen by the time of day (DS:4FB2 + 0x192) and facing). New for the renderer: a bitmap sky.
- **TILES** is the translation wheel's glyph art: the protection routine `tpov_003f:0118` (OVR 0x47ED, run at start
  unless the unattended run) loads `tiles` block 1 (26 glyphs at tile 0) and block 2 (22 at tile 0x1A) through
  `tpov_012a:002c` (OVR 0x41469), draws a random pair, asks for the code, and after three failures sets game speed 9
  and halts. An importer can skip it (the remaster has no protection) or keep it as art only.
- **Combat icons from CHEAD/CBODY** (`tpov_012a:01d0`): a name ending in `T` (large) adds 0x40 to the block id; each
  icon loads blocks id and id + 0x80 (two poses). The size letter comes from DS:0517 + record 0x144 (1 → `S`, 2 →
  `T`). The rule is Curse's own as read; a comparison with PoR's scheme changes nothing (settled s151).
- **Ids repeat across disks with different art**: SPRIT 2 (disks 1, 2), SPRIT 9 (1, 2, 4), CPIC 8 and 136 (1, 2),
  HEAD/BODY 49 (4, 5). In PoR only CPIC 24/152 differ. So art is keyed by file name (disk included), never by id alone.
  Ids present on every disk: PIC 1 and 29 (identical on all six; loaded with fixed ids from whichever disk is
  current by `tpov_00ed:2a29`, OVR 0x3A0CE, role: the fixed-id art loaded at start; settled s151).
- **Fixed-id pictures**: HEAD/BODY 65 and BIGPIC 122 (`tpov_00ac:111c`, OVR 0x26A5B) exist only on disks 2 and 6 /
  disk 6; BIGPIC 120 (disk 2) and 123 (disk 1) are script pictures. When each fixed-id caller runs (which disk is
  current) needs no answer: the loader uses the current disk's file (settled s151).

## 5. Records

| Record | PoR | Curse | Where checked |
|---|---|---|---|
| Character / monster | 285 | **422** (0x1A6) | all 81 `MON<d>CHA` blocks and the six `CHRDATA*.SAV`: 422 (`gbchar_cotab.py check`) |
| Item (DAX, `.SWG`) | 63 | **63**, same layout | 253 `ITEM<d>` + 137 `MON<d>ITM` records, no bytes left |
| Effect (DAX, `.FX`) | 9 | **9**, same layout | 119 `MON<d>SPC` + 6 `.FX` records |
| Base item table `ITEMS` | 2,050 = u16 + 128 × 16 | **same size and layout**; read at start-up from offset 2, 0x810 bytes to DS:5D10 (`tpov_0060:0054`) | header word 0x7600 in both |

- **The 422-byte record and its PoR field map: `cotab-character-format.md`** (layout verified, import and load
  replayed against DOSBox-X). Monsters use the same record: `tpov_00a1:329c` reads 0x1A6 bytes and clears the
  pointers at 0xF2, 0x14D, 0x189, 0x18D, then reads `MON<d>SPC` (9-byte records) and `MON<d>ITM` (63-byte records) of
  the same id. A monster's item and effect block always has a CHA block of the same id (check: no orphans).
- **ITEMS byte 13 (class mask) changed meaning.** The usability test ANDs it with record 0x12B (`tpov_00fe:03c6`,
  OVR 0x3B026; also `tpov_00fe:0eed`, `tpov_00af:1ed6`, `tpov_005a:1673`), and 0x12B is the sum of DS:3EA2[class]
  over the classes held. Curse's DS:3EA2 for cleric, druid, fighter, paladin, ranger, magic-user, thief, monk is 02,
  10, 08, 40, **40**, 01, 04, 20: the ranger shares the paladin's bit and **no class has 0x80** (PoR: ranger = 0x80,
  `item-format.md`). 96 of the 128 types differ from PoR's `ITEMS`; byte 13 differs in 95 of them, by
  bit 0x80 alone in 79, and for 76 types that bit is the whole difference. The bit is never matched in Curse.
  - **Who writes and reads it.** DS:3EA2 is read at two places only, both summing it into 0x12B (a sum, not an OR):
    `tpov_00fe:03c6` (OVR 0x3B16A: classes with a level, or an old level below the current top level) and
    `tpov_00a7:1089` (OVR 0x21070: classes with a level). Byte 13 (DS:5D1D) has exactly five readers, all `and` with 0x12B: OVR 0xD1D9, 0xD28F
    (`tpov_005a:1673`, the weapon auto-ready), 0x29079 (`tpov_00af:1ed6`), 0x3B1BC (`tpov_00fe:03c6`, unready what
    the classes cannot use) and 0x3BED1 (`tpov_00fe:0eed`). A byte search finds no other DS:3EA2 or DS:5D1D access.
  - So a ranger passes the test wherever a paladin does and through no other bit. Whether that sharing is meant is
    the open question below; the import labels what the program does.
  - The class names sit at DS:0CB8 (string[26], 27 bytes per class; PoR's DS:0D38). The importer writes the bits
    with these names as `classBits` in `records/itemTypes.json` (`CotabItemClassBits`, `module-format.md` §11).
  - `gbitem.py basetable` labels `usable_by` with PoR's bits (ranger = 0x80), so its `usable_by` is wrong for Curse;
    its other fields hold.
- **The other differences are entry values, not a new layout.** The 20 types that differ in more than bit 0x80:
  - Masks only: 44, 66, 73, 83, 84, 87, 89 (other bits of byte 13 too).
  - 8 (Dagger): range 1 → 0. 9 (Darts): flags 0x10 → 0x1A (adds AI ranged 0x08 and dex bonus 0x02).
  - 60–62 (scrolls): hands 2 → 0.
  - 94–96 hold other items (PoR: missile weapons, range 16–22; Curse: Drow Mace, Elfin Chain Mail and Drow Chain
    Mail by the shipped records' names), and 97–101, all 0 in PoR, are new types (Drow Long Sword, Spines, Ring,
    Dart, Staff Sling).
  - The program reads the entries the PoR way: the auto-ready routine `tpov_005a:1673` reads byte 0 as the slot
    (0 weapon, 1 shield), byte 1 as hands, byte 12 as range, byte 13 as the mask and byte 14's bits 0x01 arrows,
    0x08 AI ranged, 0x10 thrown, 0x80 bolts, as `item-format.md`. The other bytes' readers in Curse were not each
    re-read; a displacement search (DS:5D10 + k) finds hits for every byte but 4 and 8 (PoR reads 4 through
    whole-entry copies). Byte 15 is 0 in both tables; its few hits (mostly START) were not confirmed as reads (byte 15 is 0 in both tables, so unobservable; settled s151, rule (b)).
- **Item names** come from the program as in PoR: `gbitem.py items`, `words`, `random` and `basetable` work on the
  Curse files with `--exe` on the Curse folder unchanged (its byte patterns find Curse's tables); all 12 `ITEM<d>` /
  `MON<d>ITM` files list with no error. Item types 0–127 index `ITEMS`; every one of the 390 shipped item records has
  a type below 128.
- **Monster ids collide across disks with different content**: CHA 1, 16, 17, 32, 53, 60, 67, 89; ITM 1, 16, 17,
  32, 89; SPC 53, 60, 67 (scratch comparison). PoR has one such id (41).
- `ITEM<d>` and `MON<d>ITM` share ids on some disks (as PoR, `module-format.md` §16: separate kinds).

**Tool:** `gbchar_cotab.py check` also checks the `ITEMS` size (2 + 128 × 16) and that every item
record in `ITEM<d>` and `MON<d>ITM` has a type below 128. On v1.3: 6 characters, 6 effects, 1 save, 253 treasure
items, 81 monsters, 137 monster items, 119 monster effects, 128 item types, 390 type bytes checked, **0 problems**.

## 6. Saves

- **`SAVGAMx.DAT`, 13,149 bytes** (x = A..J): PoR's scheme with the four VM areas moved ($4B00, $7C00, $7A00, and the
  **7,680-byte script area $8000 saved**), position at 12,801, the two game-mode bytes (DS:4FD4, DS:4FD3), then **12 new bytes of
  wall-set slots** (three × WALLDEF id word, slot word; −1 = empty) at 12,808, the party count at 12,820 and eight
  41-byte member stems at 12,821. Full table: `cotab-character-format.md` "Save game"; writer/reader
  `tpov_00a1:3f5e` / `:37b5` (OVR 0x1F68F / 0x1EEE6). PoR is 13,137 (the 12 slot bytes are the whole difference).
  SotSB (5,469) drops the script bytes; Champions of Krynn (1990, the same 5,469) already did (`survey-cok.md` section 6).
- The shipped slot A: disk 2, party 6 at (7, 13) facing N, **$4BF2 = 0 and an empty script area**, slot 1 = WALLDEF
  id 0, $4BE6 = 1, game speed $4BFC = 4. So it is a fresh-start save: loading it starts script 1 (section 1.1).
- **Member files**: `CHRDATxn.SAV` (422), `.SWG` (63-byte items, absent when empty) and `.FX` (9-byte effects); PoR's
  are `.SAV` (285), `.ITM`, `.SPC`. Roster files are `NAME.GUY` (+ `.SWG`, `.FX`); there is no `CHARLIST`-style roster
  list (`cotab-character-format.md` "Files").
- `CURSE.CFG` (video letter, sound letter, save path, intro letter) is written by the program at install/first run; the
  save path is its third line. Not shipped.

## 7. Versions

sha256 of every unpacked file, v1.0 (1989-06), v1.1 (1989-07), v1.2 (1989-07), v1.3 (1992). The 720K v1.1 image holds
the same files as the 360K v1.1 (only its batch files differ). Not compared: the `v1.2_3.5in-720K_modified` image and
the v1.1 `alt-*` copies.

| File | v1.0 | v1.1 | v1.2 | v1.3 |
|---|---|---|---|---|
| `START.EXE` | 69,968 | 70,000 | 70,308 | 57,789 (EXEPACK) |
| `GAME.OVR` | 272,218 `TPOV` | 272,128 `TPOV` | 271,731 `TPOV` | 272,137 `FBOV` |
| `ECL1.DAX` | block 81 differs | = v1.3 | = v1.3 | |
| `ECL3.DAX` | block 18 differs | block 18 differs | = v1.3 | |
| `ECL4.DAX` | block 32 differs | = v1.3 | = v1.3 | |
| `ECL5.DAX` | blocks 49, 50 differ | blocks 49, 50 differ | = v1.3 | |
| `GEO4.DAX` | map 32 differs | map 32 differs | = v1.3 | |

Every other data file (93 of them, art, monsters, items, saves) is byte-identical in all four. So the data an importer
reads differs only in five script blocks and one map; the program changed in every release. **v1.3 is the target**.
v1.2's VM parts were compared and match, with the code at other offsets and the script init's data 10 bytes lower
(`cotab-ecl.md` "v1.2"); whether v1.2's other tables, and those of v1.0 and v1.1, sit at v1.3's places is not needed: v1.3 is the target (settled s151).

## 8. Importer implications

What the PoR importer (`PorImporter.cs`, `PorGameDirectory.cs`, `PorGeo.cs`, `PorSaveGame.cs`, `PorProgramData.cs`
and friends) assumes that Curse breaks, file by file:

1. **Game detection.** The PoR import required `ECL1..8.DAX` and nothing else, so a Curse folder passed as PoR.
   Settled: `GameDetector` names the game by the configuration file START.EXE names (`CURSE.CFG`) and files only one
   game has (`docs/module-format.md`); each importer refuses another game's folder.
2. **Disk loops** run 1..8 (`EclFiles`, `DiskOf`, the MON/ITEM loops): harmless for 1..6. Script and map ids stay
   unique over the disks, so `scriptDisk` / `mapDisk` (bank 0) work unchanged.
3. **Scripts.** `SplitScript` drops the same 2-byte prefix (0x1388): unchanged. The VM profile must be Curse's
   (base $8000, regions moved; not `ecl-por-1.3`), and the area builder's **disk cell** is **$7F12** (PoR $6E12),
   written as the plain disk number (not SotSB's (v + 1) div 2). Built: `ecl-cotab-1.3` (`cotab-ecl.md`).
   `NoWrapScripts {0, 10}` is PoR's and Curse's (no Curse block has either id, section 2). **Built**:
   `CotabImporter.NoWrapScripts`, read in the map accessors `tpov_0116:0573/06a2/07a5` (`cotab-ecl.md` §7).
4. **Areas.** PoR's `Area` finds maps through LOADFILES on the script's disk; Curse adds scripts with no map (18, 33,
   35, 48: they keep the caller's map) and the three disk-1 overland scripts (no map; BIGPIC 121 as the backdrop).
5. **Maps.** `PorGeo` (1,026 bytes, 0x0400) reads all 16 unchanged. `MapLayers` and `MapFromGeo` unchanged.
6. **Wall sets / 8X8D.** Unchanged (multi-set blocks exist in PoR too); banked by disk.
7. **Monsters.** `PorRecordFields.Creature` is 285 bytes, so every Curse monster would be imported **raw only** (the
   importer notes it). A Curse record field set (422 bytes, from `cotab-character-format.md` / `gbchar_cotab.py`) is
   needed; built as `CreatureLayout.Cotab` / `PorRecordFields.CotabCreature` (`cotab-character-format.md`). Banking
   by disk is already right and matters more than in PoR (eight colliding ids).
8. **Items, effects, treasure.** Record sizes and layouts unchanged (`PorRecordFields.Item` / `Effect` fit). Item
   names come from the program; spell ids in item props go up to 100.
9. **ITEMS.** Same codec, but the **class-mask labels** (byte 13) must be Curse's: bit 0x40 = paladin and ranger,
   bit 0x80 unused. **Built**: `records/itemTypes.json` with `classBits` read from DS:3EA2 and DS:0CB8 (section 5).
10. **Program data (`PorProgramData`, `PorTextCatalog`, `PorRulesTables`, `PorOverland`, `PorSoundDriver`).** These
    locate tables by code patterns or by PoR v1.3 offsets. **Built (part):** `cotab-program-tables.md`: the text
    catalogue (405 keys paired with PoR's, 429 with the start menu's own), spell names and table (100 ids), experience, THAC0, saves, thief tables, turn undead, AI
    steps, random items, item words and the camp menu line, found through their readers (`CotabProgram`), written as
    `text/en.json` and six `rules/*.json` under `cotab-1.3`. Still open (their own specs hold them): the spell-slot tables (located, not
    decoded), temple list, effect name lists, NPC portraits, combat map tables. The overland has no tile map (menu
    travel in scripts 80/81, `cotab-program-tables.md` §6).
    **Sound done:** `PorSoundDriver` finds Curse's driver unchanged (PoR's data moved down 0xBD, every tune the
    same); Curse's sound unit differs (timer resident, no auto-stop): `sound.md` §6, `audio/dos/pcsound.json`.
11. **Art.** `PorArtCodec` decodes every Curse picture; keying by file name + id is required (ids repeat with
    different art across disks). New files to carry: `BIGPIC*` (backdrops), `SKY` (bitmap sky, EGA/Tandy),
    `TILES` (protection glyphs; optional). Absent PoR files the code expects: `BACPAC`, `SQRPACI`, `ICON`, `FINAL5`
    (the overland and its combat ground, the icon editor, the end sequence must not require them). `WALLDEF` stays
    data, `8X8D1` 201 stays the font.
12. **Saves.** `PorSaveGame` (13,137, PoR offsets) rejects Curse's 13,149-byte file: a Curse layout with the moved
    areas, the 12 wall-set bytes and the party block at 12,820 is needed; members are 422-byte `.SAV` + `.SWG` +
    `.FX`. The character side already exists (`GoldBox.Characters/CotabCharacterFiles.cs`, `CotabCharacterCodec.cs`).
    An engine save keeps the script bytes (as PoR). The shipped save has an empty script area and $4BF2 = 0
    (fresh start), which the save import must accept. **Built:** `CotabSaveGame` / `CotabEngineSave`, the shipped
    save as `saves/a.json` (`module-format.md` §15 "Curse", `cotab-character-format.md` "Save game").
13. **Start-up.** A new game starts script 1 on disk 2 (PoR: its own start); the unattended run (script 82, disk 1) can
    be ignored.

**Build order for a Curse importer:**
1. Detection and the directory class (disks 1–6, the extra files), reusing `PorGameDirectory`'s DAX access.
   **Done:** `GameDetector`, `CotabGameDirectory` over `DaxGameDirectory`.
2. Scripts, maps and areas (unchanged codecs; Curse VM profile name, disk cell $7F12, the map-less scripts).
   **Done:** `goldbox-import cotab` (`docs/module-format.md` §16.1); the records' lists and the DOS art too.
3. Records: the 422-byte creature field set for monsters; items, effects, treasure and `ITEMS` with Curse's class
   bits. `gbchar_cotab.py check` is the oracle. **Done** (`ITEMS` with `classBits`).
4. Art: the same DOS codec over every DAX (file name + id keys), plus BIGPIC, SKY, TILES.
5. Saves: the 13,149-byte `SAVGAMx.DAT` into an engine save, with the existing Curse character codec for the members.
   **Done:** `CotabEngineSave` (byte-exact round trip of the shipped save and three DOSBox-X saves); loading one into a
   game waits for a Curse game host.
6. Program data last: the rule, text, spell (ids 1–100), overland and sound tables from Curse's `START.EXE`/`GAME.OVR`.
   **Part built:** texts, spells, experience, level stats, turn undead, AI steps, random items
   (`cotab-program-tables.md`); sound done (`sound.md` §6).

## Former open items (s151: each settled in the section it names; the list stays as the record)

- Disk 1: whether the overland SETUPMON pictures 4, 35, 53 (absent from `PIC1`/`HEAD1`) are ever loaded.
- Which loaders halt on a missing block (PIC/SPRIT, HEAD/BODY, BIGPIC, CPIC not read); computed script operands not
  followed in the id scan.
- DS:4FD5 / script 82 as attract mode (inferred from the title's timed default); the disk current when the fixed-id
  pictures (HEAD/BODY 65, BIGPIC 122) load.
- The FINAL and ICON name constants (any caller?); TITLE 3/4 placement; the non-CGA sky draw; the CHEAD/CBODY
  size-letter rule against PoR's.
- Combat ground tiles 0x19–0x21 in a dungeon fight (no SQRPACI/BACPAC).
- Overland travel: menu travel in scripts 80/81 (`cotab-program-tables.md` §6); the pairing of its location tables is
  not confirmed by a run.
- **Ranger usability bit**: DS:3EA2 gives the ranger 0x40, the paladin's bit, while PoR's ranger bit 0x80 was added
  to 79 Curse item types and matches no class. As read, a Curse ranger passes the test exactly where a paladin
  does (mask bit 0x40), never through bit 0x80. Intended or an original bug is not settled (no shipped character is a
  ranger, so `verify-load` never covered it); for the rules work.
  **Settled s145:** of the 128 item types, 91 carry 0x80 and 93 carry 0x40; only types 0 (mask 0x48) and 127 (0x7F)
  have 0x40 without 0x80, both usable by every fighter-type class. Mapping the ranger to 0x40 lets it use exactly
  the types a paladin can, so it plays as intended and the port keeps it (no original bug).
- Combat ground: WILDCOM's 34th item never copied (count 0x21); what tile 0x21 shows outdoors.
- Whether the v1.0–v1.2 programs keep v1.3's table offsets outside the VM (v1.2's VM code sits elsewhere, section 7).
