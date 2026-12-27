# CoK G9 gate: the open unknowns, sorted (s228)

Backlog step 4, G9: nothing that changes play may stay unread. Every `[?]` of `cok-*.md`, `survey-cok.md` and the CoK
code (about 220 lines at the start, many the same point), and backlog step 4's follow-ups ("G6 done s227", "G5
leftovers", "Still open"), sorted as **play** (read, fixed or matched), **presentation** or not play, and **stale**
(answered before s228). Model: `sotsb-g9-gate.md`. Evidence: "read" is the v1.2 program decompiled (`tpov` unit:offset),
"scan" is all 22 scripts or all shipped data searched, "oracle" is the program run beside the port.

Result: **no point that changes play is left open here**; CoK's Restoration (what the party tools' FIX DRAIN
rests on) is a rule too and is lane T's item, not settled by this gate. One original bug was found and fixed (CHKPARTY's movement).

## Play

| Point | Answer | Evidence |
|---|---|---|
| CHKPARTY's selectors (`cok-ecl.md` 7.2) | the scripts ask $7CA5 (block 32, three times) and $7D1B (block 80 at 8869, the minotaur escape); the program answers $7D1B with nothing, so the escape always failed. **Fixed**, `original-bugs.md` | scan; oracle with the fix off (`CokEclPartyProgramTests`); the shipped block run both ways (`CokEncounterHostTests.The_flight_from_the_minotaurs_…`) |
| Recalculation after shop, trade, appraisal | `tpov_00e6:0d20` runs before and after the copy of a bought item (`tpov_004a:034c`; paying does not recalculate), on the receiver of a traded item (`tpov_00a8:2178`) and then on the giver in the items loop `:17f9`, after every appraisal pass, Exit too (`tpov_00b3:1929`). The port does the same | read, beside Curse's |
| Status 9 | no program code sets it; the ghasts' record (MON3CHA block 58) ships with it, brought in by effect 0x4C (Sir Lebaum, handler 76) | read, scan |
| Triggers 8 and 0x16 at a fight's start | `tpov_005e:1c58` runs 8, then 0x16. Class 0x16 runs no effect, so the order cannot matter | read, `tpov_00db:057c` |
| Baaz and Sivak | a Baaz takes the weapon (effect 0x43, `tpov_0065:1dc5`), with that one line and no stone words; a Sivak has no effect record | read, scan; `CokEffectsD8Tests` |
| Item power above 0x38 | `tpov_005b:04b2` judges it as the power less 0x17, Use casts it as it is. The port does the same (`MonsterAi.UseItem`): it is only a computer-played member's choice, 26 items the party can find, none a monster's | read, scan |
| PROGRAM 0 | the start menu again, as a training hall; the scripts also use 9 (camp) and 3 (block 57, does nothing) | scan; `CokProgramProgramTests` |
| Moons | no script writes a phase or a day counter; no Intelligence 15 test exists (all eight readers of the robe read); Memorize counts the moon bonus afresh on each pass, and spells stay when it ends | read, scan; `CokCampProgramTests` |
| Clock carry's callers (`tpov_00af:0459`) | the clock and the rest time; the second is an original bug, fixed before | read |
| Records 0x126–0x12A, 0x141, 0x5F | nothing reads them (0x126–0x12A is class 2's unused slot row; a cleric's special spells are counted by deity) | read, scan |
| +0xE7 = 0xB3 | a member an effect took over; stays on its side after an attack on allies | read |
| Two sprites with id 14 in SPRIT2 | the program's loader root:724e takes the first, as the import does | read |
| PIC, CPIC, SPRIT disk | all by the disk byte DS:5782, as banked | read |
| Hall squares of scripts 16 to 18 | there are none: 16 is a meeting on the overland map, 17 the outpost menu's entry, 18 the pass's first entry. Each sets $7EA8 before PROGRAM 0 | scan |
| Faerie Fire (spell 79) | its routine `tpov_00ba:42de` is a bare return: it adds nothing | read; `CokSpellEmptyRoutineTests` |
| Knight orders | 1 to 3, a new knight starts at 1; K and Train match | oracle `CokTrainingProgramTests` |

## Stale (answered before s228, markers removed)

- $4BC7 = 3 after the caravan fight: each round adds a minute (`tpov_0058:0b6d`); `walk_fight_addep` replays 304/304.
- Ranger slots, the creation tables, the thief race rows, the magic resistance level (the casting level), DAMAGE's two
  extra instructions, the rest clock's tick (twelve an hour): ported and on oracles.
- 51 effect rows "stub, then Curse's handler" and two spell rows: every id runs a checked port (`CokDispatchTests`,
  `CokEffectsAreaProgramTests`). The 26 ledger notes "via SotSB" are about pairing, not about play.
- Area loop, DS:883A / 883B removal (unreachable), CoK's ADDNPC loader, module recalculation tables (s227).

## Presentation or not play

- The yell's frames and row, effect 71's bolt, "FALLS" lines, status line `tpov_00e6:2d75`, view redraw `tpov_0102:00ba`,
  the 3D composer, moon icons, icon slot DS:72EB, temple list names, the lost held item's "OverLoaded" line.
- I on the start menu (`tpov_00a4:5cc7`): mouse and joystick setup. The start menu's J and View's debug Ready.
- v1.1 compared with v1.2 (survey-cok.md, DOS program comparison). v1.2 bounds the cursor on a short page
  and handles the new runtime's allocation callback. The rules base stays v1.2.
- Other lanes': sound (S), the Amiga version (AS, AA).
- Curse's own leftovers in the same backlog list (`008d:2231`, `005d:1c3b`, the sprite flag) are not CoK's.

## Small items closed with it

- A missing ECL, GEO, MONnCHA or WALLDEF file is a warning at the import (`PorImportReport.Warnings`; the Client prints it on
  its error stream). A damaged DAX file's message names the file (`DaxFile`).
