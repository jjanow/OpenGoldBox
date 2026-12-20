# Pools of Darkness (DOS v1.10): the start menu, party and character creation

Status: **being ported** (G6, s176 lane M). The routines of units `tpov_0075` (the party menu and its commands),
`tpov_0108` (menu and list windows) and root segments 0142, 047F, 06DD, 0716, read from the `pod110` Ghidra project
(`~/snap/ghidra/common/pod110`) and confirmed under emulation with `tools/scripts/pod_party_emu.py` (por_emu.py on
GAME.EXE / GAME.OVR). Partners: SotSB's `sotsb-start-menu.md`, Curse's `start-menu.md`. Addresses `tpov_NNNN:oooo`
(GAME.OVR offset = unit start + offset; `tpov_0075` starts at 0x140E0) or `root:oooo`. PoD's DS is paragraph 0x9E7;
System's RandSeed is DS:7DD8, the current character's record pointer DS:9CEE. Record offsets are PoD's 510-byte
layout (`pod-records.md` section 1). Undecoded behaviour is `[?]`. No game text is quoted here beyond menu words.

## 1. The party menu `tpov_0075:011f`

The start menu's command loop (SotSB `tpov_00ef:01a1`, Curse `tpov_00a7:01cc`). Ported whole (s176 lane M2):
`PodStartMenu` (the rules) and `PodStartMenuLoop` (one pass per pick on `IPodStartMenuCalls`); oracle
`tools/scripts/pod_menu_oracle.py`, 800 passes equal from random enabled bytes, current / party, DS:880C / 880D /
880E / 8811 / AAD5 / 94D5 / C594 and the global bytes 0x23 / 0x2F, every command trapped (`PodStartMenuTests`). (Read s176 lane M3: the start-up `tpov_0079:01d1` holds no copy of this dispatch; it sets the start values and loads
the tables, section 10.) Thirteen commands, each a
string[40] at DS:11B9 + 0x2A·k with its enabled byte at DS:11E2 + 0x2A·k; the menu is the vertical list
(`tpov_0108:22b0` / `:1d45`) of the enabled names, and the picked name is matched back to k. Each pass (when the list
is rebuilt): with no current character (DS:9CEE nil) the class change is off; else `tpov_00ec:07c0(0x42, record)` and
Train and the class change are on when the global byte [DS:87F8] + 0x2F is above 0 (Create holds it at 0xFF while
it trains; Begin Adventuring clears it: training is offered only before the party sets out, as read); Drop, Modify, View, Remove,
Save and Begin are on with a current character; Load and Initialize only without one.

