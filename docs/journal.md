# The in-game journal (JOURNAL)

The Gold Box games send the player to a printed Adventurer's Journal: a text says to read an entry, and the entry's
text is on paper. The game files hold no journal text, only the numbers the area texts print. The JOURNAL
keeps a list of those numbers, with where and when the party saw them, so the player can look them up in their own
printed journal, or (s235) read the entry in the game from their own PDF of it ("The entry from the PDF" below).

No original game keeps such a list; it is ours. Gold Box Companion shows journal entries over the game window (by
number, from the manual PDFs), which is a different thing. Built as an option (off by default); standard since s207
(backlog step 18d, the s193 rule): every played game records (`JournalLog.Recording`), the `Journal` setting and its
OPTIONS row are gone (an older settings file's key is ignored). No module `features` switch forbids it (none asked).

## How entries are detected (PoR)

PoR's area scripts name a journal item only in the text they print (PRINT and PRINTCLR, ecl-format.md). The Client
reads every script text as it is printed (`ClientPlayer.Print` and `PrintReturn` feed `JournalLog`):

- A PRINTCLR starts a new message; a PRINT adds to it; PRINTRET adds a line break. The message is matched as a whole,
  so a number that a script prints on its own after the words still counts. The VM prints a value whole (a PRINT of a
  value is turned into its decimal string at once), so a number is never split over two prints.
- **Entries:** the word ENTRY or ENTRIES followed by numbers: `ENTRY n`, `ENTRIES n AND m`, `n, m`, `n, AND m`, also
  in brackets. The word with no number after it (a hall entry, "a typical entry") names nothing.
- **Tavern tales:** `TAVERN TALE n`. Block 0 prints the words, then the tale's number from a variable.
- **Proclamations:** `PROCLAMATION` or `PROCLAMATIONS` followed by Roman numerals, one or a list. Block 0 prints the
  word (0x138F) and then a numeral from a string variable with no space between them, so the detector allows none.
  Seen in DOSBox-X: the program draws them joined (`PROCLAMATIONCI.` when the word starts the line); in the real
  scene the word ends the line and the numeral wraps to the next one. The Client draws both cases pixel for pixel as
  DOSBox-X (the text window) and records them (below, "Checked").
- Matching ignores case. The Amiga's `ecl.dax` holds every one of these texts as the same packed bytes as v1.3 (63
  texts, same block ids), so whatever case its decoder gives, the same items are recorded. (Its decoder was not
  read; a script text printed in FS-UAE came out upper case, `por-art-formats.md`, the typed answer.)

Kinds and numbers seen in PoR v1.3 (`JournalTests.The_por_scripts_name_these_entries`, a walk of every block's PRINT
texts in block order, following a GOSUB into a run of texts):

- Entries named in the texts themselves: 3, 7, 8, 10, 11, 14, 19, 21, 23, 25, 26, 27, 29, 30, 31, 33, 35, 37, 38, 40,
  41, 43, 46, 47, 48, 49, 50, 51, 53, 55, 56, 57.
- Entries whose number a caller prints after block 13's shared text (a GOSUB to 0x1C14): 16, 20, 28, 42.
- Proclamations in a text of their own: LIX, LXIV, LXXVIII, CIX. The others come from a string variable block 0 sets
  from its own literals (0x13C4 on, picked by the count $4AC1 that block 8 raises): CI, CXXVI and CX, CXXXIV, CLIV, CXIV,
  CCIV, CXXIX, CCI (CXIV twice); and LIX. So they too are known from the files, but recorded only when printed.
