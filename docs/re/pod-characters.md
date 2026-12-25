# Pools of Darkness (DOS v1.10): characters, the SotSB import and the character manager

PoD's characters as the character manager reads and writes them, PoD's import of a Secret of the Silver Blades
character, and the files & saves routines of the root segments 05C3 / 0670 and unit `tpov_006e` (G6 / G7, s176).
Addresses: `tpov_NNNN:off` in the `pod110` Ghidra project (GAME.OVR unit and offset), `root:off` the EXEPACK-expanded
GAME.EXE (a far call `seg:off` in the listing is `root:(seg·16 + off)`; overlay calls go through the stubs to the unit
routine). Record layout: `pod-records.md`; the save files: `pod-save.md`. Unknowns are `[?]`.

## 1. The character files and the manager's codec

- Files: a save game's `CHRDATxn.SAV` (510 bytes) with `.THG` (63-byte items) and `.EFX` (9-byte effects), listed by
  `SAVGAMx.PTY` (`pod-save.md` sections 1–3). The roster files are `NAME.PC` (CS:0A8F; Add > POOLS lists `*.pc`,
  CS:0338) with the same `.THG` / `.EFX`: the member files writer `tpov_006e:0ad8` with an empty stem takes the stem
  from root:62a7 (`:0c40`–`:0c8e`; a save game's member gets `.sav`, CS:0A95), which drops the ten
  characters DS:0E08..0E11 (space and `. * , ? / \ : ; |`), keeps eight and upper-cases (Curse's root:61ea, same
  characters: `CotabCharacterFiles.Stem`).
- Writer `tpov_006e:0ad8` (`PodCharacterFiles.Write`): `.SAV` the record as in memory; `.THG` and `.EFX` erased, then
  written only for a non-empty list. The room check and disk prompt are the host's.
- Codec `PodCharacterCodec` (format `pod-dos`, table `pod`): the fields of `pod-records.md` section 1. Race codes 0..6
  are PoD's (DS:103D: elf, half-elf, dwarf, gnome, halfling, human, monster; SotSB's less one); class, gender,
  alignment, status and the level-slot order are PoR's. Money: platinum 0x14B, gems 0x14D, jewelry 0x14F. Spell
  slots: cleric 0x17D (7), druid 0x186 (5), magic-user 0x18F (7). 141 memorised slots from 0x1E (bit 7 pending),
  known spells 0xB2 + i (i = 1..0x7E). No drain bytes or portraits. A field is written only where the document
  differs, so the shipped CHRDATA1..6 and random records round-trip byte for byte (`PodCharacterTests`).
- The manager reads `SAVGAMx.PTY` (the party), 510-byte records with their side files, and SotSB's 439-byte `.WHO`
  with `.STF` (67-byte items) / `.SFX`; it moves SotSB → PoD with section 2's routine (`Transfers.SotsbToPod`).

## 2. The import of a Silver Blades character, `tpov_006e:10ba` (DS:AE83 = 0)

`tpov_006e:10ba(name, record, a, b)` (`retf 0xC`) is the member loader of the save game and of PoD's Add. DS:AE83
picks the branch: 1 the roster (directory DS:93D4, `.thg` / `.efx`), 2 the automatic save (DS:8750, files erased
after reading), 0 **Silver Blades** (DS:92D4, the SotSB save path of POOL4.CFG, `.stf` / `.sfx`). Start menu Add >
SECRET lists the SotSB roster and calls the SotSB branch for each pick. Port: `PodSotsbImport.Import` (Core), whole;
the record step by step (`:1226`–`:1516`):

1. The record (0x1FE) zeroed; a 0x1B7 buffer allocated, zeroed, and the `.WHO` read into it (a short file leaves
   zeros).
2. Thirteen Moves SotSB → PoD (`:1289`–`:13e8`; `PodSotsbImport.Moves`, the table in `pod-records.md` section 1).
3. Race byte 0xAD − 1; the far pointers 0x1A7, 0x143, 0x1E7, 0x1E3 zeroed; 0x1A4 := 2, 0x1A5 := 2 (meaning unnamed; the import writes the same bytes); the
   buffer freed.
4. 0x139 := 0; for a human (race 5 after the shift) 0x139 := the highest old level 0x158 + i, i = 0..6 (unsigned).
5. The HP recount: old := 0xB2; `tpov_00e2:186e(record, 4)`; if 0xB2 is now below old, the loss is added (byte
   arithmetic) to the rolled HP 0x17C and `tpov_00e2:186e(record, 4)` runs again. Mode 4 also gives effect 0x3E when
   the current Constitution 0x19 is 20 or more (`tpov_00e2:1bc5`), and removes it otherwise (`:1bf5`).
