# Curse of the Azure Bonds v1.3: spells

The spell unit `tpov_00c2` of Curse's GAME.OVR (v1.3, WizardWorks), its casting level `tpov_00ed:286f`, the
memorised-spell removal `tpov_00ed:1520`, the ability recalculation `tpov_00e3:18d9` and the fight's Cast
`tpov_008d:276d`, read in the cotab13 Ghidra project and confirmed under emulation (unicorn) by
`tools/scripts/cotab_spell_oracle.py`, whose cases the private fixture `tests/fixtures-private/cotab/spells-oracle.json`
holds and `CotabSpellProgramTests` replays. Pool of Radiance's spells are in `spells-effects.md`; this file says where
Curse differs. Undecoded parts are marked `[?]`.

Core: `FightSpells.Cotab.cs` (the casting level, castable test, Cast list, miscast, routine table, Curse's own
routines), `FightSpells.cs` (range, duration, resolution, the cast `CastNow`, the fight's Cast step), `CampCast.cs`
(the cast outside a fight), `EffectHandlers.Cotab.cs` (Curse's handlers), `CotabAbilities.cs` (the ability
recalculation, shared by the spells, the effect removal, the item handler and, next, the shop and temple).

## 1. The spell table

DS:37DC + 16·id, ids 1..100 (PoR: DS:31FA, 67 ids). The 16 bytes are PoR's fields (`SpellInfo`): casting class +0,
spell level +1, range fixed / per level +2 / +3 (+2 = 0xFF: a touch spell, attack roll), duration fixed / per level
+4 / +5, area +6, target mode +7, save +8, save type +9, effect id +10, "when" +11 (0 = camp only), casting time +12,
AI bytes +13..+15. The casting class is Curse's own: **0 cleric, 1 druid, 2 magic-user, 3 item power** (ids 57, 59–65,
95–99 are item powers and have no name). Several spells appear twice (Detect Magic 5 / 11 / 77, the protections, Hold
Person 23 / 49, Dispel Magic 41 / 46, Remove Curse 43 / 89, Animate Dead 36 / 90, Bestow Curse 44 / 100).

## 2. Casting level `tpov_00ed:286f`(spell)

On the current character (DS:6520), all level bytes signed; a = `tpov_00fe:13d1` (1 when a human dual-class's old
class counts, else 0).
- Cleric (+0x109) and magic-user (+0x10E) 0, paladin (+0x10C) under 9 and ranger (+0x10D) under 8: **6**.
- Else by casting class: 0 → the larger of cleric + old cleric × a and paladin + old paladin × a − 8; 1 → ranger + old
  ranger × a − 7, below 1 → 0; 2 → the larger of magic-user + old magic-user × a and ranger + old ranger × a − 8; 3 →
  12; another class: the program leaves its local unset `[?]` (no table entry has one; Core gives 0).
- With an item in use (DS:757D) any class but 3 gives 6.

Range `:0de5` and duration `:0e92` are PoR's 0x27741 / 0x277EE (the same special ids 40, 57, 59, 61, 63, 67) on Curse's
table and casting level. Confirmed: 300 cases (level, range, duration, RandSeed; `Casting_level_range_and_duration…`).

## 3. Castable test `tpov_00c2:001e`(creature, spell)

