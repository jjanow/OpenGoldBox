# The camp: rest, clock, magic bookkeeping and menus (Pools of Darkness, DOS v1.10)

Units `tpov_006b` (segment 2afc, GAME.OVR 0xDCC8–0x106D8, the camp) and `tpov_00b2` (segment 4390, GAME.OVR
0x2780D–0x2857A, the rest). PoD's camp is Curse's (`camp.md`, `cotab-fix.md`) and SotSB's (`sotsb-town.md`) on PoD's
records (`pod-records.md`) and PoD's linked lists: the party is the far list DS:9CF2 (link +0x1E3), a member's effects
the far list at +0x143 (record: type +0, minutes word +1, link +5), its items the far list at +0x1A7 (63-byte item,
link +0x2A, scroll bytes +0x3C..+0x3E). Read from the decompile and the disassembly (s176); every routine below is
confirmed under unicorn by `tools/scripts/pod_camp_oracle.py` (fixture `tests/fixtures-private/pod/program-v1.10/
camp_rest.json`, 2,100 cases, `PodCampRestOracleTests`): status letters as in the ledger (P = ported and confirmed).

Code: `PodClock`, `PodCamp`, `PodCampRest` (`src/GoldBox.Core/Game/PodCamp.cs`), `PodCampMagic` (`PodCampMagic.cs`),
the rest-time menu (`RestTimeMenu.Pod` since s196, the shell's `ShellRest`; was `PodRestTimeMenu`), `PodGameSpeed`, `PodDifficulty` (`PodCampMenus.cs`). The routines of other units are seams.

## 1. Variables

Program data (not VM cells), kept in `CampState` and `PodCampRest`:

| DS | Size | Meaning |
| --- | --- | --- |
| AE65 | 7 words | rest time, clock-shaped (index 1 minutes, 2 ten minutes, 3 hours, 4 days, 5 months, 6 years) |
| AE73 + n | byte | member n's (1-based, party order) preparation timer, in rest ticks |
| AE7B | word | rest ticks since the last whole-party heal |
| AE7D | byte | 1 while the rest loop runs |
| 8812 | word | rest ticks since the last interruption roll (never cleared by the camp) |
| 82E6 + n − 1 | 72 bytes | effect flags: member n has timed effects left |
| AE64 | byte | set by FIX around its rests: the finishing steps do nothing |
| 9CFE | byte | set when a carry passed a year (members aged) |
| 880C | byte | game mode; 2 = camp |
| 6D0A | 7 words | carry limits 10, 10, 6, 24, 30, 12, 100 (SotSB's) |
| 651A / 651B + 16 · id | bytes | spell class list / level (`pod-program-tables.md` section 2) |

Globals (the 1,024-byte area DS:87F8, VM $0001–$0400; byte n = VM n + 1): the clock bytes 4..10 ($0005–$000B),
game speed 0x11 ($0012), party size 0x1F ($0020), difficulty 0x26 ($0027), rest ticks between interruption rolls 0x2A
($002B) and the roll's percent 0x2B ($002C) (the init vector clears both, `pod-ecl.md` section 5).

## 2. Clock and rest-time arithmetic — P

- **Carry `tpov_00b2:01e9`**(var t): one pass over seven words; a word at or over its limit loses it and the next
  gains 1; the year word ages every party member by one (record word 0xB0), loses its limit (100) and sets DS:9CFE.
- **Clock `:02e7`**(unit, count), pushed (count, unit): the clock bytes read into words, count (a byte) added one at a
  time to the unit's word with the carry after each, written back as bytes (truncated); then the effect timeout
  `:0000`(unit, count). The CLOCK opcode and the area loop reach the same routine (their port is the host's).
- **Effect timeout `:0000`**(unit, count): in camp (DS:880C = 2) it returns unless a flag is set among positions
  1..party size, the scan testing the flag one past the size when none is (a quirk; harmless: the rest loop sets all
  72); outside camp all 72 flags are set first. Duration = count × the limits below the unit (16-bit), in steps of at
  most 10; per step each flagged member (flag cleared) walks its **whole** effect list: 0 minutes skipped; more than the
  step: minutes − step, flag set; else the record is removed (`tpov_00e2:0104`(record, type, member)) and the walk goes
  on at its saved link. No stop at the record that was last when the step began (Curse's), no second ageing of the
  head (PoR's).
- **Carry of the rest time `:02b5`**: `:01e9` on DS:AE65, then months fold into days (30 each), months := 0, days
  capped at 99.
- **Borrow `:038a`**(unit, count): Curse's (`CampTime.Decrement`) on PoD's limits; none left to lend (the search
  reaches months): the rest time cleared (14 bytes).
- `:0472` (two-digit number text) and `:04fd`(highlight) (the rest-time line): ported as `PodRestTimeLine` and
  confirmed (section 9).

## 3. Rest loop `tpov_00b2:0b81`(display) — P

Curse's loop (`camp.md` "Rest", `CampRest.Run`): timers of the party := 0, the 72 flags := 1, with display the window,
the rest time and the rest-time menu `:05f1` (its Exit ends the rest), DS:AE7D := 1. While rest time remains (days,
hours, ten minutes or minutes): with display a waiting key (root 0670:0277) shows the rest time and asks to stop
(`tpov_0108:2254`; yes stops, no redraws); else one tick:

1. rest time − 5 minutes (`:038a(5, 1)`); every 5th tick the rest time shown (display only; the count restarts only
   then);
2. clock + 5 minutes with the effect timeout (`:02e7`);
3. **heal tick `:0705`**(display): DS:AE7B + 1; at 0x120 each member gets `tpov_00e2:212c`(0, 1, member) (1 HP), the
   rest time shown (display only), the heal message **always**, the party redrawn when anyone was healed, the message
   window cleared, the count := 0;
4. **preparation tick `:09d8`**: each member's timer lowered while above 0; at 0 with record 0xAB (preparation hours)
   = 0: the scribe step `:08a2`, if it returns 0 the memorise step `:07c4`, timer := 3 × the level returned;
5. **hourly tick `:0a8f`**(var tick): every 12th tick, each member with record 0xAB above 0 (signed) loses one; at 0
   the steps run with done set (nothing finished, the level of the first pending spell taken) and the timer reloads;
6. **interruption**: global 0x2A above 0: DS:8812 + 1; at 0x2A or more: DS:8812 := 0, `tpov_00e2:1374`(1, 100) ≤
   global 0x2B interrupts: message window cleared, rest time shown (even without display), the interruption message;
   the result is 1.

The window is drawn again and DS:AE7D := 0 at the end.

- **Memorise step `:07c4`**(var done, member): 0 with AE64 or when record 0x1EE (in play) is 0. Else the memorised
  bytes 0x1E..0xAA while the level found is 0: a pending byte (above 0x7F) with done clear is finished (bit 7 off, the
  rest time shown, the message with the spell name `tpov_00bb:6cf9`, done := 1); with done set its level is taken.
- **Scribe step `:08a2`**: the item list while the level found is 0; each readable item (`tpov_00bb:6c36`) scroll
  bytes 0x3C..0x3E above 0x80 (0x80 itself is not pending): done clear, record 0xB2 + id := 1 (learnt), the scroll
  spent (`tpov_00bb:6c6b`(spell, item, member)), the rest time shown, the message, done := 1; done set, its level.
  The spend `tpov_00bb:6c6b` drops a used-up scroll through `tpov_00ec @18ef`, which nils the item's link (+0x2A)
  before freeing it: the program's walk ends after that item (its bytes are still read to the end; s176, section 9),
  so a later scroll's level is missed for the timer. An original bug (`original-bugs.md` "Pools of Darkness (camp)"):
  the engine walks on, `PodCampRest.AsProgram` keeps the stop. With AE64 the routine returns an **unset local** (its only
  effect: the timer the FIX rest reloads, and a FIX rest prepares nothing; the port returns 0 — a machine artifact).

## 4. Magic bookkeeping (`tpov_006b`) — P

- **Preparation time `:0000`**(member): pending memorised bytes count only when record 0x1EE is set; the readable
  items' scroll bytes above 0x7F count always; per group the levels summed as a byte and the highest kept. Record 0xAB
  := 6 when either highest level is above 2, else 4 when either sum is above 0, else 0. Returns 0xAB · 60 + 15 · the
  memorised sum + 15 · the scroll sum (minutes).
- **Memorize's No `:0165`**: every pending memorised byte := 0, record 0xAB := 0.
- **Scroll marks off `:01a9`**: bit 7 cleared on the scroll bytes of every readable item.
- **Slots left `:025f`**(var count, class, level), on the current character DS:9CEE: count := the memorised bytes
  not 0 whose spell has that class and level (pending ones too); returns slots (record 0x17C + 9 · class + level)
  − min(count, slots).
- **Rest for preparation `:07c0`**(var interrupted): the longest `:0000` over the party becomes the rest time (hours,
  ten minutes, minutes; the other words as they were), the rest loop with display, the rest time cleared, the screen
  redrawn (`tpov_00ec:301c`).
- **Sort `:086a`**, on the current character: exchange sort of the 141 memorised bytes by id (bit 7 ignored).

## 5. Menus — P

- **Rest-time menu `tpov_00b2:05f1`**: words Rest, Days, Hours, Mins, Add, Subtract, Exit (codes 0..6); the
  highlighted word starts at minutes (2). Add: +5 minutes when minutes are highlighted, else +1 on the word; Subtract:
  `:038a(5, 1)` or `:038a(1, word)`; then `:02b5`. Extended keys: Up = Add, Down = Subtract, **Left / Right nothing,
  any other extended key = Exit** (PoR's Left / Right moved the highlight). Returns 1 for Rest.
- **Game speed `tpov_006b:15fa`**: global 0x11 (0 fastest .. 9 slowest; shown with its number). Each round the menu
  offers Faster (0) when above 0, Slower (1) when below 9, Exit (2). Extended: Down faster, Up slower (each kept in
  0..9), Escape = Exit. The message window is cleared at the end.
- **Difficulty `tpov_006b:156e`**: one pick of Novice, Squire, Veteran, Adept, Champion (codes 0..4 → global 0x26 :=
  code + 1) or Exit (5); the highlight starts at the current level's index; an extended key goes to the hot-key
  handler `tpov_00aa:2f7b` (the current character's portrait down and up around it), the level kept.

## 6. FIX `tpov_006b:26f2` on PoD's records — P

Read in `cotab-fix.md` "PoD's FIX" (steps 1–10); ported whole as `PodCampFix` with its nested routines `:1807`
(drained levels), `:187f` (okay: status 0x1ED = 0), `:189f` (capacity and counts), `:1a4e` (dice), `:1b34` (missing
HP, 16-bit signed: a negative sum also lets FIX run), `:1b93` (rest time), `:1d63` (second-round spells and time),
`:1f85` (HP handed out), `:20c8` (cures), `:25bd` (needs). The rests are `PodCampRest.Run(display: false)` with
`Fix` (DS:AE64). Confirmed whole under unicorn (300 FIX cases of the fixture, `AsProgram`): the rests run for real,
the effect test `tpov_00ec:27c1`, the spell dispatcher [DS:ACD6] (Restoration 0x66 on DS:AD3B), the remove-curse
routine `tpov_00bb:3336`, `tpov_00e2:186e` (called with 1 then 2 after Heal: the ability recalculation `PodRecalc.Abilities`, wired in `PodHostScreens.Temple.cs`), the member
messages `tpov_00ec:1b08` and the heal `tpov_00e2:212c` as seams. Details the spec left open, read here: the
Constitution loss and the HP loss of Raise Dead apply only from Constitution 14 on (after the loss); the second
round's Raise Dead count is cleared when no Resurrection is left (`:1eec`).

Engine fixes (`original-bugs.md` "Pools of Darkness (camp FIX)"; `PodCampFixTests`): the pool starts at 0 before
the dice; Cure Blindness cures and names the blind member and is spent per cure; Remove Curse removes the curse 0x24
it looked for (through the effect removal, not the remove-curse routine); the second round keeps its Raise Dead count.

## 7. Camp menu, Alter menu, the activity check — P

- **Camp menu `tpov_006b:2829`**(var ended) (`PodCampMenu`): on entry the game mode DS:880C := 2 (the old one kept),
  DS:AE7B := 0, the rest time cleared, the scroll marks off (`:0221` = `:01a9` over the party), ended := 0. The
  screen (read s186, lane O): DS:AAD6 := DS:AAD5, the redraw `tpov_00ec:2ed1` in mode 2 (`root:153b`, PIC 0x80 at
  (3, 3) with its colour cycling, the party list, the position line; the Client's `PodExploreScreen` in mode 2), CLEARBOX
  (1, 17)..(38, 22), DS:214F "the party makes camp..." at (1, 18) in 10 (`PodHostScreens.Camp`). DOSBox-X VGA
  `view/camp_vga.png`: the whole screen equal outside the cycled colours. Words
  Save 0, View 1, Magic 2, Rest 3, Alter 4, Fix 5, Exit 6; **Rest and Fix are left out when global 0x2B (the roll's
  percent) is 100 or more and global 0x2A (safe ticks) is 1** (an encounter certain at the first tick). Save: the save
  (`tpov_006e:2989`(0, 0)), then the quit question (yes: root 0670:0000). View `tpov_00aa:0c9d`. Magic `:10ac`, Rest =
  the rest for preparation `:07c0` (PoD's camp Rest sets the time to the longest preparation and opens the rest-time
  menu), Alter `:172b`, Fix `:26f2`; the three with a var end the camp when it comes back set (an interrupted rest).
  Extended keys: Escape = Exit, others the hot-key handler. On leaving: the scroll marks off, the old mode back, the
  screen redrawn (`tpov_00ec:301c`), the message window cleared.
- **Alter `tpov_006b:172b`** (Ghidra has no function there; ported as `PodAlterMenu` until s197, now the shell's Alter
  `ShellAlter` with PoD's rules, `PodHostScreens.Alter`): until Exit (5, Escape): Order 0 (`:1445`),
  Drop 1 (only with more than one member; `tpov_0075:23ca`, run whole as `PodDrop` through `PodHostScreens.Drop` with
  the gate `tpov_00aa:3594`, no longer refused since s198; the start menu's Drop runs the same), Speed 2 (`:15fa`), Icon 3 (the icon editor
  `tpov_0075:3d36`, then `tpov_00ec:2ed1`; the words at DS:32F7), Difficulty 4 (`:156e`).
- **Check `tpov_006b:03be`**(activity) (`PodCampCheck`): activity 1 (cast) where global byte 1 forbids magic: the
  no-magic message, refused; else the current character with status 1 or not in play: the activity's refusal (cast,
  memorise, scribe), refused. The message is a member message. Returns 1 when allowed.

Confirmed in the fixture's `camp`, `alter` and `check` cases (the commands stubbed).

## 8. Not ported

`tpov_00b2:0d69` and `tpov_006b:2a0c` are empty. Scroll-list mode 2 and 7 of `tpov_00bb:09de` (not called by the
camp) are not read.

## 9. The Magic menu, its commands, Order — P (s176)

Code: `PodCampSpells` with the front end `IPodMagicUi`, `PodScrollLists`, `PodCampOrder`, `PodScrolls`,
`PodRestTimeLine` (`PodCampSpells.cs`, `PodCampOrder.cs`). Confirmed under unicorn by
`tools/scripts/pod_camp_magic_oracle.py` (fixture `camp_magic.json`, 1,300 cases, 13 kinds, `PodCampMagicOracleTests`):
the list window `tpov_00aa @30f3`, the cast, the messages and questions answered by the case, everything else run.

- **Magic menu `:10ac`**(var ended): until ended, Exit (5) or an extended Escape: words Cast 0, Memorize 1, Scribe 2,
  Display 3, Rest 4, Exit 5 (CS:32CE); **Rest is left out** under the camp menu's rule (global 0x2B at least 100 and
  0x2A = 1). The highlight DS:AAE5 starts at 1 and is kept. An extended key (Escape too) goes to the hot-key handler
  with the portrait off and on. Rest is `:07c0` (its var is ended).
- **Spell list window `tpov_00aa @30f3`**(mode, action, var index, var more): the rows of `tpov_00bb:09de`(mode); returns
  the spell picked (0 none) and more (the list had rows). Cast uses (0, 1), Memorize (5, 5) as its question and (1, 2),
  Scribe (6, 0) and (3, 3).
- **Cast `:04f2`**: the check `:03be`(1); then until nothing is picked: a pick clears the window (root 0142:0217) and
  casts (`tpov_00bb @121c`(spell, 0, 1, var)); nothing picked from rows ends; an empty list: the member message
  CS:04DA. The screen is redrawn (`tpov_00ec @2ed1`) when a list had rows.
- **Slot table `:05c9`**: DS:AE8A := 0; per class 0..2 and level 1..9 the slots left (`:025f`) as text (two characters
  at most), one space where the slot byte is 0; a class with a slot gets a line (rows 0x12.., label at column 1, cells
  at 0x0E + 3 (level - 1), colour 10) after the window is cleared. Returns whether any class has slots.
- **Memorize `:0920`**: refused by the check (2), the member message CS:0905 follows **when the member is in play**
  (record 0x1EE): the check's own refusal and this one. Else the pending list (5, 5) first: rows and no pick (No) clear
  the pending spells (`:0165`) and go on, a pick (Yes) ends. Then until done: the slot table (no slots: CS:0905, done),
  the book list (1, 2); no pick ends; a spell with a slot left goes into the **first memorised byte that is 0** (the
  scan has no end test, a byte index) as id + 0x80, then the sort `:086a`. After the book list was shown, the pending
  list once more (No clears). Redraw when a list was shown. The second test (class 2 with DS:AE8A above 0) never holds:
  AE8A is only zeroed (`:05c9`, just before) and lowered while above 0 (`tpov_007c @22cd`); DS:AE88 := 0 is never read
  (byte scan of GAME.OVR / GAME.EXE).
- **Scribe `:0b69`**: the check (3); the marked list (6, 0) with rows asks (`tpov_0108 @2254`, DS:29A1, the answer
  DS:5363 = No): No clears the marks (`:01a9`) and goes on, Yes ends. Until done: the scroll list (3, 3); no pick ends
  (an empty list: the member message CS:0AF2). A spell in the book (0xB2 + id): message CS:0B0A. Else the readable
  items' bytes above 0x7F holding it: message CS:0B26, **once per such byte** (two marked bytes on a scroll: twice;
  kept). Else with a slot byte of the spell's class and level above 0 the **first byte equal to the spell on any item**
  (readable or not; an exact match, so not one marked already) gets bit 7; without a slot, message CS:0B4A. After the
  scroll list was shown, the marked list and question once more. Redraw when a list was shown. The messages are
  `tpov_00ec @1aac` (row 24).
- **Scroll lists `tpov_00bb:09de`(3 / 6)**: `:095a`(pending, typed) = (0, 1) / (1, 1) walks the current member's items
  with `:0858` per readable one (`tpov_00bb:6c36`: item type +0x2E 0x27 or 0x28; a near call, not the stub): typed and
  the type's class byte (the ITEMS table DS:94D6 + 16 type) 0x0C: skipped; the member has effect 0x10, or
  `tpov_0102 @1276`(member, 0) above 0 and class 0x0C: the low 3 bits of +0x35 cleared (identified); any of them set:
  skipped; each scroll byte above 0x80 (6) or above 0 (3) is a row (`:0335`): **item order, no sort, no counts**; a
  level heading (DS:0AAC + 41 level) before a row whose level differs from the previous row's (the first from 0); the
  row text CS:032F (pending) or CS:0332 before the name DS:53CD + 35 id; the item in DS:844C + 4 row. No heading pass.
  Returns whether rows were made.
- **Display `:0ee9`** with `:0e2c` (append a 46-byte node: text[40], flag +0x29, link +0x2A, at the tail the caller
  keeps): a blank heading (CS:0EB3, one space); per party member its name (flag 1), each effect of its list whose id is
  in the set CS:0EB5 (59 ids, `PodCampSpells.NamedEffects`) as one space and the name DS:4061 + 38 id (flag 0), none:
  the line CS:0ED5, then a blank heading. Then root 0142:00d4(0), `tpov_0108 @002f`(0), the list `tpov_0108 @1d45`,
  its release `:2363` and the redraw.
- **Order `:1445`** (read whole s186, `PodHostScreens.Order`): until Exit (2) or an extended Escape: the word table
  DS:AB0E filled with 0xFF, slot 0 := 1 (Place) while moving else 0 (Select), slot 1 (DS:AB10) := 2 (Exit); DS:AAE5
  := the routine's own lit word (1 at first, kept from the menu each pass); the menu `tpov_0108:1009`(DS:29CA "party
  order", DS:2EE8 "Select Place Exit", 1, 1). A plain word 0 or 1 toggles moving (on: the member message
  `tpov_00ec:1b08`(member, DS:20FD, 10, 0): outside a fight the window cleared from row 0x11, the name at (1, 0x12),
  the text at (1, 0x13) in colour 10, no wait; off: `tpov_00ec:1bef`). An extended key: not moving, the member keys
  `tpov_00aa:2f7b` with the portrait `tpov_00ec:0987`(member, 0) / (member, 1) around them; moving, Up 0x48 `:11ce`,
  Down 0x50 `:1326`, then any key the party redrawn (`tpov_00ec:07c0`). DS:AADE := 0 at the end. Tests:
  `PodHostWiringTests.Order_moves_the_current_member_after_select`, `PodCampMagicOracleTests`.
- **Move up `:11ce`** / **down `:1326`** on the party list: the head moving up goes to the tail, the tail moving down to
  the head; otherwise the member changes place with its neighbour. One member: no change.
- **Rest-time line `tpov_00b2:04fd`**(highlight), `:0472`(n): colours 10, the highlighted word 15; row 0x11: the label
  CS:04F0 at column 1; days (word 4, low byte) at 0x0C, CS:04FB at 0x0E, hours (word 3) at 0x0F, CS:04FB at 0x11 (colour
  10), minutes = 10 word 2 + word 1 (low byte) at 0x12 in word 2's colour. `:0472`: decimal, "0" before it under 10,
  two characters.
- **Scroll spend `tpov_00bb:6c6b`**(spell, item, member): the **last** scroll byte holding the spell := 0, the name code
  +0x2F lowered, below 100 the item dropped (`tpov_00ec @18ef`: unlinked, link nilled, freed). Lane G's oracle had
  modelled the first byte and no drop; the rest cases here run it for real (`AsProgram`: the walk end of section 3, an original bug the engine fixes).

Read from the program for lane G's open points: **DS:A7DB** (FIX, set around the poison removals) makes
`tpov_007c @00a0`, the effect handlers' add step, add nothing (return 0); **`tpov_00aa:3c48`** is an **unsigned** word
minimum (`jae`; `PodCampFix` changed, the FIX cases still equal); Alter's word 3 is **Icon**.

### DOSBox-X check (s176)

Slot A with GUY DE VALOIS at 100 of 116 HP, DOMINIC at 90 of 98 and two memorised bytes each of DOMINIC and ABAGAIL
made pending, loaded with $0016 = 25 (it comes up on the overland, where the camp offers Rest and Fix and the saved
globals 0x2A / 0x2B are 0: no interruption roll). In camp: Save B, Rest (the rest-time line read `00:04:45`, minutes
highlighted: the preparation time 4 h + 15 min per pending level, and `PodRestTimeLine`'s colours and columns), Save
C, Fix, Save D (fixture `tests/fixtures-private/pod/dosbox-v1.10/saves/camp_rest_fix`). `PodCampDosboxTests` runs the
Core's rest for preparation from B and FIX from there: every record byte but the far pointers and the whole global
area equal C and D (the pending bytes finished, 0xAB, the clock +4:45, then FIX's heals to full and the clock +0:35;
FIX's dice are the emulator's: the Core equals D with the lowest and the highest rolls alike). The Core's FIX says
nothing here (an HP-only FIX: its seven texts belong to the cures), and a 25 frames/s capture of the window shows the
HP and the clock change within three frames and no message text: in agreement. The cure messages themselves are not
confirmed by the first run.

A second run (fixture `saves/camp_memorize_fix`): DOMINIC's two Cure Light Wounds bytes cleared, GUY DE VALOIS blind
(an effect 0x21 added to his `.EFX`); in camp with DOMINIC current (Down three times): Save B, Magic > Memorize (the
grimoire list with the slot table `2 0 0 0 0 0`, Bless picked twice: `1`, then `0`; Escape; the pending list "Spells
OK?" Keep), Save C, Fix (captured at 25 frames/s), Save D. The Core's `RunMemorize` on the same picks gives C (two
0x81 bytes, sorted) and the same slot-table cells; FIX as the program (`AsProgram`) gives D (the heals, the clock
+1:20, GUY still blind) and says "sight restored" twice for DOMINIC, as the capture shows: lane G's original bug
(the cure on the current character, never spent) seen on the real program.

### What to wire (the Client; not done here)

- `PodCampMenu.OnMagic` = the shell's Magic (`ShellMagic.Run`, step 18b merge step 4) on `PodCampSpells`' commands
  (`RunCast`, `RunMemorize`, `RunScribe`, `RunDisplay`, `RestOffered`); an `IPodMagicUi` over the camp screens
  (the list window over `PodSpellLists.Build` / `PodScrollLists.Build`, the cast `tpov_00bb @121c`, messages, the
  question, the slot table and the Display list with the effect names DS:4061 from the program).
- Alter: the shell's (`ShellAlter.Run(player, PodHostScreens.Alter(g))`, step 18b merge step 3): Order =
  `PodCampOrder.Run(party, …)`, Icon = the icon editor, Speed / Level on globals 0x11 / 0x26 (`SpeedRule.Pod`,
  `DifficultyRule.Pod`), Anim the view picture's colour cycling.
- `PodCampRest.SpendScroll = PodScrolls.Spend`, `Readable = PodScrolls.Readable` (and `PodCampMenu.Readable`,
  `PodCampMagic.Readable`).
- The rest-time display draws `PodRestTimeLine.Line(state.RestTime, menu.Selected)`.
