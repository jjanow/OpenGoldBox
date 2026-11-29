# Info panels: COMBAT INFO and PARTY HUD (phase 6, lanes C and D)

Two read-only options in the OPTIONS page's **INFO** group. Both come from the Gold Box Companion (GBC 5 "Combat
aids" and GBC 1 "HUD", `docs/re/gbc-features.md`). **No original Gold Box game has either**: no program was ported, the
behaviour and layout are ours, modelled on GBC's lists. Both only read the engine's live records; they never write a
byte, draw a random number or answer a request of the game. Off (the default) is the original: the program's own
screens only, every key and click as before.

| Option | Values | Default | Setting (`client.json`) |
|---|---|---|---|
| COMBAT INFO | OFF / ON | OFF | `CombatInfo` |
| PARTY HUD | OFF / ON | OFF | `PartyHud` |

The DISPLAY group's SHRINK TO FIT (`ShrinkToFit`, "Placement" below) decides what happens when the panels don't fit.

Code: `src/GoldBox.Client/ClientSettings.Info.cs`, `SettingToggle.Info.cs`, `Screens/CombatInfoScreen.cs`,
`Screens/PartyHud.cs` (strip, page), `Screens/InfoPanels.cs` (the explore screen's hook),
`Play/CreatureFacts.cs` (what is read, effect labels, next level). Tests: `tests/GoldBox.Client.Tests/InfoPanelsTests.cs`.

## Input

| Action | Keyboard | Pad | Mouse |
|---|---|---|---|
| `CombatInfo` (in a fight) | Tab | Y | left click on the status panel's name row (row 1, columns 23–38) |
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

### Effect labels (ours)

The program has no table of effect names: it prints a spell's message when an effect lands and nothing after. The
labels (`EffectLabels`, at most 14 characters) say what each id's handler does, from the handler tables in
`docs/re/spells-effects.md` ("Handlers 1–72", "Handlers 73–139"); ids not listed show as `EFFECT nn`. Good (green):
helps its carrier; bad (red): harms it; neutral (grey): a monster's attack or aura (it acts on others), Animate Dead,
Prayer (its sign depends on the side). Held = effect 0x34 (Hold Person's table entry and the paralysing attacks,
handlers 67–69; checked against the player's spell table in the tests), asleep = 0x35 (Sleep), helpless = START
0x1713's list (0x1F, 0x33, 0x34, 0x35). Id 125 is labelled `NO CHARM ETC.`: charm, sleep, paralysis and poison. `[?]`: 12 / 38 share one handler (Enlarge or Strength: both
labelled by the id), 34 is handlers 43 + 44 (whether it is a disease is not settled), 57 (Charisma loss, then status 8:
which effect gives it), 115 (which weapons, by the base table's byte 7).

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

**Placement.** The strip is the first of the window's side panels (`GoldBoxGame.SidePanels`, lane B's hook), the
automap panel the second. Every panel that gives a picture is drawn to the right of the frame, side by side in that
order, at the frame's scale and height (4:3 stretch too), as many as fit across the window at the scale the frame alone
would get (`GoldBoxGame.PanelLayout`): with SHRINK TO FIT off (below) a panel never makes the game smaller, and with both on in a window too narrow
for both only the strip shows. Frame and panels are centred together. With no room, or the option off, the frame is
laid out as before. The Client opens its window wide enough for the panels shown at the start while PARTY HUD is on,
and widens it when the option is switched on (`GoldBoxGame.MakeRoomForPanels`; only ever wider). Panels side by side
rather than stacked: both are 200 rows tall at the frame's scale, so stacking would halve one of them.

**SHRINK TO FIT** (OPTIONS page, DISPLAY group; setting `ShrinkToFit`, OFF / ON, default OFF; s77 decision 5; ours,
no original has panels): with it off, the placement above, unchanged. With it on, when the rule above already shows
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
both: 1919 × 592. The window is still only widened by the start's rule (`MakeRoomForPanels`), whether the option is on
or off. The panels stay draw-only; mouse clicks map through the frame's drawn rectangle at whatever size it has
(`GoldBoxGame.FramePoint`), and a click on a panel reaches no screen. Tests: `tests/GoldBox.Client.Tests/ShrinkToFitTests.cs`
(off equals the s76 arithmetic over a sweep of windows × panel sets × scalings × 4:3; on fits every panel, centred,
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
- Client on Xvfb (s75, DOS art, save A and a four-orc fight copy from `fight_save.py`): the strip beside the frame at
  scale 3 (window 1344 × 600), live HP during the fight; the combat page from Tab (menu and Move), pad Y, pad D-pad /
  A / B, a click on the panel's name, mouse hover and clicks on the map list and the bottom words, right click back;
  the party page from Tab and a right click on the party list. The OPTIONS page from fresh settings: the INFO group's
  two rows OFF with their help lines; PARTY HUD switched on by keyboard widened the window (960 → 1344) and showed the
  strip, off removed it and centred the frame again; COMBAT INFO switched by a mouse click; with it off, Tab in a fight
  did nothing. At scale 2 with PARTY HUD and AUTOMAP PANEL on: frame, strip and automap side by side (1296 × 400); at
  scale 3 in a 1910-wide window only the strip fits, so only it shows. Under Best art the strip and page look the same.
  The Guide button was not checked live (other lanes' virtual pads held the first pad slot); the unit test covers
  `ActionInput`'s mapping only, not whether SDL reports the virtual pad's mode button as Guide.
- SHRINK TO FIT on Xvfb (s78, save A, PARTY HUD and AUTOMAP PANEL on, window sized to the screen with
  `XVFB_SCREEN`): 1920 × 1080 ORIGINAL off: the frame alone at scale 5; switched on by a mouse click on the OPTIONS
  page: frame, strip and automap at scale 2, centred, at once. 1280 × 720 ORIGINAL: off scale 3 alone, on scale 1 with
  both. 1024 × 768 SMOOTH with the 4:3 stretch: off the frame fills the window, on 1023 × 379 with both. The row
  switched by keyboard (Enter), the virtual pad (A, twice) and the mouse. Mouse in the shrunk frame: the OPTIONS rows
  hover and click on the right row at the new size, a right click on the party list (ORIGINAL scale 2 and SMOOTH
  fractional) opens the party page, a right click on the strip does nothing.
