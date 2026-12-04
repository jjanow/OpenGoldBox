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
| `:2306` | 21 Sleep | PoR's 21 |
| `:2444` | 23, 49, 94 Hold Person | Curse's own (§14) |
| `:2748` | 32 Mirror Image | Curse's own (§14) |
| `:27eb` | 34 Stinking Cloud | Curse's own (§14) |
| `:2c5b` | 35 Strength | Curse's own (§14) |
| `:2e19` | 36, 90 Animate Dead | PoR's 36 (84 slots cleared; handler 0x20 §10) |
| `:30dc` | 39 Cure Disease | PoR's 39 |
| `:31e4` | 41, 46 Dispel Magic | Curse's own (§14) |
| `:3605` | 43, 89 Remove Curse | the temple's port (`CotabVenues.RemoveCurse`, `cotab-shops.md` §4) on the first target |
| `:3782` | 47, 64 Fireball | PoR's 47 on VM $4BE6 (§14) |
| `:3cd9` | 51 Lightning Bolt | Curse's own (§14) |
| `:3d68` | 56 Restoration | PoR's 56 on Curse's experience table (§14) |
| `:3f6d` | 58 | Curse's own (§14) |
| `:3fb7` | 59 | Curse's own (§14) |
| `:403c` | 60 | Curse's own (§14) |
| `:40c2` | 62 | Curse's own (§14) |
| `:414a` | 65 (item power) | Curse's own (§15), 10 cases |
| `:4185` | 66 Cause Serious Wounds | Curse's own (§15), 10 |
| `:41da` | 67 Neutralize Poison | Curse's own (§15), 20; an original bug fixed |
| `:42d0` | 68 Poison | Curse's own (§15), 20 |
| `:435a` | 70 Sticks to Snakes | Curse's own (§15), 14; handler 3 (§10) |
| `:43f0` | 71 Cure Critical Wounds | Curse's own (§15), 14 |
| `:4431` | 72 Cause Critical Wounds | Curse's own (§15), 10 |
| `:4479` | 73 Dispel Evil | Curse's own (§15), 12 |
| `:44da` | 74 Flame Strike | Curse's own (§15), 10 |
| `:451a` | 75 Raise Dead | Curse's own (§15), 20 |
| `:45fd` | 76 Slay Living | Curse's own (§15), 16 |
| `:46bb` | 78 Entangle | Curse's own (§15), 14; an original bug fixed |
| `:4777` | 79 Faerie Fire | Curse's own (§15, `:1b24`), 16 |
| `:47a4` | 80 Invisibility to Animals | the plain resolution, 10 |
| `:47dc` | 81 Charm Monsters | Curse's own (§15, `:1b24`), 16 |
| `:486d` | 82 Confusion | Curse's own (§15), 14 |
| `:4931` | 83 Dimension Door | `[?]`: moves the caster on the combat map (`tpov_0121`) and ends the 0x8B / 0x90 pairs found on the map's creatures |
| `:4ae2` | 84 Fear | Curse's own (§15, the cone `:17cf`), 30 on combat maps |
| `:4c42` | 85 Fire Shield | Curse's own (§15), 14 |
| `:4df6` | 86 Fumble | Curse's own (§15), 14; handler 0x1B (§10) |
| `:4f0b` | 87 Ice Storm | Curse's own (§15), 10 |
| `:4f4e` | 88 Minor Globe of Invulnerability | the plain resolution, 10 |
| `:4f95` | 91 Cloud Kill | `[?]`: builds a cloud of the second list DS:7579 on the combat map (not read) |
| `:5550` | 92 Cone of Cold | Curse's own (§15, the cone `:17cf`), 30 on combat maps |
| `:55f2` | 93 Feeblemind | Curse's own (§15), 14; handler 0x44 (§10) |
| `:569e`, `:56cc`, `:56fa` | 95, 96, 97 (item powers) | the plain resolution, 10 each |
| `:5727` | 98 (item power) | Curse's own (§15, the cone `:17cf`), 30 on combat maps |
| `:57f1` | 99 (item power) | Curse's own (§15), 14 |

"PoR's n" is Core's port of PoR's routine for the same id on the Curse record layout, "the plain resolution" the
resolution with nothing extra (§11). Every routine in the table not marked `[?]` matched the program on 8 cases or more
(48–49 for the four spells of §9, 24 for Spiritual Hammer; 563 routine cases in all, `Modelled_routines_match_DS_72BA`;
the ids ported in s106: below 65, 396 cases of the kind lowroutine, 10–40 per id, `Low_routines_match_DS_72BA`; 65
and up, 422 cases of the kind highroutine, 10–30 per id, `CotabHighSpellTests`).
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

