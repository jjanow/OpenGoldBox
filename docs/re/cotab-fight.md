# Curse of the Azure Bonds: the fight (DOS v1.3)

Curse's fight loop (`tpov_0057`) and fight start with the arena (`tpov_005d`) against Pool of Radiance's (GAME.OVR
0x9807–0xAA81 and 0xC5D1–0xE55E; `combat-format.md`, `combat-map.md`). Read in the `cotab13` and `por13` Ghidra
projects (session 101); the arena builders and the turn menu confirmed under emulation. Core runs a fight as Curse's with
`FightProgram.Cotab` (`Fight.Program`, set by Curse's kit `CotabFight.Kit`); everything not listed here as Curse's
runs PoR's routines on the Curse record (see "Not ported"; which of those differ in Curse is the routine ledger's
work, PLAN step 1 G6).

Both the turn menu ("The turn menu") and the monster AI ("The monster AI") are ported; what each still calls as
PoR's port is listed under it. The game host builds Curse's fight since s101 (see "In the host").

## The fight, top level (`tpov_0057:0100`, PoR 0x9881)

As PoR's: DS:4FD3 (game mode) = 5, the fight start, then rounds until a side is empty. Two additions:

- DS:4FE2 = 0 at the start (`tpov_005d:1c3b`'s first store) and 1 after the clean-up. Its only reader is the text
  printer `root:50ae`, which waits (game speed × 3) after each character while it is set: text in a fight prints
  without the per-character delay. Display only.
- DS:72BC = 0x8D in the fight, 0xC2 after it (PoR 0x68 / 0x96 at DS:6B86): display.

## The round, the turn, the end of round

- **Start of round** (`tpov_008d:0000`, PoR 0x127FB; read s130): PoR's steps with Curse's offsets (in play +0x196,
  hostile +0x197, combat record +0x18D); initiative = `tpov_00ed:11fd` (PoR START 0x1D08's table on Dex +0x17, read) + 1d6 (`tpov_00e3:1381`),
  at least 1, − 6 when (hostile + 1) AND the surprise mask has a bit set, outside 0–20 → 0. The mask is the word
  **[DS:4FB6] + 0x596 = VM $7ECB** (PoR $6DCB), read straight from the area; the loop `tpov_0057:0100` sets it to 0
  after every creature's round start. Scripts write it with SAVE (the SURPRISE opcode's result is lost, cotab-ecl.md):
  the demo's script 82 stores 2 (the dragons surprised). The engine: `EncounterHost.ReadCell` / `WriteCell`.
- **Next creature** (`:01bc`): PoR's with the Curse record offsets (links +0x189, combat record pointer +0x18D).
- **Turn** (`:0281`, PoR 0x99FD). As PoR's (combat record +0x0F, +0x12, +7 cleared; trigger 7; initiative 20 → 19;
  current creature), then:
  - a hostile creature (+0x197) sets DS:7600 = 1 only when one of its cells is in view (`tpov_0121:0761`, PoR
    0x30E54); DS:7600 = 1 for the party. Its readers draw (`tpov_0121:0b3f`, `:1356`, the step `tpov_008d:0748`):
    display. Writers (read s131): this turn start; **each AI step** `tpov_005a:09d1` at `:0d03`, by the same rule
    (and 1 whenever DS:75FE is set), right before the step's facing `tpov_0121:0b3f(0, 0, new facing)`, which then
    scrolls the view onto a creature not wholly in view (ScrollView(its square, 3)); the attack `tpov_008d:19db`;
    before a step's free attacks `tpov_008d:0954` (`:0ae5`, DS:75FF too, when one of the creatures it leaves
    attacks); the menu's Cast `tpov_008d:276d` with
    argument 0 (`:27ef`, after the spell's choice, with DS:75FF and `tpov_0121:1356(1, 3, caster)`); the cast
    `tpov_00c2:12e1` in a fight after the target's pick, before the caster's pose (`:14fb`; the AI's cast comes this
    way, `tpov_005a:060b` → `276d`(…, 1, spell)); the start-up's initialisations `tpov_0060:0054` / `:06e5` (called
    from the entry, `:051c` / `:08ae`). The Client:
    `CombatChooser.MapShown` (turn start, `CotabStepFaced`, `AttackStarting`, `Posed`).
    The AI step's store (`:0cd4`–`:0cf6`, once the step is chosen): DS:7600 := 0 when DS:75FE = 0, the creature has
    no cell in view and it is hostile, else 1. DS:75FE is the move / attack pass's "attacking" flag (`tpov_005a:0db1`:
    0 at each pass's top, 1 when it attacks; a pass that steps has it 0: the main loop's call `:1021` runs only when
    DS:75FE = 0). Writers (read s132, the only four, all in `:0db1`): `:0ecc` 0 at each pass's top, `:0fdb` 1 (the
    remembered target in reach), `:10d0` 1 (a picked enemy at distance 1 or targetable), `:1176` the ammunition
    search `tpov_00ed:306c`'s result (a ranged weapon readied, right before the attack). Nothing resets it between
    turns or fights, so a fleeing creature's steps (`:0e6c`, before the pass's store) read what the last pass of any
    creature left: 1 after an attacking pass, 0 after one that searched or stepped. The Client:
    `FightState.CotabAttacking` (per fight; the program's value carried over from an earlier fight is not kept, display
    only), read by `CotabStepFaced` (`CotabReadyingTests`, `CotabFightViewTests`). So an off-view hostile's steps draw nothing until one ends in view; from that
    step on the view follows it. The move line ("MOVE/ATTACK, MOVE LEFT = n") is printed at `:09d1`'s top whatever
    DS:7600 holds, and is a frame of its own in the Client while the map is not shown. DOSBox-X s131 (the forest
    patrol's hippogriff, `cotab-program-tables.md` "Saves in the camps of scripts 80 and 81"): its line counts
    18 → 3 with the view still, then the view jumps onto it as it walks in. The store's place before the facing is
    checked against the step oracle (`CotabAiProgramTests.Ai_step_matches_tpov_005a_09d1`).
  - the stat recalculation is Curse's `tpov_00ed:0c20` (`EclVm.CotabStatRecalc`, passed as `FightKit.Recalculate`);
    DS:75FF = 1 (display), the panel `tpov_00ed:0a2d` (PoR START 0x1583).
  - trigger 0x0F, then **trigger 0x15 when the combat record's byte 0 (spell cast) is 0**, then the AI (record
    +0x198, PoR +0x10F) or the menu.
- **End of round** (`:09b3`, PoR 0xA087): the clock (`tpov_00b6:03fa`), DS:75A7 (round) + 1, the enemy HP
  percentage, per creature trigger 0x13 and `tpov_00e3:0e47(0, creature)` (the terrain, see "The step": with 0 only
  its cloudkill part runs), the dying count (status +0x195), the bandage check `tpov_00ed:335f`, the team count. The fight is
  over when a side is empty **or when DS:75A8 ≤ DS:75A7** (bytes). The continue question is asked when the party side
  is left, the enemy side empty and DS:4FD5 (the demo flag) is 0 (PoR: DS:49F4, never set).
