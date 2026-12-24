# Dark Queen of Krynn v1.1: party rules (creation, training, camp, shops)

What the party lane ports from. Read from DQK.EXE v1.1 (file offsets; DS = file 0x63A20) in s236; every difference from Pools of
Darkness (PoD) and Death Knights (DKoK) is named, the rest is theirs. The tables themselves are in the import
(`dqk-program-tables.md` section 1), the routine rows in `dqk-routine-ledger.md`. "Checked" = read in the machine code, not only
in the decompiled text.

Record offsets: race 0x58, class 0x5A, gender 0x60, alignment 0x62, status 0x64 (0 okay, 6 dead, 7 stone, 8 gone), abilities permanent 0x78 + 2i, current
0x79 + 2i, exceptional Strength 0x84 (permanent 0x85), to-hit 0x87, max HP 0x89, highest level 0x91, highest-ever levels 0x9E + c,
levels 0xA5 + c, old levels 0xAC + c, attacks 0xB3, item classes 0xBF, rolled HP 0xC0, ready to train 0xCD, known spells from 0x157 (spell n =
bit (n-1)%8 of byte 0x157 + (n-1)/8), slots: cleric 0x167.., druid 0x170.., mage 0x179.. (9 each), HP 0x198, knight order 0x19A
(1 Crown, 2 Sword, 3 Rose), deity 0x19B, robe 0x19D (1 White, 2 Red). Classes c: 0 cleric, 1 knight, 2 fighter, 3 paladin, 4 ranger, 5
mage, 6 thief; combinations 8 C/F, 9 C/F/M, 10 C/R, 11 C/M, 12 C/T, 13 F/M, 14 F/T, 15 F/M/T, 16 M/T.

## 1. Creation (0x3D455)

Order: page (race, gender, class, alignment) 0x3CF2C, deity 0x3DB70, age and dice 0x3C3E5 (reroll or modify until kept), name 0x3BDFF (not
empty, not starting with a digit), icon 0x3A4C1 and its editor 0x3B1B1, "Save %s?". Only on yes: first spells 0x3D593, kit 0x3D9A4,
file 0x35507. Escape at any step makes nothing. The page opens at human, male, fighter, lawful good.
DKoK asks the deity before the alignment and filters the alignments by it, and gives spells and kit before the last question.

**The page's done routine 0x3C6CA (checked)**: race effects 0x3BCF9; experience 1,000,001; highest level 1; levels 0x3B27F (below); thief
skills if a thief; to-hit 0x87 = the best class' level 1 value; 0xBF = sum of DS:63F3 over the classes.

### 1.1 Race, class, alignment

- Classes offered (DS:0328, in this order): Silvanesti 0,2,5,4,3,8,9,10,11,13; Qualinesti 0,2,5,6,4,8,10,9,11,13,14,15,16; half-elf
  0,2,5,6,4,1,8,10,9,11,13,14,15,16; mountain dwarf 0,2,6,3,8,12,14; hill dwarf 0,2,6,4,8,12,14; kender 0,2,6,4,8,10,12,14; human 0,2,5,6,4,1,3.
- Alignment (DS:0563, row = class, + 17 for the dwarves 3 and 4: that is DS:7276). 0 LG, 1 LN, 3 NG, 4 TN, 6 CG, 7 CN; evil is never offered.
  Everyone: 0,1,3,4,6,7; knight and paladin: 0; ranger and C/R: 0,3,6; thief and C/T, F/T, F/M/T, M/T: 1,3,4,7. Dwarves differ in: cleric,
  C/F, C/F/M 1,4,7.
- Level limits (DS:17DC; cleric, knight, fighter, paladin, ranger, mage, thief; 40 = none): Silvanesti 40,0,10,12,40,40,0; Qualinesti
  40,0,14,0,40,40,40; half-elf 40,10,9,0,11,10,40; mountain dwarf 10,0,40,8,0,0,8; hill dwarf 10,0,40,0,8,0,10; kender 12,0,5,0,5,0,40; human
  40,18,40,40,40,40,40.
- Race effects 0x3BCF9: elves 0x5F; half-elf 0x12; dwarves 0x5E, 0x1A, 0x2F; kender 0x5C, 0x5E; human none. Size 0xC6: dwarves and kender 1, others 2.

### 1.2 Levels and start experience (0x3B27F, checked)

Each class of the combination starts at level 1. One class: 1,000,001 (set by the page; again by the knight, who also gets order 1, Crown).
Two classes: 500,000. Three: 333,333. Paladin: 0x88 = 1 and effect 8 (DKoK 0x2D). Ranger and C/R: effect 0x69. (DKoK: 210,003 / 105,002 / 70,001.)

