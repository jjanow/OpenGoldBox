# OpenGoldBox

An open-source engine for SSI's "Gold Box" turn-based party CRPGs (1988–1993), written in C# on .NET 10 and MonoGame.

**Questions, ideas, or just retro RPG talk?** Join the Discord server
[Disassemble Your Party](https://discord.gg/EWZm3q2znf).

## Goals

- **Play any module**: modules converted from original games you own, and new modules made by the community.
- **Bring your own files.** OpenGoldBox ships no original game data. A built-in importer converts your own copy of
  a game into the open module format, on your machine.
- **One player for every module.** Every game and module plays in one shell, modelled on the last Gold Box games of
  1992 (Dark Queen of Krynn, Treasures of the Savage Frontier, Matrix Cubed): their menus, their camp with FIX and
  REST that re-memorises spells, their difficulty levels, their status panel. The screens are ours; a module may
  switch off one of those features, never add its own interface.
- **Faithful rules.** Each imported game keeps its own rules and outcomes: combat math, spells, saving throws,
  scripts, treasure and prices match the original program, which was studied routine by routine and checked against
  it running in DOSBox-X (and FS-UAE for Amiga art and sound). Anything not yet confirmed is marked `[?]` in the specs
  and the code; nothing is guessed.
- **Our additions on sensible defaults**: automap, journal, more saves, display scaling, fonts, key bindings, pad
  support; the Gold Box Companion's party tools and cheats are options, off by default.
- **Keyboard, mouse and gamepad**: each one plays the whole game on its own.
- **Best-looking art**: each game can use the art of its best-looking port (for Pool of Radiance, the Amiga version),
  read from your own copy of that port.
- A **character manager** that moves characters between games and modules, following each sequel's transfer rules.
- An open, documented **module format**, and later an editor, a script language for new adventures, and import of
  Unlimited Adventures (FRUA) and Dungeon Craft designs.

## Screenshots

Everything below is drawn from a player's own copies of the games (DOS v1.3, Pools of Darkness v1.10; Pool of
Radiance with its Amiga v1.0 art laid over it, `--art best`). None of the games' pictures or text ship with OpenGoldBox.

| | |
|---|---|
| ![The city tour in Phlan: a portrait and the game's text](docs/images/phlan-tour.png) | ![A Curse of the Azure Bonds fight in a stone hall](docs/images/curse-fight.png) |
| Pool of Radiance: the tour of Phlan, Amiga art | Curse of the Azure Bonds: tactical combat, the party panel and the automap |
| ![A Secret of the Silver Blades fight against winged beasts and robed casters](docs/images/silver-blades-fight.png) | ![A Pools of Darkness fight: the FIRE command of a party with bows](docs/images/pools-of-darkness-fight.png) |
| Secret of the Silver Blades: a fight against winged beasts and casters | Pools of Darkness: AIM and FIRE in one fight menu |

![The OPTIONS page: each option with its explanation under the list](docs/images/options.png)

The OPTIONS page: player preferences and the Companion's tools, each with its explanation

## Status

**8.0: Pool of Radiance, Curse of the Azure Bonds, Secret of the Silver Blades, Pools of Darkness, Champions of
Krynn, Death Knights of Krynn, The Dark Queen of Krynn and Gateway to the Savage Frontier**, all eight playing in one shell,
from the introduction to the ending, all reached from one main menu that finds your games. The character manager carries a party through the first four,
one game to the next, and through the three Krynn games. Treasures of the Savage Frontier is next.

- **Pool of Radiance (DOS v1.3)** imports and plays: introduction, party creation, training hall, the 3D view and
  area map, the overland map, encounters, the full tactical combat (every spell, monster AI, items), shops, temples,
  treasure, the camp, saving and the ending. Ours on top: a vault in New Phlan's temples, a bestiary in the journal, and
  paladins and rangers as an option. The original program was ported routine by routine
  ([docs/re/routine-ledger.md](docs/re/routine-ledger.md)), and screens were compared pixel for pixel and frame by
  frame against the original running in DOSBox-X.
- **Curse of the Azure Bonds (DOS v1.3)** (2.0), **Secret of the Silver Blades (DOS v1.3)** (3.0) and **Pools of
  Darkness (DOS v1.10)** (4.0) play the same way, each ported from its own program and checked against it in
  DOSBox-X; each brings in the previous game's characters as the original does.
- **Champions of Krynn (DOS v1.2)** (5.0) plays the same way, its rules ported and checked like the others'
  (knights, robed mages, moons, kender, draconians), with DOS or Amiga art and sound and its characters in the
  character manager.
- **Death Knights of Krynn (DOS v1.10)** (6.0) plays the same way, its rules ported and checked like the others'; it takes
  your Champions characters from the party menu, as the original does.
- **The Dark Queen of Krynn (DOS v1.1)** (7.0) plays the same way, with its 256-colour art, its music, its large maps and its
  own rules, ported and checked like the others'; it takes your Death Knights characters, one by one or a whole save, from the
  party menu, as the original does. The English v1.0 and the German version import too.
- **Gateway to the Savage Frontier (DOS v1.2 or v1.00)** (8.0) plays the same way, with its 32-colour
  pictures, its song, its overland and boat, and its own characters. It takes no characters from other games. Its rules were
  compared with Curse's program, which it grew from; it has not been played from start to end yet.
- **The 1992 features are standard in every game**: camp FIX, REST that re-memorises spells, five difficulty levels,
  temple REPAIR, melee and missile weapons both ready (FIRE in the fight menu), save anywhere, the status panel.
- **Amiga art and sound** for Pool of Radiance, Curse, Silver Blades, Champions, Death Knights and Gateway when you also have the game's Amiga v1.0 version (`--art amiga` or
  `--art best`; checked against FS-UAE); Amiga sound for Pools of Darkness (its art stays DOS for now).
