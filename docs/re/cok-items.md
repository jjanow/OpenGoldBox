# CoK items, shops and money rules (v1.2, GAME.OVR)

Read in s219 (G6 lane H) from CoK v1.2 `GAME.OVR` by disassembly. Addresses are `tpov_UNIT:OFFSET`; DS = 0xBC6;
the current character is the far pointer DS:6096. Record offsets are CoK's (409-byte record, `CreatureLayout.Cok`);
item offsets are the 63-byte item record shared with Curse. Unknowns are `[?]`.

## 1. Ready / unready (`tpov_00a8:1ea7`; strings at `:1e41`, the ledger row `:1e49` is inside them)

C#: `CokItems.Ready`; oracle `tools/scripts/cok_ready_oracle.py`, test `CokItemsProgramTests` (600 cases).

The item is readied when its byte +0x34 is not 0.
- **Readied:** cursed (+0x36 ≠ 0) shows "It's Cursed" and nothing changes. Otherwise +0x34 := 0, and for a magic
  kind (+0x3E above 0x7F) the item handler (section 2) runs with readied = 0.
- **Not readied:** a refusal code is computed by seven tests in this order. **Each failing test overwrites the
  code, so the last failing test wins** (the class test, last, beats every other):
  1. 3 when hands 0x17B + the type's hands (ITEMS byte 1, DS:5887 + 16·type) is above 2.
  2. 2 when the type's slot (ITEMS byte 0, DS:5886 + 16·type) is 0..8 and that slot is taken, or the slot is 9 and the
     second ring slot 10 is taken (the message names slot 9's item).
  3. 4 for type 0x27, unless robe 0x5E = 1 (White) with item +0x35 bit 0x20, or robe 2 (Red) with bit 0x10.
  4. 5 for type 0x43 when race 0x5A ≠ 5 (kender).
  5. 2 for type 0x1E (arrows) when slot 11 is taken (names slot 11).
  6. 2 for type 0x0C (bolts) when slot 12 is taken (names slot 12).
  7. 1 when the type's class bits (ITEMS byte 13, DS:5893 + 16·type) AND the usability mask 0x11A is 0.
- Code 0: +0x34 := 1 and, for a magic kind, the handler with readied = 1.
- Messages: 1 "Wrong Class"; 2 "already using " + the name of the item in the slot (named through
  `tpov_00e6:0488`); 3 "Your hands are full!", which is not shown in a fight (DS:4B49 = 5) for a computer-controlled
  character (0x18B ≠ 0); 4 "Wrong Magical Order"; 5 "Usable Only By Kender".
- Slots come from the 13 far pointers at 0x147 + 4k, as the last stat pass set them. C# `CokItems.Equipment` reuses
  Curse's placement with CoK's arrow and bolt types; CoK's stat pass in `tpov_00e6` was not re-read `[?]`.
- The program does not bound the type: a type of 0x80 or above reads past the 128-row table (DS:5886 + 0x800) into
  other data. The oracle draws types below 0x80 (with a sweep of all 128); `CokItems.Ready` reads whatever the
  caller's `table` returns, and a host must refuse such a type (none exists in the game's items `[?]`).
- `docs/re/cok-records.md` lists the same refusals by message; the order above is the program's priority.

## 2. The item handler (`tpov_00a8:1d96`, SotSB `tpov_0100:1a23` variant)

C#: `CokItems.Handler` through `ICokItemsCalls`; covered by the same oracle. The case is the item's kind +0x3E
AND 0x7F:
- 0 and 2: DS:713C := 1, then the item's effect `tpov_00db:01a8`(id = the whole kind byte, the record, the item,
  removed = not readied).
- 3 and 5: the Strength recount `tpov_00db:1743`(0).
- 9, only when unreadied: effect 0x17 is removed (`tpov_00db:01e9`).
- Every other kind does nothing. The magic-user slot cases of Curse and SotSB are gone.

## 3. Sell (`tpov_00a8:2822`)

C#: `CokShop.SellPrice`, `CokShop.Sell`; oracle `tools/scripts/cok_sell_oracle.py`, test `CokShopProgramTests`
(400 cases).

- **Price:** value word +0x3A / 2. When the count +0x39 is above 1: count × that (16-bit) / 20. The program's
  "count × price" branch for arrows and bolts tests type = 0x1E **and** type = 0x0C, so it can never run. This is
  Curse's `ShopRules.SellPrice`.