### 1.3 Deity (0x3DB70) and its special spells (0x3DDFF)

Only with a cleric level; otherwise 0. Dwarves: always 6, no question. Good (0,3,6) choose 1 Paladine, 2 Majere, 3 Kiri-Jolith, 4 Mishakal; neutral
(1,4,7) choose 5 Sirrion, 6 Reorx, 7 Shinare. Escape cancels the creation.
Known special spells (class 3): 1: 57; 2: 59; 3: 60 and to-hit 0x87 + 1; 4: 61, 62, 63; 5: 64; 6: none, a dwarf gets to-hit + 1; 7: 63.

### 1.4 Age (0x3C3E5, checked)

One class: base + dice(count, sides) + 10. More classes, no dice and no + 10: base + count x sides of the mage's column if a mage is in
it without a cleric (13, 15, 16), the fighter's for F/T (14), the cleric's for 8..12.
DKoK has no + 10 for one class, and takes the mage's column for C/T too.

| Race | Cleric | Knight | Fighter | Paladin | Ranger | Mage | Thief |
|---|---|---|---|---|---|---|---|
| Silvanesti | 250 + 10d10 | 130 + 5d6 | 150 + 5d6 | 150 + 5d6 | 150 + 5d6 | 250 + 10d10 | 150 + 5d4 |
| Qualinesti | 250 + 10d10 | 130 + 5d6 | 150 + 5d6 | 150 + 5d6 | 150 + 5d6 | 250 + 10d10 | 150 + 5d4 |
| Half-Elf | 40 + 3d6 | 22 + 3d4 | 22 + 3d4 | 22 + 3d4 | 22 + 3d4 | 40 + 3d6 | 22 + 3d8 |
| Mountain Dwarf | 60 + 3d10 | 22 + 3d6 | 60 + 3d6 | 60 + 3d6 | 60 + 3d6 | 60 + 3d10 | 22 + 3d4 |
| Hill Dwarf | 60 + 3d10 | 22 + 3d6 | 60 + 3d6 | 60 + 3d6 | 60 + 3d6 | 60 + 3d10 | 22 + 3d4 |
| Kender | 33 + 3d6 | 22 + 1d4 | 22 + 3d4 | 22 + 3d4 | 22 + 3d6 | 33 + 3d6 | 20 + 2d4 |
| Human | 18 + 1d4 | 20 + 1d4 | 15 + 1d4 | 17 + 1d4 | 20 + 1d4 | 24 + 2d4 | 18 + 1d4 |

(DS:03F3.) Robe: a mage of good alignment 1 White, neutral 2 Red.

### 1.5 Dice (0x3BF50, checked; 0x3B407)

1. Levels back to 1. Each ability = the best of six throws of 3d6 + 1.
2. Race: Silvanesti and Qualinesti Dexterity + 1, Constitution - 1; half-elf Dexterity + 2; dwarves Constitution + 1, Charisma - 1; kender
   Strength - 1, Dexterity + 2; human none.
3. Per ability 0x3B407. Age over step (age steps s1..s5 below): Strength > s2 + 1, > s3 - 1, > s4 - 2, > s5 - 1 (each one adds to the ones before); Intelligence > s3 + 1, > s5 + 1; Wisdom <= s2 - 1,
   > s3 + 1, > s4 + 1, > s5 + 1; Dexterity > s4 - 2, > s5 - 1; Constitution > s3 - 1, > s4 - 1, > s5 - 1; Charisma nothing. Then race minimum and
   maximum, then the class minimum.
4. Strength 18 with a knight, fighter, paladin or ranger level: 18/(1d100), cut to the race maximum.
5. A rule "Wisdom at least 13" for multi-class clerics is dead code: it asks for class <= 8 and >= 12 at once (0x3B9F0..0x3BA04, checked). In DKoK it works.
6. 0xB3 = 2, 0xB5 = 1, 0xB7 = 2, movement 12. Slots cleared. Cleric: one level 1 slot (deity <= 4) or two, plus Wisdom 0x61CFF; knows 1, 3, 5, 6, 8. Mage:
   one level 1 slot; knows 11, 12, 15, 16, 18, 19. Steel 200 (DKoK 500).
