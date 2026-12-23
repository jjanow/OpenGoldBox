# Secret of the Silver Blades (DOS v1.3): program tables and texts

The SotSB counterpart of `cotab-program-tables.md` (s154). START.EXE is EXEPACK-packed Turbo Pascal (79,824-byte image),
data segment DGROUP 0x0DE2 (DS:xxxx = image 0xDE20 + xxxx); GAME.OVR is a `TPOV` overlay of 278,528 bytes (survey-sotsb.md
section 7). Every table below is found through the code that reads it (`src/GoldBox.Data/Sotsb/SotsbProgram.cs`); every text
through a code reference (`tools/scripts/sotsb_text_catalog.py`). Import: `SotsbProgramImport.Run` writes
`text/en.json` and the rules files under the `sotsb-1.3` profile (`PorRulesProfiles.Sotsb13`). Tests:
`SotsbProgramImportTests`, `SotsbSlotGainTests` (unicorn oracle, section 4). Addresses: GAME.OVR file offsets as "OVR 0x…", overlay units as `tpov_NNNN:off` (Ghidra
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
  | `PartyMsg.CouldntFind`, `…End` | root:6690, root:669F | the one copy in the image |
  | `PartyMsg.StartWord`, `PartyMsg.SotsbTitleLine1–2`, `PartyMsg.TitlePrompt`, `PartyMsg.TitleWords`, `PartyMsg.SotsbDemoPrompt` | root:0000, 0005, 002D, 0055, 0064, 006E | the title screen (s155), below |

  **100 image keys** (86 of Curse's, 14 of SotSB's own). s156 adds 28 overlay keys of SotSB's own (the start menu's
  prompt, word and second quit question, Add's sources, the character gate's prompt and words, the title's 22 credit
  lines: `sotsb-start-menu.md`), so 406 overlay keys and 42 own keys. With the item words (section 3): `text/en.json` holds
  506 catalogue strings + the words.
- **The title screen** (s155): the main program (`root:008b`) uses six constants of START's code segment 0, each keyed
  by its reader (`mov di,imm / push cs / push di`; the script finds them by the code around them): the word ParamStr(1)
  is compared with (root:0000, then `jz`: equal sets DS:67C5 and skips the introduction `tpov_0047:0571`, as Curse's
  start word); two title lines written at column 10, rows 0x16 and 0x17 (root:0005, root:002D; SotSB's own keys, Curse
  writes none); the title menu (`tpov_016b:03c9`, colours 13, 10, 15, result to DS:59A2) with its prompt (root:0055, a
  line of blanks) and its two words (root:0064); the second word's hotkey sets DS:67E9 (the demo). In the demo loop the
  same menu is shown with another prompt (root:006E, `PartyMsg.SotsbDemoPrompt`) and the same words. Curse's
  `TitlePrompt` / `TitleWords` keys are kept for the prompt and words; Curse's bytes differ (the script's content match
  was for the words only).
