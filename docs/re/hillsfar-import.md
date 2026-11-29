# Hillsfar → Curse of the Azure Bonds: the program's import (DOS v1.3)

Status: **read from the program and matched byte for byte in DOSBox-X** (s80, 2026-11-29). Twenty-five characters over the
three paths (six DOSBox-X runs) (merged into a Curse `.GUY`, merged into a PoR `.CHA`, new) were added to a party by CotAB v1.3 and saved;
`gbchar_cotab.py verify-hil` and `CotabHillsfarImport` reproduce every saved byte except the stale far pointers and,
for a new character, its random byte; items and effects equal record for record (fixtures and the runs:
`tests/fixtures-private/hillsfar/README.md`). The `.HIL` files came from Hillsfar v1.2 itself (Forgotten Realms
Archives CD). Addresses as in `cotab-por-import.md` (`tpov_NNNN:off` GAME.OVR units of the `cotab13` project, `DS:off`
CotAB's data segment). Prior art read only: talonius `curse-of-the-azure-bonds` `saveload.pas` (`MergeHillsfarRecord`,
LoadChar mode 2); every rule below was checked in the program.

## The `.HIL` file (Hillsfar's character, 188 bytes)

Hillsfar writes its character as `NAME.HIL` in its own folder (its camp menu's save entry); NAME is the name with
spaces dropped, its first 8 characters, upper case (seen: THRENDER GRONE → `THRENDER`, BROTHER SEAN → `BROTHERS`;
other punctuation not tried), which is Curse's own cleaned name (`root:61ea`) for those names. Its four pre-rolled characters ship as `CLERIC.PRE`, `FIGHTER.PRE`, `MAGICUSE.PRE`, `THIEF.PRE`
in the same format (a pre-rolled thief saved unchanged equals `THIEF.PRE`). Hillsfar also writes one through its camp
menu's transfer entry from a PoR `.CHA` or a Curse `.GUY` in its folder (both seen in DOSBox-X: the Curse character's **permanent**
Strength was taken, i.e. the PoR import's Strength slip travels on). Fields Curse reads (names ours):

| Offset | Size | Field | Notes |
|---|---|---|---|
| 0x00 | 4 | header | not read by Curse, not needed by the import |
| 0x04 | 16 | name | C string (NUL-ended); Curse keeps 15 characters |
| 0x14 | 1 | Str | |
| 0x15 | 1 | exceptional Str | |
| 0x16..0x1A | 5 | Int, Wis, Dex, Con, Cha | |
| 0x1B | 1 | | not read by Curse, not needed |
| 0x1C | 1 | alignment | CotAB codes (0 lawful good … 8 chaotic evil) |
| 0x1D | 1 | chime charges | |
| 0x1E | 2 | age | |
| 0x20 | 1 | current HP | |
| 0x21 | 1 | max HP | |
| 0x23 | 1 | wand charges | |
| 0x26 | 1 | flag | nonzero sets the Curse record's script flag 0x192 (DOSBox-X run2 H2); its meaning in Hillsfar is not needed |
| 0x28 | 4 | gold | signed 32-bit |
| 0x2C | 1 | gender | 0 male, 1 female |
| 0x2D | 1 | race | 0 dwarf, 1 elf, 2 gnome, 3 half-elf, 4 halfling, 5 human (Curse adds 1; its 6, half-orc, becomes 7 human) |
| 0x2E | 4 | experience | signed 32-bit |
| 0x35 | 1 | class | low four bits: 1 thief, 2 fighter, 4 magic-user, 8 cleric, or'ed for a multi-class (Hillsfar's transfer of BAKSHI, C/F/MU: 0x0E) |
| 0x86 | 1 | ring charges | |
| 0x87 | 1 | healing potions | |
| 0xB7..0xBA | 4 | class flags | cleric, magic-user, fighter, thief: nonzero = the character has that class (Hillsfar writes small values, 1, 4, 5, 6 seen; Curse tests only zero / nonzero) |

Every other byte is Hillsfar's own: not read by Curse and not needed by the import.

## Where it is offered

Party menu, add-a-character (`tpov_00a7:3648`), Hillsfar: import mode DS:759E = 2. The list (`tpov_00a1:008b`) shows
the save folder's `*.hil` files of exactly **188** bytes (DS:0511 + mode·2), the name read as a 16-byte C string at 4
(DS:0508 + mode), in the folder's order (DOSBox-X: by file name). Unlike modes 0 and 1 there is **no** NPC-flag filter
(the flag offset DS:050B for mode 2, 0x13, is not tested); a name equal to a party member's is left out as in the other
modes. Picking an entry runs LoadChar (`tpov_00a1:22a0`) and the join checks of `cotab-por-import.md`.

## LoadChar in mode 2