7. HP zero, then 0x603BE for all classes (section 3).
8. Training (section 4) in creation mode (0x1038D: every class allowed, free of charge, no question) repeats until no level rises. In that
   mode the mage gets spells without a choice when these levels are reached: White 3: 29, 33, 34; 5: 46, 47, 51; 7: 81, 82, 85, 87. Red 3: 30,
   31, 32, 34; 5: 45, 47, 48, 50; 7: 83, 84, 85, 87.
   (White 51 at level 5 is what the program gives; it is in White's learn list, though not in 1.6's.)
9. On keep: permanent abilities = current ones.

| Race | Str min m/f | Str max m/f | 18/xx max m/f | Int | Wis | Dex | Con | Cha | Age steps s1..s5 |
|---|---|---|---|---|---|---|---|---|---|
| Silvanesti | 3/3 | 18/16 | 75/0 | 10–18 | 6–18 | 7–19 | 6–18 | 12–18 | 250, 650, 1000, 1500, 2000 |
| Qualinesti | 7/7 | 18/16 | 75/0 | 8–18 | 6–18 | 7–19 | 7–18 | 8–18 | 250, 650, 1000, 1500, 2000 |
| Half-Elf | 3/3 | 18/17 | 90/0 | 4–18 | 3–18 | 6–18 | 6–18 | 3–18 | 40, 100, 175, 250, 325 |
| Mountain Dwarf | 8/8 | 18/17 | 99/0 | 3–18 | 3–18 | 3–17 | 12–19 | 3–16 | 60, 175, 275, 400, 525 |
| Hill Dwarf | 9/9 | 18/17 | 99/0 | 3–18 | 3–18 | 3–17 | 14–19 | 3–12 | 50, 150, 250, 350, 450 |
| Kender | 6/6 | 16/16 | 0/0 | 6–18 | 3–16 | 8–19 | 10–18 | 6–18 | 33, 68, 101, 144, 199 |
| Human | 3/3 | 18/18 | 100/50 | 3–18 | 3–18 | 3–18 | 3–18 | 3–18 | 20, 40, 60, 90, 120 |

(DS:02B8, DS:04B7.) Class minimums (DS:04FD):

| Class | Str | Int | Wis | Dex | Con | Cha |
|---|---|---|---|---|---|---|
| 0 Cleric | 6 | 6 | 9 | 0 | 6 | 6 |
| 1 Knight | 10 | 7 | 10 | 8 | 10 | 0 |
| 2 Fighter | 9 | 0 | 6 | 6 | 7 | 6 |
| 3 Paladin | 12 | 9 | 13 | 6 | 9 | 17 |
| 4 Ranger | 13 | 13 | 14 | 6 | 14 | 6 |
| 5 Mage | 3 | 9 | 6 | 6 | 6 | 6 |
| 6 Thief | 6 | 6 | 0 | 9 | 6 | 6 |
| 8 C/F | 9 | 6 | 9 | 6 | 7 | 6 |
| 9 C/F/M | 9 | 9 | 9 | 6 | 7 | 6 |
| 10 C/R | 13 | 13 | 14 | 6 | 14 | 6 |
| 11 C/M | 6 | 9 | 9 | 6 | 6 | 6 |
| 12 C/T | 6 | 6 | 9 | 9 | 6 | 6 |
| 13 F/M | 9 | 9 | 6 | 6 | 6 | 6 |
| 14 F/T | 9 | 6 | 6 | 9 | 6 | 6 |
| 15 F/M/T | 9 | 9 | 6 | 9 | 6 | 6 |
| 16 M/T | 6 | 9 | 6 | 9 | 6 | 6 |

### 1.6 First spells (0x3D593; also at the end of Modify)

A mage gets every mage spell of level 1 (9..21). Then for each level he has a slot in:

| Level | White | Red |
|---|---|---|
| 2 | 29, 33, 34 | 30, 31, 32, 34, 35 |
| 3 | 46, 47, 49, 52, 54 | 45, 47, 48, 50, 51, 55 |
| 4 | 81, 82, 85, 87, 88 | 83, 84, 85, 87 |
| 5 | 91, 92 | 92, 118, 119 |
| 6 | 112 | 111, 113, 114 |
| 7 | 115, 117 | 117 |
| 8 | 121 | 123 |

A level 9 slot: every mage spell.

### 1.7 Kit (0x3D9A4)

Five words per race and class (DS:180D + 0xAA x race + 10 x class). **Ids are one more than the row in ITEM.DAT**: the loader 0x3831C reads the file at
buffer + 0x11, so id n is row n - 1 (counted from 0), and id 0 is empty. A 0 or a row of type 0xFF gives nothing. Each item goes to the head of the list, identified (0x33 &= 0xF8). Ids 80, 86,
91 get a count of 40. All are readied except ids 82, 83, 84, 86, 93 and except a second item for the weapon hand. Then 0x0A7C2.

