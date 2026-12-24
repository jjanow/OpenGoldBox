# DQK v1.1 program tables (step 6 G3)

The Dark Queen of Krynn v1.1: DQK.EXE, 449,664 bytes; "DS:NNNN" is an offset in its data segment (file 0x63A20), "0x62BC3" a
file offset in the program. DKoK = Death Knights v1.10 (`dkk-program-tables.md`), PoD = Pools of Darkness v1.10. The program
is written in C: a table starts at its first row, so most bases differ from DKoK's "one row before" by a row and a cell.
Read by `DqkProgram.Readers` / `CombatReaders`, decoded, written and encoded back to the program's bytes by
`DqkProgramImport` / `PorRulesProfiles.Dqk11` (`dqk-1.1`; test `DqkProgramTests`). v1.0 and the German release hold the
same tables at other offsets (section 6).

**Classes**: 0 cleric, 1 knight, 2 fighter, 3 paladin, 4 ranger, 5 mage, 6 thief (DKoK's order with the druid gone and the
knight in its place). Races, class combinations (0..16) and experience rows are DKoK's.

## 1. Tables

| Table | DS | Rows | Reader | Against DKoK |
|---|---|---|---|---|
| Spells | 27E9 | 22 x id, 1..140 (section 2; names to 137) | 0x620DD and 60 more | other shape, ids moved |
| Spell names | 25C7 | far pointer x id | 0x4CF2F | |
| Item words | 3F55 | far pointer x word, 1..154 | 0xA1D3 | 125 words there |
| Experience | 0852 | 0x4C x row + 4 x level, levels 2..18 | 0x62BC3 | equal up to DKoK's caps, none left |
| Increments | 028C | 4 x row: each level past 17 | 0x62BF7 | new |
| Row to slot table | 0847 | row 0..10: 0 1 - - 2 3 4 5 6 - 7 | 0x61DA1 | new; `-` = 0xFF, no spells |
| Slots | 0B96 | 0x105 x table + 9 x (level - 1) + spell level - 1; levels 1..29 | 0x61DAE, 0x61F82, 0x62095, 0x6218F, 0x62286, 0x622D6, 0x6244C | whole counts, not gains (PoD's way) |
| THAC0 | 6359 | 22 x class + level 0..21 | 0x62528, 0x3C73E | 3 levels more |
| Saves | 13CC | 0x6E x class + 5 x level + save, levels 0..21 | 0x62A14 | rows 19..21 are zero (section 4) |
| Known spells and learn lists | 16CE | 0x5A x list + 10 x (spell level - 1) + n; list 0 cleric, 1 white, 2 red and black | 0x5B024, 0x61FF8, 0x621E9 | one table |
| Race level limits | 17DC | 7 x race + class | 0xBC51, 0x3F5F6 | 0xBC51 asks it only from level 40 |
| Starting kits | 180D | 0xAA x race + 10 x class combination: 5 words, ITEM.DAT ids, 0 none | 0x3D9E7 | new |
| Item class bits | 63F3 | class: 02 10 08 40 80 01 04 | 0x62673 | |
| Hall class bits | 63FA | class: 02 40 08 10 20 01 04 | 0x3F57D | |
| Hit dice cap level | 640A | class: 10 10 10 10 11 12 11 | 0x3E078, 0x3DF93 | |
| Hit dice count, sides | 6411, 6418 | class: 1 2 1 1 2 1 1; 8 10 10 10 8 4 6 | 0x60428, 0x60432 | the count is for level 1 only |
| Constitution bonus | 082D | Constitution | 0x60621 | equal |
| Thief base | 6425 | 8 x (level - 1) + skill - 1, levels 1..18 | 0x6287B | |
| Thief race | 64B5 | 8 x race + skill - 1 | 0x62826 | equal |
| Thief Dexterity | 64ED | 5 x (Dexterity - 9) + skill - 1 | 0x6291D | equal |
| Ability limits | 02B8 | 16 x race | 0x3B53E | equal |
| Race / class list | 0328 | 29 x race: count, 14 words | 0x3CA5E, 0x3CA93 | words for bytes |
| Start ages | 03F3 | 28 x race + 4 x class: word, dice, sides | 0x3C44C | 7 classes |
| Age steps | 04B7 | 10 x race, words | 0x3B451 | equal |
| Class minimums | 04FD | 6 x class combination | 0x3B61A | |
| Alignment lists | 0563 | 21 x row: count, 10 words | 0x3C800 | lists for bit sets; row = class, + 17 (DS:7276) for the dwarves (dqk-party.md section 1; compared) |
| Turning | 5A6A | 11 x (row - 1) + column 0..10; row = creature word 0x5C | 0x25F6D | equal |
| AI steps | 5DB4 | 6 x row + attempt, rows 0..5 | 0x2E26D, 0x2E73A | a column 0 (0) added, rows from 0 |
| Directions | 6189, 6192 | dx, dy | 0x2B713, 0x2B73B | equal |
| Terrain | 6197 | 4 x terrain, 77 entries | 0x23893, 0x254BA | |
| Icon cells | 62CB | 12 x size + 2 x cell, FF FF none | 0x2A346 | PoD's 6 cells |
| Placement | 5D0B, 5D1B, 5D2B, 5D2F, 5D37, 5D3F | ring direction, ring start, arena direction, start x, start y, row bands | 0x2D243, 0x2CFB9, 0x2CFFF, 0x2D03D, 0x2D070, 0x2D47D | equal |

Not found: DKoK's feature steps and wilderness classes, the knight orders' minimums. The shop stock lists were not looked for.
`rules/recalc.json` carries the tables without a file of their own (`DqkProgramImport.Windows`).

## 2. Spell entries (22 bytes)

DKoK's sixteen fields in the same order; six of them became words. Offset: 0 class (word: 0 cleric, 1 druid, 2 mage, 3 the
deity's special spells, 4 item powers (cast at level 12: 0x0B4E0, 0x5A311, 0x5C2EF), 255 the reversed cleric spells), 2 level, 3 range, 4 range per level, 5 duration, 6 duration per level,
7 area, 8 target (word), 10 save (word), 12 save type (word), 14 effect id, 15 use: camp, fight, both (word), 17 casting
time, 18 AI priority, 19 against an enemy (word), 21 AI radius. The names of the fields are DKoK's: the values of the spells
both games have agree in them. DKoK's own class codes are one higher from 2 on. Slot builder 0x620DD reads the class and
0x620FB the level.

## 3. Level statistics (0x61CF0-0x62C2B)

- **Slots** 0x61ED7: clears 36 bytes from record 0x167, then for each class index 0..7 takes the level (0x9A14; at most 29). The
  cleric (0x61F46) uses table row 0 when the word 0x19B (deity) is at most 4, else 1, has one more level 1 spell, then the
  Wisdom bonuses (0x61CFF); the knight (0x62146) from level 6, Sword or Rose by 0x19A; the paladin (0x6207A) from 9, spell
  levels 1..4; the ranger (0x6226B) from 8, columns 1..4 druid (record 0x170..) and 5..8 mage (0x179..); the mage (0x62410) by
  robe 0x19D (1 white), one more level 1 spell. Intelligence cuts the mage's levels 6..9 below 12, 14, 16, 18 (0x61E92). An active item effect
  0x81 doubles the mage's level 5 slots (0x624A9: record 0x17D): the ring of wizardry, item 236, the only template with it (kind 1 of 0x5E2A7).
- **THAC0** 0x624E1: the best class; levels past 21 use 21. Record 0x91 is the highest level. Attacks 0xB3: a knight or fighter,
  paladin 3 from level 7, 4 from 13; the ranger 3 from 8, 4 from 15.
- **Saves** 0x62962: per save the best class; start 20; levels past 21 use 21. Races 3, 4, 5 (or item effect 6) add 1 per
  3.5 Constitution to the first save, as in the older games; Constitution 19 and more adds to it again.
- **Experience for a level** 0x62B8C(row, level): from the table up to 17; level 18 and more = level 17's + (level - 17) x
  increment; level 41 and more never. The increment is the last tabled step, except for the knights: all three orders have
  500,000 (rows 3 and 4 step by 300,000 and 350,000 up to 18). The table's own level 18 entries are never read, so it looks like a slip in
  the increments: the Crown's level 18 costs 3,200,000, the table and the manual say 3,000,000 (DQK-B15).
- **Thief skills** 0x627E3: base + race + Dexterity (skills 1..5); a skill whose base is less than its race penalty is 0.

## 4. Original bug

Saves of levels 19..21 are fifteen zero bytes in every class, and every level above 18 reads them, so such a character's save
numbers are all 0. The save roll (0x08576) succeeds when 1d20 plus the bonuses reaches the number, so from level 19 every save
succeeds except on a 1: a gain, not a loss. Logged in `original-bugs.md`; ours keeps the program's numbers (decided s236).

## 5. Messages and names (`DqkTextCatalog`)

The messages are C strings in the data segment. The program hands one to its text routines in two ways, and the catalogue names one such
instruction for each key:

- `push ds / mov ax,imm / push ax`: the string itself. Often a format string (`%s`, `%d`, `%u`, `%c`, `%ld`): the key takes one piece of
  it, counted between the specifiers, because the shell joins the words itself.
- `push [slot+2] / push [slot]`: a far pointer in the table DS:3ACE-3EFE or DS:41C1. Many slots of that table have no reader: they are
  left from the older games, the program has a second, reworded string for them (its bargains, training and save questions), and the
  catalogue takes the one the code reads.

The older games' keys were paired by equal wording (case and closing punctuation aside); a check of the routines the readers stand in
dropped four pairs that only shared words. The other pairs fit their routine, but not every handler was read (names of texts: not play). `Dqk` keys are the
program's own messages. Spaces around a text follow the key's
habit in those games, not the format string. Name tables (far pointers, read by `push [bx+table]`): short class names DS:3AF6 (the
sheet), long ones DS:3B3E (creation), races DS:3B86, alignments DS:3BA6, genders DS:3BCA, money DS:3BD2 (steel, gems, jewelry), statuses
DS:3BDE, deities DS:3C0A (1..7), robes DS:3C2A (1..3), effects DS:6524 by effect id (Silver Blades' ids; unnamed ones point at an empty
string), quest items DS:78C8 (30 names, then placeholders).

Not in the module: the code wheel's words (DS:6DD2, enciphered; the shell never asks), the driver and memory errors, and keys whose
message the program lacks or splits otherwise (the shell's own wording stays): the spell level headings, the aim line, the temple menu,
the icon questions, the bank's withdrawal.

## 6. v1.0 and the German release

Both programs hold every table of section 1 byte for byte, at other offsets, so their modules carry the rules label `dqk-1.1` and the
manifest's release says `1.0` or `1.0-de`. `DqkRelease` has the shifts of the code, of the text readers' instructions and of the tables for
each program (told apart by its size); `tools/scripts/dqk_release_map.py` makes them from the two programs. The words come from the release's own
program (`DqkReleaseTests`):

- **v1.0** differs in nine texts: the version line, one misspelling, and another wording of the refusal under water.
- **German**: item words 138 to 154 do not exist (no item uses one), "Mail" and "Armor" are part of the word before them, and seven short texts
  ("already using", "Drop", "Save", "Update", "You dump") stand in another word order, so the shell's own words stay for those. The texts keep
  the game's own codes for the umlauts, drawn by its `GAME.FON`. Our shell uses its own words and keys
  there (presentation); the German program's keys are below.
- **A program of any other size** gets no rules: the import warns that the release is not known, names the known ones and says that the game
  cannot be played from that folder.

**German hot keys (read s239 from the program, not played).** In all three releases a menu line carries its own keys: each word begins at a
capital or a digit, and that character is the key (0x0EFF6, 0x0E8D7, 0x0F3B6); `@` marks the word lit first. Some German capitals therefore stand
inside a word. The lines are named by the pointers DS:3E7E to 3EFE of v1.1 (German: 118 further on). In the order of the words:

| Line | Keys |
|---|---|
| start; yes or no; select; select, exit | S M N; J N; A; W E |
| cast; memorize; keep; scribe; learn | Z E; M E; B N; N E; L E |
| hot or cold; gems, jewelry, exit; sell or keep | H K; E J V; V B |
| rest; view; items | R T S M P I E; B S H A W H H E; B N T A W H Z V I E |
| money (add, subtract, keep, exit); pools | P M O E; P S E |
| add; delete; change; disk; order; speed | A E; L E; W E; O D; W P E; S L E |
| adventure | G T Z C R S A I |
| a turn; its walk; aim; manual aim | G L N Z U W A R V S C T E; Z F; W Z F L M E; L M E |
| buy; shop | K E; K C N P T X E |

In View the letter H stands three times; the first one offered wins.
