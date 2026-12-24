# Secret of the Silver Blades (DOS v1.30): the 439-byte record, the party opcodes and the area loop

Status: **read and ported**; the layout completed s154 from the Curse import (step 2 of the roadmap, recipe G6 for SotSB). Read with retrore on the `sotsb13` project
(`~/snap/ghidra/common/sotsb13/`); the party handlers are confirmed under unicorn. Offsets: "OVR 0xNNNN" is a SotSB
v1.30 `GAME.OVR` file offset, `tpov_NNNN:oooo` the project's unit address (`bin/sotsbaddr` converts), "DS:NNNN" the
data segment (paragraph 0x0DE2). Ghidra lists a routine's parameters in the reverse of Turbo Pascal's push order;
the calls below give them in Ghidra's order. Anything undecoded is `[?]`. The survey is `survey-sotsb.md`; Curse's
twins are in `cotab-ecl.md` section 5a and section 7.

## 1. The record layout

`CreatureLayout.Sotsb` and `PorRecordFields.SotsbCreature` place every field a read routine pins; the bytes no
routine places stay raw only and absent from the layout (they throw in the engine; not play: no routine read uses them, G9 s160). The pattern is Curse's
(`cotab-character-format.md`) moved down and up in places.

**The key routine (s154): SotSB's import of a Curse character, `tpov_00f8:13c3`** (Ghidra splits
its tail off as `FUN_3e98_1680`, the same code; its caller is not resolved by the analysis (a survey note); `tpov_013c:19e0` has a call to `:1680`). It zero-fills the 439-byte record (`0000:73b4`), trims
the name, then copies Curse's 422-byte record field by field, which pins most of the layout below by Curse's
meaning. It renumbers the race (Curse 1→3, 2→1, 3→4, 4→2, 5→5, 7→6, 6 or 0→7: `race` holds SotSB's own numbering),
copies the known spells by id (Curse 0x78 + i → 0x70 + i for i = 1..100, only the ids 1–35, 37–55, 57–62, 64–89,
91–95, 97 and 99; the rest 0), copies five of each spell-slot row, and caps the permanent Str by the race / gender
table DS:4D9F (`[race·16 + gender]`). It does **not** copy: the memorised spells, the camp hours (Curse 0x72), the
undead-turn row (0xE9), the effect pointer, money, the creature type (0x11A), the icon slot (0x143), the type flags
(0x14B), the item count and pointer, the encumbrance, the cure-disease count and script flags (0x191–0x194), the
autocombat byte. So those fields' SotSB places stay where another routine pins them, or raw (not play: no read routine uses them).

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
  magic-user rows by index. **0x13E–0x146** (read s156, a displacement scan of every overlay unit plus the readers):
  no routine names any of them by constant; they are reached only as the druid row 0x138 + level and the magic-user
  row 0x146 + level. The known-spell pass `tpov_0164:0000` (`:0266` / `:0284`) reads 0x138 + level for a druid spell
  and 0x146 + level for a magic-user spell: spell 0x6C (druid, level 9) reads **0x141** and spell 0x6D (magic-user,
  level 0) reads **0x146**; no routine writes 0x13E–0x146, so those two spells become known only from a record that
  already holds a non-zero byte there, and the other seven bytes are unused.
- 0x15D and 0x15E are **creature-type flag bytes** read by effect handlers: `tpov_00a4:0394` (effect 4) the current
  character's 0x15D bit 0 → attack − 7; `tpov_00a4:03d6` (effect 7) the other creature's 0x15E bit 2 → attack + 1;
  0x15D bit 7 (`:0a38`), bit 2 (`:159e`), bit 5 (`:15c3`), & 0x45 (`:2284`); 0x15E bit 2 also `:24be`, bit 3 the
  cloud squares `tpov_0145:0cdf`; more reads in `tpov_0113` (section 6). Not placed as `CreatureTypeFlags` (Curse's one
  byte's bits differ): the SotSB handlers read them raw (`EffectHandlers.SotsbTypeFlags`). **0x15F**: no routine
  reads or writes it by any segment (s156 scan): unused, kept only by the record's load and save.
- 0x1A5 is the **magic resistance** (percent): read by `tpov_0145:01e1` (section 6, ported s156); no instruction writes it,
  so only the record loads set it (`MON1CHA` blocks).
- **0xF2**: the base of the thief-skill rows: `tpov_0164:0ac6` writes 0xF2 + i, i = 1..8 (= `ThiefSkills` 0xF3–0xFA;
  DS:4CAD by class, DS:4D3D by race, DS:4D48 by Dexterity for i < 6) and ECL reads 0xF2 + index (`tpov_007d:089b`,
  `tpov_0050:16f7`). The byte 0xF2 itself is written by no routine (only the record loads set it, as monster data);
  it is read by LOADMON (`tpov_0050:050e`: non-zero → DS:A4D5 + 1, a count of such monsters) and by the cloud squares
  (`tpov_0145:0c9d`, `EffectHandlers.SotsbTerrainSkip`): a monster flag whose name is not read.
- **0xD5–0xE5**: the known-spell bytes of spells 0x65–0x75 (0x70 + id; the known-spell pass sets ids 1..0x75):
  `SpellsKnown` is 0x76 bytes from 0x70 (s156).
- **0x69**: the **spell preparation hours** (Curse's 0x72, `SpellPrepHours`, s156): the camp's memorise
  `tpov_00e1:0023` sets it (hours by the spell levels studied: 4 or 6 among its cases) and returns the study minutes; `tpov_00e1:05c9`
  clears it with the memorised list; the clock's hour step `tpov_010c:0c3f` counts it down for each party member
  (DS:7D3C list) and at 0 learns the pending spells (`tpov_010c:095e` / `:089c`); `tpov_010c:0b8e` learns them when
  both DS:8DA9 + i and 0x69 are 0. The record round-trips byte for byte through the fields plus the raw copy: all 70
`MON1CHA` blocks and `CHRDATA1–6.SAV` (`SotsbImporterTests`).

So 0x1A7 (ADD EP's test in the survey) is the **in-play** byte.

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
  - 0x72: found = some member's race 0x6B is v2; min 0xFF, max 0, **the average is never set: stack residue**
    (the engine leaves that destination as it is, with a diagnostic). The scripts use `CHKPARTY [$7C72], 3` (race 3 in
    the party) 6 times. In five the residue lands in a cell that min and max also get (so the engine leaves max, 0,
    there), in one ($7F7C, ECL2 block 64) in a cell of its own. Each use is followed by a COMPARE of the found cell
    only; checked s160: every later use of the residue cell ($7F79 in blocks 49–51, $7F7A in 96, $7F7C in 64) stores into
    it before any read (RANDOM, AND, MUL, GETTABLE), so the residue is never read: not play.
  - 0xC9–0xD0, the level pairs (class index 5, 0, 6, 2, ·, ·, 3, 4: the same pairs as the view): per member the
    level 0x111 + i, or the old level 0x118 + i when it is higher and f holds (signed). Only levels ≥ v2 (signed) count
    for min and max; the sum takes every member. **min starts at 0xFF, read as −1 by the signed compare, so it never
    moves for a level ≥ 0** (confirmed under emulation). The scripts read only max (`CHKPARTY [$7CD0], 0`, the ranger
    level, blocks 80 and 82). 0xCD / 0xCE index the record with an unset local (stack residue): the engine writes nothing; not play, the
    shipped scripts use only the selectors $7C72, $7CA7 and $7CD0 (s160).
  - Empty list: the average divides by zero (a fault in the engine).
- **PSURPRISE** (`:18fc`, OVR 0x2507): 1 when a member's class 0x6C is 4 or 10, then 0 into the second destination.
- **ROB** (`:23d1`, OVR 0x2FDC): v1, v2, v3 in order (Curse's operands). r = (100 − v2) / 100 as a Real; v1 = 0 the
  current record DS:7D38 (the $7C00 view's; none current: the routines run on a nil pointer, machine bytes, the engine
  robs nothing; read s157), else every member (the list DS:7D3C): `tpov_007d:1d49` sets each money word to Trunc(w × r) (`EclPartyRules.RobMoney`,
  matched), then `tpov_007d:1e78` drops items (list 0x161, next +0x2A) with PoR's weight rule and chance v3. **A
  readied item (+0x34 ≠ 0) goes through the unready routine `tpov_0100:1c0f` before `tpov_0151:151b` removes it**
  (the engine: `EclVm.SotsbReady` with the item handler `EclVm.SotsbItemHandler`, s157; the oracle traps both).
  `tpov_0100:1c0f` takes the item only and works on DS:7D38 (`:1c29`: the hands 0x199, the handler's creature);
  `:1e78` does not set DS:7D38, so a whole-party ROB (v1 ≠ 0) unreadies every member's item on the current character's
  record (read s157). **Original bug, fixed**: the engine unreadies on the robbed member (original-bugs.md).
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
    class-12 handlers are ported (section 6).
  - The hit `tpov_007d:210d`: nothing for status 6 **or 7**; the text ("dies" when HP + 10 < the damage, a word);
    `tpov_0151:2953`: PoR's status rule (over ≥ 10, or HP left 0 with status 1 → 6; over > 0 → 5; HP left 0 → 4;
    a status outside {0, 1} (the set at `tpov_0151:2933`) takes the creature out of play with HP 0), plus in combat
    (DS:67E7 = 5) the combat record's bytes (not modelled and not play: no script runs inside a fight).
  - End: DS:67F5 = 1 when no member has 0x1A7 set, else 0. When set, the window clears, the party's death
    text (2, 2) and a 3,000 ms wait; always the press-enter line; the current character restored. DS:67F5 is SotSB's
    **leave-area flag** (section 4): the engine sets `EclVm.LeaveArea`.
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
`tpov_0164:0366` when 0xFF ≥ 0x80 (the class recalculation, sotsb-save.md section 2b). Then v2: the current record's 0xFF =
(v2 div 2) OR 0x80, `tpov_0151:2141` (the stat recalculation, section 2b) and the party list redraw `tpov_0151:07c4`. No
hostile byte write. The engine runs Curse's ADDNPC code (`DoAddNpcCotab`) for both: the same steps; the two
recalculations are `EclVm.SotsbClassRecalc` / `SotsbStatRecalc`, set from a game folder's program
(`SotsbRecalc.Attach`, s155). The host loads with SotSB's loader since s156 (`SotsbNpcLoader`, `EncounterHost.MonsterLoader`: LOADMON and ADDNPC;
the hooks still skip a record that is not 439 bytes, with a diagnostic).

**The recalculations' order** (re-read s155, lane Q; the routines themselves are another lane's): the loader
`tpov_00f8:22e6` runs neither (its callees are file, string and memory routines only). The join runs
`tpov_0164:0366` on the new record when the 0xFF **it was loaded with** is ≥ 0x80 (before ADDNPC's morale write),
then ADDNPC writes the morale and runs `tpov_0151:2141` on the current record (DS:7D38), then the redraw. With
$7F3E ≥ 8 `:25c3` adds nothing and ADDNPC still writes the morale into, and recalculates, the current member. The
engine takes the same order through the hooks `EclVm.SotsbClassRecalc` / `SotsbStatRecalc`
(`SotsbVmTests.Addnpc_runs_the_class_recalc_in_the_join_then_the_stat_recalc_after_the_morale`). The icon call
`tpov_0195:01cf(slot, id, "CPIC")` (with the demo remap 0x32 / 0x33 / 0x34 → 0x4D / 0x4C / 0x42) is
`IEclHost.LoadNpcIcon` (`EclVm` ADDNPC); checked on DOSBox-X s157 (lane C, section 9 "The demo's NPC icons").

## 4. The area loop (`tpov_0050:3db9`, OVR 0x49C4) and the script switch (`:3c5c`, OVR 0x4867)

Read whole: **Curse's area loop** (`cotab-ecl.md` section 7) with SotSB's cells and three changes.

- Entry: **DS:67F5 = `tpov_0050:3d56`**: 1 when the demo flag DS:67E9 is clear and no member has 0x1A7 set (an empty
  list too), else 0. DS:67E7 (game mode) = 4, then 3 when $4BE6 = 0.
- **Every store to DS:67E7** (game mode; retrore xrefs, s157): the start-up `tpov_00a1:0027` and the new game
  `tpov_00a1:07c2` 4; the loader `tpov_00f8:2813` 0 (the old mode to DS:67E8); this entry 4, then 3 with $4BE6 = 0;
  the VM's write of a changed $4BE6 (`tpov_007d:0ec7`) 4 (DS:67E8 = the old mode); the fight start `tpov_0097:1564`
  and the fight loop `tpov_0089:011d` 5; the after-combat summary `tpov_0072:17b8` 6; the shop `tpov_0079:0804` and
  the temple `tpov_006c:0c89` 1; the vault `tpov_0066:0060` 8; the camp `tpov_00e1:30df` 2 and back to its entry
  value; the start menu `tpov_00ef:01a1` 0 and back; COMBAT's end `tpov_0050:1a60` 3 with $4BE6 = 0, else 4. None of
  the 1 / 5 / 6 / 8 writers puts the mode back: COMBAT's end does, so the command read (keys only in mode 4) comes
  back after a fight, the loot, the shop, the temple and the vault. Pinned after save A's opening (loot Exit, No):
  `SotsbCommandLineTests` (mode 6 without the end's store, the reported "no command line"; s157 Xvfb: Exit / No,
  Exit / Yes / Exit / No, Take items, View all end at the command line taking keys). **Each store read (s173,
  sotsb13)**: `tpov_00a1:05f2` / `:09a9` 4; `tpov_00f8:2dda` 0; `tpov_0050:3df6` 4, `:3e5d` 3; `tpov_007d:0f0e` 4;
  `tpov_0097:16d6` and `tpov_0089:0123` 5; `tpov_0072:17d9` 6; `tpov_0079:080b` and `tpov_006c:0c8f` 1;
  `tpov_0066:0067` 8; `tpov_00e1:30ec` 2, `:3302` back; `tpov_00ef:01b3` 0, `:05c7` back; `tpov_0050:1d18` 3,
  `:1d1f` 4. The 1 / 5 / 6 / 8 screens are called only from COMBAT (`tpov_0050:1ac5`, `:1b00`, `:1b85`, `:1bf2`,
  `:1ca1`, `:1c8c`; the fight start from the fight loop `tpov_0089:0135`), so no VM read sees those values: the VM-side
  tests (`tpov_0050:0969`, `:0e72`, `:3ce4`, `:3cf9`, `:3ef7`, `tpov_007d:05d0`, `:060b`, the command read
  `tpov_00d6:08d5`, `:0c46`) compare 3 and 4 only, and scripts cannot address the cell. The screens' own reads (Sell /
  Id in mode 1, the pool in 1 / 6 / 8, Deposit in 8, the fight's 5, the camp's 2) are the screens' tests: Core takes
  them from the screen's context, not the cell (`EclMemory.GameMode`). Nothing more to mirror.
- **The command line's input check (s157, Client on Xvfb, save A from the start menu's Load and Begin, then the
  opening):** keyboard Up steps, Down turns around, Left / Right turn, Home / End move the lit member; the virtual pad's
  d-pad the same, RT / LT the member, RB Look, LB the camp (its LB / RB pick WHO), B back; the mouse: a click on a name
  picks it, on the view's left third turns, on its top steps, on a word (VIEW) runs it. Keyboard part pinned in
  `SotsbCommandLineTests`.
- **AREA (s157, DOSBox-X and the Client on Xvfb, save A after the opening at 3,3 S, $4BFB = 0, $4CFD = 255):** A
  shows the area map in the view window, a second A the view again; Return on the lit AREA does the same (the menu
  routine `tpov_016b:03c9` answers Return with the lit word's letter, as Curse's). The map's pixels equal DOSBox-X's
  (0 differing in the view window at 320 × 200). Fixed: the Client's A already toggled the map, but Return / the pad's
  A on the lit word ran nothing on SotSB (`ExploreScreen.LitCommand`, Curse only before). Seen on DOSBox-X besides: on
  the program's "Move Area …" line the arrows do not walk (Left / Right move the lit word, a turn did not happen with
  the map shown or not; Up with the map shown picked the previous member); the Client keeps the one FRUA scheme (decided s156). Pinned:
  `SotsbCommandLineTests.Area_and_return_on_the_lit_area_show_the_map`.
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
  the limit** (Curse keeps counting), and sets DS:7D44 = 1 (read by the fight end's ageing test `tpov_0089:0387`,
  `SotsbAging`). Then `tpov_010c:0000(unit, count)`, the effect
  timeout (read s157): PoR's 0x23DCC (camp = DS:67E7 = 2; flags DS:5CB4, 0x48 bytes; minutes = count × the limits
  DS:4BFE = 10, 10, 6, 24, 30, 12, 100 below the unit; steps of 10; the list walked to the record last at the step's
  start) except that after a removal it goes on at the next record saved before it, never back at the head
  (`CampTime.TimeOutEffects` on SotSB).
