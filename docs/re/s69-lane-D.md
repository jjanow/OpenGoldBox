# s69 lane D: the remaining DOSBox-X screen checks

Scope: PLAN.md "Next", [release] "s60 lane C / s68 D leftovers": handler 40's body branch and the AI caster on screen;
the handler texts 28, 39, the missile dodge, the paralysing hit and 23 against the Client; the pre-game party menu's
View → Items. Added by the coordinator during the session: the fight's scroll-drop and item-Drop warnings after lane
M's change (s69 lane M), in DOSBox-X. Method as s68 lane D: equal dice on both sides, every distinct frame grabbed on
both and each Client frame looked up among DOSBox-X's (`fight_frames.py compare`), still frames diffed per text row.

## Set-up

- Game: a v1.3 copy from the WizardWorks image (`por_dosbox_game.py`, code-wheel patch). Each fight a copy made by
  `fight_save.py` (save A's script area: CLRMON, LOADMON, COMBAT on one step forward). The DOSBox-X copies have the
  start-up Randomize call (GAME.OVR 0xEBD5) replaced by five NOPs (s68 §6); the Client runs `--seed 0` on the same
  save. Effects were given to members by appending 9-byte records to their `.SPC` files (scratch copies only).
- DOSBox-X on Xvfb :171 / :173 (`dosbox_xvfb.sh`, `START STING`, L, the slot; 3000 cycles for the first fight, 10000
  for the longer ones), the Client `--art dos --sound off` on Xvfb :172 / :174 (`client_xvfb.sh`).
- Fights (all All-Quick unless said, `fight_frames.py grab --rule QUICK=q`):
  - **MU**: three magic-users (MON2 id 94, item count, HP 40 patched), the party at 200 HP with Mirror Image (effect
    0x1C, param 4) on every member.
  - **TK**: two thri-kreens (MON6 id 118: effects 0x68, the missile dodge, and 0x43, the paralysing hit), the party at
    200 HP, Haste (0x27, param 0) on Thrender Grone.
  - **Cloud**: the TK fight with Darkstar holding two Stinking Clouds and magic-user level 9 (`--char 5:0x9B=9`);
    Darkstar's first turn player-driven (C, C, Manual, Left, Left, Target: the cloud on Bakshi's square), the rest Quick.
  - **Hammer**: save A + four orcs, Brother Sean with two Spiritual Hammers; his first turn C, C, the rest Quick.
  - **Party menu**: the pre-game party menu with BAKSHI in the roster (`BAKSHI.CHA/.ITM/.SPC` copied from CHRDATA2,
    `CHARLIST.TXT`; the Client's copy in its `por-saves/characters/`), Add, View, Items.
  - **Drop**: `por_test_saves.py … C=money-fight --scroll C:5=15,9*` (lane M's): the loot left, save D's goblin fight,
    Darkstar's View → Items (the flagged scroll, the darts) and View → Drop (coins).

## Results

| Item | Outcome |
|---|---|
| The AI caster (spell path 0xB105 → 0x14C0F) | seen: a magic-user casts Magic Missile, its cast message and row-23 label equal |
| The AI's item use (0xAFA4 → 0x22AC4) | **fixed**: the row-23 item label (after the words, kept for the cast) |
| Handler 28, Mirror Image losing an image | seen equal, six times (the magic-users' wand and spell) |
| Handler 39, Haste's ageing | seen equal (at the fight's first round start, before the first menu) |
| The paralysing hit 0x10246 | seen equal (thri-kreens, five times) |
| The missile dodge (handler 104) | seen equal (Darkstar's dart at a thri-kreen) |
| Handler 40's body branch | seen equal: the cleared cloud shows a body on its cell; **fixed** the timing of both cloud redraws |
| Handler 23, the hammer | seen equal (Brother Sean's second turn, after his cast began) |
| A move's free attack (0x130AD) | **fixed**: it does not scroll the view |
| The AI's move prompt (0xB396) | **fixed**: written as the step routine begins, step or not |
| The panel's status line (START 0x16A0) | **fixed**: drawn once with the panel, not live |
| The pre-game party menu's View → Items | seen 0 px; **fixed** the pauses' speed with no game (Halve's refusal) |
| The fight's scroll-drop and item-Drop warnings (lane M) | seen 0 px after two **fixes** (typing, row 24 kept) |
| The fight's coin Drop | **fixed**: the coin pick keeps the View page's other texts |

### 1. The AI caster and the AI's item use (MU fight)

The magic-users use their wand (item path) on their first turns and later cast Magic Missile from memory (spell path:
the casts-a-spell message, then the spell label on row 23), the missiles taking Mirror Images. The first run: 1705 of
2441 Client frames equal (69.8 %); nearly all misses were one thing: **the item use's row-23 label**. 0x22AC4 in a fight
(0x22B58–0x22BF2, read whole with the decompiler): START 0x16EC writes the user and the uses-an-item words with pause
flag 0, then row 23 gets the item label and the item's name (0x76B6, 0x0FE2), then PauseOnly (0x7E4E) and START
0x2383; the cast follows and its end clears row 23. DOSBox-X shows the label from the end of the words until the cast's
results are over. The Client set the label before the words and cleared it after the pause. **Fixed**
(`CombatChooser.ItemUsed`). After: 2007 of 2099 equal (95.6 %); the 88 left are the after-fight screens the DOSBox-X
grab did not reach (its last Return was never pressed: 7 presses against the Client's 8), the other 3 the s68 turn-start intermediate (a new panel over the last
row 24, machine time). Test `ItemUseLabelTests` (fails without the fix).

### 2. Handler texts (TK fight; MU for 28)

Ageing (39) at the first round start, the paralysing hit (five), the missile dodge (one) and the slain-helpless deaths
typed the same on both sides, in the same order; the lost image (28) six times in the MU fight. The first TK compare:
2679 of 3447 (77.7 %), the misses:
- **A move's free attack** (0x130AD): Brother Sean (Quick) struck a thri-kreen stepping away; the Client scrolled the
  view to Sean (4060 px), DOSBox-X left it. The Client scrolled on every MakeAttack by a Quick or AI creature, but that
  scroll is the AI's own attack step (0xBA22: ScrollView(its square, 2, toward the target), before the sweep test);
  0x130AD and the handlers' extra attacks call MakeAttack without it. **Fixed**: Core raises `Fight.AiAttackAimed` at
  0xBA22 and the Client scrolls there only. Test `FreeAttackViewTests` (the free-attack case fails without the fix).
- **The AI's move prompt**: a panicked thri-kreen took no step and attacked; DOSBox-X showed the move prompt with its
  full movement through the attack, the Client nothing. 0xB3B2 (read whole) writes 0xB396 and the movement ÷ 2 on row
  24 as its first act, before the key check and the movement test; the Client wrote it only before a step taken.
  **Fixed**: `Fight.AiMoveStarting` at 0xB3B2's entry. Test `MonsterAiTests.The_step_routine_announces_itself_before_any_step`.
- Small leftovers: 40–46 px frames of a moving icon or a typed glyph caught half drawn (machine time), and the s68
  turn-start intermediate (panel over the last row 24, 345–348 px).
After the fixes (rerun): see "Final counts".

### 3. Handler 40's body branch (Cloud fight)

Darkstar's cloud covers Bakshi and Phineas's square; Bakshi and Thrender choke and turn helpless, the thri-kreens slay
the helpless ones in the cloud, and when Darkstar is slain the cloud's removal (handler 40, its cloud-end text on
row 24) puts the body terrain back on the cell where a body lies, the covered terrain on the others: the same cells on
both sides. The party is destroyed at the end on both (the window; the program quits after its key, as the Client).
Three Client differences, all **fixed**:
- **The cloud's message before its redraw** (0x28EEC): DOSBox-X types the caster's cloud words over the old ground and
  only then redraws the view on the aimed cell (0x28EFF); the Client drew the cloud at once (1406 px for 20 frames).
  The node now records the cells' bytes before the cloud (`StinkingCloud.Shown`, display only) and the screen shows
  them (`CombatView.HeldGround`) while the message types.
- **The cloud's end**: handler 40 says its text before it changes the cells and nothing redraws the map until the next
  turn's start draws the view: DOSBox-X kept the cloud through the text and the round's teammate-dying line; the
  Client cleared the cells at once (573 px). The Client holds the caster's cloud cells from the text to the next
  `TurnStarted` or view rebuild.
- **The panel's status line**: the aim showed Bakshi's panel; when the cloud made him helpless the Client drew the
  helpless word under his panel at once (live), so the nausea message's name was drawn over it. START 0x1583 draws the
  status line (START 0x16A0–0x170D) once; a later message blanks its row. The Client now keeps the status as drawn
  (`CombatView.ShownStatus`) and drops it once its row has been blanked (`TextWindow.RowClears`). Test
  `PanelStatusSnapshotTests`.
After the fixes: see "Final counts".

### 4. Handler 23 (Hammer fight)

Sean's C, C begins the cast; at his next turn the cast message, then handler 23's gains-an-item text at row 10 with its
pause, on both sides in the same frames. Up to the continue question 540 of 548 Client frames equal (the misses are
half-drawn moving icons and the turn-start intermediate). The DOSBox-X grab missed the continue question's Return
(its key came while the screen was still), so the after-fight frames were not compared.

### 5. The pre-game party menu's View → Items

Add BAKSHI, View, Items, Ready ×2, End, Trade (the unready warning, the member pick, Escape, Select), Drop (No, then
Yes: the mail dropped), Join, Exit, Exit: every still screen **0 px**. A frame grab of View, Items, Halve: DOSBox-X shows
Halve's refusal on row 24 for 0.22 s; the Client showed nothing. The party menu's pages take their pauses from the
game's speed, and before a game is loaded there is none: the Client took speed 0. The program's start-up sets DS:49E2 to
1 (0xE600, `start-menu.md`). **Fixed**: `TradeContext.GameSpeed` is the game's or 1 (row messages, PauseOnly, the
outside effect messages). After: all Client frames equal. Test `PreGameSpeedTests`. (Add on an empty roster does
nothing in the Client; not checked in DOSBox-X.)

### 6. The fight's scroll-drop and item-Drop warnings (lane M's change, DOS)

Darkstar's flagged scroll → Drop: the name and the scribe warning in the box, the lose-it question, Yes, the gone-forever
text, Drop it? No. Still frames 0 px. Frame by frame, two differences, both **fixed**:
- **Typing**: DOSBox-X types both box texts (START 0x77F8 with DS:4A00 set, the fight's typing flag, ~42 ms a
  character), the Client drew them at once (lane M's open item). `ConfirmLoseScroll` / `ConfirmDrop` print through a
  window with the panel's `TypeDelay` / `WordDelay`, set on the page before the print.
- **Row 24 while they type**: the menu routine leaves its row up with the chosen word lit (the Items menu's Drop, then
  the yes/no with Yes lit) until the question replaces it; the Client blanked row 24. `CombatScreen` keeps the page's
  last row-24 menu (its own, or the yes/no on it) during a box text, as it did for handler 131's text.
After: the scroll passage 82 of 82 Client frames equal, the darts' unreadied Drop 31 of 31. Test
`FightDropPageTests.Drops_warning_types_into_the_box_before_the_question`.

The fight's coin Drop (View → Drop, platinum, 2): after the drop the coin list comes back and DOSBox-X keeps the page's
other texts as they were (the encumbrance 103, from before the drop); the Client rebuilt the page (101). The coin pick
draws only its list over the screen (as 0x21547's money redraw, s39). **Fixed**: `ChooseCoins` takes the View page as
View last drew it, with the money box 0x21547 clears (columns 12–26, rows 7–14) replaced by the list (the Amiga
page's additions, outside that box, stay). After: 6 of 6 frames equal. Test
`FightDropPageTests.The_coin_pick_keeps_the_view_pages_other_texts`.

## Final counts

With every fix in, each Client run compared against the same DOSBox-X capture (Client frames found among DOSBox-X's;
frames after the point the DOSBox-X grab ended left out):

| Fight | Client frames compared | Equal | Misses |
|---|---|---|---|
| MU (AI caster, item use, 28) | 2011 | 2008 | 3: the turn-start intermediate (s68) and two row-24 frames of it |
| TK (39, paralysis, missile dodge, flee) | 2966 | 2939 | 27: half-drawn moving icons / glyphs (7–46 px), the turn-start intermediate, cursor boxes on AI turn starts, and the two of "What remains" |
| Cloud (40's body branch) | 2640 | 2615 | 25: the same transient kinds |
| Hammer (23) | 548 | 540 | 8: the same transient kinds |
| Pre-game View → Items, fight Drop passages | all | all | 0 |

## Questions for the user

None.

## What remains

- **Darkstar (Quick, a magic-user) guarding last in a round** (TK fight, 2 frames): DOSBox-X shows the move prompt
  with his full movement for one frame (17 ms), then Guarding, and keeps his cursor box through the round's
  teammate-dying line; the Client shows Guarding at once and the box is gone during that line. The prompt may be machine
  time (the Client draws no frame between 0xB3B2's prompt and the guard, if Core calls it there: a magic-user that is
  not fleeing finishes inside 0xB3B2); the box is not explained: the turn's end (0x99FD 0x9AD9–0x9AF1) redraws the
  creature's cell on the other paths (s30). Not looked into further.
- An AI cast of an **area** spell (the aim 0x14611 for an area) is still not seen on screen: the magic-users carry
  Stinking Cloud but chose Magic Missile every time.
- The fight page's box texts now follow the camp page's print (the Amiga's per-word wait included); not seen in FS-UAE.
- The Client's Add on an empty roster (nothing happens) not checked in DOSBox-X.
- Machine-time transients as before: the AI turn start's panel over the last row 24, a cursor box caught on an AI
  creature's turn start, half-drawn moving icons and glyphs.

## Tests

New: `ItemUseLabelTests`, `FreeAttackViewTests` (2), `PreGameSpeedTests` (2), `FightDropPageTests` (2),
`PanelStatusSnapshotTests`, `MonsterAiTests.The_step_routine_announces_itself_before_any_step`. Changed:
`CampScreenTests.A_combat_only_item_asks_use_it_and_yes_spends_a_charge` gets a game's memory (speed 0: a camp always
has a game; with none the pauses now use the start-up speed 1). Full suites with `GOLDBOX_POR_DIR` set
(`GOLDBOX_POR_AMIGA_DIR` not set): Core 1312 passed + 31 skipped, Client 648 passed.

## Ledger evidence

- 0x22AC4 → seen (s69: the AI's wand, the row-23 item label after the words, kept for the cast; fixed)
- 0xB105, 0x14C0F → seen (s69: a magic-user's Magic Missile from memory in DOSBox-X and the Client)
- 0xF61B (28), 0xF8A6 (39), 0xFC07 (missile dodge), 0x10246 → seen (s69: their texts in DOSBox-X and the Client)
- 0xF91E (40) → seen (s69: the body branch on screen; its text before the cells, held to the next turn)
- 0x28B29 / 0x28EEC → seen (s69: the cloud's message over the old ground, then the redraw)
- 0x130AD → seen (s69: no scroll for a free attack); 0xBA22 → read (the AI attack step's ScrollView)
- 0xB3B2 → read whole (s69: the move prompt first), seen
- START 0x16A0 → seen (s69: the status line drawn once with the panel)
- 0x21DAA / 0x223A9 in a fight → seen (s69: typed, row 24 kept); 0x234E1 → seen (the coin pick over the kept page)
- 0x19AE0 pre-game View → Items → seen (s69: 0 px; the start-up speed 1)
