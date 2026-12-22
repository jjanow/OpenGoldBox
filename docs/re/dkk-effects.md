# DKoK v1.10 effects

Death Knights of Krynn v1.10: the effect handlers of `tpov_0068` (ids 1..121, table DS:BE7E + 4 x id; 78, 81, 85, 90, 100, 104 in
`tpov_00a3`) and the effect engine `tpov_00c5`, read against Champions v1.2 (`cok-effects.md`). Which routine an id runs:
`dkk-program-tables.md` section 1. Core: `EffectHandlers.Dkk*.cs`. A handler gets (var creature, node, removed).

## 1. Every id

"= CoK n": the CoK routine of id n on DKoK's record. **Bold ids mean something else than in CoK**: an effect id written for CoK (a spell row, a
monster file, a class list) must not be used for them. "carrier" = the creature with the effect, "current" = DS:A2C2 (the one acting),
"other" = the carrier's target (combat record +0x0A). "Flags" = record 0x7A, "type" = record 0x7B. "Stops X" = when the pending effect is X, it
and the damage become 0 (`:006d`; X = 0: always).

| Id | Runs | What it does |
|---|---|---|
| 1 | = CoK 1 | morale + 5, attack roll + 1 |
| **2** | own | in a fight, not removed: other saves (type 1) or is stunned: effect 6 for 3 minutes, no removal call |
| 3 | = CoK 3 | snakes: param less the carrier's attacks; actions end |
| **4** | own | not removed: current with flag 1: attack roll - 7 |
| 5, **9**, 12, 14, 16, 19, 24, 38, **40**, **43**, **44**, **46**, **51**, 55, **56**, **61**, **82**, 91, 102, 109, 113, 116, **119**, **120** | empty | nothing of their own (12, 14, 38: the ability recount when they go) |
| **6**, 27, 31, 52, 53 | = CoK 27 | the carrier's actions end |
| 7 | = CoK 7 | the weapon's own blow; only in a fight |
| 8, 45 | = CoK 8 | current's alignment 2, 5 or 8: save + 2, attack roll - 2 |
| 10 | = CoK 10 | cold: damage half, save + 3 |
| 11 | = CoK 11 | charm |
| **13** | own | AC and rear AC - 2 |
| 15 | = CoK 15 | every 10 minutes 1 damage down to 1 hit point |
| 17 | = CoK 17 | Shield: AC at least 0x39, save + 1, Magic Missile (15) does nothing |
| 18 | = CoK 18 | 30%: stops 0x0B, 0x35 |
| 20 | = CoK 20 | not removed, fire: damage half, save + 3 |
| 21 | own (CoK 21 +) | in a fight: silenced (record bytes +1, +2 = 0); a spell being cast is lost and the actions end |
| 22 | = CoK 22 | slow poison ends |
| 23 | = CoK 23 | Spiritual Hammer |
| 25 | = CoK 25 | invisible: not removed and current without 0x18: target blocked, attack roll - 4 |
| 26 | = CoK 26 | in a fight: other with flag 0x80: attack roll + 1 |
| 28 | = CoK 28 | mirror image |
| 29 | = CoK 29 | damage less a quarter |
| 30 | own (CoK 30 -) | in a fight: coughing; recalculated, then AC and rear AC - 2 with no floor |
| **32** | own | not removed, carrier with flag 0x40 and without 0x18: target blocked, attack roll - 4 |
| 33 | = CoK 33 | blind: attack roll, AC, rear AC, save - 4 |
| **34** | own | Dispel Evil, in a fight, not removed: other with flag 1 that fails a save (type 4) is gone (status 8) and effects 4 and 0x22 leave the carrier; else it resists |
| 35 | = CoK 35 | confusion, only in a fight (0x23, 0x6F, 0x4D are the same ids) |
| 36 | = CoK 36 | attack roll and save - 4 |
| 37 | = CoK 37 | blink: in a fight, initiative 0: target blocked, attack roll -1 |
| 39 | = CoK 39, nothing on removal | haste: a year older once; attack rate and movement x 2 |
| 41 | = CoK 41 | normal missiles miss, only in a fight |
| 42 | = CoK 42, nothing on removal | slow: attack rate and movement halved |
| 47 | = CoK 47 | current with flag 4: attack roll - 4 |
| **48** | own | AC and rear AC + 1; save + 1 unless the spell's save type (table byte 9) is 4 |
| 49 | = CoK 49 | prayer |
| 50, 54 | = CoK 50, 54 | cold and fire shields' save + 2, the other element x 2 (54 tests the wrong cell, DS:9AA5, for "saved") |
| 57 | own | AC and rear AC - 4; **every saving throw of the carrier is a 1** (section 3) |
| **58** | own | Mind Blank: stops 0x0B, 0x23, 0x34, 0x3D, 0x6F |
| **59** | own | globe: a spell below level 5 does nothing |
| **60** | own | Iron Skin: AC and rear AC + 4 |
| 62 | = CoK 62 | Constitution 20: 1 hit point an hour |
| 63 | = CoK 63 | minor globe: below level 4 |
| 64, 86, 88, 69 | = CoK | poison (save 0), poison (save - 2), paralysis of a race above 1, paralysis; only in a fight; no poison death for type 8 |
| **65** | own | electricity: damage 0 |
| **66** | own | hit only by a weapon of + 3 or by race 7 of level 4 up; else damage 0 |
| **67**, **68** | own | drains 1 / 2 levels of other (section 4) |
| **70** | own | fire aura: everybody listed within 1 square, both sides, 1d6 fire, no save |
| 71, 72 | = CoK | reflects spells; terrifies the enemies within 1 square |
| 73 | = CoK 73 | breath (element 0x20) does nothing |
| **74** | own | in a fight: other takes 2d6, save (type 4) for half, no element |
| **75** | own | cold: damage x 2 |
| **76** | own | fire: magic fire heals by its damage; all fire is stopped |
| 77 | = CoK 77 | berserk in a fight |
| **78** | own | casts spell 0x2F (Fireball) once through the picker, then leaves |
| 79 | = CoK 79 | stench: 0x76 (attack bonus lost) on the enemies within 1 square |
| **80** | own | stops 0x23 (confusion); the ledger's "35%" was a misreading of the id 35 |
| **81** | own | gaze: picks a target, then Charm Person (spell 10) |
| **83** | own | electricity or cold: damage half |
| **84** | own | regenerates 3 hit points |
| 85 | = CoK 85 | lightning breath, 3 a fight |
| **87** | own | iron golem: magic fire heals by its damage; electricity slows (0x2A, 3 minutes, param 255); every spell and every damage under class 6 or 9 is stopped |
| 89 | = CoK 89 | the first hit misses |
| **90**, **100**, 104 | own / own / = CoK 104 | breath, 3 a fight: acid (0x30, length 6, width 1), death (0x60, 8, 1), fire (0x21, 9, 3); any target of its own side cancels it |
| **92** | own | stops 0x6F (terror) |
| 93 | = CoK 93, own test | blunt-resistant: the blow weapon's table byte 7 below 2: damage half |
| 94 - 99 | = CoK 94 - 99 | Constitution save bonus; 90% and full charm / sleep resistance; no 0x34; cold nothing; no poison, save 0 = 100 |
| **101** | own | flesh golem: magic electricity heals 1 per die of the damage roll; magic fire or cold slows (0x2A, 2d6 minutes); everything is stopped |
| 103 | = CoK 103 | as 66 with + 1 |
| 105 | = CoK 105 | in a fight: other with flag 8: damage + ranger level |
| **106** | own | smoke: of the enemies within 1 square without 0x6C, the one with the highest THAC0 byte + attacks x (6 x dice + damage bonus) saves (type 3) or gets 0x6C |
| 107 | = CoK 107 | berserk (0x6B); added only in a fight |
| **108** | own | blinded by smoke (0x6C): damage and attack roll - 2 |
| 110 | = CoK 110 | removed: cure disease uses = paladin level / 5 + 1 (no old levels) |
| 111, 112 | = CoK | terror ends; Fire Shield |
| 114, 115 | = CoK | in a fight: other of type 1: damage = the carrier's hit points; other with flag 0x20: damage + 3 |
| 117 | own | in a fight, not removed: other with flag 2: damage x 2; else a turnable one (record 0x31) is destroyed (status 8) |
| 118 | = CoK 118 | attack roll - 2 |
| **121** | = CoK 120 | an item's power: the item's +0x3D is the effect added (param 255) or removed |