| k | Word (DS:11B9 + 0x2A·k) | On at start | Routine |
|---|---|---|---|
| 0 | Create New Character | yes | `tpov_0075:06df` (section 2) |
| 1 | Drop Character | | `tpov_0075:23ca` |
| 2 | Modify Character | | `tpov_0075:2668` (section 4) |
| 3 | Train Character | | `tpov_0075:4638` (section 5) |
| 4 | Human Change Classes | | the gate `tpov_00aa:3594`, then `tpov_0102:0e0c(0xC9, record)`; unless it answers 0x11, effects 8 and 0x69 removed (`tpov_00e2:0104`) and the new class's added (3 paladin: 8; 4 ranger: 0x69) |
| 5 | View Character | | the gate, then `tpov_00aa:0c9d` |
| 6 | Add Character to Party | yes | `tpov_0075:34c0` (the SotSB import is `tpov_006e:10ba`, lane I) |
| 7 | Remove Character from Party | | with a current character, the gate; an NPC (0x147 ≥ 0x80) goes through Drop `:23ca`; the others are written out (`tpov_006e:0ad8(record, "")`) and removed, `tpov_0075:3770(1, 0)` |
| 8 | Load Saved Game | yes | `tpov_006e:203e` |
| 9 | Save Current Game | | `tpov_006e:2989(0, 0)` with a party |
| 10 | Begin Adventuring | | DS:C5C3 := 1; with a party or DS:880E: the game's start (root:1557 / :153b by DS:880D and the global byte + 0x23), `tpov_0108:167d`, the global byte + 0x2F := 0, `tpov_00ec:301c` |
| 11 | Initialize Mouse/Joystick | yes | `tpov_0075:4e86` (SotSB `tpov_00ef:5508`, the input drivers' set-up: a machine setting, N) |
| 12 | Exit to DOS | yes | a question; with a party not saved since (DS:94D5) a second one to save first (`tpov_006e:2989`); then root:6700 (the program's end) |

After Drop or Remove with no current character and no party left, the menu starts over (`tpov_0079:08a7`, the
new-game reset; then DS:C5C3 := 0, DS:880D := DS:880C, DS:880C := 0, DS:C594 := 1).

Read from the disassembly (the decompile reorders the enabled-byte writes; they all come before the count):

- **Each pass:** root:14f4(1) (the frame); with a current character the party list redraw `tpov_00ec:07c0` (it takes
  the record only; no 0x42 argument). The list holds the enabled names in command order (nodes of 0x2E bytes,
  `tpov_0108:22b0`, freed by `:2363` after the pick); the window `tpov_0108:00cb(0)`, the list `tpov_0108:1d45` (column
  9, rows 12..0x16, right edge 0x26, an empty title DS:278C, the word "Select" DS:2B8D). The list's position ([bp-0x20], handed to the list
  and kept from pass to pass) is zeroed only at the routine's entry and on a start-over. The picked node's string is
  compared with all 13 names, enabled or not; the first equal one is the command (13: none). Every result but Save
  and Exit, none included, clears the saved flag DS:94D5. A command runs only when its own enabled byte is set.
- **Begin:** DS:C5C3 := 1; without a party and DS:880E clear nothing more. Else DS:880C := DS:880D; with DS:8811 = 0
  or DS:AAD5 = 9: root:1557 when DS:880C = 3 and the global byte 0x23 is 1, else root:153b, then the party redraw;
  with DS:8811 set and DS:AAD5 ≠ 9: root:153b and the redraw for DS:880C 0 or 4, root:1557 alone for 3, nothing for
  the rest. Then `tpov_0108:167d`, the global byte 0x2F := 0 and the position line `tpov_00ec:301c`; the menu returns.
- **Exit:** the question DS:199F (default the No key DS:5363; the Yes key DS:5362 goes on). With a party and DS:94D5
  clear, the second question DS:19C8 (default No): **its No saves** (`tpov_006e:2989(0, 0)`) **and quits**; any other
  answer quits (root:6700(0)). SotSB stayed in the menu after that save; PoD quits.
- **H:** after the gate, `tpov_0102:0e0c(record)` (it takes the record only) answers the new class; 0x11 nothing.
  Otherwise effects 8 and 0x69 are removed when the record has them (`tpov_00ec:27c1`, `tpov_00e2:0104`), then 3 adds
  8 and 4 adds 0x69 (`tpov_00e2:13e5(0, 0xFF, 0, id, record)`).
- **The global byte 0x2F** ([DS:87F8] + 0x2F, VM $0030): in the program only the menu reads it (Train and H), Begin
  clears it and Create saves it, sets it to 0xFF while it trains and puts it back (`tpov_0075:1f10`–`:1f3c`). Nothing
  else in GAME.EXE or GAME.OVR writes it, so the training halls' scripts (ECL, $0030, before their PROGRAM 0) and the
  saved global area set it: a byte search of the image for `les reg,[87F8]` with a 0x2F displacement finds only the
  five accesses above, and the scripts write it 16 times, `SAVE #127, [$0030]` (#255 in block 21) right before
  their `PROGRAM 0` (blocks 1, 16, 17, 18, 19, 21, 24, 25, 26, 27, 39 three times, 40 twice, 52; `ecl.py dis --vm
  pod`): the training places. DOSBox-X (s176): slot A saved with $0030 = 1 and
  loaded at the start menu lists Train and Human Change Classes (11 commands), as `PodStartMenu.Enabled` says.
  Training is offered at the start menu only while it is set.

### 1.1 Drop `tpov_0075:23ca`

Ported whole: `PodDrop`. After the gate `tpov_00aa:3594`, with a current character: the question (CS:2365 name
CS:236B), then CS:2376, both with the No key as default; both answered Yes: the farewell on the bottom line
(`tpov_00ec:1aac`; record 0x1EE = 0: CS:2385 name CS:238F, else name CS:239A), the roster files erased
(`tpov_006e:09f2`) and the removal `tpov_0075:3770(0, 1)`; otherwise name CS:23AE. The party list is redrawn
whenever the gate passed, with or without a current character. Oracle `tools/scripts/pod_add_oracle.py` (its Drop
cases, the removal run for real; `PodAddTests`).

### 1.2 The removal `tpov_0075:3770(keepCount, freeIcon)`

Ported whole: `PodPartyList.Remove`. Drop and Remove pass (0, 1). With a party: the current character at the head:
the head moves to its next (0x1E3) and becomes current; inside the list: its predecessor is relinked and becomes
current; a current character not in the list: nothing. When removed: with `freeIcon` its icon slot is released
first (`tpov_013e:0101(slot)`), the record is freed (`tpov_0075:0015`), with `keepCount` 0 the party size (global
byte 0x1F) counts down. A nil current then takes the head.

### 1.3 Add `tpov_0075:34c0` and its scan `tpov_006e:0000`

Ported: the scan `PodAdd.Scan`, the join test and join `PodAdd.Join` (`Test`, `Continues`); since s204 the source question
and the list are the shell's (`ShellAdd`: ADD FROM WHERE with Pools, Silver Blades and the character manager). Oracle
`tools/scripts/pod_add_oracle.py`, 600 cases with Drop, the join `tpov_006e:1ea6` and the removal run for real
(`PodAddTests`). The record load is `PodRosterFolder.Load` (SotSB's `PodSotsbImport` for DS:AE83 = 0, PoD's
own `.pc` for 1). Below, the program.

- root:1637(0x16, 0x26, 1, 1), `tpov_0108:00cb(2)`, the horizontal menu `tpov_0108:1009` (prompt DS:1C58, words
  DS:2E1B: Pools, Secret, Exit): 0 DS:AE83 := 1, 1 DS:AE83 := 0, 2 or an extended Escape ends Add; any other answer
  keeps DS:AE83.
- `tpov_006e:033c` (read whole s186): both lists cleared, the drive check `tpov_006e:0450` (the "Put … disk in drive"
  loop on the volume label: a disk swap, N), then the scan (below) of DS:92D4 + `*.who` (DS:AE83 0) or DS:93D4 + `*.pc`
  (1) into two lists (display names and file names); any other DS:AE83 lists nothing. An empty list ends Add.
- The loop: `tpov_0108:00cb(0)`, the list `tpov_0108:1d45` (prompt DS:1C81, the word "Add", rows 2..0x16, right
  0x26; the position kept between picks); an extended Escape is 1 (exit). A pick (0) of a name not starting with '*':
  `tpov_0108:167d`, a record (GetMem 0x1FE), the file name of the same position (`tpov_0108:0000`),
  `tpov_006e:10ba(file, record, 0, 1)`, the display name becomes "* " + name (40 characters). With no party: the
  party size := 0 and the join, then the icon `tpov_006e:07ff(1)`. Else the join test (`PodAdd.Test`): the party walked
  to a member of the same name, counting player characters (0x147 below 0x80) and rangers (0x155 above 0) before it;
  no such member, and (a player character with fewer than 6 counted, or an NPC with the party size below 8), and not
  a ranger with 3 rangers counted: the join and the icon, the count + 1 for a player character. Otherwise the record
  is freed (root:84a4), after the message CS:34A6 when it is a ranger with more than 2 counted.
- The loop goes on while the answer is not 1, the count is at most 5 and the party size at most 7; then the lists
  are freed. The count is a stack local the first pass reads unset when the first answer is neither a pick nor exit
  (not reachable from the list routine's answers); the engine starts it at 0.
- **The scan** `tpov_006e:0000` (read from the disassembly; it runs on DOS FindFirst): mode DS:AE83 0 = `*.who` in
  DS:92D4 (SotSB files, 0x1B7 bytes, NPC byte 0xFF), 1 = `*.pc` in DS:93D4 (0x1FE bytes, NPC byte 0x147) (DS:09AC /
  09AE / 09B2). Per file of that size, in directory order: the name (string[15] at offset 0), padded to 15 with
  spaces (DS:099C); skipped when the NPC byte is above 0x7F or a party member's padded name is equal; else a display
  node (the padded name) and a file node (the file name) are appended.

### 1.3a Save `tpov_006e:2989` and Load `tpov_006e:203e`: the menus (s186)

- Save (trim, slot Z): with slot Z, 'Z' and DS:AE83 := 2 (PROGRAM 1). Else `tpov_0108:00cb(9)` and the menu
  `tpov_0108:1009`(DS:294F "save which game: ", DS:2EBF "A B C D E F G H I J"): a word 0..9 is the slot; an extended
  Escape (DS:AAE6) ends the save, any other key asks again. No overwrite question. DS:AE83 := 1. Then the drive check
  (N), the room test (0x407 bytes for a new file + the characters' size `:2823` against the free space; short: DS:2059
  "can't save.  disk is full.", nothing written), the "Put save disk in" loop (N), CS:2932 "Saving...Please Wait" on
  row 24 (disk time, N), the writer `:2c6b`. The Client: the slot menu, then the engine save; a failed write shows
  DS:2059 (`PodSaveMenus.SaveSlot`, `PodClientWiring`).
- Load (slot Z): the window cleared; with slot Z, 'Z' and DS:AE83 := 2. Else `tpov_0108:00cb(2)` and the menu (DS:28FD
  "load from where? ", DS:2E1B "Pools Secret Exit"): Pools DS:AE83 := 1 (`savgam?.pty`, DS:93D4), Secret DS:AE83 := 0
  (`savgam?.dat`, DS:92D4), Exit or Escape leaves; another key goes on with the old folder (original bug, fixed: asked
  again). The drive check (N); the slots A..J whose file exists fill the word table DS:AB0E in order; none: the load
  ends without a message. The menu (DS:2926 "load which game: ", DS:2EBF) of those letters: Escape leaves; a letter
  whose file exists loads. CS:2021 "Loading...Please Wait" (N), the reader `:239d`. For Secret (read s187) the reader
  takes only SotSB's member count at 0x1414 and the stems after it, imports each member (`:10ba`, section 2 of
  `pod-characters.md`), drops NPCs and joins the rest; SotSB's globals, position and modes are not read, so Begin starts
  a new game with that party (DS:8811 = 0, DS:880C := 0). The Client (`PodClientWiring.LoadSaved`, `SecretSave`,
  `PodSecretLoad`): Secret's slots are the Client's own SotSB saves (`saves/sotsb/x.json`), else `SAVGAMx.DAT` in
  SotSB's library folder with the members' files beside it.

### 1.4 Platform set-up (N)

- `tpov_0075:4e86` (Initialize Mouse/Joystick; SotSB `tpov_00ef:5508`): the input drivers' set-up and the
  configuration file: a machine setting, **N** (the engine has its own keyboard, mouse and pad input).
- `tpov_0075:5700` (SotSB `tpov_00ef:5bd6`, SAME): the joystick calibration (root:733c read 20 times, averaged into
  DS:C5DA..): **N**.
- Root segment 06DD (root:6dd0–7150): the mouse driver calls through Intr(0x33) (root:7a3b): reset, show / hide
  (DS:C5C4 "mouse present"), position, buttons: **N**. root:6f37 turns a pointer offset (dx, dy) into a direction key
  (0x48 up, 0x4D right, 0x50 down, 0x4B left and the four diagonals), sector edges at the slopes 0x26A / 256 and
  0x6A / 256 (tan 67.5 and 22.5 degrees): **N**, the engine's own input does this.
- Root segment 0716 (root:7160–733c): the joystick port 0x201 read (root:733c) and its scaling: **N**.

## 2. Create `tpov_0075:06df` (GAME.OVR 0x147BF)

Ported whole: `PodCharacterCreation` (`src/GoldBox.Core/Game/PodCharacterCreation.cs`), one step per list; oracle
`tools/scripts/pod_create_oracle.py`, 800 cases equal from the first list to the saved record and items
(`PodCharacterCreationTests`; the class rules `tpov_0102:0970` / `:0738` / `:0594` / `:02f5`, the page
`tpov_00aa:0041`, the effect add and the item step trapped on both sides). Ghidra's decompile stops at the first
string copy (`System_StringCopy` is marked non-returning): read from the disassembly.

SotSB's routine (`sotsb-start-menu.md` "Create") on PoD's record:

- **Start:** a zeroed 0x1FE-byte record (GetMem); icon colours 0x19E..0x1A3 from DS:6DDD[1..6]; base AC 0x170 := 50,
  THAC0 0xAC := 40, status 0x1ED := 0, in play 0x1EE := 1, size 0x131 := 1, icon slot 0x19C := 10. No first draw
  (SotSB's 0x12B := Random(256) is gone).
- **The lists** (`tpov_0108:22b0` builds them, `:1d45` the vertical list window, two words, select and exit; exit or Escape
  frees the record and ends Create): race (six, DS:103D, 9 bytes each; the code is the position), gender (DS:1115,
  7 bytes; 0x166), class (DS:6F57 + 14·race: count, codes; names DS:0E57 + 27·code; 0xAE), alignment (DS:70F5 +
  10·class; names DS:107C + 17·code; 0x167).
- **Race:** 0xAD; size 0x19D := 2, then 1 for dwarf, gnome, halfling; the race effects (halfling 0x61; dwarf 0x2F,
  0x1A, 0x61; gnome 0x30, 7, 0x61; elf 0x5F; half-elf 0x12).
- **Class:** experience 0x172 := 1,500,001, two classes 750,000, three 500,000; highest level 0x138 := 1; level 1 in
  each class (paladin also 0xAF := 1 and effect 8; ranger and cleric/ranger effect 0x69); the thief skills
  `tpov_0102:0970` with a thief level; THAC0 0xAC := the best DS:6D18[class·0x16 + level], usability 0x17B := Σ
  DS:6DB2[class]; the saves `tpov_0102:0738`.
- **Alignment and age:** the age word 0xB0 from DS:6FAB + 0x1C·race + 4·class (word base, count, sides): a single
  class rolls the dice and adds the base **and 10**; the multi-classes take base + count × sides of their cleric (8–11),
  magic-user (13, 15, 16) or fighter (14) entry; code 12 keeps 0. The record becomes DS:9CEE and the page
  `tpov_00aa:0041` is drawn.
- **The roll** (again on each Yes to the reroll question): levels back to 1, 0x1C := 0; each ability the best of six
  3d6 + 1 (the race adjustments test the race list's loop counter, 5 by then, so none applies: kept), the age steps
  DS:7053 + 10·race, the limits DS:6EF7 + 16·race (Strength by gender, exceptional cap at +4), the class minimums
  DS:708F + 6·class, Wisdom 13 for codes 8..12 (the set CS:0672), exceptional Strength Random(100) + 1 for a fighter,
  paladin or ranger with 18; permanent := current; `tpov_00aa:0ae5(0, ability)` draws the ability's line. Then
  0x1FC := 0xB2, attacks / dice / sides 0x168 / 0x16A / 0x16C := 2 / 1 / 2, movement 0x137 := 12, slots 0x17D..0x197
  cleared; a cleric: slot 0x17D := 2, `tpov_0102:0594`, every spell of the table DS:651A (16 bytes a spell: class,
  level) with class 0 and level 1. Platinum 0x14B := 200; 0xB2, 0x17C, 0x1FC := 0; the hit points
  `tpov_00aa:36ba(1, classes, 0xFF)`; then Train in creation mode until nothing rises (the global byte [DS:87F8] +
  0x2F is 0xFF meanwhile, read by none of the ported routines: no effect here). The line of levels (level + old level for each
  class held, or with an old level below the human's first class level, joined by "/") at column 7, row 7, colour 15;
  the page parts `tpov_00aa:0791`, `:063d`.
- **Name:** the name prompt (`root:4f01`, 15 characters) until not empty and not starting with 1..9 (CS:06B6);
  the icon defaults `tpov_0075:38c5` (head 0x19A: halfling 3, female 9 / 7, male 5 / 0 by size; body 0x19B: cleric
  0x17, ranger 1, paladin or fighter 0x18, magic-user 0x1D, else 5); the icon editor `tpov_0075:3d36`; permanent
  abilities := current, 0x1A4 := 0x1A5 := 2.
- **The save question** (the name in it) No: freed. Otherwise the magic-user's spells `tpov_0075:21ee` (every magic-user spell of the
  table below level 4; with slots of levels 4..7 a fixed handful each; with 0x197 all), the starting items
  `tpov_0075:5478` (kind 1 fighter / paladin / ranger, 2 thief, 3 cleric, 4 other; six ids at DS:09B7 + 6·kind + d;
  a template from ITEM0 not starting with 0xFF becomes a 63-byte item at the list head; 0x35 &= 0xF8; 50 in 0x39 for
  slot 5 of kind 1 and slot 4 of kind 4; 0x34 := 1 except slot 4; then `tpov_00ec:0ebf`; the count 0x1A6 := 3 whatever
  was given), then the save `tpov_006e:0ad8(record, "")`.

## 3. The icon editor `tpov_0075:3d36` (GAME.OVR 0x17E16)

Ported whole: `PodIconEditor` (with the menu switch `tpov_0075:39a6` and the recolour map of `tpov_0075:3b04`); oracle
`tools/scripts/pod_icon_oracle.py`, 600 answer lists equal (builds, window kinds, menus, maps, the icon bytes after;
`PodIconEditorTests`). Curse's editor (`IconEditor`) on PoD's record: head 0x19A (0..13), weapon 0x19B (0..31), size
0x19D, colours 0x19E..0x1A3.

- **Start / again:** the six colour bytes, head, weapon and size kept; the icon built (`tpov_006e:07ff(0)`), the main
  menu, the icon copied into slot 12 (0x19C set to 12 for the build and put back), the preview `tpov_0075:3b04(slot,
  12, 1)` and `:3a62(1, 2)`, the labels (root:4b44 at (8, 6), (3, 10), (8, 12), (3, 16), colour 15).
- **Each answer:** `:3a62(1, 4)`, the horizontal menu `tpov_0108:1009` on the line DS:3191 + 0x2E·state (an empty
  title DS:278C); an answer the menu marks extended (DS:AAE6) is ignored, Escape included (the checks for an extended
  Escape inside the states are dead code). Then the preview `:3b04(slot, 12, 1)`.
- **States** (`:39a6(k)` sets the state and the window `tpov_0108:00cb(DS:09B7[k])`: 4, 2, 7, 3, 3; `:00cb(n)`
  writes the shown-word list DS:AB0E as 0..n, and `:39a6` drops a word from it: the colours drop Face (word 3) for
  the 1st colour and Hair (word 2) for the 2nd, the size drops the size the icon has (Large at 2, Small at 1). The
  menu shows only those words and answers the word's index: `PodIconEditor.Words`; DOSBox-X shows "Weapon Body Hair
  Shield Arm Leg Exit" and, at size 2, "Small Keep Exit"): main (Parts, 1st-color, 2nd-color, Size, Exit); Parts (Head, Weapon, Exit); colours (Weapon 0x1A3, Body
  0x19E, Hair and Face both 0x1A1, Shield 0x1A2, Arm 0x19F, Leg 0x1A0, Exit); Size (Small 1, Large 2, Keep, Exit;
  the icon rebuilt after each, twice after Small / Large); Step (Next, Prev, Keep, Exit; for a part the icon rebuilt
  after each; Keep reads the head / weapon back from DS:9CEE). A colour step changes the low nibble (1st) or the
  high nibble (2nd) mod 16; Keep keeps all six bytes, Exit puts all six back.
- **Exit** (main): the kept head, weapon, size and colours written back (what was not kept is dropped), the previews
  `:3b04(slot, 12, 1)` and `:3b04(12, slot, 0)` (the edited icon copied back), `tpov_0108:167d`, slot 12 released
  (`tpov_013e:0101(12)`), the question DS:1D4E (default Yes); any other answer starts again from the record; Yes
  releases slot 0x1C and ends.
- **The recolour** `:3b04(flag, dest, src)`: both frames of the icon in slot src copied to dest (root:9cac, the
  pointers DS:9DC4 + 8·slot); with the flag, a 16-entry map, identity but map[DS:6DDD[i]] := the low nibble and
  map[DS:6DDD[i] + 8] := the high nibble of colour byte i (1..6; DS:6DDD = 1, 2, 3, 4, 6, 7), applied to both frames
  (root:3051). `PodIconEditor.ColourMap`.
- **The preview** `:3a62(column, row, unused)` (push order; ported s176 lane M3, `PodIconPreview`, confirmed by
  `pod_icon_preview_oracle.py`, 200 cases): the backdrop blit root:3727(column·3, row·0x18, 0x0C, 0x18, 0, DS:3DC0,
  DS:8836), then `tpov_013e:04b3(column, row, 0, frame, kind)`: kind 0x1C frame 0 at the column and at column + 3
  (a byte), kind 0x0C frame 0 at the column and frame 1 at column + 3; then root:2d2d. Drawing: the Client's.

## 4. Modify `tpov_0075:2668` (GAME.OVR 0x16748)

Ported whole: `PodModify` (`src/GoldBox.Core/Game/PodModify.cs`), one input at a time, with the fewest hit points
`tpov_0075:441e` (its Constitution bonus `:439f` is `tpov_00aa:363b`'s), the most `tpov_00aa:3975` with the
Constitution adjustment `tpov_00ec:3d89`, and the magic-user's spells `tpov_0075:24e6` (forget) / `:21ee` (learn);
oracle `tools/scripts/pod_modify_oracle.py`, 900 cases equal (`PodModifyTests`; the page, the field drawing
`tpov_0075:2526`, `tpov_00ec:0ebf` and `tpov_0102:0000` trapped on both sides; Con kept at 3..19, where `:3d89`
answers).

- **Gate and test:** `tpov_00aa:3594` first; then the experience 0x172 must still be Create's (1,500,001, 750,000 or
  500,000), else the name and a refusal on the bottom line. The program also lets any character through
  when the third command-line parameter is a developer word (a developer switch; not ported, N).
- **Start:** DS:AB0C := 0xFF, DS:AE86 := 1 (in Modify); the page; the abilities, 0x1C, 0xB2 and the name kept for
  Exit; the HP field drawn unlit, Strength lit.
- **Fields:** 0..5 the abilities (Str, Int, Wis, Dex, Con, Cha at 0x11 + 2i), 6 the name, 7 the maximum HP 0xB2.
  Outside the name each step shows the window `tpov_0108:00cb(3)` and the horizontal menu `tpov_0108:1009`: word 0
  raises, 1 lowers, 2 Keep, 3 Exit; when it hands back an extended key (DS:AAE6) Down / Up move (wrapping, DS:AB0C :=
  0xFF), Home takes the clicked field DS:AB0C when the mouse is on (DS:C5C5), Escape is Exit. On the name the raw keys
  (root:6887): '1'..'9', '\' are the keypad's (DS:5364; '\' 0x37) and extended, 0 reads the extended key, Escape
  becomes 0; Backspace deletes before the cursor, 0x20..0x7A type over it (15 at most, the string grows with a space),
  extended Delete (0x53) deletes at it; raise / lower move the cursor (wrapping). A raw key that is not extended runs
  the menu step with the last menu answer (always a key code by then: harmless).
- **Raise / lower an ability:** SotSB's (exceptional Strength first when lowering an 18/xx; raising past the race
  limit at 18 adds to 0x1C up to the cap for a fighter, paladin or ranger), the race limits DS:6EF7 + 16·race and the
  class minimums DS:708F + 6·class; Wisdom resets the cleric's slot 0x17D to 1 when set; Constitution caps 0xB2 at
  the most HP (lowering) or raises it to the fewest (raising), 0x1FC := 0xB2, and redraws field 6 (the name; the
  program's choice). HP: ±1 within the fewest / most; 0x1FC := 0xB2.
- **After each step:** `tpov_00ec:0ebf`, the page part `tpov_00aa:0791`, the field lit.
- **The field drawing** `tpov_0075:2526(lit)` (ported as `PodModifyField`, removed s203 for the shell's page; oracle
  `tools/scripts/pod_modify_field_oracle.py`, 300 cases): fields 0..5 `tpov_00aa:0ae5(field, lit)`; 7
  `tpov_00ec:0baa(record, 0x1F, 3, lit, 0)`; 6 lit: the row blanked (root:4afb(length + 1, 1, 0, 1)), the name at
  column 1 row 1 colour 13, the character under the cursor (record byte cursor; a space as CS:2524 '%') at its column
  colour 15; 6 unlit: the name colour 10.
- **Exit / Escape:** the abilities, 0x1C, 0xB2 and the name back; 0x1FC := 0xB2; `tpov_00ec:0ebf`.
- **Keep:** `tpov_0102:0000`; a magic-user forgets every magic-user spell and learns Create's (section 2); the rolled
  HP 0x17C := 0xB2 − (Σ `:3d89` × level, the ranger's + 1, past the name level × (name level − 1); a byte) div the
  classes, divided unsigned in the program (an original bug for a low-Con multi-class, fixed: `original-bugs.md`);
  permanent abilities := current; DS:AE86 := 0.
- **The fewest HP** `:441e`: per class below its name level its level (ranger + 1) and level × the Con bonus; past it
  cleric 2·o + 9, fighter / paladin 3·o + 9, ranger 2·o + 11, magic-user o + 11, thief 2·o + 10 (o = level − name
  level + 1; the druid nothing) and (name level − 1) × the bonus; a bonus sum below 1 is dropped; div the classes.
- **The most HP** `tpov_00aa:3975`: (sides DS:6DD7 + `:3d89`) × levels below the name level (ranger + 1 level), past
  it 2 / 3 / 1 a level (ranger one more die); a dual class's levels count from 0x139; div the classes of the current
  line.

## 5. Train `tpov_0075:4638` (GAME.OVR 0x18718)

Ported whole: `PodTraining` (`src/GoldBox.Core/Game/PodTraining.cs`); oracle `tools/scripts/pod_train_oracle.py`,
1200 cases equal (`PodTrainingTests`; the class recalculation `tpov_0102:02f5` trapped on both sides).

SotSB's routine (`sotsb-town.md` section 8) on PoD's record, with these differences:

- **No hall.** There is no hall class mask (SotSB's [DS:67CA] + 0x550) and no free training (SotSB DS:8DBC); the
  wrong-class refusal is gone. Before anything, the start menu's Train asks the one-line menu `tpov_00aa:3594`
  (SotSB's gate `tpov_0100:40c8`): its second word ends Train.
- **The creation flag DS:AE87:** Create (`:06df`, section 2) sets it to 1 and DS:AE84 to 0 and calls Train until
  DS:AE84 is set (`:1f20`–`:1f40`; Ghidra's decompile of Create stops at the first string copy, so the xrefs miss
  these writes). In that mode there is no gate, page, question or learn list.
- **Status:** record 0x1ED ≠ 0: the bottom-line refusal (root:54b0, text, colour 14), in both modes.
- **The raise.** For each held class k (level byte 0x151 + k ≠ 0; the last one's level is kept): skipped at the race
  limit (race byte 0xAD: 0 elf, 1 half-elf, 2 dwarf, 3 gnome, 4 halfling, 5 human; SotSB's tests with its codes less
  one; level 40 for every race) or when the experience (long 0x172) is below `XP(k, level + 1)`. Otherwise the class
  bit DS:6DB9[k] is **added** (a byte add: cleric and druid share bit 2, so both together add bit 4, the thief's), and
  the cap becomes one below `max(XP(k, level + 2), XP(j, level_j + 1) for every held j)` when the experience reaches
  that and it is above the cap so far.
- **At the start menu** the raised class with the highest `XP(k, last + 1)` (the last held class's level, as SotSB)
  joins again with its cap at `XP(k, last + 2)`; then the experience is cut to the cap (the program cuts before the
  question; the engine only on Yes, as SotSB, decided s156: `original-bugs.md`).
- **Nothing raised:** DS:AE84 := 1; at the start menu the not-enough-experience refusal on the bottom line.
- **Page and question:** root:1637(22, 38, 1, 1) clears the window; `tpov_00ec:1c22` the name (row 4, column 4);
  root:4b44 the header after the name (column name length + 4, row 4, colour 10), then per raised class a line
  at column 6, rows 5.. (the new level, the first line worded apart from the others, then the class name DS:0E57 + 27·k);
  `tpov_0108:2254` the training question with the default key DS:5362; any other answer ends Train;
  `tpov_00ec:1aac` the congratulation.
- **Level-up:** count the held classes, each raised one +1; 0x17B := 0; the class recalculation `tpov_0102:02f5`;
  at the start menu the learn list `tpov_00aa:30f3(more, picked, 4, 4)` when the magic-user level 0x156 rose or the
  ranger level 0x155 is above 8 (again while it has spells and none was picked; the spell i sets 0xB2 + i), and when
  `tpov_0102:0c12` (a human whose first held class level is above 0x139, the level at the class change) the ranger's
  effect 0x69 (old ranger level 0x15C ≠ 0) and the paladin's 8 (0x15B ≠ 0) are added when missing
  (`tpov_00ec:27c1`, `tpov_00e2:13e5(0, 0xFF, 0, id, record)`).
- **Hit points** when 0x139 < 0x138: `tpov_00aa:36ba(1, count, mask, record)`: SotSB's roll (two rolls of the
  class's dice DS:6DD0 / DS:6DD7 at level 1, 1 die after, the better kept; at or above the name level DS:6DC9 a fixed
  3 / 2 / 1), the Constitution bonus `tpov_00aa:363b` (DS:719C[Con], fighters, paladins and rangers +1..+5 from 17),
  both divided by the classes held; rolled HP 0x17C and maximum 0xB2 grow, the current 0x1FC keeps its distance
  below 0xB2 (0 when negative). No class held: 0x1FC, 0x17C, 0xB2 := 0 (PoD's guard; SotSB divided by zero). The
  summed Constitution bonus is divided unsigned (an original bug, fixed: `original-bugs.md`). The lowering path
  (first argument 0, a drain; s176 lane M2, `PodTraining.HitPointsLower`, oracle `tools/scripts/pod_hp_drain_oracle.py`,
  600 cases): the same rolls and division; 0x17C loses the dice part (0 when not above it); 0xB2 loses dice +
  Constitution part, but at least down to the most hit points `tpov_00aa:3975` (`PodModify.MaxHp`), not below 0;
  0x1FC keeps its distance below 0xB2. The routine's stack order is (record, mask, count, flag): Ghidra lists it
  reversed.
- **Can train:** 0x1EC := `tpov_00ec:38fa`: the first held class below 40 not at its limit (the table DS:7CDE[race ×
  7 + class], then exact tests) whose next threshold is above 0 and reached.

The experience table `tpov_0102:12d1(record, level, class)`: 0x7FFFFFFF from level 41; levels 0..11 the longs at
DS:71AE + 0x12D·class + 4·level; levels 12..40 the level-11 cell plus (level − 11) × the long DS:6EDB + 4·class.

## 6. The spell slots `tpov_0102:0000` (GAME.OVR 0x38078)

Ported whole (s176 lane M2): `PodLevelStats` (`Recalc`, `ClericSlots` `tpov_0102:0594`, `ClassLevel`
`tpov_0102:1276`, `MageCut` `tpov_0102:06d7`); oracle `tools/scripts/pod_level_stats_oracle.py`, 600 records with
items, the routines run whole (`PodLevelStatsTests`). The 0x1B slot bytes from 0x17D cleared; per class with a level
(capped at 0x1D; the former level 0x158 + k when higher and the human's class change is behind it): cleric the slots
DS:71D4[9·level + i] with the Wisdom bonuses (Wisdom above 12, 13: first-level slot + 1 each when not 0; 14, 15 the
second; 16 the third; 17 the fourth; below 17 slot 6 cleared, below 18 slot 7) and every cleric spell of the table
DS:651A + 16·k (class 0) whose level has a slot known (0xB2 + k := 1); paladin above 8 adds DS:755B[9·level + i] to
0x17D..0x180 and learns the cleric spells; ranger above 7 adds DS:7688[...] to 0x186..0x188 and 0x18F..0x190 and learns
the druid (class 1) and magic-user (class 2) spells with a slot; magic-user adds DS:77B5[...] to 0x18F..0x197, then
Intelligence below 12, 14, 16, 18 clears 0x194..0x197. Last, each readied item (0x34) of type 0x81 (0x3E) doubles
slot 0x193. Byte adds throughout.

## 7. Not ported here

- **The stat recalculation** `tpov_00ec:0ebf` (353 instructions): the item walk (count 0x1A6, weight 0x1E1 + coins
  0x14B..0x14F, readied items into the slot pointers 0x1AB.. by DS:94D6[type·16] (9: two hands 0x1CF / 0x1D3), the
  item types 0x1E (0x1D7) and 0x0C / 0x4A (0x1DB), the bulk 0x1DF), the damage dice copies 0x1F6..0x1FB, then
  `tpov_00ec:14de`, `:167a`, `:1712` (no weapon), the effects pass `tpov_00ec:0029`, per readied item `:0226` and
  `:02ae`, `:12e6` (movement 0x1FD), the AC sum into 0x1F2 and 0x1F3. It reaches the effect and item handlers
  (lanes E and the items' lane); its callers here (Create, Modify, the import) take it through their interfaces.
- **The menu unit** `tpov_0108`: ported in section 9 (s176 lane M3); the mouse-click pairs stay N there.
- **The ability line** `tpov_00aa:0ae5(lit, ability)` (read s176 lane M2): drawing only (no record
  write, no Random): the row 9 + ability cleared (root:1637), the value (`tpov_00ec:142f`) and the line drawn
  (root:4b44) in colour 13 lit, 10 unlit; Strength 18 adds the exceptional "(nn)"; a current value unlike the
  permanent one adds the permanent. With the page `tpov_00aa:0041`: the Client's character page.

## 8. DOSBox-X checks (s176 lane M2)

`PodStartMenuScreenTests` on the text cells of DOSBox-X screens (EGA, display :64; recipe in
`tests/fixtures-private/pod/dosbox-v1.10/README.md` "start-menu"; cells read with `tools/scripts/pod_screen_cells.py`,
the font 8X8D0 block 201, which folds case): the party menu's list with no party (5 commands), with a party (9), with
$0030 set (11), at column 9 from row 12; Create's lists (race, gender, the human's classes, the fighter's alignments)
at column 3 from row 3 under their "Pick" label; the icon editor's labels ("old" (8, 6), "ready action" (3, 10),
"new" (8, 12), (3, 16)) and its five menu lines with the shown words; Add's source line and the "* " mark; Modify's
name field lit (colour 13, the cursor's character 15) and unlit (10). All equal. The page after the roll (human
fighter: level 14, 1,500,001 experience, 200 platinum, movement 12) and the Modify line ("Modify : Add Subtract Keep
Exit") are captured (`c_page`, `mo_4`) but not compared (the stat recalculation `tpov_00ec:0ebf` is not ported).
Train: slot A's first member (a half-elf fighter / thief, 8 / 13) with 9,000,000 experience and `$0030` set: the page
"NAME will become:" at column 4 row 4 and "a level 14 thief" (the fighter at its race limit) at column 10 row 5,
as `PodTraining.Check` / `Lines` give; Yes: the current HP + 1 (past the thief's name level, 2 divided by two
classes), as `PodTraining.Train`. Train's refusal line (s176 lane M3, game speed `$0012` raised to catch it): the not-enough-experience text at
column 0 row 0x18 in colour 14 on 0 (root:54b0(text, 14, 0): the row blanked, the text, the delay global byte 0x11
× 100 ms (root:550a), the row blanked), equal to `PodBottomLine` (`PodMenuScreenTests`).
Since s208 (step 18f) `PodStartMenuScreenTests` compares the party menu's and Create's lists as text in order, with
no row or column (the positions above are the program's; the shell's layout is its own, s193), and Train's page by
its words; the Add check (fixture text only) was retired.

## 9. The menu unit `tpov_0108` (s176 lane M3)

Core screen models (`PodMenu`, `PodYesNo`, `PodListWindow`, cells `PodScreen`; the globals `PodMenuState`), confirmed
whole under emulation: `tools/scripts/pod_menu_widgets_oracle.py` runs the program's `:1009`, `:2254` and `:1d45` with
ReadKey scripted, the draws logged (root:4b44, root:49cf, root:1637) and the time-out clock; 300 menus, 300 yes / no
and 300 lists, all equal (`PodMenuWidgetTests`; 42 lists whose lit row falls on no node are left out, see 9.4).

**Draw calls.** root:4b44(column, row, ink, paper, text) and root:49cf(column, row, ink, paper, count, character,
fold): read in root:5827, the EGA glyph write (write mode 2: the glyph's bits take the first colour, the rest the
second). Fold: the character upper-cased, modulo 64 (the font's 64 glyphs). root:49cf draws nothing for a column past
0x27 or a row past 0x18 (tested once, at the first cell); root:4b44 nothing for a column or row past 0x27.
root:1637(column 1, row 1, column 2, row 2) clears the rectangle to colour 0. Colours (set once by the start-up
`tpov_0079:01d1`): DS:AB36 = 10 (words), DS:AB37 = 13 (prompt, list labels), DS:AB38 = 15 (hotkeys, lit entries).

### 9.1 The word table and the shown words

DS:AB0E holds 20 slots (word index, hotkey). `:00cb(n)` fills the 40 bytes with 0xFF and shows words 0..n (**n
included**: `:00cb(1)` shows two); `:00ab(count, word)` puts a word in slot count and counts on (hotkeys are not
cleared: a slot past the shown ones keeps an earlier menu's hotkey). `:0e07` (the menu's entry) walks the caller's
words (a word starts at a capital or digit and runs to the next one): the word whose index is the next slot's gets
the slot's hotkey (its first character) and is copied with what follows it; a trailing space is dropped. Slots must
be in rising order.

### 9.2 The horizontal menu `:1009`(prompt (40), words (255), keypad, animate)

1. The shown words W (9.1); two rows when W holds '@' (`Pos`): the words on rows 0x17 and 0x18, else row 0x18.
   DS:AAE6 = 0. `:0135` parses W: an entry starts at each capital or digit and ends two characters before the next
   (one separating space assumed), the last at W's end; at an '@' the current entry number is kept (the entries on the
   first row). Entries beyond 20 would run into the frame (no menu has them).
2. DS:AAE5 (the lit entry, kept between menus) past the count or 0 becomes 1.
3. The prompt at column 0 row 0x18 in DS:AB37 when not empty; `:025a(lit)` draws W from column = the prompt's length:
   the lit entry's characters ink 0 on DS:AB38 (when DS:AB38 is not 0), a capital or digit ink DS:AB38, the rest ink
   DS:AB36, one glyph each; an '@' clears its row's rest to column 0x27 and starts the next row at the same column; the
   last row's rest is cleared when it ends at or left of column 0x27. **The prompt stays on row 0x18 for two rows.**
4. The wait loop: with the animate flag (forced off by DS:AA15) the frames of the loaded picture (`PodMenuFrames`,
   oracle "frames" cases): a frame DS:AA34 above 0 is drawn first (`tpov_0111:00a8(3, 3, flag, frame)`) and the flag
   drops when the last frame DS:AA33 is below 2; each pass with the flag and DS:AA33 above 0, once DS:AA16 + frame
   tenths (× 10 GetTime hundredths) have passed since the last turn, the next frame (past DS:AA33 back to the loop
   frame DS:AA32) is drawn and the turn time restarts; a frame whose delay byte is 99 stops the animation (this closes
   `VgaAnimation`'s open question on DS:AA16); with DS:AA08 the four colour cycles (`VgaPictures`, PoD
   `:1240` / `:1309`); with DS:AAE8 / AAEA set, the answer DS:AAEC once that many hundredths have passed (the timer
   starts at the menu's entry).
5. Keys (root:6977 / root:6887; the Client's input):
   - **Extended** (0 then the scan code): the answer is the scan code with DS:AAE6 set; with two or more entries Left
     (`:0d0f`, first to last) and Right (`:0d42`, last to first) move the lit entry and the menu reads on; Up / Down on
     two rows `:0d75` (Up and Down alike: from row 1 to + per-row, kept within the last entry; from row 2 to − per-row,
     kept within the first row's last) and reads on. With one entry the arrows answer.
   - **Escape**: 0x1B with DS:AAE6 set.
   - **Return**: with the mouse off `:043c`, the lit entry's first character (0x0D when 0), DS:AAE6 = 0; with the
     mouse on, the click (9.5).
   - **Any other key** upper-cased (root:9e51): when the table holds it as a hotkey (`:0f5d` ≠ 0xFF), each
     character of W equal to it lights the entry starting there and answers. Not answered and two or more entries:
     '4' / '6' as Left / Right; '2' '8' 'H' 'P' on two rows as `:0d75`. Then, with the keypad flag, '1'..'9' and '\'
     answer as extended keys (DS:5364: 0x4F 0x50 0x51 0x4B 0x20 0x4D 0x47 0x48 0x49; '\' 0x37), **after the move**:
     '4' moves the lit entry and answers 0x4B.
6. The answer: the time-out's DS:AAEC, else `:0f5d`: with DS:AAE6 the key, else the word index of the **first** slot
   whose hotkey is the key (0xFF none; Return on an entry without a slot answers 0xFF). With two words of one hotkey
   the first slot answers while the lit entry ends on the last. The keyboard is flushed (root:6a11).

### 9.3 Yes / no `:2254`(text, lit)

DS:AAE5 = lit + 1, `:00cb(1)`, then `:1009(text, DS:2B64 "Yes No", no keypad, DS:C584)` until the answer is 0 or 1;
Escape, arrows and the rest ask again. Callers compare with DS:5362 (0) / DS:5363 (1).

### 9.4 The vertical list `:1d45`

Arguments: prompt, words, left, top, right, bottom, the list (0x2E-byte nodes: text +0, label byte +0x29, next
+0x2A), the Exit flag, the last caller word, and pointers to the redraw byte, the index and the result node.
- An empty list: index 0, no node, DS:AB06 / AB07 = 0x7F / 0x80, answer 0, nothing drawn.
- DS:AB06 / AB07 = left / right (the mouse's columns). Rows = bottom − top + 1; the leading labels counted. The top
  DS:AAE3 (kept between lists): 0 when the list fits; lowered to the index (redraw); 0 when past the length (redraw).
  Then the index is stepped down and back up (`:1c80(0)`): it moves up past empty and label rows (`:1ac4`, at most a
  window of tries, wrapping from the window's top to its bottom). With the redraw byte set, `:1726` draws the rows;
  the byte is cleared.
- `:1726(first)`: DS:AAED..+0x18 = 0xFF, the window cleared, then from node `first` while the row is within the
  window: DS:AAEC + n = the row (the mouse's row table), the text at the left column in DS:AB37 (label) or DS:AB36, the
  rest of the width filled with spaces (ink 0, paper 0).
- The loop: DS:AAE7 = 0; `:192d` lights the index's row (its text from the first to the last non-space character,
  `:189b` / `:18e7`, ink 0 on DS:AB38); the words get " Next" when rows lie below the window, " Prev" when the top
  is past the leading labels, " Exit" with the flag, each added to the table (`:00ab`) after the caller's slots as
  last + 1, + 2… The menu `:1009(prompt, words, keypad, 0)`. A word answer past the caller's (counted as the table's
  non-0xFF slots when `last` ≠ 0xFF) becomes PgDn (Next), PgUp (Prev) or Escape (Exit) with DS:AAE6 set. `:19cb`
  unlights the row (ink DS:AB36, **labels too**). Extended: Up / Down `:1c80` (a row, wrapping inside the window, never
  scrolling), PgUp / PgDn `:1be8` when Prev / Next are shown (a page: the top ± rows kept within 0 .. length − rows,
  the index at the same row, then past labels, redrawn), keypad '+' (0x4E) a page down always, Escape / 0x45 / 0
  answer 0x1B with no node; anything else reads on. A word: `:1cfe` the node under the index, the answer the word.
- Dead code: the second 0x50 test (a page up) and the DS:AAE5 step at `:1f2f`–`:1f44` (both flags are cleared just
  before). The Exit word's index is compared without the flag: with the flag on it is set on every pass; with it off it is
unwritten stack (whatever the frame held), which the model takes as no match.
- (Machine artifact, s193.) A lit row on no node (an index below the list's end when the window has only labels or empty rows) reads the
  text through a nil pointer (memory 0000:0000); not reached by the game's callers that we know of, left out.
- Mouse (N, the Client's own): with DS:C5C5 and DS:AAE7 a click on a row of the row table lights that row (the same
  row again accepts it, `:1cfe`).

### 9.5 Mouse helpers (N)

Return with the mouse on (DS:C5C5) tries, in order, the click pairs (a test, then the key the click stands for) on
the cell (DS:C5C7 / 8, DS:C5C9 / 8): `:048a` / `:050c` (a click on the party list's rows: that member current, key
0x48), `:0679` / `:06d2` (the combat map: the direction from the current combatant through root:6f37), `:07cc` /
`:081e` (the 3D view: the click grid DS:5349, 11 a row; on the area map the direction), `:093e` / `:09a6` (the
overland map: the direction from the party, global bytes 0x24 / 0x25), `:09f0` / `:0a29` (a click at or below the menu's
first row: the column less the prompt's length, + `Pos('@')` on the second row of a two-row menu, picks the entry
under it, its hotkey answers; DS:AAE7 = 1 when it was not the lit one), `:0b84` / `:0bae` (with DS:AE86, set by Modify
`tpov_0075:2668`: row 1 columns 1–0x10 the name (DS:AB0C = 6), row 3 columns 0x1F–0x21 the hit points (7), rows 9–14
columns 5–9 the abilities (row − 9); the answer Home 0x47 extended; elsewhere reads on), `:0c51` / `:0c90` (a column
within DS:AB06..AB07 and a row at or below a listed row of DS:AAED: DS:AAE7 = 1, answered as Return, `:043c`); else on
the 3D screen (DS:880C = 5) a click above row 0x17 answers 'T' (two rows) or 'M' when the prompt is "Aim:" (CS:0FC4),
else with two or more entries the key becomes Escape with DS:AAE6 set but the menu reads on (not finished), with one
entry it finishes on Return's 0x0D (`:0f5d`: 0xFF unless a slot holds 0x0D).


## 10. The game start-up `tpov_0079:01d1` (s176 lane M3)

`PodStartUp.Run` (removed s194) (DS and the global area, the far calls through a host hook), confirmed under emulation:
`tools/scripts/pod_startup_routine_oracle.py` runs the routine with its far calls trapped (four runs: video modes 0, 1, 2 with
mouse and joystick off, mode 0 with both on), the uninitialised DS filled first so every write shows; every changed
byte (GetMem's nine pointers aside), the global area's first 0x40 bytes, NumLock and the calls in order are equal
(`PodStartUpTests` (removed s194)). In order: the palette DS:09D6 (16 × 3) copied to DS:D51E, DS:D81E + i = i; the palettes set
(root:3acd ×2, root:3b54); **NumLock on** (0040:0017 | 0x20: the keypad sends digits, which `:1009` turns into
directions); the keyboard (root:986e); with the mouse DS:C5C4: DS:C5C3 = 1, C5C6 = 0, the driver's set-up root:6dd0, and
when still on DS:C5C2 = 1, the handler DS:7D0E, the range (root:6e99, root:6e42: DS:C5C2 = 1 when the reported width
is under 0x141), the cursor at 160, 100 (DS:C5C7 / C5C9), C5CB = C5CD = 0; the joystick centre DS:C60D / C60F = 160,
100; GetMem 0x400 (the global area DS:87F8), 0x1E00 (DS:87FC), 0x588 (DS:9D86), 0x924 (DS:A9E6), 0x400 (DS:A9EA); the
record lists root:35d4; fills (DS:884E, 88F6, 8B96 zero, DS:8A46 0xFF); the screen row tables (mode 0: DS:8F86 +
2·y = 40·y; mode 1: DS:9116 + 2·y in four banks 0xB800 / BA00 / BC00 / BE00, 10 bytes a group of four; mode 2 none);
GetMem 13000 (DS:92C2), 0x1800 (DS:92C6); the global area zeroed with **0x26 = 3, 0x21 = 1, 0x15 = 0, 0x38 = 10,
game speed 0x11 = 4, party size 0x1F = 0**; the position DS:A9F3..A9F5 = 7, 13, 0; the colours DS:AB36..38 = 10, 13,
15; DS:880A = 0x8000, DS:880C = 4, DS:AAE3 = DS:AAE5 = 1, DS:B012 / B013 = 0xDB / 0xE8, DS:AAD5 / AAD6 / AADB = 0xFF,
DS:92CA = 0xFF, DS:92A6 = DS:92AA = DS:AEF0 = DS:8810 = DS:8815 = 1, DS:FB7A = 1 and a list of zeroes; the font
(root:496c), root:5754, the symbol blocks (`tpov_017e:004b` (0xCA, 1), (0, 2)); the ITEMS file (0x810 bytes into
DS:94D6, root:1f82 / 5f66 / 9a37 / 9b22 / 9ab8, root:5f66's answer into DS:8228); DS:D92A zeroed (0x21F6 bytes);
`tpov_00bb:6dfb`, `tpov_007c:32f6`; GetMem 0x10DE (DS:9CFF), the loader `:0024`, GetMem 0x2328 (DS:FB62), `:0121`.

## 11. Screen lines of root segments 0142 and 047F (s176 lane M3)

`PodScreenLines` (removed s194) (calls in push order), confirmed under emulation (`tools/scripts/pod_root_lines_oracle.py`,
`PodScreenLinesTests` (removed s194), 305 cases): `root:15e7` / `root:160f` (mouse off, root:1637 clears (1, 1)–(0x26, 0x16) / (0x26,
0x10), the frame root:14e6, mouse on); `root:56f7(a, b, c, d)` = root:5524(a, b, c, d, 0) (the box blank, not ported:
Curse's `root:580e`); `root:578d` the bottom row blanked (0, 0x18, 0x27, 0x18); `root:5715` keyboard flushed, the key
prompt root:531e(0, 15, DS:0E12), bottom row blanked; `root:5754` row 0x18 blanked from column 0x15, the loading line
(CS:0F4E, 21 characters) at (0, 0x18) in colour 10; `root:57e0(width, s)` spaces in front until the width (s kept to
40 each time: a width past 40 never ends, no caller asks for it). The rest of 0142 is `PodFrame` (root:1420, :14e6,
:14f4, :1519, :153b, :1557, :159b; :1637 in VGA) and `PodScreen` (root:1637 in EGA); `root:17d5` is empty. Of 047F,
`root:5996` is the VGA glyph write (glyph bits ink, the rest paper: `PodScreen` covers it; machine level, N) and
`root:4b44` / `root:49cf` / `root:4afb` are `PodScreen`'s "text" / "glyph" / "blank"; `root:54b0` / `root:550a` are
`PodBottomLine` (section 8).

## 12. Text input of root segment 047F and the remaining root rows (s176 lane M4)

`PodInput` (removed s194) (`src/GoldBox.Core/Explore/PodInput.cs`), fed one ReadKey byte at a time; confirmed under emulation
(`tools/scripts/pod_input_oracle.py`, fixture `pod/program-v1.10/input.json`, `PodInputTests` (removed s194)). The routines run in
their own segment 047F (base 0x47F0): CS:070F is the one-space string, CS:09EA the digit set, CS:0B0E {Return, Escape}.

- **Line input `root:4f01`(result, prompt, fg, bg, maxLen)** (string[40] function; `PodLineInput` (removed s194), 300 cases): row 24
  blanked (`root:4afb`(0, 24, 0, 40)), the prompt (string[40]) at column 0 in fg on bg, column c := the prompt's
  length. Each round: the cursor `root:4afb`(c + 1, 24, 15, 1); CRT ReadKey (`root:771d`). A 0 reads a second byte
  mapped 0x47 '7', 0x48 '8', 0x49 '9', 0x4B '4', **0x20 '5'**, 0x4D '6', 0x4F '1', 0x50 '2', 0x51 '3', 0x52 '0', else 0
  (0x20 is Alt+D's scan code, not the keypad 5's 0x4C: Alt+D types a 5, the keypad 5 nothing; NumLock is on at
  start-up, so the keypad gives digits anyway). With n the text's length: space added when 0 < n < maxLen; '!'..'z'
  when n < maxLen; each drawn at c + 1 in 15 on 0 (`root:4b44`), c + 1; Backspace (8) with n > 0: the last character
  dropped, `root:4afb`(c, 24, 0, 2), c − 1; any other key nothing. Ends after Return, Escape, or any key when the demo
  flag DS:880E is set. Then row 24 blanked, trailing spaces cut, UpCase (a–z), the answer cut to 40. **Escape returns
  the text typed**, not an empty one. Callers: Create's name (`tpov_0075:20c4`: prompt CS:06A5 of the unit, 13 on 0,
  15 characters), the number input, three others (OVR 0x0BF2 ECL, 0x37C8 copy protection, 0x11682 files).
- **Number input `root:51fa`(prompt, fg, bg, maxLen)** (longint; `PodNumberInput` (removed s194), 200 cases): the line input, its
  answer cut to string[10]. Empty: 0. Else the digit check with the global byte DS:B16D as its index (1 up, stops at
  the first non-digit; left one past the last checked; not written for an empty answer) and Turbo Pascal's Val: a
  code ≠ 0 (past 2,147,483,647: Val's overflow, code 10) or a value below 0 asks again (the prompt redrawn). One
  caller in GAME.EXE and GAME.OVR, the ECL unit (OVR 0x0B8B, INPUTNUM): the money screens use their own amount
  input `tpov_00b5:019b`, so there is no money-screen capture of this routine.
- **Key prompt `root:531e`(fg, bg, prompt)** (`PodKeyPrompt` (removed s194), 100 cases): row 24 blanked, the prompt (string[40]) at
  column 0 in fg on bg, keys (`root:6887`) until one of CS:0B0E; with DS:C5C5 (that key came from a mouse button:
  cleared by each `root:6887`, set by its `root:67e8`) the mouse state `root:6e42` polled until no button is down. The row is left drawn; nothing returned. `root:5715` (the
  page prompt, `PodText.PagePrompt`) calls it with (0, 15).
- **Box blank `root:5524`(x0, y0, x1, y1, colour)** (`PodInput.BoxBlank` (removed s194), 100 boxes, the whole A000 segment equal):
  VGA (DS:8834 = 2): pixel rows y0·8 .. (y1 + 1)·8 − 1, (x1 − x0 + 1)·8 bytes each from y0·0xA00 + x0·8 (FillChar).
  EGA (0) is `root:48a7` on both pages, Tandy (1) the four banks: the engine's own drawing (N). Its one caller is
  `root:56f7` (colour 0).
- **The row blank `root:4afb`**(column, row, colour, count): nothing past column 39 or row 24, else `count` spaces in
  colour on colour (`PodInput.Blank` (removed s194)). `root:4c88` / `:4bd3` / `:4c4e` are `PodText.Print` (lane B2, section 8 of
  `pod-art.md`).
- **The key read with a mouse or joystick, `root:6887`** up to its control keys (`PodInput.KeyWhileBusy` (removed s194), 200 cases):
  DS:C5C5 := 0; a key waiting is read; else with the mouse (DS:C5C4) or joystick (DS:C60C) the nested reader runs
  until a key waits or the device answers: mouse `root:67e8` (buttons 1 Return, 2 Escape, DS:C5C5 := 1), joystick
  `root:6735` (`root:72ed`: a direction below 8 is the keypad digit DS:7D72 = 8 9 6 3 2 1 4 7, else button 1 Return,
  2 Escape); then a waiting key is read over it. Other mouse buttons (3) or a joystick with no direction and a third
  button value end the wait with **no key**: the routine returns its key byte unset (stack leftover; machine artifact, s193); the
  Client maps its pad and mouse itself.
- **Str of a byte `root:57a2`** (`PodInput.Str` (removed s194), all 256 equal). `root:5887` is the glyph routine's Tandy pixel
  write (DS:8834 = 1): N, the engine draws EGA / VGA.
- **Files, root 05C3** (`GoldBox.Data.Module.Pod.PodFileOps`, test on a scratch folder): `root:5da4`(name) erase when
  present (`root:618e`, FindFirst attribute 0), `root:5df3`(name, new) rename when present (the vault's
  `tmpVault.dat` onto `VAULTx.DAT`; DOS refuses a rename onto an existing name, I/O checks off).
- Placed without code: `root:73f0` (unit init: the developer word DS:C5A6 := DS:3D41, string[20]; only the
  left-out developer switches read it); `root:6a2e` the key poll in the placement `tpov_0065:184c` (a key dropped);
  `tpov_0049:0000` the copy protection's string helper (left out); empty routines `root:5822`, `:5bf9`, `:5c22`,
  `:6b69`, `tpov_0043:0018`, `tpov_0046:027b`; `root:6a47` has no direct caller (a retry loop through the pointer
  DS:C59B with a 4,000 Hz beep for 20 ms: a device driver's output routine, N). The library's inner entries
  `root:9024`, `:927a`, `:9473`, `:977f` go with their owners.

**DOSBox-X** (display :64, EGA, 10000 cycles; fixture `pod/dosbox-v1.10/start-menu/name_input_row24.bin`):
Create's name prompt, row 24 pixel for pixel after: the prompt; "tes"; a space; two Backspaces; "a b" (answer
"TEA B"). The number input (only the ECL's INPUTNUM) and the key prompt (disk prompts, the page prompt) were not
reached on screen; the oracle runs them whole.

**The refusal line's delay** (`root:54b0` → `root:550a`: Delay(global byte 0x11 × 100)). Read: nothing clamps the
speed. The load `tpov_006e:2001` reads the 0x400-byte global area whole (BlockRead into [DS:87F8]) and writes no
+0x11; start-up and the reset `tpov_0079:08a7` set 4, the demo 9, the speed menu `tpov_006b:15fa` keeps 0..9. Delay
`root:76ac` is Turbo Pascal CRT's: per millisecond DS:FB82 turns of a 3-instruction loop (`root:76cf`). The CRT
initialiser (`root:7487`–`:7497`) counts the turns of one BIOS tick (55 ms) in CX from 0xFFFF and stores the count ÷
55; the count is a 16-bit loop counter, so past 65,535 turns a tick it stops there and DS:FB82 tops out at 1,191.
At DOSBox-X's 10,000 cycles a tick is about 550,000 instructions, 183,000 turns: the counter runs out, a
"millisecond" is 1,191 × 3 ≈ 3,570 instructions ≈ 0.36 ms, and Delay(4000) lasts about 1.43 s (lane M3's speed-40
line went by in under 1.5 s); at 3,000 cycles (about 55,000 turns a tick) the delay is true. The calibration's cap on
fast machines. A machine artifact (rule (b)):
the port keeps speed × 100 ms (decision s123, fight holds).
