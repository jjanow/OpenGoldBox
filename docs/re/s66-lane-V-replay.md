# s66 lane V-replay: the introduction and the end screens again in DOSBox-X

Scope: the "Open" bullet of `s60-lane-V.md`: the introduction and the end game had not been compared on screen since
the s60 / s64 fixes (text routine, glyph map, colour 13 of unmasked pieces, icon masks, intro and end-game oracles).
This lane re-ran them in DOSBox-X next to the Client (`--art dos`), whole 320 × 200 screens as EGA indices, and the
other end screens of the test saves B–I.

## Set-up

- Game copy: `por_dosbox_game.py` (v1.3, code-wheel patch) into a scratch folder; test saves B–I written into it by
  `por_test_saves.py` (H copies FINAL5 to FINAL2). The same folder is `--game` for the Client, so both sides load the
  same save and run the same step.
- DOSBox-X on Xvfb (`dosbox_xvfb.sh`, svga_s3), the Client on Xvfb (`client_xvfb.sh`, `--art dos --sound off`).
- Every distinct frame grabbed on both sides with `fight_frames.py grab` (python-xlib, about 800 grabs a second on
  DOSBox-X, 330–380 on the Client), each reduced to EGA indices. Two checks per run:
  1. every Client frame looked up among DOSBox-X's (`fight_frames.py compare`);
  2. every DOSBox-X frame held 0.2 s or more looked up among the Client's (the other direction: a screen the Client
     never shows).
- Frame order: the sequence of DOSBox-X frames that also occur in the Client, repeats collapsed, against the
  Client's sequence.
- DOSBox-X boot to a save: Return on the logo (the key stays in the buffer: the title, credits and code wheel go
  past, start-menu.md §1a), L, the slot letter, then Up (one step: vector 0 runs the test code). The Client starts
  with `--save X` and gets the same Up.
- "0 px" means every pixel of the 320 × 200 screen, except where noted "outside the Client's help lines": the
  Client's own two help lines (rows 20–22, drawn whenever the text window is empty, no option to hide them;
  dosbox-trace-method.md "Screen checks with test saves").

## 1. The introduction (GAME.OVR 0x6FB)

DOSBox-X at **20000 cycles** (the s23 decision: the lightning shows at that rate; the Client's loop runs at 40
passes/ms), no key, 45 s; the Client with no `--save` / `--area`, 35 s.

| Screen | Result |
|---|---|
| Logo (TITLE block 1) | 0 px |
| Title (TITLE block 2) | 0 px |
| Title with a flash (register 1 as 9, 11, 15) | 0 px: every flash frame of the Client (27) equals a DOSBox-X frame |
| Credits page (0x2DA) | 0 px |
| Party menu after the intro | 0 px (against DOSBox-X's party menu after the code wheel, from a separate boot) |

All 31 Client intro frames equal a DOSBox-X frame (the 32nd is the party menu, which DOSBox-X shows only after the
code wheel; compared separately as above). Timing, recorded only (frames are compared, not machine time; s23, s27,
s40): first burst 0.83 s into the title in both, credits held 10.00 s in the Client and 10.03 s in DOSBox-X. The
flashes' Delay lengths are about 0.65 × nominal at 20000 cycles (Delay calibration, machine time; start-menu.md
§1a). The logo's 5 s hold was not measured (the Client's grab starts after its window is up); its end time is
compared with the program in `IntroProgramTests` (s64).

DOSBox-X frames the Client does not show, none a difference: the emulator's boot screens; the start-up loading
message on row 24 (start-menu.md §1: the Client draws it on neither platform, its loads take no time); the logo,
title and credits pages part drawn (the program draws them over machine time); grabs torn in the middle of a palette
change (a frame with one pixel of the old colour); the code wheel (not ported).

## 2. The end game (save H, 0x20941)

DOSBox-X at 3000 cycles, 80 s; the Client 55 s. Speed and party as save A (six members).

- Every Client frame from the step to the redrawn screen (156) equals a DOSBox-X frame: the dragon's four frames, the
  spirit's six (over the arena picture 3 and the party figures), block 8's frames and the last screen. **0 px.** The
  screen before the step and the redrawn screen after it: 0 px outside the Client's help lines.
- Frame order equal: the dragon 15 loops of 1-2-3-4, the spirit 15 loops of 1-2-3-4-3-2, block 8 once.
- Loop times (recorded): the dragon 0.540 s a loop in DOSBox-X, 0.549 s in the Client; the spirit 1.212 s and
  1.208 s (s24: 0.550 / 1.199).
