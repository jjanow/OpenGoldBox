# SotSB G9 gate: the open unknowns that change play (s160, sorted)

PLAN step 2, G9: every unknown marker in the SotSB specs and code is sorted as **play** (changes rules, outcomes or
what a key does: settle it or list it as a known gap) or **not play** (display, emulator artifacts, unreachable or
degenerate states, survey notes), by the s126 rule (`decisions.md`). The model is Curse's `cotab-g9-gate.md`.
Part A: the party, the fight, camp, after combat, the party tools. Part B: menus, screens, saves, town, view.

## Part A

Scope: the `[?]` markers of `sotsb-party.md` (65 lines at the start; 12 lines still hold the mark: the spec's
convention line, the "Open" heading, one "s156 `[?]` settled" mention and the nine handed to Part B below), the
SotSB code files about the party, the fight, camp, effects, treasure and the party tools (`grep -rn '\[?\]' src |
grep -i sotsb` less the menu / screen / save / title / music / view files: 127 lines at the start, 111 left, nearly
all the diagnostics of the classes below, kept as Curse's gate keeps them), and backlog step 2's after-combat, camp
and party-tools items. `EclAreaLoopRules`' and the PROGRAM opcode's SotSB markers are the area loop's (Part B).

### Settled s160 (read and ported, or read and matched)

- **The fight's casting time** (`tpov_00c9:2558`, the menu's and the AI's cast; play, ported): a spell begun with a
  casting time puts the caster back into the turn order by its new initiative (each later slot with a higher
  initiative, or an equal one and 1d2 = 1, moves up one; DS:8F4A − 1). The engine left the creature in its slot and
  went on to the next one, so the caster got no second turn in that round. `Fight.PostponeSotsb`; `SotsbFightLoopTests` (five cases; read
  and unit-tested, not run against the program).
- **The AI's move step** `tpov_0090:08ce` (play, ported): decompiled whole; the out-of-play / helpless end comes
  before the terrain check and nothing is tested after it (the port tested after the terrain, so a creature the
  terrain left helpless lost its remaining actions). `Fight.SotsbAiStepping`, `SotsbAiStepOrderTests`. The rest
  matched Curse's `:09d1` on SotSB's cells (s156 lane F3); not under the oracle.
- **DS:7D44 outside a fight** (Haste `tpov_00a4:1002` ages its target once and sets it): every effect engine of a
  running game now shares the game's cell (`PorGame.OutsideEffects`, `EclVm.Effects`, the camp's, the fight's;
  `SotsbAreaLoopTests`); the VM's and the outside engine had their own before.
- **After combat**: $4CF8 has no reader (its one store `tpov_0072:1320` is the only `+0x3F0` access; no script names
  it); $7EC7 is read only by scripts' `COMPARE [$7EC7], #128` (127 places), so the removal's 1 for a fled monster is not
  play; types 0x37–0x39 are the giants' boulders (ITEMS rows, word "Boulder"), the sweep `:13e9` matches the port;
  a rolled item's missing name text is rebuilt on every naming (`tpov_0151:0438` writes the item's own +0 string from
  its words), so it is never read back. `:17b8`'s "not compared under emulation" was stale (`sotsb_after_oracle.py`).
- **Camp**: the effect timeout's flag count [DS:67CA] + 0x67C is $7F3E, the party size (`tpov_010c:0000`); the
  timeout was read s157 (the "not read" line was stale). Fix's second rest and cures: run in the program's code under
  `sotsb_fix_oracle.py` (349 of 600 cases reach the second rest, 120 run cures after it), so DOSBox-X not reaching
  them leaves nothing open.

