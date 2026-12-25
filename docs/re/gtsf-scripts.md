# Gateway to the Savage Frontier v1.2: script handlers

What Gateway's scripts do that Curse's (docs/re/cotab-ecl.md) do not, read from `GAME.OVR` (step 7 lane A, s243). Handlers in `tpov_0040`, VM
core `tpov_0053`; addresses are unit:offset. Every handler not named here was compared with Curse's (`pairlist.py diff`) and does the same.
Records are Curse's 0x1A6 bytes: items +0x14D (next +0x2A), effects +0xF2, list next +0x189; current DS:77C0, head DS:77C4.

Code: `EclVm.Gtsf.cs`, `EclMemory.Gtsf.cs`, `EclPartyRules.Gtsf.cs`, `EncounterHost.Gtsf.cs`, `EclProfiles.Gtsf12`. Checked against the program under
emulation: `tools/scripts/gtsf_script_oracle.py` → `gtsf/script-oracle.json` → `GtsfScriptProgramTests` (marked **O** below); the rest is read, with
synthetic tests in `GtsfScriptTests`.

## 1. Party opcodes

- **32 FINDITEM** `:29bd` **O**. Operands: type, a, b, c. An item matches when (type = 0 or item 0x2E = type) and (a = 0 or (0x31 = a and 0x30 = b and
  0x2F = c)); matcher `:294f`. The six flags are cleared and "≠" set; a match by any member gives "=" instead.
