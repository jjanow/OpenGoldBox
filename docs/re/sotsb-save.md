# Secret of the Silver Blades: the save game (DOS v1.3)

Read whole in Ghidra (project `sotsb13`, s154): the writer `tpov_00f8:2fab` (OVR ≈0x26AE0), the loader
`tpov_00f8:2813` (OVR 0x2647D), LoadChar `tpov_00f8:1ceb`, the join `tpov_00f8:2676`, the member writer
`tpov_00f8:0da0`, the roster erase `tpov_00f8:0c33`, the room count `tpov_00f8:2de3`, the new-game reset
`tpov_00a1:07c2`. Code: `GoldBox.Data.Module.Sotsb.SotsbSaveGame`, `SotsbEngineSave`; host `PorGame.Sotsb.cs`;
tests `SotsbSaveGameTests`.

Note for reading the unit in Ghidra: a near call backwards across the 64 KB boundary is resolved 0x10000 too far
(`CALL` at `:2cb9` shows `4dd4:1873`; the real target is `tpov_00f8:0c33`). The same holds for `FUN_4dd4_1133`
(= `:04f3`), `FUN_4dd4_160a` (= `:09ca`), `FUN_4dd4_19e0` (= `:0da0`), `FUN_4dd4_2003` (= `:13c3`).

## 1. `SAVGAMx.DAT` (5,469 bytes)

Curse's file without the 7,680-byte script area (survey-sotsb.md §6):

| Offset | Size | Content |
|---|---|---|
| 0 | 1 | DS:7420, the disk (the writer first copies it into $7F12) |
| 1 | 2048 | $4B00–$4EFF (DS:67C6), one u16 per address |
| 2049 | 2048 | $7C00–$7FFF (DS:67CA) |
| 4097 | 1024 | $7A00–$7BFF (DS:67CE) |
| 5121 | 5 | DS:89D7–89DB: x, y, facing, wall ahead, event byte |
| 5126 | 1 | DS:67E8, the previous game mode |
| 5127 | 1 | DS:67E7, the game mode |
| 5128 | 12 | Wall-set slots k = 1..3: id word DS:89D8 + 4k, slot word DS:89DA + 4k (id −1 = empty) |
| 5140 | 1 | Member count |
| 5141 | 328 | 8 × string[40]: `CHRDAT` + letter + Str(n), stack leftovers after each |

