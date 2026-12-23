# Curse of the Azure Bonds (DOS v1.3): program tables and texts

Status: **partly built**. Where Curse's program (START.EXE, GAME.OVR) keeps the tables and texts PoR's importer reads
(`survey-cotab.md` §8.10), how each was found, and what the importer writes from it. Addresses as in `survey-cotab.md`:
DS:NNNN = Curse's data segment (paragraph 0x0ABE of the EXEPACK-expanded START.EXE), "OVR 0xNNNN" = a v1.3 GAME.OVR
file offset (`tpov_NNNN:off` in the `cotab13` project), `root:NNNN` = expanded START.EXE. PoR addresses are PoR v1.3's.

Method: each table is found through the code that reads it. The PoR reader comes from `PorProgram` / `PorSpellData`
(or the PoR spec), its Curse partner from `cotab-routine-ledger.md`, and the table's bytes are compared with PoR's.
Code: `GoldBox.Data.Cotab.CotabProgram` (the locator, over the shared `PorProgram` reader),
`CotabTextCatalog`, `Module.Cotab.CotabProgramImport` (the module files).

## 1. Text catalogue

PoR's catalogue (`PorTextCatalog`, 499 GAME.OVR keys and 8 START.EXE keys) mapped onto Curse's GAME.OVR by
`tools/scripts/cotab_text_catalog.py` (reads the two Ghidra exports, both GAME.OVR files and the two ledgers; prints
offsets only):

1. For each PoR key, the PoR routine that references the string (`mov di,imm / push cs / push di`) is found, and its
   Curse partner from the ledger. The key takes the string that partner references **with PoR's bytes**.
2. Else a string with PoR's bytes found once in Curse's GAME.OVR (the reader was not paired).
3. Else a hand-checked key: the partner's string at the same reference index, with other wording for the same job (4
   keys: `Msg.HmenuButton`, `Msg.Interrupted`, `PartyMsg.ModifyPrompt`, `CombatMsg.SelectCoin`).

**PoR's START.EXE strings moved into the overlay:** the status panel's three words, Guard's message, the two heal
messages and the member pick's two words sit in unit `tpov_00ed` (OVR 0x380BA–0x3A4C1), beside the partners of PoR START
0x1583, 0x3226, 0x2EEA and 0x37E8. So Curse's catalogue holds only GAME.OVR offsets (`ProgramTextCatalog` picks the
catalogue by GAME.OVR's size: PoR 206,105, Curse 272,137).

