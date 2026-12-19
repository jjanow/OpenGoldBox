# Debug tools

Tools for testing and for players who want them: teleport and set an event on the automap, the automap's events
overlay, every enemy to 1 HP in a fight, and a live ECL monitor. Modelled on the Gold Box Companion (GBC,
`docs/re/gbc-features.md` sections 4, 5 and 10: Ctrl + click teleport, Ctrl + right click set event, the event-number overlay,
debug mode's Ctrl+W, ECL_Monitor).

**No original Gold Box program has any of these.** They are GBC's, which works by writing into the running DOSBox's
memory. Here they read and write the engine's state instead. Nothing is ported from a game program.

All of them sit behind one switch, a cheats option under the s193 rule (`qol-plan.md` "Rules for every item"): off by
default. With it off, no debug key is read and nothing changes.

## The switch

| Where | Value | Default |
|---|---|---|
| OPTIONS page, group DEBUG, row DEBUG TOOLS | OFF / ON | OFF |
| `client.json` | `"DebugTools": false` | false |
| Command line | `--debug` / `--no-debug` (remembered, like the other flags) | |

The switch is not on the controls screen. The debug keys have no rows there either (they cannot be rebound on screen;
the saved bindings file can). Since s207 the controls screen's START WORD row (the program's start word: the hall's J,
Alt-X, the intro skips; formerly the `ProgramWord` setting and `--no-param`) is shown only with DEBUG
TOOLS on; the word is session state, not saved (`--param WORD` sets it for one run: a dev flag, never remembered).

## Keys

New actions in `GameAction`, bound by default. They are read only while DEBUG TOOLS is on.

| Action | Keyboard | Pad | Mouse | Where |
|---|---|---|---|---|
| `DebugMonitor`: the ECL monitor | Ctrl+D | Guide (or hold Back: the quick menu's DEBUG MONITOR) | middle click | any screen (the quick menu: the explore screen) |
| `DebugEnemiesOneHp`: enemies to 1 HP | Ctrl+W | Y | the monitor's 1 HP | a fight |
| `DebugTeleport` | T | Y | TELEPORT, then a square | the automap |
| `DebugFacing`: the teleport's facing | F | right stick right | FACING | the automap |
| `DebugSetEvent` | E | R3 | SET EVENT, then a square | the automap |

Why these:

- Ctrl+D and Ctrl+W are GBC's own keys. No other action uses them.
- The pad's Guide button is also the PARTY HUD's page outside a fight (`docs/info-panels.md`); with DEBUG TOOLS on, the
  monitor takes it (the party page is then on the strip beside the frame, or by keyboard / mouse). Y is the Area
  command, which no fight screen reads, but COMBAT INFO's page in a fight (standard since step 18b merge step 10): the pad's Y stays the
  page's and the pad drops the enemies through the monitor's 1 HP command.
- The automap screen reads none of T, E, F, Y, R3 or the right stick for anything else.
- The monitor key and Ctrl+W are taken before the screen below sees the frame (`GoldBoxGame.Hotkeys`), so the game
  never reads them as a key. Ctrl+W outside a fight is left to the game, as before.
- The mouse has no Ctrl+click in the Client's input layer. So a click on the TELEPORT or SET EVENT row arms the tool,
  and the next click on a square runs it there. (The pointer crosses the map on its way to the rows, so the cursor
  square cannot stand for the square meant.) A right click gives up.

## Teleport (automap)

With DEBUG TOOLS on, the automap's right column shows three more rows in place of the help: TELEPORT, FACING (N, E,
S, W) and SET EVENT, and under them their keys. Row 3 shows the cursor square's event byte.

TELEPORT moves the party to the cursor square, facing the FACING shown. FACING starts at the party's facing.

- Only on the party's own map, in the 3D view, at the command line (nothing running, nothing asked). Elsewhere the
  row is grey and the screen says NO TELEPORT HERE. Not on the overland.
- It does what the program's move (0x16E06, `AreaLoop.Move`) does to land the party on a square: x, y and facing
  ($C04B–$C04D), the wall type ahead ($C04E) and the event byte ($C04F) read again, the door-menu flags reset. Then it
  runs the view redraw 0x2DCF4 (`AreaLoop.Redraw`), which reads $C04F again and switches the area map off where
  $49FB ≠ 0. The view, the position line and the automap follow.
- **No vector runs and no time passes.** The move's step sound and clock are left out. $49F0/$49F1 (the square
  before the last step) are left as they are.