Curse's handlers of the effects the spells of §14 add, where they differ from PoR's (read off DS:6FC4 after
`tpov_0064:2ad8`; confirmed on 50 cases called directly, `Low_handlers_match_DS_6FC4`):
- **Mirror Image 0x1C** (`tpov_0064:073f`, PoR 0xF61B): 1d(param ÷ 16 + 1) above 1 during a single-target spell
  (DS:6FB1 ≠ 0, DS:6FB7 = 0): the attack is nullified, the image-lost message, param − 1, at 0 the effect goes. The
  param holds the images in its high nibble (§14), so the − 1 eats the level nibble first: an original bug, fixed (an
  image is − 0x10; the effect goes with the last image; `EffectHandlers.CotabMirrorAsProgram` keeps the program's way).
- **Animated 0x20** (`tpov_0064:089e`, PoR 0xF776): as PoR's, but the sweep level +0xDD = fighter level + old fighter
  level × `tpov_00fe:13d1`(creature).
- Sleep 0x35 and Hold 0x34 run `tpov_0064:0071` (PoR's 0xFF9A, the same code); Strength 0x26 / 0x92 are empty (above);
  0x28 is handler 40 (`cotab-fight.md` "The clouds"); Remove Curse's 0x24 is `:0b6f` (PoR's 36, the same code).

**The whole table** (read s106 off DS:6FC4 after `tpov_0064:2ad8` under emulation; each entry is an overlay stub whose
INT 3Fh word gives the routine; "PoR partner" is the routine `cotab-routine-ledger.md` pairs with it, and its
"effect handler n" the PoR ids that run that partner). **Curse does not number its effects as PoR does**: an id whose
routine is new, or whose partner is PoR's handler of another id, runs something else than Core's PoR handler of the
same number. Core runs Curse's own handler only where `EffectHandlers.CotabHandler` takes the id (the empty ones,
Spiritual Hammer and the ids listed under "Ported" below); every other id still runs PoR's handler of the same number
`[?]` — right only for the rows "PoR's n" with the same n (and, for CHANGED-logic rows, not even there).

