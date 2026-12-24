# Gateway to the Savage Frontier: camp, shop, temple, vault and treasure (s244)

DOS v1.2, read against Curse of the Azure Bonds v1.3 with the unit differ (`~/snap/ghidra/common/gtsf12/tools/cdiff.py`).
What is not named here is Curse's routine on Gateway's offsets. Checks: `GtsfTownTests`.

## 1. FIX (`tpov_00ac:28fd`)

Curse's rule (`docs/re/cotab-fix.md`) in up to four rounds, which also cures diseases and finishes pending spells
(`GtsfCampFix`). It has work while hit points are missing (`:246d`: not the dead, nobody above the most), a spell is
being memorised or scribed (`:250f`), or a disease can be cured (`:2388`). Otherwise one line and out. A round:

- The memorised cures are rolled into the pool (`:20eb`, Curse's). The pool is kept between rounds.
- The rest time (`:264e`): Curse's longest member time; when the hit points missing are below the slots' capacity
  (27 / 34 / 78 a member), that time x missing / capacity (Curse divides by capacity div missing). Then 15 minutes x the
  spell's level for every pending slot and scroll byte (members of status 0, 1, 4 or 5), and 45 minutes for each time
  the curers must cast: 45 with as many curers as sick, else ((sick - 1) / curers + 1) x 45. A curer is a healthy
  member who knows spell 0x27 (+0x9F); sick is effect 0x22, 0x2B or 0x32 (`:231c`). No slots and nothing pending: a day.
- One quiet rest `tpov_00c7:0d25(0)` with DS:1048 = 0 (no spell ends in it) and DS:540B = 1 (the diseases 0x2B and 0x2C
  renew themselves but take no Strength or hit points). Interrupted: FIX ends, nothing healed.
- The diseases (`:2268`): with a curer, the Cure Disease routine `tpov_00d3:328e` on every member.
- The slots' cures (`:21ae`), the healing in party order (`:2820`), then every pending spell of the members in play at
  once (`tpov_00c7:0b04`), and the old rest time put back.

It goes round again while hit points are missing or spells pending, four rounds at most. Curse's two stale values (the
capacity's start, a sick member's slot times) are here too and are fixed the same way.

## 2. Camp

- Alter > Level (`:1cf3`): $4CF4, 0 to 4, Novice, Squire, Veteran, Adept, Champion: Secret of the Silver Blades' cell and scale.
- Magic is refused with its own lines where the area forbids it (`:03b6`).
- Memorize never shows fewer than 0 spells left (`:0272`).

## 3. Shop and temple

- Shop `tpov_0050`: Curse's prices and list.
- Temple `tpov_004a`: Curse's prices. Raise Dead and Cure Poison take the poison (0x37, 0x16, 0x0F) off; who died of it
  loses no Constitution and Cure Poison brings them back with 1 hit point. The program's Cure Poison puts anybody it is
  used on back on their feet, whatever they died of (`docs/re/original-bugs.md`).

## 4. Vault (`tpov_0044:0076`, COMBAT with $4CFC = 1)

Mode 7: Deposit, Withdraw, Vault, Pool, Share, Exit over the vault's money and items; the money page adds what is dropped
to the pool in modes 1, 5 and 7 (`tpov_00cb:0c9e`), and Drop on the items page becomes a deposit (`tpov_00c0:11fc`). The
shell's vault does the same (`ClientPlayer.GtsfVault`), kept with the save (`docs/re/gtsf-save.md` section 2).

## 5. Mode numbers

DS:5D8A counts one lower than Curse's from the fight on: 4 a fight, 5 the treasure, 7 the vault. The engine keeps Curse's.

## 6. Treasure

The random items (`tpov_00cb:12c2`), the coins and their exchange (`:0fad`, `:0d33`) and the appraisal (`:1beb`) are
Curse's. The page's list is left out when neither coins nor items were found (`tpov_004d:0a97`).

## 7. Items

- The item handler (`tpov_00c0:18d2`) has one kind more, 0x0E: a member of another race than the low nibble names takes the high nibble as damage and
  puts the item down. No item or loot record of the game has it, so it is not carried over.
- `[?]` Bytes 15 to 23 of the item types (`gtsf-tables.md` section 5): no reader found.
