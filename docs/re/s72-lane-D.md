# s72 lane D: the s71 D leftovers (DOS side)

Scope: the three `[?]` items of `s71-lane-D.md` "What remains": a defender's turn that keeps the aim's box (0x31232
with frame 0 from 0x1407F when the icon keeps its side); a caster's second Stinking Cloud "replacing" its first
(0x2C540 inside 0x28B29, as s71 read it); row 23 under an AI attack after a spell label. Method as s71: the routines
read whole (retrore decompiler on `por13`), equal dice on both sides (DOSBox-X copies with the start-up Randomize at
GAME.OVR 0xEBD5 replaced by five NOPs, the Client `--seed 0` on the same save), every distinct frame grabbed on both
and each Client frame looked up among DOSBox-X's (`fight_frames.py compare`).

## Set-up

- Game: a v1.3 copy from the WizardWorks image (`por_dosbox_game.py`). Fight copies from `fight_save.py`; the DOSBox-X
  copy of each with the Randomize NOP.
- DOSBox-X on Xvfb :231 (`dosbox_xvfb.sh`, `START STING`, L, A; 3000 cycles), the Client `--art dos --sound off
  --seed 0` on :232 (`client_xvfb.sh`), both grabbed at once.
- Fights:
  - **Cloud twice**: s71's cloud fight (vector 0 = CLRMON; SETUPMON 4, 2, 4; LOADMON 94, 1, 94; COMBAT; every member at
    200 HP, the party moved to (8, 4) facing west, the monster's wand unreadied, the magic-user patched to class 2,
    movement 2, 40 HP) with **two** Stinking Clouds memorised (`--monpatch 94:…,0x18=0,0x19=34`; 0x1A stays 34). Every
    member Done → Quit, 75 keys.
  - **Orcs, aimed**: save A + 4 orcs of MON2 (`1C0B0004000400042400 --hp 200`), the orcs at 40 HP
    (`--monpatch 4:0x32=40,0xB1=40,0x11B=40`). Thrender (round 1, an orc on the square west of him) goes Aim, Next (the
    orc, Target offered), Target; everyone else Done → Quit; 32 keys.
  - **Orcs, aimed late**: the same with Phineas dying at the start (`--char 6:0x10C=5,0x11B=0`, so every round ends with
    the teammate-dying line) and Thrender Done → Delay in round 1, then Aim, Next, Target at his delayed turn; the Done
    rule also takes the Bandage menu; 30 keys.
  - **One orc, dart last**: one orc of MON2 at 40 HP (`1C0B0004000100042400`), Phineas dying, Darkstar Done → Delay in
    round 1, then at his delayed turn (the last of the round) Aim, Next until the orc, Target (a dart); 26 keys. Run
    against the Client before and after the row-23 fix.
  - **Cure, then orcs**: the "orcs, aimed" save; Brother Sean (round 1) goes Cast, Cast on the list's lit entry (Cure
    Light Wounds), Target on himself; then the orcs' turns; everyone else Done → Quit; 24 keys.

## Results

