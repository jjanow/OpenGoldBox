# Secret of the Silver Blades (DOS v1.30): the 439-byte record, the party opcodes and the area loop

Status: **read and ported**; the layout completed s154 from the Curse import (step 2 of the roadmap, recipe G6 for SotSB). Read with retrore on the `sotsb13` project
(`~/snap/ghidra/common/sotsb13/`); the party handlers are confirmed under unicorn. Offsets: "OVR 0xNNNN" is a SotSB
v1.30 `GAME.OVR` file offset, `tpov_NNNN:oooo` the project's unit address (`bin/sotsbaddr` converts), "DS:NNNN" the
data segment (paragraph 0x0DE2). Ghidra lists a routine's parameters in the reverse of Turbo Pascal's push order;
the calls below give them in Ghidra's order. Anything undecoded is `[?]`. The survey is `survey-sotsb.md`; Curse's
twins are in `cotab-ecl.md` §5a and §7.

## 1. The record layout

`CreatureLayout.Sotsb` and `PorRecordFields.SotsbCreature` place every field a read routine pins; the bytes no
routine places stay raw only and absent from the layout (they throw in the engine) `[?]`. The pattern is Curse's
(`cotab-character-format.md`) moved down and up in places.

**The key routine (s154): SotSB's import of a Curse character, `tpov_00f8:13c3`** (Ghidra splits
its tail off as `FUN_3e98_1680`, the same code; its caller is not resolved by the analysis `[?]`; `tpov_013c:19e0` has a call to `:1680`). It zero-fills the 439-byte record (`0000:73b4`), trims
the name, then copies Curse's 422-byte record field by field, which pins most of the layout below by Curse's
meaning. It renumbers the race (Curse 1→3, 2→1, 3→4, 4→2, 5→5, 7→6, 6 or 0→7: `race` holds SotSB's own numbering),
copies the known spells by id (Curse 0x78 + i → 0x70 + i for i = 1..100, only the ids 1–35, 37–55, 57–62, 64–89,
91–95, 97 and 99; the rest 0), copies five of each spell-slot row, and caps the permanent Str by the race / gender
table DS:4D9F (`[race·16 + gender]`). It does **not** copy: the memorised spells, the camp hours (Curse 0x72), the
undead-turn row (0xE9), the effect pointer, money, the creature type (0x11A), the icon slot (0x143), the type flags
(0x14B), the item count and pointer, the encumbrance, the cure-disease count and script flags (0x191–0x194), the
autocombat byte. So those fields' SotSB places stay where another routine pins them, or `[?]`.

| Field | Offset | Pinned by |
|---|---|---|
| name | 0x00, 16 | the $7C00 text read (OVR 0xA628); import |
| abilities (permanent, current pairs) | 0x10 + 2i / 0x11 + 2i | import (12 bytes); view 0x15 → 0x13 (INT), 0x18 → 0x19 (CON); CHA 0x1B (view 0x2CF, CHKPARTY 0x19) |
| exceptional strength (current / permanent) | 0x1C / 0x1D | the strength code `tpov_0151:11fe` (Str 18; s153); import |
| memorised spells | 0x1E, 75 | the view writer (k 0x1B–0x65 → 0x1E–0x68); SPELL's search (i = 0..0x4A) |
| base THAC0 (60 − x) | 0x6A | import (Curse 0x73) |
| race / class | 0x6B / 0x6C | view 0x72 / 0x73; CHKPARTY 0x72; PSURPRISE; `tpov_0164:0cf9` (6 = human); import |
| age (word) | 0x6E | the clock's year carry `tpov_010c:0240`; import (Curse 0x76) |
| HP max | 0x70 | view 0x76; import (Curse 0x78) |
| known spells (spell i at 0x70 + i) | 0x71–0xD4 | import, i = 1..100 |
| sweep level / size | 0xE6 / 0xE7 | the round start `tpov_00c9:0000` (+0xE6 → combat record +5); the attacks `tpov_00c9:11dd`; import |
| saves | 0xE8, 5 | the saving throw `tpov_0145:1137` (0xE8 + type); view 0x9B → 0xE9; import |
| movement base | 0xED | the movement `tpov_0151:25ea` / `:01ee`; import (Curse 0xE4) |
| highest level / level at the class change | 0xEE / 0xEF | view 0xA0; `tpov_0164:0d6b`; import |
| drained levels / drained HP | 0xF0 / 0xF1 | import (Curse 0xE7 / 0xE8) |
| thief skills | 0xF3, 8 | view 0xA5–0xAC; CHKPARTY; import |
| effect list pointer | 0xFB, 4 | `tpov_0151:28c8`; zeroed by the loader |
| NPC / morale byte, treasure share, reserved | 0xFF, 0x100, 0x101–0x102 | ADDNPC; view 0xB8; import (Curse 0xF7–0xFA) |
| money (7 words) | 0x103, 14 | view 0xBB–0xC5; ROB `tpov_007d:1d49` |
| levels / old levels | 0x111, 7 / 0x118, 7 | ADD EP; the level pairs (view 0xC9–0xD0); PARTYSTR; import (Curse 0x109 / 0x111, 7 each). Seven classes: no monk |
| gender / alignment | 0x11F / 0x120 | view 0xD6 / 0xD8; import (Curse 0x119 / 0x11B; Curse's creature type 0x11A between them is not carried) |
| base attacks ×2 / dice / sides / bonus (two phases each) | 0x121 / 0x123 / 0x125 / 0x127, 2 each | attacks left `tpov_00c9:0df9` (0x121), the round start (0x122); import (Curse 0x11C–0x123) |
| base AC (60 − x) / Str bonus allowed | 0x129 / 0x12A | import (Curse 0x124 / 0x125) |
| monster id | 0x12B | ADDNPC (`tpov_00f8:25c3`); import (Curse 0x126) |
| experience (dword) | 0x12C | ADD EP; import |
| item usability mask | 0x130 | `tpov_0164:0366` (sum of DS:4C92[class]: cleric 2, druid 0x10, fighter 8, paladin 0x40, ranger 0x40, magic-user 1, thief 4); import |
| rolled HP | 0x131 | import (Curse 0x12C) |
| spell slots: cleric / druid / magic-user, levels 1–5 | 0x132 / 0x139 / 0x147, 5 each | import (Curse 0x12D / 0x132 / 0x137); the shipped party agrees (cleric 8: 5 5 4 3; ranger 8: druid 1; magic-user 9: 4 3 3 2 1) |
| monster XP / XP per HP | 0x14E (word) / 0x150 | view 0xF7 / 0xF9; import |
| portrait head / body, icon head / body | 0x151 / 0x152 / 0x153 / 0x154 | import (Curse 0x13F–0x142) |
| icon slot | 0x155 | `tpov_00f8:2676`; the removal `tpov_00ef:38a4` |
| icon size / colours | 0x156 / 0x157, 6 | import (Curse 0x144 / 0x145) |
| item list pointer | 0x161, 4 | ROB `tpov_007d:1e78`; FINDITEM |
| readied items (13 far pointers) | 0x165, 52 | weapon 0x165 (`tpov_0151:3466`), ammunition 0x191 / 0x195 (`:34fd`); import |
| hands used / save bonus | 0x199 / 0x19A | import (Curse 0x185 / 0x186); `tpov_0145:1137` |
| encumbrance (word) | 0x19B | the movement cap `tpov_0151:0396` |
| next pointer / combat record pointer | 0x19D / 0x1A1 | every list walk / `tpov_0151:2953` |
| status, in play, hostile, autocombat | 0x1A6–0x1A9 | `tpov_0151:2953`; view 0x100, 0x10C; LOADMON's difficulty test; import (0x1A6–0x1A8) |
| THAC0 / AC / rear AC | 0x1AA / 0x1AB / 0x1AC | PARTYSTR; to-hit `tpov_0145:0fcd`; the attacks `tpov_00c9:11dd`; import |
| attacks / dice / sides / damage bonus (per phase) | 0x1AD / 0x1AF / 0x1B1 / 0x1B3, 2 each | attacks left `:0df9`, the round start (0x1AE); the damage `tpov_00c9:014c`; import |
| HP / movement | 0x1B5 / 0x1B6 | PARTYSTR, the hit; view 0x119 / 0x11B; CHKPARTY 0x9F; import |

Not placed `[?]` (raw bytes in the module): 0x69 (by the pattern Curse's camp hours), 0x6D (1 in one shipped
character only), 0xD5–0xE5 (known spells past id 100?), 0xF2 (by the pattern the undead-turn row), 0x137–0x138,
0x13E–0x146 and 0x14C–0x14D (the slot rows' tails: levels 6–7?), 0x15D–0x160 (Curse's type flags and item count sit
here by the pattern), 0x1A5. The record round-trips byte for byte through the fields plus the raw copy: all 70
`MON1CHA` blocks and `CHRDATA1–6.SAV` (`SotsbImporterTests`).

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
- The wiring of `BeginRoundSotsb` into a SotSB fight (§4b "Wiring"); the scan's no-slot case past icon size 7 (§4b
  "The square scan").
- The layout's bytes no routine places yet (§1 "Not placed"): 0x69, 0x6D, 0xD5–0xE5, 0xF2, the slot rows' tails,
  0x15D–0x160, 0x1A5 `[?]`.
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
  program in the engine; the square scan, ported s154, is below):
  - Cast allowed (+1) = **not** the stinking-cloud byte of the square scan `tpov_018b:0c80(creature, 8, …)` (below):
    a Stinking Cloud square under the creature takes away casting for the round. Curse and PoR set +1 = 1.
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
- **The square scan** `tpov_018b:0c80` (OVR 0x42450; read and ported s154, lane F): Curse's probe `tpov_0121:0d04`
  (cotab-fight.md "The probe", `CombatMap.ProbeCotab`) with SotSB's square types; in the engine
  `CombatMap.ScanSotsb(c, dir, ref slot, ref terrain, ref stinking, ref cloudkill)` and, for the round start,
  `CombatMap.CastBlockedSotsb`, which `BeginRoundSotsb(…, CombatMap map)` calls (the overload with `bool castBlocked`
  stays for a caller that has the answer). Pascal signature (creature, dir, var slot, var terrain, var stinking,
  var cloudkill):
  - Out bytes first: slot 0, terrain 23, stinking 0, cloudkill 0; the best cost starts at 1.
  - The creature's slot through `tpov_018b:0c28` (the pointers DS:8571 + 4k, a repeat loop up to the count DS:7EE2,
    PoR's 0x31399); 0 when it has none. Its x, y and icon size from DS:7EDF / 7EE0 / 7EE2 + 4 × slot: for slot 0 the
    size byte **is the count** DS:7EE2 (the engine's PoR / Curse probes read their own slot-0 size instead `[?]`).
  - Four icon cells (`tpov_018b:0000`: DS:1B12 + size × 8 + cell × 2, dx then dy; no cell for size 0 or dx < 0),
    each moved one step by DS:1A90 / DS:1A99 + dir (8 = the creature's own cells); the map read `tpov_018b:0483` gives
    the cell's terrain ([DS:86CE] + 7 + y × 50 + x) and slot (DS:8093 + y × 50 + x), both 0 when x is outside 0–49 or
    y outside 0–24 (signed bytes).
  - A slot other than the creature's own is stored (the last one wins). Then: terrain 0, or the terrain out byte
    already 0, makes it 0 (and it stays 0 unless a later slot overwrites the shared byte, below); else **0x1D sets
    stinking**; else **0x1B sets cloudkill**; else a move cost (DS:1A9E + 4t, byte 0) at least the best so far makes
    that terrain the result and its cost the best (ties: the later cell).
  - The cost table's entry 0 is the direction table's dy 5–8 (DS:1A99 + 9 runs into DS:1A9E) and its entries past
    0x1C run into the icon cells DS:1B12: as the program reads them; terrain 0 never reaches the cost test.
  - **The round start passes one byte (`[bp−2]`) for both slot and terrain.** A slot stored there is then read as the
    terrain in the next cell's "already 0" test: a creature cell after an off-arena cell can bring the stinking and
    cloudkill tests back. `ScanSotsb` takes `ref` bytes, so `CastBlockedSotsb` passes one variable twice as the
    program does. The other callers pass four bytes.
  - **What 0x1D and 0x1B are (settled s154)**: the scan's callers treat them as Curse treats 0x1E and 0x1C. The step
    test `tpov_0090:06bb` (Curse `:073b`, `CanStepCotab`) costs one more than the movement left for a 0x1D cell unless
    the creature has effect 0x1E, 0x3F, 0x39 or 0x63, is forced to flee (+0x10) or saves (`tpov_0145:1137(0, 0)`), and
    for a 0x1B cell when the highest level (+0xEE, signed) is under 7, no effect 0x63 and not fleeing. The terrain
    check `tpov_0145:0c52` (Curse `TerrainCotab`): on 0x1D after a move, when +0xF2 is 0, neither effect 0x1F nor
    0x63 and bit 3 of +0x15E clear, a failed save (`tpov_0145:1137(0, 0)`) gives effect 0x1F for 1d4 + 1 (nausea), a
    made one effect 0x1E for 1 (coughing), the same numbers as Curse's; on 0x1B (in play) the highest level +0xEE:
    0–4 dies without a save, 5 unless the save `:1137(0xFC, 0)` succeeds (arguments as Ghidra lists them), 6 unless
    `:1137(0, 0)` does, 7 and up
    nothing (the death: a message, `tpov_0145:1235(0, 0xFF, 0, 0x37)`, then `tpov_0145:0000(…, 6, …)`), Curse's
    Cloudkill. The routine's own messages say so: `:0c10` a coughing line (the save made), `:0c20` a nausea line
    (failed), `:0c3c` a poisoned line and `:0c48` a death line (the 0x1B branch), Curse's cloud texts; +0xEE is
    `CreatureField.LevelHighest` in `CreatureLayout.Sotsb`. So **0x1D is a Stinking Cloud square and 0x1B a Cloudkill
    square**
    (`CombatMap.SotsbStinkingCloud` / `SotsbCloudkill`). New in SotSB: a creature standing in a Stinking Cloud at its
    round start cannot cast that round (Curse and PoR never clear +1 there).
  - Checked: `sotsb_round_oracle.py --squares` (1000 cases, its own seed; private fixture
    `sotsb/program-v1.30/round-squares.json`) runs the round start whole with the scan not trapped on a made-up map per
    case (cost entries 1–44 and icon cells poked over DS:1AA2–1B51, 1–12 slots with sizes 0–7 near and past the
    edges, the creature in one of them or in none, a 50 × 25 arena of one terrain with up to 20 cells around the
    creature of 0x1D / 0x1B / 0 / other terrain and other slots), then calls the scan once more with four separate out
    bytes and a direction 0–8. `SotsbRoundProgramTests.The_square_scan_matches_tpov_018b_0c80` matches every out byte
    (185 stinking, 159 cloudkill, 411 terrain 0, 84 another slot); `The_whole_round_start_matches_tpov_00c9_0000` now runs the
    1000 cases too through `CastBlockedSotsb` (190 cast blocked, 5 where the shared byte changes the answer; the plain
    and movement sets regenerate byte-identical after the oracle change) and
    matches every byte. Left out: a creature with no slot when the count is above 7 (its icon size is then the count,
    and the program reads the DS data after the icon cells, which the engine's 64-byte table does not hold) `[?]`.
  - Ledger grade: CHANGED-minor against Curse's `tpov_0121:0d04` (the same code, types 0x1D / 0x1B for 0x1E / 0x1C).
    A deviation from plan rule 4 (shared code with a profile switch): it is a separate method, because the round start
    aliases two `ref` out bytes (`ProbeCotab` returns a record) and slot 0's size is the count here; folding Curse's
    probe into it waits for a Curse check of the slot-0 case.
- **Wiring** (not done; needs lane B's SotSB fight host): the SotSB fight loop `tpov_0089:011d` calls `tpov_00c9:0000`
  per creature, so the host needs a `CombatMap` built from SotSB's tables (DS:1A90 directions, DS:1A9E terrain, DS:1B12
  icon cells: a `CombatMapOffsets` for SotSB, with its ring / quadrant / row-band offsets still to be read), the slots
  and grid (DS:7EDF, DS:8571, DS:8093) kept by its placement and moves, the arena with the Stinking Cloud / Cloudkill
  squares SotSB's cloud spells write, the item table (DS:7524), `IFightEffects` for SotSB, and the fight loop's own
  steps (the surprise cell cleared after the last creature, §4b above).

