# Pools of Darkness (DOS v1.10): the fight's AI aiming, target pick and menus

PoD's own parts of the fight's AI, targeting and menus in the units `tpov_00a1` (Curse's `tpov_008d`, SotSB's
`tpov_00c9`), `tpov_0130`, `tpov_0135` and the fight rows of `tpov_00ec` (session 176, lane D). Ported in
`GoldBox.Core.Game.PodAim` (`PodAim.cs`, `PodAim.Pick.cs`); confirmed by `tools/scripts/pod_combat_ai_oracle.py`
(run with `python3 -P -E`; private fixtures `tests/fixtures-private/pod/program-v1.10/combat-ai-*.json`) in
`PodCombatAiProgramTests`. The AI's cast choice, morale, weapon worth and readying are in PoD's `tpov_0062` (Curse
`tpov_005a`, SotSB `tpov_0090`), outside these units.

Memory used here (DS = paragraph 0x9E7): the creature list head DS:9CF2 (next +0x1E3), the current creature DS:9CEE,
the slots DS:A583 + 4k (pointers) and DS:9EF1 + 4k (x, y, -, icon size; the slot count DS:9EF4), the area search's
list DS:A6E2 + 3k (count DS:A6E4), the spell table DS:651A + 16·id (the 16 fields of Curse's and SotSB's table), the
pick's list DS:AD3B + 4k (count DS:AD3A), the several-targets flag DS:A7DC, the aimed square DS:AE5B / AE5C,
RandSeed DS:7DD8. Record offsets (510-byte record): effects +0x143 (id +0, next +5), the combat record pointer
+0x1E7 (target +9: SotSB +0x0A), in play +0x1EE, side +0x1EF.

## 1. The worth of a target (`tpov_00a1:3e58`)

(target, spell, side) → signed byte: −10 when the target's side is not the one asked; else 1 (worth it) or 0. The
per-spell tests are in `PodAim.Worth`'s comment (a case chain over 30 spell ids, the rest by the spell's effect, table
byte 10). A worth of 1 drops to 0 when the spell's level (byte 1) is under 5 and the target carries 0x39, under 4
and it carries 0x3F, or its byte +0x1EB is above 0x32. Spell 1 asks the enemies-within-range count `tpov_00ec:2a6f`
(seam here); spell 0x2A tests the current creature, not the target. 800 cases.

## 2. Worth round a target (`tpov_00a1:41ef`)

Called by the AI's cast choice (`tpov_0062:0471`). Side: the target's own when the spell's byte 14 is 0, else the
other. No area (byte 6 = 0): the target's worth. Else the area search `tpov_0130:08d7` round the target's square
(radius the spell's range `tpov_00bb:0d5b`, the target's icon size) and the worth of each listed creature in order
until one is above 0; the answer is the last worth (0 with nobody listed). 600 cases.

Original bug (fixed, `original-bugs.md`): the walk reads the list DS:A6E2 afresh each step (the count copied once), and
the worth of spell 1 (whose game row has an area) runs the side search `tpov_00ec:2a6f`, which rebuilds that list
round the creature being judged; the rest of the walk then reads that creature's enemies within 1 square instead of
the creatures round the target. The port walks the list it was given; the oracle traps `2a6f`, so it pins the fixed
walk.

## 3. The AI's area aim (`tpov_00a1:4334`, new in PoD)

The AI aims an area spell (byte 6 = 8 + r) at the square that catches the most worth. r = byte 6 − 8, one less for
spells 0x2F and 0x73 when byte 0x21 of the global area ([DS:87F8]) is 0. R = r + range, capped at 0x12; when capped,
the grid is centred on the current creature's target instead of on the current creature. a = R − r. A 37 × 37 signed
byte grid (GetMem 0x559) round the centre takes, for every creature in play within ±R of the centre (±a for 0x22 and
0x65, the set at CS:42F4), its worth (side from the current creature, as in section 2) on each square that would catch
it: rows −r..r (0..r for 0x22 and 0x5B, the set at CS:4314) and in each row the columns x ± the half-width
DS:0A9E[3·row + r] (x .. x + half-width one way), clipped to ±a. Then, x outer and y inner over ±a, a square whose sum is
above the best, or equal and above 0 with a 25 % chance (`tpov_00ec:0000`, Random(100) < 25), on the map (x 0..0x31,
y 0..0x17) and in sight from the current creature (`tpov_0130:03ec`, the range asked again for each) becomes the best.
Found when the best is above 0; the result names no creature. 700 cases; and 700 more end to end with the real sight
walk `tpov_0130:03ec` on made-up arenas and terrain rows (`pod_combat_ai_oracle.py` gridsight,
`PodAreaAimSightProgramTests`).

- The half-width table is program data: DS:0A92..0AAA is what r 0..3 reads (r 1: 1, 1, 1; r 2: 1, 2, 2, 2, 1; r 3:
  1, 2, 3, 3, 3, 2, 1); the kit carries it (`PodAim.AreaShape`, `FightKit.PodAreaShape`: from the program, or a module's `rules/recalc.json`; a module
  imported before s232 lacks it, and its computer aims areas as single columns until it is imported again). The game's area spells have byte 6 = 9..0x0B
  (r 1..3); (machine artifact, s193) r 4..6 (byte 6 = 0x0C..0x0E, no game spell) would read past the table into text.
- (Machine artifact, s193.) A byte 6 of 8 on 0x2F or 0x73 would make r = −1 and read past the grid; the game's rows are 0x0B (r 3), so
  the port only guards the index.

## 4. The target pick (`tpov_00a1:1f46`, aim `:1e3e`, AI creature aim `:1cf8`)

SotSB's pick (`sotsb-party.md` section 4b) with these changes:
- The AI's aim: for no area, or byte 6 = 8, `:1cf8`: the target search `tpov_00a1:3b4f`(creature, range, 0, 1, own
  side when byte 14 is 0) and the target it leaves, taken only when its worth (section 1) is above 0; for any other
  area the area aim of section 3 (no creature). The player's Aim `tpov_00a1:3713` as SotSB's.
- Budget mode (5): the caster is not refused (SotSB refuses it); the budget of 0x4F is the casting level
  `tpov_00ec:2d90`, else 2d4 (`tpov_00e2:1374`); costs by size +0x131 / level +0x138.
- Pick-count modes: only 0x17 and 0x31 refuse the caster (SotSB also 0x5E); a repeat costs the AI a pick, the player
  none (the line at CS:1F2F for the caster, CS:1F19 for another).