- **The no-attack limit**: DS:75A8 = 15 at the fight start and DS:75A7 + 15 at every attack (the first store of
  `tpov_008d:19db`, PoR's MakeAttack 0x13F41). So a fight in which no attack is made for 15 rounds ends
  (`Fight.CotabIdleRounds`, `FightState.RoundLimit`). After a fight that ended with both sides standing, the
  after-combat step (`cotab-after-combat.md`) counts the party as winners (an okay member), the monsters still okay
  add no experience, coins or items, and every monster leaves the list (the oracle's cases with everyone okay).
- **Clean-up** (`:004b`): frees two cloud lists of 0x1E-byte nodes, DS:7575 (PoR's DS:6DBB, 0x13-byte nodes) and
  DS:7579 (a second area spell's: `tpov_00c2:4f95` builds it, handler 91 `tpov_0064:1ab9` reads it; see "The
  clouds"), and the arena.

## The fight start (`tpov_005d:1c3b`, PoR 0xE402)

As PoR's (cells cleared: DS:75F4 quick magic, DS:75A7 round, DS:6FB9 attack roll, DS:6EAB bodies, the cloud lists,
DS:6528 the thrown item; $7F33 = 0), with these differences:

- DS:75A8 = 15 (above), DS:72AA / 7288 / 728D = 0xFF and one more display buffer cleared (display).
- **The PIC set is freed** (`tpov_0110:0556`: the name "" and the id DS:72A4 = 0xFF), so the next PICTURE loads it again; SotSB
  the same (`tpov_0097:1564` -> `tpov_0178:05ed`). COMBAT (`tpov_003c:17e4`; SotSB `tpov_0050:1a60`) leaves the sprite flag
  DS:8B7F / A4C9 set (PoR's DS:84E3 too): only PICTURE 255 (`tpov_003c:0946`), SPRITEOFF (`:2cce`),
  CALL (`:2faf`) and the start-up (`tpov_0060:04ea`, `:087c`) clear it, not the area loop (s233, every store searched).
- **No clamp of the morale threshold** ($7EC6, zone 1 + 0x58C) to 100: PoR's 0xE48C–0xE4AD has it, Curse's none. The
  creature records (`:10e0`) read it as it stands (`EncounterHost.StartFight`).
- For every creature, **trigger 8 and then trigger 0x16** (PoR: 8 only).
- The arena (`:1030`): the 3D arena while the area word 0x1CC (VM $4BE6, the view flag) is not 0, else the
  wilderness (PoR: DS:49FA = 1).
  The same word picks the ground tiles: DUNGCOM (0x19 tiles at 0) when not 0, else WILDCOM (0x21 tiles at 0), then
  RANDCOM (6 at 0x22) as PoR. Core `PorFight.DungeonArena` (builder and the Client's combat screen; s114: the screen
  had read DS:49FA and drew Curse's outdoor arena with DUNGCOM). DOSBox-X vs Client on save C (s112 recipe; the save
  goes in the game copy's `SAVE\` folder, the program's save path DS:5C0A): both the wilderness ground.
- The continue question (`:09b3`) is the yes/no routine `tpov_0104:11e4(15, 10, 13, text)`: DS:72AE = 2, so it opens
  on No, as PoR's 0x2D9A0; the Client does the same (`CombatPlayer.YesNo`, selected 1). DOSBox-X and the Client
  (s114) both open on No and Return answers No; only the lit entry's look differs (Curse inverse, the Client white).
- Placement (`:1380`, PoR 0xDB48): PoR skips the 3D walls while DS:49FA > 1; Curse skips them while DS:4FD3 = 3,
  but the fight has set DS:4FD3 = 5 before its start, so Curse always reads the walls of the map buffer, outdoors the
  map last loaded. The rest is PoR's (`:1233` takes `tpov_0121:0d04`, the probe with two more out-arguments).
- **The distance** (s122). The team origins (`:17fe`, OVR 0xEF57–0xEFB4; DS:4A1C / 4A1D the two teams' x, 4A1E /
  4A1F their y, 4A22 the party's direction) are PoR's: the party at (0, 0), the monsters at the facing's step
  (DS:2696 / 269F, facing DS:722B) × the distance word, and the distance is the word at **area DS:4FB6 + 0x582 =
  $7EC1** (PoR $6DC1 + 0x1100, as every encounter cell); the list's party size is + 0x67C = $7F3E (OVR 0xE866).
  COMBAT (`tpov_003c:17e4`) calls `tpov_004c:04b4(facing, y, x)` before the fight: outdoors (area word 0x1CC = 0)
  it stores **2** in the cell itself and answers 2; indoors it counts the open squares ahead (`tpov_0116:06a2`, at
  most 2) and COMBAT lowers the cell to that count. So a script that sets no distance fights at 2 outdoors and at
  min(what the cell held, open squares) indoors. The host did this already (`EncounterHost.ViewDistance`, `Combat`),
  but `FightPlacement.PlaceAll` and `InitRecords` read PoR's addresses $6DC1 / $6E3E on Curse's memory: distance 0
  in every Curse fight (the monsters among the party) and the party size 0. Fixed (`EncounterHost.ReadCell`), test
  `CotabFightTests.Placement_reads_curses_distance_cell`. **Seen in DOSBox-X** (save D below, `MACHINE=ega`, 10000
  cycles, a save state at the first menu; DS = START's load segment + 0xABE): DS:4A1C.. = 00 00 00 FE, the cell 2,
  DS:4FD3 = 5, and the slot table DS:66C1 + 4 × slot (x, y, slot, size; PoR DS:5F2B) has the six monsters at
  (17, 2) (16, 2) (18, 2) (16, 1) (15, 1) (17, 1): the Core's placement on the same set-up (save D's script and
  position, 3 + 3 monsters, view flag 0) gives the same six squares; the party's squares (26..30, 13..14) differ
  by one member, the random ground under them being another. Before the fix the Client drew the monsters beside
  the party; now both sides open with only the party in view.

## The arena

Confirmed on 450 cases under unicorn (`tools/scripts/cotab_arena_oracle.py`, private fixture
`cotab/arena-oracle.json`, `CotabArenaProgramTests`): every cell and RandSeed equal.

**3D** (`:08cd`, Core `ArenaBuilder.BuildDungeonCotab`): PoR's 13 × 5 squares, per square the walls to the west,
north, east **and south** (DS:4A27 / 4A26 / 4A28 / 4A29; `:0388` = PoR's 0xC77E), the floor and west wall, the north
band, the north-west corner as PoR's, the north-east corner with one more case (no north wall, the north square's east
wall solid, no east wall, the east square's north wall open: tile 7, PoR 3). Then per square (`:00d3`), with DS:4A2D
= the square's event-plane bit 0x40 (`tpov_0116:07a5`; off the map 0 while the script DS:8B78 is 0 or 10, else
wrapped as the map accessors): the square is a room (DS:4A2E) when it has a solid wall, no door face, and its solid
walls are not only north and south nor only east and west. Spots (2..3, 2..4) of the block on tile 22 of a marked
room roll 1d10 < 6 → terrain 0x1A, and each of its four neighbours (DS:034B / 034F + 1..4: N, E, S, W) on tile 22
rolls 1d10 < 10 → 0x1B (the cell bytes themselves, no + 1). **No rare features** (PoR's 0xC5D1 has no counterpart).

**Wilderness** (`:0fc8`, Core `ArenaBuilder.BuildWildernessCotab`): every cell 23, then the class = DS:0354[kind] with
kind = the byte at offset 0x342 of the area DS:4FB2 points to (VM $4CA1, low byte; the overland scripts 80 / 81 set it
by GETTABLE to 8..31 or 255; 255 never reaches a fight: each location whose kind is 255 jumps back to the vector,
which sets $4CA1 := $4C9B, 0–13, before any COMBAT, s148), and three builders in this order:

- river (`:0a00`): 1d100 ≤ 35 with class bit 0x20, ≤ 75 with 0x10; start column 34 − 5d4 moved left to
  (column + 2) mod 7 = 0; each row 0..24 while the column is under 50: 0x3B + 1d2, the next column 0x3D + 1d2 (under
  49), and on 1d20 = 1 a ford (`:09ac`: 0x40, and 0x41 one row down); no forced ford.
- trees (`:0b0b`): none with bit 0x80; density 10, 5 with bit 2, −2 with 4, +5 with 0x40, +10 with 8 (negative → 1);
  columns 0..49, rows 1..24: tile 22 with tile 22 above rolls 1d100 ≤ density, then 1d100 > density → a tall tree
  (0x1F + 1d5 above, 0x24 + 1d5), else 0x29 + 1d2.
- features (`:0e4a` with `:0ca2`): score 50 (60 with 0x10), +30 with 0x20, +20 with 0x40, −10 with 4, −20 with 2, −50
  with 0x80; every tile-22 cell rolls 1d100 against the score's odds (see `ArenaBuilder.CotabFeatures`): kinds 0x39 +
  1d2, 0x2F + 1d2, 0x2B + 1d4, 0x36 + 1d3, 0x31 + 1d4.

Terrain 64 and 65 (the fords) are real entries in Curse (DS:27A4: move cost 1, tiles 0x20 / 0x21), the bytes PoR's
layout calls icon size 0: `rules/combatMap.json` carries terrain 0..65 under `cotab-1.3`, with the two new tables
`featureSteps` (DS:034C) and `wildernessClasses` (DS:0354, kinds 0..31). The AI step pattern's row 6 attempt 6 (DS:02B8
+ 36) is the ring-direction table's first byte, which `combatMap.json` owns, so the kit reads the program's byte.

## The monster AI (`tpov_005a`, PoR's unit 0x38 GAME.OVR 0xABCF–0xC4E2)

Read in the `cotab13` / `por13` projects (session 102). Core: `MonsterAi` with the Curse branches in
`MonsterAi.Cotab.cs`, taken when `Fight.Program` is `Cotab`; PoR's path is unchanged. Pairs and what differs:

| Curse | PoR | Differs | Core |
|---|---|---|---|
| `:004b` the turn | 0xABCF | the move/attack loop also needs the creature in play (+0x196): a target found and initiative > 0 but out of play → finish the round (`:11f7`) | `Turn` |
| `:024b` turn undead | 0xADC3 | a cleric is a cleric level (+0x109) > 0 **or** the level at the class change (+0xE6) below the old cleric level (+0x111), signed: a dual-classed former cleric past its old level | `IsClericCotab` |
| `:02af` the area test | 0xAE15 | a creature in the area that is not on the enemy side blocks the spell only when the spell's save byte (table +8, DS:37E4) is not 1 **and** it fails a saving throw (`tpov_00e3:12f1`) of the spell's save type (+9, DS:37E5) with modifier +8 (the caster hostile) or −2 (the caster on the party side). Every creature in the list is tested, each throw rolls. PoR: any such creature blocks, no throw | `AreaBlockedCotab` |
| `:03b1` should cast | 0xAEAB | none (table bytes 13–15 at DS:37E9–37EB) | `DecideCast` |
| `:04aa` item use | 0xAFA4 | the no-item cell is $4BE5 (area word 0x1CA; PoR $49E5) | `UseItem` |
| `:060b` spell choice | 0xB105 | the list is record bytes 0x1E + 1 … 0x1E + 0x53 (83 bytes; slot byte 0x1E itself is not read; ours reads it since s239, `original-bugs.md`). Pending spells (bit 7) are taken as PoR's are: the same fix applies (`original-bugs.md`) | `CastSpell` |
| `:073b` step test | 0xB235 | Curse's probe (`tpov_0121:0d04`, below); a terrain of cost 0xFF (DS:26A4) → no; the need (cost × 2, × 3 diagonally, byte) is compared with the movement (+6) where PoR compares the cost; a cell of 0x1E needs movement + 1 unless the creature has one of effects 0x20, 0x1E, 0x6F, 0x7D, 0x81, 0x3F, is forced to flee (+0x10) or makes a saving throw (type 0, no modifier, rolled last); a cell of 0x1C needs movement + 1 when the highest level (+0xE5, signed) is under 7, none of 0x81, 0x6F, 0x85, not forced to flee and no 0x7D (no throw) | `CanStepCotab` |
| `:09d1` one step | 0xB3B2 | it stays (finish) also when an NPC (+0xF7 > 0x7F) rolls 1d100 with the enemy-side HP % (DS:75F3) > roll + morale (DS:6FBC) and it is not hostile = 1; a magic-user that is not fleeing stays only without body armour (readied slot 2, +0x159; PoR: always); the direction to the target is Curse's own `tpov_008d:29bc` (below); the fleeing direction reads DS:722B; after the facing the free attacks (`tpov_008d:0954`), and the move (`tpov_008d:0748`) **only while +6 ≠ 0**, then `tpov_00e3:0e47(1, c)` | `MoveStepCotab`, `StaysCotab`, `IFightMoves.StepCotab` |
| `:0db1` move / attack | 0xB6FC | after trigger 0x0E a party-side creature (+0x197 = 0) bandages the first dying party member (`tpov_00ed:335f(1)`: PoR's Bandage 0xA806 with its message) and has initiative 0, which ends its move and attack. DS:480A = 0 is stored and never read | `BandageCotab` |
| `:11f7`, `:1269`, `:137f`, `:1535`, `:1bcb` | 0xBB0F, 0xBB81, 0xBC97, 0xBE4D, 0xC4E2 | record offsets, table bases (base items DS:5D10), cells only; morale's threshold is Curse's $7EC6 (`EncounterHost.ReadCell`); `:137f`'s first effect removal `tpov_00e3:160d` takes Curse's four ids DS:0A46–0A49 (0x0D, 0x3A, 0x8B, 0x90) where PoR's takes 0x4A, 0x4B; on fleeing `:137f` still removes 0x4A and 0x4B as literals (`MonsterAi.MoraleEffectsCotab`, s150) | PoR's code on the Curse layout, with Curse's morale effect list |
| `:1673` the readying | 0xBF8A | read whole s132: every pick and swap is PoR's on the Curse record (worth `:1535`, adjacent enemy `tpov_00ed:25e0(1)`, the toggle `tpov_00af:1ed6` = 0x2250A, recalculation `tpov_00ed:0c20`, attacks left `tpov_008d:0dd4`), but its redraw is the panel `tpov_00ed:0a2d` alone (`:1bc0`), **without setting DS:75FF**, and the panel draws only while DS:75FF is set (and clears it). Every other caller sets it first (the turn start `tpov_0057:0339`, the attack `tpov_008d:19e6`, turn undead `:134d`, the cast `:27f4`, `:318f`, `:35cb`, `tpov_0057:06f2`, the free attacks `:0cd4`), save the free attacks' `:0ae0`, which sets it for each enemy the mover leaves and draws only after an attack. So the readying at the turn's top (`:01df`) never redraws: the weapon is readied (to-hit, damage, attacks all as PoR's) and shows at the next panel | `EquipWeaponCotab`, `FightState.CotabPanelPending` |

**The probe** `tpov_0121:0d04` (PoR 0x313F3, `CombatMap.ProbeCotab`): the same walk over the footprint cells (slot cells
DS:66BD + 4k, grid DS:6871, arena DS:6EAC), but a cell of terrain 0x1E or 0x1C sets a flag of its own (two more
out-arguments) and does not enter the terrain choice; PoR lets 0x1E override the terrain. Off the arena still gives 0.

**The direction** `tpov_008d:29bc` (new in Curse, `CombatMap.DirectionTowardCotab`): from the two slot cells, dx =
|tx − x|, dy = |ty − y|, a = dx × 0x26A div 256, b = dx × 0x6A div 256; the first d = 0..7 that holds: 0 ty ≤ y, dy ≥ a;
1 ty ≤ y, tx ≥ x, b ≤ dy ≤ a; 2 tx ≥ x, dy ≤ b; 3 ty ≥ y, tx ≥ x, b ≤ dy ≤ a; 4 ty ≥ y, dy ≥ a; 5 ty ≥ y, tx ≤ x, b ≤ dy
≤ a; 6 tx ≤ x, dy ≤ b; 7 ty ≤ y, tx ≤ x, b ≤ dy ≤ a (the same cell: 0). PoR's AI aims with the cone test 0x14E38.

**The bottom line during a monster's turn** (read s116, the order of the calls): the turn `:004b` clears row 24 at
once (`tpov_0104:07ee` = root:4fea(0x28, 0, 0x18, 0)) and the message window (`tpov_00ed:186f`), as PoR's 0xABCF does
(the Client's `MonsterAi.Starting`). The move line ("MOVE/ATTACK, MOVE LEFT = n", row 24, colour 10, its text at
`:09b5`) is printed only by the step `:09d1`, at its top, before its stay test. The specials (class 0x0E: 0x53, 0x58,
0x79, 0x56, 0x57, 0x5A, 0x7E, 0x80, 0x83, 0x84, 0x8B, so every breath) run from `tpov_00e3:0414(c, 0x0E)` at the top
of the move / attack `:0db1`, before its loop calls `:09d1`. So **a breath is never preceded by the move line in the
same `:0db1` call**: in the turn's first `:0db1` row 24 is blank (cleared by `:004b`). `:004b` calls `:0db1` again
when it returned with the turn not over (the target died after an attack, or the sweep / finish set done without
ending the turn), and that call runs class 0x0E again: a second breath there comes after the move line a step of the
first call left on row 24 (nothing clears it in between). Core has the same order (`MonsterAi.Turn` →
`MoveAttack`: the trigger, then `MoveStep`, whose first call is `Fight.AiMoveStarting`), and the Client clears the
line at the turn's start (`CombatPlayer`'s `ai.Starting`): no difference. **Seen in DOSBox-X** (s116, save D below,
every frame grabbed with `fight_frames.py grab`, the party on Quick): a Dracolich's turn opens with row 24 blank and
"DRACOLICH BREATHES FIRE" comes with row 24 still blank (the first case); another Dracolich moves ("MOVE/ATTACK, MOVE
LEFT = 4"), takes a free attack, hits Travis twice until he goes down and is dying, and then "DRACOLICH BREATHES FIRE"
with "MOVE/ATTACK, MOVE LEFT = 4" still on row 24 (the second case: `:0db1` called again after the kill). Not
seeded: the Client's run (s114) showed the first case; the second follows the same code (`MonsterAi.MoveAttack`
returns with the target out of play, `Turn` calls it again, the trigger fires, `View.MovePrompt` is not cleared in
between). Save D: `cotab_test_save.py GAME GAME/SAVE D --script 80 --pos 0,0,0 --code
0x9D80=09000001e64b0b003c0006003c2401011480 --vector 4=0x9D80` (six Dracoliches, LOADMON 60), DOSBox-X `MACHINE=ega
CYCLES=20000`, keys Escape ×8, `l`, `d`, `b`; grab rule `VIEW AIM=q`.

**Confirmed** under unicorn on 2,100 cases (`tools/scripts/cotab_ai_oracle.py`, private fixture
`cotab/ai-oracle.json`, `CotabAiProgramTests`; results and RandSeed equal): the probe and the direction (300 each, on
made-up maps; nil targets included), the step test (300: the effect search trapped and answered from the case, the
throws run), the area test (300: the target list trapped, the throws run), turn undead's test (300: the target test and
the turning trapped), one AI step `:09d1` whole (300: the key check, finish, flee, target search, end of actions,
facing, free attacks, move and `0e47` trapped and logged; the step test, probe, direction and dice run) and the spell
choice `:060b` (300: should-cast and the cast trapped). A footprint past the arena's last row or column makes the
program's grid rebuild `tpov_0121:03e7` write past the grid into the creature pointers DS:6D4F (never in play: placement
keeps footprints inside); the cases keep them inside. The bandage branch and the cleric test also have plain tests.
A whole turn (`:004b`) is not run under emulation: its callees out of the unit (below) are PoR's ports, so a whole-turn
oracle would compare them rather than the AI.

The target search `tpov_008d:3e44`, can-target `:1143`, the enemies-within-range count `tpov_00ed:25e0`, the target
list `tpov_011c:08d8`, the attack `:19db` and the sweep `:0f3d` are confirmed under emulation since s102 (see "The
attack" and "Targets and the sweep"); turning `:1228` / `:1433` and the item use `tpov_00af:2478` since s103 (see "Turn
undead" and `cotab-items.md`).

The cast `:276d` and the spells: `cotab-spells.md` (matched under emulation). The step after the facing (free attacks,
move, terrain) is Curse's since s104 (`IFightMoves.StepCotab`, see "The step").

## The step (free attacks `tpov_008d:0954`, move `:0748`, terrain `tpov_00e3:0e47`)

Core: `FightMoves.Cotab.cs` (`StepCotab`, `FreeAttacksCotab`, `MoveOneCotab`), `EffectHandlers.Clouds.Cotab.cs`
(`TerrainCotab`, the cloud lists, handlers 40 and 91), `EffectHandlers.CotabClasses`. Confirmed under emulation:
`tools/scripts/cotab_moves_oracle.py`, `CotabMovesProgramTests` (s104; 4,756 cases: every trigger class 0–255, 300
each of helpless, search, count, rate, enemy rate, bandage, attacks left, the two cloud handlers, 600 each of move, free
attacks and terrain).

- **The step** after the caller's facing and tests, the same for the turn menu's Move (`tpov_0057:0b26`) and the AI
  (`tpov_005a:09d1`): the free attacks; a mover out of play after them ends its actions and nothing more happens; else
  the move **only while the movement left (+6) is not 0** (PoR always calls its move); out of play → actions end; then
  `0e47(1, c)`. The callers then end the actions of a creature out of play or helpless.
- **Free attacks** `:0954` = PoR's 0x130AD on the Curse record: the enemies adjacent now (`tpov_00ed:25e0`, range 1,
  PoR's count) less those still adjacent from the square one step on; each in order, while the mover is in play, not
  helpless, allowed to target the mover (`:1143`), with neither effect 0x4B nor 0x4A (the search `tpov_00ed:2345`:
  first node with the id) and with initiative (combat +3) above 0, or not attacked this turn (+0x0F = 0), or the mover
  in the cone of one of its facing − 2 … + 2 (`tpov_011c:054a`), makes one attack from behind in its last phase with
  attacks left (at least 1; phase 2 first when +0x11C = 0); its +0x0A–0x0D are put back after; the mover's panel when
  still in play.
- **The move** `:0748` (PoR 0x12F0D) differs: the **cost is the destination cell's terrain** (one cell, the slot's
  square plus the direction, whatever the icon size): the cost byte DS:26A4 + 4 × terrain, × 3 for a diagonal, × 2
  otherwise, kept as a byte (PoR: 3 or 2 whatever the terrain). **Cost above the movement left: the movement becomes 0
  and the creature still moves** (PoR: no move). Then as PoR's: the slot moves, the grid is rebuilt, +0x0F / +0x12 = 0,
  the step sound, the guards `:065d` (each adjacent enemy on guard, +7 ≠ 0, and not helpless, while the mover is in
  play: +7 = 0, the note `:194d`, the attack `:19db` without "from behind"), and a mover then out of play or helpless
  has movement 0.
- **Helpless** `tpov_00ed:0bdb`: one of the effects at DS:27CC..27CF (0x33, 0x34, 0x35, 0x1F: PoR's list; the loop
  reads DS:27CB + 1..4) = `FightRules.IsHelpless`.
- **The movement** `:0124`: PoR's 0x1291E (`FightRules.CreatureMovement`) on +0x1A5 with the party's modifier from
  the word [DS:4FB6] + 0x6E4 (VM $7F72: the $7C00 region's cell $7C00 + n is the word at [DS:4FB6] + 2n,
  `cotab-ecl.md` section 3; `FightRules.CotabPartyMoveCell`; PoR $6E72, the same offset), trigger 0x12 through Curse's
  lists. `:2e8f`, the fastest enemy in play, = PoR's 0x15103.
- **Attacks left** `:0dd4` = PoR's 0x1351E (`FightRules.RecalcAttacksLeft`, with the rate of fire at DS:5D15 + 16 ×
  type) save one test: the ammunition's count (+0x39) caps the attacks **only when it is not 0** (PoR: at least 1
  always). The s86 fix applies to Curse too (the test compares the program's rule and the fix's bound).
