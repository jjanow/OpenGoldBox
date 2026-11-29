# s69 lane M: Amiga FS-UAE screen checks (items, Drop, cure)

Scope: the s68 lane M leftovers (PLAN Next, [release] "s68 M leftovers"): the scribe warning under Amiga art (which
needed the Amiga's 65-byte item record decoded), the fight's Drop coin label under Amiga art, the camp's row 24 under
the delays after a camp question under Amiga art. Game texts are described here, never quoted.

## Set-up and method

- **FS-UAE** 3.2.35 (A500, Kickstart 1.3) on Xvfb :181 through phantasie-remaster's `fsuae_run.sh` /
  `fsuae_drive.py`, two boots (`run1`, `run2`), sound to the `agents_mute` null sink (`PULSE_SINK`), extra
  lines `floppy_drive_1` (disk B), `zoom = 640x400`, `keyboard_key_insert = action_key_alt_left`. Disk A copy with
  the code-wheel patch (hunk 25 +0x47AE, file 0x40076 `6626` → `4e71`).
- **Exact frames:** FS-UAE's own screenshot (F12+S), the "full" image sampled at (70 + 2x, 38 + 2y) (s68's cut at
  (35, 19) halved). Sequences: x11grab of the window at its absolute position (`xwininfo`, 3 host px per Amiga px);
  its row mapping is not exact, so recordings were used for "what is drawn" only, never for pixel counts.
- **Client:** `client_xvfb.sh` on :182, `--art amiga --amiga <disk A program, intro, fonts + disk B .dax>`, DOS save
  C written by `por_test_saves.py C=money-shop-fight --scroll C:5=15,9* --name C:5=MELCAR` (Darkstar renamed to the
  Amiga's magic-user's name so the name-dependent columns line up).
- **Amiga test saves:** `por_amiga_test_saves.py diskA.adf F=code:F --scroll F:6=15,9*` (the shop) and
  `H=code:money-shop-fight --scroll H:6=15,9*` (loot with every coin kind, the shop, then save D's goblin fight).
  The scroll: a magic-user scroll with Magic Missile and Burning Hands, the latter flagged for scribing.
- Timing not judged (host load).

## Results

| Item | Outcome |
|---|---|
| Amiga 65-byte item record | **decoded** from the program (load, save, Sell's scribe test, generator, spell code); spec |
| Sell's scribe warning (shop) under Amiga art | **fixed**: the warning in pen 24 (red), the Client drew yellow; rows 21–23 **0 px** after |
| The fight's Drop of a flagged scroll | **fixed**: laid out as 0x21DAA (name in its colour, warning from name length + 2, pen 24); 0 px after |
| The fight's item Drop (gone-forever text) | **fixed**: printed in the box in pen 24 (print's wrap and glyph passes); prefix 0 px |
| The fight's View → Drop amount question | **fixed**: the Amiga's input requester; rows 22–24 0 px (question up, one digit typed) |
| The fight's coin pick page | **fixed**: kept the View page's portrait and hit points (both were dropped) |
| Camp Magic → Scribe (lists, marked spell, pending page, question) | **seen**, 0 px but row 24's pressed gadget (decided s39) |
| Camp: a combat-only spell's lose-it question, then the no-spells message | **seen**: row 24 blank under the message on both |
| The Items page with the scroll (View → Items) | **seen**: the Amiga composes the scroll's name (record name empty) |

### 1. The Amiga item record (65 bytes)

Read from `program`: the character loader (hunk 16 +0x8DC–0x9A0) allocates and freads 0x41-byte records until the
file's end and clears each `next` (+0x2A); the save (+0x6DE–0x748) fwrites each record of the list at character
+0xCA. The field offsets: Sell's scribe test compares +0x3E, +0x3F, +0x40 with 0x7F (hunk 10 +0x55B2; DOS 0x3C–0x3E),
the spell code writes +0x3F := 23 and +0x40 := 137 (hunk 7 +0x942; DOS OVR 0xF515 writes 0x3D / 0x3E), the generator
(hunk 19 +0x3D0C) clears 0x41 bytes and the three props at +0x3E and writes word weights at +0x38, charges are
`subq.b #1, $3E`, counts `$3A`, values `move.w $3C`. Disk A's 17 records agree: types and word ids equal DOS's for the
same items, weights and values equal DOS's (big-endian), the pad bytes +0x37 and +0x3B are 0, the 60-dart stack
holds 60 at +0x3A. So the Amiga keeps DOS's fields in order with word alignment: everything from the weight on sits
one (weight, count) or two (value, props) bytes later. The camp's lists and Scribe use the same bytes (hunk 22
+0x2102, hunk 1 +0x4126). Spec: item-format.md "Amiga item record"; the character's item count is +0xC9 (DOS 0xC7),
its item list +0xCA, effects +0x80. Pads and the name cache's role `[?]` (the Amiga naming routine not read; FS-UAE
showed it composes the name from the words with the cache empty).

