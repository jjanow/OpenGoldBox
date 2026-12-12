# Shops, temples and money (Pool of Radiance, DOS v1.3)

What COMBAT runs when the shop flag $6E6C or the temple flag $6DE2 is set (`combat-format.md` "Shop" / "Temple"
for the frame and menus), and the money routines they share with the loot step. Addresses are GAME.OVR file offsets
unless marked START (offsets in the unpacked `START.EXE` image). Status marks: **P** read in the program, **D** checked
against DOSBox-X, `[?]` not settled.

Code: `src/GoldBox.Core/Game/` — `Money`, `ShopRules`, `TempleRules` (pure rules; menus and texts stay with the
caller). Tests: `tests/GoldBox.Core.Tests/ShopRulesTests.cs`; DOSBox replay `TreasureShopCaptureTests`.

**DOSBox (capture `treasure_shop`)**: in a shop stocked by a random TREASURE, with the first character
holding 150 cp, 37 sp, 9 ep, 3 gp, 600 pp (3010 gold): Buy of a 2000-gold item left exactly 202 pp and nothing else;
Id of an already identified flail took 200 (162 pp left); Sell of the flail (value 3) gave 1 gp; Pool and Share
over six members gave the pool, coins and weights the model computes (remainders to the first members). **D** for
those steps. Seen as well: the weight word stayed stale after the payment (1449 with the old coins counted) and was
recomputed when the items screen was redrawn; the shop's Buy list showed 7 items with the 8th on the "Prev" page:
Buy's position word 1 with the list routine's top 1 after start-up, so the window started at the second item ("Buy"
below). Appraise is not checked in DOSBox.

**DOSBox (capture `temple`)**: Cure Blindness on a character who is not blind (cast anyway: 1000 paid, no
draw), Cure Light (1d8: 1 draw), Serious (2d8 + 1: 2 draws, capped at max HP), Critical at full HP (600 paid, 3
draws, no change) and Raise Dead on a living character without the money (nothing paid, no draw): coins, HP and
RandSeed match `TempleRules` + `Money.Pay` (`TempleCaptureTests`). The weight word stayed stale through all
payments and was recomputed when View opened. **D** for those entries and the payment.

## Money — P

- **Character money**: seven words at creature +0x88: copper, silver, electrum, gold (+0x8E), platinum (+0x90),
  gems (+0x92), jewellery (+0x94). Carried weight: word +0x102 (`character-format.md`); each coin, gem or jewel
  counts 1.
- **Pool** (DS:67F4): seven dwords in the same order (the TREASURE money operands land here too). DS:6DC0 (a data
  byte, not the VM cell $6DC0) = "the pool holds money".
- **Coin values** (DS:0D24, five dwords, in copper): 1, 10, 100, 200, 1000. Gold (DS:0D30 = 200) is the unit.
- **Gold total** of a character (0x238F8) or of the pool (0x24D31): (Σ k=0..4 coins[k] × value[k] + 100) div 200
  (longint): every coin counts, rounded half up; gems and jewellery do not count.
- **Paying** rewrites the payer's coins. Character (0x24DB9, one word argument): the five coin words := 0,
  platinum := n div 5, gold := n mod 5. Pool (0x24E0E, one word): the same on the pool dwords. So after any purchase
  the payer holds only platinum and up to 4 gold; silver and copper are gone (converted at their value). The
  weight word is **not** recomputed by these routines. The next recalculation (START 0x1758) of the payer is in
  View: its character page (0x21084) calls 0x21642, which recalculates the current character first (0x2165C), and
  the items screen (0x21F32) recalculates after every action (0x224AF). Buy's copy step recalculates before the
  payment, so after a purchase +0x102 counts the item and the old coins until View (as the two DOSBox captures above
  show).
- **Price checks**: Buy (0x7035) and the temple (0x4636) compare the price with the **low word** of the character's
  total; Identify compares the 32-bit total. The pool is compared as a signed 32-bit total. The remaining pool
  total is passed as one word (so a pool above 65,535 gold loses the excess).
- **Carrying limit** (0x24C89): START 0x1F4B (the strength allowance, `character-format.md` "Movement
  recalculation") + 1500, as a word. **Overloaded** (0x24CDD, creature, n): weight + n (16-bit sum) > limit; then
  "room" = limit − weight.
- **Add platinum** (0x24E8C, n): if overloaded by n, the character gets `room` platinum (and weight), the pool's
  platinum the rest (an "overloaded, money goes to the pool" message); else all n. Used by the appraiser's sale.
- **The coin row parser 0x2581C** (read whole, run under emulation: `por_coinrow_oracle.py`,
  `CoinRowProgramTests`; `CoinRows`). The money Trade (0x23190), Drop (0x234E1) and Take (0x25974) build their coin
  lists from the DS:0FFA names (copper … jewellery, capitalised, 11 bytes each; Trade and Drop pad them on the left to the
  longest, Take does not), a space and the amount, and hand the picked row's text and an output string to 0x2581C
  (far, `retf 8`). It copies the row, skips leading spaces and reads the first character as it is: 'G' with the next
  character upper-cased (UpCase) 'E' is gems (5), any other 'G' gold (3); 'P' platinum (4), 'E' electrum (2), 'S'
  silver (1), 'C' copper (0), 'J' jewellery (6). It returns the kind and copies that kind's label (the overlay
  strings at 0x257E3–0x25813: the coin names with a trailing space, electrum and silver in lower case) into
  the output, which the caller puts between the two halves of its amount question for the amount question. Any
  other first character returns the uninitialised local [bp-1] and leaves the output as it was (settled by rule (b):
  stack residue no caller can reach, since every row starts with a DS:0FFA name). The Client takes the kind back from the row's DS:0FFA name
  (`CombatSheet.PickedCoin`). Its Drop and Trade questions name the coin by the DS:0FFA name and Take's by the label:
  under DOS both print the same upper-case word. The Amiga's copy of the parser (hunk 19 +0x38C0–0x3A38, read s173)
  copies the same labels (hunk 20 +0x386–0x3C2: "Gems ", "Gold ", "Platinum ", "electrum ", "silver ", "Copper ",
  "Jewelry"), and the Amiga keeps their case, so Drop and Trade name electrum and silver in lower case; the money
  lines use the capitalised names (hunk 31 +0x2D6, 11 bytes each: hunk 10 +0x4E12, +0x659E, +0x6808 …). Client:
  `CombatSheet.AmountCoinName` under Amiga. FS-UAE: "Platinum" matched and the electrum question's lower-case e (s68).

## Shop menu (0x7212)

