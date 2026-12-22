# Death Knights of Krynn: party rules (DOS v1.10)

Recalculation, training, creation, Modify and the hall, read from the program (s231 lane R) and checked under emulation.
Champions' routines are the base (`cok-party.md`, `cok-rules.md`); this page has what differs. Record offsets are the 436-byte
record's (`dkk-records.md`); "caster n" is the caster part, which classes 2, 6 and 0x0E (fighter, thief, fighter / thief) lack.

Oracle: `tools/scripts/dkk_party_oracle.py MODE` (modes recalc, train, create, modify, ability) runs the routines on
random records and writes `tests/fixtures-private/dkk/program-v1.10/MODE.json`. Tests: `DkkRecalcProgramTests` (900 records),
`DkkPartyProgramTests` (1600 train, 400 create, 400 modify, 600 ability cases), all equal.

## 1. Recalculation

LoadChar runs three steps: the statistics `tpov_00cf:0e46`, the abilities `tpov_00c5:16d8(0, record)` and the class step
`tpov_00e5:050b`. On the shipped party (`CHRDATA1-6`) they give back every stored byte (`DkkShippedPartyTests`).

- **No old classes.** The record has old levels (0x4D) but no routine here reads them.
- **Movement** `tpov_00cf:1241`: base 0x2F, readied armour, load (above 512, 768, 1024: 9, 6, 3), then effect 0x27 x 2, 0x2A / 2,
  9 x 2, and for side 0 the byte of cell $7F72. The stored byte already counts the effects, so the sheet doesn't apply them.
- **To hit** 0x1F: the best of the class rows; + 1 for deity 3, and for deity 6 on a dwarf (races 3, 4).
- **Attacks** 0x57: fighter, paladin, knight 3 halves from level 7, 4 from 13; ranger 3 from 8.
- **Slots** `tpov_00e5:0000`: cleric; knight from 6 and not of the Crown; paladin from 9; ranger from 8 (druid and mage lists);
  mage by robe. Eight mage levels, seven cleric. Nothing without a caster part.
- **Saves** `:08ff`: the best of the current classes, 90 bytes a class.
- **Thief skills** `:0b3d`: level row + race row + (first five) Dexterity row; items add nothing.
- **Highest level** 0x30 is worked out last, from the current levels.
- **Abilities** `tpov_00c5:16d8`: the paladin counts as a warrior for exceptional Strength and Constitution.

Code: `CokRecalc.DkkR.cs`, `CokAbilities.cs`, tables `KrynnTables.Dkk`.

## 2. Train, orders, hit points

- **Limits** (`tpov_0061:43b6`): the race's table DS:82D4 (8 x race + class). `tpov_00cf:38c7` ("able to train") asks each
  class below 18 for its next level's experience and that limit; the answer goes to 0xC6 after Create, Train, an order change and a gain of
  experience, and colours the name.
- **Experience rows** `:382c`: cleric 0 or 1 (deity above 4), fighter 2, knight 3 to 5 by order, ranger 6, mage 7 or 8 by robe,
  thief 9, paladin 10.
- **A spell to learn** when the mage's level rose, or the ranger's did and is above 8. Rows DS:8189 + 0x50 x (2 White, 3 Red) + 10 x
  spell level + 1..10, for the eight levels with a slot.
- **Hit points** `tpov_0092:3193`: as Champions'; the paladin rolls and adds Constitution as the fighter. Gain 0 takes a level
  away and also brings the maximum under `:3454`, the most the levels allow (mean over the classes).
- **Order change** `:4da1`: when the experience is short for the level in the new order, level - 1; below level 10 the knight loses rolled
  HP / (level + 1) and the Constitution bonus, from 10 on 2.

Code: `CokTraining.DkkR.cs`.

## 3. Create and the starting kit

- Experience 210,003 for one class, 105,002 for two, 70,001 for three, then trained as far as it goes. 500 steel, none rolled.
- Class list by race DS:7423 (15 bytes each), alignments by class DS:7618, ages DS:748C.
- Ranger and cleric / ranger get effect 0x69, the paladin 0x2D. A new knight is of the Crown.
- Cleric's first spells DS:81E3; the mage knows 0x0A, 0x0B, 0x0C, 0x0F, 0x10, 0x12, 0x13 and gets more at levels 3, 5, 7 by robe
  (`CokTraining.DkkCreationSpells`).
- **Kit** `:4bea`, by the first that fits: knight; fighter, ranger, paladin; thief; cleric; mage. Item template ids DS:058B + 4 x row + 1..4
  (a cleric / thief's first item DS:059C). Each is readied, except template 0x5B, which keeps the template's byte. The item count 0x7C
  becomes 3 whatever the kit held.

Code: `CokCharacterCreation.DkkR.cs`. The kit bytes are in `rules/recalc.json` from s231 on: a module imported earlier needs a new import.

## 4. Modify

`tpov_0061:25d4`: allowed only while the experience is one of the three starting sums. A race 3 paladin's Charisma stays
17. Paladins have 18/xx. Keys typed on the name field go into the name. The lowest hit points are `:42d4`, the highest
`tpov_0092:3454`.

Code: `CokCharacterModify.cs`.

## 5. The hall and Add

- The menu `:010b` is Champions' (hall cell $7EA8). When Drop or Remove leaves nobody, the start-up `tpov_0065:08ad` runs.
- **Roster files** `tpov_005a:0abc`: `NAME.PC` (216 bytes), `.WIZ` (220, if a caster), `.JNK` items, `.EFF` effects.
- **Add** `:343c`: from these files or Champions' characters. Refused: the same name and random byte 0x61 as a member, a seventh
  PC, a ninth member, a fourth ranger. No paladin and evil rule.
- **Knights** `:4ea4`: the program offers "Change" even to a knight it has just called unqualified (`original-bugs.md`); ours doesn't.

The demo (DS:8C50, from the command line) and its Begin with an empty party are not ported.

Code: `CokStartMenu.DkkR.cs`, Client `PartyMenuFlow.DkkR.cs`, `DkkRosterFiles.cs`; test `DkkHallFlowTests`.

## 6. Common routines

- Helpless `tpov_00cf:0e01`: effects 0x1F, 0x34, 0x35 (DS:455A); Champions also has 0x33.
- A cast spell `:17c4` keeps its slot with bit 7, to be learned again at the next rest; Champions empties the slot.
- `:2c33` (caster level) belongs to lane E2, the fight's distances and messages to lane F.
