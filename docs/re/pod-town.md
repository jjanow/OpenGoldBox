# Pools of Darkness (DOS v1.10): shops, the vault, ROB and the town traces

Session s176 (lane H). Units `tpov_0052` (shop), `tpov_0046` (vault), `tpov_00aa` (items, View), `tpov_00b5` (money
screens), `tpov_004c` (temple), `tpov_0102` (level and class tables); `pod-routine-ledger.md` "Ledger by PoD unit".
Addresses are `pod110` Ghidra units (OVR offset = the unit's file offset + the offset). No game text is quoted here
beyond menu words.

## 1. How a town venue is reached

- **Shop:** ECL 0x3C (`tpov_0040:251f`) on stock set s (1-11; pod-ecl.md section 3.1). The scripts set $0004 := 1 and
  **$0028 := 16** (global byte 0x27, the price class) first. Example: script 16 (Phlan) at map 17 square (4,10),
  event 47 (the bowyer), 0x3C #3.
- **Vault:** COMBAT with no monsters and global byte 0x30 ($0031) = 1 (`tpov_0046:000e`). Script 18 (Elminster's
  pool) offers STORAGE in its HMENU while $00A2 ≠ 1 (also scripts 1 and 24).
- **Temple:** COMBAT with $0014 = 1 (`tpov_004c:0b3c`; trace `temple_heal`).

## 2. The shop (`tpov_0052`)

The screen `tpov_0052:071e`: DS:880C := 1, the pool DS:A7BE (12 bytes: platinum, gems, jewelry dwords) cleared,
the stock (the treasure list DS:A7CA) named, then the menu **Buy View Take Pool Share Appraise Exit** (Take and Share
only while the pool holds something: `tpov_00b5:0e45`); Up / Down pick the member (`tpov_00aa:2f7b`); 0 Buy
`:0484`, 1 View `tpov_00aa:0c9d`, 2 Take `tpov_00b5:0b93`, 3 Pool `tpov_00b5:0453`, 4 Share `tpov_00b5:0567`,
5 Appraise `tpov_00b5:0eb7`, 6 Exit (with money left in the pool a yes/no question first).

**Buy** `tpov_0052:0484` (`PodShop.Price`, `PodShop.Buy`): the list `:00d2` (rows of 30 columns, as Curse's: the
price's digits end at column 30, the name over the start; the row is left in the item's name field: DOSBox-X's saved
copy holds it), the funds header `:0020` ("Personal funds" = the member's platinum word 0x14B, "Pooled funds"). On a
pick: price = value word +0x3A by the class (1, 2, 4, 8: shifted right 4, 3, 2, 1; 16 as is; 32, 64, 128: shifted
left 1, 2, 3; 16-bit), × the count +0x39 when above 1 (16-bit), 0 → 1. **Who pays:** the member when its platinum
covers the price (16-bit compare); else, when member + pool (signed 32-bit sum) covers it, the member's platinum goes
to 0 and the pool pays the rest; else the "not enough" box (`tpov_00ec:1aac`). Payment happens only after the copy
step took the item. Escape leaves (DS:AAE6). Original bug fixed: a class not in the eight leaves the price word
unset (the program charges stack residue; `original-bugs.md`); the engine charges the value.

**The copy** `:035e` (`PodShop.Copy`): the carry test `tpov_00aa:2dd0` with the stack flag 1, refused → its message;
else a 63-byte copy, link +0x2A cleared, appended to the member's items; a counted item is joined with a like one
(`tpov_00aa:1c04`, not ported here); the stat recalculation `tpov_00ec:0ebf`.

**The carry test** `tpov_00aa:2dd0` (`PodShop.Refuses`): after `tpov_00ec:0ebf`. Refused when the item count 0x1A6 >
15 and the item does not stack, or carried weight 0x1E1 + the item's weight (word +0x37, × count when not 0; 16-bit)
is above (short)(allowance + 1500), compared as signed 32-bit. Stacks: flag set, count ≠ 0, and a carried item with
equal +0x2E..+0x33, +0x36, word +0x37, +0x3C (< 2), +0x3D, +0x3E. The allowance `tpov_00ec:178d` by the strength code
`tpov_00ec:15e2` is Curse's table (`Carrying.AllowanceForCode`; the oracle's carry cases agree).

**The recount** in `tpov_00ec:0ebf` (`PodShop.Recount`): 0x1A6 := items; 0x1E1 := Σ weight × count + the three money
words. The rest of that routine (readied slots 0x1AB.., hands 0x1DF, AC, THAC0, 0x1F1..0x1FD) is not ported here. Buy pays
**after** the copy step's recount and does not recount again: the saved weight still counts the platinum paid
(DOSBox-X: 960 → 1020 for a 60-weight item bought for 1). A host must not add a recalculation after the payment.

## 3. Evidence

- Oracle `tools/scripts/pod_shop_oracle.py` → `tests/fixtures-private/pod/program-v1.10/pod_shop.json` (900 cases:
  300 carry, 300 Buy, 300 ROB), `PodShopProgramTests`: all equal (Buy cases with an unknown class excluded: the bug).
- DOSBox-X purchase (`trace_shop_buy`, `after/`): Binky (200 platinum) buys the bowyer's Staff Sling (1): platinum 199,
  item count 6, carried weight (word 0x1E1) 960 → 1020, the copy appended; every non-pointer byte of the record and items equal
  (`Pod_purchase_equals_DOSBox_byte_for_byte`).
- Traces (`PodTraceReplayTests`, equal to their end): `shop_buy` (40 instructions, 0x3C #3), `vala_addexp` (39, ADD
  EXP 0x41 #1, 500 at script 37's Vala; ends inside a WAITKEY), `vault_deposit` (31, the vault from script 18; ends in
  the next HMENU). Saves and keys: the fixtures' README.

## 4. The vault (`tpov_0046:000e`)

DS:880C := 10, the redraw; `tpov_006e:0450` (a save-folder test: machine) or leave; the treasure list freed, the
slot's vault read into the treasure buffer (`tpov_006e:30b1`: 12 money bytes to DS:A7BE, then the items); the menu
**View** (0), **Take** (1, while the vault holds money or items), **Pool** (2), **Money** (3, while the member has any
of the three words), **Items** (4, while the member has items), **Exit** (5). The dispatch (`:0164`–`:024a`, read with capstone: Ghidra leaves it undefined; stub entries resolved in
GAME.EXE): 0 View `tpov_00aa:0c9d`, 1 Take the loot's `tpov_004f:0f77`, 2 Pool `tpov_00b5:0453`, 3 Money the coin
drop `tpov_00aa:2a8a`(0) (in mode 10 its prompt says deposit), 4 Items `tpov_00aa:1067` then the redraw
`tpov_00ec:2ed1`, 5 Exit; Up / Down change the member (`tpov_00aa:2f7b`); Escape = Exit. Exit: the name DS:93D4 +
`tmpvault.dat`, the writer `tpov_006e:3314`, the treasure reset `tpov_00ec:3e0e`. Money: "Select type of coin", the
amount, the word → the vault's dword (`PodVaultRules.DepositMoney`; read s176: the amount input `tpov_00b5:019b` takes
the member's word as its maximum, then the drop `tpov_00b5:0966` in mode 10 lowers the word and the carried weight and
raises the vault's dword; no other limit). Items: the items page's Deposit (entry 3 of `tpov_00aa:1067` in mode 10,
read s176, `PodVaultRules.DepositItem`): the let-go test `tpov_00aa:0f54` (a readied item is refused, a flagged scroll
asks), a 63-byte copy at the **end** of DS:A7CA with its link cleared, the item off the member, the recount. The save
step renames `tmpVault.dat` (pod-save.md). DOSBox-X: 75 platinum
and one item deposited, `TMPVAULT.DAT` equal but the item's name field (rebuilt by the naming routine for display).
(The list position and the readied case, open until s176, are read: end of the list, refused.)

**The loop, ported whole (s183):** `PodVaultLoops.Menu` against `tools/scripts/pod_vault_oracle.py` (fixture
`pod/program-v1.10/pod_vault.json.gz`, 400 / 400 equal, `PodVaultLoopsProgramTests`; read with capstone over GAME.OVR,
unit at 0x3253). Start: DS:880C := 10, DS:C578 := 1, the clear `tpov_00ec:2ed1`, DS:C578 := 1, the party list
`:07c0`; the save-folder test `tpov_006e:0450` failing resets the treasure (`tpov_00ec:3e0e`) and leaves. The treasure
list freed node by node (root `0670:03ED`), its head nil, the vault read `tpov_006e:30b1`, DS:AE62 := 0, the lit word 1.
Each pass: the word table DS:AB0E zeroed (root `0670:046E`, 40 bytes), the entries (Take while `tpov_00b5:0e45` finds
money in the pool or a node on the list; Money while any of the member's words +0x14B / +0x14D / +0x14F is above 0; Items
while +0x1A7 is not nil), the menu `tpov_0108:1009`("", DS:3196, 1, 0) with the lit word kept between passes. With
DS:AAE6 set: Escape clears it and is Exit; Up / Down: the member's line unlit (`tpov_00ec:0987`(member, 0)), the member
picked (`tpov_00aa:2f7b`), the line lit; any other extended key does nothing. Money is the coin drop `:2a8a`(0) (no page
box) then the box cleared (root `047F:0F07`(1, 17, 38, 22)); Items is followed by the clear. View's and the Items page's
redraw flag [bp-0Bh] is written and never read. Exit: DS:93D4 + CS:0001 "tmpvault.dat" to the writer `tpov_006e:3314`,
then the treasure reset. On the host (`PodHostScreens.Vault`): Take is the loot's take (`PodAfterCombat.Take`), the
folder test always passes (a machine check on the save folder), the game mode is put back after the visit: the vault leaves DS:880C at 10 and COMBAT's tail (`tpov_0040:12d8`) sets it to 3 while global byte 0x21 = 0, else 4 (`EclVm.PodCombat`, `CombatEndGameModes`; s215 W3); the host's restore keeps a later View out of the vault's Deposit mode.

## 5. ROB (0x28, `tpov_0040:1556`)

Sorted s176 (`PodRob`): money `tpov_0055:1314` = Trunc(word × (100 − pct) / 100.0) in TP Real (`root:9352` is
Trunc: CH = 0 into `root:92cc`; Round would be `root:935a`), the same as Curse's (`EclPartyRules.RobMoney`); the
pod-ecl.md's old question "Trunc or Round" is closed. Items `tpov_0055:1399`: the chance is a by-value byte, so it **starts
again from operand 3 for each member** (the VM had carried it across members: fixed) and is lowered in place over
one member's items. **The per-item carry-over is ported as is**: PoR, Curse and SotSB do the same, the ports keep it,
and it plays as a rule (each heavy or bulky item lowers the chance for itself and the member's later items), not a
fault. A readied
item goes through the unready `tpov_00aa:1845`, which works on the current character DS:9CEE (its hands, slots and the
item handler `tpov_00aa:1675` for +0x3E ≥ 0x80): a whole-party ROB unreadies on the wrong member (original bug,
fixed: the VM calls `PodUnready(member, item)`, default clears +0x34). Then the removal `tpov_00ec:18ef`.
No recount (s215 lane W4): neither the handler `tpov_0040:1556`, nor `tpov_0055:1399` (callees `tpov_00e2:1374`,
`tpov_00aa:1845`, `tpov_00ec:18ef` only), nor `tpov_0055:1314` or the unready calls `tpov_00ec:0ebf`, so the item
count 0x1A6 and the weight 0x1E1 keep their old values until the next recount (DESTROY ITEMS does recount). The VM
matches (test `PodVmTests.Rob_takes_items_without_a_recount`). Since s215 W4 the game attaches `PodUnready` to the
program's unready with its item handler (`PodHostScreens.RobUnready`, `PodReady.Ready` / `Handler`), before only +0x34
was cleared, so a taken effect item (kind 0x80 and above) left its effect behind; test
`PodHostWiringTests.Rob_unready_runs_the_item_handler_on_the_member`. A cursed readied item keeps +0x34 and goes all
the same; the program's "It's Cursed!" line on that path is not shown.

## 6. Not ported yet

The Items page's and View's loops as loops (their entries, rows and calls are in section 17; the oracle
`pod_view_oracle.py` "view" and "items" cases and their fixture are ready). Ported since: Lay / Cure (section 20),
Trade item (section 21), the coin screens and Take (section 22); `:1050` and `:22b1` are not routines. Ready / unready,
item names, the class change, Use and the screens: sections 12-17 (s176 lane H3). Partners and verdicts: the ledger.

## 7. The temple (`tpov_004c`, `PodTemple`)

`:0b3c`: DS:880C := 1, the redraw, the pool cleared; the menu **Heal View Repair Exit** (Up / Down the member, Escape
= Exit); 0 the heal list `:062e`, 1 View, 2 Repair `:0921`, 3 Exit. **Free**, as SotSB's: no price anywhere.

The heal list `:062e`: eleven rows, each the name of spell DS:08CB + row (0x25 0x27 0x03 0x3A 0x47 0x24 0x43 0x4B 0x2B
0x71 0x66), the member's HP "cur/max" below (colour 13 below max, 15 at max), the words "Heal Exit". The dispatch
(rows 0..10; a twelfth value, Exit, cannot be picked). After an entry the list is shown again (`:08f8` jumps back to
`:06e0`); it is left only on Exit or Escape (`[bp-0xd]` set at `:084b` / `:08ea` / `:08f4`; read s200 on pod110):

| Row | Entry | What it does |
|---|---|---|
| 0 | `:0053` | without effect 0x21 the cast-anyway question; with it or on Yes 0x21 removed |
| 1 | `:00c4` | any of the diseases DS:4012..4015 (0x1F 0x22 0x2B 0x2C): all four removed under the lock DS:A7DB, recalculation `tpov_00e2:186e`(0), the cured line; else the not-diseased line (no question) |
| 2–4 | `:0199`(1..3) | heal 1d8, 2d8 + 1, 3d8 + 3 (bytes); **no test** of the member's state (the heal routine has its own) |
| 5 | `:0199`(4) | Heal: max HP − HP − 1d4 (0 when HP + the roll is above max HP), then 0x21 and 0x44 removed, recalculations 1 and 2 |
| 6 | `:03de` | with 0x37: HP 0 → 1, 0x37 0x16 0x0F removed under the lock, in play 1, status 0; else the question, Yes does nothing |
| 7 | `:02fd` | status 6 or 1 with race byte 0xAD ≥ 1 (signed): Raise Dead's routine (DS:A7D5 = 0x4B through [DS:AC6A]); else the question (three texts: race below 1, status 8, alive), Yes does nothing |
| 8 | `:04b0` | a cursed item (+0x36 ≠ 0) or effect 0x24: Remove Curse's routine `tpov_00bb:3336`; else the question, Yes runs it |
| 9 | `:054e` | status 7 → 0, in play 1, HP 1; else the question, Yes does nothing |
| 10 | `:05a9` | an ability byte 0x151 + k below its maximum 0x15F + k (k 0..6): Restoration's routine (0x66 through [DS:ACD6]); else the question, Yes runs it |

The question `:0000`: the member's name and text (`tpov_00ec:0084`(member, text, 0, 0)), then the yes / no menu
`tpov_0108:2254` with the prompt DS:2577 (default No, DS:5363). The lines (s211 lane E, read on pod110; catalogue keys
`PodTemple.*`, `src/GoldBox.Data/Pod/PodTextCatalog.cs`):

| Key | String | Read at | Row |
|---|---|---|---|
| `CastAnyway` | DS:2577 (image 0xC3E7), the yes / no prompt | `:0000` | every question |
| `NotBlind` | DS:25F2 (0xC462) | `:007a` | 0 |
| `NotDiseased` | CS:00AB (GAME.OVR 0x3917), said, no question | `:010d` | 1 |
| `Cured` | CS:00BB (GAME.OVR 0x3927), said | `:016a` | 1 |
| `NotPoisoned` | CS:03CD (GAME.OVR 0x3C39) | `:0416` | 6 |
| `CannotBeRaised` | DS:2644 (0xC4B4) | `:036a` | 7, race below 1 |
| `Gone` | DS:266D (0xC4DD) | `:037e` | 7, status 8 |
| `NotDead` | DS:2696 (0xC506) | `:038c` | 7, alive |
| `NotCursed` | DS:26E8 (0xC558) | `:0522` | 8 |
| `NotStone` | DS:2711 (0xC581) | `:0566` | 9 |
| `NotDrained` | DS:273A (0xC5AA) | `:05fc` | 10 |

The CS strings sit in `tpov_004c` itself (the unit starts at GAME.OVR 0x386C); SotSB's catalogue had already paired
the first two as `Msg.SotsbNotDiseased` / `Msg.SotsbIsCured`. **Repair**
`:0921`, every party member: 0x44, 0x21 and the diseases removed; the poison cure of row 6; status 6 with race ≠ 0:
Resurrection (0x69 through [DS:ACE2]); status 7 → 0, in play 1; Restoration while an ability is below its maximum
(the engine stops after 64 casts: the program would hang if the routine raised none); recalculations 0..5; HP := max
unless status 8; status 4 → 0, in play 1.

**The heal** `tpov_00e2:212c`(member, amount, flag) (`PodTemple.HealRoutine`): only for status 0, 1, 4 or 5 (the set
constant CS:210C = 0x33), and with flag ≠ 0 only below max HP; HP + amount capped at max; out of play, status 5 → 4,
and status 4 → 0 with in play 1 unless DS:880C = 5. Original bug, fixed: the sum is a byte (HP 250 + 10 wraps to 4,
under the cap); `asProgram` keeps it.

## 8. The money layer (`tpov_00b5`, `PodMoney`)

Curse's routines on PoD's three words (kinds 0..2: 0x14B, 0x14D, 0x14F), the weight 0x1E1, the NPC byte 0x147 and the
pool's dwords DS:A7BE. The carry test `:005e`(member, n, room): overloaded when weight + n as a **signed 32-bit** sum
is above the limit `:0000` (allowance `tpov_00ec:178d` + 1500, a word); room = limit − weight (0 when above), else 0.
So PoD's money moves cannot wrap the weight (PoR's 16-bit test could). AddPlatinum `:010d` (the rest to the pool),
Trade `:0368` (refused when the receiver would be overloaded), Pool `:0453` (members with 0x147 = 0 or 0xB3; DS:AE62
:= 1), Share `:0567` (Curse's: the share, then one coin of the remainder when one coin fits, then the remainders to
every member up to its room; n = 0 with money: run-time error 200), Drop `:0966` (into the pool in modes 6, 1, 10),
Take `:09f5` (refused when overloaded, cut to the pool), the flags `:0e45`.

## 9. The Items page entries (`tpov_00aa`, `PodItems`)

The page `:1067` (entries Ready Use Trade Drop/Deposit Halve Join Sell Id). The let-go test `:0f54` (Trade, Drop,
Deposit, Sell): readied refused; a scroll (`tpov_00bb:6c36`) with a spell byte +0x3C..+0x3E above 0x7F asks (default
No). Halve `:1b54` = Curse's. Join `:1c04` = Curse's plus the hidden byte +0x35 compared (the other item's
+0x3C..+0x3E are compared with themselves, as in Curse: only +0x3C < 2 counts). **Sell** `:21e2`: price = value / 2;
a stack of ammunition (type 0x1E or 0x0C) count × that (16-bit) / 20, any other stack count × that (16-bit); the
question (default Yes); the item goes (price 0 throws it away), the price in platinum: overloaded, the room to the
member and the rest to the pool's platinum; the page's recount follows. **Id** `:2564`: the question (default Yes);
20 platinum from the member, else member + pool (signed 32-bit) with the member's platinum to 0; paid: hidden bits
+0x35 & 7 cleared (0 already: the money is spent anyway). **Appraise** `tpov_00b5:0eb7` (the shop's entry 5): the
menu Gems Jewelry Exit while the member has either; the word − 1, the value by a 1d100: gems 5, 25, 50, 250, 500,
2500; jewelry Random(n) + base (50 + R(450) … 1000 + R(5000), SotSB's halved bands); Keep (one coin fits, items < 16)
appends a 63-byte item (type 0x2F, name word 0x7A gem / 0x7B jewelry, value, weight 1); otherwise the whole value in
platinum (AddPlatinum). Original bug, fixed as Curse's: with no items the kept item is lost.

## 10. Random treasure and Take (`PodTreasureMaker`)

TREASURE's id 255 (`tpov_0055:1abe`): no type roll; always the same magic-user scroll template (type 0x27, name words
0x66 0x27 0x28, +0x32 = 1, weight 1, value 3000) with three spells, each a 1d126 drawn again until the spell's casting
class (DS:651A + 16·id, field 0) is 2. The treasure screen's Take (`tpov_004f:0f77`): money in the pool → the money
screen `tpov_00b5:0b93`; else the item Take `tpov_004f:0e4b`: the picked item through the copy step `tpov_0052:035e`
(refused: it stays), then off the treasure list; until the list is empty or Escape.

## 11. Evidence (s176, lane H2)

Oracles (fixtures under `tests/fixtures-private/pod/program-v1.10/`): `pod_temple_oracle.py` 800 cases (eleven rows,
Repair, the heal), `pod_money_oracle.py` 700 (the seven money routines), `pod_items_oracle.py` 1000 (let-go, Join,
Sell, Id, Appraise with the program's Random), `pod_treasure_oracle.py` 300 (the random scroll); all equal
(`PodTempleProgramTests`, `PodMoneyProgramTests`, `PodItemsProgramTests`, `PodTreasureMakerProgramTests`). DOSBox-X,
byte for byte on the slot-B saves (`PodTownDosboxTests`): a sale (`trace_shop_sell`, 900 platinum for the bow), a
temple Cure Light Wounds (`trace_temple_cure`, HP 59 → 60), a treasure item Take (`trace_treasure_take`).

## 12. Ready / unready and the item handler (`tpov_00aa:1845` / `:1675`, `PodReady`)

Ready `:1845`(item) works on the current character DS:9CEE. Readied (+0x34): cursed (+0x36) → the "cursed" box;
else +0x34 := 0 and, for kind +0x3E above 0x7F, the handler with readied 0. Not readied, a code (the last failing test
wins): 3 when hands 0x1DF + the type's hands (ITEMS byte 1) are above 2; 2 when the type's slot (ITEMS byte 0) 0..8
is taken (pointer 0x1AB + 4 × slot), or slot 9 with the second ring slot 0x1D3 taken (the message names slot 9);
type 0x1E with the arrow slot 0x1D7 taken (naming 11); type 0x0C or 0x4A with the bolt slot 0x1DB taken (naming 12);
the class bits (ITEMS byte 13 AND 0x17B) none → 1. Code 0: +0x34 := 1, the handler with readied 1. Messages through
`tpov_00ec:1aac` (stub 00EC:007F; row 24 blanked, the text at (0, 24) in colour 10, the game-speed delay `root:550a` =
global byte 0x11 × 100 ms, row 24 blanked: no key wait, the page and list stay; read s186): 1 the wrong-class line, 2 the already-using words + the slot item's name (`tpov_00ec:0484`), 3 the hands-full line except
in a fight (DS:880C = 5) for a computer-controlled character (0x1F0 ≠ 0). SotSB's `tpov_0100:1c0f` on PoD's record
with two bolt types (as PoD's stat pass `tpov_00ec:0ebf`).

The handler `:1675`(readied, item) by kind & 0x7F: 0 DS:AE80 := 1 and the item's effect `tpov_00e2:00bd`(id +0x3D,
record, item, removed); 1 readied: the fifth-level magic-user slots 0x193 doubled (a byte), unreadied: 0x193 := DS:77BA
+ 9 × the magic-user level (`tpov_0102:1276`(5), capped 2..29), then the memorised spells 0x1E..0xAA of class 2 and
level 5 (spell table DS:651A) counted from 0 and each past 0x193 forgotten (SotSB's count started from stack residue;
PoD's from 0); 3 and 5 the Strength recount `tpov_00e2:186e`(0); 9 unreadied: effect 0x17 removed (`tpov_00e2:0104`).

## 13. Item names (`tpov_00ec:0484`, `PodItemNames`)

`:0484`(record, item, y, x, column, draw) builds the name in the item's +0 (each step cut to 40): with the column
flag " Yes  " / " No   " (readied); "* " when the party (DS:9CF2, linked by +0x1E3; the scan stops at the first) holds
effect 5 and the item's +0x32 or +0x33 is above 0 (signed) or it is cursed; the count +0x39 and " " when above 0 (every
type: SotSB's type-0x49 rule is gone); the visible words (+0x2F..+0x31 not 0, hidden bit 3 − k of +0x35 clear; the
word table DS:333F, 21 bytes each) from the third down, each with "s " (the plural, once, count ≥ 2) or " ". Plural:
the only visible word; the first when more than the first two are visible and the type is not 0x37; the second when
the first is hidden; the third of type 0x37; any word of types 0x1E, 0x05, 0x07, 0x0C unless +0x31 is 0x5D. With the
draw flag the name is drawn at (x, y) in colour 10 (root 047F:0354).

## 14. Human Change Classes (`tpov_0102:0e0c`, `PodClassChange`)

Start-menu H. On the current character DS:9CEE: status 0x1ED ≠ 0 → the conscious-humans-only line (bottom line,
`root 047F:0CC0`, colours 14 / 0); not a human (`:0bf2`, race 0xAD = 5) or an old class held (`:0af3`, the first old
level 0x158 + k not 0) → the name and the does-not-qualify words (4 / 15). Then the list with its heading (CS:0DDE,
not pickable) and
the race's classes (DS:6F57 + 14 × race, a signed count) that qualify (`:0c3b`: not the current class `:0b4a`; every
ability the current class needs at 9 or more (DS:708F + 6 × class) at 15 or more; every ability the new class needs
at 17 or more; the alignment 0x167 among the new class's, DS:70F5 + 10 × class). None: the same refusal line,
the list freed. The menu (`tpov_0108`, its word at CS:0DEE, 22 × 38): Exit leaves (answer 0x11, the list is not freed: a leak
with no effect in play), another key shows it again; a pick finds the class by comparing the line with the class
names DS:0E57 (27 bytes each; 7 when none matches). The change: experience dword 0x172 := 0, 0x168 := 2; the current
level (`:0ba1`) into 0x158 + the current class; 0x139 := 0x138, 0x138 := 1; the current level byte := 0, the new := 1;
0x15F..0x165, 0x17D..0x197 and 0x1E..0xAA cleared; a cleric gets slot 0x17D = 1, a magic-user slot 0x18F = 1 and the
spells 0xBD 0xC4 0xBE 0xC7 known; 0xAE := the class; the name, the CS:0DF5 words, the class name and a full stop
(10 / 0); the memorised
spells cleared again; the recalculations `:02f5` (which runs `:0738` saves and `:0970` thief skills), `:0594`,
`:06d7`, `:0738`, `:0970`; every item whose class bits miss 0x17B and that is not cursed is unreadied. The answer is
the class. `:1362` is an empty routine.

## 16. Use (`tpov_00aa:1e0a`, `PodUse`)

The Items page's Use (`:1067`, entry 1: the item must be readied, else "Must be readied" on row 24 for the game-speed delay, `tpov_00ec:1aac`; then only a scroll (`tpov_00bb:6c36`)
or an item with power +0x3D and kind +0x3E below 0x80 goes on) runs `:1e0a`(item, var done) on DS:9CEE. DS:AE61 := 0.
A scroll: DS:AB3A := the item, the spell from the list `:30f3`(2, 1) (SotSB chose kind 7 for a bundle; PoD always 2:
the rows `tpov_00bb:09de`(2) = `:0858`(0, 0) on DS:AB3A alone, every non-zero scroll byte unless unidentified, and the
spell menu `tpov_00bb:0123`(1), "Choose Spell:" with Cast and Exit; index −1 at first; read s186);
else power above 0 and kind below 0x80: DS:AE61 := 1, the spell = power AND 0x7F. No spell: done := 0 (DS:AE61 stays 1
for an item of power 0x80). In a fight for a character not computer-controlled (0x1F0 = 0) stub 00EC:00E8 first; an
item that casts shows the name and the CS:1DF1 words (colours 10 / 0), in a fight the CS:1DFE label at (10, 23) and its name at (23, 5),
outside the name at (22, 1). A scroll is read when the magic-user level or the cleric level (`tpov_0102:1276`) is above
0, or the thief level is above 9 and a 1d100 (`tpov_00e2:1374`) is at most 75; else the name and the failed-read word
(CS:1E04) and no cast (done stays as the caller set it: 0 from the Items page). The cast is `tpov_00bb:121c`(spell,
ai 0x1F0, 0, var done) with DS:AE61 := 1 just before it, a scroll's cast too (so no memorised copy is marked spent;
read s186). DS:AE61 := 0; in a fight a spell with table byte 11 (DS:6525 + 16 × spell) set: done :=
`tpov_00ec:2cf6`(record), which ends the turn (combat record bytes 0, 3, 5, 6 cleared) and answers 1, so a scroll a
thief failed to read in a fight loses that spell anyway (kept as the program; a question for the user). Done: a
scroll loses the spell (`tpov_00bb:6c6b`); an item with charges +0x3C loses one of its count +0x39 when above 1, else
a charge, and leaves the list at 0 (`tpov_00ec:18ef`). The first call in a fight is `tpov_00ec:324c` (52 bytes: `tpov_0135:00e5`, then `tpov_0135:0a4d`(8, 0xFF, the active creature's cell + 3): the view centred on it; presentation, s215);
the message routine is `tpov_00ec:1b08`, then `tpov_00ec:1bef`.

## 17. Town screens (`PodTownScreens`)

- **Shop menu** `tpov_0052:071e`: DS:880C := 1 (old mode to 880D), the pool cleared, the stock named (`tpov_00ec:0484`
  with no record and no column), the words DS:3081 "Buy View Take Pool Share Appraise Exit": all while the pool holds
  money (`tpov_00b5:0e45`), else without Take and Share. Up / Down pick the member (`tpov_00aa`'s stub 0x4D). The keys:
  0 Buy, 1 View = the View page `tpov_00aa:0c9d` (its Items page within, in mode 1: Sell and Id), 2 Take, 3 Pool, 4 Share,
  5 Appraise, 6 Exit (Escape with DS:AAE6; with money in the pool a question first); on leaving DS:880C := DS:880D
  (read s181; the host's shop sets and restores the mode the same way).
- **The picture in a venue** (read s233, `tpov_00ec:2ed1` modes 1 and 10): the PIC in slot 0 (DS:AA35 / AA5D) is drawn again at (3, 3).
  The slot is freed (`tpov_0111:096e`) by a script's start, a fight and an outdoor picture, not by a closing PICTURE or COMBAT's end, so
  a second vault visit from Rolf's menu (script 24) still shows him. `PodViewFlags.LoadedPicture`, `PodViewWindow`.
- **The loops** (s182, `PodShopLoops`, against `tools/scripts/pod_shop_loops_oracle.py`, fixture
  `pod/program-v1.10/pod_shop_loops.json.gz`, 566 / 566 equal): the menu `:071e` and Buy `:0484` ported whole. The menu:
  DS:880D := DS:880C, DS:880C := 1, the text area cleared with DS:C578 = 0 (then 1), the party list `tpov_00ec:07c0`,
  the pool cleared (root 0670:046E, 12 bytes), DS:AE62 := 0, the stock named; each pass the entries (`tpov_0108:00cb`(6)
  with money in the pool, else 0 1 3 5 6 added one by one), the lit word kept between passes (1 at the start), the menu
  `tpov_0108:1009`(DS:278C, DS:3081, 1, 0); an extended Up / Down goes to the member keys (no entry), an extended
  Escape is 6. Exit with money in the pool: the box lines DS:2312 (colour 10, cleared first) and DS:2363 (colour 15)
  at (1, 17)–(38, 22), the yes / no `tpov_0108:2254` (default Y): N leaves, else the box cleared (root 047F:0F07).
  After Buy, Take and Appraise the text area is cleared, after Pool too when Appraise's flag ([bp-8]) is set; then the
  party list. Before any Appraise that flag is the stack's leftover (machine artifact: taken as 0). **Buy** `:0484`:
  root 0142:00d4(0), DS:7FF8 := 1, the lit node the stock's first, top 0; each pass the funds `:0020`, the list
  `:00d2`; 0x1B with DS:AAE6 (Exit or Escape) leaves; else the picked item's price (section 2), the payment, then on
  a purchase the member's name + DS:2297 " buys " (a counted item, +0x39 > 0) or DS:22C0 + the item's name on the
  message row `tpov_00ec:007f`, or DS:22E9 when the money does not cover it. Original bug fixed: with an empty stock
  the list hands back no node and Buy buys the item at 0000:0000 on every pass (`original-bugs.md`): Buy is left.
  The funds' right-aligning (root 047F:0FF0) keeps the first 10 characters of a longer number.
- **Buy** `:00d2`: per stock item (list order) a value of 0 is set to 1 in the item, the price by the class (global
  byte 0x27), the 30-column row (section 2) written into the name field; the list window (rows 1.., column 1), the
  heading "items : " (DS:2AC0) and the word "Buy" (DS:3058); after the menu the names are built again. **Funds**
  `:0020`: rows 20 / 21, "Personal funds:" + the member's platinum word and "Pooled funds:  " + the pool's platinum
  dword (signed), each right-aligned in 10 columns (root 047F:0FF0), colour 15.
- **View** `tpov_00aa:0c9d`: the page `:0041` (section 19), then the entries of DS:2D50 "Items Spells Trade
  Deposit Drop Lay Cure Exit": Items with an item; Spells with a memorised spell; Trade with money, not in a fight,
  unless an NPC who cannot trade (0x147 ≥ 0x80, 0x1EE ≠ 0, status ≠ 1); with money Deposit in the vault (mode 10) else
  Drop; Lay `:3249` (a paladin, or a paladin level 0x15B with the old classes active `tpov_0102:0c12`; not in a fight;
  status 0; no effect 0x6D); Cure `:32af` (the same with cures 0xAF above 0); Exit. Then 0 Items page `:1067`, 1 the
  spell list `:30f3`, 2 Trade `:274e`, 3 / 4 `:2a8a`(1) and `:063d`, 5 Lay `:3332`, 6 Cure `:3455`; the page is redrawn
  after 0..2. **The loop** (s181, `PodViewLoops.View`): done := 0 and DS:82E2 := DS:9CEE at the start, the page, a
  40-byte buffer DS:AB0E filled with 0xFF; until key 7 or done: the entries, DS:AAE5 := the routine's own lit word (1
  at the start), the menu `tpov_0108:1009`(CS:0C9C "", DS:2D50, 0, 0), Escape (0x1B) → 7 when DS:AAE6 is set, the lit
  word kept from DS:AAE5; a key outside 0..6 does nothing (the entries are built again); the page again only when done
  is clear and the key is below 3. On leaving: in a fight (mode 5) `tpov_0135:00e5`, then `tpov_00ec:2ed1`.
- **Items page** `:1067` (while 0x1A6 > 0; a count above 0 with an empty list loops forever: the recount is skipped,
  not a real record): the entries of the DS:2DA1 word list (Ready, Use, Trade, Deposit, Drop, Halve, Join, Sell, Id; the widget adds Exit):
  Ready; Use when 0x1EE ≠ 0, the global byte 1 is 0 and the mode is 2, 3 or 4, or a fight whose combat record (+0x1E7)
  byte 2 is set; Trade unless that NPC or in a fight; Deposit in the vault else Drop; Halve under 16 items; Join; Sell
  and Id in a shop (mode 1, global byte 0x13 ≠ 1; Sell not for that NPC). The title row 1 (NAME's items, colour 10),
  "Ready Item" at (1, 3) colour 15, the items from row 5 named with the Ready column. Ready `:1845`, Use (section 16),
  Trade `:1a95`, Deposit / Drop, Halve `:1b54`, Join `:1c04`, Sell `:21e2`, Id `:2564`; then the recount
  `tpov_00ec:0ebf`. **The loop** (s181, `PodViewLoops.ItemsPage`): the picked item starts as the list's head, the top
  row 0, the list's redraw flag and the heading flag 1, the lit word 1. Each pass: the count kept; the entries; every
  item named with the column (`tpov_00ec:0484`(0, 0, 1, 0)); the heading when its flag or DS:A7DD is set (root
  0142:01EF, the name line `tpov_00ec:1c22`(1, 1, 1), DS:1738 at x = the name's length + 4 on row 1 in colour 10, "Ready
  Item" DS:1761 at (1, 3) in 15; the redraw flag set, the heading flag and DS:A7DD cleared); the list `tpov_0108:1d45`
  (the call at `:1320`: DS:278C, DS:2DA1, 1, 5, 38, 22, the list, 1, 8, var redraw, var top, var picked) with its own
  lit word through DS:AAE5; Escape → 9 with DS:AAE6. On the host (s186) the heading is the player's page and the list
  one widget with the entries' word table and Exit on the menu row (`IPodPlayer.ListKeys`; before, a list then a
  second menu of the words). In a fight (the turn menu's Use `tpov_005f:09c4`, DS:AAE5 := 2, and View's Items) the
  combat record's byte 2 is item use allowed (1 from the round start `tpov_00a1:0000` unless a special square is under
  the creature), so Use is offered there; the turn menu's Use runs this page (`Fight.PodUse`,
  `PodHostScreens.FightItems`), and the use's cast `tpov_00bb:121c`(spell, ai, 0, var done) runs in the fight
  (`Fight.PodItemCast`): its third argument 0 means no announce; in a fight no combat-only question; the pick DS:AB3E
  (the turn menu's aim for a player, the AI's pick); picked: the cast's sound and picture, with DS:AE61 clear (a
  scroll: DS:AE61 is set only for an item that casts) the memorised copy marked spent (`tpov_00ec:186d`), the spell's
  routine; not picked: a player is asked DS:14D1 (No: aimed again), then DS:14FA and the copy marked spent with
  DS:AE61 clear. The fight's redraw `tpov_00ec:324c` before the message is `tpov_0135:00e5`, root 0142:017B and the
  map view on the arena's centre. View's Spells is the memorised list `:30f3`(0, 0, −1) (answer unused). The
  after-cast `tpov_00ec:2cf6` ends the turn (`PodFightViewTests.Fight_use_runs_pods_items_page_and_casts_an_items_spell`). On a picked item: Use not readied → "Must be readied" (DS:17DC, `tpov_00ec:1aac`);
  readied, a scroll (`tpov_00bb:6c36`) or power +0x3D above 0 with +0x3E below 0x80 → `:1e0a`(var done, item), done
  cleared outside a fight, the heading flag set while done is clear (any other item: nothing). Trade, Deposit, Drop and
  Sell run the let-go test `:0f54` first (readied: "Must be unreadied" CS:0F04 on the message row; a scroll with a spell
  byte above 0x7F: the name line, " was going to scribe from that scroll" CS:0F16 in the box, "is it Okay to lose it? "
  CS:0F3C, default No; the box cleared at the end). Trade sets the heading flag whether or not it ran. Deposit: the
  vault list's tail found; the item named without the column; in mode 10 only, the box (1, 21, 38, 22, colour 14)
  "Your " CS:1047 + name + "will be left in the vault" CS:104D, a key wait, a 63-byte node (GetMem) at the end of
  DS:A7CA with the item copied and its link cleared, the item taken off (`tpov_00ec:18ef`), the redraw flag set (outside
  the vault the entry only names the item). Drop: the item named, the box "Your " DS:178A + name + "will be gone
  forever" DS:17B3, "Lose it? " DS:13DB (`tpov_0108:2254`, default No): yes takes it off and sets the redraw flag; the
  box cleared (root 0142:0217). Id passes the redraw flag. After every pass with a list (a picked item or not) the stat
  pass; a changed count sets the redraw flag. A count above 0 with an empty list never reaches the recount and loops
  forever (an original bug, `original-bugs.md`: the port leaves the page). Confirmed: `pod_view_oracle.py` "view" 200
  and "items" 300 cases, every call in order, the list, the vault, done, DS:AAE5 and DS:82E2 equal
  (`PodViewLoopsProgramTests`).
- **Take** `tpov_00b5:0b93`: a row per coin kind whose pool dword is above 0 (signed): the coin's name (DS:1123 + 11k),
  " " and the amount; each row goes in front (jewelry first); the window rows 2..8 at column 2, the heading
  "select type of coin " (DS:166B) and the word "Select" (DS:2B8D). The picked row is parsed by `:0af2`, the amount
  asked and moved by `:09f5` (the whole screen: section 22).
- **DS:A7DB** is the effect lock (read by lane G, `pod-camp.md`): the temple's disease and poison cures set it
  around their removals so a removal's undo cannot add an effect. Closed here.

## 19. The character page (`tpov_00aa:0041`, `PodCharacterPage`)

The page (View's and Create's) on DS:9CEE (= DS:82DE): the screen cleared (root 0142:01C7); the name `tpov_00ec:1c22`
at (1, 1) (colour 12 when 0x1EE = 0, 14 for 0x1EF = 1 in a fight, 13 for 0x1EC ≠ 0, else 11); at (20, 1) the status
label and the status name (DS:1144 + 13 × 0x1ED, colour 10, at 27); gender (DS:1115 + 7 × 0x166) at (1, 3), the age
word 0xB0 and its word at (8, 3); alignment (DS:107C + 17 × 0x167) at (1, 4); race (DS:103D + 9 × 0xAD) at (20, 4);
the class name (DS:0E57 + 27 × 0xAE) at (1, 5), for a human with an old level 0x158 + k above 0 and below the current
level (`tpov_0102:0ba1`) "/" and that class's name. The level line at (7, 7): a dual-classed human (an old level above
0) shows the first current level and "/" the first old level below the current; anyone else every class with a
level, each shown as old + current level (a word), "/" between. The experience dword 0x172 (signed) at row 7 centred
on 20..39 (x = 20 + (20 − length) / 2). The abilities rows 9..14 (`:0ae5`): the label at 1, the value cleared
(5..11) and drawn at 5 (6 below 10), colour 10 (13 when lit); Strength 18 with exceptional 0x1C above 0 adds
"(nn)" at 7 (a 0 in front below 10, "00" at 100); a current value unlike the permanent (or 0x1D unlike 0x1C) adds a
mark at 12. Money `:063d`: the box 20..38 × 9..15 cleared, a row from 9 per coin word above 0 (the name at 20, the
amount ending at 37). Then `:0791`: the stat pass `tpov_00ec:0ebf`; hit points at (20, 3) (`tpov_00ec:0baa`: the
current 0x1FC at 31 in 14 below the maximum 0xB2, else 10, then "/" and 0xB2); AC at row 17 (`tpov_00ec:0b21`: 60 −
0x1F2, "-" in front above 60; column 16 for bytes 1..50 and 61..69, 17 for 51..60, else 15); encumbrance 0x1E1 in 5
columns at 33; THAC0 60 − 0x1F1 in 2 at 16; movement in 3 at 35 after `tpov_00ec:12e6` ran again (its raw 0x1FD:
the stat pass's party modifier and floor of 1 are not shown); damage 0x1F6 "d" 0x1F8 and the signed bonus 0x1FA in 7
at 11; the readied weapon (slot 0) at (1, 21) and armour (slot 2) at (1, 22), named by `tpov_00ec:0484`. The padding
is `:070c`. Confirmed: `pod_page_oracle.py` 600 cases (every draw and clear in order, the record after the stat pass)
and DOSBox-X (Binky's page in the shop, rows 1..22).

## 18. Evidence (s176, lane H3)

Oracles (fixtures under `tests/fixtures-private/pod/program-v1.10/`): `pod_ready_oracle.py` 900 cases (Ready, the
handler with `tpov_0102:1276` real), `pod_names_oracle.py` 1000 (names, the party scan, the draw), 
`pod_classchange_oracle.py` 1200 (the gates, the list, the menu turns, the change), `pod_use_oracle.py` 800 (Use),
`pod_menus_oracle.py` 600 (the View and Items entries with Lay / Cure running); all equal (`PodReadyProgramTests`,
`PodItemNamesProgramTests`, `PodClassChangeProgramTests`, `PodUseProgramTests`, `PodMenusProgramTests`). DOSBox-X
(:65, EGA, the `shop` save; fixtures `pod/dosbox-v1.10/town`): the shop menu empty and pooled, Buy's eleven rows (names
and prices) and funds, Binky's View menu and Items page (entries, the five rows with the Ready column), the Take list
(`PodTownScreenTests`).

## 20. View's paladin entries: Lay `tpov_00aa:3332`, Cure `tpov_00aa:3455` (`PodPaladin`, s179)

Offered by View's tests `:3249` / `:32af` (`PodTownScreens.CanLay` / `CanCure`, section 17). Both clear the text,
pick a member from the party list's head DS:9CF2 with `tpov_00ec:00d9`(prompt, 1, 0, var member) (prompts "Heal whom? "
CS:3309, "Cure whom? " CS:340E); none picked → the page and nothing more.

- **Lay** `:3332`: the heal `tpov_00e2:212c`(target, 2 × `tpov_0102:1276`(3) as a byte, 0) (`PodRecalc.Heal`); healed →
  the hit-point line `tpov_00ec:0987`(target, 1) and the target's name + " feels better" (CS:3315), else + " is
  unaffected" (CS:3323); then effect 0x6D on the paladin for 0x5A0 minutes, param 0, no removal handler
  (`tpov_00e2:0057`); the page.
- **Cure** `:3455`: SotSB's `tpov_0100:3eea` with its disease test and removal gone: the routine's "sick" local
  `[bp-5]` is never set and the lock DS:A7DB is set and cleared with nothing between, so every target gets the line
  "is not diseased" (CS:341A, `tpov_00ec:0084`) and "cure anyway: " (CS:342A, `tpov_0108:0043`, default N); on Y the
  cures left 0xAF − 1 when above 0, effect 0x6E for 0x2760 minutes, param 0, with its removal handler unless the
  paladin has it (`tpov_00ec:00a7`), and the paladin's name + " cures the healthy" (CS:3442). The string " is cured"
  (CS:3438) is still in the segment, unused. **Fixed** (user s179, original-bugs.md "PoD paladin's Cure"): a target
  with any of the temple's four diseases (DS:4012..4015: 0x1F 0x22 0x2B 0x2C) is not asked; the four are removed
  under the lock, a cure is spent, 0x6E added as above, and the line is the target's name + " is cured".

Evidence: `pod_view_oracle.py` (lane H4) "lay" and "cure" cases (fixture `pod/program-v1.10/pod_view.json.gz`, 1,000
cases of all kinds), `PodViewScreensProgramTests`: 200 of 200 equal (every call out in order, the line, the cures left);
the fix by its unit tests and `PodTempleWiringTests` (View → Cure on the host).

## 21. View's Trade item `tpov_00aa:1a95` (`PodViewScreens.TradeItem`, s179)

The Items page's Trade (entry 2) on the item: pick "Trade with Whom?" (CS:1A79) with `tpov_00ec:00d9`(…, 1, 1, var
DS:82E2), starting at the member last traded with; none picked → nothing more (DS:82E2 kept). DS:82E2 := the target.
The carry test `:2dd0`(target, 0, item) (`PodShop.Refuses` after the recount, no stacking); refused → "Overloaded"
(CS:1A8A) on the message row. Else `tpov_00ec:19de`(target, item) (a 63-byte copy, link cleared, appended),
`tpov_00ec:18ef`(DS:9CEE, item) (taken out of the member's list) and `tpov_00ec:0ebf`(target). A trade to oneself
moves the item to the end of the list. The host keeps DS:82E2 as `PodGame.LastTraded`.

Evidence: `pod_view_oracle.py` "tradei" cases (100), `PodViewScreensProgramTests` all equal (every call out in order,
DS:82E2 after); `PodTempleWiringTests` (Items → Trade on the host).

## 22. The coin screens: the parser `tpov_00b5:0af2`, Trade money `tpov_00aa:274e`, Drop / Deposit money `:2a8a`, Take `tpov_00b5:0b93` (`PodCoinScreens`, s180)

The rows: Trade's (and Drop's) list a member's coin words above 0 in the order platinum, gems, jewelry (each node is put
in front of the last, from jewelry down); the name (DS:1123 + 11k) and spaces, then the amount (a word, `tpov_00ec:146b`).
Trade pads the name to 14 (the pad a byte, at most 15 spaces); Drop puts the amount's end at 18. Take lists the pool's
dwords above 0 (signed) jewelry first (front insertion from platinum up): the name, " " (CS:0B91) and the amount
(signed). Every row is cut to 40. The list window `tpov_0108:1d45` has the heading "select type of coin " (DS:166B) and
the word "Select" (DS:2B8D).

