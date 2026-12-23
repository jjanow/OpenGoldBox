# Automap

An automap in the Client: the squares the party has seen in each 3D area, the walls and doors on them, the party's
place and facing, the player's notes, and the party's place on the overland. Modelled on the Gold Box Companion's
automap (`docs/re/gbc-features.md` section 4).

**No original Gold Box program has an automap.** The games have only the Area command (`docs/re/view3d.md`
"DrawAreaMap": an 11 × 11 window of the whole map, no record of what was seen). Everything below is ours, after GBC.
Nothing here changes play: the automap reads the game's state and writes only its own section of the engine save.

## Standard, and the options left (OPTIONS page, group AUTOMAP)

Under the s193 rule the automap is part of the 1992 shell: **standard** since s207 (backlog step 18d), the AUTOMAP
and MAP EVERYWHERE switches removed. A module may forbid either in its manifest's `features` block
(`ModuleFeatures.Automap`: no recording, no screen, no panel; `ModuleFeatures.AutomapEverywhere`: only where the
program allows its Area map). The text below still says "with AUTOMAP off" / "MAP EVERYWHERE on" where it describes
those two module cases. What stays on the OPTIONS page:

| Row | Values | Default | What it does |
|---|---|---|---|
| REVEAL MAP | OFF / ON | OFF | Cheat: draws every square of the map, seen or not. Records nothing. |
| AUTOMAP PANEL | OFF / ON | `docs/plan/options-survey.md` section 2.4 | A layout preference: in a wide window, draws the automap beside the 320 × 200 frame. |
| EXPORT FOLDER | DEFAULT / a path | DEFAULT | Where EXPORT PNG writes; Confirm opens the folder picker (see "Export"). |

Settings in `client.json` (`ClientSettings.Automap.cs`): `AutomapReveal`,
`AutomapPanel`, `AutomapOverlay` (`"notes"` or `"none"`; the screen changes it) and `AutomapExportFolder` (null = the
default below; set with the folder picker, or by hand). Toggles in `SettingToggle.Automap.cs`.

## Opening it

New action `GameAction.Automap`, read only on the command line (no request waiting, no fight, no menu):

- Keyboard: **M**. No command word starts with M, and M is not an extended key, so it is not passed to the member
  pick. Rebindable on the controls screen (row AUTOMAP).
- Pad: **L3** (left-stick click). It is also the hall's J and the fight's Alt-X; neither is read on the command line.
  Also the AUTOMAP entry of the pad's quick menu (hold Back, `qol-plan.md` Lane I "Quick menu"), where M would open it.
- Mouse: a **right click** on the view or the text window (above the command line, left of the party list). Off,
  the right click does nothing there, as before.

On the overland the same key opens it (the overland view). With AUTOMAP off the key and the click do nothing.

## Recording

The recorder (`Core/Qol/AutomapTracker.cs`) listens to the area loop's own redraw events, so the explore loop itself
is not changed:

- `AreaLoop.Redrawn` (after a step, a bump, Look, Search, a camp, a load's entry), `AreaLoop.ViewDrawn` (a turn, the
  Area toggle) and `EclVm.ScriptSwitchRedrawn` (a script switch's redraw).
- It records only while the 3D view is up with a map in memory (`AreaLoop.InView3D`). A map load alone records
  nothing: the position is set after LOADFILES.
- It runs on the logic thread; the state locks, and the screen and panel draw under the lock.
- Every module is followed the same way: the recorder reads an `IMapWalk` (its event `Seen` is all of the above), which
  PoR's, Curse's and SotSB's `AreaLoop` and Pools of Darkness's `PodAreaLoop` implement; the screen, panel and export
  take an `IGameSession` (s202).
- **Pools of Darkness** (s202): its redraws, turns and the end of each command that leaves the command loop (a vector may
  have moved the party after the step's redraw). The game's own limit is global byte 0x19 (`$001A`, the Area word's
  refusal). Its overland is a picture filling the window with the party's marker, so the automap has no view there (NO MAP
  HERE in the panel). No PoD area needs stitching
  (read s204, "Pools of Darkness has no stitched areas" below).

What a position records (`AutomapState.Record`), per GEO map id:

- The party's square: **visited** and **seen**.
- The squares ahead in a straight line, up to 3 (the 3D view's depth), while the face in front has no wall picture
  (wall type 0). The line does not wrap past the map edge.
- On each square of that line, the side neighbour left and right when the shared face has no wall picture.

This is an approximation of the 3D view's cone, not a port. A face drawn as a wall but walkable (an arch, barrier 1)
stops the line as a solid wall would.

## The program's limit

The program refuses its Area map where VM `$49FB` ≠ 0 (`AreaLoop.NoAreaMap`; the same cell hides x,y on the position
line). The automap follows it:

- Where `$49FB` ≠ 0, the party's own map is not shown, even if part of it was seen before. The screen says NO MAP
  HERE; the panel too.
- Other recorded maps stay available on the screen if they were ever recorded where `$49FB` = 0 (`areaMap` in the
  save section).
- The overland follows the same cell. In PoR the wilderness entry writes `$49FB` = 0 (checked on Xvfb: a save
  with `$49FB` = 1 on block 26's overland was cleared by the entry), so the overland map is normally shown.
- **Curse and SotSB** read their own cell, `$4BFB` (`EclAreaLoopRules.NoAreaMapCell`). **SotSB's redraw also drops
  the map unless `$4CFD` = 255** (`AreaMapOnCell`, `sotsb-party.md` section 4a); the automap follows both
  (`AreaLoop.AreaMapKept`, s159). The A command itself tests `$4BFB` only (`AreaMapAllowed`).
- MAP EVERYWHERE lifts the limit.

Seen in the Client on Xvfb (`--area 13 --at 14,14,N`: the Kobold Caves, whose entry sets `$49FB`): the docked
panel says NO MAP HERE from the first frame; the screen opened by M, pad L3 and a right click on the view shows the
title AUTOMAP, NO MAP HERE on the left and on the notice line, NEXT / PREVIOUS MAP, EXPORT PNG and EDIT NOTE grey,
the help in the device used last. Enter does nothing, V and End say MAPS ONLY; Esc, pad B and a click on BACK close
it.

## Stitched areas (SotSB read s159, built s169; Curse built s170)

Players report GBC's automap useless in SotSB's big dungeons (backlog step 2, "Automap on SotSB"): the engine still
holds 16 × 16 maps, and the scripts lay a big area (about 80 × 60 squares) over one map by moving the party
silently between its rooms. Read in the v1.3 scripts (`ecl.py --vm sotsb dis`):

- **The moves are position writes, not steps.** An event square's handler writes `$C04B` / `$C04C` (x, y), sometimes
  `$C04D` (facing), from constants or from GETTABLE tables indexed by the event, then `CALL $2DCB` re-reads the square
  (`survey-sotsb.md` section 3). Nothing about the move reaches the 16 × 16 map.
- **The scripts keep the big-map position themselves: `$4CFD` = x, `$4CFE` = y.** Their step routine (in the move
  vector, vector 0, before the step) adds one square by facing (0 y − 1, 1 x + 1, 2 y + 1, 3 x − 1) whenever the
  square ahead is open or a door (block 81 `L9CDC`: wall ahead 0 / 6 / 8 / 10), keeping the old pair in `$4C6C` /
  `$4C6D` (put back with the old square `$4BF0` / `$4BF1` when the party leaves or runs from an encounter, block 81
  `L9AA0`). Outside these areas `$4CFD` = 255: the redraw's "map allowed" test above.
- **How the silent moves treat the pair** differs by block: block 81's entries and escorts write the arrival's pair as
  constants; block 32's door moves (vector 0, an event square with wall 7 or 8 ahead) write only the square, then
  `CALL $2DCB`, cancel the step (`$7EC9` = 255) and let the step routine count the move through the door (`L8769` →
  `L87A5`); block 80's glacier moves step the pair first (`L85DA`) and then write the square from tables (`L85B0`).
- **Where:** ECL1 block 32 (map 32, the Ruins of Old Verdigris; entry pairs at `$9DB8` / `$9DC7` by `$4C4C`), ECL2
  blocks 49–51 (the mines: maps 48 / 49; every level starts at 50, 50 off the wheel lift) and ECL3 blocks 80–82 (the
  crevasse, the frost giant village, the far side). All write `$4BFB` = 1 on entry: the program's Area map is off
  there anyway. Blocks 64–66 and 96–98 also move the party silently but keep no pair (`$4CFD` 255 or untouched).
- **Rotated rooms (block 32 only):** `$4CFF` (0–3) is the current room's turn against the big map. A silent move
  turns the party's facing by the change (`$C04D` += new − old, mod 4), and the step adds `$C04D` + `$4CFF` (mod 4).
  No other stitched block writes `$4CFF`.
- **The mines' level** is `$4C69` (s169): the wheel lift (block 48) stores the level picked and NEWECLs 49 (levels
  1–4), 50 (5–8) or 51 (9, 10 and the temple, level 0); each script's init prints "YOU HAVE REACHED LEVEL" with it and
  takes `$4C05` = the level less the script's first. Block 49 `$87A5` also writes it (3) while walking.
- **Pairs 0 and 99 (blocks 80 / 82; resolved s169):** the crevasse's step routine wraps (`L85DA`: x 99 + 1 → 0,
  0 − 1 → 99, the same for y): the big map is a 100 × 100 torus there, not an edge marker.
- **The position line** (`tpov_0151:316a`, read s169) always shows x,y: the pair when `$4CFD` ≠ 255, else the square,
  whatever `$4BFB` says; the facing letter is the facing plus `$4CFF` (doubled in the 3D view, `$4BE6` ≠ 0), mod 8.
  DOSBox-X: "49,87 E" on entering block 81 and "0,15 E" at block 32's first entry. The Client's line does the same
  (`ExploreScreen.StatusLine`).
- **Block 81's pair drifts a row (read s170, original slips):** both entries, block 82's entry pair and every step
  counted from them place map 81 at offset 49, 79 (by script over map 81, walls 0 / 4 / 6 / 8 / 10 counted: every square
  reached that way), continuous with block 80's arrival 48,87 and block 82's 65,85. Two things leave 49, 80 instead:
  the three escort moves (`$8F4E`, `$9481`, `$9633`) write pairs one row lower (2,15 → 51,95), and the king's bedroom
  door (0,11's north face, wall 7, barrier 1) is not counted by the step routine (`L8131` counts walls 0, 4, 6, 8, 10),
  so after the bedroom (0,10, event 41) the pair stays one row low until the party leaves. Block 81 reads the pair back
  only to restore it (`L9AA0`), so the drift shows on the position line alone (e.g. 51,95 on 2,15, where a walk from an
  entry gives 51,94 by script; not walked in DOSBox-X). The position line keeps the program's value; the automap places
  block 81 by its map's offset (`EclAreaLoopRules.StitchedOffsets`, 81 → 49, 79), so the village stays put
  (`docs/re/original-bugs.md`).
- **Table moves (blocks 80, 82, the mines; read s170):** a step into a face of one wall type (blocks 80 and 82: wall 5,
  `L8461` / `L82FF`; the mines 49–51: wall 1, block 49 `L80FF`) is a table move: the pair steps by facing, the square
  comes from tables indexed by the square's event byte (and, in 80 and the mines, `$4C05` and `$4C6B`), then `CALL $2DCB`
  and `$7EC9` = 255. Map 80 has 43 such faces, one per event square 1–43, all barrier 0 (impassable to the step):
  sight and the room fill stop there, so nothing past them is copied from the wrong place. The automap draws these
  faces as walked through (`StitchedPassWalls`). Block 80's and 82's step routines skip the count while `$4C01` /
  `$4C02` is set (by the init); the search vector clears it at the arrival (DOSBox-X s170: Q line `$4C01` 1 → 0 before
  the first key), so it only covers the entry.
- **The big maps by script (s170, `tools/scripts/sotsb_stitch_check.py cover` over the maps and tables from the entries):** block 80 819
  squares (x 0–99 wrapping, y 24–97), 8 of them reached from two different small squares (the scripts' own tables);
  block 82 416 squares, 20 such; each mine level 489–499 squares, none. A square reached twice keeps the faces of the
  last record.

**Built (s169, decided s159):** the automap draws these areas as **one stitched map built from the scripts' pair**, not
from the 16 × 16 map, and only with **MAP EVERYWHERE** or **REVEAL MAP** on (none of them allows the program's map).
With both off nothing changes: NO MAP HERE on the screen and the panel, as the program.

- **Key:** a second map kind in the save section, keyed by the script (32, 80, 81, 82) or, for the mines, script ×
  1000 + level (49003 = "AREA 49 LEVEL 3"); `EclAreaLoopRules.StitchedScripts` / `StitchedLevels`. Up to 100 × 100
  squares; coordinates wrap at 100.
- **Recording** (`AutomapTracker.StitchedPlace`, `AutomapState.RecordStitched`): in a stitched script with `$4CFD` ≠
  255, the record goes onto the big map instead of the 16 × 16 map's record. The placement turns the 16 × 16 map
  `$4CFF` quarter turns clockwise about the party and moves it so the party's square lands on the pair. The squares
  seen (as for a 16 × 16 map) are copied with their four faces, turned; so is the party's room (the squares reached
  through faces with no wall), marked for REVEAL MAP. A square stood on keeps the faces copied while standing on it.
  Recording runs with AUTOMAP on whatever MAP EVERYWHERE and REVEAL MAP say, as for the 16 × 16 maps; only the showing needs it.
- **Placement:** fresh from the pair at every record, except that an ordinary step (the square and the pair one square
  the same way, same area and turn) keeps the one before. The step routine counts a step before it is taken and
  nothing takes it back if the step is refused; in every stitched map every face it counts has barrier 1 (passable),
  so that cannot happen (maps 32 and 81 read s169; s170 by script: maps 80 and 82 count wall 6, 50 faces each, all
  barrier 1; the mines' maps 48 and 49 count walls 2, 3, 4 and 10, all barrier 1). Block 81 is placed by its map's
  offset instead (`StitchedOffsets`, below). Table-move faces (barrier 0) are drawn as walked through, the rubble
  entries (table value ≥ 128, the move refused) as well.
- **When it records:** the loop's redraws and turns as before, plus the end of a step command (`AreaLoop.StepEnded`,
  ours), since block 32's door moves cancel the step and so have no redraw after them. `CALL $2DCB` is not a record
  point: in block 32 it runs before the step routine counts the move (DOSBox-X below), so it would see the new square
  with the old pair.
- **REVEAL MAP** draws the visited rooms whole (it cannot draw what was never visited: the big map exists only as the
  scripts' moves).
- **Screen, panel, export:** the view "AREA n" shows a 16 × 16 window of the big map that scrolls with the cursor; the
  party line gives the pair and the big-map facing; notes go on big-map squares. The panel centres the window on the
  party. EXPORT PNG writes the box of every square shown in cells of 8 pixels. The 16 × 16 map an area lies on is not
  listed while the party is in the area.
- **Checked against DOSBox-X (s169)**, traced copy (`sotsb_dosbox_game.py --trace`, ECLTRACE, EGA, 10000 cycles) with
  test saves from fixture B: `sotsb_test_save.py SAVE B I --script 81 --disk 3 --pos 0,8,2 --no-walls --cell
  4CFD=49 --cell 4CFE=87 --cell 4BFB=1 --cell 4C09=0 --cell 4BE9=0` (wall slot 0 = set 13, bytes 5128–5131 `0d 00
  01 00`) and `B J --script 32 --disk 1 --pos 11,2,2 --cell 4CFD=0 --cell 4CFE=15 --cell 4CFF=0 --cell 4C4B=5 --cell
  4BFB=1 --cell 4C4C=0` (block 32's entry 0). Block 81, Up × 3 from 0,8 E: each step runs vector 0 `$8131` →
  `$9CDC` → `$9D06` (x + 1), then the `P:` line of the new square, then vector 1 `$837F`: the pair is counted before
  the step and its redraw; the line read 50,87 after the first. Block 32, keys Left Up Up Right Up Left Up Up Up Right
  Up: the line read 0,15 N / 0,14 / 0,13 / 0,13 E / 1,13 E / 1,13 N / **1,13 N** (the door move at 12,0 N, event 28:
  `$85E3` writes 1,14, `CALL $2DCB` at `$862A` redraws, then `$87D8` counts y − 1: the line drawn keeps the old pair)
  / 1,11 N / 1,10 N / 1,10 E / 1,10 E. The Client from the same save `J` (`--game DIR --save SAVGAMJ.DAT`, MAP
  EVERYWHERE on) on Xvfb: the same lines (s170: the seventh too, "1,13 N", since a step cancelled by vector 0 keeps the
  line as last drawn, `AreaLoop.StepSkipped`; s169 had shown 1,12 N); the AREA 32 screen shows the entry
  corridor 0,13–0,15 with the door square 1,13 and, straight north of it, the arrival 1,12 and the corridor to 1,10,
  the party's arrow at 1,10 E.
- **Rotation, checked against DOSBox-X (s169):** save J's cells with `$4CFF` = 1 (`--cell 4CFF=1`), keys Left Up Up
  Right Up: DOSBox-X's line read 0,15 S / 0,15 E / 1,15 E / 2,15 E / 2,15 S / 2,16 S (the facing plus the turn; the
  step adds facing + `$4CFF`), and the Client's the same six lines; its AREA 32 screen shows the entry corridor turned
  (2,15 west to 0,15, then 2,16 south) with the arrow S. A door move that changes `$4CFF` was not walked.
- **The position line outside the pair**: DOSBox-X with save B's square in script 16 and `--cell 4BFB=1 --cell
  4CFD=255`: "5,5 E", so x,y shows with `$4BFB` = 1 as the decompilation says.
- **What was walked:** blocks 81 and 32 (above, s169); blocks 80, 82 and mine levels 2, 5 and 9 (scripts 49, 50, 51; s170). The trace hook prints a
  `Q:` line with `$4CFD $4CFE $4CFF $4C69 $4C05 $4C6B $4C01 $4C02` whenever they change (`tools/dosbox/ecltrace_sotsb.s`),
  so the program's pair is read by script, next to the `P:` square. Test saves (fixtures `saves-stitch`, from B):
  C `--script 81 --disk 3 --pos 0,8,6 --no-walls --cell 4CFD=49 --cell 4CFE=87 --cell 4BFB=1 --cell 4C09=0 --cell
  4BE9=0 --cell 4C71=129 --cell 4CDE=1 --cell 4CDF=1 --cell 4CE0=1` plus wall slot 0 = set 13 (bytes 5128–5131 `0d 00
  01 00`: without a set in slot 0 the Load reads no map); G `--script 82 --disk 3 --pos 1,11,2 --no-walls --cell
  4CFD=65 --cell 4CFE=85 --cell 4BFB=1 --cell 4BE9=0 --cell 4C02=0 --cell 4C07=200 --cell 4C6B=0 --cell 4C62=0` plus set
  13; F `--script 48 --disk 2 --pos 3,3,2 --no-walls --cell 4BE9=0 --cell 4C6A=1 --cell 4C69=0 --cell 4C6E=1 --cell
  4CFD=50 --cell 4CFE=50 --cell 4C6B=0 --cell 4C02=0` (the lift's menu at the Load: 2, Return). Walks: C: Up (the west
  edge, NEWECL 80: 3,5 W, pair 48,87), Return, Up × 2 (47 and 46,87), Up (wall 5 at 1,5: 12,6, pair 45,87, `$4C6B` 1),
  Left × 2, Up (back to 1,5, 46,87); G: Up, Up, Left, Up, Right, Up, Left, Up, Right, Up (5,9 E, 69,83), Up (wall 5:
  1,7, 70,83); F: Up × 2 (4,3 and 5,3: 51 and 52,50), Up (wall 1: 5,12, 53,50), Left × 2, Up (5,3, 52,50), Right × 2,
  Up (5,12, 53,50); before the first key the program ran vector 0 on the lift without moving (51,50, then 50,50
  again): the script switch's own vector 0 / vector 1 pass after block 49's init (the trace runs `$80A0` and `$8260`
  straight after the init's EXIT, with no key; the same pass clears block 80's `$4C01`). Vector 0's step routine
  (`L9846`) counts the wall ahead, and block 49's own vector 1 puts 50,50 back for the lift square's event 61
  (`L8412`). The host's switch runs the same pass: 51 then 50 written to `$4CFD` before the first command, the
  automap party on 50,50 (s171, `SotsbStitchedWalkTests`). Every pair is the one-square step by facing before the square changes, and each matches the static
  search. `SotsbStitchedWalkTests` runs the same saves and keys on the host: after each step the host's square, facing
  and pair are the program's next state, the automap's party stands on the pair and no big square stood on changes its
  faces. Saves D and E are F with `--cell 4C70=1` (level 9 needs it, block 48 `$81AB`): D, 5 at the lift (NEWECL 50,
  map 48), Up × 2, Up (wall 1: 2,15, 53,50), Left × 2, Up (5,3, 52,50), Right × 2, Up; E, 9 (NEWECL 51, map 49), Up × 3
  (4,3 to 6,3: 51–53,50), Up (wall 1: 7,6, 54,50). By script no level of 49, 50 or 51 has a big square reached from two small squares.
- **Walked s171 (every level, the temple, block 51's computed entries, block 80's wrap):** the lift's menu is driven by
  Right and Return (index = level + 1: SURFACE, TEMPLE, 1–9, B = 10; the digit keys picked other entries in DOSBox-X).
  Each walk takes the shortest route to one table move and four new squares past it (`sotsb_stitch_check.py route … 1
  4`); traces `trace_stitch_mines1`, `_mines3`, `_mines4`, `_mines6`, `_mines7`, `_mines8`, `_mines10`, `_temple`,
  `_templelink`, `_temple52`, `_mines10hole`, `_80wrap` (keys in the fixtures README). Every one ended where the static search says,
  and `SotsbStitchedWalkTests` replays each on the host with the program's states after every step. Level 10 from the
  lift (save D, menu B) lost its keys at a text after the table move (6,3 → 11,0, 54,50).
  - **The temple level** (block 51, `$4C69` = 0, `$4C05` = 2, `L84EA`, which compares the event less 1, `$845C`): a
    wall-1 face moves only for events 27 (to the square of table entry 49) and 49 (entry 27), with `$4C6B` = 0, a link
    both ways; events 2, 13 and 14 cancel the step ("THE MINE DEAD ENDS HERE"), others leave the face to the step,
    which every wall-1 face of map 49 refuses (barrier 0). Wall 9 is the temple's doors (NEWECL 52). By script the lift
    and block 52's doors reach the same 26 squares, none under two squares: the link joins them, and the lift's route
    reaches 5,15 at 50,57 as the walk from the doors does. DOSBox-X from the lift: Left, Up × 7: 3,2 to 3,0 N (50,49 to
    50,47, event 2's dead end); Right, Up × 4: 3,4 to 3,6 S, then the link 3,6 S → 5,12 (50,54), later keys lost at a
    text (`trace_stitch_templelink`); from the doors 5,13 is 50,55, one square on.
  - **From block 52 (the temple, `L80D0`):** block 52's north doors (7,0 and 8,0, wall 1, an edge step with `$7ED5`
    = 1) NEWECL 51; the init writes x − 3, y 15 and the pair x − 3 + 45, 57. DOSBox-X (saves-stitch2 C): 4,15 N at
    49,57, then Up Up, Right, Up, Right, Up Up: 5,15 S at 50,57.
  - **From block 64 (the hole, `L8122`):** block 64's hole (0,12–0,15 W, event 1) stores `$4C88` = y − 11 and NEWECL
    51 with `$7F12` = 3; the init writes 15, `$4C88` + 10 and the pair 97, y + 60, level 10. DOSBox-X (saves-stitch2
    D): 15,11 W at 97,71, then Left, Up × 4, Right, Up × 2: 13,15 W at 95,75. By script the lift's level 10 reaches the
    same squares with the same pairs (`cover` from both entries: 284 big squares, none under two squares); so does
    level 9 from the lift and from the teleport (13,3 at 58,30, `L818B`: 400). The save's disk byte is 2 (4 asks for
    GEO4.DAX, which SotSB does not have).
  - **Block 80's wrap** (saves-stitch2 E: 13,14 W at 0,79, `$4CA7` = 4 so 13,14's frost giant ambush is done): Up
    12,14 (99,79), Up 11,14 (98,79), Left × 2, Up Up (back to 0,79), Up 14,14 (1,79). The automap's big map wraps at
    100 the same way.
  - **The square's event byte at a load** (s171): the trace's `P:` line shows the map's event byte after the init's
    EXIT and before vector 0's first instruction (a test save holds 0; block 64's hole is event 1). The host read only
    the wall ahead there; `PorGame.RunSotsbBegin` now reads the event byte too. A save written by the program holds it
    already. (The `P:` line shows wall ahead 0 at that point while the host holds the map's wall; nothing in these walks
    read it before the step.)
- **Fan map:** not compared: a short search by curl (DuckDuckGo, Bing, GameBanshee, the CRPG Addict's blog) returned
  nothing usable, likely blocked pages rather than proof that none exists.
### Pools of Darkness has no stitched areas (read s204)

All 56 scripts of v1.10 (`ecl.py --vm pod dis`) searched for what makes an area stitched in SotSB and Curse: a pair of
cells stepped by the party's facing, or a silent move that puts one 16 × 16 square under two places.

- **No pair.** No script adds and subtracts 1 on two cells. The only steps by facing are block 53's walk of the party
  itself (`L9ACD`: $0034 / $0035, the party's own x and y). GETTABLEs indexed by the facing ($0011) give a monster, a
  direction's word or a flag (blocks 35, 48, 74).
- **The silent moves go to squares of their own.** Block 20's eight farm entries (`$9DDF` / `$9DE7` by $00DA), block 48's
  lift and stairs (`$9406` / `$9410` by the event and the level $00A1) and block 70's mountain path on maps 70 and 71
  (`$98AA`–`$98C2` by the stage $017A) each write another square for each place, so the levels and sites lie side by side
  on the map and the ordinary 16 × 16 automap shows each where it is.

By reading, not walked in DOSBox-X.

### Curse's stitched areas (read s169, built s170; block 53 part 2 s173)

Curse's ECL3 block 21 (a ruined city, war-torn and unconquered parts), ECL6 block 69
(ruins by the river pirates) and ECL5 block 53's part 2 (the caverns' "dark pit", two levels) lay a big area over one 16 × 16 map of loose room pieces joined by doors, and keep a
big-map pair, `$4C04` = x, `$4C03` = y (`EclProfiles` Cotab13: `StitchedPair`, `StitchedScripts`, `StitchedLevels`):

- **Entry:** the init sets `$4BFB` = 1 (the A command draws nothing: DOSBox-X, save B), then, unless `$4BF2` is the
  script already (a loaded save), picks the part `$4C08` from `$4C9B` and writes the square and the pair: block 21
  part 1 (`$4C08` = 0) at 8,12 E with pair 1,20, part 2 at 4,13 W with 17,15; block 69 part 1 at 6,10 E with 2,14,
  part 2 at 11,14 E with 3,9 (parts are numbered from 1 here, as the automap names them). The init's clear of `$4C00`–`$4C1F` zeroes the rest.
- **Doors (vector 0):** the move vector stores the square in `$4C00` / `$4C01`; when the wall ahead is a door picture
  (block 21: 1, 8, 10, 12, 15; block 69: 1, 3, 10, 13, 15) the square's event (`$C04F` AND 63) picks a destination
  from the part's table, or its second table unless `$4C03` equals the third (`$81A3`); below 64 the party is put on
  that event's square (tables of x and y by event number; every event square holds its own number), `CALL $2E10`,
  and the step is cancelled; 100 asks to leave; 128 and up is a false door; 64–127 would change `$4C07` (no table
  entry does).
- **The count (vector 1, block 21 `L82C8`, block 69 `L82B1`):** unless `$4C02` = 1 (cleared there), when the square
  differs from `$4C00` / `$4C01` the pair steps one square by facing (0 y − 1, 1 x + 1, 2 y + 1, 3 x − 1). Vector 1
  runs after a cancelled step too, so a door move counts as one step through the door; a refused step leaves the
  square, so nothing counts; a door that leads back to its own square counts nothing either (DOSBox-X, block 69).
- **No wrap, no outside value:** the pair can leave 0–99 only in block 69's loop below; then nothing is recorded.
- **Map key:** script × 1000 + `$4C08` (`AREA 21 PART 1` = 21000, `PART 2` = 21001; `StitchedLevelCell` gives the word
  and the shown number, the part plus 1). Block 53 (s173): script × 1000 + `$4C08` × 10 + `$4C07`
  (`StitchedLevelCell.SubCell`), named with both: 53010 = `AREA 53 PART 2 LEVEL 1`, 53011 = `LEVEL 2`; only part 2
  (`$4C08` = 1, `StitchedLevelCell.Only`) is stitched, so in parts 1 and 3 block 53 records its 16 × 16 map as any
  other script (the tracker's `InStitchedScript` tests the part).
- **When it records:** the pair is counted after the step's redraw, so in these scripts nothing is recorded while a
  step command runs (`StitchedPairCells.CountedAfterStep`, `AreaLoop.StepCommandRunning`); `StepEnded` records the
  square with its counted pair. Turns and the other redraws record as for SotSB. Nothing goes onto the 16 × 16 map's
  own record in these scripts (`StitchedPairCells.Outside` is null for Curse).
- **The layout (an offline walk of every door and step from each entry, s170):** block 21's two parts and block 69's
  part 2 are consistent maps (block 21: 187 and 181 squares, x 0–13 / y 0–40 and x 0–18 / y 0–21; block 69 part 2:
  115 squares): no big square holds two squares. Block 69 part 1 has four big squares (11–13,10 and 11,9) under two
  room pieces (5–7,2 and 8–10,2), and its table sends the doors it does not use (4,2 W; 7,2 E; 1,2 S; 0,0 N) to
  destination 0, square 0,0, whose piece leads only back into itself: walking around it moves the pair without end.
  The stitched map draws what the pair says there (the scripts' own data; a "PATH OUT" found by searching leaves).
- **Block 53's parts 1 and 3 are not stitched:** ECL5 block 53 (the caverns; parts by `$4C08`, levels by `$4C07`,
  stairs on wall 14 that set the pair, `$4C05` and the level from tables and set `$4C02`) keeps the same pair, but in
  parts 1 and 3 it does not lay the caves out. DOSBox-X: from part 1's entry (2,8 W, pair 13,15) a 22-step loop with
  three door moves comes back to 2,8 with the pair 5,17, so each round lays the same rooms 8 squares further west;
  1,5 is reached with 6,15 one way and 1,12 another. The offline walk finds thousands of big squares under several
  squares in parts 1 and 3 (the pair unbounded, with or without the destination-0 doors). They keep the 16 × 16
  record.
- **Block 53's part 2 is stitched, one map per level (s171 model, built and walked s173).**
  `tools/scripts/cotab_block53_check.py` models vector 0 (doors on walls 15 and up, stairs on walls 9 and 14 with
  their pair, `$4C05` and level tables, level changes through destinations 64–127) and vector 1; it gives the end
  square and pair of all three DOSBox-X walks of part 1 (J: 1,5 W at 1,12; E: 1,5 S at 6,15; the loop: 2,8 E at
  5,17), and its `route` mode finds the fewest keys to a square and level. Part 2 (`$4C08` = 1, "A DARK PIT", entry
  2,4 N at 3,10, `$4C05` = 10) has two levels on the same pair: level 0 is a clean map (112 squares, none under two,
  no door to destination 0); level 1 has 181 squares, five big squares under two, and two doors (1,5 E and 1,7 E) to
  destination 0, square 0,0, after which the pair runs without bound (4,000 squares and more), the same defects as
  block 69 part 1; 66 big squares hold squares of both levels, hence one map per level. The stairs: 2,5 N on level 0
  goes down to 2,4 on level 1 with the pair 2,10 (`$4C05` was not the pair's y); 2,4 S on level 1 with y = `$4C05`
  goes back up to 2,5 on level 0 with the pair it left, 10,3; 2,4 S on level 0 (y = `$4C05`) leaves the caves.
  - **The five doubled squares are the layout, not a slip (by the model; not walked):** level 1's rooms 0,11–0,13
    with 1,11–1,12 (offset 6,−1 from the pair) and 0,9–1,10 (offset 4,2) are reached through 2,3 S (door 5 to 1,11)
    from the big piece at offset 5,6; their 0,11–0,13 and 1,9–1,10 lie over that piece's 1,4–1,6 and 0,5–0,6 (big
    6,10–6,12 and 5,11–5,12). Every door there counts as the program
    counts it and 1,10 E's third table sends it to 0,13 in that piece and to 2,10 elsewhere, so no one table byte or
    offset puts them apart: the caves fold over themselves, as block 69 part 1's pieces. The stitched map draws what
    the pair says there (the square stood on last); the destination-0 doors likewise follow the pair, and nothing is
    recorded once it leaves 0–99.
  - **Checked against DOSBox-X (s173):** save N (part 2's entry, the event chances patched to 0), 64 keys: four door
    moves to 2,5, its stairs down (2,4 on level 1, pair 2,10), two door moves to 1,9 N (1,7), back up 2,4's stairs
    (2,5 on level 0, 10,3), three door moves; the program saved 2,6 W, pair 2,8, level 0 (save O), as the model and
    the engine predicted. A second run of the first 31 keys saved 1,9 N, pair 1,7, level 1 (save P): the stairs down
    as modelled. `CotabStitchedAutomapTests` pins it: after each key the automap's party is the pair on
    `AREA 53 PART 2 LEVEL 1` or `LEVEL 2` by `$4C07`, every square stood on carries its 16 × 16 faces, and nothing goes
    onto the 16 × 16 record; parts 1 (save I) and 3 (save N with `$4C08` = 2) still record the 16 × 16 map.
    `CotabAutomapTests` (Client): after the stairs down, MAP EVERYWHERE opens `AREA 53 PART 2 LEVEL 2` with the cursor
    on the pair, both levels in the view list; the title wraps onto the panel's row 1 ("AREA 53 PART 2" / "LEVEL 2"),
    since a name over 15 characters ran off the 40-column screen; part 1 opens the 16 × 16 map. Not seen on Xvfb.
- **The position line after a cancelled step (read and seen s171):** Curse's step `tpov_0099:0b80` calls the line's
  draw `tpov_00ed:2b66` only inside its `$7EC9 (area 0x592) < 255` branch (after the face test, refused steps
  included), as SotSB's `tpov_00d6:0c3b`. So a door move (which cancels the step) leaves the line as last drawn. In
  blocks 21 and 69 the line has no x,y and the clock does not run on a door move, so it reads the same either way:
  DOSBox-X's block 21 walk (save B, 31 keys) keeps the line at the four door moves (keys 9, 17, 25, 31), as the Client.
  A test save with x,y shows it (save L, script 1 at 7,13 E, vector 0 = SAVE #9, [$C04B]; SAVE #255, [$7EC9]; EXIT):
  DOSBox-X Up, Right, Up: "7,13 E", "7,13 E" (the party is on 9,13), "9,13 S", "9,13 S". The Client now keeps the
  line for Curse as for SotSB (`ExploreScreen.ShownStatusLine`, `CotabStepLineTests`); before, it showed "9,13 E".
  The real door moves call `$2E10` before cancelling, and `$2E10` draws the line itself: save M (the same code with
  CALL $2E10 between the SAVEs, at $9DD0 past script 1's end) shows "9,13 E" after the Up in DOSBox-X and the Client
  (then 9,13's sign event waits on its HMENU, "PRESS <ENTER>/<RETURN> TO CONTINUE", on both).
- **On the Client screen (s171, Xvfb):** save B with MAP EVERYWHERE, the 31 keys of DOSBox-X's block 21 walk (four
  door moves), then M: "AREA 21 PART 1", "PARTY 8,39 S", the walked squares in blue in the window's column and the
  party's arrow in the yellow cursor box (scripted frame check plus one look); DOSBox-X's walk ended at 8,39 too.
- **Checked against DOSBox-X (s170)**, traced copy, saves and keys in `tests/fixtures-private/cotab/stitched/README.md`;
  each walk ended in the program's own save, at the square and pair the offline walk predicted:
  - block 21 part 1 from its entry, 31 keys (26 steps, four door moves): 11,2 S, pair 8,39; the trace counts each
    step and each door move in vector 1 (`$830B` / `$8325`, after `$81F3` for the doors);
  - block 21 part 2 from its entry, 25 keys, four door moves: 9,9 N, pair 12,4;
  - block 69 part 1 from its entry, 19 keys, three door moves: 6,14 E, pair 6,3; from 8,2 W, Up Up Right Up: 0,0 N,
    pair 9,10 (the door to destination 0; the door back onto 0,0 counted nothing, `$82D1`);
  - block 69 part 2 from its entry, 15 keys, three door moves: 6,5 E, pair 7,2.
  The engine reaches the same squares and pairs from the same saves and keys, and the automap's party is the pair
  after each key, with the 16 × 16 square's faces under every pair stood on (`CotabStitchedAutomapTests`); the
  Client's screen and panel follow (`CotabAutomapTests`: NO MAP HERE with the options off, AREA 21's big map with
  MAP EVERYWHERE, the position line without x,y as DOSBox-X's "E 00:00").

### Cover walks: every stitched area seen whole (s189)

`Play/AutomapCover.cs` walks one stitched area on the real area loop, with the Client's automap session recording as in
play (MAP EVERYWHERE on), by Up / Left / Right only: it learns each move as it makes it (state = script, map, square,
facing, pair and the area's table cells) and routes over the moves learnt to the nearest state with a command not yet
tried; a move that leaves the area (another script, the party gone, the pair off the big map) is marked and the entry
is loaded again. Nothing is written into memory except an entry's cells. The host answers every menu with its default,
rolls no random encounter (Random(n) = n − 1), records fights without fighting them, and gives each member 255 hit
points at a load (level 10's bad air killed the party). A move after which the pair moved but the square did not
("drift"), or one the caller avoids, is learnt in a first pass; the automap is then cleared and the walk run again
without it. Then the Client's own EXPORT PNG (`AutomapSession.ExportStitched`) writes the map.

- **Making the exports** (a test with an output folder, not a Client switch): `GOLDBOX_AUTOMAP_COVER_OUT=DIR dotnet test tests/GoldBox.Client.Tests --filter
  StitchedAutomapCoverTests` (with `GOLDBOX_SOTSB_DIR`, `GOLDBOX_COTAB_DIR` and the private fixtures) writes per area
  `area-KEY.png`, an engine save `area-KEY.json` holding the walked automap (`--save` it in the Client, M, V: the same
  PNG) and `area-KEY.txt` (squares stood on, what the walk met). `GOLDBOX_AUTOMAP_COVER_TRACE=KEY` adds each step's new
  squares. The s189 set is in `reverse-engineering/automap-exports/s189/` with a README.
- **Checked:** every SotSB area with a model stands on exactly the squares `sotsb_stitch_check.py cover --dump` finds
  (block 80 819 from both entries, 82 416, mine levels 1–10 489–503, the temple 26), except level 8's five squares past
  10,2 E at 34,31: the step lands on block 50's teleporter (`L8E0D`, ENTER → NEWECL 51; LEAVE → `L975F`, a run-away
  line, puts the old square and pair back), and block 51 never returns to 50, so no party stands there (s191); Curse's block 21 (187, 181), block 69
  part 2 (115) match the offline walks' counts, block 53 part 2 level 1 (112) square for square, level 2 has 177 of the model's 181 (the four
  past 11,10 W: that face is block 53's way out, `L83E2` with `$4C07` = 0, a leave question: Yes → script 80,
  No → the step cancelled, `$7EC9` = 255; block 80's returns land at x = 2; out of reach in play, s191). Big squares stood on from two small squares are exactly the
  model's doubles (block 80's 8, some of 82's 20, Curse's folds). Blocks 32 (1352 squares from entries 0, 5, 6
  and 13, entry 0 alone 1088; 1375 since s190 with the real arrivals from block 80 and the mines) and 81 (246 of map 81's 256) have no model. Every map looks like one coherent place; block 80 and 82 wrap at 0 / 99.
- **Gates opened by cell** (story flags a walk cannot set): `$4C85` = 1 (the ring of Tyr: the lizard men's barricade
  on level 6, Oswulf's tomb on level 8), `$4C86` = 1 (the staff of Oswulf: block 82's castle gate at 15,13);
  s189 also set `$4CA5` = 8 (block 80's remorhaz done), dropped s190. Curse's doors to destination 0 (block 69 part 1, block 53 part 2
  level 2) are left out: their piece leads only back into itself while the pair runs on.
- **Block 80's remorhaz** (settled s190, "Pair slips" below): the walk now goes through the push-back (no
  `$4CA5` = 8 gate) and stands on the same 819 squares; the export is unchanged pixel for pixel.
- **Block 32's other entries:** synthesized (save J, the init run again with `$4BF2` = 35 and `$4C4C` = the
  entry, `$4CFF` = 0, no switch pass). Entries 5, 6 and 13 fit; every exit to blocks 16, 33 and 34 was taken with
  `$4CFF` = 0 in the walk (no other script writes it), so turn 0 is the turn those returns bring. Entry 9 (from the
  mines) and the arrivals whose switch pass counts a step (10, 11, 12): "Pair slips" below. Since s190 the walk
  also starts from the real arrivals from block 80 (saves-stitch3 H, Up) and the mines (I: SURFACE, No): 23 more
  squares (70–74,1–7 and 4,19–20), none on a square stood on with other faces.
- **Found and fixed:** Curse's and SotSB's loads reset every QoL section, though the Client writes them into each engine
  save: a Load lost the automap and its notes (`PorGame.RestoreQol`, s189).

### Pair slips (s190)

Three of SotSB's scripts leave the pair off the party's place for the rest of a stay; DOSBox-X walks (traced copy,
saves `saves-stitch3` G–J, traces `trace_stitch_80remorhaz`, `_32from80`, `_32mines`, `_32mines4`) show the program
keeps the wrong pair, so the position line shows it (the s170 rule of block 81) and the automap corrects it:

- **Block 80's remorhaz** (`L8D09`): stepping 6,3 W onto 5,3 counts 32,77, the push-back puts the party on 6,3
  without the pair, the won fight writes none: 6,3 at 32,77 afterwards (33,77 before), 5,3 at 31,77.
- **Block 32's switch pass:** after the init writes an entry's square and pair, the pass after the switch runs
  vector 0, whose step routine counts the wall ahead when it is below 3 (`L8769` → `L87A5`). From block 80 (entry
  12): 5,1 W at 83,9 (line "83,9 W", drawn by the init), the pass counts 82,9, then 4,1 at 81,9 and 3,1 at 80,9.
  Entries 10 and 11 (from block 34) face wall 0 too; the rest face 3 or more. The `[?]` of s189 is settled: the
  program counts it.
- **Block 32's entry 9 (the mines):** its table puts 4,13 E at 47,38, two squares east of entry 0's network (2,13 at
  43,38, 5,13 at 46,38, so 4,13 = 45,38); the pass counts 48,38; the shaft's event (guards while `$4C1A` = 0, which
  every descent leaves, then the question) puts the party on `$4C09` / `$4C08` (`$4C08` = 0 from the lift's menu);
  No runs `L8983`, which moves the pair a square toward `$4BF0` / `$4BF1` = 3,14 along the first axis that differs
  and puts the party there: 48,39 (`$4C09` = 3) or 47,38 (4) where the network has 44,39. `$4CFF` comes back as the
  descent left it (0 in room 8).

**The correction** (`EclAreaLoopRules.StitchedAnchors`, `AutomapTracker.Fixed`): per script, squares whose big
square is known (with cells that must hold): block 80's 6,3 (`$4C05` = `$4C6B` = 0) at 33,77; block 32 (room
`$4C4B`, `$4CFF` = 0) room 4's 5,1 at 83,9, room 8's 0,2 at 30,47, room 10's 1,2 at 38,56, room 8's 4,13 at 45,38
and 3,14 at 44,39 (the tables' pairs and entry 0's network). Standing on one sets the correction to the anchor less
the pair; it is added to the pair until the script changes, and saved in the automap section (`pairFix`) so a Load
keeps it (seen live s191: an engine save after the remorhaz, loaded again, keeps 33,77 and 32,77). A DOS save carries
no correction: until the stay's first anchor the tracker keeps a copy of each area as the stay found it
(`AutomapTracker.Stage`), and the first anchor moves what was drawn since by the correction it sets
(`AutomapState.ShiftSince`; s191, `SotsbStitchedWalkTests.A_DOS_save_made_after_the_remorhaz_slip...`).
`SotsbStitchedWalkTests` replays the four walks (the host's pair is the program's, the automap's party on the
corrected square); block 80's cover walk goes through the push-back (819, the same PNG); block 32's takes the real
arrivals (1375, `area-32.png` remade). The mine arrival records only 4,13 and 3,14 (no square where the party
waited on `$4C09`,0).

## The screen (`Screens/AutomapScreen.cs`)

Left: the map, 16 × 16 cells of 12 pixels at (4, 4). Right (columns 25–39): the title (the place's name from the module, `AutomapSession.MapTitle` / `AreaTitle`, with MAP n after it when
several maps share the name; MAP n or AREA n without one; OVERLAND; wrapped onto a second row when over
14 characters), the
party's square and facing, the cursor's square and its note, the commands (clickable rows), then the help in the
device used last.

Drawing (`Core/Qol/AutomapRender.cs`, EGA colours 0–15 only):

- A seen square: corner dots in dark grey; blue floor if visited, black if only seen. Unseen squares stay black.
- Each square's four faces are drawn inside its own cell, one pixel in, so a one-way wall (two faces that differ,
  `geo-format.md`) shows as one line on one side:
  - a wall that blocks (barrier 0): white;
  - a door (barrier 2 or 3): yellow with a gap in the middle;
  - a wall picture that can be walked through (barrier 1): dotted light green.
- The party's arrow (light red) by facing; the cursor (yellow box).
- The current map is drawn from the map in memory, so doors opened this session show as opened. Other maps come
  from the module (`IAreaMapSource.LoadMap`), as their files hold them.

Controls:

| Action | Keyboard | Pad | Mouse |
|---|---|---|---|
| Move the cursor | arrows | D-pad / left stick | point at a square |
| Edit the cursor square's note | Enter | A | click the square, or EDIT NOTE |
| Overlay NOTES / NONE | S | X | click OVERLAY |
| Export PNG | V | Start | click EXPORT PNG |
| Previous / next map | Home / End | LB / RB (LT / RT) | click PREVIOUS MAP / NEXT MAP |
| Back | Esc, or M again | B, or L3 again | right click, or BACK |

The maps paged through: the overland (while the party is on it and the limit allows), every recorded map that is
shown (see the limit), and the party's own map.

### Notes

Each square of a map can hold one note: an ID of up to 3 characters (shown on the map) and a text of up to 45
characters (shown beside the map when the cursor is on the square, and in the export). Letters, digits, space, `-`
and `.`; stored upper case.

Editing runs in two steps, each with the `CharGrid` text entry: type on the keyboard, or pick on the grid with the
D-pad / arrows and A / Enter, or click the cells. OK (or Enter) goes from the ID to the text, then keeps the note.
Cancel deletes the last character; with nothing typed it gives up (the note stays as it was). A right click does the
same. An empty ID and text removes the note.

### Overlay

NOTES (default) writes each note's ID over its square (a `*` for a note with no ID) in a 3 × 5 pixel font of our own
(`TinyFont`). NONE writes nothing. The choice is remembered (`AutomapOverlay`).

Hook for the debug tools (`debug-tools.md`): `AutomapRender.EventOverlay`, a function (map, x, y) → up to 3 characters. While it is
set, the overlay cycle gains a third step, EVENTS, which draws its text (e.g. the event byte) in light cyan. Null
with DEBUG TOOLS off.

### Overland

On the overland the screen shows the whole 44 × 36 overland map in miniature, 4 pixels per square, each sampled from
the tile the view would draw (`OverlandMap.DrawnTile`, special locations included), and the party's square outlined
(blinking). The party's square is the view mode's column (`DS:3C76`, the module's `overland.column`) + `$49C3`, and
`$49C4`. The docked panel shows the same miniature. No notes on the overland, and no export.

## Export

EXPORT PNG writes the shown 3D map as an indexed PNG with the EGA palette: the map as on the screen (with the party's
arrow when it is the party's map, and the overlay), and beside it the title and every note (ID, square, text) in the
small font. 320 pixels wide, taller when the notes need it.

Where: `AutomapExportFolder` from `client.json` if set, else `automap/` in the saves folder
(`$XDG_DATA_HOME/goldbox/por-saves/automap/`, default `~/.local/share/goldbox/por-saves/automap/`). File name
`map-<id>-<yyyyMMdd-HHmmss>.png`. The screen shows the file name; a folder that cannot be written shows EXPORT
FAILED (nothing else happens).

### The folder picker

The OPTIONS page's EXPORT FOLDER row (AUTOMAP group) shows DEFAULT or the folder, its end kept when the path is too
long (`.../POR-SAVES/AUTOMAP`, cut at a folder separator). Confirm, Right or a click opens the picker
(`FolderPickerScreen`, model `FolderBrowser`). It starts in the set folder, or the nearest folder above it that
exists (the default folder is made only by the first export). Row 2 is the current folder, then a list:

| Row | What it does |
|---|---|
| USE THIS FOLDER | saves the current folder as `AutomapExportFolder` and closes the picker; refused (a note) when the folder cannot be listed or a file cannot be made in it (a probe file opened delete-on-close) |
| DEFAULT (SAVES FOLDER/AUTOMAP) | saves `null` (the default, which then follows the saves folder) and closes |
| NEW FOLDER | makes `maps` (or `maps-2`, `-3`…) in the current folder and opens it |
| .. (UP ONE FOLDER) | the parent folder (not shown at a root) |
| NAME/ | a subfolder: opens it. Sorted by name, case ignored; names starting with `.` are left out |

A folder that cannot be listed says CANNOT READ THIS FOLDER and shows only the first rows. Paths are shown in upper
case (the game font has no lower case); characters the font has no glyph for show as `?`.

| Action | Keyboard | Pad | Mouse |
|---|---|---|---|
| Choose a row | Up / Down | D-pad / left stick | point at it |
| Do the row | Enter | A | click it |
| Parent folder | Left | D-pad left | click `..` |
| Open the chosen folder | Right | D-pad right | click it |
| Page | Home / End, PgUp / PgDn | LB / RB (LT / RT) | wheel (3 rows a notch), click MORE |
| Close unchanged | Esc, F1 | B, Back | right click |

On Windows the picker stays on the drive it starts on (no drive list yet).

The character manager's export and import use the same picker (`character-format.md` section 8 "Client"), with their own
title, no DEFAULT row and NEW FOLDER making `characters`; the import's USE THIS FOLDER needs only a folder it can read.

## Docked panel

With AUTOMAP PANEL on, the automap is drawn in a 200 × 200 panel to the right of the frame
(`GoldBoxGame.SidePanels`), at the frame's scale, when the window is wide enough to hold both at the scale the frame
alone would get. So it never makes the game smaller. When the panel gets something to show (switched on, the
game begun or loaded), the window is widened to make room for it (`docs/info-panels.md` "Room for panels"). Example: at scale 2 the window needs 1040 × 400. Otherwise the
frame is drawn alone. The panel shows the party's current map (or the overland), the party's arrow and the
overlay; no cursor. It is draw-only: clicks there reach no screen. At the party menu (the start-up menu and the one
after a wipe) it draws nothing: the game in memory there is none or a destroyed one (as the party HUD,
`docs/info-panels.md` "At the party menu").

`SidePanels` is a list: the party HUD (`docs/info-panels.md`) comes first, the automap second. The panels
that return a picture are drawn side by side in that order, as many as fit at the frame's own scale
(`GoldBoxGame.PanelLayout`); alone, the automap is drawn as above. With the DISPLAY option SHRINK TO FIT on, frame
and panels shrink together instead until every panel fits (`docs/info-panels.md` "Placement").

## Save section

Kept in the engine save's `qol` section `automap` (`QolSaveSections`, registered by `Play/AutomapSession.cs`). It is
never written to the original game's files.

```json
"qol": {
  "automap": {
    "version": 2,
    "maps": {
      "20": {
        "seen":    "0000000000000000000300030003000300000000000000000000000000000000",
        "visited": "0000000000000000000300020002000000000000000000000000000000000000",
        "areaMap": true,
        "notes": [ { "x": 14, "y": 5, "id": "DOR", "text": "LOCKED" } ]
      }
    }
  }
}
```

- `maps` is keyed by GEO map id (unique over PoR's disks; `geo-format.md` "Maps and areas").
- `seen` and `visited`: 256 bits each as 64 hex digits. Square (x, y) is bit y · 16 + x; bit 0 is the first digit's
  high bit.
- `areaMap`: the map was recorded at least once where the program allows its area map.
- `notes`: only squares with a note; `notes` is left out when there are none.
- An empty automap writes no section.
- **AUTOMAP off:** nothing new is recorded, but a save keeps the state the game was loaded with. So turning the
  option off for a while loses no notes. A game that never had the option on writes no section.
- **A Load** hands the section back (Curse and SotSB too since s189). A save with none (an older save, or an
  original `SAVGAMx.DAT`) empties the automap.
- **A new game** (a new party, or an `--area` start) starts with an empty automap.
- Maps that are not 16 x 16 (Dark Queen, up to 20 x 39) carry `"w"` and `"h"` beside their squares (s236).
- **Version 2 (s169)** adds `areas`, the stitched areas by key: `{"x": X0, "y": Y0, "w": W, "h": H, "squares": HEX,
  "notes": [...]}`, the box around every square holding anything, row by row, three hex digits a square (flags: 1
  seen, 2 stood on, 4 in a visited room; then the faces byte, 2 bits a face from north: 0 none, 1 wall, 2 walked
  through, 3 door). A version 1 section (no `areas`) loads with no stitched areas; a state with only stitched areas
  still writes a section.
- A section that cannot be read is read as far as it goes: unknown map keys, bad notes and squares off the map are
  skipped.

## Code

| File | What |
|---|---|
| `src/GoldBox.Core/Qol/AutomapState.cs` | the state, `Record`, `RecordStitched`, notes, JSON |
| `src/GoldBox.Core/Qol/AutomapStitched.cs` | the stitched record, `StitchPlacement`, `FaceCode` |
| `src/GoldBox.Core/Qol/AutomapTracker.cs` | the recorder on the area loop's events |
| `src/GoldBox.Core/Qol/AutomapRender.cs` | map and overland drawing, the overlay hook, `TinyFont` |
| `src/GoldBox.Client/Play/AutomapSession.cs` | the session: save section, map lookup, limit, panel, export |
| `src/GoldBox.Client/Screens/AutomapScreen.cs` | the screen |
| `src/GoldBox.Client/ClientSettings.Automap.cs`, `SettingToggle.Automap.cs` | settings and the AUTOMAP group |

Hook points in shared files:

- `GameAction.Automap` and its binding (`Input/InputBindings.cs`), its mouse label (`PromptLabels.cs`) and its
  controls-screen row (`ControlsScreen.cs`).
- `ExploreScreen.Automap` / `AutomapOn`: the key on the command line and the right click.
- `GoldBoxGame.SidePanels`.
- In `Program.cs`: the session, `Attach` in `WithSound`, the AUTOMAP group, the explore screen's hook and the panel.

Tests: `tests/GoldBox.Core.Tests/AutomapStateTests.cs` (recording, JSON, tracker),
`tests/GoldBox.Client.Tests/AutomapScreenTests.cs` (binding, forbidden by the module, keys / pad / mouse, limit, export, save
and load).
