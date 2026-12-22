# Death Knights of Krynn v1.10: records (character, item, effect, map)

Session s231, lane D1. Addresses `tpov_NNNN:off` are the dkok110 Ghidra project's. Code: `DkkRecord` (join and split),
`CreatureLayout.Dkk`, `PorRecordFields.DkkCreature`, `DkkGameDirectory`, `DkkImporter`. The import from a Champions
character is survey-dkk.md section 5.1.

## 1. The character is two records

- 216 bytes (0xD8): `.GAM` in a save, `.PC` in the roster, `MON1CHA` for monsters.
- 220 bytes (0xDC), the caster part: `.WIZ`, `MON1WIZ`. In memory it is a block of its own behind the far pointer at record
  byte 0xC2. A member without spells has none: the pointer is nil and no `.wiz` is written (`tpov_005a:0abc`).
- We keep one record of 436 bytes: the 216, then the 220 at 0xD8. The pointer bytes 0xC2-0xC5 keep the program's meaning:
  nonzero = the caster part exists. `DkkRecord.HasCaster` asks, `DkkRecord.SetCaster` gives or takes it (a member who gains
  a caster class: `tpov_0061:43b6` allocates it).
- Seven MON1CHA records (26, 45, 48, 64, 65, 75, 78) hold a pointer from the run that saved them and have no MON1WIZ block.
  The monster loader `tpov_005a:19a2` clears the pointer before it looks for the block, so the join clears it too.
- The loader of a saved member, `tpov_005a:10d7`, clears 0x7D, 0x3A, 0xBD and 0xB9 but not 0xC2. The writer always keeps the
  pointer and the `.wiz` file in step, so nothing comes of it.

## 2. The 216-byte record

"Read by" names one routine that reads the byte for the stated meaning (more exist for most).

| Offset | Size | Field | Read by |
|---|---|---|---|
| 0x00 | 16 | name, string[15] | sheet `tpov_0092:006e` |
| 0x10 | 12 | six abilities, (permanent, current) pairs | sheet `tpov_0092:0aae` |
| 0x1C, 0x1D | 1, 1 | exceptional strength, current and permanent | `tpov_0092:0aae`, `tpov_00a3:2934` |
| 0x1E | 1 | hours of spell study left | camp `tpov_0057:0023` |
| 0x1F | 1 | THAC0 base (60 - value) | recalculation `tpov_00cf:0e46` |
| 0x20, 0x21 | 1, 1 | race, class | `tpov_0041:073a`, `tpov_003b:02fa` |
| 0x22 | 1 | knight order (1 Crown, 2 Sword, 3 Rose) | sheet (when level 0x4C > 0), spell gain `tpov_00e5:0000` |
| 0x23 | 1 | deity (names DS:0BAC, 12 bytes each) | sheet (level 0x45 > 0), `tpov_00e5:0000` |
| 0x24 | 1 | robe (1 White, 2 Red; names DS:0C0C, 7 bytes each) | sheet (level 0x4A > 0), moons `tpov_0057:09c7` |
| 0x25 | 1 | cure disease uses | `tpov_0092:2ee0`, `tpov_0068:26f8` |
| 0x26 | 2 | age | `tpov_004b:0264` |
| 0x28 | 1 | hit point maximum | `tpov_0038:00b0` |
| 0x29 | 1 | size | `tpov_0089:27c1` |
| 0x2A | 5 | saving throws | save roll `tpov_00c5:10f8` |
| 0x2F | 1 | movement base | `tpov_00cf:1241` |
| 0x30 | 1 | highest level | `tpov_0089:3fd5` |
| 0x31 | 1 | undead turn index | `tpov_0089:119b` |
| 0x32 | 8 | thief skills | `tpov_00e5:0b3d` writes, `tpov_0068:0ed3` reads the first |
| 0x3A | 4 | effect list | `tpov_003e:00b1` |
| 0x3E | 1 | NPC byte (bit 0x80 = NPC) | join `tpov_005a:1d90`, `tpov_003b:0506` |
| 0x3F, 0x41, 0x43 | 2 each | steel, gems, jewelry | sheet `tpov_0092:0c66`, vault `tpov_0032:000e` |
| 0x45 | 8 | levels: cleric, druid, fighter, paladin, ranger, mage, thief, knight | `tpov_0038:045f` |
| 0x4D | 8 | former levels, same order (raised by a drain) | `tpov_0068:14c7`, `tpov_00a3:2326` |
| 0x55, 0x56 | 1, 1 | gender, alignment | sheet, `tpov_0068:0362` |
| 0x57-0x5E | 2 x 4 | attacks x 2, dice, sides, bonus (primary, secondary) | `tpov_0089:0d69`, `tpov_004e:151d`, `tpov_00cf:0e46` |
| 0x5F | 1 | armor class base (60 - value) | `tpov_00cf:0e46` |
| 0x60 | 1 | strength bonus allowed | `tpov_00cf:15bd`, `:165f` |
| 0x61 | 1 | random byte; the monster id of a monster or NPC | `tpov_0061:343c`, icon `tpov_005a:1ef0` |
| 0x62 | 4 | experience | `tpov_003b:02fa` |
| 0x66 | 4 | highest experience before a drain | `tpov_0068:14c7`, Restoration `tpov_00a3:2326` |
| 0x6A | 1 | highest hit point maximum before a drain | the same two |
| 0x6B | 1 | item usability mask | `tpov_004e:151d`, `tpov_0092:1717` |
| 0x6C | 1 | rolled hit points | `tpov_0061:4da1` |
| 0x6D, 0x6F | 2, 1 | monster experience: base, per rolled hit point | `tpov_003b:00f0`, `:00e0` |
| 0x70-0x73 | 1 each | icon head, body, order (slot), size | `tpov_005a:078f` |
| 0x74 | 6 | icon colours, two nibbles each | `tpov_005a:078f` |
| 0x7A | 1 | creature type flags | `tpov_00a3:4c8a`, `tpov_0089:3fd5` |
| 0x7B | 1 | creature type flags, second byte (bits 1 and 8 tested) | `tpov_0068:1145`, `:27e6` |
| 0x7C | 1 | item count | `tpov_0092:2a0a` |
| 0x7D | 4 | item list | `tpov_002f:1bdd` |
| 0x81 | 52 | thirteen readied-item pointers | `tpov_004e:0ccc` |
| 0xB5 | 1 | hands used | `tpov_0092:1717` |
| 0xB6 | 1 | saving throw bonus of the readied items | `tpov_00c5:10f8` |
| 0xB7 | 2 | encumbrance | `tpov_009d:0054` |
| 0xB9 | 4 | next member | `tpov_002f:02af` |
| 0xBD | 4 | the fight's own block | `tpov_003b:0000` |
| 0xC1 | 1 | magic resistance (percent) | `tpov_00c5:04d2`, `tpov_0089:43cf` |
| 0xC2 | 4 | caster part | section 1 |
| 0xC6 | 1 | able to train (set by the check `tpov_00cf:38c7`); the name is shown in another colour | `tpov_00cf:1b3b` |
| 0xC7 | 1 | status (names DS:0C83, 13 bytes each) | `tpov_0038:01fc` |
| 0xC8, 0xC9, 0xCA | 1 each | in play, hostile, autocombat | `tpov_002f:1ca2`, `tpov_003b:0000`, `tpov_004b:076c` |
| 0xCB, 0xCC, 0xCD | 1 each | THAC0, armor class, rear armor class (60 - value) | sheet `tpov_0092:0751`, `tpov_0041:073a` |
| 0xCE-0xD5 | 2 x 4 | attacks x 2, dice, sides, bonus in force | `tpov_0089:0eaf`, `:014f`, `tpov_0068:2448` |
| 0xD6 | 1 | hit points | `tpov_0038:02a0` |
| 0xD7 | 1 | movement in force | `tpov_002f:1452` |

