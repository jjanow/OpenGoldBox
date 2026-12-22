# Pools of Darkness v1.10: spells

The spell unit `tpov_00bb` of PoD's GAME.OVR (SotSB's `tpov_0113`, Curse's `tpov_00c2`) and the rolls of `tpov_00e2`
(SotSB's `tpov_0145`), read in the `pod110` Ghidra project and run under unicorn by `tools/scripts/pod_spell_oracle.py`
(private fixture `tests/fixtures-private/pod/program-v1.10/spells.json`, 3143 cases; `PodSpellProgramTests`) and
`tools/scripts/pod_spell_routines_oracle.py` (fixture `spell_routines.json`: every other DS:AB3E routine, the cast, the
scroll lists and the spend; `PodSpellRoutineTests`, s176 lane E2). SotSB's
spells (`sotsb-spells.md`) and Curse's (`cotab-spells.md`) are the models; this file says where PoD differs. Read s176
(lane E).

Core: `FightSpells.Pod.cs` (castable test, class levels, casting level, range, duration, the routine table, the
resolution, the touch roll, the routines ported so far, the pick), `PodSpellLists.cs` (the lists),
`EffectHandlers.PodRolls.cs` (the saving throw's dance test, non-weapon damage), `EffectHandlers.PodDispatch.cs`
(the class dispatch, magic resistance, immunities; the handler bodies come in through `EffectHandlers.PodHandler`),
`FightSpells.PodRoutines.cs` (the other routines, s176 lane E2), `PodScrolls.cs` (the scroll lists and the spend). PoD's `FightSpells` run with
`Pod = true` and `Cotab = true`; its `EffectHandlers` with `Cotab = true` and `PodRolls = true`.

## 1. The spell table

DS:651A + 16·id, ids 1..126 (`tpov_00bb:6dfb` and the lists loop to 0x7E). PoR's 16 fields. Ids 1..100 are SotSB's
spells (names DS:53CD + 35·id); the item powers 57, 59–65, 95, 97, 99 keep their ids (class 3); 101..109 (SotSB's empty item
powers) are new real spells, 110..117 SotSB's, 118..126 new (level 5, 8 and 9 magic-user spells). **The casting class (+0) is Curse's numbering
again: 0 cleric, 1 druid, 2 magic-user, 3 item power** (SotSB: 0, 1, 3, 4). The target mode (+7) is SotSB's: 1 the
caster, 2 one member, 3 the whole party.

## 2. Class levels `tpov_0102:1276`(class, creature), the castable test `tpov_00bb:0000`(creature, id, scroll)

PoD's record (510 bytes, `pod-records.md`): levels 0x151 + class, old levels 0x158 + class (cleric, druid, fighter,
paladin, ranger, magic-user, thief), race 0xAD (5 = human), level at the class change 0x139. L(k) = the level 0x151 + k,
or the old one 0x158 + k when it is higher (unsigned) and the old-class test `tpov_0102:0c12` holds: 0x139 below (unsigned)
`:0ba1`'s level (a human's first non-zero level of 0x151..0x156, else 0x157; another race 0). SotSB's adds the two
levels; PoD takes the higher.

Castable (id AND 0x7F, abilities and levels unsigned): 0 Wisdom > 8 and (L(cleric) ≠ 0 or L(paladin) ≥ 9); 1 Wisdom >
8 and L(ranger) ≥ 7; 2 Intelligence > 8, then yes when L(magic-user) ≠ 0 and not (a human with body armour readied,
0x1B3 / 0x1B5, in a fight, DS:880C = 5), yes when L(ranger) > 8, from a scroll yes when L(thief) > 10; 3 and others no.
Confirmed: 400 cases.

## 3. Casting level `tpov_00ec:2d90`(spell, cap), range `:0d5b`, duration `:0e1d`

Level, on DS:9CEE: L(cleric) = 0, L(magic-user) = 0 and L(ranger) < 8 → 6; else (signed) 0 → max(L(cleric),
L(paladin)), 1 → L(ranger) − 7 (below 0: 0), 2 → max(L(magic-user), L(ranger) − 8), 3 → 12. DS:AE61 (an item casts)
and class ≠ 3 → 6. With cap ≠ 0 a level above 31 (signed) → 31: the resolution's effect strength and two routines pass
cap 1; range and duration 0.

Range: fixed + per level × level (a byte; **no ÷ 4**, SotSB has one); with an item per level × 6 + fixed; **spell 0x7D
(Power Word Kill) ÷ 4**; 0 with an area → 1; 255 → 1. Duration: 0x1A 3780; 0x39 / 0x3D 5d4; 0x3B 1d4 × 10 + 40; **0x7A
(Mind Blank) 1440; 0x79 (Otto's Irresistible Dance) 1d4 + 1**; else fixed + per level × level (SotSB's 0x28 case is
gone). Dice `tpov_00e2:1374`(count, sides): count × (Random(sides) + 1), a byte. Confirmed: 400 level cases, 100 dice.

