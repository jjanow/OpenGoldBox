# The camp's FIX in Curse of the Azure Bonds (DOS v1.3), and rest re-memorising in the later programs

Read from the program with the Ghidra / retrore project `~/snap/ghidra/common/cotab13` (addresses `tpov_NNNN:off` are
overlay units of GAME.OVR, `bin/cotabaddr` turns them into file offsets). Status marks: **P** read in the program, **D**
checked in DOSBox-X, none left unsettled (s151). Record offsets are Curse's (the 422-byte record, `cotab-character-format.md`),
with PoR's in the port (`src/GoldBox.Core/Game/CampFix.cs`; since s198 run through the shell's `ShellFix` on PoR and Curse).

## Where it is (P)

The camp unit is `tpov_009d`. Its camp menu `tpov_009d:242b` (PoR's 0x196A0) shows Curse's camp line (DS:042E, the
PoR line with Fix before Exit) after a prompt with no trailing space, so the items start at column 5 and the line is
exactly 40 columns. The key F calls `tpov_009d:2338` with the camp's interrupted flag; an interrupted FIX ends the camp
as an interrupted Rest does (the area then runs its vector 3). View, Magic, Rest and Alter set DS:72AE := 1 first; Save
and F do not. DS:72AE is Curse's **shared menu highlight**, PoR's DS:6B2B (`MenuHighlight`): the menu
routine `tpov_0104:03d8` opens on the entry it names (back to 1 past the last entry) and moves it with ',' / '.' and
hotkeys; the item list routine `tpov_0104:0e9f` stores 1 and the yes/no routine `tpov_0104:11e4` stores 2, as PoR's
0x2D669 / 0x2D9A0; start-up `tpov_0060:0054` sets 1. So in Curse the camp's View, Magic, Rest and Alter open their
first menus on the first entry (PoR's camp leaves the cell as it is), while F leaves it on Fix: FIX shows no menu (its
rest runs with the display flag 0), so the camp line comes back with Fix lit. The port does the same: the F hotkey
moves the shared cell to Fix and nothing in FIX moves it; the reset before the other commands is Curse's, not PoR's,
and is not followed (the camp is PoR's).

## FIX (`tpov_009d:2338`) — P, D

FIX never touches the memorised spells. The rule book's story (clerics memorise cures, cast them, and memorise their
old spells again) is modelled only as dice and game time:

1. **Missing HP** (`:208f`): Σ (max HP 0x78 − HP 0x1A4) over every member (a 16-bit sum, no status test). 0: FIX does
   nothing at all (no message, no time).
2. **Memorised cures** (`:1f22`): for every member whose status 0x195 is 0 ("okay", `:1f02`; no other test, and no
   disease test anywhere: Curse has no diseased rule), each of the 84 memorised bytes 0x1E..0x71 equal to Cure Light
   Wounds (3) adds 1d8 to a pool, Cure Serious Wounds (0x3A) 2d8+1, Cure Critical Wounds (0x47) 3d8+3. A pending
   byte (bit 7) is not equal, so it does not count. The spells stay memorised.
3. Missing HP again; 0 would redraw the party list and stop (never happens: step 2 heals nobody).
4. The rest time DS:7580 (14 bytes, PoR's DS:6DC2) is copied to a local.
5. **The rest time** (`:20ed`), in minutes, per okay member, from its cleric spell slots (spells per day: level 1 at
   0x12D, level 4 at 0x130, level 5 at 0x131): 15 per level 1 slot, 60 per level 4 slot, 75 per level 5 slot, plus a
   base of 240 when it has level 1 slots, 360 when it has level 4 or 5 slots (the 360 replaces the 240). The longest
   member's total is the time. A "capacity" adds 27 per member with level 1 slots, and 34 (level 4 only) or 78 (any
   level 5) per member with higher slots. When the party misses fewer HP than the capacity, the time is divided by
   (capacity div missing), taken as a byte. Then hours = m div 60, ten minutes = (m mod 60) div 10, minutes = m mod
   10 (days as they were: 0 in a fresh camp). Three faults, below.
6. **The rest** (`tpov_00b6:0cef` with its display flag 0): the camp's rest loop (PoR's 0x24A66) with the rest time
   set by FIX, so: no rest-time menu, no key poll or stop question, the rest time not shown every 5th tick, nor
   before the day's heal message (`:08a1` draws it only with the flag), and no clearing of the text box at the start.
   Everything else is the same: each party position's preparation timer := 0, the per-tick rest time −5 minutes, the
   clock +5 minutes with the effect timeout, the 1-HP heal of the whole party every 288 ticks with its message and key,
   pending spells finished (`:0b4d`, `:0c03`; their message draws the rest time, `:0960`), and the interruption roll
   (zone +0x5A4 ticks, 1d100 ≤ zone +0x5A6) with its message. The text box is cleared at the end.
