# Pools of Darkness (DOS v1.10): the save codec

The files of a saved game and the code that reads and writes them (`PodSaveGame`, `PodVault`, `PodEngineSave` in
`src/GoldBox.Data/Module/Pod/`; tests `PodSaveGameTests`). The writer and loader themselves are in `pod-ecl.md`
section 4; this file adds the member files and the vault. Addresses: `tpov_NNNN:off` in the pod110 Ghidra project;
the bodies were read with objdump on the export's `image.bin` (Ghidra stops after the string calls it takes for
no-return). Unknowns are marked `[?]`.

## 1. The files of slot x

| File | Size | Writer | Reader |
|---|---|---|---|
| `SAVGAMx.PTY` | 1,364 | `tpov_006e:2989` (`:2c6b`–`:2dfe`) | `tpov_006e:239d` onwards |
| `CHRDATxn.SAV` | 510 (0x1FE) | `tpov_006e:0ad8` (`:0eb2`) | `tpov_006e:10ba` (opened `:11f3`) |
| `CHRDATxn.THG` | n × 63 | `:0ad8` (`:0f47`–`:0f93`) | `:10ba` (`:15f9` exists?, reads `:167b`…) |
| `CHRDATxn.EFX` | n × 9 | `:0ad8` (`:0fc6`–`:1069`) | `:10ba` (`:18e4` exists?, reads `:1956`…) |
| `VAULTx.DAT` | 12 + n × 63 | `tpov_006e:3314` | `tpov_006e:30b1` |

x = A..J from the slot menu, Z for the automatic save (PROGRAM 1; directory DS:8750, else DS:93D4). The program
writes the names in lower case (`savgam`, `.pty`, CS:0A95 `.sav`, CS:0ACE `.thg`, CS:0AD3 `.efx`, CS:30A6 `vault`,
CS:30AC `.dat`); the codec uses upper case, which DOS treats the same.

## 2. `SAVGAMx.PTY`

As `pod-ecl.md` section 4.1; the BlockWrite order was re-read (`:2c77` 0x400 from DS:87F8, `:2c8a` 5 from DS:A9F3,
`:2ca2` 1 from DS:880D, `:2cba` 1 from DS:880C, `:2cd2` 2 from DS:A9F8, `:2cea` 2 from DS:A9FA, `:2ddd` the count,
`:2df6` 0x148 name bytes).

| Offset | Size | Field (codec) |
|---|---|---|
| 0 | 1024 | `Globals`: cells $0001–$0400 (engine save region `globals`); `ScriptId` = byte 0x15 |
| 1024 | 5 | `Position`: x, y, facing, DS:A9F6 (wall ahead), DS:A9F7 (the engine save's `eventByte` slot: the square's event byte, `pod-ecl.md`) |
| 1029 | 1 | `PreviousMode` (DS:880D) |
| 1030 | 1 | `Mode` (DS:880C) |
| 1031 | 2 | `WallSetBlock` (DS:A9F8, signed) |
| 1033 | 2 | `WallSetArgument` (DS:A9FA) : the wall slot, always 0 (`pod-view3d.md`) |
| 1035 | 1 | `MemberCount` (at most 8) |
| 1036 | 328 | `NameSlots`: 8 × string[40], stack leftovers after each stem kept raw |

The shipped slot A: x 7, y 13, facing 0, previous mode 4, mode 0, wall-set block 0, six members `CHRDATA1..6`,
script id 0 (a new game).

The writer's port (`PodSaveGame.Build`) writes zeros where the program leaves stack bytes; the rest equals the shipped
file. With its trim argument it first drops the members past global byte 0x1F (`tpov_0075:3770`).

The loader's decisions (`PodSaveGame.Load`, no VM work): DS:8811 := 1 only for save kind 1; DS:D925 := the letter;
in 3D (global byte 0x21 ≠ 0) with DS:A9F8 > 0 the map and wall set (A9F8, A9FA) are reloaded, outdoors
`tpov_0111:0b1c`; kind 2 (slot Z) erases the `.PTY` after reading, and the member loader erases the member's files
after reading each: `.sav` (`:156c`), `.thg` (`:18a7`) and `.efx` (`:1a30`).

## 3. The member files (`tpov_006e:0ad8(stem, record)`)

- A room check first: 0x1FE + 63 per item (list head 0x1A7, next at item +0x2A) + 9 per effect (list head 0x143, next
  at effect +5) against the free space of the save drive (`:0b33`–`:0bfd`); "Put save disk in" otherwise.