| Id | Curse routine | PoR partner | Curse runs |
|---|---|---|---|
| 0x01 | `tpov_0064:0096` | 0xED68 | PoR's 1 (SAME) |
| 0x02 | `tpov_0064:00a6` | 0xED78 | PoR's 2 (SAME) |
| 0x03 | `tpov_0064:00dc` | — | new in Curse |
| 0x04 | `tpov_0064:015f` | — | new in Curse |
| 0x05 | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) |
| 0x06 | `tpov_0064:017a` | 0xEE1E | PoR's 6 (CHANGED-layout) |
| 0x07 | `tpov_0064:01df` | — | new in Curse |
| 0x08 | `tpov_0064:0224` | 0xEFD2 | PoR's 8 (CHANGED-layout) |
| 0x09 | `tpov_0064:0259` | 0xF007 | PoR's 9 (CHANGED-layout) |
| 0x0A | `tpov_0064:028e` | 0xF03C | PoR's 10 (SAME) |
| 0x0B | `tpov_0064:02ad` | 0xF05B | PoR's 11 (CHANGED-layout) |
| 0x0C | `tpov_0064:0367` | 0xF231 | empty (enter and return; PoR's 14 cut to 4 instructions) |
| 0x0D | `tpov_0064:0379` | — | new in Curse |
| 0x0E | `tpov_0064:03b5` | 0xFFB0 | empty (enter and return) |
| 0x0F | `tpov_0064:03bc` | 0xF246 | PoR's 15 (CHANGED-layout) |
| 0x10 | `tpov_0064:0418` | 0xF2A2 | empty (enter and return) |
| 0x11 | `tpov_0064:041f` | 0xF2A9 | PoR's 17 (CHANGED-layout) |
| 0x12 | `tpov_0064:044a` | 0xF2D4 | PoR's 18 (CHANGED-logic [?]) |
| 0x13 | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) |
| 0x14 | `tpov_0064:0480` | 0xF33F | PoR's 20 (CHANGED-logic) |
| 0x15 | `tpov_0064:04b1` | 0xF36A | PoR's 21 (CHANGED-layout) |
| 0x16 | `tpov_0064:0517` | 0xF3D0 | PoR's 22 (CHANGED-minor) |
| 0x17 | `tpov_0064:0583` | 0xF43B | PoR's 23 (CHANGED-minor) |
| 0x18 | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) |
| 0x19 | `tpov_0064:06c6` | 0xF573 | PoR's 25 (CHANGED-logic) |
| 0x1A | `tpov_0064:06fb` | 0xF5A2 | PoR's 26 (CHANGED-logic [?]) |
| 0x1B | `tpov_0064:0071` | 0xFF9A | PoR's routine of id(s) 31, 51, 52, 53, not of 27 (SAME) |
| 0x1C | `tpov_0064:073f` | 0xF61B | PoR's 28 (CHANGED-minor) |
| 0x1D | `tpov_0064:07c0` | 0xF698 | PoR's 29 (SAME) |
| 0x1E | `tpov_0064:07e8` | 0xF6C0 | PoR's 30 (CHANGED-layout) |
| 0x1F | `tpov_0064:0071` | 0xFF9A | PoR's 31 (SAME) |
| 0x20 | `tpov_0064:089e` | 0xF776 | PoR's 32 (CHANGED-logic) |
| 0x21 | `tpov_0064:0951` | 0xF807 | PoR's 33 (CHANGED-layout) |
| 0x22 | `tpov_0064:0974` | 0xF82A | PoR's 34 (SAME) |
| 0x23 | `tpov_0064:09d9` | — | new in Curse |
| 0x24 | `tpov_0064:0b6f` | 0xF870 | PoR's 36 (SAME) |
| 0x25 | `tpov_0064:0b80` | 0xF881 | PoR's 37 (CHANGED-logic) |
| 0x26 | `tpov_0064:0367` | 0xF231 | empty (enter and return; PoR's 14 cut to 4 instructions) |
| 0x27 | `tpov_0064:0ba5` | 0xF8A6 | PoR's 39 (CHANGED-layout) |
| 0x28 | `tpov_0064:0c1d` | 0xF91E | PoR's 40 (CHANGED-constants) |
| 0x29 | `tpov_0064:0fe0` | 0xFCE1 | PoR's 41 (CHANGED-layout) |
| 0x2A | `tpov_0064:101b` | 0xFD1C | PoR's 42 (SAME) |
| 0x2B | `tpov_0064:1038` | 0xFD39 | PoR's 43 (CHANGED-layout) |
| 0x2C | `tpov_0064:10c2` | 0xFDC3 | PoR's 44 (CHANGED-layout) |
| 0x2D | `tpov_0064:0224` | 0xEFD2 | PoR's 45 (CHANGED-layout) |
| 0x2E | `tpov_0064:0259` | 0xF007 | PoR's 46 (CHANGED-layout) |
| 0x2F | `tpov_0064:1153` | 0xFE54 | PoR's 47 (CHANGED-logic) |
| 0x30 | `tpov_0064:11a2` | 0xFED1 | PoR's 48 (CHANGED-logic [?]) |
| 0x31 | `tpov_0064:11c9` | 0xFF0D | PoR's 49 (CHANGED-layout) |
| 0x32 | `tpov_0064:1212` | — | new in Curse |
| 0x33 | `tpov_0064:0071` | 0xFF9A | PoR's 51 (SAME) |
| 0x34 | `tpov_0064:0071` | 0xFF9A | PoR's 52 (SAME) |
| 0x35 | `tpov_0064:0071` | 0xFF9A | PoR's 53 (SAME) |
| 0x36 | `tpov_0064:1243` | — | new in Curse |
| 0x37 | `tpov_0064:1274` | 0xFFB7 | empty (enter and return) |
| 0x38 | `tpov_0064:127b` | 0xFFBE | PoR's 56 (SAME) |
| 0x39 | `tpov_008d:4032` | — | new in Curse |
| 0x3A | `tpov_0064:129a` | 0x100AD | PoR's 58 (CHANGED-layout) |
| 0x3B | `tpov_0064:12ba` | 0x100CD | PoR's 59 (SAME) |
| 0x3C | `tpov_0064:12d8` | 0x119E3 | PoR's routine of id(s) 123, not of 60 (CHANGED-logic) |
| 0x3D | `tpov_0064:132b` | 0x100EB | PoR's 61 (CHANGED-layout) |
| 0x3E | `tpov_0064:1386` | 0x10146 | PoR's 62 (CHANGED-layout) |
| 0x3F | `tpov_0064:13ca` | — | new in Curse |
| 0x40 | `tpov_0064:1520` | 0x102B8 | PoR's 64 (CHANGED-layout) |
| 0x41 | `tpov_0064:1534` | 0x102CC | PoR's 65 (CHANGED-layout) |
| 0x42 | `tpov_0064:1548` | 0x102E0 | PoR's 66 (CHANGED-layout) |
| 0x43 | `tpov_0064:155c` | 0x102F4 | PoR's 67 (CHANGED-layout) |
| 0x44 | `tpov_0064:1595` | — | new in Curse |
| 0x45 | `tpov_0064:1636` | 0x10316 | PoR's routine of id(s) 68, not of 69 (CHANGED-logic [?]) |
| 0x46 | `tpov_0064:1671` | 0x10366 | PoR's 70 (CHANGED-layout) |
| 0x47 | `tpov_0064:1685` | 0x1037A | PoR's 71 (SAME) |
| 0x48 | `tpov_0064:1696` | 0x1038B | PoR's 72 (SAME) |
| 0x49 | `tpov_0064:16d2` | 0x111B1 | PoR's routine of id(s) 91, not of 73 (CHANGED-logic) |
| 0x4A | `tpov_0064:170e` | — | new in Curse |
| 0x4B | `tpov_0064:171a` | — | new in Curse |
| 0x4C | `tpov_0064:1772` | 0xED96 | PoR's routine of id(s) 3, not of 76 (CHANGED-constants) |
| 0x4D | `tpov_0064:17b3` | — | new in Curse |
| 0x4E | `tpov_0064:18d9` | 0x10634 | PoR's 78 (CHANGED-layout) |
| 0x4F | `tpov_0064:1919` | 0x10674 | PoR's 79 (CHANGED-layout) |
| 0x50 | `tpov_0064:194c` | 0x106A7 | PoR's 80 (CHANGED-layout) |
| 0x51 | `tpov_0064:197f` | — | new in Curse |
| 0x52 | `tpov_0064:1990` | — | new in Curse |
| 0x53 | nil | — | — |
| 0x54 | `tpov_0064:19e1` | 0x1101D | PoR's routine of id(s) 86, not of 84 (CHANGED-logic [?]) |
| 0x55 | `tpov_0064:1a14` | 0x112A6 | PoR's routine of id(s) 96, not of 85 (CHANGED-logic) |
| 0x56 | nil | — | — |
| 0x57 | `tpov_008d:42f2` | — | new in Curse |
| 0x58 | nil | — | — |
| 0x59 | `tpov_0064:1a55` | 0x110EB | PoR's 89 (SAME) |
| 0x5A | nil | — | — |
| 0x5B | `tpov_0064:1ab9` | — | new in Curse |
| 0x5C | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) |
| 0x5D | `tpov_0064:1d98` | 0x111FD | PoR's 93 (SAME) |
| 0x5E | `tpov_0064:1db2` | 0x11217 | PoR's 94 (CHANGED-constants) |
| 0x5F | `tpov_0064:1e06` | 0x1126B | PoR's 95 (CHANGED-minor) |
| 0x60 | `tpov_008d:480c` | 0x10510 | PoR's routine of id(s) 76, not of 96 (CHANGED-logic) |
| 0x61 | `tpov_0064:1e42` | 0x112E5 | PoR's 97 (CHANGED-layout) |
| 0x62 | `tpov_0064:1eb8` | 0x1135B | PoR's 98 (CHANGED-layout) |
| 0x63 | `tpov_0064:1ee8` | 0x1138B | PoR's 99 (CHANGED-layout) |
| 0x64 | `tpov_0064:1f91` | 0x11434 | PoR's 100 (SAME) |
| 0x65 | `tpov_0064:1fcc` | 0x1146F | PoR's 101 (SAME) |
| 0x66 | `tpov_0064:201e` | 0x114C1 | PoR's 102 (CHANGED-layout) |
| 0x67 | `tpov_0064:205d` | — | new in Curse |
| 0x68 | `tpov_0064:20da` | 0x1155C | PoR's 104 (CHANGED-layout) |
| 0x69 | `tpov_0064:214f` | 0x115D1 | PoR's 105 (CHANGED-layout) |
| 0x6A | `tpov_0064:215d` | 0x115DF | PoR's 106 (CHANGED-layout) |
| 0x6B | `tpov_0064:216b` | 0x115ED | PoR's 107 (CHANGED-layout) |
| 0x6C | `tpov_0064:218f` | 0x11611 | PoR's 108 (CHANGED-layout) |
| 0x6D | `tpov_0064:21a4` | 0x11626 | PoR's 109 (CHANGED-layout) |
| 0x6E | `tpov_0064:21b2` | 0x11634 | PoR's 110 (CHANGED-layout) |
| 0x6F | `tpov_0064:21c9` | 0x1164B | PoR's 111 (CHANGED-layout) |
| 0x70 | `tpov_0064:21ea` | 0x1166C | PoR's 112 (CHANGED-layout) |
| 0x71 | `tpov_0064:2201` | 0x11683 | PoR's 113 (SAME) |
| 0x72 | `tpov_0064:2246` | 0x116C8 | PoR's 114 (SAME) |
| 0x73 | `tpov_0064:2260` | 0x116E2 | PoR's 115 (CHANGED-constants) |
| 0x74 | `tpov_0064:22bf` | 0x11741 | PoR's 116 (SAME) |
| 0x75 | `tpov_0064:22f9` | 0x1177B | PoR's 117 (CHANGED-layout) |
| 0x76 | `tpov_0064:233c` | 0x117BE | PoR's 118 (SAME) |
| 0x77 | `tpov_0064:2356` | 0x117D8 | PoR's 119 (CHANGED-layout) |
| 0x78 | `tpov_0064:23a2` | 0x11823 | PoR's 120 (CHANGED-layout) |
| 0x79 | `tpov_0064:23f6` | 0x11877 | PoR's 121 (CHANGED-minor) |
| 0x7A | `tpov_0064:2523` | — | new in Curse |
| 0x7B | `tpov_0064:259d` | 0x10FFF | PoR's routine of id(s) 85, not of 123 (CHANGED-logic) |
| 0x7C | `tpov_0064:25d0` | 0x11A3F | PoR's 124 (CHANGED-layout) |
| 0x7D | `tpov_0064:25f4` | 0x11A63 | PoR's 125 (CHANGED-layout) |
| 0x7E | nil | — | — |
| 0x7F | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) |
| 0x80 | nil | — | — |
| 0x81 | `tpov_0064:2623` | — | new in Curse |
| 0x82 | `tpov_0064:2643` | — | new in Curse |
| 0x83 | nil | — | — |
| 0x84 | nil | — | — |
| 0x85 | `tpov_0064:2750` | — | new in Curse |
| 0x86 | `tpov_0064:277c` | — | new in Curse |
| 0x87 | `tpov_0064:27b5` | — | new in Curse |
| 0x88 | `tpov_0064:27cc` | — | new in Curse |
| 0x89 | `tpov_0064:27e0` | — | new in Curse |
| 0x8A | `tpov_0064:28d0` | 0x11DD5 | PoR's routine of id(s) 137, not of 138 (CHANGED-logic) |
| 0x8B | `tpov_008d:45c6` | 0x103CA | PoR's routine of id(s) 75, not of 139 (CHANGED-logic [?]) |
| 0x8C | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) |
| 0x8D | `tpov_0064:28ef` | — | new in Curse |
| 0x8E | `tpov_0064:2932` | — | new in Curse |
| 0x8F | `tpov_0064:2975` | — | new in Curse |
| 0x90 | `tpov_008d:46fc` | 0x16281 | PoR's routine of id(s) 74, not of 144 (CHANGED-logic) |
| 0x91 | `tpov_0064:2a19` | 0x11047 | PoR's routine of id(s) 87, not of 145 (CHANGED-logic [?]) |
| 0x92 | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) |
| 0x93 | `tpov_0064:26d3` | 0x11B35 | PoR's routine of id(s) 128, 129, 130, 133, 134, 136, 138, 139, not of 147 (CHANGED-logic) |

