# s64 lane T: text, window, prompt and timing routines; the introduction

Every routine below was run under unicorn (no DOSBox-X). Three new oracles, four new test classes (Client.Tests).
Drawing is compared as pixels: the oracle `por_textdraw_oracle.py` models the EGA (sequencer map mask, graphics
controller set/reset, rotate, mode and bit mask; write modes 0 and 2; both pages A000 / A200), fills the screen with a
pattern first (so a transparent draw would show), uses a made-up 256-glyph font (glyph 32 blank as the game's), and
logs every 8 × 8 cell the routine wrote. The test draws the same case with the Client's drawing (`TextFont.Draw`,
`Chrome.Clear` / `Box` / `FrameCell`, `IntroScreen.DrawCredits`) on the same pattern and compares every pixel of the
screen. Only the EGA branch is modelled (CGA / Tandy are not followed by the Client, as noted for 0x649C).

## Routines

| Routine | Status | Oracle / test | Note |
|---|---|---|---|
| START 0x726F glyph | exec | textdraw / `TextDrawProgramTests.Glyph_routine_matches_0x726F` (700) | opaque cell, both pages; UpCase mod 64 with the flag, the byte without; column / row tested on entry only (counts past column 39 write into the next pixel row; no caller does: left out) |
| START 0x76B6 string draw | exec, fixed | textdraw / `String_draw_matches_0x76B6` (300) | the Client mapped only 0x20–0x5F and a–z; every byte now as the program (fix 1) |
| START 0x767B cell blank | exec | textdraw / `Cell_blank_matches_0x767B` (150) | |
| START 0x4047 window inside blank | exec | textdraw / `Box_blanks_match_0x4047_and_0x7E63` | 0x7147 per page run under the model |
| START 0x7E63 box blank | exec | same | identical to 0x4047 in EGA |
| START 0x3F10 frame | exec | textdraw / `Frame_matches_0x3F10` | symbols logged; every caller passes style 0 (scan of all 38 call sites); style 3 ends in a run-time error (no caller) |
| START 0x41F8 window | exec | textdraw / `Window_matches_0x41F8` (200) | blank, frame, title at ((x0 + x1 − len) idiv 2, y0); every caller style 0 |
| START 0x7C85 row-24 key prompt | exec | textdraw / `Row_24_lines_match_…` | row blank, text cut to 40, one GetKey |
| START 0x7DF8 timed bottom line | exec | same | row 24 during the Delay compared cell by cell; Delay = speed × 225; row blank after |
| START 0x2233 row-24 message | exec | same | as 0x7DF8 in colour 10 |
| START 0x7E4E game-speed delay | exec | textdraw / `Game_speed_delay_matches_0x7E4E` (0–255) | 16-bit product; `EndGame.Pause`, `AmigaView.MessagePause` (DOS, 0–9) |
| START 0x7CCF GetTime | exec, bug? | textdraw / `GetTime_matches_0x7CCF` (1840 readings) | question 1. `DosClock.GetTime` is the routine as a function (used by the test only); the engine's GetTime-based waits are compared in `IntroProgramTests` (0xD4's n · 100) |
| START 0x8AB2 key poll | exec, bug? | textdraw / `Key_poll_matches_0x8AB2` (200) | GetKey 0x89E9 run: plain keys empty the buffer; the Client's fight-start read (`ActionInput.TakeAiKey`) driven with the same keys leaves none; question 2 |
| START 0x7737, 0x77A4 | exec | `por_print_oracle.py` / `PrintProgramTests` | run untrapped inside 0x77F8; every glyph cell, typing wait and cursor compared (direct credit) |
| START 0x2B8B effect message | exec, fixed | message / `MessageProgramTests.Effect_message_matches_0x2B8B_in_a_fight` (180 fight against `ShowHit`, 60 outside against `CampScreens.EffectMessage`) | fixes 3, 5; its `[?]` (camp.md) settled for 0x2B8B |
| GAME.OVR 0x2A332 cast message | exec (fight branch), read (camp branch), fixed | message / `Cast_message_matches_0x2A332` (120) | the fight branch against `SayCast` (words, pause, then the row-23 label); the camp branch's log checked cell by cell against `CampScreens.CastOne`'s coordinates by reading (CastOne runs a whole cast, not driven); fix 4 |
| START 0x36FE overland interface | left | — | five calls (0x2E03F, 0x2DCF4, 0x2DB87, START 0x34AB, START 0x1307) and DS:49F3 := 3; read whole (call order and the byte as `AreaLoop.EnterCommandRoutine`), but its only own output is that byte: the callees are their own rows, so a run would compare nothing of 0x36FE's |
| GAME.OVR 0x06FB introduction | exec | intro / `IntroProgramTests.Pages_flashes_and_end_match_0x6FB` (11 cases) | pages, every flash colour, key during a burst, logo-only (DS:49D1 = 0), end times against Core `Intro` |
| GAME.OVR 0x02DA credits page | exec | intro / `Credits_page_matches_0x2DA` | every pixel against `IntroScreen.DrawCredits` with the program's texts |
| GAME.OVR 0x00D4 intro wait | exec | intro (inside 0x6FB) / `Pages_flashes_…` | GetTime + n·100 or KeyPressed, then the flush START 0x8A94 (run: it never reads; the key stays) |

## Ledger entries per oracle

