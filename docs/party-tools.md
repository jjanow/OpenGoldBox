# Party tools, item cheats and item options

Status: **built** (phase 6). Code: `src/GoldBox.Core/Game/PartyTools.cs` (the tools on the
records), `src/GoldBox.Client/Screens/PartyToolsScreen.cs` (the PARTY TOOLS page), `src/GoldBox.Client/Play/PartyQol.cs`
(item details, sorting, the party watch), `src/GoldBox.Client/Play/RaceHackStore.cs`; settings in
`ClientSettings.Party.cs`, rows in `SettingToggle.Party.cs`. The character editor of the character manager is in
`character-format.md` section 10.

Under the s193 rule (`docs/qol-plan.md` "Rules for every item"): the cheats and GBC party tools are options, **off
by default**; with all of them off nothing reads or writes the party. Our own item tools follow the s207 cleanup
(backlog step 18d, `docs/plan/options-survey.md` section 2.5): ITEM DETAILS standard (its switch removed), SORT ITEMS
a preference, on by default. No setting is "the original game"; the rules stay the source game's either way. No Gold Box program has any of these: the tools and cheats come from the Gold Box Companion (GBC 2.65,
`re/gbc-features.md` sections 2, 3, 6 and 9), which edits the running game's memory; item details and sorting are
ours. Where a tool repeats a rule of the program, it runs the engine's port of that routine, not a formula of its own.

## 1. Where they are

- **OPTIONS page** (controls screen, F1 / pad Back, then OPTIONS): group **ITEMS** (ITEM DETAILS, SORT ITEMS) and group
  **CHEATS** (AUTO-IDENTIFY, AUTO-AMMO, QUICK OFF AFTER FIGHTS, LEVEL UP ANYWHERE, FIX STATS, ENCAMP-FIX, FIX DRAIN,
  RACE HACK, CLASS CONVERSIONS, INVENTORY COPY). Each row's help names what it does.
- **PARTY TOOLS page**: the controls screen opened while exploring (not in a fight) has a PARTY TOOLS row when any of
  the six tools is on. It lists the tools that are on. Up / down (keys, d-pad, stick, hover) pick a row, Confirm or a
  click chooses, Cancel or a right click goes back. A tool for one member asks for the member first.
- **Items page** (View > Items anywhere outside a fight): ITEM DETAILS and SORT ITEMS (below).

## 2. Party tools (PARTY TOOLS page)

| Tool | Option | What it does | Program routine used |
|---|---|---|---|
| Level up | LEVEL UP ANYWHERE | While the member is okay and a class can rise, the hall trains it, free | the hall's test and level-up (`TrainingHall.Scan`, `Train`; GAME.OVR 0x1C32D, 0x1C823) |
| Fix stats | FIX STATS | THAC0, saves, spell slots, thief skills from the levels, for the whole party | the level stats 0x2AA87 (`LevelStats.Apply`) |
| Encamp-fix | ENCAMP-FIX | Heals the whole party at once; no time passes | the rest's heal 0x2C647 (one point, no bypass), repeated |
| Fix drain | FIX DRAIN (with ENCAMP-FIX) | Restores drained levels first | Restoration, spell 56 (0x29C5B), once per drained level |
| Race hack / restore races | RACE HACK | Every demi-human becomes human; RESTORE RACES puts the races back | none (a record edit) |
| Class conversion | CLASS CONVERSIONS | Level-1 fighter to paladin or ranger, level-1 thief to monk | the level stats 0x2AA87 after the change |
| Inventory copy | INVENTORY COPY | Copies one member's items to another, unreadied | none (a record edit) |

After each tool the member's stats are recalculated (START 0x1758, `StatRecalc`).

