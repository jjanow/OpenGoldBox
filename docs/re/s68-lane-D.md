# s68 lane D: the s60 lane C and s66 leftovers checked in DOSBox-X

Scope: PLAN.md "Next", the [release] items "s60 lane C leftovers" and "s66 leftovers" (the parts not about FS-UAE).
Method as s47 / s66: the routine read whole (retrore decompiler on `por13`) or run under unicorn, the screens compared in
DOSBox-X against the Client.

## Set-up

- Game: a v1.3 copy from the WizardWorks image (`por_dosbox_game.py`, code-wheel patch); two copies made from it with
  `fight_save.py … 00 --spells 5:21 --spells 4:1` (save A with Darkstar on Sleep and Brother Sean on Bless), one for
  DOSBox-X and one for the Client, with `por_test_saves.py` slots B–I in both, and an overland save in slot E
  (`goldbox-tools save-overland … 26 10,20,N`).
- DOSBox-X 3000 cycles on Xvfb :141 (`dosbox_xvfb.sh`, `START STING`), the Client `--art dos --sound off --param
  STING` on Xvfb :142 (`client_xvfb.sh`); both open on the party menu.
- Compare: still frames (two equal grabs 0.3 s apart) reduced to EGA indices with `fight_frames.py`'s `Window.grab`,
  counted per text row; timed passages with `fight_frames.py grab` on both sides and `compare`. Known and not counted:
  the Client's grey key hints (camp rows 12–13, 724 px; explore rows 20–22, 1513 px in the 3D view, 1430 px on the
  overland).

## Results

| Item | Outcome |
|---|---|
| The 0x3E58 cell when no effect is dispatched `[?]` | settled under emulation; a reachable difference, asked (question 1) |
| The command line's Cast: row 24 under the no-spells message after a combat-only question | fixed, seen 0 px |
| The party menu's View → Items on screen | fixed (the hall's Trade pick), seen 0 px |
| The camp fire's frame after a redraw | seen: tied to the program's frame counter, equal |
| The overland view re-compared | seen 0 px |
| Save D's party-destroyed window after a real fight | fixed (row 24 after a cleared message), seen 0 px |
| The cursor box on an orc after a step (s49 P2) | explained: an intermediate program state, not a stale box (seen) |
| 0x99FD's order in DOSBox-X | seen, as ported |
| The ten handler texts | six seen equal (21, 30 in a fight; 4, 7, 43 outside); 23 seen in DOSBox-X only (s60); 28, 39, missile dodge, paralysing hit not reached |
| Handler 40's body branch and the AI caster | still open: no AI cast reached on either side |

### 1. Handler 84's range word (0x3E58)

Read and run (`spells-effects.md` "Handlers 40, 84, 88, 90, 97 under emulation", s68 paragraph). The may-target test
0x13880 calls 0x2B1E4 with class 1 on the target (ids 0x3F, 0x25, 0x19, 0x47, each through 0x2B04A) and, while DS:681E
is still 0, class **0** (not 2 as written in s60) on the attacker (id 0x7E). 0x2B04A always calls the effect lookup
START 0x2D39 first; at the target search's depth (0x2B04A at BP 0x3E58) the lookup's two flag bytes lie exactly on the
handler's [bp−2] (SS:0x3D62), and a dispatch then puts 0x2AEEA's saved BP (0x3E58) over them. So the word is what the
**last** lookup of the turn's last may-target test left: 0x3E58 when it found its effect, 0x0000 when it did not. When
the gazer attacked earlier in the same turn, a 0x2B04A at another depth pushes its code segment there instead (a
load-dependent value, no range either).

Probe (`tools/scripts/por_gaze_residue_probe.py`): `por_aiturn_oracle.py`'s turn set-up with the gazer carrying effect 0x54 (handler 84), the stack filled with
0xEE, the cell read at the handler's entry and every write to it hooked (the writes come from START 0x2D3F / 0x2D9C,
the lookup's flags, and the dispatch's `push bp`). 150 turns per row:

| Gazer | Others (70 % each) | Gazes | Cell | Charmed |
|---|---|---|---|---|
| 0x54 only | none | 103 | 0x0000 × 102, a pushed CS × 1 | 0 of 102, 0 of 1 |
| 0x54 + 0x7E | none | 103 | 0x3E58 × 102, a pushed CS × 1 | 59 of 102, 0 of 1 |
| 0x54 + 0x7E | Invisibility (25) | 111 | 0x3E58 × 64, 0x0000 × 47 | 40 of 64, 0 of 47 |
| 0x54 + 0x7E | Blink (37) | 111 | 0x3E58 × 64, 0x0000 × 47 | 40 of 64, 0 of 47 |
| 0x54 + 0x7E | 0x3F / 0x47 | 111 | 0x3E58 every time | 69 / 40 |

(The unicorn stack sits 0xC130 above DOSBox-X's; its 0xFF88 is DOSBox-X's 0x3E58.) Both PoR carriers of handler 84
(MON4CHA ids 23 and 105, the vampires) also carry 0x7E, so the lookup normally finds it and the word is 0x3E58, as in
all 18 DOSBox-X gazes of s49. But when the last candidate the vampire's target search tests is invisible or blinking,
its class-1 handler sets DS:681E, the class-0 lookup is skipped, the last lookup (0x47) finds nothing, the word is 0,
the sight limit is 2 × 0 + 1 = 1 half square and the gaze never lands. The engine uses 0x3E58 always (as built):
question 1. The C# comment and the spec's `[?]` are updated.

### 2. The command line's Cast after a combat-only question (0x17CD2, DS:49F3 = 4)

Save A, Darkstar (Sleep only) picked with End, C, C on Sleep: the list and the lose-it question 0 px. Y: DOSBox-X keeps
the question's line on row 24 (the lit word as the menu routine left it) under the no-spells message over the stale
list, as the camp does (s66); the Client drew the list's menu line there (519 px on row 24 in every message frame).
**Fixed:** `ExploreScreen.DrawOverPage` keeps the question's line for the command line's Cast too (the rule was the
camp's and the temple's only). After the fix 21 of 22 Client frames equal DOSBox-X frames; the last is the 3D screen
with the key hints. Test `CampPlayTests.The_command_lines_cast_keeps_the_lose_it_line_under_the_no_spells_message`
(fails without the fix).

### 3. The party menu's View → Items (0x21F32 with DS:49F3 = 0)

Seen in the training hall of slot C (the party menu's routine 0x19AE0 on the game's party; the pre-game party menu
needs roster files and runs the same `PartyMenuFlow` pages): View, Items, Ready, Halve's refusal, Drop's warning and
its No and Yes, Join, Exit: every screen 0 px. **Fixed: the item Trade's pick.** 0x2276E's START 0x3379 with
DS:49F3 = 0 blanks the inside of the frame and the pick draws the party list alone; in the hall the Client handed the
pick back to the hall screen, which drew the hall's menu entries under the list (4038 px, rows 12–20). The party pages'
overlay (`PartyMenuScreen`, `HandOver`) now stays up for the pick while `PartyMenuFlow.PickScreen` is set, as on the
party menu itself. After the fix: the pick, Escape (nobody lit), End (still nobody), Select (back to View), a second
Trade to Bakshi with End and Return, and the page after it: 0 px. Test
`HallPlayTests.Hall_view_items_trade_pick_stays_on_the_overlay_with_no_menu_under_it` (fails without the fix); the
party menu's own pick `PartyMenuScreenTests.The_items_trade_pick_on_the_party_menu_blanks_the_menu`.

### 4. The camp fire's frame after a redraw

Read: START 0x3379 case 2 only loads the camp picture (the loader 0x2E170 on PIC 29 into DS:6ABE) and draws nothing
there; the loader skips a picture already loaded, which keeps its current frame DS:6ABF; the next camp menu (animate
flag 1) draws the current frame on its first pass and counts the first hold from its opening (`por-art-formats.md` §3).
The Client's `PictureAnimation` keeps `Frame` across menus and restarts the clock in `MenuOpened`. Seen (camp Magic
menu, Display, its exit, the picture window classified frame by frame): DOSBox-X left on frame 1 and came back on
frame 1, the next frame 0.19 s after it; the Client left on frame 2 and came back on frame 2, the next frame 0.19 s
later. So the frame after a redraw is the program's counter on both sides; which frame that is depends on when the key
came (wall-clock time, as before). DOSBox-X shows the window blank for 0.29 s while START 0x3379 draws the camp screen
(machine time at 3000 cycles, s40 rule); the Client draws it at once.

