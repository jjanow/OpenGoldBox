# s71 lane D: the s70 D leftovers (DOS side)

Scope: PLAN.md "[release] s70 D leftovers" (`s70-lane-D.md` "What remains"): a monster's Stinking Cloud on screen; the
cursor box of a creature that guards last, kept through the round's dying line; `[?]` the other cell redraws without a
screen copy; `[?]` the held cloud cells that `TurnStarted` cleared every time. Method as s70: the routines read whole
(retrore decompiler on `por13`), equal dice on both sides (DOSBox-X copies with the start-up Randomize at GAME.OVR
0xEBD5 replaced by five NOPs, the Client `--seed 0` on the same save), every distinct frame grabbed on both and each
Client frame looked up among DOSBox-X's (`fight_frames.py compare`).

## Set-up

- Game: a v1.3 copy from the WizardWorks image (`por_dosbox_game.py`). Fight copies from `fight_save.py` with vector 0
  = CLRMON; SETUPMON 4, 2, 4; LOADMON 94, 1, 94; COMBAT (one MON2 id 94, the level-3 magic-user), every member at
  200 HP, the party moved to (8, 4) facing west (save bytes 12801–12803), the monster's wand unreadied (MON2ITM block 94
  byte 0x34 = 0). DOSBox-X copy of each with the Randomize NOP.
- DOSBox-X on Xvfb :221 / :224 (`dosbox_xvfb.sh`, which now runs DOSBox-X under `timeout -s KILL $DEADLINE`, nice 19 and
  ionice idle; `START STING`, L, A; 3000 cycles); the Client `--art dos --sound off --seed 0` on :222 / :223.
