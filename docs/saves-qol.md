# Saves: the save page, slots, backups, autosave

The Client's saves. Since s207 (backlog step 18d, the s193 rule) the save list page, slots K–Z and backups are
standard wherever the player has a save book, and AUTOSAVE is the one option left (3 files by default). A–J are the
original's slots, engine saves `x.json` in the save folder (docs/re/save-format.md, docs/module-format.md section 15);
without a save book (a test host) the callers ask the program's own slot menus. Nothing here changes an original
file format.

**Source.** No Gold Box game has any of these. The save list and backups with a note come from the Gold Box
Companion (GBC 8, docs/re/gbc-features.md: "save list in chronological order with the map name", "backup save with
a description"); the extra slots, autosave and save anywhere are the Client's own (PLAN section 6). So nothing is ported
from a program; what they write is the program's own save, made at a point the program could make it.

## Options (OPTIONS page, group SAVES)

| Row | Values | Setting (`ClientSettings.Saves.cs`) |
|---|---|---|
| AUTOSAVE | OFF / 3 / 5 / 9 FILES (3 by default since s207) | `Autosaves` |

SAVE LIST, MORE SLOTS and BACKUPS were rows until s207; they are standard now (`SaveList`, `MoreSaveSlots`,
`SaveBackups` in an older settings file are ignored). Backups are pruned: per slot the newest ten without a note are
kept, a backup with a note is always kept (`SaveBook.BackupsKept`).

## The save list page

Where the program asks for a slot letter: the party menu's and the training hall's Load (`PartyMenuFlow.PickSlot`),
the camp's and the hall's Save (`CampScreens.Save`) and the party menu's Save. A full-screen list page
(`ListRequest`; keyboard arrows / Enter / Esc, mouse, pad D-pad / A / B), `Play/SavePages.cs`:

- **Load:** one row per save present, A–Z, then the autosaves under an AUTOSAVES heading, newest first. Row: slot,
  area, game time. Actions LOAD, BACKUPS, EXIT. A–J are found as the program's Load finds them
  (the player's folder, then the module's shipped saves; engine save before an original `SAVGAMx.DAT`).
- **Save:** every slot A–Z, the save there or EMPTY. Actions SAVE, EXIT. Over a save,
  `NOTE:` is asked (24 characters; typed, or the letter grid for pad and mouse; Enter alone: no note).
- **Game time:** the clock cells $49C6–$49CC as `Y.MM.DD HH:MM` (years elapsed, month and day from 0 as the cells
  count; the program shows no date).
- **NOT STARTED** (s233): a save made in the party menu before Begin (script 0, every clock cell 0; PoR also interface state 0
  and an empty script area, as script 0 is New Phlan's own) shows that word instead of an area and a time.
- **Area names:** from the module only: the area of the save's script ($49F2), `areas/<script>.json`
  (`module-format.md` section 6). On the overland (location type 2–4; $49C5 is stale there) its `overland.name`, else its
  `mapNames` entry for the save's map ($49C5); then its `name`; else `AREA n` (n = $49F2; also for a module without
  names, on the overland too). Upper case, cut to 19 characters. The PoR importer writes the names (our own short
  ones, not game text: each map's after geo-format.md "Maps and areas", WEST / CENTRAL / EAST WILDERNESS for the
  overland of 25–27); script 19 (the silver dragon lair, no map of its own) is SILVER DRAGON LAIR. The names count in the module's
  content hash: a save made on an import from before importer 0.7.45 loads with the content mismatch note.

Seen in the Client on Xvfb: the training hall's Load (save C of `por_test_saves.py`: one step, DAMAGE, PROGRAM
0; the six members removed, so the hall offers Load) opens the Load page with the player's A and J (SLUMS, game time
`0.00.00 10:50` / `10:56`) and the help in the device used last. Keyboard L then Esc goes back to the hall's menu;
pad D-pad down and A loads J (the camp at 14,6 S, J's party on the screen and the party HUD); a mouse click on LOAD
SAVED GAME, then on the lit row A, loads A (a click on the lit row runs the first action, LOAD).

- **Curse** (s140): an engine save of `ecl-cotab-1.3` is read on its own (`SaveBook.DescribeCotab`; PoR's layout does not
  hold its cells): the area of the current block $4BF2, the clock $4BC6–$4BCC (PoR's cells 0x200 higher, the same
  order). Curse's areas have only a name. The shipped save A shows `AREA 0` (its block is 0 until the first area loads).
- **SotSB** (s157, checked s160): an engine save of `ecl-sotsb-1.3` (`SaveBook.DescribeSotsb`): the map $4BC5 and the
  script $4BF2, the clock $4BC6–$4BCC (Curse's order). $4BF2 = 0 is a new game (the shipped save A), which the area
  loop starts at script 17, so the row names script 17's area (`SaveBook.NewGameScript`; was `AREA 0`). SotSB's areas
  carry our own names since s169 (`SotsbAreaNames`, `re/sotsb-program-tables.md` section 4c). Saves, backups (with their note) and the qol sections as on PoR.

- **PoD, Champions, Death Knights** (s207, s233): `PodAreaNames`, `CokAreaNames`, `DkkAreaNames`, the same way (tables in
  `re/pod-program-tables.md` section 7, `re/cok-ecl.md` section 8, `re/dkk-ecl.md` "Area names"). The names count in the content
  hash: a save made on an earlier import loads with the content note in the diagnostics.

## Slots K–Z

Engine saves only, in `more/k.json` … `more/z.json`. The program's save routine only takes A–J (its stems are
`CHRDATxn`), so such a save is built with the letter A and stored with **no slot letter** (`por.slot` null). The
stems inside are never used (a Load reads the party from the save itself). **Export:** `goldbox-import save-export
SAVE.json OUTDIR SLOT` must name a slot A–J for it (without one: "engine save has no slot letter: give one"); the
member files are then named after that slot. A–J saves export as before. In the Client: the character manager's EXPORT A SAVE
GAME (`character-format.md` section 8), which picks a free letter for such a save.

## Backups

A Save over a slot that holds a save (any of A–Z; not an autosave) first moves the old file to
`backups/<slot>.<N>.json`, N one more than that slot's highest. The file is moved as it is (byte for byte, its write
time kept: when that save was made). The note goes in **`backups/notes.json`** (file name → note) beside the
backups, not into the save: the backup stays an exact copy, and the note is only known when it is overwritten.
Since s207 a slot keeps its newest ten backups without a note; older ones without a note are removed when a new
backup is made (`SaveBook.PruneBackups`); a backup with a note is never removed (test
`SavesQolTests.Old_backups_without_a_note_are_pruned_to_the_newest_ten`).