Result (s121): **415 keys** paired with PoR's in `text/en.json`: 405 by the three methods above (385 by the paired
routine, 8 of them the START.EXE strings above, 8 by content, 4 hand-checked), the others paired by hand since (s114:
the spell book words `Msg.InSpellBook`, `ToBeMemorised`, `ToBeScribed` and `Hall.ToChooseFrom` 0x2A4B1; s117:
`Msg.RestMenu`, and by their neighbours in the routine, in PoR's order, `Msg.TradeSelectCoin` 0x29C63 between TradeTo
and TradeHowMuch, `Msg.SelectCoin` 0x2C96D before HowMuch, `CombatMsg.SpellItemUncursed` 0x315A4 after
SpellCurseLifted, with other wording; s121: `Msg.CampPrompt` 0x1B382, "Camp:" with no trailing space, seen in
DOSBox-X: the items start at column 5, `cotab-spells.md` §18). The file held 832 strings at s117 (872 at s121, counted): the 414 of then, 166 of Curse's own
(`CotabTextCatalog.OwnKeys`: the start menu, the icon editor, the class change, the temple names, the spell-level
headings and others, each in its screen's spec) and the 252 item words (§3). `tools/scripts/cotab_text_keys.py
[--por DIR --cotab DIR] [--text]` lists the PoR keys Curse's catalogue lacks and, with the two folders, how often
PoR's bytes occur in Curse's GAME.OVR.

**Left out: 92 at s121, 83 since s151.** s151 went through all 92 (for each key: the PoR routine that prints it, its
Curse partner in `cotab-routine-ledger.md`, the partner's string references read against the catalogue, the Client's
use of the key on a Curse module) and **none is shown in play with the wrong text now**. Nine were paired
(`CotabTextCatalog`), five Curse labels added, one Client gate fixed:

- **Paired (9).** `Msg.IsItADeal` 0x297E2 (the sell routine's own copy of "Is It a Deal? ", between GoldPiecesForYour
  and Sold as PoR's; the second copy 0x29A24 is `IdentifyDeal`; before, a Curse sell asked PoR's fall-back
  "AGREED?"). `Msg.CombatOnly` 0x2F21F ("can't be cast here...", the first string of the camp cast `tpov_00c2:12e1`,
  then "Lose it? "; before, the fall-back "is a combat-only spell..." showed). `CombatMsg.Blocked` 0xB06F ("can't go
  there", the Move step over +6; the fall-back had the same words). `EffectLabel.0/1/2/4/6/7` (ids 4 Dispel Evil, 7
  Faerie Fire, 27 Fumbling, 35 Confused, 50 Hot Fire Shield, 54 Cold Fire Shield: PoR's labels for those ids are other
  texts; before, a Curse effect with one of these ids showed "EFFECT n" on the camp Display).
- **Added, Curse's own (5).** `EffectLabel.14`–`18`: ids 63 Minor Globe of Invulnerability, 68 enfeebled, 69 invisible
  to animals, 73 protected from dragon breath, 77 berserk (`CampSpells.CotabExtraLabelledEffects`). The Display
  `tpov_009d:103a` also differs in its spell-effect id list (PoR's without 13; `CampSpells.Display(c, cotab: true)`).
  Tests: `CampTests.Display_on_Curse_labels_five_more_effects_and_leaves_out_effect_13`,
  `CotabNameTablesTests.Curse_camp_display_labels_reach_the_page`.
  `ExploreScreen.AltXAllowed` (Client): Curse's fight Alt-X (`tpov_008d:48d9`, `MOV AX,2` before the ParamStr call)
  compares **ParamStr(2)** with the debug word DS:8C94 (`PartyMsg.DebugWord`), not PoR's ParamStr(1) with a GAME.OVR
  string (`CotabAltXWordTests`); before, it was off on a Curse module.

The 83 that stay out, by group (a re-import of a module made before s151 is needed for the 14 new strings):

| Why | Keys | Result (s151) |
|---|---|---|
| PoR only (46) | `End.0`–`End.12`, `End.File` | Curse's ending is `tpov_00ac:111c` (28 messages, `CotabEndScreens`, W in the ledger), no PoR text |
| | `Intro.0`–`Intro.28` | Curse's credits are its own page, `CotabIntro.0`–`29` (GAME.OVR 0x129–0x2C6) |
| | `Hall.Password`, `Fight.Password` | Curse's words: `PartyMsg.StartWord` (ParamStr(1), root:0000) and `PartyMsg.DebugWord` (ParamStr(2), DS:8C94; the start menu's J and the fight's Alt-X) |
| | `Hall.Understood` | PoR's training-hall password reply; Curse has no such screen |
| Window titles and prompts Curse does not print (6) | `Msg.DisplayTitle`, `LootTitle`, `ShopTitle`, `EndTitle`, `Msg.ViewPrompt`, `CombatMsg.ViewPrompt` | Curse's windows open with `root:1330` and no title, and its View menu has no prompt; the Client passes "" on Curse (`CampScreens.Display`, `VenueScreens.ItemPage`, `ClientPlayer` defeat box, `PartyMenuFlow` / `CombatItemScreens` View) |
| Display switches (4) | `Msg.MonstersOn/Off`, `PortraitsOn/Off` | Curse's Alter line has Pics / Animation switches, own keys `Msg.CotabPicsOn/Off`, `CotabAnimationOn/Off` |
| NPC share (1) | `Msg.TakesShare` | own keys `Msg.NpcHidesShare`, `NpcHis`, `NpcHer`, `NpcShareEnd` |
| Overland (1) | `Msg.RiverBlocks` | PoR's overland tile map step 0x16EE3 (GONE); Curse has no tile map (§6), so `AreaLoop` never raises it |
| Party menu (3) | `PartyMsg.KeepCharacter`, `AddExit`, `PortraitMenu` | Curse's create asks `PartyMsg.SaveCharacter`, its Add has its own source words (`PartyMsg.Add*`), the portrait menu is the icon editor (`PartyMsg.IconMenu1`–`5`) |
| PoR effect handlers with no Curse routine that prints the text (22) | `CombatMsg.` `Rots`, `StatusRotsAway`, `Drained`, `DrainedLevels`, `DrainedOneLevel`, `StatusDeadForever`, `StatusDrainKilled` (5 copies), `StatusEscapes`, `HandlerRakes`, `HandlerStronger` (2 copies), `HandlerNeedsGiantStrength`, `HandlerHardier` | the PoR routines (0xFFF4, 0x10D7D, 0x1151A, 0x161CD, 0x11BB2, 0x11D8F, 0xEE8E) are GONE in the ledger: Curse has no handler with them |
| | `CombatMsg.HandlerCharmGazes`, `EffectMsg.CharmGaze` (3 copies), `HandlerDiseased`, `HandlerHeldFast`, `HandlerSucksBlood`, `HandlerStartsTraining`, `EffectMsg.Reading`, `FearParalysis`, `FearWeakened`, `AuraParalysis` | the Curse partners exist (`tpov_00c2:5bee` for both Charm Gaze keys, `tpov_0064:2a19`, `tpov_00c2:44da`, `tpov_008d:45c6`, `tpov_00c2:42d0`, `:569e`, `:55f2`) but print nothing of PoR's (read: no string, or Curse's own texts, which have `EffectMsg.Cotab*` keys); the extra copies of PoR's bytes in Curse's GAME.OVR belong to Curse's own handlers |

Curse-only strings (its own Display switches, training-hall switches, new menus) have no keys yet; they come with the
Curse screens that print them.

## 2. Spell names and the spell table

- **Spell table DS:37DC**: entry id at DS:37DC + 16·id, ids 1–100, 16 bytes in PoR's field order. Reader: the casting
  class test `mov cl,4 / shl di,cl / mov al,[di+37DC] / cmp al,0 / jne` at OVR 0x39F5E in `tpov_00ed:286f` (the
  partner of PoR START 0x3262, which reads DS:31FA) and at OVR 0x2DFF2; 66 `mov cl,4 / shl di,cl` reads in GAME.OVR
  index fields 0–15 the same way. Entries 101 on are other data.
- Against PoR's ids 1–56: field 0 (casting class) is 0, 1 (ids 77–80), 2 (PoR's 1) or 3 (ids 36, 57, 59–65, 90,
  95–99), so Curse numbers the casting classes anew: 0 cleric, 1 druid, 2 magic-user, 3 item power (read from the casting level `tpov_00ed:286f` and the castable test `tpov_00c2:001e`; `FightSpells.CotabCasterLevel`); field 13 (AI priority) differs in 17 spells; the other
  fields differ in 8 cells. Ids 57–100 are Curse's new spells and item powers.
- **Spell names DS:27BF**: string[40], id × 41, ids 1–100; readers `mov dx,41 / mul dx / mov di,ax / add di,27BF` at OVR
  0x1A0D8, 0x2E524, 0x2E7D3, 0x2F2E4 (PoR: DS:28E9 at four places). The array ends where spell 1's entry starts
  (DS:37EC), as PoR's ends at its table (one entry earlier there). Ids 57, 59–65, 95–99 are empty (item powers);
  1–56 are PoR's names.
- Written: `text/en.json` `spellNames` (100 entries, the empty ones as ""), `rules/spells.json` (profile `cotab-1.3`,
  100 entries).

## 3. Other tables found

| Table | Curse | PoR | Reader (Curse; PoR partner) | Check |
|---|---|---|---|---|
| Turn undead | DS:0369 | DS:0447 | OVR 0x14678 in `tpov_008d:1228` (0x13965): row × 10 + column, the row from a DS table (`mov al,[di+00E9]`), not the record | rows 1–10 equal PoR's |
| AI step pattern | DS:02B8 | DS:02AE | OVR 0xC196 in `tpov_005a:073b` (0xB235), 0xC62D in `:09d1` (0xB3B2); PoR's pattern unchanged | rows 1–6 equal PoR's |
| Random item array | DS:082E | DS:0970 | OVR 0x2D450, 0x2D4CD in `tpov_00ba:1007` (0x25C99); PoR's pattern | same shape; some words differ (Curse's own items) |
| Item name words | DS:1042 | DS:10A7 | string[20] array, PoR's locator (stride 21, 250+ readable words) | `gbitem.py` reads it. **In the module since s117** as text keys `Item.Word1`…`255` (`CotabProgram.ItemWords`, `CotabTextCatalog.ItemWordKey`): 252 words; 62, 63 and 144 are empty and have no key (they read as no word). `ClientResources.ItemWord` reads them on a module, and the party pages take the module's item types (`Program.cs`) |
| Camp menu line | DS:042A | DS:0508 | OVR 0x1B417 in `tpov_009d:242b` (0x196A0); found by the camp loop's opening, not PoR's DS:49F3 anchor | the line differs (Curse's own commands) |
| Page prompt | root:5178's string | START 0x77F8 | PoR's locator, routine at root:5178 | same text; `text/en.json`'s `pagePrompt`, read on a module through `IGameContent.ModulePagePrompt` (s117) |
| View tables, sky colours, explore line | START file 45114 (by structure) | START file 52826 | `PorStartExe` (PoR's locator, found once); written as `rules/view.json` | wall-piece layout equal to PoR's value for value; the command line found (six words, Curse's own); the sky list DS:0A8A, 80 bytes before the table (§4b) |

**Combat map** (s100). PoR reads its tables at fixed DS offsets (`PorCombatTables`, `combat-map.md` "Tables"); each
Curse offset is the immediate of a `mov al,[di+imm]` (8A 85) reader at its place in v1.3's GAME.OVR, and the readers
of a table's other bytes agree (`CotabProgram.CombatMap`, which reads only the 272,137-byte overlay):

| Table | Curse | PoR | Readers (Curse) | Check |
|---|---|---|---|---|
| Directions x / y | DS:2696 / 269F | DS:2736 / 273F | `tpov_005d:03bb` / `:03d0` and at least ten more pairs | the 18 bytes are Core's `CombatTables.DirDx` / `DirDy` |
| Terrain (4 bytes each) | DS:26A4 | DS:2744 | byte 0 `tpov_0057:0dbf`, byte 1 `tpov_011c:0455`, byte 2 `:04d2`, byte 3 `tpov_0121:0245`; `mov bp,26A4` at six places or more as PoR's `mov bp,2744` | Curse's own values: sight height 1 where PoR has 0, other costs and tiles; entries 64 and 65 are the icon table's first bytes, as PoR's |
| Icon cells | DS:27A4 | DS:2844 | `tpov_0121:0037` (dx) / `:0057` (dy) | sizes 1–4 equal PoR's |
| Ring direction, ring start, arena direction, start x, start y, row bands | DS:02DC, 02EC, 02FC, 0300, 0308, 0310 | DS:02D2 … 0306 (+ 0x0A) | the fight start's unit `tpov_005d`: `:1682`, `:13ce`, `:1162`, `:1449`, `:147b`, `:1941` | the 0x70 bytes equal PoR's |
| Wilderness map | none | DS:3648 | — | Curse's wilderness arena builder `tpov_005d:0fc8` (PoR 0xD785, CHANGED-logic) fills the arena with 23 and takes the class from DS:0354[area kind], the kind being the byte at +0x342 of region 0 (DS:4FB2: VM $4CA1); no tile map (`cotab-fight.md`) |
| Wilderness classes | DS:0354 | — | `tpov_005d:099e` (`:0991`), area kinds 0..31 | Curse's own; `combatMap.json` `wildernessClasses` |
| Arena feature steps | DS:034C | — | `tpov_005d:0259` / `:0270` (bases 034B / 034F, index 1..4: N, E, S, W) | Curse's own; `combatMap.json` `featureSteps` |

The `mov es:[di+0300],bl` at OVR 0x180AB (`tpov_0099:007f`) is no writer of DS:0300: it writes plane 3 of the map
buffer through the far pointer DS:7220 (read s148).

Written as `rules/turnUndead.json`, `rules/aiSteps.json`, `rules/randomItems.json`, `rules/combatMap.json` (PoR's
shapes, profile `cotab-1.3`, which names the combat map's offsets: `CombatMapOffsets.Cotab13`); each rebuilds its bytes
(`CotabProgramTests`, `CotabFightKitTests`, and the importer notes a file that does not).

**Random treasure** (s150, decompiled; `EncounterRules.RandomItemTypeCotab`, `TreasureMaker.MakeCotab`). ECL
TREASURE with an id 129–254 (`tpov_003c:1b9d`) makes id − 128 items, each a type roll then the maker `tpov_00ba:1007`
(dice `tpov_00e3:1381` = n × 1dN):
- Type: 1d100 1–60 → PoR's second 1d100 table (1–47, 50–59 as rolled, 45 → 59; 60–90 → 1d10 36/35/34/37/38;
  91–94 → 73; 95–97 → 93; 98–100 → 77), but **48–49 → 59** (PoR leaves the type unset); 61–85 → 61; 86–92 → 62;
  **93–98 → 1d15: 1–9 → 71, 10 → 84, 11–15 → 79** (the program tests 91–98; 91–92 are taken first); **99–100 → 59**
  (PoR: 69).
- Plus (`tpov_00ba:0fcf`): 1d20 1–14 → +1, 15–20 → +2; **never +3** (the result is unset outside 1–20).
- Maker: PoR's plussed branch (1–59, 73, 77, 93) with PoR's words, weights and value multipliers, except the
  javelin's 1d5 = 5 copies entry **0x31** (PoR: the stray 0x90) and bracers name only AC 4 (0xDD) and 6 (0xDE).
  Scrolls 61/62: 1d3 spells, each **1d5 levels**: 61 → 1d13+8, 1d7+28, 1d11+44, 1d9+80, 1d4+90; 62 → 1d8, 1d7+21,
  **1d8+36** (PoR 1d9+35), 1d5+65, 1d6+70; value 300 × level. Array entries: 63/67 → 0x29, 78/79 → 0x21, 84/92 →
  0x09, 71 → 1d8 (1–5 → 0x11, 6–8 → 0x01); 69, 70 and every other type make a blank item. The copy sets plus and
  save bonus 1 for every entry (no 0x61 case). The random type roll reaches 59, 61, 62, 71, 79, 84 and the plussed
  types; the maker's only caller is TREASURE (`tpov_003c:1e9b`), so its 63, 67, 78 and 92 branches are dead in v1.3.

## 4. Experience and level stats

**Experience DS:4293**: readers `mov dx,63h / mul dx / mov di,ax / add di,cx / cmp word [di+4295h],0` at OVR 0x24FB2
(`tpov_00a7`) and 0x31DD9 (`tpov_00c2`); PoR's are the same code with 0x38 (GAME.OVR 0x1C55C, 0x29D12). So a class row
is **99 bytes**: longints for levels 0–12 (levels 0, 1 are other data, as PoR's), then 47 bytes that are the class's **spell-slot
gains** (s117, below; non-zero only for cleric, paladin, ranger, magic-user). The reader takes level + 1, so at level 12 it reads
the first slot-gain bytes as a longint (as PoR's reads past its rows). Druid and monk rows are −1 throughout; −1
marks a level the class does not reach. Where PoR's class reaches a level, Curse's value is PoR's. Written:
`rules/experience.json`, levels 2–12. The fight kit of a module rebuilds Restoration's rows from it
(`FightKit.CotabExperienceRows`); since s117 the rows are the program's bytes from byte 8 on, the tails coming from
`rules/levelStats.json`'s `slotGains` (a module imported before reads 0 there; only Restoration on a class at level
12 or 13 reads them, as the next level's longint).

**Level stats.** PoR's routine 0x2AA87 is Curse's `tpov_00fe:000f` (OVR 0x3AC6F), CHANGED-logic, with helpers
`:07fb` and `:0aea`. The locator finds it by its opening (once in GAME.OVR) and reads each table's immediate at its
place, checking the opcode (PoR's method):

| Table | Curse | Index | PoR | Check |
|---|---|---|---|---|
| THAC0 | DS:3E3A (routine +0x3F2) | class × 13 + level, levels 0–12 | DS:3C7C, × 11 | ends at DS:3EA2, the class-bit table; cleric 0–10 equal PoR's. Fighter level 0 is 39 (PoR 40), fighter, paladin and ranger level 2 is 40 (PoR 41), magic-user levels 0–5 are 39 (PoR 40): differences, not errors |
| Saving throws | DS:45BE (+0x8B9) | class × 0x3C + level × 5 + save, levels 1–12 | DS:426E, × 0x2D, 1–9 | cleric 1–9 equal PoR's; a class's level 0 cells are the class before's level 12 |
| Thief by level | DS:3EC0 (+0xC47) | level × 8 + skill, levels 1–12 | DS:3CF3, 1–9 | 1–9 equal PoR's |
| Thief by race | DS:3F20 (+0xC26) | race × 8 + skill, races 1–7 | DS:3D3B | follows level 11 (PoR: level 8); races 2–7 equal |
| Thief by Dexterity | DS:3F33 (+0xCD9) | Dexterity × 5 + skill | DS:3D4E | Dexterity 9–18 equal; two mistyped entries mended in play (`original-bugs.md`) |
| Spell slots | DS:42BC, 43E5, 4448, 44AB (+0xBF, +0x18A, +0x245, +0x31B) | level × 5 + spell level 1–5, levels 2–12 | DS:40BC, 41D4 (× 3) | decoded s117: the four immediates are DS:42BC + 99 × class for classes 0 cleric, 3 paladin (from level 9), 4 ranger (from level 8), 5 magic-user, in the routine's order, so each table is the **tail of its class's experience row** (levels 11 and 12 lie in the next row's first 8 bytes; the other classes' tails are 0). The routine adds a row to the record's slot counts for every level up to the class level (increments; PoR's rows are totals). Reader: `CotabPorImport.RecalcSpellSlots` |
| Race / class list | DS:3FFA (`tpov_00fe` OVR 0x3B9D0) | race × 14 | — | a count and class-combination ids per race (Create's class choices, `CotabCharacterCreation.ClassChoices`); not a name table: the names are §4a. Located by its readers (s117, `CotabProgram.ClassesByRaceBase`: `mov al,es:[di+74h] / cbw / mov dx,0Eh / mul dx / mov di,ax`, then `mov al,[di+imm]`, six in GAME.OVR, all agreeing), written as `rules/creation.json` (`CreationDocument`, races 1..7; race 0's row is the race limits' last bytes) |

Written: `rules/levelStats.json` with THAC0, saves and the three thief tables and **no** `clericSlots` / `mageSlots`
(optional fields; PoR's file always has them); since s116 also `classLevels`, the class table **DS:3EBB** (8 bytes
by class, the level from which a class gains no more Constitution hit points: 10 15 10 10 11 12 11 19; read by the
ability recalculation `tpov_00e3:18d9`, training and the fixed Raise Dead), which `CotabFight.Kit` hands to
`FightKit.CotabClassLevels` on a module (before, a module carried none and the Constitution branch did nothing);
since s117 also `mageSlotRows`, the 641 raw bytes from **DS:44AB** that the item handler `tpov_00af:1b04` kind 1 reads
(row = magic-user level × 5, columns 1..5, increments; the bytes past level 12's row included, as a signed level
reaches them: they overlap the tables after, which the encoder checks), handed to `FightKit.CotabMageSlotRows`; and
`slotGains`, the four slot tables above (class, `dsOffset`, levels 2..12 × spell levels 1..5). `mageSlotRows` starts on
the magic-user's `slotGains` and runs over the next experience rows and the saves: where two fields or two files give
the same byte they must agree (`PorRulesTables` encoder, `CotabFight.DataSegment`). The `cotab-1.3` rules profile carries the dimensions (experience
stride 0x63 and levels 2–12, THAC0 13 levels, saves stride 0x3C and levels 1–12, thief levels 1–12); `por-1.3`
keeps PoR's.

## 4a. The name tables (the character page)

The character page `tpov_00af:0081` (PoR's 0x21084) indexes five string tables with the record byte (signed), each a
row of Pascal strings of a fixed stride; Create's lists read the same tables. Read s102; each table ends where the
next begins, which fixes the counts:

| Table | DS | Stride | Entries | Record byte | PoR |
|---|---|---|---|---|---|
| Class | 0x0CB8 | 27 | 0..17 (ends at 0x0E9E) | +0x75 | DS:0D38 |
| Race | 0x0E9E | 10 | 0..7 (ends at 0x0EEE) | +0x74 | DS:0F03 |
| Alignment | 0x0EEE | 17 | 0..8 (ends at 0x0F87) | +0x11B | DS:0F53 |
| Gender | 0x0F87 | 7 | 0..1 (the coin names follow at 0x0F95, 11 bytes each) | +0x119 | DS:0FEC |
| Status | 0x0FE2 | 13 | 0..9 (entry 10 is empty) | +0x195 | DS:1047 |

Curse has no `rules/program.json` (its data segment is not handed to PoR's fixed-offset readers), so the module carries
these as text keys in `text/en.json` (`CotabTextCatalog.Image`: `PartyMsg.Race0..7`, `Class0..17`, `Gender0..1`,
`Alignment0..8`, `Status0..9`, read from the player's START.EXE by the importer), and the Client's pages take them
from there when the game has no PoR program (`ClientResources.Load`). A byte past a table reads whatever lies there
in the program (another table's entry, a coin name, stray bytes): a broken screen, fixed (s139, `original-bugs.md`): the
Client shows its own word with the number (`CombatSheet`: "RACE 9"; `CotabNameTablesTests`). The coin names DS:0F95 are
carried as `PartyMsg.Coin0..6` and drawn by the character page's money lines (`ClientResources.SheetCoin`).
The spell lists' level headings DS:0877 + 41·level (levels 1..9, string[40]s; `tpov_00c2:0a74`, PoR's DS:0A79) are
carried the same way as `Msg.SpellLevel1..9` (s112; `ClientResources.LevelName` on Curse).

## 4b. The 3D backdrop (s115)

The view's picture at script 1, (1, 1) north differed from DOSBox-X (s114): Curse's backdrop is not PoR's.

- **Sky colour** (redraw `tpov_010d:00ba`, when $4BE6-area word 0x1CC ≠ 0 and DS:4FE0 = 0; the engine tests the same since s125): DS:7224 = DS:0A8A[$4BFD], or
  DS:0A8A[$4BFE] when the party's square has an event byte ≥ 0x80 (area words 0x1FA / 0x1FC). The Client read PoR's
  $49FD / $49FE on Curse, which are not Curse's cells: fixed (`EclMemory.SkyCell`, `BackdropRule.For`). DS:0A8A (START file 45034) holds 0, 15, 4, 11, 13, 2, 9, 14
  twice, 80 bytes before the piece table (DS:0ADA, file 45114); the importer took PoR's distance (102) and carried
  the wrong 16 bytes (3, 5, 2, 8, …): fixed (`CotabProgramImport.SkyColours`). **A Curse module needs a re-import**
  (`rules/view.json`).
- **Video byte DS:5000** (`root:1c7c`): 0 CGA, 1 EGA (the adapter letter 'E'), 2 Tandy ('T'); the DOSBox-X rig is EGA.
- **CGA (DS:5000 = 0)**: with DS:8B81 set the redraw computes horizon 1 / horizon 2 from DS:7603 and the ground from
  DS:7602 through `tpov_010d:0014` / `:0048` / `:007c` and stores the four through `tpov_0116:0165`. The three maps
  are PoR's (`BackdropRule.Horizon1` / `Horizon2` / `Ground`: 8 → 0 / 8, 0x41 → 0 / 7, else 15 / 7; ground 0x0B → 8,
  6 → 1, else 6; 768 unicorn cases). DS:7602 / 7603 are Curse's $C059 / $C05F (the special write `tpov_004c:0d52`
  sets them and DS:8B81), 0xDB / 0xE8 at start-up (`tpov_0060:0054`) and 0x41 / 9 at the script init
  (`tpov_004c:0207`), as PoR's. The draw `tpov_0116:0184` fills 43 / 1 / 2 / 42 rows at screen y 16, 59, 60, 62 (x 11
  bytes in) and draws no picture. The Client has no CGA mode: `CotabBackdrop.Fills(0, …)` is the port, matched under
  unicorn, not drawn anywhere.
- **EGA / Tandy (DS:5000 ≠ 0)**: the redraw sets the ground DS:7227 = 8 and leaves DS:7225 / DS:7226. DS:7226 is
  written only by `tpov_0116:0165`, which on this branch only the main program calls (`root:026c`, with the bytes it
  just read: no change), so it keeps its start value (BSS, not read). It never shows: SKY 252 covers it (below). The draw
  fills the sky 44 rows from y 16, DS:7226 2 rows from y 60 and the ground 42 rows from y 62 (no horizon 1), then,
  on a square with event byte < 0x80 and sky colour 0x0B, the sun (DS:723E) by the hour $4BC9 (area word 0x192, read
  unsigned) and the facing DS:722B (`root:2c23(screen, pic, 1, 0, row, column)`):

  | Facing | Hours | (row, column) |
  |---|---|---|
  | 2 (east) | 1–5 | (7 − h, 9) |
  | 4 (south) | 3–5 | (7 − h, h − 1) |
  | 4 (south) | 13–15 | (h − 11, h − 6) |
  | 6 (west) | 13–18 | (h − 11, 2) |

  and, facing north (0) under the same test, DS:723A at (2, 2); last, always, DS:7242 at (7, 2). The draw
  `root:47ba` (EGA; `:4529` CGA, `:4a6c` Tandy, the same shape) multiplies the first by 8 × the screen width: (row,
  column) in text cells, the view box at (2, 2).
- **The SKY blocks** (s116): the loader `tpov_0060:0054` (EGA / Tandy only) calls `root:2371(&ptr, 0xd, 1, block)`
  with the blocks as literals: DS:723A = SKY 250 (88×16 clouds and mountains), DS:723E = SKY 251 (24×24 sun),
  DS:7242 = SKY 252 (88×48 ground). All three are drawn **masked**: `2c23`'s first flag byte 1 takes the masked copy
  `root:4c43` (`(screen & mask) | picture`; flag 0 would take the plain copy `:4be4`) in every video branch, and
  `root:2505` builds the mask from colour 13 (the loader's 0xd). SKY 252's rows 0–2 are colour 13 (the sky shows
  through at view rows 40–42), row 3 black, rows 4–5 colour 7 over the horizon-2 band, rows 6–47 the cobblestones
  over the whole ground band: on EGA the ground fill and DS:7226 never show. The Client drew the pictures opaque
  (colour 13 as magenta under the clouds, around the sun and over view rows 40–42): fixed s116.
- **Decode `root:2505` and mirror `root:2df4` against PoR's START 0x48E5 / 0x5C07** (s150, decompiled side by side):
  the CGA (DS:5000 = 0) and Tandy (2) branches of both are PoR's, unchanged. The only change is in the **EGA (1)**
  branch, and it is one change of the see-through mask's layout, not of the pixels:
  - PoR keeps **one mask byte per 8-pixel block** (0x48E5 stores 0x4640's byte at mask[n++] and ANDs the four plane
    bytes with ~mask[n − 1]). Curse keeps **one mask byte per plane byte**: `root:2505` gets the same byte from
    `root:2260` (PoR's 0x4640) and FillChars it 4 times (`root:aa42(mask + i, 4, byte)`, i the plane-byte index, +4 a
    block), then ANDs each plane byte with ~mask[i]. The four copies are equal, so every pixel's see-through bit is
    PoR's. The plane bytes themselves are decoded as in PoR (masks DS:2590 = PoR's DS:25F6).
  - `root:2df4` follows the new layout: PoR mirrors the mask in a separate pass after the planes (0x5AC4 bit
    reverse, byte k of a row to byte width − 1 − k); Curse bit-reverses each of the four mask bytes in the plane loop
    (`root:2cb1` = 0x5AC4), from the mirrored block's plane offset to the target's. Same mirrored mask per pixel.
  - Why: Curse's EGA blits are the shared byte copy `root:4c43` (`(screen & mask) | picture`, picked by `root:2b37`
    → `:471d`), which needs a mask byte for every picture byte. The engine keeps a per-pixel see-through flag
    (`IndexedFrame.DrawTile`, `CombatArt.Draw(mirror)`), so the layout change draws the same and needs no port;
    the two ledger rows count W on this reading.
  - **D (s151)**: the seed-0 demo fight in DOSBox-X EGA (3000 cycles, `MACHINE=ega`, video E) against the Client
    (`fight_frames.py grab` on both, `d` at the first title, as `cotab-start-menu.md` "The demo fight with one seed"):
    44 of the Client's 45 frames held 0.3 s or more are found pixel for pixel among DOSBox-X's (the one left is the
    logged off-screen facing bug, the struck dragon, 1547 pixels). Two of the equal frames (Rustle attacking the black
    dragon, DOSBox-X frames 685 / 688) hold a **mirrored masked icon**: Rustle (facing south-west toward the dragon,
    so mirrored by `root:2df4`; icons face right in the art) at (104, 56) over the grey ground beside grass and a tree;
    his see-through pixels show the ground in both. The dragon (facing east, as stored) is equal in eight frames.
- **Under unicorn** (s116, `tools/scripts/cotab_backdrop_oracle.py`, fixture `cotab/backdrop-oracle.json`,
  `CotabBackdropProgramTests`): the three CGA maps on every byte (768 cases), the draw `tpov_0116:0184` on 750 made-up
  states (video byte 0 / 1 / 2, the band bytes, facing incl. odd values, hour 0–23 and any word, event byte; the fills
  `root:3fc7` and pictures `root:2c23` trapped and logged) and the redraw `tpov_010d:00ba` on 750 (DS:72A4, DS:4FE0,
  DS:759A, DS:8B81, DS:7602 / 7603, area words 0x1CC / 0x1F6 / 0x1FA / 0x1FC, event byte; `tpov_0116:0820` and
  `tpov_0110:087a` trapped): `CotabBackdrop.Fills`, `Pictures(video, …)` and `Redraw` give the same calls and bytes.
- **DOSBox-X against the Client, pixel by pixel** (s116; EGA, CYCLES 20000; the Client `--module` of a fresh import
  `--art dos --sound off --seed 1`; both screens reduced to 320×200 EGA indices): test saves from
  `cotab_test_save.py GAME GAME/SAVE <L> …` loaded on both sides (DOSBox-X: Return until the wheel, a, Return, L, the
  letter, B; the Client `--save <path to SAVGAM<L>.DAT> --cotab <game>`). Every view matched: 0 differing pixels in
  the 88×88 view (the only differences on screen are the Client's help lines, text rows 20–22):

  | Save | Args | Seen |
  |---|---|---|
  | C | `--script 1 --pos 1,1,0 --map 1` (hour 0) | sky 11, the cloud strip (SKY 250) masked, sky through 252's top rows |
  | D | `--script 1 --pos 1,1,2 --map 1 --cell 0x4BC9=3` | the sun at (4, 9), behind the right wall |
  | H | `--script 1 --pos 1,1,2 --map 1 --cell 0x4BC9=1` | the sun at (6, 9) |
  | G | `--script 1 --pos 1,1,4 --map 1 --cell 0x4BC9=4` | the sun at (3, 3) above the wall ahead |
  | E | `--script 1 --pos 1,1,4 --map 1 --cell 0x4BC9=14` | sky 0 (script 1 picks a dark sky at 14:00): no sun |
  | F | `--script 1 --pos 1,1,6 --map 1 --cell 0x4BC9=15` | sky 0, no sun |
  | I | `--script 1 --pos 1,3,0 --map 1` (hour 0) | the shop's square, event 0x82: sky 15 from $4BFE, no cloud strip |

  Not comparable: save J (`--script 16 --pos 10,3,4 --map 16 --cell 0x4BC9=14`, a dungeon on disk 3). These test
  saves carry save A's wall-set words (DS:722E = 0), so the Load reads no map; DOSBox-X draws the backdrop (sky 0,
  SKY 252) over the empty map buffer, the Client has no map and prints NO VIEW. A real save in a 3D area always has
  its wall sets, so play never meets this (settled s151 by rule (b): a test-save artifact, not program behaviour; the
  program loads the area's wall sets at entry, and a dungeon comparison would need a save that holds them).

  The afternoon sun (hours 14–18) is not seen in DOSBox-X: script 1 shows sky 0 at those hours. Its choice (read
  s117): the init $8014 stores $4BFE := 9 (colour 15, the white of event squares) and calls $9D7E, as does vector 0
  ($8137) on every step: $4BFD := 11 (colour 11), or **8 (colour 0) when the hour $4BC9 ≥ 14**. So hours 0–13 have
  the day sky and the sun's morning places, hour 13 its first afternoon place (south (2, 7), west (2, 2)), 14–23 the
  dark sky. The placement for 14–18 rests on the unicorn cases and the morning shots, which use the same draw.
- **Other areas, other wall sets** (s121; DOSBox-X EGA at 10000 cycles against the Client, whole screens as 320×200
  EGA indices). The saves get their map and wall sets by the program's own NEWECL: script 1 at 7,13 facing east,
  the step vector pointed at `SAVE disk → $7F12; NEWECL N; EXIT` in free script space:
  `cotab_test_save.py GAME GAME/SAVE <L> --script 1 --pos 7,13,2 --map 1 --cell 0x4BC9=<hour> --code
  0x9D00=0900<disk>01127F2000<N>00 --vector 0=0x9D00` (disk and N as two hex digits). Keys on both sides: Load,
  Begin, Return ×2 (script 1's opening), Up (the step runs the NEWECL), then the walk in the table. Each key is sent
  after the screen stood still for a second, and the shot is taken when it stands again.

  | Save | N (disk), hour | Wall sets | Keys after Up | Compared |
  |---|---|---|---|---|
  | B | 16 (3), 3 | 5 / 6 / 7 | Return ×3 (menu, two pages), Return ×2 (area map on, off), Right ×2, Up | Yulash at 0,6 E / S / W with the sun, the area map, the way out to the overland's question: 0 pixels (one cell of the HP column: the entry's random damage) |
  | C | 16 (3), 10 | 5 / 6 / 7 | Return ×3, Right ×4, Up | four facings at 10:00 (the sun elsewhere), the checkpoint's question: 0 |
  | D | 32 (4), 3 | 9 / 10 / 11 | Return ×5, Right ×4, Up ×2 | Zhentil Keep at 2,0 S / W / N / E (sun, cloud strip, gate): 0 |
  | F | 64 (6), 9 | 17 / 18 / 16 | Right ×3, Up | Myth Drannor at 7,13 E / S / W / N, cloud strip, and its area map in four facings: 0 |
  | G | 49 (5), 3 | 12 | Return, Right ×3, Up ×2 | the village at 3,0 S / W / N / E: 0 after the position line fix below |
  | I | 53 (5), 3 | 14 / 15 / 8 | Return ×5, Right ×4, Up ×2 | the tower's red rooms (sky 10), six views: 0 |
  | J | 66 (6), 9 | 13 / 16 | Right ×3, Up ×2, Left, Up | the ruins, seven views, and the area map in four facings: 0 |

  Outside the 3D views the only differences are the Client's own help lines (text rows 20–22 at the command line,
  rows 12–13 during a page or menu). A random encounter on a step (DOSBox-X seeds from the clock) ends a walk
  early: compare the shots before it. Script 51 (hours 3 and 15, saves H / E) goes straight into its story pages
  and gives no free view.
- **The other scripts** (s122; the same rig and cycles, one save per script, the walk driven by a script that waits
  for a still second before each key and keeps every frame; wall sets and sky as the script's LOADPIECES and its
  $4BFD / $4BFE stores name them). Keys after Load, Begin: Up (the NEWECL), then the list.

  | N (disk) | Map, wall sets, sky stores | Keys after Up | Compared (pixels apart outside the Client's hint lines) |
  |---|---|---|---|
  | 2 (2) | map 1, 1 / 2 / 4, $4BFE 10 | n (the rest question), Return ×3 | the inn at 9,3 S, the three pages up to the fight: 0 |
  | 3 (2) | 3, 1 / 2 / 4, $4BFE 13, $4BFB 1 | Return, Right ×2, Up, a ×2, Left, Up | the sewers' entry page and E / S / W, a step, the line without x,y and no area map on A: 0 |
  | 4 (2) | 4, 1 / 2 / 4, $4BFE 9 / 10 | Return ×3, Right ×2, Up, a ×2, Left, Up | the hideout's three pages, 7,13 E / S / W, a bump, the area map on and off, 7,14 S: 0 |
  | 17 (3) | 17, 3 / 6 / 7, sky 8 | Return ×5, Right ×2, Up, a ×2, Left, Up | five pages, the pit at 0,0 E / S / W, the area map: 0 |
  | 21 (3) | 21, 3 / 5 / 7, sky 8, $4BFB 1 | Return, Right ×2, Up, Return ×2 | the page, E / S / W, the way out's question, the overland's prompt and Shadowdale's menu: 0 |
  | 33 (4) | no LOADFILES (the rig keeps map 1), 3 / 10 / 11, $4BFE 8, $4BFB 1 | Right ×2, Up, a ×2, Left, Up | no entry text; E / S / W, two steps: 0 |
  | 34 (4) | 33, 3 / 8, $4BFE 8 | Return ×9 (the fourth on the menu's lit word), Right ×2 | nine pages with the beholder's pictures, 12,7 W / N / E: 0 but the pictures' animation frame (402–553 pixels in the box on four shots taken while it moved) |
  | 37 (4) | 37, 8 / 10 / 11, sky 8, $4BFB 1 | e (Explore), Return, Right ×2, Up | the shop's question, the foyer's page, S / W / N, the way out to the overland's prompt: 0 |
  | 50 (5) | 50, 8, $4BFE 10 | none | the lava tube's entry page at 15,5 W (a fight follows): 0 |
  | 51 (5) | 51, 14 / 15, $4BFE 10, $4BFD 11 / 8, $4BFB 1 | Return ×10 | the courtyard at 7,13 E under two pages and a menu, the roof at 3,1 S with its pictures, the bonds fading (below): 0 but one animation shot (385) and one pixel of the faded picture |
  | 67 (6) | 67, 13 / 16 / 3, $4BFE 13 | Return ×11 | the kitchen's page, the walk west (6,13, then 0,13 on the line), eleven pages with pictures: 0 but one animation shot (29) and the first view's sky (below) |
  | 69 (6) | 69, 17 / 18 / 13, $4BFD 11, $4BFB 1 | Return, Right ×2, Up, Return ×2 | the page, E / S / W, the way out, the overland's prompt (64 pixels: the marker's blink) and menu: 0 |

  **Widened s125** (the same rig; the Client's hint rows aside, 0 pixels on every shot): script 32 (Return ×5, a,
  Right ×2, a: Zhentil Keep with its area map on, turned and off), 49 and 53 (`a` changes nothing on either side),
  script 33 on script 32's map as play enters it (the rig's code runs LOADFILES 32, 2, 255, LOADPIECES 9, 10, 11
  and $4CE3 = 255 before NEWECL 33: the shrine's picture, three pages, the scripted walk, 9,11 W / N / E and a
  step; shots 10 s after each key), script 50 with $4C60 = 1 (its page without the fight, then the area map on,
  turned, off) and entered with $4BF2 = 51 (the files, no page). The area map now stands compared on 4, 16, 17,
  32, 50, 64 and 66.

  Found and fixed on the way (each read in the program, then seen equal):
  - **The old view under the new script's entry text.** The script switch `tpov_003c:3677` runs vector 4 before its
    view redraw, so the window keeps the old script's view through vector 4's pages (script 1's corridor under the
    sewers', the hideout's, the pit's … first page; 4817 pixels in the box before the fix). The Client drew the view
    from the live state on every frame: it now keeps the view it showed from the switch's start to the first routine
    that draws one (`EclVm.ScriptSwitchStarted` / `ScriptSwitchEnded`, `ClientPlayer.ViewHeld`). A switch whose
    rule draws no view (3D to mode 3) leaves the old one up after its end too: seen in DOSBox-X and built s125
    (`cotab-ecl.md` §7 "A switch whose rule draws no view").
  - **CALL $C01E sets DS:8B82** on Curse (`tpov_004c:1b01`'s last store; PoR's sets no flag), so the CALL $2E10 after
    it redraws the view and the position line: script 67's walk ($93EB: facing, $2E10, DELAY, $C01E, $B200, DELAY,
    $2E10, DELAY per square) shows every square and "6,13", then "0,13"; the Client stayed at "7,13" and stood still
    over a second mid-walk, so a key meant for the next page was lost (`EncounterHost.Call`,
    `ClientPlayer.ViewRedrawn`).
  - **A script's own $4CFF.** Scripts 4 ($83E6), 18 ($95E5), 34 ($8365) and 51 ($8415) store 1 or 255 in $4CFF
    before a PICTURE (the bonds fading): the frame draw recolours the PIC on every pass of the menu wait until its
    key clears the cell (`cotab-ecl.md` §5b), so by the time the page stands the box is all light red (script 51,
    PIC 55; one stray pixel differs, the generator's). The Client showed the picture unchanged (3094 pixels):
    `ClientPlayer.ShowPicture` / `MenuEnded`. Paced s125: one recoloured draw per pass of the wait, 0.82 s each at 3000
    cycles, on both sides (`cotab-ecl.md` "$4CFF").
  - **The backdrop's event byte is DS:722D**, as last read, not the map's byte now (`PorGame.BackdropEvent`).
  - **The sky is latched at the redraw** (DS:7224 := the list's colour inside `tpov_010d:00ba`; the draw
    `tpov_0116:0184` reads DS:7224). Script 67's vector 0 stores $4BFE = 13 after the switch's redraw: entered
    from script 1 (the rig; $4BFE = 9) DOSBox-X shows the white sky for one page, where the Client, reading
    $4BFD / $4BFE on every frame, showed the new one (1280 pixels). In play script 67 is entered from 66, which
    stores 13 too: no difference there. Built s124: `CotabBackdrop.LatchSky` keeps the cell's value
    (`EclMemory.SkyLatched`) at the three redraws the engine has (the area loop's `AreaLoop.Redraw`, the script
    switch's in `EclVm.FollowScriptChangeCotab`, CALL $2E10's in `EncounterHost.Call`) and `BackdropRule.For` reads
    it; a turn or the area map draws with the kept colour. Before a game's first redraw the cells are read. Tests:
    `CotabBackdropTests.CurseSkyIsLatchedAtTheRedrawAndKeptUntilTheNext`,
    `CotabViewRedrawTests.The_sky_is_taken_at_a_redraw_and_kept_until_the_next` (the rig's shape).
- **The position line without "x,y "** (found by save G). `tpov_00ed:2b66` puts the coordinates in only while
  globals word 0x1F6 is 0: that is Curse's cell **$4BFB** (PoR's $49FB), the same word that makes A print its
  message instead of the map (`tpov_0099:08df`) and clears the map flag in the view redraw. Script 49 stores 1
  there ($8028): DOSBox-X shows "S 03:00", the Client showed "3,0 S 03:00" and would have shown the area map (it
  read PoR's address on Curse's memory, always 0). Fixed: `EclAreaLoopRules.NoAreaMapCell` (Curse 0x4BFB),
  `AreaLoop.AreaMapAllowed` (the A command, the redraw, the position line, the QoL automap);
  `CotabCommandLineTests.The_no_area_map_cell_hides_the_coordinates_and_the_map`.
- **A NEWECL in a loaded game's init, 3D to 3D** (the test rig only, settled s122). From the redraw rules
  (`cotab-ecl.md` §7): Begin leaves the start menu on the screen and the area loop draws the layout
  (`tpov_00ed:2a29` mode 4) only in its own redraw, after vector 4 and any switch it started; the switch's redraw is
  the view alone (`tpov_010d:00ba`) and a LOADFILES / LOADPIECES ends by clearing DS:8B88, the "layout owed" byte.
  So the new script's view and text go over the menu's screen and nothing draws the frame until a command does.
  Headless (s122, wider s125: `goldbox-tools ecl-run GAME N --vm ecl-cotab-1.3 --cell 0x4BF2=N --vector 4`, the
  cells $4C00–$4CFE and $7F79–$7F82 all 0, all 1 and all 255, menus answered 0 and 1): 21 of the 25 vectors 4 end
  without a NEWECL. Script 48's leaves at once in every state (no save is made in it). **Scripts 35, 80 and 81
  reach one through their menus**, and all three hold a `PROGRAM 9` (camp, so a save): 80 and 81 are the overland
  (mode 3, the big picture covers the screen: nothing of the menu shows), 35 is the tavern and court of Zhentil
  Keep, 3D to 3D (NEWECL 32 when it lets the party go). A save made in script 35 does show the start menu under
  its pages in DOSBox-X (s125, `original-bugs.md` "A loaded game's first texts go over the start menu"); the
  engine draws the layout first and keeps it so. Seen s121 with the rig's save and `--vector 4=0x9D00` (Begin's
  init runs the NEWECL): the new script's view at (3, 3) and its text over the start menu's screen. Not ported.
  **A real save from 35's camp, played through on both sides** (s127 made, s129 checked): the program's own save
  from the cell's `PROGRAM 9` at $812D (fixture `tests/fixtures-private/cotab/court-save`, slot D; `strong/` = the
  same with every member's HP 250, byte 0x1A4). It holds $4BF2 = 35, $4CE4 = $4C0E = 255 and what the script wrote
  before the camp ($7EC6 = 80, $7EE1 = 255), position 10,1 N, mode byte 2, wall sets 9, 10, 11. Loaded, vector 4
  runs the trial: PICTURE 32 and "OYEZ" over the start menu (the original bug above), NOT GUILTY / GUILTY, the
  pages, the walk to 14,1, RANDOM #4's monsters (DOSBox-X: gladiators in one run, manticores in another; the
  Client's run: ogres, $7F7B = 1), COMBAT, the loot menu inside COMBAT, the escort-outside line with no key, the
  walk, the magistrate's page in the full layout (the fight's redraw drew it), the magistrate's closing line and
  NEWECL 32: script 32's view at 10,2 S under that text, AREA lit on the command line. The loot line differs with
  the fight: DOSBox-X's manticore fight, ended by "CONTINUE BATTLE" `n`, gave VIEW POOL EXIT and Exit went on at
  once; the Client's ogres left money (VIEW TAKE POOL SHARE EXIT), so Exit asked whether to go back (No goes on).
  **The question with treasure left** (s130, DOSBox-X): the save's `RANDOM #4` at $8350 (bytes `08 00 04 01 7b 7f`) made
  `SAVE #1, [$7F7B]` (`09 00 01 01 7b 7f`; index 1 = block 35, the ogres, 13) and the ogre record's three hit-point
  words set to 1 (`cotab_mon_patch.py MON4CHA.DAX 35 0x78=1 0x12C=1 0x1A4=1`), the `strong/` party, `q` for each
  member (about 5 rounds), the continue-battle question `n`: the victory line (216 experience points each), Return, the loot menu. Exit:
  the question whether to go back for the treasure left, with YES lit first; YES goes back to the loot menu (VIEW lit), a second Exit asks again, NO ends the
  fight and the magistrate's page follows (10,2 S, clock 00:05). The Client (ogres from its own seed, treasure left)
  does the same: `CotabCourtSaveTests` answers YES once, then NO. State at the end (DOSBox-X F12+S state,
  `cotab_dosbox_state.py STATE 0x4BF2 0x4C0E 0x4CE4 0x4CE1 DS:8B88`): DS:8B78 = 32, DS:4FD4 = DS:4FD3 = 4, DS:8B88 =
  0, $4CE4 = 0, $4C0E = 255. Client: `CotabCourtSaveTests` (the same script, modes, position and DS:8B88; Quick
  fight, about 2.5 min). The Client's last frame against DOSBox-X's: the view interior (24..111), the text window
  and the position line 0 pixels apart; the frame and the lit word's style differ only because the test rig does not
  set `Chrome.CurseFrame` / `Chrome.InverseLit` (Program.cs does). DOSBox-X recipe (s129): `cotab_dosbox_game.py`
  copy, the fixture's `strong/` files in `SAVE\` with bytes 0x124, 0x19A, 0x19B := 70 and 0x199 := 60 in each
  member (AC −13; the HP-250 party alone was destroyed by 19 gladiators), EGA, 10000 cycles, `savefile=` /
  `compresssaveparts=false` for F12+S; space ×3 (3 s apart), `p`, `a` Return, `l`, `d`, `b`, 8 s, Return ×5 (7 s
  apart: NOT GUILTY, the pages and walks up to the fight), `q` for each member until the fight ends ("CONTINUE
  BATTLE" with a manticore out of reach: `n` ends it as won), Return, `e`, 12 s (the walk), Return.
- **Saves in the camps of scripts 80 and 81** (overland, mode 3; s130, made and played in DOSBox-X, fixtures
  `tests/fixtures-private/cotab/camp-saves/<name>/`, test `CotabCampSaveTests`). Each was made by loading a
  `cotab_test_save.py` save (`--script 80 --pos 0,0,0 --cell 0x4C9C=3`; `--cell 0x4C9C=4 --cell 0x4C81=1` for the
  forest; `--script 81 --cell 0x4C9C=5`), going to the camp, Save to a slot (the slots are A–J; a letter past J
  does nothing), "QUIT TO DOS" `n`, Exit. The camps: **80-prompt** (the edge prompt's CAMP, $879B, location 3 Dagger
  Falls), **80-inn** (the inn's rooms, $8791 sets $4C0C = 1 and falls into the same PROGRAM 9), **80-forest** (the
  Standing Stones' "PATROL FOREST JOURNEY ON CAMP" menu, $84D5 sets $4C13 = 1, PROGRAM 9 at $84DB), **81-prompt**
  (CAMP at $81E2, PROGRAM 9 at $85DB, location 5) and **81-inn** (L85D1 sets $4C0C = 1, Voonlar's Bridled Storm).
  Findings, DOSBox-X and the Client alike:
  - The camp menu opens on the word the shared highlight holds (the prompt's CAMP: the third, MAGIC lit).
  - PROGRAM 9 ends the run (EXIT), so the lines after it never run (80's $879E `GOTO $8C87` and the encounter at
    $84DE after the forest camp). In the overland (mode 3, no key) the area loop's next pass runs vector 1 ("search"
    = $806B / $814B, the main flow): the prompt, or with $4C0C = 1 the town menu, or with $4C13 = 1 (reset there) the
    patrol menu again; no encounter follows the forest camp. The camp's Exit leaves the highlight cell past the three
    words, so the menu opens on its first word (Return = ENTER CITY, and in the forest menu PATROL FOREST).
  - Loaded, vector 4 goes through $806B / $814B and shows the same screen: the prompt (80-prompt, 81-prompt; the text
    window holds the prompt), the town menu at once (80-inn: INN STORE BAR LEAVE; 81-inn: INN STORE HALL TEMPLE BAR
    LEAVE; $4C0C = 1 is cleared at $8536 / $8287), the patrol menu with an empty text window (80-forest). Mode 3,
    position 0,0 in all five; the saved cells ($4C9C) as made.
  - Client: all five load into the same menus, the camp opens on the same word, Exit returns to the same menu with
    the same first word lit, and the inn camps return to the town menu; no difference found, no code change.
  - **Rest, Magic and the forest patrol's fight against DOSBox-X (s131)**, every frame grabbed on both sides
    (`fight_frames.py grab`, DOSBox-X EGA at 10000 cycles, :143 / :144) and the saves written after each compared byte
    for byte (VM areas, script, position, the six records; the record's stale pointer bytes 0xF2–0xF5, 0x14F–0x152,
    0x189–0x18C and the item's name cache are machine leftovers).
    - **The same dice.** DOSBox-X copy `cotab_dosbox_game.py IMAGE G --seed0 --trace` with SEEDPRB.COM (built with
      `--defsym SEED_LO=0x3039 --defsym SEED_HI=0`; it also writes `R pppp hhhh llll` before every RANDOM), the
      fixtures copied to `G\SAVE`; boot `SEEDPRB` / `START`, Return until the title menu, Return, `l` Return (wheel),
      `l`, the slot letter, `b`. Every fresh boot drew 4 numbers before the patrol's first RANDOM (RandSeed 0x33DC589C
      at $84DE; the source of the 4 not read); the Client draws none before it, so it starts with `--seed 870078620`
      (0x33DC589C) and `--combat-seed 12345`, the save given by path (`--save G0/SAVE/SAVGAMx.DAT`). A reload in the
      same DOSBox-X session draws nothing more: read the next `R 84DE` line and give that seed. Both sides then print
      the same `S hhhh llll` at COMBAT.
    - **The patrol** ($84DE: RANDOM 6 → the tables $9D4B / $9D52 (monsters 0x50, 0x51, 0x52 ×3, 0x35 ×2; 7, 7, 5, 6,
      7, 1, 2 of them), RANDOM 1 added to the count, RANDOM 2 = 2 → TREASURE, COMBAT, back to the patrol menu): from
      0x33DC589C hippogriffs with the treasure branch, the only table row run. Save H (80-forest) as made, all on
      Quick (`--rule VIEW.AIM=q --rule CONTINUE.BATTLE=n`): the party destroyed, "THE MONSTERS REJOICE …", the party
      menu, equal. Its copy I with each member's 0x78 / 0x1A4 := 250, 0x12C := 230, base AC 0x124 := 70 (the stems in
      SAVGAMI.DAT renamed to CHRDATI, or the load reads slot H's files): the party wins after CONTINUE BATTLE (`n`);
      Return, the loot menu (one RING; Take Items, Share), Exit, the patrol menu (CAMP lit), Camp, Save B. **Draws
      equal**: 6311 from COMBAT to the next patrol's RANDOM on both (and 3675 in an earlier run of slot I that still
      read slot H's records, against ettins from the reload's seed 0x36B30B42, the party destroyed). The 189 settled
      frames of the won fight (held 0.25 s or more) are all among DOSBox-X's but 2: 9 pixels each in the dying members'
      skull icons (the eye and nose holes: DOSBox-X shows green / blue pixels there, the Client dark ones; boxes
      (91,81)–(94,94) and (67,61)–(94,70)). s132: most likely the party member's skull of the demo's fight
      (`cotab-start-menu.md` "The demo fight", turn 9): the see-through holes show the cell's ground before the body
      (here grass), the Client drew 0x1F's tile or (before s131's see-through) colour 0; fixed there
      (`CombatView.HitMarkerGround`). **Rerun s133** (slot I rebuilt, one seed, both sides print `S 6CF8 F4BE`, the
      fight run to the loot menu): 191 settled frames of the Client, all among DOSBox-X's, the skulls 0 pixels apart, no
      further fix; the one other unequal frame is the first one, the overland party marker's blink (40 pixels, 8 x 8
      cell, before the fight). A first rerun used a SEEDPRB built for seed 0 (another lane overwrote the file): its
      arena and first mover differed, not a Client difference. The loot menu, the item list, the patrol menu and the camp
      equal but for the Client's key hints (rows 12–13, its own addition, masked) and the fire's frame. The fight took
      29.4 s in DOSBox-X and 47.3 s in the Client (destroyed-party run): `root:57f9`'s calibrated delay runs short at
      10000 cycles (below), not a difference. Save B: VM areas, script and
      records equal, except Travis's thief skills (+7 in DOSBox-X: the thief residue, an original bug the Client fixes,
      `cotab-por-import.md`).
    - **Fixed on the way** (Client): Curse's AI step `tpov_005a:09d1` sets DS:7600 again before its facing
      (`cotab-fight.md` "Turn"), so a hostile walking into the view is drawn and followed (the hippogriff's walk: the
      Client's view stood one column off after it, the whole frame shifted; the ettin run had 11 of 69 settled frames
      not found before the fix and 1, the skull, after); the move line is a frame of its own while the map is not
      shown. The Client side (`MapShown`, the move-line frame) has no test of its own, only the Core hook's. Curse's camp Save (`tpov_00a1:3f5e`) writes row 24 only and leaves
      the text window (the Client cleared "THE PARTY MAKES CAMP..." under the quit question).
    - **Rest** (save J: 80-prompt's copy with $7ED2 := 1, $7ED3 := 100 and every member 5 HP down; prompt `c`, `r`,
      `d` `a` (1 day), `r`): no interruption on either side (vector 2, $9BF4 / $9C53, zeroes $7ED2 / $7ED3 when PROGRAM 9
      runs the camp; saved 0 on both), 288 ticks, "THE WHOLE PARTY IS HEALED", the camp menu. Every Client frame
      equal to one of DOSBox-X's but for row 17's rest time (DOSBox-X draws 19 of the 57 lines at 10000 cycles: machine
      pace, `camp.md` Rest). The holds: DOSBox-X 0.13–0.15 s, the Client 0.42 s: `root:57f9` at speed 4 is calibrated
      on the CPU and runs short at 10000 cycles (`cotab-fight.md`, the hold); not a difference.
    - **Magic** (save J, Shara: End ×4, `m`, `m`; the book opens on FIND TRAPS; Return, End, Return, End, End, Return,
      End, Return: Find Traps, Bless, Cure and Cause Light Wounds; `e` `e` `y`; `s` Scribe (no scroll: nothing), `d`
      Display, `e`, `r` `r` (the rest of the preparations: the four "SHARA HAS MEMORIZED" lines in order), `c`, End,
      End, Return (Cure Light Wounds), Return (on Shara), `e`, Save C): every step's frame equal, Save C equal (VM,
      clock, slots, HP) but the thief residue. Up / Down on the lists move nothing in the program (a Client addition,
      `camp.md`); Home / End drive both. **Fixed** (Client): Display has no title on Curse (`tpov_009d:103a` opens
      `root:1330`), and its " " head entry is lit as one white cell (`tpov_0104:0a65`: a row of spaces lights one
      space at its length, none at length 2; `Chrome.CurseLitSpan`); the Cast list keeps its row through the loop
      (`tpov_009d:04d5` sets its position word to −1 once), so after a cast it opens on the row picked (Cause Light
      Wounds lit in Cure's place; Find Traps, the last row, cast: the list back with its new last row lit, equal).
      The lit span's count is zero-extended (`:0af4` `xor ah,ah`) into Copy. Scribe with a scroll and a magic-user's
      Memorize (no scroll or magic-user in these saves) were compared afterwards, s132 below. Rest and Magic were run from 80-prompt only; script 81 and
      the inn camps run the same PROGRAM 9 (read, not run).
  - **Script 81 and the inn camps run, Scribe and a magic-user's Memorize (s132)**, against a fresh DOSBox-X boot
    (`--seed0 --trace`, SEEDPRB, EGA, 10000 cycles) and the Client with `--seed 870078620`, both sides' screens
    reduced to EGA and compared at every still point and frame by frame (the camp picture box and the Client's key
    hints masked); the saves exported (`goldbox-import save-export`) and compared byte for byte (the stem buffer's
    leftovers after each name and in slots 7–8, offsets 12821 on, are machine leftovers like the record's stale pointers).
    - **81-prompt** (slot D): CAMP, Rest 1 day, Save J, `n`, Exit: every still frame equal, Save J equal but the thief
      residue (Travis +7 in DOSBox-X).
    - **80-inn** (G) and **81-inn** (E): INN, Return (the keeper's words), the camp, Rest (1 day / 2 hours), Save,
      `n`, Exit: equal, saves equal but the thief residue. **Fixed**: the town menu after the camp's Exit kept
      "CAMPING" on the position line in the Client. The camp menu's way out `tpov_009d:242b` restores DS:4FD3 and
      calls `tpov_00ed:2b66` (the position line; PoR 0x197F2 / 0x197F5), so the menu that runs on after PROGRAM 9
      stands under "0,0 N 00:00" (`ClientPlayer.Camp` takes the line at the exit; `CotabCampSaveTests`).
    - **Scribe and Memorize** (save I: 81-prompt's copy, slot letters renamed in the stems, Philippe (magic-user 5)
      given `CHRDATI6.SWG`, the fixture `swg/` Magic User Scroll with +0x35 := 0 and spells 9, 13, 10): Philippe
      (End ×5), `m`, `s`: the scroll list (Burning Hands, Reduce, Charm Person; the last row lit), Return on Charm
      Person (known), Home, Return (Reduce marked), Return (already scribing), `e`, the pending list, Return, `y`;
      `m`: the grimoire with the free slots 4 2 1, Return (Stinking Cloud), Home ×2, Return ×5 (Sleep ×4, the fifth
      takes nothing), `n`, End ×3, Return on Fireball (nothing), `e`, `y`; `r` `r`: the preparation (5 h 45) ends with
      "HAS SCRIBED REDUCE", four "HAS MEMORIZED SLEEP", "HAS MEMORIZED STINKING CLOUD". Every Client frame found among
      DOSBox-X's but the rest-time counter lines DOSBox-X skips at 10000 cycles (machine pace, as s131's Rest); Save B
      equal (Philippe's book +13, the memorised slots, the scroll's byte 13 used up) but the thief residue. **Fixed**:
      Scribe's refusals (`tpov_009d:0bab` → `tpov_00ed:172c`: row 24 cleared, the text at column 0 in colour 10,
      `root:57f9`, row 24 cleared; no key) waited for a key with the camp screen under them in the Client; now the
      line flashes over the bare scroll list for the game-speed hold and the list comes back (`CampScreenTests`). The
      blank row 24 DOSBox-X shows between the clear and the list's redraw is not drawn (machine pace).
  - **Memorize's no-slots line, Scribe's refusals and both in the 80-forest camp (s134)**, against a fresh DOSBox-X boot
    (`--seed0 --trace`, SEEDPRB, EGA, 10000 cycles) and the Client (`--save G0/SAVE/SAVGAMI.DAT --seed 0`), every
    Client frame and every DOSBox-X still looked up on the other side (the camp picture box and the Client's key hints
    masked). Save I: 80-forest's copy (stems renamed to CHRDATI), Ledera (fighter / magic-user 4, magic-user slots 3 2
    0) given `CHRDATI4.SWG`, the fixture `swg/` Magic User Scroll with +0x35 := 0 and spells 47, 83, 13 (Fireball,
    Dimension Door, Reduce). Keys from the patrol menu: `c`; `m` `m` (Mathew, paladin 5: "CANNOT MEMORIZE ANY SPELLS"),
    `s` ("HAS NO COPYABLE SCROLLS"), `e`; End ×3 (Ledera), `m` `s`: the scroll list (3rd level Fireball, 4th level
    Dimension Door, 1st level Reduce, the last row lit), Home, Return ("YOU CAN NOT SCRIBE THAT SPELL."), Home, Return
    (the same), End ×2, Return (Reduce marked), `e`, `y` (nothing: the pending list's menu is EXIT only), Return, `y`;
    `m`: the grimoire with slots 3 2, Return ×3 (Stinking Cloud ×2, the third takes nothing), Home ×2, Return ×4
    (Sleep ×3, the fourth nothing), `e`, Return, `y`; `r` (rest time 6:00) `r`; `e`, `s` `b` `n`, `e`. Results: all
    922 Client frames' stills among DOSBox-X's and all 1090 DOSBox-X stills among the Client's but two differences,
    both **fixed**: (1) after Memorize's no-slots line the Magic menu came back with MEMORIZE lit in the Client, CAST in
    DOSBox-X: `tpov_009d:0972` stores DS:72AE := 1 once the check passed (Scribe has none; SCRIBE stays lit after its
    no-scrolls line) (`CampScreens.Memorise`, `CampScreenTests.Memorize_with_no_slots_shows_its_line_and_memorises_nothing`);
    (2) between the camp's Exit and the patrol menu the Client drew one frame of the overland command screen (the 3D
    command line and its help lines); the program's keyless command read draws neither, row 24 stays blank while the
    map is drawn (`ExploreScreen.PassDue`; `CotabCampSaveTests` forest case). Machine pace, not drawn: the holds of
    `root:57f9` (0.13–0.15 s in DOSBox-X at 10000 cycles, 0.41–0.43 s in the Client at speed 4), the blank row 24 for a
    frame after each Scribe refusal, "CAN MEMORIZE:" typed 3–4 letters a 60 Hz frame in DOSBox-X (one in the Client),
    the rest-time lines DOSBox-X skips. Save B exported (`goldbox-import save-export`) and compared byte for byte:
    equal (Ledera's memorised slots and Reduce scribed) but the stale pointer bytes, the stem buffer from 12831 on and
    Travis's thief residue (+7 in DOSBox-X).
- **The list has no bound** (reader read s117, in the redraw `tpov_010d:00ba`): `DS:7224 := byte [DS:0A8A + word]`, a
  16-bit add on the area word $4BFD (or $4BFE on an event square ≥ 0x80), no mask and no compare. Every write in the
  shipped scripts (all of ECL1–6 disassembled: 44 SAVEs to $4BFD / $4BFE) stores 8, 9, 10, 11 or 13, or script 1's
  $7F79 (8 or 11): always the list's second copy, in bounds. A word of 16 or more would read the START data after the
  list (s122, the bytes read from START.EXE at file 45050): 16–31 the identity table DS:0A9A (colour = word − 16),
  32–47 the spirit's recolour table DS:0AAA (12 but 4–7 at 36–39, 10 at 42, 14 at 46), 48–63 another identity table,
  64–79 a fourth (identity but 0 at 77), then the piece table DS:0ADA. The Core does not carry those bytes and
  keeps 4 bits (`BackdropRule.For`): documented, not reachable with the shipped scripts.
- Code: `CotabBackdrop` (Core; `Pictures`, `Bands`, `Fills`, `Redraw`; `CotabBackdropTests`,
  `CotabBackdropProgramTests`) and `PorGame.DrawCotabBackdrop` (EGA branch, DOS art only, when the content has SKY
  252; the Amiga-art backdrop is unchanged). The SKY sizes are checked on real data
  (`The_sky_pictures_have_the_sizes_the_backdrop_draw_places`).

## 5. Not located, and what each turned out to be

- **Temple heal list**: PoR's locator (a stride-41 array of exactly ten names) finds none; Curse's temple
  (`tpov_0042:0b11`, partner of 0x4F4E) is CHANGED-logic. Located since (`cotab-shops.md` §3): ten string[40]s at
  DS:00BD + 41·k, carried as text keys `Msg.TempleName0..9` (`ClientResources` reads them on a module).
- **Effect handler name lists** (PoR handlers 18, 26, 47, 48): **Curse has none** (s116, read). Its handlers test record
  bytes where PoR compares monster names: 0x12 `tpov_0064:044a` and 0x1A `:06fb` the other creature's (combat record
  +0x0A, copied to DS:6FBD) +0x14B bit 1 / bit 2 → attack + 1; 0x2F `:1153` the current creature (DS:6520) of type
  +0x11A 2 or 10 with size (+0xDE AND 0x7F) 2 → attack − 4; 0x30 `:11a2` type 1 with size 2 → attack − 4 (no
  code-segment names). No routine of GAME.OVR has PoR's `mov cl,4 / shl di,cl / add di,imm` name-slot read, so
  nothing is imported; Core's Curse handlers (`EffectHandlers.CotabTable.cs` 0x12 / 0x1A, `EffectHandlers.Cotab.cs`
  47 / 48) already follow the program, and the kit's `EffectNameTables` stays empty on Curse. These lists were
  never shown on screen (in PoR either): they are to-hit tests only.