- Fights:
  - **Cloud**: the monster patched to class 2 (byte 0x2F: the step test 0xB3B2 lets it advance), movement 2 (0x72), 40
    HP, memorised list Stinking Cloud alone (0x18 = 0x19 = 0; 0x1A stays 34); its levels unchanged. Every member Done →
    Quit (`--rule 'QUICK DONE=d' --rule 'QUIT=q'`), 41 keys.
  - **Guard-last**: the monster unpatched (class 5, so it never steps), no spells (0x18–0x1A = 0), no wand, 40 HP;
    Phineas dying at the start (CHRDATA6 0x10C = 5, 0x11B = 0) so every round ends with the teammate-dying line. Same
    keys.
  - **Kill**: the cloud fight with the monster at 1 HP; after the cast Rhiannon goes Quick (steps: Brother Sean's
    first menu without Cast, then Rhiannon's menu → Q), the rest Done → Quit; the Quit rule no longer fires on a
    Done menu already showing Quit lit (`^(?!.*\[QUIT\]).*QUIT SPEED=q`).
  - **Aimed dart**: the kill fight's save, but in round 4 Darkstar (coughing, no Cast) aims (A), Next until the magic-user
    shows with Target, T: one dart, the magic-user down; then Next through the party (the second throw's aim).

## Results

| Item | Outcome |
|---|---|
| Does the AI's cast depend on class? (0xB105, 0xAEAB, 0xB3B2) | read: no class test on the cast path; the only class test is the step's (a magic-user that is not fleeing does not advance) |
| A monster's Stinking Cloud on screen | **seen**: a class-2 copy of the magic-user walked one square a round and cast it from range 3 on its third turn; 320 of 324 Client frames equal, the cast's every frame among them |
| The guard-last box through the dying line | **seen**: the magic-user guarding last in round 3 kept its box through the teammate-dying line on both sides; 214 of 219 equal |
| A box drawn over at the turn's end, then another copy | **fixed**: any screen copy (pose, downed picture, hit / effect picture frames), not only a ScrollView, shows the turn's end redraw; DOSBox-X: Brother Sean, last of the round, lost his box at his cough's effect picture (the Client kept it, 20 frames × 49 px) |
| Other cell redraws without a copy (0x30A0F ledger row and the other 0x30A0F / 0x30C65 callers) | read: each is followed by a copy with no wait between, except the turn's end (s70); the downed picture now takes a box on its cells; the defender's turn redraws the ground only when its icon changes side **(fixed from the read, `[?]` not seen)** |
| `TurnStarted` clearing the held cloud | **fixed**: held cells leave where the program draws their ground again; read: in PoR no held cell can reach a turn start (handler 40 runs at the round's minute or at a new cloud of the same caster, each followed by a full redraw); a new cloud keeps cells already held |
| The kill fight (Downed, the cloud left by a dead caster, the following turn start) | 489 of 493 equal after the fixes (436 before the copy fix) |
| Aim → Target with a dart (the aim's box through the defender's turn, the hit, the downed picture) | the box: equal (the defender changed side, so its box went at its turn on both sides); **fixed**: Aim's range line on row 23 stays through the attack (the Client cleared it at MakeAttack's entry: 56 frames × 183 px); 558 of 562 equal after the fix |

### 1. A monster's Stinking Cloud

**The class question, read.** 0xB105 (read whole, s70 and again here) lists the memorised spells when the combat
record's byte +1 (cast allowed) is set; with spells, an NPC (0x84 > 0x7F) or quick magic, and enemies left, it tries
priority 7, 6, … with 0xAEAB. Neither routine reads the class byte 0x2F. The only class test on an AI turn is 0xB3B2's
(0x2F = 5 and not fleeing → finish, no step). So a monster that steps can cast: the record keeps its magic-user levels
(0x96–0x9B, level 3 at 0x9B) and only class (for 0xB3B2) and movement were changed in the test copy.

**On screen.** With movement 2 the monster advanced one square a round (rounds 1 and 2: the move prompt, one step,
Guarding); at its third turn an enemy stood within Stinking Cloud's range 3 with no creature of its own side (itself
included) in that enemy's 3 × 3, so 0xAEAB took the spell at priority 7. Then, the same on both sides: the cast message
typed in the panel, the spell label on row 23, the message typed over the old ground, the view redrawn with the cloud on
the four cells, each member in it coughing in turn with the effect picture. 320 of 324 Client frames equal DOSBox-X
frames; the misses are frame 0 (the Client's help lines) and three AI turn starts (the monster's panel over the last
member's row 24, 356 px: the s68 intermediate, machine time). The Client run was compared up to the round's end: the
DOSBox-X grab pressed Quit a second time on a Done menu that a cough message left on row 24 (a tool rule, not the
game; the later runs use the rule that skips a lit Quit).

### 2. The box of a creature that guards last

The guard-last fight: in round 3 the magic-user (class 5, no spells, its target out of reach) is last; its turn shows
the move prompt and Guarding, the turn's end redraws its cell into the view buffer only (0x99FD 0x9AD9–0x9AF1 →
0x30A0F), then 0xA087 runs the round's end: the teammate-dying line on row 24 with its pause, row 24 cleared, the view
redraw 0x310D0(8, 0xFF). DOSBox-X keeps the box under the magic-user through the dying line (frame 396 of the grab) and
the Client shows the same frame (s70's fix, `CombatView.CursorDrawnOver`). Rounds 1 and 2 end the same way after a
party member's Quit. 214 of 219 Client frames equal; the misses are the help lines and four AI turn-start
intermediates.

**Any copy shows it (fixed).** The kill fight's round 3 ends with Brother Sean last: his box stays through the turn's
end, then the round's minute runs the cloud's effect on him (START 0x2B8B, the effect picture over his cell). DOSBox-X
draws the picture frames over his cell **without the box and with the cloud under him**; the Client kept the box under
the sparkles (49 px for 20 frames, and every later frame of that round's messages). START 0x2B8B (read whole): START
0x257E saves the cell from the view buffer, each frame is drawn into the buffer (0x53B1), copied (START 0x6192),
Delay(70), and the saved cell put back. START 0x6192 copies **every** row marked since the last copy, so the turn's
end redraw (no box, the arena's ground: the cloud) shows at the first frame. The Client now applies the drawn-over state
at every copy it models (`CombatView.Copied`): ScrollView, a pose drawn by 0x31232 (it copies after the icon), the
downed picture (0x3154B), each frame of the hit and effect pictures. After the fix the kill fight went from 436 to 489
equal frames of 493.

### 3. The other cell redraws

Every caller of 0x30A0F and 0x30C65 (the cell and footprint ground redraws, neither copies) was read for what lies
between it and the next copy:

| Site | Next copy | Wait between | Client |
|---|---|---|---|
| 0x310D0 (ScrollView) | its own end (START 0x6192) | none | `CombatView.Scroll` |
| 0x99FD 0x9AD9–0x9AF1 (turn's end) | the next 0x310D0 or any other copy | the AI's next turn start, the round's messages | `CursorDrawnOver` (s70), applied by `Copied` (s71) |
| 0x12F0D (a step's first half, 0x30C65 on the old cells) | 0x310D0 on the new square at once | none | `StepDrawing` |
| 0xA1E6 (the menu's facing step, 0x30C65 then the placement test 0x317E1) | 0x310D0 | none (0x317E1 draws and waits nothing) | — |
| 0x31232 (pose) | its own copy after the icon (flag 0); with the erase flag (1) no copy, but its two callers (0x1407F, 0x27C38) call it again at once with flag 0 | none | `FacingDrawn`, `Posed` |
| 0x3154B (downed) | its own copy after the picture, before the pause | none | `Downed` |
| 0x2BDF0 (a fled creature leaves the map: 0x319D2, the message, then 0x30C65 and START 0x6192) | its own | none | (map removal) |
| 0x148BE several-target pick (0x14BCA after each pick) | the next aim's ScrollView, or the cast's pose | none after the redraw (a duplicate pick's refusal and pause come before it, with the box still up on both sides) | — |
| 0x155F5 Manual, 0x15B84 / 0x15D53 aim (the cursor cell) | the next ScrollView with the cursor, or the attack's pose / the end of the attack | none | — |

So no site but the turn's end leaves a box or a cell on screen through a wait; the Client's sites that drop the box
at a redraw are right where they are. Two details of the routines read here were not followed before, both ported:

- **The downed picture takes a box on its cells.** 0x3154B redraws the ground under the creature (0x30C65 with its
  slot, at 0x315FB) before the picture and copies both before the pause; the Client drew the picture over a box there
  and, once the creature left, showed the box again on the empty square. `CombatChooser.Downed` now drops a box (and held
  cells) on the creature's footprint at the picture.
- **The defender's turn redraws the ground only when its icon changes side.** 0x31232(flag, frame, facing) redraws
  the ground under the icon (0x30C65) when the old facing ÷ 4 differs from the new one, or the frame or the flag is
  not 0; otherwise it draws the icon over what the view holds. The defender's turn (0x1407F → 0x31232(0, 0, new)) is
  the only frame-0 caller where the side can stay: a box on the defender (the aim's, left by 0x15D53) stays then. Core's
  `Fight.DefenderTurned` now passes the facing before the turn; the Client drops the box only when the side changed
  (`FacingDrawn(…, ground)`). Seen (aimed dart fight) only with a side change; `[?]` the kept box not seen.
- **Aim's Target leaves its box to the next copy.** After Target (and the attack, in attack mode) 0x15D53 redraws the
  candidate's cell with 0x30A0F at 0x15F87 and 0x15B84 does again with step 0: buffer only. Core raises
  `Fight.AimCellRedrawn`; the Client marks the box drawn over (`CombatChooser.AimCellRedrawn`).
- **The attack's end** (0x142C5–0x1430E: 0x31232 with the erase flag, then frame 0 and a copy, when a cell is in view)
  redraws the attacker's ground: `AttackMade` drops a box and held cells there and applies the copy.
- **The downed picture** uses the creature's last square and size when it has already left the map (`FootprintAt`).

### 4. Held cloud cells and the turn start

0x319D2 → 0x310D0 (read whole): the band test 0x30F0E rebuilds the whole view (every cell from the arena, every
visible creature) only when the target square leaves the band around the view centre (or with band 0xFF); then
0x30A0F redraws the one cell of the creature (ground and icon), the cursor is drawn, START 0x6192 copies. So a turn
start inside the band refreshes one cell. The Client cleared every held cell at `TurnStarted`; now a held cell leaves
the hold where the program draws its ground: a rebuilt view (all), ScrollView's cell, a step's old cells, a pose that
redraws its ground, the downed picture's cells, and the turn's end at the next copy (`CombatView.GroundRedrawn`,
`GroundDrawnOver`).

**When cells are held at all.** Handler 40 (0xF91E) changes the cloud's cells without a redraw. In PoR it runs only as
the removal of effect 0x28: at the effect's end in the round's minute (0xA087 → the clock), whose view redraw
0x310D0(8, 0xFF) follows before any turn, or when the same caster's new cloud replaces the record (0x2C540 inside
0x28B29: an existing record with minutes left goes when the new duration is longer), whose own redraw 0x28EFF follows.
Effect 0x28 is not in the list a downed creature loses (DS:0C14, 0x2BEF4): the kill fight shows it, on both sides the
cloud stays after its caster falls, until it ends (s69's removal "when Darkstar is slain" most likely fell on the
effect's time-out at that round's end: Core has only these two paths and matched DOSBox-X there; not re-checked). So no
held cell reaches a turn start in PoR and the change is not visible there; it follows the program for other modules. One visible case was fixed on the way: a new cloud's message
(0x28EEC) typed over cells of the caster's older cloud that the replacement had just cleared; the Client replaced the
held set with the new cloud's cells and showed the old cells cleared during the message. It now keeps cells already
held (`CombatChooser`, `SpellCloudFormed`). `[?]` Not seen (no caster cast twice).

## Final counts

| Fight | Client frames compared | Equal | Misses |
|---|---|---|---|
| Cloud (the AI's Stinking Cloud), up to the round's end | 324 | 320 | 4: the help lines, three AI turn-start intermediates |
| Guard-last (the box through the dying line) | 219 | 214 | 5: the help lines, four AI turn-start intermediates |
| Kill (the cast, the coughs with a drawn-over box, the caster downed, the next turn start) | 493 | 489 | 4: the help lines, three AI turn-start intermediates |
| Aimed dart (Aim → Target, the defender's turn, the hit, the downed picture, the next aim) | 562 | 558 | 4: the same |

## Tests

New: `CombatPanelTypingTests.A_held_cloud_stays_through_a_turn_start_inside_the_band`,
`The_defenders_turn_keeps_a_box_on_it_unless_its_icon_changes_side`, `Any_copy_to_the_screen_shows_the_turns_end_redraw`,
`Aims_target_leaves_its_box_on_screen_until_the_next_copy`.
`MonsterAiTests` follows the new `DefenderTurned` signature. Full suites with `GOLDBOX_POR_DIR` and
`GOLDBOX_POR_AMIGA_DIR` set: Core 1342 passed + 3 skipped, Client 655 passed.

## Questions for the user

None.

## What remains

- Row 23 under other attacks: the Client no longer clears it at MakeAttack's entry (the program does not write it
  there); the AI and all-Quick fights compared here had nothing on row 23 then. A fight with a spell label on row 23
  followed by an AI attack would confirm it.
- `[?]` The defender's turn that keeps a box (an aimed attack at a defender whose icon keeps its side) and a caster's
  second cloud replacing its first: ported from the read, not seen in DOSBox-X.
- The machine-time transients as before (the AI turn start's panel over the last row 24, the Client's help lines).
- `fight_frames.py grab` presses a rule's key again when a message leaves an answered menu on row 24 and the screen is
  still for 0.4 s; the kill fight's rule skips a lit Quit. A general guard (no key while the panel's name changed but
  row 24 did not) would make long runs safer.

## Ledger evidence

- 0xB105, 0xAEAB → read whole (s71: no class test; the AI cast seen with a stepping caster)
- 0xB3B2 → read (s71: the class-5 step test is the only class test on the cast path)
- 0x14611 (ai ≠ 0), 0x28B29 / 0x28EEC → seen (s71: a monster's Stinking Cloud in DOSBox-X and the Client, equal)
- 0x99FD 0x9AD9–0x9AF1, 0xA087, 0xA806 → seen (s71: the guard-last box through the dying line)
- START 0x2B8B, START 0x257E, START 0x6192 → read whole, seen (s71: a picture frame's copy shows the turn's end redraw;
  fixed)
- 0x310D0, 0x30F0E, 0x30A0F, 0x30C65 → read whole (s71: band rebuild, one-cell redraw, no copy in the cell routines)
- 0x31232 → read whole (s71: ground redraw only on a side change, frame ≠ 0 or the erase flag; copy with flag 0)
- 0x3154B → read whole (s71: ground and picture copied before the pause; the box on its cells goes)
- 0x12F0D, 0xA1E6, 0x317E1, 0x148BE, 0x155F5, 0x15B84, 0x15D53, 0x2BDF0 → read (s71: no wait between their
  cell redraws and the next copy)
- 0xF91E → read (s71: runs only as effect 0x28's removal; not in DS:0C14)
- 0x1407F → seen (s71: Aim's range line stays through a player's attack; the end's erase and redraw)
