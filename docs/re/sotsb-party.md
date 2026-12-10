# Secret of the Silver Blades (DOS v1.30): the 439-byte record, the party opcodes and the area loop

Status: **read and ported** (step 2 of the roadmap, recipe G6 for SotSB). Read with retrore on the `sotsb13` project
(`~/snap/ghidra/common/sotsb13/`); the party handlers are confirmed under unicorn. Offsets: "OVR 0xNNNN" is a SotSB
v1.30 `GAME.OVR` file offset, `tpov_NNNN:oooo` the project's unit address (`bin/sotsbaddr` converts), "DS:NNNN" the
data segment (paragraph 0x0DE2). Ghidra lists a routine's parameters in the reverse of Turbo Pascal's push order;
the calls below give them in Ghidra's order. Anything undecoded is `[?]`. The survey is `survey-sotsb.md`; Curse's
twins are in `cotab-ecl.md` §5a and §7.

## 1. The record layout (partial)

`CreatureLayout.Sotsb` places only fields a read routine pins; every other field is absent and throws in the
engine (no offset guessed). The pattern is Curse's (`cotab-character-format.md`) moved down and up in places.

| Field | Offset | Pinned by |
|---|---|---|
| name | 0x00, 16 | the $7C00 text read (OVR 0xA628) |
| abilities (current byte of each pair) | 0x11 + 2i | view 0x15 → 0x13 (INT), 0x18 → 0x19 (CON); CHA 0x1B (view 0x2CF, CHKPARTY 0x19) |
| exceptional strength | 0x1C | the strength code `tpov_0151:11fe` (Str 18; s153) |
| memorised spells | 0x1E, 75 | the view writer (k 0x1B–0x65 → 0x1E–0x68); SPELL's search (i = 0..0x4A) |
| race / class | 0x6B / 0x6C | view 0x72 / 0x73; CHKPARTY 0x72; PSURPRISE; `tpov_0164:0cf9` (6 = human) |
| age (word) | 0x6E | the clock's year carry `tpov_010c:0240` |
| sweep level / size | 0xE6 / 0xE7 | the round start `tpov_00c9:0000` (+0xE6 → combat record +5); the attacks `tpov_00c9:11dd` (size > 0x80 or (size AND 7) > 1) |
| saves | 0xE8, 5 | the saving throw `tpov_0145:1137` (0xE8 + type); view 0x9B → 0xE9 |
| highest level / level at the class change | 0xEE / 0xEF | view 0xA0; `tpov_0164:0d6b` |
| movement base | 0xED | the movement `tpov_0151:25ea` / `:01ee` (Curse 0xE4) |
| thief skills | 0xF3, 8 | view 0xA5–0xAC; CHKPARTY |
| effect list pointer | 0xFB, 4 | `tpov_0151:28c8`; zeroed by the loader |
| NPC / morale byte | 0xFF | ADDNPC; view 0xB8 |
| money (7 words) | 0x103, 14 | view 0xBB–0xC5; ROB `tpov_007d:1d49` |
| levels / old levels | 0x111, 7 / 0x118, 7 | ADD EP; the level pairs (view 0xC9–0xD0); PARTYSTR. Seven classes: no monk |
| gender / alignment | 0x11F / 0x120 | view 0xD6 / 0xD8 (Curse's cases) |
| base attacks ×2 (two phases) | 0x121, 2 | attacks left `tpov_00c9:0df9` (0x121), the round start (0x122); `:0902` |
| monster id | 0x12B | ADDNPC (`tpov_00f8:25c3`; Curse 0x126) |
| experience (dword) | 0x12C | ADD EP |
| monster XP / XP per HP | 0x14E (word) / 0x150 | view 0xF7 / 0xF9 |
| icon slot | 0x155 | `tpov_00f8:2676`; the removal `tpov_00ef:38a4` |
| item list pointer | 0x161, 4 | ROB `tpov_007d:1e78`; FINDITEM |
| readied items (13 far pointers) | 0x165, 52 | weapon 0x165 (`tpov_0151:3466`), ammunition 0x191 / 0x195 (`:34fd`) |
| save bonus | 0x19A | `tpov_0145:1137` |
| encumbrance (word) | 0x19B | the movement cap `tpov_0151:0396` |
| next pointer / combat record pointer | 0x19D / 0x1A1 | every list walk / `tpov_0151:2953` |
| status, in play, hostile, autocombat | 0x1A6–0x1A9 | `tpov_0151:2953`; view 0x100, 0x10C; LOADMON's difficulty test |
| THAC0 / AC / rear AC | 0x1AA / 0x1AB / 0x1AC | PARTYSTR; to-hit `tpov_0145:0fcd`; the attacks `tpov_00c9:11dd` (0x1AB + flanked, backstab 0x1AC − 4) |
| attacks / dice / sides / damage bonus (per phase) | 0x1AD / 0x1AF / 0x1B1 / 0x1B3, 2 each | attacks left `:0df9`, the round start (0x1AE); the damage `tpov_00c9:014c` (0x1AE / 0x1B0 / 0x1B2 + phase); the weapon's dice in `:11dd` |
| HP / movement | 0x1B5 / 0x1B6 | PARTYSTR, the hit; view 0x119 / 0x11B; CHKPARTY 0x9F |

So 0x1A7 (ADD EP's test in the survey, `[?]` there) is the **in-play** byte.

## 2. Party opcodes (tpov_0050)

The list head is DS:7D3C, the current record DS:7D38, the next pointer +0x19D; the party size is the view cell
$7F3E (DS:67CA + 0x67C). The dice are `tpov_0145:11c6(sides, count)` = PoR's (count × (Random(sides) + 1), a
byte). Confirmed by `tools/scripts/sotsb_party_oracle.py`, which runs PARTYSTR, CHKPARTY, PSURPRISE, ROB, DAMAGE
and SPELL under unicorn on random parties, and DAMAGE's hit routine on its own (280 cases, 40 per mode; private
fixture `tests/fixtures-private/sotsb/program-v1.30/party.json`; `SotsbPartyProgramTests`: all equal). Engine:
`EclPartyRules.Sotsb*`, the `SotsbHandlers` branches of `EclVm`.

