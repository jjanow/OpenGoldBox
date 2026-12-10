# Curse of the Azure Bonds v1.3: the shop and the temple

Units `tpov_0048` (shop) and `tpov_0042` (temple) of GAME.OVR, read in the cotab13 Ghidra project and run under
emulation (`tools/scripts/cotab_venue_oracle.py`, fixture `tests/fixtures-private/cotab/venue-oracle.json`). Core:
`CotabVenues` (`src/GoldBox.Core/Game/CotabVenues.cs`); tests `CotabVenueProgramTests`. PoR's counterparts:
`shop-format.md` (`ShopRules`, `TempleRules`). Original bugs fixed: `original-bugs.md` "Curse shop and temple".

## 1. How the host gets there

COMBAT with no monsters loaded and no duel tests $7F6C (= 1 → 0: the shop) and then $7EE2 (= 1 → 0: the temple),
Curse's places of PoR's $6E6C / $6DE2 (`cotab-ecl.md` §COMBAT); `EncounterHost.Combat` reads them through
`ReadCell`. The Client runs `VenueScreens.Shop` / `Temple`, which take Curse's branches when `TradeContext.Cotab` is
set (a game whose fight kit is Curse's).

Both loops (`tpov_0048:06e7`, `tpov_0042:0dd9`) are PoR's: DS:4FD3 := 1, the pool DS:6F8A cleared, the menu routine
`tpov_0104:03d8` with Buy / Heal, View, Take, Pool, Share, Appraise, Exit, the shop first rebuilding the stock's
names (`tpov_00ed:0466`). Not compared under emulation beyond Buy and the heal list (the money screens are PoR's
ports on Curse's record).

## 2. The shop's Buy (`tpov_0048:0474`)

- The price class is the VM cell $7F6D (DS:4FB6 + 0x6DA). Scripts write 8, 16, 32 and 64 (16 in the plain shops of
  the first town) or take it from a table.
- The list `:004e`, every pass: a stock item whose value word +0x3A is 0 gets 1; the row is 30 spaces, the price's
  digits ending at column 30, the item's name written over the start (cut at 30; a long name hides the digits). The
  price: class 1, 2, 4, 8 shift the value right by 4, 3, 2, 1; 32, 64, 128 shift it left by 1, 2, 3 (a word); any
  other class shows the value. The row is written into the item's name field and `tpov_00ed:0466` builds the name
  again after the list. DS:72AE := 0; the list routine `tpov_0104:0e9f` with the window (1, 1)–(38, 22).
  So the stock fills rows 1–22 with no title row, as the loot's take (seen in DOSBox-X s125,
  `cotab-after-combat.md` §8); the Client's page does the same since s125 (it drew PoR's "Shop" title and 19 rows).
  **Compared with DOSBox-X s127** (EGA, 20000 cycles; save B = `cotab_test_save.py … B --recipe hall --code
  0x8FCA=01012B84`: the hall's event at 5,2 jumps to the weapon shop's $842B, TREASURE 5, class 16; Up, `y`, `b`;
  the Client with `--save B --seed 1 --art dos`): the first page, the second (Next), the third and last, the lit
  row after End × 3, after Home × 4 from the top (it wraps to row 22), on the last page, after Prev, after a buy
  (B) and a second one (Return): each 0 pixels apart (320 × 200 EGA indices). The lit row is the 30-column row in
  inverse; the page has no coin line; the command line is "ITEMS: BUY NEXT PREV EXIT" (magenta prompt). The cursor
  keys do nothing in the program's list (Home / End move the row); the Client also takes Up / Down.