Gone since Champions: silver, copper, bronze, platinum, the second NPC byte, the level at change, the two drain bytes (a drain
now keeps 0x4D, 0x66 and 0x6A), the portrait bytes and the sweep level.

0x5E and 0xD5 (secondary bonus): no read by a constant offset exists, only indexed access to the pair (base 0x5D and 0xD4),
so the meaning comes from the layout (Champions' order). The table was checked field by field; a sweep for reads of bytes it does not name
was not made.

## 3. The caster part (220 bytes, joined at 0xD8)

| Offset | Size | Field | Read by |
|---|---|---|---|
| 0x00 | 74 | memorised spells (id, bit 0x80 while being studied) | camp `tpov_0057` |
| 0x49 + id | 114 | known spells, ids 1..0x72 (0x4A-0xBB) | `tpov_00e5:0000` writes, `tpov_0057` reads |
| 0xBC | 8 | cleric spells per level 1-8: clerics, paladins above level 8, knights from level 6 (not Crown) | `tpov_0057:2537` |
| 0xC4 | 8 | druid spells: rangers above level 7 | `tpov_0057:2537` (0xC5) |
| 0xCC | 8 | a third list: cleared and shown with the others, filled by no class | `tpov_0057:09c7` |
| 0xD4 | 8 | mage spells: mages, rangers above level 7 | `tpov_0057:09c7`, `tpov_00a3:0a4e` |

`tpov_00e5:0000` clears the four lists (0x20 bytes) and fills them from the level tables: a cleric's from DS:7673 (deities
above 4 use the second table), a mage's by robe, a knight's by order.

## 4. Items, effects, templates

- Items are 63 bytes in memory, in `.JNK`, in the vault and in `MON1ITM` (Champions' record, `PorRecordFields.Item`).
- Effects are 9 bytes (`PorRecordFields.Effect`).
- `ITEM0.DAX` block 1: 96 templates of 17 bytes, an item's bytes 0x2E-0x3E (PoD's file; `PorRecordFields.PodItem`), to
  `records/itemTemplates.json`. There are no `ITEM1`-`ITEM3` files, so no treasure lists.
- `ITEMS`: Champions' file (2-byte header, 128 x 16). It differs from Champions' from byte 640 on.

## 5. Monsters

64 records, all in `MON1CHA`: the loader builds the name from the constant 1 whatever the disk is (`tpov_005a:19a2`). Fourteen
have a caster part, 17 an item list, 52 an effect list. A monster's id goes into 0x61 (`tpov_005a:1d02`).

## 6. Maps

`GEO1`-`GEO3`, 19 blocks of 1,026 bytes. The loader `tpov_00f7:111b` tests the size 0x402 and copies four planes of 256
bytes from offset 2; the first word is not looked at (it is not 0x0400 as in the older games). The planes are Champions':
walls north and east, walls south and west, events, passage bits (readers `:0513`, `:0616`, `:03e4`). Off the map the three
readers give 0 while the script DS:DB6C is 0 or 0x50 and wrap otherwise.
