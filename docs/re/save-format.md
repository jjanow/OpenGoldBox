# Save games (Pool of Radiance, DOS)

Status: **layout verified** on the two save games shipped with PoR DOS v1.3 (`SAVGAMA.DAT` + `CHRDATA1-6.*`,
`SAVGAMJ.DAT` + `CHRDATJ1-6.*`) and the v1.1 set (`SAVE\SAVGAMA.DAT` + `SAVE\CHRDATA1-6.*` from `SAVE.ARC` of the v1.1
360K disks, byte-identical to v1.3's A set). The meaning of individual game-state variables is only partly known;
unknowns are `[?]`.

Tool: `tools/scripts/gbchar.py savegame SAVGAMx.DAT [--json] [--raw]`, `gbchar.py char CHRDATxn.SAV`.
Character record: `docs/re/character-format.md`. Item and effect records: `docs/re/item-format.md`.

## Sources

- Stephen S. Lee, *Pool of Radiance – Exhaustive Game Information* v2.00 (CC BY-NC 4.0), sections 12.5 "Save File
  Format", 12.4.1 "Script Flag List", 12.4.2 "Other Script Addresses".
- talonius/pool-of-radiance, `src/saveload.pas` (`SaveGame`, `LoadGame`, `SaveChar`, `LoadChar`), `src/types.pas`
  (`TGbvmZone0State`, `TPartyPosition`), `src/includes/c_area.pas`, `c_ifc.pas`. No license: read only.
- DrEvil-TitaniumHelix/pool-of-radiance-remake, `decode/data/SAVES.md` section 1-2 (overlay 17 routines). No license in
  tree: read only.
- `scratch-priorart/survey/key-facts.txt` (cross-checked sizes, incl. the Amiga ones from the wish docs).

## Files of one save game

A save game is one `SAVGAMx.DAT` plus three files per party member. `x` is the **save slot letter A..J** (the game's
save/load menu offers ten slots). The retail game ships slot A (and v1.3 also slot J, dated 1992) holding a
ready-made level-1 party of six, so a new player can start without creating characters.

| File | Size | Content |
|---|---|---|
| `SAVGAMx.DAT` | 13,137 | Game state (below) and the list of party files |
| `CHRDATxn.SAV` | 285 | Creature record of party member n (n = 1..8, party order), written raw |
| `CHRDATxn.ITM` | k × 63 | The member's items, in inventory order, headerless. **Absent** when the member has no items |
| `CHRDATxn.SPC` | k × 9 | The member's active effects, in list order, headerless. **Absent** when there are none |

- The game writes the 285 record bytes as they are in memory, then walks the item list and the effect list and writes
  each record. Pointers inside the records (character 0x7F, 0xC8, 0xCC..0xFF, 0x104, 0x108; the link fields inside
  item and effect records) are stale on disk. On load the game reads the record, clears those pointers, reads
  `.ITM`/`.SPC` records until end of file and relinks them (GAME.OVR 0x1EAD2; talonius `LoadChar`,
  DrEvil `ReadCharacter`). The join then refreshes level stats as described below. An empty `.ITM` or `.SPC` file
  makes LoadChar keep one stale record (it allocates before its end-of-file test); the engine reads none, and neither
  the program nor the engine writes an empty file (SaveChar 0x1E684 writes `.ITM` / `.SPC` only when there are items /
  effects). The character and game save and load (0x1E684, 0x1EAD2, 0x1FD3E,
  0x1F5E8, with the roster list 0x1DFF6 / 0x1E19E) were run under emulation over an in-memory DOS file store
  (`por_save_oracle.py`, `SaveProgramTests`: saveChar 200 cases, loadChar 200, gameSave 100, gameLoad 100; the yes/no
  answered Y, the area reload 0x20D50 trapped and logged): the files written and the state loaded match `PorRoster`, `PorParty`
  and `PorSaveGame` byte for byte (the stems' leftover tails aside).
- **Derived bytes on Load (P + D):** Load (0x1F5E8, with LoadChar 0x1EAD2 and the join 0x1F42C) and Save
  (0x1FD3E) do not run the stat recalculation START 0x1758 (a static call search finds none within 10 levels; its 22
  call sites in GAME.OVR are the fight, ADD NPC, Modify, the spells, View's page 0x21642, the Items loop 0x224AF and
  the item Trade):
  the record's weight 0x102, attack dice 0x115–0x11A, AC, THAC0 and movement stay as the file has them until the next
  recalculation, the first being View's page. **D** (DOSBox-X, 3000 cycles): the unstarted save C with HERO's 0x102
  edited to 7 and dice to 3d7+9, Load at the party menu, Save to D at once: CHRDATD1.SAV kept 7 and 3d7+9; View then
  showed 538 and 1D6+2, and a Save after it wrote 538 and 1d6+2. Save A edited the same way, Load, the area entry,
  Encamp, Save: the same bytes kept. The Client's Load does not recalculate either; its View does (`camp.md` "Trade").
- Shipped examples of absent files: `CHRDATA4.SPC`, `CHRDATA5.SPC` (no effects). `CHRDATA1.ITM` = 2 items (126 bytes),
  `CHRDATA1.SPC` = 4 effects (36 bytes).
- Location: the save directory is a path read from the game's configuration text file at start-up (talonius
  `gameboot.pas`; DrEvil `DS:537A`); the game creates it if missing. v1.1 ships its saves in a `SAVE\`
  subdirectory; the v1.3 archive has them next to the game files. The default path each installer writes is settled by rule (b) as
  platform: the importer takes the saves next to the game files (`PorImporter`), the v1.3 layout.
- **Roster files** (not part of a save game): characters stored outside the party ("add character" / training
  hall) are `<name>.CHA` + `<name>.ITM` + `<name>.SPC` (same formats; name made 8.3-safe) and are listed in
  `CHARLIST.TXT`, one name per line. None are shipped. When a save game is saved or loaded, the game deletes the
  roster files of every character now in the party (talonius `SaveGame`/`LoadGame`).

## SAVGAMx.DAT layout (13,137 bytes)

The game writes, in this order (Lee 12.5, talonius `SaveGame`, DrEvil `ov17_1D58`; all three agree):

| File offset | Size | Content |
|---|---|---|
| 0 | 1 | Current data set ("disk") number 1..8: the digit of the `ECLn`/`GEOn`/`MONn…` files in use. Also stored at GBVM $6E12 |
| 1 | 2048 | GBVM area $4900..$4CFF, one **u16 per address** (1024 words) |
| 2049 | 2048 | GBVM area $6B00..$6EFF, one u16 per address |
| 4097 | 1024 | GBVM area $9700..$98FF, one u16 per address (512 words) |
| 5121 | 7680 | GBVM area $9900..$B6FF, one **byte** per address: the ECL script currently loaded |
| 12801 | 5 | Party position (table below) |
| 12806 | 1 | Location type (enum below) |
| 12807 | 1 | Interface state when saved (enum below) |
| 12808 | 1 | Party size k (1..8). Also stored at GBVM $6E3E |
| 12809 | 328 | 8 × Pascal string[40] (41 bytes each: length + 40 chars): file stem `CHRDATxn` of party member n |

1 + 2048 + 2048 + 1024 + 7680 + 5 + 1 + 1 + 1 + 328 = 13,137 = size of both shipped files.

- "GBVM" = the address space the ECL scripts read and write (Lee's term: Gold Box Virtual Machine). In the three
  word areas every address is a 16-bit cell, so **file offset = area start + 2 × (address − area base)**. Example:
  flag $4A00 is at 1 + 2 × 0x100 = 0x201 (Lee 12.4.1 gives the same 0x201). The scripts mostly treat the cells as
  bytes; in both shipped saves no cell has a non-zero high byte.
- Only the first k name strings are meaningful. The bytes after each string's length, and the strings for members
  k+1..8, are leftover memory (the shipped files contain fragments of other text there). A reader must use the
  length byte and k, never scan for text.

### Party position (offset 12801)

| +0 | `x` | Map column 0..15 (signed byte in the game) |
|---|---|---|
| +1 | `y` | Map row 0..15 |
| +2 | `facing` | 8-way direction code: 0 N, 2 E, 4 S, 6 W (odd values would be diagonals: rule (b), the program never writes them, the turns step by 2 (view3d.md); none in the shipped saves). ECL reads GBVM $C04D as facing / 2 = 0..3 (talonius `ReadGbvm`; Lee lists $C04D as 0..3) |
| +3 | `wall` | Wall type in front of the party on its square (GBVM $C04E) |
| +4 | `event` | Event byte of the party's square (GBVM $C04F; upper bits are flags) |

Lee lists these five bytes as GBVM $C04B..$C04F.

### Enumerations

| Field | Codes |
|---|---|
| location type (12806) | DS:49FA, the view mode (read in the program: Save 0x1FF9D writes it, Load 0x1F862 reads it back, and reloads the 3D map $49C5 when it is < 2, 0x1FBB3). 1 3D map (towns, dungeons, wilderness lairs), 2 / 3 / 4 the western / central / eastern wilderness overland (set by 0x3EFA in blocks 25 / 26 / 27 with $49E6 = 0) |
| interface state (12807) | 0 main menu / training hall, 1 shop or temple, 2 camp, 3 moving outdoors, 4 moving indoors, 5 combat, 6 looting, 7 game won (talonius `C_Ifc`, `ending.pas`). Both shipped saves: 2 (saved from camp) |

### Known GBVM cells

Cells read by the tool. All in the $4900 or $6B00 areas; addresses from Lee 12.4.2 unless noted.

| Address | JSON key | Meaning |
|---|---|---|
| $49C3, $49C4 | `location.outdoor_x/y` | The party's overland square (x 0–15, y 0–35; `Overland.CellX` / `CellY`, geo-format.md); 0 in both shipped saves, whose party is in a 3D map |
| $49C5 | `location.map_id` | Current map / ECL script id (the block id in `GEOn.DAX` and `ECLn.DAX`) |
| $49C6..$49CC | `time.*` | Clock: minute segment (unused), minutes ones digit, minutes tens digit, hour, day, month, years elapsed |
| $49E6 | `location.view_3d` | Non-zero = a 3D map is up (towns, dungeons, wilderness lairs); 0 on the wilderness overland. The script init sets 1; the wilderness scripts write 0 / 1. Read by LOADFILES (map vs BACPAC picture), the redraw 0x2DCF4, the switch 0x3EFA (view modes 2–4), the encounter distance and Fireball (0 → the smaller outdoor area, `spells-effects.md`). 1 in both shipped saves |
| $49F0, $49F1, $49F2 | `location.previous.*` | Previous X, Y and previous ECL script id |
| $49FC | `settings.game_speed` | Game speed: Save copies DS:49E2 here (0x1FECE), Load takes the low byte back (0x1F8F1); in between it is stale |
| $49FD, $49FE | – | Sky and ceiling colour codes |
| $49FF | `settings.portraits`, `monster_pics` | bit 0 portraits on, bit 1 monster pictures on |
| $4A00..$4AFF | `flags` (256 values) | Script flags: most quest and world state. $4A00..$4A1F are reset whenever a new script loads; $4A20..$4AFF persist. Per-flag meanings: Lee 12.4.1 (not copied here) |
| $4AFA..$4AFC | `wall_sets[].walldef_id` | Wall-definition set loaded in wall slots 1..3 (s16; negative = none) |
| $4AFD..$4AFF | `wall_sets[].slot` | Symbol slot of each loaded wall set |
| $6E12 | `disk_gbvm` | Disk number (copy of byte 0) |
| $6E3E | `party_size_gbvm` | Party size (copy of byte 12808) |

The wall-set cells: Lee lists the save routine copying into $4AF9..$4AFE; talonius (`GBVM_WALLSLOT_ID + i`,
i = 1..3, base $4AF9) and DrEvil (block offsets 0x3F4..0x3FE) give $4AFA..$4AFF. The shipped data supports
$4AFA..$4AFF: ids 2, 4, 1 at $4AFA..$4AFC and slots 1, 2, 3 at $4AFD..$4AFF, with $4AF9 = 0.

The rest of the $6B00 area (combat setup values such as morale threshold $6DC6 and surprise $6DCB, shop values …)
and the whole $9700 area are ECL working storage (settled by rule (b): the Client keeps and saves them whole, the
scripts give them their meaning, ecl-format.md). The $9700 area holds text buffers one character per cell in
the shipped saves. The tool exposes them only with `--raw`.

### ECL area

The 7680-byte area at offset 5121 is the ECL script of the current map. The game loads script block `map_id` from
`ECL<disk>.DAX`, drops the block's first 2 bytes and copies the rest to $9900, after zeroing the area (talonius
`LoadEclScript`; prefix also noted in `docs/re/dax-format.md`). Lee: "The save game file includes the entire current
ECL script." So a save is tied to the exact script version it was made with. An importer should rebuild this from the
game's own ECL file and only check it against the save; on load the game runs the stored copy (check 9).

## How a save game ties the files together

Loading `SAVGAMx.DAT` (talonius `LoadGame`, DrEvil `ov17_1602`):

1. Read the fixed layout above. Restore the options from $49FC/$49FF and the disk number.
2. For i = 1..k: read `CHRDATxi.SAV` (+ `.ITM`, `.SPC` if present) by the stem stored in name slot i and append the
   character to the party. The stem is not rebuilt from the slot letter; a renamed set would still load. Missing
   `.SAV` files are skipped. Each join (0x1F9C9 → 0x1F42C) assigns the first free icon slot (record byte 0xBF) and
   calls the full level-stat routine (0x1F55A → 0x2AA87). This refreshes base THAC0, the highest-level floor and
   fighter attacks, and the applicable spell slots, known cleric spells, saving throws and thief skills
   (`spells-effects.md` "Level stats"). After loading the party icons, DS:5D92 points to the first member (0x1FB99–0x1FBA3: DS:5D92 := the list head DS:5D96, read s171), which is the current character the scripts see after a Load; the VM does the same.
   The engine applies the icon and level-stat updates when loading a legacy save into play. Converted saves retain
   their source bytes for export and native engine saves retain the stored party state.
3. Load the combat icons of each member; reload the current 3D map (`GEOn` block `map_id`) when the location type
   is < 2, and the three wall sets from $4AFA..$4AFF; outdoors, load the wilderness icons instead. Program read
   (GAME.OVR 0x1FBEE–0x1FC86, location type ≤ 1): for i = 1..3 the cache DS:6AAE+4i := $4AF9+i (id) and
   DS:6AB0+4i := $4AFC+i (slot), then LoadWallSet(id, slot) only where the id is not negative (a slot with a negative
   id keeps what it held). This runs before vector 4, so an area whose vector 4 loads nothing shows the saved walls
   (engine: `PorGame` load).

Saving does the reverse: it writes the options and wall slots into the GBVM cells, writes `SAVGAMx.DAT` with name
slot n = `CHRDATxn` for each member in party order, then each `CHRDATxn.SAV/.ITM/.SPC`. Old `.ITM`/`.SPC` files are
deleted first, so an absent file really means "none".

## Amiga

The Amiga port uses the same file names with different sizes: `CHRDATAn.sav` 288, `.itm` 65 per item, `.spc` 10
per effect, `savgamA.dat` 13,141 (wish docs, via `key-facts.txt`). The `.itm` record is decoded in item-format.md
"Amiga item record" (DOS's fields with word alignment, big-endian words).

**`savgamX.dat`** (P, the Load hunk 16 +0xFC2–0x1286 reads it with fread in this order; checked in FS-UAE by
loading edited copies): $4900 area 2048 bytes at 0, $6B00 area 2048 at 2048, $9700 area 1024 at 4096 (one **big-endian**
word per address), the ECL area 7680 at **5120**, the position 10 bytes at 12800 (x, y, facing, then the program's
own bytes; hunk 32 +0x176F), the location type at 12810 (hunk 32 +0xC1), the interface state at 12811 (+0xBA), the
party size at 12812, the stems 8 × 41 at 12813: 13,141. No disk byte (one disk). The ECL bytes are DOS's (block 26
equal byte for byte). Disk A's save A is in block 0 ($49C5 = $49F2 = 0). The game lists only the letters in the
10-byte file `save` next to the saves ("A" and nine spaces on disk A), so an added save needs its letter there.
The roster file `NAME.cha` is the same 288-byte record as a save's `CHRDATxn.sav` (below).
The game save (hunk 16 +0x155A) leaves the text window alone: its saving line (+0x1780) and the character files'
disk-access line (the character save hunk 16 +0x49C, at +0x564 and after) go to row 24 through the string routine
(hunk 25 +0xC3C), where DOS prints its saving line in the text window and clears it. Under the Amiga art the Client's
camp Save keeps the text window (`CampScreens.Save`); the row-24 disk lines are disk time and not shown, as with the
script load's line. Checked in FS-UAE: the camp's Save letter question, then the quit question with Yes No, row 24
and the text window 0 pixels off against the Client.

### Amiga character record (288 bytes)

The program keeps DOS's creature record (`character-format.md`) field for field in DOS's order, laid out by the 68000
compiler: every word, long and pointer moves to an even offset (a pad byte before it) and words and longs are
**big-endian**. Bytes stay where they are up to 0x7E; from the effect pointer on everything sits one byte later, from
the money on two. The file is the record in memory, written and read whole.

- **Load** (hunk 16 +0x7FE, from the save game's Load hunk 16 +0xFC2 and the party menu's Add): fread(record, 1,
  0x120), then +0x106, +0xCA, +0x80, +0x10A := 0 (the stale pointers), then the `.itm` records (0x41 each, `next`
  +0x2A cleared) and the `.spc` records (10 each: id +0, a pad, the minutes word +2, the param +4 (255 in disk A's own files),
  `next` +6 cleared) until the file's end.
- **Save** (hunk 16 +0x49C, run by Create, by the party menu's Remove and for each member by Save): the name rewritten
  first (por-art-formats.md "Case of the typed name": `" .*,?/:;|"` deleted, a–z upper-cased), fwrite(record, 1,
  0x120) to `poolsave:<stem>.sav`, or for a roster save (empty stem) to `poolsave:<name>.cha` with the name added to
  `charlist.txt` (hunk 16 +0x0 reads it with fscanf `%s`, +0x136 writes `%s\n` per name, a party member's name
  marked `*` and not written); old `.itm`/`.spc` deleted, then every item (0x41) and effect (10) of the lists. No
  empty item or effect file.
- **Recalculation** (hunk 13 +0x4014, the copy of DOS START 0x19DC): clears and rebuilds the 13 readied pointers
  +0xCE, the item count +0xC9, hands +0x102, encumbrance +0x104 (word), the save bonus +0x103, current damage
  +0x117–0x11C from +0xA5–0xAA, current AC +0x113 from +0xAB, movement +0x11E from +0x72, THAC0 +0x112 from +0x2D,
  sweep +0x6B from the fighter level +0x9A.
- **Create** (hunk 10 +0xA6C): allocates and clears **0x11F** bytes, then colour bytes +0xC3–0xC8 := the icon pair
  bytes (hunk 31 +0x210F, por-art-formats.md "Recolouring"), +0xAB := 50, +0x2D := 40, +0x10E := 0, +0x10F := 1,
  +0xBD, +0xBE := 5, +0x6C := 1, +0xAD := random(256), +0x73 := 1, +0x11D := +0x32, +0xA3 := 2, +0xA5 := 1, +0xA7 :=
  2, +0xAC := 1, +0x72 := 12, gold +0x90, the level slots +0x98–0x9F, gender +0xA0, alignment +0xA2, the usability
  mask +0xB2, rolled HP +0xB3, spell slots +0xB4, the icon size +0xC2 by race. The treasure share +0x86 stays 0; the
  party menu's Modify sets it to 1 at its end (hunk 10 +0x24CA; disk A's six members hold 1), the shares are read as
  `+0x86 & 7` (hunk 19 +0xDDA).

| Amiga | DOS | Size | Field (character-format.md) | Amiga evidence |
|---|---|---|---|---|
| 00 | 00 | 16 | name: a **C string** (NUL-ended, at most 15 bytes; DOS a Pascal string) | Save's strncpy(name, …, 40) (non-padding copy, hunk 27 +0x6F10); Create takes 14 letters, Rename 15 (por-art-formats.md). Bytes after the NUL are left-overs of a longer earlier name |
| 10–2F | 10–2F | 32 | abilities, exceptional Str, memorised spells (21), camp code, THAC0 base, race, class | Create writes 0x10–0x16, 0x2D, 0x2E, 0x2F; View's Spells reads 0x17–0x2B; camp code +0x2C read for each member by the rest timer hunk 1 +0x33A8 |
| 30 | 30 | 2 | age, **big-endian** word | Create (`move.w`), View (hunk 10 +0x48E0) |
| 32–7E | 32–7E | 77 | max HP, spell book (0x33 + id), sweep, size, saves, movement, highest level, drain levels / HP, undead index, thief skills | Create; drain hunk 10 +0x2D44; undead hunk 4 +0x8D6, +0x3430; recalculation (+0x6B) |
| 7F | — | 1 | pad | no instruction reads or writes it by field (below) |
| 80 | 7F | 4 | effect list pointer (stale on disk) | Load clears it; Save follows it |
| 84 | 83 | 1 | reserved (0 in every record) | never read or written by field (below) |
| 85 | 84 | 1 | NPC flag / morale (bit 7) | Rename and Trade test `+0x85 < 0x80` (hunk 10 +0x52E8, +0x542C) |
| 86 | 85 | 1 | treasure share (bits 0–2) | hunk 19 +0xDDA (`& 7`); Modify sets 1 (hunk 10 +0x24CA) |
| 87–88 | 86–87 | 2 | reserved (0 everywhere): DOS's two bytes, carried byte for byte both ways (DOS 0x86 ↔ Amiga 0x87, 0x87 ↔ 0x88) | never read or written by field |
| 89 | — | 1 | pad | never read or written by field |
| 8A–97 | 88–95 | 14 | money: 7 big-endian words, copper … jewelry | recalculation adds `+0x8A + 2i`; Create's gold `move.w` +0x90; View's Drop |
| 98–AD | 96–AB | 22 | level slots (8), gender, creature type, alignment, base attacks / dice / sides / bonus, AC base, Str-bonus flag, random byte | Create; +0xAD the roster's duplicate test (hunk 10 +0x3598 compares it, as DOS 0xAB) |
| AE | AC | 4 | experience, big-endian long | hunk 7 +0x2296, hunk 10 +0x2FAE / +0x303A, hunk 19 +0x37C, hunk 22 +0x4A88 |
| B2–B9 | B0–B7 | 8 | usability mask, rolled HP, spell slots (6) | Create; hunk 1 +0x1666 (`and.b $B2`) |
| BA | B8 | 2 | monster XP, big-endian word | XP award hunk 4 +0xA2A (`move.w $BA`) |
| BC–C2 | BA–C0 | 7 | XP per HP, portrait head / body, icon head / body, icon order, icon size | hunk 4 +0xA42; Create; the icon builder hunk 16 +0x2D0 (CHEAD $BF, CBODY $C0, por-art-formats.md) |
| C3–C8 | C1–C6 | 6 | icon colours: **pens** of table 3 (DOS: EGA colours) | the recolouring hunk 16 +0x3B6 and the icon editor (por-art-formats.md) |
| C9 | C7 | 1 | item count | recalculation counts the list |
| CA | C8 | 4 | item list pointer | Load / Save |
| CE–101 | CC–FF | 52 | 13 readied-item pointers | recalculation rebuilds them (not cleared by Load) |
| 102–103 | 100–101 | 2 | hands, save bonus | recalculation |
| 104 | 102 | 2 | encumbrance, big-endian word | recalculation |
| 106 | 104 | 4 | next creature pointer | Load clears it |
| 10A | 108 | 4 | combat record pointer | Load clears it |
| 10E–11E | 10C–11C | 17 | status, in play, hostile, autocombat, current THAC0 / AC / rear AC, attacks, dice, sides, bonus, current HP, current movement | Create (+0x10E, +0x10F, +0x11D); recalculation |
| 11F | — | 1 | **not part of the record**: Create (hunk 10 +0xA6C), the party menu's Add (hunk 10 +0x3476), the save game's Load (hunk 16 +0xFC2) and hunk 4 +0x1DE2 allocate 0x11F bytes, but Load reads and Save writes 0x120 (hunk 16 +0x7FE, +0x49C). No overrun: the allocation (below) gives a 0x120-byte block, so the 0x120th byte lies inside it, holding what that heap memory last held (nothing clears it). Disk A's GOLDLEAF has 0x40 there, the others 0 | never read or written by field |

**The allocator** (hunk 0): the program's own pool, not exec's directly. malloc (hunk 0 +0x241C) asks the pool
(+0xBD4) for size + 4 bytes and keeps the size in the first long; the pool rounds every request up to a multiple of 4
(at least 8), takes the first free block that fits (splitting it when 8 or more bytes are left) and, when none does,
gets a new chunk from exec AllocMem (+0xB6C, `jsr -$C6(a6)`) and adds it to the free list (+0x22B4, which merges
neighbours); free (+0xFC0) hands the block back one call later. 0x11F + 4 = 0x123 rounds to 0x124: 4 bytes of size,
0x120 for the record. Blocks are not cleared (Create clears 0x11F itself), so a reused block carries old bytes.

**Never read or written by field**: a capstone sweep of every code hunk for `d(An)` and `d(An, Xn)` with the
displacements 0x7F, 0x84, 0x87, 0x88, 0x89 and 0x11F finds only bytes of hunk 27 that are no analysed function (data
between its routines); the indexed bases next to them (thief skills from 0x76, money from 0x8A, the spell book from
0x32, colours from 0xC2) do not reach them. Whole-record copies (0x11F or 0x120 bytes: hunk 4 +0x4D2, +0x1DE2, hunk 16
+0x1FF8, the loaders) carry them, so they hold 0 or what the copied bytes held.

**Differences by design** (the program's own): the name is a C string; Create stores a typed space as 0xFF (hunk 10
+0x2332; drawn blank) and the Save upper-cases it and deletes `" .*,?/:;|"` (a real space vanishes at a Save, 0xFF
stays); 14 letters at Create, 15 at Rename; the icon colours are table-3 pens; words and longs big-endian; a fresh
character's treasure share is 0. The item record (65 bytes) is in item-format.md "Amiga item record".

**Amiga effect record (10 bytes)**: DOS's (item-format.md "Effect record") with a pad at +1: +0 id, +1 pad, +2
minutes (big-endian word), +4 param, +5 remove flag, +6 next (stale on disk). The add (hunk 7 +0x47E8, the copy of DOS
OVR 0x2BD3C) allocates 10 bytes without clearing them and writes +0, +2 (`move.w`), +4, +5 and +6; the remove (hunk 7
+0x3B30, DOS 0x2AF10) finds the id at +0, calls the handler when +5 is set and unlinks through +6; the clock (hunk 1
+0x29C6) counts +2 down (0 = permanent) and removes the record at its end. None of them touches +1, so it holds what
the allocation held (10 + 4 bytes round to a 16-byte block, not cleared; 0 in every record seen); the loaders copy it
whole. **Every reader**: the list hangs off the creature's +0x80, which is read by Ghidra's functions hunk 1
+0x29C6 (clock: +2), +0x42C6 (+0), hunk 7 +0x3B30 (remove: +0, +5, +6), +0x47E8 (add), hunk 10 +0x5CE (free),
hunk 13 +0x5598 (find by id: +0, +6; its callers test the result, pass it to remove, or count +2 down, hunk 7
+0x4E90), hunk 16 +0x49C / +0x7FE / +0xA90 / +0x1FF8 (save, load, the monster loaders: whole records), and by the
code Ghidra left unanalysed, found by a capstone sweep for `$80(An)`: the Strength-effect walkers hunk 7 +0x568,
+0x303A, +0x4B26 and hunk 22 +0x4044 (+0, +4, +6; their helper +0x4A7A reads +4). The 115 effect handlers (table
filled by hunk 7 +0x3282, called with creature, record, mode) were disassembled whole: through the record argument
they read and write only +4 and +5 and never pass it on. So +1 is never read or written by field: a pad.

**FS-UAE (tests/fixtures-private/por/amiga-v1.0/characters, `PorAmigaCharacterTests`):** DOS save J's THRENDER
GRONE and BAKSHI moved to Amiga records by `goldbox-chars` (fields at these places, pointers 0) and loaded as
members of an Amiga save: the party list and View pages show every DOS value (abilities 18(90), money, levels, XP,
AC, THAC0, damage, encumbrance, movement, readied weapon and armour, status, memorised spells, items); the Amiga's
own Save of them wrote the same bytes but the pointers and the item name caches. The same character as a roster
file (`THRENDER<FF>GRONE.cha`, a `charlist.txt` line) was listed by Add, added and removed again: the Remove's files
equal ours but the pointers. A character made by Create (name typed `pip tok`) was saved as `PIP<FF>TOK.cha`, upper
case, treasure share 0, Create's colours; its View page matches the decoded record.

## JSON (`gbchar.py savegame SAVGAMx.DAT --json`)

```json
{
 "format": "gbchar/1", "kind": "savegame", "file": "SAVGAMJ.DAT", "letter": "J",
 "disk": 2, "disk_gbvm": 2,
 "location": {"type": {"id": 1, "name": "3d_map"}, "map_id": 20, "x": 14, "y": 5, "facing": 4, "wall": 0,
              "event": 0, "view_3d": 1, "outdoor_x": 0, "outdoor_y": 0,
              "previous": {"x": 14, "y": 4, "script": 20}},
 "interface_state": {"id": 2, "name": "camp"},
 "time": {"minute_segment": 0, "minute_ones": 6, "minute_tens": 5, "hour": 10, "day": 0, "month": 0, "year": 0},
 "settings": {"game_speed": 4, "portraits": 1, "monster_pics": 1},
 "wall_sets": [{"walldef_id": 2, "slot": 1}, {"walldef_id": 4, "slot": 2}, {"walldef_id": 1, "slot": 3}],
 "flags": [255, 0, 0, 0, "… 256 values, $4A00 first …"],
 "ecl": {"size": 7680, "sha256": "…"},
 "party_count": 6, "party_size_gbvm": 6,
 "party": [{"index": 1, "file_stem": "CHRDATJ1", "sav": "CHRDATJ1.SAV", "items_file": "CHRDATJ1.ITM",
            "effects_file": "CHRDATJ1.SPC",
            "summary": {"name": "…", "race": "dwarf", "class": "fighter", "hp": 11, "hp_max": 11, "status": "okay"}},
           "…"]
}
```

- `party[].sav`/`items_file`/`effects_file` are file names found next to the save (case-insensitive), `null` when
  missing. Full character data: run `gbchar.py char` on `sav`. `--no-party` skips opening them.
- `--raw` adds `raw_areas` with the four GBVM areas as hex (`area_4900`, `area_6B00`, `area_9700`, `ecl_9900`).
- Same stability rules as `docs/re/character-format.md`.

## Verification

1. Both shipped `SAVGAM*.DAT` are exactly 13,137 bytes and parse with the layout above, leaving no bytes over.
2. Byte 0 (2) = GBVM $6E12 (2), and party size byte (6) = GBVM $6E3E (6) in both saves.
3. ECL area = `ECL2.DAX` block 20 minus its 2-byte prefix, 7677 of 7677 bytes equal, in both saves (disk 2,
   map 20 = $49C5); the last 3 bytes of the area are 0. This confirms the area offsets, the disk byte, the map-id
   cell and the 2-byte script prefix together.
4. Map 20 exists in both `GEO2.DAX` and `ECL2.DAX`; wall sets 2, 4, 1 are block ids of `WALLDEF2.DAX`
   (which has 1, 2, 4, 9, 19, 23). Cross-checked s173: the map's own script, ECL2 block 20, loads them as
   `LOADPIECES #2, #4, #1` at $9A92 (`ecl.py dis`), the same sets in the same slots.
5. Every party name slot 1..6 points to an existing `.SAV` (285 bytes), whose item count (0xC7) equals the number
   of 63-byte records in its `.ITM`; all `.ITM`/`.SPC` sizes are multiples of 63 / 9.
6. Save A vs save J: 289 bytes differ in `SAVGAM` (position, clock, a few flags, $9700 text buffers, combat
   leftovers in $6B00, name-slot garbage); the characters differ in XP, money, current HP and effects, as expected
   after some play.
7. v1.1 `SAVE\SAVGAMA.DAT` and `SAVE\CHRDATA*.*` (unpacked from `SAVE.ARC`, v1.1 360K set in
   `reverse-engineering/dos/original-images/por/`) are byte-identical to v1.3's.

8. DOSBox-X (RAM read from emulator save states with `tools/scripts/dosbox_state.py`; method
   `docs/re/dosbox-trace-method.md`): right after loading save A from the main menu, the four VM areas in memory
   equal the file's areas cell for cell, except $6DD2/$6DD3 (24 in the file, 0 in memory: the script init clears
   them, `ecl-format.md`). A save made in the game (slot B, after a fight) and loaded again matched with no
   difference at all. The party position bytes equal DS:6AAD–6AB1.
9. The game runs the script stored in the save, not a fresh copy: a copy of save A whose stored vector 0 was changed
   loaded with the changed vector in effect (DOSBox-X). So the ECL area matters on load; an importer that rebuilds
   it from the ECL file must produce the same bytes.
10. No map state is saved: doors opened before a save are locked again after loading it (DOSBox-X), and every
    LOADFILES of the map (entering the area) re-locks them too (program read; `geo-format.md`).

Run: `python3 -I tools/scripts/gbchar.py check <gamedir>` repeats checks 1-3 and 5.

## Engine save

The engine keeps saves in its own JSON form (docs/module-format.md section 15, `PorEngineSave`). It mirrors this layout
without loss: the four VM areas, the position, the disk / location type / interface state / party size bytes, the 328
name-slot bytes raw (leftover memory included), and each member's `.SAV` record with its `.ITM` / `.SPC` records
(absent file = null). Both shipped sets (A, J) convert and write back all 36 files byte for byte.