Buy, View, Take, Pool, Share, Appraise, Exit; Take and Share only while the pool holds **money** (0x25C07
returns two flags, money = any of the seven pool dwords non-zero, items = treasure list non-empty; the shop and the
temple test only the money flag, and the shop's stock is the treasure list anyway). The temple uses the same
Take/Pool/Share/Appraise/View routines.

**Party selection**: after the menu the shop compares the key with 0x47 / 0x4F and calls 0x23819 with it,
without testing the menu's extended-key flag, so both G / O and Home / End reach it (the scan codes of Home and End
are 0x47 and 0x4F). 0x23819: 0x47 → the previous member of the party list (the head wraps to the last), 0x4F → the
next (the last wraps to the head), any other key → the head. The camp calls it only for extended keys (Home / End);
the loot menu tests G / O like the shop, and pools only on a non-extended P.
**0x23819 whole (W, run under emulation: `por_venue_oracle.py`, Core `PartySelection.Select`, test
`VenueProgramTests`).** It walks the list from the head DS:5D96 (links at +0x104) and writes DS:5D92. Head nil →
current nil. 0x47: current = head → the last member; else the member whose link is the current one (with no current
member that is the last; a current record not in the list walks off the end → nil). 0x4F: the current member's link,
or the head when the link is nil (with no current member it reads the link at 0000:0104, the interrupt table;
settled by rule (b), a nil read: the engine leaves the current member as it is). Any other key → the head. Callers and the keys they pass: the shop
(0x741D / 0x742C), temple (0x545A / 0x5469) and loot menu (0x6345 / 0x6354, 0x66ED / 0x670A) only 0x47 / 0x4F (G / O or
Home / End); the party menu only extended keys in its set {G, O} (0x19C9E); the camp (0x19762), Magic (0x18C85), Alter
(0x194E2), Order (0x1901E), the menu helper 0x8B57 (0x8BCE) and the 3D / overland command line (0x17254, 0x173C3, any
extended key but the arrows it acts on) pass **every** extended key: their menus run with the keypad flag 1, so
in those menus the arrows (not on the command line), PgUp, PgDn, Ins, Del, the F-keys, Alt-letters and the digit keys
3 / 5 / 9 and backslash, either row (cursor codes 0x51, 0x20, 0x49, 0x37: the conversion takes the character)
make the first member current there, and the digits 7 / 1 act as Home / End (the digits read, not seen; Up at the
camp menu and PgUp on the 3D command line seen in DOSBox-X). The Client answers Home / End (and G / O
where tested) through the routine. **Decided (user, s50): hybrid.** Every key the Client gives no meaning to in that
menu takes the program's rule: F1–F10, Alt-letters, Ins / Del, PgUp / PgDn, the digits 1–9 and backslash (either row)
make the first member current, 7 / 1 act as Home / End (Client `DosKeys.MemberPick`, `ChoiceRequest.ExtendedKeysPickFirst`
on the camp, Magic, Alter, Order's Select and the menu helper; `ExploreScreen.PickMember` on the command line). Keys
the Client uses there keep its meaning, a deliberate difference: the arrows (the lit word, the command line's steps),
Confirm, Cancel, hotkeys and any key bound to a command-line action. Order's Place mode: other extended keys only
redraw the party list (camp.md "Alter", checked in DOSBox-X), left alone. Tests `KeyBufferTests.Member_pick_codes_of_extended_keys`,
`CampScreenTests.Camp_extended_keys_make_the_first_member_current`.
**Client run on Xvfb (DOS art, save A):** 3D command line: PgUp and F5 make the first member current (after End
picked another); camp menu: Insert and Alt-Z the first member, keypad 1 / 7 as End / Home; Magic: F2; Alter: PgDn; the
menu helper 0x8B57 (the loot's exit question): keypad 1 the next member, Shift-F3 the first. Shift-F1 there opens the
Client's controls screen (F1 has a Client meaning; only the loot and venue menus give Shift-F1 the program's Take).
Order's Select not tried.
**HMENU through the helper, DOSBox-X s125 (v1.3):** HMENU 0x1E17 calls 0x8B57 at 001F:1232 (`tpov_002b:1684`: the
menu with the keypad flag; an extended key → 0x23819, the party list `root:1307`, the menu again). A test save's
one-word HMENU (`por_test_saves.py DIR B=frame-spill`, Up): End lights member 2, End member 3, Left member 1; End then
PgDn, End then F5: member 1; End then Home: member 1. The Client does the same but for Left (its own arrow, above):
`PlayTests.Hmenu_on_por_passes_extended_keys_to_the_party_selection`.
**The Amiga's HMENU helper (hunk 4 +0x1910, read s130 and s131, poramiga10; run in FS-UAE s131):** the same loop as
DOS 0x8B57: the menu routine (hunk 19 +0x4DD6) with HMENU's arguments (hunk 16 +0x2C6A: pens 28 / 28 / 28, the Return
flag set for a one-word HMENU only, the animation flag) and the digit flag; a key returned with the digit flag goes to
the party selection hunk 10 +0x6A40 and the party list is redrawn (`FUN_0002eee6`), then the menu again; a mouse click
on no gadget (result 1) runs the party list's click and loops; 0 loops; Return answers 0 when the Return flag is set,
else loops; a capital or digit answers its index in the choices' hotkey string (not found: -1, DOS's 0xFF). The menu
routine reads Intuition RAWKEYs through the key table hunk 20 +0x629 (combat-menu.md "The Amiga's keys"): the digits
1-9 (either row, the cursor keys as '8' / '2' / '6' / '4', left Shift '7', left Alt '1') come back with the digit
flag: '7' the previous member (the head wraps to the last), '1' the next (the last wraps to the head), any other the
head; right Alt (0x06) and right Amiga (0x04) move the lit word on / back, wrapping; space answers the lit word's
capital; Escape (table 0xFE) answers 0; any other key is looked up in the menu text (a hit answers it, a miss 0, which
also clears the digit flag); F1-F5, F9, Help, backslash give 0xFF (nothing). The lit word is never drawn: the routine
clears the gadgets' flags (+0xC) on every move, so the Amiga shows no highlight, only space reveals it. **FS-UAE s131**
(`por_amiga_test_saves.py A.adf E=code:hmenu-three`, Load E, keypad 8: four rounds of PICK A WORD / ALPHA BETA GAMMA,
the word answered printed after each): space answered ALPHA; right Amiga (host right Windows or Menu) then space
GAMMA; Return on the three-word menu nothing, on the one-word WAIT the answer; '1' the next member, '7' (top row and
keypad) from the head the last, cursor Left / Down the head, F5 nothing (the table gives 0x54 0xFF; the press went
through xdotool, which may add Alt to F-keys), 'z' nothing; Escape after '1' the head (the digit flag kept from the
key before: an original bug, `original-bugs.md`; after 'z' Escape did nothing). Right Alt **run s132** (the host's
Home mapped to it, `keyboard_key_home = action_key_alt_right`, on the same save E): once then space BETA, twice GAMMA,
three times ALPHA: the next word, wrapping, as read (test `PlayTests` `Hmenu_takes_the_amiga_menu_keys`). Client (s131, under the Amiga keys): only the digit keys go to the party selection
(`ExploreScreen.ExtendedMemberAnswer`, `DosKeys.IsDigitKey`; DOS's extra keys F1-F10, PgUp / PgDn, Ins / Del,
backslash do nothing), on every menu that takes it (HMENU, the 3D / overland command line, the camp, Magic, Alter,
Order's Select: all the same Amiga menu routine); right Alt / right Windows / Menu move the lit word
(`ActionInput.AmigaMenuKeys` on MenuRight / MenuLeft, so on every horizontal menu, the fight's included: the routine
is the one for every horizontal menu, combat-menu.md "The Amiga's keys"); space answers it on the non-fight menus
(`ExploreScreen`; the fight menu's space not changed); Escape does nothing.
The Client's own keys keep their meaning as on DOS (user s50): the arrows move the lit word (the Amiga's arrows are
digits, the head), Return answers the lit word (s48), and the lit word stays drawn. Tests
`PlayTests.Hmenu_takes_the_amiga_member_keys`, `Hmenu_takes_the_amiga_menu_keys`, `Hmenu_on_dos_ignores_the_amiga_menu_keys`.

**Extended keys in the venue menus** (decided s53). The shop (0x72F9–0x7426), temple
(0x5327–0x5463), Take: (0x6315–0x6354) and Appraise (0x2663B's first menu) loops run the menu routine with the keypad
flag and compare the byte it returns with their letters without testing the extended flag, so an extended key whose
scan code equals a letter acts as it (a digit gives its cursor-pad code first): F8 (0x42) Buy
(in the temple, which has no B entry, F8 still passes the loop's B / T redraw test after the dispatch, 0x5471: the screen
is drawn again and nothing else; run under emulation, the Client follows); Shift-F3 (0x56) View;
Shift-F1 (0x54) Take and Del (0x53) Share in the shop and temple, run whatever the line shows (with an empty pool
the coin take 0x25974 blanks its window (1, 1)–(38, 22), the list routine returns at once on the empty list
(0x2D69C) and the loop ends, then the venue's redraw (the Client shows only the redraw, the same end
screen); Share shares nothing); F7 (0x41) Appraise; keypad 7 / 1 (0x47 /
0x4F) the party selection; PgUp / keypad 9 (0x49) Items in Take:; Home / keypad 7 (0x47) Gems in Appraise. P (Pool)
and the temple's H (Heal) are tested only for a plain key, so Down / Up do nothing there. **Decided (user, s53):**
the s50/s51 rule: keys the Client gives no meaning to act as the program; keys with a Client meaning keep it (Right,
0x4D = M in Take:, keeps moving the lit word; Home / End stay the member keys where the menu picks members). Client
`VenueScreens.VenueKeys`, the Appraise menu in `MoneyScreens.Appraise`, `DosKeys.KeypadMenuScan`; tests
`VenueTests.Venue_extended_keys_follow_the_s53_rule`, `KeyBufferTests.Keypad_menu_codes`.
**Client run on Xvfb (DOS art, `por_test_saves.py` saves `shop-stock`, `loot-shop`, `loot-temple`, `loot-full`;
keys by keycode through XTEST):** shop: F8 opens Buy (with an empty stock Buy returns at once, so the `shop-stock` save
gives it three items), Shift-F3 View, F7 Appraise, P then Del shares the pool, Shift-F1 with the pool empty only
redraws, keypad 1 / 7 the next / previous member with NumLock off and on (the Client reads them as End / Home either
way). Temple: keypad 1, Shift-F3, P + Del, Shift-F1 the same. Take: (money and items): PgUp, and keypad 9 with NumLock
off and on, open the item take. Appraise (gems taken from the loot first): Home acts as Gems (the gem's value
line, then the Sell / Keep menu).

**Buy** (0x7035, P; run under emulation with the page scripted and the copy step 0x6F0D run, `por_shop_oracle.py`
"buy", 400 cases, `ShopProgramTests.Buy_matches_0x7035`: record, items, pool, stock, messages). An
item picker over the treasure list (0x6D04(var position, var list, var item, var key), the key pushed first) returns a
key; B or Enter buys the highlighted item, any other key leaves. Price = the item's value word (0x3A). Before listing,
the picker writes value 1 into every stock item whose value is 0 (0x6D3C: nothing in a shop is free) and renames each
item: 30 spaces, the value right-aligned in them, the name copied over from the first character, the length set to 30
(the list's text). A name of 30 characters or more hides the value: the naming routine's names end in a space, so the
cleric scroll's 29 letters and that space cover it (checked in DOSBox-X: the row shows the name alone). **Amiga** (hunk
22 +0x531E): the same row built on the stack with no bound and no length set: the template (strncpy of 30 spaces and the
NUL, hunk 23 +0x550, 31 bytes, at A5 − 0x38), the value word (node +0x3C, 0 made 1 first, as DOS) as decimal digits at
A5 − 0x19 (hunk 0 +0x227C, zero-extended so unsigned, writing only the L digits and a NUL each time; cell 31 of the
template, just past its NUL), copied right-aligned into cells 30 − L..29, then the cached name copied into cells 0..n −
1 byte by byte, and the row strncpy'd (40) to the node. A name of n ≤ 30 characters gives DOS's row; n = 31 covers only
the template's NUL, so the row runs on into the whole value; n ≥ 32 covers the value's first n − 31 digits too and the
row shows only the rest (a wrong price); a name of n ≥ 32 + L also covers the digits' NUL and runs on into the bytes
after it (the copy to the node, hunk 27 +0x6F10, stops at 40 bytes and makes the 40th a NUL, so the row ends by cell 38;
cells 31 + L + 1..38 of the digit area hold the digits of an earlier, longer value of the same list where one was drawn,
else whatever earlier calls left on the stack: stale bytes, not modelled; the game's longest name gives n = 33, which
needs a one-digit value, and that record's is 3500, so no PoR item reaches it, and the Client builds DOS's row under
every art anyway). The writes stop below the loop's locals (A5 − 0x8), so nothing else breaks. **Checked in FS-UAE**
(test saves `shop-42` / `shop-51`, `por_test_saves.py` and `por_amiga_test_saves.py`: CLRMON, TREASURE with the
stock of ITEM block 42 or 51, SAVE 1 → $6E6C, COMBAT; block 42 is on DOS disk 2 where save A stands and in the Amiga
`item.dax`, block 51 only on DOS disks 3 and 4, so `shop-51` was seen on the Amiga only): the one-spell magic-user scroll (30 letters and the space)
shows the name and then its whole value (300) up to column 34, the lit bar over it; the 32-letter two-handed sword shows
the name and then 00 of its 3500 (column 35); the cleric scrolls (30 with the space) and the shield as DOS. An original
display bug (`original-bugs.md`): the Client shows DOS's row under every art (`VenueScreens.PriceRow`; the Amiga's kept
as `VenueScreens.AmigaPriceRow`, test `VenueListWindowTests.The_amiga_buy_row_runs_…`); the Client's `--art amiga` page
against FS-UAE: 0 px off but those four cells (and row 24's gadget). No shipped shop's fixed stock (ITEM blocks 52–55)
holds such a name; they are loot blocks (26, 42, 51). **The page** (P + D): the window (1, 1)–(38, 22) titled "Shop",
the list routine 0x2D669 with the window (1, 4)–(38, 22), 19 rows paged by Next / Prev, the prompt "Items: ", the word
"Buy", Exit; the position word starts at 1 (0x7050) and keeps the row the routine leaves, so the window opens at the
second item after start-up (top 1) and with the second row lit after a list that left the top at 0 (`por-art-formats.md`
"Creation's list labels"). No member switch on the page (Home / End move the highlight in the list routine); the buyer
is the shop menu's current member. Refusals (not enough money 0x7136, the copy step's overload 0x6F39, Take's overload
0x2573C) go through START 0x2233: the text on row 24 in green over the page with its rows unlit, the game-speed pause,
then the page again (checked in DOSBox-X: a cloak without the money; the Client's `VenueScreens.RowMessageOver` equal
pixel for pixel, during and after the pause).
1. If price ≤ low word of the character's gold, or else ≤ the pool's gold: copy the item (0x6F0D).
2. The copy (0x6F0D, on DS:5D92) first asks 0x23795, which runs the full stat recalculation START 0x1758 on the
   character (0x237A1) and then refuses (message START 0x1693, nothing paid) when it has more than 15 items (+0xC7
   > 15) or weight + item weight × count (count 0 = 1; 16-bit) > the carrying limit. Else a copy with `next`
   cleared goes to the **end** of the character's item list (+0xC8) and START 0x1758 runs again (0x7018): item
   count, weight, dice and the other derived bytes. The shop's item stays: stock never runs out.
