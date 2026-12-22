# Secret of the Silver Blades: the program's start (DOS v1.3)

Status: read s156 (`sotsb13`, the expanded START.EXE; addresses `root:off` / `tpov_NNNN:off`, DS:xxxx = image
0xDE20 + xxxx). Texts are named by catalogue key (`SotsbTextCatalog`), never quoted. Checked against DOSBox-X on Xvfb
(EGA, 3000 cycles, `sotsb_dosbox_game.py` folder): the title menu, the start menu with and without a party, Down,
Add's source question; the Client's frames equal on rows 1–22 and row 24 by a dark / light mask of each pixel (not by colour) (the window frame's art
differed then: the Client drew PoR's braid; the shell draws one frame for every game since s201; SotSB's
own symbols: `root:19d0` / `root:1a90`, section 6; s173 read `root:19d0`: the rows 0 and 23 of symbol 0x137 and the
sides 0x134–0x136).

Code: Core `SotsbStartMenu`, `SotsbAddSources`, `SotsbTitle`; Data `PorModuleCache` (`sotsb-`), `PorGame.EnterSotsb`;
Client `PartyMenuFlow.Sotsb` (`SotsbMenuHooks`, `SotsbRosterFiles`), `SotsbTitleScreen`, `ClientAudio.Sotsb`
(title music). Tests `SotsbStartMenuFlowTests`, `PorModuleCacheTests` (SotSB), `SotsbSaveGameTests` (the area jump).

## 1. Main program (root:008b)

After the unit initialisers, the start-up `tpov_00a1:0027`. Then:
- ParamStr(1) compared with the word root:0000 (`PartyMsg.StartWord`): equal sets DS:67C5 = 1 and skips the title;
  else the title `tpov_0047:0571` (section 1a).
- DS:7420 = 2; the two title lines root:0005 / root:002D through root:575d(text, background 10, foreground 0, row
  0x16 / 0x17, column 0): black on green across the row (DOSBox-X: the full-width green bar).
- The title menu `tpov_016b:03c9` with the prompt root:0055 (blanks) and the words root:0064 (two words, Play and Demo), colours
  13 / 10 / 15, the time-out DS:8A63 = 3000 hundredths answering D (DS:8A67 = 0x44); D sets the demo flag DS:67E9.
- The loop: DS:7420 = 1, or 2 and the game speed DS:67D6 = 9 for the demo; unless the demo, the start menu
  `tpov_00ef:01a1` (section 2), then (unless ParamStr(1) is DS:A5E6) the copy-protection question `tpov_0069:0112` and a
  test of DS:A5FA[1..4] (root:6ef0, Halt, on a zero): left out as Curse's code wheel; the party list / redraw
  (`root:1d5f` with DS:67E7 = 3 and $7C00 + 0x270 = 0, else `root:1c69`), `tpov_0151:07c4`; the map loader's set-up
  `tpov_017e:015a`; the area loop `tpov_0050:3db9`; the new-game reset `tpov_00a1:07c2`; after a demo run the title
  again, then the title menu with DS:8A63 = 1000 and the prompt root:006E (`PartyMsg.SotsbDemoPrompt`).

Client: `Program.cs` shows `SotsbTitleScreen` unless the start word is set (START WORD, with DEBUG TOOLS on), then the start menu's flow
asks the title menu first (`PartyMenuFlow.SotsbTitleMenu`: `ChoiceRequest.BlankLines` carry the two lines). The
demo starts `SotsbNewGame(demo: true)` (script 3). The area loop `tpov_0050:3db9` runs only the script's entry with
DS:67E9 set (the command loop at :3e95 runs with it clear) and returns; START then shows the title again and the title
menu with 10 s (s157: `EclVm.DemoEntryRan` ends the Client's loop, `Program.SotsbMenuAfter` shows `SotsbTitleScreen`;
`SotsbStartMenuFlowTests.The_demo_ends_the_area_loop_after_its_entry`).

**After the demo (read and DOSBox-X s158, lane C).** root:008b's loop after `tpov_00a1:07c2`, with DS:67E9 set:
root:7e60(DS:19C4), the title `tpov_0047:0571` (all five pages; its end clears the screen), root:7f0b, the key drain
root:733f (keys pressed during the title are thrown away), then `tpov_016b:03c9` with DS:8A63 = 1000, DS:8A67 = 'D',
the prompt **root:006E "Secret of the Silver Blades "** (not the start-up blanks root:0055) and the words root:0064,
colours 13 / 10 / 15, and **no title lines** (root:575d is called only at start-up). DS:67E9 := answer = 'D': the time-out
runs the demo again (no start menu), P clears it and the start menu follows. The Client had the start-up prompt and
the two green lines; fixed (`SotsbMenuHooks.TitleAfterDemo`, set by `Program.SotsbMenuAfter`; test
`SotsbStartMenuFlowTests.The_title_menu_after_a_demo_has_the_demo_prompt_and_no_title_lines`).
Compared: DOSBox-X (EGA, 3000 cycles, BLADES.CFG silent) and the Client, each on Xvfb, the title skipped with Space,
D, then a shot every 5 s (`dosbox_xvfb.sh shot` / `client_xvfb.sh shot`), each reduced to 320 × 200 EGA indices as
`sotsb_frame_cells.py` does: the five title pages after the demo (logo, castle, name, names, credits) and the menu
frame equal on both sides (0 differing pixels each; the start-up title menu too); the menu stood one to two shots
(5–10 s) and the demo then started again on both. Client: P pressed during the post-demo title ended the title and
the menu still came up and timed out into the demo (the drain). The title's page waits differ by the sound mode only
(silent n, music n / 4, section 1a). Not timed (timing, settled by rule s126 (b), G9 s160): the menu's 10 s with the music on (the title's end stops the driver, function 3,
so the DOS clock is taken to run at its normal rate again; not measured with `P`). View's S lists on the start menu take SotSB's
castable test (`PartyMenuFlow.ViewSpells`, s157).

## 1a. The title `tpov_0047:0571`

