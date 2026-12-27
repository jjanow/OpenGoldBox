# The Dark Queen of Krynn v1.1: the new effects 149 to 215

What each handler of `DQK.EXE` v1.1 does, read from the machine code (`tools/scripts/ledger/dqk_sym.py ADDR`, which shows the arguments the
decompiled text drops). Effects 1 to 127 are Pools' and 128 to 148 Death Knights' under new numbers: rows in `dqk-routine-ledger.md`. Table DS:BEE8.

## 1. Words used here

- **Handler** (creature, effect record, removed): the record is id, u16 duration, **param** (+ 3), **mark** (+ 4), link. `removed` = 1 only when
  the effect is taken off or runs out (0x06E6D, the clock 0x05EFF) **and its mark is set**. Without a mark it goes silently. Unless
  a row says "when it ends", the handler ignores `removed`.
- **Add** (id, duration, param, mark) is 0x086B2: no save, no question to the other effects, a second copy is possible. **Give** is 0x0921C: class 9
  first (resistances), a made save voids it, an older copy with a duration is replaced. Durations count rounds in a fight.
- **Save** (category, modifier) is 0x08576. Categories: 0 poison, 1 petrification, 2 rod, 3 breath, 4 spell.
- **Damage** (amount, on a save: 0 nothing changes, 1 none, 2 half) is 0x08F04: it runs class 6, and class 20 after a failed save.
- **Carrier** has the effect; **other** is its opponent (combat record + 0x0B: whom it attacks, or who attacks it); **current** is
  DS:AD67, the one acting. **Near(n)**: every creature within n squares, both sides, the carrier excluded, dead ones skipped (0x30177). "Within 1 square"
  = 0x246F6 at most 1.