- **The bandage check** `tpov_00ed:335f(flag)` = PoR's 0xA806 (`FightMenu.Bandage`): the first party-side creature
  with combat +0x13 = 0 and status 5; with the flag it becomes status 4, combat +0x0E = 0, with its message.
- **The terrain** `tpov_00e3:0e47(moved, c)` (PoR 0x2B9D1), for a creature in play, with Curse's probe in place
  (`tpov_0121:0d04`, direction 8; its first out-argument flags terrain 0x1C, the second 0x1E):
  - on 0x1E and `moved` = 1 (never at the end of round), with none of the effects 0x1F, 0x20, 0x6F, 0x7D (PoR also
    tests 0x1E): a saving throw (type 0, modifier 0). The current creature (DS:6520) is the cloud's caster for the
    effect (`tpov_00e3:0d03` over the first list), then put back. Failed: nausea 0x1F for 1d4 + 1 minutes (param 0xFF,
    no removal call, save does not negate), then its handler with the record a search for 0x1F finds. Saved:
    coughing 0x1E for 1 minute, its handler with a nil record (the out pointer of the last 0x7D search).
  - then on 0x1C (the cloudkill) and still in play, by the byte +0xE5 (signed), the highest class level (monsters: hit dice; cotab-character-format.md `level_highest`, named s173): 0–4 die; 5 a
    saving throw (type 0, modifier −4), 6 (type 0, modifier 0), failed die; others nothing. To die: the poisoned
    message (row 10, pause), effect 0x37 (0 minutes, param 0xFF), status 6 with the killed message.
  - The caster search `0d03` pairs cell i's flag with the direction DS:27DA + i, one on from the clouds' own
    DS:27D9 + i: an original bug, fixed (`original-bugs.md` "Curse's cloud caster"). What reads the current
    creature during the effect add (the immunity triggers, class 9, may): the port sets the same current creature, and the oracle's 99
    terrain cases with a cloud effect or a death match (s117), so nothing is left to play.