- **PARTYSTR** (`:137c`, OVR 0x1F87): Curse's sum on SotSB's fields: per member HP 0x1B5 + 5 × max(AC 0x1AB − 60, 0)
  + 5 × max(THAC0 0x1AA − 39, 0) + 8 × M + 4 × C, div 10, summed into a byte; M = byte(0x116 + 0x11D × f), C =
  byte(0x111 + 0x118 × f), f = `tpov_0164:0d6b` (`EclMemory.SotsbSecondClassActive`).
- **CHKPARTY** (`:1521`, OVR 0x212C): the selector is the raw field for a type-1 operand, else its value; **k =
  selector − 0x7C00**, so the $7C00 view cells select (Curse subtracts 0x7FFF and its view cells never match). The
  four results are written in order as bytes (min, max, average, found sign-extended); a selector with no case
  writes nothing.
  - 0 (the selector 0): FillChar of min / max / average with 0; found = some member has effect v2 (list 0xFB, next
    +5, byte 0 the id).
  - 0x19 (CHA 0x1B), 0x9F (movement 0x1B6), 0xA5–0xAC (thief skill 0xF3 + k − 0xA5): min (from 0xFF), max (from 0),
    sum div count (16-bit), found 0.
  - 0x72: found = some member's race 0x6B is v2; min 0xFF, max 0, **the average is never set: stack residue** `[?]`
    (the engine leaves that destination as it is, with a diagnostic). The scripts use `CHKPARTY [$7C72], 3` (race 3 in
    the party) 6 times. In five the residue lands in a cell that min and max also get (so the engine leaves max, 0,
    there), in one ($7F7C, ECL2 block 64) in a cell of its own. Each use is followed by a COMPARE of the found cell
    only; no later read of the residue cell was checked `[?]`.
  - 0xC9–0xD0, the level pairs (class index 5, 0, 6, 2, ·, ·, 3, 4: the same pairs as the view): per member the
    level 0x111 + i, or the old level 0x118 + i when it is higher and f holds (signed). Only levels ≥ v2 (signed) count
    for min and max; the sum takes every member. **min starts at 0xFF, read as −1 by the signed compare, so it never
    moves for a level ≥ 0** (confirmed under emulation). The scripts read only max (`CHKPARTY [$7CD0], 0`, the ranger
    level, blocks 80 and 82). 0xCD / 0xCE index the record with an unset local `[?]`: the engine writes nothing.
  - Empty list: the average divides by zero (a fault in the engine).
