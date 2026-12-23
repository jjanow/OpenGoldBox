# The Dark Queen of Krynn routine ledger: rules routines (DQK.EXE v1.1)

The rules routines of `DQK.EXE` v1.1 (combat, spells, effects, saves, experience, training, treasure, prices, script opcodes, camp,
creation, transfer), each with its nearest partner in Pools of Darkness v1.10 (PoD) or Death Knights of Krynn v1.10 (DKoK). No
game code was run and nothing is ported yet. Dark Queen is rewritten in C, so instructions can't be compared: a
pair rests on the dispatch tables, constants, record offsets and call order in the decompiled text. Screen, menu, file and sound
routines are not rows.

Addresses are file offsets in `DQK.EXE`; the root part is linear + 0x2400. DS is file 0x63A20. Partners are `tpov_NNNN:off` of their own
program. The text is in the project folders' `decomp/*.c` (`dqk`, `pod110`, `dkok110`).

## How to read a row

- **Verdict**: *same* = the rule reads the same; *small change* = a number or a test; *changed* = more; *new* = no partner; *not read*.
  With `[?]` the partner routine was not located, or a script paired it by likeness: the row says what Dark Queen does, and the verdict is from knowing the older
  game, not from a comparison. Compare before reusing the port.
- **C# port**: what the partner's ledger row names. Empty = that row names none, or the partner was not located.
- **St**: P read, U not read, N a screen. There is no W: nothing is hosted.
- An effect with an empty difference was compared by script only (at most 8 words and a third of the partner apart, after renaming cells).
- Record offsets of ours are in `dqk-program-tables.md`; game bytes are those of `dqk-ecl.md`.

## Totals

<!-- gen:totals -->
| Area | Rows | same | small change | changed | new | dead | not read | screen |
|---|---|---|---|---|---|---|---|---|
| Effects | 212 | 84 | 39 | 16 | 63 | 0 | 10 | 0 |
| Common | 43 | 20 | 14 | 4 | 4 | 0 | 0 | 1 |
| Spells | 125 | 96 | 25 | 1 | 3 | 0 | 0 | 0 |
| Combat | 100 | 57 | 19 | 1 | 0 | 0 | 21 | 2 |
| Levels | 18 | 8 | 4 | 6 | 0 | 0 | 0 | 0 |
| Creation | 25 | 12 | 3 | 7 | 1 | 0 | 0 | 2 |
| Transfer | 13 | 1 | 1 | 0 | 11 | 0 | 0 | 0 |
| Camp | 22 | 14 | 3 | 4 | 0 | 0 | 0 | 1 |
| Treasure | 17 | 11 | 2 | 2 | 1 | 0 | 0 | 1 |
| Shops | 31 | 21 | 3 | 2 | 0 | 0 | 2 | 3 |
| Script | 22 | 14 | 2 | 3 | 1 | 0 | 2 | 0 |
| **total** | **628** | 338 | 115 | 46 | 84 | 0 | 35 | 10 |

137 of them have a partner that was not located or only paired by script (verdict with `[?]`). A routine with several effect ids has a row for each.
<!-- /gen:totals -->

## What the reading settled

### Ids

- **Effects**: 1 to 127 are Pools' ids, 128 to 148 are Death Knights' handlers under new numbers, 149 to 215 are new. 216 and up are empty (0x52DBF).
  128, 144 and 157 have no entry of their own in the table; effect 151 is in no class list `[?]`.
- **Spells**: 1 to 126 are Pools' ids. Class 3 is the deity's special spells (57 protection from evil 10', 59 silence, 60 detect magic, 61
  remove curse, 62 bless, 63 charm, 64 burning hands). Class 4 is item powers, cast at level 12; Pools' 57, 59 to 65, 95, 97 and 99 moved
  to 127 to 137. 65, 95, 97 and 99 have no routine. 138 to 140 are new monster powers.

### Saves

- 0x08576: 1 fails, 20 succeeds, else 1d20 + record 0xCB + modifier + the mage's moon (- 1, 0, + 1) must reach record 0x8B + category.
- 0x62962 keeps the lowest number over the classes. The table rows of levels 19 to 21 are zeros and higher levels read row 21, so
  **from level 19 a save fails only on a 1** (or with a large negative modifier). It is a gain, not a loss.
- Constitution (dwarves, kender, item effect 6) is added to save 0's number, as in the
  Champions and Death Knights ports (`CokRecalc.SavesOf`).

### Experience and training

- 0x62B8C reads the table up to level 17, then adds DS:028C's increment. The three knight orders share 500,000, so Crown level 18 costs
  3,200,000 and Sword 4,000,000, although the table's own unread entries say 3,000,000 and 3,850,000. The Rose's 5,500,000 agrees.
- 0x3F512 cuts the shared experience to one below the level after next. This happens only to a member who could have gone two levels
  in a class he trains; a class at its race limit is left out. Players report a loss at every training (DQK-B3); the code does not show that.

### Low Intelligence and Wisdom

The slot builder (0x61E92, 0x61CFF) applies the limits, but runs only at creation, Add, training, a change of order, drain, restoration and for
NPCs. Loading a whole Death Knights save (0x35D2F) does not run it, so those members keep their slots until one of these happens. The
memorize screen (0x44AD8) has limits of its own, one level too high.

### Transfer from Death Knights

- One character (Add, 0x352F8) or a whole save (0x35D2F). NPCs of a save stay behind.
- Item type numbers are copied unchanged but for 52 (to 51) and 54 (dropped). Dark Queen's `ITEMS.DAT` has types inserted, so many numbers
  from 54 up mean something else: Death Knights' 75 (held in a hand, no armour) is 76 here, and 75 is a protective cloak. A transferred item of
  such a type would turn into another kind, but none of Death Knights' templates, monsters or item lists has one, and DQK-B2's scroll is type
  0x26, the same in both games (dqk-dkk-import.md section 4).

### Under water