- **Trigger lists** `tpov_00e3:0414` (`EffectHandlers.CotabClasses`): classes 1–0x17 (class 0 and above 0x17 run
  nothing; PoR's class 0 runs 0x7E). New classes 0x14 (0x32, 0x36), 0x15 (0x23: the turn's no-spell-yet trigger),
  0x16 (0x8A: the fight start's), 0x17 (0x4A). The routine does not recalculate the creature for class 0x0B (PoR's
  0x2B1E4 does): Curse's callers call `tpov_00ed:0c20` themselves first (the attack roll `tpov_008d:14eb`, the spell
  resolution `tpov_00c2:0f7f` for touch spells). Each id runs through `tpov_00e3:027a` (PoR 0x2B04A;
  its aura set CS:025A is PoR's: 0x15, 0x2D, 0x2E, 0x31). Curse's fight, camp and outside-fight effect engines run
  these lists and Curse's handlers (`EffectHandlers.Cotab`; before s104 `FightKit` never set it, so Curse fights ran
  PoR's lists).

### The clouds

Two lists of 0x1E-byte nodes: +0 caster, +4 next, +7 + i the terrain under cell i, +0x10 + i "cell i clouded"
(i = 1..9), +0x1A / +0x1B the aimed square, +0x1C the caster's cloud number. DS:7575 (2 × 2 cells, DS:27D9 + i: 8, 2,
3, 4; terrain 0x1E) and DS:7579 (3 × 3 cells, DS:27DD + i: 8, 0..7; terrain 0x1C). Handler 40 (`tpov_0064:0c1d`) and
handler 91 (`tpov_0064:1ab9`) end a cloud: the first cloud of their list cast by the creature with number param ÷ 16
(none: nothing); the air-clears message (`tpov_00ed:172c`); each clouded cell gets 0x1F when a body (DS:6E6C + 7k,
k = 1..DS:6EAB, non-nil) lies on it, else the terrain it covered; the node is unlinked and freed; every remaining
cloud of that list is drawn again (0x1E, or 0x1C for the second list). They run whether or not it is the removal call.

## Turn undead (`tpov_008d:1228` with its target test `:1433`, PoR 0x13965 / 0x13B4C)

Core: `TurnUndead.Run` on a `FightProgram.Cotab` fight (`TurnUndead.ColumnCotab`). PoR's routine (`combat-menu.md`
"Turn undead") with Curse's record offsets (combat record +0x18D: +0x11 the cleric turned this fight, +0x10 the
target turned; the row +0xE9; status +0x195 = 8 and in play +0x196 = 0 for a destroyed one) and table (the signed
byte at DS:0369 + 10 × row + column), the enemies-in-range count `tpov_00ed:25e0` (range 0xFF) and the slot list
DS:75A9 / pointers DS:6D4F for the target test, and these differences:

- **The column** counts the old cleric level: L = cleric level +0x109 + old cleric level +0x111 × `tpov_00fe:13d1`
  (1 when the second class of a human dual-class has passed the level at the change: `EclMemory.CotabSecondClassActive`),
  a signed byte. 9–13 → column 9, outside 1–13 → 10, but for L of 1–8 the program takes +0x109 alone as the column:
  a former cleric (+0x109 = 0) turns with column 0, which reads the row before's column 10, and a
  cleric with both levels turns with only its current one. Fixed: the column is L (`original-bugs.md`; test `CotabTurnProgramTests.Column_counts_the_old_cleric_level`).
  `ColumnCotab(c, asProgram: true)` gives the program's column for the oracle.
- Each creature affected (read s121): `tpov_0121:1356`(0, 3, creature) = with DS:7600 set (the map display's flag;
  settled s122: the turn's start `tpov_0057:031b` stores 1 for every party member, and only a party member has
  the menu's Turn, so it is always set here; the other stores of 1 are the attack `tpov_008d:19e3`, `:0ae7`,
  `:27f1`, the cast `tpov_00c2:14fd` and `tpov_0060:051e` / `:08b0`) the view scroll `tpov_0121:09dd`(8, 3, its square) (PoR's
  ScrollView, delta 3, no direction), then DS:75FF = 1 (the panel's flag) and the panel `tpov_00ed:0a2d` **of the
  creature** (the cleric's line goes with the panel). Turned: combat +0x10 = 1, then `tpov_00ed:218a`(text, 1,
  creature) = the effect message: the effect picture (cell 0x16), the scroll when it is not wholly in view, the
  effect sound DS:25B6, the line from row 10 (`:1788`(0, 10)), the picture's four frames (`root:2c23`, Delay(70)
  each) DS:4FC2 + 1 times, and no hold (`root:57f9` only at speed 0, where it waits nothing). Destroyed: the line
  `:1788`(0, 10) with no pause, the removal `tpov_0121:0e6f` (below), then status 8, in play 0. `tpov_00ed:186f`
  clears the lines after each creature and at the end.
