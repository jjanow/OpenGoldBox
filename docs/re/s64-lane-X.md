# s64 lane X: play routines (start-up, area loop, exploring, the ECL VM's top)

Statuses as in the common brief: **exec** (an oracle runs the routine, or a caller that reaches it untrapped, and an
xUnit test compares the port's output with the program's), **left** (not run, with the reason), **N candidate**.
Fixtures are in `tests/fixtures-private/por/program-v1.3/`; all tests are in `tests/GoldBox.Core.Tests/`.

## Routines

| Routine | Status | Oracle / test | Note |
|---|---|---|---|
| 0x3C73 ECL dispatcher | exec | `por_ecl_oracle.py` dispatch / `EclLoopProgramTests.Dispatcher_maps_the_opcodes_as_the_program` | every opcode 0..255: 61 handled by 49 handlers, as `EclOpcodes.Por13`; shared handlers share the operand shape; no case leaves the PC (Hang) |
| 0x211D CHKPARTY helper | exec | `por_ecl_oracle.py` chkparty / `EclLoopProgramTests.Chkparty_helper_writes_as_the_program` | 400 cases, the writer 0x814A run: zones, record, position, disk byte equal |
| 0x3EB7 ECL run loop | exec | `por_ecl_oracle.py` run / `EclLoopProgramTests.Run_loop_matches_the_program` | 620 runs (every vector of the 29 scripts × 4 states, made-up byte runs with unhandled opcodes and DS:49FF): PC, opcode and DS:6F7E per pass, stop, zones, script area, flags, record, position, disk, RandSeed |
| 0x403E area loop | exec, fixed | `por_arealoop_oracle.py` / `AreaLoopProgramTests` | 800 cases; see "Differences" |
| 0x3EFA after a script switch | exec, fixed | same (run inside 0x403E) | vectors 4/0/1 order, view modes, DS:49F9, $6DD5, current member; DS:49FF fixed |
| 0x3B19 camp entry | exec, fixed | same (key E) | vector 2, camp menu (scripted flag), vector 3; the wipe-then-switch case fixed |
| 0x17054 explore command routine | exec | same (keys through 0x2CC8C) | 3D and overland lines: arrows, A (and the $49FB message), S, L, E, C (status test in 3D only), V, member keys, other keys |
| 0x17438 step / door menu / turn | exec | same | $6DC9 cancel, barriers 1/2/3, the door line offered, Bash / Pick / Knock answers and Exit, the seal, bumps; the overland branch |
| 0x16D58 forward key | exec | `por_explore_oracle.py` forward / `ExploreProgramTests` (and inside the area loop) | 500 cases, blocks 0/10 bounded |
| 0x16E06 move | exec | explore move / `ExploreProgramTests` | 500 cases: position wrap, wall / event bytes, door flags, clock (0x241A1 run), step cue |
| 0x166CB barrier seal | exec | explore seal / `ExploreProgramTests` | 300 cases; odd facings change nothing in the program (Core is never called with one) |
| 0x16EE3 overland step | exec | explore overland / `ExploreProgramTests` | 600 cases on the program's DS:3648, river message and flag, clamps, 12 hours |
| 0x20D50 the land recovers | exec | `por_recovery_oracle.py` / `RecoveryProgramTests` | the routine's call sequence, still and animated (recolours by sheet, flag, tile and map; views; redraws; pauses) against `OverlandRecovery.Run` on the importer's tables. The recolour 0x649C itself is OverlandRecoveryTests' |
| 0x1EEAA monster loader | exec | `por_monster_oracle.py` / `MonsterLoadProgramTests.Monster_loader_matches_the_program` | every MON<d>CHA block of disks 1–8 twice (344): record, effects, items, RandSeed |
| 0x1F248 ADDNPC | exec | same oracle, npc / `MonsterLoadProgramTests.Addnpc_record_matches_the_program` | 516 cases (every block × 3): the $6E3E < 8 guard (VM ADDNPC), morale, class pick, body / head bytes, RandSeed |
| 0x2F9BE GEO loader | exec | same oracle, geo / `MonsterLoadProgramTests.Geo_loader_matches_the_program` | every GEO block (29): planes over a random buffer, $49C5 |
| 0x31C34 icon loader | exec, fixed | `por_iconload_oracle.py` / `GoldBox.Client.Tests` `IconLoadProgramTests` | 217 loads (434 pictures): every CPIC<d> (with its disk byte), COMSPR, ICON, CHEAD / CBODY (S, T) block below 0x80, START 0x4751 and the recolour 0x649C run; planes and mask equal `CombatArt.Monster` (13 → 8), `CombatArt.Sprite`, `PorOverlandArt.MarkerPicture` (13 → 0 kept opaque) and the plain CHEAD / CBODY pictures (T: + 0x40). Fixed: CPIC by the loading disk (below) |
| 0x2E03F overland window layout | exec | `por_overlandframe_oracle.py` (lane T's EGA model) / `OverlandFrameProgramTests` | 16 patterned screens: the three windows (blanked, framed) equal the Client's `Chrome.Clear` + `Chrome.Box`, and the DOS branch's frame cells (no braid at (16, 16)) equal the program's. It sets no state |
| 0xE600 game start-up | exec | `por_startup_oracle.py` / `StartupProgramTests` | outside calls trapped and logged, DS poisoned: zones and map zeroed, the square, door flags, view modes, speed, typing, area map, marker counter, picture flags (the new game's $49FF = 3), DS:6B29, the backdrop bytes, DS:49FF clear, and the load order (8X8D ×2, SQRPACI ×2, 13 icons, ITEMS) match the engine's new-game state (`EclMemory`, `DoorMenuFlags`, `PorGame.NewGame*`, `BackdropRule`). The wall-set words DS:6AB2–6ABD (0, 1, 0xFFFF ×4) agree with `UnstartedSave`'s comment, not compared by the test (a private constant) |
| START 0x0006 main program | exec | `por_main_oracle.py` / `GoldBox.Client.Tests` `MainProgramProgramTests` | from the entry point with a made-up PSP (DS:4422), every far call trapped and logged, ParamStr and the compare run: 15 command tails. The stage order (configuration, start-up, introduction and code wheel unless ParamStr(1) is the program's word, party menu, view colours, area loop, exit) equals the Client's flow with `HallScreens.IsProgramWord` on the same tail (case-sensitive; spaces and tabs delimit). The code wheel is N |
| START 0x4354 start-up configuration | exec (rule) | `por_config_oracle.py` / `ConfigProgramTests` | 144 POOL.CFG line sets, the Turbo Pascal file calls served: the sound letter (T → 0, P → 1, else 2, case-sensitive) equals the new `PcSoundConfig.FromLetter`; the video letter E gives EGA (DS:4A1E = 1, mode 0x0D, the palette), T Tandy and the rest CGA (not modelled: the engine draws EGA, s58); the installer letter F sets DS:49D1, read nowhere in the engine. The Client takes `--sound` instead of POOL.CFG, so only the letter rule is compared |

## Ledger entries (per oracle)

**`por_explore_oracle.py`** → `explore.json`. Roots: O:16D58, O:16E06, O:166CB, O:16EE3. Trapped: S:8BBC (START
08AE:00DC, sound), S:7DF8 (START 0709:0D68, message line). Untrapped and reached: O:2EC47, O:2EC16, O:2ED72, O:2EE71,
O:241A1, O:23DCC, library FillChar. Direct credit: 0x16D58, 0x16E06, 0x166CB, 0x16EE3 (and 0x2EC47 / 0x2ED72 /
0x2EE71 / 0x241A1 through the compared position, bytes and clock).

**`por_ecl_oracle.py`** → `ecl_loop.json.gz`. Roots: O:3C73, O:211D, O:3EB7. Trapped: in dispatch every handler
entry (O:0D47 … O:3BC3, the 49 of the ledger's ECL table); in run every handler except O:0D47, O:0E3A, O:0E57, O:0E6C,
O:0EE9, O:0F7A, O:0FD8, O:17E5, O:1833, O:1898, O:1B35, O:1BA4, O:1C02, O:263E (those run), plus O:2F6FF (wall sets,
logged), S:B1BF / S:B1D4 (GetMem / FreeMem from the arena), S:41F8 (EXIT's message); O:3EC5 hooked (pass log, cap
300, DS:49FF). Untrapped: the operand loader O:7609 / O:74D3, reader O:82DF / O:7C8F, writer O:814A / O:7F47, IF skip
O:9379, GOSUB stack O:8E24, START 0x896A. Direct credit: 0x3C73, 0x211D, 0x3EB7 (the handlers run are already W by
golden captures; their effects are compared too).

**`por_arealoop_oracle.py`** → `area_loop.json.gz`. Root: O:403E. Trapped: O:2CC8C (menu: command-line keys and door
answers), O:196A0 (camp, scripted flag), O:17CD2, O:21AED, O:23819, O:2DCF4, O:2EEF4, O:31C34, O:20D50 (logged),
O:2E55D, O:7814 (serves the synthetic block), O:202BB, O:3A15 (CALL, used as DS:49FF := 1), O:2F6FF; S:3379, S:1307,
S:34AB, S:36FE, S:8BBC (sound, logged as step / bump), S:7DF8 (message), S:41F8, S:6BD5, S:4047, S:B1BF / S:B1D4.
Untrapped and reached: O:3EFA, O:3B19, O:3EB7, O:3C73, O:7689, O:1917 (NEWECL), O:0D47, O:0FD8, O:17054, O:17438,
O:16D58, O:16E06, O:16EE3, O:166CB, O:1695F, O:16BAA, O:16D13, O:16901, O:16CB9, O:167D4, O:2BCCD, O:2EC47, O:2ED72,
O:2EE71, O:241A1, O:23DCC. Direct credit: 0x403E, 0x3EFA, 0x3B19, 0x17054, 0x17438 (and 0x16D58, 0x16E06, 0x16EE3,
0x166CB inside).

**`por_recovery_oracle.py`** → `recovery.json`. Root: O:20D50. Trapped: S:649C (START 0464:1E5C), O:2DE38, S:6192
(START 0464:1B52), S:7E4E. Direct credit: 0x20D50.

**`por_monster_oracle.py`** → `monsters.json.gz`. Roots: O:1EEAA, O:1F248, O:2F9BE. Trapped: S:8736 (START
0802:0716, the DAX block read, serving the player's blocks), S:B1BF / S:B1D4, S:8A94 (START 0899:0104), S:7C85 and
S:8990 (missing file; never reached); in the ADDNPC cases O:1F42C (the append) and O:1E468. Untrapped: O:2BCCD (dice),
S:C140 (Random), library moves. Direct credit: 0x1EEAA, 0x1F248, 0x2F9BE.

**`por_iconload_oracle.py`** → `icon_load.json`. Root: O:31C34. Trapped (lane S's `PictureOracle`): S:8736 (DAX read,
served), S:B1BF / S:B1D4, S:8A94 (flush, logged), S:473F (fatal path). Untrapped: S:4751 with its decode and mask,
S:6BD5, S:649C. Direct credit: 0x31C34.

**`por_overlandframe_oracle.py`** → `overland_frame.json`. Root: O:2E03F. Trapped (lane T's `Oracle`): O:32392
(frame symbols, logged), S:A69C, S:89E9; the EGA model takes the plane writes. Untrapped: S:41F8, S:4047, S:3F10,
S:76B6. Direct credit: 0x2E03F.

**`por_startup_oracle.py`** → `startup.json`. Root: O:E600. Trapped (logged): S:B1BF, S:6ACE, S:8C85, S:720C, S:76B6,
O:2CFCA, O:32270, S:4751, O:31C34, S:827D, S:C390, S:C4E3, S:C47B, S:C411, S:C1C7. Untrapped: O:2A42B, O:11DFD, S:C628,
the string library. Direct credit: 0xE600.

**`por_main_oracle.py`** → `main_program.json`. Root: S:0006. Trapped (logged, returned): every far-call target of
S:0006–S:014C (S:AF80, S:A400, S:A310, S:8CB2, S:8ACC, S:8988, S:8012, S:708A, S:4354, S:4277, S:3ED0, S:3DA0, S:3C3E,
the overlay unit inits O:324E2 … O:B4, O:E600, O:6FB, O:AA9, O:19AE0, O:2EA4C, O:403E), S:8990 and S:B069 (end the
run). Untrapped: S:C63C (ParamStr on the made-up PSP), S:BB90. Direct credit: START 0x0006.

**`por_config_oracle.py`** → `config.json`. Root: S:4354. Trapped (served / logged): S:8232, S:AA32, S:C362, S:C390,
S:C411, S:B422 (0), S:B477, S:B4E7, S:B818 / S:B79C / S:B861 (POOL.CFG read char / line / string), S:B541, S:A32B,
S:470F (logged), S:7101, S:7130, S:B21C, S:AC12, S:ABC3, S:8C5B (logged); the error paths S:B899, S:B7CA, S:89E9,
S:B069, S:473F, S:B92F end the run (none reached). Direct credit: START 0x4354 (its choices).

## Differences found and fixed (Core follows the program)

All in the area loop's handling of DS:49FF (party destroyed) and $49F2, found by `AreaLoopProgramTests`:
1. `src/GoldBox.Core/Ecl/EclVm.cs:470` (`FollowScriptChanges`): 0x3EFA never tests DS:49FF. Core returned after a
   vector that destroyed the party; now the pass goes on (view mode for blocks 25–27, the redraw, vectors 0 and 1 that
   run nothing, the current member restored), as the program.
2. `src/GoldBox.Core/Explore/AreaLoop.cs:495` (`Execute`): with DS:49FF already set when the command routine returns
   (a loaded game's vector 4 destroyed the party), the program runs no camp, Look, vector or step (0x4118 / 0x4192 /
   0x41AF), only a pending switch (0x41A1), and ends. Core opened the camp, ran vector 0 and so on.
3. `src/GoldBox.Core/Explore/AreaLoop.cs:510` (`Execute`, Encamp): a camp whose vector 2 or 3 destroyed the party
   goes back to 0x40FF with the same key; 0x41A1 then follows a NEWECL those vectors left. Core ended without it.
4. `src/GoldBox.Core/Ecl/EclVm.cs:332` (`RunLoadedGame`): after the entry's vector 4, 0x40CD–0x40D6 write
   $49F2 = DS:84DC; with a NEWECL in that vector 4 Core kept the old block NEWECL wrote.

5. `src/GoldBox.Client/Play/CombatArt.cs:169` (`Monster`), `ClientPlayer.cs:1040` (`LoadCombatIcon`),
   `CombatScreen.cs:1037`: 0x31C34 reads CPIC<disk> with the disk byte DS:5376 at LOADMON, and the files differ (CPIC3
   and CPIC4 block 24 are different pictures). The Client took the first CPIC file that had the block; it now keeps
   the disk with the icon slot and reads that disk's file first (found by `IconLoadProgramTests`).

Spec: `ecl-format.md` "Steps, doors and script switches" (DS:49FF in a switch).

Items 1–4 are corners (a party destroyed in a vector 4 or a camp vector, or a NEWECL in a loaded game's vector 4 —
v1.3 has one, ECL5 block 7); no shipped script is known to reach 1–3 (s60 lane A's question about vector 2 stands).

## Not compared, noted

- `PorGame.Enter` (a fresh area entry, used by the `--area` jump) follows a NEWECL in vector 4 at once; the program's
  0x403E does not (it reads a command first). The Load path (`RunLoadedEntry`) follows the program; `Enter` is not a
  program path, so it was left as is.
- The command routine's Look writes DS:49ED := $49E5 before returning (0x17168); nothing reads it before the loop's
  own run of vector 1, so Core has no counterpart.
- Member keys (extended keys other than the arrows, 0x23819) are logged by the oracle and not compared here (the
  Client's member keys are its own; s50 rule).

## Questions for the user

None: the differences above are faithful-port fixes, not original bugs.