Game byte 0x3C: fire does nothing, lightning becomes a burst, movement is a third without effect 150 (free action), missile weapons are refused.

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
| DQK | Bytes | Partner | What / ids | C# port of the partner | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x4DFC2 | 20 | PoD tpov_007c:0128 | effect 1 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4DFD6 | 34 | PoD tpov_007c:013e | effect 2 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x537B9 | 108 | PoD tpov_007c:017a | effect 3 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4DFF8 | 28 | PoD tpov_007c:020f | effect 4 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x52DBF | 5 | PoD tpov_007c:328d | effect 5 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same | no handler: a flag other rules test | P |
| 0x4E014 | 20 | PoD tpov_007c:0230 | effect 6 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x53825 | 5 | PoD tpov_007c:0244 | effect 7 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | changed | empty: Pools' attack roll + 1 against a flag 4 creature is gone | P |
| 0x4E028 | 46 | PoD tpov_007c:027e | effect 8 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4E056 | 46 | PoD tpov_007c:02b9 | effect 9 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4E084 | 36 | PoD tpov_007c:02f4 | effect 10 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x5382A | 178 | PoD tpov_007c:031b | effect 11 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | sets morale 100; on "add" only when the param's bit 0x20 is clear; a creature with no combat record is skipped | P |
| 0x4E0A8 | 5 | PoD tpov_007c:03ff | effect 12 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | not read | script comparison only: 1 words differ, the partner has 0 | U |
| 0x4E0AD | 27 | PoD tpov_007c:0406 | effect 13 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4E0C8 | 5 | PoD tpov_007c:0424 | effect 14 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | not read | script comparison only: 1 words differ, the partner has 0 | U |
| 0x4E0CD | 119 | PoD tpov_007c:042b | effect 15 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | the add uses effect 0x1A (26) as the next step where Pools re-adds 15 `[?]` read at 0x4E0CD: the id pushed is 0x1A | P |
| 0x4E144 | 5 | PoD tpov_007c:04b3 | effect 16 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | not read | script comparison only: 1 words differ, the partner has 0 | U |
| 0x4E149 | 45 | PoD tpov_007c:04ba | effect 17 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4E176 | 45 | PoD tpov_007c:04f1 | effect 18 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x52DBF | 5 | PoD tpov_007c:328d | effect 19 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same | no handler: a flag other rules test | P |
| 0x4E1A3 | 36 | PoD tpov_007c:051b | effect 20 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x538DC | 155 | PoD tpov_007c:0542 | effect 21 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | a spell being cast is lost through 0x0AF26; text "is silenced" only when the combat byte + 2 was set | P |
| 0x4E1C7 | 96 | PoD tpov_007c:060d | effect 22 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | says "dies from poison" and adds Pools' lock round the removal of effect 15 | P |
| 0x4E227 | 435 | PoD tpov_007c:068b | effect 23 | PodHost.ReadyItem, PodReady.ReadyInFight | small change | item type 6, name word 0x79, effect 0x17; not added above 15 items (record 0xC9) | P |
| 0x52DBF | 5 | PoD tpov_007c:328d | effect 24 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same | no handler: a flag other rules test | P |
| 0x4E3DA | 54 | PoD tpov_007c:0886 | effect 25 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | not read | script comparison only: 6 words differ, the partner has 15 | U |
| 0x53977 | 52 | PoD tpov_007c:08b6 | effect 26 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | not read | script comparison only: 23 words differ, the partner has 22 | U |
| 0x4DF9D | 18 | PoD tpov_007c:00f5 | effect 27 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4E410 | 212 | PoD tpov_007c:0903 | effect 28 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | only in a fight and only for a single target or a spell without an area (spell row + 0x13); Pools tests the effect lock instead | P |
| 0x4E4E4 | 30 | PoD tpov_007c:09e5 | effect 29 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x539AB | 145 | PoD tpov_007c:0a11 | effect 30 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | a creature with no combat record is skipped | P |
| 0x4DF9D | 18 | none | effect 31 |  | same | the routine of effect 27 | P |
| 0x53A3C | 179 | PoD tpov_007c:0aea | effect 32 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | the save is type 4; ends effects 4 and 0x20 | P |
| 0x4E502 | 36 | PoD tpov_007c:0bb2 | effect 33 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4E526 | 61 | PoD tpov_007c:0be1 | effect 34 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x53AEF | 389 | PoD tpov_007c:0c4a | effect 35 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | a creature with no combat record is skipped; the bands 1-10, 11-60, 61-80, 81-100 and the closing save (type 4, -2) are Pools' | P |
| 0x4E563 | 21 | PoD tpov_007c:0e16 | effect 36 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x53D3C | 45 | PoD tpov_007c:0e2d | effect 37 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | a creature with no combat record is skipped; attack roll 0xFF | P |
| 0x4E0A8 | 5 | PoD tpov_007c:03ff | effect 38 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | not read | script comparison only: 1 words differ, the partner has 0 | U |
| 0x4E578 | 83 | PoD tpov_007c:0e5b | effect 39 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4E5CB | 51 | PoD tpov_007c:0ed5 | effect 40 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | stops a spell of a level below 8 `[?]` what differs from Pools | P |
| 0x4E6C2 | 69 | PoD tpov_007c:0fee | effect 41 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4E707 | 67 | PoD tpov_007c:1030 | effect 42 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | does nothing while effect 0x96 (150) is on | P |
| 0x4E74A | 102 | PoD tpov_007c:105c | effect 43 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | changed | Pools counts down a charge; here Strength (record 0x79) falls by 1 an hour, below 4 effect 0x1F | P |
| 0x4E7B0 | 146 | PoD tpov_007c:10f1 | effect 44 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | 1 damage every 10 minutes; at 1 hit point effect 0x1F | P |
| 0x4E028 | 46 | PoD tpov_007c:027e | effect 45 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4E056 | 46 | PoD tpov_007c:02b9 | effect 46 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4E842 | 28 | PoD tpov_007c:119e | effect 47 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4E85E | 5 | PoD tpov_007c:11c1 | effect 48 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | changed | empty: Pools' attack roll - 4 is gone | P |
| 0x4E863 | 79 | PoD tpov_007c:11e4 | effect 49 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4E8B2 | 92 | PoD tpov_007c:1237 | effect 50 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | changed | cold with the save made (DS:B182) does nothing at all, else half and save + 2; fire not saved x 2 | P |
| 0x4DF9D | 18 | none | effect 51 |  | same | the routine of effect 27 | P |
| 0x4DF9D | 18 | none | effect 52 |  | same | the routine of effect 27 | P |
| 0x4DF9D | 18 | none | effect 53 |  | same | the routine of effect 27 | P |
| 0x4E90E | 76 | PoD tpov_007c:126e | effect 54 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | changed | as 50 with fire and cold exchanged | P |
| 0x4E95A | 5 | PoD tpov_007c:12a5 | effect 55 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | not read | script comparison only: 1 words differ, the partner has 0 | U |
| 0x4E95F | 66 | PoD tpov_007c:12ac | effect 56 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4E9A1 | 63 | PoD tpov_007c:12f6 | effect 57 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | only magic damage (element 8) of a spell below level 5 | P |
| 0x4E9E0 | 480 | PoD tpov_007c:134e | effect 58 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same | gaze "turns to stone": mirror (0x3B) and reflection (0x48) as Pools; the save category is pushed at 0x4E9E0 | P |
| 0x4EBC0 | 5 | PoD tpov_007c:152f | effect 59 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | not read | script comparison only: 1 words differ, the partner has 0 | U |
| 0x4EC1C | 13 | PoD tpov_007c:15aa | effect 60 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4EC29 | 93 | PoD tpov_007c:15b8 | effect 61 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | 2 off per die, not below the dice count (DS:B7F4); save + 4; non-magic fire does nothing | P |
| 0x4EC86 | 72 | PoD tpov_007c:161f | effect 62 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4ECCE | 63 | PoD tpov_007c:1672 | effect 63 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | as 57 for its level | P |
| 0x4ED0D | 27 | PoD tpov_007c:1760 | effect 64 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | not read | script comparison only: 2 words differ, the partner has 5 | U |
| 0x53E4F | 87 | PoD tpov_007c:178e | effect 65 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | save type 1 | P |
| 0x4ED28 | 83 | PoD tpov_007c:17f2 | effect 66 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4ED7B | 72 | PoD tpov_007c:1841 | effect 67 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x53EA6 | 210 | PoD tpov_007c:18ad | effect 68 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | Intelligence and Wisdom 3; loses the spell being cast; clears the slots marked with bit 0x80 | P |
| 0x4EDC3 | 56 | PoD tpov_007c:19aa | effect 69 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4EDFB | 315 | PoD tpov_007c:1a05 | effect 70 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | gaze within 1 square: element 0x10, save, not with effect 0x7E: "stares blankly" effect 0x23 for 1d10 + 2 | P |
| 0x4EF36 | 26 | PoD tpov_007c:1b4e | effect 71 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4EF50 | 5 | PoD tpov_007c:1b7a | effect 72 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | not read | script comparison only: 1 words differ, the partner has 0 | U |
| 0x4EF55 | 27 | PoD tpov_007c:1b81 | effect 73 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4EF70 | 19 | PoD tpov_007c:1ba0 | effect 74 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | changed | not removed: attack rate x 2 (Pools: nothing) | P |
| 0x53F78 | 87 | PoD tpov_007c:1bba | effect 75 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | against flag 1 of record 0xC8: damage 6d6 + damage bonus, attack roll + 1 | P |
| 0x4EF83 | 19 | PoD tpov_007c:1c1f | effect 76 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x53FCF | 284 | PoD tpov_007c:1c42 | effect 77 | EffectHandlers.Pod | same | berserk; picks the target from the near list | P |
| 0x4EF96 | 15 | PoD tpov_007c:1da3 | effect 78 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4EFA5 | 188 | PoD tpov_007c:1db6 | effect 79 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | magic fire heals to the maximum, electricity slows (0x2A, 3 minutes); then everything is stopped | P |
| 0x4F061 | 67 | PoD tpov_007c:1ec3 | effect 80 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4F0A4 | 67 | PoD tpov_007c:1f06 | effect 81 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4F0E7 | 67 | PoD tpov_007c:1f52 | effect 82 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x54A51 | 868 | PoD not located | effect 83 |  | changed `[?]` | one breath routine for 83, 84, 85, 96, 180, 202, by a table of shape and element: 83/84 fire (0x21), length 9, width 3, 83's damage 18 dice + 12; 85 and half of 202 cold (0x22), 7, 3; 96 acid (0x20), 6, 1; 180 death (0x60), 8, 1; 202's other half paralysis 0x34 for 10, 5, 4; 3 a fight; any target of the breather's own side cancels it | P |
| 0x54A51 | 868 | none | effect 84 |  | changed | the routine of effect 83 | P |
| 0x54A51 | 868 | none | effect 85 |  | changed | the routine of effect 83 | P |
| 0x4F12A | 27 | PoD tpov_007c:1fa3 | effect 86 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x52DBF | 5 | PoD tpov_007c:328d | effect 87 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same | no handler: a flag other rules test | P |
| 0x4F145 | 62 | PoD tpov_007c:1fbe | effect 88 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4F183 | 65 | PoD tpov_007c:2003 | effect 89 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x5466F | 492 | PoD not located | effect 90 |  | changed `[?]` | breath 0x20, length by 0x5BCDF (0xFF, 3): "poison" (90) or "steam" (204); damage = maximum hit points, save half; 3 a fight | P |
| 0x5485B | 299 | PoD not located | effect 91 |  | small change `[?]` | lightning 0x24, bounces through 0x56E32; damage = maximum hit points; 3 a fight | P |
| 0x4F1C4 | 19 | PoD tpov_007c:2054 | effect 92 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4F1D7 | 14 | PoD tpov_007c:206a | effect 93 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4F1E5 | 104 | PoD tpov_007c:2078 | effect 94 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4F26F | 45 | PoD tpov_007c:2100 | effect 95 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x54A51 | 868 | none | effect 96 |  | changed | the routine of effect 83 | P |
| 0x4F29C | 94 | PoD tpov_007c:212c | effect 97 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4F31C | 26 | PoD tpov_007c:21ad | effect 98 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4F336 | 43 | PoD tpov_007c:21cc | effect 99 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same | 1 in 4: 8 attacks half-steps, else 4 | P |
| 0x4F361 | 188 | PoD tpov_007c:2209 | effect 100 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | enemies below level 7 without 0x78 and 0x5C get 0x78, no save | P |
| 0x540EB | 37 | PoD tpov_007c:2827 | effect 101 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same | the level drain 0x4F66D, 1 level | P |
| 0x54110 | 37 | PoD tpov_007c:284f | effect 102 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same | the level drain 0x4F66D, 2 levels | P |
| 0x4F925 | 13 | PoD tpov_007c:2877 | effect 103 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x54135 | 99 | PoD tpov_007c:2885 | effect 104 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | damage 4d6 (element 9), save type 4 for half | P |
| 0x4F932 | 87 | PoD tpov_007c:28ea | effect 105 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | only within 1 square; ranger level (class 4) | P |
| 0x4F989 | 18 | PoD tpov_007c:295c | effect 106 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x54198 | 241 | PoD tpov_007c:297a | effect 107 |  | same | berserk (the second one) | P |
| 0x54289 | 99 | PoD tpov_007c:2a92 | effect 108 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | damage 2d6 (element 9), save type 4 for half | P |
| 0x52DBF | 5 | PoD tpov_007c:328d | effect 109 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same | no handler: a flag other rules test | P |
| 0x4F99B | 46 | PoD tpov_007c:2af7 | effect 110 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x542EC | 56 | PoD tpov_007c:2b2a | effect 111 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4F9C9 | 156 | PoD tpov_007c:2b79 | effect 112 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | attacker within 1 square; the attacker takes twice the damage as element 8 under spell 0x55; the cells are put back | P |
| 0x4FA65 | 61 | PoD tpov_007c:2c10 | effect 113 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4FAA2 | 484 | PoD tpov_007c:2c72 | effect 114 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | gaze, save; failed and no 0x7E: 0x34 "paralyzed" for 10 | P |
| 0x54324 | 76 | PoD tpov_007c:2e7e | effect 115 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4FC86 | 547 | PoD tpov_007c:2ee2 | effect 116 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | picks the damage kind DS:B2EF 1 to 6: a die + damage bonus + 4 each; the six dice are pushed at 0x4FC86 `[?]` not listed | P |
| 0x29D31 | 787 | PoD tpov_00a1:4c33 | effect 117 | PodEffects.Handler, EffectHandlers.PodEyeRays, PodNested | small change | the beholder's rays: same order by distance (2, 3, 4, 5 squares), then spells 0x54, 0x37, 0x15 once each | P |
| 0x4FEB5 | 20 | PoD tpov_007c:30df | effect 118 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4FEC9 | 114 | PoD tpov_007c:30fe | effect 119 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | changed | tests element 1 (fire), Pools element 0 (a weapon): a ward of param x 12 points | P |
| 0x4FF3B | 30 | PoD tpov_007c:319d | effect 120 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x54289 | 99 | PoD tpov_007c:31bc | effect 121 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same | same routine as 108 | P |
| 0x4FF59 | 20 | PoD tpov_007c:3221 | effect 122 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4FF6D | 45 | PoD tpov_007c:3240 | effect 123 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x54986 | 203 | PoD not located | effect 124 |  | small change `[?]` | gaze: Charm Person (spell 10) on the picked target through 0x5C495 | P |
| 0x4FF9A | 13 | PoD tpov_007c:326a | effect 125 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x4FFA7 | 17 | PoD tpov_007c:3278 | effect 126 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | same |  | P |
| 0x52DC4 | 126 | PoD tpov_007c:3294 | effect 127 | PodEffects.Handler, PodGame.UsePodEngine, FightKit | small change | the item's effect byte is at item + 0x37; effect 0x96 is added without the "run on removal" mark | P |
| 0x54370 | 104 | DKoK tpov_0068:0124 | effect 129 | PodEffects.Handler | small change | Death Knights' effect 2. save category 1; failed: effect 0x82 (130) for 3 | P |
| 0x4FFB8 | 18 | DKoK tpov_0068:00e7 | effect 130 | EffectHandlers.CokD2.cs | same | Death Knights' effect 6. the carrier's actions end | P |
| 0x543D8 | 223 | DKoK tpov_0068:0239 | effect 131 | CreatureFacts.cs, EffectHandlers.CokD1.cs | changed | Death Knights' effect 7. the bow and blade of its carrier: within 1 square 1d6 + plus + 2 + Strength bonus, else 1d4 + plus + 1; the attack value is record 0x87 + the bonus | P |
| 0x4FFCA | 24 | DKoK tpov_0068:0ed3 | effect 132 | Fight.CokAttack.cs, CokTrigger, FightKit.cs | small change | Death Knights' effect 41. other kinds of missile always miss | P |
| 0x4FFE2 | 194 | DKoK tpov_0068:186e | effect 133 | EffectHandlers.CokD1.cs | small change | Death Knights' effect 70. fire aura: everybody within 1 square, both sides, 1d6 fire, no save | P |
| 0x500A4 | 20 | DKoK tpov_0068:1c64 | effect 134 | EffectHandlers.CokDragonBane, CokRecalc.StrDamage, EffectHandlers.CokD1.cs | same | Death Knights' effect 75. | P |
| 0x500B8 | 87 | DKoK tpov_0068:1c7e | effect 135 | EffectHandlers.cs, CokTrigger, FightKit.cs | small change | Death Knights' effect 76. as Death Knights' | P |
| 0x5010F | 274 | DKoK tpov_0068:25bb | effect 136 | EffectHandlers.CokD2.cs | same | Death Knights' effect 107. berserk | P |
| 0x50221 | 272 | DKoK tpov_0068:1e47 | effect 137 | CokStench, EffectHandlers.CokD4.cs, CokFaithfulStenchOnCarrier | small change | Death Knights' effect 79. enemies within 1 square: save, not with 0x76: gets 0x94 (148). **The effect is added to the carrier, not to the victim** (0x50221): original bug, see original-bugs.md | P |
| 0x50331 | 13 | DKoK tpov_0068:1f6b | effect 138 | EffectHandlers.CokD2.cs, CokPoisonAttack | same | Death Knights' effect 80. | P |
| 0x5033E | 21 | DKoK tpov_0068:1ff2 | effect 139 | EffectHandlers.CokD2.cs, CokPoisonAttack | same | Death Knights' effect 86. poison, save - 2, through 0x53D69 | P |
| 0x50353 | 5 | DKoK tpov_0068:28df | effect 140 | EffectHandlers.CokD1, CokD2 | same | Death Knights' effect 38. empty | P |
| 0x50358 | 21 | DKoK tpov_0068:2261 | effect 141 | FightSpells.DkkE2.cs, CokTrigger, FightKit.cs | same | Death Knights' effect 96. | P |
| 0x5036D | 13 | DKoK tpov_0068:2276 | effect 142 | FightSpells.DkkE2.cs, CokTrigger, FightKit.cs | same | Death Knights' effect 97. | P |
| 0x5037A | 33 | DKoK tpov_0068:229b | effect 143 | FightSpells.DkkE2.cs, EffectHandlers.cs, CokTrigger | same | Death Knights' effect 99. | P |
| 0x544B7 | 47 | DKoK tpov_0068:282d | effect 145 | EffectHandlers.CokD2.cs | same | Death Knights' effect 115. | P |
| 0x52DBF | 5 | none | effect 146 |  | new | no handler: a flag other rules test | P |
| 0x544E6 | 144 | DKoK tpov_0068:286b | effect 147 | EffectHandlers.CokD2.cs, CokDisrupt | small change | Death Knights' effect 117. flag 0x20 of record 0xC7: x 2; else undead, or one in two of a carrier of 0xC6 (198): status 8 | P |
| 0x5039B | 10 | DKoK tpov_0068:28d3 | effect 148 | EffectHandlers.CokD2.cs | same | Death Knights' effect 118. | P |
| 0x503A5 | 136 | none | effect 149 |  | new | a blow of a weapon: item type byte 7 (blunt / edged) set: damage divided by record 0x196 + 1; through 0x2488F: no damage | P |
| 0x52DBF | 5 | none | effect 150 |  | new | no handler: a flag other rules test | P |
| 0x5042D | 736 | none | effect 151 |  | new | aurak: 25% a breath on the next enemy, 3 a fight: save type 3, failed 20 damage and blind (0x21), saved 10; else two energy bolts, 1d8 + 2 each, the second only when the target still stands | P |
| 0x5070D | 204 | none | effect 152 |  | new | on death: stands again with full strength ("goes mad"), gets 160, 161, 162 and 163 (6), loses its spells | P |
| 0x507D9 | 469 | none | effect 153 |  | new | baaz statue: who hits it within 1 square with 1d20 at least Dexterity - 3 drops the weapon into the pool DS:B415 | P |
| 0x509AE | 96 | none | effect 154 |  | new | sivak: taken off the map (status 10), at most 20 of them in DS:C284 | P |
| 0x4FFCA | 24 | DKoK tpov_0068:0ed3 | effect 155 | Fight.CokAttack.cs, CokTrigger, FightKit.cs | small change | Death Knights' effect 41. the handler of 132 | P |
| 0x50BC8 | 283 | none | effect 156 |  | new | kapak: on death turns the squares round it (one in two, and its own) into acid through 0x50A0E | P |
| 0x50CE3 | 13 | none | effect 158 |  | new | stops effect 0x34 | P |
| 0x52DBF | 5 | none | effect 159 |  | new | no handler: a flag other rules test | P |
| 0x50CF0 | 257 | none | effect 160 |  | new | on the second death: rises in a new form: 165, 210, 166 (3), 167; loses 160, 151, 161, 162, 163 | P |
| 0x50DF1 | 328 | none | effect 161 |  | new | everybody of its own side within 1 square takes 1d6 fire. The test asks for the carrier's own side `[?]` original bug or meant | P |
| 0x50F39 | 25 | none | effect 162 |  | new | attack roll + 2, AC and rear AC + 2 | P |
| 0x50F52 | 170 | none | effect 163 |  | new | when it ends: 165, 166 (3), 213; loses 151, 160, 161, 162 | P |
| 0x52DBF | 5 | none | effect 164 |  | new | no handler: a flag other rules test | P |
| 0x50FFC | 19 | none | effect 165 |  | new | no damage at all | P |
| 0x5100F | 706 | none | effect 166 |  | new | when it ends: explodes: everybody within the list takes dice damage (more with 0xBF, the dice at 0x5100F), a failed save without 152, 160, 166: stunned 0x35 | P |
| 0x512D1 | 393 | none | effect 167 |  | new | the first enemy in reach is zapped (dice at 0x512D1, more with 0xBF); its turn ends | P |
| 0x5145A | 30 | none | effect 168 |  | new | magic fire: + 1 per die | P |
| 0x51478 | 56 | none | effect 169 |  | new | half damage from weapons with a plus | P |
| 0x514B0 | 187 | none | effect 170 |  | new | mummy rot: the victim without 0x32 and 0xD7: effect 0xD7 for 0x3840 minutes and 0xAC with 1d6 in the high bits | P |
| 0x5156B | 207 | none | effect 171 |  | new | every member of its own side `[?]` by 0x244CD: save type 0 or 0x34 for 1d4 "with fear" | P |
| 0x5163A | 152 | none | effect 172 |  | new | Charisma falls by 2, not below 3; the counter in the param's high bits: at the end status 8 | P |
| 0x516D2 | 42 | none | effect 173 |  | new | electricity: no damage, heals 8. **The 1d8 is rolled and thrown away** (0x516D2): original bug | P |
| 0x516FC | 88 | none | effect 174 |  | new | fire or cold: half; saved and the spell has "save negates or half": none | P |
| 0x51754 | 17 | none | effect 175 |  | new | half damage | P |
| 0x51765 | 330 | none | effect 176 |  | new | on the second hit of a round: engulfs: 178 and 177 (2d4) on the victim, 179 on itself; not with 0x96 | P |
| 0x518AF | 46 | none | effect 177 |  | new | a counter; at 0 "suffocates", status 6 | P |
| 0x54576 | 39 | none | effect 178 |  | new | held: its movement is 0 | P |
| 0x518DD | 349 | none | effect 179 |  | new | the holder: each turn an attack of its own on the held one (2 attacks, 1d8 `[?]` record 0x190..0x194) until one of them is down | P |
| 0x54A51 | 868 | none | effect 180 |  | changed | the routine of effect 83 | P |
| 0x51A3A | 48 | none | effect 181 |  | new | regenerates 1 hit point; can stand up again (0x092E7, 0x0B45A) | P |
| 0x51A6A | 412 | none | effect 182 |  | new | on death explodes: everybody within its list without 183, save half; not after 194 | P |
| 0x52DBF | 5 | none | effect 183 |  | new | no handler: a flag other rules test | P |
| 0x51C06 | 159 | none | effect 184 |  | new | disease: the victim without 0x4C gets 0xB9 for 0x5A0; the carrier gets 194 and dies (status 6) | P |
| 0x51CA5 | 33 | none | effect 185 |  | new | when it ends: dies from disease | P |
| 0x51CC6 | 290 | none | effect 186 |  | new | dissolves the victim's worn armour by 1 plus a hit, then the item; the damage is 0 | P |
| 0x51DE8 | 495 | none | effect 187 |  | new | damage divisible by 3 from within 1 square: as 153, the attacker drops the weapon | P |
| 0x51FD7 | 96 | none | effect 188 |  | new | as 154 with its own list DS:AD70 | P |
| 0x52037 | 96 | none | effect 189 |  | new | as 154 with its own list DS:ADC4 | P |
| 0x52DBF | 5 | none | effect 190 |  | new | no handler: a flag other rules test | P |
| 0x52DBF | 5 | none | effect 191 |  | new | no handler: a flag other rules test | P |
| 0x52097 | 28 | none | effect 192 |  | new | cold: damage + 20% | P |
| 0x520B3 | 56 | none | effect 193 |  | new | only weapons and magic: the magic weapon test 0x4EBC5 with 0xFF, no weapon and no magic: no damage | P |
| 0x52DBF | 5 | none | effect 194 |  | new | no handler: a flag other rules test | P |
| 0x527D9 | 121 | none | effect 195 |  | new | somebody with 195 in play: a creature without 203 gets 203 (param 4) | P |
| 0x522EC | 314 | none | effect 196 |  | new | green fire: 1d8 fire a round (every 10 minutes in camp) till 0 hit points, then status 6 | P |
| 0x52426 | 76 | none | effect 197 |  | new | within 1 square only a weapon with a plus hurts | P |
| 0x52472 | 590 | none | effect 198 |  | new | a ray 13 long, 1 wide, once every 6 rounds: dice damage, save half; at 0 hit points status 8 | P |
| 0x526C0 | 67 | none | effect 199 |  | new | save type 4 at - 4 or a 3d6 effect through 0x4DE90 `[?]` read as the attack missing by the number | P |
| 0x5459D | 55 | none | effect 200 |  | new | against flag 0x80 of record 0xC8: damage = the carrier's hit points (a Dragonlance) | P |
| 0x52703 | 214 | none | effect 201 |  | new | a failed save: green fire (196) on the victim | P |
| 0x54A51 | 868 | none | effect 202 |  | changed | the routine of effect 83 | P |
| 0x520EB | 513 | none | effect 203 |  | new | petrifying breath 6 long, 2 wide; one a charge: save or status 7 | P |
| 0x5466F | 492 | none | effect 204 |  | changed | the routine of effect 90 | P |
| 0x52852 | 34 | none | effect 205 |  | new | fire: damage - 20%, save + 4 | P |
| 0x52874 | 132 | none | effect 206 |  | new | save type 0 or 0xCF (207) for 1d4 | P |
| 0x528F8 | 37 | none | effect 207 |  | new | attack roll - 1 | P |
| 0x5291D | 351 | none | effect 208 |  | new | 20% `[?]` 4 in the die at 0x5291D: constricts: as 176 | P |
| 0x52A7C | 515 | none | effect 209 |  | new | a ray 3 long, 2 wide: save or effect 0x34 for 2d4 | P |
| 0x52DBF | 5 | none | effect 210 |  | new | no handler: a flag other rules test | P |
| 0x52C7F | 116 | none | effect 211 |  | new | save type 0: failed 1d6 more damage and 0x34 for 3d6 | P |
| 0x52CF3 | 132 | none | effect 212 |  | new | who hits it within 1 square for less than 16: 3d4 acid | P |
| 0x52DBF | 5 | none | effect 213 |  | new | no handler: a flag other rules test | P |
| 0x545D4 | 155 | none | effect 214 |  | new | against flag 0x80 of record 0xC8: damage 3d12 + 6 + bonus, against one with 0x54 only + 6; the dragon's attack roll on the carrier + 3 | P |
| 0x52D77 | 72 | none | effect 215 |  | new | mummy rot's clock: every 0x3840 minutes calls 0x092E7 (hit points up) with 1 `[?]` | P |
<!-- /gen:effects -->