Effects' timer out (command 255), DS:741E = 1; unless the sound mode DS:741A = 5: the music (sound.md section 9.5, song 0).
Then the pictures of `TITLE` (CS:056B), each through root:2cd8 / root:3abe(picture, column, row):
1. block 1 at (0, 0), wait 15;
2. block 2 at (0, 0), wait 50;
3. block 3 at column 2, row 5 over it, wait 50 (the decompiler lists root:3abe's far-Pascal arguments last
   pushed first: its "(5, 2)" is row 5, column 2; DOSBox-X s156: block 3's pixels start at (16, 40));
4. block 2 again, block 4 at (5, 5), wait 60;
5. the screen cleared (root:5ee4), the credits page `tpov_0047:029c`, wait 80.

The wait `tpov_0047:0000(n)` polls a key until the DOS time (root:5e6b, hundredths) passes n × 100; a key returns
early and the title ends at once (no later page). The end `tpov_0047:006f`: the screen cleared, unless mode 5 the
music stopped (function 3) and freed, DS:67C5 = 1, DS:741E = 0. With the music on, the DOS clock runs four times fast
(the driver's PIT divisor 4000h), so the waits last n / 4 seconds: 3.75 + 12.5 + 12.5 + 15 + 20 s (`SotsbTitle`). **Measured s156** (DOSBox-X, EGA,
3000 cycles, BLADES.CFG sound `P` = PC speaker, frames every 0.25 s): logo to castle 6.8 s, castle to name 13.6 s,
name to names 15.6 s, names to credits 15.1 s, credits to the end 19.9 s. The pages that load a TITLE block next
(block 2: about 3 s, block 3: about 1 s at 3000 cycles) stand that much longer; the rest is n / 4 (15 ↔ 15.1, 20 ↔
19.9). Silent (`S`): 53.3 s (50 + block 2's load) and 60.4 s (60). Load time is machine time (rule s126 (b)): the
Client keeps n / 4 and n.

The credits page: the frame root:1bba (window cleared; rows 1 and 23 of symbol 0x137 across columns 0..39, symbol
0x135 at columns 0 and 39 on rows 2..22), then 22 lines root:575d(text, 0, foreground, row, column)
(`SotsbTitle.CreditLines`, keys `PartyMsg.SotsbCredit0..21`, tpov_0047 CS:009B…CS:0279). DOSBox-X s156: the
credits page, the castle page and the names page are cell for cell equal to the Client's (with SotSB's frame, section 6);
the name page was equal after block 3's cell was corrected (above).

## 2. The start menu `tpov_00ef:01a1` (OVR 0x1D73D)

Not Curse's `tpov_00a7:01cc`: a vertical list, thirteen entries.

1. On entry: DS:A601 = 0; DS:67E7 kept and set to 0; DS:8DBC (free training) = 0; the list row 0.
2. Each pass: the window `root:19d0`; the enabled bytes DS:06E9 + 42·i (`SotsbStartMenu.Enabled`); the party list
   `tpov_0151:07c4` when someone is current; Exit's byte set; a list of the enabled entries' strings (DS:06C0 + 42·i)
   built for the list routine `tpov_016b:13ee` with the window rows 0x0C..0x16, column 9 (11 rows), the prompt
   CS:0117 and the word CS:012A (`PartyMsg.SotsbChooseFunction`, `PartyMsg.SotsbMenuSelect`), colours 15 / 10 / 13.
   The list row is a local of the routine kept between passes (DOSBox-X: after Load the lit row is still the
   third, now Modify).
3. The key is the chosen node's first character. Escape and E make the list routine return no node; the routine then
   reads byte 1 of a null pointer (an interrupt-vector byte): no entry's letter in practice, so nothing runs (machine
   artifact, not copied: Escape does nothing). Any key not in the set CS:0132 = {E, S} clears the saved flag DS:7523.

| Entry | Letter | Enabled with a current member | without |
|---|---|---|---|
| 0 Create, 6 Add | C, A | never written (image 1) | same |
| 1 Drop, 2 Modify, 5 View, 7 Remove, 9 Save, 10 Begin | D M V R S B | on | off |
| 3 Train, 4 Human Change Classes | T H | $7EA8 ≠ 0 or DS:8DBC | off |
| 8 Load, 11 Initialize Mouse/Joystick | L I | off | on |
| 12 Exit | E | on (set every pass) | on |

No race test on H (Curse's has one); Begin has no end-game test.

**The list routine `tpov_016b:13ee`** (read s156): the bottom menu `tpov_016b:03c9` with the caller's word (+ Next /
Prev when the list pages); extended Up / Down move the lit row (`:1319`), PgUp / PgDn page; P / N page; Escape, E or
0 return no node; any other key the menu routine returns (its words' hotkeys and Return; other letters stay inside it,
DOSBox-X: L on the start menu does nothing) returns the lit node with the key.

**The character gate `tpov_0100:40c8`** (Drop, View, H, Remove): `PartyMsg.SotsbPickCharacter` with the words `PartyMsg.SotsbPickWords`
(`PartyMsg.SotsbPickCharacter` / `SotsbPickWords`, tpov_0100 CS:408C / 409C); an extended key from the menu goes to
the member selection `tpov_0100:39ae` (s157, `sotsb_member_oracle.py` 1944 cases, fixture `member.json`; corrected:
the program tests the scan codes of **Up (0x48) and Down (0x50)**, not Home / End): PoR's walk (`PartySelection`) on
those keys: Up the previous member, the head wrapping to the last; Down the next, the last wrapping to the head; every
other key (Home and End too) the head; nothing while DS:A602 and DS:A603 are both set (s157 read: A602 = the mouse is
on, set by the mouse reset root:73d0 when int 33h answers -1 and by the set-up file BLADES.CFG's input line M (J the
joystick, N neither; DS:64E0, root:2ae8 in the start-up root:23e5); A603 = the
key came from a mouse button, set by the mouse reader root:7083 (left = Return, right = Escape), cleared by every key
read root:7133; the menu routine `tpov_016b:03c9` and the party list `tpov_0151:36a2` read A603 and take the click
themselves (not read further: input device, settled by rule (b) G9 s160: the Client's mouse is its own input and picks a
member by its name). Down with no current member reads the
link at 0000:019D (one byte into int 67h's vector) and makes that pointer current when it is not nil (the oracle: a
pointer outside the list; nil leaves the head): an original bug, fixed (the head; original-bugs.md). The loop ends on a key in CS:40A8 = {0, E, S}; true on S.
Client: `PartySelection.SelectSotsb`; Up / Down as the program, Home / End and the pad's shoulders the same move (the
Client's member keys).

**Every caller of `tpov_0100:39ae`** (retrore xrefs, s157; the party list redrawn around each call, `tpov_0151:0987`):

| Caller | Venue | Keys that reach the pick | Client |
| --- | --- | --- | --- |
| `tpov_0066:03bc` | vault | extended 0x48 / 0x50 only (other extended keys and letters do nothing) | `SotsbVault` |
| `tpov_006c:0d4b` / `:0d85` | temple | extended H / P (0x48 / 0x50; plain H Heal, plain P Pool); other extended codes act as their letter (s53 rule) | `Temple`, `VenueKeys(sotsb)` |
| `tpov_0079:096d` / `:0aa1` | shop | extended P / H (0x50 / 0x48; plain P Pool) | `Shop`, `VenueKeys(sotsb)` |
| `tpov_0072:128e` | loot menu `:0fb0` | every extended key (letters only for a plain key) | `Loot`, `pickFirst` |
| `tpov_0072:0edb` | loot Take `:0dee` | every key but M / I (0x49 too) / E / 0, as scan codes | `LootTake` |
| `tpov_007d:19c5` | menu helper `:193e` (exit questions; also called by HMENU `tpov_0050:1183`, ENCMENU `:2511` and PARLEY `:2c0e`, s160; Curse's ENCMENU / PARLEY call its helper too: the Client's encounter and parley menus pick members since s160) | every extended key | `MenuHelper(sotsb)`, `HorizontalMenu` |
| `tpov_00e1:17d0`, `:1b55`, `:1e15`, `:20cb`, `:31d6` | camp: Magic `:1757` (Cast Memorize Scribe Display Rest), Order's Select `:1ad8`, Level `:1db0`, Alter `:2054`, the camp menu `:30df` | every extended key (Order's Place takes Up / Down as its move) | `CampScreens.Menu`, `Order`, `CampCare.Level` |
| `tpov_00d6:0a77` | command read `:08c3` | extended keys the menu routine does not take itself (DOSBox-X s157 on the "Move Area …" line: Left / Right move the lit word, Up picked the previous member; the walk is under M) | `ExploreScreen.PickMember` (the Client walks on the arrows: one FRUA scheme, s156) |
| `tpov_0100:4143` | the character gate `:40c8` | every extended key | `SotsbPickCharacter` |

