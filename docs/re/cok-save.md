# Champions of Krynn: the save game (DOS v1.2)

Read in Ghidra (project `cok12`, s218): the writer `tpov_009e:22de` (strings from `:21d7`, "Save Which Game: "), the
loader `tpov_009e:1b34` (strings from `:1ac0`, "savgam"), LoadChar `tpov_009e:11e5`, the join `tpov_009e:1989`, the
member writer `tpov_009e:0bed`, the roster erase `tpov_009e:0a80`, the room count `tpov_009e:2108`, the disk gate
`tpov_009e:0555`. Code: `GoldBox.Data.Module.Cok.CokSaveGame` (the file), `CokEngineSave` (↔ the engine save,
`EngineSaveDocument.Cok`, SotSB's layout block); `CokImporter` writes the shipped save as `saves/a.json`. Tests
`CokSaveGameTests`.

**Result (s218): SotSB's file, byte for byte the same layout** (`sotsb-save.md` section 1), with CoK's data-segment
addresses. CoK is the earliest game with this shape (no script bytes, survey-cok.md section 6). The shipped
`SAVGAMA.DAT` and its eighteen member files round-trip through the engine save byte for byte.

## 1. `SAVGAMx.DAT` (5,469 bytes)

| Offset | Size | Content |
|---|---|---|
| 0 | 1 | DS:5782, the disk (the writer first copies it into $7F12) |
| 1 | 2048 | $4B00–$4EFF (far pointer DS:4B28), one u16 per address |
| 2049 | 2048 | $7C00–$7FFF (DS:4B2C) |
| 4097 | 1024 | $7A00–$7BFF (DS:4B30) |
| 5121 | 5 | DS:6D85–6D89: x, y, facing, wall ahead, event byte |
| 5126 | 1 | DS:4B4A, the previous game mode |
| 5127 | 1 | DS:4B49, the game mode |
| 5128 | 12 | Wall-set slots k = 1..3: id word DS:6D86 + 4k, slot word DS:6D88 + 4k (id −1 = empty) |
| 5140 | 1 | Member count (counted along the party list DS:609A, next pointer at record +0x17F) |
| 5141 | 328 | 8 × string[40]: `CHRDAT` + letter + Str(n), stack leftovers after each |

The shipped save: disk 1, $7F12 = 1, $4BF2 = 0 (a new game), $4BE6 = 1, $4BFC = 4, $4BFF = 3, position
`07 0d 00 00 00`, modes 0 / 0, wall sets (0, 1), (−1, −1), (−1, −1), six members `CHRDATA1`–`CHRDATA6`; the name
slots hold menu text after the stems ("Please Wait", "Choose a function"), the writer's stack.

**Writer** `tpov_009e:22de`: the slot menu ("Save Which Game: ", "A B C D E F G H I J"), DS:713E := 0, the disk gate
`:0555` (returns when false), the room test (0x1408 when the file is new, plus `:2108`), "Saving...Please Wait",
then $4BFC := DS:4B38 (game speed), $4BFF := DS:4B4D × 2 + DS:4B4F, $7F12 := DS:5782 (stored straight into the
cells), the file as above, then per member `:0bed(stem, record)` and `:0a80` (the roster erase), then DS:5885 := 1.
Errors print "Unexpected error during save: ".

**Loader** `tpov_009e:1b34`: DS:713E := 0, the disk gate, the slot list from the `savgam<A..J>.dat` files present
("Put save disk in " when none), DS:4B52 := 1, the file as above; then DS:4B4D := $4BFF shr 1, DS:4B4F := $4BFF and 1,
DS:4B38 := $4BFC's low byte, $7F3E := 0; per name slot whose `<stem>.sav` exists: GetMem(0x199), LoadChar, join
(returns if the disk gate fails); the roster erase per member; per member the combat icon (`tpov_009e:0817(1)` when
+0xE7 < 0x80, else `tpov_011f:01d0(+0x137, +0x115, "CPIC")`); DS:5782 := $7F12's low byte; with $4BE6 = 0 BIGPIC
121 (`tpov_0105:07ed(0x79)`), else the map $4BC5 (`tpov_010b:130d`) when the first wall-set id is above 0 and each
wall set whose id is above 0 (`tpov_010b:1025`); last DS:4B4A := DS:4B49, DS:4B49 := 0. SotSB's order step for step.

## 2. Member files

`CHRDATxn` + `.sav` / `.stf` / `.sfx` (the program's strings are lower case: `:1b2a`, `:11db`, `:11e0`).

- `.sav`: the 409-byte record (`cok-records.md`, `CreatureLayout.Cok`).
- `.stf`: the items, **63 bytes each** (SotSB's are 67). LoadChar reads them while a whole one is read, each one's
  +0x2A next pointer zeroed; **no container rule** (SotSB's +0x2E = 0x49 bundle is not in CoK).
- `.sfx`: the effects, 9 bytes each, +5 next pointer zeroed.

**LoadChar** `tpov_009e:11e5`: the record cleared, then (with DS:713E = 0) read whole; the list pointers zeroed:
0x143 items, 0xE3 effects, 0x183 (the fight's own block), 0x17F next (four bytes each); then `.stf` and `.sfx` as above; then
`tpov_00e6:0d20(record)` and `tpov_00f7:0433(record)` (the stat and class recalculations; `CokSaveGame.LoadChar`
runs `EclVm.CokStatRecalc` and `CokClassRecalc`). Unlike SotSB's there is
no 0x6D (paladin) step. **Join** `tpov_009e:1989`: +0x137 := 0xFF, appended to the list at DS:609A, made current
(DS:6096), +0x137 := the lowest icon slot 0..7 no member holds, $7F3E + 1, and `tpov_00f7:0433` again for an NPC (+0xE7 at
least 0x80); read s221 (`CokSaveGame.Join`, also Add's join).

The member writer `:0bed` sums 0x199 + 0x3F per item + 9 per effect for the room count; an empty list's file is left
out (the shipped CHRDATA1 has no `.sfx`).

## 3. Not here

- The roster `*.who` (`:0a72`, the erase at `:0a80`) and the save-disk label "CHAMP" (OVR 0x1DBB2): noted only; the
  character manager and transfer are G7.
- Loading into the VM: `PorGame.FromCokSave` (the area loop: `cok-ecl.md` section 7.13); `CokSaveGame` is a codec, with
  `LoadRecord`, `ReadItems`, `ReadEffects` and `Load()` (what the loader reads after the memory) for the port.
- The item record's fields (63 bytes; PoD's size): Curse's layout (`cok-items.md`), kept raw in the engine
  save. The records' fields come from `PorRecordFields.CokCreature` (lane-owned, `cok-records.md`).
