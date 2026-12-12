# Automap

An automap in the Client: the squares the party has seen in each 3D area, the walls and doors on them, the party's
place and facing, the player's notes, and the party's place on the overland. Modelled on the Gold Box Companion's
automap (`docs/re/gbc-features.md` section 4).

**No original Gold Box program has an automap.** The games have only the Area command (`docs/re/view3d.md`
"DrawAreaMap": an 11 × 11 window of the whole map, no record of what was seen). Everything below is ours, after GBC.
Nothing here changes play: the automap reads the game's state and writes only its own section of the engine save.

## Options (OPTIONS page, group AUTOMAP)

| Row | Values | Default | What it does |
|---|---|---|---|
| AUTOMAP | OFF / ON | OFF | Records the squares seen and opens the automap screen. Off: nothing is recorded, the key does nothing. |
| MAP EVERYWHERE | OFF / ON | OFF | Shows the automap also where the program refuses its Area map. |
| REVEAL MAP | OFF / ON | OFF | Cheat: draws every square of the map, seen or not. Records nothing. |
| AUTOMAP PANEL | OFF / ON | OFF | In a wide window, draws the automap beside the 320 × 200 frame. |
| EXPORT FOLDER | DEFAULT / a path | DEFAULT | Where EXPORT PNG writes; Confirm opens the folder picker (see "Export"). |

Settings in `client.json` (`ClientSettings.Automap.cs`): `Automap`, `AutomapEverywhere`, `AutomapReveal`,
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

## Stitched areas (SotSB; read s159, built s169)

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
- `[?]` Block 81's three escort moves (`$8F4E`, `$9481`, `$9633`) write pairs one row below the rest of the block
  (offset 49, 80 against 49, 79 for both entries and block 82's entry pair): after one, the village is drawn one row
  lower until the party leaves. The scripts' own data; nothing on screen depends on it in the original.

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
  nothing takes it back if the step is refused; in maps 32 and 81 every face it counts has barrier 1 (passable), so
  that cannot happen there. Elsewhere a refused step would leave the map one square off, as the scripts' own pair is.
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
  EVERYWHERE on) on Xvfb: the same lines except the seventh, where it shows 1,12 N (the line redrawn after the run;
  the program leaves the stale one up until the next draw) `[?]` not followed; the AREA 32 screen shows the entry
  corridor 0,13–0,15 with the door square 1,13 and, straight north of it, the arrival 1,12 and the corridor to 1,10,
  the party's arrow at 1,10 E.
- **Rotation, checked against DOSBox-X (s169):** save J's cells with `$4CFF` = 1 (`--cell 4CFF=1`), keys Left Up Up
  Right Up: DOSBox-X's line read 0,15 S / 0,15 E / 1,15 E / 2,15 E / 2,15 S / 2,16 S (the facing plus the turn; the
  step adds facing + `$4CFF`), and the Client's the same six lines; its AREA 32 screen shows the entry corridor turned
  (2,15 west to 0,15, then 2,16 south) with the arrow S. A door move that changes `$4CFF` was not walked.
- **The position line outside the pair**: DOSBox-X with save B's square in script 16 and `--cell 4BFB=1 --cell
  4CFD=255`: "5,5 E", so x,y shows with `$4BFB` = 1 as the decompilation says.
- **What was walked:** blocks 81 and 32 (above). Blocks 80, 82 and the mines are built from the reading alone (the
  mines' step routine is block 81's, `$985B`–`$9899` in block 49; no `$4CFF` write in 48–51). Sight and the room fill
  stop only at wall pictures: where a script moves the party on an open square (block 80's glacier, `L85B0` in vector
  0 on any event square) the squares seen past that square may belong to another place `[?]`.
- **Fan map:** not compared: a short search by curl (DuckDuckGo, Bing, GameBanshee, the CRPG Addict's blog) returned
  nothing usable, likely blocked pages rather than proof that none exists.
- **Curse (read s169, not built):** Curse's ECL3 block 21 (Shadowdale's ruined city) keeps a big-map pair too:
  `$4C04` = x, `$4C03` = y (entries 1, 20 and 17, 15), stepped by facing in the **search vector** (vector 1, `L82C8`)
  when the square changed since the last run (`$4C00` / `$4C01`); its table moves (`$81F3`) write only the square and
  pick the destination by `$4C03`. ECL5 block 53 and ECL6 block 69 have the same routine. Open: the pair changes after
  the step's redraw, so the guard above would place the first record after each step one square off; it needs
  records at the step's end only (`StepEnded`) and its own test before it is stitched.

## The screen (`Screens/AutomapScreen.cs`)

Left: the map, 16 × 16 cells of 12 pixels at (4, 4). Right (columns 25–39): the title (MAP n or OVERLAND), the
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
- **A Load** hands the section back. A save with none (an older save, or an original `SAVGAMx.DAT`) empties the
  automap.
- **A new game** (a new party, or an `--area` start) starts with an empty automap.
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
`tests/GoldBox.Client.Tests/AutomapScreenTests.cs` (binding, off = original, keys / pad / mouse, limit, export, save
and load).
