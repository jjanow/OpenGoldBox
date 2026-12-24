# Death Knights of Krynn v1.10: the fight

Read s231 (lane F). DKoK's fight is Champions' (cok-combat.md) in Pools of Darkness's frame (pod-combat.md): only what
differs is here. "Compared" means `tools/scripts/dkk_fight_oracle.py` runs the program's routine and
`DkkFightProgramTests` gives the same answers, or `dkk_fight2_oracle.py` / `dkk_attack_oracle.py` with
`DkkFight2ProgramTests` (s232: every routine of `004b` and `004e`, the placement `0051:1aa4`, the choice of targets, the
attack); the rest is read, not compared.

## 1. The fight `tpov_004b:00ec`

PoD's `tpov_005f:010e`: team count, every creature's round start, the surprise cell $7ECB cleared, the turn order, the
turns (they stop once a side is empty), the end of the round. No death-throes list at the end. After it, if an age changed
(DS:C463), the ageing `004b:0264` (compared): race byte 0x20, age word 0x26, limits 1600, 1600, 325, 525, 525, 199, 120;
above it the creature dies (status 8), in the last ten years it is warned. Race 7 has none. Then the clean-up `004b:0000`.
Before the arena and placement (`0051:1e41`) the leadership `0089:4acf` (compared): every okay knight tries each okay party NPC with
Intelligence above 3: 1d100 below 20, 40 or 80 (order 1, 2, 3) plus 5 for each point of Charisma above 13. Order 0 leaves
the program's byte unset, here 0 (only enemy knights have it). The program shows the first pair on a cleared screen and waits for a key; ours shows
the same page in the fight's panel (`CombatChooser.Attach`, from `Fight.DkkLeadershipShown`).
The fight's end (`003b:1318`) clears the area cells DS:0852 to DS:0862, so also $7F72, the party's movement of the fight:
`AfterCombat.FinishCotab`. The movement itself (`00cf:1241`) is one formula, `FightRules.DkkMovement`, in fight and camp.

## 2. Round start `tpov_0089:0000` (compared)

Initiative 1d6 + the Dexterity reaction, at least 1, - 6 for a surprised side, 0 outside 0-20. Casting is off on a Stinking
Cloud square (probe `0102:0e33`, tile 0x1D). There is no sweep budget: the record has no sweep level.

## 3. Arena and placement

`0051:0892` (3D, compared) is PoD's builder with Champions' marked rooms; `0051:107e` (outdoors, compared) is PoD's, with the
river from $4BF3. The placement `0051:1aa4` (compared) is PoD's; in a duel only creatures in play are placed.

## 4. Attacks

The damage `0089:014f` and backstab `0089:27c1` (both compared) use the current thief level only: times
((level - 1) shr 2) + 2. A neighbour with effect 6 makes no free attack (`0089:0860`, compared).
Missile type 0x42 is an arrow (`0089:28a0`, compared for all 128 item types). A creature with bit 8 in +0x7B only "goes
down" (`0089:0230`). The whole attack `0089:1954` and the sweep `0089:0eaf` are compared. Helpless (`00cf:0e01`) is effect
0x1F, 0x34 or 0x35 only. Hit points in the program's record are bytes (+0xD6, +0x28); ours are wide.

The player's aim `0089:3888` with its list, step, menu and walk (`:36f2`, `:34b3`, `:2bee`, `:2f3d`), the attack from it
`:2dca` and the ally question `:2b81` are compared. Attacking an ally only stores the cell: nobody changes sides.

Yell `00c5:0000` (compared): offered to a kender (race 5) while DS:C4CE / C4D0, the yeller, is nil. After it the
computer's target search takes the yeller first (`0089:3cac`).

## 5. The computer

The turn `004e:0000` first looks for a target at the longest range. The item choice `004e:02b8` rolls but its call is gone, so
the computer never uses an item. The spell choice `004e:05d7` needs a caster part: the list by priority `004e:03ee`, ours with the first slot too (s239)
(compared), the first with a worth above 0 (`0089:3fd5` compared; the area `0089:44f8` and the pick `0089:1ff7` compared in s232), then 1d100 above 4 x (fighter +
paladin + ranger + knight levels) and 1d5 at most the priority. Morale `004e:1260` (compared): ((+0x3E and 0x7F) x 2) against the percent of
hit points lost, then the side's against $7EC6.

## 6. Turn undead `tpov_0089:119b` (compared)

Column: the better of cleric and paladin - 2, + 2 for deity 2, 9 to 13 count as 9, 14 up as 10, less $4CFF. Table DS:05A5, 11
bytes a row, row = +0x31. The count is rolled at the first undead: 1d6 + 6 when the entry is negative, else 1d12.

## 7. The five difficulty levels

Cell $4CF4, 1 to 5, 3 in a new game; set in the camp's menu (`0057:2045`). Only LOADMON reads it (`002f:0472`): a hostile monster's
hit points and maximum become value x (level + 1) shr 2, at least 1, so level 3 is the shipped value. It changes neither the
number of monsters nor the experience. Port: `DifficultyRules.ScaleMonster` from `CokEclMonsters.Level`; the LOADMON cases of
`dkk_ecl_oracle.py` run it for cells 0 to 6 and 255 and compare whole records (`DkkEclProgramTests`). The program keeps the low
byte of a scaled value above 255; the port keeps the whole.

## Duel and demo

DS:DB64 (Champions' duel) is only ever cleared and DS:8C50 is the demo switch from the command line, so no game sets either
(dkk-g9-gate.md). The placement cases set both together.