- **The removal `tpov_0121:0e6f`** (every death of Curse's fight; PoR 0x3154B) in a fight, for a creature with no
  body entry yet: the scroll when not wholly in view, the cell redraw `:0572`, the body sound DS:25B8, then **nine
  frames** k = 0..8: the picture DS:66B0 + 4 × (k mod 2) on each footprint cell in view (`root:2c23` mode 5),
  copied (`root:3548`), Delay(10); a party member (combat +0x13 = 0) gets its body entry and terrain 0x1F (not over
  0x1E); the hold `root:57f9`; the cell redraw, the icon off the map (slot size 0, grid rebuilt `:03e7`), the scroll
  to the view's centre, combat +3 / +6 / +0 / +7 = 0. Outside a fight: the sound and the hold only. The two pictures
  are COMSPR 11 (the skull on colour 4) and 11 + 128 (on colour 12); PoR's shows the one picture for its pause.
  The Client: `CombatChooser.Downed` (`CombatView.HitMarkerAlt`), on Curse's fights only. The body's terrain 0x1F
  comes after the frames, so a party member's skull stands on the cell's old ground (its see-through pixels show
  it); Core's `CombatMap.Downed` stores 0x1F first, so the Client draws the picture over the body entry's saved
  terrain (`CombatView.HitMarkerGround`; s132, the demo's Cynthia, 3 pixels).
- **The lines** (read and seen in DOSBox-X s117, save A's Shara, cleric 5, against two Dracoliches; T on her menu):
  the cleric's line goes in the panel from row 10 with no pause of its own (`tpov_00ed:1788`(0, 10)), then
  `tpov_0104:07ee` = `root:4fea`(0x28, 0, 0x18, 0): row 24's 40 columns filled with spaces (read s121; it is why
  the menu does not stay) and the hold `root:57f9`; the panel is not cleared after it. With nothing affected the
  line goes on **row 24** (`tpov_00ed:172c`: row 24
  cleared, the text at column 0 in colour 10, the hold, row 24 cleared) while the cleric's line is still in the
  panel; the panel goes at the end. **PoR's routine 0x13965 does the same** (read in `por13` s125: the cleric's
  line START 0x228C(0, 10), row 24 filled 0x2CED7, the hold 0x7E4E; nothing affected: the row-24 message START
  0x2233, colour 10; the window cleared 0x2383 at the end; s117's "PoR puts both lines in the panel" was not from
  the program). The Client does this on every program (`CombatChooser.Notice`; test
  `Curse_turn_undead_keeps_its_line_and_puts_nothing_happens_on_row_24`, both programs): Curse's two frames match
  DOSBox-X outside the map (the dice differ); PoR's were run in DOSBox-X s127 with the turned and destroyed lines
  and match (`combat-menu.md` "Turn undead", where the Amiga's routine is read and its nothing-affected frames run
  in FS-UAE s130: the waits before and on the row-24 line, the Client's Amiga art now on them). The row is filled after the cleric's line has been typed (seen in PoR s127; the calls come in the same
  order here), so the menu stays under the typing.
- **Turned and destroyed, seen in DOSBox-X (s121)**, `MACHINE=ega CYCLES=3000`, speed 4, every changed frame
  grabbed with its time. Curse ships no monster with a turn row (record +0xE9 is 0 in all 81 MON<n>CHA.DAX blocks),
  so the test copy gets one: `tools/scripts/cotab_mon_patch.py MON1CHA.DAX 83 0xE9=1` (Lizard Man, the skeleton's
  row) and `… 86 0xE9=7` (Bugbear), on the DOSBox-X copy and on the folder the module is imported from; save D =
  `cotab_test_save.py GAME SAVEDIR D --script 82 --pos 0,0,0 --code
  0x9D80=09000001e64b0b0053000300530b00560003005624 --vector 4=0x9D80 --cell 0x7EC6=100` (three of each); the
  party Guards (`d`, `g`) until Shara's menu, then `t`. Shara as shipped (cleric 5) turns both kinds; with her
  CHRDATA5.SAV +0x109 = 9 the Lizard Men are destroyed and the Bugbears turned. Turned: the cleric's line 0.45 s,
  the view moves to the creature, the panel is the creature's (name, hit points, AC), "LIZARD MAN / IS TURNED" on
  rows 10–11 with the effect picture flashing 20 frames (67 / 83 ms apart) for 1.54 s, the lines cleared, 0.13 s
  later the next creature. Destroyed: the same panel, "IS DESTROYED", the two skull pictures in turn (60 Hz grabs
  catch six of the nine), the first one held 0.42 s, cleared together with the lines (0.55 s in all). The Client
  showed both lines as PoR's (the cleric still in the panel, the line with the pause, no pictures); it now does
  Curse's (`CombatChooser.Notice`, test `Curse_turned_and_destroyed_lines_show_the_creature_in_the_panel`): the
  panel columns 23–39 with row 24 are 0 pixels apart for the destroyed and the turned frame (320×200 EGA indices),
  both skull pictures 0 of 576 apart, the turned line 1.6 s (20 frames at the Client's 60 Hz), the removal's frames
  16.7 ms apart for the program's 10. Not seeded alike: the two sides' dice and squares differ. (The monsters
  beside the party in the Client and out of view in DOSBox-X: the placement read PoR's distance cell, fixed s122,
  "The distance" under the fight start.)
- **The menu's TURN** (DOSBox-X and the Client, save A): Shara's menu reads MOVE VIEW AIM USE TURN QUICK DONE on
  both, the paladins' (level 5) has no TURN on either; the lit word carries over from the last member's menu by its
  position on both.
- **The holds** (s121): every timed line of Curse's fight waits `root:57f9` = Delay(DS:4FC2 × 100) ms and nothing
  else scales with the game speed but the effect picture's rounds: the attack message `tpov_008d:0318` (after the
  result's text; again after a lost spell's line through `:1788` mode 1; a death waits in `tpov_0121:0e6f`), the
  message line `tpov_00ed:1788` with its pause flag, the row-24 line `:172c`, turn undead `tpov_008d:1228`, the
  fight start `tpov_005d:1c3b` (row 24 cleared, the hold, then "A BATTLE BEGINS..." with no hold). Timed in DOSBox-X
  (`MACHINE=ega CYCLES=3000`, save D above, a text's first frame to its clearing): at speed 4 "TURNS UNDEAD..."
  0.45 s, "ESCAPE IS BLOCKED" 0.40, a monster's "GUARDING" 0.40; at speed 8 (Done → Speed → Slower × 4) "ATTACKS /
  TRAVIS / AND MISSES" 0.78, three hits 0.80 each, "ESCAPE IS BLOCKED" 0.78, "IS FORCED TO FLEE" 0.82. PoR's
  PauseOnly is × 225 ms (1.8 s at speed 8). The Client held PoR's; Curse's fights now hold × 100
  (`CombatChooser.MessageUnit`, tests `The_battle_line_follows_a_blank_row_24_pause_and_holds_one_update` and the
  destroyed case above): the Client's attack line 0.42 s and "GUARDING" 0.42 s at speed 4. PoR's fights are
  unchanged.
- **CRT Delay's calibration** (s122; why the same holds stood 0.12–0.2 s at 10000 cycles). `root:57f9` calls the
  unit's Delay `root:868c`: per millisecond one run of the loop `root:86af` (compare a byte that never changes,
  0040:0000, and LOOP: three instructions a pass) with CX = the word DS:8CBA. The start-up (`root:8455`–`:847a`)
  sets that word once: it waits for the timer tick byte 0040:006C to change, runs the same loop on that byte with
  CX = 0xFFFF until the next tick (54.9 ms), and stores (0xFFFF − CX left) ÷ 55. CX is 16 bits, so a machine that
  makes more than 65,535 passes in one tick runs the counter out and gets the ceiling 65,535 ÷ 55 = 1191 passes
  per "millisecond", however fast it is. DOSBox-X counts one cycle an instruction: at 3000 cycles a tick holds
  54,900 passes, the word is 998 and a hold of 400 is 0.40 s; the ceiling is reached at about 3,580 cycles; at
  10000 cycles the word is 1191 and the same hold is 400 × 1191 × 3 ÷ 10,000 = 0.14 s (seen: 0.15 s on the rest's
  interruption line, 0.12–0.2 s in s121). So the program's holds are speed × 100 ms on any machine up to the
  ceiling (the XT and AT classes of its day) and shorter in proportion above it. The Client holds the nominal
  speed × 100 ms; not changed.
- At the end the end of actions `tpov_00ed:27e4` stores its result in DS:75F5 (the menu's done).

**Confirmed** on 400 cases under unicorn (`tools/scripts/cotab_turn_oracle.py`, private fixture
`cotab/turn-oracle.json`, `CotabTurnProgramTests`): made-up clerics (former clerics, dual-classes, odd levels) and up
to 8 creatures on a combat map, the target test, the enemies-in-range count with the area search, the side test, the
second-class test, the dice and the end of actions run as they are; the messages, taking a creature off the map and
the team count trapped and logged. Records, combat records, the log and RandSeed equal (with the program's column; a
negative +0x109, which would read before the table, is not run).

## The turn menu (`tpov_0057:03ec` and its routines, PoR 0x9B21–0xAA81)

Core `FightMenu`'s Curse branch (`Fight.Program == FightProgram.Cotab`); PoR's code path is unchanged. Confirmed
under unicorn (`tools/scripts/cotab_menu_oracle.py`, private fixture `cotab/menu-oracle.json`,
`CotabMenuProgramTests`): "menu", 400 cases of `:03ec` with `:0788`, `:132f`, `tpov_00ed:27e4`, `tpov_00fe:13d1` and
the attacks-left recalculation `tpov_008d:0dd4` run for real, the menu routine scripted and the entries' routines
trapped (the menu lines, the keys, the order of the calls, the records, the combat records, DS:75F4); "move", 400
cases of Move `:0b26` with its key, the cost table DS:26A4 read from the program and the probe, the flee, the
put-back, the attack by moving and the step's routines scripted (the calls in order, done, records, combat records);
"done", 400 cases of `:1003` with `:11fa`, Guard `tpov_00ed:2833`, `:27e4`, the bandage `tpov_00ed:335f` and the
weapon tests `:2fe4` / `:3027` run for real (no items: Guard always shown; the mover forced to flee, +0x10 = 1, in
about 30%, s162); "keys", the menu routine
`tpov_0104:03d8` itself on 34 single BIOS keys. Every case matched.

**The menu turn** (`:03ec`, PoR 0x9B21). As PoR's with the record offsets (in play +0x196, combat record +0x18D, the
end of actions `tpov_00ed:27e4`, the begun spell's cast `tpov_00c2:12e1`, list links +0x189, NPC byte +0xF7, AI flag
+0x198, hostile +0x197), except the key dispatch, which tests the extended-key flag DS:72AF that the menu routine
leaves (0 for an ordinary key):

- Not extended: M (Move with key 0x20: it reads its own keys), V (`tpov_00af:0b70`), A (`tpov_008d:3b25`), U
  (DS:72AE = 2, the next menu's lit entry, then `tpov_00af:1583`), C (`tpov_008d:276d`), T (`tpov_008d:1228`, then
  the end of actions), Q (`:132f`, then the AI `tpov_005a:004b`), D (`:1003`), space (every creature with +0xF7 < 0x80
  gets +0x198 = 0). After V and U the attacks are counted again (`tpov_008d:0dd4`, PoR's 0x1351E; Core's
  `FightRules.RecalcAttacksLeft`, matched only without items, effects or an attack made: see below).
- Extended: the cursor keys 0x48 Up, 0x49 PgUp, 0x4D Right, 0x51 PgDn, 0x50 Down, 0x4F End, 0x4B Left, 0x47 Home go
  to **Move with the key** (`:0b26(done, key, creature)`): a step in that direction at once, then move mode reads on
  (PoR's menu drops these keys). 0x32 (Alt-M) toggles DS:75F4 (quick magic) with its message; 0x10 (Alt-Q) is PoR's
  all-quick (+3 = 20, `:132f` for every creature, done); 0x2D (Alt-X) is `tpov_008d:48d9` (PoR's 0x1638E with Curse's
  offsets; the word it compares ParamStr(1) with is the Pascal string DS:8C94, not PoR's GAME.OVR 0x16374, and no
  Curse module carries it yet, so the Client's Alt-X is off on Curse until a module carries it; settled s151), then the redraw, done; on failure the
  refusal; 0x13 (Alt-R) is taken and does nothing.
- So PoR's '2' (an ordinary '2' toggled quick magic there) and '-' (Alt-X's) have no meaning in Curse's menu.

**The entries** (`:0788`, PoR 0x9E6D). **No trigger 0x0F** at each display (PoR runs it every time; Curse's turn
`:0281` runs it once). Move (+6 > 0), View, Aim, Use (item count +0x14C), Cast (any of the 84 memorised-spell bytes
+0x1E–0x71, combat record +1 ≠ 0, the area word [DS:4FB2]+0x1CA = 0: VM $4BE5, `FightMenu.CotabNoMagicCell`), **Turn
when the cleric level +0x109 > 0, or the old cleric level +0x111 > 0 and `tpov_00fe:13d1`** (a human dual-class whose
new class passed the old one: `EclMemory.CotabSecondClassActive`), and combat record +0x11 = 0; Quick, Done. The key
read loops while the key is not in the set CS:0x768 (0x10, 0x13, 0x20, 0x2D, 0x32, A C D M Q T U V and the eight
cursor scan codes); an extended key not in CS:0x748 (0x10, 0x13, 0x2D, 0x32 and the cursor keys) becomes 0 first.
Then `tpov_0104:07ee` (display).

**The menu routine** (`tpov_0104:03d8`, run for real in "keys"): an ordinary key returns only as the hotkey of a
shown entry (upper-cased), space, Return (the lit entry's letter) or Escape (0); ',' and '.' move the lit entry
(DS:72AE); with "extended allowed" (the fight menu and Move) an extended key returns its scan code, and **the digits
1–9 and the backslash become extended keys** through DS:279F: 1 End, 2 Down, 3 PgDn, 4 Left, 5 0x20, 6 Right, 7
Home, 8 Up, 9 PgUp, backslash 0x37. So at Curse's menu '2' is a step south, '5' and the backslash are read again,
and '0', '-', '=', ';' are ignored. Core: `FightMenu.CotabMenuRead` (key → returned key and flag) and
`FightMenu.CotabMenuKey` (→ the command, or null when the program reads again).

**Move** (`:0b26`, PoR 0xA1E6). PoR's loop (while +6 > 1 and the key is not Return or Escape; Escape (0) restores +6,
puts the creature back with `tpov_0121:115a` (done = not put back) and the facing; at the end +6 < 2 becomes 0),
with these differences:

- It takes the first key as an argument: 0x20 reads a key (the menu's M), a cursor key is used at once; after each
  key other than Return or Escape it reads again. With +6 ≤ 1 nothing is read or done (+6 becomes 0, not done).
- The direction from the key ignores the extended flag (the routine returns no ordinary letter there).
- The facing (+9) through `tpov_0121:0b3f` (its only store; the rest draws), the probe `tpov_0121:0d04` (two more
  out-arguments, unused here): a creature there → `:0f03` (read, not run: trapped in the oracle; PoR's 0xA54C with
  Curse's offsets: the weapon tests
  `tpov_00ed:2fe4` / `:3027`, the ally check `tpov_008d:2f1f`, the sweep `tpov_008d:0f3d`, the note `:194d`, the
  attack `:19db`); ground 0 → the yes/no question `tpov_0104:11e4` (Y / N only), Y: done = the flee
  `tpov_008d:0d1b` (PoR's 0x13465: it ends the actions on every path and returns that routine's 1, so done whether
  or not the creature got away; the oracle makes only those stores), N: done = 0.
- **The cost test**: the terrain's byte DS:26A4 + 4 × ground **× 3 for a diagonal (odd direction), × 2 otherwise**
  (a byte, so it would wrap; no terrain in the table is above 4), 0xFF when the byte is 0xFF; above +6 → the refusal
  message. PoR compares the raw byte (DS:2744).
- The step: the free attacks `tpov_008d:0954`; out of play → the end of actions, done; else the move
  `tpov_008d:0748` **only while +6 ≠ 0** (PoR calls 0x12F0D always), out of play → the end of actions, done; then
  the terrain `tpov_00e3:0e47(1, creature)` and the helpless test `tpov_00ed:0bdb` → the end of actions, done.

**The ally check** (`tpov_008d:2f1f`, PoR 0x15193; read, not run): as PoR's; Yes writes DS:75A6 = 1 and the word [DS:4FB6]+0x666 = 1
(VM $7F33, `FightMenu.CotabAttackedAlliesCell`; PoR $6E33), the NPCs (+0x195 = 0, +0xF7 > 0x7F) turn hostile
(+0x197 = 1) and forget their targets, the teams are counted (`tpov_00ed:2588`).

**Done, Speed, Quick** (`:1003`, `:11fa`, `:132f`): PoR's with Curse's offsets and cells (game speed DS:4FC2): Guard
(shown without a ranged weapon or with a throwable one) `tpov_00ed:2833` (end of actions, +7 = 1, message, with no
test of combat +0x10 as SotSB's `tpov_0151:2e3b` has; PoR's 0x3226 neither; s162: run with +0x10 = 1 in the Done
cases, `cotab_menu_oracle.py`), Delay +3 =
1, Quit, Bandage (`tpov_00ed:335f(1)`: the first dying party member in list order, status 4, combat +0x0E = 0, its
message), Speed (Slower while < 9, Faster while > 0), Exit. Quick: +0x198 = 1, a remembered target (+0x0A) of the
creature's own side forgotten.

**Client.** On Curse the fight menu takes the cursor keys, the keypad and the top row's digits as steps (answered as
`CombatChooser.AnswerStepNorth − d`, `FightMenu.Step`), ',' / '.' move the lit entry, and Move reads the top row's
digits too (`CombatScreen.CotabStep`). The pad keeps its D-pad on the lit entry and steps with the right stick's
diagonals; the pad and the mouse reach every step through MOVE, which is the same routine reading its first key
itself, so the state after "Move, then a direction" equals the direct step. Alt-M / Alt-Q keep their bindings (Alt+M,
Alt+Q, the triggers). Seen in the Client on Xvfb in s101 (the brawl: Curse's five-entry menu line, Alt-Q).

**PoR's ports under the Curse menu** (each called as Core's PoR port on the Curse record; all matched, s146):

- Aim `tpov_008d:3b25`: see "Aim" (its differences are ported; Aim, its walk `:3395` and Target `:31d8` run under the oracle s124, s125).
- View / Use: Curse's item screens `tpov_00af:0b70` / `:1583` run on `FightItemScreens` with Curse's entries, item use
  `:2478` and item handler `:1b04` (`cotab-items.md`, matched); their Trade / Drop / Spells / Halve / Join branches are
  PoR's ports on the Curse record.
- Cast `tpov_008d:276d`: PoR's 0x14C0F on Curse's table, the cast `tpov_00c2:12e1` and the spell routines in
  `cotab-spells.md` (matched; every routine id 1–100 runs, s148).
- The probe `tpov_0121:0d04` and the put-back `tpov_0121:115a` through `IFightMap`. The step (`:0954`, `:0748`,
  `tpov_00e3:0e47`), the helpless test `tpov_00ed:0bdb` and the attacks left `:0dd4` are Curse's and matched: see
  "The step".

## The attack (`tpov_008d:19db` and its routines, PoR 0x1407F)

Core: `Fight.Cotab.cs` (`MakeAttackCotab`, `RollAttacksCotab`, `WeaponDamageCotab`, `HitCotab`, `IsBackstabCotab`,
`AttackRollCotab`, `NoteAttackDirectionCotab`), taken by `Fight.MakeAttack` / `NoteAttackDirection` when
`Fight.Program` is `Cotab`, so every caller (the menu's move-attack `tpov_0057:0f03`, the AI `tpov_005a:0db1`, the free
attacks `:0954`, the sweep `:0f3d`, Aim's Target `:31d8`, the effect handlers) gets Curse's attack. PoR's path is
unchanged.

| Curse | PoR | Differs |
|---|---|---|
| `:194d` the note | 0x13FF1 | the direction is Curse's `:29bc` |
| `:19db` the attack | 0x1407F | DS:7600 / DS:75FF = 1 (display); DS:75A8 = round + 15; the defender turns toward the attacker when attacked fewer than **2** times this turn (+0x0F; PoR 3) and not from behind; the missile's flight `:2bf1` with the ammunition, and with the readied weapon when its type is 0x2F **or 0x65**; with attacks left: the attacker current, `:14eb`, the spent ammunition (count − DS:75F1; at 0: unlinked `tpov_00ed:159c`, or with a throwable weapon (`tpov_00ed:3027`) and +0x3E ≠ 0x89 a copy (+0x34 = 0) at the head of the treasure list DS:6FA6 and in DS:6528), the recalculation `tpov_00ed:0c20`; done → the end of actions `tpov_00ed:27e4` |
| `:14eb` the attacks | 0x13C01 | the defender's recalculation `tpov_00ed:0c20` before trigger 0x0B; the backstab against the rear AC − **4** (PoR − 2); from behind (+0x0F > 1, the attacker in the defender's facing by `:29bc`, +0x12 > 4) the rear AC; after each hit an attacker out of play (a hit handler) loses that phase's attacks; an ammunition item of count 0 and type 0x64 takes both phases' attacks; an attacker out of play is done |
| `:0192` the damage | 0x1298C | the backstab multiplier: ((thief level + old thief level × `tpov_00fe:13d1`) − 1, as an unsigned word, shr 2, low byte) + 2 (level 0 → 1); triggers 4 / 5 |
| `:0318` the hit | 0x12AF4 | damage > 0 clears the defender's cast allowed and removes the spell it was casting from **the defender's** 84 memorised slots (`tpov_00ed:1520`; PoR removes it from the current creature, the attacker); a dropped creature loses the 19 effects at DS:0A32 (`tpov_00e3:15ab`; PoR 16), and with effect 0x4D and NPC byte 0xB3 goes to the party side (+0x197 = 0): 0x4D's handler `tpov_0064:17b3` is the only one that pairs the two (it turns its carrier on its own side in a fight, hostile XOR 1, and gives an NPC byte below 0x80, a party member's, 0xB3; `cotab-spells.md` section 10), so this is a party member who dropped while turned: back on the party's side for the fight's end (`tpov_00e3:15ab` read s117; a monster's or an NPC's byte becomes 0xB2 and stays); trigger 0x0D; the map removal `tpov_0121:0e6f` only while still out of play |
| `:28d7` the backstab | 0x14D6F | the old thief level counts with the second class active; **no off-hand test**; type 0x61 also allowed; the defender's size (+0xDE AND 0x7F) under 2; the direction `:29bc` |
| `tpov_00e3:1245` the roll | 0x2BBA1 | the modifier cells $7F71 (party side) / $7F70 (`Fight.CotabPartyThac0Cell`); the cast's touch roll `tpov_00c2:0f7f` calls it too (`FightSpells.Resolve` takes `AttackRollCotab` on Curse). The path around it read whole (s117) and it is Core's order: per target the save (only with the table's save byte +8 set), then for a spell whose fixed range +2 is 0xFF (the entry of the spell being cast, DS:6FB1, not the routine's own id) the target's recalculation `tpov_00ed:0c20`, trigger 0x0B, the roll against the target's AC byte +0x19A with the current creature DS:6520 as attacker; a miss zeroes the damage for this **and every later** target and counts as saved; then the damage `1fba` and the effect `22e1`. Run under emulation by the spell oracle's `routine` / `cast` kinds (the roll and its cells for real, `cotab-spells.md` section 11, section 13) |

**The helpless defender** (`tpov_00ed:0bdb`: any of the four effects DS:27CC): the attacker's phase byte (combat +4)
steps down while the attacker's attacks byte +0x19B + phase is 0, with no lower bound (`:14eb`'s else branch, read
s117). `:19db` calls `:14eb` only with an attack left in one of the two phases, so the walk passes phase 1 only when
the phase byte is below the phase that still has attacks (phase 1 with attacks only in +0x19D); at phase 0 the byte
read is the attacker's own rear AC +0x19B, where the walk stops: the recalculation makes it the AC parts − 2 and no
creature has it 0 (an AC byte of 0x32 is AC 10). The attack then counts in DS:75F0 + 0 and the hit lands. Core stops
at 0 the same way (the attack oracle's cases carry rear AC bytes 1–69 for this read and match). A rear AC
byte of 0 would send the phase to 0xFF and the read to +0x29A, past the record: not reachable with any real
creature, not modelled.
Then the hit with HP + 5 (shown as 1), invisibility goes, both phases 0, done. The readied weapon's type is read
through +0x151 with no nil test in `:19db` (`:14eb`'s own read for the large-size dice does test the pointer): with
no weapon it is the byte at 0000:002E, the low byte of INT 0Bh's segment, as in PoR (`combat-menu.md`: 0x00 in
DOSBox-X, so no flight). Core takes no weapon as neither 0x2F nor 0x65: the same on DOSBox-X, and an original bug
fixed for a machine whose IRQ 3 vector's segment ends in 0x2F or 0x65 (`original-bugs.md`).

**Original bug fixed** (`original-bugs.md`): the defender's turn stores the opposite direction and leaves the right one
to the drawing `tpov_0121:0b3f`, which runs only when it is on screen (`tpov_0121:0761`); off screen it kept facing
away. Core always turns it toward the attacker.

**Confirmed** under unicorn (`tools/scripts/cotab_attack_oracle.py`, private fixture `cotab/attack-oracle.json`,
`CotabAttackProgramTests`): 300 notes, 300 backstabs (91 true: half the cases bent toward one), 300 damages and 900
whole attacks `:19db` (records, combat records, DS cells, the arena and slot sizes, the effects, the items and the
readied weapon, the treasure list, DS:6528, the logged triggers / removals / recalculations / flights, done, RandSeed;
the off-screen facing turned back for the fix). The trigger dispatcher `tpov_00e3:0414` is trapped and scripted: a hit's
trigger 2 / 3 may take the attacker out of play, trigger 0x0D may put the defender back in play. `tpov_00ed:0c20`, the
flight and the drawing are trapped; the roll, the dice, the damage `tpov_00ed:23d5`, `:1520`, `:159c`, `:27e4`,
`:0bdb`, `:2708`, `:2fe4`, `:3027`, `tpov_00e3:15ab` and the map removal run as they are.

## Targets and the sweep

Each is PoR's routine with the Curse record and cells; Core's PoR ports (`CombatMap.BuildTargetList` / `CountTargets`,
`FightSearch.EnemiesNear`, `MonsterAi.CanTarget`, `FightMoves.CanTarget`, `MonsterAi.AcquireTarget`,
`SweepAttack.Try`) match the program on the Curse record. Confirmed under unicorn in the same oracle:

- `targets`, 300 cases: `tpov_00ed:25e0` with the target list `tpov_011c:08d8` (its cone `:054a`, line `:03f1`, the
  sort `5460:0033`) on maps with big creatures, odd hostile bytes (2, 0x80, 0xFF) and ranges 1–255: the count, the list
  DS:6EAE + 3i (slot, distance, direction) and the slots DS:75A9 + i (PoR DS:671B / DS:6DE4).
- `cantarget`, 300 cases: `:1143` with the dispatcher scripted (DS:6FB5 set on chosen [creature, trigger, other]).
- `search`, 300 cases: `:3e44` (force new, relaxed, range, creature) with 1143, 25e0, 08d8 and the dice run: the
  target taken, the line mode (arena +6), the triggers, RandSeed.
- `sweep`, 300 cases (91 sweeps, 226 attacks): `:0f3d` with the distance `tpov_00ed:2708`, 25e0, 08d8 and
  `tpov_0121:0caa` run, the note and the attack trapped: the calls in order with the attacker's +0x19C at each. A
  defender missing from the enemy list (`:25e0` with range 1 around the attacker: an ally attacked through Aim, or an
  enemy the list leaves out) makes the program write through an index it never set (read s117: the index is the
  local BP − 5, set only when the defender is met in the list; the program then stores the list's first slot at
  DS:75A8 + that stale byte, anywhere in the 256 bytes from there, and puts the defender first). An original bug,
  fixed (`original-bugs.md`): Core puts the defender first and writes nothing else, which is the program's list
  whenever the stale index falls outside it. The cases keep the defender an adjacent enemy.

## Aim (`tpov_008d:3b25`, PoR 0x15D53)

PoR's Aim (range from the weapon: DS:5D1C[type] − 1, none → 1, 0 or 0xFF → 1; the candidates from the target list with
range 0x7F `:388f`; Next / Prev `:3932`; Target `:31d8`; Manual `:3395`), with one more byte argument and the
cursor keys at its menu (Core `FightMenu.Cotab.cs`). **Run under the oracle s124** (below):

- Pascal order (creature, range, attack mode, square mode, **creature target**, done, result). The turn menu passes
  (0xFF, 1, 0, 1). The cast's aim `:201c` passes attack mode 0 and creature target = spell ≠ 0x53. With 0, the Aim
  menu `:3027` offers no Target outside attack mode, and the walk `:3395` offers none on a creature (a bare square in
  square mode still is). Core: `FightMenu._cotabAimTakesCreature`, set by `AimSpell`. 0x53 is 83, Dimension Door
  (`cotab-spells.md` section 15).
- The key dispatch (`FightMenu.CotabAimKey`): N, P, M, T, C as PoR's. An extended key in the set CS:0x3B05 (the eight
  cursor scan codes, and so the digits 1–4 and 6–9 through DS:279F) goes to the walk. The walk then starts on the
  candidate and reads its own keys; the key is not a step. The loop ends on a key in CS:0x3AE5 (Escape, E). The
  Client sends a cursor key or digit at Curse's Aim menu to Manual (`CombatScreen.DecideChoice`).
