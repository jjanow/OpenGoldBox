# s64 lane F: the fight's top level and units, after combat, shops / temples, three table entries

W-by-citation play routines run against the program under unicorn. Statuses: **exec** (an oracle runs the routine,
or a caller that reaches it untrapped, and a test compares its output), **left** (with the reason), **N candidate**.

## Routines

| Routine | Status | Oracle / test | Note |
|---|---|---|---|
| 0x9881 the fight | exec | `por_fight_oracle.py` fight / `FightProgramTests.The_fight_matches_0x9881_with_its_turns_and_round_ends` | 300 fights, 539 rounds: the call log in order (round-start triggers, turns, views, recalculations, controllers, clock, dying message, continue question), records, combat records, DS:6DE3, teams, DS:6E2F, RandSeed |
| 0x99FD a creature's turn | exec | same | 2648 turns: +0x0F/+0x12/+7 cleared, trigger 7, 20 → 19, the view, START 0x1758, trigger 0x0F, AI or menu by 0x10F. The view 0x319D2 comes before START 0x1758 in the program and after it in Core (`Fight.Turn`); the view only draws and the recalculation draws nothing, so the test swaps that pair. Every other step is in the program's order (the s60 lane C "0x99FD order unwatched" item: watched) |
| 0xA087 end of round | exec | same | the clock 0x241A1(1, 1) (trapped, logged), DS:6DE3 + 1, 0x15074, per creature trigger 0x13, 0x2B9D1 and the dying count, 0xA806(0) and its message, the teams, the continue question (65 asked, 11 answered Y) |
| 0xA806 bandage / dying | exec | same (flag 0); fight bandage / `The_dying_check_matches_0xA806` (flag 0 and 1, 300 cases); the Done menu's Bandage | result, records, combat records, the bandage message |
| 0xAA32 Quick | exec | quick / `Quick_matches_0xAA32`; also inside 0x9B21 | 200 cases, a remembered target of either side or none |
| 0x9B21 the player's menu | exec | menu / `The_player_menu_matches_0x9B21_and_0x9E6D` | 400 cases: the key dispatch M V A U C T Q D, Alt-M (both '2' and the extended 0x32), space, Alt-Q, filtered arrows / letters on no entry; which sub-routine runs, its done, the AI after Quick, records, combat records, DS:6E30. Not scripted: Alt-X (`por_altx_oracle.py`) and a begun spell (+0 > 0, the cast oracles) |
| 0x9E6D the main menu | exec | same | trigger 0x0F, the entry line (902 lines compared with `FightMenu.Entries`), the keypad filter (CS:0x626) and the exit set (CS:0x646) |
| 0xA64C Done menu | exec | done / `The_Done_and_Speed_menus_match_0xA64C_and_0xA8FD` | 400 cases: the line (Guard by START 0x39A3 / 0x39E6, Bandage by 0xA806), Guard (START 0x3226), Delay, Quit, Bandage, Speed, Exit; done, records, combat records |
| 0xA8FD Speed menu | exec | same | Slower / Faster lines by DS:49E2, the speed after |
| START 0x3226 Guard | exec (caller) | `por_ai_oracle.py` finish / `AiUnitProgramTests.Finish_matches_0xBB0F`; done (Done's Guard) | run untrapped inside 0xBB0F and 0xA64C; combat +3 / +7 and the result compared |
| 0xADC3 AI turn undead | exec | `por_spell_oracle.py` turn cases with `ai` (90 cases, 33 turned) / `FightSpellsProgramTests` | copies of the turn cases with the tried flag or a cleric level ≤ 0 mixed in; `MonsterAi.TryTurnUndead`'s result and the turn's state |
| 0x2BB39 to-hit (Kd path) | exec | hits / `The_to_hit_matches_0x2BB39` | 400 cases, trigger-0x10 effects run; result, records, effects, RandSeed. DS:6822 is not compared (Core keeps the roll inside `EffectHandlers`) |
| 0x27AA9 spell routine 0 (camp target pick) | exec | campPick / `The_camp_target_pick_matches_0x27AA9` | 400 cases: DS:6DB5, the pick's starting member, DS:6C94 / 6C95, done (`CampCast.Pick` made internal) |
| 0x161CD handler 73 (rake) | exec | `por_handler_oracle.py` call (own seed, 200 cases) / `HandlerCallProgramTests` | MakeAttack 0x1407F run whole on both sides |
| 0x16281 handler 74 (hold) | exec | same (200 cases) | see the oracle notes |
| 0x6AA5 after combat | exec | `por_after_oracle.py` / `AfterCombatProgramTests.After_combat_matches_0x6AA5` | 500 cases, as `EncounterHost.AfterCombatStep`: the steps (NPC share, summary, loot), the list left, records, current member, pool, the treasure list the loot sees, DS:49FF / 84DA / 84D6, the VM cells cleared, RandSeed |
| 0x5A47 after-combat results | exec (caller) | same | every branch: fled, defeated, won, duel |
| 0x557E experience share | exec (caller) | same | the mirror duel's 100 × level, coins into the pool, item copies (1d10 ≤ 3, eight at most), the division |
| 0x672A monster removal | exec (caller) | same | |
| 0x6866 NPC share | exec (caller) | same | its key wait (0x2CC8C) trapped and logged |
| 0x4636 temple pay question | exec | `por_shop_oracle.py` pay / `ShopProgramTests.The_temple_pay_question_matches_0x4636` | 500 cases: answer, record, pool, the not-enough message (`Money.Pay`, narrow) |
| 0x7035 Buy | exec | buy / `ShopProgramTests.Buy_matches_0x7035` | 400 cases, the page 0x6D04 scripted, the copy step 0x6F0D run; record, items, pool, stock, messages |
| 0xA1E6 Move | left | | not reached this session (runnable: the move keys through 0x2CC8C, 0x12F0D / 0x130AD for real) |
| 0xA54C attack by moving | left | | not reached (runnable inside 0xA1E6) |
| 0xABCF AI turn | left | | not reached (its units 0xAFA4, 0xB105, 0xBB0F, 0xBC97 are exec; a run with them trapped would compare the order) |
| 0xB6FC move and attack | left | | not reached |
| 0xBF8A ready the best weapon | left | | not reached (the s53 decision 6 case needs 0x2250A trapped on a nil item) |
| 0xB3B2 one step | left | | not reached |
| 0xBB81 AI key check | left | | not reached (keys through the trapped GetKey) |
| 0xE402 fight start | left | | not reached (callees 0xCDE1, 0xD785, 0xCE75, 0xDFC6 are exec) |
| 0xD8B2 combat records | left | | not reached (GetMem from the arena, then `FightPlacement.InitRecords`) |
| 0xD815 arena header | left | | not reached |
| 0x31A8E tile set loader | N candidate | | it reads a tile block through the DAX loader (START segment 0464) and copies count × size bytes into DS:5E52; the importer and the module's art replace both |
| 0x25974 coin take | left | | not reached (menus scripted as `loot_take` does) |
| 0x5E94 summary | left | | trapped in the after-combat oracle (its share argument is compared); its own text choice not run |
| 0x5280 temple menu, 0x4F4E heal list, 0x458A cure anyway, 0x7212 shop menu, 0x6D04 Buy's page | left | | not reached (menus in the Client's `VenueScreens`: a Client.Tests comparison) |