- **Flow:** the item is named (`tpov_00e6:0488`). A box (root:56bc, at 1, 21, 38, 22, colour 14) shows "I'll give you
  N steel pieces for your NAME". "Is It a Deal? " is asked through `tpov_00fd:177f`(13, 10, 15).
- **On 'Y':** "Sold!" is shown and the item is removed (`tpov_00e6:1697`). Then comes the overload check (section 4)
  for the price:
  - Overloaded: "Overloaded.  Money will be put in pool." If the room left is above the price, all of it goes to
    steel 0xF3. Otherwise the room goes to steel and price − room goes to the pool's steel DS:6B1C (32-bit).
  - Not overloaded: the price goes to steel 0xF3.
  - The weight word is not changed.
- The box is cleared by root:1a66(1, 21, 38, 22).
- **Difference from Curse:** Curse pays price/5 platinum and price mod 5 gold. CoK pays the whole price in one coin,
  steel.

## 4. Money (`tpov_00b3`)

CoK has five coin words at record 0xEB..0xF3; the fifth, 0xF3, is steel. The pool has five dwords at DS:6B0C;
steel is DS:6B1C. The weight word is 0x17D.

- `:0019` carry limit: `tpov_00e6:153b`(record) + 1500, a word (`CokShop.CarryLimit`). The `:153b` strength
  allowance was not re-read `[?]`.
- `:0039` / `:0053`: weight 0x17D −= / += the amount.
- `:006d` overload check (record, amount, var room) (`CokShop.Overloaded`): it is overloaded when weight + amount
  (a word) is above the limit. The room is limit − weight, or 0 when the weight is already above the limit. Curse's
  0x24CA6 wraps that subtraction; CoK does not. Covered by the Sell oracle.
- `:00d3` money value (`CokShop.PoolSteelTotal`): the sum over the five coin dwords of an array (`root:ae58`
  copies 0x1C bytes from the argument), each times the coin's worth DS:0F46 + 4k = {1, 5, 10, 25, 50}, divided by
  DS:0F56 = 50 (32-bit products and sum, signed division), in steel. Under emulation: CokTempleProgramTests (100
  cases).
- `tpov_00a8:3424` the character's money (`CokShop.CharacterSteel`): the same over the five coin words 0xEB..0xF3,
  returned in DX:AX; the temple and Buy keep AX only (a character can't carry more than 65535 steel's worth).
- `:0155` (amount): the coin words 0xEB..0xF1 := 0, steel 0xF3 := amount (`CokShop.SetSteel`).
- `:018f` (amount): pool dwords DS:6B0C..6B18 := 0, steel DS:6B1C := amount (`CokShop.SetPoolSteel`).
- `:01f2` add steel (amount) (`CokShop.AddSteel`):
  - Overloaded: "Overloaded.  Money will be put in pool." (strings at `:01ca`), then root:5d5b / root:659c. The
    room goes to steel and to the weight; amount − room goes to the pool's steel.
  - Otherwise the amount goes to steel and to the weight.
- `:1917` is not a routine: it is the end of the appraiser's strings ("...Jewel is Valued at"), just before
  `:1929`.

## 5. `tpov_00a8` stubs

- `:3652` and `:3665` take a far pointer and return 0.
- `:3678` and `:3684` take a far pointer and do nothing.
- Their SotSB partners (`tpov_00e1:0000`, `tpov_0100:41a1`) have bodies; in CoK the features are cut. Callers not
  traced `[?]`.

## 6. Not read in s219

- `tpov_00a8:0736`, `:36cc`.
- Shop `tpov_004a:07da`.
- Id `tpov_00a8:2a59`: read and ported in s221 (section 12); Halve `:2234` and Join `:22e4` are read in section 9 and ported (section 11).
- Treasure `tpov_00b3:1005` / `:1039`.
- Coin row parser `:0b95`, take `:0a81` / `:0d01`.
- The class recalculation and item usability in `tpov_00f7`.

See docs/plan/lanes/s219-H.md and docs/plan/lanes/s219-H2.md for the list.

## 7. Temple heal entries (`tpov_0044`)