### 2. The scribe warning

- **Shop's Sell** (save F / H, Melcar's flagged scroll, View → Items → the scroll → Sell): the Amiga draws the name
  in green at (1, 21), the warning from column name length + 2 in **red**, wrapping its last word onto row 22, the
  lose-it question on row 24. The Client drew the warning in yellow: the Amiga's Items page passes its box print pen
  24 at every site (Sell's warning and offer, Id's three texts, Drop's gone-forever text; DOS colour 14). Fixed:
  `PorAmigaText.ItemBoxPen` read at import (importer 0.7.44; the six `pea.l #24` sites must agree),
  `AmigaView.ItemBoxPen`, used by `CharacterView.BoxText`. After the fix rows 21–23 are **0 px**; row 24 differs only
  by the pressed-gadget box on the lit answer (decided s39).
- **The fight's Drop of the same scroll** (FS-UAE: Melcar's turn in the goblin fight, View → Items → the scroll →
  Drop): the Amiga shows exactly the shop's warning (the same hunk-10 routine; DOS 0x21DAA is the routine the
  fight's Items page runs too). The Client's fight path had a `[?]` stand-in (the name and warning as one yellow
  string from column 1). Fixed: `CombatChooser.ConfirmLoseScroll` draws the box as 0x21DAA does (name in its colour,
  the warning printed from name length + 2, colour 14 / pen 24) through a `TextWindow` on the page
  (`CombatPage.Box`). 0 px in rows 21–23 after the fix.
- **The fight's item Drop** (Goldleaf's unreadied broad sword on the Amiga; the Client's darts): the gone-forever
  text in red on both after the pen fix; the Client printed it as one whole string (`WrapWarning`, its break rule
  `[?]`), so one pass-2 pixel differed. Now printed in the box as 0x223A9 / the camp's page do (START 0x77F8's wrap):
  the common prefix 0 px. `WrapWarning` and `CombatPage.Warning` are gone.
- **Camp Magic → Scribe** (run1, save F): the camp's entry clears the scribing flags (0x17A45; the Amiga's Scribe,
  hunk 1 +0x4004, is DOS's step for step), so the flagged scroll from the save lists as plain: the scroll list, the
  marked spell, the pending page and the keep question are **0 px** against the Client but rows 0–1 (the Amiga
  pointer) and row 24's pressed gadget.

### 3. The fight's Drop coin label