**Ported** (`EffectHandlers.CotabHandler`, beyond the empty ones and Spiritual Hammer above): 4 (`:015f`), 20, 25, 37,
40, 47, 48, 50, 54, 0x39 and 91 (earlier sessions); 0x1C and 0x20 for the spells below 65 (s106, above). For the spells of ids 65 and up (s106, `EffectHandlers.CotabHigh.cs`,
run through `tpov_00e3:00c7` by the oracle's `highhandler` kind, 96 cases, and inside the spells' cases):
- **0x03** `:00dc` Sticks to Snakes: n = attacks +0x19C + +0x19D (a byte); below the record's param +3 the param drops
  by n, else the first effect 3 leaves; the message (`tpov_00ed:218a`, `:186f`); the creature's actions end
  (`tpov_00ed:27e4`). With a nil record the program reads 0000:0003 `[?]` (the spell always passes the record).
- **0x07** `:01df` Faerie Fire: AC +0x19A and rear AC +0x19B each + 2, or 0x3C from 0x3A on (unsigned).
- **0x1B** `:0071` Fumble: PoR's 0xFF9A (its 31 / 51–53), the actions end. Core ran nothing for PoR's 27.
- **0x44** `:1595` Feeblemind: current Intelligence and Wisdom 7, the message; in a fight cast allowed +1 = 0 and a
  spell being cast (+0) lost: its message, the memorised copy removed (`tpov_00ed:1520`), +0 = 0.