`CokTemple` (calls out through `ICokTempleCalls`); under emulation `tools/scripts/cok_temple_oracle.py`,
CokTempleProgramTests (400 cures). The shape is Curse's (`CotabVenues`) on CoK's record; prices are half of Curse's,
in steel.

- `:0045` cure anyway: the member's text `tpov_00e6:1883`(0, ...), the yes / no `tpov_00fd:177f`, the box cleared
  `tpov_00e6:196a`.
- `:00f2` pay (price): the price box root:56bc, yes / no; on yes `CokShop.Pay`: the character pays when the low word
  of `tpov_00a8:3424` covers the price (`tpov_00b3:0155`(total − price)); else the pool unless its total
  (`tpov_00b3:00d3`) is below 0x10000 and negative or below the price (then the not-enough-money message
  `tpov_00e6:1827` and no); the pool keeps a word (`tpov_00b3:018f`). Paid: box cleared, member text (1, ...).
- Prices: blindness 500, disease 500, cure light 50, serious 175, critical 300, heal 2500, poison 500, raise dead
  2750, remove curse 1750, stone to flesh 1000.
- `:027f` blindness: needs effect 0x21 (`tpov_00e6:2447`), else `:0045`; paid: 0x21 removed (`tpov_00db:01e9`, no lock).
- `:0323` disease: any of DS:01C6..01CB = 1F 22 2B 2C 32 39; paid: the lock DS:6B38 = 1, the six removed,
  `tpov_00db:1743`(0), lock 0.
- `:044c`(1..4): no condition test. 1: 1d8, 2: 2d8 + 1, 3: 3d8 + 3 (`tpov_00db:1216`(sides, count)), healed by
  `tpov_00db:21ea`(0, n, member). 4 (Heal): d = 1d4, n = 0 when max HP 0x62 < HP 0x197 + d, else max − HP − d;
  then 0x21, the six diseases (no lock) and 0x44 removed, `:1743`(1), `:1743`(2).
- `:0688` raise dead: possible when status 0x188 is 6 or 1 and race 0x5A (signed) is 2 or more; else the text (its
  own for the race) and the cure-anyway question. Paid and possible: lock, 0x20 and 0x37 removed, unlock; HP 1,
  status 0, in play 0x189 = 1; Constitution 0x19 − 1 when above 0; max HP lowered by Curse's rule on CoK's offsets
  (rolled HP 0x11B, levels 0xF9..0x100, 0xD7).
- `:0924` poison: needs 0x37; paid and present: HP 1 when 0, lock, 0x37, 0x16, 0x0F removed, unlock, in play 1,
  status 0.
- `:0a44` remove curse: needs an item with 0x36 set, else effect 0x24; paid: DS:6FEB = the member,
  `tpov_00ba:35f5` (the spell).
- `:0b32` stone to flesh: needs status 7; paid: status 0, in play 1, HP 1.
- `:0be1` the heal list (10 rows, row 10 or key 0 leaves) and `:0ea9` the temple loop (H heal list or
  `tpov_00a8:3334`(0x48), V, T `tpov_00b3:0d01`, P `tpov_00b3:0511` / `:3334`(0x50), S `tpov_00b3:063a`, A appraise
  `tpov_00b3:1929`, E exit) were read, not ported.
- Original bugs fixed (docs/re/original-bugs.md): Heal removes the diseases without the lock; the pool's total
  after paying is cut to 16 bits.
- Strings (tpov_0044 CS): 00A8 " will only cost ", 00B9 " steel pieces.", 00C8 "pay for cure ", 00D6 "Not
  enough money." (Curse's wording), 00E8 "is cured.", 065F "cannot be raised" (Raise Dead's race text), 0670 "is not
  dead.". There is no CoK text catalog `[?]`: the Client shows its own defaults (`Msg.CokSteelPieces`,
  `Msg.CokCannotBeRaised`) for the steel price and the race text.
