# Pools of Darkness: the end game, the intro and the ending (DOS v1.10)

Status: read in the programs (P) in session 176; section 2's chain run in DOSBox-X in s187. Addresses: `GAME.EXE` /
`GAME.OVR` as in `pod-routine-ledger.md` (`root:off`, `tpov_NNNN:off`, DS = paragraph 9E7h); `CONTROL.EXE` as
`ctl:off` (offset in its load image, Ghidra project `~/snap/ghidra/common/podctl110`, made s176 from
`retrore load CONTROL.EXE`). Sound: `sound.md` section 11. `[?]` = not settled.

## 1. The chain of programs (P)

`START.BAT`: `startup` (STARTUP.EXE, the set-up questions, writes `POOL4.CFG`), `snd` if `SND.COM` exists (the
DigPak driver the set-up copied, resident; `sound.md` section 11), `control %1 %2 %3 %4`, `snd U` (unload).

`CONTROL.EXE` (Turbo Pascal, 4,000 bytes; its main `ctl:0038`):

1. Reads `POOL4.CFG`: the first line's character is the sound answer; `6` (silent) gives VACE's sound flag `0`,
   anything else `1`. The second line's letter is the display: `E` BIOS mode 0Dh and VACE video mode 2, `T` mode 09h
   and 3, `V` mode 13h and 4. Sets the BIOS mode.
