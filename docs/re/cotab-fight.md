# Curse of the Azure Bonds: the fight (DOS v1.3)

Curse's fight loop (`tpov_0057`) and fight start with the arena (`tpov_005d`) against Pool of Radiance's (GAME.OVR
0x9807–0xAA81 and 0xC5D1–0xE55E; `combat-format.md`, `combat-map.md`). Read in the `cotab13` and `por13` Ghidra
projects (session 101); the arena builders and the turn menu confirmed under emulation. Core runs a fight as Curse's with
`FightProgram.Cotab` (`Fight.Program`, set by Curse's kit `CotabFight.Kit`); everything not listed here as Curse's
still runs PoR's routines on the Curse record `[?]` (see "Not ported").

Both the turn menu ("The turn menu") and the monster AI ("The monster AI") are ported; what each still calls as
PoR's port is listed under it. The game host builds Curse's fight since s101 (see "In the host").

## The fight, top level (`tpov_0057:0100`, PoR 0x9881)

As PoR's: DS:4FD3 (game mode) = 5, the fight start, then rounds until a side is empty. Two additions:

- DS:4FE2 = 0 at the start (`tpov_005d:1c3b`'s first store) and 1 after the clean-up. Its only reader is the text
  printer `root:50ae`, which waits (game speed × 3) after each character while it is set: text in a fight prints
  without the per-character delay. Display only.
- DS:72BC = 0x8D in the fight, 0xC2 after it (PoR 0x68 / 0x96 at DS:6B86): display.

## The round, the turn, the end of round

- **Next creature** (`:01bc`): PoR's with the Curse record offsets (links +0x189, combat record pointer +0x18D).
- **Turn** (`:0281`, PoR 0x99FD). As PoR's (combat record +0x0F, +0x12, +7 cleared; trigger 7; initiative 20 → 19;
  current creature), then:
  - a hostile creature (+0x197) sets DS:7600 = 1 only when one of its cells is in view (`tpov_0121:0761`, PoR
    0x30E54); DS:7600 = 1 for the party. Its readers draw (`tpov_0121:0b3f`, `:1356`) and the attack sets it to 1
    (`tpov_008d:19db`): display.
  - the stat recalculation is Curse's `tpov_00ed:0c20` (`EclVm.CotabStatRecalc`, passed as `FightKit.Recalculate`);
    DS:75FF = 1 (display), the panel `tpov_00ed:0a2d` (PoR START 0x1583).
  - trigger 0x0F, then **trigger 0x15 when the combat record's byte 0 (spell cast) is 0**, then the AI (record
    +0x198, PoR +0x10F) or the menu.
- **End of round** (`:09b3`, PoR 0xA087): the clock (`tpov_00b6:03fa`), DS:75A7 (round) + 1, the enemy HP
  percentage, per creature trigger 0x13 and `tpov_00e3:0e47(0, creature)` (PoR's end-of-round creature with one more
  argument `[?]`), the dying count (status +0x195), the bandage check `tpov_00ed:335f`, the team count. The fight is
  over when a side is empty **or when DS:75A8 ≤ DS:75A7** (bytes). The continue question is asked when the party side
  is left, the enemy side empty and DS:4FD5 (the demo flag) is 0 (PoR: DS:49F4, never set).
