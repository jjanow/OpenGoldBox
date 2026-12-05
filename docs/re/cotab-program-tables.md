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

Result: **405 keys** paired with PoR's in `text/en.json` (plus 24 of Curse's own since s94, `CotabTextCatalog.OwnKeys`: the start menu's twelve entries and hotkey line from DS:0553 / DS:052A and eleven GAME.OVR strings of its entries, `cotab-start-menu.md`): 385 by the paired routine, 8 of them the START.EXE strings below, 8 by content, 4 hand-checked. Left out (102):

| Why | Keys |
|---|---|
| PoR only (46) | `End.*` and `End.File` (PoR's end sequence), `Intro.*` (PoR's credits), `Hall.Password`, `Hall.Understood`, `Fight.Password` |
| Other wording, not checked `[?]` (11) | `Msg.MonstersOn/Off`, `Msg.PortraitsOn/Off` (Curse's Display options at those places are other switches: Curse has 26 string references there against PoR's 22), `Msg.RestMenu` (other hotkeys), `CombatMsg.Blocked`, `CombatMsg.HandlerCharmGazes`, `CombatMsg.HandlerHeldFast`, `CombatMsg.HandlerStartsTraining`, `CombatMsg.SpellItemUncursed`, `EffectMsg.Reading` |
| Several copies, reader not paired `[?]` (4) | `Msg.IsItADeal`, `CombatMsg.HandlerStronger`, `CombatMsg.StatusDrainKilled`, `EffectMsg.CharmGaze` |
| Not found `[?]` (41) | the Display list's title and labels (`Msg.DisplayTitle`, `EffectLabel.0/1/2/4/6/7`), the spell book words (`Msg.InSpellBook`, `ToBeMemorised`, `ToBeScribed`, `CombatOnly`; `Hall.ToChooseFrom` found s114: 0x2A4B1), both `ViewPrompt`s, the coin prompts (`Msg.TradeSelectCoin`, `Msg.SelectCoin`), duel / loot / shop / end titles (`Msg.LostDuel`, `LootTitle`, `TakesShare`, `EndTitle`, `ShopTitle`), `Msg.CampPrompt`, `Msg.RiverBlocks`, the party menu's `KeepCharacter`, `AddExit`, `PortraitMenu`, and 15 effect handler messages (`CombatMsg.Rots`, `StatusRotsAway`, `Drained*`, `StatusDeadForever`, `StatusEscapes`, `HandlerDiseased`, `HandlerRakes`, `HandlerSucksBlood`, `HandlerNeedsGiantStrength`, `HandlerHardier`, `EffectMsg.FearParalysis`, `FearWeakened`, `AuraParalysis`) |

Curse-only strings (its own Display switches, training-hall switches, new menus) have no keys yet; they come with the
Curse screens that print them.

## 2. Spell names and the spell table

- **Spell table DS:37DC**: entry id at DS:37DC + 16·id, ids 1–100, 16 bytes in PoR's field order. Reader: the casting
  class test `mov cl,4 / shl di,cl / mov al,[di+37DC] / cmp al,0 / jne` at OVR 0x39F5E in `tpov_00ed:286f` (the
  partner of PoR START 0x3262, which reads DS:31FA) and at OVR 0x2DFF2; 66 `mov cl,4 / shl di,cl` reads in GAME.OVR
  index fields 0–15 the same way. Entries 101 on are other data.