The 422-byte record is zero-filled and the `.HIL` read. The program then looks for a character of the same name
(`tpov_00a1:13ae`): every `*.guy` in the save folder, then every `*.cha`, has its first 16 bytes read as a Pascal
string and compared with the Hillsfar name (exact, case-sensitive, 15 characters). On a match it opens **the file named
like the `.HIL`** with that extension (the `.HIL`'s name with `.guy` or `.cha` for `.hil`), not the file that matched:
if that file is missing, the open-with-retry routine `root:5eb7` keeps asking for the save disk (read from code, not run). Hillsfar's
file name and Curse's and PoR's roster names are all cut from the character's name the same way (spaces out, 8
characters), so they normally agree. The manager's folder import stops with a message in that case (the file named like
the `.HIL` does not exist).

### Path 1: merged into a Curse `.GUY`

The `.GUY` is read (its stale item, effect and list pointers cleared) and merged (below). Then one item per nonzero
Hillsfar charge count is made (`tpov_00ed:327f`, added by `tpov_00ed:1690`), in this order, none readied:

| Charges at | Item (type 0x2E; name words 0x2F..0x31) | 0x32 | Weight 0x37 | Count 0x39 | Value 0x3A | 0x3C | 0x3D |
|---|---|---|---|---|---|---|---|
| 0x1D chime | 0x46; 0xA8 0xA7 0x57 | 0 | 0 | 0 | 200 × n | n | 0x1F |
| 0x23 wand | 0x4F; 0xCE 0xA7 0x45 | 1 | 1 | 0 | 350 × n | n | 0x41 |
| 0x86 ring | 0x45; 0xA8 0xA7 0x42 | 0 | 0 | 0 | 200 × n | n | 0x1F |
| 0x87 potions | 0x46; 0xB9 0xA7 0x40 | 0 | 10 × n | 0 | 400 × n | n | 0x3E |

(n = the charge count; every other byte 0, the name cache empty.)

### Path 2: merged into a PoR `.CHA`

The 285-byte PoR record is read and converted exactly as the Pool import converts it (`tpov_00a1:14b3`,
`cotab-por-import.md`; the Strength slip included), then merged. No effect file is read in this mode (the `.spc` read is
Pool mode only), so the PoR character's racial effects are lost (original bug, below). No items.

### Path 3: a new character

With no same-named `.GUY` or `.CHA` the record is built from the Hillsfar one (`tpov_00a1:2a00`…):

- Icon colours 0x145..0x14A := DS:3EC2[k] + (DS:3EC2[k] + 8)·16; AC base 0x124 := 50; THAC0 base 0x73 := 40; status
  0; in play 0x196 := 1; portrait 0x13F, 0x140 := 1; size 0xDE := 1; random byte 0x126 := Random(256); icon order
  0x143 := 10 (the join replaces it); attacks 0x11C := 2; natural dice 0x11E := 1, 0x120 := 2; Str bonus flag 0x125
  := 1; movement 0xE4 := 12.
- Name (15 characters); Str, exceptional Str, Int…Cha into both permanent and current bytes (no clamp to Curse's race
  limits).
- Race 0x74 := Hillsfar race + 1 (6 becomes 7). Icon size 0x144 and racial effects (each `id, 0, 0, 0xFF, 0`): halfling
  1, effect 97; dwarf 1, effects 97, 26, 47; gnome 1, effects 97, 18, 47, 48; elf 2, effect 107; half-elf 2, effect
  124; human 2, none.
- Class 0x75 := DS:051A[class & 0x0F] (Curse's class code; combinations Hillsfar cannot make map to 17).
- Age; class levels from the flags (below); highest level 1; gender 0x119; alignment 0x11B; experience 0x127.
- A magic-user knows spells 11, 18, 19, 21 (record bytes 0x83, 0x8A, 0x8B, 0x8D).
- Silent training (below), then 300 platinum (with the weight check below), then the HP (below).

### The merge (`tpov_00a1:1f35`, paths 1 and 2)

- Each ability, permanent byte compared: if the character's is lower, the Hillsfar value goes into permanent and
  current (Str 0x10/0x11; exceptional Str compares the current 0x1C and sets 0x1C, 0x1D; Int…Cha).
- Experience: the higher (signed 32-bit). Age: the higher.
- Money: if the character's coin value in gold (`tpov_00af:33ae`: (copper·1 + silver·10 + electrum·100 + gold·200 +
  platinum·1000 + 100) / 200, the values at DS:0CA4) is below the Hillsfar gold (signed), coins 0..4 are dropped (each
  count also subtracted from the weight word 0x187 as it stands, 16-bit) and gold / 5 platinum is given (truncated to
  16 bits); gems and jewelry stay. Otherwise the money is unchanged.
- Class levels: cleric 0x109, magic-user 0x10E, fighter 0x10B, thief 0x10F := 1 if the Hillsfar flag is set, else 0.
  Druid, paladin, ranger and monk levels and the class byte 0x75 stay as they were. Highest level 0xE5 := 1.
