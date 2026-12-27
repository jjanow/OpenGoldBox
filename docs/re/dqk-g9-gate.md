# Dark Queen G9 gate: the open unknowns, sorted (s237)

Backlog step 6: nothing that changes play may stay unread. Every `[?]` of `dqk-*.md`, `survey-dqk.md`, the Dark Queen lines of `original-bugs.md`, `sound.md` and
`community-issues.md`, the Dark Queen code and the lane notes of s236 and s237, sorted as **play** (read, fixed or compared), **presentation or not play**, and **stale**
(answered before, marker removed). Model: `dkk-g9-gate.md`. Evidence: "oracle" is the v1.1 program run beside the port, "read" the program's code (file offsets in
`DQK.EXE`), "scan" all 47 scripts or all shipped data.

Result: **no point that changes play is left open, and the game is Playable (s240).**

- **The Effects rows: done.** `dqk_effects_oracle.py` ran once more in s240 (5,016 cases, 24 for each of 209 ids) and `DqkEffectHandlerTests` replays it: every id agrees in
  every case; 91, 117 and 124 by an oracle of their own. One difference is on purpose and named in the test: a drain that takes the last mage level leaves the program's
  count of spare spells unset, so it keeps mage spells at random (`original-bugs.md`); ours keeps none.
- **The live rechecks in the Client: done.** s239: keyboard, mouse and pad passes, the ending from its script, a square that asks $003D. s240: a fight past column 15
  (script 60, map 58, party at 17,12) and the cast list's level headings.

The ledger has no row at B, P or U: 758 rows, 666 W, 92 N.

## Play

| Point | Answer | Evidence |
|---|---|---|
| Script cell $003D: which map plane | the backdrop bits of the party's square (plane 3, bits 3 and 1), not the event byte. **Ours always read 0: fixed.** Nineteen compares in scripts 14, 15, 34, 46, 50, 52, 62 and 65: broken rests, the lava, the last levels | oracle `DqkGateProgramTests` (0x610E7), `The_games_map_answers_003D`; each compare run on squares of the shipped maps, `The_scripts_compares_of_003D_follow_the_square`. The chasm of script 65 falls as it should (`DqkLastLevelsTests`, s245); seen in the Client s248 |
| Jewels rolled 41 to 50 (Appraise) | Random(1500) + 250; Pools and Death Knights have 1250. **Fixed**, hers only | oracle, the value at every d100 roll (0x49B6C) |
| DAMAGE with a saving throw (0x4256C) | everyone or one at random: failed halves and made takes all, an original bug the notes described wrongly. Ours is right | oracle, 400 calls |
| The other cells with a rule, read and written | as ours | oracle (0x40B57, 0x40992), 1,601 traced instructions |
| The monsters of a fight: how many, whose side, difficulty, icons, the terrain's own | as ours; ours keeps the whole hit point product where the program keeps its low byte (wide-hp.md) | oracle, 150 fights (0x43042, 0x42CBC, 0x419CE) |
| TREASURE, the way ahead, a step's minutes | as ours: one minute a step, ten while searching | oracle (0x423E7, 0x40483, 0x43B26) |
| Movement at a map's edge | wraps at the map's own size | oracle `DqkTownRulesProgramTests` |
| The opcode rows "same `[?]`" | each handler read or compared; CLOCK, 1E and 40 are used by no script, CALL only 1 and 2, PROGRAM only 0, 3 and 9 | oracles, trace, scan |
| SETUPMON's fourth value | the side the fight starts on | read (0x43071), `PodSetup.Extra` |
| Texts past the 40-byte slots | three instructions have a text after a long one, all VMENU, whose prompt is copied first: nothing is lost | scan, read (0x42151) |
| Item kinds (effect byte 0x38), record 0x81's doubled slots | 0x81 is the ring of wizardry (item 236): level 5 mage spells doubled, forgotten when it comes off. Kind 2 does nothing | oracle, 300 items (0x5E2A7) |
| The slot page with the deity's and the moon's spells | as ours | oracle, 300 members (0x44EEB) |
| Scribing from a bundle, the rest for it, the scroll that is left | as ours | read, `DqkTownTests.A_spell_is_scribed_from_a_bundle_by_resting` |
| The second bolt type 0x4A with the renumbered types | the program uses 0x0C and 0x4A too | read (0x0A7C2, 0x5E515), oracle |
| Neacail's byte 0x18D | the program and ours give the saved 0x30; no byte of the shipped party differs | program run on his record; `DqkHostTests`, now asserted |
| A new game's reset | 0x3819C and 0x37DE1: the same cells as `PodStart` with `NewDqk` | read |
| Alignments and class codes | DS:0563, a row a class, + 17 for dwarves; creation makes each class | oracle `DqkPartyRulesTests` |
| Spell 135 against 95, the scroll's weight 1 against 25 (DQK-B2) | both cast the same; the weight only weighs. The player's report itself (the scroll as armour) is not reproduced and its cause unknown | read (0x5ED25), tried in the original (s236) |
| Old age after a fight (DQK-B18) | the mourners are counted from 0, no fault in the page | read (0x2252F), oracle, played test |
| Saving throws of levels 19 to 21, the knight's level 18 | the program's numbers stay (decided s236) | decisions-log.md |
| Seams that do nothing | every hook and delegate Pools' fight and host have filled is filled for a Dark Queen game too (259 compared in a running fight); no "not ported" note in 98 monsters times 3 parties | the seams: one observation by reflection in s237 at `67a0a9b1a`, not repeatable from the repo; the fights: `DqkFightTests.Every_shipped_monster_fights_to_the_end` |