2. Runs `vace.exe <mode> INTRO 1 <flag>`: the introduction (VACE plays `INTRO.ACF` with `INTRO.BMA`, music `P1.SMS`).
3. Runs `game.exe 0 <p1> <p2>` (CONTROL's first two parameters after the constant `0 `, ctl:001d), in a loop:
   - exit code **17h**: runs `vace.exe <mode> FINAL 1 <flag>` (the ending: `FINAL.ACF` / `FINAL.BMA`, music
     `P3.SMS`), then `game.exe 1 <p1> <p2>` (the constant `1 `, ctl:0035);
   - any other exit code: the loop ends, the display mode is set back and CONTROL ends.

So the ending is not drawn by GAME.EXE: GAME quits with code 17h and CONTROL plays the ending animation, then
starts the game again.

## 2. The end of the game in GAME.EXE (P)

- **ECL PROGRAM 1** (`tpov_0040:1f1f`, `pod-ecl.md` "PROGRAM ids"): `tpov_0043:0000` saves the party to slot **Z**
  (`tpov_006e:2989` with (0, 1): no party trimming, slot Z of the directory DS:8750 without asking), then
  `root:6700(0x17)`: the sound stopped (`root:6c66`), the screen restored, `Halt(17h)`. This is the end game's exit:
  CONTROL then plays FINAL and starts GAME.EXE again with the argument `1`, which loads slot Z at once (below).
  PROGRAM 1's one use in the module (s187, every block of ECL1.DAX decoded) is block 75 at $966C, after the final
  fights (Xoham, the balor): the crystal's line, three DELAYs, `$02EE := 255`, PROGRAM 1. Block 75's
  init (8014) tests $02EE first: 255 goes to $966F, Elminster's closing pages ("AS IF FROM FAR AWAY, ELMINSTER
  SPEAKS.", PICTURE 0x83, four pages, "THE CRYSTAL IS ALL GONE. THE FOG OF FORGETFULNESS LIFTS..."), then $003A := 4,
  $0025 := 9, $0026 := 4, NEWECL 24: Phlan at 0,5 facing east ("YOU STAND ONCE AGAIN ON A PEACEFUL STREET IN
  PHLAN."). So the closing words are shown by the restarted GAME, from slot Z, after the VACE ending. Block 1 (the
  developers' jumper, unused by the game) also runs PROGRAM with a typed number (CMD, COMMD, "WHAT PROGRAM # DO YOU
  WISH?", $8677).
- **GAME.EXE's start** (`root:0106`..`:01b0`, s176): `ParamStr(1)` is compared with the constant `1` at `root:0000`
  (`root:9ce3`, `root:8dc4`). Equal: DS:C5C0 := 1, the save loader `tpov_006e:203e` with its argument set (kind 2:
  `savgamz.pty` and its members in DS:8750's folder; DS:8750 is never written, so the empty string: the program's
  folder, not the save path; each file erased after reading, `pod-save.md`), DS:880C := DS:880D, the redraw
  `tpov_00ec:2ed1`; then the main loop skips the title (`tpov_003d:00fc`), the demo choice, the copy-protection question
  (`tpov_0049:00f4`) and the start menu (`tpov_0075:011f`) and enters the area loop. DS:C5C0 is never cleared, so
  in that run the start menu does not come back when the area loop returns (when it returns not traced: shell flow, presentation s193).
  Otherwise (`0` or nothing): the title and the start menu. Ported: `PodControl`, `PodGameStart` (Core,
  `src/GoldBox.Core/Game/PodEndGame.cs`; tests `PodEndGameTests`). **DOSBox-X** (s176): a game copy with the shipped
  slot A copied to `SAVGAMZ.PTY` in the program's folder, `GAME 1`: no title, no question, no start menu; the party's
  area at once (the shipped save's square 7,13); `SAVGAMZ.PTY` and the six members' `.SAV` / `.THG` / `.EFX` were
  erased.
- **No start word** (s215 lane W4, closes s211-D's "no START WORD on PoD"): the program reads `ParamStr` (`root:9ce3`)
  at four places only, and never with index 2. `root:0121` index 1 against `1` (the restart above, not a word to
  type: the program's own resume); `tpov_0068:02a9` index 3 against "Gem" (DS:C5A6, copied from DS:3D41 by
  `root:73f0`), in the command loop `tpov_0068:0214` when global byte 0x19 is set (the area map's developer switch);
  `tpov_0075:26c4` index 3 against "HALIBUT" (CS:2640, the Modify gate, `pod-start-menu.md` section 4); `tpov_00a1:3d93`
  index 3 against "Helm" (CS:3D65, Alt-X, `pod-combat-ai.md`). So PoD has no word that skips the title or the copy
  protection like PoR's STING or Curse's and SotSB's `root:0000` / debug word; the title always shows unless the
  restart's `1` resumes. The Client keeps PoD's START WORD for Alt-X only (`ExploreScreen.AltXAllowed`, ParamStr(3) =
  the word's second place in START.BAT's `game.exe 0 %1 %2`); "Gem" and "HALIBUT" stay left out (developer switches).
- **DOSBox-X, the whole chain** (s187 lane E; fixtures `tests/fixtures-private/pod/dosbox-v1.10/end-game`, saves
  `end_jumper` / `end_epilogue`): GAME 0, slot A = `end_jumper` (script 1, $02E5 = 1, $02E6 = 2: the jumper's third
  page at once), Begin, the journal word, `c` (CMD), `c` (COMMD), `1`, Return: GAME exits at once, and the program's
  folder gets `SAVGAMZ.PTY`, `CHRDATZ1`–`6` `.SAV` / `.THG` / `.EFX` and `VAULTZ.DAT` (its global area $0016 = 1,
  $02E5 = 1, $02E6 = 2, modes 4 / 4). `VACE 2 FINAL 1 0` plays the ending (~30 s, no key), `GAME 1`: no title, no
  question, no start menu, the jumper's page again with the party (7,13 N 00:00 under the list); every slot-Z file
  but `VAULTZ.DAT` erased. With `end_epilogue` as `SAVGAMZ.PTY` (script 75, $02EE = 255), `GAME 1` shows the closing
  pages above and lands in script 24 at 0,5 E. (CONTROL.EXE itself, run in DOSBox-X, played the intro and then fell
  back to DOS without starting GAME (an emulator matter, machine artifact s193); GAME and VACE were run by hand in its order.) The
  Client matches both on Xvfb (keyboard, `--save` with the PTY) and `PodEndGameFlowTests` drives both headless; the
  Client's slot Z equals the original's byte for byte (global area, position, modes).
- **ECL PROGRAM 2**: quit to DOS, `root:6700(0)`, no ending.
- **The ENDING PAGES option** (s126: the ending's timed pages wait for a key, on by default) has nothing to hold in
  PoD's VACE ending: FINAL draws nothing in the caption rows 174–199 (0 of its 58 frames, where INTRO's captions
  show in 120 of 133) and no text elsewhere in the frames looked at; whatever words close the game come from the
  final script before PROGRAM 1 (the VM runs that script, so its words show as the program's). FINAL ignores keys (op 14, no op 13: `pod-vace.md` section 2);
  taken s176: the Client plays it timed, as the program.

## 3. tpov_00ff: not the end game (P)

The ledger files the unit under "end game" because ECL PROGRAM 0 calls `tpov_00ff:0000` (as Curse's ending
`tpov_00ac:111c` is called from its PROGRAM handler). Read s176, its three routines are the party marker's
background save on the view:

- `tpov_00ff:0000` (82 instructions): at the party's map position (global area DS:87F8 bytes +25h, +24h, each + 1)
  grabs the screen rectangle under the marker into the buffer DS:9DB8 (`root:28f4`: the EGA planes through the
  graphics controller 3CEh, the Tandy and VGA by rows, by the display mode DS:8834), draws the marker sprites DS:9DBC
  and DS:C5A1 over it (`root:23f4`, frames 0 and 1), puts the composed rectangle back (`root:2b1b`), then clears
  DS:884E (A8h bytes), DS:88F6 (150h) and DS:8B96 (150h) and fills DS:8A46 (150h) with FFh. Callers: the area-loop
  routines `tpov_0040:07db`, `:11fd`, `:1ec2` (camp), `:1f1f` (PROGRAM 0, after the start menu and
  `tpov_00ec:2ed1`'s redraw) and the step `tpov_0068:0153`.
- `tpov_00ff:00cc` (17): puts the saved background DS:9DB8 back at the party's position (`root:2b1b`): the marker
  erased before a step (`tpov_0068:015e`).
- `tpov_00ff:00f6` (4): empty (the unit's initialisation, called by the start-up `root:007f`).

These are view drawing (lane of the overland / area view), with nothing of the ending. The meaning of the four cleared
tables is not read (view drawing: presentation, s193).

## 4. The intro and the ending animations: VACE (P; decoded s176 in `pod-vace.md`)

`VACE.EXE` (17,664 bytes, Turbo C++ 1990; "VACE: AnimationControlEngine System MultiDriver Viewer", Kerry L. Bonin,
revision 1.1, August 16, 1991): `VACE VideoMode AceFile VideoFlag SoundFlag`; video modes 0 HGC, 1 CGA, 2 EGA, 3 TGA,
4 VGA, 5 XVA, each with its `*.DRV` (PoD ships EGA.DRV, TGA.DRV, VGA.DRV); the ACF names a song file and a song
number and a sound driver id (its messages); VACE loads `SOUND.COM` (the music driver of `sound.md` section 11.2) and the `.SMS`
file. **ACF framing** (s176, both files parse to their end): records `[length][opcode][payload]`, the length
counting both header bytes; the payload's words are big-endian (the files' byte pairs are swapped against the PC's
order). Opcode counts INTRO / FINAL: 0: 13 / 7, 1: 1 / 1, 2: 1727 / 690, 3: 133 / 58, 5: 14 / 6, 8: 1 / 1, 9: 1 /
1, 11: 8 / 3, 12: 8 / 3, 13: 1 / 0, 14: 1 / 1. Read from the data alone: opcode 8 (the first record) is the song:
word 1 and an 8-character name `P1` (INTRO) / `P3` (FINAL) padded with spaces, i.e. `P1.SMS` (= MUSIC.DAX block 1,
byte for byte) and `P3.SMS` (= block 3); opcode 2 is a palette entry: index, red, green, blue as 6-bit levels
(INTRO's first sixteen are the EGA colours: index 1 = (0, 0, 2Ah) blue, 2 = (0, 2Ah, 0) green, …). The rest
(all opcodes, the BMA frames, the timing, the fade) is read and confirmed in `pod-vace.md`; the record words are
little-endian (the byte-swapped look above is the name's characters, stored high byte first).

## 5. The demo

GAME.EXE's start-up sets DS:880E (`root:02e7`); a non-zero DS:880E makes the area loop start script 4 and skips the
key reader in `root:6887` (`dosbox-trace-method.md` "Pools of Darkness"): the attract demo, as SotSB's (presentation, s193; when
the start-up sets it, from the title's timeout or a parameter, is not read).
