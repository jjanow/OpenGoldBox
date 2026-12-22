# Champions of Krynn (DOS v1.2): the start menu's party routines (survey for planning)

Status: **surveyed, not ported** (s221 lane G5). Read from the `cok12` Ghidra project (callees, sizes, decompiles of
K and I) and paired against Curse's v1.3 start-menu unit (`cotab13`, `tpov_00a7`, `cotab-start-menu.md`) by size,
order and call shape. The menu loop itself is `tpov_00a4:01b4` (`cok-ecl.md` section 7.13; `CokStartMenu`). No
game text is quoted. Sizes are Ghidra's function sizes in bytes.

## 1. The unit tpov_00a4 against Curse's tpov_00a7

CoK's unit is Curse's in the same order, plus routines at the end (K, I and their helpers) that Curse lacks. Same-size pairs (257c / 24ee, 3b0a / 3a25) are SAME or near; the rest are small variants by size.

| Key | CoK routine | Size | Curse partner | Size | Notes |
|---|---|---|---|---|---|
| C Create | tpov_00a4:06dd | 7839 | tpov_00a7:0752 | 7580 | same call shape: tpov_00db:1216 ×7 (dice) and tpov_00db:1285 ×9 (effect add) where Curse calls tpov_00e3:1381 ×3 / 13f0 ×13, the recalcs tpov_00f7:0722 / 08a6 / 0b9f / 0eab (Curse tpov_00af), the icon editor :408b, Train :4d9e, the roster writer tpov_009e:0bed (Curse tpov_00a1:0dfc), helpers :3c61, :4b3a, :5534 |
| D Drop | tpov_00a4:2668 | 290 | tpov_00a7:25da | 278 | adds the member test tpov_00a8:36cc and tpov_00e6:07ba; remove through :3b0a (Curse :3a25), two yes / no tpov_00fd:177f |
| M Modify | tpov_00a4:28fa | 3640 | tpov_00a7:2830 | 3454 | same helpers one for one: :257c ×3 (Curse :24ee), :278c ×6 (:26f2), :4808 ×4 (:46ba), :48e9 ×4 (:4793) |
| T Train | tpov_00a4:4d9e | 1940 | tpov_00a7:4d07 | 2476 | ledger: CHANGED-logic (shorter); helper :4b3a; class recalc tpov_00f7:0433 |
| A Add | tpov_00a4:37a2 | 872 | tpov_00a7:3648 | 989 | roster file routines tpov_009e:0453 / 0817 / 11e5 / 1989 (Curse tpov_00a1:0465 / 0a90 / 22a0 / 360a) |
| R Remove (helper) | tpov_00a4:3b0a | 343 | tpov_00a7:3a25 | 343 | same size; also run per member by the demo path |
| (icon editor) | tpov_00a4:408b | 1790 | tpov_00a7:3ec6 | 1787 | called from Create |
| K | tpov_00a4:5812 | 1103 | none | | knighthood order, section 2; helper :567f (215) |
| I | tpov_00a4:5cc7 | 1563 | none | | input devices, section 3; helpers :638d (583), :65d4 (495) |

Other routines of the unit: :003c (238, Curse :003c), :257c, :278c, :3c61 (224), :3d41 (223), :3e20 (505, Curse
:3c5b), :4789 (127), :4808, :48e9, :4b3a (444), :5534 (331), :567f, :638d, :65d4, :67c3 (5). Pairs for :3c61 / :3d41,
:4789 and :4b3a / :5534 against Curse's :3b7c, :45c1, :49e0, :4ae0 are not settled by name; what they do is on oracles
(`CokTrainingProgramTests`, `CokCharacterCreationProgramTests`).

## 2. K: a knight's next order (tpov_00a4:5812, helper :567f)

Offered with a current member while the training hall flag $7EA8 (or the debug flag DS:7140) is set
(`CokStartMenu.Enabled`). Read s221 G5 from the decompile:
- The member test tpov_00a8:36cc must pass; nothing happens when the knight level byte +0x100 is 0, or when it is
  positive and the order byte +0x5C is already 3.
- Order 1 → 2 needs knight level > 2, experience (dword +0x116) ≥ the dword at DS:3DFD and the six ability bytes
  (+0x10, +0x12 .. +0x1A) each ≥ the six-byte minimum table DS:0B7E. Order 2 → 3 needs level > 3, experience ≥ DS:3E64
  and the minimums at DS:0B84. The screen says which test failed (three messages; not quoted).
- When the member qualifies, a line with C and E (`tpov_00fd:03e2`) runs; C calls :567f, E or Escape leaves.
- :567f: with the experience below the table entry DS:3C65 + 99·(4 or 5, by order 1 or not) + 4·level (dword), the
  knight level drops by one, the HP byte +0x11B loses +0x11B / (level + 1), HP +0x62 loses that plus
  tpov_00a4:257c(7) (the Constitution adjustment), and +0x197 is clamped to +0x62. Then the order +0x5C goes up by one
  and the class recalc tpov_00f7:0433 runs.
- The orders are 1 Crown, 2 Sword, 3 Rose; creation (`:06dd`) starts a knight at 1. The HP byte wraps are kept only for
  the oracle (`CokTraining.Faithful`); in play HP is an int.

## 3. I: input devices (tpov_00a4:5cc7, helpers :638d, :65d4)

Offered without a current member (`CokStartMenu.Enabled`). A three-entry menu (`tpov_00fd:1368`), rebuilt each pass
from the config file named at DS:5C61 (read first: five lines kept):
- Entry 0 toggles DS:8986 (mouse). On: DS:8985 := 1, DS:8988 := 0, the mouse driver reset `FUN_0000_7430`; when it
  answers, the cursor shape (DS:8991 = 0x42F4 or 0x42B4 by DS:4B76, `FUN_0000_7537`), DS:8984 := 1, the range
  `FUN_0000_74f9(100, 0x27F)`, a position read `FUN_0000_74a2` (DS:8984 := x < 0x141), DS:89CE := 0, show
  `FUN_0000_7460`, then the config file is written (five lines and 14 values); DS:8989 / 898B / 898D / 898F := 0xA0 /
  100 / 0 / 0. Off: the file is written with the other set of values.
- Entry 1 toggles DS:89CE (joystick). On: the calibration :638d; when it keeps the flag, the file is written with
  seven pairs of values, the mouse hidden (`FUN_0000_7481`) and DS:8986 := 0.
- Entry 2: both off (keyboard): DS:89CE := 0, mouse hidden, DS:8986 := 0, file written.
- Escape leaves. :65d4 (495) and the file's format beyond the line counts are not read: machine setup, not play.
- Port note: this is machine setup, not play. The Client's own input settings cover it (keyboard, mouse and pad all
  work at once); the entry can open the Client's controls page or stay unbound (a presentation choice, settled by rule).

## 4. Planning

- Create, Drop, Modify, Train, Add are Curse's routines with CoK's record offsets and units; the Curse ports
  (`ShellCreate`, `ShellModify`, `ShellAdd`, `CotabTraining`, `CotabStartMenu`, `PartyMenuFlow.Cotab.cs` /
  `PartyMenuFlow.Add.cs`) are the starting point. Each needs its CoK differences read before reuse: Create (+259
  bytes; races, knights and the moons' effects through tpov_00db:1285), Train (CHANGED-logic, 536 bytes shorter), Add
  (117 bytes shorter: the roster file's form, `cok-save.md`).
- K is new and small (1103 + 215): one routine, one oracle (`:567f` is pure record arithmetic).
- I needs no rules port.
- In the Client today (s221 G4): these entries say "not in this build yet" (`PartyMenuFlow.Cok.cs`).