- **PSURPRISE** (`:18fc`, OVR 0x2507): 1 when a member's class 0x6C is 4 or 10, then 0 into the second destination.
- **ROB** (`:23d1`, OVR 0x2FDC): v1, v2, v3 in order (Curse's operands). r = (100 − v2) / 100 as a Real; v1 = 0 the
  current record, else every member: `tpov_007d:1d49` sets each money word to Trunc(w × r) (`EclPartyRules.RobMoney`,
  matched), then `tpov_007d:1e78` drops items (list 0x161, next +0x2A) with PoR's weight rule and chance v3. **A
  readied item (+0x34 ≠ 0) goes through the unready routine `tpov_0100:1c0f` before `tpov_0151:151b` removes it**
  `[?]` (not ported: the engine removes it and logs a diagnostic; the oracle traps both).
- **DAMAGE** (`:2d82`, OVR 0x398D): f, n, s, b, t (low bytes).
  - Without f bit 0x40 the member die r = 1d($7F3E low byte) is rolled **first**.
  - Attack form (f bit 0x80 clear): f times, the damage b + n d s, then a new r, the r-th member from the head, the
    to-hit `tpov_0145:0fcd` (1d20; ≤ 1 misses, 20 counts as 100; hits when roll + t > AC 0x1AB), and the hit.
  - Save form: bonus f AND 0x1F, type t AND 7. One member (r-th, or with t bit 0x80 the current one, type 0 = no save,
    else type − 1): the damage, the save `tpov_0145:1137` (1d20: 1 fails, 20 saves, else roll + save bonus 0x19A +
    bonus as a byte ≥ save 0xE8 + type), a failed save hits. With f bit 0x40 every member in list order, **each with
    its own damage roll** (PoR rolls once), f bit 0x20 skipping the save. With f bit 0x10 a made save hits as well
    (as Curse).
  - Effects: the class-12 trigger list is SotSB's (8, 9, 0x0A, 0x0D, 0x11, 0x14, 0x21, 0x24, 0x2D, 0x2E, 0x31, 0x32,
    0x36, 0x3D, 0x4E, 0x5E, through `tpov_0145:0287`); **class 16 has no case**, so the to-hit runs no effect. SotSB's
    effect handlers are not ported `[?]` (the roll is left as it is, with a diagnostic).
  - The hit `tpov_007d:210d`: nothing for status 6 **or 7**; the text ("dies" when HP + 10 < the damage, a word);
    `tpov_0151:2953`: PoR's status rule (over ≥ 10, or HP left 0 with status 1 → 6; over > 0 → 5; HP left 0 → 4;
    a status outside {0, 1} (the set at `tpov_0151:2933`) takes the creature out of play with HP 0), plus in combat
    (DS:67E7 = 5) the combat record's bytes `[?]` (not modelled: the VM runs outside combat).
  - End: DS:67F5 = 1 when no member has 0x1A7 set, else 0. When set, the window clears, the party's death
    text (2, 2) and a 3,000 ms wait; always the press-enter line; the current character restored. DS:67F5 is SotSB's
    **leave-area flag** (§4): the engine sets `EclVm.LeaveArea`.
- **SPELL** (`:32ba`, OVR 0x3EC5): members in order until a match: i = **0**..0x4A compares 0x1E + i (the 75 slots);
  the member index counts the members passed without a match; no match (an empty list too) gives 0xFF. Both
  destinations are real (`tpov_007d:06b4`, the raw fields). Then a debug line `tpov_019a:0939`, shown only while
  DS:67EF is set.

## 3. ADDNPC (`:3247`, OVR 0x3E52)