- The removal `tpov_00ef:38a4(p1, p2)` (Ghidra's order): p1 ≠ 0 frees the icon slot first (`tpov_0195:014e` on 0x155);
  the head goes with the next member current, another member with its predecessor current; p2 = 0 counts $7F3E down;
  a null current becomes the head. LOADCHAR and DUMP pass (p1 = 1, p2 = 0) in this order.

Engine: `EclProfiles.Sotsb13.AreaLoop` (the rules above), `EclVm.RunAreaEntry`, the command loop of `EclVm.AreaLoop.cs`
and `GameClock` with the profile's year limit and wrap.

The step's door routines and the face test are Curse's on SotSB's cells, and the camp menu is read (section 7, s155).
The effect timeout `tpov_010c:0000` was read s157 (above, and `sotsb-spells.md` section 15).

### 4a. The view redraw (`tpov_0174:0034`) and the command read (`tpov_00d6:08c3`), read s127

Both decompiled whole (project `sotsb13`); Curse's counterparts are `tpov_010d:00ba` and `tpov_0099:08df`
(`cotab-ecl.md` section 7). Cells: globals DS:67C6 (word offset 2 × (cell − $4B00)), view DS:67CA.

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
  clear. Curse tests $4BE6 alone. Ported s156 (`EclAreaLoopRules.SecondViewFlag`, `SotsbViewRedrawTests`); $4C38's
  writers are the scripts' (a VM cell), its meaning beyond "draw the 3D view" a name only (sotsb-g9-gate.md:175-177).
- The area map is switched off unless **$4CFD = 255** (Curse: only by $4BFB). Engine: `EclAreaLoopRules.AreaMapOnCell`
  in `AreaLoop.Redraw` (s157, read, not confirmed on DOSBox-X: save A's area holds 255); A itself tests only $4BFB.
- The backdrop: one colour routine `tpov_0174:0000` on DS:8F4D and the constants 3, 3 (Curse: three nested
  routines on DS:7603 / 7602); the sky table is at DS:0AA8 (Curse DS:0A8A), still with no bound. Read s173
  (sotsb13): `tpov_0174:0000` maps the colour byte (8 or 0x41 → 0, else 15) for the CGA branch only (its one caller,
  `tpov_0174:00b8`, runs while DS:6816 = 0); the EGA backdrop is `tpov_017e:017b` (sotsb-view3d.md section 5). The
  Client has no CGA mode: not play.
- The same: nothing at all while the leave flag DS:67F5 is set, no view-mode byte in the 3D test
  (`EclAreaLoopRules.RedrawSkippedOnLeaveArea`, `ViewModeDraws3D = false`, set s127).

**The command read `tpov_00d6:08c3`**: $7EC9 (view 0x592) = 0; the loop below only with DS:67E7 = 4, where the key
byte and the done flag start at 0; then, as Curse's `:0b35`, the text window (1, 17)–(38, 22) is cleared when
DS:A4CA = 0 (`root:1ee9`) and DS:A4CA = 1; the key byte is returned. Outside mode 4 the byte is the uninitialised
local, as in Curse (taken as not E: `cotab-ecl.md` section 7; `EclAreaLoopRules.CommandLineGameMode` = 4, set s127).

The loop has **two menus**, switched by DS:A4D4 (cleared by the area loop before its first read):

- DS:A4D4 = 0, the command line **"Move Area Cast View Encamp Search Look"** (`tpov_016b:03c9(&ext, 0, 1, 15, 10,
  13, words, "")`, Curse's menu call; DS:8A88 = 1 before it, DS:8A61 saved before the branches and restored after):
  - **M**: `tpov_016b:0d08` (`root:5712(0x28, 0, 0x18, 0)`, row 24 cleared) and DS:A4D4 = 1.
  - A: with $4BFB = 0 the map flag DS:89D6 toggles and the view is drawn (`tpov_017e:0815`); else a string test
    (`root:dc9e`, Turbo Pascal's ParamStr, compared with the developer's word at DS:A5E6) lets the map through: a
    debug mode, not play (sotsb-g9-gate.md:171-174); failing it, "Not Here" (`root:5f9d(0, 14, …)`) and the position line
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
($4BFB) follow this reading (s127). Not built **by decision** (user, s156: "Do whatever the last Gold Box game
does"): the two-menu command line; the Client drops MOVE and walks on the arrows as FRUA, PoR and Curse
(`ExploreScreen.ExploreLine`, section 4a). The $4C38 test is ported (`EclAreaLoopRules.SecondViewFlag`, s156) and
the string test of A is the developer's word (sotsb-g9-gate.md:171-174, not play). `AreaMapOnCell` ($4CFD) follows
it since s157.

## 5. Opcodes 0x1F and 0x3C at run time

The run loop `tpov_0050:3bf2` (OVR 0x47FD) fetches the opcode byte and calls the dispatcher `tpov_0050:3980` (OVR 0x458B) while
the stop flag DS:59B4 and DS:67F5 are clear. The dispatcher has no case for 0x1F or anything above 0x41, and 0x3C's
handler `tpov_0050:363d` is an empty frame (push bp / mov bp, sp / pop bp / retf). Neither moves the PC or sets a flag,
so **the run loop fetches the same byte forever: the program hangs**. The engine's policy `UnhandledOpcode = Hang`
reproduces it (0x3C has no row in the profile); no SotSB script uses either.

## Open `[?]`

- The party, fight, camp and effect items of this list were sorted at the G9 gate (s160, `sotsb-g9-gate.md` Part A):
  each settled, or not play with its reason. Left as names only: 0xF2's monster flag. 0x15D / 0x15E's bits are named
  since s169 by the creatures carrying them and the Rule Book (`info-panels.md`, the SotSB effect labels).
- section 4a: $4C38 (the redraw's second 3D test), A's string test against DS:A5E6, the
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
- **Who sets it**: scripts with SAVE (SURPRISE writes the lost constant $02CB, section survey-sotsb 10.4). SAVE 1 or 2 -> $7ECB
  stands in ECL1 blocks 16 and 32, ECL2 64 and 68, ECL3 80, 97, 98 (and more; SAVE 0 in ECL2 49, 50, 52, ECL3 80, 81,
  82). The engine needs no SotSB-specific cell: `FightRules.SurpriseCell` through `EncounterHost.ReadCell` /
  `WriteCell` already lands on $7ECB for the 0x7C00 profile (test
  `SotsbVmTests.A_script_store_to_7ECB_is_the_surprise_cell_the_round_start_reads_and_the_loop_clears`).
- **Fields and initiative (s132, lane E)**: `CreatureLayout.Sotsb` now has the fight fields the round start, the damage
  `tpov_00c9:014c` and the attacks `:11dd` read (section 1). The initiative step is `FightRules.Initiative` (split out of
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
    The steps write record 0x1B6 and run in byte arithmetic. Order of the effects: 0x27 ×2 (Haste), 0x2A ÷2 (Slow), 0x4A ×2
    (a movement effect; the spell names change nothing in the formula). `:25ea`'s other callers (`tpov_007d:2056`, `tpov_0090:12ac`, `tpov_00c9:0d3b`, `:2ae2`,
    `tpov_0100:078e`) are not ported: SotSB's moves and AI come with the G6 fight; `tpov_0151:2141` (the stat
    recalculation, 0x1B6 = the return / 2) is (sotsb-save.md section 2b).
- **The square scan** `tpov_018b:0c80` (OVR 0x42450; read and ported s154, lane F): Curse's probe `tpov_0121:0d04`
  (cotab-fight.md "The probe", `CombatMap.ProbeCotab`) with SotSB's square types; in the engine
  `CombatMap.ScanSotsb(c, dir, ref slot, ref terrain, ref stinking, ref cloudkill)` and, for the round start,
  `CombatMap.CastBlockedSotsb`, which `BeginRoundSotsb(…, CombatMap map)` calls (the overload with `bool castBlocked`
  stays for a caller that has the answer). Pascal signature (creature, dir, var slot, var terrain, var stinking,
  var cloudkill):
  - Out bytes first: slot 0, terrain 23, stinking 0, cloudkill 0; the best cost starts at 1.
  - The creature's slot through `tpov_018b:0c28` (the pointers DS:8571 + 4k, a repeat loop up to the count DS:7EE2,
    PoR's 0x31399); 0 when it has none. Its x, y and icon size from DS:7EDF / 7EE0 / 7EE2 + 4 × slot: for slot 0 the
    size byte **is the count** DS:7EE2 (the engine's PoR / Curse probes read their own slot-0 size instead: those games' rule).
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
  - **The terrain check run whole (s161)**: `sotsb_round_oracle.py --terrain` (1000 cases, private fixture
    `round-terrain.json`) runs `tpov_0145:0c52` on a real map (the scan, the effect searches, the slot's x / y and the
    cloud's caster `tpov_0145:0b15` on the stinking list DS:8D91 as they are; the save, the effects, the handler, the
    line and the death trapped and logged): icons of 1-4 cells over 0x1D / 0x1B / 0x1A / plain squares, flag 0 / 1,
    +0xF2, +0x15E bit 3, effects 0x1F / 0x63 / 0x1E, +0xEE around 4-7 and signed, a creature out of play.
    `SotsbMovesProgramTests.The_terrain_check_matches_tpov_0145_0c52`: every case equal (the logged calls with their
    arguments and the current creature, the effect list, RandSeed). 0x1A does nothing here (only 0x1D and 0x1B flag).
    The caster search `:0b15` reads its cells from DS:34A0 + i (2, 3, 4, 8) against the clouds' own DS:349F + i
    (8, 2, 3, 4): Curse's off-by-one pairing again, fixed as Curse's (original-bugs.md "Curse's cloud caster"; the
    test runs it as the program with `CotabCloudSearchAsOriginal`). Not found: the head of the creature list DS:7D3C.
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
    and the program reads the DS data after the icon cells, which the engine's 64-byte table does not hold): not play, a degenerate placement (a creature with no slot is not
    on the map).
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
    segment rebuilt from the rules files reads 0 past the icon cells (not play: no arena terrain above 0x1E is known).
  - No wilderness map and no wilderness classes: Curse's DS:0354 has no copy (SotSB's bytes there are text) and the
    outdoor arena builder `tpov_0097:0939` is empty (Curse's `tpov_005d:0991`–`:0e4a` are not in SotSB; the unit holds
    18 routines to Curse's 25). `tpov_0097:094b` picks the 3D builder `:0875` (Curse's `:08cd` with its DS cells moved)
    when the area word 0x1CC ($4BE6) is set, else the empty one: an outdoor SotSB fight builds no arena; the engine
    then leaves the arena as reset (unreachable: no outdoor fight, section 4c; the program keeps what GetMem gave, header bytes
    4–6 set); the placement then
    runs on that arena as it is (not exercised).
  - The dungeon arena's square features `tpov_0097:0084` are Curse's `tpov_005d:00d3` (code generation only): on a
    marked room square a 0x1A centre and 0x1B neighbours (`ArenaBuilder.BuildDungeonCotab`). In SotSB 0x1B is the type
    the scan and the terrain check treat as a Cloudkill square, so those feature cells act as Cloudkill squares
    (death at the highest level 0–4, saves at 5 and 6), and 0x1A is the type of the third cloud list (below). Read
    from the bytes only; nothing ran it. Ported as the program builds it (whether intended is not a play question:
    the bytes are the program's).
  - The placement routine `tpov_0097:0c60` is Curse's `:1380` with the offsets moved, signed multiply / divide for
    unsigned (no change for the values read) and without Curse's two tests of the game mode DS:4FD3 = 3, which never
    hold in a fight (Curse sets 5 first: FightPlacement's note). The fight start `tpov_0097:10dc` (Curse's `:17fe`) is
    longer: a slot limit 0x48 (Curse 0xFF) and a count of the monster side over the list DS:7D3C (+0x1A8, link +0x19D);
    both, and `:1564` (Curse's `:1c3b`, 78 bytes longer), were read whole s156 and run under
    `sotsb_fightstart_oracle.py` (section 4c).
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
  `EffectHandlers.TerrainSotsb`, the scan with four out bytes; **not run against the program**: its callers' oracles trap it (read and ported, a G9 listed check); the cloud's
  caster made current as Curse's: `tpov_0145:0b14` is Curse's search by its bytes). In the engine: `EffectHandlers.LayCloud` (the cell loop, shared with Curse) with
  `CloudTerrains.Sotsb`, chosen when `EffectHandlers.Sotsb`. Checked: `tools/scripts/sotsb_cloud_oracle.py` (800
  cases, its own seed; private fixture `sotsb/program-v1.30/clouds.json`) runs both routines whole on made-up maps
  (arena, slots, bodies, clouds already on both lists near the aim, edges), the casting level, effect add, message,
  drawing, pause and terrain check trapped and logged; `SotsbCloudProgramTests` matches every node byte (kept terrain,
  clouded flag, number), every arena cell written, the effect's id, minutes and param, and the creatures checked in
  order.
  - **Removal and redraw** (read s155 in part, s156): the clouds end through handlers in `tpov_00a4` (Curse's
    `tpov_0064`; dispatched from `tpov_0050:3980`, e.g. `:1268`, `:2dd1`, which Ghidra splits badly). They give a
    clouded cell back its kept terrain, or with a body on it (DS:8692 + 7k) a body type (writes at `tpov_00a4:1225`, a
    4-cell list's handler, `:2ddd`, the 9-cell list's (read s156 in the disassembly: the same body search and the
    same status test), and `:33d5`, the third list's; `:1f18` is not a cloud's end but the swallow, below): **0x1C when the status of the handler's creature (the cloud's caster) is 7, else
    0x1E**. The body placement (`tpov_018b:0deb`, above) chose the type by the body's own status: an original bug
    (`original-bugs.md`), fixed: the last body listed on the square decides (`EffectHandlers.SotsbCloudBody`; test
    seam `SotsbCloudBodyAsProgram`). Then the node leaves its list and is freed and `tpov_00a4:00dd` draws **every**
    cloud of **all three** lists again: DS:8D95 as 0x1B, DS:8D91 as 0x1D and the third list DS:8D8D (one cell at +0x1A
    / +0x1B when +0x11 ≠ 0) as **0x1A** (ported: `EffectHandlers.SotsbClouds3`). Curse redraws only the list of the
    cloud that ended.
  - **The third list DS:8D8D** (read s156): built by `tpov_0113:5d90` (spell 0x73; Delayed Blast Fireball by its
    shape): the casting level (`tpov_0151:2e86(0x73)`), a delay asked in tenths of a round (`tpov_013c:02cc(10, …,
    50)`, (n + 5) ÷ 10 rounds); 0 → the fireball at once (`tpov_0113:1046`, level + level d6 through `tpov_0145:1211`, below); else a node (the
    caster, number = the caster's nodes already in the list, the aimed square), effect 0x64 for those rounds with
    param level + 16 × number (`tpov_0145:1235`), the node's +0x11 = 1 and the square typed 0x1A when its terrain is
    not 0 and its cost not 0xFF, the terrain kept (+8) from the square, or from another clouded node of the list on
    the same square (`:5e1b`–`:5e40`; read s157 with `:5f5d`–`:5fcd`, which copies every earlier node's +8, an
    original bug fixed: `sotsb-spells.md` section 11, run under the cast oracle's blast kinds). The handler of 0x64 `tpov_00a4:30b1` (in a
    fight, on removal) gives the square back (as above, the same caster-status test), redraws, then blasts: the
    creatures within 3 squares of it (`tpov_0186:08d1`, radius 3), a four-frame picture, and each one in the list takes level +
    level d6 (`tpov_0145:1211`) with a saving throw `tpov_0145:1137` (type 4) through `tpov_0145:1d84`. So Dispel Magic on the bead's
    square (0x1A) sets it off. Both ported s156 (`sotsb-spells.md` section 10–11).
- **Turn order (read s155, lane F)**: SotSB's fight loop `tpov_0089:011d` does not pick turns as Curse's
  (`tpov_0057:0100`, weighted 1d100 draws per pick). After the round starts (`tpov_00c9:0000` per creature in list
  order, DS:7D3C, link +0x19D) and the surprise cell cleared, `tpov_0089:0741` clears 72 slots (DS:8E2A − 4 + 4k) and
  inserts each creature of the list in order by its initiative (combat +3, signed): the search runs k = 1..0x40 and
  stops at the first slot holding a lower initiative (an empty slot counts −1) or an equal one when 1d2
  (`tpov_0145:11c6`) comes up 1; the creatures from there move down one slot up to 0x48 (one pushed past it is
  dropped); a search that does not stop puts the creature in slot 0x41. The turns `tpov_0089:089e` then run k = 1, 2, …
  to the first empty slot (DS:8F4A), then the end of round `:0f61`. After the fight `:0387` runs when DS:7D44 ≠ 0
  (read s157: `SotsbAging`). Ported: `FightRules.TurnOrderSotsb`; checked: `sotsb_round_oracle.py --order` (600 cases, 1–80 creatures,
  ties common; private fixture `sotsb/program-v1.30/round-order.json`), `SotsbRoundProgramTests.The_turn_order_matches_tpov_0089_0741`
  matches every slot and the generator after.
- **The turn loop (read s156, lane B)**: the round body of `tpov_0089:011d` runs `tpov_0089:089e` on slot DS:8F4A
  (from 1) and adds 1 until a slot is empty or past 0x48, **re-reading the slot array after every turn**. Two writers
  change it during a turn: the menu's quick keys (`tpov_0089:0a05`, scan codes 0x10 / 0x1E: every creature made quick
  through `:19c1`, initiative 0x14, DS:8F4A − 1, so the same slot runs again and its turn lowers 0x14 to 0x13), and
  Delay in the Done menu (`tpov_0089:1614`, key 0x44: initiative 1, the slots after the current one move up by one up
  to 0x48, the creature goes after them, DS:8F4A − 1, so the next creature plays now and this one again at the end).
  In the engine `Fight.TurnsSotsb` (a slot index over the order list; `Fight.Delay` moves the creature when
  `Fight.Sotsb`, a turn that leaves initiative 0x14 runs again). Unit tests `SotsbFightLoopTests`.
- **The turn `tpov_0089:089e`** (OVR 0xBC89): combat +0x0F, +0x12, +7 = 0; trigger 7 (`tpov_0145:0466`); with
  initiative (combat +3, signed) above 0: 0x14 → 0x13, current creature DS:7D38, the map flag DS:8E29 (1 for the
  party side, for a hostile one only when a cell is in view, `tpov_018b:06dd`; display), the view `tpov_018b:1307(1,
  2, c)`, the stat recalculation `tpov_0151:2141`, DS:8E28 = 1 and the panel `tpov_0151:0c8f`, trigger 0x0F, trigger
  0x15 when combat byte 0 (the spell being cast) is 0, then with initiative still above 0 the menu `tpov_0089:0a05`
  (+0x1A9 = 0) or the AI `tpov_0090:000f`; the cell redrawn (`tpov_018b:029d(y, x)` of `:0bb0` / `:0bd8`). Curse's
  turn `tpov_0057:0281` step for step; only the loop around it differs. Inside the menu: a creature out of play
  (+0x1A7 = 0) ends its actions (`tpov_0151:2dec`); one with a spell under way (combat byte 0 ≠ 0) does not get the
  menu: the spell completes (`tpov_0113:1403(&done, 1, 0, spell)`, byte 0 cleared first), then its actions end
  (`FightMenu`'s and the AI's begun-spell paths). How the creature gets a second turn in the round is the cast
  `tpov_00c9:2558` (read s160, the table below): it goes back into the turn order by its new initiative.
  `Fight.TurnSotsb`; checked: `sotsb_round_oracle.py --turn` (600 cases, its own seed; private fixture
  `sotsb/program-v1.30/round-turn.json`): every callee trapped and logged, the traps applying the case's writes
  (trigger 7 ending the turn or setting 0x14, trigger 0x0F changing the spell byte or the initiative, the
  recalculation changing the spell byte); `SotsbRoundTurnProgramTests.The_turn_matches_tpov_0089_089e` matches the
  order of every step, the combat record at the menu / AI call and the current creature.
- **The end of round `tpov_0089:0f61`** (OVR 0xC34C): the clock `tpov_010c:033b(1, 1)`, DS:8DC7 + 1, the enemy HP
  percentage `tpov_00c9:2a58` (DS:8E13, PoR's 0x15074 on +0x1A8 = 1, +0x1A7, HP +0x1B5, maximum +0x70), per creature in
  list order trigger 0x13 and the terrain check `tpov_0145:0c52(0, c)`, then a dying creature (+0x1A6 = 5) adds 1 to
  combat +0x0E and is dead (6) above 9; `tpov_0151:35cb(0)` (a party-side, not +0x13, dying creature) → a line; the
  team count `tpov_0151:2b1c`; the redraw `tpov_018b:0959`. Done when a side is empty or **DS:8DC8 ≤ DS:8DC7**
  (bytes; DS:8DC8 = 15 at the fight start `tpov_0097:15d5`, round + 15 at each attack `tpov_00c9:16df`: Curse's
  no-attack limit); then the yes/no `tpov_016b:1885(2, 15, 10, 13, …)` when the party side is left, the enemy side
  empty and DS:67E9 (the demo flag) is 0: Y goes on. Curse's `tpov_0057:09b3` step for step.
  `Fight.EndOfRoundSotsb` (not tied to `Fight.Program`); checked: `sotsb_round_oracle.py --endround` (600 cases;
  `round-end.json`; the HP percentage, the dying check and the team count run as they are, the traps making
  creatures dying or taking them out of play), `SotsbRoundTurnProgramTests.The_end_of_round_matches_tpov_0089_0f61`
  matches the log, done, round, HP percentage, team counts, statuses and combat records.
- **Moves (read s156, lane B)**: every caller of the probe in SotSB reads the scan `tpov_018b:0c80` with four out bytes:
  the AI step test `tpov_0090:06bb`, the menu's Move `tpov_0089:1194`, the placement `tpov_0097:0b1c`, the move-back
  placement `tpov_018b:10fa` and the terrain check. The engine: `CombatMap.Sotsb` (set by `FightKit.Create` for a
  SotSB kit) sends `ProbeCotab` to `ProbeSotsb` (the scan; `Has1E` = a 0x1D square, `Has1C` = a 0x1B square),
  `Look` (Move) and `FightPlacement.TryPlaceAt` to the scan's slot and terrain (the clouds play no part there; PoR's
  probe made 0x1E override the terrain, and 0x1E is a body type in SotSB), `TryPlace` to `TryPlaceSotsb`.
  - The step test `tpov_0090:06bb`(var edge, base direction, attempt, creature) is Curse's `CanStepCotab` with
    SotSB's ids: a 0x1D square costs movement + 1 unless effect 0x1E, 0x3F, 0x39 or 0x63, forced flee (+0x10) or a
    made save `tpov_0145:1137(0, 0)`; a 0x1B square when +0xEE < 7 (signed), no effect 0x63 and not fleeing (no 0x7D
    test). `MonsterAi.CanStepSotsb`; checked: `sotsb_round_oracle.py --step` (1000 cases on `--squares` maps, the
    effect searches run as they are, the save trapped and logged; `round-step.json`),
    `SotsbRoundTurnProgramTests.The_step_test_matches_tpov_0090_06bb` matches the answer, the edge flag and every save
    rolled.
  - Move `tpov_0089:1194` reads like Curse's `:0b26` (`FightMenu.MoveCotab`) with the scan's slot and terrain (the
    menu belongs to lane C); its step: the free attacks `tpov_00c9:0902` (below), the move `tpov_00c9:06f7` (read: Curse's `:0748`, `MoveOneCotab`, the destination cell's
    cost, × 3 diagonal, more than +6 → +6 = 0 and the creature still moves), the terrain check `(1, c)` and the
    helpless test `tpov_0151:0e75` (effects DS:1B3A: 0x1F, 0x33, 0x34, 0x35, PoR's).
  - **The free attacks `tpov_00c9:0902`** (read and ported s156, `FightMoves.FreeAttacksSotsb`): PoR's 0x130AD with
    three differences. The adjacent enemies (`tpov_0151:2b70(1, c)`, the target list `tpov_0186:08d1` kept to the
    other side, `CombatMap.CountTargets`) are kept only when not helpless and **not forced to flee (combat +0x10 =
    0)**, at the count; the target test `tpov_00c9:1144` runs **only the target's trigger 1** (it saves the
    attacker's +0x0A, sets it to the target and puts it back with no call between: no trigger 0, `CanTargetSotsb`);
    and an attacker with a ranged weapon readied (`tpov_0151:3466`: item table range DS:7530 ≥ 2) attacks only when it
    is throwable (`:34a9`: flags DS:7532 with both 0x14 bits, or type 0x43); no 0x4B / 0x4A test. The rest is PoR's:
    those still adjacent one step on dropped, initiative > 0 or +0x0F = 0 or the mover in the cone of the attacker's
    facing − 2 … + 2 (`tpov_0186:0543`), the phase rule, +0x0A kept and put back, the attack `tpov_00c9:16c7` from
    behind, the mover's panel. `tpov_0151:2b70` also swaps a creature DS:8E23 to the front for a mover with effect
    0x5B, but nothing writes DS:8E23 (0 in the image): never. Checked: `sotsb_round_oracle.py --free` (800 cases on a
    real map, icon sizes 0–4 and walls of cost 0xFF: the grid rebuilt by `tpov_018b:0368`, the target lists, cone, helpless test and effect searches run as
    they are; the attack, trigger and display trapped; `round-free.json`), `SotsbMovesProgramTests` matches the log
    (triggers, attacks with their phase, panels), every combat record and the attacks left.
  - **The guards `tpov_00c9:060e`**: PoR's 0x12E22 (`FightMoves.GuardsAttack`): the adjacent enemies in order, while
    the mover is in play, one on guard (+7) and not helpless leaves guard, notes the attack (`:1638`) and attacks
    (`:16c7`, not from behind). `--guards` 600 cases match.
  - **The flee `tpov_00c9:0d3b`** (`FightMoves.FleeSotsb`): PoR's 0x13465 with SotSB's movement: away when no enemy
    is on the map (`:2b70(0xFF)`), else when the fastest enemy in play (`tpov_00c9:2ae2`: the low byte of
    `tpov_0151:25ea` ÷ 2) is slower than the mover's own (the same), or as fast and 1d2 = 1; away: `tpov_0145:12e5(…,
    3, c)` (out of play, fled); else a line; then the end of actions. `:25ea` rebuilds 0x1B6 of each creature it
    measures. `--flee` 600 cases match (the decision, the generator, every 0x1B6).
  - The drop list of a creature leaving play `tpov_0145:13e9` (`Fight.SotsbDropEffects`, taken by `Fight.DropEffects`
    for SotSB): the first effect of each of 14 ids (DS:0A9A: 0x03 0x0B 0x15 0x17 0x1B 0x1E 0x1F 0x33 0x34 0x35 0x5B 0x6A
    0x6B 0x6F), then Curse's 0x4D / +0xFF = 0xB3 side change. Run whole inside the `--flee` and `--attack` oracles.
  - **The counted dice `tpov_0145:1211`**(sides, count): DS:87D9 = count, then `tpov_0145:11c6` (count d sides): PoR's
    0x2BD18, `EffectHandlers.DamageDiceRoll` (`FightState.DamageDice`, read by handler 61 `tpov_00a4:1974`).
    `--dice` 1000 cases match (result, DS:87D9, generator).
  - **The swallow, effect 0x42** (handler `tpov_00a4:1c26`, trigger class 4; `EffectHandlers.SotsbSwallow`): on an
    attack roll DS:87DF above 0x4A (a natural 20, stored as 100), not on a removal, the carrier's target (+0x0A) is
    swallowed: its line (`EffectMsg.SotsbSwallowed`), status 6, out of play, HP 0, the drop list; then its death line (no pause); a party
    member leaves a body entry on the carrier's square (the square typed as a body unless 0x1D, the type tested on the
    carrier's status: harmless, the carrier is acting), 1d100 < 51 → the carrier's line (`SotsbBelches`), else the
    victim's (`SotsbDigested`); the victim's slot gets size 0 (a party member's moved to the carrier's square),
    the grid is rebuilt, its initiative, movement, spell and guard 0. Its body search reads one entry 8 times (its
    index a stack byte never set): the engine searches them all (a living victim has none). The texts: SotSB's
    catalog `EffectMsg.SotsbSwallowed` / `SotsbBelches` / `SotsbDigested` (GAME.OVR 0x128A6 / 0x128C3 / 0x128DB).
    `--swallow` 600 cases match (the lines, the drop, the victim, the body, the square, the slot, the generator).
  - Bodies (`tpov_018b:0deb`): a party member's body (combat +0x13 = 0) keeps the terrain under it and, unless the
    square is a Stinking Cloud (0x1D), the square becomes **0x1C when its status is 7 (petrified), else 0x1E**
    (`CombatMap.SotsbBodyType`; Curse 0x1F unless 0x1E). The move back `tpov_018b:10fa` puts back the last body
    entry's terrain unless it is 0x1E or 0x1C. `SotsbFightLoopTests`.
- **Dispel Magic `tpov_0113:3337`** (read s156): Curse's `tpov_00c2:31e4` for the effects (always the first target,
  the same chances); its square test walks the aimed square DS:8D8B / 8D8C and the eight around it and picks the list
  by the square's terrain: **0x1B** the cloudkill list DS:8D95 (9 cells, effect 0x5B), **0x1A** the third list
  DS:8D8D (1 cell, effect 0x64), **0x1D** the stinking list DS:8D91 (4 cells, effect 0x28). The roll
  `tpov_0113:3285` is Curse's `:3126` with SotSB's second-class test `tpov_0164:0d6b` of the current creature (the
  cloud caster's level +0x116 + old level +0x11D × that). All lists place their cells by DS:349F + i (DS:349F + 1..9 =
  8 2 3 4 8 0 1 2 3, Curse's DS:27D9 bytes): Curse's original bug for the cloudkill list, the same fix; the third
  list's one cell is the centre either way. With no matching effect the program passes a nil record to
  `tpov_0145:00a6` (a nil read, not play: the engine removes nothing). `FightSpells.SotsbDispelClouds`; checked with failing rolls only: `sotsb_round_oracle.py
  --dispel` (600 cases, its own seed; `round-dispel.json`): no targets, the three lists made up around the aimed square
  with their squares typed, every cloud's caster at the dispeller's level + 25 (chance 0), the roll and the map read run
  as they are; `SotsbRoundTurnProgramTests.Dispel_magics_square_test_matches_tpov_0113_3337` matches every node's
  tried flag and the generator after (with the program's cells). Passing rolls: `--dispel-pass` (600 cases, 414
  clouds ended; the effect removal `tpov_0145:00a6` and the clouds' handlers run as they are after the handler-table
  builder `tpov_00a4:3969`, FreeMem trapped so a freed node keeps its bytes as the program reads it, DS:67E7 = 5 as in a
  fight, 0 in a case with a third-list cloud so its blast does not run), `Dispel_magic_ends_clouds_as_tpov_0113_3337` matches the clouds left in each
  list, the 7 × 7 squares around the aim, the casters' effects and the generator. `EclMemory.CotabSecondClassActive` now answers SotSB's `tpov_0164:0d6b` for a
  SotSB record (`EclCharacter.Layout` = `CreatureLayout.Sotsb`; Curse's callers ran on Curse's offsets).
- **The attack `tpov_00c9:16c7`** (read s156 lanes B and F2; `Fight.SotsbAttack.cs`, taken by `Fight.MakeAttack` /
  `Fight.NoteAttackDirection` when `Fight.Sotsb`). Pascal arguments (attacker, defender, from behind, ammo, var done).
  - **The note `:1638`**(attacker, defender): Curse's `tpov_008d:194d`: the defender's +0x0F + 1, the angle from its
    facing (+9) to the attacker folded to 0–4 added to +0x12 (mod 8), with SotSB's direction.
  - **The direction `tpov_0151:38c8`**(from, to), squares by `tpov_018b:0bb0` / `:0bd8`: Curse's eight tests with
    a = dx·0x26A/0x100, b = dx·0x6A/0x100, except that **the four diagonals need both coordinates to differ**
    (strict tests; Curse's `<=`): a target one square east (dx 1, dy 0, inside the diagonal band) is 2, Curse's 1
    (`CombatMap.DirectionTowardSotsb`). Used by the note, the attack, the rear-AC test, the backstab, the missile's
    flight picture and the handlers' direction call, and the AI's move step `tpov_0090:08ce` (`:0a07`; s156 lane F3,
    `MonsterAi.MoveStepCotab`).
  - **The body**: DS:8E29 = DS:8E28 = 1; DS:8DC8 = DS:8DC7 + 15 (the round limit). Defender +0x0F < 2 and not from
    behind: its facing = direction(defender → attacker); otherwise, in view (`tpov_018b:06dd`), not from behind, it is
    set to facing + 4 mod 8 and the drawing `tpov_018b:0ab9(1, 0, old facing)` stores the old one back (no change).
    The attacker: direction(attacker → defender), the panel `tpov_0151:0c8f`, `tpov_018b:0ab9(0, 1, dir)` (always stores
    +9 = dir), +0x0A = the defender; Delay(100) `root:ba2e`; the missile flight `:2872` with the ammo, and again with the
    readied weapon (+0x165, read with no nil test) when its type is 0x1C or 0x1D; done = 1. With attacks (+0x1AD or
    +0x1AE): DS:7D38 = the attacker, the attacks `:11dd`; the ammo's count +0x39, when not 0, − DS:8E11 (phase-1 attacks
    made); at 0, when the attacker's weapon is throwable (`tpov_0151:34a9`) and the ammo's +0x3D ≠ 0x17, a copy
    (GetMem 0x43, readied +0x34 = 0) is linked after the last thrown item DS:7D40 (or at the end of the treasure list
    DS:87C8, or as its head) and becomes DS:7D40; the ammo leaves the attacker (`tpov_0151:151b`); the attacker's
    recalculation `tpov_0151:2141`. DS:7D38 back; done → done = `tpov_0151:2dec` (end of actions: +0, +3, +6, +7 = 0;
    returns 1); in view the icon is drawn again.
  - **The attacks `:11dd`**, **the damage `:014c`**, **the hit `:02d5`**, **the backstab `:2783`**: Curse's with the
    differences named in the code (`RollAttacksSotsb`, `WeaponDamageSotsb`, `HitSotsb`, `IsBackstabSotsb`): the hit
    only while the defender is in play, trigger phase + 1 only with damage, weapon type 0x42 takes the phase's attacks
    of a dropped defender, no ammo-0x64 rule; triggers 4 / 5 before the backstab multiply ((thief + old × active − 1)
    ÷ 4 signed + 2); a hit with damage on a casting defender loses the spell (`tpov_0151:149f`) and ends its actions
    (`:2dec`); no trigger 0x0D. The damage `tpov_0151:2953` is Curse's (status 4 at 0 HP, 5 dying with +0x0E = the
    excess when DS:67E7 = 5, 6 dead at ≥ 10 below or a dying creature hit; out of play: team count − 1, +3 = 0).
  - **The map removal `tpov_018b:0deb`** runs for any creature that drops (in a fight, DS:67E7 = 5) unless it is
    already among the bodies, **on the map or not** (an icon of size 0 too): a party member (+0x13 = 0) leaves a body
    (above), the slot's size 0, the grid rebuilt, and the record's **+0, +3, +6, +7 = 0**. Its body search reads one
    entry at an index never set (as the swallow's): the engine searches every body (`original-bugs.md`).
  - Reused as they are and confirmed by the oracle: the attack roll `tpov_0145:103a` (`AttackRollCotab`; its extra
    `019a:0939` is a debug line, DS:67EF), the range penalty `:1a82` (`FightRules.RangePenalty`), the damage
    `tpov_0151:2953` (`FightRules.InflictDamage`), the drop list `tpov_0145:13e9`.
  - **Checked**: `sotsb_round_oracle.py --attack` (1000 cases, seed 15609; `round-attack.json`): the attack (the note
    first in two cases of three) with the game's own attack roll, damage, hit, spell loss, drop list, map removal,
    backstab, range penalty, directions, target lists and item removal; the delay `root:ba2e`, pause `root:5ff7`,
    flush `root:3cc4`, lines, names, view, icons and visibility trapped; the triggers, recalculations and missile
    flights logged. `SotsbMovesProgramTests.The_attack_matches_tpov_00c9_16c7` matches the log, done, the round limit,
    the team counts, every combat record (+0x0A..0D masked), the fight fields, the defender's spells, every effect and
    item list, the treasure, the bodies, the slots, the missile flights and the generator; it asserts the cases reach
    hits, drops, backstabs (a quarter of the cases set one up: thief, defender attacked twice, facing away), defenders
    2 to 9 squares out (the range penalty, the backstab's distance `tpov_0151:2d10`) and flights. The cases keep big
    icons off the last rows: the grid rebuild `tpov_018b:0368` has no bounds check and a footprint past row 24 writes
    into the slot pointers DS:8571 (a placement the game does not make). Not reached: a nonzero THAC0 modifier
    cell (not play: $7F70–$7F72 are only cleared by the program, `tpov_0072:1959`–`:196f`, and no shipped script
    writes them).
- **The target pick DS:8A8E in a fight `tpov_00c9:1fa1`** and its aim `:1d7c` (read and ported s156 lane F2;
  `FightSpells.SotsbPick`, `TargetPick.Sotsb.cs`): (spell, ai, var found) for the current creature DS:7D38. Found = 1,
  DS:8C66 (count) and DS:87DD = 0, the aim DS:8D8B / 8D8C = the current creature's square. By the pick mode (spell
  table DS:449D + 16·id, byte 6 AND 0x0F; byte 10 the effect, byte 14 offensive):
  - 0: the current creature.
  - 5 (budget): the casting level `tpov_0151:2e86(0x4F)` for 0x4F, else 2d4 (`tpov_0145:11c6`); until an aim fails,
    two or more are listed over the budget, or the budget is 0: an aim; a creature not listed **and not the current
    one** is added, its square aimed, its cost on the byte total (0x4F by +0xE7: 1 → 1, 2 / 3 → 2, 4 → 4, else 0;
    others by +0xEE: 0 / 1 → 1, 2 → 2, 3 → 4, else 8); else the player's line (CS:1F8A for itself, CS:1F74 another;
    `tpov_0151:16e3`), the AI's budget − 1. Found stays 1, even with none listed. Curse's mode 5 refuses the caster
    only as a repeat.
  - 8–0x0E: an aim with the area flag; failed → not found; else the area search `tpov_0186:08d1(x, y, mode AND 7,
    0xFF, size 1)` around the aimed square, every creature it lists (both sides, the caster too), DS:87DD = 1.
  - 0x0F: an aim; failed → not found; else the current creature's +0x0A, or when nil the area search with radius 0,
    DS:87DD = 1.
  - others: (mode AND 3) + 1 picks; **an aim that fails ends them**; a creature not listed (for 0x17, 0x31, 0x5E not
    the current one either) is added and uses a pick; else the player's line (no pick used), the AI's pick used. None
    listed → not found; the aim the last listed's square (with none, the list's entry 0: the bytes DS:8C63..66, a
    machine artifact; the port leaves the aim).
  - **The aim `:1d7c`**(spell, ai, area, var result 6 bytes): the player: Aim `:37db`(current, range `tpov_0113:0ee1`,
    attack 0, area, creature target = spell ≠ 0x53), then the current creature's +0x0A := the result's creature
    **whether done or not** (nil when not: Aim clears its result). The AI: table byte 14 = 0 → the current creature
    (spell 3: the cure target `:1b5d`, which can find none); else one search `:3bf1(current, range, 0, 1)` and its
    +0x0A, refused when it is helpless (`tpov_0151:0e75`) and the effect (byte 10) is one of DS:1B3B..1B3E = 0x33 0x34
    0x35 0x1F. Not found → the result cleared (`root:73b4`); found → the aim := the result's square.
  - **Checked**: `sotsb_round_oracle.py --pick` (1200 cases, seed 15610; `round-pick.json`): 1fa1 and 1d7c run with
    the area search, helpless test, cure target, casting level, dice and range; `:3bf1` and `:37db` scripted (a
    creature into +0x0A, or a creature and square, or nothing), the lines' text lengths logged.
    `SotsbMovesProgramTests.The_target_pick_matches_tpov_00c9_1fa1` matches found, the list, DS:87DD, the aimed square
    (but for the artifact), +0x0A, the searches and aims with Aim's flags, the repeat lines and the generator. A fifth
    of the cases are the handlers' own: spell 0x3D or 0x44 with the image's table rows (both pick mode 4: one pick),
    run through `ISotsbEffectCalls.Pick` on the fight. Note: the budget mode does not set
    `CotabPickOverBudget`, and the casting level for 0x4F is the engine's current creature's (the fight's DS:7D38).
  - **Wired**: the effect handlers' pick (`ISotsbEffectCalls.Pick`, spells 0x3D / 0x44 of the gaze and breath
    handlers) runs `SotsbPick(ai = 1)` in a fight on the fight's current creature (the handler's creature when none
    is set: never in a fight, the turn sets DS:7D38) and takes the first listed (DS:8C67). Outside a fight (`tpov_0113:1253`) not ported: not play, the gaze and breath handlers that pick run only in a fight. The
    AI search `:3bf1` (`MonsterAi.AcquireTarget` runs) and the range `tpov_0113:0ee1` (`FightSpells.Range`) are not
    compared. The spells' own picks (lane V2's casts) do not call it yet.
- **Aim's attack `tpov_00c9:2e7c`**(creature, target, attack mode, var done, var result) (read and ported s156 lane F2;
  `FightMenu.SotsbTargetAttack`, `FightMenu.SotsbTarget.cs`, taken by Aim's Target): done = 1; in attack mode the
  ally check `:2b73` (refused → done 0, the result cleared). Done: the result = the target and its square, the
  arena's +4 = 0; in attack mode the sweep `:0f46` (made → done = `tpov_0151:2dec`, the end of actions), else the
  note `:1638` and the attack `:16c7` (not from behind) with the ammunition `tpov_0151:34fd` of a ranged weapon
  (`:3466`; none for a throwable one, `:34a9`, at distance `tpov_0151:2d10` 1); done is the attack's.
  - **`:2b73`**(target, creature): Curse's check: the target on the creature's enemy side (`tpov_0151:2af8`) or the
    creature computer-controlled (+0x1A9) → yes; else the question `tpov_016b:1885`; yes: DS:8DC6 = 1, the word
    [DS:67CA] + 0x666 (VM $7F33) = 1, every creature with status 0 and +0xFF above 0x7F **but not 0xB3** turns hostile
    (+0x1A8 = 1) and forgets its target, the teams counted again (`tpov_0151:2b1c`).
  - **`:0f46`**(target, creature): Curse's sweep (`SweepAttack.Try`) on SotSB's fields: attacks +0x1AD below the
    sweep budget (combat +5), the target's +0xEE = 0, distance 1; the adjacent enemies (`tpov_0151:2b70(1)`, DS:8DC9..)
    with +0xEE = 0 more than +0x1AD; count = min(that, +5); the line; the target swapped to the list's head (its own
    index unset when it is not listed: Curse's original bug, the same fix); each with +0xEE = 0 while count lasts:
    the note, +0x1AD = 1, the attack (no ammunition).
  - `:34fd`: Curse's ammunition rule on SotSB's slots: the weapon +0x165's flags (item table byte 14): bit 4 → the
    weapon; bit 3 with bit 0 → the arrows +0x191, with bit 7 → the bolts +0x195; true when one was found or the flags
    are 0x0A.
  - **Checked**: `sotsb_round_oracle.py --target` (1000 cases, seed 15611; `round-target.json`): 2e7c, 2b73, 0f46,
    2b70, 2d10, 3466, 34a9, 34fd and 2b1c run; the question scripted, the note, the attack and the end of actions
    trapped and logged (with the ammunition). `SotsbMovesProgramTests.Aims_attack_matches_tpov_00c9_2e7c` matches the
    question, the sweep's line, each note and attack with its ammunition, done, +0x1AD, the sides, the ally cell, the
    team counts, the combat records and the generator; targets up to 9 squares out (650 at range, 63 with a thrown
    weapon at range keeping its ammunition), 234 questions, 25 sweeps. The move-attack `tpov_0089:1515` calls `:2b73`
    too: `FightMenu.CanAttack` takes `SotsbCanAttack` on a SotSB fight.
- **The round limit**: `FightPlacement.Start` sets 15 for a SotSB fight whatever `Fight.Program` holds
  (`tpov_0097:15d5`); the + 15 at each attack (`tpov_00c9:16df`) is in `MakeAttackSotsb` (above).
- **Wiring (s155, lane F)**: `Fight.Sotsb` / `FightKit.Sotsb` (with `Program = FightProgram.Cotab`: Curse's routines
  where SotSB's were not read): `Fight.Round` runs the round start through
  `BeginRoundSotsb(…, CombatMap)` (the square scan on the fight's map), clears $7ECB, builds the turn order and runs
  `Fight.Turn` per creature in it (`:089e`, read and run under the `--turn` oracle), then the end of round (`:0f61`, the `--endround` oracle).
  The cloud spells use SotSB's types (above), the missile its own cue table (sound.md section 9). `SotsbFight.Kit`
  (GoldBox.Data) builds the kit from the rules files under `sotsb-1.3` (spells, combat map and AI steps) as Curse's, with no
  turn-undead table (SotSB has no turning, sotsb-program-tables.md section 5); null without `rules/aiSteps.json`;
  `SotsbGameDirectory.RulesTables` decodes them from the folder. Since s156 `PorFight.Kit` gives hosts this kit,
  with SotSB's stat recalculation (section 4c). Test
  `SotsbSaveGameTests.A_fight_runs_on_the_sotsb_kit` builds the fight from save A on the kit (recalculation stubbed):
  fight start, 3D arena and placement on SotSB's tables, the round start with the scan, the turn order (no turns).
  `PorFight.DungeonArena` / `Area` read the view flag for SotSB as for Curse; `PorGame` keeps Curse's outside-fight
  hooks off for a SotSB kit. The terrain check at the end of round and after a move goes to `TerrainSotsb` when
  `EffectHandlers.Sotsb`; a cloud's end redraws every cloud of the three lists with SotSB's types and puts back the
  body's own type (above). Since s156 the turn loop, the turn, the end of round, the probe's callers (step test, Move's
  look, placement, move back), the body types, the fight start (section 4c), the free attacks, guards and flee, and Dispel Magic's square test are SotSB's (above). Then still Curse's:
  the AI, the menu (with the spell completion of a casting creature), the item handler, the effect handlers outside
  class 12; all since ported as SotSB's own (s156 second pass: `MonsterAi.Sotsb`, `FightMenu.Sotsb`,
  `SotsbItemHandler`, `EffectHandlers.Sotsb*`; s157 sweep). A module imported before s155 has no `rules/combatMap.json` under `sotsb-1.3`: re-import.


## 4c. The fight start (`tpov_0097:1564`, read s156, lane A)

Read with retrore on `sotsb13` against Curse's `tpov_005d:1c3b` / `:10e0` / `:17fe` (cotab-fight.md "The fight
start"); ported in `FightPlacement` (`FightPlacement.Sotsb.cs`, taken when `Fight.Sotsb`) and `EncounterHost.StartFight`.

- **The start** `tpov_0097:1564` (OVR 0x10029): DS:67F8 = 0 first (the typing flag: root:5838 waits per character
  while it is set, Curse's DS:4FE2; the fight loop `tpov_0089:011d` sets it to 1 at `:0216`), the display buffers,
  then DS:8E14 (quick magic), DS:8DC7 (round) = 0, DS:8DC8 = 15, DS:87DF (attack roll), DS:86CD (bodies) = 0, the
  three cloud lists DS:8D91, **DS:8D8D** and DS:8D95 = nil, DS:7D40 (the thrown item) = nil, FillChar 0x38 bytes at
  DS:8695 (the body list), $7F33 ([DS:67CA] + 0x666) = 0; the arena `:094b`, the records `:09bf`, the placement
  `:10dc`; the view origin (arena + 2 / + 3 = the first creature's x / y − 3), the combat redraw `tpov_0151:3430`;
  then for every creature in list order **combat +0x11 = 0 and trigger 8** (`tpov_0145:0466`; Curse also runs
  trigger 0x16, SotSB does not); the enemy hit-point percentage `tpov_00c9:2a58` (DS:8E13, left as it was when no
  hostile creature has maximum hit points); DS:8E22 = DS:8E21 = 0, DS:67E7 (game mode) = 5, DS:A4D4 = 0 (the
  readers, s160: DS:8E21 / 8E22 only the menu unit `tpov_016b`, DS:A4D4 the walk mode of the command read
  `tpov_00d6:08e7`; menus, not the fight's play); then per creature `tpov_019a:0939`, a debugging line shown only while DS:67EF ≠ 0
  (display). **No morale clamp** to 100 (as Curse; PoR has one): the engine's clamp is now PoR's only.
- **The records** `:09bf`: per creature in list order the stat recalculation `tpov_0151:2141` (`SotsbRecalc`, the
  kit's `Recalculate`: the VM's `SotsbStatRecalc`; without the program's data segment a diagnostic and the record
  as it is: a host without the program, not play), a **0x17-byte** combat record (Curse 0x16; the engine keeps PoR's 22 in `CombatRecord.Bytes` and the 23rd in `CombatRecord.Sotsb16`), +0x13 past
  $7F3E, the facing DS:0370[facing ÷ 2] (+ 4 mod 8 when hostile), the NPC morale rule of Curse (a party-side
  creature past $7F3E with morale 0 or above 0x66 gets $7EC6 + 0x80), and **+0x16 = 1**
  (`CombatRecord.SotsbMayCast`, the AI's cast gate below).
- **The placement** `:10dc` (Curse's `:17fe`): the team counts `tpov_0151:2b1c` (DS:87CC / 87CD, in play per side);
  slots 1..0x48 cleared and the count DS:7EE2 = 0x48 for the first grid rebuild (Curse clears 255); the team origins
  as Curse's; **the rows**: the party's from the count of the list's creatures whose hostile byte is 0, *in play or
  not* (Curse counts those in play), the monsters' from DS:87CD, each (count + 1) ÷ 2. The search `:0c60` is Curse's
  (s155); its square test **`:0b1c`** calls the square scan `tpov_018b:0c80` with four separate out bytes (centre):
  placed when no other creature's slot, the terrain not 0 and its cost not 0xFF; Stinking Cloud / Cloudkill squares
  (0x1D / 0x1B) only set their flags, so the room features' 0x1B squares do not count as the terrain
  (`CombatMap.ProbeSotsb` when `CombatMap.Sotsb`, lane B). Placed and
  out of play: size 0 and, for a party member (+0x13 = 0), a body: **no duel test** (Curse skips bodies in a duel),
  the square's terrain saved and the cell set to **0x1C when the status +0x1A6 is 7 (petrified), else 0x1E**
  (Curse: 0x1F). Not placed: size 0; with +0x13 = 1 the creature leaves the list (`tpov_00ef:38a4(0, 1)`: unlinked,
  released by `tpov_00ef:0015`, $7F3E kept; DS:7D38 ends on the node before it), else it keeps its slot.
- **Outdoor fights do not happen** in SotSB: the arena `:094b` picks the 3D builder `:0875` while the view flag $4BE6
  ([DS:67C6] + 0x1CC) is not 0, else the empty `:0939` (and loads no ground tiles), but the only stores to +0x1CC
  in GAME.OVR are 1 (`tpov_00a1:03fb` start-up, `:082b` new game; byte search of `mov word es:[di+0x1cc]`), and no
  script of ECL1–3 writes $4BE6 (all 22 blocks disassembled; the ECL writer's $4BE6 case is never used). So every
  SotSB fight is on the 3D arena of the map in the buffer; the empty builder is dead code. The engine keeps the reset
  arena should a module set $4BE6 = 0 (unreachable in SotSB). A host that has loaded no map yet (save A's script 17 loads none) builds
  the 3D arena on the open (unread) map (the program reads whatever its buffer DS:89CE holds: machine memory, rule (b)).
- **LOADMON's monsters** (`tpov_0050:040e`, loader `tpov_007d:040c` → `tpov_00f8:22e6`): the 0x1B7-byte record from
  MON1CHA (every disk), effects from MON1SPC (9-byte nodes, next +5), items from MON1ITM (0x3F bytes each into 0x43-byte
  nodes, +0x2A and +0x3F cleared); +0xFB, +0x161, +0x19D, +0x1A1 cleared. Then the difficulty scaling (sotsb-difficulty.md,
  hostile, level $4CF4 < 5), DS:A4D5 + 1 when +0xF2 ≠ 0 (no reader: its only other access is the clear `tpov_0050:131e`, s160), the copies (reverse item / effect
  order, as PoR), each with +0x155 = the icon slot DS:8F67, while the list count DS:59BA < 63. **No icon size by race
  and no icon colours**: PoR's loader draws five 1d6 there, SotSB draws nothing. Engine: `SotsbNpcLoader` (lane R); the level
  in `PorGame.WireSotsbEncounter` (before s156 the host loaded PoR's 285-byte records).
- **The AI's cast** `tpov_0090:0544`: casts only while combat +0x16 and +1 are set and the creature has no effect
  0x44; lists the memorised bytes 0x1E + 1 .. 0x1E + 0x4A (75 slots, slot 0 not read; ours reads it since s239, `original-bugs.md`); an empty list sets +0x16 = 0
  and returns before the 1d7 (Curse draws 1d7 always). Ported by lane C (`MonsterAi.Sotsb`); the fight start here sets
  +0x16 = 1 (`CombatRecord.Sotsb16`). View's spell test and the item handler's slot count use the layout's count
  (SotSB's own routines: View is Part B of the G9 gate; the item handler's is `SotsbItemHandler`).
- **Checked**: `tools/scripts/sotsb_fightstart_oracle.py` (run with `python3 -P -E`; 600 cases, its own seed; private
  fixture `sotsb/program-v1.30/fightstart.json`) runs `:1564` whole on made-up lists (1–8 party members, party-side
  NPCs, up to 0x47 creatures, statuses, in-play bytes, icon sizes, morale bytes), maps, squares, facings, distances,
  morale cells and scripts (the screen, text, tile and debug calls trapped; the stat recalculation, the trigger and
  the release trapped and logged). `SotsbFightStartProgramTests` builds the fight on the kit from the folder and
  matches every arena cell, the view origin, every slot (creature, square, size) and the count, every body (square,
  saved terrain, creature; 447 bodies, 72 petrified), the list after (3512 removals in 372 cases), each combat record's
  23 bytes and morale byte, the hit-point percentage, RandSeed, the recalculations in order; the program's log shows one trigger 8 per creature
  with +0x11 = 0 (the port's trigger loop is checked by reading, not observed by the test). `SotsbFightHostTests`
  starts the fight from save A through the host's COMBAT (kit from `PorFight.Kit`, SotSB's monsters and
  recalculation), from the game folder and from the imported module (its rules files).
- Not copied (program faults outside play): a ninth body overwrites DS:86CD and the arena pointer DS:86CE (the body
  list holds 8; a party has at most 8, the oracle keeps $7F3E ≤ 8); a creature of icon size 0 is placed on any free
  grid square, possibly off the arena, and its body is then written past the arena buffer (the engine makes no body
  off the arena).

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
  byte is not 4). **Ported s156** (`EffectHandlers.SotsbMagicResistance` / `SotsbCastingLevel`, run by `Trigger`
  for classes 6 and 9; 600 oracle cases, the roll answered): a spell past 0x75 whose class byte is not 0, 1, 3 or 4
  leaves the level unset (stack residue, not play): the engine logs it and skips the test (all of 1..0x75 have 0, 1, 3 or 4).
  DS:8D99 (set while an item casts, the item use `tpov_0100:27b6`; below): `EffectHandlers.SotsbCell8D99`.
- **The cells**: PoR's order with one byte inserted at DS:87D7 (the movement, below): 87D2 save roll, 87D3 pending effect, 87D4
  damage, 87D5 element mask, 87D6 rate, 87D8 spell, 87D9 damage dice, 87DB target blocked, 87DF attack roll, 87E2
  morale, 87E7 save type, 87E8 the last save (the save `tpov_0145:1137` sets it to 1 before the class-12 run, as
  Curse's). DAMAGE (`tpov_0050`, `tpov_007d`) writes none of 87D3–87D9: outside a fight its class-12 run sees what the
  last fight or cast left there; the engine runs it on cleared cells (`EffectHandlers.EclTrigger`): an original bug
  fixed (`original-bugs.md`, s160).
- **The class-12 routines test "removed" first** and do nothing for a removal (PoR's do not test it); other routines act on a removal (effect 0x6E's, section 1).

**Ported: the class-12 handlers** (the saving throw's, which DAMAGE runs), matched on 960 direct calls (60 per id:
random cells, carrier, current character and record): 8 / 0x2D `:0413` and 9 / 0x2E `:0450` (PoR's 8 / 9), 0x0A
`:048d`, 0x11 `:0665` (Shield, spell 0x0F), 0x14 `:06ca`, 0x21 `:0d51`, 0x24 `:0fb9`, 0x31 `:15e8` (Prayer, `:0292`
for the carrier's side), 0x32 `:163d` and 0x36 `:1678` (Curse's 50 / 54, with **Curse's bug**: 0x36 reads DS:7523,
the game-saved flag, not DS:87E8; fixed the same way, `original-bugs.md` "Curse effect 54"; the oracle sets DS:7523 =
DS:87E8), 0x3D `:1974` (PoR's 61), and three new ones: **0x0D** `:05ac` save + 1 unless element bit 3, attack − 1
(Curse's 0x0D is suffocation); **0x4E** `:2674` save + 1; **0x5E** `:2eef` with save type 0, 2 or 4: save + 1..5 by
the carrier's current Constitution (0x19: 4–6, 7–10, 11–13, 14–17, 18–20); outside 4..20 an unset local is added
(stack residue; Constitution 3 reaches it: an original bug fixed, `original-bugs.md`: the engine adds nothing and
logs it; those oracle cases are skipped).

**Ported s156: 38 handlers outside class 12** (`EffectHandlers.SotsbMore.cs`), each its routine read whole: those
that touch only the cells, the carrier's, the current character's and the other creature's records, the carrier's
combat record, the effect list (`tpov_0151:28c8`), the nullify `tpov_00a4:007f`, the combat-record clear
`tpov_0151:2dec` (0x1B, 0x1F, 0x33–0x35, 0x6A: +3, +0, +7, +6 := 0, removed or not) and the missile-or-weapon pick
`tpov_00a4:1381` / `tpov_0151:34fd` (= PoR's 0xFC78, `MissileOf`). Matched under emulation on 2,100 direct calls
(`sotsb_handler_oracle.py` "more": 60 per id; carrier with its 9-byte node list and combat record, current character
the carrier in a quarter of the cases, its weapon / arrows / bolts readied as `FightRules.Equipment` reads them, the
other creature at combat record +0x0A; the dice `tpov_0145:11c6` answered from the case). Findings on the way:
DS:87D7 is a **second rate byte** (Haste `:1002` doubles 87D6 and 87D7, Slow `:1429` halves both; its reader is
the movement `tpov_0151:25ea`, below, `EffectHandlers.SotsbRate2`); DS:87DB is PoR's target-blocked cell (`FightState.TargetBlocked`), 87DD the
several-targets cell, 87E0 the phase-1 hits; DS:8DC7 (handler 0x59's test with the attack roll; the round counter,
below, `EffectHandlers.SotsbCell8DC7`). Three with a message line `tpov_0151:173f` (trapped and counted against
Core's events): **Charm 0x0B** `:04b8` (PoR's 11; its removal also clears the auto byte 0x1A9 when 0xFF was 0xB3;
the team count `tpov_0151:2b1c` trapped; half its cases a removal), **Silence 0x15** `:06f5` (PoR's 21,
`EffectEvent.Silenced`), **Haste 0x27** `:1002` (PoR's 39: the age word 0x6E + 1, `EffectEvent.Ages`, and DS:7D44
:= 1, its reader the fight end's ageing test `tpov_0089:0387`, since ported as `SotsbAging`; `EffectHandlers.SotsbCell7D44`). 2,280 cases in all. SotSB's **0x3C zeroes** the damage of a weapon below +3 where Curse's halves
it. 0x5A's test (ITEMS byte 7 bit 7): half the oracle's 0x5A cases set it for the call; the s156 note that no v1.30
ITEMS entry has it was wrong (s169: 17 of the 128 types hold 0x80 in byte 7, `info-panels.md`). The spell table for 0x39 / 0x3F and the casting level comes from the kit (`FightKit.SotsbSpellBytes`,
`SotsbFight.Kit`).

**Ported s156 (second part): 36 handlers with call-outs** (`EffectHandlers.SotsbCallouts.cs`): every routine they
call goes through `ISotsbEffectCalls` (`EffectHandlers.SotsbCalls.cs`; the engine's side `SotsbEngineCalls`), one
member per program routine: the save `tpov_0145:1137`, the removal `:00a6`, the status with its text `:0000`, the record
add `:1235`, the add with its message `:20c8` (ported itself: `SotsbAddEffectWithMessage`, matched on 600 direct calls;
SotSB's keeps a record already there and only lengthens it, where PoR / Curse remove and re-add), non-weapon damage
`:1d84`, the line `tpov_0151:173f`, the effect message `:270f` and its clear `:1827`, the distance `:2d10`, the
recalculation `:2141`, the panel `:0c8f` / `:0987`, the team count `:2b1c`, a handler call `tpov_0145:0423`, several
dice `:11c6`, the foe search `tpov_0186:08d1`, the target pick DS:8A8E (spell 0x3D / 0x44), the direction
`tpov_0151:38c8` and the turn `tpov_018b:0ab9` (its rules part: combat record +9), the healing `tpov_0145:21bf` and
its line `tpov_0151:2a75`, the spell lost `:149f`; the display (`tpov_0151:1a11`, `:1a5e`, `tpov_018b:0bb0` /
`:0bd8` / `:0c00`) is left out. The oracle traps the same routines and logs each call with its arguments; the test
compares the logs call for call (`SotsbEffectHandlerTests.Other_class_handlers_match_the_program`, 4,440 cases in all
with the first part's). Ported: 0x03 `:02ff`, 0x0F `:05d5`, 0x16 `:077a`, 0x1C `:0a83` (mirror images), 0x1E `:0b8f`,
0x20 `:0c8b`, 0x22 `:0d82`, 0x23 `:0ded` (Confusion), 0x29 `:13e5` / `:1308` (the dodge), 0x2B `:145f`, 0x2C `:14f4`,
0x38 `:16bc`, 0x3A `:1762` (stoning gaze, with the mirror 0x3B / 0x48), 0x3E `:19d7`, 0x40 / 0x56 `:1a67` (gaze to
death), 0x41 `:1b79`, 0x43 `:2094` (breath in rounds 1..base attacks), 0x44 `:21bc` (feeblemind), 0x46 `:22e4`, 0x4B
`:2497`, 0x4D `:250d` / 0x6B `:3637` (berserk), 0x4F `:2689`, 0x50 `:278c`, 0x51 `:28bc` (spitting), 0x52 `:2a36`, 0x58
`:2b73` / `:0014`, 0x61 `:2fc4`, 0x69 `:35b2`, 0x6C `:3757`, 0x6E `:3784`, 0x6F `:37d5`, 0x70 `:3826`, 0x71 `:38bd`,
0x78 `:3908` (the item-effect routine). The texts (`SotsbEffectTexts`, s156 lane X) are the catalogue keys of the Pascal strings
each routine pushes (`mov di,imm / push cs|ds / push di`): Curse's key where SotSB's string is the copy it names, else
SotSB's own `EffectMsg.Sotsb*` (`SotsbTextCatalog`, `sotsb_text_catalog.py`); a line built from two strings ("is "
DS:1B4D or "gains " DS:204D, then the word) is the two keys joined by `+`, which the Client's `CombatText.Effect` draws
one after the other. The engine's side: the foe search is wired (below); the target pick is wired in a fight since
s156 (section 4b "The target pick"; outside a fight a diagnostic): DS:8A8E is `tpov_00c9:1fa1` in a fight (the fight loop `tpov_0089:011d` stores 0x00C9:0x006B, the stub of `:1fa1`) and
`tpov_0113:1253` outside (the spell-table builder): `:1fa1` is the AI's spell pick (PoR's 0x148BE in shape: target mode
DS:44A3 + 16·spell AND 0x0F: 0 the caster; 5 a Sleep-like budget, 1d(4)·2 or for spell 0x4F the casting level, against
the targets' levels 0xE7 / 0xEE; 8..0x0E the area around the aim; 0x0F the remembered target or the area; else (mode
AND 3) + 1 picks, the caster refused for spells 0x17, 0x31, 0x5E), its aim `tpov_00c9:1d7c` (section 4b). The heal
`:21bf` is `SotsbRestoreHitPoints` (`sotsb-town.md` section 1, its oracle). **The damage `:1d84`** (s156, lane X;
`EffectHandlers.SotsbNonWeaponDamage`, matched on 1200 direct calls, `sotsb_handler_oracle.py --late` "damage",
`SotsbLateHandlerTests`) is Curse's `tpov_00e3:1fba` but: nothing past the classes unless the creature is **in play**
(0x1A7) as well as the damage not 0; a spell lost in a fight is followed by the whole combat-record clear
`tpov_0151:2dec` (Curse clears +0 only); the map removal `tpov_018b:0deb` needs a status other than 10 (else the pause).
`tpov_0151:2953` (the damage itself) = Curse's / PoR's (`FightRules.InflictDamage`: status set {0, 1} at CS:2933 stays in
play). The effect drop `tpov_0145:13e9` removes the first record of each id of DS:0A9A (14 ids: 3, 0x0B, 0x15, 0x17,
0x1B, 0x1E, 0x1F, 0x33–0x35, 0x5B, 0x6A, 0x6B, 0x6F; `SotsbDroppedEffects`), then Curse's berserk side rule (0x4D with
0xFF = 0xB3 → side 0).
- **The foe search** `tpov_0186:08d1` (read s156): the area search from a square (its four corners for a big creature,
  `tpov_018b:0000`), each other slot's corners tested by the cone `tpov_0186:0543` (direction 0xFF: all) and the path
  length `tpov_0186:03e3` within the range, the shortest kept: entries (slot, distance, direction) at DS:86D3 + 3·i,
  count DS:86D2, sorted by `tpov_0186:002e`. The berserk handlers search with range 0xFF and every direction and take
  DS:86D6, the second entry's slot: the nearest other creature of either side (the first is the searcher). Engine:
  `SotsbEngineCalls.NearestFoe` = `FightSearch.Nearby(fight, c, 0xFF)[1]`.
- 0x61 adds an unset local (stack residue) when Constitution is outside 4..20, as 0x5E (cases skipped; an original
  bug fixed, `original-bugs.md`).

The cells, read on the way (s156): **DS:87D7 is the movement** in half squares (`tpov_0151:25ea`: 0x1B6, doubled
by 0x27 Haste and halved by 0x2A Slow, + the party's modifier on side 0, then × 2), DS:87D6 the attacks; **DS:8DC7
is the round counter** (`FightState.RoundCounter`: the fight start `tpov_0097:1564` clears it, the end of round
`tpov_0089:0f61` adds 1); **DS:8D99 is set while an item casts** (the item use `tpov_0100:27b6`); **DS:7D44 is "an
age changed"** (Haste and the clock's year carry `tpov_010c:0240` set it; the fight's end `tpov_0089:011d` runs
`:0387` and clears it).
- **The ageing test `tpov_0089:0387`** (read s156, lane X; `SotsbAging`, `Fight.EndSotsb`): each creature of DS:7D3C
  with status 0x1A6 (signed) below 6, by race 0x6B the age word 0x6E against (warn, die): 1 (0x637, 0x641), 2 (0x13C,
  0x146), 3 (0x204, 0x20E), 4 (0x2E5, 0x2EF), 5 (0xBE, 0xC8), 6 (0x6F, 0x79); other races nothing. Warn ≤ age < die: the
  line "is looking very old" (`tpov_0151:173f`, row 10, pause). Age ≥ die: three pages in the box cleared by
  `root:1ee9(0x15, 0x26, 0x0E, 0x17)`, each with "press enter": page 1 the strain line with the name; page 2 the
  pronoun by 0x11F (he / she) and the collapse line; then status 8 with "dies from age" (`tpov_0145:0000`); page 3 the
  witnesses (in play 0x1A7 = 1, status 0, side 0x1A8 ≠ 1): none, one (its name and the mourning line) or more (the
  search line with the dead one's name; no items move). Texts: the catalogue's `Msg.SotsbAge*` keys. Keys `Msg.SotsbAge*`. **The witness count is never set
  before it is counted** (stack residue): fixed, it starts at 0 (`original-bugs.md`). The pages reach the host through
  `Fight.SotsbAgingPage`. **Where they show** (read s157 from the pushes, `tpov_0089:04f0`–`:0720`): `root:1ee9`
  (left 0x17, top 0x0E, right 0x26, bottom 0x15) blanks the fight panel's columns 23–38, rows 14–21 (the panel's rows
  above stay); `root:58b9`(the text, clear 1, 0, colour, the same box) word-wraps the page there in colour 15 (pages 1
  and 2) or **14** (the witnesses' page); `root:5e1d`(DS:0B54 "press <enter>/<return> to continue", 0, 13) writes row 24
  from column 0 in colour 13 and waits. The last page stays in the box. Client: `CombatPlayer.SotsbAgingPage` into the
  panel (`SotsbAging.Box*`, colours), `KeyRequest` with the prompt (key `Msg.SotsbAgeContinue`). **DOSBox-X s157**
  (EGA, 10000 cycles; save C = `sotsb_test_save.py … B C --script 16 --disk 1 --pos 15,11,4` with the clock one minute
  before a year carry (`--cell 4BC7=9 4BC8=5 4BC9=23 4BCA=29 4BCB=11 4BCC=99`), member 3 a human aged 120 with status 2
  "tempgone" (so the assassins' kills don't reach her), all on auto (0x1A9 = 1)): the step carries the year (she turns
  121, DS:7D44 := 1), the trap fight ends with the party dead, then the three pages; the Client from the same save:
  pages 1 and 2 and row 24 **0 differing pixels** (EGA-reduced, 320 × 200); page 3 the box and colour equal, the text
  the fixed count's ("Sadly, no party member…") where DOSBox-X's residue gave the grief variant. **DS:7D44 is a program
  global**: the year carry `tpov_010c:0240` sets it outside a fight (read s157: it ages DS:7D3C's list and subtracts the
  limit, then 7D44 := 1), so the next fight's end tests ages; the Client kept it per fight (only Haste in that fight
  counted). Now `EclMemory.SotsbAgeChanged`, set by `GameClock.Advance`'s year carry and shared by every fight's and the
  camp's effect engine. Haste `tpov_00a4:1002` (read s160) ages its target once (byte 3 bit 0x10 marks it) and sets
DS:7D44 on its hook call; since s160 every effect engine of a running game shares the game's cell (the fight's, the
camp's, `PorGame.OutsideEffects` and the VM's `EclVm.Effects`; `SotsbAreaLoopTests`). The start menu's Ready engine
(`PartyMenuFlow`, no game loaded) and `CharacterView`'s heal-only fallback keep their own: no game clock there.

**0x17 `:080a`** (Spiritual Hammer's item; ported s156 lane X, `EffectHandlers.SotsbSpiritualHammer`, 400 oracle
cases `--late` "hammer"): the hammer is type 6 with +0x31 = 0x79 (power 0x17, kind 0x80, +0x30 = 6, +0x32 = 1).
Removed: it leaves the list (`tpov_0151:151b`). Else, none there and the count 0x160 below 16: a copy appended
(`tpov_0151:164e`; the count is the recalculation's), then the second walk; when the record's weapon slot 0x165 is nil
the item it ended on is readied (DS:7D38 := the creature for Ready `tpov_0100:1c0f`, then +0x34 := 1), the line "gains "
+ "an item"; then the recalculation `tpov_0151:2141`. The loop tests are `p <> nil and not found` (two exits in the
code: Ghidra's `a || b && !c` rendering of the far-pointer test misled the first reading; no heap dependence). **The
second walk advances past the match before it tests the flag**, so it ends on the item after the hammer, which the
append put last: nil, and the hammer is never readied (the oracle: Ready never runs). Fixed: the hammer is readied
(+0x34 := 1, the program's own write; Ready is not run, so its item handler does not add a second 0x17 through
`:3908`) (`original-bugs.md`; `SotsbHammerAsProgram` keeps the program's way). Curse's 23 has another bug with the same
outcome.
**Ported s156 (lane V3, `sotsb-spells.md` section 11–12), read before**: 0x53 / 0x68 `tpov_0113:61ae` (the monsters' breath, read s156: the param counted down (3 when
DS:8DC7 = 0 or above 3); id 'S' 0x53: element 0x22, cone 3 × 7, "cold" (CS:619A); 'h' 0x68: element 0x21, cone 3 × 9, "Fire" (CS:619F); then the pick through DS:8A8E (not ported, above), the cone `tpov_0113:1910` (lane V's unit), every target on
the carrier's side by `tpov_0151:2af8` or none, the line "breathes " + the text, the facing, the missile, each target's
save (type 3) and damage `:1d84`(saved, 2, the carrier's 0x70); param − 1 and `tpov_0151:2dec`); 0x64 `:30b1` (Delayed
Blast Fireball, read s156: on removal in a fight, its entry of the third cloud list DS:8D8D (30-byte nodes: +0 the
caster, +4 next, +7 the level / 16, +8 the square's old type, +0x11 restore flag, +0x1A / 0x1B the square) found by
caster and level; DS:87DD = 1, the level 0x116 + 0x11D × `tpov_0164:0d6b`, the area search `tpov_0186:08d1` around the
square (range 3) into the target list, the blast frames, the square's type put back (a body 0x1C / 0x1E when one lies
there), the node freed, DS:87D5 = 9, damage `:1d84`(save type 4, half) of level + `tpov_0145:1211(6, level)` on each
target); the cloud removals 0x28 `:1096` / 0x5B `:2c4e` (the cloud lists DS:8D91 / 8D95: another lane's). 0x42 `:1c26`:
lane B (`SotsbSwallow`).

| Id | Routine | Classes | Status |
|---|---|---|---|
| 0x01 | 00a4:02a9 | 10,17 | **ported** s156 |
| 0x02 | 00a4:02c1 | 10,17 | **ported** s156 |
| 0x03 | 00a4:02ff | 7,15 | **ported** s156 |
| 0x04 | 00a4:0394 | 11 | **ported** s156 |
| 0x05 | 00a4:38ff | 15 | empty |
| 0x06 | 00a4:03b7 | 6 | **ported** s156 |
| 0x07 | 00a4:03d6 | 10 | **ported** s156 |
| 0x08 | 00a4:0413 | 11,12 | **ported** |
| 0x09 | 00a4:0450 | 11,12 | **ported** |
| 0x0A | 00a4:048d | 6,12 | **ported** |
| 0x0B | 00a4:04b8 | 15,17,19 | **ported** s156 |
| 0x0C | 00a4:05a3 | – | empty |
| 0x0D | 00a4:05ac | 11,12 | **ported** |
| 0x0E | 00a4:05cc | – | empty |
| 0x0F | 00a4:05d5 | – | **ported** s156 |
| 0x10 | 00a4:065c | – | empty |
| 0x11 | 00a4:0665 | 6,11,12 | **ported** |
| 0x12 | 00a4:069e | 9 | **ported** s156 |
| 0x13 | 00a4:38ff | – | empty |
| 0x14 | 00a4:06ca | 6,12 | **ported** |
| 0x15 | 00a4:06f5 | 15 | **ported** s156 |
| 0x16 | 00a4:077a | – | **ported** s156 |
| 0x17 | 00a4:080a | 19 | **ported** s156 (bug fixed) |
| 0x18 | 00a4:38ff | – | empty |
| 0x19 | 00a4:0a03 | 1,15 | **ported** s156 |
| 0x1A | 00a4:0a38 | 10 | **ported** s156 |
| 0x1B | 00a4:0274 | 7,15 | **ported** s156 |
| 0x1C | 00a4:0a83 | 5,6,9 | **ported** s156 |
| 0x1D | 00a4:0b5d | 4 | **ported** s156 |
| 0x1E | 00a4:0b8f | 11,15 | **ported** s156 |
| 0x1F | 00a4:0274 | 7 | **ported** s156 |
| 0x20 | 00a4:0c8b | 4 | **ported** s156 |
| 0x21 | 00a4:0d51 | 10,11,12 | **ported** |
| 0x22 | 00a4:0d82 | – | **ported** s156 |
| 0x23 | 00a4:0ded | 21 | **ported** s156 |
| 0x24 | 00a4:0fb9 | 10,12 | **ported** |
| 0x25 | 00a4:0fd2 | 1,15 | **ported** s156 |
| 0x26 | 00a4:05a3 | – | empty |
| 0x27 | 00a4:1002 | 18,22 | **ported** s156 |
| 0x28 | 00a4:1096 | – | the first cloud list's end (`CotabCloudGone`, matched by `--dispel-pass`) |
| 0x29 | 00a4:13e5 | 5 | **ported** s156 |
| 0x2A | 00a4:1429 | 18,22 | **ported** s156 |
| 0x2B | 00a4:145f | – | **ported** s156 |
| 0x2C | 00a4:14f4 | – | **ported** s156 |
| 0x2D | 00a4:0413 | 11,12 | **ported** |
| 0x2E | 00a4:0450 | 11,12 | **ported** |
| 0x2F | 00a4:159e | 11,15 | **ported** s156 |
| 0x30 | 00a4:15c3 | 11,15 | **ported** s156 |
| 0x31 | 00a4:15e8 | 10,12 | **ported** |
| 0x32 | 00a4:163d | 12,20 | **ported** |
| 0x33 | 00a4:0274 | 7 | **ported** s156 |
| 0x34 | 00a4:0274 | 7 | **ported** s156 |
| 0x35 | 00a4:0274 | 7 | **ported** s156 |
| 0x36 | 00a4:1678 | 12,20 | **ported** |
| 0x37 | 00a4:16b3 | – | empty |
| 0x38 | 00a4:16bc | 8,19 | **ported** s156 |
| 0x39 | 00a4:1708 | 6 | **ported** s156 |
| 0x3A | 00a4:1762 | 14 | **ported** s156 |
| 0x3B | 00a4:1927 | – | empty |
| 0x3C | 00a4:1930 | 5 | **ported** s156 |
| 0x3D | 00a4:1974 | 6,12 | **ported** |
| 0x3E | 00a4:19d7 | – | **ported** s156 |
| 0x3F | 00a4:1a2c | 6,9 | **ported** s156 |
| 0x40 | 00a4:1b49 | 3 | **ported** s156 |
| 0x41 | 00a4:1b79 | 2,3 | **ported** s156 |
| 0x42 | 00a4:1c26 | 4 | **ported** (the swallow, `EffectHandlers.SotsbSwallow`) |
| 0x43 | 00a4:2094 | 14 | **ported** s156 |
| 0x44 | 00a4:21bc | – | **ported** s156 |
| 0x45 | 00a4:2284 | 1,15 | **ported** s156 |
| 0x46 | 00a4:22e4 | 14 | **ported** s156 |
| 0x47 | 00a4:240f | 11 | **ported** s156 |
| 0x48 | 00a4:243b | – | empty |
| 0x49 | 00a4:2444 | 6 | **ported** s156 |
| 0x4A | 00a4:2465 | 11,22 | **ported** s156 |
| 0x4B | 00a4:2497 | 4,10 | **ported** s156 |
| 0x4C | 00a4:24f7 | 9 | empty |
| 0x4D | 00a4:250d | 15 | **ported** s156 |
| 0x4E | 00a4:2674 | 12 | **ported** |
| 0x4F | 00a4:2689 | 6,9 | **ported** s156 |
| 0x50 | 00a4:278c | 14 | **ported** s156 |
| 0x51 | 00a4:28bc | 14 | **ported** s156 |
| 0x52 | 00a4:2a36 | 8 | **ported** s156 |
| 0x53 | 0113:61ae | 14 | **ported** s156 (`sotsb-spells.md` section 12) |
| 0x54 | 00a4:38ff | – | empty |
| 0x55 | 00a4:38ff | – | empty |
| 0x56 | 00a4:2b56 | 2,3 | **ported** s156 |
| 0x57 | 00a4:38ff | – | empty |
| 0x58 | 00a4:2b73 | 2,3 | **ported** s156 |
| 0x59 | 00a4:2b94 | 8,15 | **ported** s156 |
| 0x5A | 00a4:2be7 | 5 | **ported** s156 |
| 0x5B | 00a4:2c4e | – | the cloudkill list's end (`CotabCloudGone`, matched by `--dispel-pass`) |
| 0x5C | 00a4:2eb6 | 9 | **ported** s156 |
| 0x5D | 00a4:2ece | 6 | **ported** s156 |
| 0x5E | 00a4:2eef | 12 | **ported** |
| 0x5F | 00a4:2f77 | 9 | **ported** s156 |
| 0x60 | 00a4:2fa5 | 9 | **ported** s156 |
| 0x61 | 00a4:2fc4 | – | **ported** s156 |
| 0x62 | 00a4:3045 | 6 | **ported** s156 |
| 0x63 | 00a4:3066 | 9 | **ported** s156 |
| 0x64 | 00a4:30b1 | 19 | **ported** s156 (`sotsb-spells.md` section 11) |
| 0x65 | 00a4:38ff | – | empty |
| 0x66 | 00a4:38ff | – | empty |
| 0x67 | 00a4:3553 | 5 | **ported** s156 |
| 0x68 | 0113:61ae | 14 | **ported** s156 (`sotsb-spells.md` section 12) |
| 0x69 | 00a4:35b2 | 4 | **ported** s156 |
| 0x6A | 00a4:3619 | 15 | **ported** s156 |
| 0x6B | 00a4:3637 | 14 | **ported** s156 |
| 0x6C | 00a4:3757 | 8 | **ported** s156 |
| 0x6D | 00a4:38ff | – | empty |
| 0x6E | 00a4:3784 | – | **ported** s156 |
| 0x6F | 00a4:37d5 | – | **ported** s156 |
| 0x70 | 00a4:3826 | 5 | **ported** s156 |
| 0x71 | 00a4:38bd | – | **ported** s156 |
| 0x78 | 00a4:3908 | – | **ported** s156 |

## 7. Doors and camp (read s155, lane Q)

**Doors** (unit `tpov_00d6`; Curse's `tpov_0099`, `cotab-ecl.md` section 7 "Doors"). Every routine pairs with Curse's,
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
  each choice; View clears DS:8A88, which every pass of the loop sets (display flags, not play).
- **Alter** `tpov_00e1:2054`: Order, Drop, Speed, Icon, Level, Exit (no Pics or Animation choice); it first sets
  DS:67EB and DS:67ED to 1 (`sotsb-save.md` section 4). Level is the difficulty menu `tpov_00e1:1db0`
  (`sotsb-difficulty.md`); Icon runs `tpov_00ef:3dfc` with DS:7420 = 2 for the call.
- The sub-screens are read in `sotsb-town.md` section 2 (Magic `:1757`, Rest `:0ce7`, Fix `:2f86` ported s157, View
  `tpov_0100:0d0f`).

## 8. The fight's AI, turn menu and item handler (read s156, lane C)

Read in `sotsb13` against Curse's units (`cotab13`), routine by routine, and checked under emulation:
`tools/scripts/sotsb_ai_oracle.py` (run with `python3 -P -E`), private fixture `sotsb/program-v1.30/ai.json`
(300 cases per kind, 1800 in all), `SotsbAiProgramTests` (cast, worth, morale, item handler, Ready, menu line: all
equal, RandSeed included). Code: `MonsterAi.Sotsb.cs`, `FightMenu.Sotsb.cs`, `SotsbItemHandler.cs`, the SotSB item types
on `BaseItemTable` (`WithSotsbTypes`); every branch is taken on `Fight.Sotsb` (the kit's `Program` stays Curse's).

**The turn** `tpov_0089:089e` runs the AI `tpov_0090:000f` when the record's 0x1A9 is set, else the menu
`tpov_0089:0a05`.

**The AI** (unit `tpov_0090`, Curse's `tpov_005a` routine for routine):

| SotSB | Curse | Size | Differs |
|---|---|---|---|
| `:000f` turn | `:004b` | 481 / 512 | **no turn undead** (Curse's `:024b` is gone); otherwise the same steps |
| `:01f0` area test | `:02af` | 256 / 258 | no (DS cells moved) |
| `:02f0` should-cast | `:03b1` | 249 / 249 | no (spell table DS:449D + 16 × id: priority byte 13, targeted 14, area 15) |
| `:03e9` item use | `:04aa` | 347 / 353 | the scroll test (below); the no-item-use cell [DS:67C6] + 0x1CA = $4BE5 |
| `:0544` cast | `:060b` | 375 / 304 | **yes** (below) |
| `:06bb` step test | `:073b` | 503 / 634 | yes: SotSB's squares and effect ids (ported by lane B, section 4b "Moves") |
| `:08ce` step | `:09d1` | 1032 / 992 | **yes** (read s156 lane F3, decompiled whole again s160, the list below "The AI step"): SotSB's direction, the second-class stay test, the out-of-play / helpless end **before** the terrain check `tpov_0145:0c52(1, c)` and none after it (s160: the port tested after; the menu's Move `tpov_0089:1194` tests after the terrain, as ported) |
| `:0cd6` move / attack | `:0db1` | 1103 / 1094 | no: the bandage `tpov_0151:35cb` = Curse's `tpov_00ed:335f`; the missile / melee choice as Curse's |
| target list `tpov_0151:2b70`, search `tpov_00c9:3bf1` | `tpov_00ed:25e0`, `tpov_008d:3e44` | 416 / 296, 552 / 485 | **the lure** (below) |
| cast `tpov_00c9:2558` (AI and menu) | `tpov_008d:276d` | 555 / 362 | **yes** (read s160): the list pick `tpov_0100:3b5a` when no spell is given, the camp-only refusal (DS:44A8 + 16 × id = 0), with ai = 0 the redraws; casting time DS:44A9 + 16 × id div 3: 0 → `tpov_0113:1403(&done, 1, ai, spell)` and the actions end (`tpov_0151:2dec`); else the begins-casting line, combat +0 = spell, +3 − time (1 when not above it), and **the caster back into the turn order** from its slot DS:8F4A: each next slot whose creature has a higher initiative, or an equal one and 1d2 = 1 (rolled only then), moves up one; the caster takes the slot reached; DS:8F4A − 1 (`Fight.PostponeSotsb`, `SotsbFightLoopTests`; run whole s161: `sotsb_round_oracle.py --postpone`, 1000 cases, private fixture `round-postpone.json`, orders of 1–0x47 with frequent ties, all three outcomes, `SotsbPostponeProgramTests` equal: the order from the caster's slot, DS:8F4A, every combat record, RandSeed). A full order of 0x48 (s162, 300 more cases): a caster that walks to slot 0x48 reads slot 0x49 = DS:8F4A–8F4D (offset: the slot counter and DS:8F4B; segment: the game bytes DS:8F4C / 8F4D, 0x41 / 0x09 at a new game) as a creature, never nil: what lies there decides (below the caster: it stops; equal: one more 1d2; above: the stray pointer into slot 0x48 and the caster written over DS:8F4A–8F4D). An original bug, fixed: the port's walk stops at slot 0x48 (`original-bugs.md`). Curse re-picks the creature instead |
| `:1125` finish, `:1197` keys | `:11f7`, `:1269` | 95, 248 | no (keys: 2 quick magic DS:8E14, space, `-` Alt-X `tpov_00c9:3e2d`) |
| `:12ac` morale | `:137f` | 397 / 438 | **yes** (below) |
| `:1439` weapon worth | `:1535` | 267 / 318 | **yes** (below) |
| `:1544` readying | `:1673` | 1286 / 1368 | **yes** (below) |

- **Cast `:0544`**: nothing, **and no dice**, unless the combat record's byte +0x16 and cast allowed (+1) are both set
  and the creature carries no Feeblemind (`tpov_0151:28c8(c, 0x44)`). The combat record is **23 bytes** in SotSB (the
  fight start `tpov_0097:09bf`: GetMem(0x17)) and sets +0x16 = 1 for every creature (`CombatRecord.SotsbMayCast`,
  kept apart from PoR's 22 bytes; `Fight.Run` sets it until SotSB's fight start is ported). The list is the memorised
  bytes of slots **1..0x4A** (0x1F..0x68; slot 0 is not read, as Curse's; ours reads it since s239); an **empty list clears +0x16** (the creature is
  not looked at again this fight) and returns, still with no dice. Then Curse's: 1d7 passes, priority 7, 6, …, up to
  three tries of 1d(count), for an NPC (0xFF &gt; 0x7F) or with quick magic, and enemies left (DS:87CC[side]); the pick is
  cast by `tpov_00c9:2558` (ai = 1). Pending spells: the s50 fix (original-bugs.md).
- **Morale `:12ac`**: the first removal `tpov_0145:144b` is an **empty routine** (Curse removes four effects), and
  fleeing removes nothing (Curse 0x4A / 0x4B, which are SotSB's movement effects). The movements compared are SotSB's
  (`tpov_00c9:2ae2` the fastest enemy and the creature's own, both through `tpov_0151:25ea`,
  `FightRules.SotsbMovement`). The rest is Curse's: DS:87E2 the morale value, DS:8E13 the enemy HP %, the morale cell
  [DS:67CA] + 0x58C ($7EC6), the surrender `tpov_0145:12e5`.
- **Weapon worth `:1439`**: Curse's sum with **no type-0x55 branch**, and 0 when the hands used (0x199) plus the
  weapon's are **above 2** (Curse 3).
- **Readying `:1544`**: only the **weapon's** hands come off 0x199 at the start (Curse also the off hand's); the toggle is
  SotSB's Ready `tpov_0100:1c0f`, the recalculation `tpov_0151:2141`, the attacks left `tpov_00c9:0df9`; the panel
  `tpov_0151:0c8f` draws only while DS:8E28 is set (Curse's DS:75FF), so `EquipWeaponCotab`'s redraw rule holds.

- **The lure (effect 0x5B)**: for a carrier of 0x5B the enemy list `tpov_0151:2b70` puts the creature DS:8E23 (a far
  pointer) first, and the target search `tpov_00c9:3bf1` takes the list's first without dice on its first try when it
  is that creature; otherwise Curse's 20 tries of 1d(count). `FightState.SotsbLure`; nothing sets DS:8E23 (s160: its only two
  accesses are compares, `tpov_00c9:3d17` and `tpov_0151:2cd8`), so the lure never acts (0x5B is the Cloudkill cloud's effect id). **Under the oracle s156 lane F3**: `sotsb_round_oracle.py --acquire` (`:3bf1` run whole on a real map, the lure set; 1000 cases equal, `SotsbMovesProgramTests.The_ais_target_search_matches_tpov_00c9_3bf1`). It tests targets with `:1144` (trigger 1 only): `MonsterAi.CanTarget` now takes SotSB's test (Curse's also runs the attacker's trigger 0). The pick's search range `tpov_0113:0ee1` is compared in `--pick` (s156).
- **Bodies**: the cure target test `tpov_00c9:1b5d` takes a square of ground 0x1E or 0x1C (SotSB's body and petrified
  body; Curse's 0x1F), the status set {6, 7, 8} as Curse's; Aim's walk `tpov_00c9:302d` has the same test (read s160: ground 0x1E or 0x1C, the last matching body entry).
  `CombatMap.IsBodyGround`.
- Spell 0x53 is Dimension Door in SotSB too (83, `sotsb-spells.md`): the player's aim passes "creature target = spell ≠
  0x53" (`TargetPick.Sotsb`); the AI never picks it (its AI priority, DS:449D + 16 × 0x53 + 13, is 0; s160), so
  Curse's never-chosen rule is not needed.

**SotSB's item types** (`BaseItemTable.WithSotsbTypes`, set by `SotsbFight.Kit`, `SotsbRecalc` and a SotSB module's
`ItemTypes()`): arrows are type **0x1E** and bolts **0x0C** (Curse 0x49 / 0x1C) in the equipment slots 11 / 12
(`FightRules.Equipment`) and in Ready; a scroll is **type 0x27, 0x28 or 0x49** (`tpov_0113:6440`; no SotSB type has base
slot 11–13, Curse's slot test never matches), in `FightSpells.IsScroll` and the AI's item pick.

**The turn menu** `tpov_0089:0a05`, its line `:0d63` (`FightMenu.Sotsb.cs`):
- Words (Pascal strings at `tpov_0089:0cfa`): "Move " when +6 ≠ 0, "View Aim ", "Use " when the item count 0x160 ≠ 0,
  "Cast " when a memorised byte of **slots 0..0x4A** is not 0 (slot 0 counts here), +1 ≠ 0 and $4BE5 = 0, "Quick Done",
  and "*" while the debug flag DS:67EF is set (no key handles it). **No Turn.** The menu routine `tpov_016b:03c9`
  (colours 13, 10, 15). **The menu routine** (read s156, lane Z; not Curse's `tpov_0104:03d8`): Escape returns 0;
  Return the lit entry's hotkey (0x0D when it has none; with the mouse on, DS:A603, the click's own rules); with two or
  more entries the extended Left / Right (0x4B / 0x4D) **and the digits '4' / '6'** move the lit entry DS:8A61 (one
  entry: '4' / '6' return as the extended key DS:33ED + key when extended keys are allowed, else as the digit); **','
  and '.' do nothing**; space returns; a letter (upper-cased) returns only as a shown entry's hotkey (the lit entry
  follows it); with extended keys allowed the digits 1–9 and '\' return through DS:33ED + key as extended keys (1 End,
  2 Down, 3 PgDn, 4 Left, 5 0x20, 6 Right, 7 Home, 8 Up, 9 PgUp, '\' 0x37: Curse's table); any other extended key
  returns as itself (scan code, the flag set). The set constants: CS:0389 (space, 0–9, A–Z), CS:03A9 (1–9, '\').
- Keys: extended keys kept are the set CS:0x0D23 {0x10 Alt-Q, 0x13 Alt-R, 0x1E Alt-A, 0x2D Alt-X, 0x32 Alt-M}; any
  other extended key, the cursor keys too, is read again: **no stepping from the menu line** (Curse's cursor keys step).
  The loop ends on a key of CS:0x0D43 (those, space, A C D M Q T U V Y). Q: quick (`:19c1`) and the AI turn; M Move
  (`:1194` with 0x20); V View `tpov_0100:0d0f`; A Aim `tpov_00c9:37db`(…, 1, 0, 1, 0xFF); U Use `tpov_0100:136a`
  (DS:8A61 = 2); C Cast `tpov_00c9:2558`(…, 0, 0); D Done `:1614`; space: party to manual; **Alt-A as Alt-Q** (all
  quick, +3 = 0x14; also DS:8F4A − 1, the slot being played: the same slot runs again); Alt-M quick magic; Alt-X `tpov_00c9:3e2d` ("That doesn't
  work"). Y ends the actions and T does nothing, but no entry has those letters: the menu routine returns only the shown
  entries' hotkeys, so both branches are dead (not play). `FightMenu.SotsbMenuKey`.

**Ready** `tpov_0100:1c0f` (`ItemCommands.Ready` with SotSB's types): Curse's / PoR's order and messages ("It's Cursed!",
"Wrong Class", "already using " + name, "Your hands are full!" unless DS:67E7 = 5 and 0x1A9 ≠ 0), arrows 0x1E with
slot 11 taken, bolts 0x0C with slot 12. Kind &gt; 0x7F runs the item handler after the change.

**The item handler** `tpov_0100:1a23` (Curse's `tpov_00af:1b04`; `SotsbItemHandler`), on the current creature DS:7D38,
the kind byte's low 7 bits: 0 DS:8DB8 = 1 and `tpov_0145:0423` → the item-effect routine DS:89C6 (`tpov_00a4:3908`,
ported below); 1 readied the fifth-level magic-user slots 0x14B doubled, unreadied rebuilt from the magic-user level
(0x116 + 0x11D × `tpov_0164:0d6b`) as the gains DS:544D + 7 × level of levels 9..L, then the memorised spells of class 3,
level 5 past the slots forgotten (the count's unset local fixed, original-bugs.md); 3 and 5 the ability recalculation
`tpov_0145:16c0`(0) (ported below, `SotsbAbilities`); 9 unreadied effect 0x17 removed; every other kind nothing (Curse has 13). One routine for View's Items page and the fight: the Client's Ready runs it
when the host has a SotSB kit (`TradeContext.SotsbItemRules`), else a magic item's Ready is still refused.

**Use** `tpov_0100:27b6` (Curse's `tpov_00af:2478`): the same, with the scroll's spell list `tpov_0100:3b5a`(…, 1, 7) for
type 0x49 and (…, 1, 2) for 0x27 / 0x28 (`SotsbItemHandler.ScrollListKind`; the lists `tpov_0113:0b3e` modes 7 / 2, a
bundle's pieces / the scroll itself, titled CS:3B1D / CS:3B13: sotsb-spells.md section 4) and the read test on SotSB's class
routines (`tpov_0164:0c4d` / `:0ca3`: human = race 6, six classes walked; `SotsbItemHandler.CanReadScroll`; failed:
"oops!" CS:27B0 through `tpov_0151:173f`(1, DS:7DD5 + 1)), the spend `tpov_0113:647f` (sotsb-spells.md section 4). Run under
`sotsb_ai_oracle.py` (kind use, the cast and spend trapped) in and outside a fight (`SotsbAiProgramTests.Use_…`: the
fight's `FightSpells.UseItemNow`, outside `CampCast.UseItemSotsb`, s157). The readying `:1544` is not.

**Ported s156 (second pass)**, all under the oracle (`sotsb_ai_oracle.py` kinds body, lure, equip, use, ability,
effect; 300 cases each; `SotsbAiProgramTests` 15 / 15):
- **The item-effect routine** `tpov_00a4:3908`(removed, item, creature): DS:8DB8 = 0; readied, the item's effect 0x3D
  added (`tpov_0145:1235`(1, 0xFF, 0, id): removal runs the handler, param 0xFF, no minutes; no handler call, unlike
  Curse's 0x93 outside a fight); unreadied, the first with that id removed (`SotsbItemCalls.ItemEffect`).
- **The ability recalculation** `tpov_0145:16c0` (`SotsbAbilities`): Curse's `tpov_00e3:18d9` with an item of kind 3
  as Strength 18/00, effect 0x71 as Strength 21 (Curse's 0x92 by its code is gone), seven classes and the table DS:4CA9
  (carried in `rules/levelStats.json` `classLevels`, `FightKit.SotsbClassLevels`); two original bugs fixed (the
  Constitution sum's unset local, 0x3E added again).
- **The AI step** `tpov_0090:08ce` (Curse `:09d1`): the stay test of an unarmoured magic-user also needs its second
  class not active (`tpov_0164:0d6b`); after the step a creature out of play or helpless (`tpov_0151:0e75`) has its
  actions ended, **then** the terrain check runs and nothing is tested after it (s160; `Fight.SotsbAiStepping`,
  `SotsbAiStepOrderTests`). The rest is Curse's `:09d1` on SotSB's cells (stay test, flee facing DS:89D9, the five
  tries through `:06bb`, the flee `tpov_00c9:0d3b`, the row table DS:032C, the block counters DS:59C6 / 59C7, the
  free attacks `:0902` and the move `:06f7` only while +6 ≠ 0). Run whole s161: `sotsb_round_oracle.py --aistep`
  (1000 cases, private fixture `round-aistep.json`) on a real map with the finish, direction, step test, flee, target
  search, facing `tpov_018b:0ab9`, free attacks, move `:06f7` (with its guards) and helpless test as they are, the
  attack and the terrain check trapped (logged with the mover's initiative, movement and in-play byte):
  `SotsbMovesProgramTests.The_AI_step_matches_tpov_0090_08ce` equal (log, combat records, positions, status,
  counters, target, RandSeed), helpless before the terrain, out of play from a free attack or a guard, fled and not
  fled at the edge (the flee's result ends the step either way, as the port's `done`); s162: 394 of the cases give
  the mover class 5 (+0x6C) and body armour readied (+0x16D set) or carried unreadied, the stay test's armour branch
  (equal). One difference fixed: the
  finish's guard `tpov_0151:2e3b` (also the Done menu's Guard) sets +7 and prints its line only when combat +0x10 is
  0 (`Fight.Guard`). Its direction is SotSB's `tpov_0151:38c8` (call at `:0a07`; s156 lane F3:
  `MonsterAi.MoveStepCotab` took Curse's, now `CombatMap.DirectionTowardSotsb`).
- **Move** `tpov_0089:1194` (Curse `tpov_0057:0b26`): no movement test in the loop (the prompt stays until Return,
  Escape or D, or the turn ends; Curse leaves at movement 1); DS:8E22 = 1 while it runs; Escape undoes as Curse's
  (`:10a0`). Its line (read s156, lane Z; DOSBox-X: the same pixels as the Client's) is the menu routine with extended
  keys, the prompt "Move/Attack, Move Left = " (CS:115F) + movement / 2 in the prompt colour and the one word " Done"
  (CS:1179) lit: D or Return (its hotkey) end the move; the cursor keys and digits step; "Flee:" (CS:117F) and "can't go
  there" (CS:1185) as Curse's.
- **Done** `tpov_0089:1614`: Curse's menu (Guard, Delay, Quit, Bandage, Speed; Guard is `tpov_0151:2e3b`: the actions
  end, +7 = 1 and the line only with combat +0x10 = 0, s161; Curse's `tpov_00ed:2833` and PoR's 0x3226 have no such
  test, s162) except Delay, which moves the creature to
  the end of the turn list DS:8E2A and lowers its count **DS:8F4A** (lane B's `Fight.Delay`); Alt-Q / Alt-A lower
  DS:8F4A too.
- **Aim** `tpov_00c9:37db` (Curse `tpov_008d:3b25`), **ported s156 lane X** (`FightMenu.SotsbAim`,
  `FightMenu.SotsbAim.cs`, `SotsbAimTests`): (result 7 bytes: creature, +4 / +5 its square; done; attack mode;
  creature target; range 0xFF from the weapon: ITEMS +0x0C − 1, none 1; 0 / 0xFF → 1). The list `:353b` is the area
  search (range 0x7F) **filtered** by `:1144` (`FightMoves.CanTargetSotsb`; Curse skips during the walk); `:3610` starts
  on entry 1 and steps only for N / P (wrapping): **no step byte** (Curse re-steps on an unused key). The menu `:2c85`:
  "Range = n" in attack mode: the path `tpov_0186:03e3` from the aimer to the **menu's square** / 2 with the arena's
  +6 set (walls ignored); the panel when there is a creature; Target when that distance is within range and the
  square's **allowed byte** is set (1 on a list entry; after a walk the walk's own; **the creature-target byte is not
  tested here**, only by the walk), in attack mode also not the aimer and, with a ranged weapon (`tpov_0151:3466`),
  ammunition (`:34fd`) and no adjacent enemy (`:2b70`) unless throwable (`:34a9`); the menu routine `tpov_016b:03c9`
  with extended keys allowed (`:2c85` passes 1). **Corrected s156 lane F3** (disassembly `:390e` and the oracle
  below): `:37db` tests DS:8A62 (the routine's extended flag) before its keys, so **every extended key does nothing**:
  Down, '2', keypad '+' and the other cursor keys and digits are read and dropped (lane Z's "Down = Prev" came from
  the byte alone); Left / Right and '4' / '6' move the lit entry inside the routine. One machine artifact not ported:
  after such a key whose byte is N, P or T (Down 0x50, keypad '+' 0x4E) on a menu with no creature, Aim reads the
  square of a nil pointer (slot 0). Keys: N, P (each `:3610` call flies the cursor `tpov_0151:1a5e` from the old
  entry's square to the new one's, its own at the start); M the walk `:302d` from the menu's square, then: a target
  taken → T with the walk's creature and square (DS:8A61 = 4), else DS:8A61 = 3 and the menu goes on with what the walk
  left (on Escape no creature on the starting square, with the allowed byte of the last square walked); T stores the
  candidate and its square, done := 1, in attack mode `:2e7c` (done := 0 when `:2b73` refuses; `:0f46` true → the
  combat-record clear `tpov_0151:2dec`; else `:1638`, the missile choice and the attack `:16c7`); C centres; 0 restores
  the view. **The loop leaves on a key of the set CS:0x37BB {Escape (0), Return, E, T}**: a Target ends the aim whether
  or not the attack was made (Curse's rebuilds the list and goes on). `:2e7c` is SotSB's since s156 (section 4b "Aim's
  attack"). **Original bug fixed** (original-bugs.md): after a walk left by Escape, Target can be offered with no
  creature (and T attacks nothing): here no creature is offered only when squares are allowed.
  **Ported s156 lane F3** with the walk (`FightMenu.SotsbAim` / `SotsbWalk`), under the oracle:
  `sotsb_round_oracle.py --aim` (Aim run whole on a real map, the menu routine scripted by the keys a player presses,
  `:2e7c` trapped), private fixture `round-aim.json`, 1000 cases equal (`SotsbMovesProgramTests.Aim_and_its_walk_match_tpov_00c9_37db`:
  menus, Target shown, cursor squares, range lines, panels, flights, triggers, attacks, done, result).
- **The cursor walk `tpov_00c9:302d`** (Aim's M; read s156 lane F2, ported s156 lane F3, `FightMenu.SotsbWalk`):
  arguments (creature, scratch, range, attack mode, square allowed, creature target, var allowed, var done, var
  result, x, y). DS:8E21 = 1, the cursor DS:8E1F / 8E20 = (x, y), the result cleared, the arena's +4 / +5 = 1, step 8
  (none), DS:90AA = 0. Each round: the cursor steps by the direction tables DS:1A91 / DS:1A9A, clamped to 0..49 and
  0..24; the square read (`tpov_018b:0483`: terrain, slot); allowed = the path `tpov_0186:03e3` from the creature
  reaches it (walls block; in attack mode "Range = " path / 2 on row 23, else the row cleared); the creature there is
  the slot's, or on a body square (terrain 0x1E / 0x1C, slot 0) the last body listed on it (DS:8692 + 7k); none → its
  panel cleared, else its panel (`tpov_0151:0c8f`). Not allowed when path / 2 is above the range or the terrain's cost
  (DS:1A9E + 4t) is 0xFF; with no creature, unless squares are allowed; with one, when the target test `:1144` fails or
  creatures are not allowed, and in attack mode when it is the creature itself or a body, or with a ranged weapon
  (`tpov_0151:3466`) no ammunition (`:34fd`) or an adjacent enemy (`:2b70`) and not throwable (`:34a9`). The menu
  `tpov_016b:03c9` with extended keys, after the prompt "(Use Cursor keys) " (CS:301A), has **one word**: "Target"
  (CS:300E) when allowed, else "Exit" (CS:3015) (no Center). So (the s156 `[?]` settled): Return gives the one word's
  hotkey, T on an allowed square and E elsewhere; the letter T works only on an allowed square and E only elsewhere;
  Escape always; with one word Left / Right and '4' / '6' come back as cursor keys. T (or Return there) → done = 1,
  the result (the creature or nil, the cursor square), the arena's +4 = 0, DS:90AA = 0, back; the cursor keys 0x48,
  0x49, 0x4D, 0x51, 0x50, 0x4F, 0x4B, 0x47 (and the digits through DS:33ED) step 0–7; Space and '5' (0x20) redraw and
  centre (step 8); E or Escape → done = 0, the result cleared with the start square, back; any other key no step.
  The Client (`CombatScreen.DecideCursorSotsb`): those keys, the one word. **DOSBox-X s156 lane F3** (save made by
  `sotsb_test_save.py` from B: script 16, 15,11 S; M, Down, Up into the fight; Epona's Aim): rows 23–24 of Aim's menu
  (Manual lit), the walk on the aimer's square ("Range = 0", "(Use Cursor keys) Exit") and one step onto an enemy
  ("Range = 1", Target) equal the Client's pixels (0 differing at 320 × 200); Down at Aim's menu changed nothing
  (extended keys dropped); Escape from the walk came back with **Target offered and no creature** (the original bug
  above; the Client, fixed, shows no Target there). The Items page from the turn menu's U opens on Use in the Client
  (DS:8A61 = 2; `tpov_016b:13ee` does not reset the cell) — read s173: the page `tpov_0100:136a` reads DS:8A61 (`:16e8`) before its only write (`:19f5`), and none of the cell's writers (xrefs, sotsb13) lies between the turn menu's U and the page; not seen on DOSBox-X (the DOS party had no items).
  Spells and item spells from the menu take SotSB's pick `:1fa1` (`FightMenu.SotsbAimSpell`): a spell with several
  picks asks for each (Exit ends them), as `:1fa1` does; the program's two lines are ported (s173): CS:1F74 "another" (`CombatMsg.AlreadyTargeted`)
  and CS:1F8A "the caster" (`CombatMsg.SotsbCannotTargetSelf`, `FightNotice.SotsbCannotTargetSelf`).
- **View `tpov_0100:0d0f`** (read s156, lane X; `FightItemScreens.ViewEntriesSotsb`): Curse's entries and keys with
  SotSB's tests: Spells over slots 0..0x4A; **Trade without the status-1 clause** ((NPC 0xFF &lt; 0x80 or out of play),
  money, not a fight); the money word "Deposit " in mode 8 (vault), else "Drop " (same key D: DS:8A61 := 1, `:3616`,
  `:063a`); Heal `:3cda` (paladin: class 0x6C = 3 or old level 0x11B &gt; 0 with `tpov_0164:0d6b`; not a fight; status 0;
  no effect **0x6D**) and Cure `:3d3f` (cures left 0x6D ≠ 0); I `:136a`, S `:3b5a`, T `:328f`, H `:3dc0`, C `:3eea`;
  the page redrawn after I, S, T (CS:0CEF). The money drop `:3616` asks "How much " + coin + "will you deposit? "
  (CS:35F3) in mode 8, else "will you drop? " (CS:3606); `tpov_013c:0a94` adds the coins to the pool DS:87AC in modes
  1, 6 **and 8**. The Client's vault View is `Venue.Vault` (mode 8: "Deposit", its question, the pool).
- **Heal `tpov_0100:3dc0`** (read s156, lane Z; `SotsbPaladin.Heal`, `CharacterView.SotsbHeal`): the redraw
  `tpov_0151:3031`; the pick `tpov_0151:36a2` from DS:7D3C with "Heal whom? " (CS:3D97); none → the page `:0041`; else
  the heal `tpov_0145:21bf`(0, 2 × (byte 0x114 + byte 0x11B × `tpov_0164:0d6b`), target): false → name + " is
  unaffected" (CS:3DB1), true → name + " feels better" (CS:3DA3), on row 24 (`tpov_0151:16e3`); then
  `tpov_0145:1235`(0, 0, 0x5A0, 0x6D, paladin) (1440 minutes, param 0, no removal handler) either way. Curse's shape.
- **Cure `tpov_0100:3eea`** (read s156, lane Z; `SotsbPaladin.Cure`, `CharacterView.SotsbCure`): the redraw, the pick
  with "Cure whom? " (CS:3EA3); sick = any of the **four** ids DS:1B3E..1B41 (0x1F, 0x22, 0x2B, 0x2C; the temple's
  list; Curse tests six) on the target (`tpov_0151:28c8`, DS:90AB the loop cell); healthy: `tpov_0151:173f`(0, 0, "is
  not diseased" CS:3EAF, target), the yes/no `tpov_016b:1885`("cure anyway: " CS:3EBF, colours 13, 10, 15) and
  `tpov_0151:1827`; not Y → the page. Y or sick: DS:87DC = 1, the four removed (`tpov_0145:00a6`(nil, id, target)),
  DS:87DC = 0; the paladin's cures left 0x6D − 1 when above 0; unless the paladin has 0x6E, `tpov_0145:1235`(1, 0, 0x2760,
  0x6E, paladin) (10080 minutes, its removal runs the handler); the line: sick, the **target's** name + " is cured"
  (CS:3ECD); healthy, the **paladin's** name + " cures the healthy" (CS:3ED7).
  **Under the oracle s156 lane F3**: `tools/scripts/sotsb_paladin_oracle.py` (both routines run whole, the pick and the
  question answered, the heal `tpov_0145:21bf` run), private fixture `paladin.json`, 800 cases equal
  (`SotsbPaladinProgramTests`: removals with the lock, effects added, lines, hit points, cures left). The helpers,
  read s156 lane F3: `tpov_0151:16e3`(text) copies the text into a string[40], clears row 24 (`root:1ee9`(0x18, 0x27,
  0x18, 0)), prints it at column 0 in colour 10 (`root:575d`), waits (`root:5ff7`) and clears row 24 again (Curse's
  `tpov_00ed:172c` shape). `tpov_0151:173f`(pause, row, text, creature): in a fight (DS:67E7 = 5) the panel window
  (0x17..0x26, from the row) with the name (`tpov_0151:185c`) and the text wrapped below it, else the text window rows
  17 (18 with DS:8DB4) .. 0x16 with the name and the text; then, with pause, the wait and `tpov_0151:1827`. Heal and
  Cure call it with no pause. `tpov_0151:36a2`(var creature, all, exit, prompt): the member pick on DS:7D3C's list from
  *var (shown with `tpov_0151:07c4`): the menu routine with extended keys, the prompt + words "Exit" (CS:3673, when
  exit), the menu's first argument 1 in modes 2 and 6, DS:A601 = 1 in modes 0 and 2 (restored after); Down (0x50,
  extended) the next member (wrapping to the head), Up (0x48) the previous (the head wraps to the last; with the mouse
  on, DS:7D38 or DS:8A5B), E (not extended, with Exit shown) none; Escape (the menu's 0) clears the pick when Exit is
  shown and the loop goes on (no Exit: nothing). The loop runs until a key of the set CS:3679 = {Return, Escape, E, S}
  (decoded s171, sotsb13; Escape never arrives as 27, and the menu answers Return with the lit word's hotkey), so S
  (or Return on Select) ends with the pick, E (or Return on Exit) with none; SotSB's Down / Up for moving.
  The Client's `MemberPick.Run` is that pick (SotSB DOS: Down / Up, Return on the lit word, Escape only with Exit, s171,
  `VenueTests`; Home / End stay the Client's member keys, decisions-log s157).
- **Items `tpov_0100:136a`** (read s156, lane X; `ItemsEntriesSotsb`): Ready; Use (in play, $4BE5 = 0, mode 2 or 4 or
  a fight with +2; **not mode 3**, Curse's takes it); Trade ((NPC &lt; 0x80 or out of play), not a fight; no status-1
  clause); Drop ("Deposit" in mode 8); Halve (&lt; 16 items); Join; Sell ((NPC &lt; 0x80 or out of play) in a shop); Id
  (shop); no Exit word. The menu is `tpov_016b:13ee` (the item list menu). Use `:27b6` itself: lane C's notes above.

**The Items page's Drop in mode 8** (read s156 lane F3, `tpov_0100:136a` D): after the let-go test `:10c1`, "Your " +
the item's name (`tpov_0151:0438`) + "will be left in the vault" (CS:1331) in the box (rows 0x15..0x16, colour 14),
the pause `root:5ff7`, no question; the item copied (0x43 bytes, GetMem) onto the end of the treasure list DS:87C8
(DS:87CE walks to its last node; next nil) and taken off the member (`tpov_0151:151b`); the member's own copy of a type
0x49 item gets +0x3F..+0x42 cleared first (freed after: nothing kept, not copied). Elsewhere: "will be gone forever"
(CS:134B) and "Drop It? " (CS:1360). Its word is " Deposit" (CS:12E4) in mode 8. Client: `CharacterView.DropOnPage`
(the vault's `TradeContext.Treasure`, written back to `vault.dat`), `ItemsPages.SotsbDeposit`.
The step's callees: ported with SotSB's moves and run under the round oracle's move kinds (lane B, section 4b "Moves").

**The fight screen's palette** (DOSBox-X s156, lane Z: the fight start of script 16's assassins, save B at 15,11 S):
SotSB **does not swap EGA colours 0 and 8** for its fight (PoR's START 0x3729 and Curse's do): the ground shows colour 8
dark grey, the panel, row 23 and row 24 colour 0 black, the cursor box's right columns and bottom row colour 8. The
Client's `CombatScreen.Palette` skips `SwapGrey` on SotSB; row 24 (the turn menu, Move's line, Aim's two rows) then
equals DOSBox-X's pixels (0 differing, script compare at 320 × 200). Icons: the load `tpov_0195:01cf` recolours a
CPIC picture's two poses after the load (mask from colour 0) through `root:3fd8` from DS:19A4 (identity) to DS:19B4
(identity, 8 → 0) while DS:6816 is set (the display type: `root:23e5` sets it from the start-up letter DS:64E0, 'E' EGA → 1,
'T' Tandy → 2, else 0 CGA; read s157), and keeps 13 (no PoR 13 → 8); the party build `tpov_00f8:09ca`
does the same to the merged head and body before the colour bytes (`CombatArt.SotsbIcon`). So the art's colour-8
outlines are opaque black. With both, the 7 × 7 map window equals DOSBox-X's except the two cursor cells (the first
mover differs by the random initiative). The frame (SotSB's blue pillars, the Client's red braid) is the art lane's.

**The missile's pictures** `tpov_00c9:2872` (read s156, lane Z; `FlightAnimation.MissileSotsb`): by SotSB's item
types, 0x42, 5, 7, 0x0C, 0x1E one arrow picture (cell 0x0D + block by direction), 10 ms; 2, 3, 6 COMSPR 3's four frames
(`tpov_0151:1a11`(0x10)), 50 ms; 0x1C, 0x1D COMSPR 8 (cell 0x15, two pictures), 10 ms; others COMSPR 7 (0x14), 20 ms;
the flight `tpov_0151:1a5e`(delay, frames, …). Curse's group COMSPR 4 (0x55, 0x56) is gone.

The View and Items screens `tpov_0100:0d0f` / `:136a` (sizes 828 / 1721 against Curse's 769 / 1409) were read
whole in s156 (lane X, "View" and "Items" above: their entries and tests against Curse's, `ViewEntriesSotsb`,
`ItemsEntriesSotsb`); sotsb-g9-gate.md:213-215 names `:0d0f` among the routines compared. Aim and the step's callees
are settled (above; section 4b).

## 9. The fight screen against DOSBox-X (s156)

The trap fight of map 16 (15,10, script 16's `L943C`), compared cell by cell: the frame `root:1dbd` (section 6 of
`sotsb-start-menu.md`), the panel and the menu line "Move View Aim Quick Done" equal once the Client stopped swapping
colours 0 and 8: SotSB's fight shows the symbols' 0 and 8 as they are, the panel and row 23 black, the map's ground
dark grey from its tiles (`CombatScreen.Palette`; the routine is not read: display, not play).

Finding **Y6**: the monsters' dark parts. DOSBox-X draws them solid black (the map holds 4,264 pixels of 0 and 124 of
13 against the Client's 2,798 and none); the Client shows the ground through them. SotSB's icon load and its draw
(Curse's `tpov_012a:01d0` recolours through DS:0B20 / 0B30) are not read; mapping CPIC's 13 to 0 changed nothing. Settled
by the 8 → 0 recolour (section 8 "The fight screen's palette"): the s157 demo compare below finds every monster cell equal.

**An aimed spell to its effect** (DOSBox-X s157, lane C): save C made by `sotsb_test_save.py` from B (script 16,
15,11 S) with Morgaine's (MU 9) first six memorised slots set to 15 (Magic Missile) in the scratch copy, loaded on both
sides; M, Down, Up, Return through the trap into the fight, every other member's turn passed with D, G (script: the
panel's name row against Morgaine's), then C, Return (the list's one row "Magic Missile (6)"), Aim's N (Next: Guy de
Valois, the nearest, on both sides) and T, both grabbed as 320 × 200 EGA frames. Rows 23–24 ("SPELL:MAGIC MISSILE",
Aim's words with Target lit) equal in every matched frame (0 differing). The caster's and target's cells, frame by
frame: the cursor box on the target, then (DOSBox-X only, one grab of ~60 ms) the caster in its attack pose
(`tpov_018b:0ab9(0, 1, direction, caster)` at `tpov_0113:163a`, the Core's `FightState.Posed`; no wait in the program,
the flight's view rebuild draws frame 0 next, so the ~60 ms is machine time and the Client holds it 0 ms: s158,
`sotsb-spells.md` section 16), the flight `tpov_0151:1a5e(30 ms, 4
frames)` (`:1690`): its first position equal to the pixel (63 of 63 sparkle pixels; a second cast, below, shows
the whole flight); the panel line "GUY DE VALOIS TAKES n POINTS OF
DAMAGE FROM MAGIC" (only the rolled digits differ: 20 / 22) with the two hit-mark frames on the target (31 of 31
pixels equal, same places), then the two burst frames in the same order (equal but for the target icon under them,
which faced the other way after different fight moves), then the next creature's turn. **Second cast, Manual and the cursor walk `:302d`:** M at Aim's menu, Up × 3
onto the Medusa 3 squares up, T: rows 23–24 ("(USE CURSOR KEYS) TARGET") and the panel equal on the walk's square (0
differing); the flight's sprite steps 8 pixels (a third of a square) per position on both sides: DOSBox-X's grab caught
the positions at y 99, 91, 67, 51, the Client's 115, 99, 91, 83, 75, 59, 51 (each grab samples about every 30 ms, the
steps are 30 ms), and every position both caught has the same sprite pixels (0 or 1 differing of 63); then the hit
marks (31 of 31 equal) and the burst (265 equal), the line "MEDUSA TAKES n POINTS OF DAMAGE FROM MAGIC", and row 23
cleared with row 24 back on the walk's line (equal). Found on the way: the fight's
Cast list took Curse's castable test, which refused a SotSB magic-user's spells, so Cast opened nothing; fixed
(`FightSpells.CotabCastList` uses `SotsbCanCast` on SotSB; `The_fight_cast_list_takes_sotsbs_castable_test`).

**The demo's NPC icons** (DOSBox-X s157, lane C): the demo (title menu D) adds Capet, Sieglinda and Averoes by
ADDNPC (3 × opcode 0x36 in `trace_demo`) and fights two red dragons. Both sides grabbed on Xvfb (`tools/scripts/sotsb_frame_cells.py grab`, then `lookup`) as 320 × 200 EGA
frames (DOSBox-X 75 s after D, the Client 90 s), every 24 × 24 cell of the 7 × 7 map window of each DOSBox-X fight
frame looked up among the Client's fight cells and their mirrors (facing): the first DOSBox-X fight frames (before
any move) have all 24 non-ground cells (the three NPC icons, both dragons, walls) in the Client's set; of 125
distinct DOSBox-X cells 46 are found, and every missed one holds a missile, a Lightning Bolt streak, an explosion or
the cursor box (the two demo fights draw different random spells and moves). Cell by cell in place, the first DOSBox-X fight frame against the Client's first differs only in the two cursor cells (Averoes's box colours, and Capet, who has the box in the Client and the same picture and facing under it). So the NPC icons (CPIC 0x4D / 0x4C /
0x42 with the 8 → 0 recolour), their poses and mirrors equal the program's. Not compared: Curse's recolour
`tpov_012a:01d0` (DS:0B20 / 0B30), with no SotSB use seen: names only (rule (b)), the frames above already match
cell by cell without it; the demo after its run goes back to the title in
DOSBox-X, the Client stays at the command line (`sotsb-start-menu.md`, not wired).