The Amiga asks the fight's Drop amount in its input requester (box at line 184 over row 23's braid, the prompt in
pen 26 with Take's lower-case coin label, the number gadget); the Client drew DOS's green row-24 question under the
Amiga pages on the fight screen (the camp's and explore screens already had the requester). Fixed in
`CombatScreen` (the amount `TextRequest` under the Amiga art → `AmigaGadget.Requester`). Rows 22–24 **0 px** with
electrum's question up and with a digit typed. Found on the way: the Client's coin pick page (`ChooseCoins`) dropped
the Amiga View page's portrait and hit points (the Amiga keeps the page as it is): fixed.

### 4. The camp's row 24 under the delays after a camp question

s68 saw the temple side (`money-temple`: the cure's message after the pay question) and fixed the row; it left the
camp side (the same `ExploreScreen.DrawOverPage` rule after a camp question) read, not seen. This is that camp side.
Run1, Melcar (Sleep memorised), camp Magic → Cast → Sleep → the lose-it question → Yes: the no-spells message (name
and text in the text box) over the stale list, **row 24 blank** while it shows (recording), as s68's
`ExploreScreen.DrawOverPage` draws it; the Client's frames (`--art amiga`) the same, row 24 blank. Seen.

## Fixes (commits on this lane)

- `PorAmigaText.ItemBoxPen` (importer 0.7.44), `AmigaView.ItemBoxPen`: the Items page's box texts in pen 24 under the
  Amiga pages (`CharacterView.BoxText`, the fight page's box).
- `CombatChooser.ConfirmLoseScroll` / `ConfirmDrop`: the box drawn as 0x21DAA / 0x223A9 (`CombatPage.Box`, drawn by
  `PageChrome` as text-window runs); the `[?]` stand-ins (`Warning`, `WrapWarning`) removed. This changes the DOS
  fight page too (the routine is the camp's; DOSBox-X s42 saw it from the shop's Sell): not seen in a DOSBox-X fight.
- `CombatScreen`: the amount input in the Amiga requester under the Amiga art (the Client's pad / mouse number buttons
  still drawn under it).
- `CombatChooser.ChooseCoins`: the coin pick keeps the page's portrait and Amiga texts.
- Tools: `por_amiga_test_saves.py --scroll L:N=SPELLS` (the 65-byte record, the member's files copied to
  `CHRDAT<L><N>`, item count +0xC9), `por_test_saves.py --scroll SLOT:N=SPELLS` / `--name SLOT:N=NAME` (DOS) and the
  codes `money-fight`, `money-shop-fight`.

No original bug found; `original-bugs.md` unchanged.

## Tests

- `AmigaItemBoxPenTests`: Sell's scribe warning in colour 14 on DOS and pen 24 under the Amiga pages; the pen read
  from the Amiga program (real data).
- `AmigaFightAmountTests` (real data, both games): the fight's Drop amount drawn as the requester under the Amiga
  pages; the coin pick keeps the portrait and the hit points.
- `CombatScreenUnitTests.The_fights_scroll_warning_is_the_name_then_the_warning_from_name_length_plus_two`,
  `The_drop_warning_is_printed_in_the_two_row_box` (replaces the `WrapWarning` test).
- Suites (GOLDBOX_POR_DIR and GOLDBOX_POR_AMIGA_DIR set; the scratch game copy held this lane's test saves): Core
  1339 passed, 3 skipped (1342); Client 637 passed (637), the Client suite again after the last change (637).

## Questions for the user

None.

## What remains

- The fight's scroll warning and Drop box on DOS not seen in a DOSBox-X fight (the camp's / shop's are, s42).
- Left Alt on the 3D command line and the end game's two pass-2 pixels (s68 leftovers, not in this lane's brief).
- The Amiga item record's pad bytes and name cache `[?]` (the Amiga naming routine not read).
- The fight page draws its box texts at once; DOS's START 0x77F8 types them (the camp's page types them). Older than
  this lane.

## Ledger evidence

- Amiga item record: hunk 16 +0x8DC–0x9A0 (load), +0x6DE–0x748 (save), hunk 10 +0x5580 / +0x55B2 (Sell's let-go
  check), hunk 19 +0x3D0C (generator), hunk 7 +0x942 (spell item), hunk 22 +0x2102 / +0x21F8 (camp scroll lists),
  hunk 1 +0x4004 (Scribe); FS-UAE s69.
- Items page box pen: hunk 10 +0x5602, +0x5A6C, +0x620C, +0x638E, +0x6436, +0x647E → hunk 25 +0x10EC; FS-UAE s69.
- The fight's amount requester: hunk 10 +0x676A (Drop) → hunk 25 +0xEC6 / +0x1092; FS-UAE s69.
