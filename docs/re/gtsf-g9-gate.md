# Gateway to the Savage Frontier G9 gate: the open unknowns, sorted (s244)

Backlog step 7: nothing that changes play may stay unread. Every `[?]` of `gtsf-*.md`, `survey-gtsf.md`, the Gateway lines of `original-bugs.md`, `sound.md` and
`community-issues.md`, sorted as **play** (read, fixed or compared), **presentation or not play**, and **stale**. Model: `dqk-g9-gate.md`.

Result: **no known point that changes play is left open, and the game is Playable (s244).**

How far the proof goes, and it is less than the Dark Queen's: the program is Curse's grown further. Of its 1,077 routines
(`gtsf-routine-ledger.md`: 808 W, 269 N) 812 have a Curse partner and were laid beside it, 300 by script and 512 by eye; 265 have none: in units with rules they were read, the rest is sorted by its unit. The differences are ported and tested on the player's files; what is the same rests
on Curse's own proof. The direct checks now cover 960 script cases and 110 class calculations per DOS version. The executable review and the scope of
the comparison are in [the verification record](gtsf-verification.md).
The net under the late game: every instruction and every entry of all 26 scripts runs without a fault, with no CALL or PROGRAM unknown (`GtsfScriptSweepTests`).

## Play

| Point | Answer | Evidence |
|---|---|---|
| The random items of TREASURE | Curse's | read (`tpov_00cb:12c2`) |
| $4BE6, the overland | scripts write 0 there; encounters and ENCMENU test it as Curse. The first note said they did not: **corrected** | read, script 21, the overland walked in the Client |
| $4CF6 | the passage ahead; a script cancels the step with 0 | read (`tpov_0123:0000`) |
| Disease and Strength (GSF-B1) | an original bug, Curse's too: **fixed** | read, `GtsfSpellTests` |
| Loudwater's bridge (GSF-B2) | six guard posts beaten ask for -1 captains: **fixed** by a script patch | script 15, `GtsfScriptPatchTests` without and with it |
| Blank reward items (GSF-B4) | none of 492 item and loot records is blank | scan |
| Item kind 0x0E, another race's item | no item of the game has it: not carried over | read (`tpov_00c0:18d2`), scan |
| Effect 0x73 tests for 1, Curse for bit 0 | the item types have only 0, 1 and 128 there | read (`tpov_006a:2925`), scan |
| Knock on a door | the spell waits for the next rest; ours lost it: **fixed** | read (`tpov_00a3:071a`), `AreaLoopTests` |
| A member out of play at rest | finishes no spell: **fixed** | read (`tpov_00c7:08c7`, `:09b1`), `GtsfTownTests` |
| The constrictor, the endless special fight, the temple's poison cure | original bugs, **fixed** | `original-bugs.md` |
| Curse's $4CFF (the picture drawn again in a menu) and CALL $B200 | the program has both; no Gateway script uses either | read (`tpov_0116:1206`), all scripts |

## Seen in the Client

- Keyboard: title, song, the six characters, start menu, streets, overland, boat, shop, hall, temple, vault, camp (magic, alter, rest, mission), tavern fight with summary and
  loot, a fight in the maze, the ending from its script and back into play, saving and loading.
- Pad: creation with the name and the icon, walking, map, search, view, camp, a save, a fight. Mouse: camp, commands, walking, choosing a member, a fight's questions.
- s246, from edited saves, with the Amiga's art: the mended bridge at Loudwater with all six posts beaten (the fight with nobody left ends at once, the surrender follows), a maze
  fight left over the south edge (the script sends the party out; "has won" is the program's line as long as one member stands, `tpov_004d:0566`), areas 3 to 8, 14 to 16 and 18 to 20
  entered and walked, a wilderness fight, the fight under water.
- s247, targeted scenes on both DOS versions. Four separate statuette awards with the same party, gate with two and four, a save and reload, the victory branch into
  the ending, the ending pages and the return to area 1. The scripted jumps omit travel and the battle before the victory branch.

## Presentation or not play

- DS:A1CE and DS:A1D0, the debug menu's switches.
- Bytes 15 to 23 of the item types: no reader found in the program. Row 0 of the random items: the rolls start at 1.
- GSF-B5 (the invisible are attacked): the search for a target is Curse's; the player's case is not reproduced.
- The Amiga's art and sounds are imported (s246; `gtsf-art.md` section 3, `sound.md` section 17).
- DOS v1.00 is imported (s246, `gtsf-tables.md` section 7): v1.2's rules with its own words, scripts and monsters; seen in the Client at Loudwater's bridge.

## Stale (markers removed)

- Wall sets "at double size": one set of 210 tiles. The main save's names: `gtsf-save.md`. The overland's picture after a fight: tiles, no picture.