- **The shop's and the temple's menu keep the position line** (s127): the redraw `tpov_00ed:2a29` mode 1 (DS:4FD3 =
  1) is the 3D layout when DS:8B6E is set, the picture, the party list `tpov_00ed:0798` and the position line
  `:2b66`; mode 6 (loot) ends at the party list. DOSBox-X: "5,2 N 00:01" on row 15 of the menu on entry, after
  View and after Buy / Heal, shop and temple alike. The Client drew none there (PoR's rule, START 0x3379 cases 1
  and 6); fixed (`ExploreScreen.PositionLineShown`). Left apart: rows 12–13, the Client's own key help lines. The
  View page and its Items page from the shop, the temple and the hall: 0 pixels apart (the View menu opens with its
  second word lit from a shop or temple and EXIT from the hall, on both sides: DS:72AE).
- Buy starts the position word at 0 (PoR: 1) and DS:4806 := 1. B or Return buys the lit item; any other key leaves.
- The charged price [bp−8] uses the same shifts, but has **no branch for the other classes**: in a class-16 shop it
  is whatever the shop menu's call left in that stack word (under emulation 15, the menu routine's colour argument;
  the word is a stack leftover; settled s151, rule (b)/(c)). Bug, fixed: the price shown is charged
  (`CotabVenues.BuyPrice`; the oracle's loop cases confirm the program's 15).
