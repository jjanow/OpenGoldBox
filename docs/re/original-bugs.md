# Original bugs fixed in the engine

The engine plays Pool of Radiance (DOS v1.3, and the Amiga version's art and text) the way the original program does,
routine by routine. Where the original has a plain bug (a crash, a hang, a wrapped number, a stale value, a wrong
screen), the engine fixes it instead of copying it. Each fix below is always on (it is not an option), is written
down in the spec file named, and has a test. Quirks that are a matter of taste, not bugs, stay as the original or
become options (off = original); they are not listed here.

Addresses are offsets in the DOS v1.3 program (START.EXE or the GAME.OVR overlay) where the fault sits, for anyone
who wants to look in their own copy. "s" numbers are the work sessions in which each was found and decided.

## Crashes and hangs

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| The wild boar double free | A wild boar revived in a fight and still in play when its revive effect runs out: the program frees its record twice and stops with "Runtime error 204". | The boar dies and the fight goes on. | 0x2AF10 (s39) | `combat-menu.md` |
| Long text hang | The text routine loops forever on a string of 255 or more characters. | The text is drawn. | START 0x77F8 (s48) | `ecl-format.md` |
| Items page endless loop | With a stale item count (an empty list, a count above 0) the Items page loops forever. Curse's Items page has the same fault. | The page is left. | 0x21FB1 (s51); Curse tpov_00af:1583 | `camp.md`, `cotab-items.md` |
| Sound suspend hang | Turning sound back on (Ctrl-S) while a sound is inside its auto-stop bracket leaves the timer interrupt chained to itself: the game freezes at the next tick. | No hang. | START 0x8C5B (s64, s65) | `sound.md` §2.1 |
| Curse FIX's divide error | (Curse, ported as the camp's FIX option.) The rest time is divided by the cure capacity over the missing HP taken as a byte; when that quotient is 256, 512… the byte is 0 and the program stops with a divide-by-zero error. | The rest time is left undivided. | tpov_009d:2242 (s75) | `cotab-fix.md` |
| Curse effect 0x8D's divide error | (Curse.) When effect 0x8D leaves a creature, its handler divides a sum of two level bytes minus 1 by 5 as an unsigned number; with both levels 0 the sum is negative and the program stops with a divide error. | The division is signed: the result is 1. | tpov_0064:2923 (s107) | `cotab-spells.md` §10 |
| Curse's self-removing effect handler | (Curse.) The effect removal runs a flagged record's handler before it unlinks the record and has no stack check; a handler that removes the first record of its own id again (the lightning breath 0x58 ignores the removal flag and does) finds the same record and recurses until the stack overflows. The shipped game never sets the flag on such a record (no monster carries 0x58, and Confusion adds 0x23 without it; s112): only a module's edited monster data can. | The nesting stops at a depth of 32 (the innermost call skipped). | tpov_00e3:010a, tpov_00c2:5a5d (s110) | `cotab-spells.md` §10 "Nested handlers" |
| Curse: experience shared by nobody | (Curse.) When the party wins a fight but every member counts as out of play (each one out of the fight or animated), the experience is divided by the party size minus those members, which is 0, and the program stops with run-time error 200. | The share is 0: nobody gains experience, the loot step goes on. | tpov_0045:0355 (s104) | `cotab-after-combat.md` |
| Empty wall slot with the castle flags | A script that empties a wall slot (LOADPIECES 255) while both wall-set flags $49E7 / $49E8 are set hands the 255 to the wall-set loader, which finds no such set and stops the game with a fatal load error. No shipped script does this. | The slot is marked empty, as without the flags. | handler 0x19BA (s68) | `ecl-format.md` |

## Numbers that wrap or go wrong

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Take's maximum | The most coins you can take is cut to the low 16 bits of the pool, and taking can wrap the coin and weight words past 65535. | The maximum is the smaller of the pool, the room left in the coin word and the room left in the weight word. | (s48, s50) | `shop-format.md` |
| Money Trade's weight | Trading coins to another member adds the coins' weight back to the giver. | The giver's weight goes down. | 0x250D5 (s42) | `camp.md` |
| Hall's empty Learn list | When a magic-user level rises in the training hall and no spell is left to learn, the hall sets the maximum hit points to 1 before adding the level's gain. | Nothing is written; the maximum keeps its value plus the gain. | GAME.OVR 0x1C823 onwards (phase 6) | `training.md` |
| Raise dead's maximum HP | The Constitution adjustment uses the wrong division and a Constitution-14 slip, so the new maximum HP is off. | Maximum HP loses the hall's Constitution bonus for the old Constitution minus that for the new, per level. | 0x4A87 (s61) | `shop-format.md` |
| Constitution bonus out of range | Effect handlers 90 / 97 with Constitution below 4 or above 20 add whatever is left on the stack. Curse's 0x61 has the same fault. | Below 4 adds 0, above 20 adds +5. | (s50); Curse tpov_0064:1e42 | `spells-effects.md`, `cotab-spells.md` §10 |
| The clock's minute slip | The time of day keeps only the low 16 bits of minutes × 6000, so the clock jumps back about 10 minutes at minutes 11, 22, 33, 44 and 55 of each hour. A wait across such a moment runs about 10 minutes longer unless a key ends it; the end game reads no key, so a few end games in a hundred freeze on one frame for about 11 minutes. Sounds across it stop a tick early. | Waits and sounds last their set time whatever the time of day. | START 0x7CCF, 0x8AE0 (s64, s65) | `start-menu.md` "The waits", `training.md` "End game", `sound.md` §2.1 |