- **0x45** `:1636` Invisibility to Animals (PoR's 68 routine; Core's PoR 69 would paralyse): a current character of
  type 0x13 without 0x18 has no target (DS:6FB5 = 1); type 0x13 attacks at − 4.
- **0x49** `:16d2` item power 95 (PoR's 91 routine): element bit 0x20 → `:0019(0)` (DS:6FAD, 6FAE = 0) and the message.
- **0x88** `:27cc` Entangle: combat record movement +6 = 0.
- **0x8E** `:2932` Fear, on removal only: an NPC byte 0xB3 → 0 with +0x198 = 0; turned +0x10 = 0.
- **0x69 / 0x6A** `:214f` / `:215d` → `:20ee` magic resistance: chance = percentage **+** 5 × (11 − casting level of
  DS:6FB1); PoR subtracts (`EffectHandlers.MagicResistance` on Curse). This applies to every Curse creature with them.
- **Not run** `[?]` (new in Curse and not read; Core now runs nothing rather than PoR's handler of the same number, a
  diagnostic): 0x23 `:09d9` Confusion (class 21), 0x3F `:13ca` Minor Globe (classes 6 and 9: it runs on every damage
  and effect add to its carrier), 0x8F `:2975` Fire Shield, 0x91 `:2a19` Dispel Evil (PoR's 87 routine). 0x20 (`:089e`,
  CHANGED-logic) is Curse's own since s106 (Animated, above); Raise Dead removes it under the lock.

Curse's Cure Light Wounds (id 3, "PoR's 3") heals through PoR's 0x2C647, which has a rot (0x32) test that
Curse's `23d5` lacks; the `routine` cases never give a target 0x32. Every other id in the table above that is not
"PoR's n" of the same n still runs PoR's handler of its number `[?]`.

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
100, abil 600, routine 563, cast 200, fight 200, lowroutine 396 (the ids of §14; its map cases put the creatures
on a combat map: arena DS:6EAC, slots DS:66BD, pointers DS:6D4F, the grid rebuilt by `tpov_0121:03e7`, the cloud lists,
the bodies, the area word $4BE6; the cone test, the squares and the line walk run, the drawing, the flights and the
terrain check `0e47` logged; the race limit scripted and the class recalculation logged), lowroutine-handler 50 (§10), highroutine 422 and highhandler 96 (§15; below)
(3,377 cases). Pascal pushes the first parameter first: a routine
declared (creature, spell) gets the pointer first, so the byte lies lowest (Ghidra's param_1). The kind
highroutine (the routines of ids 65 and
up, §15) adds per case the area word +0x1CC (DS:4FB2), the caster's last target (combat record +0x0A), DS:6FAD and
the letters of the menu `tpov_0104:03d8` (trapped, logged), and for the cone a combat map (arena DS:6EAC with
its line mode, slots DS:66BD, pointers DS:6D4F, the grid rebuilt by `tpov_0121:03e7`; `:0c32` / `:0c5a` answered from
the slots) and the target list after; highhandler calls `tpov_00e3:00c7`(id, creature, record, removed) with the cells DS:6FB5,
6FB9, 6FAD, 6FAE, 6FAF and the combat record given, the actions end trapped (logged). These kinds come last, from
their own generator, so the cases before them stay as they were.

## 14. The routines of ids below 65 (s106)

`FightSpells.CotabLow.cs`. Each matched the program under the oracle (kind lowroutine, §13); "the first target" is
DS:744F, which the program reads even with no target (a stale pointer: Core then affects nobody).
- **Sleep** `:2306` and **Animate Dead** `:2e19` are PoR's (Animate Dead clears all 84 memorised slots).
  **Cure Disease** `:30dc` is PoR's `:3037`.
- **Hold Person** `:2444` (23, 49, 94): the save modifier by the count (1 → −2 for 23, else −3; 2 → −1; 3, 4 → 0;
  `[?]` more targets leave it unset, Core 0), then `:1b24`(modifier), shared with ids 79 and 81: from the last target
  to the first (nil skipped), a further target gets the cast's flight (display); for ids 0x4F and 0x51 the last target
  counts as saved with save byte 1, others save (type +9, the modifier) with the table's save byte; type +0x11A or
  size +0xDE above 1 counts as saved except for id 0x5E (94); then the table's effect with its message, the duration
  (drawn first), the casting level, no removal call (`FightSpells.CotabHoldTargets`).
- **Mirror Image** `:2748`: the plain resolution with strength 1d4 × 16 + the casting level (PoR: 1d4). Handler 0x1C
  reads the high nibble (§10).
- **Stinking Cloud** `:27eb`: PoR's 0x28B29 on the first cloud list DS:7575 (`EffectHandlers.CotabClouds`, a
  `CotabCloud` node: caster, number +0x1C, aimed square, the terrain under each cell, the clouded flags): the number
  counts the current character's clouds but the list's last node; effect 0x28 on the current character for (casting
  level) minutes, param number × 16 + level, removal on; the four cells DS:27D9 + i clouded when their terrain is not 0
  and its cost not 0xFF; the terrain kept is the cell's own, under a cloud the last other node's kept one that is not
  0x1E, under a body (0x1F) the last body entry's (the program does not test the body's pointer `[?]`); clouded cells
  become 0x1E; message, drawing, pause; the slots found made unique (a later equal slot dropped) and each creature gets
  the terrain check `tpov_00e3:0e47(1, c)` (`EffectHandlers.TerrainCotab`). Confirmed on 40 cases with clouds and
  bodies already there (the node, the list, the cells and the checks).
