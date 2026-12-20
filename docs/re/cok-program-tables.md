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

`text/en.json` holds these only. The overlay's messages (menus, combat and effect lines) are not catalogued yet: no
`CokTextCatalog` exists, so keys shared with SotSB/PoD are not paired [?] (follow-up: a `pod_text_catalog.py`-style
pass over GAME.OVR).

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

Not written: `rules/turnUndead.json` (no ×10/×11 table reader found [?]) and `rules/combatMap.json` (SotSB's terrain,
direction, icon-cell and feature-step readers find DS 0x1EE4, 0x1ED6, 0x1FE4, 0x042A, but the placement table is not
located [?]; the offsets are kept in `CokProgramOffsets.CombatMapTables`).

### Experience rows

The level routine picks the row (`tpov_00e6:371e`): 0 cleric with deity ≤ 4 (good), 1 cleric with deity > 4
(neutral), 2 fighter, 3/4/5 knight of the Crown/Sword/Rose, 6 ranger, 7 mage of the White Robe, 8 the other robes,
9 thief. Values match the Adventurer's Journal's "Level Advancement Tables" (fighter 2,001 / 4,001 …, thief 1,251 …,
Crown 5,000 / 10,000 / 18,500 …). Cells past a row's last level are −1.

The slot-gain tables are the rows' tails (row + 0x29 = DS 0x3C8E + 0x63 × row; level × 5 + spell level), as Curse's.
Rows written: 0, 1, 3, 4, 5, 6, 7, 8. Rows 3 (Crown) and 6 (ranger) are zero at levels 2..12: the Crown does not cast;
the ranger's slots come from somewhere else (it reads DS 0x3EE0 = row 6's table, all zero) [?]. Totals checked against
the journal (clerics of good, white robe, knights of the Sword from level 6).

THAC0 locator: OVR 0x160F7 has the same `× 13` reader shape but indexes DS 0x0444 from another byte; only readers whose
class comes from a local (`mov al,[bp-n]`, OVR 0x21134, 0x3A374 …) count.

## 3. Krynn-only creation tables (spec only, no document)

Read by the creation routine `tpov_00a4:06dd`; there is no document shape for them yet [?]:

- Race ability limits DS:0x39E0, race × 16: STR min at +g, STR max at +2+g, exceptional STR max at +4+g (g =
  gender), then INT, WIS, DEX, CON, CHA min/max pairs at +6..+0x0F.
- Class minimum abilities DS:0x3BDF, class × 6.
- Starting age DS:0x3AB9, race × 0x20: word base + dice count × sides in three groups (+0/+2/+3, +8/+0x0A/+0x0B,
  +0x14/+0x16/+0x17); which group is which class family [?].
- Age category limits DS:0x3B99, race × 10 (5 words).
- DS:0x3C45, one byte per class (3F 3F 3F 01 15 3F 0E 01): allowed alignments as bits [?].
- Cleric known-spell lists DS:0x4230 (+10 × spell level + i), located (`CokProgramOffsets.ClericSpellLists`), not
  written.

## 4. Data notes

- Thief race adjustments DS:0x3970 rows 0..6 hold Curse's dwarf..human values while CoK's races 0..6 are the Krynn
  races (Silvanesti elf first): the rows do not line up with CoK's race numbers. Kept as read (rule: data is data);
  likely an original bug [?], not fixed here.
- Camp menu strings at DS:0x04EE (not catalogued).
- No moon table was seen among the tables above.

## 5. Open ([?])

Turn undead table; combat map placement table; overlay text catalogue; ranger spell slots; documents for section 3's
tables; thief race rows vs. CoK races.

## s218 result

`cok-1.2` profile and six rules documents decoded from CoK v1.2's program, each rebuilding the program's bytes;
experience and slot gains match the journal; item words and spell names in `text/en.json`. Turn undead, combat map,
overlay texts and the Krynn creation tables stay open (section 5).
