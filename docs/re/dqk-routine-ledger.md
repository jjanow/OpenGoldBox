# The Dark Queen of Krynn routine ledger: rules routines (DQK.EXE v1.1)

The rules routines of `DQK.EXE` v1.1 (combat, spells, effects, saves, experience, training, treasure, prices, script opcodes, camp,
creation, transfer), each with its nearest partner in Pools of Darkness v1.10 (PoD) or Death Knights of Krynn v1.10 (DKoK). The
reading ran no game code; what is ported since is in the St column. Dark Queen is rewritten in C, so instructions can't be compared: a
pair rests on the dispatch tables, constants, record offsets and call order in the decompiled text. Screen, menu, file and sound
routines are not rows.

Addresses are file offsets in `DQK.EXE`; the root part is linear + 0x2400. DS is file 0x63A20. Partners are `tpov_NNNN:off` of their own
program. The text is in the project folders' `decomp/*.c` (`dqk`, `pod110`, `dkok110`).

## How to read a row

- **Verdict**: *same* = the rule reads the same; *small change* = a number or a test; *changed* = more; *new* = no partner; *not read*.
  With `[?]` the partner routine was not located, or a script paired it by likeness, and ours is not proved: the row says what Dark Queen does, and the verdict is from knowing the older
  game, not from a comparison. Compare before reusing the port.
- **C#**: for W and B our method, else what the partner's ledger row names. Empty = that row names none, or the partner was not located.
- **St**: W live and tested, B built but not proven or not reached yet, P only read, U not read, N a screen. The evidence for W and B is in
  `tools/scripts/ledger/dqk_hand/status-*.txt`.
- An effect with an empty difference was compared by script only (at most 8 words and a third of the partner apart, after renaming cells).
- Record offsets of ours are in `dqk-program-tables.md`; game bytes are those of `dqk-ecl.md`.

## Totals

<!-- gen:totals -->
| Area | Rows | same | small change | changed | new | dead | not read | screen |
|---|---|---|---|---|---|---|---|---|
| Effects | 212 | 102 | 38 | 8 | 64 | 0 | 0 | 0 |
| Common | 56 | 27 | 21 | 2 | 5 | 0 | 0 | 1 |
| Spells | 131 | 102 | 22 | 1 | 6 | 0 | 0 | 0 |
| Combat | 106 | 78 | 25 | 1 | 0 | 0 | 0 | 2 |
| Levels | 18 | 8 | 4 | 6 | 0 | 0 | 0 | 0 |
| Creation | 25 | 9 | 6 | 7 | 1 | 0 | 0 | 2 |
| Transfer | 13 | 1 | 1 | 0 | 11 | 0 | 0 | 0 |
| Camp | 22 | 13 | 6 | 2 | 0 | 0 | 0 | 1 |
| Treasure | 22 | 16 | 2 | 1 | 2 | 0 | 0 | 1 |
| Shops | 31 | 18 | 7 | 2 | 0 | 0 | 0 | 4 |
| Script | 72 | 20 | 12 | 9 | 3 | 1 | 0 | 27 |
| Screens | 50 | 0 | 0 | 0 | 0 | 0 | 0 | 50 |
| **total** | **758** | 394 | 144 | 39 | 92 | 1 | 0 | 88 |

| Area | W | B | P | N |
|---|---|---|---|---|
| Effects | 212 | 0 | 0 | 0 |
| Common | 55 | 0 | 0 | 1 |
| Spells | 131 | 0 | 0 | 0 |
| Combat | 101 | 0 | 0 | 5 |
| Levels | 18 | 0 | 0 | 0 |
| Creation | 23 | 0 | 0 | 2 |
| Transfer | 13 | 0 | 0 | 0 |
| Camp | 21 | 0 | 0 | 1 |
| Treasure | 21 | 0 | 0 | 1 |
| Shops | 27 | 0 | 0 | 4 |
| Script | 44 | 0 | 0 | 28 |
| Screens | 0 | 0 | 0 | 50 |
| **total** | 666 | 0 | 0 | 92 |

0 of them have a partner that was not located or only paired by script, and no proof of ours (verdict with `[?]`). A routine with several effect ids has a row for each.
<!-- /gen:totals -->

## What the reading settled

### Ids

- **Effects**: 1 to 127 are Pools' ids, 128 to 148 are Death Knights' handlers under new numbers, 149 to 215 are new. 216 and up are empty (0x52DBF).
  128, 144 and 157 have no entry of their own in the table; effect 151 is in no class list and nothing calls it by id,
  so in the program the aurak's breath and bolts never run (a slip; ours runs 151 in class 14, s237, `dqk-effects.md`).
- **Spells**: 1 to 126 are Pools' ids. Class 3 is the deity's special spells (57 protection from evil 10', 59 silence, 60 detect magic, 61
  remove curse, 62 bless, 63 charm, 64 burning hands). Class 4 is item powers, cast at level 12; Pools' 57, 59 to 65, 95, 97 and 99 moved
  to 127 to 137. 65, 95, 97 and 99 have no routine. 138 to 140 are new, and come only from the items 142, 220 and 219
  of `ITEM.DAT`: no creature has them memorised.

### Saves

- 0x08576: 1 fails, 20 succeeds, else 1d20 + record 0xCB + modifier + the mage's moon (- 1, 0, + 1) must reach record 0x8B + category.
- 0x62962 keeps the lowest number over the classes. The table rows of levels 19 to 21 are zeros and higher levels read row 21, so
  **from level 19 a save fails only on a 1** (or with a large negative modifier). It is a gain, not a loss.
- Constitution (dwarves, kender, item effect 6) is added to save 0's number, as in the
  Champions and Death Knights ports (`CokRecalc.SavesOf`).

### Experience and training

- 0x62B8C reads the table up to level 17, then adds DS:028C's increment. The three knight orders share 500,000, so Crown level 18 costs
  3,200,000 and Sword 4,000,000, although the table's own unread entries say 3,000,000 and 3,850,000. The Rose's 5,500,000 agrees.
- 0x3F512 cuts the shared experience to one below the level after next, for a member who could have gone two levels in a class; a class at its
  race limit is left out. A second pass then uses the level of his *last* class for the dearest marked class. When the last class is the lower
  one, usually at its race limit, he loses experience at every training: that is DQK-B3. The cut comes before the
  question, so a No costs it too (dqk-party.md section 4).
- The exact rules of creation, training, slots, FIX and shops are in `dqk-party.md`.

### Low Intelligence and Wisdom

The slot builder (0x61E92, 0x61CFF) applies the limits, but runs only at creation, Add, training, a change of order, drain, restoration and for
NPCs. Loading a whole Death Knights save (0x35D2F) does not run it, so those members keep their slots until one of these happens. The
memorize screen (0x44AD8) has limits of its own, one level too high: they never bite.

### Transfer from Death Knights

- One character (Add, 0x352F8) or a whole save (0x35D2F). NPCs of a save stay behind.
- Item type numbers are copied unchanged but for 52 (to 51) and 54 (dropped). Dark Queen's `ITEMS.DAT` has types inserted, so many numbers
  from 54 up mean something else: Death Knights' 75 (held in a hand, no armour) is 76 here, and 75 is a protective cloak. A transferred item of
  such a type would turn into another kind, but none of Death Knights' templates, monsters or item lists has one, and DQK-B2's scroll is type
  0x26, the same in both games (dqk-dkk-import.md section 4).

### Under water

Game byte 0x3C: fire does nothing, lightning becomes a burst, movement is a third without effect 150 (free action), missile weapons are refused.
Every party member gets effect 149 at the start of a fight (0x2CC6B).

## Effect classes

0x07202 (creature, class) runs these handlers in this order on a creature that has them. The shared tail is 139, 184, 206, 208, 211,
then 212 on the other creature, then 199. Classes 22 and 23 are empty.

| Class | DQK effects |
|---|---|
| 1 | 25, 69, 37 |
| 2 | 86, 101, 102, 121, 65, 115, 32, 88, 170, 176, 132, 129, then the shared tail |
| 3 | 64, 86, 101, 102, 121, 65, 32, 104, 108, 170, 176, 132, then the shared tail |
| 4 | 29, 105, 120, 75, 116, 149, 131, 147, 186, 200, 201, 214 |
| 5 | 28, 41, 60, 66, 67, 80, 81, 112, 82, 103, 125, 168, 169, 159, 165, 174, 175, 187, 193, 197 |
| 6 | magic resistance, 10, 17, 20, 28, 6, 40, 50, 54, 61, 73, 79, 93, 98, 63, 57, 168, 165, 173, 174, 134, 135, 192, 205, 119 |
| 7 | 3, 27, 31, 52, 53, 106, 51, 130 |
| 8 | 56, 89, 100, 171, 195 |
| 9 | magic resistance, 18, 28, 40, 57, 63, 76, 79, 92, 95, 123, 158, 165, 93, 141, 143, 138, 142 |
| 10 | 1, 2, 26, 33, 36, 49, 120, 162, 131, 148 |
| 11 | 4, 8, 9, 13, 17, 30, 33, 45, 46, 118, 71, 122, 214 |
| 12 | 8, 9, 10, 13, 17, 20, 33, 36, 45, 46, 49, 50, 54, 61, 94, 97, 126, 143, 205 |
| 13 | 154, 153, 152, 160, 156, 182, 188, 189, 179 |
| 14 | 70, 83, 84, 85, 90, 91, 96, 58, 117, 114, 152, 179, 180, 203, 198, 202, 88, 204, 209 |
| 15 | 11, 21, 30, 68, 82, 161, 167, 177, 137 |
| 16 | 25, 69, 37, 47, 48, 89, 207 |
| 17 | 1, 11 |
| 18 | 74, 39, 42, 99, 178 |
| 19 | 11, 23, 181 |
| 20 | 50, 54 |
| 21 | 35 |
| 24 | 100 |

## Effect handlers

Table DS:BEE8, 4 bytes an id.

