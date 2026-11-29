# s68 lane M: the Amiga [release] items in FS-UAE (PLAN Next (2), s66 leftovers)

Scope: PLAN Next item (2) (Amiga) and the s66 leftovers that need FS-UAE: the intro and end game under Best / Amiga
art, and the Amiga share window after a COMBAT with no monsters. Game texts are described here, never quoted.

## Set-up and method

- **FS-UAE** 3.2.35 (A500, Kickstart 1.3 as in the s60 notes) on Xvfb :160 and :163–:164 through phantasie-remaster's
  `fsuae_run.sh` / `fsuae_drive.py`, sound to `agents_mute`, two disk copies (A with the code-wheel patch, B in df1),
  extra config lines `zoom = 640x400` and `keyboard_key_insert = action_key_alt_left` (the host's Insert is the
  Amiga's left Alt; FS-UAE keeps the host's left Alt for its own keys).
- **Test saves:** new tool `tools/scripts/por_amiga_test_saves.py` writes `save/savgam<L>.dat` and the letter file into
  a disk copy with xdftool: disk A's save A with a test script (por_test_saves.py's codes, or the ECL area, cells,
  position and location type of a DOS save such as one written by `goldbox-tools save-overland`), plus cell edits
  (big-endian, `--cell L:ADDR=VAL`). New test script `money-temple` in `por_test_saves.py` (a loot with every coin kind,
  250 platinum among them, then a temple) for both machines.
- **Exact frames:** FS-UAE's own screenshot (F12+S), its full image halved and cut at (35, 19) (s60's method). The
  pointer covers a few pixels; it is left out of every count below. x11grab recordings of the window are used for
  sequences (3 host pixels per Amiga pixel; row 24 sampled back for the camp-only message).
- **Timing is not judged:** the host was busy (a game running), so FS-UAE ran well below real time at `nice 19`
  (one boot took three to five minutes); durations from these runs are not evidence.
- **Clicks skip the intro:** a left click during the pages ends them (the waits and holds test the button), so only the
  intro run sat through all nine pages.
- The Client ran through `client_xvfb.sh` (`--art amiga`, `--art best`), DOSBox-X through `dosbox_xvfb.sh` (EGA, 3000
  cycles) for the DOS cross-check.

## Results

| Item | Outcome |
|---|---|
| Position after the recovery text (FS-UAE 20,17 W, Client 19,16 W) | **fixed** (Client), seen in DOSBox-X and FS-UAE |
| Overland arrow's facing under the river message | **fixed** (found on the way; regression guard for the fix above) |
| The cure's message (1000 gold) | **seen**; one difference fixed (row 24) |
| Trade / Drop amount question, electrum and silver | **fixed** (electrum), all four questions 0 px after the fix |
| Recolour beam input `[?]` | **settled**: machine timing; the Client's random source stands |
| Left Shift / left Alt on the overland command line | **seen**, equal |
| Pen-24 timed messages | **seen**, 0 px (river, hall refusal) |
| Camp-only spell message in a fight | **seen**, glyphs 0 px |
| The helpless status word | **closed by citation** (FS-UAE s46, panel pixel-equal; code unchanged since) |
| Three handler texts' case | **question** (no Amiga counterpart exists) |
| Scribe warning | **open** (set-up needs a scribe-flagged scroll on the Amiga) |
| Intro under Best / Amiga | **seen**: pages 0 px once shifted; the Amiga shows them 2 px right / 1 px up: **question** |
| End game under Best / Amiga | **seen**: pictures 0 px; **fixed** the Amiga's own text lines |
| Amiga share window after a COMBAT with no monsters | **seen**, 0 px; row 24 blank as the Client keeps it |

### 1. Position after the land's recovery: fixed

The same overland save on all three machines (`save-overland 27 3,20,W 4AB3=254 4AA2=0`; the Amiga copy by the new
tool), the same keys: West, West, wait, Return.

- **DOSBox-X:** after Return the pyramid's picture and question at **20,17 W**.
- **FS-UAE:** the same, 20,17 W (s60 had screenshotted the Amiga before its disk load finished, with the text still up).
- **Client:** 19,16 W. Block 26's vector 0 (ECL7 block 26 at $9AE0 → $AE8F): after the recovery text the party is put
  on 7,17 and CALL $2C90 redraws (the script init left a redraw flag), the river animation runs, then $AF35 / $9F80 put
  it on 6,16 and CALL $2C90 again, with no flag up, so no redraw: the line keeps 20,17 under the question. The Client
  computed the line live.