- **Read, settled in the text** (the spec answered itself or a reading of s160 closed it; `sotsb-party.md` in place):
  DS:87D7 is the movement (read by `tpov_0151:25ea`), DS:8DC7 the round counter, DS:8D99 the item-cast flag; DS:8E23
  is never written (two compares only), so the lure never acts; DS:A4D5 has no reader (LOADMON's count, cleared at
  `tpov_0050:131e`); DS:8F4A − 1 is the slot run again; the fight start `:10dc` / `:1564`, the turn `:089e`, the end
  of round, the team count and the drop list `tpov_0145:13e9` run whole under the fight-start, round, flee and attack
  oracles; the third cloud list's kept terrain (`:5e1b`–`:5fcd`, s157); handler 0x42 is the ported swallow; Aim's walk
  `tpov_00c9:302d` tests bodies as the cure test (0x1E / 0x1C, the last matching entry); SotSB's Dimension Door (83)
  has AI priority 0, so the AI never picks it, and the player's aim passes "creature target = spell ≠ 0x53";
  CHKPARTY's residue average is never read (each later use of the cell, in address order within its block, stores
  first; the cells are the scripts' scratch cells) and selectors 0xCD / 0xCE are
  unused by the scripts (only $7C72, $7CA7, $7CD0); the THAC0 modifier cells $7F70–$7F72 are only cleared by the
  program and no script writes them; CLOCK is `tpov_010c:033b(unit = operand 2, count = operand 1)` (`tpov_0050:312c` and
  `:033b` decompiled s160), the clock read s155 / s157; FINDITEM's byte 0x2E is the item type.
- **Original bugs, fixed and logged** (`original-bugs.md`): effect 0x61's unset local at Constitution 3 (as 0x5E's);
  DAMAGE outside a fight running the saving-throw effects on the last fight's cells (the engine clears them).

- **Handed over by Part B (s160, after the merge)**:
  - **Random treasure** (play, ported): SotSB's TREASURE `tpov_0050:1e3d` has its own type roll and its own maker
    `tpov_013c:10f2` (Ghidra's `FUN_4dd4_1133` / `_160a` / `_1802` / `_1873` are pieces of it); the engine ran PoR's
    roll and maker on 63-byte records, and the SotSB folder gave it no random item array. The array's count is
    **seven rows** (1..0x31). `SotsbTreasureMaker`, `EncounterHost.Treasure`; the array rebuilt from
    `rules/randomItems.json` when the content has no program DS (`PorEncounterData`); checked under
    `sotsb_treasure_oracle.py`, 600 cases, every record and RandSeed equal (`SotsbTreasureProgramTests`).
    `sotsb-town.md` §3 "Random treasure".
  - **The combat map's terrain count**: 31 (the arena's highest terrain is 0x1E; entries 0x1D / 0x1E are the bytes the
    program reads there, icon size 0's row, cost 1 as the other cloud and body types). `rules/combatMap.json` already
    writes 31.
  - **$4CF5's readers**: the award `tpov_0072:0338` and the summary `:0af2` (both ported, `AfterCombat`); cleared at
    `:1990`; ECL1 block 16 sets and clears it. No other `+0x3EA` access.
  - **The handlers' target pick outside a fight** (`EffectHandlers.SotsbCalls.Pick`, `tpov_0113:1253`): not play,
    unreachable. The pickers are effects 0x3A, 0x46, 0x50, 0x51 and the breaths 0x53 / 0x68, all trigger class 14,
    which only the AI's move / attack `tpov_0090:0cd6` dispatches (the class dispatcher's 29 callers read s160); the
    four return at once on a removal; only monsters carry them (MON1SPC blocks 0, 4–8, 20, 33, 42, 46, 93, all with 0
    minutes), freed with the fight. The camp cast's own pick `:1253` is ported (s157).

### Read and ported, not run against the program (listed checks, no known difference)

- The casting-time reinsertion `Fight.PostponeSotsb` (`tpov_00c9:2558`) and the AI step's order (`tpov_0090:08ce`):
  unit tests from the decompilation.
