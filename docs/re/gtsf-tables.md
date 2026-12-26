# Gateway to the Savage Frontier (DOS v1.2): program tables

The tables of `GAME.EXE` (EXEPACK) and `GAME.OVR` (347,622 bytes), found by pairing each routine with its partner in
Curse of the Azure Bonds v1.3 and reading the DS address the instruction uses. No fixed shift was assumed: the distance
to Curse's address changes from table to table. DS:xxxx = unpacked image 0x4C70 + xxxx (data segment paragraph 0x04C7).
"Reader" is a routine address (`unit:offset`); the instruction there carries the DS address as its operand.

## 1. Rules tables

| Table | Curse DS | Gateway DS | Reader | Values against Curse |
|---|---|---|---|---|
| Spells (100 x 16) | 37DC | 435E | `tpov_00ac:02da` | 6 bytes, listed below |
| Spell names (string[40]) | 27BF | 3341 | `tpov_00ac:11e4` | equal |
| AI steps | 02B8 | 0390 | `tpov_0061:081a` | rows 1-6 equal; row 0 differs, not read |
| Random items | 082E | 1056 | `tpov_00cb:1ab3` | word 0 differs (index 0, `[?]` not read) |
| Turn undead | 0369 | 0441 | `tpov_0097:1578` | equal |
| Item words (string[20]) | 1042 | 1B51 | `tpov_00fe:0752` | 179 bytes: new and renamed words |
| Experience (0x63 a class) | 4293 | 4E34 | `tpov_00b6:5439` | equal but one unread byte (offset 7) |
| Experience above level 12 | none | 4B1C | `tpov_010f:153e` | Gateway only, 7 longints, classes 0-6 |
| Training limits | none | 1498 | `tpov_010f:1594` | Gateway only, see section 2 |
| Race limits | 3F88 | 4B28 | `tpov_00b6:1a5e` | row 0 differs (under the longints of 4B1C) |
| Classes by race | 3FFA | 4B9A | `tpov_00b6:0e0e` | equal |
| Class minimums | 4174 | 4D14 | `tpov_00b6:1b1d` | equal |
| Alignments by class | 41DA | 4D7A | `tpov_00b6:134e` | equal |
| THAC0 (13 a class) | 3E3A | 49BC | `tpov_010f:0402` | equal |
| Class usability bits | 3EA2 | 4A24 | `tpov_010f:0509` | equal |
| Class table (hit dice cap) | 3EBB | 4A3E | `tpov_00b6:38c5` | equal |
| Thief skills by level | 3EC0 | 4A43 | `tpov_010f:0c75` | equal |
| Thief skills by race | 3F20 | 4AA3 | `tpov_010f:0c54` | equal |
| Thief skills by Dexterity | 3F33 | 4AB6 | `tpov_010f:0d07` | equal |
| Saves (0x3C a class) | 45BE | 515F | `tpov_010f:08dd` | last byte (class 7, level 12): 0 to 5 |
| Slot gains, cleric | 42BC | 4E5D | `tpov_010f:00c7` | equal |
| Slot gains, paladin | 43E5 | 4F86 | `tpov_010f:0192` | equal |
| Slot gains, ranger | 4448 | 4FE9 | `tpov_010f:024d` | equal |
| Slot gains, magic-user | 44AB | 504C | `tpov_010f:0323` | equal |
| Mage slot rows (item handler) | 44AB | 504C | `tpov_00c0:1a02` | equal |

Spell bytes that differ (byte of the 16-byte entry, Curse to Gateway): spell 35 byte 11, 0 to 2; 42 byte 6, 0 to 3; 45 byte 7,
0 to 1, and byte 11, 1 to 2; 50 byte 2, 0 to 1, and byte 6, 9 to 14.

Tables only the character rules read (creation, training, transfers):

| Table | Curse DS | Gateway DS | Reader | Values against Curse |
|---|---|---|---|---|
| Hillsfar's classes | 051A | 0D08 | `tpov_00b0:2982` | equal |
| Hit dice, count and sides | 081A / 0822 | 1032 / 103A | `tpov_00b6:4e3e` / `:4e64` | equal |
| Coin values | 0CA4 | 17B0 | `tpov_00b6:4f50` | equal |
| Class bits (training) | 3EAA | 4A2C | `tpov_00b6:4e0e` | equal |
| Icon colours | 3EC2 | 4A45 | `tpov_00b0:08e0` | equal |
| Starting age (race x 28 + class x 4) | 404E | 4BEE | `tpov_00b6:14ea` | race 4, class 4: 0, 0, 0 to 26, 3, 8 (base, then the dice) |
| Age steps | 4124 | 4CC4 | `tpov_00b6:196f` | equal |
| Constitution bonuses | 4281 | 4E21 | `tpov_00b6:4a04` | equal; Curse's run on into its experience table, Gateway's do not |
| Starting gold | 45B3 | 5154 | `tpov_00b6:237d` | equal |

`GtsfProgram.CharacterTables` lists these as runs, and `CotabProgram.FromGateway` (character rules) lays them at Curse's
addresses, so the rules code reads either game without a change.

## 2. Training limits DS:1498 and experience above level 12

- DS:1498, seven bytes for classes 0-6: 6, 6, 8, 8, 7, 6, 8. `tpov_010f:1580` returns whether a level is at or above the class's
  byte. Its caller, the training hall in `tpov_00b6`, does not train that class then, whatever its experience. Next it tests the
  race limits in code, by class, level, Strength (record 0x11) and Intelligence (0x13), for races 1-5. The module has the table
  as `trainingLimits` in `rules/levelStats.json`.
- `tpov_010f:14e9(class, level)`: up to level 12 the experience table; 13 to 40 the level 12 cell plus (level - 12) x the longint
  at DS:4B1C + 4 x class; from 41 the largest longint. The hall itself reads the experience table directly.