Client (`ChoiceRequest.SotsbMembers`): on each of these menus Up / Down (and keypad 8 / 2) pick the previous / next
member, where a menu passes every extended key any other one picks the head (keypad 7 / 1 too: Home / End's codes are
no member keys in SotSB); the Client's Home / End and the pad's shoulders still step; G / O are no member letters.

**Every caller of the Amiga pick h0:24b6a** (SotSB Amiga v1.0 `Secret`, read s163: capstone over
`sotsbamiga10.export/image.bin`, `jsr -0x7c50(a4)` through its h1 stub and one `jsr h0:24b6a(pc)`; the pick itself:
`sotsb-g9-gate.md` "Result" 1). The menu routines h0:2a632 / h0:2a70e / h0:2a81a read the key through h0:29e38 (a key
above 0xFF as 0x80 + its low 7 bits, with the flag); "helper" = flag → member line unlit h0:19196 → pick → lit.

| Call | Routine (DOS) | Code passed | Amiga vs DOS / Client |
| --- | --- | --- | --- |
| h0:10e8 | camp Magic h0:1084 (`tpov_00e1:1757`), menu h0:2a632 | flagged key (helper) | Up / Down / keypad 7 8 1 2 pick, rest nothing; Client since s162 |
| h0:12b4 | Order's Select / Drop h0:1240 (`:1ad8`), h0:2a632; in place mode (h0:10, A4 −0x3af9) h0:11d2 swaps instead | flagged key | same |
| h0:14d4 | Level h0:1476 (`:1db0`), h0:2a81a | flagged key | same |
| h0:16aa | Alter h0:1642 (`:2054`), h0:2a632 | flagged key | same |
| h0:242a | camp menu h0:235a (`:30df`), h0:2a632 | flagged key | same |
| h0:115f4 | menu helper h0:11510 (`tpov_007d:193e`; ENCMENU, PARLEY, exit questions) | flagged key | same (s162) |
| h0:25094 (pc) | the Pick Character gate h0:25030 ("Select Exit"; `tpov_0100:40c8`), h0:2a81a | flagged key | same; but nothing calls h0:25030 (no stub, pc-relative or absolute reference, s163): never runs in v1.0 |
| h0:306a8 | loot Take: h0:3059e (`tpov_0072:0dee`), h0:2a632 | every key but 0 / E / I / M | plain keys and other flagged codes nothing (DOS: the head) |
| h0:3096a | loot menu h0:306f0 (`:0fb0`), h0:2a632 / h0:11510 | flagged key | same |
| h0:318d8 | shop h0:317b8 (`tpov_0079:0804`): flagged P | 0x50 | unreachable (P is never flagged): DOS's Down test carried over |
| h0:319d6 | shop: 0x84 / 0x85 / 0x87 / 0x88 | key | the shop's picks |
| h0:3ad06 / 3ad38 | temple h0:3ac58 (`tpov_006c:0c89`): flagged H / P | 0x48 / 0x50 | unreachable, as the shop's |
| h0:3ae16 | temple: 0x84 / 0x85 / 0x87 / 0x88 | key | the temple's picks |
| h0:3d9e6 | vault h0:3d8aa (`tpov_0066:0060`), h0:2a632: flagged 0x84 / 0x88 / 0x87 / 0x85 (h0:3d9be) | key | the vault's picks |
| h0:2ebcc | 3D command line h0:2ea50 (`tpov_00d6:08c3`), h0:2a70e: a plain key no command takes | < 0x80 | nothing (DOS: no pick for a plain key) |
| h0:2ed50 | 3D command line: flagged codes but 0x82 / 0x84 / 0x86 / 0x88 (turns, step; table h0:2ed60) | key | keypad 7 previous, keypad 1 next, nothing else (DOS: the head); ported s163 (keypad 8 / 2 / 4 / 6 are the Client's step and turns, as 0x88 / 0x84 / 0x86 / 0x82 here) |
| h0:29954 | party-list mouse gadget h0:298c6 (id 0x22, h0:29b50) | 0x85 until the clicked row | the Client picks by name |
| h0:17b6c | start menu's key hook h0:17a70 (h0:17de2): keypad 7 / 1 | 0x87 / 0x85 | DOS: no pick on the start menu; ported s163 under the Amiga keys (`PickRequest.SotsbAmigaKeys`) |
| h0:1800a / 18026 / 180ea | start menu h0:17e7e after Modify h0:2c050, Train h0:df16, Human Change Class h0:3d0e8 | 0x85 | DOS: the WHO? gate first, no step; ported s163 under the Amiga keys (no gate, the step) |

On every menu above no flagged key answers as a letter: its byte is 0x80 + the low bits (the reader h0:42992 gives CSI
n ~ as 0xE0 + the first digit's byte, h0:429c4: F1 0x110 … F10 0x119, Shift-F1's CSI 1 0 ~ F2's 0x111; Del 0x7F →
0x10A). DOS's s53 rule (an extended key answers as its scan code's letter: Delete S, PgUp I, Shift-F1 T, Home G at
Appraise) is off in the Client under the Amiga keys on SotSB (s163), member answers kept. The Amiga's Appraise
h0:2dae8 (read s163; menu h0:2a81a under "Appraise:", its words "Gems Jewelry Exit" built at h0:2da90–2daca) switches
on the byte at h0:2e0b0: 0 or E leave, G a gem (h0:2dafe), J a jewel (h0:2dda8), anything else redraws and asks again;
its flag is never tested (no member pick there). So no flagged key answers there either (keypad 7 is 0x87, not G):
the Client's Home / keypad 7 = Gems is off under the Amiga keys (test
`SotsbCommandLineTests.Appraise_takes_keypad_7_as_gems_on_dos_only`).

