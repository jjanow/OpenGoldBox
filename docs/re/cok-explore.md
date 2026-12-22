# Champions of Krynn v1.2: doors, to-hit, saving throw, thief skills

Lane F, s219. Read from the cok12 Ghidra project and checked under emulation (por_emu.py) with made-up inputs.
Fixtures: `tests/fixtures-private/cok/program-v1.2/explore.json`, `thief.json`; test `CokExploreProgramTests`.

## 1. Doors (tpov_0092)

The class test `:0275`, Bash `:02f3`, Pick `:05b6`, the spell test `:06c6` and Knock `:0720` are Curse's routines
(tpov_0099) on the 409-byte record: the same Bash tables, Pick = 1d100 at most open locks (rec 0xDC) with status
rec 0x188 = 0, then the Pick flag DS:7147 is cleared; Knock clears the memorised slot (rec 0x1E + index, 58 slots)
holding spell 31. The old-class rule (tpov_00f7:0efb) takes human as race 6 (Curse 7): `DoorMember.FromRecord`
checks the layout. Door flags DS:7146..7148, map far pointer DS:6D7C, party x/y/facing DS:6D85..6D87.
Code: `DoorRules` with `DoorRuleSet.Cotab`, `DoorMember` (layout offsets). Oracle: `tools/scripts/cok_explore_oracle.py`.

## 2. To-hit tpov_00db:0ffb and saving throw tpov_00db:113a

Pascal order (who, t) and (who, type, bonus): the last parameter is lowest on the stack.
- To-hit: 1d20 (DS:6B3B); 1 or less misses; 20 counts as 100; the effect dispatcher `:057c` runs class 16 on the
  roll; a negative roll (signed byte) misses; hits when AC rec 0x18D < roll + t (t unsigned byte).
- Save: 1d20 (DS:6B2E); 1 fails, 20 saves. A magic-user (rec 0xFE > 0 signed) with a robe (rec 0x5E != 0) reads
  the moon word at the area block (far pointer DS:4B28) + 0x1F0 + 2·robe (16-bit arithmetic, `(byte)(robe-8)`
  form in Ghidra), which is ECL variable $4CF8 + robe: phase 0 lowers the bonus by 1, phase 2 raises it. Total =
  (byte)(roll + signed rec 0x17C + signed bonus); class 12 effects (type in DS:6B43); saves unless total < rec
  0xD0 + signed type. The emulator confirms +0x1F0 relative to DS:4B28 (docs/re/cok-moons.md writes 0x3F0 + 2·robe,
  the same cell from the base DS:4B28 − 0x200).
- `:057c(var creature, class)` is CoK's effect dispatcher (Curse's `tpov_00e3:0414`): each class runs a fixed list of
  effect ids through the per-id trigger `:0352`; classes 0, 22, 23 and past 24 run nothing, 24 (the fight begun)
  runs 0x52 only, 12 is the save roll, 16 the to-hit roll. Classes 6 and 9 first run the magic resistance `:04f3`:
  with rec 0x187 (signed) not 0, an effect pending (DS:6B2F) and no damage (DS:6B30) or element bit 3 (DS:6B31),
  the casting level of spell DS:6B33 (`tpov_00e6:29fe`), then 1d100 at most rec 0x187 + (11 − level)·5 (a byte sum,
  compared unsigned) clears the damage and, unless the effect is 0x5B or 0x52, the effect.
  The creature is a Pascal var parameter: `:057c` receives a pointer to the far pointer, hands the same pointer to
  `:0352` and the record itself to `:04f3` (`:071e`).
  Code: `EffectHandlers.CokClasses` / `CokTrigger` / `CokMagicResistance` (EffectHandlers.CokI.cs), reached through
  `EffectHandlers.Trigger` when `Cok`; the explore rolls go through `rules.CotabEffectTrigger`. Oracle:
  `tools/scripts/cok_effects_oracle.py`, `CokEffectsProgramTests`. The casting level is `FightSpells.CokCasterLevel`, in and out
  of a fight. The program has one save routine; `CokExploreRolls.MoonBonus` gives its moon part to both of ours (s227:
  fight saves had missed it).
Code: `CokExploreRolls.ToHit` / `.Save`, wired into the `CokEclRules` seams in `EclVm.Cok.cs`.

## 3. Thief skills tpov_00f7:0b9f