- The terrain check `tpov_0145:0c52` (`EffectHandlers.TerrainSotsb`): read s154 / s155; every oracle that reaches it
  traps it. It decides Stinking Cloud and Cloudkill squares, including the dungeon arena's feature cells (0x1A centre,
  0x1B neighbours, which act as Cloudkill: death at highest level 0–4): those are reachable, map 48 (GEO2) has six
  squares with the event bit 0x40 the arena builder `tpov_0097:0084` reads, and the arena itself is matched under
  `sotsb_fightstart_oracle.py` (marked squares included). A `sotsb_round_oracle.py` kind running `:0c52` whole would
  close it.

### Known gaps (play)

No unread behaviour left in Part A; the two routines above are ported from their reading but not yet confirmed under
emulation.

### Handed to Part B (markers in `sotsb-party.md`, menus / screens / view)

§4a: $4C38's writers, the backdrop routine's bodies, A's string test against DS:A5E6, the two-menu command line;
§8: the Items page opened from the turn menu's U (not checked on DOSBox-X), the "already listed" line for the
program's two (CS:1F74 / CS:1F8A), the member pick's key set, the View and Use screens (`tpov_0100:0d0f` / `:136a`)
not compared with Curse's; §10: Curse's recolour `tpov_012a:01d0`. Also the area loop's SotSB notes in
`EclAreaLoopRules` and the PROGRAM opcode's.

### Not play

- **Nil records and missing other creatures** (handlers and spell routines that read 0000:xxxx: `EffectHandlers.Sotsb*`
  "with a nil record", "no target", "picked no target", "no other creature"; `FightSpells.SotsbRoutines2`'s nil
  pointers; Dispel Magic's nil record; `SotsbScrolls`' copy from nil): degenerate states, the engine does nothing.
- **Stack residue** (unset locals the program adds or returns): the casting level of a class byte no spell has
  (`SotsbCastingLevel`, `FightSpells.Sotsb`), spell 59's unset code at Strength 21+, the strength code past 25,
  Constitution outside the tables (`SotsbModify`, `SotsbAbilities` with no class level: a divide by zero), the body
  search's unset index (logged: "the body search with an unset index"), the swallow's same search.
- **A host without a part** (headless or module runs): "needs the combat map / the fight / the target list",
  "without its record", the recalculation without the program's data segment, item handler kind 1 without the gain
  rows, the class-12 hook not wired, ROB without the unready hook, the area search with fewer than two entries.
- **Unreachable branches**: handler or spell-routine ids outside SotSB's tables (every table id is ported:
  `sotsb-party.md` §6, `sotsb-spells.md` §7), the cone's area branch (width 0xFF: no caller found), the target pick
  outside a fight (only the gaze / breath handlers pick, in fights), outdoor arenas ($4BE6 is never 0), the fight
  menu's Y / T (the menu routine never returns them), a placement past row 24.
- **Display, text and survey notes**: the panel redraw `tpov_0151:0c8f`, the spell routines' message texts kept as
  Curse's keys, the camp's display flags DS:8A88, the fight palette routine, the 0xF2 / 0x15E flag names, the
  terrain-skip byte's name, the readied-weight cell DS:64DA (no reader: only the
  recalculation's two stores), the item class bits' count in the module, a
  routine's caller unresolved by the analysis, the record bytes no routine reads.
- **Ported as the program computes, intent unread**: the stat recalculation's thrice-tested 0x11A, the thief save row
  test, the temple's Constitution rule (all matched under their oracles).

- **Party tools**: a record edited above its class's experience-table end rising with another class: only an edited
  record reaches it, and the tool is our option (LEVEL UP stops at the class's last level, `SotsbPartyTools.LastLevel`).
- **Scribe "on impossible bytes"** (backlog, s157): the note's source was not found (no spec, log, test or oracle
  line says "impossible"). Read as the scribe oracle's method: its 900 cases are random 67-byte item records (bytes no
  game makes), all equal to the program's run; nothing on reachable bytes is open. Unidentified otherwise.

## Part B: menus, screens, saves, spells, town, view, tables, survey

