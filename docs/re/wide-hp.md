# Wide hit points (design s220 lane Q; implemented s221 lanes A-A3, section 6; s233 lane W, section 7)

User decision (s220): **no caps on HP anywhere**. Every Gold Box program keeps current, maximum and rolled hit
points in one byte of the creature record, so above 255 the programs wrap (and the port caps in one place). This note
surveys where HP can pass 255, every place HP is held as a byte, and designs the smallest change that lets HP be an
int with no wrap and no clamp. Main decides on implementation after wave 2 merges.

## 1. Can HP pass 255 today?

**Monsters (difficulty scaling).** `DifficultyRules.ScaleMonster` (`src/GoldBox.Core/Game/Difficulty.cs:63-79`) gives
a hostile (`Hostile` byte = 1) record HP · (level + 2) / 4: ADEPT ×5/4, CHAMPION ×6/4. It applies in every game (the
1992 shell's LEVEL, standard since s193) through `EncounterHost.LoadMonster` (`EncounterHost.cs:315`); PoD scales in
its own LOADMON (`src/GoldBox.Core/Ecl/EclVm.Pod.cs:533-540`, ×(g + 1)/4 with g 1..5, byte wrap, no cap). Survey of
every `MON*CHA.DAX` record in the test data (script: decode each block, read hostile / max / current at the
layout's offsets; DOS data):

| Game | Records | Highest HP (max = current) | Highest hostile | Hostile at CHAMPION |
|---|---|---|---|---|
| PoR | 172 | 110 (Captain, MON6 102) | 110 | 165 |
| Curse | 81 | 140 (Bit o' Moander, MON3 26) | 140 | 210 |
| SotSB | 70 | 135 (Dreadlord, MON1 28) | 135 | 202 |
| PoD | 122 | 162 (Sir Cynehelm, MON1 120, friendly) | 123 (Vassan warrior, MON1 96) | 184 |
| CoK | 88 | 77 (Red Dragon, MON3 22) | 77 | 115 |

**No shipped monster passes 255 at any level** (a hostile record would need 171+ HP at CHAMPION, 205+ at ADEPT).
`DifficultyTests.cs:190-202` already asserts this for PoR. A module's own monster (editor, FRUA-style content) or a
future game (DKK, DQK) can pass it.

**Player characters.** No shipped path reaches 256 in PoR, Curse, SotSB or CoK (level limits keep fighters near or
under 150). PoD is the close one: a level-40 fighter (9 dice of d10, best of two rolls, Con 25 bonus per die, then +3
per level) sums to about 246 (an estimate from the rules in `PodTraining.cs:341-394`, not a measured maximum);
Restoration (`FightSpells.Routines.cs:698-700`), the editor and imports can push it over. Every such site adds in a
byte and wraps (section 2). The party tools (`PartyTools.cs:109-114`, the GBC heal loop, `healed < 256` is a loop
guard, not a cap) and `DebugTools.cs:69-71` (monsters to 1 HP) never raise HP past the maximum. The character
editor caps at 255: `EditLimits.Por` / `.Cotab` HpMax = 255 (`src/GoldBox.Characters/CharacterEditor.cs:347-348`,
used at `:115-129`).

**Is a scaled monster's HP ever saved?** No. Monsters live in `EncounterState` (fight side); the engine save
(`SaveDocuments.cs`, `EngineSaveDocument`) holds VM memory, position, party, clock and script, no encounter list, and
the original saves have no monster files. NPCs who join (`CotabNpcLoader.cs:48`, `SotsbNpcLoader.cs:34`) are loaded
unscaled (not hostile). So only party members' wide HP needs saving.

## 2. Where HP is a byte (sites)

The three fields: current HP, maximum HP, rolled HP (max without Constitution) at the layout offsets
(`CreatureLayout.cs`): PoR 0x11B / 0x32 / 0xB1, Curse 0x1A4 / 0x78 / 0x12C, SotSB 0x1B5 / 0x70 / 0x131, CoK 0x197 /
0x62 / 0x11B, PoD 0x1FC / 0xB2 / 0x17C. One byte each; the next byte is another field (PoR 0x11C movement), so no
record has room for a high byte. `EclCharacter` (`src/GoldBox.Core/Ecl/EclParty.cs:9-60`) is a byte record with
byte indexers by offset and by `CreatureRef`; every HP site below goes through them, by field
(`CreatureField.Hp` / `HpMax` / `HpRolled`) or by a raw offset constant (`PodFightRules.cs:14`, `CotabVenues.cs:64`,
`CokTemple.cs:62`, `PodTemple.cs:17`, `PodCampFix.cs:21`).

**The cap (the only clamp):** `Difficulty.cs:68-69, :78` (`Scale` = min(255, …)); `ScaleAsProgram` (`:81`) is the
program's wrap, used by the oracle tests.

**Damage (byte subtract; safe below 256, wrong above):** `FightRules.cs:586-613` (InflictDamage),
`Fight.PodAttack.cs:421-448` (InflictDamagePod; `remain` is a byte), `PodCombatRows.cs:117-143`,
`EffectHandlers.PodWord.cs:35-41`, `EclPartyRules.cs:713-730` (ECL DAMAGE: `damage & 0xFF`), `IEclHost.cs:310`,
`PodGameHost.cs:265`, `EffectHandlers.cs:756`, `MonsterAi.cs:341`, `FightMoves.cs:302`,
`EffectHandlers.SotsbSwallow.cs:36`, `EffectHandlers.CotabTable.cs:229`, `FightRules.cs:752`, `Fight.Cotab.cs:226`,
`Fight.SotsbAttack.cs:215`, `Fight.PodAttack.cs:354` (`(byte)(def HP + 5)` deadly hit: wraps at 251+).
Damage itself: PoD's is a word in the program, the engine's cell a byte (`PodDamageProgramTests.cs:11`), and the
attack message clamps the shown damage at 255 (`Fight.PodAttack.cs:393`; a damage display, not HP).

**Heals (byte add, then cap at max):** `EffectHandlers.cs:774-791` (RestoreHitPoints, `byte hp`), `:810-818`
(CotabRestoreHitPoints), `EffectHandlers.SotsbHeal.cs:15-23`, `TempleRules.cs:168-170`, `PodTemple.cs:279-284`
(fixed already: int add; `asProgram` keeps the wrap), `SotsbTemple.cs:230-232`, `EffectHandlers.More.cs:151-153`,
`EffectHandlers.CotabTable.cs:182-184`, `EffectHandlers.SotsbCallouts.cs:293-295`, `CokTemple.cs:30` (interface
`RestoreHitPoints(c, byte)`). Heal-to-full amounts computed as max − HP − roll and passed as a byte:
`CokTemple.cs:203-204`, `CotabVenues.cs:272-273`, `PodTemple.cs:133`, `SotsbTemple.cs:201`. Camp FIX totals:
`CampFix.cs:35, :187-189`, `SotsbCampFix.cs:105, :397-399`, `PodCampFix.cs:141, :258-260`. Set to max:
`SotsbTemple.cs:125`, `PodTemple.cs:257`, `CotabVenues.cs:214`, `TempleRules.cs:146`, `CharacterCreation.cs:354, :397`.

**Maximum HP changes (level, Constitution, drain, restoration):** `TrainingHall.cs:250-252`,
`SotsbTraining.cs:357+`, `PodTraining.cs:341-394` (all byte sums), `CharacterCreation.cs:390-398`,
`CharacterModify.cs:81-223` (`HpMaximum` returns a byte, `:264`), `CotabAbilities.cs:193-201`,
`SotsbAbilities.cs:202-210`, `PodRecalc.cs:211, :235`, `SotsbTemple.cs:285-321`, `CotabVenues.cs:344-368`,
`CokTemple.cs:232-251`, `SotsbCampFix.cs:367-388`, `PodCampFix.cs:443-462`, `EffectHandlers.More.cs:577-599`,
`FightSpells.Routines.cs:698-700` and `FightSpells.CotabLow.cs:471-473` (Restoration: `+=` on bytes),
`EffectHandlers.Holds.cs:521-559` (energy drain), drain HP byte (`CreatureField.DrainHp`, PoR 0x75, Curse 0xE8,
SotSB 0xF1): passes 255 only for a creature that already had wide HP (whole since s233, section 7).

**Reads that do arithmetic on HP:** `MonsterAi.cs:289` (`(short)(hp · 100)`: overflows at 328 HP), `PodAi.cs:369`
(`(ushort)(hp · 100)`: 656), `FightSpells.Ai.cs:55-60` (heal target choice, fine as int), party sums in a ushort
`FightRules.cs:868-869`, `Fight.Pod.cs:233-234`, `PodFightRules.cs:31-32` (fine), `EclVm.cs:2057, :2081` (int),
`FightSpells.cs:975-981` (PoR DS:4844 = caster HP as a byte budget; whole since s233, section 7),
`EffectHandlers.CotabSpecials.cs:200, :244-245, :307` (breath and bolts deal the monster's max HP as a byte
damage), `CombatRules.cs:62` (XP from rolled HP · XP per HP, fine).

**ECL reads and writes of HP (record windows; ECL cells are words):** CoK view `EclMemory.CokView.cs:61` (k 0x76 →
rec 0x62), `:78` (0x119 → 0x197), writer `:162-163` (`(byte)value`); SotSB `EclMemory.cs:895, :916`, writer
`:1025-1026`; Curse view `EclMemory.cs:1069-1110` (falls through to record bytes); PoR's $6B00 cells (byte cells
of the record); PoD window `EclMemory.Pod.cs:274-290` (whitelist includes 0x1FC, byte store).

**Displays (int already, 3 digits fit):** `PartyHud.cs:98-102, :144-145`, `CombatInfoScreen.cs:229-230, :328,
:349`, `IScreen.cs:174-177` (right-aligned at column 38: 3 digits), `CombatScreen.cs:1495, :1516`,
`CombatPlayer.cs:114` (int), `SheetRules.cs:84-85, :167`, `ShellSheet.cs:52, :153-154` (int), `PodSheet.cs:104`,
`PodHostScreens.Temple.cs:106`, `PartyToolsScreen.cs:188`, `CharactersScreen.cs:144`, `GameText.cs:122, :300`
(labels only). Only a 4-digit HP would need wider columns.

**Saves and codecs:** `CharacterDocument.HitPoints` is int (`CharacterDocument.cs:98-104`). The native codecs write
bytes through `Put`, which **throws** above 255 (`PorCharacterCodec.cs:316-322`; used at `:150`,
`CotabCharacterCodec.cs:148`, `SotsbCharacterCodec.cs:161`, `PodCharacterCodec.cs:157`): loud, not silent. The engine
save stores each member's raw record (`SaveDocuments.cs:69-82`, built in `PorEngineSave.cs:306, :325`,
`CotabEngineSave.cs:41`, `SotsbEngineSave.cs:41`, `PodEngineSave.cs:79`, `CokEngineSave.cs:40`). The
`AutomapCover.cs:136` `Hp = 255` is a stand-in member, not a cap.

**Record copies (bytes only, would drop a side value):** `EncounterHost.cs:321` (monster copies), `PodSecretLoad.cs:45`,
`PodRoster.cs:95`, `PodMemberLoad.cs:26`, `PodStartMenuHost.cs:409`, `SotsbSaveGame.cs:231, :253` (Curse import),
`CotabSaveGame.cs:210`.

## 3. Design: wide HP on `EclCharacter`

Smallest change that never wraps or clamps, keeps the record bytes the programs' and keeps the oracles.

1. **Where the value lives:** `EclCharacter` gets a side store for the three fields, `int Hp`, `int HpMax`,
   `int HpRolled` properties (offsets from `Layout`; PoR offsets when there is no layout). Getter: the side value when
   set, else the record byte. Setter: values 0..255 write the byte and clear the side value; above 255 the side
   value holds it and the record byte holds 255. Negative values are a bug (throw). No upper bound (int).
2. **How byte reads see it:** the record byte is a saturated mirror (255 when wide). Code still on the byte indexer
   reads "at least 255", never a wrapped small number. A byte write at one of the three offsets clears the side value
   (the byte is then the truth): so every play-path site in section 2 moves to the properties, and a guard catches
   the rest: in tests (and a debug build) the byte setter at an HP offset throws while a side value is set. That
   makes a missed site fail loudly instead of losing HP silently.
3. **Arithmetic:** heals, damage, level-up, drain and Restoration sites move to the int properties with int
   arithmetic; heal amounts become `int` (`RestoreHitPoints(EclCharacter, int, bool)` and the CoK/Curse/SotSB/PoD
   variants). Program-faithful switches stay where they exist (`PodTemple.HealRoutine(asProgram)`, Faithful flags):
   with them set the byte arithmetic runs on the byte, as the oracles need.
4. **Difficulty:** `DifficultyRules.Scale` returns int (no `Math.Min`), `ScaleMonster` writes through the
   properties; `ScaleAsProgram` stays (byte, wrapping) for the oracle tests. PoD's LOADMON scaling
   (`EclVm.Pod.cs:536-539`) does the same with the wrap kept only under its oracle switch.
5. **Copies:** one `EclCharacter.CopyHpFrom(other)` (or a `Clone()` that carries the side store) used by
   `EncounterHost.cs:321` and the record copy sites listed above. Cross-game imports recompute HP from the native
   bytes; a wide member imported from our own save keeps its side values (the import reads the engine save, not a
   CHRDATA file; each path: sections 6 and 7).
6. **ECL:** the record-window reads of current / max HP return the property (cells are 16-bit words; values above
   65535 cannot occur in practice); writes store the full word through the property instead of `(byte)value`. No
   shipped script can tell the difference (no shipped HP passes 255).
7. **Saves:** `SavedCharacter` gets an optional `hitPoints` object `{ current, max, rolled }`, written only when one
   of the three is above 255 (so every existing save and fixture stays byte-identical), applied after `raw` on load;
   `save.schema.json` gets the field. Monsters are never saved (section 1).
8. **Original files:** export to CHRDATA / SAVGAM files (`ToOriginalFiles`, the native codecs) cannot hold the
   value. Never silent: the export stops with the codecs' existing `FormatException` (member and field named), or
   (main to choose) writes 255 and lists "HP 300 written as 255" in the export report. Question for main.
9. **Editor:** `EditLimits.HpMax` rises from 255 to `int.MaxValue` for the engine's own documents; the native-format
   check stays at export (point 8).
10. **AI and displays:** `MonsterAi.cs:289` and `PodAi.cs:369` compute the percentage in int (the program's 16-bit
    product only differs above 327 / 655 HP); displays need nothing until 1000 HP.

## 4. Implementation order

1. `EclCharacter` side store + properties + copy helper + the byte-setter guard (tests only at first), with a unit
   test class `WideHpTests` (300 HP survives damage, heal, copy, save round trip).
2. `Difficulty.cs` (`Scale` int, `ScaleMonster` via properties) and `EclVm.Pod.cs:536-539`; copies at
   `EncounterHost.cs:321`.
3. Damage sites (section 2 "Damage"), then heals (incl. the `byte amount` parameters to int), then max-HP changes,
   then the AI percentages and the byte-budget reads (`FightSpells.cs:975`, CotabSpecials breath).
4. ECL record windows (CoK, SotSB, Curse, PoR, PoD readers and writers).
5. Engine save field + schema; original-file export policy (point 8); editor limit.
6. Turn the byte-setter guard on for all tests; run the full suite (main, once).

## 5. Tests that assert 255 today (change with step 2)

- `DifficultyTests.cs:58-71` (the SotSB oracle sweep: "port not capped at 255" check on the wrapped cases; becomes
  "port = the unwrapped product"), `:103-107` (`big` 200 HP at CHAMPION expects 255; becomes 300; the
  `ScaleAsProgram(200, 4) == 44` line stays), `:190-202` (asserts no PoR monster would wrap: stays true, a data
  check).
- `CokEclMonsterProgramTests.cs:128-143` (uses `DifficultyRules.Scale`, the capped one, for the expected port bytes;
  becomes the property value).
- Not HP caps, unchanged: `CotabHandlerTableTests.cs:371-376` (the electricity heal near 255 in the program's byte),
  `PodDamageProgramTests.cs:11, :110` (damage above 255 left out of the oracle sweep), `FightRulesTests.cs:64`
  (attack rate byte), `CampTests.cs:218`.

## 6. Implemented s221 (lane A)

Landed (order steps 2 and 3, part of 4):
- Difficulty: `DifficultyRules.Scale` is an int with no cap; `ScaleMonster` writes through the properties (CHAMPION
  200 becomes 300); `ScaleAsProgram` keeps the byte wrap. PoD LOADMON scales in int; `EclVm.PodLoadMonWraps` keeps
  the program's wrap for oracles.
- Copies: `CopyHpFrom` after every `EclCharacter` record copy (EncounterHost monster and mirror copies, PoD LOADMON
  and fight setup, Client save/sheet/drawn copies, PoD start-menu sheet).
- Damage and heal: `FightRules.InflictDamage(c, int, fight)`, `EffectHandlers.RestoreHitPoints` /
  `CotabRestoreHitPoints` / `SotsbRestoreHitPoints` take an int amount and add in int up to max HP;
  `EffectHandlers.HealWrapsAsProgram` keeps the programs' byte sum for the oracle tests (Curse venue, SotSB paladin).
- ECL windows: the SotSB and CoK views (0x76 max, 0x119 current) and PoD's record window (0x1FC) read `Hp` / `HpMax`
  (word, at most 0xFFFF); writes there and PoR's $6B3A (max HP; PoR reads it from the cell, not the record) store
  the word whole through `EclParty.SetHpAt` (the program keeps the low byte; the PoD, CoK and SotSB memory oracle
  tests expect 255 in the byte and the word in the property). Curse has no HP window.
- Saves: `SavedCharacter.hitPoints {current, max, rolled}`, written only when one is above 255 and applied after `raw`
  (PoR engine save and roster); save schema regenerated. Saves at 255 or below stay byte-identical.
- Export: every DOS codec writes 255 for HP above 255 (`PorCharacterCodec.PutHp`); `ExportPlan.Cuts` and
  `SavedHitPoints.Cuts` give one line per cut ("NAME: HP 300 written as 255"), shown by `goldbox-chars export`, the
  Client's export screen and `goldbox-import save-export`.
- Editor: `EditLimits.HpMax` is `int.MaxValue`. AI morale percentages (MonsterAi, PodAi) in int.
- Tests: WideHpTests (damage, heal, CHAMPION scaling, copy, engine save round trip, export cut), DifficultyTests,
  CokEclMonsterProgramTests, CharacterEditorTests.

Lane A2 (s221): `EclCharacter.WideHpGuard` is on in Debug (so in every test): a raw `Record[...]` write at an HP
offset while a side value is set throws. Every play site moved to the int properties: ECL damage
(`EclPartyRules`, `IEclHost.PodApplyDamage`), Curse/SotSB Constitution recalculation, heals, raise and revive in
`EffectHandlers*` / `FightSpells*`, venues, temples and camps (Curse, SotSB, PoD), `PodRecalc`, training (PoD, SotSB,
Curse, TrainingHall) and the displays (SheetRules, PodSheet, PartyToolsScreen, PartyHud, CombatInfoScreen,
CombatPlayer, CombatScreen, IScreen, OutsideEffectMessages, PodOutsideEffects, PodHostScreens). Oracle switches keep
the programs' byte sums: `HealWrapsAsProgram`, `PodTraining.ByteHp` / `SotsbTraining.ByteHp`,
`RestorationAsProgram`; `CharacterModify` stays on bytes (new characters, values up to 255).

Lane A3 (s221):
- **ECL scan (closed).** Method: `tools/scripts/ecl.py list` / `dis` over every block of PoR (29 blocks), Curse
  (25), SotSB (22) and CoK (22), grep for the HP cells as operands (PoR $6B3A; SotSB / CoK view $7C00 + key: $7C76
  max, $7D19 current); PoD through the C# decoder (`EclAnalysis` with `EclProfiles.Pod110` over the 56 blocks of
  `PodData.Open().EclFiles()`, cells $05FC-$05FE current and $04B2-$04B4 max), pinned by
  `WideHpTests.Pod_ecl_hp_cell_uses_are_the_scanned_ones`. Results:
  - PoR never names $6B3A; Curse has no HP window.
  - Writes of a word to an HP cell: SotSB one, CoK three (`SAVE [$7C76],[$7D19]`, a full heal: max into current,
    kept whole), PoD `SAVE #6,[$05FD]` (literal) and two full heals `SAVE [$04B3],[$05FD]`. No script writes a value
    that can pass 255 or go below 0 into an HP cell, so word writes there match the program on every shipped path.
  - Scripts that copy HP into a byte cell (closed s221 A4: the byte saturates at 255 instead of wrapping; the
    program's HP never passes 255, so 0-255 stay as the program has them). CoK `$7F79` / `$7F7A` (byte cells, cok-ecl.md) take current HP at 8B8B (then COMPARE #8, DIV 2),
    8C30 (COMPARE #3), 8D13, 8E12 (`ADD #1,[$7D19],[$7F79]` then DAMAGE by it: HP + 1), 9010 (DAMAGE by HP: a kill)
    and 998C (DIV 2, DAMAGE: half HP); PoD block 75 $882A `SUB [$00BF],[$05FD],[$00C6]` (HP minus 1d16 into a byte
    global, then `DAMAGE` by it: leaves 1-16 HP). Before A4, HP above 255 gave wrapped numbers there (a kill became a
    scratch). Now `EclMemory` marks an HP read above 255 for the current instruction (`WideHpRead`, reset in
    `EclVm.Step`). Word cells stored from such a value keep it whole, and a later read of them marks again. Every cut
    to a byte saturates (`EclMemory.HpByte`: PoD byte globals and script bytes, script byte cells of the other
    profiles), and so do the DAMAGE operand bytes (`EclVm.Values(first, count, out bytes)`, PoD `PodByte`). In the port
    CoK $7F79 is a word cell: ADD/DIV stay whole (HP 300: DIV 2 gives 150) and only DAMAGE's byte saturated (HP 300
    + 1: 255, until s233). Tests: `WideHpTests.Pod_hp_copied_into_a_byte_global_saturates_above_255`,
    `Cok_hp_copied_into_7F79_is_whole_damage`. Since s233 the value is whole past DAMAGE and
    in a byte cell too (section 7).
- **Cut reports and kept HP (closed).** Instead of only reporting, the engine's own paths now keep the value:
  `PorCharacterFiles.WriteEngineRoster(folder, CharacterDocument)` (Characters screen, `goldbox-chars`) applies
  `SavedHitPoints.Wide`; the manager Add rows (`AddRosters.RosterCharacter.WideHp`, `PodAddCharacter.WideHp`) put it
  back with `SavedHitPoints.RestoreCuts` (only fields that arrived as 255); `TransferRules.KeepWideHp` does the same for
  every transfer and the Hillsfar merge (a field the conversion changed keeps the conversion's value). `RulesCheck`
  (PoR and Curse files) warns with the cut lines ("NAME: HP 300 written as 255 in a PoR file (the engine and its saves
  keep it whole)").
- **Saves (closed).** `SavedHitPoints.Attach` adds `hitPoints` to the Curse, SotSB, CoK and PoD engine saves built
  from the original files (ClientPlayer save sites and snapshots, `PodGame.Save`); a save with nobody above 255 is the
  same document (byte-identical JSON). `SavedHitPoints.Restore` puts it back after the original files are loaded
  (`PorGame.RestoreWideHp` for Curse and SotSB, `PodGame.LoadEngineSave`). Schema unchanged (the field existed).
  Test: `WideHpTests.Engine_save_keeps_hp_above_255_and_is_unchanged_without` (one case per game).
  CoK's load (`PorGame.LoadCokSave`) restores it too (A4, `CokImporterTests.An_engine_save_load_restores_hp_above_255`).
  PoD Load/Add > Secret on a Client SotSB save reads it (`PodModule.SecretSave` hands the document to
  `PodSecretLoad.Load` and the Add rows); the import's HP recount runs on the whole values since s233 (section 7).
- **HP as damage, byte budgets, drain counters:** saturated at 255 in s221; whole since s233 (section 7).

Byte paths left as bytes (checked s221 A4, one line each):
- Modify screens and character creation: these make new characters, at most 255.
- `CotabHillsfarImport`: HP comes from the Hillsfar record (bytes). `CotabPorImport` and the Hillsfar merge: a field
  the conversion leaves at 255 gets its whole value back (`KeepWideHp`). The one field
  a conversion computes from HP is the merge's rolled HP (section 7).
- CokTemple and CokAbilities AsProgram paths: owned by lanes E2 / C2, oracle-only, not changed here.
- `EclVm.PodLoadMonWraps` has a test (A2) but the PoD LOADMON oracle reaches no product above 255.

## 7. No byte left in the way (s233 lane W)

Values up to 255 are the programs' everywhere; the oracle switches of section 6 keep the byte sums. Tests are in
`WideHpTests` unless named.

- **Drain value.** `EclCharacter` has a fourth wide slot over the record's drain byte. PoR 0x75, Curse 0xE8, SotSB
  0xF1 and CoK 0xD9 count the HP lost (`DrainedHp`); PoD 0x17A and Death Knights 0x6A hold the maximum before the drain
  (`HpMaxBeforeDrain`, layout field `hp.highest`). How much a Restoration gives back is each program's rule, on whole
  values: counter / levels drained (PoR, Curse, and the training halls of the first four games), (old maximum - maximum)
  / levels lost (PoD tpov_00e2, Death Knights tpov_00a3:2326). The save field is `hitPoints.drain`, written only above
  255, so a save without it is unchanged; character documents have `drain.hitPoints` and `hitPoints.beforeDrain`; an
  original file gets 255 and the report line "NAME: drained HP 300 written as 255".
  Death Knights' drain also lowers the maximum to what the levels left allow (tpov_0092:3454): the program's rule, kept, so a
  member of 600 HP can drop a long way in one drain. Restoration gives it back whole.
  Tests: `Level_drain_and_restoration_give_every_hit_point_back`, `Drain_above_255_is_saved`,
  `PodPartyToolsTests.Pod_drain_and_restoration_work_on_hit_points_above_255`,
  `DkkLiveWiringTests.A_drain_outside_a_fight_takes_a_level`.
- **Damage.** The current hit's damage (PoR DS:6818 and its like) is an int. Sums on it wrap as the program's byte
  while it holds a byte and are whole while it holds more (`FightState.DamageCell`); 400 halved to 200 is a byte again, so
  a doubling after it wraps as the program's 200 does. So CoK handler 114
  (tpov_0065:37a2), the breaths and bolts that deal the breather's maximum HP (all games) and the blow on a helpless
  creature (its HP + 5) deal the whole number. PoD's damage is a signed word: capped at 32767, where the program's
  would turn negative. The helpless blow no longer wraps for 251-255 HP either (`original-bugs.md`).
  Tests: `Cok_handler_114_deals_the_carriers_hit_points`, `The_damage_cell_wraps_only_as_the_programs_byte`,
  `MovingIconCallerTests.Lightning_breath_deals_more_than_255_from_a_breather_above_it`.
- **Budgets and heals.** Snake Charm's budget (DS:4844 and its like) is the caster's whole HP. The camp's FIX counted
  the missing HP from the bytes, so 290 of 300 looked full and nobody was healed; it counts whole now. PoD's Heal and
  Harm, SotSB's Harm and the AI's heal choice read whole HP.
  Tests: `Snake_charm_spends_the_casters_whole_hit_points`, `CampFixTests.Fix_heals_a_member_above_255_hit_points`.
- **Scripts.** A byte cell stored from HP above 255 still reads 255 as a raw byte, and `EclMemory` keeps the whole value
  beside it until the cell is written again; script reads and DAMAGE (CoK, Death Knights, PoD) take the whole value.
  CoK 8E12 (HP + 1) at 300 HP now deals 301. Test: `Cok_hp_copied_into_7F79_is_whole_damage`.
- **SotSB to PoD import (tpov_006e:14c4-:1511), read.** The recount is PoD's mode 4 (tpov_00e2:1a53): maximum := rolled
  + PoD's Constitution bonus, the current HP moved by the difference; when that is less than the old maximum, the loss is
  added to the rolled HP and mode 4 runs again. Nothing in it depends on the byte, so above 255 it runs on the whole
  values (`PodSotsbImport.Import(..., wide)`): the maximum never drops, and rises where PoD's bonus is larger. The drain
  counter 0xF1 is not among the import's moves, so it stays behind, as in the program. Load > Secret, Add > Secret, the
  manager's row and its transfer use it. Tests: `PodPartyToolsTests.Import_recount_on_whole_values_equals_the_byte_recount_up_to_255`,
  `Pod_import_recounts_whole_hit_points`, `PodSecretLoadTests.Secret_load_and_add_keep_hp_above_255_from_a_client_sotsb_save`.
- **Other imports.** PoR to Curse, Curse to SotSB and CoK to Death Knights copy the HP bytes and recount nothing, so the
  kept values are right. CoK's drain counter is not carried into Death Knights' old maximum. The Hillsfar merge sets
  rolled HP := maximum - Constitution bonus, now from the whole maximum (`TransferRules.KeepWideHillsfarHp`, the Characters
  screen and `goldbox-chars`). Test: `Hillsfar_merge_takes_the_rolled_hp_from_the_whole_maximum`.
