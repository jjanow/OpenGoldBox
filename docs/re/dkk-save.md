# Death Knights of Krynn v1.10: saves and vault

Session s231, lane D1. Code: `DkkSaveGame` (the program's writer and loader), `DkkEngineSave` (engine save, both ways),
`DkkVault`. Addresses are the dkok110 Ghidra project's.

## 1. `SAVGAMx.PTY`, 2,913 bytes (x = A..J)

Writer `tpov_005a:2808`, loader `tpov_005a:1ef0`. PoD's save has the same name and 1,364 bytes.

| Offset | Size | Content |
|---|---|---|
| 0x000 | 1 | disk, DS:98A2 |
| 0x001 | 0x400 | cells $4B00-$4EFF, one byte each |
| 0x401 | 0x400 | cells $7C00-$7FFF |
| 0x801 | 0x200 | cells $7A00-$7BFF |
| 0xA01 | 5 | x, y, facing, wall ahead, event byte (DS:C073-C077) |
| 0xA06 | 1 | previous game mode, DS:8C4F |
| 0xA07 | 1 | game mode, DS:8C4E |
| 0xA08 | 16 | four wall-set slots, word id and word slot each (DS:C078 + 4k; -1 = empty) |
| 0xA18 | 1 | members |
| 0xA19 | 328 | eight string[40] file stems, `CHRDAT` + letter + number; after each stem whatever the stack held |

No script bytes. The script is cell $4BF2 (0 in the shipped save: a new game).

The writer first stores the game speed in $4BFC, pictures x 2 + animation in $4BFF and the disk in $7F12.

## 2. The members' files

Writer `:0abc`. `.GAM` = 216 bytes. `.WIZ` (220), `.JNK` (63 per item) and `.EFF` (9 per effect) are erased and written again
only when there is something to write. The same routine writes a roster character with the record in `.PC`. After a save
the roster files of every member are erased (`:09dc`). The side files of a slot's older, larger party stay on the disk: only the stems being
written are erased.

Checked with the program (s232, `tools/scripts/dkk_save_oracle.py`, `DkkSaveProgramTests`): every file of 120 saves byte for byte (heap pointers
as 0), 80 loads, 120 vaults, 100 monster loads; Add's lists `:0342` / `:0000` on 200 folders (`DkkRosterScanProgramTests`).

The previous-mode byte 0xA06 of a camp save: the camp sets DS:8C4E = 2 and leaves DS:8C4F, and ours writes the memory's previous mode. Compared
with the game's camp routine `0057:3106` in 80 cases (`DkkCampMenuProgramTests`).

## 3. The loader

1. The file as in section 1. DS:8C52 and DS:8C54 from $4BFF, DS:8C3D from $4BFC, $7F3E := 0.
2. Per stem whose record exists: LoadChar `:10d7` (record with 0x7D, 0x3A, 0xBD, 0xB9 cleared, `.WIZ`, items, effects; then
   the recalculations `tpov_00cf:0e46`, `tpov_00c5:16d8(0, record)`, `tpov_00e5:050b`), and the join `:1d90` (lowest free icon
   slot in 0x72, $7F3E + 1, the class step again for an NPC).
3. The disk from $7F12. With $4BE6 = 0 BIGPIC 112. Else, when slot 0's id is above 0, the map $4BC5 and slot 0's wall set.
4. The game mode := 0.

Different from Champions: only the first wall-set slot is loaded again, and the saved game mode does not become the
previous one (Champions does `4B4A := 4B49`; here DS:8C4F stays as the file has it).

Loading a Champions save (DS:C468 = 0) reads only the bank word, the member count and the names: survey-dkk.md section 5.1.

## 4. The vault

`VAULTx.DAT` beside each save, `tmpvault.dat` while it changed: three dwords (steel, gems, jewelry, DS:BE58), then 63-byte
items while whole ones come. Reader `:2e1d`, writer `:302d` (sets DS:FB78 = changed), menu `tpov_0032:000e`. PoD's file.

- The reader takes `tmpvault.dat` when DS:FB78 is set, else the file of slot DS:FB79 (Q at the start: no file).
- No file: no items, and the money is 0, or the bank word $4C33/$4C34 x 100 steel when that is not 0 (CS:3009-3020).
  The bank word comes from a Champions save, so the old bank's money is waiting in the vault.
- The save writer: vault changed = the slot's file is erased and `tmpvault.dat` renamed onto it; else, for another slot than
  the current one, the current vault is read and written under the new letter; else nothing. (`PodVault.SaveStep`.) Then
  DS:FB79 := the letter, DS:FB78 := 0.

## 5. The engine save

`EngineSaveDocument` with the block `dkk` (`DkkSaveLayout`: slot, disk, modes, four wall-set slots, members, name slots,
vault). The regions are stored with 8-bit cells, one byte per cell. A member's `raw` is the joined 436 bytes. HP above 255
is `hitPoints` beside the record, as in every game. `goldbox-import save-export` and `save-import` know the format.

The shipped save (25 files) comes back byte for byte. That holds while the pointer at 0xC2 and the `.WIZ` file agree, as the
writer always leaves them: for a `.GAM` with a pointer and no `.WIZ` the join clears the pointer, for a `.WIZ` beside a nil
pointer it sets it, and the `.GAM` written back differs in those bytes. A shipped save with a file of a wrong size is left
out of the import with a warning.
