# Creature record, items, effects and saves (Curse of the Azure Bonds, DOS v1.3)

Status: **layout verified** on every creature record shipped with CotAB DOS v1.3 (81 monster records
in `MON1CHA.DAX`..`MON6CHA.DAX`, the 6 characters of the shipped save `SAVE\CHRDATA1-6.SAV`), on files the program
wrote in DOSBox-X (six PoR imports, a save with items), and by reading the program's own copy routines (the PoR
import copies the 285-byte PoR record into this one field by field, so most offsets below are pinned by code, see
`cotab-por-import.md`). Anything that only one source claims was once flagged unknown; none are left (s151).

Tool: `tools/scripts/gbchar_cotab.py` (`char`, `items`, `effects`, `savegame`, `monsters`, `check`, `convert-por`,
`verify-import`). PoR counterpart: `character-format.md`, `save-format.md`, `item-format.md`.

## Sources

- The CotAB v1.3 program (START.EXE sha256 `42fcefd6…`, GAME.OVR `656eae90…`), read with the retrore/Ghidra project
  `~/snap/ghidra/common/cotab13` (README there: address mapping). Addresses below: `tpov_NNNN:off` = GAME.OVR overlay
  unit and offset (`bin/cotabaddr` gives the file offset), `root:off` = START offset in the EXEPACK-expanded image,
  `DS:off` = data segment (paragraph 0x0ABE).
- talonius/curse-of-the-azure-bonds (`src/types.pas` `TCreature`, `src/saveload.pas`, `src/classcal.pas`,
  `src/charhlp.pas`, `src/chargen.pas`): a Turbo Pascal reconstruction whose build hashes equal our v1.3 START.EXE and
  GAME.OVR. No license: read only, nothing copied; every fact used here was checked against the program or the files.
- simeonpilgrim/coab (`Classes/Player.cs`): C# port, record size 0x1A6 agrees. Reference only.
- GBC `formats.zip` (Gold Box Companion offsets per game). Reference only.

## Files