Curse's tpov_00fe:0aea on the CoK layout: skills rec 0xDB..0xE2 (0xDA + k) from the base table DS:3908 (level·8 + k),
the race table DS:3970 (race rec 0x5A ·8 + k) and, for k < 6, Dexterity DS:397B (Dex rec 0x17 ·5 + k). Level = rec
0xFF + rec 0x107 × pair flag `:0efb`. The first readied item (+0x34) with kind +0x3E > 0x80 and kind & 0x7F of 0xB or
2 decides as in Curse. The bonus byte is [bp-2] (Ghidra local_4): uninitialised unless a 0xB item sets it, so it is
the caller's stack residue (the oracle traps `:0efb` to place a chosen residue there).
The race rows are Curse's (dwarf, elf, gnome, half-elf, halfling, half-orc, human) while CoK's races 0..6 are
Silvanesti, Qualinesti, half-elf, mountain dwarf, hill dwarf, kender, human (race names DS:1140, 16 bytes each, s220):
the program gives a Silvanesti the dwarf row and a kender the half-orc row. Fixed as an original bug (user, s220): each
race reads its Curse row (elves 1, half-elf 3, dwarves 0, kender 4, human 6); `FaithfulThiefRaceRows` keeps the
program's way for the oracles (docs/re/original-bugs.md "CoK thief race rows").
Code: `CokRecalc.ThiefSkills` (the one port; `CokRaceThiefSkills` folded into it s220), called by `CokRecalc.Class`.
Oracle: `tools/scripts/cok_race_oracle.py` (`CokExploreProgramTests.Thief_skills_match_the_program`).

## 4. Overland step $4BC3

