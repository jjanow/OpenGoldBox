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
| Fleeing at Stojanow Gate | Fleeing from either fight at Stojanow Gate (the bugbears behind the gate, or the charge from the far tower) sends the party to the area outside (script 6), but the gate's script never switches to that script's disk: the loader looks for it in the wrong file and shows its loading message forever. | The script is loaded from its own disk and the party arrives outside. | NEWECL at script 9 $A5A0, loader 0x7814 (s171) | `ecl-format.md` "Verification" 6 |
| Dispel Magic on an animated creature | Dispel Magic (cleric or magic-user) cast on a creature raised by Animate Dead that is still standing, when the roll takes away its Animate Dead effect: the creature collapses, the program frees that effect's record twice and stops with "Runtime error 204", as with the wild boar. | The creature collapses dead and the spell goes on. | 0x2939D → 0x2AF10, handler 32 0xF776 → 0xECB3 → 0x2BEF4 (s173, P; the boar's mechanism, D there) | `spells-effects.md` "Removal" |
| The wild boar double free | A wild boar revived in a fight and still in play when its revive effect runs out: the program frees its record twice and stops with "Runtime error 204". | The boar dies and the fight goes on. | 0x2AF10 (s39) | `combat-menu.md` |
| Long text hang | The text routine loops forever on a string of 255 or more characters. | The text is drawn. | START 0x77F8 (s48) | `ecl-format.md` |
| Items page endless loop | With a stale item count (an empty list, a count above 0) the Items page loops forever. Curse's and PoD's Items pages have the same fault. | The page is left. | 0x21FB1 (s51); Curse tpov_00af:1583; PoD tpov_00aa:1067 (s181) | `camp.md`, `cotab-items.md`, `pod-town.md` |
| Sound suspend hang | Turning sound back on (Ctrl-S) while a sound is inside its auto-stop bracket leaves the timer interrupt chained to itself: the game freezes at the next tick. | No hang. | START 0x8C5B (s64, s65) | `sound.md` section 2.1 |
| Curse FIX's divide error | (Curse, ported as the camp's FIX option.) The rest time is divided by the cure capacity over the missing HP taken as a byte; when that quotient is 256, 512… the byte is 0 and the program stops with a divide-by-zero error. | The rest time is left undivided. | tpov_009d:2242 (s75) | `cotab-fix.md` |
| Curse effect 0x8D's divide error | (Curse.) When effect 0x8D leaves a creature, its handler divides a sum of two level bytes minus 1 by 5 as an unsigned number; with both levels 0 the sum is negative and the program stops with a divide error. | The division is signed: the result is 1. | tpov_0064:2923 (s107) | `cotab-spells.md` section 10 |
| Curse's self-removing effect handler | (Curse.) The effect removal runs a flagged record's handler before it unlinks the record and has no stack check; a handler that removes the first record of its own id again (the lightning breath 0x58 ignores the removal flag and does) finds the same record and recurses until the stack overflows. The shipped game never sets the flag on such a record (no monster carries 0x58, and Confusion adds 0x23 without it; s112): only a module's edited monster data can. | The nesting stops at a depth of 32 (the innermost call skipped). | tpov_00e3:010a, tpov_00c2:5a5d (s110) | `cotab-spells.md` section 10 "Nested handlers" |
| Experience shared by nobody | (PoR, Curse and CoK.) When the party wins a fight but every member counts as out of play (each one out of the fight or animated), the experience is divided by the party size minus those members, which is 0, and the program stops with run-time error 200. | The share is 0: nobody gains experience, the loot step goes on. | GAME.OVR 0x557E (PoR, s173); tpov_0045:0355 (Curse, s104); CoK tpov_0047:0037 (s220) | `combat-format.md`, `cotab-after-combat.md` |
| Level drain on a creature with no class levels | Handlers 85 and 86 (the level-draining touch) divide the victim's maximum hit points by the sum of its eight class levels; a victim whose class levels are all 0 makes that a division by 0, and the program stops with run-time error 200. | The drain takes no hit points for that level and goes on with the rest of the routine. | GAME.OVR 0x10D7D (s173) | `spells-effects.md` |
| Empty wall slot with the castle flags | A script that empties a wall slot (LOADPIECES 255) while both wall-set flags $49E7 / $49E8 are set hands the 255 to the wall-set loader, which finds no such set and stops the game with a fatal load error. No shipped script does this. | The slot is marked empty, as without the flags. | handler 0x19BA (s68) | `ecl-format.md` |
| PoD: long text hang | (PoD, as PoR's long text hang.) The text-window print loops forever when a word ends at character 255 (its byte counter wraps). | The word ends and the text is drawn. | PoD root:4c88 / root:4bd3 (s176) | `pod-art.md` section 8 |
| PoD: Buy with an empty stock | (PoD.) A shop whose stock list is empty hands Buy no item: the list returns at once with nothing picked, and Buy reads the price and name of an item at memory address 0, tries to buy it, and does the same again on every pass without waiting for a key. | Buy is left. | PoD tpov_0052:0484 (s182) | `pod-town.md` section 17 |

## Numbers that wrap or go wrong

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Take's maximum | The most coins you can take is cut to the low 16 bits of the pool, and taking can wrap the coin and weight words past 65535. | The maximum is the smaller of the pool, the room left in the coin word and the room left in the weight word. | (s48, s50); CoK the same (`tpov_00b3:0d01` asks for at most the pool's low word, `:0a81` adds unchecked; `CokShop.TakeMaximum`, s222) | `shop-format.md`, `cok-items.md` section 13 |
| Money Trade's weight | Trading coins to another member adds the coins' weight back to the giver. | The giver's weight goes down. | 0x250D5 (s42) | `camp.md` |
| Hall's empty Learn list | When a magic-user level rises in the training hall and no spell is left to learn, the hall sets the maximum hit points to 1 before adding the level's gain. | Nothing is written; the maximum keeps its value plus the gain. | GAME.OVR 0x1C823 onwards (phase 6) | `training.md` |
| Raise dead's maximum HP | The Constitution adjustment uses the wrong division and a Constitution-14 slip, so the new maximum HP is off. | Maximum HP loses the hall's Constitution bonus for the old Constitution minus that for the new, per level. | 0x4A87 (s61) | `shop-format.md` |
| Constitution bonus out of range | Effect handlers 90 / 97 with Constitution below 4 or above 20 add whatever is left on the stack. Curse's 0x61 has the same fault. | Below 4 adds 0, above 20 adds +5. | (s50); Curse tpov_0064:1e42 | `spells-effects.md`, `cotab-spells.md` section 10 |
| The clock's minute slip | The time of day keeps only the low 16 bits of minutes × 6000, so the clock jumps back about 10 minutes at minutes 11, 22, 33, 44 and 55 of each hour. A wait across such a moment runs about 10 minutes longer unless a key ends it; the end game reads no key, so a few end games in a hundred freeze on one frame for about 11 minutes. Sounds across it stop a tick early. | Waits and sounds last their set time whatever the time of day. | START 0x7CCF, 0x8AE0 (s64, s65) | `start-menu.md` "The waits", `training.md` "End game", `sound.md` section 2.1 |

## Poison and the effect lock

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Temple poison cure | The cure's handler clears the effect lock partway, so a second poison record survives and can kill the character during the paid cure. | Every poison record is removed with the lock held. | 0x4CC8 (s51) | `shop-format.md` |
| Neutralize poison (spell 58) | The same lock fault: a second poison record kills the target. | Every poison record is removed under the lock. | 0x29E65 (s51) | `spells-effects.md` |