v1 → `tpov_00f8:25c3`: with the word $7F3E < 8, a 0x1B7-byte record from the loader `tpov_00f8:22e6` (block v1 of
`MON1CHA`, the pointers 0x161, 0xFB, 0x19D, 0x1A1 zeroed; then `MON1SPC` as a chain of 9-byte effects and `MON1ITM` of
0x3F-byte items, each link zeroed; a missing `CHA` block shows a message and halts), 0x12B = v1; with the demo flag
DS:67E9 the ids 0x32 / 0x33 / 0x34 load the combat icons of 0x4D / 0x4C / 0x42 (display only); `tpov_00f8:2676`:
0x155 = 0xFF, appended at the tail, current, the lowest slot 0..7 no listed member uses, $7F3E + 1, and
`tpov_0164:0366` when 0xFF ≥ 0x80 `[?]` (not read). Then v2: the current record's 0xFF = (v2 div 2) OR 0x80,
`tpov_0151:2141` `[?]` (not read) and the party list redraw `tpov_0151:07c4`. No hostile byte write. The engine runs
Curse's ADDNPC code (`DoAddNpcCotab`) for both: the same steps; the two recalculations are `EclVm.SotsbClassRecalc` /
`SotsbStatRecalc` hooks, unset (diagnostics). No SotSB NPC loader exists yet on the host side.

## 4. The area loop (`tpov_0050:3db9`, OVR 0x49C4) and the script switch (`:3c5c`, OVR 0x4867)

Read whole: **Curse's area loop** (`cotab-ecl.md` §7) with SotSB's cells and three changes.

- Entry: **DS:67F5 = `tpov_0050:3d56`**: 1 when the demo flag DS:67E9 is clear and no member has 0x1A7 set (an empty
  list too), else 0. DS:67E7 (game mode) = 4, then 3 when $4BE6 = 0.
- $4BF2 = 0 (a new game): with DS:67E9 clear **script 17 on disk 2** (DS:7420 = 2; the party list redrawn), with it set
  **script 3 on disk 1** (the window cleared). DS:67E9 is the **demo** flag: START sets it when the title menu answers
  D (root:025f, :0415; game speed DS:67D6 = 9), as Curse's DS:4FD5.
- The script is **always** reloaded (`tpov_007d:032c`; SotSB saves no script bytes), then its init and vector 4.
- Demo: then every member is removed with `tpov_00ef:38a4(1, 1)` (Ghidra's order: the icon slot freed, $7F3E not
  counted down), nothing else.
- Otherwise: $4BF2 = the running id, or the switch after a NEWECL; a redraw when DS:67E7 ≠ 3 and the loading flag
  DS:67F0 is set; DS:67F0 = 0; DS:A4D4 = 0. The command loop is Curse's: the top-of-loop read `tpov_00d6:08c3` (it
  clears $7EC9 first; S xors $7ECA with 1, L ors in 2 and runs the clock (10 minutes); M, A, C, V, E as Curse's)
  stores the running id in $4BF2 while no switch is pending; while $7ECA > 1 or the key is E (and DS:67F5 = 0): E
  runs the camp `tpov_0050:352b` (vector 2, the camp menu, vector 3 after an interrupted rest), another key the Look
  pass (DS:A4C3 = $7ECA AND 1, $7ECA = 1, vector 1, the switch, $7ECA back); then vector 0; without a NEWECL and with
  DS:67F5 clear: $4BF0 / $4BF1 = x, y sign-extended, the step `tpov_00d6:0c3b` (only with DS:67E7 = 4; $7EC9 ≥ 255
  cancels it and clears the cell; the face decides: 1 moves, 2 / 3 the Bash / Pick / Knock menu), the step sound
  DS:19DA when x or y is negative or changed, DS:A4C6 = 0, DS:A4C7 = 1, vector 1, the switch. Until DS:67F5 is set.
- **The run loop `tpov_0050:3bf2` dispatches nothing while DS:67F5 is set** (it tests the flag before each opcode): a
  DAMAGE that leaves no member in play ends its vector there, and with the flag set at entry not even vector 4 runs
  ($4BF2 is still written: that store is outside the run loop). `EclAreaLoopRules.RunLoopStopsOnLeaveArea`, as Curse's
  DS:4FE0.
- **At the end every member is removed** with `tpov_00ef:38a4(1, 0)` (the icon slot freed, $7F3E counted down) and
  DS:67F5 cleared. Curse leaves that to the main program's reset.