**The item power is id 121** (CoK 120): with DS:C466 set, `:0185` runs it whatever the id. Core calls `CallHandler(121, ...)` on a `Dkk` engine
(`EffectHandlers.ItemPowerId`).

## 2. Trigger classes (`tpov_00c5:055b`)

In the program's order, hex. Classes 6 and 9 roll magic resistance first. A class not listed (13, 22, 23, 24) runs nothing.

| Class | Ids | Class | Ids |
|---|---|---|---|
| 1 | 19 20 25 | 11 | 04 08 0D 11 1E 21 2D 30 39 3C |
| 2 | 02 40 43 44 45 4A 56 58 | 12 | 08 0A 11 14 21 24 2D 30 31 32 36 39 5E 63 |
| 3 | 40 43 44 45 4A 56 | 14 | 51 55 4E 5A 64 68 6A |
| 4 | 07 1D 22 69 6C 72 73 75 | 15 | 0B 15 1E 3D 46 48 4F 4D 54 |
| 5 | 1C 29 42 67 5D 70 | 16 | 19 20 25 2F 59 |
| 6 | 0A 11 14 1C 3B 3F 41 47 49 4B 4C 53 57 62 65 | 17 | 01 0B |
| 7 | 03 06 1B 1F 39 34 35 | 18 | 09 27 2A |
| 8 | 59 | 19 | 0B 17 |
| 9 | 12 39 3B 3F 47 50 57 5C 5F 60 61 62 63 65 74 | 20 / 21 | 32 36 / 23 |
| 10 | 01 07 1A 21 24 31 6C 76 | | |