## Ledger entries (per oracle)

Addresses: `O:` GAME.OVR offsets, `S:` START offsets (seg × 16 + off).

### `tools/scripts/por_fight_oracle.py` (new)
- Roots: O:9881, O:AA32, O:A806, O:2BB39, O:27AA9, O:A64C, O:9B21; S:2F7B (set-up).
- Run untrapped inside them: O:99FD, O:A087, O:9938, O:127FB, O:1351E, O:1364D, O:1291E, O:15074, O:2B1E4, O:2AEEA (and
  the handlers it calls), O:2B9D1, O:2BCCD, O:9E6D, O:A8FD, S:3226, S:31D7, S:39A3, S:39E6.
- Traps of the base (`por_spell_oracle.py` Oracle, `por_round_oracle.py` RoundOracle): S:228C, S:2B8B, S:2233,
  S:257E, S:25C9, S:7E4E, S:2383, S:1758 (logged), S:8C85, S:8BBC, S:1583, S:B1BF, S:B1D4, S:3AF7, S:6192; O:310D0,
  O:32123, O:2AA87, O:3154B, O:2CFCA, O:319D2 (logged), O:30C65, O:1407F, O:31321 / O:31349 / O:317E1 (outside map mode
  only); O:2AEEA and O:2B1E4 are hooked to log and then run.
