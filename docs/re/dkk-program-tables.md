# DKoK v1.10 program tables (step 5 G5)

Death Knights of Krynn v1.10: START.EXE (EXEPACK, data segment = paragraph 0x0BCE of the unpacked image) and GAME.OVR.
"DS:NNNN" is a data segment offset, "rec" the 216-byte record, "n" a routine's instruction count. CoK = Champions v1.2 (`cok-program-tables.md`,
`cok-effects.md`), PoD = Pools of Darkness v1.10. Sections 1 and 2 are the start of the effect and spell lanes.

## 1. Effect handlers (DS:BE7E + 4 x id)

- **Ids 1..121**, far pointers to overlay stubs, filled by the builder in `tpov_0068` (from `:294b`) and the spell unit's
  (`tpov_00a3`, ids 78, 81, 85, 90, 100, 104). The survey's 127, 128 and 130 are not handlers: those cells (DS:C07A, C07E, C086)
  are the wall slot table DS:C078 (CoK's 126 and 128 the same).
- **Caller** `tpov_00c5:0185`: with DS:C466 (CoK DS:713C) set it calls DS:C062 = **id 121, the item effect**, whatever the id (CoK: id 120).
- **Fight cells, DKoK = CoK**: BE6A = 6B2E save roll, BE6C = 6B30 damage, BE6D = 6B31 element mask, BE70 = 6B33 spell, BE71 number of dice of the last roll (`tpov_00c5:1233(sides, count)` stores its count), BE74 = 6B37 target blocked (cleared, set by the class 1 handlers and read by the target check `tpov_0089:10ab`, `FightState.TargetBlocked`),
  BE78 = 6B3B attack roll, C31D/C31F = 6FEB/6FED the picked target, C471 = 714B combat round, 8C4E = 4B49 mode (5 a fight), A2C2 = 6096 current member,
  A2C6 = 609A party. Element bits: 1 fire, 2 cold, 4 electricity, 8 magic, 0x10 acid, 0x20 breath, 0x40 death.
- **Record**: 0x7A = CoK 0x140, 0xC7 / 0xC8 = 0x188 / 0x189 status, 0xC9 = 0x18A side, 0xCC / 0xCD = 0x18D / 0x18E AC and rear AC, 0xD6 = 0x197 HP, 0x28 = 0x62
  HP maximum, 0x81 = 0x147 weapon, 0xBD = 0x183 combat record.
- The 4-instruction routine `tpov_0068:28df` is the empty one. Similarity = matching instructions with addresses, locals and record offsets masked
  (1.00 = the same code; short routines match by chance: read them). Below 0.60 no partner is named. "CoK ids" / "PoD ids" are the ids that run the partner:
  **take the port of that id**. PoD keeps SotSB's effect numbers.
- Verdict: *same* = the CoK id's meaning; *variant* = the same with a small difference; *changed* = the id means something else than in CoK: never
  run CoK's port under it.

| Id | DKoK routine | n | CoK at this id | Nearest CoK routine (CoK ids) | Nearest PoD routine (PoD ids) | Verdict | Reading |
|---|---|---|---|---|---|---|---|
| 1 | `tpov_0068:0114` | 6 | `tpov_0065:0124` | `tpov_0065:0124` 1.00 (1) | `tpov_007c:0128` 0.86 (1) | same |  |
| 2 | `tpov_0068:0124` | 44 | `tpov_0065:0134` | - | - | changed | not mode 5 or removed: nothing; else the combat partner (rec 0xBD, +10) rolls a save (type 1), failed: "is stunned", effect 6, 3 |
| 3 | `tpov_0068:018e` | 50 | `tpov_0065:016a` | `tpov_0065:016a` 0.88 (3) | `tpov_007c:017a` 0.88 (3) | same |  |
| 4 | `tpov_0068:0219` | 12 | `tpov_00ba:4ab8` | `tpov_0065:0681` 0.67 (20) | `tpov_007c:020f` 0.92 (4) | changed | added: when the current member's rec 0x7A bit 0 is set, attack roll DS:BE78 - 7 (CoK 4 was a monster special) |
| 5 | `tpov_0068:28df` | 4 | `tpov_0065:3881` | - | - | same | empty |
| 6 | `tpov_0068:00e7` | 11 | `tpov_00ba:546e` | `tpov_0065:34db` 1.00 (106) | `tpov_007c:295c` 1.00 (106) | changed | loses its turn (`tpov_00cf:2bac`), as 27, 31, 52, 53 |
| 7 | `tpov_0068:0239` | 103 | `tpov_0065:0208` | `tpov_0065:0208` 0.83 (7) | - | same |  |
| 8 | `tpov_0068:0362` | 15 | `tpov_0065:0344` | `tpov_0065:0344` 0.80 (8, 45) | `tpov_007c:02b9` 0.75 (9, 46) | same | alignments 2, 5, 8 |
| 9 | `tpov_0068:0394` | 8 | `tpov_0065:0379` | `tpov_00ba:42ca` 0.71 () | `tpov_007c:0e16` 0.75 (36) | changed | empty (CoK: alignments 0, 3, 6; its protection-from-good spells are gone) |
| 10 | `tpov_0068:03a6` | 13 | `tpov_0065:03ae` | `tpov_0065:03ae` 1.00 (10) | `tpov_007c:3278` 0.64 (126) | same |  |
| 11 | `tpov_0068:03c5` | 72 | `tpov_0065:03cd` | `tpov_0065:03cd` 0.92 (11) | `tpov_007c:031b` 0.85 (11) | same |  |
| 12 | `tpov_0068:28df` | 4 | `tpov_0065:04b1` | - | - | same | empty |
| 13 | `tpov_0068:04a5` | 10 | `tpov_0065:04c2` | `tpov_0065:17c6` 0.76 (57) | `tpov_007c:3221` 0.80 (122) | changed | AC and rear AC (rec 0xCC / 0xCD) - 2 |
| 14 | `tpov_0068:28df` | 4 | `tpov_0065:05bc` | - | - | same | empty |
| 15 | `tpov_0068:04c4` | 50 | `tpov_0065:05c3` | `tpov_0065:05c3` 0.80 (15) | `tpov_007c:042b` 0.92 (15) | same |  |
| 16 | `tpov_0068:28df` | 4 | `tpov_0065:0625` | - | - | same | empty |
| 17 | `tpov_0068:0545` | 15 | `tpov_0065:062c` | `tpov_0065:062c` 0.87 (17) | `tpov_007c:04ba` 0.73 (17) | same |  |
| 18 | `tpov_0068:0576` | 19 | `tpov_0065:065d` | `tpov_0065:065d` 1.00 (18) | `tpov_007c:04f1` 0.95 (18) | same |  |
| 19 | `tpov_0068:28df` | 4 | `tpov_0065:3881` | - | - | same | empty |
| 20 | `tpov_0068:059a` | 15 | `tpov_0065:0681` | `tpov_0065:0681` 1.00 (20) | `tpov_007c:051b` 0.71 (20) | same |  |
| 21 | `tpov_0068:05bf` | 63 | `tpov_0065:06b2` | - | `tpov_007c:18ad` 0.60 (68) | variant | CoK's interrupt of the spell being cast, then also drops the readied spell and loses the turn |
| 22 | `tpov_0068:067c` | 38 | `tpov_0065:0725` | `tpov_0065:0725` 0.78 (22) | `tpov_007c:060d` 0.88 (22) | same |  |
| 23 | `tpov_0068:06dc` | 159 | `tpov_0065:07b5` | `tpov_0065:07b5` 0.93 (23) | `tpov_007c:068b` 0.93 (23) | same |  |
| 24 | `tpov_0068:28df` | 4 | `tpov_0065:3881` | - | - | same | empty |
| 25 | `tpov_0068:08cb` | 20 | `tpov_0065:09b3` | `tpov_0065:09b3` 1.00 (25) | `tpov_007c:0886` 0.97 (25) | same |  |
| 26 | `tpov_0068:0900` | 21 | `tpov_0065:09e8` | `tpov_0065:09e8` 0.85 (26) | `tpov_007c:08b6` 0.81 (26) | same |  |
| 27 | `tpov_0068:00e7` | 11 | `tpov_0065:00f7` | `tpov_0065:00f7` 1.00 (27, 31, 51, 52, 53) | `tpov_007c:295c` 1.00 (106) | same |  |
| 28 | `tpov_0068:093f` | 50 | `tpov_0065:0a2f` | `tpov_0065:0a2f` 0.92 (28) | `tpov_007c:0903` 0.61 (28) | same |  |
| 29 | `tpov_0068:09b9` | 13 | `tpov_0065:0ab8` | `tpov_0065:0ab8` 1.00 (29) | `tpov_007c:1030` 0.71 (42) | same |  |
| 30 | `tpov_0068:09d5` | 52 | `tpov_0065:0ae0` | `tpov_0065:0ae0` 0.73 (30) | `tpov_007c:0a11` 0.84 (30) | variant | CoK's, without the clamp of the THAC0 bytes at 0x32; redraws when it is the current member |
| 31 | `tpov_0068:00c9` | 11 | `tpov_0065:00f7` | `tpov_0065:00f7` 1.00 (27, 31, 51, 52, 53) | `tpov_007c:295c` 1.00 (106) | same |  |
| 32 | `tpov_0068:0a7e` | 27 | `tpov_0065:0bc9` | `tpov_0065:09b3` 0.77 (25) | `tpov_007c:19aa` 0.91 (69) | changed | added, creature flag rec 0x7A & 0x40 set, no effect 0x18: target blocked DS:BE74 = 1, attack roll - 4 |
| 33 | `tpov_0068:0ac5` | 12 | `tpov_0065:0cf0` | `tpov_0065:0cf0` 0.83 (33) | `tpov_007c:0bb2` 0.77 (33) | same |  |
| 34 | `tpov_0068:0aee` | 71 | `tpov_0065:0d19` | - | `tpov_007c:0aea` 0.82 (32) | changed | added in a fight: the partner without flag rec 0x7A & 1, or saving (type 4): "resists dispel evil"; else dispelled (gone, kind 8) and effects 4 and 0x22 end here (Dispel Evil) |
| 35 | `tpov_0068:0bab` | 169 | `tpov_0065:0d7c` | `tpov_0065:0d7c` 0.89 (35) | `tpov_007c:0c4a` 0.88 (35) | same |  |
| 36 | `tpov_0068:0d4d` | 6 | `tpov_0065:0f3f` | `tpov_0065:0f3f` 1.00 (36) | `tpov_007c:0e16` 0.86 (36) | same |  |
| 37 | `tpov_0068:0d5e` | 13 | `tpov_0065:0f50` | `tpov_0065:0f50` 0.83 (37) | `tpov_007c:0e2d` 0.85 (37) | same |  |
| 38 | `tpov_0068:28df` | 4 | `tpov_0065:04b1` | - | - | same | empty |
| 39 | `tpov_0068:0d88` | 40 | `tpov_0065:0f78` | `tpov_0065:0f78` 0.81 (39) | `tpov_007c:0e5b` 0.86 (39) | same |  |
| 40 | `tpov_0068:0df2` | 4 | `tpov_0065:0ff7` | - | - | changed | empty |
| 41 | `tpov_0068:0ed3` | 25 | `tpov_0065:1412` | `tpov_0065:1412` 1.00 (41) | `tpov_007c:0fee` 0.94 (41) | same |  |
| 42 | `tpov_0068:0f0d` | 15 | `tpov_0065:144c` | `tpov_0065:144c` 0.70 (42) | `tpov_007c:1030` 1.00 (42) | changed | added: DS:BE6E and BE6F halved (CoK: DS:6B32) |
| 43 | `tpov_0068:28df` | 4 | `tpov_0065:1469` | - | - | changed | empty (CoK: stinking or poison cloud) |
| 44 | `tpov_0068:28df` | 4 | `tpov_0065:1504` | - | - | changed | empty (CoK as 43) |
| 45 | `tpov_0068:0362` | 15 | `tpov_0065:0344` | `tpov_0065:0344` 0.80 (8, 45) | `tpov_007c:02b9` 0.75 (9, 46) | same | as 8 |
| 46 | `tpov_0068:28df` | 4 | `tpov_0065:0379` | - | - | changed | empty (CoK as 9) |
| 47 | `tpov_0068:0f30` | 12 | `tpov_0065:15a3` | `tpov_0065:15a3` 0.92 (47) | `tpov_007c:119e` 0.72 (47) | same |  |
| 48 | `tpov_0068:0f4f` | 20 | `tpov_0065:15cd` | - | - | changed | AC and rear AC + 1; save roll + 1 unless the spell's save type (table byte 9) is 4 |
| 49 | `tpov_0068:0f89` | 30 | `tpov_0065:16ef` | `tpov_0065:16ef` 0.97 (49) | `tpov_007c:11e4` 0.86 (49) | same |  |
| 50 | `tpov_0068:0fd4` | 20 | `tpov_0065:173a` | `tpov_0065:173a` 1.00 (50) | `tpov_007c:1237` 0.81 (50) | same |  |
| 51 | `tpov_0068:28df` | 4 | `tpov_0065:00f7` | - | - | changed | empty (CoK: loses its turn) |
| 52 | `tpov_0068:00c9` | 11 | `tpov_0065:00f7` | `tpov_0065:00f7` 1.00 (27, 31, 51, 52, 53) | `tpov_007c:295c` 1.00 (106) | same |  |
| 53 | `tpov_0068:00c9` | 11 | `tpov_0065:00f7` | `tpov_0065:00f7` 1.00 (27, 31, 51, 52, 53) | `tpov_007c:295c` 1.00 (106) | same |  |
| 54 | `tpov_0068:1005` | 20 | `tpov_0065:176b` | `tpov_0065:176b` 1.00 (54) | `tpov_007c:126e` 0.81 (54) | same |  |
| 55 | `tpov_0068:1036` | 4 | `tpov_0065:179c` | - | - | same | empty |
| 56 | `tpov_0068:103d` | 4 | `tpov_0065:17a3` | - | - | changed | empty (CoK: adds effect 0x19) |
| 57 | `tpov_0068:1044` | 10 | `tpov_0065:17c6` | `tpov_0065:17c6` 0.76 (57) | `tpov_007c:3221` 0.80 (122) | same |  |
| 58 | `tpov_0068:1063` | 24 | `tpov_0065:17ea` | `tpov_0065:334c` 0.61 (96) | `tpov_007c:3240` 0.96 (123) | changed | nullifies pending effects 0x0B, 0x23, 0x34, 0x3D, 0x6F (Mind Blank) |
| 59 | `tpov_0068:108d` | 17 | `tpov_0065:1891` | `tpov_0065:1b18` 0.94 (63) | `tpov_007c:1672` 0.81 (63) | changed | spell known and its level (table byte 1) below 5: nullified (Globe of Invulnerability) |
| 60 | `tpov_0068:10b4` | 10 | `tpov_0065:18b9` | `tpov_0065:17c6` 0.76 (57) | `tpov_007c:3221` 0.80 (122) | changed | AC and rear AC + 4 (Iron Skin) |
| 61 | `tpov_0068:28df` | 4 | `tpov_0065:1a72` | - | - | changed | empty (CoK: fire resistance) |
| 62 | `tpov_0068:10d3` | 32 | `tpov_0065:1acd` | `tpov_0065:1acd` 1.00 (62) | `tpov_007c:161f` 0.96 (62) | same |  |
| 63 | `tpov_0068:111e` | 17 | `tpov_0065:1b18` | `tpov_0065:1b18` 1.00 (63) | `tpov_007c:12f6` 0.86 (57) | same |  |
| 64 | `tpov_0068:1215` | 11 | `tpov_0065:1c21` | `tpov_0065:1c21` 1.00 (64) | `tpov_007c:1760` 0.88 (64) | same |  |
| 65 | `tpov_0068:1228` | 9 | `tpov_0065:1c34` | `tpov_0065:336f` 0.67 (98) | `tpov_007c:3278` 0.78 (126) | changed | electricity (bit 4): damage 0 |
| 66 | `tpov_0068:123d` | 25 | `tpov_0065:1c54` | `tpov_0065:3450` 0.92 (103) | `tpov_007c:1ec3` 0.69 (80) | changed | weapon bonus below + 3 and (race byte 0x20 below 7 or rec 0x30 below 4): damage 0; the magic-weapon test |
| 67 | `tpov_0068:1815` | 13 | `tpov_0065:1dc5` | `tpov_0065:31cf` 0.75 (87) | `tpov_007c:2827` 0.79 (101) | changed | level drain of the combat partner, 1 level (`:14c7`) |
| 68 | `tpov_0068:1836` | 13 | `tpov_0065:1f97` | `tpov_0065:3361` 0.67 (97) | `tpov_007c:284f` 0.79 (102) | changed | level drain, 2 levels (`:14c7`) |
| 69 | `tpov_0068:1857` | 13 | `tpov_0065:200b` | `tpov_0065:200b` 1.00 (69) | `tpov_007c:1760` 0.81 (64) | same |  |
| 70 | `tpov_0068:186e` | 79 | `tpov_0065:2037` | - | - | changed | every creature within range 1 takes 1d6 fire (`tpov_00c5:1c52`) |
| 71 | `tpov_0068:1940` | 114 | `tpov_0065:23a4` | `tpov_0065:23a4` 0.93 (71) | - | same |  |
| 72 | `tpov_0068:1a79` | 126 | `tpov_0065:24f4` | `tpov_0065:24f4` 0.89 (72) | - | same |  |
| 73 | `tpov_0068:1bce` | 23 | `tpov_0065:2665` | `tpov_0065:2665` 0.85 (73) | `tpov_007c:1b81` 0.63 (73) | same |  |
| 74 | `tpov_0068:1bff` | 38 | `tpov_0065:26a5` | - | `tpov_007c:31bc` 0.92 (121) | changed | fight: the partner takes 2d6, save type 4, element 0 |
| 75 | `tpov_0068:1c64` | 12 | `tpov_0065:26bf` | `tpov_0065:03ae` 0.88 (10) | `tpov_007c:3278` 0.67 (126) | changed | cold (bit 2): damage doubled |
| 76 | `tpov_0068:1c7e` | 44 | `tpov_0065:272a` | - | - | changed | fire (bit 1): magic fire (bit 8) heals by the damage; nullified |
| 77 | `tpov_0068:1cf2` | 106 | `tpov_0065:29d5` | `tpov_0065:29d5` 0.85 (77) | `tpov_007c:1c42` 0.78 (77) | same |  |
| 78 | `tpov_00a3:4f97` | 29 | `tpov_00ba:4dc2` | `tpov_00ba:2877` 0.61 () | `tpov_00bb:270e` 0.61 () | changed | casts spell 47 (Fireball) through `:1298`, then removes itself |
| 79 | `tpov_0068:1e47` | 112 | `tpov_0065:2b5f` | `tpov_0065:2b5f` 0.89 (79) | - | same |  |
| 80 | `tpov_0068:1f6b` | 8 | `tpov_0065:2cad` | `tpov_0065:3361` 0.88 (97) | `tpov_007c:326a` 0.88 (125) | changed | nullifies pending effect 0x23 |
| 81 | `tpov_00a3:4fd3` | 73 | `tpov_0065:3009` | - | `tpov_00bb:6b64` 0.92 (124) | changed | gaze: picks a target through DS:C150 ("gazes!"; PoD `tpov_00bb:6b64`) |
| 82 | `tpov_0068:28df` | 4 | `tpov_0065:303c` | - | - | changed | empty (CoK: fear aura) |
| 83 | `tpov_0068:1f79` | 16 | `tpov_00ba:546e` | `tpov_0065:03ae` 0.83 (10) | - | changed | electricity or cold (bits 4, 2): damage halved |
| 84 | `tpov_0068:1f9c` | 27 | `tpov_00ba:4eea` | - | - | changed | HP + 3 up to the maximum (regeneration) |
| 85 | `tpov_00a3:508c` | 124 | `tpov_00ba:50cf` | `tpov_00ba:50cf` 0.97 (85) | `tpov_00bb:6728` 0.84 (91) | same |  |
| 86 | `tpov_0068:1ff2` | 11 | `tpov_0065:31bc` | `tpov_0065:31bc` 1.00 (86) | `tpov_007c:1fa3` 0.88 (86) | same |  |
| 87 | `tpov_0068:2005` | 91 | `tpov_0065:31cf` | - | `tpov_007c:1db6` 0.82 (79) | changed | iron golem: magic fire heals by the damage (to the maximum) and is nullified; electricity slows (effect 0x2A, 3); every other pending effect is nullified |
| 88 | `tpov_0068:20e5` | 19 | `tpov_0065:31e2` | `tpov_0065:31e2` 0.95 (88) | `tpov_007c:1760` 0.67 (64) | same |  |
| 89 | `tpov_0068:2112` | 25 | `tpov_0065:320f` | `tpov_0065:320f` 1.00 (89) | `tpov_007c:2003` 0.94 (89) | same |  |
| 90 | `tpov_00a3:51cc` | 251 | `tpov_00ba:5227` | `tpov_00ba:546e` 0.88 (6, 83, 104) | `tpov_00bb:6874` 0.80 (83, 84, 85, 96) | changed | breath "acid", element 0x30, range 6 (CoK 6 / 83 / 104's routine shape) |
| 91 | `tpov_0068:215b` | 4 | `tpov_0065:3258` | - | - | same | empty |
| 92 | `tpov_0068:2162` | 8 | `tpov_0065:3881` | `tpov_0065:3361` 0.88 (97) | `tpov_007c:326a` 0.88 (125) | changed | nullifies pending effect 0x6F |
| 93 | `tpov_0068:2170` | 31 | `tpov_0065:325f` | `tpov_0065:325f` 0.90 (93) | `tpov_007c:17f2` 0.86 (66) | same |  |
| 94 | `tpov_0068:21bd` | 51 | `tpov_0065:32a8` | `tpov_0065:32a8` 1.00 (94) | `tpov_007c:2078` 0.97 (94) | same |  |
| 95 | `tpov_0068:223d` | 19 | `tpov_0065:3328` | `tpov_0065:3328` 1.00 (95) | `tpov_007c:2100` 0.83 (95) | same |  |
| 96 | `tpov_0068:2261` | 12 | `tpov_0065:334c` | `tpov_0065:334c` 1.00 (96) | `tpov_007c:04f1` 0.73 (18) | same |  |
| 97 | `tpov_0068:2276` | 8 | `tpov_0065:3361` | `tpov_0065:3361` 1.00 (97) | `tpov_007c:326a` 0.88 (125) | same |  |
| 98 | `tpov_0068:2284` | 12 | `tpov_0065:336f` | `tpov_0065:336f` 1.00 (98) | `tpov_007c:21ad` 0.89 (98) | same |  |
| 99 | `tpov_0068:229b` | 15 | `tpov_0065:3386` | `tpov_0065:3386` 1.00 (99) | `tpov_007c:326a` 0.61 (125) | same |  |
| 100 | `tpov_00a3:51cc` | 251 | `tpov_0065:33a7` | `tpov_00ba:546e` 0.88 (6, 83, 104) | `tpov_00bb:6874` 0.80 (83, 84, 85, 96) | changed | breath "death", element 0x60, range 8 |
| 101 | `tpov_0068:22bc` | 104 | `tpov_0065:3406` | - | `tpov_007c:1db6` 0.74 (79) | changed | magic electricity heals 1 hit point per die of the damage roll (DS:BE71); magic fire or cold slows (0x2A, 2d6); all nullified |
| 102 | `tpov_0068:28df` | 4 | `tpov_0065:3449` | - | - | same | empty |
| 103 | `tpov_0068:23b9` | 25 | `tpov_0065:3450` | `tpov_0065:3450` 1.00 (103) | `tpov_007c:1f06` 0.69 (81) | same |  |
| 104 | `tpov_00a3:51cc` | 251 | `tpov_00ba:546e` | `tpov_00ba:546e` 0.88 (6, 83, 104) | `tpov_00bb:6874` 0.80 (83, 84, 85, 96) | same | breath, element 0x21 |
| 105 | `tpov_0068:2404` | 22 | `tpov_0065:349c` | `tpov_0065:349c` 0.86 (105) | `tpov_007c:0244` 0.63 (7) | same |  |
| 106 | `tpov_0068:2448` | 141 | `tpov_0065:34db` | - | - | changed | of the enemies within range 1 without effect 0x6C, the one with the highest attack score (rec 0xCB + 0xCE x (0xD0 x 6 + 0xD4)) saves (type 3) or gets effect 0x6C (CoK: loses its turn) |
| 107 | `tpov_0068:25bb` | 90 | `tpov_0065:34f9` | `tpov_0065:34f9` 0.87 (107) | `tpov_007c:297a` 0.66 (107) | same |  |
| 108 | `tpov_0068:26e0` | 6 | `tpov_0065:3619` | `tpov_0065:386a` 0.91 (118) | `tpov_007c:328d` 0.80 (5, 19, 24, 87, 109) | changed | damage - 2, attack roll - 2 |
| 109 | `tpov_0068:26f1` | 4 | `tpov_0065:363c` | - | - | same | empty in both |
| 110 | `tpov_0068:26f8` | 17 | `tpov_0065:3643` | `tpov_0065:3643` 0.67 (110) | `tpov_007c:2af7` 0.76 (110) | same |  |
| 111 | `tpov_0068:2721` | 20 | `tpov_0065:3692` | `tpov_0065:3692` 0.90 (111) | `tpov_007c:2b2a` 0.80 (111) | same |  |
| 112 | `tpov_0068:2762` | 46 | `tpov_0065:36e1` | `tpov_0065:36e1` 0.92 (112) | `tpov_007c:2b79` 0.68 (112) | same |  |
| 113 | `tpov_0068:27df` | 4 | `tpov_0065:3768` | - | - | same | empty |
| 114 | `tpov_0068:27e6` | 24 | `tpov_0065:376f` | `tpov_0065:376f` 0.83 (114) | - | same |  |
| 115 | `tpov_0068:282d` | 21 | `tpov_0065:37b0` | `tpov_0065:37b0` 0.85 (115) | - | same |  |
| 116 | `tpov_0068:28df` | 4 | `tpov_0065:37e8` | - | - | same | empty in both |
| 117 | `tpov_0068:286b` | 38 | `tpov_0065:37fc` | `tpov_0065:37fc` 0.69 (117) | - | variant | CoK's flag 0x13F & 2 double damage, the turnable (rec 0x31) one destroyed only when that flag is clear |
| 118 | `tpov_0068:28d3` | 5 | `tpov_0065:386a` | `tpov_0065:386a` 1.00 (118) | `tpov_007c:328d` 0.89 (5, 19, 24, 87, 109) | same |  |
| 119 | `tpov_0068:28df` | 4 | `tpov_0065:3876` | - | - | changed | empty (CoK: attack roll - 1) |
| 120 | `tpov_0068:28df` | 4 | `tpov_0065:3888` | - | - | changed | empty (CoK: the item effect, now 121) |
| 121 | `tpov_0068:28e6` | 38 | none | `tpov_0065:3888` 1.00 (120) | `tpov_007c:3294` 1.00 (127) | moved | the item effect: CoK's 120 (item byte 0x3D = effect id) |

**Changed ids:** 2, 4, 6, 9, 13, 32, 34, 40, 42, 43, 44, 46, 48, 51, 56, 58, 59, 60, 61, 65, 66, 67, 68, 70, 74, 75, 76, 78, 80, 81, 82, 83, 84, 87, 90, 92, 100, 101, 106, 108, 119, 120. An effect list copied from a CoK save (survey section 5.1) keeps its ids `[?: whether the import maps them; not read]`.

## 2. Spell routines (DS:C150 + 4 x id)

- **Ids 0..114** (id 0 = the target pick), filled by `tpov_00a3:55a2` on. The fight start (`tpov_004b:00db` / `:00fb`) and the combat unit set id 0 to
  `tpov_00a3:1182` or to the combat unit's pick `tpov_0089:1ff7` (CoK `tpov_0058`: the same two). The spell id is in DS:BE70.
- `n` 19 = a one-line routine: `:0f88` with a message and the row's own effect id (table byte 10; byte 8 = the save rule, 9 = the save type); port it as CoK's of the same
  shape. Its message is what differs.
- "Row" = the bytes of the spell table row (DS:6A80 + 16 x id) that differ from CoK's DS:31B3 row. Byte 13 is the AI's priority, nearly always retuned.
- Verdict *changed*: another spell under the same id. *CoK's routine is empty*: CoK has the name and the row but no code (its levels stop short), so
  the port is new: take PoD's, whose spell ids are the "PoD ids" column.

| Id | Name | DKoK routine | n | CoK at this id | Nearest CoK (ids) | Nearest PoD (PoD ids) | Row | Verdict |
|---|---|---|---|---|---|---|---|---|
| 0 | (pick) | `tpov_00a3:1182` | 99 | `tpov_00ba:127e` | `tpov_00ba:127e` 0.85 (0) | `tpov_00bb:10e6` 0.79 (0) | same | same id |
| 1 | Bless | `tpov_00a3:1d77` | 22 | `tpov_00ba:1efb` | `tpov_00ba:1efb` 0.70 (1, 105) | `tpov_00bb:1d6c` 0.95 (1) | bytes 7 | same id |
| 2 | Barkskin | `tpov_00a3:1daa` | 29 | `tpov_00ba:1f2c` | `tpov_00ba:49ff` 0.81 (97) | `tpov_00bb:55c0` 0.90 (112) | bytes 0, 1, 2, 4, 5, 6, 7, 10, 11, 12, 14 | changed: CoK 'Curse' |
| 3 | Cure Light Wounds | `tpov_00a3:1de3` | 41 | `tpov_00ba:1f57` | `tpov_00ba:1f57` 1.00 (3) | `tpov_00bb:4df8` 0.72 (98) | bytes 13 | same id |
| 4 | Charm Person/Mammal | `tpov_00a3:1e4d` | 98 | `tpov_00ba:1fc2` | `tpov_00ba:20f8` 0.67 (10, 106) | `tpov_00bb:4cde` 0.92 (96) | bytes 0, 1, 2, 4, 8, 10, 12, 13 | changed: CoK 'Cause Light Wounds' |
| 5 | Detect Magic | `tpov_00a3:1f34` | 19 | `tpov_00ba:2004` | - | - | same | same id |
| 6 | Protection From Evil | `tpov_00a3:1f52` | 19 | `tpov_00ba:203e` | - | - | same | same id |
| 7 | Ressurection | `tpov_00a3:1f70` | 46 | `tpov_00ba:203e` | - | `tpov_00bb:51d1` 0.80 (105) | bytes 1, 5, 6, 10, 11, 12, 13 | changed: CoK 'Protection from Good' |
| 8 | Resist Cold | `tpov_00a3:1ff1` | 19 | `tpov_00ba:207d` | - | - | same | same id |
| 9 | Burning Hands | `tpov_00a3:2010` | 27 | `tpov_00ba:20ab` | `tpov_00ba:20ab` 1.00 (9, 107) | `tpov_00bb:1efc` 0.91 (9) | bytes 13 | same id |
| 10 | Charm Person | `tpov_00a3:2044` | 81 | `tpov_00ba:20f8` | `tpov_00ba:20f8` 0.85 (10, 106) | `tpov_00bb:1f4f` 0.84 (10) | bytes 13 | same id |
| 11 | Detect Magic | `tpov_00a3:1f34` | 19 | `tpov_00ba:2004` | - | - | same | same id |
| 12 | Enlarge | `tpov_00a3:2100` | 104 | `tpov_00ba:21d7` | `tpov_00ba:21d7` 0.92 (12) | `tpov_00bb:203f` 0.85 (12) | same | same id |
| 13 | Reduce | `tpov_00a3:2208` | 58 | `tpov_00ba:230c` | `tpov_00ba:230c` 0.93 (13) | `tpov_00bb:219d` 0.93 (13) | same | same id |
| 14 | Friends | `tpov_00a3:2292` | 30 | `tpov_00ba:23ac` | `tpov_00ba:23ac` 0.88 (14) | `tpov_00bb:223d` 0.81 (14) | same | same id |
| 15 | Magic Missile | `tpov_00a3:22cf` | 43 | `tpov_00ba:23f3` | `tpov_00ba:23f3` 1.00 (15) | `tpov_00bb:2284` 0.94 (15) | bytes 13 | same id |
| 16 | Protection From Evil | `tpov_00a3:1f52` | 19 | `tpov_00ba:203e` | - | - | same | same id |
| 17 | Restoration | `tpov_00a3:2326` | 226 | `tpov_00ba:203e` | - | `tpov_00bb:4eb8` 0.75 (102) | bytes 0, 1, 5, 6, 8, 10, 11, 13 | changed: CoK 'Protection From Good' |
| 18 | Read Magic | `tpov_00a3:1f34` | 19 | `tpov_00ba:2004` | - | - | same | same id |
| 19 | Shield | `tpov_00a3:258b` | 19 | `tpov_00ba:2456` | - | - | bytes 13 | same id |
| 20 | Shocking Grasp | `tpov_00a3:25aa` | 37 | `tpov_00ba:2484` | `tpov_00ba:2484` 1.00 (20) | `tpov_00bb:2317` 0.93 (20) | bytes 13 | same id |
| 21 | Sleep | `tpov_00a3:25f1` | 118 | `tpov_00ba:24d8` | `tpov_00ba:24d8` 0.90 (21) | `tpov_00bb:236d` 0.91 (21) | bytes 13 | same id |
| 22 | Find Traps | `tpov_00a3:1f34` | 19 | `tpov_00ba:2004` | - | - | same | same id |
| 23 | Hold Person | `tpov_00a3:271c` | 31 | `tpov_00ba:2616` | `tpov_00ba:2616` 0.88 (23, 49, 94) | `tpov_00bb:24ac` 0.88 (23, 49, 94) | bytes 13 | same id |
| 24 | Resist Fire | `tpov_00a3:2763` | 19 | `tpov_00ba:2679` | - | - | same | same id |
| 25 | Silence, 15' Radius | `tpov_00a3:2781` | 19 | `tpov_00ba:26b2` | - | - | bytes 13 | same id |
| 26 | Slow Poison | `tpov_00a3:279f` | 62 | `tpov_00ba:26eb` | `tpov_00ba:26eb` 0.86 (26) | `tpov_00bb:2581` 0.83 (26) | same | same id |
| 27 | Snake Charm | `tpov_00a3:2839` | 4 | `tpov_00ba:279a` | - | - | same | same id |
| 28 | Spiritual Hammer | `tpov_00a3:283f` | 37 | `tpov_00ba:2877` | `tpov_00ba:2877` 1.00 (28) | `tpov_00bb:270e` 0.95 (28) | same | same id |
| 29 | Detect Invisibility | `tpov_00a3:1f34` | 19 | `tpov_00ba:2004` | - | - | bytes 13 | same id |
| 30 | Invisibility | `tpov_00a3:2882` | 19 | `tpov_00ba:28c7` | - | - | bytes 13 | same id |
| 31 | Knock | `tpov_00a3:28a1` | 25 | `tpov_00ba:2900` | `tpov_00ba:49ff` 1.00 (97) | `tpov_00bb:4e8b` 0.92 (100) | same | same id, routine differs |
| 32 | Mirror Image | `tpov_00a3:28ce` | 35 | `tpov_00ba:293b` | `tpov_00ba:293b` 0.89 (32) | `tpov_00bb:27d2` 0.79 (32) | bytes 13 | same id |
| 33 | Ray of Enfeeblement | `tpov_00a3:2916` | 19 | `tpov_00ba:2999` | - | - | same | same id |
| 34 | Stinking Cloud | `tpov_00a3:2934` | 245 | `tpov_00ba:29de` | - | `tpov_00bb:2860` 0.95 (34, 91, 101) | same | same id |
| 35 | Strength | `tpov_00a3:2bc9` | 124 | `tpov_00ba:2e4e` | `tpov_00ba:2e4e` 0.84 (35) | `tpov_00bb:2b20` 0.83 (35) | same | same id |
| 36 | (none) | `tpov_00a3:2d1b` | 4 | `tpov_00ba:3000` | - | - | bytes 2, 7, 13 | changed: CoK 'Animate Dead' |
| 37 | Cure Blindness | `tpov_00a3:2d20` | 19 | `tpov_00ba:300d` | - | - | bytes 13 | same id |
| 38 | Cause Blindness | `tpov_00a3:2d4e` | 19 | `tpov_00ba:3053` | - | - | bytes 13 | same id |
| 39 | Cure Disease | `tpov_00a3:2d7d` | 9 | `tpov_00ba:3107` | `tpov_00ba:3107` 1.00 (39) | `root:6a2e` 0.82 () | same | same id |
| 40 | Harm | `tpov_00a3:2d8e` | 30 | `tpov_00ba:3124` | - | - | bytes 1, 2, 8, 10, 12, 13 | changed: CoK 'Cause Disease' |
| 41 | Dispel Magic | `tpov_00a3:2e5c` | 245 | `tpov_00ba:320f` | `tpov_00ba:320f` 0.75 (41, 46) | `tpov_00bb:3012` 0.94 (41, 46) | bytes 13 | same id |
| 42 | Prayer | `tpov_00a3:30e2` | 29 | `tpov_00ba:358a` | `tpov_00ba:358a` 0.84 (42) | `tpov_00bb:32c8` 0.73 (42) | bytes 7, 13 | same id |
| 43 | Remove Curse | `tpov_00a3:311b` | 80 | `tpov_00ba:35f5` | `tpov_00ba:35f5` 0.88 (43, 89, 104) | `tpov_00bb:3336` 0.89 (43, 89) | same | same id |
| 44 | Bestow Curse | `tpov_00a3:3204` | 19 | `tpov_00ba:3705` | - | - | same | same id |
| 45 | Blink | `tpov_00a3:3222` | 19 | `tpov_00ba:373e` | - | - | bytes 7, 11, 13 | same id |
| 46 | Dispel Magic | `tpov_00a3:2e5c` | 245 | `tpov_00ba:320f` | `tpov_00ba:320f` 0.75 (41, 46) | `tpov_00bb:3012` 0.94 (41, 46) | bytes 13 | same id |
| 47 | Fireball | `tpov_00a3:3241` | 115 | `tpov_00ba:376c` | `tpov_00ba:376c` 0.89 (47, 64) | `tpov_00bb:34ad` 0.95 (47, 64, 115) | same | same id |
| 48 | Haste | `tpov_00a3:347b` | 14 | `tpov_00ba:3991` | `tpov_00ba:3991` 0.71 (48) | `root:14e6` 0.78 () | bytes 7 | same id |
| 49 | Hold Person | `tpov_00a3:271c` | 31 | `tpov_00ba:2616` | `tpov_00ba:2616` 0.88 (23, 49, 94) | `tpov_00bb:24ac` 0.88 (23, 49, 94) | bytes 13 | same id |
| 50 | Invisibility, 10' Radius | `tpov_00a3:2882` | 19 | `tpov_00ba:28c7` | - | - | bytes 7 | same id |
| 51 | Lightning Bolt | `tpov_00a3:37f8` | 40 | `tpov_00ba:3d04` | `tpov_00ba:3d04` 1.00 (51) | `tpov_00bb:2284` 0.60 (15) | bytes 13 | same id |
| 52 | Protection From Evil, 10' Radius | `tpov_00a3:1f52` | 19 | `tpov_00ba:203e` | - | - | same | same id |
| 53 | Heal | `tpov_00a3:3848` | 121 | `tpov_00ba:203e` | - | `tpov_00bb:2d20` 0.86 (36) | bytes 0, 1, 5, 10, 12, 13 | changed: CoK "Protection From Good, 10' Radius" |
| 54 | Protection From Normal Missiles | `tpov_00a3:1f52` | 19 | `tpov_00ba:203e` | - | - | bytes 13 | same id |
| 55 | Slow | `tpov_00a3:396e` | 15 | `tpov_00ba:3d5e` | `tpov_00ba:3d5e` 0.78 (55) | `tpov_00bb:3aa1` 0.78 (55) | bytes 13 | same id |
| 56 | Death Spell | `tpov_00a3:398d` | 103 | `tpov_00ba:3d8c` | - | `tpov_00bb:5382` 0.85 (110) | bytes 0, 1, 3, 7, 11, 12, 13, 14 | changed: CoK 'Restoration' |
| 57 | (none) | `tpov_00a3:3aa1` | 26 | `tpov_00ba:3d9b` | `tpov_00ba:3d9b` 0.86 (57) | `tpov_00bb:3b7b` 0.79 (57) | bytes 13 | same id |
| 58 | Cure Serious Wounds | `tpov_00a3:3ad3` | 42 | `tpov_00ba:3ddc` | `tpov_00ba:3ddc` 1.00 (58) | `tpov_00bb:3bbc` 0.75 (58) | bytes 13 | same id |
| 59 | (none) | `tpov_00a3:3b3e` | 52 | `tpov_00ba:3e53` | `tpov_00ba:3e53` 0.93 (59) | `tpov_00bb:3c06` 0.93 (59) | bytes 13 | same id |
| 60 | Disentegrate | `tpov_00a3:3bb9` | 38 | `tpov_00ba:3ed8` | - | `tpov_00bb:57b2` 0.81 (114) | bytes 0, 2, 3, 8, 12, 13 | changed: CoK had no name |
| 61 | (none) | `tpov_00a3:3c1b` | 19 | `tpov_00ba:3f2c` | - | - | bytes 13 | same id |
| 62 | (none) | `tpov_00a3:3c39` | 28 | `tpov_00ba:3f63` | `tpov_00ba:3f63` 0.87 (62) | `tpov_00bb:4e3d` 0.87 (99) | bytes 13 | same id |
| 63 | Globe Of Invulnerability | `tpov_00a3:3c77` | 19 | `tpov_00ba:3fbd` | - | - | bytes 0, 5, 6, 7, 10, 12, 13 | changed: CoK had no name |
| 64 | (none) | `tpov_00a3:3241` | 115 | `tpov_00ba:376c` | `tpov_00ba:376c` 0.89 (47, 64) | `tpov_00bb:34ad` 0.95 (47, 64, 115) | bytes 13 | same id |
| 65 | (none) | `tpov_00a3:3c96` | 32 | `tpov_00ba:3feb` | `tpov_00ba:3feb` 1.00 (65) | `tpov_00bb:3def` 0.95 (65) | same | same id |
| 66 | Stone to Flesh | `tpov_00a3:3cd1` | 154 | `tpov_00ba:4026` | - | `tpov_00bb:560d` 0.92 (113) | bytes 0, 1, 3, 7, 11, 12, 13, 14 | changed: CoK 'Cause Serious Wounds' |
| 67 | Neutralize Poison | `tpov_00a3:3e59` | 87 | `tpov_00ba:4098` | `tpov_00ba:4098` 0.87 (67) | `tpov_00bb:3e7d` 0.87 (67, 107) | same | same id |
| 68 | Poison | `tpov_00a3:3f3b` | 50 | `tpov_00ba:418e` | `tpov_00ba:418e` 0.98 (68) | `tpov_00bb:3f73` 0.92 (68) | bytes 13 | same id |
| 69 | Protection Evil, 10' Radius | `tpov_00a3:1f52` | 19 | `tpov_00ba:203e` | - | - | same | same id |
| 70 | Sticks to Snakes | `tpov_00a3:3faf` | 61 | `tpov_00ba:4214` | `tpov_00ba:4214` 0.94 (70) | `tpov_00bb:3ffa` 0.83 (70) | bytes 13 | same id |
| 71 | Cure Critical Wounds | `tpov_00a3:4037` | 43 | `tpov_00ba:42a7` | `tpov_00ba:1f57` 0.86 (3) | `tpov_00bb:40a2` 0.71 (71) | bytes 13 | same id, CoK's routine is empty |
| 72 | Flesh to Stone | `tpov_00a3:40a6` | 38 | `tpov_00ba:42b1` | - | `tpov_00bb:57b2` 0.83 (114) | bytes 0, 1, 2, 3, 12, 13 | changed: CoK 'Cause Critical Wounds' |
| 73 | Dispel Evil | `tpov_00a3:4109` | 46 | `tpov_00ba:42b6` | `tpov_00ba:49ff` 0.68 (97) | `tpov_00bb:412a` 0.88 (73) | bytes 10 | same id, CoK's routine is empty |
| 74 | Flame Strike | `tpov_00a3:4160` | 29 | `tpov_00ba:42bb` | `tpov_00ba:20ab` 0.93 (9, 107) | `tpov_00bb:418b` 0.95 (74) | bytes 13 | same id, CoK's routine is empty |
| 75 | Raise Dead | `tpov_00a3:4196` | 60 | `tpov_00ba:42c0` | - | `tpov_00bb:41d1` 0.83 (75) | same | same id, CoK's routine is empty |
| 76 | Slay Living | `tpov_00a3:4248` | 70 | `tpov_00ba:42ca` | `tpov_00ba:230c` 0.62 (13) | `tpov_00bb:429b` 0.86 (76) | bytes 13 | same id, CoK's routine is empty |
| 77 | Detect Magic | `tpov_00a3:1f34` | 19 | `tpov_00ba:2004` | - | - | bytes 13 | same id |
| 78 | Entangle | `tpov_00a3:42f1` | 67 | `tpov_00ba:42d4` | `tpov_00ba:4382` 0.74 (82) | `tpov_00bb:4365` 0.89 (78) | bytes 13 | same id, CoK's routine is empty |
| 79 | Faerie Fire | `tpov_00a3:4391` | 11 | `tpov_00ba:42de` | `root:28ef` 0.74 () | `root:14e6` 0.90 () | same | same id, CoK's routine is empty |
| 80 | Invisibility to Animals | `tpov_00a3:43a2` | 19 | `tpov_00ba:42e3` | - | - | bytes 13 | same id, CoK's routine is empty |
| 81 | Charm Monsters | `tpov_00a3:43c0` | 54 | `tpov_00ba:42f3` | `tpov_00ba:42f3` 0.89 (81) | `tpov_00bb:448f` 0.93 (81) | same | same id |
| 82 | Confusion | `tpov_00a3:4439` | 74 | `tpov_00ba:4382` | `tpov_00ba:4382` 0.88 (82) | `tpov_00bb:451e` 0.92 (82) | bytes 13 | same id |
| 83 | Dimension Door | `tpov_00a3:44e6` | 52 | `tpov_00ba:4446` | `tpov_00ba:4446` 0.93 (83) | `tpov_00bb:45ec` 0.93 (83) | same | same id |
| 84 | Fear | `tpov_00a3:4566` | 117 | `tpov_00ba:44ed` | `tpov_00ba:44ed` 0.86 (84) | `tpov_00bb:4693` 0.87 (84) | bytes 13 | same id |
| 85 | Fire Shield | `tpov_00a3:468f` | 165 | `tpov_00ba:464d` | `tpov_00ba:464d` 0.74 (85) | `tpov_00bb:47df` 0.99 (85) | bytes 13 | same id |
| 86 | Fumble | `tpov_00a3:47fa` | 122 | `tpov_00ba:4801` | `tpov_00ba:4801` 0.92 (86) | `tpov_00bb:495e` 0.91 (86) | bytes 13 | same id |
| 87 | Ice Storm | `tpov_00a3:48ef` | 29 | `tpov_00ba:4914` | `tpov_00ba:4914` 0.97 (87) | `tpov_00bb:4a71` 0.95 (87) | bytes 13 | same id |
| 88 | Minor Globe Of Invulnerability | `tpov_00a3:4925` | 19 | `tpov_00ba:4957` | - | - | bytes 13 | same id |
| 89 | Remove Curse | `tpov_00a3:311b` | 80 | `tpov_00ba:35f5` | `tpov_00ba:35f5` 0.88 (43, 89, 104) | `tpov_00bb:3336` 0.89 (43, 89) | same | same id |
| 90 | Iron Skin | `tpov_00a3:4943` | 19 | `tpov_00ba:3000` | - | - | bytes 0, 2, 5, 6, 7, 10, 13 | changed: CoK 'Animate Dead' |
| 91 | Cloud Kill | `tpov_00a3:2934` | 245 | `tpov_00ba:4984` | - | `tpov_00bb:2860` 0.95 (34, 91, 101) | bytes 13 | same id, CoK's routine is empty |
| 92 | Cone of Cold | `tpov_00a3:4962` | 70 | `tpov_00ba:498e` | `tpov_00ba:23f3` 0.67 (15) | `tpov_00bb:4b22` 0.94 (92) | bytes 13 | same id, CoK's routine is empty |
| 93 | Feeblemind | `tpov_00a3:4a04` | 71 | `tpov_00ba:4998` | - | `tpov_00bb:4bce` 0.79 (93) | bytes 13 | same id, CoK's routine is empty |
| 94 | Hold Monsters | `tpov_00a3:271c` | 31 | `tpov_00ba:2616` | `tpov_00ba:2616` 0.88 (23, 49, 94) | `tpov_00bb:24ac` 0.88 (23, 49, 94) | bytes 13 | same id |
| 95 | (none) | `tpov_00a3:4aaa` | 25 | `tpov_00ba:49a3` | `tpov_00ba:49a3` 1.00 (95) | `tpov_00bb:4e8b` 0.92 (100) | bytes 13 | same id |
| 96 | (none) | `tpov_00a3:4ad7` | 49 | `tpov_00ba:49d1` | - | `tpov_00bb:3d5e` 0.87 (63) | bytes 13 | same id, routine differs |
| 97 | (none) | `tpov_00a3:4b50` | 25 | `tpov_00ba:49ff` | `tpov_00ba:49ff` 1.00 (97) | `tpov_00bb:4e8b` 0.92 (100) | bytes 4, 13 | same id |
| 98 | Fire Touch | `tpov_00a3:4b7d` | 19 | `tpov_00ba:4a2c` | - | - | bytes 0, 1, 2, 5, 6, 7, 8, 10, 11, 12, 13, 14 | changed: CoK had no name |
| 99 | (none) | `tpov_00a3:4b9b` | 28 | `tpov_00ba:4a40` | `tpov_00ba:4a40` 0.87 (99) | `tpov_00bb:4e3d` 0.87 (99) | bytes 13 | same id |
| 100 | Bestow Curse | `tpov_00a3:3204` | 19 | `tpov_00ba:3705` | - | - | bytes 13 | same id |
| 101 | Protection From Evil 10' Radius | `tpov_00a3:1f52` | 19 | `tpov_00ba:203e` | - | - | same | same id |
| 102 | Silence 15' radius | `tpov_00a3:2781` | 19 | `tpov_00ba:26b2` | - | - | bytes 13 | same id |
| 103 | Detect Magic | `tpov_00a3:1f34` | 19 | `tpov_00ba:2004` | - | - | bytes 13 | same id |
| 104 | Remove Curse | `tpov_00a3:311b` | 80 | `tpov_00ba:35f5` | `tpov_00ba:35f5` 0.88 (43, 89, 104) | `tpov_00bb:3336` 0.89 (43, 89) | same | same id |
| 105 | Bless | `tpov_00a3:1d77` | 22 | `tpov_00ba:1efb` | `tpov_00ba:1efb` 0.70 (1, 105) | `tpov_00bb:1d6c` 0.95 (1) | bytes 7 | same id |
| 106 | Charm Person | `tpov_00a3:2044` | 81 | `tpov_00ba:20f8` | `tpov_00ba:20f8` 0.85 (10, 106) | `tpov_00bb:1f4f` 0.84 (10) | bytes 13 | same id |
| 107 | Burning Hands | `tpov_00a3:2010` | 27 | `tpov_00ba:20ab` | `tpov_00ba:20ab` 1.00 (9, 107) | `tpov_00bb:1efc` 0.91 (9) | bytes 7, 13 | same id |
| 108 | Delay Blast Fireball | `tpov_00a3:3241` | 115 | none | `tpov_00ba:376c` 0.89 (47, 64) | `tpov_00bb:34ad` 0.95 (47, 64, 115) | new | new |
| 109 | Mass Invisibility | `tpov_00a3:2882` | 19 | none | - | - | new | new |
| 110 | Power Word Stun | `tpov_00a3:4bd9` | 77 | none | - | `tpov_00bb:58e3` 0.83 (117) | new | new |
| 111 | Mass Charm | `tpov_00a3:4c8a` | 136 | none | `tpov_00ba:20f8` 0.60 (10, 106) | `tpov_00bb:5a2d` 0.88 (120) | new | new |
| 112 | Mind Blank | `tpov_00a3:1f52` | 19 | none | - | - | new | new |
| 113 | Otto's Irresitable Dance | `tpov_00a3:4dd8` | 75 | none | - | `tpov_00bb:5bc7` 0.84 (121) | new | new |
| 114 | Power Word Blind | `tpov_00a3:4e81` | 108 | none | - | `tpov_00bb:5c8b` 0.93 (123) | new | new |

**Changed or new ids:** 2, 4, 7, 17, 31, 36, 40, 53, 56, 60, 63, 66, 71, 72, 73, 74, 75, 76, 78, 79, 80, 90, 91, 92, 93, 96, 98, 108, 109, 110, 111, 112, 113, 114.

## 3. Rules tables (`dkk-1.10`)

Every address is the immediate of the instruction named, read in v1.10's GAME.OVR (252,469 bytes) by
`DkkProgram.Readers` and `DkkFightTables`; "rows" gives how the reader indexes. CoK = v1.2. Decoded, written and
encoded back to the program's bytes by `DkkProgramImport` / `PorRulesProfiles.Dkk110` (test `DkkProgramTests`).

| Table | DS (CoK) | Rows | Reader | Against CoK |
|---|---|---|---|---|
| Spells | 6A80 (31B3) | 16 x id, 1..114: 0 class, 1 level, 8 save rule, 9 save type, 10 effect id, 13 AI priority | `tpov_0057:0768` | section 2 |
| Spell names | 5825 (2077) | 41 x id | `tpov_00a3:0509` | 114 for 107 |
| Item words | 37EA (1390) | 21 x word, 1..125 | `tpov_00cf:0659` | |
| Experience | 7638 (3C65) | 0xCC x row + 4 x level, levels 2..18, -1 past the cap | `tpov_0061:44c9`; row by `tpov_00cf:382c` | an 11th row, the paladin (10); equal up to CoK's caps, then to 14 (thief 18) |
| Slot gains | 7673 (3C8E) | 0xCC x row + 8 x level + spell level 1..8 | `tpov_00e5:00c5`, `:02b7`, `:04c6` | the rows' tails; row 6 the ranger (columns 1..4 druid, 5..8 mage, from level 8), row 10 the paladin (clerical 1..4, from level 9), knights from level 6 |
| THAC0 | 71F2 (3882) | 19 x class + level 0..18 | `tpov_00e5:0545` | |
| Saves | 7F0F (4056) | 0x5A x class + 5 x level + save, levels 1..18 | `tpov_00e5:09c7`, `:0a09` | survey-dkk.md's 7ED3 is wrong |
| Item class bits | 728A (38EA) | class 0..7: 02 20 08 40 80 01 04 10 | `tpov_00e5:0638` | equal |
| Hall class bits | 7293 (38F2) | class | `tpov_0061:4453` | equal |
| Constitution / dice level cap | 72A4 (3903) | class | `tpov_0092:35e8` | equal |
| Thief base | 72AB (3908) | 8 x level + skill 1..8, levels 1..18 | `tpov_00e5:0b90` | |
| Thief race | 7343 (3970) | 8 x race + skill | `tpov_00e5:0b76` | equal, with CoK's row mismatch (original-bugs.md) |
| Thief Dexterity | 734E (397B) | 5 x Dexterity + skill 1..5 | `tpov_00e5:0bca` | equal; two mistyped entries mended in play (`original-bugs.md`) |
| Ability limits | 73B3 (39E0) | 16 x race | `tpov_0061:173d` | race 1's byte 8 is 6, was 3 |
| Race / class list | 7423 (3A50) | 15 x race: count, ids | `tpov_0061:09cf` | class 3, the paladin, added to races 0, 3 and 6 |
| Start ages | 748C (3AB9) | 32 x race + 4 x class: word, dice, sides | `tpov_0061:13b8`, `:1445` | equal |
| Age steps | 756C (3B99) | 10 x race, words | `tpov_0061:164f` | equal |
| Class minimums | 75B2 (3BDF) | 6 x class, 17 classes | `tpov_0061:17f9` | 0 became 6 in most cells; paladin 12 9 13 6 9 17 |
| Alignment sets | 7618 (3C45) | class 0..13, bit a = alignment a allowed | `tpov_0061:11f5` | 3F 3F 3F 01 15 3F 2E 01 3F 3F 15 3F 2E 3F; the thief gains bit 5 (0E became 2E) |
| Constitution bonus | 7626 (3C53) | Constitution (from 3; 0..2 lie in the table before) | `tpov_0092:3123` | equal from 3 up |
| Knight minimums | 05A4, 05AA (0B7E, 0B84) | 6 abilities, for the Sword and the Rose | `tpov_0061:503e`, `:519e` | equal |
| Hit dice | 0656 count, 065E sides (0B6E, 0B76) | class | `tpov_0092:3221`, `:3232` | equal |
| Race level limits | 82D4 (none) | 8 x race + class; a level rises only below it | `tpov_0061:4484`, `tpov_00cf:3965` | new, below |
| Cleric's known spells | 81D9 (4230) | 10 x spell level + 1..10, 0 ends; levels 1..7 (paladin 1..4) | `tpov_00e5:013c`, `:0219`, `:0324` | 7 levels for 4 |
| Mage's learn lists | 8189 (4208) | 0x50 x robe row (2 white, 3 red and black) + 10 x spell level 1..8 + 1..10 | `tpov_00a3:0c94` | 8 levels for 4 |
| Turning | 05A5 (0444) | 11 x row 1..13 + column 0..10 | `tpov_0089:12a0` | PoD's shape, below |
| AI steps | 0312 (0396) | 5 x row + attempt | `tpov_004e:06fc`, `:0b0d` | equal from row 1 |
| Directions | 4412, 441B (1ED6) | dx, dy | `tpov_0051:0375`, `:038a` | equal |
| Terrain | 4420 (1EE4) | 4 x terrain, 68 entries | `tpov_004b:12b1` | 4 more entries, other tiles and costs; the file carries 70 (as CoK's 66: icon size 0's row) |
| Icon cells | 4530 (1FE4) | 8 x size | `tpov_0102:0028` | equal from size 1 |
| Placement | 0336, 0346, 0356, 035A, 0362, 036A (03BA ...) | ring direction, ring start, arena direction, start x, start y, row bands | `tpov_0051:1746`, `:1492`, `:121e`, `:150d`, `:153f`, `:19e5` | equal |
| Feature steps, wild classes | 03A6, 03AE (042A, 0432) | | `tpov_0051:022a` (y half), `:0979` | equal |

**No random item table and no scroll lists of a maker:** treasure and shops take ready templates from `ITEM0` (17 bytes
each), so CoK's `tpov_00b3:1039` and its DS:0B88 / 423A have no pair, and `rules/randomItems.json` is not written.

### Race level limits (DS:82D4)

| Race | Cleric | Druid | Fighter | Paladin | Ranger | Mage | Thief | Knight |
|---|---|---|---|---|---|---|---|---|
| 0 | 14 | 0 | 10 | 12 | 14 | 14 | 0 | 0 |
| 1 | 14 | 0 | 14 | 0 | 14 | 14 | 18 | 0 |
| 2 | 14 | 0 | 9 | 0 | 11 | 10 | 18 | 10 |
| 3 | 10 | 0 | 14 | 8 | 0 | 0 | 8 | 0 |
| 4 | 10 | 0 | 14 | 0 | 8 | 0 | 10 | 0 |
| 5 | 12 | 0 | 5 | 0 | 5 | 0 | 18 | 0 |
| 6 | 14 | 0 | 14 | 14 | 14 | 14 | 18 | 14 |

### Turning (DS:05A5)

`tpov_0089:119b`: the column is the greater of the cleric level (record 0x45) and the paladin level (0x48) less 2, 2 more
for deity (0x23) 2; above 8 it becomes 9 (below 14) or 10; then the script byte $4CFF comes off (0 when it is larger). One
d20 for the whole turning; the first target's cell gives the count, 1d12, or 1d6 + 6 when it is negative. A target (row =
record 0x31) turns when the roll is at least the cell's size without its sign; a cell of 0 or less destroys it.

| Row | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | 99 | 10 | 7 | 4 | 1 | 1 | 0 | 0 | -1 | -1 | -1 |
| 2 | 99 | 13 | 10 | 7 | 1 | 1 | 0 | 0 | 0 | -1 | -1 |
| 3 | 99 | 16 | 13 | 10 | 4 | 1 | 1 | 0 | 0 | 0 | -1 |
| 4 | 99 | 19 | 16 | 13 | 7 | 4 | 1 | 1 | 0 | 0 | -1 |
| 5 | 99 | 20 | 19 | 16 | 10 | 7 | 4 | 1 | 1 | 0 | 0 |
| 6 | 99 | 99 | 20 | 19 | 13 | 10 | 7 | 4 | 1 | 1 | 0 |
| 7 | 99 | 99 | 99 | 20 | 16 | 13 | 10 | 7 | 4 | 1 | 0 |
| 8 | 99 | 99 | 99 | 99 | 20 | 16 | 13 | 10 | 7 | 4 | 1 |
| 9 | 99 | 99 | 99 | 99 | 99 | 20 | 16 | 13 | 10 | 7 | 1 |
| 10 | 99 | 99 | 99 | 99 | 99 | 99 | 20 | 16 | 13 | 10 | 4 |
| 11 | 99 | 99 | 99 | 99 | 99 | 99 | 99 | 20 | 16 | 13 | 10 |
| 12 | 99 | 99 | 99 | 99 | 99 | 99 | 99 | 99 | 19 | 16 | 10 |
| 13 | 99 | 99 | 99 | 99 | 99 | 99 | 99 | 99 | 20 | 19 | 13 |

### Shop stock lists (ECL 0x3C, `tpov_002f:291a`)

List 1..8 (any other number is list 1): first index DS:[7 + n], count DS:[0F + n], template ids DS:[17 + i].

| List | First | Count | `ITEM0` template ids |
|---|---|---|---|
| 1 | 1 | 15 | 1 4 9 14 17 22 24 26 28 31 32 34 36 38 41 |
| 2 | 16 | 7 | 1 24 26 28 31 32 34 |
| 3 | 23 | 6 | 9 17 36 38 44 48 |
| 4 | 29 | 2 | 3 29 |
| 5 | 31 | 3 | 57 58 61 |
| 6 | 34 | 3 | 54 55 64 |
| 7 | 37 | 3 | 60 63 73 |
| 8 | 40 | 30 | 3 7 13 20 21 35 52 53 54 55 56 57 58 59 60 61 62 63 64 65 66 67 68 69 70 71 72 73 74 75 |

Item types the kit names (item byte 2E): 1E goes to the ammunition pointer at record AD and 0C to the next one (the
recalculation, `tpov_00cf:0e46`), the arrows and bolts; 27 and 28 are the scrolls (`tpov_00a3:547c`).

## 4. Texts

Most messages CoK keeps between its routines are string tables in DKoK's data segment (DS:0868..438E, slots of 11 bytes
and multiples of 10 + 1); credits, the effect display's labels, the character page and a few fight lines stay in
GAME.OVR. `DkkTextCatalog` gives them CoK's keys, matched by wording and read. Tables: classes 08AD x 27, races 0A93 x 16,
alignments 0B13 x 17, deities 0BAC x 12, robes 0C0C x 7, genders 0C28 x 7, coins 0C36 x 11, statuses 0C83 x 13, spell level
headings 3770 x 11 (0 the knight's), effect names 458F x 38 by effect id (only Bless's 45B5 has a reader found: `tpov_00a3:1d98`).