## 3. Engine differences from CoK

- **Magic resistance** `:04c9`: record 0xC1 not 0, and (an effect is pending **or the damage is magic, element 8**), and (no damage or element 8). CoK
  asks for a pending effect, so a CoK resister never resists a plain damage spell; DKoK's does. 1d100 at most the byte MR + 5 x (11 - casting
  level): damage 0, the pending effect 0 unless it is 0x5B or 0x52.
- **Saving throw** `:10f8`: a creature with effect 0x39 rolls a 1 (fails, no class 12). The robe's moon as CoK.
- **Terrain** `:0c65`(moved, c): one probe, two clouds. Stinking cloud (terrain 0x1D; the deadly cloud is 0x1C) after a step, not undead (record 0x31), without 0x1F and 0x63: save (type 0)
  or nausea 0x1F for 1d4 + 1 minutes; saved: coughing 0x1E for 1d4 + 1 minutes, and then a spell being cast is lost and the actions end. Deadly
  cloud, always: level 0..4 (record 0x30) dies, 5 saves at - 4, 6 saves at 0, higher nothing (no damage roll).
- **Dropped effects** `:140c`: 03 06 0B 15 17 1B 1E 1F 23 34 35 4D 6A 6B 6F 76 (DS:0686); then the 0x4D / NPC byte 0xB3 side change as CoK.
- **Damage** `:1c52`: as CoK; type bit 8 (undead, construct) only changes the text ("and is dying" left out).
- **Clouds** `:213c`, `:21ec`: PoD's one cloud list (`tpov_00e2:22b0`, `:237b`).
- **Abilities** `:16d8`: CoK's, by current levels only. Strength 18/xx for fighter, paladin, ranger, knight. Constitution's hit points: for each class
  with a level the level, or the cap of DS:72A4 (0A 0F 0A 0A 0B 0C 0B 0A) - 1 when it reaches it, ranger + 1, times the bonus (2, 3, 4 and 7 warriors),
  divided by the number of classes with a level, no old levels (the oracle shows the division; the decompile leaves it out).
- Attack rate and movement are two cells here (DS:BE6E, BE6F; CoK one, 6B32); both are doubled and halved together, so Core keeps `RateX2`.

## 4. Level drain (`:14c7`, ids 67 and 68)

The highest level is drained; of equal ones the class whose experience row asks more for that level. The level is kept in 0x4D + class, the experience in
0x66, the maximum hit points in 0x6A when higher (Restoration reads them). New experience: halfway between the rows of the level below and
the level (levels 1 and 2: from 0). Then one level less, the hit dice lost (`tpov_0092:3193`(0, classes, class bit)), the class
recalculation and the memorised spells beyond the slots gone. At the end: no level or no maximum left: dead for good (status 8); no hit
points: unconscious (4).

## Checked against the program (s231 E1, s232 E)

`tools/scripts/dkk_effects_oracle.py` (5837 trials) runs the program; `DkkEffectsTests` compares Core:

- 113 handlers through the program's own table, the rare branches with the weapon, effects and map they need ("gaps"), 67 and 68 through
  `:0185`, the drain, the terrain check, the ability recount bare and with worn items.
- The engine: dispatch `:0185`, removal `:01c6` / `:1479` / `:13d4`, one effect's trigger `:0327` (ids 1..121 and the auras), attack roll `:1010`,
  dice `:11e8` / `:1233`, leaving the fight `:1308`, Strength `:154a` / `:14d2` / `:14fb`, clouds `:21ec` / `:213c`, status `:00c8`.
- `DkkCommonProgramTests`: class lists, magic resistance, saving throw, drop list, damage, heal, gain, yell. `DkkSpellProgramTests`: 78, 81, 85,
  90, 100, 104. `DkkEclProgramTests`: `:0fa9`.
- `DkkLiveWiringTests`: ordinary fights with every monster file reach every class that has a caller, the six specials run, no diagnostic.

Core differs on purpose: 7 without a weapon (0, not a stack byte), 23 (the hammer is readied), 54 and 79 (Champions' two faults), 58 (Mind Blank is
in class 9; the program names it nowhere). Never run, because unreachable: `:06dc` 081e and 086a (behind the hammer's failed search), `:093f` 099d,
`:16d8` 1be5, the difficulty code of `:1010`. Ids 107 and 110 have a handler and no source: no instruction, spell, monster or item gives them.
Spell 80 (Invisibility to Animals) adds effect 69, the paralysing touch, in the program; Core adds nothing (original-bugs.md).
The old maximum HP kept for Restoration is one byte (record 0x6A): above 255 it holds 255.
