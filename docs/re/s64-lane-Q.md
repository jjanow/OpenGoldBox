# s64 lane Q: View's money routines, the camp's rest and Display, the wall-set cache

Routines of View's money pages, the camp's Rest and Display, and lane P's open wall-set cache finding, run under unicorn
by three new oracles and compared with Core / Client. Statuses as lane P's: **exec** (an oracle runs it and a test
compares its own output), **not run** (still W by citation).

## 1. Routines

| Routine | Status | Oracle / test | Note |
|---|---|---|---|
| 0x24F1D money amount input | exec, ported | `por_money_oracle.py` input (500) / `MoneyProgramTests.The_amount_input_0x24F1D_…` (Core) | the value and row 24's cells after the prompt before every key, as `MoneyInput` (new, used by the three screens) keeps them; the line's place and colour. Stale digits: the program's cells modelled (`ProgramCells`), the engine shows the line (fixed, s65) |
| 0x2568A drop step | exec | dropCoins (300) / `The_drop_step_0x2568A_matches_DropCoins` | coins, weight 0x102, the pool DS:67F4 (32-bit) per DS:49F3 0..6 |
| 0x234E1 View's Drop | exec | drop (300) / `MoneyProgramTests.View_s_Drop_0x234E1_matches_DropMoney` (Core, the fight's copy) and `MoneyTradeProgramTests.View_s_Drop_0x234E1_matches_CharacterView_DropMoney` (Client, the hall / camp / shop / loot / command-line copy; DS:49F3 5 left out) | the kinds per coin list (highest first), picks, amounts (keys through `MoneyInput`), coins, weight, pool after; 0x2581C, 0x24F1D, 0x2568A run inside |
| 0x23190 money Trade | exec, fixed | trade (300; 200 compared) / `MoneyTradeProgramTests` (Client) | redraws, member-pick starts (DS:471A), kinds per list, refusals on row 24, every member's coins, the target after. Fix, section 3 |
| 0x17FAB Rest for preparation | exec | `por_campdisplay_oracle.py` prep (300) / `CampRestProgramTests` (Core) | the rest time handed to the rest, each record's 0x2C, the flag, the rest time cleared after; 0x17831 inside |
| 0x243BC rest-time line | exec | draw (300) / `CampDisplayProgramTests.The_rest_time_line_0x243BC_…` (Client) | every string's cells and colours on row 17 (`RestUi.Draw`), every highlight; 0x24331 inside |
| 0x187ED Display | exec, fixed | display (300) / `CampDisplayProgramTests.Display_0x187ED_…` | every row's text and label flag vs `CampScreens.Display` with the game's texts and spell table. Fix, section 3 |
| 0x18668 Display list append | exec (caller) | display (inside 0x187ED) / same test | nested (reaches the tail through Display's frame), so run only inside Display; every node it appended (text, flag +0x29) compared |
| 0x2F6FF wall-set loader (cache) | exec, fixed | `por_wallcache_oracle.py` (2000 random calls) / `PictureLoadProgramTests.The_wall_set_cache_follows_the_loader_0x2F6FF`, plus the cells now asserted in `The_wall_set_loader_fills_…` (lane S's fixture) | the cache DS:6AAE..6ABD after every call and the save's $4AFA–$4AFF from it. Fix, section 3 |
| 0x17CD2 camp Cast menu | not run | — | the Client's `CampScreens.CastMenu` has no seam between its spell page, the 0x17B9D check and `CastOne` (targeting, the cast's messages); a rig that answers the spell page and logs the casts is the next step (oracle side: trap 0x17B9D, 0x239D6, the cast 0x27C38, START 0x228C / 0x3F10 / 0x4047 / 0x3379). Read again: one 0x17B9D check, then the list until it returns 0, the no-spells message on an empty list, START 0x3379 when a list was left or a spell cast; the Client's loop does the same |

## 2. Ledger entries

**`tools/scripts/por_wallcache_oracle.py`** → `tests/fixtures-private/por/program-v1.3/wall_cache.json`
- Root: O:0x2F6FF. Runs inside: O:0x32270 (the tile-block loader), START 0x4751 picture read with 0x48E5 / 0x4640 and
  0x6BD5, the run-time library's string routines.
- Traps (lane S's `PictureOracle`): S:0xB1BF GetMem, S:0xB1D4 FreeMem, S:0x8736 the DAX read (served), S:0x8A94 the
  key flush (logged), S:0x473F the fatal path's video restore (ends the run).
- Direct credit: 0x2F6FF.

**`tools/scripts/por_money_oracle.py`** → `program-v1.3/money.json.gz`
- Roots: O:0x24F1D, O:0x2568A, O:0x234E1, O:0x23190.
- Run untrapped inside: O:0x2581C, O:0x24F1D, O:0x2568A, O:0x24CA9, O:0x250D5, O:0x24C89, O:0x24CC3, S:0x1F4B, the
  run-time library (Str, Val, strings, GetMem through the trap).
- Traps: S:0xB1BF, S:0xB1D4, S:0x89E9 (keys from the script), S:0x76B6 and S:0x767B (logged), S:0x37E8 (member pick,
  scripted), S:0x3379, S:0x2233 (logged), O:0x2D669 (list, scripted), O:0x21084 (DS:4716 := DS:5D92, logged),
  O:0x21547 (logged). Logging hooks that let the routine run: O:0x24F1D, O:0x2568A, O:0x250D5 entries, and the first
  instruction of O:0x23190 in the 'flag0' cases (writes 0 at [bp−0x131]).
- Direct credit: 0x24F1D, 0x2568A, 0x234E1, 0x23190 (and 0x2581C, 0x250D5 through the kinds and coins compared).

**`tools/scripts/por_campdisplay_oracle.py`** → `program-v1.3/camp_display.json`
- Roots: O:0x17FAB, O:0x243BC, O:0x187ED.
- Run untrapped inside: O:0x17831, O:0x24331, O:0x18668, O:0x2DAC2 (the list free), FillChar / strings.
- Traps (base `por_clock_oracle.py` `ClockOracle`): O:0x2AF10, O:0x2C647, O:0x2CC8C, O:0x2D9A0, O:0x2CFCA, O:0x2A332,
  S:0x7E63, S:0x1307, S:0x7E4E, S:0x2383, S:0xA6FD, S:0x20A9 (O:0x243BC released: it runs); this oracle's: S:0xB1BF,
  S:0xB1D4, S:0x76B6 (logged), O:0x24A66 (the rest loop: rest time logged, scripted flag), O:0x2D669 (nodes logged,
  Escape), S:0x41F8, S:0x3379, S:0x34AB.
- Direct credit: 0x17FAB, 0x243BC, 0x187ED, 0x18668 (and 0x17831 through 0x2C and the rest time).

## 3. Differences found and fixed

1. **Wall-set cache.** 0x2F6FF sets both words of every slot its record fills to 0xFFFF, then (set, 10 stored as 0;
   slot); LOADPIECES 255 (handler 0x19BA) sets both words 0xFFFF; the load restores all three slots from the save
   before it reloads. The Client wrote (set, k + 1) for every slot it had loaded (a two-block set's second slot kept
   its old set, which a load then loaded over the first set's second half) and (0xFFFF, k + 1) for 255. Now the cache
   is `WallSetCache` (src/GoldBox.Core/Explore/WallSetCache.cs), kept by `PorViewArt.WallCache`
   (src/GoldBox.Data/Por/PorViewArt.cs:39, 147, 160), written by the save (src/GoldBox.Client/Play/ClientPlayer.cs:1709),
   restored by the loads (src/GoldBox.Data/Por/PorGame.cs:262, src/GoldBox.Data/Por/PorArea.cs:110). Under the old rule
   389 of the 2000 calls leave different cells.
2. **The money Trade's flag.** [bp−0x131] is 0x23190's own local, written only by a transfer (0 while money is left)
   and a nil pick (1); it keeps the transfer's 0 through later passes, so leaving a coin list in a later pass with no
   transfer of its own goes back to the redraw and the pick. The Client reset its flag every pass and ended Trade
   there (src/GoldBox.Client/Play/CharacterView.cs:570, 587; TradeTests updated). Spec: camp.md "Trade".
3. **Display's indent.** The head, the blank entries and every effect row are built from the one-space string CS:0EBE
   (an effect row is " " + its text), so effects stand one column right of the names. The Client had no space
   (src/GoldBox.Client/Play/CampScreens.cs:1177–1193; CampPlayTests updated). DOS only: the Amiga's Display is its
   own code and was not run, so its rows stay as they were. Spec: camp.md "Display".
4. **The money input's screen** (stale digits fixed by decision s65, see section 4): `MoneyInput` (src/GoldBox.Core/Game/MoneyInput.cs) replaces
   the three copies of the typing rule in ExploreScreen, PartyMenuScreen and CombatScreen and is drawn from its cells
   (the fight screen's pad steps, ours, set its line clean and the keys go on from the stepped value).

Checked, no difference: 0x2568A, 0x234E1 (all 300), 0x17FAB / 0x17831 (all 300), 0x243BC's cells and colours (all
300), the money input's values (all 500). The Client upper-cases the program's mixed-case texts (Display, rest-time
label): compared ignoring case.

Notes (read, not run, not changed): LOADPIECES 255 writes only the cache words, so the program keeps the slot's bytes
and tiles where the engine's `WallBuffer.Clear` zeroes them (nothing draws an emptied slot); in the $49E7 / $49E8
branch the handler passes a 255 straight to 0x2F6FF (a fatal "unable to load" in the program) where `EclVm` empties the
slot. The Trade 'flag0' cases (100: [bp−0x131] = 0 before the first list) go back to the pick in 92; with the oracle's
0xEE fill the program ends Trade, as the Client does (the [?] stays: real stack contents decide).

Test runs: Core `MoneyProgramTests` 3, `CampRestProgramTests` 1, `PictureLoadProgramTests` 6 (2 new) pass; Client
`MoneyTradeProgramTests` 2, `CampDisplayProgramTests` 2 pass (and the Client classes touched: CampPlayTests, Combat*, TradeTests). Whole Client suite 615 passed; whole Core suite 1291
passed, 31 skipped, 1 failed (`SymbolAndWallTests.Font_maps_ascii_and_letters`, the text font's '~' glyph: code not
touched by this lane).

## 4. Questions for the user

1. **The money input's stale digits (original display quirk, ported).** 0x24F1D draws the line over the old one
   without blanking, and Backspace blanks the cell one past the last character. So after a Backspace, or after a
   number above the maximum shrinks to it, the old last digits stay on screen while the value is the shorter line's
   (e.g. maximum 10: typing 1, 4 shows "10"; Backspace leaves "10" on screen with the value 1). The Client now shows
   what DOS shows. **Decided (user, s65): fixed, not an option.** The engine draws the line itself (`MoneyInput.Shown`
   = `Typed`); the program's cells stay modelled as `ProgramCells` for the emulation test. `original-bugs.md`.

## 5. Left open

0x17CD2 not run (section 1).