- Against PoR's ids 1–56: field 0 (casting class) is 0, 1 (ids 77–80), 2 (PoR's 1) or 3 (ids 36, 57, 59–65, 90,
  95–99), so Curse numbers the casting classes anew `[?]` (which value is which class is not read); field 13 (AI priority) differs in 17 spells; the other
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
| Item name words | DS:1042 | DS:10A7 | string[20] array, PoR's locator (stride 21, 250+ readable words) | `gbitem.py` already reads it. **Not in the module** `[?]`: PoR's engine reads the words from `rules/program.json`'s data segment, which Curse does not get, so a Curse module names no item yet |
| Camp menu line | DS:042A | DS:0508 | OVR 0x1B417 in `tpov_009d:242b` (0x196A0); found by the camp loop's opening, not PoR's DS:49F3 anchor | the line differs (Curse's own commands) |
| Page prompt | root:5178's string | START 0x77F8 | PoR's locator, routine at root:5178 | same text |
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

`tpov_005d:1449`'s DS:0300 also has writers (`mov [di+0300],bl` at OVR 0x180AB …, another unit) `[?]`: another array
whose index reaches the same base, not read.

Written as `rules/turnUndead.json`, `rules/aiSteps.json`, `rules/randomItems.json`, `rules/combatMap.json` (PoR's
shapes, profile `cotab-1.3`, which names the combat map's offsets: `CombatMapOffsets.Cotab13`); each rebuilds its bytes
(`CotabProgramTests`, `CotabFightKitTests`, and the importer notes a file that does not).

## 4. Experience and level stats

**Experience DS:4293**: readers `mov dx,63h / mul dx / mov di,ax / add di,cx / cmp word [di+4295h],0` at OVR 0x24FB2
(`tpov_00a7`) and 0x31DD9 (`tpov_00c2`); PoR's are the same code with 0x38 (GAME.OVR 0x1C55C, 0x29D12). So a class row
is **99 bytes**: longints for levels 0–12 (levels 0, 1 are other data, as PoR's), then 47 bytes of 0/1 flags `[?]`
(non-zero only for cleric, paladin, ranger, magic-user; not read). The reader takes level + 1, so at level 12 it reads
the first flag bytes as a longint `[?]` (as PoR's reads past its rows). Druid and monk rows are −1 throughout; −1
marks a level the class does not reach. Where PoR's class reaches a level, Curse's value is PoR's. Written:
`rules/experience.json`, levels 2–12. The fight kit of a module rebuilds Restoration's rows from it
(`CotabFight.ExperienceRows`, `FightKit.CotabExperienceRows`); the flag bytes are not carried `[?]` (they read 0, and
only Restoration on a class at level 12 or 13 reads them, as the next level's longint).

**Level stats.** PoR's routine 0x2AA87 is Curse's `tpov_00fe:000f` (OVR 0x3AC6F), CHANGED-logic, with helpers
`:07fb` and `:0aea`. The locator finds it by its opening (once in GAME.OVR) and reads each table's immediate at its
place, checking the opcode (PoR's method):

| Table | Curse | Index | PoR | Check |
|---|---|---|---|---|
| THAC0 | DS:3E3A (routine +0x3F2) | class × 13 + level, levels 0–12 | DS:3C7C, × 11 | ends at DS:3EA2, the class-bit table; cleric 0–10 equal PoR's. Fighter level 0 is 39 (PoR 40), fighter, paladin and ranger level 2 is 40 (PoR 41), magic-user levels 0–5 are 39 (PoR 40): differences, not errors |
| Saving throws | DS:45BE (+0x8B9) | class × 0x3C + level × 5 + save, levels 1–12 | DS:426E, × 0x2D, 1–9 | cleric 1–9 equal PoR's; a class's level 0 cells are the class before's level 12 |
| Thief by level | DS:3EC0 (+0xC47) | level × 8 + skill, levels 1–12 | DS:3CF3, 1–9 | 1–9 equal PoR's |
| Thief by race | DS:3F20 (+0xC26) | race × 8 + skill, races 1–7 | DS:3D3B | follows level 11 (PoR: level 8); races 2–7 equal |
| Thief by Dexterity | DS:3F33 (+0xCD9) | Dexterity × 5 + skill | DS:3D4E | Dexterity 9–18 equal |
| Spell slots | DS:42BC, 43E5, 4448, 44AB (+0xBF, +0x18A, +0x245, +0x31B) | level × 5 + spell level 1–5 | DS:40BC, 41D4 (× 3) | **not decoded** `[?]`: the routine adds a table's row to the record's slot counts for every level up to the class level (increments, PoR's rows are totals); which class owns which table is not read |
| Race / class list | DS:3FFA (`tpov_00fe` OVR 0x3B9D0) | race × 14 | — | a count and class-combination ids per race (Create's class choices, `CotabCharacterCreation.ClassChoices`); not a name table: the names are §4a |

Written: `rules/levelStats.json` with THAC0, saves and the three thief tables and **no** `clericSlots` / `mageSlots`
(optional fields; PoR's file always has them). The `cotab-1.3` rules profile carries the dimensions (experience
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
in the program; the Client shows its own words for it `[?]`. The coin names DS:0F95 (the money lines) are not wired.
The spell lists' level headings DS:0877 + 41·level (levels 1..9, string[40]s; `tpov_00c2:0a74`, PoR's DS:0A79) are
carried the same way as `Msg.SpellLevel1..9` (s112; `ClientResources.LevelName` on Curse).

## 4b. The 3D backdrop (s115)

The view's picture at script 1, (1, 1) north differed from DOSBox-X (s114): Curse's backdrop is not PoR's.

- **Sky colour** (redraw `tpov_010d:00ba`, when $4BE6-area word 0x1CC ≠ 0): DS:7224 = DS:0A8A[$4BFD], or
  DS:0A8A[$4BFE] when the party's square has an event byte ≥ 0x80 (area words 0x1FA / 0x1FC). The Client read PoR's
  $49FD / $49FE on Curse, which are not Curse's cells: fixed (`EclMemory.SkyCell`, `BackdropRule.For`). DS:0A8A (START file 45034) holds 0, 15, 4, 11, 13, 2, 9, 14
  twice, 80 bytes before the piece table (DS:0ADA, file 45114); the importer took PoR's distance (102) and carried
  the wrong 16 bytes (3, 5, 2, 8, …): fixed (`CotabProgramImport.SkyColours`). **A Curse module needs a re-import**
  (`rules/view.json`).
- **Video byte DS:5000 = 0** (CGA): with DS:8B81 set the redraw computes horizon 1, horizon 2 and ground from DS:7603 /
  DS:7602 (`tpov_010d:0014` / `:0048` / `:007c`, not read `[?]`) and stores the four through `tpov_0116:0165`; the
  draw `tpov_0116:0184` fills 43 / 1 / 2 / 42 rows (PoR's bands, at screen y 16, 59, 60, 62, x 11 bytes in).
- **DS:5000 ≠ 0** (EGA, Tandy; the DOSBox-X rig is EGA): the redraw sets the ground DS:7227 = 8 and leaves DS:7225 /
  DS:7226. The draw fills the sky 44 rows from y 16, DS:7226 2 rows from y 60 and the ground 42 rows from y 62 (no
  horizon 1), then, on a square with event byte < 0x80 and sky colour 0x0B, the sun (DS:723E) by the hour $4BC9
  (area word 0x192) and the facing DS:722B (`root:2c23(pic, 1, 0, a, b)`):

  | Facing | Hours | (a, b) |
  |---|---|---|
  | 2 (east) | 1–5 | (7 − h, 9) |
  | 4 (south) | 3–5 | (7 − h, h − 1) |
  | 4 (south) | 13–15 | (h − 11, h − 6) |
  | 6 (west) | 13–18 | (h − 11, 2) |

  and, facing north (0) under the same test, the picture DS:723A at (2, 2); last, always, DS:7242 at (7, 2).
  (a, b) read as (text row, text column): the view box starts at (2, 2), and DS:7242 at row 7 covers the view's
  lower 48 lines, the size of SKY block 252 (88×48) `[?]`. The three pointers are zeroed by `tpov_0060:0054` and
  filled by the SKY load (survey-cotab.md: 250 88×16, 251 the 24×24 sun, 252 88×48); which block goes to DS:723A /
  DS:7242 is by size only `[?]`, and whether the pictures are drawn opaque or masked `[?]`.
- DOSBox-X (EGA, save `cotab_test_save.py … C --script 1 --pos 1,1,0`, hour 0): light-cyan sky, the 88×16 cloud and
  mountain strip at the view's top (DS:723A facing north = SKY 250), the cobblestone ground over the lower 48 lines
  (DS:7242 = SKY 252), the wall pieces over both: the reading above holds; the sun not seen (hour 0).
- Code: `CotabBackdrop` (Core; `Pictures`, `Bands`; `CotabBackdropTests`) and `PorGame.DrawCotabBackdrop` (DOS art
  only, when the content has SKY 252; the Amiga-art backdrop is unchanged). The SKY sizes are checked on real data
  (`The_sky_pictures_have_the_sizes_the_backdrop_draw_places`). Not compared pixel by pixel with the Client `[?]`;
  the sun's placement (row, column order) not seen in DOSBox-X `[?]`.

## 5. Not located yet `[?]`

- **Temple heal list**: PoR's locator (a stride-41 array of exactly ten names) finds none; Curse's temple
  (`tpov_0042:0b11`, partner of 0x4F4E) is CHANGED-logic.
- **Effect handler name lists** (PoR handlers 18, 26, 47, 48): PoR's pattern finds none.
- **NPC portrait tables** (ADDNPC): PoR's pattern finds none.
- **Overland**: section 6.

No `rules/program.json` is written: the engine's raw data-segment readers use PoR's fixed offsets.

## 6. Area names and the overland

**Area names.** Neither the program nor the scripts hold a name per area, as in PoR. The importer writes our own short
names (`CotabAreaNames`, at most 19 characters), after the area list of GameBanshee's Curse walkthrough (PoR's come
from Lee's FAQ), and only where the script's own text names or plainly shows the place: 1 and 2 Tilverton (2 loads
map 1), 3 Tilverton Sewers, 4 Fire Knives Hideout, 16 Yulash, 17 Pit of Moander, 32 Zhentil Keep, 34 Beholder Cave,
49 Hap, 51 Wizard's Tower (Dracandros), 64 Myth Drannor (script 80's init sets location 13 when coming from 64,
and name entries 13 and 14 are both Myth Drannor), 67 Grand Ruined Temple, 80 and 81 Wilderness. No name `[?]`:
18 and 21 (Moander's cult, 18 keeps its caller's map), 33 and 35 (Bane's temple in Zhentil Keep?), 37 (a manor that
points to Oxam's tower), 48, 50 (caves between Hap and the tower), 53 (drow caverns), 66 (approach to the ruined
temple), 69 (ruins: Hillsfar, Phlan or Teshwave ruins), 82 (the unattended run). The walkthrough's Burial Glen,
Oxam's Tower and the three optional ruins are not yet matched to scripts.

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
  $9C02, $9CE2, $9D02 for other per-location data `[?]` (not decoded).

With index 0 first, names and entries agree where they can be checked: 0 Tilverton (entry: refused), 9 Hap (entry:
script 49, and coming back from 48 sets 9), 13 Myth Drannor (entry: script 64, and coming back from 64 sets 13). `[?]`
Index 4 (the Standing Stones' name) takes the sewers branch (script 3), as do 10 and 12; not confirmed by a run. A
DOSBox-X trace should confirm the tables before the remaster draws travel from them.

## 7. The fight kit

`CotabFight.Kit` builds Core's `FightKit` from the decoded files (spells, AI steps, turn undead, combat map), as a
module carries them or as the importer decodes them from the folder's program (`PorFight.Kit` takes this path for a
Curse game, through `IGameContent.RulesTables`). A Curse module has no `rules/program.json`, so the files are encoded
into an empty data segment and read at their own offsets; cells no file owns read 0. The two cells the program reads
past its tables are owned (s101, `cotab-fight.md` "The arena"): terrain 64 and 65 are Curse's fords (DS:27A4–27AB, real
entries), carried in `combatMap.json`'s terrain (0..65 under `cotab-1.3`), and attempt 6 of the AI step pattern's row
6 (DS:02B8 + 36 = DS:02DC) is the ring-direction table's first byte, which `combatMap.json` owns. Row 0 of the step pattern and of the turn-undead table are not indexed. The spell table holds Curse's 100 ids
(`SpellTable.Size`). Left out, each `[?]`, because Core's readers have PoR's shapes and Curse's routines differ:

- the experience table as PoR's `Experience` (Core: PoR's flat class × 14 + level longints; Curse's rows are 0x63
  bytes, §4); Curse's Restoration gets its rows rebuilt from `rules/experience.json` (`CotabExperienceRows`, §4);
- the level-stats tables (Core: PoR's 0x2AA87, THAC0 × 11, saves × 0x2D; Curse's `tpov_00fe:000f` is CHANGED-logic);
- the effect handlers' name lists (not located, §5);
- the wilderness map (Curse has none: its arena builder reads a class per area kind, DS:0354, carried as
  `combatMap.json`'s `wildernessClasses`, with the dungeon arena's `featureSteps` DS:034C; `cotab-fight.md`).

**In the host (s101):** the kit builds Curse's fight (`FightProgram.Cotab`: start, arena, loop, menu, AI;
`cotab-fight.md`), and the game host takes it (`PorGame.Kit`), so COMBAT fights; the brawl was fought in the Client.
