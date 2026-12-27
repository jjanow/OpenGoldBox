# Pools of Darkness v1.10: the fight's core

Read from GAME.EXE / GAME.OVR v1.10 (Ghidra project `pod110`, capstone over the retrore export) and confirmed under
emulation (unicorn, `tools/scripts/pod_*_oracle.py`). Units: `tpov_0065` (fight start, arena, placement), `tpov_005f`
(the fight loop, turn, end of round), `tpov_0062` (moves; its AI routines are the AI port's), `tpov_004f` (after
combat). PoD's fight is SotSB's (`docs/re/sotsb-party.md` section 4b-4c) with the differences below; where a routine is
SotSB's instruction for instruction (offsets moved) the port is SotSB's.

## 1. The kit and the records

- `FightKit.Pod` / `GoldBox.Data.Pod.PodFight.Kit` (from the folder's program, or from a module's rules files under
  `pod-1.10`): `Program = Cotab`, `Sotsb = true`, `Pod = true`. SotSB's port runs wherever PoD's routine is SotSB's; a
  PoD variant tests `Fight.Pod` / `CombatMap.Pod` in a `*.Pod.cs` partial.
- Creature record: `CreatureLayout.Pod` (510 bytes, `pod-records.md`). Combat record: far pointer at +0x1E7, **0x16
  bytes** (`tpov_0065:0f66` GetMem(0x16)). PoD has no sweep budget (SotSB +5, set by SotSB's round start from the
  record's sweep level; PoD's round start `tpov_00a1:0000` clears +7 where SotSB clears +8). PoD's raw byte r is our r
  below 5 and our r + 1 from 5 on (`PodCombatRecord`): raw +6 guarding, +8 facing, +0x0D rounds dying, +0x0E / +0x11
  flank count / spread, +0x10 the byte cleared before trigger 8, +0x12 not-party, +0x15 may-cast.
- Program cells: the creature list DS:9CF2 (link +0x1E3), the current creature DS:9CEE, the global area DS:87F8
  (global byte n = VM $n+1), the arena pointer DS:A6E0, slots DS:9EF1 + 4k (x, y, id, size; the count is DS:9EF4),
  slot pointers DS:A583 + 4k, bodies DS:A6A0 + 7k (pointer, x, y, ground; count DS:A6DF), team counts DS:A7CE / A7CF,
  round DS:AE8D, round limit DS:AE8E (15), enemy hit-point percentage DS:AED9, turn order DS:AEF1 + 4k (slot DS:B011),
  RandSeed DS:7DD8. The party's square and facing DS:A9F3 / A9F4 / A9F5; the 3D map DS:A9EA.

## 2. The combat map and the fight start (`tpov_0065`)

Tables (`CombatMapOffsets.Pod110`, found through their readers by `PodProgram.CombatMapAt`, written to
`rules/combatMap.json`): directions DS:3EAC (x) / 3EB5 (y); terrain DS:3EBA (4 bytes: cost, sight, blocking, tile);
icon cells DS:3FC6, **six cells a size** (12 bytes, `tpov_0135:0000`; PoR / Curse / SotSB have four); placement ring
direction DS:090C, ring start DS:091C, arena direction DS:092C, start x / y DS:0930 / 0938, row bands DS:0940; the
outdoor feature class per area kind DS:097C. The terrain table has 67 entries; 70 are carried, entries 67..69 being
icon size 0's row, which the program reads as terrain (the outdoor ground 0x45 is one of them).

