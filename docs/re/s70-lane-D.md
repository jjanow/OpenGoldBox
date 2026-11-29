# s70 lane D: the s69 D leftovers (DOS side)

Scope: PLAN.md "Next", [release] "s69 D leftovers", the DOS items: an AI area-spell cast on screen; Darkstar's cursor
box kept by DOSBox-X when he guards last; Add on an empty roster in the pre-game party menu. Method as s69 lane D: the
routines read whole first (retrore decompiler on `por13`), then equal dice on both sides (DOSBox-X copies with the
start-up Randomize at GAME.OVR 0xEBD5 replaced by five NOPs, the Client `--seed 0` on the same save), every distinct
frame grabbed on both and each Client frame looked up among DOSBox-X's (`fight_frames.py compare`).

## Set-up

- Game: a v1.3 copy from the WizardWorks image (`por_dosbox_game.py`, code-wheel patch). Fight copies made by
  `fight_save.py` (save A's script area, vector 0 one step forward), the DOSBox-X copy of each with the Randomize NOP.
- DOSBox-X on Xvfb :201 / :203 / :205 (`dosbox_xvfb.sh`, `START STING`, L, A; 3000 cycles, 10000 for the TK fight),
  the Client `--art dos --sound off --seed 0` on Xvfb :202 / :204 / :206 (`client_xvfb.sh`).
- Fights:
  - **Sleep**: vector 0 = CLRMON; SETUPMON 4, 2, 4; LOADMON 94, 1, 94; COMBAT (one level-3 magic-user, MON2 id 94),
    the monster patched to memorise only Sleep (`--monpatch 94:0x18=0,0x1A=0`, 40 HP), its wand unreadied (MON2ITM
    block 94, byte 0x34 = 0, so the item path 0xAFA4 cannot pre-empt the cast), the party at 200 HP and moved to
    (8, 4) facing west (save bytes 12801–12803; DOSBox-X's position line after the load showed the same square), every
    member Done → Quit (`--rule 'QUICK DONE=d' --rule 'QUIT=q'`), 40 keys.
  - **TK**: s69's thri-kreen fight again (MON6 id 118 × 2, `--mon 6 --hp 200`, Haste appended to Thrender's `.SPC`),
    All-Quick, to see the cursor box of an AI creature that guards last.
  - **Empty roster**: the fresh game copy (no `CHARLIST.TXT`, no `.CHA` files) and a fresh Client home; A on the
    pre-game party menu.

## Results

| Item | Outcome |
|---|---|
| The AI's area-spell pick (0xB105 → 0xAEAB / 0xAE15, the aim 0x14611) | read whole; Core's port matches; why s69 saw only Magic Missile explained |
| An AI area cast on screen (Sleep, 0x14611 → 0x148BE mode 9) | seen: 305 of 310 Client frames equal (the 5 are known transients) |
| Darkstar's cursor box when he guards last (0x99FD 0x9AD9–0x9AF1) | read whole; **fixed** from the read: the turn's end draws into the view buffer only, the box goes at the round end's redraw; the guard-last case not seen again on screen |
| The one-frame move prompt before Guarding | read: machine time (s40 rule), not copied |
| The panel's weapon line (dart count) after throws | **fixed**: drawn once by START 0x1583, as name and HP |
| Add on an empty roster (0x1C9EC) | read whole and seen: the screen ends as it was; the 0.13 s blank is machine time |

### 1. The AI's spell pick and an area cast on screen

**The pick, read whole.** 0xB105 lists the memorised spells (record 0x17–0x2B) when the combat record allows casting,
rolls 1d7 passes, and for an NPC (0x84 > 0x7F) or with quick magic on and enemies left (DS:6814[START 0x2F57]) tries,
at priority 7, 6, …, up to three random picks per pass with 0xAEAB(priority, spell). 0xAEAB: the spell's AI priority
(table byte 13, DS:31FA + 16·id + 13) below the pass's → no; spell 3 with a cure target (0x1BF8) → yes; a spell with
table byte 14 = 0 → yes; else the enemies within the spell's range (START 0x2FD3 into DS:6DE4): none → no; AI radius
(byte 15) 0 → yes; else 0xAE15 for each of them: the target list 0x3045B (START 0x03DB:0x0909, size 1) around its
square with that radius; any creature in it whose side byte (+0x10E) is not the side the caster fights (START 0x2F57)
→ no. So an area spell is cast only when **every** enemy in range stands where its 3×3 holds no creature of the
caster's own side, the caster included. The aim 0x14611 for ai ≠ 0 (read whole): 20 tries of the target search
0x37E4(1, 0, range), each rejected by the same radius test or when the target is helpless and the spell's effect is
one of DS:286C–286F; the aimed square DS:6DB9/6DBA. Core (`MonsterAi.CastSpell`, `DecideCast`, `AreaAround`,
`FightSpells.AimAuto`, `PickAuto`) matches each branch; nothing changed.

**Why s69 never saw one.** Monster 94 memorises Magic Missile (15), Sleep (21) and Stinking Cloud (34). The table
(dumped from the expanded START.EXE): Sleep and Stinking Cloud have priority 7, AI radius 1, area mode 9; Magic Missile
priority 6, radius 0; Stinking Cloud's range is 3 fixed, Sleep's 3 + 4 per level (15 at level 3). Most likely (s69's frames
were not re-checked): in s69's All-Quick fights the party charged and the three magic-users stood together, so some
creature of the casters' side was always within 1 of an enemy in range, both area spells were refused at priority 7
and Magic Missile won at 6; the wands also took the first turns. A magic-user that is not fleeing also never steps (0xB3B2: class 5
finishes), so it cannot walk into Stinking Cloud's range 3 either: only its placement decides. Trials in the Client
(four placements, movement 2, 4, 12) put the monster either among the party (adjacent: refused) or apart with no line
to the party (no target: it guards each turn). Sleep, with the same area path and a range of 15, was cast on the
monster's first turn from an open placement.

**On screen.** The Sleep fight: the magic-user's cast message, the spell label on row 23, then each member in the area
falling asleep or unaffected, in the same order, the same frames on both sides. 305 of 310 Client frames equal DOSBox-X
frames (98.4 %); the 5 misses: frame 0 (the Client's help lines on the 3D view, 1513 px) and four AI turn starts (the
monster's panel over the last member's row 24, 356 px in panel rows 3–5: the s68 turn-start intermediate, machine
time). No difference in the cast.

### 2. Darkstar's cursor box when he guards last

**Read whole.** 0x99FD's end (0x9AD9–0x9AF1) calls 0x30A0F (`03E0:02D5`) with the creature's square: the ground
(`03E9:00F1` → START 0x4F14) and the creature's icon (`03E9:04FC` → START 0x53B1). Both draw into the view buffer
(DS:4A20) and only mark the rows changed (DS:4A28, with the column bounds at DS:4C20 / DS:4D70). The screen is written
by START 0x6192 (0x464:0x1B52), which copies the marked rows to video memory and clears the marks; every ScrollView
0x310D0 (`03E0:0996`) ends with it, after the cell redraw 0x30A0F and the cursor draw (`4771:0127`). 0x30A0F has no
copy of its own. So at a turn's end the box leaves the buffer but stays on screen until the next copy: in mid-round the
next turn's 0x319D2 (its 0x310D0) at once; at the end of a round 0xA087 (read whole) first runs each creature's
end-of-round part, then 0xA806(0) and its teammate-dying words (row 24, the pause, row 24 cleared; text goes straight
to the screen), the team count (START 0x2F7B), and only then **0x310D0(8, 0xFF, view x + 3, view y + 3)** with the
arena's cursor flag clear: the whole view redrawn where it is and copied, before the continue-battle question. That is
DOSBox-X's s69 picture (the box through the dying line) and s30's (no box under the last member at the question).

**The Client** dropped the box at the turn's end (s30's fix, `TurnEnded`). **Fixed**: `CombatChooser.TurnEnded` marks
the box as drawn over in the buffer (`CombatView.CursorDrawnOver`); the next `CombatView.Scroll` (every ScrollView,
whose copy shows every marked row) drops it before anything else; Core raises `Fight.RoundViewRedrawn` in `EndOfRound`
after the dying words and the team count and before the question, and the Client runs it as
`Scroll(view x + 3, view y + 3, 255)` (a rebuild where the view is: the box, held ground and attack poses go, as the
program's redraw from the arena). Tests: `CombatPanelTypingTests.The_turns_end_leaves_the_box_on_screen_until_the_rounds_view_redraw`
(replaces s30's test, which asserted the box gone at the turn's end), `A_drawn_over_box_goes_at_the_next_turns_view_draw`,
`FightRulesTests.The_end_of_round_redraws_the_view_after_the_dying_words_and_before_the_question`.

**The one-frame move prompt.** A Quick magic-user's AI path: 0xB3B2 writes the move prompt as its first act (s69),
polls the keyboard (0xBB81, no wait), finds a magic-user that is not fleeing and finishes: 0xBB0F → Guard START 0x3226
→ 0x31D7 (combat-record bytes only) → START 0x2233 (row 24 cleared, the word, PauseOnly, row 24 cleared). No Delay,
PauseOnly or key wait lies between the prompt and the guard word's write: the 17 ms frame is drawing time at the
emulated speed, machine time under the s40 rule; the Client shows Guarding at once, as now.

**Seen again (TK fight).** s69's thri-kreen fight with equal dice, All-Quick, DOSBox-X at 10000 cycles: the same
turns, hits and messages on both sides up to the point the DOSBox-X grab ended (its slower run reached Phineas's turn
at 222 s; the Client's later frames have no DOSBox-X counterpart and are left out). In this run Darkstar threw darts
rather than guarding, so the guard-last case itself did not come up; the box's timing rests on the read above. The run
showed one more difference, **fixed**: the panel's weapon line. With the round's teammate-dying line up after
Darkstar's three dart throws, DOSBox-X's panel still showed the dart count from when START 0x1583 drew it (before the
throws), the Client the count left (3 fewer). START 0x1583 composes the weapon line once (START 0x1675), as it draws
the name colour and HP (s37); the Client now keeps the AC and a copy of the weapon record from each 0x1583
(`CombatView.ShownGear`, drawn by `CombatScreen.DrawPanel` for that creature, live otherwise). Test
`CombatPanelTypingTests.The_panel_keeps_the_weapon_count_and_ac_it_was_drawn_with`. After the fix: 2552 of 2568
Client frames equal (99.4 %); before it 2549 of 2566 compared.

### 3. Add on an empty roster

**Read whole.** Add (0x1C9EC) first clears the inside of the frame (START 0x4047(0x16, 0x26, 1, 1)), then reads the
roster (LoadCharlist 0x1DFF6): a missing `CHARLIST.TXT` (its exists test START 0x830B) and a file with no names both
give an empty list, and Add returns with no list, prompt or message. The party menu (0x19AE0) sets its redraw flag
after every command and draws its page again (frame, entries, the prompt on row 24).

**DOSBox-X** (3000 cycles): A blanks row 24, clears the inside (one frame half-cleared, then ~73 ms blank), the entries
come back and the prompt is written again, 0.13 s in all; the last frame equals the first. **The Client** leaves the
page as it is. Nothing in the program waits between the clear and the redraw (the failed file test and the drawing
only): machine time under the s40 rule; the end screens are equal. Not changed; spec `start-menu.md` "Add".

## Final counts

| Fight | Client frames compared | Equal | Misses |
|---|---|---|---|
| Sleep (the AI's area cast) | 310 | 305 | 5: the Client's help lines (frame 0), four AI turn-start intermediates (356 px, machine time) |
| TK (thri-kreens, All-Quick, to DOSBox-X's last grabbed frame) | 2568 | 2552 | 16: the Client's help lines, half-drawn moving icons (14–46 px), AI turn-start intermediates (panel or a cursor box, 341–377 px) |
| Empty roster Add | 1 | 1 | 0 (DOSBox-X's 7 frames end on the same screen) |

## Questions for the user

None.

## What remains

- A monster's **Stinking Cloud** on screen: its AI path is the one Sleep took (same table radius and area mode), but a
  magic-user never steps and the placements tried put it either next to the party or out of its sight; not reached.
  The Darkstar cast of s69 covers the cloud's drawing.
- **The guard-last box on screen**: the TK rerun had Darkstar throwing darts, so the fix rests on the read; the next
  DOSBox-X run with an AI creature guarding last before a dying line confirms it.
- `[?]` **Other cell redraws without a copy**: 0x30A0F has no copy of its own, but only the turn's end was ported as
  buffer-only. The Client's other sites that drop the box at a cell redraw (`CombatChooser.Downed` and the rest on the
  0x30A0F ledger row) assume a copy follows; and `TurnStarted` clears `HeldGround` every time, while a turn start's
  0x310D0 rebuilds the view only when the band test moves it (otherwise one cell and the changed rows), so a held
  cloud may outlast a turn start that does not scroll, against s69's "to the next TurnStarted". To weigh against
  s69's frames; code not changed.
- The fight page's box texts under the Amiga per-word wait (s69 D leftover, FS-UAE side): not this lane.
- Machine-time transients as before: the AI turn start's panel over the last row 24, half-drawn glyphs.

## Tests

New: `CombatPanelTypingTests.The_turns_end_leaves_the_box_on_screen_until_the_rounds_view_redraw` (replaces
`The_turns_end_takes_the_cursor_box_off_the_creatures_square`), `CombatPanelTypingTests.A_drawn_over_box_goes_at_the_next_turns_view_draw`,
`FightRulesTests.The_end_of_round_redraws_the_view_after_the_dying_words_and_before_the_question`,
`CombatPanelTypingTests.The_panel_keeps_the_weapon_count_and_ac_it_was_drawn_with`. Full suites with
`GOLDBOX_POR_DIR` set (`GOLDBOX_POR_AMIGA_DIR` not set): Core 1313 passed + 31 skipped, Client 650 passed.

## Ledger evidence

- 0xB105, 0xAEAB, 0xAE15 → read whole (s70: the area pick; why s69 saw only Magic Missile)
- 0x14611 (ai ≠ 0) → read whole, seen (s70: a magic-user's Sleep in DOSBox-X and the Client, equal)
- 0x99FD 0x9AD9–0x9AF1, 0x30A0F → read whole (s70: the cell redraw goes to the view buffer only)
- START 0x1583 / 0x1675 → seen (s70: the AC and weapon line drawn once; the Client's live dart count fixed)
- START 0x6192, 0x310D0 → read (s70: the copy to the screen; every ScrollView ends with it)
- 0xA087 → read whole (s70: the view redraw after the dying words, before the question; ported)
- 0xB3B2 → 0xBB0F → START 0x3226 → 0x31D7 → 0x2233 → read (s70: no wait between the move prompt and the guard word)
- 0x1C9EC, 0x1DFF6 → read whole, seen (s70: an empty roster; the clear and the menu's redraw only)
