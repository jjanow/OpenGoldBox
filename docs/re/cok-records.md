# Champions of Krynn (DOS v1.2): the 409-byte record

Status: **read for the import** (records part of step 4 G4, s217). `CreatureLayout.Cok` and
`PorRecordFields.CokCreature` place every field below. `goldbox-import cok` (`CokImporter`) writes the monsters with
them. The round trip rebuilds every MON1–3CHA block, and `CokRecordTests` decodes the shipped party.

The fields were read with retrore on the `cok12` project (DGROUP 0x0BC6: DS:x is image offset 0xBC60 + x). Offsets
such as `tpov_NNNN:oooo` are the project's unit addresses. The survey is `survey-cok.md` sections 5 and 6, the $7C00
view is `cok-view.md`, and the VM handlers are `cok-ecl.md` section 4.1. Anything undecoded is `[?]`.

## 1. Evidence

- **The character sheet, `tpov_00a8:00a3`.** It prints the following:
  - status (0x188, through DS:1330), gender (0x109, DS:12D5), alignment (0x10A, DS:11C0), race (0x5A, DS:1140) and
    class (0x5B, DS:0F5A);
  - the deity 0x5D (DS:1259) when the cleric level 0xF9 > 0;
  - the robe 0x5E (DS:12B9) when the magic-user level 0xFE > 0;
  - the knight order 0x5C (the code's own strings at `tpov_00a8:0048` / `:0056` / `:0064`) when the knight level
    0x100 > 0;
  - the level loops 0xF9 + i and 0x101 + i, the experience dword 0x116, and the readied pointers 0x147 / 0x14F.
- **The money panel, `tpov_00a8:0667`.** Seven words 0xEB + 2i, named by DS:12E3's list: Silver, Copper, Bronze,
  Platinum, Steel, Gems, Jewelry.
- **The combat panel, `tpov_00a8:07bb`.** AC 0x18D, encumbrance word 0x17D, THAC0 0x18C, movement 0x198, and
  dice / sides / bonus 0x191 / 0x193 / 0x195.
- **The abilities, `tpov_00a8:0b50`.** Pairs 0x10–0x1B and exceptional strength 0x1C / 0x1D, as SotSB's.
- **The $7C00 view (`cok-view.md`).** Its reads name the following:
  - 0x13, 0x19, 0x1B, 0x5A–0x5C, 0x62, 0xD1, 0xD6, 0xDB–0xE2, 0xE7;
  - the words 0xEB–0xF3 (the first five coins), 0xF9–0x10A, 0x130 (word) and 0x132;
  - 0x17F (next), 0x188–0x18B, 0x197 and 0x198.

  Its writer puts k 0x20–0x59 on rec 0x1E–0x57, which is the memorised-spell span.
- **The handlers (`cok-ecl.md` section 4.1).** They name the following:
  - LOADMON's scale: 0x18A, 0x197, 0x62;
  - PARTYSTR: 0x18D, 0x18C, the magic-user levels 0xFE / 0x106, the cleric levels 0xF9 / 0x101;
  - PSURPRISE: the class 0x5B; ADDNPC: 0xE7; ROB: items 0x143;
  - ADDEP: the levels 0xF9, the experience 0x116, in play 0x189.
- **The shipped party, CHRDATA1–6.SAV (409 bytes each).** It decodes to the pre-made characters, listed in section 4.

## 2. The record layout

| Field | Offset | Pinned by |
|---|---|---|
| name (Pascal string[15]) | 0x00, 16 | sheet; CHRDATA names |
| abilities (base / current pairs), exceptional strength | 0x10–0x1D | `:0b50`; view 0x13, 0x19, 0x1B |
| memorised spells, one byte per slot | 0x1E, 58 | view writer k 0x20–0x59 → rec 0x1E–0x57 |
| 0x58 | 1 | `[?]` (0 in the shipped party) |
| base THAC0 (60 − x) | 0x59 | SotSB's place before race (SotSB 0x6A); `[?]` no reader seen |
| race | 0x5A | sheet (DS:1140); view 0x72; the human test `tpov_00f7:0eab` (race 6) |
| class | 0x5B | sheet (DS:0F5A); view 0x73; PSURPRISE |
| **knight order** (1 Crown, 2 Sword, 3 Rose; 0 none) | 0x5C | sheet when knight level > 0; view 0x61 |
| **deity** (DS:1259: 0 None, 1 Paladine, 2 Majere, 3 Kiri-Jolith, 4 Mishakal, 5 Sirrion, 6 Reorx, 7 Shinare) | 0x5D | sheet when cleric level > 0 |
| **robe** (DS:12B9: 1 White, 2 Red, 3 Black; 0 none) | 0x5E | sheet when magic-user level > 0 |
| 0x5F | 1 | `[?]` (0 in the shipped party; a moon or other Krynn byte is not ruled out) |
| age (word) | 0x60 | SotSB's place (0x6E); CHRDATA ages 22–350 |
| HP max | 0x62 | view 0x76; LOADMON's scale |
| known spells | 0x63, 0x6B | placed by the gap between HP max and the sweep level only (`[?]` how many ids) |
| sweep level | 0xCE | SotSB 0xE6 (−24), the survey's matching run |
| size, saves (5), base movement | 0xCF, 0xD0–0xD4, 0xD5 | SotSB's order; view 0x9B → 0xD1 |
| highest level, level at change | 0xD6, 0xD7 | view 0xA0 → 0xD6; f's compare with L reads 0xD7 (`cok-view.md`) |
| drain levels / HP | 0xD8, 0xD9 | SotSB's order |
| 0xDA | 1 | `[?]`: LOADMON's scale tests it (the undead type at PoD's 0x13A has the same place in the order) |
| thief skills | 0xDB, 8 | view 0xA5–0xAC |
| effect list pointer (stale) | 0xE3, 4 | SotSB's order |
| NPC, treasure share, reserved | 0xE7, 0xE8, 0xE9–0xEA | view 0xB8; ADDNPC |
| **money**: silver, copper, bronze, platinum, steel, gems, jewelry (words) | 0xEB + 2i | `:0667` with DS:12E3; view 0xBB–0xC3 reads the first five |
| levels: cleric, druid, fighter, paladin, ranger, magic-user, thief, **knight** | 0xF9, 8 | sheet loop; view 0xC9–0xD0; PARTYSTR, ADDEP |
| levels before a class change (same order) | 0x101, 8 | sheet loop; view 0xC9's f term (0x106) |
| gender, alignment | 0x109, 0x10A | sheet; view 0xD6, 0xD8 |
| base attacks / dice / sides / bonus (pairs), base AC | 0x10B–0x112, 0x113 | SotSB's order (−22) |
| strength-bonus flag | 0x114 | SotSB's order |
| 0x115 | 1 | `[?]` (SotSB's monster-id byte 0x12B has this place; the shipped party holds 112, 198, 21, 69, 188, 62) |
| experience (dword) | 0x116 | sheet; ADDEP |
| usability mask, rolled HP | 0x11A, 0x11B | SotSB's order |
| cleric slots (levels 1–5) | 0x11C, 5 | CHRDATA5/6 (4 first-level slots for a Mishakal / Majere cleric) |
| 0x121–0x12A | 10 | `[?]` (SotSB's druid slots sit here in the order) |
| magic-user slots (levels 1–5) | 0x12B, 5 | CHRDATA3, 5 and 6 (2 first-level slots for a level-2 mage) |
| monster XP base (word), XP per rolled HP | 0x130, 0x132 | view 0xF7 / 0xF9 (SotSB 0x14E / 0x150) |
| portrait head / body | 0x133, 0x134 | SotSB's order (−30) |
| icon head, body, order, size, six colours | 0x135–0x13E | SotSB's order |
| 0x13F–0x141 | 3 | `[?]` |
| item count, item list pointer, readied pointers | 0x142, 0x143, 0x147 (52) | sheet (0x147 / 0x14F); ROB |
| hands used, save bonus, encumbrance (word) | 0x17B, 0x17C, 0x17D | `:07bb` (0x17D) |
| next member pointer, combat pointer | 0x17F, 0x183 | the view's party walk; LOADCHAR, PARTYSTR, ADDEP |
| 0x187 | 1 | `[?]` |
| status, in play, hostile, autocombat | 0x188–0x18B | sheet (DS:1330); view 0x100, 0x10C; ADDEP 0x189; LOADMON 0x18A |
| THAC0, AC, rear AC (60 − x) | 0x18C, 0x18D, 0x18E | `:07bb`; PARTYSTR |
| current attacks / dice / sides / bonus (pairs) | 0x18F–0x196 | `:07bb` (0x191, 0x193, 0x195) |
| HP, movement | 0x197, 0x198 | view 0x119 / 0x11B; `:07bb` |

**Named:** every byte except these, which are raw only:
- the far pointers (0xE3, 0x143–0x17A, 0x17F, 0x183);
- `[?]`: 0x58, 0x5F, 0xDA, 0x115, 0x121–0x12A, 0x13F–0x141 and 0x187, 19 bytes in all (all 0 in the shipped party but 0x115).

The known-spell span (0x63–0xCD) is placed but its ids are not read.

**Not in the record:** a moon. No byte of the shipped party varies the way a moon phase would. The moons are
program state `[?]` (G3, the manual first).

## 3. Alignment with SotSB's 439-byte record

| CoK span | SotSB span | Shift | What |
|---|---|---|---|
| 0x00–0x1D | 0x00–0x1D | 0 | name, abilities |
| 0x1E–0x57 (58) | 0x1E–0x69 (76) | 0 | memorised spells (CoK has fewer slots) |
| 0x59–0x5B | 0x6A–0x6C | −17 | base THAC0, race, class |
| 0x5C–0x5F | — | | Krynn: order, deity, robe, 0x5F (SotSB has the cure-disease count at 0x6D) |
| 0x60–0xCD | 0x6E–0xE5 | −14 | age, HP max, known spells (CoK's list is shorter) |
| 0xCE–0x100 | 0xE6–0x117 | −24 | sweep level … thief skills, NPC, money (CoK: 7 coins, other kinds), levels (8 against 7) |
| 0x101–0x108 | 0x118–0x11E | −23 | old levels (8 against 7) |
| 0x109–0x120 | 0x11F–0x136 | −22 | gender … experience, mask, rolled HP, cleric slots |
| 0x12B–0x12F | 0x147–0x14B | −28 | magic-user slots |
| 0x130–0x198 | 0x14E–0x1B6 | −30 | XP fields, portraits, icons, items, derived and combat tail |

The survey's alignment (section 5) is partly wrong:
- "0x5D ↔ 0x6A (−13)" is a run that matches by chance. The base THAC0 is at −17 (0x59 ↔ 0x6A), and 0x5D is the deity.
- "0x12C ↔ 0x14B (−31)" falls inside the magic-user slots (−28).
- The −24 run and the −30 tail stand.

## 4. The shipped party (CHRDATA1–6.SAV)

| # | Name | Race | Class | Order / deity / robe | Levels (non-zero) | XP | HP | Age |
|---|---|---|---|---|---|---|---|---|
| 1 | SIR STRONGSWORD | 6 Human | 7 Knight | Crown / – / – | knight 1 | 2500 | 27 | 22 |
| 2 | ISTAN HORBIN | 2 Half-elf | 4 Ranger | – | ranger 2 | 2251 | 30 | 28 |
| 3 | `GARIN ` (stored with a trailing space) | 2 Half-elf | 13 F/M | – / – / Red | fighter 3, magic-user 2 | 5000 | 22 | 58 |
| 4 | MOLLY | 5 Kender | 14 F/T | – | fighter 2, thief 2 | 2001 | 22 | 34 |
| 5 | KAL | 1 Qualinesti | 11 C/M | – / Mishakal / White | cleric 2, magic-user 2 | 5000 | 21 | 350 |
| 6 | SIRRION | 1 Qualinesti | 9 C/F/M | – / Majere / White | cleric 2, fighter 3, magic-user 2 | 5000 | 20 | 350 |

- Steel: 2 pieces for characters 1–2 and 1 for characters 3–6; every other coin is 0.
- Status is 0 (okay) and current HP equals max HP for all six.
- Index 0 of the race list is Silvanesti Elf (the survey left it `[?]`).
