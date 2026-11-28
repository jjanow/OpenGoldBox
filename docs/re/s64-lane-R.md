# s64 lane R: the AI turn and the player's move, the fight start, the summary and the coin take

W-by-citation routines run against the program under unicorn. Statuses: **exec** (an oracle runs the routine, or a
caller that reaches it untrapped, and a test compares its output); **not done**: runnable, not built in this session,
the row stays W by citation (each with the plan). Nothing here is left or an N candidate.

## Routines

| Routine | Status | Oracle / test | Note |
|---|---|---|---|
| 0xBB81 AI key check | exec | `por_aiturn_oracle.py` keys / `AiTurnProgramTests.The_key_check_matches_0xBB81` | 300 cases: no key, a key, 0 + an extended key (Alt-M 0x32, space, Alt-X 0x2D, '-', others); result, every record (0x10F), combat +3, DS:6E30, the message and Alt-X calls |
| 0xBF8A ready the best weapon | exec | weapon / `Ready_the_best_weapon_matches_0xBF8A` | 500 cases (269 with a change), START 0x1758, 0x2250A, 0x1351E and START 0x2FD3 run; record, items (readied flags), combat record, the panel redraw START 0x1583, the refusal text, item handlers. s53 decision 6: 0x2250A on a nil item is logged and returned (9 cases), Core skips it. Item bytes 0–0x29 (the name the refusal text builds) are not compared in cases with that text |
| 0xABCF AI turn | exec | turn / `The_AI_turn_matches_0xABCF_with_its_moves_and_attacks` | 600 turns on maps with obstacles: everything below it runs (morale, item / spell choice, turn undead, weapon, target search, move / attack, steps, flee, MakeAttack, sweeps, the map removal 0x3154B); the item use and the casts are trapped and logged. Records, effects, combat records, +0x0A, map slots, teams, RandSeed, the attack / cast / use order. Instruction coverage: 0xABCF all, 0xBB81 all |
| 0xB6FC move and attack | exec (caller) | same | covered by the turn's state; all but 17 instructions run (the 20-loop limit, two rare branches) |
| 0xB3B2 one step | exec (caller) | same | all but 16 instructions (a third block, the class-5 refusal with fleeing). Not generated: a creature that is not fleeing with no target (+0x0A nil), which reads 0000:0000 (Core: direction 0, `[?]`) |
| 0xA1E6 Move | exec | move / `The_move_matches_0xA1E6_and_the_attack_by_moving_0xA54C` | 500 cases: keys (directions H I M Q P O K G, Return, Escape, others) through 0x2CC8C, the flee and ally questions through 0x2D9A0, all scripted; done, records, combat records, slots, teams, VM $6E33, RandSeed, the key / question / attack / row-24 message order. All but 6 instructions |
| 0xA54C attack by moving | exec | same | every instruction run; with 0x15193 (the ally question) |
| 0xE402 fight start | exec | start / `The_fight_start_matches_0xE402_with_0xD815_and_0xD8B2` | 300 starts (3D and wilderness), compared with `EncounterHost.StartFight` + `FightPlacement.Start`: the whole arena block (header and cells), slots, slot creatures, the list after placement (creatures taken off), bodies, records (NPC morale), combat records, teams, DS:6E2F / 6E30 / 6DE3 / 6822 / 6715, VM $6E33 / $6DC6, RandSeed |
| 0xD8B2 combat records | exec (caller) | same | START 0x1758, GetMem, +0x13 past $6E3E, facing, the NPC morale |
| 0xD815 arena | exec (caller) | same | header bytes, GetMem, the builders; its three picture loads go through the tile set loader 0x31A8E (N candidate, lane F), trapped and logged |
| 0x5E94 summary | exec | `por_summary_oracle.py` / Client `SummaryProgramTests.The_summary_matches_0x5E94` | 192 cases (16 flag combinations × shares): the window, every fixed-cell line (column, row, colour, text upper-cased as the DOS glyphs draw it) and the menu text, against `VenueScreens.Summary` with the program's texts. One difference fixed (below) |
| 0x25974 coin take | exec | `por_cointake_oracle.py` / Client `CoinTakeProgramTests.The_coin_take_matches_0x25974` | 400 cases, 1218 list pages and 820 amounts scripted: the rows, position word and prompt of every page, the amount prompts, the row-24 messages, the record and the pool after, against `MoneyScreens.Take`. Cases whose scripted amount is above the Client's maximum (the s48 / s50 fixes, user decisions) stop being compared there (at least 300 of 400 are compared whole) |
| 0x5280 temple menu | not done (stays W by citation) | | needs a Client.Tests run of `VenueScreens`' temple loop against an oracle of 0x5280 with the menu routine 0x2CC8C scripted and each sub-routine (View, Heal list, Pool, Share, Take, Exit) trapped and logged; not built in this session (time). `por_venue_oracle.py` (the temple entries) and `por_shop_oracle.py` (0x4636) are the base |
| 0x4F4E heal list | not done (stays W by citation) | | same: the list routine 0x2D669 scripted (row / key), 0x458A / 0x4636 run, the cure through the effect engine; not built this session |
| 0x458A cure anyway | not done (stays W by citation) | | its output is the member text (START 0x228C at 0, 0) and the yes/no 0x2D9A0 with its question; reached through the heal list's Client path (its entry in `VenueScreens` would be made internal as a test seam): due with 0x4F4E |
| 0x7212 shop menu | not done (stays W by citation) | | as 0x5280, with Buy 0x7035 (exec, lane F), Sell, Appraise, Id, View, Take, Pool, Share trapped; not built this session |
| 0x6D04 Buy's page | not done (stays W by citation) | | scripted by `por_shop_oracle.py`'s Buy cases (its key / item output feeds 0x7035); its own drawing (the stock list on 0x2D669) needs the Client's `Trading` page compared; not built this session |