## Common rules

<!-- gen:area-common -->
| DQK | Bytes | Partner | What / ids | C# port of the partner | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x06DC4 | 169 | PoD tpov_00e2:0000 |  | EffectHandlers.PodInflictStatus | small change | sets the status, hit points 0, drops the effects of the down list, class 13, takes the creature off the map unless status 10 | P |
| 0x06E6D | 368 | PoD tpov_00e2:0104 |  | EffectHandlers.RemoveEffect, PodRemoved, PodRecalc.RemoveEffect | small change | also recounts Charisma after 14, Strength after 12 and 38, Intelligence and Wisdom after 0x44 | P |
| 0x06FDD | 124 | DKoK tpov_00c5:04c9 |  | EffectHandlers.CokMagicResistance, EffectHandlers.CokI.cs | same | magic resistance record 0xCC + 5 x (11 - casting level), as Death Knights (pending effect or element 8) | P |
| 0x07059 | 425 | PoD tpov_00e2:026d |  | EffectHandlers.TriggerEffect, PodTrigger | small change | aura set 0x15, 0x2D, 0x2E, 0x31 as Pools; effect 0xD4 runs on the current creature | P |
| 0x07202 | 3433 | PoD tpov_00e2:04dd |  | EffectHandlers.PodClasses, PodTrigger, PodRolls | changed | the class lists (own table above) | P |
| 0x083D0 | 145 | PoD not located |  |  | small change `[?]` | the roll against a creature's AC: 20 counts 100, 1 misses, 17 to 20 mark DS:C6B9; class 16 | P |
| 0x08461 | 267 | PoD not located |  |  | changed `[?]` | to hit: roll + attack value + the difficulty bonus: + 2, + 1, 0, - 1, - 2 for DS:0027 1 to 5 plus game byte 0x2F for the party, game byte 0x0D.. for the others `[?]`; classes 10 and 16 | P |
| 0x08576 | 226 | DKoK tpov_00c5:10f8 |  | CokExploreRolls.Save, EffectHandlers.SavingThrow, CokExploreRolls.MoonBonus | small change | see "Saves": 1 fails, 20 succeeds, else roll + record 0xCB + modifier + the robe's moon against record 0x8B + category; effect 0x76 rolls a 1 | P |
| 0x08658 | 54 | PoD tpov_00e2:1374 |  | FightRules.Dice | same `[?]` | dice sum | P |
| 0x0868E | 36 | PoD not located |  |  | same `[?]` | dice sum, count and size swapped | P |
| 0x086B2 | 167 | PoD tpov_00e2:13e5 |  | EffectHandlers.AddEffect | same `[?]` | appends the effect at the list's end | P |
| 0x08759 | 193 | PoD not located |  |  | same `[?]` | takes a creature out of the fight with a text | P |
| 0x0881A | 60 | PoD tpov_00e2:1568 |  | Fight.PodAttack, PodCalls | same `[?]` | invisibility ends | P |
| 0x08856 | 96 | PoD not located |  |  | changed `[?]` | the down list: 16 effects at DS:00A2 | P |
| 0x088B6 | 94 | PoD tpov_00e2:160b |  | FightSpells.PodRemoveWithLine, FightSpells.PodLineText, CombatPlayer.SpellEvent | same `[?]` | cure text | P |
| 0x08914 | 35 | PoD not located |  |  | same `[?]` |  | P |
| 0x08937 | 64 | PoD not located |  |  | same `[?]` |  | P |
| 0x08977 | 69 | PoD not located |  |  | same `[?]` |  | P |
| 0x089BC | 66 | PoD not located |  |  | same `[?]` |  | P |
| 0x089FE | 216 | DKoK not located |  |  | changed `[?]` | hit points for Constitution: capped at DS:640A - 1, knight and ranger + 1; warriors + 1 to + 5 (15 to 19), 5 (20), 6 (21-23), 7 (24, 25); others 1 at 15, 2 above | P |
| 0x08AEC | 1036 | DKoK tpov_00c5:16d8 |  | CokAbilities.Recalculate | small change | ability recount: also girdle 0x71; both former and present levels; divided by the number of present classes | P |
| 0x08F04 | 776 | DKoK tpov_00c5:1c52 |  | EffectHandlers.NonWeaponDamage | small change | damage: class 5 or 6, save halves or voids; the element words follow DS bits 1, 2, 4, 0x100 | P |
| 0x0921C | 203 | PoD tpov_00e2:2039 |  | EffectHandlers.AddEffectWithMessage, PodRolls, PodTrigger | same |  | P |
| 0x092E7 | 202 | PoD tpov_00e2:212c |  | PodRecalc.Heal, PodSeams.Heal, PodHost.Heal | small change `[?]` | healing: effect 0xD7 (mummy rot) blocks a cure but not regeneration | P |
| 0x093B1 | 165 | PoD not located |  |  | same `[?]` | puts a dead creature back on the map | P |
| 0x09456 | 177 | PoD tpov_00e2:22b0 |  | EffectHandlers.Clouds.Pod, CombatMap.PodCloudStamp | same `[?]` | clouds put back in the map | P |
| 0x09507 | 598 | PoD not located |  |  | small change `[?]` | removes the first cloud of a creature | P |
| 0x0975D | 75 | none |  |  | new | record 0xC8 bit 0x10 is safe from element 0x80, bit 8 from element 0x40 | P |
| 0x097A8 | 407 | none |  |  | new | the sivaks' death blast: everybody next to each listed one takes dice (0x097A8); then status 6 | P |
| 0x0993F | 332 | none |  |  | new | as 097A8 for the list DS:AD6E | P |
| 0x09A8B | 352 | none |  |  | new | as 097A8 for the list DS:AD6F | P |
| 0x09BF6 | 473 | DKoK tpov_00cf:0029 |  | CokRecalc.Weapon, CokRecalc.cs | small change `[?]` | attack value: elf (race 0, 1) + 1 with swords and bows of types 0x12, 0x13, 0x15 to 0x1B; kender (5) + 2 with the hoopak (0x43) | P |
| 0x09E4E | 286 | PoD tpov_00ec:02ae |  | PodRecalc | same `[?]` | armour class of an item; save bonus (item + 0x31) added only when the type's AC byte is 0x80, that is rings and cloaks | P |
| 0x09FDC | 808 | PoD tpov_00ec:0484 |  | PodItemNames | screen | item name | N |
| 0x0A5F9 | 70 | PoD tpov_00ec:0e7a |  | PodCombatRows.IsHelpless, PodKitAiCalls.Helpless | same `[?]` | helpless: one of 4 effects at DS:6313 | P |
| 0x0A63F | 387 | PoD tpov_00ec:12e6 |  | PodRecalc, PodRoundStart.Movement | small change `[?]` | movement: x 2 with 0x27 and 0x4A, / 2 with 0x2A; the party + game byte 0x1C; / 3 with game byte 0x3C and no 0x96 (under water); 0 with 0xB2 | P |
| 0x0A7C2 | 967 | PoD tpov_00ec:0ebf |  | PodRecalc.Stat, FightPlacement.Pod, PodHost.Recalc | small change `[?]` | recount: item count at 0xC9, encumbrance with the three coin words, two rings | P |
| 0x0AC2D | 119 | DKoK tpov_00cf:14a3 |  | SotsbRecalc.DexMissile, CokRecalc.Weapon, CokRecalc.cs | small change | missile bonus by Dexterity: 16-18 + 1 to 3, 19-20 + 3, 21-23 + 4, 24+ + 5 | P |
| 0x0ACA4 | 164 | PoD tpov_00ec:15e2 |  | PodRecalc.StrengthCode | same `[?]` | Strength row | P |
| 0x0AD48 | 145 | PoD tpov_00ec:167a |  | PodRecalc.StrHit | same `[?]` | Strength's attack bonus | P |
| 0x0ADD9 | 122 | PoD not located |  |  | same `[?]` | Strength's damage bonus | P |
| 0x0AE53 | 211 | PoD not located |  |  | same `[?]` | Strength's weight allowance | P |
| 0x5E515 | 721 | DKoK tpov_0092:1717 |  |  | small change `[?]` | readying: mage robe colours for type 0x27, hoopak for kenders, class bits; level below 10 of a mage `[?]` codes 4 and 6 | P |
<!-- /gen:area-common -->