- **Weapon** (0x4E664): the missile when the readied weapon shoots, else the readied weapon, else none.
- **Aim as spell S**: the pick routine DS:C6ED with spell S (Pools' DS:AB3E): its range and target choice, nothing happens when it finds nobody.
- **Cone** (width, length): 0x5BCDF from the carrier towards the aimed square, Pools' `tpov_00bb:1736`. In 180, 198, 202, 203 and 209, as in Pools' breaths, **one
  creature of the carrier's own side in the cone calls the attack off** (no charge used, the turn goes on).
- Cells (Pools' names in `pod-effects.md`): B2E7 save roll, C2EB the save's category (written only by 0x08576, at 0x08621; read by 94, 97 and 143), B181 pending effect, BEBD elements (1 fire, 2 cold, 4 electricity, 8 magic, 0x10 gaze, 0x20 breath,
  0x40, 0x80, 0x100 acid), B2EA spell (0 a weapon), AE55 damage, B7F4 dice of the damage, BEC5 attack roll, AE4C round (0 the first), BCDF hits made with
  the first attack form in this attack, B184 effect lock. Records: `CreatureLayout.Dqk`. Armour class counts upwards: + 2 is better.
- "[8412]" = the message at that DS offset.

**Items that carry a new effect** (`ITEM.DAT` ids): 141 (type 0x45, effect 200) and 213 (type 0x12, effect 214), the Dragonlances; 235 (type 0x2E,
effect 150). Items that carry a new spell: 142 (type 0x67) spell 138, 220 (type 0x2F) spell 139, 219 (type 0x2F) spell 140, cast on readying (0x5E2A7).

## 2. When the handler runs

The classes of `dqk-routine-ledger.md`: 2 and 3 after a hit that did damage (or any hit of a carrier of 184) while the victim still
stands, the attack form's number + 1; 4 the carrier hits, before the damage counts; 5 the carrier is hit; 6 it takes other damage; 7 its round
starts; 8 the fight starts; 9 it is given an effect; 10 its to-hit roll; 12 its save; 13 it falls; 14 the computer's turn, before the spells;
15 its turn; 16 the roll against its armour class; 18 its movement is counted; 19 the round's upkeep. "End" = when it ends, "clock" = its duration is over.

## 3. The handlers

Carriers are the monsters of MONCHA.GLB (record id) that have the effect; "-" none, so only a handler gives it.

| Id | Runs in | Carriers | Exact rule |
|---|---|---|---|
| 149 | 4 | every party member under water (0x2CC6B adds it, game byte 0x3C) | Nothing with effect 150 or without a weapon. A weapon with a range over 1 (type byte 0x0C): damage 0. A weapon whose type byte 7 is not 0 (piercing 1, bashing 128): **damage = the lower of the damage and the damage bonus (record 0x196) + 1**. Slashing: unchanged |
| 150 | flag | sea dragon 14, 15 to 19, 57, 59, 60 | free action: tested by 149, 176, 208, movement 0x0A63F, haste / hold spells 0x571D1, 0x57EAF, 0x58F4C, 0x5B3D9, 0x5C0ED, effect 42 |
| 151 | **none** (ours: 14) | aurak 77, 91 | Never runs in the program; ours runs it in class 14 in place of 152 (user, s236). The program: no class names it, no routine calls it by id, and the data gives it no mark, so its removal is silent too. The list of class 14 has 152 where 151 belongs: Champions of Krynn's class 14 holds the aurak's turn there, and 152 is in class 13 already and does nothing on a living creature. So it is a slip. The handler (0x5042D): param = 3 in round 0; 75%: with a charge left and 1 in 4: breath at the last enemy of Near(1): [8412], save 3: made 10 damage, failed 20 and Give 33 (blind; no duration, no mark) and the turn ends; a charge is used. When it did not breathe: up to two bolts, each aimed as spell 130: [8427], 1d8 + 2; the second goes at the same target if it still stands; the turn ends |
| 152 | 13, 14 | aurak 77, 91 | Only when the status is not 0 (it fell): stands again, status 0, **hit points 20**, [843d], on its own square (0x093B1; nothing more if there is no room). Adds 160, 161, 162 (duration 0, param 255, no mark) and 163 (duration 6, mark). Loses 152. All its memorised spells (record 0xCE, 137 bytes) are cleared |
| 153 | 13 | - (the baaz of the older games; the data has only 187) | It fell to a weapon (B2EA = 0, no death blast running: DS:B257, C6F2, C6F3 = 0) from within 1 square and 1d20 >= current's Dexterity (0x7F) - 3: [8447], the weapon goes into the pool DS:B415 with its owner (given back after the fight). Not a cursed weapon (item + 0x34), not the Spiritual Hammer (type 6, word 0x79) |
| 154 | 13 | bozak 78 | Down (record 0x18B = 0): status 10, on the list DS:C282 (count BD4C, at most 20), loses 154. After the attack the blast 0x097A8: for each: [0208], every creature of Near(1) whose status is not 10: **1d6 damage, no save, no element**; then status 6 and off the map |
| 155 | none | - | the routine of 132 (Death Knights' 41): 0x4DE90 with modifier 0 |
| 156 | 13 | enchanted kapak 88 | Dead or at 0 hit points: each square of the 3 x 3 round it on the map (0..49, 0..24) that is plain floor (terrain passability 1): 1 in 2, its own always, becomes acid (terrain 0x46, 0x50A0E) for 1d6; [8458] |
| 158 | 9 | zombie 37, mummy 38 | pending effect 52 (hold) is stopped |
| 159 | flag | zombie 37 | in the list of class 5, no handler, no other reader |
| 160 | 13 | - (from 152) | Status not 0: stands again, status 0, hit points 20, [846d]. Adds 165, 210, 166 (duration 3, **no mark**), 167. Removes 160, 151, 161, 162, 163, **and as 163 has a mark its "end" runs too**: 165 again, 166 (duration 3, mark), 213. The marked 166 is the one that explodes |
| 161 | 15 | fireshadow 40 | [8481] each turn; everyone in Near(1) **of the side against the carrier** (0x244CD gives the enemy's side number): 1d6 fire (BEBD = 1), no save |
| 162 | 10 | - (from 152) | attack roll + 2, and record 0x18E and 0x18F (AC, rear AC) + 2, at every roll: they pile up until the next recount |
| 163 | end | - (from 152) | adds 165, 166 (duration 3, mark), 213; removes 151, 160, 161, 162 |
| 164 | flag | - | no reader |
| 165 | 5, 6, 9 | chromatic dragon 74 | the pending effect is stopped, damage 0: nothing hurts it |
| 166 | end | - (from 160, 163) | The carrier goes down with status 8, [848b]. Then everyone who was in Near(1), both sides: **3d6 damage (16d8 when the carrier has 191), no save, no element**; then save (4, 0), failed and without 152, 160 and 166: [8495], and 53 (0x35) added (no duration, no mark) unless it has one |
| 167 | 15 | - (from 160) | the first enemy in Near(1): [84a0], **2d6 damage (8d8 with 191)**, no save, no element; the turn ends. Nobody near: the turn goes on |
| 168 | 5, 6 | mummy 38 | fire and magic together (BEBD bits 1 and 8): damage + the number of dice (B7F4) |
| 169 | 5 | mummy 38 | current's weapon has a plus above 0: damage / 2. No other weapon is changed |
| 170 | 2, 3 | mummy 38 | The other without 50 and without 215: adds 215 (0x3840, param 255, mark) and 172 (0xA8C0, param = 1d6 x 32 + 31, mark); [84ad]. No save |
| 171 | 8 | mummy 38 | Once, when the fight starts: 171 is taken from **everybody** in play. Each creature of the side against the carrier: save (0, m), m = 1 when 6 or more of its side fight (B7F2 + side) and 2 more for race 6 (human): failed: Give 52 for 1d4 (param 12), [84b9]. Since every 171 is taken at the first, one mummy's roll counts, not one a mummy |
| 172 | end (clock) | - (from 170) | Not under the effect lock. [84d0]; Charisma (record 0x83) - 2 when above 3, never below 3; param / 32 > 1: param - 32 and added again (0xA8C0); else down with status 8, [84d8]: after 1d6 months |
| 173 | 6 | shambling mound 39 | electricity: stopped, damage 0; 1d8 is rolled and dropped, hit points + 8 **with no upper limit** (a byte) |
| 174 | 5, 6 | shambling mound 39 | fire or cold: save (4, 0); made, and the spell's row has a save entry (+ 0x0A not 0): damage 0; else half. Class 5 tests it for weapons with an element too |
| 175 | 5 | shambling mound 39 | damage / 2, always |
| 176 | 2, 3 | shambling mound 39 | At the second hit with the first attack form (BCDF = 2; any later hit of the same attack with BCDF still 2 as well), the other standing and without 178, 177 and 150: [84e7] + name. The other gets 178 (param = its index) and 177 (param = **2d4**), 178's handler runs at once; the carrier gets 179 (param = the other's index, mark) |
| 177 | 15 | - (from 176, 208) | param 0: [84f2], down with status 6; else param - 1. So death comes at the start of its turn number param + 1 |
| 178 | 18 | - (from 176, 208) | its movement left (combat record + 7) is 0; the player's too. It may still attack |
| 179 | 13, 14, end | - (from 176, 208) | The held one is param's index. When the carrier or the held one is down, or 179 ends: the held one loses 178 and 177 and its movement is counted again; 179 goes. Else the carrier's attacks become 2 and 0, first form dice 2, sides 8 (record 0x190 = 2, 0x191 = 0, 0x192 = 2, 0x194 = 8: **2 attacks of 2d8** + its bonus), it attacks the held one (0x26636) and its turn ends; when that one falls 178, 177 and 179 go |
| 180 | 14 | death dragon 44 | section 4 |
| 181 | 19 | giant anemone 16, two-headed troll 42 | while DS:B7F3 (its side's fighters) is above 0: 1 hit point (0x092E7 in the mode mummy rot does not stop) |
| 182 | 13 | gas spore 6 | Not with 194. [84fd]; Near(2), both sides, without 183: **6d6 damage, save (2, 0) for half**, no element of its own. The carrier: status 6, off the map; then the waiting death blasts (0x5A2EC) |
| 183 | flag | gas spore 6 | spares its carrier from 182 |
| 184 | 2, 3 | gas spore 6 | after any hit, 0 damage too: the other without 76 gets 185 (0x5A0, param 255, mark), [84ad], no save. The carrier gets 194 and dies (status 6), so 182 does not run |
| 185 | end | - (from 184) | down with status 6, [8507]: after a day unless cured |
| 186 | 4 | black pudding 1 | Every readied item of the other whose type is worn on the body (type byte 0 = 2): plus above the floor: plus - 1, [8519]; else the item is gone, [8532]. The floor is 0, for types 0x23, 0x24 and 0x26 -1. With at least one such item: damage 0. No save |
| 187 | 5 | enchanted baaz 87 | The damage is not 0 and divisible by 3, and everything of 153 (within 1 square, 1d20 >= Dexterity - 3, not cursed): the attacker loses the weapon the same way. The damage counts |
| 188 | 13 | enchanted bozak 89 | As 154 with the list DS:AD70 (count AD6E). Blast 0x0993F: Near(2), the size taken as 1: spell 87 (ice storm, 0x57FBB) on all of them: 3d10, 1d10 under water, element 8 only, no save, magic resistance applies at the level of whoever is the current creature |
| 189 | 13 | enchanted sivak 90 | As 154 with the list DS:ADC4 (count AD6F). Blast 0x09A8B: it is the current creature and casts spell 124 (meteor swarm) from its square: nothing under water |
| 190 | flag | - | backstabs like a thief (0x274EF: behind, within 1 square, no weapon or type 3, 4, 0x11 to 0x13, 0x3F, 0x43) |
| 191 | flag | enchanted aurak 91 | the stronger dice of 166 and 167 |
| 192 | 6 | bakali 53, 54, 55 | cold: damage + damage / 5 |
| 193 | 5 | black pudding 1 | 0x4EBC5 with 255: damage 0 from every weapon whose plus is below 255 as an unsigned byte. Then no weapon and no magic (BEBD bit 8): damage 0. So **no blow hurts it** (only a weapon of exactly - 1 would: 0xFF); spells do |
| 194 | flag | - (from 184) | keeps 182 from running |
| 195 | 8 | gorgon 20 | while somebody in play has 195: the carrier gets 203 (duration 255, param 4) if it has none |
| 196 | end (clock) | - (from 201) | Status 4 or 5 becomes 6. Only with hit points above 0 and below the maximum. Not under the lock. Every round (every 10 minutes outside a fight), 1d8 fire (BEBD = 1), no save; at 0 hit points status 6 ([8575]), else [8590]; above 0 it is added again (param 255, mark). **Healed to the maximum it goes out.** Not while DS:B7FB is set: then it only waits. Only the two rests of the camp's FIX set it (0x47280), not a plain rest |
| 197 | 5 | fireshadow 40 | From farther than 1 square: unchanged. From within: damage 0 unless the weapon has a plus (not 0) |
| 198 | 14 | fireshadow 40 | section 4. Effect 147 also tests it (one in two: status 8) |
| 199 | 2, 3 | enchanted kapak 88 | the other saves (4, - 4); failed: 3d6 is rolled **and dropped**, then 0x4DE90 with modifier 0: a second save (0, 0) or Give 52 for 10 (param 12), [830e] ([8304] when the carrier has 88) |
| 200 | 4 | - (Dragonlances' item effect) | in a fight, against flag 0x80 of record 0xC8 (a dragon): damage = the carrier's hit points now |
| 201 | 4 | fireshadow 40 | The other saves (4, 0); failed: 196 (duration 1, param 0, mark) unless it has it. With damage: [85c7] or, still above 0 hit points, [8590] |
| 202, 203, 204 | 14 | Baldric 84; - (from 195); sea dragon 14 | section 4 |
| 205 | 6, 12 | disir 92, 93 | fire: damage = damage / 5 x 4 (the rest of the division is lost), save roll + 4 |
| 206 | 2, 3 | disir 92, 93 | the other saves (0, 0); failed: [85e2], 207 anew for 1d4 (param 255, no mark) |
| 207 | 16, end | - (from 206) | attack roll - 1 (it is asked in the roll against the armour class, not in class 10) |
| 208 | 2, 3 | giant squid 17 | **4 in 10** (1d10 <= 4), then all as 176 with [85f8] |
| 209 | 14 | eye of the deep 15 | section 4 |
| 210 | flag | chromatic dragon 74 | makes no free attack on one who walks away (0x25646) |
| 211 | 2, 3 | giant anemone 16 | the other saves (0, 0); failed: damage + 1d6 **after the blow was dealt: the cell is raised, no hit points are lost**, Give 52 for 3d6 (param 12), [830e] |
| 212 | 2, 3 of the attacker | giant anemone 16 | who hits it from within 1 square with a damage of at most 15: [863d], 3d4 acid (BEBD = 0x100), no save |
| 213 | flag | chromatic dragon 74 | does nothing of its own: its turn ends at once under the computer (0x2DE10), it always faces 2 and can't turn (0x2ACCB, 0x26636, 0x2D554), no free attacks (0x25646) |
| 214 | 4, 11 | - (Dragonlances' item effect) | In a fight. Carrier = current: the other has flag 0x80 of record 0xC8 (a dragon): one with effect 84 (the red dragon's breath): damage + 6; any other: damage **becomes** 3d12 + Strength's bonus + 6. The carrier is attacked by a dragon: the dragon's attack roll **+ 3** |
| 215 | end (clock) | - (from 170) | added again (0x3840 = ten days, same param, mark) and 1 hit point back, in the mode mummy rot does not block |

## 4. Rays and breaths of the computer's turn (class 14)

All: aim (below), then the message, the carrier turns to the first target, the ray is drawn, each creature of the cone is treated, a charge is used and
the turn ends. Charges sit in the param. "Max" = the carrier's maximum hit points (record 0x89).

| Id | Aim | Cone (width, length) | Elements | Each target |
|---|---|---|---|---|
| 83 | spell 23 | 3, 9 | 0x21 | 24d10 + 12, save (3, 0) half. As Pools |
| 84 | 23 | 3, 9 | 0x21 | Max, save (3, 0) half. As Pools |
| 85 | 23 | 3, 7 | 0x22 | as 84. As Pools |
| 96 | 23 | 1, 6 | 0x20 | as 84. As Pools |
| 180 | 23 | 1, 8 | 0x60 | as 84 (bit 0x40: safe with bit 8 of record 0xC8) |
| 202 | 23 | 1 in 2: 4, 5 | what BEBD held | save (3, 0) or Give 52 for 10 (param 12), [877e]. **Both halves end here**: the other half (cold, 3, 7, 0x22) looks cold but paralyses too |
| 90, 204 | 130 | 0xFF, 3 | 0x20 | Max, save (3, 0) half; own side is hit too. 90 as Pools |
| 91 | 51 | the bolt 0x56E32, length 9 | 0x24 | Max. As Pools |
| 198 | 23 | 1, 13 | 0 | **4d4; save (3, 0) is rolled but halves nothing** (reduction 0), at 0 hit points status 8, [85b6]. A charge only in rounds 0, 6, 12...: param is set to 1 then (and whenever above 1), so once in six rounds |
| 203 | 23 | 2, 6 | 0 | save (1, 0), failed: down with status 7. Charges: the param (4 from 195), never refilled |
| 209 | 23 | 2, 3 | 0 | Give 52 for 2d4 (param 255), save (0, 0) voids it. No limit |

Charges of 83, 84, 85, 91, 96, 180 and 202: param = 3 in round 0 or when above 3. 90 and 204: only in round 0.

## 5. Original bugs seen here (candidates for original-bugs.md)

- 151 never runs in the program, so auraks have neither breath nor bolts; ours runs it (`EffectHandlers.DqkTrigger`, s237). Class 14 (0x07202) has 152 in its place, a slip (section 3).
- 173 rolls 1d8 and heals 8, above the maximum too.
- 199 rolls 3d6 for the length and gives 10.
- 202's "cold" breath deals no cold damage (original bug).
- 211's extra 1d6 comes after the damage has been taken off.
- 179 calls itself again when it ends without a held creature: nothing clears its mark first.
- 60, 103 and 125 (0x4EBC5) read a weapon's plus without its sign: a cursed -1 counts as 255 and hurts. 131 (0x5445B) adds
  it to the damage the same way.
- 186's loop follows the link of the item it has just destroyed, which is cleared, and so ends there.
- The drain's trim of the spells (0x4F41D) reads the moon's spare slots from the stack when no mage level is left.
- 137 (`dqk-routine-ledger.md`) gives its effect to the carrier.

## 6. What carries each effect

Counted from the shipped files (`DqkEffectCarriersTests` prints the lists): 98 monsters of MONCHA.GLB by record id, `ITEM.DAT` templates whose
byte 15 is the effect and byte 16 has bit 0x80 (it works while the item is readied), and the spells whose row gives it. Monster 117 also wears an
item with effect 200, monster 119 one with 131. "By code" = the routines that add it with a constant id; ids that come from a variable are only those
of items (0x52DC4) and spells (0x5B3D9, 0x5C0ED).

**Nothing carries and nothing applies**: 18, 40, 43, 44, 58, 59, 67, 75, 80 to 83, 87, 99, 104, 107, 109, 114, 116, 128, 129, 136, 139, 142, 144 to 146,
153, 155, 157, 164, 190 (43 and 44 only add themselves again). A party carried over from Death Knights can bring 129, 136, 142, 145 and 146 (from Death Knights' 2, 77, 97, 115, 116) and
18, 43, 44, 82, 83, 107 and 109 under their own numbers; the number map is compared (dqk-dkk-import.md section 3), the handlers are rows of this file.

| Id | Monsters | Which | Items | Spells | By code |
|---|---|---|---|---|---|
| 1 | 7 | 28 33 55 59 117 118 119 | - | 1 62 | - |
| 2 | - | - | - | 2 | - |
| 3 | - | - | - | 70 | - |
| 4 | - | - | - | - | 0x577CB |
| 5 | - | - | 204 | 5 11 60 77 | - |
| 6 | 6 | 1 31 32 33 34 35 | 231 | - | - |
| 7 | 3 | 66 68 69 | - | - | - |
| 8 | 4 | 112 117 118 119 | - | 6 16 | 0x3B27F |
| 9 | 4 | 28 33 55 59 | - | 7 17 | - |
| 10 | 5 | 28 55 117 118 119 | 230 | 8 | - |
| 11 | - | - | - | 10 63 81 96 120 | 0x58DEB |
| 12 | - | - | - | 12 13 | 0x559A8 |
| 13 | - | - | - | 90 | - |
| 14 | - | - | - | 14 | - |
| 15 | - | - | - | - | 0x55E38 |
| 16 | - | - | - | 18 | - |
| 17 | 4 | 41 48 50 118 | - | 19 | - |
| 19 | - | - | - | 22 | - |
| 20 | 7 | 28 33 41 55 117 118 119 | - | 24 | 0x586DA |
| 21 | - | - | - | 25 59 | - |
| 22 | - | - | - | 26 | - |
| 23 | - | - | - | 28 | - |
| 24 | 21 | 14 21 23 44 45 46 50 56 57 62 63 65 67 70 71 77 82 83 84 85 91 | - | 29 | - |
| 25 | - | - | - | 30 50 97 116 136 | 0x4E95F |
| 26 | 1 | 113 | - | - | 0x4E0CD |
| 27 | - | - | - | 86 | 0x579B5 0x57EAF 0x58F4C |
| 28 | 5 | 34 41 48 50 118 | - | 32 | - |
| 29 | - | - | - | 33 | - |
| 30 | - | - | - | 34 | - |
| 31 | - | - | - | - | 0x4E74A 0x4E7B0 |
| 32 | - | - | - | 73 | - |
| 33 | - | - | - | 38 | 0x5042D 0x5902A |
| 34 | - | - | - | 40 | 0x5721C |
| 35 | - | - | - | 82 | 0x4EDFB 0x57AFF |
| 36 | - | - | 224 | 44 100 | - |
| 37 | - | - | - | 45 | - |
| 38 | - | - | - | 35 | 0x56343 |
| 39 | - | - | - | 48 127 140 | - |
| 41 | 3 | 41 48 50 | - | 54 | - |
| 42 | - | - | - | 55 | 0x4EFA5 0x57EAF |
| 45 | - | - | 237 | 52 57 69 | - |
| 46 | - | - | - | 53 | - |
| 47 | 1 | 113 | - | - | - |
| 48 | 3 | 66 68 69 | - | - | - |
| 49 | 4 | 28 117 118 119 | - | 42 | - |
| 50 | - | - | - | - | 0x57D74 |
| 51 | - | - | - | 27 | - |
| 52 | - | - | - | 23 49 94 108 130 139 | 0x4DE90 0x4FAA2 0x5156B 0x52A7C 0x52C7F 0x54A51 |
| 53 | - | - | - | 21 | 0x5100F |
| 54 | 3 | 34 50 89 | - | - | 0x57D74 |
| 55 | - | - | - | - | 0x53D69 |
| 56 | 1 | 77 | 234 | - | - |
| 57 | 3 | 41 50 118 | - | 112 | - |
| 60 | 1 | 23 | - | - | - |
| 61 | - | - | 232 | - | - |
| 62 | - | - | - | - | 0x08AEC 0x4EC86 |
| 63 | - | - | - | 88 | - |
| 64 | 3 | 5 11 19 | - | - | - |
| 65 | - | - | - | 114 | - |
| 66 | 1 | 24 | - | - | - |
| 68 | - | - | - | 93 | - |
| 69 | - | - | - | 80 | - |
| 70 | 1 | 12 | - | - | - |
| 71 | - | - | - | 79 | - |
| 72 | - | - | 49 200 201 | - | - |
| 73 | 15 | 14 44 45 46 56 57 62 65 67 71 82 83 84 85 119 | - | 95 135 | - |
| 74 | - | - | 203 | - | - |
| 76 | 1 | 8 | 205 | - | - |
| 77 | - | - | - | - | 0x53AEF |
| 78 | - | - | 207 | - | - |
| 79 | 1 | 23 | - | - | - |
| 84 | 2 | 45 67 | - | - | - |
| 85 | 2 | 71 85 | - | - | - |
| 86 | 1 | 3 | - | - | - |
| 88 | 1 | 31 | - | - | - |
| 89 | - | - | 48 | - | - |
| 90 | 2 | 65 83 | - | - | - |
| 91 | 2 | 62 82 | - | - | - |
| 92 | 11 | 21 24 25 31 32 33 34 35 36 51 119 | - | - | - |
| 93 | 7 | 7 13 39 40 43 73 76 | - | - | - |
| 94 | 1 | 113 | - | - | - |
| 95 | 1 | 118 | - | - | - |
| 96 | 3 | 46 56 57 | - | - | - |
| 97 | 2 | 115 119 | - | - | - |
| 98 | 10 | 1 25 31 32 33 34 35 36 37 38 | - | - | - |
| 100 | 14 | 14 44 45 46 56 57 62 65 67 71 82 83 84 85 | - | - | - |
| 101 | 1 | 36 | - | - | - |
| 102 | 5 | 25 32 33 34 35 | - | - | - |
| 103 | 12 | 21 24 25 31 32 33 34 35 36 38 44 73 | - | - | - |
| 105 | - | - | - | - | 0x3B27F |
| 106 | - | - | - | 117 | - |
| 108 | 1 | 73 | - | - | - |
| 110 | - | - | - | - | 0x5FEC9 |
| 111 | - | - | - | 84 | 0x53AEF 0x57C3A |
| 112 | 3 | 34 50 89 | - | - | 0x57D74 |
| 113 | - | - | - | 128 | 0x5735A |
| 115 | - | - | 214 | - | - |
| 117 | 1 | 4 | - | - | - |
| 118 | - | - | - | 121 | 0x58F4C |
| 119 | - | - | - | 109 | 0x586DA |
| 120 | - | - | - | - | 0x4F361 |
| 121 | 3 | 48 50 70 | - | 118 | - |
| 122 | 3 | 41 48 50 | - | 119 | - |
| 123 | 1 | 50 | - | 122 | - |
| 124 | 4 | 32 33 34 35 | - | - | - |
| 125 | 1 | 43 | - | - | - |
| 126 | 5 | 21 32 33 34 35 | - | - | - |
| 130 | - | - | - | - | 0x54370 |
| 131 | - | - | 46 215 216 | - | - |
| 132 | 1 | 52 | - | - | - |
| 133 | 1 | 70 | - | - | - |
| 134 | 1 | 70 | - | - | - |
| 135 | 1 | 70 | - | - | - |
| 137 | 1 | 52 | - | - | - |
| 138 | 2 | 24 51 | - | - | - |
| 140 | - | - | 219 | - | 0x5FDB0 |
| 141 | 5 | 24 37 38 51 52 | - | - | - |
| 143 | 6 | 21 24 37 38 51 52 | - | - | - |
| 147 | - | - | 148 | - | - |
| 148 | - | - | - | - | 0x50221 |
| 149 | - | - | - | - | 0x2CC6B |
| 150 | 9 | 14 15 16 17 18 19 57 59 60 | 235 | - | - |
| 151 | 2 | 77 91 | - | - | - |
| 152 | 2 | 77 91 | - | - | - |
| 154 | 1 | 78 | - | - | - |
| 156 | 1 | 88 | - | - | - |
| 158 | 2 | 37 38 | - | - | - |
| 159 | 1 | 37 | - | - | - |
| 160 | - | - | - | - | 0x5070D |
| 161 | 1 | 40 | - | - | 0x5070D |
| 162 | - | - | - | - | 0x5070D |
| 163 | - | - | - | - | 0x5070D |
| 165 | 1 | 74 | - | - | 0x50CF0 0x50F52 |
| 166 | - | - | - | - | 0x50CF0 0x50F52 |
| 167 | - | - | - | - | 0x50CF0 |
| 168 | 1 | 38 | - | - | - |
| 169 | 1 | 38 | - | - | - |
| 170 | 1 | 38 | - | - | - |
| 171 | 1 | 38 | - | - | - |
| 172 | - | - | - | - | 0x514B0 0x5163A |
| 173 | 1 | 39 | - | - | - |
| 174 | 1 | 39 | - | - | - |
| 175 | 1 | 39 | - | - | - |
| 176 | 1 | 39 | - | - | - |
| 177 | - | - | - | - | 0x51765 0x5291D |
| 178 | - | - | - | - | 0x51765 0x5291D |
| 179 | - | - | - | - | 0x51765 0x5291D |
| 180 | 1 | 44 | - | - | - |
| 181 | 2 | 16 42 | - | - | - |
| 182 | 1 | 6 | - | - | - |
| 183 | 1 | 6 | - | - | - |
| 184 | 1 | 6 | - | - | - |
| 185 | - | - | - | - | 0x51C06 |
| 186 | 1 | 1 | - | - | - |
| 187 | 1 | 87 | - | - | - |
| 188 | 1 | 89 | - | - | - |
| 189 | 1 | 90 | - | - | - |
| 191 | 1 | 91 | - | - | - |
| 192 | 3 | 53 54 55 | - | - | - |
| 193 | 1 | 1 | - | - | - |
| 194 | - | - | - | - | 0x51C06 |
| 195 | 1 | 20 | - | - | - |
| 196 | - | - | - | - | 0x522EC 0x52703 |
| 197 | 1 | 40 | - | - | - |
| 198 | 1 | 40 | - | - | - |
| 199 | 1 | 88 | - | - | - |
| 200 | - | - | 141 | - | - |
| 201 | 1 | 40 | - | - | - |
| 202 | 1 | 84 | - | - | - |
| 203 | - | - | - | - | 0x527D9 |
| 204 | 1 | 14 | - | - | - |
| 205 | 2 | 92 93 | - | - | - |
| 206 | 2 | 92 93 | - | - | - |
| 207 | - | - | - | - | 0x52874 |
| 208 | 1 | 17 | - | - | - |
| 209 | 1 | 15 | - | - | - |
| 210 | 1 | 74 | - | - | 0x50CF0 |
| 211 | 1 | 16 | - | - | - |
| 212 | 1 | 16 | - | - | - |
| 213 | 1 | 74 | - | - | 0x50F52 |
| 214 | - | - | 213 | - | - |
| 215 | - | - | - | - | 0x514B0 0x52D77 |

**The statue effect 140 (0x8C)** as an item's effect is item 219's alone (`ITEM.DAT`, byte 15; `ITEMS.DAT` holds the types, not the items). The
treasures of scripts 1 and 42 give it; no monster carries or wears it, no spell row and no shop has it. The same in v1.0 and the German release
(`DqkEffectCarriersTests`). As an effect on a character it marks the day's laying on of hands (0x5FDB0).

## 7. Corrections to the rows of 1 to 148 (`dqk-routine-ledger.md`)

- **15** (0x4E0CD), **43** (0x4E74A), **62** (0x4EC86): not "same" as Pools' or incomplete there: none tests `removed`. 15 adds 26 for 10 and takes 1 hit
  point above 1, when it is given and when it ends (it does not repeat); 43 lowers Strength by 1 an hour and adds itself again; 62 adds itself again for 60 and heals 1.
- **25** (0x4E3DA): also sets DS:AE66 (the target can't be picked) unless the current creature has 24.
- **32**: tests record 0xC7 bit 1; the save is rolled either way.
- **28** (Mirror Image): the spell row's word + 0x13 ("against an enemy") decides, not its area.
- **133** (0x4FFE2): begins with a burst on the carrier's square (0x249BF: 1, her set 0x19 = Pools' 0x17, sound word 12), before the search; it
  is the only one of the unit. Its random draws come before the damage dice (removed or not).
- **88** (0x4F145): the carrier's 0x58 decides between "paralyzed" (8304) and "paralyzed by poison" (830E), as in 132 and 155.
- **70** (0x4EDFB): DS:BCE3 becomes the first target even when the pick finds nobody.
- **41** (0x4E5FE): "Avoids it" takes one off the hits made (DS:BCDF), as in Pools (DS:A7DF).
- **143**: spares from category 0 (poison) saves, and from the stinking cloud on the ground.
- Acid ground (terrain 0x46): the check 0x07F9B deals 1d6 (0x08399, BEBD = 0x100) at each step (0x23499) and at the end of the round (0x2336C).

## The round loop's order and effect 133 (s252)

- **Leadership** (0x29B32 / 0x29AB0) is the first call of 0x2299D, before the start 0x2DAC7: ours the same (`Leadership_29B32`,
  `Leadership_precedes_the_opening_trigger...`). An order byte outside 1 to 3 reads what is left on the stack; ours takes 0.
- **Death blasts:** the order is the ledger's row 0x5A2EC, put right in s252. Not reproduced: a waiting one already off the map would burst at
  its last square in the program and does nothing in ours; no way to get there is known `[?]`.
- **Clean-up** (0x22401), after the ageing 0x2252F: for each creature 0xB0, 0xD0, the fled test (effect 0x0B), then the dropped effects. `EndPod`
  has the same order (read, s252; `Ageing_comes_before_each_ones_clean_up`).
- **Effect 133** (0x4FFE2) on a carrier already off the map: the routine has no test for it. The removal 0x2B075 clears only the slot's size, so the
  burst is at the last square; ours does the same (`Effect_133_still_bursts_at_the_last_square_after_removal`).