## Ledger entries (per oracle)

Addresses: `O:` GAME.OVR offsets, `S:` START offsets as linear seg × 16 + off (the documents' "START 0x1693" style
names are segment 00BA offsets: S:2233 = 00BA:1693, S:228C = 00BA:16EC, S:3379 = 00BA:27D9, S:37E8 = 00BA:2C48).

### `tools/scripts/por_aiturn_oracle.py` (new)
- Roots: O:BB81, O:BF8A, O:ABCF, O:A1E6, O:E402; O:CE75 (only to choose wilderness squares, not compared); S:1758
  (each weapon case's record is the state after one real recalculation).
- Run untrapped inside them: O:BC97, O:AFA4, O:AEAB, O:B105, O:ADC3, O:13965, O:13B4C, O:BE4D, O:15FDF, O:13880,
  O:B6FC, O:B3B2, O:B235, O:BB0F, S:3226, S:31D7, O:12F0D, O:130AD, O:12E22, O:13FF1, O:1407F, O:1367D, O:13465,
  O:15103, O:1291E, O:1351E, O:2B1E4, O:2AEEA and the handlers (turn, move, start), O:2BDF0, O:2BEF4, O:3154B (turn,
  move, start), O:30ADA, O:2250A (non-nil items), S:1758, S:2FD3, S:2F57, S:2F7B, O:A54C, O:15193, O:2B9D1, S:1713,
  S:39A3, S:39E6, O:31232, O:317E1, O:D815, O:CDE1, O:D785, O:CE75, O:D8B2, O:DFC6, O:1CC10, O:15074.
- Traps of the base (`por_spell_oracle.py` Oracle, `por_round_oracle.py` RoundOracle): S:228C, S:2B8B, S:2233,
  S:257E, S:25C9, S:7E4E, S:2383, S:8C85, S:8BBC, S:1583, S:B1BF (GetMem from the arena), S:B1D4, S:3AF7, S:6192;
  O:310D0, O:32123, O:2AA87, O:2CFCA, O:319D2, O:30C65; O:31321 / O:31349 / O:317E1 answer only outside map mode
  (every turn, move, weapon and start case is in map mode). Untrapped here: S:1758 (all sections), O:3154B (from the
  turn section on), O:1407F (turn on: logged on entry, then runs), O:2AEEA (weapon: logged and returned; turn on:
  logged, then runs).
- Own traps: S:A6FD, S:89E9 (scripted keys), S:2233 (logged), S:1583 (logged), S:228C (logged), S:A69C (Delay), S:53B1
  (sprite), S:6BD5, S:76B6, S:8AB2, S:6ACE, S:3728; O:1638E (logged), O:2250A (nil item only, logged), O:22AC4 (logged),
  O:14C0F (logged, done scripted), O:27C38 (logged), O:2CC8C (scripted), O:2D9A0 (scripted), O:31A8E (logged),
  O:2E55D.
- Outputs compared (direct credit): O:BB81, O:BF8A, O:ABCF, O:A1E6, O:A54C, O:E402; through them O:B6FC, O:B3B2,
  O:15FDF, O:15193, O:D8B2, O:D815.

### `tools/scripts/por_summary_oracle.py` (new)
- Root: O:5E94. Untrapped inside: S:C2E6 (Str), S:BAA5, the string routines.
- Traps: S:41F8 (window, logged), S:76B6 (fixed-cell text, logged), O:2CC8C (menu, logged, answers Return).
- Compared: O:5E94.

### `tools/scripts/por_cointake_oracle.py` (new)
- Root: O:25974. Untrapped inside: O:25B45, O:2581C, O:25711, O:2DAC2, S:C2E6, S:BAA5, S:1758.
- Traps (`por_trade_oracle.py` TradeOracle): S:B1BF, S:B1D4, S:2233 (counted), S:3379, S:37E8; own S:41F8 (logged),
  O:2D669 (list routine, scripted and logged), O:24F1D (amount input, scripted and logged).
- Compared: O:25974 (and O:25711 inside).

## Differences found and fixed

- `src/GoldBox.Core/Game/MonsterAi.cs:369` (0x15FDF): the second pass of the target search ignores obstacles when the
  routine's *forceNew* parameter is 0 (Core had tested *relaxed*), and it sets the arena's byte +6
  (`CombatArena.LineMode`, which the line test reads) as well as `FightState.IgnoreObstacles` (`SetIgnoreObstacles`,
  line 400). Seen in 5 of 600 AI turns (the program found a target through obstacles, Core none).
- `src/GoldBox.Core/Game/FightMenu.cs:592` (0x15193): the ally question is skipped when the *attacker* is
  computer-controlled (its 0x10F), not the defender; and the side test is START 0x2F57 of the defender against the
  attacker's 0x10E. Core had attacked a Quick ally without the question.
- `src/GoldBox.Client/Play/VenueScreens.cs:436` (0x5E94): after the party-fled and duel-lost lines the share shown is 0,
  as the program zeroes its argument there.
- Test seam: `EncounterHost.StartFight(EclMemory, EncounterState)` made internal static (the instance method calls it).
- Specs: combat-ai.md (target search), combat-menu.md (ally check), combat-format.md (summary share).

Oracle notes: a removal (0x3154B) has to run for real for the AI / move comparisons: trapped, it leaves combat +0 / +3
/ +6 / +7 and the body list as they were (lane F's note); its drawing (S:53B1, the base's S:6192 / S:8BBC / S:8C85,
O:30C65 / O:310D0) stays trapped. In the Core tests `CombatMap.State` must be set (as `FightPlacement` does) so that a
removal goes through `Downed`. The fight start needs DS:6E2F set as input: 0x15074 leaves it when no hostile creature
has max HP. VM $6E33 is word [DS:49D6] + 0x666.

## Questions for the user

1. Wilderness squares whose terrain code no arm of 0xCE75 names (class 0xEE / 0x6F): on some of them (central map,
   seen four times in 300: codes 0x86 and 0xFD) Core's wilderness arena and draw count differ from the program's
   (from the first cells on, and 16–176 draws apart; which branch Core takes for those classes was not read). The lane's cases (like
   `por_combat_oracle.py`'s) avoid them. Can a party stand on such a square in a fight? If so, the builder's handling
   of those codes needs reading.
2. 0xB3B2 with no remembered target and no flight reads a far pointer at 0000:0000 (the direction toward it); Core
   uses direction 0 `[?]`. Not run here (an emulator's zeros there would not be evidence).

## Tests

`AiTurnProgramTests` (5), `SummaryProgramTests` (1), `CoinTakeProgramTests` (1) pass. Whole suites: Core 1300 passed,
31 skipped, 1 failed (`SymbolAndWallTests.Font_maps_ascii_and_letters`, `TextFont`, outside this lane's files); Client
614 passed.