| Item | Outcome |
|---|---|
| 1. The defender's turn keeping the aim's box | **seen, equal**: the orc Thrender aimed at faced east already; it turned toward him without changing side and its box stayed through its turn, the attack pose and the hit, until the next turn's copy (422 of 429 Client frames equal; the misses are the help lines and AI turn-start intermediates) |
| 2. A second Stinking Cloud of the same caster | **read and seen, equal; s71's reading corrected**: 0x28B29 adds effect 0x28 with the plain add 0x2BD3C, not 0x2C540, so nothing is replaced: the first cloud stands beside the second and each ends at its own time-out (885 of 893 Client frames equal, both time-outs inside the run) |
| 3. Row 23 under an AI attack after a spell label | **read and seen, equal**: no spell or item label can reach an AI attack (the cast's end 0x27F44 clears row 23); Sean's Cure Light Wounds label on row 23 through its message, gone at the cast's end, then the orcs' attacks with row 23 blank on both sides (330 of 337 equal). **Fixed** on the way: Aim's own end clears row 23 in attack mode (0x15FC2–0x15FD4); the Client cleared it only at the next turn start, so a range line stayed through the round's end (seen: Darkstar's dart thrown last in the round, DOSBox-X blank through the teammate-dying line, the Client still showing the range line (range 3), 183 px for the whole pause); after the fix 230 of 232 equal |

### 1. The defender that keeps its side

The orcs stand west of the party facing east. In round 1 Thrender (the flail) has an orc on the square west of him:
Aim starts on Thrender himself (range 0, no Target), Next puts the box on the orc (range 1, Target offered), Target.
MakeAttack's entry turns the orc toward Thrender (0x1407F → 0x31232(0, frame 0, new facing)); its facing stays on the
east side (old ÷ 4 = new ÷ 4), so 0x31232 draws the icon over what the view holds and copies: the box stays. On both
sides the aim's box is under the orc through the attack words, Thrender's attack pose, the hit and the end's redraw of
Thrender; it goes at the next creature's turn (0x319D2 copies, after 0x15D53's cell redraw 0x15F87 had drawn the
orc's cell into the buffer). Every Client frame of that stretch equals a DOSBox-X frame (the orcs fight, 422 of 429;
the "aimed late" fight, Thrender at a delayed turn, again equal, 361 of 369). The misses in both are the help lines
before the step and the AI turn-start intermediates (the orc's panel over the last row 24, 356 px; machine time, s30).
`Fight.DefenderTurned` / `FacingDrawn(…, ground)` as ported in s71: seen, the `[?]` removed.

### 2. The second cloud

**Read.** s71 took the replacement from 0x2C540 (an older record of the same effect leaves first when it has minutes
left and the new duration is longer) and said 0x28B29 calls it. It does not: 0x28B29 (read whole again) calls
GAME.OVR 0x2BD3C (Ghidra 4208:0e52), the plain add that appends a 9-byte record to the creature's effect list with no
search, as Core's `FightSpells.StinkingCloud` (→ `EffectHandlers.AddEffect`) already did. So a caster's second cloud
leaves the first one's record and cells alone; both are numbered 0 when the caster's first cloud is the list's last
node (the numbering quirk: the walk does not count the last node), and handler 40 at each time-out clears the first
node with that caster and number, the older cloud first, as the time-outs come in that order too.

**Seen.** The magic-user (class 2, movement 2, two Stinking Clouds) walked in rounds 1 and 2, cast its first cloud at
its third turn (party members in it coughing) and its second at its fourth turn, overlapping the first: after the
second cast's redraw five cells showed cloud, the first cloud's four and one more. The new cloud's message typed over
the view as it was (the overlapped cells already cloud). Later the first cloud timed out at a round's end (the
air-clears line, then the round's redraw) and a round after that the second; both time-outs fall inside the run.
885 of 893 Client frames equal; the misses are the help lines and seven AI turn-start intermediates. Nothing was held
at the new cloud's message, so s71's "keeps cells already held" at the cloud message (`CombatChooser`) has no case in
PoR; it is kept (harmless) and its comment now says why.

### 3. Row 23

**Read.** The writers of row 23 in a fight: Aim's range line (0x1529B in attack mode), Manual's (0x15722 / 0x15768 in
attack mode), the cast's spell label (0x2A332) and the item label (0x22B58: read whole s72, it writes the label only for an item that casts, DS:6DBF set, and then always calls the cast 0x27C38, so the label meets the cast's clear). Who clears it: the cast's every way out
(0x27F44, START 0x4047(0, 23, 39, 23)), Manual when the line did not get through (attack mode), and Aim's end
(0x15FC2–0x15FD4: when its attack-mode flag is set, START 0x4047(0, 23, 39, 23) after the key loop, whatever ended it).
Nothing clears row 23 at a creature's turn (0x99FD: 0x319D2 and the panel START 0x1583, which clears rows 1–21 of
columns 23–38), at MakeAttack (0x1407F) or at the AI's start (0xABCF: row 24 by 0x2CFCA and the message rows by START
0x2383). So the state at an AI attack is whatever the last writer left, and every writer clears at its own end: a
spell or item label is gone with its cast before any later turn, and no AI attack (or any other) can run under a
spell label. The case s71 asked for does not exist in PoR; what exists is the range line between Aim's end and the
next turn start.