**The Amiga start menu h0:17e7e** (read s163, ported under the Amiga keys, s126 (a); `sotsb-g9-gate.md` "Result" 1
holds the addresses): a gadget screen of twelve entries (Create, Drop, Modify, Train, Human Change Class, View, Add,
Remove, Load, Save, Begin, Exit: no Initialize) with no WHO? gate (h0:25030 is never called). Drop, Modify, Train, H,
View and Remove take the current member; Modify, Train and H then step to the next one (pick 0x85) whatever they did;
Remove of an NPC asks Drop's questions once. Its key hook h0:17a70, with a current member only: keypad 7 / 1 the
previous / next member, J / j free training on / off ("training on" / "training off", A4 −0x16cd = DS:8DBC, cleared
at each entry) with no command-line test. The saved flag is cleared only after Drop, Modify, Train, H, Add, Remove
and Begin. A click on the party list steps the pick 0x85 until that member is current (gadget 0x22, h0:298c6); a
click on the member already current opens View (A4 −0x5c82 → answer 5, h0:2991c / h0:17e5a). The hook's 1 makes the
wait answer 12, no entry, and the next pass rewrites every gadget byte; Escape is taken by no gadget: a beep
(h0:47018, not copied) and nothing else (settled s163). Gadgets (h0:17ed4–17fa8): Create and Exit always; with a
current member Drop, Modify, View, Remove, Load, Save, Begin, Train and H on the hall word or the flag, Add while at
most five members are player characters (NPCs not counted); with nobody Add and Load. Load (h0:18172, s163): with a
current member and the game not saved "Game not saved.  Load anyway?" (h0:188e8), only Y goes on; at start-up every
member is removed first (h0:1bd0a, no roster write), then the load h0:27966, and with nobody after it the new-game
clear h0:1dafc (a load given up leaves no party); from PROGRAM 0 (argument 0) the menu is left with the load flag
and DS:67F5 set, the area loop removes and loads, and the start-up menu follows; there the slot list given up quits
the program (h0:27aac → h0:38f6e, an original bug, fixed: `original-bugs.md`). A load sets the saved flag (h0:27bde).
Client (`SotsbMenuHooks.AmigaKeys`): under the Amiga keys no gate, the step, keypad 7 / 1 (and Home / End, the pad's
shoulders), J (or its binding) and the party-list click on the list (`PickRequest.SotsbAmigaKeys`; on the current
member View), `SotsbStartMenu.AmigaClearsSaved`, the gadgets (`SotsbStartMenu.AmigaEnabled`: no Initialize, Add's
limit, Load with a party) and Load (`PartyMenuFlow.SotsbAmigaLoad`; from PROGRAM 0 the removal and load run inside the
menu; a load given up there leaves nobody and DS:67F5 set, the menu going on); DOS's keys unchanged (s163).

**Entries:**
- C Create `tpov_00ef:07c6` (6921 bytes): **read and ported s156** (section 3a, `SotsbCharacterCreation`).
- D Drop `tpov_00ef:23bb`: the gate, then Curse's questions and messages (`PartyMsg.Drop` … `SighOfRelief`), the
  in-play byte 0x1A7, the roster erase `tpov_00f8:0c33` (not followed since s193: the roster keeps every character), the removal `tpov_00ef:38a4(1, 0)`; then
  the party list.