- Mode 0x0F with no target: the area search's radius is byte 6's high four bits (SotSB 0).
- After every successful aim in modes 5 and the pick counts, the view is centred on the aimed creature
  (`tpov_0135:0429`).
900 cases (player and AI, all five mode groups).

## 5. The target test and the target search (`tpov_00a1:0fae`, `:3b4f`)

The target test (own side, defender, attacker): nil no, itself yes; else DS:A7DA := 0, the defender's effect trigger 1
(`tpov_00e2:04dd`) with the attacker as the current creature; a same-side defender is refused unless the own-side flag
is set; else the attacker's trigger 0 with its target set to the defender for the call. Yes when DS:A7DA stays 0.

The search (own side, new target, relaxed, range, creature): the target is kept unless a new one is asked, it is on
the creature's own side (the flag does not change this test), out of play or refused by the test. Without one, up to
two passes (the second with the arena's obstacle byte [DS:A6E0] + 6 = 1 unless a new target was asked): the list of
the other side (own side: its side) within range (`tpov_00ec:2a6f`, DS:AE8E), one roll 1d(count) for the start, then
at most count looks going round the list: an entry left is taken when relaxed with obstacles ignored, or the test lets
it; else it is struck out, and the walk starts over at entry 1 (the program's scan for an entry left reuses the walk's
index; when none is left the pass ends). SotSB and Curse make up to 20 random tries instead. The obstacle byte is 0 at
the end. 900 cases; the pick (section 4) now calls it (new target, not relaxed).

## 6. A paladin's command of NPCs (`tpov_00a1:4943`, nested `:48b2`; new in PoD)

Run at the fight start (`tpov_005f:010e`). First, autocombat (+0x1F0): a creature of the party's side (+0x1EF = 0) is
under the AI when it is an NPC (+0x147 above 0x7F), otherwise not; every other creature is. Then for every party
character who is no NPC, has a paladin level (`tpov_0102:1276`(3, creature): the higher of the current and the former
class's level) and a status (+0x1ED) of 0, each party NPC still under the AI, with a status of 0 and Intelligence
(+0x13) above 3, comes under the player's command when 1d100 is below the chance: by paladin level 0 → 0, 1 → 20,
2 → 40, more → 80, plus 5 × (Charisma − 13) for a Charisma (+0x1B) of 14 or more. Ported as `PodLeadership.Apply`;
700 cases.

## 7. One side within range (`tpov_00ec:2a6f`)

(own side, range, creature): the area search round the creature's square (radius the range, no cone, its icon size)
kept to the other side (own side: the creature's), in order; the count is the answer and the slots go to DS:AE8E.
For a carrier of effect 0x5B the first entry that is the lure (DS:AEEA) changes places with the first. (Read, not open.) Its one
reference in GAME.OVR is this compare and the expanded GAME.EXE has none, so nothing writes it (SotSB's DS:8E23 is the
same): the lure never acts. Ported as `PodAim.NearList`, the default of the worth's and the search's
list; 700 cases.

## 8. Small rules (`tpov_00a1:2939`, `:29d4`, `:2a57`)

- `:2939`, the enemy side's HP percentage DS:AED9 (morale reads it): Curse's and PoR's sum (side 1; HP of those in
  play over the maximum HP of all, (20 · cur, 16 bits) ÷ max × 5, left as it is when max is 0) leaving out the
  creatures whose status (+0x1ED) is 9.
- `:29d4`(creature), the highest movement (`tpov_00ec:12e6`) / 2 among the creatures in play on its other side.
- `:2a57`(attacker, defender), the ally check before an attack: yes when the defender is on the other side or under
  the AI (+0x1F0); else the yes / no question (`tpov_0108:2254`); yes sets DS:AE8C and byte 0x35 of the global area.
Ported in `PodFightRules`; 900 cases (300 each).

## 9. Icon cells and the slot map (`tpov_0135:0000`, `:04f4`, `:006a`)

PoD icons take up to six squares (Curse four): the table DS:3FC6 holds, per icon size 0..5, six (dx, dy) byte pairs,
a dx below 0 ending the icon (size 1: one square; 2: two high; 3: two wide; 4: 2 × 2; 5: three wide, two high).
`:04f4` clears the cell → slot map DS:A0A5 (50 × 25) and writes each sized slot into its cells, (y + dy) · 50 + x + dx
with no bounds kept, and the slot's screen offsets DS:A014 / A05C (square − the view origin [DS:A6E0] + 2 / + 3);
`:006a` writes only the offsets, sized or not. Ported in `PodCombatGeometry` for the fight kit's combat map; 400 cases.

## 10. The combat map unit (`tpov_0130`) and six-cell icons

The unit is Curse's `tpov_011c` on PoD's slots and icons (session 176, lane D2). Ported on `CombatMap` (`CombatMap.Pod.cs`),
taken when the map carries PoD's icon table DS:3FC6 (`PodIconCells`); then every icon loop of the map (the cell grid,
the probes, the target list) reads six cells per icon (`IconCells`), PoR, Curse and SotSB keep four. Confirmed by
`tools/scripts/pod_combat_map_oracle.py` (made-up arenas, terrain rows 0..15 and slots; fixtures
`combat-map-*.json`) in `PodCombatMapProgramTests`.

- `:0000` the sign of a word (−1, 0, 1); `:01a0` starts a line, `:0247` steps it: Curse's line (`FightSpells.CotabLine`;
  error 0 at the start, the major axis x when |dx| ≥ |dy|, distance 2 a step and 1 more when the minor axis steps,
  the direction DS:3DAE by (dy + 1) · 3 + dx + 1, the same nine bytes). 200 lines walked to their end.
- `:0549`(x, y, tx, ty, dir), the cone test: Curse's (`CombatMap.IsDirToward`; 0 when either square is off the map
  x 0..0x31, y 0..0x18; 0xFF counts as 8, always yes; DS:3EAC / 3EB5 are the step tables, the
  dy table's last four bytes being the terrain table's row 0, DS:3EBA = 01 00 FF 00). 600 cases. (Machine artifact, s193:) a
  direction 9..0xFE returns a stack byte (no caller passes one; no here).