7. **Interrupted:** FIX returns at once: no healing at all (the pool of step 2 is lost too), and the rest time is not
   put back.
8. **Slot cures** (`:1fdd`): the okay members' level 1 slots summed × 1d8, then level 4 × (2d8+1), then level 5 ×
   (3d8+3), into the pool. Random draws: step 2's, then the rest's interruption rolls, then these.
9. **Healing** (`:2280`): in party order, every member below its maximum gets min(missing, pool) through the heal
   routine `tpov_00e3_23d5` with its bypass flag 0 (PoR's 0x2C647 without bypass: only statuses okay, animated,
   unconscious and dying are healed, and the dying become unconscious); the pool goes down only when the heal took.
10. The party list is redrawn and the rest time put back from step 4.

The dice routine `tpov_00e3_1381(sides, count)` sums count × (Random(sides) + 1), as PoR's 0x2BCCD.

**DOSBox-X (a `cotab_dosbox_game.py` copy, EGA, 10000 cycles; the shipped save A, MATHEW's HP edited in
`CHRDATA1.SAV`; Begin, the opening texts, Encamp at 7,13 at 00:00; SHARA the only cleric, 5 level 1 slots, no level 4
or 5 slots, nothing memorised).** The camp line: the prompt, then the first item at
column 5 and the last ending at column 39.
- MATHEW at 1 of 49 (missing 48, above any capacity): F, and after a moment the clock reads 05:15 (240 + 5 × 15) and
  MATHEW 20 (5d8 = 19); the text box blank, no message, the menu with Fix lit.
- MATHEW at 39 of 49 (missing 10): the clock reads 01:20 and MATHEW 49. 315 div 4 = 78 minutes, rested in 5-minute
  ticks: 80. With the capacity starting at 0 it would be 27 div 10 = 2, 157 minutes, 02:40: so in DOS the capacity
  starts at 14 (below).

## Faults in `:20ed` (fixed in the port; `original-bugs.md`)

- **The capacity is never set.** Its word [bp−2] is only added to. The caller's last call before `:20ed` is the Move
  of step 4, whose last pushed argument (the count, 14) sits in that very stack word, so DOS starts it at 14 (the
  DOSBox-X run above: 01:20, not 02:40). The port starts at 0.
- **Stale slot times.** The per-member slot times [bp−0xA], [bp−0xC], [bp−0xE] are set only for okay members: a
  member who is not okay after a cleric re-uses that cleric's times, so the cleric's capacity is counted again. The
  port counts nothing for such a member.
- **Divide error.** The divisor is (capacity div missing) as a byte: a quotient of 256, 512… gives 0 and the program
  stops with a divide-by-zero runtime error. The port leaves the time as it is then.

## The port onto PoR (`CampFix`; standard since s198, no option)

PoR's record: status 0x10C, max HP 0x32, HP 0x11B, the 21 memorised bytes 0x17..0x2B, cleric level 1 slots 0xB2.
PoR has no cleric spells above level 3, so the level 4 and 5 slot counts are 0 (a direct read of "level 4" through
`SlotsFor` would hit the magic-user bytes) and only Cure Light Wounds (PoR's spell 3 too) is ever memorised. The rest
is PoR's own loop (`CampRest.Run(ui, quiet: true)`), with its 1-HP day heal, preparation and interruption; the heal is
PoR's 0x2C647 (`EffectHandlers.RestoreHitPoints(c, n, false)`), so a rotting member is not healed, as in PoR.
Until s198 an option (CAMP FIX: OFF / CURSE / POOLS) put Fix on PoR's camp line. Since s198 (backlog step 18b merge
step 5) FIX is standard on every game: the shell's camp line (`ShellCamp`, SAVE LOAD VIEW MAGIC REST ALTER FIX EXIT)
runs `ShellFix` with this rule on PoR and Curse (`CampCare.FixRulesOf`), SotSB's `SotsbCampFix` on SotSB and PoD's
`PodCampFix` on PoD. One FIX is one round of the game's rule; the party picks FIX again while still hurt.

