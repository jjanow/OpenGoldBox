# Curse of the Azure Bonds: after combat (`tpov_0045`)

Curse DOS v1.3's after-combat step, overlay unit `tpov_0045` (GAME.OVR 0x5C7D–0x75F4), PoR's 0x6AA5 family
(`combat-format.md` "After combat") rebuilt on Curse's record (0x1A6 bytes, `cotab-character-format.md`) and Curse's
area cells. Read in the cotab13 Ghidra project and run whole under unicorn:
`tools/scripts/cotab_after_oracle.py` (600 made-up lists, fixture `tests/fixtures-private/cotab/after-oracle.json`,
test `CotabAfterCombatProgramTests`, every case matching). Core: `AfterCombat.Cotab.cs` (state), `EncounterHost.
AfterCombatStepCotab` (the order), `VenueScreens.Loot` / `Summary` (the screens), `LootRules` (the loot menu).

Strings are named by their offset in the unit (CS:xxxx = GAME.OVR 0x5C7D + xxxx); the text catalogue
(`CotabTextCatalog`) carries the offsets, never the words.

## 1. Cells and flags

| Curse | PoR | Area offset ([DS:4FB6] + n) | Meaning |
|---|---|---|---|
| $7EC7 | $6DC7 | 0x58E | combat result: 0 won, 0x80 destroyed / lost, 0x81 fled |
| $7EC8 | $6DC8 | 0x590 | monsters removed that were out of play |
| $7EE3 | $6DE3 | 0x5C6 | 1 = the monsters' items are not taken (cleared at the end) |
| $7EE6 | $6DE6 | 0x5CC | the non-lethal fight (CALL $8000's mirror duel, the brawl): set → the party is never destroyed while anyone stands, the dying come back with 1 HP (cleared at the end) |
| $7F3E | $6E3E | 0x67C | party size (the share's divisor before the out-of-play count) |
| $7F70–$7F72 | $6E70–$6E72 | 0x6E0–0x6E4 | one-fight settings, cleared at the end |

DS bytes: 4FE0 party destroyed (also the area loop's leave flag), 4804 a monster was removed or counted, 4805 fled,
8B70 duel, 8B71 members out of play, 8B72 the share (a longint, written only on a win, so a later fight with no
winner shows the old value: the summary passes it), 8B76 won, 4FD3 game mode (6 during the step), 4FD5 the demo,
4FE2 "texts type" (set at the end).

## 2. The top `:17a2`

1. $7EC7 = 0, DS:4804 = 0.
2. Not in the demo: the results `:0556` (§3).
3. DS:4FD3 = 6; the removal `:13c7` (§5).
4. In the demo nothing else. Otherwise every creature left gets the stat recalculation `tpov_00ed:0c20`. Then:
   - party not destroyed, or a duel: after a flight the treasure list is freed first; then the NPC share `:150e`
     (§6), the summary `:0abc` (§7) and the loot menu `:10c3` (§8); then the treasure list is freed (what was not taken
     is lost);
   - else $7EC7 = 0x80 and the defeat screen (window `root:1330`, text CS:1752 through `root:5178`, the key line
     CS:1788 through `root:561a`).
5. DS:4FE2 = 1; $7F70–$7F72, $7EE3, $7EE6 = 0.

## 3. The results `:0556`

- DS:8B71 = 0, DS:4FE0 = 1, DS:4805 = 0. A party member (the list up to the first creature whose combat record
  +0x13 is set) that fled sets 4805.
- Anyone in the list in play (+0x196 ≠ 0) or unconscious, fled or dying: "standing". A duel, or $7EE6 set with
  someone standing: 4FE0 = 0.
- Unless duel and demo together (the other branch is read, never reached: `:17a2` calls `:0556` only outside the
  demo), for each party member: status fled, animated or okay, not hostile (+0x197 = 0) and NPC byte +0xF7 < 0x80 →
  4FE0 = 0; animated or okay → won (8B76) and 4805 = 0; out of play (+0x196 = 0) or animated → 8B71 + 1; then the 19
  effects of DS:02AA (`AfterCombat.CotabEndedEffects`) leave it, each through `tpov_00e3:010a`: the first record of
  the id goes, its handler `tpov_00e3:00c7` run with "removed" when the record's byte 4 is set.
- Won: the share `:0037` (§4) into DS:8B72 and the award `:036a`.
- Not destroyed: each party member, unless fled: fled → okay; dying → with $7EE6 okay and 1 HP, else unconscious;
  unconscious with HP ≠ 0 → okay; unconscious with HP 0 and $7EE6 → okay and 1 HP. After a flight: $7EC7 = 0x81,
  the fled become okay, the others leave the party (`tpov_00a7:3a25`, $7F3E − 1).
- Destroyed: every party member leaves; $7F3E = 0.

## 4. The share `:0037` and the award `:036a`

- Duel (DS:8B70): 100 × the current character's highest level (+0xE5, signed), 16-bit product sign-extended. No
  $7EE6 test (PoR's mirror-duel test is gone).
- Else every creature with +0x197 = 1 whose status is neither okay (0) nor fled (3): DS:4804 = 1, its seven coin
  words +0xFB go into the pool DS:6F8A (dwords), its experience (+0x13C word + (+0x12C × +0x13E) as a signed 16-bit
  product; PoR's formula on Curse's offsets) is added, and unless $7EE3 = 1 every item it carries is copied to the
  head of the treasure list DS:6FA6 (readied byte +0x34 cleared). **No value test, no 1d10 roll, no limit of 8**: PoR
  took an item of no value only on 1d10 ≤ 3, at most 8.
- Each item is named first by `tpov_00ed:0466` (the naming routine, PoR START 0x0FE2) with the creature: it only
  writes the name cache (bytes 0–0x28), which the engine does not keep (names are composed when shown, `ItemNames`).
  The oracle traps it.
- Then the pool's experience (PoR's coin weights: copper / 200 … jewellery × 2200, longints) and, for each treasure
  item up to the last thrown item DS:6528, 400 × plus (+0x32) when plus > 0, as CBW / MUL / CWD: a 16-bit product
  sign-extended, so plus 82 and up adds a negative amount. Faithful and confirmed (the oracle draws plus 81–127);
  no shipped Curse item has more than plus 10 (`gbitem.py items` over ITEM1–6 and MON1–6ITM), so it is not reached.
- The total is divided by ($7F3E − DS:8B71) as an unsigned word, as a longint (System helper 08F7:0A2D).
  **Original bug:** a win with every member out of play or animated makes the divisor 0; the helper tests for it
  (08F7:0A32) and ends the program with run-time error 200 (`cotab_after_oracle.py --divzero`). The engine's share is
  0 (`original-bugs.md`).
- The award: every creature in the list in play and not animated gains, by class (+0x75, signed): cleric (0) with
  Wisdom > 15, fighter (2) with Strength > 15, paladin (3) with Strength and Wisdom, ranger (4) with Strength,
  Intelligence and Wisdom, magic-user (5) with Intelligence, thief (6) with Dexterity: share / 10 + share; classes 8,
  10–14 and 16: share / 2; 9 and 15: share / 3; any other: the share (`AfterCombat.ExperienceForCotab`). PoR had no
  paladin and ranger bonus.

## 5. The removal `:13c7`

$7EC8 = 0. Every creature that is not a party member (combat record +0x13 set) or is hostile (+0x197 = 1): DS:4804 = 1,
+1 to the count when out of play (+0x196 ≠ 1), and it leaves the list (`tpov_00a7:3a25(1, +0x13)`: its icon freed,
the record freed; $7F3E − 1 for a hostile party member). The others lose their combat record. $7EC8 = the count; the
head of the list becomes current.

## 6. The NPC share `:150e`

PoR's 0x6866 on Curse's offsets: an NPC (+0xF7 ≥ 0x80) that is okay takes (+0xF8 AND 7) shares of each pool word > 0,
the others one share each; when anything was taken a full-screen window lists each NPC okay with +0xF8 ≠ 0 at (5,
5 + 2k), colour 10, through `root:5178`: the name, CS:14C8, then **CS:14DA when the record's sex byte +0x119 is 0, else
CS:14E6**, then CS:14DE (the oracle logs which of the two each line carries); then the key line CS:14EB. Text keys
`Msg.NpcHidesShare`, `Msg.NpcHis`, `Msg.NpcHer`, `Msg.NpcShareEnd` (Curse's own; PoR's one-piece `Msg.TakesShare` has
no Curse partner).

## 7. The summary `:0abc`

Window `root:1330`, then in colour 10 at column 1 row 3 the result:

- no monster removed or counted (4804 = 0) and no duel: CS:0A39 (found treasure, `Msg.FoundTreasure`);
- else not fled: (no duel or won) and (won or $7EE6 = 0): CS:0A26 (party won) outside a duel, CS:0A0F (duel won) in
  one; otherwise **CS:09F6, the lost line, also outside a duel** (a $7EE6 fight with no winner), $7EC7 = 0x80 and the
  share shown 0 (`Msg.LostDuel`, paired by hand to 0x6673);
- fled: CS:09E2 (`Msg.PartyFled`), the treasure list freed, the pool zeroed, the share shown 0.

Row 5: CS:0A57 (duel) or CS:0A6D, then the share (DS:8B72, `Str`); row 7: CS:0A86; the key line CS:0A99. Core:
`AfterCombat.CotabSummary` returns the line and the share (`AfterCombatOutcome.Summary`); the Client's summary uses
them when set.

## 8. The loot menu `:10c3`

PoR's 0x644B with Curse's line strings (CS:1024 base, CS:1046 / 105B with money / items only, CS:1033 / 1039 tail):

- **Detect:** only with items, the current character's 84 memorised slots (+0x1E) are walked for the first byte equal
  to 5, 11 or **0x4D**, and only while that character is in play (+0x196 ≠ 0). The three ids are all named Detect
  Magic in Curse's spell names (0x4D: casting class 1 in the spell table, ids 77–80). `LootRules.DetectSpell`. D
  casts through `tpov_00c2:12e1(spell)`.
- **Take's item list** `:0dfc` / `:0d2b` (s125): the window `root:1330` (the full-screen frame, **no title**), every
  treasure item named (`tpov_00ed:0466`), then the list routine `tpov_0104:0e9f` with the window (1, 1)–(38, 22),
  colours 13 / 10 / 15, the prompt CS:0D1E and the word list, from the position word (0 at the start): **22 rows from
  row 1** (PoR: a "Loot" title on row 1 and 19 rows from row 4). T or Return gives the lit item through the copy step
  `tpov_0048:034c` and unlinks it from DS:6FA6; anything else, or an empty list, leaves; `tpov_00ed:2a29` at the end.
  Client: `VenueScreens.ItemPage` (`CotabItemPageFirstRow`, `CotabItemPageRows`; the shop's Buy passes the same window,
  `cotab-shops.md` §2). **Played s125 against DOSBox-X** (ECL3 block 18's fight with MOGION; `MACHINE=ega
  CYCLES=20000`, the Client `--art dos`): test copy `cotab_mon_patch.py MON3CHA.DAX <24|25|17> 0x78=1 0x12C=1 0x1A4=1
  0x1E..0x29=0 0x73=0 0x199=0 0x124=50 0x19A=50 0x19B=50` (hit points 1, no spells, THAC0 0, AC 10; with hit points 1
  alone the party is destroyed by the Hold Persons, with attacks 0 the monsters never close in), save
  `cotab_test_save.py GAME SAVEDIR E --script 18 --pos 0,0,0 --code 0x9D80=09000001e64b01014197 --vector 4=0x9D80
  --cell 0x7EC6=100` (SAVE 0 → $4BE6; GOTO $9741, the script's own CLRMON / LOADMON × 3 / COMBAT), every member on
  Quick (`fight_frames.py grab … --rule 'VIEW AIM=q' --rule 'CONTINUE BATTLE=n'`: both sides ask "CONTINUE BATTLE"
  once the last monster is down). The summary (3475 each), the take's page 1, page 2 after Next (the last 22 of the 23
  items) and page 1 after Prev: 0 of 64,000 pixels apart; the loot menu differs only in the hit points (dice) and the
  Client's help lines. Before s125 the Client drew PoR's page (title, 19 rows).
- V `tpov_00af:0b70` (View), T `:0f2e` (Take), P `tpov_00ba:0527` (Pool, refused when the key came extended: Down),
  S `tpov_00ba:0659` (Share), E / Escape: the exit question (CS:1073, CS:1093, CS:106A; `tpov_004c:17aa`) when money
  or items are left.
- **G / O** are Home / End: the menu runs with extended keys allowed, so it returns their scan codes 0x47 / 0x4F
  (by the menu routine's rule the keypad digits 7 / 1 become them too, `cotab-fight.md` "The menu routine"); a typed letter G or O is no entry's
  hotkey and never comes back. They go to the party selection `tpov_00af:32cf` (previous / next member, PoR 0x23819)
  and the party list `tpov_00ed:0798`. As PoR's: Del / Shift-F1 / Shift-F3 / F10 come back as S / T / V / D, and D's
  spell byte is only written when a detect spell is found (PoR's bug, the engine's rule `LootRules.ExtendedKey`).

## 9. COMBAT around it (`tpov_003c:17e4`)

No LOADMON and no duel: shop ($7F6C), temple ($7EE2) or the step alone. Otherwise the view cap, the fight, the step;
then **outdoors ($4BE6 = 0) the big-picture load `tpov_0110:080c(0x79)`**, the overland map BIGPIC 121, after every
fight (no DS:72A4 test, unlike LOADFILES; the fight's start freed the old copy, so it is read again); the redraw at the
end (`tpov_00ed:2a29`, mode 3) draws it (`cotab-ecl.md` §5b, `CotabPictures`). DS:8B70 is cleared after it.

## 10. Open items (all settled)

- (Settled s148.) D's cast with id 0x4D goes through `CampScreens.LootDetect` → `CampCast`, which runs Curse's cast
  `tpov_00c2:12e1` (the miscast, Curse's routines) on a Curse game.
- **Compared s112** (DOSBox-X vs Client on Xvfb, an overland fight planted in script 80 by `cotab_test_save.py`
  (vector 4 → `SAVE 0 → $4BE6; LOADMON 83, 1, 83; COMBAT; GOTO $8014`, slot C; LOADMON 60, 6, 60 for the defeat, slot D),
  Quick for every member): the summary's three lines and key line, the defeat window's text and key line, the loot
  screen's PIC 1 in the box and the overland map after the loot match cell for cell once the Client takes the module's
  `Msg.*` texts (it showed its own wordings) and drops PoR's "THE END" title (Curse's `:17a2` window `root:1330` has
  none). Left at s112, settled since (the stone frame and the lit entry: `cotab-frame.md`, s114–s116; the outdoor
  arena: `cotab-fight.md`, WILDCOM): every Curse window frame is PoR's braid in the Client (Curse draws its own stone frame from the tables
  DS:0B50 / 0B78 / 0BA0 / 0BE2 / 0C0B over symbols 0x11E +; the 3D layout's inner view box is not drawn by Curse), the
  lit menu entry (Curse: inverse, black on white; the Client: white text), and the fight's arena outdoors (DOSBox-X:
  the wilderness arena; the Client: a dungeon arena).
- The effect handlers run on removal are Curse's when the fight's effect engine is Curse's (`RemoveEffect` hook);
  the oracle traps `tpov_00e3:00c7`.