- **Fix:** `ClientPlayer.DrawnPositionLine` is the line as the program last drew it, taken at each draw point (every
  site that clears `PositionLineErased`, a turn's `ViewDrawn`, the start of a command, the rest's end); while a command
  runs the explore screen shows it. At the command prompt the line is live as before. Test
  `OverlandScreenTests.The_pyramid_question_after_the_recovery_stands_under_the_position_line_as_last_drawn`.
  Spec: geo-format.md, the position line as drawn. Checked in the Client (DOS art) that the camp still shows its
  camping word on entry and the new time after a rest (both draw points the snapshot takes).
- **Found by the fix's check:** on the overland an arrow sets the facing and the line shows it before the step: the
  river's message stands under the new facing on both originals (DOSBox-X and FS-UAE, 18,19, East). Core raises
  `AreaLoop.TravelFacingSet`; the river test asserts the facing on the line. Full Client suite green after both.

### 2. The temple cure with 1000 gold: seen, row 24 fixed

Save `money-temple` (FS-UAE letter C, Client F): Take every coin kind, the temple, Heal, cure blindness on a member who
is not blind, cast anyway, pay.

- The price text, the pay question, the name and the cure's message match as in s60.
- **Fixed:** while the cure's message shows, the Amiga's row 24 is **blank** (the menu routine blanks it on its way
  out); DOS keeps the pay question's line (D s51) and the Client under Amiga art showed the heal list's line.
  `ExploreScreen.DrawOverPage` blanks the row under the Amiga pages (temple and camp delays after a question). Seen in
  the Client after the fix (row 24 blank under the message, then the heal list's line). The temple side is seen in
  FS-UAE; the camp side (a combat-only spell's question, then the no-spells message) is read from the menu routine
  (FS-UAE s44: it blanks row 24 on its ways out), not seen. Test
  `CampPlayTests.Row_24_under_the_delays_after_a_camp_question_keeps_the_question_on_DOS_and_is_blank_on_the_Amiga`.

### 3. Trade / Drop amount question: fixed

View → Trade (to a member) and View → Drop, electrum then silver, on FS-UAE and the Client.

- **Electrum:** the Amiga's question names the coin in lower case, the label Take's question uses (the strings 0x2581C
  copies; Amiga hunk 20 +0x3A8): its first letter is the font's lower-case e, whose row 3 differs from the capital E.
  The Client used DOS's DS:0FFA name, which is capitalised. Fixed: `CombatSheet.AmountCoinName` (Take's label under
  the Amiga pages) for Trade's and Drop's questions. Test `AmigaCoinNameTests`. After the fix the Trade and Drop
  electrum questions are **0 px** in rows 22–24 (seen in the Client).
- **Silver:** 0 px before and after (the font's s and S are alike).
- The same change applies to the fight's Drop (`CombatItemScreens`): read, not seen in either emulator.

### 4. The recolour's beam input: settled

The generator (hunk 27 +0x72C8) turns its state byte through two nibble tables and adds the beam position bytes
(VHPOSR's low byte, then its high byte) with no Disable or Forbid around the recolour loop (hunk 27 +0x7160), so the
bytes depend on where the beam is when each pixel is reached: interrupts, DMA and the moment the player's key came.
**Two FS-UAE boots** of the same save, same keys: the view before and after the recovery is the same on both (0 px),
the random passes in between differ in 30 to 880 Amiga pixels per view. So the original's pattern is not repeatable
even on itself, and the Client's beam bytes from its own random source are the faithful model; no banding or
structure was visible in the passes. `[?]` removed from the spec (por-art-formats / s60 note).

### 5. Keys on the overland: seen

On the overland command line (after the pyramid's Go Back): left Shift went from the first member to the last; the
Amiga's left Alt (host Insert mapped) went to the next member, twice. The Client's `AmigaMemberKeys` does the same
(seen). The left Alt on the 3D command line was not tried; it is the same handler (hunk 19's menu routine).

### 6. Pen-24 timed messages: seen

- **The river's timed message** (save-overland 26 at 5,19 N, speed 9 in $49FC; East): the line in pen 24 on row 24,
  **0 px** against the Client but the pointer.
- **The hall's Modify refusal** (disk A's party after DAMAGE then PROGRAM 0; Modify on the first member): the name and
  refusal in pen 24 on row 24; the refusal's text 0 px against the Client (names differ; one pass-2 pixel at the
  name's end). The first try hung FS-UAE in the hall's load (its log filled with an event-queue overflow); the second
  boot reached the hall.

### 7. The camp-only spell message: seen

Disk copy with Melcar's memorised list given spell 14 (a camp-only first-level magic-user spell: table byte 11 = 0);
the same with Darkstar in a DOS fight save (`fight_save.py … --spells 5:14,21`), the goblin guards fight. Cast → spell
14: both show
the camp-only message on row 24 in green at column 0, then the fight menu. Glyph masks **0 px** apart (FS-UAE from a
recording). The Amiga's memorised spells are at record 0x17 as on DOS (seen: the list showed the edited spell).

### 8. The helpless status word and the three handler texts

- **The helpless status word:** FS-UAE s46 saw it on the fight panel pixel-equal to the Client (combat-menu.md); the
  panel's status line (`CombatScreen.DrawPanel`) has had no commit since s46's. Closed by citation.
- **The three handler texts** (Alt-M's refusal, Alt-X's message, handler 77's hold): the Amiga program has no text for
  any of them (no Alt-M / Alt-X; its handler 77 only prints its not-affected text) and their paths are off under Amiga
  art unless the `--amiga-alt-keys` option is on (or handler 77 runs on DOS rules, user s48). FS-UAE can never show
  them, so their case is a choice: **question** below.

### 9. Intro under Best / Amiga: seen

FS-UAE with the full intro (no clicks), shots every few seconds; the Client `--art amiga` and `--art best` frames.

- All nine pages and the black between them are **0 px** against the Client once the Amiga's picture is moved
  **2 px left and 1 px down**: the intro's own screen (hunk 4's copper list) is shown 2 px right of and 1 px above the
  program's screen. The main menu after it is 0 px at the Client's origin (but the pointer), so only the intro's screen
  is shifted.
- Best plays the same pages (0 px against Amiga).
- **Question** below (where the Client should draw the intro).

### 10. End game under Best / Amiga: seen, fixed

FS-UAE disk A with PROGRAM 8 (letter E) against the Client `--art amiga` (DOS save H).

- Every frame caught of the dragon, the spirit and the drying pool: **0 px**.
- **Fixed:** the text box. The Amiga draws its own strings (no quotation marks, one double space single); the Client
  drew the module's DOS texts in the program's case. The importer (0.7.43) reads the 13 lines from the program
  (`PorAmigaText.EndLineKey`: the `pea` of each string at hunk 13 +0x26E4–+0x283E) and `HallScreens.EndGameSequence`
  draws them under the Amiga pages. After the fix the text box is 0 px but for two pass-2 pixels at x 312 on the two
  38-character lines, which the Amiga leaves over the box's right frame and the Client does not `[?]` (open).
- The Amiga draws the next lines before the next block has loaded (disk time; the Client loads at once).
- Under Best: the Amiga pictures with DOS's texts and font (as built; not changed).

### 11. The share window after a COMBAT with no monsters (Amiga): seen

Disk A with por_test_saves' slot-E script (letter D): after the step row 24 goes blank (the command line is gone), the
share window's lines come, then the key line. The Client under Amiga art keeps row 24 blank while the lines type, then
the key line; the finished window is **0 px** but the pointer.

## Fixes (commits on this lane)

- `ClientPlayer.DrawnPositionLine` / `ExploreScreen.ShownStatusLine`: the position line as last drawn while a command
  runs; `AreaLoop.TravelFacingSet` (overland arrow's facing); the rest's release takes the line again.
- `CombatSheet.AmountCoinName`: Take's lower-case amount label in Trade's and Drop's questions under the Amiga pages.
- `ExploreScreen.DrawOverPage`: under the Amiga pages row 24 is blank under the delays after a temple / camp question.
- `PorAmigaText.EndLineKey` (importer 0.7.43) and `HallScreens.EndGameSequence`: the Amiga end game's own lines.
- Tools: `por_amiga_test_saves.py` (new), `por_test_saves.py` `money-temple`.

No original bug was found; `original-bugs.md` unchanged.

## Questions for the user

1. **The Amiga intro's screen position.** On the Amiga the intro's pages show 2 px right and 1 px up of where the game
   screen sits (the intro has its own screen and copper list); the Client draws them at the game screen's origin. Move
   the Client's intro pages by (+2, −1) under Best / Amiga to match the A500 picture, or keep them aligned with the
   game screen?
2. **The three handler texts' case under the Amiga pages** (Alt-M's refusal and Alt-X's message, reachable only with
   the `--amiga-alt-keys` option; handler 77's hold, on DOS rules under every art): the Amiga program has no such
   texts. Keep DOS's bytes in their stored case (as now), or draw them in the case style of the Amiga's other fight
   texts?

Both settled by the user in s69: (1) kept lined up with the game screen; (2) DOS's stored case kept (as now).

## What remains

- The scribe warning under the Amiga pages: needs a scroll whose spell is flagged for scribing in an Amiga character's
  items; the Amiga item record (65 bytes) is not decoded, so it was not set up.
- The end game's two pass-2 pixels over the text box's right frame on the 38-character lines `[?]`.
- Left Alt on the 3D command line not tried (the overland's was).
- No timing from these FS-UAE runs (host load); the s60 pace notes stand.