## REST re-memorising (P): not in Curse, not in SotSB

The rule books of CotAB, SotSB and CoK say a cast spell is gone until memorised again; those of PoD, DKoK, DQK, GtSF
and TotSF say a rest memorises again the spells cast. The programs:

- **Curse:** the cast `tpov_00c2:12e1` (out of a fight, its "lose it" branch, and after a cast) calls
  `tpov_00ed:1520(spell, caster)`, which writes 0 into the first of the 84 bytes 0x1E..0x71 equal to the spell. The
  rest's preparation (`tpov_00b6:0960` memorise, `:0a22` scribe) finishes only bytes with bit 7 set. Nothing keeps
  a cast spell: Curse does not re-memorise.
- **SotSB v1.3** (project `~/snap/ghidra/common/sotsb13`): the same routine at `tpov_0151:149f` (75 bytes from 0x1E,
  the found byte := 0), called three times from the cast `tpov_0113:1403` as in Curse. SotSB does not either.
- **Pools of Darkness v1.10** (new project `~/snap/ghidra/common/pod110`, README there): **it does.** Its copy of the
  routine, `tpov_00ec:186d(spell, caster)`, walks the 141 memorised bytes 0x1E..0xAA and gives the first byte equal to
  the spell bit 7 (pending) instead of 0. Its callers are the cast `tpov_00bb:121c` (three calls, as Curse's `12e1`) and
  the fight's lost spell `tpov_007c:0542`. The camp keeps those pending bytes: the camp menu `tpov_006b:2829` runs
  `tpov_006b:0221` on entry and exit, which clears only the scroll flags of the party (`:01a9`; PoR's 0x17A45 clears the
  pending memorised bytes as well). The preparation time `tpov_006b:0000` is PoR's 0x17831 (4 or 6 base hours, 15
  minutes a level) and counts a pending byte only when record byte 0x1EE is non-zero. **0x1EE is PoD's "in play" byte,
  PoR's 0x10D**: GBC's PoD record list names it "enabled"; PoD's FIX sets it to 1 together with status 0x1ED := 0 and HP
  0x1FC := 1 whenever it brings a member back (Stone to Flesh, Neutralize Poison on a poison death, Raise Dead), as
  PoR's temple Stone to Flesh sets status 0, in play 1, HP 1; the rest's memorise step `tpov_00b2:07c4` also skips a
  member with 0x1EE = 0, and `tpov_006b:03be` refuses a current character with 0x1EE = 0 (its not-able message). PoR's
  0x17831 and 0x246F1 have no in-play test. Memorize's keep question, answered No, still drops every pending byte
  (`:0165`, called at `:0ab0`). So a cast spell comes back by the next rest that is long enough, with the usual
  preparation time and memorise messages: no separate step.
- The PoD camp menu (`tpov_006b:2829`, DS:32A5) has the same Fix entry as Curse; its routine is `tpov_006b:26f2`
  (next section).

## PoD's FIX (`tpov_006b:26f2`) — P