- **Parser** `tpov_00b5:0af2`(row, var label): spaces skipped from the first character (no bound); 'G' gems (1),
  'P' platinum (0), 'J' jewelry (2), case kept; the label (CS:0AD9 "Gems ", CS:0ADF "Platinum ", CS:0AE9 "Jewelry ")
  copied. Any other letter answers the unwritten `[bp-1]`, unreachable (rows start with a coin name).
- **Trade money** `:274e` (View's entry 2): a pass clears the text (`tpov_00ec:2ed1`) and picks "trade to?" (DS:1694)
  with `tpov_00ec:3497`(…, 1, 1, var) from DS:82E2; nobody → Trade ends. Then the page `:0041` once, and the inner pass
  (from `:2790`): the money box `:063d`, DS:82E2 := the pick, the rows, the list (20..38 × 9..15, Exit, last word 1, top
  0, list state `tpov_0108:00cb`(0)). Key 1, or Escape (0x1B) when DS:AAE6, drops the picked row; no row leaves the
  list. A row: its kind by the parser, "How much " (DS:1575) + label + "will you trade? " (DS:16BD) asked by
  `tpov_00b5:019b`(…, 10, the member's word), and `tpov_00b5:0368`(kind, n, to, from) (`PodMoney.Trade`, "Overloaded"
  CS:035D when refused); an amount of 0 and a refusal count as a transfer. After a transfer `[bp-0x13d]` and
  `[bp-0x13c]` are 0 while the member holds money (the list again), else 1 (Trade ends). The nodes are released
  (`tpov_0108:2363`) when there were rows. Leaving the list goes back to the pick when `[bp-0x13c]` is 0; before any
  transfer of this Trade the flag is unwritten (stack): the engine ends Trade there, as PoR's DOSBox-X runs did
  (`camp.md` "Trade", 3 of 3), the oracle's flag0 cases (seeded 0) go back to the pick and are compared that way.
- **Drop / Deposit money** `:2a8a`(flag) (View's entries 3 / 4 with the flag 1): a pass draws the money box when the
  flag is set, the rows (amounts right-aligned), the list (with the flag 20..38 × 9..15, else 1..38 × 17..22; Exit,
  last word 1, top 0, list state 1). No row or key 1 ends; Escape is not tested (the list's Escape gives no row
  anyway). A row: "How much " + label + "will you deposit? " (DS:1976, the vault: DS:880C = 10) or "will you drop? "
  (DS:194D), the maximum the member's word, `tpov_00b5:0966`(kind, n, DS:9CEE) (`PodMoney.Drop`). The passes go on
  while the member holds money; the nodes are released after each.
- **Take** `tpov_00b5:0b93` (the shop's Take): the screen layout root `0142:00D4`(1) once; the list's top kept across
  passes. A pass: the pool rows, the list (2..15 × 2..8, Exit, no last word, list state 1); no row, key 1, or Escape
  with DS:AAE6 ends Take without releasing the nodes. A row: "How many " (DS:1523) for gems, else "How much ", + label
  + " will you take? " (DS:154C; with the label's space, two spaces), the maximum the pool's dword, `tpov_00b5:09f5`
  (`PodMoney.Take`, "Overloaded" CS:09EA when refused), the nodes released, DS:AE62 := any pool dword above 0, which
  also brings the next pass.
- `tpov_00aa:22b1` is not a routine: it lies inside Sell `:21e2`'s `lcall 0825:0AFC` at `:22ae`; no stub or call
  reaches it (Ghidra's function start, as `:1050`).

Host: View's Trade, Deposit and Drop and the shop's Take run these (`PodHostScreens.Coins.cs`); the list is the
player's vertical menu with Exit, the amount `InputNumber` cut to the maximum.

Evidence: `pod_view_oracle.py` "parse" (100), "tradem", "dropm", "take" (100 each) cases (fixture
`pod/program-v1.10/pod_view.json.gz`): `PodCoinScreensProgramTests` all equal (every call out in order, the list's
rows, top and lit word, the questions and maxima, the members' coin words, the pool, DS:82E2, DS:AE62 and DS:AAE5
after); `PodTempleWiringTests` (View → Trade money, the shop's Take on the host).