- `tpov_00ba:35f5` (remove curse, the spell) against Curse's `tpov_00c2:3605`: the same code. Effect 0x24 goes through
  `tpov_00db:14b7` (member text on row 10, pause, removed); otherwise the first cursed item (0x36) is unreadied
  (0x34 := 0), and for a kind 0x3E above 0x7F DS:713C := 1 and the item handler `tpov_00db:01a8` runs; then the
  recalculation `tpov_00db:1743` over 0..5. The Client keeps `CotabVenues.RemoveCurse` (item fields and effects only;
  its recalculation is CoK's) (s221 E2).
- `tpov_00db:21ea` (the heal) against Curse's `23d5`: an unconscious member outside a fight (DGROUP_4b49 ≠ 5) gets
  status 0 and in play 1 inline where Curse calls handler 0x4E; the byte add wraps the same way (fixed: int HP).
  Ported s221 lane D as `EffectHandlers.CokRestoreHitPoints` (int amount); the Client's temple calls it with no cap.
- Repair (the 1992 shell's party-wide repair, `CokTemple.Repair`, s221 E2): per member, without questions or prices:
  blindness `:027f`, the six diseases `:0323`, poison `:0924`, raise dead `:0688` (dead and race 2 or more), stone to
  flesh `:0b32`; then HP := max HP (int HP) where `RepairRule.RestoresHp`, and an unconscious member (4) status 0, in
  play 1. PoD's Restoration step has no CoK entry `[?]`.

## 8. Buy (`tpov_004a:0484`, copy `:034c`, list `:004e`)

`CokShop.ClassPrice` / `ListPrice` / `BuyPrice` / `Buy`; under emulation `tools/scripts/cok_buy_oracle.py`,
CokShopBuyProgramTests (400 cases).

- Price by the shop's class (word at far DS:4B2C + 0x6DA) from value 0x3A: 1 → >> 4, 2 → >> 3, 4 → >> 2, 8 → >> 1,
  16 → value, 32 → << 1, 64 → << 2, 128 → << 3. The list `:004e` first sets a value 0 to 1 and, for other classes,
  shows the value; Buy then charges an uninitialized local (original bug; we charge what the list shows).
- The character pays when the low word of its total covers the price, else the pool (the temple's test, then the
  not-enough-money message `:0472`). Before paying, `:034c`: the carry check `tpov_00a8:32b0` (refused: its message,
  nothing paid), else a 0x3F-byte copy appended at the end of the list 0x143 (next cleared) and `tpov_00e6:0d20`.
  Then `tpov_00b3:0155` / `:018f` and the bought message (two wordings by the count 0x39, zero or not).

## 9. Halve, Join, Appraise (read s219, ported s221: section 11)

- Halve `tpov_00a8:2234`: half = count 0x39 >> 1; 0 gives a message; else a copy with count half, readied 0x34 = 0,
  inserted after the item, the item keeps count − half. Join `:22e4` merges matching items (0x2E..0x33, 0x36, word
  0x37, 0x3C < 2 ...) up to 255.
- Appraise `tpov_00b3:1929`: no gems 0xF5 and no jewelry 0xF7 gives a message. G: gems − 1, 1d100: 1–25 → 5,
  26–50 → 25, 51–70 → 50, 71–90 → 250, 91–99 → 500, 100 → 2500. J: jewelry − 1, 1d100: 1–10 → 50 + R(450), 11–20 →
  100 + R(500), 21–40 → 150 + R(750), 41–50 → 250 + R(1250), 51–70 → 500 + R(2500), 71–90 → 1000 + R(3000),
  91–100 → 1000 + R(5000) (R: root:b5d9 `[?]` its range). Keep (K) when not overloaded by 1 (`:006d`) and fewer than
  16 items 0x142: a new item 0x2E = 0x2F, 0x31 = 0x7A gem / 0x7B jewel, value 0x3A, word 0x37 = 1; else
  `:01f2`(value). `tpov_00e6:0d20` after each.

## 10. Ability recount (`tpov_00db:1743`, helpers `:15db`, `:1543`, `:1628`)

`tpov_00db:1743(ability, creature)` is SotSB's `tpov_0145:16c0` on CoK's 409-byte record. It starts from the
permanent ability (rec 0x10 + 2·ability) and, for Strength, the permanent exceptional byte; every readied item (+0x34)
with kind +0x3E above 0x80 adds by kind & 0x7F and power +0x3D:
- Strength: kind 3 gives 18/100; kind 5 gives 18/100 at power 0, 18 + power at 1..6; kind 8 at power 0 gives the
  permanent value + 1 when below 18; kind 0x0D fixes Strength at 3. `:15db` keeps the better value (higher, or 18
  with a higher exceptional) after every readied magic item. Then the effects: 0x26 (added to the value below 19;
  past 18 a warrior, classes 2, 4 or 7 with a current or old level, turns the excess into exceptional points from
  the current exceptional byte rec 0x1C, ten a point, at most 100), 0x71 and 0x0C (the Strength of their code,
  `:1543`), each through `:15db`. Stored in rec 0x1C / Strength, or 3 and 0 when fixed.
- Constitution: kind 6 +1, kind 8 power 4 +1 below 18. Maximum HP (rec 0x62) = rolled HP (rec 0x11B) + the bonus
  `:1628` summed over eight classes (old levels rec 0x101 whole; current levels rec 0xF9 capped at DS:3903 =
  [10, 15, 10, 10, 11, 12, 11, 10], above the level at the class change rec 0xD7) divided by the classes with a
  current level; current HP (rec 0x197) follow the change, down to 0. Both are bytes, and the bonus is summed in a
  byte: a sum past 255 wraps in the program. The engine keeps ints (`EclCharacter.HpMax / Hp`, no cap, the wide-HP
  decision s220); `asProgram` keeps the bytes. Effect 0x3E removed below 20, added (60 minutes, 255,
  removal on) at 20 and above when missing. No class level: the program divides by zero (rule (b): nothing done).
- Intelligence and Wisdom: worked out (kind 8 power 1 / 2, kind 0x0C fixes Int at 7, kind 0x0D at 3) and never
  stored: the routine has no write for abilities 1 and 2. An original bug (s221, docs/re/original-bugs.md): the engine
  stores them as Dexterity is (the value, or the fixed one); `asProgram` keeps the program's way.
- Dexterity: kind 2 gives +4 below 7, +2 up to 13, +1 above; kind 8 power 3 +1 below 18; kind 0x0D fixes it at 3.
- Charisma: kind 6 −1, kind 8 power 5 +1 below 18, kind 10 −2; then effect 0x0E adds its value.
- Abilities past 5: nothing.
Differences from SotSB: effect 0x71 counts as a Strength code; Constitution walks eight classes with DS:3903 and its
sum starts at 0; 0x3E is added only when missing (SotSB's two bugs are not in CoK).
Code: `CokAbilities.Recalculate` (src/GoldBox.Core/Game/CokAbilities.cs). Oracle: `tools/scripts/cok_effects_oracle.py`
(fixture `effects.json`, 800 cases), `CokEffectsProgramTests.Cok_abilities_match_tpov_00db_1743`. Callers: the temple
(`VenueScreens.Cok.cs`), the item handler's Strength (`CokItemCalls.Strength`) and the Strength spells, all through
`EffectHandlers.CotabRecalculate` on a CoK engine.

## 11. Ported in s221: maker, carry check, Appraise, Halve / Join, the yell line

- Item maker `tpov_00b3:1039`: `CokTreasureMaker.Make` (src/GoldBox.Core/Game/CokTreasureMaker.cs:48). Oracle
  `tools/scripts/cok_maker_oracle.py`, `CokTreasureMakerProgramTests`. Live: the ECL treasure command
  (`EncounterHost.cs:917`, `CokEclTreasure.Run`) and MakeCokItem (`EncounterHost.cs:989-994`). The `CokItemMaker`
  seam is not bound in src (the host calls the maker itself).
- Carry check `tpov_00a8:32b0` (the ledger row `:32b0` is folded into `:3424`): `CokShop.CanCarry` (CokShop.cs:177).
  Limit = `Carrying.StrengthAllowance` + 1500; 16 or more items (0x142 > 15) refuse; else weight word 0x17D + weight
  0x37 × count 0x39 against the limit. Oracle `tools/scripts/cok_carry_oracle.py`, `CokShopCarryProgramTests`.
  Live: Buy (`VenueScreens.cs:107-108`, section 8) and the after-combat hand-back of held items
  (`AfterCombat.ReturnHeldCok`, AfterCombat.Cok.cs:111, from AfterCombat.Cotab.cs:67; `CokCanCarry` bound at
  `EncounterHost.cs:649`): an item that does not fit is lost
  (`CokEncounterHostTests.A_cok_fight_that_ends_returns_held_items_that_fit_and_loses_the_rest`).
- Appraise `tpov_00b3:1929` (with `:006d` overload, `:01f2` steel): `CokShop.Appraise` (CokShop.cs:254). Oracle
  `tools/scripts/cok_items_oracle.py`, `CokItemScreensProgramTests.Appraise_matches_the_program`. Live: the Client
  shop's CoK branch (`Trading.cs:514-521`). The empty-pack loss is fixed (docs/re/original-bugs.md;
  `A_gem_kept_with_an_empty_pack_is_not_lost`).
- Halve `tpov_00a8:2234` / Join `:22e4`: `FightItemScreens.Halve` / `Join` (FightItemScreens.cs:352, 373).
  `CokItemScreensProgramTests.Halve_matches_the_program`, `Join_matches_the_program`. Live: the item screen
  (`CharacterView.cs:426` Join, `:467` → `:660/662` Halve).
- Yell `tpov_00db:0023`: `Fight.CokYell` adds effect 0x5B (minutes 0, param 0xFF) through
  `EffectHandlers.AddEffectWithMessage` to each target that fails; the display hook `Fight.CokYelled` is bound in
  `CombatPlayer.cs:421` and shows "wants to kill " + the yeller (tpov_00db CS:0014, GAME.OVR 0x33FBF, a 14-byte
  Pascal string; `CokTextCatalog` key `CombatMsg.CokWantsToKill`). Live: the fight menu (`FightMenu.cs:479-481`).
  Test `CokYellTests.A_kit_fight_yell_adds_effect_0x5B_and_calls_the_display_hook`. Frames and timing of the line are
  not compared with the program `[?]`.

## 12. Id (`tpov_00a8:2a59`; its strings `:29ce..:2a58`, the ledger row `:2a2b` is inside them)

C#: `CokShop.Identify` (src/GoldBox.Core/Game/CokShop.K2.cs), called by the Client's Items page
(`CharacterView.IdentifyOnPage` when `CokItemRules`); oracle `tools/scripts/cok_identify_oracle.py`, test
`CokShopIdentifyProgramTests` (400 cases). Arguments: the item (far), a var flag (far).

- The item is named (`tpov_00e6:0488`), the box (root:56bc at 1, 21, 38, 22, colour 14) shows the 100-steel offer
  and the item, then the deal question (`tpov_00fd:177f`(13, 10, 15)). Anything but 'Y': the box is cleared
  (root:1a66) and nothing else happens.
- **Payment (on 'Y'):** the character's steel total `tpov_00a8:3424` (DX:AX, compared as a signed longint, unlike Buy
  and the temple, which keep AX) at least 100: `tpov_00b3:0155`(low word of total − 100). Else the pool's total
  `tpov_00b3:00d3` (signed) at least 100: `tpov_00b3:018f`(low word of total − 100) (the 16-bit bug of section 7,
  fixed). Else the no-money message through `tpov_00e6:1827`, nothing else.
- **Paid:** item byte +0x35 AND 7 = 0: the box shows the nothing-new line and the item. Else +0x35 AND= 0xF8 (the
  bits above stay), the item is named again and the box shows the looks-like line and its new name; the var flag := 1.
  Then root:b4b, and the box is cleared.
- **Difference from Curse / PoR:** 100 steel instead of 200 gold; only the three low bits of +0x35 are the identify
  bits (PoR / Curse test and clear the whole byte).

## 13. Take (`tpov_00b3:0a81`) and the money / items check (`tpov_00b3:0fb1`)

Take(kind, amount, record): when weight + amount (word) is over the carry limit (`:006d`) the "Overloaded" message,
the redraw START 521:b4b and root 614:45c, and nothing moves. Else the amount is cut to the pool dword DS:6B0C + 4k
when above it (signed 32-bit compare), the pool loses it, the coin word +0xEB + 2k (k = 0..6, steel 0xF3, gems 0xF5,
jewelry 0xF7) and the weight word (`:0053`) gain it, both unchecked. The menu `:0d01` offers at most the pool's low
word (`:028d`). Fixed as PoR's Take (original-bugs.md "Take's maximum"): `CokShop.TakeMaximum`. `:0fb1` sets
money = any of the seven pool dwords non-zero, items = stock list head DS:6B28 non-null. Ported: `CokShop.Take`,
`CokShop.Loot`; oracle `tools/scripts/cok_take_oracle.py`, test `CokShopTakeProgramTests`.