| Race | Class | Ids |
|---|---|---|
| Elves (both) | cleric, C/M | 139, 108, 87, 95 |
| | fighter, paladin, ranger, C/F, C/F/M, C/R, F/M, F/T, F/M/T | 139, 108, 96, 83, 80 |
| | mage | 211, 100, 94, 86 |
| | thief, M/T | 139, 96, 93 (Silvanesti M/T also 80, never used: 1.1 offers them no thief) |
| Half-elf, human | cleric, C/M | 105, 108, 90, 95 |
| | knight | 218, 108, 103, 96 |
| | fighter, C/F, C/F/M, F/M | 105, 108, 96, 83, 80 |
| | paladin | 105, 103, 98 |
| | ranger, C/R | 101, 108, 96, 83, 80 |
| | mage | 211, 100, 94, 86 |
| | thief, C/T, F/T, F/M/T, M/T | 134, 96, 93 |
| Dwarves (both) | cleric | 105, 108, 90, 95 |
| | fighter, paladin, ranger, C/F | 105, 103, 81, 84, 91 |
| | thief, C/T, F/T | 134, 97, 93 |
| Kender | all but the thief | 101, 100, 215 |
| | thief | 134, 130, 215 |

80 Arrow +2, 81 Battle Axe +2, 82 Composite Short Bow +2, 83 Composite Long Bow +2, 84 Light Crossbow +2, 86 Dart +2, 87 Flail +2, 90 Mace +2,
91 Bolt +2, 93 Sling +2, 94 Quarter Staff +2, 95 Staff Sling +2, 96 Long Sword +2, 97 Short Sword +2, 98 Two-Handed Sword +2, 100 Cloak of
Protection +2, 101 Banded Mail +2, 103 Helm +2, 105 Plate Mail +2, 108 Shield +2, 130 Cloak of Protection +3, 134 Leather Armor +3,
139 Elfin Chain +3, 211 Bracers AC 4, 215 Hoopak +2, 218 Solamnic Plate.

### 1.8 Icon (0x3A4C1)

First guess from gender, race, class and alignment: as in the transfer from DKoK (`DqkDkkImport.FightIcon`). 0xC7 and 0xC8 = 2; no page changes those two.
Editor 0x3B1B1 (page 0x3B045, drawn by 0x3AA30): the 49 figures of CBODY (0 to 0x30), seven a row; one is picked whole, no parts, no colours. Leaving without a choice puts the record back. Ours: `ShellFigure`, with NEXT PREV DOWN on the menu line.

### 1.9 Modify (0x3F173)

Only while the experience is exactly 1,000,001, 500,000 or 333,333; readied items come off first. Abilities move within the race limits and
the class minimums; Strength of a warrior goes from 18 on to 18/01..; a paladin of race 3 keeps Charisma 17 (as in DKoK); a changed
Wisdom sets the first cleric slot to 1. HP between 0x3DF5E and 0x600FB (section 3). Keep 0x3E13E: slots 0x61ED7; a mage forgets
his mage spells (0x3F479) and gets 1.6 again; rolled HP = max HP - the Constitution part (sum over classes of 0x0BCAE x levels below
the cap, a ranger one more, cap - 1 from the cap on; divided by the number of classes); permanent = current.
Original slip: 0x3F479 clears bit n % 8 of byte n / 8 instead of n - 1, so it forgets spell n + 1 for each mage spell n. What is given back hides most of it.

## 2. Experience

0x62B8C(row, level): `dqk-program-tables.md` section 3. Row (0x0BB19): cleric 0 (deity <= 4) or 1; fighter 2; knight 2 + order; ranger 6; mage 7 White, 8 other; thief 9; paladin 10.

## 3. Hit points

**Gain or loss 0x603BE(class mask, number of classes, gain) (checked)**, for each class in the mask with a level:
- level below the cap (DS:640A 10,10,10,10,11,12,11): the better of two throws of count d sides (DS:6418 8,10,10,10,8,4,6; count DS:6411 only
  at level 1: knight and ranger 2, else 1) is added to the sum; Constitution 0x6060B x count is added to a second sum;