- The switch `:3c5c` is Curse's (`EclScriptSwitchShape.Cotab`): the animation reset, the event byte and the wall
  ahead read again, $7ED5 = 0, the current character saved, vector 4; without a NEWECL $4BF2 = the running id, a
  redraw by the modes, vector 0, then vector 1 and the character restored while no NEWECL ran; repeated while one ran;
  DS:67E8 = DS:67E7 at the end.
- The clock `tpov_010c:033b(unit, count)`: the words **$4BC6–$4BCC**, Curse's order, the carry `:0240` with the limits
  at DS:4BFE: 10, 10, 6, 24, 30, **100** (Curse 256); **a year overflow ages every member (word 0x6E) and subtracts
  the limit** (Curse keeps counting), and sets DS:7D44 = 1 `[?]`. Then `tpov_010c:0000(unit, count)`, the effect
  timeout `[?]` (not read).
- The removal `tpov_00ef:38a4(p1, p2)` (Ghidra's order): p1 ≠ 0 frees the icon slot first (`tpov_0195:014e` on 0x155);
  the head goes with the next member current, another member with its predecessor current; p2 = 0 counts $7F3E down;
  a null current becomes the head. LOADCHAR and DUMP pass (p1 = 1, p2 = 0) in this order.

Engine: `EclProfiles.Sotsb13.AreaLoop` (the rules above), `EclVm.RunAreaEntry`, the command loop of `EclVm.AreaLoop.cs`
and `GameClock` with the profile's year limit and wrap.

Not read `[?]`: the step's door routines (`tpov_00d6:02b7` Bash, `:0576` Pick, `:06d6` Knock, `:0000` the no-option
case) and the face test `tpov_017e:0568`, so the profile keeps PoR's door rules (and `DoorRules` now reads a SotSB
record through the partial layout, so a field it lacks throws rather than reading PoR's offset); the camp menu `tpov_00e1:30df`; the
effect timeout.

### 4a. The view redraw (`tpov_0174:0034`) and the command read (`tpov_00d6:08c3`), read s127

Both decompiled whole (project `sotsb13`); Curse's counterparts are `tpov_010d:00ba` and `tpov_0099:08df`
(`cotab-ecl.md` §7). Cells: globals DS:67C6 (word offset 2 × (cell − $4B00)), view DS:67CA.

**The redraw `tpov_0174:0034`** (called by the loop's entry redraw after `tpov_0151:3031`, the Look pass, each
pass after the step, and the switch):

    if DS:8A52 == 9: DS:8DB6 = 0
    if DS:67F5 == 0:
        if word 0x1CC ($4BE6) == 0 and word 0x270 ($4C38) == 0:
            if DS:8DB6 != 0: tpov_0178:0910()                      # the big-picture draw
        else:
            DS:89DB = tpov_017e:079a(y DS:89D8, x DS:89D7)         # the event byte
            DS:89D2 = byte [DS:0AA8 + word 0x1FA], or word 0x1FC when DS:89DB >= 0x80   # the sky
            if DS:6816 == 0:
                if DS:A4CB == 0: DS:89D5 = 8
                else: DS:89D3 = tpov_0174:0000(DS:8F4D); DS:89D4 = 3; DS:89D5 = 3;
                      tpov_017e:015a(3, 3, DS:89D3, DS:89D2)
            if word 0x1F6 ($4BFB) != 0: DS:89D6 = 0                # the area map flag
            if word 0x3FA ($4CFD) != 0xFF: DS:89D6 = 0
            tpov_017e:0815(facing DS:89D9, y, x)                   # the view
        DS:8DB6 = 0