- `:03ec`(x, y, var tx, var ty, var range), the sight walk: the line from (x, y) to (tx, ty); the height is the sight
  height (terrain byte 1, DS:3EBB + 4t) of the start square. A second line from (0, height) to (the longer side,
  height) is stepped with it and its y read as the height on each square: with both ends at the same height it stays
  the start square's (the disassembly reads the same square for both). On each square, from the start: when the
  arena's line mode (+6) is 0 and the square's blocking height (byte 2) is above the height, or the distance (a byte)
  is above 2 · range + 1 (a word, unsigned), the walk stops: tx, ty := that square, range := the distance, no.
  Else at the line's end range := the distance, yes. PoR's `CombatMap.WalkLine` uses PoR's line (other distances);
  Curse's cone walk `FightSpells.SightWalk` is this one without the outputs. 700 cases (line mode 0 and 1, ranges 0,
  small, 0xFF and 0x7FFF..0xFFFF).
- `:08d7`(x, y, range, filter, size), the area search: for each slot 1..DS:9EF4 with a size, each of its six cells
  j (outer; x below 0 skipped) against each of the viewer's six cells k (inner; the icon cells `tpov_0135:0000`): in
  the cone `filter` (`:0549`) and an open sight walk (`:03ec`, range as given) from the viewer's cell to the slot's;
  the slot is listed (DS:A6E2 + 3i: slot, the shortest distance, a direction; count DS:A6E4) when any pair is open,
  the direction `filter` when below 8, else the first d = 0, 1, … whose cone holds the shortest pair. Then the sort
  `:002e` (Curse's: an exchange sort, i before j unless j is nearer, or as near with a lower direction of no higher
  parity). The viewer's own slot is listed with distance 0. 600 cases (sizes 0..5, squares at the map's edges,
  filters 0..7 and 0xFF).
- `:0ba1` is empty.

`PodAim` now takes the search and the walk from the map when its seams are null (`AreaList`, `Sight`); in
`tpov_00a1:4334` the walk starts at the aimed square and ends at the current creature's.

## 11. The player's aim family (`tpov_00a1`): what is ported

- `:2720`(attacker, defender), the backstab test (Curse `tpov_008d:28d7`, SotSB `tpov_00c9:2783`): the attacker's thief
  level (`tpov_0102:1276`(6, attacker), asked always) above 0; no readied weapon (+0x1AB nil) or one whose type
  (+0x2E) is in the set at CS:2700 {3, 4, 0x11, 0x12, 0x13, 0x3F, 0x43} (SotSB's five and two more); then the
  defender's combat record +0x0E (attacks taken this turn) above 1, the distance `tpov_00ec:2c22`(attacker, defender)
  below 2, the defender's size (+0x131 AND 0x7F) below 2 and the direction `tpov_00ec:36c5`(attacker, defender) equal to
  the defender's facing (combat +8). Ported as `PodAimRules.IsBackstab`; 900 cases (`pod_player_aim_oracle.py`,
  `PodPlayerAimProgramTests`).
