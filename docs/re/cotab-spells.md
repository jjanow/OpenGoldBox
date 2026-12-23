# Curse of the Azure Bonds v1.3: spells

The spell unit `tpov_00c2` of Curse's GAME.OVR (v1.3, WizardWorks), its casting level `tpov_00ed:286f`, the
memorised-spell removal `tpov_00ed:1520`, the ability recalculation `tpov_00e3:18d9` and the fight's Cast
`tpov_008d:276d`, read in the cotab13 Ghidra project and confirmed under emulation (unicorn) by
`tools/scripts/cotab_spell_oracle.py`, whose cases the private fixture `tests/fixtures-private/cotab/spells-oracle.json`
holds and `CotabSpellProgramTests` replays. Pool of Radiance's spells are in `spells-effects.md`; this file says where
Curse differs. Undecoded parts are marked `[?]` (none left in this file after s151: each is read or settled where it stands).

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
  12; another class: the program leaves its local unset (stack residue; no table entry has one; Core gives 0; settled s151, rule (b)).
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
passes section 3 is listed. A spell already listed counts once more (DS:4B60, shown as a count); a new one goes before the
first listed spell of a higher spell level, so the list runs by level, each level in slot order (ids at DS:4BB4). The
routine returns 0 for an empty list. PoR's list (0x275B4) has no castable test and keeps duplicates. Core:
`FightSpells.CotabCastList`, used by `Castable` on Curse. Confirmed: 150 cases.

