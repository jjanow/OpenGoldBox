# s64 lane U: the venue menu loops, the heal list, the stock page and the camp Cast menu

One new oracle, `tools/scripts/por_venuemenu_oracle.py` (fixture `program-v1.3/venue_menus.json`), and one Client test
class, `tests/GoldBox.Client.Tests/VenueMenuProgramTests.cs` (4 tests). Each section runs on a fresh program copy.

| routine | status | oracle / test | note |
|---|---|---|---|
| 0x5280 temple (menu loop) | exec | `por_venuemenu_oracle.py` temple / `The_temple_and_shop_loops_match_0x5280_and_0x7212_with_the_heal_list_0x4F4E` | 400 cases (parties of 1–6): the program's keys (every hotkey of the line; extended F8, Shift-F3, Shift-F1, Del, F7, Home, End, Up, Down; E at the end) go to `VenueScreens.Temple` through its own menu request (hotkeys, member letters, `ExtendedKeys`); sub-routines replaced by the new seam `TradeContext.SubRoutine`. Compared in order: the pool cleared on entry, each menu line with the current member, each sub-routine with the current member, the pool the trapped Pool / Take / Share leave, the loop's redraws and party lists, the exit question's texts (and the second text's colour), its answer and the box blanked after a Yes, the heal list's pages; then the current member and the pool. One difference fixed (F8, below) |
| 0x7212 shop (menu loop) | exec | same oracle (shop) / same test | 400 cases, as the temple, with Buy (0x7035) trapped; the naming pass over the stock (START 0x0FE2) counted, not compared (the Client names on demand) |
| 0x4F4E heal list | exec | run inside the temple root / same test | 210 entries, 514 pages: rows (the program's names), the position word passed in (0 on every entry: the residue of the menu call's pushed 0, as the spec says), the title (name and question), the words; keys H / Return with a row, Return on the 10th row, 0; the entry dispatched (all nine) with the current member, against `VenueScreens.HealList` with `Heal` replaced by the seam |
| 0x458A cure anyway | exec | `por_venuemenu_oracle.py` cureAnyway / `The_cure_anyway_question_matches_0x458A` | 300 cases through the six entries that test a condition (0x47C0, 0x4864, 0x4CC8, 0x4A87, 0x4DB1, 0x4E9F) run for real on characters with or without it: 0x458A's member text (START 0x16EC: text, the member, row 0, no pause; 296 asked), its question and colours (13 / 10 / 15), Y / N, and whether the pay question follows, against `VenueScreens.Heal` (made internal) |
| 0x6D04 Buy's page | exec | `por_venuemenu_oracle.py` page / `The_stock_page_matches_0x6D04` | 300 direct calls on stocks of 1–24 items (cached names of 0–40 characters, values incl. 0): the rows the page hands the list routine, value 0 made 1 (582 items), the window (title, colour, (1, 1)–(38, 22)), the list's window (1, 4)–(38, 22), flag 1, prompt and word, the position passed through, and the item / key / position handed back, against `VenueScreens.PriceRow`, `ItemPage` and `ShopRules.PriceStock`; the names rebuilt after (START 0x0FE2 once per item) counted |
| 0x17CD2 camp Cast menu | exec | `por_venuemenu_oracle.py` campCast / `The_camp_cast_menu_matches_0x17CD2` | 300 cases: the check (argument 1) refused or allowed, pages with a spell, none, or an empty list, up to 4 casts. Compared: the check, page and cast order (cast 0x27C38(spell, 0, 1) on the current member), the frame and box before each cast, the no-spells message (text, row 10, pause), the end redraw only after a list or a cast, DS:6DB5 cleared; the page's position word −1 on every call. Against `CampScreens.CastMenu` with three new seams (`CampContext.CastCheck`, `CastPage`, `CastSpell`) |

## Ledger entries (per oracle section)

Addresses: `O:` GAME.OVR offsets, `S:` START offsets as linear seg × 16 + off. Base traps of every section
(`por_venue_oracle.py` VenueOracle on `por_spell_oracle.py` Oracle): S:228C, S:2B8B, S:2233, S:257E, S:25C9, S:7E4E,
S:2383, S:1758, S:8C85, S:8BBC, S:1583, S:B1BF (GetMem from the arena), S:B1D4, S:3AF7, S:0FE2 (counted), S:77F8,
S:4047; O:310D0, O:32123, O:2AA87, O:3154B, O:2CFCA, O:319D2, O:458A, O:4636, O:2D9A0; O:31321 / O:31349 / O:317E1
(answer only outside map mode). The sections' own traps below replace the base's on the same address.

