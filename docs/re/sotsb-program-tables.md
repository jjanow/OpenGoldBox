# Secret of the Silver Blades (DOS v1.3): program tables and texts

The SotSB counterpart of `cotab-program-tables.md` (s154). START.EXE is EXEPACK-packed Turbo Pascal (79,824-byte image),
data segment DGROUP 0x0DE2 (DS:xxxx = image 0xDE20 + xxxx); GAME.OVR is a `TPOV` overlay of 278,528 bytes (survey-sotsb.md
§7). Every table below is found through the code that reads it (`src/GoldBox.Data/Sotsb/SotsbProgram.cs`); every text
through a code reference (`tools/scripts/sotsb_text_catalog.py`). Import: `SotsbProgramImport.Run` writes
`text/en.json` and the rules files under the `sotsb-1.3` profile (`PorRulesProfiles.Sotsb13`). Tests:
`SotsbProgramImportTests`. Addresses: GAME.OVR file offsets as "OVR 0x…", overlay units as `tpov_NNNN:off` (Ghidra
project `~/snap/ghidra/common/sotsb13`).

## 1. Text catalogue

`SotsbTextCatalog` holds Curse's keys at SotSB's offsets (Curse's are PoR's plus Curse's own). Built by
`sotsb_text_catalog.py --cotab DIR --sotsb DIR` from `CotabTextCatalog.cs`:

- Overlay keys: Curse's Pascal string (length byte included) is searched in SotSB's GAME.OVR; a copy counts only when
  code in its overlay unit references it (`mov di,imm / push cs / push di`, imm = the copy's offset in the unit; unit
  map from the Ghidra export). One referenced copy: "content" (330); several: "context", the copy with Curse's
  neighbouring string in the pool (27), else the first (21; all copies have the same bytes). **378 of Curse's 544
  overlay keys.**
- START.EXE tables, each found through its reader `mov dx,size / mul dx / mov di,ax / add di,imm / push ds / push di`
  and taken when at least half its entries hold one of Curse's entries:

  | Keys | Table | Notes |
  |---|---|---|
  | `PartyMsg.MenuEntry0–11`, `PartyMsg.SotsbMenuEntryInput` | DS:06C0 + 42·i, 13 entries | one entry more than Curse (entry 11, the mouse / joystick set-up: SotSB's own key); entries keyed by Curse's text, one differs in case only |
  | `PartyMsg.Race0–7` | DS:0D71 + 9·code (string[8]) | **another order than Curse's**: the reader (OVR 0x272D4) indexes it with record +0x6B (Curse +0x74). Code 1 = Elf (Curse 1 = Dwarf); code 0 is a word of SotSB's own |
  | `PartyMsg.Class0–17` | DS:0B8B + 27·code | Curse's order; entry 17 reworded |
  | `PartyMsg.Gender0–1`, `Alignment0–8`, `Status0–9`, `Coin0–6` | DS:0E52 + 7·g, DS:0DB9 + 17·a, DS:0EAD + 13·s, DS:0E60 + 11·k | status entry 7 reworded |
  | `Msg.TempleName0–9` | DS:0123 + 41·k, k = 1..10 | |
  | `PartyMsg.IconMenu1–5` | DS:08B9 + 41·state | |
  | `Msg.SotsbSpellOrdinal1–9`, `Msg.SotsbSpellLevelWord` | DS:09E1 + 4·level (string[3]), DS:09DA | SotSB's own: the spell lists' heading is the ordinal, then the word (OVR 0x2CB3B and two more). Curse's `Msg.SpellLevel1–9` (one string per level) have no SotSB string |
  | `PartyMsg.CouldntFind`, `…End`, `PartyMsg.TitleWords` | root:6690, root:669F, root:0064 | the one copy in the image |

  **95 image keys** (84 of Curse's, 11 of SotSB's own). With the item words (§3): `text/en.json` holds 473 catalogue
  strings + the words.
- Left out (179 of Curse's keys, `[?]`): no copy of Curse's bytes in SotSB's overlay, so other wording or no such text
  (166): `Msg` 43 (the temple's cure lines, the duel summary, the memorise / scribe lists, the character page labels,
  the Alter Pics menu, the identify offer), `EffectMsg` 49 (Curse's effect and monster-special lines), `CombatMsg` 21,
  `EffectLabel` 19 (the camp Display labels), `CotabIntro` 27 (Curse's credits), `PartyMsg` 4, `Hall` 2,
  `Duel.CopyName`; the spell level headings (9, above); the image's `StartWord`, `TitlePrompt`, `DebugWord`,
  `MenuHotkeys` (no copy of Curse's bytes; SotSB's root:0000 holds a 4-letter word and root:0005 a title line, but
  their readers are not read: `[?]`). Pairing these by routine needs a SotSB routine ledger (Curse had
  `cotab-routine-ledger.md`); left for the port of each screen.
- Dropped: strings with Curse's bytes found only in START.EXE's data (e.g. a label that is also an item word or a spell
  name) are not paired: they sit inside another table, not on a reader of their own.

## 2. Spell names and the spell table

- Spell table **DS:449D**, 16 bytes per id (`CotabProgram.SpellTableBase`: `mov cl,4 / shl di,cl / mov al,[di+imm] /
  cmp al,0 / jne`). The slot routine `tpov_0164:0000` loops ids 1..0x75: **117 ids**.
- Spell names **DS:348B + 35·id** (string[34]; Curse string[40] at 41·id): the reader `mov dx,35 / mul dx / mov di,ax /
  add di,imm` (five in GAME.OVR) whose array ends where spell 1's entry starts (DS:348B + 35·118 = DS:44AD = DS:449D +
  16): 117 names. Unused ids hold placeholder names in the program (kept as read).
- Against Curse (ids 1..100): 84 ids have the same name. Of those, the cast-class byte (field 0) differs in 45 and the AI
  priority in 28 (and a few other fields): the cast-class byte's codes are SotSB's own `[?]` (the slot routine reads 0
  for clerics and 1 / 3 for the ranger's spells). The bytes are kept; their meaning is for the spell port.

## 3. Other tables found

| Table | DS | Found by | Decoded |
|---|---|---|---|
| Item name words | **0F0D** + 21·w, w = 1..125 | the one `mov dx,21 / … / add di,imm / push ds / push di` reader; 125 = the run of string[20]s before other data (the declared bound is not read `[?]`) | `text/en.json` `Item.WordN` (empty words left out) |
| Random items | **0A28** | PoR's locator (`mov di,ax / shl di,1 / mov dl,[di+imm]`, two readers agree) | `rules/randomItems.json` with PoR's 19 entries: SotSB's count is not read `[?]` (the generator at OVR 0x35242 indexes from a local starting at 0x29); differs from Curse's |
| Experience | **5064**, 0xBB per class | Curse's locator (`mov dx,stride / mul dx / … / cmp word [di+imm],0`, OVR 0x222E4, 0x2231D): stride read from the code | `rules/experience.json`, classes 0..6, levels 2..18 |
| Race / class list | **4DFF**, race × 14 | readers `mov al,es:[di+6Bh] / cbw / mov dx,0Eh / mul dx / mov di,ax [/ add di,cx] / mov al,[di+imm]` (OVR 0x1E1B8, 0x1E23F, 0x1E330, 0x3CC16, 0x3CDF8) | **not decoded**: rows 1..6 are races (SotSB's codes: Elf, Half-Elf, Dwarf, Gnome, Halfling, Human); row 7 is not a race row (count 0x8A). `CreationDocument` is Curse-shaped (races 1..7 in Curse's codes) |

Experience rows: levels 0..18 as longints (76 bytes), then the slot gain tail (§4). The thief row runs to level 18,
the others end at level 15 with −1 after. Classes 0..6 only: the routines loop classes 0..6 (`tpov_0164:0366`,
`:07f9`), and row 7's place holds other bytes (the saving throws start at DS:5592, inside it). Against Curse: every
value Curse's table has (levels 2..12, not −1) agrees.

## 4. Level stats (`tpov_0164`)

The unit `tpov_0164` (OVR 0x3BE4B) is Curse's `tpov_00fe`: `:0366` the stats (THAC0 max over the classes, then
`:0000` slots, `:07f9` saves, `:0ac6` thief skills). Each offset is the agreed immediate of its readers:

| Table | DS | Index | Reader |
|---|---|---|---|
| THAC0 | **4C0C** | class × 19 + level (0..18) | `cbw / mov dx,13h / mul dx / mov di,ax / add di,cx / mov al,[di+imm]` (6 readers) |
| Saves | **5592** | class × 0x5A + level × 5 + save (levels 1..18) | `cbw / mov dx,5Ah / … / add di,bx / mov dl,[di+imm]` (4) |
| Thief base | **4CAD** | level × 8 + skill (1..8) | `mov al,[bp-x] / cbw / mov di,ax / mov cl,3 / shl di,cl / add di,dx / mov al,[di+imm]` |
| Thief race | **4D3D** | race × 8 + skill | the same with `mov al,es:[di+6Bh]` |
| Thief Dexterity | **4D48** | Dexterity × 5 + skill (1..5) | `mov al,es:[di+17h] / xor ah,ah / mov dx,5 / mul dx / … / mov al,[di+imm]` |
| Slot gains | **50A1, 52D2, 538D, 5448** | level × 7 + spell level (1..7) | `cbw / mov dx,7 / … / mov dl,[di+imm]`; classes 0, 3 (from level 9), 4 (from 8), 5 (from 2) |

- Shapes (the `sotsb-1.3` profile): 7 classes; THAC0 19 levels; saves 18 levels (stride 0x5A); thief levels 1..18 (level
  18's row is the race table's unused row 0, as Curse's level 12); **thief races 1..6** (race 7's row would be the Dexterity table's
  first cells). These come from the multipliers and the tables' extents, none from Curse.
- `:07f9` also reads DS:57AE (record +0x11E × 5 + save): class 6's save row read with the record's other level byte
  (the dual-class level) `[?]`.
- Against Curse: THAC0 (levels 0..12) and saves (1..12) of classes 0..6 and the Dexterity table agree cell for cell;
  two of the thief levels 1..12 differ. The thief race rows 1..5 hold Curse's rows of the same race (SotSB 1..5 =
  Curse 2, 4, 1, 3, 5 by the name tables): the codes differ, the values do not. **Row 6** (Human by SotSB's name
  table) holds Curse's row 6, the Half-Orc's adjustments, not Curse's Human row (all 0) `[?]`: an original bug or
  another meaning of code 6 in this table; to settle when the thief skills are ported (DOSBox-X: a human thief's
  skills on the character page).
- **Slot gains not decoded** `[?]`: as Curse's, the four tables are the tails of the experience rows of classes 0, 3, 4,
  5 (row + 76 = table + 15), but with 7 spell levels per level, and the routine reads up to the character's level, past
  the row's 111 tail bytes; `SlotGainTable` is Curse-shaped (5 spell levels, levels 2..12). `rules/levelStats.json` has
  no `slotGains`.
- DS:4C92 (7 bytes, class index) is the class bits the item check uses (`:0366`).

## 5. Not located, and what was tried

- Turn undead `[?]`: Curse's reader (`cbw / mov dx,10 / … / mov al,[di+imm]` with the row from a DS table) is not in
  SotSB; the three `× 10` readers (DS:4FAB) read another table (count + list rows per class `[?]`).
- AI steps `[?]`: PoR's / Curse's reader (`mov al,es:[di+15h] / … / shl di,1 / shl di,1 / add di,si`) is not in SotSB.
- Combat map `[?]`: Curse's locator reads fixed v1.3 offsets; not tried for SotSB (`DecodeCombatMap` is never called with
  the SotSB profile).
- The view, window frame, overland marker, camp menu and sound: not in this lane (CotabProgram's overland locator finds
  nothing in SotSB; the camp menu locator finds DS:03D7).

## Hand-off

- SotSB's race codes differ from Curse's (§1, §3): every race-indexed table (race names, the race / class list, the
  thief race table) is in SotSB's codes. Records and Create must use SotSB's numbering, not Curse's.
- Lane A's importer calls `SotsbProgramImport.Run(game, im)` (game: the folder's `DaxGameDirectory`) after the records.
