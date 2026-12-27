# Character manager: canonical characters, game formats, library, transfers

Status: **built** (phase 4). Code: `src/GoldBox.Characters` (library), `src/GoldBox.CharacterTool`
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
  (section 3). Spell, item and effect numbers stay the source game's own, tagged with the table they index (`por`, `cotab`).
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
| `status` | section 3 |
| `npc` | morale and treasure share of an NPC member; absent for a player character |
| `items` | `[{table, type, nameWords, plus, saveBonus, readied, hiddenMask, cursed, weight, count, value, props, raw}]` |
| `effects` | `[{table, id, minutes, param, removeCallsHandler, raw}]` |
| `appearance` | portrait head/body, combat icon head/body/size/colours |
| `krynn` | `{order, deity, robe}` as terms (section 3); absent when the character has none of them |
| `buckRogers` | career, skills |
| `edited` | true once the editor (section 10) changed the character; the rules check then warns. Never cleared by a later edit; an undo brings back the earlier version with its own flag |
| `history` | `[{at, event, target, note}]`: import, export, transfer, edit, finished |
| `native` | `{format, record}`: the last game record (base64) |

A party file (`goldbox-party/1`) is `{format, name, members}` with full member documents, so it can be shared alone.

## 3. Terms

- Races: `monster dwarf elf gnome half-elf halfling half-orc human` (PoR codes 0..7), then the Krynn and Buck Rogers
  races. Classes: `cleric druid fighter paladin ranger magic-user thief monk` (PoR's level slots), `knight`, the Buck
  Rogers careers. Alignments: `lawful-good` … `chaotic-evil` in PoR's code order. Statuses: `okay animated removed
  fled unconscious dying dead petrified gone` (PoR 0..8). Money: `copper silver electrum gold platinum gems jewelry
  steel bronze credits`.
- Krynn (Champions of Krynn's codes 1 on, 0 = none): knightly orders `crown sword rose`; deities `paladine majere
  kiri-jolith mishakal sirrion reorx shinare`; robes `white red black`.
- A code a game uses that has no term is kept as `code-N`, so it round-trips.

## 4. Formats

| Format id | Game | Record | Files |
|---|---|---|---|
| `por-dos` | Pool of Radiance DOS v1.1–1.3 | 285 bytes, items 63, effects 9 | save `CHRDATxn.SAV/.ITM/.SPC`, party menu `NAME.CHA/.ITM/.SPC` + `CHARLIST.TXT` |
| `cotab-dos` | Curse of the Azure Bonds DOS v1.3 | 422 bytes, items 63, effects 9 | save `CHRDATxn.SAV/.SWG/.FX`, roster `NAME.GUY/.SWG/.FX` (no list file: Curse's Add scans its save folder); `docs/re/cotab-character-format.md` |
| `sotsb-dos` | Secret of the Silver Blades DOS v1.30 | 439 bytes, items 67, effects 9 | save `CHRDATxn.SAV/.STF/.SFX`, roster `NAME.WHO/.STF/.SFX`; Curse's fields at SotSB's places (`CreatureLayout.Sotsb`, `docs/re/sotsb-save.md`) |
| `por-amiga` | Pool of Radiance Amiga v1.0 | 288 bytes, items 65, effects 10 | save `CHRDATxn.sav/.itm/.spc` (+ `savgamX.dat`), roster `NAME.cha/.itm/.spc` + `charlist.txt` on the save disk; `docs/re/save-format.md` "Amiga character record" |
| `pod-dos` | Pools of Darkness DOS v1.10 | 510 bytes, items 63, effects 9 | save `CHRDATxn.SAV/.THG/.EFX` (+ `SAVGAMx.PTY`), roster `NAME.PC/.THG/.EFX`; `docs/re/pod-characters.md` |
| `cok-dos` | Champions of Krynn DOS v1.2 | 409 bytes, items 63, effects 9 | save `CHRDATxn.SAV/.STF/.SFX`, roster `NAME.WHO/.STF/.SFX`; `docs/re/cok-records.md`, `cok-save.md` |
| `dkk-dos` | Death Knights of Krynn DOS v1.10 | 216 bytes + 220 of caster part (`.WIZ`), kept joined as 436; items 63, effects 9 | save `CHRDATxn.GAM/.WIZ/.JNK/.EFF` (+ `SAVGAMx.PTY`), roster `NAME.PC/.WIZ/.JNK/.EFF`; `docs/re/dkk-records.md`, `dkk-save.md` |
| `dqk-dos` | The Dark Queen of Krynn DOS v1.1 | 414 bytes; items 17 bytes and effects 9 in the file, kept as 63 and 9 | the save itself, `SAVGAMx.QSV`; no roster files; `docs/re/dqk-ecl.md` section 6 |

Champions of Krynn (`CokCharacterCodec`): race codes 0..7 `silvanesti-elf qualinesti-elf half-elf mountain-dwarf
hill-dwarf kender human monster`; class code 7 and level slot 7 are the knight; money is silver, copper, bronze,
platinum, steel, gems, jewelry; 15 spell slots (cleric, druid, magic-user, five levels each); two ability sets as
Curse. Spell, item and effect ids are its own (table `cok`): another table's are refused, never written as they are.
Memorised spells are written in the order of its own sort (`tpov_009a:0fb2`, Curse's). Silver Blades uses the same file
names and a save game of the same 5,469 bytes, so the record's size (439 or 409) tells the two games apart, member by
member.

Death Knights of Krynn (`DkkCharacterCodec`) shares Champions' codec by field (`KrynnCharacterCodec`): the same races, classes and
Krynn codes; money is steel, gems and jewelry; four lists of eight spell levels, 74 memorised spells, spell ids up to 114 (table `dkk`).
A character without spells has no caster part and no `.WIZ`; giving one a spell makes the part.

Curse keeps two ability sets (permanent and current): the document's `abilities` are the current values (what the
screens show), `abilities.original` the permanent ones. Its race, class, alignment, status codes and level slots are
PoR's; spell ids 1..56 are PoR's spells (the name tables agree id for id), 57..100 Curse's own; effect ids are PoR's
numbering. Item ids are not mapped between the games (Curse's import carries no items).

PoR Amiga keeps DOS's fields (moved by alignment, big-endian words), so its document reads exactly as DOS's but for
the name (stored upper case after a Save, a space as 0xFF, at most 15 letters) and the icon colours (the Amiga's
pens of table 3, not EGA colours). Its codec reads and writes the canonical fields through the DOS view of the record,
so a round trip is byte-exact.

PoR's class code (record 0x2F) names the classes; the codec keeps the stored code when the document still names the
same classes, else writes the code for the new list (refused when PoR has none). A character built here (no native
record) starts from PoR's template: the icon colours, treasure share and in-play byte every shipped character has.

**Import** reads: a character or party document; a PoR record file with its item and effect files (DOS or Amiga,
told by the record's size); a whole original save game (`SAVGAMx.DAT`, Amiga `savgamX.dat`: its party, in order); the
Client's engine saves (`a.json` …) and its party-menu roster files; a game's folder (its `SAVGAMx.DAT`,
`SAVGAMx.PTY`, `CHRDATxn.SAV`, `CHRDATxn.GAM`, `.CHA`, `.GUY`, `.PC` and `.WHO` files, any case, the game by the record's size; a file of
another size is passed over). An engine save's members are of the game their record size names, with hit points above
255 whole.
Re-importing a character whose record, items and effects are already in the library is skipped.

**Export** writes the files of the character's own game: PoR `STEM.SAV` (save member) or with `--roster` `NAME.CHA`
(party-menu roster), with `.ITM` / `.SPC` when not empty; Curse `STEM.SAV` or `NAME.GUY` with `.SWG` / `.FX` (put a
`.GUY` in Curse's save folder and its Add lists it); PoR Amiga `STEM.sav` or with `--roster` `NAME.cha` with
`.itm` / `.spc` (NAME as the Amiga's own Save names the file: the stored name, 0xFF for a space; the name is added to
`charlist.txt` with an LF end, as hunk 16 +0x136 writes it; copy the files onto the save disk, `poolsave:`); Champions of Krynn `STEM.SAV` or `NAME.WHO` with `.STF` / `.SFX` (its Add lists every `.WHO` in its
save folder; NAME by the same stem rule as Curse's); Secret of the Silver Blades `STEM.SAV` or `NAME.WHO` with `.STF` / `.SFX`; Pools of Darkness `STEM.SAV` or `NAME.PC` with `.THG` / `.EFX`;
Death Knights `STEM.GAM` or `NAME.PC` with `.WIZ` / `.JNK` / `.EFF`. Silver Blades' record counts a scroll bundle (type 0x49) as one item
(0x160) though its scrolls are records of their own in `.STF`; the codec writes the count so. Pools of Darkness' known spells run to id 126. Hit points above 255 are written as 255 and the report names the
character. A character of another game is transferred first, where a transfer exists (section 7). A save member
is read by a save game only under a name it stores (`SAVGAMx.DAT`'s member stems, `CHRDATxn`): the tool's `--stem`
names it, the Client lists them (section 8). The PoR roster export also adds the character's name to `CHARLIST.TXT` (made
when missing), as the party menu's SaveChar (0x1E684) appends it: one line, ended CR LF (the bytes PoR v1.3 itself
wrote to the file on a Remove in DOSBox-X), the other lines left as they are, no line when the name is already
listed (a whole-line match, as LoadCharlist compares). One code path (`CharacterExport`: the targets, a plan of the files and what is already there, the
write) serves the tool and the Client, so both write the same bytes. A file of one of those names already there (any
case) stops the tool; the Client asks first and then writes over it (keeping its name's case, so no second copy), and
removes an item or effect file of the same stem that the character no longer has (left there, the game would read it
with the new record). Such a stale side file alone also stops the tool. Hillsfar comes in as an entry of
`CharacterExport.Targets` once its codec exists. `to-roster` puts a PoR character into the Client's party-menu
roster, from where the Client's Add takes it.

## 5. Rules check

With IGNORE RACE LIMITS on (`party-tools.md` section 3), no game's check reports a class or level the option allows; with it off the finding
ends in "(IGNORE RACE LIMITS allows it)", since a record does not say how it was made (`RaceLimitCheat`, s237). The same goes for a paladin or ranger in
PoR and PALADINS AND RANGERS (`PorKnights`, s252).

`check` tests a character against one game's rules as that game's own program has them. PoR (from the player's
`START.EXE` / module `program.json`): the races the race menu offers, classes by race, alignments by class, ability
ranges by race and gender and the class minimums (as Create clamps them), exceptional strength only with Str 18 and a
fighter level, the levels the experience table reaches, the race level limits (the training hall's rule), spell ids
and item types in range. Findings are errors (the game could not have made this) or warnings (experience below the
level, an edited character). Abilities that an effect or a readied item changes are checked as PoR's own values:
Enlarge (12), Strength and the gauntlets of ogre power (38, item kind 131) and Friends (14) keep the value they
replaced in their parameter, and the engine's ports of their handlers (0xF115, 0xF231) put it back when they are
removed; the check removes them, last first, and checks what is left, with a warning naming the stored value. With
the game's `ITEMS` file it also runs PoR's stat recalculation (START 0x1758, which the game runs before every View,
fight turn and item change) on the record: derived bytes it would change (THAC0, AC, damage, movement, weight, …) are
warnings.

Curse (from the player's Curse `START.EXE`): classes by race, alignments by class, ability ranges and class
minimums, exceptional strength (Str 18 with a fighter, paladin or ranger level, as creation rolls it), the levels its
experience table reaches and the demi-human level limits of its training hall. The hall's limit tests are equalities,
so a character above its limit (an import) is a warning, not an error. With the game's `ITEMS` file too, the check runs
Curse's load recalculation (stats and class, items included, `cotab-por-import.md` "Recalculation with items") on the
character's own record: a readied item the load would unready (its class cannot use it, not cursed) and derived bytes
the load would rebuild differently (THAC0, AC, saves, spell slots, movement, weight, …) are warnings; thief skills
pass with the program's +7 or without it (see section 7). A character as the program's load or the manager's fixed load
leaves it passes (`original-bugs.md`). An exceptional percentage above the race's limit is a warning: Curse's own
import keeps one, the manager's transfer caps it.

Champions of Krynn (`CokRulesCheck`; from the player's folder or an imported module): classes by race (DS:3A50); a
cleric's deity (the two dwarf races have Reorx only) and, for class and deity, the alignments creation leaves (DS:3C45
and the deity's mask); the White robe for a good magic-user, the Red for a neutral one; a knight's order, with the
ability minimums the Sword and the Rose ask of a knight who joins (DS:0B7E, DS:0B84); ability limits and class minimums
(DS:39E0, DS:3BDF) on the permanent set, Wisdom 13 for a cleric of two or three classes; exceptional strength with Str 18
and a fighter, ranger or knight level; the top of the class's experience row (DS:3C65; its row follows deity, robe and
order); the kender's fighter and ranger limit; spell ids 1..107 and item types 0..127. Warnings: too little experience
for the level, an edited character, hit points a file would cut, and what the load recalculation
(`tpov_00e6:0d20`, `tpov_00f7:0433`) would change (thief skills pass as the engine or as the program leaves them,
`original-bugs.md`). CoK v1.2 has no class change (no instruction found that stores to the former levels 0x101..0x108 or
to 0xD7; only creation and K write 0x5C..0x5E), so nothing clears deity, robe or order: a record with a former cleric,
magic-user or knight level may still hold that class's one without an error. The shipped party gives no finding.

Secret of the Silver Blades and Pools of Darkness (`SotsbRulesCheck`, `PodRulesCheck`, both on `DualClassRulesCheck`; from the
player's folder or an imported module, by the tables creation and training read): race, classes by race, alignments by
class, ability limits and class minimums on the permanent set (Wisdom 13 for a cleric of two or three classes), exceptional strength with Str 18
and a fighter, paladin or ranger level (now or before a class change), the top of the experience row (Pools: 40), spell ids 1..117 and
1..126, item types 0..127, current hit points above the maximum. **Class change:** the class byte names the new class only, the old
level stays in the record's second seven level bytes (0x118 and 0x158). That is legal for a human with one current class and one
old level of another class (two of Pools' shipped characters are such); anything else there is an error. Warnings: too little experience,
a level above the race's limit (training does not stop an import), the race a half-orc gets from the games' own import, an edited
character, hit points a file would cut, and what the load recalculation would change (movement is left out: it holds the save's party modifier).
Silver Blades' shipped party gives no finding; Pools' gives one warning each for DOMINIC and ABAGAIL: their files hold the damage of a 1d6
mace +3 where `ITEMS` has 1d6+1, so the load adds one.

Death Knights of Krynn (`CokRulesCheck` on `KrynnTables.Dkk`; from the player's folder or an imported module) is the same check on its
record and tables (`docs/re/dkk-party.md` sections 1 to 4): classes by race (DS:7423), alignments (DS:7618), ability limits and
class minimums (DS:73B3, DS:75B2), exceptional strength for a paladin too, experience rows (DS:7638; levels to 14, a thief's to
18), the level limit of race and class (DS:82D4), spell ids 1..114, item types 0..127, and the spell part of the record (`.WIZ`)
that every class but fighter, thief and fighter / thief has. Warnings instead of errors, because the game itself leaves them: a
knight below the abilities of the Sword or the Rose (the petition page raises him all the same, `original-bugs.md`); a class drained
to level 0 with its former level kept; and what Champions' rules allow and an import does not change (a mountain dwarf thief of
level 9, whose limit is 8 here, a Qualinesti's Wisdom of 3 to 5, an ability under a class minimum Champions does not ask). The load
recalculation is the program's three steps (`tpov_00cf:0e46`, `tpov_00c5:16d8(0)`, `tpov_00e5:050b`). The shipped party, the
program's own saves and every character Create and Train make give no finding.

A PoR Amiga character is checked by the same rules: the Amiga `program`'s tables equal DOS's (compared byte
for byte): classes by race (hunk 31 +0x2230), alignments by class (+0x2400), race and gender ability ranges
(+0x21BC) and class minimums (+0x239A), each referenced by Amiga Create (hunk 10 +0xF00 …), DOS's bytes exactly; the
experience table (+0x24B4, big-endian dwords, read by the training hall hunk 10 +0x2D44 and hunk 7 +0x2050, hunk 22
+0x49E8) holds DOS's values in every entry the check reads (levels 2–9 of each class; the entries that differ, the
cleric row's 0 and 11–13 and the magic-user row's 11–13, are never read by it); the race level limits are the same code (hunk 10 +0x2D44's tests equal
`LevelStats.RaceLimitStops`), and the race menu offers the same six races.

## 6. Library

```
characters/<id>.json       current version
backups/<id>/<stamp>.json  every earlier version (a write or a delete moves the old one here)
parties/<name>.json        party files
```

Default folder `$XDG_DATA_HOME/goldbox/characters/`. Nothing is erased: delete moves the character to its backups and
`undo` brings back the latest earlier version.

## 7. Transfer (`transfer.json`, module-format.md section 14)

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
| `encode` | `codec` | the document written as that game's record and read back (from another format: the fields that change listed) |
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
Curse never reads, are kept here too when racial). **Curse → SotSB is built in** (target `sotsb-dos`, `--game` = the
SotSB folder): SotSB v1.30's own import (start menu, Add, Curse; LoadChar `tpov_00f8:1ceb`, `tpov_00f8:13c3`;
`docs/re/sotsb-start-menu.md` section 3), matched under emulation: the fields copied to SotSB's places, the name cleaned of
spaces, the race recoded (Curse's half-orc becomes code 7), known spells kept for the ids SotSB has, Strength cut to
the race's and gender's limit; money and items dropped; a ranger gets effect 0x69, a paladin effect 8; then SotSB's
load recalculations. A name of spaces only hangs SotSB's import (`docs/re/original-bugs.md`): here the name ends empty.

**Hillsfar → Curse** (`docs/re/hillsfar-import.md`): Curse v1.3's own import of a Hillsfar `.HIL` (party menu,
Add, Hillsfar), ported whole as `CotabHillsfarImport` and matched byte for byte against twelve characters Curse wrote
in DOSBox-X. It is not a transfer step (it takes a `.HIL`, which is not a library character): `goldbox-chars hillsfar`
runs it. The `.HIL` is merged into the Curse (`.GUY`) or PoR (`.CHA`, converted as above first) character of the same
stored name in its folder, or with `--into KEY` into that library character: higher abilities, experience and age
kept, money replaced by gold / 5 platinum when Hillsfar's gold is worth more, cleric / fighter / magic-user / thief
levels reset to 1 by Hillsfar's class flags and then trained silently as far as the experience reaches (demi-human
limits apply), Hillsfar's hit points; on a `.GUY` merge Hillsfar's chime, wand, ring and potions become items. With no
such character a new one is made from the `.HIL` (300 platinum, racial effects). Fixed by default
(`original-bugs.md`): the PoR conversion's two bugs, the character's own items lost when Hillsfar items are made, the
racial effects a `.CHA` merge loses; a character that is not okay is refused (Curse hangs on it). The result is stored
as a `cotab-dos` character. A `.GUY` with readied gear is recalculated as Curse's load does (section 9,
`CotabPorImport.RecalcLoad`). **Client:** TAKE IN A GAME FOLDER, after taking in the folder's PoR and Curse files, lists the
folder's `.HIL` characters (HILLSFAR CHARACTERS); each is taken in AS CURSE DOES IT or INTO a library Curse or PoR
character, with a preview (APPLY / CANCEL); a refusal (no Curse program given with `--cotab`, a character not okay,
a damaged file) is a message page. Keyboard, mouse and pad (checked on Xvfb).

**Champions of Krynn takes no characters from other games, and only Death Knights of Krynn takes its characters.** Its Add
(`tpov_00a4:37a2`) sets the source DS:713E to 0 and asks for none; the list (`tpov_009e:0453`) scans only `*.who` and
takes only 409-byte records (the size word DS:086F[0]; the table's two other entries are never selected). The
manager offers it the one transfer row (TRANSFER TO DKK-DOS), and the export page, `export` and `transfer` say so (`Transfers.NoneBetween`); a
`transfer.json` of one's own is refused the same way, by its target and by the record its steps make.

**Champions of Krynn → Death Knights of Krynn is built in** (target `dkk-dos`, step `dkkCokImport`): Death Knights' own import
(`docs/re/dkk-cok-import.md`): seven item types stay behind, the age is capped by race, spell ids stay as they are, only steel, gems and
jewelry come along. With Death Knights' folder (`--game`; the Client: the running module or the game library) the program's
recalculations run too; without it the record keeps the copied values. NPCs are refused, as its Add lists none. Nothing else goes in, and
only The Dark Queen takes from it.

**Death Knights of Krynn → The Dark Queen of Krynn is built in** (target `dqk-dos`, step `dqkDkkImport`): Dark Queen's own import
(`docs/re/dqk-dkk-import.md`): name words, effects and spells get its numbers, items of type 0x36 stay behind, no hit points are capped.
With Dark Queen's folder (as above) its recalculations run too; without it the record keeps the copied values. NPCs are refused, as its import of a whole
save throws them away. Nothing leaves Dark Queen.

**PoR DOS ⇄ PoR Amiga is built in** (targets `por-amiga` and `por-dos`; no original program moves characters
between the two): the record's fields go to the other record's places as they are (the stale pointers cleared, the
Amiga's pads 0), items and effects likewise; the name as the Amiga's Save stores it (upper case, a space as 0xFF,
`.*,?/:;|` dropped); the icon colours between EGA colours and pens by `PorAmigaArt.IconPen` (the pair bytes come from
the player's Amiga `program`: `--game` with the Amiga folder, the Client's imported Amiga art). Back to DOS a pen with
no EGA colour of its own takes the nearest by RGB, the user's rule for EGA 5 and 13 (module-format.md section 18)
applied the other way (a decision): pens 12 and 13 (greys 555, 777) → EGA 8. The move is lossy by design: EGA 5 and 13 (which go to pens
6 and 7) come back as 4 and 12, and pens 12 and 13 come back from DOS as pen 4. In FS-UAE, DOS characters moved over load and show
as on DOS, and the Amiga saves them back with the same bytes but its pointers.

## 8. Tool (`goldbox-chars`)

`list`, `show KEY [--json]`, `import FILE|DIR…`, `export KEY OUTDIR [--format F] [--stem S] [--roster]`,
`to-roster KEY [DIR]`, `check KEY (--game DIR | --module DIR)`, `transfer KEY --to TARGET [--game DIR] [--apply]`,
`edit KEY FIELD=VALUE… [--apply]` (section 10), `hillsfar FILE.HIL --game DIR [--into KEY] [--apply]` (below)
(`check` of any later game's character but Curse's: its folder or module)
(`--game` = the Curse folder for `cotab-dos`, the Amiga folder with its `program` for `por-amiga` / `por-dos`, the Death Knights folder for `dkk-dos`), `history`, `delete`, `undo`, `party-save NAME KEY…`,
`party-import FILE`, `schemas DIR`; `--library DIR` picks the library. A KEY is an id, the start of one, or a name.

**Client:** the controls screen opened from the party menu has a CHARACTER MANAGER row: the library's characters,
TAKE IN THE PARTY MENU ROSTER / THE CLIENT SAVES (each with the other games' own rosters and saves folders) / A GAME FOLDER, EXPORT A SAVE GAME, and per character ADD TO THE PARTY MENU ROSTER,
CHECK THE RULES, TRANSFER TO each built-in target that takes the character (COTAB-DOS and POR-AMIGA for a DOS
character, POR-DOS for an Amiga one; preview, then APPLY), EXPORT TO GAME FILES (the Amiga's files too), HISTORY, EDIT (section 10), UNDO THE LAST
CHANGE, DELETE (UNDO THE DELETE on the list).
The training hall's ADD CHARACTER takes characters straight from here (s204, `ShellAdd`, `AddRosters`): ADD FROM WHERE? lists
the game's own roster, the roster of the game before it in the Client (Curse: also PoR's saves, and Hillsfar's files) and
CHARACTER MANAGER, which offers the library's characters of this game and of the game before it, converted by the
program's own import (Champions of Krynn: its own characters only, in its hall as at the start menu). The character stays in the library and in the other game's roster.
NPCs are left out where the program's own list leaves them out: Curse (0xF7; Pool's 0x84), Silver Blades (0xFF; Curse's),
Pools of Darkness (0x147; Silver Blades') and Champions (0xE7), with the programs' wrong bytes fixed (`original-bugs.md`).
Pool of Radiance's Add (0x1C9EC) shows the names of its list file and tests no NPC byte, so its NPCs stay listed.
Keyboard, mouse and pad each work it alone. `--cotab DIR` gives it the Curse program (transfer and Curse rules).

- **EXPORT TO GAME FILES** (`Screens/CharactersScreen.Export.cs`): the game (POOL OF RADIANCE (DOS), CURSE OF THE AZURE
  BONDS (DOS), and below); a character of another game gets the message instead, with a TRANSFER TO row when a transfer exists. Then the rules check of
  that game, as `check` runs it (PoR from the module's program, Curse from `--cotab`; without it RULES NOT CHECKED),
  its counts and messages (more than fit: ALL THE RULES MESSAGES lists them); errors do not stop the export (an edited
  character may break the rules on purpose). Then the kind: PARTY MENU ROSTER (NAME.CHA) / ROSTER (NAME.GUY) or SAVE
  GAME MEMBER (NAME.SAV). Then the folder picker (`automap.md` "The folder picker"; title EXPORT TO WHICH FOLDER?,
  starting in the last folder used, else the game's folder, else the saves folder). For a save member, SAVE MEMBER
  then lists the members of the folder's save games of that game (`CharacterExport.SaveMembers`), one row each:
  the save's letter, the member's file stem the save stores and the name in that record (`A: CHRDATA3 RHIANNON`;
  `(NO FILE)` when the record is missing), and NEW FILE (NAME.SAV); a member is written under its save's own stem.
  Files already there: REPLACE THEM? lists each (REPLACED / REMOVED), YES, REPLACE THEM or NO. The last page lists the
  files written (`CHARLIST.TXT` among them when the name was added) and what the game still needs (a Curse `.GUY`: its
  save folder; a NEW FILE save member: the save reads it only under a member's name). The export is in the
  character's history.
- **TAKE IN A GAME FOLDER**: the folder picker (only reading needed), then every character of the folder, as
  `import DIR` takes them; ones already in the library are counted, not added again. An Amiga folder (its
  `savgamX.dat`, `CHRDATxn.sav`, `NAME.cha`) is read the same way, told from DOS's by the files' sizes.
- **POOL OF RADIANCE (AMIGA)** among the export's games: PARTY MENU ROSTER (NAME.cha, the name as the Amiga stores
  it, the line added to `charlist.txt` with an LF end) or SAVE GAME MEMBER (the members of the folder's `savgamX.dat`).
  Checked on Xvfb: keyboard (an Amiga folder taken in: 6 taken in, 6 already there), virtual pad (a
  roster export: files and `charlist.txt` byte-equal to the `goldbox-chars` export that the Amiga game's Add read in
  FS-UAE), mouse (a save member of an Amiga save replaced through the member list and the replace question: files
  byte-equal to the tool's `--stem` export).
- **CHAMPIONS OF KRYNN (DOS)**: ROSTER (NAME.WHO) or SAVE GAME MEMBER; the rules from the running Champions module, else
  its folder in the game library. Checked on Xvfb: keyboard (its folder taken in: 6 taken in, 6 already there; the rules
  check; a roster export, files byte-equal to the member's; ADD CHARACTER > CHARACTER MANAGER in the hall) and virtual pad
  (Add from the manager, the editor's DEITY and ROBE rows, the spell list with Champions' names).
- **SECRET OF THE SILVER BLADES (DOS)**, **POOLS OF DARKNESS (DOS)**: ROSTER (NAME.WHO, NAME.PC) or SAVE GAME MEMBER; the rules
  from the running module, else the game's folder in the library (RULES NOT CHECKED without one).
- **EXPORT A SAVE GAME** (`Screens/CharactersScreen.SaveExport.cs`; the files are `EngineSaveExport`'s, as `goldbox-import save-export`
  writes them): the game (left out when only one has saves), the save (A to J, K to Z, the autosaves; first member, date), the
  folder picker, starting in that game's folder. A save of A to J keeps its letter; another takes the first letter the folder has no `SAVGAMx`
  file of (A when all ten are there). Files of that save already there: REPLACE THEM? with their number, YES, REPLACE THEM / WRITE IT AS
  SAVE x INSTEAD (a free letter) / NAME THE FILES / NO. A replace also removes a member's item, effect or caster file and the slot's
  `VAULTx.DAT` that the new save does not have (the DOS game would read them with it). The last page names the letter to load and each hit point
  value above 255 that was cut.
- Checked on Xvfb: keyboard (PoR roster export through the picker, folder import, a PoR save member replaced
  from the member list), mouse (export with the replace question, folder import clicking `..`, a folder and USE THIS
  FOLDER, a PoR save member picked by a click, a PoR roster export adding to `CHARLIST.TXT`) and virtual pad (Curse
  roster export, folder import, a Curse save member replaced). The files (and `CHARLIST.TXT`) were byte-equal to
  `goldbox-chars export` of the same characters (`--stem` for the members), and to the game files they came from.
  In DOSBox-X: PoR v1.3's Add listed and added a character the Client exported, with no hand edit of `CHARLIST.TXT`;
  save A, with its member CHRDATA3 replaced by the Client (an edited RHIANNON), loaded with her HP 12 as edited; an
  edited PoR character was added and viewed (Int 18, HP 9); a PoR character transferred to Curse and exported as
  `.GUY` was listed by Curse v1.3's Add (from Curse), added and viewed.

## 9. Open

A whole save game's export is done for all eight games (section 8). Silver Blades' vault is written as `vault.dat`
(s235), the one file all saves of a DOS folder share. Hillsfar has no codec for writing. A PoR item built here (no raw record) keeps an empty 41-byte name cache, which does not matter: DOS PoR
names every item it shows itself (START 0x0FE2) and rewrites the cache as it goes (DOSBox-X: a cache set to "ZZZZ" and
an empty one showed FLAIL and BANDED MAIL on View and Items, and the save wrote the composed names back;
`tests/fixtures-private/por/dosbox-v1.3/item_name_cache`). Curse's recalculation with items, the earlier-class paths
and the former thief's second skill pass are ported and matched in DOSBox-X (`cotab-por-import.md` "Recalculation
with items"; `CotabPorImport.RecalcLoad`, used by the Curse rules check), and creation's exceptional strength is read:
a fighter, paladin or ranger level with Str 18.

## 10. Editor (phase 6)

The character editor changes a library character's fields directly, as the Gold Box Companion's editor and Save Game
Editor do (`re/gbc-features.md` sections 6 and 9). No original program has one. Code: `CharacterEditor` (library),
`goldbox-chars edit`, the Client's EDIT page (`Screens/CharactersScreen.Editor.cs`).

- **Bounds are the record's, not the rules'.** A value must fit what the character's record holds: abilities 1..25 (the
  program's ability tables end at 25), exceptional strength 0..100, a class level 0..40 (GBC's top; the record holds a
  signed byte), hit points from 0 with no top (`re/wide-hp.md`), experience 0..2,147,483,647, age and money 0..65,535, item plus and save bonus
  −128..127, count 0..255, value and weight 0..65,535, effect minutes 0..65,535 and parameter 0..255, spell ids 1..56
  (PoR), 1..100 (Curse), 1..117 (Silver Blades), 1..126 (Pools of Darkness), 1..107 (Champions of Krynn) or 1..114 (Death Knights), money the kinds the game has. Levels are edited for the classes the character has; a class change is the class
  conversion's (`party-tools.md`) or a transfer's. The rules check (section 5) reports what breaks the game's rules.
- **Edits.** `str int wis dex con cha strExc` (Curse: the permanent set follows the current one), `age xp hp hpMax
  hpRolled status`, `level.CLASS`, `money.KIND`, `spell+=ID` / `spell-=ID` (known), `spells=all|none`,
  `memorized=none`, `drain=none`, `item-=N` (1-based), `item.N.plus|saveBonus|count|value|weight|readied|identified|cursed`
  (identified = hide mask 0; not identified = the item's own mask, or else the one PoR's item generator gives the
  type; Champions of Krynn: the low three bits only, since a scroll's higher bits are its robe, with its own generator's
  masks; PoR's GAME.OVR 0x25C99: 6, the two words before the type word hidden, or 4 for the armours 50–58, only the plus word;
  Curse's generator is the same code; `ItemIdentification`), `effect-=N`,
  `effect.N.minutes|param`, `effects=none`; for a Champions of Krynn character `order`, `deity`, `robe` (a term or `none`).
- **Silver Blades' scroll bundles** (type 0x49) keep their count: removing a scroll lowers the bundle's count, the last
  one takes the bundle with it, removing the bundle removes its scrolls; the bundle's `count` itself can't be edited.
- **Marked edited.** Any change sets `edited` and is stored as a new version (the old one goes to the backups, so UNDO
  THE LAST CHANGE takes it back) with a history entry `edit` whose note lists every change (`str: 16 -> 17; …`).
  A value set to what it already was is no change.
- **Written back losslessly.** The game record is written as for any other change (section 1): only the edited fields'
  bytes differ.
- **Tool.** `goldbox-chars edit KEY FIELD=VALUE…` previews the changes; with `--apply` it stores them. A value out of
  range or an unknown field stops the whole edit (exit code 1).
- **Client.** The character's page has EDIT: a page of rows STR … CHA, LEVEL per class, HP, MAX HP, XP (steps of
  1000), AGE, STATUS (Champions of Krynn: ORDER, DEITY, ROBE for the classes that have them); SPELLS (learn or forget each, all, clear memorised), ITEMS (per item: plus, save bonus, count,
  value, readied, identified, cursed, remove), EFFECTS (minutes, parameter, remove, remove all), CLEAR THE DRAIN, SAVE
  (n CHANGES), CANCEL. Left / right (keys, d-pad, stick) or a click on a row's − / + marks step a value; Confirm or a
  click toggles or opens; Cancel or a right click goes back. Nothing is stored before SAVE; leaving the page drops the
  draft.