## Fight rules

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| The blow on a helpless creature with more than 250 hit points | (All games that keep the damage in a byte: PoR, Curse, SotSB, CoK.) An attack on a sleeping or held creature deals its hit points + 5, meant to kill. The sum is kept in one byte, so at 251 to 255 hit points it wraps to 0 to 4 and the creature stays up. No shipped monster has that many. | The whole number is dealt and the creature goes down. | `FightRules.RollAttacks` (PoR 0x13C54), `Fight.Cotab.cs`, `Fight.SotsbAttack.cs`, `Fight.CokAttack.cs` (s233) | `wide-hp.md` section 7 |
| Attacks gained by a View / Items visit | After the character has attacked this round (combat record +8 = 1), the attacks-left routine run after every View or Items visit in a fight sets attacks left to the raw base-rate byte 0xA1 (counted in half attacks, read as whole attacks) whenever the new count is not below the attacks left, or with a ranged weapon, or for melee at twice the attacks left or more. So killing with the first swing and opening and closing View, or readying a bow, gives more attacks than were left: a 3/2 fighter on an odd round with 1 left gets 3. | Once the character has attacked, a View / Items visit or a weapon swap keeps or lowers the attacks left, never raises them: the smaller of the count the routine computes for the weapon now in hand (after the ammunition limit) and the attacks left before the visit; the raw 0xA1 is never taken (with a high rate of fire and a low 0xA1 it also took attacks away: a weapon whose rate of fire is 12 halves, say darts at the PoR table's 6 doubled by an effect of trigger 0x12, with 5 left, became 2). Before the first attack the new weapon still gets its full count; the ammunition limit still applies. Attacks per round come only from the character (0xA1) and the weapon's own rate. | 0x1351E (user, s86) | `combat-format.md` "Attacks left" |
| Curse: a former cleric's turn undead | (Curse.) Turn undead adds the old cleric level of a human dual-class to the cleric level to pick the table column, but for a sum of 1–8 it then takes the current cleric level alone: a former cleric (cleric level 0) reads column 0, which is the row before's last column, and a cleric with both levels turns with the current one only (sums of 9 and up use the sum). | The column is the sum, as for 9 and up. | tpov_008d:1228 (s102) | `cotab-fight.md` "Turn undead" |
| Curse's cloud caster | (Curse.) When a creature that moved into a stinking cloud gets its effect, the program looks up which cloud it stands in to make that cloud's caster the acting creature, but it pairs each cell's "clouded" flag with the next cell's direction. A cloud partly blocked by walls can then be missed (the first creature in the list acts instead) or found on a square it does not cover. | Each flag goes with its own cell. | tpov_00e3:0e47 → :0d03 (s104); SotSB the same: tpov_0145:0c52 → :0b15 reads DS:34A0 + i against the clouds' DS:349F + i (run under emulation s161); CoK the same: tpov_00db:0dc3 → :0c95 reads DS:2092 + i (run under emulation s221, cok_d3_oracle.py) | `cotab-fight.md` "The step", `sotsb-party.md` section 4b |
| Curse: Mirror Image's images last far too long | (Curse.) Curse's Mirror Image keeps the number of images in the top half of its effect's byte and the caster's level in the bottom half (for Dispel Magic). Each image lost takes 1 off the whole byte, so it eats the level first and an image goes only after about 16 absorbed attacks; the effect ends only when the byte reaches 0. | Each absorbed attack takes one image away; the effect ends with the last image. | tpov_0064:073f (s106) | `cotab-spells.md` section 14 |
| Curse: Dispel Magic misses part of a cloudkill | (Curse; SotSB's Dispel Magic `tpov_0113:3337` reads the same table for its cloudkill list: the same bug, the same fix, s156.) Dispel Magic tests the clouds on and around the aimed square, but it places the cells of a cloudkill (the 3 × 3 cloud) with the stinking cloud's table read on past its end, so only the centre, north, north-east, east, south-east and south cells count: aimed at the west, south-west or north-west part, the spell never reaches the cloud. | Each cloud's cells are placed with its own table. | tpov_00c2:31e4 (s106) | `cotab-spells.md` section 14 |
| SotSB: the Spiritual Hammer is never readied | (SotSB.) Spiritual Hammer gives its target a hammer and is meant to ready it when the target holds no weapon, but the search for the new hammer steps one item past it before it stops, and the hammer is always the last item: nothing is readied, and the hammer stays in the pack. (Curse's version has a different bug with the same result.) | The hammer is readied when the target holds no weapon. | tpov_00a4:080a (s156) | `sotsb-party.md` section 6 |
| CoK: the Spiritual Hammer is never readied | (CoK.) Spiritual Hammer (effect id 23) gives its target a hammer and means to ready it when the target holds no weapon, but the second search steps one item past the new hammer, which is always the last item: nothing is readied (SotSB's bug, already in CoK). | The hammer is readied when the target holds no weapon (`CokSpiritualHammer`); `CokHammerAsProgram` keeps the program's way for the oracle test. | tpov_0065:07b5 (s222) | `cok-effects.md` |
| SotSB: who mourns a character dead of old age | (SotSB.) When a character dies of old age after a fight, the closing page counts the party members who see it, but the count starts from whatever the memory held, so the page can say nobody saw it, name one mourner, or describe the whole party grieving, whatever the party. | The count starts at 0. | tpov_0089:0387 (s156) | `sotsb-party.md` section 6 |
| SotSB: the body under an ending cloud | (SotSB.) A body on the combat map shows one of two square types, 0x1C for a petrified creature and 0x1E otherwise (`tpov_018b:0deb`). When a cloud ends over a body, the cloud handlers give the square back its body type, but they test the status of the creature whose cloud ended (the caster) instead of the body's: a petrified body comes back as an ordinary one, and every body under the cloud comes back as a petrified one while the caster is petrified. The two types cost differently to cross. | The square gets the body's own type (the last body listed on it). | tpov_00a4:1225, :33d5 (s156) | `sotsb-party.md` |

## Stale pointers and values

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| CALL $6803 on a freed picture set | (Curse.) The call draws the picture set's current frame without testing the count. Freeing a set zeroes its table, index included, and entry 0 is not a frame: its pointer is made of the two words before the frames, the segment of the third sky picture and the count / index word, so the first call after a free draws a "picture" read from low memory at 0000:that segment. No shipped script calls $6803 without a set (only the demo's script 82 does, after PICTURE 29). Run s127 in DOSBox-X (a test save's `CALL [$6803]` at Load): the whole screen is overwritten with black and white dashes for 2.45 s and the program hangs. | Nothing is drawn; the index goes to the first frame and the pause is taken. | tpov_003c:2f23, tpov_0110:0556 (s125) | `cotab-ecl.md` section 7 |
| The remembered spell target | When the remembered target leaves the party (Remove, Load), the program keeps a pointer to the freed record. | The target is forgotten. | DS:6DB5 (s51) | `camp.md` |
| Single-target spells with no target | Spells 10, 12, 14, 26, 28, 37, 43, 56–59 and 62 cast with no target act on a stale creature pointer. | The dice are drawn as in the original (so the random numbers stay in step) and nobody is affected. | DS:6C95 (s53); CoK id 28 the same: tpov_00ba:2877 calls handler 0x17 on DS:6FEB's first slot (s221) | `spells-effects.md` |
| Cloak Ready | Readying a cloak calls effect handler 89 with a nil record. | The nil call is skipped (the effect is still added). | 0x11B35 (s53) | `spells-effects.md` |
| Add with an unset count | The first pick in Add reads a party count that was never set. | The party is counted first. | 0x1C9EC (s53) | `start-menu.md` |
| No chosen weapon | 0xBF8A calls 0x2250A with no weapon chosen. | The call is skipped. | 0xBF8A (s53) | `combat-menu.md` |
| Alt-X and a hostile with no map slot | Alt-X zeroes the map's slot count when it meets a hostile with no slot. | That hostile is skipped. | (s51) | `combat-menu.md` |
| The first venue portrait | The shop and temple box draws the head and body last shown in a close-up (DS:49FD / 49FE). Before the first close-up of a session these bytes were never set: they hold whatever memory held when the game loaded, so the box could show a random head and body, or nothing. | They start at 0, 0, as in DOSBox-X and on the Amiga (head 0 alone where the disk has it). | START 0x3379, 0x79E4 (s60, s66) | `view3d.md` |
| Wilderness arena on an unlisted terrain | A wilderness fight on a square whose terrain code the arena's class switch does not list (a few overland squares) builds its river, trees and features from a stale stack byte, which changes with memory layout and earlier dice. | Those squares count as class 0 (open land with no features of their own). | 0xCE75 (s68) | `combat-map.md` |
| The vampire's charm gaze range | The charm gaze sights its target with a range word it never sets. It normally holds a leftover that puts no limit on the range, but when the last character the vampire's target search tested is invisible or blinking the leftover is 0 and the gaze cannot land that turn. | No range limit, every turn. | 0x10AD2, handler 84 (s68) | `spells-effects.md` |
| The AI's spell list | The monster AI can pick a spell that is still pending. Curse's AI has the same fault. | Pending spells are skipped. | (s50); Curse tpov_005a:060b | `spells-effects.md`, `cotab-fight.md` |
| Curse: the Spiritual Hammer is never readied | (Curse.) Spiritual Hammer gives its target a hammer and readies it, but the program puts a copy of the new hammer in the item list and readies the original, which it then throws away: the hammer in the list always stays unreadied, and only the refusal messages of the ready step (hands full, wrong class, slot taken) show. | The hammer in the list is readied when the ready step allows it (the caster's hands, slot and class, as the program tests them). | tpov_0064:0583 (s104) | `cotab-spells.md` |
| Curse: spell 59 on very strong targets | (Curse.) The strength item power (spell 59, Strength 21) asks whether the target would be raised and writes the effect's Strength code only when it is; on a target with Strength 21 or more it still adds the effect, with whatever the stack held as the code, which the Strength recalculation then reads. | The effect carries the code for 21 (so the target keeps its own higher Strength). | tpov_00c2:3fb7 (s106) | `cotab-spells.md` section 14 |
| Curse: Cure Disease ends a hot Fire Shield | (Curse.) Cure Disease is PoR's routine copied with PoR's effect ids: it removes Cause Disease, the disease pair and effect 0x32 with its 0x39. In PoR 0x32 is the mummy's rot; in Curse it is the hot half of Fire Shield (0x39 the engulf special), and no Curse monster gives rot. Cast on a creature under a hot Fire Shield, it ended the shield's hot half with the effect's message. | Curse's Cure Disease leaves 0x32 and 0x39 alone (PoR's is unchanged). | tpov_00c2:30dc → :3037 (s127) | `cotab-spells.md` section 7 |
| Curse: pending spells when a slot item comes off | (Curse.) Unreadying an item that raised the magic-user spell slots rebuilds the slots and forgets the memorised magic-user spells past them, looking each spell up in the spell table. A spell still being memorised (its id with bit 7 set) indexes past the table's 100 entries into unrelated bytes. Two such ids find a magic-user class there: one at level 20, whose count lands on the routine's own return address so the program continues at the wrong place, and one at level 3, which is forgotten when the character has no third-level slots. All other pending spells are not counted. | No pending spell is counted. | tpov_00af:1b04 (s102) | `cotab-items.md` |
| Dispel Magic and a freed record | Dispel Magic walks the target's effects one by one and reads each one's successor before testing it. When removing an effect runs a handler that also removes the effect after it (Slow Poison's end takes another poison effect with it; a creature that drops loses several effects), the spell goes on to that freed record anyway: it rolls against it, may run its handler a second time and tries to take it out of a list it is no longer in (writing through a null pointer, freeing the memory twice), then follows a link the memory manager has already overwritten. Curse's Dispel Magic has the same walk, and its cloud part reads the next cloud from a cloud record it has just freed. | The walk skips a record that is gone and goes on with the next one still on the creature. | 0x2939D (s107); Curse tpov_00c2:31e4 | `spells-effects.md`, `cotab-spells.md` section 14 |
| Curse: Strength on a creature with no class | (Curse.) The Strength spell rolls its gain by the target's classes (magic-user, cleric or thief, fighter). On a monster or NPC with none of them the gain is whatever was left in memory, so the spell can add a random amount. | The creature counts as a fighter: it gains 1d8 (and exceptional Strength above 18). | tpov_00c2:2c5b (s107, s108) | `cotab-spells.md` section 14 |
| PoD: Strength on a creature with no class | (Pools of Darkness.) The same as Curse's: the Strength spell rolls its gain by the target's magic-user, cleric / thief or fighter / paladin / ranger level; with none of them the gain is whatever was left in memory. | As Curse's fix: the creature counts as a fighter (1d8, exceptional Strength above 18). | tpov_00bb:2b20 (s176) | `pod-spells.md` section 5 |
| Restoration with no class to restore | Restoration gives a drained level back to the class with the lowest next threshold; when none qualifies (a single class at its race's limit or at its top level, or a monster) it adds 1 to a byte picked by a number left over in memory (on every path seen, the gender: a male becomes female, a female shows a coin name) and sets the experience to 10,000,000. | The hit points come back; no level, gender or experience change. | 0x29C5B (s22, fixed s171) | `spells-effects.md` "Restoration at the race limit" |
| Curse: Restoration with no class to restore | (Curse.) Restoration picks the class to give the drained level back to; when none qualifies (every class at its race's limit, past level 13 or without a next level) it raises a level at an index left over in memory and sets the experience to 10,000,000. | The hit points come back; no level and no experience change. | tpov_00c2:3d68 (s107) | `cotab-spells.md` section 14 |
| Curse: Poison with no last target | (Curse.) The poison spell checks the immunities of the caster's last target; with none it reads a null pointer as that creature. | The immunity check is skipped; the poisonous touch still runs. | tpov_00c2:42d0 (s107) | `cotab-spells.md` section 15 |
| Curse: Cloud Kill checks a big creature once per square | (Curse; SotSB's Cloud Kill `tpov_0113:4f39` is the same code, the same bug, the same fix: s155.) Cloud Kill checks each creature under the new cloud once for every square of it the creature covers, so a big creature makes several saving throws against one cloud. Stinking Cloud checks each creature once. | Each creature is checked once. | tpov_00c2:4f95 (s107, s108) | `cotab-spells.md` |
| Curse: Faerie Fire and Charm Monsters lose their last target | (Curse; Pools of Darkness' `tpov_00bb:1ae5` the same, its pick `tpov_00a1:1f46` reports the exceeded budget since s232.) The two spells pick targets against a budget and then treat the last target picked as unaffected, meant for the one that went over the budget. They do so however the pick ended (the player leaving the pick, no target left, a budget of 0), so a target within the budget is skipped. | The last target is skipped only when it went over the budget. | tpov_00c2:1b24 (s107, s108) | `cotab-spells.md` |
| Curse: Dimension Door onto a taken square | (Curse.) A creature casting Dimension Door by the computer (a monster, or a party member on Quick or auto magic) always aims at an enemy's square, which is taken. The teleport then leaves the caster in play but off the map, drawn nowhere: no one can attack or aim at it and no later move puts it back, for the rest of the fight. The player's own aim never offers such a square. | A taken square is no target: the computer never chooses Dimension Door and its aim finds none, so no turn or spell is wasted. Should the teleport still meet a taken square, the caster stays where it was. | tpov_00c2:4931, tpov_008d:201c (s110, s111); CoK the same: tpov_00ba:4446 → tpov_0116:10f3 (run under emulation s226, cok_dimdoor_oracle.py) | `cotab-spells.md` section 15 |
| Curse: the paralysing gaze never lands | (Curse.) The paralysing gaze picks its target with the aim of a spell that is not offensive, so the computer's aim takes the gazer itself and the gaze does nothing; its save and its hold are never reached. The stoning gaze, built the same way, picks with an offensive spell and works. | The gaze picks as the stoning gaze does: the target saves against paralysis or is held for 60 minutes. | tpov_00c2:62a4 (s110, s111) | `cotab-spells.md` section 10 |
| Curse: the electricity heal | (Curse.) An effect that turns electricity into healing rolls 1d8, ignores the roll and adds 8 hit points with no cap, past maximum and wrapping past 255. | It heals the 1d8 rolled, up to maximum hit points. | tpov_0064:19e1 (s107, s108) | `cotab-spells.md` section 10 |
| Scribing finish after a used-up scroll | (Curse, PoR and Champions of Krynn's `tpov_00af:0b71`, s227: PoR's 0x247B3 has the same scan, and its removal START 0x20A9 clears the link the same way, s171.) While resting, when a scribed spell uses up its scroll the item is removed, which clears its link; the scan for the next pending scroll spell then ends with that item, so a pending spell on a later scroll is not found: the timer takes the next memorised spell's level instead, or 0, which wraps to a 255-tick wait. | The scan goes on with the item that followed. | tpov_00b6:0a22 → tpov_00c2:63ff → tpov_00ed:159c (s116, under unicorn) | `cotab-spells.md` section 16 |

## Screens and input

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| PoD: a command bar for a destroyed party | (Pools of Darkness.) When the whole party dies in a fight that a script starts on arrival (its init, e.g. the last fights after loading a game there), the area loop does not check that the party is gone before its first command read: after the defeat message the area screen comes back with an empty name list, a blank view and the full command bar, and View shows a character sheet read from freed memory. Only the first command that leaves the bar (a step, Look, Encamp) brings the start menu. | The start menu comes straight after the defeat message. | PoD tpov_0040:2a30 before tpov_0068:0214 (s190) | `pod-ecl.md` section 2.3 |
| A script's damage that kills reads as a hit | (Every game with ECL DAMAGE ported so far: PoR, Curse, SotSB, CoK, PoD.) A script's damage (ECL DAMAGE) says "dies" only when it is more than 10 above the member's hit points, but the hit kills at 10 above: exactly 10 over, the line says the member is hit for the damage and the member is dead. | "dies" from 10 above the hit points, as the hit counts it. | PoD tpov_0055:157f with tpov_00ec:2851 (s186); PoR 0x95DC, Curse 0xA315, SotSB 0xB1CB, CoK tpov_004e:20a6 the same compare (file offsets, s227) | `pod-ecl.md` section 3, `ecl-format.md` "Applying d" |
| The fight panel after a stinking cloud | A member left coughing (the stinking cloud's 1-minute effect 0x1E) when a fight ends keeps the effect: no after-fight list removes 0x1E (PoR has none, Curse's DS:02AA and SotSB's DS:1B42 list 0x1F but not 0x1E). When it runs out outside the fight, handler 30 runs again (it does not test "removed") and, for the current character, calls the fight's status panel routine START 0x1583, which has no fight test: the panel is drawn over the area screen's right side. | Outside a fight the coughing handler's panel redraw does nothing (its stat changes and message stay). | handler 30 0xF6C0 / 0xF749, START 0x1583 (s173, P: read, not run) | `spells-effects.md` handler 30 |
| Curse: a miscast in a fight looks like a cast | (Curse.) A caster carrying the miscast effect can lose the spell before it is cast. Outside a fight the message routine shows the miscast word it is given; in a fight it ignores that word and shows the ordinary cast line, so the player sees the spell cast and nothing happen. | The fight shows the miscast word too. | tpov_00c2:648d (s110) | `cotab-spells.md` section 6 |
| Curse: a name past its table | (Curse.) The character page and Create's lists index the race, class, gender, alignment and status names with the record's byte and no bound, so a byte past a table (from an edited or imported record) shows whatever string lies there: another table's name, a coin name or stray bytes. | A byte past a table shows a plain word with its number (RACE 9). | tpov_00af:0081 (s139) | `cotab-program-tables.md` section 4a |
| The money amount's stale digits | The amount line is drawn over the old one without clearing it, and Backspace blanks the cell after the last digit. After a Backspace or a number cut to the maximum, old digits stay on screen while the real value is different (maximum 10: type 1, 4, it shows 10; Backspace still shows 10, the value is 1). | The screen shows the real amount. | 0x24F1D (s64, s65) | `camp.md` "Trade" |
| Extended key leftovers | Polling the keyboard with an arrow or F-key waiting takes only half of the key; the other half is read next as a letter (an arrow during a fight's set-up arrives as H, P, K or M). | The whole key is taken. | START 0x8AB2 (s64, s65) | `view3d.md` "Keys while the program is busy" |
| Temple message wiped | The temple question's clear flag erases the priest's message. | The message stays. | (s48) | `shop-format.md` |
| Create or Remove over a character of the same name | (PoR.) A new character with the name of one already on the roster is written over it without a question, and so is one that Remove puts back: the old character is gone. Curse and the later games ask first. (From reading.) | "OVERWRITE NAME?" is asked, opened on NO. NO asks for another name for the character being written and leaves the old one as it was. | SaveChar 0x1E684, called by Create 0x19EEB and Remove (s254, s255) | `start-menu.md` section 3 |
| Hall Load marker | A hall Load leaves icon block 0 in marker slot 11. | The slots are reloaded. | (s48) | `training.md` |
| Scroll-list overflows | The scroll list's row counter runs past 49 rows and its 21-byte row buffer overflows. | Not modelled: lists stay within their bounds. | DS:4843 (s50) | `item-format.md` |
| Knock | Knock opens only one face of the door. | Both faces are passable, as Bash and Pick do. | 0x16D13, 0x17438 (s53) | `geo-format.md` |
| Appraise with an empty pack | Keeping an appraised gem or jewel with an empty pack loses it (the count goes down, no item is added). | The gem or jewel becomes the first item. | 0x26AFB, 0x26E4E (s53); Curse `tpov_00ba`, SotSB `tpov_013c:1edf`, `:2247` (s161); PoD `tpov_00b5:12bc`, `:15f4` (s176); CoK `tpov_00b3:1929` (both kinds, s221) | `shop-format.md` |
| A sprite animated as a picture | The menu's picture animation (DS:84E0 and 84E1) plays whatever frame table DS:6ABE holds. PICTURE off the 3D view (DS:49F9 ≤ 1) and then PICTURE 255 clears only DS:84C8–84C9 and leaves DS:84E0 set; an encounter draw at a distance then loads the monster's SPRIT frames into that table, and HMENU / ENCMENU draw them one after another at cell (3, 3), not at the frame's own place, with the encounter draw's own draw call (`root:53b1` flags 1, 0) and nothing in the menu loop clearing the window between frames (every SPRIT delay is 0, so a frame a pass): the two or three distance sizes are drawn over each other in the view's corner. | The menu animates only a PIC picture; the sprite stays where the encounter draw put it. | GAME.OVR 0x2CC8C (`tpov_03c5:03bd`), `tpov_002b:054e`, `tpov_001f:0856` (s173) | `por-art-formats.md` "Playback" |
| The title's lightning | At the original machine speed the title's lightning loop runs too fast to ever show. | The lightning shows (run at the rate where it appears). | (s23) | `start-menu.md` |

## Amiga version

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| The hall's quit question | The Amiga hall's quit question names DOS instead of Workbench. | It names Workbench. | (s48) | `training.md` |
| Rake and hold handlers | The Amiga program's effect handlers 73, 74 and 77 are empty. | The DOS rules apply. | (s48) | `spells-effects.md` |
| Escape in lists | Whether Escape leaves an Amiga list depends on an uninitialised byte (the key before it). | Escape always leaves, as on DOS. | (s61) | `por-art-formats.md` |
| Escape in the menu helper | The Amiga's menu helper (HMENU's) keeps the digit flag of the key before when Escape or the right mouse button ends a menu round, so Escape after a member digit (or with the flag's first, uninitialised value) makes the first member current. | Escape does nothing there, as on DOS. | hunk 4 +0x1910, hunk 19 +0x4DD6 (s131) | `shop-format.md` |
| Item names: plural and length | The Amiga's item-naming routine, a translation of the DOS one, gets two things wrong. Its plural test builds the mask of visible name words one bit higher than DOS but keeps DOS's numbers, and one of its tests can never be true, so a stack of two or more (not arrows or other ammunition) whose name shows two of its three words gets the plural letter in the opposite cases from DOS: none where DOS adds one (the record's third and second words shown), one where DOS adds none (the second and first). Its length cut can leave a long name one letter short. | Names are built as on DOS under every art setting. | Amiga hunk 13 +0x3812 (s70) | `item-format.md` |
| The lit list row over the frame | The Amiga list routine lights a row with a bar as long as the row's text after its leading blanks, the trailing space the item-naming routine adds included, and without the window's cut that draws the unlit row. On the Items page a row that fills the window (the ready column and a name of 32 letters, or 30 with the detect-magic mark) is lit one cell into the frame on its right, and when the cursor moves on the unlit row is drawn back only up to the window's edge, so a block of the bar's colour stays on the frame until the page is drawn again. Only the Items page has rows that long; the paged lists' rows are shorter (checked s73). | The bar stops at the window's edge, as on DOS (the row's own last pixels on the frame stay, as the Amiga draws them). | Amiga hunk 13 +0x30DE, +0x32A4 (s71, s73) | `por-art-formats.md` |
| Long names in the shop's Buy list | The Amiga builds each Buy row by writing the item's name over 30 blanks that hold the price at their right end, with no limit on the name's length. A name that fills the 30 cells and one more (the space the item-naming routine adds counts) runs past the row's end into the price's own digits kept just after it in memory: with one character over, the whole price follows the name; with more, the first digits are covered and only the last ones show, a wrong price (a 32-letter sword priced 3500 shows 00). | The row is DOS's: the name cut at 30 characters over the price, under every art setting. | Amiga hunk 22 +0x531E (s72) | `shop-format.md` |

## Curse of the Azure Bonds (character transfer)

The character manager applies Curse of the Azure Bonds' own rules when it moves a Pool of Radiance character into
that game. Addresses are offsets in the CotAB DOS v1.3 program (GAME.OVR overlay units, `cotab-por-import.md`).

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Imported Strength | The import compares the permanent Strength with the race's limit on exceptional Strength (a percentage) and, when it is lower, stores that limit as the Strength: a male human's permanent Strength becomes 100, a male dwarf's 99, a female human's 50 (halflings, with no exceptional Strength, are spared). The screens show the unchanged current Strength, so it lies hidden. | The store is skipped: Strength stays as clamped to the race's limits (the percentage is capped at its limit: "Exceptional Strength over Curse's limit" below). | tpov_00a1:193D (s74) | `cotab-por-import.md` |
| Thief skills +7 | The thief-skill routine adds a local value that only an item with special 0xB ever sets. On the import and on every load that slot still holds the saving-throw routine's last loop counter, 7, so every thief skill not floored to 0 comes out 7 points high. | The value is 0: thief skills are the table sums (base, race, Dexterity). The DOS game adds the 7 again whenever it loads a character, so a character exported to the DOS game shows the higher numbers there. | tpov_00fe:0aea (s74; also called by the human's class change tpov_00fe:0eed, s118) | `cotab-por-import.md` |
| Curse FIX's capacity | (Curse, ported as the camp's FIX option.) The FIX rest time is shortened when the party misses less HP than its clerics could cure, but the cure capacity starts from a stack word the program never sets: in DOS it holds 14 (the count of the copy just before), so FIX rests shorter than meant (DOSBox-X: 10 HP missing, one cleric with 5 first-level slots: 1:20 instead of 2:40). | The capacity starts at 0. | tpov_009d:20ed (s75) | `cotab-fix.md` |
| Curse FIX's stale slot times | A member who cannot cast (not okay) after a cleric re-uses that cleric's slot times, so the cleric's capacity is counted twice and the rest gets shorter. | A member who cannot cast counts nothing. | tpov_009d:20ed (s75) | `cotab-fix.md` |
| CoK FIX's capacity, stale slot times and divide error | (CoK; Curse's FIX code on CoK's offsets.) The same three faults as Curse's FIX: the capacity starts at the stack word 14, a member who cannot cast re-uses the member before's slot times, and a byte quotient of 0 divides by zero (the first two confirmed under emulation, CokCampFixProgramTests with `CampFix.AsProgram`; the third read in the code). | As Curse's: capacity 0, nothing for a member who cannot cast, the time left undivided. | tpov_009a:28f9 (s221) | `cotab-fix.md` |
| Exceptional Strength over Curse's limit | The import's cap on the exceptional Strength percentage went to the wrong field (the Strength slip above), so a Pool of Radiance percentage comes in uncapped even where Curse's race limit is lower (a half-elf's 18/99 stays 18/99; creation never rolls above the limit). | With the Strength fix, the percentage is capped at the race's limit as creation caps it (a half-elf's 18/99 becomes 18/90), and the transfer says so. | tpov_00a1:193D, creation tpov_00a7:192a (s80) | `cotab-por-import.md` |
| Thief-skill bonus of a special item | An item with special 0xB raises the first two thief skills (to a higher level's values, or +5 when the thief is that high already). The routine keeps that bonus in its local for the six skills after them, so a high-level thief gets +5 on every skill. | The bonus applies to the first two skills only; the others get the plain sums. | tpov_00fe:0aea (s80) | `cotab-por-import.md` |
| Thief skills from a readied item | (Curse.) Readying or removing an item of kind 2 or 11 recalculates the thief skills, and the routine adds a local value it never sets on that path. For kind 2 the stack byte holds the low byte of the item routine's frame pointer (left by the Dexterity recalculation just before), for kind 11 whatever was last left below the stack: every skill not floored to 0 gets a number that depends on which screen the item was readied from. | The value is 0: the skills are the table sums and the item's own bonus. | tpov_00af:1b04 → tpov_00fe:0aea (s117) | `cotab-items.md` |
| Stats of an unreadied item | On every load the class recalculation unreadies items the character's classes cannot use, but only after the stats were computed with them, so the saved character keeps the item's hands, to-hit and damage, and the next load changes them again. | After an unready both recalculations run again: the stats leave the item out and loading the saved character changes nothing. | tpov_00fe:03c6 after tpov_00ed:0c20 (s80) | `cotab-por-import.md` |
| Stats of an unreadied item (SotSB) | The same as Curse's on Secret of the Silver Blades: LoadChar's class recalculation unreadies items the classes cannot use after the stat recalculation counted them (hands, to-hit, damage, AC), and the next load changes the record again. | After an unready both recalculations run again (`SotsbRecalc.Load`; `Attach(vm, faithful: true)` keeps the program's). | tpov_0164:0366 after tpov_0151:2141 in tpov_00f8:1ceb (s155) | `sotsb-save.md` |
| Racial abilities of a saved-game member | The import looks for PoR's effect file under the character's name (`NAME.SPC`, the roster file's name). A member of a PoR saved game has its effects in `CHRDATxn.SPC`, which is never read, so it arrives without its racial abilities (dwarf and gnome attack and save bonuses, elf resistance…). | The racial effects are taken from the character itself, wherever it came from (the same records the roster file would give). | tpov_00a1:22a0 (s74) | `cotab-por-import.md` |

| Hillsfar import: items lost | Merging a Hillsfar character into a Curse roster character that Hillsfar gave charged items (chime, wand, ring, potions): the new items go in, but the character's own items are chained after a leftover copy of the last one and lost (DOSBox-X: 4 Hillsfar items written, the 2 own ones gone). | The character keeps its own items, after the Hillsfar ones. | tpov_00a1:22a0 (s80) | `hillsfar-import.md` |
| Hillsfar import: racial abilities | Merging a Hillsfar character into a Pool of Radiance character reads no effect file, so a dwarf, gnome, elf, half-elf or halfling arrives without its racial abilities (DOSBox-X: an elf and a dwarf, no effects written). | The PoR character's racial effects are kept. | tpov_00a1:22a0 (s80) | `hillsfar-import.md` |
| Hillsfar import: effects of a new demi-human | A new dwarf, gnome, elf, half-elf or halfling made from a Hillsfar character gets its racial effects, but an effect file of the same name beside it is chained to an unset pointer and lost (DOSBox-X: effect 18 in `DWARFX.FX`, only the racial effects written). | The file's effects are kept after the racial ones. | tpov_00a1:22a0 (s80) | `hillsfar-import.md` |
| Hillsfar import: not okay | Merging a Hillsfar character into a character that is not okay (dead, unconscious…): the training refuses it with its message but never says it is done, so the program asks again for ever (DOSBox-X: the message stays, no key gets out). | The import is refused with a message. | tpov_00a7:4d07 (s80) | `hillsfar-import.md` |
| Hillsfar import: missing file | (Curse.) Adding a Hillsfar character whose matching character file is not in the save folder: on a hard disk the program shows its "couldn't find" line and asks for the file again for ever, with no key out. | The line is shown once and the list is left. | root:5eb7 (s122; read in the program, not run) | `cotab-start-menu.md` |

Tests: `HillsfarImportTests.DefaultsFixTheBugs`, `NotOkayIsRefused`, `FaithfulImportMatchesTheProgram` (the Hillsfar
rows); `CotabCharacterTests.TransferFixesTheBugs` (the three fixes), `StrengthFixCapsTheExceptionalPercentage`,
`FixedLoadKeepsTheSpecial0BBonusOnSkillsOneAndTwo`, `FixedLoadIsStableAfterAnUnready`, `PorImportMatchesTheProgram` and
`LoadRecalculationMatchesTheProgram` (all kept: the
program's own bytes).

**Curse ECL.**

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| CHKPARTY's selector | CHKPARTY takes its selector minus 0x7FFF, so the view cells of the thief skills ($7CA5–$7CAC) and of the current movement ($7D1B) never match, and the one shipped use, the pick-pocket check of ECL4 block 32 (`CHKPARTY [$7CA5]`, then `COMPARE [$7F79], #0`), writes nothing: the event then reads whatever $7F79 held. Only $80A4–$80AB and $809E, which no script names, select the fields. | The view cells also select their fields (as PoR's $6BA7 / $6C1B do): $7CA5 + i the thief skill i (record 0xEA + i), $7D1B the current movement (0x1A5). The program's own selectors still work; anything else still writes nothing. | tpov_003c:1454, OVR 0x1D5D (s88; fixed on the user's decision) | `cotab-ecl.md` section 5a |
| Curse Knock | As in Pool of Radiance, Knock clears the spell slot but sets no face, so the door stays locked in the map behind the party. | Both faces are passable, as Bash and Pick do (the Pool of Radiance fix applied to Curse). | tpov_0099:0720, tpov_0099:0b80 (s92) | `cotab-ecl.md` section 7 |
| Curse effect 54 | Effect 54's handler (fire: save + 2; cold: damage doubled when the save failed) tests the wrong cell for the failed save: DS:5D0B, a flag only the save-game, camp and new-game code write, where its twin effect 50 tests the saving throw's result DS:6FC2. So cold damage on a carrier of effect 54 doubles or not by whether the game was saved, not by the save. | Cold damage doubles when the save failed, as effect 50 does for fire. | tpov_0064:1243 (s89) | `cotab-ecl.md` section 5a |

Tests: `CotabPartyOpcodeTests.ChkParty_view_cell_selectors_read_their_fields`; `CotabPartyProgramTests` keeps the
program's result for every other selector. `CotabEffectHandlerTests.Save_class_elements` (effect 54). `CotabDoorProgramTests` keeps the program's Knock (slot cleared, no face); the faces are set by `AreaLoop`.

**Curse fight.**

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| An attacked creature off screen faces away | When a creature attacked fewer than twice this turn (and not from behind) turns toward its attacker, the program first stores the opposite direction and leaves the right one to the icon drawing, which runs only when the creature is on screen. A defender off screen keeps facing away from its attacker, so the next attacker from that side may count as behind it (rear armour class, backstab). | The defender always faces its attacker, as it does on screen. | tpov_008d:19db (s102) | `cotab-fight.md` "The attack" |
| Aim's step byte is not set before the first key | Aim's Next / Prev step is a local byte that Next, Prev, Target, Manual and Center set and nothing sets at the start (PoR 0x15D53 and Curse alike). A key Aim has no use for (space; PoR's Return; Curse's '5', backslash, function keys) makes the stored step again, so as the first key at the Aim menu it steps by whatever the stack held. DOSBox-X (s125): 0x73 at the first Aim of a turn in both games, the last Aim's step at a later Aim of the same turn (Aim, Next, Exit, Aim, space: a step on), 0x1C (Curse) / 0xA0 (PoR) at a cast's first aim, begun earlier or not; 0x74 (Curse) / 0xFE, once 0x20 (PoR) at an item's aim; and Curse's spell list writes 0x1C over the menu's cell (s127). | Not fixed: Core has the measured values and keeps the byte from Aim to Aim as the stack does (0x73 goes to the list's first entry, the aimer). PoR's one 0x20 at an item's aim is not kept (0xFE is; both are the first entry). | tpov_008d:3b25, 0x15D53 (s124, s125, s127) | `cotab-fight.md` "Aim", `combat-menu.md` "Aim" |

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
| Cone spells skip creatures | On the cone's middle line, once a big creature has been met on two squares, nobody further along the line is caught (Fear, Cone of Cold, one item power). | Every creature on the line is caught. | tpov_00c2:17cf (s106); CoK the same: `tpov_00ba:1903` (s221 D7, the oracle matched with the program's flag) | `cotab-spells.md` |
| Cone spells' sides | With no creature on the cone's middle line, the cone widens in a direction left over from earlier work: on a cast, a byte of the cast's flight animation (for Fear the flight's length, which reads far past the direction tables; for Cone of Cold the flight's 17th step). | It widens along the middle line's direction. A monster's fire breath (the only breath wide enough) takes the byte from the redraw of its target's square: 0xDE (a saved frame pointer) when the target's icon is not drawn mirrored, else the last byte of the mirrored icon's mask (0xFF), so its two side points are (+4, +5) / (+2, +9) or (0, 0) / (+1, +9) squares from the cone's end, bytes of other tables; the same fix. | tpov_00c2:17cf (s106, s117, s125); CoK the same: `tpov_00ba:1903` (BP - 0x76 never set; under emulation s221 D7, cok_effects_d7_oracle.py) | `cotab-spells.md` |
| Cone spell aimed at the caster | A cone (Fear, Cone of Cold, one item power) aimed at the caster's own square (Aim, Manual, Return at once) has no direction: the program goes on reading directions from the memory after its empty path (its own counters and the caster's x and y among them), so the cone points somewhere north-east of the caster by an amount that depends on where the caster stands. | The aim stays on the caster's square. | tpov_00c2:17cf (s121); CoK the same: `tpov_00ba:1903` (s221 D7) | `cotab-spells.md` section 15 step 2 |
| Cone spells' reach | The cone's line of sight is cut short by a limit the cone never sets, a number left over from earlier work: for a cast it is left by the cast's flight animation (Fear aimed south stops 2 squares out, on the caster's row 1 square; Cone of Cold and one item power only on long paths turning north); for the breaths it is the memory address the program's display unit happens to be loaded at (left by the monster's own search for a target), so it differs from machine to machine and is nearly always too big to matter. | The line of sight has no limit of its own (the cone's length bounds it). | tpov_00c2:17cf → tpov_011c:03f1 (s112, s116) | `cotab-spells.md` section 15 |
| Restoration past the experience table | Restoring a drained level of a level 12 or 13 cleric or magic-user reads the bytes after the experience table as the next level's experience, so the character goes up to level 13 or 14, past anything the game allows. | No class past the table's last level (12) gains a level; the hit points still come back. | tpov_00c2:3d68 (s112) | `cotab-spells.md` section 14 |
| A cloud over a body in the map's corner | A party member's body that later moves leaves an empty entry in the body list that reads as square (0, 0) with no floor; a stinking cloud or cloudkill over a body lying on (0, 0) may take that entry, and the square has no floor once the cloud is gone. | Empty body entries are skipped. | tpov_00c2:27eb, tpov_00c2:4f95 (s112) | `cotab-spells.md` Open |
| Monster specials outside a fight | The fight's end frees the combat map and leaves its pointer empty. A monster special run outside a fight (spit, fire bite, lightning breath, thrown lightning, the rays) still measures distances, draws its flight or searches for a target on that map, so it reads the computer's interrupt table as terrain (and the distance writes a byte into it); what happens depends on the machine. The shipped data reaches none of them outside a fight (the only way in is an item power whose effect is one of them; no shipped item has one, s125). | The special stops at its first read of the map, with everything before it done (the spit's and bite's roll, the breaths' line and pick, the rays' cleared target). | tpov_0057:004b, tpov_00ed:2708, tpov_00ed:1aa4, tpov_008d:3e44 (s114) | `cotab-spells.md` section 10 |
| The fireworks rocket's first pixel | Each drawn rocket path (`tpov_00ac:085e`) puts back, at its second step, a pixel colour it never read: its start (0x41, 0x41) is out of the drawing range, so its kept-pixel local is unset; it holds what the stack slot held (in the loop the last burst's last kept pixel). A stray pixel is left at about (66, 63) over BIGPIC 122 each burst. | Nothing is put back until a pixel was kept. | tpov_00ac:085e (s116) | `cotab-ecl.md` section 5b |
| An arrow key ends the fireworks a burst late | The fireworks loop (`tpov_00ac:09f4`) looks for a key only after each burst (`:0b45`–`:0b5d`: KeyPressed `root:86eb`, then ReadKey `root:86fd` into DS:4AFA) and runs until that byte is not 0. For an extended key (arrows, function keys) ReadKey answers 0 and keeps the scan code for the next call, so the loop goes on; the poll after the next burst reads the scan code and ends it. An arrow or function key so ends the fireworks one burst later than any other key. | Every key ends the fireworks at the poll after the next burst. | tpov_00ac:0b45 (s117) | `cotab-ecl.md` section 5b |
| Sweep on a creature outside the enemy list | A sweep started on a creature that is not in the attacker's list of adjacent enemies (an ally attacked through Aim) stores a list entry at a position it never worked out, a number left over from earlier work: a byte somewhere in the fight's data is overwritten. PoR's sweep does the same. | The attacked creature goes first in the list and nothing else is written. | tpov_008d:0f3d (s117) | `cotab-fight.md` |
| Missile flight with no weapon | Every attack looks at the readied weapon's type to decide on a thrown-weapon flight, also with no weapon readied; it then reads a byte of the computer's interrupt table instead (0 in DOSBox-X: no flight). On a machine where that byte happens to be a thrown weapon's type, each unarmed attack would draw a flight. PoR does the same. | No weapon, no flight. | tpov_008d:19db (s117) | `cotab-fight.md` |
| Entangle's duration | The spell asks for the duration of the wrong number, past the end of the spell table, so the effect lasts 24 minutes or, for most casters, a number left over from other work (hundreds of minutes). | Entangle lasts its own duration. | tpov_00c2:46bb (s106) | `cotab-spells.md` |

Tests: `CotabSpellProgramTests` (`High_routines_match_DS_72BA` the program's way, `Neutralize_poison_removes_every_poison_record_with_the_fix`, `Entangle_lasts_its_own_duration_with_the_fix`, `Restoration_past_the_experience_table_gives_no_level_with_the_fix`, `Readying_a_kind_0x80_item_adds_its_effect_with_the_fix`, `Cone_lists_the_creature_behind_a_big_one_with_the_fix`, `Specials_outside_a_fight_stop_at_the_nil_arena_with_the_fix`).

### Add: a missing merge file never lets go

Add → Hillsfar on a character whose stored name matches a `.GUY` or `.CHA` that is not in the save folder: the open
routine `root:5eb7` shows "Couldn't find …" and tries again without end; on a hard disk the only way on is to put
the file there (`cotab-start-menu.md` section 4 Add; DOSBox-X s125: "Couldn't find BAKSHI.cha. Check install." on row
24, no key leaves it). **Client:** the line is shown once and the list is left. Test:
`CotabStartMenuFlowTests.Add_from_hillsfar_names_the_missing_merge_file_once_and_adds_nobody`.

### Add: a Hillsfar character turns the start menu into a hall

The Hillsfar merge's silent training (`tpov_00a1:1f35`) sets the hall flag $7EA8 to 0xFF and leaves it, so Train
(and H for a human) stay on the start menu until it ends (`cotab-start-menu.md` section 4 Add; DOSBox-X s122: CLERIC.HIL
added, Train and H on the menu). **Client:** the flag is put back after the add to what it was before it (0 on the
start menu: no Train, no H; in a training hall the hall's own value stays). Test:
`CotabStartMenuFlowTests.Add_from_hillsfar_lists_hil_files_and_adds_the_pick`.

### A hall's Load runs on in the hall's script

In a training hall with every member removed the menu offers Load. The loader swaps in the save's memory and script
bytes, and Begin returns into the hall's script at its old code pointer: with a save from another script the program
decodes foreign bytes from the middle (`cotab-start-menu.md` section 7). Seen in DOSBox-X (s125): the shipped save A
(its script area is all zero) loaded in Tilverton's hall leaves an empty frame at 7,13 facing north with no script
event working until a save and load; the hall's own save loaded there runs the hall's parting words over the menu's
screen and steps the loaded party one square back. **Client:** Begin after the hall's Load ends the
running script and enters the loaded game as the start menu's Begin does (its area loop's loaded-game entry, the
screen handed to it). Tests: `CotabStartMenuFlowTests.The_halls_load_then_begin_drops_the_running_script_for_the_loaded_game`,
`The_halls_load_then_begin_hands_the_screen_to_the_loaded_game`.

### A loaded game's first texts go over the start menu

Begin leaves the start menu on the screen; the area loop draws the game's layout (`tpov_00ed:2a29` mode 4) only in
its own redraw, after the loaded script's vector 4 (`cotab-ecl.md` section 7 "The loop's redraw"). A vector 4 that shows
a picture or prints before it ends draws over the start menu: script 35 (the court of Zhentil Keep; its cell's
`PROGRAM 9` at $812D lets a save be made with $4BF2 = 35) opens with PICTURE 32 and the trial's page on the party
list and menu words of the start menu, and keeps that screen through its pages and its walk (the 3D view drawn with
no box) until a fight or a script that loads files draws the layout. Seen in DOSBox-X s125 (`cotab_test_save.py
GAME GAME/SAVE J --script 35 --pos 10,1,0 --map 32 --walls 9,10,11 --cell 0x4CE4=255 --cell 0x4C0E=255`; Load J,
Begin, Return ×4). The engine draws the layout when the loaded game starts: the view box and the text window are
pixel-equal to DOSBox-X on those five shots (0 in the box; the text rows equal), only the screen around them
differs (3066 pixels in cells 1–15 outside the box, the party list and the frame). Fixed by leaving it so.

## Pools of Darkness (camp FIX)

Found while porting PoD's FIX onto PoR's camp (the CAMP FIX option's POOLS choice, removed s198: PoR now runs Curse's
FIX). The fixes live on in PoD's own FIX on PoD's records (`PodCampFix`, run by the shell's `ShellFix`;
`cotab-fix.md` "PoD's FIX"). Addresses are
offsets in the PoD DOS v1.10 program (GAME.OVR overlay units, Ghidra project `pod110`).

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| FIX's pool starts at the capacity | The word that holds the cure capacity (9 per Cure Light Wounds slot, 17 / 27 / 50 for the higher cures), used to shorten the rest, is also the pool the cure dice are added to and the HP are handed out from; nothing clears it in between, so each slot heals its capacity on top of its dice (a Cure Light Wounds slot 10–17 HP instead of 1d8; DOSBox-X: 3 Cure Light Wounds dice, at most 24, healed 29). Curse kept the two apart. | The pool starts at 0 before the dice: a slot heals 1d8, as Curse's. | tpov_006b:2737 / :1a4e (s80) | `cotab-fix.md` |
| Cure Blindness on the wrong character | The cure step finds a blind party member but removes the blindness of the current character (DS:9CEE) and names that character in the sight-restored message: the blind member stays blind, and whoever is current loses a blindness it may not have (DOSBox-X: "BINKY regains sight" for a blind CLARISSA, who stayed blind). | The blind member is cured and named. | tpov_006b:2569–259c (s80) | `cotab-fix.md` |
| Remove Curse misses the curse | The cure step picks members with effect 0x24 and calls the remove-curse routine (tpov_00bb:3336), which removes effect 0x2B and uncurses an item instead: the member gets the curse-lifted message and keeps 0x24 (DOSBox-X: PAINE still carried 0x24 in the save written after FIX). | The curse the step looked for (PoR's Bestow Curse 0x24) is removed, through PoR's remove-curse routine. | tpov_006b:24eb–2509 (s80) | `cotab-fix.md` |
| Cure Blindness never spent | Every other cure lowers its spell count after a cure; Cure Blindness never does, so one memorisable slot cures every blind member (were the cure on the right member). | One cure per spell. | tpov_006b:25a1 (s80) | `cotab-fix.md` |
| FIX's second round never raises without Resurrection | When no Resurrection is left, the second round counts 75 minutes of rest per dead member for Raise Dead and then clears the Raise Dead count, so the party rests for the raising and nobody is raised (the first round clears it only when a Resurrection does the raising). | The Raise Dead count is kept: the dead member is raised in the second round. | tpov_006b:1eec (s176) | `pod-camp.md` section 6 |

Tests: the POOLS tests (`CampCareTests.Pools_fix_on_the_party_of_the_dosbox_run`, `CampFixTests.Pools_*`) went with it in s198. PoD's own FIX on PoD's records (`PodCampFix`, s176) fixes the same faults and the second-round Raise Dead: `PodCampFixTests`.

## Pools of Darkness (camp)

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| The scribe step stops at a used-up scroll | In the rest's scribe step (`tpov_00b2:08a2`) the spend (`tpov_00bb:6c6b`) drops a scroll whose name code falls below 100; the drop (`tpov_00ec @18ef`) nils the item's link before freeing it, and the walk then reads that link and ends: a pending scroll spell on a later item is not seen, so the member's preparation timer reloads from level 0 instead of that spell's level. | The walk goes on with the next item (the item list taken before the spend) | `PodCampRest.FinishScribe` (`AsProgram` keeps the stop) | `pod-camp.md` sections 3 and 9 |

Test: `PodCampScribeTests.The_scribe_walk_goes_on_after_a_dropped_scroll` (the program's stop: the rest cases of `PodCampMagicOracleTests`).

## Pools of Darkness (characters)

Addresses are offsets in the PoD DOS v1.10 program (GAME.OVR overlay units, Ghidra project `pod110`).

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| A Silver Blades character's effects lost on import | Importing a Silver Blades character whose Constitution is 20 or more: the HP recount gives the new record effect 0x3E before the `.SFX` file is read, and the reader keeps the list's tail in a local it sets only for an empty list, so the file's effects are chained onto a stale stack pointer: they never reach the character, and stray memory is written. | The file's effects follow the recount's. | tpov_006e:19a1 (s176) | `pod-characters.md` section 2 |

Tests: `PodSotsbImportTests.Pod_import_tpov_006e_10ba_matches_the_program` (the stale-tail cases).

## Secret of the Silver Blades (difficulty option)

The DIFFICULTY option (`qol-plan.md` lane G) ports SotSB's level onto PoR's fights. Addresses are offsets in the
SotSB DOS v1.3 program (GAME.OVR overlay units, `sotsb-difficulty.md`).

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Scaled HP past 255 | LOADMON scales a hostile monster's maximum and current HP by (level + 2) / 4 and keeps only the low byte of the result. At ADEPT a monster of 205 HP or more, at CHAMPION one of 171 or more, comes out with far fewer HP (CHAMPION: 200 gives 44, 171 gives 0 and then 1). No shipped SotSB monster has more than 135 HP, no PoR monster more than 110, so it never shows in either game. | The whole product is kept (no cap, wide HP s221: above 255 the record byte holds 255 and the engine the value). | tpov_0050:04b9, :04e1 (s75) | `sotsb-difficulty.md` |

Test: `DifficultyTests.Scaling_matches_SotSB_LOADMON_with_the_wrap_fixed` (the program's own wrap checked, the port keeps the unwrapped product).

## Secret of the Silver Blades (effect handlers)

The SotSB engine's class-12 effect handlers (`sotsb-party.md` section 6; unit `tpov_00a4` of the DOS v1.30 program).

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| SotSB effect 0x36 | Curse's effect 54 bug, carried over: cold damage doubles on a carrier when DS:7523 (the game-saved flag) is 0, not when the saving throw (DS:87E8) failed, as its twin 0x32 tests. | Cold damage doubles when the save failed. | tpov_00a4:1678 (s155) | `sotsb-party.md` section 6 |
| SotSB effect 0x5E | The Constitution save bonus adds an unset local (stack residue) when the carrier's current Constitution is below 4 or above 20, with save types 0, 2 and 4. | Nothing is added (and a diagnostic is logged). | tpov_00a4:2eef (s155) | `sotsb-party.md` section 6 |
| SotSB effect 0x61 | The same Constitution save bonus with save types 2 and 4: below 4 (a Constitution of 3 is a legal score) or above 20 it adds an unset local. | Nothing is added (and a diagnostic is logged). | tpov_00a4:2fc4 (s156, logged s160; `SotsbEffectHandlerTests.The_constitution_save_bonus_adds_nothing_at_constitution_3`) | `sotsb-party.md` section 6 |
| SotSB: DAMAGE outside a fight reads the last fight's cells | The script opcode DAMAGE runs the saving-throw effects (class 12) without setting the pending effect, damage, element mask, rate, spell and dice cells (DS:87D3–87D9), so an effect that tests them (the element mask, the spell) sees whatever the last fight or cast left there. | The effects run on fresh fight cells (DS:87D4–87D9 as 0). | tpov_0050 / tpov_007d DAMAGE (s156, logged s160; `SotsbEffectHandlerTests.Damage_outside_a_fight_runs_the_save_effects_on_fresh_cells`) | `sotsb-party.md` section 6 |

Test: `SotsbEffectHandlerTests.Class_12_handlers_match_the_program` (the oracle sets DS:7523 = DS:87E8, so both agree;
the residue cases are skipped).

## Secret of the Silver Blades (fight AI and item handler)

SotSB's AI cast and item handler (`sotsb-party.md` section 8; units `tpov_0090` and `tpov_0100` of the DOS v1.30 program).

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| SotSB: ROB of the whole party unreadies on the current character | (SotSB.) ROB with v1 ≠ 0 walks every member, but its item drop `tpov_007d:1e78` calls the unready `tpov_0100:1c0f` without making the member current, and the unready works on DS:7D38: the current character's hands count and readied-item effects change for another member's stolen item, while the robbed member keeps the item's effect. | The readied item is unreadied on the member it is taken from (`EclPartyRules.Rob` → `SotsbReady(m, item)`), with its item handler (s157). | `tpov_0050:23d1`, `tpov_007d:1e78`, `tpov_0100:1c0f` | `sotsb-party.md` ROB |
| SotSB AI cast, spells still to be memorised | PoR's and Curse's bug, carried over: the AI's list takes every memorised byte above 0, so a spell still to be memorised (id + 0x80) can be picked and its table bytes are read past the 117 entries. | The list holds 1..0x7F only (as the s50 fix for PoR and Curse). | tpov_0090:0544 (s156) | `sotsb-party.md` section 8 |
| SotSB item handler kind 1, the count | Unreadying an item of kind 1 rebuilds the fifth-level magic-user slots and forgets the spells past them, but its count of those spells starts from an unset local (stack residue): with residue above the slot count none is forgotten, with residue just below, too many. | The count starts at 0. | tpov_0100:1a23 (s156) | `sotsb-party.md` section 8 |
| SotSB item handler kind 1, pending spells | As Curse's kind 1: a spell still to be memorised (id + 0x80) reads its class and level past the spell table. | Pending spells are not counted. | tpov_0100:1a23 (s156) | `sotsb-party.md` section 8 |

| SotSB: the body search with an unset index | (SotSB.) When a creature drops, the map removal and the swallow look through the body list to see whether the creature already has a body there, but they read one entry, at an index they never set (a stack byte), eight times, instead of each entry. A creature that already lies there as a body could get a second body entry, or a creature with none could be skipped and keep its icon and turn bytes, depending on memory left over. | Every body entry is searched. | tpov_018b:0deb, tpov_00a4:1c26 (s156) | `sotsb-party.md` section 4b |
| SotSB ability recalculation, Constitution's sum | `tpov_0145:16c0`'s Constitution branch adds each class's hit points to a local it never sets (stack residue), so the maximum HP after a recalculation is off by the residue / class count. | The sum starts at 0. | tpov_0145:16c0 (s156) | `sotsb-party.md` section 8 |
| SotSB ability recalculation, effect 0x3E | At Constitution 20 and up the branch adds effect 0x3E every time it runs (Curse adds it only when missing), so the list grows a record per recalculation. | Added only when missing. | tpov_0145:16c0 (s156) | `sotsb-party.md` section 8 |
| SotSB casting time past a full turn order | A spell with a casting time puts the caster back into the turn order: it walks down from its slot while the next slot's creature has a higher initiative (or an equal one and 1d2 = 1). With all 0x48 (72) slots full and the caster walked to the last, the walk reads "slot 0x49", which is the slot counter DS:8F4A and the bytes after it (DS:8F4B, and two game bytes DS:8F4C / 8F4D) taken as a creature pointer: never nil, it points anywhere in memory. What sits there decides: an initiative below the caster's stops the walk (as intended); an equal one rolls an extra 1d2; a higher one moves that stray pointer into slot 0x48 and writes the caster over DS:8F4A–8F4D (the slot counter and the two game bytes). | The walk stops at slot 0x48. | tpov_00c9:2558 (s162) | `sotsb-party.md` section 4b |
| PoD placement team | The fight start places each creature with its team in DS:821C. With SETUPMON's side mask, a hostile creature on a new side makes the grid set-up `tpov_0065:1687` run, whose team loop uses DS:821C as its counter and leaves it 1; a party member placed next (the party's facing set back, the grids set up again) is then searched in the monsters' grid, and stands among the monsters. | The creature's own team. | tpov_0065:184c / :1687 (s176) | `pod-combat.md` section 2 |
| PoD friendly creatures' morale | At a fight start, a creature fighting on the party's side but not in the party (listed after it) whose morale is 0 or very high is given a fresh morale: Curse and Silver Blades give it the morale cell the encounter sets to 100, PoD the party's size (1–8). Such a creature then flees after losing only a few hit points. | 100, as Curse and Silver Blades (decided s179). | tpov_0065:0f66 (s176, s179) | `pod-combat.md` section 2 |
| PoD paladin's Cure | The paladin's Cure never looks for a disease: it always says the member "is not diseased" and asks "cure anyway"; a yes spends one of the paladin's cures and cures nothing (Silver Blades' Cure, which PoD's comes from, removes the four diseases). | The four diseases are removed (no question when one is present), as Silver Blades (decided s179). | tpov_00aa:3455 (s176, s179) | `pod-town.md` section 20 |
| PoD side mask without a side | With a SETUPMON side mask whose bits 0..3 are all clear but some of bits 4..7 set, the placement's search for the next side (bits 0..3) never ends: the fight start hangs. | Such a mask counts as none (ahead of the party). | tpov_0065:19bd (s176) | `pod-combat.md` section 2 |
| PoD body ground of a new body | Laying a body, the fight start counts it in (DS:A6DF + 1) before writing its entry, and the ground routine `tpov_0135:14a9` then compares that entry's square, left from an earlier fight, when the cell is already a body. | Only the bodies laid in this fight are read. | tpov_0065:1ab1 (s176) | `pod-combat.md` section 2 |
| PoD slot grid past the arena | The slot grid `tpov_0135:04f4` (DS:A0A5, 50 × 25) writes every footprint cell of every slot with no bounds check: a creature of a two-row icon on the arena's last row writes its slot number past the grid, into the slot pointer table (DS:A587 on), and the next lookup of that creature fails (its slot is taken as 0). | Cells outside the grid are dropped (as for SotSB). | tpov_0135:04f4 (s176) | `pod-combat.md` section 4 |
| CoK and SotSB: a body laid off the arena | At a fight start, a creature with icon size 0 can be placed on a free grid square off the arena; when it starts as a body, the program writes the body's cell past the arena buffer. | No body off the arena. | CoK tpov_005e:17f7 (s227); SotSB, seen under its placement oracle | `sotsb-party.md` section 4c |
| PoD AI step's stale done flag | The AI's step `tpov_0062:07e7` keeps "done" in a stack byte it sets only on the way to a step; when it skips the step (movement / 2 or initiative used up, an NPC holding back, a magic-user) it still reads that byte at the end to decide whether to finish the round, so it gets whatever an earlier call left there. When that is not 0 the round is not finished, and a fleeing creature with 1 movement point left is stepped again and again without end (seen under emulation with the stack's fill byte; in the game it depends on what an earlier call left). | The flag starts at 0: the round is finished. | tpov_0062:07e7 (s176) | `pod-combat-ai.md` section 17 |
| PoD AI readying a nil weapon | With more than two hands in use after readying, the AI puts the off-hand item away; when there is none (or it is cursed) it puts away the chosen weapon instead, which may be none: the program then calls the item routine `tpov_00aa:1845` with a nil item. | The call with no item does nothing. | tpov_0062:14e5 (s176) | `pod-combat-ai.md` section 19 |

Test: `SotsbAiProgramTests` (the oracle's cases hold no pending spells; the handler's and the recalculation's stack is zeroed at
entry, which gives the fixed sums; the recalculation's repeated 0x3E is left out of the comparison). The casting time:
`SotsbPostponeProgramTests` (`sotsb_round_oracle.py --postpone`, 300 full orders with a made-up creature where DS:8F4C:8F4A
points, below, equal to and above the caster: below plays as the engine; equal and above checked as the fix).

## Secret of the Silver Blades (start menu)

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| SotSB Add's Curse NPC test | Add's scan of Curse's `*.guy` files tests the NPC byte at 0x84 (DS:09D0, PoR's `.CHA` offset, a byte of Curse's known-spell list) instead of Curse's 0xF7, so a Curse NPC's file is listed. | Curse's 0xF7 is tested (`SotsbAddSources.NpcByte`). | tpov_00f8:0016 / DS:09D0 (s156) | `sotsb-start-menu.md` section 3 |
| SotSB: a Curse character named with spaces only hangs Add | The import of a Curse character drops leading spaces from its name one at a time and loops until the second byte of the name is not a space; a name of spaces only leaves that byte a space for ever, and the game hangs. | The name ends empty. | tpov_00f8:13c3 (s156) | `sotsb-start-menu.md` section 3 |
| SotSB: free training with no class stops the game | With free training on (the J word) a character with no class level at all gets through the training checks, and the hit-point roll divides by the number of classes held, 0: a run-time error that ends the program. | No hit-point roll. | tpov_00ef:4840 (s156) | `sotsb-town.md` section 8 |
| SotSB training eats experience before the question | Before "Do you wish to train?" the hall cuts the experience to one point below the level after next; the excess is lost even on No, at a hall that doesn't train the class, or with "Not Enough Experience". | The cut is made only when the character trains (Yes) (user, s156). | tpov_00ef:4a8e (s156) | `sotsb-town.md` section 8 |
| SotSB: the player sets a monster's Delayed Blast Fireball delay | The cast asks "delay in segments (0-50)?" for every caster (`tpov_013c:02cc`), monsters and Quick members too, so the player chooses when a monster's bead goes off. | An AI-run caster (the auto-combat byte) takes 0, at once, with no question (user, s156). | tpov_0113:5d90 (s156) | `sotsb-spells.md` section 10 |

Test: `SotsbStartMenuFlowTests.The_enabled_entries_follow_the_routines_bytes` (the fixed and the program's offset);
`SotsbCurseImportTests` and `SotsbTrainingTests` (the oracle's stopped runs are checked against the fixes).

## Secret of the Silver Blades (shop and temple)

The SotSB shop and temple (`sotsb-town.md` section 4–section 5; units `tpov_0079`, `tpov_006c` of the DOS v1.30 program).

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Shops of an unknown price class charge a leftover number | Buy prices the classes 1, 2, 4, 8, 16, 32, 64 and 128 (Curse's bug fixed for 16); a shop of any other class charges whatever its stack holds as a longint, while the list shows the item's value. No shipped script is known to set another class. | The price shown is charged. | tpov_0079:0469 (s156) | `sotsb-town.md` section 4 |

| SotSB Heal's amount wraps near full HP | The temple's Heal heals max HP − HP − 1d4 as a byte; within 1d4 of full HP the amount wraps and lowers HP (19 of 20 with a 4 rolled: 16). Curse's same bug. | The amount is never below 0. | tpov_006c:0201 (s156) | `sotsb-town.md` section 5 |
| SotSB Heal's disease removals unlocked | Heal removes the four diseases without the effect lock the disease entry sets (Curse's same bug). | Locked, as the disease entry. | tpov_006c:0201 (s156) | `sotsb-town.md` section 5 |
| SotSB Raise Dead's lost Constitution comes back | Raise Dead lowers only the current Constitution; the permanent score stays (Curse's same bug). | The permanent Constitution drops by one too. | tpov_006c:04c7 (s156) | `sotsb-town.md` section 5 |
| SotSB Raise Dead's max HP | Curse's rule: max HP minus rolled HP divided by a per-class sum (eight level bytes, the eighth an old level; the camp Fix's raise reads seven), which matches no rule of the game. | Max HP loses what the lost point gave by SotSB's own Constitution rule (the ability recalculation `tpov_0145:16c0` with its class table DS:4CA9), never below 1, as Curse's fix. | tpov_006c:04c7, tpov_00e1:28fe (s156, fixed s171) | `sotsb-town.md` section 5 |

Test: `SotsbShopProgramTests.Buy_matches_the_program` (other classes: the list only);
`SotsbTempleProgramTests` (the oracle with `AsProgram`, the fixes by hand).

## Secret of the Silver Blades (vault, s235)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| One vault for every save | `vault.dat` is written when the vault is left, for all saves of the folder (`tpov_0066:0060`): loading an earlier save loses or doubles what was moved since | The vault belongs to the save; an old save takes the present `vault.dat` once | `PorGame.SotsbVaultFile` | sotsb-town.md section 6 |

## Secret of the Silver Blades (spells)

The SotSB spell unit `tpov_0113` of the DOS v1.30 program (`sotsb-spells.md`).

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| SotSB: Strength on a creature with no class | (SotSB; Curse's bug carried over.) The Strength spell (35) rolls its gain by the target's classes (magic-user 1d4, cleric or thief 1d6, fighter 1d8). On a creature with none of them the gain is whatever was left in memory. | The creature gains 1d8, as a fighter (Curse's fix); exceptional Strength above 18 still only for a fighter or ranger, as the program decides it. | tpov_0113:2e2c (s156) | `sotsb-spells.md` section 9 |
| SotSB: Delayed Blast Fireball keeps another bead's terrain | (SotSB.) A delayed fireball bead remembers the ground under its square, to put back when it goes off. When another bead lies on the same square it takes that bead's remembered ground; but the search copies every earlier bead's remembered ground as it goes, so with no bead on that square the new bead remembers the last earlier bead's ground, from another square, and that ground appears when it goes off. | The bead remembers its own square's ground unless an earlier bead lies on the same square. | tpov_0113:5f5d (s156) | `sotsb-spells.md` section 10–11 |
| SotSB: Delayed Blast Fireball at level 16 never goes off | (SotSB.) A delayed fireball bead is tagged with the caster's level plus 16 × the bead's number, and the end of its delay looks the bead up by that tag ÷ 16. At casting level 16 or more the level spills into the number, so the bead is never found: it never goes off and its square stays marked for the rest of the fight. | The tag keeps only the level's low four bits (the end of the delay never reads them), so every bead goes off. | tpov_0113:5d90, tpov_00a4:30b1 (s156) | `sotsb-spells.md` section 11 |
| SotSB: spell 56 kills a creature with few hit points | (SotSB.) Spell 56 is meant to leave its target with 1–4 hit points: it deals the target's hit points minus 1d4. The difference is a byte, so a target with fewer hit points than the roll takes a wrapped number (about 255) and dies. | A target with fewer hit points than the roll takes no damage. | tpov_0113:3f02 (s156) | `sotsb-spells.md` section 14 |
| SotSB: the character page shows experience from 1,000,000,000 on wrongly | (SotSB.) The character page groups the experience with commas through a routine that reads it as a signed number and builds at most three groups: from 1,000,000,000 points the leading digits are lost (2,041,747,655 shows ",041,747,655") and above 2,147,483,647 the number shows as the tail of a negative one. | Every digit is grouped, read unsigned. Below 1,000,000,000 (every real character) both agree. | tpov_0151:0f32, tpov_0100:0041 (s157) | `sotsb-town.md` Y2 |
| SotSB and CoK: Down with no member selected makes a stray pointer the current member | (SotSB.) The member pick moves to the next member on Down by reading the current member's link; with no member current it reads the link at 0000:019D (the interrupt table, one byte into int 67h's vector) and, when those bytes are not zero (an EMS driver is loaded), makes that the current member, a pointer to no character; with zeros it picks the first member. The Amiga pick (h0:24b6a, s162) does the same on Down / keypad 2 / 1, reading the link at address 0x13A (the 68000 exception vectors). | Down with no member current picks the first member (both programs). | tpov_0100:39ae and CoK's tpov_00a8:3334 (the same code, link at 0000:017F; read s227), `PartySelection.SelectSotsb` (s157, `sotsb_member_oracle.py`); h0:24b6a, `PartySelection.SelectSotsbAmiga` (read, not run) | `sotsb-start-menu.md` (character gate) |

Test: `SotsbSpellProgramTests.Routines_match_the_programs_DS_8A8E` (the no-class cases of 35 left out).

## Secret of the Silver Blades (Aim)

Aim `tpov_00c9:37db` and its cursor walk `:302d` of the DOS v1.30 program (`sotsb-party.md` section 8).

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| SotSB: Aim offers Target with no creature after a walk left by Escape | (SotSB.) Leaving the cursor walk (Manual) with Escape or Exit hands Aim no creature and the walk's starting square, but Aim keeps the walk's "allowed" flag of the last square the cursor stood on. When that square could be taken, Aim's menu shows Target with an empty panel; T then makes the attack on no creature (`:2e7c` reads through a nil pointer) or gives a creature spell no creature. | No creature is offered only when the aim allows bare squares (an area spell); otherwise Target is not shown there. | `FightMenu.SotsbTargetOffered` | `sotsb-party.md` section 8 "Aim" |

Test: `SotsbMovesProgramTests.Aim_and_its_walk_match_tpov_00c9_37db` (those cases compared up to the menu that differs).

## Secret of the Silver Blades (camp Fix)

The camp's Fix `tpov_00e1:2f86` of the DOS v1.30 program (`sotsb-town.md` section 2).

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| SotSB Fix's capacity | (SotSB; Curse's FIX has the same fault.) The Fix rest is shortened when the party misses less HP than its clerics could cure, but the cure capacity starts from a stack word the program never sets: it holds 14 (the count of the copy just before), so Fix rests shorter than meant. | The capacity starts at 0. | tpov_00e1:23d1 (s157) | `sotsb-town.md` section 2 |
| SotSB Fix's stale slot times | A member who cannot cast after a cleric re-uses that cleric's slot times, so the cleric's capacity is counted twice and the rest gets shorter. | A member who cannot cast counts nothing. | tpov_00e1:23d1 (s157) | `sotsb-town.md` section 2 |
| SotSB Fix's divide error | The rest time is divided by the capacity over the missing HP taken as a byte; a quotient of 256, 512… gives 0 and the program stops with a divide-by-zero error. | The rest time is left undivided. | tpov_00e1:23d1 (s157) | `sotsb-town.md` section 2 |
| SotSB Fix's Cure Disease never runs out | One Cure Disease (memorised, or one slot) cures every diseased member: its count is never lowered. Every other cure counts down. | One per member cured. | tpov_00e1:28fe (s157) | `sotsb-town.md` section 2 |
| SotSB Fix's Cure Blindness cures the wrong member | When a member is blind, Fix removes the blindness of the current (selected) character instead, names that one, and never lowers the count. | The blind member is cured and named, one per cast. | tpov_00e1:28fe (s157) | `sotsb-town.md` section 2 |
| SotSB Fix's Heal and Raise Dead | (As the temple's, `SotsbTemple`.) The memorised Heal removes the diseases without the effect lock; Raise Dead lowers the current Constitution but not the permanent one, so a later recalculation gives the point back; max HP by the temple's rule. | Locked; both scores drop; max HP as the temple's fix (s171). | tpov_00e1:28fe (s157) | `sotsb-town.md` section 2 |

Tests: `SotsbCampFixProgramTests.Fix_matches_the_program` (600 oracle cases, the program's way), `One_cure_cures_one_member`.

## Secret of the Silver Blades (thief skills)

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| SotSB human thieves get the Half-Orc's skills | SotSB reorders the races of Curse's thief race table (its rows 1..5 hold Curse's rows of the same race), but row 6, SotSB's Human, still holds Curse's Half-Orc row instead of Curse's Human row (all 0). A human thief's skills are raised and lowered by the Half-Orc's adjustments. | A human gets no race adjustment, as in Curse. | tpov_0164:0ac6, the table DS:4D3D (s160) | `sotsb-program-tables.md` |
| PoD human thieves get the Half-Orc's skills | The same row in PoD: its thief race table (races 0..5, elf first) holds the Half-Orc's adjustments (−5, +5, +5, 0, 0, +5, +5, −10) in row 5, PoD's Human. | A human gets no race adjustment, as in SotSB's fix; to apply when PoD's recalculation is ported (the rules file keeps the program's bytes). | tpov_0102:0970, the table DS:6E73 (s175) | `pod-program-tables.md` |

Test: `SotsbRecalcTests.A_human_thief_gets_no_race_adjustment_unless_faithful`; the program oracles (recalculation,
creation, training, class change) run with `FaithfulHumanThiefRow`.

## Secret of the Silver Blades Amiga (start menu Load)

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| SotSB Amiga: giving up a hall Load quits the game | In the training hall's start menu (PROGRAM 0), or in the camp (its Load, h0:2516, s164), Load with Yes to "load anyway?" leaves the menu with the load flag set; the area loop removes every member and shows the slot list; giving that list up then quits the program to Workbench, since the load routine calls the exit when its flag is set and no save was picked. | Under the Amiga keys the menu goes on with nobody (the members removed, as the Amiga did, DS:67F5 set); from the camp the same (the menu on the running game). | h0:27aa4–27aac → h0:38f6e (s163) | `sotsb-start-menu.md` section 2 |

Test: `SotsbHallFlowTests.The_amiga_hall_load_asks_and_leaves_the_area_when_given_up`.

## Secret of the Silver Blades Amiga (fight)

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| SotSB Amiga: Turn on the fight menu does nothing | The Amiga program still offers Curse's "Turn" on the fight's turn menu to some characters (on two class-level tests), and the menu accepts T or a click on it, but the turn's dispatch has no case for it: the menu just comes back. SotSB has no turning (the DOS program never offers the word). | The word is not offered, as in DOS. | h0:4122–4144 (offered), h0:4238 (accepted), h0:3f1c (no T case) (s164) | `sotsb-g9-gate.md` (the map areas) |
| SotSB Amiga: Escape at the new file name drops the character | Remove on the start menu writes the character to the roster; when its file exists and "Update NAME?" is answered No, Escape at "New file name:" gives the write up, but Remove takes the member out of the party anyway: the character is gone, its progress since the last roster write lost. | The write is given up and the member stays in the party. | h0:273d6 (no write), h0:1813c–18146 (the removal h0:1bd0a regardless) (s164) | `sotsb-start-menu.md` (roster files) |

Test: `FightMenuTests.Sotsb_turn_menu_offers_no_turn`.

## Secret of the Silver Blades (title music on the AdLib)

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| SotSB: the AdLib, CMS and Innovation title music's instruments all come from part 0 | The music driver in `SOUND.DAX` reads each AdLib (and, s170, CMS and Innovation) instrument from its library by adding up the sizes of the parts before it, but it reads those sizes from the wrong segment (its own data segment instead of the stack), so it adds whatever memory holds there. DOSBox-X plays the music as if every instrument were the library's first (as the program does with that memory zero): the third voice plays the first voice's sound instead of its own (an octave-up instrument with tremolo); on the CMS and the Innovation the AdLib's bytes are read as their instruments (mostly noise, near silence on the SID). | Each instrument is its own part: the third voice plays its own sound; the CMS plays its chord layers and the SID its sawtooth envelopes (checked s170 against DOSBox-X running a copy with the reader patched). | `SOUND.DAX` block 1, CS:01CB / CS:01DA (the part reader CS:0124) (s169) | `sound.md` section 9.5 "AdLib output" |

Test: `SotsbMusicTests.The_adlib_instruments_are_their_own_parts_when_played` (the oracle runs, with zero memory, are
matched by `partsAsOracle`). DOSBox-X check (s169): a capture against the engine's render with all parts 0 and with
the fix: in the ten semitone bands where the two renders differ most, DOSBox-X is 0.4 dB from the all-part-0 render
and 2.7 dB from the fixed one.

## Secret of the Silver Blades (stitched automap)

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| SotSB: block 81's big-map pair drifts a row | The frost giant village (ECL3 block 81) keeps the party's square on the crevasse's big map in `$4CFD` / `$4CFE`. Both entries, block 82's entry and every step counted from them place the village's map at offset 49, 79, but its three escort moves write pairs at offset 49, 80 (2,15 → 51,95, where a walk from an entry gives 51,94), and the step routine does not count the king's bedroom door (wall 7 at 0,11 north), which leaves the same one-row offset. The pair is only shown on the position line, which then reads one row too far south until the party leaves. | The position line keeps the program's value; the automap (MAP EVERYWHERE / REVEAL MAP) places block 81 by its map's own offset, so the village is not drawn a row lower. | ECL3 block 81 `$8F4E`, `$9481`, `$9633`, `L8131` (s170) | `automap.md` "Stitched areas" |
| SotSB: block 80's remorhaz leaves the pair a square off | On the crevasse (ECL3 block 80), stepping west from 6,3 onto 5,3 (event 7, `$4C05` = `$4C6B` = 0) before the remorhaz is beaten (`$4CA5` AND 8) runs `L8D09`: a wall of ice blasts the party back (its line), the party is put back on its old square (`$4BF0` / `$4BF1`, `CALL $2DCB`), but the pair the step routine already counted (`$4CFD` one less) is not put back, unlike the push-backs that restore it (block 82 `L891C`, block 32 `L8983`). The fight that follows writes no pair either. DOSBox-X (s190): 6,3 at 33,77 before, the line reads 32,77 on 6,3 after the won fight, 5,3 then 31,77; the pair stays a square west for the rest of the stay (block 80's entries write it afresh). | The position line keeps the program's value; the automap places the party by a known square (6,3 lies on 33,77, `EclAreaLoopRules.StitchedAnchors`) and adds the difference to the pair until the script changes (kept in the save's automap section), so the crevasse is not drawn a square west after the fight. | ECL3 block 80 `L8D09` (s189, DOSBox-X s190) | `automap.md` "Pair slips" |
| SotSB: block 32 counts a step on some arrivals | When the party arrives in the Ruins of Old Verdigris (ECL1 block 32) its init writes the entry's square and pair from its tables, and then the area loop's pass after a script switch runs the step vector, whose step routine counts the wall ahead into the pair whenever that wall is below 3 (`L8769` → `L87A5`) without the party moving. That happens for the arrivals from the crevasse (entry 12, 5,1 W: the line reads 83,9 at the arrival and the pair is already 82,9, then 81,9 one step on) and from block 34 (entries 10 and 11); the other entries face a wall of 3 or more. Every entry's table pair otherwise fits the network the main entry walks. DOSBox-X s190. | The position line keeps the program's value (and, as in the program, the arrival's line stands until the next command); the automap places those arrival squares on the tables' pairs (`StitchedAnchors`) and corrects the pair from there. | ECL1 block 32 `L8769`, `L87A5`; the switch pass (s190) | `automap.md` "Pair slips" |
| SotSB: block 32's mine arrival is placed four squares off | Coming up from the mines (entry 9) the init's table puts the party on 4,13 facing east at a pair two squares east of where the rest of the ruins puts that square; the switch pass then counts the wall ahead (one more east), the mine square's event (guards, then the question whether to go down) moves the party to a stored square, and refusing runs the ruins' own push-back (`L8983`), which moves the pair one square towards the old square 3,14 along whichever axis differs first and puts the party there. The party ends on 3,14 with a pair three to four squares off the ruins' network (DOSBox-X s190: 48,39 or 47,38 where the network has 44,39). | The position line keeps the program's value; the automap places 4,13 and 3,14 of that room on the network's squares (`StitchedAnchors`), so the ruins are not drawn twice. | ECL1 block 32 `$9DB8` / `$9DC7` entry 9, `L95C8`, `L9774`, `L8983` (s190) | `automap.md` "Pair slips" |
| PoD: Buy in a shop of an unknown price class charges a stale word | (PoD.) Buy prices the stock by global byte 0x27 ($0028) through the classes 1, 2, 4, 8, 16, 32, 64, 128; for any other class it sets no price and charges whatever word its stack holds (as Curse and SotSB). The shipped scripts set 16. | The price shown is charged (the value as it is). | `tpov_0052:0484` (s176) | `pod-town.md` section 2 |
| PoD: ROB of the whole party unreadies on the current character | (PoD; the same fault as SotSB's.) ROB with v1 ≠ 0 walks every member, but the unready `tpov_00aa:1845` it runs on a taken readied item works on the current character DS:9CEE: its hands and readied slots and the item handler `tpov_00aa:1675` act on the current character for another member's item. | The item is unreadied on the member it is taken from (`PodRob.Items`, the VM's `PodUnready` hook). | `tpov_0055:1399`, `tpov_00aa:1845` (s176) | `pod-town.md` section 5 |

Test: `AutomapStateTests.Block_81_lies_at_its_maps_own_place_whatever_an_escort_writes`.

## Pools of Darkness (fight AI)

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| PoD: the AI's area worth loses its list for spell 1 | Judging whether an area spell is worth casting round a target, the AI walks the list of creatures round that target; for spell 1 the worth of each creature runs a search of its own that rebuilds the same list, so the rest of the walk looks at that creature's neighbours instead. | The walk keeps the list it started with. | PoD `tpov_00a1:41ef`, `:3e58` → `tpov_00ec:2a6f` (s176) | `pod-combat-ai.md` section 2 |
| PoD: the player's Aim attacks nothing | In attack mode the Aim menu offers Target with no creature under the cursor after a Manual walk left by Escape, and a walk in attack mode that may take squares ends on an empty one; Target then runs the attack with a nil creature, reading its side and square from address 0 (SotSB's Aim has the same fault). | Target is offered in attack mode only on a creature, and an attack on no creature is not made (no target taken). | PoD `tpov_00a1:2abb`, `:2ca5` (s176) | `pod-combat-ai.md` section 11 |

## Pool of Radiance Amiga (overland special locations)

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| PoR Amiga: the overland's site rules 4, 5 and 7 broken | The Amiga copy of the overland view (hunk 25 +0x1AD6; tables equal to DOS's: the 44 × 36 grid hunk 31 +0x1A84 = DOS 0xFE08 of the expanded image, the nine site records hunk 26 +0x1E8 = DOS's) tests bit 0 of $4A7C for location 4 (DOS bit 3, `tpov_03cd:0000`), and for 5 and 7 does `move.w $340(a1),d1; move.l d1,d2; clr.w d2; beq` (+0x1C46, +0x1CA8): the upper word of a register a `moveq` just set, always 0, so locations 5 and 7 are never drawn (DOS: when bit 1 / bit 0 of $4AA0 is clear). The scripts are DOS's, so bit 0 is another flag | DOS's rules under every art (`OverlandMap.SiteShown`) | `OverlandMap.DrawnTile` | geo-format.md "Amiga" (s173) |

Test: `OverlandMapTests.The_amiga_ports_broken_site_tests_are_not_copied`.

## Pools of Darkness (effect handlers)

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| PoD: the summoned hammer is not readied | Effect 0x17 makes a hammer item and means to ready it when nothing is readied, but its search walks one item past the hammer it finds, so it readies the item after the hammer in the list (or nothing when the hammer is last): SotSB's bug, unchanged. | The hammer itself is readied. | PoD `tpov_007c:068b` (s176) | `pod-effects.md` section 2 |
| PoD: level drain on a creature without levels | Effects 0x65 / 0x66 drain the highest class level; when the target has no class level at all, the class index is an uninitialised stack byte, so the drain writes outside the level bytes of the record. | Nothing is drained. | PoD `tpov_007c:24f9` (s176) | `pod-effects.md` section 2 |
| PoD: Constitution outside 4..20 in the save bonus | Effects 0x5E and 0x61 add a Constitution band bonus to the saving throw; outside the bands the program adds an uninitialised stack byte. | No bonus outside the bands. | PoD `tpov_007c:2078`, `:212c` (s176) | `pod-effects.md` section 2 |
| PoD: a handler that removes its own effect | Taking an effect off runs its handler first and unlinks the record after. Effect 3's handler takes effect 3 off again when its value is used up (no more than the carrier's two damage bytes), also when it is the removal that called it, finds the same record still in the list and calls itself again, without end, until the stack runs out. | A removal of effect 3 already under way for a record is not started again: the handler runs once, its line shows once, the record goes. Earlier engine builds stopped the recursion at depth 32 (32 copies of the line). | PoD `tpov_00e2:0104` with `tpov_007c:017a`; `EffectHandlers.RemoveEffect` (s188) | `pod-effects.md` section 2 |
| PoD: cold damage doubled by the "game saved" flag | Effect 0x36's handler doubles cold damage (element bit 1) when the last saving throw failed, as Curse's does, but reads DS:94D5, the start menu's "saved since the last change" flag, where its fire twin 0x32 (`tpov_007c:1237`) reads the save DS:A7E7: the doubling follows whether the game was saved, not the throw. | The handler reads the last saving throw. | PoD `tpov_007c:126e`, the host's feed `EffectHandlers.PodFeedSave` (s186) | `pod-effects.md` section 2 |

| PoD: damage of 256 or more shown as its low byte | Non-weapon damage `tpov_00e2:1d19` words "takes n points of damage" from DS:A7D8 (a word) but passes only its low byte to the number's conversion (`:1d99` mov al / push ax / root 047f:0fb2), so 300 points read "takes 44" (the damage itself is the word) | The whole word is shown (`PodOutsideEffects.DamageText`, outside a fight; s189) | PodOutsideEffects | pod-effects.md section 3 |
Test: `PodEffectHandlerTests.Ported_handlers_match_the_program` (the residue cases are left out).

## Pools of Darkness (training)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| PoD: a negative Constitution bonus gives a multi-class about 127 hit points | The hit-point roll on a level-up (`tpov_00aa:36ba`) sums each raised class's Constitution bonus (DS:719C: −2 / −1 at Con 3..6) in a byte and divides it by the classes held unsigned: a cleric / magic-user with Con 4 rising in both gets 0xFE / 2 = 127 hit points more instead of one less. SotSB's `tpov_00ef:4840` has the same division (not fixed there yet) | A signed division (−2 / 2 = −1) | `PodTraining.HitPoints` (`FaithfulConDivision` false) | `pod-start-menu.md` section 5 (s176) |
| PoD: Modify's Keep divides a negative Constitution sum unsigned | Keep sets the rolled HP 0x17C to the maximum less the summed Constitution adjustment (`tpov_00ec:3d89`, −2 / −1 at Con 3..6) times the levels, divided by the classes; the sum is a byte divided unsigned, so a Con 3 cleric / magic-user 3 / 3 gets 0xB2 − 122 instead of 0xB2 + 6 | A signed division | `PodModify` (`FaithfulConDivision` false) | `pod-start-menu.md` section 4 (s176) |
| PoD: the experience cut before the question | Train cuts the experience to one below the next threshold before the training question, so the excess is lost on No (SotSB's order, decided s156) | Cut only on Yes | `PodTraining.Train` (`CutBeforeQuestion` false) | `pod-start-menu.md` section 5 (s176) |

Tests: `PodModifyTests.Keep_divides_a_negative_constitution_sum_signed`, `PodTrainingTests.A_negative_constitution_bonus_is_divided_signed`, `PodTrainingTests.The_experience_is_cut_only_when_the_character_trains`.

## Pools of Darkness (sound)

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| PoD effects play their file header | The effect player hands DigPak each ZOUNDS.DAX block whole, from its first byte, at 9000 Hz: ten of the eleven blocks are 8SVX files, so their 104-byte FORM / VHDR / NAME / ANNO header plays as samples (about 12 ms of noise) before the sound | Only the BODY chunk plays (block 4, which has no header, whole); still at 9000 Hz, the program's rate | PoD `root:6c90`, the table filled by `tpov_0079:0120` (s176; read in the program, heard in DOSBox-X: the header's 104 samples, louder than the sound, before every effect) | `sound.md` section 11.3 |

Test: `PodSoundTests.The_effects_are_the_zounds_bodies`.

## Pools of Darkness (recalculations)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| PoD ability recalculation, effect 0x3E | At Constitution 20 and up the hit-point recount (mode 4 of `tpov_00e2:186e`, `:1bcc`) appends effect 0x3E every time it runs (`tpov_00e2:13e5` does not look first), so an imported character whose recount runs twice carries two, and the list grows a record per recount (SotSB's same bug). | Added only when missing. | `PodRecalc.Abilities` (`FaithfulConEffect` false) | `pod-characters.md` section 7 (s176) |
| Stats of an unreadied item (PoD) | The same as Curse's and SotSB's: the import's and save load's tail (`tpov_006e:1a51`–`:1a6a`) runs the class recalculation, which unreadies items the classes cannot use, after the stat recalculation counted them (hands, to-hit, damage, AC), and the next load changes the record again. | After an unready the stat and class passes run again (`PodRecalc.ImportRecalcs`, `faithful: true` keeps the program's). | `PodRecalc.ImportRecalcs` | `pod-characters.md` section 7 (s176) |

Tests: `PodRecalcTests.Pod_con_effect_0x3E_is_added_once`, `PodRecalcTests.Pod_import_recalcs_rerun_after_an_unready`.

## Pools of Darkness (fight)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| PoD ageing, the witness count and the warning flag | The ageing test at a fight's end (`tpov_005f:03e1`, SotSB's `tpov_0089:0387`) counts the witnesses of a death of age in a local it never sets (stack residue: which last page shows depends on the stack), and for a creature that dies it tests the warning flag it sets only for one that does not (the previous creature's flag, or stack residue for the first: a stale warning line may show before the death pages). | The count starts at 0; no warning for a creature that dies. | `PodAging` with `SotsbAging.AfterFight` (s176) | `pod-combat.md` section 5 |
| PoD Dispel Magic against a stronger cloud | Dispel Magic tests each stinking cloud or cloudkill around the aimed square. For a cloud of a higher level than the caster the chance should drop by 2 per level of difference, but the program takes the level from the last magical effect it tried to dispel on the targets (or an older value) instead of the cloud's, so the chance against a stronger cloud is close to random. | The chance uses the cloud's own level (as Curse does). | tpov_00bb:2f81 (s185) | `pod-spells.md` section 5 |
| PoD: Dimension Door onto a taken square | As Curse's: Dimension Door aimed at a square another creature, a wall or the void holds leaves the caster in play with no icon, off the map for the rest of the fight. | The caster stays where it was (the spell is spent). | tpov_00bb:45ec, tpov_0135:122b (s185) | `pod-spells.md` section 7 |
| PoD: Gate beside the map's edge | Spell 126 brings the waiting creatures in beside a creature on the map, trying the eight squares round it. A square off the map is skipped without moving on to the next direction, so with that creature at the edge the game never returns (it hangs). | The square off the map is skipped and the next direction tried. | tpov_00bb:62b4 (s185; the oracle case never ends) | `pod-spells.md` section 7 |

## Pools of Darkness (temple and heal)

| Bug | What the original does | What the engine does | Where | Spec |
|---|---|---|---|---|
| Heal past 255 | Every heal (temple cures, spells, rest) adds the amount to the hit points in a byte before capping at the maximum, so a member near 255 hit points healed past 255 wraps to a few points (250 of 255 healed by 10 drops to 4). | The heal adds without the wrap and caps at the maximum (every game since s221, wide HP: `EffectHandlers.HealWrapsAsProgram` keeps the wrap for the oracle tests). | PoD `tpov_00e2:212c` (s176) | `pod-town.md` section 7 |

| ADDNPC with a full party (PoD) | ADDNPC `tpov_0040:1c1b` calls the loader `tpov_006e:1e05`, which does nothing with eight members (global byte 0x1F above 7), then still writes 0x147 := (morale >> 1) \| 0x80 and runs the stat recalculation on the current member (DS:9CEE): that party member becomes an NPC (morale, NPC handling in fights and on leaving). | Nothing happens when no NPC joined (`faithful: true` keeps the program's write). | `PodNpcLoader.AddNpc` | `pod-characters.md` section 3b (s176) |

Tests: `PodRecalcTests.Pod_con_effect_0x3E_is_added_once`, `PodRecalcTests.Pod_import_recalcs_rerun_after_an_unready`,
`PodNpcLoaderTests.Pod_addnpc_with_a_full_party_leaves_the_current_member`.

| PoD attack, a defender out of view faces away | The attack `tpov_00a1:18b9` turns a defender attacked fewer than twice (and not from behind) toward its attacker by storing the direction + 4 (mod 8) and letting the icon redraw `tpov_0135:0baf` store the direction; the redraw runs only for a defender in the 7 × 7 view (`tpov_0135:0805`), so one out of view is left facing away from its attacker, and the next attacks from that side count as rear attacks (rear AC) and may be backstabs. SotSB's `tpov_00c9:16c7` stores the direction itself. | The defender faces its attacker, in view or not. | `Fight.MakeAttackPod` (s176) | `pod-combat.md` section 6 |
| PoD after combat, like items bundled by a self-compare | Gathering the defeated monsters' items into the treasure, the bundling `tpov_004f:0000` compares three of an item's bytes (+0x3C..+0x3E) with the same item's own bytes instead of the other item's, so items differing only there are merged into one stack. | The bytes are compared with the other item's. | `PodAfterCombat.Bundle` (s176) | `pod-after-combat.md` section 6 |
| PoD after combat, experience share divided by 0 | The share `tpov_004f:0247` divides by the number of party members still counted; when none are, the program halts with run-time error 200. | The share is 0. | `PodAfterCombat.Share` (s176) | `pod-after-combat.md` section 6 |
| PoD after combat, a fled party's freed treasure | After a flight the summary `tpov_004f:0b99` frees the treasure's items but keeps the list's head, so the treasure line and the loot menu still see the freed items. | The treasure is emptied. | `PodAfterCombat.Summary` (s176) | `pod-after-combat.md` section 6 |

## Pools of Darkness (member pick)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| PoD member pick, a click on a name answers with another member | The pick `tpov_00ec:3497` (the target of a camp spell, Trade, Lay on hands, Cure, WHO) lights the member clicked, but the menu's mouse code (`tpov_0108:1009`) compares the click with the current member and a remembered one (the member current when the pick started, or the last one clicked), not with the lit one: a click on either of those answers the menu at once with whoever is lit, so clicking one character can pick another. | A click on a name other than the lit one lights it; a click on the lit name picks it. | `PodMemberPick.Run` (s186) | `pod-explore.md` section 11 |

## Pools of Darkness (save and load)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| PoD load menu stray key | Load Saved Game's "load from where?" (`tpov_006e:203e`) sets the folder and file kind only for Pools and Secret; any other key that is not Escape (an arrow, a function key) goes on to the slot list with whatever folder the last load or Add left, or none set at all, so the list can show another game's saves or nothing. | The question is asked again. | `PodSaveMenus.LoadSlot` (s186) | `pod-start-menu.md` section 1 |

## Pools of Darkness (combat AI)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| PoD AI readying loop | The move / attack `tpov_0062:0c1a`, holding a ranged weapon that is not thrown (range byte 2 or more, `tpov_00ec:3280`) with an enemy adjacent, readies (`tpov_0062:14e5`) and leaves with "not done"; the turn `tpov_0062:000f` calls it again while not done. When the readying keeps the ranged weapon (cursed, a swap the class or slots refuse, a range-2 weapon without flag bit 3 that the readying counts as melee) the same branch runs forever: the screen freezes, keys are not read, the CPU spins (seen in s211 on an allied creature's turn). | Two calls in a row that did nothing but ready end the creature's actions (`Finish`). | `PodAi.Turn`, `PodAi.ReadiedOnly` (s212) | `pod-combat-ai.md` sections 14, 19 |
| PoD: the computer's first memorised spell | The computer's spell list (`tpov_0062:02e8`) begins at the second of the 141 memorised spell places, so it never casts a spell that stands in the first, for an enemy or a member on Quick. The Dark Queen of Krynn's program begins at the first. It hardly shows: the game's own monsters leave the first place empty, and the camp fills it last. | The list begins at the first place. | `PodAi.SpellOrder` (s238); `SpellOrderAsProgram` keeps the program's way for the oracle test | `pod-combat-ai.md` section 15 |

Tests: `PodAiReadyLoopTests.A_kept_ranged_weapon_with_an_enemy_adjacent_ends_the_actions`, `PodAiSpellOrderTests`.

## Champions of Krynn (rules tables)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK thief race rows | The thief skill race adjustment DS:3970 (indexed by the record's race 0x5A, `× 8`, in tpov_00f7:0b9f) holds Curse's rows dwarf, elf, gnome, half-elf, halfling, half-orc, human in rows 0..6, while CoK's races 0..6 are Silvanesti, Qualinesti, half-elf, mountain dwarf, hill dwarf, kender, human (the race names DS:1140, 16 bytes each): a Silvanesti thief gets the dwarf's adjustments, a Qualinesti the elf's, a half-elf the gnome's, a mountain dwarf the half-elf's, a hill dwarf the halfling's, a kender the half-orc's (user decision s220: a bug) | Each race reads its own Curse row: both elves the elf row, half-elf the half-elf row, both dwarves the dwarf row, kender the halfling row, human the human row (all 0); race 7 (Monster) and other values as read `[?]`. `FaithfulThiefRaceRows` gives the program's way (the oracle tests). The decoded table keeps the program's bytes | `CokRecalc.ThiefRaceRow` (tpov_00f7:0b9f), the table `CokProgram.LevelTables` | re/cok-explore.md section 3, re/cok-program-tables.md section 4 |

Tests: `CokRecalcTests.Thief_race_rows_read_the_matching_curse_row_unless_faithful`,
`CokProgramTests.Thief_race_rows_are_curses_dwarf_to_human_rows` (the table as read); the oracles
(`CokRecalcTests.Recalculations_match_the_program`, `CokExploreProgramTests.Thief_skills_match_the_program`) run with
`FaithfulThiefRaceRows`.

## Champions of Krynn (record recalculation, s219)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK thief skills read a stray bonus | `tpov_00f7:0b9f` adds a local to every thief skill that only an item of kind 0x0B sets (Curse's "Thief skills +7"); on LoadChar the local holds stack residue: 7 under emulation, and the shipped CHRDATA4 thief's skills are 7 above the table sums. | The bonus is 0 (`CokRecalc.ThiefResidue`); the oracle test sets 7. | `CokRecalc.ThiefSkills` | `cok-rules.md` section 1 |
| CoK thief-skill bonus of a special item | The same routine keeps an item of kind 0x0B's +5 for the six skills after the first two (Curse's bug, unchanged in CoK). | First two skills only, unless `CokRecalc.FaithfulSpecialBonus`. | `CokRecalc.ThiefSkills` | `cok-rules.md` section 1 |
| CoK items never change Intelligence or Wisdom | The ability recount (`tpov_00db:1743`) works out Intelligence and Wisdom from the permanent value and the readied items (a +1 item of kind 8, an item fixing Intelligence at 7 or 3) but never writes the result back: those items do nothing, and Heal's recount after removing an effect leaves both as they were (s221). | Both are stored as Dexterity is (the permanent value with the items' changes, or the fixed value). `asProgram` keeps the program's way (the oracle test). | `CokAbilities.Recalculate` | `cok-items.md` section 10 |

Test: `CokRecalcTests.Thief_skill_bonuses_are_fixed_unless_faithful` (the oracle test runs faithful with residue 7); `CokAbilitiesFixTests` and `CokEffectsProgramTests.Cok_abilities_match_tpov_00db_1743` (fixed path against the program on 800 cases: only Int / Wis and wrapped HP differ).

## Champions of Krynn (turn undead, s220)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK AI turn gate reads an uninitialised limit | The AI's "can turn" test (`tpov_005b:024b`) calls the target search `tpov_0088:14a2` with the row limit in an unset stack byte ([BP-6]): whether a monster cleric sees a target to turn depends on stack residue | The limit is 13, as the turn itself starts (`tpov_0088:12b7`) | `FightKit.WireCokTurn` (`MonsterAi.CokTurnTarget`) | re/cok-combat.md section 6 |

No Faithful switch: the residue is not a value an oracle can choose (the gate oracle passes the limit it is given).

## Champions of Krynn (temple and shop)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK pool paid down to 16 bits | When the pool pays a temple price, a Buy or an Id (`tpov_0044:00f2`, `tpov_004a:0484`, `tpov_00a8:2a59`), `tpov_00b3:018f` takes the remainder as a word: a pool worth more than 65535 steel after paying loses the rest | The whole 32-bit remainder stays in the pool's steel | `CokShop.Pay`, `CokShop.Buy`, `CokShop.Identify` (`asProgram` keeps the word) | re/cok-items.md sections 7, 8 and 12 |
| CoK Heal removes diseases without the lock | Heal (`tpov_0044:044c`(4)) removes the six diseases with the effect lock DS:6B38 at 0, while the disease cure `:0323` sets it (Curse's bug, kept in CoK) | Removed under the lock, as the disease cure | `CokTemple` (`AsProgram` keeps it) | re/cok-items.md section 7 |
| CoK Raise Dead's lost Constitution comes back | Raise Dead (`tpov_0044:0688`) lowers only the current Constitution 0x19; the permanent 0x18 stays, so the next recalculation `tpov_00db:1743`(4) gives the point and its hit points back (Curse's bug, kept in CoK) | The permanent Constitution drops by one too | `CokTemple` (`AsProgram` keeps it) | re/cok-items.md section 7 |
| CoK Raise Dead's max HP | The lost point takes max HP minus rolled HP divided by PoR's per-class sum (Curse's bug, kept in CoK) | Max HP loses what the point gave by CoK's own Constitution rule (`CokAbilities.ConstitutionHitPoints` with DS:3903, old minus new), never below 1; without the table it is left as it is | `CokTemple` (`AsProgram` keeps it) | re/cok-items.md section 7 |
| CoK Buy price for another class | For a shop price class outside 1, 2, 4 .. 128, Buy charges an uninitialized local while the list shows the value (Curse's bug) | Charges the value the list shows | `CokShop.BuyPrice` | re/cok-items.md section 8 |

Tests: `CokTempleProgramTests`, `CokShopBuyProgramTests` (the program's way under `AsProgram` / `asProgram`), `CokShopBuyProgramTests.Other_price_class_charges_the_value_shown`.

## Champions of Krynn (ECL)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| ADD EP with no class level | 41 ADD EP (tpov_003e:377e–37a7) divides the amount by k, the number of class-level bytes +0xF9..+0x100 above 0, with a 16-bit `DIV CX` before it tests +0x189 (in play): a record with k = 0 stops the program with a divide error, in play or not | The record gets nothing and a diagnostic is logged; the others get their share | `CokEclRules.AddEp` | re/cok-ecl.md section 7.11 |

Test: `CokEclPartyProgramTests.Add_ep_with_no_levels_adds_nothing`.

## Champions of Krynn (camp rest time, s220)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK rest time moves the moons | The rest-time check `tpov_00af:0517` carries the typed rest time with the clock's carry `tpov_00af:0459`, which runs the moons' midnight advance whenever the hours carry into days (retrore, cok12): a rest time of 24 hours or more steps the moons once more before any time passes, and the rest itself steps them again at each midnight | The rest time is carried with the plain carry; only the clock's midnights move the moons | `CampTime.Validate` (`faithfulKrynnMoons` keeps the program's way) | re/cok-camp.md |

Test: `CokHostWiringTests.Rest_time_carry_leaves_the_moons_unless_faithful`.

## Champions of Krynn (character sheet, s220)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK paladin loses the Con 17+ HP bonus | The Con HP adjustment (`tpov_00a4:257c`) gives Con − 14 at Con 17–19 to classes 2, 4 and 7 (fighter, ranger, knight), 2 to the rest: CoK swapped Curse's paladin (3, `tpov_00a7:24ee`) for the knight instead of adding it | Classes 2, 3, 4 and 7 get Con − 14 | `CokModify.ConAdjust` (`faithfulConClasses`, FaithfulConClasses, keeps the program's) | docs/plan/lanes/s220-M.md |

Test: `CokMapProgramTests.Paladin_gets_the_con_bonus_unless_faithful` (the oracle test runs the faithful switch).

## Champions of Krynn (effect handlers D2, s220)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK Constitution save bonus outside its table | Handler 94 (`tpov_0065:32a8`) adds 1–5 to the saving throw (types 0, 2, 4) by Constitution 4–6, 7–10, 11–13, 14–17, 18–20; below 4 or above 20 it adds an unset local (stack residue; 0xEE, that is −18, under the oracle) | Below 4 adds 0 (PoR's s50 fix), above 20 adds 5 | `EffectHandlers.CokD2`, `CokConSaveBonus` (`CokFaithfulConResidue` adds the given residue, the program's way) | docs/re/cok-effects.md |
| CoK level sum divided unsigned | Handler 110 (`tpov_0065:3643`, on removal) sets +0x5F to (level +0x100 + level +0x108 × second class active − 1) div 5 + 1, sign-extending the sum and dividing DX:AX unsigned: a sum below 0 overflows the quotient, a divide error that stops the game | The signed quotient | `EffectHandlers.CokD2` (`CokFaithfulLevelDivide` throws, the program's way) | docs/re/cok-effects.md |

Tests: `CokEffectsD2Tests.D2_handlers_match_the_program` (oracle, faithful switches on), `CokEffectsD2Tests.Con_bonus_outside_the_table_is_fixed`, `CokEffectsD2Tests.Negative_level_sum_divides_signed`.

## Champions of Krynn (effect handlers D4, s221)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK stench marks its carrier | Handler 79 (`tpov_0065:2b5f`, "emits an evil stench") makes each creature around the carrier on the other side save (type 4); one that fails and carries no 0x76 gets "is affected", but the effect add `tpov_00db:1285` is called with the carrier, so the carrier gains 0x76 (attack roll − 2) and the victim nothing | 0x76 goes on the creature that failed its save | `EffectHandlers.CokD4`, `CokStench` (`CokFaithfulStenchOnCarrier` keeps the program's way for the oracle) | docs/re/cok-effects.md |

Test: `CokEffectsD4Tests.Stench_marks_the_victim_not_the_carrier` (the oracle test runs the faithful switch).

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK acid pool on a body | Handler 70 (`tpov_0065:2037`, "dissolves into acid!") keeps the terrain under its new pool; on a body square (0x1F) it looks for the body there to keep the ground under it, but compares each body's square (DS:69F2 / 69F3 + 7k) with DS:710F / 7110 plus the direction (DS:1ED6 / 1EDF) indexed by its local BP-0xE, which the routine never writes (stack left over), so the body is found only by chance and the pool keeps 0x1F | The bodies are compared with the pool's own square; the last body there gives its kept terrain | `EffectHandlers.CokD5`, `CokAcidPool` | docs/re/cok-effects.md |
| CoK gate-in | Handler 76 (`tpov_0065:272a`, "gates in") walks the cells around each foe: (1) a cell off the map jumps past the direction's increment, so a foe on the map's edge hangs the program; (2) after a gate-in that failed with no creature waiting after it, the waiting walk is not checked again and the program gates the creature it stopped on (nil, or a creature not waiting, which comes in at full HP); (3) the foe walk past the list's end compares the nil record's side byte (0:018A), and with no foe at all it walks around the nil record's square | Off-map cells are skipped; the handler stops when the waiting creatures run out; the end of the list ends the foes as a creature of its own side does, and with no foe the one pass goes round the creature itself | `EffectHandlers.CokD6`, `CokGateIn` | docs/re/cok-effects.md |

Test: `CokEffectsD5Tests.Pool_on_a_body_keeps_the_body_terrain`; the oracle (`cok_effects_d5_oracle.py`) writes direction 8 (no step) to BP-0xE and the pool's square to DS:710F / 7110, so the program then runs the fixed comparison.

## Champions of Krynn (heal, s221)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK heal byte wrap | The heal `tpov_00db:21ea` adds the amount to HP (+0x197) in a byte, then caps at max HP (+0x62): a heal that takes HP past 255 wraps and leaves the creature with fewer HP than before (Curse's :23d5 does the same) | HP + amount on the int HP property, at most max HP | `EffectHandlers.CokRestoreHitPoints` | docs/re/cok-effects.md |

Test: `CokEffectsE2Tests.Heal_caps_at_max_hp_on_the_int_properties`.

## Champions of Krynn (effect handlers E3, s221)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK id 7 unset local | Handler id 7 (`tpov_0065:0208`) sets the pending damage DS:6B30 to a local + 1d6 + 2 + the Strength bonus next to the target (distance below 2), else a local + 1d4 + 1, where the local (the readied weapon's plus, item byte 0x32) is only written when a weapon is readied: without one it is whatever earlier calls left on the stack. | No weapon counts as plus 0. The program's value is stack residue, so there is no faithful switch; the oracle compares the dice and THAC0 of those cases, not their damage. | `EffectHandlers.CokWeaponBlow` | re/cok-effects.md section 2, id 7; `cok_effects_area_oracle.py` kind 0208 |

## Champions of Krynn (training, s221)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK negative Constitution HP on a multi-class level | The HP gain after Train (`tpov_00a4:4b3a`) sums each trained class's Constitution bonus (`:4789`, DS:3C53 signed: −2 at Con 3, −1 at 4–6) in a byte and divides it by the number of classes with a zero-extended byte (`XOR AH,AH; CWD; IDIV`): a two-class character with Con 3 to 6 gains about +127 HP max instead of losing one or two. HP fields are bytes and wrap past 255 | A signed division; HP on the int properties (no wrap), nothing below 0. `CokTraining.Faithful` keeps the program's bytes (the oracle tests) | `CokTraining.LevelUp` (`:4b3a`), `CokTraining.Advance` (`:567f`) | re/cok-party.md |

Test: `CokTrainingTests.Negative_con_bonus_divides_signed`.

## Champions of Krynn (start menu roster, s221)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK Add list NPC byte | The roster list `tpov_00a4:0453` that Add (`:37a2`) shows reads the NPC flag at record byte 0xF7 (the low byte of the jewelry value) instead of 0xE7 (+0xE7 >= 0x80 marks an NPC, as the join `tpov_009e:1989` reads it): NPC records stay on the list and a PC whose jewelry byte is 0x80 or more drops off it | The list reads 0xE7; `CokStartMenu.RosterNpcByte(faithful: true)` keeps the program's 0xF7 | `CokStartMenu.RosterNpcByte`, `PartyMenuFlow.CokRoster.cs` CokAdd | docs/re/cok-save.md |

Test: `CokStartMenuProgramTests.Roster_list_reads_the_npc_byte_not_the_programs_jewel_byte`.

## Champions of Krynn (damage side byte, s222)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK team count by any side byte | A hit that leaves a creature out of play in a fight (DS:4B49 = 5, `tpov_00e6:24d7`) decrements `DS:6B2C[(signed char) rec 0x18A]` with no range check: a side byte other than 0 or 1 lowers a neighbouring data byte (side 0xFF: DS:6B2B, the high byte of the treasure list pointer DS:6B28; side 2: DS:6B2E). Every shipped record holds 0 or 1 (MON*CHA: 80 at 1, 8 at 0), so no shipped play reaches it | Only sides 0 and 1 lower a team count; any other side byte changes nothing | `FightRules.InflictDamage` | re/cok-rules.md |

Test: `CokRecordWritesProgramTests` (the oracle `cok_record_writes_oracle.py` draws side bytes 2-255 too, checks the program's stray decrement, and the counts match).

## Champions of Krynn (casting time, s227)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK casting time past a full turn order | As Silver Blades (`tpov_00c9:2558`): a caster put back into the turn order walks down while the next slot has a higher initiative (or an equal one and 1d2 = 1). With all 0x48 slots full the walk reads "slot 0x49", the bytes after the table, as a creature pointer: it can roll an extra 1d2 or move that stray pointer into slot 0x48 and write the caster over the bytes behind it | The walk stops at slot 0x48 | `Fight.Postpone` (`tpov_0088:28bd`) | sotsb-party.md section 4b |

Test: `CokPostponeProgramTests` (`cok_h_oracle.py`, section postpone).

## Champions of Krynn (Aim, s227)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK Target with no creature | Aim's Manual walk left with Escape on a square with no creature returns to the candidate line (`tpov_0088:3b80`) with a nil target, still offering Target in attack mode: choosing it attacks the nil pointer's memory (`:3219`) | Target is offered only with a creature, or on a square when the caller takes squares (the area spells) | `FightMenu.SotsbAim.cs` | re/cok-rules.md |

Test: `CokAimProgramTests.Aim_matches_tpov_0088_3b80` (the oracle `cok_aim_oracle.py` marks the nil cases; ours is compared up to that menu).

## Champions of Krynn (area handlers, s227)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK id 48 empty list | "immolates" (`tpov_0065:15cd`) takes the number of creatures around the carrier as the search's count DS:6A32 − 1 in a byte. With nobody listed, not even the carrier (the search came back empty in 4 of 120 made-up cases, mostly with the carrier on blocked terrain; not seen in play), that is 255 and the loop damages 255 "creatures" read from the stack | The line only, no damage | `EffectHandlers.CokImmolates` | re/cok-effects.md |
| CoK effect 54 | Handler `tpov_0065:176b` is Curse's effect 54 with the same slip: cold damage doubles by DS:5885 (the game-saved flag) instead of by the failed save | Doubles when the save failed, as Curse's | `EffectHandlers.Cotab.cs` case 54 | "Curse effect 54" above |

Tests: `CokEffectsAreaProgramTests.Area_handlers_match_the_program` (4 of 120 cases have the empty list and are checked against the fix), `.Element_guard_176b_matches_the_program`.

## Champions of Krynn (combat AI, s227)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK AI readying loop | As Pools of Darkness: the AI's attack `tpov_005b:0d49`, holding a ranged weapon that is not thrown with an enemy adjacent, readies (`:1608`) and leaves; the turn `:004b` calls it again while the turn is not over. When the readying keeps the weapon (seen with a cursed one) nothing changes and the turn never ends. | The actions end after 200 passes without an end (`AI loop for ... did not end`). | `MonsterAi.Turn` | `cok_ai_oracle.py --rows`, kind `turn` (the cases marked `hang`) |

Test: `CokAiProgramTests.The_routine_matches_the_program(turn)`: the turn is endless in the program and cut short here in the same cases.

## Champions of Krynn and Secret of the Silver Blades (after the fight, s227)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| Fear after the fight | Fear (0x6F) and berserk (0x4D) give a party member the NPC byte 0xB3 and computer control until they end. The after-fight results (CoK `tpov_0047:0574`, SotSB `tpov_0072:0518`) end a list of effects that lacks both (CoK DS:038F, SotSB DS:1B42; Curse's list has its fear 0x8E, Pools of Darkness' has both again). So a member still frightened when the fight is won counts as an NPC: takes a share of the coins ("takes and hides"), and a party with only such members standing is destroyed after a win. | Both effects end, with their handlers, before the results are read | `AfterCombat.MindEffects`, `ResultsCotab` | SotSB: `sotsb_after_oracle.py` runs its results whole; CoK: `:0574` and DS:038F read, not run. SotSB's 0x6B (Curse's 0x89) is left alone: Pools of Darkness' list ends 0x6F and 0x4D, not 0x6B |

Test: `CokAfterCombatTests.Fear_and_berserk_end_before_the_results`; the program comparisons run with `EndMindEffects` off.

## Champions of Krynn (scripts, s228)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| CoK CHKPARTY's movement | CHKPARTY (`tpov_003e:1517`) knows the current movement only as selector $7C9F, Curse's old constant on the new base; the view cell of the movement is $7D1B, and the one script that asks (block 80 at 8869: is everybody at least as fast as 12?) names $7D1B. The handler writes nothing, the script compares its own menu answer (1) with 12, and running away from the minotaur gang in the streets always fails | $7D1B selects the movement too (record +0x198), as in Curse: a party whose slowest member moves 12 or more gets away | `CokEclRules.MovementSelectorFixed` | re/cok-ecl.md section 7.2 |

Test: `CokEclPartyProgramTests.The_movement_cell_selects_the_movement_byte`; the program comparison runs with the fix off.

## Champions of Krynn Amiga v1.0 (sound, s228)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| A stopped sound's repeat part | A voice queues its one-shot part and an endless repeat part, and at its end sends one ADCMD_FINISH (`h94:3a`, `h94:4a4`). audio.device ends only the write being played: a sound stopped or pushed off its channel inside the one-shot part leaves the repeat part sounding, and the channel's next sound waits behind it. From the requests and audio.device's documented behaviour; not heard in an emulator `[?]` | All the voice's writes end with it | `AudioDeviceSynth.Finish` | sound.md 14.6 |

Test: `CokAmigaSoundTests.The_song_and_an_effect_are_heard_and_stop_silences_them`.

## Death Knights of Krynn (script machine, s231)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| ADDEP for one character | ADDEP with who = 0 (`tpov_002f:25f1`) tests "in play" (+0xC8) through a pointer it has not set yet, so the award depends on what the stack held | The current member is tested | `EclVm.DkkAddEp` | dkk-ecl.md section 4 |
| Operands left by a false IF | The skip `tpov_0041:1b48` takes 3 of SETUPMON's 4 operands and none of TREASURE's or the menus'. No shipped script has an IF directly before one of them | Kept: it cannot show | `EclOpcodes.BuildDkkTable` | dkk-ecl.md section 3 |

Tests: `DkkProfileTests.Every_shipped_instruction_runs_from_its_address`, `ecl-check --vm ecl-dkk-1.10` (IF-skip hazards 0).
## Death Knights of Krynn (effect handlers, s231)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| Draining a creature without class levels | The drain `tpov_0068:14c7` looks for the highest class level and uses the class number even when there is none (every monster, and a member at level 1 hit for two levels): an unset or old number, one level below 0 | The step is skipped; the creature dies as in the original | `EffectHandlers.DkkDrain` | dkk-effects.md |
| Negative Constitution in the drain | `tpov_0092:3193` divides the signed bonus unsigned, so a multi-class member with low Constitution loses a wrong number of hit points | Signed division, never below 0 | `EffectHandlers.DkkDrainHp` | dkk-effects.md |
| Hit points as bytes | Healing by fire, cold or lightning and the drain wrap at 256 | Whole numbers | `EffectHandlers.DkkGain`, `DkkDrainHp` | dkk-effects.md |
| Carried over from Champions | The stench (79) also marks its own carrier; Intelligence and Wisdom items do nothing (`tpov_00c5:16d8` never stores them); handler 54 reads the item type from the wrong cell | As in our Champions | `EffectHandlers.Cok*.cs`, `CokAbilities` | cok-items.md |

Tests: `DkkEffectsTests`.

## Death Knights of Krynn (Champions' save, s231)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| Champions' NPCs join as player characters | Load > Champions (`tpov_005a:1ef0`) leaves out members whose byte 0x3E is above 0x7F after the conversion, but the conversion `:10d7` never copies the NPC byte there (0xE7 in Champions' record), so nobody is left out and an NPC takes a player character's place | The Champions record's 0xE7 is tested; `faithful: true` keeps the program's way | `DkkCokImport.LoadDrops` | dkk-cok-import.md section 3 |

Test: `DkkCokImportTests.A_champions_npc_stays_behind_and_the_bank_balance_comes_along`.
## Death Knights of Krynn (camp FIX)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| Blindness cure | FIX (`tpov_0057:2a73`) removes the blindness from the current member, not from the blind one, and never counts the spell as used | The blind member is cured and the spell is spent | `DkkCampFix.Cures` | dkk-camp.md section 3 |
| Raise Dead's Constitution | The point of Constitution is taken from the current value only, so the next recalculation gives it back; the maximum HP falls by a rule that leaves out classes 5 and up of the warriors | The permanent value falls too, the maximum HP by the class table (as Champions' temple) | `DkkCampFix.Raise` | dkk-camp.md section 3 |
| Rest time of the first round | `:2537` starts its capacity at a left-over stack word (14) and gives a member who casts nothing the minutes of the member before | The capacity starts at 0, a member who casts nothing takes no time | `DkkCampFix.FirstMinutes` | dkk-camp.md section 3 |
| Divide error | The divisor (capacity div missing HP) is kept as a byte: 256 and more divide by too little, and a multiple of 256 (0) stops the program | The whole quotient | `DkkCampFix.FirstMinutes` | dkk-camp.md section 3 |
| Death Knights: a special spell memorized without a cleric level | The count of a cleric's special spells left (`tpov_0057:0664`, class 2) sets its start only when the cleric level is above 0. A member whose old class lets the book list such a spell gets a count from stack residue | The spell is not taken | `CokCampSpells.SlotsLeft` / `CanMark` | dkk-camp.md section 1 |

Tests: `DkkCampProgramTests` (the program's FIX with `AsProgram`), `DkkCampFixTests` (the fixed rule).

## Death Knights of Krynn Amiga v1.0 (sound, s231)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| Song tempo | A song sets the player's clock step when it is loaded (`h50:a66`), not when it starts. The end of the title loads all seven, so every later song runs at the last one's step (201): action 18% too slow, undead, horror, lordsoth and sorrow 12-40% too fast. The title itself, loaded alone before that, has its own (278). From the program's code run under emulation; not heard | Each song at its own step | `CokAmigaPlayer.Start` | [sound.md section 15.3](sound.md) |

## Death Knights of Krynn (temple, shop and after the fight, s231)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| The temple's cure of diseases | The row runs an empty routine (`tpov_0038:00ab`): nothing happens and nothing is said | We say the member is not sick; the game has no disease | `DkkTemple.Run` | dkk-routine-ledger.md |
| The paladin's Cure | View offers Cure, asks for a member and does nothing (`tpov_0092:3018`) | Not offered | `FightItemScreens.ViewEntriesFor` | dkk-routine-ledger.md |
| Appraise, Keep with no items | The new gem or jewel is lost when the member carries nothing (`tpov_009d:0dc2`), as in Champions | It is kept | `CokShop.Appraise` | dkk-routine-ledger.md |
| Constitution above 19 | The bonus a level (`tpov_00cf:3c02`) is an unset byte, so Restoration can take any number off the rolled hit points | 19's bonus | `DkkTempleSpells.ConAdjust` | dkk-routine-ledger.md |
| The vault's money after leaving | It stays in the pool (`tpov_0032:000e`), where a fight's share would count it and hand it out again | The pool is emptied | `ClientPlayer.DkkVault` | dkk-routine-ledger.md |
| The vault holds the last shop's stock | Saving to a slot other than the current one copies the vault file through the shared treasure list (`tpov_005a:2e1d`, then `:302d`), which that path doesn't empty first `[?]`; a shop's stock left in it is written as the vault. Players of the 1992 game report it | The vault belongs to the save and never passes through the list | `PorGame.DkkVaultFile` | read s234 |
| Experience share with nobody left | Division by 0 (`tpov_003b:0000`) ends the program, as in Champions | The share is 0 | `AfterCombat.ShareCok` | dkk-routine-ledger.md |

Tests: `DkkTownProgramTests`, `DkkTownScreenTests`.
## Curse, Silver Blades, Champions and Death Knights: the computer's first memorised spell (s239)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| The computer's first memorised spell | As Pools of Darkness ("combat AI" above): the computer's spell list (Curse `tpov_005a:060b`, Silver Blades `tpov_0090:0544`, Champions `tpov_005b:0613`, Death Knights `tpov_004e:03ee`) begins at the second memorised place, so an enemy, or a member on Quick, never casts the spell in the first. It shows in play: 10 of Silver Blades' 11 casting monsters, all 20 of Champions' and all 14 of Death Knights' have a spell there. None of Curse's 19 has. | The list begins at the first place, so these enemies have one more spell each. | `MonsterAi.CastSpell`, `CastSpellSotsb`, `SpellOrderDkk`; `SpellListAsProgram` keeps the programs' way for the oracle tests | `cotab-fight.md`, `sotsb-party.md` |

Test: `AiFirstSpellTests`.

## Death Knights of Krynn v1.10 (fight, s231)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| Computer's items | `tpov_004e:02b8` rolls for an item but no longer calls the use, so the computer never uses one | Kept | `MonsterAi.UseItem` | dkk-combat.md section 5 |
## Death Knights of Krynn (party rules, s231)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| Thief skills below 0 | The sum of level, race and Dexterity (`tpov_00e5:0b3d`) is stored in a byte without a floor: a clumsy low-level thief's -5 becomes 251, a skill that never fails | It stops at 0, unless `CokRecalc.FaithfulThiefWrap` | `CokRecalc.DkkThiefSkills` | `dkk-party.md` section 1 |
| Thief race rows | "CoK thief race rows" again: DS:7343 holds Curse's race order. The shipped kender's stored skills come from the wrong row | Each race reads its own row, as in Champions, unless `CokRecalc.FaithfulThiefRaceRows` | `CokRecalc.DkkThiefSkills` | `dkk-party.md` section 1 |
| Change offered to an unqualified knight | The petition page (`tpov_0061:4ea4`) says "does not qualify" or "is too inexperienced" and still offers "Change", which raises the order | "Change" only for a knight who qualifies | `CokTraining.Knight` | `dkk-party.md` section 5 |
| Hit points in a byte | A maximum above 255 wraps (`tpov_0092:3193`) | No cap; `CokTraining.Faithful` keeps the byte for the oracle | `CokTraining.Hp` | `dkk-party.md` section 2 |
| The idle limit wraps | An attack sets the round at which an idle fight ends to round + 15 in a byte (DS:C472, `tpov_0089:148f`; Curse, Champions, Silver Blades and Pools the same): from round 241 on it is 0 to 14, and the fight stops at the end of that round (`tpov_004b:00ec`) with both sides standing. Hit points in a byte seldom let a fight last that long; ours can | A wrapped limit counts as past 255 | `FightState.IdleRoundsOver` (`RoundLimitWraps` keeps the byte for the oracles) | `dkk-combat.md` |

Tests: `DkkRecalcProgramTests`, `DkkPartyProgramTests`, `DkkShippedPartyTests`.

## Death Knights of Krynn (spells, s231)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| Death Knights: Dispel Magic only touches its first target | `tpov_00a3:2e5c` walks the target list but takes its first entry every time, so the first creature is tested once for each target and the others keep their magic | Each target is tested | `FightSpells.DkkDispelMagic` | dkk-routine-ledger.md |
| Death Knights: Dispel Magic against a stronger cloud | The roll `tpov_00a3:2dd7` uses the level of the last effect tested, not the cloud's (as Pools of Darkness) | The cloud's level | `FightSpells.PodDispelCloudRoll` | dkk-routine-ledger.md |
| Death Knights: Power Word Stun above 90 hit points | `tpov_00a3:4bd9` adds the effect with 0 minutes, which never ends | The creature is unaffected | `FightSpells.DkkPowerWordStun` | dkk-routine-ledger.md |
| Death Knights: Strength on a creature with no class | `tpov_00a3:2bc9` adds a byte it never set | Rolled as a warrior | `FightSpells.DkkStrength` | dkk-routine-ledger.md |
| Death Knights: Harm kills a creature with 1 to 3 hit points | The damage is hit points - 1d4 as a byte (`tpov_00a3:2d8e`): a roll above the hit points wraps to 253 or more and the creature dies, though the spell should leave it 1d4 | The damage stops at 0 | `FightSpells.DkkHarm` | dkk-routine-ledger.md |
| Death Knights: Disintegrate and Flesh to Stone resisted | `tpov_00a3:3bb9` and `:40a6` say nothing when the target saves or resists | "is unaffected" | `FightSpells.DkkSaveOrStatus` | dkk-routine-ledger.md |
| Death Knights: a cone aimed at the caster's own square | Fear and Cone of Cold (`tpov_00a3:175d`) have no line to follow there and walk on by stack bytes never set, so the cone goes anywhere | It stops at the caster: nobody is hit | `FightSpells.CokCone`; `DkkSpellProgramTests.A_cone_at_the_own_square_hits_nobody` | dkk-routine-ledger.md |
| Death Knights: a long name hides the price in a shop | Buy's list (`tpov_003e:00b1`) writes the name over the price's first digits: the Periapt of Proof vs Poison shows less than it costs | The row grows: name, space, whole price | `DkkShop.ListRow` | `DkkVenueEntriesTests`, `DkkTownProgramTests.A_long_name_leaves_the_price_whole` |
| Carried over | The cone's sides with no creature on its middle line; Poison with no last target; Dimension Door onto a taken square | As in our Curse and Champions | `FightSpells.CotabCone`, `CotabPoison` | cotab-spells.md |

Tests: `DkkSpellProgramTests` (with `CotabAsProgram`, which keeps the program's way).

## Death Knights of Krynn (effects, s232)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| Death Knights: Mind Blank does nothing | Spell 112 adds effect 0x3A, whose handler (`tpov_0068:1063`) stops charm, confusion, hold, 0x3D and terror, but no trigger class of `tpov_00c5:055b` names 0x3A, so it is never asked. Pools of Darkness has the same handler in its class 9 (0x7B) | Class 9 asks it too, unless `DkkMindBlankAsProgram` | `EffectHandlers.CokTrigger` | dkk-effects.md section 2 |
| Death Knights: Invisibility to Animals gives a paralysing touch | Spell 80 (druid level 1, known to every ranger of level 8: `tpov_00e5:0000`) still names Curse's effect 0x45 in its table row, but in Death Knights that id is the paralysing touch (`tpov_0068:1857`, asked after a hit by classes 2 and 3), and no effect of the program hides from animals. Champions has the row but no code (`tpov_00ba:42e3` is empty) and no class that learns it | The line is shown and nothing is added, unless `CotabAsProgram` | `FightSpells.Resolve`, `FightSpells.DkkInvisibilityToAnimals` | dkk-program-tables.md section 2 |
| Death Knights: Feeblemind gives a draining touch | Spell 93 still names Curse's effect 0x44 in its table row, but in Death Knights that id drains two levels from whatever its carrier hits (`tpov_0068:1836`); the routine `tpov_00a3:4a04` also runs that handler at once. The game's own feeblemind id, 0x3D (looked for by FIX and Heal), has an empty handler. Intelligence and Wisdom never go down, so no save has a loss to repair | As in Curse (user, s236; built s237): the spell gives 0x3D, Intelligence and Wisdom are 7 while it lasts and come back, with the spell slots, when it leaves (Dispel Magic, Heal, the temple's Heal and REPAIR, FIX, a save between); no draining touch. `DkkFeeblemindAsProgram` keeps the program's way | `FightSpells.CotabFeeblemind`, `EffectHandlers.DkkDispatch`, `MindReturns`, `DkkFeeblemindTests`, `DkkSpellProgramTests.Feeblemind_leaves_the_mind_alone` | dkk-program-tables.md section 2 |
| Death Knights: the charm gaze is taken for a spell | The gaze (`tpov_00a3:4fd3`) sets the cell of the spell being cast, DS:BE70, to 10 and nothing clears it before the next cast. Weapon hits pass for a spell until then: a globe against low levels stops them, and Mirror Image lets them through while the several-targets cell is set. Pool of Radiance has the same fault | The cell is cleared after the gaze, unless `MirrorAsProgram` (s237) | `EffectHandlers.DkkCharmGaze`, `DkkFeeblemindTests.The_charm_gaze_leaves_no_spell_behind` | dkk-effects.md |
| Pools of Darkness: the charm gaze is taken for a spell | As in Death Knights: the gaze (`tpov_00bb:6b64`) sets DS:A7D5 to 10 and leaves it, so weapon blows pass for a spell until the next cast. | The cell is cleared after the gaze, unless `MirrorAsProgram` (s237) | `EffectHandlers.Pod7C`, `PodAttackWiringTests` | pod-effects.md |
| Death Knights: the Spiritual Hammer is never readied | As Champions: the second search in `tpov_0068:06dc` steps past the new hammer | It is readied when the target holds no weapon | `EffectHandlers.CokS2.cs` | dkk-effects.md |

Tests: `DkkLiveWiringTests.Mind_Blank_keeps_the_mind_free`, `DkkSpellProgramTests.Play_gives_no_paralysing_touch_with_invisibility_to_animals`, `DkkCommonProgramTests` (the program's lists), `DkkEffectsTests`.

## Curse, Silver Blades, Champions and Pools of Darkness: Constitution items and Feeblemind (s235)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| A girdle of dwarvenkind changes the maximum hit points for good | The Constitution recalculation (Curse `tpov_00e3:18d9`, Silver Blades `tpov_0145:16c0`, Champions `tpov_00db:1743`, Pools of Darkness `tpov_00e2:186e`) rebuilds the maximum as rolled hit points + the bonus of all levels div the classes. A multi-class character got its hit points divided and rounded at every level, so the rebuilt maximum is another number, and it stays when the item comes off | The maximum moves by the difference between the two Constitutions, so taking the item off gives back what putting it on gave | `CotabAbilities`, `SotsbAbilities`, `CokAbilities`, `PodRecalc` (`RecalculateConstitution`), `GirdleHitPointsTests` | cotab-spells.md section 12 |
| A dispelled Feeblemind stays | The effect sets Intelligence and Wisdom to 3 (Curse 7) in the record; only Heal rebuilds them. A Dispel Magic removes the effect alone, and with Intelligence 8 or less no spell can be memorized or cast again (`FightSpells.SotsbCanCast`) | Both are rebuilt whenever the effect leaves, with the spell slots (and the spells known by them) that a class pass took meanwhile (s236); a save with such a member is repaired at its load | `EffectHandlers.MindReturns`, `RestoreMind`, `RestoreLostMind`, `FeeblemindDispelTests`, `FeeblemindSlotsTests` | cotab-spells.md section 10, pod-spells.md |

## Every game with a coin list (s233)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| Old encumbrance under the coin list | View's Drop, the vault's Deposit and the money trade redraw only the money lines (Pool of Radiance 0x21547, the later games the same), so ENCUMBRANCE keeps its old value until the page is opened again | It changes with every drop or deposit | `CharacterView.DropMoney`, `CombatItemScreens.ChooseCoins` | `MoneyTradeProgramTests`, `FightDropPageTests` |

## The Dark Queen of Krynn (script machine, s234)

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| Dark Queen: a saving throw against script damage works the wrong way round | DAMAGE (0x4256C) on everyone or on one member at random: who fails the saving throw takes half, who makes it takes all (or nothing, when the script gives no half). The current member's branch and the other games are right (corrected s237 by running it; it was logged as hitting the wrong people) | Failed: all of it; made: half or nothing | `EclVm.PodDamage` | dqk-ecl.md section 5 |
| Dark Queen: CMPAND never matches a text | With a text operand it compares the addresses of two text slots, which always differ | The texts are compared | `EclVm.Pod.cs` CMPAND | dqk-ecl.md section 5 |
| Dark Queen: an NPC who can't join | With eight in the party ADDNPC (0x4333F) marks the current member as an NPC instead (Pools of Darkness' bug, carried over) | Nobody joins, nobody changes | `EclVm.DqkAddNpc` | dqk-ecl.md section 5 |
| Dark Queen: the Sahuagin Lord comes unarmed and without hit points | Its record in MONCHA.GLB (27; v1.0 and v1.1 alike) is 16 bytes short: 434, where the German release has 450. Everything behind about byte 0x17A is read 16 bytes late, so he has 0 hit points and counts of 0, and his two items are skipped | The 16 zeros are put back: 48 hit points, trident and shield in hand; from there on the record equals the German one byte for byte. No LOADMON of v1.1 names him by a constant or from a script's table; the test menus of scripts 2 and 3 take any typed number | `DqkFiles.MendMonster` | dqk-ecl.md section 10 |
| Dark Queen: saving throws nearly always succeed from level 19 | The saving-throw rows of levels 19 to 21 are zeros in every class, and every higher level reads row 21 (DS:13CC, v1.1). The roll (0x08576) succeeds when it reaches the number, so only a 1 fails (corrected s235: it was logged here as a loss) | Kept (decided s236): the program's numbers stay | `PodRecalc.ClassDqk`: as in the program | dqk-program-tables.md section 4 |
| Dark Queen: a Crown or Sword knight's level 18 costs too much | From level 18 the program adds an increment (DS:028C) that is 500,000 for all three orders; the table's own entries, never read, are 3,000,000 and 3,850,000 instead of 3,200,000 and 4,000,000 | Kept (decided s236, DQK-B15): the program's number stays | `PodTraining.ExperienceFor`: as in the program | dqk-routine-ledger.md "Experience and training" |
| Pools of Darkness and Dark Queen: taking the party back costs a turn | Space in the computer's turn (Pools `tpov_0062:10d1`, 0x2EE60) sets the creature's initiative to 20 and ends its turn, but the round's loop (Pools `tpov_005f:010e`, 0x2299D) goes on to the next place in an order made at the round's start, so the one whose turn it was does not act again that round (read s239, not run) | It gets its turn at once, by hand | `Fight.TurnsPod` | pod-combat-ai.md section 16 |
| Dark Queen: the stench falls on its own maker | Effect 137 (0x50221) puts its after-effect on the carrier instead of the victim who failed the save | It falls on the victim | `DqkEffects` 137 (`Faithful` keeps it) | dqk-routine-ledger.md effect 137 |
| Dark Queen: a healing roll is thrown away | Effect 173 (0x516D2) rolls 1d8 when electricity hits, then heals a fixed 8, above the maximum too | It heals what was rolled; above the maximum stays | `DqkEffects` 173 (`Faithful` keeps the 8) | dqk-effects.md 173 |
| Dark Queen: auraks never breathe | Effect 151, their turn with breath and bolts, has a handler but no class list calls it; class 14 (0x07202) has 152 in its place, a slip: Champions of Krynn has the aurak's turn there, and 152 does nothing on a living creature | 151 runs in class 14 in place of 152, which stays in class 13 (user, s236; built s237). `DqkAuraksAsProgram` keeps the program's list | `EffectHandlers.DqkTrigger`, `AurakTurn`, `DqkAuraksAndCloudsTests` | dqk-effects.md section 5 |
| Dark Queen: a grip that ends without a victim | Effect 179's end removes itself while its mark is still set, so it would call itself without end | The mark is cleared first | `DqkEffects` 179 | dqk-effects.md section 5 |
| Dark Queen: a cursed weapon counts as a magic one | Effects 60, 103 and 125 (0x4EBC5) compare a weapon's plus without its sign, so -1 passes as 255 and hurts creatures only magic weapons can (Pools has the sign) | A minus is no plus: no damage | `PodEffects.MagicWeapon1536` (`UnsignedPlus` keeps it, tests only) | dqk-effects.md section 5 |
| Dark Queen: a cursed bow hits like a siege engine | Effect 131 (0x543D8) adds the weapon's plus without its sign: a -1 weapon does 255 more damage (seen in the program's run: 261) | -1 | `DqkEffects` 131 (`Faithful` keeps it) | dqk-effects.md section 5 |
| Dark Queen: acid stops at the first armour it destroys | Effect 186 (0x51CC6) follows the link of the item it has just removed, which is cleared. It would show only with two pieces of body armour worn | It looks at every item | `DqkEffects` 186 (`Faithful` keeps it) | dqk-effects.md section 5 |
| Dark Queen: a drained mage may keep spells at random | When the drain leaves no mage level, 0x4F41D never sets the moon's spare slots and uses what the stack held | None are spared | `DqkEffects.TrimSpells` | dqk-effects.md section 5 |
| Dark Queen: a hold's length is rolled for nothing | Effect 199 rolls 3d6 and gives 10 | Kept: always 10 | `DqkEffects` 199 | dqk-effects.md section 5 |
| Dark Queen: a cold breath without cold | Effect 202 says cold in one of its two halves, and both paralyse without damage | Kept as shipped | `DqkEffects` 202 | dqk-effects.md section 5 |
| Dark Queen: 1d6 that hurts nobody | Effect 211 adds 1d6 after the damage has been taken off | Kept: harmless | `DqkEffects` 211 | dqk-effects.md section 5 |
| Dark Queen: the memorize screen's limits are one level off | For low Intelligence or Wisdom 0x44AD8 closes the levels from one above the slot builder's limit; it shows only for a party loaded whole from Death Knights, whose slots are not rebuilt | The slots are rebuilt at the transfer, so it never shows | `DqkCharacterLoad.LoadParty` | dqk-routine-ledger.md "Low Intelligence and Wisdom" |
| Dark Queen: the import leaves only one item of type 0x36 behind | The walk (0x3497B) follows the link of the item it has just removed and cleared, so it ends there and later ones come along | All stay behind | `DqkDkkImport.Import` (`faithful` keeps it) | dqk-dkk-import.md section 4 |
| Dark Queen: a reversed prayer has no level | Spells whose class word is 255 (the reversed ones) match no case of 0x0B4E0, which returns what its stack held | The cleric's level | `FightSpells.DqkCasterLevel` | dqk-routine-ledger.md 0x0B4E0 |
| Dark Queen: a hold on more than four | 0x55DA9 (23, 49, 94) sets the saving-throw modifier for one to four targets only; with more it is what the stack held (Pools' bug, carried over) | No modifier | `FightSpells.PodRoutines` case 0x24AC | dqk-routine-ledger.md 0x55DA9 |
| Dark Queen: dispelling a cloud of a higher level | 0x56799 reads the level of the last effect tested instead of the cloud's (Pools' bug, carried over) | The cloud's level | `FightSpells.PodDispelCloudRoll` | dqk-routine-ledger.md 0x56799 |
| Dark Queen: the summons at the map's edge | 0x59664 skips the step of the direction for a square off the map and never ends (Pools' bug, carried over) | The next direction | `FightSpells.PodGate` | dqk-routine-ledger.md 0x59664 |
| Dark Queen: a picture jumps | The third frame of PIC 14 (the sea bed) has its place (0, 0) where the other six have (8, 8): it shows 8 pixels right and down for half a second | The frame lies on the others | `DqkArtImport.Slips` | dqk-art.md section 3 |
| Dark Queen: far fish are missing | The far frame of SPRIT 39 is placed at x = 224 (0xFF20 for 0xFFE0), right of the 88-pixel view | It stands at x = 32 like the nearer ones | `DqkArtImport.Slips` | dqk-art.md section 3 |
| Dark Queen: a broken bar | The middle upright bar of the frame (FRAME 21) has one of its eight pieces three pixels to the right | The bar is straight | `DqkArtImport` (list parts) | dqk-art.md section 1 |

Tests: `DqkProfileTests`, `DqkDkkImportTests`, `DqkArtImportTests`.

## The Dark Queen of Krynn (party rules, read in s236)

"What we do" is the proposal for the port; the exact places are in dqk-party.md.

| Bug | What the original does | What we do | Code | Spec |
|---|---|---|---|---|
| Dark Queen: multi-class members lose experience at every training (DQK-B3) | The second pass of 0x3F512 prices the dearest rising class with the level of the member's last class | The class' own level | `PodTraining.DqkTrain` | dqk-party.md section 4.1 |
| Dark Queen: the cut before the question | Training cuts the shared experience before the refusals and the question, so No costs it too (Death Knights as well) | Only after Yes | `PodTraining.DqkTrain`, `TrainingVisit` | dqk-party.md section 4 |
| Dark Queen: FIX forgets the needs for Restoration and the dead | 0x4663C and 0x46650 move the pointer instead of the number: those cures take no time; at 0x46DF9 Restoration's count never falls | Counted | `PodCampFix.Needs`, `SecondRound`, `Cures` | dqk-party.md section 7 |
| Dark Queen: FIX reads wrong slots | Spells 89 (level 4) and 105 (level 7) are counted with level 3 and level 6 slots | Their own level | `PodCampFix.Capacity` | dqk-party.md section 7 |
| Dark Queen: FIX and blindness | It looks at the selected member instead of the one being cured (Pools and Death Knights too) | The one being cured | `PodCampFix` | dqk-party.md section 7 |
| Dark Queen: Modify forgets the wrong spells | 0x3F479 clears the bit of spell n + 1 for mage spell n | Spell n | `PodModify.Dqk.cs` | dqk-party.md section 1.9 |
| Dark Queen: a fighter's highest hit points | 0x600FB counts 8 a level, though the die is 10 | 10 a level | `PodModify.Dqk.cs` | dqk-party.md section 3 |
| Dark Queen: a knight's lowest hit points in Modify | From level 10 on 0x3DF5E adds nothing for the knight | 10 + 2 for each level from 10 on, worked out from the program's other numbers | `PodModify.Dqk.cs` `KnightLeast` | dqk-party.md section 3 |
| Dark Queen: a half-elf Sword knight's ready flag | 0x0BBC5 frees only a Rose knight from the race table, so he never shows as ready though he can train | Shown ready | `PodTraining.FaithfulReadyFlag` (tests only) | dqk-party.md section 4 |
| Dark Queen: hit points at a change of order | 0x48710 takes the lost levels' points off in a byte, which can fall below 0 and come out near 255 | The maximum stays at least 1, the rolled points at least 0 | `PodTraining.Advance` (`ByteHp`, tests only) | dqk-party.md section 4 |
| Dark Queen: a whole Death Knights save | 0x35D2F leaves out the class values, so slots, saves and attacks stay Death Knights' | Rebuilt for everyone | `DqkCharacterLoad.LoadParty` | dqk-dkk-import.md section 1 |
| Dark Queen: bundles in the treasure pile | 0x4A32B compares an item's charges and effects with themselves, so different ones join | Only alike ones join | `PodAfterCombat.Bundle` | dqk-routine-ledger.md |
| Dark Queen: like items stay apart in the pile | 0x4A51B asks an item for its hidden-name flags (byte 0x33) where Pools asks for its count: identified arrows of one creature never join, unidentified ones do. When the creature's last item joins, the walk leaves its list and reads memory that is no item | The creature's first item gathers its like by the count, from the whole pile (the program: from this creature's own items) | `PodAfterCombat.DqkSpoils` (`KeepPileSlip`, tests only) | tools/scripts/ledger/dqk_hand/status-F.txt |
| Dark Queen: a stuck weapon can be lost | After the fight 0x4B5B7 gives the weapons stuck in statues back through the shop's take, which refuses what the owner can't carry; the weapon is then gone | It always comes back | `Fight.DqkHandBack` | plan/lanes/s236-F.md |
| Dark Queen: a defender out of view faces away | 0x26636, Pools' bug carried over: outside the 7 x 7 view the one attacked is left with its back to the attacker | It faces the attacker | `Fight.MakeAttackPod` | the row "PoD attack, a defender out of view faces away" |
| Dark Queen: a seventh enemy in the dragon's fight | On terrain 0x20 0x2D554 has six places; one more enemy would keep the square of an earlier fight. No script has seven | Not reached: nothing done | `FightPlacement.Dqk.cs` | plan/lanes/s236-F.md |
| Dark Queen: a knight without an order | 0x29AB0 sets the chance to lead for orders 1 to 3 only and else reads what the stack held. No knight is without one | 0 | `DqkLeadership` | plan/lanes/s236-F.md |
| Dark Queen: random mage scrolls for the wrong robe | 0x41D0E reads the robe byte of the next spell (DS:253E + id for DS:253D + id) | The spell's own byte (DQK-B7) | `DqkItems.RandomScroll` | dqk-party.md section 8 |
| Dark Queen: scripts comparing two texts | "Greater or equal" and "less or equal" (0x43957, 0x439E0) are true only when one text begins with the other | By the alphabet; check no script counts on it | `EclVm.CompareText` | dqk-routine-ledger.md |
| Dark Queen: joining scroll bundles | Join (0x5EB8A) and the pile's join (0x4A32B) keep one bundle and lose the other one's scrolls | Bundles are not joined | `PodItems.Join`, `PodAfterCombat.Bundle` | dqk-party.md section 8 |
| Dark Queen: scroll bundles are lost at a load | The reader 0x3375D drops every bundle that holds scrolls with a message, and the take 0x4BAE5 refuses one from a pile or the vault. Her item table has none, so they come only from Death Knights | They stay, and can be taken | `DqkSave`, `DqkTake` | plan/lanes/s237-T.md |
| Dark Queen: a bundle given away with a spell being scribed | 0x5D950 goes through a bundle's scrolls but looks for the scribe's mark on the bundle itself (0x5DA2B), so it never asks; with a mark there a Yes would refuse too | It asks for each such bundle, and Yes gives it away | `DqkItems.CanLetGo` | `DqkFightProgramTests` An_item_let_go_5D950 |
| Dark Queen: two levels from who has one | 0x4F66D goes on for the second level with no level left and reads the experience of "level 0" and "level -1" before its table: about a thousand million points on a dead character | 0 points | `DqkEffects.Drain` | `DqkFightProgramTests` Levels_drained_4F66D |
| Dark Queen: the moons of a second new game | A second new game in one session starts without the moons' phases | Every new game sets them | `PodGame.NewDqk` | dqk-party.md section 5 |
| Dark Queen: a script's damage on the edge of death | The line says "dies" only above hit points + 10 (0x41810), the hit kills from + 10 on (0x0B380); Pools' bug carried over | The line follows the hit | `PodGameHost.PodApplyDamage` | pod-ecl.md section 3.1 |

## Pool of Radiance v1.3 (scripts and data, s235)

Repaired by the script patch table; "Where" is the script and the entry's id.

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| The Slums: a fled fight counts as won | Running from one of the set fights marks it done and adds to the count the council asks for | Only a win counts | script 20, `por-slums-fled` | module-format.md section 8.1 |
| Podol Plaza: a fled fight counts as won | The same for the chance fights | Only a win counts | script 18, `por-plaza-fled` | module-format.md section 8.1 |
| Podol Plaza: the safety of a rest is lost | It is worked out, then overwritten before it is used | It is used | script 18, `por-plaza-rest` | module-format.md section 8.1 |
| Podol Plaza: the dead buccaneer | The one beaten in the duel is back in the next tavern fight | He stays away | script 18, `por-plaza-buccaneer` | module-format.md section 8.1 |
| The Textile House: a fled fight counts as won | As in the Slums | Only a win counts | script 2, `por-textile-fled` | module-format.md section 8.1 |
| The Textile House: the chest refills | Its treasure can be taken once in each visit | Once | script 2, `por-textile-chest` | module-format.md section 8.1 |
| The Wealthy Area: (4,15) south | Leaving the map there stops the game | There is no way south from that square | script 24, `por-wealthy-edge` | module-format.md section 8.1 |
| Kovel Mansion: the ambush | Its number of thieves goes wrong once 13 are dead | It is right | script 14, `por-kovel-ambush` | module-format.md section 8.1 |
| The graveyard: swapped treasures | Two tombs have each other's | Each has its own | script 10, `por-graveyard-treasure` | module-format.md section 8.1 |
| The lizardman keep: a wrong word | It always brings the first place's fight | The fight of the place the party is at | script 16, `por-lizard-word` | module-format.md section 8.1 |
| The lizardman keep: the giant lizards | Those killed above are not missing below | They are | script 16, `por-lizard-count` | module-format.md section 8.1 |
| Valjevo Castle: the impostor | He gives in to a weak party and fights a strong one | The other way round | script 5, `por-false-tyranthraxus` | module-format.md section 8.1 |
| Stojanow Gate: the towers | Both towers' guards fight at the gate though one tower's are dead | Only the living | script 9, `por-gate-towers` | module-format.md section 8.1 |
| Valjevo Castle: the last fight again | The defeat is noted in the wrong place, so he can be fought again | It is noted in the right one | script 7, `por-tyranthraxus-flag` | module-format.md section 8.1 |
| The Buccaneer Base: the heir met twice | The pen asks for a mark ($4A0A) that nothing ever sets, so the boy is back after he was bought, freed or lost | It asks for his own state ($4AA9) | script 1, `por-buccaneer-heir` | module-format.md section 8.1 |
| The Slums: fights of a rest | The council asks for 25: 15 chance fights, 9 set ones, Ohlo's errand. A rest's fights count beyond the 15, so resting alone clears the block | The first 15 count, however they come | script 20, `por-slums-rest` | module-format.md section 8.1 |
| New Phlan: the armour shop at night | Its south door at (9,14) is missing from the doors locked at night | Locked | script 0, `por-city-armourer-night` | module-format.md section 8.1 |
| The well in the Textile House | The ring of feather falling is looked for in a table the DOS game never fills, so everyone falls | Whoever goes down floats if someone in the party has the ring or the effect (the script language cannot ask for one member) | script 2, `por-textile-well` | module-format.md section 8.1 |
| The Textile House: a rest broken off by nothing | With the nine chance fights done a rest is still interrupted, and nothing comes | No interruption where no fight would come | script 2, `por-textile-rest` | module-format.md section 8.1 |
| Yarash's pyramid: the council's last commission | Leaving the cleared pyramid writes a mark into the council's own cell ($4A9A): the call to lead the attack on the castle never comes | A mark of its own; an older save is mended at the next visit to the clerk, unless Stojanow Gate was already paid for (then a true mark cannot be told from the stray one) | scripts 26 and 8, `por-pyramid-flag`, `por-council-last-commission` | module-format.md section 8.1 |
| Zhentil Outpost: dinner with the enemy | After the fight with the guards a rest is always broken off, as for an attack, and the commandant's dinner follows; the room offers it too | The rest brings guards (five and one for each alarm so far, by the script's own rule), the room offers nothing | script 28, `por-outpost-dinner` | module-format.md section 8.1 |

Tests: `PorScriptPatchTests`.

Reported (FAQ section 13.2) and read as no fault in the script: Kuto's Well's rest (the interruption clears the surprise cell, so the two
sides meet face to face; `$9C2B`); the Wealthy Area's fourth place (`$4A01` holds only the last room entered: after another room, or
after leaving the area, it can be searched again). Left as they are, for want of anything in the script that says otherwise: the
Outpost can be left before dinner without meeting the commandant, and his fight has the monster number it has (86, `$A28A`).

## The Dark Queen of Krynn v1.0 (scripts and a map, s235)

A v1.0 copy only: v1.1 has its own repairs of these. By the script patch table; "Where" is the script and the entry's id.

| Bug | Original behaviour | Engine | Where | Spec |
|---|---|---|---|---|
| Hawkbluff: a dead end | The lift asks a flag that has nothing to do with the answer given, and can stay shut for good | It asks the right ones | script 49, `dqk-hawkbluff-lift` | module-format.md section 8.1 |
| A room without a way out | Map 38 has a wall between (22,14) and (22,15) | A door | map 38, `dqk-map38-door` | module-format.md section 8.1 |
| Dispel Magic from a cleric | Refused at the orbs, the sealed door and the gnomes' containers; only the mage's spell is taken | Both are taken | scripts 58, 59, 61: `dqk-orbs-dispel`, `dqk-door-dispel`, `dqk-coffer-dispel` | module-format.md section 8.1 |
| The container's effect | It takes another member than the one who opened it | The one who opened it | script 61, `dqk-coffer-member` | module-format.md section 8.1 |
| The coffin's guards | The party can walk past them from the other side | They stand on both | script 43, `dqk-guarded-square` | module-format.md section 8.1 |
| Leftover counts and flags | A count from another area ends the elves' questions too soon; a flag of an earlier visit stays set | Cleared | scripts 27 and 51: `dqk-new-aurim-count`, `dqk-visit-flag` | module-format.md section 8.1 |
| Anthela's 100 experience | Given at each entry, not for the answer | For the answer | script 54, `dqk-anthela-experience` | module-format.md section 8.1 |
| Overland fights | Two have the second kind of enemy in the first kind's numbers, three have a monster of another place | The right numbers and monster | script 5, `dqk-dragon-numbers`, `dqk-overland-monster` | module-format.md section 8.1 |
| Chance fights too often | Every 20 or 40 steps | Every 30 or 60, as v1.1 | scripts 10, 42, 43: `dqk-steps-10`, `-42`, `-43` | module-format.md section 8.1 |
| The area map's leave | Refused where it should show, or shown where it should not | As v1.1 | scripts 10, 18, 26: `dqk-map-10`, `-18`, `-26` | module-format.md section 8.1 |
| An order in the wrong direction | It sends the party up the stairs | Down | script 35, `dqk-directions` | module-format.md section 8.1 |

Tests: `DqkScriptPatchTests`. The German v1.0 was not compared: an entry whose old bytes differ does nothing there.

## Players' reports (s235): NPCs, training, held members, Mirror Image

| Bug | Original behaviour | Engine | Where | Spec, tests |
|---|---|---|---|---|
| An NPC for a full party | (PoR, Curse, Silver Blades, Champions, Death Knights.) ADDNPC writes the NPC's morale byte to the current character even when the party was full and nobody joined: a player's own character becomes an NPC, with its own mind in fights and its share of the treasure. | Nobody joins and nobody is changed. | 0x38C4; Curse tpov_003c:2dca; Silver Blades tpov_0050:3247; Champions tpov_003e:311c | `EclVm.DoAddNpc`, `DoAddNpcCotab`; `cotab-ecl.md` section 5a |
| Asking about training costs experience | (PoR, Curse, Champions, Death Knights.) The hall cuts the experience above one level before it looks whether it teaches the class and before the question, so a refusal or No loses it too. | It is cut on Yes only, as Silver Blades and Pools of Darkness do. | 0x1C32D; Curse tpov_00a7:4d07; Champions tpov_00a4:4d9e | `TrainingVisit`; `training.md` |
| Held for good | (PoR.) A holding attack puts an effect without an end on its victim (movement 0), which only the holder's own effect takes off. A fight that ends first (the holder or the victim fled, the victim was down) leaves it on: that character can't move in any later fight, and no page shows why. Curse ends it after every fight. | It goes at the end of every fight, and on loading a save or a character that still has it. | handlers 76, 77 (0x10510, 0x10590); 0x6AA5 | `AfterCombat.EndHold`; `combat-format.md` |
| Mirror Image lets weapons through | (PoR, Curse.) The images are only asked while a spell is cast, so no weapon ever hits one. Silver Blades mended it. | A weapon hit can take an image, by Silver Blades' and Champions' rule. | 0xF61B; Curse tpov_0064:073f | `EffectHandlers` case 28, `CotabMirrorImage`; `spells-effects.md`, `cotab-spells.md` section 10 |
| The charm gaze is taken for a spell | (PoR.) The vampire's gaze sets the cell of the spell being cast to 10 and leaves it so until the next cast. A weapon hit then passes for a spell, and while the several-targets cell is set it goes through Mirror Image. | The cell is cleared after the gaze. | 0x10BCB, handler 84 | `EffectHandlers.CharmGaze`; `spells-effects.md` handlers 28 and 84; `EffectHandlersHoldsTests` |
| Haste and Slow on the character page | (PoR; the page Curse and Champions share here.) The page doubles the movement of a slowed character and halves a hasted one's. The movement itself is right. | Haste doubles, Slow halves. | 0x21084 | `SheetRules.Por`; `combat-menu.md` |
| A giant's strength and an easy door | (PoR.) The table for a locked door ends at Strength 18: with 19 or more there is no roll and the door never opens, though a barred one can. | Curse's rolls for 19 to 25. | 0x16A78 | `DoorRuleSet.Por`; `geo-format.md` |
| Two typing errors in the thieves' table | (PoR, Curse, Silver Blades, Pools of Darkness, Champions, Death Knights: the same two in each game's own table. Dark Queen's has them too, not ported yet: its routine 0x627E3 reads the table at 0x6291D, and the port has to go through the same mending.) Dexterity 10 takes 19 off Pick Pockets (9 takes 15), Dexterity 16 takes 5 off Open Locks (15 takes 0, 17 adds 10). | -10 and +5. | DS:3D4E; Curse 3F33, Silver Blades 4D48, Pools 6E76, Champions 397B, Death Knights 734E, Dark Queen 64ED | `LevelStatsTables.MendThiefDex`; `spells-effects.md`; `ThiefDexterityTableTests` |

## Gateway to the Savage Frontier, and Curse's disease (s244)

| Bug | Original behaviour | Engine | Where | Spec, tests |
|---|---|---|---|---|
| Strength lost to a cured disease | (Curse, Gateway.) The mummy's disease takes a point of Strength at a time. Cure Disease, the temple's cure and Heal end it, but nothing works Strength out again, so the lost points stay lost until an item or a spell happens to do so. Champions mended it. | The cure gives the Strength back, the exceptional part too. | Curse tpov_00c2:3037, tpov_0042:0322; Gateway tpov_00d3:328e, tpov_004a:0308 | `FightSpells.CureDisease`, `CotabVenues.CureDiseases`; `GtsfSpellTests` |
| A constrictor never squeezes | (Gateway.) The hold a constrictor puts on its victim is missing from the list of effects that act on its turn, and from the list of holds that end when it runs. The victim is held and never hurt, and stays held. | Both lists have it. | tpov_00f4:05ef class 14, DS:12A0 | `EffectHandlers.GtsfClasses`; `gtsf-fight.md` section 3 |
| The endless special fight | (Gateway.) After a fight that ends when somebody gets away, the clean-up walks past a member who stayed without going on to the next, and never ends. | The member stays in the party and the walk goes on. | tpov_004d:15a1 | `AfterCombat.Gtsf`; `GtsfFightTests` |
| The poison cure raises anybody | (Gateway.) The temple's Cure Poison, asked for anyway, puts a member back on their feet whatever is wrong: dead of a wound or turned to stone, for 1000 gold instead of 5500. | Only who died of poison lives again. | tpov_004a:0922 | `CotabVenues.CurePoison` |
| Captains without end at the bridge | (Gateway.) Loudwater's bridge fight starts with 22 fighters and 5 captains; each of the six guard posts beaten takes some away. With all six beaten the script asks for 5 less 6 captains, and the fight fills up with them; the count of guards goes below zero too, so the texts speak of a huge force. | No captain is left, and the texts say so. | script 15, $97D8, $998E, $9C4D | `ScriptPatches.Gtsf`; `GtsfScriptPatchTests` |

## The Dark Queen of Krynn (s245)

| Bug | Original behaviour | Engine | Where | Spec, tests |
|---|---|---|---|---|
| The stone at the queen's bell | The script asks who throws, then compares that member's dexterity with another's drawn by lot. It keeps the thrower's place from cell $000D, which nothing in the program (v1.1) or the scripts ever sets, so the first member's dexterity counts whoever throws, and the first member is the current one afterwards. Two misses end the game. | $000D is the current member's place, so the thrower's dexterity counts. | script 67 at 0x8807 (script 42 at 0xA49C reads the cell too, without effect) | `EclMemory.ReadTyped`; dqk-ecl.md section 1; `DqkLastLevelsTests` |

## Found by the players' reports (s246)

| Bug | Original behaviour | Engine | Where | Spec, tests |
|---|---|---|---|---|
| Fewer attacks after a class change | (Silver Blades, Pools of Darkness, Dark Queen.) The recalculation goes through the classes and writes each one's attack rate over the last, the regained old class last, so an old fighter's 3/2 replaces a new ranger's 2/1. | The best rate of all classes counts. | the attack step of each game's class recalculation | `SotsbRecalc`, `PodRecalc` (`FaithfulAttackRate`); `PlayersReportsTests` |
| Bundled scrolls lost on the way to Pools | (Pools of Darkness.) Adding a Silver Blades character skips every bundle with its scrolls. | The scrolls come over one by one. | tpov_006e:10ba | `PodSotsbImport`; `pod-characters.md`; `PodSotsbImportTests` |
| An item's power after a class change | (Curse, Silver Blades, Pools of Darkness, Dark Queen.) A class change puts away what the new class may not use, but the power the item gave stays on the character. | The power goes with the item. | the class change's unready step | `ItemCommands.TakenOffBy`; `PodStartMenuWiringTests`, `CotabStartMenuFlowTests`, `SotsbHallFlowTests` |
| Pictures the game doesn't have | (Pools of Darkness.) The scripts ask for picture 107 and sprite 36, which no file holds; players see "No pic". | The 3D view stays up. | script 54 $90A4, script 1 $8800 | `PodViewWindow`; `PodClientWiringTests` |