3. Then the payer pays (character first) as above, with no recalculation after it. Else a "not enough money"
   message.
**What is recalculated (P + D).** Buy and the loot's item Take share 0x6F0D (Take calls it through the stub
0028:002A), so both recalculate the taker in full before the test and after the copy; Appraise (below) after every
pass of its menu. Checked under emulation: `por_trade_oracle.py` runs 0x6F0D on 300 made-up characters, every
other one with stale derived bytes and item count (`TradeProgramTests`); the `treasure_shop` capture's record after
Buy (s4buy: weight 1449 = the items and the coins *before* the payment, 0xC7 = 3) equals `ShopRules.Buy` with
`StatRecalc` byte for byte. **D** (3000 cycles, save A's Thrender with 0x102 edited to 7 and dice to 3d7+9,
test saves of `por_test_saves.py` style; each result read from a camp Save right after, since Load, Save, the camp
and leaving the loot or shop do not recalculate): a loot of one random item (TREASURE 129, COMBAT with no monsters)
left untaken kept 7 and 3d7+9; Take of the long sword gave 598 (= 150 + 350 + 60 + 38 coins), 1d6+2, 0xC7 = 3; a
shop (TREASURE 131, $6E6C = 1) Buy of 10 arrows (150) with 300 pp gave 1236 (the 336 coins before the payment, not
the 272 after), 1d6+2, 0xC7 = 3. The Client: `ShopRules.GiveCopy` / `Buy` with `TradeContext.Recalculate`; Sell and
Appraise leave 0xC7 to the next recalculation as the program does (Sell's is the Items loop's 0x224AF).

**View → items** (0x21AED, P where marked; the shop calls it at 0x730D, the temple at 0x5341: page and keys in `camp.md`
"View"). In a shop (DS:49F3 = 1) the items menu adds **Sell** and **Id** (strings at unit 0x2103A + 0xEA8 / 0xEAE;
0x22104–0x2217E). Sell is added for a member with 0x84 < 0x80, and for others only when in play = 0 or status = 1 — the
same gate as Trade in View (0x21BFE) and in the items menu (0x22034): an NPC's goods can be traded or sold only once it
is out of play or animated (status 1). Core: `FightItemScreens.ItemsEntries` (`MayDeal`).
- **Sell** (S, 0x22472): first 0x21DAA: a readied item is refused (a "must be unreadied" message); a scroll (0x2A255) whose
  props hold a byte > 0x7F (spell flagged for scribing) asks for confirmation first. Then 0x22D28: price = value / 2;
  with count > 1, price = (count × price, 16-bit) / 20. (The program has a branch for count × price without the
  /20 for types 73 and 28, but its test is `type = 73 and type = 28`, so it is never taken.) The price is offered with a
  yes/no question. On yes: the item is removed (START 0x20A9), the character gets N div 5 platinum and N mod 5 gold. If
  that overloads the character: when room ≤ the platinum, it keeps `room` platinum and the rest goes to the pool's
  platinum; else all of it; the gold always goes to the character. The weight word is not updated here.
- **Id** (0x22F8C): a 200-gold offer, yes/no; on yes 200 gold from the character (32-bit total)
  or else the pool, else the not-enough message; after payment: `hidden` = 0 → a "nothing new" message (the
  200 are spent); else `hidden` := 0 and the item is renamed (`item-format.md` "Identify").

**Loot item take** (0x6184): the same copy step 0x6F0D gives the highlighted treasure item to the current
character (T or Enter; refused when it cannot carry it); on success the original is unlinked from the treasure list
and freed. Repeats until another key or an empty list (W, run under emulation; on an empty list from the start it ends
at once: `combat-format.md` "Take"). Its page (0x6092, P + D) is Buy's with the title "Loot", the word "Take" and the
plain names, position word 0 (0x619F) then kept.

