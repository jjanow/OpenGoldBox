# Curse of the Azure Bonds: the View and Items screens (DOS v1.3)

Curse's View (`tpov_00af:0b70`) and Items (`tpov_00af:1583`) screens, the item use `:2478`, the item handler `:1b04`
(new in Curse) and the paladin's Heal and Cure (`:36d7` / `:37ec`, new in Curse), against Pool of Radiance's View
0x21AED, Items 0x21F32 and item use 0x22AC4 (`camp.md`, `combat-menu.md`). Read in the `cotab13` / `por13` Ghidra
projects and by disassembly; session 102. `:36d7` / `:37ec` are Ghidra functions `PaladinHeal` (to `:37b7`) / `PaladinCure` (to `:3963`) in `cotab13` since s130 (made by a headless GhidraScript `createFunction`; `retrore annotations import` adds only entry points). Core: the Curse
branches of `FightItemScreens` (`FightItemScreens.Cotab.cs`), `FightSpells.UseItemNow`, `CotabItemHandler`,
`CotabPaladin`, all taken when `Fight.Program` is `Cotab`.

**Confirmed** under unicorn (`tools/scripts/cotab_items_oracle.py`, private fixture `cotab/items-oracle.json`,
`CotabItemsProgramTests`), 300 cases of each kind, every case matching: the View and Items **entry lines** (the menu
routines trapped, answering Escape: the screens' key dispatch after a choice is not run), the item use in a fight,
the item handler, Heal and Cure. What each kind runs and traps is in the script's header.

## The View screen (`:0b70`, PoR 0x21AED)

The page `:0081` sets DS:4B0C to the current creature (DS:6520); the entry tests read the record through DS:4B0C. In a
fight (DS:4FD3 = 5) `tpov_0121:0130` runs first and `:00f2` after (display). The entries, in order
(Core `ViewEntriesCotab`):

- Items: the item list pointer +0x14D (a far pointer: either word non-zero).
- Spells: any of the 84 memorised bytes +0x1E..+0x71 non-zero (PoR: 0x17..0x2B).
- Trade: (NPC byte +0xF7 < 0x80, or out of play +0x196 = 0, or status +0x195 = 1), money (any of the seven words
  +0xFB), and not a fight.
- Drop: money.
- **Heal** (`:35f0`): a paladin (class +0x75 = 3, or the old paladin level +0x114 > 0, signed, with `tpov_00fe:13d1`,
  the second class past the first: `EclMemory.CotabSecondClassActive`), not a fight, status +0x195 = 0, and no effect
  0x8C (the effect search `tpov_00ed:2345`).
- **Cure** (`:3655`): a paladin as above, not a fight, status 0, cures left +0x191 > 0. The week's effect 0x8D is
  not tested here.
- Exit, always.

The keys: I → the Items screen, S → the memorised list (`:347c`), T → Trade, D → Drop, H → Heal, C → Cure; the page is
drawn again after the keys of the set at CS:0B50. Escape or Exit leaves. At the end `tpov_00ed:2a29` redraws the
screen of the game mode (display). The Trade / Drop / Spells branches are PoR's ports on the Curse record (not run under
emulation; their routines are SAME, layout-only or ported in the ledger, s146: `cotab-g9-gate.md`).