The spell AND 0x7F; abilities unsigned (Curse's current bytes: Intelligence +0x13, Wisdom +0x15), levels signed.
- Class 0: Wisdom above 8 and a cleric level, an old cleric level with a, a paladin level above 8, or an old paladin
  level above 8 with a.
- Class 1: Wisdom above 8 and a ranger level above 6, or an old one with a.
- Class 2: Intelligence above 8; then yes, except for a human (race +0x74 = 7) wearing body armour (readied slot 2,
  +0x159) in a fight (DS:4FD3 = 5) with a ranger level under 9: then only with a, an old ranger level above 8, and a
  magic-user level or an old one.
- Class 3 and others: no.

Confirmed: 300 cases.

## 4. The Cast list `tpov_00c2:0a74`(0) with the row builder `:05b9`

Over the 84 memorised slots (+0x1E..+0x71) of the current character: a slot whose byte is 1..0x7F and whose spell
passes §3 is listed. A spell already listed counts once more (DS:4B60, shown as a count); a new one goes before the
first listed spell of a higher spell level, so the list runs by level, each level in slot order (ids at DS:4BB4). The
level headings are display. The routine returns 0 for an empty list. PoR's list (0x275B4) has no castable test and
keeps duplicates. Core: `FightSpells.CotabCastList`, used by `Castable` on Curse. Confirmed: 150 cases.

## 5. Removal `tpov_00ed:1520`(creature, spell)

The first of the 84 slots from +0x1E holding the exact byte is cleared (PoR's START 0x202B over 21 slots). Core:
`FightSpells.RemoveSpell`, whose slot count comes from the record layout (`SlotCount`); Curse's hit (`Fight.Cotab`)
uses it too. With the re-memorising option (`KeepCastSpells`) the slot keeps the spell pending. Confirmed: 100 cases.

## 6. The cast `tpov_00c2:12e1`(spell, ai, announce, var done)

The caster is the current character. In this order:
1. Outside a fight (DS:4FD3 ≠ 5) a spell with target mode 0 (+7, combat only): two lines and the yes/no; for a spell
   Y removes the memorised copy (§5), for an item Y sets done := 1. No cast follows, but the miscast test below still
   runs.
2. **Miscast**: the caster carries effect 0x4A (`tpov_00ed:2345`) → 1d2 (`tpov_00e3:1381(2, 1)`, one draw); 1 → the
   miscast message (`:648d`) and no cast: nothing picked, no routine, the memorised copy kept. New in Curse.
3. With announce and no item: the cast message.
4. The target pick (DS:72BA entry 0, it sets done). Not picked: outside a fight nothing more (nothing lost). In a fight
   with ai = 0 the question whether to lose the spell: N picks again, Y loses it; with ai ≠ 0 it is lost without
   asking (the message `tpov_00ed:172c`, the memorised copy removed unless an item casts). As PoR's 0x27C38 (0x27EF2).
5. Picked: in a fight the caster turns toward the aim and the cast's flight runs; then **every Invisibility record
   (0x19) leaves the caster** (`tpov_00e3:1573`: the effect search and the removal `tpov_00e3:010a` until none is
   left; PoR 0x2BEBC does the same), the memorised copy is removed unless an item casts, DS:6FB1 = spell, the routine
   (DS:72BA + 4·spell), DS:6FB1 = DS:6FB7 = 0.

Core: outside a fight `CampCast.Run`, in a fight `FightSpells.CastNow` with the pick loop in the menu
(`FightMenu.CastNow`, `ConfirmAbortSpell`). Both remove Invisibility after the pick and before the slot, for PoR and
Curse alike (`EffectHandlers.RemoveInvisibility`), so nothing changed there for PoR. As in PoR's port, the menu aims
before the cast's own steps run (the program's order is miscast, message, then the aim); the state after is the same.
Confirmed: 200 cases (outside and in a fight, items, picks given up and re-picked, the miscast, Invisibility on the
caster; the routine replaced by a logged stub).

## 7. The fight's Cast `tpov_008d:276d`(spell, ai, var done)

PoR's 0x14C0F on Curse's table: done := 0; spell 0 → the list pick (`tpov_00af:347c`); a camp-only spell (+11 = 0) →
its message and no spell; with ai = 0 the redraw; then delay = +12 div 3: 0 → the cast (§6, announce 1) and done :=
the actions end (`tpov_00ed:27e4`); else done := 1, the begins-casting message, combat record +0 := spell, +3 := +3 −
delay when +3 (signed) is above the delay, else 1. Core: `FightSpells.CombatCastStep`. Confirmed: 200 cases.

## 8. The routine table DS:72BA

`tpov_00c2:658f` (run once at start-up) fills DS:72BA + 4·id with far pointers into `tpov_00c2`; entry 0 is the
target pick (`:114d`). It also sets the procedure variables DS:710C `:585e`, DS:7118 `:5bee`, DS:7120 `:5a5d`,
DS:7128 `:5d24`, DS:71B8 `:62a4`, DS:71C0 `:5f04`, DS:71CC `:6091`, DS:71D0 `:61b1` (not read further). The routines
by id (`FightSpells.CotabRoutines`; ids that share an offset share the routine, which reads the spell from DS:6FB1):

| Routine | Ids | Core |
|---|---|---|
| `:1d60` | 1 Bless | PoR's 1 |
| `:1d91` | 2 Curse | PoR's 2 |
| `:1dbc` | 3 Cure Light Wounds | PoR's 3 |
| `:1df8` | 4 Cause Light Wounds | PoR's 4 |
| `:1e3a` | 5, 11, 18, 22, 29, 77 | the plain resolution |
| `:1e74` | 6, 7, 16, 17, 52, 53, 54, 69 | the plain resolution |
| `:1eb3` | 8 | the plain resolution |
| `:1ee1` | 9 Burning Hands | PoR's 9 |
| `:1f2e` | 10 Charm Person | PoR's 10 |
| `:2005` | 12 Enlarge | Curse's own (§9) |
| `:213a` | 13 Reduce | Curse's own (§9) |
| `:21da` | 14 Friends | Curse's own (§9) |
| `:2221` | 15 Magic Missile | Curse's own (§9) |
| `:2284` | 19 | the plain resolution |
| `:22b2` | 20 Shocking Grasp | PoR's 20 |
| `:24a7`, `:24e0` | 24, 25 | the plain resolution |
| `:2519` | 26 Slow Poison | PoR's 26 |
| `:25cd` | 27 Snake Charm | PoR's 27 |
| `:2681` | 28 Spiritual Hammer | PoR's 28 with Curse's handler 0x17 (§10) |
| `:26d4` | 30, 50 | the plain resolution |
| `:270d` | 31 | the plain resolution |
| `:27a6` | 33 | the plain resolution |
| `:2fc4` | 37 | PoR's 37 |
| `:300a` | 38 | the plain resolution |
| `:30f9` | 40 | PoR's 40 |
| `:359a` | 42 | PoR's 42 |
| `:371b` | 44, 100 | the plain resolution |
| `:3754` | 45 | the plain resolution |
| `:395c` | 48 | PoR's 48 |
| `:3d2e` | 55 | PoR's 55 |
| `:3f2c` | 57 | PoR's 57 |
| `:408b`, `:411c` | 61, 63 | the plain resolution |
| `:2306` | 21 | `[?]` |
| `:2444` | 23, 49, 94 | `[?]` |
| `:2748`, `:27eb`, `:2c5b`, `:2e19` | 32, 34, 35, 36 and 90 | `[?]` |
| `:30dc`, `:31e4` | 39, 41 and 46 | `[?]` |
| `:3605` | 43 and 89 | read and ported for the temple (`CotabVenues.RemoveCurse`, `cotab-shops.md` §4); not yet wired to the spells `[?]` |
| `:3782` | 47, 64 (Fireball) | `[?]`: it rebuilds the target list on the combat map (`tpov_011c:08d8`, outdoors by the area's +0x1CC) and draws on the map (`tpov_0121:09dd`), which the oracle does not run |
| `:3cd9`, `:3d68`, `:3f6d`, `:3fb7`, `:403c`, `:40c2` | 51, 56, 58, 59, 60, 62 | `[?]` |
| `:414a` … `:57f1` | the other ids from 65 up | `[?]` |

"PoR's n" is Core's port of PoR's routine for the same id on the Curse record layout, "the plain resolution" the
resolution with nothing extra (§11). Every routine in the table not marked `[?]` matched the program on 8 cases or more
(48–49 for the four spells of §9, 24 for Spiritual Hammer; 563 routine cases in all, `Modelled_routines_match_DS_72BA`).
A `[?]` routine is not run: the cast reports it (`CampCast.Outcome.NotModelled`, a diagnostic in a fight).

## 9. Enlarge, Reduce, Friends, Magic Missile

- **Enlarge** `:2005`: DS:4CCD = 18, DS:4CCE = 0 (Curse's cells of PoR's DS:4844 / 4845), then by casting level 1 → 0,
  2 → 1, 3 → 51, 4 → 76, 5 → 91, 6 → 100 (the exceptional percentage), 7 → 19, 8 → 20, 9 → 21, 10 and 11 → 22 (the
  Strength; other levels keep 18 / 0). The first target is raised when its permanent Strength (+0x10) is below the
  new one, or for 18 when its permanent exceptional (+0x1D) is below the new one: its message, effect 0x0C for the
  duration with the Strength code (`:16b0`, PoR's 0x2BFCE) and removal on (`tpov_00e3:13f0`), then Strength is
  recalculated (§12, `18d9(0)`). Else the "unaffected" message. PoR raised Strength itself.
- **Reduce** `:213a`: the first target (the count above 0) that fails a saving throw of type 4 and carries Enlarge
  (0x0C) loses it (`tpov_00e3:010a`, which recalculates Strength, §12) and the message shows.
- **Friends** `:21da`: 2d4 first, then the plain resolution with that strength and removal on (effect 0x0E), then the
  caster's Charisma is recalculated (`18d9(5)`: effect 0x0E's strength is added). PoR raised the target's Charisma
  itself.
- **Magic Missile** `:2221`: n = (casting level + 1) div 2 (PoR: level div 2); n d4 (the count to DS:6FB2) + n,
  element 8, the plain resolution.

## 10. Effect handlers

Curse's handler table (DS:6FC4 + 4·(id − 1), built by `tpov_0064:2ad8`) points the effects Enlarge 0x0C, Friends
0x0E, Strength 0x26 and 0x92, and 0x05, 0x10, 0x13, 0x18, 0x37, 0x5C, 0x7F, 0x8C at **empty routines** (enter and
return): the ability those effects raise is set by the recalculation (§12), which the spell routines and the effect
removal run. PoR's handlers 0xF115 / 0xF231 rewrote Strength and Charisma there. Core: `EffectHandlers.CotabHandler`.

**Spiritual Hammer** (handler 0x17, `tpov_0064:0583`, PoR 0xF43B): the first item of type 0x14 with 0x31 = 0xF3 is
looked for; on removal it leaves the list (`tpov_00ed:159c`). Not removed, none there and fewer than 16 items
(+0x14C): a new item (type 0x14, 0x30 = 0x14, 0x31 = 0xF3, 0x32 = 1, power 0x17, **kind 0xA0**; PoR 0x89) is appended
(`:1690`, a copy) and Ready (`tpov_00af:1ed6`) runs on the new item with the current character's hands, slot and
class (the caster), then the message; last the holder's stats are recalculated (`tpov_00ed:0c20`). The program
readies the original it then frees, so the hammer in the list is never readied: an original bug, fixed (the hammer
in the list is readied when Ready allows it; `original-bugs.md`). `EffectHandlers.CotabHammerAsProgram` keeps the
program's way for the oracle; `Spiritual_hammer_is_readied_with_the_fix` checks both.

## 11. The resolution `:0f7f` and the effect add `tpov_00e3:22e1`

The resolution is PoR's 0x278DB (`FightSpells.Resolve`): per target the save, for a touch spell (+2 = 0xFF) the
target's stats recalculated (`tpov_00ed:0c20`, inside the class 0x0B trigger in Core), the class 0x0B effects and
Curse's attack roll `tpov_00e3:1245` (Invisibility off the caster, 1d20, 20 → 100, triggers 10 and 0x10, the
modifier from the VM memory (DS:4FB6) +0x6E2 for the party / +0x6E0 for monsters, i.e. $7F71 / $7F70, and the
attacker's THAC0 +0x199 against the target's AC +0x19A; `Fight.AttackRollCotab`), the damage, the effect.

The effect add differs from PoR's 0x2C540 in one rule: an existing record of the same id **leaves whenever it has
minutes left**, whatever the new duration (PoR: only when the new duration is longer, or the new one is permanent).
Core: `EffectHandlers.AddEffectWithMessage` on Curse.

## 12. The ability recalculation `tpov_00e3:18d9`(creature, ability)

Core: `CotabAbilities.Recalculate` (in GoldBox.Core, for any caller), `EffectHandlers.CotabRecalculate` with the
engine's class table and effect removal. Ability 0..5 = Strength, Intelligence, Wisdom, Dexterity, Constitution,
Charisma; the current byte (0x11 + 2·i) is rebuilt from the permanent one (0x10 + 2·i):
- Readied items (+0x34 ≠ 0) with kind +0x3E above 0x80, by kind AND 0x7F and power +0x3D: Strength: kind 5 → power 0
  18/100, 1..6 → 19..24; kind 8 power 0 with permanent Strength under 18 → permanent + 1; kind 13 → fixed 3.
  Constitution: kind 6 → +1; kind 8 power 4 (permanent under 18) → +1. Intelligence: kind 8 power 1 (under 18) → +1;
  kind 12 → fixed 7; kind 13 → fixed 3. Wisdom: kind 8 power 2 (under 18) → +1. Dexterity: kind 2 → +4 / +2 / +1 for
  a permanent Dexterity under 7 / 7..13 / above; kind 8 power 3 (under 18) → +1; kind 10 → −2. Charisma: kind 6 → −1;
  kind 8 power 5 (under 18) → +1. Strength keeps the better of each candidate (`:1771`: a higher value, or 18 with a
  higher percentage).
- Strength then: effect 0x26 (Strength spell): its code decoded; below 19 and a percentage under 100 the decoded
  value is added; past 18 a fighter, paladin or ranger (current or old level) gets 18 and the current percentage +
  10 per point above 18 (at most 100), others 18; the better kept. Effects 0x92 and 0x0C: their codes, the better
  kept. A fixed value (kind 13) wins with percentage 0.
- Intelligence and Wisdom: effect 0x44 turns a fixed value above 7 (or none) into 3.
- Charisma: effect 0x0E adds its strength.
- **Constitution** rebuilds the hit points: maximum HP (+0x78) = rolled HP (+0x12C) + the Constitution bonus `:17be`
  summed over the classes (old levels +0x111 whole; current levels +0x109 capped at the class table **DS:3EBB**, above
  the level at the class change +0xE6) and divided by the number of classes with a level; the current HP (+0x1A4)
  follow the change (not below 0). The bonus per level: fighter, paladin, ranger (classes 2–4) Constitution 15–19 →
  Con − 14, 20 → 5, 21–23 → 6, 24–25 → 7; other classes above 15 → 2, 15 → 1; the levels counted stop one below the
  table's value, and a ranger without a class change (or whose old ranger level is the level at the change) counts
  one level more. Then the Constitution byte, and effect 0x3E is removed below 20 or added (60 minutes, 255, removal
  on) at 20 and above when missing. With no class level the program divides by zero `[?]` (Core changes nothing).

DS:3EBB (8 bytes by class: cleric, druid, fighter, paladin, ranger, magic-user, thief, monk) holds 10 15 10 10 11 12
11 19 in v1.3: the level from which the class gains no more Constitution hit points. `CotabAbilities.ClassLevels(ds)`
reads it from the data segment; `PorFight.Kit` carries it in the fight kit (`FightKit.CotabClassLevels`); a module
carries none `[?]` and the Constitution branch then does nothing.

Callers: Enlarge, Reduce, Friends (§9), the effect removal `tpov_00e3:010a` (0x0E → Charisma; 0x0C, 0x26, 0x92 →
Strength), the item handler `tpov_00af:1b04` (`CotabItemCalls.Recalc18d9`, `cotab-items.md`), the temple and shop
(next). Confirmed: 600 cases, 100 per ability (`Ability_recalculation_matches_tpov_00e3_18d9`).

## 13. The oracle

`cotab_spell_oracle.py GAMEDIR OUT.json` runs the routines on made-up creature lists (records, effects, items) with
ITEMS loaded at DS:5D10, the VM memory at DS:4FB6 for the attack roll's modifier cells, text, sound and drawing
trapped, the stat recalculation `tpov_00ed:0c20` trapped and logged. Kinds: level 300, cancast 300, list 150, remove
100, abil 600, routine 563, cast 200, fight 200 (2,413 cases). Pascal pushes the first parameter first: a routine
declared (creature, spell) gets the pointer first, so the byte lies lowest (Ghidra's param_1).

## Open

- The routines marked `[?]` in §8, among them Fireball (needs the combat map), Sleep, Hold Person, Stinking Cloud,
  Lightning Bolt, Dispel Magic and the higher levels.
- Casting class other than 0..3 in §2.
- The cast's display order in the menu (§6) follows PoR's port, not the program.
