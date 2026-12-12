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
    `sotsb-town.md` section 3 "Random treasure".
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

section 4a: $4C38's writers, the backdrop routine's bodies, A's string test against DS:A5E6, the two-menu command line;
section 8: the Items page opened from the turn menu's U (not checked on DOSBox-X), the "already listed" line for the
program's two (CS:1F74 / CS:1F8A), the member pick's key set, the View and Use screens (`tpov_0100:0d0f` / `:136a`)
not compared with Curse's; section 10: Curse's recolour `tpov_012a:01d0`. Also the area loop's SotSB notes in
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
  `sotsb-party.md` section 6, `sotsb-spells.md` section 7), the cone's area branch (width 0xFF: no caller found), the target pick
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
  in game mode 3) with the digit flag, a flagged key → party list redraw h0:19196, the pick h0:24b6a, redraw, menu
  again; a capital, digit or (Return flag) Return answers its index. So the pick is on under the Amiga art
  (`partySelect: true`; test `CampPlayTests.Encounter_and_parley_menus_take_the_amiga_member_keys`). The SotSB Amiga
  pick h0:24b6a itself (read whole s162, Result item 1): 0x84 / 0x85 the next member (the head after the last),
  0x87 / 0x88 the previous (the last before the head), every other code no change. (s161 read "none past the last"
  and "0x86 the same": the nil link leaves A3 on the head, which is stored; 0x86's jump-table entry would pick the
  head but the guard at h0:24b7c lets only 0x84 / 0x85 / 0x87 / 0x88 in.) In game mode 3 (`-0x2dae(a4)` = 3) the
  helper reads the menu through h0:2a81a and goes straight to the answer test h0:1160a: no flag test, no pick there.
  **Settled s163:** mode 3 is not combat (fights are mode 5) but DOS's mode 3, the area loop with $4BE6 = 0, and it never
  holds in SotSB, so the branch is dead code; nothing to port (see Result item 1).
- **A's string test against DS:A5E6** (`tpov_00d6:08c3`, A with $4BFB ≠ 0): `root:dc9e` is Turbo Pascal's ParamStr (decompiled: index 0 the program
  path from the environment, else the command-line word), compared with
  DS:A5E6, the developer word that also skips the copy-protection question and arms J (`sotsb-start-menu.md` section 1, section 2).
  Reachable only with the developer's command-line word: not play, a known gap for a debug mode (as Curse's DS:75A1).
- **The redraw's $4C38 check**: ported s156 (`EclAreaLoopRules.SecondViewFlag` = $4C38 in `AreaLoop.Draws3D`,
  `SotsbViewRedrawTests`); the section 4a line "the engine tests $4BE6 only" in `sotsb-party.md` is stale (Part A's file).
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
- **Memorize's list frame** (the list routine's argument 2, root:1d8e): read s173: root:1ec1's frame plus the row-16
  divider root:1a90(0x10), no row-2 rule; only Memorize's book list (`tpov_00e1:0e3d` :0f38) passes 2. Ported
  (`SpellLists.NoTitleRule`). Display.