### 5. The overland view (last compared s58)

Slot E on block 26's overland at 10,20 N: the first screen, nine steps (N N E E S W W W N), Look, Encamp and back with
Escape: every screen 0 px outside the key hints.

### 6. Same dice on both sides: Randomize patched out

The fights below need the same dice in DOSBox-X and the Client. Loading an edited save state (s28's way of setting
RandSeed) crashed DOSBox-X or garbled its screen this session, at the party menu too (svga_s3 and ega). Instead the
DOSBox-X copy's GAME.OVR has the start-up's Randomize call (0xEBD5, `9A 47 12 F8 0A`, START 0xC1C7) replaced by five
NOPs, so RandSeed keeps its initial 0; the Client runs `--seed 0`. Both then place the fight alike (0 px) and play it
alike to the end (below). The patch is in the scratch copy only.

### 7. Save D's party-destroyed window after a real fight

Slot D with the goblin guards of MON2CHA block 2 patched in both copies so the outcome cannot differ (THAC0 −20 at 0x2D
and 0x110, 200 HP at 0x32 / 0xB1 / 0x11B), Quick at every member's menu, DOSBox-X at 20000 cycles. Both sides end with
the round's teammate-dying message on row 24 (START 0x1693: the line, the pause, the row cleared), then the window.
DOSBox-X typed the window over a **blank** row 24; the Client over the dying line (540 px on row 24 in every typing
frame). The Client keeps the fight's last row 24 from its last drawn combat frame (s39), but the fight ended right
after the message's pause, before another frame was drawn, so the clear was never seen. **Fixed:** `CombatView`
counts the message's clears (`Row24Clears`); when one came after the kept frame (and no new row-24 write), the window
keeps a blank row. After the fix all 46 Client frames of the window equal DOSBox-X frames (0 px), from the first typed
letter to the key line. Test `PartyDestroyedRowTests.A_message_cleared_after_the_last_drawn_fight_frame_leaves_row_24_blank`
(fails without the fix). DOSBox-X also shows the combat screen with row 24 cleared for about 60 ms before the window;
the Client goes straight to the window (machine time).

### 8. The cursor box on an orc after a step (s49 P2) and 0x99FD's order

s49's scene again, now with equal dice: save A + 4 orcs (`fight_save.py … 1C0B0004000400042400 --hp 200`), every
member Guard on its Done menu (Quit where Guard is not offered), 60 keys; the 60 key states were the same on both
sides in the same order. 608 of 609 Client frames equal DOSBox-X frames; this run happened to show no cursor-box frame
of the s49 kind (that it is gone is not shown: see the third run below). The one miss (332 px, panel rows 3–5) is an orc's turn start: the Client shows the panel drawn with the last
member's Done menu still on row 24, the program's state between START 0x1583 and 0xABCF's row-24 clear; DOSBox-X's
raster caught the panel and the clear in progress together (machine time). The same miss once in an All-Quick run of
the same fight (503 of 504). The s49 miss itself turned up once in a third run (below, 967 of 969 equal): a Client frame with the cursor
box on the next orc and the previous orc's panel and move line still up. The next DOSBox-X frame has the box and the
panel already cleared (START 0x1583 starts with the clear right after 0x319D2 drew the box); the Client's frame is the
program's state between those two calls, which DOSBox-X's grab did not catch, not a stale box. Nothing to change. The turn start watched frame by frame in DOSBox-X: view and cursor box with the panel
cleared, the name, the panel lines with row 24 being cleared, then the panel cleared and drawn once more (the AI's
message-area clear START 0x2383 and the redraw); the Client draws the end state of each step, the 20–40 ms transients
not (machine time).

### 9. Handler texts and the AI's 0x99FD order with effects