## 4. The lists `tpov_00bb:09de`(mode), row builder `:0502`

SotSB's walk with PoD's sizes: 141 rows (ids DS:83BF, counts DS:8332, node list DS:832E). Mode 0 the **141** slots
0x1E..0xAA (byte 1..0x7F, castable with scroll 0), 5 those above 0x7F; 1 the book 0xB2 + id (ids 1..126) **whose slot
byte for the spell's class and level (0x17C + 9·class + level) is ≠ 0**, castable; 4 (training's) **the ids of class 2
not in the book whose magic-user slot byte 0x18E + level is ≠ 0** (no castable test; SotSB's learn table is gone).
Rows sort by level (unsigned), a repeat counts; the heading pass is Curse's. Confirmed (modes 0, 1, 4, 5): 240 cases
(ids, counts, the heading and row sequence).

**The scroll modes** (`PodScrolls`, SotSB's `SotsbScrolls` without its bundles): 2 `:0858`(0, 0) on the item DS:AB3A
(DS:8510 := 0 first); 3 / 6 `:095a`(1, 0 / 1): the item pointers DS:844C + 4·k (49) cleared, DS:8510 := 0, each item of
the caster's list (0x1A7, link +0x2A) that is readable (`:6c36`: type +0x2E 0x27 or 0x28; **no bundle type**) through
`:0858`; **7 lists nothing** (no branch). `:0858`(skip, pending): with skip an item whose class byte (the item table
DS:94D6 + 16·type) is 12 adds nothing; the item identifies itself (+0x35 AND 0xF8) when the reader carries 0x10 or has
a cleric level (`tpov_0102:1276`(0)) and the item's class is 12; still hidden (+0x35 AND 7) nothing; else the bytes
+0x3C..+0x3E (pending: above 0x80; else not 0) each a row `:0335`(byte) and its item at DS:844C + 4·DS:8510 (DS:8510 +
1). **No castable test** (SotSB's ended a record's rows at a spell the reader could not cast). The row builder `:0335`:
a heading when the row's level (DS:651B + 16·(byte AND 0x7F)) differs from the last row's (the first: from 0), the
star when the byte is above 0x7F, the id into DS:83BF. The spend `:6c6b`(c, item, spell): the last of +0x3C..+0x3E
whose value AND 0x7F is the spell := 0, the charges +0x2F − 1, below 100 the item leaves the list (`tpov_00ec:18ef`).
Confirmed: 220 list cases (modes 2, 3, 6, 7: nodes, ids, the rows' items, the items' +0x35; mode 2 with a nil DS:AB3A
reads low memory, rule (b), not compared) and 120 spends.

**The menu `:0123`(action, var index)** (ported as `PodSpellMenu.Run` until s197; since backlog step 18b merge step 4 the
spell list is the shell's list page, `GoldBox.Core/Shell/ShellMagic.ChooseSpell`: the row picked is the spell, Escape
none; the reading below stays the record of the program; called by the spell list `tpov_00aa:30f3` after the rows):
the prompt DS:27DE "Choose Spell:", bottom row 0x16, last word 0, `tpov_0108:00cb`(0), the redraw flag 0, DS:AAE5 = 1;
the words by action: 1 "Cast", 2 "Memorize" (bottom 0x0F, redraw := DS:AE88), 3 "Scribe", 4 "Learn", 5 "Keep" with
the prompt DS:2978 "spells OK? "; any other action no prompt, no words, last word 0xFF. Exit unless action 4. An index
below 0 sets the redraw flag and becomes 0; actions 1 and 4 set it too. The list `tpov_0108:1d45`(prompt, words, 1, 5,
0x26, bottom, DS:832E, exit, last, var redraw, var index, var picked) until it answers 0 or 0x1B; k = the rows not
headings (+0x29 = 0) before the picked node (a byte; none picked: all of them); answer 0 → DS:83BF + k, else 0; action 3
sets DS:AB3A := DS:844C + 4k whatever the answer; the list released (`tpov_0108:2363`). Confirmed: 400 cases (every
action, the list window's answers scripted; `pod_spell_menu_oracle.py`, s185).

## 5. The routine table DS:AB3E + 4·id (`:6dfb`) and the routines ported

`FightSpells.PodRoutines` (tpov_00bb offsets, the builder run under the oracle). Entry 0 is the pick `:10e6`.

**The pick `:10e6`(spell, ai, var done)** (outside a fight): the list DS:AD3A / DS:AD3B + 4·k is the caster, done 1;
mode 1 so; 2 the redraw `tpov_00ec:2ed1`, the remembered target DS:9CE6 replaces the caster when not nil (**not
defaulted to the caster**, as Curse and SotSB do), the member pick `tpov_00ec:3497` from it, DS:9CE6 := the answer, nil
→ list empty, done 0; 3 the party DS:9CF2 along 0x1E3; others done 0. Confirmed: 378 cases (every id three times).

**The resolution `:0ed6`**(text, element, damage, on removal, strength, spell): Curse's `:0f7f` with: the strength the
casting level with cap 1; the touch branch (fixed range 255 of DS:A7D5): the recalculation `tpov_00ec:0ebf`, class
0x0B, then PoD's touch roll (below); the damage through PoD's `tpov_00e2:1d19`; the effect add `tpov_00e2:2039` is
Curse's (an existing record of the id leaves when its minutes are above 0, then the new one is added).
The text is each routine's own CS string (`mov di,imm / push cs / push di` before the call; read s189 for every caller of
`:0ed6` and `:1ae5`): PoD's words, e.g. Resist Cold's (CS:1EBC), Resist Fire's
(CS:24FD), Hold's (CS:24A4); an empty string (the damage routines 4, 9, 15, 20, 65, 66, 68, 70, 72, 74, 87, 92,
93, 95, 97, 100, 113, …) gives no message. `FightSpells.PodSpellTexts`; seen in DOSBox-X and the Client s189 (camp
Resist Cold: the caster's name, then PoD's own cold-resistance words; before, the Client showed PoR's wording). Read s190: 27, 40, 96, 112 and 116
build theirs in a stack buffer, `tpov_0825:0a6f` (copy) of DS:4025 then `:0afc` (append) of a second piece, plain
concatenation (DS:4025 carries its own space): 1 Bless DS:4087 and 2 Curse DS:40AD (`:1d6c` / `:1d9f`, passed to
`:1cb4`(text, side)), 27 and 96 DS:4203, 40 DS:456D, 112 CS:55B6, 116 DS:4417.
47/64/115 (`:34ad`) copy CS:34AC, an empty string: no message. 96's other branch (the target's race 6 or above
without bit 2 of 0x1A4) shows its own line instead of the resolution: DS:4025 + CS:4CD9 + DS:4203 through
`tpov_00ec:1b08` (row 10, pause).

**The touch roll `tpov_00e2:11c2`**(AC, target, caster): invisibility leaves the caster (`:1568`); DS:A7DE = 1d20; 1 or
less a miss; DS:A7E9 := roll > 16 (kept only on a hit: **a hit on a natural 17 or more**, set the same way by the weapon roll
`:112c`; read by effect 0x73's handler `tpov_007c:2e7e`, which in a fight gives the struck target without bit 0x20 of
0x1A5 its line); 20 → 100; class 10 (caster), 0x10
(target); the modifier: a party-side caster (0x1EF = 0) the global byte DS:87F8 + 0x2E (VM $002F, signed: **the party's
to-hit modifier**, Curse's $7F71 by its use; in PoD only the scripts set it: ECL SAVE to $002F in ECL1
blocks 35, 39, 40, 50, 53, 54 and 75 with 0, −1 (0xFF), −6, −7 and −11 (0xFA, 0xF9, 0xF5), block 53 by SUB; block 83
reads it; s215) adjusted by the difficulty + 0x26 (VM $0027, as LOADMON reads it: 1: +2, 2: +1, 4: −1, 5: −2), a hostile caster
the byte + 0x00 (VM $0001, the monsters' to-hit modifier, Curse's $7F70); a hit when roll ≥ 0
and AC ≤ roll + THAC0 0x1F1 + modifier.

**The saving throw `tpov_00e2:12c9`**: Curse's, but a creature carrying effect 0x76 (Otto's dance) has its roll set to 1
after the die: it always fails. Confirmed: 400 cases (answer, DS:A7D0, class 0x0C calls).