| File | Size | Content |
|---|---|---|
| `SAVGAMx.DAT` | 13,149 | Game state + the list of party files (below). `x` = save slot A..J |
| `CHRDATxn.SAV` | 422 | Creature record of party member n (1..8), written raw from memory |
| `CHRDATxn.SWG` | k × 63 | The member's items, in list order. **Absent** when the member has none. (PoR: `.ITM`) |
| `CHRDATxn.FX` | k × 9 | The member's effects, in list order. **Absent** when there are none. (PoR: `.SPC`) |
| `NAME.GUY` (+ `.SWG`, `.FX`) | 422 | Roster character (Create, Remove, Drop's save). `NAME` = the character name cleaned (below) |

- **No roster list file.** The Add menu (`tpov_00a7:3648`) builds its list by scanning the save folder
  (`tpov_00a1:008b`, called from `:0465`): for Curse `*.guy` of exactly 422 bytes; for Pool `*.cha` then `*.sav` of
  exactly 285 bytes; for Hillsfar `*.hil` of 188 bytes (sizes DS:0511, name offsets DS:0508, flag offsets DS:050B).
  The name shown is read from the file (offset 0; Hillsfar 4). A file whose byte at the flag offset is above 0x7F
  (CotAB 0xF7 / PoR 0x84 = the NPC byte) is left out, as is one whose name equals a party member's. A Pool `.sav` file
  with an 8-character stem gets a saved-game note and the stem's 7th letter (the slot) after its name.
- **File-name clean-up** (`root:61ea`): removes space and `. * , ? / \ : ; |` (the 10 characters at DS:0C9A), keeps the
  first 8 characters, upper case. Used for roster file names and for the side files of a Pool import.
- **Item file**: `.swg`, **effect file**: `.fx` (literals in `tpov_00a1` at 0x0C82..0x0C8F, 0x0DF3..0x0DFB,
  0x226B..0x227F). Write (`SaveChar` `tpov_00a1:0dfc`): the record, then `.swg` deleted and rewritten if the item list is
  not empty, the same for `.fx`.
- **Save folder**: the third line of `CURSE.CFG` (with a trailing backslash; the installer's default is the game
  drive's `SAVE` folder). `CURSE.CFG` lines: video letter, sound letter, save path, intro letter (talonius
  `gameboot.pas`; seen when the test copy's file was read by the program).
- **Roster deletes**: LoadGame (`tpov_00a1:37b5`, call at 0x3C72) and SaveGame (`:3f5e`, call at 0x4461) call
  `:0c90`, which deletes `NAME.guy`, `.swg`, `.fx` of every party member (as PoR's `.cha/.itm/.spc`); the third caller
  is the start menu's Drop `tpov_00a7:25da` (read: `cotab-start-menu.md` "Drop").
- **Load** (mode Curse) of a `.SAV`/`.GUY` file: the record is read, its item and effect pointers cleared, then
  `STEM.swg` and `STEM.fx` read until the end (63 / 9 bytes per record), then the item recalculation and the class
  recalculation run (`tpov_00ed:0c20`, `tpov_00fe:03c6`). So unlike PoR's Load the derived bytes are always rebuilt
  on load (DOSBox-X: the `.SWG` fixture's item count 0 became 4 and its AC, THAC0, damage and weight changed).

## Conventions

As `character-format.md`: little-endian; "60−x" = THAC0/AC stored as 60 − value; `s8` signed byte; **stale** = far
pointers written as they were in memory (non-zero in the shipped files; ignore on import); **derived** = rebuilt by
the recalculations, which run at every load.

## Layout (422 bytes)

The engine reads these fields through `CreatureLayout.Cotab` (PoR's field names, the single PoR ability byte being
the **current** byte of each pair), and the module's JSON keys are `PorRecordFields.CotabCreature` (PoR's keys where
the meaning is shared, `abilities.base.*` for the permanent bytes). Every shipped record round-trips through it.

"Code" = a routine that reads or writes the field (all v1.3). "Conv" = written by the PoR conversion `tpov_00a1:14b3`
from that PoR offset (`cotab-por-import.md`).

| Off | Size | JSON key | Meaning | Evidence / notes |
|---|---|---|---|---|
| 0x000 | 16 | `name` | Pascal string, ≤ 15 characters | Conv 0x00 (string copy, max 15) |
| 0x010 | 12 | `abilities.*` | Six pairs **permanent, current**: STR 0x10/0x11, INT 0x12/0x13, WIS 0x14/0x15, DEX 0x16/0x17, CON 0x18/0x19, CHA 0x1A/0x1B | Conv loop writes 0x10+2i and 0x11+2i; the recalculations read the current byte (Str 0x11, Dex 0x17, Wis 0x15, Con 0x19). PoR had one byte each |
| 0x01C | 1 | `abilities.str_exc.current` | Exceptional Strength (current) | Conv 0x16; read by the Strength code `tpov_00ed` (4cb5:127f) |
| 0x01D | 1 | `abilities.str_exc.base` | Exceptional Strength (permanent) | Conv 0x16 |
| 0x01E | 84 | `spells.memorized` | One spell id per slot, bit 7 = pending: one flat list, "The memorised slots" below | 0 after the conversion (not copied); 84 slots 0x1E..0x71 in every routine read (s125) |
| 0x072 | 1 | `spells.prep_hours` | Rest hours before pending spells finish (s8) | talonius; 0 in all shipped records. Read s117 (GAME.OVR sweep for `es:[di+disp]`): written by the camp's memorise `tpov_009d:0032`, zeroed by `:018b`, tested and decremented by the rest `tpov_00b6:0b4d` / `:0c03` (`CampRest.PrepTick`) |
| 0x073 | 1 | `thac0_base` | Base THAC0, 60−x | Conv 0x2D; rebuilt by `tpov_00fe:03c6` = max over classes of DS:3E3A[class·13+level] |
| 0x074 | 1 | `race` | enum (s8) | Conv 0x2E |
| 0x075 | 1 | `class` | enum (s8) | Conv 0x2F |
| 0x076 | 2 | `age` | Years | Conv 0x30 |
| 0x078 | 1 | `hp.max` | Maximum HP | Conv 0x32 |
| 0x079 | 100 | `spells.known` | Byte 0x78 + id ≠ 0: spell id 1..100 known | Conv copies PoR's 56 bytes (ids 1..56) and clears id 36; the class recalculation sets cleric/druid ids |
| 0x0DD | 1 | `attack_level` | Sweep attacks vs weak foes (= fighter level, else 1) | Conv 0x6B; derived (`tpov_00ed:0c20` end) |
| 0x0DE | 1 | `size` | Bits 0-6 icon footprint, bit 7 Large | Conv 0x6C |
| 0x0DF | 5 | `saves.*` | Saving-throw targets, PoR order | Conv 0x6D; derived (`tpov_00fe:07fb`) |
| 0x0E4 | 1 | `movement_base` | Base movement | Conv 0x72 |
| 0x0E5 | 1 | `level_highest` | Highest class level (monsters: hit dice) | Conv 0x73; raised by `:03c6` |
| 0x0E6 | 1 | `level_at_change` | Highest level when a human changed class (dual class) | Conv := 0xE5; read by `tpov_00fe:13d1` |
| 0x0E7 | 1 | `drain.levels` | Levels lost to drain | Conv 0x74 |
| 0x0E8 | 1 | `drain.hp` | Max HP lost to drain | Conv 0x75 |
| 0x0E9 | 1 | `undead_turn_index` | Turn-undead row (s8), 0 = not undead | Conv 0x76 |
| 0x0EA | 8 | `thief_skills.*` | Eight thief skill percentages | Conv 0x77; derived for thieves (`tpov_00fe:0aea`) |
| 0x0F2 | 4 | – | Far pointer to the effect list | **stale**; cleared by Load |
| 0x0F6 | 1 | `byte_0xF6` | Unused (PoR 0x83) | Conv 0x83; 255 in all monsters, 0 in PCs |
| 0x0F7 | 1 | `npc` | Bit 7 = not a PC; low bits morale | Conv 0x84; the Add list's flag byte (offset 247) |
| 0x0F8 | 1 | `npc.share_raw` | NPC treasure share (bits 0-2) | Conv 0x85 |
| 0x0F9 | 2 | `reserved` | Unused (PoR 0x86, 0x87) | Conv; 0 everywhere |
| 0x0FB | 14 | `money.*` | 7 × u16: copper, silver, electrum, gold, platinum, gems, jewelry | Conv sets platinum 0x103 = 300 only; the weight sum reads all seven |
| 0x109 | 8 | `levels.*` | s8 level per base class (PoR order) | Conv 0x96; read by every recalculation |
| 0x111 | 8 | `levels_old.*` | Levels of the class a human left (dual class) | not written by Conv (0); read by `:03c6`, `:000f`, `:07fb` |
| 0x119 | 1 | `gender` | 0 male, 1 female | Conv 0x9E |
| 0x11A | 1 | `creature_type` | Category for spells | Conv 0x9F |
| 0x11B | 1 | `alignment` | enum | Conv 0xA0 |
| 0x11C | 2 | `attacks.*.attacks_x2` | Base attacks × 2, primary/secondary | Conv 0xA1; `:03c6` sets 3 for fighter/paladin > 6, ranger > 7 |
| 0x11E | 2 | `attacks.*.dice` | Natural damage dice | Conv 0xA3 |
| 0x120 | 2 | `attacks.*.sides` | Natural die sides | Conv 0xA5 |
| 0x122 | 2 | `attacks.*.bonus` | Natural damage bonus (s8) | Conv 0xA7 |
| 0x124 | 1 | `ac_base` | Base AC, 60−x | Conv 0xA9 |
| 0x125 | 1 | `attacks.str_bonus_allowed` | Strength adjusts hit/damage | Conv 0xAA; read by `tpov_00ed` 1317 / 13BA |
| 0x126 | 1 | `random_id` | Creation random byte; duplicate check with the name. NPCs: CPIC picture (the NPC loader keeps the byte as stored; settled s151) | Conv 0xAB; the Add menu compares name and this byte |
| 0x127 | 4 | `xp` | Experience | Conv 0xAC |
| 0x12B | 1 | `item_usability_mask` | Sum of DS:3EA2[class] for classes held | Conv 0xB0; derived (`:03c6`) |
| 0x12C | 1 | `hp.rolled` | HP without Constitution bonus | Conv 0xB1 |
| 0x12D | 15 | `spells.slots.*` | Spells per day: 3 lists (cleric, druid, magic-user) × spell levels 1..5 | Conv copies PoR's cleric 1-3 to 0x12D and magic-user 1-3 to 0x137; derived (`tpov_00fe:000f` zeroes all 15 and rebuilds) |
| 0x13C | 2 | `monster.xp_base` | XP for defeating it | Conv 0xB8 |
| 0x13E | 1 | `monster.xp_per_rolled_hp` | XP per rolled HP | Conv 0xBA |
| 0x13F | 1 | `portrait.head` | Portrait head | Conv 0xBB |
| 0x140 | 1 | `portrait.body` | Portrait body | Conv 0xBC |
| 0x141 | 1 | `icon.head` | Combat icon head | Conv 0xBD |
| 0x142 | 1 | `icon.body` | Combat icon body | Conv 0xBE |
| 0x143 | 1 | `icon.order` | Icon-animation slot, given at the party join (first free 0..7) | not written by Conv (PoR 0xBF skipped); DOSBox-X: 0..5 in party order after Add |
| 0x144 | 1 | `icon.size` | 1 small, 2 large | Conv 0xC0 |
| 0x145 | 6 | `icon.colors` | Six colour pairs | Conv 0xC1 |
| 0x14B | 1 | `creature_type_flags` | Bits tested by spells (bit 0: subject to Dispel Evil) | the name after talonius; every reader is ported (s148: bits 0–3 below); not in PoR; 0 in PCs, 1/8/12/14 in 8 monsters. Bit 0 also gives an attacker − 7 to hit a carrier of effect 4 (`tpov_0064:015f`, `cotab-ecl.md` §5a). s117 sweep: read only, one bit each: bit 0 also `tpov_0064:2a19` (handler 87); bit 1 `tpov_0064:044a` (handler 18) and bit 2 `:06fb` (handler 26), attack + 1 against such a creature (`cotab-program-tables.md` §5); bit 3 `tpov_0064:277c` (effect handler 0x86, ported s107 in `EffectHandlers.CotabTable`: against a creature with this bit the attacker's damage DS:6FAE gains the signed byte +0x10D, the ranger level; `cotab-spells.md` §10) |
| 0x14C | 1 | `item_count` | Items in the list | Conv 0xC7; derived (`tpov_00ed:0c20` counts) |
| 0x14D | 4 | – | Far pointer to the item list | **stale** |
| 0x151 | 52 | – | 13 far pointers to readied items (weapon … bolts, PoR order) | **stale/derived** (`tpov_00ed:0c20` rebuilds from the readied flag; the monster loader `tpov_00a1:329c` zeroes 0xF2, 0x14D and 0x189–0x190 but keeps these, 0 in all 81 shipped MON records) |
| 0x185 | 1 | `derived.hands_used` | Hands in use | derived |
| 0x186 | 1 | `derived.save_bonus` | Saving-throw bonus from items (s8) | derived |
| 0x187 | 2 | `derived.encumbrance` | Weight carried (coins) | derived (items + the 7 money words) |
| 0x189 | 4 | – | Far pointer: next creature | **stale** |
| 0x18D | 4 | – | Far pointer: combat record | **stale** |
| 0x191 | 1 | `cure_disease_uses` | Paladin's cure-disease uses left | talonius; 1 in both shipped paladins, 0 elsewhere. Holds (s117 sweep): set to 1 at creation `tpov_00a7:0dfe` (beside +0x10C = 1, the paladin), tested by View's Cure entry `tpov_00af:3694`, tested and decremented by Cure `tpov_00af:38fc` / `:3907`, written by `tpov_0064:28ef` (effect handler 0x8D, ported s107: on removal +0x191 = (paladin level +0x10C + old level +0x114 × second class active `tpov_00fe:13d1` − 1) / 5 + 1, the refill; `cotab-spells.md` §10) |
| 0x192 | 3 | `script_flags` | Flags read by the scripts (bit 0 of the first) | the Hillsfar import sets the first to 1 when the `.HIL` byte 0x26 is set (`tpov_00a1:1f35`, checked in DOSBox-X, `hillsfar-import.md`); the scripts read bit 0 through the VM's view 0xE4 (`EclMemory`, ported), so whatever a script does with it runs as the program's; 0 in the shipped files. s121: the s117 sweep's two word readers (the position line `tpov_00ed:2b66`, the 3D backdrop `tpov_0116:0184`) read the area block's word 0x192 = $4BC9, the hour (0xC9 × 2), not this record: the only readers of the field are the ECL unit `tpov_004c:07e4` (bit 0, view 0xE4) and the Hillsfar import; 0x193 and 0x194 have no access in GAME.OVR (START.EXE not swept) |
| 0x195 | 1 | `combat.status` | enum | Conv 0x10C |
| 0x196 | 1 | `combat.in_play` | In play | Conv 0x10D |
| 0x197 | 1 | `combat.hostile` | 0 party, 1 enemy (s8) | Conv 0x10E |
| 0x198 | 1 | `combat.autocombat` | Computer-controlled | not written by Conv (PoR 0x10F skipped): 0 after import; 1 in all monsters |
| 0x199 | 1 | `derived.thac0` | Current THAC0, 60−x | Conv 0x110; derived |
| 0x19A | 2 | `derived.ac`, `ac_rear` | Current AC front / rear, 60−x | Conv 0x111; derived |
| 0x19C | 2 | `derived.attacks.*.attacks_x2` | Attacks left this round | Conv 0x113 (not rebuilt by the load recalculations) |
| 0x19E | 2 | `derived.attacks.*.dice` | Current damage dice | Conv 0x115; derived |
| 0x1A0 | 2 | `derived.attacks.*.sides` | Current die sides | Conv 0x117; derived |
| 0x1A2 | 2 | `derived.attacks.*.bonus` | Current damage bonus (s8) | Conv 0x119; derived |
| 0x1A4 | 1 | `hp.current` | Current HP | Conv 0x11B |
| 0x1A5 | 1 | `derived.movement` | Current movement | Conv 0x11C; derived |

Total 0x1A6 = 422 bytes; every byte is covered above.

## PoR 285 → CotAB 422, field map

| PoR off | → CotAB off | | PoR off | → CotAB off |
|---|---|---|---|---|
| 0x00 name | 0x00 | | 0x83 | 0xF6 |
| 0x10..0x15 abilities | 0x10+2i (perm.) and 0x11+2i (current), clamped | | 0x84 npc | 0xF7 |
| 0x16 exc. Str | 0x1C and 0x1D | | 0x85 share | 0xF8 |
| 0x17 memorised (21) | – (dropped; CotAB has 84 slots at 0x1E) | | 0x86, 0x87 | 0xF9, 0xFA |
| 0x2C rest code | – | | 0x88 money (7 × u16) | – (CotAB 0xFB; platinum := 300) |
| 0x2D THAC0 base | 0x73 | | 0x96 levels | 0x109 |
| 0x2E race | 0x74 | | 0x9E gender | 0x119 |
| 0x2F class | 0x75 | | 0x9F creature type | 0x11A |
| 0x30 age | 0x76 | | 0xA0 alignment | 0x11B |
| 0x32 max HP | 0x78 | | 0xA1..0xA8 natural attacks | 0x11C..0x123 |
| 0x33 known (56) | 0x79 (ids 1..56; id 36 cleared) | | 0xA9 AC base | 0x124 |
| 0x6B sweep level | 0xDD | | 0xAA Str flag | 0x125 |
| 0x6C size | 0xDE | | 0xAB random byte | 0x126 |
| 0x6D saves (5) | 0xDF | | 0xAC XP | 0x127 |
| 0x72 movement | 0xE4 | | 0xB0 usability | 0x12B |
| 0x73 highest level | 0xE5 and 0xE6 | | 0xB1 rolled HP | 0x12C |
| 0x74, 0x75 drain | 0xE7, 0xE8 | | 0xB2..0xB4 cleric slots | 0x12D..0x12F |
| 0x76 undead row | 0xE9 | | 0xB5..0xB7 MU slots | 0x137..0x139 |
| 0x77 thief skills (8) | 0xEA | | 0xB8, 0xBA monster XP | 0x13C, 0x13E |
| 0x7F effect ptr | – (0xF2, cleared) | | 0xBB..0xBE portrait/icon | 0x13F..0x142 |
| 0xBF icon order | – (0x143 set by the join) | | 0xC0 icon size | 0x144 |
| 0xC1 colours (6) | 0x145 | | 0xC7 item count | 0x14C |
| 0xC8 item ptr | – (0x14D, cleared) | | 0xCC readied ptrs (52) | 0x151 (then rebuilt) |
| 0x100 hands | 0x185 | | 0x101 save bonus | 0x186 |
| 0x102 weight | 0x187 | | 0x104, 0x108 ptrs | – (0x189, 0x18D cleared) |
| 0x10C status | 0x195 | | 0x10D in play | 0x196 |
| 0x10E hostile | 0x197 | | 0x10F autocombat | – (0x198 = 0) |
| 0x110..0x11A current THAC0/AC/attacks/dice | 0x199..0x1A3 | | 0x11B current HP | 0x1A4 |
| 0x11C movement | 0x1A5 | | | |

New in CotAB (no PoR source, 0 after an import): memorised slots 22..84, 0x72, known ids 57..100, the permanent/current
split, the old-class levels 0x111, 0x14B, 0x191..0x194, 0x198.

## Enumerations (differences from PoR)

- race, class, gender, alignment, base-class level order, saving-throw order: **as PoR** (the conversion copies the
  bytes unchanged and the recalculations index the same tables by them; class enum 0..17 as `character-format.md`).
  Races and classes a new CotAB character may take: "CotAB legality" in `cotab-por-import.md`.
- status (0x195): 0 okay, 1 animated, 3 fled, 4 unconscious, 5 dying, 6 dead, 7 petrified, 8 gone (talonius
  `C_Status`; 2 has no name there; no code reaches it, settled s151).
- **Spell ids**: 1..100. Ids 1..56 are PoR's spells in PoR's order: the 56 name strings of both programs are equal id
  for id (PoR DS:2912, CotAB DS:27E8, 41 bytes each; compared). The table at DS:37DC (16 bytes per id: +0 caster
  list 0 cleric / 1 druid / 2 magic-user / 3 special, +1 spell level) gives: 1-8 cleric 1, 9-21 magic-user 1, 22-28
  cleric 2, 29-35 magic-user 2, **36 special (list 3) level 7**, 37-44 cleric 3, 45-55 magic-user 3, 56 cleric 7,
  57-100 the CotAB additions (cleric 4-5, druid 1, magic-user 4-5, specials).
- Effect ids: the PoR numbering (the shipped CotAB characters carry the same racial ids 97, 26, 47, 107 as PoR's).
  Ids the PoR import keeps: `cotab-por-import.md`.

## Item record (63 bytes, `.SWG`, `MONnITM.DAX`, `ITEMn.DAX`)

**Same layout as PoR** (`item-format.md`): name cache 0x00 (string[40]), 0x29, next pointer 0x2A (stale), type 0x2E,
name words 0x2F..0x31, plus 0x32, save bonus 0x33, readied 0x34, hidden mask 0x35, cursed 0x36, weight 0x37, count 0x39,
value 0x3A, props 0x3C..0x3E. Evidence: LoadChar reads 63-byte records and clears +0x2A (`tpov_00a1:22a0`); the item
recalculation reads type +0x2E, readied +0x34, weight +0x37, count +0x39, plus +0x32 (`tpov_00ed:0c20`, 4cb5:0023); the
class recalculation reads cursed +0x36 and props +0x3E (`tpov_00fe`); a `.SWG` written back by the program equals the
input except +0x2A..+0x2D (DOSBox-X fixture). All 253 `ITEMn.DAX` and 137 `MONnITM.DAX` records decode with no bytes
left. CotAB's base item table (16 bytes per type) is at DS:5D10 (slot +0, hands +1, class mask +13, flags +14; same
fields as PoR `ITEMS`), loaded from the game's `ITEMS` file at start-up as in PoR (`tpov_0060:0054`: Seek 2, BlockRead
0x810 bytes into DS:5D10). Item **ids** (type 0..127) and name words are not mapped to PoR's here: the import never
carries items.

## Effect record (9 bytes, `.FX`, `MONnSPC.DAX`)

**Same layout as PoR**: id, u16 minutes, param, remove-calls-handler flag, far next pointer (+5, stale). LoadChar reads
9-byte records and clears +5..+8. 119 monster and 6 shipped character effect records decode exactly.

## Save game `SAVGAMx.DAT` (13,149 bytes)

Same scheme as PoR (`save-format.md`), with the GBVM areas moved and the wall-set slots added. SaveGame
`tpov_00a1:3f5e` (OVR 0x1F68F), LoadGame `tpov_00a1:37b5` (OVR 0x1EEE6); talonius `LoadGame`/`SaveGame`. The sizes
add up to the shipped file. Every field is written by one block write of the writer, in this order:

| File offset | Size | Content | Source (writer) |
|---|---|---|---|
| 0 | 1 | Data set ("disk") digit | DS:5C08 |
| 1 | 2048 | GBVM $4B00..$4EFF, one u16 per address (PoR: $4900) | far ptr DS:4FB2 |
| 2049 | 2048 | GBVM $7C00..$7FFF, one u16 per address (PoR: $6B00) | far ptr DS:4FB6 |
| 4097 | 1024 | GBVM $7A00..$7BFF, one u16 per address (PoR: $9700) | far ptr DS:4FBA |
| 5121 | 7680 | GBVM $8000..$9DFF, one byte per address: the loaded ECL script (PoR: $9900) | far ptr DS:4FBE |
| 12801 | 5 | Party position: x, y, facing, wall, event | DS:7229..722D |
| 12806 | 1 | Previous game mode | DS:4FD4 |
| 12807 | 1 | Game mode | DS:4FD3 |
| 12808 | 12 | Three wall-set slots k = 1..3: s16 WALLDEF id, s16 symbol slot (−1 = empty; new in CotAB) | DS:722A + 4k, DS:722C + 4k |
| 12820 | 1 | Party size k (the writer counts the members along the party list DS:6524) | local |
| 12821 | 328 | 8 × string[40]: file stem `CHRDAT` + slot letter + member number | local, not cleared |

The file's area order ($4B00, $7C00, $7A00) is not the VM profile's (`ecl-cotab-1.3` lists $4B00, $7A00, $7C00).
The name buffer is a stack local the writer never clears: the bytes after each stem and the unused slots are
leftovers, so an exact copy keeps them raw. Each member is then written by `tpov_00a1:0dfc` (the 0x1A6-byte record
in one block write; its item and effect files as section "Files"; the DOSBox-X saves hold `.SAV`, `.SWG`, `.FX`).

**Before writing**, the writer copies three program variables into cells: $4BFC := DS:4FC2 (game speed),
$4BFF := DS:4FD7 × 2 + DS:4FD8 (picture flags), $7F12 := DS:5C08 (disk). DS:4FD7 is **pictures on** and DS:4FD8
**animation on**: camp Alter's P / A entries (`tpov_009d:1d38`: the pictures entry, then the animation entry only with
pictures on, each naming its current state; each key flips its byte). With DS:4FD8 = 0 the picture loader `tpov_0110:0103` keeps only
a picture's first frame; nothing else reads either byte. Read whole s139: Alter's P runs a loop on the line "Pics on  " / "Pics
off  " (CS:1CFF / 1D28), then "Animation on  " / "Animation off  " (CS:1D09 / 1D18) only while DS:4FD7 ≠ 0, then "Exit"
(CS:1D33), prompt empty (CS:1CD8), no member selection; P and A flip their byte, and the menu comes back until the key is in
the set CS:1CD7 ({0, 'E'}). The loader's DS:4FD8 reads: set ≠ 0, before the read it clears row 24 and shows its loading
message (CS:00D0) at column 0 in colour 10, and clears row 24 again after it (a disk-time message: not copied, s126 (b));
set = 0 and the set's name `PIC` or `FINAL` (CS:00E6 / 00EA), the count byte is 1 (`:0271`), so one frame is drawn until the
next load. Port: `CampScreens.CotabPictures`, `EclMemory.CotabPicturesOn` / `CotabAnimationOn` /
`LoadedPictureFirstFrameOnly`, `CotabPictures.FirstFrameOnly`; the texts are `Msg.CotabPicsOn` … (`CotabTextCatalog`). DS:4FC2 is PoR's game speed (DS:49E2): the Speed menus
(`tpov_009d:1b7b`, combat `tpov_0057:11fa`, 0–9), the delay `root:57f9` (speed × 100 ms), the text drawing `root:50ae`
(speed × 3 ms a character while DS:4FE2 is set) and the hit flash `tpov_00ed:218a` read it. So byte 0 and $7F12 are equal in every
file the program writes.

**After reading**, the loader:
1. sets DS:4FDB = 1 (the script init then keeps $4C00–$4C1F and $7F79–$7F82; cotab-ecl.md "Loading a save");
2. reads back DS:4FD7 = $4BFF >> 1, DS:4FD8 = $4BFF & 1, DS:4FC2 = $4BFC, and sets $7F3E = 0;
3. loads each member whose `.SAV` exists (`tpov_00a1:22a0`, then `:360a` adds it); a missing file is skipped.
   LoadChar in Curse mode (DS:759E = 0): the 0x1A6-byte record; the pointer words 0x14D/0x14F, 0xF2/0xF4, 0x18D/0x18F,
   0x189/0x18B zeroed; `stem.SWG` items (63 bytes each, next pointer +0x2A zeroed) and `stem.FX` effects (9 bytes,
   +5 zeroed), all records; then `tpov_00ed:0c20` and `tpov_00fe:03c6` (`cotab-por-import.md` "Recalculation with
   items"). `:360a` runs `03c6` once more when 0xF7 ≥ 0x80 (an NPC). Engine: `CotabSaveGame.ApplyTo` with
   `EclVm.CotabLoadRecalc` (`CotabVmHooks`); the private fixtures `items2/` and `swg/` loaded this way give the records
   and items the program saved after the same Load (`CotabAreaLoopTests`), stale pointers aside. The NPC pass is read,
   not matched (no fixture has an NPC member);
4. sets DS:5C08 = $7F12 (the disk it continues on comes from the cell, not byte 0);
5. when $4BE6 = 0, loads BIGPIC 121 only; else, when DS:4FD3 ≠ 0, reloads map $4BC5 if slot 1's id > 0, and each
   wall-set slot whose id > 0 (`tpov_0116:1025`);
6. sets DS:4FD4 = DS:4FD3, DS:4FD3 = 0.

The script runs from $4BF2 (the area loop, cotab-ecl.md "Loading a save"): 0 = a new game (script 1 is loaded by
id); otherwise the saved script bytes are used as they are. $4BC5 is the map id, not the script.

Cells the tool reads (talonius names, offsets as PoR's + $200 / + $1100): $4BC5 map id, $4BE6 3D view, $4BF2 script,
$4BFC game speed, $4BFF picture flags, $7F12 data disk, $7F3E party size. Shipped save A: disk 2, party 6, at 7,13
facing N, both mode bytes 0, $4BF2 = 0 and an empty script area (a fresh start), slot 1 = (0, 1), slots 2–3 empty.
Ten slots A..J; Load lists only letters whose `savgamX.dat` exists.

**Engine save** (`docs/module-format.md` §15): `CotabEngineSave` (`src/GoldBox.Data/Module/Cotab/`) converts the file
and its members (`.SAV` 422 bytes with the Curse field set, `.SWG` 63-byte items, `.FX` 9-byte effects) and writes them
back byte for byte. Checked: shipped save A (through the module, `PorRoundTrip` kind `ENGINE SAVE`) and four
DOSBox-X saves in `tests/fixtures-private/cotab/` (`CotabSaveTests`). Three are fresh-start saves; `running/` was
saved in camp after script 1 had started: $4BF2 = 1, the script area equals ECL block 1 without its prefix (rest
zero), mode byte 12807 = 2 (camp), previous mode 0, the three wall-set slots (1, 1), (2, 2), (3, 3).

## Verification

1. `gbchar_cotab.py check GAMEDIR` on the v1.3 files (shipped save in `SAVE\` or beside the game): 1 save, 6
   characters, 6 effect records, 81 monster records (every `MONnCHA` block is exactly 422 bytes), 137 monster items,
   119 monster effects, 253 treasure items; **0 problems**, no bytes left over in any file, no ITM/SPC block without
   a CHA block.
2. DOSBox-X (`tests/fixtures-private/cotab/`): six PoR characters imported and saved by the program; the tool's
   `convert-por` gives the same 422 bytes for all six (stale pointer bytes 0xF2, 0x14D, 0x151..0x184, 0x189, 0x18D
   skipped) and the same `.FX` records. A shipped member given a `.SWG` loaded and saved: same 63-byte records back.
   The other five shipped members (paladin 5, dwarf fighter/thief 4/5, elf fighter/magic-user 4/4, cleric 5,
   magic-user 5), loaded and saved by the program, equal the tool's load recalculation of the shipped records
   (`verify-load`, 0 differences): the class recalculation's tables and the thief residue of 7 hold on the load path.
   Every shipped human has 0xE6 = 0, so the earlier-class branch runs for them (old levels 0: no change).
3. The field survey: 0x72, 0xE6, 0x111.., 0xF9, 0xFA, 0x192.. are 0 in every shipped record; 0xF6 is 255 in every
   monster; 0x191 = 1 in the two paladins only; 0x198 = 1 in every monster, 0 in PCs; 0x143 = party position in PCs.

## The memorised slots (0x1E..0x71, settled s125)

Read in the camp's memorise unit (`tpov_009d:018b`, `:028e`, `:086f`), the rest's finish (`tpov_00b6:0960`) and the
cast's removal (`tpov_00ed:1520`); the oracle fixture `memorize-oracle.json` (600 cases) runs the same routines.

- **One flat list**: slot i is the byte 0x1E + i, i = 0..83. No slot belongs to a class or a spell level; a spell's
  class and level are the spell table's bytes 0 and 1 (DS:37DC + 16·id), read each time.
- **A slot's byte**: 0 empty; 1..0x7F the id of a memorised spell (castable); 0x80 + id a spell being memorised
  (chosen in Memorize, not yet rested for: "pending"). The same id may fill several slots (the Cast list counts them).
- **Learned** is not in the slots: the book byte 0x78 + id (ids 1..100) is non-zero for a spell the character knows.
- **How many**: the slot bytes 0x12C + 5·class + level (cleric 0x12D..0x131, druid 0x132..0x136, magic-user
  0x137..0x13B, levels 1..5). `:028e`(level, class) = that byte − the slots (memorised or pending) whose spell has
  that class and level.
- **Memorize** writes id + 0x80 into the first zero byte from 0x1E, then sorts (`:086f`): an exchange sort on the
  byte without bit 7, i = 0..82, j = i..83, swapped when slot j is below slot i: the empty slots first, then by id.
  `:018b` zeroes every byte above 0x7F and 0x72. The rest's finish clears bit 7 of the first pending slot per call.
- **Cast** removes the first slot holding the exact id (`:1520`, i = 0..83) and leaves the hole.
- **Readers that start at slot 1**: the fight's AI list (`tpov_005a:060b`, slots 1..83; ours from slot 0 since s239, `original-bugs.md`) and the script command SPELL
  (i = 1..101, `cotab-ecl.md`). The shipped monster records keep slot 0 empty and are not sorted (MOGION: 00 17 17 17
  17 4C 4C 44 44 2C), so nothing shipped is lost; a member's slot 0 is only filled when all 84 are (the sort).
- Codec (`CotabCharacterCodec`): `spells.memorized` / `spells.pending` are the bytes 1..0x7F / above 0x7F in slot
  order; a changed list is written through the program's sort (`SortSlots`), an unchanged one byte for byte. Core:
  `CreatureField.SpellsMemorised` (0x1E, 84), `SpellPrepHours` (0x72), the slot bytes `ClericSlots` / `DruidSlots` /
  `MageSlots`. Test `The_codec_sorts_and_reads_the_84_slots_as_the_program_leaves_them` (the 60 sort cases byte for
  byte, every record the oracle's routines left).

## Ability writes: current and permanent (settled s125)

Each ability is a pair, permanent 0x10 + 2i and current 0x11 + 2i (exceptional Strength: current 0x1C, permanent
0x1D). PoR's one byte is Curse's **current** byte in Core (`CreatureField.Abilities`), so a PoR routine run on a Curse
record writes the current byte alone. Per routine, what the program writes: read off the records the unicorn oracles
left (every case's bytes 0x10..0x1D before and after; the port is compared with the same records by each routine's
oracle test, all passing) and pinned by `CotabPermanentAbilityTests`.

| Routine | Current | Permanent | Port |
|---|---|---|---|
| The recalculation `tpov_00e3:18d9`(ability) (spells, effect removal, the item handler, the temple's cures) | rebuilt from the permanent byte and the effects (all six, 0x1C) | never | `CotabAbilities.Recalculate` (oracle kind `abil`) |
| Effect handler 0x2B (and 0x22 disease, which runs it): Strength − 1 | 0x11 | no | PoR's handler on the current byte: the same. The next Strength recalculation rebuilds it from the permanent byte, in the program too |
| Effect handler 0x44 Feeblemind: Intelligence and Wisdom 7 | 0x13, 0x15 | no | `EffectHandlers.CotabHigh` |
| Effect handlers 0x0C Enlarge, 0x0E Friends, 0x26 Strength, 0x92 | nothing (empty entries of DS:6FC4) | no | empty on Curse; PoR's 0xF115 / 0xF231 are not run |
| Every other handler of DS:6FC4 (147 ids, 2,412 cases) | nothing | no | – |
| Spell routines 12 Enlarge, 13 Reduce, 35, 41, 43, 46, 59 (the Strength spells and the dispels, through the recalculation) | 0x11, 0x1C (43: any) | no | `FightSpells.Cotab*` |
| Spell routine 14 Friends | 0x1B | no | the same |
| Spell routine 93 (Feeblemind's effect) | 0x13, 0x15 | no | the same |
| Spell routine 75 Raise Dead | 0x19 (rebuilt) | **0x18 − 1** | `CotabRaiseDead` |
| Temple: Heal (5), Remove Curse (8) | through the recalculation | no | `CotabVenues` |
| Temple: Raise Dead (7) | 0x19 − 1 | **no** (original bug: a later recalculation gives the point back; fixed s105, Core lowers 0x18 too) | `CotabVenues.RaiseDead` |
| Creation (782 records), Modify (700 cases) | written | written (always equal to the current byte) | `CharacterCreation`, `CharacterModify` |
| Training, the class change | nothing | nothing | – |
| The PoR and Hillsfar imports | written | written (`cotab-por-import.md`, `hillsfar-import.md`) | the codecs |
| Scripts | the raw record offset the script names | the same | the VM |

PoR's other ability writers in Core are not reached on a Curse record: the Strength effect (12 / 38), the training
manual (PoR's handler 7), the giant-strength item routine (PoR's 128–139; Curse's 0x93 is its own) and PoR's spell
routines 12 / 14 / 38 (Curse has its own routine table). Nothing differed: no port change.

## Open items (s151: all settled)

The clock cells $4BC6–$4BCC: CLOCK copies the seven words, the order of the fields in them is not read (the engine
save has no clock view for Curse). Meaning of the two mode bytes' values (DS:4FD3 / 4FD4: cotab-ecl.md). 0x194 (no access found: unused, settled s151); status 2 (unreachable); the NPC use of 0x126 (kept as stored); 