- Left out (179 of Curse's keys; text only, G9 s160): no copy of Curse's bytes in SotSB's overlay, so other wording or no such text
  (166): `Msg` 43 (the temple's cure lines, the duel summary, the memorise / scribe lists, the character page labels,
  the Alter Pics menu, the identify offer), `EffectMsg` 49 (Curse's effect and monster-special lines), `CombatMsg` 21,
  `EffectLabel` 19 (the camp Display labels), `CotabIntro` 27 (Curse's credits), `PartyMsg` 4, `Hall` 2,
  `Duel.CopyName`; the spell level headings (9, above); the image's `MenuHotkeys` (no copy of Curse's
  bytes; text only, G9 s160). Pairing these by routine needs a SotSB routine ledger (Curse had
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
  priority in 28 (and a few other fields): the cast-class byte's codes are SotSB's own (read with the spells s156, `FightSpells.SotsbCanCast`; the slot routine reads 0
  for clerics and 1 / 3 for the ranger's spells). The bytes are kept; their meaning is for the spell port.

## 3. Other tables found

| Table | DS | Found by | Decoded |
|---|---|---|---|
| Item name words | **0F0D** + 21·w, w = 1..125 | the one `mov dx,21 / … / add di,imm / push ds / push di` reader; 125 = the run of string[20]s before other data (the declared bound is not read: names only, ported as computed, rule (b)) | `text/en.json` `Item.WordN` (empty words left out) |
| Random items | **0A28** | PoR's locator (`mov di,ax / shl di,1 / mov dl,[di+imm]`, two readers agree) | `rules/randomItems.json` with PoR's 19 entries: SotSB's maker reaches seven (rows 1..0x31, read s160, `sotsb-town.md` section 3 "Random treasure"; the rest are other data, never read) (the generator at OVR 0x35242 indexes from a local starting at 0x29); differs from Curse's |
| Experience | **5064**, 0xBB per class | Curse's locator (`mov dx,stride / mul dx / … / cmp word [di+imm],0`, OVR 0x222E4, 0x2231D): stride read from the code | `rules/experience.json`, classes 0..6, levels 2..18 |
| Race / class list | **4DFF**, race × 14 | readers `mov al,es:[di+6Bh] / cbw / mov dx,0Eh / mul dx / mov di,ax [/ add di,cx] / mov al,[di+imm]` (OVR 0x1E1B8, 0x1E23F, 0x1E330, 0x3CC16, 0x3CDF8) | `rules/creation.json`, **races 1..6 in SotSB's codes** (Elf, Half-Elf, Dwarf, Gnome, Halfling, Human; profile `CreationLastRace` 6); row 7 is not a race row (count 0x8A), row 0 other data. Each row is Curse's row of the same race, class ids and padding alike (SotSB 1..6 = Curse 2, 4, 1, 3, 5, 7: no Half-Orc row) |
| AI steps | **032C** | readers `les di,es:[di+1A1h] / mov al,es:[di+15h] / xor ah,ah / mov dx,5 / mul dx / mov di,ax / add di,cx / mov al,[di+imm]` (OVR 0xD663, 0xDA93; PoR's index with a `mul` for PoR's shifts) | `rules/aiSteps.json`, rows 1..6 × attempts 1..5: PoR's and Curse's cell for cell |
| Combat map (not the placement) | directions **1A90** (y at + 9), terrain **1A9E** (× 4), icon cells **1B12** (× 8, dx / dy), feature steps **03C0** (index 1..4; readers at 03BF / 03C3) | Curse's reader forms (`SotsbProgram.CombatMapTables`): directions `mov al,[imm] / xor ah,ah / mov di,ax / mov al,[di+imm]` (OVR 0xFC04, 0x1957F …, 4 readers each of x and y); terrain `… shl di,1 / shl di,1 / mov al,[di+imm]`, bytes 0..3 (8, 2, 1, 4 readers); icon cells `… mov cl,3 / shl di,cl / add di,dx / mov al,[di+imm]` (one reader each); feature steps `mov al,[bp-7] / … / mov al,[di+imm]` (OVR 0xECBF, 0xECD6, `tpov_0097:01fa`) | located, **not written**: `rules/combatMap.json` also needs the placement tables (another lane). Directions, feature steps and terrain entries 0..25 hold Curse's values; entries 26..28 are SotSB's own. The icon cells' base is terrain + 4·29, so icon size 0's row (never read) holds two more terrain-shaped entries, 29 and 30 (as Curse's 64 and 65, which Curse counts as terrain: 66); icon sizes 1..4 (bytes 8..39) are Curse's. The terrain count is 29 or 31 (the program's bound is not read; settled by rule (b) s173: entries 29 and 30 sit in the
row no routine reads, so either count gives the same play). **No wilderness class table**: no reader of Curse's DS:0354 form (`mov al,[VM $4CA1] / … / mov al,[di+imm]`), and DS:03C8 on is text |

Experience rows: levels 0..18 as longints (76 bytes), then the slot gain tail (section 4). The thief row runs to level 18,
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
| Thief Dexterity | **4D48** | Dexterity × 5 + skill (1..5); two mistyped entries mended in play (`original-bugs.md`) | `mov al,es:[di+17h] / xor ah,ah / mov dx,5 / mul dx / … / mov al,[di+imm]` |
| Slot gains | **50A1, 52D2, 538D, 5448** | level × 7 + spell level (1..7) | `cbw / mov dx,7 / … / mov dl,[di+imm]`; classes 0, 3 (from level 9), 4 (from 8), 5 (from 2) |

- Shapes (the `sotsb-1.3` profile): 7 classes; THAC0 19 levels; saves 18 levels (stride 0x5A); thief levels 1..18 (level
  18's row is the race table's unused row 0, as Curse's level 12); **thief races 1..6** (race 7's row would be the Dexterity table's
  first cells). These come from the multipliers and the tables' extents, none from Curse.
- `:07f9` also reads DS:57AE (record +0x11E × 5 + save): class 6's save row read with the record's other level byte
  (the dual-class level; ported as computed, G9 s160).
- Against Curse: THAC0 (levels 0..12) and saves (1..12) of classes 0..6 and the Dexterity table agree cell for cell;
  two of the thief levels 1..12 differ. The thief race rows 1..5 hold Curse's rows of the same race (SotSB 1..5 =
  Curse 2, 4, 1, 3, 5 by the name tables): the codes differ, the values do not. **Row 6** (Human by SotSB's name
  table) holds Curse's row 6, the Half-Orc's adjustments, not Curse's Human row (all 0). **Fixed (user s160):** an
  original bug (`original-bugs.md`): a human gets no race adjustment (`SotsbRecalc.ThiefSkills`); the program's row
  is read only with `FaithfulHumanThiefRow`, which the oracles (`SotsbRecalc` 900 cases, creation, training, class
  change) use.
- The level-stats routine itself is ported (`SotsbRecalc.Class`, sotsb-save.md section 2b, s155): it reads these tables
  from the program's DS, the rules files below carry the same values.
- **Slot gains** (s155): as Curse's, the four tables are the bytes of the experience rows of classes 0, 3, 4, 5 that
  are not levels 2..18 longints: row + 76 = table + 15 (level 2's cell 1), and levels 2..18 × 7 spell levels = 119 bytes
  = the 111-byte tail plus the next row's first 8 (its levels 0 and 1 longints, which no routine reads as experience:
  `rules/experience.json` holds levels 2..18), 68 + 119 = 0xBB. Level 1's cells are levels 17 / 18's −1 bytes (not
  read: level 1 is code). `rules/levelStats.json` `slotGains`: classes 0, 3, 4, 5, levels 2..18, 7 gains each (profile
  `SlotGainLastLevel` 18, `SlotGainSpellLevels` 7). The routine `tpov_0164:0000` (each class's level: +0x111 + k, or
  the old level +0x118 + k when the dual-class test `:0d6b` answers yes and it is not 0): clears +0x132..+0x14D;
  cleric (`:062c`, its own level +0x111 + +0x118 × dual): cleric slots +0x132.. = 1, 0 …, then rows 2..level added to
  +0x131 + s (s = 1..7), Wisdom bonuses (> 12 and > 13: +0x132; > 14, > 15: +0x133; > 16: +0x134; > 17: +0x135; each
  only when the slot is not 0), then +0x137 = 0 below Wisdom 17 and +0x138 = 0 below 18; paladin rows 9..level to
  +0x131 + s; ranger rows 8..level, spell levels 1..3 to +0x138 + s and 4..5 to +0x146 + s − 3 (its cells 6, 7 are not
  read); magic-user +0x147 += 1, rows 2..level to +0x146 + s, then +0x14C = 0 below Intelligence 12 and +0x14D = 0 below
  14. Read from the decompile, not run by the oracle: the known-spell flags +0x70 + id set in the cleric, paladin and
  ranger branches (spells of cast class 0 with cleric slots; the ranger's class 1 / 3 spells with druid / magic-user
  slots; none in the magic-user branch), and +0x14B doubled for each carried item with +0x3E = 0x81 and +0x34 ≠ 0. The
  Wisdom / Intelligence steps and the trims are code, not table. **Oracle** (slot bytes only, empty item list):
  `tools/scripts/sotsb_slots_oracle.py` runs the routine under unicorn on 4000 random records (levels 0..18, a class
  current or old, half of them human so the dual test answers yes in 945; private fixture
  `sotsb/program-v1.30/slots.json`); `SotsbSlotGainTests` rebuilds every case's 28 slot bytes from the decoded rows and
  the steps above: 4000 of 4000.
- DS:4C92 (7 bytes, class index) is the class bits the item check uses (`:0366`).

## 4b. DS:4FAB: the alignments by class (read s156)

**DS:4FAB + 10·class**: a count, then up to nine alignment codes (record 0x120): PoR's DS:3FE7 and Curse's DS:41DA
(`CharacterCreation.AlignmentsFor`, `CotabProgram.AlignmentsByClass`) at SotSB's place. Its six readers (a
displacement scan of every overlay unit): the character creation `tpov_00ef:07c6` (`:10a4` the count for the
alignment menu of the record's class 0x6C, `:112b` the entries, `:1202` the pick written to 0x120), and
`tpov_0164:0d97(frame, new class)` (`:0ea3`, `:0ec0`, `:0ee8`), the class-change test (Curse's
`CotabClassChange`): not allowed when the race's class list (DS:4DFF + 14·race, at DS:90AB) gives the current class,
or a minimum of the current class above 8 (DS:4F45 + 6·class) meets an ability below 15, or one of the new class
above 8 meets an ability of 16 or less; and the record's alignment must be one of the new class's DS:4FAB entries.
Not carried in a rules file yet (SotSB's creation and class change are not ported).

## 4c. Area names (s169)

Neither the program nor the scripts hold a name per area (as in PoR and Curse). By Curse's rule (s87 / s119,
`cotab-program-tables.md` section 6) the importer writes our own short names (`SotsbAreaNames`, at most 19
characters) after GameBanshee's SotSB walkthrough and the section titles of the Clue Book (1990), each matched to a
script by the script's text and by the scripts it comes from and leaves to (`ecl.py --vm sotsb list` / `dis`):
3 Well of Knowledge (the demo: loads map 33 and 33's pieces, its text names the Well), 16 New Verdigris, 17 New
Verdigris (the opening vision: no map, its one exit is 16; a new game's save row names it), 32 Old Verdigris Ruins
(Clue Book P; the mine shaft, the bier, the amulet, the gate to the Well; leads to 16, 33, 34, 48, 80), 33 Well of
Knowledge, 34 Black Circle HQ (C; its inner sanctum), 48 to 51 Mines (48 is the wheel lift's level menu; 49 and 50
load no map and keep the lift's maps 48 / 49; 51 the lower levels and the temple level), 52 Temple of Tyr (D; the
caretaker's temple, entered from 51), 64 Dungeon Levels 10-7 (O; entered from 51, the mines' bottom), 65 Dungeon
Levels 6-3 (Q; between 64 and 66), 66 Dungeon Levels 2-1 (R; the top level, its door leads to 80), 68 Drider Base (S;
from and to 64 only), 80 Western Crevasses (T; the kidnapped woman), 81 Frost Giant Village (U), 82 Eastern Crevasses
(V; the castle gates), 96 Castle Entrance (W), 97 Castle Middle Level (X; between 96 and 98), 98 and 99 Dreadlord's
Sanctum (Y; 99 is the end and keeps map 98). All 22 scripts are named.

## 5. Not located, and what was tried

- **Turn undead: SotSB has none** (s155; a finding, not a gap): the combat menu's line (OVR 0xC0EC) has no Turn word,
  and its handler `tpov_0089:0a05` dispatches Q, M, V, A, U, C, Y (`tpov_0151:2dec`, the routine a combatant not in play gets), D, space, 2, `-` and two
  control codes (0x10, 0x1E), no T (Curse's
  `tpov_008d:1228` is called from its menu's Turn). No turn-undead text is in GAME.OVR or START.EXE (Curse's four
  messages have no copy; the only lines of that wording are the petrification ones), and no `× 10` reader takes its row from a DS table
  (the six `× 10` readers index DS:4FAB, which is the alignments-by-class table, below). No `rules/turnUndead.json`; the
  `sotsb-1.3` profile does not ask for one.
- Combat map placement (ring / quadrant / row bands): located s155 (`SotsbProgram.CombatMap`,
  `CombatMapOffsets.Sotsb13`, Curse's offsets + 0x74; sotsb-party.md section 4b "The combat map's offsets"), with the
  tables of section 3; `rules/combatMap.json` is written under `sotsb-1.3` (terrain count 31: entries 29 and 30 are icon size 0's row, read as terrain 0x1D / 0x1E).
- The 3D view: `sotsb-view3d.md` (s155: `rules/view.json`). The window frame, overland marker, camp menu and sound: not in this lane (CotabProgram's overland locator finds
  nothing in SotSB; the camp menu locator finds DS:03D7).

## Hand-off

- SotSB's race codes differ from Curse's (section 1, section 3): every race-indexed table (race names, the race / class list, the
  thief race table) is in SotSB's codes. Records and Create must use SotSB's numbering, not Curse's.
- `rules/creation.json` is in SotSB's race codes (section 3): a port of Create or the training hall reads it with record
  +0x6B as is. `CreationDocument.LastRace` (7) is Curse's; the profile's `CreationLastRace` gives each game's.
- `rules/combatMap.json` for SotSB: join `SotsbProgram.CombatMapTables` (section 3) with the placement offsets into a
  `CombatMapOffsets` for the profile (terrain count 31, settled s160: the arena's highest terrain is 0x1E, and entries 0x1D / 0x1E are the bytes the
  program reads there, icon size 0's row: cost 1 like the other cloud and body types; `Wild` null).
- Lane A's importer calls `SotsbProgramImport.Run(game, im)` (game: the folder's `DaxGameDirectory`) after the records.
