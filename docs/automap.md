# Automap (phase 6, lane B)

An automap in the Client: the squares the party has seen in each 3D area, the walls and doors on them, the party's
place and facing, the player's notes, and the party's place on the overland. Modelled on the Gold Box Companion's
automap (`docs/re/gbc-features.md` §4).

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
  pick (the s50 rule). Rebindable on the controls screen (row AUTOMAP).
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
- MAP EVERYWHERE lifts the limit.

Seen in the Client on Xvfb (s80, `--area 13 --at 14,14,N`: the Kobold Caves, whose entry sets `$49FB`): the docked
panel says NO MAP HERE from the first frame; the screen opened by M, pad L3 and a right click on the view shows the
title AUTOMAP, NO MAP HERE on the left and on the notice line, NEXT / PREVIOUS MAP, EXPORT PNG and EDIT NOTE grey,
the help in the device used last. Enter does nothing, V and End say MAPS ONLY; Esc, pad B and a click on BACK close
it.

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

Hook for lane J (debug tools): `AutomapRender.EventOverlay`, a function (map, x, y) → up to 3 characters. While it is
set, the overlay cycle gains a third step, EVENTS, which draws its text (e.g. the event byte) in light cyan. Null here.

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

The character manager's export and import use the same picker (`character-format.md` §8 "Client"), with their own
title, no DEFAULT row and NEW FOLDER making `characters`; the import's USE THIS FOLDER needs only a folder it can read.

## Docked panel

With AUTOMAP PANEL on, the automap is drawn in a 200 × 200 panel to the right of the frame
(`GoldBoxGame.SidePanels`), at the frame's scale, when the window is wide enough to hold both at the scale the frame
alone would get. So it never makes the game smaller. When the panel gets something to show (switched on, the
game begun or loaded), the window is widened to make room for it (`docs/info-panels.md` "Room for panels"). Example: at scale 2 the window needs 1040 × 400. Otherwise the
frame is drawn alone, as before. The panel shows the party's current map (or the overland), the party's arrow and the
overlay; no cursor. It is draw-only: clicks there reach no screen. At the party menu (the start-up menu and the one
after a wipe) it draws nothing: the game in memory there is none or a destroyed one (s80, with the party HUD's
change, `docs/info-panels.md` "At the party menu").

`SidePanels` is a list: the party HUD (lane D, `docs/info-panels.md`) comes first, the automap second. The panels
that return a picture are drawn side by side in that order, as many as fit at the frame's own scale
(`GoldBoxGame.PanelLayout`); alone, the automap is drawn as before. With the DISPLAY option SHRINK TO FIT on, frame
and panels shrink together instead until every panel fits (`docs/info-panels.md` "Placement").

## Save section

Kept in the engine save's `qol` section `automap` (`QolSaveSections`, registered by `Play/AutomapSession.cs`). It is
never written to the original game's files.

```json
"qol": {
  "automap": {
    "version": 1,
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
- A section that cannot be read is read as far as it goes: unknown map keys, bad notes and squares off the map are
  skipped.

## Code

| File | What |
|---|---|
| `src/GoldBox.Core/Qol/AutomapState.cs` | the state, `Record`, notes, JSON |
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