- **The no-attack limit**: DS:75A8 = 15 at the fight start and DS:75A7 + 15 at every attack (the first store of
  `tpov_008d:19db`, PoR's MakeAttack 0x13F41). So a fight in which no attack is made for 15 rounds ends
  (`Fight.CotabIdleRounds`, `FightState.RoundLimit`). What the after-combat step makes of a fight that ended with both
  sides standing is Curse's `tpov_0045` (not ported) `[?]`.
- **Clean-up** (`:004b`): frees two cloud lists of 0x1E-byte nodes, DS:7575 (PoR's DS:6DBB, 0x13-byte nodes) and
  DS:7579 (a second area spell's: `tpov_00c2:4f95` builds it, `tpov_0064:1ab9` reads it; not ported `[?]`), and the
  arena.

## The fight start (`tpov_005d:1c3b`, PoR 0xE402)

As PoR's (cells cleared: DS:75F4 quick magic, DS:75A7 round, DS:6FB9 attack roll, DS:6EAB bodies, the cloud lists,
DS:6528 the thrown item; $7F33 = 0), with these differences:

- DS:75A8 = 15 (above), DS:72AA / 7288 / 728D = 0xFF and one more display buffer cleared (display).
- **No clamp of the morale threshold** ($7EC6, zone 1 + 0x58C) to 100: PoR's 0xE48C–0xE4AD has it, Curse's none. The
  creature records (`:10e0`) read it as it stands (`EncounterHost.StartFight`).
- For every creature, **trigger 8 and then trigger 0x16** (PoR: 8 only).
- The arena (`:1030`): the 3D arena while the area word 0x1CC (VM $4BE6, the view flag) is not 0, else the
  wilderness (PoR: DS:49FA = 1).
- Placement (`:1380`, PoR 0xDB48): PoR skips the 3D walls while DS:49FA > 1; Curse skips them while DS:4FD3 = 3,
  but the fight has set DS:4FD3 = 5 before its start, so Curse always reads the walls of the map buffer, outdoors the
  map last loaded. The rest is PoR's (`:1233` takes `tpov_0121:0d04`, the probe with two more out-arguments).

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
by GETTABLE to 4..31 or 255 `[?]` for 255), and three builders in this order:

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
| `:060b` spell choice | 0xB105 | the list is record bytes 0x1E + 1 … 0x1E + 0x53 (83 bytes; slot byte 0x1E itself is not read). Pending spells (bit 7) are taken as PoR's are: the same fix applies (`original-bugs.md`) | `CastSpell` |
| `:073b` step test | 0xB235 | Curse's probe (`tpov_0121:0d04`, below); a terrain of cost 0xFF (DS:26A4) → no; the need (cost × 2, × 3 diagonally, byte) is compared with the movement (+6) where PoR compares the cost; a cell of 0x1E needs movement + 1 unless the creature has one of effects 0x20, 0x1E, 0x6F, 0x7D, 0x81, 0x3F, is forced to flee (+0x10) or makes a saving throw (type 0, no modifier, rolled last); a cell of 0x1C needs movement + 1 when the highest level (+0xE5, signed) is under 7, none of 0x81, 0x6F, 0x85, not forced to flee and no 0x7D (no throw) | `CanStepCotab` |
| `:09d1` one step | 0xB3B2 | it stays (finish) also when an NPC (+0xF7 > 0x7F) rolls 1d100 with the enemy-side HP % (DS:75F3) > roll + morale (DS:6FBC) and it is not hostile = 1; a magic-user that is not fleeing stays only without body armour (readied slot 2, +0x159; PoR: always); the direction to the target is Curse's own `tpov_008d:29bc` (below); the fleeing direction reads DS:722B; after the facing the free attacks (`tpov_008d:0954`), and the move (`tpov_008d:0748`) **only while +6 ≠ 0**, then `tpov_00e3:0e47(1, c)` | `MoveStepCotab`, `StaysCotab`, `IFightMoves.StepAiCotab` |
| `:0db1` move / attack | 0xB6FC | after trigger 0x0E a party-side creature (+0x197 = 0) bandages the first dying party member (`tpov_00ed:335f(1)`: PoR's Bandage 0xA806 with its message) and has initiative 0, which ends its move and attack. DS:480A = 0 is stored and never read | `BandageCotab` |
| `:11f7`, `:1269`, `:137f`, `:1535`, `:1673`, `:1bcb` | 0xBB0F, 0xBB81, 0xBC97, 0xBE4D, 0xBF8A, 0xC4E2 | record offsets, table bases (base items DS:5D10), cells only; morale's threshold is Curse's $7EC6 (`EncounterHost.ReadCell`) | PoR's code on the Curse layout |

**The probe** `tpov_0121:0d04` (PoR 0x313F3, `CombatMap.ProbeCotab`): the same walk over the footprint cells (slot cells
DS:66BD + 4k, grid DS:6871, arena DS:6EAC), but a cell of terrain 0x1E or 0x1C sets a flag of its own (two more
out-arguments) and does not enter the terrain choice; PoR lets 0x1E override the terrain. Off the arena still gives 0.

**The direction** `tpov_008d:29bc` (new in Curse, `CombatMap.DirectionTowardCotab`): from the two slot cells, dx =
|tx − x|, dy = |ty − y|, a = dx × 0x26A div 256, b = dx × 0x6A div 256; the first d = 0..7 that holds: 0 ty ≤ y, dy ≥ a;
1 ty ≤ y, tx ≥ x, b ≤ dy ≤ a; 2 tx ≥ x, dy ≤ b; 3 ty ≥ y, tx ≥ x, b ≤ dy ≤ a; 4 ty ≥ y, dy ≥ a; 5 ty ≥ y, tx ≤ x, b ≤ dy
≤ a; 6 tx ≤ x, dy ≤ b; 7 ty ≤ y, tx ≤ x, b ≤ dy ≤ a (the same cell: 0). PoR's AI aims with the cone test 0x14E38.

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

**Not ported, PoR's ports on the Curse record `[?]`**: the target search `tpov_008d:3e44`, can-target `:1143`, turn
undead's target test `:1433` and turning `:1228` (which reads the cleric level: the old cleric level the test above
admits is not used there `[?]`), the cast `:276d` and the item use `tpov_00af:2478`, the effect search `tpov_00ed:2345`,
the enemies-within-range count `tpov_00ed:25e0`, the target list `tpov_011c:08d8`, the free attacks `tpov_008d:0954`
and the move `:0748` (CHANGED-logic), the attack `:19db`, the sweep `:0f3d`, the movement rate `:0124` / `:2e8f`,
and `tpov_00e3:0e47(1, c)` after a step (PoR's terrain effects 0x2B9D1 stand in).

## The turn menu (`tpov_0057:03ec` and its routines, PoR 0x9B21–0xAA81)

Core `FightMenu`'s Curse branch (`Fight.Program == FightProgram.Cotab`); PoR's code path is unchanged. Confirmed
under unicorn (`tools/scripts/cotab_menu_oracle.py`, private fixture `cotab/menu-oracle.json`,
`CotabMenuProgramTests`): "menu", 400 cases of `:03ec` with `:0788`, `:132f`, `tpov_00ed:27e4`, `tpov_00fe:13d1` and
the attacks-left recalculation `tpov_008d:0dd4` run for real, the menu routine scripted and the entries' routines
trapped (the menu lines, the keys, the order of the calls, the records, the combat records, DS:75F4); "move", 400
cases of Move `:0b26` with its key, the cost table DS:26A4 read from the program and the probe, the flee, the
put-back, the attack by moving and the step's routines scripted (the calls in order, done, records, combat records);
"done", 400 cases of `:1003` with `:11fa`, Guard `tpov_00ed:2833`, `:27e4`, the bandage `tpov_00ed:335f` and the
weapon tests `:2fe4` / `:3027` run for real (no items: Guard always shown); "keys", the menu routine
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
  Curse module carries it yet, so the Client's Alt-X is off on Curse `[?]`), then the redraw, done; on failure the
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
(shown without a ranged weapon or with a throwable one) `tpov_00ed:2833` (end of actions, +7 = 1, message), Delay +3 =
1, Quit, Bandage (`tpov_00ed:335f(1)`: the first dying party member in list order, status 4, combat +0x0E = 0, its
message), Speed (Slower while < 9, Faster while > 0), Exit. Quick: +0x198 = 1, a remembered target (+0x0A) of the
creature's own side forgotten.

**Client.** On Curse the fight menu takes the cursor keys, the keypad and the top row's digits as steps (answered as
`CombatChooser.AnswerStepNorth − d`, `FightMenu.Step`), ',' / '.' move the lit entry, and Move reads the top row's
digits too (`CombatScreen.CotabStep`). The pad keeps its D-pad on the lit entry and steps with the right stick's
diagonals; the pad and the mouse reach every step through MOVE, which is the same routine reading its first key
itself, so the state after "Move, then a direction" equals the direct step. Alt-M / Alt-Q keep their bindings (Alt+M,
Alt+Q, the triggers). Seen in the Client on Xvfb in s101 (the brawl: Curse's five-entry menu line, Alt-Q).

**Still PoR's under the Curse menu `[?]`** (each called as Core's PoR port on the Curse record):

- Aim `tpov_008d:3b25`: one more byte argument (the menu passes 1; its meaning not read `[?]`), a candidate list of
  its own, and the cursor keys at its menu go straight to the cursor walk (`2a05:3395`); Core's `Aim` is PoR's
  0x15D53.
- View / Use: Curse's item screens `tpov_00af:0b70` / `:1583` (`IFightItemScreens`, PoR's).
- Cast `tpov_008d:276d` and Turn `tpov_008d:1228` (`TurnUndead.Run` with PoR's table and level byte).
- The step: `tpov_008d:0954` (free attacks), `:0748` (the move; 150 → 194 instructions in the ledger: it may charge
  the terrain × 2 / × 3 where Core's `FightMoves.MoveOne` charges a flat 2 / 3), `tpov_00e3:0e47` (terrain) through
  `IFightMoves.Step`; the probe `tpov_0121:0d04` and the put-back `tpov_0121:115a` through `IFightMap`.
- `tpov_00ed:0bdb` (helpless: effects listed at DS:27CC) as `FightRules.IsHelpless` (the oracle's creatures have no
  effects, so its answer was always no).
- The attacks-left recalculation `tpov_008d:0dd4` (CHANGED-logic in the ledger: Curse's trigger list 0x12 through
  `tpov_00e3:0414`, the ammunition limit) as `FightRules.RecalcAttacksLeft` with PoR's trigger and the s86 fix: the
  oracle ran it for real but with no items, no effects and combat +8 = 0, so none of those paths was compared.

## Not ported (each `[?]`)

- The calls out of the AI and the menu listed under "The monster AI" and "The turn menu".
- The attack `tpov_008d:19db` beyond its first store (its item copies DS:6528, the hit handlers), the end-of-round
  creature `tpov_00e3:0e47`, the bandage check `tpov_00ed:335f`, Curse's trigger lists other than 12 and 16
  (`tpov_00e3:0414`; triggers 0x15 and 0x16 run what the effect engine has for them).
- The second cloud list (DS:7579).
