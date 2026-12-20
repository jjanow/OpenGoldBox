# Pools of Darkness (DOS v1.10): program tables and texts

Read from `GAME.EXE` (EXEPACK, Turbo Pascal 6, expanded to a 72,784-byte image; DS = image paragraph 0x9E7, so
DS:xxxx = image 0x9E70 + xxxx; initialised data runs to DS:7DE0, everything above is run-time memory) and `GAME.OVR`
(264,086 bytes, 35 overlay units `tpov_NNNN`, map in `~/snap/ghidra/common/pod110/pod110.export/map.json`). Every
offset below is found in code through its reader (`PodProgram`, `src/GoldBox.Data/Pod/PodProgram.cs`); the importer
is `PodProgramImport.Import(gameDir, moduleDir)` (`src/GoldBox.Data/Module/Pod/`), rules profile `pod-1.10`
(`PorRulesProfiles.Pod110`). Tests: `PodProgramTests` (`GOLDBOX_POD_DIR`).

PoD has no `START.EXE`: the start menu, the name tables and the rules tables all sit in `GAME.EXE`'s data segment, so
the decoded rules files carry `source.container = "GAME.EXE"`.

Record fields the readers use (510-byte record, survey-pod.md section 5): race +0xAD (PoD's codes 0 elf, 1 half-elf,
2 dwarf, 3 gnome, 4 halfling, 5 human, 6 monster: the shipped `CHRDATA1.SAV` is a half-elf fighter / thief with 1,
the others humans with 5), class +0xAE, abilities as (current, maximum) byte pairs from +0x10 (Str, Int, Wis, Dex,
Con, Cha; the readers use the second byte: Int +0x13, Wis +0x15, Dex +0x17, Con +0x19), levels +0x151..0x157
(classes 0..6), the levels before a human's class change +0x158..0x15E, THAC0 +0xAC, saves +0x132..0x136, thief skills
+0x13B..0x142, spell slots +0x17D..0x197 (cleric 1..7 +0x17D, druid 1..3 +0x186, magic-user 1..9 +0x18F).

## 1. Text catalogue (`PodTextCatalog`, `tools/scripts/pod_text_catalog.py`)

The script pairs Silver Blades' catalogue keys (`SotsbTextCatalog`: Curse's and PoR's names plus SotSB's own) with
PoD's program: the SotSB string (length byte included) is searched in PoD's `GAME.OVR`, where only copies referenced
by `mov di,imm / push cs / push di` in the copy's unit count (several: the one with SotSB's neighbouring string, else
the first), then in `GAME.EXE`'s data segment, where copies referenced by `mov di,imm / push ds / push di` (overlay or
root code) count.

