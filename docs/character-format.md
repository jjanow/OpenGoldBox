# Character manager: canonical characters, game formats, library, transfers

Status: **draft 1, built** (phase 4, s74). Code: `src/GoldBox.Characters` (library), `src/GoldBox.CharacterTool`
(`goldbox-chars`), schemas in `src/GoldBox.Characters/Schemas/` (character, party) and
`src/GoldBox.Data/Module/Schemas/transfer.schema.json`. Per-game record layouts are in `docs/re/` (PoR:
`character-format.md`, `item-format.md`, `save-format.md`; Curse: `cotab-character-format.md`).

The manager keeps characters outside any one save. It reads each game's own files, stores one canonical JSON
document per character, checks a character against a game's rules, moves it between games by the target's transfer
rules and writes it back in any game's own format.

## 1. Principles

- **Lossless.** A character read from a game keeps that game's record bytes (`native`, each item's and effect's
  `raw`). Writing it back to the same game lays the canonical fields over those bytes, and a field is written only
  where the document's value differs from what the bytes already say. So import → export gives the same files byte for
  byte, and an edit changes only its own bytes. Bytes the document does not model (stale pointers, combat leftovers,
  unknown fields) ride along untouched.
- **Superset.** The document has room for the fields of every game's character as the Gold Box Companion's layout
  comparison of all twelve games lists them (`formats.zip`, "Offsets compared"; `docs/re/survey-*.md`): two ability
  sets (Curse on), former and highest levels per class, highest experience, magic resistance, Krynn's order, deity
  and robe, Buck Rogers' Technology, eight saves, career and skills, all money kinds. A game that lacks a field leaves
  it empty. Only PoR and Curse are decoded so far; the other games' fields are filled when their codecs come
  (phase 5), and their exact shapes may still change then (Buck Rogers' skills are mostly undecoded in the sources).
- **Rules terms, not game text.** Races, classes, alignments, statuses and money kinds are canonical lower-case names
  (§3). Spell, item and effect numbers stay the source game's own, tagged with the table they index (`por`, `cotab`).
  A transfer maps them.
- **Original rules first.** A transfer along an original chain (PoR → Curse …) applies the sequel's own import rules,
  read from its program. Other transfers are clamped by the target's rules and shown before they apply.

## 2. The character document (`goldbox-character/1`)

One JSON file, camelCase, `null` members left out. Main members:

| Member | Meaning |
|---|---|
| `format` | `goldbox-character/1` |
| `id` | GUID, stable for the character's life in the library |
| `name`, `gender`, `race`, `alignment`, `age` | |
| `abilities` | `str`, `strExc` (1..100 with Str 18; 100 = 18/00), `int`, `wis`, `dex`, `con`, `cha`, `tch` (Buck Rogers), `original` (the unmodified set, in the games that keep one) |
| `classes` | `[{class, level, formerLevel, highestLevel}]` in the game's level-slot order |
| `experience`, `highestExperience` | |
| `magicResistance` | percent (Silver Blades on) |
| `hitPoints` | `max`, `current`, `rolled` (max without the Constitution bonus) |
| `drain` | levels and max HP lost to energy drain |
| `money` | kind → amount |
| `spells` | `table`, `known`, `memorized`, `pending` (chosen, learned at the next rest), `slots` |
| `saves`, `thiefSkills` | in the game's order |
| `thac0Base`, `armorClassBase`, `movementBase` | real values (not the 60 − x bytes) |
| `status` | §3 |
| `npc` | morale and treasure share of an NPC member; absent for a player character |
| `items` | `[{table, type, nameWords, plus, saveBonus, readied, hiddenMask, cursed, weight, count, value, props, raw}]` |
| `effects` | `[{table, id, minutes, param, removeCallsHandler, raw}]` |
| `appearance` | portrait head/body, combat icon head/body/size/colours |
| `krynn` | order, deity, robe codes |
| `buckRogers` | career, skills |
| `edited` | true once the editor (§10) changed the character; the rules check then warns. Never cleared by a later edit; an undo brings back the earlier version with its own flag |
| `history` | `[{at, event, target, note}]`: import, export, transfer, edit, finished |
| `native` | `{format, record}`: the last game record (base64) |

A party file (`goldbox-party/1`) is `{format, name, members}` with full member documents, so it can be shared alone.

## 3. Terms

- Races: `monster dwarf elf gnome half-elf halfling half-orc human` (PoR codes 0..7), then the Krynn and Buck Rogers
  races. Classes: `cleric druid fighter paladin ranger magic-user thief monk` (PoR's level slots), `knight`, the Buck
  Rogers careers. Alignments: `lawful-good` … `chaotic-evil` in PoR's code order. Statuses: `okay animated removed
  fled unconscious dying dead petrified gone` (PoR 0..8). Money: `copper silver electrum gold platinum gems jewelry
  steel bronze credits`.
- A code a game uses that has no term is kept as `code-N`, so it round-trips.

## 4. Formats

| Format id | Game | Record | Files |
|---|---|---|---|
| `por-dos` | Pool of Radiance DOS v1.1–1.3 | 285 bytes, items 63, effects 9 | save `CHRDATxn.SAV/.ITM/.SPC`, party menu `NAME.CHA/.ITM/.SPC` + `CHARLIST.TXT` |
| `cotab-dos` | Curse of the Azure Bonds DOS v1.3 | 422 bytes, items 63, effects 9 | save `CHRDATxn.SAV/.SWG/.FX`, roster `NAME.GUY/.SWG/.FX` (no list file: Curse's Add scans its save folder); `docs/re/cotab-character-format.md` |

Curse keeps two ability sets (permanent and current): the document's `abilities` are the current values (what the
screens show), `abilities.original` the permanent ones. Its race, class, alignment, status codes and level slots are
PoR's; spell ids 1..56 are PoR's spells (the name tables agree id for id), 57..100 Curse's own; effect ids are PoR's
numbering. Item ids are not mapped between the games (Curse's import carries no items).

PoR's class code (record 0x2F) names the classes; the codec keeps the stored code when the document still names the
same classes, else writes the code for the new list (refused when PoR has none). A character built here (no native
record) starts from PoR's template: the icon colours, treasure share and in-play byte every shipped character has.

**Import** reads: a character or party document; a PoR record file with its item and effect files; a whole original
save game (`SAVGAMx.DAT`: its party, in order); the Client's engine saves (`a.json` …) and its party-menu roster files.
Re-importing a character whose record, items and effects are already in the library is skipped.

**Export** writes the files of the character's own game, never over an existing file: PoR `STEM.SAV` (save
member) or with `--roster` `NAME.CHA` (party-menu roster; add the name to `CHARLIST.TXT`), with `.ITM` / `.SPC` when
not empty; Curse `STEM.SAV` or `NAME.GUY` with `.SWG` / `.FX` (put a `.GUY` in Curse's save folder and its Add lists
it). A character of another game is transferred first. `to-roster` puts a PoR character into the Client's party-menu
roster, from where the Client's Add takes it.

## 5. Rules check

`check` tests a character against one game's rules as that game's own program has them. PoR (from the player's
`START.EXE` / module `program.json`): the races the race menu offers, classes by race, alignments by class, ability
ranges by race and gender and the class minimums (as Create clamps them), exceptional strength only with Str 18 and a
fighter level, the levels the experience table reaches, the race level limits (the training hall's rule), spell ids
and item types in range. Findings are errors (the game could not have made this) or warnings (experience below the
level, an edited character). Abilities that a readied item or effect changes are checked as stored `[?]`.

Curse (from the player's Curse `START.EXE`): classes by race, alignments by class, ability ranges and class
minimums, exceptional strength, the levels its experience table reaches and the demi-human level limits of its
training hall. The hall's limit tests are equalities, so a character above its limit (an import) is a warning, not an
error. Thief skills are not checked (the program's own files carry its +7, see §7).

## 6. Library

```
characters/<id>.json       current version
backups/<id>/<stamp>.json  every earlier version (a write or a delete moves the old one here)
parties/<name>.json        party files
```

Default folder `$XDG_DATA_HOME/goldbox/characters/`. Nothing is erased: delete moves the character to its backups and
`undo` brings back the latest earlier version.

## 7. Transfer (`transfer.json`, module-format.md §14)

A target (a game format or a module) ships `goldbox-transfer/1`: `{format, target, accepts: [{from, source, steps}]}`.
A character is taken when an entry names its `native.format` (or `*`); the steps run in order and each change is
listed for the preview. Steps:

| `op` | Arguments | Effect |
|---|---|---|
| `capLevel` | `max`, `class` | levels above max lowered |
| `setMoney` / `capMoney` | `kinds`, `value` / `max` | money set or capped |
| `dropItems` | `types` | every item (or those types) removed |
| `clearEffects` | | every effect removed |
| `setStatus` | `status` | |
| `healFull` | | current HP := max |
| `mapSpells` | `table`, `map` | spell ids renumbered; unmapped ones dropped |
| `encode` | `codec` | the document written as that game's record and read back |

| `cotabPorImport` | `fixes` | Curse's own import of a PoR character, ported whole (needs the player's Curse program) |

Each step may carry a `note` (the rule it stands for), shown in the preview; the preview lists every field that
changes. **PoR → Curse is built in** (target `cotab-dos`): Curse v1.3's own import (party menu, Add, Pool;
`docs/re/cotab-por-import.md`), matched byte for byte against the files Curse wrote in DOSBox-X. In short: abilities
clamped to Curse's race limits; money dropped, 300 platinum; items dropped; memorised spells dropped, spell 36
forgotten, cleric spells of every level with slots learned; only the racial effects kept; levels, XP and HP as they
are; THAC0, saves, spell slots, thief skills rebuilt by Curse's tables. Two original bugs are fixed
(`docs/re/original-bugs.md`): the permanent Strength set to the race's exceptional-Strength limit, and +7 on every
thief skill. Curse's import reads the racial effects from the PoR roster file named after the character; the manager
takes them from the character itself (the same records for a roster character; a save-game member's effects, which
Curse never reads, are kept here too when racial).

## 8. Tool (`goldbox-chars`)

`list`, `show KEY [--json]`, `import FILE…`, `export KEY OUTDIR [--format F] [--stem S] [--roster]`,
`to-roster KEY [DIR]`, `check KEY (--game DIR | --module DIR)`, `transfer KEY --to TARGET [--game DIR] [--apply]`,
`edit KEY FIELD=VALUE… [--apply]` (§10)
(`--game` = the Curse folder for `cotab-dos`), `history`, `delete`, `undo`, `party-save NAME KEY…`,
`party-import FILE`, `schemas DIR`; `--library DIR` picks the library. A KEY is an id, the start of one, or a name.

**Client:** the controls screen opened from the party menu has a CHARACTER MANAGER row: the library's characters,
TAKE IN THE PARTY MENU ROSTER / THE CLIENT SAVES, and per character ADD TO THE PARTY MENU ROSTER, CHECK THE RULES,
TRANSFER TO COTAB-DOS (preview, then APPLY), EDIT (§10), HISTORY, UNDO THE LAST CHANGE, DELETE (UNDO THE DELETE on
the list).
Keyboard, mouse and pad each work it alone. `--cotab DIR` gives it the Curse program (transfer and Curse rules).

## 9. Open `[?]`

- A PoR item built here (no raw record) has an empty 41-byte name cache; the engine names items itself, the DOS game
  may show the cache.
- The Amiga PoR character (288 bytes) is mostly undecoded (`save-format.md` "Amiga"); no `por-amiga` codec yet.
- Curse: a dual-class thief's second thief-skill pass, the item recalculation with items, the Hillsfar import
  (`cotab-por-import.md` "Not covered"); the exceptional-strength classes of Curse's creation (fighter, paladin,
  ranger assumed from the shipped paladins).
- A whole save game is not exported (characters only); the later games' codecs come with phase 5.

## 10. Editor (phase 6, lane H)

The character editor changes a library character's fields directly, as the Gold Box Companion's editor and Save Game
Editor do (`re/gbc-features.md` sections 6 and 9). No original program has one. Code: `CharacterEditor` (library),
`goldbox-chars edit`, the Client's EDIT page (`Screens/CharactersScreen.Editor.cs`).

- **Bounds are the record's, not the rules'.** A value must fit what the character's record holds: abilities 1..25 (the
  program's ability tables end at 25), exceptional strength 0..100, a class level 0..40 (GBC's top; the record holds a
  signed byte), hit points 0..255, experience 0..2,147,483,647, age and money 0..65,535, item plus and save bonus
  −128..127, count 0..255, value and weight 0..65,535, effect minutes 0..65,535 and parameter 0..255, spell ids 1..56
  (PoR) or 1..100 (Curse). Levels are edited for the classes the character has; a class change is the class
  conversion's (`party-tools.md`) or a transfer's. The rules check (§5) reports what breaks the game's rules.
- **Edits.** `str int wis dex con cha strExc` (Curse: the permanent set follows the current one), `age xp hp hpMax
  hpRolled status`, `level.CLASS`, `money.KIND`, `spell+=ID` / `spell-=ID` (known), `spells=all|none`,
  `memorized=none`, `drain=none`, `item-=N` (1-based), `item.N.plus|saveBonus|count|value|weight|readied|identified|cursed`
  (identified = hide mask 0; not identified = the item's own mask, or all three words hidden `[?]`), `effect-=N`,
  `effect.N.minutes|param`, `effects=none`.
- **Marked edited.** Any change sets `edited` and is stored as a new version (the old one goes to the backups, so UNDO
  THE LAST CHANGE takes it back) with a history entry `edit` whose note lists every change (`str: 16 -> 17; …`).
  A value set to what it already was is no change.
- **Written back losslessly.** The game record is written as for any other change (§1): only the edited fields'
  bytes differ.
- **Tool.** `goldbox-chars edit KEY FIELD=VALUE…` previews the changes; with `--apply` it stores them. A value out of
  range or an unknown field stops the whole edit (exit code 1).
- **Client.** The character's page has EDIT: a page of rows STR … CHA, LEVEL per class, HP, MAX HP, XP (steps of
  1000), AGE, STATUS; SPELLS (learn or forget each, all, clear memorised), ITEMS (per item: plus, save bonus, count,
  value, readied, identified, cursed, remove), EFFECTS (minutes, parameter, remove, remove all), CLEAR THE DRAIN, SAVE
  (n CHANGES), CANCEL. Left / right (keys, d-pad, stick) or a click on a row's − / + marks step a value; Confirm or a
  click toggles or opens; Cancel or a right click goes back. Nothing is stored before SAVE; leaving the page drops the
  draft.