The menu line (s115): the words come from the unit's pool `tpov_00af:0b23`..`:0b4b` ("Items ", "Spells ", "Trade ",
"Drop ", "Heal ", "Cure ", "Exit"; GAME.OVR 0x27B80..0x27BA8, keys `CombatMsg.ViewHeal` 0x27B9C / `ViewCure` 0x27BA2)
and the menu `tpov_0104:03d8` gets the empty string at `tpov_00af:0b04` as its prompt: Curse shows no "VIEW:" (a
paladin with no items or spells: "TRADE DROP HEAL CURE EXIT", Trade lit first). The loop's leave set is CS:0B03
{#0, 'E'}. The money lines (`:0596`, the immediate 0x0F95 at `:05dc`) name the coins from DS:0F95 + 11·kind
("Copper" .. "Platinum", "Gems", "Jewelry"; module keys `PartyMsg.Coin0..6`), where PoR's page has "PP". Whether the
menu's highlight (`[bp-0x2E]`, never set in `:0b70`) starts on the first word each time is an uninitialised stack local (settled s151, rule (b): the Client opens on
it). The View highlight: the shared cell DS:72AE (the hall's V leaves it on 6, its word in the hotkey line DS:052A; the camp sets 1 before View; DOSBox-X s116; the command line `tpov_0099:08df` sets 1 for V and E, and for C when the member's status 0x195 is 0, so View from the area menu opens on ITEMS; DOSBox-X s120, `ExploreScreen.Took`). Heal's and Cure's own lines: see "Heal and Cure" below (s116).

## The Items screen (`:1583`, PoR 0x21F32)

While the item count +0x14C stays as it was and not done: with a count of 0 it returns at once; with a count above 0
and a list the entries (Core `ItemsEntriesCotab`), the list menu `tpov_0104:0e9f` and the chosen entry; after each
choice the recalculation `tpov_00ed:0c20`. A count above 0 with no list loops for ever, as PoR's page does
(`original-bugs.md` "Items page endless loop": the engine leaves the page). The entries:

- Ready, always.
- Use: in play (+0x196), the no-item-use cell VM $4BE5 (the area word [DS:4FB2]+0x1CA, PoR $49E5) = 0, and game mode
  2, 3 or 4, or a fight with combat record +2 ≠ 0.