Against Curse's:
- The picture that keeps the screen is **PIC 9** (DS:8A52, the loaded set's id; Curse PIC 80 in DS:72A4), and the
  redraw request is DS:8DB6 (Curse DS:759A).
- The outdoor branch needs **both $4BE6 = 0 and $4C38 = 0**: a script that sets $4C38 gets the 3D view with $4BE6
  clear. Curse tests $4BE6 alone. `[?]` $4C38's writers and meaning were not searched; the engine tests $4BE6 only.
- The area map is switched off unless **$4CFD = 255** (Curse: only by $4BFB). `[?]` Not in the engine.
- The backdrop: one colour routine `tpov_0174:0000` on DS:8F4D and the constants 3, 3 (Curse: three nested
  routines on DS:7603 / 7602); the sky table is at DS:0AA8 (Curse DS:0A8A), still with no bound. `[?]` Bodies not
  read (drawing).
- The same: nothing at all while the leave flag DS:67F5 is set, no view-mode byte in the 3D test
  (`EclAreaLoopRules.RedrawSkippedOnLeaveArea`, `ViewModeDraws3D = false`, set s127).

**The command read `tpov_00d6:08c3`**: $7EC9 (view 0x592) = 0; the loop below only with DS:67E7 = 4, where the key
byte and the done flag start at 0; then, as Curse's `:0b35`, the text window (1, 17)–(38, 22) is cleared when
DS:A4CA = 0 (`root:1ee9`) and DS:A4CA = 1; the key byte is returned. Outside mode 4 the byte is the uninitialised
local, as in Curse (taken as not E: `cotab-ecl.md` §7; `EclAreaLoopRules.CommandLineGameMode` = 4, set s127).

The loop has **two menus**, switched by DS:A4D4 (cleared by the area loop before its first read):

- DS:A4D4 = 0, the command line **"Move Area Cast View Encamp Search Look"** (`tpov_016b:03c9(&ext, 0, 1, 15, 10,
  13, words, "")`, Curse's menu call; DS:8A88 = 1 before it, DS:8A61 saved before the branches and restored after):
  - **M**: `tpov_016b:0d08` (`root:5712(0x28, 0, 0x18, 0)`, row 24 cleared) and DS:A4D4 = 1.
  - A: with $4BFB = 0 the map flag DS:89D6 toggles and the view is drawn (`tpov_017e:0815`); else a string test
    (`root:dc9e`, then a compare with the string at DS:A5E6) lets the map through, `[?]` not read (a debug or
    parameter test by its shape); failing it, "Not Here" (`root:5f9d(0, 14, …)`) and the position line
    `tpov_0151:316a`.
  - C: DS:8A88 = 0; when the current record's byte 0x1A6 is 0, DS:8A61 = 1 and the cast menu `tpov_00e1:09d1`.
  - V: DS:8A88 = 0, DS:8A61 = 1, `tpov_0100:0d0f`.
  - E: ends the read (the loop runs the camp `tpov_0050:352b` with DS:8A61 = 1, restored after; no call of the
    units' initialisers as Curse's `tpov_009d:0000`).
  - S: $7ECA xor 1, the position line. L: $7ECA or 2, the clock `tpov_010c:033b(2, 1)`, the position line,
    DS:67E1 = DS:67D9 (vector 1), ends the read.
  - An extended key: the party selection `tpov_0100:39ae(key)` between `tpov_0151:0987(0, current)` and
    `(1, current)` (the lit name off and on), then the position line. **No movement here.**
- DS:A4D4 = 1, the move line **"Exit"** (the same menu call, one word): **E** sets DS:A4D4 = 0 (back to the
  command line; the read goes on); up (0x48) runs the forward key `tpov_00d6:071b`, ends the read and draws the
  position line; down / left / right turn the facing DS:89D9 by 4 / 6 / 2 (mod 8; left and right with the step
  sound DS:19DA), recompute the wall ahead DS:89DA (`tpov_017e:0697`), draw the view and the position line. Each
  of the four **stores 0 in the key byte**, so a step returns 0, never 'H' as in Curse. Other keys do nothing
  (no party selection on this line).

So walking in SotSB is behind **M** (Curse walks from the command line), the line returns to the commands with E,
and DS:A4D4 stays set between reads: after a step the next read opens on the move line again.

Engine: the profile's `CommandLineGameMode`, `RedrawSkippedOnLeaveArea`, `ViewModeDraws3D` and `NoAreaMapCell`
($4BFB) follow this reading (s127). `[?]` Not built: the two-menu command line (the Client has no SotSB explore
screen yet), the $4C38 and $4CFD tests, the string test of A.

## 5. Opcodes 0x1F and 0x3C at run time

The run loop `tpov_0050:3bf2` (OVR 0x47FD) fetches the opcode byte and calls the dispatcher `tpov_0050:3980` (OVR 0x458B) while
the stop flag DS:59B4 and DS:67F5 are clear. The dispatcher has no case for 0x1F or anything above 0x41, and 0x3C's
handler `tpov_0050:363d` is an empty frame (push bp / mov bp, sp / pop bp / retf). Neither moves the PC or sets a flag,
so **the run loop fetches the same byte forever: the program hangs**. The engine's policy `UnhandledOpcode = Hang`
reproduces it (0x3C has no row in the profile); no SotSB script uses either.

## Open `[?]`

- CHKPARTY's residue average (0x72) and 0xCD / 0xCE; the unready in ROB; SotSB's effect handlers (class 12); the
  combat-mode branch of the hit; ADDNPC's two recalculations and a host-side SotSB NPC loader.
- The round start's square scan `tpov_018b:0c80` (type 0x1D blocks casting: what that square is in play) and the
  wiring of `BeginRoundSotsb` into a SotSB fight (§4b).
- The layout's other fields (portraits, icons, slots, spell book, item usability, base dice / sides / bonus, base AC,
  hands used, HP max, …): read with the routines that use them. The record's pattern puts base dice at 0x123, AC base
  0x129, hands used 0x199 (Curse + 5 / + 0x14), but no read routine pins them yet `[?]`, so they stay absent.
- The door routines, the camp menu, the effect timeout, DS:7D44.
- §4a: $4C38 (the redraw's second 3D test), $4CFD (area map off unless 255), A's string test against DS:A5E6, the
  backdrop routine `tpov_0174:0000`; the two-menu command line is not built.

## 4b. The round start and the surprise cell (read s131, lane D)

Read with retrore on `sotsb13`; the structure equals Curse's `tpov_008d:0000` / `tpov_0057:0100` (cotab-fight.md).
- **Round start** `tpov_00c9:0000` (OVR 0xCE30 area; called per creature by the fight loop `tpov_0089:011d`, the only
  caller): same steps as Curse's with SotSB's offsets (combat record pointer +0x1A1, in play +0x1A7, hostile +0x1A8,
  Dex through `tpov_0151:117c`, 1d6 `tpov_0145:11c6`). Formula identical: initiative = 1d6 + Dex adjustment, at least 1,
  minus 6 when (hostile + 1) AND the low byte of the mask is non-zero, outside 0-20 -> 0 (bit 1 = the monsters).
- **The cell**: the word **[DS:67CA] + 0x596** (= VM **$7ECB**, PoR $6DCB, the same +0x1100 shift as Curse).
  DS:67CA is the character-view area: the script init `tpov_007d:021e` stores 255 at +0x5C2 (= $7EE1) and the view
  case 0x33E reads +0x67C (= $7F3E), both consistent with the profile's `CharacterView = 0x7C00`.
- **Who clears it**: the fight loop `tpov_0089:011d` stores 0 there once every creature's round start has run
  (before `tpov_0089:0741`).
- **Who sets it**: scripts with SAVE (SURPRISE writes the lost constant $02CB, §survey-sotsb 10.4). SAVE 1 or 2 -> $7ECB
  stands in ECL1 blocks 16 and 32, ECL2 64 and 68, ECL3 80, 97, 98 (and more; SAVE 0 in ECL2 49, 50, 52, ECL3 80, 81,
  82). The engine needs no SotSB-specific cell: `FightRules.SurpriseCell` through `EncounterHost.ReadCell` /
  `WriteCell` already lands on $7ECB for the 0x7C00 profile (test
  `SotsbVmTests.A_script_store_to_7ECB_is_the_surprise_cell_the_round_start_reads_and_the_loop_clears`).
- **Fields and initiative (s132, lane E)**: `CreatureLayout.Sotsb` now has the fight fields the round start, the damage
  `tpov_00c9:014c` and the attacks `:11dd` read (§1). The initiative step is `FightRules.Initiative` (split out of
  `BeginRound`, the same code in all three games). Checked against the program: `tools/scripts/sotsb_round_oracle.py`
  runs `tpov_00c9:0000` whole under unicorn (`por_emu.Emu` on SotSB's START.EXE / GAME.OVR, RandSeed DS:599C) on 400
  made-up records with no items and no effects (the effect trigger `tpov_0145:0466` and the square scan
  `tpov_018b:0c80` trapped), private fixture `sotsb/program-v1.30/round.json`; `SotsbRoundProgramTests` matches
  every initiative byte, the generator state after, the sweep budget (+5 = 0xE6) and the attacks 0x1AD / 0x1AE
  (`AttacksFromRate` of 0x121 / 0x122 with the round counter DS:8DC7). The pregenerated `CHRDATA1–6.SAV` (439 bytes,
  in play, party side, Dex 17–18) roll through the layout (`GOLDBOX_SOTSB_DIR`).
- **Where SotSB's round start is not Curse's** (read s131; **ported s153**: `FightRules.BeginRoundSotsb` and
  `FightRules.SotsbMovement`, checked whole by `SotsbRoundProgramTests.The_whole_round_start_matches_tpov_00c9_0000`
  on the 400 plain cases and 600 movement cases, `sotsb_round_oracle.py --movement`, private fixture
  `sotsb/program-v1.30/round-movement.json`: items with the table's class byte poked per case (DS:7524 is zero in the
  image, loaded at run time), the effects 0x27 / 0x2A / 0x4A, Str in the table; every combat byte the routine writes,
  0x1AD / 0x1AE / 0x1B6, DS:87D7 and the generator match. The fight loop does not call it yet: SotSB has no fight
  program in the engine, and the square scan below is an input, `castBlocked`):
  - Cast allowed (+1) = **not** the second out byte of `tpov_018b:0c80(creature, 8, …)`, a scan of the squares under
    the creature (tables DS:7EDF / 7EE0 / 7EE2 per icon, DS:1A90 / 1A99 per direction, the map read `tpov_018b:0483`):
    a square of type 0x1D sets it (0x1B sets the first out byte, unused here). Curse and PoR set +1 = 1. What square
    0x1D is in play (an anti-magic floor?) `[?]`.
  - The attacks-left recalculation `tpov_00c9:0df9` keeps the smaller of the new count and the old once the creature
    has attacked (+8 ≠ 0): PoR's bug (`docs/re/original-bugs.md` "Attacks gained by a View / Items visit") is not in
    SotSB, which does what the engine's fix does. Ammunition cap as Curse's (only when +0x39 ≠ 0). The round start
    clears +8 before the call, so there it always takes the new count.
  - Sweep budget: +0xE6 as it is (no converted-paladin branch of `PartyTools.SweepBudget`).
  - Movement (+6): `tpov_0151:25ea` rebuilds 0x1B6 from the base 0xED (readied armour of class 2 in the item table
    DS:7524: weight +0x37 < 0x97 → base, ≤ 399 → 9, else 6; + 3 when the item's +0x32 ≠ 0 and below 10), caps it by
    encumbrance (`:0396`: 0x19B − `:13bf` → ≤ 0x200 none, ≤ 0x300 9, ≤ 0x400 6, else 3), doubles it for effects 0x27
    and 0x4A and halves it for 0x2A (`:28c8`), adds the party modifier [DS:67CA] + 0x6E4 ($7F72) on the party side,
    and returns twice that (DS:87D7). No 1–96 clamp and no trigger-0x12 pass (Curse's `CreatureMovement`).
    Settled s153: `:13bf` is the strength allowance (`:11fe` = the strength code from Str 0x11 and exceptional Str
    0x1C, PoR's START 0x1D8A, so `Carrying.StrengthCode` / `AllowanceForCode`; the same stray stack byte for Str above
    25 or exceptional Str above 100); `:0396` is PoR's cap (`StatRecalc.Encumbrance`, signed 16-bit). The item's class
    byte is the item table's byte 0 (`BaseItemTable.Slot`, DS:7524 + 16 × type, rate of fire +5 = DS:7529 in `:0df9`),
    2 = body armour; +0x32 is the item's plus (`CombatRules.ItemPlus`), so magic body armour adds 3; +0x37 its weight.
    The steps write record 0x1B6 and run in byte arithmetic. Order of the effects: 0x27 ×2, 0x2A ÷2, 0x4A ×2 (`[?]`
    which spells). `:25ea`'s other callers (`tpov_007d:2056`, `tpov_0090:12ac`, `tpov_00c9:0d3b`, `:2ae2`,
    `tpov_0100:078e`, `tpov_0151:2141`) are not ported: SotSB's moves, AI and recalculations come with the G6 fight.