**The rows and headings** (s112, read): `:05b9` writes each row as the prefix CS:05B1 (two spaces; a byte above 0x7F,
mode 5's pending spells, takes CS:05AE, a space and a star) + the name DS:27BF + 41·id, then, for a count above 1, CS:05B4
+ the count (`tpov_00ed:10cc`) + CS:05B7 (the count in brackets). After the rows, modes 0, 1, 4 and 5 (not the scroll
modes 2, 3, 6, which get no headings) add the headings: a node at the head with the string DS:0877 + 41·(level of
DS:4BB4[0]) and the flag +0x29 = 1, then a walk over the rows that puts a heading node before each row whose level
(signed) is above the one before it. The headings are module text keys `Msg.SpellLevel1`…`9` (`CotabTextCatalog.Image`).
Every spell list page goes through `tpov_00af:347c`(kind), called by the fight's Cast `tpov_008d:27ac` (kind 0) and the
camp's unit `tpov_009d`. Core: `FightSpells.CotabListHeadings`; Client: the fight's Cast list (`CombatChooser.CotabCastRows`,
84 slots).

**The other modes** (s114, read and run): `:0a74`(mode) clears DS:4BB4 and the node list DS:4B5C, then by mode:
- 0 the 84 slots, byte 1..0x7F, castable (section 3 on byte AND 0x7F); 5 the slots above 0x7F, castable (rows " *", CS:05AE);
- 1 the ids 1..100 with the book byte +0x78 + id ≠ 0, castable; 4 the ids 1..100 whose "to choose" byte
  +300 + 5·class + level (table bytes 0 and 1, signed) is ≠ 0, castable and not in the book;
- each through `:05b9` (one row per id, a repeat counts in DS:4B60, a new id before the first id of a higher level);
- 2 `:0912`(0) on the item DS:72B6; 3 `:09f4`(0) and 6 `:09f4`(1) over the character's items (+0x14D) whose class
  (DS:5D10 + 16·type) is 11..13 (`tpov_00c2:63b2`). `:0912` first clears the item's hidden byte +0x35 when the reader
  carries effect 0x10, or the item's class is 12 (cleric scroll) and the reader's cleric level +0x109 > 0 **or**
  +0xE6 < +0x111 (signed: a dual-class whose old class was cleric; PoR's 0x27466 has no such test); a still hidden
  item adds nothing; else each byte +0x3C..+0x3E (mode 6: above 0x80; else ≠ 0) goes through `:03ed` (appended in
  order, no counting, " *" above 0x7F, a heading DS:0877 + 41·level whenever the level differs from the previous
  row's, the first row always) and the item pointer into DS:4C08 + 4·DS:4CCC. The scroll modes get no heading pass.
The routine returns 1 for a non-empty list. The page `tpov_00af:347c`(var, var, mode, kind) titles it "Spells " (CS:3474)
+ CS:3429 + kind: "in Memory", "in Grimoire", "on Scroll", "on Scrolls", "to Choose", "to Memorize", "to Scribe"
(GAME.OVR 0x2A486 … 0x2A4C7; keys `Msg.InMemory`, `InSpellBook`, `OnScroll`, `OnScrolls`, `ToBeMemorised`,
`ToBeScribed`; "to Choose" has none). Callers by kind: 0 the fight's Cast `tpov_008d:27ac` and the camp `tpov_009d:04d5`;
5 and 1 Memorize (`tpov_009d:0955`, `:09db`); 6 and 3 Scribe (`:0bab`, `:0e24`); 4 training's new spell
`tpov_00a7:4d07`; 2 the item use `tpov_00af:2478` (at `:24b9`, after DS:72B6 := the scroll, page argument 1), and 0 also View's S `tpov_00af:0b70` (at `:0df8`, argument 0). Those two are near calls inside unit `00af` (`push cs` / `call` E8): Ghidra resolves them to `tpov_009d:0c0c`, so its caller list of `347c` misses them (s116 byte scan; the s114 note that no caller passes kind 2 was wrong). The first push of every call is the kind / mode, the second the page argument: 1 or a negative position redraws the window first (`root:1330` in a fight, DS:4FD3 = 5; else argument 2 `root:15c2`, any other `root:17bd`). The Client's scroll list (`CampSpells.ScrollList` with Curse's identification, `CombatChooser.ChooseScrollSpell`) is `:0912`(0)'s rows; the oracle's 60 mode-2 cases cover them). Core: `CotabSpellLists.Build` (0, 1, 4, 5) and `CampSpells` with
`CotabCastable` set (the scroll modes with `CotabSpellLists.Identifies`). Confirmed: 420 cases, 60 per mode
(`cotab_spelllist_oracle.py`, `CotabSpellListProgramTests`: rows, headings, stars, counts, the hidden byte after).
Client: the camp's Cast, Memorize, Scribe and View → Spells on Curse take these lists (tried on Xvfb: Cast, Memorize,
Scribe, View); training's kind 4 (s114): the Client's Curse hall (`PartyMenuFlow.CotabLearnRows`) builds the learn list
with `CotabSpellLists.Build(4)` over the program's spell table DS:37DC and the castable test outside a fight, on the
record after the level-up, and shows it with its headings under "NAME Spells to Choose" (`Hall.ToChooseFrom` = GAME.OVR
0x2A4B1; a Curse module needs a re-import for the word); when its spells differ from `CotabTraining.Learnable` (the same
rule) the plain list stands (no case found where they differ; settled s151). Not compared with DOSBox-X: the rule is the program's own (`CotabTraining.Learnable`, oracle-read), so settled (s126 d).
On a module (no program, so no PoR spell table in the Client's resources) the camp's Cast runs on the kit's table
DS:37DC (`ClientPlayer.CampSpellTable`; s115: before, the camp had no `CampCast` there) with `FightSpells.Cotab`, and
the start menu / hall's View → S lists through the same table (`PartyMenuFlow.ViewTrade`). Tried on Xvfb with a module
from save A (Ledera current): C and the camp's Magic → Cast lit the entry and then showed nothing: save A has no memorised spell and
the "no spells" line stands 0.4 s without a key, as in the original (section 17 "Why C shows nothing", DOSBox-X s116).

## 5. Removal `tpov_00ed:1520`(creature, spell)

The first of the 84 slots from +0x1E holding the exact byte is cleared (PoR's START 0x202B over 21 slots). Core:
`FightSpells.RemoveSpell`, whose slot count comes from the record layout (`SlotCount`); Curse's hit (`Fight.Cotab`)
uses it too. With the re-memorising option (`KeepCastSpells`) the slot keeps the spell pending. Confirmed: 100 cases.

## 6. The cast `tpov_00c2:12e1`(spell, ai, announce, var done)

The caster is the current character. In this order:
1. Outside a fight (DS:4FD3 ≠ 5) a spell with target mode 0 (+7, combat only): two lines and the yes/no; for a spell
   Y removes the memorised copy (section 5), for an item Y sets done := 1. No cast follows, but the miscast test below still
   runs.
2. **Miscast**: the caster carries effect 0x4A (`tpov_00ed:2345`) → 1d2 (`tpov_00e3:1381(2, 1)`, one draw); 1 → the
   miscast message (`:648d`) and no cast: nothing picked, no routine, the memorised copy kept. New in Curse. `:648d`
   (s110): outside a fight the caster's name, its text argument (the miscast word, GAME.OVR 0x2F26B) and the spell's name
   on rows 19 and 20, the delay, the clear; in a fight (DS:4FD3 = 5) it ignores its text argument and shows the cast
   line CS:6478 (`tpov_00ed:1788`(caster, text, row 10, pause 1)), then row 23 cleared and the label CS:6486 + the
   spell's name written there (cleared again by `:12e1` at once). So in a fight a miscast reads as a cast: an original
   bug, fixed (`original-bugs.md`): the Client shows the miscast word in a fight too.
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
its message and no spell; with ai = 0 the redraw; then delay = +12 div 3: 0 → the cast (section 6, announce 1) and done :=
the actions end (`tpov_00ed:27e4`); else done := 1, the begins-casting message, combat record +0 := spell, +3 := +3 −
delay when +3 (signed) is above the delay, else 1. Core: `FightSpells.CombatCastStep`. Confirmed: 200 cases.

**Seen in DOSBox-X and the Client** (s112, Xvfb, the same test save): the list page (title "Spells" + the in-memory
words, the choose-spell prompt with Cast and Exit on row 24, the lit row starting on the last spell) and the aim's two
bottom lines (row 23 the spell label, row 24 the aim menu with Target lit) **stay up through the spell's messages**
(Stinking Cloud's line and each creature's cough lines; Cloud Kill's in the Client) in both programs, until the next
creature's menu. Exiting a spell's aim asks the abort question (PoR's `ConfirmAbortSpell`); a Yes ends the turn with the
spell gone. A begun Fire Shield (casting time) survived the round's end in the Client and asked its flame type at the
caster's next turn (seed 7, save of the bar patrons; the "lost at the round's end" report not reproduced).
**Under the oracle** (s125, `cotab_spell_oracle.py … 6 --only fight`: 1200 cases of `:276d`, 749 of them begun, 13
with Fire Shield, whose casting time +12 is 4, delay 1): every begun cast leaves +0 = the spell and +3 at 1 or more
(+3 − delay, or 1), so the caster is always picked again in the same round (the pick takes any +3 above 0) and the
round's start, which clears +0, never meets a begun spell. What else clears +0 in the program: the menu turn that
casts it, the end of actions, and a hit with damage (the spell's memorised copy goes with it, `tpov_00ed:1520`); Fire
Shield's own second menu answered Y ends the cast with the spell gone. So the program has no loss at the round's
end; the report was most likely one of those (not reproduced in the Client either).
**Closed (s127): not reproducible.** One more look, at what can take the shield itself (effects 0x32 hot / 0x36 cold
and 0x8F) once it is cast, each read:
- **The duration**: 2 + the casting level minutes (row 85: +4 = 2, +5 = 1), and the end of round moves the clock one
  minute (`tpov_0057:09b3` → `tpov_00b6:03fa`), so the shield ends **at a round's end**, 2 + level rounds after the
  cast, in the program and in Core. A shield seen to go at a round's end is this.
- **The round's end** itself: trigger 0x13 and the terrain call; none of the three effects answers trigger 0x13
  (0x32 / 0x36 answer class 0x14, 0x8F class 5).
- **The caster dropped** (`tpov_00e3:15ab`): the 19 ids at DS:0A32 (`Fight.CotabDroppedEffects`) hold none of the
  three; a knocked-out caster keeps the shield.
- **Dispel Magic** takes it by its own rules, as any timed effect.
- **Cure Disease** `:30dc` → `:3037` (read s127): PoR's routine copied with PoR's ids, and it still removes effect
  **0x32**, PoR's rot, which in Curse is the hot Fire Shield (and then 0x39, in Curse the engulf special; no Curse
  monster record carries a rot effect, MON1–6SPC surveyed). So Cure Disease on the carrier of a hot shield ended its
  hot half with the effect's message, 0x8F left. An original bug, fixed: Curse's Cure Disease leaves 0x32 and 0x39
  (`FightSpells.CureDisease`; `CotabAsProgram` keeps the program's way; `original-bugs.md`; test
  `CotabHighSpellTests.Cure_disease_leaves_a_hot_fire_shield_with_the_fix`).
- A begun cast (before the shield exists): the s125 list above.
With the 1200 oracle cases, the Client run that kept it (seed 7) and these readings nothing loses a Fire Shield
unasked except the duration and the Cure Disease bug; the item is no longer carried as open.

## 8. The routine table DS:72BA

`tpov_00c2:658f` (run once at start-up) fills DS:72BA + 4·id with far pointers into `tpov_00c2`; entry 0 is the
target pick (`:114d`). It also sets the procedure variables DS:710C `:585e`, DS:7118 `:5bee`, DS:7120 `:5a5d`,
DS:7128 `:5d24`, DS:71B8 `:62a4`, DS:71C0 `:5f04`, DS:71CC `:6091`, DS:71D0 `:61b1`: the effect handlers of ids
0x53, 0x56, 0x58, 0x5A, 0x7E, 0x80, 0x83, 0x84 (DS:6FC4 + 4·(id − 1); section 10 "The specials"). The routines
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
| `:2005` | 12 Enlarge | Curse's own (section 9) |
| `:213a` | 13 Reduce | Curse's own (section 9) |
| `:21da` | 14 Friends | Curse's own (section 9) |
| `:2221` | 15 Magic Missile | Curse's own (section 9) |
| `:2284` | 19 | the plain resolution |
| `:22b2` | 20 Shocking Grasp | PoR's 20 |
| `:24a7`, `:24e0` | 24, 25 | the plain resolution |
| `:2519` | 26 Slow Poison | PoR's 26 |
| `:25cd` | 27 Snake Charm | PoR's 27 |
| `:2681` | 28 Spiritual Hammer | PoR's 28 with Curse's handler 0x17 (section 10) |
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
| `:2444` | 23, 49, 94 Hold Person | Curse's own (section 14) |
| `:2748` | 32 Mirror Image | Curse's own (section 14) |
| `:27eb` | 34 Stinking Cloud | Curse's own (section 14) |
| `:2c5b` | 35 Strength | Curse's own (section 14) |
| `:2e19` | 36, 90 Animate Dead | PoR's 36 (84 slots cleared; handler 0x20 section 10) |
| `:30dc` | 39 Cure Disease | PoR's 39 |
| `:31e4` | 41, 46 Dispel Magic | Curse's own (section 14) |
| `:3605` | 43, 89 Remove Curse | the temple's port (`CotabVenues.RemoveCurse`, `cotab-shops.md` section 4) on the first target |
| `:3782` | 47, 64 Fireball | PoR's 47 on VM $4BE6 (section 14) |
| `:3cd9` | 51 Lightning Bolt | Curse's own (section 14) |
| `:3d68` | 56 Restoration | PoR's 56 on Curse's experience table (section 14) |
| `:3f6d` | 58 | Curse's own (section 14) |
| `:3fb7` | 59 | Curse's own (section 14) |
| `:403c` | 60 | Curse's own (section 14) |
| `:40c2` | 62 | Curse's own (section 14) |
| `:414a` | 65 (item power) | Curse's own (section 15), 10 cases |
| `:4185` | 66 Cause Serious Wounds | Curse's own (section 15), 10 |
| `:41da` | 67 Neutralize Poison | Curse's own (section 15), 20; an original bug fixed |
| `:42d0` | 68 Poison | Curse's own (section 15), 20 |
| `:435a` | 70 Sticks to Snakes | Curse's own (section 15), 14; handler 3 (section 10) |
| `:43f0` | 71 Cure Critical Wounds | Curse's own (section 15), 14 |
| `:4431` | 72 Cause Critical Wounds | Curse's own (section 15), 10 |
| `:4479` | 73 Dispel Evil | Curse's own (section 15), 12 |
| `:44da` | 74 Flame Strike | Curse's own (section 15), 10 |
| `:451a` | 75 Raise Dead | Curse's own (section 15), 20 |
| `:45fd` | 76 Slay Living | Curse's own (section 15), 16 |
| `:46bb` | 78 Entangle | Curse's own (section 15), 14; an original bug fixed |
| `:4777` | 79 Faerie Fire | Curse's own (section 15, `:1b24`), 16 |
| `:47a4` | 80 Invisibility to Animals | the plain resolution, 10 |
| `:47dc` | 81 Charm Monsters | Curse's own (section 15, `:1b24`), 16 |
| `:486d` | 82 Confusion | Curse's own (section 15), 14 |
| `:4931` | 83 Dimension Door | Curse's own (section 15, the combat map), 40 |
| `:4ae2` | 84 Fear | Curse's own (section 15, the cone `:17cf`), 30 on combat maps |
| `:4c42` | 85 Fire Shield | Curse's own (section 15), 14 |
| `:4df6` | 86 Fumble | Curse's own (section 15), 14; handler 0x1B (section 10) |
| `:4f0b` | 87 Ice Storm | Curse's own (section 15), 10 |
| `:4f4e` | 88 Minor Globe of Invulnerability | the plain resolution, 10 |
| `:4f95` | 91 Cloud Kill | Curse's own (section 15, the second cloud list), 40 on combat maps |
| `:5550` | 92 Cone of Cold | Curse's own (section 15, the cone `:17cf`), 30 on combat maps |
| `:55f2` | 93 Feeblemind | Curse's own (section 15), 14; handler 0x44 (section 10) |
| `:569e`, `:56cc`, `:56fa` | 95, 96, 97 (item powers) | the plain resolution, 10 each |
| `:5727` | 98 (item power) | Curse's own (section 15, the cone `:17cf`), 30 on combat maps |
| `:57f1` | 99 (item power) | Curse's own (section 15), 14 |

"PoR's n" is Core's port of PoR's routine for the same id on the Curse record layout, "the plain resolution" the
resolution with nothing extra (section 11). Every routine in the table (none is marked `[?]` now) matched the program on 8 cases or more
(48–49 for the four spells of section 9, 24 for Spiritual Hammer; 563 routine cases in all, `Modelled_routines_match_DS_72BA`;
the ids ported in s106: below 65, 396 cases of the kind lowroutine, 10–40 per id, `Low_routines_match_DS_72BA`; 65
and up, 422 cases of the kind highroutine, 10–30 per id, `CotabHighSpellTests`).
A routine the Core does not model is not run (none in this table; ids outside it): the cast reports it (`CampCast.Outcome.NotModelled`, a diagnostic in a fight).

## 9. Enlarge, Reduce, Friends, Magic Missile

- **Enlarge** `:2005`: DS:4CCD = 18, DS:4CCE = 0 (Curse's cells of PoR's DS:4844 / 4845), then by casting level 1 → 0,
  2 → 1, 3 → 51, 4 → 76, 5 → 91, 6 → 100 (the exceptional percentage), 7 → 19, 8 → 20, 9 → 21, 10 and 11 → 22 (the
  Strength; other levels keep 18 / 0). The first target is raised when its permanent Strength (+0x10) is below the
  new one, or for 18 when its permanent exceptional (+0x1D) is below the new one: its message, effect 0x0C for the
  duration with the Strength code (`:16b0`, PoR's 0x2BFCE) and removal on (`tpov_00e3:13f0`), then Strength is
  recalculated (section 12, `18d9(0)`). Else the "unaffected" message. PoR raised Strength itself.
- **Reduce** `:213a`: the first target (the count above 0) that fails a saving throw of type 4 and carries Enlarge
  (0x0C) loses it (`tpov_00e3:010a`, which recalculates Strength, section 12) and the message shows.
- **Friends** `:21da`: 2d4 first, then the plain resolution with that strength and removal on (effect 0x0E), then the
  caster's Charisma is recalculated (`18d9(5)`: effect 0x0E's strength is added). PoR raised the target's Charisma
  itself.
- **Magic Missile** `:2221`: n = (casting level + 1) div 2 (PoR: level div 2); n d4 (the count to DS:6FB2) + n,
  element 8, the plain resolution.

## 10. Effect handlers

Curse's handler table (DS:6FC4 + 4·(id − 1), built by `tpov_0064:2ad8`) points the effects Enlarge 0x0C, Friends
0x0E, Strength 0x26 and 0x92, and 0x05, 0x10, 0x13, 0x18, 0x37, 0x5C, 0x7F, 0x8C at **empty routines** (enter and
return): the ability those effects raise is set by the recalculation (section 12), which the spell routines and the effect
removal run. PoR's handlers 0xF115 / 0xF231 rewrote Strength and Charisma there. Core: `EffectHandlers.CotabHandler`.

**Spiritual Hammer** (handler 0x17, `tpov_0064:0583`, PoR 0xF43B): the first item of type 0x14 with 0x31 = 0xF3 is
looked for; on removal it leaves the list (`tpov_00ed:159c`). Not removed, none there and fewer than 16 items
(+0x14C): a new item (type 0x14, 0x30 = 0x14, 0x31 = 0xF3, 0x32 = 1, power 0x17, **kind 0xA0**; PoR 0x89) is appended
(`:1690`, a copy) and Ready (`tpov_00af:1ed6`) runs on the new item with the current character's hands, slot and
class (the caster), then the message; last the holder's stats are recalculated (`tpov_00ed:0c20`). The program
readies the original it then frees, so the hammer in the list is never readied: an original bug, fixed (the hammer
in the list is readied when Ready allows it; `original-bugs.md`). `EffectHandlers.CotabHammerAsProgram` keeps the
program's way for the oracle; `Spiritual_hammer_is_readied_with_the_fix` checks both.

Curse's handlers of the effects the spells of section 14 add, where they differ from PoR's (read off DS:6FC4 after
`tpov_0064:2ad8`; confirmed on 50 cases called directly, `Low_handlers_match_DS_6FC4`):
- **Mirror Image 0x1C** (`tpov_0064:073f`, PoR 0xF61B): 1d(param ÷ 16 + 1) above 1 during a single-target spell
  (DS:6FB1 ≠ 0, DS:6FB7 = 0): the attack is nullified, the image-lost message, param − 1, at 0 the effect goes. The
  param holds the images in its high nibble (section 14), so the − 1 eats the level nibble first: an original bug, fixed (an
  image is − 0x10; the effect goes with the last image; `EffectHandlers.CotabMirrorAsProgram` keeps the program's way).
  The test for a spell lets every weapon hit through: a second original bug, fixed (s235) with Silver Blades' test, no
  spell or a spell at one target (`EffectHandlers.MirrorAsProgram` keeps the program's way).
- **Animated 0x20** (`tpov_0064:089e`, PoR 0xF776): as PoR's, but the sweep level +0xDD = fighter level + old fighter
  level × `tpov_00fe:13d1`(creature).
- Sleep 0x35 and Hold 0x34 run `tpov_0064:0071` (PoR's 0xFF9A, the same code); Strength 0x26 / 0x92 are empty (above);
  0x28 is handler 40 (`cotab-fight.md` "The clouds"); Remove Curse's 0x24 is `:0b6f` (PoR's 36, the same code).

**The whole table** (read s106 off DS:6FC4 after `tpov_0064:2ad8` and `tpov_00c2:658f` under emulation; each entry is an overlay stub whose
INT 3Fh word gives the routine; "PoR partner" is the routine `cotab-routine-ledger.md` pairs with it, and its
"effect handler n" the PoR ids that run that partner). **Curse does not number its effects as PoR does**: an id whose
routine is new, or whose partner is PoR's handler of another id, runs something else than Core's PoR handler of the
same number. The column "Core" says what Core runs: Curse's own port (`EffectHandlers.Cotab.cs`, `CotabHigh.cs`,
`CotabTable.cs`), the empty routine, or Core's PoR handler of the same number where Curse runs that same code. Every
id is matched under emulation: `tools/scripts/cotab_handler_oracle.py` calls each handler through `tpov_00e3:00c7` on
three made-up creatures (current character, carrier, another; each combat record's other creature set) on an open
combat map, with the cells DS:6FAC–6FC2 random, and `CotabHandlerTableTests` replays every case (cases where the
program reads or writes through a nil record or creature, i.e. low memory, are not compared): 147 ids, 2,412 cases
(s112), among them 36 more per special and 0x57 in a fight (s110) and 36 outside one (s112; below). **The eight ids `tpov_0064:2ad8` leaves alone** (0x53, 0x56,
0x58, 0x5A, 0x7E, 0x80, 0x83, 0x84) are not empty: the dispatcher `tpov_00e3:00c7` calls DS:6FC0 + 4·id, and those
entries (DS:710C, 7118, 7120, 7128, 71B8, 71C0, 71CC, 71D0) are the procedure variables the spell table builder
`tpov_00c2:658f` sets at start-up (section 8): the monsters' specials, "The specials" below. (Read s106 after the handler
builder alone, they looked unset; corrected s110.)

**Every case runs under emulation** (s110; before, 13 ids had cases that never returned): the effect message
`tpov_00ed:218a` (in a fight the creature's flash: START's blits and Delay), START's Delay (`083f:029c`, a calibrated
busy loop that never ends on the emulator) and the downed flash's blit `root:2c23` (in the map removal
`tpov_0121:0e6f`) are trapped: display only. A divide error is kept as such (0x8D, the original bug below: the game
stops with runtime error 200; Core's fix is checked on those cases); a handler that reads a nil record and then follows
a pointer found in low memory is kept as a nil read; the slot pointers DS:6D4F are cleared before each case, so a
hold's param past the case's creatures reads nil, not an earlier case's pointer; 0x93 (an item handler) given an effect
record calls an id read past the record, beyond DS:6FC4's 147 entries: kept as undefined. One Core difference the newly
finished cases showed: Curse's non-weapon damage `tpov_00e3:1fba` takes a spell being cast from **the damaged
creature's** memorised spells (`tpov_00ed:1520` on its own record), where PoR's START 0x202B took it from the current
character; `EffectHandlers.NonWeaponDamage` does so on Curse (the program's rule, not a fix).

| Id | Curse routine | PoR partner | Curse runs | Core |
|---|---|---|---|---|
| 0x01 | `tpov_0064:0096` | 0xED68 | PoR's 1 (SAME) | PoR's port of n |
| 0x02 | `tpov_0064:00a6` | 0xED78 | PoR's 2 (SAME) | PoR's port of n |
| 0x03 | `tpov_0064:00dc` | — | new in Curse | Curse's port |
| 0x04 | `tpov_0064:015f` | — | new in Curse | Curse's port |
| 0x05 | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) | empty |
| 0x06 | `tpov_0064:017a` | 0xEE1E | PoR's 6 (CHANGED-layout) | PoR's port of n |
| 0x07 | `tpov_0064:01df` | — | new in Curse | Curse's port |
| 0x08 | `tpov_0064:0224` | 0xEFD2 | PoR's 8 (CHANGED-layout) | PoR's port of n |
| 0x09 | `tpov_0064:0259` | 0xF007 | PoR's 9 (CHANGED-layout) | PoR's port of n |
| 0x0A | `tpov_0064:028e` | 0xF03C | PoR's 10 (SAME) | PoR's port of n |
| 0x0B | `tpov_0064:02ad` | 0xF05B | PoR's 11 (CHANGED-layout) | PoR's port of n |
| 0x0C | `tpov_0064:0367` | 0xF231 | empty (enter and return; PoR's 14 cut to 4 instructions) | empty |
| 0x0D | `tpov_0064:0379` | — | new in Curse | Curse's port |
| 0x0E | `tpov_0064:03b5` | 0xFFB0 | empty (enter and return) | empty |
| 0x0F | `tpov_0064:03bc` | 0xF246 | PoR's 15 (CHANGED-layout) | PoR's port of n |
| 0x10 | `tpov_0064:0418` | 0xF2A2 | empty (enter and return) | empty |
| 0x11 | `tpov_0064:041f` | 0xF2A9 | PoR's 17 (CHANGED-layout) | PoR's port of n |
| 0x12 | `tpov_0064:044a` | 0xF2D4 | PoR's 18 (CHANGED-logic; the diff against PoR's routine is not itemised, the port is Curse's own and oracle-matched) | Curse's port |
| 0x13 | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) | empty |
| 0x14 | `tpov_0064:0480` | 0xF33F | PoR's 20 (CHANGED-logic) | Curse's port |
| 0x15 | `tpov_0064:04b1` | 0xF36A | PoR's 21 (CHANGED-layout) | PoR's port of n |
| 0x16 | `tpov_0064:0517` | 0xF3D0 | PoR's 22 (CHANGED-minor) | PoR's port of n |
| 0x17 | `tpov_0064:0583` | 0xF43B | PoR's 23 (CHANGED-minor) | Curse's port |
| 0x18 | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) | empty |
| 0x19 | `tpov_0064:06c6` | 0xF573 | PoR's 25 (CHANGED-logic) | Curse's port |
| 0x1A | `tpov_0064:06fb` | 0xF5A2 | PoR's 26 (CHANGED-logic; the diff against PoR's routine is not itemised, the port is Curse's own and oracle-matched) | Curse's port |
| 0x1B | `tpov_0064:0071` | 0xFF9A | PoR's routine of id(s) 31, 51, 52, 53, not of 27 (SAME) | Curse's port |
| 0x1C | `tpov_0064:073f` | 0xF61B | PoR's 28 (CHANGED-minor) | Curse's port |
| 0x1D | `tpov_0064:07c0` | 0xF698 | PoR's 29 (SAME) | PoR's port of n |
| 0x1E | `tpov_0064:07e8` | 0xF6C0 | PoR's 30 (CHANGED-layout) | PoR's port of n |
| 0x1F | `tpov_0064:0071` | 0xFF9A | PoR's 31 (SAME) | PoR's port of n |
| 0x20 | `tpov_0064:089e` | 0xF776 | PoR's 32 (CHANGED-logic) | Curse's port |
| 0x21 | `tpov_0064:0951` | 0xF807 | PoR's 33 (CHANGED-layout) | PoR's port of n |
| 0x22 | `tpov_0064:0974` | 0xF82A | PoR's 34 (SAME) | PoR's port of n |
| 0x23 | `tpov_0064:09d9` | — | new in Curse | Curse's port |
| 0x24 | `tpov_0064:0b6f` | 0xF870 | PoR's 36 (SAME) | PoR's port of n |
| 0x25 | `tpov_0064:0b80` | 0xF881 | PoR's 37 (CHANGED-logic) | Curse's port |
| 0x26 | `tpov_0064:0367` | 0xF231 | empty (enter and return; PoR's 14 cut to 4 instructions) | empty |
| 0x27 | `tpov_0064:0ba5` | 0xF8A6 | PoR's 39 (CHANGED-layout) | PoR's port of n |
| 0x28 | `tpov_0064:0c1d` | 0xF91E | PoR's 40 (CHANGED-constants) | Curse's port |
| 0x29 | `tpov_0064:0fe0` | 0xFCE1 | PoR's 41 (CHANGED-layout) | PoR's port of n |
| 0x2A | `tpov_0064:101b` | 0xFD1C | PoR's 42 (SAME) | PoR's port of n |
| 0x2B | `tpov_0064:1038` | 0xFD39 | PoR's 43 (CHANGED-layout) | PoR's port of n |
| 0x2C | `tpov_0064:10c2` | 0xFDC3 | PoR's 44 (CHANGED-layout) | PoR's port of n |
| 0x2D | `tpov_0064:0224` | 0xEFD2 | PoR's 45 (CHANGED-layout) | PoR's port of n |
| 0x2E | `tpov_0064:0259` | 0xF007 | PoR's 46 (CHANGED-layout) | PoR's port of n |
| 0x2F | `tpov_0064:1153` | 0xFE54 | PoR's 47 (CHANGED-logic) | Curse's port |
| 0x30 | `tpov_0064:11a2` | 0xFED1 | PoR's 48 (CHANGED-logic; the diff against PoR's routine is not itemised, the port is Curse's own and oracle-matched) | Curse's port |
| 0x31 | `tpov_0064:11c9` | 0xFF0D | PoR's 49 (CHANGED-layout) | Curse's port |
| 0x32 | `tpov_0064:1212` | — | new in Curse | Curse's port |
| 0x33 | `tpov_0064:0071` | 0xFF9A | PoR's 51 (SAME) | PoR's port of n |
| 0x34 | `tpov_0064:0071` | 0xFF9A | PoR's 52 (SAME) | PoR's port of n |
| 0x35 | `tpov_0064:0071` | 0xFF9A | PoR's 53 (SAME) | PoR's port of n |
| 0x36 | `tpov_0064:1243` | — | new in Curse | Curse's port |
| 0x37 | `tpov_0064:1274` | 0xFFB7 | empty (enter and return) | empty |
| 0x38 | `tpov_0064:127b` | 0xFFBE | PoR's 56 (SAME) | PoR's port of n |
| 0x39 | `tpov_008d:4032` | — | new in Curse | Curse's port |
| 0x3A | `tpov_0064:129a` | 0x100AD | PoR's 58 (CHANGED-layout) | PoR's port of n |
| 0x3B | `tpov_0064:12ba` | 0x100CD | PoR's 59 (SAME) | PoR's port of n |
| 0x3C | `tpov_0064:12d8` | 0x119E3 | PoR's routine of id(s) 123, not of 60 (CHANGED-logic) | Curse's port |
| 0x3D | `tpov_0064:132b` | 0x100EB | PoR's 61 (CHANGED-layout) | PoR's port of n |
| 0x3E | `tpov_0064:1386` | 0x10146 | PoR's 62 (CHANGED-layout) | PoR's port of n |
| 0x3F | `tpov_0064:13ca` | — | new in Curse | Curse's port |
| 0x40 | `tpov_0064:1520` | 0x102B8 | PoR's 64 (CHANGED-layout) | PoR's port of n |
| 0x41 | `tpov_0064:1534` | 0x102CC | PoR's 65 (CHANGED-layout) | PoR's port of n |
| 0x42 | `tpov_0064:1548` | 0x102E0 | PoR's 66 (CHANGED-layout) | PoR's port of n |
| 0x43 | `tpov_0064:155c` | 0x102F4 | PoR's 67 (CHANGED-layout) | PoR's port of n |
| 0x44 | `tpov_0064:1595` | — | new in Curse | Curse's port |
| 0x45 | `tpov_0064:1636` | 0x10316 | PoR's routine of id(s) 68, not of 69 (CHANGED-logic; the diff against PoR's routine is not itemised, the port is Curse's own and oracle-matched) | Curse's port |
| 0x46 | `tpov_0064:1671` | 0x10366 | PoR's 70 (CHANGED-layout) | PoR's port of n |
| 0x47 | `tpov_0064:1685` | 0x1037A | PoR's 71 (SAME) | PoR's port of n |
| 0x48 | `tpov_0064:1696` | 0x1038B | PoR's 72 (SAME) | PoR's port of n |
| 0x49 | `tpov_0064:16d2` | 0x111B1 | PoR's routine of id(s) 91, not of 73 (CHANGED-logic) | Curse's port |
| 0x4A | `tpov_0064:170e` | — | new in Curse | empty |
| 0x4B | `tpov_0064:171a` | — | new in Curse | Curse's port |
| 0x4C | `tpov_0064:1772` | 0xED96 | PoR's routine of id(s) 3, not of 76 (CHANGED-constants) | Curse's port |
| 0x4D | `tpov_0064:17b3` | — | new in Curse | Curse's port |
| 0x4E | `tpov_0064:18d9` | 0x10634 | PoR's 78 (CHANGED-layout) | PoR's port of n |
| 0x4F | `tpov_0064:1919` | 0x10674 | PoR's 79 (CHANGED-layout) | PoR's port of n |
| 0x50 | `tpov_0064:194c` | 0x106A7 | PoR's 80 (CHANGED-layout) | PoR's port of n |
| 0x51 | `tpov_0064:197f` | — | new in Curse | Curse's port |
| 0x52 | `tpov_0064:1990` | — | new in Curse | Curse's port |
| 0x53 | `tpov_00c2:585e` | 0x10908 | the stoning gaze: PoR's handler 83 with a pick (CHANGED-logic) | Curse's port |
| 0x54 | `tpov_0064:19e1` | 0x1101D | PoR's routine of id(s) 86, not of 84 (CHANGED-logic; the diff against PoR's routine is not itemised, the port is Curse's own and oracle-matched) | Curse's port |
| 0x55 | `tpov_0064:1a14` | 0x112A6 | PoR's routine of id(s) 96, not of 85 (CHANGED-logic) | Curse's port |
| 0x56 | `tpov_00c2:5bee` | — | new in Curse: the acid spit (the ledger pairs it with PoR's 84, wrongly) | Curse's port |
| 0x57 | `tpov_008d:42f2` | — | new in Curse: the rays | Curse's port |
| 0x58 | `tpov_00c2:5a5d` | 0x2A0F1 | the lightning breath: PoR's handler 88 on Curse's cells (CHANGED-logic) | Curse's port |
| 0x59 | `tpov_0064:1a55` | 0x110EB | PoR's 89 (SAME) | PoR's port of n |
| 0x5A | `tpov_00c2:5d24` | — | new in Curse: the acid breath (a cone) | Curse's port |
| 0x5B | `tpov_0064:1ab9` | — | new in Curse | Curse's port |
| 0x5C | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) | empty |
| 0x5D | `tpov_0064:1d98` | 0x111FD | PoR's 93 (SAME) | PoR's port of n |
| 0x5E | `tpov_0064:1db2` | 0x11217 | PoR's 94 (CHANGED-constants) | PoR's port of n |
| 0x5F | `tpov_0064:1e06` | 0x1126B | PoR's 95 (CHANGED-minor) | Curse's port |
| 0x60 | `tpov_008d:480c` | 0x10510 | PoR's routine of id(s) 76, not of 96 (CHANGED-logic) | Curse's port |
| 0x61 | `tpov_0064:1e42` | 0x112E5 | PoR's 97 (CHANGED-layout) | PoR's port of n |
| 0x62 | `tpov_0064:1eb8` | 0x1135B | PoR's 98 (CHANGED-layout) | PoR's port of n |
| 0x63 | `tpov_0064:1ee8` | 0x1138B | PoR's 99 (CHANGED-layout) | PoR's port of n |
| 0x64 | `tpov_0064:1f91` | 0x11434 | PoR's 100 (SAME) | PoR's port of n |
| 0x65 | `tpov_0064:1fcc` | 0x1146F | PoR's 101 (SAME) | PoR's port of n |
| 0x66 | `tpov_0064:201e` | 0x114C1 | PoR's 102 (CHANGED-layout) | PoR's port of n |
| 0x67 | `tpov_0064:205d` | — | new in Curse | Curse's port |
| 0x68 | `tpov_0064:20da` | 0x1155C | PoR's 104 (CHANGED-layout) | PoR's port of n |
| 0x69 | `tpov_0064:214f` | 0x115D1 | PoR's 105 (CHANGED-layout) | PoR's port of n |
| 0x6A | `tpov_0064:215d` | 0x115DF | PoR's 106 (CHANGED-layout) | PoR's port of n |
| 0x6B | `tpov_0064:216b` | 0x115ED | PoR's 107 (CHANGED-layout) | PoR's port of n |
| 0x6C | `tpov_0064:218f` | 0x11611 | PoR's 108 (CHANGED-layout) | PoR's port of n |
| 0x6D | `tpov_0064:21a4` | 0x11626 | PoR's 109 (CHANGED-layout) | PoR's port of n |
| 0x6E | `tpov_0064:21b2` | 0x11634 | PoR's 110 (CHANGED-layout) | PoR's port of n |
| 0x6F | `tpov_0064:21c9` | 0x1164B | PoR's 111 (CHANGED-layout) | PoR's port of n |
| 0x70 | `tpov_0064:21ea` | 0x1166C | PoR's 112 (CHANGED-layout) | PoR's port of n |
| 0x71 | `tpov_0064:2201` | 0x11683 | PoR's 113 (SAME) | PoR's port of n |
| 0x72 | `tpov_0064:2246` | 0x116C8 | PoR's 114 (SAME) | PoR's port of n |
| 0x73 | `tpov_0064:2260` | 0x116E2 | PoR's 115 (CHANGED-constants) | PoR's port of n |
| 0x74 | `tpov_0064:22bf` | 0x11741 | PoR's 116 (SAME) | PoR's port of n |
| 0x75 | `tpov_0064:22f9` | 0x1177B | PoR's 117 (CHANGED-layout) | PoR's port of n |
| 0x76 | `tpov_0064:233c` | 0x117BE | PoR's 118 (SAME) | PoR's port of n |
| 0x77 | `tpov_0064:2356` | 0x117D8 | PoR's 119 (CHANGED-layout) | PoR's port of n |
| 0x78 | `tpov_0064:23a2` | 0x11823 | PoR's 120 (CHANGED-layout) | PoR's port of n |
| 0x79 | `tpov_0064:23f6` | 0x11877 | PoR's 121 (CHANGED-minor) | PoR's port of n |
| 0x7A | `tpov_0064:2523` | — | new in Curse | Curse's port |
| 0x7B | `tpov_0064:259d` | 0x10FFF | PoR's routine of id(s) 85, not of 123 (CHANGED-logic) | Curse's port |
| 0x7C | `tpov_0064:25d0` | 0x11A3F | PoR's 124 (CHANGED-layout) | PoR's port of n |
| 0x7D | `tpov_0064:25f4` | 0x11A63 | PoR's 125 (CHANGED-layout) | PoR's port of n |
| 0x7E | `tpov_00c2:62a4` | — | new in Curse: the paralysing gaze (never lands, below) | Curse's port |
| 0x7F | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) | empty |
| 0x80 | `tpov_00c2:5f04` | — | new in Curse: the fire breath (a cone) | Curse's port |
| 0x81 | `tpov_0064:2623` | — | new in Curse | Curse's port |
| 0x82 | `tpov_0064:2643` | — | new in Curse | Curse's port |
| 0x83 | `tpov_00c2:6091` | — | new in Curse: the fire bite | Curse's port |
| 0x84 | `tpov_00c2:61b1` | — | new in Curse: the thrown lightning | Curse's port |
| 0x85 | `tpov_0064:2750` | — | new in Curse | Curse's port |
| 0x86 | `tpov_0064:277c` | — | new in Curse | Curse's port |
| 0x87 | `tpov_0064:27b5` | — | new in Curse | Curse's port |
| 0x88 | `tpov_0064:27cc` | — | new in Curse | Curse's port |
| 0x89 | `tpov_0064:27e0` | — | new in Curse | Curse's port |
| 0x8A | `tpov_0064:28d0` | 0x11DD5 | PoR's routine of id(s) 137, not of 138 (CHANGED-logic) | Curse's port |
| 0x8B | `tpov_008d:45c6` | 0x103CA | PoR's routine of id(s) 75, not of 139 (CHANGED-logic; the diff against PoR's routine is not itemised, the port is Curse's own and oracle-matched) | Curse's port |
| 0x8C | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) | empty |
| 0x8D | `tpov_0064:28ef` | — | new in Curse | Curse's port |
| 0x8E | `tpov_0064:2932` | — | new in Curse | Curse's port |
| 0x8F | `tpov_0064:2975` | — | new in Curse | Curse's port |
| 0x90 | `tpov_008d:46fc` | 0x16281 | PoR's routine of id(s) 74, not of 144 (CHANGED-logic) | Curse's port |
| 0x91 | `tpov_0064:2a19` | 0x11047 | PoR's routine of id(s) 87, not of 145 (CHANGED-logic; the diff against PoR's routine is not itemised, the port is Curse's own and oracle-matched) | Curse's port |
| 0x92 | `tpov_0064:2ad1` | 0x11DF6 | empty (enter and return) | empty |
| 0x93 | `tpov_0064:26d3` | 0x11B35 | PoR's routine of id(s) 128, 129, 130, 133, 134, 136, 138, 139, not of 147 (CHANGED-logic) | Curse's port |

**Ported** (`EffectHandlers.CotabHandler`, beyond the empty ones and Spiritual Hammer above): 4 (`:015f`), 20, 25, 37,
40, 47, 48, 50, 54 and 91 (earlier sessions); 0x1C and 0x20 for the spells below 65 (above). For the spells of ids 65
and up (`EffectHandlers.CotabHigh.cs`, also run by `cotab_spell_oracle.py`'s `highhandler` kind):
- **0x03** `:00dc` Sticks to Snakes: n = attacks +0x19C + +0x19D (a byte); below the record's param +3 the param drops
  by n, else the first effect 3 leaves; the message (`tpov_00ed:218a`, `:186f`); the creature's actions end
  (`tpov_00ed:27e4`). With a nil record the program reads 0000:0003 (the spell always passes the record, so unreachable; settled s151).
- **0x07** `:01df` Faerie Fire: AC +0x19A and rear AC +0x19B each + 2, or 0x3C from 0x3A on (unsigned).
- **0x1B** `:0071` Fumble: PoR's 0xFF9A (its 31 / 51–53), the actions end. Core ran nothing for PoR's 27.
- **0x44** `:1595` Feeblemind: current Intelligence and Wisdom 7, the message (row 10); in a fight cast allowed +1 = 0
  and a spell being cast (+0) lost: its message (row 12), the memorised copy removed (`tpov_00ed:1520`), +0 = 0.
- **0x45** `:1636` Invisibility to Animals (PoR's 68 routine; Core's PoR 69 would paralyse): a current character of
  type 0x13 without 0x18 has no target (DS:6FB5 = 1); type 0x13 attacks at − 4.
- **0x49** `:16d2` item power 95 (PoR's 91 routine): element bit 0x20 → `:0019(0)` (DS:6FAD, 6FAE = 0) and the message.
- **0x88** `:27cc` Entangle: combat record movement +6 = 0.
- **0x8E** `:2932` Fear, on removal only: an NPC byte 0xB3 → 0 with +0x198 = 0; turned +0x10 = 0.
- **0x69 / 0x6A** `:214f` / `:215d` → `:20ee` magic resistance: chance = percentage **+** 5 × (11 − casting level of
  DS:6FB1); PoR subtracts (`EffectHandlers.MagicResistance` on Curse). This applies to every Curse creature with them.

The rest of the table (`EffectHandlers.CotabTable.cs`). The messages go through `tpov_00ed:1788`(creature, text, row,
pause) (PoR's START 0x16EC; Core's `EffectEvent.HandlerLine`) or `:218a` + `:186f` (the effect message); each text is
a key of Curse's catalog (`EffectTexts.CotabAll`, `CotabTextCatalog`), never the text. "Other" is the carrier's combat
record +0x0A, which the handler copies to DS:6FBD.
- **0x0D** `:0379` suffocation: param 0 → dies (`tpov_00e3:0014`, status 6, its text), else param − 1.
- **0x12** `:044a` / **0x1A** `:06fb` (PoR's 18 / 26 compared names in a list): the other's +0x14B bit 1 / bit 2 →
  attack + 1.
- **0x23** `:09d9` Confusion, at each turn its carrier has cast nothing (class 21): 1d100. 1–10: the first 0x23 leaves,
  turned +0x10 = 1, AI +0x198 = 1, an NPC byte below 0x80 → 0xB3, other = nil, Fear 0x8E for 10 minutes (param 0,
  removal call, a save negates, not saved) with its flee text (CS:09AB). 11–60: its text (CS:09B5) and the actions end (`:0071`).
  61–80: 0x89 for 1 minute, param = the hostile byte +0x197 (its text CS:09C1), then 0x89's handler with a nil record.
  81–100: its text (CS:09CE). Last a saving throw (type 4, − 2): saved, the first 0x23 leaves.
- **0x31** `:11c9` Prayer (PoR 49): the carrier's side (param bit 4 = hostile) gets `:0087` (save + 1, attack + 1:
  PoR's 35 routine, which is not in Curse's table; Curse's 0x23 is Confusion), the other side − 1 each.
- **0x39** `tpov_008d:4032` engulf (class 2; Core had run 0x3A's `:129a` here) and **0x60** `:480c` hug (PoR's 76
  routine): 0x39 when both phase-1 attacks hit (DS:6FBA = 2) and the other is in play without 0x3A and 0x0D; 0x60 on an
  attack roll above 17 (signed), other copied to DS:6FBD, nothing else tested. The text with the other's name (row
  12, pause); on the other 0x3A (minutes 0, param its combat slot `tpov_0121:0caa`, no removal call) and 0x3A's
  handler with a nil record; for 0x39 also 0x0D (param 2d4); on the carrier 0x8B / 0x90 (param the slot, removal
  call).
- **0x8B** `tpov_008d:45c6` / **0x90** `:46fc` the holds (PoR's 75 / 74 routines changed): the victim is the creature
  of combat slot param. Not removed and both in play: two (0x8B) / one (0x90) 2d8 attacks in phase 1 (+0x19C, +0x19D =
  0, +0x19E = 2, +0x1A0 = 8) through the attack `tpov_008d:19db` without the defender turning, the actions end; a
  victim now out of play: the carrier's first 0x8B / 0x90 leaves and the victim's 0x3A (and for 0x8B 0x0D). Removed,
  or either out of play: the victim's 0x3A (and 0x0D) leave, and when not the removal call the record goes too (byte
  4 cleared first). Dimension Door relies on this removal freeing the victim.
- **0x3C** `:12d8` (PoR's 123 routine): the attacker's weapon (`:0f77`: the ammunition when there is one, else the
  readied weapon +0x151) missing or plus 0 → no damage; plus below 3 (signed) → halved.
- **0x3F** `:13ca` Minor Globe (classes 6 and 9): a spell being cast (DS:6FB1 ≠ 0) whose level (DS:37DD + 16·id) is
  below 4 (signed) → `:0019(0)`. Ids past 100 read other data in the program (unreachable: spell ids stop below 100; settled s151, Core: level 0).
- **0x4A** `:170e` empty. **0x4B** `:171a`: against a creature of type 3: damage = 3 × 1d12 + 4 + Strength damage bonus
  (`tpov_00ed:13ba`, before the die), attack + 2. **0x4C** `:1772` (PoR's 3 routine): against type 8 attack + 3, damage
  + 3.
- **0x4D** `:17b3` and **0x89** `:27e0` berserk. Not removed: AI 1, the NPC byte → 0xB3 when below 0x80 or 0xB3, else
  0xB2; other = the second creature of the list `tpov_011c:08d8` around the carrier (range and cone 0xFF; the carrier
  is first; DS:6EB4) and hostile = its hostile XOR 1; 0x4D only in a fight, and it also clears cast allowed +1 and
  shows its text (CS:17A6). Removed: an NPC byte 0xB3 → 0; hostile = 0 (0x4D) or the record's param (0x89).
- **0x51** `:197f`: damage halved. **0x52** `:1990`: fire or cold → a saving throw (type 4); saved against a spell
  whose save byte (+8) is set → nothing, else halved. **0x54** `:19e1` (PoR's 86 routine): electricity → nothing of it,
  and HP + 8 (a byte, no cap); the 1d8 it rolls just before is not used. An original bug, fixed (decided s108,
  `original-bugs.md`): HP + the 1d8, at most max HP (`EffectHandlers.CotabElectricityAsProgram` keeps the program's
  way for the oracle). **0x55** `:1a14` (PoR's 96 routine):
  the attacker's weapon of base byte 7 = 1 → damage 1.
- **0x57** `tpov_008d:42f2` (new): the rays, under "The specials" below.
- **0x5F** `:1e06` (PoR 95): record byte 4 cleared, a creature in play falls dead (status 6).
- **0x67** `:205d`: the other without 0x14, 0x36 and 0x3D → damage + 1d6. **0x7A** `:2523`: the other fails a saving
  throw (type 0) → 0x34 (minutes 0, param 255, no removal call) and its text (CS:2516). **0x7B** `:259d` (PoR's 85
  routine): DS:6FAF = 10, 2d8 (count to DS:6FB2) damage to the other through `tpov_00e3:1fba` (not saved).
- **0x81** `:2623`: an effect being added or magic damage (DS:6FAF bit 3) → nothing of it. **0x82** `:2643`: the
  current character's ammunition (`tpov_00ed:306c`) of type 0x1C with +0x31 = 0x87 → the carrier is gone (status 8,
  out of play, HP 0, the drop list, class 0x0D, the map) with no message. **0x85** `:2750`: 0x8E, 0x1D and 0x44 do not
  take, nor damage of bit 0x40. **0x86** `:277c`: against a creature with +0x14B bit 3: damage + the signed byte
  +0x10D. **0x87** `:27b5`: electricity → nothing of it.
- **0x8A** `:28d0` (PoR's 137 routine changed): Invisibility 0x19 (255 minutes, param 255, no removal call), whether
  removed or not.
- **0x8D** `:28ef`: on removal +0x191 = (level +0x10C + old level +0x114 × second class active `tpov_00fe:13d1` − 1)
  div 5 + 1, in 16 bits. The division is `cwd` / `div` (unsigned): a sum below 0 (both levels 0) overflows it and the
  program stops with a divide error, an original bug, fixed (the signed quotient: +0x191 = 1 for − 1 .. − 4;
  `original-bugs.md`). The oracle keeps the cases that hit it as divide errors and the test checks the fix on them.
- **0x8F** `:2975` Fire Shield, on its carrier hit (class 5): the attacker (DS:6520) within 1 square
  (`tpov_00ed:2708` < 2) takes twice the pending damage as magic (DS:6FAF = 8): its text (CS:2969) (row 10, pause), then
  `tpov_00e3:1fba` (no reduction, not saved); DS:6FAE and 6FAF are put back.
- **0x91** `:2a19` Dispel Evil (class 2: the carrier is the attacker, DS:6520): the one hit with +0x14B bit 0 that fails
  a saving throw (type 4): its text (CS:29F8) and gone (`tpov_00e3:0014`, status 8), effects 4 and 0x91 leave the
  attacker; otherwise its other text (CS:2A05) (row 10, pause).
- **0x93** `:26d3`, an item's power (PoR's 128–139 routine): not removed → the item's effect +0x3D added (minutes 0,
  param 255, removal call) and outside a fight its handler run; removed → that effect leaves.

**The specials** (s110; class 14, the monster's turn, and 0x57 class 3 too; `EffectHandlers.CotabSpecials.cs`;
matched under emulation on 48 cases each, the carrier being the current character DS:6520 as on its turn). They pick
through DS:72BA entry 0 (spell, ai 1, var done DS:7760): in a fight the fight's pick `tpov_008d:2231` (set with
DS:4FD3 = 5 by `tpov_0057:0100`; outside, the camp's `tpov_00c2:114d`, below), Core's
`FightSpells.PickAuto` for the current character: the targets DS:744E / 744F, the aim DS:7573 / 7574. Texts are Pascal
strings in their unit (`EffectTexts.CotabGazes` … with their GAME.OVR offsets in `CotabTextCatalog`); "row 10, pause"
is `tpov_00ed:1788`; a flight is `tpov_00ed:1a59`(cell) + `:1aa4`(from, to, frames, delay); "dies with" is
`tpov_00e3:0014` (row 10, no pause, then the drop); damage is `tpov_00e3:1fba`; the max HP is +0x78.
- **0x53** `tpov_00c2:585e`, the stoning gaze (PoR's handler 83 with a pick): the combat record's other creature
  cleared; the pick (spell 0x41); with an other creature then: DS:6FBD = it, `CotabGazes` (row 10, no pause), the flight
  (cell 0x12, 4 frames, 45 ms); a gazer with 0x7F has the gaze reflected by the target's first readied item with 0x76
  at +0x2F / 0x30 / 0x31 (`CotabReflects` on the target, row 12, no pause; the flight back; the gazer is the victim);
  the victim saves (type 1) or dies with `CotabStoned` (status 7).
- **0x56** `:5bee`, the acid spit: the pick (0x41); DS:6FBD = the other creature; 1d100; within 6 squares
  (`tpov_00ed:2708` < 7): a roll below 31 → `CotabSpitsAcid` (row 10, pause), the flight (cell 0x17, 1 frame, 30 ms), a save
  (type 3), the spitter's max HP as damage, halved when saved; else `CotabSpitsAndMisses`. **0x83** `:6091`, the fire
  bite: the pick (0x41), DS:6FBD, 1d100; below 51 and adjacent (distance below 2): DS:6FAF = 1, the actions end
  (DS:7760), `CotabBitesFire`, the same flight, a save (type 3), 7 damage halved when saved.
- **0x58** `:5a5d`, the lightning breath (PoR's 88): not when the round counter DS:75A7 is not 0 and 1d100 ≤ 50.
  DS:6FAF = 0x24; `CotabBreathes` (row 10, pause); the pick (0x33); the aim becomes the breather's square + the sign of
  (aim − square) per axis, one more where that is + 1 (`tpov_011c:0005`); the breather's invisibility goes
  (`tpov_00e3:1573`); the flight (cell 0x13, 4 frames, 50 ms); Curse's bolt hit `:3986` on the aim and the bolt
  `:3a44` (length 10, no bonus), save type 3, damage the max HP; the record's byte 3 above 0xFD counts down, else the
  record goes; the actions end.
- **0x5A** `:5d24` (acid, element 0x30) and **0x80** `:5f04` (fire, 0x21), the cone breaths: (acid) DS:7760 = 0; in
  the first round (DS:75A7 = 0) the record's byte 3 = 3; byte 3 not 0: DS:6FAF = the element; the pick (0x3D); picked:
  the cone `:17cf` from the breather's square to the aim, acid width 1 length 6, fire width 3 length 9 (Core's
  `CotabCone` with that origin); acid only: a listed target not on the side the breather fights (`tpov_00ed:2564`)
  cancels it. Picked and listed: `CotabBreathesAcid` / `CotabBreathesFire` (row 10, pause), the flight (cell 0x12, 1 frame,
  30 ms) to the first target, each target saves (type 3) and takes the max HP, halved when saved; byte 3 − 1; the
  actions end.
- **0x84** `:61b1`, the thrown lightning, while DS:75A7 is below 4: `CotabThrowsLightning` (row 10, pause), the pick
  (0x33), the thrower's invisibility goes, the flight (cell 0x13, 4 frames, 50 ms) to the aim (not moved), the bolt
  hit (save type 4, 16d6 with the count to DS:6FB2) and the bolt (length 10, no bonus, save type 4, another 16d6); the
  actions end.
- **0x7E** `:62a4`, the paralysing gaze: the other creature cleared; the pick (spell **0x24**); with an other creature:
  `CotabGazes` (row 10, no pause), the gaze flight, a save (type 1); failed: Hold 0x34 for 60 minutes (param 255, no
  removal call; `tpov_00e3:13f0`, no immunity test) and `CotabIsParalyzed` (row 10, no pause). Spell 0x24's entry is not
  offensive (+0x0E = 0, area 8), so Curse's AI aim `tpov_008d:201c` takes the gazer itself and sets no other
  creature: **the gaze never lands** (all 48 cases: nothing). An original bug, fixed (decided s111,
  `original-bugs.md`): the pick uses spell 0x41, as the stoning gaze; `FightSpells.CotabAsProgram` keeps 0x24 for the
  oracle (`Paralysing_gaze_finds_a_target_with_the_fix`).
- **0x57** `tpov_008d:42f2`, the rays: the combat record's other creature cleared; the search (`:41c1`(1): `:3e44`
  range 0xFF, not relaxed, a new target; its sight walk `tpov_011c:03f1` only writes 0x57's done byte, which no ray
  reads and the cast overwrites). Up to four rounds: the other creature and its distance (a byte; read before the nil
  test, through nil when there is none); one round used; with an other creature the first of these not yet done:
  distance ≤ 2 `CotabDisintegrateRay` (row 10, pause), the flight (cell 0x12, 1 frame, 30 ms; `:4159`), a save
  (type 3), failed: dies with `CotabDisintegrated` (status 8); ≤ 3 the stone ray (cell 0x17, type 1, `CotabRayStoned`, 7);
  ≤ 4 the death ray (cell 0x12, type 0, `CotabRayKilled`, 6); ≤ 5 `CotabWoundsYou` (cell 0x12), 2d8 (count to DS:6FB2) + 1
  damage, no save; then the casts `tpov_00c2:12e1`(spell, ai 1, announce 1) by the current character, spell 0x54,
  then 0x37, then 0x15 (Core's `FightSpells.CastNow` with `PickAuto`). After each ray (not a cast) the search again
  (`:41c1`(0): the target kept while it is an enemy in play that may be chosen). The rounds end early when no other
  creature is left. Its casts' cone (Fear 0x54) reads the cone's range word (section 15 step 3, the flight's dead frame): the oracle gives it
  0xFFFF as Core walks.

**The specials outside a fight** (s112; the way in corrected s125). Curse's item handler `tpov_00af:1b04` on an
item whose kind byte +0x3E is 0x80 (kind AND 0x7F = 0) sets **DS:759C = 1** and calls `tpov_00e3:00c7` with the kind
byte as the id. With DS:759C set `:00c7` does not take the table's entry for that id: it calls DS:720C, the table's
entry 0x93 = `tpov_0064:26d3`, the item power (also `cotab-shops.md`, `cotab-fight.md`). That routine clears DS:759C
and, readied: adds the item's effect +0x3D (`tpov_00e3:13f0`(1, 0xFF, 0, id)) and, outside a fight (DS:4FD3 ≠ 5), calls
the handler of that id once with a nil record (`:00c7`(0, nil, creature, id)); unreadied: removes the effect
(`tpov_00e3:010a`). So an item never runs handler 0x80: s112 read the id argument of the trapped call
(`cotab_items_oracle.py` kind "handler" logs it: 0x80) as the handler run, and s113's "MOGION's item breathes fire"
with its fix (run 0x93) was the program's own behaviour all along (the entry is out of `original-bugs.md`; the engine
is unchanged: `CotabItemHandler.Run` runs 0x93, its `asProgram` only passes the call's id argument for the oracle's
log). The shipped items of kind byte 0x80 (scanned s125: all 390 records of `ITEM1`–`6.DAX` and `MON1`–`6ITM.DAX`):
eight, with the effects +0x3D 0x06 and 0x4C (`ITEM2` block 3), 0x4D (`ITEM4` block 35), 0x4B (`ITEM5` block 50),
0x4D, 0x4A and 0x38 (`ITEM6` blocks 64, 65) and 0x59 (MOGION's, `MON3ITM` block 24, the second item; it reaches the
party as loot, s114 below). None is a special's id (0x53, 0x56, 0x57, 0x58, 0x5A, 0x7E, 0x80, 0x83, 0x84), so **no
shipped data runs a special outside a fight**, in the program or in the engine. What follows is what each would do
there (read and run under emulation with made-up calls). Every other way
in (a removal with byte 4 set, an item power 0x93's +0x3D) needs data the game does not ship (section 10 "Who sets the
removal flag"). Outside a fight (DS:4FD3 ≠ 5) DS:72BA entry 0 is the camp's pick **`tpov_00c2:114d`**(spell, ai, var
done), PoR's 0x27AA9 on Curse's cells (the ai argument unused): DS:756F (the remembered target) defaults to DS:6520;
DS:744E = 1, DS:744F = DS:6520, done := 1; by the target mode DS:37E3 + 16·spell: 1 so; 2 the redraw `tpov_00ed:2a29`
(DS:759A = 1) and the member pick `tpov_00ed:2e23`(DS:756F, 1, prompt), given up: list and DS:756F nil, done := 0; 4
the list from DS:6524 along +0x189 (entry 1 on, the caster overwritten); others done := 0 with the list left as the
caster. Core: `CampCast.PickFor` (the camp's `Pick` and the specials share it). The specials' spells 0x41, 0x33 and
0x3D are mode 0, 0x24 mode 4, so nothing is picked and neither the aim DS:7573 / 7574 nor the combat record's other
creature is touched:
- the gazes 0x53 / 0x7E clear the other creature and do nothing more (0x7E's mode-4 pick lists every creature);
- the cone breaths 0x5A / 0x80 set byte 3 to 3 in the first round (DS:75A7 = 0, as the last fight left it) and
  DS:6FAF to the element, then stop (acid also DS:7760 = 0);
- the spit 0x56 and the bite 0x83 read the other creature their record still holds and its distance, and the
  lightning breath 0x58 and the thrown lightning 0x84 fire at the aim the last fight left;
- the rays 0x57 search and measure, and their casts would take `:12e1`'s camp branch: 0x54, 0x37 and 0x15 are combat
  only (mode 0), so each asks the two lines and the yes/no of the current character (Y removes its memorised copy),
  then the miscast test, no cast (`CampCast.RunFor`).

**No arena outside a fight** (s114). The fight's end `tpov_0057:004b` frees the arena (FreeMem 0x4E9) and sets DS:6EAC /
6EAE to nil; only the next fight's start `tpov_005d:1030` allocates it again (no other write; before the first fight
the pointer is the zeroed data segment's nil). What stays is the slot table DS:66BD (+0 x, +1 y, +3 size; count
DS:66C0) and its creatures DS:6D4F as the last fight left them (monster records freed by the same routine's lists
DS:7575 / 7579). So outside a fight: the distance `tpov_00ed:2708` writes 0000:0006 (1, then 0) and its flood
`tpov_011c:08d8` walks the sight lines over 0000:0000 (the interrupt table and the BIOS data as terrain) from the stale
slots; the flight `tpov_00ed:1aa4`, the bolt (the grid through `tpov_0121:0505`) and the target search
`tpov_008d:3e44` read it too. Machine data: an original bug, **fixed** (`original-bugs.md`): each special stops at
its first arena read with what came before done:
- the spit 0x56 and the bite 0x83: the pick, DS:6FBD, the 1d100 roll, then (an other creature held) the distance:
  stop (the bite's missed roll stops it before the distance anyway);
- 0x58: the round test, DS:6FAF = 0x24, "breathes", the pick, the aim moved from the stale slot's square (Core keeps
  no slots outside a fight; the moved aim is overwritten by the next fight's pick before it is read), the
  invisibility removed, then the flight: stop (no bolt, byte 3 not counted, the actions not ended);
- 0x84: the round test, "throws lightning", the pick, the invisibility removed, then the flight: stop;
- 0x57: the other creature cleared, then the search: stop (no other creature, so the rounds end and the casts are
  never reached);
- the gazes and the cone breaths never reach the arena outside a fight (the mode-0 pick lists no one, done = 0).
The flight reads the arena (+2 / +3, the view's corner, and the redraw `tpov_0121:09dd`) whenever its path is longer
than two steps (read from the code: the oracle traps the flight, so its cases show the bolt's reads instead); the
bolt then reads it through the grid lookup `tpov_0121:0505` for every cell on the map. An aim off the map (the round
counter's case below) gives a bolt that reads no cell, but its flight there is longer than two steps.
Confirmed under emulation (s114): the handler oracle's camp cases run with DS:6EAC = nil and the low-memory watch
widened to 0..0x4FF (the arena is 0x4E9 bytes): of the 36 camp cases each, 0x56 36 and 0x57 36 read low memory, 0x83
15 (the other 21 missed the roll), 0x58 23 (the other 13 failed the round test), 0x84 21 (the other 15: 14 with the round
counter 4 or more, and one whose aim lies off the map, so the bolt reads no cell; its six-step flight, trapped by the
oracle, reads the arena in the program); the gazes' and the cones' 36 each never
read it and still match. The fight cases are unchanged. Core: `EffectHandlers.CotabArenaNil`;
`Specials_outside_a_fight_stop_at_the_nil_arena_with_the_fix` (the nil-read and short-flight cases, nothing changed).
Core reaches the camp's spells through `EffectHandlers.CampSpells` (set by `CampCast`) and the answers through
`EffectHandlers.CampHooks`. The Client (s114) gives the Items page's handler engine on Curse both: the camp's engine
(`CampContextFor`), whose `CampHooks` are the camp cast's answers (`CampScreens.CastHooks`: the two lines at rows 19 / 20
and the yes/no, the member pick, START 0x2383's clear). Where those lines fall over the Items page is not compared
with DOSBox-X and cannot be on shipped data: no shipped item's effect is the rays' 0x57 (the scan above), and the
rays stop at the nil arena before their casts (the fix above), so the yes/no is reached by a made-up call only
(the branch itself is matched under emulation, `Every_handler_of_DS_6FC4_matches_the_program`).
**MOGION's item as loot** (s114, read from the scripts): MOGION (MON3CHA block 24) is loaded only in ECL3 block 18
(`LOADMON #24, #1` at 0x974F with 5 × monster 25 and 6 × monster 17, `COMBAT` at 0x975D, after the altar scene);
that block never sets $7EE3 (only ECL4 blocks 34, 35 and 37 do), so on a win in which she is killed every item she
carries, this one too, goes to the treasure list with its readied byte cleared (`cotab-after-combat.md` section 4) and the
loot menu offers it. **Played s125** on both sides (DOSBox-X EGA and the Client, a test save jumping to the script's own
$9741 with the three monsters' hit points 1, spells cleared and THAC0 0 on a test copy; every member on Quick): the
party wins (3475 experience each on both sides), Take lists 23 items, the six cultists' and then MOGION's five in
reverse record order (Plate Mail, Shield, Mace, Cloak, Ioun Stone Incandescent Blue: the head insertion), the summary
and both list pages 0 pixels apart; in the Client the Cloak goes to the current member unreadied and Ready adds the
effect with no fire breath (the s113 fix). The rig: `cotab-after-combat.md` section 8. Confirmed under emulation: 36 camp cases per special and 0x57 (324; ten 0x58 cases read
through a nil record), the aim and round counter given, compared with the list DS:744E / 744F, DS:756F and the yes/no
count besides the usual state (`cotab_handler_oracle.py`, `Every_handler_of_DS_6FC4_matches_the_program`).

**Tried in the Client** (s112, Xvfb, a fresh import, test saves with CLRMON / LOADMON / COMBAT on the monsters' disks): the rays (disintegrate, stone with a save made, death with the killed line, the wounds line and its damage), the hooded medusa's gaze and the stoned line, the dracolich's gaze and fire cone, the slug's spit (hit and miss) and Tyranthraxus' thrown lightning show the module's lines in the order above, each under the attacker's name. Not met in those runs: the reflect line, the paralysed line, the fire bite, the acid cone (the dragon died first); 0x58 is on no shipped monster.

**Compared with DOSBox-X** (s117, `MACHINE=ega CYCLES=20000`, the same test saves on both sides, every member on
Quick, `fight_frames.py grab` with the rule `VIEW AIM=q`; the panel's cells of the first frame with each line, pixel
for pixel): the fire bite (six Hell Hounds: "HELL HOUND / BREATHES FIRE", then the victim's "TAKES 7 POINTS OF DAMAGE
FROM FIRE", 3 when saved), the acid cone (six Black Dragons: "BLACK DRAGON / BREATHES ACID", "TAKES 48 POINTS OF
DAMAGE", 24 when saved, the killed line under it) and the reflected gaze (six Hooded Medusas against members who each
hold a readied Silver Mirror: "HOODED MEDUSA / GAZES..." on rows 10–11, the member's name and "REFLECTS IT!" on rows
12–13 under it, then "HOODED MEDUSA / IS STONED", or nothing more when the medusa saves): 0 pixels apart in the panel
for each line. An "IS PARALYZED" line shows in DOSBox-X after a Dracolich's hit (with its cold damage), not from the
gaze (the s111 fix). The fights' dice differ between the two sides (not seeded), so the victims' names do.
Recipe: `cotab_test_save.py GAME SAVEDIR <letter> --script N --pos 0,0,0 --code 0x9D80=09000001e64b0b00<id>0006
00<id>2400 --vector 4=0x9D80 --cell 0x7EC6=100` (SAVE 0 → $4BE6, LOADMON id × 6, COMBAT, EXIT) with a script of
the monster's disk short enough to leave $9D80 free: Hell Hound id 68 in script 69 (disk 6), Hooded Medusa 39 in
script 35 (disk 4), Black Dragon 53 and Dracolich 60 in script 82 (disk 1). The morale threshold $7EC6 = 100 keeps
the monsters from fleeing (with save A's value the hounds flee in panic at once; 0 makes it worse: steady needs the
side's morale ≥ 100 − the threshold). The mirrors: `CHRDATA<n>.SWG` beside each member's `.SAV`, one 63-byte record
= ITEM4.DAX block 1 record 1 (Silver Mirror, 0x76 at +0x30) with +0x34 = 1 (readied) and the next pointer +0x2A
zeroed; the program lists it on load. DOSBox-X keys: Escape × 8, `l`, the slot letter, `b`. The Client reads the
same files from its saves folder (`$CLIENT_HOME/goldbox/por-saves/cotab/`: `SAVGAM<letter>.DAT` and the `CHRDATA*`
files) with `--save <letter>`.

Curse's AI aim `tpov_008d:201c` with ai ≠ 0 (s110, met through the specials' picks): a spell whose +0x0E is 0 takes
the caster (spell 3 the cure target `:1dfe`); else **one** search (`:3e44`, the spell's range, not relaxed, a new
target), refused when the target is helpless (`tpov_00ed:0bdb`) and the spell's effect (+0x0A) is one of
DS:27CC–27CF; no test of the creatures around the target. PoR's 0x14611 makes up to 20 searches and refuses a target
with an ally of the caster within the spell's AI radius. `FightSpells.AimAuto` does Curse's on Curse (so the AI's own
casts too).

The drop (`tpov_00e3:15ab`, the effect engine's `RemoveEffectsHp0` on Curse) removes Curse's 19 ids (DS:0A32,
`Fight.CotabDroppedEffects`; PoR's list at DS:0C14 has 74 = Curse's 0x4A, the miscast, which a drop must not take),
then a creature with 0x4D and NPC byte 0xB3 goes to the party side. Every Curse path to it does so in Core (s110): the
attack, the effect engine, and the flee `tpov_008d:0d1b` and the surrender `tpov_005a:137f`, which both leave play
through `tpov_00e3:14a7` (PoR's 0x2BDF0; it runs `:15ab` after the actions end `tpov_00ed:27e4`, which returns 1);
`Fight.DropEffects`, PoR's paths unchanged.

**Nested handlers.** The removal `tpov_00e3:010a` calls a record's handler (removed) when its byte 4 is set and unlinks
the record only after the call; it has no stack check. A removal handler that removes the first record of its own id
again finds the same record and recurses until the stack overflows (Confusion 0x23 would on a record with the removal
flag, which no spell sets; the lightning breath 0x58 does not test "removed", so a 0x58 record with byte 4 set
breathes again on its removal and removes itself again, ending only when the d100 skips the breath, never in the
first round). In the program that is a crash; Core's `CallHandler` stops at a nesting depth of 32 (a diagnostic, the
innermost call skipped), which no finite chain the program survives reaches in practice.

**Who sets the removal flag** (s112, settled for the shipped game). Byte 4 is written only by the effect add
`tpov_00e3:13f0`(flag, param, minutes, id, creature) and by the loaders, which copy records as stored:
- the monster loader `tpov_00a1:329c` copies `MON<disk>SPC.DAX` 9 bytes at a time (only the link +5 cleared), and
  LoadChar `tpov_00a1:22a0` the character's `.FX` file the same way. Every SPC record of MON1–MON6 has byte 4 = 0;
  **no monster carries 0x58 at all** (the specials found: 0x53, 0x56, 0x57, 0x5A ×2, 0x7E ×2, 0x80 ×2, 0x83, 0x84,
  all param 0xFF); the shipped save's `.FX` records have byte 4 = 0 too.
- the program's own adds with flag 1 are of ids 0x0F, 0x2C, 0x3B, 0x3E, 0x4E, 0x66 (`tpov_0064:0038`'s callers,
  `:1fcc`, `tpov_00c2:2519`, `tpov_00e3:18d9`), 0x0C, 0x26, 0x5F, 0x66, 0x92 (`tpov_00c2:2005`, `:2c5b`, `:3fb7`,
  `tpov_0064:1ee8`, `:1f91`), the holds 0x8B / 0x90 on the carrier (`tpov_008d:4032`, `:480c`), an item's power
  (`tpov_0064:26d3`, its +0x3D) and the spell resolution's effect (`tpov_00e3:22e1`, the routine's flag). The only
  spell whose effect (DS:37E6 + 16·spell) is one of the specials, 0x23 or the holds is Confusion 0x52 → 0x23, and its
  routine `:486d` adds it with flag 0.
So in the shipped game no 0x58 or 0x23 record ever has byte 4 set and the nesting cannot start; a module's own monster
data (an edited `SPC` record) could set it, and there Core's depth guard applies.

**The heal.** Curse has one heal, `tpov_00e3:23d5(flag, amount, c)` (`EffectHandlers.CotabRestoreHitPoints`, which
`RestoreHitPoints` runs on Curse): only for status 0, 1, 4 or 5; with the flag only below full HP; HP + amount (a
byte), at most max HP; out of play dying → unconscious, and unconscious outside a fight runs handler 0x4E (removed).
No rot test: Curse's 0x32 is the hot Fire Shield (above), and PoR's 0x2C647 would have refused Cure Light Wounds (id
3, "PoR's 3") to a hot-shielded creature. The spells 3, 58, 62, 71, 99, the temple (`CotabVenues`, whose Raise Dead
still lowers the permanent Constitution) and the camp all heal through it.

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
  on) at 20 and above when missing. With no class level the program divides by zero (a character always has a class level; settled s151, rule (b); Core changes nothing).

DS:3EBB (8 bytes by class: cleric, druid, fighter, paladin, ranger, magic-user, thief, monk) holds 10 15 10 10 11 12
11 19 in v1.3: the level from which the class gains no more Constitution hit points. `CotabAbilities.ClassLevels(ds)`
reads it from the data segment; `PorFight.Kit` carries it in the fight kit (`FightKit.CotabClassLevels`); a module
imported since s116 carries it (`rules/levelStats.json`); only without the table does the Constitution branch do
nothing (a developer run without the program or a current module).

Callers: Enlarge, Reduce, Friends (section 9), the effect removal `tpov_00e3:010a` (0x0E → Charisma; 0x0C, 0x26, 0x92 →
Strength), the item handler `tpov_00af:1b04` (`CotabItemCalls.Recalc18d9`, `cotab-items.md`), the temple and shop
(next). Confirmed: 600 cases, 100 per ability (`Ability_recalculation_matches_tpov_00e3_18d9`).

## 13. The oracle

`cotab_spell_oracle.py GAMEDIR OUT.json` runs the routines on made-up creature lists (records, effects, items) with
ITEMS loaded at DS:5D10, the VM memory at DS:4FB6 for the attack roll's modifier cells, text, sound and drawing
trapped, the stat recalculation `tpov_00ed:0c20` trapped and logged. Kinds: level 300, cancast 300, list 150, remove
100, abil 600, routine 563, cast 200, fight 200, lowroutine 396 (the ids of section 14; its map cases put the creatures
on a combat map: arena DS:6EAC, slots DS:66BD, pointers DS:6D4F, the grid rebuilt by `tpov_0121:03e7`, the cloud lists,
the bodies, the area word $4BE6; the cone test, the squares and the line walk run, the drawing, the flights and the
terrain check `0e47` logged; the race limit scripted and the class recalculation logged; the slots after), lowroutine-handler 50 (section 10), highroutine 422 and highhandler 96 (section 15; below),
and last, from a generator of their own, 80 more lowroutine map cases for Dimension Door and Cloud Kill (section 15; DS:4FD3 =
5, the redraw `tpov_0121:0572` trapped), 120 pick cases (the budget pick `tpov_008d:2231` mode 5, its aims
`:201c` answered from the case) and 300 race cases (`tpov_00ed:3138` run itself) (3,877 cases). Pascal pushes the first parameter first: a routine
declared (creature, spell) gets the pointer first, so the byte lies lowest (Ghidra's param_1). The kind
highroutine (the routines of ids 65 and
up, section 15) adds per case the area word +0x1CC (DS:4FB2), the caster's last target (combat record +0x0A), DS:6FAD and
the letters of the menu `tpov_0104:03d8` (trapped, logged), and for the cone a combat map (arena DS:6EAC with
its line mode, slots DS:66BD, pointers DS:6D4F, the grid rebuilt by `tpov_0121:03e7`; `:0c32` / `:0c5a` answered from
the slots) and the target list after; highhandler calls `tpov_00e3:00c7`(id, creature, record, removed) with the cells DS:6FB5,
6FB9, 6FAD, 6FAE, 6FAF and the combat record given, the actions end trapped (logged). These kinds come last, from
their own generator, so the cases before them stay as they were.

## 14. The routines of ids below 65 (s106)

`FightSpells.CotabLow.cs`. Each matched the program under the oracle (kind lowroutine, section 13); "the first target" is
DS:744F, which the program reads even with no target (a stale pointer: Core then affects nobody).
- **Sleep** `:2306` and **Animate Dead** `:2e19` are PoR's (Animate Dead clears all 84 memorised slots).
  **Cure Disease** `:30dc` is PoR's `:3037` (it removes PoR's rot id 0x32, Curse's hot Fire Shield: fixed, section 7).
- **Hold Person** `:2444` (23, 49, 94): the save modifier by the count (1 → −2 for 23, else −3; 2 → −1; 3, 4 → 0;
  more targets would leave it unset, but the fight's pick `tpov_008d:2231` gives 23 (pick mode 6) at most 3 and 49,
  94 (mode 7) at most 4, and the camp's pick refuses them (DS:37E3 = 0): not reached), then `:1b24`(modifier), shared with ids 79 and 81: from the last target
  to the first (nil skipped), a further target gets the cast's flight (display); for ids 0x4F and 0x51 the last target
  counts as saved with save byte 1 (fixed s108: only when the pick went over the budget, see "The budget pick"), others save (type +9, the modifier) with the table's save byte; type +0x11A or
  size +0xDE above 1 counts as saved except for id 0x5E (94); then the table's effect with its message, the duration
  (drawn first), the casting level, no removal call (`FightSpells.CotabHoldTargets`).
- **Mirror Image** `:2748`: the plain resolution with strength 1d4 × 16 + the casting level (PoR: 1d4). Handler 0x1C
  reads the high nibble (section 10).
- **Stinking Cloud** `:27eb`: PoR's 0x28B29 on the first cloud list DS:7575 (`EffectHandlers.CotabClouds`, a
  `CotabCloud` node: caster, number +0x1C, aimed square, the terrain under each cell, the clouded flags): the number
  counts the current character's clouds but the list's last node; effect 0x28 on the current character for (casting
  level) minutes, param number × 16 + level, removal on; the four cells DS:27D9 + i clouded when their terrain is not 0
  and its cost not 0xFF; the terrain kept is the cell's own, under a cloud the last other node's kept one that is not
  0x1E, under a body (0x1F) the last body entry's (the program does not test the body's pointer; a body entry always has one, settled s151); clouded cells
  become 0x1E; the message (`tpov_00ed:1788`, row 10, no pause: the string at CS:27D3, GAME.OVR 0x30788, which Curse's catalogue gives PoR's key `CombatMsg.SpellCloudFormed`), the drawing (ScrollView(aim, 255, centre)), the game-speed pause and the clear; the slots found made unique (a later equal slot dropped) and each creature gets
  the terrain check `tpov_00e3:0e47(1, c)` (`EffectHandlers.TerrainCotab`). Confirmed on 40 cases with clouds and
  bodies already there (the node, the list, the cells and the checks).
- **Strength** `:2c5b`: a class counts by its current level (+0x109 + k above 0) or its old one (+0x111 + k) above
  the level at the change +0xE6: magic-user 1d4, then cleric or thief 1d6, then fighter 1d8, each replacing the last
  (none, on a monster or NPC with no such level: the program adds an unset byte; an original bug, fixed (decided
  s108, replacing s107's "nothing happens"): the creature counts as a fighter, 1d8 and the fighter's exceptional
  Strength above 18, `original-bugs.md`). The new Strength is the **current** Strength +0x11 + gain; above 18 a fighter,
  paladin or ranger gets 18 / (current exceptional +0x1C + 10 per point above 18, at most 100), others 18 / 0. Raised
  (`tpov_00e3:1728` against the permanent bytes): effect 0x26 for the duration with param **gain + 100**, removal on,
  and the Strength recalculated (section 12). Not raised: nothing (PoR added the effect always).
- **Dispel Magic** `:31e4`: PoR's loop (always on the first target, once per target; DS:4CCE the effect's level,
  DS:4CCD the chance) walking the effect list by its next pointers, so records a removal handler appends are tested
  too; a record a removal handler freed is skipped (the program walks to it: an original bug, fixed as PoR's,
  `original-bugs.md`, `FightSpells.DispelWalk`). Then the clouds: DS:7761 = 0..8 walks the aimed square and its eight neighbours (north first, clockwise); a
  square of terrain 0x1C walks the second list, 0x1E the first; a cloud with a cell on the square (clouded or not) and
  +0x1D = 0 is tested (`:3126`: DS:4CCE = the cloud caster's magic-user level + old one × `tpov_00fe:13d1` of the
  current creature, the same chance, 1d100): failed → +0x1D = 1 (`CotabCloud.DispelTried`, never again); passed → the
  caster's first 0x5B / 0x28 with param ÷ 16 = the cloud's number is removed (handler 91 / 40 ends a cloud). The
  cells of both lists are read from DS:27D9 + i: for the second list an original bug, fixed (`original-bugs.md`;
  `CotabDispelCellsAsProgram`). After a removal the program reads the next cloud from the node it freed, whose first
  bytes FreeMem overwrites: Core goes on with the node that followed it (what the oracle's heap, which leaves freed
  blocks alone, gives; the same fix as the effect walk's, `original-bugs.md` "Dispel Magic and a freed record").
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
  + 4·(level + 1); `FightKit.CotabExperienceRows`: from the program for a game folder, rebuilt from
  `rules/experience.json` for a module, `CotabFight.ExperienceRows`, levels 2–12, the bytes past level 12 read 0:
  only a class at level 12 or 13 reads them, as the next level's longint; s112: in the program they are other flag
  bytes, 1 at level 12 and 0x10000 at level 13 for classes 0 and 5, 0 for the others, so the program raises a level
  12 or 13 cleric or magic-user past its table (Curse's own caps, cleric 10 and magic-user 11, never reach it; an
  imported or edited character can): an original bug, fixed, no next level past level 12, so a game folder and a
  module agree (`original-bugs.md`; `CotabAsProgram` keeps the program's read), the race limit `tpov_00ed:3138`
  (`EffectHandlers.RaceLevelLimit`) and the class recalculation `tpov_00fe:03c6` (`EffectHandlers.LevelStats`), both
  scripted / logged by the oracle's routine cases. The race limit `tpov_00ed:3138`(creature, class) is PoR's START
  0x3AF7 on Curse's record (level +0x109 + class signed, race +0x74, the current Strength +0x11; levels tested for
  equality only): `CotabLevels.RaceLimitStops`, confirmed on 300 cases run by the program (kind race). `FightKit.WireLevels`
  gives a Curse engine (fight, camp, VM) this limit and, as `LevelStats`, Curse's class recalculation through the
  VM's `EclVm.CotabClassRecalc` (GoldBox.Characters `CotabPorImport.RecalcClassStats`, set by `CotabVmHooks` with
  `--cotab DIR`; without it a diagnostic). With no class chosen (every level 0, past 13, at the race's limit or without a next level in the table) the program
  raises +0x109 + an unset index and the experience to 10,000,000 (the search's start): an original bug, fixed (no
  level, no experience change; the hit points still come back; `original-bugs.md`).
- **58** `:3f6d`: with a target, 2d8 + 1 through the heal `tpov_00e3:23d5` (flag 0: no rot test, `EffectHandlers.CotabRestoreHitPoints`)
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
  target)`, which has no rot (0x32) test (PoR's 0x2C647 has), then the message. Core: `EffectHandlers.CotabRestoreHitPoints` (section 10).
- **Neutralize Poison** `:41da` on DS:744F: status 1 → DS:744F := nil, nothing else; no poison 0x37 → its message; else
  HP 0 → 1, DS:6FB6 = 1, the first 0x37, 0x16 and 0x0F removed, DS:6FB6 = 0, the message, in play 1, status 0. As the
  temple's poison entry (`cotab-shops.md`): handler 0x16 clears the lock, so the s51 fix applies (every record goes,
  the lock set before each; `original-bugs.md`). `CotabAsProgram` keeps the program's way for the oracle.
- **Poison** `:42d0`: the resolution (element 8, no damage); DS:6FAD = 0x40 and trigger class 9 on the current
  character's last target (combat record +0x0A); DS:6FAD still 0x40 → handler 0x40 (PoR's 64, the poisonous touch) on
  the current character with a record pointer the program leaves unset (the handler does not read it). With no last
  target the program runs the class on a nil record: an original bug, fixed (Core skips the class; `original-bugs.md`).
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
  emulation; settled s151, rule (b)). An original bug, fixed: Entangle's own duration (10 minutes). The oracle cases with residue are
  compared without those minutes.
- **`:1b24`(text, modifier)** (79 Faerie Fire, 81 Charm Monsters with 0; also Hold Person's `:2444`): from the last
  target to the first; (in a fight the flight to each but the last); for 79 and 81 the **last** target in the list
  counts as saved with the save negating: their pick (below, "The budget pick") ends by adding the creature that
  takes the total past the budget, and this drops it; else its saving throw (type +9, the modifier) and the save byte +8; creature type +0x11A or size +0xDE above 1
  counts as saved unless the spell is 94; then `22e1` with the effect +10, the spell's duration, param = casting level,
  no removal call. Charm Monsters then runs handler 0x0B on each target that carries a charm, with that record.
- **The budget pick** `tpov_008d:2231` mode 5 (spell table +6 AND 0x0F = 5: 79 Faerie Fire and 81 Charm Monsters
  only; PoR has no such mode). The fight's target pick sets picked = 1, DS:744E = 0, DS:6FB7 = 0 and the aim DS:7573 /
  7574 to the caster's square; then the budget: the casting level for 79, else 2d4 (`tpov_00e3:1381`), drawn first.
  Until the pick ends: an aim (`:201c`(spell, ai, 0, var target)); none ends it. A creature not yet listed is added,
  the aim moves to its square and its cost goes on a byte total: for 79 by icon size +0xDE (1 → 1, 2 or 3 → 2, 4 → 4,
  others 0), for 81 by the level byte +0xE5 (signed: 0 or 1 → 1, 2 → 2, 3 → 4, others 8); with two or more listed and
  the total above the budget the pick ends, that creature still listed (so the first is always taken). A creature
  already listed: the player gets the message (`tpov_00ed:172c`) and aims again; the AI loses 1 of the budget. After
  each round a budget of 0 ends the pick. Picked stays 1 even with no target. Core: `FightSpells.CotabBudgetPick`
  (`FightSpells.CotabPick.cs`), used by the menu's aim (`FightMenu.AimSpell`), `FightSpells.Pick` and the AI's
  `PickAuto` on Curse (before, Curse ran PoR's mode 1–7 there: two picks, the second always counted as saved).
  Confirmed on 120 cases (kind pick: player and AI, every aim answered from the case; the list, the aims made,
  RandSeed). The pick can also end with the total still within the budget: the player's Exit (with 1 creature, or
  after a repeat), no creature left to aim at, the AI's repeats using up the budget, or a budget of 0 (casting level
  0). The last creature is then within the budget and `:1b24` still counts it as saved. An original bug, fixed
  (decided s108, `original-bugs.md`): `:1b24` counts the last target saved only when the pick ended by going over the
  budget (`FightSpells.CotabPickOverBudget`, set by the pick, read and cleared by `CotabHoldTargets`); every other
  ending resolves each listed target. `FightSpells.CotabAsProgram` keeps the program's way for the oracle.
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
     (`:16b7`). **An aim on the caster's own square (s121)** (Aim > Manual, then Return or Target with the cursor
     on the caster: the pick accepts it) leaves the path empty: the count − 1, a byte, is 255, so the walk reads
     the 256 bytes from the path's start (BP − 0x53) in turn: + 2 for a byte of 0, 2, 4 or 6, + 3 for 1, 3, 5 or
     7, nothing for any other, and the aim moves by DS:2696[byte] / DS:269F[byte] unchecked (the two 9-entry
     tables, then the terrain table's bytes). On a cast those bytes are: the path's 50, which the zero-step
     flight left as 8 (its direction list; logged for all three spells); BP − 0x21 the last index 0xFF (the tables
     give 0, 0 there); − 0x20 the index itself, 51 (+1, 0); − 0x1F the distance, 0: + 2, and the step is read
     again from the same byte, now 2 (east); − 0x1E a byte not yet set (8 from the flight for all three);
     − 0x1D the stop flag 0 (north); from − 0x1C the cone's own line of no length: the caster's x, 0, y, 0, x,
     0, y, 0, six zeros, x, 0, y, 0, the signs 0, the distance 0, the direction 8 — each 0 a step north, x and
     y directions when below 8 and table bytes otherwise. So the aim ends north-east of the caster by an amount
     that depends on its square (Fear from (42, 17) ends at (42, 12), item power 98 from (41, 2) at (48, 1)),
     and the cone goes on from there with the range word and side byte of steps 3 and 5. The length is doubled
     in place in the parameter. Core: `FightSpells.CotabConeOwnSquare` under `CotabAsProgram` (the tables from
     the fixture, `CotabConeDirData`); oracle kind `selfcone`, 108 casts (36 a spell, 24 with targets): range
     word, side byte and targets all match (`Cone_aimed_at_the_casters_own_square_matches_the_program`). Past
     the line (BP − 4 and up: unset bytes, the saved BP, the return address; a length of 19 squares or more)
     the frame is not modelled: it cannot arise in play (s122). The cones' lengths are 6 (Fear), 3 (item power
     98), 6 / 9 (the breaths, whose aim is the AI's and never the breather's square) and (level + 1) div 2 for
     Cone of Cold, which needs a casting level of 37 for 19. An original bug, fixed (`original-bugs.md`): the aim stays on the caster.
  3. The sight walk `tpov_011c:03f1` cuts the aim back to the first cell whose blocking height (terrain byte 2,
     DS:26A6) is above the caster's cell's sight height (byte 1, DS:26A5), unless the arena's line mode +6 is set. Its
     range is a word the cone never sets (stack residue): Core walks with no range (the length already bounds
     the cone); the oracle fills the stack with 0xFF, which gives the same. **Settled (s112):** the walk's range is
     an in / out word (it reads the limit, the line stops after 2 × range + 1 steps, and it writes back the steps
     taken); the cone passes its local BP − 0x78, never written, so the walk reads whatever the last routine to use
     that stack word left. Under emulation with nothing forced: an AI cast through `:12e1` (0x57's Fear, 22 cones)
     reads **0**, written inside the same cast by the AI pick's own line code (the sight walk's write-back
     `tpov_011c:049c` and the line stepper `:023a` / `:02be` at the same depth), so the line stops after one step;
     the breaths 0x5A / 0x80 read a word their own pick leaves (s121, step 5: the overlay segment of `tpov_00ed`;
     no limit in practice). **s116 (the whole cast, oracle kind `playercone`, 120 casts of Fear, Cone of
     Cold and item power 98 through `:12e1` with the fight's pick `tpov_008d:2231`, the Aim on scripted keys or the
     computer's, and the cast's flight run):** the word is the flight animation's dead frame (struct at BP − 0xAC, its
     step-direction list at BP − 0x94 filled with 8). Fear reads the line's StepY: aimed south 1 (the cone stops 2
     squares out), on the caster's row 0 (1 square), north −1 (no limit). Cone of Cold reads the directions of steps
     14 and 15, item power 98 those of steps 10 and 11: limited only on long paths that turn north. The s112 "AI casts
     read 0" came from the oracle trapping the flight and is withdrawn. Core models the word
     (`FightSpells.CotabConeResidue`, used under `CotabAsProgram` while `CastNow`'s routine runs after a fight
     flight); every compared case's word and targets match (`CotabPlayerConeTests`). Cases aimed at the caster's own
     square are not compared (step 2). An original
     bug, fixed (`original-bugs.md`): Core walks with no range limit on every path.
  4. The middle line to that end: each cell's slot (the grid DS:6871, `tpov_0121:0505`) is listed once, and the
     direction of the last step that found a slot kept. The program's "already listed" flag is set by a slot met
     again and never cleared, so after a big creature (two cells on the line) nobody later on the line is listed: an
     original bug, fixed (`CotabAsProgram` keeps it; `Cone_lists_the_creature_behind_a_big_one_with_the_fix`).
  5. Width above 1: a line from the caster to the end + DS:0A22 / 0A2A[direction] lists its slots (`:1702`); width
     above 2 also one to the end + DS:0A12 / 0A1A[direction] (both side points clamped). With no slot on the middle
     line the direction is a byte the cone never set: an original bug, fixed (the middle line's last step).
     **Settled (s117):** the direction is the cone's local BP − 0x76, the byte after the range word of step 3, so on
     a cast it is the next byte of the flight's dead frame: Fear (84) reads the flight line's distance byte (+0x16
     of the line from the caster × 3 to the aim × 3: 2 a step, 3 a diagonal step, so 6, 9, 12 … and never 0..7),
     Cone of Cold (92) the direction of the flight's step 16 (8 on a path of fewer steps; 98 has width 1). The four
     tables are read with it unchecked, so Fear's side points come from the data after DS:0A12 (0x118 bytes:
     constants of other tables) and Cone of Cold's with 8 from each next table's first entry (the end + (0, 1) and
     the end + (0, 7)). Core models the byte (`FightSpells.CotabConeSideResidue`, the bytes from the
     fixture: `CotabConeSideData`) under `CotabAsProgram`; the `playercone` oracle logs it (`coneDir`) and all 120
     casts' targets match, those with no creature on the middle line included (the fix changes some of them). The
     breaths 0x5A / 0x80 make no flight. **Read under the oracle (s121,** a write hook on the stack over the 72
     breath cases of `cotab_handler_oracle.py`, the AI's aim run for real): both are written during the handler's
     own run before the cone (the pick's chain, by the two writers' places), the same way in every case. The range word (BP − 0x78) is the code segment pushed by the far call
     at `tpov_00ed:261b` (in the enemies-in-range count `:25e0`): the segment
     the overlay manager loaded unit `tpov_00ed` at (0x751E in the oracle). The walk's limit is 2 × word + 1 as a
     word against a byte distance, so it limits only for a segment of 0x0000–0x007F or 0x8000–0x807F: the
     machine's memory layout, no limit in practice. The side byte (BP − 0x76) is the low byte of the BP saved by
     the prologue of a trigger dispatch `tpov_00e3:0414` called below the handler: a stack offset, fixed by the
     depth of the monster's turn in the real program's stack and not known from the oracle (its stack base is
     made up; 0x40 there; settled s151, rule (b): a stack offset). Neither can be modelled from the game's data, so the breaths keep the fixes
     (no range limit, the middle line's last step); the fire breath (width 3) with nobody on its middle line is
     the only case the byte decides. **Traced in DOSBox-X (s122,** `tools/dosbox/coneprobe_cotab.s`: an INT 66h
     hook on the cone's first store after its frame is set up, which logs BP, the byte BP − 0x76 and the word
     BP − 0x78 to port E9; `dosbox-trace-method.md` "Cone residue probe"; made-up fights of one Black Dragon and of
     one Dracolich, outdoors, the party guarding): the cone's BP is 0x3C42 in all six breaths. The Black Dragon's
     three (acid, width 1): byte 0xDE with word 0x1121, 0xFF with 0x4FF5, 0xDE with 0x26F6. The Dracolich's three
     (fire, width 3): 0xFF with 0x4FF5 each time. So two residues turn up, neither game data: the word is never in
     0x0000–0x007F or 0x8000–0x807F (no range limit, as the fix), and the byte is 0xDE or 0xFF, never a direction
     0..7. **Explained (s125,** `tools/dosbox/stackwatch_cotab.s`: single step from the breath routine's entry to
     the cone, every write to the two cells with its call chain; `dosbox-trace-method.md` "Stack cell watch"; a
     Dracolich's and a Black Dragon's fight in real play, 0xDE twice and 0xFF twice with their chains, and the
     probe's stack dump of two breaths of the demo's fight, one of each with the screen pointer on the range
     word both times): both breath routines pick with spell
     0x3D, ai 1 (`:5d77` / `:5f52`), whose target byte DS:37E2 + 16 × 0x3D is 4: one target, the pick's branch at
     `tpov_008d:261a`. It runs (a) the aim `tpov_008d:201c` → the search `:3e44` → the may-be-chosen test `:1143`,
     whose two trigger dispatches `tpov_00e3:0414` (returns `:1181`, `:11c2`) each push BP = 0x3BDE at the cell:
     **0xDE**; then (b) the redraw of the target's square `tpov_0121:031c`: the ground, and, when a creature
     stands there with any of its cells inside the 7 × 7 view (`:0761`(0), `:0730`), its icon through
     `tpov_012a:0504`(icon, 0, facing +9, …). A facing below 4 copies the picture and writes nothing at the cell
     (the buffer's GetMem pushes down to the word above it); a facing of 4..7 mirrors it (`root:2df4`), and the
     byte mirror `root:2cb1` keeps its result in its local at BP − 2, the same address: the cell is left with the
     mirror of the last byte done, the mask's fourth byte of the bottom row's first cell: **0xFF** on the party
     icons traced (a clear corner). The drawing `root:2c23` then pushes the far pointer DS:5006 (the screen
     buffer) with its segment on the range word: 0x4FF5 in s122's runs (it moves with the resident probe's size;
     a memory segment, never a limiting range); with no icon drawn the word is what the search left (0x1121,
     0x26F6 in s122). So: **side byte 0xFF when the breath's target is in view and faces 4..7, else 0xDE.**
     With nobody on the middle line the fire breath's two side points are then the end square plus (DS:0A12 + b,
     DS:0A1A + b) and (DS:0A22 + b, DS:0A2A + b), bytes far past the four 8-entry tables: (+4, +5) and (+2, +9)
     for 0xDE, (0, 0) and (+1, +9) for 0xFF, clamped to the map (`:16b7`): two squares unrelated to the cone. The
     fix (the middle line's last step) is what the tables are for; it stays (`original-bugs.md`) and the
     program's own points are not modelled (Core knows neither the view nor the icon's mask).
  6. DS:744E / 744F: the listed slots' creatures (DS:6D4F), the current character left out.
  Then: Cone of Cold level d4 (`:13cc`) + level, element 10, the plain resolution. Fear: each target saves (type 4);
  failed → 0x8E for the duration of 84 (`22e1`: param 0, removal call, a save negates), combat record +0x10 = 1,
  +0x198 = 1, an NPC byte +0xF7 under 0x80 becomes 0xB3, its last target +0x0A nil; saved → its message. 98: each
  target 6d6 (`:13cc`) through `1fba` with the reduction DS:3E04 (1, read only here) and "saved" for a creature type
  +0x11A other than 0x12, so only type 0x12 is hurt.
- **Dimension Door** `:4931` (`FightSpells.CotabMap.cs`), on the current character DS:6520; DS:6FB7 not set. When it
  carries 0x3A (held or drained, `tpov_00ed:2345`): the target list around its square with range 1, no cone, icon size
  1 (`tpov_011c:08d8`; the caster's own slot is listed too) is walked in order; a creature carrying 0x90 has that record
  tested, else its 0x8B; when the record's param +3 is the caster's combat slot (the pointer DS:6D4F + 4·param is the
  caster), the creature loses its first 0x90 and its first 0x8B (`tpov_00e3:010a`, each with its removal handler:
  Curse's `tpov_008d:46fc` / `:45c6`, whose removal branch takes 0x3A, and for 0x8B also 0x0D, off the victim). Then
  the old cells are drawn again (`tpov_0121:0572`), the caster goes to the aimed square DS:7573 / 7574
  (`tpov_0121:115a`(c, x, y, 0) in a fight: icon size +0xDE AND 0x7F, Curse's probe `0d04` on the new cells; another
  creature there, terrain 0 or move cost 0xFF → icon size 0 and the grid not rebuilt, so the caster is off the map;
  else the grid rebuilt, `CombatMap.PlaceCotab`), drawn there (`tpov_0121:09dd`(x, y, 0, 8): the view onto its new
  square, delta 0), and the teleport line (GAME.OVR 0x328DC, `tpov_00ed:1788`(caster, text, row 10, pause 1); key
  `EffectMsg.CotabTeleports`, `EffectEvent.SpellTeleported`, the Client's `CombatChooser.SpellEvent`). **The blocked
  square** (s110): the player's aim (`tpov_008d:201c` → Aim `:3b25` with creature target 0 → the cursor walk `:3395`)
  never offers it (a creature or body refused, move cost 0xFF refused, terrain 0 stops the line: its blocking height is
  0xFF). The computer's aim (spell table +0x0E = 1: `:3e44`, an enemy in range) always picks an enemy's square, so an AI
  caster (a monster, or a party member on Quick or auto magic; the AI weighs Dimension Door at priority 1) always lands
  on a taken square: icon size 0, in play, drawn nowhere; the move `tpov_008d:0748` sets the square without the size, so
  it stays off the map for the fight. An original bug, fixed (`original-bugs.md`; decided s111): a taken square is no
  target, so the AI's should-cast test (`MonsterAi.DecideCast`) never chooses Dimension Door and its aim
  (`FightSpells.AimAuto`) finds none; as a backstop the teleport onto a taken square keeps the caster on the square it
  left with its size (the spell spent, the line still shown); `FightSpells.CotabAsProgram` keeps the program's way for
  the oracle. The player's abort question after giving up the aim (yes) loses the spell, as for every spell (the
  program's rule, unchanged). Confirmed on 40 map cases
  (the effects, every slot's square and size after; 13 with a blocked square). Since s112 the cases give the 0x90 /
  0x8B records removal flag 1, as the hug and the engulf add them on the carrier (`tpov_008d:480c` / `:4032`), so the
  removal runs their handlers (removed: the victim's 0x3A, and for 0x8B its 0x0D, leave); Core's removal
  (`EffectHandlers.RemoveEffect`, a flagged record's handler first) runs Curse's `CotabHoldAttack` and matches on all
  40 (31 of them changed by the flag).
- **Cloud Kill** `:4f95` (`FightSpells.CotabMap.cs`): DS:6FB7 = 1. As Stinking Cloud (section 14) on the second list
  DS:7579 (`EffectHandlers.CotabClouds2`), nine cells DS:27DD + i (the aimed square, then north and on clockwise),
  effect 0x5B on the current character (casting level minutes, param number × 16 + level, removal on; added before the
  node is filled), clouded cells become 0x1C. The terrain kept under a cell: under a stinking cloud (0x1E) from the
  **first** node of the first list (in list order) with that cell (DS:27D9 + j, j = 1..4) clouded and a kept terrain
  other than 0x1E and 0x1C (within the node the last such cell); under a cloudkill (0x1C) the same over the second
  list, the new node skipped (DS:27DD + j, j = 1..9); under a body (0x1F, with bodies on the map) the last body entry
  on the cell (its pointer not tested; always set, settled s151). The cloud line (GAME.OVR 0x32F30, `tpov_00ed:1788`(caster, text, row 10,
pause 0); key `EffectMsg.CotabDeadlyCloud`, `EffectEvent.SpellDeadlyCloudFormed`), drawing (`tpov_0121:09dd`(aim, 0xFF,
8): the view rebuilt on the aim, so the line types over the old ground: `CotabCloud.Shown`), the game-speed delay
(`root:57f9`), the clear (`tpov_00ed:186f`). Then every cell's
  slot that is not 0 gets the terrain check `tpov_00e3:0e47(1, c)` in cell order: the slots are **not** made unique
  (Stinking Cloud's are), so a creature over several cells is checked once per cell, each a new saving throw for a
  level 5 or 6 creature. An original bug, fixed (decided s108, `original-bugs.md`): the slots are made unique as
  Stinking Cloud's (a later cell's equal slot dropped), one check per creature (`FightSpells.CotabAsProgram` keeps the
  program's way for the oracle; 8 of the 40 cases repeat a check). The loop's tail writes cell 9's kept terrain to +0x10
  and its arena cell again (no change). Confirmed on 40 map cases (the node, both lists, the cells, the checks).

## 16. Memorize on 84 slots (s115)

Curse's camp memorise routines are PoR's with Curse's record: 84 memorised slots at +0x1E (bit 7 = pending), base
hours at +0x72, five slot bytes per class at +0x12C + 5·class + level (class 0 cleric +0x12D, 1 druid +0x132, 2
magic-user +0x137; the spell table's +0 is the class, +1 the level).
- `tpov_009d:0032` preparation minutes: PoR 0x17831 over 84 slots and the readable items' bytes +0x3C..+0x3E.
- `:018b` pending slots cleared, +0x72 := 0. `:086f` the exchange sort, i 0..0x52, j i..0x53 (empty first).
- `:028e`(level, class) slots left: slot byte − the memorised or pending spells of that class and level, returned as a
  word. The marking (`:0955` / `:09db`) tests only AL (`OR AL,AL; JBE`), so a count below 0 still marks; then the
  first zero byte from +0x1E (no bound) gets id + 0x80 and `:086f` sorts.
- `:05d4` the slot box: classes 0..2, levels 1..5; a class with any non-zero slot byte gets its row (CS:059B
  "Cleric Spells:", CS:05AE "Druid Spells:", CS:05C1 "Magic-User Spells:", 18 wide) from row 20, the numbers at
  columns 20 + 3·(level − 1) through `root:5029`(column, row, colour 10, 0, text), CS:058B (a space) where the slot
  byte is 0. **The number** is `tpov_00ed:10cc`(byte, var string) on `:028e`'s word: the routine takes a byte, so the
  low byte is formatted unsigned and the string[2] copy keeps its first two characters (s116, under unicorn: a count
  of −1 shows "25", of −8 "24"; s115's port printed "-1"). Before the rows, when any class shows,
  `tpov_00ed:1788`(current, CS:058D "can memorize:", 10, pause 0): outside a fight rows 17–22 cleared, the name on
  row 18, the words from row 19, no frame redraw (PoR's START 0x16EC draws one; the look over the book page follows from the routine's own rows, settled s151). It returns whether any class showed.
- `:0955` Memorize (the loop's top is `:09d7`; s115's ":09db" is inside it): the check `:03a0`(2) (a refusal jumps to the end `:0b05`); DS:72AE := 1 (`:0972`: the Magic menu comes back with CAST lit after the no-slots line, DOSBox-X s134; Scribe has no such store, SCRIBE stays lit after "has no copyable scrolls"; `CampScreens.Memorise` → `MenuCellFirst`); the
  pending list (`347c` kind 5, mode 0): listed → the yes/no CS:090A "Memorize These Spells? " (14, 10, 15), N →
  `:018b`, else done. Then until done: `:05d4`; no class → `1788`(current, CS:0922 "cannot memorize any spells", 10,
  pause 1) and done; else the book (kind 1, mode 2): 0 → done; else `:028e`(level, class of the pick) tested on AL
  only, and the first zero byte from +0x1E (a byte index: past +0x11D it would wrap to +0x1E) gets id + 0x80, then
  `:086f`. At the end, when the position word is not −1 (a list was shown), the pending list again and CS:093D
  "Memorize these spells? " (N → `:018b`); `tpov_00ed:2a29` when a list was drawn.
- `:0bab` Scribe (s116, disassembled): PoR's 0x1838C step for step on Curse's record: the check `:03a0`(3); the
  pending list (kind 6, mode 0) with CS:0B09 "Scribe These Spells? " (N → `:01ce`, the scroll bits cleared on the
  readable items, `tpov_00c2:63b2`); then the scroll list (kind 3, mode 3) until 0 (nothing listed:
  `1788`(current, CS:0B1F "has no copyable scrolls", 10, pause 1)): the book byte +0x78 + id set → row 24
  (`tpov_00ed:172c`) CS:0B37 "You already know that spell"; a readable item with that spell pending (bit 7) → CS:0B53
  "You are already scibing that spell" (sic) once per matching byte of the first such item; the slot byte
  +0x12C + 5·class + level (table bytes 0 / 1 signed) = 0 → CS:0B76 "You can not scribe that spell."; else the first
  byte equal to the id on any item (readable or not) gets bit 7. Every message goes back to the list (s134, DOSBox-X: "You can not scribe that spell." for Ledera's Fireball and Dimension Door, MU slot bytes of levels 3 and 4 = 0, the same flash as the known spell's): `172c` clears row 24, prints the text at column 0 in colour 10, holds `root:57f9` (no key) and clears row 24 (s132, DOSBox-X: a flash over the scroll list; `CampScreens.ScribeMessage`). The end
  (`:0e24`): when the position word is not −1, the pending list and CS:0B95 "Scribe these spells? " (N → `:01ce`);
  `2a29` when a list was drawn. Core's `CampSpells.MarkScribe` already takes the Curse slot byte (`SlotsFor` with
  `CotabSlots`) and book (+0x78): nothing to port.
- `tpov_00b6:0960` the rest's finishing: PoR 0x246F1 over 84 slots.
- `tpov_009d:1f22` (FIX's cure pool) walks 84 slots too.
- `tpov_00b6:0960`(var done, creature) the rest's memorise finish and `:0a22` the scribing finish: PoR's 0x246F1 /
  0x247B3; a finished spell calls the rest display `:0615`(0) and `tpov_00c2:648d`(creature, CS:0952 "has memorized"
  / "has scribed", spell). With done set the scan stops on the next pending slot only when its level byte is not 0
  (`while i < 0x54 and level = 0`: a level-0 pending id, e.g. 0x80, is passed over; both finishes, and PoR's; Core
  returned at once before s116, now ported). The scribing finish: when the finished spell uses up its scroll,
  `tpov_00c2:63ff` → `tpov_00ed:159c` removes the item and **clears its link** (+0x2A := nil), so the scan ends with
  that item's bytes: an original bug, fixed (`original-bugs.md` "Scribing finish after a used-up scroll";
  `CampSpells.FinishScribe(asProgram: true)` keeps the program's stop for the oracle).
Port: `CampSpells.SlotCount` / `CotabSlots` / `SlotsLeftWord`, `SpellLists.SlotBox` (`Msg.DruidSpells`, GAME.OVR
0x1951C). Oracle: `tools/scripts/cotab_memorize_oracle.py` (0032, 018b, 028e, 086f: 240 cases; s116: slotbox,
memorize, scribe, finish, finishScribe, 60 each, 540 in all; `tests/fixtures-private/cotab/memorize-oracle.json`,
`CotabMemorizeProgramTests` (Memorize and Scribe replayed through Core's marks and resets, as the PoR camp test
does), `CotabSlotBoxProgramTests` (the slot box's cells against `SpellLists.SlotBox`)). All matching after the
number fix above.

## 17. The camp Cast `tpov_009d:04d5` (s116)

The camp Magic menu's C and the command line's C both run `tpov_009d:04d5` (PoR's 0x17CD2, changed):
1. DS:756F := 0, DS:7571 := 0, **DS:72AE := 1** (the shared menu cell to the first entry; PoR leaves it).
2. The check `tpov_009d:03a0`(activity) (PoR's 0x17B9D; Ghidra has no function there, disassembled s117 from
   GAME.OVR 0x1930E): a string[40] starts empty; activity = 1 and the word `[DS:4FB2]`+0x1CA above 0 (unsigned; VM
   $4BE5) → CS:0336 "cannot cast spells in this area"; else status +0x195 = 1 or in play +0x196 = 0 → CS:0356 "is in
   no condition to " + the activity's words (1 CS:036D "cast any spells", 2 CS:037D "memorize spells", 3 CS:038D
   "scribe any scrolls"; any other activity: the first part alone). Empty → AL = 1. Else AL = 0 and
   `tpov_00ed:1788`(current DS:6520, text, colour 10, mode 1): the line held `root:57f9` (speed × 100 ms, no key),
   rows 18–22 cleared, row 24 untouched. A refused Cast ends at `:057c` with no redraw, DS:72AE already 1 (step 1);
   Memorize (`:0955`) and Scribe (`:0bab`) call the check first and touch nothing when refused.
   Port: `CampSpells.Check` (**fixed s117: it read PoR's cell $49E5 on Curse's memory, so a no-magic area never
   refused the camp Cast; now `CotabAntiMagicCell` $4BE5 by the memory's profile**), `CampScreens.Allowed` (Curse:
   row 24 kept; a refused Cast calls `MenuCellFirst`). Under unicorn: `cotab_memorize_oracle.py` kind `check`, 120
   cases (activities 0–4, area word 0 / 1 / 2 / 0x100 / 0x8000 / 0xFFFF, status and in-play varied; AL and the line's
   text, colour and mode), `CotabMemorizeProgramTests.Refusal_check_matches_tpov_009d_03a0`.
3. Until no spell is picked: `tpov_00af:347c`(&notEmpty, &pos, 1, 0) = the memorised list (`tpov_00c2:0a74` mode 0;
   with param 3 = 1, or a position word below 0, `347c` calls `root:17bd` before the title and the rows: `root:1330`
   (the whole screen's frame, its inside cleared) and the 40 cells of row 2 from the table DS:0B78 + 0x11E. There
   is **no delay** in `347c`, `17bd` or `1330`: the "blank window frame" DOSBox-X shows after each cast (s117: three
   emulator frames, 0.07 s at 3000 cycles: the cleared window, then the frame's joints on rows 2 and 23, then the
   title and rows) is the time the emulated machine takes to draw, not a held picture. The Client draws the same
   calls in one frame and holds nothing; its list after the cast is 0 cells apart from DOSBox-X's). A spell: `root:17fd`(0x16, 0x26, 0x11, 1)
   **clears (1, 17)–(38, 22) with no frame** (PoR draws the box's frame 03F1:0000), then `tpov_00c2:12e1`(spell, 1, 0).
   No spell with a non-empty list (Exit): the flag set, the loop ends. An empty list: the no-spells line (CS:04BD =
   GAME.OVR 0x1942B) through `tpov_00ed:1788`(1, 10, text, DS:6520) and the loop ends.
4. When a list was drawn or a spell cast: `tpov_00ed:2a29` (the interface redraw).

`tpov_00ed:1788`(mode, colour, text, creature): outside a fight (DS:4FD3 ≠ 5) clears rows 17 or 18 (DS:7598, set by
`tpov_0060` and `tpov_00b6:0cef`) to 22 at columns 1–38, the name on the next row, the text below; mode ≠ 0:
`root:57f9` = Delay(DS:4FC2 × 100) ms, **no key**, then `:186f` clears rows 18–22. Row 24 is not touched. In a fight
(DS:4FD3 = 5) it writes in the right panel instead (not reached by the camp Cast).

**Why "C shows nothing" (PLAN s115).** Save A has no memorised spell on any member, and its game speed is 4: the line
"has no spells memorized" stands 0.4 s and goes, no key asked, the screen not redrawn. It looks like nothing happened.
The original does the same. DOSBox-X s116 (save A loaded from the start menu, Begin, Return × 6, C with Mathew
current; then in the camp, Magic, C with Ledera current): the line for 0.40 s (frames 0.08 s apart), row 24 kept as it
was (the command line with CAST lit, or the Magic menu), no redraw, then the command line with AREA lit (DS:72AE = 1),
also when SEARCH was lit before (after View's Exit).

Client fixes (s116, `CampContext.CotabCast`): the no-spells line, the casts line and the cast's effect lines hold
speed × 100 ms (`CampContext.CotabHold`; they held PoR's 225 ms × speed, 0.9 s at speed 4); the no-spells line keeps
row 24 (`DelayRequest.KeepCommandLine`; the Client blanked it); an empty Cast with no list drawn puts the shared cell
on the first word (`ClientPlayer.MenuCellFirst`; the Client left CAST lit); the cast over the list clears the box with
no frame (`TradeContext.ShowPageCleared`). Compared in DOSBox-X after the fix, 320×200 pixel compare:
- command line, Mathew, nothing memorised: rows 14–24 equal during the line and after (rows 3–13 differed only by the
  opening's arm picture, which the Client then still showed after the opening; fixed s117 (CALL $2E10), 0 pixels
  apart s121, `cotab-ecl.md` "The opening's arm picture");
- camp, Ledera, nothing memorised: equal but the camp fire's animation rows;
- Philippe with Detect Magic and Read Magic memorised (camp Magic → Memorize, Home ×3 / End to the spells in DOSBox-X,
  the arrows do not move the list there; Rest): the list, "PHILIPPE CASTS / DETECT MAGIC", "PHILIPPE / IS AFFECTED"
  and the list after the cast 0 px; holds DOSBox-X 0.44 s / 0.39 s / 0.40 s (casts, is affected, no spells after Read
  Magic), Client 0.48 / 0.36 / 0.32–0.40 s; after Exit (Escape) from the list on the command line both show AREA lit.
The same with no `--cotab` on the module: identical frames. Tests: `CampScreenTests.An_empty_cast_shows_the_no_spells_line_and_casts_nothing`,
`A_cast_from_the_list_is_followed_by_the_no_spells_line`, `A_refused_cast_shows_the_refusal_and_returns` (since s208 the tests pin the outcomes; the hold, row 24 and the menu cell are the shell's).
The refusals of step 2 in DOSBox-X: s121, below (section 18 "Seen in DOSBox-X").

## 18. The rest's screens `tpov_00b6` (s117)

Read from the decompilation; DOSBox-X s117 with save A (Encamp, End × 5 to Philippe, Magic, Memorize: Home × 3,
Return (Read Magic), Home × 3, Return (Detect Magic), E, E, Y; Rest, R). The Client after the fixes: every message
frame 0 cells apart on rows 14–24, the same rest-time values under each line (00:00:15 and 00:00:00).
- **Every hold is `root:57f9`** = Delay(DS:4FC2 × 100 ms): no key anywhere in the rest (PoR's DOS program waits for
  a key on these lines; the Amiga's waits speed × 100 ms as Curse does).
  - `tpov_00c2:648d`(spell, text, creature), the finishes' "has memorized" / "has scribed" (called by `:0960` /
    `:0a22` after the rest-time line `:0615`(0)): outside a fight `root:17fd` clears (1, 18)–(38, 22), the name at
    (1, 19) in its colour (`tpov_00ed:18a2`), the text at column name length + 2 and the spell's name (DS:27BF +
    0x29 × id) at (1, 20) in colour 10, `57f9`, `tpov_00ed:186f`. In a fight (DS:4FD3 = 5) the line goes through
    `1788` and row 23 instead (not reached by the rest). DOSBox-X: 0.39 s and 0.38 s; Client 0.43 s.
  - `:08a1`(display) the heal, every 288 ticks (DS:7596 above 0x11F): each member `tpov_00e3:23d5`(member, 1, 0);
    the rest-time line when display ≠ 0; CS:0887 at (1, 19) in colour 10; the party list (`tpov_00ed:0798`) when
    anyone healed; `57f9`; `186f`.
  - `:0cef`(display) the loop: a key (`root:86eb`) with display ≠ 0 → the rest-time line and the yes/no CS:0CBB
    "Stop Resting? " (15, 10, 13), Y ends, else `tpov_0104:07ee`; each tick `:049f`(1, 5), the rest-time line every
    5th tick, `tpov_00b6:03fa`(1, 5), `:08a1`, `:0b4d`, `:0c03`; the interruption (the area's words +0x5A4 / +0x5A6 at
    DS:4FB6, the counter DS:4FDC, 1d100): `186f`, the rest-time line, CS:0CCA "Your repose is suddenly interrupted!"
    at (1, 19) in colour 15, `57f9`. At the end `root:580e`(0x16, 0x26, 0x11, 1) and DS:7598 := 0.
- **The rest-time menu `:0751`**: CS:070A "Rest Days Hours Mins Add Subtract Exit" (GAME.OVR 0x2B460; PoR's line is
  "Rest daYs Hrs Mins Inc Dec Exit") through `tpov_0104:03d8`. Keys: R or Return rests; D / H / M pick the field
  4 / 3 / 2 (days, hours, minutes); A adds (minutes + 5, else the field's word + 1, then `:03c8`), S subtracts
  (`:049f`(1, 5) for minutes, else `:049f`(field, 1)); Up = A, Down = S, Left the field + 1 (above 4 → 2), Right the
  field − 1 (below 2 → 4); any other key leaves. The field starts on 2. The Client showed PoR's line and took D as
  "Dec": now `Msg.RestMenu` is in Curse's catalogue and `RestUi.RestMenu` gives the roles by position on Curse
  (row 24 0 cells apart from DOSBox-X).
- The handler messages during the rest (`tpov_00ed:1788`, rows 18–22 with DS:7598 = 1) hold `57f9` too
  (`CampContext.OutsideMessages`: Curse's hold resting or not).
Client: `CampScreens.RestUi` (`Hold`, `SpellMessage`, `PartyHealed`, `Interrupted`), tests
`CampScreenTests.The_rest_lines_hold_the_message_time_with_no_key`,
`The_rest_menu_of_curse_takes_its_roles_by_position`.

### Seen in DOSBox-X (s121): the refusals, the heal line, the stop question, the interruption, the camp line

**Test saves** (recipe; a `cotab_dosbox_game.py` copy, `MACHINE=ega`, 10000 cycles; the same files in the game folder
the module is imported from, Client `--save B|C|D --seed 1`):
- Members (shared by every slot): `CHRDATA1.SAV` (MATHEW) HP 0x1A4 = 20 of 49; `CHRDATA3.SAV` (TRAVIS) status
  0x195 = 4, in play 0x196 = 0, HP 0x1A4 = 0. The party list shows TRAVIS light red with 0 HP.
- Slots by `cotab_test_save.py GAME SAVE X --script 2 --pos 7,13,0 --map 1 --code 0x80DB=<hex>`: ECL2 block 2 (its init
  `$8014` ends at once when $4BF2 = 2), the camp vector `$80DB` replaced. No script writes $4BE5 (the init clears it),
  and the init clears $7ED2 / $7ED3 too, so cells set in the save would not survive the Load: the camp vector sets them.
  - **B** `09000101d27e09006401d37e00`: SAVE #1,[$7ED2]; SAVE #100,[$7ED3]; EXIT (a roll every tick, 100 %).
  - **C** `09000101e54b09000001d27e09000001d37e00`: SAVE #1,[$4BE5]; both rest cells 0 (a no-magic area).
  - **D** `09000001d27e09000001d37e00`: both rest cells 0 (no interruption).
- Keys in DOSBox-X: wait 20 s, Return, 3 s, Return, 3 s, P, 4 s, A, Return (the wheel), 4 s: the start menu (check
  by a shot); L, the slot letter, 5 s, B, 6 s: the area screen with no opening text. Four boots of four reached the area this way (save A needs Return × 6 more for the opening text).
- Frames: the DOSBox-X window grabbed with `xwd` every 30–100 ms after the key, the Client with `client_xvfb.sh
  frames`; both reduced to 320×200 EGA indices and compared cell by cell. Leftovers in every compare: the camp fire's
  animation (28–49 px in the picture, rows 3–4 and 10–13, columns 5–13) and the Client's two key hint lines on rows
  12–13 while a menu waits (not shown during a hold).

**Results, Client against DOSBox-X after the fixes below:**
- **The camp line** (the shipped save A, Encamp): `CAMP:SAVE VIEW MAGIC REST ALTER FIX EXIT`, 40 columns, the prompt at
  column 0 with no space after the colon and SAVE at column 5. Row 24: 0 px. Before: the Client showed PoR's
  `CAMP: SAVE VIEW MAGIC REST ALTER EXIT` (no Fix unless the option CAMP FIX was on, the prompt PoR's). Since s198
  every game shows the shell's line SAVE LOAD VIEW MAGIC REST ALTER FIX EXIT (`ShellCamp`; no option, no prompt).
- **The refusals** (D: Encamp, End × 2 to TRAVIS, Magic; C, M, S): "TRAVIS" at (1, 18) in light red (his name
  colour, out of play), "IS IN NO CONDITION TO CAST ANY SPELLS" / "… MEMORIZE SPELLS" / "… SCRIBE ANY SCROLLS" at
  (1, 19) in colour 10, row 24 the Magic menu as it was (CAST, MEMORIZE, SCRIBE lit), then rows 18–22 cleared; after
  Cast's refusal CAST is lit (DS:72AE = 1). Each of the three message frames and the frames after: 0 px on the whole
  screen but the fire. (C: Encamp, Magic, C with MATHEW current): "MATHEW" in cyan, "CANNOT CAST SPELLS IN THIS
  AREA": 0 px but the fire.
- **The heal line** (D after the refusals: R (Magic's Rest), D, A, A = 02:00:00, R): at 288 ticks "REST TIME:
  01:00:15" (the last 5th-tick line) with TRAVIS's handler message "TRAVIS" (cyan) / "GETS BACK UP" on rows 19–20
  (the heal `tpov_00e3:23d5` on an unconscious member runs handler 0x4E; the party list not redrawn for it), then
  "REST TIME: 01:00:00" and "THE WHOLE PARTY IS HEALED" at (1, 19), the party list with the new HP (MATHEW 21,
  TRAVIS 1; TRAVIS, the current member, stays lit); at 576 ticks "REST TIME: 00:00:00" and the line again (22 and 2).
  The three frames: 0 px but the fire. After the rest: rows 18–22 cleared, the Magic menu with CAST lit: 0 px but the
  fire and the hints.
- **The stop question** (the same rest again, any key while it runs): the rest-time line with the time left at that
  tick (not only a 5th tick's: 01:05:10, 01:22:20), row 24 "STOP RESTING? YES NO" in colours 13 / 10 with **NO lit**.
  N: the rest goes on. Y: rows 18–22 cleared, the Magic menu, the clock on the position line advanced by the time
  rested. Client: row 24 and the screen 0 px but the fire, the rest-time digits and the clock's (the key's tick is not
  the same one), and a hint line on row 12 while the question waits.
- **The interruption** (B: Encamp, R, H, A = 00:01:00, R): at the first tick "REST TIME: 00:00:55" and "YOUR REPOSE
  IS SUDDENLY INTERRUPTED!" at (1, 19) in colour 15, the rest-time menu still on row 24: 0 px but the fire. Then the
  camp routine's redraw `tpov_00ed:2a29`: the whole screen cleared, the area's view, the party list, the position
  line "7,13 N 00:05" **without CAMPING**, row 24 blank; then vector 3 (`$8122`: "LOADING...PLEASE WAIT" on row 24
  while its picture loads, the picture, the encounter's one text line and the page prompt). The Client's frame
  at the page prompt: 0 px but its hint lines; rows 23–24 while the text types: 0 px. The Client does not show the
  loading line or the view before the picture (it loads nothing there).
  **Timed s122** (save B, 10000 cycles, every changed frame of the DOSBox-X window with its time,
  `fight_frames.py grab :N dosbox OUT.npz --seconds 14`, the keys above; the Client the same way): the message
  frame stands 0.15 s (the hold `root:57f9`, 0.40 s at 3000 cycles, see `cotab-fight.md` "CRT Delay"); the screen
  is cleared and drawn again over 0.08 s (three partial frames); the finished redraw with "LOADING...PLEASE WAIT"
  on row 24 stands 0.065 s, the same frame with row 24 blank 0.10 s more, then the picture replaces the view and the
  text types. Nothing in the program waits between the redraw and the picture: the 0.165 s of the area's view and
  the 0.065 s of the loading line are the redraw's and the disk's time at that cycle count. The Client goes from the
  message frame (50 px apart: the fire and the clock) straight to the picture frame (0 px apart), holding the
  message 0.42 s. Left so under the standing decisions (docs/decisions.md s39 / s40: machine and disk time is not
  held; geo-format.md: NEWECL's loading line "is disk time, not shown"); showing the two frames would need a
  made-up hold, a question for the user (PLAN section 11, s122).

**Fixed s121:**
- `CampRest` read PoR's cells $6DD2 / $6DD3 on Curse's memory, so **no rest on Curse was ever interrupted**; now
  `CampRest.InterruptCells`: $7ED2 / $7ED3 under Curse's handlers (the words [DS:4FB6]+0x5A4 / +0x5A6;
  `CampFixTests.A_rest_on_Curse_is_interrupted_by_Curses_cells`).
- After an interrupted rest the Client kept the camp's position line (CAMPING) and the rest-time menu on row 24 under
  vector 3's text: `ClientPlayer.Camp` now runs the interface redraw (`DrawInterface`) and clears row 24 on Curse.
  Test (s122): `CotabCommandLineTests.An_interrupted_rest_redraws_the_interface_before_vector_3` (save A after its
  opening, Encamp, the two cells written while the camp menu waits, R H A R; fails without the redraw).
- The camp line: Fix is on Curse's line whatever the option CAMP FIX said (`CampCare.FixOffered`, then; the option
  and its POOLS choice are gone since s198, FIX is on every game's line through `ShellCamp`), and `Msg.CampPrompt` is paired with GAME.OVR 0x1B382 (`CampCareTests.
  Curse_has_fix_on_its_camp_line_with_every_option_off`, `cotab-program-tables.md` section 1).

**Holds at 10000 cycles.** `root:57f9` is `root:868c`(DS:4FC2 × 100), the CRT unit's Delay (a loop over `root:86af`
per millisecond, calibrated at start-up). At 10000 cycles the lines above stood 0.12–0.2 s at game speed 4 (the
refusal 0.15 s, the heal line 0.2 s, the interruption 0.12 s), against the 0.39–0.40 s measured at 3000 cycles
(section 17, s116 / s117); a two-day rest took 1.2 s. Why the calibrated loop runs short at the higher cycle count: a machine artifact of the emulator's cycle speed (settled s151, rule (b)); the Client keeps speed × 100 ms.

**The rest's pace** (the Client's was a rest-time line every 0.1 s: two days took 11 s against 1.2 s in
DOSBox-X at 10000 cycles). **Measured s122 at 3000 cycles** (`MACHINE=ega CYCLES=3000`, boot waits × 3; slot C =
slot D's recipe above, Encamp, R, D, A = 01:00:00, R; `fight_frames.py grab`, the frames where row 17 changed): the
57 rest-time lines of the day's 288 ticks come 15–18 ms apart, one per screen refresh, the whole day in 0.86 s
(3 ms a tick); then the closing message's hold, 0.42 s, and the menu. The rest loop has no wait of its own: its
pace is the machine's. The Client's 0.1 s a line made the same day 5.7 s. **Built s124** (user, s123: the
program's pace): on Curse the Client takes one frame of its own per rest-time line it draws, none for the four
ticks between (`CampScreens.RestUi.StopAsked` after `ShowRestTime`), so a day's 57 lines take 57 frames, 0.95 s at
60 Hz; a key is answered at the frame after a line, at most four ticks (12 ms of the program's time) late
(`CampScreenTests.A_days_rest_takes_a_frame_per_line`, `A_key_stops_curses_rest_at_the_frame_after_a_line`).
PoR measured s125 (a line every refresh too, `camp.md` "The rest loop") and brought to the same rule. The `--save` start's lit word: settled s122 (`cotab-ecl.md` "The lit word after a
Load").

## Open

- A cleared body entry under a new stinking cloud or cloudkill (section 14, section 15), settled s112 as reachable: the program
  does not test the entry's pointer, so an entry a move emptied (a party member's body when it moves again: square
  0, 0, terrain 0) counts on square (0, 0). That square is open floor in many real arenas (terrain 23 at (0, 0) in
  107 of the arena oracle's 150 outdoor and 24 of its 300 dungeon arenas), so a body can lie there; a cloud over it
  then keeps terrain 0 under that cell when an emptied entry follows the body's, and the square turns to terrain 0
  (no floor) when the cloud ends. An original bug, fixed (`original-bugs.md`): Core skips emptied entries. Not run
  under emulation (no oracle case puts a body on (0, 0)).
- Restoration on a module: the class recalculation needs Curse's program (`--cotab DIR`) as ADDNPC's does (the rows
  past level 12 are settled, section 14).
- Ids 65 and up: Entangle's residue value (a stack byte the program never sets; Core's value is the fix); the
  the breaths' side byte in the real program is 0xDE or 0xFF by the redraw of the target's square (section 15 step 5,
  explained s125; the breaths keep the fix).
- Casting class other than 0..3 in section 2.
- The cast's display order in the menu (section 6) follows PoR's port, not the program.
