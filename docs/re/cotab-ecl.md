# Curse of the Azure Bonds (DOS v1.3): the ECL VM

Status: **read from the program**. This is the spec behind the VM profile `ecl-cotab-1.3`
(`EclProfiles.Cotab13`, `EclOpcodes.Cotab`, `EclHandlerSet.Cotab`). It places Curse between Pool of Radiance (PoR,
`ecl-format.md`) and Secret of the Silver Blades (SotSB, `survey-sotsb.md` §§3, 8–10). Every fact names its
offset. Anything not read is marked `[?]` (s151: every one in this file is read or settled).

Program: Curse v1.3 (WizardWorks AD&D Collectors Edition vol. 1, 1992). The `cotab13` Ghidra project is described in
its README. "OVR 0xNNNN" is a file offset in v1.3 `GAME.OVR`. `tpov_NNNN:off` is the overlay unit and its offset as
the project names it; `bin/cotabaddr` converts between the two. "DS:NNNN" is the data segment (DGROUP paragraph
0x0ABE). VM addresses are written `$NNNN`.

Two warnings about the tools:
- The decompiler resolves near calls inside unit `tpov_004c` (`push cs; call rel`) to wrong far targets. The reader,
  writer and loader below were read from the disassembly (objdump on `GAME.OVR`).
- Ghidra cannot decompile the character-view reader (its compare chain). It was read from the disassembly as well.

**v1.2.** The ECL files of v1.2 (1989-07, 5.25" 360K, `SOURCES.txt`) are byte-identical to v1.3's (ECL1–ECL6.DAX
compared). Its `GAME.OVR` is 406 bytes shorter and its code sits at other offsets. These parts were compared by a
scratch script over objdump listings of both files, and they match:
- The dispatcher (v1.2 OVR 0x3BEF) dispatches the same 64 opcodes.
- For every opcode, the handler's first call and its operand count are the same.
- The IF-skip chain (v1.2 OVR 0xA1C2) has the same groups and counts.
- The CALL compares and the PROGRAM ids are the same.
- The classifier, the memory writer and reader, and the view reader and writer (v1.2 OVR 0x8929, 0x8F53, 0x9117,
  0x89E5, 0x8D50; v1.3 0x87FB, 0x8E2A, 0x8FEE, 0x88BC, 0x8C27) have the same compare immediates, record offsets and
  stored constants. v1.2 halves $C04D with a `div` where v1.3 uses a shift, with the same result.
  - The classifier's first 48 bytes match v1.3's at v1.2 0x8929 alone; v1.2's writer and reader call 0x8929
    (`push cs; call`). 0x8924 is the end of the routine before it (`mov sp, bp; pop bp; retf 2`).
  - v1.2 0x89F5 and 0x8D59 are each view routine's `sub ax, 0x7C00`, not its start.
- The script init (v1.2 OVR 0x83F0, v1.3 0x82C0) differs only in its data addresses: v1.2's data sits 10 bytes lower.
  (0x83E9 is inside the routine before it.)

