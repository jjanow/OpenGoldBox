# Module format

The contract between the importer, the engine and (later) the editor. A **module** is everything the engine needs to
play one game or one community adventure: maps, scripts, art, records, text and the rule tables. The engine never reads
the original containers (DAX, HLIB, FRUA design folders). Only `GoldBox.Importer` reads them.

Inputs:
- PoR: the `docs/re/*-format.md` specs.
- The three late-engine surveys, section "implications" of each:
  - `docs/re/survey-dqk.md` section 9 (Dark Queen of Krynn);
  - `docs/re/survey-pod.md` section 8 (Pools of Darkness);
  - `docs/re/survey-frua.md` section 9 (Unlimited Adventures).
- `docs/re/survey-sotsb.md` (Silver Blades): dates each ECL change between PoR and PoD (its section 8).

The format must hold all four without loss. "Without loss" means the importer can write the original bytes of every
raw resource back out, so they can be compared against the source and against saves.

Status: format 0.x, implemented for PoR: `src/GoldBox.Data/Module/` reads modules, `goldbox-import por` writes
everything the engine and the Client read (scripts, areas, maps, records, item types, the program's tables and texts,
the DOS art, the overland, the shipped saves as engine saves (section 15); with `--amiga`, the Amiga art overlay), and the
Client plays PoR from a module with no game folder (`--module DIR`; `--game DIR` imports into a cache first). Curse's
import has its first part (section 16.1). `[?]` marks choices still open. Section 17 lists what is built.

## 1. Principles

1. **Original ids are kept.** Scripts, maps, monsters, items, pictures and wall sets keep the number the original
   used. Saves and ECL then stay valid without translation tables.
2. **Raw next to decoded.** A record whose layout is not fully known is stored as its raw bytes plus the fields we
   have decoded. The engine uses the decoded fields. The raw bytes keep round trips exact and let a later decode
   fill in more fields without re-importing. (Format 0.x: for PoR records raw is authoritative and the engine uses
   it; see section 11.)
3. **The engine is generic; per-game behaviour is named.** A module names a **rules profile** and a **VM profile**.
   Both are code and tables in the engine (public). Numbers read from the player's program (combat tables, spell data,
   program strings) are game data: the importer writes them into the module's `rules/` and `text/` folders, never into
   the engine source.
4. **Modules layer.** A module may depend on others. A resource is found by its key in the module itself first, then
   in its dependencies, in the order they are listed. This is FRUA's "design file first, then the engine library"
   rule, and it also covers sequels and community add-ons on top of an imported game.
5. **No platform formats inside.** Art becomes indexed PNG plus JSON metadata. Text becomes UTF-8 JSON. Scripts are
   the exception: ECL is kept as bytecode, because the VM runs it as-is.
6. **Versioned.** Every module states `formatVersion`. The engine refuses a newer major version and migrates older
   ones.

## 2. Resource keys

Every resource is addressed by **(kind, bank, id)**.

- `kind`: `script`, `map`, `area`, `wallset`, `picture`, `sprite`, `icon`, `backdrop`, `combatGround`, `tile`, `monster`,
  `itemList`, `treasureList`, `effectList`, `itemTemplate`, `font`, `sound`, `music`, `events`, `textPool`.
  `treasureList` is PoR's placed treasure (`ITEM<d>`): its ids collide with the monster item lists (section 16).
- `bank`: a namespace for ids the original reuses. PoR picks `WALLDEF<d>`, `8X8D<d>`, `MON<d>CHA/ITM/SPC` and
  `ITEM<d>` by the disk digit, and the same id means different data on different disks. For those kinds the bank is the
  disk number. Scripts and maps have ids that are unique over all disks, so they use bank 0. Bank 0 is the default
  everywhere. DQK, PoD and FRUA have no disk files, so they use bank 0 throughout. Curse and SotSB keep disk files
  (SotSB: `ECL`, `GEO`, `WALLDEF`, `8X8D`, `ITEM` on 3 disks; `MON1` only) with script and map ids unique over the
  disks, so PoR's bank rules apply to them. One difference: SotSB's script loader retries a missing block instead of
  failing (survey-sotsb section 3.1).
- `id`: the original number.

The VM profile says, per kind, whether lookups go through the bank. For PoR, the current bank is VM $6E12 (DS:5376,
the disk byte). In paths a key is written `<kind>/<bank>/<id>`, e.g. `wallsets/3/0.json`, `monsters/2/41.json`.

The PoR script's disk is still needed: $6E12 is VM state that scripts read and write. The importer records each
script's and each map's disk as `meta.disk` in its JSON. The key stays bank 0, but the `ecl-por-1.3` profile checks
`meta.disk` against the current disk: the program opens `ECL<d>`/`GEO<d>` of the current disk and fails when the block
is not there, and the module must fail the same way (a lookup that ignored the disk would succeed where the original
stops). A resource without `meta.disk` (a hand-made module) is found on any disk.

## 3. Layout

```
module.json                    manifest (section 4)
areas/<id>.json                what an area is: view kind, script or events, maps, entry points (section 6)
maps/<bank>/<id>.json          one grid: size, edge rule, named layers (section 7)
scripts/<bank>/<id>.ecl        ECL bytecode exactly as the VM loads it (section 8)
scripts/<bank>/<id>.json       sidecar: original prefix bytes, disk, source block
events/<area>.json             typed events, FRUA style (section 9)
art/<variant>/<container>/<bank>/<id>.json (+ .png)  indexed images or raw data blocks (section 10)
records/monsters/<bank>/<id>.json      creature records (section 11)
records/itemLists/<bank>/<id>.json     monster inventories
records/treasureLists/<bank>/<id>.json placed treasure (PoR ITEM<d>)
records/effectLists/<bank>/<id>.json
records/itemTemplates.json, records/itemTypes.json
rules/program.json             the program's data segment and table offsets (section 12)
rules/overland.json            the overland tile map and special locations (sections 6, 12)
text/<lang>.json               program and module text by key (section 13)
audio/dos/pcsound.json         the program's PC-speaker / Tandy sound driver data (section 10a; optional)
audio/dos/music.json           SotSB's title music: song file and music-driver data (section 10a; optional)
audio/dos/dqkSound.json        Dark Queen's sound: song table, files per device, effects; the files in audio/dos/ail/ (section 10a; dqk)
audio/amiga/sound.json         the Amiga version's music and effect players' data (section 10a; with the Amiga overlay)
audio/amiga/cotab-sound.json   Curse's Amiga sound: samples, song library, waveforms, periods (section 10a; cotab --amiga)
audio/amiga/sotsb-sound.json   SotSB's Amiga sound: Curse's player's data, SECRET.MX's tracks and instruments (section 10a; sotsb --amiga)
audio/amiga/cok-sound.json     Champions of Krynn's Amiga sound: samples, envelopes, instruments, the song (sound.md section 14; cok --amiga)
transfer.json                  what characters bring in and take out (section 14)
saves/                         shipped saves / premade characters (optional; section 15; PoR: engine saves a.json, j.json)
```

A module is a directory, or the same tree in a zip. File names are lower case, and ids are decimal with no padding.

## 4. Manifest (`module.json`)

```json
{
  "formatVersion": "0.2",
  "id": "por",
  "title": "Pool of Radiance",
  "version": "1.3.0",
  "kind": "game",
  "game": "por",
  "rules": "por-1.3",
  "vm": "ecl-por-1.3",
  "start": { "area": 0, "map": 0, "x": 0, "y": 0, "facing": 0 },
  "dependsOn": [],
  "art": { "variants": ["dos", "amiga"], "defaults": { "picture": "amiga", "portrait": "amiga", "wall": "amiga", … } },
  "features": {
    "campFix": true, "restMemorizes": true,
    "difficulty": { "allowed": true, "default": "veteran" },
    "saveAnywhere": true, "automap": true, "automapEverywhere": true, "weaponSets": true, "characterImport": true
  },
  "source": {
    "importer": "GoldBox.Importer 0.1",
    "game": "por", "platform": "dos", "release": "1.3",
    "inputs": [ { "file": "GAME.OVR", "sha256": "…" } ]
  },
  "credits": "", "license": ""
}
```

- `kind`: `game` (imported original), `base` (shared library, e.g. `frua-base` built from the FRUA install), `design`
  (a FRUA or community adventure), `addon`.
- `game` (importer 0.7.46): the Gold Box game whose engine the module plays by (`por`, `cotab`; the engine's game
  profiles, `GameProfiles`, docs/multi-game.md). A module without it (an older import) is PoR's. The manifest is
  outside the content hash (section 15), so the field changed no save's hash. `source.release` is the release START.EXE's
  hash names (`1.3`), absent for a release the engine does not know; it never refuses an import.
- `rules` and `vm` name profiles that ship with the engine. `vm` is absent for event-only modules (FRUA designs).
  **No `vm` means no ECL VM**. The VM a module runs under is the first `vm` in lookup order: the
  module's own, else its dependencies' (so an add-on with no `vm` runs under the game it extends). When no module in
  the chain names one, the module has no VM: it may hold events, art and records, but no scripts are run. Opening such
  a module as PoR content (`GameModule`) fails with `ModuleHasNoVmException`, since PoR's areas are ECL scripts. An
  unknown name fails too (`UnknownEclProfileException`). There is no silent default.
- `dependsOn`: `[{ "id": "frua-base", "version": ">=1.2" }]`. Resolution order is the list order, after the module
  itself.
- `features` (format 0.2, s205; `ModuleFeatures`): which of the 1992 shell's standard features the module allows
  (docs/reference-experience.md; they are standard in every module, a module may forbid one). The importer writes no
  block, so an imported Gold Box game allows everything. Absent block or absent field = allowed; unknown fields are
  ignored (forward compatible, so the block stays inside format 0.x).

  | Field | Type | Default | Forbidden means |
  |---|---|---|---|
  | `campFix` | bool | true | No FIX on the camp menu. |
  | `restMemorizes` | bool | true | A cast spell's slot is emptied; Memorize is needed again. |
  | `difficulty.allowed` | bool | true | No LEVEL in camp Alter; the module plays at `difficulty.default`. |
  | `difficulty.default` | `novice` / `squire` / `veteran` / `adept` / `champion` | `veteran` | The level of a new game. |
  | `saveAnywhere` | bool | true | No SAVE on the adventure menu (nor the save key): save in camp (and where the module's scripts offer it). |
  | `automap` | bool | true | No automap recording or screen (notes in a save are kept). |
  | `automapEverywhere` | bool | true | The automap obeys the scripts' "no area map here" cell ($49FB). |
  | `weaponSets` | bool | true | No FIRE / set swap in fights. |
  | `characterImport` | bool | true | ADD offers the game's own roster and the character manager's characters of the same game only: no other game's roster, no character brought from another game (user, s206). |

  **Chain:** a feature is allowed only if no module in the `dependsOn` chain forbids it (an add-on can tighten what its
  base allows, never loosen it). `difficulty.default` is the main module's, else the first dependency's in lookup
  order that sets a known word, else `veteran`. The engine resolves it once at open (`GameModule.Features`). Cheats and
  the player's preferences are not in the block: they belong to the player, and a module may not forbid cheats (the
  engine is open source, so it could not be enforced; user, s206). The Client leaves a forbidden feature's menu entry out.
- `source` records the files the import read, by hash. This is enough to say "re-import needed" when the importer
  changes, and it ties bug reports to a release.
