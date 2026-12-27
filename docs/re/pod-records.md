# Pools of Darkness (DOS v1.10): the 510-byte record and the item shapes

Status: **read for the import** (records part of G4 / G5). `CreatureLayout.Pod` and `PorRecordFields.PodCreature` place
every field below; `goldbox-import pod` (`PodImporter`) writes the monsters, item lists and templates with them, and
the round trip rebuilds every block. Read with retrore on a copy of the `pod110` project and capstone on its
`image.bin`. Offsets: `tpov_NNNN:oooo` is the project's unit address; "GAME.OVR 0xNNNN" a v1.10 file offset
(unit `tpov_006e` starts at 0x10849). The survey is `survey-pod.md` sections 1, 2 and 5. Anything undecoded is `[?]`.

## 1. The record layout

**The key routine: PoD's import of a Silver Blades character, `tpov_006e:10ba`** (GAME.OVR 0x11903; the survey's
"≈0x11A40"). It zero-fills the 510-byte record, reads the 439-byte SotSB record into a buffer, and copies it in
thirteen `Move` calls (`:1289`–`:13e8`). Then it lowers the race by 1 (`:13ed`: SotSB 6 = human becomes 5), zeroes
the four far pointers (0x1A7, 0x143, 0x1E7, 0x1E3), sets 0x1A4 and 0x1A5 to 2, clears 0x139 for everyone and then
sets a human's to the highest of the seven old levels 0x158 + i (`:146d`), and recounts the HP (`:14c4`: reads 0xB2, adds a loss to 0x17C). With
SotSB's layout (`sotsb-party.md` section 1) each copy places PoD fields by SotSB's meaning:

| SotSB → PoD | Bytes | What moves |
|---|---|---|
| 0x000 → 0x000 | 0x1E | name, abilities, exceptional strength |
| 0x069 → 0x0AB | 0x7E | camp-hours code, base THAC0, race, class, cure-disease count, age, HP max, known spells 1..0x75, SotSB's sweep level (lands on 0x128, spell 0x76's byte) |
| 0x0E7 → 0x131 | 9 | size, saves, base movement, highest level, level at change |
| 0x0F2 → 0x13A | 0x11 | SotSB's unnamed 0xF2, thief skills, effect pointer, NPC byte, treasure share, 2 reserved |
| 0x10B → 0x14B | 0x14 | platinum, gems, jewelry (the copper..gold words are dropped), levels, old levels |
| 0x11F → 0x166 | 0xB | gender, alignment, base attacks / dice / sides / bonus, base AC |
| 0x12B → 0x171 | 5 | the monster-id byte, experience |
| 0x130 → 0x17B | 9 | usability mask, rolled HP, cleric slots (levels 1–7) |
| 0x139 → 0x186 | 7 | druid slots |
| 0x147 → 0x18F | 8 | magic-user slots (levels 1–7), SotSB's XP-base low byte (lands on 0x196) |
| 0x153 → 0x19A | 0xC | icon head, body, slot, size, six colours, 2 bytes then set to 2 |
| 0x160 → 0x1A6 | 0x46 | item count, item pointer, readied pointers, hands, save bonus, encumbrance, next and combat pointers, SotSB 0x1A5 (lands on 0x1EB) |
| 0x1A6 → 0x1ED | 0x11 | status, in play, hostile, autocombat, THAC0, AC, rear AC, attacks, dice, sides, bonus, HP, movement |

Not copied: SotSB's memorised spells, the drain bytes (0xF0–0xF1), copper to gold, the strength-bonus byte (0x12A), the
XP fields (0x14F–0x150), the portraits (0x151–0x152), 0x15F.