**Seen.** The cure fight: Brother Sean's Cure Light Wounds shows the begins-casting and casts-a-spell words, the label
on row 23 through the aim and the healed words, row 23 cleared at the cast's end; the next turns are the orcs', each
attacking with row 23 blank. DOSBox-X and the Client equal through all of it (330 of 337; the misses are the help
lines and AI turn-start intermediates). The orcs fight: after Thrender's aimed flail blow DOSBox-X blanks row 23 right after the attack's end redraw
(0x142C5–0x1430E) while Thrender is still current, then the next orc's turn starts; the Client blanked it at that turn
start (`TurnStarted`), with no wait between, so the frames were equal. With something shown between, they differ: in
the one-orc fight Darkstar, delayed to the round's end, throws a dart at the orc; the round's end shows the
teammate-dying line (0xA806, START 0x1693 with its pause). DOSBox-X: row 23 blank before the line; the Client kept
the range line (range 3) on row 23 through the line (183 px, the whole pause).

**Fixed.** Core raises `Fight.AimEnded` at the end of `FightMenu.AimAt` in attack mode (every exit); the Client clears
its row-23 line there (`CombatChooser.AimEnded`). The one-orc fight after the fix: 230 of 232 Client frames equal (the
help lines and one AI turn-start intermediate). The Client's own clear at `TurnStarted` stays (nothing reaches it any
more in PoR; harmless). The orcs fight run again with the fix: 422 of 429, as before.

## Final counts

| Fight | Client frames compared | Equal | Misses |
|---|---|---|---|
| Cloud twice (the second cloud beside the first, both time-outs) | 893 | 885 | 8: the help lines, seven AI turn-start intermediates |
| Cure, then orcs (a spell label, then AI attacks; fixed Client) | 337 | 330 | 7: the help lines, six AI turn-start intermediates |
| Orcs, aimed (the kept defender box; fixed Client) | 429 | 422 | 7: the help lines, six AI turn-start intermediates |
| Orcs, aimed late (Thrender delayed; Client before the fix) | 369 | 361 | 8: the help lines, seven AI turn-start intermediates |
| One orc, dart last, before the fix | 232 | 229 | 3: the help lines, one AI turn-start intermediate, the range line through the dying line |
| One orc, dart last, after the fix | 232 | 230 | 2: the help lines, one AI turn-start intermediate |

## Tests

New: `MovingIconCallerTests.Aim_in_attack_mode_clears_row_23_at_its_end` (Core: Aim → Next → Exit raises `AimEnded`
once), `CombatPanelTypingTests.The_range_line_goes_at_the_end_of_aim` (Client: MakeAttack's entry keeps the line,
`AimEnded` clears it). Full suites with `GOLDBOX_POR_DIR` and `GOLDBOX_POR_AMIGA_DIR` set: Core 1345 passed + 3 skipped (the SotSB ones), Client 659 passed.

## Questions for the user

None.

## What remains

- `[?]` The Amiga program's aim end (hunk code for 0x15D53) is not read: `AimEnded` clears the range line under Amiga
  art too, assumed as DOS.
- The machine-time transients as before (the AI turn start's panel over the last row 24, the Client's help lines).
- `fight_frames.py` step patterns must allow for the lit word's brackets (`[DELAY] QUIT` against `GUARD DELAY QUIT`)
  and for the Bandage entry when a member is dying; a note for the next runs, not a tool change. A key list with two
  Up presses 0.4 s apart on the spell list moved DOSBox-X's highlight once and the Client's twice (one run: DOSBox-X
  cast Cure Light Wounds, the Client Bless); not looked into (`[?]` the list's key handling between redraws, or the
  tool's timing); the runs above take the list's lit entry with no move.

## Ledger evidence

- 0x1407F → seen (s72: the defender's turn keeping its side keeps the aim's box, equal)
- 0x31232 → seen (s72: frame 0 with no side change draws over the view, the box stays)
- 0x15D53 → read whole, seen (s72: its end clears row 23 in attack mode; ported, `Fight.AimEnded`)
- 0x28B29 → read whole, seen (s72: the record goes in by 0x2BD3C, no replacement; a second cloud beside the first)
- 0xF91E → seen (s72: two clouds of one caster, both numbered 0, end in their own order at their time-outs)
- 0x99FD, 0xABCF, START 0x1583 → read (s72: none clears row 23)