Fight: the 4-orc save with Silence (0x15) on the first member, coughing (0x1E) on the second and Haste with param 0
(0x27) on the third (`.SPC` records appended), All-Quick: 865 of 868 Client frames equal; the three misses are 19–20 px
glyphs (a digit on row 24, one in the panel) while typing. Handler 21's text (Silence is an aura: id 0x15 is in the set 0x2B04A tests with START 0xBD40, CS:0140 of
unit 0x2AEEA, with 0x2D, 0x2E and 0x31; several members showed it at their turn start) and handler 30's (coughing, with its panel redraw) typed at row 10 on both sides, the same
frames. Handler 39 (the haste ageing) did not run in this fight on either side.

Outside a fight (camp Rest of 25 minutes, the same save with effects 4, 7 and 0x2B of one minute on three members):
handler 4's training text, 7's hardier text and 43's weakening text typed in the text box, name on row 19 and text on
row 20, in that order, on both sides; every Client frame equal to a DOSBox-X frame but the key hints (rows 12–13).

Handler 40's body branch and the AI caster: the same 4-orc fight with Darkstar holding two Stinking Clouds (spell 34)
and Alt-M at the first menu, All-Quick on both sides (967 of 969 Client frames equal, the two misses the intermediate
states above): neither side's quick Darkstar cast; the AI's spell choice did not pick the cloud in this fight. Still
open (the handler's body branch is E under emulation since s49).

Not reached: 28 (Mirror Image losing an image needs a one-target spell at the imaged creature), 39, the missile dodge
(104, a missile at a creature carrying it) and the paralysing hit (0x10246, a ghoul-type attacker).

## Questions for the user

1. **The vampire's charm gaze with an invisible or blinking last candidate.** Handler 84 sights its target with a range
   word it never sets (section 1). Normally the stack holds 0x3E58 there (no range in practice; the engine's value),
   but when the last character the vampire's target search tested is under Invisibility or Blink the word is 0 and the
   gaze never charms anyone that turn. Options: (a) follow the program (track whether the turn's last may-target
   lookup found its effect; the gaze fails in that case), or (b) keep no range limit (as built: the uninitialised word
   treated as an original bug, logged in `original-bugs.md`).

## Tests

New: `CampPlayTests.The_command_lines_cast_keeps_the_lose_it_line_under_the_no_spells_message`,
`HallPlayTests.Hall_view_items_trade_pick_stays_on_the_overlay_with_no_menu_under_it`,
`PartyMenuScreenTests.The_items_trade_pick_on_the_party_menu_blanks_the_menu`,
`PartyDestroyedRowTests.A_message_cleared_after_the_last_drawn_fight_frame_leaves_row_24_blank`. Full suites with
`GOLDBOX_POR_DIR` set (`GOLDBOX_POR_AMIGA_DIR` not set): Client 629 passed, Core 1307 passed + 31 skipped.

## Open

- Handler 40's body branch and the AI caster on screen (no AI cast in the runs above).
- Handler texts 28 (Mirror Image), 39 (Haste ageing), the missile dodge and the paralysing hit not seen in DOSBox-X;
  23 seen in DOSBox-X only (s60), not compared with the Client.
- The pre-game party menu's View → Items on screen (the hall's, the same pages, is seen; the party menu's pick has a
  test).
- Question 1 settled in the main session (s68): (b), no range limit, logged in `original-bugs.md` (an uninitialised word, the s65 obvious-bug rule).

## Ledger evidence

- 0x10AD2 (handler 84) → exec (s68: the range word's writers run under unicorn: 0x2D39's flags or 0x2AEEA's saved BP)
- 0x13880 → read (s68: the attacker's trigger is class 0, id 0x7E)
- 0x17CD2 → seen from the command line (s68: row 24 under the no-spells message after the lose-it question, fixed)
- 0x2276E → seen in the hall (s68: the pick on START 0x3379 case 0, fixed)
- 0x99FD → seen (s68: turn start order in DOSBox-X with equal dice)
- 0xEDDA, 0xEE8E, 0xF36A, 0xF6C0, 0xFD39 → seen (s68: their texts in DOSBox-X and the Client)
