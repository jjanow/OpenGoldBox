# s66 lane A-screens: party menu, creation, camp Display and Cast compared on screen again

Closes `s60-lane-A.md` §5 "Not done": the drawing rows of the party menu / creation (0x19AE0, 0x1CD66) and the camp's
Display / Cast (0x187ED, 0x17CD2) had not been compared on screen since the s64 ledger fixes.

## Set-up

- Game: a v1.3 copy from the WizardWorks image (`por_dosbox_game.py`, code-wheel patch), one copy for DOSBox-X and one
  for the Client so their roster files stay apart. DOSBox-X 3000 cycles on Xvfb :91 (`dosbox_xvfb.sh`), the Client
  `--art dos --sound off --param STING` on Xvfb :92 (`client_xvfb.sh`); both started with the start word, so the
  introduction and the code wheel are skipped and both open on the party menu.
- Compare: whole 320 × 200 screens as EGA indices, DOSBox-X's window halved under its menu bar, the Client's window
  divided by its scale (`fight_frames.py`'s `Window.grab`, waiting for two equal grabs 0.3 s apart), counted per text
  row. Timed passages (casts, messages, exits) with `fight_frames.py grab` on both sides and `compare` (every Client
  frame looked up among DOSBox-X's).
- Known and not counted: the Client's grey key hints (camp screen rows 12–13, 724 px; explore rows 20–22) and its "_"
  after a typed line (28 px on row 24).
- Seeds: the roll page draws dice, so DOSBox-X's RandSeed DS:4428 was set to 1 in a save state taken at the party menu
  (F12+S, `fight_frames.py seed`, F12+L) and the Client started with `--seed 1`. A state taken on the 3D screen and
  loaded back garbled DOSBox-X's video (eight squeezed copies of the screen; the game ran on): the camp runs were made
  without a state (Bless, Protection, Resist Cold and Detect Magic draw no dice).
- Keys: DOS lists move on Home / End (and PgUp / PgDn), not on the arrows (camp.md, s42); the yes / no and portrait
  menus take letters (Return does nothing there in DOS: the Client's Confirm on the lit word is its own, as noted for
  the camp menu in combat-menu.md).
- The camp picture (the camp fire) animates while a camp menu waits, about 0.21 s a frame, on both sides; a still grab
  can catch either frame, so picture rows were judged on frame sequences, never on a single grab.

## Party menu (0x19AE0) — seen, 0 px

The empty menu, the menu with one member (the entries for a party, the list with its header), Add's roster list
(after the roster files were made alike), View's page and its exit, Modify and its exit: every screen 0 px.

## Creation (0x19EEB, 0x1CD66, 0x1D1AC) — seen, 0 px after two fixes

Human female fighter, then dwarf male fighter / thief:
- Race, gender, class, alignment lists: 0 px, the label row included (shown in both after Add left the list top at 0,
  hidden in both on a fresh start).
- Roll page: 0 px on the first roll and on five rolls again with N (seeded), both characters.
- Name prompt: 0 px empty but for the Client's "_".
- **Fixed: the typed name one column early.** START 0x7A73 draws each character from the prompt's length + 1 (0x7B0E;
  ecl-format.md "The ECL line inputs"); DOSBox-X types the name from column 17 after the 16-character prompt. The
  party-menu screen drew it from column 16 (the explore screen's typed line already used + 1).
  `PartyMenuScreen.DrawTextEntry`. Now only the "_" differs.
- Portrait menu: **fixed, two differences.** (1) 0x1CD66 redraws only the portrait (GAME.OVR 03D0:04F9, the picture
  part of the page) over the page the keep question left, drawn before the name was asked, so DOSBox-X shows no name on
  row 1; the Client drew the whole page with the name (it already hid it under Amiga art). (2) The menu routine is called
  with colours 0 / 15 / 10 (0x1CDAF–0x1CDBD): the words white, their capitals and the lit word green; the Client drew
  the usual green words with a white lit word. `PartyMenuScreen` (`PortraitMenuColours`, `hideName` for DOS too).
  After the fix Head, Body and the portraits stepped: 0 px.
- **Corrected note:** s52 wrote that the extended Left arrow leaves the portrait loop (scan 0x4B like K). The menu runs
  with the keypad flag 0, so the menu routine never returns an extended key; in DOSBox-X Left and keypad 4 did nothing.
  start-menu.md §3 step 7 corrected; nothing to change in the Client (it never followed it).
- Icon editor: the opening screen, Parts → Head → Next × 2 → Keep, color-1, Size → Large → Keep, Exit, the icon
  question: every screen 0 px. Back on the party menu with the new character added: 0 px.

## Camp Display (0x187ED) — seen, fixed

Save A (and a copy of it with Brother Sean's memorised spells set to five first-level spells, `fight_save.py
--spells`), Encamp, Magic, Display:
- The list (no effects; then with Bless, Protection from Evil / Good, Resist Cold, Detect Magic): 0 px. With the effects
  the list runs to two pages: Next, End through the rows, Prev, Home: every page 0 px.
- **Fixed: Display's exit.** Display ends with START 0x3379 (read s66; camp.md had START 0x27D9), the camp screen's
  redraw: the text box emptied, the party list and the picture again. DOSBox-X: the camp's opening message gone after
  Exit; the Client kept it. `CampScreens.Display` now ends with the same redraw as Cast (`Redrawn`). After the fix the
  exit's 25 Client frames all match DOSBox-X's but the key hints.
- The member's View from the camp (page, Items, its exit; Brother Sean): 0 px.

## Camp Magic → Cast (0x17CD2) — seen, fixed

- Cast list (Brother Sean, Darkstar): 0 px. Frame sequences (every Client frame equal to a DOSBox-X frame but the key
  hints): Bless on the party (save A; each message typed under its name, the pause, the next), Resist Cold on Sean with
  the target menu, Protection from Evil on a member. Protection from Good on Thrender and Detect Magic matched in their
  end state only (0 px; the DOSBox-X grab stalled on the animated camp picture and was stopped, so those two were keyed
  by hand).
- Darkstar's Sleep: the combat-only lines and the question over the list, equal (colours as s47).
- **Fixed: the no-spells message after the last spell.** With the last memorised spell cast (Bless) or lost (Sleep, Yes),
  the list comes back empty and draws nothing (0x239D6 returns before its window), so the message stands over the stale
  list page with the box's frame, and row 24 keeps what the cast left there (the list's menu line after Bless, the
  question's line after Sleep); then START 0x3379. The Client showed the camp screen under the message with row 24 blank.
  `CampScreens.CastMenu` keeps the last page under the message; `ExploreScreen.DrawOverPage` keeps a question's line on
  row 24 under the delays after it in the camp as it did in the temple (D s51).

## Tests

- `PartyMenuScreenTests.Creation_types_the_name_after_the_prompt_and_the_portrait_menu_is_the_programs`
- `CampPlayTests.Display_is_the_programs_list_an_empty_entry_then_names_as_labels` (now also: the text box emptied
  after Exit)
- `CampPlayTests.The_no_spells_message_after_the_last_cast_stands_over_the_stale_list`

## Open

- The camp picture's frame after a redraw was not tied to the program's frame counter (both sides animate; a single
  grab shows either frame). Not looked into further.
- The one-frame transients of DOS (the box frame drawn edge by edge, the rows blanked before a name is typed, the camp
  screen drawn in bands by START 0x3379) are not reproduced; they last 10–50 ms.
- The command line's Cast (DS:49F3 = 4 / 3) runs the same CastMenu; its row 24 under the no-spells message after a
  combat-only question was not seen in DOSBox-X (the kept-line rule is applied in the camp and the temple only).

## Ledger evidence

- 0x19AE0 → seen s66 (party menu, 0 px)
- 0x19EEB → seen s66 (creation lists, rolls seeded, name, icon editor: 0 px after the name column fix)
- 0x1CD66 → read s66 (colours 0 / 15 / 10, portrait-only redraw, keypad flag 0), fixed, seen 0 px
- 0x187ED → read s66 (ends with START 0x3379), fixed, seen (both pages 0 px; exit frames equal)
- 0x17CD2 → fixed (the empty list's message over the stale page), seen (frame sequences equal but the key hints)

## Left when the lane stopped (usage limit)

- The last two changes are committed but **not built, tested or seen**: `ExploreScreen.DrawOverPage` keeping the
  question's line on row 24 in the camp (Venue.Camp added to the temple's rule), and the frame-by-frame rewrite of
  `CampPlayTests.The_no_spells_message_after_the_last_cast_stands_over_the_stale_list`. The stale-page part of the
  no-spells fix was seen (Darkstar's Sleep: the list page under the message matched); row 24 there still showed the
  list's menu line where DOSBox-X keeps the question's line, which the uncommitted-to-screen rule is meant to fix.
- To do: build, run the three tests above plus the full Client and Core suites (with `GOLDBOX_POR_DIR`); rerun on
  screen Sleep → Y, a last Bless (row 24 must stay the list's line), and Sleep → N then another member's cast (no
  stale question line). Check that the new camp test fails without `ShowPageUnder(stale)`.
- **Seen s67** (built and tested in s66): DOSBox-X (EGA, 3000 cycles) against the Client on save A with Darkstar's
  memorised spells set to Sleep and Brother Sean's to Bless (`fight_save.py --spells 5:21 --spells 4:1`). Darkstar's
  Sleep → N, then Sean's last Bless: the list page, the question's line gone, the no-spells message over the stale
  list with row 24 the list's line, 0 px. Darkstar's Sleep → Y: the message over the stale list with row 24 keeping
  the question's line, 0 px; the Magic menu after it equal but the key hints (724 px, rows 12–13).
- Tooling: the Roslyn compiler server (VBCSCompiler) started by a build under `flock` inherits the lock's descriptor
  and holds the shared build lock until it idles out (~10 min), stalling every lane; build with
  `-p:UseSharedCompilation=false` under the lock.
