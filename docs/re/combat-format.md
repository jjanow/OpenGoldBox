# Combat, after-combat, shop and temple (Pool of Radiance, DOS v1.3)

What the ECL COMBAT opcode hands over to (`ecl-format.md` "Encounters", COMBAT 0x24E1): the fight (GAME.OVR
0x9881), the after-combat step (0x6AA5), the shop (0x7212) and the temple (0x5280). Read from the program; addresses
are GAME.OVR file offsets unless marked START (offsets in the unpacked `START.EXE` image). Far calls resolve through
the overlay stubs as `ecl-format.md` "Program references" describes.

Status marks as elsewhere: **P** read in the program, **E** also run under emulation (unicorn oracle), **D** checked
against DOSBox-X, `[?]` not settled. Prior art
(talonius' source, Lee's FAQ) was used only to find routines; every rule below is from the disassembly.

Code: `src/GoldBox.Core/Game/` — `CombatRules` (pure rules), `FightRules` (start of round, attacks, damage, NPC
share), `FightState` (combat records and the fight's DS cells), `Fight` (headless round loop), `AfterCombat` (0x6AA5),
`EncounterHost` (COMBAT, fight start bookkeeping, CALL ids). The menu, the AI, the arena, the loot menus, shops and
temples are behind `IFightController`, `IFightGeometry` and `ICombatRunner`.

## Data the combat code uses

- **Combat list** = the party list (DS:5D96, next pointer at record +0x104). LOADMON appends the monsters to it.
- **Party size** = VM $6E3E (word at [DS:49D6]+0x67C).
- **Combat record**: 22 bytes, far pointer at creature record +0x108, allocated and zeroed for every creature at the
  fight start (0xD8B2). Fields used here: +0x03 initiative (signed byte), +0x07, +0x0F, +0x12 cleared at each turn
  (0x99FD), +0x09 facing, +0x0E rounds spent dying, **+0x13 = 1 for list positions past $6E3E** ("not a party
  member": the monsters LOADMON appended, or a creature added later in the list).
- Creature record bytes (`character-format.md`): status 0x10C (0 okay, 1 animated, 3 fled, 4 unconscious, 5 dying,
  6 dead …), in play 0x10D, hostile 0x10E, computer-controlled 0x10F, NPC/morale 0x84, current HP 0x11B.
- Team counts DS:6814 and DS:6815, set by START 0x2F7B (6814 is the party side: the go-on question comes when
  6814 > 0 and 6815 = 0).

## The fight (0x9881) — P, top level only

Run under emulation: `por_fight_oracle.py` "fight", `FightProgramTests.The_fight_matches_0x9881_with_its_turns_and_round_ends`:
300 fights, 539 rounds, 2648 turns (0x99FD) and the round ends (0xA087, the continue question asked 65 times, 11
answered Y); compared: the call log in order (round-start triggers, turns, views, recalculations, controllers, clock,
dying message, continue question), records, combat records, DS:6DE3, teams, DS:6E2F, RandSeed. The fight start 0xE402,
0x9807, the clock 0x241A1 (logged), the yes/no 0x2D9A0 (scripted), 0x30A0F and the two controllers (AI 0xABCF, menu
0x9B21: scripted) are trapped. The view 0x319D2 comes before START 0x1758 in the program and after it in Core
(`Fight.Turn`); the view only draws and the recalculation draws nothing, so the test swaps that pair; every other step
is in the program's order.

1. DS:49F3 = 5 (combat screen); the spell-target handler DS:6B84 points at the combat version; fight start
   (0xE402, below).
2. Done at once if DS:6814 = 0 or DS:6815 = 0. Else, per round until done:
   - START 0x2F7B (count the teams); for every creature in list order 0x127FB (start of round, below); VM $6DCB = 0.
   - Repeat: pick the next creature (0x9938) and let it act (0x99FD) until no creature is picked.
   - End of round (0xA087).
3. Clean-up (0x9807): frees the list at DS:6DBB (19-byte records) and the arena DS:6716 (0x4E9 bytes), frees the
   picture at DS:6E36, resets the palette (0x3083F) and the spell-target handler. **It does not touch the combat
   list**: the monsters are removed by the after-combat step.

**Fight start** (0xE402), the parts that later rules read: VM $6E33 = 0; VM $6DC6 (morale threshold) limited to
100; DS:5D9A (the last thrown weapon dropped into the treasure, below; the experience routine stops at it) = nil
(0xE476); then 0xD8B2 for every creature in list order:
stat recalculation (START 0x1758; this is where combat monsters get their movement recalculated, see
`character-format.md` "Movement recalculation"), a zeroed combat record, +0x13 = 1 when the 1-based list position is
> $6E3E, facing from the party's facing (+4 mod 8 for hostiles), and a creature that is not hostile, has +0x13 = 1
and morale (0x84 AND 0x7F) 0 or > 102 gets 0x84 = $6DC6 + 0x80. Placement, the arena and the start effects
(trigger 8): `combat-map.md` "Fight start (0xE402)".

**Next creature** (0x9938, P, E, D below): walks the whole list and rolls **1d100 for every creature on every pick**
(dice 0x2BCCD). With `best` = 0 and `bestRoll` = 0 at the start: if the creature's initiative > best, bestRoll = its
roll; then if initiative ≥ best and roll ≥ bestRoll, it becomes the pick (best = initiative, bestRoll = roll). A full
tie goes to the later creature. The best is kept as an unsigned byte and each initiative is compared sign-extended, so a
creature with initiative 0x80–0xFF (negative) is never picked. The result pointer is written only on a pick, and set to
nil at the end when best stayed 0 (a creature with initiative 0 can be the pick along the way, then nil). No pick when
best stays 0. So the number of random draws per round depends on the list length and the number of turns; a fight replay
must follow this order.

**A creature's turn** (0x99FD, P structure): combat record +0x0F, +0x12, +0x07 = 0; effects with trigger 7 (0x2B1E4); if
initiative > 0: initiative 20 becomes 19, the creature becomes current (DS:5D92), the view goes to it with its cursor
box (0x319D2(creature, 2, 1)), stats are recalculated, its panel is drawn (START 0x1583), effects with trigger 15; then
if initiative is still > 0 the AI (0xABCF) acts when 0x10F ≠ 0, else the player's menu (0x9B21); last, for every
creature that got past the first test, its cell is drawn again (0x9AD9–0x9AF1: 0x30A0F, into the view buffer only; the
screen shows it at the next copy START 0x6192, which ends every 0x310D0: the next turn's view or the end of round's
0x310D0(8, 0xFF, view centre), or any earlier copy such as an effect picture's frame (seen in DOSBox-X: a cursor box
stays on screen until then; combat-menu.md "Cursor box"). Core raises `Fight.TurnStarted` after the recalculation and
before trigger 15, `TurnEnded` whether or not the creature acted. The AI's own start clears (row 24 and the message
area: 0xABCF's 0x2CFCA and START 0x2383 at 0xABE2 / 0xABE7) come after trigger 15, in the Client from
`MonsterAi.Starting` (also when the menu's Quick hands over, as 0xABCF does). The stat recalculation is START 0x1758
(`character-format.md` "Stat recalculation"; `StatRecalc`), called at 0x9A8A.

**Program units of the fight** (overlay stubs, `ecl-format.md` "Program references"): stub 0x35 (0x9807–0xAA86)
the loop, menu and end of round; stub 0x38 (0xABC0–0xC4E7) the AI; stub 0x68 (0x127FB–0x1646D) round start, moves,
attacks, spells' targets; stub 0xB0 (0x2AEEA–0x2C821) effects, attack and saving rolls, dice; START 0x1713–0x3B40
helpers (helpless, damage, equipment).

### Start of round (0x127FB) — P, E, D

For every creature in list order, before the first pick (the loop then sets VM $6DCB = 0):

1. Combat record: +0 (spell being cast) = 0, +1 (cast allowed) = 1, +2 (item use allowed) = 1, +8 (attacked this
   round) = 0, +4 (attack phase) = 2.
2. Attacks left in phase 1 (0x1351E, below) into record 0x113.
3. Phase 2: DS:681A = 0xA2, DS:681D = 0, effects with trigger 0x12, then 0x114 = whole attacks (0x1364D) of DS:681A.
4. +5 (sweep budget) = record 0x6B.
5. In play (0x10D ≠ 0): initiative +3 = 1d6 + Dex adjustment (START 0x1D08 on 0x13: 0–2 → −4, 3–5 → Dex − 6,
   16–18 → Dex − 15, 19–20 → 3, 21–23 → 4, 24–25 → 5, else 0), stored as a byte and compared signed: below 1 → 1;
   then − 6 when the low byte of ((hostile, sign-extended) + 1) AND VM $6DCB is not 0 ($6DCB = surprise: bit 0 the
   party, bit 1 the monsters); then below 0 or above 20 → 0. Out of play: 0.
6. Movement (0x1291E) into +6: 0x11C, plus VM $6E72 (low byte of the sum) on the party side (hostile 0); outside
   1–96 it becomes 1; DS:681A = 2 × that, DS:681D = 1, effects with trigger 0x12, DS:681D = 0; the result is DS:681A.

**Draws:** exactly one (the 1d6) per creature in play, in list order; nothing else in the round start draws (read s173: the
only handlers it runs are trigger 0x12's, 39 Haste 0xF8A6, 42 Slow 0xFD1C and 58 0x100AD, and none of them reaches
Random START 0xC140 or the dice 0x2BCCD in its call tree; 42 and 58 call nothing). With the picks (0x9938) that gives the RNG contract of a round's start.

**DOSBox** (`fight_rounds/`, a random goblin encounter in the Slums from save A: 6 party + 6 goblin guards,
the party surprised them, $6DCB = 2): states at the first player menu of rounds 0–4. Stepping the captured RandSeed
back by 12 (1d100 picks) + 12 (1d6) draws and replaying 0x127FB and 0x9938 forward reproduces, in all five rounds,
every creature's initiative (60 values; the surprised goblins' round-0 rolls of 1–4 give 0), movement +6, phase-2
attacks 0x114, the creature whose menu showed and the RandSeed (`FightRoundCaptureTests`). In round 0 the second
and third menus (two and three picks with no draws in between: the turns were ended with Done, Quit) also follow
the pick rule, including a tie of two initiatives 8 settled by the 1d100. **D** for the round start and the pick.

**Checked under emulation** (`tools/scripts/por_round_oracle.py`, fixture
`tests/fixtures-private/por/program-v1.3/round.json`, `RoundProgramTests`): 160 rounds of 1–14 creatures (Dex 0–25 and
stray bytes, in and out of play, hostile 0/1/2/0xFF, 0x11C 0/1/96/97/255, $6E72 and $6DCB words, DS:6DE3 odd and
even, combat record +8 set or clear, melee, bows with arrows, crossbows with bolts, thrown and flags-0x0A weapons with
counts 0–20, effects 39 haste, 42 slow and 58 run for real (haste's first-time ageing, two records of one id)): every
creature's record, effect list and all 22 combat-record bytes after 0x127FB, the RandSeed, then the picks 0x9938 to
the end of the round (each pick's initiative set to 0); and 200 runs of 0x9938 alone on initiative bytes 0x00–0xFF
(the signed path, ties). All equal to `FightRules.BeginRound` and `CombatRules.NextCreature`. The whole routine was
read: nothing in it is left out.

**Whole attacks** (0x1364D): (rate + 1 when the round counter DS:6DE3 is odd, byte add) shr 1.

**Attacks left** (0x1351E): `previous` = 0x113; 0x113 = 0xA1 (the base rate, in halves); with a ranged weapon
(START 0x39A3: weapon slot set and its base range, byte 12, > 1) that has ammunition (START 0x3A2B, below) the rate is
the weapon's rate of fire (base byte 5, at least 2), else 0x113; DS:681D = 0, trigger 0x12; attacks = whole attacks
of DS:681A; ranged with ammunition: at most max(1, ammunition count 0x39). 0x113 = attacks when +8 = 0, or attacks <
`previous`, or (attacks < 2 × `previous` and not ranged); otherwise 0x113 keeps the base rate written at the start. **Original bug, fixed (user, s86):** with +8 ≠ 0 (the creature has attacked this round) the program's result can
be the raw base rate 0xA1 (halves read as whole attacks), more than the attacks left: a 3/2 fighter on an odd round
who kills with the first swing (1 left) gets 3 after V → Exit, and 3 after readying a bow (and with a low 0xA1 under
a high rate of fire the raw byte takes attacks away: a rate of 12 halves, e.g. darts (table rate 6) doubled by a trigger-0x12 effect, 0xA1 = 2, 5 left → 2). The engine sets 0x113 =
min(attacks, `previous`) when +8 ≠ 0 (attacks after the ammunition limit), so a View / Items visit or a swap keeps or
lowers the count and never takes the raw 0xA1; +8 = 0 is the program's (the new weapon's full count). Callers: the menu's V / U (0x9B21), the AI's weapon pick 0xBF8A, the start
of round (always +8 = 0). Tests `AttacksLeftFixTests`; `original-bugs.md`.

**Equipment** (START 0x1758–0x18D7): the 13 pointers at 0xCC are cleared and rebuilt from the readied items (0x34 ≠
0) in list order: base slot 0–8 → that slot (a later item wins); 9 → ring 1 if empty, else ring 2 if empty; and,
whatever the slot, type 0x49 → arrows (slot 11) and type 0x1C → bolts (slot 12). **Ammunition** (START 0x3A2B): with
weapon flags (base byte 14) bit 4 (thrown) the weapon; then if bit 3: bit 0 → the arrows slot, bit 7 → the bolts slot
(each replacing the previous pick, nil included); found when an item was picked or the flags are exactly 0x0A.
Throwable (START 0x39E6): ranged and flags AND 0x14 = 0x14.

### Attacks (0x1407F, 0x13C01) — P

**Melee attack** (far calls to MakeAttack, stub 0x68 entry 12, at 0xA5DB in the menu unit and 0xBA62 in the AI; near
calls inside unit 0x68, e.g. the guards 0x12E22, not listed): the defender notes the attack (0x13FF1: +0x0F + 1; angle =
(direction from the defender to the attacker − facing +9, + 8) mod 8, folded to 8 − angle when > 4; +0x12 = (+0x12 +
angle) mod 8), then MakeAttack (0x1407F): a defender with +0x0F < 3, not attacked from behind, turns to face the
attacker; the attacker faces the defender (0x31232: +9 := the direction, then the redraw; read s173) and +0x0A = the defender; if 0x113 or 0x114 > 0 the attacker
becomes current and the attack routine runs; then the thrown-weapon rule; stats recalculated; actions done →
START 0x31D7 (initiative, +0, +7, +6 = 0). MakeAttack reads the THAC0 cells $6E70 / $6E71 (word [DS:49D6] + 0x6E0) and
indexes DS:6822 + the attack phase (0x13EED); a defender it drops goes through the map removal 0x3154B.

**Attack routine** (0x13C01): DS:6823/6824 (hits per phase), DS:6E2D/6E2E (attacks per phase), DS:6818 (damage) = 0;
attacker +8 = 1.
- Helpless defender (START 0x1713: carries effect 0x33, 0x34, 0x35 or 0x1F, list DS:286C; read s173 from the spell table's effect byte DS:31FA + 16·id + 10: 0x35 Sleep (21), 0x34 Hold
Person (23, 49) and power 61, 0x33 Snake Charm (27); 0x34 also from handlers 67–69, 81, 82, 0x1F from the stinking
cloud's nausea 0x2BB1A): the
  phase (+4) steps down while 0x112 + phase is 0 (no lower bound; rule (b): below 0 it would read past the attack counts, the Client stops at 0), one attack counted, the defender takes
  HP + 5 (with the slay-helpless message), invisibility goes, 0x113 = 0x114 = 0, actions done. **No draw.**
- Else: with a weapon and a defender whose size byte 0x6C is above 0x80 or has (0x6C AND 7) > 1, the phase-1 damage
  becomes the weapon's large dice: 0x115 = base byte 2, 0x117 = byte 3, 0x119 = 0x119 − byte 11 + byte 4 (signed).
  (So a size byte of exactly 0x80 is not large: `character-format.md` says "bit 7".) The defender's stats are
  recalculated and its trigger-0x0B effects run. Defense byte: backstab → rear AC 0x112 − 2; else AC 0x111, or the
  rear AC 0x112 when attacked from the rear (argument, or +0x0F > 1 and the attacker in the defender's facing
  direction and +0x12 > 4). Then the range penalty.
- Phases from +4 down to 1; in each, while 0x112 + phase > 0 and the defender is not down: 0x112 + phase − 1,
  +4 = phase, attacks + 1, **attack roll**; a hit when it hits, or (after a miss) the defender is helpless. A hit
  counts, rolls damage, applies it, and runs trigger phase + 1 on the attacker while the defender is in play; a
  defender out of play ends the loop. Phase 2 (0x114, the secondary attacks) therefore comes before phase 1.
- No hit at all: the miss message. Done when 0x113 = 0x114 = 0; +5 = 0; done → 0x31D7.
- **Draw order per attack:** 1d20, then (on a hit) the damage dice.

**Attack roll** (0x2BBA1): invisibility (effect 0x19, every instance: a loop of START 0x2199 find and 0x2AF10) removed
(0x2BEBC); 1d20 into DS:6822 (signed); ≤ 1 misses; 20 becomes 100; trigger 0x0A on the attacker and 0x10 on the
defender; hit when roll ≥ 0 and roll + THAC0 byte 0x110 + m ≥ defense byte, as 16-bit signed sums, where m = low byte of
VM $6E71 (party side) or $6E70 (hostile side), signed. In the 60 − x encoding of both bytes this is exactly "1d20 ≥
THAC0 − AC − m", with 1 always a miss and 20 always a hit unless the defense is above 100 + 0x110 + m. The roll
without an attacker (0x2BB39;
its one caller is the ECL DAMAGE handler 0x34BB, xrefs read s173; ecl-format.md "DAMAGE"): roll + given value **>** the defender's 0x111 (strictly).

**Damage** (0x1298C, phase p): dice count 0x114 + p (DS:681C) of sides 0x116 + p (0x2BD18), plus the signed bonus
0x118 + p, **as a byte**: the program's "below 0 → 0" test is an unsigned compare and never fires, so 1d2 − 2
rolling 1 deals 255. Backstab: × ((thief level 0x9C, sign-extended) shr 2 + 2), low byte. DS:6819 = 0, triggers 4
(attacker) and 5 (defender).

**Backstab** (0x14D6F): thief level 0x9C > 0 (signed), off hand empty or type 0x32, weapon slot empty or type 7, 8,
0x23, 0x24 or 0x25, the defender attacked more than once this turn (+0x0F > 1) and the attacker in the defender's
facing direction (0x14E38 = +9).

**Range penalty** (0x14319): d = distance (START 0x30FB); band = (weapon range − 1) div 3 with a ranged weapon, else
d; if d − band > 0: d −= band, defense + 2; if again d − band > 0: defense + 3. So melee adds nothing; a ranged weapon
of range ≤ 3 adds both at any distance > 0. A ranged weapon with range 0 would be a divide overflow; rule (b): none is
in the table.

**What a hit does** (0x12AF4, the non-message part; START 0x2DC8): over = damage − HP when damage > HP, else remain =
HP − damage. Over > 9, or remain 0 on an animated (1) creature → dead (6); else over > 0 → dying (5) and, in combat
(DS:49F3 = 5), combat record +0x0E = over; else remain 0 → unconscious (4). A status not okay/animated (set at START
0x2208: {0, 1}): in play 0, HP 0, in combat the team count of its side − 1 and initiative 0; else HP = remain. Then
any damage > 0: the defender's +1 (cast allowed) = 0 and a spell it was casting is lost: START 0x202B (call at
0x12D2C) removes the first memorised copy of that spell from the **current** character (DS:5D92, the attacker while
it attacks), then +0 = 0. A defender out of play loses the first instance of each effect in DS:0C14 (7, 11, 30, 31,
32, 51, 52, 53, 54, 58, 59, 95, 98, 137, 74, 75; 0x2BEF4 calls the remove routine 0x2AF10(0, 0, id, creature) for each, which runs a record's removal handler when its
+4 is set, read s173; Core `FightRules.RemoveFirstEffect` → `IFightEffects.Removed`), runs trigger 0x0D, and if
still out of play leaves the map (0x3154B).

**Thrown weapons and DS:5D9A** (0x141DF–0x14280): after an attack made with an ammunition item, its count 0x39 (when
> 0) drops by DS:6E2D (phase-1 attacks made, byte). At 0 the item leaves the attacker (START 0x20A9); when the attacker
has a throwable weapon and the item's byte 0x3E ≠ 0x89, first a 63-byte copy with readied = 0 becomes the head of
the treasure list DS:6810 and **DS:5D9A = that copy** (0x14279). The two writers of DS:5D9A in GAME.OVR are this one
and the fight start (0xE476, nil); none in START.EXE. Effect: the after-combat plus experience stops at the last
dropped weapon, so it, earlier dropped weapons and the TREASURE items placed before the fight give no plus
experience; the monsters' items (added at the head after the fight) still do.

**Enemy hit points** (0x15074, end of round): over hostile creatures (0x10E = 1), cur = Σ HP of those in play, max =
Σ 0x32 of all; when max > 0, DS:6E2F = low byte of ((20 × cur, 16 bits) div max) × 5. Read by the AI's morale test
(0xBC97, `combat-ai.md` "Morale"). Run under emulation in `por_round_oracle.py` after the picks (DS:6E2F preset to
0xEE, so a max of 0 shows it kept); 0x15103 (fastest enemy) the same, against both Core ports.

**Menu** (0x9B21, P structure): a spell begun earlier (+0 > 0) is cast now (0x27C38) and the actions end; else a
loop over the menu (0x9E6D): M move (0xA1E6), V view (0x21AED, then 0x1351E), A aim (0x15D53), U use (0x21F32,
then 0x1351E), C cast (0x14C0F), T turn undead (0x13965, then 0x31D7), Q quick (0xAA32, then the AI 0xABCF), D done
(0xA64C), Alt-M quick magic, space (party back to manual), Alt-Q (all to quick, initiative 20), Alt-X (0x1638E).
Read in full: `combat-menu.md` (menu, move, aim, Done menu, cast frame, sweep attacks, turn undead).
**AI** (0xABCF): read in full, `combat-ai.md` (opening dice, morale 0xBC97, item 0xAFA4, turn undead 0xADC3,
spell 0xB105, weapon 0xBF8A, target search 0x15FDF, move/attack 0xB6FC, step 0xB3B2).

**End of round** (0xA087, P): one minute passes (clock routine 0x241A1, count 1, unit 1, which runs the effect
timeout 0x23DCC over the whole list: camp.md "Effect timeout"; D: `fight_casts`); DS:6DE3 + 1; 0x15074 (enemy hit
points, below); for every creature effects with trigger 0x13 (0x2B1E4) and the terrain effects 0x2B9D1
(`spells-effects.md` "Terrain"); a creature with status 5 (dying) adds 1 to combat record +0x0E and becomes dead (6)
when that exceeds 9; a message when a party member is dying (0xA806); team counts again (START 0x2F7B); the view
redrawn and copied to the screen (0x310D0(8, 0xFF, view x + 3, view y + 3) with the arena's cursor flag clear: a
cursor box left on screen by the last turn's end goes here; Core `Fight.RoundViewRedrawn`); the fight is done when
either count is 0. When the party side is left and the enemy side is empty and DS:49F4 = 0, a yes/no question offers
to go on fighting (yes = not done). DS:49F4 is cleared at start-up (0xE99E) and never set (no other instruction names
it; VM $49F4 is a different cell), so every won fight asks (D: also with the whole party on Quick; training.md "The
picture under $4AFF on other pages").

DOSBox (`combat_win`, the Slums goblin fight from save A, 4 rounds): the clock moved 4 minutes ($49C7 4 → 8), as
one minute per round gives.

## After combat (0x6AA5) — P; D where marked

PoR ends no effects here, so a victim of a holding attack kept 0x3A (movement 0) for good: fixed, `AfterCombat.EndHold`
takes it off the party first (`original-bugs.md`).

Called after every fight and alone when COMBAT has no monsters, shop or temple. Run under emulation:
`por_after_oracle.py`, `AfterCombatProgramTests.After_combat_matches_0x6AA5`, 500 cases as
`EncounterHost.AfterCombatStep` (0x5A47, 0x557E with the mirror duel's 100 × level, coins into the pool, the item
copies, the division; 0x58D3, 0x672A, 0x6866 run, its key wait 0x2CC8C trapped and logged; the summary 0x5E94 and the
loot menu 0x644B trapped and logged): the steps, the list left, records, current member, pool, the treasure list the
loot sees, DS:49FF / 84DA / 84D6, the VM cells cleared, RandSeed.

1. VM $6DC7 (combat result) = 0, DS:443A = 0, DS:49F3 = 6.
2. **Results** (0x5A47), below.
3. **Removal** (0x672A), below.
4. If DS:49FF = 0 (party not destroyed) or DS:84D4 (duel): NPC treasure share (0x6866, below), summary screen
   (0x5E94, shows the share DS:84D6), loot menu (0x644B), then the treasure item list DS:6810 is freed.
   Else: $6DC7 = 0x80 and the "party destroyed" screen (cursor DS:5E24 / 5E25 := 2 / 6, presentation only); the
   treasure list DS:6810 is **not** freed.
5. DS:4A00 = 1; VM $6E70, $6E71, $6E72, $6DE3 and $6DE6 = 0.

With DS:49FF set the ECL run and the game loop 0x403E end and the program quits to DOS (start-menu.md section 8: no return
to the party menu in v1.3).

**D** (`fight_casts` q33 → q34_the_end): "won" and "destroyed" are separate tests and can both hold. The won
test (status 0 or 1) does not look at the hostile byte or 0x84, the destroyed test does: a charmed party member (on
the enemy side) and still okay when the rest of the party fell, sets DS:84DA = 1 while DS:49FF stays 1 (at q33 both
Brother Sean and Darkstar are charmed, okay and hostile = 1). So the share and the award run: the pool gets every
hostile creature's coins, the two charmed members' included (q34: copper 40, silver 126 = 2 × 36 + 3 × 18,
electrum 4); items of value above 0 are always taken and count toward the 8, the rest are rolled 1d10 while fewer
than 8 were taken: three rolls, the 3 draws between the fight's end and the end screen; share 225 with DS:84D5 = 4. Then
every party member leaves and the "party destroyed" screen comes, DS:6810 still set. The replay runs `AfterCombat`
after the fight and matches RandSeed, DS:49FF, 443A, 443B, 84DA, 84D6 and the pool (`FightMonsterCastReplayTests`).

**Results** (0x5A47). "Party" = the list from its head up to the first creature with combat record +0x13 = 1. The VM
cells are words at [DS:49D6] + 2 · (cell − $6B00): $6DC7 = +0x58E, $6DE3 = +0x5C6, $6DE6 = +0x5CC, $6E3E = +0x67C.
- DS:84D5 (members out of play) = 0, DS:49FF (party destroyed) = 1, DS:443B (fled) = 1 if a party member has
  status 3. In a duel DS:49FF = 0.
- Outside a duel, for each party member: DS:49FF = 0 if (status 0, 1 or 3, or $6DE6 = 1) and hostile = 0 and
  0x84 < 0x80; status 0 or 1 sets DS:84DA (won) and clears DS:443B; in play = 0 or status 1 counts in DS:84D5.
  - Won: the share (0x557E) into DS:84D6, then the award (0x58D3).
  - Party not destroyed: per party member, if not fled: 3 → 0 (and in play = 1), 5 → 4, 4 with HP > 0 → 0 (in
    play = 1). If fled: $6DC7 = 0x81; a member with status 3 → 0 (in play = 1), **every other member leaves the
    party** (0x1CC10, $6E3E − 1).
  - Party destroyed: every party member leaves (0x1CC10), $6E3E = 0.
- In a duel: for every creature in the list with in play = 1, status 0 and hostile ≠ 1: won, and a share is computed
  and awarded **for each such creature** (so the pool money is added again each time). Then status 0/1 → in play = 1,
  5 → 4, for every creature.

**Share** (0x557E): `character-format.md` "XP award" (verified by DOSBox: 545 / 6 = 90 in `combat_win`; the code
runs the whole step on the real records of that fight and gets share 90, $6DC8 = 9 and save B's experience, for
either extreme of the 1d10 item rolls:
`CombatRulesTests.After_combat_on_the_slums_goblin_fight_matches_the_capture_and_save_B`). Details: the creature loop
also sets DS:443A; items are copied with equipped (0x34) = 0 and each copy becomes the new head of the treasure list
(the program names each item, START 0xFE2, before the copy; Core copies the record as it is, and the Client names
items on every page, so nothing differs in play); an item is taken if its value (word 0x3A) is above 0, else, while
fewer than 8 were taken, on 1d10 ≤ 3 (the roll is made only then); with VM $6DE3 = 1 no item is taken. The item loop
for the plus bonus stops at the item DS:5D9A points to (nil at the fight start; the last thrown weapon a fight
dropped, see "Thrown weapons"). The divisor is ($6E3E − DS:84D5) as an unsigned word; 0 would halt in the long
division (run-time error 200) when the party wins with every member out of play (each animated or with 0x196 = 0):
an original bug, fixed as in Curse (`original-bugs.md`): the share is 0, with a diagnostic
(`AfterCombatProgramTests`). The pool experience is summed as signed
longints (`CombatRules.PoolExperience`). Mirror duel (DS:84D4 and $6DE6 ≠ 0): the current character's 0x73 (signed) ×
100, 16-bit product sign-extended.

**Award** (0x58D3), **D**: every creature in the list with in play ≠ 0 and status ≠ 1 gets, added to its experience
dword 0xAC, by class byte 0x2F:

| Class | Gets |
|---|---|
| 0 cleric | share + share / 10 if Wisdom (0x12) > 15, else the share |
| 2 fighter | same with Strength (0x10) |
| 5 magic-user | same with Intelligence (0x11) |
| 6 thief | same with Dexterity (0x13) |
| 8, 10–14, 16 (two classes) | share / 2 |
| 9, 15 (three classes) | share / 3 |
| any other (druid, paladin, ranger, monk) | the share |

DOSBox: in `combat_win` the share was 90; save B (made after it) holds +99 (fighter, Str 17), +30 (class 9), +45
(class 13), +99 (cleric, Wis 17), +99 (magic-user, Int 18), +99 (thief, Dex 18) over save A
(`CombatRulesTests.Award_of_90_reproduces_the_save_after_the_goblin_fight`).

**Removal of the monsters** (0x672A), P + D: VM $6DC8 = 0; then for every creature in the list: if its combat
record +0x13 = 1 **or** it is hostile (0x10E = 1), $6DC8 + 1 when in play ≠ 1, and it is removed (0x1CC10: unlinked,
its icon freed, record, items and effects freed); $6E3E − 1 only when +0x13 ≠ 1 (a hostile party member). Every
other creature's combat record is freed and its pointer cleared. Then the head of the list becomes the current
character. DOSBox: `combat_win` ends with $6DC8 = 9 (8 goblin guards + the leader, all killed), $6DC7 = 0.

**Without a fight** (COMBAT with no monsters, shop or temple): 0x6AA5 still runs. The combat record pointers were
cleared by the previous removal step, so the +0x13 tests read byte 0000:0013 (the interrupt vector table; settled by rule (b), machine-dependent: Core
takes it as not 1, so every member counts as party). The share then comes from the treasure pool
alone (TREASURE money), which is how a script gives experience for treasure. The code takes "not 1".

**NPC treasure share** (0x6866), P: runs after the removal, so over the party. NPCs (0x84 > 0x7F) with status
okay add (0x85 AND 7) to the NPC shares and to the total; every other creature adds 1 to the total (byte counters).
With NPC shares > 0, each of the seven pool dwords (DS:67F4) that is above 0 (signed) loses cut × NPC shares, where
cut = **low byte** of (pool div total) (signed long division, START 0xB9F6) and the product is 16 bits, sign-extended.
So a pile whose per-share cut is ≥ 256 loses only the low byte of it per share. When any coin was taken a window lists
each okay NPC with 0x85 ≠ 0 as taking its share, and waits for a key.
**The window (0x695E), P + D:** a full-screen window (START 03F1:02E8 with 1, 1, 38, 22, empty title CS 0x12A8);
for the k-th such NPC (k from 0) the name and the share text through the text routine in the box (5, 5 + 2k)–(34, 22),
colour 10, cleared first (so each starts at column 5 on rows 5, 7, 9, … and wraps at column 34); then the press-enter
text through the menu routine (03C5:002A) with colours 15, 15, 15, as after the summary (white, the shared cell back
to the first). The lines go through START 0x77F8 (0x69F0), so they type while DS:4A00 is set, which here is the value
the fight began with (0x6BAF sets it later); the summary's lines are fixed-cell START 0x76B6 and never type (P;
view3d.md "Typing state"). DOSBox-X: a test save whose step runs ADDNPC 73 (a gnoll, share 7), TREASURE 100 copper
and COMBAT with no monsters; the gnoll's line wraps after the fifth word. Then the summary (found treasure), then the
loot screen with the gnoll in the party list (cyan). The Client's three screens equal DOSBox-X pixel for pixel apart
from its help lines (`VenueScreens.Loot`).
**Row 24 under the window** (P + D): 0x6866 → 0x695E calls only the window 03F1:02E8 (0x697F, rows 0–23),
the lines 0709:0768 (0x69F0) and then the menu routine 03C5:002A (0x6A40); before it the after-combat step's 0x5A47
and 0x672A call no screen unit (0709, 03F1, 0464). So row 24 keeps what the fight left there while the lines type,
and the press-enter menu is drawn over it word by word (not cleared first). **D** (`fight_save.py BASE OUT
1C36005E00640B00020001000224 --monpatch 2:0x32=1,0x11B=1`: ADDNPC 94, the level 3 magic-user with share 7, then one
goblin guard with 1 HP (monster patch 0x32 = 1, 0x11B = 1) whose coins make the pool; seed 12345, every member Quick, the continue-battle question answered No): the continue-battle question (No lit) stayed on
row 24 under the NPC's share line as it typed (~1.3 s) until the menu line. Client: `ClientPlayer.KeepsCombatRow24`
as for the party-destroyed window. From the continue-battle answer to the window the program calls no Delay, pause
or key wait (P + D: 0x6AA5 → 0x5A47, 0x672A with 0x1CC10 and the frees, 0x6866's division; then 0x695E's window
03F1:02E8 and the lines). DOSBox-X (same save and seed, all Quick, No; the grab that keeps grabbing while a key is
held, dosbox-trace-method.md `fight_frames.py grab`): the window's first frame 0.07 s after N, its frame drawn over another 0.07 s,
then "L", "LE", "LEV", "LEVE"… one by one ~43 ms apart (an older grab that blocked during a key press missed the
first three states and showed the first window frame 0.68 s after the last fight frame, against the Client's 0.43 s:
those were the blocking grab, not the game); the ~0.14 s DOSBox-X spends ending the fight and drawing the
frame at 3000 cycles is machine time (not copied, decisions s39 / s40). The Client: 146 of 148 frames equal (every
share-window frame; the misses the run's first frame and the summary after DOSBox-X's capture ended).
A TREASURE whose eighth operand's type byte is 0xFF (an undefined type, `ecl.py`) misreads the code after it; a v8
then below 128 loads `ITEM<d>.DAX` block v8, whose absence quits to DOS (ecl-format.md TREASURE). Pitfall for test saves: a hand-written TREASURE with
seven 2-byte operands and a bare `FF` gives exactly this (the eighth operand's type byte 0xFF, then LOADMON's opcode
byte); `por_test_saves.py` save E has well-formed operands, and the capture above used no TREASURE (the goblin's coins
fill the pool). After a COMBAT with
no monsters nothing writes row 24 before the key line, so it keeps the area command line as the last area screen drew
it while the share lines type (checked in DOSBox-X, save E: 789 pixels on the row in every typing frame; ADDNPC,
TREASURE, COMBAT with no monsters, then Return, the summary, Return, the loot menu; after the fix all 29 Client frames
of the share window equal DOSBox-X frames, the summary 0 px, the loot menu 0 px outside the Client's member hint, rows
12–13; E's third Return on the loot menu opens View in the Client only, the Client's Return answering the lit word). Client:
`ExploreScreen.Draw` keeps row 24 as the last area screen drew it, a fight's copy taking its place after a fight (test
`PartyDestroyedRowTests.With_no_fight_before_it_the_npc_share_window_keeps_the_area_command_line`). Under Amiga art
the row stays blank (the Amiga menu routine blanks row 24 on its way out; checked in FS-UAE, por-art-formats.md).

**Between a loot and the next venue** (P + D). The loot menu ends without touching the text box when the player
leaves (its exit question stays there); the after-combat step frees the treasure list and returns; COMBAT's handler
then sets DS:49F3 to 4 / 3 and calls START 0x3379 (0x2635), whose 00BA:272A draws the four windows through 03F1:02E8,
which blanks each inside (03F1:0137): the text box is empty, the 3D view (0x2DCF4), the party list. The next COMBAT's
shop or temple entry (0x721E / 0x528B: DS:49F3 = 1, START 0x3379 case 1) blanks it again and draws the venue box.
DOSBox-X (test save `loot-shop` of `por_test_saves.py`: TREASURE 100 copper, COMBAT, TREASURE, SAVE 1 → $6E6C,
COMBAT; 175 grabs a second): after N at the loot's question the screen became the explore layout (frames, then the
3D view and the party list, ~0.3 s), then the shop's frames, the empty box and the menu; row 24 kept "YES NO" until
the shop's menu. The Client equal on the shop's first frame and the explore screen after it (but the help lines). It
draws the in-between explore layout too (the redraw runs) but the shop's screen follows at once: the ~0.3 s DOSBox-X
spends drawing the windows and the view at 3000 cycles is machine time (the grabs changed every 12–20 ms throughout,
the drawing itself; decisions s39 / s40), not copied.

**Loot menu** (0x644B), P structure: View (0x21AED, called at 0x65B4; `camp.md` "View"), Take (0x62B6), Pool
(0x25191), Share (0x252C3), D (0x27C38), Exit, G / O previous / next character (0x23819) with the party list after it;
the item list comes from 0x25C07. On entry START 0x3379 case 6 (0x645C); nothing else in the loop redraws.
Menu line: with money in the pool View, Take, Pool, Share; with items only View, Take, Pool; then Detect and
Exit when there are items and the current character has spell 5 or 11 among its memorised bytes 0x17–0x2B, else
Exit; with nothing left View, Pool, Exit. P pools only for a non-extended key (0x50 is also Down's scan code). E (or
the key 0) with money or items left (0x25C07 asked again): the exit question (0x6636–0x66DB, P + D): the first
text in colour 10 with the box cleared, the second in 15 running on after it (0709:0768), then "~Yes ~No" through the
menu helper 0x8B57 (`shop-format.md` "Exit"; in the Client the keyboard's Return answers the lit word too, a
deliberate difference, decided s48). Answer 1 (No) ends the menu with the question left in the box; any
other answer blanks the box (0709:0DD3 with 1, 17, 38, 22) and the menu runs again. Nothing left: the menu ends.
**The whole loop (W, run under emulation: `por_venue_oracle.py` "loot", test
`VenueProgramTests.Loot_menu_and_its_detect_cast_match_0x644B_under_emulation`, 400 menus with the cast run for real).**
Each pass (0x6465) asks 0x25C07 for the money flag (any of the seven pool dwords DS:67F4 + 4k non-zero) and the items
flag (DS:6810 not nil), then, only with items, walks the current character's memorised bytes 0x17 + k (k = 0..20) to the
first equal to 5 or 11 (Detect Magic, cleric / magic-user; a spell still to be memorised, id + 0x80, does not count) and
keeps its id in [bp−0x10B]; the line is "View Take Pool Share" (money), "View Take Pool" (items) or "View Pool", then
" Detect Exit" or " Exit". The menu routine 0x2CC8C runs with colours 13, 10, 15, the keypad flag 1, the repeat flag 1 and
its extended cell [bp−0x106] (written 0 first on every call, 0x2CCF6). **D** (0x65F0–0x6605): 0x27C38([bp−0x10B], ai 0,
announce 0, var [bp−0x106]); both Detect Magics have target mode 1 (the caster), so no cast message, no pick, no
question: the caster's invisibility goes (0x2BEBC), the memorised copy goes (START 0x202B), the routine 0x28101 adds
effect 5 (10 minutes at the v1.3 table; a second cast adds a second record, as 0x2C540 keeps an equal duration) with its
message (START 0x2B8B) and START 0x2383 blanks rows 18–22; then the loop runs again with no redraw (so Detect leaves the
line when the last copy went). Effect 5 on any party member makes the naming routine START 0xFE2 put "* " before a
magical item (`item-format.md`), and Take's list (0x6092) and View's Items name every item on every pass, so the marks
show there next. Core `LootRules` (`DetectSpell`, `MenuWords`, `Detect` → `CampCast.Run`), Client
`CampScreens.LootDetect`. **Extended keys.** The program: the D test (0x65F0) does not look at the extended cell, and
with the keypad flag the menu routine returns any zero-prefixed key's scan code, so F10 (scan 0x44) casts too, Detect on
the line or not; [bp−0x10B] is only written when a detect spell is found, so with none found in this menu the cast gets
an uninitialised stack byte as the spell id (emulation: the 0xEE fill) and otherwise the id last found, even for a
character without the spell (a free Detect Magic, the copy-removal finding nothing): an original bug. The other
collisions, none of which looks at the line either (0x65A6–0x6717, read): Del (0x53) = S, Share 0x252C3 (with no money
it shares nothing); Shift-F1 (0x54) = T, Take 0x62B6 (with neither money nor items it runs the item take 0x6184 on the
empty list: see **Take** below, the screen is redrawn and nothing else happens); Shift-F3 (0x56) = V, View; Home / End
(0x47 / 0x4F) = G / O, the only keys that reach 0x23819 here (so no first-member pick, unlike the camp's menus); P tests
the cell (0x65D5), so Down (0x50) does not pool. **Decided (user, s51):** Del, Shift-F1 and Shift-F3 act as Share, Take
and View, as the program, line or not; F10 acts as D only when Detect is on the line (then with the spell this pass
found), otherwise nothing (`LootRules.ExtendedKey`; Client `ChoiceRequest.ExtendedKeys`, `DosKeys.ExtendedScan` for the
BIOS's Shift-F1..F10 codes 0x54..0x5D). In the Client F1 stays the controls key; Shift-F1 is the program's other key and
answers Take in this menu. Take with nothing left redraws the loot screen in the Client too. Tests
`ShopRulesTests.Loot_extended_keys`, `VenueTests.Loot_extended_keys_follow_the_s51_rule`,
`CampPlayTests.Loot_menu_extended_keys_reach_the_menu`. **Client run on Xvfb (DOS art, saves `loot-shop` /
`loot-full`):** Shift-F3 opens View, Del shares the pool (Take / Share leave the line), Shift-F1 with the pool empty
redraws with the lit word kept (Pool); F10 on Bakshi (Detect on the line) casts it (Detect leaves the line with the last
copy), on Rhiannon (no Detect) does nothing.
**D** (a `por_test_saves.py`-style save C: CLRMON, TREASURE 100 copper with 133 = five random items, COMBAT;
Brother Sean's first memorised byte 5): on Brother Sean the line "View Take Pool Share Detect Exit"; Take → Items
listed five names without marks; D: "BROTHER SEAN / IS AFFECTED" (rows 18 / 19) with row 24 keeping the loot line,
Detect lit, then the box blanked and the line without Detect; Take → Items: "* " before each of the five. The Client
on the same save: the same steps and screens (the text box and row 24 under the message pixel-equal; its random items
differ: the treasure draw is not this check), with the loot line kept on row 24 under the cast's pause
(`ExploreScreen`: a pause in the loot keeps the last menu line, as in the camp).
**Take** (0x62B6, **W**: read whole and run under emulation, `por_venue_oracle.py` "lootTake", 400 cases, 80+ of them with an empty list, test
`VenueProgramTests.Loot_take_matches_0x62B6_and_0x6184_under_emulation`; Core `LootRules.Take` / `TakeItems`, Client
`VenueScreens.LootTake` / `TakeItems`). Its two var flags are the loot loop's money / items flags. No money (0x62C3):
the item take 0x6184, whatever the items flag. Money, no items (0x62CF): the coin take 0x25974, then START 0x3379. Both:
the "Take:" menu (0x630A: prompt "Take: ", line "Money Items Exit", colours 13 / 10 / 15, keypad flag 1, animate flag 1)
until done: M → the coin take and START 0x3379; I → the item take; E or 0 (Escape) → done; G / O → 0x23819 with the key
(0x633D / 0x634C) (the letters are no hotkeys of this line, so only Home / End, or the keypad's 7 / 1, get there); any
other key nothing. After every key START 0x1307 (00BA:0767) draws the party list, 0x25C07 is asked again and Take ends
as soon as either flag is clear (0x6370–0x6387): after the last item or the last coin the menu does not come back, the
loot menu does. The menu routine's other extended keys compare as their scan codes: Right (0x4D, keypad 6) is M, PgUp
(0x49, keypad 9) is I (the Client keeps Right moving the lit word and lets PgUp / keypad 9 act as I: `shop-format.md`
"Extended keys in the venue menus", decided s53).
**The item take 0x6184** (read whole): the position word 0 (0x619F); each pass the page 0x6092 (the window
(1, 1)–(38, 22) titled "Loot" through START 0x41F8, every item named, the list routine 0x2D669 from DS:6810 with
"Items: " / "Take" and Exit); T or Return (0x61BC) → the copy step 0x6F0D (stub 0028:002A) with the item: refused (its message) →
the page again; taken → the item unlinked (the head moved, or the link before it), its link cleared and the record
freed (FreeMem 0x3F), and the take ends when DS:6810 is then nil; any other key ends it. At the end START 0x3379
redraws the loot screen (text window empty). **On the empty list** (Shift-F1 with nothing left, the rule decided s51)
0x2D669 returns at its nil-head exit (0x2D69C: position 0, no item, key 0, no menu drawn, no key waited for, the
shared cell DS:6B2B untouched), so the take ends at once: no hang, no state change. **D** (`por_test_saves.py` save E,
the 51 copper left after the gnoll's share all taken, "View Pool Exit"; Shift-F1 sent as Shift_L + F1 by
keycode and, as the control, Shift-F3 the same way, which opened View; 60 fps capture): the screen blanks and the loot screen is drawn again over about 20 frames (frames, chest, party list;
the "Loot" title never showed), row 24 kept "View Pool Exit" throughout, the lit word unchanged (Pool when Pool was
lit before). The Client: no page, `VenueRedrawn` (text window emptied), the lit word kept. The oracle's empty cases log
exactly the window, the empty page and the redraw, DS:6B2B unchanged.
**Summary** (0x5E94): the text box is cleared, then one result line: with DS:443A (a hostile that did not flee) or a
duel (DS:84D4): in a duel the duel-lost text when DS:84DA = 0, else the duel-won text; outside a duel the party-won
text. Otherwise the party-fled text when DS:443B is set, else the treasure-found text (a COMBAT with no monsters). Then
the experience line (the duelist's or each character's share, DS:84D6; after the party-fled and the duel-lost texts the
share shown is 0, whatever was passed: run under emulation, `por_summary_oracle.py` / `SummaryProgramTests`, 192 cases,
16 flag combinations × shares, the window, every fixed-cell line and the menu text; otherwise
DS:84D6 as left, which is stale only when no one won, no one fled and $6DE6 = 1, not reached in a normal fight; Core's
share is 0 whenever no one won) and a key prompt through the menu routine. **Rows (read, checked in DOSBox-X):** the
screen is a full-screen window (START 03F1:02E8 with 1, 1, 38, 22, no title); colour 10 at column 1: the result on row
3, the experience text and the share on row 5, the "experience points" text on row 7; then the menu routine 0x2CC8C on
the lower-case press-enter text with colours 15, 15, 15 (all white). The routine starts an entry at each digit or
capital (set at its CS:00AB, 0x2C99A), so that text has none and the shared cell goes back to 1 (0x2CCE7): the loot menu
opens on View. The loot menu (0x644B) first redraws the screen for DS:49F3 = 6 (START 0x3379 case 6): the explore frame,
PIC block 1 (the treasure chest) in the view, the party list, no position line, an empty text window. The "continue
battle" question (0xA1A5) is the yes/no routine 0x2D9A0 (opens on No).

## Shop (0x7212) — P

**Screen (D):** the shop and the temple run in interface state 1; their redraw (START 0x3379 case 1: 0x32CA(1),
the frames and the inner view box, then 03D0:003E with DS:49FD / 49FE and 03D0:0039 (3, 3, 1): the head + body last
given to 0x79E4, view3d.md "The shop and temple box", none here) leaves the **view box empty** and draws **no
position line**; the party list is there, the text box empty, the menu on row 24. A PICTURE
before CLRMON (as the New Phlan shop's script, ECL3 block 0 $A248) is not shown. Leaving with Exit: the 3D view and
the position line come back with the step, and the command line opens on the shared cell left by the shop menu
(Exit, entry 4: Search). Client: the view box blank and no position line while `Venue.Shop`; pixel-equal apart
from its help lines. **With a picture still armed** (checked in DOSBox-X, test saves: PICTURE 2 then the shop or the
temple with no CLRMON): the view box is just as empty on entry and again after View → Exit, and Exit shows the 3D view
with the step, as with CLRMON. Between menus: View's menu offers only the entries 0x21AED builds (a fighter with items
and money: Items, Trade, Drop, Exit), so its Exit leaves the shared highlight on the shop menu's 4th entry, Appraise
(DOSBox-X); the Client's View page uses the same entries. As the first menu after a Load (vector 4 opening the shop)
with $4AFF set, the menu runs a loaded picture in the box until the loop draws its screen again (P + D, training.md
"The picture under $4AFF on other pages").

DS:49F3 = 1, the 28 bytes of the money pool DS:67F4 are zeroed, DS:6DC0 (a byte, not the VM cell) = 0, and every item
of the treasure list DS:6810 is named (START 0xFE2): **the shop's stock is the treasure list**, filled by TREASURE
before COMBAT. Menu loop (0x2CC8C): Buy, View, Take, Pool, Share, Appraise, Exit while the pool holds money or items
(0x25C07), else Buy, View, Pool, Appraise, Exit. Keys: B buy (0x7035), V view the character (0x21AED), T take
(0x25974), P pool (0x25191), S share (0x252C3), A appraise (0x2663B), E exit (with money left in the pool a yes/no
question first; leaving keeps it), G / O previous / next character (0x23819).

Buy, sell, identify, take, pool, share, appraise and the coin rules: `shop-format.md`.

## Temple (0x5280) — P

Same frame as the shop (DS:49F3 = 1, pool zeroed, DS:6DC0 = 0). Menu: Heal, View, Take, Pool, Share, Appraise, Exit
(or Heal, View, Pool, Appraise, Exit with an empty pool). H opens the heal list (0x4F4E, 10 entries):

The entries, their conditions, prices, payment and the heal and raise-dead rules: `shop-format.md` "Temple".

## CALL ids (handler 0x3A15) — P

The handler subtracts 0x7FFF from the raw operand address and compares:

| Address | Routine | What |
|---|---|---|
| $2C90 | 0x3A44 | event byte DS:6AB1 read again (0x2EE71; modelled); with DS:4431 set and any redraw flag (84E0/84E3/84E5/84E6/84E8) set, redraw the view and clear the flags |
| $8000 / $8001 | 0x8F42(1 / 0) | duel set-up (`character-format.md` "XP award"); with 1 the copy also gets in play = 1, 0x10F = 1, 0xBF = DS:6F83, the name from the program's Pascal string at GAME.OVR 0x8F3D (text key `Duel.CopyName`, s148), no effect list, and combat icon `CPIC` 11 is loaded into slot DS:6F83 (DS:6F83 not advanced) |
| $BA03 | 0x3AC6 | sound by DS:84CC (8 or 10) |
| **$C01E** | **0x8EAE** | **one square forward**: facing 0: y − 1 (0 → 15), 2: x + 1 (15 → 0), 4: y + 1 (15 → 0), 6: x − 1 (0 → 15), other facings no move; then the event byte DS:6AB1 (0x2EE71) and the wall type ahead DS:6AB0 (0x2ED72) are read again. Nothing is drawn: the window keeps the old square's view (and the position line its old square) until the next redraw (DOSBox-X s130, `cotab-ecl.md` section 7 row $C01E) |
| $C018 | 0x3AFA | in the 3D view (DS:49FA = 1) the wall type ahead DS:6AB0 is read again |

DOSBox (`edge_exit_east`): from save A facing east at 15,4, one step off the edge left the party at 0,4 (one
$C01E move, wrapped; the program takes no step of its own after a vector 0 that switched scripts), and the replay
matches cell for cell, including the wall type ahead and the event byte (the comparison checks $C04E/$C04F). **D**
for $C01E. The view redraw (0x2DCF4) re-reads only the event byte, not the wall ahead.

$C01E is the town scripts' edge exit: vector 0 of ECL2 block 20 ($9945) runs it when the step leaves the map
($6DD5 ≠ 0), right before NEWECL. **It is not the encounter flee move**: in block 20 the flee path ($B225) moves
the party itself, with `RANDOM #3, [$C04D]` (facing) and two GETTABLEs from $B6F2 / $B6F7 into $C04B / $C04C, then
CALL $2C90 and the search vector. The `encmenu_flee` capture is replayed with no CALL model at all.

## Open `[?]`

- Placement, the arena, direction/distance and moves (fight start 0xE402, 0x12E22–0x13465, 0x14E38, START 0x30FB)
  are read in `combat-map.md`; the menu, sweep and turn undead in `combat-menu.md`; the AI in its own spec.
- Spells (0x14C0F, 0x27C38); the effect handlers (0x2B1E4 triggers); the stat recalculation's effect on THAC0/AC
  during a fight.
- Summary screen (0x5E94): byte 0000:0013 in the no-fight case settled by rule (b) s173 ("Without a fight").
- Shop/temple: see `shop-format.md` "Open".