<!-- gen:effects -->
| DQK | Bytes | Partner | What / ids | C# (ours or the partner) | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x4DFC2 | 20 | PoD tpov_007c:0128 | effect 1 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4DFD6 | 34 | PoD tpov_007c:013e | effect 2 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x537B9 | 108 | PoD tpov_007c:017a | effect 3 | PodEffects.Handler via EffectHandlers.PodRun; nothing outside a fight (DqkNeedCombat) | same |  | W |
| 0x4DFF8 | 28 | PoD tpov_007c:020f | effect 4 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x52DBF | 5 | PoD tpov_007c:328d | effect 5 | PodEffects.Handler via EffectHandlers.PodRun | same | no handler: a flag other rules test | W |
| 0x4E014 | 20 | PoD tpov_007c:0230 | effect 6 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x53825 | 5 | PoD tpov_007c:0244 | effect 7 | EffectHandlers.DqkHandler (DqkEmptied: does nothing) | changed | empty: Pools' attack roll + 1 against a flag 4 creature is gone | W |
| 0x4E028 | 46 | PoD tpov_007c:027e | effect 8 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4E056 | 46 | PoD tpov_007c:02b9 | effect 9 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4E084 | 36 | PoD tpov_007c:02f4 | effect 10 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x5382A | 178 | PoD tpov_007c:031b | effect 11 | DqkEffects via EffectHandlers.DqkRunUnit | small change | sets morale 100; on "add" only when the param's bit 0x20 is clear; a creature with no combat record is skipped | W |
| 0x4E0A8 | 5 | PoD tpov_007c:03ff | effect 12 | PodEffects.Handler via EffectHandlers.PodRun | same | empty in both | W |
| 0x4E0AD | 27 | PoD tpov_007c:0406 | effect 13 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4E0C8 | 5 | PoD tpov_007c:0424 | effect 14 | PodEffects.Handler via EffectHandlers.PodRun | same | empty in both | W |
| 0x4E0CD | 119 | PoD tpov_007c:042b | effect 15 | DqkEffects via EffectHandlers.DqkRunUnit | small change | adds effect 26 for 10 where Pools re-adds 15, and takes 1 hit point above 1 when it is given and when it ends | W |
| 0x4E144 | 5 | PoD tpov_007c:04b3 | effect 16 | PodEffects.Handler via EffectHandlers.PodRun | same | empty in both | W |
| 0x4E149 | 45 | PoD tpov_007c:04ba | effect 17 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4E176 | 45 | PoD tpov_007c:04f1 | effect 18 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x52DBF | 5 | PoD tpov_007c:328d | effect 19 | PodEffects.Handler via EffectHandlers.PodRun | same | no handler: a flag other rules test | W |
| 0x4E1A3 | 36 | PoD tpov_007c:051b | effect 20 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x538DC | 155 | PoD tpov_007c:0542 | effect 21 | DqkEffects via EffectHandlers.DqkRunUnit | small change | a spell being cast is lost through 0x0AF26; text "is silenced" only when the combat byte + 2 was set | W |
| 0x4E1C7 | 96 | PoD tpov_007c:060d | effect 22 | DqkEffects via EffectHandlers.DqkRunUnit | small change | says "dies from poison" and adds Pools' lock round the removal of effect 15 | W |
| 0x4E227 | 435 | PoD tpov_007c:068b | effect 23 | DqkEffects via EffectHandlers.DqkRunUnit | small change | item type 6, name word 0x79, effect 0x17; not added above 15 items (record 0xC9) | W |
| 0x52DBF | 5 | PoD tpov_007c:328d | effect 24 | PodEffects.Handler via EffectHandlers.PodRun | same | no handler: a flag other rules test | W |
| 0x4E3DA | 54 | PoD tpov_007c:0886 | effect 25 | DqkEffects via EffectHandlers.DqkRunUnit | small change | also sets DS:AE66 (the target can't be picked) unless the current creature has 24 | W |
| 0x53977 | 52 | PoD tpov_007c:08b6 | effect 26 | PodEffects.Handler via EffectHandlers.PodRun; nothing outside a fight (DqkNeedCombat) | same |  | W |
| 0x4DF9D | 18 | PoD tpov_007c:00f5 | effect 27 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4E410 | 212 | PoD tpov_007c:0903 | effect 28 | DqkEffects via EffectHandlers.DqkRunUnit | small change | only in a fight and only for a single target or a spell without an area (spell row + 0x13); Pools tests the effect lock instead | W |
| 0x4E4E4 | 30 | PoD tpov_007c:09e5 | effect 29 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x539AB | 145 | PoD tpov_007c:0a11 | effect 30 | DqkEffects via EffectHandlers.DqkRunUnit | small change | a creature with no combat record is skipped | W |
| 0x4DF9D | 18 | none | effect 31 | PodEffects.Handler via EffectHandlers.PodRun | same | the routine of effect 27 | W |
| 0x53A3C | 179 | PoD tpov_007c:0aea | effect 32 | DqkEffects via EffectHandlers.DqkRunUnit | small change | the save is type 4 and rolled either way; tests record 0xC7 bit 1; ends effects 4 and 0x20 | W |
| 0x4E502 | 36 | PoD tpov_007c:0bb2 | effect 33 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4E526 | 61 | PoD tpov_007c:0be1 | effect 34 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x53AEF | 389 | PoD tpov_007c:0c4a | effect 35 | DqkEffects via EffectHandlers.DqkRunUnit | small change | a creature with no combat record is skipped; the bands 1-10, 11-60, 61-80, 81-100 and the closing save (type 4, -2) are Pools' | W |
| 0x4E563 | 21 | PoD tpov_007c:0e16 | effect 36 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x53D3C | 45 | PoD tpov_007c:0e2d | effect 37 | DqkEffects via EffectHandlers.DqkRunUnit | small change | a creature with no combat record is skipped; attack roll 0xFF | W |
| 0x4E0A8 | 5 | PoD tpov_007c:03ff | effect 38 | PodEffects.Handler via EffectHandlers.PodRun | same | empty in both | W |
| 0x4E578 | 83 | PoD tpov_007c:0e5b | effect 39 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4E5CB | 51 | PoD tpov_007c:0ed5 | effect 40 | DqkEffects via EffectHandlers.DqkRunUnit | same | stops a spell of a level below 8 | W |
| 0x4E6C2 | 69 | PoD tpov_007c:0fee | effect 41 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4E707 | 67 | PoD tpov_007c:1030 | effect 42 | DqkEffects via EffectHandlers.DqkRunUnit | small change | does nothing while effect 0x96 (150) is on | W |
| 0x4E74A | 102 | PoD tpov_007c:105c | effect 43 | DqkEffects via EffectHandlers.DqkRunUnit | changed | Pools counts down a charge; here Strength (record 0x79) falls by 1 an hour, below 4 effect 0x1F; it adds itself again | W |
| 0x4E7B0 | 146 | PoD tpov_007c:10f1 | effect 44 | DqkEffects via EffectHandlers.DqkRunUnit | small change | 1 damage every 10 minutes; at 1 hit point effect 0x1F | W |
| 0x4E028 | 46 | PoD tpov_007c:027e | effect 45 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4E056 | 46 | PoD tpov_007c:02b9 | effect 46 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4E842 | 28 | PoD tpov_007c:119e | effect 47 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4E85E | 5 | PoD tpov_007c:11c1 | effect 48 | EffectHandlers.DqkHandler (DqkEmptied: does nothing) | changed | empty: Pools' attack roll - 4 is gone | W |
| 0x4E863 | 79 | PoD tpov_007c:11e4 | effect 49 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4E8B2 | 92 | PoD tpov_007c:1237 | effect 50 | DqkEffects via EffectHandlers.DqkRunUnit | changed | cold with the save made (DS:B182) does nothing at all, else half and save + 2; fire not saved x 2 | W |
| 0x4DF9D | 18 | none | effect 51 | PodEffects.Handler via EffectHandlers.PodRun | same | the routine of effect 27 | W |
| 0x4DF9D | 18 | none | effect 52 | PodEffects.Handler via EffectHandlers.PodRun | same | the routine of effect 27 | W |
| 0x4DF9D | 18 | none | effect 53 | PodEffects.Handler via EffectHandlers.PodRun | same | the routine of effect 27 | W |
| 0x4E90E | 76 | PoD tpov_007c:126e | effect 54 | DqkEffects via EffectHandlers.DqkRunUnit | changed | as 50 with fire and cold exchanged | W |
| 0x4E95A | 5 | PoD tpov_007c:12a5 | effect 55 | PodEffects.Handler via EffectHandlers.PodRun | same | empty in both | W |
| 0x4E95F | 66 | PoD tpov_007c:12ac | effect 56 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4E9A1 | 63 | PoD tpov_007c:12f6 | effect 57 | DqkEffects via EffectHandlers.DqkRunUnit | small change | only magic damage (element 8) of a spell below level 5 | W |
| 0x4E9E0 | 480 | PoD tpov_007c:134e | effect 58 | DqkEffects via EffectHandlers.DqkRunUnit | same | gaze "turns to stone": mirror (0x3B) and reflection (0x48) as Pools; the save category is pushed at 0x4E9E0 | W |
| 0x4EBC0 | 5 | PoD tpov_007c:152f | effect 59 | PodEffects.Handler via EffectHandlers.PodRun | same | empty in both | W |
| 0x4EC1C | 13 | PoD tpov_007c:15aa | effect 60 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4EC29 | 93 | PoD tpov_007c:15b8 | effect 61 | DqkEffects via EffectHandlers.DqkRunUnit | small change | 2 off per die, not below the dice count (DS:B7F4); save + 4; non-magic fire does nothing | W |
| 0x4EC86 | 72 | PoD tpov_007c:161f | effect 62 | DqkEffects via EffectHandlers.DqkRunUnit | small change | adds itself again for 60 and heals 1, without a test of "removed" | W |
| 0x4ECCE | 63 | PoD tpov_007c:1672 | effect 63 | DqkEffects via EffectHandlers.DqkRunUnit | small change | as 57 for its level | W |
| 0x4ED0D | 27 | PoD tpov_007c:1760 | effect 64 | PodEffects.Handler via EffectHandlers.PodRun | same | poison, save modifier 0 | W |
| 0x53E4F | 87 | PoD tpov_007c:178e | effect 65 | DqkEffects via EffectHandlers.DqkRunUnit | small change | save type 1 | W |
| 0x4ED28 | 83 | PoD tpov_007c:17f2 | effect 66 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4ED7B | 72 | PoD tpov_007c:1841 | effect 67 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x53EA6 | 210 | PoD tpov_007c:18ad | effect 68 | DqkEffects via EffectHandlers.DqkRunUnit | small change | Intelligence and Wisdom 3; loses the spell being cast; clears the slots marked with bit 0x80 | W |
| 0x4EDC3 | 56 | PoD tpov_007c:19aa | effect 69 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4EDFB | 315 | PoD tpov_007c:1a05 | effect 70 | DqkEffects via EffectHandlers.DqkRunUnit | small change | gaze within 1 square: element 0x10, save, not with effect 0x7E: "stares blankly" effect 0x23 for 1d10 + 2 | W |
| 0x4EF36 | 26 | PoD tpov_007c:1b4e | effect 71 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4EF50 | 5 | PoD tpov_007c:1b7a | effect 72 | PodEffects.Handler via EffectHandlers.PodRun | same | empty in both | W |
| 0x4EF55 | 27 | PoD tpov_007c:1b81 | effect 73 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4EF70 | 19 | PoD tpov_007c:1ba0 | effect 74 | DqkEffects via EffectHandlers.DqkRunUnit | changed | not removed: attack rate x 2 (Pools: nothing) | W |
| 0x53F78 | 87 | PoD tpov_007c:1bba | effect 75 | DqkEffects via EffectHandlers.DqkRunUnit | small change | against flag 1 of record 0xC8: damage 6d6 + damage bonus, attack roll + 1 | W |
| 0x4EF83 | 19 | PoD tpov_007c:1c1f | effect 76 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x53FCF | 284 | PoD tpov_007c:1c42 | effect 77 | DqkEffects via EffectHandlers.DqkRunUnit | same | berserk; picks the target from the near list | W |
| 0x4EF96 | 15 | PoD tpov_007c:1da3 | effect 78 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4EFA5 | 188 | PoD tpov_007c:1db6 | effect 79 | DqkEffects via EffectHandlers.DqkRunUnit | small change | magic fire heals to the maximum, electricity slows (0x2A, 3 minutes); then everything is stopped | W |
| 0x4F061 | 67 | PoD tpov_007c:1ec3 | effect 80 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4F0A4 | 67 | PoD tpov_007c:1f06 | effect 81 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4F0E7 | 67 | PoD tpov_007c:1f52 | effect 82 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x54A51 | 868 | PoD tpov_00bb:6874 | effect 83 | DqkEffects via EffectHandlers.DqkRunUnit | same | breath: fire, length 9, width 3, 24d10 + 12, save half; 3 a fight; any target of the breather's own side cancels it | W |
| 0x54A51 | 868 | PoD tpov_00bb:6874 | effect 84 | DqkEffects via EffectHandlers.DqkRunUnit | same | breath: fire, 9, 3 | W |
| 0x54A51 | 868 | PoD tpov_00bb:6874 | effect 85 | DqkEffects via EffectHandlers.DqkRunUnit | same | breath: cold, 7, 3 | W |
| 0x4F12A | 27 | PoD tpov_007c:1fa3 | effect 86 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x52DBF | 5 | PoD tpov_007c:328d | effect 87 | PodEffects.Handler via EffectHandlers.PodRun | same | no handler: a flag other rules test | W |
| 0x4F145 | 62 | PoD tpov_007c:1fbe | effect 88 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4F183 | 65 | PoD tpov_007c:2003 | effect 89 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x5466F | 492 | PoD tpov_00bb:652d | effect 90 | DqkEffects via EffectHandlers.DqkRunUnit | same | poison breath: damage = maximum hit points, save half; 3 a fight | W |
| 0x5485B | 299 | PoD tpov_00bb:6728 | effect 91 | PodEffects.Handler via EffectHandlers.PodRun | same | lightning, length 9, bounces; damage = maximum hit points; 3 a fight | W |
| 0x4F1C4 | 19 | PoD tpov_007c:2054 | effect 92 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4F1D7 | 14 | PoD tpov_007c:206a | effect 93 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4F1E5 | 104 | PoD tpov_007c:2078 | effect 94 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4F26F | 45 | PoD tpov_007c:2100 | effect 95 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x54A51 | 868 | PoD tpov_00bb:6874 | effect 96 | DqkEffects via EffectHandlers.DqkRunUnit | same | breath: acid, 6, 1 | W |
| 0x4F29C | 94 | PoD tpov_007c:212c | effect 97 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4F31C | 26 | PoD tpov_007c:21ad | effect 98 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4F336 | 43 | PoD tpov_007c:21cc | effect 99 | PodEffects.Handler via EffectHandlers.PodRun | same | 1 in 4: 8 attacks half-steps, else 4 | W |
| 0x4F361 | 188 | PoD tpov_007c:2209 | effect 100 | DqkEffects via EffectHandlers.DqkRunUnit | small change | enemies below level 7 without 0x78 and 0x5C get 0x78, no save | W |
| 0x540EB | 37 | PoD tpov_007c:2827 | effect 101 | DqkEffects via EffectHandlers.DqkRunUnit | same | the level drain 0x4F66D, 1 level | W |
| 0x54110 | 37 | PoD tpov_007c:284f | effect 102 | DqkEffects via EffectHandlers.DqkRunUnit | same | the level drain 0x4F66D, 2 levels | W |
| 0x4F925 | 13 | PoD tpov_007c:2877 | effect 103 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x54135 | 99 | PoD tpov_007c:2885 | effect 104 | DqkEffects via EffectHandlers.DqkRunUnit | small change | damage 4d6 (element 9), save type 4 for half | W |
| 0x4F932 | 87 | PoD tpov_007c:28ea | effect 105 | DqkEffects via EffectHandlers.DqkRunUnit | small change | only within 1 square; ranger level (class 4) | W |
| 0x4F989 | 18 | PoD tpov_007c:295c | effect 106 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x54198 | 241 | PoD tpov_007c:297a | effect 107 | DqkEffects via EffectHandlers.DqkRunUnit | same | berserk (the second one) | W |
| 0x54289 | 99 | PoD tpov_007c:2a92 | effect 108 | DqkEffects via EffectHandlers.DqkRunUnit | small change | damage 2d6 (element 9), save type 4 for half | W |
| 0x52DBF | 5 | PoD tpov_007c:328d | effect 109 | PodEffects.Handler via EffectHandlers.PodRun | same | no handler: a flag other rules test | W |
| 0x4F99B | 46 | PoD tpov_007c:2af7 | effect 110 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x542EC | 56 | PoD tpov_007c:2b2a | effect 111 | PodEffects.Handler via EffectHandlers.PodRun; nothing outside a fight (DqkNeedCombat) | same |  | W |
| 0x4F9C9 | 156 | PoD tpov_007c:2b79 | effect 112 | DqkEffects via EffectHandlers.DqkRunUnit | small change | attacker within 1 square; the attacker takes twice the damage as element 8 under spell 0x55; the cells are put back | W |
| 0x4FA65 | 61 | PoD tpov_007c:2c10 | effect 113 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4FAA2 | 484 | PoD tpov_007c:2c72 | effect 114 | DqkEffects via EffectHandlers.DqkRunUnit | small change | gaze, save; failed and no 0x7E: 0x34 "paralyzed" for 10 | W |
| 0x54324 | 76 | PoD tpov_007c:2e7e | effect 115 | PodEffects.Handler via EffectHandlers.PodRun; nothing outside a fight (DqkNeedCombat) | same |  | W |
| 0x4FC86 | 547 | PoD tpov_007c:2ee2 | effect 116 | DqkEffects via EffectHandlers.DqkRunUnit | same | the six damage kinds: 1d10, 2d4, 1d8, 1d8, 1d4, 1d6, each + Strength bonus + 4 | W |
| 0x29D31 | 787 | PoD tpov_00a1:4c33 | effect 117 | PodEffects.Handler via EffectHandlers.PodRun | small change | the beholder's rays: same order by distance (2, 3, 4, 5 squares), then spells 0x54, 0x37, 0x15 once each | W |
| 0x4FEB5 | 20 | PoD tpov_007c:30df | effect 118 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4FEC9 | 114 | PoD tpov_007c:30fe | effect 119 | DqkEffects via EffectHandlers.DqkRunUnit | changed | tests element 1 (fire), Pools element 0 (a weapon): a ward of param x 12 points | W |
| 0x4FF3B | 30 | PoD tpov_007c:319d | effect 120 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x54289 | 99 | PoD tpov_007c:31bc | effect 121 | DqkEffects via EffectHandlers.DqkRunUnit | same | same routine as 108 | W |
| 0x4FF59 | 20 | PoD tpov_007c:3221 | effect 122 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4FF6D | 45 | PoD tpov_007c:3240 | effect 123 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x54986 | 203 | PoD tpov_00bb:6b64 | effect 124 | PodEffects.Handler via EffectHandlers.PodRun | same | gaze: Charm Person (spell 10) on the picked target | W |
| 0x4FF9A | 13 | PoD tpov_007c:326a | effect 125 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x4FFA7 | 17 | PoD tpov_007c:3278 | effect 126 | PodEffects.Handler via EffectHandlers.PodRun | same |  | W |
| 0x52DC4 | 126 | PoD tpov_007c:3294 | effect 127 | DqkEffects via EffectHandlers.DqkRunUnit | small change | the item's effect byte is at item + 0x37; effect 0x96 is added without the "run on removal" mark | W |
| 0x54370 | 104 | DKoK tpov_0068:0124 | effect 129 | DqkEffects via EffectHandlers.DqkRunUnit | small change | Death Knights' effect 2. save category 1; failed: effect 0x82 (130) for 3 | W |
| 0x4FFB8 | 18 | DKoK tpov_0068:00e7 | effect 130 | DqkEffects via EffectHandlers.DqkRunUnit | same | Death Knights' effect 6. the carrier's actions end | W |
| 0x543D8 | 223 | DKoK tpov_0068:0239 | effect 131 | DqkEffects via EffectHandlers.DqkRunUnit | changed | Death Knights' effect 7. the bow and blade of its carrier: within 1 square 1d6 + plus + 2 + Strength bonus, else 1d4 + plus + 1; the attack value is record 0x87 + the bonus | W |
| 0x4FFCA | 24 | DKoK tpov_0068:0ed3 | effect 132 | DqkEffects via EffectHandlers.DqkRunUnit | small change | Death Knights' effect 41. other kinds of missile always miss | W |
| 0x4FFE2 | 194 | DKoK tpov_0068:186e | effect 133 | DqkEffects via EffectHandlers.DqkRunUnit | small change | Death Knights' effect 70. fire aura: everybody of Near(1) from the second entry of the list on, both sides, 1d6 fire, no save | W |
| 0x500A4 | 20 | DKoK tpov_0068:1c64 | effect 134 | DqkEffects via EffectHandlers.DqkRunUnit | same | Death Knights' effect 75. | W |
| 0x500B8 | 87 | DKoK tpov_0068:1c7e | effect 135 | DqkEffects via EffectHandlers.DqkRunUnit | small change | Death Knights' effect 76. as Death Knights' | W |
| 0x5010F | 274 | DKoK tpov_0068:25bb | effect 136 | DqkEffects via EffectHandlers.DqkRunUnit | same | Death Knights' effect 107. berserk | W |
| 0x50221 | 272 | DKoK tpov_0068:1e47 | effect 137 | DqkEffects via EffectHandlers.DqkRunUnit | small change | Death Knights' effect 79. enemies within 1 square: save type 4, not with 0x76: gets 0x94 (148). **The effect is added to the carrier, not to the victim** (0x50221): original bug, see original-bugs.md | W |
| 0x50331 | 13 | DKoK tpov_0068:1f6b | effect 138 | DqkEffects via EffectHandlers.DqkRunUnit | same | Death Knights' effect 80. | W |
| 0x5033E | 21 | DKoK tpov_0068:1ff2 | effect 139 | DqkEffects via EffectHandlers.DqkRunUnit | same | Death Knights' effect 86. poison, save - 2, through 0x53D69 | W |
| 0x50353 | 5 | DKoK tpov_0068:28df | effect 140 | DqkEffects via EffectHandlers.DqkRunUnit | same | Death Knights' effect 38. empty | W |
| 0x50358 | 21 | DKoK tpov_0068:2261 | effect 141 | DqkEffects via EffectHandlers.DqkRunUnit | same | Death Knights' effect 96. | W |
| 0x5036D | 13 | DKoK tpov_0068:2276 | effect 142 | DqkEffects via EffectHandlers.DqkRunUnit | same | Death Knights' effect 97. | W |
| 0x5037A | 33 | DKoK tpov_0068:229b | effect 143 | DqkEffects via EffectHandlers.DqkRunUnit | small change | Death Knights' effect 99. spares from saves of category 0 (poison), and from the stinking cloud on the ground | W |
| 0x544B7 | 47 | DKoK tpov_0068:282d | effect 145 | DqkEffects via EffectHandlers.DqkRunUnit | same | Death Knights' effect 115. | W |
| 0x52DBF | 5 | none | effect 146 | DqkEffects via EffectHandlers.DqkRunUnit | new | no handler: a flag other rules test | W |
| 0x544E6 | 144 | DKoK tpov_0068:286b | effect 147 | DqkEffects via EffectHandlers.DqkRunUnit | small change | Death Knights' effect 117. flag 0x20 of record 0xC7: x 2; else undead (word 0x5C not 0), or one in two of a carrier of 0xC6 (198): status 8 | W |
| 0x5039B | 10 | DKoK tpov_0068:28d3 | effect 148 | DqkEffects via EffectHandlers.DqkRunUnit | same | Death Knights' effect 118. | W |
| 0x503A5 | 136 | none | effect 149 | DqkEffects via EffectHandlers.DqkRunUnit | new | under water: no weapon or effect 150: nothing; a weapon with range: damage 0; a piercing or bashing one: the lower of the damage and the damage bonus + 1; slashing unchanged | W |
| 0x52DBF | 5 | none | effect 150 | DqkEffects via EffectHandlers.DqkRunUnit | new | no handler: a flag other rules test | W |
| 0x5042D | 736 | none | effect 151 | DqkEffects.AurakTurn | new | the aurak's breath and bolts; **no class runs it** (class 14 lists 152 in its place), so it never happens | W |
| 0x5070D | 204 | none | effect 152 | DqkEffects via EffectHandlers.DqkRunUnit | new | on death: stands again with full strength ("goes mad"), gets 160, 161, 162 and 163 (6), loses its spells | W |
| 0x507D9 | 469 | none | effect 153 | DqkEffects via EffectHandlers.DqkRunUnit | new | statue: killed by a weapon from within 1 square and 1d20 at least the attacker's Dexterity - 3: the weapon is stuck (pool DS:B415) until the fight ends; not a cursed one, not the Spiritual Hammer | W |
| 0x509AE | 96 | none | effect 154 | DqkEffects via EffectHandlers.DqkRunUnit | new | on death on the list DS:C282, status 10; the blast 0x097A8: 1d6 to everybody within 1 square, no save | W |
| 0x4FFCA | 24 | DKoK tpov_0068:0ed3 | effect 155 | DqkEffects via EffectHandlers.DqkRunUnit | small change | Death Knights' effect 41. the handler of 132 | W |
| 0x50BC8 | 283 | none | effect 156 | DqkEffects via EffectHandlers.DqkRunUnit | new | on death: its own square always, each of the 8 round it 1 in 2, plain floor only: acid for 1d6 | W |
| 0x50CE3 | 13 | none | effect 158 | DqkEffects via EffectHandlers.DqkRunUnit | new | stops effect 0x34 | W |
| 0x52DBF | 5 | none | effect 159 | DqkEffects via EffectHandlers.DqkRunUnit | new | no handler: a flag other rules test | W |
| 0x50CF0 | 257 | none | effect 160 | DqkEffects via EffectHandlers.DqkRunUnit | new | on the second death: stands with 20 hit points; adds 165, 210, 166 (3, no mark), 167; removes 160, 151, 161, 162, 163, whose end adds 165, 166 (3, with mark), 213 | W |
| 0x50DF1 | 328 | none | effect 161 | DqkEffects via EffectHandlers.DqkRunUnit | new | each turn everyone within 1 square of the side against the carrier: 1d6 fire, no save | W |
| 0x50F39 | 25 | none | effect 162 | DqkEffects via EffectHandlers.DqkRunUnit | new | attack roll + 2 and both AC + 2 at every roll: they pile up until the next recount | W |
| 0x50F52 | 170 | none | effect 163 | DqkEffects via EffectHandlers.DqkRunUnit | new | when it ends: adds 165, 166 (3, with mark), 213; removes 151, 160, 161, 162 | W |
| 0x52DBF | 5 | none | effect 164 | DqkEffects via EffectHandlers.DqkRunUnit | new | no handler: a flag other rules test | W |
| 0x50FFC | 19 | none | effect 165 | DqkEffects via EffectHandlers.DqkRunUnit | new | no damage at all | W |
| 0x5100F | 706 | none | effect 166 | DqkEffects via EffectHandlers.DqkRunUnit | new | when it ends: explodes: everybody within the list takes dice damage (more with 0xBF, the dice at 0x5100F), a failed save without 152, 160, 166: stunned 0x35 | W |
| 0x512D1 | 393 | none | effect 167 | DqkEffects via EffectHandlers.DqkRunUnit | new | the first enemy in reach is zapped (dice at 0x512D1, more with 0xBF); its turn ends | W |
| 0x5145A | 30 | none | effect 168 | DqkEffects via EffectHandlers.DqkRunUnit | new | magic fire: + 1 per die | W |
| 0x51478 | 56 | none | effect 169 | DqkEffects via EffectHandlers.DqkRunUnit | new | half damage from weapons with a plus | W |
| 0x514B0 | 187 | none | effect 170 | DqkEffects via EffectHandlers.DqkRunUnit | new | mummy rot: the victim without 0x32 and 0xD7: effect 0xD7 for 0x3840 minutes and 0xAC with 1d6 in the high bits | W |
| 0x5156B | 207 | none | effect 171 | DqkEffects via EffectHandlers.DqkRunUnit | new | each creature of the side against the carrier: save or 0x34 for 1d4; see dqk-effects.md | W |
| 0x5163A | 152 | none | effect 172 | DqkEffects via EffectHandlers.DqkRunUnit | new | Charisma falls by 2, not below 3; the counter in the param's high bits: at the end status 8 | W |
| 0x516D2 | 42 | none | effect 173 | DqkEffects via EffectHandlers.DqkRunUnit | new | electricity: no damage, heals 8. **The 1d8 is rolled and thrown away** (0x516D2): original bug | W |
| 0x516FC | 88 | none | effect 174 | DqkEffects via EffectHandlers.DqkRunUnit | new | fire or cold: half; saved and the spell has "save negates or half": none | W |
| 0x51754 | 17 | none | effect 175 | DqkEffects via EffectHandlers.DqkRunUnit | new | half damage | W |
| 0x51765 | 330 | none | effect 176 | DqkEffects via EffectHandlers.DqkRunUnit | new | on the second hit of a round: engulfs: 178 and 177 (2d4) on the victim, 179 on itself; not with 0x96 | W |
| 0x518AF | 46 | none | effect 177 | DqkEffects via EffectHandlers.DqkRunUnit | new | a counter; at 0 "suffocates", status 6 | W |
| 0x54576 | 39 | none | effect 178 | DqkEffects via EffectHandlers.DqkRunUnit | new | held: its movement is 0 | W |
| 0x518DD | 349 | none | effect 179 | DqkEffects via EffectHandlers.DqkRunUnit | new | while both stand: 2 attacks of 2d8 + the bonus on the held one, the turn ends; else lets go; see dqk-effects.md | W |
| 0x54A51 | 868 | none | effect 180 | DqkEffects via EffectHandlers.DqkRunUnit | same | the routine of effect 83 | W |
| 0x51A3A | 48 | none | effect 181 | DqkEffects via EffectHandlers.DqkRunUnit | new | regenerates 1 hit point; can stand up again (0x092E7, 0x0B45A) | W |
| 0x51A6A | 412 | none | effect 182 | DqkEffects via EffectHandlers.DqkRunUnit | new | on death, not with 194: Near(2), both sides, without 183: 6d6, save half; the carrier status 6; then the waiting death blasts | W |
| 0x52DBF | 5 | none | effect 183 | DqkEffects via EffectHandlers.DqkRunUnit | new | no handler: a flag other rules test | W |
| 0x51C06 | 159 | none | effect 184 | DqkEffects via EffectHandlers.DqkRunUnit | new | after any hit: the other without 76 gets 185 for 0x5A0, no save; the carrier gets 194 and dies (status 6) | W |
| 0x51CA5 | 33 | none | effect 185 | DqkEffects via EffectHandlers.DqkRunUnit | new | when it ends: dies from disease | W |
| 0x51CC6 | 290 | none | effect 186 | DqkEffects via EffectHandlers.DqkRunUnit | new | every readied item worn on the body: plus - 1, at the floor (0; - 1 for types 0x23, 0x24, 0x26) it is gone; with at least one such item the damage is 0 | W |
| 0x51DE8 | 495 | none | effect 187 | DqkEffects via EffectHandlers.DqkRunUnit | new | damage not 0 and divisible by 3, and 153's test: the attacker loses the weapon; the damage counts | W |
| 0x51FD7 | 96 | none | effect 188 | DqkEffects via EffectHandlers.DqkRunUnit | new | as 154 with the list DS:AD70: blast 0x0993F, ice storm within 2 squares | W |
| 0x52037 | 96 | none | effect 189 | DqkEffects via EffectHandlers.DqkRunUnit | new | as 154 with the list DS:ADC4: blast 0x09A8B, casts meteor swarm | W |
| 0x52DBF | 5 | none | effect 190 | DqkEffects via EffectHandlers.DqkRunUnit | new | no handler: a flag other rules test | W |
| 0x52DBF | 5 | none | effect 191 | DqkEffects via EffectHandlers.DqkRunUnit | new | no handler: a flag other rules test | W |
| 0x52097 | 28 | none | effect 192 | DqkEffects via EffectHandlers.DqkRunUnit | new | cold: damage + 20% | W |
| 0x520B3 | 56 | none | effect 193 | DqkEffects via EffectHandlers.DqkRunUnit | new | no blow with or without a weapon hurts it (the plus is compared with 255, unsigned); spells do | W |
| 0x52DBF | 5 | none | effect 194 | DqkEffects via EffectHandlers.DqkRunUnit | new | no handler: a flag other rules test | W |
| 0x527D9 | 121 | none | effect 195 | DqkEffects via EffectHandlers.DqkRunUnit | new | the carrier gets 203 (duration 255, param 4) if it has none | W |
| 0x522EC | 314 | none | effect 196 | DqkEffects via EffectHandlers.DqkRunUnit | new | green fire: 1d8 fire a round (10 minutes outside a fight), no save; at 0 hit points status 6; healed to the maximum it goes out; waits during a night's rest | W |
| 0x52426 | 76 | none | effect 197 | DqkEffects via EffectHandlers.DqkRunUnit | new | within 1 square only a weapon with a plus hurts | W |
| 0x52472 | 590 | none | effect 198 | DqkEffects via EffectHandlers.DqkRunUnit | new | a ray 13 long, 1 wide, once in 6 rounds: 4d4, the save halves nothing; at 0 hit points status 8 | W |
| 0x526C0 | 67 | none | effect 199 | DqkEffects via EffectHandlers.DqkRunUnit | new | save type 4 at - 4; failed: 3d6 is rolled and dropped (original bug), then poison 0x4DE90 with modifier 0: a second save or effect 52 for 10 | W |
| 0x5459D | 55 | none | effect 200 | DqkEffects via EffectHandlers.DqkRunUnit | new | against flag 0x80 of record 0xC8: damage = the carrier's hit points (a Dragonlance) | W |
| 0x52703 | 214 | none | effect 201 | DqkEffects via EffectHandlers.DqkRunUnit | new | a failed save: green fire (196) on the victim | W |
| 0x54A51 | 868 | none | effect 202 | DqkEffects via EffectHandlers.DqkRunUnit | new | breath, 1 in 2 each: paralysis 5 long, 4 wide, or cold 7 long, 3 wide; both end in save type 3 or effect 52 for 10: the cold one does no damage (original bug `[?]`) | W |
| 0x520EB | 513 | none | effect 203 | DqkEffects via EffectHandlers.DqkRunUnit | new | petrifying breath 6 long, 2 wide; one a charge: save or status 7 | W |
| 0x5466F | 492 | none | effect 204 | DqkEffects via EffectHandlers.DqkRunUnit | same | the routine of effect 90 | W |
| 0x52852 | 34 | none | effect 205 | DqkEffects via EffectHandlers.DqkRunUnit | new | fire: damage - 20%, save + 4 | W |
| 0x52874 | 132 | none | effect 206 | DqkEffects via EffectHandlers.DqkRunUnit | new | save type 0 or 0xCF (207) for 1d4 | W |
| 0x528F8 | 37 | none | effect 207 | DqkEffects via EffectHandlers.DqkRunUnit | new | attack roll - 1 | W |
| 0x5291D | 351 | none | effect 208 | DqkEffects via EffectHandlers.DqkRunUnit | new | 4 in 10: constricts, as 176 | W |
| 0x52A7C | 515 | none | effect 209 | DqkEffects via EffectHandlers.DqkRunUnit | new | a ray 3 long, 2 wide: save or effect 0x34 for 2d4; no limit | W |
| 0x52DBF | 5 | none | effect 210 | DqkEffects via EffectHandlers.DqkRunUnit | new | no handler: a flag other rules test | W |
| 0x52C7F | 116 | none | effect 211 | DqkEffects via EffectHandlers.DqkRunUnit | new | save type 0; failed: the 1d6 is added after the damage was dealt and is lost (original bug), effect 52 for 3d6 | W |
| 0x52CF3 | 132 | none | effect 212 | DqkEffects via EffectHandlers.DqkRunUnit | new | who hits it from within 1 square with at most 15 damage: 3d4 acid, no save | W |
| 0x52DBF | 5 | none | effect 213 | DqkEffects via EffectHandlers.DqkRunUnit | new | no handler: a flag other rules test | W |
| 0x545D4 | 155 | none | effect 214 | DqkEffects via EffectHandlers.DqkRunUnit | new | in a fight against a dragon (flag 0x80 of record 0xC8): one with effect 84 damage + 6, any other damage becomes 3d12 + Strength bonus + 6; **a dragon's attack roll against the carrier + 3** | W |
| 0x52D77 | 72 | none | effect 215 | DqkEffects via EffectHandlers.DqkRunUnit | new | mummy rot's clock: every ten days added again and 1 hit point back by the way mummy rot does not refuse | W |
<!-- /gen:effects -->

## Common rules

<!-- gen:area-common -->
| DQK | Bytes | Partner | What / ids | C# (ours or the partner) | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x06DC4 | 169 | PoD tpov_00e2:0000 |  | EffectHandlers.PodInflictStatus | small change | sets the status, hit points 0, drops the effects of the down list, class 13, takes the creature off the map unless status 10 | W |
| 0x06E6D | 368 | PoD tpov_00e2:0104 |  | EffectHandlers.RemoveEffect, PodRemoved, PodRecalc.RemoveEffect | small change | also recounts Charisma after 14, Strength after 12 and 38, Intelligence and Wisdom after 0x44 | W |
| 0x06FDD | 124 | DKoK tpov_00c5:04c9 |  | EffectHandlers.CokMagicResistance, EffectHandlers.CokI.cs | same | magic resistance record 0xCC + 5 x (11 - casting level), as Death Knights (pending effect or element 8) | W |
| 0x07059 | 425 | PoD tpov_00e2:026d |  | EffectHandlers.TriggerEffect | small change | aura set 0x15, 0x2D, 0x2E, 0x31 as Pools; effect 0xD4 runs on the current creature | W |
| 0x07202 | 3433 | PoD tpov_00e2:04dd |  | EffectHandlers.DqkTrigger | changed | the class lists (own table above) | W |
| 0x083D0 | 145 | PoD tpov_00e2:112c |  | EffectHandlers.PodWeaponRoll | same | the roll against a creature's AC: 20 counts 100, 1 misses, 17 to 20 mark DS:C6B9 when they hit; classes 10 and 16 | W |
| 0x08461 | 267 | PoD tpov_00e2:11c2 |  | Fight.AttackRollPod | small change | to hit: roll + attack value (record 0x18D) + bonus. The party's side as Pools: byte 0x2F of the game record, + 2, + 1, 0, - 1, - 2 for difficulty 1 to 5. **The other side's bonus is byte 1 of the game record** (Pools: byte 0) | W |
| 0x08576 | 226 | DKoK tpov_00c5:10f8 |  | CokExploreRolls.Save, EffectHandlers.SavingThrow, CokExploreRolls.MoonBonus | small change | see "Saves": 1 fails, 20 succeeds, else roll + record 0xCB + modifier + the robe's moon against record 0x8B + category; effect 0x76 rolls a 1 | W |
| 0x08658 | 54 | PoD tpov_00e2:1374 |  | FightRules.Dice | same | dice sum | W |
| 0x0868E | 36 | PoD tpov_00e2:13bf |  | FightSpells.PodDamageDice, PodHost.Dice2, PodRun | same | dice sum, count and size swapped | W |
| 0x086B2 | 167 | PoD tpov_00e2:13e5 |  | EffectHandlers.AddEffect | same | appends the effect at the list's end | W |
| 0x08759 | 193 | PoD tpov_00e2:149c |  | FightMoves.PutOutOfPlay | same | takes a creature out of the fight with a text | W |
| 0x0881A | 60 | PoD tpov_00e2:1568 |  | FightRules.RemoveInvisibility | same | invisibility ends | W |
| 0x08856 | 96 | PoD tpov_00e2:15a0 |  | EffectHandlers.RemoveEffectsHp0Pod, Fight.PodDropEffects | small change | effects ended when a creature falls, DS:00A2: 3, 11, 21, 23, 27, 30, 31, 35, 52, 77, 106, 107, 111, 118, 178. Pools also ends 6 and 53 and lacks 178; the closing step (77 with control byte 0xB3) is equal | W |
| 0x088B6 | 94 | PoD tpov_00e2:160b |  | FightSpells.PodRemoveWithLine, FightSpells.PodLineText, CombatPlayer.SpellEvent | same | cure text | W |
| 0x08914 | 35 | PoD tpov_00e2:166e |  | EffectHandlers.StrengthCode, FightSpells.PodRoutines | same |  | W |
| 0x08937 | 64 | PoD tpov_00e2:1697 |  | PodRecalc.Abilities | same |  | W |
| 0x08977 | 69 | PoD tpov_00e2:16e6 |  | FightSpells.PodRoutines | same |  | W |
| 0x089BC | 66 | PoD tpov_00e2:172f |  | PodRecalc.Abilities | same |  | W |
| 0x089FE | 216 | PoD tpov_00e2:177c |  | PodRecalc.ConstitutionHitPoints | small change | hit points for Constitution, up to the level cap DS:640A - 1. Warriors are knight, fighter, paladin, ranger (Pools has no knight); the knight, like the ranger, gets one level more. Values as Pools: + 1 at 15, others at most + 2 | W |
| 0x08AEC | 1036 | DKoK tpov_00c5:16d8 |  | PodRecalc.Abilities | small change | ability recount: also girdle 0x71; both former and present levels; divided by the number of present classes | W |
| 0x08F04 | 776 | DKoK tpov_00c5:1c52 |  | EffectHandlers.NonWeaponDamage | small change | damage: class 5 or 6, save halves or voids; the element words follow DS bits 1, 2, 4, 0x100 | W |
| 0x0921C | 203 | PoD tpov_00e2:2039 |  | EffectHandlers.AddEffectWithMessage, PodRolls, PodTrigger | same |  | W |
| 0x092E7 | 202 | PoD tpov_00e2:212c |  | PodRecalc.Heal, PodSeams.Heal, PodHost.Heal | small change | healing. Mode 0 (cures): refused with effect 215 (mummy rot). Mode 1 (regeneration): not refused, only below the maximum | W |
| 0x093B1 | 165 | PoD tpov_00e2:21fc |  | FightSpells.Pod62b4 | same | puts a dead creature back on the map | W |
| 0x09456 | 177 | PoD tpov_00e2:22b0 |  | EffectHandlers.PodRedrawClouds | same | clouds put back in the map | W |
| 0x09507 | 598 | PoD tpov_00e2:237b |  | EffectHandlers.PodEndClouds | small change | removes the first cloud of a creature; the closing message depends on the terrain: blade barrier 0x1B, acid 0x46, else air | W |
| 0x0975D | 75 | none |  | EffectHandlers.PodImmunity | new | record 0xC8 bit 0x10 is safe from element 0x80, bit 8 from element 0x40 | W |
| 0x097A8 | 407 | none |  | FightSpells.DqkBlast | new | the bozaks' death blast, list DS:C282 (count DS:BD4C): for each one, every creature of Near(1) whose status is not 10 takes 1d6, no save, no element; then the bozak has status 6 and leaves the map | W |
| 0x0993F | 332 | none |  | FightSpells.DqkBlast | new | the enchanted bozaks' blast, list DS:AD70 (count DS:AD6E): spell 87 (ice storm) on everybody of Near(2): 3d10, 1d10 under water, no save | W |
| 0x09A8B | 352 | none |  | FightSpells.DqkBlast | new | the enchanted sivaks' blast, list DS:ADC4 (count DS:AD6F): the dead one casts spell 124 (meteor swarm) from its square; nothing under water | W |
| 0x09BF6 | 473 | DKoK tpov_00cf:0029 |  | PodRecalc.Weapon | small change | elf + 1 to hit with item types 0x12, 0x13 and 0x15 to 0x1B; Death Knights 0x12, 0x13 and 0x16 to 0x1A. Kender with the hoopak (0x43) + 2: same | W |
| 0x09E4E | 286 | PoD tpov_00ec:02ae |  | PodRecalc.Armour | same | armour class of an item | W |
| 0x09FDC | 808 | PoD tpov_00ec:0484 |  | PodItemNames | screen | item name | N |
| 0x0A5F9 | 70 | PoD tpov_00ec:0e7a |  | FightRules.IsHelpless | same | helpless: effect 31, 51, 52 or 53 | W |
| 0x0A63F | 387 | PoD tpov_00ec:12e6 |  | Fight.PodMovement | small change | movement; new: under water / 3 without effect 150, and 0 with effect 178 | W |
| 0x0A7C2 | 967 | PoD tpov_00ec:0ebf |  | PodRecalc.Stat | small change | recount; new: with magic body armour the plus of the item in slot 7 still counts when that item is type 0x3A | W |
| 0x0AC2D | 119 | DKoK tpov_00cf:14a3 |  | SotsbRecalc.DexMissile | small change | missile bonus by Dexterity: 16-18 + 1 to 3, 19-20 + 3, 21-23 + 4, 24+ + 5 | W |
| 0x0ACA4 | 164 | PoD tpov_00ec:15e2 |  | PodRecalc.StrengthCode | same | Strength row | W |
| 0x0AD48 | 145 | PoD tpov_00ec:167a |  | PodRecalc.StrHit | same | Strength's attack bonus | W |
| 0x0ADD9 | 122 | PoD tpov_00ec:1712 |  | PodRecalc.StrDamage | same | Strength's damage bonus | W |
| 0x0AE53 | 211 | PoD tpov_00ec:178d |  | PodShop.Allowance | same | Strength's weight allowance | W |
| 0x5E515 | 721 | DKoK tpov_0092:1717 |  | PodReady.Ready | small change | readying: Death Knights' refusals and order (cursed, hands, slot taken, robe colour of type 0x27 with the thief's level 1 to 9 = code 6, else 4); new: a kender may ready the hoopak (0x43) whatever his class bits say | W |
| 0x53D69 |  | PoD tpov_007c:16ab |  | DqkEffects.PoisonHit | small change | poison: save type 0 with a modifier, failed: dead (status 6) unless effect 0x37 is refused. New: a victim with effect 146 adds its param to the modifier, a negative modifier counts as 0 then | W |
| 0x4DE90 |  | PoD tpov_007c:0014 |  | DqkEffects.ParalysingHit | small change | paralysing poison: save type 0 or effect 0x34 for 10 (param 12); new only: another text when the carrier has effect 88 | W |
| 0x4DF31 |  | PoD tpov_007c:0081 |  | DqkEffects.Stop, PodEffects | same | the pending effect is stopped (all, or one id) | W |
| 0x4DF87 |  | PoD tpov_007c:00dd |  | PodEffects | same | damage of a kind (DS:BEBD) is stopped | W |
| 0x4DFAF |  | PoD tpov_007c:0113 |  | PodEffects | same | save roll and attack roll + 1 | W |
| 0x4E5FE |  | PoD tpov_007c:0f0c |  | PodEffects | same | dodges a missile from farther than 1 square with a chance in percent | W |
| 0x4E664 |  | PoD tpov_007c:0f85 |  | DqkEffects.Weapon | same | the weapon that hits: the ammunition, else the weapon in hand | W |
| 0x4EBC5 |  | PoD tpov_007c:1536 |  | PodEffects, DqkEffects | same | no damage from a weapon whose plus is below the number; without a weapon a creature of type 7 from level 2 x (number - 1) + 5 | W |
| 0x50A0E |  | none |  | EffectHandlers.DqkAcidPool | new | a square becomes acid (terrain 0x46) for 1d6 rounds, owner kept; the ground under it is remembered in the cloud list DS:C2D6 | W |
| 0x5E2A7 |  | DKoK tpov_0092:15f2 |  | PodReady.Handler, DqkItems.Wizardry, DqkTurnsToStone | changed | an item is readied or taken off, by the low 7 bits of its byte 0x38. 0: its effect (byte 0x37) is put on or off. **0 with byte 0x37 = 0x8C, when readied: spell 140 is cast at once (the user turns to stone).** 3 and 5: Strength counted again. 9: taking it off ends effect 0x17. **New, 1: the fifth level mage spells a day are doubled while worn; taken off, the spells above the number are lost** | W |
| 0x5ED25 |  | DKoK tpov_0092:1dd7 |  | PodUse.Use | small change | use an item. Scrolls: mage or cleric level above 0, else thief above 9 with 75 %, else "oops". A byte 0x37 of 57, 59 to 65, 95, 97, 99 means spell 127 to 137. A charge is spent, the item goes with the last. New: spell 0x40 does nothing under water; the bundle of scrolls | W |
| 0x5D950 |  | DKoK tpov_0092:0efb |  | DqkItems.CanLetGo | small change | may a scroll be given away: a spell being scribed from it asks first; new: the scrolls of a bundle too | W |
| 0x5E808 |  | DKoK tpov_0092:1a28 |  | PodItemTrade.TradeItem | small change | trade: refused when overloaded; new: a bundle hands its scrolls over with it | W |
<!-- /gen:area-common -->