- **NPC portrait tables** (ADDNPC): PoR's pattern finds none, and Curse has none: its ADDNPC loader makes no
  portrait rolls (`CotabNpcLoader`). Nothing to import.
- **Overland**: section 6.

No `rules/program.json` is written: the engine's raw data-segment readers use PoR's fixed offsets.

**Still read from the program only (`--cotab DIR`), not carried by a module** (s117): Create / Modify / Train and the
transfers' tables (race limits DS:3F88, class minimums 4174, alignments 41DA, hit dice 081A / 0822, coin values 0CA4,
ages, gold dice, icon colours 3EC2, Constitution hit points 4281) and the end game's GAME.OVR texts
(`CotabProgram.HasCreationTables` is false for a module's tables). The record recalculations no longer need the
program: §7.

## 6. Area names and the overland

**Area names.** Neither the program nor the scripts hold a name per area, as in PoR. The importer writes our own short
names (`CotabAreaNames`, at most 19 characters), after the area list of GameBanshee's Curse walkthrough (PoR's come
from Lee's FAQ) and, since s119 (user), the section titles of the game's own Clue Book (1989), each matched to a
script by the script's text and by the scripts it comes from and leaves to. After the walkthrough: 1 and 2 Tilverton
(2 loads map 1), 3 Tilverton Sewers, 4 Fire Knives Hideout, 16 Yulash, 17 Pit of Moander, 32 Zhentil Keep, 34
Beholder Cave, 49 Hap, 51 Wizard's Tower (Dracandros), 67 Grand Ruined Temple, 80 and 81 Wilderness. After the Clue
Book: 18 Pit of Moander (keeps map 17 and returns to 17), 33 Shrine of Bane (K; leads to 34), 35 Zhentil Keep (the
keep's court: keeps map 32 and returns to 32), 37 Oxam's Tower (R; the manor and the tower its text names), 50
Dracolich Cave (F; the caverns between Hap and the tower), 53 Caverns (T), 64 Burial Glen (M; the overland's Myth
Drannor leads here: script 80's init sets location 13 when coming from 64, and name entries 13 and 14 are both Myth
Drannor), 66 Myth Drannor Ruins (N; between the glen and the temple, 67), 69 Ruins (its own text; the Clue Book's
ruins near several northern towns). No name in any source: 21 (Moander's cult), 48, 82 (the unattended run).

**Overland: no tile map.** Curse's overland is menu travel run by scripts 80 and 81 (disk 1) over BIGPIC 121; nothing
in the program holds positions or terrain, so no `rules/overland.json` is written. As read from the listings
(`ecl.py --vm cotab dis`):

- The location is the cell **$4C9C** (copied to $4C9B on entry, script 80 $8098). Script 80's init sets it from the
  script the party came from (`$4BF2` = 48 → 9, 64 → 13, 4 → 0). ONGOTO counts from 0 (`ecl-format.md`, opcode 25).
- **Names**: a 14-way `ONGOTO [$4C9C]` at script 80 $9012 stores the location's name in the string cell $7B01 (14
  entries, 11 places: 7–8, 11–12 and 13–14 share one); the arrival line prints it.
- **Routes**: `ONGOTO [$4C9B]` at 80 $8CBA picks a `VMENU` of the places reachable from each location (one to four);
  script 81 holds the northern locations' menus (Teshwave, Yulash, Zhentil Keep, Hillsfar, Phlan) at 81 $8A43–$8B15 and
  returns to 80 with `NEWECL #80`.
- **Entering**: `ONGOTO [$4C9B]` at 80 $853C (14 entries) leads to a town menu (inn, store, bar; hall and temple in
  some), a refusal, or a region: each region branch sets $4BE6 = 1 and the disk in $7F12, then `NEWECL` (80: 3, 37,
  49, 53, 64; 81: 16, 17, 21, 32, 69).
- **Encounters on the road**: `GETTABLE` over script tables at $9D4B / $9D52 (monster and count by a d6 roll), and
  $9C02 (the route table, below), $9CE2 and $9D02 (read s151 with `ecl.py --vm cotab dis`): **$9CE2** is 32 bytes of
  tavern-tale numbers, read at four places (`GETTABLE [$9CE2], i, [$7F79]` then `GOSUB $8BBB`, which prints "YOU
  OVERHEAR TAVERN TALE " + the number): index $4C91 (0–3, $88FD), 4 + $4C92 ($8A99), 8 + $4C93 ($89CE) and 24 + $4C97
  ($8B08); the other entries are not read by script 80. **$9D02** is the shop price class by location (14 bytes:
  0x10 ×2, 0x20, 0x10 ×2, 0x20, 0x40, 0x10 ×3, 0x08, 0x10 ×3; `GETTABLE [$9D02], [$4C9B], [$7F6D]` at $87B8, the cell
  `cotab-shops.md` reads as the price class 8 / 16 / 32 / 64). The road encounters' tables $9D4B (monster ids
  0x50 0x51 0x52 0x52 0x52 0x35 0x35) and $9D52 (counts 7 7 5 6 7 1 2) are indexed by the d6 roll in $7F79.

With index 0 first, names and entries agree where they can be checked: 0 Tilverton (entry: refused), 9 Hap (entry:
script 49, and coming back from 48 sets 9), 13 Myth Drannor (entry: script 64, and coming back from 64 sets 13); the entries that disagree (4, 10, 12) are settled by the runs below (s117, s122).
Index 4 (the Standing Stones' name) has the sewers branch (script 3) in the entry table, as do 10 and 12.

Run headless (s117, `goldbox-tools ecl-run GAME 80 --vm ecl-cotab-1.3 --cell 0x4C9C=N`, the init vector; no trace
needed, the runs are unambiguous):

- **4**: the entry table is never reached. Script 80 tests `$4C9B = 4` at $80B2, before the enter-or-continue
  prompt and before the `$4C0C` shortcut to the table ($8536), and goes to the Standing
  Stones' scene $81C4 (the grey robed man and his three-way menu), then the road
  menu. The table's sewers entry for 4 is filler.
- **3** (Dagger Falls): the prompt, ENTER CITY → the town branch $8615 (PICTURE 80, the town menu).
- **10** and **12**: the prompt with the names of the 14-way table at $9012 (HILLSFAR, MYTH DRANNOR), ENTER CITY →
  the sewers-entrance line and `NEWECL 3` (disk 2). Those two values are stored only by script 81's
  init, on the way back from scripts 16 / 17 (10: with the invasion line) and 32 / 34
  (12: with the civil-war line); script 80's own writes are 0, 9 and 13 and the route menus' picks ($4C02 tables).
  **Play never reaches script 80's prompt at 10 or 12** (settled s122 from the listings). The route table is the
  same 14 × 4 bytes in both scripts (80 $9C02, 81 $9C61; 255 = no route) and the route index is location × 4 +
  pick. Script 80 hands over to 81 on indices 7, 13 and 18 (to 5, 7 and 11), the only northern destinations in the
  rows of its own locations (0–4, 8, 9, 13); 10 and 12 are destinations only in rows 5, 7, 10, 11 and 12, all
  script 81's. Script 81 goes back with `NEWECL 80` on indices 20, 28 and 45 only (to 1, 3 and 4) and after the
  flight to Dagger Falls ($92EC stores 3). Every other `NEWECL 80` comes from scripts 3, 4, 37, 48, 53 and 64, none
  of which stores $4C9C and none of which is entered from script 81's side (16, 17, 18, 21, 32–35 and 69 return to
  81 only). So $4C9C is 10 or 12 only inside script 81, and the sewers entry at 10 and 12 in script 80's table is
  filler like 4's.

## 7. The fight kit

`CotabFight.Kit` builds Core's `FightKit` from the decoded files (spells, AI steps, turn undead, combat map), as a
module carries them or as the importer decodes them from the folder's program (`PorFight.Kit` takes this path for a
Curse game, through `IGameContent.RulesTables`). A Curse module has no `rules/program.json`, so the files are encoded
into an empty data segment and read at their own offsets; cells no file owns read 0. The two cells the program reads
past its tables are owned (s101, `cotab-fight.md` "The arena"): terrain 64 and 65 are Curse's fords (DS:27A4–27AB, real
entries), carried in `combatMap.json`'s terrain (0..65 under `cotab-1.3`), and attempt 6 of the AI step pattern's row
6 (DS:02B8 + 36 = DS:02DC) is the ring-direction table's first byte, which `combatMap.json` owns. Row 0 of the step pattern and of the turn-undead table are not indexed. The spell table holds Curse's 100 ids
(`SpellTable.Size`). Left out of the kit (settled s151: each has a Curse reader of its own, below), because Core's readers have PoR's shapes and Curse's routines differ:

