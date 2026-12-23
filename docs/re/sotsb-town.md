# Secret of the Silver Blades v1.30: camp, shop, temple, treasure, training hall

Read s156 (lane T) in the `sotsb13` Ghidra project (`~/snap/ghidra/common/sotsb13`, addresses `tpov_NNNN:off` of
GAME.OVR; `bin/sotsbaddr` turns them into file offsets) against Curse's `cotab13`. Record offsets are SotSB's (the
439-byte record, `CreatureLayout.Sotsb`), item records 0x43 bytes (`sotsb-save.md` section 2).

## 0. How the units pair with Curse's

Each SotSB unit was paired with Curse's by shared byte 6-grams, then routine by routine by listing diffs with Curse's
record offsets mapped to SotSB's (from the two `CreatureLayout` tables) and DS cells, call targets and string
constants masked (the method of the doors, `sotsb-party.md` section 7):

| Curse | SotSB | What |
| --- | --- | --- |
| `tpov_009d` | `tpov_00e1` | the camp |
| `tpov_00b6` | `tpov_010c` | the clock and the rest loop |
| `tpov_0048` | `tpov_0079` | the shop |
| `tpov_0042` | `tpov_006c` | the temple |
| `tpov_0045` | `tpov_0072` | after combat, the treasure page |
| `tpov_00a7` | `tpov_00ef` | the start menu and the training hall |
| `tpov_00ed` | `tpov_0151` | display, names, messages, the stat recalculation |
| `tpov_00e3` | `tpov_0145` | the effect engine, dice, the heal |
| `tpov_00af` | `tpov_0100` | View, the items menu, party selection |
| `tpov_00ba` | `tpov_013c` | money and the pool |
| `tpov_0104` | `tpov_016b` | the menu routines |

## 1. The heal `tpov_0145:21bf(flag, amount, creature)`

