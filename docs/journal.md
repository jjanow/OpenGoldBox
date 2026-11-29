# The in-game journal (QoL option JOURNAL)

The Gold Box games send the player to a printed Adventurer's Journal: a text says to read an entry, and the entry's
text is on paper. The game files hold no journal text, only the numbers the area texts print. The option JOURNAL
keeps a list of those numbers, with where and when the party saw them, so the player can look them up in their own
printed journal (decided s75: numbers only, no page table).

No original game keeps such a list; it is ours. Gold Box Companion shows journal entries over the game window (by
number, from the manual PDFs), which is a different thing. Option off (the default) = the original: nothing is
recorded and the journal key does nothing.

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
- Matching ignores case (the Amiga texts may differ in case `[?]`, not checked).

Kinds and numbers seen in PoR v1.3 (`JournalTests.The_por_scripts_name_these_entries`, a walk of every block's PRINT
texts in block order, following a GOSUB into a run of texts):

- Entries named in the texts themselves: 3, 7, 8, 10, 11, 14, 19, 21, 23, 25, 26, 27, 29, 30, 31, 33, 35, 37, 38, 40,
  41, 43, 46, 47, 48, 49, 50, 51, 53, 55, 56, 57.
- Entries whose number a caller prints after block 13's shared text (a GOSUB to 0x1C14): 16, 20, 28, 42.
- Proclamations in a text of their own: LIX, LXIV, LXXVIII, CIX. The others (block 0, 0x13C4 on) and the tavern tales
  come from variables and are found only in play.
- The printed journal's other entries are not named by any v1.3 text `[?]` (not checked against the printed journal).

Not covered: PoD and DQK's JOURNAL opcode 0x1F, which prints a numbered line of the program's own
(survey-pod.md, survey-dqk.md). When those games are added, that opcode's handler records the entry directly.

## What is kept

Each item once, the first time it is seen (a later text naming it again adds nothing), in that order. With it:

- where: the area script (ECL block), the map, the square (the overland's x, y in location types 2–4, as the
  position line shows them) and the facing;
- when: the game clock's cells (years, months, days, hours, minutes, `GameClock`). The screen shows the day from 1
  (30-day months, 12-month years) and HH:MM.

## Save section

The engine save's `qol.journal` section (docs/module-format.md §15, `QolSaveSections`):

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
empty, so a game with the option never on saves exactly as before. Turning the option off keeps the list (it is still
saved). A Load takes the save's list (empty for a save without the section); a new game and an area jump start empty
(`QolSaveSections.Reset`, added for this: every section gets null). Exporting to the DOS game's own files drops it.

## Screen and keys

`JournalScreen`: number (entries as digits, `TALE n`, `PR` and the numeral), area, square and facing, day and time;
16 rows a page. Up / down scroll, left / right page; the mouse pages with the MORE line; Cancel, the journal key,
Controls or a right click go back.

- Keyboard F2, pad right stick down (`GameAction.Journal`). The command line reads neither: F1 is Controls, the right
  stick's directions are the fight's diagonals, J is the hall's J. Rebindable on the controls screen.
- Mouse: the controls screen's OPEN JOURNAL row.
- Pad: also the JOURNAL entry of the quick menu (hold Back, `qol-plan.md` Lane I "Quick menu"), where F2 would open it.
- Only on the command line (3D view or overland) with no question pending, and only with the option on.
