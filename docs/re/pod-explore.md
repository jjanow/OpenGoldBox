# Pools of Darkness v1.10: exploring, the area loop's step and the game host

PLAN step 3, G6 (s176, lane A). Read from the v1.10 program (Ghidra project `pod110`, retrore) and confirmed by the
unicorn oracle `tools/scripts/pod_explore_oracle.py` (1,000 cases, `PodExploreOracleTests`) and the eight DOSBox-X
traces (`PodTraceReplayTests`, the host's step on the GEO map; `PodGameTests`). The area loop's outline is in
`pod-ecl.md` section 2.3; this file is the command loop, the step, the map readers, the clock and the host.
Code: `src/GoldBox.Core/Explore/PodExplore.cs`, `PodAreaLoop.cs`; `src/GoldBox.Data/Pod/PodGame.cs`,
`PodGameHost.cs`; the Client's `Play/PodClient.cs`, `Play/PodClientPlayer.cs`, `Screens/PodExploreScreen.cs`.

Argument order note: Ghidra lists a Pascal routine's parameters last-pushed first (`tpov_00b2_02e7(3, 0xc)` is
pushed 0x0C, then 3). The oracle pushes in program order.

## 1. Tables

| Table | Where | Values |
|---|---|---|
| x step per facing 0–8 | DS:3EAC | 0, 1, 1, 1, 0, −1, −1, −1, 0 |
| y step per facing 0–8 | DS:3EB5 | −1, −1, 0, 1, 1, 1, 0, −1, 0 |
| clock limits, counters $0005–$000B | DS:6D0A | 10, 10, 6, 24, 30, 12, 100 |
| 3D / overland command line | DS:2F3A | seven words (Move, Area, Cast, View, Encamp, Search, Look); text key `PodExplore.CommandLine` |
| move mode's line | DS:2F63 | one word (Exit) |
| journal line | GAME.OVR 0x261D / 0x2640 (`tpov_0040` CS:23D7 / after it) | keys `PodExplore.JournalEntry`, `PodExplore.JournalEnd` |

## 2. Map readers (`tpov_012a`)

The map is the far pointer DS:A9EA: four 256-byte planes as PoR's GEO (walls N/E, walls S/W, event byte, barrier
bits). GEO blocks are 0x402 bytes; the loader ignores the 2-byte prefix (not 0x0400 in PoD), so the host reads the
planes from offset 2.