- DOSBox-X frames held 0.2 s or more that the Client does not show: three, each held about 1.5 s:
  - the three lines over the 3D view before picture 1 and the dragon appear;
  - the six lines over the dragon's last frame before the spirit appears (picture 3 and the figures are drawn into
    the buffer and show with the spirit's first frame on both sides);
  - the four lines over the spirit's last frame before block 8 appears.

  `EndGame.Steps` (compared step by step with the program by `por_endgame_oracle.py` / `EndGameProgramTests`, s64)
  has no pause between a line group and the next block: the program's next step is the block's load. So these are
  disk time, the departure already written in training.md (s24, "Not modelled: load time") under the s39 / s40
  machine-time rule. The same load time makes the dragon's first frame and block 8's first frame show shorter in
  DOSBox-X (the clock starts before the load).

## 3. The other end screens (saves B–G, I)

DOSBox-X 45 s from the boot, the Client 20 s from its start (E again with three Returns: 62 s / 30 s). The screen
before the step is 0 px outside the Client's help lines on every save; that frame is left out below.

| Save | Screens after the step | Result |
|---|---|---|
| B | DAMAGE kills the party: the six lines typed, the wipe window | 0 px, every Client frame (78) |
| C | DAMAGE of 1, then PROGRAM 0: the training hall | 0 px, every Client frame (104) |
| E | ADDNPC, TREASURE, COMBAT with no monsters: the NPC share window typed, Return, the summary, Return, the loot menu | **fixed** (below); after the fix the share window and the summary 0 px, the loot menu 0 px outside the Client's member hint (rows 12–13, `ExploreScreen.ChoiceHint` / `MemberHint`) |
| F | a shop | 0 px outside the Client's member hint (rows 12–13) |
| G | a temple | 0 px outside the Client's member hint (rows 12–13) |
| H | the end game | section 2 |
| I | PRINT, PROGRAM 0, PRINT, HMENU: the hall and the text box after it | 0 px, every Client frame (24) |

**D** (a 1-HP party against eight goblin guards, Quick on every combat menu, `fight_frames.py grab --rule QUICK=q`;
DOSBox-X at 20000 cycles for speed, only the end screens to be compared): DOSBox-X reached the party-destroyed
window. The Client's fight takes its own dice: one run ended with the party winning (seed from the clock), a second
(`--seed 5`) was still fighting after 300 s. The window was not compared this session; it is the same window as
save B's (0 px above) with the fight's last row 24 under it (s39, `PartyDestroyedRowTests`).

E's third Return, on the loot menu, opened View in the Client and did nothing in DOSBox-X: the s48 / s50 rule (the
Client's Return answers the lit word), not a difference.

## Fixes

1. **The NPC share window with no fight before it keeps the area's row 24** (`ExploreScreen.Draw`). Save E's COMBAT
   has no monsters, so the program goes from the area screen straight to the share window (0x6866 → 0x695E: the
   window 03F1:02E8, its lines 0709:0768, then the menu routine; nothing writes row 24 before the key line). DOSBox-X
   kept the area command line on row 24 while the share's lines typed (789 pixels on the row in every typing frame).
   The Client blanked the row: it kept only a **fight's** last row 24 (s39) and dropped its copy whenever the area
   screen was drawn. It now keeps row 24 as the last area screen drew it, the fight's copy still taking its place
   after a fight. After the fix all 29 Client frames of the share window equal DOSBox-X frames. Test:
   `PartyDestroyedRowTests.With_no_fight_before_it_the_npc_share_window_keeps_the_area_command_line`.
   DOS only: under Amiga art the row stays blank as before (the Amiga menu routine blanks row 24 on its ways out,
   FS-UAE s44; its share window after a COMBAT with no monsters was not seen in FS-UAE).
   After the fix the Client side of B, C, F, G, H and I was grabbed again against the same DOSBox-X grabs: results
   unchanged (H's frame order equal apart from the screens before and after, as above).

## Tests

`PartyDestroyedRowTests.With_no_fight_before_it_the_npc_share_window_keeps_the_area_command_line` (new). Full suites
with `GOLDBOX_POR_DIR` set (`GOLDBOX_POR_AMIGA_DIR` not set): Client 623 passed, Core 1307 passed + 31 skipped (s60 had 3 with
the Amiga folder set as well).

## Questions for the user

None. The three DOSBox-X-only end-game frames and the shorter first frames are disk time (the existing load-time
departure); the Client's member hint and help lines are its own, as before; Return on the loot menu is the s48 / s50
rule.

## Open

- Save D's party-destroyed window after a real fight not compared in the Client this session (the fight's dice
  differ per side; neither Client run ended with the party destroyed within 300 s).
- The intro under Best / Amiga art (the Amiga intro) and the Amiga end game were not part of this lane (DOS only).
- The Amiga share window after a COMBAT with no monsters (row 24) not seen in FS-UAE; the Client keeps it blank.
- The Client suite was run before the Amiga gate (623 passed); after it only `PartyDestroyedRowTests` and
  `AfterCombatTypingTests` (5 passed). Whether the new test fails without the fix was not run (by reading: the row
  is blank without it).
- The overland view and a mirrored combat icon (the other half of s60 lane V's open bullet) stay open.