- The walk `:3395` and Target `:31d8` are PoR's 0x155F5 / 0x154F2 with Curse's routines (the ally check `:2f1f`, the
  sweep, the note, the attack).

**Under the oracle (s124).** `tools/scripts/cotab_aim_oracle.py GAMEDIR OUT.json [N]` (fixture
`tests/fixtures-private/cotab/aim-oracle.json`, seeds 0xA131 / 0xA132 / 0xA133, 400 cases a kind;
`CotabAimProgramTests`). The world, records, items and scripted trigger dispatcher are the attack oracle's, and the
attack runs whole. The menu routine `tpov_0104:03d8` is scripted with keys it can return (a word's hotkey, space,
Escape, an extended key), the yes / no question `tpov_0104:11e4` answers Y or N; each menu call is logged (the
creature on the panel, the "Range = n" printed, Target on the line, for the walk the square at [bp-0x33] / [bp-0x34])
together with the triggers of the target check `:1143` and the cursor box's flights `tpov_00ed:1aa4`. Core replays
each case with the same keys and must show the same menus in the same order, with the same triggers between them,
and leave the same done, result, records, combat records, arena, items, effects, DS cells and RandSeed.

- **target** (400): `:31d8` in attack mode on any other creature, in or out of range (84 ally questions, 238 done).
  `FightMenu.TargetAttack`: no difference.