- With an empty stem the name comes from the character's name (`:0c3a`–`:0c8e`; the roster save, not the saved game), and the record file is `.pc` (CS:0A8F), not `.sav` (s176, `pod-characters.md` section 1).
- `stem.sav`: 0x1FE bytes, the record as in memory (stale list pointers included).
- `stem.thg`: erased (`:0ef0`), then, only when 0x1A7 is not nil, every item's 0x3F bytes in list order. No containers
  (SotSB's 0x49 bundles have no counterpart here).
- `stem.efx`: erased (`:0fc6`), then, only when 0x143 is not nil, every effect's 9 bytes in list order.

So an empty list leaves no file; the codec writes none and reads an absent file as an empty list. The loader
`tpov_006e:10ba(name, record, 1, 1)` (`retf` at `:1a72`) gets the name with `.sav` (the directory DS:93D4 for kind 1,
DS:8750 for kind 2, DS:92D4 with `.stf` / `.sfx` for a Silver Blades save, `:10d5`–`:1193`), reads the record, zeroes
the list heads 0x1A7 / 0x143 and the pointers 0x1E3 / 0x1E7 (`:1571`–`:15a8`), cuts the extension off the name
(`:15ad`–`:15c8`), then reads `.thg` when it is there (`:15f9`) in 63-byte reads while whole ones come (`:167b`,
`:1680`) and `.efx` likewise in 9-byte reads (`:1956`, `:195b`), relinking each list. The record's item count 0x1A6
equals the `.THG` items in the shipped save. What the program does with a missing `.sav` (the open at `:11f3` and
its disk prompt) was not followed (file handling, machine artifact s193); the codec skips such a member.

`tpov_006e:09f2(record)`, called per member by the writer and the loader, erases the member's **roster** files:
DS:93D4 + the stem of the character's name (`0x5c3:0677`) + `.pc`, `.thg`, `.efx` (CS:09E4 / 09E8 / 09ED;
`:0a46`, `:0a65`, `:0a84`), as SotSB's `tpov_00f8:0c33`. Host file operation; not in the codec. The engine save keeps the records raw with
`PorRecordFields.PodCreature` / `Item` / `Effect` fields as views.

## 4. The vault (`VAULTx.DAT`, `tmpVault.dat`)

The vault is the treasure buffer saved to a file:

| Offset | Size | Content |
|---|---|---|
| 0 | 4 | dword DS:A7BE: platinum |
| 4 | 4 | dword DS:A7C2: gems |
| 8 | 4 | dword DS:A7C6: jewellery |
| 12 | n × 63 | the items of the treasure list DS:A7CA, in list order (next pointer +0x2A stale) |

- The names: `tpov_004f:02d6`–`:02fd` adds the record's money word 0x14B + 2k to dword DS:A7BE + 4k, k = 0..2, and
  0x14B / 0x14D / 0x14F are platinum, gems and jewellery in `PorRecordFields.PodCreature`. TREASURE (`tpov_0040:13e0`)
  adds its three values in the same order. `tpov_004f:044d`–`:048c` weighs them 2, 250 and 2,200: the after-combat experience share (`tpov_004f:0247`, ported as `PodAfterCombat.Share`; the award `:051d` adds it to each member's +0x172).
- Writer `tpov_006e:3314(name)`: a room check (12 + 63 per item), then BlockWrite 12 bytes from DS:A7BE and each item's
  0x3F bytes (`:33fd`–`:3467`); sets DS:D924 := 1.
- Reader `tpov_006e:30b1`: the name is `tmpVault.dat` (CS:3099, directory DS:93D4) when DS:D924 ≠ 0, else directory +
  `vault` + DS:D925 + `.dat` (DS:8750 for slot Z). If the file is there: 12 bytes to DS:A7BE, then 63-byte reads while
  whole ones come, each appended to DS:A7CA. A missing file reads nothing: the treasure keeps what it held (file handling, machine artifact s193)
  (not run). Slot Z's vault is erased after reading (`:32aa`–`:32b7`).
- The vault menu `tpov_0046:000e` (COMBAT's no-monster branch with global byte 0x30 = 1) loads it with `:30b1` and
  writes it back as `tmpVault.dat` (`:025e`–`:026d`).
- The save writer (`PodVault.SaveStep`): DS:D924 ≠ 0 → `VAULTx.DAT` erased and `tmpVault.dat` renamed onto it; else
  DS:D925 ≠ x → `:30b1` reads slot D925's vault and `:3314` writes it as x's; else nothing.
- The shipped `VAULTA.DAT` is 12 zero bytes: no money, no items.

The engine save keeps the slot's vault in `pod.vault` (null when the file is absent) and writes it back byte for byte.
The running game holds it in `PodGame.VaultFile` (s202): a load brings the save's, the vault screen reads and writes it,
each save takes it along, a new adventure has none. That is the save step's result without the working file.

## 5. Formerly open

- DS:A9F7 (position byte 5): the square's event byte; DS:A9FA (the wall-set argument): the wall slot, always 0.
- The loader with a missing `.sav` (`:11f3`) and the vault reader with a missing file: file handling (machine
  artifact, s193).
- The value weights 2 / 250 / 2,200 (`tpov_004f:044d`): the after-combat experience share, `PodAfterCombat.Share` (s215).
- (Closed s176: the Silver Blades import path of `:10ba`, DS:AE83 = 0: `pod-characters.md` section 2.)