| Field | Offset | Pinned by |
|---|---|---|
| name | 0x00, 16 | import |
| abilities (permanent / current pairs), exceptional strength | 0x10–0x1D | import |
| memorised spells, one byte per slot | 0x1E, 141 | the cast `tpov_00ec:186d` (0x1E + i, i = 0..0x8C; bit 7 = pending) |
| camp-hours code | 0xAB | import (SotSB 0x69) |
| base THAC0 (60 − x), race, class, cure-disease count | 0xAC, 0xAD, 0xAE, 0xAF | import; race − 1 |
| age (word), HP max | 0xB0, 0xB2 | import; the HP recount reads 0xB2 |
| known spells (spell i at 0xB2 + i) | 0xB3–0x127 | import, i = 1..0x75 |
| 0x128–0x130 | 9 | known spells 0x76..0x7E, as Gold Box Companion (GBC) has them: the magic-user's book `tpov_0075:21ee` (Create's save) writes 0xB2 + id for ids up to 0x7E, 0x128 / 0x129 by name (s215 W6); the import puts SotSB's sweep level on 0x128 |
| size, saves, base movement, highest level, level at change | 0x131, 0x132–0x136, 0x137, 0x138, 0x139 | import; 0x139 also the human test |
| 0x13A | 1 | SotSB's unnamed 0xF2; the undead type, the row of the turning table DS:09FB (1..13, 0 = not undead): read by LOADMON's count `tpov_0040:0474`, Turn `tpov_00a1:11e0` / `:13a2`-`:13ca` and the Stinking Cloud skip `tpov_00e2:0d4b`; no code writes it (s214) |
| thief skills | 0x13B, 8 | import |
| effect list pointer (stale) | 0x143, 4 | import zeroes it |
| NPC, treasure share, reserved | 0x147, 0x148, 0x149–0x14A | import; NPC also by the handlers (survey section 5) |
| money: platinum, gems, jewelry (words) | 0x14B, 0x14D, 0x14F | import; handlers (survey) |
| levels / old levels (cleric, druid, fighter, paladin, ranger, magic-user, thief) | 0x151, 7 / 0x158, 7 | import; the human test reads 0x158 + i |
| highest levels by class | 0x15F, 7 | level drain `tpov_007c:24f9` keeps the higher level in the affected class. Restoration `tpov_00bb:4eb8` compares these with 0x151..0x157 (`pod-characters.md` section 8) |
| gender, alignment, base attacks / dice / sides / bonus (pairs), base AC | 0x166, 0x167, 0x168–0x16F, 0x170 | import |
| monster-id byte (SotSB `byte_0xAB`), experience (dword) | 0x171, 0x172 | import; experience by the handlers |
| XP and maximum HP before drain | 0x176, 0x17A | drain keeps the higher XP (dword at 0x172) and maximum HP (byte at 0xB2) seen so far. Restoration uses the saved XP on the last level back and divides the HP deficit by the levels still lost (`tpov_00bb:4eb8`) |
| usability mask, rolled HP | 0x17B, 0x17C | import; the recount adds to 0x17C; `tpov_0102:040c` sums DS:6DB2[class] into 0x17B (section 2) |
| cleric slots (levels 1–7), 0x184–0x185 | 0x17D, 7 | import (SotSB 0x132 + levels 6 / 7); 0x184–0x185 unnamed |
| druid slots, 0x18B–0x18E | 0x186, 5 | import; the rest unnamed |
| magic-user slots (levels 1–7) | 0x18F, 7 | import; 0x196 holds SotSB's XP-base low byte, GBC "mage 8"; 0x197 GBC "mage 9". The program treats both as slot bytes: MageCut `tpov_0102:06d7` clears 0x194..0x197 by Intelligence; 0x197 non-zero gives every magic-user spell in `tpov_0075:21ee`; 0x196 has no reader (s215 byte scan of pod110: its only reference is MageCut's store) |
| monster XP award (word) | 0x198 | `tpov_004f:0247` adds the word for each hostile whose status is outside 0, 9 and 3 to the party award before division (`pod-after-combat.md` section 3) |
| icon head, body, slot, size, colours | 0x19A–0x19D, 0x19E, 6 | import |
| creature flags | 0x1A4, 0x1A5 | the import sets both to 2. See `PodRecord.TypeFlags` and `PodRecord.TypeByte` |
| item count, item list pointer (stale), readied pointers (stale, 13 × 4) | 0x1A6, 0x1A7, 0x1AB | import; the monster loader `tpov_006e:1cfc` puts the list head at 0x1A7 |
| hands used, save bonus, encumbrance (word) | 0x1DF, 0x1E0, 0x1E1 | import |
| next, combat pointers (stale) | 0x1E3, 0x1E7 | import zeroes them |
| magic resistance | 0x1EB | `tpov_00e2:0406` adds the unsigned byte to the level adjustment for the percentile roll (`pod-spells.md`). Target selection also tests it against 50 (`tpov_00a1:3e58`) |
| 0x1EC | 1 | GBC "able to train"; set by the can-train test `tpov_00ec:38fa` (`pod-characters.md`, ADD EXP and the restoration) |
| status, in play, hostile, autocombat | 0x1ED–0x1F0 | import |
| THAC0, AC, rear AC (60 − x); attacks, dice, sides, bonus (pairs); HP; movement | 0x1F1–0x1FD | import |

The seven `gbc.` keys in `PorRecordFields.PodCreature` keep their names for existing modules. The routines above
confirm all seven offsets in the 510-byte Pools layout. The spell tail completes the book. The three `highest`
keys hold the class levels, XP and maximum HP saved for Restoration. `PodRecordView` maps the monster XP word
to `CreatureField.XpBase`. The spell and targeting routines read magic resistance. The `gbc.able_to_train`
byte caches the result of the training test, which the game recalculates after awarding XP.