**Level up.** GBC levels up with no hall, for free, several levels at once, with no experience lost. Ours: while the
member's status is okay (the hall's first test) and the hall's class test (`TrainingHall.Scan`: the experience reaches
the next level, the class's table goes on, the race limit START 0x3AF7 does not stop it) offers a class, the hall's
level-up runs with the program's own cheat path (no 1000 gold). So levels, drained-level bookkeeping, level stats,
hit dice (the game's generator) and the new magic-user spell are the hall's. Two differences, on purpose: the hall's
experience cap (one level per visit, written before training) is not applied, so several levels come at once and no
experience is lost; and each new magic-user spell is chosen afterwards on a LEARN WHICH SPELL? page (the hall's Learn
list; it has no way out, as in the hall). Unlike GBC, the race level limits stay: the race hack lifts them. GBC's
editable `Levels.txt` (levels up to 40, its own HP and THAC0 tables) is not used: PoR's own tables decide, so a class
stops where PoR's experience table ends (fighter 8 …).
- A magic-user level with no spell left to learn: the hall's original write of 1 into the maximum hit points is an
  original bug, fixed in the hall itself (`re/original-bugs.md`), so the tool has it fixed too.

**Fix stats.** GBC's option recomputes THAC0, saves and spells per day from the level (needed after its over-levelling).
Ours runs the program's level-stats routine on each member, as after any level change.

**Encamp-fix and fix drain.** GBC's encamp-fix heals every character at once ("PoR FIX for every game"). Ours repeats the
rest's daily heal (0x2C647, one point, no bypass) until the member is full or the heal refuses: a status the program does
not heal (dead, petrified, gone…) or the rot effect 0x32. Memorising, effect timers and the clock are left alone: no time
passes. With FIX DRAIN, each drained level (record 0x74) is first given back by the program's Restoration, as the spell
does it (HP share back, the lowest class raised, experience up to that level, level stats). When no class qualifies
(the program's residue path, which raises the byte after the levels), the tool stops instead.

**Race hack.** Race byte 0x2E: dwarf, elf, gnome, half-elf, halfling, half-orc (1–6) become human (7), so START 0x3AF7
no longer stops training. Racial effects already on the record (infravision …) stay. The races taken are kept in the
engine save's QoL section `raceHack` (section 5), so RESTORE RACES works after a Save and Load. Restore only changes back a
member that is still human.

**Class conversion.** GBC 2.31's PoR class hack ("experimental, no items"). The member must be single-classed in the
source class (class code 0x2F = the slot, no other level) at level 1. The program's own tables then decide: the
abilities must meet the class minimums Create clamps by (DS:3F81, class × 6 + ability) and the alignment must be in the
class's alignment list (DS:3FE7; an empty list is not checked). PoR's race tables offer none of these classes, so the race
is not checked (as GBC). The level moves to the new slot, the class code is set, the level stats run. Items are not
checked: a readied item the new class may not use stays readied. GBC also gives paladins and rangers temporary fighter
levels in a fight so they sweep (GBC 2.31: "fighter-levels during combat so that they get the sweep-ability. These
levels are removed after combat"); see "Paladin and ranger sweeps" below.

**Paladin and ranger sweeps (decision, ours).** PoR's sweep budget (fight record +5) is record 0x6B, which the
recalculation (START 0x1758) sets to the fighter level 0x98 (at least 1), so a converted paladin or ranger (fighter
level 0) sweeps one creature at most. GBC writes fighter levels into the record for the fight; how many it writes was
not read (its code is not traced, `re/gbc-features.md`). Ours: with CLASS CONVERSIONS on, a member whose class code
0x2F is paladin (3) or ranger (4) and whose fighter level is 0 gets, at each round's start, a sweep budget of its
paladin or ranger level, what a fighter of that level gets; the record itself is not changed, so nothing is left behind after the
fight (experience, saves, THAC0 and a Save during the fight see the real levels). Off, or for any other member: PoR's
budget. Code `PartyTools.SweepBudget`, called from `FightRules` where the budget is set.

**Inventory copy.** GBC's Save Game Editor duplicates one character's inventory to another. Ours copies each item of
the first member to the second, unreadied, until the second carries 16 items (the program's limit).

## 3. Item cheats (the party watch)

The Client checks the party on every update while the game logic waits (`PartyWatch`), so the change shows at once.

| Option | Default | What it does |
|---|---|---|
| AUTO-IDENTIFY | OFF | When a member's item count changes, every item in that member's pack is identified (hide mask 0x35 := 0, as the shop's Id). Loot in the pool still needs Detect Magic (GBC). |
| AUTO-AMMO | OFF (20 / 50 / 99) | Outside fights, each stack of arrows (type 0x49), bolts (0x1C) or darts (9) with a count of at least 1 is raised to the amount; never lowered. Only stacks with plus ≤ `AutoAmmoMaxPlus` (settings file, default 0). The weight word is rebuilt. |
| QUICK OFF AFTER FIGHTS | OFF | When a fight ends, Quick (0x10F) is turned off for every member the program's own "party to manual" takes back (0x84 < 0x80, status not animated). |

- Arrows and bolts are the program's ammunition types (START 0x0BA0); darts are type 9 in PoR's ITEMS data. GBC's
  defaults (`Data/Configuration.txt` in GBC 2.65's `gbc.zip`): amount 50, highest plus per game 0 for PoR
  and Curse, 1 for SotSB, 2 for PoD, 0 / 1 / 2 for CoK / DKoK / DQK, 0 / 1 for GtSF / TotSF, 1 for FRUA, none for the
  Buck Rogers games (−1). Ours has one highest plus for every game since s207 (`AutoAmmoMaxPlus`, settings file, default 0; the per-game
  `AutoAmmoMaxPlusSotsb`, default 1, was merged into it; section 6b). The later games' ammunition types and their plus come with
  each game (phase 5).
- Auto-identify notes each pack's count the first time it sees it and acts from the next change on.

## 4. Item options (Items page)

**ITEM DETAILS** (ours). On the Items page a DETAILS mark shows at the right of the heading row. L, the pad's X, or a
click on the mark opens the details of the selected item: every field of its 63-byte record (type, name words, plus, save
bonus, readied, cursed, hide mask, weight, count, value, props and what they mean) and its type's ITEMS entry (slot,
hands, AC code, damage, rate, range, class mask, flags). Read-only. The numbers are the record's, so an unidentified
item's plus shows too (the page says the item is not identified). Exit, Escape, a right click or the pad's B go back to
the Items page. The program's menu row is not changed (a shop's row is already 40 columns).

**SORT ITEMS** (ours; no Gold Box game nor GBC sorts). Each time the Items page is drawn the member's items are sorted:
readied first, then by the base slot (ITEMS byte 0: weapons, armour … scrolls), by type, higher plus first; equal items
keep their order. Off: the pack's own order.

## 5. Engine save section `raceHack`

`qol.raceHack` (module-format.md section 15): `{"members": [{"name": "BRIN", "race": 2}]}`, one entry per member the race hack
changed, by name, with the race it had. Written only while an entry exists. The original save files never see it.

## 6. On Curse

On a Curse of the Azure Bonds game (PLAN step 1 G7) the same page and options run Curse's routines, not PoR's. GBC
has no Curse rule of its own (no Curse level-up fix in GBC 2.65's list, `re/gbc-features.md` section 2), so each tool
repeats Curse's program where PoR's repeats PoR's. Code: `CotabPartyTools` (GoldBox.Characters), the Curse branches of
`PartyToolsScreen` / `PartyToolsContext`, `PartyTools.CotabFixDrain`, `FightSpells.CotabRestore`. Tests:
`CotabPartyToolsTests`.

| Tool | On Curse |
|---|---|
| Level up | Curse's training `tpov_00a7:4d07` as Create runs it (`CotabTraining.TrainOnce`'s classes: every class whose experience reaches its next level and that its race allows, at once), on the hall's path (`CotabTraining.LevelUp`, not Create's fixed spells), then the hall's learn list when the magic-user level rose or the ranger is above 8 (`CotabTraining.Learnable`, chosen on the LEARN WHICH SPELL? page). Free, no experience cap written, several levels at once. Needs Curse's program (`--cotab DIR`): a module carries no hit dice, class bits nor Constitution table, so without it LEVEL UP is not listed. A class at level 12 never rises: Curse's experience table ends there (its thresholds stop at 11 for most classes, 12 for fighter and thief, −1 past that), and the bytes after it are not a level |
| Fix stats | Curse's class recalculation `tpov_00fe:03c6` (THAC0, saves, spell slots, thief skills; the kit's, so a module is enough) |
| Encamp-fix | Curse's heal `tpov_00e3:23d5` one point at a time (the camp's, through `EffectHandlers.RestoreHitPoints`): statuses 0, 1, 4, 5 only; no rot test (Curse's 0x32 is the hot Fire Shield) |
| Fix drain | Curse's Restoration `tpov_00c2:3d68` once per drained level (0xE7), with its two original bugs fixed as in the spell (`original-bugs.md`); needs the experience table (a module imported since s116 carries it) |
| Race hack | the race byte 0x74 (Curse's races are PoR's numbers); Curse's level limits (`CotabTraining.AtRaceLimit`) then let a former demi-human rise |
| Class conversion | not listed: GBC's conversion is a PoR hack for paladins and rangers, which Curse has |
| Inventory copy | as on PoR (the 63-byte items are the same), and so is the 16-item stop: Curse's carry test `tpov_00af:324b` refuses an item past an item count of 15 (`re/cotab-shops.md`; its weight test is not the tool's, as on PoR; s142) |

After each tool the member is recalculated by Curse's item recalculation `tpov_00ed:0c20` (the kit's), not PoR's START
0x1758; AUTO-AMMO's top-up uses it too. AUTO-IDENTIFY, QUICK OFF AFTER FIGHTS (Quick 0x198, NPC 0xF7) and SORT ITEMS
work on the layout's fields as on PoR; Curse's ammunition types are PoR's (0x49, 0x1C: `re/cotab-items.md`).