## 3. Combat map

| Table | Curse DS | Gateway DS | Reader |
|---|---|---|---|
| Directions x / y | 2696 / 269F | 319C / 31A6 | `tpov_0064:0395` / `:03aa` |
| Terrain (66 x 4) | 26A4 | 31AC | `tpov_005e:1004`, `tpov_012a:0478`, `:04f5`, `tpov_0064:01c1` |
| Icon cells | 27A4 | 32AC | `tpov_012f:00bd` / `:00dd` |
| Ring direction | 02DC | 03B4 | `tpov_0064:1774` |
| Ring start | 02EC | 03C4 | `tpov_0064:14c0` |
| Arena direction | 02FC | 03D4 | `tpov_0064:11f1` |
| Start x / y | 0300 / 0308 | 03D8 / 03E0 | `tpov_0064:153b` / `:156d` |
| Row bands | 0310 | 03E8 | `tpov_0064:1a50` |
| Feature steps | 034C | 0424 | `tpov_0064:0223` / `:023a` (bases 0423, 0427) |
| Wilderness classes | 0354 | 042C | `tpov_0064:09cf` |

The y directions start 10 bytes after the x directions (Curse 9): there is a pad byte between them. All values equal
Curse's except terrain entry 0, bytes 0-2 (1, 0, 255 to 0, 255, 0).

## 4. View and names

- Wall piece layout DS:1500 (Curse 0ADA; `tpov_0123:06c8`), sky DS:14B0 (Curse 0A8A; `tpov_011b:0111`): equal.
- Explore command lines: DS:0487 + 41 x k, k = 1-5 (`tpov_00a3:0905`); 1 with the area map, 2 without, 3 only the
  exit, 4 and 5 variants while DS:A1CE is set.
- Names, equal to Curse's: classes 17C4 (27 bytes each), races 19AA (10), alignments 19FA (17), genders 1A94 (7),
  coins 1AA2 (11), status 1AF0 (13; 9 entries), temple 018D (41), spell level headings 109F (41), icon menu 0F3B (41).
- Start menu: DS:0D18 + 42 x i (`tpov_00b6:0523`), 14 entries in Gateway's own order (Curse 12).
- State words DS:1297 + 15 x k, k = 1-31, with effect ids at DS:1477 + k (`tpov_00fe:0d7b`): Gateway only.
- No overland marker tables were found.

## 5. ITEMS.1

A 2-byte header, then 128 records of 24 bytes (not 192 of 16; the file length allows both). The program indexes
type x 0x18 + DS:6BA8 (Curse type x 16 + 5D10); the loader is `tpov_0067:01c8`. Bytes 0-15 are Curse's fields.

| Type | Byte | Curse | Gateway |
|---|---|---|---|
| 9 | 15 | 0 | 5 |
| 28, 73 | 15 | 0 | 0x0A |
| 67 | 6 | 0 | 0x80 |
| 88 | 13 | 0 | 8 |
| 89 | 5 | 0 | 2 |
| 89 | 7 | 0 | 128 |
| 89 | 8 | 128 | 0 |
| 89 | 12 | 0 | 20 |
| 89 | 14 | 4 | 26 |

No reader of byte 15 or of the 8 further bytes was found in the decompiled text: meaning `[?]`.

## 6. Texts

`GtsfTextCatalog` (its overlay part written by `tools/scripts/gtsf_text_catalog.py`) holds offsets only:

- 495 of Curse's 549 overlay keys, its name tables, and two strings Curse has in `START.EXE`. 31 of these were settled by
  hand (other wording, or a string found several times); the others have Curse's bytes in the partner routine or once in the overlay.
- Without a string in Gateway: Curse's credits, free training, the sources to add from, the picture and animation switches.
- Curse's whole menu lines (shop, temple, treasure, the fight's menus) are single words in Gateway, put together by the code.
  They have keys by place, as every other string the overlay code references: `Gtsf.<unit>.<code offset>`, 365 of them.
  File names, the debug menu, the map editor and the opcode names are left out.
- Start menu: Curse's keys `PartyMsg.MenuEntry0` to `11` keep their meaning, whatever Gateway's order; `Gtsf.MenuEntryIcon` and
  `Gtsf.MenuEntryDevice` are Gateway's two more. State words: `Gtsf.State1` to `31`. Whole lines in the data segment:
  `Gtsf.DS.<offset>` (camp 0bee, magic 0c17, alter 0c40, order 0c6a and 0c93, difficulty 0cbc, yes / no 14a8).
- Page prompt: GAME.OVR 0x51D52.

## 7. v1.00

GAME.OVR 346,335 bytes; unpacked GAME.EXE image 41,136 bytes with DS:xxxx = 0x4C50 + xxxx. The data segment is v1.2's byte for byte but for DS:0B70 to 0B98
(a line of the map editor) and two bytes at DS:541C and :541E. The overlay lines up with v1.2's in 51 runs (shift 0 to -1287); `GtsfRelease` lays both files
out as v1.2's and leaves what lies between the runs zero. All readers and all texts but three agree there; about 15,500 bytes inside the runs differ (mostly addresses that
moved) and some 6,000 lie outside them. For the separate review of the original overlay units and the live comparisons see
[the DOS verification](gtsf-verification.md). Of the texts it lacks
`Gtsf.006a.3791` (effect 0xA1), `Gtsf.0168.0ae4` (a colon, not used) and `Gtsf.00d3.3af3` (no fireball under water; its own line of the same words is used).
The bridge at Loudwater (GSF-B2) counts the fighters below zero as well as the captains: script patch `gtsf-loudwater-bridge-v100`. Tests: `GtsfReleaseTests`.
