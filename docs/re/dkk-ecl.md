# Death Knights of Krynn v1.10: the ECL VM (backlog step 5, G2)

What the program's VM does where it differs from Champions' (`cok-ecl.md`) or Pools of Darkness' (`pod-ecl.md`). Offsets `tpov_NNNN:off`
are the dkok110 project's (`survey-dkk.md` section 7); DS is paragraph 0x0BCE. Profile: `EclProfiles.Dkk110`.

## Wall slots

LOADFILES (21) and LOADPIECES (37) share `tpov_002f:0daa`, three operands each, low bytes. 21 is Champions': operand 1 not 255 or
127 and $4BE6 not 0 load map `v1` (`tpov_00f7:111b`, $4BC5 := v1, $7EC9 := 0); operands 2 and 3 do nothing.

37 fills the four wall slots k = 0..3 (DS:C078 + 4k: word 0 the set, word 1 the slot itself; 0xFFFF both = empty):

| When | Slot 0 | Slot 1 | Slot 2 | Slot 3 |
|---|---|---|---|---|
| v1 = 127 | kept | set 0 | kept | kept |
| $4BE7 = 0 or $4BE8 = 0 | kept | v1 | v2 | v3 |
| $4BE7 and $4BE8 not 0 (**two sets**) | v1 | kept | kept | v3 |

- 255 empties the slot named for that operand. In the two-set row 127 as v3 empties slot 3 too; in the row above it, 127 as v2 or v3 is
  loaded as set 127 (no test there). v2 is ignored with two sets.
- This is Champions' rule (`tpov_003e:0cf4`: v1 to slot 1, v3 to slot 3) with **v1 moved to slot 0** when there are two sets.

The slot loader `tpov_00f7:0ec5(slot, set)` ignores a slot over 3. It reads WALLDEF block `set`, copies it in pieces of 780 (0x30C) bytes to
the wall buffer DS:C066 + 780 x (slot + piece), piece 0 first, then stores set and slot in DS:C078's entry **of the first slot only**. A block of
no bytes, or more than 4 - slot pieces by its test `4 < bytes / 780 + slot`, stops the program with an error. So a set of 2,340 bytes
loaded into slot 1 fills the wall numbers of slots 1, 2 and 3, and a set loaded into slot 0 fills 0, 1 and 2. In the one-set row v2 and v3 are
255 in that case: their entries are emptied, the 780-byte pieces stay in the buffer.

The loader then loads the set's tiles into the tile slot of the same number (`tpov_0184:002f(slot, set)`: 8X8D block `set`, first tile 0x0D
for slots 0 to 3, 0 for slot 4) and the backdrop `BACK` block `set` into DS:C088 (`tpov_00f7:0e4e`), so the last set loaded gives the backdrop.
The file digit is chosen by the set, not by the disk byte, for WALLDEF and BACK in every slot and for 8X8D in slot 0: set 1 -> file 1,
2 -> 4, 3 and 4 -> 2, 5 and 6 -> 3, 7 -> 5. 8X8D in slots 1 to 3 takes the disk byte DS:98A2 (disk 5: file 1); the map loader too.

**What the scripts do**: every LOADPIECES of the 25 blocks is `n, 127, 127` with $4BE7 = $4BE8 = 1 set just before, so set `n` (1 to 7) goes
into **slot 0** (its three pieces cover slots 0, 1, 2) and slot 3 is emptied. The other rows of the table are never reached by them.

## 1. Memory: one byte per cell

Areas: $4B00-$4EFF (DS:8C2D), $7C00-$7FFF (DS:8C31), $7A00-$7BFF (DS:8C35), the script $8000-$9DFF (DS:8C39). The reader
`tpov_0041:0d85` and the writer `:0bc1` move one byte for an operand type below 2, else a little-endian word at a and a + 1; an
address without a case reads 0. The program's own accesses through the area pointers are single bytes. In `SAVGAMA.PTY` the
areas lie at 0x001, 0x401 and 0x801 (`DkkProfileTests.The_shipped_areas_go_in_and_out_unchanged`). Code: `EclMemory.Dkk.cs`; a host store above
255 into one cell is cut and counted (`ByteCellOverflows`). $4CF8 always reads 1; $4CF9-$4CFB are the moon phases, $4CFC-$4CFE their day counters.
A write to $4BE6 that changes it sets the game mode: 3 for 0, else 4.

## 2. The $7C00 view

Reader `tpov_0041:073a`, writer `:0a9a`, on the 436-byte record: `EclMemory.DkkView.cs`. Compared with the program: every cell on 160 records and the READ, WRITE, PLACE and STATUS cases (`DkkEclProgramTests`).

## 3. Opcodes

Dispatcher `tpov_002f:2a54`, code `EclVm.Dkk.cs`. The numbers are Champions' but for 1D WAITKEY, 1F JOURNAL, 22 YESNO, 23 CLEARTEXT, 27 TREASURE,
29 (nothing), 2C SOUND, 31 HMENUWIN and 3C SHOP, which are Pools of Darkness'. Results are written with the destination operand's type.