## Poison and the effect lock

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Temple poison cure | The cure's handler clears the effect lock partway, so a second poison record survives and can kill the character during the paid cure. | Every poison record is removed with the lock held. | 0x4CC8 (s51) | `shop-format.md` |
| Neutralize poison (spell 58) | The same lock fault: a second poison record kills the target. | Every poison record is removed under the lock. | 0x29E65 (s51) | `spells-effects.md` |

## Fight rules

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Attacks gained by a View / Items visit | After the character has attacked this round (combat record +8 = 1), the attacks-left routine run after every View or Items visit in a fight sets attacks left to the raw base-rate byte 0xA1 (counted in half attacks, read as whole attacks) whenever the new count is not below the attacks left, or with a ranged weapon, or for melee at twice the attacks left or more. So killing with the first swing and opening and closing View, or readying a bow, gives more attacks than were left: a 3/2 fighter on an odd round with 1 left gets 3. | Once the character has attacked, a View / Items visit or a weapon swap keeps or lowers the attacks left, never raises them: the smaller of the count the routine computes for the weapon now in hand (after the ammunition limit) and the attacks left before the visit; the raw 0xA1 is never taken (with a high rate of fire and a low 0xA1 it also took attacks away: a weapon whose rate of fire is 12 halves, say darts at the PoR table's 6 doubled by an effect of trigger 0x12, with 5 left, became 2). Before the first attack the new weapon still gets its full count; the ammunition limit still applies. Attacks per round come only from the character (0xA1) and the weapon's own rate. | 0x1351E (user, s86) | `combat-format.md` "Attacks left" |
| Curse: a former cleric's turn undead | (Curse.) Turn undead adds the old cleric level of a human dual-class to the cleric level to pick the table column, but for a sum of 1–8 it then takes the current cleric level alone: a former cleric (cleric level 0) reads column 0, which is the row before's last column, and a cleric with both levels turns with the current one only (sums of 9 and up use the sum). | The column is the sum, as for 9 and up. | tpov_008d:1228 (s102) | `cotab-fight.md` "Turn undead" |
| Curse's cloud caster | (Curse.) When a creature that moved into a stinking cloud gets its effect, the program looks up which cloud it stands in to make that cloud's caster the acting creature, but it pairs each cell's "clouded" flag with the next cell's direction. A cloud partly blocked by walls can then be missed (the first creature in the list acts instead) or found on a square it does not cover. | Each flag goes with its own cell. | tpov_00e3:0e47 → :0d03 (s104) | `cotab-fight.md` "The step" |
| Curse: Mirror Image's images last far too long | (Curse.) Curse's Mirror Image keeps the number of images in the top half of its effect's byte and the caster's level in the bottom half (for Dispel Magic). Each image lost takes 1 off the whole byte, so it eats the level first and an image goes only after about 16 absorbed attacks; the effect ends only when the byte reaches 0. | Each absorbed attack takes one image away; the effect ends with the last image. | tpov_0064:073f (s106) | `cotab-spells.md` §14 |
| Curse: Dispel Magic misses part of a cloudkill | (Curse.) Dispel Magic tests the clouds on and around the aimed square, but it places the cells of a cloudkill (the 3 × 3 cloud) with the stinking cloud's table read on past its end, so only the centre, north, north-east, east, south-east and south cells count: aimed at the west, south-west or north-west part, the spell never reaches the cloud. | Each cloud's cells are placed with its own table. | tpov_00c2:31e4 (s106) | `cotab-spells.md` §14 |

## Stale pointers and values

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| The remembered spell target | When the remembered target leaves the party (Remove, Load), the program keeps a pointer to the freed record. | The target is forgotten. | DS:6DB5 (s51) | `camp.md` |
| Single-target spells with no target | Spells 10, 12, 14, 26, 28, 37, 43, 56–59 and 62 cast with no target act on a stale creature pointer. | The dice are drawn as in the original (so the random numbers stay in step) and nobody is affected. | DS:6C95 (s53) | `spells-effects.md` |
| Cloak Ready | Readying a cloak calls effect handler 89 with a nil record. | The nil call is skipped (the effect is still added). | 0x11B35 (s53) | `spells-effects.md` |
| Add with an unset count | The first pick in Add reads a party count that was never set. | The party is counted first. | 0x1C9EC (s53) | `start-menu.md` |
| No chosen weapon | 0xBF8A calls 0x2250A with no weapon chosen. | The call is skipped. | 0xBF8A (s53) | `combat-menu.md` |
| Alt-X and a hostile with no map slot | Alt-X zeroes the map's slot count when it meets a hostile with no slot. | That hostile is skipped. | (s51) | `combat-menu.md` |
| The first venue portrait | The shop and temple box draws the head and body last shown in a close-up (DS:49FD / 49FE). Before the first close-up of a session these bytes were never set: they hold whatever memory held when the game loaded, so the box could show a random head and body, or nothing. | They start at 0, 0, as in DOSBox-X and on the Amiga (head 0 alone where the disk has it). | START 0x3379, 0x79E4 (s60, s66) | `view3d.md` |
| Wilderness arena on an unlisted terrain | A wilderness fight on a square whose terrain code the arena's class switch does not list (a few overland squares) builds its river, trees and features from a stale stack byte, which changes with memory layout and earlier dice. | Those squares count as class 0 (open land with no features of their own). | 0xCE75 (s68) | `combat-map.md` |
| The vampire's charm gaze range | The charm gaze sights its target with a range word it never sets. It normally holds a leftover that puts no limit on the range, but when the last character the vampire's target search tested is invisible or blinking the leftover is 0 and the gaze cannot land that turn. | No range limit, every turn. | 0x10AD2, handler 84 (s68) | `spells-effects.md` |
| The AI's spell list | The monster AI can pick a spell that is still pending. Curse's AI has the same fault. | Pending spells are skipped. | (s50); Curse tpov_005a:060b | `spells-effects.md`, `cotab-fight.md` |
| Curse: the Spiritual Hammer is never readied | (Curse.) Spiritual Hammer gives its target a hammer and readies it, but the program puts a copy of the new hammer in the item list and readies the original, which it then throws away: the hammer in the list always stays unreadied, and only the refusal messages of the ready step (hands full, wrong class, slot taken) show. | The hammer in the list is readied when the ready step allows it (the caster's hands, slot and class, as the program tests them). | tpov_0064:0583 (s104) | `cotab-spells.md` |
| Curse: spell 59 on very strong targets | (Curse.) The strength item power (spell 59, Strength 21) asks whether the target would be raised and writes the effect's Strength code only when it is; on a target with Strength 21 or more it still adds the effect, with whatever the stack held as the code, which the Strength recalculation then reads. | The effect carries the code for 21 (so the target keeps its own higher Strength). | tpov_00c2:3fb7 (s106) | `cotab-spells.md` §14 |
| Curse: pending spells when a slot item comes off | (Curse.) Unreadying an item that raised the magic-user spell slots rebuilds the slots and forgets the memorised magic-user spells past them, looking each spell up in the spell table. A spell still being memorised (its id with bit 7 set) indexes past the table's 100 entries into unrelated bytes. Two such ids find a magic-user class there: one at level 20, whose count lands on the routine's own return address so the program continues at the wrong place, and one at level 3, which is forgotten when the character has no third-level slots. All other pending spells are not counted. | No pending spell is counted. | tpov_00af:1b04 (s102) | `cotab-items.md` |
| Dispel Magic and a freed record | Dispel Magic walks the target's effects one by one and reads each one's successor before testing it. When removing an effect runs a handler that also removes the effect after it (Slow Poison's end takes another poison effect with it; a creature that drops loses several effects), the spell goes on to that freed record anyway: it rolls against it, may run its handler a second time and tries to take it out of a list it is no longer in (writing through a null pointer, freeing the memory twice), then follows a link the memory manager has already overwritten. Curse's Dispel Magic has the same walk, and its cloud part reads the next cloud from a cloud record it has just freed. | The walk skips a record that is gone and goes on with the next one still on the creature. | 0x2939D (s107); Curse tpov_00c2:31e4 | `spells-effects.md`, `cotab-spells.md` §14 |
| Curse: Strength on a creature with no class | (Curse.) The Strength spell rolls its gain by the target's classes (magic-user, cleric or thief, fighter). On a monster or NPC with none of them the gain is whatever was left in memory, so the spell can add a random amount. | The creature counts as a fighter: it gains 1d8 (and exceptional Strength above 18). | tpov_00c2:2c5b (s107, s108) | `cotab-spells.md` §14 |
| Curse: Restoration with no class to restore | (Curse.) Restoration picks the class to give the drained level back to; when none qualifies (every class at its race's limit, past level 13 or without a next level) it raises a level at an index left over in memory and sets the experience to 10,000,000. | The hit points come back; no level and no experience change. | tpov_00c2:3d68 (s107) | `cotab-spells.md` §14 |
| Curse: Poison with no last target | (Curse.) The poison spell checks the immunities of the caster's last target; with none it reads a null pointer as that creature. | The immunity check is skipped; the poisonous touch still runs. | tpov_00c2:42d0 (s107) | `cotab-spells.md` §15 |
| Curse: Cloud Kill checks a big creature once per square | (Curse.) Cloud Kill checks each creature under the new cloud once for every square of it the creature covers, so a big creature makes several saving throws against one cloud. Stinking Cloud checks each creature once. | Each creature is checked once. | tpov_00c2:4f95 (s107, s108) | `cotab-spells.md` |
| Curse: Faerie Fire and Charm Monsters lose their last target | (Curse.) The two spells pick targets against a budget and then treat the last target picked as unaffected, meant for the one that went over the budget. They do so however the pick ended (the player leaving the pick, no target left, a budget of 0), so a target within the budget is skipped. | The last target is skipped only when it went over the budget. | tpov_00c2:1b24 (s107, s108) | `cotab-spells.md` |
| Curse: Dimension Door onto a taken square | (Curse.) A creature casting Dimension Door by the computer (a monster, or a party member on Quick or auto magic) always aims at an enemy's square, which is taken. The teleport then leaves the caster in play but off the map, drawn nowhere: no one can attack or aim at it and no later move puts it back, for the rest of the fight. The player's own aim never offers such a square. | A taken square is no target: the computer never chooses Dimension Door and its aim finds none, so no turn or spell is wasted. Should the teleport still meet a taken square, the caster stays where it was. | tpov_00c2:4931, tpov_008d:201c (s110, s111) | `cotab-spells.md` §15 |
| Curse: the paralysing gaze never lands | (Curse.) The paralysing gaze picks its target with the aim of a spell that is not offensive, so the computer's aim takes the gazer itself and the gaze does nothing; its save and its hold are never reached. The stoning gaze, built the same way, picks with an offensive spell and works. | The gaze picks as the stoning gaze does: the target saves against paralysis or is held for 60 minutes. | tpov_00c2:62a4 (s110, s111) | `cotab-spells.md` §10 |
| Curse: the electricity heal | (Curse.) An effect that turns electricity into healing rolls 1d8, ignores the roll and adds 8 hit points with no cap, past maximum and wrapping past 255. | It heals the 1d8 rolled, up to maximum hit points. | tpov_0064:19e1 (s107, s108) | `cotab-spells.md` §10 |

## Screens and input

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Curse: a miscast in a fight looks like a cast | (Curse.) A caster carrying the miscast effect can lose the spell before it is cast. Outside a fight the message routine shows the miscast word it is given; in a fight it ignores that word and shows the ordinary cast line, so the player sees the spell cast and nothing happen. | The fight shows the miscast word too. | tpov_00c2:648d (s110) | `cotab-spells.md` §6 |
| The money amount's stale digits | The amount line is drawn over the old one without clearing it, and Backspace blanks the cell after the last digit. After a Backspace or a number cut to the maximum, old digits stay on screen while the real value is different (maximum 10: type 1, 4, it shows 10; Backspace still shows 10, the value is 1). | The screen shows the real amount. | 0x24F1D (s64, s65) | `camp.md` "Trade" |
| Extended key leftovers | Polling the keyboard with an arrow or F-key waiting takes only half of the key; the other half is read next as a letter (an arrow during a fight's set-up arrives as H, P, K or M). | The whole key is taken. | START 0x8AB2 (s64, s65) | `view3d.md` "Keys while the program is busy" |
| Temple message wiped | The temple question's clear flag erases the priest's message. | The message stays. | (s48) | `shop-format.md` |
| Hall Load marker | A hall Load leaves icon block 0 in marker slot 11. | The slots are reloaded. | (s48) | `training.md` |
| Scroll-list overflows | The scroll list's row counter runs past 49 rows and its 21-byte row buffer overflows. | Not modelled: lists stay within their bounds. | DS:4843 (s50) | `item-format.md` |
| Knock | Knock opens only one face of the door. | Both faces are passable, as Bash and Pick do. | 0x16D13, 0x17438 (s53) | `geo-format.md` |
| Appraise with an empty pack | Keeping an appraised gem or jewel with an empty pack loses it (the count goes down, no item is added). | The gem or jewel becomes the first item. | 0x26AFB, 0x26E4E (s53) | `shop-format.md` |
| The title's lightning | At the original machine speed the title's lightning loop runs too fast to ever show. | The lightning shows (run at the rate where it appears). | (s23) | `start-menu.md` |

## Amiga version

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| The hall's quit question | The Amiga hall's quit question names DOS instead of Workbench. | It names Workbench. | (s48) | `training.md` |
| Rake and hold handlers | The Amiga program's effect handlers 73, 74 and 77 are empty. | The DOS rules apply. | (s48) | `spells-effects.md` |
| Escape in lists | Whether Escape leaves an Amiga list depends on an uninitialised byte (the key before it). | Escape always leaves, as on DOS. | (s61) | `por-art-formats.md` |
| Item names: plural and length | The Amiga's item-naming routine, a translation of the DOS one, gets two things wrong. Its plural test builds the mask of visible name words one bit higher than DOS but keeps DOS's numbers, and one of its tests can never be true, so a stack of two or more (not arrows or other ammunition) whose name shows two of its three words gets the plural letter in the opposite cases from DOS: none where DOS adds one (the record's third and second words shown), one where DOS adds none (the second and first). Its length cut can leave a long name one letter short. | Names are built as on DOS under every art setting. | Amiga hunk 13 +0x3812 (s70) | `item-format.md` |
| The lit list row over the frame | The Amiga list routine lights a row with a bar as long as the row's text after its leading blanks, the trailing space the item-naming routine adds included, and without the window's cut that draws the unlit row. On the Items page a row that fills the window (the ready column and a name of 32 letters, or 30 with the detect-magic mark) is lit one cell into the frame on its right, and when the cursor moves on the unlit row is drawn back only up to the window's edge, so a block of the bar's colour stays on the frame until the page is drawn again. Only the Items page has rows that long; the paged lists' rows are shorter (checked s73). | The bar stops at the window's edge, as on DOS (the row's own last pixels on the frame stay, as the Amiga draws them). | Amiga hunk 13 +0x30DE, +0x32A4 (s71, s73) | `por-art-formats.md` |
| Long names in the shop's Buy list | The Amiga builds each Buy row by writing the item's name over 30 blanks that hold the price at their right end, with no limit on the name's length. A name that fills the 30 cells and one more (the space the item-naming routine adds counts) runs past the row's end into the price's own digits kept just after it in memory: with one character over, the whole price follows the name; with more, the first digits are covered and only the last ones show, a wrong price (a 32-letter sword priced 3500 shows 00). | The row is DOS's: the name cut at 30 characters over the price, under every art setting. | Amiga hunk 22 +0x531E (s72) | `shop-format.md` |

## Curse of the Azure Bonds (character transfer)

The character manager applies Curse of the Azure Bonds' own rules when it moves a Pool of Radiance character into
that game. Addresses are offsets in the CotAB DOS v1.3 program (GAME.OVR overlay units, `cotab-por-import.md`).

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Imported Strength | The import compares the permanent Strength with the race's limit on exceptional Strength (a percentage) and, when it is lower, stores that limit as the Strength: a male human's permanent Strength becomes 100, a male dwarf's 99, a female human's 50 (halflings, with no exceptional Strength, are spared). The screens show the unchanged current Strength, so it lies hidden. | The store is skipped: Strength stays as clamped to the race's limits (the percentage is capped at its limit: "Exceptional Strength over Curse's limit" below). | tpov_00a1:193D (s74) | `cotab-por-import.md` |
| Thief skills +7 | The thief-skill routine adds a local value that only an item with special 0xB ever sets. On the import and on every load that slot still holds the saving-throw routine's last loop counter, 7, so every thief skill not floored to 0 comes out 7 points high. | The value is 0: thief skills are the table sums (base, race, Dexterity). The DOS game adds the 7 again whenever it loads a character, so a character exported to the DOS game shows the higher numbers there. | tpov_00fe:0aea (s74) | `cotab-por-import.md` |
| Curse FIX's capacity | (Curse, ported as the camp's FIX option.) The FIX rest time is shortened when the party misses less HP than its clerics could cure, but the cure capacity starts from a stack word the program never sets: in DOS it holds 14 (the count of the copy just before), so FIX rests shorter than meant (DOSBox-X: 10 HP missing, one cleric with 5 first-level slots: 1:20 instead of 2:40). | The capacity starts at 0. | tpov_009d:20ed (s75) | `cotab-fix.md` |
| Curse FIX's stale slot times | A member who cannot cast (not okay) after a cleric re-uses that cleric's slot times, so the cleric's capacity is counted twice and the rest gets shorter. | A member who cannot cast counts nothing. | tpov_009d:20ed (s75) | `cotab-fix.md` |
| Exceptional Strength over Curse's limit | The import's cap on the exceptional Strength percentage went to the wrong field (the Strength slip above), so a Pool of Radiance percentage comes in uncapped even where Curse's race limit is lower (a half-elf's 18/99 stays 18/99; creation never rolls above the limit). | With the Strength fix, the percentage is capped at the race's limit as creation caps it (a half-elf's 18/99 becomes 18/90), and the transfer says so. | tpov_00a1:193D, creation tpov_00a7:192a (s80) | `cotab-por-import.md` |
| Thief-skill bonus of a special item | An item with special 0xB raises the first two thief skills (to a higher level's values, or +5 when the thief is that high already). The routine keeps that bonus in its local for the six skills after them, so a high-level thief gets +5 on every skill. | The bonus applies to the first two skills only; the others get the plain sums. | tpov_00fe:0aea (s80) | `cotab-por-import.md` |
| Stats of an unreadied item | On every load the class recalculation unreadies items the character's classes cannot use, but only after the stats were computed with them, so the saved character keeps the item's hands, to-hit and damage, and the next load changes them again. | After an unready both recalculations run again: the stats leave the item out and loading the saved character changes nothing. | tpov_00fe:03c6 after tpov_00ed:0c20 (s80) | `cotab-por-import.md` |
| Racial abilities of a saved-game member | The import looks for PoR's effect file under the character's name (`NAME.SPC`, the roster file's name). A member of a PoR saved game has its effects in `CHRDATxn.SPC`, which is never read, so it arrives without its racial abilities (dwarf and gnome attack and save bonuses, elf resistance…). | The racial effects are taken from the character itself, wherever it came from (the same records the roster file would give). | tpov_00a1:22a0 (s74) | `cotab-por-import.md` |

| Hillsfar import: items lost | Merging a Hillsfar character into a Curse roster character that Hillsfar gave charged items (chime, wand, ring, potions): the new items go in, but the character's own items are chained after a leftover copy of the last one and lost (DOSBox-X: 4 Hillsfar items written, the 2 own ones gone). | The character keeps its own items, after the Hillsfar ones. | tpov_00a1:22a0 (s80) | `hillsfar-import.md` |
| Hillsfar import: racial abilities | Merging a Hillsfar character into a Pool of Radiance character reads no effect file, so a dwarf, gnome, elf, half-elf or halfling arrives without its racial abilities (DOSBox-X: an elf and a dwarf, no effects written). | The PoR character's racial effects are kept. | tpov_00a1:22a0 (s80) | `hillsfar-import.md` |
| Hillsfar import: effects of a new demi-human | A new dwarf, gnome, elf, half-elf or halfling made from a Hillsfar character gets its racial effects, but an effect file of the same name beside it is chained to an unset pointer and lost (DOSBox-X: effect 18 in `DWARFX.FX`, only the racial effects written). | The file's effects are kept after the racial ones. | tpov_00a1:22a0 (s80) | `hillsfar-import.md` |
| Hillsfar import: not okay | Merging a Hillsfar character into a character that is not okay (dead, unconscious…): the training refuses it with its message but never says it is done, so the program asks again for ever (DOSBox-X: the message stays, no key gets out). | The import is refused with a message. | tpov_00a7:4d07 (s80) | `hillsfar-import.md` |

Tests: `HillsfarImportTests.DefaultsFixTheBugs`, `NotOkayIsRefused`, `FaithfulImportMatchesTheProgram` (the Hillsfar
rows); `CotabCharacterTests.TransferFixesTheBugs` (the three fixes), `StrengthFixCapsTheExceptionalPercentage`,
`FixedLoadKeepsTheSpecial0BBonusOnSkillsOneAndTwo`, `FixedLoadIsStableAfterAnUnready`, `PorImportMatchesTheProgram` and
`LoadRecalculationMatchesTheProgram` (all kept: the
program's own bytes).

**Curse ECL.**

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| CHKPARTY's selector | CHKPARTY takes its selector minus 0x7FFF, so the view cells of the thief skills ($7CA5–$7CAC) and of the current movement ($7D1B) never match, and the one shipped use, the pick-pocket check of ECL4 block 32 (`CHKPARTY [$7CA5]`, then `COMPARE [$7F79], #0`), writes nothing: the event then reads whatever $7F79 held. Only $80A4–$80AB and $809E, which no script names, select the fields. | The view cells also select their fields (as PoR's $6BA7 / $6C1B do): $7CA5 + i the thief skill i (record 0xEA + i), $7D1B the current movement (0x1A5). The program's own selectors still work; anything else still writes nothing. | tpov_003c:1454, OVR 0x1D5D (s88; fixed on the user's decision) | `cotab-ecl.md` §5a |
| Curse Knock | As in Pool of Radiance, Knock clears the spell slot but sets no face, so the door stays locked in the map behind the party. | Both faces are passable, as Bash and Pick do (the Pool of Radiance fix applied to Curse). | tpov_0099:0720, tpov_0099:0b80 (s92) | `cotab-ecl.md` §7 |
| Curse effect 54 | Effect 54's handler (fire: save + 2; cold: damage doubled when the save failed) tests the wrong cell for the failed save: DS:5D0B, a flag only the save-game, camp and new-game code write, where its twin effect 50 tests the saving throw's result DS:6FC2. So cold damage on a carrier of effect 54 doubles or not by whether the game was saved, not by the save. | Cold damage doubles when the save failed, as effect 50 does for fire. | tpov_0064:1243 (s89) | `cotab-ecl.md` §5a |

Tests: `CotabPartyOpcodeTests.ChkParty_view_cell_selectors_read_their_fields`; `CotabPartyProgramTests` keeps the
program's result for every other selector. `CotabEffectHandlerTests.Save_class_elements` (effect 54). `CotabDoorProgramTests` keeps the program's Knock (slot cleared, no face); the faces are set by `AreaLoop`.

**Curse fight.**

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| An attacked creature off screen faces away | When a creature attacked fewer than twice this turn (and not from behind) turns toward its attacker, the program first stores the opposite direction and leaves the right one to the icon drawing, which runs only when the creature is on screen. A defender off screen keeps facing away from its attacker, so the next attacker from that side may count as behind it (rear armour class, backstab). | The defender always faces its attacker, as it does on screen. | tpov_008d:19db (s102) | `cotab-fight.md` "The attack" |

Tests: `CotabAttackProgramTests.Attack_matches_the_program` (the program's other bytes, with the facing turned back
for the off-screen cases).

**Curse shop and temple.**

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Plain shops charge a leftover number | Buy works out the price only for the price classes 1, 2, 4, 8, 32, 64 and 128; in any other shop (16, the plain shops of the first town) it charges whatever word the shop menu's call left on the stack, while the list shows the item's value (under emulation: 15 gold for every item). | The price shown is charged. | tpov_0048:0474 (s104) | `cotab-shops.md` |
| Heal takes hit points away | The temple's Heal restores max HP minus 1d4 minus current HP as a byte; within 1d4 of full HP (or above it) the number wraps and the member ends at max HP minus the die. | Nothing is lost: the heal is 0 then. | tpov_0042:043b (s104) | `cotab-shops.md` |
| Heal's disease cure without the lock | Heal removes the diseases without the effect lock the disease cure sets, so two disease effects put themselves straight back and do their harm. | The lock is set around the removals, as the disease cure does. | tpov_0042:043b (s104) | `cotab-shops.md` |
| Raise Dead's max HP | As in Pool of Radiance: the lost point of Constitution takes max HP minus rolled HP divided by a per-class sum, which matches no rule of the game. | Max HP loses what the point gave by Curse's own Constitution rule (the s61 decision for Pool of Radiance). | tpov_0042:0636 (s104) | `cotab-shops.md` |
| Raise Dead's lost Constitution comes back | Raise Dead lowers only the current Constitution; the permanent score stays, so the next recalculation of Constitution (an item or effect that changes it) gives the point and its hit points back. | The permanent Constitution drops by one too. | tpov_0042:0636 (s105) | `cotab-shops.md` |
| Neutralize Poison | As in Pool of Radiance: one record of each poison effect is removed and a handler can clear the lock halfway. The spell Neutralize Poison does the same. | Every record goes, the lock set again before each (the s51 fix), at the temple and for the spell. | tpov_0042:088b (s104), tpov_00c2:41da (s106) | `cotab-shops.md`, `cotab-spells.md` |

Tests: `CotabVenueProgramTests` (the program's way under emulation, and each fix).

**Curse spells.**

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Cone spells skip creatures | On the cone's middle line, once a big creature has been met on two squares, nobody further along the line is caught (Fear, Cone of Cold, one item power). | Every creature on the line is caught. | tpov_00c2:17cf (s106) | `cotab-spells.md` |
| Cone spells' sides | With no creature on the cone's middle line, the cone widens in a direction left over from earlier work. | It widens along the middle line's direction. | tpov_00c2:17cf (s106) | `cotab-spells.md` |
| Cone spells' reach | The cone's line of sight is cut short by a limit the cone never sets, a number left over from earlier work: for a monster's cast (and the rays' Fear) it is 0, so the line stops after its first step; for the breaths it is whatever was left before the monster's turn. | The line of sight has no limit of its own (the cone's length bounds it). | tpov_00c2:17cf → tpov_011c:03f1 (s112) | `cotab-spells.md` §15 |
| Restoration past the experience table | Restoring a drained level of a level 12 or 13 cleric or magic-user reads the bytes after the experience table as the next level's experience, so the character goes up to level 13 or 14, past anything the game allows. | No class past the table's last level (12) gains a level; the hit points still come back. | tpov_00c2:3d68 (s112) | `cotab-spells.md` §14 |
| A cloud over a body in the map's corner | A party member's body that later moves leaves an empty entry in the body list that reads as square (0, 0) with no floor; a stinking cloud or cloudkill over a body lying on (0, 0) may take that entry, and the square has no floor once the cloud is gone. | Empty body entries are skipped. | tpov_00c2:27eb, tpov_00c2:4f95 (s112) | `cotab-spells.md` Open |
| Entangle's duration | The spell asks for the duration of the wrong number, past the end of the spell table, so the effect lasts 24 minutes or, for most casters, a number left over from other work (hundreds of minutes). | Entangle lasts its own duration. | tpov_00c2:46bb (s106) | `cotab-spells.md` |

Tests: `CotabSpellProgramTests` (`High_routines_match_DS_72BA` the program's way, `Neutralize_poison_removes_every_poison_record_with_the_fix`, `Entangle_lasts_its_own_duration_with_the_fix`, `Restoration_past_the_experience_table_gives_no_level_with_the_fix`, `Cone_lists_the_creature_behind_a_big_one_with_the_fix`).

## Pools of Darkness (camp FIX, POOLS choice)

The CAMP FIX option's POOLS choice ports PoD's FIX onto PoR's camp (`cotab-fix.md` "PoD's FIX"). Addresses are
offsets in the PoD DOS v1.10 program (GAME.OVR overlay units, Ghidra project `pod110`).

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| FIX's pool starts at the capacity | The word that holds the cure capacity (9 per Cure Light Wounds slot, 17 / 27 / 50 for the higher cures), used to shorten the rest, is also the pool the cure dice are added to and the HP are handed out from; nothing clears it in between, so each slot heals its capacity on top of its dice (a Cure Light Wounds slot 10–17 HP instead of 1d8; DOSBox-X: 3 Cure Light Wounds dice, at most 24, healed 29). Curse kept the two apart. | The pool starts at 0 before the dice: a slot heals 1d8, as Curse's. | tpov_006b:2737 / :1a4e (s80) | `cotab-fix.md` |
| Cure Blindness on the wrong character | The cure step finds a blind party member but removes the blindness of the current character (DS:9CEE) and names that character in the sight-restored message: the blind member stays blind, and whoever is current loses a blindness it may not have (DOSBox-X: "BINKY regains sight" for a blind CLARISSA, who stayed blind). | The blind member is cured and named. | tpov_006b:2569–259c (s80) | `cotab-fix.md` |
| Remove Curse misses the curse | The cure step picks members with effect 0x24 and calls the remove-curse routine (tpov_00bb:3336), which removes effect 0x2B and uncurses an item instead: the member gets the curse-lifted message and keeps 0x24 (DOSBox-X: PAINE still carried 0x24 in the save written after FIX). | The curse the step looked for (PoR's Bestow Curse 0x24) is removed, through PoR's remove-curse routine. | tpov_006b:24eb–2509 (s80) | `cotab-fix.md` |
| Cure Blindness never spent | Every other cure lowers its spell count after a cure; Cure Blindness never does, so one memorisable slot cures every blind member (were the cure on the right member). | One cure per spell. | tpov_006b:25a1 (s80) | `cotab-fix.md` |

Tests: `CampCareTests.Pools_fix_on_the_party_of_the_dosbox_run`, `CampFixTests.Pools_heals_the_dice_only_and_cures_blind_and_cursed_members`, `CampFixTests.Pools_cures_only_as_many_as_it_has_spells_and_the_second_round_casts_the_rest`.

## Secret of the Silver Blades (difficulty option)

The DIFFICULTY option (`qol-plan.md` lane G) ports SotSB's level onto PoR's fights. Addresses are offsets in the
SotSB DOS v1.3 program (GAME.OVR overlay units, `sotsb-difficulty.md`).

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Scaled HP past 255 | LOADMON scales a hostile monster's maximum and current HP by (level + 2) / 4 and keeps only the low byte of the result. At ADEPT a monster of 205 HP or more, at CHAMPION one of 171 or more, comes out with far fewer HP (CHAMPION: 200 gives 44, 171 gives 0 and then 1). No shipped SotSB monster has more than 135 HP, no PoR monster more than 110, so it never shows in either game. | The result stops at 255. | tpov_0050:04b9, :04e1 (s75) | `sotsb-difficulty.md` |

Test: `DifficultyTests.Scaling_matches_SotSB_LOADMON_with_the_wrap_fixed` (the program's own wrap checked, the port's cap).