## 6b. On SotSB

On a Secret of the Silver Blades game (PLAN step 2 G7) the page and options run SotSB's routines. GBC has no SotSB rule
of its own either (no SotSB level-up fix in GBC 2.65's list, `re/gbc-features.md` section 2), so each tool repeats
SotSB's program. Code: `SotsbPartyTools` (GoldBox.Core), the SotSB branches of `PartyToolsScreen` / `PartyToolsContext`,
`PartyTools.IsSotsb` / `HumanOf` / `SotsbAmmoTypes`. Tests: `SotsbPartyToolsTests`.

| Tool | On SotSB |
|---|---|
| Level up | SotSB's training `tpov_00ef:4a8e` (`SotsbTraining.Train`, `re/sotsb-town.md` section 8) in the hall's mode with every class's hall (mask 0xFF), not free (DS:8DBC 0: the program's own free training raises the experience, the tool does not), its question answered yes: the level-up, a pending drain paid one step per class raised, the class recalculation `tpov_0164:0366`, the learn list when the magic-user level rose or the ranger is above 8 (`SotsbTraining.Learnable`, chosen on the LEARN WHICH SPELL? page with SotSB's spell names), a dual class's paladin / ranger effects, the hit points. SotSB's hall has no fee. The experience cut the hall makes on Yes (one below the level after next) is undone, so several levels come at once and nothing is lost. Its tables are the start menu's data segment (the game folder's START.EXE or a module's rebuilt one), so a module is enough. SotSB's experience table (DS:5064, 0xBB bytes a class) ends at level 15 for cleric, fighter, paladin, ranger and magic-user and 18 for thief (printed by the test), then −1 (the training's own `next > 0` test stops there); the bytes further on are other data, some above 0, so a class at its last level or above is not offered (`SotsbPartyTools.LastLevel`). The druid has no table (no druid in SotSB) |
| Fix stats | SotSB's class recalculation `tpov_0164:0366` (`SotsbRecalc.Class`: THAC0, attacks, spell slots, saves, thief skills, usability; the VM's, after its stat pass) |
| Encamp-fix | SotSB's heal `tpov_0145:21bf` (`EffectHandlers.SotsbRestoreHitPoints`) one point at a time, as the camp Fix hands out its pool (`re/sotsb-town.md` section 2): statuses the heal takes only; no time passes and none of the Fix's cures (memorised spells) run |
| Fix drain | not offered: the row reads ENCAMP-FIX (THE PARTY) with FIX DRAIN on. SotSB has no Restoration (its 117 spells hold none, `re/sotsb-save.md`); its only way back from a drain is the training, which pays the drained levels (0xF0 / 0xF1) as LEVEL UP does. Giving the levels or experience back would be a formula the program does not have (s126 rule) |
| Race hack | SotSB's race byte 0x6B: elf, half-elf, dwarf, gnome, halfling (1–5) become human (6), so the training's limits (`SotsbTraining.AtRaceLimit`) no longer stop it; RESTORE RACES compares with 6. The limits are exact-level tests (the program's), so a restored race past its limit keeps rising |
| Class conversion | not listed: SotSB has paladins and rangers (and no monk) |
| Inventory copy | as on PoR: SotSB's 67-byte items (PoR's 63 and a contents pointer; a container keeps its contents with it) copied unreadied up to 16 items, SotSB's own full count (0x160 = 16, `tpov_0100:150a`) |

