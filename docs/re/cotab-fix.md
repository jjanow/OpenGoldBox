# The camp's FIX in Curse of the Azure Bonds (DOS v1.3), and rest re-memorising in the later programs

Read from the program in s75 (2026-11-29, phase 6 lane A) with the Ghidra / retrore project `~/snap/ghidra/common/cotab13`
(addresses `tpov_NNNN:off` are overlay units of GAME.OVR, `bin/cotabaddr` turns them into file offsets). Status marks:
**P** read in the program, **D** checked in DOSBox-X, `[?]` not settled. Record offsets are Curse's (the 422-byte
record, `cotab-character-format.md`), with PoR's in the port (`src/GoldBox.Core/Game/CampFix.cs`).

## Where it is (P)

The camp unit is `tpov_009d`. Its camp menu `tpov_009d:242b` (PoR's 0x196A0) shows Curse's camp line (DS:042E, the
PoR line with Fix before Exit) after a prompt with no trailing space, so the items start at column 5 and the line is
exactly 40 columns. The key F calls `tpov_009d:2338` with the camp's interrupted flag; an interrupted FIX ends the camp
as an interrupted Rest does (the area then runs its vector 3). The other commands set DS:72AE := 1 first; F does not
(`[?]` what DS:72AE is for).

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

**DOSBox-X (s75, `cotab_dosbox_game.py` copy, EGA, 10000 cycles; the shipped save A, MATHEW's HP edited in
`CHRDATA1.SAV`; Begin, the opening texts, Encamp at 7,13 at 00:00; SHARA the only cleric, 5 level 1 slots, no level
4 or 5 slots, nothing memorised).** The camp line: the prompt, then the first item at column 5 and the last ending at column 39.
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

## The port onto PoR (`CampFix`, option CAMP FIX, off = PoR)

PoR's record: status 0x10C, max HP 0x32, HP 0x11B, the 21 memorised bytes 0x17..0x2B, cleric level 1 slots 0xB2.
PoR has no cleric spells above level 3, so the level 4 and 5 slot counts are 0 (a direct read of "level 4" through
`SlotsFor` would hit the magic-user bytes) and only Cure Light Wounds (PoR's spell 3 too) is ever memorised. The rest
is PoR's own loop (`CampRest.Run(ui, quiet: true)`), with its 1-HP day heal, preparation and interruption; the heal is
PoR's 0x2C647 (`EffectHandlers.RestoreHitPoints(c, n, false)`), so a rotting member is not healed, as in PoR.
The Client's camp line puts Fix before Exit and, as Curse, starts the items right after the prompt's colon
(`CampCare.MenuLine`).

## REST re-memorising (P): not in Curse, not in SotSB

The rule books of CotAB, SotSB and CoK say a cast spell is gone until memorised again; those of PoD, DKoK, DQK, GtSF
and TotSF say a rest memorises again the spells cast. The programs:

- **Curse:** the cast `tpov_00c2:12e1` (out of a fight, its "lose it" branch, and after a cast) calls
  `tpov_00ed:1520(spell, caster)`, which writes 0 into the first of the 84 bytes 0x1E..0x71 equal to the spell. The
  rest's preparation (`tpov_00b6:0960` memorise, `:0a22` scribe) finishes only bytes with bit 7 set. Nothing keeps
  a cast spell: Curse does not re-memorise.
- **SotSB v1.3** (project `~/snap/ghidra/common/sotsb13`): the same routine at `tpov_0151:149f` (75 bytes from 0x1E,
  the found byte := 0), called three times from the cast `tpov_0113:1403` as in Curse. SotSB does not either.
- **Pools of Darkness v1.10** (new project `~/snap/ghidra/common/pod110`, README there): **it does.** Its copy of
  the routine, `tpov_00ec:186d(spell, caster)`, walks the 141 memorised bytes 0x1E..0xAA and gives the first byte
  equal to the spell bit 7 (pending) instead of 0. Its callers are the cast `tpov_00bb:121c` (three calls, as Curse's
  `12e1`) and the fight's lost spell `tpov_007c:0542`. The camp keeps those pending bytes: the camp menu
  `tpov_006b:2829` runs `tpov_006b:0221` on entry and exit, which clears only the scroll flags of the party
  (`:01a9`; PoR's 0x17A45 clears the pending memorised bytes as well). The preparation time `tpov_006b:0000` is PoR's
  0x17831 (4 or 6 base hours, 15 minutes a level) and counts a pending byte only when record byte 0x1EE is non-zero
  (`[?]` what 0x1EE is; the survey ties it to party membership). Memorize's keep question, answered No, still drops
  every pending byte (`:0165`, called at `:0ab0`). So a cast spell comes back by the next rest that is long enough,
  with the usual preparation time and memorise messages: no separate step.
- The PoD camp menu (`tpov_006b:2829`, DS:32A5) has the same Fix entry as Curse; its routine is `tpov_006b:26f2`
  (not read: the rule books of PoD, DQK and TotSF say "healing spells" and that FIX can be chosen more than once, `[?]`).

## The port of rest re-memorising (option REST MEMORIZES, off = PoR)

From PoD: `FightSpells.RemoveSpell` (PoR's START 0x202B, used by the camp's Cast, a fight's cast and a lost spell)
gives the slot bit 7 instead of 0, and the camp's entry and exit reset (`CampCare.ResetParty`) keeps pending memorised
spells, dropping only the scroll flags. PoR's own preparation time and rest then memorise them. The 0x1EE test of
PoD's preparation time is not ported (PoR's routine is kept). A pending spell is not castable (lists take bytes 1..0x7F
only), as in PoR.