Scope: the `[?]` lines of `sotsb-save.md`, `sotsb-spells.md`, `sotsb-start-menu.md`, `sotsb-town.md`,
`sotsb-view3d.md`, `sotsb-program-tables.md`, `sotsb-difficulty.md`, `survey-sotsb.md` (122 lines at the start,
`grep -c`) and the
SotSB code markers about menus, screens, saves, spells, town and view; backlog step 2's command-line, screen, s158
and music items.

### Settled s160 (Part B)

- **The menu helper's three ECL callers** (`tpov_0050:1183` / `:2511` / `:2c0e`): HMENU, ENCMENU and PARLEY (survey
  table rows 2B / 29 / 2C). ENCMENU and PARLEY call the helper `tpov_007d:193e` too, so an extended key picks a member
  and the menu runs again; Curse's ENCMENU / PARLEY do the same (`tpov_003c:20bd` / `:27b7` call `tpov_004c:17aa`),
  and Curse's ENCMENU is PoR's 0x2C3E with the same helper call (`cotab-ecl.md` row 29; PoR's ledger lists the
  encounter unit among 0x8B57's callers; por13's project is not on disk, not re-read). The Client's encounter and
  parley menus did not pick members in any game: ported for the DOS art (`ClientPlayer.MenuHelperLoop`; tests
  `Encounter_and_parley_menus_pass_extended_keys_to_the_party_selection` (PoR), `Parleys_menu_picks_a_member_with_up`
  (SotSB)). Not under the Amiga art: the Amiga's ENCMENU / PARLEY menus are not read (no callers of hunk 4 +0x1910
  found by xrefs), so they keep the plain menu `[?]` (G8 / Amiga lanes).
- **A's string test against DS:A5E6** (`tpov_00d6:08c3`, A with $4BFB ≠ 0): `root:dc9e` is Turbo Pascal's ParamStr (decompiled: index 0 the program
  path from the environment, else the command-line word), compared with
  DS:A5E6, the developer word that also skips the copy-protection question and arms J (`sotsb-start-menu.md` §1, §2).
  Reachable only with the developer's command-line word: not play, a known gap for a debug mode (as Curse's DS:75A1).
- **The redraw's $4C38 check**: ported s156 (`EclAreaLoopRules.SecondViewFlag` = $4C38 in `AreaLoop.Draws3D`,
  `SotsbViewRedrawTests`); the §4a line "the engine tests $4BE6 only" in `sotsb-party.md` is stale (Part A's file).
  $4C38's writers are the scripts' (the VM cell); its meaning beyond "draw the 3D view" is a name only.
- **$4CFD** (`AreaMapOnCell`): read and ported s157 (`AreaLoop.AreaMapKept`, `AutomapStateTests`), not confirmed on
  DOSBox-X. The stitched areas that write a pair (blocks 32, 48–51, 80–82) also write $4BFB = 1 on entry
  (`docs/automap.md` "Stitched areas"); the A command tests $4BFB alone. It decides only whether the map is drawn:
  display, not play.
- **The menu routine on a mouse click (DS:A603)**: the original's mouse buttons (left = Return, right = Escape,
  root:7083; the menu routine's own click branch not read) against the Client's own mouse scheme; the keys are
  matched. Input device, not play.
- **Message holds outside a fight / a Load and the game speed**: the Loader `tpov_00f8:2813` sets DS:67D6 from
  $4BFC, so a Load restores the speed; the hold root:5ff7 = Delay(speed × 100) ms is the Client's 0.4 s at speed 4.
  `root:5ff7` is Delay(DS:67D6 × 100) alone (decompiled; no key test). DOSBox-X's ~0.15 s: cause not determined
  (Turbo Pascal's start-up Delay calibration is the likely one); timing, not play (b).
- **The cast pose's zero hold at low cycles**: no Delay, key or tick wait in the code between `:1647` and the
  flight; the grab's length is machine time (b).
- **The scroll read's "oops!" line** (a 1d100 roll): the roll and the line are ported (`CampCast.UseItemSotsb`,
  `CombatPlayer`: CS:27B0); only the frame was not caught. Display.
- **Memorize's list frame** (the list routine's argument 2, root:1d8e): not read; the Client keeps the rule. Display.
- **Spell routines that push several lines** (or a bare "is "): keep Curse's text keys. Text, not play.
- **Saves** (`sotsb-save.md`): the writer's gate `tpov_00f8:04f3` read (the disk gate: the save path's file test,
  insert-disk prompt, DOS error lines; machine side (b)); the camp save's game mode: the camp menu sets DS:67E7 = 2
  (`tpov_00e1:30ec`), the Client wrote the explore mode: ported (`ClientPlayer.SaveSotsb`, test
  `A_camp_save_holds_the_camps_game_mode`; the fixture save B, made in camp on DOSBox-X, holds mode 2 and
  previous mode 4); the start menu's own DS:67E7 writes (`tpov_00ef:01b3`, `:05c7`) are left as they are `[?]`; the roster stem `root:6a4a` re-read (Curse's ten characters, DS:0B36);
  the roster writer `tpov_00f8:0da0` calls the menu, root:6931 and the yes/no `tpov_016b:1885` (Curse's shape;
  Curse's callees not pulled, 6931 not decompiled `[?]`); DS:64DA has no reader (xrefs); the
  recalculation cells are carried by a module (`rules/recalc.json`) and the slot gains by `rules/levelStats.json`
  (stale markers); bundles' pieces in the camp's scribing and its scroll-byte reset ported s157 (stale markers); the
  items unit's other `:2141` callers are Create / Modify's page, Trade and the carry test, all ported. Names only
  (ported as computed): 0x1A1, 0x11E, the 0xEF / 0x6B level test, the 0x11A slip. Display: DS:67ED's picture
  load, the non-NPC icon `:09ca`, the writer's text window. `PorGame.CampSaveSotsb` has no caller (the count runs
  in `SotsbCampSaveCount` on the key): left as it is.