Curse's `tpov_00e3:23d5` on SotSB's offsets (status 0x1A6, in play 0x1A7, HP 0x1B5, max HP 0x70): only for status 0,
1, 4, 5 (the set at `:219f`, 0x33 as Curse's); with the flag only below full HP; HP + amount (a byte), at most max HP;
out of play, dying (5) becomes unconscious (4). **The one difference:** an unconscious creature outside a fight
(DS:67E7 ≠ 5) gets status 0 and in play 1 written by the heal itself; Curse calls handler 0x4E there. Engine:
`EffectHandlers.SotsbRestoreHitPoints` (`RestoreHitPoints` when `Sotsb`): the camp's rest, the temple's cures.

## 2. The camp (`tpov_00e1`)

**Menu** `:30df` (`sotsb-party.md` section 7): the line DS:03D7 "Save View Magic Rest Alter Fix Exit" with an **empty
prompt** (CS:30AF; Curse "Camp:"), no song. After the menu call the lit-word cell DS:8A61 is kept and put back after
the entry has run (so the camp line comes back with the word just used lit); M, R and A set it to 1 first, V clears
DS:8A88 (display). S: the save count $4C3C + 1 (above 29 the copy-protection question, left out, and the count back to
0) **on the key**, then the writer `tpov_00f8:2fab` and "Quit TO DOS" (CS:30CE, Y halts). V: `tpov_0100:0d0f`, the
command line's View. M `:1757`, R `:0ce7`, F `:2f86`, A `:2054`. An extended key: the party selection
`tpov_0100:39ae`. Engine: `CampContext.Sotsb`, `CampScreens.SotsbCampEntry`, `PorGame.SotsbCampSaveCount`.

**The Amiga's camp** h0:235a (SotSB Amiga v1.0, read s164 with capstone; `sotsb-g9-gate.md`, the saved flag's
paragraph): the line "Save View Magic Rest Alt Fix Load Exit" (A4 −0x7429). S: the count +0x9878 + 1 (from 30 the
rule-book word question h0:278, the count back to 0; left out as DOS's), the save h0:27e30, then "Exit Game:"
(h0:27f3, Y: the program's exit), the Amiga's words for DOS's quit question (the Client keeps the module's). L: the
Load (h0:2516), ported s164 under the Amiga keys (`CampScreens.SotsbAmigaCampLine`, `ClientPlayer.SotsbCampLoad`).

**Rest** `:0ce7` = Curse's `tpov_009d:07c2`; the rest loop `tpov_010c:0d25` = Curse's `tpov_00b6:0cef` (one more
argument 1 to a display call); the preparation ticks `tpov_010c:0b8e` / `:0c3f` = Curse's `:0b4d` / `:0c03` on the
record byte **0x69** (Curse's camp hours 0x72; `CreatureField.SpellPrepHours`) and the per-member timers DS:8DA9
(Curse DS:758D), no wrap below 0 as Curse's. The interruption cells are Curse's $7ED2 / $7ED3
(`sotsb-difficulty.md`); the no-magic word [DS:67C6] + 0x1CA = $4BE5 as Curse's (`:089c`). Engine: `CampRest` and
`CampSpells.NoMagicCell` take Curse's rules under SotSB's handlers too. The scribing finish `tpov_010c:095e` walks into bundles (an item of type 0x49 and its +0x39 pieces chained at
+0x3F, `sotsb-save.md` section 2), Curse's `:0a22` does not: ported s157 (`CampSpells.FinishScribe`, `sotsb-spells.md` section 4).
The rest's effect timeouts
run SotSB's handlers, of which only class 12's are ported (`sotsb-party.md` section 6).

**Magic** `:1757`: the line DS:0400 "Cast Memorize Scribe Display Rest Exit", empty prompt, DS:8A61 kept around each
entry; C `:09d1` (the cast menu, the command line's C), M `:0e3d`, S `:10a7`, D `:158d`, R the camp's Rest. Memorize
and Scribe are Curse's `:0955` / `:0bab` in their flow (the listing differences are the prompts' string building and
the spell table DS:449D for Curse's DS:37DC); Display `:158d` is shorter than Curse's `:103a`; read s173 (sotsb13): per member the name (a label), then every effect of its list (+0xFB) named by its own table DS:2227 + 38·id (string[37]; an empty name left out, no spell-table lookup), each after the one-space string CS:1574, else the none line CS:1576 (its own wording), a blank entry; the frame root:19d0(1) and the list `tpov_016b:13ee` with the empty title CS:158C. **Ported** s173 (`CampScreens.Display` under SotSB, the names as `EffectLabel.SotsbN` from `SotsbProgram.EffectNames`; test `SotsbCampDisplayTests`).
The Client refuses Cast (lane U) and the spell pages while the camp has no SotSB spell table (no program and no module table: a degenerate setup, G9 s160).

**Alter** `:2054`: the line DS:0429 "Order Drop Speed Icon Level Exit", empty prompt (DS:07E5); DS:67EB and DS:67ED
:= 1 on entry; DS:8A61 kept and put back around each entry. L the level menu `:1db0` (`sotsb-difficulty.md`; the
engine writes $4CF4, `PorGame.SotsbLevel`, which LOADMON's scaling now reads on SotSB in place of the DIFFICULTY
option), O Order `:1ad8`, D Drop `:1c53`, S Speed `:1ed8` (= Curse's `:1b7b`), I the icon editor `tpov_00ef:3dfc`
with DS:7420 = 2 for the call, then the redraw `tpov_0151:3031`.
- **Order** `:1ad8` (Curse `:1864`): Place moves the member with **Up / Down** (0x48 / 0x50) where Curse and PoR test
  Home / End (0x47 / 0x4F). The Client answers Up / Down in Place mode; Home / End still move there too (the Client's
  member keys: extra keys, input only, G9 s160).
- **Drop** `:1c53`: a party of one (no next member, the current one the head) asks "quit TO DOS: " (CS:1BE5); Y runs
  `tpov_00ef:38a4(1, 0)` (the member removal, `sotsb-party.md` section 4) and halts: the program ends. Otherwise "will be gone" (CS:1BF3) under the name, "Drop from party? "; Y:
  "bids you farewell" when in play (0x1A7), else "is dumped in a ditch", then `tpov_00ef:38a4(1, 0)` (the member
  leaves) and the party list; N: "Breathes A sigh of relief" **only when in play** (PoR's camp says it always).
- Icon: refused in the Client (the editor is in the start menu's unit, lane S).

**Fix** `:2f86` (read and ported s157; `SotsbCampFix`, the Client's `VenueScreens.SotsbFix`): not Curse's FIX
(`cotab-fix.md`), though its HP part is Curse's in shape. Frame: the HP pool, four slot counts, and per cure a count
and a need (Heal, Stone to Flesh, Neutralize Poison, Raise Dead, Remove Curse, Cure Blindness, Cure Disease). No
memorised spell is used up. Okay (`:2139`) = status 0x1A6 = 0.
1. `:2377` missing HP Σ (0x70 − 0x1B5), a 16-bit sum, every member: 0 → nothing at all (the flag 0).
2. `:215c` per okay member its 75 memorised bytes 0x1E..0x68: 3 / 0x62 1d8 into the pool, 0x3A 2d8+1, 0x47 3d8+3, 0x24
   (Heal) 4d8+5 and Heal +1; 0x43 Poison, 0x4B Raise, 0x2B / 0x59 Curse, 0x71 Stone, 0x25 Blind, 0x27 Disease +1 each.
3. The rest time DS:8D9C (14 bytes) kept; `:23d1` sets it as Curse's `:20ed` on SotSB's slots: per okay member with
   Wisdom 0x15 > 3, cleric level 1 (0x132) 15 min each and druid 0x13A 30 (both into the level 1 count), level 4
   (0x135) 60, 5 (0x136) 75, 6 (0x137) 90; base 240 / 360 (4 or 5) / 480 (6); capacity +27 (cleric L1), +27 (druid),
   +34 or +78 (with L5), +90 (L6); the longest; missing < capacity → ÷ (capacity div missing) as a byte. Curse's three
   faults are here too (capacity from the Move's count 14, stale slot times, the divide error): fixed.
4. The rest loop `tpov_010c:0d25(0)` (quiet). Interrupted: the flag set, return (nothing healed).
5. `:2291` per level 1 slot 1d8, L4 2d8+1, L5 3d8+3, L6 **4d8+3** (memorised Heal: +5) into the pool.
6. `:28fe` the cures, per member in party order, each with a count left, one down per member cured, `tpov_0151:173f(1,
   10, text, member)`: Heal: 0x44 → 0x44, 0x21 and the four diseases DS:1B3E removed (no lock), "is healed"; Stone:
   status 7 → 0, in play 1, HP 1, "is changed back to flesh"; Poison: 0x37 → HP 0 → 1, 0x37 / 0x16 / 0x0F removed
   locked, in play 1, status 0, "is detoxified"; Raise: status 6, race 0x6B not 1 or 2 → the temple's Raise Dead (section 5)
   over **seven** levels and without its stat recalculation, "has been raised from the dead"; Curse: 0x24 →
   `tpov_0113:376b` (DS:8C67 = member; no item test), "is relieved of a curse"; then only when Heal did not treat the
   member: Disease: each disease present removed locked with `tpov_0145:16c0(0)`, "is cured of disease" (**count never
   lowered**: bug, fixed); then only when neither treated it: Blind: 0x21 on the member → 0x21 removed from and the
   message on **DS:7D38**, the current character (count never lowered: bug, fixed: the member, one down).
7. `:27c2` the pool handed out as Curse's `:2280` (heal `tpov_0145:21bf(0)`); the party list `tpov_0151:07c4`, the
   position line `:316a`, the rest time put back.
8. `:2e41` the needs (the counts keep what step 6 left): dead (not race 1 / 2), stoned, 0x24, 0x37, 0x44; without 0x44
   0x21 and **0x22** (one disease only). `:25ec` adds the okay members' slots to the counts (Heal 0x137, Stone 0x14C,
   Raise 0x136, Poison 0x135, Curse 0x14A + 0x134, Blind 0x134, Disease 0x134) and sets the rest time to 90 × Heal + 90
   × Stone + 75 × Raise + 60 × Poison + 45 × (Disease + Blind + Curse), each term min(need, count) (`:0000`); the
   counts themselves are not limited.
9. A second quiet rest (interrupted: return), the cures of step 6 again (no HP), the redraw, the rest time put back.
Messages CS:2876–:28F0 (`Msg.SotsbFix*`). Oracle: `tools/scripts/sotsb_fix_oracle.py` (fixture `fix.json`, 600
cases, the rest loop trapped with its rest time logged), `SotsbCampFixProgramTests`; original bugs logged in
`original-bugs.md`.
**DOSBox-X (s157, lane J; EGA, 10000 cycles):** saves from B (`sotsb_test_save.py` script 16, disk 1, 15,11 S, 00:04;
Dominic the only cleric: slots L1 5, L4 3, Wisdom > 3), Encamp, F, then the camp's Save into a new slot on both
sides; the DOSBox-X `SAVGAMx.DAT` / `CHRDATxn.SAV` / `.SFX` against the Client's engine save, cell by cell and byte by
byte. (1) Guy 89/95, Paine 69/74 (missing 11), nothing memorised: DOSBox-X 01:49, the Client 02:09; every HP full on
both, memorised bytes and every other cell and member byte equal (the only member differences are the far pointers
+0xFB..+0xFE, +0x19D..+0x1A0 and the effect records' +5..+8, runtime addresses the program saves). The program's time:
615 (360 + 5 × 15 + 3 × 60) ÷ (capacity 14 + 27 + 34 = 75 div 11 = 6) = 102 min, rested in 5-minute ticks: 105;
the port's 61 div 11 = 5: 123, 125. (2) Missing 16 with four Cure Light Wounds memorised by Dominic: 02:39 (615 div
(75 div 16) = 153 → 155) against 03:29; HP full, the memorised bytes unchanged on both (no slot is spent). (3)
Morgaine stoned (status 7, in play 0), Guy 93/95, Dominic with Stone to Flesh memorised: "MORGAINE" / "IS CHANGED BACK
TO FLESH" typed in the text box, every grabbed frame equal to the pixel (7 of 7), Morgaine's whole record equal after
(status 0, HP); the clock 00:14 against 00:24: the program also counts Dominic's times again for the stoned Morgaine
after him (capacity 14 + 61 + 61 = 136, div 2 = 68: 615 div 68 = 9 → 10 min; the port 61 div 2 = 30: 20 min). So in
SotSB too the capacity starts at the Move's 14 and a non-okay member re-uses the times before; both stay fixed as
Curse's (`original-bugs.md`, the port rests longer). Not reached in DOSBox-X: the second rest and cures (steps 8–9;
no need was left in these runs); settled under the oracle instead: `sotsb_fix_oracle.py` answers both rests per case
(`rests`, interrupted 1 in 4) and runs steps 8–9 in the program's own code: of the 600 cases (all equal) 349 reach
the second rest, 248 go on past it and 120 run cures after it.

## 3. After combat and the treasure page (`tpov_0072`)

The step `:17b8` is Curse's `tpov_0045:17a2` in shape (survey section 11e): results `:0518`, the removal `:12b1`, the stat
recalculation `tpov_0151:2141` on each creature left, the NPC share `:152b`, the summary `:09d7`, then the loot menu
`:0fb0` **only while the pool holds money or the list items** (DS:59C2 / 59C3; Curse's runs it always), the defeat
screen; the end also clears $4CF5 (s160: [DS:67C6] + 0x3EA; its readers are the award `:0338` and the summary
`:0af2`, both ported; a scan for every `+0x3EA` operand finds only these and the clear `:1990`; ECL1 block 16 sets and
clears it with SAVE). The results end **eleven** effects on each party member, the
ids DS:1B42–1B4C (0x03, 0x0B, 0x15, 0x17, 0x1B, 0x23, 0x28, 0x1F, 0x33, 0x34, 0x35; the loop runs 1..0x0B where Curse's
runs 1..0x13 over DS:02AA) through `tpov_0145:002a`. Engine: `AfterCombat` takes Curse's path on SotSB
(`AfterCombat.SotsbEndedEffects`), `EncounterHost.AfterCombatStepCotab` with `SotsbStatRecalc`.
**Compared under emulation (s157)**: `tools/scripts/sotsb_after_oracle.py` runs `:17b8` itself on made-up lists (600
cases: won, fled, defeated, duel, demo, $4CF5 set and clear; the effect removal, recalculation, NPC share and loot
menu trapped, the summary `:09d7` run with its text logged), `SotsbAfterCombatProgramTests`. The results `:0518` are
Curse's; SotSB's own parts, ported (`AfterCombat.Sotsb.cs`; without them 2,285 differences):
- The share `:0000` (DS:A4BC): **only a creature that is not a party member** (combat record +0x13 = 1) adds its
  coins, and only the words +0x105..+0x10F into the pool's dwords 1..6 (+0x103 and pool dword 0 never); experience
  +0x14E + +0x131 × +0x150, the pool's (÷ 200, ÷ 20, ÷ 2, × 1, × 5, × 250, × 2200) and the items' plus (400 × plus > 0, to
  DS:7D40) as Curse's; ÷ ($7F3E − DS:A4BB).
- The award `:032b`: **nothing while $4CF5 is set**; a cleric needs Wisdom above **14** (Curse 15), the rest Curse's.
- The removal `:12b1`: as Curse's, plus $7EC7 := 1 when a removed creature had fled (status 3) and $7EC7 was 0, and
  $4CF8 := 1 when the **first** creature it removes is out of play. Readers (s160): none. $4CF8 is [DS:67C6] + 0x3F0;
  the only access in START and GAME.OVR is this store (`tpov_0072:1320`; a byte scan for every `[reg + 0x3F0]`
  operand finds no other), and no shipped ECL block names $4CF8 (`ecl.py dis --vm sotsb` over all 22 blocks). $7EC7 ([DS:67CA] +
  0x58E) is written only in `tpov_0072` (0x81 at `:07f9`, 0x80 at `:18f2`, 0 at `:17c7`, 1 here); the scripts only
  COMPARE it with 128 (party destroyed, 127 places; the same scan finds no other `+0x58E` access), so the removal's 1 for a fled monster reads as "not destroyed",
  as 0 would. Both ported as written (`AfterCombat.SotsbSummary`); neither changes play.
- `:13e9` (not in Curse), on the loot path before the NPC share: every item of type 0x37, 0x38 or 0x39 leaves the
  treasure list (`AfterCombat.SotsbSweepAmmunition`). Read s160: the types are the giants' **boulders** (ITEMS rows
  0x37–0x39: slot 0, two hands, 2d12 / 2d8 / 2d10, ranges 25 / 21 / 21, class mask 0x08, flags 0x1A; every
  MON1ITM item of those types, blocks 12–15 and 98, has the words 0, 0 / 111, 56 = "Boulder"); the routine frees the matching head entries, then every later match,
  as the port's one pass.
- The summary's number is Str into a string[10]: a share below −999,999,999 (a wrapped pool) loses its last digit on
  screen (machine limit, the Client shows the whole number).
DOSBox-X (s157, save J = `sotsb_test_save.py` from B, script 16, 15,11 S; M, Down, Up into Marcus's trap; every member
Quick): the party was destroyed three times (stock, 250 HP, level 18: the fight's spell-casters take everyone out), so
the defeat screen ("THE MONSTERS REJOICE …", then the start menu) is the only after-combat screen seen: equal to the
Client's at 320 × 200 once the Client stopped drawing PoR's "THE END" title over it (SotSB's window has none, as Curse's;
`ClientPlayer.PartyDestroyed`), and the start menu after the key equal.
**A won fight (DOSBox-X s157, lane J; EGA, 10000 cycles):** the same trap with its three monster kinds at 1 HP in the
scratch copies of both sides (`cotab_mon_patch.py MON1CHA.DAX 1|13|33 0x70=1 0x1B5=1`; XP words +0x131, +0x14E,
+0x150 untouched) and save J's members at 150 / 150 HP; Quick for every member, "Continue battle" No, the summary,
Share, Take every item with the first member, Exit, Encamp, Save; the DOSBox-X files against the Client's engine save.
The summary `:09d7` equal to the pixel but the share's digits (75 pixels): "THE PARTY HAS WON." row 3, the share row 5,
"EXPERIENCE POINTS." row 7, "THE PARTY HAS FOUND TREASURE!" row 10. The share: DOSBox-X 22,511 with Paine stoned (5
okay members), the Client 18,759 with all six okay. Each side reconciles with the share `:0000` from its own items:
monsters 13,756 (3 × (315 + 23 × 5) + 3 × (2,700 + 54 × 16) + 2 × (725 + 27 × 6)), the pool 94,000 (the giants'
3 × 2,000 at +0x10B into dword 4, × 5; TREASURE's 80 × 250 and 20 × 2,200), 400 × plus (+0x32) of every list item:
the giants' three carried items (MON1ITM block 13, type 0x39, plus 1) and the six rolled ones (plus 1,1,4,1,1,1 in
DOSBox-X, 2,2,2,1,1,1 in the Client): 112,556 on both, div 5 = 22,511, div 6 = 18,759. A second DOSBox-X run (other
rolled items) gave 37,252 (3 okay, plus 7); a Client run with Paine stoned in the save (Dominic stoned in the fight,
4 okay, plus 8): 28,039. The members' XP: +share × 1.1 for the single-class members with the prime score (the bonus)
and +share div 2 for Malachite (two classes), nothing for the stoned, the same on both; the coins after Share equal
on every member, the stoned included (6,000 at +0x10B, TREASURE's 80 and 20, remainders to the first members); the
loot menu and its lines equal (but the HP column). The giants' type-0x39 items leave the list on both sides (the
ammunition sweep `:13e9`, after their XP counted); the quarrels (type 0x0C) stay. The rolled items differ by the dice,
so the item list is compared for its frame only; the Client's rolled records carry no name string at +0 (DOSBox-X's
"Shield", "Bracers"…). Not play (s160): the name routine `tpov_0151:0438` (item, …) clears the item's own +0 string
first and rebuilds it from the type and the three words +0x2F..+0x31 (into the item itself, 0x28 bytes) every time
it names an item, so the saved text is never read back for play; the Client names from the words too.
Not a difference: DOSBox-X comes back to the move line "EXIT" (the walk
mode DS:A4D4 stays set from the M before the trap, `sotsb-party.md` section 7), the Client to its command line (one scheme
for every module, decided s156). Display only (G9 s160): with a member's 0x70 / 0x1B5 patched to 150 the program drew the 150 in
yellow (current below maximum, `tpov_0151:0ba6` compares 0x1B5 with 0x70 unsigned) while the saved 0x70 stayed 150:
what raises the loaded maximum above a patched value was not read (unpatched saves draw alike on both sides). The fight
panel's "HITPOINTS" disagrees the other way: DOSBox-X drew Dominic's 130 (of 150) green, the Client Paine's 121 (of
150) yellow; the panel's colour routine was not read either.

**The loot menu** `:0fb0` = Curse's `:10c3`: Detect walks the **75** memorised slots for 5, 11 or 0x4D, only while the
current member is in play (0x1A7); the money / items flags live in DS:59C2 / 59C3 (Curse's locals); the exit question
through `tpov_007d:193e`. **Take** `:0dee` / `:0cc7` / `:0bf4` = Curse's `:0f2e` / `:0dfc` / `:0d2b` with **0x43**
records (the free size) and the list's window call one argument longer (display). The copy step is the shop's
`tpov_0079:0338` (section 4): a 0x43 copy, link +0x2A cleared. Engine: `SotsbItems.CopyFor` widens a 63-byte record (a
placed treasure from `ITEM*.DAX`) to 0x43 with the piece pointer +0x3F nil; `LootRules.DetectSpell` on SotSB's layout;
the Client's item page is Curse's (22 rows from row 1, no title).

**Random treasure** (read s160; G9 Part A). TREASURE `tpov_0050:1e3d` (OVR 0x2A48): the seven coin words into the pool
DS:87AC; an item byte below 0x80 loads that `ITEM*.DAX` block (63-byte records into 0x43 nodes); 0xFF nothing; 0x80 + n
makes n items, each the treasure list's new head, then names the list (`tpov_0151:0438`, display). **SotSB's own
type roll** (not PoR's; every 1d100 lands on a type, so no leftover type as in PoR): 1d100 1–31 → 1d100: 1–20 → 1d10
(1–2 type 6, 3–6 8, 7–8 0x46, 9 0x0F, 10 0x1D); 21–44 → 1d3 (5, 0x0C, 0x1E); 45–60 → 1d20 (1–3 7, 4–6 0x18, 7–9 0x16,
10–12 0x19, 13–14 0x17, 15–17 0x1C, 18–20 0x0F); 61–100 → 1d4 < 4: 1d20 (1–8 0x12, 9–13 0x11, 14 0x0D, 15 0x10,
16–18 0x13, 19–20 0x14), else 1d8 (1 → 1, 2–3 4, 4–5 9, 6 0x0A, 7 0x0E, 8 0x47); 32–62 → 0x27; 63–70 → 0x28; 71–80 →
0x25; 81–85 → 0x3B; 86–95 → 1d20 (1–3 0x1F, 4–11 0x23, 12–16 0x24, 17 0x20, 18 0x21, 19–20 0x22); 96–100 → 1d6 (1–2
0x32, 3–4 0x2F, 5 0x34, 6 0x35). **The maker `tpov_013c:10f2`**(type, var item) (Ghidra splits it at `:1133`, `:160a`,
`:1802`, `:1873`, the 64 KB call artifact of `sotsb-save.md`): a zeroed 0x43 record, +0x35 = 6, +0x2E the type. Types
1–0x25, 0x32, 0x46, 0x47, 0x3B: the plus `tpov_013c:10b0` (1d10: 1–6 → 1, 7–9 → 2, 10 → 3), the name words by type
(the plus word 0x6E + plus), a weight word +0x37 by type (5 and the others not listed: count +0x39 = 20), a value
+0x3A = plus × a price by type (1000 by default); type 7 with 1d5 = 5 becomes row 0x31. Types 0x27 / 0x28 (magic-user /
cleric scrolls): 1d3 spells, each by 1d7 / 1d6 for its level and a die into that level's row of DS:585C / DS:580C
(`SotsbTreasureMaker.ScrollTables`), value + 150 × level, words "n Spell(s)", "Scroll", "Mage" / "Cler". 0x2F (1d8:
rows 1, 0x11, 0x19, 0x29), 0x34 (row 0x21), 0x35 (row 9): the random item array DS:0A28's row copied (three words,
plus 1, the weight, the value, three property bytes; PoR's layout, **seven rows**, 1..0x31); any other type stays
bare. Engine: `SotsbTreasureMaker`, `EncounterHost.Treasure` on the SotSB profile (before s160 SotSB ran PoR's roll
and maker on 63-byte records, and the SotSB folder gave no random item array: `PorEncounterData` now rebuilds it from
`rules/randomItems.json`). Checked: `tools/scripts/sotsb_treasure_oracle.py` (600 cases, 0–12 items each, the dice
run as they are), `SotsbTreasureProgramTests`: every record and RandSeed equal.

## 4. The shop (`tpov_0079`)

The loop `:0804` is Curse's `:06e7` with display differences (the menu "Buy View Take Pool Share Appraise Exit" /
"Buy View Pool Appraise Exit" is Curse's; Up / Down pick the member). Beyond Buy (G9 s160): View is the command line's `tpov_0100:0d0f`, Take `tpov_013c:0da4`,
Pool `:0581` and Share `:06a1` are the loot's and the vault's routines (compared there, section 3, section 6); **Appraise**
`tpov_013c:19f2` (OVR 0x353B3, no Ghidra function: read s161 by an instruction compare with Curse's `tpov_00ba:1928`)
is Curse's routine (menu, G / J / E, K Keep only under the carry test `:0062` and 16 items, Sell = value div 5
platinum `:0237`, the empty-pack Keep slip `:1edf` / `:2247`, `original-bugs.md`) with three changes: the value is a
longint at **half** Curse's (gems 1d100 1–25 5, 26–50 25, 51–70 50, 71–90 250, 91–99 500, 100 2500; jewellery
50 + R(450), 100 + R(500), 150 + R(750), 250 + R(1250), 500 + R(2500), 1000 + R(3000), 1000 + R(5000) over the same
bands), and the kept record is 0x43 bytes, type +0x2E = 0x2F, word +0x31 = 0x7A "Gem" / 0x7B "Jewelry" (Curse's
0x65 / 0xD6 are "2 Spells" and "" in SotSB's word table). Ported: `ShopRules.Appraise(…, sotsb)`;
`ShopRulesTests.Sotsb_*`, `SotsbTownScreenTests.The_shop_appraises_a_gem_at_sotsbs_value`. Take's coin list opens on
the shared cell DS:8A61 (s161 / s162, `sotsb-g9-gate.md` Part B): T or Return on Take (word 3, past the list's two
words, `tpov_016b:0426` sets 1) lights Select; Shift-F1 leaves the cell where the menu had it (`:03c9` moves it only
for a letter, Left / Right and the mouse), so on word 1 / 2 it lights Select / Exit, on word 3+ Select; the temple's
Take likewise. DOSBox-X s162 (save C, 14,5 S): P, T (Select), E, Shift-F1 on View (Exit), Return, Left, Shift-F1 on
Buy (Select), Escape: row 24 equal to the Client's in every frame. **Buy** `:0469` (Curse
`:0474`): DS:59C4 := 1, the position word 0, the entry the stock head DS:87C8; each pass the stock page `:0033` then:
- **The page** `:0033`: each stock item's value word +0x3A 0 becomes 1; its name field becomes the row: **38**
  spaces (Curse 30), the price's digits ending at column 38, the item's name over the start, the length 0x26; the list
  `tpov_016b:13ee` (window (1, 1)–(38, 22), prompt "Items: ", word "Buy"); then the naming routine `tpov_0151:0438`
  builds every name again. The price by the class word [DS:67CA] + 0x6DA ($7F6D): 1, 2, 4, 8 shift the value right by
  4, 3, 2, 1; **16 the value** (a case of its own; Curse charged a stale word there); 32, 64, 128 shift left 1, 2, 3
  (a word, zero-extended); any other class shows the value.
- B or Return: the price as above (another class: the stack's residue, **original bug, fixed**: the price shown).
  The member's gold `tpov_0100:3a8e` and the pool's `tpov_013c:00e9` are Σ coins × value (copper 1, silver 10,
  electrum 100, gold 200, platinum 1000) **div 200, truncated** (Curse and PoR add 100 first), compared as longints:
  the member pays when its gold covers the price, else the pool when its gold does, else "Not enough Money." on row 24.
  Then the copy step `:0338`: the carry test `tpov_0100:392a` (= Curse's `tpov_00af:324b`) refuses with "OverLoaded"
  on row 24; else a 0x43 copy at the end of the member's items and `tpov_0151:2141`; only then the payer's coins
  become the 16-bit remainder (`tpov_013c:0164` member / `:01b9` pool, = Curse's: platinum and gold) and **row 24 says
  "NAME buys a ITEM"** (CS:044E; " buys " CS:0447 for an item with a count +0x39), the item's rebuilt name.
- Any other key leaves.

Engine: `SotsbShop` (Core), `VenueScreens.SotsbBuy`. Checked under emulation: `tools/scripts/sotsb_shop_oracle.py`
(Buy run whole with the list and the carry test scripted), 600 cases in `sotsb/program-v1.30/shop.json` (60 of a
class Buy does not know: the list only), all matched by `SotsbShopProgramTests`. From the shop's menu: View, Take,
Pool and Share are the routines compared at the loot and the vault; Appraise read s161 (above).

## 5. The temple (`tpov_006c`): free

The loop `:0c89` (DS:67E7 := 1, the pool cleared, menu "Heal View Take Pool Share Appraise Exit" / "Heal View Pool
Appraise Exit", the exit question about money left) is Curse's in shape. The heal list `:09c5` differs: the window
`root:1d5f` (no rule under the title), **ten rows** (`tpov_016b:18f5(list, 10)`, filled from DS:0123 + 41·k, k = 1..10;
the eleventh string, Exit, is never put on the list and the routine's row-10 branch is dead; corrected s156 against
DOSBox-X, read s155 as eleven), the title "NAME, how can we help you?" at (1, 1), the list (2, 4)–(38, 15) with the
words "Heal Exit"; H or Return runs the lit row, Exit or Escape leaves. **The temple
charges nothing**: no price, no pay question, no "cure anyway" question. The entries (each ends with the member's
message `tpov_0151:173f(1, row 0, text)`):
- Blindness `:0016`: effect 0x21 removed (no lock): "can see!", else "is not blind" (row 10).
- Disease `:00a3`: with any of DS:1B3E–1B41 (0x1F, 0x22, 0x2B, 0x2C), all four removed under the lock DS:87DC and the
  ability recalculation `tpov_0145:16c0(0)`: "is cured" (DS:0142), else "is not Diseased".
- The wounds `:0201(1..4)`: status 6 "must be raised from dead", 7 "can only be healed by a stonemason", 8 "is not
  here" (no heal); full HP "has no need of healing" (no roll, no heal); 1d8, 2d8 + 1, 3d8 + 3 (`tpov_0145:11c6`,
  count draws of Random(sides) + 1); **Heal** (4): amount max HP − HP − 1d4, then 0x21, 0x44 and the four diseases
  removed (no lock; "is cured" first when any went, and below full HP the line becomes "is fully healed"), the ability
  recalculations 1 and 2. Then the heal `tpov_0145:21bf` with flag 0 (section 1), then "is healed" or the line above.
- Poison `:0732`: with 0x37: HP 0 becomes 1, 0x37, 0x16, 0x0F removed under the lock, in play 1, status 0: "is no
  longer poisoned"; else "is not poisoned".
- Raise Dead `:04c7`: Curse's fixed Raise Dead in shape (`CotabVenues`): only status 6; race 1 (elf) "cannot be
  raised"; else 0x37 removed under the lock, HP 1, status 0, in play 1, current Constitution − 1 when above 0; with
  Constitution above 13 the max HP above the rolled HP is divided by the level sum (classes 2–4 (Con − 14) × level,
  the others level or 2 × level; the loop reads **eight** bytes 0x111–0x118, the eighth the first old level) and taken
  off max HP unless Con > 16 with the class-2 level ≤ 0 and not above 0xEF; the stat recalculation. "is ressurected".
  Read again s171 (sotsb13): the port is the program's (oracle `SotsbTempleProgramTests`, `AsProgram`). The rule is
  PoR's and Curse's and matches no rule of the game: fixed as Curse's (s171, original-bugs.md), max HP loses what the
  point gave by SotSB's own Constitution rule (`tpov_0145:16c0`, class table DS:4CA9).
- Remove Curse `:0846`: a cursed item (+0x36) or effect 0x24: Remove Curse's routine `tpov_0113:376b` (= Curse's
  `tpov_00c2:3605` on SotSB's offsets) with DS:8C67 = the member: the lifted-curse line; else "is
  not cursed". (The item walk's test is `next ≠ nil or (seg ≠ 0 and not found)`: it walks the whole list; harmless.)
- Stone to flesh `:092b`: status 7 → status 0, in play 1, HP 1: "is turned to flesh"; else "is not petrified".

Engine: `SotsbTemple` (Core, `ISotsbTempleCalls`), `VenueScreens.SotsbHealList`; texts by catalogue key
(`Msg.Sotsb*`, SotSB's own: its wording differs from Curse's). Checked under emulation:
`tools/scripts/sotsb_temple_oracle.py` (each entry called directly; the effect search scripted, removals,
recalculations, Remove Curse and messages trapped and logged; dice and heal run), 1,000 cases in
`sotsb/program-v1.30/temple.json`, all matched by `SotsbTempleProgramTests` (and the disease table pinned). In the
Client (s157): the ability recalculations run `SotsbAbilities` (`tpov_0145:16c0`, matched under the AI oracle's
"ability" kind) with the class table DS:4CA9; Remove Curse's item-kind branch runs the item-effect routine and the six
recalculations as the fight's port; its own message is the temple's line.

## 6. The vault (`tpov_0066:0060`, new in SotSB)

COMBAT with no monsters and no duel and **$4CFC = 1** (globals 0x3F8) clears it and runs the vault before the shop's
and temple's tests. DS:67E7 := 8, the interface redraw, the party list; then, when the save folder is usable
(`tpov_00f8:04f3`, a drive / folder test: machine), the treasure list is cleared and **`vault.dat`** in the save folder
(DS:7422 + CS:0000) is read: the pool's seven dwords (0x1C bytes) into DS:87AC, then 0x43 records onto the treasure
list, a bundle (+0x2E = 0x49) followed by its +0x39 pieces chained at +0x3F; no file: the pool cleared. The menu (no
prompt): "View", " Take" while the pool has money or the list items, " Pool Exit"; V View, T the loot's Take
`tpov_0072:0dee`, P the member's money to the pool `tpov_013c:0581`, E leaves; Up / Down pick the member. On the way
out the room test (0x1C + 0x43 per top-level item, bundles' pieces not counted; "Can't save.  No room on this disk." /
"Please insert another disk.": machine, not copied), then the file written whole (pool, every record) and the list
freed; the pool stays in DS:87AC (read s161: its writers, found by the address 0x87AC and the indexed forms, are
the vault's load, CLRMON `tpov_0050:1314` (ECL 0x1C, OVR 0x1F1F: cleared with the treasure list), TREASURE
`:1e3d` (the seven dwords set), the shop `tpov_0079:0804` and the temple `tpov_006c:0c89` (cleared on entry), the
after-combat summary `tpov_0072:0a7a` (cleared after a flight), the money moves (Pool, Share, Take, Sell, Appraise)
and the fight's coins `tpov_0072:00c4` (added). The loot is reached only through COMBAT (`tpov_0072:17b8` from
`tpov_0050:1a60`), and a scan of the 258 COMBATs in `ECL1`–`ECL3.DAX` (straight-line paths back, through GOSUB
bodies and GOTO labels) finds a CLRMON or a TREASURE before each (the
vault's own script, ECL1 block 16 `8D74`, runs CLRMON before its COMBAT), so no later loot shows the vault's money
again: not a bug in play. The Client keeps the same state (the pool is `EncounterState.Money`, cleared by CLRMON):
`EncounterHostTests.The_vaults_pool_stays_until_clrmon`). In the program the vault is shared by every
save in the folder, so a reload loses or doubles what was moved since the save. **Ours belongs to the save** (s235,
`sotsb.vault`, `PorGame.SotsbVaultFile`; docs/saves-qol.md). Putting items in: View's Drop in mode 8 moves the item onto the treasure list (survey section 11c);
the Client's View in the vault does the same since s157 (`CharacterView`, Deposit, "will be left in the vault";
`SotsbTownScreenTests`), so items are stored too (the old marker was stale, G9 s160). Engine: `EncounterHost` (`SotsbVaultCell`, `ICombatRunner.SotsbVault`),
`GoldBox.Data.Module.Sotsb.SotsbVault` (the file), `ClientPlayer.SotsbVault`,
`VenueScreens.SotsbVault`; `SotsbVaultTests`.
**DOSBox-X s157 (lane A, save E on map 16, 7,10 N)**: the money deposit ran. Door text, the question, the menu
(View Pool Exit), View, P (the member's money into the pool: the menu then shows Take), T: the coin list "SELECT TYPE OF COIN
Select Exit" (rows from the pool; the words are 2D669-style: **Return takes the lit word**, lit by the shared cell: Exit
when Take (word 1) was the last choice, Select after a pick; S picks), "HOW MUCH GOLD  WILL YOU TAKE?" (two spaces: the
coin name has its own trailing space; `Msg.WillYouTake` = OVR 0x3474A " will you take? "), the amount, the list again,
E: all frames equal after the fixes; `VAULT.DAT` (28 bytes, pool[3] = 3 after 4 in and 1 out) is byte-identical to the
Client's `vault.dat`. After E the script's own menu "What do you wish to do? Deposit Withdraw Trade Exit" follows (the
Client runs the same script). Fixed: `MoneyScreens.Take(t, sotsb)` (Select / Exit, lit word, Return = lit word), the
question's text and the catalogue key. Test: `SotsbTownScreenTests.The_vault_take_lists_coins_with_select_and_exit`.
(s161: the lit word is the menu routine's shared cell DS:8A61, reset to 1 past the line's two words; money only
gives the menu's Take, word 2: Exit; from the "Take:" menu its Money, Select. The Client's vault had lit Exit on
both paths and the loot Select on both: corrected, `sotsb-g9-gate.md` Part B. s162: the "Take:" menu opens on the
same cell, so after the vault's / loot's Take (word 2) on Items, Return takes Items; the list then opens on the cell
`ListRequest.ActionFromCell`. DOSBox-X s162 against the Client, row 24 equal: save E's vault P, T (the list on Exit),
Return; save A's opening loot T ("Take:" on Items), M (Select), E (Items again), Return (the item list on Take).)

## 7. Not done (s157 state; G9 s160: the Fix, Cast and spell pages run since, refused only without a spell table)

- The training hall: ported s156 (lane W), section 8.
- Camp Fix `:2f86`: ported s157 (section 2). The icon editor: refused. Magic's Memorize / Scribe / Display run Curse's path only with a SotSB
  spell table (DS:449D); the camp has none without the program, so they are refused (Cast is lane U's, refused).
- DOSBox-X frames: compared s156 (section 9).
- Shared change: LOADMON's scaling on SotSB now reads the game's level word $4CF4 (`PorGame.SotsbDifficulty`), not the
  DIFFICULTY option; values above 4 scale as the program's formula does (`sotsb-difficulty.md`).
- The temple's ability recalculations `tpov_0145:16c0`: run since s157 (`SotsbAbilities`).

## 8. The training hall and Train (`tpov_00ef:4a8e`)

Read s156 (lane W). PROGRAM 0 is `tpov_0050:3596`: DS:67F6 = 0, the start menu `tpov_00ef:01a1` on the running game
(`sotsb-start-menu.md` section 2; Train and H are offered while $7EA8 is set), DS:67F6 = 1, then a redraw. The Client runs
its SotSB start menu flow there (`ClientPlayer.SotsbHall`, `PartyMenuFlow.SotsbHall.cs`); Begin goes back to the
running script, a Load in the hall then Begin enters the loaded game (Curse's rule, `HallBeginLoadedException`).

**Train** `tpov_00ef:4a8e` (GAME.OVR 0x2202A; `SotsbTraining`), not Curse's `tpov_00a7:4d07` (masked listing diff 248
of 901 lines equal): **no fee and no gold test**. DS:67F7 = 0 in the hall (Train), 1 in Create (no gate, page or
question). DS:8DBC is free training (the J toggle). The hall's byte is [DS:67CA] + 0x550 (the low byte of $7EA8).

1. The gate `tpov_0100:40c8` (hall only). Status 0x1A6 ≠ 0 and not free: "we only train conscious people"
   (`Hall.NotConscious`, root:5f9d colour 14; said in Create too).
2. Per class k = 0..6 with level L = 0x111 + k above 0 (signed): the held mask += DS:4C99[k]; the race limits (exact
   level tests by SotSB's race 0x6B, Str 0x11, Int 0x13: dwarf fighter 9 / 8 at Str 17 / 7 below, cleric above 7; elf
   fighter 7 / 6 / 5, magic-user 11 / Int 17 at 10 / below at 9, cleric above 6; gnome fighter 6 / 5 below Str 18,
   cleric above 6; half-elf cleric 5, fighter and ranger 8 / 7 / 6, magic-user 8 / 7 / 6 by Int; halfling fighter
   6 / 5 / 4) skip the class; else when the next level's XP (DS:5064 + 0xBB·k + 4·(L+1), a long) is reached (or free:
   then the XP is raised to it) and above 0, the class joins the raise mask and the **cap** is noted: one below the
   XP of level L+2 when that is reached.
3. In the hall a second pass takes, among the raised classes, the highest next-level XP read at the **last held
   class's** level (the loop's stale variable, as the program) and notes its cap too. Then (hall only) the XP is cut
   to the cap: XP beyond the level after next is lost, **before** the question, whatever the answer or a later
   refusal. The engine cuts it only when the character trains (on Yes; user, s156; `original-bugs.md`,
   `SotsbTraining.CutBeforeQuestion` true = the program's order, used by the oracle test).
4. Not free: no held class in the hall's mask → "We don't train that class here" (hall); no raised class in it →
   DS:8DBB = 1 and "Not Enough Experience" (hall; Create's loop ends on DS:8DBB).
5. The hall: the window cleared, the name at row 4, " will become:" at column name length + 4, then per class
   raised "    a level N CLASS" / "and a level N CLASS" (rows 5.., column 6, colour 10), "Do you wish to train? "
   (`tpov_016b:1885`, colour 13); not Y: nothing more; Y: "Congratulations...".
6. The level-up: 0x130 := 0; each held class counted, each raised +1; a pending drain (0xF0 ≠ 0) pays one step per
   class raised (0xF1 −= 0xF1 / 0xF0, 0xF0 − 1). The class recalculation `tpov_0164:0366`.
7. The hall: when the magic-user level 0x116 rose or the ranger 0x115 is above 8, the learn list
   `tpov_0100:3b5a(.., 4, 4)` until a spell is picked or the list is empty: the spell's byte 0x70 + id := 1. When
   `tpov_0164:0d6b` holds (a human's first class above 0xEF: a dual class's old classes active again), effect 0x69
   for an old ranger level 0x11C, effect 8 for an old paladin level 0x11B, each only when not carried
   (`tpov_0145:1235(0, 0xFF, 0, id)`).
8. Create: a magic-user of level 6, 7, 8 or 9 (0x116) gets fixed spells (record bytes 0x7C 0x7F 0x8E 0x73 0x92 0x9F
   0xA3 0xA6 / 0x7E 0x80 0x8D 0x93 0x9D 0xA0 0xC1 / 0x7A 0x79 0x90 0xA7 0xC5 / 0xA2 0xA4 0xC2 0xC8 0xCE).
9. When 0xEF < 0xEE (signed): the hit points `tpov_00ef:4840(count held, mask)`: per raised class below its name
   level DS:4CA9[k]: the better of two rolls of (level < 2 ? DS:09B0[k] : 1) dice of DS:09B7[k] sides
   (`tpov_0145:11c6`), and the dice × the Constitution bonus `:44fd` (DS:5052[Con]; fighter, paladin, ranger +1 at 17,
   +2 at 18, +3 at 19–20, +4 at 21–23, +5 at 24–25); at or above the name level the amount is **set** to 3 (fighter,
   paladin), 2 (cleric, ranger, thief) or 1 (magic-user), the druid none. Both divided by the classes held (bytes;
   at least 1); 0x131 and 0x70 grow, 0x1B5 keeps its distance below 0x70. No class held divides by 0
   (original-bugs.md; free training only).

**The learn list** `tpov_0113:0b3e` kind 4 (not Curse's): for spell levels L = 1..7 with a magic-user slot
(0x146 + L), DS:5851 + 11·L + j (j = 1..11, up to a 0) not known; `tpov_0113:05d3` puts each before the first spell of
a higher level (DS:449E + 16·id), a repeat counted, not listed twice (`SotsbTraining.Learnable`).

Oracle: `tools/scripts/sotsb_train_oracle.py` (hall and Create modes, the UI trapped, the class recalculation and
dice real; SotSB's RandSeed DS:599C) → `train.json`: 1200 runs (2 stop at the division) and 300 learn lists equal
(`SotsbTrainingTests`). The Client: `PartyMenuFlow.SotsbTrain` on Curse's hall screens with SotSB's `Hall.*` texts;
it reads the data segment: the game folder's program or a module's rebuilt one (`sotsb-start-menu.md` section 5; a module imported before s156 refuses Train). DOSBox-X frames
of the hall: compared s157 (save H = A with $7EA8 = 255; the start menu with Train and H, the gate, "We don't train that class here", the "will become" page and its question, the class list of H) equal after one fix: SotSB's question `tpov_016b:1885` leaves the shared highlight (lit Yes after the gate; Curse's sets No). Hit points differ only by the dice (seed). The Congratulations page and the learn list: compared s173 (save I of `tests/fixtures-private/sotsb/dosbox-v1.3/saves`:
B with $7EA8 = 255 and MORGAINE, magic-user 9, at 260,000 XP; Load, Train, Up to her, Select, Y; EGA, 10000 cycles)
equal after two fixes. "Congratulations..." (green, row 24) replaces the question **over the "will become" page**,
which stays (the Client had cleared it and shown the start menu behind the line). Then the learn list
`tpov_0100:3b5a(.., 4, 4)`: its first call draws the window `root:1ec1` (`root:1ee9(0x10, 0x26, 1, 1)`, then `root:1b26`) and clears it (one frame of
the empty frame in DOSBox-X, drawn and filled at once by the Client), with **no rule under the title** (the Client had
PoR's row-2 rule), the name at (1, 1) and "'S SPELLS " + kind 4's word **"to Choose"** (CS:3b32; the Client had the
fallback "TO PICK FROM"), the rows from the window's last row lit (Bestow Curse), "CHOOSE SPELL: Learn Next"; Next
pages by one (Next becomes Prev, Feeblemind lit), Learn takes the lit spell and the start menu comes back with the
new hit points (dice: 39 in DOSBox-X). Frames reduced to EGA cells and compared by script: the question, the
Congratulations page, both list pages equal; the menu after equal but the hit points. Client:
`PartyMenuFlow.SotsbHall.cs` (`Congratulated` keeps the page, `Learn` passes the word and `NoTitleRule`), test
`SotsbHallFlowTests.A_magic_users_level_up_keeps_the_page_and_titles_the_learn_list`. The Amiga hall shares the
Client code; its frames were not taken.


## 9. DOSBox-X frame checks (s156)

DOSBox-X EGA, 3000 cycles, beside the Client on Xvfb, frames reduced to 320 × 200 EGA indices and compared cell by cell
(script). Saves: the shipped A, then B (made in DOSBox-X after the opening) and jump saves on map 16 written with
`tools/scripts/sotsb_test_save.py` from B (C 14,5 S: the shop's door at 14,6; D 10,10 N: the temple at 10,9; E 7,10 N:
the vault at 7,9; F 15,9 S: Marcus's trap at 15,10, a fight). Map 16's event bytes: 1 the shop (`L86B7`), 4 the temple,
6 the vault, 15 the trap; 9–14 the signs. Recipe (DOSBox-X): BLADES.CFG sound `P` (speaker; `S` silent), space until
the title menu, Return (Play), Down Down Return (Load) and the slot's letter, five Downs and Return (Begin), any word
and Return for the journal question; at the command line `m` (Move) before the arrows; in a list `KP_Down` (the grey
Down did not move the temple's list). Client: `client_xvfb.sh start :N --game DIR --unplayable --save C` with the
save files copied into DIR.

Equal after the fixes below: the opening's pages and the after-combat treasure page (Take, the item list), the loot's
exit question; the camp line, Save's slot question and "Quit to DOS", Rest's line, Alter and its Level / Speed
lines; the shop's door, its menu and Buy's list; the temple's door, menu and heal list; the vault's door, question and
menu.

Fixed (Client drawing, small):
- The camp's and loot's PICs 0x3B / 0x3C come from **PIC4** whatever the disk: the loader `tpov_0178:00ec` names
  `PIC4` for ids 6, 0x3B, 0x3C, 0x42, 0x45, 0x47, 0x59 and `PIC5` for 1, 0x11, 0x1B, 0x4D (CS:00D5 / CS:00D7), else
  the disk byte; `SPRIT` is always 1 (`SotsbPictures.PicDisk`).
- Item names: SotSB's routine `tpov_0151:0438` (`ItemNames.ComposeSotsb`): "30 ARROWS +1" (PoR's gave "30 ARROW +1S").
- The camp from the command line opens on Save: the area loop `tpov_0050:3db9` keeps DS:8A61, sets it to 1 around
  the camp and puts it back (`ClientPlayer.SotsbEncampCell`); View's way out leaves the text window empty (mode 2's
  layout `root:1c69` clears the interior).
- The shop's and the temple's menus (mode 1) and the vault's (mode 8) keep the loaded PIC and the position line.
- The temple's heal list: ten rows, no rule under the title (section 5).

Findings (not drawing; for the main thread):
- **Y1** The after-combat summary `tpov_0072:09d7` is not Curse's: row 3 only while DS:59C0 or DS:A4BA is set
  (59C0 = Curse's DS:4804, set by `tpov_0072:0000` / `:12b1`, cleared by `:17b8`; A4BA = PoR's duel flag, only ever
  cleared in SotSB by its direct writes (Ghidra xrefs: `tpov_00a1:057f`, `:0936`, `tpov_0050:1d07`): no duel CALL;
  read s157)
  (CS:0994 when DS:59C1 = 0, else CS:0980 and the treasure list freed, DS:87AC cleared); the share line on row 5; row 7
  only while globals +0x3EA = 0; then `tpov_013c:105c(&DS:59C3, &DS:59C2)` and on row 10 DS:0310 + "treasure!" with
  CS:09D3 between when both are 0. DOSBox-X after the opening: row 3 empty, "THE PARTY HAS FOUND TREASURE!" on row 10;
  the Client draws Curse's "THERE IS TREASURE." on row 3 (`VenueScreens.Summary`).
- **Y2** The character page (View from the camp, the loot, the vault; `tpov_0100:0041` with the frame `root:1e40`:
  dividers 8, 16, 20 and column 19 rows 9–19): ported s156 (`SotsbSheet`), **under the oracle s157**
  (`tools/scripts/sotsb_sheet_oracle.py` → `sheet.json`, `SotsbSheetProgramTests`, 600 made-up records: dual-class
  humans with the former class below / at / above the current level, multi-class levels, hit points below / at / above
  the maximum, Strength 18 with 0x1C = 0..100, the `*` marks, AC 0x1AB over the whole byte (negative AC above 60), the
  damage bonus ±, coins, the readied rows named by `tpov_0151:0438` on made-up items with and without Detect Magic;
  every text, column, row and colour equal). Found and fixed: **the levels of a character that is not dual-class add
  the former level** (`tpov_0100:03b5`: the low byte of 0x111 + k plus 0x118 + k, a signed byte; 0 for any real
  multi-class); the experience grouping `tpov_0151:0f32` reads a signed longint and keeps three groups (from
  1,000,000,000 on: original bug, fixed, `original-bugs.md`). Not pinned: table bytes out of range (status above 8,
  race above 7, class above 16, item words above 123: the program prints whatever lies past the table, the Client
  "?"); Modify's cursor colour 13 (`tpov_0100:0ae2` with its first argument 1). The frame itself: `SotsbFrameTests`.
- **Y3** After the loot's "No" (go back to the treasure?) and the opening's last pages, the Client shows the 3D view
  with no command line and takes no key; DOSBox-X shows the command line (the opening run from save A). Seen on a build
  that already set the loot's PIC loaded (`ClientPlayer.Loot`); it reproduces with that line taken out (checked s156).
- **Y7** Five item-name calls still use PoR's rule on SotSB (fight screens, lane X's files): `CombatPlayer.cs` (two,
  the weapon words), `CombatItemScreens.cs` (two), `CombatScreen.cs` (the panel's weapon). Pass
  `sotsb: Resources.SotsbItemNames` as the trade and party pages do.