The mode order is DS:67E8 then DS:67E7 in both the writer and the loader (Curse's DS:4FD4 / 4FD3 in the same places).

**Writer** `tpov_00f8:2fab`: the slot menu ("Save Which Game: ", A..J), DS:8DBA = 1, `:04f3` once (a gate `[?]`
not read; returns when false), the room test (0x1408 when the file is new, plus `:2de3`: 0x1B7 a member, 0x43 an
item, 9 an effect; DiskFree as Curse's), then $4BFC := DS:67D6, $4BFF := DS:67EB × 2 + DS:67ED, $7F12 := DS:7420
(stored straight into the cell: an ECL write of $7F12 would set the disk from it, OVR 0x9EC6), the file as above,
then per member `:0da0(stem, record)` and the roster erase `:0c33`, then DS:7523 := 1.

**Loader** `tpov_00f8:2813`:
1. DS:8DBA = 1; `:04f3` (returns at once when false); the slot list from the `SAVGAMx.DAT` files present.
2. DS:67F0 := 1 `[?]` (the new-game reset clears it; its readers not read), then reads the file as above. Then DS:67EB := $4BFF shr 1, DS:67ED := $4BFF and 1 `[?]` (what the two bytes are: not
   read; Curse keeps pictures / animation there), DS:67D6 := $4BFC low byte (the game speed), $7F3E := 0.
3. Per name slot n = 1..count: when `<stem>.SAV` exists, LoadChar into a new 0x1B7 record, the join, then `:04f3`
   again (returns when false).
4. Per member `:0c33`: the roster files `NAME.WHO`, `.STF`, `.SFX` erased (the host's, under ROSTER DELETES).
5. DS:7D38 := the list head; per member the combat icon: `:09ca(1)` when 0xFF < 0x80, else `tpov_0195:01cf(0x155,
   0x12B, "CPIC")` (display).
6. DS:7420 := $7F12 low byte. With $4BE6 = 0: BIGPIC 121 (`tpov_0178:08a2(0x79)`). Else the map $4BC5
   (`tpov_017e:130a`) when DS:89DC > 0, and each slot whose id > 0 (`tpov_017e:101b(id, slot)`). **No test of the saved
   game mode** (Curse's loader has one).
7. Display (`root:733f`, `tpov_016b:0d08`); DS:67E8 := DS:67E7; DS:67E7 := 0.

The script area is never touched: the area loop (`sotsb-party.md` §4) reloads $4BF2 by id from DS:7420 (17 on disk 2
for $4BF2 = 0). The shipped `SAVGAMA.DAT` is such a new-game save ($4BF2 = 0, disk 1, $4BE6 = 1, six members).

## 2. The member files

- **`CHRDATxn.SAV`**: the 439-byte record as in memory.
- **`CHRDATxn.STF`** (items): **67-byte records (0x43)**, not 63 as survey §5 had it; `:2de3` counts 0x43 too. A
  record whose +0x2E = 0x49 is followed by +0x39 more records, its contents, chained at +0x3F in memory `[?]` (what
  that type is). The writer writes each container followed by its contents; the loader reads them the same way.
- **`CHRDATxn.SFX`** (effects): 9-byte records.
- The writer erases the side file of an empty list and writes none. The roster's record is `NAME.WHO` (`:0c24`).

**LoadChar** `tpov_00f8:1ceb` with DS:8DBA = 1: the record read; 0x6D := 1 when 0x114 ≥ 1 (signed), or when 0x101 = 3
and `tpov_0164:0d6b` (0xEF, signed, below `tpov_0164:0cf9`: with 0x6B = 6 the first non-zero of 0x111–0x116, 0x117
when all are 0; else 0); the pointers 0x161 (items), 0xFB (effects), 0x1A1 `[?]`, 0x19D (next) zeroed; `.STF` read
(each item's +0x2A zeroed; a container's +0x3F chain ends zeroed), `.SFX` read (+5 zeroed); then `tpov_0151:2141`
and `tpov_0164:0366` (the VM's `SotsbStatRecalc` / `SotsbClassRecalc`, not ported `[?]`). DS:8DBA = 0 is the import
of a 0x1A6-byte Curse record (other steps, `:13c3`): not ported.

**Join** `tpov_00f8:2676`: 0x155 := 0xFF; appended to DS:7D3C, made current; 0x155 := the lowest of 0..7 no member
holds; $7F3E + 1; `tpov_0164:0366` when 0xFF ≥ 0x80.

## 3. The new game (`tpov_00a1:07c2`)

$4B00, $7C00, $7A00 and the script area cleared; $4CF4 := 2, $4BE6 := 1, $4BF2 := 0; DS:89D7 = 7, 13, facing 2;
slot 1 = (0, 1), slots 2–3 = (−1, −1); DS:67D6 := 4; DS:7420 := 1; $7F3E := 0; DS:67E7 := 4, DS:67E8 := 0; many
screen and list globals cleared (not modelled). The area loop then sets disk 2 and starts script 17 (demo: disk 1,
script 3).

## Open `[?]`

- DS:67EB / DS:67ED ($4BFF): meaning not read.
- Record 0x1A1 (a zeroed pointer), 0x6D, 0x114, 0x101, 0xEF, 0x6B: meanings not read (the test is ported as bytes).
- Item type 0x49 (container) and its +0x39 count / +0x3F chain.
- `:04f3` (the gate before and between members) and `:09ca` (the icon of a non-NPC): not read.
- DS:67F0 (set by the loader, cleared by the new game): not read.
- The roster stem rule (`root:6a4a`) is taken as Curse's; not re-read.
- `tpov_0151:2141`, `tpov_0164:0366`: not ported (diagnostic on load).