- `tpov_012a:0459(y, x)`: on the 16 × 16 grid.
- `:05b9(facing, y, x)` wall type, `:048a(facing, y, x)` barrier (1 where no wall, else plane 3's two bits),
  `:06bc(y, x)` event byte. Off the grid each returns 0 **only while DS:C580 (the running script) is 0 or 0x50**;
  otherwise the coordinate wraps (above 15 → 0, below 0 → 15). That is `AreaMap.Bounded` set per script
  (`PodExplore.Bounded`); the importer's area note "off-map wrapping not read" is settled by this rule.
- A facing that is not 0, 2, 4, 6 leaves `:05b9`'s result unset (machine artifact, s193; 0 here).

## 3. The command loop `tpov_0068:0214`

First statement: global byte 0x02 ($0003) := 0 (`PodExplore.CommandRead`). Then by game mode:

- **Mode 4 (3D).** A menu of DS:2F3A's words. Word 0 (Move) enters the move mode (DS:C591 := 1); 1 (Area): with
  global byte 0x19 ($001A) ≠ 0 the notice DS:2178 (read below, after section 11's handlers), else DS:A9F2 toggled, DS:C612 := 1 and the view drawn
  (`tpov_012a:0737`); 2 (Cast) `tpov_006b:04f2` when record byte 0x1ED = 0; 3 (View) `tpov_00aa:0c9d`; 4 (Encamp)
  returns 4; 5 (Search) byte 0x18 ^= 1 and the status line `tpov_00ec:301c`; 6 (Look) byte 0x18 |= 2, the status line, ten minutes on the
  clock (`tpov_00b2:02e7(2, 1)`), DS:880A := vector 1, returns. A key the menu does not take (DS:AAE6 ≠ 0) goes to the member keys
  `tpov_00aa:2f7b`. In the move mode (prompt "Exit"): Up = the forward key `tpov_0068:0000`, returns; Down / Left /
  Right turn by 4 / 6 / 2 (mod 8), the wall ahead read again, the view drawn, no return; Escape or the Exit word back to
  the menu.
- **Mode 3 with global byte 0x23 ($0024) ≠ 0 (overland).** The same menu; Move enters the move mode, Encamp returns
  4; in the move mode every extended key returns, the keypad's eight directions setting the facing first (Up 0, PgUp 1,
  Right 2, PgDn 3, Down 4, End 5, Left 6, Home 7; `PodExplore.OverlandFacing`).
- **Any other mode, or mode 3 with $0024 = 0:** no key is read; the loop returns at once (its return value is a
  stale local, machine artifact s193) and the area loop steps (`PodCommand.Pass`).

The Client follows decision s156 (one scheme for every module, the last Gold Box game's): no Move word; Up steps,
Down / Left / Right turn, Home / End pick the member, the six other words by their letters or ',' / '.' and Return.
The overland's arrows travel N / E / S / W; the diagonals are keypad 7 / 9 / 1 / 3 and PgUp / PgDn (Home / End stay
the member keys by s156, not the program's NW / SW: a question for the user).

### The forward key `tpov_0068:0000`

Global byte 0x20 ($0021) := 0; when `:048a` for the face ahead is not 0 and the square ahead is off the grid, that
coordinate is clamped (0 or 15) and byte 0x20 := 1. Oracle: 200 cases.

## 4. The step `tpov_0068:0664` and its moves

Called by the area loop after vector 0 when no NEWECL ran, after $0017 / $0018 := x, y (`pod-ecl.md` 2.3 step 8):

| Mode | Global byte 0x02 = 0xFF | Otherwise |
|---|---|---|
| 4 | := 0, no step | DS:AE7E := 1; when `:048a` is **exactly 1** the 3D move `tpov_0068:00a4`; then `tpov_00ec:301c` (redraw) |
| 3 | left as it is, no move | the overland move `tpov_0068:0153`, then `tpov_00ec:301c` |
| other | := 0 | := 0 |

Then `tpov_0111:096e` (the pictures freed, DS:AAC3 := 0, DS:AAD5 := 0xFF; host).

- **3D move `:00a4`:** the step sound DS:3DFE (root:5a00) and a 50 ms delay (root:76ac); x, y += the facing's steps,
  each wrapped (below 0 → 15, above 15 → 0); DS:A9F6 := `:05b9`, DS:A9F7 := `:06bc`; the clock (1, 1), or (2, 1)
  while byte 0x18 bit 0 (search) is set.
- **Overland move `:0153`:** the marker erased (root:6e21, `tpov_00ff:00cc`), $0017 / $0018 := $0025 / $0026, x :=
  $0025 + step clamped 0–37, y := $0026 + step clamped 0–14 (signed bytes), the marker drawn (`tpov_00ff:0000`,
  root:6e00), the clock (3, 12): twelve hours.

Doors: the step moves only on barrier 1; 2 and 3 (doors) refuse like a wall. No door menu in PoD's step.

## 5. The clock `tpov_00b2:02e7(unit, count)` and the effect countdown `tpov_00b2:0000`

Counters $0005–$000B (global bytes 4–10) are copied to words; `count` times: counter[unit] + 1 and the carry pass
`tpov_00b2:01e9` (counters 0–6 in order: at or above DS:6D0A[k], k < 6: counter[k + 1] + 1, counter[k] − limit; k = 6:
every list member's word at record +0xB0 (age) + 1, counter 6 − DS:6D16 (100), DS:9CFE := 1); stored back as bytes.
Unit 1 is the minute (the countdown's unit), 2 ten minutes, 3 the hour, 4 the day, 5 the month, 6 the year; unit 0 a
tenth of a minute (nothing to port: in the exploring code advances it).

The countdown: outside game mode 2 the per-member flags DS:82E6.. (0x48 bytes) are all set (FillChar 1); in mode 2
they stand and nothing is counted unless one of the first global byte 0x1F + 1 is set. Minutes = count × the limits
of the units below `unit` down to unit 1, a 16-bit product that wraps (oracle: unit 5 × 2 = 86,400 minutes counts
20,864; a month or more of rest counts only the remainder: an original quirk, kept). In passes of at most 10 minutes,
each flagged member (list order) has its flag cleared and its effects walked: duration 0 never ends; a duration above
the pass goes down by it and sets the flag again; otherwise the effect ends through `tpov_00e2:0104` (the spells
lane's; the host's default takes it off the list, the rest of that routine is `EffectHandlers`'s PoD end, `PodGame.ExpireEffect`).

CLOCK (opcode, `tpov_0040:1b23`) calls the same routine (`IEclHost.AdvanceClock` → `PodExplore.AdvanceClock`).

Oracle: clock 200 cases (with members, effects, ages, game mode 2 flags), overland 200, forward 200, 3D move 200,
step 200; all equal.

## 6. The host (`PodGame`, `PodGameHost`) and the lanes' entry points

- Save load: `.PTY` (or an engine save rebuilt by `PodEngineSave.ToOriginalFiles`): the global area, position,
  modes, wall set; the members with their `.THG` items (63 bytes) and `.EFX` effects (9 bytes); in 3D with
  DS:A9F8 > 0 the map global byte 0x12. Save write: `PodSaveGame.Build` → `PodEngineSave.FromOriginal`
  (`saves/pod/x.json` in the Client).
- LOADFILES' map → `PodGame.Loop.Map`; the wall set is the view lane's (DS:A9F8).
- CALL 1 (`tpov_0055:16b9`): the event byte read again; the wall ahead only when a redraw flag was set
  (`PodViewFlags.LastRefresh`; every setter of C584 / C586 is tracked since s176, section 15). CALL 2 (`tpov_0055:1285`): the VM's square forward, then
  the event byte and the wall ahead. The script switch reads the event byte (`tpov_0040:2960`).
- JOURNAL (`tpov_0040:23fd`): the cursor homed (no clear; run s176, section 14), "…journal entry N." printed, then the key wait (section 12's menu, then `tpov_0108:167d`, which is `root:4afb`(0x28, 0, 0x18, 0): the bottom row cleared (presentation, s193) its arguments, not the text window); the entries are
  kept for the Client's journal list (`PodGameHost.JournalEntries`).
- PROGRAM 0 → `PodHooks.StartMenu`; 1 → `PodHooks.AutoSave` (slot Z), then the game ends; 2 ends it; 9 and Encamp →
  `PodHooks.Camp` (true = interrupted, vector 3 runs).
- COMBAT → `PodHooks.Fight` / `Temple` / `Vault` / `Treasure` (by global bytes 0x30 and 0x13, the VM's choice);
  SHOP → `PodHooks.ShopStock` (the stock ids; the VM puts them on the treasure list) and `PodHooks.Shop`;
  SOUND → `PodHooks.Sound(music, n)`; the command line's Cast / View → `PodHooks.Cast` / `View`; an effect's end →
  `PodHooks.EffectExpired`. The VGA view: `PodExploreScreen.ViewDrawer`.
- Every hook left null refuses its screen: the bottom row says "NAME: NO PROGRAM DATA" and waits for a key.

### Redraw and start-up

- The view redraw `tpov_010e:0000`: nothing while DS:8814; with $0022 = 1 and $0024 = 0, or no full redraw asked
  (DS:AE7E = 0), the 3D view (`tpov_012a:0737`) in mode 4 only; otherwise the outdoor picture `tpov_0111:0b1c`
  (DS:7D08[$003A]) and `:0baf`. DS:AE7E := 0. `PodExplore.Redraw` returns the choice; the drawing is the host's.
- **The outdoor picture (s186, lane O).** `tpov_0111:0b1c`(v): `:096e`, then block v of `"bigpic1"` (CS:0B14;
  `root:1f82`(name, v, 0, 0, DS:AAD7)) unless DS:AADB = v and the copy is kept, `tpov_0111:0000`(v) (the colour
  cycling), DS:AADB := v, colours 32..255 into the DAC (`root:3acd` / `root:3b54` through DS:D51E; the kept copy:
  `root:3b54`(DS:CC1E, 0xE0, 0x20), its turned ranges as they were); a load shows the loading line
  (`root:5754` / `root:578d`, not drawn: load time). `:0baf`: the frame `root:1557` (the `text` layout), the picture
  (304 × 120) at cell (1, 1). On the overland (mode 3, +0x23 = 1) the marker follows (section 10) and the party list
  `tpov_00ec:07c0` is skipped (also while DS:880F is set). Client: `PodClientView.DrawOutdoor`, from
  `PodExploreScreen` outside the 3D view (DS:7D08[$003A]) or for ECL PICTURE 0xF0..0xFE (`IPodPlayer.OutdoorPicture`);
  the pictures' colour cycling runs in the Client (`PodClientView.Cycle`). DOSBox-X VGA:
  `view/overland_vga.png` (gate save to the overland), rows 0–22 equal outside the cycled colours
  (`PodAfterCombatScreenTests.The_overland_and_camp_screens_equal_dosbox`).
- The copy protection `tpov_0049:00f4` (a journal word asked) is left out, as Curse's PROTECT and PoR's code wheel.
- Start-up, the introduction and the main loop: section 8 (s176, lane A2); the start / character menu
  `tpov_0075:011f` stays the menus lane's. The Client enters from `--save` (no save: a new game, script 16).

## 6a. Host wiring (s176, lane W)

The lanes' Core ports put behind `PodHooks` and the Client. Data side: `PodHostScreens` (partials `.Sound`, `.Town`,
`.Fight`, `.Magic`), run on the logic thread through `IPodPlayer`; a hook a lane sets first stays. Client side:
`PodClientWiring.Attach` (one line in `Program.cs`'s `PodScreenFor`).

- **Clock, one store.** `PodGame.Camp` (a `CampState`) is set as `EclMemory.PodCamp`; with it `PodExplore.AdvanceClock`
  (CLOCK, Look's ten minutes, the 3D and overland moves) runs as lane G's `PodClock.Advance` (`tpov_00b2:02e7`), so
  DS:82E6's flags are the camp's. `PodExploreOracleTests` runs its 1,000 cases both ways. DS:9CFE is
  `EclMemory.PodYearCarried` (`PodGame.YearCarried`, `PodCampRest.YearCarried`), set by both clock ports and the
  rest-time carry. Its other writers (s215 xrefs): `tpov_005f:06fe` (the fight's `:03e1`), `tpov_0079:076c` / `:0a4c` (the game
  loaders), `tpov_00b2:02a1`; read by the fight `tpov_005f:0261`. The values (s215 W3): `:06fe` := 0 at the end of the after-fight
  ageing `tpov_005f:03e1` (`Fight.EndPod` clears the cell), the start-up `:076c` and the reset `:0a4c` := 0 (`PodStart.Writes`
  and `PodStart.Apply`), the clock carry `tpov_00b2:02a1` := 1 (every member's age word +0xB0 += 1).
- **Effects.** `PodGame.Effects`: an `EffectHandlers` with `PodRolls` and `UsePodEngine()` (lane F's `tpov_007c`); an
  effect's end goes through its removal `tpov_00e2:0104`. `FightKit.Create` does the same for a PoD fight. The handler
  unit's calls out: `tpov_0102:1276` = `FightSpells.PodClassLevel`, `tpov_00e2:2039` = Curse's effect add with message
  (`AddEffectWithMessage`; the text PoD's own, `PodText.CatalogueKey` = the `PodFx.*` catalogue keys, s187), `tpov_00ec:18ef` = the list removal
  (as ROB's), the stat / class recalculations = lane R's `PodRecalc` (`PodGame.UseRecalc`); the rest
  (`EffectHandlers.PodSeams`: heal, item add, unready, DS:AB3E's pick, the level drain's) stay in `Diagnostics`.
- **Camp.** (Since s198 the shell's `ShellCamp` between `PodCampMenu.Enter` / `Leave`, and Alter's Drop runs PoD's
  `PodDrop` through `PodHostScreens.Drop`; `pod-camp.md` section 7.) Until then `PodCampMenu` with Save (the Client's slot), View (the View hook), Magic (lane G2's `PodCampSpells`, its list
  window as a vertical menu, Cast refused until lane E2's camp cast), Rest (rest for preparation with PoD's rest-time
  menu and `PodRestTimeLine`), Alter (Order = `PodCampOrder`, Speed, Difficulty; Drop and word 3 refused), Fix
  (`PodCampFix`). The rest's heal is `PodRecalc.Heal(record, 1, false, mode = 5)`: the rest tick `tpov_00b2:0705` pushes `tpov_00e2:212c`(record, 1, 0), flag 0 = no maximum test (s215 W3). Words not in the catalogue
  (camp, Alter, Magic) are the command names.
- **Sound.** The SOUND hook: music → `PodSoundUnit.PlaySong`, effect → `PlayEffect`. The step's word DS:3DFE is effect
  10 (block 9; lane A had sent 0). Client: `PodClientSound` (songs `PodMusic.FromModule` on SotSB's driver player, effects
  `EffectFromModule` at 9,000 Hz, waiting for the one playing), `ClientAudio.OpenPod` / `RenderPod`; Ctrl-S also
  toggles the unit (mode 3 when sound is on, 5 when silent: POOL4.CFG's mapping not read; sound presentation, s193). Song 1 at the title is
  `PodHostScreens.TitleMusic`, not called (no title screen yet). The Amiga sound is not wired (no Amiga import here).
- **Town.** SHOP's stock = `PodShopStock.Ids` from GAME.EXE (the game folder, `--game` with `--module`); item templates
  from ITEM0 (`records/itemTemplates.json`), id 255 = `PodTreasureMaker.RandomItem`. The shop screen (`tpov_0052:071e`
  not ported): Buy lists the stock (`PodShop.ListRow` / `Price` by $0028) and buys with `PodShop.Buy` / `Copy`, no
  recount after paying; item names `tpov_00ec:0484` = `PodItemNames` (`PodHostScreens.AttachItems`; the Client's pages through `ItemNames.Compose(pod)`, s215). The vault: the slot's file
  (`PodVault.LoadName`) into the treasure buffer, Money / Items deposits (`PodVaultRules`, the let-go test), Exit writes
  `tmpVault.dat` (`saves/pod/`); View, Take, Pool refused; the save step's rename not wired.
- **Fight.** The hook builds lanes C / D's kit fight (start area from the VM: square, facing, 3D planes, dungeon arena,
  SETUPMON's sides) when the game has the recalculation and LOADMON gave monsters. LOADMON's loader `tpov_0055:0367`
  is not ported, so the ECL appends none and every fight is refused today. The rounds (`PodHostScreens.RunFight`) stay
  refused: PoD's handlers need `PodEffects.CombatOf` (PoD's raw combat record written back to the fight's), not built.
- **View.** Lane B's `PodViewScreen` as `PodExploreScreen.ViewDrawer` (3D only): the wall set follows DS:A9F8, BORDERS
  global byte 0x39, the area map DS:A9F2; the Client's palette shows the DAC. DOSBox-X `welcome_after`: 0 of 7,744
  pixels differ, in the Client on Xvfb and in `PodClientWiringTests`.
- **Start and end (s176, lane W2).** `PodGameFlow` (Data) runs CONTROL's loop (`PodControl`) and the main program
  (`PodMainProgram`, its pass split into `BeforeAreaLoop` / `AfterAreaLoop` because the Client runs the area loop one
  command at a time): with no `--save` the VACE intro (`PodVacePlayer` on `art/dos/vace/intro.*`, keys only end it after
  op 13), `PodIntro`'s TITLE pages with song 1, the title menu (the version line DS:27B5, Play / Demo; its time-out not
  run: the attract demo, presentation s193), the start menu, the area loop; `--save` enters the area loop at once as before. PROGRAM 1: the AutoSave
  hook writes slot Z (engine save `z`, no trimming); when the area loop sees the program ended, FINAL plays (no key),
  CONTROL restarts GAME with "1": the start-up values, slot Z loaded and erased, mode := the previous mode, no title or
  start menu. PROGRAM 2 and Exit to DOS end the run.
- **Start menu.** `PodStartMenuHost` (`IPodStartMenuCalls`) for `PodStartMenuLoop`: the thirteen names from the
  catalogue (MenuEntry0..10, the input entry, MenuEntry11), the questions as Yes / No, Create (`PodCharacterCreation`:
  the four lists, roll and reroll, name, Keep, save question, `Finish` with ITEM0's templates, the roster write; the
  icon editor not driven, the defaults kept: presentation, s193), Drop (`PodDrop`), Train (`PodTraining` with `PodPartyTools.Learnable`
  for the learn list), Add (`PodAdd` over `PodRosterFolder`: PoD `.pc` in `saves/pod/`, SotSB `.who` through
  `PodSotsbImport` when a SotSB folder is given: the Client passes its SotSB saves folder, `PodModule.SecretSaves`; the join `PodJoin`), Remove, View (the
  View hook), Load / Save (the Client's slot), Begin, Exit. Modify runs (`PodStartMenuHost.Modify.cs`); the
  class change runs (`tpov_0102:0e0c`, `PodStartMenuHost.ClassChange.cs`). The VM's DS:880C / 880D follow the loop; after Load
  the loaded modes stay: the load `tpov_006e:203e` takes DS:880D / 880C from the .PTY (`:23b7`, `:23d1`), then sets
  DS:8811 := 1 for Pools (0 for Secret) and DS:880C := 0 (`:2818`), so Begin's DS:880C := DS:880D enters the saved
  previous mode (read s187, `PodStartMenuHost.After`).
- **Town (lane H2's ports).** The temple hook (`tpov_004c:0b3c`: Heal's eleven rows by spell name, Repair, View; the
  heal `PodTemple.HealRoutine`, Restoration `PodRestoration`; Raise Dead / Resurrection, Remove Curse and the
  recalculation `tpov_00e2:186e` are wired (`PodHostScreens.Temple.cs`, `TempleRoutine`, `PodRecalc.Abilities`); the temple's lines show the text's name until their strings are in
  the catalogue (they are now: `PodTextCatalog` "PodTemple.*")); the treasure hook: COMBAT `tpov_0040:11fd` with no fight (DS:C58A = 0, neither the vault's
  +0x30 nor the temple's +0x13) runs the step after combat `tpov_004f:145f` whole (`PodHostScreens.AfterCombat`(g, null):
  the summary, the award, the loot menu; s184, before a Money / Items / Exit stand-in that gave no experience);
  the shop's View = the Items page (`PodHostScreens.ItemsPage`: Halve, Join, Sell, Id; Ready, Use, Trade, Drop refused
  for the items lane), Take, Pool, Share (`PodMoney`), Appraise (`PodItems.Appraise`).
- **Words.** Catalogue keys from the program's own strings (image DS + 0x9E70): `PodCamp.Menu` DS:32A5, `.Alter`
  DS:32F7, `.Speed` DS:2F11, `.Difficulty` DS:3320 (Exit added), `PodTemple.Menu` DS:316D, `PodStart.Unsaved` DS:19C8,
  `.AddFrom` DS:1C58, `.AddSources` DS:2E1B, `.AddPrompt` DS:1C81, `.AddWord` DS:2E44, `.Version` DS:27B5.
- **Client.** The bottom-line menus through lane M3's `PodMenu` (one `PodMenuState`, keys as ReadKey gives them, cells
  drawn from `PodScreen`); the text window through lane B2's `PodText` (font 8X8D0 block 201 from the game folder,
  PRINT's colour global byte 0x38); vertical lists scroll with the selection (`PodListWindow`; presentation, s193); the
  full-screen pictures (`PodVaceRequest`, `PodIntroRequest`) with their DAC on the Client's palette.

## 7. Formerly open (settled)

- Counter $0006 above its limit (the smoke run's 18 on Rolf's tour): **settled s176 (lane A3)**. The tour itself does
  it: ECL1 block 16 at $9DB7, `ADD #1, [$0006], [$0006]` once per tour step (after CALL 2, CALL 1 and DELAY), with
  no carry. Every script write into $0005–$000B (`ecl.py dis --vm pod` over the 56 blocks): that ADD, block 75's
  `ADD #1, [$0009]` and block 4's `SAVE #10, [$0008]`. The program carries such a value down one limit per later
  clock step, as the C# does; the status line shows the bytes as they are.
- The effect end `tpov_00e2:0104` (the spells lanes'): read s176, it finds the record by id when passed nil, calls
  the effect's handler off (`tpov_00e2:00bd(1, …)`) when the record's byte 4 is not 0, unlinks it, frees it (9
  bytes), then for id 0x0E `tpov_00e2:186e(5, member)` and for ids 0x0C / 0x26 `tpov_00e2:186e(0, member)`. Ported:
  `PodGame.ExpireEffect` runs the engine's removal with PoD's handler and those recalculations (`EffectHandlers.cs`).
- The text window's size and place, the status line, the view's place: PoD's VGA layout is not read (the Client's
  placeholder uses PoR's rows).

## 8. Start-up (s176, lane A2)

Code: `src/GoldBox.Core/Game/PodStart.cs`, `PodMainProgram.cs` (with `PodIntro`), `src/GoldBox.Data/Pod/PodFrameCompose.cs` (removed s194).
Oracle: `tools/scripts/pod_startup_oracle.py` → `tests/fixtures-private/pod/program-v1.10/startup.json`
(`PodStartOracleTests`).

### 8.1 The main program `root:0002`

The unit initialisations (every unit's empty or table init; `tpov_003d:0201`, `tpov_0040:2cf9`, `tpov_0055:1b6a`,
`tpov_0079:0a62`, `tpov_00ff:00f6`, `tpov_010e:0090` are empty), the configuration `root:1896` (`pool4.cfg`, missing →
Halt(1); its letters: sound device '1'–'5' → DS:92A8, video 'E' / 'T' / 'V' → DS:8834 0 / 1 / 2, input 'J' / 'M' /
'N' → joystick DS:C60C / mouse DS:C5C4: machine choices, the Client's settings, rule (b)), the start values
`tpov_0079:01d1` (8.3). Then:

- ParamStr(1) = "1" (the word at root:0000): DS:C5C0 := 1, the loader `tpov_006e:203e(1)`, game mode := the previous
  mode, the redraw `tpov_00ec:2ed1`.
- Else: DS:8816 := 0, the introduction (8.2), `tpov_00ec:3e0e`, the title menu `tpov_0108:1009` with the prompt DS:27B5
  (the version line) and the words DS:2B3B (Play, Demo) under the time-out DS:AAE8 = 3000; the answer → DS:7DDE
  (1 = Demo → DS:880E := 1); the palette; DS:C5C0 := 0 (written only here: a resumed game skips the start menu in
  every pass). The time-out is in hundredths of a second (`tpov_0108:1009` at `:1335`–`:136c` compares the DOS clock
  `root:539d` since the menu opened with the long DS:AAE8 / AAEA) and answers DS:AAEC, which root:014d / root:02ab set
  to 1 before each title menu: **Demo** after 30 s (50 s after a demo). DOSBox-X s176 (section 14): the title menu at
  41 s, the demo at 71 s.

The loop, for ever: `root:5a98` (a song stopped; `IPodMainHost.StopSong`, also `root:5a1b` after the demo's introduction), the palette; the demo sets the delay factor global byte 0x11 := 9,
else DS:8816 := 1 (name only); unless the demo or a resume (DS:C5C0, never cleared): the start menu `tpov_0075:011f`, the
copy protection `tpov_0049:00f4` (Halt(0) when it fails) and its four flags DS:C5BB–C5BE checked (Halt(0) when one is
0), then the overland's frame `root:1557` (mode 3 with $0024 = 1) or the 3D frame `root:153b`, and the party list
`tpov_00ec:07c0`; the view window `tpov_012a:0156`; the area loop `tpov_0040:2a30`; the reset `tpov_0079:08a7`. After a
demo run: the effect word DS:3DE8 (255) through `root:5a00`, the introduction, `root:5a1b`, the keys emptied, the
title menu again (time-out 5000; DS:880E := the answer is Demo), the effect word DS:3DEA (0).

Left out (N): the copy protection `tpov_0049:00f4` with its word helper `tpov_0049:0000` and the four checks (as
Curse's PROTECT, PoR's code wheel); the HeapError handler `root:0342` (out of memory). Port: `PodMainProgram`
(`Start`, `Pass`) on `IPodMainHost`.

### 8.2 The introduction `tpov_003d:00fc`

DS:7DE1 := nil, `tpov_0111:096e`, the mouse cursor hidden, the screen cleared, song 1 (`root:5a31(1)`); TITLE block 1
with its palette at (0, 0), wait 5 s. A key there: the title page; else the screen cleared and block 2, wait 5 s, then
the title page. The title page `tpov_003d:008e`: block 3 with its palette, wait 20 s; then the mouse cursor shown
(`tpov_003d:007e`). The wait `tpov_003d:0000(n)`: the keys emptied, the DOS clock (hundredths, `root:539d`) until a
key, n × 100 hundredths (a 16-bit product) or the clock reading less than at the start (midnight); the keys emptied
again; 0 for the time out, 1 for a key. Port: `PodIntro`.

### 8.3 The start values `tpov_0079:01d1` and the reset `tpov_0079:08a7`

Both: the global area cleared, then bytes 0x11 := 4, 0x15 := 0, 0x1F := 0, 0x21 := 1, 0x26 := 3, 0x38 := 10; the script
area cleared; DS:A9F3–A9F7 := 7, 13, facing (0 at start-up, **2** after the reset), 0, 0; the wall set DS:A9F8 := 0;
game mode 4, previous mode 0; the party list empty; DS:880A := $8000 and the variables of `PodStart.Writes` (DS:8811,
8814, C58A, C591 … cleared; DS:AAD5 / AAD6 / AADB := 0xFF; DS:B012 / B013 := 0xDB / 0xE8, meaning unnamed; `PodStart` writes the same). The start-up
alone also clears the demo flag DS:880E, the treasure items DS:A7CA, DS:D92A (0x21F6 bytes) and more tables, sets DS:8810 := 1, AB36–AB38 :=
10, 13, 15, and DS:C5C3 := 1 only with a mouse; the reset alone sets DS:C5C3 := 1, DS:C593 := 0 and clears the text
window (`tpov_0108:167d`), and keeps DS:880E (the demo). The start-up also allocates the heap blocks, loads
`cursor` block 1 (DS:C5A1, transparent colour 13), ITEMS (DS:94D6, 0x810 bytes), ITEM0.DAX (`tpov_0079:0024`, PoD's
item table; missing → an error line and Halt) and ZOUNDS.DAX (`tpov_0079:0121`, the effects), the palette and the screen's row
tables: the importer's and the host's. Oracle: 40 + 40 cases, every listed variable and both areas equal; the ones
`Writes` leaves out vary across the cases (not written).

### 8.4 The animation-frame step `root:11ce` (and `root:1160`, `root:125f`, `root:1237`)

The picture DS:AA59's pixels (from +0x1B, a fixed 0x1E40-byte buffer) become frame i of the frame table DS:AA35 (far
pointers; DS:AA1F the packed sizes; DS:AA31 the base frame, kept unpacked): nothing with no table; the base frame is
moved as it is; any other is unpacked into a fresh buffer (`root:125f`: while fewer than the packed size of input bytes
are used, c < 0x80 copies c + 1 bytes, else 257 − c copies of the next byte; the output is not bounded) and XORed with
the base frame (`root:1237`). `PodAnimation.Compose` is the importer's side of the same. Oracle: 20 frames equal.

## 9. The view flags, PICTURE and CALL 1 (s176, lane A2)

Code: `src/GoldBox.Core/Explore/PodViewRedraw.cs` (`PodViewFlags` on `EclMemory.PodView`). Oracle cases "redraw"
(200), "picture" (200), "refresh" (100).

Flags: DS:AE7E (full redraw), D91E (frame copy), C584 (a picture is up: PICTURE and the encounter draw
`tpov_0055:046d` set it; the script init, EXIT, COMBAT, the area loop after its step and the closing PICTURE clear
it), C588 (the script init sets it), C589 (`EclMemory.PodMoved`), C586 (set only by the encounter draw `tpov_0055:046d`, section 15; s176 lane A3
corrects "never set") and C58B (tested and cleared, never set: dead; every write scanned s176),
C56E / C56F (a picture on), AA08 (picture flags; presentation, s193), 880F (an outdoor picture outside mode 3).

- The redraw `tpov_010e:0000` (section 6) leaves AE7E set when it returns early outside mode 4 (the 3D path); the 3D
  path copies the frame (`root:3b54`(DS:D21E, 0x94, 0x20)) when D91E is set and clears it. The outdoor picture is
  DS:7D08[$003A] (0xF0, 0xF1, 0xF2, 0xF2, 0xF5 for $003A 0–4).
- **PICTURE** `tpov_0040:07db`(v): v = 0xFF: when C584 or C586 is set and not (previous mode 4 and mode not 4): AA08
  := 0, D91E := 1, AE7E := 1, the redraw, C584 := C586 := 0; then C56E / C56F := 0. Else D91E := 1, C56F := 1, C584 :=
  1; v < 0xF0: PIC block v loaded (`tpov_0111:01f1`("pic", v, 0)), frame 0 drawn at (3, 3) (`tpov_0111:00a8`); else
  with $0024 = 1 and $0022 = 0 the overland's art freed (DS:C61A, C616; C615 := 0), the outdoor picture v, D91E := 1,
  in mode 3 the party marker drawn (section 10), else 880F := 1; AE7E := 0.
- **CALL 1** `tpov_0055:16b9`: the event byte read again; when any of C584, C586, C588, C589, C58B: C56E / C56F := 0,
  AE7E := 1, the redraw, the status line `tpov_00ec:301c`, the five flags cleared, the wall ahead read again
  (`PodViewFlags.LastRefresh`; `PodGameHost.Call` reads it only then: section 15).
- **CALL 3** `tpov_0040:1e4a`: frame DS:AA34 of the loaded picture drawn at (3, 3) (`tpov_0111:00a8`(frame, 1, 3, 3),
  the mouse cursor hidden around it), AA34 + 1 and past AA33 back to AA32, the delay factor × 100 ms
  (`PodViewRedraw.AnimationStep`; the pixels: `PodFrameCompose` (removed s194)). CALL ids other than 1–3 do nothing; PROGRAM ids
  other than 0, 1, 2, 9 do nothing (compare chain at `tpov_0040:1f4a`, s176). PROGRAM 0's tail after the start menu:
  unless DS:AAD5 = 9, with $0022 = 0, $0024 = 1 and DS:C594 = 0, the redraw `tpov_00ec:2ed1` and the marker (section
  10): the host's.
- The step, the area loop's AE7E := 1 writes and `PodAreaLoop.Redraw` do not go through `PodViewFlags.Full` yet: only
  PICTURE, CALL 1 and `PodViewRedraw.Run` keep it.
- EXIT `tpov_0040:0000` and COMBAT `tpov_0040:11fd` clear C56E / C56F and C584; COMBAT also sets D91E and clears 880F;
  CLEARBOX `tpov_0040:1b81` clears 880F and redraws the 3D frame (`root:153b`), the party list and the status line
  twice, C58F := 0, C582 := 1 (the host's; the PoD host's `ClearBox` clears the text window instead: a seam).

## 10. The party marker on the overland `tpov_00ff` (s176, lane A2)

Code: `src/GoldBox.Core/Explore/PodOverlandMarker.cs`. The overland map is a full-screen picture of 8 × 8 cells;
square ($0025, $0026) is cell (x + 1, y + 1). `tpov_00ff:0000`: `root:28f4`(x + 1, y + 1, DS:9DB8) grabs the cell,
`root:23f4` copies DS:9DB8 into DS:9DBC (mode 0) and puts the cursor DS:C5A1 over it (mode 1: its transparent colour,
byte +0x16 = 13 from the loader `root:1f82`), `root:2b1b` puts DS:9DBC at the cell, then the screen's per-row dirty
tables DS:884E (0xA8 flags), 88F6, 8A46 (filled 0xFF), 8B96 (0x150 bytes each: the spans `root:3727` / `root:42f6`
copy to the screen) are reset: rule (b). `tpov_00ff:00cc` puts DS:9DB8 back (before the overland move). Oracle: 100 +
100 cases (the calls, their arguments and order; the tables).

## 11. The VM's control handlers and the command keys (s176, lane A2)

Dispatcher `tpov_0040:2685` (compare chain): 01 GOTO `:008a` (PC := operand 1's raw word), 02 GOSUB `:00a7` (load 1,
push `tpov_0055:11f8`), 13 RETURN `:0aa2` (PC + 1; pop, or EXIT on an empty stack), **16–1B IF** `:0be5` (PC + 1; when
the flag DS:B008[op] is clear the skip `tpov_0055:1464`: the next opcode's operands loaded by its count, 1–6, or PC + 1;
DS:B025 := the skipped opcode; all 256 opcodes equal to the profile's `SkipCount` under emulation), 33 PRINTRET
`:1b58` (PC + 1, DS:C583 := 0, the text row DS:9D93 + 1, column 1), **3A DELAY** `:176a` (PC + 1, `root:76ac(600)`:
600 ms whatever the delay factor; the host used $0012 × 100 ms before), 3D CLEARBOX `:1b81` (section 9); 42h–FFh do
nothing (`:290b`). The run loop `tpov_0040:290d` (section 2.2 of pod-ecl.md): `EclVm.RunFrom`.

The text operand's unpacker `tpov_0055:0b27`(slot, n) with the character map `tpov_0055:058b` (code < 0x20 → + 0x40):
the slot cleared, n packed bytes after the PC unpacked 6 bits at a time (a trailing partial code dropped, code 0
nothing), the slot kept to 255 characters; `EclText.Unpack` / `Slot`. Oracle: 200 texts of 1–255 bytes equal. The
raw-field join `tpov_0055:0567` (high · 256 + low) is `EclVm.RawWord`.

The Area word with $001A ≠ 0 (`tpov_0068:0214`): unless ParamStr(3) equals the developer word DS:C5A6 (left out: a
developer switch), the bottom-row notice DS:2178 (`root:54b0`(text, 14, 0): row 24 cleared, the text in colour 14, the
delay factor × 100 ms, the row cleared), no area map: `PodAreaLoop.Notice` (key `PodExplore.AreaNotHere`).

The member keys `tpov_00aa:2f7b`(scan), reached from the command menu when the menu did not take the key (DS:AAE6):
with a mouse pick (DS:C5C4, C5C5, a clicked member DS:9CF6) that member, the click cleared; else Up (48h) the
previous member (the first wraps to the last), Down (50h) the next (the last wraps to the first). `PodMemberKeys`
(oracle 200 cases). The Client's scheme (s156: Home / End) is unchanged; the program's Up / Down in the menu mode
are a seam for the Client.

**The member pick `tpov_00ec:3497`(prompt, a, b, var member)** (read s186, `PodMemberPick`; host
`PodHostScreens.PickMember`, the Client's `PodClientPlayer.PickMember`). The prompt (copied to 40 characters) and one
space (CS:3495) before the words DS:2BB6 (Select, Exit) on the menu `tpov_0108:1009`(…, 1, mode 2 or 6); DS:C591 (the
move mode) saved and cleared, DS:C5C3 set in game mode 0 and put back after each menu, DS:AADE := b and DS:AADF := the
current member DS:9CEE on entry (DS:AADE := 0 and DS:C591 back at the end). Each pass: the party list `tpov_00ec:07c0`
on the var's member (the lit one), the word table `tpov_0108:00cb`(a) (words 0..a: Select and Exit with a, Select
alone without it, so WHO has no Exit word), the menu (with the keypad: digits 8 / 2 also Up / Down). Until the answer is below 2 (a
word) or 0x1B: with DS:AAE6 (an extended key) Escape answers nil with a, else keeps the lit member; Down (50h) the next
(link +0x1E3; the last wraps to DS:9CF2), Up (48h) from the keyboard the previous (the first wraps to the last); Up
made by a mouse click (DS:C5C5) the member DS:AADF with b, else the mouse pick DS:9CF6, which also becomes DS:9CEE.
Without DS:AAE6: Exit (1) answers nil with a, else the lit member; Select (0) the lit member. The menu's mouse code
(`tpov_0108:0590`'s routine): a click on a party name other than DS:9CEE or DS:AADF sets DS:AADF (b) or DS:9CF6
(no b) and answers the extended Up; a click on one of those two answers the lit word (`tpov_0108:043c`). That
compares the click with the wrong members (`original-bugs.md` "PoD member pick"): the port lights a clicked name and
picks it on a second click (with b DS:AADF follows the last click, so the entry member and the last clicked one are the
two it compares). Callers: WHO `tpov_0040:1c0b` (prompt, 0, 0, var DS:9CEE: it always answers), Trade
`tpov_00aa:1ac7` and the coin Trade `:2777` (1, 1, from the member given), Lay / Cure `:3365` / `:3488` (1, 0, from
the first member DS:9CF2), the camp cast's target `tpov_00bb:1156` (1, 1, from DS:9CE6 or the caster). Tests:
`PodMemberPickTests`, `PodCampCastHostTests`, `PodClientInputTests.The_member_pick_answers_by_key_and_click`.

The menu helpers `tpov_0055:0e45`, `:0f49`, `:1031`: section 12; COMBAT's `tpov_0055:1740`: section 13.

## 12. The menu helpers `tpov_0055:0e45`, `:0f49`, `:1031` (s176, lane A3)

Code: `src/GoldBox.Core/Explore/PodMenuHelpers.cs`. Oracle `tools/scripts/pod_menu_helpers_oracle.py` →
`menu-helpers.json` (500 + 300 + 100 cases, `PodMenuHelpersTests`).

- **`:0e45`(var line, var hotkeys, var count)**, the '~' line: hotkeys := '', count := 0; for i := 1 to the length
  **on entry**: a digit or capital (the set CS:0E25) + 0x20; then a '~' is deleted (System.Delete(line, i, 1)), the
  character now at i upper-cased and appended to the hotkeys (String[40]), count + 1 (a byte). The loop runs past
  the shortened end over the old bytes; a '~' there (a line ending in '~') makes '~' itself a hotkey. Unlike the
  Client's `AmigaView.TildeCase` it keeps the whole buffer and returns the hotkeys.
- **`:0f49`(prompt, line, escape, arg)**, the one-line wait menu: the line through `:0e45`, the window
  `tpov_0108:00cb`(count − 1), then `tpov_0108:1009`(prompt, line, 1, arg) until the answer is below count, or 0x1B
  with escape set; an extended key (DS:AAE6) outside mode 3 with the global byte 0x21 = 1 goes to the member keys
  `tpov_00aa:2f7b` between `tpov_00ec:0987`(0 / 1, member) and the menu asks again. Escape answers 0. Callers:
  PARTYSTR `tpov_0040:1641` and JOURNAL `tpov_0040:23fd` (the line DS:0E34 "~Press button or enter …", escape on,
  arg DS:C584; then `tpov_0108:167d`), HMENU `tpov_0040:0fe1` (its choices joined into a String[80], escape off).
  The VM's PARTYSTR / JOURNAL still call `Host.WaitKey`: the Up / Down member keys while that line waits are a seam
  for the Client (`PodMenuHelpers.Wait`).
- **`:1031`**, VMENU's call: the line through `:0e45` and dropped (dead work; VMENU passes an empty one), the window
  `tpov_0108:00cb`(1), the list `tpov_0108:1d45`(prompt as String[40], DS:2B8D "Select", the caller's column, row,
  right, bottom, list, start, 0, and its three var parameters); the answer is dropped.

## 13. COMBAT's terrain fighters `tpov_0055:1740` (s176, lane A3)

Code: `src/GoldBox.Core/Ecl/PodFightSetUp.cs`, hooked in COMBAT (`EclVm.PodFightSetUp.cs`; COMBAT `tpov_0040:1278`
calls it whenever monsters are present, after `tpov_0111:096e`). Oracle `tools/scripts/pod_fight_setup_oracle.py` →
`fight-setup.json` (300 cases, `PodFightSetUpTests`).

t := the global byte 0x39 ($003A). The monster DS:08D8[t] (0x3B, 6, 2, 8, 0x3B) is loaded (`tpov_0055:0367`: the
record with its own item and effect lists); status 0x1ED := 9 (held off the map until spell 126
brings it in: docs/re/pod-combat.md, the fight start), byte 0x147 |= 0x32: every MON1CHA record has 0x147 = 0x80 or
0xB2, so the byte comes out 0xB2, the computer-run bit 0x80 with morale 0x32 (the morale test `tpov_0062:11e7` /
`:124e` doubles the low seven bits, 100: it never breaks) (s215); the
combat icon DS:08DD[t] (the same five bytes) into slot DS:B029 (`tpov_013e:0182`(picture, slot)), 0x19C := B029; the
record goes on the end of the party list, DS:C595 + 1 (a byte). Then while fewer than ten and C595 < 63 a copy (the
whole record moved) whose item and effect lists are copied by putting each new node at the head, **so a copy's lists
are in the reverse order**; appended, C595 + 1. B029 + 1 once; the current member restored. No difficulty scaling,
no undead count, C58A untouched. A $003A past 4 reads past the tables (machine artifact, s193: the port adds nothing). The C# hands the
records to the host's LOADMON entry (`PodLoadMonster`) and adds them to `PodMonsters`. LOADMON `tpov_0040:037c` copies its
records' lists the same way (`:05dd`–`:06a4`): its C# copies were in list order before s176 and are reversed now.

## 14. Confirmed by running (s176, lane A3)

- **The control handlers.** `tools/scripts/pod_vm_control_oracle.py` → `vm-control.json` runs small scripts through
  the program's own run loop `tpov_0040:290d` (every call out of `tpov_0040` / `tpov_0055` logged):
  GOTO, GOSUB (GetMem 6 per frame) and RETURN (FreeMem; on an empty stack the EXIT), PRINTRET (no call), DELAY
  (`root:76ac`(600)), CLEARBOX (`root:153b`, `tpov_00ec:07c0`, `tpov_00ec:301c` twice), JOURNAL (`tpov_00ec:142f`(n),
  the line in window 1 rows 0x11–0x16 colour 10, then section 12's wait), PARTYSTR (the wait), PICTURE, CALL 1 (a
  redraw only on a flag), CALL 2 (the square forward: facing 0 y − 1, 2 x + 1, 4 y + 1, 6 x − 1, others nothing, then
  the event byte and the wall ahead), CALL 3 (frame, delay factor × 100), other CALL ids nothing.
  `PodVmControlOracleTests` runs the same scripts on `EclVm`: the steps, the host calls and CALL 2's square equal.
- **The start.** DOSBox-X with no key (`tests/fixtures-private/pod/dosbox-v1.10/trace_demo_boot`): the logo (TITLE
  block 1), block 2, the credits page for 20 s, the title menu, the demo after its 30 s time-out; the dump before the
  first instruction is the start values `tpov_0079:01d1` plus the demo's speed (global byte 0x11 = 9), DS:880E = 1,
  script 4 (`PodDemoBootTraceTests`). The main program's Play path and the start menu are the existing traces'.
- **The overland marker.** DOSBox-X frames on the gate save's overland (`view/overland_a/b/c.png`): from (6, 12)
  Up to (6, 11) and Right to (7, 11) only the marker's cells change, at pixel ((x + 1) · 8, (y + 1) · 8)
  (`PodOverlandMarkerDosboxTests`).
- **The command menu `tpov_0068:0214`** (mode 4), run with scripted menu answers (`command` cases in
  `vm-control.json`, 32; `PodVmControlOracleTests.Command_loop_matches_tpov_0068_0214`): every pass `tpov_0108:00cb`(6)
  and the menu `tpov_0108:1009`(DS:278C, DS:2F3A, 1, 0); Move: `tpov_0108:167d`, DS:C591 := 1, the move mode's menu;
  Area: A9F2 toggled, DS:C612 := 1 (not kept by the C#), the 3D view `tpov_012a:0737`; with $001A ≠ 0 the notice
  `root:54b0`(DS:2178, 14, 0) instead; Cast `tpov_006b:04f2` only with record byte 0x1ED = 0; View `tpov_00aa:0c9d`;
  Search: byte 0x18 ^= 1 and the status line `tpov_00ec:301c` (no view redraw); Look: byte 0x18 |= 2, the status
  line, `tpov_00b2:02e7` pushed (1, 2) (once, unit 2: the C#'s `AdvanceClock(m, 2, 1)`), DS:880A := DS:8802 (vector
  1), returns 6; Encamp returns 4; an extended key in the menu: `tpov_00ec:0987`(0) / the member keys / (1) and the
  status line; in the move mode Left / Right / Down turn by 6 / 2 / 4 with the wall read (`tpov_012a:05b9`), the view
  and the status line, Up the forward key (`tpov_012a:048a` logged) and returns 0xFF, Escape or word 0 back to the
  menu. Every exit runs `root:1637` (`0142:0217`) (a window call; presentation, s193). The C# words leave the same
  A9F2, byte 0x18 and facing.

## 15. The encounter draw `tpov_0055:046d` (s176, lane A3)

Code: `src/GoldBox.Core/Explore/PodEncounterDraw.cs`, run by SETUPMON `tpov_0040:02e3` and APPROACH `tpov_0040:07a0`
(`EclVm.PodLastEncounterDraw`). Every write to DS:C584 / C586 / C588 / C58B / C589 in the image was scanned (s176):
C584 is set only by PICTURE `tpov_0040:07f4` and here (`:0521`), C586 only here (`:04dd`).

`:046d`(sprite, picture, distance, var C56E): with C56F clear and a sprite (≠ 0xFF): C56E clear → with DS:A9F2 set
A9F2 := 0, AE7E := 1, D91E := 1, the view redrawn; with $0022 ≠ 0 the sprite loaded (`tpov_0111:01f1`(sprite, 1)),
C56E := 1, C586 := 1; C56E set → AE7E := 1, the view redrawn; in mode 4 the sprite drawn at distance + 1
(`tpov_0111:0a91`). Then with C56F still clear, a close-up (≠ 0xFF), distance 0 or no sprite, mode 4: C584 := 1,
the picture loaded (`tpov_0111:01f1`(picture, 0)), C56F := 1, frame 0 at (3, 3), D91E := 1. Oracle: 300 cases in
`vm-control.json` (`PodVmControlOracleTests.Encounter_draw_matches_tpov_0055_046d`).