- Trade: the NPC test above and not a fight.
- Drop, always. Halve: count +0x14C < 16. Join, always.
- Sell: the NPC test and DS:4FD3 = 1 (the shop). Id: DS:4FD3 = 1.
- No Exit word: Escape leaves (Core's `ItemsEntry.Exit` stands for it).

The keys: R → Ready (`:1ed6`), U → Use, T → Trade, D → Drop (with the yes/no question), H → Halve, J → Join, S →
Sell, I → Id, and V → `:10a6` (not on the line; read s148: a developer page that prints fifteen of the item's raw fields under their field names
and waits for a key; it changes nothing). No key reaches it: V is no hotkey of the line, and
the list routine `tpov_0104:0e9f` loops on every extended key but Home / End / PgUp / PgDn, so Shift-F3 (scan code
0x56) does not come back as V (DOSBox-X s148, save A with the `swg` fixture's items: Shift-F3 and Ins changed
nothing, End moved the row). Not ported. Use: an item that is not readied (+0x34 = 0) gives a
message; else a scroll (`tpov_00c2:63b2`: the base item's slot byte DS:5D10 + 16 × type is 11..13) or power +0x3D > 0
with kind +0x3E < 0x80 runs the item use; out of a fight done is cleared after it.

## Item names (`tpov_00ed:0466`, PoR START 0x0FE2)

PoR's name routine (items-format.md: count, the three word bytes +0x2F..+0x31 written last to first, the hidden mask
+0x35, the plural rule) with one new branch (314 instructions against 309). PoR's last plural clause is "type 0x49 or
0x1C (the two ammunition types) and word +0x31 ≠ 0xB1"; Curse's is "… and word +0x31 ≠ 0xB1 **and ≠ 0x87**", so a
bundle whose first-written word is 0x87 keeps its plural for the type word, as 0xB1 does. The words are the string[20]
table DS:1042 + 21·w (module keys `Item.Word1`…`255`, cotab-program-tables.md §3 / §4). Engine:
`ItemNames.Compose(cotab: true)`; the Client passes `ClientResources.CotabItemNames` (a Curse module that carries the
words). Test: `CarryingTests.Curse_ammunition_takes_no_plural_on_word_0x87`. DOSBox-X s120: the Items and Ready pages
(long sword, shield, plate mail; two MU scrolls, quarter staff) and View's WEAPON / ARMOR rows equal pixel for pixel.

## Item use (`:2478`, PoR 0x22AC4)

Core `FightSpells.UseItemNow` with the Curse branch. DS:757D (PoR's DS:6DBF, "using an item") = 0.

1. A scroll: DS:72B6 = the item; the spell is the one picked from it (`:347c` in its scroll mode). Otherwise an item
   with power +0x3D > 0 and kind +0x3E < 0x80: DS:757D = 1, the spell is **the power's low 7 bits** (PoR: the power,
   less 0x17 above 0x38; Curse's spell ids 1..100 include the item powers). No spell: done = 0, nothing more.
2. In a fight, a creature not under the computer (+0x198 = 0): the map is drawn around it (`tpov_00ed:2dc0`, display).
3. An item (not a scroll): its message (`tpov_00ed:1788`) and the item line (display).
4. DS:757D = 1, then the cast `tpov_00c2:12e1(done, 0, +0x198, spell)` at once. **A scroll is first tested**: when
   neither the first old class (`tpov_00fe:12aa`) nor the first class (`:1306`) is magic-user (5) or cleric (0) and the
   user has no magic-user (+0x10E) and no cleric (+0x109) level (signed, < 1), only a thief of level 10 and up (+0x10F
   > 9) reads it, and only on 1d100 < 76 (`tpov_00e3:1381`); anyone else gets the failure message and no cast (done
   unchanged). `:12aa` / `:1306`: for a human (+0x74 = 7) the index of the first non-zero of the seven old (+0x111) /
   current (+0x109) level bytes, 0x11 when that byte is not above 0, and 0x11 for any other race.
5. DS:757D = 0. In a fight a spell whose table byte 11 (DS:37E7 + 16 × spell) is not 0 ends the actions
   (`tpov_00ed:27e4`: combat record bytes 0, 3, 6, 7 cleared) and done = 1, whether the cast or the scroll failed.
6. Done: a scroll loses the spell (`tpov_00c2:63ff`: the last of +0x3C..+0x3E whose low 7 bits are the spell is
   cleared, the name word +0x30 − 1, below 0xD2 the scroll leaves the list `tpov_00ed:159c`); an item with charges
   +0x3C > 0 loses one of a stack (+0x39 > 1) or one charge, and at 0 charges leaves the list. The item count +0x14C
   is not rewritten.

The cases keep the power within the table (as the shipped items do; past id 100 the program reads the bytes after
the table, which Core's `SpellTable` answers as empty; unreachable, settled s151).

## The item handler (`:1b04`, new in Curse)

Ready (`:1ed6`) runs it after readying (readied = 1) or unreadying an item with kind +0x3E > 0x7F, on the current
creature, where PoR's Ready calls the effect handler 0x2AEEA. Ready tests no DS:4FD3 around the call, so it runs
the same in the camp, the shop and the other venues as in a fight (decompiled s114). Core `CotabItemHandler.Run`,
through `CotabItemHandler.Ready` from the fight (`FightKit`) and outside one (the Client's `TradeContext.ItemHandler`
with `CotabItemRules`, s114: before, the camp's Ready ran PoR's 0x2AEEA on Curse). Tried on Xvfb (s114, save A with
a test ring of kind 0x84, +0x3D 0x5F on the paladin: camp → View → Items → R left the ring unreadied and took 5 HP,
49 → 44; MOGION's item, kind byte 0x80: readied, a camp save carries effect 0x59, unreadied it is gone). The start
menu / training hall `tpov_00a7:01cc` calls the same View (`:04ca` → `tpov_00af:0b70`, whose Items `:1583` reaches
Ready at `:191d`), so its Ready runs `:1b04` too (s115: `PartyMenuFlow.ViewTrade` carries `CotabItemRules` from the
menu's game kit, the hall's or the one the menu makes; before, it ran PoR's 0x2AEEA; tests
`CotabStartMenuFlowTests.The_halls_ready_runs_curses_item_handler`, `The_start_menus_ready_…`). Not tried on Xvfb or
against DOSBox-X: the flow is the program's own routine, oracle-read; settled s151. The kind's low 7 bits:

| Kind | What |
|---|---|
| 0 | DS:759C = 1; the handler call `tpov_00e3:00c7`, which DS:759C sends to the item power `tpov_0064:26d3` (table entry 0x93): the effect +0x3D added (outside a fight its handler called once with a nil record), removed when unreadied (`cotab-spells.md` "The specials outside a fight") |
| 1 | Readied: the magic-user slots +0x137..+0x139 each doubled. Unreadied: rebuilt (below) |
| 2 | `tpov_00e3:18d9(3)`, then the thief skills `tpov_00fe:0aea` |
| 4 | When the item's alignment (+0x3D low 4 bits) is not the creature's (+0x11B): unreadied (+0x34 = 0), DS:6FAF = 8, in a fight the map redrawn (display), damage +0x3D high 4 bits (`tpov_00e3:1fba(0, 0, damage, c)`), DS:6FB8 = 1 (the page redrawn) |
| 5 | `18d9(0)` |
| 6 | `18d9(4)`, `18d9(5)` |
| 8 | `18d9(+0x3D)` for +0x3D = 0..5 |
| 9 | Unreadied: effect 0x17 removed (`tpov_00e3:010a`) |
| 10 | `18d9(3)` |
| 11 | the thief skills |
| 12 | `18d9(1)` |
| 13 | `18d9(0)`, `18d9(1)` |
| other | nothing |

**Kind 1 unreadied**: the magic-user level L = +0x10E + the old level +0x116 × `tpov_00fe:13d1` (a signed byte);
+0x137..+0x13B = 0, +0x137 = 1, then for each level 2..L the row DS:44AB + 5 × level, columns 1..5, added to the five
slots (so the rows are increments). The counters are six stack bytes, the first still holding L and the other five
cleared; for every memorised byte +0x1E..+0x71 whose spell table entry (DS:37DC + 16 × id) has class 2, the count of
its level (byte 1) rises and when it passes the slots byte +0x136 + level the spell is forgotten (0). Levels past 12
read the bytes after the rows: the kit carries DS:44AB for every row a signed level reaches (641 bytes,
`FightKit.CotabMageSlotRows`, from the program's folder). Pending spells (bit 7) read past the table: fixed, they
are not counted (`original-bugs.md`).

`tpov_00e3:18d9`, the ability recalculation, is `CotabAbilities` (`cotab-spells.md` §12; `CotabItemCalls.Recalc18d9`).
The thief skills `tpov_00fe:0aea` (`ThiefSkills`, kinds 2 and 11) run GoldBox.Characters'
`CotabPorImport.RecalcThiefSkills` (the routine as the import and load use it, `cotab-por-import.md`) through
`EclVm.CotabThiefSkills` (set by `CotabVmHooks` with `--cotab DIR`) → `FightKit.CotabThiefSkills` →
`EffectHandlers.CotabThiefSkills`; without Curse's tables the call is reported in the diagnostics and skipped (a developer run only: the
Client takes the program from the game folder, or the tables from the module, `CotabProgram.FromContent`, s117). Read again s114 (decompiled and disassembled): the scan of the item list stops at the first readied item
(+0x34 ≠ 0) with 0x3E above 0x80 whose low 7 bits are 0xB or 2; level = +0x10F + +0x117 × `tpov_00fe:13d1` (a byte);
2 with level < 4: level 4 and no +10; per skill i = 1..8 the level is restored after 0xB's raise; the bonus local
[bp-2] is written only by 0xB's skills 1 and 2. **At this call site the bonus local is no rule value** (traced s117
under emulation with a write trace of the stack, `cotab_items_oracle.py` kind `thiefsite`, 300 cases at 200 stack
depths): on kind 2 it is the low byte of the item handler's own frame pointer, because the Dexterity recalculation
`18d9(3)` called just before takes 2 more argument bytes than `0aea` and its `PUSH BP` lands on that stack byte (so
the bonus follows the stack depth of the screen the item was readied from. **Measured s125** in DOSBox-X with a
probe in the handler (`tools/dosbox/itemprobe_cotab.s`, `dosbox-trace-method.md` "Item handler frame probe"), the
handler's BP on Ready and on the unready alike: the start menu's View 3A2E, the area menu's View 3A0E, the camp's
View 3A3A, the fight's View → Items 39F8, the fight's Use 3B34, the loot menu's View 37D2: so the program's bonus
there is 46, 14, 58, 248, 52 and 210. **Measured s127** (the same probe; saves B and C of `cotab-shops.md` §2 and the hall recipe's H; Up, `y`, `v`, `i`, `r`, `r`): the shop's View 39AA, the temple's View 39B8, the training hall's View 38E6: bonus 170, 184 and 230. The Client's value is 0 on every screen (the logged fix)); on kind 11 nothing in the handler writes the byte (it is what the handler's caller, or an
interrupt, last left below the stack pointer). Both runs (fixed and faithful hooks) therefore start from 0 at this
call site (`original-bugs.md` "Thief skills from a readied item"); the 7 of the class recalculation belongs to the
import / load path only. The routine itself matches the program on 600 direct cases with the local set by the oracle
(kind `thief`: levels, races, Dexterity, up to three items with specials 0xB / 2, readied or not;
`CotabItemsProgramTests.Thief_skills_match_tpov_00fe_0aea`, `The_item_handlers_thief_skills_start_from_a_stack_byte`;
`CotabThiefSkillsTests` for the seam). A module carries the slot rows since s117: the importer writes the 641 bytes at DS:44AB as
`mageSlotRows` into `rules/levelStats.json` (they run on into the tables after them, the saves among them, so the
encoder checks the shared bytes agree) and `CotabFight.Kit` hands them to `FightKit.CotabMageSlotRows`
(`CotabFightKitTests.The_module_carries_the_mage_slot_rows_DS_44AB`). **A module imported before s117 needs a
re-import**: without the rows kind 1 is still reported and not run, readied or unreadied (doubling with no rebuild
would grow the slots). The handler with `18d9` and the thief skills run for real on both sides (the item screens'
path, s117): 600 cases, kinds 1, 2, 5, 6, 8, 10, 11, 12, 13 on records with abilities, hit points and one to three
items (`cotab_items_oracle.py` kind `handlerfull`,
`CotabItemsProgramTests.Item_handler_with_its_recalculations_matches_the_program`; record, items and the effect list
after, effect 0x3E added at Constitution 20 and above). `18d9`'s Constitution branch stops with a run-time error when
no class level is above the level at the class change (division by the class count; Core changes nothing there).

## Heal and Cure (`:36d7` / `:37ec`, new in Curse)

Both start with the screen redraw `tpov_00ed:2a29` (display), take the party list head DS:6524 as the default and let
the player pick a member (`tpov_00ed:2e23`); none picked → the page redrawn, nothing more. Core `CotabPaladin`.

**The screen** (s116, read from a capstone disassembly of the two routines, then undefined code in the
Ghidra project (functions since s130); confirmed under unicorn,
`cotab_items_oracle.py`'s `display` list, 600 cases, `CotabPaladinViewProgramTests`). Each pool string is a Pascal
string loaded into a stack temporary (`root:9a32`) and concatenated (`root:9abf`); module keys `CombatMsg.ViewHealWhom`
(GAME.OVR 0x2A70B, `:36ae` "Heal whom? "), `ViewHealed` (0x2A717, " feels better"), `ViewHealUnaffected` (0x2A725,
" is unaffected"), `ViewCureWhom` (0x2A815, `:37b8` "Cure whom? "), `ViewNotDiseased` (0x2A821, "is not diseased"),
`ViewCureAnyway` (0x2A831, "cure anyway: "), `ViewCured` (0x2A83F, " is cured").
- The pick: `tpov_00ed:2e23`(prompt, 1, var who) with who = DS:6524 (the list's head, not the paladin), the flag 1
  adding Exit (E or 0 → none).
- Heal's result: name + " feels better" (the heal took) or " is unaffected" through `tpov_00ed:172c`: row 24
  cleared, the text (cut to 40) at column 0 in colour 10, PauseOnly (`root:57f9`, the game-speed pause, no key), row 24
  cleared (PoR's START 0x2233). Then effect 0x8C and the page `:0081`.
- Cure with none of the six: `tpov_00ed:1788`(target, "is not diseased", row 0, pause 0). Outside a fight (DS:7598 = 0,
  PoR's DS:6DDA) that clears (1, 17)–(38, 22), puts the name at (1, 18) in its colour (`tpov_00ed:18a2`) and the text
  from (1, 19) in colour 10; no frame redraw (PoR's START 0x16EC draws one), no pause. Then the yes/no
  `tpov_0104:11e4`("cure anyway: ", 13, 10, 15) alone (as Drop's), then `tpov_00ed:186f` clears (1, 18)–(38, 22).
  Not Y → the page. A diseased target skips all three ([bp-6] starts as 'Y').
- Cure's result: name + " is cured" through `:172c` as Heal's, after the effect 0x8D; then the page.
DOSBox-X s116 (save A, hall and camp): matched pixel for pixel in the hall (the pick prompt is the text + " ",
Select at column 12). **In the camp** (s117, save A, Encamp → View → Heal / Cure with Mathew): `2a29`'s mode 2 draws
the frame `root:1466`, the camp picture (PIC 29), the party list and the position line, and the Client's pick, the
"is not diseased" panel with "cure anyway: " and the page after are 0 cells apart from DOSBox-X outside the camp
fire's animation cells and the Client's own key hints (rows 12–13 under the party list while a choice waits); s116's
"hall's pick screen" did not show again. What differed was the hold of the row-24 line: `tpov_00ed:172c` waits
`root:57f9` = Delay(DS:4FC2 × 100 ms) (DOSBox-X: "MATHEW FEELS BETTER" 0.40 s, "MATHEW IS CURED" 0.40 s at speed 4),
the Client held PoR's 225 ms × speed (0.92 s). Fixed for every row-24 message and timed pause of the View / Items /
shop screens on Curse (`CharacterView.Hold`: Curse has no other game-speed delay than `root:57f9`; Client 0.39 s).
Client: `CharacterView.PaladinHeal` / `PaladinCure` (the redraw `TradeContext.InterfaceRedraw`, `MemberPick` from the
head, `RowMessage`, the panel line). Before s116 the Client started the pick on the paladin and put the lines in the
text window with a key wait, and asked "NAME IS NOT DISEASED CURE ANYWAY:" as one question.

- **Heal**: the heal `tpov_00e3:23d5(target, amount, 0)` with amount = 2 × (paladin level +0x10C + old paladin
  level +0x114 × `13d1`), signed bytes, the low byte taken; its answer picks one of two messages (display); then the
  paladin gets effect 0x8C for 1,440 minutes (`tpov_00e3:13f0(c, 0x8C, 0x5A0, 0, 0)`) whether the heal took or not.
- **Cure**: the six effects DS:082A..082F (read through DS:0829 + k, k = 1..6; the loop counter is the cell DS:7761)
  are looked for on the target; with none of them a message and the yes/no question `tpov_0104:11e4` (not Y: nothing
  more). Then DS:6FB6 = 1, each of the six removed (`tpov_00e3:010a`), DS:6FB6 = 0; the cures left +0x191 − 1 when
  above 0; effect 0x8D for 10,080 minutes (`13f0(c, 0x8D, 0x2760, 0, 1)`) unless the paladin has it; a message.
