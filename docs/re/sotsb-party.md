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
| paladin's cures left (Curse 0x191) | 0x6D | creation 1 (`tpov_00ef:0df0`, class 3); LoadChar 1; the routine of effect 0x6E `tpov_00a4:3784` (on removal: (paladin level − 1) div 5 + 1); the cure `tpov_0100:3eea` (− 1 while ≠ 0, then effect 0x6E added) (s155) |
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
| item count | 0x160 | `tpov_0151:2141` (0, + 1 per item of the list); full at 16 (`tpov_0100:150a`, `tpov_013c:1dc8` / `:2130`, `tpov_00a4:089c`); `tpov_0100:3942` (15) (s155) |
| item list pointer | 0x161, 4 | ROB `tpov_007d:1e78`; FINDITEM |
| readied items (13 far pointers) | 0x165, 52 | weapon 0x165 (`tpov_0151:3466`), ammunition 0x191 / 0x195 (`:34fd`); import |
| hands used / save bonus | 0x199 / 0x19A | import (Curse 0x185 / 0x186); `tpov_0145:1137` |
| encumbrance (word) | 0x19B | the movement cap `tpov_0151:0396` |
| next pointer / combat record pointer | 0x19D / 0x1A1 | every list walk / `tpov_0151:2953` |
| status, in play, hostile, autocombat | 0x1A6–0x1A9 | `tpov_0151:2953`; view 0x100, 0x10C; LOADMON's difficulty test; import (0x1A6–0x1A8) |
| THAC0 / AC / rear AC | 0x1AA / 0x1AB / 0x1AC | PARTYSTR; to-hit `tpov_0145:0fcd`; the attacks `tpov_00c9:11dd`; import |
| attacks / dice / sides / damage bonus (per phase) | 0x1AD / 0x1AF / 0x1B1 / 0x1B3, 2 each | attacks left `:0df9`, the round start (0x1AE); the damage `tpov_00c9:014c`; import |
| HP / movement | 0x1B5 / 0x1B6 | PARTYSTR, the hit; view 0x119 / 0x11B; CHKPARTY 0x9F; import |

