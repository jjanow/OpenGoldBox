# Secret of the Silver Blades v1.30: spells

The spell unit `tpov_0113` of SotSB's GAME.OVR, its casting level `tpov_0151:2e86`, the memorised-spell removal
`tpov_0151:149f`, the camp's slot count `tpov_00e1:0744` / `:0ac3`, read in the `sotsb13` Ghidra project and run under
unicorn by `tools/scripts/sotsb_cast_oracle.py` (private fixture `tests/fixtures-private/sotsb/program-v1.30/spells.json`,
1520 cases; `SotsbSpellProgramTests`). Curse's spells (`cotab-spells.md`) are the model; this file says where SotSB
differs. Read s156 (lane V).

Core: `FightSpells.Sotsb.cs` (castable test, casting level, range, duration, the routine table, the effect-0x44
refusal), `SotsbSpellLists.cs` (the lists), `CampCast` (the cast outside a fight, SotSB's target modes),
`CampSpells` (SotSB's slots and scroll lists), `EffectHandlers.AddEffectWithMessage` (SotSB's effect add). SotSB's
`FightSpells` run with `Cotab = true` and `Effects.Sotsb = true`.

## 1. The spell table

DS:449D + 16·id, ids 1..117 (0x75: the slot routine and the lists loop to it). PoR's 16 fields (`SpellInfo`); `goldbox-import
sotsb` writes them to `rules/spells.json` (profile `sotsb-1.3`, `DsOffset` 0x449D), confirmed byte for byte against the
program (`The_spell_and_routine_tables_are_the_programs`). Names DS:348B + 35·id (string[34]). The casting class (+0) is
SotSB's own: **0 cleric, 1 druid, 3 magic-user, 4 item power** (no 2; Curse's 2 is magic-user and 3 item). The target
mode (+7): 0 combat only, 1 the caster, 2 one member, **3 the whole party** (Curse / PoR 4), 4 and others not picked
outside a fight. Ids 101..109 are item powers of level 0 with an empty routine.

## 2. Castable test `tpov_0113:0000`(creature, id, scroll)

The id AND 0x7F; abilities unsigned (Wisdom +0x15, Intelligence +0x13), levels signed; f = `tpov_0164:0d6b`
(`EclMemory.SotsbSecondClassActive`).
- 0: Wisdom > 8 and (cleric +0x111 > 0, or f and old cleric +0x118 > 0, or paladin +0x114 > 8, or f and +0x11B > 8).
- 1: Wisdom > 8 and (ranger +0x115 > 6, or f and +0x11C > 6).
- 3: Intelligence > 8, then yes when (magic-user +0x116 > 0 or f and +0x11D > 0) and not (race +0x6B = 6, a readied
  body armour pointer +0x16D, in a fight DS:67E7 = 5); yes when ranger > 8 (or f and the old one); **from a scroll** (the
  third argument, 1 only from the scroll list `:08dd`) also yes when thief +0x117 > 10 (or f and +0x11E > 10).
- 4 and others: no. An id 118..127 reads past the table (never listed).

The survey's "in a fight" reading of the third argument (section 11d) was wrong: it is the scroll flag.

## 3. Casting level `tpov_0151:2e86`, range `:0ee1`, duration `:0f97`

Level, on DS:7D38: cleric 0, magic-user 0 and ranger < 8 → 6; else 0 → max(cleric + old·f, paladin + old·f) (**no − 8**,
Curse has one), 1 → ranger + old·f − 7 (below 1: 0), 3 → max(magic-user + old·f, ranger + old·f − 8), 4 → 12; another
class leaves the local unset (no id has one). DS:8D99 (an item casts; `FightSpells.UsingItem`, which now also sets
`EffectHandlers.SotsbCell8D99`) and class ≠ 4 → 6.

Range: fixed + per level × level **÷ 4** (signed word division; Curse none); with an item per level ÷ 4 × 6 + fixed;
0 with an area → 1; 255 → 1. Duration: 0x1A 3780; 0x28 1d6 × 10; 0x39 / 0x3D 5d4; 0x3B 1d4 × 10 + 40; else fixed + per
level × level (Curse's 0x3F and 0x43 cases are gone). Dice `tpov_0145:11c6`(sides, count). Confirmed: 300 cases.

## 4. The lists `tpov_0113:0b3e`(mode), row builder `:05d3`

Curse's `:0a74` with SotSB's sizes: mode 0 the **75** slots +0x1E..+0x68 (byte 1..0x7F, castable with scroll 0), 5
those above 0x7F, 1 the book +0x70 + id (ids 1..117), **4 (training's) per spell level 1..7 whose mage slot byte
+0x146 + level ≠ 0, the ids of the learn table DS:5851 + 11·level + k (k 1..11 up to a 0) not in the book, no castable
test** (Curse uses a "to choose" slot byte per class); ids DS:60E9 and counts DS:5D00, 126 each. Headings: the same
walk as Curse's, the text the ordinal DS:09E1 + 4·level and the word DS:09DA (level 0 blank). Scroll modes (read s157, `SotsbScrolls`): the readable test
`:6440`(item) is type 0x27, 0x28 or 0x49 (a nil item no). `:08dd`(p) reads one record DS:8A8A: it identifies itself
(+0x35 AND 0xF8) when the reader DS:7D38 carries effect 0x10 (`tpov_0151:28c8`), or when the item table's class byte
DS:7524 + 16·type is 12 and the reader has a cleric level +0x111 ≥ 1 or an old one +0x118 above +0xEF (signed); still
hidden (+0x35 AND 7) it adds nothing; else the bytes +0x3C..+0x3E in order (p = 1: above 0x80; p = 0: not 0), each
through the castable test `:0000`(c, byte, 1) (the byte unmasked; `:0000` masks it): the first that fails ends the
record; each row goes through the row builder `:03ff`(byte) and the record's pointer into DS:64D2 + 4·DS:64D6
(DS:64D6 + 1). `:03ff` appends to the node list DS:5CFC: a heading (ordinal DS:09E1 + 4·level and the word DS:09DA,
+0x29 = 1) when the byte's level differs from the last row's (DS:60E9 + rows − 1; the first row from level 0), then the
row, CS:03FC (byte below 0x80) or CS:03F9 (" *") + the name DS:348B + 35·(byte AND 0x7F), the id AND 0x7F into DS:60E9
+ rows: no merging, no counts, no sorting, and `:0b3e` skips its own heading pass for these modes. Mode 2: `:08dd`(0) on
DS:8A8A as the caller set it (no readable test; DS:64D6 not reset). Mode 7 `:09f5`(0): the 1001 row pointers and DS:64D6
cleared, then `:08dd` on each record chained at DS:8A8A + 0x3F (the bundle's pieces; the bundle itself not read). Modes
3 / 6 `:0a62`(0 / 1): the same clearing, then each item of DS:7D38 (+0x161, along +0x2A) that `:6440` passes: a bundle
(type 0x49) reads its pieces (chain +0x3F; the pieces get no readable test), another item itself. The item use
`tpov_0100:27b6` opens mode 7 for a bundle and 2 for another scroll; the camp's scroll lists (`CampSpells.ListKind`
OnScrolls / ToScribe) are 3 and 6. Bytes 0x80 and 118..127 would read the spell table's entry 0 / the bytes past it (no scroll holds them; not
compared). The spend `:647f`(c, item, spell) after a scroll is read: a bundle's pieces in order until one holds the
spell (byte AND 0x7F; the last such byte of the piece): byte := 0, the piece's +0x2F − 1, below 100 the piece leaves
the chain and the bundle's count +0x39 − 1; at a count of 1 the bundle becomes a copy of its first piece (`Move` 0x43
bytes, +0x3F := nil, its list link +0x2A kept; a count out of step with the chain would copy from nil, not
modelled: a damaged record only). Another scroll: the last byte holding the spell := 0, +0x2F − 1, below 100 the item leaves the list
(`tpov_0151:151b`). Confirmed under `tools/scripts/sotsb_scroll_oracle.py` (`SotsbSpellProgramTests.Scrolls`): 200
readable cases, 800 list cases (modes 2, 7, 3, 6: ids, stars, headings, the row records DS:64D2, the items after), 400
spends. The camp's scribing on a bundle's pieces (s157, `CampSpells.ScrollRecords`): the
preparation time `tpov_00e1:0023` reads a bundle's whole +0x3F chain (a memorised level 0 counts 1, a scroll's level 0
counts 0; hours to +0x69), Scribe's mark `:10a7` and the finish `tpov_010c:095e` its count +0x39 pieces (the bundle's
own bytes never); the mark's second pass reads every item, readable or not, as PoR's; the finish spends through
`:647f` and walks on along the pieces as they were linked. Confirmed under `tools/scripts/sotsb_scribe_oracle.py`
(`SotsbSpellProgramTests.Scribe`): 200 preparation, 300 finish, 300 mark cases. The scroll-byte
reset at the camp's entry and exit walks a bundle's pieces too (`tpov_00e1:060c` / `:0700`, `CampSpells.ResetScribe`,
the oracle's "reset" cases; the old marker was stale, G9 s160). Confirmed (modes 0, 1, 4, 5): 240 cases.

**On screen (s158, DOSBox-X against the Client).** Rig: `sotsb_dosbox_game.py` copy (EGA, 10000 cycles) with the
fixture saves (`tests/fixtures-private/sotsb/dosbox-v1.3/README.md`), test saves from B by `sotsb_test_save.py SAVE B
LETTER --script 16 --disk 1` plus `--item` / `--set` (slots stop at J): **I** = `--item 6=scroll:0x27:18,17,11
--item 6=bundle:0x27:11,0,0/19,0,0 --item 6=scroll:0x27:12,0,0:4 --item 2=scroll:0x27:11,0,0 --item
3=scroll:0x27:11,0,0 --item 5=scroll:0x28:3,0,0:4 --set 2=0x115:9`; **J** = `--item 6=scroll:0x27:81,84,86 --item
6=scroll:0x27:11,0,0` (a second run: `--item 4=scroll:0x27:11,0,0`); **H** = `--item 4=scroll:0x27:11,15,20 --set
4=0x117:11`. (Ids: 11 Detect Magic, 12 Enlarge, 17 Protection From Good, 18 Read Magic, 19 Shield, 81 Charm Monsters,
84 Fear, 86 Fumble; the module's name list is `spellNames[id − 1]`.) Boot keys as the README's (4 s apart; Down × n in
the command bar picks member n + 1), then V, I. Client: `client_xvfb.sh start :N --module IMPORT --save SAVGAMx.DAT
--seed 1 --sound off`, End × n, V, I. Keys went to both; `sotsb_frame_cells.py grab` on both displays and
`sotsb_frame_cells.py seq` (frames reduced to EGA indices; 0 = equal). Matched (0 pixels, final frames): the Items
page; Use on an unreadied scroll ("must be readied", USE stays lit); Ready; Use → mode 2 list ("Spells on Scroll",
headings "1st Level", the last row lit, EXIT lit); a combat-only spell's two lines and "Use it?" (No lit), Yes spends
the spell ("Mage Scroll 2 Spells"); the bundle's mode 7 list ("Spells in Bundle"), Protection From Good's member pick
and "is Protected"; Read Magic's "is Affected" over the list; then the hidden scroll identified in its list (effect
0x10); the camp's Scribe list (mode 3: bundle pieces, no sorting, a heading per level change), the refusal "You already
know that spell" (row 24 green over the list, the list back), marks ("*"), the pending list (mode 6) and "Scribe these
spells?" (Yes lit), the Magic menu again on Scribe; a thief 8's empty list (Use does nothing), a ranger 9's mage scroll that
cannot be readied (mask: magic-user, thief). A thief 11 read the scroll twice in both (the 1d100 < 76): the "oops!" line
was not seen on screen (display only: the roll and the line are ported, `CombatPlayer` / `CampCast.UseItemSotsb`; G9 s160). Partial frames of a redraw (one 40 ms grab) are machine timing, not compared.
Fixed in the Client by this check: View's Items used the Client's own list for SotSB (now the program's page, no rule
under the title, root:1ec1); the Items menu and the camp Magic menu set the shared cell DS:8A61 back to their word after
each command (`tpov_0100:136a`, `tpov_00e1:1757`); the spell lists' headings (ordinal + word), frame (root:1ec1; the
third argument 2's root:1d8e: the same frame plus the divider on row 16, root:1a90(0x10); only Memorize's book list
`tpov_00e1:0e3d` :0f38 passes 2, drawn while its kept row is −1, so Memorize has no row-2 rule either and the row-16
divider over its slot box: read s173, `SpellLists.NoTitleRule`) and menu start (the shared cell); the combat-only
question's colours; the row and effect messages outside a fight (`tpov_0151:16e3` / `:173f`: no frame, the box
blanked, hold root:5ff7 = Curse's); Scribe's refusals (Curse's); the camp question's words (DS:0666 "Scribe" / DS:065C
"memorize" + DS:03C8 " these spells?", `tpov_016b:1885`(1, …): Yes lit, no space before the words); the spell
routines' texts: each routine `tpov_0113:xxxx` pushes "is " (DS:1B4D) or "gains " (DS:204D) and an effect word of
the DS table (`SotsbEffectTexts.BySpell`, 36 routines with one such pair; those with several lines or a bare "is "
keep Curse's keys: text only, G9 s160). The holds (machine time, rule s126 (b), G9 s160): DOSBox-X showed the row message and the effect line about
0.15 s where root:5ff7 at the save's speed 4 ($4BFC) gives 0.4 s (the Client's); the Loader `tpov_00f8:2813` sets DS:67D6 := $4BFC's low byte (`sotsb-save.md` section 1), so a Load
restores the speed and the Client's 0.4 s is the program's; DOSBox-X's shorter hold is its Delay calibration. Seen, not this item: after a Load the Client's command bar has no MOVE word and the
party walks at once (DOSBox-X: "MOVE AREA CAST …", M for walking).

API for the camp and training (lane T): `SotsbSpellLists.Build(mode, c, table, canCast, learn)`, `CastList(c, table,
inFight)`; `CampSpells.SotsbCastable` / `SotsbLearn`; the castable test `FightSpells.SotsbCanCast(class, c, scroll,
inFight)`.

## 5. The cast `tpov_0113:1403`(spell, ai, announce, var done)

Curse's `:12e1` with these differences: no miscast; instead, after the combat-only refusal, a caster carrying **effect
0x44** with no item in use casts nothing: no message, no pick, nothing lost (`CampCast.Outcome.CannotCast`;
`FightSpells.CastNow` the same in a fight). Spell 0x1F's item refusal has its own second line. The pick, DS:8A8E entry 0
`:1253` outside a fight: DS:8D87 (remembered) defaults to the caster, list DS:8C66 / DS:8C67 + 4·k = the caster, done 1;
mode 1 so; 2 the member pick `tpov_0151:36a2` from DS:8D87 after the redraw `tpov_0151:3031` (given up: list empty,
DS:8C67 nil, done 0); 3 the party list DS:7D3C along +0x19D (its first entry over the caster's); others (0, 4..) done 0,
the list left as the caster. Confirmed directly (`sotsb_scroll_oracle.py` pick kind, every id 1..117 six times: done,
DS:8D87, the list; `CampCast.PickFor`), and through the casts below. Picked: in a fight the facing, flight and sound (0x2F and 0x33 their own), then every 0x19
leaves the caster (`tpov_0145:13b1`), the copy removed (`tpov_0151:149f`, 75 slots) unless an item casts, DS:87D8 =
spell, the routine, DS:87D8 = DS:87DD = 0. Not picked in a fight: ai 0 asks to lose the spell, else it is lost.

The effect add `tpov_0145:20c8`(text, saved, save, ?, level, duration, id, target): DS:87D3 = id, class 9 (magic
resistance first), unaffected as Curse's; **an existing record of the id is kept and nothing is added: its minutes
become the new duration when they are not 0 and below it** (Curse removes it and adds anew). The resolution `:1046` is
Curse's `:0f7f` with a message text argument; for a touch spell (range 255) it recalculates `tpov_0151:2141`, runs class
0x0B and rolls SotSB's attack `tpov_0145:103a` (since ported: `FightSpells.SotsbTouch`; s157 sweep).

Confirmed outside a fight, routines for real: the cast cases of every camp spell (target ≠ 0) × 10 plus combat-only
ones, items, 0x44, member picks given up (`Cast_outside_a_fight_matches_tpov_0113_1403`; not-modelled spells counted,
not compared).

## 6. The routine table DS:8A8E + 4·id (`:67a1`)

`FightSpells.SotsbRoutines` (tpov_0113 offsets, oracle-checked). Routines compared with Curse's for the same id
instruction by instruction (operands, message strings, frame size and the epilogue's `mov sp,bp` aside): 35 match. Of
those Core runs Curse's port (`SotsbAsCotab`) where the cast oracle agrees: 1F14 Bless, 1F47 Curse, 1F7E / 3FEF / 4536 the
cures, 1FBC, 1FF2, 202B, 2064, 2389 Friends, 243B, 2667, 26A0, 28A4, 28E9, 2916, 2974, 31C5, 323B, 324C, 3881, 38AE, 3B00,
3EC7, 3FA2, 4111, 4290, 4579, 462C, 4805, 4831, 4EB0, 4EE6, 57E8; 1F0D is empty. 4BC9 (Fire Shield, its letter menu) matches
and is mapped s173: its menus' texts are Curse's keys at SotSB's offsets (CS:4B93 / 4BA0 / 4BB4 / 4BC2), its resolution text DS:1B4D + CS:4BA9 (`EffectMsg.SotsbProtectedWord`, `SotsbEffectTexts.BySpell[85]`).

## 7. Open (s155; closed s156: section 11–14; every id 1..117 modelled, `SotsbSpellProgramTests.PinnedModelled`)

The routines that differ from Curse's or have no Curse twin (10, 12, 13, 15, 21, 23, 26–28, 34–36, 38, 41–43, 46, 47, 49,
51, 56, 59, 60, 62–65, 67, 68, 70, 73, 75, 76, 78, 81–86, 89–96, 98–100, 110–117: Heal / Barkskin `:304e`, Raise Dead
`:4669`, Neutralize Poison `:42df`, Remove Curse `:376b`, Delayed Blast Fireball `:5d90` with the third cloud list
DS:8D8D and its blast handler `tpov_00a4:30b1`, …); the touch spells' attack roll `tpov_0145:103a`; the scroll lists'
(the scroll lists and the pick outside a fight: done s157, section 4 / section 5). The Client refuses each such spell by name ("NOT IN THIS
BUILD YET"), as Curse's.

## 8. Round 2 (s156, lane V)

Routine oracle kind `routine` (each DS:8A8E routine called alone outside a fight, 12 cases per id, DS restored per
case, the whole memory after an unfinished one). Ported (`FightSpells.SotsbRoutines.cs`): the hold loop `:1cc8` (race
0 / 7 saves Hold Person; a saved target gets nothing), Cure Disease `:2fbd` (0x1F, 0x22, 0x2B, 0x2C, then Strength
recalculated), Heal / Barkskin `:304e` (leaves the target 1d4 short of full), Remove Curse `:376b`, Neutralize Poison
`:42df`, Raise Dead `:4669`; Curse's twins for 260a, 3202, 36f6, 414a, 4254, 56c1, 5852, 58ad. SotSB no longer runs
Curse's handler table (`CallHandlerOnce`). Modelled ids pinned in `SotsbSpellProgramTests.PinnedModelled`.

## 9. Round 3 (s156, lane V2): the touch roll, the own camp routines

**Touch roll.** The resolution `:1046`, for a spell whose range byte (DS:87D8) is 255, after the save: the target's
stat recalculation `tpov_0151:2141`, its class 0x0B effects, then `tpov_0145:103a`(target AC +0x1AB, target,
DS:7D38): every 0x19 leaves the caster (`:13b1`); DS:87DF = 1d20, 1 or less a miss, 20 → 100; the caster's class 10
and the target's class 0x10 effects; the side modifier [DS:67CA] + 0x6E2 for a caster of side +0x1A8 = 0, else
+0x6E0 (signed byte; $7F71 / $7F70); the display `tpov_019a:0939`; a hit when the roll is not negative and AC ≤ roll +
caster +0x1AA + modifier (Curse's `tpov_00e3:1245`, the same as `Fight.AttackRollCotab`). A miss: damage 0 and saved
for this and every later target. Core: `FightSpells.SotsbTouch` (in and out of a fight; the modifier from the fight's
memory or `SotsbMemory`). The touch twins 4, 38, 40, 44, 72, 80 are modelled; 20 (`:2475`) has no twin: its own routine, ported (`SotsbRoutines`) and oracle-clean (G9 s160).

**Own routines** (`FightSpells.SotsbRoutines.cs`): 26 `:26d9` (with 0x37: HP 0 → 1, status 0, in play 1, the
resolution strength 255 removal on, 0x0F for 10 minutes; no animated test, no handler 0x4E); 35 Strength `:2e2c`
(Curse's with SotSB's offsets: the level at the change +0xEF, current Strength +0x11 / exceptional +0x1C; above 18
only a fighter or ranger gets exceptional, no paladin; no class: unset gain, original bug fixed as Curse's: 1d8);
the raise test `tpov_0145:1514` = Curse's `tpov_00e3:1728`; 59 `:402f` (Curse's `:3fb7` with effect 0x71); 63 `:41c8`
(the caster's word +0x6E − (1d4 + 1), unsigned below 18 → 18); 98 `:5815` (count ≠ 0: heal 1d8, `21bf`(0), the healed
line `tpov_0151:2a75`); 113 `:5ad5` (status 7: status 0, in play 1, HP 1; in a fight its body entry DS:868E + 7·k,
count DS:86CD, puts its terrain back and leaves the list, the creature placed again `tpov_018b:10fa` moving; in mode
DS:67E7 = 2 a yes/no whose 'y' shows "Unaffected"; then the plain resolution). 113's fight branch is read and ported, not
oracle-checked (no fight cases made; G9 s160).

Oracle: routine cases get an area block at DS:67CA (+0x6E0 / +0x6E2 / +0x6E4 = the case's `mods`, $7F70..$7F72),
the display `tpov_019a:0939` trapped, item types below 0x80 (a type past the item table DS:7524 reads the program's
variables). The test runs `tpov_0151:2141` (`SotsbRecalc` on the rules segment) as the target's recalculation.

## 10. Round 3 (s156, lane V2): the fight cases, Delayed Blast Fireball, the cloud spells

**Oracle kind `fight`** (`sotsb_cast_oracle.py`, ids 23, 34, 47, 49, 51, 60, 64, 79, 81, 83, 91, 94, 115; 12 cases each,
all finish): DS:67E7 = 5, creature k in slot k + 1 (slot table DS:7EDF + 4·k = x, y, 0, size 1; count DS:7EE2; pointers
DS:8571 + 4·k; grid DS:8093), the arena [DS:86CE] + 7 (50 × 25) of the case's terrain, no bodies (DS:868E + 7·k, count
DS:86CD) or clouds (DS:8D91 / 8D95 / 8D8D), the aim DS:8D8B / 8D8C = the first target's square, at most 4 targets. The
display trapped: the redraw `tpov_018b:0959`, the delay `tpov_0151:1a11`, the view `tpov_018b:04f2`, the effect message
with flash `tpov_0151:270f`, the missile `tpov_0151:1a5e`, the body placement's drawing (root `35a3`, `3cc4`, `ba2e`);
the number entry `tpov_013c:02cc` answered from the case (`numbers`). `tpov_018b:0c28` is the creature's slot (used
by `0bb0` / `0bd8`, the square), not drawing. Out: records, effects, RandSeed, the arena cells changed, the three cloud
lists, the bodies. Test `SotsbSpellProgramTests.Routines_in_a_fight_match_the_programs` (the fight bound as
`FightKit` / `FightPlacement` do: `map.State`, `LeaveMap`).

**Delayed Blast Fireball** `:5d90` (`FightSpells.SotsbDelayedBlast`): DS:87DD = 1, level = casting level of 0x73, the
delay n (0..50 tenths) → (n + 5) ÷ 10 rounds; 0 → the resolution of 0x73 with damage level + level d6
(`tpov_0145:1211`, a byte) of element 9 (in a fight the downed get their bodies); else a node on DS:8D8D (caster,
number = the caster's earlier nodes but the last, the aim), effect 0x64 for the rounds with param level + 16 × number,
the square used when terrain ≠ 0 and cost ≠ 0xFF, the kept terrain the square's or an earlier used node's on the same
square (not 0x1D / 0x1B / 0x1A), used → 0x1A; message, redraw. Original bug fixed: the search's kept terrain
(`:5f5d`–`:5fcd` copies every earlier node's +8). The delay entry and the blast: section 11.

**Stinking Cloud 34 / Cloud Kill 91** run Curse's ports (`:29c5` → `tpov_00c2:27eb`, `:4f39` → `:4f95`) with SotSB's
square types, matched in the fight cases; so do 51 `:3e77` (Curse `:3cd9`), 60 `:40c0` (`:403c`) and Dimension Door
83 `:49ca` (`:4931`; aims mostly on free squares), and 23, 49, 94 (`:260a`). 47 / 64 `:38e8`, 79 `:4805`, 81 `:486a`
differ from their Curse twins (`:3782`, `:4777`, `:47dc`) in the fight cases: since ported as SotSB's own
(`FightSpells.SotsbRoutines.cs`; s157 sweep).

## 11. Round 4 (s156, lane V3): Delayed Blast Fireball's delay and its blast

**The delay** `tpov_013c:02cc`(colour 10, prompt CS:5d4f, maximum 50): the prompt on row 24, digits only (Backspace
takes one back), a number typed above the maximum becomes the maximum as it is typed, Return or Escape ends it, Escape
answers 0. The program asks it **for every caster, the AI's too** (no ai test in `:5d90`); the engine asks only the
player's own caster: an AI-run one (the auto-combat byte) takes 0 (user, s156; `original-bugs.md`). The Client:
`CombatPlayer` sets `FightSpells.SotsbAskDelay` (the money amount's numeric line, maximum 50; Escape or an empty line 0 =
at once). The bead's line is `tpov_0151:173f(0, 10, CS:5d71, caster)` (`SotsbCalls.Line`, key `EffectMsg.SotsbBlastSet`);
the prompt `EffectMsg.SotsbBlastDelay`, the blast's line `EffectMsg.SotsbBlastGoesOff` (CS:3091 of `tpov_00a4`).

**The blast** `tpov_00a4:30b1`(removed, record, var creature) (`EffectHandlers.SotsbBlastGoesOff`): only when removed and
DS:67E7 = 5. The bead: the first node of DS:8D8D with this caster and number +0x1C = param ÷ 16; none → nothing. Then
DS:87DD = 1; level = +0x116 + +0x11D × `tpov_0164:0d6b` (the magic-user level, not the casting level stored); aim =
the bead's square; targets = the area search `tpov_0186:08d1`(x, y, **radius 3**, every direction, size 1) (pushes
`:3189`–`:319f`; `sotsb-party.md` said 1); redraw, four frames, "goes off" (display); the bead's square, when clouded
(+0x11): a body entry there → 0x1C if the **caster** has status 7, else 0x1E (the known bug, `SotsbCloudBody`), else the
kept +8; the node unlinked and freed; `tpov_00a4:00dd` draws every list again; DS:87D5 = 9; damage level +
`tpov_0145:1211(6, level)` (a byte, rolled once); each target `tpov_0145:1137`(0, type 4) then `:1d84`(saved, 2,
damage); DS:87D5 = 0. Dispel Magic's removal of 0x64 sets it off (in a fight).

**Original bug, fixed:** the bead's param is level + 16 × number; at casting level 16 or more the handler's ÷ 16 finds
another number, so the bead never goes off. The engine keeps the level's low nibble (`SotsbBlastAsProgram` keeps the
program's way for the oracle; `original-bugs.md`).

**Oracle kind `blast`** (`sotsb_cast_oracle.py`, 120 cases, own generators): the fight kind's map with 1–3 real casts
of 115 (delays 0–50, some on one square, MU levels up to 17, status 7 casters, bodies on bead squares, magic resistance
+0x1A5 = 0: its test `tpov_0145:01e1` was not ported then; since ported, `EffectHandlers.SotsbMagicResistance`), then handler 0x64 through DS:87E6 on a caster's k-th 0x64
record (or a made-up one), removed 1 or 0. All 120 match (`Delayed_blast_fireball_goes_off_as_tpov_00a4_30b1`, ≥ 20 beads
going off).

## 12. Round 4 (s156, lane V3): the monsters' breath 0x53 / 0x68 and the cone

**The breath** `tpov_0113:61ae`(removed (not read), record, var creature), effect handlers 0x53 'S' and 0x68 'h' (set
into DS:87E6 by `:67a1`; class 14) (`EffectHandlers.SotsbBreath`): param (+3) := 3 when DS:8DC7 = 0 or param > 3;
param 0 → nothing. 'S': DS:87D5 = 0x22, length 7, "cold" (CS:619A); 'h': 0x21, length 9, "Fire" (CS:619F); width 3.
The pick DS:8A8E(var DS:90AA, ai 1, **spell 0x3D**); not found → nothing. The cone `:1910`(length, 3, aim, the carrier's
square); a target whose +0x1A8 differs from `tpov_0151:2af8`(carrier) (1 when the carrier's +0x1A8 = 0) → DS:90AA = 0,
nothing more; no target → nothing. Else "breathes " (CS:61A4) + the word (`tpov_0151:173f`, row 10, pause), the facing
and missile (display), each target `tpov_0145:1137`(0, type 3) and `:1d84`(saved, 2, the carrier's +0x70); param − 1;
`tpov_0151:2dec`(carrier). DS:87D5 is not cleared.

**The cone** `tpov_0113:1910`(length, width, aim y, aim x, y, x) (`FightSpells.SotsbCone`) is Curse's `tpov_00c2:17cf`
(`CotabCone`): the same path walk, aim extension inside 1..48 × 1..23, sight walk (`tpov_0186:03e3`, its range word
never set, as Curse's), main-line listing with the never-cleared "listed" flag, side tables (SotSB's DS:0A0A / 0A12 /
0A1A / 0A22 = Curse's values) and the current creature DS:7D38 left out. Width 0xFF lists the area search radius 3
around the end instead (no caller found: unreachable, not ported, G9 s160). Curse's original-bug fixes apply (the sticky flag, the
unset range, the unset side direction).

**Oracle kind `breath`** (the fight cases with 2 or more creatures): the fight kind's map, the carrier's 'S' / 'h'
record, DS:8DC7 0..3, DS:7D38, the pick trapped (`_pick`, found / target / aim the target's square from the case);
handler through DS:87E6. All compared cases match (`The_breath_handlers_match_tpov_0113_61ae`, with `CotabAsProgram`, at
least 70); a case with no creature on the cone's main line (the program's sides go by a stack byte, the bug fixed) is
not compared.


## 13. Round 4 (s156, lane V3): the routines that differ from Curse's twins

- **20 `:2475`** (touch, no Curse twin): DS:87D5 = 0x0C; casting level + `tpov_0145:1211(8, 1)` (1d8), element 0x0C,
  the resolution `:1046` (its touch roll). Matched outside a fight.
- **47 / 64 `:38e8`** Fireball: Curse's `:3782` (the dice cell DS:87D9 is set by `tpov_0145:1211` itself); the area
  word $4BE6 = [DS:67C6] + 0x1CC; 0 → the targets the area search radius 2 around the aim. The fight cases had
  DS:67C6 nil (the word read from 0000:01CC, ≠ 0), so the area branch was never run: the oracle now gives 47 / 64 an
  area block with +0x1CC = the seed's low bit (`area1CC`); the test writes the same to $4BE6 (0xC70B for the rest).
  Matched in and out of a fight.
- **79 `:4805`**, **81 `:486a`**: the hold loop `:1cc8` with modifier 0 (texts DS:1B4D + DS:2CB1 / DS:23C9); 81 then runs
  handler 0x0B on each target's first 0x0B record (`tpov_0151:28c8`, `tpov_0145:0423(0, record, target, 0x0B)`). They
  differed only by Curse's lost-last-target bug (0x4F / 0x51: the last target counts as saved; the engine fixes it
  except for a pick over its budget): the tests replay the program's way (`CotabAsProgram`) for these two ids.

## 14. Round 4 (s156, lane V3): the remaining routines (`FightSpells.SotsbRoutines2.cs`)

All 117 ids are now modelled and pinned (`PinnedModelled`). The resolution `:1046`(text, element, damage, removal,
strength, spell) maps to `Resolve(spell, strength, removal, damage, element)`; `tpov_0145:1211`(sides, count) sets
DS:87D9 (the damage dice) before rolling (`SotsbDamageDice`); `tpov_0145:20c8`(text, saved, negates, removal, param,
minutes, id, target).
- 9 `:209e`: the resolution, element 9, "damage" the casting level of id 9.
- 10 `:20d1` / 96 `:56ff`: on DS:8C67 (nil → nothing): race +0x6B (signed) < 7 or bit 1 of +0x15E (96: +0x15D) → the
  resolution (removal on, strength = current side +0x1A8 × 0x80 + level), then its first 0x0B runs handler 0x0B; else
  "unaffected".
- 12 `:21af`: Strength by casting level (1 18/00, 2 18/01, 3 18/51, 4 18/76, 5 18/91, 6 18/100, 7 19, 8 20, 9 21,
  10–11 22, else 23); not raised (`tpov_0145:1514`) → "unaffected"; else 0x0C with the code for the duration, Strength
  recalculated.
- 13 `:22f6`: a failed save (type 4) ends the first 0x0C; Strength recalculated; the line.
- 15 `:23dc`: n = (level + 1) ÷ 2; n + n d4, element 8.
- 21 `:24c8`: budget 4d4; cost by level +0xEE (0–1 → 1, 2 → 2, 3 → 4, 4 → 6, 5 → 10 for race 0 else 20, else 20);
  status 1, effect 0x35 or over budget → the slot nil. Then the resolution.
- 27 `:2773`: budget = current HP; the targets rebuilt from the list DS:7D3C (in a fight the fight's list) (+0x15D bit
  4, in play, no 0x33, HP ≤ what is left). Then the resolution.
- 28 `:2857`: the resolution (removal on), then handler 0x17 on DS:8C67 with a nil record.
- 41 / 46 `:3337`: Curse's Dispel Magic port with SotSB's cloud lists (`SotsbAsCotab`).
- 56 `:3f02`: DS:87D5 = 8; 0x22 (no minutes); the line; damage HP − 1d4 (not saved). **Original bug, fixed**: the byte
  wraps when HP < roll and kills; the engine deals nothing then (`SotsbHarmAsProgram` replays it). A target with magic
  resistance draws one more 1d100 in the damage's class 6 (`tpov_0145:01e1`, since ported:
  `EffectHandlers.SotsbMagicResistance`, matched; s157 sweep).
- 68 `:43e1`: the resolution (element 8); DS:87D3 = 0x40; class 9 on the current creature's combat record +0x0A; still
  0x40 → handler 0x40 (the gaze) on the current creature. Outside a fight (nil +0x0A) a machine artifact: only the
  fight cases (with +0x0A = the first target) are compared.
- 70 `:447e`: level +0xEE < 6 → the line, the resolution (element 8, strength = casting level), handler 3 on the
  first 0x03 record; else "unaffected".
- 73 `:45b5`: DS:87DD = 0, DS:87D5 = 0x40; the current creature gets 4 for the duration of 0x49; the resolution.
- 76 `:4722`: DS:87D4 = 0xFF, class 9, bit 3 of +0x15E → 0; 0 → "unaffected"; else a failed save (type 4) → status 6,
  a made one → 2d8 + 1 damage (element 8).
- 78 `:47fb`: empty (Curse's 78 is Entangle).
- 82 `:48f9`: at most 2d8 targets; each saves (type 4) and gets 0x23 (duration of 0x52), a save negating it.
- 84 `:4a63`: the cone `:1910`(6, 3) from the current creature; failed save (type 4) → 0x6F (duration of 0x54,
  removal on), combat +0x10 = 1, +0x1A9 = 1, +0xFF < 0x80 → 0xB3, combat +0x0A nil; made → "unaffected".
- 85 `:4bc9`: Curse's Fire Shield, the second effect 0x70 (Curse 0x8F).
- 86 `:4d7c`: save (type 4): failed 0x1B / made 0x2A (duration of 0x56), its handler with a nil record; the resolution
  (removal on).
- 92 `:5499`: Curse's Cone of Cold (n = (level + 1) ÷ 2, at least 1; cone (n, 2); level + level d4, element 10).
- 93 `:5549`: +0xEC kept, adjusted by +0x6C / level / race, the resolution, handler 0x44 (nil record) or the line, +0xEC
  put back. Stack residue (G9 s160): for +0x6C 0 / 8 / 12 the program's flag is an unset local (oracle: not 0 → the resolution runs).
- 110 `:58e5`: budget 4d20 × 2 (a byte); cost by level (0 → 1, 1 → 2, 2–3 → 8, 4–5 → 16, 6 → 16 or 20 by +0x70 < 0x34,
  7–8 → 20, else 0xA2); bit 3 of +0x15E clear and within budget → status 6, else the slot nil.
- 111 `:5a11` / 114 `:5cd8`: DS:87D4 = 0xFF, class 9; not 0 and a failed save (type 4) → status 6 / 7.
- 112 `:5a7c`: the resolution.
- 113 `:5ad5`'s fight branch: matched in the fight cases (status-7 creatures given body entries, their squares 0x1C).
- 116 `:6038`: targets of another side, or (in a fight) with an adjacent enemy (`tpov_0151:2b70(1, t)`), leave; the
  resolution.
- 117 `:60ed`: minutes by HP (1–30 4d4, 31–60 2d4, 61–90 1d4, else 0); the table's effect of 117 (DS:4BF7, 0x6A)
  with param the casting level of 117, its save byte (DS:4BF5) as the negation flag.

Fight cases added (appended to `FIGHT_IDS`, the earlier cases unchanged): 20, 84, 92, 116, 68 (the current's combat
+0x0A = the first target), 113 (bodies), then 9, 10, 12, 13, 15, 21, 27, 28, 56, 70, 73, 76, 82, 86, 93, 96, 110–112, 114,
117: all match (28 with `SotsbHammerAsProgram`, the hammer-readying bug replayed). Every modelled id is compared on at
least 2 cases (79 and 94 have only 3 outside-a-fight cases the emulation finishes). `tpov_0145:1211` sets DS:87D9
(`F.DamageDice`) in 15, 20, 47 / 64, 76, 92, 115 and the 0x64 handler (the blast cases carry effect 0x3D, whose class-6
handler reads it). The pick's budget mode (`SotsbPick`) now marks a pick that stopped over its budget
(`CotabPickOverBudget`), so the hold loop drops that last target for 79 / 81 as Curse's fix does. Cone cases with no creature on the main line are not compared (the stale side
direction, fixed). The scroll lists (`:6440`, the bundles' chains, modes 2 / 7 / 3 / 6), the spend `:647f` and the pick outside a
fight `:1253`: done s157 (section 4, section 5). The Client reads scrolls with them: the item use `tpov_0100:27b6` outside a fight
(`CampCast.UseItemSotsb`: the power item's spell +0x3D AND 0x7F with no shift, the scroll's read test with its thief
roll and "oops!" CS:27B0, the spend `:647f`) from View's and the camp's Items, and the fight's Use lists a SotSB scroll
with mode 2 / 7 (DS:67E7 = 5) and spends through `:647f`.

## 15. Round 5 (s157, lane C): Fire Shield's letter menu, the bead through the end of round

**Fire Shield `:4bc9`** (85; `FightSpells.CotabFireShield`, Curse's `:4c42` shape): until done, a player-run caster
(+0x1A9 = 0) answers the menu routine `tpov_016b:03c9`(var extended, 0, 0, 15, 10, 13, words, prompt) with the prompt
"Flame type: " (CS:4B93) and the words "Hot Cold" (CS:4BA0); an AI-run one takes 1d10 (≤ 5 C, else H). H: effect 0x32,
C: 0x36, then 0x70, each for the duration of 0x55 through `tpov_0145:20c8`; any other letter asks "Abort spell? "
(CS:4BB4) "Yes No" (CS:4BC2): Y ends the cast with no shield, anything else asks the first question again. H's first
add carries the text DS:1B4D + "protected" (CS:4BA9), C's an empty one (CS:4BB3) (display; the engine gives both
the spell's line). **Oracle:** `sotsb_cast_oracle.py` traps `:03c9` for cases with `letters` (24 routine cases of 85,
the caster's +0x1A9 = 0, letter runs H / C / other then Y or N, mixed cases with lower-case and space; three of four with no magic resistance and no effects, since `tpov_0145:20c8` runs the class-9 handlers first (`:0466`) and a DS:87D3 cleared there gives "unaffected": 7 casters take the hot shield, 6 the cold one, `Fire_shield_menu_cases_reach_both_shields`), logging
`["menu", question, letter]`; `Routines_match_the_programs_DS_8A8E` feeds `CotabMenu` and compares the questions asked
in order. All 24 match.

**The bead through the end of round.** The end of round `tpov_0089:0f61` starts with the clock `tpov_010c:033b(1, 1)`:
the game clock words `[DS:67C6]` + 0x180.. + 1 minute (`tpov_010c:0240` carries), then the effect timeout
`tpov_010c:0000(1, 1)`: outside camp (DS:67E7 ≠ 2) the flags DS:5CB4.. (0x48 bytes) set to 1; per step of at most 10
minutes each flagged creature of DS:7D3C walks its effect list up to the record that was last when the step began: 0
minutes skipped, more than the step loses it and sets the flag, else the record is removed (`tpov_0145:00a6`, the
handler with "removed" when its byte 4 is set) and **the walk goes on at the record that followed it** (PoR's 0x23DCC
restarts at the head after removing the head's successor, so that record aged twice; SotSB does not:
`CampTime.TimeOutEffects` takes it for any SotSB memory profile: the fight's minute, the explore clock and the camp's rest; the camp branch's flag count `[DS:67CA]` + 0x67C is $7F3E, the party size (`sotsb-party.md` section 3, read again s160 in
`tpov_010c:0000`: flags 1..$7F3E tested, none set → nothing). A
bead (0x64, minutes = (delay + 5) ÷ 10) with one minute left is removed at that round's end and its handler
`tpov_00a4:30b1` sets it off. **Oracle kind `clock`** (40 cases, own generators): the blast kind's fights and casts
(delays 5–50), then `:033b(1, 1)` once per round (longest bead + 1 rounds), the beads left on DS:8D8D after each;
`A_bead_goes_off_through_the_end_of_round_minute` runs the casts and `Fight.MinutePassed` as `FightKit.WireClock` sets
it (the first step of `Fight.EndOfRoundSotsb`): beads per round, records, effects, RandSeed, arena and cloud lists
match on all 40 (about 40 beads going off). Before the SotSB walk, 4 of 40 differed (an effect aged twice; two beads off in
one round).

## 16. The caster's pose on a cast (s158, lane C)

Read in `tpov_0113:1403` (sotsb13 Ghidra project): after the pick, DS:8E29 = 1 (`:1632`), then
`tpov_018b:0ab9(caster, direction, frame 1, 0)` (`:1647`): the cell's ground redrawn, the caster's icon drawn with
frame 1 (the attack picture, + 128) and copied to the screen (root:3cc4). Next only the sound start root:7e60 (0x2F
Fireball, 0x33 Lightning Bolt, else the cast sound: it queues the sound in the driver's table, root:b654, and
returns) and the flight `tpov_0151:1a5e(caster, target, 4 frames, 30)` (`:1690`). The flight opens with the line walk
(`tpov_0186:0196` / `:023f`, no wait) and then `tpov_018b:0959(8, 0xFF, …)`, whose `:0797` with 0xFF always rebuilds
the 7 × 7 view (ground) and redraws every creature in view with frame 0 (`tpov_0195:04d5(…, 0, …)`), then copies
(root:3cc4), all before the first flight frame's Delay(30) (root:ba2e). After the flight, `:16a3` (caster in view):
`0ab9(…, 1, 1)` (ground) and `0ab9(…, 0, 0)` (frame 0, copied). A flight aimed at the caster's own square returns
before `0959` (fewer than 2 path entries) and the frame-0 redraw follows at once.

So the pose has **no wait of its own**: it stays up only for the machine's drawing time (the view rebuild), which is
what DOSBox-X's one grab of about 60 ms at 3000 cycles caught in s157 (section "An aimed spell to its effect",
`sotsb-party.md`). Machine time, rule s126 (b): the Client holds it 0 ms. Its `CombatChooser.Posed` (shared with PoR
and Curse) redraws the caster's cell without the attack picture and the flight's `View.Scroll(…, 255)` rebuilds the
view before the first flight frame's wait, so no wait ever falls on the pose (test
`CotabFightViewTests.A_casters_pose_holds_no_wait_before_the_flights_rebuild`, also aimed at the own square). Not
measured on DOSBox-X at lower cycles (the s157 save C and its key driver were not kept): machine time (G9 s160), that the grab's ~60 ms
grows as the cycles drop; the static read finds no Delay, no key wait and no tick wait between `:1647` and the
flight's first copy.