- **Spell routines that push several lines** (or a bare "is "): keep Curse's text keys. Text, not play.
- **Saves** (`sotsb-save.md`): the writer's gate `tpov_00f8:04f3` read (the disk gate: the save path's file test,
  insert-disk prompt, DOS error lines; machine side (b)); the camp save's game mode: the camp menu sets DS:67E7 = 2
  (`tpov_00e1:30ec`), the Client wrote the explore mode: ported (`ClientPlayer.SaveSotsb`, test
  `A_camp_save_holds_the_camps_game_mode`; the fixture save B, made in camp on DOSBox-X, holds mode 2 and
  previous mode 4); the start menu's own DS:67E7 writes, **settled s164** (retrore): `tpov_00ef:01ad`–`:01b3` keeps
  the mode in a local and sets 0, `:05c4`–`:05c7` (Begin) puts it back; the Client does the same
  (`PartyMenuFlow.RunSotsb`: `GameMode = 0` at entry, `modeAtEntry` at Begin), so a save written from the menu holds 0 as DOS's; the roster stem `root:6a4a` re-read (Curse's ten characters, DS:0B36);
  the roster writer `tpov_00f8:0da0`, **settled s164** (retrore + capstone): root:6931 is the exists test (FindFirst,
  attribute 0: DosError 0 and a name); when the file exists "Overwrite NAME?" (yes / no `tpov_016b:1885`); N asks
  "New file name:" (8 characters, `root:5b48`, until one is given) and **copies it over the record's name** (`:1135`–`:1144`,
  max 15; Curse's writer `tpov_00a1:0dfc` has no such copy), then tests again. The Client kept the old name: ported
  (`PartyMenuFlow.SotsbWriteRoster`, test `SotsbStartMenuFlowTests.Remove_with_a_new_file_name_renames_the_character`); the Amiga's writer h0:272ce does not rename ("Update NAME?", 15 characters, Escape writes nothing; read and ported s164 under the Amiga keys, `sotsb-start-menu.md` roster files); DS:64DA has no reader (xrefs); the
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
- **Spells** (`sotsb-spells.md`): every id 1..117 is modelled and oracle-clean (`PinnedModelled`; section 7's "open" list
  and spell 20's "no twin" were stale); 113's fight branch read and ported, not oracle-checked; the cone's width
  0xFF branch has no caller; +0x6C 0 / 8 / 12 is stack residue; a bundle count out of step with its chain is a
  damaged record. Text only: Fire Shield's mapping, the keys left out of the program-text tables.
- **Tables** (`sotsb-program-tables.md`): the cast-class codes are read with the spells; the item-word bound and
  the 0x11E save row are names / ported as computed. **The thief race row 6** (SotSB's Human) holds Curse's
  Half-Orc adjustments: fixed as an original bug (user s160, `original-bugs.md`). The random-items count and the combat map's terrain count: settled in Part A.
- **Screens (backlog)**: the save list's clock rows (`SaveBook.DescribeSotsb`: SotSB's clock words in Curse's
  order, year limit 100; tested on the shipped save) and Fire Shield's cold line (the engine gives both letters the
  spell's line: `sotsb-spells.md` section 15): display. The coin kinds' two spaces and the HP colours: in the Town line.
- **Difficulty**: SotSB's Space in the level menu has Escape / pad B as the Client's same answer: input only.
- **Survey** (`survey-sotsb.md`): section 10–section 11 are the s155–s156 record; their markers were stale (CLOCK is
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
  `SotsbTownScreenTests`); `sotsb-town.md` section 4.
- **The vault's pool after Exit** (DS:87AC): not a bug in play. Its writers (by address and indexed form): the vault's
  load, CLRMON `tpov_0050:1314` (ECL 0x1C), TREASURE `:1e3d` (sets it), the shop's and temple's entry, the summary
  after a flight `tpov_0072:0a7a`, the money moves and the fight's coins (added, `tpov_0072:00c4`). The loot comes only
  through COMBAT, and a scan of the 258 COMBATs in `ECL1`–`ECL3.DAX` (straight-line paths back, through GOSUB bodies
  and GOTO labels) finds a CLRMON or a TREASURE before each, so a later loot never shows the vault's money. The Client
  keeps the same state (`EncounterHostTests.The_vaults_pool_stays_until_clrmon`); `sotsb-town.md` section 6.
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
  draw, `PorGame.Sotsb`'s draws not wired, (`Program.cs`'s lit entry: read s173, `cotab-frame.md`), the menu-list frame (`PartyMenuFlow`), the
  heal-list names' fallback (`VenueScreens.Sotsb`), `SotsbImporter`'s derived views (area names done s169) (the VM runs the
  scripts; the automap's stitched areas are a QoL item), the importer's "maps may miss what it loads" note.
- **Sound and timing**: `SotsbMusic` / `ClientAudio.Sotsb` (CMS, Innovation, Covox: no synthesis; the AdLib ported s169), `SotsbTitle`'s
  music-on waits (read, not measured).
- **Degenerate or unreachable** (each a diagnostic where met): `SotsbNpcLoader`'s short block, `SotsbScrolls`' copy
  from nil, `SotsbModify`'s Con outside 3..19, the item handler or spell kit missing (`SotsbItemHandler`,
  `VenueScreens.Sotsb`'s no-engine fallbacks, the recalculation without its data segment in `PorGame`), the
  spell routines' nil records, stack residue and "needs the fight / combat map" diagnostics (`FightSpells.Sotsb*`;
  their fight-side rules are Part A's).
- **Names only (ported as computed)**: (`SotsbTemple`'s Raise rule: fixed s171 as Curse's, original-bugs.md), `SotsbRecalc`'s 0x11A slip and DS:64DA,
  `SotsbSaveGame.LevelTest`.

### Left marked in the specs (36 lines, s160)

Each stays `[?]` because it is not read; every one is in a class above: display (view3d 5, start menu 3, town 2,
save 1, spells 1, survey 1), timing or input (start menu 2), text (spells 1, tables 1), Part A's (town 5, tables 3,
spells 1), the known gaps below (town 3, settled s161: marker lines now 33), survey notes (5: the legend, the later games' columns, `ITM` / `SPC`,
block contents, DS:8F67 / 90AA, a level-test name). s164: the roster writer's exists-test line (`sotsb-start-menu.md`) settled; the code
markers `ClientPlayer.CampEffects` (the handlers: ported s156 / s157, `sotsb-party.md` section 6) and the temple's no-engine
removal (`VenueScreens.Sotsb`: tests only, in play `TradeContext.Effects` is the game's `OutsideEffects`) cleared.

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
   7 bits with the flag (also any byte with bit 7 or below 0x20), the helper h0:11510 sends flagged keys to the pick. **Settled s163** (the event-wait link): the menu
   build h0:2978e puts a key-filter gadget first in the list (type 7, h0:482e2(7, filter, 0x14 = bit 4 "answers with
   its index", 0); entries 1..n are type-1 word gadgets, h0:296f2), so gadget 0 is the filter. The event wait h0:29cce
   loops on h0:4856e, which reads a waiting key (h0:46a70 → h0:42992) and offers it (message 5) to each gadget in turn
   (type 7: h0:481fa calls the filter; type 1: h0:47500 → h0:4727c matches the word's first letter, either case, or
   '#' Escape / backtick, '@' Return / LF, '*' any, a first char below 0x20 the code 0x100 + it); the first taker's
   index comes back, so a key the filter takes gives d3 = 0 and the menu routine reads it from A4 − 0x3544. A key no
   gadget takes beeps (h0:47018: Paula channel 0, period 0x2F8, volume 0x7F, 8 ticks, if sound is on) and the wait goes
   on. Filter: h0:2978e's argument byte $19 picks h0:295aa (non-zero) or h0:29622; the helper h0:11510 passes a
   constant 1 down (h0:2a632 → h0:29bc4's seventh argument → h0:2978e), so at all six of its callers (h0:1ee42 200f0
   20590 308fa 31996 3add6; game mode 3 goes through h0:2a81a instead, not read here) h0:295aa is in force when the menu
   is built (the gadgets are rebuilt only when the menu's strings change, h0:29bc4 → h0:482cc). h0:295aa takes
   0x101–0x108, Escape, backtick and 1–0x1A; it first drains the waiting keys and keeps the last (type-ahead collapses
   to the last key; Ctrl-S / Ctrl-T 0x13 / 0x14 also call h0:31e3e / h0:31e56). So the chain holds for every key the
   Client ports: Up 0x108, Down 0x104, keypad 8 / 7 / 2 / 1 (0x108 / 0x107 / 0x104 / 0x105) reach the pick as 0x88 /
   0x84 / 0x88 / 0x87 / 0x84 / 0x85. Keypad 5 (0x100) and keypad 0 (0x109) are refused (the beep, no code); Left /
   Right and keypad 9 / 3 / 4 / 6 reach the pick as 0x81 / 0x82 / 0x83 / 0x86 and change nothing. Return (0x0D) and Escape (→ 0) come
   back flagged, so the helper hands them to the pick (no change) and waits on: neither answers these menus. The
   Client's Confirm / Cancel answer there (the lit word, the menu's cancel entry): left as Client meanings under the
   standing rule "keys the Client gives no meaning to act as the program" (`decisions.md`, s50 / s51 / s53), noted for
   the main thread to confirm. No Client change for the pick keys. The
   beep and the type-ahead collapse are input feedback / machine timing, not ported (b).
   So: Up / Shift-Up / keypad 8 / keypad 7 the previous member, Down / Shift-Down / keypad 2 / keypad 1 the next, no
   key the head; the digits' row is unflagged (it answers the menu). The joystick (**settled s163**): it never enters
   the key stream. Its code is one block, h0:44b6e–44e10: the opener h0:44c62 opens `gameport.device` unit 1 (port 2),
   GPD_SETCTYPE 3 (absolute joystick) and GPD_SETTRIGGER (press and release, 1-step x / y), and sets A4 − 0x4656; the
   event reader h0:44b9c takes ie_Code 0x68 / 0xE8 as the button down / up (A4 − 0x301C / − 0x301B) and ie_X / ie_Y
   through the 3×3 table A4 − 0x4655 (7 8 1 / 6 0 2 / 5 4 3) into A4 − 0x301A. No caller of h0:44c62 or of the
   direction readers h0:44db0 (dx / dy, tables A4 − 0x464C / − 0x4643) and h0:44dfc was found (absolute, `jmp` stub,
   pc-relative and short-branch scans of h0); A4 − 0x4656 starts 0 in h1 and only h0:44c62 sets it. The one live entry,
   the button test h0:44d88 (via h0:46a76 in the input-pending tests h0:3dd56 / h0:3dd78), returns 0 while that flag is
   0. No other stick path either: h0 holds no JOY0DAT / JOY1DAT / POTGO / POTINP address (0xDFF00A / 0C / 16), its only
   CIA-A PRA access (0xBFE001, h0:4b388–4b3a4) is bit 1, the LED / filter, and the middle input-pending test h0:427d2
   (via h0:46a60) reads the mouse-button cells A4 − 0x305C / − 0x305D. So in v1.0 the stick and its button do nothing, at the menus and in the 3D view (a library left unwired). The
   Client's pad layer stays as it is (nothing to port). The menu routine's own eight direction codes (h0:29e82: in menu
   kinds 1 / 4, A4 − 0x5C86, gadgets d4 + 1..8 → 0x86 0x88 0x82 0x84 0x87 0x81 0x83 0x85, flagged) come from gadget
   indices, not the stick (the helper's menus are kind 2, so the pick never sees these). **The map areas, settled
   s164** (capstone): kind 4 is set at h0:41a0 / h0:447e by the two callers of the fight's menu routine h0:2a1c4 and
   again by h0:2a1c4 itself at h0:2a42a, after its build (so the 0xb at h0:41ac never reaches the read; h0:29fd4 puts
   kind 2 back after each read). The callers are the fight's turn menu h0:4080 (h0:41e0; no prompt, the words Move,
   View Aim, Use, Cast, Turn, Quick Done as offered) and Move h0:43d4 (h0:44b0; "Move/Attack, Move Left = n", the
   words Undo Done): one routine, two screens. Its byte arguments $1f / $21 are the mover's row and column in the map
   window (h0:39c52 − view +4, h0:39c26 − view +2). Each time the gadget list is rebuilt (A4 −0x3546 is A4 −0x5c80,
   set by h0:29bc4 when the prompt or the words changed and by h0:29bbc when the mover's cell changed, A4 −0x35df /
   −0x35e0) it adds, after the words, eight type-5 areas (h0:2a21c–2a40c, h0:482e2) and the key hook h0:2a1a0 (type
   7: space → A4 −0x5c81 → the read answers 0x20, h0:2a448). A type-5 gadget's words are top, left, height, width
   (h0:4838a–4839a; the word gadgets h0:296f2 put their row 0x1f9e first and step the second word along the line, and
   all eight areas below give the code of the direction they lie in, which holds only in this order), 0x1f40 + n
   meaning 2n pixels from the screen's corner (h0:42d3a), hit by message 2 (h0:47fde: 0 ≤ (pointer − top) / 2 <
   height, the same across). The answer is the gadget's place in the list (d3 − d4, d4 = the word count set through
   h0:29cc0); the tag 0x29 values (9, 11, 5, 7, 10, 4, 6, 8) go to +0x14, which the read never uses. In list order,
   in pixels, with the mover's cell at x 24c + 8 .. 24c + 32, y 24r + 8 .. 24r + 32 (c, r its column and row in the
   map window), first match wins: 1 x 0 .. 24c + 8 on its row (0x86, as Left); 2 y 0 .. 24r + 4 on its column (0x88,
   Up); 3 x 24c + 28 .. 184 on its row (0x82, Right); 4 x 24c + 4 .. 24c + 28, y 24r + 36 .. 188 (0x84, Down); 5 x 0 ..
   24c + 8, y 0 .. 24r + 8 (0x87, keypad 7); 6 x 24c + 32 .. 184, y 0 .. 24r + 8 (0x81, keypad 9); 7 x and y from 24c
   + 32 / 24r + 32 to 184 (0x83, keypad 3); 8 x 0 .. 24c + 8, y 24r + 32 .. 184 (0x85, keypad 1). So the strips are a
   cell wide and the quadrants meet them, over the map window (8 .. 176) and an 8-pixel margin round it; three strips
   are a little off: Up stops 4 px short of the mover (y 24r + 4 .. 24r + 8 answers nothing), Right starts on the
   mover's own last 4 px, Down starts 4 px into the cell below and sits 4 px to the left (its x 24c + 4 .. 24c + 8
   over the down-left quadrant wins, being earlier); the rest of the mover's cell answers nothing. No key reaches
   them: a type-5 gadget's key message goes to h0:4742a → h0:47500, which matches the key against its bytes +0x1d /
   +0x1e (tags 0x20 / 0x21), 0 here, and h0:4727c takes nothing for 0. The keys of the same codes come through the
   filter h0:295aa (2a1c4's argument $17 = 1 at both callers). So a click on the map round the mover is the cursor
   key of that direction. What the screens do with the codes: Move h0:43d4 steps with them (0x88 → 0 north, 0x81 → 1,
   … 0x87 → 7, h0:453a–4590; a first key given by the caller is used before any read, h0:4414 / h0:44ba). The turn
   menu keeps a flagged 0x81–0x88 (h0:41fc, h0:4238) and its caller starts Move with that key (h0:4010–4038 →
   h0:3f58 → h0:43d4(key)): **on the Amiga the cursor keys, keypad 1–4 / 6–9 and a click on the map step from the
   turn menu**, with or without movement left (the areas and the keys are there whether Move is offered or not),
   where DOS's `tpov_0089:0a05` reads them again (`FightMenu.SotsbMenuKey`, "no stepping from the menu line"). **Ported
   s164**, under the Amiga keys / art only: the turn menu takes the arrows and keypad 1–4 / 6–9 as steps
   (`CombatScreen.AmigaSotsbStepKey` → `CombatChooser.AnswerStepNorth`, Move with that first step through
   `FightMenu.MoveCotab(first)`, whose SotSB shape is the Amiga's: a first key used before any read, no movement test
   at the top, Escape undoes and leaves, Return / D end; `FightMenu.Accepted` takes a step in SotSB's program), and
   a click in the eight areas (`CombatScreen.AmigaSotsbArea`, the program's rectangles and order) steps at the turn
   menu (not Aim) and at Move's prompt; the Client's own mouse layer stays after the areas (a right click Undo /
   cancel, a click on the mover's square Done, the word on the menu row). DOS keys and clicks unchanged; the pad
   unchanged (it reaches every step through Move). Tests `FightMenuTests.A_sotsb_turn_menu_step_runs_move_with_that_step`,
   `CombatTests.Amiga_sotsb_turn_menu_steps_on_the_arrows_and_the_keypad`,
   `CombatTests.Amiga_sotsb_map_areas_round_the_mover_give_its_directions`. Read, not run in FS-UAE. **Turn, settled
   s164** (capstone): the Amiga's turn menu adds "Turn " (h0:4122–4144: when +0xac > 0, or +0xb3 > 0 and h0:3d59e,
   and the record's +0x13 = 0; +0x13 is only cleared, h0:634c, and tested here, never set) and accepts T (h0:4238,
   unflagged); its caller's dispatch (h0:3f1c: space, A, C, D, M, Q, U, V) has no T case, so T or a click on the word
   falls to h0:4042 (the redraw) and the menu again: no turning routine is reached, and no other path takes the word
   (the answer is the entry's letter, h0:29f9a). Dead: an original bug (`original-bugs.md`), fixed by not offering
   the word, as DOS SotSB never does (`FightMenu.Entries`, `SotsbWords`; test
   `FightMenuTests.Sotsb_turn_menu_offers_no_turn`). **Undo, settled s164**: Move's line is always "Undo Done"
   (h0:44a8, the fixed string; DOS: Done only). Move saves the movement left (+8), the facing (+0xb) and the square
   once at its entry (h0:43e4–4406); U (the word's letter, or a click on it) goes to h0:44c2: the movement and the
   facing restored, the mover put back on the saved square (h0:3a12e; when that fails, the "done" flag set, as
   Escape's), so the whole move is undone, not the last step; then, U not being 0, Return or D, the prompt again
   (h0:4724 → h0:4414). Free attacks already taken during the steps are not undone (nothing restores the record's hit
   points). Escape does the same and leaves (key 0 at h0:455e). **Ported s164**, under the Amiga keys / art:
   `MoveInput.Undo` in `FightMenu.MoveCotab` (SotSB only: Escape's restore, then read again), U at Move's prompt
   (`CombatScreen`), the line drawn "Undo Done" with a click on Undo undoing (`CombatScreen.AmigaUndoWord`; the
   module carries DOS's words only). Test `FightMenuTests.Sotsb_undo_puts_the_whole_move_back_and_asks_again`.
   The pick, client: `PartySelection.SelectSotsbAmiga` in the helper loop under the Amiga art; on every SotSB menu with the member keys
   (`ChoiceRequest.SotsbMemberKeys`) under the Amiga keys, Up / Down (`UpAnswer` / `DownAnswer`) and keypad 7 / 8, 1 / 2
   (`ExploreScreen.AmigaSotsbMemberAnswer`) pick, no key gives the head and the digits' row picks nothing; Home / End and
   the pad's shoulders stay the Client's previous / next member (rebindable), and PoR's left Shift / left Alt
   (`ActionInput.AmigaMemberKeys`, every game's Amiga art) too: SotSB's console stream gives no code for a bare
   qualifier, so there they are Client keys. Tests: `SotsbMemberSelectionProgramTests.The_amiga_pick_*`,
   `SotsbCommandLineTests.Encounter_and_parley_menus_pick_a_member_under_the_amiga_art`. Read, not run in FS-UAE.
   **Settled s163 (the callers):** the pick has 22 call sites, 21 `jsr -0x7c50(a4)` and one `jsr h0:24b6a(pc)` at
   h0:25094 (capstone over `image.bin`, stubs and pc-relative calls scanned; table in `sotsb-start-menu.md` "Every
   caller of the Amiga pick"). Every menu caller reads its key through h0:29e38 (via the menu routines h0:2a632, h0:2a70e,
   h0:2a81a or the helper h0:11510): the camp's Magic h0:1084, Order / Drop h0:1240, Level h0:1476, Alter h0:1642, the
   camp menu h0:235a, the helper h0:115f4, the loot's Take: h0:3059e and menu h0:306f0, the shop h0:317b8, the temple
   h0:3ac58, the vault h0:3d8aa, the Pick Character gate h0:25030 ("Select Exit", 25094; s163: nothing calls it, so in
   v1.0 it never runs). A flagged key's byte is 0x80 + its low bits,
   never a letter (the reader h0:42992 gives CSI n ~ as 0xE0 + the first digit's byte, h0:42a1c → h0:429c4 → h0:42b2c:
   F1 0x110 … F10 0x119, Shift-F1's CSI 1 0 ~ F2's 0x111, not DOS's 0x54 = T; Del 0x7F → 0x10A, h0:42b18), so **no extended key answers as its letter** there
   (DOS's s53 rule and s162's Shift-F1 Take do not hold; ported: the
   Client skips it under the Amiga keys on SotSB, test `Extended_keys_answer_as_letters_on_dos_menus_only`); the
   flagged-H / P branches h0:3ad06 / 3ad38 (temple) and h0:318d8 (shop) are DOS's Up / Down tests carried over and
   cannot be reached (s126 (b), nothing to port). **The 3D command line h0:2ea50** (menu h0:2a70e): flagged 0x82 / 0x84
   / 0x86 / 0x88 turn right / around / left and step (table h0:2ed60), every other flagged code reaches the pick
   (h0:2ed50), a plain key no command takes too (h0:2ebcc): keypad 7 the previous member, keypad 1 the next, the
   digits' row and every other key nothing; the head never. Ported (s126 (a), the gate's "a digit picks the head" was
   DOS's rule leaking into the Amiga keys): `ExploreScreen.AmigaSotsbCommandPick`, test
   `The_amiga_command_line_picks_with_keypad_7_and_1_and_never_the_head`. **The mouse** h0:298c6 (gadget 0x22 over
   the party list, h0:29b50): steps the pick 0x85 (h0:29954) until the clicked row is current, in Order's place mode
   (A4 −0x3af9) the member swap h0:11d2 instead; the Client's click picks by name (same result, nothing to port).
   **The start menu, settled s163** h0:17e7e (the Amiga's gadget screen, no WHO? gate; capstone pass, Lane A's
   reading confirmed): its key hook h0:17a70 (registered at h0:17de2) does nothing without a current member
   (h0:17ac0), else takes keypad 7 / 1 (0x107 → pick 0x87, 0x105 → 0x85, h0:17b6c) and J / j (the free-training toggle
   A4 −0x16cd, "training on" / "training off", with no command-line test, unlike DOS's `tpov_00ef` J). A4 −0x16cd is
   DOS's DS:8DBC: cleared at each entry (h0:17ea0), Train offered on the hall word or it (h0:17f00), and Train's tests
   are DOS's (h0:df28 the status refusal "we only train conscious people" unless free, h0:e186 / e1ae the experience
   raised, h0:e3ac the hall's mask skipped; the routine around h0:da52, Create's by its shape, saves, clears and
   restores it around its h0:df16 calls, h0:da46–da5c; its entry not identified). Modify (table entry 2, h0:2c050), Train (3, h0:df16) and Human Change Class (4, h0:3d0e8) act on
   the current member A4 −0x2e9e and then pick the next (h0:1800a / 18026 / 180ea) whatever they did ("%s can't be
   modified.", the refusals, class answer 0x11 included). Drop h0:18742, View h0:22a7e and Remove h0:1811a take the
   current member with no gate either (the gate h0:25030 has no caller); Remove of an NPC runs Drop's two questions
   once (DOS asks WHO? twice). The menu runs as kind 9 (h0:17dfa) with the party-list gadget 0x22 (h0:29aac →
   h0:29b50): a click on a member steps the pick 0x85 until it is current (h0:298c6 / h0:29954). An empty party: those entries are off (h0:17f80) and the hook ignores its keys. The
   saved flag A4 −0x2d93 is cleared only after Drop, Modify, Train, H, Add, Remove and Begin (DOS: every key but E / S).
   **Ported, s126 (a)**, under the Amiga keys only (`SotsbMenuHooks.AmigaKeys`, the Amiga art): no gate, the next
   member after the three, keypad 7 / 1, the Client's member keys, J and a click on the party list on the menu
   (`PickRequest.SotsbAmigaKeys`, `MemberClicked`), the saved-flag rule (`SotsbStartMenu.AmigaClearsSaved`); DOS's
   keys unchanged. **The menu wait, settled s163** (capstone): h0:17bd2 builds twelve type-1 gadgets (one key each,
   their letter, code 0x20 → +0x1d), the hook as gadget 12 (type 7, h0:482e2(7, h0:17a70, 0x14 = bit 4 "answers with
   its index", 0)) and the party list (type 5, h0:29b4a, its click callback h0:298c6, bit 4 too), then waits with no
   wait hook (h0:48518(0)). A key goes to each gadget as message 5 (h0:4856e → h0:486a4); the hook's handler h0:481fa
   calls h0:17a70(index, key), whose 1 means "taken": the wait answers 12, which is no entry (h0:18344 `cmpi #$c`),
   and the next pass writes every gadget byte again (h0:17f0c), so J's clear of Train's byte with the hall word 0
   (h0:17b0e) changes nothing. Escape: no gadget takes it (the entries' keys are their letters, h0:47500 → h0:4727c;
   the hook takes J / j and keypad 7 / 1; the party list has no key), so the wait beeps (h0:47018) and goes on: Escape
   does nothing and clears nothing (the beep not copied, s126 (b)). A click on the party list (h0:298c6, kind 9 at
   h0:29920) on the member already current sets A4 −0x5c82, which h0:17e5a turns into answer 5, View; on another
   member it steps the pick 0x85 to it, no entry. **Ported s163**: that View (`PartyMenuFlow.RunSotsb`). Tests
   `SotsbStartMenuFlowTests.The_amiga_keys_act_on_the_current_member_and_step_after_modify`,
   `SotsbHallFlowTests.The_amiga_hall_trains_the_current_member_and_steps_on`,
   `PartyMenuScreenTests.Sotsb_amiga_start_menu_keys_answer_the_hook`. **The gadgets, settled s163** (s126 (a), ported
   under the Amiga keys, `SotsbStartMenu.AmigaEnabled`): bytes A4 −0x4cde.. −0x4cd3 for Create .. Exit (the switch
   h0:1832c, answers 0–11); Create and Exit are never written (the image's 1); no Initialize entry. With a current
   member (h0:17ed4) Drop, Modify, View, Remove, Load, Save, Begin on, Train and H on the hall word or the flag, Add on
   unless more than five members lack the NPC bit (+0x9a bit 7, h0:17f40–17f62); with nobody (h0:17f80) only Add and
   Load. **Load, settled s163** (h0:18172): with a current member and the saved flag clear "Game not saved.  Load
   anyway?" (h0:188e8, yes / no h0:29404); any answer but Y: back to the menu. Then on the routine's byte argument
   (h0:17e86; 1 from the start-up loop h0:176ae / 1774e, 0 from PROGRAM 0 h0:20db6): at start-up every member is
   removed (h0:1bd0a(0, 1), Remove's removal, no roster write) before the load routine h0:27966, and with nobody after
   it the new-game clear h0:1dafc runs (the start-up loop's own after a party is gone, h0:177dc) and the mode byte is
   stashed as at entry; so giving the slot list up after Y leaves no party. From PROGRAM 0 the load flag A4 −0x3606 is
   set (h0:1dd1c(1)), DS:67F5 (A4 −0x2d92) set and the menu left; the area loop then removes every member and loads
   (h0:21718–2174a) and the start-up loop runs h0:17e7e(1) again (h0:1773c); but the load routine, its slot list
   given up (answer 0, h0:27aa0) with the load flag set, calls the program's exit h0:38f6e (h0:27aac): an original bug,
   fixed (`original-bugs.md`, s126 (c)); at start-up (flag 0) it returns (h0:27ab2 → h0:279ac). A load sets the saved
   flag on its success path (h0:27bcc–27bde, with the mode stash); the save h0:27e30 sets it too (h0:27ee8); it is
   otherwise cleared at a new game (h0:1d97a, h0:1dc80) and in h0:20d2c (h0:20d72), not at the menu's entry.
   **h0:20d2c, settled s164** (capstone): the camp. It runs the script vector A4 −0xcd8 (h0:21274), the camp menu
   h0:235a ("The party makes camp...", its only caller, through the stub A4 −0x7fe0), then, when the camp returns its
   flag, h0:1b1f6 and the vector A4 −0xcd6; A4 −0x16ba = 1; h0:fb38 when the word +0x9870 is 0; last the saved flag
   cleared. Its two callers are PROGRAM 9 (h0:20df8) and a key test for 'E' (h0:215f4, through h0:2f09a, then the
   call at h0:21606; by its key the command line's Encamp, the containing routine not read); h0:235a has no other
   caller, so every camp clears the flag on the way out: a save made in the camp (h0:27e30 sets it) is forgotten
   when the camp is left. The camp's own Load (h0:2516, "Game not saved.  Load anyway?" with a party and the flag
   clear) calls h0:1dd1c(1) on its way (h0:2546); **settled s164** below. Readers: the start menu's Load (h0:18180)
   and Exit (h0:182ee, "Game not saved.  Exit anyway?"), the camp's Load (h0:251c), and effect 0x36's carried-over
   bug (h0:15024, fixed, `original-bugs.md`). The Client keeps the flag as a local of the start menu
   (`PartyMenuFlow.RunSotsb`), clear at every entry, so after any camp it asks just as the Amiga does: nothing to
   port at the clear. The one case that differs: a game loaded and played with no camp since reaches a training hall
   (PROGRAM 0) with the Amiga's flag still set, and there Load and Exit ask nothing, where the Client asks. Matching
   would drop a warning about unsaved progress. **Decided s165 (user): keep the warning**, not ported
   (`decisions-log.md` s165).
   **The camp's Load, settled s164** (capstone; not run in FS-UAE). The camp line is "Save View Magic Rest Alt Fix
   Load Exit" (A4 −0x7429, h0:23fe); the switch h0:255e: A Alter, F Fix, L Load, M Magic, R Rest, S Save, V View, E
   leaves; Escape (answer 0) has no case (the menu again; the Client's Escape keeps the s50 rule). Load (h0:2516):
   with a party (A4 −0x2e9e) and the saved flag clear "Game not saved.  Load anyway?" (h0:2949, yes / no h0:29404);
   any answer but Y: the camp menu again. Then h0:1dd1c(1) (it only sets the load flag A4 −0x3606; h0:1dd24 reads
   it), DS:67F5 (A4 −0x2d92) = 1 and the camp returns at once (h0:2556: not through the exit block h0:2596–25e2, so
   the mode byte A4 −0x2dae stays 2 and nothing is redrawn; display, the load sets the mode). The camp's caller
   h0:20d2c clears the saved flag; from the command line's Encamp the area loop sees DS:67F5 (h0:21662 → 215e2 →
   21678 → 21696), from PROGRAM 9 the script runner h0:21274 stops on it (h0:21296); either way h0:21718: every
   member removed (h0:1bd0a(0, 1), no roster write), the load routine h0:27966 (h0:2174a), the area loop returns
   (h0:2154a) and the start-up loop, the load flag still set, clears it and runs the start menu h0:17e7e(1)
   (h0:1773c): the same path as the hall's Load above. The slot list given up there quits the program (h0:27aac,
   the hall's original bug: fixed the same way, the menu going on with nobody on the running game, DS:67F5 set). **Ported s164** under the Amiga keys
   (s126 (a)): the camp's line and L (`CampScreens.SotsbAmigaCampLine`, `SotsbCampEntry`), the question with the
   start menu's words, then `ClientPlayer.Camp` runs the menu on the running game with `SotsbMenuHooks.CampLoad`
   (removal and load first, then the start-up menu's passes; Begin hands the loaded game over,
   `HallBeginLoadedException`). The Client's camp flag is set by a save written in this camp only, so after a load
   with no camp left since the Client asks where the Amiga would not (the flag survives until a camp's exit): kept,
   a question for the user (as the hall's case above). Tests
   `SotsbTownScreenTests.The_amiga_camp_load_asks_when_unsaved_and_ends_the_camp`,
   `SotsbHallFlowTests.The_amiga_camp_load_removes_loads_and_runs_the_start_up_menu`. (DOS's DS:7523 has the
   same shape, global, not cleared at the menu's entry; it is cleared by the start menu's keys, the rest loop
   `tpov_010c:0d83`, `tpov_0113:01c1` and `tpov_0151:0bb5`, and set by the save `tpov_018b:0681`; not read further.)
   **Ported s163** (`PartyMenuFlow.SotsbAmigaLoad`): the question (the module has DOS's words only: its quit question
   with Load), the removal, the load, the saved flag set by a load, the reset (a new game at the next use) at
   start-up; from PROGRAM 0 the Client removes and loads inside the menu, a load entered by Begin as before
   (`HallBeginLoadedException`), the later passes run as the start-up menu's; a slot list given up there (the Amiga's
   exit, fixed) leaves the menu going on with nobody and DS:67F5 set as the Amiga left it. Tests
   `SotsbStartMenuFlowTests.The_amiga_load_asks_when_unsaved_and_removes_the_party_first` (with View by a click and an
   NPC's Remove: Drop's two questions once, no WHO?), `SotsbHallFlowTests.The_amiga_hall_load_asks_and_leaves_the_area_when_given_up`,
   `PartyMenuScreenTests.Sotsb_amiga_start_menu_click_on_the_party_list_answers_the_member`. A4 −0x684 (set by the hook at h0:17bbc, h0:299c2, h0:17e9a), **settled s164**: no reader by any
   addressing (d16(a4) for −0x683..−0x686 gives only those writes and −0x685 / −0x686's own; no absolute long to its
   linear 0x63D0A; no lea / pea base below it within 0x400 but h0:1d812's −0x690, a 4-byte resource handle
   (h0:1c6fa), and the far tables −0x892 / −0x9f2): a write-only byte, no play (s126 (b)). **Appraise, settled s163:** the Amiga's h0:2dae8 (menu h0:2a81a,
   "Appraise:") switches on its byte at h0:2e0b0 (0 / E leave, G a gem, J a jewel, else again) and never tests the
   flag: no flagged key answers there and no member pick, as assumed; the Client's Home / keypad 7 = Gems is off under
   the Amiga keys already (test `Appraise_takes_keypad_7_as_gems_on_dos_only`), nothing else to port. Curse's Amiga pick
   (h0:237a2, called by its helper h0:d74c at h0:d826) is the DOS shape: 0x85 next, 0x87 previous, any other code the
   head; **settled s163** (`cotab-amiga-art.md` section 7): the key reader h0:3e178 and keymap h0:3e320 are SotSB's, so keypad
   7 / 1 the previous / next member, the other keypad directions, the cursor keys, Escape, backtick and the control
   codes the head, keypad 5 / 0 nothing (filter h0:2819c), the digits' row no pick; the camp, Alter and Magic menus
   the same; in game mode 3 (the overland) the helper reads through h0:29300 with no pick. Ported
   (`ExploreScreen.CotabAmigaMemberAnswer`, `ChoiceRequest.CotabOverlandHelper`, `CotabAmigaMemberKeysTests`; s126 (a));
   the filter's "no gadget" link, Return's path and the pick's command-line and fixed-code callers: settled s164 in
   `cotab-amiga-art.md` section 7.2 (every caller of h0:237a2, 16 sites) and section 7.3 (the filter link, Return).
   **The helper's game-mode-3 branch, settled s163** (capstone, stubs at A4 + d16): h0:11510 tests
   `-0x2dae(a4)` = 3 at h0:1156c; then h0:29fe2(2) and the menu through h0:2a81a (stub −0x7b4e), the answer test
   h0:1160a, no flag test and no pick; else h0:2a632 (stub −0x7b54), the flag → h0:19196 / pick h0:24b6a / h0:19196.
   h0:2a81a is the short form of h0:2a632: an empty menu answers Return at once (h0:294de), else the menu built
   (h0:29bc4) and read (h0:29e38), without h0:2a632's h0:29fe2 / h0:2945e / h0:29cc0 / h0:29aac calls. The cell is
   DOS's game mode DS:67E7 (its stores: 2 camp h0:236a, 5 fight h0:3b90 / 628a / 6376, 6 after-combat h0:30d14, 1
   shop / temple h0:317c0 / 3ac60, 8 vault h0:3d8b2, 4 elsewhere; the VM's $4BE6 writer h0:10c78 sets 4). It is 3 only
   at h0:1f658 (the area loop's entry) and h0:214f4 (COMBAT's end), both when the area word +0x97cc ($4BE6) is 0; the
   only stores to +0x97cc are 1 (h0:1d7bc start-up, h0:1db2a new game) and the VM writer, and no SotSB script writes
   $4BE6 (`sotsb-party.md` "Outdoor fights do not happen"). So mode 3 never holds in SotSB: no menu reaches the
   branch, ENCMENU / PARLEY always pick (as the Client does under both arts), and fight menus are other routines.
   DOS's helper `tpov_007d:193e` (decompiled) has no mode test. The branch is Curse's: its Amiga helper h0:d74c tests
   `-0x42a8(a4)` = 3 at h0:d7a8 (Curse's overland, reachable there); Curse's overland menus take no
   member keys there (settled s163, above). Class (d), read; nothing ported.
2. ~~The Take's lit words left from s161~~ **settled s162** (Part B, "The shop's and temple's Take"): the "Take:"
   menu opens on Items after the loot's / vault's Take (the Client's already did); Shift-F1's coin list lights the
   menu's lit word 1 / 2 (Select / Exit), ported (an extended key leaves the shared cell on SotSB's menus). Run in
   DOSBox-X s162 beside the Client, row 24 equal in all 17 frames: the shop's Take and Shift-F1, the vault's
   money-only Take, the opening loot's "Take:" → Money / Items. Read only, not run: the temple (the shop's code
   path), the vault's "Take:" (no items in the test party; the loot's run is the same `0dee`) and the loot's
   money-only list (the vault's branch of the same code).
The human thief row (the user's question) was fixed as an original bug (user s160, `original-bugs.md`).