- the experience table as PoR's `Experience` (Curse's rows come from `rules/experience.json`; Core: PoR's flat class × 14 + level longints; Curse's rows are 0x63
  bytes, §4); Curse's Restoration gets its rows rebuilt from `rules/experience.json` (`CotabExperienceRows`, §4);
- the level-stats tables (Core: PoR's 0x2AA87, THAC0 × 11, saves × 0x2D; Curse's `tpov_00fe:000f` is CHANGED-logic);
  the record recalculations read them another way, below;
- the effect handlers' name lists (Curse has none: its handlers test record bytes, §5);
- the wilderness map (Curse has none: its arena builder reads a class per area kind, DS:0354, carried as
  `combatMap.json`'s `wildernessClasses`, with the dungeon arena's `featureSteps` DS:034C; `cotab-fight.md`).

**In the host (s101):** the kit builds Curse's fight (`FightProgram.Cotab`: start, arena, loop, menu, AI;
`cotab-fight.md`), and the game host takes it (`PorGame.Kit`), so COMBAT fights; the brawl was fought in the Client.

**The recalculations from a module (s117).** `GoldBox.Characters.CotabProgram.FromContent` builds the tables
`CotabVmHooks` read (THAC0, saves, the thief tables, the spell table, the slot gains, the class usability bits DS:3EA2
and the base items) from a module: `CotabFight.DataSegment` (every `cotab-1.3` rules file encoded at its own offsets
into an empty segment; two files may give the same byte only with the same value), `records/itemTypes.json`'s eight
`classBits` (`IGameContent.ItemClassBits`) and the item types. Null unless the module has `rules/spells.json`, a
`rules/levelStats.json` with `slotGains` and the class bits, all at the offsets the recalculations read (a module
imported before s117: re-import, or pass `--cotab DIR`). The Client attaches the hooks from it when no `--cotab` is
given (run on Xvfb: the module with save A loads with no diagnostic).