The handler bodies beyond their first call were not compared (settled s151: the VM handlers are the ones Curse's engine runs, ported from v1.3 alone; v1.2 is not a target). The survey's v1.2 cells hold for v1.3.

## 1. Script layout

- **Blocks:** 25 blocks in `ECL1–ECL6.DAX`: ids 80–82 / 1–4 / 16, 17, 18, 21 / 32–35, 37 / 48–51, 53 / 64, 66, 67,
  69. Each has the u16 prefix 0x1388 and then the script. There are five vectors `01 01 lo hi`, and the init vector
  (vector 4) is $8014 in all 25.
- **Loader** `tpov_004c:036c` (OVR 0x8444):
  - It clears the 0x1E00-byte script buffer (DS:4FBE) and builds `ECL<d>.DAX` from the disk byte DS:5C08.
  - It reads block v, retrying while the block is shorter than 2 bytes, then copies it from offset 2.
  - The script is **loaded at $8000**, and the area is **$8000–$9DFF** (7,680 bytes).
  - Every script fetch is `buffer + PC − 0x8000` (the operand loader OVR 0x810A, the IF-skip OVR 0xA0AA, the run
    loop OVR 0x3F10).
- **Script init** `tpov_004c:01e8` (OVR 0x82C0), in program order:
  - It clears DS:8B7C, 8B7E, and DS:8B6C / 8B6D (LOADCHAR's removal arms).
  - It sets the $C059 / $C05F colours DS:7602 = 0x41 and DS:7603 = 9, and sets DS:8B81 = 1 (backdrop redraw).
  - It clears DS:8B62–8B63 (the encounter draw) and sets DS:761D = 8.
  - It sets PC = $8000, clears the GOSUB list (DS:760A) and clears the six flags (DS:7612).
  - It sets **$7EE1 = 255, $7ED2 = $7ED3 = 0 and $4BE5 = 0**.
  - It reads the five vectors (DS:4FC3–4FCB).
  - It sets **$4BE6 = 1**, as PoR does (SotSB does not).
  - Unless DS:4FDB is set (a save is being loaded), it clears **$4C00–$4C1F and $7F79–$7F82**.
  - These writes go straight into the area arrays, so no writer case runs. The $4BE6 store does not switch the game
    mode (§4).
- **Run loop** `tpov_003c:3607` (OVR 0x3F10): PC = vector. It dispatches while the stop flag DS:47F8 is 0 **and
  DS:4FE0 is 0** (PROGRAM 3, §5).

## 2. Operands

- The operand loader `tpov_004c:0032` (OVR 0x810A) is PoR's:
  - Types 1, 2, 3 and 0x81 take 2 bytes.
  - Type 0x80 takes a length byte plus packed text (into string slot k, DS:7662 + 256·k).
  - Any other type takes 1 byte.
  - The arrays are: type DS:769F + k, low byte DS:771F + k, high byte DS:76DF + k.
- **Value fetch** `tpov_004c:0168` (OVR 0x8240):
  - Type 0 gives the low byte.
  - Types 1, 3 and 0x80 go through the reader (OVR 0x8FEE) with the address.
  - Types 2 and 0x81 give the raw word (`tpov_004c:06d7`).
- So **the width comes from the address region**, as in PoR and SotSB.

## 3. Memory map

| Range | Cell | Base pointer | Classifier | PoR | SotSB |
|---|---|---|---|---|---|
| $4B00–$4EFF | word (1,024) | DS:4FB2 | region 0 | $4900–$4CFF | same |
| $7C00–$7FFF | word (1,024), character view | DS:4FB6 | region 1 | $6B00–$6EFF | same |
| $7A00–$7BFF | word (512) | DS:4FBA | region 2 | $9700–$98FF | same |
| $8000–$9DFF | byte, the script | DS:4FBE | region 3 | $9900–$B6FF | same |
| anything else | special cells, else residue | none | region 4 | same | same |

- **Classifier** `tpov_004c:0723` (OVR 0x87FB): the bounds above.
- **Reader** `tpov_004c:0f16` (OVR 0x8FEE):
  - Regions 0 and 2 read the cell.
  - Region 1 calls the character view (OVR 0x88BC, §4) and reads the cell when the view has no case.
  - Region 3 reads the byte.
  - Special reads are:
    - $00B1 / $00FB / $00FC give the DS words 7608 / 7604 / 7606. s148: no direct write found in START.EXE or
      GAME.OVR (an indexed store or a block move from a lower base was not ruled out), and no shipped script reads
      $00B1, $00FB or $00FC (all 25 blocks disassembled), so their value never reaches play; the VM reads 0, as for PoR.
    - $033D gives the facing DS:722B.
    - $C04B / $C04C give x / y, sign-extended (DS:7229 / 722A).
    - **$C04D gives facing >> 1 always**, PoR's rule; SotSB gives the raw facing while $4BE6 = 0.
    - $C04E / $C04F give the wall ahead / event byte (DS:722C / 722D).
  - **Unmapped read: stack residue.** The result local is not set for any other address. $035F and $C059 have a case
    that sets no value (residue), as in PoR.
  - **No $4BEA facing case** (SotSB's).
- **Writer** `tpov_004c:0d52` (OVR 0x8E2A):
  - Region 0:
    - $4BFD / $4BFE set the sky redraw flag DS:8B84.
    - A write to **$4BE6** that changes its value copies the mode DS:4FD3 to DS:4FD4 and then sets **DS:4FD3 = 3 for
      a value of 0, else 4**; SotSB always sets 4. Then the cell is stored.
  - Region 1 stores the cell, then runs the view's write cases (OVR 0x8C27, §4).
  - Regions 2 and 3 store the cell (region 3 stores the low byte).
  - Special writes are:
    - $03DE → DS:8B66 (CALL $B200's sound).
    - $00B8 → DS:8B68, $00B9 → DS:8B6A.
    - $00FB, $00FC and $00B1 do nothing.
    - $C04B / $C04C → x / y, plus DS:8B82.
    - $C04D → facing (v mod 4) × 2, plus DS:8B82.
    - $C059 / $C05F → low byte to DS:7602 / 7603, plus DS:8B81.
    - $D022 has a case that does nothing (compare 0xBF68 + 0x10BA), as in PoR.
- **Texts** (type 0x81 read `tpov_004c:1421`, OVR 0x94F9; SAVE's store `tpov_004c:105d`, OVR 0x9135): SotSB's
  rules.
  - $7C00 is the current character's name (at most 15 characters).
  - A word-area text ends at a **0 word**.
  - An empty text stores only the terminator.

## 4. The $7C00 character view (422-byte record)

The reader is OVR 0x88BC; k = address − $7C00. The record is the current character's, at pointer DS:6520. Field names
are from `cotab-character-format.md`. A case that sets no value reads residue. An offset with no case clears the
"handled" byte (OVR 0x8C17), and the reader then reads the cell. **The case offsets are PoR's** (PoR $6B00 + k), with
a few added. SotSB has its own set.

| k | Value (record offset) | k | Value |
|---|---|---|---|
| 0x15 | 0x13 (INT current) | 0xD6 | 0x119 gender (signed) |
| 0x18 | 0x19 (CON current) | 0xD8 | 0x11B alignment (signed) |
| 0x72, 0x73 | 0x74 race, 0x75 class (signed) | 0xE4 | 0x192 AND 1 (script flag) |
| 0x9B | 0xE0 (a saving-throw byte) | 0xF7 | word 0x13C (monster XP) |
| 0xA0 | 0xE5 highest level (signed) | 0xF9 | 0x13E |
| 0xA5–0xAC | 0xEA–0xF1 thief skills (code: 0xE9 + k − 0xA4) | 0x100 | 1 if 0x196 ≠ 0, else 0x80; **0 while DS:8B87 = 1, and the read clears DS:8B87** |
| 0xB8 | 0xF7 npc byte | 0x10C | 0x80 if 0x197 = 0 and 0x198 ≠ 0; 0x81 if 0x197 = 1; else 0 |
| 0xBB–0xC3 (odd) | words 0xFB–0x103 (copper … platinum) | 0x10D | residue (a case with no value) |
| 0xC9 | f × 0x116 + 0x10E (signed bytes) | 0x11B | 0x1A5 current movement |
| 0x2B1, 0x2B4 | the members before the current record (OVR 0x8856; the list length if it is not listed) | 0x2CF | PoR's $6DCF table keyed by 0x1B (CHA current): 3→0, 4→5 … 17→55, 18–25→60, else residue |
| 0x312 | the disk byte DS:5C08 | 0x33E | the cell $7F3E (party size) |

- **f** is `tpov_00fe:13d1`, called through stub 00FE:0052.
  - It is 1 when L > record 0xE6 (signed bytes), else 0.
  - L is `tpov_00fe:1362`: when record 0x74 (race) is 7, the first non-zero of record 0x109–0x10F (record 0x110
    when all seven are 0); otherwise 0.
  - Record 0xE6 is the highest level at a human's class change. f means "the new class has passed the old one", as
    SotSB's twin does: every Curse reader uses it that way (`EclMemory.CotabSecondClassActive`: the casting level,
    turning, doors, the paladin's Heal and Cure). SotSB has six such pairs; Curse has only 0xC9.
- **No case** for 0x19, 0x76, 0xC5, 0xCA–0xD0 or 0x119 (SotSB's), nor for 0x20 (a PoR write case).

The writer is OVR 0x8C27. Each case runs after the cell is stored:

| k | Write |
|---|---|
| 0 | with value 0: DS:8B6D = 1 (arms LOADCHAR's removal) |
| 0x20–0x70 | record byte k − 1 (memorised spells; OVR 0x8C56 computes 0x1E + k − 0x1F) |
| 0xB8 | record 0xF7, v − 0x32 when v > 0xB2 |
| 0xBB–0xC3 (odd) | record words 0xFB–0x103 |
| 0xF7 / 0xF9 | record word 0x13C / byte 0x13E |
| 0x100 | v ≥ 0x80: record 0x196 = 0 and, for v = 0x87, record 0x195 = 7; v = 0: DS:8B6C = 1 (the other arm) |
| 0x10C | 0 / 0x80 / 0x81 → (record 0x197, 0x198) = (0, 0) / (0, 1) / (1, 1) |
| 0x312 | START 05BD:0B0C (root:66dc): DS:5C09 = DS:5C08, DS:5C08 = low byte (**PoR's direct store**; SotSB stores (v + 1) div 2) |
| 0x322 / 0x324 / 0x326 | v > 0x80: wall set v AND 0x7F into slot 1 / 2 / 3 (stub 0116:003E) |

So Curse's view is **PoR's table moved to $7C00 and re-pointed into the 422-byte record**. It uses PoR's two removal
arms (k 0 and 0x100) and PoR's disk store. SotSB keeps the scheme but changes the case set.

## 5. Opcodes

The dispatcher is `tpov_003c:33a2` (OVR 0x3CAB), a compare chain on DS:7619. It covers **0x00–0x40 except 0x1F:
64 opcodes**. 0x1F and ≥ 0x41 fall out of the chain without moving the PC (PoR's hang). "Ops" is the count the
handler loads (`tpov_004c:0032(n)` as its first call). "Skip" is the IF-skip count. "Uses" is decoded instructions over
the 25 blocks.

| Op | Name | Ops | Skip | Handler (OVR) | Curse behaviour, where it differs from PoR | Uses |
|---|---|---|---|---|---|---|
| 00 | EXIT | 0 | 0 | 0x959 | PoR's (selected restored when DS:47FA, DS:8B62–8B63 and 8B7C cleared, GOSUB list freed, text cursor 1/17) | |
| 01, 02 | GOTO, GOSUB | 1 | 1 | 0x9F4, 0xA11 | raw field | |
| 03 | COMPARE | 2 | 2 | 0xA26 | | |
| 04–07 | ADD, SUB, DIV, MUL | 3 | 3 | 0xAA3 | SUB = v2 − v1; DIV also stores the remainder v1 mod v2 straight into **$7F3F** (area offset 0x67E) before the quotient | |
| 08, 09 | RANDOM, SAVE | 2 | 2 | 0xB46, 0xBA4 | SAVE: text store §3 | |
| 0A | LOADCHAR | 1 | 1 | 0xBF2 | member (v AND 0x7F) current when listed; DS:8B87 = 1 when not. Bit 0x80 with DS:8B6C and 8B6D: removal `tpov_00a7:3a25(1, 0)` (below) | |
| 0B | LOADMON | 3 | 3 | 0xD6E | `tpov_003c:0465`, PoR's steps: list cap **63** (DS:47FE < 0x3F); the record from Curse's monster loader `tpov_004c:0442` → `tpov_00a1:329c` (422 bytes, no icon size or colour dice: ADDNPC's loader, `CotabNpcLoader`); count 0 → 1; icon `tpov_012a:01d0(DS:761D, v3)`; icon slot DS:761D into record 0x143; copies push each item / effect node onto their own head, so a copy's lists are the first's reversed (PoR's loop does the same); DS:761D + 1, DS:8B83 = 1 | |
| 0C | SETUPMON | 3 | **3** | 0xCD2 | PoR's mis-skip fixed; `tpov_003c:03c9`: sprite DS:761B, $7EC0 (area 0x580) = v2, picture DS:761C, $7EC1 (0x582) = min(v2, view `tpov_004c:04b4`: 2 while $4BE6 = 0, else squares to a wall, at most 2), draw `tpov_004c:0580` | |
| 0D, 0E | APPROACH, PICTURE | 0, 1 | 0, 1 | 0x113E, 0x117C | APPROACH (`tpov_003c:0835`): $7EC1 > 0 → − 1 and the draw; then DS:4FCD + 1: DS:4FCD is the script PC (the interpreter loop `tpov_003c:3607` fetches each opcode at DS:4FBE + DS:4FCD − 0x8000), so a handler with no operands steps past its own opcode byte (s116). PICTURE (`tpov_003c:0873`, read s93): the head cell is $7EE1 (area offset 0x5C2; 255 = a whole picture, else head + body); a whole picture below 0x78 comes from PIC (`tpov_0110:0103`), 0x78 and up from the big-picture load and draw `tpov_0110:080c` / `:087a` (§5b) | |
| 0F, 10 | INPUTNUM, INPUTSTR | 2 | 2 | 0x1267, 0x12AD | | |
| 11, 12 | PRINT, PRINTCLR | 1 | 1 | 0x1325 | | |
| 13 | RETURN | 0 | 0 | 0x13C1 | **empty stack: EXIT** (calls 0x959) | 268 |
| 14 | CMPAND | 4 | 4 | 0x1415 | | |
| 15 | VMENU | 3+n | 0 | 0x17F2 | count = operand 3 | |
| 16–1B | IF | 0 | 0 | 0x147A | false → IF-skip | |
| 1C | CLRMON | 0 | 0 | 0x1B49 | | |
| 1D | PARTYSTR | 1 | 1 | 0x1BB2 | PoR's sum plus the dual-class levels (§5a) | 2 |
| 1E | CHKPARTY | 6 | 6 | 0x1D5D | selectors s − 0x7FFF = 0x9F / 0xA5–0xAC (§5a); the shipped $7CA5 matches none (engine: view cells fixed) | 1 |
| 1F | none | none | 2 | none | no handler | 0 |
| 20 | NEWECL | 1 | 1 | 0x14F0 | **$4BF2 = the running id byte DS:8B78, before the fetch**; new id = the value's low byte (DS:8B78); load and init, DS:47F8 / 47F9 set | 62 |
| 21, 37 | LOADFILES, LOADPIECES | 3 | 3 | 0x154A | LOADFILES and LOADPIECES (below) | 22, 23 |
| 22 | PSURPRISE | 2 | 2 | 0x1F87 | PoR's, class byte 0x75 | 0 |
| 23 | SURPRISE | 4 | 4 | 0x2027 | PoR's rule (two 1d6: `tpov_00e3:1381(sides 6, count 1)` sums Random(sides) + 1); the result is written through the writer to **$02CB**, which is no cell and no write case, so it is **lost** (as in SotSB) | 0 |
| 24 | COMBAT | 0 | 0 | 0x20ED | `tpov_003c:17e4`, PoR's branches on Curse's cells: no LOADMON (DS:8B83) and no duel (DS:8B70): $7F6C (area 0x6D8) = 1 → 0 and the shop, else $7EE2 (0x5C4) = 1 → 0 and the temple, else the after-combat step; otherwise the view caps $7EC1, the fight `tpov_0057:0100` and the after-combat step, and outdoors ($4BE6 = 0) the big-picture load `tpov_0110:080c(0x79)`, the overland map, after every fight (no DS:72A4 test; it only loads: the fight freed the old copy, and the redraw at the end draws it, §5b; PoR reloads BACPAC / ICON there). The after-combat step: `cotab-after-combat.md`. Last: DS:4FD3 := 3 while $4BE6 = 0, else 4 (straight), $7ECA AND 1, DS:8B62–8B63 and DS:8B7C cleared, redraw `tpov_00ed:2a29` | |
| 25, 26 | ONGOTO, ONGOSUB | 2+n | 0 | 0x23EE | count = operand 2 | |
| 27 | TREASURE | 8 | 8 | 0x24A6 | `ITEM<d>.DAX` | |
| 28 | ROB | 3 | 3 | 0x287F | v3 is the item chance (PoR: v2 twice); money and items as PoR at 0xFB / 0x14D | 10 |
| 29 | ENCMENU | 14 | 14 | 0x29C6 | `tpov_003c:20bd` (decompiled whole beside PoR's 0x2C3E): PoR's routine (start as SETUPMON, texts, menu kinds, the reaction table, the VM writes and both fixed messages the same) with two loop-head changes. (1) The menu helper's animate flag (`:220c`–`:2232`) is DS:8B7C and DS:8B7D as in PoR **and** $4BE6 ≠ 0 (3D, area +0x1CC, `:221e`) **and** DS:72A4 ≠ 0x50 (PIC 80 not the loaded set, `:2226`); Curse's HMENU `:10b4` tests only the two flags. (2) The distance text's clear flag to `root:5178` (`:223b`) is $4BE6 ≠ 0 instead of 1 (still 0 for an empty text): on the overland the text is printed from (1, 17) (DS:65BA / 65BB, `:224f`) over the window without blanking it. Not branches: `root:5178` takes one more word (0 here) than PoR's 0x77F8, and the exit clears row 24 through `tpov_0104:07ee` (`root:4fea(0x28, 0, 0x18, 0)`) for PoR's 0x7E63. `EncounterRules.CotabMenuLook`, `EncounterMenuLook`, `ClientPlayer.ChooseEncounterAction`, `CotabEncounterMenuTests`. Seen in DOSBox-X (s151): on the overland (golden trace `trace_encmenu_overland`, a PRINTCLR then the menu at distance 2) rows 17–18 read "YOU SEE A GROUP OF PEOPLE IN THE NG" / "DISTANCE.OU NOTICE", the cells past the text kept (Client: `ClientPlayer.EncounterText`, `CotabEncounterTextTests`, the same cells); in 3D (`trace_encmenu`: Advance, Advance, Combat at distance 0) the window is cleared and at distance 0 the sprite stays (no close-up during the menu: DS:8B85 = 1, DS:4FD9 = 0 in the states). The animation in 3D (s151, test save: script 1, vector 0 = PICTURE #10 (DS:8B7D := 1); SAVE #255 → $7EE1; SETUPMON #1, #0, #10 (the close-up, DS:8B7C := 1); ENCMENU #1, #0, #10 …): DOSBox-X cycles PIC 10's three frames in the box during the menu (state: DS:8B7C = 1, 8B7D = 1, DS:72A4 = 10), the Client the same three, each 0 pixels apart from DOSBox-X's (`ega_screen.py`, 16 frames 0.25 s apart); without the PICTURE, DS:8B7D = 0 and the frame stands in both. The overland and PIC 80 branches of that flag stay read only (not run in DOSBox-X) | |
| 2A | GETTABLE | 3 | 3 | 0x1748 | | |
| 2B | HMENU | 2+n | 0 | 0x19BD | count = operand 2; its menu is the helper `tpov_004c:17aa` (PoR 0x8B57): an extended key runs the party selection `tpov_00af:32cf` and the list `tpov_00ed:0798`, then the menu again (DOSBox-X s120: End on the press-enter line lights the next member; `ClientPlayer.HorizontalMenu`). PoR's HMENU 0x1E17 calls its helper at 001F:1232 and runs the same way in DOSBox-X (s125, v1.3: End the next member, Left / PgDn / F5 the first, Home the one before). Left and the other arrows pick the first member in both programs; the Client keeps its own arrows there, a standing decision (user s50, `shop-format.md` "Party selection"), not an open item | |
| 2C | PARLEY | 6 | 6 | 0x30C0 | | |
| 2D | CALL | 1 | 1 | 0x382C | raw ids (§6) | 167 |
| 2E | DAMAGE | 5 | 5 | 0x3261 | f bit 0x10 hits a saved creature too; the wipe flag is DS:4FE0 (§5a) | 24 |
| 2F, 30 | AND, OR | 3 | 3 | 0x16D9 | | |
| 31 | SPRITEOFF | 0 | 0 | 0x35BF | | |
| 32 | FINDITEM | 1 | 1 | 0x315F | | |
| 33 | PRINTRET | 0 | 0 | 0x3618 | | |
| 34 | CLOCK | **2** | **1** | 0x35E3 | two plain fetches (low bytes) to `tpov_00b6:03fa(unit = o2, count = o1)`; see below | 2 |
| 35 | SAVETABLE | 3 | 3 | 0x17A6 | | |
| 36 | ADDNPC | 2 | 1 | 0x36D3 | loader only, record 0x126 = id, morale to 0xF7, recalculations; no 0x10E (§5a) | 9 |
| 38 | PROGRAM | 1 | 1 | 0x3A07 | low byte; ids 0, 3, 8 and 9 (§6) | 13 |
| 39 | WHO | 1 | 1 | 0x3688 | | |
| 3A | DELAY | 0 | 0 | 0x3214 | | |
| 3B | SPELL | 3 | 3 | 0x373C | no residue; every member searched; real destinations (§5a) | 2 |
| 3C | PROTECT | 1 | 1 | 0x3B48 | **the copy-protection check**: DS:8B62–8B63 and DS:8B7C cleared; the operand is loaded and **never read**; `tpov_003f:0118` (the translation-wheel question) and a redraw (`tpov_00ed:2a29`). What a wrong answer does: settled s145, the protection is left out (as PoR's code wheel) | 1 |
| 3D | CLEARBOX | 0 | 0 | 0x3641 | `tpov_003c:2d38` (s116; **not PoR's blank**): PC + 1, the 3D layout `root:1466` (rows 1–22 cleared, text window included; frame, column 16, divider row 16, the gold view box), the party list `tpov_00ed:0798` and the position line `:2b66` (each skipped while DS:4FD3 = 3), the loaded set DS:7246's first frame at (3, 3) (`tpov_0110:000a`; a set freed by `:0556` is zeroed, so nothing after a big picture), the position line again, DS:8B88 := 0, DS:8B7A := 1. DS:8B88 is the area loop's "whole layout owed" byte (§7, "The loop's redraw"); DS:8B7A has **no reader** (s122: the Ghidra project lists four references to it, all writes, `tpov_003c:00e4`, `:2d78`, `tpov_0060:04d1`, `:0863`, and its neighbours DS:8B79 / 8B7B are read as bytes only; s117: four writes in GAME.OVR, here, EXIT `tpov_003c:00e4` := 0 and the two inits, none in START). The frame draw `tpov_0110:000a(ptr, flag, col, row)` draws nothing for a nil pointer; else, with $4CFF = 0 and flag 0 the plain copy `root:3347`, otherwise (the flag is 1 here) the recolour `root:3853` while $4CFF ≠ 0 and `root:2c23` unmasked at cell (col − 1, row − 1) + the view blit `root:3548`: the first frame of **whatever set is in DS:7246** (PIC, SPRIT, …) goes to (3, 3) at its own size. No big picture stays (§5b). `CotabPictures.ClearBox`, `ClientPlayer.ClearBoxCotab` (a PIC set's frame is drawn, and since s122 a sprite set's first frame: `ViewPictureKind.SpriteSetFrame`, the stored pixels unmasked with their top-left at the box's corner, as `root:47ba` copies them: it reads the frame's height and width words only. **Seen in DOSBox-X s125** (test save: script 1 at 5,5 facing south, the step vector = SETUPMON 2, 2, 2; HMENU; CLEARBOX; HMENU): the blank box with the set's first, largest frame at its left; against the Client 267 pixels, all the frame's outline (colour 13 in the file, 0 on the screen, as in the masked draw): fixed (`ViewPictures.Draw`), 0 pixels now; `CotabViewRedrawTests.Clearbox_with_a_sprite_up_draws_the_sets_first_frame_with_a_black_outline` holds DOSBox-X's colour counts. The frame draw is ported whole, `CotabPictures.FrameDraw`, equal to the program on 600 emulated calls, `tools/scripts/cotab_framedraw_oracle.py`, `CotabFrameDrawProgramTests`; the two flag bytes of `root:2c23` are pushed as words whose high byte is whatever AH held. s121, all 25 scripts disassembled: the sprite loader `tpov_004c:0580` is called by SETUPMON, APPROACH and ENCMENU only; CLEARBOX is in scripts 80 / 81 (11 town and area entries: `CLEARBOX; NEWECL n`, or `$4BE6 := 1; CLEARBOX; $4BE6 := 0; PICTURE 80`), 82 (three `CLEARBOX; PICTURE`), 4 ($865F `CLEARBOX; NEWECL 80`) and 16 ($9AD5, the first-entry scene called from the init, before any of its encounters). So a set left by an evaded overland encounter can still be loaded at an entry's CLEARBOX, but in every case the next opcode draws the same 88 × 88 box again (the PICTURE, or the new script's view) with no key wait or delay between: the sprite frame is never seen standing. DOSBox-X s121 at script 16's entry: the blank box, as the Client. Not seen in DOSBox-X for that reason; settled s151: the frame is never on screen, so its look cannot matter) | |
| 3E | DUMP | 0 | 0 | 0x3B7A | PC + 1; removal `tpov_00a7:3a25(1, 0)`; the new current character becomes the selected one (DS:47FF); party list redraw | 5 |
| 3F | FIND SPECIAL | 1 | 1 | 0x3BAE | flags cleared; "=" when `tpov_00ed:2345` finds effect v on the current character (the list at record 0xF2, next +5, byte 0 the id), else "≠" | 2 |
| 40 | DESTROY ITEMS | 1 | 1 | 0x3C02 | each member in list order (next +0x189); each item (list +0x14D, next +0x2A) whose byte +0x2E is v goes to `tpov_00ed:159c` (unlinked, freed); then `tpov_00ed:0c20` on the member (item / stat recalculation; read s145 in `tpov_003c:32f9`: on every member, also one that lost nothing; the VM runs `CotabStatRecalc`). The current character is not changed | 13 |

**Removal** `tpov_00a7:3a25(a, b)` (LOADCHAR and DUMP pass (1, 0)): the current record is unlinked (next pointer
+0x189) and freed. When it was the head, the new head becomes current; otherwise its predecessor does. When it was
not listed, nothing happens. With a ≠ 0, `tpov_012a:0156(record 0x143)` runs first: it frees the slot's two combat icon
pictures (the far pointers DS:65F0 / 65F4 + 8 × slot, each only when set; read s148), memory only. With b = 0, $7F3E − 1. This is PoR's rule (`EclPartyRules.RemoveCurrent`); SotSB's twin takes its two flags the
other way round.

The party opcodes run on the attached party in the VM (`EclPartyRules`); §5a lists where Curse differs from PoR.

**IF-skip** `tpov_004c:1fd2` (OVR 0xA0AA): a compare chain; each group calls the operand loader with its count.
Anything else moves the PC one byte.
- Skip 1: 01, 02, 0A, 0E, 11, 12, 1D, 20, 2D, 32, 34, 36, 38, 39, 3C, 3F, 40
- Skip 2: 03, 08, 09, 0F, 10, 1F, 22
- Skip 3: 04–07, 0B, 0C, 21, 28, 2A, 2F, 30, 35, 37, 3B
- Skip 4: 14, 23 · skip 5: 2E · skip 6: 1E, 2C · skip 8: 27 · skip 14: 29

This is SotSB's chain without 0x41. **Mis-skips: 15, 25, 26, 2B (variadic, skip 0), 34 (1 of 2) and 36 (1 of 2).**
No IF in the scripts is followed by one (decoder check, §8).

**LOADFILES** (OVR 0x154A, shared with LOADPIECES):
- All three values are fetched (low bytes), and DS:47FB is set (`EclMemory.FilesLoadedSinceSwitch` on Curse: cleared only by the area loop's start `:3785`, set again there for a loaded game that keeps its script bytes `:3807`; NEWECL does not clear it; read by CALL $2E10 and the script switch's redraw).
- If o1 ≠ 255 / 127 and $4BE6 ≠ 0: $4BC5 = o1, the map is loaded (`tpov_0116:130d`, `GEO<d>`) and $7EC9 = 0.
- **If o3 ≠ 255, $4BE6 = 0 and DS:72A4 ≠ 0x50: `tpov_0110:080c(0x79)`**, PoR's outdoor picture branch: the big-picture
  load only (no draw; §5b). DS:72A4 is the id of the loaded PIC set (0xFF when none): with PIC 80 loaded the overland
  map is not loaded.
- DS:47FD is set.
- **The handler's end** (`tpov_003c:0d8d`, both opcodes; s117): when DS:47FC and DS:47FD are both set (cleared only by
  the area loop's start) and DS:4FD4 = 3 (the mode before the last $4BE6 write was the overland's): with DS:4FD3 ≠ 3
  and DS:8B88 ≠ 0 the 3D layout `root:1466`, the party list `tpov_00ed:0798` and the position line `:2b66` (no view);
  then DS:8B88 := 0 either way. `EclVm.LoadPairEndCotab`, `EclVm.EntryLayoutDrawn` → `AreaLoop.DrawLayout`.

**LOADPIECES** (same handler):
- DS:47FC is set.
- o1 = 127: set 0 into slot 1 (`tpov_0116:1025(1, 0)`).
- Else, with **$4BE7 or $4BE8 = 0**: each slot k gets o_k, and **255** empties it (cache words DS:722E + 4k =
  0xFFFF), so 127 is loaded as a set.
- With both flags ≠ 0: slot 1 gets o1 and slot 3 gets o3, each only when not 255 (a 255 leaves the slot as it is).
  PoR loads block 255 there and fails (original bug, `original-bugs.md`). Curse does not.
- After both ran with DS:4FD4 = 3, a redraw follows (display). PoR's two flags: SotSB's third flag $4BE9 does not
  exist here.

**CLOCK** (OVR 0x35E3) and the clock routine `tpov_00b6:03fa(unit, count)` (Ghidra's order: param_1 = unit, the
last pushed; read s93):
- It copies the clock words **$4BC6–$4BCC** (seven words, straight from the area: DS:4FB2 + cell × 2 + 0x6A00), PoR's
  order: minute segment, minutes, ten minutes, hour, day, month, years elapsed.
- It adds 1 to word unit, count times, each time running the carry `tpov_00b6:0317` (= PoR's 0x240BE): limits at
  DS:3E2C = 10, 10, 6, 24, 30, 12, 256 (PoR's); a year overflow ages every member of the list DS:6524 (record word
  0x76, link 0x189) instead of wrapping.
- It stores the words back and calls the effect timeout `tpov_00b6:001e(unit, count)` (PoR's 0x23DCC on Curse's
  record layout; ledger W).
- The VM passes (amount, unit) to the host (`IEclHost.AdvanceClock`); the game host's `AreaHost` counts the profile's
  clock words (`EclAreaLoopRules.ClockFirstCell`, `GameClock.Advance`) and runs the timeout.


### 5a. Party opcodes on the 422-byte record

The handlers are in `tpov_003c` (OVR = unit offset + 0x909). The list head is DS:6524, the current record DS:6520,
the next pointer +0x189; the party size is the view cell $7F3E (DS:4FB6 + 0x67C). Confirmed by
`tools/scripts/cotab_party_oracle.py`, which runs these handlers (all but ADDNPC) under unicorn
(`CotabPartyProgramTests`).

- **PARTYSTR** (`:12a9`): per member, HP 0x1A4 + 5 × max(AC 0x19A − 60, 0) + 5 × max(THAC0 0x199 − 39, 0) + 8 × M +
  4 × C, div 10, summed into a byte. M = record 0x10E + 0x116 × f and C = 0x109 + 0x111 × f (signed bytes, kept as
  a byte); f is `tpov_00fe:13d1` (§4). PoR has no f terms.
- **CHKPARTY** (`:1454`): the selector is the raw field for a type-1 operand, else its value (as PoR). k = selector
  − 0x7FFF, compared signed: 0 → (0, 0, 0, anyone has effect v2, `tpov_00ed:2345`); 0xA5–0xAC → min, max, sum div
  count of thief skill k − 0xA5 (record 0xEA–0xF1); 0x9F → the same of record 0x1A5 (movement); anything else writes
  nothing. The view cells of those fields ($7CA5–$7CAC, $7D1B) never match, so the one shipped use (ECL4 block 32,
  `CHKPARTY [$7CA5]`, the pick-pocket check) writes nothing. Fixed in the engine (`original-bugs.md`): the view cells
  also select their fields ($7CA5 + i thief skill i, $7D1B movement), as PoR's $6BA7 / $6C1B do.
- **PSURPRISE** (`:167e`): PoR's at class byte 0x75.
- **ROB** (`:1f76`): v1, v2, v3 fetched in order. r = (100 − v2) / 100.0 as a Real; v1 = 0 the current record, else
  every member: `tpov_004c:1def` sets each money word 0xFB–0x107 to Trunc(w × r) (`EclPartyRules.RobMoney`, the RTL's
  Real multiply, PoR's 0x9196 too), then `tpov_004c:1f1c` drops items with chance v3 (PoR's rule at 0x14D / item
  +0x37).
- **DAMAGE** (`:2958`): PoR's rule (dice `tpov_00e3:1381`, save `:12f1` at 0x186 / 0xDF + type, to-hit `:11dd` at
  0x19A, hit `tpov_004c:2200` → `tpov_00ed:23d5`), with two differences. In the three save forms, f bit 0x10 means a
  creature that saves is hit as well (the save is still rolled). At the end DS:4FE0 = 1 when no list member has 0x196
  set, else 0 (PoR sets DS:49FF); when set, the window clears (`root:1330`), the text cursor goes to (2, 2) (DS:65BA / 65BB),
  `root:5178` prints the unit's constant at OVR 0x3222 (`Msg.PartyKilled`) in window (1, 1)–(0x26, 0x16) colour 10, and
  the program waits 3,000 ms (`root:868c`); every DAMAGE then ends with the press-enter line (`root:561a`). The host
  sees this as `IEclHost.DamageEnd(partyKilled)`. The effect trigger `tpov_00e3:0414` is PoR's compare chain with Curse's
  lists, each id run through `tpov_4a5b:027a`: class 12 = 8, 9, 0x0A, 0x11, 0x14, 0x21, 0x24, 0x2D, 0x2E, 0x31, 0x3D,
  0x6F, 0x7D, 0x61, 0x32, 0x36 (PoR's 0x5A dropped); class 16 = 0x19, 0x47, 0x25, 0x2F, 0x30, 0x59, 4. Curse's handler
  table is built by `tpov_0064:2ad8` at DS:6FC4 (far pointers through the unit stubs, 4 bytes per id from id 1; 139
  of ids 1–147 set, 90 = 0x5A not): each id has the routine paired with PoR's handler of the same number
  (`cotab-routine-ledger.md`). Of the 23 ids above, 15 are PoR's code on Curse's record offsets; the rest
  (`EffectHandlers.Cotab`, set by the VM for `ecl-cotab-1.3`; `EffectHandlers.Cotab.cs`):
  - 4 (`tpov_0064:015f`, new): the current character's 0x14B bit 0 → attack roll − 7.
  - 20 Resist Fire (`:0480`) and 25 Invisibility (`:06c6`): only when not run for a removal (first argument 0); 25
    takes the 4 off only when the current character lacks 0x18 (PoR: always).
  - 37 Blink (`:0b80`): combat record (+0x18D) byte 3 **equal to 0** (PoR: above 0) → no target, attack roll 0xFF.
    Byte 3 is the initiative here as in PoR (read s125): the end of actions `tpov_00ed:27e4` zeroes it (+3, +0, +7,
    +6), the fight's Cast `tpov_008d:276d` takes the casting delay from it, the round's start rolls it. So Curse's
    blinker cannot be chosen once its actions are over for the round (PoR's test is the other way round: before it
    has acted).
  - 47 (`:1153`): other creature from combat record +0x0A; the current character of type 2 or 10 and size (AND 0x7F)
    2 → − 4 (PoR: type 1 and the giant names). 48 (`:11a2`): type 1 and size 2 → − 4 (PoR: two names).
  - 50 (`:1212`, new): element bit 1 → save + 2; else bit 0 and DS:6FC2 = 0 → damage × 2. 54 (`:1243`, new; PoR's
    54 is empty): bit 0 → save + 2; else bit 1 and DS:5D0B = 0 → damage × 2 (fixed to DS:6FC2: `original-bugs.md`).
  - DS:6FC2 is the last saving throw's result (`tpov_00e3:12f1`: 1 at its start and while it runs the class-12
    trigger, 0 on a natural 1, 1 on a 20, else roll ≥ the save byte); `EffectCells.SaveSucceeded`.
  The other classes' lists (1–0x17) are in `cotab-fight.md` "Trigger lists" (`EffectHandlers.CotabClasses`, read s104
  and matched on every class 0–255 by `cotab_moves_oracle.py`): the engine runs them all; class 0 and classes above
  0x17 have no list in the program and run nothing.
- **ADDNPC** (`:2dca`; with a full party the engine writes nothing, `original-bugs.md`): `tpov_00a1:357d(v1)`: with $7F3E (word) < 8, a 0x1A6-byte record is loaded by `tpov_00a1:329c`
  (the monster loader, `CotabNpcLoader`: block v1 of `MON<DS:5C08>CHA.DAX`, 0x1A6 bytes copied, the far pointers
  0xF2, 0xF4, 0x14D, 0x14F, 0x189–0x190 zeroed; then with DS:5D0A = 1 the same block of `SPC` as a chain of 9-byte
  effects and of `ITM` as a chain of 0x3F-byte items, each link zeroed, a missing file or block giving none; DS:5D0A =
  0 and the keyboard buffer drained (`0000:6952`). A missing `CHA` block shows a message (`0000:561a`) and halts
  (`0000:6700`). All 81 shipped records are 422 bytes; a shorter block or a partial last chain record would read heap
  bytes (stack/heap leftovers; settled s151, rule (b); zeros in the port), record 0x126 = v1, and `tpov_00a1:360a` appends it, makes it current, sets icon slot 0x143
  to the lowest of 0–7 no member uses (a member's slot counts when it is in the set at `tpov_00a1:35ea`, {0..7}), adds 1 to $7F3E and runs `tpov_00fe:03c6` when its 0xF7 ≥ 0x80; then its combat
  icon is loaded (`tpov_012a:01d0(0x143, v1, "CPIC")`: CPIC<DS:5C08> block v1 into the slot, recoloured DS:0B20 → DS:0B30, both the identity, so no colour changes; `IEclHost.LoadNpcIcon`, s130). Then, added or not, the current record gets 0xF7 = (v2 div 2) OR 0x80,
  `tpov_00ed:0c20` runs on it and the party list is redrawn (`tpov_00ed:0798`: names, AC and HP colours through
  `:0933`, `:09ba`, `:18a2`; nothing when DS:4FD3 = 3; display only, `IEclHost.ShowPartyList`). `:03c6` runs before
  any `:0c20`, so it sees the loaded record's readied-item pointers 0x151–0x184: 0 in every shipped `MON` record (no
  equipment). The wiring is `CotabVmHooks.Attach` (GoldBox.Characters). No random draws, no portrait rolls, no
  0x10E write and no level stats (all PoR's).
- **SPELL** (`:2e33`): "found" starts false (PoR leaves it to stack residue). Members in order until a match:
  i = 1..101 compares record 0x1E + i with v1 (slot 0 never; past the 84 slots up to 0x83). d1 = i, or 255 when
  i > 100; d2 = the members passed without a match (the last member's index when none matched). Both destinations
  are the raw fields (`tpov_004c:06d7`), not PoR's low bytes.

### 5b. PICTURE and the big pictures (`tpov_003c:0873`, `tpov_0110`; read s112)

Curse keeps two picture stores: the **PIC set** DS:7246 (count byte, then 8-byte frame entries; file name DS:7292,
id **DS:72A4**) and the **big picture** DS:72A6 (one far pointer; id **DS:72AA**). Both ids are 0xFF after the start-up
(`tpov_0060:0054`, OVR writes at `:04fe` / `:0521`) and the new-game init (`tpov_0060:06e5`, `:0890` / `:08b3`).

- **Free the PIC set** `tpov_0110:0556`: every frame freed, the set zeroed, DS:7292 := 0, **DS:72A4 := 0xFF**.
- **PIC load** `tpov_0110:0103(set, flag, id, name)`: unless the name and id are the ones loaded (DS:7292, DS:72A4)
  or id = 0xFF: (pictures on DS:4FD8: a load line at row 24, display only) the set freed (`:0556`), DS:7292 := name,
  **DS:72A4 := id**, the block read from `<name><disk>` and its frames built (XOR deltas against the first). A
  missing block shows the load-error line (`root:561a`, display only) and leaves the set empty. Callers: PICTURE,
  SETUPMON's draw `tpov_004c:0580` (PIC / SPRIT), the camp `tpov_009d:242b` (keeps DS:72A4 in DS:72A5 and loads it
  back at its end), the redraw `tpov_00ed:2a29` (mode 2: PIC 29, mode 6: PIC 1) and `tpov_00ac:0b79` (PROGRAM 8).
- **Big-picture load** `tpov_0110:080c(n)`: the PIC set is freed first (**so DS:72A4 := 0xFF**), then, only when
  DS:72AA ≠ n, `BIGPIC<d>` block n (d = the disk byte DS:5C08; name `bigpic` at OVR 0x3DEAB) is read into DS:72A6
  (`root:2371`: the old picture freed first) and **DS:72AA := n**. It draws nothing.
- **Big-picture draw** `tpov_0110:087a`: `root:1582` (the full window `root:1330`: rows 1–22 cleared, frame row 0,
  columns 0 and 39, row 23, then the divider row 16 from DS:0B78) and the picture DS:72A6 at cell (1, 1), pixel (8, 8)
  (`root:3347`; the shipped big pictures are 304 × 120, so they fill cells 1–38 × 1–15). No party list, view box or
  position line.
- The fight's start (`tpov_005d:1c3b`) frees DS:72A6 and sets **DS:72AA := 0xFF** (the big picture's memory goes to
  the fight), so the load after an outdoor fight reads the block again.

**PICTURE** (`tpov_003c:0873`), v = operand 1, the head cell $7EE1 (area 0x5C2):

1. v = 255: when (DS:4FD4 ≠ 4 or DS:4FD3 = 4) and (DS:8B7C ≠ 0 or DS:8B7F ≠ 0): DS:759A := 1, the view redraw
   `tpov_010d:00ba`, DS:8B7C := 0, DS:8B7F := 0, DS:8B7D := 1. Then DS:8B62 := 0, DS:8B63 := 0.
2. Else DS:8B63 := 1, DS:8B7C := 1, and:
   - $7EE1 = 255, v < 0x78: DS:8B7D := 1, PIC v loaded (`:0103`, name `PIC`) and its first frame drawn at cell (3, 3)
     (`tpov_0110:000a(…, 1, 3, 3)`), also over a big picture;
   - $7EE1 = 255, v ≥ 0x78: DS:8B7D := 1, **the big-picture load (v) and draw**, DS:759A := 0;
   - $7EE1 ≠ 255: head + body (`tpov_004c:0543(v, head)`, PoR's 0x79E4).

**A big picture in a 3D script** (s116): the only one in the shipped scripts is ECL2 block 4 $84C8 (PICTURE 120, the dream after the Fire Knives), followed by four PRINTCLR pages through HMENU key waits (L9664), CLEARBOX and NEWECL 80, with no view redraw between, so the 3D view is never drawn over it. A view redraw `:00ba` in 3D would draw the view alone (`tpov_0116:0820`: the 88 × 88 view) and leave the big picture's other cells; CLEARBOX draws the whole 3D layout (table, opcode 3D), so no cells are left. Script 80's town entry (L85D8: $4BE6 := 1, CLEARBOX, $4BE6 := 0, PICTURE 80) takes the same path on every town: DOSBox-X s116 (save at script 80, `--cell 0x4C9C=1`, Return: Shadowdale's menu) shows the 3D layout with the gold box, PIC 80 in it, the party list and position line; the Client matches cell for cell (before, it left the overland up with PIC 80 over it). **A 3D view redraw over a big picture** (s117): `tpov_010d:00ba` in 3D calls `tpov_0116:0820`, which draws the backdrop, the walls and the blit `root:3548` inside the view's 88 × 88 pixels only; the picture's other cells stay, with no box, list or frame until a layout draw (CLEARBOX, `tpov_00ed:2a29`, the load pair's end). DOSBox-X (test save `cotab_test_save.py … B --script 1 --pos 7,13,2 --code 0x9D00=0E007800 --vector 0=0x9D00`: vector 0 is PICTURE 120; load B, Begin, Up, Right): BIGPIC 120 in the full window with the corridor at pixel (24, 24) over it and the position line on row 15 (cells 17–38 cleared), the same after the turn. Ported: `BigPictureDraw.ViewOver` (`CotabPictures.ViewRedraw`, `AreaLoop.Redraw` and the turn's draw), `ExploreScreen.DrawBigPictureLayout`; the Client's screen is the same pixel for pixel after the step and after the turn (its help lines on rows 20–22 apart).

**The view redraw** `tpov_010d:00ba` (decompiled whole s125; its 3D test is the word $4BE6 alone, no view mode byte:
`AreaLoop.Draws3D` with `EclAreaLoopRules.ViewModeDraws3D` false; with DS:4FE0 set it reads, stores and draws nothing,
the sky DS:7224 and the event byte DS:722D included: `RedrawSkippedOnLeaveArea`, `AreaLoop.Redraw`, the switch's redraw
and CALL $2E10's sky store; `CotabBackdropTests.TheRedrawDoesNothingWhileTheLeaveAreaFlagIsSet`): DS:72A4 = 0x50 → DS:759A := 0. Then, unless DS:4FE0 (the party left / was
destroyed): outdoors ($4BE6 = 0) **the big-picture draw when DS:759A ≠ 0**; in 3D the view (`tpov_0116:0820`). Last
DS:759A := 0. The redraw `tpov_00ed:2a29` sets DS:759A := 1 first, and its mode 3 (outdoors) calls `:00ba` only when
DS:72A4 ≠ 0x50; mode 1 with DS:72A4 = 0x50 draws PIC 80's first frame at (3, 3) instead of the head and body (the shops and temples of the overland towns, scripts 80 and 81; it stays up afterwards; Client since s233, `CotabPictures.VenueShowsPicture`). **0x50 is PIC 80
(`PIC1` block 80)**: while it is the loaded PIC, the outdoor redraws leave the screen alone (the start menu's Begin
`tpov_00a7:01cc`, PROGRAM 0 `tpov_003c:30fe`, the encounter loop `tpov_003c:20bd` and LOADFILES test it too).

**The encounter draw** `tpov_004c:0580`(state DS:8B62, distance, picture, sprite) (SETUPMON, APPROACH, the encounter
loop; read s114, `EncounterHost.DrawCotab`). With no close-up up (DS:8B63 = 0): a sprite up → DS:759A := 1 and the
view redraw `:00ba`; none up → when the area map is on (DS:7228) it is turned off with the same redraw, then **only in
3D** ($4BE6 ≠ 0) the `SPRIT` set of the sprite is loaded (`:0103`, flag 1; DS:72A4 := sprite), DS:8B62 := 1, DS:8B7F
:= 1. Then the set is drawn at distance + 1 (`tpov_0110:074d`) **only while DS:4FD3 = 4**. So outdoors nothing is
loaded or drawn and the big picture stays (PoR's 0x7A21 draws a sprite at slot 2 on the overland). The close-up:
when (DS:8B63 = 0 or DS:8B86 ≠ $7EE1), distance 0, DS:4FD3 = 4 and (DS:8B85 = 0 or DS:4FD9 ≠ 0; PoR's DS:84E9 /
49F6 matched by use, settled s151; **DS:4FD9 is never stored**, s151: its one reference in START.EXE + GAME.OVR is this read (the bytes D9 4F occur once, `tpov_004c:064a`), no address constant of DS:4FC0–4FD9 is passed to a block move, a var parameter or a file read (the save reads DS:4FD3 / 4FD4 one byte each), no indexed store has a displacement within 256 bytes below it, `record-writes` finds no overlapping store; it lies in the uninitialised data (BSS, DS:4800 on: root_bss:07d9), which the System init `root:8f70` does not clear, and DOSBox-X reads 0 there inside ENCMENU at distance 0 after a full boot (`trace_encmenu` states; the sprite stays, no close-up). So the menu never shows the close-up; 0 is taken as the value, rule (b) for a cell nothing writes): DS:8B86 := $7EE1, DS:8B7C := 1; $7EE1 = 255 → the `PIC` set (DS:72A4 := picture) and its first
frame at (3, 3); else head + body `:0543` and DS:8B7D := 0; DS:8B63 := 1. Unlike PoR a different head redraws the
close-up while one is up.

**The PIC set's name** DS:7292: `:0103` skips the load only when both the name and the id match; `:0556` frees any set
(also a caller's own) and always writes DS:7292 := "" and DS:72A4 := 0xFF. **The camp** `tpov_009d:242b`: DS:729B :=
DS:7292, DS:72A5 := DS:72A4, DS:4FD3 := 2, the redraw (mode 2: `PIC` 29 loaded); at its end, when the first three
characters of DS:729B are `PIC` (constant `:2427`), `:0103(DS:7246, 0, DS:72A5, DS:729B)` loads it back (a kept 0xFF
loads nothing); a kept sprite or an empty name is not loaded back, DS:72A4 stays 29. The redraw `tpov_00ed:2a29`
**mode 6** (the loot screens `tpov_0045:0dfc` / `:0f2e` / `:10c3`) loads `PIC` 1 into DS:72A4. Mode 1 draws PIC 80's
first frame when DS:72A4 = 0x50, else HEAD / BODY DS:4FDF / 4FDE (`tpov_0110:05d8`: ids DS:7288 / 728D, not DS:72A4).

**The end game** `tpov_00ac:111c` (PROGRAM 8, read s114; `CotabEndGame`): DS:4FD4 := DS:4FD3, DS:4FD3 := 7. The
texts are the unit's Pascal constants (GAME.OVR offset = 0x265C6 − 0xC87 + unit offset), flowed through `root:5178`
into (1, 17)–(38, 22) colour 10, the first of each page clearing the window:
1. page `:0c87`, `:0cb6`, `:0ceb`, `:0d21`; the key line `root:561a` (`:0d5b`, colour 13, one key; row 24 not cleared);
2. page `:0d76`…`:0e15`; `tpov_00ac:0b79(1, 0x4A, 3, 3)`; key line, `tpov_0104:07ee` (row 24 cleared);
3. page `:0e4f`…`:0ef2`; `0b79(1, 0x4B, 3, 3)`; key line, clear;
4. page `:0eff`…`:0f95`; $4CFF (area 0x3FE) := 1, `0b79(byte((10 − DS:4FC2) × 2), 0x4D, 3, 3)`, $4CFF := 0 (its
   readers below); HEAD / BODY 0x41 loaded (`tpov_0110:05d8(0x41, 0x41)`) and drawn at (3, 3) (`:06dc(1, 3, 3)`);
5. page `:0f9b`…`:102a`; key line, clear; **BIGPIC 0x7A** loaded and drawn (`tpov_0110:080c` / `:087a`);
6. page `:104e`…`:10f4`; `tpov_00ac:09f4` until a key (DS:4AFA), read s115 (`CotabEndBursts.Launch`): each pass
   draws Random(10000) and only a 0 fires a burst: DS:4AFB..4AFD := 1 (`root:aa42`), DS:4B0B := Random(2) + 1 groups
   (1–2), each Random(5) + 2 (2–6) into DS:4AFB + i, speeds DS:4B03 := Random(20) + 35 and DS:4B05 := −(Random(5) + 50);
   the rocket's path `:085e(0, 60, …)` from (0x41, 0x41) worked out without drawing (positions × 32, 60 steps, each
   `root:868c(15)`) to its top, the burst set-up `:00b8` there (40 sparks × 3 groups; Turbo Pascal Real trigonometry,
   colours by DS:5000), the path again drawn `:085e(1, 60, …)` (the rocket in colour Random(7) + 8 while DS:4B01 is
   9–64) and `:079b` (the picture put
   back under every spark). **The key is polled only after a burst** (`:0b45`–`:0b5d`: KeyPressed `root:86eb`, then
   ReadKey `root:86fd` into DS:4AFA), so a key waits for the end of the next burst. An extended key (arrows, function
   keys) reads as 0 with its scan code kept in DS:8CBF: the loop goes on and the poll after one more burst reads the
   scan code and ends it (`original-bugs.md`, "An arrow key ends the fireworks a burst late"; the Client ends on
   every key at the next poll). Seen in DOSBox-X (s120): Up pressed 0.7 s after a burst, the next burst ran
   0.6–2.3 s after the key, one more 3.6–5.3 s after it, and the screen went with that one's end; the Client, Up
   pressed 0.6 s into a burst, left at that burst's end 1.0 s later.

   **The drawing is ported** (s116, `CotabFireworks` with the screen behind `IFireworksScreen`; the Client's
   `CotabFireworksSurface` lays the written pixels over BIGPIC 122): the pixel calls `:0000` / `:0030` (INT 10h
   AH = 0Ch / 0Dh through `Intr` `root:813b`), the flash `:0068`, the set-up `:00b8` (Turbo Pascal Real maths), the
   path `:085e` and the spark steps `:04f7` / `:079b`, matched call for call with the program under unicorn
   (`tools/scripts/cotab_endgame_oracle.py`, `CotabFireworksProgramTests`).

   **The pace** (s117, s120). The unit calls Delay (`root:868c`) in two places only: the rocket's path `:0957`
   (15 ms a step, 60 steps, in both the worked-out and the drawn run) and the flash `:0081` / `:00a6` (1 ms). The
   empty passes, `:00b8` and the spark steps have no Delay: they run at the machine's speed. Instruction counts
   under unicorn (12 bursts, 483 spark steps): 43 per empty pass (about 10,000 passes between bursts), 986,860 for
   `:00b8`, a spark step 16,738 + 34 per pixel call (rms 131); a burst makes about 14,300 pixel calls in about
   40 spark steps. **Decided (user, s119): the fireworks keep the pace of DOSBox-X at 3000 cycles**
   (`docs/decisions.md`): the Client plays the counts at 3000 instructions per millisecond
   (`CotabFireworks.MachineTime`) and the Delay calls as they are. A pixel call is 115 instructions in three parts (s125): 34 of the caller's loop (counted), 68 of `Intr`
   `root:813b` (counted under unicorn with an IRET as the handler, `cotab_endgame_oracle.py GAMEDIR --intr`: 39 up
   to its far return into the vector, 29 after the handler), and 13 that DOSBox-X charges for its own INT 10h (its
   BIOS stub and the time it takes for the video ports: the emulator's, not the program's, so measured: 81 for
   `Intr` and the BIOS together is the value that gives the recorded pace below; s117 had 71). Why the s122 count
   ran astray: `Intr` builds the handler's return frame from its own code segment and the fixed offset 0x45 (PUSHF,
   PUSH CS, PUSH 0x45, then a far return into the vector read from 0000:4·n; no code is patched), so it must be
   entered as 0813:000B, the Dos unit's segment; called as 0000:813B the handler returns to 0000:0045.
   `CotabFireworks.PixelCallerInstructions` / `IntrInstructions` / `BiosCallInstructions`; the pace is unchanged.

   Recorded at 60 frames a second, 150 s each, timed by script from the rocket's first drawn pixel (s120;
   DOSBox-X `MACHINE=ega`, 3000 cycles, nothing else running):

   | | DOSBox-X | counted (400 bursts) | Client |
   |---|---|---|---|
   | bursts | 48 | | 49 |
   | a burst every | 3.08 s (2.87–3.53; s117: 3.05 s) | 3.05 s | 3.04 s (2.82–3.58) |
   | the rocket drawn | 0.91 s | 0.91 s | 0.90 s |
   | sparks on the screen | 0.73 s (0.42–0.90) | 0.77 s with the last steps, whose sparks have left the picture | 0.72 s (0.52–0.87) |
   | nothing drawn before the rocket | 1.42 s | | 1.39 s |

   The frame between bursts is the same in both: 0 of 64,000 pixels differ (320 × 200 EGA colour numbers, the first
   and the last quiet frame of each recording), apart from the rocket's stray pixel at (66, 63) while its colour is
   not the picture's (`original-bugs.md`). A 60 frames a second grab cannot count the spark steps (about 19 ms
   each; the program's sparks are off the screen for part of every step). The Client shows the end of each step and
   takes a pause's overrun off the next ones (its pauses end on its own frames; without that a step took two frames
   and a burst came every 3.30 s, s120). The flash (palette register 9 showing colour 15's value for the 1 ms
   Delay, seen in DOSBox-X on a frame now and then) is drawn since s122: the register's colour shows as the other
   on the next drawn frame, one frame only (`CotabFireworksSurface.Palette` / `Overlay`,
   `CotabFireworksFlashTests`; a picture shorter than a frame lasts one Client update);
then DS:4FD3 := DS:4FD4 and the redraw `tpov_00ed:2a29`. `0b79(loops, pic, x, y)` loads `PIC` block pic into a set
on its own stack (`:0103`, so DS:72A4 := pic and DS:7292 := `PIC`), draws its frames in turn at (x, y), each until
the clock has moved **more than** (DS:4FC2 + 3) × its delay hundredths (`:0c11`–`:0c4c`, the longint multiply
`root:9982`, jg / ja; PoR's end-game rule, `CotabEndGame.AnimationTime`; the loop is a do-while, so 0 loops (speed 10's
spirit) stops after one draw) (`root:5668`), counts a pass each time it wraps past the last frame and
stops after `loops` passes (the last frame stays); then frees that set (`:0556`: DS:72A4 := 0xFF, DS:7292 := ""; the
frames of DS:7246 stay allocated). Seen in DOSBox-X (below).

**Seen in DOSBox-X, s122** (save E of `plan-done.md` "Done s120", `MACHINE=ega`; one `fight_frames.py` grab with
Return at each key line; times from the Return that ends page 3 to page 5's key line):

| | DOSBox-X 3000 cycles | DOSBox-X 20000 cycles | Client |
|---|---|---|---|
| pages 2 and 3, Return to key line | 6.0 s, 4.9 s | 3.0 s, 2.6 s | 5.9 s, 4.7 s |
| pages 4 and 5 (the spirit) | 14.5 s | 2.3 s | 6.1 s (s122); 15.3 s since s124 (measured s125, before that session's fixes) |
| the spirit's picture changing | 10.2 s, a change every 0.82 s | 1.5 s, every 0.12 s | 0.64 s, every frame (s122); 9.84 s, every 0.82 s since s124 |

`PIC` block 0x4D has one frame with delay 0, so `0b79`'s test "more than 0 hundredths" passes at the next change of
the DOS clock and the loop's length is its own work: each of the 12 passes (speed 4) draws the frame again through
the $4CFF recolour, about 0.82 s of machine time at 3000 cycles (2.4 million instructions; it scales with the cycle
count, which a clock wait would not). The Client drew a pass on every frame of its own. The earlier "35 s" was the
key recipe's allowance, not a measurement. **Built s124** (user, s123: the 3000-cycle pace, as the fireworks'):
each pass is one recoloured draw held `CotabEndGame.SpiritPassTime` = 0.82 s (`CotabEndScreens.Animate` /
`FrameHold`; `CotabRecolouredPicture.Stepped` recolours once per pass, not once per Client frame), 12 passes at
speed 4 = 9.84 s (`CotabPictureFrameCallTests.The_spirit_holds_each_recoloured_pass_for_the_draws_time`; the
Client's 15.3 s is the s122 figure plus the difference).

**Timed again, s125** (the same save and grab on both sides, speed 4; phases split by which part of the screen
changes: text rows 16–22, the picture's 88 × 88, row 24):

| | DOSBox-X 3000 cycles | Client (s125) |
|---|---|---|
| page text typed (213, 172, 152, 175 characters) | 2.55, 2.05, 1.82, 2.09 s = 12.0 ms a character | 2.51, 2.04, 1.80, 2.08 s (16.5 ms a character before s125) |
| "LOADING...PLEASE WAIT" on row 24 (the set's load) | 1.60 s (0x4A), 1.12 s (0x4B), 0.26 s (0x4D) | not shown, no time |
| 0x4A: first frame, then each change | 0.06, 0.20, 0.22, 0.17, 0.23, 0.22 s; key line 0.67 s later | 0.04, 0.21, 0.22, 0.17, 0.22, 0.22 s; 0.72 s |
| 0x4B | 0.05, 0.22, 0.20, 0.05 s; key line 1.07 s later | 0.05, 0.22, 0.22, 0.05 s; 1.10 s |
| the spirit: picture as loaded, then 12 redder ones | every 0.83 s (9.94 s), the last 0.23 s before the HEAD / BODY | every 0.82 s (9.83 s), 0.03 s |
| Return to key line: page 2, page 3, pages 4 and 5 | 6.0, 4.8, 14.5 s | 4.3, 3.7, 13.8 s (the loads' time apart) |

What the run settled, and what was built:
- **The order of a pass**: `0b79` draws the frame as loaded once before its loop (`:0bd6`, `root:2c23` / `:3548`), and
  each pass recolours first and then puts the frame on the screen (`tpov_0110:000a`), so the screen shows the plain
  picture during the first pass and the n-times recoloured one from the end of pass n; the 12th shows as the loop
  ends (red pixels of the 88 × 88 box, both sides: 4109 as loaded, 7622 / 7636 at the end). The Client showed each
  one a pass early and never the plain picture; `CotabEndScreens.Animate` now waits, then draws.
- **The first frame of an animation**: the loop's clock is read before the set is loaded (`:0b8c`), so by the first
  test the first frame's hold is over and the second frame follows after two draws, 0.05–0.06 s (the Client held it
  its (speed + 3) × delay: 0.36 s and 0.21 s). **Settled s127** (rule b): `0b79` reads the clock once before
  the load (`:0b8c`: `local_4c := root:5668()`, then `tpov_0110:0103`, the `:0bd6` draw and the loop, whose test is
  "now − local_4c > (speed + 3) × delay"; `local_4c` moves only when a frame changes), so the first frame shows for
  max(two draws, hold − load time): the 0.05 s is the load's 1.6 s / 1.1 s eating the whole hold, machine time. The
  Client loads in no time and gives the first frame its whole hold as the routine would on such a machine (0.36 s
  and 0.21 s at speed 4; `CotabEndGame.FirstFrameTime` is gone, `CotabEndScreens.Animate`). The table's Client
  figures for 0x4A / 0x4B first frames (0.04, 0.05 s) are s125's.
- **Typing**: `root:50ae`'s Delay(speed × 3 ms) is 12 ms a character at speed 4 in DOSBox-X, as read. The Client gave
  every such delay a whole 60 Hz frame (16.5 ms a character, every text of the game); `PacedPause` takes a pause's
  overrun off the next ones (`ClientPlayer.TypeDelay`, the fight's and the party menu's too; `PacedPauseTests`).
- **Zero loops** (speed 10, which no menu gives: Slower stops at 9): the pass counter is a byte compared after the
  count, and a delay-0 frame's test passes on the first draw, so the spirit would run 256 passes, not one
  (`Animate`; not seen in DOSBox-X).
- Not built: the loads' time with "LOADING...PLEASE WAIT" on row 24 (machine time: disk and unpacking), as for
  every other load in the Client.

The menu wait's recoloured draws under a script's own $4CFF (scripts 4, 18, 34, 51): see "$4CFF" below.
The animations 0x4A and 0x4B (delays above 0) keep step: a frame every 0.21 s on both sides.

**The fireworks' end on a plain key** (the same run): space pressed 9.1 s after the Return that starts page 6; the
burst in flight ended 0.8 s later and the screen went with it, back to the start menu: no extra burst, unlike an
extended key.

**$4CFF** (area word 0x3FE, set by the program only around the spirit's `0b79`, and by four scripts before a PICTURE, the bonds fading: 4 $83E6 and 51 $8415 store 1, 18 $95E5 and 34 $8365 store 255; s122, script 51 in DOSBox-X: PIC 55 all light red by the time its page stands, the Client the same since `ClientPlayer.ShowPicture` starts the recolour on a non-zero cell and `MenuEnded` clears it; read s115 by a byte search of GAME.OVR for
`ES:[DI + 0x3FE]`): the PIC frame draw `tpov_0110:000a` with $4CFF ≠ 0 recolours the frame first,
`root:3853(frame, 1, 0, DS:0AAA, DS:0A9A)`: colour i (DS:0A9A = 0..15) becomes DS:0AAA[i] = 0C 0C 0C 0C 04 05 06 07 0C
0C 0A 0C 0C 0C 0E 0C (`CotabEndGame.SpiritRecolour`: all but 4–7, 10 and 14 to light red), each pixel only when
Random(4) = 0 (the argument 1; so the generator moves per matching pixel), then draws through the buffer
(`root:2c23`, `:3548`) instead of `root:3347`. The menu wait `tpov_0104:03d8` animates the loaded PIC while $4CFF ≠ 0
(`:0511`), steps its frame on every pass instead of by the delay (`:058a`) and clears $4CFF when a key is taken
(`:07b7`). **Paced, s125** (DOSBox-X EGA at 3000 cycles; a save on script 51 whose vector 4 is $8415, grabbed
from Begin): PICTURE's own draw recolours once (PIC 55 has 4281 light red pixels of 7744 as stored, 5113 as first
shown), the page's menu line comes 0.69 s later, and from then the wait shows a redder picture every 0.82–0.83 s
(5760, 6215, 6602, 6891, 7101 … 7740 after 25 passes, all 7744 after 30): nothing but the pass's own work paces
it, the recoloured draw of an 88 × 88 frame, the spirit's `CotabEndGame.SpiritPassTime`. The four pictures (14, 19,
33, 55) have one frame each. The Client recoloured once per frame of its own (all red within a second); now once
at PICTURE and once per 0.82 s while the menu waits (`ClientPlayer.ShowPicture` / `MenuAsked`,
`CotabRecolouredPicture.StartPasses`; Xvfb: a change every 0.82 s, 7744 after 30;
`CotabViewRedrawTests.A_scripts_own_4CFF_recolours_its_picture_once_per_pass_until_the_menu_key`). **A set of
several frames under $4CFF, s127** (no shipped script has one). The pass, `tpov_0104:0522`–`:05ac`, read again: while
$4CFF ≠ 0 (or the caller's flag) and DS:7247 ≠ 0 it draws frame DS:7247 through `tpov_0110:000a` (which recolours
that frame's own pixels in place, then draws them), and then steps DS:7247, wrapping to 1 past the count DS:7246,
when the frame's delay has run **or $4CFF ≠ 0**: so under $4CFF every pass shows the next frame and each frame is
recoloured only on its own passes. DOSBox-X (EGA, 3000 cycles; save B = `cotab_test_save.py cg cg/SAVE B --script 1
--pos 7,13,2 --map 1 --vector 4=0x9D80 --code 0x9D80=09000101ff4c 0e000a <script 51's HMENU at $9BAE, 35 bytes> 00`:
SAVE #1, [$4CFF]; PICTURE #10 (three frames); the press-Return menu; grabbed from Begin): light red pixels in the
picture box 3268 as first shown (frame 1), then 0.82–0.83 s apart 4168 (frame 1 again), 3241 (2), 3257 (3), 4885,
4210, 4231, 5480, 4964, 4982, 5871 … The Client stepped the frames by their delays and recoloured whichever was up
at a pass; now `CotabRecolouredPicture.PassFrame` gives the pass's frame and each frame keeps its own count of
recolours (`ViewPictures.Draw`); Xvfb on the same save: a frame every 0.82 s, 3225, 4909, 4257, 4214, 5465, 5001,
4909, 5872 … (its own generator). After the menu's key the last pass's frame stays. Test
`CotabViewRedrawTests.A_set_of_several_frames_under_4CFF_shows_a_frame_a_pass_each_recoloured_on_its_own_passes`.
**A later menu over the same set, s137** (no shipped script has one either). The recolour works on the frames' own
pixels, and the passes and the delays step the one index DS:7247, so a later menu with $4CFF = 0 animates the set
by its delays from the frame after the last pass's, each frame as red as its own passes left it, no redder. DOSBox-X
(save H = save B with the HMENU twice, `… 0e000a <HMENU> <HMENU> 00`; Return 14 s after Begin): the key is taken
at the end of the pass in flight (that pass's frame drawn recoloured once more, 0.7 s after the press: machine time,
rule (b)); 0.04 s later the second menu's first pass draws the next frame, then 0.20–0.24 s apart (PIC 10's delays
2, 2, 2) frames 2, 3, 1 … at 5926, 5958, 6455 light red pixels, unchanged over 25 s. The Client froze the last
pass's frame and animated nothing; now `CotabRecolouredPicture.TakeHandoff` gives the delays' animation
(`PictureAnimation.Resume`) the shown frame and the index; Xvfb on save H: the next frame at once, then every
0.22 s, 6232, 6625, 6449 unchanged. Test
`CotabViewRedrawTests.A_later_menu_animates_the_recoloured_set_by_its_delays_from_the_passes_index`.

**The opening's arm picture** (s121; save A: Load, Begin, Return for page 2 with PICTURE 10, Return for the
corridor). PIC 10 has three frames; the menu wait plays them as PoR's does (`tpov_0104:0522`–`:05ac`: the frame drawn
on every pass through `tpov_0110:000a`, the next frame once GetTime `root:5668` has moved by the frame's delay dword
× 10 centiseconds, the clock restarted by every menu call). DOSBox-X (EGA, 10000 cycles) and the Client, the window
grabbed as fast as the X server gives it for 6 s: each frame holds 0.20–0.25 s on both (delay 2: 4 timer ticks), in
the same order; each of the three frames is the same on both, 0 pixels apart (the "36 pixels in 14 cells" of s120
were two different frames of the loop: the pairs are 23–30 pixels in 10–13 cells apart). After the second Return
both show the corridor, 0 pixels apart outside the Client's help lines (text rows 20–22; during the pages its key
hints on rows 12–13, 536 pixels in 19 cells). Nothing to fix.

**The overland marker** (`tpov_0109`): in the horizontal menu routine `tpov_0104:03d8`, while DS:4FD3 = 3, DS:72AA =
0x79 and DS:72A4 ≠ 0x50, an 8 × 8 cell of colour 15 (DS:8C90, filled 0xFF at the start-up) blinks at column
DS:0A4A[$4CA1], row DS:0A6A[$4CA1] (in cells; `:0005` reads the index, area word 0x342 = $4CA1). Before the menu's
loop it is drawn and erased at once (`:002e` keeps the 8 × 8 cell under it in DS:65E4 and draws, `:005d` puts the kept
cell back); then from the time T at the menu's start (`root:5668`, hundredths of a second from the DOS clock) it is
drawn at T + 30 and erased at T + 80, and again every 80 (on 0.5 s, off 0.3 s; disassembly OVR `:0458`–`:0478`,
`:04e5`–`:050a`, `:0780`–`:07a7`). A chosen key erases it before the menu returns (`:07d1`). Scripts 80 and 81 set
$4CA1 by GETTABLE from their own tables (values 0x08–0x1F, 0xFF marks "none" and is tested first); the program's two
tables have 32 entries each. DOSBox-X s112 (save B at script 80, $4CA1 = 0): the marker at cell (4, 15), white about
five frames in eight. DS:65E4 is also the scratch cell of the frame-symbol draw `tpov_019c:0171`, so a symbol drawn
while the marker is up would be put back in its place at the erase; no menu was seen doing it (settled s151: no caller draws a symbol while the marker is up).

## 6. CALL and PROGRAM ids

**CALL** (OVR 0x382C) compares the raw field − 0x7FFF. The raw values are:

| Raw id | Effect |
|---|---|
| $2E10 | `tpov_003c:2f3e` (read whole s117): event byte read again (DS:722D, `tpov_0116:07a5`); when DS:47FB and a redraw flag (DS:8B7C, 8B7F, 8B81, 8B82, 8B84) are set: DS:759A := 1, the view redraw `tpov_010d:00ba`, the position line `tpov_00ed:2b66`, the five flags cleared (DS:8B7D, DS:8B62 / 8B63 untouched), wall ahead read again (`tpov_0116:06a2`). PoR's $2C90 in shape. **This is what takes a script's picture down**: save A's opening (script 1 $8014: LOADFILES, LOADPIECES, CALL $2E10, page 1, PICTURE 10, page 2, GOTO $9CB0 → PRINTCLR, CALL $2E10, EXIT) ends with the corridor in DOSBox-X; the Client left the arm up (the call was PoR's $2C90 only): `EncounterHost.Call` (`CallRedrawCotab`), s117 |
| $8000 / $8001 | `tpov_004c:1b9a(1)` / `(0)`: PoR's routine on Curse's record (PoR `tpov_002b:1a6f(1/0)`, mirror duel / solo fight; compared s148: the same code with Curse's offsets, link +0x189, in play +0x196, +0x197 / +0x198 = 1, +0xF7 = 0xB2, icon +0x143 from DS:761D, items +0x14D, effects +0xF2 cleared, DS:8B70 := 1, area word 0x5CC := the argument, the copy named by the string at GAME.OVR 0x9C6D, `Duel.CopyName`). No Curse script calls either (§8); `EncounterHost.SetUpDuel` |
| $B200 | sound by $03DE: 10 → DS:25C4, anything else (8 included) → DS:25C2 (PoR's $BA03 plays nothing for other values; `tpov_003c:2feb`). The Client played nothing for it until s151 (`ClientPlayer.Call`, `CallCotabSound`) |
| $C01E | one square forward (`tpov_004c:1b01`), as PoR's, then **DS:8B82 := 1** (s122; PoR's sets no redraw flag), so the next $2E10 redraws the view and the position line (script 67's walk in DOSBox-X). The step itself draws nothing: the window shows the old square until that redraw. **Script 33's walk paced, s127** (`$8113`, per square: on a new facing CALL $2E10 and DELAY; then CALL $C01E, CALL $B200, DELAY, CALL $B200, CALL $2E10, DELAY; DOSBox-X EGA at 3000 cycles against the Client, save G of the s125 walks, `fight_frames.py grab` from Begin with one key list `Up, Return, Return, Return` on sleeps, the view box's changes timed from the Return that starts the walk): DOSBox-X +0.52, +0.91, +0.49, +0.92, +0.92, +0.91 s, the page's menu line +0.82 (5.49 s in all); the Client +0.43, +0.42, +0.83, +0.42, +0.83, +0.84, +1.25 (5.02 s): the same six views, but each step's view came at the CALL $C01E, one DELAY (0.4 s at speed 4) before the program's. Now the Client keeps the window's view from CALL $C01E to the next routine that draws it (`IEncounterServices.ViewKept`, `ClientPlayer.ViewKept` / `ViewHeld`): +0.44, +0.83, +0.42, +0.83, +0.83, +0.84, +0.83 (5.02 s). The DELAYs are equal on both sides; the 0.07–0.09 s more per view in DOSBox-X is its redraw (machine time). Test `CotabViewRedrawTests.The_view_stays_after_a_scripts_step_until_its_redraw`. PoR's $C01E waits too (s130, DOSBox-X EGA 10000 cycles, `por_test_saves.py GAME C=step-call`: save A at 15,4 W, the step's vector 0 is CALL $C01E, PRINTCLR, a one-word HMENU; Load C, Up): under the menu the view box is the old square's (0 pixels changed) and the position line still reads 15,4; after the key the area loop's redraw draws 14,4 (1936 pixels; the step from there is refused by the wall). PoR's call sets no redraw flag, so its next CALL $2C90 does not redraw either; the area loop's redraw, a turn, the switch's redraw or an interface does. The Client now keeps the view in both games (`EncounterHost.Call`; `PorScriptSwitchViewTests.The_view_stays_after_a_scripts_step_until_the_area_loops_redraw`) |
| $C018 | wall ahead read again, **only while $4BE6 = 0** (PoR: while the view mode is 1), as SotSB |
| $6803 | read whole s124 (`tpov_003c:2f23`'s last branch): the PIC set's frame DS:7247 (1-based; far pointer at DS:7244 + 8 × DS:7247) drawn at (3, 3) through `tpov_0110:000a(frame, 1, 3, 3)` (so recoloured while $4CFF ≠ 0), DS:7247 + 1, back to 1 when above the count DS:7246, then `root:57f9` = Delay(DS:4FC2 × 100) ms. No test of the count or of what the screen shows. **With no set loaded** (read s125): the free `tpov_0110:0556` releases each frame (`root:3f4c`, which also stores nil) and then zeroes the whole 66-byte table (`root:aa42(0, 0x42, set)`: count DS:7246 = 0, index DS:7247 = 0, eight nil pointers), and `000a` returns at once on a nil pointer; so a call draws nothing, leaves the index at 1 (0 or 1 + 1 against count 0) and still takes the hold. The first call after a free uses entry 0, which is not a frame: its pointer is the word DS:7244 (the segment of the third sky picture, loaded at start-up by `tpov_0060:0660` `root:2371(&DS:7242, …, 0xFC)`) over the word DS:7246 (count and index, 0), a non-nil 0000:segment, so the program draws whatever low memory holds there (machine memory; `original-bugs.md`). **Run, s127** (DOSBox-X EGA, 3000 cycles; test saves on script 1 at 7,13 whose vector 4 is `CALL [$6803]` (`2d 01 03 68`) and script 51's press-Return HMENU, or the HMENU alone; Load, Begin, grabbed): with the call the whole 320 × 200 screen, frame and start menu included, is overwritten from 2.2 s after Begin for 2.45 s (a change on every refresh, 148 in a row) with black and scattered white dashes, no menu line follows and a Return 5 s later changes nothing (the same save without the call shows the menu line at once and goes on at the Return): the draw runs over the screen with what it reads as a frame and the program does not come back from it (hung or crashed; not traced further, rule (c)). Only script 82 (the demo) calls $6803, eleven times after its PICTURE 29, so no shipped script reaches either case. The frees: the script switch `tpov_003c:3677`, the fight's start `tpov_005d:1c3b`, `tpov_0099:0b80`, the big picture load `tpov_0110:080c`, and a load of another set (`:0103`). Client: nothing drawn, a picture left undrawn stays so, the hold taken (`ClientPlayer.Call`; `CotabPictureFrameCallTests.The_call_with_no_set_loaded_draws_nothing_and_still_holds`). Built s124: `ClientPlayer.Call` (the step, then the hold, chained), `PictureAnimation.CallStep` / `Shown` (the frame drawn stays up while the index is one further; a menu's pass draws the current one). The demo's camp page (script 82 $81E2–$820A, **eleven** calls, not twelve: 44 bytes) steps PIC 29's four frames every 0.9 s (`CotabPictureFrameCallTests`; `cotab-start-menu.md` §1) |

The scripts use $2E10, $6803, $B200 and $C01E (decoder, §8).

**PROGRAM** (OVR 0x3A07) first restores the selected character (DS:47FA, as PoR), then compares the operand's
**low byte**:

| Id | Effect |
|---|---|
| 0 | `tpov_00a7:0000` and `:01cc` (the start menu on the running game, read s120 / s122: `cotab-start-menu.md` §3 and §7; `ClientPlayer.CotabHall`); then, when DS:72A4 ≠ 0x50 and $4BE6 = 0, a redraw |
| 3 | **DS:4FE0 = 1, then EXIT**. While DS:4FE0 is set the run loop dispatches nothing, so every later vector run in the switch, the camp or the area loop does nothing; the area loop (OVR 0x4061, below) then ends and clears it; the main program then starts a new game at its start menu (§7 "After the area loop"). VM: `EclVm.LeaveArea` |
| 8 | end game: the end sequence `tpov_00ac:111c` (§5b "The end game"), DS:8B89 := 1 (read only by the hall's training `tpov_00a7:4d07` at `:4d65` / `:5486`: no gold check, no 1,000 fee, as the debug flag DS:75A1; cleared by the inits `tpov_0060:0566` / `:08e5`; `EclMemory.EndGameTrainFree`), $4CFD = 255 and $7EA8 = 255; for each member record 0x1A4 = record 0x78 (HP to max), 0x195 = 0, 0x196 = 1; the start menu's `tpov_00a7:01cc`, a question (`tpov_0104:11e4`) and, on Y, the save (`tpov_00a1:3f5e`) (the question is the constant `tpov_003c:30db`, GAME.OVR 0x39E4, through `tpov_0104:11e4(0xF, 10, 0xD, …)`; the Client runs `CotabEndGame.Finish`, the hall, the question and the slot menu after the pages, and the VM's own `Finish` is then skipped); then **the program ends**: START 0x6700 plays a sound, restores the interrupt vector the copy protection hooked and halts (START 0x9059, the run-time library's exit). VM: the run ends, `EclVm.GameEnded` |
| 9 | camp: PC saved, `tpov_003c:3094` (vector 2, the camp menu `tpov_009d:242b`, vector 3 when a rest was interrupted, redraw), PC restored, **then EXIT, always** (no guard cell like SotSB's $4C38) |

Any other id loads its operand and does nothing. The scripts use 0, 3, 8 and 9.

## 7. Save, start and the area loop

- **Save writer** `tpov_00a1:3f5e` (OVR 0x1F68F). Before the write, $4BFC = DS:4FC2, $4BFF = DS:4FD7 × 2 + DS:4FD8,
  and $7F12 = the disk byte. The file then holds, in order:

| Offset | Size | Content |
|---|---|---|
| 0 | 1 | disk byte DS:5C08 |
| 1 | 2048 | $4B00–$4EFF |
| 2049 | 2048 | $7C00–$7FFF |
| 4097 | 1024 | $7A00–$7BFF |
| 5121 | 7680 | **the script area** |
| 12801 | 5 | position DS:7229 (x, y, facing, wall ahead, event byte) |
| 12806 | 1 + 1 | mode bytes DS:4FD4, DS:4FD3 |
| 12808 | 12 | wall-set slots 1–3, two words each |
| 12820 | 1 | party count |
| 12821 | 8 × 41 | member file names |

  The total is **13,149 bytes**, the size of the shipped `SAVGAMA.DAT` (party count 6 at 12820). This is SotSB's
  layout with the script inserted after the word areas.
  The writer's steps (slot, disk space, the member files `tpov_00a1:0dfc`, the roster erase `tpov_00a1:0c90`,
  DS:5D0B = 1) and its engine port `CotabSaveGame.Build`, matched with DOS Curse's saves: `cotab-start-menu.md` §5.
- **Loading a save**: DS:4FDB (set by Load) keeps the init from clearing $4C00–$4C1F and $7F79–$7F82. The init does
  not clear it (PoR's does): the area loop clears it after the first vector 4 and the script switch that may follow.
  So a NEWECL in the loaded game's vector 4, and every init in that switch, keep the cells (`EclVm.RunLoadedGame`).
  On the game host (`PorGame.FromCotabSave`): `CotabSaveGame.ApplyTo` (the memory, the members, the script), the map
  and wall sets `CotabSaveGame.Load` names, then `RunLoadedGame`; ADDNPC goes to `CotabNpcLoader` (no rolls), the
  recalculations to `CotabVmHooks` (needs Curse's program, the Client's `--cotab DIR`), the roster erase
  not followed (the roster keeps every character, s193). Checked: for save A
  and the nine fixture saves B–J the host runs the same instructions as the bare VM the golden traces confirm
  (`CotabGameHostTests`). PoR's load routines that read PoR cells (`ReloadSavedMap`, `LoadRecovery`, `RunLoadedEntry`'s
  interface draws) are not run on Curse memory.
- **Area loop** `tpov_003c:3758` (OVR 0x4061), read whole. The VM's entry is `EclVm.RunAreaEntry` (called by
  `RunLoadedGame`), driven by the profile's `EclAreaLoopRules` (`EclProfile.AreaLoop`):
  - **Entry**: DS:4FD3 = 4, then 3 when $4BE6 = 0 (straight stores, DS:4FD4 untouched; `EntryGameModes`).
  - The script id is $4BF2 (its low byte goes to DS:8B78). If the word is 0 (a new game), the loop starts **script
    1** after calling `tpov_00ed:0798` on the current character (the party list redrawn, display only), or **script 82** when DS:4FD5 is set (no such
    call; `NewGameScript`, `NewGameAlternateScript`, `EclVm.NewGameAlternate`). DS:4FD5 is the **demo** flag: START
    (`root:0130`–`0340`) sets it when the title menu (Play / Demo, `tpov_0104:03d8` with the time-out key D,
    DS:72B0 = 3000, DS:72B4 = 'D') answers D; the demo skips the code-wheel check `tpov_003f:0118` and the start menu
    `tpov_00a7:01cc`, uses disk 1 (DS:5C08) and DS:4FC2 = 9. After the area loop the menu comes back (time-out 1000):
    D runs the demo again, another key clears the flag and starts the real game after the code-wheel check. The
    new-game init `tpov_0060:0054` clears it.
  - It **reloads the script by id unless a save is being loaded** (DS:4FDB = 0 or $4BF2 = 0). With DS:4FDB ≠ 0 and
    $4BF2 ≠ 0 it sets DS:47FB = 1 (display) and keeps the saved bytes. The shipped save A starts script 1 from disk 2.
  - It runs the init and vector 4 (DS:4FCB). With DS:4FD5 set nothing more runs: no $4BF2 write, no switch, DS:4FDB
    left set, then `tpov_00a7:3a25(1, 1)` until the party list DS:6524 is empty. `tpov_00a7:3a25(p1, p2)` removes the
    current member DS:6520: p1 ≠ 0 frees its icon slot first (`tpov_012a:0156`, record 0x143); the head goes with the
    next member current, another member with its predecessor current (a current not in the list: nothing); the
    record is freed; p2 = 0 counts $7F3E down (DUMP passes (1, 0)); a null current becomes the head. Modelled
    (`EclVm.RunAreaEntry`, `EclPartyRules.RemoveCurrent(countDown: false)`). Otherwise: without a
    NEWECL $4BF2 = DS:8B78; with one, the script switch. Then **the loop's redraw** (`:3852`–`:3876`, s117) when
    DS:4FD3 ≠ 3 and DS:4FDB ≠ 0 (a loaded game): with DS:8B88 = 1 the redraw `tpov_00ed:2a29` (mode 4: `root:1466`,
    the view redraw, the party list, the position line, DS:8B88 := 0); then DS:759A := 1 and the view redraw
    `tpov_010d:00ba`; and DS:4FDB = 0. **DS:8B88**: the loop's start sets 1, then 0 when the script word $4BF2 is 0
    (`:378a` / `:37a5`); CLEARBOX, `tpov_00ed:2a29` mode 4 (`:2afa`) and the LOADFILES / LOADPIECES handler's end
    clear it; read here and by that handler's end only. The start also clears DS:47FA–47FD and DS:8B7E and sets
    DS:47FB = 1 for a loaded game with $4BF2 ≠ 0 (the script bytes kept). The shipped save A has $4BF2 = 0: script 1
    is loaded as a new game's, DS:8B88 = 0, so its entry ends with the view redraw alone (the picture came down in
    vector 4's last CALL $2E10, §6). A save with $4BF2 ≠ 0 gets the whole layout (test save B of §5b: no opening
    text, the layout and view at once, as the Client). `EclVm.EntryRedraw` (`EclAreaLoopRules.EntryRedraw`,
    `EclMemory.EntryLayoutDue`), `PorGame.RunCotabBegin`; `CotabAreaLoopTests`, `CotabStartMenuTests`
    (`Save_As_opening_ends_with_the_view_drawn_over_the_arm_picture`).
  - **Command loop** (OVR 0x4184–0x4302), while DS:4FE0 = 0 (`EclVm.RunStepCommand`, `RunLookCommand`):
    1. The top-of-loop command read (`tpov_0099:08df`; `0099:002A`) sets the selected character and, while no
       switch is pending (DS:47F9 = 0), $4BF2 = DS:8B78 (`CommandReadWritesScriptId`, `EclVm.CommandRead(true)`).
       The read itself (`tpov_0099:08df`, read whole): $7EC9 (area 0x592) = 0; with DS:4FD3 = 4 it loops on the
       Area / Cast / View / Encamp / Search / Look menu until a key ends it. A (area view, only when globals 0x1F6,
       the cell $4BFB, is 0, else a message; the position line `tpov_00ed:2b66` drops its "x,y " by the same
       cell: `EclAreaLoopRules.NoAreaMapCell`, s121) toggles DS:7228 and redraws; C casts (`tpov_009d:04d5`) when the current record's
       0x195 is 0; V views (`tpov_00af:0b70`); E ends the read (camp, above); S: $7ECA xor 1; L: $7ECA or 2,
       `tpov_00b6:03fa(2, 1)`, DS:4FCD = DS:4FC5, ends the read. Extended keys: up (0x48) runs `tpov_0099:0765` and
       ends the read (the forward step); down / left / right turn the facing DS:722B by 4 / 6 / 2 (mod 8), recompute
       DS:722C (`tpov_0116:06a2`) and redraw (left and right with the step sound DS:25C2). Any other key goes to
       `tpov_00af:32cf` (selection) and `tpov_00ed:0798` on the current character. Each pass ends with
       `tpov_00ed:2b66`. The key returned is the last one read.
       **Return, ',' and '.'** (s121): the menu is `tpov_0104:03d8(flag, 0, 1, 15, 10, 13, words, "")`. With a
       colour argument non-zero the routine takes Return: it answers the lit word's hotkey (the letter of entry
       DS:72AE in the word string; 0x0D only when that letter is 0), so the read runs the lit word as if its letter
       was typed. ',' and '.' move DS:72AE one word back / on, wrapping, redraw the line and read on. DOSBox-X
       (save A, Load, Begin, Return ×2 for the opening; AREA is lit): Return shows the area map, Return again the
       view; '.' '.' Return opens View's page. So a third Return after the opening is the area map, not a page.
       PoR's routine 0x2CC8C differs in the Return branch only: it answers 0x0D, which its command read 0x17254
       matches with no word; ',' / '.' are the same. Confirmed in DOSBox-X on PoR (s122; the test copy of
       `por_dosbox_game.py`, EGA, 10000 cycles, Return, L, A; AREA lit at 15,4 W): '.' '.' lights CAST, then VIEW;
       ',' ×3 goes back over AREA and wraps to LOOK; Return leaves LOOK lit and runs nothing (the same with CAST
       lit: no page, the clock stands). The Client does the same
       (`PorCommandLineTests`, s124: no difference found).
       **The lit word after a Load** (s122): Curse's Load comes back to the start menu and the game starts with
       Begin, so the load menu's slot index never reaches the command line: the start menu's read leaves DS:72AE on
       1, and the first command line has AREA lit (a fight that starts at once: MOVE) whatever slot was loaded.
       DOSBox-X: slot D of A–D (s121) and slot D of A, D (s122, a fight from vector 4: MOVE lit). The only stores of
       a constant to DS:72AE in GAME.OVR (byte search): 1 in the command read (`:09b4`, `:09c4`, `:09dd`), in the
       menu routine when the cell is past the last word (`tpov_0104:0433`), `:0691`, `:0eef`, `tpov_0060:0535`,
       `:08cc`, `tpov_009d:04ec`, `:0972`, `:2557`–`:25a3`; 2 in the yes/no `tpov_0104:11fd` and `tpov_0057:0515`; 0
       in `tpov_0048:0287`. The Client's `--save` start seeded the cell with the slot's place among the saves, as
       PoR's Load does (it enters the game from the load menu): slot D of four opened with ENCAMP lit. Now 0 on
       Curse (`ExploreScreen.SaveStartIndex`, test `CotabCommandLineTests.A_save_start_on_curse_opens_on_the_first_word`).
       **The writer of the 1** (read s125, `xrefs` on DS:72AE: 13 stores of a constant, the menu routine's own
       stores and no other): the start menu's read is `tpov_0104:03d8(…, 0, 1, 0, 0, 13, DS:052A, prompt)` with
       the thirteen one-letter words "C D M T H V A R L S B E J" and no colours (no word is lit). A typed letter
       stores its word's number in the cell (`:0718`, the search from `:06fe`): L leaves 9, B leaves **11**. So
       the start menu does not leave 1: Begin leaves 11, and the first menu read after it stores the 1, at the
       routine's entry (`:0426`–`:0433`: the cell above the word count goes to 1), because the command line has
       six words and a fight's menu fewer than eleven. The Client does the same: `Highlight.Chosen(entry)` at the
       start menu's hotkey (`PartyMenuFlow.Cotab.cs`) and `MenuHighlight.Start(count)` at every menu.
       Client: `ExploreScreen.LitCommand` (Confirm on a Curse module's 3D line; the pad's A too) and
       `MoveLitWord` (both games); `CotabCommandLineTests`, `PlayTests.Return_on_the_command_line_…`.
       **Outside mode 4 the read takes no key** (s125): the menu loop runs only while DS:4FD3 = 4; in any other
       mode the routine falls through and returns its key byte, an uninitialised local (never E in play: "The
       key byte outside mode 4" below). So in mode 3 the command loop runs pass after pass with no key: vector 0,
       no step, the redraw (nothing unless DS:759A asks for the big picture), vector 1: the overland script 80
       lives there (its vector 1 is the travel menu). DOSBox-X (test script 98, below): the page of its vector 0
       came back after every key. `EclAreaLoopRules.CommandLineGameMode`, `AreaLoop.ReadsNoKey`,
       `AreaCommand.Pass`, `ExploreScreen.RunPass`.
       **The text window's clear** (`:0b35`, s125): on its way out (after the key that ended it, or at once
       outside mode 4) the read clears cells (1, 17)–(38, 22) (`root:17fd`) when DS:8B80 = 0 and sets DS:8B80 = 1.
       DS:8B80 is cleared by PRINT / PRINTCLR (`tpov_003c:0a2b`), VMENU (`:0ef0`) and ENCMENU (`:20c9`) and has no
       other reference: text a script printed goes at the next Up, E or L, not at a turn, A, S, C or V. The Client
       clears on those keys and on every keyless pass (`ExploreScreen.Run`, `RunPass`), since s127 only when the
       byte is 0 (`EclMemory.TextWindowCleared`, `AreaLoop.ReadClearsTextWindow`; PoR's routine has the same lines
       on DS:84E4, `view3d.md` "The way out clears the text window").
       **The key byte outside mode 4** (read s127 from the disassembly; closed by the sorting rule for leftover
       stack values). The read's frame is `SUB SP, 0x13C`; the key is `[BP − 3]`, copied to `[BP − 1]` and AL at
       `:0b52`. The loop's frame is `SUB SP, 2` and it calls the read far with no arguments, so the byte is
       **SS:[loop BP − 11]**, whatever the loop's last callee at that depth left there. Each callee, by its frame:
       - the read in mode 4: the key itself. The loop leaves its inner `while` only with a key that is not E, and
         an extended key's code (up = 0x48) is not E either.
       - the vector runner `tpov_003c:3607` (one word argument, near call + PUSH CS, `SUB SP, 0x100`): the byte is
         the last character of its 255-character debug string, written only with the debug flag DS:4FDA. Not
         touched.
       - the step `tpov_0099:0b80` (`SUB SP, 0x12C`): the 40th character of the door menu's string[40]
         (`[BP − 0x2B]`), never reached by "Bash Pick Knock Exit". The redraw `tpov_010d:00ba` (`SUB SP, 4`): one
         of its four local bytes, which no path writes (its three nested routines keep their own). Not touched.
       - the script switch `tpov_003c:3677` (no locals): its last call is the party list on the restored
         character, `PUSH [DS:6522]; PUSH [DS:6520]; CALLF tpov_00ed:0798` (`:3739`): the byte is the **high byte
         of the pointer's offset**, 0 for a Turbo Pascal heap pointer (normalised, offset below 16). Every pass
         of the switch ends there.
       - the step sound `root:69b0(DS:25C2)` (only after a moved or negative position): `MOV AL, [BP + 6]; PUSH AX`
         with AH the sign byte the loop's compare left (`CBW`): 0 or 0xFF.
       - the script reset `tpov_004c:01e8` at the loop's start (`SUB SP, 4`): the low byte of its loop counter
         `[BP − 3]`, 9 at its end.
       - the camp `tpov_003c:3094` (`SUB SP, 2`), after the key E: the high byte of the code segment its far
         calls push, the overlay buffer's place in memory.
       So in mode 3: after the NEWECL that every shipped script uses to reach the overland (scripts 80 / 81,
       entered by `CLEARBOX; NEWECL n` or from the title) the byte is 0, and it stays 0 pass after pass (nothing
       else at that depth writes it; a later switch writes 0 again). A game loaded on the overland starts with
       9. A script that stores $4BE6 = 0 without a NEWECL (none shipped) leaves the last mode-4 key, which is
       not E. The one path to another value is a camp whose vector 2 or 3 stores $4BE6 = 0 with no NEWECL (none
       shipped): machine memory. A timer interrupt between the last callee's return and the read's call could
       push registers there too. DOSBox-X agrees (s125: the mode-3 test script ran pass after pass, no camp).
       The engine's keyless pass is "not E" (`AreaCommand.Pass`).
    2. While $7ECA > 1 or the key is E (and DS:4FE0 = 0): key E (OVR 0x399D) runs `tpov_009d:0000` (the
       overlay units' initialisers) and the camp routine `tpov_003c:3094` that PROGRAM 9 runs: vector 2 (DS:4FC7),
       the camp menu `tpov_009d:242b`, and after an interrupted rest the redraw `tpov_00ed:2a29` and vector 3
       (DS:4FC9); DS:759A = 1, `tpov_010d:00ba`, DS:5D0B = 0. No switch follows a NEWECL there (`EclVm.RunCampCommand`): DS:47F9 stays set and the next key runs the new block's vector 0, then the switch (vectors 4, 0, 1) and no step. Seen in DOSBox-X (s151, golden trace `trace_camp_newecl`, save M: vector 2 sets $7ED2 = 1, $7ED3 = 100, vector 3 is NEWECL 2; E, R, H, A, R, Up): states before / after Up DS:47F9 1 → 0, 7,13 E → 9,3 S (block 2's init walk), 167 lines followed by the VM (`CotabTraceCompareTests`, `CotabCampAction`); the Client on Xvfb with the same save and keys ends on the same screen (9,3 S, the burly man's page and YES / NO: 0 pixels apart from DOSBox-X's, both reduced by `ega_screen.py`; the walk's pace was not compared, DOSBox-X ran at 10000 cycles: take the shot about 15 s after Up); another key: DS:8B79 = $7ECA AND 1, $7ECA = 1, `tpov_010d:00ba`, vector 1, the switch after
       a NEWECL, $7ECA = DS:8B79. Then the next key is read; these reads do **not** write $4BF2. $7ECA (area
       offset 0x594) is the Search / Look cell, PoR's $6DCA with the +0x1100 shift (Look path 0x4132):
       `EclAreaLoopRules.SearchModeCell`. Its writer is the command read (below); no shipped script writes it (s122:
       all 25 disassembled, 37 COMPARE / CMPAND reads against 0 or 1, no store).
    3. Vector 0 (DS:4FC3) while DS:4FE0 = 0. After a NEWECL the script switch and **no step**. Else, while DS:4FE0 =
       0: **$4BF0 / $4BF1 = x, y** sign-extended (OVR 0x4279–0x428E; `StepFromCells`, `StepFromSignExtended`), the
       step `tpov_0099:0b80` (`0099:0025`, below), `tpov_010d:00ba` (`010D:0025`, the view redraw), the step
       sound DS:25C2 when x or y is negative or differs from $4BF0 / $4BF1, DS:8B7C = 0, DS:8B7D = 1, vector 1
       (DS:4FC5) and the switch after a NEWECL.
    4. When the loop ends it clears DS:4FE0.
    A refused step runs vectors 0 and 1 like any other (traces `start_walk`, `refused_edge`). Turns run no vector.
    The trace replay (`CotabTraceReplay`) drives each step through `RunStepCommand` (the edge cell from the scenario's
    `LeavesMap`).
    In the Client (s97, Xvfb, shipped save A): from 7,13 the step west through the door reaches 6,13 (clock 00:01, the
    innkeeper's encounter), then 5,13 (00:02); steps into walls are refused with nothing moved.
  - **Forward key** `tpov_0099:0765` (up key in the command read; PoR's 0x16D58 rule, `EclVm.ForwardKey`): $7ED5
    (area 0x5AA) = 0; when the party's face (`tpov_0116:0573`, 0 = impassable) is not 0 and x / y plus the facing's
    delta (DS:2696 / DS:269F, PoR's tables) leaves 0–15, that coordinate is clamped to 0 or 15 and $7ED5 = 1. The
    position does not move here.
  - **Step** `tpov_0099:0b80`: only with DS:4FD3 = 4 (`EclAreaLoopRules.StepGameMode`; PoR also steps on the
    overland). There, $7EC9 (area 0x592, `StepCancelCell`; every command read clears it first) ≥ 255 means no step and
    $7EC9 = 0; else DS:759A = 1 and the face `tpov_0116:0573` decides: 1 moves (`tpov_0099:0813`); 2 and 3 build a
    door line (by DS:75A2, DS:75A3 with `tpov_0099:0275(6)`, DS:75A4 with `tpov_0099:06c6(0x1F)`) and, with no
    option, `tpov_0099:003c`; else the Bash / Pick / Knock menu (`tpov_0099:02f3`, `:05b6`, `:0720`, each giving
    "moves"; on face 3 Pick only clears DS:75A3); 0 does nothing. A move runs `tpov_0099:0813`; then
    `tpov_00ed:2b66`. Last, always: `tpov_0110:0556` and the DS:7289 / 728E resets (drawing). The VM applies the
    mode and cancel rules (`RunStepCommand`); the face, door menu and move are the host's `step`. Unlike PoR's step
    0x17438, a refused step or failed try plays **no bump** (no DS:2622 call), and with only Exit left the menu calls
    `tpov_0099:003c`, an **empty** routine: the face is **not sealed** (PoR 0x166CB makes it barrier 0).
  - **Doors** (read s92; unicorn check `tools/scripts/cotab_door_oracle.py`, 1,200 cases in
    `tests/fixtures-private/cotab/door-oracle.json`, all matched by `CotabDoorProgramTests`; engine `DoorRuleSet.Cotab`
    in the profile's `EclAreaLoopRules.Doors`, the host step `AreaLoop.VmStep`):
    - Face test `tpov_0116:0573(facing, y, x)` = PoR's 0x2EC47: off-map with script DS:8B78 0 or 10 → 0, else the
      coordinates wrap; wall 0 (`:06a2`) → 1, else barrier plane (map DS:7220 + 0x300) bits 0–1 N, 2–3 E, 4–5 S, 6–7 W.
    - Move `tpov_0099:0813` = PoR's 0x16E06 plus **Delay(50)** (CRT Delay, root:868c) after the step sound DS:25C2;
      deltas DS:2696 / DS:269F, wrap 0 ↔ 15, wall ahead DS:722C, flags DS:75A2–A4 := 1, event byte DS:722D, clock
      `tpov_00b6:03fa(2, 1)` with $7ECA bit 0 (Search) else `(1, 1)` (the engine's `AreaLoop.AdvanceClock` on Curse's
      clock words $4BC6–$4BCC, s93).
    - Menu: Pick shown when DS:75A3 and `:0275(6)`: a member with level 0x109+6 > 0, **or** old level 0x111+6 > 0 and
      `tpov_00fe:13d1` (`EclMemory.CotabSecondClassActive`); PoR reads the current level only. Knock shown when DS:75A4
      and some member has spell 31 in its **84** slots (0x1E, `:06c6` / `:0683`) **for both barriers** (PoR: a
      magic-user level for barrier 3).
    - Bash `:02f3`: PoR's 0x1695F on Curse's fields (Strength 0x11, exceptional 0x1C, list DS:6524, link 0x189), and on
      barrier 2 Strength **19–20 ≤ 7 on 1d8, 21 ≤ 9 on 1d10, 22–23 ≤ 11 on 1d12, 24 ≤ 19 on 1d20, 25 always** (PoR: no
      roll above 18). Faces set by `:0148` (= PoR 0x167D4, on-map only). Pick `:05b6` = PoR's (open locks 0xEB, status
      0x195); on barrier 3 the menu only clears DS:75A3. Knock `:0720` = PoR's (clears the slot, sets no face: the s53
      fix applies, `original-bugs.md`).
    - The game host's command loop (`AreaLoop.Execute` with `VmSteps`): the profile's cells, stored raw; the command
      read `EclVm.CommandRead(top)`; the forward key `EclVm.ForwardKey` on the face test; Look through
      `EclVm.RunLookCommand`; a step through `EclVm.RunStepAfterRead` with `AreaLoop.VmStep` as the host's part; the
      step sound when the position changed; the camp key E through `EclVm.RunCampCommand` (the host's PROGRAM 9 camp
      menu between vectors 2 and 3), then the view redraw (s93). A command whose result has `AreaLoopEnded`, or
      DS:4FE0 still set from the entry, ends the loop (`AreaLoop.Ended`).
  - **After the area loop** (the main program, root:0292 onwards, read s93): `tpov_0060:06e5`, the new-game init
    (the VM areas DS:4FB2 / 4FB6 / 4FBA / 4FBE cleared, $4BE6-area word 0x1CC = 1, the old-script word 0x1E4 = 0, the
    position 7, 13, facing 2, the party list DS:6524 and the current record emptied, $7F3E = 0, DS:4FE0 = 0,
    DS:4FD3 = 4, DS:4FC2 = 4, …), then back round the main loop: `tpov_00a7:0000` and the start menu
    `tpov_00a7:01cc` (skipped in the demo), the map and view init, and the area loop again. With the demo flag the
    title menu comes back first. The Client goes to a new start menu with the reset's state (`cotab-start-menu.md`).
- **Load** (save reader `tpov_00a1:37b5`, OVR 0x1F438–0x1F468; `CotabSaveGame.ApplyTo(EclVm, …)` and
  `CotabSaveGame.Load`): the wall-set words go straight into DS:722E–7239, so DS:722E is slot 1's WALLDEF id (offset
  12808). DS:5C08 = $7F12. With $4BE6 = 0 BIGPIC 121 is loaded; else, with the mode DS:4FD3 ≠ 0, the map $4BC5 is
  read (`tpov_0116:130d`) when DS:722E > 0, and each slot with an id > 0 (`tpov_0116:1025`). Otherwise the map in
  memory stays as it was. Last, DS:4FD4 = DS:4FD3 and DS:4FD3 = 0 (cotab-character-format.md "Save game").
  Before the members: DS:4FD7 = $4BFF shr 1 (pictures on), DS:4FD8 = $4BFF and 1 (animation on), DS:4FC2 = $4BFC
  (game speed: `EclMemory.GameSpeed`), $7F3E = 0. Each member file is
  read by LoadChar (`tpov_00a1:22a0`: pointers zeroed, `.SWG` / `.FX`, then `tpov_00ed:0c20` and `tpov_00fe:03c6`;
  cotab-character-format.md "Save game"; engine `EclVm.CotabLoadRecalc`) and appended by `:360a` (icon slot 0x143 = lowest unused of 0–7, so 0..n−1;
  $7F3E + 1; `tpov_00fe:03c6` when 0xF7 ≥ 0x80). Then `:0c90` per member erases `<DS:5C0A><roster stem>` `.GUY`,
  `.SWG` and `.FX` when present (Assign, Close, Erase through `0000:5d64`; the stem as `root:61ea`), and per member
  the combat icon is built: `:0a90(1)` when 0xF7 < 0x80 (CPIC body/head icons by 0x141 / 0x142 into slot 0x143,
  colours from 0x144–0x14A), else `tpov_012a:01d0(0x143, 0x126, "CPIC")`; display only.
- **Script switch** `tpov_003c:3677` (OVR 0x3F80). Each pass:
  1. The animation is reset and DS:47F9 is cleared.
  2. The event byte is read again and $7ED5 = 0.
  3. The current character is saved and vector 4 runs.
  4. Without a NEWECL: $4BF2 = the running id, the view redraw `tpov_010d:00ba` when ((DS:4FD4 ≠ 4 or DS:4FD3 = 4)
     and DS:47FB ≠ 0) or (DS:4FD4 = 4 and DS:4FD3 = 4) (`:36d6`–`:3706`), vector 0, then
     vector 1 and the saved character restored, each only while no NEWECL ran.

  The pass repeats while a NEWECL ran (the newest script's vector 4 comes first). At the end, DS:4FD4 = DS:4FD3.
  On the screen (s122, DOSBox-X): vector 4 runs before the redraw, so the old script's view stands under the new
  script's entry pages; the redraw then takes the event byte DS:722D as the pass read it, before vector 4 loaded
  the new map, unless a CALL $2E10 read it again (`cotab-program-tables.md` §4b "The other scripts").
  **A switch whose rule draws no view** (s125): from the 3D view the rule fails only towards another mode (4 → 3,
  a vector 4 that stores $4BE6 = 0; 4 → 4 always redraws). The old script's 3D view then stays in the window
  through vectors 0 and 1 and after the switch, until something draws the window. DOSBox-X: `cotab_test_save.py
  GAME GAME/SAVE B --script 1 --pos 7,13,2 --map 1 --code 0x9D00=09000201127f20006200 --vector 0=0x9D00 --block
  98=<vectors 0 → $8020, 1–3 → $801F, 4 → $8014; $8014 SAVE #0, [$4BE6]; EXIT; $801F EXIT; $8020 PRINTCLR, HMENU
  [$7F79], #1, "WAIT"; EXIT>` (the block goes into the copy's ECL2.DAX); Load, Begin, Up: the page under the old
  view (0 pixels of the view box against the shot before Up), and 0 pixels of the whole screen after Return,
  Return and Right (vector 0 runs again each pass). The Client drew an empty box from the store on; it now keeps
  the view (`ClientPlayer.ViewHeld` is no longer dropped at the switch's end, `ExploreScreen.DrawView` draws the
  kept view first). `CotabViewRedrawTests.The_old_view_stays_after_a_switch_that_draws_no_view` (the same script
  in memory). **From the outdoor mode to the 3D one** (s127) the rule draws a view only while DS:47FB ≠ 0. DS:47FB is
  set by LOADFILES / LOADPIECES (`:0c4f`) and for a loaded game that keeps its script bytes (`:3807`) and cleared
  only at the loop's start (`:3785`; three writes, read at `:36ee` and by CALL $2E10), so in play it is 1 from the
  first script on and this switch always redraws; it stays 0 only in a game started outdoors in a script that
  loads no files. A new script's init stores $4BE6 = 1 raw, with no mode switch: the mode 4 has to come from a
  script's own store of a changed value. DOSBox-X: `cotab_test_save.py GAME GAME/SAVE B --script 1 --pos 7,13,2
  --cell 0x4BF2=0 --cell 0x4BE6=0 --block 1=<vector 4 → SAVE #0, [$4BE6]; vector 1 → HMENU [$7F79], #1, "WAIT";
  SAVE #1, [$4BE6]; NEWECL 97; the rest EXIT> --block 97=<vector 0 → PRINTCLR "PAGE"; the HMENU; the rest EXIT>`
  (hex in `CotabViewRedrawTests.OutdoorAndIndoor`, block 1 with its menu in vector 1); Load B, Begin: the empty
  big-picture frame (the first pass's redraw; the store is empty) and WAIT; Return: the page, 110 pixels, **0 in
  rows 1–15**: the window stays; Return: the command line and **the party list over the frame's right half**
  (1620 pixels in rows 1–15, 0 in the view's box): the switch's last call `tpov_00ed:0798` draws the list in any
  mode but 3 (headings at row 2, each member's row from row 4 with cells 17–38 cleared first, one cleared row
  after the last), over whatever is there; Right: the view's 88 × 88 pixels (3784) and the position line (196),
  no box, no divider at column 16. The Client: `BigPictureDraw.PartyListOver` (`CotabPictures.SwitchEndPartyList`
  at the switch's end, `ExploreScreen.DrawBigPictureLayout`), and the view box of a mode that draws no view is
  kept like a 3D view (`ExploreScreen.KeepView`: it showed the new script's view at once when the window held
  neither a 3D view, a big picture, a CLEARBOX blank nor a PIC). `CotabViewRedrawTests`: the big picture, the
  CLEARBOX blank, a PIC and an empty box each stay through the page and on the command line; the empty frame
  gets the list's 1620 pixels and nothing else.
  PoR's switch shows the same in DOSBox-X (s124, a test script: `ecl-format.md` "On the screen: the old view under
  vector 4"). Client tests on the walks' rig (save A after its opening, vector 0 → `SAVE disk → $7F12; NEWECL N`):
  `CotabViewRedrawTests` (script 3's entry page over script 1's view, 0 pixels; the sky kept from redraw to redraw
  on script 67; script 51's $4CFF recolour until the menu's key).
  The VM follows this, the redraw rule included since s117 (`EclVm.FollowScriptChangeCotab`: `ScriptSwitchRedrawn`
  only under the rule; DS:4FD4 := DS:4FD3 after the last pass). The pass starts by freeing the PIC set
  (`tpov_0110:0556`) and clearing DS:729B / DS:72A5 := 0xFF.
- **No-wrap scripts**: the map accessors `tpov_0116:0573`, `:06a2` and `:07a5` (OVR 0x3E535, 0x3E664, 0x3E767) return
  0 off the map only while the running script (DS:8B78) is **0 or 10**: PoR's ids, kept. The importer writes
  `noWrapOffMap` from this set (`CotabImporter.NoWrapScripts`). No Curse block has either id, so **every Curse map
  wraps**. The step and "left the map" logic: the forward key `tpov_0099:0765` and the move `tpov_0099:0813` (above,
  "Forward key" and "Doors"; settled s147).
- **Disk files**: the digit DS:5C08 names `ECL`, `GEO`, `WALLDEF` (`tpov_0116:1025`), `ITEM` (TREASURE),
  `MON<d>CHA` / `ITM` / `SPC` (all three in `tpov_00a1:329c`) and the pictures (`tpov_0110`).
  - So monsters, their items and their effects are banked by disk, as in PoR. SotSB fixes `MON1`.
  - A missing monster block shows an error and ends the program (`tpov_00a1:329c`, START 0x6700).
  - The `8X8D` name builder was not read; settled s151: the only shipped names are `8X8D<disk>`, which the scripts' disk number selects.
- **GEO**: all 16 maps (`GEO2–GEO6.DAX`) have PoR's 0x0400 header (`geo.py list`).

## 8. Decoder check

`goldbox-tools ecl-check GAMEDIR --vm ecl-cotab-1.3` and `ecl.py check GAMEDIR --vm cotab` over v1.3 (and the
identical v1.2 files) give the same result:
- 25 blocks and **14,183 instructions**.
- 138,330 script bytes: 134,126 on hard paths (97.0 %), 76 only on speculative paths, 4,128 not reached (3,607 in 17
  data runs, 516 dead code).
- 0 hard and 0 speculative errors, 0 overlaps, 0 unhandled opcodes, 0 IF-skip hazards.
- 2,902 inline texts, all within $20–$5F.

The survey's v1.2 swap reported 96.9 % on hard paths.
`CotabProfileTests` checks all of this, with `GOLDBOX_COTAB_DIR` set.

The headless VM runs Curse's scripts (`CotabVmTests`, with `GOLDBOX_COTAB_DIR`):
- Every vector of the 25 blocks, from the shipped `SAVGAMA.DAT` and its six 422-byte `CHRDATA` members: 125 runs, no
  fault, no unhandled opcode, and no access to PoR's $4900–$4AFF or $6B00–$6EFF.
- 11 of those runs reach the 5,000-step budget, in blocks 80, 81 (vectors 1, 4), 16 (3), 35 (0, 4), 64 and 66 (1, 3).
  Blocks 16, 35 and 66 loop on the scripted host's fixed random 0: block 16 at $84E5, for example, draws RANDOM
  again while a flag stays 255. Blocks 64, 80 and 81 were not traced in detail (settled s151: they run on the VM handlers checked in the seeded runs).
- A seeded exploration (16 seeds per vector, the script switch followed): 2,000 runs with the same checks, and every
  executed instruction one the decoder found.

**Golden traces** (DOSBox-X, `dosbox-trace-method.md` "Curse of the Azure Bonds"; fixtures
`tests/fixtures-private/cotab/dosbox-v1.3`, `CotabTraceCompareTests`, `goldbox-tools ecl-compare GAMEDIR --vm
ecl-cotab-1.3`): 14 scenarios, 964 traced instructions, every one matched by the VM in PC, opcode, the six flags, the
running script id and the disk byte. They cover the new-game start (script 1), steps (refused and taken), the camp,
the general store (TREASURE + COMBAT), a disk change to the overland script 80, a dungeon (16), the map-less scripts
18, 33, 35 and 48 entered by their real NEWECL (LOADCHAR, FINDITEM, DESTROY ITEMS, a NEWECL back), a COMBAT start
with the step after the fight, and (s151) ENCMENU in 3D and on the overland and the camp vector 3's NEWECL (the
replay runs those scenarios' encounter opcodes in `EncounterHost`, the camp key as `CotabCampAction`). The trace checks the instruction stream only, not cell values.
- Found by the traces and fixed: a new-game Load starts script 1 from the disk. The VM faulted fetching at $0000
  (the save's empty script area) where DOSBox ran LOADFILES at $8014 of script 1 (`start_load`).
- Found and modelled in the replay only: the AND at $8252 of block 32 reads $C04F after the switch back from 35;
  the VM gave 0x80 (map 32's event at 0,0), DOSBox an event byte with bit 7 clear, because the Load of that test save
  read no map (`mapless_35`; Load rule above). Also the $4BF0 / $4BF1 write at the step (no trace reads them after
  a taken step; 35 restores the position from them after a NEWECL step, which writes none).
- Host opcodes in the traces (G6): TREASURE, COMBAT, LOADCHAR, FINDITEM, DESTROY ITEMS, CLRMON, LOADMON and PICTURE
  ran with the scripted host; the path after each matched. FINDITEM got the scripted host's default answer and the
  shipped party carries no items, so its item search is not checked. None of the party opcodes
  (PARTYSTR, PSURPRISE, CHKPARTY, ROB, DAMAGE, SPELL, ADDNPC) occurred; they are confirmed by the unicorn oracle (§5a).

## 9. Differences from PoR and SotSB

| Feature | PoR v1.3 | Curse v1.3 | SotSB v1.30 |
|---|---|---|---|
| Script base, area | $9900, 7,680 | $8000, 7,680 | $8000, 7,680 |
| Regions | $4900 / $6B00 / $9700 | $4B00 / $7C00 / $7A00 | as Curse |
| Script init | $49E6 = 1 | $4BE6 = 1 (no mode switch) | no $4BE6 write |
| $4BE6 write | no case | mode 3 (v = 0) or 4 | mode 4 |
| $C04D read | facing / 2 | facing / 2 | raw while $4BE6 = 0 |
| $4BEA read | cell | cell | facing |
| Character view | 285-byte record | PoR's offsets, 422-byte record, + 0x15, 0x72, 0x73, 0xC9, 0xD6, 0xE4, 0x2B1 | own set, 439-byte record |
| Disk cell write | direct | direct | (v + 1) div 2 |
| Opcodes | 61 (00–3D w/o 1F) | 64 (+3E, 3F, 40) | 65 (+41; 3C stubbed) |
| PROTECT 3C | glyph drawing | copy-protection check (1 operand, unread) | stub |
| CLOCK 34 | 1 operand (residue index) | 2 operands | 2 operands |
| IF-skip mis-skips | 0C, 15, 25, 26, 2B, 36 | 15, 25, 26, 2B, 34, 36 | as Curse |
| RETURN, empty stack | falls through | EXIT | EXIT |
| CALL ids | $2C90, $8000, $8001, $BA03, $C018, $C01E | $2E10, $8000, $8001, $B200, $C018, $C01E, $6803 | $2DCB, $B203, $C018, $C01E, $6803 |
| PROGRAM ids | 0, 8, 9 (9 exits) | 0, 3, 8, 9 (3 and 9 exit) | 0, 9 (9 exits while $4C38 = 0) |
| SURPRISE result | $6DCB | $02CB (lost) | $02CB (lost) |
| surprise mask read by the round start | $6DCB | $7ECB (scripts SAVE it) | not read for SotSB (not a Curse matter; settled s151) |
| LOADFILES outdoor branch | yes | yes (+ DS:72A4 ≠ 0x50) | no |
| LOADPIECES flags | $49E7, $49E8 | $4BE7, $4BE8 | + $4BE9 |
| LOADMON cap | 63 | 63 | 63 |
| Party wipe flag (DAMAGE) | DS:49FF | DS:4FE0 (set and cleared) | not read for SotSB (settled s151) |
| Game clock words | $49C6–$49CC | $4BC6–$4BCC (same order and limits) | not read for SotSB (settled s151) |
| Close-up head cell (PICTURE) | $6DE1 | $7EE1 (area offset 0x5C2) | not read for SotSB (settled s151) |
| Script saved | yes (13,137) | yes (13,149) | no (5,469) |
| No-wrap scripts | 0, 10 | 0, 10 (none exist) | 0, 80 |
| Monster files | banked | banked (`MON1–6`) | `MON1` only |

## 10. What the multi-game engine needs from this profile

These are the points where the PoR host (`GameModule`, `EncounterHost`, the Client) assumes PoR and Curse differs:
- **Record layout.** Every host routine that reads PoR's 285-byte record breaks on Curse's 422-byte one: the
  combat, shop and camp. The party opcodes run in the VM (§5a); LOADMON, SETUPMON, APPROACH and COMBAT's entry run on
  the host with Curse's loader and cells (`EncounterHost.MonsterLoader`, `ReadCell`: PoR's $6Dxx / $6Exx + 0x1100).
  Curse's offsets are in `cotab-character-format.md`.
- **Party opcode hooks.** ADDNPC needs `IEclHost.CreateNpc` to load monster v1 as `tpov_00a1:329c` does (record,
  items, effects; no random draws) and the VM hooks `EclVm.CotabClassRecalc` (`tpov_00fe:03c6`) and
  `CotabStatRecalc` (`tpov_00ed:0c20`) wired to `CotabPorImport`; unwired, they are skipped with a diagnostic. After
  DAMAGE sets DS:4FE0 (`EclVm.LeaveArea`) the host shows the wipe message at (2, 2) and waits 3 s.
- **Opcode set.** PROTECT is a copy-protection call, not a glyph draw. DUMP, FIND SPECIAL and DESTROY ITEMS exist
  (the VM runs them). CLOCK has two operands and drives the clock cells $4BC6–$4BCC, not the PoR clock.
- **Area loop.** It has PROGRAM 3's DS:4FE0 exit, a new game starting at script 1 (or 82), Curse's script switch
  (vector 4 every pass, $4BF2 after vector 4), and the mode bytes DS:4FD3 / 4FD4 set by $4BE6 writes. PoR's view
  modes 2–4 for blocks 25–27 do not exist.
- **Saves.** The layout is 13,149 bytes (§7). The script bytes are restored as in PoR; the cells sit at the moved
  addresses.
- **Banks.** There are six disks; monsters and their items and effects are banked.
- **Special cells.** They are PoR's, at the same addresses; only $4BE6's mode switch is new.
- **Command loop and Load** (§7): in the VM (`EclVm.RunAreaEntry`, `RunStepCommand`, `RunLookCommand`) and the
  loader (`CotabSaveGame.ApplyTo(EclVm, …)`); the trace replay uses them. A Curse game host still has to supply the
  face test, move and door menu of the step, the camp menu, and the map and wall-set loads `CotabSaveGame.Load` names.
- **Profile fields** (`EclProfile.AreaLoop`, `EclAreaLoopRules`): the new-game start script (1, 82 with DS:4FD5),
  the leave-area PROGRAM id (3, DS:4FE0), the mode bytes DS:4FD3 / 4FD4 a $4BE6 write drives and the entry modes,
  the switch shape (vector 4 every pass, $4BF2 after vector 4 only), the edge cell $7ED5, DIV's remainder $7F3F, the
  step-from cells $4BF0 / $4BF1 (sign-extended), the $4BF2 write at each command read, and the init's raw $4BE6 store
  and kept DS:4FDB. PoR's and SotSB's profiles carry their own values (SotSB: only the mode switch; the rest not read, settled s151).

## Open items (all closed or settled)

- (Closed s116.) No fight routine reads PoR's cells on Curse memory any more: `MonsterAi`'s morale test reads $6DC6 through `EncounterHost.ReadCell`, which is Curse's $7EC6 (the morale routine `tpov_005a:137f` reads word [DS:4FB6] + 0x58C, the $7C00 area's 0x2C6); its item-use cell is $4BE5 and the party's movement $7F72 (`Fight.PartyMoveCell`); `FightMenu` takes $7F33 / $4BE5 (`cotab-fight.md`); `AfterCombat` reads and writes $7EC7 / $7EC8 / $7EE3 / $7F3E and the duel's $7EE6 since s104 (`cotab-after-combat.md`; CALL $8000 / $8001 write $7EE6 through the host's cell mapping). The fight start `tpov_005d:1c3b` clears $7F33 and has no $7EC6 ≤ 100 clamp: the host follows it since s101 (`cotab-fight.md`).
- (Settled s145.) PROTECT's failure path: the copy protection is left out, as PoR's code wheel (`start-menu.md`).
- (Settled s148.) CALL $8000 / $8001 against PoR's (§6; same code on Curse's record); CALL $6803 read s124 / s127;
  PROGRAM 0 (s120 / s122) and PROGRAM 8 (§6, §5b) read; PoR's DIV keeps the quotient only (`ecl-format.md`, handler
  0xEE9, read 2026-11-17); no script reads DS:7604 / 7606 / 7608 (§4); f is "the second class has passed the first".
- The `8X8D` name builder.
- The map buffer's content before any GEO read (the AND at $8252 of block 32 in `mapless_35` reads an event byte
  with bit 7 clear there; the replay uses 0).
- (Closed s127.) The pending switch the command loop still runs with DS:4FE0 set (`:39ee`, and the Look pass's
  `:3917`): read whole, nothing of it outlives the loop. With the flag set the vector runner `:3607` dispatches no
  opcode (its `while` tests DS:4FE0 first) and the redraw `tpov_010d:00ba` returns before its draw (only DS:759A
  := 0 while PIC 80 is loaded), so the switch `:3677` is: the PIC set freed (`tpov_0110:0556`), DS:729B := 0,
  DS:72A5 := 0xFF, DS:47F9 := 0, the event byte read again, $7ED5 := 0, the current character saved and restored,
  $4BF2 := DS:8B78 (the new script's id), the party list `tpov_00ed:0798` (not in mode 3), DS:4FD4 := DS:4FD3;
  no vector runs, so one pass. The loop then ends, clears DS:4FE0, and the main program's reset `tpov_0060:06e5`
  empties the party and clears $4BF2, the position and the mode before the start menu draws its own screen
  (§7 "After the area loop"). The flag's writers: DAMAGE with no member left in play (`:2c11`), PROGRAM 3
  (`:3232`), the after-combat step (`tpov_0045:0561`, `:0631`, `:06ad`) and the inits. The engine ends the loop
  without the switch (`RunStepCommand`): the same state after the reset.