- **329 of SotSB's 560 keys pair** (514 overlay keys and the 46 single image keys; SotSB's name tables are keyed
  separately below): 262 in the overlay, 67 in the data segment. 216 have no copy with the same bytes (PoD rewords or
  drops them: the temple's lines, the treasure and victory lines, "Each character receives" …), 16 have copies no code
  references (unused copies: nothing shows them). Run with `--text` to list them.
- **PoD's own tables** (74 keys), found through their readers (`mov dx,size / mul dx / mov di,ax / add di,imm`) and
  keyed by PoD's codes:

| Keys | DS | Size | Entries |
|---|---|---|---|
| `PartyMsg.Race0..6` | 103D | string[8] (9) | elf, half-elf, dwarf, gnome, halfling, human, monster |
| `PartyMsg.Class0..17` | 0E57 | string[26] (27) | Curse's 18 (cleric … magic-user/thief, "Illegal type") |
| `PartyMsg.Alignment0..8` | 107C | string[16] (17) | |
| `PartyMsg.Gender0..1` | 1115 | string[6] (7) | |
| `PartyMsg.Coin0..2` | 1123 | string[10] (11) | platinum, gems, jewelry: PoD's three money kinds |
| `PartyMsg.Status0..8` | 1144 | string[12] (13) | okay … gone (9; the start menu follows) |
| start menu | 11B9 | string[41] (42) | 13 entries; each takes SotSB's key with the same words (case ignored): entries 0..10 = `MenuEntry0..10`, 11 = `SotsbMenuEntryInput`, 12 = `MenuEntry11`. Slot 13 holds another string; the reader's bound is not read (machine artifact, s193) |
| `Msg.SpellLevel1..9` | 0AAC | string[40] (41) | one heading per level as Curse's (entry 0 "Special" not keyed) |
| `PartyMsg.IconMenu1..5` | 3191 | string[45] (46) | the icon editor's lines (Curse 41) |

- **Item name words** (`Item.Word1..125`): string[20] at DS:333F + 21·w (readers `tpov_00ec:0657`, five more).
  Words 1..125 are named; 126 and 127 are empty strings, 128 is other data. The reader's own bound is not read (machine artifact, s193).
- **Spell names** (`text/en.json` `spellNames`, ids 1..126): string[34] at DS:53CD + 35·id (six readers, e.g.
  `tpov_00bb:041e`).
- Not keyed: the effect names DS:4061 + 38·id (string[37]; SotSB keys its own `EffectLabel.SotsbN` by its effect
  ids, PoD's ids are not mapped: display text, presentation, not chased: s193), the copy-protection and debug words (survey section 7).

## 2. Spell table

DS:651A + 16·id, ids 1..126 (the level-stats unit loops `1..0x7E`, `tpov_0102:0000`). Found as Curse's: the
casting-class test `mov cl,4 / shl di,cl / mov al,[di+651A] / cmp al,0 / jne` (OVR 0x29D4D, 0x36C7E). The 16 fields
have PoR's names (`SpellsDocument`): field 0 the class list (0 cleric, 1 druid, 2 magic-user), field 1 the level.
Spell 1 Bless (cleric 1), spell 126 Monster Summoning (magic-user 9). A second 16-byte array at DS:94D6.. (run-time memory, read with the
same form) is the `ITEMS` item-type table, which the program reads whole into DS:94D6 (`tpov_0079:0837`, the records
lane's `PodImporter.ItemTypes`), not a program table.

**Readers, field by field** (s215 W5: every instruction in root and the 36 overlay units whose memory operand or
immediate is DS:650A..6539, a capstone sweep of the `pod110` export, plus the far-pointer forms `add di,651A /
les di / es:[di+k]`). Every field keeps PoR's meaning; each reader's routine is a W row of `pod-routine-ledger.md`
checked against the program, and the port reads the same byte (`SpellInfo` from DS:651A, the effect handlers'
`PodEffects.SpellTable` from DS:6518). Nothing reads DS:650A..6519 or DS:652A..6539 by displacement.

| +k | field (`SpellInfo`) | PoD readers (routine) | use | port |
|---|---|---|---|---|
| 0 | `CastClass` | `tpov_0055:1abe`; `tpov_006b:025f`, `:0920`, `:0b69`; `tpov_0075:06df`, `:21ee`, `:24e6`; `tpov_007c:22cd`; `tpov_00aa:1675`; `tpov_00bb:0000`, `:09de`; `tpov_00ec:2d90` (= 3 tested); `tpov_0102:0000` | class list (0 cleric, 1 druid, 2 magic-user), casting level | `PodTreasureMaker`, `CampSpells`, `PodCharacterCreation.MageSpells`, `PodModify`, `PodReady`, `FightSpells.Pod` casting level, `PodLevelStats` |
| 1 | `Level` | `tpov_006b:0000`, `:025f`, `:0920`, `:0b69`; `tpov_007c:0ed5` (< 8), `:12f6` (≤ 4), `:1672` (≤ 3), `:22cd`; `tpov_00a1:3e58`; `tpov_00aa:1675` (= 5); `tpov_00b2:07c4`, `:08a2`; `tpov_00bb:0335`, `:0502`, `:09de` | spell level: slots, lists, memorise/scribe, the level-gated handlers | `CampSpells`, `CotabSpellLists`, `PodEffects` `SpellByte2` (< 8, < 5, < 4), `PodAim.Worth`, `PodReady` |
| 2 | `RangeFixed` | `tpov_00bb:0d5b`; `tpov_00bb:0ed6` (= 0xFF: touch roll) | range | `FightSpells.PodRange`, `PodResolve` |
| 3 | `RangeVar` | `tpov_00bb:0d5b` | range per level (× 6 with an item) | `FightSpells.PodRange` |
| 4 | `DurFixed` | `tpov_00bb:0e1d` | duration | `FightSpells.PodDuration` |
| 5 | `DurVar` | `tpov_00bb:0e1d` | duration per level | `FightSpells.PodDuration` |
| 6 | `Area` | `tpov_00a1:1e3e` (= 8), `:1f46`, `:41ef`, `:4334`; `tpov_00bb:0d5b` (range 0 with an area → 1) | area | `PodAim`, `PodAim.Pick`, `FightSpells.PodRange` |
| 7 | `Target` | `tpov_00bb:10e6`, `:121c` | target mode outside a fight | `FightSpells.Pod` pick (`Table[spell].Target`), the cast |
| 8 | `Save` | `tpov_00bb:0ed6`, `:1ae5` | save / non-weapon reduction / save negates | `FightSpells.PodResolve`, the hold loop (`PodRoutines`) |
| 9 | `SaveType` | `tpov_00bb:0ed6`, `:1ae5` | save type | same |
| 0x0A | `Effect` | `tpov_00a1:3e58`; `tpov_00bb:0ed6`, `:1ae5` | effect id | `PodAim.Worth`, `PodResolve`, the hold loop |
| 0x0B | `WhenCast` | `tpov_0062:02e8`; `tpov_00a1:24cd`; `tpov_00aa:1e0a` | 0 = not in a fight | `PodAi`, `PodCast`, `PodUse` |
| 0x0C | `CastTime` | `tpov_00a1:24cd` | casting time ÷ 3 | `PodCast` |
| 0x0D | `AiPriority` | `tpov_0062:02e8`, `:04e4` | the AI's spell choice | `PodAi` |
| 0x0E | `Offensive` | `tpov_007c:0903` (handler 28); `tpov_00a1:1cf8`, `:41ef`, `:4334` | 0 = cast on the caster's side | `PodEffects` `SpellByte`, `PodAim` |
| 0x0F | `AiRadius` | none | PoR's AI radius: not read in PoD | not read on PoD's paths (PoR's `FightSpells.Ai` only) |

## 3. Experience

`tpov_0102:12d1` (experience for class, level; callers `tpov_0075:4638`, `tpov_00bb:4eb8`, `tpov_00ec:38fa`):

- level ≥ 41: 0x7FFFFFFF (not reachable);
- level 0..11: the signed dword DS:71AE + class × 0x12D + level × 4;
- level 12..40: level 11's dword + (level − 11) × the dword DS:6EDB + class × 4 (`longint` multiply `root:8c0f`).

`rules/experience.json` holds levels 2..11 of classes 0..6 and `increments` (DS:6EDB, 7 dwords: 225,000 cleric,
750,000 druid, 250,000 fighter, 350,000 paladin, 325,000 ranger, 375,000 magic-user, 220,000 thief). The druid's row
is −1 from level 2 (no druid player class); its level 0 and 1 dwords are the cleric's level-29 slot bytes. Levels 0 and 1 are not experience: their bytes
belong to the slot tables (section 4). Locator: the two `mov dx,12Dh / mul dx / mov di,ax [/ add di,cx] / mov ax,[di+X]
/ mov dx,[di+X+2]` reads, X = 71AE and 71DA (level 11); the increments are the `shl di,1 / shl di,1 / mov cx,[di+6EDB] /
mov bx,[di+6EDD]` right before the level-11 read.

## 4. Level stats (`tpov_0102`)

`tpov_0102:02f5` recalculates a record: for each class 0..6 with a level (the larger of +0x151+c and, when the human's
class change applies (`:0c12`), +0x158+c; `:1276`):

| Table | DS | Index | Rule |
|---|---|---|---|
| THAC0 | 6D18 | class × 0x16 + min(level, 21) | record +0xAC = the largest over the classes (`:02f5`). Stored as read (fighter level 1: 40, level 21: 56) |
| Saves | 79FA | class × 0x69 + min(level, 21) × 5 + save | record +0x132..0x136 = the smallest (`:0738`); then, for save 0 only: +1..+5 by Con 4..18 while an item in the list with byte +0x3E > 0x80 and +0x34 set has (+0x3E & 0x7F) = 6 (which item kind: name only, the port tests the same bytes), and +1..+4 for Con 19..25 |
| Thief base | 6DDB | min(thief level, 18) × 8 + skill | `:0970`, skills 1..8 (pick pockets … read languages) |
| Thief race | 6E73 | race × 8 + skill | added; a negative race value larger than the base gives 0. Rows 0..5 = PoD's races; row 0 (elf) +5, −5, 0, +5, +10, +5, 0, 0. **Row 5 (human) holds the Half-Orc's adjustments** (−5, +5, +5, 0, 0, +5, +5, −10; DS:6E9C..6EA3), as SotSB's row 6: an original bug (`original-bugs.md`; SotSB's fix s160 gives a human no adjustment). The rules file keeps the program's bytes; the fix belongs to PoD's recalculation when it is ported |
| Thief Dexterity | 6E76 | Dexterity × 5 + skill | skills 1..5 only; Dexterity 9..18 decoded (Dex 9: −15, −10, −10, −20, −10) |
| Slots, cleric | 71D4 | min(level, 29) × 9 + spell level | `:0594` copies spell levels 1..7 into +0x17D (then the Wisdom bonus, Wis 13..18) |
| Slots, paladin | 755B | same | `:0000`, from level 9, adds spell levels 1..4 into the cleric slots |
| Slots, ranger | 7688 | same | from level 8: spell levels 1..3 into the druid slots, 5..6 into magic-user 1..2 |
| Slots, magic-user | 77B5 | same | spell levels 1..9 added into +0x18F; `:06d7` clears levels 6..9 below Int 12, 14, 16, 18 |

The slot tables are **whole counts per level** (not Curse's and SotSB's gains), 9 bytes per level, levels 1..29; each
starts 0x26 bytes into its class's experience row (row + 0x26 + 9·level + spell level), so level 1 follows the row's
level-11 dword and level 29's row runs 7 bytes into the next class's row (its level 0 and 1 dwords, never read as
experience). `rules/levelStats.json` holds them as `slotGains` with the profile's first level 1 and 9 spell levels
(the name is the shared document's). Magic-user level 29: 7, 7, 7, 7, 6, 6, 6, 6, 6.

Other tables the unit reads, now in `rules/recalc.json` (`PodRecalcRules`) and `itemTypes.json`'s `classBits`: DS:6DB2 + class (class item bits, OR-ed into record +0x17B;
the item type's byte DS:94E3 + type × 16 is masked with it), DS:708F + class × 6 + ability (the class minima: cleric
Wis 9, paladin 12, 9, 13, 0, 9, 17), DS:70F5 + class × 10 (alignments allowed by class: count, alignment codes; read
by Create and `:0c3b`), DS:6FAB + race × 0x1C + class × 4 (starting age: word base, dice, sides; elf fighter
130 + 5d6), DS:7CDE + race × 7 + class (level limits by race and class; human 40, elf fighter 7, magic-user 11).

## 5. Race / class list

DS:6F57 + race × 14: count, class ids (Curse's form; readers `tpov_0075:0b2b`, `:0bb5`, `:0c91`, `:0d8d`,
`tpov_0102:0c64`, `:0e90`, `:0f0e`). Races 0..5 decoded (`rules/creation.json`, profile first race 0): elf 7
classes (fighter, magic-user, thief, F/MU, F/T, F/MU/T, MU/T), half-elf 13, dwarf / gnome / halfling 3 (fighter,
thief, F/T), human 6 (cleric, fighter, magic-user, thief, paladin, ranger). Row 6 is the age table's first bytes.
PoD has seven class slots (+0x151..0x157, the druid's included) but no druid in any race's list.

## 6. AI steps, turn undead: located (combat map since, `PorCombatTables.Pod110`)

- **AI step patterns** (`rules/aiSteps.json`): DS:08E8 + 5 × row + attempt, rows 1..6, attempts 1..5; the row is the
  combat record's byte +0x14 (PoR +0x15). Readers `tpov_0062:0602` and `:0a10` (`mov al,es:[di+14h] / xor ah,ah / mov
  di,ax / mov si,di / shl di,1 / shl di,1 / add di,si / add di,dx / mov al,[di+08E8]`). The 30 bytes equal SotSB's
  DS:032C table.
- **Combat map** (located since: `PorCombatTables.Pod110`, checked by `PodProgramImport.CombatMapAt`): SotSB's readers find the direction steps DS:3EAC (x, + 9 y) and the terrain table DS:3EBA (4
  bytes per entry), but neither the icon cells (`mov cl,3 / shl di,cl` form: only the thief tables) nor the arena's
  feature steps, and the placement offsets were not searched. No `rules/combatMap.json`.
- **Turn undead** (`rules/turnUndead.json`, s185): DS:09FB + 11 × row + level, rows 1..13 (the creature's +0x13A;
  the limit 0x0D), levels 0..10, signed. Reader `tpov_00a1:11ef` in the turning `:10d8` (`mov al,es:[di+13Ah] / cbw /
  mov dx,0Bh / mul dx / mov di,ax / add di,cx / mov al,[di+09FB]`), the only hit of that form (`PodProgram.TurnUndeadBase`);
  PoR's `×10` form only hits the alignment list DS:70F5. Optional in the `pod-1.10` profile (modules imported before
  s185 lack it: the kit then has no table). Row 0 is never read.
- **Not found** by PoR's and Curse's forms: the random-item array (`mov di,ax / shl di,1 / mov dl,[di+imm]`: no hit) and the temple's heal list (no string[40]
  array of ten names). Their files are not written and the `pod-1.10` profile does not require them.

## 7. Area names (s207)

Neither the program nor the scripts hold a name per area (as in PoR, Curse and SotSB). By Curse's rule (s87 / s119),
held strictly here, the importer writes our own short names (`PodAreaNames`, at most 19 characters) only where the
script's own text names the place, read from each script's decoded texts (an `EclAnalysis` dump under `ecl-pod-1.10`):
16 and 24 Phlan (both load maps 16 and 17), 18 Elminster's Camp (in Limbo), 19 Zhentil Keep, 21 Hill Giant Steading,
22 Taydome's Keep, 33 Dragon Aerie, 34 Thorne's Lair, 36 Arcam's Caves, 50 Temple of Tyr, 51 / 52 / 53 / 55 Moander's
Body (its side, mouth and brain, heart, tissues), 65 / 73 / 74 Gothmenes' Palace, 66 Myth Drannor Glen, 70 Red Tower,
81 Testing Grounds, 82 Kalistes' Parlor. 21 of 56 named.

Left unnamed ("Script n", no place line in the shell), with why:
- 1, 2, 3: the developers' jumper and test-fight scripts; 4: the opening (Elminster's speech).
- 17, 25, 27: travel between places (several towns and sites each, no one place).
- 20 (an abandoned village, a farmhouse, a keep's last knights), 32, 37 (caves, giants digging), 35 (drow and slave
  wagons), 38 (keeps map 36: likely Arcam's caves, not named in its text), 39, 40, 41 (a test domain on an island,
  rooms of ice and mist), 42 (no map: the companions' quest board), 48 (the wagon gate and levels; Manshoon's chamber),
  49 (no map: the pilgrims' questions at Zhentil Keep's gate), 54 (keeps map 50: the temple's cells, Tyr not named),
  64 (an iron wall, Cadorna), 67 (the Temple of Transformation: 24 characters, too long; the wizard gate), 68, 69, 71,
  72 (drow corridors, pens and prisons of Kalistes'), 75, 76, 77 (Moander's vessel, the black hand mosaic, Marcus's
  rooms), 80 (outside a web and stone structure), 83, 84, 85, 86 (Kalistes' web plane, the handservants, the dwarf).
- 23 and 26 talk in a town (Phlan's friends; a city with an arena and Bane's temple on map 19) without naming it.
  Whether 26 is Zhentil Keep (area names are presentation, s193) (it keeps map 19) and 23 Phlan: a name for them needs a source beyond their text.

## Hand-off

- Ghidra: `~/snap/ghidra/common/pod110/proj` (the README there). Units used: `tpov_0102` (level stats, experience),
  `tpov_0075` (Create / the character page), `tpov_00ec`, `tpov_00bb`.
- Money: three kinds (platinum, gems, jewelry; record +0x14B..0x150, survey section 5); names in the coin table above.
