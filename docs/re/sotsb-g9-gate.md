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

### Run against the program s161 (were read and ported only)

All three run whole under `sotsb_round_oracle.py` (private fixtures `sotsb/program-v1.30/round-*.json`):
- The casting time `tpov_00c9:2558` (`FightSpells.CombatCastStep`, `Fight.PostponeSotsb`): `--postpone`, 1000 cases
  (orders of 1–0x47, ties, camp-only / cast now / begun), `SotsbPostponeProgramTests`: equal. s162: + 300 full
  orders of 0x48: past slot 0x48 the walk reads DS:8F4A–8F4D as slot 0x49 (a stray pointer: an original bug, fixed,
  the walk stops at slot 0x48; `original-bugs.md` "SotSB casting time past a full turn order").
- The terrain check `tpov_0145:0c52` (`EffectHandlers.TerrainSotsb`): `--terrain`, 1000 cases on a real map (0x1D,
  0x1B and the arena feature cells 0x1A / 0x1B; the scan and the caster search `:0b15` as they are),
  `SotsbMovesProgramTests.The_terrain_check_matches_tpov_0145_0c52`: equal. `:0b15` has Curse's off-by-one cell
  pairing (fixed as Curse's, `original-bugs.md` "Curse's cloud caster").
- The AI step `tpov_0090:08ce` (`MonsterAi.MoveStep`, the tail in `FightMoves.StepCotab`): `--aistep`, 1000 cases on a
  real map, the move `:06f7`, free attacks, flee and target search as they are, the terrain trapped and logged,
  `SotsbMovesProgramTests.The_AI_step_matches_tpov_0090_08ce`: equal after one fix: SotSB's Guard `tpov_0151:2e3b`
  (the AI's finish and the Done menu) sets +7 and its line only with combat +0x10 = 0 (`Fight.Guard`). Curse's
  Guard `tpov_00ed:2833` and PoR's START 0x3226 have no such test (s162: read, and Curse's run with +0x10 = 1 in
  `cotab_menu_oracle.py`'s Done cases: +7 = 1 and the line). s162: + 394 cases of a magic-user (+0x6C = 5) with body
  armour readied (+0x16D) or carried unreadied: the stay test's armour branch, equal.

### Known gaps (play)

No unread behaviour left in Part A; the routines that were ported from their reading only are run under emulation
(s161, above).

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
  (SotSB)). Under the Amiga art too (s161): the Amiga programs call their helpers through stubs Ghidra's xrefs do not
  follow (`jsr d16(a4)` into h1's `jmp abs.l` table in Curse and SotSB, a `jsr d16(pc)` stub in PoR's hunk 16), which
  is why s160 found no callers of PoR's hunk 4 +0x1910. Found from the menus' own strings ("Both sides wait.",
  "~HAUGHTY ~SLY …"): PoR's ENCMENU and PARLEY call stub hunk 16 +0x56B2 (→ hunk 4 +0x1910) at +0x3DBA and +0x4318
  (HMENU at +0x2DD6); Curse's (h0:1f8f8 ENCMENU, h0:1fd98 PARLEY) the helper h0:d74c; SotSB's (h0:200f0 in ENCMENU
  h0:1fdf8, h0:20590 in PARLEY h0:20532) the helper h0:11510, which is PoR's loop: the menu routine (h0:2a632, h0:2a81a
  in combat mode 3) with the digit flag, a flagged key → party list redraw h0:19196, the pick h0:24b6a, redraw, menu
  again; a capital, digit or (Return flag) Return answers its index. So the pick is on under the Amiga art
  (`partySelect: true`; test `CampPlayTests.Encounter_and_parley_menus_take_the_amiga_member_keys`). The SotSB Amiga
  pick h0:24b6a itself (read whole s162, Result item 1): 0x84 / 0x85 the next member (the head after the last),
  0x87 / 0x88 the previous (the last before the head), every other code no change. (s161 read "none past the last"
  and "0x86 the same": the nil link leaves A3 on the head, which is stored; 0x86's jump-table entry would pick the
  head but the guard at h0:24b7c lets only 0x84 / 0x85 / 0x87 / 0x88 in.) In game mode 3 (`-0x2dae(a4)` = 3) the
  helper reads the menu through h0:2a81a and goes straight to the answer test h0:1160a: no flag test, no pick there
  (not ported: the Client's fight menus are not this helper `[?]`).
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
  Half-Orc adjustments: fixed as an original bug (user s160, `original-bugs.md`). The random-items count and the combat map's terrain count: settled in Part A.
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

### Settled s161 (Part B, lane A)

- **The shop's Appraise** `tpov_013c:19f2` (OVR 0x353B3): read by an instruction compare with Curse's
  `tpov_00ba:1928`: the same menu, keys (G / J / E, K), Keep test, sale and empty-pack slip; SotSB's values are
  **half** Curse's (gems 5 / 25 / 50 / 250 / 500 / 2500, jewellery bases and ranges halved, a longint) and the kept
  record is 0x43 bytes, type 0x2F, word 0x7A "Gem" / 0x7B "Jewelry" (the Client had kept a 63-byte PoR record with
  words that are "2 Spells" / "" in SotSB's table). Ported (`ShopRules.Appraise(…, sotsb)`; `ShopRulesTests`,
  `SotsbTownScreenTests`); `sotsb-town.md` §4.
- **The vault's pool after Exit** (DS:87AC): not a bug in play. Its writers (by address and indexed form): the vault's
  load, CLRMON `tpov_0050:1314` (ECL 0x1C), TREASURE `:1e3d` (sets it), the shop's and temple's entry, the summary
  after a flight `tpov_0072:0a7a`, the money moves and the fight's coins (added, `tpov_0072:00c4`). The loot comes only
  through COMBAT, and a scan of the 258 COMBATs in `ECL1`–`ECL3.DAX` (straight-line paths back, through GOSUB bodies
  and GOTO labels) finds a CLRMON or a TREASURE before each, so a later loot never shows the vault's money. The Client
  keeps the same state (`EncounterHostTests.The_vaults_pool_stays_until_clrmon`); `sotsb-town.md` §6.
- **The shop's and temple's Take**: the coin list `tpov_013c:0da4` → `tpov_016b:13ee` → the menu `tpov_016b:03c9`,
  which lights the shared cell DS:8A61 (1-based) and resets it to 1 when it is 0 or past the line's word count
  (`:0426`–`:0436`, `ja`). After the shop's / temple's Take (word 3) the list "Select Exit" opens with **Select** lit;
  Return takes the lit word, S picks, a pick leaves Select lit. Ported: both venues pass the SotSB form
  (`SotsbTownScreenTests.The_shop_and_temple_take_lists_coins_with_select_lit`). The same rule corrected the loot's and
  the vault's Take (`tpov_0072:0dee`): money only → the menu's cell (their Take, word 2: Exit lit; the loot had lit
  Select); from the "Take:" menu → its Money word 1, Select (the vault had lit Exit)
  (`The_loot_and_vault_take_light_the_word_their_menu_left`).
  **s162, settled:** `:03c9` moves DS:8A61 only for a letter, Left / Right (and keypad 4 / 6) and the mouse; an
  extended key the caller acts on (the shop's `tpov_0079:0804` and temple's `tpov_006c:0c89` test 0x54 with no cell
  write before `0da4`) returns with the cell where it was. So Shift-F1 lights Select / Exit when the menu's lit word
  is 1 / 2, Select from word 3 on. Ported: the Client's screen keeps the shared cell on a SotSB menu's extended answer
  (`ExploreScreen` `Reply.KeepsCell`), and the coin list opens on the cell (`ListRequest.ActionFromCell`, back to
  Select after a pick) instead of a lit word passed by the caller. The "Take:" menu (Money Items Exit) opens on the
  same cell: Items after the loot's / vault's Take (word 2), Return takes Items; the Client's menu already did (shared
  highlight). Screen test: `SotsbCommandLineTests.The_take_lists_light_the_shared_cell`. **DOSBox-X s162** (EGA,
  10000 cycles; saves C 14,5 S and E 7,10 N from B, shipped A's opening loot), row 24 reduced to EGA indices and
  equal to the Client's in all 17 frames compared: shop (after P, Take lit) T (Select), E (View), Shift-F1 (Exit), Return (View),
  Left, Shift-F1 (Select), Escape (Buy); vault P, T (money only: Exit), Return (Take); loot T ("Take:" on Items), M
  (Select), E (Items), Return (the item list "Items: Take Exit" on Take). Key note: `dosbox_xvfb.sh key shift+F1` / `F8`
  did not reach the program; xdotool keydown / keyup by keycode (50 Shift_L, 67 F1) did. The loot's money-only list
  (the same `0dee` branch as the vault's) was not run.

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
spells 1), the known gaps below (town 3, settled s161: marker lines now 33), survey notes (5: the legend, the later games' columns, `ITM` / `SPC`,
block contents, DS:8F67 / 90AA, a level-test name).

### Known gaps and play questions (Part B)

- The shop's Appraise, the vault's pool after Exit and the shop's and temple's Take: settled s161 (above).
- **ENCMENU / PARLEY under the Amiga art**: settled s161 (above): all three Amiga programs call the menu helper, the
  pick is on; the SotSB Amiga pick's keys (h0:24b6a, codes 0x84–0x88) settled s162 (Result item 1).
- **Handed to Part A** and settled there (s160): the random items, the terrain count, $4CF5, the handlers' pick
  outside a fight; $4CF8 / types 0x37–0x39 / a rolled item's name and the camp timeout's flag count were on Part A's
  list already. Delayed Blast's delay hook is wired by the Client
  (`CombatPlayer`); its "no delay entry" diagnostic is a headless fallback. The remaining "NOT IN THIS BUILD YET"
  paths are fallbacks with a hook missing (no program page, no coins, no hall).
- **The human thief row** (SotSB's thief table row 6 holds the Half-Orc's adjustments): fixed as an original bug at
  the user's word (s160); humans get no race adjustment.

## Result

**s160:** every marker and backlog item is sorted (Part A, Part B). Spec marker lines left: `sotsb-party.md` 12,
`survey-sotsb.md` 8, the other `sotsb-*` specs 20 (display, timing, survey and diagnostic notes, each classed above).
**The gate is not closed yet.** Play items left before a SotSB release (s161: the shop's Appraise, the vault's
pool and the shop's and temple's Take settled, Part B above; the casting-time re-entry `tpov_00c9:2558`, the AI step
order `tpov_0090:08ce` and the terrain check `tpov_0145:0c52` run whole under `sotsb_round_oracle.py --postpone /
--aistep / --terrain`, 1000 cases each, equal after the Guard fix, Part A above):
1. **Settled s162**: the SotSB Amiga member pick h0:24b6a, read whole with its key chain (capstone over
   `sotsbamiga10.export/image.bin`, stubs resolved at A4 + d16). The pick: empty list nothing; 0x84 / 0x85 the next
   member, the head after the last (s161's "stops at the last" was a misread: A3 starts on the head and a nil link
   leaves it there); 0x87 / 0x88 the previous, the last before the head; every other code no change (0x86's table
   entry is the head, unreachable behind the guard h0:24b7c). DOS's pick makes every other extended key the head. The
   keys: the reader h0:42992 turns CSI A / B (Up / Down; Shift: CSI T / S) into 0x108 / 0x104, CSI C / D (Right /
   Left; Shift: CSI " @" / " A") into 0x102 / 0x106, and a byte with bit 7 and a digit below into the eight directions
   (0 → 0x109, 1 → 0x105, 2 → 0x104, 3 → 0x103, 4 → 0x106, 5 → 0x100, 6 → 0x102, 7 → 0x107, 8 → 0x108, 9 → 0x101);
   the program's keymap (CD_ASKKEYMAP, h0:42bde, CD_SETKEYMAP) sets the keypad keys (raw 0x0F 0x1D 0x1E 0x1F 0x2D 0x2E
   0x2F 0x3D 0x3E 0x3F, keypad 0–9) to 0xB0–0xB9. The menu routine h0:29e38 gives a key above 0xFF as 0x80 + its low
   7 bits with the flag (also any byte with bit 7 or below 0x20), the helper h0:11510 sends flagged keys to the pick. Not read: that such a key comes back from
   the event wait h0:29cce as "no gadget" (d3 = 0; h0:4856e's tail) and which key filter is in force there (h0:295aa
   takes 0x101–0x108, h0:29622 only Escape and backtick) `[?]`.
   So: Up / Shift-Up / keypad 8 / keypad 7 the previous member, Down / Shift-Down / keypad 2 / keypad 1 the next, no
   key the head; the digits' row is unflagged (it answers the menu). The joystick's 3×3 table (A4 − 0x4655: 7 8 1 /
   6 0 2 / 5 4 3) gives the same direction numbers; where they enter the key stream is not read `[?]`. Client:
   `PartySelection.SelectSotsbAmiga` in the helper loop under the Amiga art; on every SotSB menu with the member keys
   (`ChoiceRequest.SotsbMemberKeys`) under the Amiga keys, Up / Down (`UpAnswer` / `DownAnswer`) and keypad 7 / 8, 1 / 2
   (`ExploreScreen.AmigaSotsbMemberAnswer`) pick, no key gives the head and the digits' row picks nothing; Home / End and
   the pad's shoulders stay the Client's previous / next member (rebindable), and PoR's left Shift / left Alt
   (`ActionInput.AmigaMemberKeys`, every game's Amiga art) too: SotSB's console stream gives no code for a bare
   qualifier, so there they are Client keys. Tests: `SotsbMemberSelectionProgramTests.The_amiga_pick_*`,
   `SotsbCommandLineTests.Encounter_and_parley_menus_pick_a_member_under_the_amiga_art`. Read, not run in FS-UAE.
   The pick has 21 callers (`jsr -0x7c50(a4)`); 13 have the helper's shape (flag → member line unlit h0:19196 → pick →
   lit): h0:10e8 12b4 14d4 16aa 242a 115f4 2ebcc 306a8 3096a 318d8 319d6 3ae16 3d9e6 (0x85 only); whether each
   reads its key through h0:29e38 is not checked `[?]`. Others pass fixed codes: h0:17b6c (0x107 → 0x87, else 0x85),
   h0:1800a / 18026 / 180ea / 29954 (0x85, the next member after an action), h0:3ad06 / 3ad38 (key or a routine), h0:2ed50
   (its key after other calls); which screens these are is not read, not ported `[?]` (the Client's 3D / overland
   command line under the Amiga art is unchanged: a digit picks the head). Curse's Amiga pick
   (h0:237a2, called by its helper h0:d74c at h0:d826) is the DOS shape: 0x85 next, 0x87 previous, any other code the
   head; its key reader is not read, so the Client keeps PoR's Amiga digit keys there `[?]`.
2. ~~The Take's lit words left from s161~~ **settled s162** (Part B, "The shop's and temple's Take"): the "Take:"
   menu opens on Items after the loot's / vault's Take (the Client's already did); Shift-F1's coin list lights the
   menu's lit word 1 / 2 (Select / Exit), ported (an extended key leaves the shared cell on SotSB's menus). Run in
   DOSBox-X s162 beside the Client, row 24 equal in all 17 frames: the shop's Take and Shift-F1, the vault's
   money-only Take, the opening loot's "Take:" → Money / Items. Read only, not run: the temple (the shop's code
   path), the vault's "Take:" (no items in the test party; the loot's run is the same `0dee`) and the loot's
   money-only list (the vault's branch of the same code).
The human thief row (the user's question) was fixed as an original bug (user s160, `original-bugs.md`).