- **walk** (400; 2259 menus, 773 with Target, 49 on the arena's edge, 94 cases with a party member's body): `:3395`
  from any creature, attack mode (range 1–0x7F) and spell mode with and without square mode and the creature-target
  byte, walls near the aimer, the keys T / C / E / Escape / space, the cursor keys and other extended keys. The walk
  reads the key's value alone: an extended 0x54 (Shift-F1) is Target, 0x43 (F9) Center. One difference, fixed:
  **Target in attack mode stores the creature's own square** (`:31d8` writes `tpov_0121:0c32` / `:0c5a` over the
  cursor's square), which for a large creature under the cursor's other squares is its corner; Core kept the
  cursor's (`FightMenu.Manual`, PoR's path too: nothing reads the square in attack mode, and PoR's 0x154F2 was
  not run for it; nothing reads the square, settled s151). In spell mode the square stays the cursor's.
- **aim** (400; 3059 menus, 1647 of the Aim menu): `:3b25` whole with (range, attack, square, creature target) as
  the turn menu (0xFF, 1, 0, 1) and the cast pass them. Differences, fixed:
  - **A key Aim has no use for makes the last step again.** The step byte ([bp-0xDD]: Next 1, Prev 0xFF; Target,
    the walk and Center 0) is not touched by any other key the menu routine returns (space; an extended key that is
    not a cursor key: '5' = 0x20, the backslash = 0x37, the function and Alt keys), and the loop's end calls `:3932`
    with it: after a Next such a key goes to the next candidate again (with the box's flight), after Target / Manual
    / Center it stays. Core: `AimKey.Other`; the Client sends it for such an extended key at Curse's Aim menu
    (`CombatScreen.CotabAimMenuKey`), and `AimKey.Other` for space (`CombatScreen.AimMenuRepeatKey`). Center and any
    other key also run the target check `:1143` again before the menu (`AimKey.Center`; the Client's Center goes to
    Core since s125, so it clears the step).
  - **The byte is not set before the first key: it is what the stack holds** (measured in DOSBox-X s125, below).
    Core: `FightMenu.AimStepMenu` / `AimStepCast`, and the index step as the program's byte add
    (`FightMenu.AimStepIndex`: 0 → the last entry, past the list → the first).
  - **After Target or the walk the list is built again and `:3932` is called with step 0**: the place is kept;
    when the list has become too short for it (an attack took a creature off the map) it wraps to the first entry
    and the box flies there from the square the old candidate stood on (the buffer's stale entry). With the place
    still in the list nothing flies, whoever is there now. Core flew nothing (`FightMenu.AimFlightFrom`).
  - In attack mode a done Target leaves the result = the candidate and its square (Core left it empty; nothing
    reads it there). A Target whose attack does not end the actions also leaves it set while Aim goes on; Core has
    none then (unread).
- **The extra cases (s125)**: `aim-oracle-extra.json` (written beside the fixture by the same script; seeds 0xA134 /
  0xA135 / 0xA136, 400 a kind): the three kinds again with creatures **off screen** (the in-view test
  `tpov_0121:0761` answers 0 for a random set), the attack oracle's scripted **knock-out** of the aimer (a hit's
  trigger 2 / 3) and **revival** of creature 1 (trigger 0x0D), mostly attacks with a long reach and keys that take
  Target more often (target: 28 knocked out, 54 revived; walk 6 / 12; aim 12 / 27). No difference from Core. The
  program's off-screen facing (the bug Core fixed, "The attack") is put back by the test in `Fight.DefenderTurned`
  for the creatures off screen, so the notes, backstab tests and turns after it compare as the program ran them
  (without that 25 / 35 / 73 cases differ).
- **Not reachable, read from the callers (s125)**: Aim has two callers, the turn menu `tpov_0057:0509` with the
  constants (0xFF, 1, 0, 1) and the cast's aim `:2060` with attack mode 0; the walk `:3395` is called only by Aim
  (`:3cd2`, `:3dac`) and Target `:31d8` only by Aim (`:3d19`) and the walk (`:37a0`). So attack mode never comes
  with square mode, and Target is never run on a bare square (a nil creature). The candidate list `:388f` is the
  target list `tpov_011c:08d8` around the aimer's own square with range 0x7F and both sides: the aimer is in it
  (first, at distance 0: every oracle case), so it is never empty.
- **The step byte's first value (DOSBox-X, s125)**: probe `tools/dosbox/aimprobe.s` (`dosbox-trace-method.md` "Aim
  residue probe") at Aim's entry, the dragon fight of the cone probe with spells given to every member.
  - The menu's Aim (BP 3D84): **0x73 at the first Aim of every turn** (10 turn starts, six members, three rounds,
    before and after the dragon's turns). The cell is written by nothing between two Aims of one turn: Aim, Exit,
    Aim: 0x73 again; after Next, Exit: 1; Prev: 0xFF; Next, Manual, Exit, Exit: 0; Center: 0; and View, Move
    (Escape) or Use between the two Aims leave it (1 stayed 1). 0x73 as a step goes to the list's first entry (the
    aimer) from anywhere in a list shorter than 116, so a do-nothing first key stays on the aimer; `a`, Next, space
    showed the third candidate.
  - The cast's aim (BP 3CD6, another cell): **0x1C at the first aim of every Cast** (Sleep three times, Charm Person
    twice); through the abort question's No it keeps the last aim's step (Next 1, Prev 0xFF, Center
    0, Exit alone unchanged). 0x1C goes 28 candidates on in a list of 29 or more, else to the first entry.
  - Core: `FightMenu.AimStepAtTurnStart`, `CotabAimStepAtCast`; one cell for the turn's menu Aims, one for a cast's
    aims (`original-bugs.md`).
  - **The three other paths (DOSBox-X, s127)**, the same probe and fight, every member with Stinking Cloud,
    Fireball, Sleep, Magic Missile (`CHRDATAn.SAV` 0x1E–0x21 = 34, 47, 21, 15) and a readied Wand of Magic Missiles
    (`SAVE/CHRDATAn.SWG` = ITEM4.DAX block 32 record 7, +0x2A..+0x2D zeroed, +0x34 = 1):
    - **An item's aim** (Use; BP 3B92 from the menu's Use, BP 3A56 through View, Items, Use): **0x74** every time
      (the menu's Use three times over two boots and two members, the View path once); kept through the abort
      question's No, Next 1, Prev 0xFF as a cast's. 0x74 goes to the list's first entry (the aimer) in a list
      shorter than 116. Core: `FightMenu.CotabAimStepAtItem` (`PickForItem`).
    - **A cast begun earlier** (Fireball, casting time 3: "begins casting", then the turn's start casts it; BP 3CFE,
      the cast from the list is BP 3CD6): **0x1C**, as a cast from the list. Core had this already (`CastNow`).
    - **The menu's cell after Cast**: a finished or aborted cast ends the turn, so the only way back to the menu is
      Exit from the spell list, and **Curse's spell list writes 0x1C over the menu Aim's cell**: Aim, Next, Exit,
      Cast, Exit, Aim: 0x1C (not 1); Cast, Home, Exit, Aim as the turn's first Aim: 0x1C (not 0x73); Aim, Prev,
      Exit, Cast, Down, Escape, Aim: 0x1C (not 0xFF). So after a look at the spell list a do-nothing key at Aim no
      longer repeats the last step: it goes to the first entry (28 on in a list of 29 or more). Core:
      `FightMenu.CotabAimStepAfterSpellList`, set by `Cast` once the list has been shown
      (`FightMenuTests.The_spell_list_and_an_items_aim_leave_their_own_step_bytes`). PoR's list leaves the cell
      alone (`combat-menu.md` "Aim").
    - The item's Aim menu comes up with **Prev** lit, not Next (both Use paths; the Items menu's lit entry, Use, was
      its second). Settled s130: the Aim menu is the menu routine on the cell shared with every other menu (as PoR's,
      `combat-menu.md` "Menus": an item's aim opens on the cell the Items list left, its 2nd entry), and the Items list's
      hotkey U leaves the cell on Use, the 2nd entry, so the Aim line "NEXT PREV MANUAL TARGET CENTER EXIT" opens with
      PREV lit. The Client does the same with no change (run on Xvfb s130, save D with a readied wand: PREV inverse;
      `CotabItemAimTests`, private fixture `tests/fixtures-private/cotab/wand-fight`).
- PoR's 0x15D53 is the same routine (read in `por13` and run in DOSBox-X s125: `combat-menu.md` "Aim", the step
  byte): its space and Return make the last step again, its cell holds 0x73 at a turn's first Aim too. PoR's Target
  0x15438 was read for the square: it stores the creature's own square (0x31321 / 0x31349) as Curse's `:31d8`
  does, so the s124 fix in the shared `FightMenu.Manual` is PoR's behaviour too (read, not run).