- **Original bugs fixed**: crashes, hangs and wrong values in the original (a double free when a revived wild boar
  expires, a text routine that hangs on long strings, wrapping money and item counts, and more) are fixed. Each is
  listed in [docs/re/original-bugs.md](docs/re/original-bugs.md).
- **Options** on the controls screen's OPTIONS page, where the highlighted option's full explanation shows under the
  list: an automap with notes and PNG export, combat information, a combat log to scroll back (F4) and a party HUD, a save list with more slots,
  backups and autosave, stored spell sets, item details and sorting, display scaling (Scale2x/3x, smooth, shrink to
  fit), the games' texts in clear letters (capitals and small, sharp at any window size) or in the game's own font, a journal of the entries the game names (shown in the game from your own PDF of the printed
  journal), training that keeps extra experience, extra key bindings, a pad selector, and the
  Gold Box Companion's party tools, a cheat that ignores race limits and debug tools (off by default). Characters can be
  given a new name in the training hall. Specs: [docs/automap.md](docs/automap.md),
  [docs/saves-qol.md](docs/saves-qol.md), [docs/info-panels.md](docs/info-panels.md),
  [docs/party-tools.md](docs/party-tools.md), [docs/journal.md](docs/journal.md),
  [docs/debug-tools.md](docs/debug-tools.md), [docs/clear-letters.md](docs/clear-letters.md).
- **Character manager**: a canonical character file; Pool of Radiance (DOS and Amiga), Curse of the Azure Bonds and
  Secret of the Silver Blades and Pools of Darkness import and export, Curse's own Pool of Radiance and Hillsfar
  imports, Silver Blades' own Curse import and Pools of Darkness's own Silver Blades import, Champions of Krynn import and
  export (that game takes no characters from the others), Death Knights of Krynn import and export with its own Champions
  import, The Dark Queen of Krynn import and export with its own Death Knights import, a roster library with undo, rules checks
  read from each game's program, an editor, the `goldbox-chars` tool and the Client's CHARACTER MANAGER screen
  ([docs/character-format.md](docs/character-format.md)).
- **Keyboard, mouse and gamepad** each play every screen.
- **Not yet**: the later games (Treasures of the Savage Frontier, Buck Rogers), the module
  editor and community module import.

## Download and play

Downloads are on the [releases page](https://github.com/jjanow/OpenGoldBox/releases). They need no .NET install.

| System | Download | Start |
|---|---|---|
| Windows (x64) | `OpenGoldBox-<version>-win-x64.zip` | unzip, run `OpenGoldBox\GoldBox.Client.exe` |
| Linux (x64) | `OpenGoldBox-<version>-linux-x64.tar.gz` | unpack, run `OpenGoldBox/GoldBox.Client` |
| macOS (Apple silicon / Intel) | `OpenGoldBox-<version>-osx-arm64.tar.gz` / `-osx-x64.tar.gz` | unpack, open `OpenGoldBox.app` (not notarised: right-click → Open the first time) |

You need your own copy of **Pool of Radiance, Curse of the Azure Bonds or Secret of the Silver Blades for DOS,
v1.3, Pools of Darkness for DOS, v1.10, Champions of Krynn for DOS, v1.2, Death Knights of Krynn for DOS, v1.10, The
Dark Queen of Krynn for DOS, v1.1, or Gateway to the Savage Frontier for DOS, v1.2 or v1.00** (games it cannot play yet are refused with a message). The Client opens on its main menu, one row per game. On the
first start ADD A GAME opens by itself: pick a folder, with keyboard, mouse or pad, and that folder and the folders
under it are searched for the games (the folders holding `START.EXE` and `GAME.OVR`; for The Dark Queen `DQK.EXE` with `DISK1`, `DISK2` and `DISK3`, for Gateway `GAME.EXE` and `GAME.OVR`), so one folder holding all your
games sets them all up. Pick a game on the menu to play it; it is imported once into the cache. Nothing in your game
folders is changed. Each game keeps its own saves; CONTINUE, at the top of the menu, loads the newest save of the game
you played last. Behind the highlighted game the menu shows its title picture once the game has been played. In a
game, F1 → MAIN MENU goes back to the menu (choose it twice: progress since your last save is lost). `--game FOLDER`
starts a game straight away (and adds it to the menu), `--last` the game you played last.

For the Amiga art and sound, the same search finds the game's unpacked Amiga v1.0 disks (for Pool of Radiance,
`program`, `intro` and `fonts` from disk A and the `.dax` files from disk B), or pick them in a game under F1 → OPTIONS →
GENERAL → AMIGA FOLDER; they are imported on the next start. The ART row of the controls screen then picks Best
(Amiga art, DOS filling the gaps), Amiga or Original DOS. From a terminal, `--amiga DIR --art best` does the same.
`--help` lists the other options (`--save`, `--scale`, `--sound`, `--seed`, …).