**textdraw** (`tools/scripts/por_textdraw_oracle.py`, fixture `program-v1.3/text_draw.json.gz`, `TextDrawProgramTests`):
- roots (`e.call`): S:726F, S:76B6, S:767B, S:4047, S:7E63, S:3F10, S:41F8, S:7C85, S:7DF8, S:2233, S:7E4E, S:7CCF, S:8AB2
- traps: O:32392 (Put8x8Symbol), S:A69C (Delay), S:89E9 (GetKey; not trapped for the S:8AB2 cases), S:A3C2
  (Dos.GetTime); for S:8AB2 also S:A6FD (KeyPressed), S:A70F (ReadKey), S:C63C (ParamStr), S:8BBC, S:8C5B (sound).
  OUT to 3C4/3C5/3CE/3CF and writes to A000–A3FF go to the EGA model.
- compared (direct credit): every root.

**intro** (`tools/scripts/por_intro_oracle.py`, fixture `program-v1.3/intro.json.gz`, `IntroProgramTests`):
- roots: O:6FB
- traps: S:A3C2 (Dos.GetTime, the simulated clock), S:A69C (Delay), S:A6FD (KeyPressed), S:C140 (Random), S:4751
  (picture load), S:5F91 (picture draw), S:6BD5 (picture free), S:704D (palette register), O:32392 (Put8x8Symbol)
- run untrapped and compared: O:D4, O:2DA (and S:7CCF, S:8A94, S:41F8, S:4047, S:3F10, S:76B6, S:726F inside)
- compared (direct credit): O:6FB, O:2DA, O:D4.

**message** (`tools/scripts/por_message_oracle.py`, fixture `program-v1.3/messages.json`, `MessageProgramTests`):
- roots: S:2B8B, O:2A332
- traps: S:228C, S:8C85, S:8BBC, S:257E, S:53B1, S:6192, S:A69C, S:4047, S:76B6, S:23B6, S:2383, O:30E54, O:31321,
  O:31349, O:310D0, O:31399 (S:7E4E runs inside, its Delay logged)
- compared (direct credit): S:2B8B, O:2A332.

**print** (existing, s52): roots S:77F8; traps S:726F, S:7E63, S:7C85, S:A69C; S:7737 and S:77A4 run inside and their
glyph cells are compared: direct credit for S:7737, S:77A4.

## Differences found and fixed

1. `TextFont.GlyphOf` (src/GoldBox.Core/Explore/TextFont.cs:44): the glyph routine draws every byte as UpCase mod 64;
   the Client drew nothing for '`' (0x60, which DOS name input takes: glyph 0), '{' … '~', control bytes and
   0x80–0xFF. Now as the program.
2. `DosClock.GetTime` (src/GoldBox.Core/Game/DosClock.cs:28): the routine itself, with its minute slip (question 1);
   not used by the Client's waits.
3. `CombatChooser.ShowHit` (src/GoldBox.Client/Play/CombatPlayer.cs:1114): 0x2B8B copies its text into a string[40]
   for every caller; only the damage caller cut it. Now ShowHit cuts.
4. `CampScreens.CastOne` (src/GoldBox.Client/Play/CampScreens.cs:772): the camp cast message blanks (1, 18)–(38, 22);
   the Client blanked from row 17.
5. `OutsideEffectMessages` (src/GoldBox.Client/Play/OutsideEffectMessages.cs): the paralysing hit's text goes through
   0x2B8B outside a fight too, so it is cut to 40 (the venue's 0x29558 caller already cut).

Checked for fix 1: no Client-made string drawn with the DOS font holds a byte outside 0x20–0x7E (the Latin-1 signs are
only in exception texts), and the text window's empty-cell NUL is never drawn (its lines turn it into a space).

Matched with no change: the glyph's opaque cell (Client draws text over cleared cells), window and frame pieces,
row-24 lines and their pauses, the effect frames' order (stored, mirrored, + 128 mirrored, + 128) and 70 ms each,
DS:49E2 + 1 rounds for an effect, the scroll only when not wholly in view, the intro's pages, flashes, keys during a
burst (the burst runs out first) and end times, the credits page pixel for pixel.

## Questions for the user (decided s65)

Both decided as proposed (user, s65): fixes, not options (`original-bugs.md`).

1. **GetTime's minute slip (START 0x7CCF).** The minutes' product m · 6000 keeps only its low 16 bits, so the
   hundredths count is short by 65536 from minute 11 of each hour and falls back about 595 s at minutes 11, 22, 33, 44
   and 55. Any wait that counts on GetTime and spans such a moment lasts about ten minutes longer unless a key ends
   it: the intro's pages and title loop (the oracle's start at 10:57 held the logo until its key at 30 s), picture
   animation, the end game. Original bug. The Client times its waits by elapsed time and does not follow it. Proposal:
   keep it that way (a fix, documented), not an option.
2. **The key poll with an extended key waiting (START 0x8AB2, GetKey 0x89E9).** GetKey drains the buffer only after a
   plain key; an extended key's 0 is taken alone and its scan code stays, so the next key read gets the scan code as a
   character (an arrow pressed while a fight is set up arrives as a letter, e.g. Up as `H`). The Client's `Discard`
   empties everything. Proposal: keep the Client's behaviour (a fix). Also noted: Ctrl-S read by this poll toggles
   the sound as anywhere GetKey reads it.

Noted, not questions: 0x726F / 0x767B counts running past column 39 and 0x3F10 style 3 are unreachable from v1.3's
callers; the program's DS:49D1 = 0 (POOL.CFG line 5 not `F`) shows the logo only, the Client always shows the full
intro (as decided with the s60 notes).