Of the keys both programs have, 19 read otherwise than Champions' (`DkkProgramTests`, `Reworded`), all as the program has
them. The coins have no trailing space here; the Client puts one in.

Left out of the catalogue, so the Client's own words show:
- cut off at the slot's end in the program: 1412, 14E4, 1AA6, 2A3B, 2E0D, 2E2C; misspelt where the Client has it right:
  1718, 2E6B.
- stored without a space the Client's joining needs, or only inside a whole menu line (32C7, 3453, 34AF).
- no such string: the encounter menu's words, CoK's temple prices, NPC share lines, picture and animation switches, CoK's
  own monster effects.

The debug word is DS:3B47 "Helm", copied to DS:DB8E at start-up; A `tpov_0054:0257` and Alt-X `tpov_0089:3efb` read it, the
start menu has no J. DS:837F holds a word that nothing reads (not play).

## 5. For the other lanes

- Core's `KrynnTables.Dkk` (lane Q) names the same tables; where both name an address they
  agree. `DkkRecalcRules.SegmentOf(content)` gives the segment it indexes, from a folder or a module.
- `FightKit.DkkTurnUndead` and `DkkExperienceRows` carry DKoK's bytes with `DkkTurnUndeadStride` (11) and
  `DkkExperienceStride` (0xCC); `CokTurnUndead` and `CokExperienceRows` stay null on a DKoK kit, whose turning through CoK's
  routine would throw.
- `DkkShopStock.Of(content, list)` answers ECL 0x3C.