### temple / shop (roots O:5280, O:7212)
- Untrapped inside: O:4F4E (heal list, logged on entry, then runs), O:2663B (appraiser, logged on entry, then runs;
  its menu answered E), O:23819 (party selection), O:25C07 (pool test), O:2DA0F / O:2DAC2 (the heal list's list build
  and free), S:C628, S:BAA5, the string routines.
- Own traps: O:2CC8C (scripted, logged), O:21AED, O:25974, O:25191 (puts made-up money in DS:67F4), O:252C3 (empties
  it), O:7035, O:47C0, O:4864, O:4978, O:4CC8, O:4A87, O:4DB1, O:4E9F (the heal entries, logged with the row), O:8B57
  (scripted 0 / 1, logged), O:2D669 (scripted, logged); S:77F8 (logged), S:7E63, S:3379, S:1307, S:41F8 (logged),
  S:76B6 (logged: the heal title), S:23B6. Base O:458A / O:4636 / O:2D9A0 not reached (the entries are trapped).
  Run-only markers: the return addresses of the calls to O:4F4E, O:2663B and O:23819 are hooked; they only end the
  tag (nothing is changed).
- Compared (direct credit): O:5280, O:7212, O:4F4E. Through them (credited elsewhere): O:23819, O:25C07, O:2663B's
  redraw flag.

### cureAnyway (roots O:47C0, O:4864, O:4CC8, O:4A87, O:4DB1, O:4E9F)
- Untrapped inside: O:458A and the entries' condition tests (the effect removal after payment is not reached: the pay
  question answers No).
- Own traps: S:228C (logged), S:2383 (logged), O:2D9A0 (scripted Y / N, logged with prompt and colours), O:4636
  (logged, answers No); the base list otherwise.
- Compared (direct credit): O:458A. (The entries' effects are not compared here: the pay question answers No; they are
  exec under `por_venue_oracle.py` templeEntries.)

### page (root O:6D04)
- Untrapped inside: S:BAA5, S:C2E6 (Str), the string routines.
- Own traps: O:2D669 (scripted, logged), S:41F8 (logged), S:0FE2 (counted); the base list otherwise.
- Compared (direct credit): O:6D04.

### campCast (root O:17CD2)
- Own traps: O:17B9D (scripted 0 / 1, logged), O:239D6 (scripted, logged), O:27C38 (logged), S:228C (logged), S:3F10,
  S:4047, S:3379 (logged); the base list otherwise.
- Compared (direct credit): O:17CD2.

## Differences found and fixed

- `src/GoldBox.Client/Play/VenueScreens.cs:206`, `:35`, `:219` (0x5280): in the temple F8 (extended 0x42, B) passes the
  loop's B / T redraw test after the dispatch (0x5471, the redraw call at 0x5479) (shared with the shop), so the program draws the screen again and does
  nothing else; the Client ignored the key. Under the s53 rule (keys the Client gives no meaning act as the program)
  the temple's extended-key map now answers B with an off-line "REDRAW" that calls `VenueRedrawn`. Seen in the
  oracle's run (39 F8 keys in the temple); `VenueTests.Venue_extended_keys_follow_the_s53_rule` updated.
- Test seams: `TradeContext.SubRoutine` (internal; replaces the sub-routine call of Buy, View, Take, Pool, Share,
  Appraise and each heal entry, the code around it still runs), `CampContext.CastCheck` / `CastPage` / `CastSpell`
  (internal; the check, the spell page and the cast of the Cast menu), `VenueScreens.Heal` made internal.
- Specs: shop-format.md (F8 in the temple; the emulation run of the loops, the heal list, 0x458A and 0x6D04),
  camp.md (Cast under emulation).

Not compared, by decision or as invisible:
- Escape (key 0) and Return (13) in the temple and shop menus: the program makes a pass that runs nothing; the Client's
  Cancel / Confirm keep their meaning (Exit, the lit word): the s50 hybrid rule (shop-format.md "Party selection").
  Not scripted.
- The heal list's end draws the party list (START 0x1307) and the loop draws it again; the Client draws it once.
- 0x458A blanks rows 18–22 (START 0x2383) after its question; the Client leaves the text until the price text or the
  heal list's next page replaces it (the program's next pass blanks the box too).
- The temple's second exit text passes the clear flag 1 (s48 decision, fixed in the Client): only its text and colour
  are compared.
- DS:49F3 := 1 and DS:6DC0 := 0 on entry (checked in the program's results only: the Client keeps neither; the "pooled"
  byte DS:6DC0 is only `ShopRules.PoolMoney`'s return value there).

## Questions for the user

None.

## Tests

`VenueMenuProgramTests` (4) pass. Whole Client suite: 622 passed.