### Updates

A downloaded build updates itself: at each start it asks GitHub for a newer release and, if there is one, shows its
notes with UPDATE NOW and LATER. Nothing changes unless you pick UPDATE NOW, which downloads the new version, puts
it in place and restarts the game (save first if you are playing). F1 → OPTIONS → GENERAL → CHECK UPDATES AT START
turns the check off; UPDATE NOW on the same page checks at any time and shows the version you have. Builds you make
yourself report version `0.0.0-dev` and never update. Details: [docs/updates.md](docs/updates.md).

The Client keeps its settings in `~/.config/goldbox/`, saves and the character roster in `~/.local/share/goldbox/`
and imported games in `~/.cache/goldbox/` (`XDG_*` variables move them; on Windows `~` is your user folder).

## Build from source

You need the .NET 10 SDK.

```
./play.sh                              # builds, then starts the Client on its main menu (ADD A GAME finds your games)
./play.sh --game ~/games/POOLRAD       # or start a game straight away; it is added to the menu
./play.sh --last                       # the game played last
./play.sh --game ~/games/POOLRAD --amiga ~/games/POOLRAD-AMIGA --art best
./play.sh --help                       # more options (--module, --save, --scale, --sound, --seed, ...)
```

The importer also runs on its own:

```
dotnet run --project src/GoldBox.Importer -- por GAMEDIR OUTDIR [--amiga AMIGADIR]
```

It writes the module and checks that every imported block rebuilds byte for byte from it. It also converts saves
between the original format and the engine's (`save-import`, `save-export`). The character manager's command line is
`dotnet run --project src/GoldBox.CharacterTool -- --help`.

Tests: `dotnet test`. Tests that need game data skip unless `GOLDBOX_POR_DIR` (and `GOLDBOX_POR_AMIGA_DIR` for the Amiga
tests) point at your game folders (see [src/GoldBox.Core/README.md](src/GoldBox.Core/README.md)).

Release downloads are built on the maintainer's PC with `tools/scripts/package_release.py` (the macOS ones are signed ad hoc with
[rcodesign](https://github.com/indygreg/apple-platform-rs)), with the notes in `docs/release-notes/`.

## Layout

| Path | What it is |
|---|---|
| `src/GoldBox.Core` | Rules, the ECL script VM, game state, combat, saves. No graphics; unit-tested. |
| `src/GoldBox.Data` | The module format, schemas and loaders. |
| `src/GoldBox.Importer` | Converts original games (and saves) into modules. |
| `src/GoldBox.Characters`, `src/GoldBox.CharacterTool` | The character manager and its command line (`goldbox-chars`). |
| `src/GoldBox.Client` | The MonoGame front end. |
| `src/GoldBox.Tools` | Developer tools: run and compare scripts, views and the overland map. |
| `docs/module-format.md` | The module format spec (format 0.x). |
| `docs/release-notes/` | The notes of each release. |
| `docs/re/` | Our own specs of the original formats and program behaviour, with what is still unconfirmed. |
| `tools/scripts/` | Python tools for the original formats and for testing against emulators. |

## Credits

Thanks to Jemy Murphy, whose Gold Box Engine inspired some of OpenGoldBox's features and quality-of-life updates.

## License

MIT (see [LICENSE](LICENSE); third-party packages in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)). This covers OpenGoldBox's own code and documentation only. The original games, their
content and their trademarks belong to their respective owners; OpenGoldBox is not affiliated with or endorsed by them.