- Why no event: GBC only writes the position into memory, and nothing runs until the next key. The square's event
  can still be had with the game's own commands: Look (vector 1 on the square), or a step onto it. A teleport that ran
  vector 1 would be a new path into the scripts that no original takes.
- It runs on the game-logic thread, as a command does (`DebugSession.Teleport`). Each area loop lands the party itself
  (`IMapWalk.Land`: `AreaLoop`, `PodAreaLoop`).
- The automap screen stays open, with the party's arrow on the new square and the notice `AT x,y F`.

## Set event (automap)

SET EVENT edits the cursor square's event byte (plane 2 of the map, `docs/re/geo-format.md` "Event byte"). The value
is typed in hex, 00–FF, on a grid that keyboard, pad and mouse can all use. It starts with the byte as it is.

- Only on the map in memory (the party's map). Another map's squares are read from the module, so an edit there
  would mean nothing: NOT THIS MAP.
- The encounter host reads the same planes. On the party's own square $C04F is read again at once.
- **The edit lasts until the map is loaded again.** The program never saves the map buffer, and every map load
  re-reads the GEO block (`geo-format.md` "These edits are not saved"): a LOADFILES of the map, a Load, leaving the
  area. A Save does not keep it. This is GBC's behaviour too: it wrote the game's map memory.
- Bit 7 of the byte is the sky colour; the view shows it at the next redraw.

## Events overlay (automap)

With DEBUG TOOLS on, the automap's overlay cycle (S, X, the OVERLAY row) gains a third step, EVENTS, through the automap's
hook `AutomapRender.EventOverlay`. Each square shows its event byte in hex, in light cyan. Squares whose byte is 0, or
only the sky bit (0x80, which 2,216 of PoR's squares hold), show nothing. The overlay shows every square of the map,
seen or not (debug view). The hook is process-wide, so only `Program.cs` sets it: at the start and when the switch
changes. Off, it is null and the cycle is NOTES / NONE as before.

## Enemies to 1 HP (fight)

Ctrl+W (pad Y), or the monitor's 1 HP: every combatant that is hostile (0x10E = 1), in play (0x10D ≠ 0) and above
1 HP drops to 1 (0x11B). The party, and enemies at 0 or 1, are left alone. Only while the fight waits for the player.
The fight goes on as before; the panel shows the new HP the next time it draws a creature. GBC's debug Ctrl+W does
the same in memory.

## ECL monitor

Opened over any screen (also at the party menu, the camp, a fight, a script's menu or text). The game waits while it
is up. Back: Esc / B / right click, or the monitor key again.

| Rows | What |
|---|---|
| 0 | SCRIPT n DISK d |
| 1 | the vector running (Lee's names: MOVE, SEARCH, PRECAMP, CAMPINT, INIT), the instruction executing (`AT`) or the PC, the last opcode, the GOSUB depth |
| 2 | the compare flags EQ NE LT GT LE GE (set ones white), a pending NEWECL |
| 3 | the five vectors (the running one yellow) |
| 5–15 | the listing: 11 instructions from three before the PC; the one at the PC marked `>` |
| 16–20 | the watched cells, `ADDR=VALUE` in hex |
| 22–24 | a notice, the help, the commands |

- **The listing** decodes the live script area with the engine's decoder (`EclDecoder`), so a script that wrote into
  itself shows what will run. The lines before the PC are the flow analysis' instruction starts (`EclAnalysis`); from
  the scroll point on, instructions are decoded one after another. Text is `tools/scripts/ecl.py`'s format, drawn in
  the game font, which has no `$`, `[` or `]`: `[$4ABB]` is drawn `(4ABB)`, `#$0010.w` `#0010.W`. Every address and
  word is hex. Up / down scroll; PC goes back.
- **The PC.** While a host call waits for the player inside an instruction (a menu, a text, a fight), the monitor
  shows that instruction's address (`EclVm.InstructionPc`, new: the trace step's PC, read-only), because the PC may
  already be past its operands. Between commands it shows the PC where the last run stopped.
- **Watched cells.** Default: $C04B–$C04F (position, wall ahead, event byte), $6DC9 (step cancel), $6DCA (search
  mode), $6DD5 (left the map), $49F0–$49F2 (previous square and script), $49FB (no area map), $49E6 (3D view); on
  Curse and SotSB, whose cells sit elsewhere, the position, $7EC9 (map loaded), $4BF2 (script), $4BC5 (map) and $4BE6 (3D
  view) (`EclMonitor.DefaultWatchFor`, the profile's cells; s160); on Pools of Darkness its own position cells ($0034 x,
  $0035 y, $0011 facing, $0032 wall ahead, $002D event byte) and $0003, $0016 (script), $0013 (map), $0022 (3D view)
  (s202). WATCH
  asks for a hex address and adds it, or takes it off when it is watched already. The list is kept in `client.json`
  (`DebugWatch`, hex strings; null = the default). A cell is read without side effects: the stored value of a cell
  area (no character-view redirection), or the read of a special address with a defined read (the position cells).
  Others show `----`. Opening the monitor writes nothing and logs no diagnostic.
- **SET** asks for an address (a cell area, or $C04B–$C04D), then a hex value, and writes it as a script's SAVE
  writes it (`EclMemory.Write`, with the program's side effects, e.g. the position's redraw flag). After GBC's live
  flag editing.
- **1 HP** in a fight, as above. Grey outside one.
- Keyboard: arrows, Enter, Esc. Pad: D-pad, A, B. Mouse: click a command; a click on the top or bottom half of the
  listing scrolls it.

## Saves

Nothing of the debug tools goes into a save, the engine's or the original's. The teleport and the event edits change
the game state itself, as GBC's did; a Save after a teleport keeps the new position (the position is part of every
save), but not an event edit (see above).

## Code

| File | What |
|---|---|
| `src/GoldBox.Core/Qol/DebugTools.cs` | teleport, set event, enemies to 1 HP, the overlay text, typed numbers |
| `src/GoldBox.Core/Qol/EclMonitor.cs` | the listing (ecl.py's format) and the watched cells' reads |
| `src/GoldBox.Client/Play/DebugSession.cs` | the switch, the hotkeys, the tools on the logic thread, the watch list |
| `src/GoldBox.Client/Screens/EclMonitorScreen.cs` | the monitor |
| `src/GoldBox.Client/Screens/AutomapScreen.Debug.cs` | the automap's debug rows, keys, mouse picks and the hex entry |
| `src/GoldBox.Client/ClientSettings.Debug.cs`, `SettingToggle.Debug.cs` | settings and the DEBUG group |

Hook points in shared files:

- `GameAction.DebugMonitor`, `DebugEnemiesOneHp`, `DebugTeleport`, `DebugSetEvent`, `DebugFacing` and their defaults
  (`Input/InputBindings.cs`); the pad label GUIDE (`PromptLabels.cs`); `ActionInput.MiddleClicked`.
- `GoldBoxGame.Hotkeys`: checked before the top screen's update; one that takes the frame keeps it from the screen.
- `AutomapScreen` made `partial`, with calls into `AutomapScreen.Debug.cs` from `MapClick`, `Hover`, `Update` and
  `Draw` (the help is replaced by the debug rows while the switch is on).
- `EclVm.InstructionPc` (read-only).
- In `Program.cs`: the session, `Apply` at the start, the DEBUG group, the automap screen's `Debug`, the hotkey.
  `ClientOptions.cs`: `--debug` / `--no-debug`.

Tests: `tests/GoldBox.Core.Tests/DebugToolsTests.cs` (teleport, refusals, set event, 1 HP, overlay text, numbers,
formatting, listing, watched reads), `tests/GoldBox.Client.Tests/DebugToolsScreenTests.cs` (keys, the group and flag,
off = nothing, the automap's tools by keys and mouse, the monitor by key and middle click with WATCH and SET, Ctrl+W in
the goblin fight).

## Decisions

- **Decision (ours): the teleport lands the party as the program's own move does** (x, y, facing, the wall type
  ahead and the event byte read again, the door-menu flags reset). GBC 2.65 (`gbc.zip`, read only,
  nothing run) is a closed-source Windows program that pokes the position into the game's memory through offsets kept
  in its binary `Games/NN/Game.dat`; its readme says only "Control + left click you can teleport around the map. Note
  that teleporting to a certain place may not run the event tied to the location and may cause problems." Its code was
  not traced, so whether it touches anything but the position is not known. Reason for ours: in PoR (0x16E06) the
  wall type ahead and the event byte are read only by the move, and the door-menu flags are reset only there; a
  teleport that left them would offer the old square's door (or its wall) at the new one until the next step, a
  state no original reaches. GBC's "may cause problems" is this kind of left-over state, which ours does not copy.
