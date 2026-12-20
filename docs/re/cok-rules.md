# Champions of Krynn v1.2: rules routines (G6)

What lane C read in CoK v1.2's GAME.OVR overlays (Ghidra project cok12) and ported. Record layout
`CreatureLayout.Cok` (0x199 bytes), items 0x3F bytes (+0x2E type, +0x32 plus, +0x33 AC/bonus, +0x34 readied,
+0x36 cursed, +0x37 weight word, +0x39 count, +0x3E special), item table DS:5886.

## 1. The recalculations

LoadChar runs the stat recalculation `tpov_00e6:0d20`, then the class recalculation `tpov_00f7:0433`. They are
SotSB's `tpov_0151:2141` / `tpov_0164:0366` on CoK's offsets and tables, with CoK's classes (knight, the
second-class steps). Port: `src/GoldBox.Core/Game/CokRecalc.cs`; oracle `tools/scripts/cok_recalc_oracle.py`
(both routines under por_emu on random records, 900 cases in `tests/fixtures-private/cok/program-v1.2/recalc.json`),
test `CokRecalcTests.Recalculations_match_the_program`.

Stat recalculation `tpov_00e6:0d20` and callees:
- The 13 equipment pointers rebuilt (as SotSB's), item count 0x142, hands 0x17B, weight word 0x17D (items, then the
  coin words 0xED..0xF7; the first coin word 0xEB is not counted, confirmed by the oracle), DS:483C the readied weight.
- 0x191..0x196 from 0x10D..0x112; THAC0 0x18C from 0x59, AC 0x18D from 0x113, movement 0x198 from 0xD5.
- Strength hit and damage bonuses (flag 0x114) when no weapon; `:0023` the readied weapon; per readied item
  `:0240` (body armour, slot 2: movement 0x198 by its weight) and `:02c8` (the AC parts, 0x17C + item +0x33).
- `:03e6` encumbrance: the weight over the Strength allowance (`:153b`). The excess is a signed 16-bit value (the
  weight word is signed): a negative excess counts as no load.
- AC 0x18D the sum of the five parts; 0x18E = armour + other + ring − 2; the attack level 0xCE.

Class recalculation `tpov_00f7:0433` and callees:
- THAC0 0x59 the best of the class rows DS:3882 + 13k + level; level 0xD6 the highest (not reset first); attacks
  0x10B = 3, cleric 2 above level 6, ranger 4 above 7, knight 7 above 6; +1 THAC0 for deity 6 with race 3 or 4, or
  deity 3 (deity compared signed).
- `:000f` spell slots 0x11C..0x12F: cleric (DS:3C8E row by deity, then `:0722`), knight above 5 (row 4 / 5 by
  order, none for order 1), ranger above 7 (DS:3EE0), mage (row 7 / 8 by robe); known clerical spells by slot level
  (DS:4230); the ranger knows all spells of table kind 1.
- `:0722` the cleric's Wisdom bonus slots: Wisdom 12/13 → 0x11C, 14/15 → 0x11D, 16 → 0x11E, 17 → 0x11F, each only
  when that slot is already nonzero.
- `:08a6` saves 0xD0..0xD4: the lowest of the class rows (DS:4056 + 60k + 5·level), the knight's old row (DS:41FA)
  when 0x108 is below 0x100, and the Constitution bonus.
- `:0b9f` thief skills 0xDB..0xE2: level row DS:3908, race row DS:3970 (race index signed; see the candidate race
  row bug in `original-bugs.md`), Dexterity DS:397B for the first five; the level is a wrapping signed byte; an item
  of kind 2 adds 10 even when the skill was zeroed. The routine's bonus local is unset unless an item of kind 0x0B
  is readied: 7 under emulation and in the shipped CHRDATA4 (fixed to 0; `original-bugs.md`, CoK recalculation).
- `:0eab` second-class index: race 6 skips the zero level bytes from 0xF9 (i < 7). `:0efb` whether the second class
  counts (`CokRecalc.SecondClassActive`).
- The class item mask 0x11A (DS:38EA) and the unready of readied, not cursed items no class can use. `[?]` overlap
  with lane H's item rows of `tpov_00f7` (usability bits): the port reads DS:38EA itself.

Wiring: `CokFight.Kit` sets `FightKit.CokRecalc` and `Recalculate` (Stat then Class on a 0x199 record) when the
program's DS is at hand; the module rules files lack these tables, so a kit from rules alone keeps
`NoRecalculation` `[?]`. `CokRecalc.Attach(EclVm)` fills lane A's seams `EclVm.CokStatRecalc` /
`CokClassRecalc`; no host calls it yet (needs the CoK host). Test with the shipped party:
`CokRecalcTests.The_kit_recalculates_the_shipped_party_as_the_game_saved_it` (thief skills 7 lower by the fix;
CHRDATA5 has known-spell flag 0x6A clear that the recalculation sets).

## 2. Turn undead

The turn routine is `tpov_0088:12b7` (the table read at `:1397`). Table: CoK's 13-byte rows at DS:0444
(`FightKit.CokTurnUndead`), row = target record +0xDA (signed), column = cleric level +0xF9 plus the old cleric
level +0x101 when `tpov_00f7:0efb` says the second class counts, as a signed byte, +2 for deity +0x5D = 2; no
clamp (Curse clamps to its 9 / 10 bands). Port of the read: `src/GoldBox.Core/Game/CokTurnUndead.cs`, tests
`CokTurnUndeadTests`.

The loop differs from Curse's `TurnUndead.Run`: count = `tpov_00db:1216(12, 1)`, then per target a roll
`(20, 1)`, the target search `tpov_0088:14a2` with a row limit starting at 13; a failed roll (roll below |value|)
lowers the row limit by one and goes on; a success calls `tpov_0116:12ef(0, 3, target)`, a value below 1 destroys
(`tpov_0116:0e08`, +0x188 = 8, +0x189 = 0), else the turned message (`tpov_00db:133c`). The loop is not ported
`[?]`, so `FightKit.TurnUndead` stays null on CoK and CoK fights have no turning yet.