- **40 DESTROYITEMS** `:361f` **O**. The same match. The first match of the whole party is unlinked (`tpov_00fe:1a22`), its owner alone is
  recalculated (`tpov_00fe:1081`, the twin of Curse's `tpov_00ed:0c20`), and the handler ends. Without a match nothing is recalculated. Flags stay.
- **41 ADDEP** `:3767` **O**. Who = operand 1's low byte (0 the current character, else all), amount = operand 2 as a word. Message, then for each member
  amount div (number of 0x109–0x10F above 0, signed), unsigned, added to the dword 0x127 if 0x196 ≠ 0. The division comes before that test, so a
  member without a level faults even when out of play.
- **3B SPELL** `:3038` **O**: slots i = 0–0x50 at 0x1E + i (Curse starts at the second); no match stores 0xFF, the member value is then the last member's.
- **2E DAMAGE** `:2b03`: operand 2 bit 0x80 takes the current character as the target instead of the member die (not rolled then), in the attack loop on
  every pass; dice count = operand 2 AND 0x7F. The rest is Curse's.
- **0F INPUTNUM** `:0a6e` gives operand 1 (the length) to the input routine; Curse never fetches it. Not carried over: the host's
  `InputNumber` has no length.

## 2. LOADMON and COMBAT

- **0B LOADMON** `:0469` **O**. For a record with 0x197 = 1: 0xF7 of 0x80 becomes 0xB1; then, with $4CF4 below 5, 0x1A4 and 0x78 each become
  value × ($4CF4 + 2) / 4 (low byte), and when either is 0 both become 1. The copies are made from that record. The engine keeps a value above 255 whole
  (wide HP). $4CF4 is 2 in a new game (`tpov_0067:010f`) and set in the camp's menu (`tpov_00ac:1557`).
- **24 COMBAT** `:1976`. No monsters (DS:9E91) and no duel (DS:9E7E): $4CFC = 1 → 0 and the vault `tpov_0044:0076`; else $7F6C = 1 → 0 and the shop
  `tpov_0050:070c`; else $7EE2 = 1 → 0 and the temple `tpov_004a:0eb1`; else the after-combat step `tpov_004d:1969`.
  The vault's entry is `ICombatRunner.GtsfVault`; until a runner has one, `EncounterHost` adds a diagnostic (`GtsfVaultMissing`).
- With monsters: $7EC1 below 0x80 is limited to the view distance as in Curse; from 0x80 it is the script's own distance, stored AND 0x7F. No
  big-picture load after the fight. The end stores DS:5D8A = 3 always and always redraws (`tpov_00fe:2f74`).
- DS:A1D0 ≠ 0 (a combat switch in the program's test menu `tpov_00a6`) makes COMBAT skip the fight; not carried over.

## 3. CALL and PROGRAM

CALL `:3150`. Raw ids and uses in the scripts:

| Id | Uses | Does |
|---|---|---|
| $0809 | 458 | a one-word menu that waits for Return (answer dropped), then the text window (1, 0x11)–(0x26, 0x16) cleared |
| $080C | 81 | a yes / no menu; 0 or 1 straight into $7F79, the window cleared, flags = compare of (answer, 1) **O**: "=" is no, "<" is yes |
| $080F | 26 | `tpov_00cb:0000(3)` **O**: the current character's coins changed up |
| $2E10 | 125 | Curse's view refresh |
| $C01E | 41 | a step forward |
| $C01A | 0 | the wall ahead read again, without a $4BE6 test. Curse's $C018 is no id here |
| $B200 | 0 | $03DE below 0x80: effect `tpov_017b:0000`; else music `tpov_0160:0027`, value AND 0x7F |
| $6803, $8000, $8001 | 0 | as Curse |

The coin change: for i = 0–3, while coin i (word 0xFB + 2i) ≥ rate i (DS:104C: 10, 10, 2, 5): coin i − rate, coin i + 1 one more, encumbrance 0x187 −
rate + 1.

PROGRAM `:349f`, operand's low byte, after the selected character is restored:

| Id | Uses | Does |
|---|---|---|
| 0 | 6 | the start menu `tpov_00b6:03b9`, without Curse's redraw after it |
| 3 | 2 | DS:5D96 = 1 (the area loop ends), EXIT |
| 6 | 0 | as CALL $080F |
| 8 | 1 | the ending's pages `tpov_00bd:03ab` and nothing else: no party reset, save question or halt; the script goes on |
| 9 | 0 | camp `:33af`, EXIT |
| 0x11 | 0 | the screen cleared |
| 0x12 | 1 | `:33f9` **O**: every member with HP ≠ maximum or 0x196 = 0 gets 0x196 = 1 and full HP (status 0x195 stays); "=" if there was one |

## 4. Memory

Special cells: $03B2 is a second address of $C04D (scripts use it 17 times); the rest are Curse's. View $7C00 + k where it differs, all **O**
(reader `tpov_0053:087e`, writer `:0c08`):

| k | Gateway | Curse |
|---|---|---|
| 0x14–0x19 read | 0x11 + 2(k − 0x14) | 0x15 and 0x18 only |
| 0x20–0x70 | read and write 0x1E + (k − 0x20) | write only, one byte further |
| 0xC5, 0xC7 | the last two coin words | the plain cells |
| 0xC9–0xD0 read | f × (0x111 + t) + (0x109 + t), signed, t = DS:038E (5, 0, 6, 2, 7, 1, 3, 4), f = second class active | 0xC9 only |
| 0x100 write | ≥ 0x80 clears 0x196; then value AND 0x7F: 1–7 → status 0x195 = 0, 8, 6, 5, 4, 3, 7 (below 0x80 too) | ≥ 0x80 only, 0x87 → status 7 |

## 5. Area loop

- Scripts 1 (new game) and 82 (demo) come from disk 2 (DS:6B4E = 2 at the start and at Begin); there is no ECL1.
- **One game mode.** DS:5D8A is 3 through the whole area loop, and a store to $4BE6 does not change it (Curse: 3 outdoors, 4 in 3D). The engine
  numbers this mode 4, since 3 has Curse's overland rules in the shared code. A save's byte is 3: the save codec must translate.
- 21 LOADFILES `:0de0` loads the map whatever $4BE6 holds, and has no big-picture load.
- **The overland** is script 21 with the maps 21 to 26 (number in $4C24). It writes 0 to $4BE6, then LOADPIECES 18, 2n + 8 and 2n + 9 from `8X8D6`. ENCMENU
  (`tpov_0040:21c0`) and the encounter (`tpov_0053:04e7`, `:05c2`) test $4BE6 as Curse does. The command line has no Area there; a move takes 12 hours (the script's own CLOCK, vector 0; the step adds its minute). The view
  is in `gtsf-art.md` section 4.
- Before a step `tpov_0123:0000` puts the passage ahead in $4CF6; a script that sets it to 0 cancels the step.
- Knock on a door marks the spell 0x9F, waiting for the next rest (`tpov_00a3:071a`), as every other cast does.
- No step sound in the loop.

## 6. Answered and open

- 27 TREASURE's random items are Curse's (`gtsf-town.md` section 6).
- The view refresh `tpov_011b:00be`: with $4D01 not 0 (the maze fights, scripts 27 and 28, which set the arena's centre in $4CFE and $4D00) no 3D view is drawn.
- PICTURE from 0x78 on is a big picture (`tpov_011e:08fb`). The ending `tpov_00bd:03ab` prints on rows 20 to 23, over the lower border.
- PROGRAM `:349f`: 0 start menu, 3 loop end, 6 coin change, 8 the ending, 9 camp, 0x11 clear, 0x12 puts everybody in play at full hit points. After the
  ending script 28 goes on to script 1 with $4D02 = 1. $4CF7 = 1 (under water) is set by scripts 2 and 82 only.
- ADD EP `:3767` says the whole amount on row 17, then waits.
- In a maze fight ($4D01 = 1) the last enemy down prints three lines, each with a key, and the fight goes on (`tpov_012f:0ffa`, `:12e7`).
- `[?]` DS:A1CE, DS:A1D0: debug switches.