**Money** is absent from `CreatureLayout.Pod`:
Core indexes `CreatureField.Money` by coin kind (gold = + 6), and PoD has three words, not seven. The codec names
them (`money.platinum`, `money.gems`, `money.jewelry`).

**Checked:** all 122 `MON1CHA` records and the six shipped `CHRDATAn.SAV` decode and write back byte for byte. The
party's names, levels, HP, experience and 200 platinum read as expected (BINKY: half-elf fighter / thief 8 / 13, HP
89; Guy de Valois: paladin 12, HP 116). Each member's item count at 0x1A6 equals the `.THG` file's 63-byte items.

## 2. Items

- **In memory and in `.THG`: 63 bytes**, PoR's layout (name 0x00–0x29, next 0x2A, type 0x2E …; survey section 5).
- **In the DAX files: 17 bytes** (`PorRecordFields.PodItem`), the 63-byte item's bytes 0x2E–0x3E. The monster loader
  (`tpov_006e:1cf0`) gets 0x3F bytes per item, moves the 17 to +0x2E, zeroes 0x2A–0x2D (next) and 0x29, and chains
  it from 0x1A7. The field names are PoR's (`type`, `words.2f`–`.31`, `plus`, `save_bonus`, `equipped`,
  `hidden_mask`, `cursed`, `weight`, `count`, `value`, `props`); the templates read sensibly (template 1: type 0x1E,
  20 to a bundle, weight 2). Read for PoD (s215, from ported routines): 0x2E the type (index into `ITEMS`); 0x2F–0x31
  the three name words and 0x35 the mask that hides them (the name routine `tpov_00ec:0484`, `PodItemNames`); 0x32 the
  plus (signed: naming, the recount's weapon `tpov_00ec:0029`, AC `:02ae`, armour movement `:0226`, DESTROY ITEMS'
  bit-0x80 test); 0x33 the save bonus (added to 0x1E0 by `:02ae`, the naming's magic test); 0x34 readied (the recount
  `tpov_00ec:0ebf`, ROB's unready); 0x36 cursed (naming, the usability test, Remove Curse's walk); the word 0x37 the
  weight (the recount sums it, times 0x39 when not 0, into 0x1E1; ROB's test is on it, not a value); 0x39 the count;
  0x3E is passed as the power to the item-effect call `tpov_00e2:00bd` by Remove Curse. Read for PoD (s215 lane W4,
  every `ES:[DI+0x3A..0x3E]` reader in pod110): the value is the word **0x3A** (the "0x3B" of older notes is its high
  byte; single-byte reads of 0x3B in `tpov_006b`, `tpov_00b2:08a2`, `tpov_00bb:0858` / `:6c6b` index the memorised
  spell and scroll byte arrays, not items): the shop's Buy list and price `tpov_0052:0106`..`:01a9` and `:04f5`..`:057a`
  (a value of 0 is taken as 1), the sell price `tpov_00aa:21e2` (`:21f1`, `PodItems.SellPrice`), written by Appraise
  for the gem and jewel items `tpov_00b5:1285` / `:15bd`. The props are three bytes **0x3C, 0x3D, 0x3E**: 0x3C the
  charges (Use `tpov_00aa:1e0a` takes one at `:209e` when the count 0x39 is below 2, else one off the count, and frees
  the item at 0 through `tpov_00ec:18ef`); the stack tests (`tpov_004f:0000` after a fight, Join `tpov_00aa:1c04`,
  carry `tpov_00aa:2dd0`) want 0x3C below 2 and 0x3D, 0x3E equal. 0x3D the power: Use casts when 0x3D > 0 and
  0x3E < 0x80 (`:1e56`); the items page `tpov_00aa:138e`; the effect handler `tpov_00aa:1675`; 0x17 is the hammer
  (`tpov_007c:076c` writes 0x3D = 0x17, 0x3E = 0x80; `tpov_00a1:1ac9` tests it); 0x53 makes the weapon's worth 0 and
  the low nibble is the alignment of a 0x3E = 0x84 item (`tpov_0062:135f`, `PodAi.WeaponWorth`); the member load's SotSB
  import (`tpov_006e:10ba` at `:167d`, `PodSotsbImport`) sets 0x59 for type 0x3A. 0x3E the kind: 0x80 and above means an item effect (unready
  `tpov_00aa:184f`, `tpov_0102:0766` / `:077a`, `tpov_00e2:18ba`, `tpov_00bb:33b1`), 0x81 doubles magic-user spells
  (`tpov_0102:02bb`, `pod-characters.md`), 0x84 the alignment item. On a scroll the three bytes are its spells
  (above 0x7F pending; `tpov_00bb:6c36`, View `tpov_00aa:0f54` at `:0f98`, `pod-spells.md`). Every reader is ported
  (ledger status W).
- **`ITEM0.DAX`: the item templates**, one block (id 1) of 254 × 17 bytes. The loader `tpov_0079:0024` (file name
  at `:0000`) gets 0x10DE bytes at DS:9CFF and copies records 1..254 to (i − 1) × 17. The module keeps them as one
  record list, `records/itemTemplates.json` (record k = template k + 1). PoD has no placed-treasure files
  (`ITEM1..n`). TREASURE (`pod-ecl.md`) and Create's `Finish` index it.
- **`ITEMS`: 2,048 bytes, 128 × 16 with no header** (PoR's, Curse's and SotSB's files are 2,050 with a 2-byte head).
  The program reads the whole file into DS:94D6 (`tpov_0079:0837`, up to 0x810 bytes). Type 0 is all zero; type 1
  has 1d8 / 1d8 at bytes 2–3 and 9–10, where PoR's codec puts the damage dice. The module writes the 128 entries with
  PoR's field names. Read for PoD (s215) through the recount `tpov_00ec:0ebf` and its helpers (`PodRecalc`): +0 the
  equipment slot (0..8, 9 ring, 2 body armour, 1 shield, 7), +1 the hands, +6 the AC (bit 7 set: has one, low 7 bits
  the value), +9 / +10 the damage dice bytes copied to 0x1F6 / 0x1F8, +11 the damage bonus (0x1FA), +13 the class
  mask (against 0x17B), +14 the flags (1 arrows, 2 the Dexterity missile bonus, 4 the Strength bonuses, above 0x7F
  bolts). The rest (s215 lane W4, a scan of
  every displacement DS:94D6..94E5 in pod110 plus the two 16-byte stack copies, `tpov_0062:1374` and
  `tpov_00a1:152b`): +2 / +3 / +4 the large-target damage dice, sides and bonus (only the Attacks copy
  `tpov_00a1:1403`, `:153f` / `:154a` / `:1555`; `Fight.RollAttacksPod`); +5 the rate of fire (`tpov_0062:13dc`,
  the attacks left `tpov_00a1:0e67` at `:0ec7`; `FightRules.RecalcAttacksLeft`); +7 the weapon class (1 or less
  halves against effect 0x42, above 0x7F against 0x43: `tpov_007c:17f2` / `:1841`, and `PodAi.WeaponWorth`
  `tpov_0062:1462` / `:1472`); +12 the range (`tpov_0062:0d60`, `:181f`; `tpov_00a1:1c7b`, `:3776`; `tpov_00ec:32a9`);
  +8 and +15: no reader (scan: every displacement 0x94DE / 0x94E5 in all units, and both stack copies). Every reader
  is ported (ledger status W). `BaseItemTable.FromItemsFile` skips 2 bytes (PoR's head):
  since s185 a PoD folder's and module's `ItemTypes()` take the file whole (`new BaseItemTable(bytes)`); before, the
  fight kit's item table and its recalculation were 2 bytes off.
- **Usability bits** (`PodItemClassBits`, `classBits` in `itemTypes.json`). The recount `tpov_0102:040c` clears
  0x17B and adds DS:6DB2[k] for each class k = 0..6 whose level 0x151 + k is above 0, or whose old level 0x158 + k is
  above 0 and below the highest level 0x138. The monster loader `tpov_006e:1dda` counts the levels only. The bits
  are cleric 0x02, druid 0x10, fighter 0x08, paladin and ranger 0x40, magic-user 0x01, thief 0x04; no class owns 0x20
  or 0x80. The class names are DS:0E57, string[26] each.
- **Effects: 9 bytes** (`.EFX`, `MON1SPC`), PoR's codec.

## 3. What the import leaves to other parts

- Art (`PodArtImport`): the VGA pictures, sprites, tiles and wall sets. Until it lands, the round trip runs with
  `art: false`.
- The program's tables, texts and sound (`PodProgramImport`); `PodGameDirectory.Program()` answers null.
- (Done: the shipped save, its codec and the engine save: `pod-save.md`.)
- Area names: areas are named "Script N". The off-map wrapping set is not read, settled by `PodExplore.Bounded` (`pod-explore.md` section 1).

The module opens as content (`GameModule.OpenContent`); `GameModule.Open` refuses it, because PoD's handler set is
not playable. `GameProfiles.Pod.Importable` stays false. Setting it lists PoD in the Client's library
(`MainMenuScreen.Listed`), and two tests then fail: `MainMenuScreenTests.The_cursor_starts_on_the_last_game_and_the_rows_go_round`
and `GameDetectorTests.The_pod_folder_is_pod_v110_by_its_game_exe`. The Client's import cache
(`PorModuleCache.Target`) has no PoD branch either.
