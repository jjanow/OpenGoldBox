# s73 lane D: two Up keys on a spell list

Scope: the s72 `[?]` (`s72-lane-D.md` "What remains"): a key list with two Up presses 0.4 s apart on the fight's
spell list moved DOSBox-X's highlight once and the Client's twice (DOSBox-X cast Cure Light Wounds, the Client Bless);
the open question was whether the program drops a key pressed during the list's redraw, or the tool's timing.

## Read

0x2D669 (`439c:0d9a`, retrore on `por13`) loops on the menu routine 0x2CC8C (`439c:03bd`) with keypad flag 1. 0x2CC8C
polls KeyPressed and reads the key with ReadKey; a 0 byte reads the second byte and sets the extended flag (with the
keypad flag set, the keypad digits are mapped through the table at DS:285B to their extended codes and flagged the same
way). Nothing flushes the BIOS buffer between passes, and the redraw at the top of each pass (0x2D669's unlit / lit row,
the menu line) does not read keys: a key pressed during it waits in the buffer for the next poll. Back in 0x2D669 an
extended key acts only for G / O (Home / End: 0x0cc5 up / down inside the window, wrapping) and I / Q (PgUp / PgDn
while Prev / Next show); every other extended key, the arrows H / P among them, loops to the next pass: the row is
drawn again unlit and lit, nothing moves. So no key is lost, and Up / Down never move the program's highlight
(camp.md "Down on a spell list", s42).

## Seen

Set-up as s72's cure fight: a v1.3 copy (`por_dosbox_game.py`), `fight_save.py … 1C0B0004000400042400 --hp 200
--monpatch 4:0x32=40,0xB1=40,0x11B=40` (save A + 4 orcs at 40 HP), the DOSBox-X copy with the Randomize at GAME.OVR
0xEBD5 NOPed (3000 cycles, Xvfb :251), the Client `--art dos --sound off --seed 0` on the same save (:252). Every
member Done → Quit until Brother Sean, then Cast. His list: the level heading, Bless, Cure Light Wounds, Cure Light
Wounds; the entry rule lights the last row on both sides.

| Keys on the list | DOSBox-X | Client |
|---|---|---|
| Up, 1.5 s, Up | stays on row 3 (each Up: the row unlit ~17 ms, then lit again) | row 2, then row 1 (Bless) |
| Up, 0.4 s, Up (from row 3, in the grab) | stays on row 3 | row 2, then row 1 |
| Home (from row 3) | row 2 | row 2 |
| Home, 0.4 s, Home (from row 2) | two moves (row 1, then past the heading to row 3) | the same two moves |
| Down, then End (after the Ups) | from row 3: Down nothing, End wraps to row 1 | from row 1: Down row 2, End row 3 |

A frame grab of the same key list on both sides (Home, 0.4 s, Home, 1 s, Up, 0.4 s, Up, 1 s, Down, 1 s, End;
`fight_frames.py grab` / `compare`): DOSBox-X 13 frames, the Client 7, every Client frame equal to a DOSBox-X frame
(100 %). DOSBox-X's extra frames are the arrows' one-pass redraws (row 8, the lit row drawn unlit for one grab).

## Finding

No key-timing effect: keys 0.4 s apart are all taken on both sides (Home twice moves twice in DOSBox-X). The s72
difference is the known deliberate one: the program ignores Up / Down on the spell list, the Client moves the row with
them as Home / End (s30, kept in s42 as a Client addition like the View / Items arrows, user s40). In s72's run
DOSBox-X never moved (it cast from the last row, Cure Light Wounds) and the Client moved twice (Bless); because the list
holds two rows of the same spell, the cast looked like one move. No change; `[?]` settled.

## Tests

No code change. Suites with `GOLDBOX_POR_DIR` and `GOLDBOX_POR_AMIGA_DIR` set: Core 1345 passed + 3 skipped (the SotSB ones), Client 660 passed.

## Questions for the user

None.

## Ledger evidence

- 0x2D669 → seen (s73: Up / Down fall through to a redraw at 0.4 s and 1.5 s gaps; Home twice 0.4 s apart moves twice;
  every Client frame equal).