- Tavern tales: block 0 prints `TAVERN TALE ` and RANDOM 22 + 1, so tales 1–23.
- The printed journal (the 1988 Adventurer's Journal, `docs/manuals/por/`) numbers its entries 1–58. 22 of them (1,
  2, 4, 5, 6, 9, 12, 13, 15, 17, 18, 22, 24, 32, 34, 36, 39, 44, 45, 52, 54, 58) are named by no v1.3 text: no
  literal, no caller of block 13's shared text, and no other text of the scripts ends in ENTRY with a number printed
  after it (every block's PRINT texts). **Decision:** the journal lists only what the texts print, so those
  entries are never recorded; nothing is added for them and no entry's text is supplied (numbers only).

Pools of Darkness (s202): its JOURNAL opcode 0x1F prints the program's own line, "... journal entry n.", in the text
window (`PodGameHost.Journal`); the same reading takes the number from it. The clock is global bytes 4–10, the overland's
square global bytes 0x24 / 0x25. DQK's opcode is the same and is read the same way (s236, entry 54 seen); its two PDFs are in the table.

## What is kept

Each item once, the first time it is seen (a later text naming it again adds nothing), in that order. With it:

- where: the area script (ECL block), the map, the square (the overland's x, y in location types 2–4, as the
  position line shows them) and the facing;
- when: the game clock's cells (years, months, days, hours, minutes, `GameClock`). The screen shows the day from 1
  (30-day months, 12-month years) and HH:MM.

## Save section

The engine save's `qol.journal` section (docs/module-format.md section 15, `QolSaveSections`):

```json
{
  "entries": [
    { "n": 12, "kind": "entry", "script": 1, "map": 1, "x": 15, "y": 4, "facing": 6,
      "years": 0, "months": 0, "days": 3, "hours": 14, "minutes": 5 }
  ]
}
```

`kind` is `entry`, `tale` or `proclamation` (missing reads as `entry`); `n` is the number (a proclamation's value,
shown in Roman numerals); `map` is null where the area has none. The section is written only when the list is not
empty, so a save made before any entry was seen has no section. A Load takes the save's list (empty for a save without the section); a new game and an area jump start empty
(`QolSaveSections.Reset`, added for this: every section gets null). Exporting to the DOS game's own files drops it.

## Screen and keys

`JournalScreen`: number (entries as digits, `TALE n`, `PR` and the numeral), area, square and facing, day and time;
16 rows a page. Up / down scroll, left / right page; the mouse pages with the MORE line; Cancel, the journal key,
Controls or a right click go back.

- Keyboard F2, pad right stick down (`GameAction.Journal`). The command line reads neither: F1 is Controls, the right
  stick's directions are the fight's diagonals, J is the hall's J. Rebindable on the controls screen.
- Mouse: the controls screen's OPEN JOURNAL row.
- Pad: also the JOURNAL entry of the quick menu (hold Back, `qol-plan.md` Lane I "Quick menu"), where F2 would open it.
- Only on the command line (3D view or overland) with no question pending.

## The entry from the PDF

ALL-Q1, decided s234, built s235. Ours; the project ships no journal text or picture, only where each entry is printed.

- **Options** (OPTIONS, group JOURNAL): JOURNAL PAGES, OFF or ON (the default: without a PDF nothing changes). JOURNAL PDF, for
  the running game: AUTO, or a file chosen in the folder picker, which then lists PDFs too (`LibraryGame.JournalPdf`).
  AUTO takes a known journal of this game (2 to 64 MB) from the game's folder, a folder in it or the folder it is in.
- **The offer:** when a text names an entry, tale or proclamation the PDF has, the frame's top line reads e.g. `F2: READ ENTRY 11`
  (`RSTICK DOWN` for the pad, `CLICK HERE` for the mouse) while the party stands on that square. The journal key or button or a
  click on the line opens it, also while the game waits for a key; the game stands still meanwhile. Once read, F2 is the list again.
- **The list** (F2): with a PDF open a row is chosen (the newest first) and Confirm or a click shows it. Without one, or with the
  option off, the list is as it was; a named PDF that cannot be used gives its reason below the list.
- **The page** (`JournalPageScreen`): the entry's pieces one under the other, drawn over the frame's rows 1-23 in the
  window's own resolution. Up / down or the wheel scroll, PgUp / PgDn, the right stick or a click in the upper or lower half
  page, Confirm steps the size (as wide as the view; twice that; all of it), left / right pan a large page and else go to
  the entry before or after, as Home / End (LB / RB) always do, only among entries the game has named. Cancel, F2, or a right click go back.
- **What cannot be shown** says why in plain words (no PDF, not there, not a PDF, locked, another game's, entry not found, page not drawn) and
  sends the player to the printed journal by the number.

How an entry is found (`src/GoldBox.Client/Paper/`):

- Known PDFs: `JournalPages.json`, for each its page sizes and, by number, the page and rectangles in points. The fourteen known ones
  are scans of the original booklet and of the 1994 reprint for each of the seven games (Dark Queen's two since s236: 67 entries each, no tales). One is recognised by its number of pages and every
  page's size (within 0.6 points): a scan's pages all differ a little, and unlike a hash this survives a PDF being saved anew.
- `tools/scripts/journal_pages.py` builds the table from the text layers' headings and the ink on the pages; what the text layer has
  wrong or cannot tell (a map over two columns, an entry running round another) is given by hand in `journal_pages.json` beside it.
  `--check DIR` draws the pieces over the pages.
- Any other PDF: its text layer is searched for the headings; the page with the heading and the next are shown whole.
- Not printed, so in no table: entry 13 in Pools of Darkness, in Death Knights and in Dark Queen. The 1994 reprint of Curse leaves out the last eight lines of entry 51.
- PDFium draws the pages, on background tasks, at the window's scale, one at a time and none longer wanted; up to 160 MB of pictures are kept.

## Quests (Pool of Radiance)

POR-Q3, s236. Ours. The View key (V), the pad's View button (Start) or a click on the left half of the journal's bottom line opens QUESTS (`QuestScreen`, behind
`JournalWithQuests`, so `JournalScreen` itself is unchanged): the commissions, open ones first, then DONE (not yet reported), then PAID, then the
blocks. Up / down, the wheel or pointing choose a row; the lines below say what is next. Cancel, View, F2 or a right click go back.

A module imported with the Amiga disks keeps the DOS game's scripts (only art is added), so the page is the same there (s237,
`QuestScreenTests.The_page_works_on_a_module_with_the_Amiga_disks`).

- **State** (`PorQuests`, `src/GoldBox.Data/Por/`): block 8 pays for a cell of $4AA6 to $4ABF that is 254 and makes it 255. Cadorna's two, the
  bishop's, the gate's, the castle's, the heir's, the auction's and the graveyard's have a cell for having been given.
- **Told:** the other eight have none, so the clerk's text is read as it is printed in script 8 (`QuestLog`, one place name or word each) and
  kept in the save's `qol.quests` section, `{"told": ["slums", …]}`. An older save has none: the clerk names the first three open ones at every
  visit (`$A845`), so the list fills again from there.
  Work done before it was asked for is not listed until the clerk pays for it.
- **Counts:** the Slums $4ABB of 25, Kuto's Well $4A22 of 10, Podol Plaza $4A34 of 9 (64 while the auction is on: none shown), the Textile House
  $4AE4 of 9 and its chief $4A75, Kovel Mansion $4A45 of 21 thieves. The Wealthy Area has no count, only cleared ($4AA8).

## Bestiary (Pool of Radiance)

POR-Q2, s252. Ours, an addition. The automap's key or button (M, left stick pressed; the journal reads neither otherwise) or a click on the right half
of the journal's bottom line opens BESTIARY (`BestiaryScreen`, behind `JournalWithQuests`): the monsters this party has fought, by name. Up / down, the
wheel or pointing choose, left / right page. Cancel, Automap, F2, F1 or a right click go back.

- **Who is listed:** every kind LOADMON loaded for a fight, from the moment it starts (`BestiaryLog`; `EncounterState.LoadedFrom` keeps the
  number, disk and picture of each icon slot). Not the mirror image of a duel. A number is the same monster on every disk, so it is listed once;
  two numbers may share a name (the ORC LEADERs).
- **Figures:** read from the player's own MONnCHA and MONnITM records each time the page opens; none are in the project. Armour class, THAC0,
  move and damage count the gear the record has ready (`StatRecalc`, as at a fight's start). Hit points are the record's, before a
  DIFFICULTY setting changes them. Experience is the record's share, without what its magic items add. The picture is the fight icon in the chosen art.
- **Not shown:** special attacks and defences (the MONnSPC effects).
- **Kept** in the save's `qol.bestiary` section, `{"met": [{"id": 4, "disk": 2, "picture": 4}, ...]}`, in the order met; not written while empty.
  An older save has none and starts empty: fights before it are not known.

## Checked

- Bestiary (s252), Client on Xvfb: a fight with orcs, an ettin, kobold leaders and a troll (`fight_save.py`), then the page by keyboard, mouse and
  virtual pad, in DOS and Amiga art; empty before the fight and from a save without the section, filled again after a save and restart. All 116 monsters'
  lines fit (`BestiaryScreenTests`).

- Quests (s236), Client on Xvfb: the clerk's visit (`--area 8 --at 4,5,E`, Up) told of the first three; the page by keyboard, virtual pad and mouse.

- The entry from the PDF (s235), Client on Xvfb. PoR's 1988 PDF: the offer, the page and its three sizes, the list, SIZE, BACK and
  the way back by keyboard, mouse and virtual pad; the picker by each of the three; a file that is no PDF and Curse's journal
  each gave their message; JOURNAL PAGES OFF gave the plain list; window scales 1, 3 and 5. Curse's 1989 PDF at scale 4: entries
  over one and two pieces and a tale, from a save with a journal. The Linux and Windows (Wine) release builds opened entry 11.
- Client on Xvfb (DOS art): a live entry: `--area 2 --at 1,8,E` (block 2, event 23) and Look printed the area's
  ENTRY 11 text; F2 showed `11`, area 2, 1,8 E, day 1 00:10. Closed by pad B, opened by the right stick down, closed
  by a right click, opened by the controls screen's OPEN JOURNAL row (mouse).
- Block 0's proclamation print sequence (its PRINTCLR, a SAVE of the numeral into the string variable, PRINT
  `PROCLAMATION`, PRINT the variable, copied byte for byte from ECL3 block 0 into a test save's vector 0 in the manner
  of `por_test_saves.py`), the same save in DOSBox-X (`START STING`, Load) and the Client: the text window equal pixel
  for pixel, with the real line (the numeral `CXXVI AND CX.` wrapped to the next line) and with the word alone on its
  line (`PROCLAMATIONCI.`). The Client's journal then held `PR CXXVI` and `PR CX`, or `PR CI`.