- **Town** (`sotsb-town.md`): the vault's item deposit is ported (View's Deposit in mode 8, s157; stale marker); the
  shop's View / Take / Pool / Share are the routines compared at the loot and the vault (`tpov_0100:0d0f`,
  `tpov_013c:0da4` / `:0581` / `:06a1`, retrore callees of both menus); the training hall's learn list is
  oracle-checked (only its frame and the Congratulations page not caught: display); the temple's Raise rule ported as
  computed (name only); Home / End in Order's Place are extra Client keys; a party of one's Drop quits to DOS (the member removal `tpov_00ef:38a4`, then Halt).
  Display: Display `:158d`, the HP colours after an HP patch, the coin kinds' two spaces in Take (the coin word's own
  trailing space, matched s157). Part A's, pointed to in place: Fix's second rest, $4CF5, $4CF8, the types
  0x37–0x39, a rolled item's name string.
- **DIV's remainder** (found by this sort, s160): SotSB's ADD…MUL handler `tpov_0050:0149` (OVR 0xD54) stores
  v1 mod v2 in $7F3F (view byte 0x67E) before the quotient, as Curse's; the SotSB profile had no remainder cell.
  Ported (`EclProfiles.Sotsb13.AreaLoop.DivRemainderCell`, test `SotsbAreaLoopTests.Div_stores_the_remainder_in_7F3F`).
- **Start menu** (`sotsb-start-menu.md`): Escape at the yes/no `tpov_016b:1885` (read: the loop ends only on Y or N,
  set CS:1865) does nothing; the Client's Cancel = No is its own convention, as on PoR (`combat-menu.md`). The
  Curse import's race 0 / 6 → 7 is the program's mapping (SotSB has no half-orc). Display: the frame symbols, the
  icon editor, the rolled page's art, the icon page's background. Input: the mouse paths (DS:A603). Timing: the
  title menu's 10 s with music on (b). Unreachable: Con outside 3..19.