- Payment: the member's gold `tpov_00af:33ae` (a 16-bit total) when it covers the price, else the pool
  `tpov_00ba:00c1` (signed 32-bit) when it does, else the row-24 message. Then the copy step `:034c`: the carry test
  `tpov_00af:324b` (Curse's `tpov_00ed:0c20` recalculation, item count above 15, weight + item weight × count over
  the strength allowance + 1500: PoR's rule), refused with its own row-24 message and nothing paid; else a copy with
  `next` cleared goes to the end of the items and `tpov_00ed:0c20` runs. Only then the payer's coins are rewritten
  (`tpov_00ba:0149` member / `:019e` pool: platinum and gold of the remainder, as PoR's `Money`).

## 3. The temple's heal list (`tpov_0042:0b11`)

- Ten names (string[40]s at DS:00BD + 41·k, k = 1..10; module text keys `Msg.TempleName0..9`). No Leave row: the
  list routine's key 0 (Exit, Escape) leaves; H or Return runs the lit row; any other key lists again.
- The position word [bp−0xE] is not set before the first list: it is the stack word the temple menu's call left
  there, 0 under emulation in every loop case, so the list starts on its first row; the Client starts at 0.
- Rows: 0 blindness, 1 disease, 2–4 the three wound cures, 5 Heal (new), 6 poison, 7 Raise Dead, 8 Remove Curse,
  9 Stone to Flesh. Prices 1000, 1000, 100, 350, 600, 5000, 1000, 5500, 3500, 2000.

## 4. The entries

Each entry works on the current member DS:6520. Without its condition: `:0045` (the condition-absent message, row 0, no pause,
the cure-anyway question, the box cleared). The pay question `:00f1`: the price line, yes / no, the payment as Buy's (§2)
without a copy step; paid: the box cleared and the cured message (row 0, with the pause) before the effect.

| Row | Condition | Effect after payment |
|---|---|---|
| 0 | effect 0x21 | 0x21 removed (`tpov_00e3:010a`), no lock |
| 1 | any of DS:00E0..00E5 (0x1F 0x22 0x2B 0x2C 0x32 0x39) | DS:6FB6 = 1, the six removed, DS:6FB6 = 0 |
| 2–4 | none | 1d8, 2d8 + 1, 3d8 + 3 (`tpov_00e3:1381`) through the heal `tpov_00e3:23d5` with flag 0 |
| 5 | none | Heal: max HP − HP − 1d4 (a byte) through 23d5; 0x21, the six diseases and 0x44 removed, no lock; `18d9(1)`, `18d9(2)` |
| 6 | effect 0x37 | DS:6FB6 = 1; 0x37, 0x16, 0x0F removed (first record each); DS:6FB6 = 0 |
| 7 | status 6 or 1 | (only when the condition held) lock; 0x20, 0x37 removed; HP 1, status 0, in play 1; current Con 0x19 − 1; max HP (below) |
| 8 | an item with +0x36 set, or effect 0x24 | DS:744F := the member; Remove Curse `tpov_00c2:3605` (below) |
| 9 | status 7 | (status still 7) status 0, in play 1, HP 1 |

**The heal `tpov_00e3:23d5(flag, amount, creature)`:** only for status 0, 1, 4, 5 (set constant 0x33); with the flag
only below full HP; HP + amount as a byte, at most max HP. No rot (0x32) test, unlike PoR's 0x2C647. Out of play:
dying (5) → unconscious (4); unconscious and DS:4FD3 ≠ 5 → handler 0x4E with removed set.

**Heal (row 5).** Within 1d4 of full HP the amount wraps and HP ends at max HP − 1d4 (bug, fixed: amount 0). The
disease removals run without the lock: under emulation handlers 0x2B and 0x2C put themselves back (bug, fixed: the
lock is set as row 1 does). The die is rolled either way.

**Raise Dead (row 7).** Only the current Constitution 0x19 drops; the permanent 0x18 stays, so a later
recalculation of Constitution (`tpov_00e3:18d9(4)`, run by items with a Constitution kind and some effects) gives
the point and its hit points back (bug, fixed as decided s105: the permanent 0x18 drops by one too, when above 0). The max-HP rule is PoR's: d = max HP − rolled HP 0x12C (0 when not above); from
Con 14 up s = Σ over classes with a level > 0 of (fighter: (Con − 14) × level; else level, doubled from Con 16), a
byte; d div s when s ≠ 0; max HP − d unless Con ≥ 17 with no fighter level and 0xE6 ≥ the fighter level. Bug, fixed
as decided for PoR (s61): max HP loses the Constitution hit points the point gave by Curse's own rule
(`CotabAbilities.ConstitutionHitPoints`, `18d9`'s `:17be` with DS:3EBB), old minus new, never below 1.

**Remove Curse `tpov_00c2:3605`.** With effect 0x24 (`tpov_00e3:164d`): the member message (row 10, pause), the
effect removed, the spell message the curse-lifted message. Else the item walk stops at the first item with +0x36 set
(the loop head tests the pointer and the found flag; the decompiler's `||` is wrong): the item is **unreadied**
(+0x34 = 0), its curse stays. For a kind +0x3E above 0x7F, DS:759C = 1 sends the handler call `tpov_00e3:00c7` to
the item handler DS:720C = `tpov_0064:26d3`, which clears DS:759C at once and, for a removal, removes the effect the
item gives (+0x3D); then `18d9(0..5)`. Found: the spell message the item-freed message. DS:759C is 0 afterwards in every case
(an earlier note of a stale flag came from an oracle that trapped `00c7`).

## 5. What the oracle runs

`cotab_venue_oracle.py GAMEDIR OUT.json [N]`: the ten entries called directly (N cases, a tenth each) with the effect
handlers for real (the table DS:6FC4 built by `tpov_0064:2ad8`), the yes / no question scripted and the display
routines trapped; Buy (N / 2) with the list routine and the carry test scripted; 40 shop / temple loops on the
program's own stack (Buy's stale price, the heal list's start row); 60 heal-list dispatches. The test compares the
record, items, effects, pool, the lock DS:6FB6, DS:759C, RandSeed, the entries' calls up to the cured message (and Remove
Curse's own after it), Buy's calls and list rows. Found on the way: Curse's effect handler 0x39 is PoR's 58 (movement
0), not PoR's mummy rot 57 (`EffectHandlers.Cotab`).

## 6. Open

- The carry test's strength allowance (`tpov_00ed:1440`) is PoR's `Carrying.StrengthAllowance` on Curse's record
  (the ledger: SAME as START 0x1F4B).
- The module's heal names come from the text keys; without them the Client shows its own wording (a module always carries them; settled s151).