- at or over the cap: the sum is *set* (not added) to 3 for fighter and paladin, 2 for knight, ranger and thief, 1 for cleric and mage. So with several classes the last one counts. No Constitution. (The decompiled text shows other
  numbers here; these are the jump table's, 0x604A8.)

Both sums are divided by the number of classes; the first is at least 1. Rolled HP + first, max HP + both; the damage taken stays the same.
Loss: the same amounts off, but max HP not below 0x600FB; HP 0 if the damage is more than the new maximum.

**Constitution**: 0x6060B: DS:082D (3: -2; 4..6: -1; 7..14: 0; 15: +1; 16 and more: +2), to which warriors (1..4) add 1 at 17, 2 at 18, 3 at 19 and 20, 5 at 24, 4 at 21, 22, 23 and 25 (so 18 gives +4). 0x0BCAE: the same up to 16;
17..19 warriors Constitution - 14, others +2.

**Highest 0x600FB** (all terms checked): per class with C = 0x0BCAE and L = level. Below the cap: cleric (L+1)(8+C) with deity <= 4, else L(8+C); knight (L+1)(10+C); fighter L(8+C)
(8, although the die is 10; an original slip); paladin L(10+C); ranger L(8+C)+1; mage L(4+C); thief L(6+C). From the cap on, n = L - cap + 1: cleric 72+9C+2n; knight 100+10C+2n; fighter and paladin 90+9C+3n; ranger 88+11C+2n; mage
44+11C+n; thief 60+10C+2n. Sum divided by the number of classes.
The terms do not join smoothly at the cap: a cleric gains 1 a level there but the bound grows by 2; a cleric of deity <= 4 has 80 + 10C at level 9 but only
74 + 9C at 10; a ranger 81 + 10C at 10, 90 + 11C at 11. That is what the program does.

**Lowest 0x3DF5E**: per class below the cap: L (knight, ranger L+1); from the cap on cleric 9+2n, fighter and paladin 9+3n, ranger 11+2n, mage 11+n, thief 10+2n, knight nothing (checked: its jump goes past all of them, an original slip; ours 10+2n, see below); plus 0x6060B x L (x cap - 1). Sum divided by the number of classes; a negative Constitution sum is left out.
The knight's number, from the program's others: each class' first number is its dice below the cap at one point each (cleric, fighter, paladin 9, thief 10, ranger 11), 2n or 3n the points a
level gives from the cap on. The knight has levels + 1 dice (0x3DFB2, as the ranger; 0x600FB counts 100 = 10 x 10), so 9 + 1 = 10 where the ranger, whose cap is a level higher, has 10 + 1 = 11; and 2 a level (0x604A8): 10 + 2n (`PodModify.KnightLeast`). Our repair, not a number the program holds; the tabletop knight tables have the same (10 dice at level 9, 10+2 at 10, 10+4 at 11; decisions-log "s236, the user's answers"). `FaithfulKnightHp` keeps the program's nothing.
DKoK: the levels (knight, ranger + 1) + Constitution, negative too, at least 1, with no terms from the cap on.

## 4. Training (0x3F512, checked)

`b20f+0x30` = the hall's classes (bits DS:63FA: cleric 2, knight 0x40, fighter 8, paladin 0x10, ranger 0x20, mage 1, thief 4); DS:BD92 = free training.

1. Status not 0: refused (must be conscious).
2. For each class with a level L: **at its limit** when a Rose knight has 40, a Sword knight (or order 4) 18, everyone else (Crown too) the race table's
   number. Not at the limit and experience >= cost(L+1), or free: *marked*. Free also sets the experience to cost(L+1). If experience >=
   cost(L+2), cut = max(cut, cost(L+2) - 1).
3. Outside creation, a second pass (**original bug DQK-B3**, section 4.1) may raise the cut.
4. A cut below the experience replaces it, **now**: before the refusals and before the question, so a refusal or a No also costs it. (DKoK does so too.)
5. None of his classes taught here: refused. No marked class taught: refused for lack of experience, ready flag 0.
6. The question listing the new levels: only marked classes that the hall teaches are named. Yes: **all** marked classes rise, taught or not (0x3FAB8; DKoK raises only the taught ones).
7. 0x624E1 (section 6). A mage whose level rose, or a ranger over 8 whose level rose, must choose one spell (0x5C360): from his robe's learn list
   (DS:16CE + 0x5A x list), of levels he has a slot in, not known yet. Then 0x603BE(marked, number of classes, gain), then the ready flag.

The routine takes no steel. Ready flag 0x0BBC5: the limits of the race table, and only the Rose is freed from the race table: a half-elf Sword knight of 10 or more is not shown as ready, though he can train.
It looks at each class by itself, so one class at its limit does not hide another that is ready. But a hall that teaches none of the classes that could rise ("Not Enough
Experience") sets the flag to 0, and it stays off until it is worked out again: the likely cause of DQK-B8. (Compared; the colour is all it changes.)

### 4.1 DQK-B3: multi-class characters lose experience at every training

The second pass looks for the marked class with the dearest next level, w. But the level it uses is the one left over from the
first loop: L* = the level of the *last* class he has ([bp-0x10] is never set again). Each class' price is cost(row w, L* + 1), and if
experience >= cost(row w, L* + 2) and that is above the cut of step 2, the cut becomes that - 1 (0x3F7A0..0x3F864, checked: the level at [bp-0x10] is only read here). When the last class is lower than w (usually at its race limit), he
drops to that number, each time. DKoK has the same stale variable but takes its row as well, so nothing happens there.
Worked out from the tables: half-elf C/F (good deity), fighter at his limit 9: cost(cleric, 11) = 750,000, so 1,000,000 becomes 749,999 at every training; kender C/F,
fighter 5: cost(cleric, 7) = 90,000, 750,000 becomes 89,999; Silvanesti C/F, fighter 10: cost(cleric, 12) = 1,000,000, so 999,999; mountain dwarf F/T, thief 8: cost(fighter, 10)
= 500,001, 1,000,001 becomes 500,000; likewise half-elf C/M and C/F/M once the mage stands at 10. F/M and M/T without limits: nothing.
Fix: use w's own level, cost(row w, L_w + 2) - 1; step 2 has done exactly that, so the second pass can be left out. Apply the cut only after Yes.

## 5. Spell slots

### 5.1 All slots 0x61ED7

Clears 36 bytes from 0x167. The levels are the current ones (0x9A14), at most 29; the tables hold whole counts (DS:0B96, row through DS:0847).
- **Cleric**: levels 1..7 from table 0 (deity <= 4) or 1 through 0x61CFF, which writes over what was there, so the "+ 1 at level 1" just before is lost. Wisdom
  then adds, only to levels that have a slot: over 12 L1 +1, over 13 L1 +1, over 14 L2 +1, over 15 L2 +1, over 16 L3 +1, over 17 L4 +1. Wisdom under
  17: L6 = 0; under 18: L7 = 0. Learns every spell of learn list 0 of the levels with slots.
- **Knight** from level 6, order not 1: levels 1..7 from the Sword's table (4 in DS:0847) or the other's (5); learns list 0.
- **Paladin** from 9: cleric levels 1..4; learns all cleric spells of those levels.
- **Ranger** from 8: columns 1..4 druid (0x170..), 5..8 mage (0x179..). Learns the druid spells of levels with slots; mage spells only where both the druid and the mage level have slots.
- **Mage**: table 7 White, 8 other, levels 1..9, L1 +1. Intelligence (0x61E92) under 12: L6 = 0; 14: L7; 16: L8; 18: L9.
- A readied item with effect byte 0x38 = 0x81 doubles the mage's L5 (0x17D). Putting it on or off: 0x5E2A7 case 1 (on: twice the table's count; off: the count, and memorised level 5 spells beyond it are forgotten).

### 5.2 Free slots 0x44AD8(level, kind) and page 0x44EEB

Free = slots - memorised spells of that kind and level. Kind 3 (the deity's specials): a cleric has 1, Mishakal's 3, Reorx's 0, less the memorised ones of 57, 59..64. The routine has its own
Intelligence and Wisdom limits, each one level too high (Int < 12 blocks 7 and up, < 14 8, < 16 9; Wis < 17 blocks 7, < 18 8): with 5.1 they change nothing. DKoK (0057:0664, 0057:09c7) has the specials and the moon bonus alike, not these limits.
Moon bonus of a mage: phase b20f + 0x1F9 + robe: 1 gives 1 spell, 2 gives 2, over the slots of any level he has; spells already over the slots are taken off it, and more of them than the bonus leaves 0.

### 5.3 After a drain 0x4F41D

Memorised spells beyond the slots are forgotten, the ready ones first (bit 7 clear; a mage may keep the moon bonus), then the ones still to be learned (no bonus).

## 6. Recalculation

**0x0A7C2, statistics from items**: clears the readied pointers; counts items, weight (x count) plus the money's weight, hands; pointers by the type's slot (two rings; type 0x1E and types
0x0C, 0x4A apart: arrows and bolts); base dice; Dexterity to AC 0x0AB9D; Strength to-hit 0x0AD48 and damage 0x0ADD9; weapon 0x09BF6 (both elves + 1 to hit with types 0x12, 0x13, 0x15..0x1B; kender + 2 with the
hoopak, type 0x43); armour 0x09DCF, 0x09E4E. With magic body armour the rings' AC does not count, nor slot 7's (cloaks) **unless its type is 0x3A**. Movement 0x0A63F. AC 0x18E; from behind 0x18F: no shield, no Dexterity, 2 worse.

**0x624E1, values from levels**: to-hit 0x87 = best class (level at most 21), + 1 for deity 3 or a dwarf of deity 6; 0x91 highest level (only
up); attacks 0xB3: knight, fighter, paladin 3 from 7, 4 from 13, ranger 3 from 8, 4 from 15 (old levels count too); slots (5.1); saves; thief skills; 0xBF; readied items that are not cursed and that he may not use come off (0x5E515).

**Saves 0x62962 (checked)**: start 20, best class each. Races 3, 4, 5 or a readied item with effect 6: on save 0 Constitution 4..6 1, 7..10 2, 11..13 3, 14..17 4, 18 5; 19 and 20 1 more, 21 and 22 2, 23 and 24 3, 25 4.
The table rows of levels 19 to 21 are zeros and higher levels read row 21, so from level 19 on only a 1 fails (`dqk-program-tables.md` section 4).
The bonus sits inside the class loop here, so a multi-class dwarf gets it once per class; DKoK gives it once.

**Ready 0x5E515**: takes off or puts on. A cursed item stays. Refusals: more than two hands; slot in use; type 0x43 for others than kender; class not in the type's mask; mage scrolls (type 0x27) need the right robe
(bit 0x10 of 0x33 Red, 0x20 White) or a thief of 10 ("Wrong Magical Order"). An effect byte 0x38 with bit 7 runs 0x5E2A7.

**After a transfer from DKoK** (0x33CE2): each readied item of type 0x3A that is not cursed is taken off and put on again with 0x5E515: that runs its effect, which the converter does not. Then, for
one character: 0x0A7C2, 0x624E1. For a whole saved game: NPCs dropped, 0x0A7C2, then 0x365F1 (joins: first free icon number 0..7, party count + 1), which
calls 0x624E1 for NPCs only. So from a saved game slots, saves and attacks stay as they were until the next training. Ours: both for everyone (`DqkCharacterLoad.LoadParty`). The taking off and on is for Death Knights' characters only: taken off, item effect 1 forgets memorised spells and 9 ends effect 0x17.

**Level drain 0x4F66D**: the highest class, on a tie the one with the dearer level; highest-ever levels and experience are kept for Restoration; experience = the middle of cost(L-1) and cost(L); level - 1; 0x603BE as a loss; 0x624E1; 5.3.
No level or no HP left: status 8.

## 7. Camp: FIX (0x47280, checked)

Not where b20f+2 is set; nothing when nobody misses HP and nobody needs a cure (0x4696A).

1. **Memorised spells 0x46731**: members of status 0. A spell counts when it is *known*, times his slots (not what is memorised; no dice: other than DKoK).
   Pool += L1 x 9 (spell 3), L4 x 17 (58), L5 x 27 (71), L6 x 50 (36). Counts: heal L6 (36), poison L4 (67), raise L5 (75), curse L3 (43) and mage L3
   (89), stone mage L6 (113), blindness L3 (37), resurrection L6 (105). Two slips: 89 is a level 4 spell, 105 a level 7 spell.
2. **Time 0x469B2**: per member of status 0 with Wisdom over 3: L1 x 15 + druid L2 x 30 + L4 x 60 + L5 x 75 + L6 x 90 minutes; the largest counts. If less HP is missing than the pool holds, the time is
   divided by pool / missing. Then the rest 0x06ADD; an interruption ends FIX.
3. **More dice 0x468B3**: + 1d8, 2d8+1, 3d8+3, 4d8+3 per slot of the four healing spells.
4. **Cures 0x46DE8**, member by member while counts last: Restoration (102) while levels are lost; Heal on effect 0x44 (ends 0x21 too, Intelligence and Wisdom counted again);
   stone (status 7, unless an item effect 0x8C, 0x0AF69) to HP 1; poison effect 0x37 (ends 0x37, 0x16, 0x0F); dead (6), races over 1 (not Silvanesti or Qualinesti): Resurrection if there is one (sets the raise count to 0, costs none of its own), else Raise: Constitution - 1, max HP less when it was 14 or
   more, HP 1; curse 0x24; blindness 0x21.
5. **Healing 0x46D4D** hands out the pool.
6. **Second rest 0x46B4C**: needs from 0x465E1; slots added without asking whether the spell is known. min(have, need) x 105 (restoration), 105 (resurrection), 90 (heal), 90 (stone), 75 (raise), 60 (poison), 45 (curse), 45 (blindness) minutes; then the cures again.

Original slips: 0x46DF9 on: Restoration's count never falls (the pointer is moved instead of the number); 0x4663C and 0x46650: the needs for lost levels and
the dead are added to the pointer, so they stay 0 and cost no time; blindness is taken from the *selected* member, not the one looked at, and its count does not fall (PoD and DKoK too).

## 8. Shops, vault, scrolls

**Stock 0x4361E(n)** (n 1..9; 0 or more than 9 counts as 1): entries first..last (DS:75C6, DS:75D8), item byte DS:75EA + 2 x (entry - 1). 255 = a random scroll, else ITEM.DAT id (row id - 1, see 1.7). Rows of type 0xFF are left out. All identified, each put at the head of the list. Then the shop 0x4BF44; the list is cleared.

| n | Ids |
|---|---|
| 1 | 1..31 (Arrow to Trident) |
| 2 | 32..35 (Belt, Boots, Cloak, Robe), 49 (Mirror), 223 (Ring) |
| 3 | 36..43 (Banded Mail, Chain Mail, Helm, Leather Armor, Plate Mail, Ring Mail, Scale Mail, Shield) |
| 4 | 5, 9, 1, 11, 15, 20, 61, 86 (Composite Long Bow, Light Crossbow, Arrow, Dart, Javelin, Bolt, Bolt +1, Dart +2) |
| 5 | 22, 25, 1, 11, 15, 20, 59, 80 (Sling, Staff Sling, Arrow, Dart, Javelin, Bolt, Javelin +1, Arrow +2) |
| 6 | 243..247 (Potion of Speed, Healing, Extra Healing, Invisibility, Giant Strength) |
| 7 | 250, 250 (Cleric Scroll 3 Spells), 255, 255, 255 (random scrolls) |
| 8 | 47 (Dart of Hornet's Nest), 208 (Necklace of Missiles), 238 (Wand of Ice Storm), 240 (Lightning), 241 (Magic Missiles) |
| 9 | lists 1, 2 and 3 together |

**Random scroll 0x41D43**: r = 1d2 (1 White, 2 Red). Type 0x27, words 0x66, 0x27, 0x8A - r, weight 1, value 3000, 0x30 = 1, 0x33 = 0x20 (White) or 0x10 (Red); three spells,
each thrown 1d126 until it is a mage spell whose robe byte (DS:253E + id) is 3 or r. The same spell may come twice.
**Original slip (checked)**: the table starts at spell 1, so the byte read is the next spell's. With DS:253D + id 54 of the 62 mage spells agree with the learn lists
DS:16CE (the other 8 are level 1 spells marked for both), as it is only 16; 0x41D0E is the table's only reader. So a red scroll can hold 33, 46, 49, 54, 82, 86, 91, 112 and 122, which only White learns, and a white one 9, 20, 32, 45, 48, 50,
84, 111, 114, 116 and 119. That fits players' report DQK-B7. Fix: DS:253D + id, or the learn lists.

**Price 0x4BCE0**: value (0 counts as 1) x step b20f+0x28: 1 /16, 2 /8, 4 /4, 8 /2, 32 x2, 64 x4, 128 x8, else x1; x count when over 1; at least 1. The member's steel first, then the pool's.
0x4BAE5: a bundle (type 0x49) is always refused ("Too many Bundles!"): the test is party's scrolls in bundles + its count > 0 (checked), so any bundle that holds a scroll.
**Sell 0x4C434**: half the value, x count except for a bundle; what he can't carry goes to the pool. **Identify 0x4C6B1**: 20 steel (DKoK 100); not for bundles.
**Items page 0x5DAF1**: Ready; Use (0x18B set, not where b20f+2 is set, in modes 2, 3, 4 or in a fight with an action left); Trade; Deposit in the vault, else Drop; Halve (fewer than 16 items); Join; Sell and Id
in a shop (mode 1, b20f+0x14 not 1); Exit. An unready item can't be used. A readied item must come off before trade, deposit, drop and sale (0x5D950).
**Vault 0x4C1F0**: mode 10. Loads the vault (0x3671C); View, Take (when something is there), Pool, deposit money 0x5F7E2 (when he has some), Items (when he has some), Exit; then saves it (0x36760).
It holds 50 items: a deposit needs count + 1 < 51, a bundle counts its scrolls + 1.
**Carrying 0x5FB6F**: no room with 16 items (unless the item joins a stack of its kind) or when weight goes over the Strength allowance (0x0AE53) + 1500.