6. The `.stf` items (when the file exists, root:618e): 0x3F bytes read (a short read ends the list), then the file
   position moves 4 on (SotSB's contents pointer). A **bundle** (type +0x2E = 0x49) is skipped together with its
   +0x39 contents (the position moves 0x43 × count): bundles never come over (an original bug: ours brings the scrolls one by one, s246; `dropBundles` keeps the program's way for the oracle). Otherwise type 0x2D gets +0x32 := 2 and
   type 0x3A gets +0x3D := 0x59 (meanings unnamed; the import writes the same bytes); the item is copied into a node from the **item pool** root:6a7f
   (DS:D8EB + 0x3F·k, k = 1..0x8A, the first whose type byte +0x2E is 0) and appended (next +0x2A cleared). The pool
   test means an item of type 0 leaves its slot free: the next item is put in the same slot and replaces it. A full
   pool returns nil and the program writes through it (machine artifact, s193: not reached by the party's 8 × items; not ported).
7. The `.sfx` effects (when the file exists): 9-byte reads while whole ones come, each into a GetMem node appended to
   0x143 (next +5 cleared). **Original bug:** the tail pointer is a local set only when 0x143 is nil, so when step 5
   gave effect 0x3E the file's effects are chained onto a stale stack pointer and lost; the port appends them after
   the recount's (`original-bugs.md`).
8. Key flush root:6a11 (host), then `tpov_00ec:0ebf(record)` (the stat recalculation: it recounts the item count
   0x1A6, which step 2 copied from SotSB and step 6 does not change, and sets the movement 0x1FD from the
   encumbrance and the party modifier global byte 0x1B), `tpov_00e2:186e(record, 0)`, `tpov_0102:02f5(record)` (the
   class-derived recalculation; it un-readies the items the class may not use, by the ITEMS table DS:94D6).

The three recalculations are PoD routines of their own (ledger rows `tpov_00e2:186e`, `tpov_00ec:0ebf`,
`tpov_0102:02f5`, all variants of Curse's), passed to the import as `PodSotsbRecalcs` delegates; with none given the
record keeps steps 1–7. Their ports are section 7's `PodRecalc` (`PodRecalc.ImportRecalcs()`), and with them computed
the import equals the program on the oracle's cases (`PodRecalcTests`, with `faithful: true`; the default reruns the stat and class passes after an unready, an original bug fixed). **Confirmed:** `tools/scripts/pod_sotsb_import_oracle.py` runs the routine itself under
unicorn on 600 made-up SotSB file sets (576 run; the 24 others are short `.WHO` files: every level byte 0x151..0x157 is 0, and
`tpov_00e2:186e` mode 4 divides the HP by the count of classes with a level above 0 (`:1b2a`), a divide error in
the program; rule (b): section 7's port leaves the record): the record and both lists at each recalculation's entry and return; the port with those
steps replayed equals the program at every entry and at the end (`PodSotsbImportTests`, fixture
`pod/program-v1.10/sotsb_import.json.gz`; 255 sets with bundles, 284 with the second recount). **DOSBox-X** (s176):
MATHEW (paladin, `.STF` of four items and a bundle) and TRAVIS added by Add > SECRET and saved to slot B: the written
`CHRDATB1` / `CHRDATB2` files equal the port with the recalculations replayed, but for the far pointers
(`pod/dosbox-v1.10/sotsb-add/`).

The manager's move (`PodSotsbTransfer`, transfer op `podSotsbImport`) feeds the SotSB codec's record, items and
effects to the routine; the preview says that bundled scrolls come over singly.

The same loader's **save-game branch** (DS:AE83 = 1 a slot, 2 the automatic slot Z): the `.sav` read into the zeroed
record (`:1539`), the pointers 0x1A7 / 0x143 / 0x1E7 / 0x1E3 zeroed (`:1571`–`:15a8`), the `.thg` in 0x3F-byte reads
(`:17b5`–`:186b`: no contents pointer, no bundle test, no fix-ups; the same item pool, so a type-0 item is
overwritten by the next), the `.efx` as above (no stale tail: no effect is there yet), then step 8's three
recalculations. Slot Z's files are erased after each read (`:156c`, `:18a7`, `:1a30`; the host's). Port
`PodSotsbImport.LoadSaved`; confirmed on 300 made-up sets (the oracle's `--saved`, `member_load.json.gz`).

## 3. The join and the game load

- **Join** `tpov_006e:1ea6(record)` (Curse `tpov_00a1:360a`, SotSB `tpov_00f8:2676`; `PodJoin.Join`): icon slot 0x19C
  := 0xFF; appended to the party list (DS:9CF2, next 0x1E3) and made current (DS:9CEE); 0x19C := the lowest of 0..7
  no member holds (membership in the set constant CS:1E86 = [0..7]; with all eight held it stays 8); global byte 0x1F
  ($0020, the party size) + 1; an NPC (0x147 above 0x7F) gets the class recalculation `tpov_0102:02f5`. Confirmed on
  400 made-up parties of 0..9 members (`tools/scripts/pod_join_oracle.py`, `PodJoinTests`). Called by the game load
  and by Add (`tpov_0075:3646`, `:36f7`).
- **Game load** `tpov_006e:203e` (nested, `retf 2`): the `.PTY` read (`pod-save.md` section 2), then per name slot
  (string[40], stride 0x29): the file tested (root:618e), a record allocated, `tpov_006e:10ba(name, record, 1, 1)`;
  when DS:AE83 is 0 and the record is an NPC, its items (root:6aed: a pool node zeroed, else FreeMem) and effects are
  freed and it is not joined (DS:AE83 is 0 in a load from a Silver Blades save, Load > Secret; read s187); else the join; root:0450's
  save-path check (N). After all: `tpov_006e:09f2` per member, current := the list head. Host: `PodSaveGame.Load`,
  `PodSotsbImport.LoadSaved`, `PodJoin.Join`, `PodSaveRules.RosterErased`. The engine's game load
  (`PodGame.LoadOriginal`, s176) builds each member through `PodMemberLoad.Member`: the save branch of `:10ba`, then
  on the creature itself the tail's stat, ability (mode 0) and class passes (section 7) and an NPC's join class pass;
  the rest of the join (icon slot, party-size global) is not run there, as the save's globals already hold the count
  (read s187: `:203e` sets DS:8810 := 1 and clears global 0x1F at `:24b4`–`:24bd`, before the joins, so the count is
  the members joined; with every member's file present it equals the save's).
- **Load > Secret** (`:203e` with DS:AE83 = 0, read s187 lane S): the slot file DS:92D4 + `savgam` + letter + `.dat`
  (CS:1FE3; members `.sav` CS:1FDE); DS:8811 := 0 (`:2352`, 1 only for Pools); of the file only the count at 0x1414 and
  the 0x148 bytes of stems (`:241b`–`:245e`). The member loop as above (`:10ba`'s last argument picks only the disk
  prompt's text, `:1198`), NPCs dropped. The area, position, modes, map and wall-set reloads are skipped (`:2768`,
  `:27b4`), DS:880C := 0 (`:2818`): Begin starts a new game with the imported party. The program appends to the party
  list without freeing it; the start menu offers Load only with no current character. Host: `PodSecretLoad`
  (`PodSecretLoadTests`). `:09f2`'s roster erase (near calls at `:26d3` in the loader and `:2e9e` in the writer, far
  from Drop `tpov_0075:24a5`) is not followed: the roster keeps every character (user s193; s188–s192 it ran under the ROSTER DELETES
  option, removed s193; `PodRosterFolder.Erase` erases nothing). Every load sets DS:8811 := (DS:AE83 = 1) (`:2352`): a Secret load clears it, so the
  area loop's entry `tpov_0040:2a30` (a reader of DS:8811, with `tpov_0055:01c1` and the start menu `tpov_0075:011f`)
  starts a new game with the imported party (`PodGame.SecretLoaded`). DS:8810 := 1 is not modelled: nothing reads it (s215 xrefs on pod110: only the writes `tpov_006e:24b4` and `tpov_0079:0652`).

### 3b. The monster loader and ADDNPC (s176, read from the disassembly; Ghidra's decompile stops at the string copies)

- **Loader `tpov_006e:1aa3(record, pool, id)`** (`retf 8`): the name `MON` + `1` + `CHA` + `.dax` (CS:1A75..1A83; the
  disk is the constant 1), block `id` read (root:5c3:0915); none: the message at CS:1A84 and the program halts. 0x1FE
  bytes into the record; 0x1A7, 0x143, 0x1E3, 0x1E7 zeroed; DS:94D4 := 1. `MON1SPC` block `id` when present: a
  do-while over 9-byte records (`:1bea`–`:1c71`), each a new node (GetMem 9) chained from 0x143, link +5 zeroed.
  `MON1ITM` block `id` when present (`:1cd1`–`:1d9b`): per 17-byte file record a 0x3F-byte node (with the pool flag
  root:6a7f's pool, else GetMem), the record copied to +0x2E, +0x2A (link) and +0x29 zeroed, chained from 0x1A7.
  DS:94D4 := 0; the key flush root:6a11; 0x17B := the sum of DS:6DB2[k] over k = 0..6 with 0x151 + k above 0.
  `PodNpcLoader.Load` (the pool's type-0 rule of section 2; pool nodes zero).
- **`tpov_006e:1e05(id)`**: global byte 0x1F (the party size) at most 7: a record (GetMem 0x1FE), the loader with the
  pool flag 1, the join `:1ea6` (an NPC from the file gets the class pass), 0x147 |= 0x80, 0x171 := id, the portrait
  `CPIC` (CS:1E00; root:5b27:0182 with the id and the icon slot 0x19C: host). With eight members: nothing.
- **ADDNPC `tpov_0040:1c1b(id, morale)`**: `:1e05(id)`, then on DS:9CEE (the current member) 0x147 := (morale >> 1) |
  0x80, the stat recalculation `tpov_00ec:0ebf` (`:1c6e`), `tpov_00ec:07c0` (host). With eight members the write and
  the stat pass hit the current member (original bug, fixed: nothing happens; `original-bugs.md`). `PodNpcLoader.AddNpc`,
  called by the VM's ADDNPC (`EclVm.PodAddNpc`, the recalculations from `PodGame.Recalc`); host `PodGameHost.CreateNpc`.
  Tests `PodNpcLoaderTests` (every `MON1CHA` block loads, the module's equal to the folder's). Read from the
  disassembly; not yet confirmed by a DOSBox-X capture (a check, not unread behaviour).

## 4. Save rules and the G6 units (files & saves)

- **Room test** `tpov_006e:2823` (nested in the save writer `tpov_006e:2989`): 0x1FE a member + 0x3F an item + 9 an
  effect over the party, summed in a word (`PodSaveRules.RoomNeeded`; confirmed on 300 made-up parties,
  `tools/scripts/pod_save_room_oracle.py`, `PodSaveRulesTests`; the largest sum there 51,882, the wrap not reached).
- **Roster erase** `tpov_006e:09f2(record)`: DS:93D4 + root:62a7's stem + `.pc`, `.thg`, `.efx` (CS:09E4 / 09E8 /
  09ED) erased by root:5da4: the roster record (`.pc`) and its side files, so a member in a save game leaves the
  roster. Host: `PodSaveRules.RosterErased`.
- The unit `tpov_006e` has 17 routines (prologues at `:0000`, `:033c`, `:0450`, `:0723`, `:07ff`, `:09f2`, `:0ad8`,
  `:10ba`, `:1aa3`, `:1e05`, `:1ea6`, `:203e`, `:2823`, `:2989`, `:30b1`, `:3314`, `:3484`); the ledger's other 15 rows
  are Ghidra fragments: `:050a`, `:058e`, `:0625` in `:0450`; `:0763`, `:07fc` in `:0723`; `:0d68`, `:0d83`, `:0de3`
  in `:0ad8`; `:1084` (the constants before `:10ba`), `:118b`, `:1264`, `:167d` in `:10ba`; `:1bea` in `:1aa3`;
  `:2001` (the constants before `:203e`), `:239f` in `:203e`.
- Where each stands: ported here `:09f2`, `:0ad8` (`PodCharacterFiles.Write`, `PodSaveGame.MemberFiles`), `:10ba`
  (both branches), `:1ea6`, `:2823`; with `PodSaveGame` / `PodVault` (s175) `:203e`, `:2989`, `:30b1`, `:3314`; Add's
  `:0000` (list scan; `*.who` for SECRET at CS:0331) and `:033c` with the Add screen (lane M); the icon builders
  `:0723`, `:07ff` with the art; the monster loader `:1aa3` and `:1e05` with the VM's LOADMON / ADDNPC; `:0450` N
  (save drive and disk prompts); `:3484` empty.
- Root segment 05C3: root:5c30 / 5c50 hide and show the mouse cursor (DS:92BF / 92C0), root:5df3 a file's size
  (`retf 8`), root:5da4 erase, root:5f66 open with the disk prompt, root:618e file exists, root:62a7 the roster stem
  (ported: `PodSaveRules.RosterStem`); the rest are Curse's N rows (text cells, DAX reads). Segment 0670: root:6700 /
  6735 / 67e8 / 6977 / 6a47 keyboard, mouse and the busy keys (units 06DD / 0716 / 0741), root:6a11 key flush,
  root:6a2e key poll, root:6a7f the item pool's alloc and root:6aed its free (ported as the pool rule in section 2),
  root:6b6e FillChar of a record (`retf 6`), root:6b69 empty. All host or platform: nothing more for Load / Save.

## 5. The party tools and level-up on PoD

Ported (s176, `PodPartyTools`, `docs/party-tools.md` section 6c): LEVEL UP through PoD's training `tpov_0075:4638`
(`PodTraining`) with the learn list `tpov_00bb:09de` mode 4; FIX STATS and every tool's after-step through section 7's
recalculations; ENCAMP-FIX through the heal `tpov_00e2:212c`; FIX DRAIN through Restoration `tpov_00bb:4eb8` (section
8; Curse's `tpov_00c2:3d68` has no code match because PoD's is a new routine with its own drain bytes); RACE HACK on
0xAD (0..4 → 5, the monster race 6 stays); INVENTORY COPY of 63-byte items up to 16 (PoD's carry test `tpov_00aa:2dd0`
refuses a 17th unless it stacks); AUTO-AMMO arrows 0x1E, bolts 0x0C and type 0x4A (slot 12 too; a bolt: ITEM0 template 46, words 0x0C (the bolt's) and
0x4C, two to a bundle), darts 5. GBC has no PoD level-up fix of
its own (as for Curse and SotSB). PoD's REST re-memorising and its FIX are PoD's own camp (`qol-plan.md`;
`tpov_00ec:186d`; FIX `PodCampFix` through the shell's `ShellFix` since s198), not options and not party tools.

## 6. Load Saved Game > SECRET: a Silver Blades party

Load Saved Game asks POOLS / SECRET / EXIT (`tpov_006e:20a3`): POOLS sets DS:AE83 = 1 and the directory DS:93D4,
SECRET DS:AE83 = 0 and DS:92D4 (`:2110`). From a SotSB `SAVGAMx.DAT` the load seeks to byte 0x1414 (`:2421`) and
reads only the member count and the eight string[40] stems (`:242d`–`:245e`: SotSB's globals, position and modes are
not read), then imports each member by section 2's branch and frees, without joining, one whose record is then an NPC
(0x147 at 0x80 or above; `:25a3`–`:268b`). A count above 8 would read stems past the 0x148-byte buffer (machine artifact, s193: not
followed). Port: `PodSotsbImport.LoadDrops`, the manager's `PodSotsbTransfer.FromSotsbSaveGame` (SotSB's shipped slot
A: six members, `PodCharacterTests`). The game state after such a load (read s215 W3 from `tpov_006e:2352`–`:2818`):
the global area is kept from the start menu except byte 0x1F (the party size), set to 0 (`:24bd`) and counted up by each
join; DS:8811 := 0, DS:8810 := 1; current := the list head (`:275a`); the map and wall-set reloads (`:2768`–`:27b4`)
are skipped; the borders are reloaded only when global byte 0x39 differs from its value before the load (`:27b8`,
never for Secret, which reads no globals); the text window cleared (`:2813`) and DS:880C := 0. `PodSecretLoad.Load`
does the same; Begin then starts a new game with the party (DS:8811 = 0). Not yet confirmed in DOSBox-X.

## 7. The recalculations

Ported whole in `PodRecalc` (Core), on a record and its item and effect lists (the import's `PodImportedCharacter`
and the VM's `EclCharacter` share it); the tables are the program's DS with the `ITEMS` file (2048 bytes) at DS:94D6
(`PodProgram.Recalc` / `RecalcFor` from a game folder or a module).

**From a module** (s176): `rules/recalc.json` (profile `pod-1.10`, `PodRecalcRules.Cells`, written by the import) holds
the program's bytes in the routines' reach that no rules file owns: DS:652A (spell 1's entry) to DS:80A4 (past the race
level limits DS:7CDE + race 127 × 7 + class 6, which the training's can-train test reads; the last save row ends at
DS:7CDE), among them the name levels DS:6DC9, the thief tables (a signed race reaches DS:6A74, a Dexterity of 255
DS:7376), the hit dice and the Constitution table; and the item table's tail DS:9CD6..A4D6 (an item type above 0x7F
reads past ITEMS; v1.10's image ends before it, so no run). `PodRecalcRules.Segment` rebuilds the segment from the
rules files (`PodFight.DataSegment`), those cells, `itemTypes.json`'s seven class bits (DS:6DB2) and the ITEMS bytes at
DS:94D6; `PodProgram.RecalcFor(content)`, `TrainingFor(content)` and `SegmentFor(content)` serve a folder or a module.
Confirmed equal to the folder's segment over the whole reach and in the training's thresholds and can-train answers
(`PodRecalcModuleTests`). A module imported before s176 reads 0 at those cells.

**Wired** (s176): the game load (section 3: save A's records come out as saved but for 0x1FA, which gains the
readied weapon's ITEMS +11 as in the program's own load, `PodPartyToolsScreenTests`), ADDNPC (section 3b); seams set
by hosts not built yet: the effect engine
(`EffectHandlers.PodRecalcs`: the handlers' calls out to `tpov_00ec:0ebf`, `tpov_0102:02f5`, the heal `tpov_00e2:212c`
(record, amount, flag: the call sites push the record, the amount, the flag), `tpov_0102:1276`, `tpov_0102:12d1`
(`PodTrainingRules`); the removal `tpov_00e2:0104`'s ability reruns are PoD's there, not Curse's; `PodRecalc.Undo`'s
handler call `tpov_00e2:00bd(id, creature, node, 1)` goes to PoD's handler table through `UndoHandler`), Create's
rules (`PodCreationRecalcs`: `tpov_0102:0970`, `:0738`, `:0594`, `:02f5`, and the stat pass after the starting items
`tpov_0075:5478`, which is that routine's one stat caller), the party tools (section 5) and the character manager's
SotSB → PoD move (CLI and Client). A host holding a fresh copy of a record runs the stat pass before the class pass
(`PodRecalc.ClassWithSlots`): the program keeps the equipment slots in the record (0x1AB + 4k), a copy loses them.
Not wired (no host yet): the after-combat, combat, attack, temple, View and carry-test callers. **Confirmed:** `tools/scripts/pod_recalc_oracle.py` runs each
routine under unicorn on made-up records (600 ability cases over the six modes, 300 each of stat, class, stat + class,
heal and Restoration; effects 0x26, 0x71, 0x0C, 0x0E, 0x44, 0x3E, 0x27, 0x2A, 0x4A seeded, item-table entries poked):
2,093 equal, the other 7 the divide by zero below (`PodRecalcTests`, fixture `pod/program-v1.10/recalc.json.gz`, which
holds the DS). The SotSB import's 600 and the save branch's 300 cases equal the program with the three computed
rather than replayed (the oracle's scripted HP drop applied alike; stale-tail cases whose lost effects are ones the
recalculations read are counted, not compared).

- **Abilities `tpov_00e2:186e(record, mode)`** (Curse's `tpov_00e3:18d9`, SotSB's `tpov_0145:16c0`). The current value
  starts from the permanent 0x10 + 2·mode (exceptional 0x1D). Mode 0, Strength: readied magic items (+0x3E above 0x80)
  of kind 3 (18/00) or 5 (18 + power +0x3D; 18/00 at power 0), then effects 0x26 (its code +3: `:1697` decodes below
  0x66 as 18/(code − 1), else code − 100; added to a Strength up to 18 with exceptional below 100, the excess over 18 in
  tens of exceptional Strength for a fighter, paladin or ranger level 0x153..0x155, else 18), 0x71 and 0x0C (the code),
  the best kept (`:172f`); into 0x11 / 0x1C. No item raises another ability in PoD (SotSB's kinds 2, 6, 8, 10, 12, 13
  are gone). Mode 4, the HP recount: 0xB2 = the rolled 0x17C + the bonus `:177c` summed in a byte over each class's old
  level 0x158 + i and current level 0x151 + i (capped at the name level DS:6DC9; a human's only above 0x139; a level
  at or above the name level counts name − 1; the ranger one more; fighter, paladin, ranger: Con 15..19 → Con − 14,
  20 → 5, 21..23 → 6, 24..25 → 7 a level; the rest 15 → 1, 16 and above → 2), divided by the count of current levels;
  0x1FC follows the change (floor 0); 0x19 := the permanent 0x18 (no item part); effect 0x3E removed below 20
  (`tpov_00e2:0104`, whose undo `:00bd` runs through the handler table DS:A7E6 when the node's byte 4 is set: the
  host's, `PodRecalc.Undo`) or appended at 20 and above (`:13e5`: 0x3E, 60, 255, removal on). The program appends one
  each call (original bug, fixed: `original-bugs.md`; `FaithfulConEffect` for the oracle). With no current level the
  program divides by zero (`:1b2a`): a run-time error on a record no game makes (the import oracle's 24 faults are
  short `.WHO` files); rule (b): the port leaves the record. Mode 5: Charisma 0x1B = 0x1A + effect 0x0E's +3. Modes 1,
  2: 0x13 / 0x15 = the permanent, 3 under effect 0x44. Mode 3 stores nothing.
- **Stat `tpov_00ec:0ebf(record)`** (Curse's `tpov_00ed:0c20`, SotSB's `tpov_0151:2141`): the 13 equipment slots
  0x1AB + 4k rebuilt (table slot 0..8, ring slot 9 into the first free of slots 9 / 10, type 0x1E → 11, 0x0C or 0x4A →
  12; the port keeps them in `PodRecalc.Equipment`, the record's far pointers zeroed); item count 0x1A6, hands 0x1DF,
  weight word 0x1E1 (+ the money words 0x14B..0x150), DS:8514 the readied weight; dice 0x1F6..0x1FB from 0x16A..0x16F;
  AC 0x1F2 from 0x170, movement 0x1FD from 0x137, THAC0 0x1F1 from 0xAC. Without a weapon the Strength bonuses
  `:167a` / `:1712` (no strength flag, unlike SotSB's 0x12A); the weapon `:0029` (table flags +14: 2 Dexterity missile
  `:1560`, 4 Strength, above 0x7F the bolt's plus, 1 the arrow's; + 1 to-hit only for an elf, race 0, with types
  0x12, 0x13, 0x16..0x1A); per readied item the armour's movement `:0226` and AC part `:02ae` (six parts: Dexterity
  `:14de`, shield, other items, ring, slot 7 (its plus, the last wins), armour; a positive plus on body armour drops
  the positive ring and slot-7 parts). The movement `:12e6`: the base, `:0226` again, the encumbrance cap `:03e2` (the
  allowance `:178d` = Curse's by the strength code `:15e2`), effects 0x27 (×2), 0x2A (/2), 0x4A (×2); DS:A7D4 = that,
  on the party side (0x1EF = 0) plus the signed global byte 0x1B (DS:87F8's area), at least 1, doubled in a byte;
  0x1FD = that byte / 2. AC 0x1F2 = the six parts (armour at least the base), rear AC 0x1F3 = armour + other + ring +
  slot 7 − 2. No attack level (SotSB's 0xE6). Strength above 25 or exceptional above 100 returns `:15e2`'s
  uninitialised local (read s176: no branch sets it), the byte the caller's frame left there (rule (b): code 0).
- **Class `tpov_0102:02f5(record)`** (Curse's `tpov_00fe:03c6`, SotSB's `tpov_0164:0366`): per class the level
  `tpov_0102:1276` (the current one, or the old one when higher while `:0c12` says a dual class's old classes are
  active); THAC0 base 0xAC = the highest DS:6D18 + class × 0x16 + level (capped 21); 0x138 raised to each level (never
  lowered); the attack rate 0x168 (fighter and paladin above 6 → 3, above 12 → 4; ranger above 7 / 14). The slots
  `:0000`: 0x17D..0x197 cleared; cleric `:0594` (DS:71D4 + level × 9, Wisdom bonuses 13..18, slots 6 / 7 cleared below
  Wisdom 17 / 18); paladin above 8 cleric slots 1..4 + DS:755B; ranger above 7 druid 1..3 and magic-user 1..2 +
  DS:7688; magic-user slots 1..9 + DS:77B5 and the Intelligence limits `:06d7` (slots 6..9 below 12, 14, 16, 18);
  after the cleric, paladin and ranger the spells of the table DS:651A whose level has a slot become known (0xB2 +
  id); a readied item with +0x3E = 0x81 doubles magic-user slot 5. The saves `:0738`: 20 lowered to DS:79FA + class ×
  0x69 + level × 5 + save (capped 21); the first save, after each class with a level, + the Constitution bonus when a
  readied magic item of kind 6 is carried and + 1..4 at Con 19..25 (both per class, as the program). The thief skills
  `:0970` when 0x157 is set (DS:6DDB + level × 8, the race's signed DS:6E73 + race × 8, a larger negative giving 0;
  skills 1..5 + DS:6E76 + Dex × 5). The usability 0x17B (DS:6DB2 per current class and old class below 0x138); the
  equipment slots' items the mask does not allow (+13 of the table) and not cursed (+0x36) unreadied. With the dual
  class's old classes active the attack rate again from the old levels and the thief skills for an old thief level.
- **Heal `tpov_00e2:212c(record, amount, flag)`** (SotSB's `tpov_0145:21bf` on PoD's offsets): statuses 0, 1, 4, 5 (the
  set CS:210C = 0x33); with the flag only below 0xB2; 0x1FC + amount (a byte), at most 0xB2; out of play dying (5) →
  unconscious (4), and unconscious outside a fight (DS:880C ≠ 5) → status 0, in play 1. `PodRecalc.Heal`.

Callers in the program (retrore `callers`; each caller's routine and its Curse partner from the ledger):
- Abilities, 17: the import `tpov_006e:10ba` (`:14d9`, `:1511` mode 4, `:1a5f` mode 0); the effect removal
  `tpov_00e2:0104` (`:022b`, `:0244`); the temple cures `tpov_004c:00c4` / `:0199` (Curse `tpov_0042:0322` /
  `:043b`) and `tpov_004c:0921` (no partner); the item routine `tpov_00aa:1675` (Curse `tpov_00af:1b04`); spell routines
  `tpov_00bb:219d`, `:2b20`, `:2c67`, `:3336`, `:3c06`, `:41d1` (Curse spells 13, 35, 43, 59, Raise Dead).
- Stat, 21: the import tail `tpov_006e:1a51`; ECL ADDNPC `tpov_0040:1c1b` (Curse `tpov_003c:2dca`) and another opcode
  handler `tpov_0040:2066`; after combat `tpov_004f:145f`, `tpov_0052:035e`; combat `tpov_005f:086f`, `tpov_0062:14e5`
  (×4), `tpov_0065:0f66`, attacks `tpov_00a1:1403`, `:18b9`; effect handlers `tpov_007c:068b` (23), `:0a11` (30); View's
  Items page `tpov_00aa:1067`, the carry test `tpov_00aa:2dd0`, `tpov_00aa:0791` (no partner); the start-menu unit's
  `tpov_0075:5478` (the starting items, lane M's `PodCharacterCreation.GiveItems`: the stat pass after them); `tpov_00b5:165b` (outside a known routine); `tpov_00bb:5bc7` (no partner).
- Class, 4: the import tail `tpov_006e:1a6a`; the join `tpov_006e:1fce` (an NPC); training `tpov_0075:4d07`;
  Restoration `tpov_00bb:5087`.
- Heal, 14: the temple cures `tpov_004c:0199` (×4); camp FIX's hand-out `tpov_006b:1f85`; effect handler 62
  `tpov_007c:161f`; the rest `tpov_00b2:0705`; spell routines `tpov_00bb:1dd6` (spell 3), `:2d20`, `:3bbc` (58), `:3ced`
  (62), `:40a2` (effect handler 50), `:4df8`, `:4e3d`.

## 8. Restoration (spell 102), `tpov_00bb:4eb8`

PoD's Restoration is `tpov_00bb:4eb8` (spell 102, cleric level 7: its name and the table entry DS:651A + 102·16; it
has no direct caller: `tpov_00bb:6dfb` fills the spell routines' table DS:AB3E + 4·id with their overlay thunks
(entry 102 = root:0d97 → `:4eb8`, written at `:7341` to DS:ACD6), which the cast `tpov_00bb:121c` calls indexed
(`:133c`); the temple `tpov_004c:05a9` (`:0624`) and `:0921` (`:0ac2`) and the camp's `tpov_006b:20c8` (`:2114`) call
entry 102 directly), on the target DS:AD3B; PoD's own drain bookkeeping: the levels before the drain at
0x15F + class, the maximum HP before it at 0x17A, the experience before it at the long 0x176 (Curse's single drain
byte 0xE7 is gone). One call: the drained classes (0x15F + k ≠ 0) counted and the levels lost (0x15F + k − 0x151 + k
where below) summed in a byte; of the classes below their old level the one whose next level needs the least
experience (`tpov_0102:12d1`; a tie goes to the later class) is picked. While 0xB2 is below 0x17A the share (0x17A −
0xB2) / levels lost goes to 0x1FC and 0xB2, and less the Constitution part (`tpov_00ec:3d89`, `PodModify.ConAdjust`; for Con 0..2 and 20 and
above `:3d89`'s uninitialised local (read s176: no branch sets it), rule (b): 0) divided by the drained classes (signed; only below the name level) to
the rolled 0x17C. The level + 1, the class recalculation; the experience := the class's threshold, or with one level
lost the old 0x176 when higher. Last 0x1EC := the can-train test `tpov_00ec:38fa`, also when nothing was drained.
0x15F..0x165 are never lowered, so the spell stops once every class is back. More than 255 levels lost would wrap the
byte to 0 and divide by zero (rule (b): nothing). Port `PodRestoration`; **confirmed** on 300 oracle cases (the
oracle's `restore` mode, Constitution 3..19). Used by FIX DRAIN (section 5). The drain itself (Energy Drain 103 and the
level-drain handlers) is lane F's (`PodEffects.Drain.cs`); its calls out to the experience `tpov_0102:12d1` and the
class pass are wired (section 7), `tpov_00aa:36ba`'s lowering is `PodTraining.HitPointsLower` (`PodHpDrainTests`, 600 cases), wired at `EffectHandlers.PodWireLevelDrain`.
