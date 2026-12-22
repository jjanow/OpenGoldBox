# Death Knights of Krynn: Champions' characters, the roster and the import (DOS v1.10)

Read from `GAME.OVR` unit `tpov_005a` (s231), run by the program itself for `tests/fixtures-private/dkk/program-v1.10/cok_import.json`
(`tools/scripts/dkk_import_oracle.py`, 240 made-up records) and compared with the files the real game made of Champions' shipped
party (`tests/fixtures-private/dkk/dosbox-v1.10/import`). C#: `DkkCokImport`, `DkkCokLoad`, `DkkChampions`,
`PartyMenuFlow.DkkChampions.cs`, `DkkCharacterCodec`, `DkkCharacterFiles`. Tests: `DkkCokImportTests`, `DkkAddFlowTests`.

DS:C468 says whose files are read: 0 Champions', 1 the game's own. "load from where?" (DS:3337: Death, Champions, Exit) sets it.

## 1. The load of one character, `:10d7`

Both sources end the same way; only the first half differs.

- **Own** (1): the 216-byte record, the four list pointers cleared, `.wiz` read as the caster part when the file is there (pointer 0xC2,
  else nil), items `.jnk`, effects `.eff`. All items are kept.
- **Champions** (0): the 409-byte record is converted.
  - Ten copies (CoK offset, ours, bytes): 000-00-1E, 058-1E-0B, 0CF-29-08, 0DA-31-0C, 0F3-3F-27, 11A-6B-02, 130-6D-03,
    135-70-0C, 142-7C-46, 188-C7-11 (hex). Offset 0x3E, the NPC byte, lies between two of them and stays 0 (section 3).
  - A caster part is made unless the class (0x21) is 2 (fighter), 6 (thief) or 0x0E (fighter / thief): memorised 01E-00-3A, known
    063-4A-6B, and the four slot lists 11C-BC, 121-C4, 126-CC, 12B-D4 of five levels each. Spell ids are copied as they are, also
    where Death Knights gave an id another meaning.
  - The age: races 0 and 1 at most 1,200, 2 at most 200, 3 and 4 at most 300, kender (5) above 199 become 70, humans (6) at most 50.
  - Items `.stf`: all but the types 42, 47, 58, 60, 63, 69 and 72 (the set CS:10B7 on item byte 0x2E). Effects `.sfx`: all.
  - Money: steel, gems and jewelry only.
- **Then for both**: the statistics `tpov_00cf:0e46`, the strength `tpov_00c5:16d8(0)`, the class values `tpov_00e5:050b`, in this order.

On Champions' shipped party the three recalculations change the knight's five saves (0x2A-0x2E), the kender's thief skills
(0x32-0x39) and known spell 8 of the two mages (caster byte 0x51); every other byte is the copy's. The rest of the difference
between our files and the program's is heap pointers: record 0x3A-3D, 0x7D-8C, 0xAD-B0, 0xB9-C0, 0xC2-C5, items 0x2A-2D, effects 5-8.

## 2. The load of a Champions save, `:1ef0` with 0

Of `SAVGAMx.DAT` (folder DS:99A4) only three things are used: file bytes 0x267 and 0x268, Champions' bank balance (its cell $4C33), which
go to the byte cells $4C33 and $4C34 and so into the vault's steel (`:2e1d`: with no vault file, the word x 100); the member count; the stems. Each
member whose `.sav` is there is converted and joined (`:1d90`). No position, cell or script is taken: the game is a new one with
this party.

The Client looks for slot x in the player's own Champions saves (the original files are rebuilt from the engine save, hit points above
255 put back), then in the imported Champions modules' saves, then in Champions' game folder (`DkkChampions.Save`).

## 3. NPCs (an original bug, fixed)

The load leaves a member out when byte 0x3E of the converted record is above 0x7F. No copy fills that byte, so the test never holds and
Champions' NPCs come along as player characters. We test Champions' own NPC byte 0xE7 (`DkkCokImport.LoadDrops`). The list of Add does it
right: its tables (DS:0578 on) give 0xE7 for `*.who` and 0x3E for `*.pc`.

## 4. The roster: Add, Remove

- **The list** `:0342` / `:0000`: files `*.pc` of 0xD8 bytes or `*.who` of 0x199 in the source's folder, without NPCs and without names
  already in the party (15 letters, padded).
- **Add** `tpov_0061:343c` is Pools of Darkness', not Champions': a pick is refused when a member has its name and its id byte (0x61), when
  six player characters are in (an NPC: when $7F3E is 8), and as a fourth ranger, with "too many rangers in your party". The paladin
  and evil refusals are gone. The list ends at six player characters or $7F3E 8.
- **Remove** writes `NAME.PC` and `.WIZ` / `.JNK` / `.EFF` when there is something in them (`:0abc`, the member writer of the save with an
  empty stem), then takes the member out; an NPC goes to Drop.
- Ours: Add also lists the members of the Champions saves (as Pools of Darkness' Add does with Silver Blades') and the character manager's
  Death Knights and Champions characters.
