# The Dark Queen of Krynn's import of a Death Knights character (DOS v1.1)

Addresses are file offsets of DQK.EXE. Port: `src/GoldBox.Core/Game/DqkDkkImport.cs`; oracle `tools/scripts/dqk_dkk_import_oracle.py` (the
four readers run as they are; fixture `dqk/program-v1.1/dkk-import.json`: Death Knights' shipped party and 60 made-up members); tests
`DqkDkkImportTests`; not compared: the bytes before an item's type, and the program's cut of hit points beyond "never above ours"); manager step `dqkDkkImport` (character-format.md, Transfer).

## 1. Order

The caller 0x33CE2 reads the record (`.GAM`, 0x33E37 with 0x33EC5), then the caster part (`.WIZ`, 0x35181), the effects (`.EFF`, 0x34858) and
the items (`.JNK`, 0x3497B). Then it takes readied, uncursed items of type 0x3A off and on again (0x5E515). After it,
by where the character came from:

- one character (0x352F8): the statistics 0x0A7C2 and the class values 0x624E1;
- a whole Death Knights save (0x35D2F): NPCs (record byte 0x9B, bit 7) are thrown away; for the others 0x0A7C2, then 0x365F1 adds them to the party.

Ported in `DqkCharacterLoad` (`Load` for one, `LoadParty` for a save) and, for the manager, `DqkDkkImport.Recalculations` (it needs Dark Queen's folder; without it
the copied values stay). A whole save gets the class values too, which the program leaves out (original-bugs.md). Tests `DqkTransferTests`.

## 2. Record

The new record starts as zeroes; the copies are the table `DqkDkkImport.Moves`. What isn't a plain copy:

- Name: up to 15 characters, as a C string.
- Race, class, gender and alignment become words. Class 7 (knight) becomes 1.
- The two lists of eight levels: Dark Queen's knight stands second, where Death Knights had the unused druid, and is taken from the last place.
- Fight icon (byte 0xC4, 0x3A4C1): by gender, race and class; clerics and mages have another one when not good (alignment not a multiple of 3). The kender and the
  dwarves have their own rows. `DqkDkkImport.FightIcon`.
- Hit points: the four bytes (rolled, maximum, current, before a drain) are cut to the most the class and level can have (0x600FB). **Not in our
  import**: we cap no hit points.
- Experience is one plain copy. A multi-class character loses none here; the loss is in training (ALL-B3).

Caster part: memorised spells through the spell map; each known spell sets the bit of its new number; the four slot lists of eight
levels. Without a `.WIZ` the spells stay empty.

## 3. The three maps

Item name words (0x34D51), effects (0x34E27), spells (0x35003); the numbers stand in `DqkDkkImport`. Anything not listed stays as it is. Each of Death
Knights' named spells gets the number of the same spell in Dark Queen (the two name lists compared by hand), so none that a character can learn
is lost in the transfer (DQK-B4). The eight numbers that go past the 128 known-spell bits (61, 62, 64, 65, 95, 96, 97, 99) are nameless item spells (class 4),
as is 36, which shares its new number with Heal: as known spells their bits would be overwritten by the slot lists, in the program too.
An effect mapped to
0 stays in the list with that number.

## 4. Items

- The same 17 bytes in another order.
- Scrolls (types 0x27, 0x28, 0x49): all three effect bytes through the spell map, bit 7 kept. Others: the second effect byte is an effect
  when the third is 0x80, else a spell (bit 7 kept).
- Type 0x34 becomes 0x33 with the third effect byte 0. Type 0x36 stays behind; the program drops only the first one (original-bugs.md).
- **Protection from Dragon Breath** (type 0x26, DQK-B2): the import doesn't explain a scroll that works as armour. The type's row in the item
  type table is the same in both games but for the class mask, and gives no armour (byte 6 has no bit 7, so 0x09E4E never looks at the item's plus). The
  name words come out as Dark Queen's own scroll has them. What differs from that scroll: plus 5 where it has 0, save bonus 0 where it has 1,
  weight 1 where it has 25, and spell 135 where it has 95. Using an item turns 95 into 135 itself (0x5ED25), so both cast the same, and the weight only counts as weight. No cause in the program;
  nothing is changed. s236, tried in the original: neither form moves the AC, readied or used (community-issues.md DQK-B2).
- Every other type number stays, though Dark Queen's type table has a row more at 54 and again at 73. The rows that mean something else there
  are 54-57 and 73 up; no item of Death Knights' templates, monsters or item lists has one of these types.
- The program takes no items at all from a file of more than 16 (1,009 bytes or more: it shows an error; read, not run). Ours takes them.

## 5. Not settled, no rule of play

Whether an NPC can come in alone (0x352F8 doesn't test it); what makes
DQK-B2's scroll armour, and its cut-off name.