## Not ported

- The calls out of the AI and the menu listed under "The monster AI" and "The turn menu".
- The calls out of the terrain `tpov_00e3:0e47`, compared s112 by reading (cotab13 against por13) and **run s117
  under the oracle** (`cotab_moves_oracle.py` kind `terrainfull`, 600 cases, 99 with a cloud effect or a death;
  `CotabMovesProgramTests.Terrain_with_its_callees_matches_the_program`: `:22e1`, `:13f0`, `:00c7` with the handlers
  of 0x1E / 0x1F, `:0014` with `:15ab`, the trigger lists and the map removal run as they are, the saving throw
  scripted, the stat recalculation `tpov_00ed:0c20` logged, DS:4FD3 = 5; records, effect lists, combat records,
  cells and RandSeed after all match, no port difference):
  the effect with its message `tpov_00e3:22e1` (PoR 0x2C540) differs only in the old record's removal (Curse: whenever
  it has minutes left; PoR: when the new duration is longer, or permanent), which Core follows
  (`EffectHandlers.AddEffectWithMessage`, `Cotab`); the effect add `:13f0` is PoR's 0x2BD3C on Curse's list head +0xF2
  (append at the tail, 9-byte record: id, minutes, param, flag); the drop `:0014` is PoR's 0xECB3 on Curse's offsets
  (0x195 / 0x196 / 0x1A4, statuses 6–8 kept) with Curse's own drop `:15ab` (the 19 ids at DS:0A32 and the 0x4D / 0xB3
  side change, `EffectHandlers.RemoveEffectsHp0`), then trigger class 0x0D, the map removal when out of play, and the
  party list unless DS:4FD3 = 5; the handler call `:00c7` is the table DS:6FBF + 4·id, or the item handler DS:720C
  while DS:759C is set (`CotabItemHandler`). No difference from Core found. (With DS:4FD3 ≠ 5 the oracle's death
  leaves the map as it is: the removal is the fight's.)
- Curse's handler table (DS:6FC4, built by `tpov_0064:2ad8`) is read whole and matched under emulation
  (`cotab-spells.md` section 10, `cotab_handler_oracle.py`): every id runs Curse's own routine, or Core's PoR handler where
  Curse runs the same code; the eight ids `tpov_0064:2ad8` leaves alone are the monsters' specials that
  `tpov_00c2:658f` sets, ported with the rays 0x57 (s110, section 10 "The specials").
- (Settled since.) What fills the cloud lists: Curse's own Stinking Cloud and Cloud Kill, ported (`cotab-spells.md`
  section 14, section 15; `EffectHandlers.CotabClouds` / `CotabClouds2`). Handler 40 still ends a cloud as PoR's when Curse's list
  has no match.