**Non-weapon damage `tpov_00e2:1d19`**: Curse's with **an in-play test**: nothing when the target's 0x1EE is 0; a
failed save runs class 0x14, a save's reduction 1 / 2 cancels / halves (signed).

**Routines ported (46 of 126 ids):** the plain resolution (35 ids: 5, 6, 7, 8, 11, 16–19, 22, 24, 25, 29–31, 33, 38, 44,
45, 50, 52–54, 61, 69, 77, 80, 88, 90, 95, 97, 100, 118, 119, 122); with their own damage or strength (`:1e12` 4 1d8 el 8;
`:3def` 65 2d4 + 2; `:3e29` 66 2d8 + 1; `:40e3` 72 3d8 + 3; `:418b` 74 DS:A7DC = 1, 6d8 el 9; `:4a71` 87 DS:A7DC = 1, 3d10
**el 8** (Curse 10); `:1efc` 9 damage = level, el 9; `:2284` 15 (level + 1) ÷ 2 d4 + the same, el 8; `:2317` 20 level +
1d8, el 0x0C; `:32c8` 42 strength level(cap 1) + 0x80 × the caster's side; `:27d2` 32 strength (1d4 shl 5) OR level(cap
1), Curse shl 4). The dice with a count `:13bf` set DS:A7D6. **DS:A7DC is the multi-target cell** (PoR's DS:6820, Core's
`EffectCells.MultiTarget`): set by the one-side routine `:1cb4`, Sleep, Dispel Magic, the area routines and the cast's
end (:121c clears it); read by the handler `tpov_007c:0903`.
Confirmed: 625 routine cases outside a fight (records, effect lists, RandSeed, DS:A7DC, DS:A7DE, DS:A7E9, DS:A7D6);
the creatures have magic resistance 0 and earlier effects only of ids no class runs; the few cases where a handler
body would run (a target listed twice) are not compared until the PoD handler set is wired. The damage is a word in
`:0ed6`; Core's cell is a byte (it only differs past level 255).