**Take** (0x25974 → 0x25711, P + D; run under emulation, `por_cointake_oracle.py`,
`CoinTakeProgramTests.The_coin_take_matches_0x25974`: 400 cases, 1218 list pages and 820 amounts scripted, the rows,
position word and prompt of every page, the amount prompts, the row-24 messages, the record and pool after; a case
whose scripted amount is above the Client's maximum (its decided caps) stops being compared there, at least 300
compared whole): the window (1, 1)–(38, 22) with no title, then until the pool is empty or
the player leaves the list: the kinds held in the pool as a list (built 6 down to 0, each put in front, so copper
first: "Copper 100"), the list routine with the window (2, 2)–(15, 8), the prompt "Select type of coin", Exit; any
key but Escape / E / 0 takes the row (Return too); position word 0 once (0x259A4), then kept. Then the amount
(0x24F1D, colour 10, "How much " + the coin + " will you take?", at most the pool's low word) on row 24 over the list
drawn unlit. If the amount would overload the character: message, nothing moves. Else amount := min(amount,
pool[kind]); pool − amount; the character's word + amount, weight + amount. Afterwards DS:6DC0 = any kind left.
Checked in DOSBox-X: Copper, 30, Return → the list again with "Copper 70".
**Amount 0** (P + D). The input 0x24F1D answers 0 to Escape and Val of the typed digits to Return (Val('') = 0:
nothing typed is 0 too). 0x25974 calls 0x25711 with it whatever it is (0x25BAF), then frees the list and sets DS:6DC0
(0x25BB7–0x25BF7) and loops. 0x25711 in order: the carry test 0x24CDD (weight word 0x102 + amount, 16 bits, above the
limit 0x24C89 → the message from its own string through START 0x2233 and nothing else); amount := the pool's low word
when amount > pool (32-bit compare; never true, the input caps at the low word); pool − amount (32 bits); the
character's coin word + amount; 0x24CC3 weight + amount. So 0 refuses a member already over the limit with the message
and does nothing for anyone else. Checked in DOSBox-X (scratch save A, TREASURE 100 copper + COMBAT, member 1 with 60000
platinum and weight 60000): Take, Copper, Escape → "OVERLOADED" on row 24 over the dimmed list, then the list again
with "Copper 100"; Return with nothing typed the same. The Client (`MoneyScreens.Take`) passes 0 to
`ShopRules.Take`; its screens equal DOSBox-X's at both points.
**Original bug, fixed (user, s48)** (P): the program's input maximum is the pool's **low word** (0x25B89), so a
pool of 65536 or more of one coin (Pool can gather that from several members' 16-bit words) lets only
`pool mod 65536` be taken at a time, and at exactly 65536 (or any multiple) the maximum is 0: every amount typed
becomes 0 and that coin can never be taken (Share still divides it). The Client's maximum is the pool, at most 65535
(`MoneyScreens.TakeMaximum`; the five-digit input and the character's coin word hold no more), under every art.
**Original bug, fixed (user, s50):** 0x25711's carry test adds weight + amount in 16 bits and the coin word adds
unchecked, so an amount above 65535 − weight passes the test and both words wrap (the program reaches that with a pool
of about 63000 to 65535; the s48 fix would make it reachable from larger pools). The engine's maximum is
min(pool, 65535 − the character's coin word of that kind, 65535 − its weight), and Take cuts a larger amount to it, so
neither word wraps (Core `ShopRules.TakeMaximum`; test `VenueTests.Take_maximum_leaves_no_wrap_of_weight_or_coins`).

**Pool** (0x25191, P): DS:6DC0 := 1; every party member whose 0x84 is 0 or 0xB3 adds its seven words to the pool,
loses that much weight, and its seven words are zeroed. Other members (NPCs) keep their money.

**Share** (0x252C3, P):
1. n = members with 0x84 = 0 or 0xB3 (0x25269). For each kind with a positive pool: share = pool div n,
   remainder = pool mod n (longint, kept as words); else both 0. n = 0 with money in the pool (only NPCs other
   than 0xB3 in the party) reaches the longint division START 0xB9F6 with a zero divisor: run-time error 200
   (0xBA5D → RunError 0xB062), the program quits to DOS before anything changes (`ProgramHaltException`).
   The Client shows the halt (our wording), waits for a key and closes; the game takes no more commands.
2. For each member with 0x84 < 0x80 (so 0xB3 members count in n but receive nothing here), kinds 6 down to 0:
   if the share fits (not overloaded), add it, then one coin of the remainder if the **whole remainder** would fit
   (0x25450 tests the remainder, then adds 1); else add `room` and put share − room back into the remainder.
3. For kinds 6 down to 0 with a remainder: every member in list order (no 0x84 test) takes min(remainder, room),
   room = limit − weight as an unsigned word (an already overloaded member wraps to a huge room and takes it all).
4. The pool := the remainders; DS:6DC0 := any left.
A member overloaded before the share gets a wrapped `room` in step 2 as well (16-bit subtraction): parity keeps it.

**Appraise** (0x2663B, **W**: read whole and run under emulation, `por_trade_oracle.py` "appraise", test
`TradeProgramTests.Appraise_matches_0x2663B_under_emulation`): needs gems or jewellery on the current character (else a
message on row 24 with the game-speed pause: 0x26661 → START 0x2233, read s173; Curse's `tpov_00ba:1928` → `tpov_00ed:172c` and SotSB's `tpov_013c:1a28` →
`tpov_0151:16e3` the same; Client `CharacterView.RowMessage`). Menu Gems / Jewelry / Exit, repeated until Exit or nothing is left.
- Each appraisal takes one gem (+0x92) or jewel (+0x94) and rolls its value: gem **1d100**: 1–25 → 10, 26–50 → 50,
  51–70 → 100, 71–90 → 500, 91–99 → 1000, 100 → 5000. Jewel **1d100**, then Random(n) + b: 1–10 → 100 + R(900),
  11–20 → 200 + R(1000), 21–40 → 300 + R(1500), 41–50 → 500 + R(2500), 51–70 → 1000 + R(5000), 71–90 → 2000 +
  R(6000), 91–100 → 2000 + R(10000) (two draws).
- Choices: Sell, plus Keep when 1 more weight does not overload the character and it has fewer than 16 items. K
  (only when offered) adds an identified item (type 70, word 0x65 gem / 0xD6 jewel, value, weight 1, `hidden` 0)
  at the end of the inventory. **Original bug:** with no items (+0xC8 nil) the new record is put in a
  local (0x26AFB gem, 0x26E4E jewel) and never into +0xC8, so the kept gem or jewel is lost: the count is down, no
  item, no platinum (emulation: every such Keep, 42 of the oracle's 500 runs). **Fixed, not an option** (user, s53): Core adds it as the first
  item (`ShopRules.Appraise`). The
  first menu runs with the keypad flag 1, so Home (scan 0x47 = G) appraises a gem too ("Extended keys in
  the venue menus"). Any other key sells: value div 5 platinum through "add platinum" (so a jewel loses
  value mod 5). Every pass of the menu, Exit included, ends with START 0x1758 on the character (0x26EC2); the Keep
  test reads the stored weight and item count (0x24CDD, +0xC7 against 16). With nothing to appraise at the start the
  no-gems message and no recalculation (0x26661); when the last gem or jewel is gone after an appraisal the routine
  ends without a message (0x26698 → 0x26ECF).

**Exit** (shop 0x7350–0x740D, temple 0x5384–0x544A; P + D): with money in the pool (0x25C07's first answer) a
question offers to go back; leaving keeps the pool unspent (the next TREASURE overwrites it). Pool items alone do not
ask. The shop prints its message through the text routine 0709:0768 in the box (1, 17)–(38, 22), colour 10, cleared
first, and the question after it in colour 15 with no clear (it runs on after the message's two spaces, no line
break). The **temple** passes the clear flag 1 and colour 10 for its question too (0x53E8), so the priest's message is
typed and at once replaced by the question (DOSBox-X: the priest's parting message typed to its end, then the box
cleared and the go-back question typed in green); probably meant as the shop's. **Original
bug, fixed (user, s48)**: the Client prints the temple's question without the clear, running on after the priest's
message as the shop's does, in the temple's colour 10 (seen in the Client: test save `loot-temple`, Pool, Exit: the message
and the question both in the box). Both then call the **menu helper 0x8B57** (002B:0061) with an empty prompt,
"~Yes ~No", colours 13 / 10 / 15 and its Return flag [bp+8] = 0: it runs the menu routine 0x2CC8C (keypad flag 1)
on the **shared highlight** until the key is a letter or digit (the set at its CS:1664, 0x8BEF); a hotkey answers its
index (0x8C11–0x8C49), any other letter 0xFF (unreachable: the menu routine ignores letters that are no hotkey);
Return (13 with the flag 0) and Escape (0) loop; an extended key (Home / End, an arrow, a keypad digit) runs the party
selection 0x23819 and the party list (0x8BC2–0x8BE0) and loops. Answer 1 (No) sets the end flag; any other answer
blanks the text box (0709:0DD3) and the menu runs again. Checked in DOSBox-X (test saves `loot-shop` / `loot-temple`, Pool,
then E): the question opens on Yes (the cell back to the first after Exit); Escape, Return and X changed nothing; End
lit the next member and kept the question; Y left the box empty and the menu lit on its first word; N left. The Client
(`MoneyScreens.StayAtExit`, `Dialog.MenuHelper`) equal on each screen but the help lines. **Deliberate difference
(user, s48)**: the keyboard's Return answers the lit word, as the pad's Confirm and a click do (the program loops on
it); Escape still does nothing (seen in the Client: Return at the loot's question on Yes went back to the menu with the box
blank, Right then Return left). The cursor-pad meaning of the digits (keypad flag 1) is not modelled in the Client's
menus.

**The entry and the redraws** (P): 0x7212 sets DS:49F3 = 1, calls START 0x3379 (case 1: the windows blanked
inside, the venue box's head + body) and the party list, zeroes the pool and DS:6DC0, names every stock item (START
0xFE2), then loops: the menu (0x25C07 for the line), the key's routine, START 0x3379 again after B and T (0x743C) and
after A when the appraisal ran (0x744D), and the party list every pass (0x745A). The temple (0x5280) is the same with
its own keys, but its redraw tests B (0x5471, a copy of the shop's; no temple key is B) and T (0x5479), and A
(0x548A); its H runs the heal list only for a non-extended key (0x532B: 'H' is also Up's scan code). After a loot the
text box is therefore empty when the shop opens (checked in DOSBox-X).

## Temple (0x5280) — P

Heal list (0x4F4E): 10 names from DS:00F1 + 41·k (k = 1..10), the 10th leaves. Every entry acts on the **current
character** (DS:5D92); prices are immediates in each routine.

**The heal list's screen** (P + D). Row 24 blanked (0709:0DD3), the window (1, 1)–(38, 22) and the title window
(1, 1)–(38, 1) (START 03F1:02E8, frames one cell outside), then each pass: the name and the question at (1, 1) in
colour 15 (0709:0626), the text box (1, 17)–(38, 22) blanked, and the list routine 0x2D669 (0x50E7) with the window
(2, 4)–(38, 15), colours 13 / 10 / 15, an empty prompt and the word "Heal": rows from column 2, the lit one white, the
others green, no cursor; row 24 "HEAL EXIT" from column 0. H or Return (0x50F2) runs the row's entry, the 10th sets the
end flag; key 0 ends too (Escape, E and 0 all come back from 0x2D669 as 0, 0x2D92B–0x2D947); any other key
loops. Checked in DOSBox-X: Escape and E leave (E as Exit's hotkey leaves the shared menu cell on the 2nd
word, so the temple menu then opens on View; after Escape on Heal); with Exit lit (',' / '.'), Return still runs the
lit row (13). The entry's texts and questions come in the text box with the list above, its rows unlit: the absent
condition's message is START 0x16EC(member, text, 0, 0) at 0x45B9 (the name on row 18 in its colour, the text from
row 19 in green, no pause), then the cure-anyway question with 13, 10, 15. At the end the list is freed, row 24
blanked, the screen drawn again (START 0x27D9, the text box empty) and the party list.
**The position word** [bp−0xC] (the list's highlight, passed by reference) is never stored before the first call. Its
stack word is the 0 argument (0x5314) of the temple menu's call of the menu routine 0x2CC8C (03C5:002A at 0x531C),
pushed as AX whose AH is 0 from `mov ax, 0x28` (0x52D6 / 0x52EB) through the two string calls (System 0x0B25 and
0x0B0B keep AH); 0x5332 is the routine's only caller, right after that menu. So the word is **0 on every entry**: the
list starts lit on its first row and takes the list routine's global top (DS:6B29) to 0. Later passes keep the row
the list returned. Checked in DOSBox-X (residue probe site 5, `por_dosbox_game.py --residue`, test save G): 0 on the first
call after a fresh start (top 1 before), again after leaving the list lit on row 3 and after View; the first list lit on
Cure Blindness; after Cure Light Wounds and a No to its price, the list lit on Cure Light Wounds again.
The pay question (0x4636(text, price); run under emulation, `por_shop_oracle.py` "pay", 500 cases,
`ShopProgramTests.The_temple_pay_question_matches_0x4636`: answer, record, pool, the not-enough message; 03C5:0039 at 0x46CE) passes the colours
13, 15, 10: the words white, the lit word and the hotkey letters green ("Y" green, "ES" white, "NO" green with No lit),
as only the camp cast's two questions (0x27CCA / 0x27D30) also do; the other 23 yes/no calls pass 13 or 14, 10, 15.
Client: `VenueScreens.HealList` (a list routine page, `SpellPageLayout.WholeTitle`,
`ListRequest.ReturnRunsFirstAction`), `ChoiceRequest.MenuColours` (also the camp cast's lose-it question 0x27CCA, read
only, and an item's use-it question 0x27D30 over the Items page); pixel-equal to DOSBox-X on the first list, the price
question, the list after it, Exit lit, the absent-condition message with its question, and the temple menu after Escape
and after E (but the Client's help lines).
**Run under emulation** (`tools/scripts/por_venuemenu_oracle.py`, Client `VenueMenuProgramTests`, each section on a
fresh program copy): the temple and shop loops, 400 cases each on parties of 1–6, with their keys scripted (every
hotkey of the line; extended F8, Shift-F3, Shift-F1, Del, F7, Home, End, Up, Down; E at the end; 39 F8 keys in the
temple) and their sub-routines trapped (Core's seam `TradeContext.SubRoutine`; Pool puts made-up money in DS:67F4,
Share empties it, the menu 0x8B57 scripted 0 / 1; the shop's naming pass START 0x0FE2 counted, not compared), the heal list run
inside the temple loop, give the same menu lines, sub-routines, current members, redraws, party lists, exit texts (and
the second text's colour, 10 in the temple, 15 in the shop) and heal-list pages as `VenueScreens` (210 heal-list entries, 514 pages); the heal list's
position word reads 0 on every entry (the menu call's pushed 0, as above). The cure-anyway question 0x458A (300 cases through the six entries that test a condition, 0x47C0, 0x4864,
0x4CC8, 0x4A87, 0x4DB1, 0x4E9F, run for real with the pay question answering No; 296 asked; the member
text through START 0x16EC with row 0 and no pause, the question with 13 / 10 / 15, then the pay question only on Yes)
and the stock page 0x6D04 (300 direct calls on stocks of 1–24 items, cached names of 0–40 characters, values incl. 0:
rows, value 0 made 1 on 582 items, title, prompt, word, window, position) match too. Not compared
(invisible): the heal list's end draws the party list (START 0x1307) and the loop draws it again, the Client once;
0x458A blanks rows 18–22 (START 0x2383) after its question, the Client leaves the text until the price text or the
heal list's next page replaces it. Escape and Return in these menus make a pass that runs nothing in the program; the
Client's Cancel / Confirm keep their meaning ("Party selection").

**The Amiga's heal list** (hunk 25 +0x408E, P + FS-UAE on disk A's save A patched as a temple, speed 9).
The same routine as DOS's, with C's choices: row 24 blanked (hunk 25 +0x197A with 0, 24, 39, 24), the window
routine (hunk 25 +0x19F4: blank, frame blit hunk 25 +0x16D4, centred title through the string routine) with (1, 1)–(38,
22) and an empty title, then again with (1, 1)–(38, 1); each pass the name and the greeting text (strcat) at (1,
1) through the string routine in **pen 28** (DOS colour 15, white), the window routine with (1, 17)–(38, 22) (the text
box blanked and its frame blitted again), and the list routine (hunk 13 +0x2B76) with the window (2, 4)–(38, 15), pens
26 / 28 / 16, an empty prompt, the word "Heal Exit" and no Exit flag. The names are the Amiga's own table (hunk 26 +0x3AE
+ 41·k, DOS's words). Return or H runs the row (+0x41FC–0x4206), the tenth or key 0 ends. **The position word**
(−0xC(a5)) is never stored before the call either: compiled C, its stack slot holds whatever the temple menu's calls left
(settled by rule (b), stack residue, the Amiga lights as DOS does; in FS-UAE: lit on Cure Blindness on entry, and on Cure Light Wounds again after its price was refused,
as DOS). The entries (hunk 25 +0x39A4 absent, +0x39FE pay) are DOS's: the absent text through the creature message
routine (hunk 13 +0x4970, no pause) and the cast-anyway question with pens 26 / 28 / 16, then +0x4A8C blanks (1, 18)–(38,
22); the price text through the text window's print in pen 28 with the clear flag, then "pay for cure " with 26 / 16 /
28 (the swapped pens, `PorAmigaText.YesNoSwappedWordsPen`; the call goes through the cross-hunk stub hunk 25
+0x497C, `jmp` hunk 19 +0x58C8, the yes/no loop over the menu routine hunk 19 +0x4DD6 with "Yes No", read s173); no money: the not-enough-money text through hunk 13 +0x4928 (row
24, pen 28, Delay(speed · 5 ticks), row 24 blanked) with the price text left in the box; paid: +0x4A8C, then the creature
message (member, "is cured.", 0, pause 1). At the end (+0x42CA) the list is freed, the whole screen blanked (0, 0)–(39,
24), redrawn (hunk 13 +0x5B16) and the party list (+0x3A96). Checked in FS-UAE against the Client `--art amiga` (DOS save
A's temple; shift (−2, +1)): the first page, the list after a refused price, the price question, the absent message with
its question and the not-enough-money line equal pixel for pixel but the names (other parties); the Client draws the
name line in pen 28 (`SpellPageLayout.AmigaTitlePen`) and the frames in the program's order (the big window, then the
title window over it: the Amiga frame's side tiles below row 2 are the big window's). **Both arts:** the
not-enough-money line is START 0x1693 on row 24 (0x475A) and the cured text is START 0x17E3 then 0x16EC(member, "is
cured.", 0, 1) (0x476B–0x478E; Client `VenueScreens.Heal`, `MemberMessage`). Checked in DOSBox-X (save A patched as a
temple, speed 9): Cure Blindness cast anyway and paid with too little money: the not-enough-money text on row 24 in
green, the price text left in the box, as the Client; the Client `--art dos` heal page equal to DOSBox-X's pixel for
pixel. The cured path is read, not seen in either emulator (neither party had the money).

Flow per entry: if the condition is absent the priest says so and asks whether to cast the cure anyway (0x458A); on yes,
or when the condition holds, payment (0x4636): the price is shown with a yes/no question; character (16-bit total) or
pool pays, else the not-enough message and the answer becomes no. After payment a "cured" message shows and the effect
runs — even for Raise Dead / Stone to Flesh on a target that does not qualify, which then does nothing (money spent).

| # | Routine | Price | Condition | Effect after payment |
|---|---|---|---|---|
| 0 | 0x47C0 | 1000 | effect 33 (blindness) | remove effect 33 (0x2AF10, no lock) |
| 1 | 0x4864 | 1000 | any of effects 31, 34, 43, 44, 50, 57 (DS:0114) | remove the first record of each of the six through 0x2AF10, DS:681F = 1 meanwhile (below) |
| 2 | 0x4978(1) | 100 | none | heal 1d8 |
| 3 | 0x4978(2) | 350 | none | heal 2d8 + 1 |
| 4 | 0x4978(3) | 600 | none | heal 3d8 + 3 |
| 5 | 0x4CC8 | 1000 | effect 55 (poison) | remove the first record of 55, 22, 15 in that order through 0x2AF10, DS:681F = 1 meanwhile (below); **the engine removes every record of each with the lock held (original bug fixed, s51)** |
| 6 | 0x4A87 | 5500 | status 6 (dead) or 1, tested before the questions | raise dead, below (paid but nothing done when the test failed) |
| 7 | 0x4DB1 | 3500 | an item with `cursed` ≠ 0, or effect 36 | DS:6C95 := DS:5D92, then the remove-curse routine 0x29558: if the character has effect 36, that effect is removed (0x2BF6B → 0x2AF10) and nothing else; else `cursed` := 0 on the **first** cursed item only |
| 8 | 0x4E9F | 2000 | status 7 (stone) | if still 7: status 0, in play 1, HP 1 |

- **Dice**: only entries 2–4 draw (1–3 × Random(8) + 1 through 0x2BCCD, summed in a byte; the bonus is added
  after; max 27).
- **Heal** (0x2C647, called with flag 0 at 0x49C2 / 0x4A11 / 0x4A61): only for status 0, 1, 4 or 5 (set at OVR
  0x2C627); effect 50 blocks it; HP 0x11B += amount (byte), capped at max HP 0x32; no check before payment (full HP
  still pays). Then if in play 0x10D = 0: status 5 → 4, and a status-4 creature outside combat (DS:49F3 ≠ 5) gets
  effect handler 0x4E (0x2AEEA, "removed", no record). **Run under emulation** (below): handler 0x4E
  (0x10634) is the revive 0x2C753 with the creature's HP: outside a fight the square test 0x317E1 passes, so status 0,
  in play 1, HP kept, the revived message (START 0x16EC) and the teams counted. So a temple heal wakes an unconscious
  or dying character out of play and brings it back to status 0. Core `EffectHandlers.RestoreHitPoints` (78 →
  `Revive`).
- **Raise dead** (0x4B22–0x4C9D), literally: remove effects 32 and 55 (DS:681F = 1); HP 1, status 0, in play 1;
  Con (0x14) − 1 if > 0; d = max HP − 0xB1 (rolled HP) if positive, else 0 (byte). If the new Con is below 14 the
  routine ends (0x4BCE → 0x4CA1: max HP untouched). Else s = Σ over
  level bytes 0x96 + k (k = 0..7) that are > 0: k = 2 (fighter) → level × (Con − 14); else 2 × level when Con > 15,
  else level (byte sum); d := d div s when s > 0; max HP −= d unless Con ≥ 17 and the fighter level ≤ 0. No dice,
  no survival roll, no ageing. **Original bug, fixed, not an option (user s61)**: the division takes off 1 or 2
  points where the Con point lost was worth one a level, and Con 14 counts for classes the hall gives nothing at 14
  (worked cases at level 5, d = the bonus the old Con gave, s, the program's loss d div s, and what the new Con's bonus
  gives less: fighter 15 → 14: d 5, s 0 (no division), loss 5, 5; fighter 16 → 15: 10, 5, 2, 5; fighter 17 → 16: 15,
  10, 1, 5; fighter 18 → 17: 20, 15, 1, 5; magic-user 15 → 14: 5, 5 (Con 14 counts as level), 1, 5; magic-user 16 →
  15: 10, 5, 2, 5; magic-user 17 → 16: 10, 10, 1, 0; magic-user 18 → 17: skipped (Con ≥ 17, no fighter level), 0, 0;
  any 14 → 13: skipped (Con < 14), 0, 0. So s is the bonus the new Con gives, except that Con 14 counts for
  non-fighters; d − s would be the bonus lost in every row but the magic-user's 15 → 14). The engine
  (`TempleRules.RaiseDead` / `RaiseDeadLoss`) keeps the removals, HP 1, status 0, in play 1 and Con − 1, then takes off
  max HP the hall's own Constitution bonus (0x1D8B0's per-class term: DS:408E[Con] signed, +1 above 16 and +1 above 17
  when the class byte 0x2F is 2) for the old Con minus that for the new, per level: Σ over the classes with a level > 0
  of level × (bonus(old) − bonus(new)), divided by the number of those classes (as training and creation add (rolls + Σ
  bonus) div classes); max HP never below 1. A fighter 16 → 15 at level 5 loses 5 (the program 2); a magic-user 7 → 6 at
  level 5 loses 5 (the program nothing: below Con 14). Seen in the Client on Xvfb: a dead Con 16 dwarf fighter of level
  1 (max HP 11) raised at the temple: Con 15, HP 1, status okay, max HP 10. Without the program's tables (no DS:408E)
  max HP is left as it is. The two removals run before the HP rule: a record of 32 (Animate Dead) with byte 4 set runs
  handler 32 (0xF776) under the lock: no death, but it writes the hostile byte (param >> 4), auto, undead level, attack
  level, move 12, NPC byte and type 0 (run under emulation).
- **Effect removal** (0x2AF10): the code removes one record per call (the model drops the first match); the
  handler call on removal follows `item-format.md` "Effect record". **DS:681F**: 0x2AF10 never reads
  it; the handlers do. Its readers in the whole program are 0xEC7A (the re-add every recurring handler uses: among them
  15, 43, 44, 50, 62, and 34 through 43 / 44), 0xF784 (handler 32: no death) and 0xFFFA (handler 57: nothing at all). A
  disease handler that runs on removal (byte 4 set) acts as on a timeout: it re-adds itself through 0xEC7A and only then
  does its harm (Strength, a hit point, the 1-point heal), so without the lock a cure would put the disease straight
  back and harm once more; with it the record just goes. Handler 31 (0xFF9A) ends the creature's actions on its combat
  record (START 0x31D7, record +0x108) whatever the lock.
- **Cure 1 whole (0x4864, W, run under emulation: `por_venue_oracle.py`, test `VenueProgramTests`).** Found :=
  any of the six ids on the character (START 0x2D39, DS:0114 + 1..6). Not found: the not-diseased text (CS:02CF) to
  the "cure anyway" question 0x458A, its answer replacing the default Y. On Y: the price text (CS:02E0) and 1000 to the
  pay question 0x4636; on its Y: DS:681F := 1, for i = 1..6 0x2AF10(DS:5D92, DS:0114[i], nil), DS:681F := 0 (written 0,
  not restored). Core `TempleRules.CureDisease` with the game's effect engine outside a fight (`TradeContext.Effects`).
- **Every entry whole (W, `por_venue_oracle.py` "templeEntries", test
  `VenueProgramTests.Temple_entries_match_the_program_under_emulation`, 1300 cases).** Entries 0x47C0, 0x4864,
  0x4978(1..3), 0x4CC8, 0x4A87, 0x4DB1, 0x4E9F run on made-up characters (statuses 0/1/4/5/6/7 in and out of play,
  Con 0–19, signed levels, rolled HP, effect records 55, 22, 15, 32, 36, 33 and the disease ids with byte 4 set or not,
  doubles, cursed items), the questions answered Y / N: the questions asked, the record, effect list and items, DS:681F,
  RandSeed and the START 0x16EC count equal Core's (`TempleRules.Apply` with the engine; the count not for cure 7,
  whose spell routine's messages the rules do not raise). **Poison (0x4CC8) whole:**
  test START 0x2199(member, 55, var record); absent: the not-poisoned text (CS:072E) and 0x458A; on Y the price text
  (CS:073F), 1000 to 0x4636; on its Y: DS:681F := 1, 0x2AF10(DS:5D92, 55, nil), (…, 22, nil), (…, 15, nil), DS:681F := 0.
  The cure runs after payment whether or not 55 was there. **Raise dead (0x4A87) whole:** [bp−0x106] := status 6 or 1,
  tested before the questions; absent: the not-dead text (CS:04F8) and 0x458A; price text (CS:0505), 5500; on Y, only when
  [bp−0x106] is set, 0x4B22–0x4C9D (above, with a local copy of DS:5D92); otherwise the money is gone and nothing happens.
  **Remove curse (0x4DB1):** the cursed-item walk stops at the first cursed item; else START 0x2199(member, 36); the
  pay path sets DS:6C95 := DS:5D92 and calls the spell routine 0x29558 (read whole): with effect 36, 0x2BF6B says
  its text (unit CS:1078) through START 0x16EC(member, text, 10, 1) and removes the record (0x2AF10), then 0x29558 says
  CS:251E through START 0x2B8B(member, text, 1); else the first cursed item's byte 0x36 := 0 and CS:252B through START
  0x2B8B; nothing cursed, nothing said. Outside a fight both end in START 0x16EC's camp branch (name row 18, text row 19,
  PauseOnly, rows 18–22 blanked), after the "is cured." message. Core raises them in order (`TempleRules.RemoveCurse`'s
  callback; the venue oracle's START 0x16EC and 0x2B8B counts compared for cure 7 too: 100 cure-7 cases, 58 silent, 35
  item, 7 effect 36; `ShopRulesTests.Remove_curse_clears_effect_36_or_the_first_cursed_item` the order), the Client shows
  them in the text box under the heal list (`VenueScreens.Heal`). **D** (DOSBox-X and the Client `--art dos` on Xvfb,
  `por_test_saves.py` save G with Thrender's `.SPC` + effect 36 and 20000 gold): after paying, "is cured." typed (name
  row 18 cyan, text row 19 green, the pay line kept on row 24), the pause, the rows blanked, then 0x2BF6B's text, the
  pause, then 0x29558's, then the heal list again; the Client the same three texts in the same places and order
  (DOSBox-X's typing and pauses at 3000 cycles are longer: machine time).
  **Handler 22's own lock (original bug, fixed: user decision s51, not an option):** handler 22 (0xF3D0) on removal
  sets DS:681F := 1 (0xF40B), removes 15 and writes DS:681F := 0 (0xF424), inside the cure's own lock. So with two
  records of 15 (and 22 with byte 4 set) the cure's removal of the second 15 runs unlocked: handler 15 re-adds itself
  for 10 minutes and takes a hit point (the party list redrawn; 0x2C44A's message when that drops the character). The
  character leaves the temple still carrying a recurring 15. And with two records of 55, handler 22 finds the second
  and kills the character (status 6, the poison-death text) during the paid cure. Both seen under emulation and in
  DOSBox-X (below). **The engine** (`TempleRules.CurePoison`) removes every record of 55, then every record of 22, then
  every record of 15, setting DS:681F := 1 again before each removal, and leaves it 0 at the end as 0x4D8C does: no 55
  is left when a handler 22 runs, and no handler 15 runs unlocked, so the cure never harms or kills. Handler 22 itself
  is unchanged (it also runs at Slow Poison's end). `VenueProgramTests.Temple_entries_match_the_program_under_emulation`
  expects this fixed result where the program's cure harms (worked out from the input: the three ids gone, record,
  RandSeed and messages unchanged, lock 0); `ShopRulesTests.Poison_cure_removes_every_record_and_never_harms`.
  **Other users of the lock (every write of DS:681F in GAME.OVR and START):** 1 / 0 pairs at 0x48FF / 0x4936
  (cure 1), 0x4B24 / 0x4B55 (raise dead), 0x4D47 / 0x4D8E (cure 5), 0xF40B / 0xF424 (handler 22), 0x292AE / 0x2933D
  (Cure Disease 0x292A2) and 0x29E81 / 0x29E9C (spell 58 0x29E65); 0 at the start-up 0x2A43D. Handler 22 is the only
  one that writes 0 inside another's lock, and only the poison cure and spell 58 remove a 22 under a lock; cures 1
  and 6 and Cure Disease never do, so the lock-clearing touches no other temple cure or camp cast. Spell 58 removes
  the first 55 (no lock), then under the lock the first 22 and writes 0 right after, so the cleared lock changes
  nothing there; but with two records of 55 its handler 22 finds the second and kills the target, as the unfixed
  temple cure did (an original bug, fixed, not an option, user s51: `FightSpells.Spell58` removes every 55 and 22
  under the lock).
  **D** (test save G of `por_test_saves.py`, Thrender's `.SPC` = 55, 22, 15, 15 and Bakshi's = 55, 55, 22, all
  byte 4 set, money added; Neutralize Poison paid on each): Thrender "is cured", then HP 11 → 10 and the party list
  (START 0x0767 from handler 15, 0xF28A) drawn over the heal list, which the next pass redraws only row by row, so the
  names and HP stay over its right half; Bakshi "is cured", then "dies from poison" (name row 18, text row 19), HP 0,
  the party list over the list again (0xECB3's end). Row 24 keeps the pay question's line ("PAY FOR CURE YES NO") under
  both messages. The Client without the fix gave the same HP, status and texts in the box, the text box and row 24 equal
  to DOSBox-X pixel for pixel under both messages (the answered pay question's line kept on row 24 under the entry's
  pauses, `ExploreScreen.DrawOverPage`). With the fix the Client cures both without harm (no hit point lost, no death,
  no party list over the heal list), a deliberate difference from these DOSBox-X screens. No other cure draws the party
  list during the heal list in the fixed engine: cure 0 removes 33 (stats only) unlocked; cure 1 removes 31, 34, 43, 44,
  50, 57 under the lock (no re-add, so no harm and no heal: no START 0x0767 or 0x2EEA); cures 2–4 heal through 0x2C647
  (the revive 0x2C753 draws no party list); cure 5's handler 22 finds no 55 left (`TempleRules.CurePoison`) and every
  removal is locked; cure 6 removes 32 and 55 under the lock (no death); cure 7 removes 36 (stats); cure 8 removes
  nothing. The program's redraw over the page (above) is not built.

## Open `[?]`

- None for the temple (s61: raise dead's hit-point rule decided as an original bug, fixed, above).

## The menu routine (0x2CC8C) — P

Arguments (Pascal order, as WHO's picker START 0x37E8 passes them): prompt, item line, three bytes ([bp+0x12],
[bp+0x10], [bp+0x0E]; colours by their use), keypad flag [bp+0x0C], the animate flag [bp+0x0A], var extended [bp+6].
Keys (upper-cased by START 0xC7AA): Escape returns **0** (not extended); Enter returns 13 only when [bp+0x10] or
[bp+0x0E] is non-zero (else it is ignored); ',' / '.' move the highlight back / on (wrapping); space returns ' '; a
letter or digit that is an item's hotkey moves the highlight there and returns it; a zero-prefixed key returns its scan
code with extended = 1 only with the keypad flag (without it the key is ignored and the menu waits on, 0x2CE57–0x2CE68);
with the keypad flag a digit 1–9 or a backslash returns a cursor-pad scan code, even when the digit was a hotkey (its
highlight moved first, 0x2CF60) (1 End, 2 Down, 3 PgDn, 4 Left, 5 ' ', 6 Right, 7 Home, 8 Up, 9 PgUp, backslash 0x37;
table DS:288C) with extended = 1; other keys are ignored. The extended byte is also stored in DS:6B2C, which has no
reader. This is the "output byte" the shop's G / O test does not look at.

**Read whole (the key layer run under the list oracle, below).** The prompt and the line copied; DS:6B2C := 0; the
words parsed (0x2C99A); the cell DS:6B2B back to 1 when past the count; the prompt at (0, 24) in [bp+0x12] when not
empty, the words from its length (0x2CAA9). Each pass: the picture frame when the animate flag or VM $4AFF is set
(por-art-formats.md "Playback"; the word tested and cleared is [DS:49D2] + 0x3FE, VM **$4AFF**); a timeout from
DS:6B2E / 6B30 returning DS:6B32, **dead in v1.3** (no writer of those words in START.EXE or GAME.OVR; they lie past
the data image, so 0); KeyPressed / ReadKey (START 0x89E9: Ctrl-S sound, Ctrl-D DS:49F7 and Ctrl-C handled there; after
a character key it drains the buffer and keeps the last key); then the keys above (a hotkey: the last match in the line
lights its word). At the end $4AFF := 0 and DS:6B2C := the extended flag. Modelled as `ListWindowRoutine.MenuKey`.
Callers with the keypad flag (36 call sites read): START 0x37E8 (its animate flag from DS:49F3 2 / 6), 0x5280, 0x5E94,
0x62B6, 0x644B, 0x6866, 0x7212, 0x8B57 (animate from its caller), 0x9E6D, 0xA1E6, 0x155F5, 0x17054 (both), 0x18C22,
0x18FB1, 0x192C8, 0x1948A (first), 0x196A0, 0x19AE0, 0x1BA1E, 0x244ED, 0x2663B (three) and 0x2D669; without: 0xA64C,
0xA8FD, 0x1529B, 0x17438 (both), 0x1948A (Pics), 0x1CD66, 0x1D1AC, 0x1F5E8, 0x1FD3E, 0x202BB, 0x21AED.

**The keypad flag's digits in the menus outside a fight.** With the keypad flag the digits 1–9 of either row (DOS reads
both as characters) become the cursor pad's codes, so: list windows 0x2D669 (every list page, VMENU, the Items page,
the coin lists, creation, Add): 7 / 1 a row up / down, 9 / 3 a page (`ListWindowRoutine.DigitRowKey`; the creation
lists, `PickRequest`, also take Home / End and keypad 7 / 1); the party menu 0x19C77 (its set CS:00F6 = {G, O} →
0x23819): 7 / 1 the member before / after (`DosKeys.KeypadFlagCode`, `PartyMenuScreen`, `HallView`); the member pick
START 0x37E8 (Trade, camp Cast, WHO; 0x38C9 / 0x38F7 take only End / Home): 7 / 1 the member (`MemberPick`
`ExtendedKeys`); Speed 0x193BD (0x50 / 0x48) and the rest time 0x24535 (Up / Down / Left / Right): 8 / 2 / 4 / 6 as
the arrows. The Client gives these keys no meaning of its own there, so they act as the program's. Checked in
DOSBox-X (3000 cycles) against the Client `--art dos` (0 pixels off at 320 × 200): `START STING`, Create: the race list
with the digits' 1, 1 (two rows down) and 7, 7, 7 (wrapping to the last row); test save C (`por_test_saves.py`): the
command line's 1, 1, 7 (equal but the Client's help lines) and, in the hall after the DAMAGE pages, the party menu after
1 then 7, 7. The party menu passes word colours
0, 0, so the program's Return there gives nothing; the Client's keyboard Return runs its own lit entry (its highlight
for keyboard and pad play).

**Entries and the lit span (P, D).** One routine draws every horizontal menu line (36 far callers, START
0x38A5, and the item list 0x2D8AC and yes/no 0x2D9EA in its own unit), so the rule is the same for all of them.
0x2C99A splits the item line: every character in the set at 0x2C97A (the digits and the capitals) starts an entry
and is its hotkey; an entry ends two cells before the next one starts (position − 2), the last one at the line's
length. 0x2CAA9 draws the prompt's length + i − 1 for the i-th character on row 24: inside the highlighted entry's span
in [bp+0x0E] (when non-zero), else any capital or digit (set 0x2CA89, the same) in [bp+0x0E], else in [bp+0x10]; the
row is then blanked from the line's end to column 39. **Past column 39** (read s169): each character goes through
root:726f, which draws nothing for a column of 0x28 or more (or a row of 0x19 or more), so a word that runs past the
screen's edge is cut there, its first characters drawn; Curse's routine does the same (DOSBox-X s165) and SotSB's
(`tpov_016b:01d0` → root:55e7, the same test). The Client cuts the word on every DOS menu line
(`ExploreScreen.DrawLine`, `CombatScreen`'s lines; a hotkey past the edge is not drawn). **The Amiga** (read s170,
capstone): SotSB's menu routines (h0:2a632 → the builder h0:29bc4) split the line into words at each capital or digit
(h0:2968a), draw the prompt from column 1 and register each word as a text gadget (h0:296f2, class h0:4772e) at
column 1 + the prompt's length, then each word's length + 1 on, with no test of the edge; the gadget's text goes
through the one text routine h0:3e042, whose characters all pass h0:43568 (its only caller the put-character
h0:3e00e), which draws nothing at y > 192 or x > 312: a column of 40 or more. The program draws text by no other path
(no graphics `Text()` call). Every SotSB menu routine (h0:2a632, h0:2a70e, h0:2a81a, the fight's h0:2a1c4 …: the
builder's seven callers) builds its line so. Curse's Amiga program registers its menu words the same way (the word gadget
at h0:28348, class h0:42b8a, its text through h0:39f7a → h0:39f54 → put-character h0:39f2a → h0:3ec64, the same test,
its only caller, which also skips a negative x or y), but places the text differently (below). **The word's box**
(read s173, capstone; SotSB also seen in FS-UAE). *SotSB:* start-up (h0:1d75c → h0:292f4 → h0:48294(1, h0:290f4))
puts the class h0:290f4 over gadget type 1 and keeps the old one (h0:4772e, A4 −0x3542), which still answers every
other message and draws any type-1 gadget without flag bit 5. The word gadgets (h0:296f2 → the maker h0:482e2: type
1, row code 0x1f9e, column code, text, tags 0x24 length (+0x18), 0x20 / 0x21 keys, 0x14 / 0x15 flag bits 4 and 5; the
record zeroed first, h0:45158, so +0x1A stays 0) all set bit 5, so h0:290f4 draws them: a button of `ALWAYS.TLB` pieces
through h0:3ff36 (library 0, which start-up loads as `always`, h0:1d724): the left cap 25 at the word's column, a
middle 26 + (i & 1) at column + i for each of its +0x18 cells, the right cap 28 at column + length − 1, each + 4 (29–32,
pressed) when lit (flags bit 0) or bit 3; the caps' column offsets (+8, −8) put them in the cells just before and after
the word; then the text at the word's own column (h0:42d3a), one pixel lower when lit,
in pen 0x19 lit, 0x12 for bit 3, else 0x17, the first letter drawn again in 0x12 unless lit or bit 6 (pens are Amiga
indices in the low nibble: 7 blue, 2 red, 9 light grey). Its hit box (message 2) runs from 4 pixels left of the word to
4 past its last cell. Every piece goes through the tile drawer h0:3fbec, which clips to the clip box (never wider than
the 320-pixel screen), so **a word past column 39 keeps its box up to the screen's edge, open there**: the middles of
columns 40 on and the right cap (one cell past the word, so already lost for a word ending at column 39) draw nothing,
and the letters past x 312 are cut as above. FS-UAE
(s173, the title's "Play Demo Quit", h0:1763c → h0:2a81a): three 36-pixel buttons from 2 pixels left of columns 1, 6
and 11, blue letters, red first letters, as read. The s171 reading (one-tile branch, pens 0x10 / 4) was the old class's,
which these words never reach. *Curse:* no class swap (the class table A4 −0x502c has no writer but the maker and
message 0x2B); the word gadget sets the tile tag 0x25 = 0x20 + 2 · length (length ≤ 18; 0x58 for 19–22, 0x5A above;
h0:282ca) and pen tag 0x26 = 0xDF, so h0:42b8a draws one `ALWAYS.TLB` button per word, tile + 1 when lit (34/35 for one
letter … 68/69 for 18: 8 · length + 16 pixels wide; 88/89 200 wide, 90/91 216; row offset 2, column offset 8), at the
word's column x = 8c: box x from 8c − 8, rows 186–197. The text is **centred in the box clipped to the clip box**
(h0:3bd44: the tile's box less its offsets, each side clamped to the clip box, all four 0 when it comes out empty; the
clip box is set by h0:403e8, clamped to 320 × 200, and is the full screen when the words draw: each narrower clip,
h0:12fc6 / h0:13068 (x to 312), h0:3670c (to 176) and the menu row's h0:27f7e / h0:27fcc, is put back to 320 × 200 by
h0:40472 before its routine returns): with x0, x1
the clipped box's sides, text x = x0 + 2 · ⌊(x1 − x0) / 4⌋ − 4 · length (h0:42c34–0x42cf6, through h0:3e562 /
h0:3e59a), the row the gadget's own (one pixel lower when lit). Unclipped (length ≤ 18) that is x = 8c, DOS's column.
A word whose box reaches past x 320 (c + length ≥ 40: its last letter at column 39 or later) is centred in what is
left: x = 156 + 4c − 4 · length, 4 · (c + length) − 156 pixels left of DOS's x = 8c: 4 for a word ending at column 39,
8 for one a column past the edge, 4 more per further column, the letters past x 312 cut ("EXIT" at column 37 starts at
x 288 and keeps all four letters, DOS's "EXI"); from column 41 the box is empty, x = −4 · length, and no letter is drawn.
Pens: 0xDF unlit (read sign-extended), 0xD9 lit, the first letter again in 0xD1 unless lit (flag bit 5). So Curse's
Amiga does not cut a word at column 40 the way DOS does: near the edge its words move left and may keep more letters,
and a word at column 41 or later is not drawn at all. FS-UAE (s173, the title's "Play Demo Transfer Quit"): buttons
from 2 pixels left of columns 1, 6, 11 and 20 (each tile's outer 6 columns are see-through), 4 pixels apart, the
letters at the words' own columns, as read; no menu line was run to the edge. The Client draws no gadget for Curse or SotSB: their modules hold no Amiga interface art
(`cotab-amiga-art.md`: ALWAYS.TLB's interface and CURSE.FON not imported), so the Amiga pages stay off for them and
their menu lines keep DOS's cut under every setting (checked s173: `AmigaView.On` is set only when PoR's Amiga frame
art loads, `Program.cs`; s170's `AmigaView.MenuEdgeCut` is gone, so Curse's buttons and their shifted text are not
drawn: only DOS-style text). **PoR's Amiga** (read s171): the menu routine hunk 19 +0x4DD6 (every
caller found: its hunk-19 callers and the stubs in hunks 1, 4, 10, 13, 16, 22 and 25; the HMENU / yes-no wrapper hunk 4
+0x1910 calls it) draws the prompt with `Text()` from column 0 and each word, from column = the prompt's length + the
word's index in the line, character by character through hunk 25 +0xA4E, which draws nothing at a column of 0x28 or
more or a row of 0x19 or more (+0xA92–0xA9E); the word's BOOLGADGET (Flags 0, GADGHCOMP) is 8 · length + 2 wide with no
edge test, its complement clipped by the screen. So PoR's Amiga cuts the word at column 40 as well. The "clamps to 39 −
column" routine named before is not on this path (s170 cited hunk 19 +0xCD8, which is inside the treasure menu +0xA42).
The Client cuts on every Amiga menu line (`ExploreScreen.DrawLine`, `CombatScreen`'s lines; test
`CampPlayTests.Amiga_menu_lines_cut_a_word_at_the_edge`). PoR scripts reach the edge (`ecl.py dis` over the 29 blocks,
210 HMENU / WHO lines): two WHO prompts, the buccaneer's challenge (33 characters) and the lock picking one (30), whose
SELECT EXIT words run past column 39 (by the DOS layout, prompt + " SELECT EXIT": 45 and 42 columns); every HMENU line ends by column 38.
Not compared in FS-UAE. SotSB (s170): no script menu reaches the edge (178 HMENU and WHO lines of the 22 scripts checked
with `ecl.py --vm sotsb dis`: the widest, "PICK LOCKS BASH TOSS AN OBJECT LEAVE", ends at column 36 from column 1; a WHO
prompt is at most 25 characters, + " SELECT EXIT" ends at column 37), so the cut is not seen in play there. So a lit entry runs from its capital to two cells before the
next capital; where every word starts with its capital and one space separates the words, that is the whole word. Only
two lines in PoR v1.3 have a hotkey that is not the first character of its word (every length-prefixed string in
START.EXE and GAME.OVR scanned, the DS lines and the ECL HMENU words too): the rest-time menu "Rest   daYs …" (camp.md
"Rest-time menu": Rest lit also lights the D) and the icon editor's main line "Parts color-1 color-2 Size Exit"
(DS:07BF + 41, hotkeys P 1 2 S E): Parts lit lights PARTS and the COLOR of color-1 (the '-' green, the 1 white as a
capital/digit); color-1 lit lights its 1 and the COLOR of color-2 (its "color-" before the 1 green); color-2 lit only
its 2. **D** (camp Alter → Icon, '.' three times): exactly these cells; the area, camp, Alter, rest-time and yes/no
lines (Drop's question: No lit on entry, '.' lights Yes) light whole words, as predicted. `ExploreScreen.Draw` takes a
request's opening highlight (the yes/no routine's No, 0x2D9B9) before drawing it. The fight's and the shop's lines are
predicted the same and match as whole frames in the shop and fight captures. HMENU (0x1E17) builds its line as "~WORD
~WORD … ~WORD", and 0x8A40 lower-cases every capital, then deletes each '~' and upper-cases the character after it, so
each choice has one capital (its first letter; a choice of several words is one entry); no v1.3 HMENU word holds a
digit. **0x8A40 read whole:** (var line, out keys); keys := ''; for i := 1 to the line's length at entry: a character in
the set CS:154D (the unit at 0x74D3: '0'–'9' and 'A'–'Z') gets +0x20, so a digit would become 'P'–'Y', a capital; a '~'
is deleted (System Delete), the character now at i is upper-cased (UpCase) and appended to keys, the hotkey list (at
most 40). The loop keeps the entry length, so after a delete it walks the copies of the last character left past the new
length (lower-cased, never drawn). Client `AmigaView.TildeCase` follows the set and the second '~' (the Amiga copy, hunk
4 +0x17A0: the same set and '~' rule, walking to the current strlen, and a space not before a '~' stored as 0xFF, drawn
blank); no v1.3 line shows the difference (no digit, no "~~"). A one-choice HMENU passes 15 for both colours (all
white). Client: `ExploreScreen.DrawLine` (also behind the party-menu pages' `PartyMenuScreen.Line`, so the camp's icon
editor).

## The list window (0x2D669) — P, E

`tools/scripts/por_listwin_oracle.py` runs 0x2D669 whole with the menu routine 0x2CC8C under it (KeyPressed / ReadKey
answered from a key script, GetTime 0, the text draws START 0x76B6 / 0x726F / 0x4047 trapped and logged) on 1500
generated lists, windows, colours, words and key scripts (fixture `program-v1.3/list_window.json`).
`ListWindowRoutine` (Client) is the routine as one loop over `ListWindowSteps`; `ListWindowProgramTests` replays every
case: the position, the window top DS:6B29, the menu cell DS:6B2B, the entry and key returned, the menu line of every
pass and the whole draw log outside the menu routine are equal in the 1468 cases that stay inside the list (32
skipped: 0x2C8CF asked for an entry past the list, so the program read the interrupt table at 0000:0029).

| Routine | What it is |
|---|---|
| 0x2C8CF | entry k of a list (walks +0x2A; nil past the end) |
| 0x2C936 | the entries counted |
| 0x2CFE0 | the last entry with the label flag at or above index k (the head when it is one); 0x2D073 calls it and **never uses the result** (no sticky heading is drawn) |
| 0x2D073 | the rows from top t: the window's inside blanked (START 0x4047 x0, y0, x1, y1), then from y0 while an entry is left and the row ≤ y1: the text at (x0, row) through START 0x76B6 in c24 (label) or c22, then, when shorter than the width, START 0x726F(x0 + length, row, colour 0, width − length, ' ', 1) |
| 0x2D1A6 / 0x2D1F2 | the first non-space index (from 1, stopping at the length) / the last (down to 1) |
| 0x2D238 | the highlight: Copy(text, first, last − first + 1) at (x0 + first − 1, y0 + position − top) in c20 |
| 0x2D2D7 | the same text unlit: c24 for a label, else c22 |
| 0x2D3D2 / 0x2D502 / 0x2D594 | label skip, page, row step (combat-menu.md; `por_list_oracle.py`) |

0x2D669(prompt, word, c24, c22, c20, x0, y0, x1, y1, head, exit, var redraw, var position, var entry): a nil head
returns at once (position 0, entry nil, key 0; nothing drawn, DS:6B2B / 6B29 untouched). Else DS:6B2B := 1; the top
down to the position when above it, to 0 when past the count (each sets redraw); position + 1, one row up and past
labels upwards; the rows drawn when redraw is set, then redraw := 0. Each pass: the highlight; the menu line (word,
" Next" when count − rows > top, " Prev" when top > the leading labels, " Exit" with the flag) through 0x2CC8C(prompt,
line, c24, c22, c20, keypad 1, animate 0); the row unlit; then extended Home / End a row up / down, PgUp / PgDn a page
while Prev / Next shows; plain P / N a page **whatever shows** (they reach the routine only when the menu line holds
them as capitals, so only as the shown words' hotkeys in every v1.3 caller); 0 (Escape: the menu routine turns 27 into
0) or E: no entry, key 0; any other key: the entry and the key. The highlight is drawn wherever position − top puts
it, even outside the window (a caller's position below the window: the entry only moves the top up).

The 15 callers (arguments read at each call site; prompt / words): heal list 0x50E7 (no prompt, its own two words,
(2, 4)–(38, 15), no Exit flag), loot take 0x615F (the items prompt and its one word, (1, 4)–(38, 22), Exit), Buy
0x6E98 (the same shape), VMENU 0x8CD9 (its caller's), Display 0x18BE7 (none, labels colour **11**, (1, 4)–(38, 22),
Exit), creation 0x1A0F4 / 0x1A38A / 0x1A4DF / 0x1A821 (none, (1, 2)–(38, 22), Exit flag from its caller), Add 0x1CA7A
(its prompt and two words, (1, 2)–(38, 22)), Items page 0x222C9 (its entries, (1, 5)–(38, 22), Exit), coin lists
0x233B0 / 0x236AF (the coin prompt, no words, (12, 7)–(25, 13), Exit) and 0x25B14 (the same, (2, 2)–(15, 8)), spell
lists 0x271EF.
Every other caller passes 13 / 10 / 15. The Client's pages match these (Display's colour 11 is
`SpellPageLayout.LabelColour`). The oracle also runs START 0x76B6 / 0x726F / 0x4047 with the arguments 0x2D669 and
0x2CC8C pass; the DOSBox-X frames above (the race list, the area command line, the hall's party menu) were pixel-equal
for the windows START 0x41F8 / 0x3F10, the strings 0x76B6, the glyphs 0x726F, the row-24 lines (0x7C85), the menu line
and the party list.