- M Modify `:2653`: the gate, then Modify: **read and ported s156** (section 3b, `SotsbModify`).
- T Train `:4a8e`: the hall's training (`sotsb-town.md` section 8, `SotsbTraining`), ported s156.
- I Initialize Mouse/Joystick `:5508`: a three-row menu (the mouse, the joystick, both off) that toggles DS:A602 /
  DS:A64A, sets up the drivers (the joystick's calibration `:5bd6`) and writes `BLADES.CFG`. A machine setting
  (decisions.md (b)): not copied; the entry stays in the list (DOS; the Amiga has none, s163) and shows the Client's line "MOUSE AND PADS: SET ON
  THE CONTROLS SCREEN" (the Client's input is set there).
- H: the gate, then `tpov_0164:0f49` (the class change, answer 0x11 = none); on a change the effects 8 and 0x69 are
  removed when carried (`tpov_0151:28c8` / `tpov_0145:00a6`) and for class 3 effect 8, class 4 effect 0x69 added
  (`tpov_0145:1235(0, 0xFF, 0, id)`). Ported s156 (`SotsbClassChange`, `PartyMenuFlow.SotsbChangeClass`), below.
- V View: the gate, then `tpov_0100:0d0f` (View): the Client's View page.
- A Add `tpov_00ef:34d7` (section 3).
- R Remove: with a current member, the gate; an NPC (0xFF ≥ 0x80) goes to Drop; else the roster writer
  `tpov_00f8:0da0` with no stem and the removal `:38a4(1, 0)`. Then with no members and DS:67F6 = 0, DS:67F5 = 1.
- L Load `tpov_00f8:2813`, S Save `tpov_00f8:2fab` (with a party): `sotsb-save.md`.
- B: leaves the key loop only when its byte is set; DS:A601 = 1; returns with a party or the demo flag, else the
  menu goes on.
- E: `PartyMsg.QuitToDos` (Y / N, colours 15 / 10 / 14); on Y with a party and DS:7523 = 0, `SotsbQuitUnsaved`: its N
  runs the save writer, its Y quits (root:6ef0). Curse's rule (`CotabStartMenu.Exit`).
- J: a command-line word compared with DS:A5E6 toggles DS:8DBC with `PartyMsg.FreeTrainingOn` / `Off`
  (`tpov_0151:16e3`). The word is ParamStr(2), compared with DS:A5E6, a start-up copy (root:b770) of the image's DS:190F
  (`PartyMsg.DebugWord`). Ported s233 (`PartyMenuFlow.Sotsb`), with the fight's Alt-X `tpov_00c9:3e2d` on the same word.

At the end: DS:67E7 restored; the redraw (`root:1d5f` / `root:1c69` by DS:67F0, DS:8A52, $7C00 + 0x1E4 / 0x270),
`tpov_0151:07c4`, `tpov_016b:0d08`, $7EA8 = 0.

## 3. Add `tpov_00ef:34d7`

(The program; since s204 the question and the list are the shell's, `ShellAdd`: Curse also lists the Client's own Curse
roster, and the character manager is a third source.) The window cleared (`root:1ee9`); `PartyMsg.AddFrom` with the words CS:3455
(`PartyMsg.SotsbAddSources`): S → DS:8DBA = 1, C → 0, E / Escape leave. The list `tpov_00f8:0397`
→ the scan `tpov_00f8:0016` (Curse's `tpov_00a1:008b`) in the save path DS:7422 with the pattern (CS:038B `*.guy`,
CS:0390 `*.who`), the size DS:09D4 + 2·mode (422, 439), the NPC byte's offset DS:09D0 + 2·mode (**0x84**, 0xFF) and
the name's DS:09CE + mode (0, 0). The list routine with `PartyMsg.AddPrompt` and `PartyMsg.AddWord`; Return or A on a
row not marked (`PartyMsg.AddMark`): LoadChar `tpov_00f8:1ceb(1, …)`, the row marked, the join test (Curse's on SotSB's record: 0xFF,
0x115 ranger, 0x114 paladin, 0x120 alignment, 0x12B monster id, the name; `SotsbStartMenu.AddTest`) and the join
`tpov_00f8:2676`, else the mark off, the record freed and the refusal (`AddPaladinEvil` + a delay, `AddRangers`, the
paladin's name + `AddNoEvil`). The loop ends on E, Escape, six player characters or $7F3E = 8.

**H, the class change `tpov_0164:0f49`** (GAME.OVR 0x3CD94): Curse's `tpov_00fe:0eed` on SotSB's record and
tables, with the race test inside: not a human (race 6, `:0d49`) or already dual-classed (an old level 0x118 + k
above 0, `:0c4d`) → the name and "doesn't qualify." (`PartyMsg.ChangeNotQualified`, root:5f9d(15, 4)). Else the
race's classes (DS:4DFF + 14·race) that qualify (`:0d97`: not the current class `:0ca3`; the current class's
minimums above 8 (DS:4F45 + 6·class) met with 15+, the new one's with 17+, on the abilities 0x10 + 2i; the alignment
0x120 among the new class's DS:4FAB + 10·class) in the list menu `tpov_016b:13ee` under `PartyMsg.ChangeHeading`;
none → the same message. The change: XP 0x12C := 0, 0x121 := 2, the old level (`:0cf9`) into 0x118 + old class,
0xEF := 0xEE, 0xEE := 1, the old level byte 0, the new 1, the slots 0x132..0x14D cleared (cleric 0x132 := 1;
magic-user 0x147 := 1 and the spells 0x0B, 0x0C, 0x12, 0x15 known), 0x6C := class, the memorised spells
0x1E..0x68 cleared; the message "NAME is now a 1st level CLASS." (colour 10); the class recalculation `:0366`, then
`:062c`, `:07be`, `:07f9`, `:0ac6` (`SotsbRecalc.AfterClassChange`); items whose ITEMS class mask misses 0x130 and
not cursed are unreadied. Oracle `tools/scripts/sotsb_classchange_oracle.py` → `classchange.json`, 1000 runs equal
(`SotsbClassChangeTests`).

**Curse's characters (the transfer).** LoadChar with DS:8DBA = 0 reads the 0x1A6-byte `.GUY` into a buffer and calls
the nested import `tpov_00f8:13c3` (`sotsb-party.md` section 1; the call at `:1ebc`, `E8 04F5`, which Ghidra resolves to
`tpov_013c:2003`), zeroes the pointers, adds effect 0x69 to a ranger (0x115 ≥ 1, or 0x101 = 4 and `tpov_0164:0d6b`)
and, for a paladin (0x114 ≥ 1, or 0x101 = 3 and the same test), sets 0x6D = 1 and adds effect 8. Items (`.STF`) are
read only with DS:8DBA = 1: a Curse character comes without its items; effects are looked for as `NAME.SFX` (Curse
writes `.FX`), so none unless a SotSB file of the same stem is there.

**The import `tpov_00f8:13c3`** (GAME.OVR 0x24CB0; nested in LoadChar: the new record at [BP + 10], the buffer at
[BP − 0x1C4] of its parent; Ghidra splits its tail off as `:1680`), ported s156 (`SotsbCurseImport`,
`SotsbSaveGame.LoadCurseChar`): the record cleared; the name's leading spaces dropped one at a time and trailing ones
cut (string[15]; a name of spaces only hangs the program: original-bugs.md); then Curse → SotSB copies:
0x10 ← 0x10 (12 bytes: the abilities), 0x1C–0x1D, 0x6A ← 0x73, 0x6C ← 0x75, 0x6E ← 0x76 (word), 0x70 ← 0x78, 0xE6 ←
0xDD (and 0xE7–0xF1 ← 0xDE–0xE8), 0xF3 ← 0xEA (8), 0xFF ← 0xF7 (4), 0x111 ← 0x109 (7 levels), 0x118 ← 0x111 (7 old
levels), 0x11F ← 0x119, 0x120 ← 0x11B, 0x121 ← 0x11C (8), 0x129 ← 0x124 (3), 0x12C ← 0x127 (the XP), 0x130 ← 0x12B
(2), the slots 0x132 / 0x139 / 0x147 ← 0x12D / 0x132 / 0x137 (5 each), 0x14E ← 0x13C (7), 0x156 ← 0x144, 0x157 ←
0x145 (6), 0x165 ← 0x151 (52: Curse's equipment pointers; the stat recalculation sets them again), 0x199 ← 0x185 (2),
0x1A6 ← 0x195 (3), 0x1AA ← 0x199, 0x1AB ← 0x19A (10), 0x1B5 ← 0x1A4 (2). The race 0x74 recoded (1 → 3, 2 → 1, 3 → 4,
4 → 2, 5 → 5, 7 → 6; the half-orc 6 and 0 → 7, a code SotSB has no class list for, as the program maps it (SotSB has no half-orc: G9 s160); others 0); the known
spells 0x70 + id ← 0x78 + id only for ids 1–0x23, 0x25–0x37, 0x39–0x3E, 0x40–0x59, 0x5B–0x5F, 0x61, 0x63, the rest
0; Strength 0x10 cut to DS:4D9F + 16·race + gender 0x11F. Then LoadChar: effect 0x69 for a ranger (0x115 ≥ 1, or
0x101 = 4 and `:0d6b`), 0x6D := 1 and effect 8 for a paladin (0x114 ≥ 1, or 0x101 = 3 and the test), the `.SFX`
effects, the two recalculations. Oracle `tools/scripts/sotsb_curse_import_oracle.py` (a made-up parent frame) →
`curse_import.json`, 800 runs (28 with a name of spaces) equal (`SotsbCurseImportTests`). The Client's Add takes the
Curse source with the data segment (the Strength limits; the folder's or a module's, section 5); without it the source is refused. DOSBox-X s156:
MATHEW (paladin) and TRAVIS (dwarf fighter/thief) from Curse's shipped party added, then removed: the `.WHO` / `.SFX`
the program wrote equal `SotsbCurseTransfer` (import, effects, both recalculations) but for the pointers and the
join's icon slot 0x155 (`SotsbCharacterTests`, fixture `dosbox-v1.3/curse-add/`).

The scan's 0x84 for Curse's files is PoR's `.CHA` NPC offset (a byte of Curse's known-spell list), so Curse NPCs
would be listed: an original bug, fixed to Curse's 0xF7 (`SotsbAddSources.NpcByte`, original-bugs.md).

Roster files: `NAME.WHO` (the record), `NAME.STF`, `NAME.SFX` (`SotsbRosterFiles`; the Client's folder
`saves/sotsb/characters/`). The writer's overwrite question (`tpov_00f8:0da0`, read s164): the exists test root:6931 (FindFirst, attribute 0),
"Overwrite NAME?" (yes / no `tpov_016b:1885`); N asks a new file name (8 characters) and copies it over the record's
name (`:1135`–`:1144`, SotSB's own: Curse's `tpov_00a1:0dfc` does not), tested again (`sotsb-g9-gate.md` line on
the writer; ported s164); its disk test is `:04f3` (machine side, not ported).
**The Amiga's writer h0:272ce** (read s164, capstone; callers the start menu's Remove h0:1813c and h0:f848, both
with an empty stem) differs (ported under the Amiga keys, `PartyMenuFlow.SotsbWriteRoster`, test
`SotsbStartMenuFlowTests.Amiga_remove_with_a_new_file_name_keeps_the_name`): the question is "Update NAME?" (h0:2861c,
formatted with the character's name, not the stem; the file test h0:3f200 mode 's'); N asks "New file name:" up to
15 characters (h0:1d39a, min(0x23, 15)), cut to an 8-character stem by h0:1714a, and copies it only into its local
file name (h0:273b2–273c0): **the character keeps its name** (DOS renames it). Return on an empty line only beeps (the
input h0:3e136); Escape returns 0 and the writer ends with nothing written (h0:273d6); Remove then removes the member
anyway (h0:1bd0a): an original bug, fixed (the member stays; `original-bugs.md`). The stem filter h0:1714a (read
and ported s169, `SotsbSaveGame.AmigaRosterStem`, used by the writer under the Amiga keys) removes, one table entry
at a time (h0:17122), the 17 characters of A4 −0x7034: space and `= + < > " [ ] . * , ? / \ : ; |` (DOS's ten and
seven more), cuts the string to 8 and upper-cases a–z (h0:458fe through the stub A4 −0x75de). The writer runs it on
the character's name (h0:272f0) and on the typed new file name (h0:273c0). So `NEW<BIE>` is a DOS stem but `NEWBIE`
on the Amiga (`SotsbStartMenuFlowTests`). **Its two other callers, read s170** (capstone; every `jsr`/`jmp`/`pea`/`lea`
of its stub, `jsr`/`bsr` pc-relative and the relocations searched: these four and the stub only):
- h0:d65e in **creation's name prompt** h0:d626 (called once, h0:f7fc): "Character name:" (h0:f8ff) through the line
  input h0:1d39a (15 characters, upper-cased), the text copied **as typed** into the record, a copy filtered; while
  the stem is empty and the input was not given up (h0:1ce04, A4 −0x3630) it asks again. So a name of only spaces or
  filter characters ("...", or the three characters `[`, `?`, `]`) is refused where DOS (root:5b48) refuses only an empty one. Escape returns 0 and
  the creation ends with nothing made (h0:f7fc → h0:f84e: the old current member back). Ported under the Amiga keys
  (`PartyMenuFlow.SotsbCreate`).
- h0:2686a in h0:26856, **Drop's erase** (its one caller h0:187d6, in Drop h0:18742 after the two Y answers, before
  the removal h0:1bd0a): the name's stem, the extension "who" (h0:462d8 sets ".who"), then h0:3f200('S', file, 3):
  mode 3 opens, closes and deletes (h0:45696, the program's only DeleteFile, reached from mode 3 alone). Ported:
  `SotsbDrop` erased the Amiga stem's files under the Amiga keys with ROSTER DELETES on; since s193 the roster keeps
  every character and Drop erases nothing.
- So **the Amiga's load and save delete no roster file** (every other h0:3f200 call passes mode 0 or 1, directly or
  through h0:3f40c): under the Amiga view the Client's save and load erased nothing, ROSTER DELETES or not (since s193 they never do)
  (s171; the model, `CotabRosterFiles.SotsbLoadSaveErase`, and its test removed s194); DOS's erase (`tpov_00f8:0c33`)
  unchanged.

## 3a. Create `tpov_00ef:07c6` (OVR 0x1DD62)

Curse's `tpov_00a7:0752` in shape on SotSB's 439-byte record (GetMem'd 0x1B7, zeroed). Read s156:
- Set-up: icon colours 0x157..0x15C from DS:4CAF[1..6] (c + (c + 8)·16); base AC 0x129 := 50, THAC0 0x6A := 40,
  status 0x1A6 := 0, in play 0x1A7 := 1, 0xE7 := 1, 0x12B := Random(256) (the first draw), icon order 0x155 := 10.
- The four lists: the list routine `tpov_016b:13ee` (rows 2..22, columns 1..38, colours 15 / 10 / 13), a label node
  on top (`PartyMsg.PickRace` / `PickGender` / `PickClass` / `PickAlignment`), the rows with a two-space lead, the
  word `PartyMsg.PickSelect` (DOSBox-X: and Exit); E or Escape frees the record and returns. Races 1..6 (DS:0D71 +
  9·race; the position is the code), genders (DS:0E52 + 7·g; 0x11F := position − 1), classes DS:4DFF + 14·race (names
  DS:0B8B + 27·class), alignments DS:4FAB + 10·class (names DS:0DB9 + 17·a; 0x120).
- Race (0x6B): icon size 0x156 := 1 for dwarf, gnome, halfling, else 2; effects `tpov_0145:1235(0, 0xFF, 0, id)`:
  halfling 0x61; dwarf 0x2F, 0x1A, 0x61; gnome 0x30, 7, 0x61; elf 0x5F; half-elf 0x12.
- Class (0x6C): XP 0x12C := **200000** (two classes 100000, three 66667); 0xEE := 1; level 1 in each base class
  0x111 + k (paladin also 0x6D := 1 and effect 8; ranger and cleric/ranger effect 0x69; the monk, 7, nothing); the
  thief skills `tpov_0164:0ac6` with a thief level; THAC0 0x6A := the best DS:4C0C[19·k + level], usability 0x130 :=
  Σ DS:4C92[k]; the saves `tpov_0164:07f9`.
- Alignment: then a cleric with XP 0 gets 2000 (alignments 0, 3, 6) or 1500 (1, 4, 7): never reached (the class
  always sets XP). Age 0x6E: DS:4E45 + 0x1C·race + 4·class (word base, count, sides): a single class rolls, a
  multi-class takes base + count × sides of its cleric (8–11), magic-user (13, 15, 16) or fighter (14) entry; code 12
  (cleric/thief) is in none of the lists (age 0), but no race offers it (DS:4DFF). The page `tpov_0100:0041` (its
  `tpov_0100:078e` runs the stat recalculation `tpov_0151:2141`).
- The roll (again after anything but N to `PartyMsg.Reroll`, Yes lit; Escape at `tpov_016b:1885`: read s160, the loop
  ends only on Y or N (its set CS:1865), so Escape does nothing; the Client's Cancel = No is its own, as PoR's
  (`combat-menu.md`), here and at the save question): levels back to 1, 0x1C := 0; each ability
  0x11 + 2i the best of six 3d6 + 1, Curse's age steps (DS:4EFF + 10·race), race limits (DS:4D9D + 16·race, Strength
  by gender), class minimums (DS:4F45 + 6·class), Wisdom 13 for the set CS:077B = {8..12}, exceptional Strength
  Random(100) + 1 (capped at DS:4DA1 + 16·race + gender) for a fighter, paladin or ranger with 18; the race adjustments
  test the race list's counter (6 after the list) and never apply (as PoR and Curse); each permanent ability 0x10 + 2i
  := the current one at once (0x1D := 0x1C). Then 0x1B5 := 0x70, 0x121 := 2, 0x123 := 1, 0x125 := 2, 0x12A := 1,
  movement 0xED := 12, slots 0x132..0x14D cleared; cleric: 0x132 := 2, `tpov_0164:062c`, spells DS:580C[1..10]
  (until 0) known; magic-user: 0x147 := 1, spells 0x7B, 0x82, 0x83, 0x85; thief: 2d6 gold (the word 0x109, the only
  coins: no platinum); 0x70, 0x131, 0x1B5 := 0, the hit points `tpov_00ef:4840(classes, 0xFF)`; the hall byte
  [DS:67CA] + 0x550 saved and set to 0xFF, DS:8DBB = 0, DS:67F7 = 1, Train `:4a8e` until DS:8DBB (`SotsbTraining`
  creating), the byte put back as a word, DS:67F7 = 0; the page (`:078e`, the stat recalculation again).
- N: the name (root:5b48, `PartyMsg.CharacterName`, 15 characters, asked again while empty); the icon defaults
  `:39e7` (head 0x153: female 9 large / 7 small, male 5 / 0; body 0x154: cleric 0x17, ranger 1, paladin or fighter
  0x18, magic-user 0x1D, else 5); the icon editor `:3dfc` (DOSBox-X: Curse's words and labels; its code compared
  s173 by call sequence with Curse's `tpov_00a7:3ec6`: the same 49 calls in the same order, unit for unit, the frame
  `root:19d0` for Curse's `root:1330` and the icon build `tpov_00f8:09ca` (its 8 → 0 recolour, `CombatArt.SotsbIcon`) for
  `tpov_00a1:0a90` the only differences, both ported); the permanent abilities again; `PartyMsg.SaveCharacter` + name + `SaveCharacterEnd` (Yes
  lit, colour 13): anything but N writes the roster (`tpov_00f8:0da0`). The character never joins.

Oracle `tools/scripts/sotsb_create_oracle.py` (the routine whole, the lists, questions, name, icon editor and
roster writer trapped; the page and its stat recalculation run) → `create.json`: every race × gender × class ×
alignment and 300 random picks, 818 cases with rerolls and save answers, equal record, effects and RandSeed
(`SotsbCharacterCreationTests`). DOSBox-X s156 (EGA, Xvfb): the four lists equal the Client's by the dark / light mask
on rows 1–22 and 24; the page's bottom line equal; the save line equal but for the background (the Client's icon page
leaves it grey, SotSB's is black); the rolled page is the View page's layout in SotSB, the Client shows its
character sheet (the View page's art). Both display (G9 s160).

## 3b. Modify `tpov_00ef:2653` (OVR 0x1FBEF)

Curse's `tpov_00a7:2830` in shape. The gate `tpov_0100:40c8`; refused (root:5f9d colour 14, name +
`PartyMsg.CantModify`) unless XP 0x12C is 0, 66667, 100000 or 200000 and the dual-class byte 0xEF is 0. Fields:
abilities 0..5, **the name 6, the hit points 7** (Curse: 6 HP, 7 name); the menu `tpov_016b:03c9` with
`PartyMsg.ModifyPrompt` and `PartyMsg.SotsbModifyWords` (four words: add, subtract, keep, exit): S lowers, A raises (on the name:
the cursor left / right, wrapping), Enter and extended Down the next field, extended Up the previous, Home the clicked
field (mouse, DS:8A87), K keeps, E (off the name) and Escape put the old abilities, 0x1C, 0x70 and name back (0x1B5 :=
0x70, the stat recalculation). On the name field raw keys: the digits 1..9 and '\' (set CS:2613) are keypad keys
(DS:33ED; '\' 0x37, extended), so they cannot be typed; printable keys type over the cursor (15 at most). Limits as
Curse's with SotSB's tables (race DS:4D9D, class DS:4F45); Wisdom resets slot 0x132 to 1 when set; Con changes clamp HP
to the maximum `:4655` / minimum `:457c` (0x1B5 := 0x70); HP lowered to `:457c`, raised to `:4655` (maximum: per
class below its name level DS:4CA9 (adjustment `:22cf` + sides 8 / 8 / 10 / 10 / 8 / 4 / 6) × level, the ranger's
+1; at or above it set to cleric (over + 1)·2 + 0x48, druid 0x70, fighter / paladin / ranger (over + 1)·2 + 0x58,
magic-user over + 0x2D, thief (over + 1)·2 + 0x3C; div the classes; minimum: Σ levels (ranger + 1) and Σ
`:44fd`). After each key the stat recalculation (twice: again by the page). Keep: `tpov_0164:062c`, 0x100 := 1,
rolled HP 0x131 := 0x70 − (Σ `:22cf` × level, ranger level + 1, at name level name − 1; a byte) div classes,
permanents := current, 0x1D := 0x1C. `:22cf` for a Con outside 3..19 returns an unset byte (0 here; Create's
limits keep it inside: unreachable, G9 s160).

Oracle `sotsb_create_oracle.py GAMEDIR modify` → `modify.json`: 900 key sequences on Create's records (116 refused),
equal record, keys read (menu or raw) and refusal (`SotsbModifyTests`); 171 of them with a class at or past its name level
(the HP bounds' and Keep's name-level branches). Home with the mouse (DS:A603 / 8A87) never ran under the oracle (input device, G9 s160);
Modify's page: compared with DOSBox-X s157 (below; lane A's frames and lane I's name field).

**The page's field cursor** `tpov_00ef:24e5(field, on)`, called before each key with 0 and after it with 1: an
ability `tpov_0100:0ae2`; the hit points `tpov_0151:0ba6(0, on, 3, 0x1F)` (row 3 column 31, the current value in
colour 13 when on, else 14 below the maximum / 10; the "/max" not redrawn); the name: off = the name in colour 10 at
row 1 column 1; on = `root:5712` blanks the cell after the name (row 1, column length + 1), the name in colour 13, then
the cursor's character in colour 15 on 0 at column cursor, or CS:24E3 `'%'` (the font's block) when it is a space.
The menu `tpov_016b:03c9` is not run on the name field: the "Modify:" line stays as last drawn. The page redraw
`tpov_0100:078e` leaves row 1, so once the name field is left (or a Constitution key redrew the hit points through
field 6's draw) the name stays green until Modify ends.

DOSBox-X s157 (lane I; shipped save A, Load, M, S on Guy de Valois): Up (the hit points), Up (the name), Shift-S (the
cursor wraps to the trailing space: the block), x (typed over it, the name grows to 15 with a space), y, Backspace
(the x removed, the cursor on y), Left (extended 0x4B: nothing), Return (the hit points; the name green), Up, Escape
(the old name back, the start menu): ten pages equal to the Client's (EGA cells, `client_xvfb.sh` at scale 2). Typed
letters keep their case (lower case unless Shift / Caps Lock: Shift-S and Shift-A are the cursor keys), drawn by the
font alike. The Client (`PartyMenuFlow.SotsbModifyName`, `PartyMenuScreen.SotsbNameKey`) sends the keyboard's keys
to `SotsbModify.NameKey` / `Key` as the BIOS gives them; the pad's A and a click on the name ask the whole name with
the text box (upper case, as Create's), the pad's and the mouse's words do not type: Keep leaves the name first, Exit
is Escape (`SotsbModifyScreenTests`).

**DOSBox-X s157 (lane A, scripted frames, save A's Guy and Paine, one frame per key)**: the page, every ability field with
A / S, Down through the fields, the hit-point field, K (Keep) and E are equal after three fixes: the field cursor on the
**hit points** colours the current value 13; the **name** is magenta (13) on the name field and **green (10) afterwards**
(the field's redraw; the page's own is cyan 11), also after any key on **Constitution** (its hit-point redraw redraws the
name) and stays green until the page is drawn again; the sheet's name is cyan only on the first drawing. On the name
field the program keeps the "Modify:" menu line and edits in place (lowercase letters type over the cursor and move it
right, a block cursor; Shift-S moves the cursor, lane I above); the Client now does the same on the keyboard and keeps
the name box for the pad and the mouse (lane I, s157). Tests: `SotsbModifyScreenTests`.

## 4. `--area` (developer)

`PorGame.EnterSotsb`: a new game with $4BF2 = the script, its disk, the square. With nobody in play the area loop's
entry leaves at once (`tpov_0050:3d56`: DS:67F5 = 1), so the Client hands it save A's party (the player's, else the
module's shipped one). Xvfb s156: `--area 16 --at 3,3,N` draws map 16's view with the six members.

## 5. Module cache

A SotSB folder is imported by `SotsbImporter` into `sotsb-<source>-<build>` (every file's name and bytes, as
Curse's key; no Amiga overlay), pruned only among `sotsb-` folders. Played from the cache the recalculations still
need the data segment: the Client attaches `SotsbProgram.RecalcFor` on the game folder through `ConfigureVm`.
The host's Playable gate still refuses SotSB (`--unplayable`).

**From a module** (s156): Create, Modify, Train, H and Add's Curse import read the data segment. A game folder gives
START.EXE's; an imported module rebuilds it (`SotsbProgram.StartMenuSegment`, `SotsbStartMenuRules`) from the
recalculations' files (`SotsbRecalcRules`: the rules files, the class bits, `rules/recalc.json`, which together hold
every cell of DS 44AD..5A2D: race / class list, alignments, limits, minimums, ages, name levels, Constitution table,
experience, learn list, cleric spells) and `rules/startMenu.json` (`StartMenuCellsDocument`: the hit dice DS:09B0 /
09B7, the class, race, alignment and gender names DS:0B8B..0E5F, Modify's keypad keys DS:341E). Equal to the program's
segment on every one of those cells, and Create's 818 oracle cases match on it (`SotsbImporterTests`), and Train and H run on
module-built hooks (`SotsbHallFlowTests`). A module
imported before s156 has no `startMenu.json`: those entries refuse on the bottom line.

## 6. The window frame (s156)

SotSB has no frame tables (Curse's stone tables `root:1330`…, `cotab-frame.md`): every routine pushes fixed symbols to
the symbol drawer `tpov_020c:01c4` (far Pascal, pushed column, row, symbol, 0, 0; symbols 0x100–0x14D are symbol
block 4, 8X8D1 block 202 from tile 0, so 0x134–0x13B are its tiles 52–59). Pieces: 0x137 across, 0x135 down, 0x134 a
column's first cell under a row, 0x136 its last cell over a row; the 3D view's box 0x13B across, 0x139 down, 0x138 /
0x13A its columns' first / last cells.

| Routine | Draws |
|---|---|
| `root:19d0` (full window; 14 callers: start menu, camp, shops, pages) | interior (1, 1)–(38, 22) cleared; rows 0 and 23 across; columns 0 and 39 rows 1–22: 0x134, 0x135…, 0x136 |
| `root:1a90`(row) (divider) | the row across 0–39; 0x136 at (0, row − 1), (39, row − 1); 0x134 at (0, row + 1), (39, row + 1) |
| `root:1b26` | columns 0 and 39 rows 2–21 0x135, row 22 0x136, row 23 across (row 0 and the cells of row 1 stay) |
| `root:1d5f` (big picture, start-up) | interior cleared, `root:1b26`, divider 16 |
| `root:1c69` (3D layout) | `root:1d5f`; column 16 rows 1–15 capped; the view box rows 2 and 14 (columns 2–14) and columns 2 and 14 rows 3–13 capped |
| `root:1dbd` (fight) | (1, 1)–(38, 21) cleared, `root:1b26`, column 22 rows 1–21 capped, divider 22, row 23 cleared |
| `root:1e40` (`tpov_0100:0041`, the item page) | interior cleared, `root:1b26`, divider 8, column 19 rows 9–19 capped, dividers 16 and 20 (column 19 is not capped where row 16 crosses it) |
| `root:1bba` (the title's credits page) | the whole screen cleared; rows 1 and 23 across; columns 0 and 39 rows 2–22 0x135, **no caps** |

The symbols are in `root:1a90`'s pushes and `root:1c69`'s piece picks plus `add ax,0xF1`; a module does not carry them
(dropped s203: the shell draws its own frame). The Client (`SotsbFrame`, `Chrome.LineFrame`) draws its frames as lines
in its own order: rows across, a column's run between rows capped where a row stands just above / below it (only
while that cell still shows the row's symbol), a row or joint on column 0 or 39 capping that column's cells beside it
(`root:1a90`), the credits page without caps. DOSBox-X s156: the credits page and the 3D layout's frame cell for cell.

## 7. DOSBox-X frame checks (s156)

Compared cell by cell with the Client (EGA indices, script): the title's pages (logo, castle, name, names, credits),
the title menu, the start menu empty and with save A's party, Load's slot question, Begin's journal question, the
opening's big picture and pages, the 3D layout with the frame (section 6), the command line after a Load. Fixed: SotSB's
frame (section 6); block 3 at column 2, row 5 (section 1a); the start menu's list drawn unlit under Load's question (the list routine
draws its rows again without the highlight when it returns); text typed at Curse's × 3 ms (`root:57ec`, survey section 11b);
a game started from a save opens its command line on MOVE (Load returns here, then Begin).

Findings:
- **Y4** The command line's arrows: in SotSB the cursor keys at the command line pick the party member (the lit name
  moves), and **Move** opens a walk mode with the line "Exit" in which the arrows step (DOSBox-X s156: Up at 3,3 S
  moved the lit member; M then Up stepped to 3,4). The Client steps on the arrows at the command line. Area loop
  `tpov_0050:3db9` (its Move entry not read).
- **Y5** The demo (title menu, or the title left to run out) shows a party of three in DOSBox-X (Capet, Sieglinda,
  Averoes); the Client's demo has none (`SotsbNewGame(demo: true)`, script 3; where the demo's party comes from is not
  read, `tpov_00a1:07c2`).
- The save list's rows (QoL page, off by default; the program has no such list) were not compared on screen; their
  clock is `SaveBook.DescribeSotsb`'s, tested on the shipped save. Not play: the QoL page only shows the save's words.