Read whole from the disassembly (Ghidra's decompile of `:20c8` stops each branch at its first string copy,
which it takes for a routine that never returns, so the cure step was read instruction by instruction). Nested
procedures share 26f2's frame; words below are [bp−n] of 26f2. Record offsets PoD's (GBC's PoD record list, matched
by every use here): Wisdom 0x15, Constitution 0x19, race 0xAD, max HP 0xB2, known spells 0xB2 + spell id (1 = known),
cleric slots of levels 1–7 0x17D–0x183, druid level 2 0x187, magic-user levels 3, 4, 6 0x191, 0x192, 0x194, levels
0x151–0x157, highest levels 0x15F–0x165, status 0x1ED, in play 0x1EE, HP 0x1FC. Spell ids from PoD's spell-name table
(GAME.OVR strings, 0x23 bytes apart from Bless = 1): Cure Light Wounds 3, Heal 36, Cure Blindness 37, Remove Curse 43
(magic-user's 89), Cure Serious 58, Neutralize Poison 67, Cure Critical 71, Raise Dead 75, Resurrection 105, Stone to
Flesh 113. Effects (GBC's PoD list): 0x21 blind, 0x24 accursed, 0x37 poisoned, 0x0F / 0x16 slow poison, 0x44
mentally enfeebled.

1. **Gate.** Nothing when the area forbids magic (zone byte [DS:87F8]+1 ≠ 0, the test `tpov_006b:03be` answers with
   its no-magic message) or no HP are missing (`:1b34`: Σ max HP − HP over every member, no status test).
   A party that is only blind or cursed gets nothing.
2. **Capacity and spell counts** (`:189f`), per okay member (`:187f`: status 0): into the capacity word [bp−2], 9 per
   level 1 slot if it knows Cure Light Wounds, 17 per level 4 slot (Cure Serious), 27 per level 5 slot (Cure
   Critical), 50 per level 6 slot (Heal, which also counts the level 6 slots as Heals [bp−0x1B]). Counts, each from the
   slots of the spell's level when the spell is known: Neutralize Poison [bp−0x1F] (level 4), Raise Dead [bp−0xF]
   (level 5), Remove Curse [bp−0x13] (level 3 + magic-user level 3 for its 89), Stone to Flesh [bp−0x23] (magic-user
   level 6), Cure Blindness [bp−0x17] (level 3), Resurrection [bp−0xD] (level 6).
3. The rest time (14 bytes at DS:AE65) is copied to a local.
4. **Rest time** (`:1b93`), per okay member with Wisdom above 3: dice counts [bp−4] += level 1 + druid level 2 slots,
   [bp−6] += level 4, [bp−8] += level 5, [bp−0xA] += level 6; minutes 15 per level 1 slot, 30 per druid level 2, 60 per
   level 4, 75 per level 5, 90 per level 6, no base hours. The longest member's minutes are the time (the per-level
   minutes stay from the member before when one does not qualify; with the maximum that changes nothing). When the party
   misses fewer HP than the capacity, the time is divided by (capacity div missing), 16-bit (never 0 there). Hours, ten
   minutes and minutes into DS:AE6B / AE69 / AE67.
5. **The rest** `tpov_00b2:0b81(0)` with DS:AE64 = 1: the camp's rest loop with its display flag 0, as Curse's FIX
   (no rest-time menu, no stop question, the rest time not shown), and with AE64 set the memorise and scribe steps
   (`:07c4`, `:08a2`, the only readers of AE64) do nothing and return 0: **no pending spell is finished during a FIX**
   (Curse's FIX finished them). Interrupted: FIX ends at once (the caller's flag set), the rest time not put back.
6. **Dice** (`:1a4e`), added to the same word [bp−2]: 1d8 per [bp−4], 2d8+1 per [bp−6], 3d8+3 per [bp−8], 4d8+3 per
   [bp−0xA]. Nothing clears [bp−2] after step 2, so the pool is the capacity **plus** the dice.
7. **Cures** (`:20c8`), per member in party order: (a) while the member is drained (`:1807`: Σ highest − current level >
   0) and Restorations [bp−0x27] remain, spell 0x66 is cast on it through the spell dispatcher, one fewer (only the
   second round has any); (b) Heals left and the member enfeebled (0x44): 0x44 removed, blindness 0x21 removed if there,
   its healed message, one fewer, then `4d1e:186e(1)` and `(2)` on it; (c) Stone to Flesh left and status 7: status 0,
   in play 1, HP 1, its flesh message, one fewer; (d) Neutralize Poison left and poisoned (0x37): HP 0 → 1, 0x37, 0x16,
   0x0F removed (DS:A7DB = 1 meanwhile), in play 1, status 0, its poison-cured message, one fewer; (e) Resurrection or
   Raise Dead left, status 6 (dead) and race byte ≠ 0: 0x37 removed, HP 1, status 0, in play 1; with a Resurrection
   left: Raise Dead's count := 0, its resurrected message, one Resurrection fewer; else Constitution − 1 (if above 0),
   then from Constitution 14 on: d = max HP − rolled HP 0x17C (0 if not above), divided by a level sum when that is not
   0 (fighter, paladin and ranger levels × (Con − 14), the other classes' levels × 1 below Con 16 and × 2 from 16), and
   max HP − d when Con is below 17 or a fighter, paladin or ranger level is set; "has been raised from the dead", one
   fewer; (f) Remove Curse left and the member accursed (0x24): the remove-curse routine `tpov_00bb:3336` with the
   member (it removes effect **0x2B** with its uncursed message, else uncurses the first cursed item, unreadying it,
   with its item-uncursed message: never 0x24), its curse-lifted message, one fewer; (g) unless (b) ran, Cure Blindness
   left and the member blind: 0x21 removed from **the current character DS:9CEE**, the sight-restored message with
   **its** name, and **the count is not lowered**. Each message: the name and text through `0825:0a6f`, then
   `4f78:1b08(1, 10)`.
8. **HP** (`:1f85`), per member in party order: below its maximum, n = min(missing, pool); n > 0 and the heal
   `tpov_00e2:212c(0, n)` takes and n ≤ pool → pool − n (Curse's `:2280`).
9. The party list (`4f78:07c0`, `:301c`), the rest time put back from step 3 (and copied again).
10. **Second round.** Needs over every member (`:25bd`, no status test): drained, dead with race byte > 0, enfeebled
    (else blind), stoned, cursed, poisoned. Spells (`:1d63`), per okay member, added to what is left, with no
    known-spell test: Restoration and Resurrection += level 7 slots, Heal += level 6, Stone to Flesh += magic-user
    level 6, Raise Dead += level 5, Neutralize Poison += level 4, Remove Curse += magic-user level 4 + level 3, Cure
    Blindness += level 3. Minutes Σ weight × min(need, spells) (`tpov_00aa:3c48` is an unsigned word min): drained / Restoration 105,
    dead / Resurrection 105, enfeebled / Heal 90, stoned / Stone to Flesh 90; when no Resurrection is left, dead /
    Raise Dead 75 and Raise Dead's count := 0; poisoned / Neutralize Poison 60, blind / Cure Blindness 45, cursed /
    Remove Curse 45. The rest again (AE64 = 1); interrupted: the end. Else the cures of step 7 again (no HP step), the
    party list, the rest time put back.

So "FIX more than once" of the rule books is this second round inside one FIX, and the "healing spells" are the cures
of step 7. Messages are PoD's own texts at `tpov_006b:203f`–`:20ba`.

### The port onto PoR (CAMP FIX = POOLS; removed s198)

**Removed s198** (merge step 5, one FIX per game): the POOLS choice, `CampFix.Pools.cs` and its tests are gone; PoR
runs Curse's FIX, PoD its own `PodCampFix` on PoD's records (which fixes the same faults). Kept below as the record of
the port as it was.

PoR's party has cleric slots of levels 1–3 only (0xB2–0xB4) and magic-user slots of levels 1–3, no druid: every branch
but Cure Light Wounds (level 1), Remove Curse and Cure Blindness (level 3) counts 0 and never runs, so it is not ported
(a PoR spell of those ids does not exist for the party). The spell ids 3, 37, 43 and the effects 0x21, 0x24 are PoR's
too; known spells 0x32 + id, Wisdom 0x12, status 0x10C. The gate is the game's own no-magic cell: PoR's $49E5, on a Curse module Curse's $4BE5 (user, s119; Curse's own FIX `:2338` has no such test, its callees `:208f`, `:1f22`, `:1f02`, `:20ed`, `:1fdd`, `:2280` read s119). The rest is
`CampRest.Run(ui, quiet: true, prepare: false)` (PoR's loop, nothing finished). Remove Curse runs PoR's remove-curse
routine 0x29558 (`TempleRules.RemoveCurse`: the curse effect goes, its own messages); Cure Blindness removes 0x21 from
the member through the effect engine. The messages are PoR's spell texts for the same cures (the sight-restored message,
the curse lifted), shown as PoR's member messages with the pause; PoD's own texts are not in PoR's files. Kept as the
program has it: the low-Wisdom member's capacity counted, the second round's slots counted again with no known-spell
test. **Fixed** (`original-bugs.md`): the pool starts at 0 before the dice (the program kept the capacity in it, step
6), so a slot heals 1d8 as in Curse; Cure Blindness cures and names the member, not the current character, and counts
one spell per cure; Remove Curse removes the curse 0x24 it looked for (PoD's routine took 0x2B, below). Tests
(removed with it) `CampFixTests.Pools_*`, `CampCareTests.Pools_fix_on_the_party_of_the_dosbox_run` (the run's party, below, on PoR's
records through the Client's camp menu), the option row `CampCareTests.Camp_fix_row_steps_off_curse_pools`.

### Checked in DOSBox-X — D

PoD v1.10 (the WizardWorks floppies, unpacked into a scratch folder; the shipped party of `PODSAVE.EXE`, save slot A),
VGA, 3000 cycles, sound off, on Xvfb. Three patches on the scratch
`GAME.OVR` only, none in FIX: the journal word check accepts any word (tpov_0049:02e7 `je`→`jmp`, :0300 `jne`→`nop
nop`); the camp menu keeps Rest and Fix where the zone's rest encounter is certain (tpov_006b:28f1 `jb`→`jmp`; New
Phlan's quay, where the party loads, has zone bytes +0x2A = 1, +0x2B = 100 and the menu drops both); the rest loop never
rolls an encounter (tpov_00b2:0cde `jbe`→`jmp`), so no FIX is interrupted. Records edited in `CHRDATA*.SAV` / `.EFX`;
PoD recomputes slots and known spells from the levels on load, so the casters were set by level and Wisdom: DOMINIC
cleric level 1 (Wisdom 18: 3 level 1 slots), every other member Wisdom 3 (no dice, no time; GUY's 2 and ABAGAIL's 5 / 3
/ 2 level 1 / 4 / 5 cleric slots still give capacity 195 through the known cures), BINKY 60 of 89 (29 missing), CLARISSA
blind (0x21), PAINE cursed (0x24), BINKY current. Encamp at 11,2 at 00:04, F:
- the sight-restored message naming BINKY, then the curse-lifted message naming PAINE (name in its colour, the text
  below, each with the pause), then BINKY 89 of 89 (+29 from 3 dice of at most 8: the capacity was in the pool), the
  clock 00:14 (7 minutes = 45 ÷ (195 div 29), rested in 5-minute ticks), then the same two messages again and the clock
  01:44 (the second round: 45 × blind 1 + 45 × cursed 1). Saved afterwards: CLARISSA still carries 0x21, PAINE 0x24.
- A first run with the party as shipped (two high-level clerics): BINKY 1 → 89, 00:04 → 04:04 = 150 (147 = 885 ÷ (608
  div 88), in ticks) + 90, as the model above gives; no message seen (a fast run at 10000 cycles: a message may have
  passed unseen).

So the rest time, the two rounds, the pool and the faults are as read. The engine's POOLS (removed s198) differed only where it fixed
them: on the same party (PoR records) BINKY gets 3 × 1d8, CLARISSA and PAINE are cured in the first round, and the
second round has nothing to do (clock 00:15: 45 ÷ (90 div 29) with PoR's capacity of the three casters' level 1 slots;
PoD's extra 105 came from ABAGAIL's level 4 and 5 slots, which PoR has none of).

## The port of rest re-memorising (REST MEMORIZES; an option until s196, now standard in the shell)

From PoD: `FightSpells.RemoveSpell` (PoR's START 0x202B, used by the camp's Cast, a fight's cast and a lost spell)
gives the slot bit 7 instead of 0, and the camp's entry and exit reset (`CampCare.ResetParty`) keeps pending memorised
spells, dropping only the scroll flags. PoR's own preparation time and rest then memorise them. **Decision (ours):**
PoD's in-play test (0x1EE) in its preparation time and its rest's memorise step is not ported: the option
takes PoD's keep-pending rule only, the rest stays PoR's whole, where a member out of play has its pending spells
counted and memorised as with any pending Memorize in PoR. A pending spell is not castable (lists take bytes 1..0x7F
only), as in PoR.