- `:3713`(creature, range, attack mode, squares allowed, creatures allowed, var done, var result), the player's Aim
  (Curse `tpov_008d:3b25`, SotSB `tpov_00c9:37db`) with its nested routines, all sharing its frame: the list `:3586`,
  the step `:3344` (Ghidra splits off its tail as `:349f`), the menu `:2abb`, the walk `:2de8` (its tail `:30f0`)
  and the attack `:2ca5`. Ported as `PodAim.PlayerAimRun` with the host `IPodAimHost` (menus, drawing, the rules of
  other units). DS:AAE5 := 1; the result (7 bytes: creature, -, -, x, y) and done cleared. Range 0xFF is the
  readied weapon's DS:94E2 + 16 · type (none: 1); 0 or 0xFF → 1. The view centres on the aimer.
  - The list `:3586`: the area search from the aimer's square (range 0xFF, cone 0xFF, its size), kept to the entries
    the target test passes (own side no: other-side creatures and the aimer); the index 1, or the last entry that is
    the aimer's target (+9). Then the step with 0; a first pick other than the aimer sets DS:AB0D := 0xFF and
    DS:AAE5 := 4.
  - The step `:3344`(step): the entry's creature (nil: the aimer) and slot square (DS:9EF1 + 4 · slot); the index +
    step (a byte), 0 → the count, past the count → 1; the new entry's creature unless it is nil or its square has x
    or y below 0 (then the old stays), the cursor flown from the old square to the new (`tpov_00ec:1f07`). An empty
    list calls the run-time halt (machine artifact, s193, unreachable: the aimer always lists itself; the port keeps the aimer).
  - The menu `:2abb`: the distance is the sight walk from the aimer to the square with the line mode set to 1 for
    it (walls ignored, range 0xFF) halved; in attack mode the range line (root 047F:0354, row 0x17). Entries Next,
    Prev, Manual, [Target], Center, Exit; Target when range ≥ distance, the square allowed and: attack mode 0, a
    creature with creatures allowed or none with squares allowed; else not the aimer and no ranged weapon
    (`tpov_00ec:3280`), or one with ammunition (`:330e`) and no enemy within 1 (`:2a6f`(creature, 1, 0)) unless it
    can be thrown (`:32c3`). A creature on the square: its panel (`tpov_0135:141f`(c, 3, 1)) and DS:AEEF := 1 and
    shown (`tpov_00ec:0c95`). The menu routine `tpov_0108:1009` returns an entry's key, or with DS:AAE6 set the
    scan code.
  - Keys: Next / Prev step and make the square allowed again; Manual walks (below): when it took a target with the
    square allowed, it ends as Target (DS:AAE5 := 4, the result the walk's, done; attack mode 1: the attack); else
    the walk's square and creature stay, the aimer shown when no target was taken, DS:AAE5 := 3. Target: the result
    is the creature and square, done; attack mode 1 the attack (`:2ca5`); the aim ends either way (a refused attack
    redraws the square). Center redraws; Exit ends (not done). Extended: only Escape (0x1B) counts: the view on the
    square, the aimer's square redrawn, the aim ends. After Next, Prev or Target (the set CS:36F3 {0, 1, 3}) with a
    creature the square becomes its slot square. At the end in attack mode the text line is cleared (root 0142:0217).
  - The walk `:2de8`(…, x, y): DS:AEE7 := 1 while it runs; the cursor square drawn (mode 2), moved one step in the
    direction (8 none; DS:3EAC / 3EB5) and kept to x 0..0x31, y 0..0x18; its slot and terrain (`tpov_0135:060f`);
    allowed when the sight walk from the aimer (range 0xFF) reaches it (attack mode: the range line, or the line
    cleared when not); the creature there: the slot's, or on terrain 0x1F the last body of DS:A6A0 + 7k (count
    DS:A6DF) on the square; shown, else part of the text window cleared. Not allowed past the range or on terrain of
    cost 0xFF; with a creature, not unless the target test (own side yes) and creatures allowed, and in attack mode 1
    not on the aimer or a body, nor with a ranged weapon short of ammunition or with an enemy near and no throw;
    without one, unless squares are allowed. The menu is Target (allowed) or Exit; key 0 takes the creature and the
    square (done, the view on it); key 1 or Escape: not done, the result cleared and its square the start, the start
    redrawn and viewed; the extended arrows 0x48, 0x49, 0x4D, 0x51, 0x50, 0x4F, 0x4B, 0x47 give directions 0..7, a
    space redraws the square, anything else stands still.
  - The attack `:2ca5`(creature, target, 1, var done, var result): done := the ally check `:2a57` (section 8; the
    target in the first place, the aimer second); refused: the result cleared. Else the result is the target and its
    square, the square at the view origin + 3 drawn (mode 3), `:182a`(creature, target) sets up the attack and
    `:18b9`(creature, target, 0, ammunition, var done) makes it, the ammunition dropped when the weapon is ranged,
    loaded, throwable and the target at distance 1 (`tpov_00ec:2c22`).
  - Fixed (original-bugs.md): in attack mode Target is offered only on a creature, and an attack on no creature is
    not made; the program attacks a nil creature after a walk left by Escape (SotSB's fault too).
  700 cases, every host call compared in order (`player-aim-aim.json`); the 13 where the program attacks a nil
  creature are checked to make no attack.
- `:24cd`(spell, flag, var done), the fight's Cast (Curse `tpov_008d:276d`, SotSB `tpov_00c9:2558`) on the current
  creature: done := 0; spell 0 asks the spell menu `tpov_00aa:30f3`; a spell whose table byte 0x0B (DS:651A + 16 · id)
  is 0 cannot be cast in a fight (the message `tpov_00ec:1aac`, CS:24AE; no spell); flag 0 (the player) the cast
  screen (`tpov_00ec:324c`, DS:AEF0 and DS:AEEF := 1, the caster's panel and shown). With a spell, t = byte 0x0C div
  3: t = 0 casts now (`tpov_00bb:121c`(spell, flag, 1, var done)) and done := `tpov_00ec:2cf6`(caster); else done, the
  message (`tpov_00ec:1b08`, CS:24BE), combat +0 := the spell, the initiative (+3, signed) − t when above t, else 1,
  and the caster moves down the turn order DS:AEED + 4k from slot k = DS:B011 as SotSB's casting time does (each
  later slot whose creature's initiative is above, or equal and 1d2 = 1, moves up; the caster into the slot reached;
  DS:B011 − 1). The order ends at its first nil. Ported as `PodCast.Cast` (`IPodCastHost`); 700 cases.
- `:27fa`(attacker, defender, item), a missile's flight (Curse `tpov_008d:2bf1`, SotSB `tpov_00c9:2872`): the
  direction `tpov_00ec:36c5`(attacker, defender); by the item's type (+0x2E): 5, 7, 0x0C, 0x1E, 0x42, 0x4A, 4 (arrows)
  the picture 0x0D turned to the direction (`tpov_00ec:3e76`) and the sound DS:3E02, 1 frame, delay 10; 2, 3, 6 the
  picture 0x10 (`:1e6d`), 4 frames, delay 0x32; 0x1C, 0x1D, 0x43 the set 0x14 frames 0 and 1 (`:1cbc`), 2 frames,
  delay 10; anything else the set 0x13, 2 frames, delay 0x14; those three with the sound DS:3DFC (root 05A0:0000).
  Then the flight `:1f07` from the attacker's square to the defender's. Ported as `PodAimRules.Missile`; 400 cases.
- `:4c33`(…, var creature), the eye rays (a monster special; Curse `tpov_008d:42f2`), with the nested target search
  `:4aee`(new target) and ray flight `:4a85`. Up to four rounds; first the creature's target (+9) cleared and searched
  anew: `:4aee` sets a not-in-sight byte to 1, runs the target search `:3b4f`(creature, 0xFF, not relaxed, new
  target, not own side) and, found, the sight walk `tpov_0130:03ec` from the creature's square to the target's with
  the frame's distance word d as its range (written back) clears it. Each round: DS:A7D2 := 8; d := `tpov_00ec:2c22`
  (creature, target), asked with no target too; no target ends the rays. The first ray not yet used whose reach holds d:
  d ≤ 2 ray 1, ≤ 3 ray 2, ≤ 4 ray 3 (DS:A7D2 := 0x48), ≤ 5 ray 4: the message `tpov_00ec:1b08` (texts CS:4BB2, 4BDC,
  4C01, 4C1D), the ray (`:4a85`: picture 0x11, flight from the creature to the target, 1 frame, delay 0x1E); rays 1–3:
  the save `tpov_00e2:12c9`(target, type 3 / 1 / 0, modifier 0), failed: status 8 / 7 / 6 (`tpov_00e2:0000`, texts CS:4BCB,
  4BF7, 4C13); ray 4: DS:A7D5 := 0x42 and damage 2d8 + 1 (`tpov_00e2:13bf`, `:1d19`); then a search (not a new
  target). No ray in reach: the first of the spells 0x54, 0x37, 0x15 not yet cast is cast (`tpov_00bb:121c` with the
  not-in-sight byte as its done; DS:A7D5 := the spell). The rounds go on while some are left and there is a target.
  (Machine artifact, s193.) The first search's walk range is the frame's uninitialised word (the caller's leftover). The 500 cases answer
  alike with the stack filled 0x03, 0x7F or 0xEE (words 0x0303, 0x7F7F, 0xEEEE); filled 0 (range 0) 75 of them differ
  (the first target counts as out of sight). The walk stops past 2 · range + 1 (16 bits): a word whose limit lies
  below the longest walk on the map (small words, or one near 0x8000 / 0xFFFF where the limit wraps) would play
  differently; the port takes 0xFFFF (rule (b)). Ported as `PodRays.Rays`; 500 cases. Effect id 0x75 (the Beholder,
  the Elder Orb, the Death Tyrant: MON1SPC blocks 31, 94, 95) runs it in a fight since s188 (`EffectHandlers.PodRays.cs`,
  the host on the fight's own pieces; checked on Xvfb against DOSBox-X).
- `:3d7e`, Alt-X in a fight (Curse `tpov_008d:48d9`): only when ParamStr(3) equals the program's word at CS:3D65;
  then the message (CS:3D6A), and over the creature list every creature of side 1 leaves play (+0x1EE := 0, status
  +0x1ED := 6, its slot's size DS:9EF4 + 4 · slot := 0, the slot by `tpov_0135:0d1a`), each creature asked after
  (`tpov_00ec:2cf6`); the view redrawn (`tpov_0135:0a4d`(origin + 3, 0xFF, 8)). An enemy with no slot makes the
  program write the slot count (slot 0's size byte), not copied (as PoR's, decided s51). Ported as `PodAimRules.AltX`
  (the caller compares the parameter); 300 cases.

## 12. The combat view (`tpov_0135`): what is ported

- `:07d4`(row, column): in the 7 × 7 view when both are 0..6 (signed). `:0805`(all, creature): an icon of no size
  (also no slot: slot 0's size byte is the slot count) is not in view; else over its six cells (`:0000`) at the
  slot's screen offsets DS:A014 / A05C: all 0 yes at the first cell in view, all 1 no at the first one out; else the
  last cell's answer. The slot search `:0d1a` is PoR's and Curse's (`CombatMap.Slot`); `:0ca2` / `:0cca` / `:0cf2`
  read the slot's x, y and size. Ported as `PodCombatView.InView` / `IconInView`; 500 cases.
- `:08bf`(x, y, margin), the view scroll (Curse `tpov_0121:081b`): centre = the arena's origin (+2 / +3) + 3; margin
  0xFF is 0 and always scrolls, else only a square more than the margin from the centre on an axis does. x below
  centre − margin: the centre steps down while x is below it and it is above 3; above centre + margin: up while below
  x and below 0x2E; y the same with 3 and 0x15. The origin := centre − 3, the 49 squares redrawn row by row
  (`:010a`(y, x, row, column)) and the screen offsets rebuilt (`:006a`). Ported as `PodCombatView.Scroll`; 500 cases.
- The rest of the view is section 22 (`PodCombatScreen`).

## Seams left for the fight kit

`PodAim` takes these from the kit or the host (null = the stand-in named in its comment): the range
`tpov_00bb:0d5b`, the enemies count `tpov_00ec:2a6f` (default: its own `NearList`), the area search `tpov_0130:08d7` and the sight check
`tpov_0130:03ec` (default: the map's, section 10), the player's Aim `tpov_00a1:3713`, the view `tpov_0135:0429`,
the casting level `tpov_00ec:2d90`, the global byte 0x21 and the shape table DS:0A92..0AAA.

On a PoD map (`CombatMap.Pod`: set by the fight kit, or by giving `PodIconCells`) `BuildTargetList` runs PoD's search
(section 10), so its callers get PoD's line, and the probes `Probe`, `ProbeCotab` and `ScanSotsb` answer with PoD's
square scan `tpov_0135:0d94` (`CombatMap.ProbePod`, pinned by `pod_step_oracle.py`): its slot and terrain; the older
probes' cloud flags by the scan's last special square (stinking: PoD's Stinking Cloud 0x1D; cloudkill / Curse's 0x1C:
PoD's Cloudkill 0x1C; Blade Barrier 0x1B sets neither). The Aim's host calls that land on ported routines are carried by
`PodAimHostBase` (the view `:0429` / `:0a4d` / `:141f` on `PodCombatScreen`, the weapon tests and the distance of
section 14); the menus, texts, flight, enemies count and the attack stay with the kit or the Client.

## 13. The AI unit `tpov_0062` (session 176, lane C3)

PoD's AI unit (Curse `tpov_005a`, SotSB `tpov_0090`), ported whole in `GoldBox.Core.Game.PodAi` (`PodAi.cs`,
`PodAi.Moves.cs`) on the 510-byte record (raw offsets) and the 0x16-byte combat record (raw offsets below, our offsets
through `PodCombatRecord`). Every call out of the unit goes through `PodAiCalls` (one virtual per routine, its PoD
address in the comment; the defaults are stand-ins, all now wired by `PodKitAiCalls` (`FightKit.PodWiring.cs`): the class level `tpov_0102:1276`, the
heal target `tpov_00a1:1329`, the fastest enemy `tpov_00a1:29d4`, the movement `tpov_00ec:12e6`, the gods
`tpov_00a1:3d7e`, `tpov_00ec:33e6`). Confirmed by `tools/scripts/pod_ai_oracle.py` (every routine of the unit run as it
is, every call out of it trapped, logged and answered from a script; the dice, the effect search `tpov_00ec:27c1`, the
end of actions `tpov_00ec:2cf6` and the guard `tpov_00ec:2d45` as they are; the step test `:05e2` trapped, it is pinned
by `pod_step_oracle.py`) → `PodAiProgramTests`: 9 kinds, 4,200 cases, the call log, the answer, both records, the DS
cells and RandSeed equal. The unit's initialiser `:1b2a` and `tpov_0065:1e18` are empty.

Combat record raw bytes read: +0 spell begun, +1 cast allowed, +3 initiative, +5 movement, +6 guarding, +8 facing,
+9 target, +0x0F forced to flee, +0x10 (the heal's count; name only, the port keeps the byte), +0x13 fleeing, +0x14 step row. Record: +0x13 Int,
+0x1E + k memorised spells (k 1..0x8C), +0xAE class byte, +0xB2 max HP, +0x147 NPC byte, +0x167 alignment, +0x16A /
+0x16C / +0x16E natural dice, sides, bonus, +0x17B class mask, +0x1A7 items, +0x1AB / +0x1AF / +0x1D7 / +0x1DB readied
weapon, off hand, arrows, bolts, +0x1DF hands used, +0x1ED status, +0x1EE in play, +0x1EF side, +0x1F0 under the AI,
+0x1FC HP. Cells: DS:AEDA quick magic, DS:A7E1 morale, DS:AED9 enemy HP %, DS:C592 heal limit (LOADMON's count of byte-0x13A records, `Fight.PodC592`), DS:A9F5 party
facing, DS:7FFA / 7FFB / 7FFC last step, blocks, cleared byte, DS:AEEE attacking, DS:AEF0 the step's "seen" byte, the
step rows DS:08E8.

## 14. The turn (`tpov_0062:000f`)

No target → the search `tpov_00a1:3b4f`(range 0xFF, relaxed). The keys (`:10d1`), the view `tpov_0108:167d` and
`tpov_00ec:1bef`; out of play → the actions end. The opening dice on the step row (a row of 1..4 kept unless 1d4 = 1;
else 1d8, an 8 giving 1d2 + 4, else 1d4). Morale when no key ended it; a fleeing creature not forced says so. Then the
first of: `:02d5` (a constant 0 where Curse's item use stood), a spell begun (+0: `tpov_00bb:121c`, actions end), the
heal `:024f` (actions end), the cast `:04e4`; else readying against the target, the keys, and until done: initiative
above 0 (signed), in play and a target found → move / attack, else finish. No turning (SotSB's has none either).

## 15. The heal (`:024f`) and the cast (`:02e8`, `:03ed`, `:0471`, `:04e4`)

Heal: not fleeing, combat +0x10 below DS:C592, a cleric level (class 0) above 0 or else a paladin level (class 3) above
2, and someone to heal (`tpov_00a1:1329`, byte argument 0x0D) → `tpov_00a1:10d8`.

Cast, new in PoD: not fleeing, the global byte 1 = 0, cast allowed, and +0x147 ≥ 0x7F or quick magic. The memorised
spells that are not 0, below 0x80 and castable in a fight (table byte 0x0B) are sorted by priority (byte 0x0D), high
first, an equal one going before those already listed (`:02e8`; the program begins at the second memorised byte, 0x1F, ours at
the first, 0x1E, as Dark Queen's 0x2F817: `original-bugs.md`); down that list, skipping an entry equal to the one
before (`:03ed`), the first whose worth round the caster itself (`tpov_00a1:41ef`, section 2) is above 0 (`:0471`).
Then the ranger, paladin and fighter levels (classes 4, 3, 2) L: with a spell, 1d100 above 4 × L (a byte) and 1d5 not
above its priority → the cast `tpov_00a1:24cd`(spell, 1); its result byte is the answer. SotSB's three tries of 1d(count)
per priority pass are gone.

## 16. Finish, keys, morale (`:105f`, `:10d1`, `:11e7`)

Finish: the rows cleared; helpless, a ranged weapon or initiative 0 → actions end (+3, +0, +6, +5 = 0); else the guard
(actions end; not forced to flee → +6 = 1 and its line). Keys (an extended key read as its second byte, so 0x32 / 0x2D
are Alt-M / Alt-X as well as '2' / '-'): 0x32 quick magic with its line; space puts every creature
with +0x147 below 0x80 and status not 1 under the player (+0x1F0 = 0), and this one gets initiative 20 and ends; '-' the
gods (0x2D). The keyboard is emptied each time.

Morale (SotSB's with PoD's cells): fleeing = 0; forced → fleeing 1 and the line. An NPC (+0x147 above 0x7F): DS:A7E1 =
2 × (+0x147 AND 0x7F) as a byte (no cap at 102, unlike PoR), trigger 0x11; steady when not 0 and not below 100 − HP ×
100 / max HP (16-bit, unsigned quotient). Else DS:A7E1 = the enemy HP %, trigger 0x11; steady when not 0, not below
100 − global byte 0x1A and hostile. Else the fastest enemy against its own movement / 2: not faster → fleeing 1; faster
and Int above 5 → surrender (`tpov_00e2:149c`, status 4) and actions end. No effects are removed (as SotSB).

## 17. The step (`:07e7`)

The prompt (movement / 2); a key ends it. No step when movement / 2 or initiative is not above 0, for an NPC (+0x147 ≥
0x80) not on side 1 whose enemy HP % is above DS:A7E1 + 1d100 (new in PoD), or for a magic-user (+0xAE = 5; PoD reads
only this byte) not fleeing: then a creature with movement / 2 of 0, not fleeing, tries the cast, and finish unless it
cast. Base direction: toward the target (`tpov_00ec:36c5`), or fleeing: the step row = 1d2 and f − ((f + 2) mod 4) / 2
**+ 1** (SotSB has no + 1) from the party's facing, + 4 on side 0, mod 8. Attempts 1..5 with the step test `:05e2`; a
fleeing creature at the edge flees (`tpov_00a1:0daa`, its answer ends: movement 0, fleeing 0, actions end). New
direction DS:08E8[5 × row + attempt] + base, mod 8; five failures or a step back (DS:7FFA) count a block (DS:7FFB),
row = row mod 6 + 1; second block: target dropped and searched (range 0xFF, relaxed; finish when none); third: movement
0. Then DS:AEF0 = attacking, or the square in view (`tpov_0135:0805`), or side 0; face (`tpov_0135:0baf`), step
(`tpov_00a1:0979` with facing +8); out of play → actions end; movement left → `tpov_00a1:076d`; out of play or helpless
→ actions end; the square's effects `tpov_00e2:0caf`.

## 18. The step's done flag (original bug)

`:07e7` reads its done byte at the end without setting it on the way there when the step is skipped: a stale stack
byte; when not 0 the round is not finished, and a fleeing creature with movement 1 is stepped without end (seen under
the oracle's 0xEE stack fill; in the game the byte is what an earlier call left there). Fixed: it
starts at 0 (`original-bugs.md` "PoD AI step's stale done flag"); the oracle clears the byte at entry. A step row past 6
would read another stale byte for the direction (rows are 1..6 in play; the port uses 0).

## 19. Move / attack (`:0c1a`)

DS:7FFA = 8, DS:7FFB = DS:7FFC = 0, trigger 0x0E; a party-side creature for which `tpov_00ec:33e6`(1) holds loses its
initiative (33e6(1) is the bandage, `PodKitAiCalls.PartyHolds`). While not done and going on: a fleeing creature steps while movement > 0 and initiative 1..19;
initiative 0 or 20 stops; past 20 rounds the round is finished. DS:AEEE = 0; range = the readied weapon's base byte 12
(**no − 1**, unlike PoR / SotSB; 0 or 0xFF → 1). The target (in play, side ≠ 0) in reach when it may be targeted
(`tpov_00a1:0fae`), the obstacle byte [DS:A6E0] + 6 = 0, and the line `tpov_0130:03ec` reaches it with length / 2 ≤
range. Else the other side within range (`tpov_00ec:2a6f`): none → search (range 0xFF, strict) and a step (a spell begun
stops), or finish; some → 1d(count); a ranged weapon not thrown with an enemy adjacent → readying, done (going-on left set, so the turn calls again: when the readying kept the weapon the program loops forever, `original-bugs.md` "PoD AI readying loop"; ours ends the actions after two such calls); else in reach
at distance 1 or when it may be targeted. In reach: view scrolled toward it (`tpov_0135:0a4d`), `tpov_00a1:182a`, the
ammunition (DS:AEEE = found; none for a thrown weapon at distance 1), the attack `tpov_00a1:18b9`: done → stops; else a
target out of play → done. The answer: stopped going on.

## 20. Readying and the weapon worth (`:14e5`, `:135f`)

The target's defences (new in PoD; locals the nested worth reads): plus 2 for effect 0x7D, 3 for 0x3C, 1 for 0x50 /
0x51 / 0x67 (last found wins); the missile plus the same, or 1 with 0x29 when none; 0x42 and 0x43 flags. Both readied
hands (weapon and off hand) are taken off +0x1DF (as PoR, not SotSB). Worth: SotSB's sum with the hands limit **3**
(SotSB 2), halved for base byte 7 ≤ 1 against 0x42 or above 0x7F against 0x43, 0 when the plus is below the target's
(missile plus for flags bit 3 or 4). The choice and swaps are PoR's (ranged worth above half the melee worth, with
ammunition, thrown or no enemy adjacent), then the attacks left `tpov_00a1:0e67`, the hands above 2 / below 2 swaps,
the stats, the panel when anything changed. With hands above 2 and no usable off-hand item the program puts away the
chosen weapon even when there is none (a nil item: `original-bugs.md` "PoD AI readying a nil weapon"; nothing happens).

## 21. Seams left for the fight kit (C3)

`PodAi` is not yet called by the fight: `MonsterAi.PodTurn` (set by the kit) takes the AI's turn for a PoD fight;
`FightKit.Create` still has to build `PodAi` with the program's step rows DS:08E8 and the spell table, and the other
units' ports behind `PodAiCalls`. `PodAi.EndActions` writes the same four bytes as `FightRules.EndActions`; the guard's
line goes through `PodAiCalls.Line(Guard)` (to be wired to `Fight.Guarded`).

Wired (s176, lane C2): `FightKit.Create` builds `PodAi` for a PoD kit (`FightKit.PodWiring.cs`) with the step rows
DS:08E8, the spell table, lane D's `PodAim` (search, target test, area worth) and `PodKitAiCalls`: the class level
(`PodRecalc.Level`), the movement `tpov_00ec:12e6` (`PodRoundStart.Movement`), the fastest enemy `tpov_00a1:29d4`, the
attacks left `tpov_00a1:0e67`, the global bytes (`PodGlobals`), the sight walk `tpov_0130:03ec`, the guard's line
(`Fight.Guarded`). Still stand-ins: the heal pair `tpov_00a1:1329` / `:10d8`, the AI's cast `:24cd`, the cast begun
`tpov_00bb:121c`, surrender, readying, the direction `tpov_00ec:36c5`, the terrain check, the prompt and the screen calls.

Wired since (the heal pair as turn undead, the terrain, the moves, s185); s186 lane B: the AI's cast `:24cd`(spell, 1)
is `PodCast.Cast` with flag 1 on PoD's turn order (`Fight.PodOrder` / `PodSlot`), its cast now and the cast begun
(`tpov_00bb:121c`(spell, 1, 1)) `FightSpells.PodCastNowAi`: `CastNow` with the pick DS:AB3E entry 0 = `:1f46` (ai 1).
Before, `:24cd` answered 0 and no PoD monster ever cast. Surrender `tpov_00e2:149c`(creature, 4, CS:11DC) (read: in
play only; the line, out of play, status, HP 0 unless 3, the slot cleared, actions end, effects dropped) is
`FightMoves.PutOutOfPlay` with `AiMessage.Surrenders`; readying `tpov_00aa:1845` is `PodReady.ReadyInFight` (refusals
through `MonsterAi.ReadyNotice`); the bandage `tpov_00ec:33e6`(1) is `FightMenu.Bandage` with `AiMessage.Bandaged`;
key 0x2D (`:3d7e`, the debugging switch) acts only when the Client enables Alt-X. The lines (panic, forced, quick
magic on / off) go to `MonsterAi.Message`, the prompt to `Fight.AiMoveStarting`, the panel to `MonsterAi.PanelRedrawn`;
`tpov_00ec:1bef` (message rows cleared) is the Client's `MonsterAi.Starting` at the turn's start, nothing more.
`PodAiCastLiveTests` runs the gate fight (save `dragons`) with spell-casting hostiles: casts now and begun casts.

## 22. The combat view, the rest of `tpov_0135` (`PodCombatScreen`)

Parameters in Ghidra's order (the first is the last pushed). The drawing goes to `IPodScreenHost` in the program's call
order: root 0000:23f4 / 0000:24f0 (picture, mode, index, row · 3, column · 3; pictures named by the DS offset of their
far pointer: the tiles DS:9DC0, square pictures DS:9DC4 + 8i, downed frames DS:9E74 / 9E78), the icon
`tpov_013e:04b3`(icon, mode, facing, screen row, screen column), the flush 0000:2d2d, the delay 0000:76ac, the sound
0000:5a00(word DS:3DF4) / 0000:550a.

- `:010a`(y, x, row, column), a square's tile: the terrain (0 or above 0x45 → 0x15), its tile byte (terrain byte 3).
  Outside the set {0x1B..0x1F} (CS:00EA) the tile alone (mode 0). Inside it the ground `:14a9`, for 0x1E / 0x1F the
  last body lying there (when there are bodies), clamped the same, its tile, then the square picture tile + 0x0D in
  mode 1 over it.
- `:14a9`(y, x), the ground under a square (no bounds: y · 50 + x): a cloud square {0x1B, 0x1C, 0x1D} (CS:1489) takes
  the ground kept by the last used cloud cell lying there, over the cloud list DS:AE5D in order (cells 1..9, the
  square + the direction DS:53E5 + i = 8, 2, 3, 4, 5, 6, 7, 0, 1); a body square 0x1F the last body's ground
  (`CombatMap.GroundPod`, `PodClouds`).
- `:067c`(slot, row, column): slot 0 → the slot standing on the view square (`:060f`); none: its tile when in view;
  else every cell of the slot's icon in view redrawn as tiles from its screen offsets. `:0429`(y, x): `:067c` on the
  square's view row and column, then the icon of a creature standing there when in view (`:0805`).
- `:02ac`(y, x), the cursor: each cell of an icon of the cursor's size (arena +5) in view gets its tile and, when the
  cursor is drawn (arena +4), the icon 0x1C; then the creature's icon on (x, y).
- `:0a4d`(direction, margin, y, x): the square stepped (DS:3EAC / 3EB5; 8 stays), the scroll `:08bf`; when it
  scrolled, the icons of every creature in play with a size and in view; `:0429` on the old square; a new square out
  of view kept to x 0..0x31, y 0..0x18; `:02ac` there; flush. `:141f`(cursor, margin, creature): arena +4 := cursor,
  +5 := its size, `:0a4d`(8, margin) on it when DS:AEF0, then +4 := 0, +5 := 1.
- `:0baf`(all, mode, facing, creature): not wholly in view → `:0a4d`(8, 3) on it; a new facing quarter (facing shr 2),
  mode or all → its squares redrawn; raw combat +8 := facing; with all 0 its icon in the mode, flushed (each drawing
  only when DS:AEF0).
- `:0f14`(creature), downed: outside a fight only the sound. Else, unless it lies in body entries 1..8 already:
  stepped into view, redrawn, the sound, nine frames (DS:9E74 / 9E78 in turn, mode 5) over its cells in view, each
  flushed with a delay of 10; a party member (raw combat +0x12 = 0) whose status is not 8 gets a new body entry with
  `:14a9`'s ground and its square typed 0x1E (status 7) or 0x1F unless it holds 0x1C / 0x1D (CS:0EF4); the sound
  ends; redrawn, size := 0, `:04f4`, `:0a4d`(8, 3) at the origin + 3; raw combat +3, +5, +6 := 0.
- `:122b`(lay, y, x, creature), put on a square: outside a fight true. Size := +0x131 AND 0x7F, square := (x, y), the
  scan `:0d94`(8): another creature, terrain 0 or cost 0xFF → size 0, false (no `:04f4`). Else true; with lay and a
  party member its own body entries are zeroed (root 0000:6b6e) — the last one's ground, unless 0x1F, is put back,
  else the scan's terrain — unless a body (an entry with a creature) still lies there; `:04f4`.
- `:1602`(y, x, ty, tx) and `:17f9`(from, to) on slot squares: SotSB's direction (`CombatMap.DirectionTowardSotsb`,
  strict diagonals, tests 0..7). `:00e5` and `:183f` are empty.
- Machine residue kept out of the fixtures (rule (b)): `:04f4` keeps no bounds, so an icon reaching past the map's last
  row writes over the slot pointers DS:A583; a ninth body entry is written over the count DS:A6DF and the arena pointer
  DS:A6E0 (here the list grows); icon sizes past 5 and terrains past 0x45 read past their tables.

Confirmed: `tools/scripts/pod_combat_view_oracle.py` (11 kinds × 300 made-up fights: answers, every drawing call, the
arena, slots, screen offsets, bodies and combat bytes after) → `PodCombatViewProgramTests`.

## 23. Combat rows of `tpov_00ec` (`PodCombatRows`)

- `:2c22`(from, to), the distance: Curse's (`CombatMap.Distance`) on PoD's search `tpov_0130:08d7` from `from`'s
  square and size, line mode 1 for it, range 0xFF, no cone; the first entry holding `to` (else the last) gives
  distance shr 1; the 72 entries put back, not the count (`CombatMap.DistancePod`).
- `:36c5`(from, to): SotSB's direction on the slot squares, as `tpov_0135:1602` (`CombatMap.DirectionTowardPod`).
- `:0ebf`'s readied pointers +0x1AB + 4k (`PodCombatRows.Readied`): readied items in list order, base slot below 9 →
  that slot, 9 → the first free ring; type 0x1E → arrows (+0x1D7), 0x0C and 0x4A → bolts (+0x1DB). `:3280` ranged:
  weapon range (DS:94E2 + 16·type) ≥ 2; `:32c3` thrown: ranged and flags (DS:94E4) AND 0x14 = 0x14; `:330e` the
  ammunition: SotSB's rule (flags 0x10 the weapon; with 0x08, 0x01 arrows, 0x80 bolts; true when found or flags 0x0A).
- `:0e7a` helpless: one of the effects DS:400E..4011 = 0x1F, 0x33, 0x34, 0x35 (Curse's) in the list (`:27c1`, ids at
  +0, next +5). `:2cf6`: raw combat +3, +0, +6, +5 := 0; true. `:29f3`: side byte 0 (`PodAim.OtherSide`).
- `:2851`(damage, creature): past the hit points (+0x1FC) by under 10, and not 0 left at status 1: status 4 (exactly 0
  left) or 5 (below; the amount past into raw combat +0x0D in a fight); else 6. Status 0 / 1 after (the set CS:2831)
  keeps the hit points left; else out of play (+0x1EE, hit points 0) and in a fight its side's count DS:A7CE − 1 and
  raw combat +3 := 0. `:2a17`: DS:A7CE / A7CF counted over the list's creatures in play by side.
- Not ported here: `:33e6` (bandaging: prints), `:12e6` (movement, the round-start lane's `PodRoundStart`), `:0000`
  (Random(100) < p, already run by the AI's tests), `:2d45` (the guard: `:2cf6`, raw combat +6 := 1 unless +0x0F,
  then its line; the spell lane's). Read, display only: `:082b` (a nested string copy of the party list `:0987`, which
  redraws the list), `:1eb8` (a nested helper of the flight `:1f07`: the square kept to x 0..0x31, y 0..0x18), `:3b46`
  (a burst round the aimed square DS:AE5B / AE5C: the view redrawn, the sound, four frames of a picture set loaded,
  then random frames of DS:AEE0's picture (mode 1) on circles within ±9 squares, real arithmetic; the view redrawn),
  `:3e76` (the arrow picture), `:1cbc` / `:1e6d` / `:1f07` (graphics).
- Not wired yet: the fight's own downed and place paths (`CombatMap.Downed`, `TryPlace`, `PlaceCotab`) still run
  Curse's / SotSB's rules on a PoD kit; `PodCombatScreen.Down` / `Place` are PoD's to switch to. The other hosts whose
  calls land here (`IPodRayHost.Distance`, `IPodMissileHost.Direction`, `IPodAltXHost`, `IPodCastHost`) have no
  ported default yet.

Confirmed: `tools/scripts/pod_combat_rows_oracle.py` (7 kinds × 300 cases; the recalculation `:0ebf` run as it is to
fill the pointers) → `PodCombatRowsProgramTests`.