- Own traps: O:E402, O:9807, O:241A1 (logged), O:2D9A0 (scripted), O:30A0F, O:ABCF and O:9B21 (the fight's scripted
  controllers), markers without a stub at O:98BA, O:A134, O:A888; campPick S:37E8 (scripted), S:27D9; done and menu
  O:2CC8C (scripted); menu O:A1E6, O:21AED, O:15D53, O:21F32, O:14C0F, O:A64C (scripted done), O:13965, O:ABCF,
  O:1638E, O:27C38 (logged), S:3728 (logged), S:8A94, S:A69C, marker O:9B9E (the menu's own fresh oracle has no trap
  on O:9B21).
- Outputs compared (direct credit): O:9881, O:99FD, O:A087, O:A806, O:AA32, O:2BB39, O:27AA9, O:A64C, O:A8FD,
  O:9B21, O:9E6D, S:3226.

### `tools/scripts/por_after_oracle.py` (new)
- Root: O:6AA5. Untrapped inside: O:5A47, O:557E, O:58D3, O:1CC10, O:672A, O:6866, S:0FE2, the long arithmetic.
- Traps: the spell oracle's base list above, plus O:5E94 (share logged), O:644B (logged with the treasure list),
  S:41F8, S:77F8, S:7C85, S:8AE0, S:7CCF, S:8AB2, O:2CC8C (the NPC share's key wait, logged).
- Compared: O:6AA5, O:5A47, O:557E, O:672A, O:6866.

### `tools/scripts/por_shop_oracle.py` (new)
- Roots: O:4636, O:7035. Untrapped inside: O:6F0D (copy step), the money routines it and the pay question call
  (character gold, pool total, the two payers), START 0x1758 (stat recalculation, run), START 0x1C13.
- Traps: `por_trade_oracle.py` TradeOracle's S:B1BF, S:B1D4, S:2233 (counted), S:27D9, S:37E8; own O:2D9A0 (scripted),
  S:77F8, S:2383, S:228C, O:6D04 (scripted).
- Compared: O:4636, O:7035.

### `tools/scripts/por_handler_oracle.py` (s64 addition)
- The 'call' cases for handlers 73 and 74 through O:2AEEA (roots O:161CD, O:16281 via the table), with their own seed
  after the others (the earlier cases are unchanged); the 'call' trap list as before. Compared: O:161CD, O:16281.

### `tools/scripts/por_spell_oracle.py` (s64 addition)
- Root O:ADC3 on copies of the turn cases (O:13965 and O:13B4C run inside); the trap list as before. Compared: O:ADC3.

## Differences found

No difference in the engine's rules: every compared case matched once the oracles were set up right. Test seams
added: `FightMenu.SubRoutine` (internal; replaces the sub-routine call of Move, View, Aim, Use, Cast, Turn and Done,
as the oracle's traps do) and `CampCast.Pick` made internal. `HandlerCallProgramTests` now sets `Fight.Recalculate` to
nothing (START 0x1758 is trapped in the oracle; MakeAttack's recalculation had rebuilt the hands byte).

Oracle notes:
- Ghidra's parameter order is the reverse of the push order (param_1 is pushed last): 0x4636 takes (text, price), the
  page 0x6D04 (var position, var list, var item, var key) with the key pushed first.
- Handlers 73 / 74 call MakeAttack, which reads the THAC0 cells $6E70 / $6E71 (DS:49D6 + 0x6E0) and indexes
  DS:6822 + attack phase (0x13EED): the cases give them a zeroed VM zone, an attack phase of 1 or 2 and DS:49F3 = 5
  (they run in fights only). A defender they drop goes through 0x3154B, which the oracle traps (drawing); the spell,
  movement and guard bytes it clears are not compared for that creature.

## Questions for the user

None.
