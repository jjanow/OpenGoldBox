# s64 lane P: party menu, hall menu, camp menus, View

Play routines of the party (hall) menu, the camp menus and View, run under unicorn by two new oracles and compared
with the Client's dispatch (the real `PartyMenuFlow`, `HallScreens.Run` and `CampScreens` driven by a fake `ask`) and
Core's `FightItemScreens.ViewEntries`. Menu oracles answer the menu routine 0x2CC8C from a key script; as the program's
routine does (`shop-format.md` "The menu routine"), a script letter that is not a hotkey of the line it was given, an
extended key without the keypad flag, or Return without its flags is skipped (logged as ignored); Escape (0) and
space always come back. So only keys the program can see reach the loop.

Statuses: **exec** (oracle + test comparing the routine's own output), **not run** (not reached this session: still W
by citation, neither exec nor left).

## 1. Routines

| Routine | Status | Oracle / test | Note |
|---|---|---|---|
| 0x19AE0 party menu / hall menu | exec, fixed | `por_partymenu_oracle.py` menu (900 cases) / `PartyMenuProgramTests` (start-up flow and the hall) | shown entries per pass, entries run, list / current, DS:557D, Exit's save loop, J, quit, Begin / Load return. Two fixes, section 3 |
| 0x1C9EC Add | exec | `por_partymenu_oracle.py` add (400) / `Add_0x1C9EC_matches_the_program` | party order after the picks and the keys read; the join runs inside |
| 0x1B8B6 Drop | exec | drop (200) / `Drop_0x1B8B6_matches_the_program` | list, current, questions asked, message; 0x1CC10 runs inside |
| 0x1CD66 portrait pick | exec | portrait (300) / `The_portrait_pick_0x1CD66_matches_the_program` | head 0xBB / body 0xBC from edge values |
| 0x1F42C join | exec | join (300) / `The_join_0x1F42C_matches_the_program` | order, current, every icon slot 0xBF, level stats called once; the size word $6E3E +1 (the Client moves it with the list in the hall) |
| 0x196A0 camp menu | exec | `por_campmenu_oracle.py` camp (500) / `CampMenuProgramTests` | entries run with the current member, the quit question after every Save, Home / End, E leaves, DS:6DB5 cleared |
| 0x18C22 Magic | exec | magic (300) / `Magic_0x18C22_and_Alter_0x1948A_...` | Cast / Memorize / Scribe / Display / Rest dispatch |
| 0x1948A Alter | exec | alter (300) / same test | Order / Drop / Speed / Icon dispatch, the Pics loop's DS:49F5 / 49F6 toggles |
| 0x18FB1 Order | exec | order (200) / `Order_Speed_and_Drop_match_the_program` | list order and current after Select / Place, Home / End |
| 0x192C8 Speed | exec | speed (200) / same | DS:49E2 after F / S and Up / Down (the line shows Faster only above 0, Slower only below 9) |
| 0x19116 Drop (camp) | exec | drop (200) / same | list, current, questions, the quit with one member left |
| 0x21AED View menu | exec | view (400) / `ViewMenuProgramTests` (Core) | the entries offered per pass in every DS:49F3, each key's entry, the page redrawn after I / S / T only |
| 0x1DFF6, 0x1E19E roster list | exec (caller) | `por_save_oracle.py` saveChar (200) / `SaveChar_0x1E684_…` | run inside SaveChar over the DOS file layer; the list file after compared line by line with `PorRoster.Save`'s |
| 0x1E684 character save | exec | saveChar (200) / same test | the .CHA / .ITM / .SPC written (pointers masked) equal the character `PorRoster` keeps; a stale .ITM erased when there are no items |
| 0x1EAD2 character load | exec | loadChar (200) / `LoadChar_0x1EAD2_…` | record, items, effects equal `PorRoster.Load` of the same DOS files (empty files excluded, section 3b) |
| 0x1FD3E game save | exec | gameSave (100) / `The_game_save_0x1FD3E_writes_the_engine_s_bytes` | SAVGAM<l>.DAT byte for byte as `PorSaveGame.Build` (the stems' leftover tails aside), CHRDAT<l><n>.SAV / .ITM / .SPC as `PorParty.Save`, the roster deletes as `PorRoster.RemoveSaved` (s61 option on) |
| 0x1F5E8 game load | exec | gameLoad (100) / `The_game_load_0x1F5E8_loads_what_the_engine_loads` | zones, square and DS bytes as `PorSaveGame.ApplyTo`, the party as `PorParty.Load` + `RefreshOnLoad` (icon slots; level stats trapped), current member, the roster deletes as `RemoveLoaded` |
| 0x20941 end game | exec | `por_endgame_oracle.py` (90: sizes 0..8 × speeds 0..9) / `EndGameProgramTests` | every clear, line (row, colour, column), picture (block, place), animation (block, place, loops) and pause in order, as `EndGame.Steps`; 0x206A3 trapped |
| 0x234E1, 0x23190, 0x2568A, 0x24F1D | not run | trapped in View's run | coin pick / amount input; not run |
| 0x17CD2, 0x17FAB, 0x243BC, 0x187ED, 0x18668 | not run | trapped in Magic's run | not run whole |

## 2. Ledger entries

**`tools/scripts/por_partymenu_oracle.py`** → `tests/fixtures-private/por/program-v1.3/party_menu.json`
- Roots (`e.call`): O:0x19AE0, O:0x1F42C, O:0x1B8B6, O:0x1CD66, O:0x1C9EC.
- Run untrapped inside: O:0x1CC10 (and its 0x1997F), O:0x23819, O:0x1F42C (in Add), START RTL string / set routines.
- Traps (base `por_items_oracle.py`): S:0xB1BF GetMem, S:0xB1D4 FreeMem, S:0x2233, S:0x0FE2, O:0x2AEEA, O:0x2D669,
  O:0x2D9A0, S:0x7D3B, S:0x76B6, S:0x77F8, S:0x3F10, S:0x4047, S:0x41F8, S:0x23B6.
- Traps (this oracle): O:0x2CC8C, O:0x2CFCA, O:0x19EEB, O:0x1B8B6 (not in the drop kind), O:0x1BA1E, O:0x1C32D,
  O:0x21AED, O:0x1C9EC (not in the add kind), O:0x1E684, O:0x1F5E8, O:0x1FD3E, S:0x8990, S:0xC63C, S:0x1307,
  O:0x31BBA, O:0x2AA87, O:0x2E5C7 (portrait kind on), O:0x1DFF6, O:0x1EAD2, O:0x1E468, O:0x1E19E, O:0x2DAC2 (add kind).
- Direct credit: 0x19AE0, 0x1C9EC, 0x1B8B6, 0x1CD66, 0x1F42C (and 0x1CC10, 0x23819 through the list / current compared).

**`tools/scripts/por_campmenu_oracle.py`** → `tests/fixtures-private/por/program-v1.3/camp_menu.json`
- Roots: O:0x196A0, O:0x18C22, O:0x1948A, O:0x18FB1, O:0x192C8, O:0x19116, O:0x21AED.
- Run untrapped inside: O:0x17A45, O:0x23819, O:0x18CDA, O:0x18E32, O:0x1CC10.
- Traps (its own list): the base set (S:0xB1BF, S:0xB1D4, S:0x2233, S:0x0FE2, O:0x2AEEA, O:0x2D669, O:0x2D9A0,
  S:0x7D3B, S:0x76B6, S:0x77F8, S:0x3F10, S:0x4047, S:0x41F8, S:0x23B6); from the party-menu class's constructor
  O:0x2CC8C, O:0x2CFCA, O:0x19EEB, O:0x1B8B6, O:0x1BA1E, O:0x1C32D, O:0x21AED (released for the view kind),
  O:0x1C9EC, O:0x1E684, O:0x1F5E8, O:0x1FD3E, S:0x8990, S:0xC63C, S:0x1307, O:0x31BBA, O:0x2AA87 (not O:0x2E5C7 nor
  the add-kind traps, which only the party-menu oracle's main installs); its own O:0x18C22, O:0x17FAB, O:0x1948A,
  O:0x17CD2, O:0x1813B, O:0x1838C, O:0x187ED, O:0x18FB1, O:0x19116, O:0x192C8, O:0x1D1AC (each released while it is
  the root), S:0x3379, S:0x34AB, S:0x2383, S:0x228C; for the view kind O:0x21F32, O:0x23190, O:0x234E1, O:0x239D6,
  O:0x21084 (sets DS:4716 := DS:5D92 as the page does), O:0x21547, O:0x3083F, O:0x3081D.
- Direct credit: 0x196A0, 0x18C22, 0x1948A, 0x18FB1, 0x192C8, 0x19116, 0x21AED.

## 3. Differences found and fixed

1. **Hidden party-menu letters, Escape and space clear DS:557D.** 0x19AE0 passes the fixed hotkey line DS:05F0 (all
   eleven letters and J) to the menu routine, so the letter of an entry not shown is returned, as Escape (0) and space
   are: they run nothing but clear DS:557D (0x19CB3), and Exit then asks for a save again. The Client ignored them.
   Now `PartyMenuScreen` answers them with `PartyMenuFlow.OtherKey` (src/GoldBox.Client/Screens/PartyMenuScreen.cs:230,
   241) and `PartyMenuFlow.Run` clears its saved flag (src/GoldBox.Client/Play/PartyMenuFlow.cs:186, 189, 249); the hall
   gets Escape as 0 (src/GoldBox.Client/Screens/HallView.cs:169). With the clear switched off, 32 of 900 menu cases fail.
2. **The training hall's Exit asks for a save.** The hall (`HallScreens.Run`) quit at once on Yes; the program saves
   until one is written (0x19E0E), and DS:557D is 0 when PROGRAM 0 starts (cleared at 0x3B4D and 0xEA1A). The hall
   now keeps the saved flag (any hotkey but E / S clears it, a written Save sets it) and loops the save on Exit
   (src/GoldBox.Client/Play/HallScreens.cs:126, 182, 191); `CampScreens.Save` returns whether it wrote
   (src/GoldBox.Client/Play/CampScreens.cs:365). Spec: `start-menu.md` section 2. With the loop switched off, 86 of
   the 190 hall cases fail.

Not compared (deliberate): Return in the camp, Magic and Alter menus returns 13 in the program, which those loops
ignore; the Client's Return picks the lit word (a Client key, s50 rule), so the tests skip Return there.

Limits of the checks: in Magic, Cast / Memorize / Scribe open a spell list or a refusal by character, so which of
the three ran is not told apart by the request (only that each raised one); Alter's Drop is told only as "a
question". The other entries are told apart by their first request (asserted distinct).

Checked, no difference: Add's NPC limit uses $6E3E where Core uses the list count (equal in play); the camp Drop of
the last member is taken off the list before the quit in the program and not in the Client (nothing runs after the
quit); every other compared field matched on all cases.

**`tools/scripts/por_save_oracle.py`** → `program-v1.3/save.json.gz` (DOS file services from `por_dosfs.py`: an
in-memory store, nothing written to disk; `por_emu.Emu` hands INT 21h to it when an oracle installs one)
- Roots: O:0x1E684, O:0x1EAD2, O:0x1FD3E, O:0x1F5E8.
- Run untrapped inside: O:0x1DFF6, O:0x1E19E, O:0x2DAC2 (in SaveChar); O:0x1E684 per member (in the save); O:0x1EAD2,
  O:0x1F42C, O:0x1E468 (in the load); the run-time library's file, string and set routines.
- Traps: the base set and the party-menu constructor's (as above; the yes/no O:0x2D9A0 answered Y), S:0x7C85 (the
  disk error message, never reached), S:0x3379, S:0x34AB, S:0x2383, O:0x2F9BE, O:0x31C34, O:0x2F6FF, O:0x20D50 (the
  load's area reload, logged).
- Direct credit: 0x1E684, 0x1EAD2, 0x1FD3E, 0x1F5E8, 0x1DFF6, 0x1E19E.

**`tools/scripts/por_endgame_oracle.py`** → `program-v1.3/end_game.json`
- Root: O:0x20941. Runs inside: START 0xBA8B, 0xBB18, 0xC2E6 (strings, Str).
- Traps: the base set; S:0x76B6, S:0x4751, S:0x53B1, S:0x7E63, S:0x7E4E, S:0x3379, O:0x206A3.
- Direct credit: 0x20941.

## 3b. Save path notes (second pass)

- No difference in the save path: every compared byte and record matched.
- An empty .ITM or .SPC file makes LoadChar keep one stale record (it allocates before its EOF test); the engine reads
  none. Neither the program nor the engine writes an empty file, so it is not compared (as `PorRoster.Load` notes).
- `PorParty.RefreshOnLoad` made public (src/GoldBox.Data/Por/PorParty.cs:17) so the test runs the engine's own load
  refresh.
- **Wall-set cache (lane S's note), read with the decompiler, not run:** the save copies $4AFA + k := word DS:6AAE +
  4·(k+1) and $4AFD + k := word DS:6AB0 + 4·(k+1) (0x1FE70). The loader 0x2F6FF(slot, set) first sets both words of
  every slot its record fills to 0xFFFF, then slot := (set, with 10 stored as 0; the slot's number). The Client
  (`ClientPlayer.LoadWallSet` / `SaveGame`, ClientPlayer.cs:590, 1719) writes $4AFD + k := k + 1 for every known slot
  and leaves the later slots of a multi-block set as they were, so a save after a multi-block set (or set 10) may
  differ in those cells. Not changed: it needs 0x2F6FF run with the DAX reads served (lane S's oracle) to confirm.

## 4. Questions for the user

None.

## 5. Left open

Not run whole (each is trapped and logged where the menus above call it; they stay W by citation): the money pick
and amount routines 0x234E1, 0x23190, 0x2568A, 0x24F1D; the Cast menu 0x17CD2; the rest 0x17FAB / 0x243BC; Display
0x187ED / 0x18668 (next step there: log the rows 0x18668 appends, matched to the program's own spell-name table,
against `CampSpells.Display`). Also the wall-set cache above.