- **Strength** `:2c5b`: a class counts by its current level (+0x109 + k above 0) or its old one (+0x111 + k) above
  the level at the change +0xE6: magic-user 1d4, then cleric or thief 1d6, then fighter 1d8, each replacing the last
  (`[?]` none: an unset byte; Core 0). The new Strength is the **current** Strength +0x11 + gain; above 18 a fighter,
  paladin or ranger gets 18 / (current exceptional +0x1C + 10 per point above 18, at most 100), others 18 / 0. Raised
  (`tpov_00e3:1728` against the permanent bytes): effect 0x26 for the duration with param **gain + 100**, removal on,
  and the Strength recalculated (§12). Not raised: nothing (PoR added the effect always).
- **Dispel Magic** `:31e4`: PoR's loop (always on the first target, once per target; DS:4CCE the effect's level,
  DS:4CCD the chance) walking the effect list by its next pointers, so records a removal handler appends are tested
  too. Then the clouds: DS:7761 = 0..8 walks the aimed square and its eight neighbours (north first, clockwise); a
  square of terrain 0x1C walks the second list, 0x1E the first; a cloud with a cell on the square (clouded or not) and
  +0x1D = 0 is tested (`:3126`: DS:4CCE = the cloud caster's magic-user level + old one × `tpov_00fe:13d1` of the
  current creature, the same chance, 1d100): failed → +0x1D = 1 (`CotabCloud.DispelTried`, never again); passed → the
  caster's first 0x5B / 0x28 with param ÷ 16 = the cloud's number is removed (handler 91 / 40 ends a cloud). The
  cells of both lists are read from DS:27D9 + i: for the second list an original bug, fixed (`original-bugs.md`;
  `CotabDispelCellsAsProgram`). `[?]` After a removal the program reads the next cloud from the freed node (Core: the
  node that followed it).
- **Remove Curse** `:3605`: `CotabVenues.RemoveCurse` on the first target (effect 0x24 with its message, else the
  first cursed item unreadied and the effect of its kind dropped, the six abilities recalculated).
- **Fireball** `:3782`: PoR's, with VM $4BE6 (the area word [DS:4FB2] + 0x1CC; PoR $49E6): 0 rebuilds the target list
  around the aimed square (`tpov_011c:08d8` = 0x3045B with Curse's cone test `:054a`, range 2). Confirmed on 28 cases
  on a combat map (the list after, the damage).
- **Lightning Bolt** `:3cd9`: (casting level)d6 on the aimed square, then the bolt `:3a44`(bonus 1, save 4, damage,
  length **7**; PoR 8). **60** `:403c`: 1d6 + 20 on the aimed square, then the bolt (no bonus, save 4, 20, length 3).
  The hit `:3986`(var rebound, last slot, type, damage, y, x): rebound := terrain not 0 with move cost 0xFF, VM
  $4BE6 = 1 and rebound 0 on entry (PoR: any wall, anywhere); a creature on the cell other than the last slot hit saves
  (DS:6FAF = 0x0C) and takes the damage halved when saved. The bolt walks Curse's line (`tpov_011c:01a5` / `:024c`:
  Bresenham with the error from 0, 2 per step and 3 per diagonal one; `FightSpells.CotabLineWalk`) from the aimed square
  away from the caster: steps while the line goes on, the slot is 0 or the last one hit, the terrain is not 0, its
  cost under 2 and the distance under what is left (a cost-1 cell clears the rebound flag); terrain 0 ends it; the hit;
  on a rebound the aim moves there, with the bonus a walk back to the caster under 9 adds 8, the direction reverses.
  Left goes down by the distance since the last subtraction, a byte: on a new line, whose distance starts again at 0,
  it wraps (as read). Confirmed on 60 cases on a combat map (every flight segment, the damage).
- **Restoration** `:3d68`: PoR's on Curse's experience table DS:4293 (8 rows of 0x63 bytes, the signed dword at
  + 4·(level + 1); `FightKit.CotabExperienceRows`, read from the program), the race limit `tpov_00ed:3138`
  (`EffectHandlers.RaceLevelLimit`) and the class recalculation `tpov_00fe:03c6` (`EffectHandlers.LevelStats`), both
  scripted / logged by the oracle. `[?]` With no class chosen the program raises +0x109 + an unset index (Core: none).
- **58** `:3f6d`: with a target, 2d8 + 1 through the heal `tpov_00e3:23d5` (flag 0: no rot test, `CotabVenues.RestoreHitPoints`)
  and its message. **62** `:40c2`: 2d4 + 2 the same way (drawn with no target too).