- Byte 0x26 nonzero: script flag 0x192 := 1.
- Silent training, then the HP.

### Platinum given (`tpov_00ba:021c` with `tpov_00ba:006d`)

The amount is cut so that weight 0x187 + amount stays within the carry allowance (`tpov_00ed:1440`, from current
Str) + 1500 (unsigned 16-bit compare); the weight word grows by what is given. DOSBox-X: DARKSTAR (Str 12, 300
platinum, Hillsfar gold 20000): coins dropped, 1600 platinum instead of 4000.

### Silent training (`tpov_00a7:4d07`, DS:4FE1 = 1, hall mask DS:4FB6→0x550 := 0xFF)

Called until it sets its done flag DS:75A0. Each call: for each class with a level, unless a demi-human limit holds
(the training routine's limits, `cotab-por-import.md` "CotAB legality": tests of the current level for equality, on
current Str and Int), the class can train when the experience needed for the next level (DS:4293 + class·99 +
(level + 1)·4, signed 32-bit) is positive and not above the character's experience. If none can, done. Otherwise
every class that can goes up one level (and if the drain byte 0xE7 is set: 0xE8 −= 0xE8 / 0xE7, 0xE7 −= 1, per class
raised), byte 0x12B := 0, the class recalculation `tpov_00fe:03c6` runs (thief residue 7 as everywhere), and a
magic-user now at level 2, 3, 4 or 5 learns spell 15, then 34 and 10, then 31, then 47 (bytes 0x87; 0x9A, 0x82; 0x97;
0xA7). No cost, no experience change, no class or hall limit, no question. Each level also rolls hit points
(`tpov_00a7:49e0`), but every caller then overwrites them:

### Hit points

Max HP 0x78 := Hillsfar max HP; rolled HP 0x12C := max − the Con bonus per level (`tpov_00a7:45c1`: for each class with
a level below DS:3EBB[class], DS:4281[Con] (signed), plus 1..5 for Con 17..25 when the class byte 0x75 is fighter,
paladin or ranger, doubled for a level-1 ranger); current HP 0x1A4 := Hillsfar current HP.

### After the path

As in every mode: items from `NAME.swg` and effects from `NAME.fx` named after the result's cleaned name (`root:61ea`),
appended; then `tpov_00ed:0c20` and `tpov_00fe:03c6`. The item recalculation with the Hillsfar items (none readied):
item count 0x14C, and the weight word 0x187 = Σ item weight (× count when the count byte is set) + the seven money
words; the rest as with no items. A `.GUY`'s own `.SWG` may hold readied items: the recalculation is then the load
recalculation with items (`cotab-por-import.md` "Recalculation with items", `CotabPorImport.RecalcLoad`, s80 lane K),
which the import calls as LoadChar does. DOSBox-X run5: MATHEW (2 readied of 4), SHARA (4 of 9), TRAVIS (3 of 3)
merged and matched byte for byte. The silent training runs before the items are read, so it sees none.

## Original bugs

| Bug | Program | Manager | Evidence |
|---|---|---|---|
| Items lost | On path 1, the item list's tail pointer is left on the last Hillsfar item's template (a copy went into the list), so when any Hillsfar item was made, the `.SWG` items are chained after the template and lost. | Kept, after the Hillsfar items. | DOSBox-X run2 H2: 4 items written, the `.SWG`'s 2 gone; H6 (no charges): both kept |
| Racial effects lost | Path 2 reads no effect file: a dwarf, gnome, elf, half-elf or halfling PoR character merged loses its racial abilities (path 3 adds them itself). | The PoR character's racial effects (the Pool import's kept set) are kept. | run1 H4 (elf), H6 (dwarf): no `.FX` written |
| Not okay hangs | The training refuses a character whose status is not okay with its message but never sets the done flag, so LoadChar calls it for ever (a dead `.GUY` merge). | Refused with a message. | DOSBox-X: the refusal message stays, keys do nothing |
| Strength slip, thief residue | Path 2's conversion and every class recalculation, as in the Pool import. | Fixed as there. | |
| `.FX` beside a new demi-human | Path 3's racial effects leave the effect list's tail pointer unset; a `NAME.fx` of the same cleaned name is chained to it and lost. | The `.FX` effects are appended. | DOSBox-X run6: a new dwarf with `DWARFX.FX` (effect 18): only the 3 racial effects written |

## Not covered

A `.HIL` whose name matches a `.GUY`/`.CHA` stored under another file name: the disk request above, read from code,
not run (the Add would wait for a disk). Everything else in this file was seen in DOSBox-X: the three paths, the merge,
money, the drain bytes, the demi-human limits of every race Hillsfar has (elf fighter 7/6/5 by Str 18/17/16 in run5),
readied gear, and the bugs above.
