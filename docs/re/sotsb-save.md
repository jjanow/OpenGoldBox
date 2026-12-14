# Secret of the Silver Blades: the save game (DOS v1.3)

Read whole in Ghidra (project `sotsb13`, s154): the writer `tpov_00f8:2fab` (OVR ≈0x26AE0), the loader
`tpov_00f8:2813` (OVR 0x2647D), LoadChar `tpov_00f8:1ceb`, the join `tpov_00f8:2676`, the member writer
`tpov_00f8:0da0`, the roster erase `tpov_00f8:0c33`, the room count `tpov_00f8:2de3`, the new-game reset
`tpov_00a1:07c2`. Code: `GoldBox.Data.Module.Sotsb.SotsbSaveGame`, `SotsbEngineSave`; host `PorGame.Sotsb.cs`;
tests `SotsbSaveGameTests`.

Note for reading the unit in Ghidra: a near call backwards across the 64 KB boundary is resolved 0x10000 too far
(`CALL` at `:2cb9` shows `4dd4:1873`; the real target is `tpov_00f8:0c33`). The same holds for `FUN_4dd4_1133`
(= `:04f3`), `FUN_4dd4_160a` (= `:09ca`), `FUN_4dd4_19e0` (= `:0da0`), `FUN_4dd4_2003` (= `:13c3`).

## 1. `SAVGAMx.DAT` (5,469 bytes)

Curse's file without the 7,680-byte script area (survey-sotsb.md section 6):

| Offset | Size | Content |
|---|---|---|
| 0 | 1 | DS:7420, the disk (the writer first copies it into $7F12) |
| 1 | 2048 | $4B00–$4EFF (DS:67C6), one u16 per address |
| 2049 | 2048 | $7C00–$7FFF (DS:67CA) |
| 4097 | 1024 | $7A00–$7BFF (DS:67CE) |
| 5121 | 5 | DS:89D7–89DB: x, y, facing, wall ahead, event byte |
| 5126 | 1 | DS:67E8, the previous game mode |
| 5127 | 1 | DS:67E7, the game mode |
| 5128 | 12 | Wall-set slots k = 1..3: id word DS:89D8 + 4k, slot word DS:89DA + 4k (id −1 = empty) |
| 5140 | 1 | Member count |
| 5141 | 328 | 8 × string[40]: `CHRDAT` + letter + Str(n), stack leftovers after each |