## Spells

<!-- gen:area-spells -->
| DQK | Bytes | Partner | What / ids | C# (ours or the partner) | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x0B4E0 | 455 | PoD tpov_00ec:2d90 |  | FightSpells.DqkCasterLevel | changed | caster level by the spell's class (row byte 0). 0 and 3: the greater of cleric level and **knight level** (Pools: cleric, paladin; the paladin is not asked here). 1: ranger - 7, not below 0. 2: the greater of mage and ranger - 8; the robe's moon only changes the mage's side of it: phase 0 - 1, phase 2 + 1 from mage level 6. 4: 12. Not a caster at all (no cleric, no mage, ranger below 8, knight below 9): 6. From an item (DS:B7FC): 6, class 4 stays 12. Cap 31 when asked for | W |
| 0x5B2FB | 198 | PoD tpov_00bb:0e1d |  | FightSpells.Duration | same | duration; ids moved only: 26 is 3780 minutes, 127 and 130 5d4, 128 1d4 x 10 + 40, 122 1440, 121 1d4 + 1, else fixed + per level x level | W |
| 0x5B3D9 | 613 | PoD tpov_00bb:0ed6 |  | FightSpells.PodResolve | small change | a spell on its targets. Range -1 (0xFF) needs a hit roll as in Pools; new: a target of status 10, or one with effect 150 under spell 0x37, counts as saved; afterwards the waiting death blasts run (0x5A2EC) | W |
| 0x5B73B | 1124 | PoD tpov_00bb:121c |  | FightSpells.CastNow, CampCast.Run | small change | casts: Pools' order (outside a fight refused for fight spells, targets, give up question, spell lost). New: the item spell 0x85 flies like a fire ball; under water other pictures | W |
| 0x5BCDF | 1022 | PoD tpov_00bb:1736 |  | FightSpells.PodCone, PodFight.cs | same | the cone, lengths and widths read alike | W |
| 0x5BBBB | 50 | PoD tpov_00bb:15dd |  | FightSpells.CotabCone | same |  | W |
| 0x5C0ED | 514 | PoD tpov_00bb:1ae5 |  | FightSpells, PodRoutines | small change | hold loop: a target with effect 150 counts as saved for spells 0x17, 0x31 and 0x5E; the race of Pools' test 6 is 7 here | W |
| 0x5C2EF | 113 | DKoK tpov_00a3:0000 |  | PodSpellLists.HasInMemory | same | a deity's special spell (class 3) is already among the memorised | W |
| 0x5C495 | 31 | none |  | FightSpells.Routine | new | runs the spell's routine, then in a fight the waiting death blasts (0x5A2EC); Pools calls the routine directly | W |
| 0x5A311 | 353 | PoD tpov_00bb:0000 |  | DqkCamp.CanCast | small change | who may use a spell. Class 0 and 3: Wisdom 9 and cleric, knight from level 6 or paladin from 9 (Pools: no knight). 1: Wisdom 9 and ranger from 8 (Pools from 7). 2: Intelligence 9 and mage (in a fight not a human in body armour), ranger from 9, or a thief from 11 for scrolls. 4: nobody | W |
| 0x5AD2A | 239 | DKoK tpov_00a3:097e |  | DqkCamp.Scrolls (modes 3 and 6) | same | scrolls by robe: white the items with bit 0x20 of byte 0x33, red those with 0x10; new only: the scrolls inside a bundle (type 0x49) | W |
| 0x5ABAB | 305 | PoD tpov_00bb:0858 |  | DqkCamp.Scrolls | small change | the spells of a scroll. New: only those the character may use (0x5A311 with the thief's rule); Pools and Death Knights list all | W |
| 0x5AE19 | 1003 | DKoK tpov_00a3:0a4e |  | PodSpellLists.Build, DqkCamp.Scrolls, PodRecalc.DqkLearnable | same | the spell lists: memorised, being memorised (bit 0x80), known, scrolls, to learn by robe (white, else red); new only: the bundle, nine spell levels instead of eight | W |
| 0x56480 | 223 | PoD tpov_00bb:2c67 |  | FightSpells.PodCureDisease | small change | cure disease: as Pools (0x22, 0x2B with 0x2C and 0x1F), and disease 0xB9, and effect 0xD7 with 0xAC | W |
| 0x56799 | 117 | PoD tpov_00bb:2f81 |  | FightSpells.PodDispelCloudRoll | same | chance to dispel: 50 %, + 5 a level above, - 2 a level below; the lower case reads the level from another cell, as in Pools (original bug) | W |
| 0x56CFF | 283 | PoD tpov_00bb:35bd |  | FightSpells.Pod35bd | small change | removal of an effect from as many targets as the caster has levels; new: class 9 (magic resistance) is asked first with the effect pending and element 8 | W |
| 0x57114 | 111 | PoD tpov_00bb:3716 |  | FightSpells.PodBoltHit, PodFight.cs | same | the bolt's hit: save type 4 for half | W |
| 0x56E32 | 738 | PoD tpov_00bb:3783 |  | FightSpells.PodBolt | same | the bolt's walk | W |
| 0x55762 | 39 | PoD tpov_00bb:1d6c | spell 1, 62 | FightSpells.PodRoutine | same |  | W |
| 0x55789 | 47 | PoD tpov_00bb:1d9f | spell 2 | FightSpells.PodRoutine | same |  | W |
| 0x557B8 | 106 | DKoK tpov_00a3:1de3 | spell 3 | FightSpells.PodRoutine | same | cure light wounds: 1d8, and 1d8 more for a caster of deity 4 | W |
| 0x572EE | 108 | DKoK tpov_00a3:3ad3 | spell 58 | FightSpells.PodRoutine | same | cure serious: 2d8 + 1, and 1d8 more for deity 4 | W |
| 0x57733 | 108 | DKoK tpov_00a3:4037 | spell 71 | FightSpells.PodRoutine | same | cure critical: 3d8 + 3, and 1d8 more for deity 4 | W |
| 0x55822 | 42 | PoD tpov_00bb:1e12 | spell 4 | FightSpells.PodRoutine | same |  | W |
| 0x5584C | 30 | PoD tpov_00bb:1e55 | spell 5, 11, 18, 22, 29, 60, 77 | FightSpells.PodRoutine | same | the plain resolution | W |
| 0x5586A | 30 | PoD tpov_00bb:1e8f | spell 6, 7, 16, 17, 52, 53, 54, 57, 69, 122 | FightSpells.PodRoutine | same | the plain resolution | W |
| 0x55888 | 30 | PoD tpov_00bb:1ece | spell 8 | FightSpells.PodRoutine | same |  | W |
| 0x558A6 | 68 | PoD tpov_00bb:1efc | spell 9, 64 | FightSpells.PodRoutine | small change | no effect under water (global byte 0x3C) | W |
| 0x558EA | 190 | PoD tpov_00bb:1f4f | spell 10, 63 | FightSpells.PodRoutine | same | race 6 is race 7 here | W |
| 0x559A8 | 318 | PoD tpov_00bb:203f | spell 12 | FightSpells.PodRoutine | same |  | W |
| 0x55AF8 | 149 | PoD tpov_00bb:219d | spell 13 | FightSpells.PodRoutine | same |  | W |
| 0x55B8D | 61 | PoD tpov_00bb:223d | spell 14 | FightSpells.PodRoutine | same |  | W |
| 0x55BCA | 96 | PoD tpov_00bb:2284 | spell 15 | FightSpells.PodRoutine | same |  | W |
| 0x55C2A | 30 | PoD tpov_00bb:22e9 | spell 19 | FightSpells.PodRoutine | same |  | W |
| 0x55C48 | 60 | PoD tpov_00bb:2317 | spell 20 | FightSpells.PodRoutine | same |  | W |
| 0x55C84 | 283 | PoD tpov_00bb:236d | spell 21 | FightSpells.PodRoutine | same | the budget 4d4 against 1, 2, 4, 6, 10 (race 7) or 20 by level | W |
| 0x55DA9 | 75 | PoD tpov_00bb:24ac | spell 23, 49, 94 | FightSpells.PodRoutine | same |  | W |
| 0x55DFC | 30 | PoD tpov_00bb:250f | spell 24 | FightSpells.PodRoutine | same |  | W |
| 0x55E1A | 30 | PoD tpov_00bb:2548 | spell 25, 59 | FightSpells.PodRoutine | small change | spells 25 and 59 (a deity's) share it; the Pools item power 59 is 128 now | W |
| 0x55E38 | 155 | PoD tpov_00bb:2581 | spell 26 | PodSlowPoison | same |  | W |
| 0x55ED3 | 208 | PoD tpov_00bb:2625 | spell 27 | FightSpells.PodRoutine | same |  | W |
| 0x55FA3 | 56 | PoD tpov_00bb:270e | spell 28 | FightSpells, PodAsCurse | same |  | W |
| 0x55FDB | 30 | PoD tpov_00bb:275e | spell 30, 50 | FightSpells.PodRoutine | same |  | W |
| 0x55FF9 | 30 | PoD tpov_00bb:2797 | spell 31 | FightSpells.PodRoutine | same |  | W |
| 0x56017 | 79 | PoD tpov_00bb:27d2 | spell 32 | FightSpells.PodRoutine | same |  | W |
| 0x56066 | 30 | PoD tpov_00bb:2833 | spell 33 | FightSpells.PodRoutine | same |  | W |
| 0x56084 | 703 | PoD tpov_00bb:2860 | spell 34, 91, 101 | FightSpells.PodRoutine | same | the three clouds | W |
| 0x56343 | 317 | PoD tpov_00bb:2b20 | spell 35 | FightSpells.PodRoutine | same |  | W |
| 0x5655F | 343 | PoD tpov_00bb:2d20 | spell 36 | FightSpells.PodRoutine | small change | cures disease 0xB9 first | W |
| 0x566B6 | 48 | PoD tpov_00bb:2e8f | spell 37 | FightSpells.PodRoutine | same |  | W |
| 0x566E6 | 30 | PoD tpov_00bb:2ed5 | spell 38 | FightSpells.PodRoutine | same |  | W |
| 0x56704 | 36 | PoD tpov_00bb:2f08 | spell 39, 106 | PodLineText | same |  | W |
| 0x56728 | 113 | PoD tpov_00bb:2f48 | spell 40 | FightSpells.PodRoutine | same |  | W |
| 0x5680E | 617 | PoD tpov_00bb:3012 | spell 41, 46 | FightSpells.PodRoutine | same | each target; the level read as param AND 0x1F | W |
| 0x56A77 | 56 | PoD tpov_00bb:32c8 | spell 42 | FightSpells.PodRoutine | same |  | W |
| 0x56AAF | 238 | PoD tpov_00bb:3336 | spell 43, 61, 89 | FightSpells, PodHostScreens.TempleSpells | same |  | W |
| 0x56B9D | 30 | PoD tpov_00bb:3446 | spell 44 | FightSpells.PodRoutine | same |  | W |
| 0x56BBB | 30 | PoD tpov_00bb:347f | spell 45 | FightSpells.PodRoutine | same |  | W |
| 0x56BD9 | 294 | PoD tpov_00bb:34ad | spell 47, 115, 133 | FightSpells.PodRoutine | small change | under water only spell 0x33 (lightning) works, as a burst of radius 2; the item power is 0x85: 1d3 x 2 + 1 dice | W |
| 0x56E1A | 24 | PoD tpov_00bb:36ec | spell 48 | FightSpells.PodRoutine | same |  | W |
| 0x57183 | 78 | PoD tpov_00bb:3a62 | spell 51 | FightSpells.PodRoutine | small change | under water the bolt becomes the burst 0x56BD9 | W |
| 0x571D1 | 75 | PoD tpov_00bb:3aa1 | spell 55 | FightSpells.PodRoutine | small change | nothing on a target with effect 0x96 | W |
| 0x5721C | 157 | PoD tpov_00bb:3ad0 | spell 56 | PodLineText | same |  | W |
| 0x572B9 | 53 | PoD tpov_00bb:3b7b | spell 127 | FightSpells.PodRoutine | same | item power, was 57 | W |
| 0x5735A | 134 | PoD tpov_00bb:3c06 | spell 128 | FightSpells.PodRoutine | same | item power, was 59 | W |
| 0x573E0 | 25 | PoD tpov_00bb:3c8b | spell 129 | FightSpells.PodRoutine | same | item power, was 60 | W |
| 0x573F9 | 30 | PoD tpov_00bb:3cb6 | spell 130 | FightSpells.PodRoutine | same | item power, was 61 | W |
| 0x57417 | 64 | PoD tpov_00bb:3ced | spell 131 | FightSpells.PodRoutine | same | item power, was 62: 2d4 + 2 hit points | W |
| 0x57457 | 110 | PoD tpov_00bb:3d5e | spell 132 | PodLineText | same | item power, was 63: 1d4 + 1 years, not below 18 | W |
| 0x574C5 | 44 | PoD tpov_00bb:3def | spell 134 | FightSpells.PodRoutine | same | item power, was 65: 2d4 + 2 damage | W |
| 0x574F1 | 44 | PoD tpov_00bb:3e29 | spell 66 | FightSpells.PodRoutine | same |  | W |
| 0x5751D | 228 | PoD tpov_00bb:3e7d | spell 67, 107 | FightSpells.PodRoutine | same |  | W |
| 0x57601 | 138 | PoD tpov_00bb:3f73 | spell 68 | FightSpells.PodPoison | same |  | W |
| 0x5768B | 168 | PoD tpov_00bb:3ffa | spell 70 | FightSpells.PodRoutine | same | the creature's level below 6 | W |
| 0x5779F | 44 | PoD tpov_00bb:40e3 | spell 72 | FightSpells.PodRoutine | same |  | W |
| 0x577CB | 76 | PoD tpov_00bb:412a | spell 73 | FightSpells.PodRoutine | same |  | W |
| 0x57817 | 72 | PoD tpov_00bb:418b | spell 74 | FightSpells.PodRoutine | small change | no effect under water | W |
| 0x5785F | 159 | PoD tpov_00bb:41d1 | spell 75 | PodLineText | same |  | W |
| 0x578FE | 183 | PoD tpov_00bb:429b | spell 76 | FightSpells.PodRoutine | same |  | W |
| 0x579B5 | 161 | PoD tpov_00bb:4365 | spell 78 | FightSpells.PodRoutine | same |  | W |
| 0x57A56 | 17 | PoD tpov_00bb:442a | spell 79 | FightSpells.PodRoutine | same |  | W |
| 0x57A67 | 30 | PoD tpov_00bb:4457 | spell 80 | FightSpells.PodRoutine | same |  | W |
| 0x57A85 | 122 | PoD tpov_00bb:448f | spell 81 | FightSpells.PodRoutine | same |  | W |
| 0x57AFF | 177 | PoD tpov_00bb:451e | spell 82 | FightSpells.PodRoutine | same |  | W |
| 0x57BB0 | 138 | PoD tpov_00bb:45ec | spell 83 | FightSpells.PodRoutine | same |  | W |
| 0x57C3A | 314 | PoD tpov_00bb:4693 | spell 84 | FightSpells.PodRoutine | same |  | W |
| 0x57D74 | 315 | PoD tpov_00bb:47df | spell 85 | FightSpells.PodRoutine | small change | the hot shield is refused under water | W |
| 0x57EAF | 268 | PoD tpov_00bb:495e | spell 86 | FightSpells.PodRoutine | small change | nothing on a target with effect 0x96 | W |
| 0x57FBB | 101 | PoD tpov_00bb:4a71 | spell 87 | FightSpells.PodRoutine | small change | 1d10 instead of 3d10 under water | W |
| 0x58020 | 30 | PoD tpov_00bb:4aba | spell 88 | FightSpells.PodRoutine | same |  | W |
| 0x5803E | 30 | PoD tpov_00bb:4af4 | spell 90 | FightSpells.PodRoutine | same |  | W |
| 0x5805C | 172 | PoD tpov_00bb:4b22 | spell 92 | FightSpells.PodRoutine | same |  | W |
| 0x58108 | 212 | PoD tpov_00bb:4bce | spell 93 | FightSpells.PodRoutine | same |  | W |
| 0x581DC | 30 | PoD tpov_00bb:4cac | spell 135 | FightSpells.PodRoutine | same | item power, was 95 | W |
| 0x581FA | 218 | PoD tpov_00bb:4cde | spell 96 | FightSpells.PodRoutine | same | race 6 is race 7 here | W |
| 0x582D4 | 30 | PoD tpov_00bb:4dcb | spell 136 | FightSpells.PodRoutine | same | item power, was 97 | W |
| 0x582F2 | 60 | PoD tpov_00bb:4df8 | spell 98 | FightSpells.PodRoutine | same |  | W |
| 0x5832E | 64 | PoD tpov_00bb:4e3d | spell 137 | FightSpells.PodRoutine | same | item power, was 99: 2d4 + 2 hit points | W |
| 0x5836E | 30 | PoD tpov_00bb:4e8b | spell 100 | FightSpells.PodRoutine | same |  | W |
| 0x5838C | 496 | PoD tpov_00bb:4eb8 | spell 102 | FightSpells.PodRoutine | same | the lost level nearest in experience comes back | W |
| 0x5857C | 50 | PoD tpov_00bb:50f8 | spell 103 | FightSpells.Pod103 | same |  | W |
| 0x585AE | 114 | PoD tpov_00bb:5142 | spell 104 | FightSpells.PodRoutine | same |  | W |
| 0x58620 | 116 | PoD tpov_00bb:51d1 | spell 105 | PodLineText | same |  | W |
| 0x58694 | 70 | PoD tpov_00bb:5272 | spell 108 | FightSpells.PodRoutine | same |  | W |
| 0x586DA | 160 | PoD tpov_00bb:52b8 | spell 109 | FightSpells.PodRoutine | same |  | W |
| 0x5877A | 256 | PoD tpov_00bb:5382 | spell 110 | FightSpells.PodRoutine | same |  | W |
| 0x5888C | 173 | PoD tpov_00bb:54d9 | spell 111 | FightSpells.PodRoutine | same |  | W |
| 0x58939 | 30 | PoD tpov_00bb:55c0 | spell 112 | FightSpells.PodRoutine | same |  | W |
| 0x58957 | 438 | PoD tpov_00bb:560d | spell 113 | PodLineText | same | stone to flesh; in a fight the statue also gets its square on the map back | W |
| 0x58B0D | 108 | PoD tpov_00bb:57b2 | spell 114 | FightSpells.PodRoutine | same |  | W |
| 0x58B79 | 176 | PoD tpov_00bb:582b | spell 116 | FightSpells.PodRoutine | same |  | W |
| 0x58C29 | 185 | PoD tpov_00bb:58e3 | spell 117 | FightSpells.PodRoutine | same | hit points up to 30: 4d4, 60: 2d4, 90: 1d4 rounds | W |
| 0x58D96 | 55 | PoD tpov_00bb:59ad | spell 118 | FightSpells.PodRoutine | small change | no effect under water | W |
| 0x58DCD | 30 | PoD tpov_00bb:59e7 | spell 119 | FightSpells.PodRoutine | same |  | W |
| 0x58DEB | 353 | PoD tpov_00bb:5a2d | spell 120 | FightSpells.PodRoutine | same |  | W |
| 0x58F4C | 222 | PoD tpov_00bb:5bc7 | spell 121 | FightSpells.PodRoutine | small change | nothing on a target with effect 0x96 | W |
| 0x5902A | 265 | PoD tpov_00bb:5c8b | spell 123 | FightSpells.PodRoutine | same |  | W |
| 0x59259 | 781 | PoD tpov_00bb:5eb8 | spell 124 | FightSpells.PodRoutine | small change | no effect under water | W |
| 0x59133 | 286 | PoD tpov_00bb:5dbd |  | FightSpells.Pod5eb8 | same | one arm of the meteor swarm | W |
| 0x59566 | 254 | PoD tpov_00bb:617e | spell 125 | FightSpells.PodRoutine | same |  | W |
| 0x59664 | 579 | PoD tpov_00bb:62b4 | spell 126 | FightSpells.PodRoutine | same | the outdoor square type 0x17, else 0x45 | W |
| 0x598A7 | 105 | none | spell 138 | FightSpells.DqkRoutine (FightSpells.Dqk.cs) | new | spell 138: 1d6 + 9 to the combat target (last target of the fight), no save; the Strength bonus is worked out into DS:AE55 but not dealt. Cast only from ITEM.DAT id 142 (no creature has it memorised) | W |
| 0x59910 | 281 | none | spell 139 | FightSpells.DqkRoutine (FightSpells.Dqk.cs) | new | spell 139, a petrifying gaze: a reflecting target (0x48) turns it on the caster; save type 4, effects 0x7E and 0x4F protect. Cast only from ITEM.DAT id 220 | W |
| 0x59A29 | 142 | none | spell 140 | FightSpells.DqkRoutine (FightSpells.Dqk.cs) | new | spell 140: the user himself turns to stone (status 7). ITEM.DAT id 219 does it when it is readied | W |
| 0x59AEE | 425 | DKoK tpov_00a3:54b1 |  | DqkBundles.SpendIn | small change | a scroll's spell is used up, the scroll goes with its last one. New: the same inside a bundle, which turns back into a single scroll when one is left | W |
| 0x44D61 |  | PoD tpov_006b:03be |  | PodCampCheck.Allowed | same | may this character cast, memorise or scribe: game byte 2 forbids casting in an area; status 1 or out of play forbids all three | W |
| 0x5B214 |  | DKoK tpov_00a3:0e48 |  | FightSpells.Range | same | range of a spell: fixed + per level x level, cast from an item 6 levels; spell 0x7D a quarter of it; 0 with an area and 255 become 1 | W |
| 0x5A2EC |  | none |  | FightSpells.DqkBlasts | new | the waiting death blasts: 0x097A8 unless DS:B257, 0x0993F unless DS:C6F2, 0x09A8B unless DS:C6F3 (each flag set while its own blast runs, so a blast never starts itself again). Each routine runs with an empty list too: flag set, DS:BEBD = 0, the nested 0x5A2EC, flag cleared. So a kind passed over empty is shut while the later ones go off: 1 waiting, felling one of kind 0, with 2 waiting gives 1, 2, 0 (seven such cases run in the program, s252, `Chained_death_blasts_go_off_in_the_programs_order`) | W |
| 0x5ACDC |  | none |  | DqkCamp.Scrolls (mode 7) | new | as 0x5ABAB for each scroll of a bundle (item type 0x49) | W |
| 0x59AB7 |  | DKoK tpov_00a3:547c |  | DqkBundles.Readable | small change | is it a scroll: types 0x27, 0x28; new: the bundle 0x49 | W |
| 0x556C1 |  | PoD tpov_00bb:1cb4 |  | FightSpells.PodRoutine | same | a spell for one side only: the others leave the target list | W |
<!-- /gen:area-spells -->

## Combat

<!-- gen:area-combat -->
| DQK | Bytes | Partner | What / ids | C# (ours or the partner) | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x2299D | 494 | PoD tpov_005f:010e |  | Fight.StartRoundsPod, RoundPod | same | the fight: leadership, start, class 0x18, rounds; the turn loop stops when a side is empty | W |
| 0x22401 | 302 | PoD tpov_005f:0000 |  | Fight.EndPod | small change | clean-up: effects 0xB0 and 0xD0 are removed too | W |
| 0x2252F | 792 | PoD tpov_005f:03e1 |  | PodAging.DqkLimits, PodAging.AfterFight | small change | ageing; as Pools, with her own limits by race (DS:58D8) | W |
| 0x22847 | 342 | PoD tpov_005f:0707 |  | FightRules.TurnOrderSotsb | same | turn order | W |
| 0x22B8B | 324 | PoD tpov_005f:086f |  | Fight.TurnSotsb | same | a turn: classes 7, 0x0F, 0x15 | W |
| 0x22CCF | 954 | DKoK tpov_004b:08af |  | FightMenu.PodRun | small change | the menu: turn undead while the count is below the encounter's limit DS:C2ED; the taunt is a kender's | W |
| 0x230D7 | 661 | DKoK tpov_004b:0ccc |  | FightMenu.PodEntries | small change | which commands are offered: turning for a cleric or a paladin above 2 | W |
| 0x2336C | 301 | PoD tpov_005f:0fdc |  | Fight.EndOfRoundPod | same | end of round: clouds, class 0x13, terrain, dying after 9 rounds | W |
| 0x23499 | 1254 | PoD tpov_005f:11d4 |  | FightMenu.MoveCotab, UndoMove | small change | the player's move; a carrier of effect 0xD5 (a sixteen square creature) always faces 2 | W |
| 0x239A3 | 201 | DKoK tpov_004b:13fb |  | FightMenu.AttackByMove | small change | ranged weapons are refused under water | W |
| 0x23A6C | 293 | PoD tpov_005f:15a0 |  | - | screen | speed menu | N |
| 0x23B91 | 68 | PoD tpov_005f:16bd |  | FightMenu.MakeQuick | same |  | W |
| 0x244CD | 35 | PoD tpov_00ec:29f3 |  | PodAim.OtherSide | same |  | W |
| 0x244F0 | 96 | DKoK tpov_00cf:28bb |  | FightRules.CountTeams | same | team counts | W |
| 0x24550 | 422 | PoD tpov_00ec:2a6f |  | PodAim.NearList | small change | one side within range; the lure effect is 0x8C and the lure is the kender who taunted | W |
| 0x246F6 | 235 | PoD tpov_00ec:2c22 |  | CombatMap.DistancePod | same | distance / 2 | W |
| 0x247E1 | 65 | PoD tpov_00ec:2cf6 |  | PodCombatRows.EndActions | same | end of actions | W |
| 0x24822 | 66 | DKoK tpov_00cf:2bf2 |  | PodAi.Guard | same | guard | W |
| 0x2488F | 63 | PoD tpov_00ec:3280 |  | PodCombatRows.HasRangedWeapon | same | ranged weapon | W |
| 0x248CE | 101 | PoD tpov_00ec:32c3 |  | PodCombatRows.HasThrowableWeapon | same | throwable | W |
| 0x24933 | 140 | DKoK tpov_00cf:3326 |  | FightMenu.Bandage | same | bandage | W |
| 0x24C93 | 208 | PoD tpov_00ec:330e |  | Fight.PodFindAmmo | same | ammunition | W |
| 0x24D64 | 473 | PoD tpov_00a1:0000 |  | PodRoundStart.BeginRound, Fight.RoundPod | same | round start: 1d6 + Dexterity, at least 1, - 6 for a surprised side | W |
| 0x24F3D | 227 | PoD tpov_00a1:019c |  | Fight.WeaponDamagePod | same | weapon damage; a backstab times ((level - 1) / 4) + 2, at most 5, 5 for a carrier of 0xBE without thief levels | W |
| 0x25020 | 793 | PoD tpov_00a1:0321 |  | Fight.HitPod | small change | the hit; after a defender goes down class 0x0D, new list (the draconians' deaths) | W |
| 0x25339 | 231 | PoD tpov_00a1:067f |  | FightMoves.GuardsAttackPod | same | guards | W |
| 0x25420 | 550 | PoD tpov_00a1:076d |  | FightMoves.MoveOneCotab | same | a step | W |
| 0x25646 | 1344 | PoD tpov_00a1:0979 |  | FightMoves.FreeAttacksPod | small change | free attacks; none from a neighbour with effect 0xD2, 0x6A, 0x1F and the others the routine tests | W |
| 0x25B86 | 185 | PoD tpov_00a1:0daa |  | FightMoves.FleePod | small change | flight: Pools' test (nobody sees him, or half his movement above the fastest enemy's, equal: 1 in 2). New: on terrain 0x20 (DS:C2E7) nobody can escape | W |
| 0x25C3F | 285 | PoD tpov_00a1:0e67 |  | PodRoundStart | same | attacks left; the fixed min with the old number | W |
| 0x25D5C | 52 | PoD tpov_00a1:0f85 |  | PodRoundStart | same | half attacks by the round's parity | W |
| 0x25D90 | 231 | PoD tpov_00a1:0fae |  | PodAim.Search | same | the target test, classes 1 and 0 | W |
| 0x25E77 | 583 | DKoK tpov_0089:119b |  | PodTurnUndead.Run | same | turning: level = the greater of cleric and paladin - 2, + 2 for deity 2; the row and the 1d20 as Death Knights; 1d12, or 1d6 + 6 for a destroying result; at most six more | W |
| 0x260BE | 185 | DKoK tpov_0089:13bc |  | PodTurnUndead.Target | same | the next undead to turn | W |
| 0x26177 | 1084 | PoD tpov_00a1:1403 |  | Fight.RollAttacksPod | small change | the attacks; after a hit with no damage a carrier of 0xB8 still triggers | W |
| 0x265B3 | 131 | PoD tpov_00a1:182a |  | Fight.NoteAttackPod | same |  | W |
| 0x26636 | 967 | PoD tpov_00a1:18b9 |  | Fight.MakeAttackPod | small change | the attack; 0xD5 faces 2; a weapon with effect 0x17 is used up when thrown | W |
| 0x269FD | 165 | PoD tpov_00a1:1c3e |  | Fight.RangePenaltyPod | same | + 2, + 3 past the weapon's thirds | W |
| 0x26AA2 | 310 | PoD tpov_00a1:1cf8 |  | PodAim.Pick | same | the computer's aim | W |
| 0x26BD8 | 256 | PoD tpov_00a1:1e3e |  | PodAim.Pick | same |  | W |
| 0x26CD8 | 1435 | PoD tpov_00a1:1f46 |  | PodAim.Pick | small change | the target pick; under water 0x57 reaches 3 and 0x33 2 squares | W |
| 0x272A3 | 588 | PoD tpov_00a1:24cd |  | PodCast.Cast | small change | under water spells 0x4A, 9, 0x2F, 0x76, 0x73 and 0x7C are refused; the wait is casting time / 3 | W |
| 0x274EF | 249 | PoD tpov_00a1:2720 |  | Fight.IsBackstabPod | small change | backstab also for a carrier of effect 0xBE; the size test masks bit 7 | W |
| 0x275E8 | 309 | DKoK tpov_0089:28a0 |  | FlightAnimation.MissileCok | same | missile pictures | N |
| 0x27751 | 133 | PoD tpov_00a1:2939 |  | Fight.UpdateHostileHpPercentPod | same |  | W |
| 0x277D6 | 121 | PoD tpov_00a1:29d4 |  | FightMoves.FastestEnemy | same |  | W |
| 0x2784F | 113 | PoD tpov_00a1:2a57 |  | Fight.PodCanAttack, PodFightRules.AllyAttackOk | same |  | W |
| 0x278C0 | 486 | PoD tpov_00a1:2abb |  | PodAim.AimMenu | same |  | W |
| 0x27AA6 | 342 | PoD tpov_00a1:2ca5 |  | PodAim.AimAttack | same |  | W |
| 0x27BFC | 1441 | PoD tpov_00a1:2de8 |  | PodAim.AimWalk | small change | manual aim: Pools' limits (range, seen, not himself, a ranged weapon with an enemy beside only when it can be thrown, ammunition). New: at distance 1 a throwable weapon is accepted before the ammunition is asked; a body on a square is found under a statue (0x1E) as well as under 0x1F; mouse | W |
| 0x281C5 | 609 | PoD tpov_00a1:3344 |  | PodAim.AimStep | small change | next and previous target: for a party creature the list skips its own side; Pools steps through everybody seen | W |
| 0x28426 | 279 | PoD tpov_00a1:3586 |  | PodAim.AimList | same | the list of targets: everybody seen, by distance; starts at the last target | W |
| 0x2853D | 1461 | PoD tpov_00a1:3713 |  | PodAim.PlayerAimRun | same | the aim menu's loop; without a weapon range 1, ranges 0 and 255 count as 1; mouse and direction keys go straight to manual aim | W |
| 0x28AFE | 589 | DKoK tpov_0089:3cac |  | PodAim.Search | same | the target search is Death Knights': the taunting kender first, then random tries with refused entries struck out | W |
| 0x28D4B | 188 | DKoK tpov_0089:3efb |  | - | screen | debugging switch | N |
| 0x2902C | 1090 | PoD tpov_00a1:3e58 |  | PodAim.Worth | changed | the worth is 0 to 4 instead of 0 or 1: 4, and by magic resistance above 40: 3, above 70: 2, above 100: 1, above 130: 0; another side - 40; new immunity effects 0x8A, 0x8D, 0x8E, 0x8F | W |
| 0x294E9 | 289 | PoD tpov_00a1:41ef |  | PodAim.AreaWorth | same | the walk over the area | W |
| 0x2960A | 1190 | PoD tpov_00a1:4334 |  | PodAim.AimArea | small change | words instead of bytes in the grid; under water 0x57 has radius 3 and 0x33 2 | W |
| 0x29AB0 | 130 | DKoK tpov_0089:4a25 |  | DqkLeadership | same | the knight's chance by order | W |
| 0x29B32 | 265 | DKoK tpov_0089:4acf |  | DqkLeadership | same | leadership | W |
| 0x2A044 | 465 | DKoK tpov_0089:0eaf |  | SweepAttack.Try | same | the sweep: more attacks than one against level 0 creatures (record 0x91) next to the attacker, at most combat byte 6 of them, the chosen one first | N |
| 0x2BCF0 | 114 | PoD tpov_0065:0000 |  | ArenaBuilder.BuildDungeonPod (Plot) | same |  | W |
| 0x2BE3E | 173 | PoD tpov_0065:0183 |  | ArenaBuilder.BuildDungeonPod | same | fight map of a corridor: floor and walls | W |
| 0x2BEEB | 138 | PoD tpov_0065:0228 |  | ArenaBuilder.BuildDungeonPod | same | fight map: the wall to the north | W |
| 0x2BF75 | 529 | PoD tpov_0065:02a5 |  | ArenaBuilder.CornerNorthWest (dqk) | same | fight map: the north west corner | W |
| 0x2C18E | 513 | PoD tpov_0065:047b |  | ArenaBuilder.CornerNorthEast | same | fight map: the north east corner | W |
| 0x2C49E | 178 | PoD tpov_0065:073e |  | ArenaBuilder.PodFord | same | wilderness map: one strip of terrain 0x3A to 0x3D | W |
| 0x2C550 | 391 | PoD tpov_0065:0803 |  | ArenaBuilder.PodRiver | same |  | W |
| 0x2C6D7 | 402 | PoD tpov_0065:09a1 |  | ArenaBuilder.PodTrees | same | wilderness map: trees, chance 5 % changed by the terrain bits (- 3, - 3, + 2, + 5; below 0 it is 1) | W |
| 0x2C869 | 362 | PoD tpov_0065:0cb6 |  | CombatArena.Pod | same | wilderness map: ground by the sum 50 + 10, + 30, + 20, - 10, - 20, - 50 of the terrain bits | W |
| 0x2C9D3 | 344 | PoD tpov_0065:0b38 |  | CombatArena.Pod | small change | wilderness map: one square by five chances a to e and 1d100. The second test has a + 1 here (roll up to a + b + 1: terrain 0x2C; Pools a + b), so the third (up to a + b + 1 as in Pools: 0x2D to 0x31) **never comes**; the others as Pools | W |
| 0x2CE2A | 340 | PoD tpov_0065:10c1 |  | FightPlacement | same | placement: is this square free | W |
| 0x2CF7E | 1061 | PoD tpov_0065:1209 |  | FightPlacement | same | placement: finds a square, row by row away from the front | W |
| 0x2D3A3 | 433 | PoD tpov_0065:1687 |  | FightPlacement.Pod | same | placement: the two starting blocks by the facing | W |
| 0x2D554 | 1383 | PoD tpov_0065:184c |  | FightPlacement.Pod, FightPlacement.Dqk | small change | places everybody. As Pools, and: **on terrain 0x20 (DS:C2E7) six squares become 0x47 to 0x4C and the first six enemies stand on (30,16), (29,16), (30,14), (31,14), (33,15), (32,14)**; a carrier of effect 213 faces 2; who starts as a statue (status 7) leaves the picture 0x1E | W |
| 0x2DAC7 | 299 | PoD tpov_0065:1c1e |  | FightPlacement.Start, StartPod | same | start of a fight: clears the state, builds the map, prepares and places everybody, then class 8 for each | W |
| 0x2DE10 | 616 | PoD tpov_0062:000f |  | PodAi.Turn | small change | the computer's turn; a carrier of 0xD5 (big creature) does nothing after its search | W |
| 0x2E078 | 141 | DKoK tpov_004e:0251 |  | PodAi.Turn | same | the computer turns undead before it casts: cleric level above 0 or paladin above 2, and not more often than DS:C2ED allows. New only: not when combat byte 0x15 is set | W |
| 0x2E105 | 17 | DKoK tpov_004e:02b8 |  | PodAi.Turn | same | no item use | W |
| 0x2E116 | 306 | DKoK tpov_004e:05d7 |  | PodAi.CastChoice | same | the cast: 1d100 above 4 x (knight, paladin, ranger and fighter levels), 1d5 against the priority | W |
| 0x2F817 | 279 | PoD tpov_0062:02e8 |  | PodAi.SpellOrder | same | the list by priority | W |
| 0x2F92E | 129 | PoD tpov_0062:0471 |  | PodAi.ChooseSpell | same | the first spell with a worth above 0 | W |
| 0x2F7C0 | 87 | PoD tpov_0062:03ed |  | PodAi.ChooseSpell | same |  | W |
| 0x2E248 | 632 | PoD tpov_0062:05e2 |  | MonsterAi.CanStepPod, MonsterAi.Dqk.cs | small change | the computer's step: Pools' cost (terrain x 2, diagonal x 3) and cloud refusals. New exceptions: effects 0xA0, 0x8F and 0x39 are not stopped by cloud 0x1D, 0x8F not by 0x1C. New: a creature of highest level (record 0x91) below 7 that is not already in it (combat byte 0x11) never steps next to or into acid (terrain 0x46) | W |
| 0x2E4C0 | 1165 | PoD tpov_0062:07e7 |  | PodAi.Moves | same | the step | W |
| 0x2E94D | 1199 | PoD tpov_0062:0c1a |  | PodAi.MoveAttack (PodAi.Moves.cs) | same | move and attack; under water a ranged weapon is changed as with an enemy beside | W |
| 0x2EDFC | 100 | DKoK tpov_004e:111d |  | PodAi.Moves | same |  | W |
| 0x2EE60 | 199 | PoD tpov_0062:10d1 |  | PodAi.Keys | same | the keys | W |
| 0x2EF27 | 346 | PoD tpov_0062:11e7 |  | PodAi.CheckMorale | same | morale | W |
| 0x2F081 | 293 | PoD tpov_0062:135f |  | PodAi.Moves.WeaponWorth | small change | a weapon's worth: 0 for a missile weapon under water | W |
| 0x2F1A6 | 1562 | PoD tpov_0062:14e5 |  | PodAi.Ready | same | readying | W |
| 0x2FB43 | 108 | PoD tpov_0130:01a0 |  | CombatMap.Pod line | same | the line | W |
| 0x2FBAF | 281 | PoD tpov_0130:0247 |  | CombatMap.Pod line | same | a step on the line | W |
| 0x2FCC8 | 359 | PoD tpov_0130:03ec |  | CombatMap.PodSightWalk | same | the sight walk | W |
| 0x2FE2F | 822 | PoD tpov_0130:0549 |  | CombatMap.IsDirToward | same | the facing cone | W |
| 0x30177 | 824 | PoD tpov_0130:08d7 |  | CombatMap.PodAreaSearch | same | the area search | W |
| 0x2B9FD | 79 | PoD tpov_00ec:36c5 |  | CombatMap.DirectionTowardPod | same | the direction | W |
| 0x2B3DD | 568 | PoD tpov_0135:122b |  | PodCombatSquares.Place | same | a creature is put on the map | W |
| 0x2B075 | 872 | PoD tpov_0135:0f14 |  | PodCombatSquares.Down | small change | a creature leaves the map; an acid square (0x46) stays, like the clouds 0x1C and 0x1D, and takes no body picture | W |
| 0x2AEF1 | 388 | PoD tpov_0135:0d94 |  | CombatMap.ProbePod | same | the scan of a square | W |
| 0x29C92 |  | DKoK not located |  | PodRays.Search | same | 1 unless the fighter can attack its target (0x28AFE) and the line to it is free | W |
| 0x2A215 |  | DKoK not located |  | FightSearch.EnemiesNear | same | lists the fighters of the other side within a range, nearest first | N |
| 0x2B69A |  | DKoK not located |  | CombatMap.GroundPod | same | the real terrain of a cell: under a cloud (27, 28, 29, 70) or a body (31) | W |
| 0x2B800 |  | DKoK not located |  | CombatMap.DirectionTowardPod | same | the direction between two cells: straight when the slope is under 0.41 or over 2.41 | W |
| 0x2F9D1 |  | DKoK not located |  | CombatMap.PodAreaSearch | same | sorts the found fighters by distance, then direction | W |
| 0x2CC6B |  | PoD tpov_0065:0f66 |  | FightPlacement.Pod, FightPlacement.Dqk | small change | each creature's combat data (24 bytes). New: with game byte 0x3C (under water) every party member gets effect 149; a carrier of effect 213 faces 2 | W |
<!-- /gen:area-combat -->

## Levels, experience, training

<!-- gen:area-levels -->
| DQK | Bytes | Partner | What / ids | C# (ours or the partner) | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x0BB19 | 158 | DKoK tpov_00cf:382c |  | PodTraining.DqkRow | same | the experience row of a class: cleric by deity, fighter, knight by order, ranger, mage by robe, thief, paladin | W |
| 0x0BBC5 | 233 | DKoK tpov_00cf:38c7 |  | PodTraining.DqkCanTrain | small change | the ready-to-train flag (record 0xCD); only a Rose knight is freed from the race table, a Sword knight is not, though he can train (dqk-party.md section 4) | W |
| 0x0BCAE | 116 | DKoK tpov_00cf:3c02 |  | PodRecalc.ConstitutionHitPoints, PodTraining.HitPoints | same | hit points a level for Constitution | W |
| 0x62B8C | 160 | DKoK tpov_00cf:382c |  | PodTraining.ExperienceFor | changed | experience of a level: the table up to 17, from 18 level 17's plus (level - 17) x the row's increment (DS:028C); nothing above 40; the table's own level 18 entries are never read | W |
| 0x3F512 | 2132 | DKoK tpov_0061:43b6 |  | PodTraining.DqkTrain | changed | training: every class with the experience goes up at once, also one the hall does not teach (Death Knights raises the taught ones only); the shared experience is cut to one below the level after next, before the question is asked; the cut can use a stale class level (community report DQK-B3); race limits DS:17DC; free training switch DS:BD92 | W |
| 0x48710 | 226 | DKoK tpov_0061:4da1 |  | PodTraining.Advance | same | the next knight's order: order + 1, then levels fall until the experience fits | W |
| 0x487F2 | 1089 | DKoK tpov_0061:4ea4 |  | PodTraining.Knight | same | asks for it: level 3 (Crown) or 4 (Sword), the order's experience and the six ability minimums | W |
| 0x600FB | 679 | DKoK tpov_0092:3454 |  | PodModify.DqkMaxHp | small change | the highest hit points possible; class limits DS:640A 10 10 10 10 11 12 11 | W |
| 0x603BE | 567 | DKoK tpov_0092:3193 |  | PodTraining.HitPoints | small change | hit points gained or lost: the better of two rolls; past the limit fighter and paladin 3, knight, ranger and thief 2, cleric and mage 1 (jump table 0x604A8) | W |
| 0x6060B | 120 | DKoK tpov_0092:310e |  | PodModify.Dqk.cs, PodTraining.HitPoints | same | Constitution bonus of a class | W |
| 0x61CFF | 403 | DKoK tpov_00e5:0000 |  | PodRecalc.DqkClericSlots | changed | the cleric's bonus slots by Wisdom; levels 6 and 7 need 17 and 18 | W |
| 0x61E92 | 69 | PoD tpov_0102:06d7 |  | PodRecalc.SlotsDqk | same | the mage's levels 6, 7, 8 and 9 need Intelligence 12, 14, 16 and 18 | W |
| 0x61ED7 | 1534 | DKoK tpov_00e5:0000 |  | PodRecalc.SlotsDqk | changed | the four slot rows by class level, for levels above Pools'; item effect 0x81 doubles mage level 5 | W |
| 0x624E1 | 752 | DKoK tpov_00e5:050b |  | PodRecalc.ClassDqk | changed | the class values: to-hit table DS:6359 with levels capped at 21, attacks (knight, fighter, paladin 3 at 7 and 4 at 13; ranger 8 and 15), + 1 for deity 3 and for deity 6 on dwarves, then slots, saves and thief skills | W |
| 0x627E3 | 383 | DKoK tpov_00e5:0b3d |  | PodRecalc.ClassDqk (thief skills) | same | thief skills by level, race and Dexterity | W |
| 0x62962 | 510 | DKoK tpov_00e5:08ff |  | PodRecalc.ClassDqk (saves) | small change | the saves: the best of the classes, level capped at 21; the rows of levels 19 to 21 are zero, so nearly every save succeeds (see Saves); the Constitution bonus on save 0 is added inside the class loop, so once a class (Death Knights once) | W |
| 0x4F66D | 696 | DKoK tpov_0068:14c7 |  | DqkEffects.Drain | changed | level drain: experience halfway, then the class values and the spells over the slots | W |
| 0x4F41D | 592 | DKoK tpov_0068:1288 |  | DqkEffects.TrimSpells | same | forgets the memorised spells above the slots; called by the drain only | W |
<!-- /gen:area-levels -->

## Creation and Modify

<!-- gen:area-creation -->
| DQK | Bytes | Partner | What / ids | C# (ours or the partner) | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x3D455 | 318 | DKoK tpov_0061:05c7 |  | PodStartMenuHost.DqkCreate, DqkCharacterCreation | changed | the order of creation: race, gender, class, alignment, deity, age and dice, name, portrait, "Save?", spells, kit; Death Knights asks the deity before the alignment | W |
| 0x3CF2C | 1321 | none |  |  | screen | the page of buttons (race, gender, class, alignment) | N |
| 0x3CA41 | 237 | DKoK tpov_0061:05c7 |  | DqkCharacterCreation.ClassChoices | small change | which classes a race may take (DS:0328, 29 bytes a race) | W |
| 0x3C7E3 | 310 | DKoK tpov_0061:05c7 |  | DqkCharacterCreation.AlignmentChoices | small change | the alignments a class may take: lists by class (DS:0563, 21 bytes), dwarves have their own; Death Knights filters them by the deity | W |
| 0x3C919 | 217 | DKoK tpov_0061:05c7 |  | DqkCharacterCreation.AlignmentChoices | small change | the same table for the page | W |
| 0x3DB70 | 639 | DKoK tpov_0061:05c7 |  | DqkCharacterCreation.DeityChoices | changed | the deity, after the alignment: from the good or the neutral list; the dwarves' always deity 6 | W |
| 0x3DDFF | 226 | DKoK tpov_0061:05c7 |  | DqkCharacterCreation.PickDeity | same | the deity's special spells and to-hit + 1 for deity 3, and for 6 on dwarves (not turning); Death Knights' ids renumbered | W |
| 0x3BCF9 | 250 | DKoK not located |  | DqkCharacterCreation.PickClass | same | the race's effects and size; inside Death Knights' creation 0061:05c7, not compared line by line | W |
| 0x3B27F | 358 | DKoK tpov_0061:05c7 |  | DqkCharacterCreation.PickClass | changed | the class levels and the start experience: knight 1,000,001, two classes 500,000, three 333,333, one class 1,000,001 (set by 0x3C6CA); a paladin starts with effect 8 (Death Knights 0x2D) | W |
| 0x3B407 | 2278 | DKoK tpov_0061:05c7 |  | DqkCharacterCreation.Bound | small change | an ability after its dice: age steps, race limits, class minimums, exceptional Strength; the rule for Wisdom under 13 can never fire here (0x3B9E6) | W |
| 0x3BF50 | 1145 | DKoK tpov_0061:05c7 |  | DqkCharacterCreation.Roll | changed | the dice (best of six for each ability, race change inside), the first spells, 200 steel, then training in free mode until no class goes up | W |
| 0x3C3E5 | 707 | DKoK tpov_0061:05c7 |  | DqkCharacterCreation.Age | small change | age by race and class: + 10 for one class, and cleric/thief takes the cleric's column (Death Knights: no + 10, the mage's column) | W |
| 0x3D593 | 1041 | DKoK tpov_0061:05c7 |  | DqkCharacterCreation.MageSpells | changed | the mage's first spells by robe and slot level; Death Knights gives a fixed few | W |
| 0x3D9A4 | 460 | DKoK tpov_0061:4bea |  | DqkCharacterCreation.GiveItems | changed | the first kit by race and class (DS:180D), from ITEM.DAT (id = row + 1) | W |
| 0x3A4C1 | 677 | none |  | DqkDkkImport.FightIcon | new | the portrait number by race, gender, class and alignment | W |
| 0x3BE78 | 216 | none |  |  | screen | reroll, modify or keep | N |
| 0x3F173 | 579 | DKoK tpov_0061:25d4 |  | PodStartMenuHost.Modify, DqkTakeOff | same | Modify: only before play; takes readied items off first | W |
| 0x3DF5E | 345 | DKoK tpov_0061:42d4 |  | PodModify.MinHp, KnightLeast | changed | the lowest hit points Modify allows: with the terms past the level limit, the knight's missing; a negative Constitution bonus is ignored (Death Knights sums the levels and keeps it) | W |
| 0x3E13E | 361 | DKoK tpov_0061:25d4 |  | PodModify (Kept: DqkSlotsOf) | small change | Modify's Keep: slots, first spells (also chosen again, 0x3F479 and 0x3D593), rolled hit points from the shown ones | W |
| 0x3E2A7 | 455 | DKoK tpov_0061:25d4 |  | PodModify | same | Modify Strength and its percentage | W |
| 0x3E49E | 279 | DKoK tpov_0061:25d4 |  | PodModify | same | Modify Intelligence | W |
| 0x3E5E5 | 298 | DKoK tpov_0061:25d4 |  | PodModify | same | Modify Wisdom | W |
| 0x3E73F | 279 | DKoK tpov_0061:25d4 |  | PodModify | same | Modify Dexterity | W |
| 0x3E886 | 430 | DKoK tpov_0061:25d4 |  | PodModify | same | Modify Constitution, hit points follow | W |
| 0x3EA64 | 380 | DKoK tpov_0061:25d4 |  | PodModify | same | Modify Charisma; a paladin of race 3 keeps at least 17 | W |
<!-- /gen:area-creation -->

## Transfer

<!-- gen:area-transfer -->
| DQK | Bytes | Partner | What / ids | C# (ours or the partner) | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x33EC5 | 2451 | none |  | DqkDkkImport.Record | new | a Death Knights record (216 bytes) to ours: byte copies, class 7 to 1, level slot 7 to 1, former levels cleared, hit points cut to the highest possible, a portrait | W |
| 0x33E37 | 142 | none |  | DqkDkkImport.Record | new | reads the record, refuses another size | W |
| 0x34858 | 291 | none |  | DqkDkkImport.Import | new | the effects file, ids through 0x34E27; at most 15 | W |
| 0x34E27 | 236 | none |  | DqkDkkImport.Effect | new | effect ids Death Knights to ours: a table of 34; ten ids become 0 | W |
| 0x3497B | 982 | none |  | DqkDkkImport.Item | new | the items file (at most 16): three name words through 0x34D51, spells of scrolls through 0x35003, item type 52 to 51, type 54 dropped; every other type number is kept (see Transfer) | W |
| 0x34D51 | 134 | none |  | DqkDkkImport.Word | new | item name words: a table of 20 | W |
| 0x35003 | 234 | none |  | DqkDkkImport.Spell | new | spell ids: a table of 36 | W |
| 0x35181 | 375 | none |  | DqkDkkImport.Record | new | the caster file: memorised and known spells through 0x35003, the four slot rows as they are | W |
| 0x33CE2 | 341 | none |  | DqkCharacterLoad.Settle | new | loads one Death Knights character | W |
| 0x352F8 | 104 | none |  | DqkCharacterLoad.Load | new | Add's load of a character: then the armour values and the class values (slots rebuilt) | W |
| 0x35D2F | 696 | none |  | DqkCharacterLoad.LoadParty (class values too, original-bugs.md) | new | loads a whole Death Knights save: NPCs dropped, armour values only (slots not rebuilt) | W |
| 0x365F1 | 270 | DKoK tpov_005a:1d90 |  | PodJoin.Join | same | joins the party: the first free icon number 0 to 7, the count + 1; an NPC gets its class values | W |
| 0x4800C | 839 | DKoK tpov_0061:343c |  | PodStartMenuHost.DqkAdd, PodAdd.Test | small change | Add: six players, eight members, three rangers, no double name | W |
<!-- /gen:area-transfer -->

## Camp

<!-- gen:area-camp -->
| DQK | Bytes | Partner | What / ids | C# (ours or the partner) | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x44AD8 | 649 | DKoK tpov_0057:0664 |  | DqkCamp.SlotsLeft | small change | the free slots of a class and level; its own Intelligence and Wisdom limits are new and never bite, the slot rows are already 0 there | W |
| 0x44EEB | 873 | DKoK tpov_0057:09c7 |  | PodCampSpells.SlotTable, DqkCamp.MoonBonus | same | what can be memorised, with the deity's special spells and the mages' moon bonus (one or two spells more); nine levels, ids renumbered | W |
| 0x453E3 | 560 | DKoK tpov_0057:0f67 |  | PodCampSpells.RunMemorize | same | Memorize | W |
| 0x45314 | 207 | PoD tpov_006b:086a |  | DqkCamp.SortMemorised | small change | sorts the memorised spells upwards, empty places last | W |
| 0x44984 | 68 | DKoK tpov_0057:0556 |  | PodCampMagic.ClearPending | same | gives up the picks of this visit | W |
| 0x449C8 | 218 | DKoK tpov_0057:0e9b |  | PodCampMagic.ClearScrollMarks | same | the same for scribing | W |
| 0x45613 | 995 | DKoK tpov_0057:115d |  | PodCampSpells.RunScribe | small change | Scribe: also from the scrolls inside a bundle; asks first when scribing is under way | W |
| 0x44E38 | 179 | DKoK tpov_0057:091c |  | PodCampSpells.RunCast, PodCampCheck.Allowed | same | Cast in camp | W |
| 0x4525C | 184 | DKoK tpov_0057:0dee |  | PodCampMagic.RestForPreparation | same | Rest for the hours the picks need | W |
| 0x442C1 | 467 | DKoK tpov_0057:0023 |  | PodCampMagic.PrepMinutes, DqkCamp.PreparedLevel | same | rest time: 4 hours, 6 with a spell of level 3 or more, and 15 minutes a spell level | W |
| 0x45A66 | 955 | none |  |  | screen | the page of effects | N |
| 0x46589 | 88 | PoD tpov_006b:1807 |  | PodCampFix, Drained | same | levels lost to a drain | W |
| 0x465E1 | 303 | DKoK tpov_0057:2ebc |  | PodCampFix, Needs | small change | FIX counts who needs what; the counts for lost levels and the dead go to the pointer, so they stay 0 (original slip) | W |
| 0x46731 | 386 | DKoK tpov_0057:22db |  | PodCampFix, Capacity | changed | FIX: the cures the party can cast: known spells x slots of the level, not the memorised ones; spells 89 and 105 read the slots of a wrong level | W |
| 0x468B3 | 183 | DKoK tpov_0057:23f3 |  | PodCampFix, RollDice | same | FIX: dice of the healing spells | W |
| 0x469B2 | 410 | DKoK tpov_0057:2537 |  | PodCampFix, RestTime | small change | FIX: time to memorise them again, shared by the healers | W |
| 0x46B4C | 513 | DKoK tpov_0057:258c |  | PodCampFix, SecondRound | small change | FIX: time for the other cures | W |
| 0x46D4D | 155 | DKoK tpov_0057:2947 |  | PodCampFix, hand out | same | FIX hands out the hit points | W |
| 0x46DE8 | 1176 | DKoK tpov_0057:2a73 |  | PodCampFix, the cures | changed | FIX casts: restoration, blindness, stone, poison, resurrection, curses, disease | W |
| 0x47280 | 620 | DKoK tpov_0057:2fd4 |  | PodCampFix.Run | same | FIX, a rest before and after | W |
| 0x45F4B | 283 | DKoK tpov_0057:1b21 |  | PodCampOrder.MoveUp | same | the order of the party, up | W |
| 0x46066 | 237 | DKoK tpov_0057:1c79 |  | PodCampOrder.MoveDown | same | the order of the party, down | W |
<!-- /gen:area-camp -->

## Treasure

<!-- gen:area-treasure -->
| DQK | Bytes | Partner | What / ids | C# (ours or the partner) | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x4A8B3 | 908 | PoD tpov_004f:072b |  | PodAfterCombat.Results | small change | after the fight: who lives, who fled, the lost | W |
| 0x4A51B | 556 | DKoK tpov_003b:0000 |  | PodAfterCombat.DqkSpoils, Share | changed | the fallen's money and items; experience: the monsters' own, coins and gems, 400 a plus of items, divided by the members in the fight | W |
| 0x4A747 | 330 | DKoK tpov_003b:02fa |  | PodAfterCombat.Award | same | a tenth more for a high prime ability (cleric's Wisdom over 14, the others over 15); two classes a half, three a third each; no bonus for a knight; nothing for the animated or who was not in the fight | W |
| 0x4A32B | 496 | DKoK not located |  | PodAfterCombat.Bundle | same | joins bundles in the pile, up to 255; compares the pile item's charges and effects with themselves, so different ones join too (original slip) | W |
| 0x4926A | 124 | DKoK tpov_009d:00ba |  | PodMoney.Add | same | a member's money when overloaded | W |
| 0x492E6 | 171 | DKoK tpov_009d:03b9 |  | PodMoney.Pool | same | Pool | W |
| 0x49391 | 77 | DKoK tpov_009d:0484 |  | PodMoney.Share (who shares) | same | who shares | W |
| 0x493DE | 978 | DKoK tpov_009d:04dc |  | PodMoney.Share | same | Share | W |
| 0x497B0 | 195 | DKoK tpov_009d:0912 |  | PodMoney.Take | same | takes money | W |
| 0x49873 | 681 | none |  |  | screen | the money page | N |
| 0x49B1C | 80 | PoD tpov_00b5:0e45 |  | PodMoney.Holds | same | what is left | W |
| 0x49B6C | 1583 | DKoK tpov_009d:0dc2 |  | PodItems.Appraise | small change | appraises gems and jewels by a 1d100 table; sold, or kept as an item whose value is twice the appraisal | W |
| 0x4AEDE | 323 | DKoK tpov_003b:0ce8 |  | PodHostScreens.DqkTake | same | takes an item | W |
| 0x4B021 | 402 | DKoK tpov_003b:0dfc |  | ShellTreasure.Take | same | Take | W |
| 0x4B1B3 | 785 | DKoK tpov_003b:0eed |  | ShellTreasure.Run, PodAfterCombat.DetectSpell | same | the treasure menu; Detect Magic by spells 5, 11, 77 and 60 | W |
| 0x4B67C | 447 | PoD tpov_004f:145f |  | PodAfterCombat.Run | same | leaves the pile | W |
| 0x41D43 | 219 | none |  | DqkItems.RandomScroll | new | treasure item 255: a mage scroll with three random mage spells for a white or red robe, worth 3,000; the robe byte is read one spell too far (0x41D0E), so spells of the wrong robe come up | W |
| 0x5FB6F |  | DKoK tpov_0092:2a0a |  | PodMoney | same | overload: more than 15 items unless it stacks with an equal one (byte 0x36 below 2), or a weight above Strength's allowance + 1500 | W |
| 0x5F32C |  | PoD tpov_00b5:0000 |  | PodMoney.Trade (carries it) | same | the most a character can carry: Strength's allowance + 1500 | W |
| 0x491F0 |  | PoD tpov_00b5:005e |  | PodShop.Allowance | same | would this weight be too much; gives back what still fits | W |
| 0x4B4D0 |  | PoD tpov_004f:1308 |  | PodAfterCombat.RemoveMonsters | same | after the fight: whoever joined for the fight and the enemies leave; the living joined ones are counted in game byte 0x15 (Pools 0x14) | W |
| 0x4B5B7 |  | none |  | Fight.DqkHandBack | new | after the fight the weapons stuck in statues (DS:B415, effects 153 and 187) go back to their owners | W |
<!-- /gen:area-treasure -->

## Shops, temple, items

<!-- gen:area-shops -->
| DQK | Bytes | Partner | What / ids | C# (ours or the partner) | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x4C8B1 | 68 | DKoK tpov_0038:0000 |  | PodTemple.Ask | same | asks to do it anyway when nothing is wrong | W |
| 0x4BCE0 | 584 | DKoK tpov_003e:0453 |  | PodShop buy | same | buys: price x the shop's step (1/16 to 8, game byte 0x28), a bundle by its count, at least 1; from the member, then the pool | W |
| 0x4B855 | 628 | DKoK tpov_003e:00b1 |  | PodShop.BuyRow, PodShop.Price | same | the list with the same prices | W |
| 0x4BAE5 | 313 | DKoK tpov_003e:033b |  | PodShop.Copy | small change | takes the item; a bundle of scrolls is always refused (0x5EB25) | W |
| 0x4BF44 | 638 | PoD tpov_0052:071e |  | PodHostScreens.Shop | same | the shop | W |
| 0x4C1F0 | 568 | PoD tpov_0046:000e |  | PodHostScreens.Vault | changed | the vault, a place of its own with steel, gems and up to 50 items | W |
| 0x4C434 | 637 | DKoK tpov_0092:2077 |  | PodItems.Sell | same | sells for half the value x the count; a scroll bundle not by its count | W |
| 0x4C6B1 | 512 | DKoK tpov_0092:21d3 |  | PodItems identify | small change | Identify for 20 steel (Death Knights 100); not for scroll bundles | W |
| 0x4C8F5 | 115 | DKoK tpov_0038:0053 |  | PodTemple.Run | same | temple, cure blindness; free, as in Death Knights | W |
| 0x4C968 | 219 | DKoK tpov_0038:00ab |  | PodTemple.Run | changed | temple, cure disease works: seven disease effects end (Death Knights' row does nothing) | W |
| 0x4CA43 | 293 | DKoK tpov_0038:00b0 |  | PodTemple.Run | small change | temple, cures of 1d8, 2d8 + 1, 3d8 + 3 and Heal, which leaves 1d4 missing and ends effects 0x21 and 0x44; free | W |
| 0x4CB70 | 212 | DKoK tpov_0038:01fc |  | PodTemple.Run | same | temple, raise dead: status 1 or 6, not elves; status 8 gets a text of its own | W |
| 0x4CC44 | 229 | DKoK tpov_0038:02a0 |  | PodTemple.Run | same | temple, neutralise poison | W |
| 0x4CD29 | 171 | DKoK tpov_0038:0368 |  | PodTemple.Run | same | temple, remove curse | W |
| 0x4CDD4 | 122 | DKoK tpov_0038:0404 |  | PodTemple.Run | same | temple, stone to flesh | W |
| 0x4CE4E | 119 | DKoK tpov_0038:045f |  | PodTemple.Run | same | temple, restoration through spell 0x66 when one of the seven class levels is below its undrained one | W |
| 0x4CEC5 | 717 | DKoK tpov_0038:04e2 |  | ShellTemple.Run, PodTemple.Run | same | the temple's list of eleven, no prices | W |
| 0x4D1AA | 508 | PoD tpov_004c:0921 |  | PodTemple.Repair | same | the temple cures the whole party | W |
| 0x4D3A6 | 235 | PoD tpov_004c:0b3c |  | PodHostScreens.Temple | same | the temple | W |
| 0x5D51C | 416 | none |  |  | screen | an ability on the sheet | N |
| 0x5E8C3 | 610 | DKoK tpov_0092:1aff |  | PodItems.Halve, DqkBundles.Halve | small change | halves a bundle; a scroll bundle is split by its scrolls | W |
| 0x5EB8A | 411 | DKoK tpov_0092:1be6 |  | PodItems.Join | same | joins bundles of a member | W |
| 0x5FCFE | 97 | DKoK tpov_0092:2e95 |  | PodTownScreens.CanLay | small change | may lay on hands: also a former paladin, as in Pools; effect 0x8C marks today's use | W |
| 0x5FD5F | 81 | DKoK tpov_0092:2ee0 |  | PodTownScreens.CanCure | same | may cure disease | W |
| 0x5FDB0 | 281 | DKoK tpov_0092:2f47 |  | PodPaladin.Lay | small change | lay on hands; also ends effect 0xB9 | W |
| 0x5FEC9 | 289 | DKoK tpov_0092:3018 |  | PodPaladin.Cure | same | the paladin's cure of disease; effect 0x6E marks it used | W |
| 0x5F35C | 190 | DKoK not located |  | PodMoney.Trade | same | trades money: refused when the receiver could not carry it | W |
| 0x5F41A | 860 | none |  |  | screen | Trade money between members: who (0x60695), which kind, how much, then 0x5F35C | N |
| 0x5CBB0 | 1412 | none |  |  | screen | the character sheet | N |
| 0x5D6BC | 646 | none |  |  | screen | its menu | N |
| 0x5DAF1 | 1956 | DKoK tpov_0092:0c66 |  | PodTownScreens.ItemsEntries, PodItemsRules.Command, ShellItems.Run | small change | the items page: Ready, Use, Trade, Deposit in the vault or Drop, Halve (under 16 items), Join, Sell and Id in a shop | W |
<!-- /gen:area-shops -->

## Script opcodes

The other opcodes: survey-dqk.md's table and dqk-ecl.md section 5.

<!-- gen:area-script -->
| DQK | Bytes | Partner | What / ids | C# (ours or the partner) | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x41810 | 309 | DKoK tpov_0041:1c8a |  | EclVm.PodDamage | same | DAMAGE: hurts who is in play (record 0x18B set, Death Knights tests the status); one left dying is only out cold | W |
| 0x41591 | 180 | DKoK tpov_0041:1a7f |  | PodRob.Items | same | ROB: items by chance | W |
| 0x4150F | 130 | DKoK tpov_0041:1a00 |  | PodRob.Money | same | ROB: money by a percentage | W |
| 0x423E7 | 389 | DKoK tpov_002f:1933 |  | EclVm.PodTreasure, PodPoolItem | small change | 27 TREASURE: steel, gems and jewels, then a count and items; item 255 is random | W |
| 0x4256C | 867 | DKoK tpov_002f:1ca2 |  | EclVm.PodDamage | changed | 2E DAMAGE: with a saving throw the branches "everyone" and "one at random" are exchanged (original bug, original-bugs.md); the rest as Death Knights | W |
| 0x428CF | 266 | DKoK tpov_002f:2177 |  | EclVm.PodSpell | same | 3B SPELL: who has it memorised, 255 for nobody | W |
| 0x429D9 | 479 | DKoK tpov_002f:25f1 |  | EclVm.PodAddExp | changed | 41 XPAWARD: v2 x 100, split by the number of classes; everyone in play or the chosen member | W |
| 0x42BB8 | 171 | DKoK tpov_002f:1a76 |  | EclVm.PodRob | same | 28 ROB | W |
| 0x42C63 | 89 | DKoK tpov_002f:0472 |  | EclVm.DqkLoadMon | changed | 0B LOADMON only notes id, count and picture, up to 14 kinds; COMBAT loads them (0x43042) | W |
| 0x43071 | 158 | DKoK tpov_002f:038f |  | EclVm SETUPMON | small change | 0C SETUPMON: distance at most 2 | W |
| 0x431FB | 165 | PoD tpov_0040:16b8 |  | EclVm FIND ITEM | same | 32 FINDITEM | W |
| 0x4333B | 113 | DKoK tpov_002f:210f |  | EclVm.DqkAddNpc | same | 36 ADDNPC: morale v / 2 | W |
| 0x433AC | 252 | PoD tpov_0040:2066 |  | EclVm.PodDestroyItems | same | 40 DESTROYITEMS | W |
| 0x434A8 | 202 | DKoK not located |  | EclVm.PodFindName | changed | 37 FINDNPC: by name; the member's index, bit 0x80 when out of play, 255 for nobody | W |
| 0x4361E | 371 | PoD tpov_0040:251f |  | EclVm.PodShop | small change | 3C TREASURESET: ranges DS:75C6 and DS:75D8, items DS:75EA, then the shop | W |
| 0x3253B | 374 | DKoK tpov_002f:16ec |  | EclVm.PodCombat | changed | 24 COMBAT: vault, then temple, else fight and treasure; no shop branch | W |
| 0x329E5 | 89 | DKoK tpov_002f:24b6 |  | EclVm FIND SPECIAL | same | 3F HASEFFECT | W |
| 0x3208A | 94 | DKoK tpov_002f:01fb |  | EclVm RANDOM | same | 08 RANDOM | W |
| 0x31FE2 | 160 | DKoK tpov_002f:014a |  | EclVm ADD SUB DIV MUL | same | 04 to 07, DIV leaves the remainder in game byte 0x29 | W |
| 0x41D0E | 53 | none |  | DqkItems.RandomScroll | new | which spells a robe's scroll may hold | W |
| 0x43C07 | 154 | DKoK tpov_0054:018e |  | PodExplore.OverlandMove | same | a step in the wilderness: 0 to 37 by 0 to 14 | W |
| 0x43A6A | 188 | DKoK tpov_0054:0000 |  | PodExplore.ForwardKey | small change | a step in a dungeon; the grid's size from the map header (DS:CA08) instead of 16 x 16 | W |
| 0x42CBC |  | DKoK tpov_002f:0472 |  | EclVm.DqkBuildQueue | small change | loads a monster and its copies: hit points and highest hit points x (difficulty + 1) / 4 for difficulty 1 to 5, both 1 when either is 0; at most 40 fighters in all (Death Knights 63) | W |
| 0x43042 |  | none |  | EclVm.DqkBuildQueue | new | COMBAT loads every kind LOADMON noted | W |
| 0x419CE |  | none |  | EclVm.PodCombatFighters | new | ten fighters of the terrain (DS:75AA by game byte 0x3A: 20 20 42 17 61 21 7), up to 50 fighters; status 9 and record 0x9B with 0x32 set; on the enemy's side for terrain 5 | W |
| 0x40483 |  | DKoK not located |  | PodHostScreens.FreeAhead | same | how far off an encounter starts: 2 outdoors, else the open cells ahead, at most 2 | W |
| 0x40637 |  | none |  |  | screen | which part of the script's address space a number belongs to: 1-400h game, 401-800h member, 8000-AEE2h script | N |
| 0x406CD |  | DKoK not located |  | EclMemory.Dqk read | changed | reads a member's field (dqk-ecl.md) | W |
| 0x40992 |  | DKoK not located |  | EclMemory write | changed | writes a game, member or script value (dqk-ecl.md) | W |
| 0x40B57 |  | DKoK not located |  | EclMemory read | changed | reads a game value (dqk-ecl.md) | W |
| 0x41E1E |  | DKoK tpov_0041:0a9a |  | EclMemory.Dqk write | changed | writes a member's field (dqk-ecl.md) | W |
| 0x40673 |  | none |  |  | screen | the member's place in the party | N |
| 0x40D19 |  | none |  |  | screen | writes a text into the game bytes | N |
| 0x40DA2 |  | none |  |  | screen | unpacks a text of 6 bits a letter | N |
| 0x40614 |  | none |  |  | screen | one letter of it | N |
| 0x40ED8 |  | none |  |  | screen | reads a text from the game bytes or the script | N |
| 0x41286 |  | none |  |  | screen | COMPARE of two texts: the six flags, by 0x43791, 0x43874, 0x43957 and 0x439E0 | N |
| 0x43791 |  | none |  |  | screen | text greater | N |
| 0x43874 |  | none |  |  | screen | text less | N |
| 0x43957 |  | none |  |  | screen | text greater or equal: true only when the first begins with the second (original slip) | N |
| 0x439E0 |  | none |  |  | screen | text less or equal: true only when the second begins with the first (original slip) | N |
| 0x41346 |  | none |  |  | screen | COMPARE of two numbers (dqk-ecl.md) | N |
| 0x413AC |  | none |  |  | screen | GOSUB: puts the return address on the stack | N |
| 0x41446 |  | DKoK not located |  | EclVm.PodCall 2 | same | the script's step forward, over the map's edge to the other side | W |
| 0x41645 |  | none |  |  | screen | skips an instruction after a false IF | N |
| 0x41793 |  | none |  | none | dead | the highest and lowest half movement of the party; no caller found | N |
| 0x402C1 |  | none |  |  | screen | a script's start: five entry addresses; clears 50 game bytes on a new area | N |
| 0x403D8 |  | none |  |  | screen | loads a script block | N |
| 0x4204D |  | none |  |  | screen | NEWECL | N |
| 0x420AC |  | none |  |  | screen | LOADFILES: map and walls | N |
| 0x40415 |  | none |  |  | screen | reads a monster record with its items and effects | N |
| 0x4310F |  | none |  |  | screen | APPROACH: the distance - 1 and the picture | N |
| 0x4313C |  | none |  |  | screen | INPUTNUMBER | N |
| 0x43188 |  | none |  |  | screen | INPUTSTRING | N |
| 0x432A0 |  | none |  |  | screen | WHO: picks a member | N |
| 0x42151 |  | none |  |  | screen | VMENU | N |
| 0x422B7 |  | none |  |  | screen | HMENU | N |
| 0x43572 |  | none |  |  | screen | a text and a wait | N |
| 0x43B26 |  | DKoK not located |  | PodExplore.Move3D | same | a step in the dungeon: over the map's edge to the other side; one minute, ten when searching | W |
| 0x441B3 |  | DKoK not located |  | PodExplore.Step | same | leaves the move menu: takes the step when the way is open | W |
| 0x43DC5 |  | none |  |  | screen | the move menu: turn, area map, cast, view, encamp, search, look | N |
| 0x60D84 |  | PoD tpov_012a:048a |  | PodExplore.Passage | small change | may one pass a side of a map square: a side without a wall yes, else its 2 bits; off the map refused with DS:AE63 0 or 80, else the map wraps. New: the map's own height and width (its bytes 0 and 1) instead of 16 x 16 | W |
| 0x60F08 |  | PoD tpov_012a:05b9 |  | PodExplore.Wall | small change | the wall picture of a side: 4 bits; the map's own size. New: a square off the map always wraps; Pools gives no wall there with DS:AE63 0 or 80 | W |
| 0x6103B |  | PoD tpov_012a:06bc |  | PodExplore.EventByte | small change | the event byte of a map square; the map's own size | W |
| 0x610E7 |  | PoD not located |  | AreaMap.BackdropBits | same | the backdrop bits of a map square | W |
| 0x61BC3 |  | PoD tpov_012a:1150 |  | PodGame.Load3DMap | small change | loads a map: height and width in its first two bytes, then from byte 8 four planes of height x width (Pools: always 0x402 bytes, 16 x 16); game byte 0xC6 keeps its number | W |
| 0x2BD62 |  | PoD tpov_0065:008d |  | ArenaBuilder.WallKind | same | combat map from the dungeon: 1 closed, 3 a wall that can be passed, 0 open; outside the map open only east and west along the party's row. The map's own size, up to 39, where Pools has 16 x 16 | W |
| 0x2BDDF |  | PoD tpov_0065:010f |  | ArenaBuilder.WallBetween | same | the wall between two cells from both sides | W |
| 0x2BF75 | 529 | PoD tpov_0065:02a5 |  | ArenaBuilder.CornerNorthWest (dqk) | small change | fight map: the north west corner; no wall north, a door west and both neighbours open give terrain 14, Pools 1 | W |
| 0x2C397 |  | PoD tpov_0065:065f |  | ArenaBuilder.BuildDungeonPod | same | builds the dungeon's combat map from 5 x 13 cells | W |
| 0x2CB2B |  | PoD tpov_0065:0e34 |  | ArenaBuilder.BuildOutdoorPod | small change | builds the wilderness' combat map; the feature class of the ground's kind (global byte 0x1A2), Pools always 15 | W |
| 0x2F817 | 279 | PoD tpov_0062:02e8 |  | PodAi.SpellOrder | small change | the memorised spells by priority; from slot 0, Pools from slot 1 | W |
<!-- /gen:area-script -->

## Screens and small helpers

<!-- gen:area-screens -->
| DQK | Bytes | Partner | What / ids | C# (ours or the partner) | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x40515 |  | none |  |  | screen | the encounter picture by distance | N |
| 0x41011 |  | none |  |  | screen | marks the hot letters of a menu | N |
| 0x410FF |  | none |  |  | screen | asks a menu in a line | N |
| 0x4120A |  | none |  |  | screen | asks a menu in a list | N |
| 0x41945 |  | none |  |  | screen | draws the view again when something changed | N |
| 0x41F93 |  | none |  |  | screen | prints a script text | N |
| 0x43CA1 |  | none |  |  | screen | the journal's list of entries | N |
| 0x44221 |  | none |  |  | screen | draws the party's marker on the wilderness map | N |
| 0x44282 |  | none |  |  | screen | takes it off | N |
| 0x23BD5 |  | none |  |  | screen | draws a missile's picture | N |
| 0x23C23 |  | none |  |  | screen | builds its four frames | N |
| 0x23C70 |  | none |  |  | screen | screen address of a column | N |
| 0x23C7F |  | none |  |  | screen | screen address of a row | N |
| 0x23C8E |  | none |  |  | screen | draws a block | N |
| 0x23CAF |  | none |  |  | screen | flies a missile between two cells | N |
| 0x24301 |  | none |  |  | screen | shows a spell's missile and its hit | N |
| 0x24864 |  | none |  |  | screen | the combat screen again, at the map's middle | N |
| 0x249BF |  | none |  |  | screen | shows an area spell | N |
| 0x24B98 |  | none |  |  | screen | a missile's frame by direction | N |
| 0x28E07 |  | none |  |  | screen | moves the aim cursor | N |
| 0x28E36 |  | none |  |  | screen | walks the aim cursor to a cell | N |
| 0x29C3B |  | none |  |  | screen | flies a missile between two fighters | N |
| 0x2A32A |  | none |  |  | screen | a cell of a big fighter's footprint (DS:62CB, up to six cells) | N |
| 0x2A397 |  | none |  |  | screen | screen places of all fighters | N |
| 0x2A404 |  | none |  |  | screen | frees the picture buffer | N |
| 0x2A414 |  | none |  |  | screen | draws the cells round a fighter | N |
| 0x2A57D |  | none |  |  | screen | draws one cell and who stands there | N |
| 0x2A650 |  | none |  |  | screen | the map of who stands where, from places and footprints | N |
| 0x2A788 |  | none |  |  | screen | terrain and fighter of a cell; 0 outside 50 x 25 | N |
| 0x2A7F4 |  | none |  |  | screen | draws a cell or a whole fighter | N |
| 0x2A917 |  | none |  |  | screen | is the cell on the 7 x 7 screen | N |
| 0x2A946 |  | none |  |  | screen | is a fighter on the screen, whole or in part | N |
| 0x2AA06 |  | none |  |  | screen | scrolls the screen to a cell | N |
| 0x2AB66 |  | none |  |  | screen | scrolls and draws the fighters | N |
| 0x2ACCB |  | none |  |  | screen | turns a fighter and draws it; effect 0xD5 keeps it facing 2 | N |
| 0x2AE0A |  | none |  |  | screen | a fighter's column | N |
| 0x2AE39 |  | none |  |  | screen | a fighter's row | N |
| 0x2AE69 |  | none |  |  | screen | a fighter's size | N |
| 0x2AE99 |  | none |  |  | screen | a fighter's number | N |
| 0x2B615 |  | none |  |  | screen | centres on a fighter | N |
| 0x2B687 |  | none |  |  | screen | copies the screen buffer | N |
| 0x2BA4C |  | none |  |  | screen | draws a terrain cell, clouds and bodies on it | N |
| 0x2BD62 |  | none |  | ArenaBuilder.WallKind | screen | combat map from the dungeon: 1 closed, 3 a wall that can be passed, 0 open; outside the map open only east and west along the party's row | N |
| 0x2BDDF |  | none |  | ArenaBuilder.WallBetween | screen | the wall between two cells from both sides | N |
| 0x2C397 |  | none |  | ArenaBuilder.BuildDungeonPod | screen | builds the dungeon's combat map from 6 x 13 cells | N |
| 0x2C473 |  | none |  |  | screen | a wilderness table | N |
| 0x2CB2B |  | none |  | ArenaBuilder.BuildOutdoorPod | screen | builds the wilderness' combat map | N |
| 0x2CB60 |  | none |  |  | screen | loads the tiles and builds the map | N |
| 0x2CE07 |  | none |  |  | screen | outside the 11 x 6 placing table: true only when both numbers are (original slip) | N |
| 0x2F9B0 |  | none |  |  | screen | sign of a number | N |
<!-- /gen:area-screens -->

## Routines without a row

Routines over 12 bytes in the overlays that hold rules. Those under "Not read" were not sorted: treat each as unread.

<!-- gen:norow -->
Not read:


Read, no rule in them:

- 0x44AA2: loop over the party
- 0x459F6: list node of a menu
- 0x45E21: magic menu
- 0x46153: alter menu of the camp
- 0x462C5: speed and level menu
- 0x4635B: text speed
- 0x46492: alter menu, order and icons
- 0x46710: helper: is the status not 0
- 0x4696A: helper of the camp's Fix: the party's missing hit points
- 0x474EC: camp menu
- 0x4773D: keys of the camp menu
- 0x478D7: start menu
- 0x47B9F: start menu, choices
- 0x47FBF: is the name already in the party
- 0x48353: delete a character from disk
- 0x48619: drop a character (Pools tpov_0075:23ca)
- 0x4AC3F: victory text
- 0x4AE24: treasure list
- 0x4B83B: clears the treasure state
- 0x4BC1E: funds text (Pools tpov_0052:0020)
- 0x4DF4F: carries a message of the effects (Pools tpov_007c:00a0, same)
- 0x52E42: fills the effect handler table
- 0x5332E: fills the effect handler table, second half
- 0x53775: calls the handler of an effect id
- 0x59C97: text "casts"
- 0x59D7B: fills the spell routine table
- 0x59F52: fills the spell routine table, second half
- 0x5A47C: spell menu
- 0x5A6C6: spell list builder
- 0x5A8AC: spell list builder
- 0x5BBED: clamps a map square (Pools tpov_00bb:161e, same)
- 0x5BC2A: collects the squares of a line for the cone (Pools tpov_00bb:1669, same)
- 0x5C360: title of the spell menu
- 0x5D140: character sheet drawing
- 0x5D20E: character sheet drawing
- 0x5EB25: helper: counts the scroll bundles of the party
- 0x5F089: money menu
- 0x5F136: money menu
- 0x5F319: helper: takes a weight off word 0x56
- 0x5F349: helper: adds a weight to word 0x56
- 0x5F776: helper: money laid down, into the pool
- 0x5F7E2: money menu
- 0x5FFEA: yes or no
- 0x600AC: double click timer
- 0x600B9: double click timer
- 0x60695: choose a character
- 0x608ED: area map
- 0x60AAC: 3D view setup
- 0x60ABE: 3D view setup
- 0x60ADB: 3D view setup
- 0x60AFC: backdrop drawing
- 0x60C26: 3D view drawing
- 0x60D15: 3D view drawing
- 0x60D3E: helper: is the square on the map
- 0x6113A: 3D view drawing
- 0x61A32: 3D view drawing
- 0x61A6A: 3D view drawing
- 0x61A7D: 3D view drawing
- 0x61CCF: 3D view drawing
<!-- /gen:norow -->

## Work list for G6, in order

Sizes: small = under an hour of porting, medium = one step of a lane, large = a lane.

1. **Record and tables** (medium). A creature layout for the 414-byte record; effect and spell ids as Pools', then 128 to 148 through a map to Death Knights'.
2. **Runs on the Pools or Death Knights code once the layout is there** (medium). Rows with *same* and a located partner: most of effects 1 to 127,
   spell routines, area shapes, sight and steps, magic resistance, temple, FIX's hand-out, order change, thief skills.
3. **Class lists** (small): the table above, 0x07202.
4. **Changed numbers** (small each): save roll with the moon 0x08576; experience 0x62B8C with DS:028C; race limits DS:17DC; hit point limits DS:640A;
   class values 0x624E1; difficulty 0x08461; spell level by class and robe 0x0B4E0.
5. **Slots** (medium): 0x61ED7, 0x61CFF, 0x61E92, moon spells and deity spells at 0x44AD8 and 0x44EEB.
6. **Changed handlers of effects 1 to 127** (medium): the rows with *small change* and *changed*; 7 and 48 are empty here.
7. **Death Knights' effects under new ids** (small to medium): 128 to 148.
8. **New effects 149 to 215** (large): exact rules in `dqk-effects.md`; about 65 handlers; breaths and gazes share shapes, the second-form creatures (151 to 167) belong together.
9. **New spell routines** (medium): 138 to 140 (0x598A7, 0x59910, 0x59A29), class 3 and 4 casting (0x5A311, 0x5C2EF).
10. **Under water** (medium): attack, movement, spells, computer's choice of weapon.
11. **Turning** (small): table DS:5A6A; the rule, the cap of six with it, is Death Knights'.
12. **After the fight** (medium): 0x4A8B3, 0x4A51B, 0x4A747.
13. **Training** (small): 0x3F512, dqk-party.md section 4. The original raises a class the hall does not teach too; ours does the same (s236: the program is matched).
14. **Creation** (large): deities, first spells, kit, dice, start experience (0x3D455 on), dqk-party.md sections 1 to 3.
15. **Transfer** (medium): 0x33EC5, 0x3497B, 0x34858, 0x35181 and the three id tables; the item types are done (dqk-dkk-import.md); port the recalculations and rebuild slots, saves and attacks for
    every member, not only NPCs as the program does (DQK-B9; s236: an original fault, mended).
16. **Camp and FIX** (medium): 0x46731, 0x46DE8.
17. **Vault and shop lists** (medium): 0x4C1F0, 0x4361E, the random scroll 0x41D43.
18. **Read first**: the *not read* rows, then the routines without a row. Effects, Common, Spells, Combat and overlays 07 to 11 are done.

To rebuild the tables: `python3 tools/scripts/ledger/dqk_ledger.py`.