Load's BACKUPS lists the highlighted slot's backups, newest first (area, game time; under each the file's date and
the note). RESTORE copies the picked one back into its slot; the slot's save at that moment becomes a backup first
(note `BEFORE RESTORE OF n`), so nothing is lost.

## Autosave (AUTOSAVE)

Rotating files `auto/auto-1.json` … `auto-N.json` (N = 3, 5 or 9): the first missing, else the oldest. Written only
from the command line's state, the one point where a save is what a camp Save would write (the scripts between
commands). At each command prompt the explore screen calls `ClientPlayer.CommandPrompt`, and `Play/Autosave.cs`
keeps a snapshot (`ClientPlayer.SaveSnapshot`):

- **Area change:** the first prompt in another area script than the last prompt's writes that prompt's snapshot (the
  party in the new area before its first command).
- **Before a fight:** when a fight starts (`ClientPlayer.Fight`, hook `FightStarting`), the snapshot of the prompt
  before the command that led to it, once per command. Loading it puts the party back before that command (the
  encounter may come again or not, as the scripts and the generator decide).

A save from inside a running script is never written: its Load would run the area's entry, not go on in the script.
A loaded or new game starts afresh (no area-change save at its first prompt). The snapshot is built by the camp
Save's own code (wall sets into $4AFA–$4AFF, speed into $49FC, disk into $6E12, $49F2 below), then every cell, the
disk bytes and the menu flag it touched are put back, so play goes on exactly as without it. The party records are
copied (the Amiga's saved names on the copies only). No roster deletes (the player saved nothing).

## Pools of Darkness (s202)

The save page, slots K–Z, backups and autosaves work as on the other games, in `saves/pod/` (`PodModule.Features` gives
the player its `SaveBook` and `Autosave`). The page stands in for the slot menu at the camp's SAVE and LOAD, the adventure
menu's SAVE and the start menu's Save and Load > Pools (PoD's own menus A–J only without a save book). An autosave's snapshot is
`PodGame.Save`, which changes nothing in the game. An extra slot's save names no slot (`pod.slot` null) and loads as slot
A's files. Every PoD save carries the sections (automap, journal, weapon marks, restored races), PROGRAM 1's slot Z too; a
new adventure after a defeat, or a Silver Blades party loaded, empties them (`PodGame.NewAdventure`).

The vault is part of the save (`pod.vault`, `PodGame.VaultFile`), so it is right for any slot, backup or autosave. Before
s202 the Client wrote one `tmpVault.dat` for all saves and never renamed it at a save, so every save and new game shared
one vault.

## Pool of Radiance: a vault, ours (s252, POR-Q2)

The original has none. VAULT stands before EXIT on the line of New Phlan's three temples (Tyr, Sune, Tempus; script 0), key A, since V is VIEW's. The
temples' script, questions and squares are untouched, so no event of the map is displaced; they are open day and night (the shops lock). A temple that
refuses a party which attacked the watch keeps its vault shut too, until the council's pardon. Temples of other scripts have no VAULT.

Inside is the shell's vault (`ShellVault`): VIEW, TAKE, POOL, MONEY, ITEMS, EXIT. A readied item is refused, as at the other games' vaults. The temple's own
pool and items are set aside meanwhile and come back on leaving.

The vault is part of each save: `qol.vault` = `{"money": [7 counts, copper to jewelry], "items": [records]}`, only when something is in it. A save without
it (older saves, originals) loads with an empty vault; a new game starts with an empty one. A damaged section fails the load before anything changes.
The DOS files have no room for it: the export page and `goldbox-import save-export` say what stays behind.
Code: `PorVault` (GoldBox.Data/Module/Por), `ClientPlayer.PorTown.cs`, `VenueScreens.PorVault.cs`; tests `PorVaultTests`. Client check s252: keyboard, mouse
and pad, save, new run, the same contents, taken out, export page.

## Secret of the Silver Blades: the vault (s235)

The program keeps one `vault.dat` for all saves. Ours is part of the save (`sotsb.vault`, `PorGame.SotsbVaultFile`): a load
brings its own, every slot, backup and autosave writes it, a new game starts with an empty one. The original files of a save
(the export) hold it as `vault.dat`; a DOS folder has one for all its saves, so the export page says so before replacing it.
Saves made before s235 have no vault inside. Loading one takes the `vault.dat` beside it or in `saves/sotsb/`, and its next
save keeps it. The file itself is never changed or removed, so no old save can lose what it held; two old saves both get the
same items, as they did before. If the file is there but cannot be read, the vault stays closed and the save keeps "no
vault", so a later load looks again.

## Share the coins (SHARE COINS, s235)

Ours, on every game's adventure screen outside a fight: **F3**, the pad's **right stick left**, the quick menu's SHARE COINS,
or the controls screen's SHARE COINS NOW (not while a yes/no question waits: its price may be checked already). A page shows what the party carries and asks (Enter / A / a click shares, Escape / B / a right click goes back), then changes the members' coins to the best kind and shares
them out so that the weight is even. The rates are the game's own; what does not make a whole big coin stays in small
coins, so nothing is lost. Games with one kind of coin (Death Knights, Pools of Darkness) only share. Gems, jewellery,
the pool and members the player doesn't control are left alone. Code: `PartyCoins` (Core), `CoinsScreen` (Client).

## Save from the adventure menu (SAVE)

PoR saves only in camp and in the training hall. The 1992 shell's SAVE (MC) is standard on every game since step 18b
merge step 12 (the SAVE ANYWHERE option is gone; an old settings file's key is ignored): the adventure menu (3D and
overland, outside a fight, nothing pending) has a **SAVE** word (`ShellAdventure`), and takes **F5** (S is SEARCH; decided s77), the pad's
**right stick up** (the fight's up-right diagonal, not read on the command line), and a **SAVE GAME** row on the
controls screen. PoD's SAVE runs its camp's save (the save page, or its slot menu, then the writer; `PodHooks.Save`). It runs the camp's
Save (`CampScreens.Save`: the program's slot menu, or the save page) without the camp, then the command line's
redraw, as after View. No time passes, no vector runs.

What it writes, against a camp Save:
- **Interface state 2**, the camp's (every Load only tests it against 0), and the location type from DS:49FA, as
  the camp's Save does. The DOS game's own saves are always 2 or 0.
- **$49F2 as the camp's E leaves it.** The camp is entered by a command read, which writes $49F2 := the current block
  (0x40DB–0x40FA; not after a camp or a Look, `AreaLoop.PreviousScriptAtRead`). At the first prompt of a new area the
  cell still holds the old block, and Load makes $49F2 the current block (0x4070): a save made there without the write
  loaded into the new area's map with the old block as current (seen in the Client, fixed). Save anywhere writes the
  cell as that read would, in memory (the next command read writes the same value); the autosave writes it in the
  snapshot only.
- **Vector 2 (pre-camp) does not run**, so a square where the area refuses or interrupts the camp can be saved.
- The wall sets, the speed and the disk go into memory as at a camp Save (the program's Save writes them).

## Files and state

| Where | What | Why |
|---|---|---|
| `x.json` (A–J) | as the original's slots | unchanged |
| `more/x.json` (K–Z) | engine saves, no slot letter | the program's slot menus and `--save` never see them |
| `auto/auto-n.json` | autosaves | same |
| `backups/x.n.json`, `backups/notes.json` | moved saves, their notes | the backup stays an exact copy |
| engine save `qol.saves` | `{"kind": "camp" / "hall" / "menu" / "anywhere" / "auto-area" / "auto-fight", "slot": "K"}` (`slot` only for K–Z and autosaves) | what made the save, for the list and for diagnostics; written with every save made through the save book (since s207) |
| engine save `qol.vault` | Pool of Radiance's vault (above) | ours; the DOS files have no place for it |

## Code

`ClientSettings.Saves.cs`, `SettingToggle.Saves.cs`, `Play/SaveBook.cs` (files, list, backups, qol section),
`Play/SavePages.cs` (pages), `Play/Autosave.cs`, `Play/ClientPlayer.Saves.cs` (save anywhere, snapshot),
`Play/SaveCommand.cs` (the SAVE word); the area names: `SaveBook.AreaName`, written by the importer (`GoldBox.Data/Module/Por/PorAreaNames.cs`). Hook points: `ClientPlayer.SaveGame` /
`SaveAtPartyMenu` (build letter, write through `SaveBook`), `ClientPlayer.Fight` (`FightStarting`),
`CampScreens.Save`, `PartyMenuFlow.PickSlot` / `SaveMenu`, `ExploreScreen` (prompt hook, F5 / right stick up, the SAVE word, the controls screen's SAVE GAME row),
`GameAction.SaveAnywhere`, `AreaLoop.PreviousScriptAtRead`, `Program.cs`. Tests: `SavesQolTests`.