The mode order is DS:67E8 then DS:67E7 in both the writer and the loader (Curse's DS:4FD4 / 4FD3 in the same places).

**Writer** `tpov_00f8:2fab`: the slot menu ("Save Which Game: ", A..J), DS:8DBA = 1, `:04f3` once (read s160: the disk gate, the save path's file test with its insert-disk prompt and DOS error
lines, machine side (b), not ported; returns when false), the room test (0x1408 when the file is new, plus `:2de3`: 0x1B7 a member, 0x43 an
item, 9 an effect; DiskFree as Curse's), then $4BFC := DS:67D6, $4BFF := DS:67EB × 2 + DS:67ED, $7F12 := DS:7420
(stored straight into the cell: an ECL write of $7F12 would set the disk from it, OVR 0x9EC6), the file as above,
then per member `:0da0(stem, record)` and the roster erase `:0c33`, then DS:7523 := 1.

**Loader** `tpov_00f8:2813`:
1. DS:8DBA = 1; `:04f3` (returns at once when false); the slot list from the `SAVGAMx.DAT` files present.
2. DS:67F0 := 1 (the **loaded-game flag**, below), then reads the file as above. Then DS:67EB := $4BFF shr 1
   (pictures on), DS:67ED := $4BFF and 1 (animation on; below), DS:67D6 := $4BFC low byte (the game speed), $7F3E :=
   0.
3. Per name slot n = 1..count: when `<stem>.SAV` exists, LoadChar into a new 0x1B7 record, the join, then `:04f3`
   again (returns when false).
4. Per member `:0c33`: the roster files `NAME.WHO`, `.STF`, `.SFX` erased (not followed by the engine since s193: the roster keeps every character).
5. DS:7D38 := the list head; per member the combat icon: `:09ca(1)` when 0xFF < 0x80, else `tpov_0195:01cf(0x155,
   0x12B, "CPIC")` (display).
6. DS:7420 := $7F12 low byte. With $4BE6 = 0: BIGPIC 121 (`tpov_0178:08a2(0x79)`). Else the map $4BC5
   (`tpov_017e:130a`) when DS:89DC > 0, and each slot whose id > 0 (`tpov_017e:101b(id, slot)`). **No test of the saved
   game mode** (Curse's loader has one).
7. Display (`root:733f`, `tpov_016b:0d08`); DS:67E8 := DS:67E7; DS:67E7 := 0.

The script area is never touched: the area loop (`sotsb-party.md` section 4) reloads $4BF2 by id from DS:7420 (17 on disk 2
for $4BF2 = 0). The shipped `SAVGAMA.DAT` is such a new-game save ($4BF2 = 0, disk 1, $4BE6 = 1, six members).

## 2. The member files

- **`CHRDATxn.SAV`**: the 439-byte record as in memory.
- **`CHRDATxn.STF`** (items): **67-byte records (0x43)**, not 63 as survey section 5 had it; `:2de3` counts 0x43 too. A
  record whose +0x2E = 0x49 is followed by +0x39 more records, its contents, chained at +0x3F in memory. The writer
  writes each container followed by its contents; the loader reads them the same way. **Type 0x49 is the bundle the
  items menu's join builds** (`tpov_0100:2230`, called from `tpov_0100:136a`; read s155): joining an item of type
  0x27, 0x28 or a bundle with fewer than 10 pieces needs a second such item (else a message); a type-0x27 / 0x28 item
  becomes a bundle (a copy of it, +0x3F cleared, is its first piece; the item itself gets type 0x49, +0x39 = 1, name
  parts +0x2F / +0x30 / +0x31 = 0x27 / 1 / 0x4D, +0x34 readied, +0x35, +0x3C–0x3E := 0), then every other such item
  in the list (a bundle only while the two counts sum to 10 or less) is copied onto the chain's tail and removed
  (`tpov_0151:151b`), adding its value word +0x3A and its count; +0x30 and the word +0x37 follow the count. Other items
  join with their identical twins (type, name parts, +0x32, +0x33, +0x36) by summing +0x39 up to 255 (the rest stays
  with the twin, re-added by `tpov_0151:0438`). The names of types 0x27 / 0x28 / 0x49 (the two scroll types of `tpov_0113:6440` and the bundle; their
  names come from the item words: display) and the other 0x49 tests (`tpov_0066:0060`, the camp's scribing `tpov_00e1:0023` (the preparation time,
  a bundle's pieces counted) / `:10a7` (Scribe's mark, a bundle's pieces walked +0x39 times; both read s157, ported
  s157: `CampSpells.ScrollRecords`, sotsb-spells.md section 4; the vault `tpov_0066` since s156), the loader and writer `tpov_00f8:0da0` / `:1ceb`,
  the clock's learning `tpov_010c:095e`, the list routines `tpov_0151:0438` / `:151b`). `tpov_0113:6440` / `:0a62` /
  `:09f5` / `:647f`: read and ported s157 (sotsb-spells.md section 4).
  **The split** `tpov_0100:1f28(item)` (read s156; the items menu `tpov_0100:136a` calls it at `:19a2`): half := count
  +0x39 div 2; 0 → a message, nothing else. A plain item: a copy takes count = half, readied +0x34 := 0, and goes
  into the list right after the item (+0x2A); the item keeps count − half. A **bundle** (type 0x49, pieces chained
  at +0x3F): the new item is a copy of the bundle, or, when half = 1, a copy of its first piece; otherwise it keeps
  the chain from the first piece with count, the word +0x37 and the name part +0x30 := half and the value word +0x3A
  := the sum of the first half pieces' values (the loop counter is the global DS:90AB). The old item keeps the rest:
  with one piece left it becomes a copy of that piece (+0x3F := 0); else count, +0x37, +0x30 := rest, its value
  less each split-off piece's, its chain starting after them. The new bundle's last piece's +0x3F (or a single
  piece's) := 0; then readied := 0 and the new item goes in after the old. The records a copy replaces are not freed
  (heap only, nothing visible). Not ported: SotSB's items menu is not (survey section 11). The **trade to another member**
  `tpov_0100:1e57` (`:179e`) adds a copy to the other member's list (`tpov_0151:164e`), then clears a bundle's
  +0x3F / +0x41 on the original before removing it (`tpov_0151:151b`), so its pieces stay with the copy.
- **`CHRDATxn.SFX`** (effects): 9-byte records.
- The writer erases the side file of an empty list and writes none. The roster's record is `NAME.WHO` (`:0c24`).

**LoadChar** `tpov_00f8:1ceb` with DS:8DBA = 1: the record read; 0x6D := 1 when 0x114 ≥ 1 (signed), or when 0x101 = 3
and `tpov_0164:0d6b` (0xEF, signed, below `tpov_0164:0cf9`: with 0x6B = 6 the first non-zero of 0x111–0x116, 0x117
when all are 0; else 0); the pointers 0x161 (items), 0xFB (effects), 0x1A1 (a list pointer, unnamed), 0x19D (next) zeroed; `.STF` read
(each item's +0x2A zeroed; a container's +0x3F chain ends zeroed), `.SFX` read (+5 zeroed); then `tpov_0151:2141`
and `tpov_0164:0366` (section 2b; the VM's `SotsbStatRecalc` / `SotsbClassRecalc`). DS:8DBA = 0 is the import
of a 0x1A6-byte Curse record (other steps, `:13c3`): not ported.

**Join** `tpov_00f8:2676`: 0x155 := 0xFF; appended to DS:7D3C, made current; 0x155 := the lowest of 0..7 no member
holds; $7F3E + 1; `tpov_0164:0366` when 0xFF ≥ 0x80.

## 2b. The recalculations (read and ported s155)

`GoldBox.Core.Game.SotsbRecalc`, confirmed under emulation (`tools/scripts/sotsb_recalc_oracle.py`, 300 random
records each for 2141 alone, 0366 alone and both in LoadChar's order; private fixture
`sotsb/program-v1.30/recalc.json`; `SotsbRecalcTests`), and on the shipped save A: LoadChar's two routines leave
every record byte of the six members as the game wrote it (pointers and the loader's 0x6D aside). The tables are
read from START.EXE's data segment with the `ITEMS` table at DS:7524 (`SotsbProgram.RecalcFor`, a game folder only:
an imported module carries the cells in `rules/recalc.json`, below). They are Curse's `tpov_00ed:0c20` / `tpov_00fe:03c6`
(cotab-por-import.md) on SotSB's record:

- **Stat `tpov_0151:2141`**: the 13 equipment pointers 0x165 + 4k (readied items in list order: table slot 0..8, two
  ring slots, type **0x1E** arrows → k 11, **0x0C** bolts → k 12); 0x160 item count; 0x199 the readied items' table
  byte 1; word 0x19B = the item weights (+0x37, × +0x39 when not 0) + the seven words 0x103..0x110; **DS:64DA** the
  readied weight (no reader: its only references are `:2141`'s own write and add, retrore xrefs s160); 0x1AF..0x1B4 from 0x123..0x128; THAC0 0x1AA from 0x6A, AC 0x1AB from
  0x129. No weapon: the Strength to-hit `:1296` and damage `:1339` (strength code `:11fe`; both 0 unless 0x12A ≠ 0)
  on 0x1AA / 0x1B3. The weapon `:0000`: 0x1AA = 0x6A (+ Dex missile `:117c` for table flag 2), 0x1B3 = table +0x0B (+
  Strength for flag 4), the plus (+ the bolt's for flag 0x80, the arrow's for flag 1) on both, + 1 THAC0 for types
  0x12, 0x13, 0x16..0x1A (no race test, unlike Curse's elf), 0x1AF / 0x1B1 = table +9 / +10. AC `:0278` per readied
  item (Curse's), Dex AC `:10fa`. The movement `:25ea` (`FightRules.SotsbMovement`), **0x1B6 = its return / 2**. AC
  0x1AB = the five parts, 0x1AC = armour + other + ring − 2. **0xE6** (the attack level) = 1 when the fighter,
  paladin and ranger levels 0x113–0x115 are all below 1 and (0x11A is below 1 or the second class is not active
  `:0d6b`), or the race 0x6B is 0 or 7; else the highest of 0x113, 0x115, 0x114. The program tests 0x11A three times
  (not 0x11A–0x11C), a slip in the source ported as the program (G9 s160): it decides only between 1 and the current levels.
- **Class `tpov_0164:0366`**: THAC0 0x6A = the highest of DS:4C0C + 19k + level 0x111+k (k = 0..6), 0xEE the
  highest level, 0x121 (paladin / fighter above 6 → 3, above 12 → 4; ranger above 7 → 3, above 14 → 4); slots
  `:0000`, saves `:07f9`, thief skills `:0ac6` (when 0x117 > 0); the usability mask **0x130** = Σ DS:4C92[k] over
  the classes held (level > 0, or former level 0x118+k > 0 and below 0xEE); each equipment pointer whose item the
  mask misses (table +13) and that is not cursed (+0x36 = 0) is unreadied; with the second class active the former
  levels count again for 0x121, THAC0 and (thief) the skills.
  - Slots `:0000`: 0x132..0x14D cleared; per class with a level (the former level when the second class is active
    and it is not 0): cleric `:062c` (effective level 0x111 + 0x118 × active, gains DS:50A1 per level 2.., Wisdom
    bonus as Curse's on slots 1–4, Wis below 17 / 18 clears slots 6 / 7); paladin above 8: DS:52D2 per level 9.. into
    the cleric slots; ranger above 7: DS:538D per level 8.., spell levels 1–3 → 0x139.. (druid), 4–5 → 0x147..
    (magic-user); magic-user: slot 1 + 1, DS:5448 per level 2.., `:07be` (Int below 12 / 14 clears 0x14C / 0x14D).
    The **druid gets no slots here**. After the cleric, paladin and ranger, the known-spell bytes 0x70 + id (1..0x75)
    of their class (DS:449D + 16 id: class byte 0 cleric, 1 druid, 3 magic-user; +1 the level) with a slot at the
    spell's level are set to 1. A readied item with special +0x3E = 0x81 doubles 0x14B per item. (This decodes the
    slot gains of sotsb-program-tables.md section 4 as the routine reads them; `rules/levelStats.json` carries them, below.)
  - Saves `:07f9`: 0xE8..0xEC = the lowest of 20 and DS:5592 + 0x5A k + 5 level + save over the classes with a
    level, and DS:57AE + 5 × 0x11E + save when 0x11E < 0x117 (signed; 0x11E's name not read, ported as computed: G9 s160); the first save + the
    Constitution bonus (Con 4–6 +1, 7–10 +2, 11–13 +3, 14–17 +4, 18 +5) when the first readied item with special
    above 0x80 has low bits 6, and + 1..4 for Con 19–25.
  - Thief skills `:0ac6`: skills 1..8 at 0xF3.. from the level 0x117 + 0x11E × active: DS:4CAD + 8 level + skill
    plus the race's DS:4D3D + 8 × 0x6B + skill (a negative race value larger than the base gives 0), skills 1–5
    plus DS:4D48 + 5 Dex + skill.
- **From a module** (s156): an imported module has no data segment. `SotsbRecalcRules` rebuilds it from the files
  the import writes: `rules/levelStats.json` (THAC0, saves with the thief row DS:57AE inside them, thief base / race /
  Dexterity, the slot gains), `rules/spells.json`, `rules/experience.json` and the other rules files, each at its own
  offsets (as the fight kit's `SotsbFight.DataSegment`), the class bits DS:4C92 from `records/itemTypes.json`'s
  `classBits`, the item table at DS:7524 from its types, and `rules/recalc.json` (`RecalcCellsDocument`): the
  program's bytes in the window the routines can index (DS:44AD..5A2D, `SotsbRecalc.ReachStart` / `ReachEnd`: signed
  levels, races and the unsigned Dexterity reach past each table) at the cells no other file owns. The window
  also holds run-time variables (e.g. LOADFILES' flags DS:59B7–59B9); the file carries their image values, which is
  what the oracle's segment held, not what a running game holds there (only out-of-table indices reach them). Without that file
  172 of the 900 oracle cases differ (a level, race or ability outside a table reads its neighbours); with it all 900
  match, from the decoded tables and from an imported module's own files (`SotsbRecalcTests`,
  `SotsbImporterTests.The_module_gives_the_recalculations`). `SotsbProgram.RecalcFor` takes either source;
  `PorGame.SotsbRecalc` holds the one attached.
- **Ready / unready `tpov_0100:1c0f`** (OVR 0x28D70, read and ported s156): PoR's 0x2250A on the current character
  DS:7D38 (`SotsbRecalc.Ready` on `ItemCommands.Ready`): readied → cursed (+0x36 ≠ 0) "It's Cursed", else +0x34 := 0;
  not readied → refusal 3 when hands 0x199 + the type's hands (+1) > 2, 2 when the type's slot (+0) 0..8 holds an
  equipment pointer (0x165 + 4 slot), slot 9 with the second ring pointer 0x18D, type **0x1E** with slot 11 (0x191) or
  **0x0C** with slot 12 (0x195) (the slot named then), 1 when the type's usability (+13) AND 0x130 is 0 (the last test
  that fails wins); 0 → +0x34 := 1. Messages (PoR's words): "It's Cursed", "Wrong Class", "already using " + the
  slot's item (`tpov_0151:0438` names the item in that slot; a ring names slot 9 though slot 10 was tested),
  "Your hands are full!" except in a fight (DS:67E7 = 5) for a computer-controlled record (0x1A9 ≠ 0). The pointers
  are the record's as the last `:2141` left them (the routine does not rebuild them). An item with +0x3E > 0x7F runs
  the item handler `tpov_0100:1a23` with **1 after a ready, 0 after an unready**. `sotsb_ready_oracle.py` → 
  `ready.json`, 1000 / 1000 (`SotsbReadyTests`). Wired: DESTROY ITEMS (`tpov_0050:36c8`, the member made current)
  and ROB (`tpov_007d:1e78`) unready a readied item before removing it (`EclVm.SotsbReady`,
  `EclPartyRules.SotsbReady`); the Items page's Ready (`TradeContext.SotsbReady`; a magic item is refused there, survey section 11c).
- **The item handler `tpov_0100:1a23`** (read s156; ported as `SotsbItemHandler`, matched under emulation; run by
  the Items page, View's Ready, ROB / DESTROY ITEMS' unready (`EclVm.SotsbItemHandler`, s157) and the fight): kind = +0x3E AND 0x7F: 0 → DS:8DB8 = 1 and
  `tpov_0145:0423(removed, item, …, +0x3D)`; 1 → on a ready 0x14B doubled, on an unready 0x14B rebuilt from the
  magic-user level (0x116 + 0x11D × second class) as the sum of DS:544D + 7 level for levels 9.. and the memorised
  level-5 magic-user spells (0x1E..0x68, DS:449D class 3, level 5) past that count cleared; 3 and 5 →
  `tpov_0145:16c0(0, character)`; 9 on an unready → `tpov_0145:00a6(0, 0x17, character)` (effect 0x17 removed, as
  Curse's kind 9). The host reports a handler kind instead of running it.
- **Callers** of `:2141` (25 sites) and `:0366` (4), paired with Curse's `tpov_00ed:0c20` (24) / `tpov_00fe:03c6` (5)
  by unit order (s156). The "What" column is the Curse twin's (read for Curse), a label only in SotSB (every SotSB caller below is wired; G9 s160) except
  LoadChar, the join, ADDNPC, DESTROY ITEMS and the Items page:

  | SotSB caller | Curse twin | What | Host |
  | --- | --- | --- | --- |
  | `tpov_00f8:1ceb` | `tpov_00a1:22a0` | LoadChar (both routines) | wired (`SotsbLoadRecalc`) |
  | `tpov_00f8:2676` (`:0366`) | `tpov_00a1:360a` | the join | wired (`SotsbClassRecalc`) |
  | `tpov_0050:3247` | `tpov_003c:2dca` | ADDNPC | wired |
  | `tpov_0050:36c8` | `tpov_003c:32f9` | DESTROY ITEMS | wired, with the unready `:1c0f` |
  | `tpov_0100:136a` (+ `:1c0f`) | `tpov_00af:1583` | the Items page | wired (`Trading.Recalculate` → `SotsbStatRecalc`) |
  | `tpov_0100:078e`, `:1e57`, `:392a` | `tpov_00af:0697`, `:211c`, `:324b` (the carry test) | `:078e` the character page of Create / Modify (callers `tpov_00ef:07c6`, `:2653`; also runs the movement `tpov_0151:25ea`), `:1e57` Trade, `:392a` the carry test (the shop's copy step, Trade) | `SotsbModify`, `Trading`, the shop (`sotsb-town.md` section 5), all ported s156–s157 (G9 s160) |
  | `tpov_006c:04c7` | `tpov_0045:17a2` | after a fight (defeat branch) | the fight's `Recalculate` (SotSB's fight is wired since s156) |
  | `tpov_0072:17b8` | `tpov_0048:034c` | the after-combat step (read s157: Curse's shape, each creature through `tpov_0151:2141`, no duel branch) | `AfterCombat.RunCotab` with `SotsbStatRecalc` |
  | `tpov_0079:0338` | `tpov_0057:0281` | the fight's turn loop | `FightKit.Recalculate` (set for a SotSB kit; no kit yet) |
  | `tpov_0089:089e` | (none) | SotSB's own turn | the same, once the fight is ported |
  | `tpov_0090:1544` (4, + `:1c0f` ×6) | `tpov_005a:1673` (4) | the fight's item picks / swaps | the same |
  | `tpov_0097:09bf` | `tpov_005d:10e0` | the fight start | the same |
  | `tpov_00a4:080a`, `:0bec` | `tpov_0064:0583`, `:07e8` | Spiritual Hammer and its pair | the effect engine's `Recalculate` (= the fight's) |
  | `tpov_00c9:11dd`, `:16c7` | `tpov_008d:14eb`, `:19db` | the attack roll, the attack | `Fight.Recalculate` |
  | `tpov_00ef:2653` (3) | `tpov_00a7:2830` | Modify | `SotsbModify` (ported since; s157 sweep) |
  | `tpov_00ef:4a8e` (`:0366`) | `tpov_00a7:4d07` | Train (the hall) | `SotsbTraining` with the class recalculation (ported s156, sotsb-town.md section 8) |
  | `tpov_0113:1046` | `tpov_00ba:1928` | a spell effect | the fight's (`Effects.Recalculate`) |
  | `tpov_013c:22a6` | `tpov_00c2:0f7f` | the cast rolls | `FightSpells` (the fight's) |
  | `tpov_0164:0f49` (`:0366`) | `tpov_00fe:0eed` | the class change | the hall's Human Change (`PartyMenuFlow.SotsbHall`, ported since; s157 sweep) |
  | (none) | `tpov_00c2:3d68` (`:03c6`) | Curse's Restoration | SotSB has no Restoration: its 117 names (DS:348B + 35·id) hold none, id 56 is Harm (`tpov_0113:3f02`); read s157 |

  Party Tools recalculates with `SotsbStatRecalc` on SotSB (it fell to PoR's START 0x1758 on the 439-byte record).
  The hooks skip a record that is not 439 bytes; the host's monster loader is SotSB's since s156 (`SotsbNpcLoader`,
  `tpov_00f8:22e6`, sotsb-party.md section 3). The character-view writer (`tpov_007d`) calls neither routine.
- **Original bug fixed**: the class pass unreadies items after the stat pass counted them (as Curse's, "Stats of an
  unreadied item", original-bugs.md): with the fix both run again after an unready; `faithful` keeps the program's.

## 3. The new game (`tpov_00a1:07c2`)

$4B00, $7C00, $7A00 and the script area cleared; $4CF4 := 2, $4BE6 := 1, $4BF2 := 0; DS:89D7 = 7, 13, facing 2;
slot 1 = (0, 1), slots 2–3 = (−1, −1); DS:67D6 := 4; DS:7420 := 1; $7F3E := 0; DS:67E7 := 4, DS:67E8 := 0; many
screen and list globals cleared (not modelled). The area loop then sets disk 2 and starts script 17 (demo: disk 1,
script 3).

## 4. DS:67EB, DS:67ED and DS:67F0 (read s155, lane Q: every access in `GAME.OVR` and `START.EXE`)

- **DS:67EB, pictures on, and DS:67ED, animation on**: Curse's DS:4FD7 / 4FD8 in the same roles. 1 at start-up
  (`tpov_00a1:0027` at `:0513` / `:0518`); the new game (`tpov_00a1:07c2`) leaves them; the loader sets them from
  $4BFF and the writer packs them there. **Camp Alter** (`tpov_00e1:2054`, menu Order / Drop / Speed / Icon / Level /
  Exit, no Pics choice) sets both to 1 on entry; nothing else writes them, so a game only ever holds 1, 1 unless a save
  says otherwise. Readers: DS:67EB only the writer; DS:67ED the PIC loader `tpov_0178:00ec` (`:0129`, `:0308`, `:05cf`:
  0 and a set named `PIC` or `FINAL` (CS:00C3 / CS:00C7, tested at `:0192`–`:01a9`) → its count byte 1, the first frame
  only, Curse's `tpov_0110:0103` rule; non-zero → row 24 cleared (`root:5712(0x28, 0, 0x18, 0)`) and "Loading...Please
  Wait" (CS:00AD) shown at (0, 24) during the read, cleared again at `:05e2`: Curse's disk-time message, not copied,
  s126 (b); read s160). The Client's explore view keeps a SotSB PIC set to its first frame as on Curse
  (`ExploreScreen.ShownDelays`).
  Engine: `EclMemory.CotabPicturesOn` / `CotabAnimationOn` (the loader sets them, `PorGame.SaveSotsb` writes them;
  before s155 a new game's save wrote $4BFF = 0, now 3 as the program).
- **DS:67F0, a saved game was just loaded**: set by the loader (`tpov_00f8:2a0b`), cleared at start-up and by the new
  game. Readers: the script init `tpov_007d:01b9` (`:02b8`, keeps $4C00–$4C1F and $7F79–$7F82 while set:
  `EclProfile.InitKeepsLoadingFlag`), the area loop (`tpov_0050:3efe`: with DS:67E7 ≠ 3 the view redraw, then DS:67F0
  := 0; `sotsb-party.md` section 4) and the start menu `tpov_00ef:01a1` (`:05ca`: after a load the mode's screen frame is
  drawn only when $4BF2 = 0 or $4C38 ≠ 0, unless DS:8A52 = 9; display).

## Open (sorted G9 s160)

- LoadChar's 0x6D test: 0x6D is the paladin's cures left and 0x114 the paladin level (`sotsb-party.md` section 1, s155); 0x101 = 3 and the 0xEF / 0x6B test still read as bytes (ported as computed, `SotsbSaveGame.LevelTest`; names only, G9 s160).
- Item type 0x49 (the join's bundle): the names of types 0x27 / 0x28 / 0x49 and its other readers (section 2); the split is read (s156); the scroll lists and spend (s157).
- `:04f3` read s160 (the disk gate, machine side); `:09ca` (the icon of a non-NPC): read s157 (`sotsb-party.md` "Icons": the merged head and body recoloured 8 → 0
  before the colour bytes, `CombatArt.SotsbIcon`); stale marker, closed s173.
- The roster stem rule (`root:6a4a`): re-read s160, Curse's (the ten characters DS:0B36 " .*,?/\:;|" removed, `Copy(1, 8)`, UpCase).
- An imported module's recalculation tables: carried (`rules/recalc.json`, above); DS:64DA has no reader; record
  0x11E's name (the routines that read it are ported as computed). Settled G9 s160.