**The bytes no field holds** (swept s155, lane Q: every instruction of `GAME.OVR` and `START.EXE` with the offset as
a displacement; the import's reads of the Curse record at the same numbers set aside):
- 0x137–0x138 and 0x14C–0x14D are **levels 6 and 7 of the cleric and magic-user slot rows** (seven per row): the
  slot recalculation clears 0x137 / 0x138 below Wisdom 17 / 18 (`tpov_0164:062c`, record 0x15) and 0x14C / 0x14D
  below Intelligence 12 / 14 (`tpov_0164:07be`, record 0x13); `tpov_0164:01e1` / `:021f` add into the druid and
  magic-user rows by index. 0x13E–0x13F (the druid row's 6 and 7 by the same pattern) and 0x140–0x146 have no
  constant access `[?]`.
- 0x15D and 0x15E are **creature-type flag bytes** read by effect handlers: `tpov_00a4:0394` (effect 4) the current
  character's 0x15D bit 0 → attack − 7; `tpov_00a4:03d6` (effect 7) the other creature's 0x15E bit 2 → attack + 1;
  more reads in `tpov_00a4`, `tpov_0113` and `tpov_0145:0cdf`. Their bits are not read as a whole `[?]` (not placed:
  Curse's one-byte `CreatureTypeFlags` bits differ). 0x15F: no access.
- 0x1A5 is the **magic resistance** (percent): read by `tpov_0145:01e1` (§6); no instruction writes it, so only the
  record loads set it (`MON1CHA` blocks). Not a field yet (the test is not ported).
- 0xF2: `tpov_0164:0ac6` writes 0xF2 + i by index (the thief-skill rows, DS:4CAD by class, DS:4D3D by race, DS:4D48
  by Dexterity for i < 6); constant reads at `tpov_0050:050e` (LOADMON), `tpov_0145:0c9d`, `tpov_007d:089b`
  `[?]` (their base registers not followed).
- 0xD5–0xE5: no constant access; reachable only as 0x70 + id for spell ids 101–117 `[?]`.
- 0x69: 141 displacement hits (most on other records); not sorted `[?]`. The record round-trips byte for byte through the fields plus the raw copy: all 70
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
    0x36, 0x3D, 0x4E, 0x5E, through `tpov_0145:0287`); **class 16 has no case**, so the to-hit runs no effect. The
    class-12 handlers are ported (§6).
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
`tpov_0164:0366` when 0xFF ≥ 0x80 (the class recalculation, sotsb-save.md §2b). Then v2: the current record's 0xFF =
(v2 div 2) OR 0x80, `tpov_0151:2141` (the stat recalculation, §2b) and the party list redraw `tpov_0151:07c4`. No
hostile byte write. The engine runs Curse's ADDNPC code (`DoAddNpcCotab`) for both: the same steps; the two
recalculations are `EclVm.SotsbClassRecalc` / `SotsbStatRecalc`, set from a game folder's program
(`SotsbRecalc.Attach`, s155). No SotSB NPC loader exists yet on the host side (`Host.CreateNpc` gives PoR's record;
the hooks skip a record that is not 439 bytes, with a diagnostic).

**The recalculations' order** (re-read s155, lane Q; the routines themselves are another lane's): the loader
`tpov_00f8:22e6` runs neither (its callees are file, string and memory routines only). The join runs
`tpov_0164:0366` on the new record when the 0xFF **it was loaded with** is ≥ 0x80 (before ADDNPC's morale write),
then ADDNPC writes the morale and runs `tpov_0151:2141` on the current record (DS:7D38), then the redraw. With
$7F3E ≥ 8 `:25c3` adds nothing and ADDNPC still writes the morale into, and recalculates, the current member. The
engine takes the same order through the hooks `EclVm.SotsbClassRecalc` / `SotsbStatRecalc`
(`SotsbVmTests.Addnpc_runs_the_class_recalc_in_the_join_then_the_stat_recalc_after_the_morale`). Not done: the icon
call `tpov_0195:01cf(slot, id, "CPIC")` (with the demo remap) has no host call for SotSB (display).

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

The step's door routines and the face test are Curse's on SotSB's cells, and the camp menu is read (§7, s155).
Not read `[?]`: the effect timeout.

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

- CHKPARTY's residue average (0x72) and 0xCD / 0xCE; the unready in ROB; SotSB's effect handlers outside class 12
  (§6); the combat-mode branch of the hit; a host-side SotSB NPC loader.
- The SotSB fight's steps still run as Curse's (§4b "Wiring"): fight start, turn, end of round, moves, AI, cloud
  removal and the third cloud list; the scan's no-slot case past icon size 7 (§4b
  "The square scan").
- The layout's bytes no field holds (§1): 0x69, 0xD5–0xE5, 0xF2, 0x13E–0x146, the flag bytes 0x15D / 0x15E, 0x15F,
  0x1A5 (magic resistance, not a field) `[?]`.
- The camp sub-screens (§7), the effect timeout, DS:7D44.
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
  0x1AD / 0x1AE / 0x1B6, DS:87D7 and the generator match. Since s155 SotSB's round (`Fight.Round` with `Fight.Sotsb`,
  "Wiring" below) calls it with the fight's map; the square scan, ported s154, is below):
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
    `tpov_0100:078e`) are not ported: SotSB's moves and AI come with the G6 fight; `tpov_0151:2141` (the stat
    recalculation, 0x1B6 = the return / 2) is (sotsb-save.md §2b).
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
- **The combat map's offsets (read s155, lane F)**: `CombatMapOffsets.Sotsb13`, read from the code by
  `SotsbProgram.CombatMap` (each DS offset the immediate of a `mov al,[di+imm]` at its place in v1.3's GAME.OVR, as
  Curse's `CotabProgram.CombatMap`): directions DS:1A90 (`tpov_0097:0363` / `:0378`), terrain DS:1A9E
  (`tpov_0089:13b5`, `tpov_0186:0447` / `:04c8`, `tpov_018b:01c6`), icon cells DS:1B12 (`tpov_018b:0028` / `:0048`),
  and the placement tables of the fight start's unit `tpov_0097` (Curse's `tpov_005d`) at Curse's offsets + 0x74: ring
  direction DS:0350 (`:0f6e`), ring start DS:0360 (`:0cae`), arena direction DS:0370 (`:0a41`, read with `idiv` where
  Curse shifts), start x / y DS:0374 / 037C (`:0d32` / `:0d67`), row bands DS:0384 (`:1256`), feature steps DS:03C0
  (bases 03BF / 03C3, `:0201` / `:0218`). The 0x78 bytes from the ring direction to the feature steps are Curse's;
  the direction table is Curse's, the terrain entries 0–0x18 too (0x19–0x1C SotSB's own), the icon cells differ.
  - The terrain table holds 29 entries (0–0x1C): the icon cells follow at DS:1B12. Cloudkill (0x1B) is an entry;
    Stinking Cloud (0x1D) is past it, so its move cost is the icon cells' first byte (size 0, cell 0), as the program
    reads it. The rules file carries 31 entries (`TerrainCount`): 0x1D and 0x1E (a body type) are icon size 0's row,
    which no other file holds (as Curse's 64 and 65). `PorCombatTables.Load` reads 66 entries as for Curse; a data
    segment rebuilt from the rules files reads 0 past the icon cells `[?]` (no arena terrain above 0x1E is known).
  - No wilderness map and no wilderness classes: Curse's DS:0354 has no copy (SotSB's bytes there are text) and the
    outdoor arena builder `tpov_0097:0939` is empty (Curse's `tpov_005d:0991`–`:0e4a` are not in SotSB; the unit holds
    18 routines to Curse's 25). `tpov_0097:094b` picks the 3D builder `:0875` (Curse's `:08cd` with its DS cells moved)
    when the area word 0x1CC ($4BE6) is set, else the empty one: an outdoor SotSB fight builds no arena; the engine
    then leaves the arena as reset `[?]` (the program keeps what GetMem gave, header bytes 4–6 set); the placement then
    runs on that arena as it is (not exercised).
  - The dungeon arena's square features `tpov_0097:0084` are Curse's `tpov_005d:00d3` (code generation only): on a
    marked room square a 0x1A centre and 0x1B neighbours (`ArenaBuilder.BuildDungeonCotab`). In SotSB 0x1B is the type
    the scan and the terrain check treat as a Cloudkill square, so those feature cells act as Cloudkill squares
    (death at the highest level 0–4, saves at 5 and 6), and 0x1A is the type of the third cloud list (below). Read
    from the bytes only; nothing ran it `[?]` whether intended.
  - The placement routine `tpov_0097:0c60` is Curse's `:1380` with the offsets moved, signed multiply / divide for
    unsigned (no change for the values read) and without Curse's two tests of the game mode DS:4FD3 = 3, which never
    hold in a fight (Curse sets 5 first: FightPlacement's note). The fight start `tpov_0097:10dc` (Curse's `:17fe`) is
    longer: a slot limit 0x48 (Curse 0xFF) and a count of the monster side over the list DS:7D3C (+0x1A8, link +0x19D)
    `[?]` not ported; `:1564` (Curse's `:1c3b`) is 78 bytes longer `[?]` not compared.
  - `rules/combatMap.json` is now decoded under `sotsb-1.3` (`PorRulesProfiles.Sotsb13.CombatMap`); tests
    `SotsbProgramImportTests.The_combat_map_tables_sit_where_their_readers_say` and
    `The_placement_tables_are_Curses_moved_by_0x74`.
- **The cloud spells (read s155, lane F)**: Stinking Cloud `tpov_0113:29c5` (OVR 0x2F010) and Cloud Kill `:4f39`
  (OVR 0x31584) are Curse's `tpov_00c2:27eb` / `:4f95` (cotab-spells.md) with SotSB's square types and DS cells: the
  lists DS:8D91 (stinking, 4 cells, effect 0x28) and DS:8D95 (cloudkill, 9 cells, effect 0x5B), the cell directions
  DS:349F / DS:34A3 (Curse's DS:27D9 / 27DD, the same bytes), the aim DS:8D8B / 8D8C, the current character DS:7D38,
  the arena [DS:86CE] + 7, the bodies DS:8692 + 7k (count DS:86CD). The types: stinking 0x1D (Curse 0x1E), cloudkill
  0x1B (Curse 0x1C), and where Curse tests a body square 0x1F SotSB tests **0x1C or 0x1E** (two body types). Curse's
  Cloud Kill writes its ninth cell twice (the loop's last pass unrolled), SotSB's once: the same bytes. Cloud Kill
  checks a creature once per square it covers, as Curse's (original-bugs.md, the same fix). After laying the cells
  both call the terrain check `tpov_0145:0c52(1, c)` (ported s155 from the s154 reading above:
  `EffectHandlers.TerrainSotsb`, the scan with four out bytes; **not run against the program** `[?]`; the cloud's caster made current as Curse's `[?]` not read for SotSB: `tpov_0145:0b14` is Curse's search
  by its bytes). In the engine: `EffectHandlers.LayCloud` (the cell loop, shared with Curse) with
  `CloudTerrains.Sotsb`, chosen when `EffectHandlers.Sotsb`. Checked: `tools/scripts/sotsb_cloud_oracle.py` (800
  cases, its own seed; private fixture `sotsb/program-v1.30/clouds.json`) runs both routines whole on made-up maps
  (arena, slots, bodies, clouds already on both lists near the aim, edges), the casting level, effect add, message,
  drawing, pause and terrain check trapped and logged; `SotsbCloudProgramTests` matches every node byte (kept terrain,
  clouded flag, number), every arena cell written, the effect's id, minutes and param, and the creatures checked in
  order.
  - **Removal and redraw `[?]`** (read in part, not ported): the clouds end through handlers in `tpov_00a4` (Curse's
    `tpov_0064`; dispatched from `tpov_0050:3980`, e.g. `:1268`, `:2dd1`, which Ghidra splits badly). They give a
    clouded cell back the body type 0x1C or 0x1E when a body lies there (writes at `tpov_00a4:1225`, `:1f18`,
    `:2ddd`, `:33d5`, `tpov_0097:144b`, `tpov_018b:100d`), take the node out of its list and free it, then call `tpov_00a4:00dd`, which
    draws **every** cloud of **all three** lists again: DS:8D95 as 0x1B, DS:8D91 as 0x1D and a third list DS:8D8D
    (one cell at +0x1A / +0x1B when +0x11 ≠ 0) as **0x1A**, new in SotSB `[?]` which spell builds it. Curse redraws
    only the list of the cloud that ended. Which body type goes back, the third list and the handlers' ids are `[?]`.
- **Turn order (read s155, lane F)**: SotSB's fight loop `tpov_0089:011d` does not pick turns as Curse's
  (`tpov_0057:0100`, weighted 1d100 draws per pick). After the round starts (`tpov_00c9:0000` per creature in list
  order, DS:7D3C, link +0x19D) and the surprise cell cleared, `tpov_0089:0741` clears 72 slots (DS:8E2A − 4 + 4k) and
  inserts each creature of the list in order by its initiative (combat +3, signed): the search runs k = 1..0x40 and
  stops at the first slot holding a lower initiative (an empty slot counts −1) or an equal one when 1d2
  (`tpov_0145:11c6`) comes up 1; the creatures from there move down one slot up to 0x48 (one pushed past it is
  dropped); a search that does not stop puts the creature in slot 0x41. The turns `tpov_0089:089e` then run k = 1, 2, …
  to the first empty slot (DS:8F4A), then the end of round `:0f61`. After the fight `:0387` runs when DS:7D44 ≠ 0
  `[?]`. Ported: `FightRules.TurnOrderSotsb`; checked: `sotsb_round_oracle.py --order` (600 cases, 1–80 creatures,
  ties common; private fixture `sotsb/program-v1.30/round-order.json`), `SotsbRoundProgramTests.The_turn_order_matches_tpov_0089_0741`
  matches every slot and the generator after.
- **Wiring (s155, lane F)**: `Fight.Sotsb` / `FightKit.Sotsb` (with `Program = FightProgram.Cotab`: Curse's routines
  where SotSB's were not read): `Fight.Round` runs the round start through
  `BeginRoundSotsb(…, CombatMap)` (the square scan on the fight's map), clears $7ECB, builds the turn order and runs
  `Fight.Turn` per creature in it (`:089e` taken as Curse's turn `[?]`), then the end of round (as Curse's `[?]`).
  The cloud spells use SotSB's types (above), the missile its own cue table (sound.md §9). `SotsbFight.Kit`
  (GoldBox.Data) builds the kit from the rules files under `sotsb-1.3` (spells, combat map and AI steps) as Curse's, with no
  turn-undead table (SotSB has no turning, sotsb-program-tables.md §5); null without `rules/aiSteps.json`;
  `SotsbGameDirectory.RulesTables` decodes them from the folder. **`PorFight.Kit` still answers null for SotSB**:
  SotSB's stat recalculation is not ported and PoR's START 0x1758 does not fit its record (a fight start throws), and
  Curse's AI reads past SotSB's memorised-spell slots; a host gets no SotSB fight until both exist. Test
  `SotsbSaveGameTests.A_fight_runs_on_the_sotsb_kit` builds the fight from save A on the kit (recalculation stubbed):
  fight start, 3D arena and placement on SotSB's tables, the round start with the scan, the turn order (no turns).
  `PorFight.DungeonArena` / `Area` read the view flag for SotSB as for Curse; `PorGame` keeps Curse's outside-fight
  hooks off for a SotSB kit. The terrain check at the end of round and after a move goes to `TerrainSotsb` when
  `EffectHandlers.Sotsb`; a cloud's end redraws every cloud of both lists with SotSB's types (the third list not
  modelled) and puts back body type 0x1C `[?]` (0x1C or 0x1E). Still Curse's and unread for SotSB `[?]`: the fight
  start (`tpov_0097:10dc`, `:1564`), the turn `:089e` (each creature gets one `Turn` in the order: anything of
  Curse's turn that relies on being picked again, such as a delay, is lost), the end of round `:0f61`, the moves
  (step test `tpov_0090:06bb` costs 0x1D / 0x1B, `ProbeCotab` there still tests 0x1E / 0x1C), Dispel Magic's square
  test (0x1E / 0x1C), the free attacks, the AI, the menu, the item handler, the stat recalculation, the effect
  handlers (class 12). A module imported before s155 has no `rules/combatMap.json` under `sotsb-1.3`: re-import.


## 6. The effect engine (read s155, lane Q)

Read in `sotsb13` and under emulation (`tools/scripts/sotsb_handler_oracle.py`, private fixture
`sotsb/program-v1.30/handlers.json`, `SotsbEffectHandlerTests`). Code: `EffectHandlers.Sotsb.cs` (`Sotsb = true`; the
VM sets it for `EclHandlerSet.Sotsb` and wires `EclPartyRules.SotsbEffectTrigger`).

- **The table** DS:87E6 + 4·id (Curse DS:6FC0 + 4·id), far pointers to overlay stub entries, built by
  `tpov_00a4:3969` (the handlers sit in unit `tpov_00a4`); ids 0x53 and 0x68 are set by the spell-table builder
  `tpov_0113:67a1` (both `tpov_0113:61ae`, the monsters' special, as Curse's `tpov_00c2:658f` does). Ids 1..113 and
  120 are set; 114–119 and 121 up are null (no class lists them). **SotSB numbers its effects its own way**: Curse
  has 147 ids, and from about 0x3E on (and at 0x0D) the routine of an id is not Curse's routine of the same number.
- **The caller** `tpov_0145:0423(removed, record, creature, id)`: the table entry, or DS:89C6 (= `tpov_00a4:3908`, the
  item-effect routine: item +0x3D cast through `tpov_0145:1235` or removed through `tpov_0145:00a6`) while DS:8DB8
  is set (the item-use paths `tpov_0100:1a23` and `tpov_0113:376b` set it; `:3908` clears it).
- **The trigger** `tpov_0145:0287(creature, id)`: the creature's own first record of the id (`tpov_0151:28c8`); else,
  for the ids of the Pascal set at `tpov_0145:0267` (0x15, 0x2D, 0x2E, 0x31: PoR's aura set), the party list from
  DS:7D3C is walked **until the first carrier counts** (in a fight, DS:67E7 = 5, only one whose target list around
  it, range 6 for 0x31 else 1, holds the creature's slot; outside a fight any carrier). The handler runs with
  removed = 0 and the carrier's record. PoR's 0x2B04A and Curse's `tpov_00e3:027a`: the same rule.
- **The classes** `tpov_0145:0466(creature, class)`: `EffectHandlers.SotsbClasses` (all 256 classes matched; 0, 0x0D,
  0x10 and above 0x16 run nothing). Class 12 is `EclPartyRules.SotsbSaveTriggerEffects`; class 16 has no case.
  Classes 6 and 9 first run **the magic resistance** `tpov_0145:01e1`: when record 0x1A5 ≠ 0, DS:87D3 (the pending
  effect) ≠ 0 and (DS:87D4 = 0 or DS:87D5 bit 3): 1d100 ≤ 0x1A5 + (11 − `tpov_0151:2e86`(DS:87D8)) × 5 (byte
  arithmetic) clears DS:87D4 and, unless the effect is 0x5B or 0x52, DS:87D3. `tpov_0151:2e86(spell)` is the current
  character's casting level by the spell's class byte DS:449D + 16·spell (0: the larger of 0x111 and 0x114; 1: 0x115
  − 7, at least 0; 3: the larger of 0x116 and 0x115 − 8; 4: 12; each level byte + the old-level byte 7 further on
  times `tpov_0164:0d6b`; 6 when 0x111 and 0x116 are 0 and 0x115 < 8, and whenever DS:8D99 is set and the class
  byte is not 4). **Not ported** `[?]` (classes 6 and 9 run in a fight only; the engine logs a diagnostic).
- **The cells**: PoR's order with one byte inserted at DS:87D7 `[?]`: 87D2 save roll, 87D3 pending effect, 87D4
  damage, 87D5 element mask, 87D6 rate, 87D8 spell, 87D9 damage dice, 87DB target blocked, 87DF attack roll, 87E2
  morale, 87E7 save type, 87E8 the last save (the save `tpov_0145:1137` sets it to 1 before the class-12 run, as
  Curse's). DAMAGE (`tpov_0050`, `tpov_007d`) writes none of 87D3–87D9: outside a fight its class-12 run sees what the
  last fight or cast left there `[?]`; the engine runs it on cleared cells (`EffectHandlers.EclTrigger`).
- **The class-12 routines test "removed" first** and do nothing for a removal (PoR's do not test it); other routines act on a removal (effect 0x6E's, §1).

**Ported: the class-12 handlers** (the saving throw's, which DAMAGE runs), matched on 960 direct calls (60 per id:
random cells, carrier, current character and record): 8 / 0x2D `:0413` and 9 / 0x2E `:0450` (PoR's 8 / 9), 0x0A
`:048d`, 0x11 `:0665` (Shield, spell 0x0F), 0x14 `:06ca`, 0x21 `:0d51`, 0x24 `:0fb9`, 0x31 `:15e8` (Prayer, `:0292`
for the carrier's side), 0x32 `:163d` and 0x36 `:1678` (Curse's 50 / 54, with **Curse's bug**: 0x36 reads DS:7523,
the game-saved flag, not DS:87E8; fixed the same way, `original-bugs.md` "Curse effect 54"; the oracle sets DS:7523 =
DS:87E8), 0x3D `:1974` (PoR's 61), and three new ones: **0x0D** `:05ac` save + 1 unless element bit 3, attack − 1
(Curse's 0x0D is suffocation); **0x4E** `:2674` save + 1; **0x5E** `:2eef` with save type 0, 2 or 4: save + 1..5 by
the carrier's current Constitution (0x19: 4–6, 7–10, 11–13, 14–17, 18–20); outside 4..20 an unset local is added
(stack residue) `[?]` (the engine adds nothing and logs it; those oracle cases are skipped).

**Not ported `[?]`**: every other id (the engine logs it and does nothing). The table, with the classes that run each
id and, as triage only, the Curse routine of the most similar instruction shape (opcode sequence with numbers masked;
SotSB's epilogue differs, so 1.00 is rare and a high score proves nothing):

| Id | Routine | Classes | Status |
|---|---|---|---|
| 0x01 | 00a4:02a9 | 10,17 | like Curse 0x01 (0.80) `[?]` |
| 0x02 | 00a4:02c1 | 10,17 | like Curse 0x02 (0.87) `[?]` |
| 0x03 | 00a4:02ff | 7,15 | like Curse 0x03 (0.83) `[?]` |
| 0x04 | 00a4:0394 | 11 | like Curse 0x04 (0.87) `[?]` |
| 0x05 | 00a4:38ff | 15 | empty |
| 0x06 | 00a4:03b7 | 6 | like Curse 0x87 (0.89) `[?]` |
| 0x07 | 00a4:03d6 | 10 | like Curse 0x1A (0.82) `[?]` |
| 0x08 | 00a4:0413 | 11,12 | **ported** |
| 0x09 | 00a4:0450 | 11,12 | **ported** |
| 0x0A | 00a4:048d | 6,12 | **ported** |
| 0x0B | 00a4:04b8 | 15,17,19 | like Curse 0x0B (0.79) `[?]` |
| 0x0C | 00a4:05a3 | – | empty |
| 0x0D | 00a4:05ac | 11,12 | **ported** |
| 0x0E | 00a4:05cc | – | empty |
| 0x0F | 00a4:05d5 | – | like Curse 0x2C (0.61) `[?]` |
| 0x10 | 00a4:065c | – | empty |
| 0x11 | 00a4:0665 | 6,11,12 | **ported** |
| 0x12 | 00a4:069e | 9 | like Curse 0x7C (0.93) `[?]` |
| 0x13 | 00a4:38ff | – | empty |
| 0x14 | 00a4:06ca | 6,12 | **ported** |
| 0x15 | 00a4:06f5 | 15 | like Curse 0x15 (0.77) `[?]` |
| 0x16 | 00a4:077a | – | like Curse 0x16 (0.71) `[?]` |
| 0x17 | 00a4:080a | 19 | `[?]` |
| 0x18 | 00a4:38ff | – | empty |
| 0x19 | 00a4:0a03 | 1,15 | like Curse 0x19 (1.00) `[?]` |
| 0x1A | 00a4:0a38 | 10 | like Curse 0x1A (0.82) `[?]` |
| 0x1B | 00a4:0274 | 7,15 | like Curse 0x4A (0.71) `[?]` |
| 0x1C | 00a4:0a83 | 5,6,9 | `[?]` |
| 0x1D | 00a4:0b5d | 4 | like Curse 0x1D (0.73) `[?]` |
| 0x1E | 00a4:0b8f | 11,15 | like Curse 0x1E (0.75) `[?]` |
| 0x1F | 00a4:0274 | 7 | like Curse 0x4A (0.71) `[?]` |
| 0x20 | 00a4:0c8b | 4 | like Curse 0x91 (0.88) `[?]` |
| 0x21 | 00a4:0d51 | 10,11,12 | **ported** |
| 0x22 | 00a4:0d82 | – | like Curse 0x22 (0.73) `[?]` |
| 0x23 | 00a4:0ded | 21 | like Curse 0x23 (0.85) `[?]` |
| 0x24 | 00a4:0fb9 | 10,12 | **ported** |
| 0x25 | 00a4:0fd2 | 1,15 | like Curse 0x25 (0.83) `[?]` |
| 0x26 | 00a4:05a3 | – | empty |
| 0x27 | 00a4:1002 | 18,22 | like Curse 0x27 (0.84) `[?]` |
| 0x28 | 00a4:1096 | – | like Curse 0x5B (0.74) `[?]` |
| 0x29 | 00a4:13e5 | 5 | like Curse 0x29 (0.83) `[?]` |
| 0x2A | 00a4:1429 | 18,22 | `[?]` |
| 0x2B | 00a4:145f | – | like Curse 0x2B (0.72) `[?]` |
| 0x2C | 00a4:14f4 | – | like Curse 0x2C (0.68) `[?]` |
| 0x2D | 00a4:0413 | 11,12 | **ported** |
| 0x2E | 00a4:0450 | 11,12 | **ported** |
| 0x2F | 00a4:159e | 11,15 | like Curse 0x04 (0.83) `[?]` |
| 0x30 | 00a4:15c3 | 11,15 | like Curse 0x04 (0.83) `[?]` |
| 0x31 | 00a4:15e8 | 10,12 | **ported** |
| 0x32 | 00a4:163d | 12,20 | **ported** |
| 0x33 | 00a4:0274 | 7 | like Curse 0x4A (0.71) `[?]` |
| 0x34 | 00a4:0274 | 7 | like Curse 0x4A (0.71) `[?]` |
| 0x35 | 00a4:0274 | 7 | like Curse 0x4A (0.71) `[?]` |
| 0x36 | 00a4:1678 | 12,20 | **ported** |
| 0x37 | 00a4:16b3 | – | empty |
| 0x38 | 00a4:16bc | 8,19 | like Curse 0x48 (0.63) `[?]` |
| 0x39 | 00a4:1708 | 6 | like Curse 0x3F (0.84) `[?]` |
| 0x3A | 00a4:1762 | 14 | like Curse 0x53 (0.72) `[?]` |
| 0x3B | 00a4:1927 | – | empty |
| 0x3C | 00a4:1930 | 5 | like Curse 0x77 (0.78) `[?]` |
| 0x3D | 00a4:1974 | 6,12 | **ported** |
| 0x3E | 00a4:19d7 | – | like Curse 0x3E (0.71) `[?]` |
| 0x3F | 00a4:1a2c | 6,9 | like Curse 0x3F (0.84) `[?]` |
| 0x40 | 00a4:1b49 | 3 | like Curse 0x6D (0.70) `[?]` |
| 0x41 | 00a4:1b79 | 2,3 | like Curse 0x7A (0.71) `[?]` |
| 0x42 | 00a4:1c26 | 4 | `[?]` |
| 0x43 | 00a4:2094 | 14 | like Curse 0x83 (0.68) `[?]` |
| 0x44 | 00a4:21bc | – | like Curse 0x44 (0.81) `[?]` |
| 0x45 | 00a4:2284 | 1,15 | like Curse 0x19 (0.77) `[?]` |
| 0x46 | 00a4:22e4 | 14 | like Curse 0x7E (0.70) `[?]` |
| 0x47 | 00a4:240f | 11 | like Curse 0x21 (0.64) `[?]` |
| 0x48 | 00a4:243b | – | empty |
| 0x49 | 00a4:2444 | 6 | like Curse 0x87 (0.79) `[?]` |
| 0x4A | 00a4:2465 | 11,22 | `[?]` |
| 0x4B | 00a4:2497 | 4,10 | like Curse 0x4B (0.62) `[?]` |
| 0x4C | 00a4:24f7 | 9 | empty |
| 0x4D | 00a4:250d | 15 | like Curse 0x4D (0.80) `[?]` |
| 0x4E | 00a4:2674 | 12 | **ported** |
| 0x4F | 00a4:2689 | 6,9 | `[?]` |
| 0x50 | 00a4:278c | 14 | like Curse 0x83 (0.67) `[?]` |
| 0x51 | 00a4:28bc | 14 | like Curse 0x56 (0.67) `[?]` |
| 0x52 | 00a4:2a36 | 8 | like Curse 0x39 (0.47) `[?]` |
| 0x53 | 0113:61ae | 14 | `[?]` |
| 0x54 | 00a4:38ff | – | empty |
| 0x55 | 00a4:38ff | – | empty |
| 0x56 | 00a4:2b56 | 2,3 | like Curse 0x6D (0.70) `[?]` |
| 0x57 | 00a4:38ff | – | empty |
| 0x58 | 00a4:2b73 | 2,3 | like Curse 0x87 (0.62) `[?]` |
| 0x59 | 00a4:2b94 | 8,15 | like Curse 0x59 (0.93) `[?]` |
| 0x5A | 00a4:2be7 | 5 | like Curse 0x5E (0.86) `[?]` |
| 0x5B | 00a4:2c4e | – | like Curse 0x5B (0.74) `[?]` |
| 0x5C | 00a4:2eb6 | 9 | like Curse 0x6D (0.80) `[?]` |
| 0x5D | 00a4:2ece | 6 | like Curse 0x87 (0.86) `[?]` |
| 0x5E | 00a4:2eef | 12 | **ported** |
| 0x5F | 00a4:2f77 | 9 | like Curse 0x7C (0.91) `[?]` |
| 0x60 | 00a4:2fa5 | 9 | like Curse 0x6C (0.86) `[?]` |
| 0x61 | 00a4:2fc4 | – | like Curse 0x61 (0.96) `[?]` |
| 0x62 | 00a4:3045 | 6 | like Curse 0x87 (0.86) `[?]` |
| 0x63 | 00a4:3066 | 9 | like Curse 0x6F (0.88) `[?]` |
| 0x64 | 00a4:30b1 | 19 | `[?]` |
| 0x65 | 00a4:38ff | – | empty |
| 0x66 | 00a4:38ff | – | empty |
| 0x67 | 00a4:3553 | 5 | like Curse 0x77 (0.89) `[?]` |
| 0x68 | 0113:61ae | 14 | `[?]` |
| 0x69 | 00a4:35b2 | 4 | `[?]` |
| 0x6A | 00a4:3619 | 15 | like Curse 0x4A (0.71) `[?]` |
| 0x6B | 00a4:3637 | 14 | like Curse 0x89 (0.80) `[?]` |
| 0x6C | 00a4:3757 | 8 | like Curse 0x8A (0.74) `[?]` |
| 0x6D | 00a4:38ff | – | empty |
| 0x6E | 00a4:3784 | – | like Curse 0x8D (0.78) `[?]` |
| 0x6F | 00a4:37d5 | – | like Curse 0x8E (0.86) `[?]` |
| 0x70 | 00a4:3826 | 5 | like Curse 0x8F (0.90) `[?]` |
| 0x71 | 00a4:38bd | – | like Curse 0x15 (0.63) `[?]` |
| 0x78 | 00a4:3908 | – | like Curse 0x93 (0.68) `[?]` |

## 7. Doors and camp (read s155, lane Q)

**Doors** (unit `tpov_00d6`; Curse's `tpov_0099`, `cotab-ecl.md` §7 "Doors"). Every routine pairs with Curse's,
instruction for instruction once SotSB's cells and record offsets stand in for Curse's (checked by listing diffs):
the face set `:010e` (Curse `:0148`), the class test `:023d` (`:0275`; the old-class test is `tpov_0164:0d6b`:
human is race **6**, the first non-zero of six levels else the seventh, against 0xEF), Bash `:02b7` (`:02f3`, with
the Strength 19–25 rolls; the dice `tpov_0145:11c6`), Pick `:0576` (`:05b6`; open locks 0xF4, status 0x1A6), the
slot search `:063f` (`:0683`, **75** slots), the spell test `:0682` (`:06c6`, spell 31), Knock `:06d6` (`:0720`,
identical), the move `:07c9` (`:0813`, Delay(50); clock `tpov_010c:033b`), the menu `:0c3b` (`:0b80`; flags
DS:8DC2–8DC4 = Curse DS:75A2–75A4), and `:0000` (Curse's empty `:003c`): it jumps straight to its epilogue, so the
PoR seal routine compiled after it never runs. The only instruction changes: the final facing step uses `idiv` where
Curse has `div` (same result on 0..7). The face test `tpov_017e:0568` is Curse's `tpov_0116:0573` with the running
script DS:A4C2 tested for **0 and 80** (Curse 0 and 10; `SotsbImporter.NoWrapScripts`). Engine: the profile's
`EclAreaLoopRules.Doors` = `DoorRuleSet.Cotab`; `DoorMember.FromRecord` takes SotSB's old-class rule by layout.
Checked under emulation: `tools/scripts/sotsb_door_oracle.py` (Curse's oracle with SotSB's addresses), 1,200 cases
in `sotsb/program-v1.30/door.json`, all matched by `SotsbDoorProgramTests`.

**Camp menu** `tpov_00e1:30df` (Curse `tpov_009d:242b`): the same choices (Save, View, Magic, Rest, Fix, Alter,
Exit; a member key re-selects the character), DS:67E7 := 2 while it runs, the same display steps. Differences:
- **Save** counts: the save word $4C3C + 1; above 29 the program asks its copy-protection question
  (`tpov_00e1:039d`: three tries at a word from the table DS:05F2 + 5·(1d20); a wrong answer halts) and sets $4C3C
  back to 0; then the writer `tpov_00f8:2fab` and the quit question. Engine: `PorGame.CampSaveSotsb` (the count;
  the question is left out like PoR's code wheel and Curse's PROTECT); the writer's other callers (the start menu,
  `tpov_0044:0042`) do not count.
- Magic, Rest and Alter set DS:8A61 := 1 (Curse sets DS:72AE for View, Magic, Rest, Alter); DS:8A61 is put back after
  each choice; View clears DS:8A88, which every pass of the loop sets `[?]` (display flags).
- **Alter** `tpov_00e1:2054`: Order, Drop, Speed, Icon, Level, Exit (no Pics or Animation choice); it first sets
  DS:67EB and DS:67ED to 1 (`sotsb-save.md` §4). Level is the difficulty menu `tpov_00e1:1db0`
  (`sotsb-difficulty.md`); Icon runs `tpov_00ef:3dfc` with DS:7420 = 2 for the call.
- Not read `[?]`: the sub-screens (`:1757` Magic, `:0ce7` Rest, `:2f86` Fix, `tpov_0100:0d0f` View) and their
  differences from Curse's.