Read s220 (lane Q) from the cok12 project; checked against the DOSBox-X trace `walk_fight_addep` (s218).
- ECL cells: region 0 ($4B00–$4EFF) is words at the area block (far pointer DS:4B28), so $4BC3 / $4BC4 are block
  +0x186 / +0x188 (the party's overland square, x and y) and $4BF0 / $4BF1 are +0x1E0 / +0x1E2 (where it stood).
- The area loop `tpov_003e:3c28` (at :3e5c–:3e73, with DS:43B9 = 0 and DS:4B57 = 0) writes the 3D x, y (DS:6D85 /
  6D86, sign-extended) to +0x1E0 / +0x1E2, then calls the movement routine `tpov_0092:0e77`. Afterwards it compares
  DS:6D85 / 6D86 with the cells it wrote (negative or changed: START 0x7EA0(DS:1E5C), the step sound; cok-ecl.md
  section 7.13) and goes on to vector 1 (Curse's shape, `EclVm.RunStepAfterRead`).
- `tpov_0092:0e77`: game mode DS:4B49 = 4 (3D) with $7EC9 (view block +0x592) below 0xFF takes the wall/door test
  `tpov_010b:0573` and the door menu (section 1); 4 with $7EC9 at 0xFF or above clears it. Mode 3 (overland) with
  $7EC9 below 0xFF calls the step `:08d5`; with 0xFF or above nothing happens (the cell is kept). Any other mode clears
  $7EC9. The mode-4 branch is Curse's `tpov_0099:0b80` (normalized decompile diff s221 B3: the face test
  `tpov_010b:0573` = Curse's `tpov_0116:0573` except the no-wrap script 0x50 for Curse's 10, `CokImporter.NoWrapScripts`;
  the door routines :02f3 / :05b6 / :0720 / :0275 / :06c6 / :0813 identical). Port (s221 B3): `EclVm.RunStepAfterRead`
  (Cok12 `StepGameMode` 4, `OverlandStepGameMode` 3, `StepCancelClearedInOtherModes`) then the host's `AreaLoop.VmStep`
  (mode 3: `CokOverland.Step`; mode 4: Curse's face, door menu and move with `DoorRuleSet.Cotab`); test
  `CokOverlandTests.The_step_after_the_read_follows_the_game_mode_and_the_cancel_cell`. After the step it calls `tpov_00e6:2d75`, and the area loop then `tpov_0102:00ba` (the position and time line, and the view's redraw: presentation, read s228).
- The step `tpov_0092:08d5`: the party marker is taken off the map (`tpov_0096:00d6`, the map cell at (x+1, y+1)
  drawn back); +0x1E0 / +0x1E2 := +0x186 / +0x188; x := (signed byte)(x + DS:1ED6[facing]), y := (signed
  byte)(y + DS:1EDF[facing]) with the facing DS:6D87; x clamped to 0–0x25 (37), y to 0–0x0E (14); stored as words;
  the marker drawn at (x+1, y+1) (`tpov_0096:0005`); then `tpov_00af:0549`(3, 12): the hours word $4BC6 + 3 counted
  up 12 times, each carried by `tpov_00af:0459` (cok-camp.md section 2), then `tpov_00af:0171`(3, 12) (the effect
  timeout, Curse's `tpov_00b6:001e`). So every overland step is 12 hours, and nothing in the step refuses a square: there is
  no terrain test in it, only the clamp at the map's edge. FUN_0000_7460 after the marker is the mouse
  show call.
- The marker (read s228): DS:8965 is CURSOR.DAX block 1, 8 × 8, loaded by the start-up `tpov_0061:005b` through
  `root:2901` with see-through colour 13 (Pools of Darkness's marker the same, `pod-explore.md` section 10). `tpov_0096:0005` grabs the cell
  into DS:6162, copies it to DS:6166, puts DS:8965 over it masked and draws that back; `:00d6` puts DS:6162 back. It does
  not blink (Curse's does). Drawn after PICTURE 0x79 (`tpov_003e:096c`), after a fight (`:1c5a`, $4BE6 = 0, DS:4B57 = 0,
  $4C38 = 0), by the script's CALL (`:346a`) and by the step. Port: `CokOverland.MarkerCell`,
  `ViewPictures.DrawOverlandMarker` (DOS's picture in either art: the Amiga disks have no such file; the Amiga's own
  marker is not looked up).
- Tables (START DGROUP): DS:1ED6 dx = 0, 1, 1, 1, 0, −1, −1, −1, 0 and DS:1EDF dy = −1, −1, 0, 1, 1, 1, 0, −1, 0
  (facing 0 north, 2 east, 4 south, 6 west; the ninth entry does not move). Facings above 8 would index past the table (never set);
  the port treats them as 8.
- Code: `CokOverland.TryStep` / `.Step` (src/GoldBox.Core/Explore/CokOverland.cs; the clock through
  `IEclHost.AdvanceClock(12, 3)`); `CokOverlandTests`. The trace replay (`CokTraceReplay`, step action) applies it
  after the 3D position: `walk_fight_addep` now matches 291 of 304 lines (was 197; vector 1's COMPARE [$4BC3] at 8387,
  the caravan encounter, the fight's aftermath, ADDEP and NEWECL 17); 304 / 304 since s221 (the stop at ROB 9CFC was
  the replay's own end-of-trace rule, not ROB).
- DOSBox-X (s221 lane H, trace `overland_walk`, hook `O:` lines with $4BC3–$4BCC): eight steps from (1, 3): south to
  (1, 4) and (1, 5), east to (3, 5), west to (0, 5) and once more west, clamped (x stays 0, the step still runs:
  12 hours pass). Every step adds 12 to the hours word $4BC9 with the day carry into $4BCA (12, then 0 and a day);
  the replay's `CokOverland.TryStep` plus `GameClock.Advance(3, 12)` matches every `O:` line. Turning and stepping is
  one key in MOVE (a new arrow both faces and steps; EXIT leaves MOVE). After the caravan fight $4BC7 (clock
  cell 1) is 3 in program code, not by an ECL instruction: the end of each round `tpov_0058:0b6d` adds a minute
  (`tpov_00af:0549(1, 1)`; `Fight.MinutePassed`). `walk_fight_addep` replays whole, 304/304, since s221. Live since s221 (lane B; B3 moved it onto Curse's VmSteps path): in game mode 3 a direction key
  (`AreaLoop.Execute`, run by `PorGame` for CoK) sets the facing (the read `tpov_0092:09ec`, cok-ecl.md section 7.13),
  `EclVm.RunStepAfterRead` runs vector 0 and steps while $7EC9 < 0xFF, and `AreaLoop.VmStep` calls
  `CokOverland.Step` with `AreaLoop.AdvanceClock` (the clock, then the effect timeout); test
  `CokOverlandTests.The_area_loop_down_key_takes_the_overland_step_in_game_mode_3`. The overland script's move vector
  cancels with `SAVE #255,[$7EC9]` (ECL1 block 16 at 826C).
