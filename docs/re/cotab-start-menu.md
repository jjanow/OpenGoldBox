# Curse of the Azure Bonds: start menu, new game and save writer (DOS v1.3)

Status: **program read** (s94, `cotab13`). The menu routine was **checked under emulation**: 600 cases, every menu
state, entry routine call and ending matched (`tools/scripts/cotab_startmenu_oracle.py` →
`tests/fixtures-private/cotab/startmenu-oracle.json`, `CotabStartMenuProgramTests`). The save writer was **matched with
DOS Curse's own saves**: `swg/`, `items2/` (Load A, Save D at the start menu) and `running/` (camp Save E),
`CotabSaveWriterTests`. The Client was **tried on Xvfb** (s94):
- the start menu with the program's words;
- Load A, Save C, Begin into script 1's opening;
- camp Save D, then a new run: Load D, Begin, back at the command line;
- `--area 3 --at 3,15,S`.

Code:
- Core `CotabStartMenu`;
- Data `CotabSaveGame.Build` / `LoadChar` / `Join`, `PorGame.CotabNewGame` / `LoadCotabSave` / `RunCotabBegin` /
  `SaveCotab` / `EnterCotab`, `CotabRosterFiles`;
- Client `PartyMenuFlow.Cotab` (`PartyMenuFlow.Cotab.cs`, on PoR's `PartyMenuScreen`), `ClientPlayer.SaveCotab` /
  `CotabSnapshot`.

Addresses are `tpov_NNNN:off` (GAME.OVR file offset beside them) or `root:off` (START, expanded image); DS offsets as
in `cotab-ecl.md`. Ghidra lists a routine's last-pushed parameter first (its `param_1`); the routines below are named
in Ghidra's order. Texts are named by catalogue key (`CotabTextCatalog`, imported into `text/en.json`), never quoted.

## 1. Main program (root:0130–0340)

After the unit initialisers, the start-up `tpov_0060:0054` runs. Then the title menu: Play / Demo, `tpov_0104:03d8` with
a time-out (DS:72B0 = 3000) whose key is D (DS:72B4). D sets the demo flag DS:4FD5. Unless D or the program's command
word, the code wheel `tpov_003f:0118` runs. Then the loop:
1. Disk: DS:5C08 = 2, or 1 and the game speed DS:4FC2 = 9 for the demo.
2. The start menu `tpov_00a7:01cc` (skipped by the demo).
3. The map loader's set-up `tpov_0116:0165`.
4. The area loop `tpov_003c:3758` (`cotab-ecl.md` §7).
5. The new-game reset `tpov_0060:06e5`.
6. With the demo flag, the title menu again (time-out 1000): another key clears the flag and goes through the code wheel.

The program never leaves this loop on its own; Exit's quit (root:6700) ends it.

Client: the start menu is the first screen (`--module` of a Curse module without `--save` / `--area`). The title
menu, the demo and the introduction are not built `[?]`, and the code wheel is dropped (copy protection, as for PoR).
When the area loop ends (DS:4FE0: PROGRAM 3 or a wipe; `AreaLoop.Ended`), the explore screen goes to a new start menu
with the reset's start state (`ExploreScreen.CotabMenu`).

## 2. Start-up `tpov_0060:0054` and the reset `tpov_0060:06e5`

Both zero the four VM areas ($4B00, $7C00, $7A00, the script area) and set $4BE6 = 1, $4BF2 = 0. They also set:
- the square DS:7229 = 7, 13;
- the wall-set slots DS:722E (slot 1 = (0, 1), slots 2 and 3 = (−1, −1));
- the party list DS:6524 and the current member DS:6520 = nil;
- DS:4FCD = 0x8000, the game speed DS:4FC2 = 4, the disk DS:5C08 = 1;
- DS:4FD3 = 4, DS:4FD4 = 0, DS:4FDB = 0, DS:4FE0 = 0;
- the saved flag DS:5D0B = 0 and other display and combat bytes.

They differ:

| | start-up `:0054` | reset `:06e5` |
|---|---|---|
| facing DS:722B | 0 (north) | 2 (east) |
| pictures / animation DS:4FD7 / 4FD8 | 1 / 1 | kept |
| demo flag DS:4FD5 | 0 | kept |
| also | allocates the areas and buffers; the icon, picture and sound set-up; the effect table `tpov_0064:2ad8` | DS:4FB0 = 1 |

Engine: `PorGame.CotabNewGame(…, CotabStartState)`. It makes fresh memory with these values and the menu's party
($7F3E = its count), and it runs nothing. `CotabStartState.StartUp` gives facing 0 and flags 1 / 1. After an area loop
the Client passes facing 2 and the ended game's DS:4FD7 / 4FD8.

## 3. The start menu `tpov_00a7:01cc` (OVR 0x201B3)

PoR's party menu 0x19AE0 (`start-menu.md` §2) with a twelfth entry, H, the human's class change. The routine:

1. On entry: DS:4FD3 is kept in a local and set to 0, and DS:75A1 (the debug flag) = 0.
2. Each redraw: the window `root:1330`; the party list `tpov_00ed:0798` when someone is current; the enabled bytes;
   the enabled entries from row 12. Each entry draws its hotkey character in colour 15 at column 2 and the rest in
   colour 10 from column 3.
3. The entries are string[40]s at DS:0553 + 42·i, each followed by its enabled byte (DS:057C + 42·i). Keys
   `PartyMsg.MenuEntry0..11`.
4. The menu `tpov_0104:03d8` with the hotkey line DS:052A (`PartyMsg.MenuHotkeys`: the twelve letters and J), the
   prompt `PartyMsg.ChooseFunction` and the colours 13 / 10.

Enabled bytes (OVR 0x201D5–0x20279), `CotabStartMenu.Enabled`:

| Entry | With a current member | Without |
|---|---|---|
| 0 Create, 6 Add, 11 Exit | their bytes as they are (1 in the image), never written | same |
| 1 Drop, 2 Modify, 5 View, 7 Remove, 9 Save, 10 Begin | on | off |
| 3 Train | on when $7EA8 ≠ 0 or DS:75A1; otherwise left as it was | off |
| 4 H | on when ($7EA8 ≠ 0 or DS:75A1), the race byte 0x74 = 7 and no old class (below); else off | off |
| 8 Load | off | on |

$7EA8 (area offset 0x550 of $7C00) is the training hall's flag, which the hall's script sets before PROGRAM 0.

H's test is `tpov_00fe:13b2` (race 7) and `tpov_00fe:12aa` = 0x11. `12aa` looks for the first class level byte
0x111..0x117 that is not 0. When the byte where the search stops, read signed, is below 1, the answer is 0x11 (no old
class); otherwise it is that class.

**Keys.** An extended key in the set CS:013D = {Home, End} goes to the selection `tpov_00af:32cf`, which picks the
previous or next member. Then comes the party list. The menu is redrawn only when H's state changed and $7EA8 ≠ 0.
Other extended keys do nothing.

Every other key first clears DS:5D0B unless it is in the set CS:015D = {E, S} (`ClearsSaved`). Escape (0), space and
the letter of a hidden entry come back from the menu routine too: they run nothing but clear the flag. Then the key's
entry runs when its byte is set:
- **C, D, M, T, H, V, A, L**: Create `:0752`, Drop `:25da`, Modify `:2830`, Train `:4d07`, H `tpov_00fe:0eed`,
  View `tpov_00af:0b70`, Add `:3648`, Load `tpov_00a1:37b5`.
- **R** (with a current member): an NPC (0xF7 ≥ 0x80) goes to Drop. Anyone else goes through the roster writer
  `tpov_00a1:0dfc` with no stem, then `tpov_00a7:3a25(1, 0)` (`cotab-ecl.md` §7: removed; $7F3E − 1).
- **S** (and the party list not empty): the save writer `tpov_00a1:3f5e` (§5).
- **B**: when (the list is not empty and $4CFD = 0) or the demo flag is set (`BeginAllowed`). $4CFD = 255 after the
  end game (PROGRAM 8), so a finished game cannot begin again. Begin restores DS:4FD3 from the entry. With DS:4FDB = 0
  and DS:72A4 ≠ 0x50 it redraws (`root:1582` when DS:4FD3 = 3, else `root:1466`) and calls `tpov_00ed:0798`; with
  DS:4FDB ≠ 0 it redraws only when $4BF2 = 0. Then `tpov_0104:07ee`, $7EA8 = 0, and the routine returns.
- **E**: the yes / no `tpov_0104:11e4` with `PartyMsg.QuitToDos`.
  - On Y with a party and DS:5D0B = 0, a second yes / no: `PartyMsg.QuitUnsaved`.
  - Its N runs the save writer and leaves the menu up. Its Y quits (root:6700: a sound, the interrupt vector back, Halt).
  - Without a party, or saved since, the first Y quits.
  - This is not PoR's loop of saves until one succeeds (`CotabStartMenu.Exit`).
- **J**: a command-line string (`root:aa56(2)`) compared with DS:8C94 (`root:9b37`) `[?]`; when equal, DS:75A1 is toggled and one of two messages shown through
  `tpov_00ed:172c`. `[?]` Not ported: Train and H, which it offers, are not built. The Client's J only clears DS:5D0B.

The routine is also PROGRAM 0's menu (`tpov_00a7:0000`, then `:01cc`; `cotab-ecl.md` §6): the same loop on the
running game, where Begin returns to the script. Client: `ClientPlayer.CotabHall` runs the Curse flow on the game
(`CotabMenuHooks.Hall`).

### Checked under emulation

`tools/scripts/cotab_startmenu_oracle.py GAMEDIR OUT.json [N]` (unicorn venv) runs `:01cc` itself on made-up cases:
- 0–8 records with the race, the levels 0x111..0x118 and the NPC byte varied;
- $7EA8, $4CFD, DS:4FD5, DS:4FD3, DS:5D0B and the initial enabled bytes varied;
- 1–13 keys each: letters, space, Escape, extended Home / End / Up / Down; no J;
- yes / no answers.

What it traps:
- the menu routine, which answers the next key with its extended flag;
- every entry's routine, the roster writer, the selection, the yes / no and the quit, all logged;
- Save, which sets DS:5D0B;
- the removal `:3a25`, applied to the list.

The run stops when the keys run out. The log holds each menu call's enabled bytes, DS:5D0B and the current member,
plus the calls and the ending. On 600 cases (seed 1201: 51 Begin, 49 quit, 500 keys used up),
`CotabStartMenuProgramTests` replays the Client's loop on `CotabStartMenu`'s rules and gets the same log for every case.

## 4. The menu's entries

**Load** `tpov_00a1:37b5` (`cotab-ecl.md` §7 "Loading a save"). It does not leave the menu: the menu stays up with the
loaded party, and DS:4FDB = 1 makes Begin enter the loaded game. Engine: `PorGame.LoadCotabSave` loads (memory, LoadChar
per member, map and wall sets) and runs nothing; `RunCotabBegin` then runs `EclVm.RunLoadedGame`. Load is offered only
with nobody current.

**Drop** `tpov_00a7:25da`:
1. Two yes / no questions: `PartyMsg.Drop` + name + `PartyMsg.Forever`, then `PartyMsg.AreYouSure`.
2. On two Y, a message through `tpov_00ed:172c`: `PartyMsg.YouDump` + name + `PartyMsg.OutBack` when the record's
   0x196 (in play) = 0, else name + `PartyMsg.BidsFarewell`.
3. Then the roster erase `tpov_00a1:0c90` and `3a25(1, 0)`.
4. Otherwise name + `PartyMsg.SighOfRelief`.
5. The party list after either.

Unlike PoR's Drop, Curse erases the character's roster files. The engine does that only with ROSTER DELETES on
(decided s61 for the game Save / Load erases; applied here the same way).

**Roster writer** `tpov_00a1:0dfc(stem, record)`:
1. It first checks the free disk space: the record + 0x3F per item + 9 per effect.
2. Without a stem (Remove) the name is cleaned by root:61ea and the file is `NAME.GUY`.
   - When that exists: `PartyMsg.Overwrite` + name + `PartyMsg.OverwriteEnd`, a Y / N key.
   - N asks for a new file name (`PartyMsg.NewFileName`, 8 characters) until one is given; it is tested again.
3. With a stem (a save's member) the file is `stem.SAV`.
4. The 422-byte record is written as it is in memory (its list pointers included).
5. `stem.SWG` is erased, then written with each item record (63 bytes, the list's live next pointers +0x2A included)
   when there are items.
6. `.FX` likewise with each effect (9 bytes, pointer +5).

Engine:
- `CotabSaveGame.MemberFiles` / `RosterFiles`, `CotabRosterFiles.Write`;
- the engine has no live pointers, so those bytes are what the record holds (the loader zeroes them);
- disk space is not modelled.

**Roster erase** `tpov_00a1:0c90(record)`: `<save path><cleaned name>` + `.GUY`, `.SWG`, `.FX`, each erased (the program
tests nothing first; a missing file is no error). Callers: the loader, the save writer, Drop.

**Add** `tpov_00a7:3648`:
1. The window cleared.
2. The source menu: `PartyMsg.AddFrom` and the words `PartyMsg.AddSources`. C → DS:759E = 0 (Curse files), P → 1
   (Pool of Radiance), H → 2 (Hillsfar); E or Escape leaves.
3. `tpov_00a1:0465` builds the list. With 0 it is the save path's `*.guy` through `tpov_00a1:008b`; with 1 and 2 the
   other games' patterns (`cotab-por-import.md`).
4. The list `tpov_0104:0e9f` with the word `PartyMsg.AddWord` and the prompt `PartyMsg.AddPrompt`.
5. On Return or A, for an entry not marked (`PartyMsg.AddMark`):
   - LoadChar `tpov_00a1:22a0` (DS:759E's conversion) into a new record;
   - the entry marked;
   - the join test (`CotabStartMenu.AddTest`; the three bytes are named by Add's own messages, below);
   - on a join, `tpov_00a1:360a` (the icon slot 0x143 = the lowest of 0..7 free, appended, current, $7F3E + 1) and the
     combat icon `tpov_00a1:0a90(1)`;
   - otherwise the mark comes off, the record is freed and a refusal shows (`tpov_00ed:172c`).
6. The loop ends on E, Escape, six player characters or $7F3E = 8.

The join test walks the party until a member with the same name (Pascal compare) and icon byte 0x126 turns up: that
character is already in, so no join. On the way it counts:
- player characters (0xF7 < 0x80);
- ranger members (0x10D > 0, signed);
- whether a member is evil ((0x11B + 1) mod 3 = 0: alignments 2, 5, 8);
- whether a member is a paladin (0x10C > 0), keeping that member's name.

It joins when all of these hold:
- a player character while fewer than 6 are in, or an NPC while $7F3E < 8;
- the newcomer is not a paladin (0x10C = 0) or no member is evil;
- the newcomer is not a ranger (0x10D = 0) or fewer than 3 are rangers;
- the newcomer is not evil or no member is a paladin.

Otherwise the message, tested in this order with signed ≥ 1:
1. `PartyMsg.AddPaladinEvil`, then a delay (`root:57f9`);
2. `PartyMsg.AddRangers`;
3. the paladin's name + `PartyMsg.AddNoEvil`;
4. none for a full party or a member already in.

0x10C / 0x10D are the paladin and ranger level bytes of the class levels 0x109.. (`cotab-character-format.md`), 0x11B
the alignment.

Client: only the Curse source is built. Its list is the roster folder's `.GUY` files (`CotabRosterFiles.List`),
LoadChar through `CotabSaveGame.LoadChar` on the menu's game VM (Curse's recalculations, `--cotab DIR`). Pool and
Hillsfar show "not in this build": their conversions exist in the character manager (`CotabPorImport`,
`CotabHillsfarImport`) but are not wired to the menu yet.

**Create, Modify, Train, H, View.** Create (`:0752`, 2,873 instructions), Modify (`:2830`), Train (`:4d07`) and H
(`tpov_00fe:0eed`) are not ported yet: the Client answers "not in this build". View uses PoR's character pages on the
Curse record (the G8 raw-offset items: AC and HP read PoR's fields).

## 5. The save writer `tpov_00a1:3f5e` (OVR 0x1F68F)

1. **Slot.** The slot menu: `tpov_0104:03d8` with the slot letters; with DS:4FD3 = 2 (camp) one byte argument is 1
   instead of 0 (`[?]` its meaning is not read). Escape leaves.
2. **Disk space.** DS:759E = 0, the save path checked (`FUN_31ec:0655`). The bytes needed: 0x3208 when `SAVGAMx.DAT` is
   not there yet, plus the members' files (`FUN_31ec:3dab`). Too little space: a message, and nothing is written.
3. **Open.** `SAVGAMx.DAT` is opened for writing. On a DOS error: on drives A: and B: a message and another try (a disk
   swap); on C: and above the error text, and the save gives up.
4. **Header cells.** $4BFC = DS:4FC2 (speed), $4BFF = DS:4FD7 × 2 + DS:4FD8, $7F12 = DS:5C08 (disk).
5. **The file.** The disk byte, $4B00 (0x800), $7C00 (0x800), $7A00 (0x400), the script area (0x1E00), the position
   (5), DS:4FD4, DS:4FD3, the three wall-set slots (id and slot word each), the member count, and eight string[40] stems
   "CHRDAT" + letter + n (`cotab-character-format.md` "Save game"). The eight 41-byte slots are a stack buffer the
   program never clears: the bytes after each stem and the unused slots are stack leftovers, which no reader uses
   (written as 0 by the engine).
6. **Members.** For each member, `0dfc(stem, record)` (§4), then the roster erase `0c90`.
7. DS:5D0B = 1.

DS:4FD3 when it writes: 0 at the start menu (§3), 2 in camp (the camp menu `tpov_009d:242b` sets DS:4FD3 = 2 and
restores it when it leaves), the area loop's 3 / 4 elsewhere. DS:4FD4 is what the last load or mode change left.

Engine:
- `CotabSaveGame.Build(memory, party, letter, DS:4FD7, DS:4FD8, wall-set slots)` → `CotabSaveFiles` (the
  `SAVGAMx.DAT`, the member files, the roster files to erase);
- `PorGame.SaveCotab(letter, gameMode)`: the wall-set slots from `WallSetCache` (Curse stores the id as it is,
  `StoresTenAsZero = false`; the loader restores them from offset 12808 before the reloads);
- the Client keeps it as an engine save (`CotabEngineSave.FromOriginal`, `saves/cotab/x.json`);
- `goldbox-import save-export` gives the original files back;
- the roster erase happens only with ROSTER DELETES on, in the Curse roster folder `saves/cotab/characters/`.

Checked (`CotabSaveWriterTests`):
- swg/ and items2/: the shipped save A with the fixture members, loaded with the program's recalculations (faithful),
  then written as D. `SAVGAMD.DAT` equals DOS Curse's byte for byte up to the name slots' stack bytes. Each
  `CHRDATDn.SAV` equals it up to the stale pointer bytes, and each `.SWG` / `.FX` up to the pointer bytes; the files
  present are the same.
- running/: the camp save written again gives the same file.

## 6. What the Client builds on it

- **Start menu.** `PartyMenuFlow.RunCotab` on PoR's `PartyMenuScreen`. The hotkey line is the flow's `Hotkeys` (with
  H). The entries are named from the module's texts (`IGameContent.ModuleTexts`, `PartyMsg.MenuEntryN`).
- **Saves.** The menu's Save before Begin writes the new game's memory: `CotabNewGame`'s state with DS:4FD3 = 0. Its
  Load reads no map (mode byte 0), and Begin then runs script 1 as a new game does. The camp's Save, SAVE ANYWHERE and
  the autosaves use the same writer (`ClientPlayer.SaveCotab`, `CotabSnapshot`), with DS:4FD3 = 2 as the camp sets it.
- **Load in play.** The QoL load paths (the save page, the explore screen's load) use `PorGame.FromCotabSave`. Curse's
  camp menu has no Load.
- **`--area N --at X,Y,F`.** `PorGame.EnterCotab`: the new game's state with no party, the square, $4BF2 = N on its
  disk, then the area loop's entry.
- **Roster.** Curse characters live in `saves/cotab/characters/` as the program's own `NAME.GUY` / `.SWG` / `.FX`.
  Remove writes there, Add lists there, and ROSTER DELETES erases there. This is a default chosen in s94, open for the
  user (PLAN §11).

## 7. Open `[?]`

- The title menu (Play / Demo, the demo's script 82 loop) and the introduction: not built.
- J and the debug flag DS:75A1.
- Create, Modify, Train, H: Curse's own routines, not ported.
- Add's Pool and Hillsfar sources: the character manager's conversions, not wired.
- Begin's redraw choices: display only.
- The writer's disk-space check: not modelled.
- PROGRAM 0's Load: allowed by the routine only with an empty party; the Client's hall runs it as the start menu's.