## Spells

<!-- gen:area-spells -->
| DQK | Bytes | Partner | What / ids | C# port of the partner | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x0B4E0 | 455 | PoD tpov_00ec:2d90 |  | FightSpells.Pod | changed `[?]` | spell class 3 (the deity's special spells) takes the cleric or paladin level, class 4 (item powers) is level 12; the mage's robe: -1 when his moon is in phase 0, + 1 in phase 2 from mage level 6 (Krynn's moons); without a spell class 6, with an item 6 and the cap of 31 as Pools | P |
| 0x5B2FB | 198 | PoD not located |  |  | same `[?]` | ids moved only: 26 is 3780 minutes, 127 and 130 5d4, 128 1d4 x 10 + 40, 122 1440, 121 1d4 + 1, else fixed + per level x level | P |
| 0x5B3D9 | 613 | PoD not located |  |  | small change `[?]` | the touch spell's range is -1 (0xFF) as in Pools; new: a target of status 10, or one with effect 0x96 under spell 0x37, counts as saved | P |
| 0x5B73B | 1124 | PoD not located |  |  | small change `[?]` | spell 0x85 (item) flies as a fire ball; under water spells 51, 87 and 133 show other pictures; else Pools' cast with the give-up question | P |
| 0x5BCDF | 1022 | PoD not located |  |  | same `[?]` | the cone, lengths and widths read alike | P |
| 0x5BBBB | 50 | PoD not located |  |  | same `[?]` |  | P |
| 0x5C0ED | 514 | PoD not located |  |  | small change `[?]` | hold loop: a target with effect 0x96 counts as saved for spells 0x17, 0x31 and 0x5E; race 6 is race 7 here | P |
| 0x5C2EF | 113 | DKoK not located |  |  | same `[?]` | a deity's special spell only when it is among the memorised | P |
| 0x5C495 | 31 | PoD not located |  |  | same `[?]` |  | P |
| 0x5A311 | 353 | PoD tpov_00bb:0000 |  | FightSpells.PodCanCast | small change `[?]` | spell class 3 asks as class 0: Wisdom 9, cleric, paladin from 9 or (knight list) level 6 in class row 1; class 4 never; the armour test in a fight is on race 6 (human) | P |
| 0x5AD2A | 239 | DKoK not located |  |  | small change `[?]` | scrolls by robe: 0x20 white, 0x10 red in the item's byte 0x33 | P |
| 0x5ABAB | 305 | PoD tpov_00bb:0858 |  | PodScrolls | same `[?]` |  | P |
| 0x5AE19 | 1003 | DKoK not located |  |  | small change `[?]` | list builder: mode 4 reads the learn list by robe (white, else red) | P |
| 0x56480 | 223 | PoD not located |  |  | small change `[?]` | the disease cure takes disease 0xB9 and effect 0xD7 with 0xAC too | P |
| 0x56799 | 117 | PoD tpov_00bb:2f81 |  | FightSpells.PodDispelCloudRoll | same `[?]` | the cloud's level is read from the wrong cell when it is the higher one, as in Pools (original bug) | P |
| 0x56CFF | 283 | PoD not located |  |  | small change `[?]` | the removal asks class 9 first, with the effect pending and element 8 | P |
| 0x57114 | 111 | PoD not located |  |  | same `[?]` | the bolt's hit: save type 4 for half | P |
| 0x56E32 | 738 | PoD tpov_00bb:3783 |  | FightSpells.PodBolt | same `[?]` | the bolt's walk | P |
| 0x55762 | 39 | PoD tpov_00bb:1d6c | spell 1, 62 | FightSpells.PodRoutine | same |  | P |
| 0x55789 | 47 | PoD tpov_00bb:1d9f | spell 2 | FightSpells.PodRoutine | same |  | P |
| 0x557B8 | 106 | DKoK not located | spell 3 |  | small change `[?]` | cure light wounds: 1d8, and 1d8 more for a caster of deity 4 | P |
| 0x572EE | 108 | DKoK not located | spell 58 |  | small change `[?]` | cure serious: 2d8 + 1, and 1d8 more for deity 4 | P |
| 0x57733 | 108 | DKoK not located | spell 71 |  | small change `[?]` | cure critical: 3d8 + 3, and 1d8 more for deity 4 | P |
| 0x55822 | 42 | PoD tpov_00bb:1e12 | spell 4 | FightSpells.PodRoutine | same |  | P |
| 0x5584C | 30 | PoD tpov_00bb:1e55 | spell 5, 11, 18, 22, 29, 60, 77 | FightSpells.PodRoutine | same | the plain resolution | P |
| 0x5586A | 30 | PoD tpov_00bb:1e8f | spell 6, 7, 16, 17, 52, 53, 54, 57, 69, 122 | FightSpells.PodRoutine | same | the plain resolution | P |
| 0x55888 | 30 | PoD tpov_00bb:1ece | spell 8 | FightSpells.PodRoutine | same |  | P |
| 0x558A6 | 68 | PoD tpov_00bb:1efc | spell 9, 64 | FightSpells.PodRoutine | small change | no effect under water (global byte 0x3C) | P |
| 0x558EA | 190 | PoD tpov_00bb:1f4f | spell 10, 63 | FightSpells.PodRoutine | same | race 6 is race 7 here | P |
| 0x559A8 | 318 | PoD tpov_00bb:203f | spell 12 | FightSpells.PodRoutine | same |  | P |
| 0x55AF8 | 149 | PoD tpov_00bb:219d | spell 13 | FightSpells.PodRoutine | same |  | P |
| 0x55B8D | 61 | PoD tpov_00bb:223d | spell 14 | FightSpells.PodRoutine | same |  | P |
| 0x55BCA | 96 | PoD tpov_00bb:2284 | spell 15 | FightSpells.PodRoutine | same |  | P |
| 0x55C2A | 30 | PoD tpov_00bb:22e9 | spell 19 | FightSpells.PodRoutine | same |  | P |
| 0x55C48 | 60 | PoD tpov_00bb:2317 | spell 20 | FightSpells.PodRoutine | same |  | P |
| 0x55C84 | 283 | PoD tpov_00bb:236d | spell 21 | FightSpells.PodRoutine | same | the budget 4d4 against 1, 2, 4, 6, 10 (race 7) or 20 by level | P |
| 0x55DA9 | 75 | PoD tpov_00bb:24ac | spell 23, 49, 94 | FightSpells.PodRoutine | same |  | P |
| 0x55DFC | 30 | PoD tpov_00bb:250f | spell 24 | FightSpells.PodRoutine | same |  | P |
| 0x55E1A | 30 | PoD tpov_00bb:2548 | spell 25, 59 | FightSpells.PodRoutine | small change | spells 25 and 59 (a deity's) share it; the Pools item power 59 is 128 now | P |
| 0x55E38 | 155 | PoD tpov_00bb:2581 | spell 26 | PodSlowPoison | same |  | P |
| 0x55ED3 | 208 | PoD tpov_00bb:2625 | spell 27 | FightSpells.PodRoutine | same |  | P |
| 0x55FA3 | 56 | PoD tpov_00bb:270e | spell 28 | FightSpells, PodAsCurse | same |  | P |
| 0x55FDB | 30 | PoD tpov_00bb:275e | spell 30, 50 | FightSpells.PodRoutine | same |  | P |
| 0x55FF9 | 30 | PoD tpov_00bb:2797 | spell 31 | FightSpells.PodRoutine | same |  | P |
| 0x56017 | 79 | PoD tpov_00bb:27d2 | spell 32 | FightSpells.PodRoutine | same |  | P |
| 0x56066 | 30 | PoD tpov_00bb:2833 | spell 33 | FightSpells.PodRoutine | same |  | P |
| 0x56084 | 703 | PoD tpov_00bb:2860 | spell 34, 91, 101 | FightSpells.PodRoutine | same | the three clouds | P |
| 0x56343 | 317 | PoD tpov_00bb:2b20 | spell 35 | FightSpells.PodRoutine | same |  | P |
| 0x5655F | 343 | PoD tpov_00bb:2d20 | spell 36 | FightSpells.PodRoutine | small change | cures disease 0xB9 first | P |
| 0x566B6 | 48 | PoD tpov_00bb:2e8f | spell 37 | FightSpells.PodRoutine | same |  | P |
| 0x566E6 | 30 | PoD tpov_00bb:2ed5 | spell 38 | FightSpells.PodRoutine | same |  | P |
| 0x56704 | 36 | PoD tpov_00bb:2f08 | spell 39, 106 | PodLineText | same |  | P |
| 0x56728 | 113 | PoD tpov_00bb:2f48 | spell 40 |  | same |  | P |
| 0x5680E | 617 | PoD tpov_00bb:3012 | spell 41, 46 | FightSpells.PodRoutine | same | each target; the level read as param AND 0x1F | P |
| 0x56A77 | 56 | PoD tpov_00bb:32c8 | spell 42 | FightSpells.PodRoutine | same |  | P |
| 0x56AAF | 238 | PoD tpov_00bb:3336 | spell 43, 61, 89 | FightSpells, PodHostScreens.TempleSpells | same |  | P |
| 0x56B9D | 30 | PoD tpov_00bb:3446 | spell 44 | FightSpells.PodRoutine | same |  | P |
| 0x56BBB | 30 | PoD tpov_00bb:347f | spell 45 | FightSpells.PodRoutine | same |  | P |
| 0x56BD9 | 294 | PoD tpov_00bb:34ad | spell 47, 115, 133 | FightSpells.PodRoutine | small change | under water only spell 0x33 (lightning) works, as a burst of radius 2; the item power is 0x85: 1d3 x 2 + 1 dice | P |
| 0x56E1A | 24 | PoD tpov_00bb:36ec | spell 48 | FightSpells.PodRoutine | same |  | P |
| 0x57183 | 78 | PoD tpov_00bb:3a62 | spell 51 | FightSpells.PodRoutine | small change | under water the bolt becomes the burst 0x56BD9 | P |
| 0x571D1 | 75 | PoD tpov_00bb:3aa1 | spell 55 | FightSpells.PodRoutine | small change | nothing on a target with effect 0x96 | P |
| 0x5721C | 157 | PoD tpov_00bb:3ad0 | spell 56 | PodLineText | same |  | P |
| 0x572B9 | 53 | PoD not located | spell 127 |  | same `[?]` | item power, was 57 | P |
| 0x5735A | 134 | PoD not located | spell 128 |  | same `[?]` | item power, was 59 | P |
| 0x573E0 | 25 | PoD not located | spell 129 |  | same `[?]` | item power, was 60 | P |
| 0x573F9 | 30 | PoD not located | spell 130 |  | same `[?]` | item power, was 61 | P |
| 0x57417 | 64 | PoD not located | spell 131 |  | same `[?]` | item power, was 62 | P |
| 0x57457 | 110 | PoD not located | spell 132 |  | same `[?]` | item power, was 63: 1d4 + 1 years, not below 18 | P |
| 0x574C5 | 44 | PoD not located | spell 134 |  | same `[?]` | item power, was 65 | P |
| 0x574F1 | 44 | PoD tpov_00bb:3e29 | spell 66 | FightSpells.PodRoutine | same |  | P |
| 0x5751D | 228 | PoD tpov_00bb:3e7d | spell 67, 107 | FightSpells.PodRoutine | same |  | P |
| 0x57601 | 138 | PoD tpov_00bb:3f73 | spell 68 | FightSpells.PodPoison | same |  | P |
| 0x5768B | 168 | PoD tpov_00bb:3ffa | spell 70 | FightSpells.PodRoutine | same | the creature's level below 6 | P |
| 0x5779F | 44 | PoD tpov_00bb:40e3 | spell 72 | FightSpells.PodRoutine | same |  | P |
| 0x577CB | 76 | PoD tpov_00bb:412a | spell 73 | FightSpells.PodRoutine | same |  | P |
| 0x57817 | 72 | PoD tpov_00bb:418b | spell 74 | FightSpells.PodRoutine | small change | no effect under water | P |
| 0x5785F | 159 | PoD tpov_00bb:41d1 | spell 75 | PodLineText | same |  | P |
| 0x578FE | 183 | PoD tpov_00bb:429b | spell 76 | FightSpells.PodRoutine | same |  | P |
| 0x579B5 | 161 | PoD tpov_00bb:4365 | spell 78 | FightSpells.PodRoutine | same |  | P |
| 0x57A56 | 17 | PoD tpov_00bb:442a | spell 79 | FightSpells.PodRoutine | same |  | P |
| 0x57A67 | 30 | PoD tpov_00bb:4457 | spell 80 | FightSpells.PodRoutine | same |  | P |
| 0x57A85 | 122 | PoD tpov_00bb:448f | spell 81 | FightSpells.PodRoutine | same |  | P |
| 0x57AFF | 177 | PoD tpov_00bb:451e | spell 82 |  | same |  | P |
| 0x57BB0 | 138 | PoD tpov_00bb:45ec | spell 83 | FightSpells.PodRoutine | same |  | P |
| 0x57C3A | 314 | PoD tpov_00bb:4693 | spell 84 |  | same |  | P |
| 0x57D74 | 315 | PoD tpov_00bb:47df | spell 85 | FightSpells.PodRoutine | small change | the hot shield is refused under water | P |
| 0x57EAF | 268 | PoD tpov_00bb:495e | spell 86 | FightSpells.PodRoutine | small change | nothing on a target with effect 0x96 | P |
| 0x57FBB | 101 | PoD tpov_00bb:4a71 | spell 87 | FightSpells.PodRoutine | small change | 1d10 instead of 3d10 under water | P |
| 0x58020 | 30 | PoD tpov_00bb:4aba | spell 88 | FightSpells.PodRoutine | same |  | P |
| 0x5803E | 30 | PoD tpov_00bb:4af4 | spell 90 | FightSpells.PodRoutine | same |  | P |
| 0x5805C | 172 | PoD tpov_00bb:4b22 | spell 92 | FightSpells.PodRoutine | same |  | P |
| 0x58108 | 212 | PoD tpov_00bb:4bce | spell 93 | FightSpells.PodRoutine | same |  | P |
| 0x581DC | 30 | PoD not located | spell 135 |  | same `[?]` | item power, was 95 | P |
| 0x581FA | 218 | PoD tpov_00bb:4cde | spell 96 | FightSpells.PodRoutine | same | race 6 is race 7 here | P |
| 0x582D4 | 30 | PoD not located | spell 136 |  | same `[?]` | item power, was 97 | P |
| 0x582F2 | 60 | PoD tpov_00bb:4df8 | spell 98 | FightSpells.PodRoutine | same |  | P |
| 0x5832E | 64 | PoD not located | spell 137 |  | same `[?]` | item power, was 99 | P |
| 0x5836E | 30 | PoD tpov_00bb:4e8b | spell 100 | FightSpells.PodRoutine | same |  | P |
| 0x5838C | 496 | PoD tpov_00bb:4eb8 | spell 102 | FightSpells.PodRoutine | same | the lost level nearest in experience comes back | P |
| 0x5857C | 50 | PoD tpov_00bb:50f8 | spell 103 | FightSpells.Pod103 | same |  | P |
| 0x585AE | 114 | PoD tpov_00bb:5142 | spell 104 | FightSpells.PodRoutine | same |  | P |
| 0x58620 | 116 | PoD tpov_00bb:51d1 | spell 105 | PodLineText | same |  | P |
| 0x58694 | 70 | PoD tpov_00bb:5272 | spell 108 | FightSpells.PodRoutine | same |  | P |
| 0x586DA | 160 | PoD tpov_00bb:52b8 | spell 109 | FightSpells.PodRoutine | same |  | P |
| 0x5877A | 256 | PoD tpov_00bb:5382 | spell 110 | FightSpells.PodRoutine | same |  | P |
| 0x5888C | 173 | PoD tpov_00bb:54d9 | spell 111 | FightSpells.PodRoutine | same |  | P |
| 0x58939 | 30 | PoD tpov_00bb:55c0 | spell 112 | FightSpells.PodRoutine | same |  | P |
| 0x58957 | 438 | PoD tpov_00bb:560d | spell 113 | PodLineText | small change | [?] in a fight the statue also gets its square on the map back; Pools' text was not readable there | P |
| 0x58B0D | 108 | PoD tpov_00bb:57b2 | spell 114 | FightSpells.PodRoutine | same |  | P |
| 0x58B79 | 176 | PoD tpov_00bb:582b | spell 116 | FightSpells.PodRoutine | same |  | P |
| 0x58C29 | 185 | PoD tpov_00bb:58e3 | spell 117 | FightSpells.PodRoutine | same | hit points up to 30: 4d4, 60: 2d4, 90: 1d4 rounds | P |
| 0x58D96 | 55 | PoD tpov_00bb:59ad | spell 118 | FightSpells.PodRoutine | small change | no effect under water | P |
| 0x58DCD | 30 | PoD tpov_00bb:59e7 | spell 119 | FightSpells.PodRoutine | same |  | P |
| 0x58DEB | 353 | PoD tpov_00bb:5a2d | spell 120 | FightSpells.PodRoutine | same |  | P |
| 0x58F4C | 222 | PoD tpov_00bb:5bc7 | spell 121 | FightSpells.PodRoutine | small change | nothing on a target with effect 0x96 | P |
| 0x5902A | 265 | PoD tpov_00bb:5c8b | spell 123 | FightSpells.PodRoutine | same |  | P |
| 0x59259 | 781 | PoD tpov_00bb:5eb8 | spell 124 | FightSpells.PodRoutine | small change | no effect under water | P |
| 0x59133 | 286 | PoD not located |  |  | same `[?]` |  | P |
| 0x59566 | 254 | PoD tpov_00bb:617e | spell 125 | FightSpells.PodRoutine | same |  | P |
| 0x59664 | 579 | PoD tpov_00bb:62b4 | spell 126 | FightSpells.PodRoutine | same | the outdoor square type 0x17, else 0x45 | P |
| 0x598A7 | 105 | none | spell 138 |  | new | spell 138 (no name): 1d6 + 9 + the damage bonus of the caster, dealt as 1d6 + 9 to the combat target; [?] who casts it | P |
| 0x59910 | 281 | none | spell 139 |  | new | spell 139, a petrifying gaze: a reflecting target (0x48) turns it on the caster; save type 4, effects 0x7E and 0x4F protect | P |
| 0x59A29 | 142 | none | spell 140 |  | new | spell 140: the user himself turns to stone (status 7) | P |
| 0x59AEE | 425 | PoD not located |  |  | same `[?]` | a scroll's spell is used up | P |
<!-- /gen:area-spells -->

## Combat

<!-- gen:area-combat -->
| DQK | Bytes | Partner | What / ids | C# port of the partner | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x2299D | 494 | PoD tpov_005f:010e |  | Fight.Pod, PodFight | same | the fight: leadership, start, class 0x18, rounds; the turn loop stops when a side is empty | P |
| 0x22401 | 302 | PoD tpov_005f:0000 |  | Fight.EndPod, Fight.cs | small change | clean-up: effects 0xB0 and 0xD0 are removed too | P |
| 0x2252F | 792 | PoD tpov_005f:03e1 |  | PodAging.AfterFight, Fight.EndPod | same | ageing; limits by race DS:58D8 | P |
| 0x22847 | 342 | PoD tpov_005f:0707 |  | FightRules.TurnOrderSotsb | same | turn order | P |
| 0x22B8B | 324 | PoD tpov_005f:086f |  | Fight.TurnSotsb | same | a turn: classes 7, 0x0F, 0x15 | P |
| 0x22CCF | 954 | DKoK tpov_004b:08c2 |  |  | small change | the menu: turn undead while the count is below the encounter's limit DS:C2ED; the taunt is a kender's | P |
| 0x230D7 | 661 | DKoK tpov_004b:0ccc |  |  | small change | which commands are offered: turning for a cleric or a paladin above 2 | P |
| 0x2336C | 301 | PoD tpov_005f:0fdc |  | Fight.EndOfRoundPod, PodTextCatalog, CombatMsg.ContinueBattle | same | end of round: clouds, class 0x13, terrain, dying after 9 rounds | P |
| 0x23499 | 1254 | PoD tpov_005f:11d4 |  | FightMenu.MoveCotab, Fight.Sotsb, PodFight | small change | the player's move; a carrier of effect 0xD5 (a sixteen square creature) always faces 2 | P |
| 0x239A3 | 201 | DKoK tpov_004b:1450 |  |  | small change | ranged weapons are refused under water | P |
| 0x23A6C | 293 | PoD tpov_005f:15a0 |  |  | screen | speed menu | N |
| 0x23B91 | 68 | PoD tpov_005f:16bd |  | FightMenu.MakeQuick | same |  | P |
| 0x244CD | 35 | PoD tpov_00ec:29f3 |  | PodAim.OtherSide | same |  | P |
| 0x244F0 | 96 | DKoK tpov_00cf:28bb |  | FightRules.CountTeams | same | team counts | P |
| 0x24550 | 422 | PoD tpov_00ec:2a6f |  | PodAim.NearList | small change | one side within range; the lure effect is 0x8C and the lure is the kender who taunted | P |
| 0x246F6 | 235 | PoD tpov_00ec:2c22 |  | CombatMap.DistancePod, PodHost, PodKitAiCalls.Distance | same | distance / 2 | P |
| 0x247E1 | 65 | PoD tpov_00ec:2cf6 |  | PodCombatRows.EndActions | same | end of actions | P |
| 0x24822 | 66 | DKoK tpov_00cf:2bf2 |  | Fight.Guard | same | guard | P |
| 0x2488F | 63 | PoD tpov_00ec:3280 |  | PodCombatRows.HasRangedWeapon, PodKitAiCalls.Ranged, FightRules.HasRangedWeapon | same | ranged weapon | P |
| 0x248CE | 101 | PoD tpov_00ec:32c3 |  | PodCombatRows.HasThrowableWeapon, PodKitAiCalls.Thrown | same | throwable | P |
| 0x24933 | 140 | DKoK tpov_00cf:3326 |  | FightMenu.Bandage | same | bandage | P |
| 0x24C93 | 208 | PoD tpov_00ec:330e |  | PodCombatRows.FindAmmo, PodKitAiCalls.FindAmmo, FightRules.FindRangedAmmo | same | ammunition | P |
| 0x24D64 | 473 | PoD tpov_00a1:0000 |  | PodRoundStart.BeginRound, Fight.RoundPod | same | round start: 1d6 + Dexterity, at least 1, - 6 for a surprised side | P |
| 0x24F3D | 227 | PoD tpov_00a1:019c |  | Fight.WeaponDamagePod | same | weapon damage; a backstab times ((level - 1) / 4) + 2, at most 5, 5 for a carrier of 0xBE without thief levels | P |
| 0x25020 | 793 | PoD tpov_00a1:0321 |  | Fight.PodAttack | small change | the hit; after a defender goes down class 0x0D, new list (the draconians' deaths) | P |
| 0x25339 | 231 | PoD tpov_00a1:067f |  | FightMoves.GuardsAttackPod | same | guards | P |
| 0x25420 | 550 | PoD tpov_00a1:076d |  | FightMoves.MoveOneCotab, FightKit.PodWiring.AfterMove | same | a step | P |
| 0x25646 | 1344 | PoD tpov_00a1:0979 |  | FightMoves.FreeAttacksPod, FightKit.PodWiring.Move | small change | free attacks; none from a neighbour with effect 0xD2, 0x6A, 0x1F and the others the routine tests | P |
| 0x25B86 | 185 | PoD tpov_00a1:0daa |  | FightMoves.FleePod | small change | running away: only when the fastest enemy is not faster, half the time when equal; a cell equal to 0x20 (DS:C2E7) decides at once [?] | P |
| 0x25C3F | 285 | PoD tpov_00a1:0e67 |  | PodRoundStart, FightMenu.Pod, FightKit.PodWiring | same | attacks left; the fixed min with the old number | P |
| 0x25D5C | 52 | PoD tpov_00a1:0f85 |  | PodRoundStart | same | half attacks by the round's parity | P |
| 0x25D90 | 231 | PoD tpov_00a1:0fae |  | PodAim.Search | same | the target test, classes 1 and 0 | P |
| 0x25E77 | 583 | DKoK tpov_0089:119b |  | CokTurnUndead.Run | small change | turn undead: Death Knights' column (deity 2 + 2, less the global byte 0x0F); `[?]` a cap of six creatures a turning | P |
| 0x260BE | 185 | DKoK tpov_0089:13bc |  | CokTurnUndead.Target | same | the next undead to turn | P |
| 0x26177 | 1084 | PoD tpov_00a1:1403 |  | Fight.RollAttacksPod | small change | the attacks; after a hit with no damage a carrier of 0xB8 still triggers | P |
| 0x265B3 | 131 | PoD tpov_00a1:182a |  | Fight.NoteAttackPod, Fight.Attack, Fight.SotsbAttack | same |  | P |
| 0x26636 | 967 | PoD tpov_00a1:18b9 |  | Fight.PodAttack, FightMoves.Pod, PodAiCalls | small change | the attack; 0xD5 faces 2; a weapon with effect 0x17 is used up when thrown | P |
| 0x269FD | 165 | PoD tpov_00a1:1c3e |  | Fight.PodAttack | same | + 2, + 3 past the weapon's thirds | P |
| 0x26AA2 | 310 | PoD tpov_00a1:1cf8 |  | PodAim.Pick | same | the computer's aim | P |
| 0x26BD8 | 256 | PoD tpov_00a1:1e3e |  | PodAim.Pick, EffectHandlers.PodFightPick, FightMenu.PodAimSpell | same |  | P |
| 0x26CD8 | 1435 | PoD tpov_00a1:1f46 |  | PodAim.Pick, EffectHandlers.PodFightPick, FightSpells.PodCastNowAi | small change | the target pick; under water 0x57 reaches 3 and 0x33 2 squares | P |
| 0x272A3 | 588 | PoD tpov_00a1:24cd |  | PodCast.Cast, PodKitAiCalls.CastAi, Fight.PodOrder | small change | under water spells 0x4A, 9, 0x2F, 0x76, 0x73 and 0x7C are refused; the wait is casting time / 3 | P |
| 0x274EF | 249 | PoD tpov_00a1:2720 |  | PodAimRules | small change | backstab also for a carrier of effect 0xBE; the size test masks bit 7 | P |
| 0x275E8 | 309 | DKoK tpov_0089:28a0 |  | FlightAnimation.MissileCok, Fight.CokMissileCue | same | missile pictures | P |
| 0x27751 | 133 | PoD tpov_00a1:2939 |  | Fight.UpdateHostileHpPercentPod, PodFightRules | same |  | P |
| 0x277D6 | 121 | PoD tpov_00a1:29d4 |  | PodFightRules.FastestEnemyMove, FightMoves.Pod.FastestEnemy | same |  | P |
| 0x2784F | 113 | PoD tpov_00a1:2a57 |  | PodFightRules.AllyAttackOk, Fight.PodCanAttack | same |  | P |
| 0x278C0 | 486 | PoD tpov_00a1:2abb |  | PodAim.PlayerAim, PodCombat.AimMenu, PodCombat.AimPrompt | same |  | P |
| 0x27AA6 | 342 | PoD tpov_00a1:2ca5 |  | PodAim.PlayerAim, Fight.PodAllyAttack, Fight.Attack | same |  | P |
| 0x27BFC | 1441 | PoD tpov_00a1:2dfb |  |  | not read |  | U |
| 0x281C5 | 609 | PoD tpov_00a1:35a0 |  |  | not read |  | U |
| 0x28426 | 279 | PoD tpov_00a1:3713 |  | PodAim.PlayerAimRun, PodMenuCalls.Aim, FightMenu.Aim | not read |  | U |
| 0x2853D | 1461 | PoD tpov_00a1:3888 |  |  | not read |  | U |
| 0x28AFE | 589 | DKoK tpov_0089:3cac |  | MonsterAi.AcquireTarget, MonsterAi.cs, FightSearch.EnemiesNear | same | the target search is Death Knights': the taunting kender first, then random tries with refused entries struck out | P |
| 0x28D4B | 188 | DKoK tpov_0089:3efb |  | ExploreScreen.AltXAllowed, FightMenu.GodsIntervene, CombatMap.ClearIconSize | screen | debugging switch | N |
| 0x2902C | 1090 | PoD tpov_00a1:3e58 |  | PodAim.Worth | changed | the worth is 0 to 4 instead of 0 or 1: 4, and by magic resistance above 40: 3, above 70: 2, above 100: 1, above 130: 0; another side - 40; new immunity effects 0x8A, 0x8D, 0x8E, 0x8F | P |
| 0x294E9 | 289 | PoD tpov_00a1:41ef |  | PodAim, PodAiCalls | same | the walk over the area | P |
| 0x2960A | 1190 | PoD tpov_00a1:4334 |  | PodAim | small change | words instead of bytes in the grid; under water 0x57 has radius 3 and 0x33 2 | P |
| 0x29AB0 | 130 | DKoK tpov_0089:4a25 |  | PodLeadership | same | the knight's chance by order | P |
| 0x29B32 | 265 | DKoK tpov_0089:4acf |  | PodLeadership, Fight.Pod | same | leadership | P |
| 0x2A044 | 465 | PoD tpov_00a1:4ff0 |  |  | not read | the computer's special attacks [?] | U |
| 0x2BCF0 | 114 | PoD tpov_0065:0000 |  | CombatArena.Pod | same |  | P |
| 0x2BE3E | 173 | PoD tpov_0065:0183 |  | CombatArena.Pod | not read |  | U |
| 0x2BEEB | 138 | PoD tpov_0065:0228 |  | CombatArena.Pod | not read |  | U |
| 0x2BF75 | 529 | PoD tpov_0065:02a5 |  |  | not read |  | U |
| 0x2C18E | 513 | PoD tpov_0065:047b |  |  | not read |  | U |
| 0x2C49E | 178 | PoD tpov_0065:073e |  | CombatArena.Pod | not read |  | U |
| 0x2C550 | 391 | PoD tpov_0065:0803 |  | CombatArena.Pod | same |  | P |
| 0x2C6D7 | 402 | PoD tpov_0065:09a1 |  | CombatArena.Pod | not read |  | U |
| 0x2C869 | 362 | PoD tpov_0065:0cb6 |  | CombatArena.Pod | not read |  | U |
| 0x2C9D3 | 344 | PoD tpov_0065:0b38 |  | CombatArena.Pod | not read |  | U |
| 0x2CE2A | 340 | PoD tpov_0065:10c1 |  | FightPlacement | not read |  | U |
| 0x2CF7E | 1061 | PoD tpov_0065:1209 |  | FightPlacement | not read |  | U |
| 0x2D3A3 | 433 | none |  |  | not read |  | U |
| 0x2D554 | 1383 | PoD tpov_0065:1aa4 |  |  | not read |  | U |
| 0x2DAC7 | 299 | PoD tpov_0065:1c3e |  |  | not read |  | U |
| 0x2DE10 | 616 | PoD tpov_0062:000f |  | PodAi.Turn, PodKitAiCalls.CastBegun | small change | the computer's turn; a carrier of 0xD5 (big creature) does nothing after its search | P |
| 0x2E078 | 141 | DKoK tpov_004e:0251 |  |  | not read | not compared; before the spells the computer turns undead: class cleric or paladin above 2, while the count is below DS:C2ED | U |
| 0x2E105 | 17 | DKoK tpov_004e:02b8 |  |  | same | no item use | P |
| 0x2E116 | 306 | DKoK tpov_004e:05d7 |  |  | same | the cast: 1d100 above 4 x (knight, paladin, ranger and fighter levels), 1d5 against the priority | P |
| 0x2F817 | 279 | PoD tpov_0062:02e8 |  | PodAi | same | the list by priority | P |
| 0x2F92E | 129 | PoD tpov_0062:0471 |  | PodAi | same | the first spell with a worth above 0 | P |
| 0x2F7C0 | 87 | PoD tpov_0062:03ed |  | PodAi | same |  | P |
| 0x2E248 | 632 | PoD tpov_0062:05e2 |  | MonsterAi.CanStepPod, MonsterAi.PodStep.cs | small change | the step test; effect 0x8F also shrugs off 0x1C and 0x1D, 0xA0 shrugs off 0x1D; a creature below level 7 does not enter a tile with an effect [?] | P |
| 0x2E4C0 | 1165 | PoD tpov_0062:07e7 |  | PodAi.Moves | same | the step | P |
| 0x2E94D | 1199 | PoD tpov_0062:0c1a |  | PodAi.Moves, PodKitAiCalls.PartyHolds | same | move and attack; under water a ranged weapon is changed as with an enemy beside | P |
| 0x2EDFC | 100 | DKoK tpov_004e:111d |  |  | same |  | P |
| 0x2EE60 | 199 | PoD tpov_0062:10d1 |  | PodAi.Keys, FightKit.AiKey, MonsterAi.Message | same | the keys | P |
| 0x2EF27 | 346 | PoD tpov_0062:11e7 |  | PodAi.CheckMorale, PodKitAiCalls.Surrender | same | morale | P |
| 0x2F081 | 293 | PoD tpov_0062:135f |  | PodAi.Moves.WeaponWorth | small change | a weapon's worth: 0 for a missile weapon under water | P |
| 0x2F1A6 | 1562 | PoD tpov_0062:14e5 |  | PodAi.Moves, PodKitAiCalls.Toggle, MonsterAi.PanelRedrawn | same | readying | P |
| 0x2FB43 | 108 | PoD tpov_0130:01a0 |  | FightSpells.CotabLine, CombatMap.Pod | same | the line | P |
| 0x2FBAF | 281 | PoD tpov_0130:0247 |  | FightSpells.CotabLine | same | a step on the line | P |
| 0x2FCC8 | 359 | PoD tpov_0130:03ec |  | CombatMap.PodSightWalk | same | the sight walk | P |
| 0x2FE2F | 822 | PoD tpov_0130:0549 |  | CombatMap.IsDirToward | same | the facing cone | P |
| 0x30177 | 824 | PoD tpov_0130:08d7 |  | CombatMap.PodAreaSearch, PodHost.DrawIcon | same | the area search | P |
| 0x2B9FD | 79 | PoD tpov_00ec:36c5 |  | CombatMap.DirectionTowardPod, PodKitAiCalls.DirectionToward | same | the direction | P |
| 0x2B3DD | 568 | PoD tpov_0135:122b |  | PodCombatSquares.Place | not read | a creature is put on the map | U |
| 0x2B075 | 872 | PoD tpov_0135:0f14 |  | PodCombatSquares | not read | a creature leaves the map | U |
| 0x2AEF1 | 388 | PoD tpov_0135:0d94 |  | CombatMap.ProbePod | same | the scan of a square | P |
<!-- /gen:area-combat -->

## Levels, experience, training

<!-- gen:area-levels -->
| DQK | Bytes | Partner | What / ids | C# port of the partner | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x0BB19 | 158 | DKoK tpov_00cf:382c |  | CokProgram.cs, CokTraining.cs | same | the experience row of a class: cleric by deity, fighter, knight by order, ranger, mage by robe, thief, paladin | P |
| 0x0BBC5 | 233 | PoD not located |  |  | same `[?]` | the ready-to-train flag (record 0xCD) | P |
| 0x0BCAE | 116 | PoD not located |  |  | same `[?]` | hit points a level for Constitution | P |
| 0x62B8C | 160 | DKoK tpov_00cf:382c |  | CokProgram.cs, CokTraining.cs | changed | experience of a level: the table up to 17, from 18 level 17's plus (level - 17) x the row's increment (DS:028C); nothing above 40; the table's own level 18 entries are never read | P |
| 0x3F512 | 2132 | DKoK tpov_0061:43b6 |  | CokTraining.Begin, CokCharacterCreation.Roll | changed | training: every class with the experience goes up at once, also one the hall does not teach (the hall's mask only decides whether it is offered) `[?]`; the shared experience is cut to one below the level after next; race limits DS:17DC; free training switch DS:BD92 | P |
| 0x48710 | 226 | DKoK tpov_0061:4da1 |  | DkkModule, CokModule.cs, PartyMenuFlow.RunCok | same | the next knight's order: order + 1, then levels fall until the experience fits | P |
| 0x487F2 | 1089 | DKoK tpov_0061:4ea4 |  | CokTextCatalog.cs, CokTraining.cs, PartyMenuFlow.CokParty.cs | same | asks for it: level 3 (Crown) or 4 (Sword), the order's experience and the six ability minimums | P |
| 0x600FB | 679 | DKoK tpov_0092:3454 |  | DkkModule, CokTraining.DkkMostHp, CokCharacterModify | small change | the highest hit points possible; class limits DS:640A 10 10 10 10 11 12 11 | P |
| 0x603BE | 567 | DKoK tpov_0092:3193 |  | PodTraining.HitPoints, EffectHandlers.PodWireLevelDrain, PodWireEffects | small change | hit points gained or lost: the better of two rolls; past the limit 1, fighter 3, knight of the Crown 2 | P |
| 0x6060B | 120 | PoD not located |  |  | same `[?]` | Constitution bonus of a class | P |
| 0x61CFF | 403 | DKoK tpov_00e5:0000 |  | CokRecalc.Slots, CokRecalc.cs | changed | the cleric's bonus slots by Wisdom; levels 6 and 7 need 17 and 18 | P |
| 0x61E92 | 69 | PoD tpov_0102:06d7 |  | PodLevelStats.MageCut, PodRecalc | same | the mage's levels 6, 7, 8 and 9 need Intelligence 12, 14, 16 and 18 | P |
| 0x61ED7 | 1534 | DKoK tpov_00e5:0000 |  | CokRecalc.Slots, CokRecalc.cs | changed | the four slot rows by class level, for levels above Pools'; item effect 0x81 doubles mage level 5 | P |
| 0x624E1 | 752 | DKoK tpov_00e5:050b |  | CokRecalc.Class, CokRecalc.cs | changed | the class values: to-hit table DS:6359 with levels capped at 21, attacks (knight, fighter, paladin 3 at 7 and 4 at 13; ranger 8 and 15), + 1 for deity 3 and for deity 6 on dwarves, then slots, saves and thief skills | P |
| 0x627E3 | 383 | DKoK tpov_00e5:0b3d |  | PodRecalc.ThiefSkills, PodCreate | same | thief skills by level, race and Dexterity | P |
| 0x62962 | 510 | DKoK tpov_00e5:08ff |  | CokRecalc.SavesOf, CokRecalc.cs | small change | the saves: the best of the classes, level capped at 21; the rows of levels 19 to 21 are zero, so nearly every save succeeds (see Saves); Constitution on save 0 as Death Knights | P |
| 0x4F66D | 696 | DKoK tpov_0068:14c7 |  | PodEffects, PodEffects.Handler | changed | level drain: experience halfway, then the class values and the spells over the slots | P |
| 0x4F41D | 592 | PoD not located |  |  | small change `[?]` | forgets the memorised spells above the slots; called by the drain only | P |
<!-- /gen:area-levels -->

## Creation and Modify

<!-- gen:area-creation -->
| DQK | Bytes | Partner | What / ids | C# port of the partner | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x3D455 | 318 | PoD not located |  |  | changed `[?]` | the order of creation: race, gender, class, alignment, deity, age and dice, name, portrait, spells, kit | P |
| 0x3CF2C | 1321 | none |  |  | screen | the page of buttons (race, gender, class, alignment) | N |
| 0x3CA41 | 237 | PoD not located |  |  | same `[?]` | which classes a race may take (DS:0328, 29 bytes a race) | P |
| 0x3C7E3 | 310 | PoD not located |  |  | same `[?]` | the alignments a class may take (DS:0563, 21 bytes; dwarves have a second table) | P |
| 0x3C919 | 217 | PoD not located |  |  | same `[?]` | the same table for the page | P |
| 0x3DB70 | 639 | DKoK not located |  |  | changed `[?]` | the deity: from the good or the neutral list; the dwarves' always deity 6 | P |
| 0x3DDFF | 226 | DKoK not located |  |  | changed `[?]` | the deity's known special spells, turning + 1 for deity 3 | P |
| 0x3BCF9 | 250 | DKoK not located |  |  | same `[?]` | the race's effects and size | P |
| 0x3B27F | 358 | DKoK not located |  |  | changed `[?]` | the class levels and the start experience: knight 1,000,001, two classes 500,000, three 333,333; one class `[?]` | P |
| 0x3B407 | 2278 | PoD not located |  |  | same `[?]` | an ability after its dice: age steps, race limits, class minimums, exceptional Strength | P |
| 0x3BF50 | 1145 | DKoK not located |  |  | changed `[?]` | the dice (best of six for each ability, race change inside), the first spells, 200 steel, then training in free mode until no class goes up | P |
| 0x3C3E5 | 707 | PoD not located |  |  | same `[?]` | age by race and class | P |
| 0x3D593 | 1041 | DKoK not located |  |  | changed `[?]` | the mage's first spells by robe and slot level; cleric and ranger spells | P |
| 0x3D9A4 | 460 | DKoK not located |  |  | changed `[?]` | the first kit by race and class (DS:180D), from ITEM.DAT | P |
| 0x3A4C1 | 677 | none |  |  | new | the portrait number by race, gender, class and alignment | P |
| 0x3BE78 | 216 | none |  |  | screen | reroll, modify or keep | N |
| 0x3F173 | 579 | PoD not located |  |  | same `[?]` | Modify: only before play | P |
| 0x3DF5E | 345 | PoD tpov_0075:441e |  | PodModify.MinHp | small change | the highest hit points Modify allows | P |
| 0x3E13E | 361 | PoD not located |  |  | small change `[?]` | Modify's Keep: slots, first spells, rolled hit points from the shown ones | P |
| 0x3E2A7 | 455 | PoD not located |  |  | same `[?]` | Modify Strength and its percentage | P |
| 0x3E49E | 279 | PoD not located |  |  | same `[?]` | Modify Intelligence | P |
| 0x3E5E5 | 298 | PoD not located |  |  | same `[?]` | Modify Wisdom | P |
| 0x3E73F | 279 | PoD not located |  |  | same `[?]` | Modify Dexterity | P |
| 0x3E886 | 430 | PoD not located |  |  | same `[?]` | Modify Constitution, hit points follow | P |
| 0x3EA64 | 380 | DKoK not located |  |  | small change `[?]` | Modify Charisma; one race and class pair keeps 17 `[?]` | P |
<!-- /gen:area-creation -->

## Transfer

<!-- gen:area-transfer -->
| DQK | Bytes | Partner | What / ids | C# port of the partner | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x33EC5 | 2451 | none |  |  | new | a Death Knights record (216 bytes) to ours: byte copies, class 7 to 1, level slot 7 to 1, former levels cleared, hit points cut to the highest possible, a portrait | P |
| 0x33E37 | 142 | none |  |  | new | reads the record, refuses another size | P |
| 0x34858 | 291 | none |  |  | new | the effects file, ids through 0x34E27; at most 15 | P |
| 0x34E27 | 236 | none |  |  | new | effect ids Death Knights to ours: a table of 34; ten ids become 0 | P |
| 0x3497B | 982 | none |  |  | new | the items file (at most 16): three name words through 0x34D51, spells of scrolls through 0x35003, item type 52 to 51, type 54 dropped; every other type number is kept (see Transfer) | P |
| 0x34D51 | 134 | none |  |  | new | item name words: a table of 20 | P |
| 0x35003 | 234 | none |  |  | new | spell ids: a table of 36 | P |
| 0x35181 | 375 | none |  |  | new | the caster file: memorised and known spells through 0x35003, the four slot rows as they are | P |
| 0x33CE2 | 341 | none |  |  | new | loads one Death Knights character | P |
| 0x352F8 | 104 | none |  |  | new | Add's load of a character: then the armour values and the class values (slots rebuilt) | P |
| 0x35D2F | 696 | none |  |  | new | loads a whole Death Knights save: NPCs dropped, armour values only (slots not rebuilt) | P |
| 0x365F1 | 270 | PoD not located |  |  | same `[?]` | joins the party; an NPC gets its class values | P |
| 0x4800C | 839 | DKoK tpov_0061:343c |  | PodAdd.Join | small change | Add: six players, eight members, three rangers, no double name | P |
<!-- /gen:area-transfer -->

## Camp

<!-- gen:area-camp -->
| DQK | Bytes | Partner | What / ids | C# port of the partner | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x44AD8 | 649 | PoD not located |  |  | changed `[?]` | the free slots of a class and level; its own Intelligence and Wisdom limits lie one level too high (levels 7 to 9 and 7) | P |
| 0x44EEB | 873 | PoD not located |  |  | changed `[?]` | what can be memorised, with the deity's special spells and the mages' moon bonus (one or two spells more) | P |
| 0x453E3 | 560 | DKoK tpov_0057:0f67 |  | CokCampSpells.CanMark | same | Memorize | P |
| 0x45314 | 207 | PoD not located |  |  | same `[?]` | sorts the memorised spells | P |
| 0x44984 | 68 | PoD not located |  |  | same `[?]` | gives up the picks of this visit | P |
| 0x449C8 | 218 | DKoK tpov_0057:0e9b |  | CampSpells.Sort, CampScreens.cs, CokCampSpells.cs | same | the same for scribing | P |
| 0x45613 | 995 | PoD not located |  |  | same `[?]` | Scribe | P |
| 0x44E38 | 179 | PoD not located |  |  | same `[?]` | Cast in camp | P |
| 0x4525C | 184 | PoD not located |  |  | same `[?]` | Rest for the hours the picks need | P |
| 0x442C1 | 467 | DKoK tpov_0057:0023 |  | CampSpells.PrepMinutes | same | rest time: 4 hours, 6 with a spell of level 3 or more, and 15 minutes a spell level | P |
| 0x45A66 | 955 | none |  |  | screen | the page of effects | N |
| 0x46589 | 88 | PoD tpov_006b:1807 |  | PodCampFix | same | levels lost to a drain | P |
| 0x465E1 | 303 | DKoK not located |  |  | small change `[?]` | FIX counts who needs what | P |
| 0x46731 | 386 | DKoK not located |  |  | changed `[?]` | FIX: the cures the party can cast; the formulas hold the slots of our record | P |
| 0x468B3 | 183 | PoD not located |  |  | same `[?]` | FIX: dice of the healing spells | P |
| 0x469B2 | 410 | DKoK not located |  |  | small change `[?]` | FIX: time to memorise them again, shared by the healers | P |
| 0x46B4C | 513 | DKoK not located |  |  | small change `[?]` | FIX: time for the other cures | P |
| 0x46D4D | 155 | DKoK tpov_0057:2947 |  | CampFix.HandOut | same | FIX hands out the hit points | P |
| 0x46DE8 | 1176 | DKoK tpov_0057:2a73 |  | CampFix.Pools | changed | FIX casts: restoration, blindness, stone, poison, resurrection, curses, disease | P |
| 0x47280 | 620 | DKoK not located |  |  | same `[?]` | FIX, a rest before and after | P |
| 0x45F4B | 283 | PoD not located |  |  | same `[?]` | the order of the party, up | P |
| 0x46066 | 237 | PoD not located |  |  | same `[?]` | the order of the party, down | P |
<!-- /gen:area-camp -->

## Treasure

<!-- gen:area-treasure -->
| DQK | Bytes | Partner | What / ids | C# port of the partner | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x4A8B3 | 908 | PoD tpov_004f:072b |  | PodAfterCombat | small change | after the fight: who lives, who fled, the lost | P |
| 0x4A51B | 556 | DKoK tpov_003b:0000 |  | AfterCombat.ShareCok | changed | the fallen's money and items; experience: the monsters' own, coins and gems, 400 a plus of items, divided by the members in the fight | P |
| 0x4A747 | 330 | PoD not located |  |  | changed `[?]` | a tenth more for a high prime ability; two classes a half, three a third each; no bonus for a knight | P |
| 0x4A32B | 496 | PoD not located |  |  | same `[?]` | joins bundles in the pile | P |
| 0x4926A | 124 | PoD not located |  |  | same `[?]` | a member's money when overloaded | P |
| 0x492E6 | 171 | PoD not located |  |  | same `[?]` | Pool | P |
| 0x49391 | 77 | PoD not located |  |  | same `[?]` | who shares | P |
| 0x493DE | 978 | PoD not located |  |  | same `[?]` | Share | P |
| 0x497B0 | 195 | DKoK tpov_009d:0912 |  |  | same | takes money | P |
| 0x49873 | 681 | none |  |  | screen | the money page | N |
| 0x49B1C | 80 | PoD tpov_00b5:0e45 |  | PodMoney, PodAfterCombat | same | what is left | P |
| 0x49B6C | 1583 | PoD not located |  |  | small change `[?]` | appraises gems and jewels by a 1d100 table; sold, or kept as an item | P |
| 0x4AEDE | 323 | DKoK tpov_003b:0ce8 |  |  | same | takes an item | P |
| 0x4B021 | 402 | PoD not located |  |  | same `[?]` | Take | P |
| 0x4B1B3 | 785 | PoD not located |  |  | same `[?]` | the treasure menu | P |
| 0x4B67C | 447 | PoD tpov_004f:145f |  | PodAfterCombat, PodHostScreens.AfterCombat | same | leaves the pile | P |
| 0x41D43 | 219 | none |  |  | new | treasure item 255: a mage scroll with three random mage spells that its robe allows (white or red), worth 3,000 | P |
<!-- /gen:area-treasure -->

## Shops, temple, items

<!-- gen:area-shops -->
| DQK | Bytes | Partner | What / ids | C# port of the partner | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x4C8B1 | 68 | DKoK tpov_0038:0000 |  | PodTemple | same | asks to do it anyway when nothing is wrong | P |
| 0x4BCE0 | 584 | DKoK not located |  |  | same `[?]` | buys: price x the shop's step (1/16 to 8, game byte 0x28), a bundle by its count, at least 1; from the member, then the pool | P |
| 0x4B855 | 628 | DKoK tpov_003e:00b1 |  | PodShop, PodHostScreens.Town | same | the list with the same prices | P |
| 0x4BAE5 | 313 | DKoK tpov_003e:033b |  | PodShop.Copy | small change | takes the item; a party may hold only so many scroll bundles | P |
| 0x4BF44 | 638 | PoD not located |  |  | same `[?]` | the shop | P |
| 0x4C1F0 | 568 | PoD tpov_0046:000e |  | PodVaultLoops.Menu | changed | the vault, a place of its own with steel, gems and items | P |
| 0x4C434 | 637 | DKoK not located |  |  | same `[?]` | sells for half the price | P |
| 0x4C6B1 | 512 | PoD not located |  |  | same `[?]` | Identify for 20 steel | P |
| 0x4C8F5 | 115 | DKoK tpov_0038:0053 |  | PodTemple | same | temple, cure blindness; free, as in Death Knights | P |
| 0x4C968 | 219 | DKoK tpov_0038:00ab |  | DkkTemple.Run, VenueScreens.cs | changed | temple, cure disease works: seven disease effects end (Death Knights' row does nothing) | P |
| 0x4CA43 | 293 | DKoK tpov_0038:00b0 |  | PodTemple | small change | temple, cures of 1d8, 2d8 + 1, 3d8 + 3 and Heal, which leaves 1d4 missing and ends effects 0x21 and 0x44; free | P |
| 0x4CB70 | 212 | DKoK tpov_0038:01fc |  | PodTemple | same | temple, raise dead: status 1 or 6, not elves; status 8 gets a text of its own | P |
| 0x4CC44 | 229 | DKoK tpov_0038:02a0 |  | PodTemple | same | temple, neutralise poison | P |
| 0x4CD29 | 171 | DKoK tpov_0038:0368 |  | PodTemple | same | temple, remove curse | P |
| 0x4CDD4 | 122 | DKoK tpov_0038:0404 |  | PodTemple | same | temple, stone to flesh | P |
| 0x4CE4E | 119 | DKoK not located |  |  | same `[?]` | temple, restoration through spell 0x66 | P |
| 0x4CEC5 | 717 | DKoK tpov_0038:04e2 |  | PodTemple | same | the temple's list of eleven, no prices | P |
| 0x4D1AA | 508 | PoD tpov_004c:0921 |  | PodTemple | same | the temple cures the whole party | P |
| 0x4D3A6 | 235 | PoD tpov_004c:0b3c |  | PodHostScreens.Temple | same | the temple | P |
| 0x5D51C | 416 | none |  |  | screen | an ability on the sheet | N |
| 0x5E8C3 | 610 | PoD not located |  |  | same `[?]` | halves a bundle | P |
| 0x5EB8A | 411 | DKoK tpov_0092:1be6 |  | FightItemScreens.Join, FightItemScreens.cs | same | joins bundles of a member | P |
| 0x5FCFE | 97 | PoD not located |  |  | same `[?]` | may lay on hands | P |
| 0x5FD5F | 81 | DKoK tpov_0092:2ee0 |  |  | same | may cure disease | P |
| 0x5FDB0 | 281 | PoD not located |  |  | small change `[?]` | lay on hands; also ends effect 0xB9 | P |
| 0x5FEC9 | 289 | PoD not located |  |  | same `[?]` | the paladin's cure of disease | P |
| 0x5F35C | 190 | PoD not located |  |  | same `[?]` | trades money | P |
| 0x5F41A | 860 | none |  |  | not read | the item menu | U |
| 0x5CBB0 | 1412 | none |  |  | screen | the character sheet | N |
| 0x5D6BC | 646 | none |  |  | screen | its menu | N |
| 0x5DAF1 | 1956 | none |  |  | not read | the items page | U |
<!-- /gen:area-shops -->

## Script opcodes

The other opcodes: survey-dqk.md's table and dqk-ecl.md section 5.

<!-- gen:area-script -->
| DQK | Bytes | Partner | What / ids | C# port of the partner | Verdict | Difference | St |
|---|---|---|---|---|---|---|---|
| 0x41810 | 309 | DKoK not located |  |  | same `[?]` | DAMAGE: hurts who is in play; one left dying is only out cold | P |
| 0x41591 | 180 | DKoK tpov_0041:1a7f |  | CokEclRules.Rob | same | ROB: items by chance | P |
| 0x4150F | 130 | DKoK not located |  |  | same `[?]` | ROB: money by a percentage | P |
| 0x423E7 | 389 | DKoK tpov_002f:1933 |  | PodTreasure, EclVm.ExecutePod, EclVm.Pod.cs | small change | 27 TREASURE: steel, gems and jewels, then a count and items; item 255 is random | P |
| 0x4256C | 867 | DKoK tpov_002f:1ca2 |  | PodDamage, EclVm.Pod.cs, PodGameHost | changed | 2E DAMAGE: with a saving throw the branches "everyone" and "one at random" are exchanged (original bug, original-bugs.md); the rest as Death Knights | P |
| 0x428CF | 266 | DKoK tpov_002f:2177 |  | CokEclRules.Spell, CokEclRules.cs | same | 3B SPELL: who has it memorised, 255 for nobody | P |
| 0x429D9 | 479 | DKoK not located |  |  | changed `[?]` | 41 XPAWARD: v2 x 100, split by the number of classes; everyone in play or the chosen member | P |
| 0x42BB8 | 171 | DKoK not located |  |  | same `[?]` | 28 ROB | P |
| 0x42C63 | 89 | DKoK not located |  |  | same `[?]` | 0B LOADMON | P |
| 0x43071 | 158 | DKoK not located |  |  | same `[?]` | 0C SETUPMON | P |
| 0x431FB | 165 | PoD tpov_0040:16b8 |  | EclVm.ExecutePod, EclVm.Pod.cs | same | 32 FINDITEM | P |
| 0x4333B | 113 | DKoK not located |  |  | same `[?]` | 36 ADDNPC: morale v / 2 | P |
| 0x433AC | 252 | PoD tpov_0040:2066 |  | PodDestroyItems, EclVm.ExecutePod, EclVm.Pod.cs | same | 40 DESTROYITEMS | P |
| 0x434A8 | 202 | DKoK not located |  |  | changed `[?]` | 37 FINDNPC: by name; bit 0x80 when out of play | P |
| 0x4361E | 371 | PoD tpov_0040:251f |  | EclVm.ExecutePod, EclVm.Pod.cs | small change | 3C TREASURESET: ranges DS:75C6 and DS:75D8, items DS:75EA, then the shop | P |
| 0x3253B | 374 | DKoK not located |  |  | same `[?]` | 24 COMBAT: fight, shop, vault or temple | P |
| 0x329E5 | 89 | DKoK not located |  |  | same `[?]` | 3F HASEFFECT | P |
| 0x3208A | 94 | DKoK not located |  |  | same `[?]` | 08 RANDOM | P |
| 0x31FE2 | 160 | DKoK not located |  |  | same `[?]` | 04 to 07, DIV leaves the remainder in game byte 0x29 | P |
| 0x41D0E | 53 | none |  |  | new | which spells a robe's scroll may hold | P |
| 0x43C07 | 154 | DKoK tpov_0054:018e |  | PodExplore | not read |  | U |
| 0x43A6A | 188 | DKoK tpov_0054:0000 |  | AreaLoop.VmStep, EclVm.ForwardKey, AreaLoop.cs | not read |  | U |
<!-- /gen:area-script -->

## Routines without a row

Routines over 12 bytes in the overlays that hold rules. Most draw or read keys, but they were not sorted: treat each as unread.

<!-- gen:norow -->
- ov00 (37): 23BD5 23C23 23C70 23C7F 23C8E 23CAF 24301 24864 249BF 24B98 28E07 28E36 29C3B 29C92 2A215 2A32A 2A397 2A404 2A414 2A57D 2A650 2A788 2A7F4 2A917 2A946 2AA06 2AB66 2ACCB 2AE0A 2AE39 2AE69 2AE99 2B615 2B687 2B69A 2B800 2BA4C
- ov01 (8): 2BD62 2BDDF 2C397 2C473 2CB2B 2CB60 2CC6B 2CE07
- ov02 (2): 2F9B0 2F9D1
- ov06 (48): 402C1 403D8 40415 40483 40515 40614 40637 40673 406CD 40992 40B57 40D19 40DA2 40ED8 41011 410FF 4120A 41286 41346 413AC 41446 41645 41793 41945 419CE 41E1E 41F93 4204D 420AC 42151 422B7 42CBC 43042 4310F 4313C 43188 432A0 43572 43791 43874 43957 439E0 43B26 43CA1 43DC5 441B3 44221 44282
- ov07 (17): 44AA2 44D61 459F6 45E21 46153 462C5 4635B 46492 46710 4696A 474EC 4773D 478D7 47B9F 47FBF 48353 48619
- ov08 (7): 491F0 4AC3F 4AE24 4B4D0 4B5B7 4B83B 4BC1E
- ov09 (13): 4DE90 4DF31 4DF4F 4DF87 4DFAF 4E5FE 4E664 4EBC5 50A0E 52E42 5332E 53775 53D69
- ov10 (14): 556C1 59AB7 59C97 59D7B 59F52 5A2EC 5A47C 5A6C6 5A8AC 5ACDC 5B214 5BBED 5BC2A 5C360
- ov11 (37): 5D140 5D20E 5D950 5E2A7 5E808 5EB25 5ED25 5F089 5F136 5F319 5F32C 5F349 5F776 5F7E2 5FB6F 5FFEA 600AC 600B9 60695 608ED 60AAC 60ABE 60ADB 60AFC 60C26 60D15 60D3E 60D84 60F08 6103B 610E7 6113A 61A32 61A6A 61A7D 61BC3 61CCF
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
8. **New effects 149 to 215** (large): about 65 handlers; breaths and gazes share shapes, the second-form creatures (151 to 167) belong together.
9. **New spell routines** (medium): 138 to 140 (0x598A7, 0x59910, 0x59A29), class 3 and 4 casting (0x5A311, 0x5C2EF).
10. **Under water** (medium): attack, movement, spells, computer's choice of weapon.
11. **Turning** (small): table DS:5A6A; `[?]` whether the cap of six creatures is new.
12. **After the fight** (medium): 0x4A8B3, 0x4A51B, 0x4A747.
13. **Training** (small): 0x3F512; `[?]` whether a class the hall does not teach should rise.
14. **Creation** (large): deities, first spells, kit, dice, start experience (0x3D455 on).
15. **Transfer** (medium): 0x33EC5, 0x3497B, 0x34858, 0x35181 and the three id tables; the item types are done (dqk-dkk-import.md); port the recalculations and rebuild the slots (DQK-B9).
16. **Camp and FIX** (medium): 0x46731, 0x46DE8.
17. **Vault and shop lists** (medium): 0x4C1F0, 0x4361E, the random scroll 0x41D43.
18. **Read first**: the *not read* rows, then the routines without a row.

To rebuild the tables: `python3 tools/scripts/ledger/dqk_ledger.py`.