After each tool the member is recalculated by SotSB's stat recalculation `tpov_0151:2141` (the VM's `SotsbStatRecalc`),
never PoR's START 0x1758; AUTO-AMMO's top-up uses it too. AUTO-AMMO tops up SotSB's ammunition types: arrows 0x1E and
bolts 0x0C (the recalculation's ammunition slots, `re/sotsb-save.md`) and darts 5 (the item word of type 5 is the dart, as
0x1E's is the arrow and 0x0C's the quarrel; its ITEMS row has PoR's dart's damage, hands and rate), up to GBC's highest plus for SotSB, 1.
AUTO-IDENTIFY (hide mask +0x35), QUICK OFF AFTER FIGHTS (Quick 0x1A9, NPC 0xFF, status 0x1A6) and SORT ITEMS work on
`CreatureLayout.Sotsb`'s fields as on PoR; the member rows show SotSB's seven class levels. DIFFICULTY is SotSB's own
(`re/sotsb-difficulty.md`).

## 6c. On PoD

On a Pools of Darkness game (PLAN step 3 G7) the tools repeat PoD's own routines (`re/pod-characters.md` sections 5,
7, 8). GBC has no PoD rule of its own (no PoD level-up fix in GBC 2.65's list), so nothing else is added. Code:
`PodPartyTools` (GoldBox.Core), `PartyTools.IsPod` / `HumanOf` / `AmmoTypesOf` (`PodPartyTools.AmmoTypes`), `PodRecalc`,
`PodRestoration`. Tests: `PodPartyToolsTests`. The Client (s176): `PartyToolsContext.ForPod` (`PartyToolsScreen.Pod.cs`)
on the running `PodGame` (its `Recalc`, `PodProgram.TrainingFor` on the same segment: a game folder's program or a
module's rules files, `re/pod-characters.md` section 7), opened by Controls (F1) on the PoD explore screen while the game
waits for nothing (under `--unplayable` until the host plays PoD); the learn page names the module's spells. Checked on a
virtual screen with save A (the six rows, LEVEL UP's member list, FIX STATS). Tests: `PodPartyToolsScreenTests` (on
save A, FIX STATS leaves every loaded record as the load's recalculations left it; the elf's race 0 goes through the
RESTORE RACES save section). Open: the PoD game has no engine-save QoL section yet, so RESTORE RACES lasts the session.

| Tool | On PoD |
|---|---|
| Level up | PoD's training `tpov_0075:4638` (`PodTraining.Train`, `re/pod-start-menu.md` section 5) on the start menu's path, its gate and question answered yes: each class whose next threshold is reached and whose race allows it +1, the class recalculation, the learn list `tpov_00bb:09de` mode 4 when the magic-user level rose or the ranger is above 8 (magic-user spells of a level with a slot, not known; chosen on the LEARN WHICH SPELL? page), a dual class's ranger / paladin effects, the hit points, the can-train flag. No fee (PoD's training has none). The experience cut the program makes on Yes is undone, so several levels come at once and nothing is lost. Every class goes to 40 (the experience table goes on past 11 by a step per level) |
| Fix stats | PoD's class recalculation `tpov_0102:02f5` with the stat pass around it (`PodPartyTools.Recalculate`) |
| Encamp-fix | PoD's heal `tpov_00e2:212c` one point at a time, below the maximum only: statuses 0, 1, 4, 5; a dying or unconscious member comes back (outside a fight); no time passes and none of PoD's camp FIX cures run |
| Fix drain | PoD's Restoration `tpov_00bb:4eb8` (spell 102, `PodRestoration`) while a class is below its level before the drain (0x15F + class): one level, the HP share, the experience each time |
| Race hack | PoD's race byte 0xAD: elf, half-elf, dwarf, gnome, halfling (0–4) become human (5), so the training's limits (`PodTraining.AtRaceLimit`, the can-train table DS:7CDE) no longer stop it; the monster race 6 is left alone. RESTORE RACES compares with 5 |
| Class conversion | not listed (PoD has paladins and rangers) |
| Inventory copy | PoD's 63-byte items copied unreadied up to 16: PoD's carry test `tpov_00aa:2dd0` refuses a new item at an item count above 15 unless it stacks |

After each tool the member is recalculated by PoD's stat recalculation `tpov_00ec:0ebf`, the class recalculation and,
when that unreadied an item, the stat pass again. AUTO-AMMO tops up PoD's ammunition types: arrows 0x1E (the stat
recalculation's slot 11), bolts 0x0C and type 0x4A (both slot 12, so a launcher adds their plus; 0x4A's ITEMS row is the bolt's but for bytes 8 and 12; ITEM0 template 46 names it a kind of bolt, words 0x0C and 0x4C, two to a bundle) and darts 5 (the item word
of type 5), up to the one highest plus (`AutoAmmoMaxPlus`, default 0, since s207; GBC's value for PoD, 2, stays as
`PodPartyTools.AutoAmmoMaxPlus` in the tests). PoD's REST re-memorising and its
camp FIX are its own camp, not party tools (`qol-plan.md`).

## 7. Later games

Phase 5: each later game's routines for the tools as above, its ammunition types and GBC's highest plus for it (section 3).
