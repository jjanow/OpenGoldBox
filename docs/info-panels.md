# Info panels: COMBAT INFO, COMBAT LOG and PARTY HUD

The COMBAT LOG (s236) has its own section below. The other two are read-only panels (the OPTIONS page's **INFO** group). Both come from the Gold Box Companion (GBC 5 "Combat
aids" and GBC 1 "HUD", `docs/re/gbc-features.md`). **No original Gold Box game has either**: no program was ported, the
behaviour and layout are ours, modelled on GBC's lists. Both only read the engine's live records; they never write a
byte, draw a random number or answer a request of the game. Under the s193 rule (`qol-plan.md` "Rules for every
item") COMBAT INFO is standard (the 1992 aim); PARTY HUD is a layout preference (it widens the window), the party
page (Tab) itself standard. With the HUD off the program's screens are shown alone; the rules are the game's either
way.

| Option | Values | Default | Setting (`client.json`) |
|---|---|---|---|
| COMBAT INFO | standard (no option since backlog step 18b merge step 10: the 1992 aim shows any combatant's details) | on | none |
| PARTY HUD | OFF / ON | OFF | `PartyHud` |

The DISPLAY group's SHRINK TO FIT (`ShrinkToFit`, "Placement" below) decides what happens when the panels don't fit.

Code: `src/GoldBox.Client/ClientSettings.Info.cs`, `SettingToggle.Info.cs`, `Screens/CombatInfoScreen.cs`,
`Screens/PartyHud.cs` (strip, page), `Screens/InfoPanels.cs` (the explore screen's hook),
`Play/CreatureFacts.cs` (what is read, effect labels, next level). Tests: `tests/GoldBox.Client.Tests/InfoPanelsTests.cs`.

## Input

| Action | Keyboard | Pad | Mouse |
|---|---|---|---|
| `CombatInfo` (in a fight) | Tab | Y | left click on the status panel's name row (row 1, columns 23–38) |
| `CombatLog` (in a fight) | F4 | Start (or hold Back: the quick menu's COMBAT LOG) | left click on the message rows (columns 23–38, rows 10–16) while the fight waits for a command |
| `PartyInfo` (outside a fight) | Tab | Guide (or hold Back: the quick menu's PARTY PAGE) | right click on the party list (columns 17–39, rows 4–11) on the command line |

- Tab is no hotkey of any PoR menu; pad Y is the area map's button, which no fight screen reads; every other pad button
  is taken on the explore screen, so the party page takes Guide. A right click on the command line does nothing in the
  program's screen. Both actions are on the controls screen (FIGHT: INFO, PARTY HUD PAGE) and can be rebound.
- The explore screen asks the hook right after its own Controls check and before the combat screen or the explore logic
  reads the frame's input. A press the hook takes opens the page and ends the frame, so it never reaches the program's
  key buffer (`ActionInput.ReadingKeys`), its menus' hotkeys or the AI's key check (`TakeAiKey`). A click is taken in
  the window's click loop and the page opens at the screen's next update (a screen may not be pushed inside that loop).
- With an option off the hook returns at once: Tab, Y, Guide and those clicks do exactly what they did before.
- With COMBAT INFO on, a left click on the panel's name row opens the page instead of what it did (during a key wait or
  a pause any click goes on); that is the only click whose meaning changes. Tab, Y and Guide likewise no longer reach
  the program while their option is on.

## COMBAT LOG: what the fight said

Every message the fight printed, in order (users' request ALL-Q9, `docs/community-issues.md`). Standard in every game, no option;
no original has it. The page opens at the newest message; a message is the name in the colour it had and the words, with the
spell or the item where row 23 named it.

- **Keys:** up / down a row, left / right (or the member keys) a page; pad: the same on the D-pad and the shoulders; mouse: the
  wheel, or OLDER and NEWER. Cancel, F4 / Start again, Controls or a right click go back to the fight, which waited.
- The last 1000 messages are kept (`CombatLog.Limit`). A new fight empties the log; it is not saved.
- **F4 and Start were free:** no fight menu of the six games has a word on F4, and Start (VIEW on the command line, export on the automap)
  is read by no fight screen. One quirk goes: at the Aim menu of Curse and the later games any extended key without a use repeats
  Aim's last step; F4 no longer does, F6 to F10 still do. A press that opens the log never reaches the game.
  A saved key file that already has F4 or Start on a fight action keeps it; the log then opens from the quick menu, or
  by a key set on the controls screen.
- Code: `Play/CombatLog.cs`, `Screens/CombatLogScreen.cs`, `CombatChooser.LogText` (every message goes through it),
  `InfoPanels.Open` / `Click`. Tests: `CombatLogTests`, `InfoPanelsTests`.

## COMBAT INFO: the combat information page

A full page over the combat screen, opened on the creature under the aim cursor while Aim or Manual is up, else the one
the status panel shows, else the one whose turn it is. While it is up nothing answers the fight's request, so the
fight waits; closing it returns to the same request.

**Creature view** (one creature of the fight's list, party side first as the program builds it):
- name (cyan party side, light red enemy, magenta helpless, dark grey out of play), side, list position;
- race, class and levels (the program's name tables; for a monster or NPC, record 0x84 bit 7: its hit dice 0x73);
- status word (record 0x10C, the program's table), HELD / ASLEEP / HELPLESS, its square on the arena;
- HP 0x11B / 0x32, AC 60 − 0x111, rear AC 60 − 0x112, THAC0 60 − 0x110, movement 0x11C, base attacks per round
  0xA1 (+ 0xA2) ÷ 2, damage 0x115 d 0x117 + 0x119 (the derived bytes as the program last computed them);
- the six abilities (exceptional strength as the sheet writes it), the five saving-throw targets 0x6D–0x71
  (paralysis/poison/death, petrification/polymorph, rod/staff/wand, breath, spell) and the items' save bonus 0x101;
- RESISTS: the effects whose handler halves, cuts or voids damage or keeps effects off; EFFECTS: the others; each with
  its minutes left (record +1, "-" for permanent).

**Map view**: the whole 50 × 25 arena at 4 pixels a square, every creature on it (party cyan, enemy light red, helpless
magenta, the selected one white), the combat screen's 7 × 7 window outlined; beside it the selected creature in short,
the counts of each side in play and the marks' legend; under it the fight's list in two columns of seven with HP and a
mark (H held, S asleep, ! another helpless effect, - out of play), paged with the selection.

Keys: left / right (or the member keys) the previous / next creature (in the map view a column), up / down one row,
Confirm switches the views, Cancel, the info key or Controls closes. Pad: the D-pad, A, B. Mouse: point at a creature
on the arena or in the list to select it, click to show it; the bottom row's `<PREV NEXT> MAP|CREATURE EXIT`; a right
click closes.

What is **not** read: nothing that needs a rule of the fight. A creature's current saves against a given attack, its
AC against a given attacker and its resistances to a given element come from effect handlers, which draw random numbers
(handler 28 rolls on every call) and write records; the stat recalculation START 0x1758 rewrites derived bytes; the
combat map's target routines rewrite the target list. The page shows the raw bytes and the effect list instead.

### Dark Queen combat map

A yellow star marks a stunned or helpless creature, a red shield shows Fire Shield, and a cyan ring shows a Globe
of Invulnerability or its minor version. The marks fit together on one icon. A large creature shows them once,
on its first visible square. Each mark goes when the last effect it represents ends. Use COMBAT INFO for the names.

### Effect labels (ours)

The program has no table of effect names: it prints a spell's message when an effect lands and nothing after. The
labels (`EffectLabels`, at most 14 characters) say what each id's handler does, from the handler tables in
`docs/re/spells-effects.md` ("Handlers 1–72", "Handlers 73–139"); ids not listed show as `EFFECT nn`. Good (green):
helps its carrier; bad (red): harms it; neutral (grey): a monster's attack or aura (it acts on others), Animate Dead,
Prayer (its sign depends on the side). Held = effect 0x34 (Hold Person's table entry and the paralysing attacks,
handlers 67–69; checked against the player's spell table in the tests), asleep = 0x35 (Sleep), helpless = START
0x1713's list (0x1F, 0x33, 0x34, 0x35). Id 125 is labelled `NO CHARM ETC.`: charm, sleep, paralysis and poison. Settled from the program: 12 / 38 share one handler (0xF115) but are added by different casts, so each is
labelled by what adds it: 12 only by Enlarge (0x282BD), 38 by Strength (spell 35), spell 59 and the gauntlets (handler
131): `ENLARGED`, `STRENGTH`. 34 (handlers 43 + 44: Strength and HP lost over time) is what Cure Disease takes away
(spell 39, 0x292A2: 0x22 first): `DISEASED`. 57 is mummy rot's second stage: the rot touch (handler 87) adds rot 0x32
and 0x39 together, and 57 takes 2 Charisma each time it runs until the last stage puts status 8 (gone); Cure Disease
removes 0x32 then 0x39: `ROT, CHA LOSS`. 115 halves the damage of a weapon whose ITEMS byte 7 is 0 or 1, slashing or
piercing (`item-format.md`; bashing is 128): `CUT/PIERCE 1/2`. GBC 2.65's own PoR effect list (`Effects.txt` in
`gbc.zip`) names them the same way (enlarged, strengthened, diseased, half damage from piercing/slashing weapons; 57
it leaves unnamed). Two more from a pass over the whole table against the handler tables: 50 is mummy rot
itself (`ROT, NO HEAL`, bad; not a heal): its handler 0xFF56 runs when the effect times out and, unless
a cure holds the lock DS:681F, adds 0x32 again for 14400 minutes and heals 1 HP with bypass, while the heal routine
0x2C647 refuses every other heal to a carrier of 0x32, and Cure Disease removes it; 94 (`BLUNT/STAB 1/2`, not
missiles only) halves the damage of any weapon or missile whose ITEMS byte 7 AND 0x81 is set, bashing or piercing
(GBC: "half damage from blunt/piercing weapons"). The others agree with their handlers.

**On Curse** (`EffectLabels.CotabTable`, set by `UseCotab` when a Curse game loads; s140, by routine s142): Curse
does not number its effects as PoR does (3 is Sticks to Snakes, 35 Confusion, 0x32 the hot Fire Shield, 0x39 the
engulf special, 68 Feeblemind, 69 Invisibility to Animals …). Its handler table DS:6FC4 is read whole
(`re/cotab-spells.md` section 10 "The whole table"), so each id is labelled by the routine it runs: PoR's label where Curse
runs PoR's handler of the same id (the same code, or changed only in layout, constants or a detail), the label of the
PoR id whose routine it runs otherwise (0x45 PoR's 68: `INVIS. ANIMALS`; 0x90 PoR's 74: `HOLDING`), and for a new or
changed routine a label of what section 10 says it does (`STICKS>SNAKES`, `CONFUSED`, `FEEBLEMINDED`, `MINOR GLOBE`,
`BERSERK`, `CLOUDKILL`, the specials' `ACID SPIT`, `RAYS`, `FIRE BREATH` …; resistances such as `NO MAGIC` and
`SHOCK HEALS` under their heading). An empty routine whose ability the recalculation sets keeps the spell's word
(`ENLARGED`, `FRIENDS`, `STRENGTH`). An id still unnamed takes the name of the Curse spell that adds it (spell table
+0x0A, upper case, cut to 14; offensive spells bad), else `EFFECT nn`, as PoR's unnamed ids.

**On SotSB** (`EffectLabels.SotsbTable`, set by `UseSotsb` when a SotSB game loads; s160): SotSB numbers its effects
its own way too (its handler table DS:87E6 + 4·id, ids 1..113 and 120, `re/sotsb-party.md` section 6; from about 0x3E on,
and at 0x0D, an id's routine is not Curse's of that number). Every routine is read and matched under emulation
(`EffectHandlers.Sotsb*.cs`), so each id is labelled by the routine it runs: PoR's label where SotSB runs PoR's
routine of the same id (Bless, Charm, Shield, Silence, Haste, Prayer, the protections …), Curse's where it runs
Curse's (`CONFUSED`, `MINOR GLOBE`, the two `FIRE SHIELD`s, `MAGIC SV +CON`), else a label of what the routine does
(0x0D `SAVE+1 HIT-1`, 0x47 / 0x4A `AC -2` / `AC +2`, 0x52 `HOLDS LOW LVL`, 0x5D / 0x62 `NO FIRE` / `NO COLD`; 0x37
`POISONED`, empty but read so by 0x16 and the gazes 0x40 / 0x56 `POISON ATTACK`, which print "is poisoned", and 0x63
`NO POISON/PARA`; 0x6A
`STUNNED`, 0x6F `HELD` …). The creature-type flag bits the routines test (record 0x15D / 0x15E) are
named (s169) by the creatures that carry them in MON1CHA and the Rule Book's racial and spell text: 0x15D bit 0 the
hell hound (summoned; the Rule Book gives Dispel Evil AC 7 against summoned creatures): 0x04 `SUMMONED HIT-7`, 0x4B
`6D6 V SUMMONED`; bit 2 the giants and the ogre (larger giant class, the dwarf's dodge): 0x2F `GIANTS HIT -4`; bit 5
the bugbear, giants and ogre (the gnome's dodge): 0x30 `GIANTS HIT -4`; bit 3 the bugbear, ettin, giants and ogre (the
ranger's giant class): 0x69 `+LVL VS GIANTS`; 0x15E bit 2 the bugbear (man-sized giant class, the gnome's bonus): 0x07
`+1 MAN GIANTS`; 0x15D bit 7 no MON1CHA creature (the dwarf's bonus): 0x1A `+1 MAN GIANTS`; bit 6 the animals (basilisk,
centipede, slug, snakes, mastodon, purple worm, remorhaz, worg), read by Invisibility to Animals 0x45 (mask 0x45).
Bits read by no labelled routine: 0x15D bit 1 (mastodon, worg), bit 4 (giant snake), 0x15E bit 0 (the giants) and bit 3
(the Dreadlord, iron golem, otyughs; the cloud squares and spell 76 pass it over). Read s169 (`sotsb13`): **0x59**
`:2b94` `NO EFFECT`: in class 8 (the fight set-up `tpov_0097:1564`, per combatant at :16b0, right after DS:87DF and the round
counter DS:8DC7 are zeroed) it clears its param's high nibble; in class 15 (the turn start `tpov_0089:089e`, before
the menu or the AI) the first time it stores 0xFF in the to-hit cell DS:87DF, which every reader (the two roll routines `tpov_0145:0fcd` / `:103a` and the
attack-class handlers) reads only after a fresh 1d20, so it changes nothing; **0x5A** `:2be7` `IMMUNE BLUNT`: a
weapon whose ITEMS byte 7 (the weapon kind) has bit 7 does no damage. Read s170: the hand weapons with bit 7, each type
named by its own item word (word n = type n up to 30, the item records agreeing), are the blunt ones (Club, Hammer, Mace,
Morning Star, Quarter Staff, Sling, Sling Staff; 0 the edged, Dagger among them, 1 the pointed, Javelin, Military Pick,
Arrow), the boulders (types 55–57) and the flails (70); types 60, 67, 87, 88, 94 and 101 (no item record names them)
carry it too. s169's "dagger, javelin, military pick, arrow" read the names one word off. The one creature with 0x5A is
the giant slug (MON1SPC block 42), which the SotSB manual's "Damage" (Mac edition p. 15) says takes "no damage from blunt
weapons (maces, etc)"; **0x71** `:38bd` `GIANT
STRENGTH`: spell 59's (Strength 21, Curse's 59), its line "gains" + the giant-strength text. The empty routines
(`EffectHandlers.SotsbEmptyHandlers`: Detect Magic, Enlarge, Friends, Strength …) take the name of the SotSB spell
that adds them; a placeholder name (`spell nn`, a slot SotSB leaves unnamed) names nothing, so those show `EFFECT nn`.

**On Pools of Darkness** (`EffectLabels.PodTable`, set by `UsePod`; s202): PoD keeps SotSB's number for most ids, so
those keep SotSB's label. 35 ids run another routine (re/pod-effects.md; `PodEffects.Handlers*.cs`) and have their own:
weapon kinds halved (0x42, 0x43) and weapons below +3 / +4 halved (0x50, 0x51), the breaths (0x53–0x55, 0x5A, 0x60), thrown
lightning (0x5B), the fear aura (0x64) and the fear it lays (0x78 `AFRAID`), level drains (0x65, 0x66), the eye rays
(0x75), the fire ward (0x77), the mind shield (0x7B) and so on. Seen in the Client: a dragon's fear marks a member −1 in
the HUD.

**On The Dark Queen** (`EffectLabels.DqkTable`, picked by `PodModule.EffectLabelTable`; s237): 1 to 127 are Pools' ids with Pools' labels unless her routine
differs, 128 to 148 Death Knights' under new numbers, 149 to 215 her own (`re/dqk-effects.md`). No label comes from a spell's name; every id
that a shipped monster, item, spell or handler gives has one (`DqkEffectLabelTests`).

## PARTY HUD

**The strip.** A panel 128 × 200 pixels (16 text columns) the window draws beside the frame (`GoldBoxGame.SidePanels`): "PARTY", then per member (up to 8, the fight's monsters left out) three rows:
1. the name (cyan; white for the member whose turn or pick it is; light red out of play), a magenta D when levels are
   drained (0x74 > 0; 255, which every monster record holds, counts as none), the good effects' count (+n, green) and
   the bad ones' (-n, red). Resistances (a race's lasting traits, as a dwarf's saving-throw bonuses) are not counted;
2. an HP bar (green from half, yellow from a quarter, red below; 0x11B of 0x32) and HP / maximum;
3. `NEXT n`: the experience still needed for the next level, for the class nearest it; `TRAIN` when there is enough;
   `MAX` when no class can rise; and `Ln/m`: that class's level and the race's limit for it.

The next level is read from the program's experience table (DS:409B, `TrainingTables.Threshold`) and race limits
(START 0x3AF7, `LevelStats.RaceLimitStops`): a class is skipped when the limit stops it or its next threshold is not
above 0 (past the table). The limit shown is the lowest level from the current one up at which START 0x3AF7 stops the
class with the member's Strength, tried on a copy of the record. Unlike GBC's meter (which ignores race limits) the
limit is shown. The hall's own check (`TrainingHall.Check`) is not used: it caps the experience it finds, a write.
On Curse (s140; before, the row was empty there) the same reading by Curse's hall test (`NextLevel.OfCotab`):
`CotabTraining.Trainable`'s rule (`tpov_00a7:4d07`: the race limits `AtRaceLimit` by race, Strength and Intelligence,
the experience DS:4293 `XpFor`) from the kit the module carries (`CotabProgram.FromContent`, `ClientResources.NextLevelOf`).
On SotSB (s160; before, the row was empty there) by SotSB's hall test (`NextLevel.OfSotsb`): `tpov_00ef:4a8e`'s rule
(`SotsbTraining.AtRaceLimit`: exact level tests by race 0x6B, Strength and Intelligence; the experience DS:5064 +
0xBB·class + 4·level, `SotsbTraining.ExperienceFor`) over the seven classes 0x111–0x117 against the experience
0x12C, from the start menu's data segment (`SotsbProgram.StartMenuSegment`: the folder's START.EXE or the module's
rebuilt one); read only (the hall's experience cut is not made). Xvfb s160, save B: the paladin at 8 with 202,750
EP shows `NEXT 147251` (350,001 for 9). The page's level line reads the layout's class count (it threw on SotSB's
seven-class record).
On PoD (s202) by PoD's hall test (`NextLevel.OfPod`, `PodTraining.AtRaceLimit` / `ExperienceFor`) on the module's tables;
level 40, every class's top, shows MAX and is not given as a race limit. PoD's record has no count of drained levels: the D
mark sums each class's level before the drain (0x15F + class) less its level now.

**Placement.** The strip is the first of the window's side panels (`GoldBoxGame.SidePanels`), the
automap panel the second. Every panel that gives a picture is drawn to the right of the frame, side by side in that
order, at the frame's scale and height (4:3 stretch too), as many as fit across the window at the scale the frame alone
would get (`GoldBoxGame.PanelLayout`): with SHRINK TO FIT off (below) a panel never makes the game smaller, and with both on in a window too narrow
for both only the strip shows. Frame and panels are centred together. With no room, or the option off, the frame is
laid out alone. **Room for panels** (`GoldBoxGame.MakeRoomForPanels`, the decision in `PanelRoom.Widen`; a
decision, ours): whenever a switched-on panel that had nothing to show gets a picture (at the start, PARTY HUD or
AUTOMAP PANEL switched on, the strip's first member at the party menu, the automap panel after Begin or a Load, a
panel coming back after the party menu), the window is widened so the frame and every panel with a picture fit at the
start's scale; only ever wider, SHRINK TO FIT or not. Nothing else widens it, so a window the player made narrower
stays so until a panel appears again. Panels side
by side rather than stacked: both are 200 rows tall at the frame's scale, so stacking would halve one of them.

**At the party menu** (the start-up menu, and the one that opens after a wipe, standard since s207) the strip shows
that menu's party, and the automap panel nothing (decision, ours): the game in memory there is none, or the
destroyed one, whose dead party the strip must not show. An empty menu party shows no strip; each Add
or Create shows the member at once; Begin or a Load shows the game's party again (`PartyHud.PartyShown`, the menu's
flow kept in `Program.cs` while that menu is in front). The training hall shows the game's own party and map.

**SHRINK TO FIT** (OPTIONS page, DISPLAY group; setting `ShrinkToFit`, OFF / ON, default ON since s207; user decision; ours,
no original has panels): with it off, the placement above. With it on, when the rule above already shows
every panel that is switched on, nothing changes either. Otherwise the frame and **all** those panels are scaled down
together, as one picture 320 + the panels' widths across and the frame's height (200, or 240 under the 4:3 stretch)
tall, centred in the window (`GoldBoxGame.Layout`):

| SCALING | Shrunk to |
|---|---|
| ORIGINAL | the largest whole multiple s ≥ 1 at which the group fits; frame and panels at s, sharp pixels. When even s = 1 does not fit (a window under 448 / 520 / 648 pixels across, or under 200 / 240 rows), the off rule: panels that don't fit are left out (the frame never goes below one window pixel a frame pixel). |
| FILL, SMOOTH | the largest size with the group's aspect kept (fractional); each part's width rounded down, so frame and panels share one scale (with FILL's sharp or SMOOTH's filtered sampling, panels too). |
| SCALE2X, SCALE3X | as SMOOTH (the scaler works on the frame only; the panels are filtered as the frame is). |

The 4:3 stretch works with each: the group is 240 rows tall and the panels' 200 rows are drawn at the frame's height,
as with the option off. Examples: 1920 × 1080, ORIGINAL, PARTY HUD only: off the frame at scale 5 alone; on frame and
strip at scale 4 (1792 × 800). Both panels: scale 2 (1296 × 400). 1280 × 720, both: scale 1. SMOOTH at 1920 × 1080,
both: 1919 × 592. The window is widened by the rule above ("Room for panels"), whether the option is on or off. The panels stay draw-only; mouse clicks map through the frame's drawn rectangle at whatever size it has
(`GoldBoxGame.FramePoint`), and a click on a panel reaches no screen. Tests: `tests/GoldBox.Client.Tests/ShrinkToFitTests.cs`
(off equals the placement rule above over a sweep of windows × panel sets × scalings × 4:3; on fits every panel, centred,
never above the frame-alone size; clicks).

**The page.** When the window has no room (a maximised 16:10 or 4:3 window), or to see more, `PartyInfo` opens the
party as a page: per member the name and class levels, HP, AC, experience, the next-level line and the limit, then the
drained levels and the effects by name. Any of Cancel, Confirm, the info key, Controls or a click closes it.

## Checked

- Tests: a fight (save A, the goblins behind the Slums door, a fixed seed) played twice with the same answers, Done →
  Guard for the first twelve menus, then everyone on Quick; in the second run the page is opened at every request
  (Tab, pad Y and the panel click in turn), paged, switched to the map, hovered and closed by Escape or a right click.
  Every request in the same order, every creature's record and effects, the map positions, the rounds and the random
  generator's seed and draw count are equal. (A probe that drew one random number per page draw failed it.) With the
  option off, Tab, Y and the panel click do nothing new. The party HUD and page read the party without changing a
  byte; race limits against START 0x3AF7's cases; the strip's size beside the frame.
- Client on Xvfb (DOS art, save A and a four-orc fight copy from `fight_save.py`): the strip beside the frame at
  scale 3 (window 1344 × 600), live HP during the fight; the combat page from Tab (menu and Move), pad Y, pad D-pad /
  A / B, a click on the panel's name, mouse hover and clicks on the map list and the bottom words, right click back;
  the party page from Tab and a right click on the party list. The OPTIONS page from fresh settings: the INFO group's
  two rows OFF with their help lines; PARTY HUD switched on by keyboard widened the window (960 → 1344) and showed the
  strip, off removed it and centred the frame again; COMBAT INFO switched by a mouse click; with it off, Tab in a fight
  did nothing. At scale 2 with PARTY HUD and AUTOMAP PANEL on: frame, strip and automap side by side (1296 × 400); at
  scale 3 in a 1910-wide window only the strip fits, so only it shows. Under Best art the strip and page look the same.
  The Guide button was not checked live (another virtual pad held the first pad slot); the unit test covers
  `ActionInput`'s mapping only, not whether SDL reports the virtual pad's mode button as Guide.
- Party menu on Xvfb (DOS art, scale 2): save B of `por_test_saves.py` (one step: DAMAGE kills everyone) with
  AFTER DEFEAT: PARTY MENU: the strip lived through the DAMAGE lines (each name light red at 0 HP) and the wipe window;
  the party menu after it has no strip and no automap panel, the frame centred alone; Add (pad A) of a roster character put it on the strip. At the start-up menu with
  PARTY HUD on (window 640 × 400): Add by mouse widened the window to 896 and showed the strip. With PARTY HUD off and
  one member added: the OPTIONS page from F1 and a click on OPTIONS, the pad's D-pad to PARTY HUD, a mouse click
  switched it on: the window widened to 896 with the strip at once; off by Enter and on by pad A in a wide window
  removed and brought back the strip. In the training hall (save C) Remove took each member off the strip. From the
  start-up menu (window 640): Load of J widened it to 1296 with J's party on the strip (the first member white) and
  the automap panel back; Add then Begin kept the member on the strip, white, in the game.
  Room for panels: start-up menu 640 wide; Add by pad: 896 (frame and strip); Begin by a mouse
  click on BEGIN ADVENTURING: 1296 with the automap panel; the window then made 900 wide by hand stayed 900. Save A
  with both panels off (640): AUTOMAP PANEL on by pad A: 1040 with the panel; PARTY HUD on by Enter: 1296 with both.
  Test: `ShrinkToFitTests.The_window_makes_room_only_when_a_panel_gets_a_picture`.
  Test: `InfoPanelsGameTests.At_the_party_menu_the_hud_shows_that_menus_party_not_the_destroyed_games`.
- SHRINK TO FIT on Xvfb (save A, PARTY HUD and AUTOMAP PANEL on, window sized to the screen with
  `XVFB_SCREEN`): 1920 × 1080 ORIGINAL off: the frame alone at scale 5; switched on by a mouse click on the OPTIONS
  page: frame, strip and automap at scale 2, centred, at once. 1280 × 720 ORIGINAL: off scale 3 alone, on scale 1 with
  both. 1024 × 768 SMOOTH with the 4:3 stretch: off the frame fills the window, on 1023 × 379 with both. The row
  switched by keyboard (Enter), the virtual pad (A, twice) and the mouse. Mouse in the shrunk frame: the OPTIONS rows
  hover and click on the right row at the new size, a right click on the party list (ORIGINAL scale 2 and SMOOTH
  fractional) opens the party page, a right click on the strip does nothing.