**The other routines (s176 lane E2, `FightSpells.PodRoutines.cs`, `PodSpellRoutineTests`):** every id below is pinned
against the program called alone outside a fight (20 cases per id, the effects the routines look for on the creatures,
the handler bodies of lane F running on both sides; the recalculation `tpov_00e2:186e` and the heal `:212c`, lane R's,
trapped and their calls compared). Run as Curse's port unchanged (`PodAsCurse`, the ledger's pairing): 28, 37,
40, 48, 55, 57, 67, 70, 73, 107; 82 as Curse's inside DS:A7DC = 1 … 0. Own PoD ports (where they differ from Curse / SotSB):
- `:2581` (26): a dead target (status 1) leaves the list; with effect 0x37: hit points 0 → 1, status 0x1ED := 0, in
  play 0x1EE := 1 (Curse calls handler 0x4E instead), the resolution (strength 255, removal on), effect 0x0F for 10
  minutes, param 255, removal on (`tpov_00e2:13e5`) (s186).
- `:2f08` (39, 106): the cure `:2c67` on DS:AD3B (0x22; 0x2B with 0x2C, 0x1F and the recalculation
  `tpov_00e2:186e`(target, 0)), then its own line when anything was cured (s186).
- `:4693` (84): DS:A7DC = 1; the cone `:1736`(6, 3); per target a save (type 4); failed: effect 0x6F (Curse 0x8E) for
  `:0e1d`(0x54), param 0, removal on; only when 0x6F took: combat +0x0F := 1, 0x1F0 := 1, 0x147 at or below 0x7F →
  0xB3, combat +9 nil; saved: its line; DS:A7DC = 0 (s186; no in-fight oracle case yet).
- `:1cb4`(text, side) Bless / Curse: DS:A7DC = 1; a target off the side, or for Bless in a fight one with an enemy
  beside it (`tpov_00ec:2a6f`), leaves the list; the plain resolution. 1 `:1d6c` the caster's side, 2 `:1d9f` the
  other (`tpov_00ec:29f3`).
- Heals: 3 `:1dd6` 1d8, 58 `:3bbc` 2d8 + 1, 71 `:40a2` 3d8 + 3, 98 `:4df8` 1d8 (a count test); 62 `:3ced`, 99 `:4e3d`
  2d4 + 2 (none): `tpov_00e2:212c`(first, amount, 0), the message.
- 10 `:1f4f` / 96 `:4cde`: a first target of race 6 without bit 2 of 0x1A4 or of size above 1 (10) / of race (signed)
  6 or more without that bit (96) is unaffected; else the resolution with strength L1 + side × 0x80, removal on, then
  its 0x0B handler.
- 12 `:203f` Enlarge: Curse's table but **any level outside 1..9 → Strength 22**; not raised when the target carries
  0x39 or 0x3F; the recalculation `:186e`(target, 0). 13 `:219d` Reduce: the removal `:0104` recalculates (0x0C, 0x26
  → `:186e`(c, 0); 0x0E → (c, 5)) and the routine once more. 14 `:223d` Friends: 2d4 strength, removal on,
  `:186e`(caster, 5).