## Presentation or not play

- The status panel (rules-1992.md section 4) and speaker packing (sound.md section 16.1) are traced. The title song's pause is in sound.md section 16.2.
- Colour 0 behind the 3D view; the case of texts; DELAY's unit; German hot keys (listed in dqk-program-tables.md section 6); names of program texts matched by likeness.
- LOAD's "Game not saved" question: one camp's save answers for that camp, in the program too (0x47B9F).
- The library's text decoder, the compiler, the copy protection's headings: no rule.
- DQK-B8's colour: the ready flag is compared; a hall that teaches none of the ready classes turns it off.
- DQK-B12: a player's report about the original that nobody has reproduced; no routine read so far explains it. DQK-B10 and B11 are explained by the scripts and walked in the
  running game (s245, `DqkLastLevelsTests`): from the Abyss to the queen, the tower, the last stand, the citadel, the ending and out to the world map in one go, fights won by a hook.
- s248, Client from short saves along that route. Checked the bell, the fall and stairs, the mirror and hall, both lifts, the palace and the
  south gate to the world map. The optional five-headed dragon at the tripod also opened into combat. See `DqkFightViewTests` for the controls,
  marks and spell timing.
- `survey-dqk.md` keeps the legend for its first reading.

## Stale (markers removed)

- The six GEO header bytes (three wall sets, three backdrops), DS:CA05 (saving, loading and the start only), the layouts of ITEM.DAT, ITEMS.DAT, the MONCHA tail and the saves.
- s236-K: the 19 ids run under Death Knights' numbers (gone), her area shapes, robe and moon in the casting level (s237 D).
- Ledger: 17 rows marked `[?]` because their partner was not found: ours are compared, so the partner no longer matters.
- DQK-B7 (robe scrolls) and B17 (the sixth member's data): ours reads the right byte, and keeps members apart.

## Rows that stand on reading and a live screen, not on an oracle

Loops of menus, whose parts are compared: Memorize 0x453E3, Scribe 0x45613, FIX 0x47280, the shop 0x4BF44, the vault 0x4C1F0, the temple 0x4D3A6, taking an item 0x4AEDE, what
is left 0x49B1C, one Death Knights character 0x33CE2. Each has a live caller and, but for 0x49B1C (four tests for 0), a test on a loaded game.