- IF-skip `tpov_0041:1b48`: see `EclOpcodes.BuildDkkTable`. 22, 23, 27, 29 and the menus skip the opcode byte only; 0C skips 3 of 4 operands.
- 0C SETUPMON has a fourth operand, the sides the monsters come from. 0E PICTURE: below 0x70 a PIC, from 0x70 a big picture (0x70 the overland), no heads.
- 24 COMBAT without monsters: $4D00 = 1 the vault, then $7F6C the shop, then $7EE2 the temple, else the after-combat step.
- 31 HMENUWIN prints the question DS:2BED at the text cursor, without clearing the window, then the menu. 34 CLOCK: amount, unit.
- 1D WAITKEY and 1F JOURNAL end in the menu helper `tpov_0041:1631` on one entry. JOURNAL clears the window first. 26 DELAY is 600 ms at every speed.
- Up and Down in a script's horizontal menu pick a member only while $4CF7 = 1 and the game mode is not 3 (`tpov_0041:1631`); Champions always picks.
- 38 PROGRAM: 0 the start menu (`tpov_0061:010b`; DS:8C5B then starts the area loop over), 9 the camp, with EXIT after it only while $4CF7 = 1; others nothing.
- 2D CALL: $2DCB view refresh `tpov_0041:1dd9`, $C01E step, $C018 wall ahead (only while $4BE6 = 0), $B203 a sound, $6803. The scripts use $2DCB, $6803 and $C01E.
- The view redraw `tpov_00ef:00a6` draws the overland while $4BE6 = 0 and $4CF7 = 1 (Champions' $4C38 is not used).

## 4. Party opcodes

`DkkEclRules.cs`. SPELL `tpov_002f:2177` looks through 74 slots of members with a caster part who are in play. ADDEP `:25f1`: the amount divided by the number of
classes with a level, for each member in play, then the can-train byte +0xC6 (`tpov_00cf:38c7`, seam `EclVm.DkkCanTrain`). LOADCHAR's removal bit never
acts (DS:DB60 is never set). ADDNPC `tpov_005a:1d02` is Champions'.

## 5. Monsters and items

The loader `tpov_005a:19a2` joins MON?CHA (0xD8 bytes) and MON?WIZ (0xDC) and clears the pointers (`DkkEclMonsters.Load`). TREASURE `tpov_002f:1933` adds steel, gems and
jewelry to the pool and makes each item from a 17-byte template (first byte 0xFF: none). SHOP `:28d2` empties the item list, keeps the money and clears the low three
bits of item byte 0x35.

## Area loop

`tpov_002f:2e06`, compared with the program on 237 made-up runs (`DkkEclProgramTests.Area_loop_matches_the_program`; `loops()` in
`tools/scripts/dkk_ecl_oracle.py`).

- The current member at the loop's top and at each pass of the script switch `:2d28` is the one EXIT puts back (DS:84BB), so a LOADCHAR in
  vector 4 is undone there. Champions does the same (`tpov_003e:3c28`, `:3b47`).
- DS:84B7 (files loaded) starts at 0, after a Load too.
- After PROGRAM 0's reset (DS:8C5B) nothing more runs: no step, no vector, no Look, no camp; the loop starts over. A reset in vector 4 still
  reads one command first.
- The camp leaves the previous mode DS:8C4F alone (save byte 0xA06; the three trace saves agree). The shop `tpov_003e:06f3` sets it to
  the current mode.

## Area names

s233. Neither the program nor the scripts hold a name per area (as in the other games). By Curse's rule (s87 / s119) the importer
writes our own short names (`DkkAreaNames`, at most 19 characters) where the script's own text, the text of the script that leads
there, or the Clue Book (1991; its map letters below) names the place. Read with `ecl.py --vm dkk list` / `dis`.

| Script | Name | Source |
|---|---|---|
| 16 | GARGATH OUTPOST | the opening: its text names the outpost (a new game's save row) |
| 17 | WILDERNESS | the overland: its text names each place it leads to |
| 32 | KALAMAN | Clue Book C; its text names Kalaman |
| 33 | VINGAARD KEEP | Clue Book D; its text names Vingaard's main street |
| 34 | CEKOS | Clue Book F; its text names Cekos |
| 35 | GARGATH OUTPOST | the outpost's vault: no map, from and to 36 only |
| 36 | GARGATH OUTPOST | Clue Book B; 17's text names it |
| 48 | CLERIST'S TOWER | Clue Book J; its text names the High Clerist's Tower (20 characters, one too long) |
| 49 | TOWER TUNNELS | Clue Book K; the tunnels dug under the tower, from and to 48 |
| 50 | DRAGON PIT | Clue Book L; 33's text names the Dragon Pit |
| 51 | THROTL KEEP | Clue Book E; 17's text names it |
| 64 | CERBERUS GRAVEYARD | Clue Book N; 17's text names it |
| 65 | KUO-TOA SLAVE SHIP | Clue Book I; its text names the kuo-toa, the slaves and the ship |
| 66 | QUAZLE | Clue Book H; its text names Quazle |
| 67 | TUREF | Clue Book G; its text names Turef |
| 80 | CERBERUS | Clue Book M; its text names Cerberus |
| 81 | DULCIMER | Clue Book O; its text names Dulcimer |
| 82 | VOICE WOOD | Clue Book P; its text names Voice Wood |
| 84 | CERBERUS | its text names Cerberus (loads map 80) |
| 96 | DARGAARD KEEP | Clue Book Q; its text names the keep |
| 97 | DARGAARD KEEP | Clue Book R; the second floor, between 96 and 98 |
| 98 | DARGAARD KEEP | Clue Book S; its text names the keep's top floor |
| 99 | DAVE'S CHALLENGE | Clue Book X; 17's text names it at the entrance |

Left unnamed on purpose (`Unnamed`; no place line in the shell, AREA n in a save list):

- 2: the unattended demo.
- 83: four places on one map: a farming village, a pirate ship, the fun house, the Father of Trees (Clue Book T to W).
