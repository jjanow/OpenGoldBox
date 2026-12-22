# CoK v1.2 program tables (step 4 G5)

Champions of Krynn v1.2: START.EXE (EXEPACK, data segment read as PoR's `PorProgram`) and GAME.OVR (the overlay file,
offsets below are file offsets). Every table is found by its readers' instruction bytes in GAME.OVR (the DS immediate
after the pattern; all readers must agree), never by a fixed address: `src/GoldBox.Data/Cok/CokProgram.cs`. The import
(`src/GoldBox.Data/Module/Cok/CokProgramImport.cs`, called from `CokImporter`) writes the documents under the rules
profile `cok-1.2` (`PorRulesProfiles.Cok12`) and checks that each one encodes back to the program's bytes. Tests:
`tests/GoldBox.Core.Tests/CokProgramTests.cs`.

## 1. Texts

| What | DS | Shape | Reader |
|---|---|---|---|
| Item name words | 0x1390 | 125 Pascal strings (Curse's layout; keys `Item.Word1..125`, `CotabTextCatalog.ItemWordKey`) | SotSB's locator |
| Spell names | 0x2077 | 41-byte Pascal strings, id × 41; ids 1..107 | Curse's locator |
| Page prompt | (PoR's locator) | | `PorProgram.PagePrompt` |

The overlay's messages (menus, combat and effect lines) are in `CokTextCatalog` (s227): each key's GAME.OVR file
offset, paired with Curse's and SotSB's keys through the matched routines, so `text/en.json` holds them all.

Spell names 57, 59..65 and 95..99 are empty strings (unused ids); 101..107 have cast class 2.

## 2. Rules documents (`cok-1.2`)

| File | DS | Shape (differences from SotSB) |
|---|---|---|
| `rules/spells.json` | 0x31B3 | 16 bytes per id, 107 ids (SotSB 117) |
| `rules/experience.json` | 0x3C65 | dwords, row × 0x63 + level × 4, levels 2..12; **10 experience rows** (below), not 8 classes (SotSB: stride 0xBB, 7 classes) |
| `rules/levelStats.json` | THAC0 0x3882, saves 0x4056, thief base 0x3908, thief race 0x3970, thief Dex 0x397B, slot gains 0x3C8E | THAC0 class × 13 (levels 0..12); saves class × 0x3C, levels 1..12; thief levels 1..12, races 0..6; slot gains per experience row (below); no PoR slot totals |
| `rules/aiSteps.json` | 0x0396 | PoR's rows 1..6 × 5; row 1 = 8 7 6 1 2 as the other games |
| `rules/randomItems.json` | 0x0B88 | PoR's |
| `rules/creation.json` | 0x3A50 | race × **15** (count + up to 14 class ids; Curse 14), races **0..6** (Curse 1..7) |

| `rules/turnUndead.json` | 0x0444 | **13 bytes a row** (Curse 10), rows 1..12, columns 0..12, signed (s219) |
| `rules/combatMap.json` | directions 0x1ED6, terrain 0x1EE4 (66 entries), icon cells 0x1FE4, placement 0x03BA.. , feature steps 0x042A, wild class 0x0432 | Curse's shapes; the placement and feature-step bytes equal Curse's (s219) |

**Turn undead (s219).** One reader, `tpov_0088:1397` (OVR 0x160F7: `mov al,es:[di+0DAh] / cbw / mov dx,0Dh / mul dx /
mov di,ax / add di,cx / mov al,[di+0444h]`): row = the target's record byte 0xDA, column = the cleric level the routine
computes (0xF9 + 0x101 × `tpov_00f7:0efb`, + 2 when +0x5D is 2; no clamp seen). Row 1 = 32 10 7 4 1 1 0 0 -1 -1 -1 -1 -1,
row 11 = 10 99 99 99 99 99 99 20 16 13 10 10 10, row 12 = 10 then 99s. Row 0 is not indexed; its bytes are the wild class
table's tail and row 1 column 0 is the wild class table's last byte (DS:0451), as in Curse. The turning also rolls 1d12
(`tpov_00db:1216(0x0C,1)`) and 1d20 and calls `tpov_0088:14a2` for the next target [?: the port is a later lane's].
Located by `CokFightTables.TurnUndeadBase` (the instruction pattern, one hit). Core's `TurnUndeadTable` is Curse's 10-byte
rows, so a CoK kit carries the table raw (`FightKit.CokTurnUndead`) and leaves `FightKit.TurnUndead` null.

**Combat map (s219).** Placement tables at CoK DS 0x03BA..0x042A (= AI steps 0x0396 + 0x24, as Curse's 0x02DC = 0x02B8 +
0x24); the 0x70 bytes equal Curse's DS 0x02DC..0x034C, and 0x042A..0x0452 (feature steps, wild class) equal Curse's
0x034C... Readers in `tpov_005e` (Curse's `tpov_005d` + 5): ring direction 0x03BA at `:167d`, `:1739`; ring start 0x03CA at
`:13c9`; quadrant direction 0x03DA at `:115d`; start x 0x03DE at `:1444`; start y 0x03E6 at `:1476`; row band 0x03EE at
`:193c` (and `tpov_0092:0cf3`); wild class 0x0432 at `:09a0`; feature steps' y half 0x042D at `:0272`. Terrain 64/65
(0x1EE4 + 256) equal Curse's fords. `CokFightTables.CombatMap` checks every reader's immediate before the import writes
the file. Kit: `GoldBox.Data.Cok.CokFight.Kit` (program, rules files or module).

### Experience rows

The level routine picks the row (`tpov_00e6:371e`): 0 cleric with deity ≤ 4 (good), 1 cleric with deity > 4
(neutral), 2 fighter, 3/4/5 knight of the Crown/Sword/Rose, 6 ranger, 7 mage of the White Robe, 8 the other robes,
9 thief. Values match the Adventurer's Journal's "Level Advancement Tables" (fighter 2,001 / 4,001 …, thief 1,251 …,
Crown 5,000 / 10,000 / 18,500 …). Cells past a row's last level are −1.

The slot-gain tables are the rows' tails (row + 0x29 = DS 0x3C8E + 0x63 × row; level × 5 + spell level), as Curse's.
Rows written: 0, 1, 3, 4, 5, 6, 7, 8. Rows 3 (Crown) and 6 (ranger) are zero at levels 2..12: the Crown does not cast;
the ranger's slots come from somewhere else (levels above 7 add druid and magic-user slots in code,
`cok-records.md` section 5 "Slots"; row 6's table is all zero). Totals checked against
the journal (clerics of good, white robe, knights of the Sword from level 6).

THAC0 locator: OVR 0x160F7 has the same `× 13` reader shape but indexes DS 0x0444 from another byte; only readers whose
class comes from a local (`mov al,[bp-n]`, OVR 0x21134, 0x3A374 …) count.

### Curse's other kit tables in CoK (s220)

- Constitution hit-point class table DS:0x3903, 8 bytes by class (v1.2: 10 15 10 10 11 12 11 10; Curse's DS:3EBB with
  the knight's 10 in the monk's place), located by its one reader `tpov_00db:1628` (`CokProgramOffsets.ClassLevels`,
  `CokProgramTests.Constitution_class_table_is_located`). Read only by the ability recalculation `tpov_00db:1743`
  (Constitution branch), whose bonus step differs from Curse's `tpov_00e3:17be`: the fighter-type rows are classes 2, 4
  and 7 (Curse 2, 3, 4) and the ranger's extra level compares rec 0x105 with 0xD7. Curse's `ConstitutionHitPoints`
  does not fit, so a CoK kit leaves `FightKit.CotabClassLevels` null; the port of `:1743` reads this table (`CokAbilities`, `CokEffectsProgramTests`).
- Magic-user slot rows (Curse's DS:44AB, `FightKit.CotabMageSlotRows`): no CoK reader. Curse's item handler
  `tpov_00af:1b04` has no CoK partner (ledger "GONE"); CoK's handler `tpov_00a8:1d96` has no magic-user slot cases
  (`cok-items.md` section 2). Not applicable.
- Curse's experience table for Restoration (DS:4293, `FightKit.CotabExperienceRows`): Restoration `tpov_00c2:3d68` has
  no CoK partner (ledger "GONE"; CoK's spell 56 is an empty routine, `party-tools.md` section 6d). CoK's own experience rows DS:0x3C65 are `FightKit.CokExperienceRows` (above). Not
  applicable.

## 3. Krynn-only creation tables (spec only, no document)

Read by the creation routine `tpov_00a4:06dd`; no rules document holds them; `CokCharacterCreation`
reads them from the program's data (`CokCharacterCreationProgramTests`):

- Race ability limits DS:0x39E0, race × 16: STR min at +g, STR max at +2+g, exceptional STR max at +4+g (g =
  gender), then INT, WIS, DEX, CON, CHA min/max pairs at +6..+0x0F.
- Class minimum abilities DS:0x3BDF, class × 6.
- Starting age DS:0x3AB9, race × 0x20: word base + dice count × sides in three groups (+0/+2/+3, +8/+0x0A/+0x0B,
  +0x14/+0x16/+0x17); the class picks the group in `:06dd` (ported).
- Age category limits DS:0x3B99, race × 10 (5 words).
- DS:0x3C45, one byte per class (3F 3F 3F 01 15 3F 0E 01): allowed alignments as bits (ported).
- Cleric known-spell lists DS:0x4230 (+10 × spell level + i), located (`CokProgramOffsets.ClericSpellLists`), not
  written.

## 4. Data notes

- Thief race adjustments DS:0x3970 rows 0..6 hold Curse's dwarf..human values while CoK's races 0..6 are the Krynn
  races (Silvanesti elf first, race names DS:1140): the rows do not line up with CoK's race numbers. The table is
  decoded as read (rule: data is data); the rules routine maps each race to its Curse row (original bug, fixed s220:
  `CokRecalc.ThiefRaceRow`, docs/re/original-bugs.md "CoK thief race rows").
- Camp menu strings at DS:0x04EE (not catalogued).
- No moon table was seen among the tables above.

## 5. Open

Nothing that changes play (s228): ranger slots, section 3's tables and the thief race rows are ported
(`CokRecalc`, `CokCharacterCreation`). Section 3's tables have no document shape.

## s218 result

`cok-1.2` profile and six rules documents decoded from CoK v1.2's program, each rebuilding the program's bytes;
experience and slot gains match the journal; item words and spell names in `text/en.json`. Turn undead, combat map,
overlay texts and the Krynn creation tables stay open (section 5).