Fight start `tpov_0065:1c1e`: round 0, round limit 15, the arena (`:0ead`), the records (`:0f66`), the placement
(`:184c`), the view origin (the first creature's cell − 3), per creature (combat +0x10 = 0, trigger 8), the enemy
hit-point percentage `tpov_00a1:2939` (PoR's formula over hostile creatures whose status is not 9). Then the fight
loop gives every creature trigger 0x18.

- Arena `:0ead`: the global byte 0x21 ($0022) set → the 3D arena `:065f`, else the outdoor arena `:0e34`.
- 3D arena `:065f`: filled with 0x16, then Curse's 13 × 5 squares (walls `:010f` from both sides, floor and west
  wall `:0183`, north band `:0228`, corners `:02a5` / `:047b`), no square features. The corners differ from Curse's in
  two cases: north-west, no north wall and a door face west → 0 when the diagonal is open (Curse 13); north-east, no
  north wall, kN a door face, no east wall and kE open → 7 (Curse 1).
- Outdoor arena `:0e34`: every cell 0x45; feature class DS:097C[15] (DS:821E is set to 15 there and nowhere else);
  the river `:0803` when the global byte 0x32 ($0033) is set (start column 0x22 − 5d4 moved left to (c + 2) mod 7 = 0;
  per row 0..24 the bank 0x34, then 1d20 ≤ fords lays a ford `:073e` (0x3A, 0x3A + 1d2 twice, 0x3D) and resets the
  count, else the water 0x34 + 1d2, 0x37, 0x37, 0x37 + 1d2 and the far bank 0x34; the column moves right); trees `:09a1`
  (Curse's on tile 0x25 with density 5, −3 / −3 / +2 / +5); features `:0cb6` / `:0b38` (score 50 ± the class bits; the
  odds (a, b, c, d, e) per score band; a cell rolls 1d100: ≤ a 0x31 + 1d2, ≤ a + b 0x2C, ≤ a + b + 1 0x2C + 1d5 (the
  program adds 1, not c), ≤ a + b + c + d 0x44, ≤ … + e 0x3D + 1d6).
- Records `:0f66`: per creature the stat recalculation `tpov_00ec:0ebf`, not-party past the party's size (global byte
  0x1F, $0020), facing DS:092C[facing ÷ 2] (+4 mod 8 for a hostile creature), a friendly not-party creature with morale
  0 or above 0x66 gets +0x147 = **the party's size + 0x80** (SotSB: its morale cell $7EC6 + 0x80; PoD reads the party's
  size byte, global byte 0x1F), may-cast 1. The morale's low 7 bits are read in a fight only by the AI's morale test
  `tpov_0062:11e7` (DS:A7E1 = the byte × 2, low byte, against 100 − the creature's HP percentage), so such an NPC's
  morale is 2..16 and fails as soon as it has lost a few hit points. The engine gives 100 + 0x80 instead, Curse's and
  SotSB's encounter value of their morale cell (user s179; original-bugs.md "PoD friendly creatures' morale";
  `FightPlacement.PodNotPartyMorale`, `PodFightStartProgramTests` checks the program's reset and expects the fix).
- Placement `:184c`: the teams counted; rows: the party (in play + 1) ÷ 2, the monsters (in play + 2k − 1) ÷ 2k with k
  the number of sides in SETUPMON's fourth operand DS:AEE8 (bits 0..3 = facings 0, 2, 4, 6; k ≥ 1). The team grids
  `:1687`: distance = the global byte 0x36 ($0037), or 1 when that is 0 and the facing is not the party's own; set up
  again for every new facing (both teams, all squares free again). With a side mask each hostile creature takes the
  next side of the mask (a counter 1, 2, 3, 0, …) and a party-side creature the party's facing; facing (+8) from that.
  The search `:1209` / `:10c1` is SotSB's (walls read unless the game mode DS:880C is 3; the fight sets 5). Placed:
  out of play → size 0, and a party member whose status is not 8 leaves a body (cell 0x1F, PoR's single type; its
  ground by `tpov_0135:14a9`, which for a cell already 0x1F gives the earlier body's ground); status 9 → out of play.
  Not placed: a not-party creature leaves the list (`tpov_0075:3770`(0, 1)), a party member keeps its slot.
- Original bugs (`original-bugs.md`): after a new side facing the grid set-up leaves the placement's team variable
  DS:821C at 1, so a party member placed next is searched in the monsters' grid (fixed: its own team; the oracle test
  runs the program's way); a mask with only bits 4..7 never ends the side search (unreached unless a script gives one;
  counted as no mask); the body routine compares the new, not yet written body entry (stale from an earlier fight).
- Square scan `tpov_0135:0d94` (`CombatMap.ProbePod`): slot, terrain (from 0x17, the highest cost of the footprint's
  cells, 0 off the arena) and the last special square of the set {0x1B, 0x1C, 0x1D} (the clouds: 0x1D Stinking Cloud,
  spell 34; 0x1C Cloudkill, 91; 0x1B Blade Barrier, 101; read from the terrain check `tpov_00e2:0caf`, section 5);
  unlike SotSB's scan a cloud square still counts for the cost.

Confirmed: `tools/scripts/pod_fightstart_oracle.py` runs `tpov_0065:1c1e` whole on 600 made-up fights (3D and
outdoor, side masks, removals, bodies) → `PodFightStartProgramTests` (arena bytes, view origin, slots, bodies, list,
combat records, morale, in-play, hit-point percentage, RandSeed, recalculations, triggers).

## 3. The fight loop (`tpov_005f`)

- `tpov_005f:010e`: game mode DS:880C = 5, `tpov_00a1:4943` (section 6 of pod-combat-ai.md, `PodLeadership`, run by `FightKit.Create`), the start, trigger 0x18 for each creature, then
  rounds while no side is empty: the team count, the round start `tpov_00a1:0000` per creature, the global byte 0x2D
  ($002E) = 0, the turn order `:0707`, the turns, the end of round `:0fdc`; at the end the ageing `:03e1` when DS:9CFE
  is set and the clean-up `:0000`.
- Turn order `:0707`: SotSB's `tpov_0089:0741` instruction for instruction (`FightRules.TurnOrderSotsb`).
- The turns: SotSB's loop, but after every turn the teams are counted and the loop stops when a side is empty or the
  round limit is reached; that stop happens once per fight (a latch [bp−1]), so after the continue question the rounds
  run their turns to the end (`Fight.TurnsPod`). The stop sets the loop's done flag [bp−2], which the end of round
  receives: it stays set unless the question is answered yes (`EndOfRoundPod`'s doneIn). Whether to fight at all is
  judged from the fight start's team counts before the class 0x18 pass.
- Turn `:086f`: SotSB's `tpov_0089:089e` (combat raw +0x0E, +0x11, +6 cleared = our +0x0F, +0x12, +7).
- End of round `:0fdc`: SotSB's, with the cloud call `tpov_00e2:237b(0)` after the clock (`Fight.PodRoundCloudTick`),
  PoD's hit-point percentage and PoD's terrain check `tpov_00e2:0caf` with its two flags (section 5).

Confirmed: `tools/scripts/pod_round_oracle.py` runs `tpov_005f:0707` on 600 made-up lists (ties, 1..0x50
creatures) → `PodRoundProgramTests` (slots and RandSeed). The end of round: section 5. The loop `:010e` as a whole: section 5.

## 4. Moves (`tpov_0062`)

- The AI's step test `:05e2`(var edge, base direction, attempt, creature) (`MonsterAi.CanStepPod`): the direction
  (DS:08E8 + 5 × combat +0x14 + attempt + base) mod 8; PoD's scan; terrain 0 → edge; cost 0xFF → no; need = cost × 3
  diagonally, × 2 otherwise; another creature or need ≥ movement (+5) → no. The scan's special square: 0x1D needs
  movement + 1 unless effect 0x1E or 0x3F, forced to flee (+0x0F) or a bit of 0x18 in record +0x1A5; 0x1C unless
  effect 0x39, bit 0x10 of +0x1A5 or forced to flee; 0x1B unless forced to flee. No saving throw and no level test
  (SotSB's). Record +0x1A5 (SotSB +0x15E) is a creature-kind flag byte from the record file (the monster's record as
  loaded); the program writes it only in Create `tpov_0075:213a` and the SotSB import `tpov_006e:1264` (2, with +0x1A4
  = 2; a sweep of every unit's stores at +0x1A4 / +0x1A5). Its bits as read:
  2 for the hold spells 0x17 / 0x31 and the tests of 0x5E / 0x78 / 0x51 (`tpov_00a1:3e58`), 8 and 0x10 immunity to
  the Stinking Cloud / Cloudkill squares (the terrain check and the step test), 8 for 0x4C / 0x6E; their names not needed (the bits are ported).
- Confirmed: `tools/scripts/pod_step_oracle.py` (the step test with the scan `tpov_0135:0d94` and the slot grid
  `tpov_0135:04f4`, 1000 made-up arenas) → `PodStepProgramTests`.
- Not ported yet (differences found, see LANE-NOTES): the AI's step `:07e7` (SotSB `tpov_0090:08ce`; its class-5 test
  no longer asks for the second class), the menu's Move `tpov_005f:11d4` (SotSB `tpov_0089:1194`; other keys), the
  rest of `tpov_0062` (the AI's, which the AI port takes) and the after-combat unit `tpov_004f`.

## 5. The round (`tpov_00a1:0000`, `tpov_005f:0fdc`)

- Round start `tpov_00a1:0000`(creature) (`PodRoundStart.BeginRound`): raw +0 = 0; the scan `tpov_0135:0d94`(creature,
  8) gives the special square under it; **cast allowed (+1) = 1 only when a byte of +0x1E..+0xAA is neither 0 nor 0x80
  or above (a spell memorised) and no special square of the three is under it** (SotSB: 1 unless a 0x1D square);
  **item use allowed (+2) = 1 only when no special square is under it** (SotSB: always 1); raw +7 (attacked) = 0, +4
  (phase) = 2; attacks left `:0e67` (Curse's `tpov_008d:0dd4` with the program's own min(new, old) once the creature has
  attacked, PoR's fix in the program, confirmed by the oracle's direct calls; `FightRules.RecalcAttacksLeft`, Curse's
  ammunition cap; the ranged tests `tpov_00ec:3280` / `:330e` read the readied pointers +0x1AB, +0x1D7 (arrows: type
  0x1E), +0x1DB (bolts: **type 0x0C or 0x4A**, the stat recalculation `tpov_00ec:0ebf` at `:1024` / `:102e`; the
  engine's `BaseItemTable` has one bolt type, so a PoD table needs both: open for the host wiring)); DS:A7D3 = +0x169, DS:A7E8
  = 0, class 0x12 (`tpov_00e2:04dd`), +0x1F5 = `:0f85`(DS:A7D3); the initiative (Curse's step, mask = **global byte
  0x2D**, cleared by the fight loop after the first round's starts, so surprise holds for round 1 only); no sweep
  budget; the movement `tpov_00ec:12e6` into raw +5.
- Movement `tpov_00ec:12e6` (`PodRoundStart.Movement`): SotSB's `tpov_0151:25ea` (base +0x137; readied body armour by
  weight `:0226`; the weight cap `:03e2` with the strength allowance `:178d`; effects 0x27 ×2, 0x2A ÷2, 0x4A ×2) into
  +0x1FD; on side 0, **+ the global byte 0x1B (signed), a sum below 1 giving 1** (SotSB: no floor); × 2 into DS:A7D4.
- End of round `tpov_005f:0fdc` (`Fight.EndOfRoundPod`): the clock `tpov_00b2:02e7`(1, 1); the cloud handler
  `tpov_00e2:237b`(0); the counter DS:AE8D + 1; the HP percentage `tpov_00a1:2939`; per creature in list order class
  0x13, the terrain check `tpov_00e2:0caf`(creature, 0, 1) (pushed in that order; Ghidra's (1, 0, creature)), status 5 →
  raw +0x0D + 1, above 9 → status 6; the dying check `tpov_00ec:33e6`(0) → the dying line `tpov_00ec:1aac`; the team
  count `tpov_00ec:2a17`; the view `tpov_0135:0a4d`(8, 0xFF, y + 3, x + 3) from the arena's origin; done = 1 when a
  side is empty or the counter reached the limit (otherwise left); with the party side up, the other empty and DS:880E
  = 0 the question `tpov_0108:2254`, the yes key DS:5362 → done = 0.
- Terrain check `tpov_00e2:0caf`(end of round, save, creature) (Curse's `tpov_00e3:0e47`; ported s176 as
  `EffectHandlers.TerrainPod` with both flags, section 6): a creature in play on a special square (the scan,
  direction 8): the view redrawn unless DS:AEF0 shows it; 0x1D Stinking Cloud (DS:A7D5 = 34) only when the first flag
  is 0 (on entering: the step's call; the end of round passes 1): unless +0x13A, effect 0x1F or bit 0x18 of +0x1A5, a
  save `tpov_00e2:12c9`(0, 0): made → effect 0x1E, failed → effect 0x1F, both through `:2039` with 1d4 + 1 (a caster's
  spell is lost under 0x1E); 0x1C Cloudkill (91): unless bit 0x10 of +0x1A5, by the highest level +0x138 (below 5; 5
  with a save at −4; 6 with a save; above: `:1d19` with 1d10, DS:A7D2 = 0x88; outcomes as ported in `EffectHandlers.TerrainPod` (`EffectHandlers.PodTerrain.cs`): 0..4 die, 5 / 6 with a save, else 1d10; not past the
  branches); 0x1B Blade Barrier (101): damage through class 9 (DS:A7D2 = 8, DS:A7D8 = 0xFF), with a save `:12c9`(0, 4)
  only when the second flag is set (the cast `tpov_00bb:2860` passes (0, 1), the menu's Move `tpov_005f:11d4` (0, 0),
  the end of round (1, 0)).

`tools/scripts/pod_fightloop_oracle.py` runs `tpov_005f:010e` whole (the turn order, the team count and the end of round
real; the start, round start, turn, ageing and clean-up trapped; turns that take creatures out of play) on 600 made-up
fights → `PodFightLoopProgramTests` (the call order with the mid-round stops, the latch and the questions, the counter,
the global byte 0x2D, the teams). The ageing `:03e1` runs when DS:9CFE is set, then the clean-up `:0000` and DS:8815 = 1.

- Ageing `tpov_005f:03e1` (`PodAging`, run by `Fight.EndPod` while DS:9CFE is set; `tpov_007c:0eb6` and the clock's year
  carry `tpov_00b2:02a1` set it, the routine clears it): SotSB's pages and witnesses with PoD's test: party members only
  (combat raw +0x12 not 1), status below 6 (signed), the limit a word per race (+0xAD) from DS:08E2 (races 0..7: 0x640,
  0x145, 0x20D, 0x20D, 0xC7, 0x78, 0x708, 0x106): age (+0xB0) above it dies (status 8, `tpov_00e2:0000`), above it − 10
  warns (`tpov_00ec:1b08`, row 10). Two unset locals (original-bugs.md "PoD ageing"). `tools/scripts/pod_aging_oracle.py`,
  800 cases → `PodAgingProgramTests`.
- Clean-up `tpov_005f:0000` (`Fight.EndPod`): the cloud list DS:AE5D freed entry by entry (0x1F bytes, next +4); per
  creature in list order: effect 0x0B on a creature whose status is okay → status 3 (fled) when the other side's count
  DS:A7CF is above 1, else it stays okay; then the dropped effects `tpov_00e2:15a0` (PoD's list DS:0C6E: 3, 6, 0x0B,
  0x15, 0x17, 0x1B, 0x1E, 0x1F, 0x23, 0x34, 0x35, 0x4D, 0x6A, 0x6B, 0x6F, 0x76, the first of each; then 0x4D with NPC
  byte 0xB3 → side 0, reached only with a second 0x4D since 0x4D is in the list; `EffectHandlers.RemoveEffectsHp0`).
  The arena (0x4E9 bytes) freed, the lists DS:AEE0 / DS:9DC0 reset, art slots 13..34 freed (`tpov_013e:0101`), DS:AB3E
  restored. `tools/scripts/pod_cleanup_oracle.py`, 600 cases → `PodFightEndProgramTests`.

Confirmed: `tools/scripts/pod_roundstart_oracle.py` runs `tpov_00a1:0000` whole (with `:0e67`, `:0f85`, `tpov_00ec:12e6`,
`:1560`, `:3280`, `:330e`, `:0226`, `:03e2`, `:178d` real; the scan, the class dispatch and the effect test trapped) on
800 made-up creatures → `PodRoundStartProgramTests` (combat record, +0x1F4 / +0x1F5 / +0x1FD, DS:A7D3, RandSeed).
`tools/scripts/pod_endround_oracle.py` runs `tpov_005f:0fdc` whole (`:2939`, `:33e6`, `:2a17` real; the rest trapped and
logged) on 700 made-up lists → `PodEndOfRoundProgramTests` (the call order with the cloud call and the terrain flags,
statuses, combat records, counter, HP percentage, teams, done).

## 6. The attack rows (`tpov_00a1:019c`..`:1c3e`)

Read in s176 (lanes C2, C4). Ported: `Fight.PodAttack.cs`, `FightMoves.Pod.cs`, `EffectHandlers.PodTerrain.cs`; each
pinned by `tools/scripts/pod_attack_oracle.py MODE` (private fixtures `pod/program-v1.10/attack-MODE.json`,
`PodAttackProgramTests`) unless said otherwise. Argument lists below are in Pascal order.

- Direction `tpov_00ec:36c5`(from, to) (squares `tpov_0135:0ca2` / `:0cca`): SotSB's `tpov_0151:38c8` test for test
  (`CombatMap.DirectionTowardSotsb`; mode `direction`, every pair of offsets -12..12 around six origins, 3750 equal);
  `Fight.PodDirection` runs SotSB's port. The loop has no bound (a pair matching none of the eight tests would hang);
  every pair matches one.
- Note `:182a`(attacker, defender): SotSB's `:1638` (`Fight.NoteAttackPod`): the defender's +0x0E + 1, its +0x11 = (+0x11
  + the angle from its facing +8 to the attacker, folded to 0..4) mod 8 (mode `note`, 400). A facing above 7 makes the
  `cwd / div` overflow (a divide error in DOS): facings are 0..7 in play.
- Damage `:019c`(attacker, defender, phase) (lane C2, `pod_damage_oracle.py`): DS:A7D6 = the dice count, DS:A7D8 is a
  **word**: dice `tpov_00e2:13bf` + the signed bonus, below 0 → 0; classes 4 (attacker) and 5 (defender); a backstab
  (`:2720`, `Fight.IsBackstabPod`, PoD's direction and distance) multiplies by ((thief level − 1) >> 2) + 2, at most 5;
  DS:A7D2 = 0. `WeaponDamagePod` returns the word; the engine's `FightState.PendingDamage` keeps its low byte (open).
- Attack roll `tpov_00e2:11c2`(attacker, defender, defense) (`Fight.AttackRollPod`; mode `roll`, 800): invisibility
  leaves the attacker (`:1568`); DS:A7DE = 1d20; 1 or less misses with DS:A7E9 untouched; DS:A7E9 = roll above 16; 20 →
  100; class 10 (attacker), 0x10 (defender); the modifier: party side the global byte +0x2E adjusted by the difficulty
  +0x26 (1: +2, 2: +1, 4: −1, 5: −2), else the global byte +0; a hit when roll ≥ 0 and defense ≤ roll + THAC0 +0x1F1 +
  modifier (16-bit sums); DS:A7E9 stays set only on a hit. The spells' touch roll is the same routine.
- Range penalty `:1c3e`(attacker, defender, var defense) (`Fight.RangePenaltyPod`; run inside mode `attacks`): SotSB's
  `:1a82`: d = `tpov_00ec:2c22`(attacker, defender); band = (range DS:94E2 + 16 × type − 1) div 3 with a ranged weapon
  (`tpov_00ec:3280`: +0x1AB not nil and its range above 1), else d; d − band above 0 (signed bytes): d −= band, defense
  + 2; again: + 3.
- Attacks `:1403`(attacker, defender, from behind, var done, ammo) (`Fight.RollAttacksPod`; mode `attacks`, 600 with
  every callee logged): SotSB's `:11dd` with these differences: the miss sound only without ammunition; no rule for a
  readied weapon of type 0x42; the hit takes the damage word and the attacker's trigger phase + 1 runs when it is
  above 0 (signed); the roll `:11c2`; a helpless defender's damage HP + 5 is a word (no wrap); no sweep budget; done →
  `tpov_00ec:2cf6`. The large weapon reads the readied pointer +0x1AB and the row DS:94D6 + 16 × type (dice +2, sides
  +3, bonus − the small bonus +0xB + the large +4). The helpless branch steps the phase down with no floor (phase 0
  reads +0x1F3): the attack calls the attacks only with attacks left, so the floor the port keeps never acts.
- Hit `:0321`(attacker, defender, manner, damage, shown, hit) (`Fight.HitPod`; mode `hit`, 600): SotSB's `:02d5`
  (the decompiler loses this routine: read in the disassembly) with the damage and the shown number words; the damage
  `tpov_00ec:2851` (`Fight.InflictDamagePod`) takes the word (over = damage − HP: above 9 dead, else dying with over in
  combat +0x0D; nothing left unconscious; an animated creature with nothing left dead); damage above 0 clears cast
  allowed (+1) and a spell being cast is lost (`tpov_00ec:186d`, actions end `:2cf6`); a defender out of play: the drop
  list `tpov_00e2:15a0` (`Fight.PodDropEffects`), **then the class 0x0D effects on it** (SotSB runs none), then, still
  out of play and of status other than 0x0A, the map removal `tpov_0135:0f14` (`CombatMap.Downed`, which on a PoD map runs PoD's own
  `PodCombatSquares.Down`, compared with the program by `PodCombatViewProgramTests` kind "down", s215). The kind byte +0x1A5 bit 8 skips two message lines; the shown number is printed as a
  byte (`tpov_00ec:142f`): the engine's message shows the low byte capped at 255 (display, open).
- Attack `:18b9`(attacker, defender, from behind, ammo, var done) (`Fight.MakeAttackPod`; mode `attack`, 600): SotSB's
  `:16c7` step for step (the round limit DS:AE8E = round + 15, the facings, the panel `tpov_00ec:0c95`, Delay(100),
  the missiles `:27fa` (the readied weapon +0x1AB read with no nil test, types 0x1C / 0x1D), the attacks `:1403` when
  +0x1F4 or +0x1F5, the ammunition count less DS:AED7, a thrown weapon's copy (0x3F bytes, +0x34 = 0) into the
  treasure list DS:A7CA after the last thrown DS:9CFA, the item leaving `tpov_00ec:18ef`, the recalculation
  `tpov_00ec:0ebf`); the throwable test `tpov_00ec:32c3` = ranged and flags 0x14 (SotSB also takes type 0x43); done →
  done = `tpov_00ec:2cf6`. **Original bug, fixed**: the defender's turn stores direction + 4 and leaves the direction
  to the redraw `tpov_0135:0baf`, which runs only in view (`tpov_0135:0805`): out of view it faced away
  (original-bugs.md "PoD attack, a defender out of view faces away").
- Guards `:067f`(mover) and the move `:076d`(mover, direction): SotSB's `:060e` / `:06f7` instruction for instruction
  but for PoD's record and data offsets (normalised disassembly compared, s176); PoD runs SotSB's ports
  (`FightMoves.GuardsAttack`, `MoveOneCotab`). No oracle of their own (the normalised comparison stands).
- Free attacks `:0979`(mover, direction) (`FightMoves.FreeAttacksPod`; mode `free`, 600): SotSB's `:0902` with PoD's
  count `tpov_00ec:2a6f`(mover, 1, 0) and target test `:0fae`(attacker, mover, 0) (lane D's `PodAim`), **an adjacent
  enemy carrying effect 0x1B left out** (`tpov_00ec:27c1`, after the helpless and the forced-to-flee +0x0F tests), the
  weapon tests `:3280` / `:32c3`; f from facing + 6 to + 10, the cone `tpov_0130:0549`(f mod 8); the attack from
  behind with no ammunition, the target +9 put back, the panel.
- Flee `:0daa`(creature) (`FightMoves.FleePod`; mode `flee`, 600): SotSB's `:0d3b` with PoD's count (range 0xFF), the
  movement `tpov_00ec:12e6` shifted right (unsigned) and the fastest enemy `:29d4`; away → `tpov_00e2:149c`(c, 3,
  text) (fled); else the message `tpov_00ec:1aac`; the actions end; **the routine returns 1 either way**.
- Turn undead `:10d8`(cleric) with its target `:1329`(creature, var limit, var target) (`PodTurnUndead`; mode `turn`,
  800; the AI's "heal" of pod-combat-ai.md is this: Curse's `tpov_005a:024b` turns undead): the target is the enemy
  (`tpov_00ec:2a6f`(c, 0xFF, 0)) not turned (combat +0x0F) whose row +0x13A (signed) is above 0, the **highest** at or
  below the limit (Curse: the lowest), the limit := its row; the turning: line, try count +0x10 + 1, limit 13, left 6,
  roll 1d20 first; L = the cleric level (`tpov_0102:1276` class 0) or the paladin level (class 3) − 2 when higher,
  above 8 → 9 (below 14) or 10, less the global byte +0x0E (0 when that is above L); per target v = DS:09FB + row × 11
  + L (signed); the count drawn at the first target (v below 0: 1d6 + 6, else 1d12); roll ≥ |v|: shown, v above 0 →
  it flees (`tpov_00e2:149c`, status 3), else destroyed (off the map, status 8, out of play), left / count as Curse's;
  **roll below |v|: the limit − 1 and the search goes on** (Curse stops); nothing affected → the line; teams counted,
  DS:AEDB = the end of actions. Wired to the menu's Turn (`tpov_005f:0b14`) and the AI (`tpov_0062:02b4` / `:02c7`,
  `PodKitAiCalls.HealTarget` / `Heal`); the table comes from the program's DS or, in a kit built from a module, `rules/turnUndead.json` (s185).
- Move `tpov_005f:11d4`(creature, var done) (read whole, no oracle): SotSB's `tpov_0089:1194` loop (until Return,
  Escape or done; Escape `:111a` undoes, below), with PoD's square scan, the flee question and `:0daa`, the cost DS:3EBA + 4 ×
  terrain × 3 (diagonal) or × 2 (0xFF stays 0xFF), above the movement → the message; else the free attacks `:0979`,
  out of play → done = `:2cf6`; else the move `:076d` while the movement is not 0, out of play → done; the terrain
  check (0, 0); helpless or out of play → done; at the end a movement below 2 → 0. A creature in the way: `:1530` (a
  ranged weapon not throwable refuses; the ally check `tpov_00a1:2a57`, `Fight.PodCanAttack`; the target +9, the note
  and the attack `:18b9`). The engine runs SotSB's `FightMenu.MoveCotab` with these PoD routines.
- Turn menu `tpov_005f:09c4`(creature) (s184, `FightMenu.PodRun`, FightMenu.Pod.cs; `Fight.Pod` takes it before
  SotSB's): out of play (+0x1EE = 0) → the actions end (`tpov_00ec:2cf6`, combat +3, +0, +6, +5 = 0, answers 1). A spell
  begun earlier (combat +0): +0 cleared, cast now `tpov_00bb:121c`(spell, 0, 1, var done), the actions end. Else until
  done: DS:AAE5 = 1, the menu line `:0de4`, then one word or key:
  - The line `:0de4` (no Done menu: SotSB's Done words are on the line itself, DS:2F8C "Move Aim Use Cast Turn Guard
    Quick@Delay Bandage View Speed End", codes 0..0x0B, the '@' starts row 2). Offered (each `tpov_0108:00ab`): Move when
    combat +5 > 0; Aim; Use when the item count +0x1A6 > 0; Cast when a byte of +0x1E .. +0xAA (slots 0..0x8C) is not 0
    in its low seven bits, may cast +1 ≠ 0 and the global byte 1 = 0; Turn when (`tpov_0102:1276`(c, 0) > 0 or (c, 3) >
    2) and combat +0x10 < DS:C592 (unsigned); Guard when no ranged weapon (`tpov_00ec:3280`) or a throwing one
    (`:32c3`); Quick, Delay; Bandage when `tpov_00ec:33e6`(0); View, Speed, End. The menu routine `tpov_0108:1009`(CS:0DC3
    "", DS:2F8C, 1, 0) is read until it answers a word (< 0x0C, not extended) or an extended key of CS:0DC4 {0x10,
    0x13, 0x1E, 0x20, 0x2D, 0x32} (another extended key reads as 0xFF: read again); then root:1637(0, 0x17, 0x27, 0x18).
  - Words: Move `:11d4`; Aim `tpov_00a1:3713`(c, 0xFF, 1, 0, 1, var done, var target); Use DS:AAE5 = 2,
    `tpov_00aa:1067`, the attacks left `tpov_00a1:0e67`, `tpov_00ec:324c` when not done; Cast `tpov_00a1:24cd`(0, 0);
    Turn: its test again, then `tpov_00a1:10d8` and the actions end (no effect when the test fails); Guard
    `tpov_00ec:2d45`; Quick: `:16bd`, `tpov_0108:167d`, root:6a11, root:76ac(200), done, the AI `tpov_0062:000f`; Delay
    (inline): initiative 1, from slot DS:B011 each later creature of the order DS:AEED + 4k moves up one (the walk
    DS:B16D stops at the first nil or slot 0x48), the creature into the slot it ends on, DS:B011 − 1, done
    (`FightMenu.PodDelayOrder`); Bandage `tpov_00ec:33e6`(1), then the actions end (its answer is overwritten); View
    `tpov_00aa:0c9d`, then as Use; Speed `:15d0`; End: the actions end.
  - Extended: 0x20 (Alt-D, or keypad 5 through DS:5364; plain space is read again) every creature of DS:9CF2 with NPC
    byte +0x147 < 0x80 gets +0x1F0 = 0; Alt-M DS:AEDA toggled, the line DS:21F3 (on) / DS:221C (off); Alt-Q / Alt-A
    DS:B011 − 1, initiative 0x14, `:16bd` on every creature of DS:9CF2, `tpov_0108:167d`, root:76ac(200), done; Alt-X
    `tpov_00a1:3d7e`: true → `tpov_0135:141f`(c, 3, 0), done; false → the line CS:09B2; Alt-R nothing.
  - Not done: `tpov_0135:141f`(c, 2, 1), DS:AEEF = 1, `tpov_00ec:0c95`(c), the menu again.
  - DS:C592 is LOADMON's count of records with byte 0x13A (`EclVm.PodC592`). Its only writers (a byte scan of
    GAME.OVR for the operand; Ghidra's xrefs miss LOADMON, whose code is not analysed): LOADMON's `inc byte [C592]`
    (OVR 0x6C2) and CLRMON `tpov_00ec:3e0e`'s `mov byte [C592], 0`; no root code touches it, the terrain fighters
    `tpov_0055:1740` do not count. Readers: the menu (`:0de4` at `:0eb7`, `:09c4` at `:0b08`) and the AI's heal step
    `tpov_0062:024f`. The host copies the VM's count into `Fight.PodC592` (s185), which both read: Turn is offered
    against loaded undead (byte 0x13A, the undead type row 1..13 of the turning table, 0 = not undead; settled s214:
    its readers are LOADMON `tpov_0040:0474`, Turn `tpov_00a1:11e0` / `:13a2`-`:13ca` and the Stinking Cloud skip
    `tpov_00e2:0d4b`, no code writes it, and shipped MON1CHA sets it only on the undead: skeleton 1, Cadorna 2,
    skeletal animal 4, wight and giant skeleton 5, giant zombie 6, wraith 7, spectre and Brimwulf 9, vampire 10,
    the three vampire classes 11, lich 12, death tyrant 13; the other 107 records 0).
  - The Client (s185): Alt-D, the digit '5' (DS:5364 with the keypad flag, `FightMenu.PodMenuRead`), the pad's
    right-stick press and MANUAL (mouse) give the extended 0x20. Since s248 the shell also sends this command on
    the MANUAL binding (default Space) at the turn menu in Pools and Dark Queen. The program ignores plain Space here.
    During an AI turn the key check also tests status (1 stays on Quick). The words are
    DS:2F8C's (`PodCombat.Menu` in the text catalogue) in the menu routine's two rows (`tpov_0108:025a`): the offered
    words up to Quick (the '@') on row 23, the rest on row 24, whole, from column 0, the lit word ink 0 on 15, capitals
    15, the rest 10; Up / Down ('2' / '8') take the lit word to the other row (`tpov_0108:0d75`). The pad / mouse Alt
    keys (ours) sit in the panel from row 17. Xvfb (save `dragons`, Dominic's turn) vs DOSBox-X `dragons_fight`: the
    80 cells of rows 23 and 24 equal (blank / inverse / white / green per cell; glyph pixels differ: the Client's font).
- Speed `:15d0`: until Exit, the speed line (text at DS:29F3 with the number, `tpov_00ec:142f`(global byte 0x11)) with Faster (offered when
  > 0) −1, Slower (< 9) +1, Exit (DS:2F11; `tpov_0108:1009`("", words, 0, 0)). The extended flag DS:AAE6 is not read: AL alone is
  compared with 2 (`:15db`, the loop), 0 (`:169c`) and 1 (`:16aa`). The routine does return extended answers here
  (keypad flag 0: an extended key's scan code, Escape 0x1B): Escape and the cursor keys are no word and the menu is
  read again (the Client offers no Escape there). Only a BIOS key 0 with scan code 0..2 (Ctrl-Break's 0x0000) would
  count as Faster / Slower / Exit; whether the key read root:6887 passes one is not read (machine artifact, s193).
- Make quick `:16bd`(creature): +0x1F0 = 1; a target (combat +9) on the creature's own side (+0x1EF) is forgotten.
  PoR's 0xAA32 with PoD's offsets (`FightMenu.MakeQuick`).
- Undo `:111a` (nested in the Move, reads its frame): combat +5 = the movement at the Move's start, the icon off
  (`tpov_0135:0d1a` / `:067c`), put back `tpov_0135:122b`(c, x, y, 0) on the start square, done = it could not, the
  view `tpov_0135:0a4d`(x, y, 0, 8), combat +8 = the facing at the start, the step key [bp−7] = 8 (`FightMenu.UndoMove`).
- Confirmed: `tools/scripts/pod_fight_menu_oracle.py` runs `:09c4` whole (`:0de4`, `:15d0`, `:16bd` real, every other
  routine trapped) on 900 made-up turns and `:111a` on 225 frames → `PodFightMenuProgramTests` (log, combat records,
  targets, quick bytes, turn order, DS:B011 / AEDA / AEEF / AAE5, global bytes 1 and 0x11).
- After the fight, unit
  `tpov_004f` (bundle, share, award, results, summary, loot, removal, step `:145f`): ported, see pod-after-combat.md.
- Terrain check `tpov_00e2:0caf`(creature, save, end of round) (`EffectHandlers.TerrainPod`; mode `terrain`, 1000): see
  section 5; read whole: Stinking Cloud's coughing lasts 1d4 + 1 (SotSB: 1) and a caster under it (made save, 0x1E on
  it, combat +0 set) loses its spell; no caster swap (DS:9CEE saved and put back unchanged); Cloudkill: level 0..4
  (unsigned) dies, 5 / 6 a save (modifier −4 / 0), 7 and up DS:A7D2 = 0x88 and 1d10 non-weapon damage
  (`tpov_00e2:1d19`); Blade Barrier: DS:A7D5 = 101, DS:A7D2 = 8, DS:A7D8 = 0xFF, class 9, then (in play, DS:A7D8 not 0,
  no save asked or a failed save type 4) "cut by knives" and 8d8 non-weapon damage. Callers: the end of round (1, 0),
  the menu's Move and the AI's step `tpov_0062:0bca` (0, 0), the cloud cast `tpov_00bb:2860` (0, 1).
- Wiring (s176, C4): a PoD fight's `MakeAttack` runs `MakeAttackPod`; the note, the free attacks, the flee and the
  terrain check take the PoD routines; the AI's step calls the free attacks (`PodKitAiCalls.Move`), the move
  (`AfterMove`), the flee and the terrain separately as `tpov_0062:07e7` does; the kit's stat recalculation is PoD's
  `tpov_00ec:0ebf` (`PodRecalc.Stat` with the global byte 0x1B) when the kit comes from the program (the rules files
  lack its tables: open); the item table has the second bolt type 0x4A (`BaseItemTable.WithPodTypes`); the age flag
  DS:9CFE is the game's cell `EclMemory.SotsbAgeChanged`, set by the clock's year carry `tpov_00b2:02a1`
  (`PodExplore.AdvanceClock`), the camp's rest carry (`PodCampRest.YearCarried`) and the Haste handler 0x27
  (`tpov_007c:0eb6`, carried out of `EffectHandlers.PodRun`), so the fight end's ageing runs (`PodAttackWiringTests`).

## 7. Hosting: a scripted fight on the host and the Client (s176, lane X)

- **LOADMON's loader** PoD `tpov_0055:0367(var effects, var items, var record, id)`: GetMem(0x1FE) for the record, then
  the record loader PoD `tpov_006e:1aa3(record, 0, id)` (flag 0: items from GetMem, not the item pool; lane R2's
  `PodNpcLoader.Load(..., pool: false)`), and the list heads +0x1A7 / +0x143 handed back. The record loader: MON1CHA
  block `id` (the "1" is a constant; a missing block shows the program's load error and halts), 0x1FE bytes, the
  pointers 0x1A7, 0x143, 0x1E3, 0x1E7 zeroed, DS:94D4 := 1; MON1SPC as 9-byte effects (link +5 zeroed), MON1ITM as
  17-byte file records at item +0x2E of 0x3F-byte items (link +0x2A, byte +0x29 zeroed; the item's bytes 0..0x28 are
  GetMem residue, rule (b): zero); DS:94D4 := 0, the key flush; +0x17B := the sum of DS:6DB2[k] for the classes k =
  0..6 with a level (+0x151 + k) above 0. Confirmed: `pod_monster_loader_oracle.py`, 400 cases (20 halts)
  (`PodMonsterLoaderProgramTests`). The host: `PodGame.LoadMonster` (the CPIC picture noted per icon slot for the
  drawing, `PodGame.CombatPictures`).
- **The fight hook** (`PodHostScreens.Fight`, COMBAT's fight branch PoD `tpov_0040:11fd` → `tpov_005f:010e`): the kit's
  fight from the VM's start area with the Client's chooser when there is one (`PodHostScreens.Chooser`; headless every
  creature acts through PoD's AI `tpov_0062`: the kit's controller now takes `MonsterAi.Act`, so PoD's turn runs, not
  SotSB's), then the rounds (`RunFight`, default `Fight.Run`). The fight's effect engine gets DS:880C = 5 (the
  handlers' in-fight tests), the creature list, items, the spell table, lane R's recalculations and the game's seams.
- **Before the fight** COMBAT's fight branch runs PoD `tpov_0055:03d7` (ported, `PodHostScreens.FreeAhead`: free squares
  ahead of the party, at most 2, by the wall test `tpov_012a:05b9`; outdoors 2 and global byte 0x37 := 2; global byte
  0x36, the placement's distance, lowered to it). COMBAT's terrain fighters PoD `tpov_0055:1740` are ported
  (`PodFightSetUp`, run by the VM's COMBAT, pod-explore.md section 13): the gate fight gets 10 great basilisks, status
  9. The placement `tpov_0065:184c` places a status 9 creature and takes it out of play with size 0 (section 2), so its
  square stays free and the next one takes it too: the basilisks stand out of play three or four to a square ((37, 19)
  ×4, (22, 6) ×3, (30, 9) ×3) and are not drawn. That is the program's way: in the fight start oracle's 600 cases
  (`PodFightStartProgramTests`) 97 status 9 creatures entering in play are placed, all left with size 0, and 28 of their
  squares taken again by a later creature; pinned by
  `PodFightHostingTests.Dragons_save_starts_the_gate_fight_with_loadmons_monsters` (s183). Later in the fight (a scan of every
  overlay unit for `cmp [rec+0x1ED], 9`, s215) status 9 is a fighter held off the map: placement leaves it out of play
  (`tpov_0065:1b33`), the enemies' hit-point share DS:AED9 skips it (`tpov_00a1:296c`, `Fight.UpdateHostileHpPercentPod`),
  the after-combat share skips it (`tpov_004f:02a3`, `PodAfterCombat.Share`), and only spell 126 (`tpov_00bb:62b4`,
  `:6300` / `:633d` / `:64ca`, `FightSpells.Pod62b4`) brings up to two of them in; `tpov_0055:1794` is the one writer. Not ported (presentation, not chased: s193): PoD `tpov_0111:096e` (the sprites freed); after the fight,
  outdoors, PoD `tpov_0111:0b1c`(DS:7D08[global byte 0x39]).
- **The combat record view** (`PodEffects.CombatOf`, record +0x1E7): `EffectHandlers.UsePodCombatView` (the host's
  choice) gives the handlers PoD's 0x16 raw bytes of the fight's `CombatRecord` (raw r at our `ToModel(r)`, the far
  pointer +9 = `Other`); one view per handler run, shared by nested calls; at the outermost end only the bytes and the
  target the handlers changed go back (what the fight did meanwhile, e.g. a downing, stays). The distance call
  PoD `tpov_00ec:2c22` runs lane D3's `CombatMap.DistancePod`.
- **Downed and place on a PoD map**: `CombatMap.Downed` / `TryPlace` run PoD `tpov_0135:0f14` / `:122b` (lane D3's
  `PodCombatScreen.Down` / `Place`) on a PoD map: a downed member leaves 0x1F (0x1E for status 7), never SotSB's 0x1C,
  which PoD reads as Cloudkill (`PodFightHostingTests`).
- **DOSBox-X** (`dragons` save, frame `dragons_fight`, Dominic's turn): the map window drawn by the Client's
  `PodCombatDrawer` equals the original cell for cell (ground DUNGCOM 1, the allies' and monsters' CPIC icons and
  squares, the members' icons as PoD `tpov_006e:07ff(1)` builds them: head merged into body and recoloured by root
  `3051`, `PodMemberIcon`, pod-art.md section 10; s183; Dominic's cell over the cursor box since s184) at the original's
  view origin, but for one ally: the original's placement bug (the team variable left 1 after a new
  facing, original-bugs.md) puts the seventh Phlanarian at (26, 12); the fixed placement keeps it with its team at
  (31, 13) (both shown in `PodFightHostingTests.Gate_fight_placement_with_the_team_bug_kept_matches_dosbox`). The boot
  draws its own seed, so the initiative order, the records' rolled parts and the rounds were not compared.
- **The Client** (`PodCombatClient`): the shared combat screen (SotSB's path) with the menu answered by keyboard, mouse
  and pad (checked on Xvfb: Done / Guard by each), the map window drawn by `PodCombatDrawer` (PoD `tpov_013e:04b3`'s
  rules: CPIC by the icon slot, pose + 0x80 attacking, mirrored for a facing of 4 or more, see-through 8; members by
  `tpov_006e:07ff(1)`: CHEAD merged into CBODY, "T" for icon size 2, recoloured by root `3051`); the fight's texts and item words from the module. Not PoD's (presentation, s193): the frame
  and panel (PoR's / SotSB's chrome), the two-line menu of PoD's `tpov_005f` (SotSB's menu runs), the weapon line
  (SotSB's readied slot; PoD's `tpov_00ec:0ebf` slots differ), item naming PoD `tpov_00ec:0484`,
  the palette order of the CPIC loads (the last slot's CPIC colours stand for all).
- **The cursor box** (s184): `tpov_0135:02ac` (`PodCombatScreen.DrawCursor`, oracle-checked) puts icon 0x1C over each
  cell of the cursor's size (arena +5) while arena +4 is set, under the creature's icon. The fight start
  `tpov_0065:1c1e` loads COMSPR i into icon slot i + 0x0D (i = 0..0x15; the only other load of slot 0x1C is the icon
  editor `tpov_0075:3d36`), so the box is COMSPR 15 (24 × 24, colours 64..95: white top and left, black right and
  bottom, grey fill), see-through 8. The Client's `PodCombatDrawer` draws it at `CombatView.Cursor` (the shared
  screen's turn-start cursor). Arena +4 (s185, the program scanned for `les di,[A6E0]` + a store to +4): the panel
  `tpov_0135:141f`(creature, margin, cursor) sets it to its cursor argument, +5 to the creature's slot size, steps the
  view (`:0a4d`(8, margin, y, x), which draws the box while +4 is set), then sets +4 = 0 and +5 = 1: the box stays on
  the screen as pixels until the cell is redrawn. Its callers: the turn menu `tpov_005f:09c4` (creature, 2, 1) (the
  Gods word (creature, 3, 0)), the AI's (creature, 3, 1) (`PodAimHostBase.Panel`). The aim routines `tpov_00a1:2ca5`,
  `:2de8`, `:310d`, `:3713` set and clear it around the target cursor; one more store of 0 at image offset 0x299E2
  (code Ghidra has not analysed). `PodMenuCalls.Panel` (the turn menu's) is still a no-op on the host, so the arena's
  view origin does not follow the turns there (presentation, s193) (lane E notes s185); the gate fight's frame now equals
  DOSBox-X in Dominic's cell (`PodCombatDrawerTests`).
- **After the fight** (s184): the fight's stills load their colours into the DAC (DS:CF1E's), never into the 3D
  screen's DS:D21E; COMBAT `tpov_0040:11fd` sets DS:D91E (`:121b`), so the first redraw puts 32..179 back
  (`PodClientView.LoadColours` sets `ViewColoursDue`). Before, the 3D view came back in the fight's colours (s183).
- **Headless** (s215 lane A2; save `dragons`, seed 1) the gate fight no longer reaches the idle rule: both sides attack
  from round 0 and it ends in round 6 with the hostile side out (TeamCount[1] = 0), most black mages and white dragons
  fled (status 3) at full or part HP, the rest dead; Guy, Clarissa, Paine and three Phlanarian warriors stand. The
  flight is the program's morale `tpov_0062:11e7` (pod-combat-ai.md section 16, re-read in pod110 s215: the port
  `PodAi.CheckMorale` matches it line for line): the hostiles' MON1 records carry +0x147 = 0x80 (LOADMON's loader
  `tpov_0055:0367`, confirmed by PodMonsterLoaderProgramTests), so DS:A7E1 = 0 and the first test always falls
  through; the second needs the hostile side's HP % DS:AED9 not below 100 − global byte 0x1A, and that byte is 0 in
  the save and in the DOSBox-X trace `trace_fight_gate_dragons` (its G0001 row), so once any hostile is hurt each
  hostile whose own move / 2 is not below the fastest enemy's move is set fleeing (and runs, `tpov_00a1:0daa`), a
  slower one with Int above 5 surrenders. The earlier idle-limit end (two
  members standing, lane A s215) is not reproduced on main 0f074f5f; the AI's stand-ins it suspected are all wired
  (pod-combat-ai.md section 21). No DOSBox-X play-out of the fight to its end exists (the trace stops at COMBAT).