- **59** `:3fb7`: Strength 21 (`1728`, the code 121) → its message; raised or not, effect 0x92 for 1d4 × 10 + 40
  minutes with the code, removal on, and the Strength recalculated. On Strength 21 or more the program's code is an
  unset byte: an original bug, Core gives 121 (`original-bugs.md`).
- Curse's non-weapon damage `tpov_00e3:1fba` runs trigger class 0x14 (0x32, 0x36) on a failed save before the
  reductions (PoR's has no such class); `EffectHandlers.NonWeaponDamage` does on Curse.

## 15. The routines of ids 65 and up

Read in cotab13 (the arguments from the push sequences: Pascal pushes the first parameter first) and confirmed under
emulation, kind `highroutine` of the oracle (422 cases, 10–30 per id; `CotabHighSpellTests`), Core in
`FightSpells.CotabHigh.cs` (routines) and `EffectHandlers.CotabHigh.cs` (handlers). The resolution `:0f7f` is
(spell, strength, removal, damage, element); "n dX" with `tpov_00e3:13cc` writes the count to DS:6FB2, with `:1381`
not. DS:744F is the first target, read by several routines without the count DS:744E.
- **Damage**: 65 2d4 + 2 and 66 2d8 + 1 (element 8), 72 3d8 + 3 (8), 74 6d8 (9), 87 3d10 (10), each with `:13cc`.
- **Plain**: 80, 88, 95, 96, 97.
- **Heals** 71 (3d8 + 3, only with a target) and 99 (2d4 + 2, no count test): Curse's heal `tpov_00e3:23d5(0, n, first
  target)`, which has no rot (0x32) test (PoR's 0x2C647 has), then the message. Core: `CotabHeal`.
- **Neutralize Poison** `:41da` on DS:744F: status 1 → DS:744F := nil, nothing else; no poison 0x37 → its message; else
  HP 0 → 1, DS:6FB6 = 1, the first 0x37, 0x16 and 0x0F removed, DS:6FB6 = 0, the message, in play 1, status 0. As the
  temple's poison entry (`cotab-shops.md`): handler 0x16 clears the lock, so the s51 fix applies (every record goes,
  the lock set before each; `original-bugs.md`). `CotabAsProgram` keeps the program's way for the oracle.
- **Poison** `:42d0`: the resolution (element 8, no damage); DS:6FAD = 0x40 and trigger class 9 on the current
  character's last target (combat record +0x0A); DS:6FAD still 0x40 → handler 0x40 (PoR's 64, the poisonous touch) on
  the current character with a record pointer the program leaves unset (the handler does not read it). With no last
  target the program runs the class on a nil record `[?]` (Core skips it).
- **Sticks to Snakes** `:435a` on DS:744F: level byte +0xE5 (signed) under 6 → the resolution with strength = casting
  level, element 8, then handler 3 with the target's effect-3 record; else its message.
- **Dispel Evil** `:4479`: effect 4 on the current character (`22e1`: duration of 73, param 0, no removal call, no
  save), then the plain resolution.
- **Raise Dead** `:451a` on DS:744F: status 6 or 1, permanent Constitution +0x18 above 0 and race ≠ 2 (elf):
  DS:6FB6 = 1, 0x20 and 0x37 removed, DS:6FB6 = 0, status 0, in play 1, **+0x18 − 1**, `18d9(4)` (current
  Constitution, max HP by Curse's rule, HP follow), HP 1, the message. The spell lowers the permanent score and rebuilds
  max HP by the recalculation, so neither temple bug (the s61 max-HP rule, the s105 permanent Constitution) is here:
  nothing fixed (`Raise_dead_spell_lowers_the_permanent_constitution`).
- **Slay Living** `:45fd` on DS:744F: DS:6FAF = 0x40, DS:6FAE = 0x43, class 9 on the target; DS:6FAE now 0 → its
  message; else a saving throw (type 4): failed → `tpov_00e3:0014` (status 6); saved → DS:6FAF = 8 and 2d8 + 1
  (`:13cc`) through `tpov_00e3:1fba` (no save). DS:6FAD is not set: the class reads whatever is left there.
- **Entangle** `:46bb`: only with VM $4BE6 = 0 (word [DS:4FB2] + 0x1CC, PoR's $49E6: the wilderness) and targets;
  each saves (type 4) and gets 0x88 (`22e1`, param 0, no removal call, the save negates) for the duration of "spell"
  **0x88**, the effect id, past the table's end: DS:405C, casting class 6 and duration 6 + 3 per level, so 24 minutes
  for a caster with no casting class and else 6 + 3 × the level `286f` leaves unset (stack residue; 771 under
  emulation) `[?]`. An original bug, fixed: Entangle's own duration (10 minutes). The oracle cases with residue are
  compared without those minutes.
- **`:1b24`(text, modifier)** (79 Faerie Fire, 81 Charm Monsters with 0; also Hold Person's `:2444`): from the last
  target to the first; (in a fight the flight to each but the last); for 79 and 81 the **last** target in the list
  counts as saved with the save negating (`[?]` why: no target pick routine was read that would put the caster
  there); else its saving throw (type +9, the modifier) and the save byte +8; creature type +0x11A or size +0xDE above 1
  counts as saved unless the spell is 94; then `22e1` with the effect +10, the spell's duration, param = casting level,
  no removal call. Charm Monsters then runs handler 0x0B on each target that carries a charm, with that record.
- **Confusion** `:486d`: 2d8 (`:1381`) caps DS:744E; each target saves (type 4) and gets 0x23 for the duration of 82.
- **Fire Shield** `:4c42`, on the current character, until done: +0x198 = 0 → the letter menu `tpov_0104:03d8` (H, C,
  else a second menu whose Y ends it); else 1d10 ≤ 5 → C, else H. H: 0x32, C: 0x36, then 0x8F, each for the duration
  of 85 (param 0, no removal call, no save). Core: the menu through `FightSpells.CotabMenu` (unset: H).
- **Fumble** `:4df6` on DS:744F: DS:6FAF = 0x40; a failed save (type 4) → 0x1B, a saved one → 0x2A, each for the
  duration of 86 (param 0, no removal call, no save), then its handler with a nil record when it is there; then the
  resolution with removal on.
- **Feeblemind** `:55f2` on DS:744F: the save +0xE3 changed by the class byte +0x75 (0 → −1, 5 → +4, else +2) for the
  plain resolution and put back; then handler 0x44 with a nil record when the target carries 0x44.
- **The cone `:17cf`(caster x, caster y, aim x, aim y, width, length)** (84 Fear 6 / 3, 92 Cone of Cold n / 2 with n
  = (casting level + 1) div 2, at least 1, 98 3 / 1), on the current character's square (`tpov_0121:0c32` / `:0c5a`)
  and the aim DS:7573 / 7574. Core: `FightSpells.CotabCone` (`FightSpells.CotabCone.cs`).
  1. Curse's line (`tpov_011c:01a5` / `:024c`, `CotabLine`): +0..+6 start and end, the error +8 starting at 0, |dx| /
     |dy| +0x0A / +0x0C, the cell +0x0E / +0x10, the signs +0x12 / +0x14, the distance +0x16 (a byte, 2 a step, 3 a
     diagonal) and the last step's direction +0x17 (DS:255A by dy + 1, dx + 1). The major axis is y only when |dx| <
     |dy|; the minor axis steps when the error (+ 2 × minor per step) reaches the major length (− 2 × major then).
     PoR's 0x2FCF2 / 0x2FE1E differ (error start, tie, test).
  2. The line from the caster to the aim is walked and each step's direction kept. The aim then moves on along that
     path (cycling) while the distance (the walk's, + 2 per straight and + 3 per diagonal path step) is below
     2 × length (a byte) and the aim is strictly inside the arena (x 1..48, y 1..23); then clamped to 0..49 / 0..24
     (`:16b7`). An aim on the caster's own square leaves the path empty and the program reads a stack byte `[?]`.
  3. The sight walk `tpov_011c:03f1` cuts the aim back to the first cell whose blocking height (terrain byte 2,
     DS:26A6) is above the caster's cell's sight height (byte 1, DS:26A5), unless the arena's line mode +6 is set. Its
     range is a word the cone never sets (stack residue) `[?]`: Core walks with no range (the length already bounds
     the cone); the oracle fills the stack with 0xFF, which gives the same.
  4. The middle line to that end: each cell's slot (the grid DS:6871, `tpov_0121:0505`) is listed once, and the
     direction of the last step that found a slot kept. The program's "already listed" flag is set by a slot met
     again and never cleared, so after a big creature (two cells on the line) nobody later on the line is listed: an
     original bug, fixed (`CotabAsProgram` keeps it; `Cone_lists_the_creature_behind_a_big_one_with_the_fix`).
  5. Width above 1: a line from the caster to the end + DS:0A22 / 0A2A[direction] lists its slots (`:1702`); width
     above 2 also one to the end + DS:0A12 / 0A1A[direction] (both side points clamped). With no slot on the middle
     line the direction is a stack byte: an original bug, fixed (the middle line's last step); the oracle cases with
     it (under a tenth) are not compared.
  6. DS:744E / 744F: the listed slots' creatures (DS:6D4F), the current character left out.
  Then: Cone of Cold level d4 (`:13cc`) + level, element 10, the plain resolution. Fear: each target saves (type 4);
  failed → 0x8E for the duration of 84 (`22e1`: param 0, removal call, a save negates), combat record +0x10 = 1,
  +0x198 = 1, an NPC byte +0xF7 under 0x80 becomes 0xB3, its last target +0x0A nil; saved → its message. 98: each
  target 6d6 (`:13cc`) through `1fba` with the reduction DS:3E04 (1, read only here) and "saved" for a creature type
  +0x11A other than 0x12, so only type 0x12 is hurt.

## Open

- The `[?]` inside §14: Hold Person with more than 4 targets, Strength
  with no class, Restoration with no class, the freed cloud node Dispel Magic reads on, a cleared body entry under a
  stinking cloud.
- Restoration's calls out on Curse: a Curse fight's `EffectHandlers.RaceLevelLimit` is PoR's START 0x3AF7
  (`FightKit.WireLevels`), not `tpov_00ed:3138` (not ported), and its `LevelStats` is unset (Curse's class
  recalculation `tpov_00fe:03c6` lives in GoldBox.Characters); the camp's cast carries no `CotabExperienceRows`
  (Restoration is then not run, with a diagnostic).
- Ids 65 and up: Dimension Door 83 and Cloud Kill 91 (on the combat map; the oracle's highcone map setup is there to
  reuse); Entangle's and the cone's residue values; why `:1b24` counts the last target of 79 / 81 as saved; Poison
  with no last target.
- Casting class other than 0..3 in §2.
- The cast's display order in the menu (§6) follows PoR's port, not the program.