- **View** (`sotsb-view3d.md`, `EclAreaLoopRules`, `EclVm`): the area-loop rules marked "SotSB not read" were set
  since s127 / s156 (stale); the switch's entry redraw test (`tpov_0050:3c5c`: DS:59B7, DS:67E8 / 67E7) read s160,
  display. Display: the wall-set slot notes, block 202, the big picture DS:8DB6, the EGA sky bands, the sky latch,
  the CGA branch (no CGA mode), the 3D draw's 88 × 88 (`AreaLoop`), `SotsbPictures`' layout branches.
  Unreachable: set 0 as 10.
- **Spells** (`sotsb-spells.md`): every id 1..117 is modelled and oracle-clean (`PinnedModelled`; §7's "open" list
  and spell 20's "no twin" were stale); 113's fight branch read and ported, not oracle-checked; the cone's width
  0xFF branch has no caller; +0x6C 0 / 8 / 12 is stack residue; a bundle count out of step with its chain is a
  damaged record. Text only: Fire Shield's mapping, the keys left out of the program-text tables.
- **Tables** (`sotsb-program-tables.md`): the cast-class codes are read with the spells; the item-word bound and
  the 0x11E save row are names / ported as computed. **The thief race row 6** (SotSB's Human) holds Curse's
  Half-Orc adjustments: the port reads the program's table (parity, `SotsbRecalc`); whether to fix it as an original
  bug is a play question (report). The random-items count and the combat map's terrain count: settled in Part A.
- **Screens (backlog)**: the save list's clock rows (`SaveBook.DescribeSotsb`: SotSB's clock words in Curse's
  order, year limit 100; tested on the shipped save) and Fire Shield's cold line (the engine gives both letters the
  spell's line: `sotsb-spells.md` §15): display. The coin kinds' two spaces and the HP colours: in the Town line.
- **Difficulty**: SotSB's Space in the level menu has Escape / pad B as the Client's same answer: input only.
- **Survey** (`survey-sotsb.md`): §10–§11 are the s155–s156 record; their markers were stale (CLOCK is
  `tpov_010c:033b`, ported with the year carry; DESTROY ITEMS' unready and recalculation wired; PROGRAM 0 is the
  start menu as the hall; the camp's vectors 2 / 3 run by the VM; the s156 refusals ported since), unreachable
  (LOADCHAR's removal; the special reads no byte writes), display (ADD EP's message, CALL $6803, CLEARBOX's flags,
  the lit entry) or machine (disk prompts, the writer's room test). The let-go test's bundle branch read s160: it
  re-tests the bundle's own bytes each pass, so it never warns: the Client's let-go (no bundle branch) matches.
  Recolour: SotSB's frame draw has none (read s156): Curse's `tpov_012a:01d0` has no SotSB use. Left: the legend
  line and the later games' columns of the comparison tables (not SotSB).

### Code markers (Part B's split)

Split rule: a code marker is Part B's when its file or its spec is a menu, screen, save, spell, town, view, table or
survey one; party, fight, camp engine, treasure, effect handlers and party tools are Part A's. Updated in place
s160: the clock (`IEclHost`, `AreaHost`), the save writer and roster stem (`SotsbSaveGame`, `PartyMenuFlow.Sotsb`,
`CampScreens`, `ClientPlayer` saves), the area-loop rules (`EclAreaLoopRules`, `EclVm`), the scribe walk, the item
class bits, `CotabItemHandler`'s SotSB note, the HUD's next level. The rest left in Part B's files are, by class:

- **Display**: `SotsbPictures` (layout branches DS:A4B8, root:19d0, CLEARBOX's flags), `AreaLoop`'s 88 × 88 view
  draw, `PorGame.Sotsb`'s draws not wired, `Program.cs`'s lit entry, the menu-list frame (`PartyMenuFlow`), the
  heal-list names' fallback (`VenueScreens.Sotsb`), `SotsbImporter`'s area names and derived views (the VM runs the
  scripts; the automap's stitched areas are a QoL item), the importer's "maps may miss what it loads" note.
- **Sound and timing**: `SotsbMusic` / `ClientAudio.Sotsb` (AdLib, CMS, Innovation, Covox: no synthesis), `SotsbTitle`'s
  music-on waits (read, not measured).
- **Degenerate or unreachable** (each a diagnostic where met): `SotsbNpcLoader`'s short block, `SotsbScrolls`' copy
  from nil, `SotsbModify`'s Con outside 3..19, the item handler or spell kit missing (`SotsbItemHandler`,
  `VenueScreens.Sotsb`'s no-engine fallbacks, the recalculation without its data segment in `PorGame`), the
  spell routines' nil records, stack residue and "needs the fight / combat map" diagnostics (`FightSpells.Sotsb*`;
  their fight-side rules are Part A's).
- **Names only (ported as computed)**: `SotsbTemple`'s Raise rule, `SotsbRecalc`'s 0x11A slip and DS:64DA,
  `SotsbSaveGame.LevelTest`.

### Left marked in the specs (36 lines, s160)

Each stays `[?]` because it is not read; every one is in a class above: display (view3d 5, start menu 3, town 2,
save 1, spells 1, survey 1), timing or input (start menu 2), text (spells 1, tables 1), Part A's (town 5, tables 3,
spells 1), the known gaps below (town 3), survey notes (5: the legend, the later games' columns, `ITM` / `SPC`,
block contents, DS:8F67 / 90AA, a level-test name).

### Known gaps and play questions (Part B)

- **The shop's Appraise** (`tpov_013c:19f2`, no Ghidra function there): not read; the Client runs PoR's / Curse's
  Appraise. Play (gem and jewel values): a gap to read with a function made there (or a byte compare with Curse's
  `tpov_00ba:1928`, 2,227 bytes).
- **The vault's pool after Exit** (DS:87AC stays): whether a later step clears it is not read; the Client keeps the
  program's state, so it matches either way; if nothing clears it, a later loot could show the vault's money again
  (a possible original bug, unconfirmed; the after-combat pool is Part A's).
- **The shop's and temple's Take in the Client** (`VenueScreens` "TAKE"): the plain `MoneyScreens.Take`, not the
  SotSB form the loot and the vault pass (Select / Exit lit by the shared cell, Return takes the lit word); the
  original runs the same `tpov_013c:0da4`, but with the shared cell at 2 over a two-word list, which is not read
  `[?]`. Keys and display only (the coins taken are the same).
- **ENCMENU / PARLEY under the Amiga art**: the member pick stays off (the Amiga's menus not read).
- **Handed to Part A** and settled there (s160): the random items, the terrain count, $4CF5, the handlers' pick
  outside a fight; $4CF8 / types 0x37–0x39 / a rolled item's name and the camp timeout's flag count were on Part A's
  list already. Delayed Blast's delay hook is wired by the Client
  (`CombatPlayer`); its "no delay entry" diagnostic is a headless fallback. The remaining "NOT IN THIS BUILD YET"
  paths are fallbacks with a hook missing (no program page, no coins, no hall).
- **Play question** (for the report): SotSB's thief table row 6 (Human by its name table) holds the Half-Orc's
  adjustments, so human thieves get them in the original; the port matches the program.

## Result

**s160:** every marker and backlog item is sorted (Part A, Part B). Spec marker lines left: `sotsb-party.md` 12,
`survey-sotsb.md` 8, the other `sotsb-*` specs 20 (display, timing, survey and diagnostic notes, each classed above).
**The gate is not closed yet.** Play items left before a SotSB release:
1. The shop's Appraise (`tpov_013c:19f2`), unread.
2. The vault's pool after Exit (DS:87AC): whether anything later clears it.
3. The shop's and temple's Take form in the Client (keys).
4. ENCMENU / PARLEY's member pick under the Amiga art.
5. Two routines ported from the decompilation, not yet run against the program: the casting-time re-entry
   (`tpov_00c9:2558`) and the AI step order (`tpov_0090:08ce`), plus the terrain check `tpov_0145:0c52`
   (a terrain-check kind in `sotsb_round_oracle.py`).
6. The user's question: human thieves carry the Half-Orc's thief-skill row (PLAN section 11).