- `start`: for imported games, the new-game position. **PoR (`docs/re/start-menu.md` section 1):** the program's
  start-up and party menu fix it (ECL3 block 0 at 15,1 facing west, VM zeroed, then that script's init and entry), so
  the engine's PoR start (`PorGame.NewGame`) does not read `start`; the importer's value stays informational. Other
  games' start-up sequences are not read yet `[?]`.

## 5. Profiles (in the engine, not in the module)

### 5.1 VM profile

One per ECL dialect. All of these differ between PoR, PoD and DQK (surveys). Silver Blades (SotSB,
`docs/re/survey-sotsb.md`) sits between PoR and PoD; its column shows which changes are older than PoD:

| Field | PoR v1.3 | SotSB v1.30 | PoD | DQK |
|---|---|---|---|---|
| Script load address, prefix bytes dropped, size cap | $9900, 2, 7,680 | $8000, 2, 7,680 | $8000, 2, 7,680 | $8000, 0, 12,003 |
| Memory map: regions, cell width, saved or not | 4 regions, 16-bit cells + byte script area | PoR's 4 regions moved: $4B00, $7C00, $7A00, script $8000 | 1 KB byte globals, 510-byte character window at $0401 | game block $0001–$0400, character window $0401–$0800 |
| Operand width rule | from the address region | from the address region | from the operand type | from the operand type |
| Special cells (live engine state: x, y, facing, …) | `ecl-format.md` "Special addresses" | PoR's addresses; $C04D raw outdoors, $4BEA facing, $4BE6 mode switch (survey section 3.3) | survey section 3.3 | survey section 3 |
| Unmapped read | stack residue | stack residue | 0 | 0 |
| Opcode table: handler per number, operand counts, variadic count position | 0x00–0x3D | 0x00–0x41 without 1F; 3C a stub | 0x00–0x41 (66) | 0x00–0x41 |
| IF-skip table | PoR's own, with its six mis-skips | separate; mis-skips 15, 25, 26, 2B, 34, 36 | separate; 15, 25, 26, 27, 2B, 31, 34, 36 | correct skips |
| RETURN on an empty stack | falls through | exits | exits | exits |
| CALL and PROGRAM id maps | PoR | raw ids like PoR's, other values; PROGRAM 0, 9 | PoD (small ids) | DQK |
| Character view (script field → record field, write whitelist) | $6B00 redirections | redirections at $7C00 into the 439-byte record | raw record window | 58 translated fields |
| Script bytes saved with the game | yes | no (reload by id, $4BF2) | no (reload by id) | no |
| Banked kinds | wallset, monster, itemList, treasureList, effectList (by disk); script and map ids checked against the disk (section 2) | wallset, tile, treasureList by disk (3 disks); script and map ids checked against the disk, as PoR; monsters fixed bank 1 (`MON1`; item and effect lists presumably too `[?]`) | none | none |

Dating (SotSB survey section 8, with a quick Curse check): the script base $8000, the moved regions, CLOCK's second operand,
opcodes 3E–40 and RETURN-exits come from **Curse**; ADD EP (41), the 0x3C stub and reload-by-id saves from **SotSB**;
the byte globals with type-driven width, unmapped = 0, the record window, small CALL ids, the journal opcode and the
encounter opcodes turned into UI primitives (0C, 1D, 21, 22, 23, 27, 29, 2C, 31, 37) from **PoD**; correct IF-skips
from **DQK**. A SotSB profile is therefore PoR's VM with other bases and tables. Its layout, regions, disk cell,
tables, width rule and unmapped read fit `EclProfile` as it is; it needs an exit member in `EclReturnOnEmptyStack`, a
character view other than `Por6B00Redirection` (which hard-codes PoR's base and record offsets; SotSB needs the
redirection list as data or a second view kind) and its own `EclHandlerSet` (survey section 9).

The profile is C# (handlers) plus data in `src/GoldBox.Core/Ecl/Profiles/`. It is ours, written from the specs, and it
holds no game data. The module format only names the profile.

Built: `EclProfile` holds the table's rows as fields, and `EclProfiles` resolves the manifest's `vm` to one.
`ecl-por-1.3` (`EclProfiles.Por13`): its values are the constants the VM was written with, and a test checks that they
match. The PoD and DQK columns above stay documentation until those VMs are built. Row by row:

- Load address, prefix, size cap: `ScriptBase`, `ScriptPrefix`, `ScriptAreaSize` (plus `VectorCount`, `InitVector`).
- Memory map: `Regions` (start, end, cell width, saved). The reader and writer that use them are code in `EclMemory`.
- Operand width: `OperandWidth` (`FromAddressRegion`).
- Unmapped read: `UnmappedRead` (`StackResidue`). The value used stays in `EclVmPolicy.UndefinedValue`.
- Special cells: code in `EclMemory` (reader and writer); `DiskCell` names $6E12.
- Opcode table: `Opcodes` (`EclOpcodeTable`: rows with operand counts and the variadic count position). The handlers
  are code: `Handlers` names the set (`Por13` = `EclVm.Execute`).
- IF-skip table: `Opcodes.SkipCount`; `Opcodes.MisSkips` lists PoR's six (0C, 15, 25, 26, 2B, 36).
- RETURN on an empty stack: `ReturnOnEmptyStack` (`FallsThrough`).
- CALL and PROGRAM ids: `CallIds`, `ProgramIds` (id → what it does) and `ProgramIdsThatExit` (9). The effects are
  code in the hosts (`EncounterHost`, the Client's player).
- Character view: `CharacterView` (`Por6B00Redirection`). The redirection list is code in `EclMemory`.
- Script bytes saved: `ScriptBytesSaved`.
- Banked kinds: `BankedKinds` and `DiskCheckedKinds` (kind names from section 2). `GameModule` reads both: a
  monster or treasure-list lookup uses the disk as its bank only when the profile banks the kind, and a script or map
  is checked against `meta.disk` only when the profile checks the kind. A monster's item and effect lists are found
  through the keys in its document, which carry their bank. `wallset` is banked by the container's disk digit in the
  art path (`art/dos/walldef/<d>/…`, section 10), not through a resource key.

The VM reads the layout, the regions, the opcode and IF-skip tables, the PROGRAM exit ids, the fixed cells
(`EclProfile.Cells`: old script id, view flag, map id, wall flags, party size, SURPRISE result, the script init's
writes and clears, the character-view base) and the record size from the profile. The other fields name code: the
handler set picks the branches in `EclVm` / `EclMemory` where a dialect's handler differs. The profile hangs off
`EclMemory` (`new EclMemory(policy, profile)`; `EclVm.Profile` is the memory's). Both default to `ecl-por-1.3`, so
callers that name none run PoR. `IGameContent.VmProfile` gives the content's profile: a DOS folder is `ecl-por-1.3`, and a
module is its `vm` (section 4: its own or a dependency's; none fails with `ModuleHasNoVmException`). An unknown name
fails when the module is opened (`UnknownEclProfileException`).

Built: `ecl-sotsb-1.3` (`EclProfiles.Sotsb13`), the SotSB column as data. It adds
`EclReturnOnEmptyStack.Exits`, `EclCharacterView.Sotsb7C00Redirection` and `EclHandlerSet.Sotsb` and
`ProgramExitGuardCell` (SotSB's PROGRAM 9 exits only while $4C38 = 0; null for PoR; `EclVm` reads it). The
headless VM runs it (`survey-sotsb.md` section 10: the handlers, the $7C00 view, the special-cell changes); `GameModule` still
refuses it with `EclProfileNotRunnableException` (the Client reports it like an unknown profile), as the game host
around the VM (encounters, combat, rules) is PoR's. Its opcode table is `EclOpcodes.Sotsb`: PoR's rows with CLOCK's second
operand, 3E DUMP, 3F FINDSPECIAL, 40 DESTROYITEMS, 41 ADDEP, and no row for the 0x3C stub; the IF-skip counts are the
program's chain (mis-skips 15, 25, 26, 2B, 34, 36). `EclDecoder` and `EclAnalysis` take a profile (default PoR), and
`goldbox-tools ecl-check GAMEDIR --vm ecl-sotsb-1.3` and `tools/scripts/ecl.py … --vm sotsb` read a SotSB folder. The
new-game start (script 3 or 17) stays in `survey-sotsb.md`. Banked kinds: `wallset`, `tile`, `treasureList`; monsters
are always bank 1 (`MON1`) and the item and effect lists presumably too `[?]`, so they are not in the set.

Built: `ecl-cotab-1.3` (`EclProfiles.Cotab13`, `docs/re/cotab-ecl.md`), Curse of the Azure Bonds v1.2–v1.3. It
adds `EclCharacterView.Cotab7C00Redirection` and `EclHandlerSet.Cotab`: SotSB's memory map, PoR's special cells and
view case offsets into the 422-byte record, the $4BE6 mode switch, RETURN-exits, Curse's CALL ids and PROGRAM ids
0, 3, 8, 9 (3 and 9 exit, no guard), PROTECT as the copy-protection check (`IEclHost.CopyProtection`), 3E–40, the
script saved with the game, and PoR's banked kinds (`MON1`–`MON6`). Its table is `EclOpcodes.Cotab` (64 opcodes,
SotSB's IF-skip chain without 0x41). `ecl-check --vm ecl-cotab-1.3` and `ecl.py … --vm cotab` read a Curse folder;
the headless VM runs it; `GameModule` refuses it as it does SotSB's.

`EclVmPolicy` stays separate. It holds the `[?]` switches, which a test or a DOSBox check may change for one VM.
A profile is shared and fixed.

### 5.2 Rules profile

Names the rule code (combat, spells, levels, treasure, shop, temple, camp) and the shape of the tables it expects in
`rules/`. Profiles: `por-1.3` first, then one per game. `frua` covers FRUA designs. A community `goldbox-modern`
could reuse a profile's code with edited tables.

Built for PoR: `PorRulesProfiles` (`src/GoldBox.Data/Module/Por/PorRulesTables.cs`) resolves the manifest's
`rules` (unknown name: `UnknownRulesProfileException`, checked when the program tables are first read; no `rules`
means `por-1.3` `[?]`, as for `vm`). `por-1.3` lists the decoded tables it needs (section 12). The rule code stays Core's.

## 6. Areas (`areas/<id>.json`)

An area is what the party is "in": one script, or one event set, plus the maps it may show. The id is the script id
for ECL games (PoR: 0–29) and the area number for FRUA (1–40).

```json
{
  "id": 24,
  "views": [ "3d" ],
  "script": { "kind": "script", "bank": 0, "id": 24 },
  "maps": [ 14, 24, 26, 31 ],
  "noWrapOffMap": false,
  "notes": "maps includes the values of computed LOADFILES operands, found from the code before them"
}
```

- `views`: the views the area's script switches between: `3d` (grid maps), `overland-tiles` (PoR's wilderness: a tile
  table plus special locations; Gateway's six overland maps, script 21), `overland-picture` (DQK: a big picture plus script logic, no grid); empty for a
  script with no view of its own (PoR 19, the silver dragon lair). A list, not one value: PoR's wilderness scripts
  25–27 are both 3D lairs and the overland (`$49E6`), and 8 and 11 load map 0.
- `name`, `mapNames` and `overland.name` are optional: what the save list calls the place (`saves-qol.md` "Area
  names"; at most 19 characters there). `name` is the area's own name; `mapNames` (map id → name) names the maps it
  shows under another name (PoR 24: 31 WEALTHY AREA, 14, 26); `overland.name` names the place while the area shows
  the overland. The PoR files hold no area names, so the importer (from importer 0.7.45) writes our own short
  names (`PorAreaNames`, after `geo-format.md` "Maps and areas", Lee's chapter 6; not game text): each map by its GEO
  block, an area by the map of the same id (8 and 11: map 0, NEW PHLAN; 19: SILVER DRAGON LAIR), `mapNames` for every
  map in `maps` named otherwise, and WEST / CENTRAL / EAST WILDERNESS as `overland.name` of 25–27. The names are in
  `areas/`, so they count in the content hash (section 15).
- `script` xor `events` (section 9). A FRUA area has `events` and exactly one map. `maps` lists the maps the script is
  known to load. It is for tools and checks only; the script decides at run time. The PoR importer takes the immediate
  map operands of LOADFILES on code reachable from the vectors that name a GEO block on the script's own disk. For a
  computed operand (a cell; blocks 3, 5, 24) it adds the values the cell can hold there when the code just before the
  LOADFILES fixes them (`EclValueSets`: walking back over straight-line code with no entry point, jump target or
  GOSUB in between, through SAVE, ADD, SUB, AND, RANDOM and GETTABLE from a script table indexed by the facing), and
  accepts a GEO block on the script's disk or on a disk an immediate SAVE to $6E12 sets on the way (block 24 leaves
  for areas 14 and 26 that way). Result for v1.3: block 3 loads 3 and 5 (a facing table), block 5 loads 3–6
  (3 + Random(4)), block 24 loads 14, 24, 26 and 31 (a facing table). A computed operand that is not fixed this way is
  named in `notes` with `[?]`: block 5's LOADFILES at $9AD8 reads $6E82, which the code before it sets only behind
  IFs on the current map (3–6), so another map would read a stale value.
- `noWrapOffMap`: PoR returns 0 off the map while scripts 0 or 10 run (`geo-format.md` "Edges"). Fields like this
  are per-area flags taken from program rules, written by the importer. The engine reads the flag from the area
  (`IGameContent.NoWrapOffMap`); the folder source answers with the program's rule (scripts 0 and 10).
- FRUA area header fields go in `areas/<id>.json` under `frua`: entry points, wall/backdrop/combat-art ids, 8 zones
  (backdrop, combat art, rest encounter, text), step events, summoned monster, undead modifier, camp and treasure
  pictures, area-view flag. The raw 290-byte header is kept beside them (`raw`, base64).
- Overland (`overland-tiles`): the module's one overland table is `rules/overland.json` (not per area: PoR's three
  wilderness scripts share one table, so it is written once). An area that shows it says where its x = 0 sits: `"overland": { "column": 13 }`.

  ```json
  { "width": 44, "height": 36, "tiles": [ … width × height, row-major … ],
    "specialLocations": [ { "x": 0, "y": 0, "tile": 1 }, … ],
    "recovery": { "listA": [ … ], "listB": [ … ], "from": [ 16 colours ], "toA": [ 16 ], "toB": [ 16 ],
                  "first": { "x": 0, "y": 0 }, "last": { "x": 0, "y": 0 }, "pan": [ { "x": 0, "y": 0 }, … ],
                  "source": { "container": "START.EXE", "listA": …, "listB": …, "from": …, "toA": …, "toB": …,
                              "panX": …, "panY": … } },
    "source": { "container": "START.EXE", "tiles": 13896, "specialLocations": 3126 } }
  ```

  `recovery` (optional, importer 0.7.40): PoR's land recovery after Yarash (GAME.OVR 0x20D50, `geo-format.md` "The
  land recovers"): the tile lists A and B (sheet item numbers, bit 7 the high sheet), the colour maps `from` → `toA` /
  `toB` (16 EGA colours each), the view's top-left overland square before the frames (`first`) and after them (`last`),
  and one square per animated frame (`pan`; its length is the frame count). The engine runs the routine
  (`OverlandRecovery`, Core) on these tables; without them the recovery is skipped with a diagnostic (no recolour, no
  RandSeed draws), so a module imported before 0.7.40 should be imported again.

  Values are stored as the program holds them: `tiles` are 1-based tile numbers (the view draws value − 1), the
  special locations are in stored order (x and y over the whole table), and the rules key them by 1-based index.
  `source` gives the data-segment offsets read. The rule saying when each special location shows is rules-profile
  code (`OverlandMap.DrawnTile`, traced from GAME.OVR 0x2DE39; the VM cells' meanings `[?]`, `geo-format.md`).
  **As built for PoR:** the importer finds the tables through GAME.OVR's code (`PorOverland`: DS:3648, 44 × 36;
  DS:0C36, 9 × 6 bytes; the column table DS:3C76) and writes areas 25 / 26 / 27 with columns 0 / 13 / 26 (the
  program's view modes 2–4). The engine reads the map through `IGameContent.Overland()` and the column through
  `IGameContent.OverlandColumn(script)`; the combat arena's wilderness terrain comes from the overland's tiles, so an
  edited overland changes both. The Client draws the overland view and travels on it (`geo-format.md`
  "Overland view, move and entry"); the art is the module's `sqrpaci`, `bacpac` and `icon` (DOS or the Amiga overlay).

## 7. Maps (`maps/<bank>/<id>.json`)

```json
{
  "width": 16, "height": 16,
  "edges": "wrap",
  "layers": {
    "wallN": [ … w×h … ], "wallE": [ … ], "wallS": [ … ], "wallW": [ … ],
    "barrierN": [ … ], "barrierE": [ … ], "barrierS": [ … ], "barrierW": [ … ],
    "event": [ … ]
  },
  "raw": { "header": "AAQ=" },
  "meta": { "disk": 1 },
  "source": { "container": "GEO1.DAX", "block": 24 }
}
```

- Any size: DQK is up to 39 × 39, and FRUA areas are 11–50 per side with at most 576 cells. Each layer is a row-major
  array of `width × height` integers, x east and y south (`geo-format.md`).
- `edges`: `wrap` (PoR; DQK wraps at the map's own size, dqk-ecl.md section 5), `solid`, `none`.
- **Layers are named, and the rules profile interprets them.** Every square stores its own four faces, because PoR's
  one-way walls come from faces that disagree. PoR uses wall type and barrier per face, plus the event byte. FRUA uses
  `wallN..W` (graphic) and `doorN..W` (door kind: secret, locked, wizard-locked, key n, blocked, false), plus
  `eventSlot`, `backdrop` and `zone`. A layer the profile does not know is kept and ignored.
- `raw.header`: bytes before the planes that are not decoded. PoR has a 2-byte size word; DQK has 8 (height, width, 6 bytes `[?]`).
  DQK's barriers use one bit of each pair (1 = open).
- PoR layers hold the **stored** values (wall nibbles, the 2-bit barrier of every face, the event byte), not what
  the engine's accessors compute: a face with no wall reads as passable whatever its barrier bits say, and those bits
  are kept so the block rebuilds.
- `meta.disk` and `source`: section 2 (disk check) and the original block, as for scripts.
- Wall graphics are not named by the map. In PoR, the script loads wall sets into slots (LOADPIECES, $6E22–$6E26).
  In FRUA, the area header names them. The map only holds slot-relative wall types.

## 8. Scripts (`scripts/<bank>/<id>.ecl`)

- The bytes the VM loads at the profile's load address, with the container prefix removed (PoR: the 2-byte 0x1388;
  DQK: nothing; Curse, SotSB and PoD drop the same 2-byte prefix). The sidecar `.json` keeps the dropped prefix, the source container and block, and PoR's
  disk number: `{ "prefix": "iBM=", "meta": { "disk": 2 }, "source": { "container": "ECL2.DAX", "block": 20 } }`.
  These are enough to rebuild the original block byte for byte. The PoR engine source hands the VM the rebuilt
  block (prefix + bytecode), as the DAX reader does.
- The text inside a script (6-bit packed strings) stays in the bytecode. Translation works by override: `text/<lang>.json`
  may hold `script:<bank>.<id>@<address>` keys that the host prints instead of the decoded string `[?]`. This is not
  needed for parity.
- Self-modifying scripts are why PoR saves the script. A save records which module script it started from (section 15).
- A later readable module script (PLAN section 8) compiles to one of two targets: ECL for a VM profile, or typed events.
  It is not part of format 0.x.

### 8.1 Script patches (in the engine, not in the module)

The original scripts and maps have mistakes of their own: a dead end, a fight that counts as won when the party fled,
a treasure that comes back. `src/GoldBox.Data/Module/Patches/` holds one table for every game. An entry has an id, the
game and the releases it is meant for, the script or map number, a reason in our own words, and one or more edits
(address, old bytes, new bytes). An edit with no old bytes adds code in free room after the script's end.

- **Applied at load, not at import.** The module keeps the original bytes; `GameModule` hands the engine a repaired copy
  each time it loads a script or map. So a module imported by an older build is repaired too, the round trip compares
  originals, and the content hashes saves name don't change. `OriginalBlock` and `OriginalMapDocument` give the bytes as imported.
- A save that carries its script's bytes (Pool of Radiance, Curse) is repaired as it loads (`IGameContent.RepairSavedScript`);
  saves written from then on carry the repaired bytes. `matchesModule` in a save compares with the repaired copy.
- **All or nothing by the bytes:** an entry applies only when every old byte of all its edits is there. Else it does nothing.
- The import log names each entry that applies and each one that doesn't.
- A game folder read directly (the trace replays, the oracles) is never patched.
- An entry is a small edit of our own, never a later release's script. Each has a bytes-match test on the player's files,
  and a headless run without and with it where that is practical (`DqkScriptPatchTests`, `PorScriptPatchTests`).

## 9. Typed events (`events/<area>.json`)

For FRUA designs, and later for hand-made modules that don't want bytecode.

```json
{
  "slots": [
    { "slot": 1, "type": "text", "once": true, "chain": 0, "condition": { "kind": "always" },
      "fields": { "text": 12, "picture": 0 }, "raw": "base64 of the 20 bytes" }
  ],
  "text": { "12": "WELCOME TO …" }
}
```

- The head every event shares: type, run-once and chain bits, one condition from a closed list, and the next slot
  (survey-frua section 4.2). `fields` hold the decoded per-type values. `raw` holds the record exactly as stored.
- FRUA's numbering is part of the data: slots 1–100, text slots 1–400, done bits area × 100 + slot − 1. Imports keep
  it. `text` is the area's text pool, keyed by slot.
- **Engine services are event types**: shop, temple, training, tavern, inn, vault, combat setup, encounter menu.
  ECL hosts call the same services, so one Core implementation serves both. The event-type list and its JSON
  schemas are defined in phase 7, from `SCRIPT.GLB`'s field descriptions (bit position, range, choices). Those
  descriptions also drive the editor's forms.

## 10. Art (`art/<variant>/<kind>/<bank>/<id>.png` + `.json`)

- **As built for PoR DOS:** the folder is the DAX container's name without its disk digit, lower case, and the
  bank is the digit (`CPIC3.DAX` block 12 → `art/dos/cpic/3/12`; `DUNGCOM.DAX` → `art/dos/dungcom/0/…`). The
  `.json` sidecar (`ArtDocument`) holds per frame width, height, item count, x, y, the CGA map and, in an animation,
  the delay. `<id>.png` holds a frame's items stacked top to bottom (8-bit indexed, the 16 standard EGA colours as
  its palette); an animation has `<id>/<frame>.png`. A block that is not a picture keeps its bytes in `raw`
  (`WALLDEF<d>` wall-set records and the 8X8D1 font block 201). A block is written as a picture only when it encodes
  back to the same bytes. Engine side: `IGameContent.Picture(file, id)` / `ArtData(file, id)`. Kind names
  (`picture`, `sprite`, …) below are the long-term plan; the container names stand in for them in 0.x.
- **As built for PoD DOS (256 colours, `PodArtImport.Import(gameDir, moduleDir)`):** `art/dos/<container>/<bank>/<id>`
  split from the file name as for PoR (`PIC1` → `pic/1`, `8X8D0` → `8x8d/0`). PNG palettes have 256 entries: the block's own colours at their screen entries (6-bit v as `v << 2 | v >> 4`),
  the EGA colours at 0–15 outside the range, black elsewhere; pixels are screen indices. Sidecar: `format`
  (`vga-still`, `vga-animation`, `font`), `paletteRange`, `egaFallback` (EGA colour per owned colour), `paletteTail`
  (the bytes the loaders skip `[?]`); PIC/SPRIT also `delta: "xor"`, `baseFrame`, `loopFrame` and per frame `delay`,
  one PNG per stored frame (the base whole, the others XOR deltas). `8X8D0` 201 is the font (177 glyphs, 0/1).
  WALLDEF1 stays `raw`. Formats: docs/re/pod-art.md.
- **As built for the Dark Queen (`DqkArtImport`, docs/re/dqk-art.md section 6):** Pools' names and formats, with `transparent`, `cycles`
  (`from`, `to`, `rate` in 1/72 s, `down`), `paletteBits` 8, whole frames (no `delta`), and `vga-parts` for libraries of parts with
  their own size and place (`frames[].part`, `<id>/<part>.png`, `paletteSets`).
- **Indexed PNG, never flattened to RGB.** The palette stays the palette, so colour cycling and palette swaps keep
  working. 16-colour EGA art is a 16-entry PNG. A 256-colour picture carries the colours it owns, and the JSON says
  where they sit in the 256-entry screen palette.
- One file per frame: `<id>.png` for a single image, `<id>/<frame>.png` for frames and animations.
- Sidecar JSON:

```json
{ "transparent": 255, "hotspot": [0, 0], "paletteRange": [32, 63], "cycles": [ { "from": 40, "to": 47, "rate": 4 } ],
  "egaFallback": [ … ], "frames": 3, "delta": "xor", "source": { "container": "PIC1.DAX", "block": 5 } }
```

- **Variants**: `dos` is always complete. `amiga` holds only the assets the Amiga version has (section 4.3 of the
  PLAN). The engine looks in the variant the player chose, then in `dos`. `module.json` `art.defaults` gives the
  "Best" mix per category. A wrong or missing Amiga asset therefore never breaks a module.
- **As built for the PoR Amiga overlay:** `goldbox-import por GAMEDIR OUTDIR --amiga AMIGADIR` reads the
  unpacked Amiga v1.0 disks (`program`, the `.dax` files of disk B) and writes `art/amiga/<container>/0/<id>`. The
  Amiga files have no disk digit, so bank 0 serves every DOS bank of that container. Each PNG's palette is the
  16-colour table the program sets for that file, read from the player's `program` (hunk #23); the sidecar's
  `paletteTable` names it. Files that store two tiles per item (`8x8d`, `sqrpaci`, `bacpac`, `dungcom`, `randcom`,
  `wildcom`) are split into DOS's item shape (`packedTiles: 2`). Every other shape stays as the Amiga stores it:
  HEAD is 56 px wide with no position (it belongs at x = 16 `[?]`), SPRIT frames are tighter, and PIC animations
  can have a different number of frames. Left out, so DOS draws them: the two placeholder blocks (SPRIT 1 and 9)
  and SPRIT 120, whose far frames are 8×1 stubs where DOS has art (one asset is drawn with one palette, so frames
  are not mixed across variants). Scripts, maps, records and WALLDEF come from DOS only. Engine side: `IGameContent.Art(file, id, choice)`
  (`PorArtChoice` Dos / Best / Amiga) returns the frames and their palette, falling back to DOS. `Picture` and
  `ArtData` always return the DOS art, which the parity screens draw. The manifest lists `"variants": ["dos",
  "amiga"]` and sets Amiga as the default for every category (PLAN section 4.3, decided).
- **Title painting:** when the Amiga folder also holds disk A's `intro`, the importer decrunches it and writes
  the title painting as `art/amiga/intro/0/1` (320×200, the 16 colours the intro fades in, category `title`, sidecar
  without `paletteTable`; docs/re/por-art-formats.md section 5). Without `intro` the overlay simply has no title.
  Importer 0.7.8 adds the intro's eight credits panels as `art/amiga/intro/0/2`–`/9`, in the order the intro
  shows them, each a whole 320×200 screen as it stands once faded in (the panel's sheet rows at their screen row,
  index 0 elsewhere) with the 16 colours its fade reads; the rows and places are read from the intro's code
  (`AmigaIntro.Panels`). The Client plays the Amiga intro from them (docs/re/start-menu.md section 1a).
- **Client:** the art setting Original DOS / Best / Amiga (`--art dos|best|amiga`, settings key `"Art"`, the
  controls screen's ART row; default Best) goes through `IGameContent.Art`. Each asset's palette gets its own run of 16
  in a 256-entry screen palette (`ScreenPalette`; EGA stays 0–15), so DOS and Amiga art share a frame; the indices are
  moved into the run when the asset is loaded. Drawn through it: the 3D view's 8X8D tiles (Amiga 0 = DOS mask 13 on
  every tile; Amiga 202/203 have one blank tile more, DOS's count is used; the backdrop then takes the Amiga
  program's pens of that palette), the combat grounds DUNGCOM/WILDCOM (cut to DOS's count) and RANDCOM (from
  tile 0x22), the CPIC monster icons and COMSPR, the encounter pictures (PIC, HEAD + BODY with the Amiga head at
  x = 16 `[?]`, SPRIT over the view; PIC animations and the camp's PIC 29) and the title painting at start-up
  (Best/Amiga only: as the introduction's title page in place of DOS TITLE block 2). Original DOS draws pixel for pixel
  what the DOS program draws.
- **Rune font (importer 0.7.22):** when the Amiga folder also holds disk A's `fonts` folder, the importer reads
  `protect.font` (the font the program opens for PROTECT's glyphs; name, height, pen and colours read from `program`
  after checking the code that uses them, `PorAmigaRunes`; docs/re/ecl-format.md "PROTECT") and writes
  `art/amiga/protect/0/8` (category `font`, source `protect.font` block 8): one frame of 256 items of 8 × 8, item c
  being character c as the program's Text call draws it in a text cell, index 0 where no bit is set (not drawn: JAM1)
  and pen − 16 where one is; the PNG's palette is the interface colours 16–31 from `program`, no `paletteTable`.
  Without the folder the overlay has no rune font and the Client draws the DOS runes. Engine side:
  `IGameContent.Art("PROTECT", 8, choice)`; Client `RuneGlyphs` under Best / Amiga.
- From importer 0.7.27 the Amiga combat art (CPIC, CHEAD, CBODY, COMSPR and the ground sets) carries palette table 0, the
  one the combat screen loads.
- **Not carried (dropped s203):** the Amiga text font, its pens and wordings (`art/amiga/poolrad/`, `text-pens.json`) and
  the Amiga window frame (`art/amiga/frame/`). The shell draws one frame and one text font under every art; what the
  program does with them stays in docs/re/por-art-formats.md section 4.
- **Party-icon colours (importer 0.7.5):** `art/amiga/icon-colours.json` (`AmigaIconColoursDocument`: `pairs`, the six
  index-pair bytes the Amiga program's party-icon recolouring reads, hunk 31 +0x210F, taken from the player's
  `program` after checking the three routines that read them; `source`). Written only when the pairs hold the pens of
  the DOS colour pairs. Engine side: `IGameContent.AmigaIconPairs()`; the Client builds party icons the Amiga way under
  Best / Amiga (docs/re/por-art-formats.md section 4 "Party icons").
- **Land's-recovery tables (importer 0.7.42):** `art/amiga/overland-recovery.json`
  (`AmigaOverlandRecoveryDocument`: `listA`, `listB` (tile numbers, bit 7 the high sheet), `map` (16 Amiga tile pens),
  `first`, `last`, `pan` ([x, y] per frame), `generatorHigh`, `generatorLow` (the recolour generator's nibble tables, 16
  each), `source`), read from the player's `program` after checking the routine hunk 13 +0x2872, its recolour hunk 27
  +0x7160 and generator +0x72C8 (`PorAmigaOverlandRecovery`). Engine side: `IGameContent.AmigaOverlandRecovery()`; the
  Client recolours Amiga tile sheets with it in step with the DOS pass (docs/re/geo-format.md "The land recovers").
- **Curse Amiga art (s141):** `goldbox-import cotab GAMEDIR OUTDIR --amiga DIR` (both Amiga v1.0 disks unpacked)
  also writes Curse's Amiga art (`CotabAmigaArtImport`; the libraries: docs/re/cotab-amiga-art.md). Unlike PoR's
  overlay each document is **laid out as the DOS block** of the same container and id, and its sidecar says so with
  `"layout": "dos"`: the same frames, sizes, item counts, positions and delays; the pixels in EGA colour order (Amiga
  index i becomes the EGA colour the game palette's colour i stands for, by nearest colour; the importer refuses a
  palette that does not map one to one); a hole becomes DOS's see-through index there (13 on 8x8d and sky, 0 on
  cpic/chead/cbody/comspr); a PIC animation's later frames (overlays on the first on the Amiga) become DOS's XOR deltas.
  Each PNG's palette is the game palette (`ALWAYS.TLB` entry 0) in that order, no `paletteTable`. Containers: `8x8d`,
  `sky` (250–252 by position), `tiles`, `pic`, `bigpic` (122's extra parts left out), `head`, `body`, `cpic`, `chead`,
  `cbody`, `comspr`, `dungcom`/`wildcom`/`randcom` (all tiles as block 1's items). **Banks:** bank 0 serves every
  bank, except where the DOS files hold different pictures under one id: then the document goes into the banks whose
  DOS picture it matches best (`head`/`body` 4 and 5 for Amiga 449 and 549; `cpic` 2 for 8 and 136; `cpic` 1 keeps
  DOS). The engine looks in the requested bank, then bank 0. A picture whose shape is not DOS's is left out and named
  in the report (8X8D 202: 20 tiles to DOS's 40). `sprit` (s142): each cropped tile placed in DOS's frame where the
  Amiga draws it (docs/re/cotab-amiga-art.md section 6), holes 0, black 13, pixels outside DOS's frame left out and named in
  the report. `title` (s170): `TITLE.TLB`'s pictures (tile k = block k, no index) as the introduction leaves them on the
  screen: blocks 1 and 2 whole (320×200); blocks 3 and 4 cut to DOS's rectangle (240×112 at cell (6, 11), 320×112 at
  (0, 11)) from block 2 with the sparse tile drawn over it at its offsets (holes keep block 2); block 5, the Amiga's own
  "Amiga version by" page, has no DOS block and is written whole (320×200; docs/re/cotab-amiga-art.md section 6a).
  Not written: `ALWAYS.TLB`'s interface art, `CURSE.FON` (DOS's glyphs).
  `art/amiga/cotab-palettes.json` (s142): `game` and `fight`, 48 bytes each, `ALWAYS.TLB` entries 0 and 87 in EGA order
  (the only palettes the program sets; the Client's combat art uses `fight`). Categories: `wall` (8x8d, sky, tiles),
  `picture` (pic, bigpic), `portrait`, `icon`, `sprite`, `combatGround`, `title` (s170); the manifest sets Amiga for each. The source inputs list the
  libraries as `amiga/<disk folder>/<file>`. Round trip: `CotabAmigaArtImport.Check` (the importer's verify).
  Client: `PorArtImage.DosLayout`; such art is drawn through the DOS paths with its own 16-colour run (walls and sky
  masked on 13, the head at DOS's x, sprites' magenta rule, the DOS party-icon build and recolour on the Amiga CHEAD /
  CBODY). The combat ground keeps colour 0 on screen colour 0, which the combat screen shows as its ground colour as
  for DOS. The 3D backdrop's bands take the Amiga run (the Amiga's pens are DOS's colours). The Amiga program's own
  frame (`ALWAYS.TLB`) is not used on Curse.
- **SotSB Amiga art (s160):** `goldbox-import sotsb GAMEDIR OUTDIR --amiga DIR` writes SotSB's Amiga art the same way
  (`CotabAmigaArtImport` with its `Sotsb` profile; docs/re/sotsb-amiga-art.md): containers `8x8d`, `sky` (cropped tiles
  placed by their offsets in DOS's frames, the rest 13), `pic`, `bigpic`, `cpic`, `chead`, `cbody`, `comspr`, `sprit`
  (text column 8 at every distance, row term 8Y: FS-UAE s160; a frame grows down a row where needed), `dungcom`, `title`
  (s170: `TITLE.TLB` by its index, blocks 1–4 DOS's sizes, block 5 the Amiga's own page written as the whole screen with
  the 256×161 tile at (32, 14), the rest colour 0; docs/re/sotsb-amiga-art.md section 5a). A `pic` / `bigpic` document's PNG palette is the game palette with the
  picture's own five pens (3, 10, 11, 12, 14 of its palette entry) in EGA order; every other the game palette. No
  `cotab-palettes.json` (the program sets no fight palette). Categories `wall`, `picture`, `icon`, `sprite`,
  `combatGround`, `title`, Amiga in the manifest for each. Left to DOS and named: 8X8D 202, PIC
  ids with another frame count. `art/amiga/sotsb-font.json` (s173, `SotsbAmigaFontDocument`): `rows`, `DISK1/SECRET.FON`'s
  768 bytes (96 glyphs × 8 rows for 0x20–0x7F, bit 7 the left pixel), SotSB Amiga's own text glyphs, drawn by the
  Client under the Amiga art. Schema `sotsb-amiga-font.schema.json`.
- **CoK Amiga art (s228):** `goldbox-import cok GAMEDIR OUTDIR --amiga DIR` (the three Amiga v1.0 disks unpacked)
  writes Champions of Krynn's Amiga art laid out as DOS's (`"layout": "dos"`, `CokAmigaArtImport`; docs/re/cok-amiga-art.md).
  **32-colour palettes:** a PNG's palette has 32 entries, the picture's own; 0–15 are the EGA colours in DOS's order (within a
  step), 16–31 the picture's. `8x8d` and `sky` use 16. Containers: `8x8d`, `sky`, `pic`, `bigpic`, `head`, `body`, `cpic`,
  `comspr`, `sprit`, `dungcom`, `wildcom`, `randcom`, `title`, `chead`, `cbody`. Holes are DOS's see-through index (0; 13 on
  `8x8d` and `sky`); black is index 8 on `comspr` and 13 on `sprit`. `sprit` frames are the whole 88 × 88 view at (0, 0); `pic`
  keeps the Amiga's frame count and delays (22, 23, 26 and 59 differ from DOS). **`chead` / `cbody`** (24 × 24 cells of the sheets
  charS / charT): 0 is see-through and a drawn pixel is its EGA colour + 16, the palette holding the 16 colours twice, so a
  drawn black differs from the hole; the DOS build ORs and recolours the low four bits. Banks as Curse's. Ids without an Amiga
  picture are DOS's and named in the report. `.amiga-art.done` in the module's root is written last: the art is whole.
  Categories `wall`, `picture`, `portrait`, `icon`, `sprite`, `combatGround`, `title`, Amiga in the manifest for each. Client: a
  palette of 32 takes a run of 32 of the screen's 256 (`ScreenPalette.Wide.cs`); the fight's runs are kept, the others reused.
- **Gateway Amiga art (s246):** `goldbox-import gtsf GAMEDIR OUTDIR --amiga DIR` (the three Amiga v1.0 disks unpacked), `GtsfAmigaArtImport`, laid out as DOS's with 32-colour
  palettes as Champions'; what is left to DOS: docs/re/gtsf-art.md section 3. Its sounds are written as `audio/amiga/cotab-sound.json` (Curse's format).
- `kind` names follow what the engine draws: `picture`, `portraitHead`, `portraitBody`, `sprite`, `icon`, `wallset`
  (symbol sheets, plus the WALLDEF layout in JSON), `backdrop`, `combatGround`, `tile`, `frame`, `font`, `title`.
- The palette values themselves come from the player's files at import. The engine source holds none (see PLAN section 9,
  the held-back Amiga palette scripts).

## 10a. Sound (`audio/`)

- **As built for PoR DOS:** PoR DOS has no sound files: its effects are tunes of a timer-driven PC-speaker /
  Tandy sequencer inside START.EXE (docs/re/sound.md). The importer finds the driver by its code
  (`PorSoundDriver`) and writes `audio/dos/pcsound.json` (`PcSoundDocument`): `driver` (the dialect the engine runs,
  `por-1.3`), `origin` and `data` (base64: the driver's data bytes as they sit in its code segment from `origin`, so
  the stream, envelope and LFO pointers inside stay valid), the segment offsets of the two song tables, the two note
  tables and the two voice-block arrays, the voice size, the tune count, the timer divisor and the BIOS-chain count,
  and `cueTable`: the data-segment offset (in `rules/program.json`) of the program's 16 cue words, which the engine
  reads from there (not copied). The engine (`GoldBox.Core.Sound`) runs the driver and synthesises the speaker or
  the SN76489 from its port writes. Engine side: `IGameContent.Sound()`.
- **Variants** follow the art rule: `dos` is always there when the program had a driver; `amiga` is written by the
  Amiga overlay import (importer 0.7.9): `audio/amiga/sound.json` (`AmigaSoundDocument`): `driver`
  (`amiga-por-1.0`, the players of docs/re/sound.md section 5), `music` (base64: the music player's data hunk 28 whole,
  unrelocated: tables, songs, patterns, samples) and `musicRelocs` (offsets of the longs in it that point into it),
  `effects` (hunk 33 from `effectsOrigin` 0x574: the effect player's tables), `effectRelocs` (hunk 33 offsets of
  its sample pointers) and `effectSamples` (hunk 29), and `cues` (the 13 cue words at hunk 31 +0x18A8). Found
  through the players' code (`PorAmigaSound`: the relocated table operands must match). Engine side:
  `IGameContent.AmigaSound()`; the engine runs the music and effect players through a shared `PaulaSynth`.
  Curse (s139): `goldbox-import cotab … --amiga DIR` writes `audio/amiga/cotab-sound.json`
  (`CotabAmigaSoundDocument`): `driver` `amiga-cotab-1.0` (docs/re/sound.md section 8), `samples` (each `rate` and `data`,
  base64: `SOUNDS.GLB`'s eleven entries), `songCount` and `songs` (`CURSE.SLB` from its offset table), `waves` (the
  program's three waveforms) and `periods` (its 12 note periods). Engine side: `IGameContent.CotabAmigaSound()`,
  `CotabAmigaSound`. SotSB (s160): `goldbox-import sotsb … --amiga DIR` writes `audio/amiga/sotsb-sound.json`
  (`SotsbAmigaSoundDocument`): `driver` `amiga-sotsb-1.0` (docs/re/sound.md section 10), `samples` (a whole
  `cotab-sound.json` document: `sounds.glb`, `SECRET.SLB`, the program's note tables), `tempo` and `flags`
  (`SECRET.MX`'s header words), `tracks` (each track's 6-byte events, base64), `instruments` (`slot`, `fine`, `level`,
  `attack` / `release` as time, level pairs, `blocks` with `lengthA`, `lengthB`, `data`) and `expTable` (the MX
  player's 257 pitch words). Engine side: `IGameContent.SotsbAmigaSound()`, `SotsbAmigaSound`. CoK (s228):
  `goldbox-import cok … --amiga DIR` writes `audio/amiga/cok-sound.json` (`CokAmigaSoundDocument`): `driver`
  `amiga-cok-1.0` (docs/re/sound.md section 14), `periods`, `durations`, `samples` (8SVX header values and `data`,
  base64), `envelopes`, `instruments` (their sample and envelopes by name), `tempo`, `songInstruments`, `tracks` and
  `words` (what sound words 0–23 play). Engine side: `IGameContent.CokAmigaSound()`, `CokAmigaSound`. The
  Client plays Amiga music under Best / Amiga presentation or Amiga sound. Selecting Amiga sound enables the
  imported sampled effects. The other sound choices use the DOS effect driver.
- **Curse DOS** (`re/sound.md` section 6): the same driver and data as PoR (moved; every tune writes PoR's
  ports), so `driver` stays `por-1.3`. Two optional members: `commands` (`cotab-1.3`: Curse's sound unit, timer
  resident, no auto-stop; absent = `por-1.3`) and `cueWords` (the 16 cue words, for a module with no
  `rules/program.json`; preferred over `cueTable`). Engine side: `PcSoundCommandUnit`, `PorSound.Unit`.
- **SotSB DOS** (`re/sound.md` section 9): `pcsound.json` as Curse's, plus the title music in `audio/dos/music.json`
  (`MusicDocument`, s155): `driver` `sotsb-1.3` (the music driver of `SOUND.DAX` block 1, ported for the speaker and
  the Tandy), `song` (base64: block 2 whole, the `GLBR` instrument library and the `SLBR` song library),
  `songLibrary` (the `SLBR` offset the driver uses), `speakerPitches` and `tandyPitches` (12 counts each),
  `wholeNote`, `tempoDivisor` and `timerDivisor` (constants of the driver's code), and (s169, optional) `adLib`: the
  AdLib output's tables (`fnums`, `fnumSteps`: 12 each; `slots`: 18 slot numbers by channel, rhythm off then on;
  `operators`: 18 operator-register offsets; `melodic`: the rhythm-mode-off flag), absent in modules imported
  before s169 (the AdLib then plays as the speaker), and (s170, optional) `cards`: `cmsFreqs`, `cmsSteps` (the
  CMS's 12 frequency bytes and 12 per-channel detune steps), `sidFreqs` (the Innovation's 12 SID frequency words),
  `covoxPeriods` (the Covox Sound Master's 12 AY-3-8930 periods), absent before s170 (those settings then play as
  the speaker). Found through the driver's code (`SotsbSound.MusicFrom`). Engine side: `GameModule.Music()`, `SotsbMusicDriver` / `SotsbMusicPlayer`.
- **Dark Queen DOS** (`re/sound.md` section 16): `audio/dos/dqkSound.json` (`DqkSoundDocument`, schema `dqk-sound`): `devices` (per
  device `speaker`, `tandy`, `adLib`, `roland`: the driver, its three song files, the instruments), `songs` (file and sequence of songs 0-7),
  `effects` (the VOC file) and `speakerEffects` (`SOUNDS.GLB`, packed low nibble first, docs/re/sound.md section 16.1). The files lie unchanged in `audio/dos/ail/`; the drivers are 8086
  code that `AilMusic` runs in an interpreter. No Client part yet.
- Kind names for later modules: `sound` (an effect by id) and `music` (a song by id), each with its own format
  (PCM WAV for sampled sound is the plan `[?]`).

## 11. Records

- **Raw is authoritative in format 0.x.** Byte arrays are written as base64. Each record carries `raw` (its bytes)
  and `fields` (the decoded view, nested objects named as in the `docs/re` specs and the `gbchar.py`/`gbitem.py`
  JSON). The engine builds its records from `raw`: Core works on the PoR byte layouts (the VM reads character bytes
  through the $6B00 window). `fields` is a read-only view for tools and people; writing a record's fields back over
  its raw bytes gives the raw bytes (tested). When an editor needs to change records, fields will win over raw where
  both exist `[?]`. (So for PoR records principle 2's "the engine uses the decoded fields" does not hold yet.)
- **Monsters** (`records/monsters/<bank>/<id>.json`): `fields` (decoded, named as in `character-format.md`), `raw`
  (the record bytes), `items` (an `itemList` key), `effects` (an `effectList` key). The record shape is per rules
  profile: PoR 285 bytes, PoD 510, DQK a character record plus a variable tail, FRUA 450. The profile's codec names
  the fields.
- **Item lists**, **treasure lists** and **effect lists**: `{ "recordSize": 63, "records": [ { "fields": {…},
  "raw": "…" } ], "trailing": null, "source": {…} }`, item records (63 bytes in PoR) or effect records (9 bytes).
  `trailing` holds bytes after the last whole record (none in PoR). PoR's ECL TREASURE operand `k < 0x80` reads
  `treasureLists/<disk>/<k>`; a monster's inventory is `itemLists/<disk>/<id>`.
- **Item templates and types**: PoR's `ITEMS` (128 × 16) goes to `itemTypes.json`: `{ "entrySize": 16, "header":
  "…" (the 2 bytes the program skips), "types": [ { "type": 0, "fields": {…}, "raw": "…" } ] }`. FRUA's `ITEM.DAT`/`ITEMS.DAT`
  go to `itemTemplates.json` and `itemTypes.json`. PoD's 17-byte templates go to `itemTemplates.json`.
  Gateway's `ITEMS.1` has entries of 24 bytes (`entrySize`): `fields` names the first 16, `raw` keeps all 24.
  `classBits` (optional) labels byte 13, the usability mask, from the program: `{ "classes": [ { "class": 0, "bit": 2,
  "name": "…" }, … ], "unowned": [128], "source": { "container": "START.EXE", "bits": …, "names": … } }`. A class may
  use a type when the mask ANDed with the sum of its classes' bits is not 0. Curse writes it (DS:3EA2 and the class
  names DS:0CB8; paladin and ranger share 0x40, no class owns 0x80: `re/survey-cotab.md` section 5). CoK writes it too
  (DS:38EA and DS:0F5A, eight classes with the knight, every bit owned: `re/cok-records.md` section 5). PoR's import does not
  write it yet (its bits: DS:05D6, `re/item-format.md`).
- **Characters** are not module data. Premade parties are save data (section 15).

## 12. Rules data (`rules/*.json`)

Tables the rules profile needs, read by the importer from the player's program.

`rules/specialItems.json` (DQK, `SpecialItemsDocument`): INV's list. `firstCell` is the VM cell of the first special item
and `names` the names in cell order; item k is held while cell `firstCell` + k is not 0 (`ShellAdventure.SpecialItemList`).

**As built for PoR:** `rules/program.json` (`ProgramRulesDocument`) holds the program's **data segment raw**
(DS:0000 to the end of START.EXE's load image) and the DS offsets of the tables, located through the code at import
(`PorProgram` / `PorSpellData`): spells, experience, the three effect name lists, AI steps, random items, turn undead,
item words, temple names, the camp line, the level-stats tables and the ADDNPC portrait tables; plus handler 48's two
names (from GAME.OVR's code), and the 3D view's tables (piece layout, sky colours, command line). The data segment is
kept whole because the program reads some tables past their ends (level stats, portrait bytes for any gender). The
engine reads the tables through `PorProgramData`, built either from the program files or from this file, with the
same reader (`PorDsTables`), so the two give identical tables (round trip `PROGRAM`). The combat map's tables are at
fixed v1.3 DS offsets, checked (the rules profile names them: `CombatMapOffsets`; Curse's below). Code segments are not copied.

**Decoded tables.** Next to `program.json` the importer writes one named-field file per table group
(`src/GoldBox.Data/Module/RulesDocuments.cs`, codec `PorRulesTables`). Each names its `profile` and, per table, the
`dsOffset` the program indexes from (cells at that base plus the program's own index arithmetic). Numbers are plain
ints (unsigned or signed bytes as the program reads them, words, signed dwords); a value out of range is refused.

| File | Table (v1.3 DS) | Decoded cells |
|---|---|---|
| `rules/spells.json` | spell table 31FA | ids 1..67, the 16 bytes as Core's `SpellInfo` names them (spells-effects.md "Spells") |
| `rules/experience.json` | experience 409B (class × 0x38 + level × 4) | levels 2..9 per class 0..7 (−1: a level the class does not reach `[?]`) |
| `rules/levelStats.json` | THAC0 3C7C, cleric slots 40BC, magic-user slots 41D4, saves 426E, thief level 3CF3, race 3D3B, Dexterity 3D4E | THAC0 classes 0..7 × levels 0..10; slots levels 2..6 × spell levels 1..3; saves classes 0..7 × levels 1..9 × the five saves; thief skills levels 1..9; race adjustments races 1..7; Dexterity adjustments 9..18 (five skills) |
| `rules/levelStats.json`, Curse's fields | `classLevels` 3EBB, `slotGains` 42BC + 99 × class, `mageSlotRows` 44AB | `classLevels`: a byte per class 0..7 (s116); `slotGains` (s117): per casting class (0, 3, 4, 5) the slots gained at levels 2..12 for spell levels 1..5 (cell = `dsOffset` + level × 5 + spell level; the tails of the experience rows); `mageSlotRows` (s117): 641 raw bytes from 44AB as the item handler reads them. No `clericSlots` / `mageSlots` (PoR's totals). `re/cotab-program-tables.md` section 4 |
| `rules/levelStats.json`, Gateway's field | `trainingLimits` 1498 | the level, per class 0..6, at which the training hall trains the class no further. Gateway's rules files otherwise have Curse's shapes at the places in `re/gtsf-tables.md`; `rules/experience.json` has `increments` for the levels above 12 |
| `rules/creation.json` (Curse only, s117) | race / class list 3FFA (14 × race) | `classesByRace`: races 1..7, each the class-combination ids the race may take (the row's count byte is their number; non-zero bytes after the ids kept as `padding`). Schema `rules-creation.schema.json` |
| CoK (`cok-1.2`, s218) | spells 31B3, experience 3C65 (row × 0x63), THAC0 3882 (× 13), saves 4056 (× 0x3C), thief 3908 / 3970 / 397B, `slotGains` 3C8E + 0x63 × row, creation 3A50 (15 × race) | Curse's shapes with these changes: 107 spells; `experience.json` and `slotGains` `class` is CoK's experience row 0..9 (re/cok-program-tables.md section 2: cleric of good / of neutrality, fighter, knight of the Crown / Sword / Rose, ranger, White Robe, other robes, thief); levels to 12; thief races 0..6; `creation.json` races 0..6, 15-byte rows. No `turnUndead.json` or `combatMap.json` yet `[?]` |
| DQK (`dqk-1.1`, s234) | spells 27E9 (22 × id), experience 0852 (row × 0x4C) and increments 028C, THAC0 6359 (× 22), saves 13CC (× 0x6E), thief 641C / 64B4 / 64BF (one row and cell before the C tables), `slotGains` 0B8C + 0x105 × table, creation 0328 (29 × race), turning 5A5F, AI steps 5DB4 (6 × row) | 127 spells (six fields are words in the program); seven classes, the knight 1; `slotGains` are whole counts for levels 1–29 × 9, `class` = experience row, `dsOffset` its slot table; creation ids are words; AI rows and attempts from 0; `rules/recalc.json` carries the other tables (docs/re/dqk-program-tables.md) |
| `rules/recalc.json` (SotSB, s156) | the program's bytes 44AD..5A2D the record recalculations can reach (`SotsbRecalc.ReachStart` / `ReachEnd`) | runs (`dsOffset`, hex `bytes`) of the cells no other rules file or the class bits DS:4C92 own: what a level, race or ability outside a table reads (the tables stay in `levelStats.json` / `spells.json`). `SotsbRecalcRules` rebuilds the segment from these files and `records/itemTypes.json` (class bits, table at DS:7524); without the file those cells read 0. PoD (`pod-1.10`, s176): the cells DS:652A..7CDE + the ITEMS tail past DS:94D6 + 0x800 (`PodRecalcRules`); a PoD kit built from a module (`PodFight.Kit(GameModule)`, `PodGame.Kit`) runs its recalculation on that rebuilt segment (s185). Schema `rules-recalc.schema.json` |
| `rules/recalc.json` (CoK, `cok-1.2`, s227) | the program's bytes at DS:0B6E..0B89, 0F5A..12E2, 2010..2018, 31B3..47FF and the ITEMS tail 6086..6885 | the same runs: what the recalculation, Train, K, Create and Modify read that no other rules file or the class bits DS:38EA own (hit dice, knight minimums, names, Modify's keypad keys, creation's limits, learn rows). `CokRecalcRules` rebuilds the segment; without the file (a module imported before s227) those screens need the game folder |
| `rules/startMenu.json` (SotSB, s156; Gateway, s244) | the program's bytes the start menu's routines (Create, Modify, Train, H, the Curse import) read outside 44AD..5A2D | runs (`table`, `dsOffset`, hex `bytes`): the hit dice DS:09B0 / 09B7, the class, race, alignment and gender names DS:0B8B..0E5F, Modify's keypad keys DS:341E. `SotsbStartMenuRules` writes them over the recalculations' rebuilt segment; without the file those entries refuse. Schema `rules-start-menu.schema.json` |
| `rules/turnUndead.json` | 0447 (10 × row + column); PoD 09FB (11 × row + level) | rows 1..10 × columns 1..10, signed; PoD (`pod-1.10`, s185, optional): rows 1..13 × levels 0..10 (the creature's +0x13A row × 11 + the turning level, `tpov_00a1:11ef`; the profile's `TurnUndeadStride` / `TurnUndeadLastRow` / `TurnUndeadFirstColumn` / `TurnUndeadColumns`) |
| `rules/aiSteps.json` | 02AE (5 × row + attempt) | rows 1..6 × attempts 1..5 |
| `rules/randomItems.json` | 0970 (2 × (n + field)) | the 19 entries n = 1 + 8k, eight words each (item-format.md) |
| `rules/temple.json` | 00F1 (41 × k) | the ten heal names, string[40] (non-zero slack kept as `padding`) |
| `rules/combatMap.json` | 2744, 2844, 02D2–0341 (Curse: 26A4, 27A4, 02DC–034B, and 034C, 0354) | terrain 0..63 (Curse 0..65: its fords); icon cells sizes 1..7; ring direction / start, quad direction, start quads, row bands; Curse only: `featureSteps` (034C, dx and dy × 4) and `wildernessClasses` (0354, area kinds 0..31) (the wilderness map at 3648 is in `rules/overland.json`; Curse has none). The offsets must be the profile's |

A file owns only the cells it names. The tables interleave in the data segment: a class's experience cells for levels
10..13 are the cleric (class 0) and magic-user (class 5) spell slots; the cells of levels 0 and 1 are other data `[?]`;
saves and THAC0 rows past a class's last level are the next class's; thief race 0's row is thief level 9; PoR's terrain
64 and 65 are icon size 0's cells (Curse's are its fords, in `combatMap.json`); random-item word 0 and AI attempt 6 of row 6 are other data. Those cells stay only in
`program.json`, and a program read that lands on them reads what the program reads. No two files own the same byte
(Curse, which has no `program.json`: `mageSlotRows` is raw and runs over the magic-user's `slotGains`, later experience
rows and the saves; a byte two fields or two files give must be the same in both, else the tables are refused).

The engine reads `program.json` first, then writes every decoded file's cells over its data segment and takes the
files' offsets (`PorRulesTables.Load`, from `GameModule.Program()`), so Core's readers stay as they are and a changed
field changes the table (tested). Without decoded files the raw path is used as before. With any of them present, the
rules profile requires all of its files (PoR's eight; Curse's eight: no `temple.json`, with `creation.json`), each naming that profile, else the module fails on its first program read
(`RulesTablesException`). The decoded files rebuild the program's bytes cell for cell (`RULES` in `PorRoundTrip`),
and the tables read from a module equal those read from the program files (`RulesTablesTests`).

`program.json` stays: the program reads past table ends and between them (above), and the strings (item words, camp
line, effect names), the NPC portrait bytes and the view tables are not decoded. Not tables, so not in `rules/`:
temple prices (immediates in each temple routine, Core `TempleRules.Price`), the race level limits (code, START
0x3AF7, `LevelStats.RaceLimitStops`). The Strength to-hit and damage bonuses (START 0x1E22 / 0x1EC5) and the Dexterity
AC and missile adjustments (0x1C86 / 0x1D08) are given by strength or Dexterity ranges and arithmetic in
character-format.md (Core `StatRecalc`); no DS table is known for them `[?]`.

The long-term list:

- combat tables (THAC0, saves, to-hit, damage), level and XP tables, the spell table, race and class limits;
- the random-treasure tables, shop and temple price tables;
- the overland tile table and special locations: **built**, `rules/overland.json` (section 6), referenced from
  `areas/`. Its bytes stay inside `rules/program.json`'s data segment too; the engine reads the overland document.

Each file names the profile and the program offset it came from. A file is decoded where the spec is settled and raw
where it is not. The rules profile checks that every table it needs is there when the module loads.

## 13. Text (`text/<lang>.json`)

```json
{ "program.menu.camp": "CAMP", "program.0x1A2B": "…", "frua.label.1.42": "…" }
```

- **As built for PoR:** `strings` keyed by the Client's message names (`Msg.*`, `CombatMsg.*`,
  `EffectLabel.n`): the offsets are in `PorTextCatalog` (GAME.OVR code-segment strings and three START.EXE image
  strings, v1.3 only), plus `spellNames` and `pagePrompt`. Key families beyond those: `PartyMsg.*` (the icon editor's
  size and hair / face words `PartyMsg.Icon*` among them), `Hall`, `End`, the river texts, `EffectMsg.*`,
  `Intro.0`–`Intro.28` (the introduction's credits), `Msg.HmenuButton` / `Msg.HmenuEnter`, `Msg.Encounter*`,
  `Msg.BothSidesWait`, `Msg.MonstersFlee`, `Msg.ParleyAttitudes`, `Msg.NoAreaMapHere`, `Msg.OnScroll`,
  `CombatMsg.Handler*`, `CombatMsg.Status*` (`StatusRevived*`, `StatusEscapes`), `CombatMsg.Poisoned`, `Rots`,
  `Drained*`, `CombatMsg.BattleBegins`, `CombatMsg.Guarding`. Strings in the data segment (menus, item words, temple
  names, spell and level names) are read from `rules/program.json` and not repeated here.
- **Curse** (no `rules/program.json`): the data segment's strings are text keys too: the item name words
  `Item.Word1`…`Item.Word255` (s117; the item records' three name bytes index them, an empty word has no key), the
  temple names `Msg.TempleName0..9`, the spell-level headings, the start menu's entries, the icon editor's menu lines
  `PartyMsg.IconMenu1..5` and the class change's `PartyMsg.Change*`; `pagePrompt` as PoR's.
- Program strings, read from the EXE by offset per release (the offsets differ between v1.0 and v1.1 in DQK), keyed
  by a stable name where the engine uses them and by offset otherwise.
- Area text pools of FRUA designs live with the events (section 9). Script text lives in the scripts (section 8).
- The printed journal is not in the files, so it is never imported. A module may add `journal.<n>` entries itself
  (community modules, or a player's own transcription for the in-game journal QoL option).
- Case is kept as written: FRUA and DQK script text is upper-case only.

## 14. Transfer (`transfer.json`)

What a character may bring in: `goldbox-transfer/1`, `{format, target, accepts: [{from, source, steps}]}`
(schema `transfer.schema.json`). Each entry names a source format (`por-dos`, or `*`) and the steps that turn such a
character into one this module plays (level caps, money reset, item stripping, spell renumbering, the target's record);
a character from a source no entry names is refused. The original chains' sets are built into the character manager,
read from each sequel's own import routine, so a module names only its own direct sources. The steps and their
arguments: docs/character-format.md section 7.

## 15. Saves (engine side; recorded here because the module fixes them)

- An engine save names the module (id, version, a content hash) and holds: VM memory (the regions the VM profile marks
  as saved), position, party, clock, and either the current script bytes (VM profiles that save them, PoR and
  Curse) or the script key (SotSB, PoD, DQK, FRUA; SotSB keeps the id in VM $4BF2).
- **Import of original saves**: the importer converts `SAVGAMx.DAT` + `CHRDAT*` into an engine save. PoR's stored
  script is checked against `scripts/0/<id>.ecl`. If they differ (a self-modified script), the stored copy wins, as in
  the game.
- Shipped saves (PoR's ready-made party in slot A/J, FRUA premade `.CCH`, DQK's quick-start party) go to `saves/`.

**The Dark Queen** (`DqkEngineSave`): the `dqk` block holds the slot, the two modes, the wall set, a word `[?]`, the members' stored links, the filler
and the vault, so the shipped save and vault come back byte for byte.

**As built for PoR:** one JSON file per saved game, `EngineSaveDocument` (`src/GoldBox.Data/Module/SaveDocuments.cs`,
schema `save.schema.json`); the converter is `PorEngineSave`. Slot X is `x.json` (`saves/a.json`, `saves/j.json` in the
module; `a.json` … `j.json` in the Client's save folder).

```json
{
  "formatVersion": "0.1",
  "module": { "id": "por", "version": null, "contentHash": "e46a…" },
  "vm": "ecl-por-1.3",
  "memory": [ { "name": "4900", "start": 18688, "cellBits": 16, "cells": "<base64>" }, "… 6B00, 9700, script" ],
  "position": { "x": 14, "y": 5, "facing": 4, "wallAhead": 0, "eventByte": 0 },
  "script": { "key": { "kind": "script", "bank": 0, "id": 20 }, "disk": 2, "matchesModule": true },
  "party": [ { "stem": "CHRDATJ1", "fields": {…}, "raw": "<285 bytes>", "items": [ { "fields": {…}, "raw": "…" } ],
               "effects": [ … ] }, "…" ],
  "clock": { "year": 0, "month": 0, "day": 0, "hour": 10, "minute": 56 },
  "por": { "slot": "J", "disk": 2, "locationType": 1, "interfaceState": 2, "partySize": 6, "nameSlots": "<328 bytes>" },
  "source": { "container": "SAVGAMJ.DAT" }
}
```

- `memory`: the regions the profile marks `Saved`, in the profile's order, with name, first address and cell width
  checked on load. 16-bit cells are little-endian words. For PoR the `script` region is the 7,680-byte script area: the
  stored script bytes. They win on load. `script.matchesModule` records whether they equalled `scripts/0/<id>.ecl`
  (prefix dropped, zero-filled) when the save was written; it is informational. Both shipped saves match.
- `party`: in party order, raw record bytes plus a `fields` view (section 11 shapes). `items` / `effects` are null when the
  original had no `.ITM` / `.SPC` file (absent = none, as the program writes). `stem` is the file stem the original
  named, kept so a renamed set round-trips; `por.slot` is the `SAVGAMx.DAT` letter, or the first stem's when the file
  name is not known. `itemsTrailing` / `effectsTrailing` keep bytes after the last whole record of a file. There are
  none in the shipped saves, and the load ignores them as the program does (it reads whole records until the end). A
  null `party` means the original's party files could not be read; the game then runs without a party.
- `por`: the rest of `SAVGAMx.DAT`. The disk byte is kept apart from cell $6E12. The name slots are kept raw because
  they hold leftover memory after each stem and in the unused slots.
- `qol` (phase 6): the QoL features' own state, one section per feature by name (`automap`, `spellSets`, `raceHack` (party-tools.md section 5), `weaponSets` (qol-plan.md "Melee and missile weapons"), `vault` (Pool of Radiance's, saves-qol.md), …), each an
  object the feature defines and documents in its own spec. The Client's `QolSaveSections` attaches every registered
  section at a Save and hands each back at a Load (null when absent: older saves and converted originals). Sections no
  feature of this build knows are kept. Exporting to the original files drops `qol`; nothing in it changes play with
  the options off.
- Saves carry no features (they come from the module the save names). The difficulty level (the `qol.difficulty`
  section; SotSB's $4CF4 and PoD's global 0x26 in memory) is clamped by the module's `features.difficulty`: where the
  module allows no choice, a save's level reads as `difficulty.default` (section 4).
- `clock` is a read-only view of $49C6–$49CC. The memory region is what a load uses (raw is authoritative, section 11).
- `module.contentHash` (`ModuleContentHash`): SHA-256 over `scripts/`, `maps/`, `areas/`, `events/`, `records/` and
  `rules/` of each module in the chain. Each file goes in as its lower-case relative path and its bytes, sorted. Art,
  text, saves and the manifest are left out, so the Amiga overlay or a re-import with the same game data keeps the hash (a second import of v1.3 gives the same hash and the same engine saves, tested).
- **Load checks** (`PorEngineSave.Check`): the format's major version, the VM profile (must be the content's), the
  saved regions, the module id (must be the content's) and the module version (must be the content's when both name one;
  a decision). The load refuses a mismatch; the party menu shows "SAVE X COULD NOT BE LOADED." (Client only). A
  different content hash with the same version (a re-import by a newer importer) is loaded with a `[?]` note in the VM
  diagnostics, since the save carries its own script and maps and records come from the module.
- **Round trip**: `PorEngineSave.ToOriginalFiles` writes `SAVGAMx.DAT` and the `CHRDATxn.SAV/.ITM/.SPC` files back.
  Every one of the 36 shipped save files is rebuilt byte for byte (`PorRoundTrip` kind `ENGINE SAVE`, which also
  checks that no file the original names is left out). A slot letter other than the save's own renames the set: stems
  `CHRDAT<letter>n`, zeros after them, as the program's save writes them.
- **Loading**: `PorGame.FromSave` takes an engine save (`.json`) or an original `SAVGAMx.DAT`. An original is
  converted first, with its party files looked up next to it, then in the content's save folder (a game folder's).
  Both forms then load through one path: engine save → `PorSaveGame` → the program's Load. A game from `saves/a.json`
  equals the game from the folder's original files in VM state, party records, program variables, entry run and over
  a walk (A and J, `PorModuleTests`). `PorArea.FromSave` reads an original file directly. The capture replays take a
  shipped save from the content through `PorShippedSave`: a game folder's original files or a module's `saves/x.json`.
- **Client**: the camp's Save writes `x.json` into the player's save folder: the bytes the program's save builds,
  converted with the party in memory. `--save X` looks for, in order: the player's `x.json`, the player's
  `SAVGAMX.DAT` (from earlier Clients), then the content's `x.json` and `SAVGAMX.DAT` (a module has only the
  first). `--save FILE` takes either form. The Load menu's highlight counts both forms as slots.
- **Tools**: `goldbox-import save-export SAVE.json OUTDIR [SLOT]` writes the original files for the DOS game.
  `goldbox-import save-import SAVGAMx.DAT MODULEDIR OUT.json` converts an original save for a module. Both take all eight
  games; a 5,469-byte file is Silver Blades' or Champions' by the module, and its members' record size must agree.
- **Curse** (`vm: ecl-cotab-1.3`, `CotabEngineSave`): the same document with the regions 4B00, 7A00, 7C00 and script
  (the file holds them in the order 4B00, 7C00, 7A00), `script.key` = $4BF2 (0 = a new game: the area loop starts
  script 1; `matchesModule` null then), no `clock` (the cell order of $4BC6–$4BCC is not read `[?]`), members from
  `.SAV` (422 bytes, Curse field set), `.SWG` (items) and `.FX` (effects), and the rest of the file in `cotab`
  instead of `por`: `slot`, `disk` (byte 0, DS:5C08), `previousMode` / `mode` (bytes 12806 / 12807, DS:4FD4 / 4FD3),
  `wallSets` (three `{id, slot}`, bytes 12808–12819), `partySize`, `nameSlots` (328 raw bytes). Layout:
  `re/cotab-character-format.md` "Save game". `save-import` takes a Curse file by its size (13,149 bytes) and opens
  the module as content; `save-export` picks the layout by `vm`. `PorEngineSave.Check` and the game host are PoR's
  only: a Curse engine save is not loaded by any game yet.
- **SotSB** (`vm: ecl-sotsb-1.3`, `SotsbEngineSave`): the same document with the regions 4B00, 7A00, 7C00 and **no
  script region** (the game saves no script bytes: the area loop reloads `script.key` = $4BF2 by id, from the disk
  in $7F12, which `script.disk` holds; `matchesModule` is always null), no `clock`, members from `.SAV` (439 bytes,
  raw: no field set yet), `.STF` (items, 67-byte records kept raw; a container's contents follow it) and `.SFX`
  (effects), and the rest of the file in `sotsb`: `slot`, `disk` (byte 0, DS:7420), `previousMode` / `mode` (bytes
  5126 / 5127, DS:67E8 / 67E7), `wallSets`, `partySize`, `nameSlots`, `vault` (`vault.dat`: `money`, `items`,
  `itemsTrailing`; null in a save made before s235 or without the file). Layout: `re/sotsb-save.md`. The importer
  writes them with `SotsbEngineSave.WriteShipped`; the game host loads one with `PorGame.FromSotsbSave` (tests only:
  the module still refuses play, section 5.1).
- **PoD** (`vm: ecl-pod-1.10`, `PodEngineSave`): the same document with the one saved region `globals` (8-bit cells
  $0001–$0400, the 1,024-byte global area) and no script region (`script.key` = global byte 0x15, $0016; `script.disk`
  0; `matchesModule` null), no `clock`, members from `.SAV` (510 bytes, `PorRecordFields.PodCreature` fields, raw
  kept), `.THG` (63-byte items) and `.EFX` (9-byte effects), and the rest of `SAVGAMx.PTY` in `pod`: `slot` (A..J,
  Z = the automatic save), `previousMode` / `mode` (bytes 1029 / 1030, DS:880D / 880C), `wallSetBlock` /
  `wallSetArgument` (DS:A9F8 / A9FA), `partySize`, `nameSlots`, and `vault` (the slot's `VAULTx.DAT`: `platinum`,
  `gems`, `jewelry`, `items`, `itemsTrailing`; null when absent). Layout: `re/pod-save.md`. The importer writes
  `saves/a.json` with `PodEngineSave.WriteShipped`; nothing loads it yet.
- The importer writes `saves/a.json` and `saves/j.json` after the manifest. It does not copy the original files into
  `saves/` (from importer 0.7.8): they are manifest inputs only, and the engine saves rebuild them exactly
  (`PorRoundTrip` kind `ENGINE SAVE`). DOSBox-X checks and `gbchar.py` take the originals from the game folder.

## 16. What the PoR importer writes (mapping)

| Original | Module |
|---|---|
| `ECL<d>.DAX` block n | `scripts/0/<n>.ecl` (+ `.json`: prefix 0x1388, disk d) and `areas/<n>.json` (with our own area names, section 6) |
| `GEO<d>.DAX` block n | `maps/0/<n>.json` (16 × 16, `wrap`, 9 layers, header word) |
| `WALLDEF<d>.DAX` block n | `art/dos/walldef/<d>/<n>.json` (raw record) |
| `8X8D<d>.DAX` block n | `art/dos/8x8d/<d>/<n>.png` + `.json` (block 201 of disk 1, the font: raw) |
| `MON<d>CHA/ITM/SPC.DAX` block n | `records/monsters/<d>/<n>.json`, `records/itemLists/…`, `records/effectLists/…` (monster) |
| `ITEM<d>.DAX` block k | `records/treasureLists/<d>/<k>.json` (placed treasure; the ids collide with `MON<d>ITM`, below) |
| `ITEMS` | `records/itemTypes.json` |
| every other DAX (`PIC`, `CPIC`, `HEAD`, `BODY`, `CHEAD`, `CBODY`, `SPRIT`, `COMSPR`, `DUNGCOM`, `WILDCOM`, `RANDCOM`, `BACPAC`, `SQRPACI`, `TITLE`, `ICON`, `FINAL5`) | `art/dos/<container>/<bank>/<id>.json` + `.png` |
| Amiga `*.dax` (art files) | `art/amiga/<container>/0/<id>.json` + `.png`, palette from Amiga `program` (`--amiga`, section 10) |
| START.EXE / GAME.OVR tables | `rules/program.json`, the decoded `rules/*.json` (section 12), `rules/overland.json` (+ `overland.column` and `overland.name` in areas 25–27), `text/en.json` |
| `SAVGAM?.DAT` + `CHRDAT*` | `saves/<slot>.json` (engine saves, section 15; the original files are not copied) |

`ITEM<d>` and `MON<d>ITM` both use block ids per disk. **They collide** (checked by the importer on v1.3): 11 ids
on 5 disks are both, with different bytes every time: disk 1: 6, 9, 22; disk 2: 1, 2, 3, 5; disk 3: 51, 53; disk 4:
29; disk 8: 32. So placed treasure has its own kind, `treasureList`.

PoR v1.3 import: 29 scripts and areas, 29 maps, 172 monsters, 105 monster item lists, 42 effect lists, 46
treasure lists, 128 item types, 822 art blocks (783 pictures, 39 raw: the WALLDEF records and the font), 266 program
texts, 36 save files; every block (and the `ITEMS` file, the program data, the saves) rebuilds byte for byte, from the
files and again through the engine's readers (2,489 comparisons). The module is about 12 MB. With the overland
(`rules/overland.json`: tiles and special locations as bytes, through the engine, and the 29 areas' columns): 2,523;
with the land recovery's tables (seven byte tables and the squares, and through the engine): 2,532.
With `--amiga` (Amiga v1.0): 508 Amiga pictures over 16 files (every picture block except the three left out), each rebuilding to its decoded Amiga block (`PorAmigaArt.Check`); 5 MB more.

### 16.1 Curse of the Azure Bonds (`goldbox-import cotab`, first part)

The same passes as PoR's (`DaxImport`: scripts, maps, monsters with their item and effect lists, placed treasure, the
DOS art) over disks 1–6, under `vm: ecl-cotab-1.3`, `game: cotab`, `rules: cotab-1.3`. Areas (`CotabImporter.Area`): the maps
as PoR's with Curse's disk cell $7F12; `3d` when a map is loaded; `overland-picture` for the scripts that set the view flag
$4BE6 to 0 and load the LOADFILES picture (80, 81, 82: BIGPIC 121, `re/survey-cotab.md` section 1–2); no view for 18, 33, 35,
48 (they keep the caller's map); `noWrapOffMap` from the program's set {0, 10} (`tpov_0116:0573`, PoR's ids), so
false for every Curse script; area names from `CotabAreaNames` for 14 scripts (`re/cotab-program-tables.md` section 6). The
monsters carry the 422-byte creature fields (`PorRecordFields.CotabCreature`). `ITEMS` goes to `records/itemTypes.json`
with PoR's codec and Curse's `classBits` (section 11), read from START.EXE. The shipped save goes to `saves/a.json`
(`CotabEngineSave`, section 15 "Curse"). The program (`CotabProgramImport`, `re/cotab-program-tables.md`): `text/en.json`
(832 strings since s117, 415 paired with PoR's since s121; then: 414 paired with PoR's, 166 of Curse's own, the 252 item words `Item.Word*`; 100
spell names, the page prompt) and `rules/spells`, `experience`, `levelStats` (with `classLevels`, `slotGains` and
`mageSlotRows`, section 12), `turnUndead`, `aiSteps`, `randomItems`, `combatMap`, `creation` (the race / class list) under the
`cotab-1.3` rules profile, whose dimensions are Curse's (100 spells,
experience stride 0x63 and levels 2–12, THAC0 13 levels, saves and thief levels 1–12); each rebuilds the program's
bytes. With no `rules/program.json`, the engine builds Curse's fight kit from these files (`CotabFight`: encoded into
an empty data segment and read at Curse's offsets; `re/cotab-program-tables.md` section 7), and since s117 the record
recalculations' tables too (`CotabProgram.FromContent`), so a module loads and plays without `--cotab DIR`; Create,
Modify, Train, the transfers and the end game's texts still need the program. The 3D view's tables go to `rules/view.json` (`ViewTablesDocument`, the shape of `rules/program.json`'s
`view`): the wall-piece layout found by structure in Curse's START.EXE (`PorStartExe`; PoR's values exactly), the sky
list at PoR's position before it `[?]` (Curse's backdrop not read), the command line. No `rules/program.json` and no
`rules/overland.json` (no tile map). The overland marker's places on BIGPIC 121 go to `rules/overlandPicture.json`
(`OverlandPictureDocument`: the big picture's block, the index cell $4CA1, 32 columns and 32 rows in screen cells from
the program's tables DS:0A4A / 0A6A, found through `tpov_0109:0005`; `re/cotab-ecl.md` section 5b; s112, a module needs a
re-import for it). Sound: `audio/dos/pcsound.json` from
Curse's START.EXE (`CotabSound`, section 10a; `re/sound.md` section 6): PoR's driver data moved (origin 0x11A), `commands`
`cotab-1.3`, the cue words in the file. The report notes a table that was not found (the race / class list, the item
words, the slot tables). v1.3: 25 scripts and areas, 16 maps, 81 monsters, 44 item lists, 39 effect lists, 19 treasure lists,
128 item types, 600 art blocks (579 pictures, 21 raw), 1 engine save; 1,639 comparisons (the `ITEMS` file and its
types' fields, and 11 for the save files), all identical.
The game host opens the module (`GameModule.Playable`: PoR's and Curse's handler sets; SotSB's is refused) and loads a
Curse save into play (`PorGame.FromCotabSave`, `docs/re/cotab-ecl.md` "Loading a save"); `GameModule.OpenContent`
opens any known profile's module as content for the headless VM and tools.

Every importer refuses another game's folder and names it (`GameDetector`: the configuration file START.EXE names, and
files only one game has; `goldbox-import detect DIR`).

## 17. Implementation order (built for PoR unless named)

1. `GoldBox.Data/Module`: the manifest, resource keys, a resolver over the module plus its dependencies, readers for
   maps, scripts and records. `IGameContent` (Data; implemented by `PorGameDirectory`, `Module.Por.GameModule` and the
   Curse classes) serves scripts, maps, monsters, item/effect/treasure lists, item types, the program's tables and
   texts (`PorProgramData`), art (`Picture`, `ArtData`: wall sets, symbols, font, combat art), saves and the no-wrap
   rule. `PorGame`, `PorArea`, `PorViewArt`, `PorFight`, `PorEncounterData`, the capture replays and the Client's
   screens take only the content interface.
2. `GoldBox.Importer` (CLI `goldbox-import por GAMEDIR OUTDIR [--amiga AMIGADIR]`): everything in section 16, DOS and
   the Amiga overlay. The importer and the round trip live in `GoldBox.Data/Module/Por/` (the Client imports with
   them); the CLI stays in `GoldBox.Importer`. The Client's module cache key hashes the importer's build (item 4), so
   a new importer rebuilds the cache.
3. **Round-trip test:** for every raw resource, module → original block must be byte-identical to the DAX block
   (`PorRoundTrip`, also run by the CLI, every imported kind). The same scripts, saves and golden DOSBox captures run
   identically from the module alone (`PorModuleTests`: art, program and saves from the module too), and the Client's
   texts, tables and combat art match (`ModuleResourcesTests`).
4. Client `--module DIR` needs no game folder. `--game DIR` imports into
   `$XDG_CACHE_HOME/goldbox/modules/por-<source>-<build>` (`PorModuleCache`; the source part hashes the folder's files,
   the build part the importer's name and the module version ids of the built `GoldBox.Core` and `GoldBox.Data`, s129)
   and plays from there, so the Client always runs from a module, and every release whose code differs imports again
   (the version and git commit are stamped into the assemblies, so in practice once per release). Old folders: on every
   start the cache removes the folders of the same source made by other builds, the pre-s129 folder of that source
   (`por-<16 hex>`) and abandoned `.import-` folders once unused for a day (another Client build may still be playing
   from one); only directories directly in the cache root with those exact names (a module folder only with its
   `module.json`), never a link, never the folder in use, renamed to `.old-<id>` before the delete. Other sources'
   folders and anything else there are left alone. Nothing the player writes lives in the cache (saves, settings and
   automap exports have their own folders; the module's `saves/` holds the game's shipped saves, only read). `--amiga DIR` (remembered; or
   `GOLDBOX_POR_AMIGA_DIR`) imports the Amiga overlay with the folder; the cache key then also hashes the Amiga files
   the overlay reads (`PorAmigaArt.InputFiles`: `program`, the overlay `.dax` files, `intro` when present), so a cache
   without the overlay is not reused. `text/en.json` holds the View page's labels (`Msg.NpcTag`, `WeaponLabel`,
   `ArmorLabel`, `AcLabel`, `HpLabel`, `Thac0Label`, `DamageLabel`) and the fight's cast message words
   (`CombatMsg.CastsASpell`, `SpellLabel`); the page's DS name tables (gender, race, alignment, class, status, coins)
   are read from `rules/program.json`'s data segment.
5. JSON schemas under `src/GoldBox.Data/Module/Schemas/`, generated from the document types (`ModuleSchemas`,
   `goldbox-import schemas DIR`); a test checks the files match the types and that every imported JSON file reads
   strictly (no unknown members) into its type. [?] Instances are not validated against the schema files themselves
   (no validator in the BCL).
6. The VM profile (section 5.1): `EclProfile` / `EclProfiles` in `src/GoldBox.Core/Ecl/Profiles/`, resolved from the
   manifest's `vm`. The VM takes its layout, opcode and IF-skip tables from it (a pure refactor: every test and every
   `ecl-compare` capture gave the same result as before). `ecl-sotsb-1.3` decodes every SotSB block
   (`ecl-check --vm ecl-sotsb-1.3`) and runs headless (its handlers, character view and moved cells,
   `survey-sotsb.md` section 10); the game host around the VM is still PoR's (section 5.1). `ecl-cotab-1.3` (`docs/re/cotab-ecl.md`)
   decodes every Curse block and runs headless.
7. Engine saves (section 15): `EngineSaveDocument` + `PorEngineSave`. The importer converts the shipped saves
   (`saves/a.json`, `saves/j.json`), and they write the 36 original files back byte for byte. `PorGame.FromSave` loads
   either form through one path. The Client's camp Save writes engine saves, and `--save` prefers them. Schema
   `save.schema.json`; the importer's and the Client's saves read strictly. **Curse**: `CotabEngineSave` converts the
   13,149-byte file (section 15 "Curse"); the importer writes `saves/a.json`, which rebuilds the shipped save's 11 files byte
   for byte; no game loads a Curse save yet.
8. Decoded rules tables (section 12) and the rules profile (section 5.2): eight `rules/*.json` files with named fields, laid over
   `program.json`'s data segment by the engine; each rebuilds its bytes (`RULES` in the round trip, 8 files), the
   module's tables equal the program's, a changed field changes the table, and the schemas and strict reads cover them.
   The rules profile also carries each table's dimensions and the combat map's offsets; `cotab-1.3` (Curse) has seven
   of the eight files (no temple), with Curse's dimensions and `levelStats.json` without spell-slot tables but with `classLevels` (DS:3EBB, s116) and `mageSlotRows` (DS:44AB, 641 bytes, s117)
   (`re/cotab-program-tables.md`).

## 18. Open `[?]`

- JSON arrays vs a binary sidecar for large layers and raw blobs. JSON is used until size or load time says otherwise.
- Start-up: PoR's is settled (party menu, new game vs load; `docs/re/start-menu.md`). Characters made at the party
  menu are roster files (the original's `charlist.txt` plus one save party entry per character), not module data.
  Open: whether `start` should name the PoR new-game script and square (it is informational now), and the other
  games' start-up.
- DQK's 6 map-header bytes and edge rule. Settled: PoD drops the same 2-byte prefix as PoR (`survey-pod.md` section 3.1)
  and exits on RETURN with an empty stack (`survey-pod.md` section 3.4; Curse and SotSB already do, `survey-sotsb.md`).
- VM profiles beyond PoR: a SotSB profile needs the region bases and the character redirection list as profile data
  (section 5.1); the no-wrap script set is per game (PoR {0, 10}, SotSB {0, 80}; `noWrapOffMap` in `areas/` carries it).
- SotSB's new-game start: script 3 (disk 1) or 17 (disk 2), chosen by a program flag `[?]`; a load restarts the
  script whose id is in VM $4BF2. Same open question as PoR's start-up sequence.
- The zip form of a module (section 3): only folders are read so far.
- The importer does not detect the PoR release; it writes `por-1.3` / `ecl-por-1.3` (the engine supports v1.3 only).
- `source.inputs` hashes the files read (START.EXE and GAME.OVR included); a test copy with a patched
  `GAME.OVR` hashes differently from a clean install.
- Rules tables: `program.json` is still needed (reads past table ends; strings, portraits and view tables not
  decoded). The decoded row ranges (levels, races, Dexterity) are the ones PoR's classes reach, inferred from where the
  next table starts and the AD&D tables, not from a code bound `[?]`; −1 in the experience table and the cells of
  experience levels 0 and 1 `[?]`. When an editor changes a decoded table, other games' profiles need their own files.
- The Amiga overlay: HEAD's x offset (16), and the palettes of HEAD/BODY/ICON
  (table 2) and the combat icons and grounds (table 3) are inferred, not traced (docs/re/por-art-formats.md section 4).
  Client side (docs/re/por-art-formats.md section 4 "Amiga program reads"): under Amiga walls the backdrop takes the
  Amiga program's pens; RANDCOM is the Amiga set as the Amiga draws it; the party icons are built the Amiga way
  (`art/amiga/icon-colours.json`). `[?]`: the EGA → pen move of the icon colours is from the art (EGA 5 and 13, absent from the
  art, take the nearest table-3 pen by RGB, 6 and 7: a user decision); the sprite frame per
  distance and the use of the block x, y are from the art; the Amiga PIC animations are composed as the Amiga program
  composes them (XOR with the first frame) but timed with the DOS rule (the Amiga times them by poll passes). The title painting is optional (disk A's `intro`).
- Overland (section 6): what the special-location VM cells mean, and the tile file the view draws from.
- Areas: computed LOADFILES operands are listed when the code before them fixes them (PoR 3, 5, 24); block 5's
  $9AD8 is the one left `[?]` (section 6).
- Fields over raw: when an editor changes records, which wins (section 11).
- Script text translation keys (section 8).
- How a 256-colour game's screen palette is assembled from per-asset ranges (DQK, PoD art specs pending).
- FRUA hacks (replaced engine files, EXE patches): imported as data overrides where possible, reported otherwise.