- 21 `:236d` Sleep: PoR's budget 4d4 by the highest level 0x138 (unsigned; 5 → 10 for race 6, else 20).
- 23 / 49 / 94 `:24ac`, 79 `:442a`, 81 `:448f`, 108 `:5272`: the hold loop `:1ae5` (SotSB's `:1cc8`): from the last
  target, race 6 with 0x17 / 0x31 or id 0x6C without bit 0x40 of 0x1A4 counts as saved; **every target gets the effect
  add, saved or not** (Curse's way); id 0x51 strength + side × 0x80 and removal on; 0x4F / 0x51's last target saved
  (Curse's bug, fixed as Curse's). Modifiers: 23 / 49 / 94 by count (1: −2 for 0x17, else −3; 2: −1), 108 (1: −4, 2:
  −2, 3: −1), 79 / 81 0; 81 then runs each target's 0x0B handler.
- 27 `:2625`: the budget is the caster's hit points; the party members with bit 0x10 of 0x1A4, in play, without 0x33,
  whose hit points fit.
- 35 `:2b20` Strength (raw level bytes 0x151..0x157; no class: Curse's fix), 59 `:3c06` (effect **0x71**), recalcs
  `:186e`(target, 0).
- 36 `:2d20` Heal: the disease cure `:2c67` (0x22; 0x2B → 0x2C, 0x1F, `:186e`(t, 0)), 0x21, 0x44 (→ `:186e`(t, 1),
  (t, 2)), then the heal of the maximum − hit points − 1d4. 56 `:3ad0` Harm: effect 0x22, damage hit points − 1d4 (a
  **signed word**: `:1d19` does nothing below 1). 63 `:3d5e`: the caster's age 0xB0 − (1d4 + 1), at least 18.
- 41 / 46 `:3012` Dispel Magic: **each target** (Curse: the first, each time), param AND **0x1F**; in a fight (DS:880C
  = 5) the clouds: the aim + direction 0..8 (DS:3EAC / 3EB5, the aim itself last); a square whose cell is 0x1D (4
  cells) or 0x1C (9 cells) walks the one cloud list DS:AE5D, each cloud's cell i (DS:53E5 + i, used or not) on the
  square rolls `:2f81`(the cloud's +0x1D level): passed → +0x1C (its rounds) = 0xFF; then `tpov_0135:0a4d`(8, 3, aim).
  After the nine squares `tpov_00e2:237b`(1) ends the 0xFF clouds (`EffectHandlers.PodEndClouds`; flag 0, the end
  of round: rounds +0x1C below 2 (signed) end, the others − 1; an ended cloud's used cells get 0x1F under a body of
  DS:A6A0 + 7k with a pointer, else the ground +7 + i; the node freed; any ended → `:22b0` writes every remaining
  cloud's used cells with its type +0x1E, then the line "The air clears a little..." (`tpov_00ec:1aac`); 80 oracle
  cases, kind "clouds", s185). `:2f81`: 50 + 5 ×
  (L − level) when L is higher, 50 when equal; when the cloud is higher the program reads DS:8512 (the last effect
  param of the target walk) for the level, an original bug, fixed (`FightSpells.PodDispelClouds`; confirmed with the
  program's read under `pod_spell_fight_oracle.py`'s "cloud" cases, s185). 43 / 89 `:3336` Remove Curse: 0x2B (its
  line), else the first cursed item (+0x36): unreadied, power +0x3E above 0x7F → the item handler (DS:AE80 = 1, id
  0x7F's slot) and `:186e`(t, 0..5) (ported as read, s215: the walk stops at the first cursed item; `tpov_00e2:00bd`(1,
  item, target, +0x3E) with AE80 set calls [DS:A9E2]; the oracle's cases carry no items, the read settles it).
- 51 `:3a62`, 60 `:3c8b`: DS:A7D2 = 0x0C, the bolt `:3783`(length, damage, bonus) — 51 (level)d6 / 7, 60 20 / 3
  (Curse's 60 first hit the aim with 1d6 + 20); the bolt is in-fight (`FightSpells.PodBolt`, read off `:3783`: Curse's walk without the
  last-slot test in the hit `:3716`; compared with the program by `pod_spell_fight_oracle.py`, spells 51 and 60 and
  handler 0x5B, `PodSpellFightTests`).
- 68 `:3f73` Poison: Curse's (the class 9 on the combat record's creature; outside a fight nil, not compared).
- 75 `:41d1` Raise Dead (race not 0, only 0x37 removed, `:186e`(t, 4)); 105 `:51d1` (status 6 only, hit points =
  maximum, no Constitution loss).
- 76 `:429b` Slay Living, 104 `:5142`, 110 `:5382` Death Spell (4d20 × 2 budget by level 0x138), 111 `:54d9`
  (items lost: after the status, `tpov_00bb:5545` loops `tpov_00ec:18ef` on the head 0x1A7 until the list is empty, no
  recalculation after; s215 read of the bytes Ghidra left undefined), 114 `:57b2` (status 7), 125 `:617e`: class 9 with DS:A7D8 set, bit 8 of 0x1A5, the status through
  `tpov_00e2:0000` (PoD's status routine: its drop list `:15a0` is DS:0C6E, 16 ids).
- 78 `:4365` Entangle: nothing outdoors (global byte 0x21), effect **0x1B** for the duration of 0x4E.
- 85 `:47df` Fire Shield: AI 1d2 − 1, effects 0x32 / 0x36 with **0x70**. 86 `:495e` Fumble. 93 `:4bce` Feeblemind:
  with 0x44 present every memorised slot with bit 0x80 is cleared too.
- 92 `:4b22` Cone of Cold: always draws L d4 (Curse stopped when the cone failed); no map → no targets.
- 103 `:50f8`: the combat record's other := the first target, handler 0x65 (outside a fight nil, not compared).
- 109 `:52b8`, 112 `:55c0` (plain), 113 `:560d` (statue → flesh), 116 `:582b`, 117 `:58e3`, 120 `:5a2d`, 121 `:5bc7`
  (Otto's: the touch, effects 0x1B and 0x76), 123 `:5c8b` (two passes by maximum hit points ≤ 100; a 1d4 drawn unused).

Not compared: ids whose routine reads DS:AD3B without a count test on an empty list (12, 35, 59, 62, 76, 86, 93, 99, 104,
111, 113, 114, 117, 121: a stale pointer, rule (b)); 59 on Strength 21 (an unset code). The aimed routines that wait for a key outside a fight (34 / 91 / 101 `:2860`, 47 / 64 / 115 `:34ad`, 83 `:45ec`,
124 `:5eb8`) are compared in a fight only.

**In a fight (s185, `tools/scripts/pod_spell_fight_c_oracle.py`, `PodSpellFightCTests`: 319 cases equal, 40 an id;
compared besides records, effects, arena and RandSeed: the cloud list, the terrain checks, every slot's square and
size, the aim after, DS:A7D2 / A7DC):**
- 34, 91, 101 `:2860` (`FightSpells.Pod2860.cs`): one routine for the three clouds, no effect on the caster. A zeroed
  0x1F-byte node: caster, aim (+0x1A / +0x1B), level `:2d90`(spell, cap 1) at +0x1D and as the rounds +0x1C (101: × 3),
  the type +0x1E (34: 4 cells, 0x1D; 91: 9 cells, 0x1C; 101: 4 cells, 0x1B). Cells DS:53E5 + i from the aim; off the
  map unused; else the slot (unique), the ground `tpov_0135:14a9` kept at +7 + i, used when not 0 and its cost below
  0xFF (then the cell gets the type). Linked at the head of DS:AE5D. Each slot found: `tpov_00e2:0caf`(c, save 1, end
  of round 0). No message.
- 48 / 55 `:36ec` / `:3aa1` → `:35bd`(cancels, side, text) (`FightSpells.Pod35bd.cs`): Curse's `:387b` with DS:A7DC = 1,
  the budget `:2d90`(spell, cap 0), the removal with its line `tpov_00e2:160b`, and after the resolution the class
  dispatch 0x12 on each target left (as PoR, not Curse).
- 83 `:45ec` (`FightSpells.Pod45ec.cs`): the caster put on the aim `tpov_0135:122b`(lay 0), the line "teleports". No
  0x3A test (Curse had one). A taken square leaves it off the map: an original bug, fixed.
- 124 `:5eb8` / nested `:5dbd` (`FightSpells.Pod5eb8.cs`): DS:A7DC = 1, DS:A7D2 = 9; four bursts at the aim's diagonal
  neighbours (DS:0C65 / 0C69 + n), each square cut by the sight walk (modes 1..4, modes 2 / 4 keep the last walk's y);
  the aim := that square; a cone of width 1 and length (walk range shr 1); then the area search radius 1 appends its
  creatures; 10d4 each: line targets no save, area targets a type 4 save for half. The facing it draws starts from a
  byte it never sets (display only: presentation, s193).
- 126 `:62b4` with `tpov_00e2:21fc` (`FightSpells.Pod62b4.cs`): up to two creatures of status 9 from the creature list
  enter beside a creature on the map, on a square of type 0x17 (outdoors) or 0x45; the one entering takes the caster's
  side, size +0x131 AND 7, then `:21fc` places it (lay 1), status 0, in play, hit points := +0xB2, "gates in", the
  sides counted. None: "summons is not answered". A creature at the map's edge hangs the program (a square off the
  map does not step the direction): an original bug, fixed.
- The announce `:6cf9` (display): Curse's `:648d` with its own constants; the Client's `SayCast` (in a fight) and
  `CampScreens.SpellMessage` (outside) cite it.

**The cast `:121c`(spell, ai, announce, var done)** (outside a fight, `CampCast.RunFor`): a spell whose target mode
(+7) is 0: the two lines and the yes / no (`tpov_0108:2254`): a spell's yes forgets it, an item's sets done; no cast.
Else the announce `:6cf9` (not for an item), the pick (DS:AB3E entry 0); done → the caster's invisibility goes
(`tpov_00e2:1568`), the spell is forgotten unless an item casts (**`tpov_00ec:186d` keeps the slot with bit 7: pending
until the next rest**), DS:A7D5 = spell, the routine, DS:A7D5 = DS:A7DC = 0. No effect test (no Curse 0x4A, SotSB 0x44).
In a fight (DS:880C = 5; read and compared s187): no combat-only question (any target mode goes to the pick). Picked,
unless the spell is 0x7C (`:135a`: its routine `:5eb8` draws its own bursts): the icon cell 0x1E for the spells of the
set CS:11FC (0x2F, 0x40, 0x4A, 0x73) else 0x11 (root `3d50`), the facing d = the first direction 0..8 whose cone
`tpov_0130:0549`(d, aim DS:AE5B / AE5C, the caster's square) holds the aim (its own square gives 0), written to combat
+8 by `tpov_0135:0baf`(0, 1, d) (DS:AEF0 = 1), the sound root `5a00` (DS:3E00 for 0x2F, DS:3DFA for 0x33, else
DS:3DEE), the flight `tpov_00ec:1f07` (kind 1 with the icon's facing `:3e76` for the set, else 4), the special
pictures of 0x22, 0x5B, 0x40 / 0x2F / 0x73 (outdoors: area +0x21), 0x57 (`tpov_00ec:3b46`), the icon redrawn when
`tpov_0135:0805` says so; then as outside. Not picked: an AI caster (ai ≠ 0) gives up at once; a player is asked
DS:14D1 (no: picked again, no second announce), yes: the line DS:14FA and, with DS:AE61 clear, the copy marked spent.
At the end the window clear `tpov_00ec:1bef` and root `1637`(0x17, 0x27, 0x17, 0). Oracle
`pod_cast_fight_oracle.py` (fixture `cast_fight.json`, 504 cases, every id four times; the pick, yes / no, square and
redraw test answered, the display logged): `PodCastFightTests` against `FightSpells.CastNow` (done, facing, record,
effects, the announce / pick / line / routine order, the sound's effect word against Core's cue, DS:A7D5 / A7DC; the
give-up question answered by the test's own pick loop, the shape of `FightMenu.CastNowAimed` / `PickForItem`, not those
routines themselves). It found 0x7C turned toward the aim (fixed). Confirmed outside a fight: every id four times (about 450
compared; the ids not modelled or reaching a lane-R call listed).

## 6. The class dispatch `tpov_00e2:04dd`(class, var creature)

The ids each class runs in order, each through `:026d` (the effect on the creature, else, for the aura ids 0x15, 0x2D,
0x2E, 0x31, the first party member that carries it: outside a fight found, in a fight within 6 squares for 0x31, else
1; then the handler call `:00bd`(id, creature, node, 0): the handler table DS:A7E6 + 4·id for ids below 0x7F, or [DS:A9E2]
when DS:AE80 is set (DS:A9E2 := far 007C:0241 by `tpov_007c:32f6`, with DS:A9D2..A9E0 := 007C:022D, :0232, :0237: 5-byte steps, so overlay
stub entries: the export's stub table maps 0241 to `tpov_007c:3294` (and 022D, 0232, 0237, 023C to `:3240`, `:326a`,
`:3278`, `:328d`); `:3294` is the item-effect handler, id 0x7F, `PodEffects` "3294": DS:AE80 := 0, then the effect
added (`tpov_00e2:13e5`) or removed (`:0104`) on the item's +0x3D. AE80 := 1 by the item ready / unready handler
`tpov_00aa:169b` and Remove Curse `tpov_00bb:33b8`; := 0 by the game's state reset `tpov_0079:01d1` (`:072c`) and
`tpov_0079:08a7` (`:0a1f`) and by `:3294` itself (`:329a`); read only at `tpov_00e2:00c0`. s215). `EffectHandlers.PodClasses`: 1 19 45 25; 2 56 65 66 79 41 73 20 58; 3 40 65 66 79 41 20 68
6C; 4 1D 69 78 4B 74; 5 1C 29 3C 42 43 50 51 70 52 67 7D; 6 (MR first) 0A 11 14 1C 3F 39 06 28 32 36 3D 49 4F 5D 62 77
(then :0487); 7 03 1B 1F 34 35 6A 33; 8 38 59 64; 9 (MR first) 12 1C 28 39 3F 4C 4F 5C 5F 7B; 0x0A 01 02 1A 21 24 31 78;
0x0B 04 08 09 0D 11 1E 21 2D 2E 76 47 7A; 0x0C 08 09 0A 0D 11 14 21 24 2D 2E 31 32 36 3D 5E 61 7E; 0x0E 46 53 54 55 5A
5B 60 3A 75; 0x0F 0B 15 1E 44 52; 0x10 19 45 25 2F 30 59; 0x11 01 0B; 0x12 4A 27 2A 63; 0x13 0B 17; 0x14 32 36; 0x15
23; 0x18 64 (all hex); 0, 0x0D, 0x16, 0x17 and above 0x18 nothing.

Magic resistance `:0406`(creature): record 0x1EB (unsigned) not 0 and an effect pending (DS:A7D1) or element bit 3
(DS:A7D2): 1d100 ≤ (11 − level(DS:A7D5, cap 0)) × 5 + 0x1EB (signed word) → the damage DS:A7D8 = 0 and, unless the
effect is 0x5B or 0x52, DS:A7D1 = 0. Immunity `:0487`(creature), class 6's last step: element bit 0x80 with record
0x1A5 bit 0x10, or bit 0x40 with bit 8 → DS:A7D8 = 0 and DS:A7D1 = 0. **Bit 8 is immunity to death magic**: element 0x40 is the death
spells' (Slay Living, Death Spell 110, 104, 111, 114), and those routines test bit 8 themselves too; bit 0x10 with
element 0x80: no routine of tpov_00bb sets element 0x80; the terrain check's Cloudkill does (DS:A7D2 = 0x88, `tpov_00e2:0caf`, `EffectHandlers.TerrainPod`). Other bits read: 2 (id 120's "affected"), 0x20 (handler
0x73). Confirmed: 600 cases
outside a fight (the handler calls trapped: id, creature, node, removed; DS:A7D1, DS:A7D8, RandSeed).

## 7. Open

- In-fight paths (not compared under the oracle): Bless / 116's enemy-beside test, the aura range
  `:026d` with the combat map's list DS:A6E2 (Core's `AuraRange`).
- The breaths `:652d`, `:6728` and `:6874` turn the breather to its first target after their line: `tpov_0135:17f9`, then `:0baf`(0, 1,
  direction, creature), which stores the direction (+8). Read s232 from the bytes: the decompiled text stops at the line, so the
  port left it out until then (`PodFaceTarget`). An item used by a creature the computer runs takes the pick `tpov_00a1:1f46`.
- The handler bodies in this unit (the builder `:6dfb` puts `:6874` at ids 0x53–0x55 / 0x60, `:652d` at 0x5A, `:6728`
  at 0x5B, `:6b64` at 0x7C into DS:A7E6; pinned by the oracle's table): ported (`EffectHandlers.PodSpellUnit.cs`,
  reached through `PodEffects.SpellUnit`) on Curse's pick, cone and bolt; compared in a fight (s185 lane G: the
  oracle kind "handler", 140 cases, all equal; 0x5B aimed at the thrower's own square left out, the bolt's unset stack
  byte). The count (node +3) := 3 in the first round (DS:AE8D = 0) or when above 3 (`:6874`, `:6728`; `:652d` only in
  the first round). The carrier comes by reference: `tpov_00e2:00bd` passes on the address of a record pointer (its
  callers `:017f`, `:03fd`, `tpov_00bb:33d3` pass `&c` / `&DS:AD3B`), and the handlers read through it. `:652d`'s cone
  is length 3, width 0xFF as read. `:652d` (0x5A) is the poison breath: its line CS:651D reads "breathes poison" (GAME.OVR
  0x30251), its damage flags DS:A7D2 = 0x20 as the acid cone 0x60's (s189; it was called the fire breath before).
- 0x1A5 bit 0x10 (element 0x80); what sets the global $002F.
- `tpov_00e2:186e` (recalculation) and `:212c` (heal) are lane R's; `tpov_00ec:18ef` (an item leaves) is a plain
  list removal: the item unlinked (head 0x1A7 or the previous item's +0x2A), its link cleared, its 0x3F bytes freed;
  no count or weight change (the callers' `tpov_00ec:0ebf` recounts 0x1A6 and 0x1E1; s215).
