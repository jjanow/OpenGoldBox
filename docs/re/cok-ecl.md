# Champions of Krynn v1.2: the ECL VM (s216-A)

Read from the CoK v1.2 program (Ghidra project `cok12`, Turbo Pascal 6.0 overlays, DS paragraph 0x0BC6). Every
address is `tpov_UNIT:off` with its GAME.OVR file offset (`~/snap/ghidra/common/cok12/bin/cokaddr`). Pairings with
Curse v1.3 (`cotab13`) and SotSB v1.3 (`sotsb13`) come from `retrore compare` and a normalised per-handler diff
(the TP 5.5 / 6.0 code differences and DS shifts were factored out; callees were mapped through the pairing, not
compared). Anything not read is `[?]`. The $7C00 character view belongs to lane s216-B: only its entry points are
named here. The area loop is out of scope (not read).

## 1. VM core: unit tpov_004e

The unit pairs one to one with Curse's tpov_004c and SotSB's tpov_007d.

| Routine | CoK v1.2 | GAME.OVR | Curse v1.3 | SotSB v1.3 | Body |
|---|---|---|---|---|---|
| operand loader | tpov_004e:0032 | 0x8A73 | tpov_004c:0032 | tpov_007d:0000 | changed |
| value fetch | :0168 | 0x8BA9 | :0168 | :0138 | changed |
| script init | :01e8 | 0x8C29 | :01e8 | :01b9 | changed |
| ECL loader | :0361 | 0x8DA2 | :036c | :032c | changed |
| raw word | :06cc | | :06d7 | :06b4 | same as Curse |
| address classifier | :0718 | 0x9159 | :0723 | :0701 | same as both |
| view reader (lane B) | :07d9 | 0x921A | :07e4 | :07bd | 0x427 bytes (Curse 0x36B) |
| view writer (lane B) | :0c00 | 0x9641 | :0b4f | :0cad | 0x1C4 bytes |
| memory writer | :0e06 | 0x9847 | :0d52 | :0ec7 | changed |
| memory reader | :0fca | 0x9A0B | :0f16 | :107e | changed |
| IF-skip | :1e74 | 0xA8B5 | | | see section 2.2 |

### 1.1 Loader (tpov_004e:0361, OVR 0x8DA2)

- Clears 0x1E00 bytes of the script buffer (far pointer DS:4B34) at :036e (OVR 0x8DAF).
- Shows "Loading...Please Wait", builds the name `ECL` + the disk byte DS:5782 + `.dax` (strings at
  tpov_004e:0342–0360, OVR 0x8D83), then loads the block given as the argument (tpov_0034-area resource loader
  `0x69c:0x88e`).
- A result shorter than 2 bytes loops back to the load (:03fb, OVR 0x8E3C); otherwise it copies size − 2 bytes
  from the data + 2 into the buffer. **Script prefix 2, area size 0x1E00.** Same as Curse and SotSB.

### 1.2 Address classifier (tpov_004e:0718, OVR 0x9159)

The body is byte-identical to Curse's and SotSB's: region 0 = $4B00–$4EFF (words, base DS:4B28), 1 = $7C00–$7FFF
(the view, base DS:4B2C), 2 = $7A00–$7BFF (words, base DS:4B30), 3 = $8000–$9DFF (script bytes, DS:4B34 − 0x8000),
4 = anything else (specials). The script area ends at $9DFF.

### 1.3 Value fetch (tpov_004e:0168, OVR 0x8BA9)

Operand type (DS:736D[i]) 0 is an immediate byte; 1, 3 and 0x80 take the two bytes as an address and call the memory
reader. The width therefore follows the region (byte for the script area, word elsewhere), Curse's and SotSB's rule.
Type 2 and 0x81 return the raw operand word (no read); 0x81 is a text address, its text read by :14fc into the slot
(s221-O1: regions 0 and 2 word cells up to a 0 word, region 3 bytes, $7C00 the name at DS:6096). Checked against
EclVm.Value / EclMemory.ReadText by CokEclVmProgramTests (oracle `tools/scripts/cok_ecl_vm_oracle.py`, which also
runs the reader :0fca, the writer :0e06, the IF-skip :1e74 with packed texts :1354 / :06f0, GOSUB :1b63, the init
:01e8 and COMPARE tpov_003e:011d with :1afd / :1a27: no difference from the shared C# on the Cok12 profile).
COMPARE: numbers unsigned, operand 1 against operand 2, flags DS:72E0–72E5 = eq, ne, lt, gt, le, ge; texts in Pascal
string order. tpov_004e:0773 (member position) returns the list length when the record is not listed.

### 1.4 Script init (tpov_004e:01e8, OVR 0x8C29)

- DS bytes 884A, 884C, 883A, 883B := 0; DS:72D0 := 0x41, DS:72D1 := 9 (the cells $C059 / $C05F write, section 3.3);
  DS:884F := 1; DS:8830 (2 bytes) := 0; DS:72EB := 8 (the next icon
  slot LOADMON tpov_003e:0465 gives, +0x137; not modelled in C#: presentation); PC DS:4B43 := $8000; DS:742E := 0; the gosub stack
  DS:72D8–72DF := nil; the six IF flags DS:72E0–72E5 := 0.
- VM cells, at :0257–:027a (OVR 0x8C98–0x8CBB): **$7EE1 := 255, $7ED2 := 0, $7ED3 := 0, $4BE5 := 0** (Curse's four).
- Reads **five vector words** into DS:4B39, 4B3B, 4B3D, 4B3F, 4B41 (vectors 0–4).
- **No $4BE6 write.** Curse writes $4BE6 := 1 right after the vectors (tpov_004c:02ed); CoK goes straight on
  (:02ed, OVR 0x8D2E), as SotSB.
- Unless DS:4B52 is set (Curse's DS:4FDB, the save-loading flag): clears **$4C00–$4C1F** (:030e, OVR 0x8D4F) and
  **$7F79–$7F82** (:0333, OVR 0x8D74).
- **Init vector 4:** the script switch runs DS:4B41 first (tpov_003e:3b8c, OVR 0x44F8), then vectors 0 and 1 while
  no NEWECL happened (DS:43B9 = 0). The rest of that routine is area-loop territory (not read).

### 1.5 Run loop, EXIT, RETURN

- Run loop tpov_003e:3add (OVR 0x4449): runs while DS:43B8 = 0 and DS:4B57 = 0; each pass stores the old opcode
  (DS:72E6), fetches the byte at the PC and calls the dispatcher.
- **EXIT** (00, tpov_003e:0050, OVR 0x9BC): sets the stop flag DS:43B8 := 1, frees the whole gosub stack.
- **RETURN** (13, tpov_003e:0b6b, OVR 0x14D7): pops the linked gosub stack DS:72D8; **an empty stack calls EXIT**
  (:0b78, OVR 0x14E4). Curse-same.

**s218 (DOSBox-X traces, lane E).** Two port-E9 traces of v1.2 (`tests/fixtures-private/cok/dosbox-v1.2`, method
`dosbox-trace-method.md` "Champions of Krynn (v1.2)") replay in full on `EclProfiles.Cok12` (`CokTraceReplayTests`):
`start_intro` 80 / 80 instructions (block 36 → NEWECL 16 → NEWECL 17, HMENU 9D78) and `outpost_shop_temple`
133 / 133 (block 17's menu, ARMOURY's shop COMBAT 87A6, NEXT, TEMPLE COMBAT 87B2). One area-loop fact read off them:
**a NEWECL in vector 4 runs the new block's vector 4 next** (block 36's and block 16's vector 4 each switch), as Curse's
loop. s221: the whole loop is read (section 7.13): Curse's switch, so the s218 `Unread` shape is gone.
A third trace, `walk_fight_addep` (LEAVE, the overland, the caravan fight won on Auto, ADDEP 8798, NEWECL 17),
matched 197 of 304 at first: after the switch the program runs vectors 4, 0 and 1 of the new block (Curse's
switch), and the overland step moves the map square **$4BC3 / $4BC4**, outside the hook's `P:` cells. That step is read
and ported (s220 lane Q): `tpov_0092:08d5`, `CokOverland.Step` / `TryStep` (the overland branch of `tpov_0092:0e77`;
cok-explore.md section 4); the replay matched 291 of 304 and stopped at ROB 9CFC (script 17). s221 (lane H): ROB was
not at fault (it draws one d100 per item, 3 here); the replay counted a VM running on past the trace's last line
(spare menu answers) as a difference, so every roll was searched without end. With that fixed and five answers it
matches 304 / 304. A fourth trace, `overland_walk` (the hook's new `O:` lines, $4BC3–$4BCC), takes eight overland
steps after the fight and matches 782 / 782 with the square and the clock checked at every step.

## 2. Dispatcher

### 2.1 Range (tpov_003e:386d, OVR 0x41D9)

A compare chain on DS:72E7. **0x00–0x41 except 0x1F** have a handler (65 opcodes, 53 handlers); 0x1F and 0x42–0xFF
go to tpov_003e:3adb, which does nothing (the PC does not move). Same range as SotSB; Curse ends at 0x40.

- **0x3C** (tpov_003e:3516, OVR 0x3E82) is an empty frame (push bp / mov bp,sp / pop bp / retf): it loads nothing
  and does not move the PC, identical to SotSB's stub. Curse's 0x3C is PROTECT.
- The operand-loader count of every handler (the `mov al,N` before each call to tpov_004e:0032) equals SotSB's for
  every opcode; against Curse only 0x3C (Curse 1, CoK none) and 0x41 (no Curse handler) differ. **Operand table:
  `EclOpcodes.Sotsb`.** Handlers that read their operands another way (00, 0D, 33, 3E) load nothing through the
  loader in all three games.

### 2.2 IF-skip (tpov_004e:1e74, OVR 0xA8B5)

Called by the IF handler (16–1B, tpov_003e:0c24) when the condition fails. It reads the next opcode into DS:72E7 and
runs the operand loader with N operands (case_chain, listed whole):

| N | Opcodes |
|---|---|
| 1 | 01, 02, 0A, 0E, 11, 12, 1D, 20, 2D, 32, 34, 36, 38, 39, 3C, 3F, 40 |
| 2 | 03, 08, 09, 0F, 10, 1F, 22, 41 |
| 3 | 04–07, 0B, 0C, 21, 28, 2A, 2F, 30, 35, 37, 3B |
| 4 | 14, 23 |
| 5 | 2E |
| 6 | 1E, 2C |
| 8 | 27 |
| 14 | 29 |
| 0 (PC + 1, :1f85, OVR 0xA9C6) | 00, 0D, 13, 15–1C, 24–26, 2B, 31, 33, 3A, 3D, 3E, 42–FF |

This is **SotSB's chain exactly** (OVR 0xAFB0); Curse's is the same without 0x41. The mis-skips, against the
handlers' loader counts, are therefore SotSB's: 15 VMENU, 25 ONGOTO, 26 ONGOSUB, 2B HMENU skip 0 operands though
their handlers load some (a fixed count, then a counted list); 34 CLOCK and 36 ADDNPC skip 1 where the handler
loads 2. Every other opcode skips what its handler loads.

### 2.3 Handler map (s217-A)

Read with `retrore case-chain` on tpov_003e:386d (selector DS:72E7); handler = first call of each case, all in
tpov_003e:

| Opcodes | Handler | Opcodes | Handler | Opcodes | Handler |
|---|---|---|---|---|---|
| 00 | :0050 | 15 | :0f9d | 2C | :2adf |
| 01 | :00eb | 16–1B | :0c24 | 2D CALL | :329b |
| 02 | :0108 | 1C CLRMON | :12fe | 2E DAMAGE | :2c80 |
| 03 | :011d | 1D PARTYSTR | :136c | 2F–30 | :0e84 |
| 04–07 (DIV: v1 mod v2 to $7F3F first) | :019a | 1E CHKPARTY | :1517 | 31 | :2fe1 |
| 08 | :023d | 20 | :0c9a | 32 | :2b7e |
| 09 | :029b | 21, 37 LOADFILES/PIECES | :0cf4 | 33 | :303a |
| 0A LOADCHAR | :02e9 | 22 PSURPRISE | :17b6 | 34 | :3005 |
| 0B LOADMON | :0465 | 23 | :1856 | 35 | :0f51 |
| 0C | :03c9 | 24 COMBAT | :191c | 36 ADDNPC | :311c |
| 0D | :08d6 | 25–26 | :1c69 | 38 PROGRAM | :3473 |
| 0E PICTURE | :0914 | 27 TREASURE | :1d21 | 39 | :30b6 |
| 0F | :0a11 | 28 ROB | :229e | 3A | :2c33 |
| 10 | :0a57 | 29 ENCMENU | :23e5 | 3B SPELL | :318b |
| 11–12 | :0acf | 2A | :0ef3 | 3C | :3516 (stub) |
| 13 | :0b6b | 2B | :116d | 3D CLEARBOX | :3063 |
| 14 | :0bbf | | | 3E / 3F / 40 / 41 | :351b / :354f / :35a3 / :36dc |

Default (1F, 42–FF): :3adb.

## 3. Cells, ids, specials

### 3.1 Cells read from handlers

| Cell | Value | Where |
|---|---|---|
| NEWECL old id | **$4BF2** := current id DS:8846, then the loader and init, stop flags DS:43B8/43B9 := 1 | tpov_003e:0c9a / :0cb1 (OVR 0x1606 / 0x161D) |
| LOADFILES view flag | **$4BE6** (globals word 0x1CC) | tpov_003e:0d47 (OVR 0x16B3) |
| LOADFILES map id | **$4BC5** (0x18A) | :0d58 (OVR 0x16C4) |
| map-loaded clear | **$7EC9** (view offset 0x592) | :0d6c (OVR 0x16D8) |
| LOADPIECES wall flags | **two: $4BE7, $4BE8** (0x1CE, 0x1D0), as Curse; SotSB has three | :0d91, :0d9d (OVR 0x16FD, 0x1709) |
| SURPRISE result | **$02CB**, a constant written through the memory writer: region 4, no case, lost | tpov_003e:1909 (OVR 0x2275) |
| party size | $7F3E: view case 0x33E reads the stored word itself (lane B) | tpov_004e:0bdd (OVR 0x961E) |
| DiskCell | **$7F12**: view case 0x312 returns the disk byte DS:5782 | tpov_004e:0bce (OVR 0x960F) |
| program exit guard | **$4C38** (0x270): PROGRAM 9 exits only when it is 0 | tpov_003e:3500 (OVR 0x3E6C) |

LOADFILES / LOADPIECES (21 / 37, tpov_003e:0cf4, OVR 0x1660) use Curse's cells but differ in shape: Curse's extra
picture call (byte 0x79 to tpov_0105:07ed under $4BE6 = 0) is absent, and CoK resets DS:6D8A/6D8C and DS:6D92/6D94
to 0xFFFF on the wall-set loads: they are wall-set slots 1 and 3 of the table at DS:6D86 + 4k (next paragraph;
s219).

LOADPIECES' wall-set rule (tpov_003e:0cf4, decompiled s216): o1 = 127 loads set 0 into slot 1 and nothing else.
With $4BE7 = 0 or $4BE8 = 0, each slot k gets o_k, and o_k = 255 sets DS:6D86 + 4k / 6D88 + 4k to 0xFFFF (empties the
slot); 127 in o2 or o3 is loaded as a set. With both ≠ 0: slot 1 gets o1 (255 empties DS:6D8A/6D8C), slot 3 gets o3
(255 or 127 empties DS:6D92/6D94), slot 2 is left alone. The C# rule is `EclVm.DoLoadPiecesCok`.

### 3.2 CALL and PROGRAM

**CALL** (2D, tpov_003e:329b, OVR 0x3C07) subtracts 0x7FFF from the word operand (:32bc, OVR 0x3C28) and compares;
raw field values (the profile's form):

| Field | CoK action | SotSB key |
|---|---|---|
| 0x2E10 | view refresh: event byte (tpov_010b:07a5 → DS:6D89); if any of DS:884A, 884D, 884F, 8850, 8852 is set, redraw (tpov_0102:00ba, tpov_00e6:2d75), clear them, read the wall ahead (tpov_010b:06a2 → DS:6D88) | 0x2DCB |
| 0xB203 | sound picked by $03DE (DS:8834): 8 → DS:1E5C, 10 → DS:1E5E, else DS:1E5C | 0xB203 |
| 0xC01E | tpov_004e:1bed, one square forward on the 16 × 16 wrap, event byte DS:6D89 and wall DS:6D88 read again, then **DS:8850 := 1** (Curse's DS:8B82, the view redraw owed to the next 0x2E10; read s219) | 0xC01E |
| 0xC018 | wall ahead read again, only while $4BE6 = 0 | 0xC018 |
| 0x6803 | next frame of the loaded picture set (DS:6DA3 counts up to DS:6DA2, wraps to 1), tpov_0105:000a | 0x6803 |

Only the view-refresh key moved (0x2E10 against SotSB's 0x2DCB); the other four are SotSB's.

**PROGRAM** (38, tpov_003e:3473, OVR 0x3DDF) compares the **low byte** of the fetched value (`cmp al`, :34b4,
OVR 0x3E20):
- 0: tpov_00a4:0000 then tpov_00a4:01b4 (the overlay loads and the start menu / party hall; section 7.13), then tpov_00e6:2c17 when DS:6E00 ≠ 9,
  $4BE6 = 0 and $4C38 = 0.
- 9 (:34e8, OVR 0x3E54): the camp routine tpov_003e:3403 (tpov_009a:0000, vector 2 DS:4B3D, and vector 3 DS:4B3F
  when the camp returns a flag), then **EXIT only when $4C38 = 0**.
- `tpov_00e6:2c17`, the interface redraw, goes on to the view redraw (`tpov_0102:00ba`) in mode 4 only when $4C38 = 0, in mode 3 only
  when also the PIC is not 9. Port: `SotsbPictures.RedrawsView`. The program does not put
  the script's picture back (ours leaves it up until the script draws: the same outcome on the shipped scripts, not the program's screen in between): mode 2 and 6 loaded the camp's or the loot's PIC over it, and mode 4 has blanked the box (root:14c2). The
  scripts do it (all 22 blocks read s230): 17, the outpost, runs PICTURE 58 after PROGRAM 9 and 0 (869B) and after the vault (8B10), and its COMBATs
  87A6 / 87B2 are the shop and the temple, which leave the closing redraw out; 18 clears the cell after its PROGRAM 0; 16 runs neither
  while it is set. No SotSB script names $4C38, and neither game has a PICTURE 9.
- Other values do nothing. Ids that exit: {9}, guarded by $4C38 (SotSB's rule; Curse exits on 3 and 9 unguarded).
- Before the operand: DS:43BA set copies the saved record DS:43BF into DS:6096 (the selected-character restore);
  DS:8858 is saved, cleared and put back around the command. The camp keeps DS:4B43 across its two vector runs.
  Driven by `tools/scripts/cok_program_oracle.py` (program.json) against EclVm on Cok12 in CokProgramProgramTests (s226).

### 3.3 Specials and region-0 side effects

Memory reader (tpov_004e:0fca, OVR 0x9A0B), SotSB's shape:
- region 0: **$4BEA reads the facing byte DS:6D87** (:0fe5, OVR 0x9A26), as SotSB; Curse reads the word.
- region 4 below $C04B (:1076, OVR 0x9AB7): $00B1 → DS:72D6, $00FB → DS:72D2, $00FC → DS:72D4, $033D → facing
  DS:6D87, $035F → nothing.
- $C04B → x DS:6D85 (signed), $C04C → y DS:6D86 (signed), **$C04D → facing when $4BE6 = 0, facing >> 1 otherwise**
  (:10e5, OVR 0x9B26; SotSB's rule, Curse always >> 1), $C04E → DS:6D88, $C04F → DS:6D89, $C059 → nothing.
- Every "nothing" case leaves the result local unset: **unmapped read = stack residue**.

Memory writer (tpov_004e:0e06, OVR 0x9847):
- region 0 (:0e23, OVR 0x9864): **$4BFD / $4BFE set DS:8852 := 1** (the sky flag); **$4BE6** written with a new
  value (:0e34, OVR 0x9875) sets DS:4B4A := DS:4B49, then DS:4B49 := **3 for 0, 4 otherwise** (Curse's game modes
  (3, 4)); then the word is stored.
- region 1 stores the word and calls the view writer :0c00 (lane B); regions 2 and 3 store.
- region 4 (:0ed2, OVR 0x9913): $00FB, $00FC, $00B1 ignored; **$03DE → DS:8834**, **$00B8 → DS:8836**,
  **$00B9 → DS:8838**; $C04B → x DS:6D85 and DS:8850 := 1; $C04C → y DS:6D86 and DS:8850 := 1; $C04D → facing
  0/1/2/3 → DS:6D87 = 0/2/4/6 (values above 3 reduced by 4 until they fit), DS:8850 := 1; **$C059 → DS:72D0,
  $C05F → DS:72D1** (each sets DS:884F := 1); $D022 → nothing. The same list as Curse.

### 3.4 Opcodes 0x3C, 0x1F, 0x3E–0x41

- 0x1F: no handler, IF-skip 2. 0x3C: stub (section 2.1), IF-skip 1.
- 0x3E DUMP (tpov_003e:351b, OVR 0x3E87): PC + 1, tpov_00a4:3b0a, then tpov_00e6:07ba on the selected member.
  Curse-same.
- 0x3F FIND SPECIAL (:354f, OVR 0x3EBB): 1 operand, tpov_00e6:2447 on the selected member, then IF flags
  DS:72E0 and 72E1 := 1. Curse-same.
- 0x40 DESTROY ITEMS (:35a3, OVR 0x3F0F): 1 operand; walks each member (next pointer +0x17F) and its item list
  (+0x143, next +0x2A) and drops the items whose byte +0x2E equals the operand. Differs from Curse in shape (66
  against 50 instructions): the extra test of item byte +0x34 calls the unready routine tpov_00a8:1ea7 (section 7.10).
- 0x41 ADDEP (:36dc, OVR 0x4048): 2 operands; **SotSB's shape on CoK's record**: class-level bytes from +0xF9,
  8 bytes +0xF9..+0x100, exp dword at +0x116/+0x118 (SotSB +0x12C), flag byte +0x189 (SotSB +0x1A7), next
  member +0x17F (SotSB +0x19D). The amount is split by the class count (section 7.11).

## 4. Handler sameness

Against Curse v1.3 (65 CoK opcodes):

| Class | Count | Opcodes |
|---|---|---|
| Curse-same (DS shifts only) | 39 | 00–09, 0C, 0D, 0F, 10, 11, 12, 13, 14, 16–1B, 20, 23, 25, 26, 2A, 2C, 2F, 30, 31, 33, 34, 35, 3A, 3E, 3F (02, 23, 34 byte-identical) |
| Curse-same, record offsets only | 6 | 0A, 1D, 22, 28, 32, 36 |
| one constant | 1 | 29 ENCMENU: `cmp DS:6E00, 9` where Curse has `cmp DS:72A4, 0x50` |
| SotSB-same shape (not Curse) | 6 | 15 (adds DS:6E0F := 1), 2B, 39, 3B (spell loop bound 0x39, SotSB 0x4A), 3C (stub), 41 |
| own | 13 | 0B, 0E, 1C, 1E, 21/37, 24, 27, 2D, 2E, 38, 3D, 40 |

Own handlers, one line each:
- 0B LOADMON (tpov_003e:0465, OVR 0xDD1): extra block: when monster byte +0x18A = 1 and the word at globals +0x3E8
  ($4CF4) is 1–5, bytes +0x197 and +0x62 are scaled by (n + 1) / 4 (either 0 → both 1), then +0xDA is tested and DS:8859
  counted. The word is the difficulty level (section 7.12).
- 0E PICTURE: extra test of picture 0x79 → tpov_0096:0005, and DS:4B4E := 1.
- 1C CLRMON: also clears DS:8859 (the 0B counter).
- 1E CHKPARTY: different body (234 against Curse's 194 instructions), selector cells $7C00, $7C19, $7C9F, $7CA5–$7CAC (section 7.2).
- 21/37 LOADFILES/LOADPIECES: section 3.1.
- 24 COMBAT: keeps and restores DS:8858 around the fight, clears DS:4B4E, ends with tpov_0096:0005 when $4BE6 = 0,
  DS:4B57 = 0 and $4C38 = 0. After a shop or temple with $4BE6 = 0 the closing redraw (interface and marker) is left out
  (the test at :1c30), so the script's picture stays up; SotSB's tpov_0050:1a60 the same (not after its vault). Curse's tpov_0116 calls are tpov_010b here (the map unit, renumbered).
- 27 TREASURE: CoK has random-roll tables Curse lacks (tpov_00db:1216 rolls of 1d10, 1d20 and 1d4 mapped through
  compare chains to item types such as 8, 0x46, 0x0F, 0x1D); Curse's tests of 0x32–0x3B and 0x2D are absent;
  the full tables are in section 7.4.
- 2D CALL, 38 PROGRAM: section 3.2.
- 2E DAMAGE, 3D CLEARBOX, 40 DESTROY ITEMS: sections 7.6, 7.9, 7.10.

Against SotSB v1.3 the same-shape set (numbers not classified) is 01–09, 0C, 0D, 0F–13, 15–1B, 22, 28, 2A, 2B, 2C,
2F, 30, 31, 33, 34, 35, 39, 3A, 3B, 3C, 41 (42 opcodes); the rest differ in shape.

### 4.1 Record offsets (409-byte record, 0x199)

Names from `cok-records.md` (read in s217 from the character sheet `tpov_00a8:00a3` and the shipped party; the G2
names by analogy hold).

| Opcode | Offsets read (field) | Curse / SotSB |
|---|---|---|
| 0A LOADCHAR | next +0x17F | Curse 0x189 |
| 0B LOADMON | +0x18A combat.hostile, +0x197 hp.current, +0x62 hp.max, +0xDA the undead index | (own block) |
| 1D PARTYSTR | +0x197 hp.current, +0x18D derived.ac, +0x18C derived.thac0, +0x106 levels_old.magic-user, +0xFE levels.magic-user, +0x101 levels_old.cleric, +0xF9 levels.cleric, +0x17F next | Curse +0x1A4, 0x19A, 0x199, 0x116, 0x10E, 0x111, 0x109, 0x189 |
| 1E CHKPARTY | +0x1B abilities.cha (current), +0x198, +0xDB..+0xE2, +0x17F next (section 7.2) | Curse 0xEA–0xF1, 0x1A5 |
| 22 PSURPRISE | +0x5B class, +0x17F next | Curse +0x75, SotSB +0x6C |
| 28 ROB | items +0x143, +0x17F next | Curse +0x14D, SotSB +0x161 / +0x19D |
| 2E DAMAGE | +0x189 combat.in_play, +0x17F next (section 7.6) | Curse +0x196 |
| 36 ADDNPC | +0xE7 npc | Curse +0xF7 |
| 3B SPELL | +0x1E..+0x57 (0x3A bytes, loop bound 0x39), +0x17F next (section 7.8) | SotSB bound 0x4A |
| 41 ADDEP | +0xF9 levels (all 8 bytes, the knight byte 0x100 included: section 7.11), +0x116 xp, +0x189 combat.in_play, +0x17F next | SotSB +0x111, 0x12C, 0x1A7, 0x19D |

## 5. Resource names and the disk digit

ECL (tpov_004e:0361), GEO (tpov_010b:12e3), WALLDEF (tpov_010b:0fd8), the ITEM loader (tpov_003e:1cff), the MON
loader (tpov_009e:15ef) and 8X8D (tpov_01c3:0030) all build their names with the disk byte DS:5782. The shipped files
carry digits 1–3 (8X8D1–3, BIGPIC1–3, ...).

**Banked vs disk-checked kinds (settled s217-B).** No builder asks for a disk. Each one reads through FUN_0000_b77f
with the digit, and all of them go through root:724e: ECL `tpov_004e:0361`, GEO `tpov_010b:130d`, WALLDEF
`tpov_010b:1025`, ITEM `tpov_003e:1d21`, MON `tpov_009e:161b`, pictures `tpov_0105:00e4`. `tpov_00fd:0c7b` (called
around the ECL load) clears a window; it is not a disk check. So the split follows the ids. ECL and GEO ids are unique
across the three disks, so script and map are disk-checked. WALLDEF (id 23 on disks 1 and 3), ITEM (id 52 on disks 2
and 3) and MON CHA / ITM / SPC repeat ids, so they are banked. This matches Curse's sets, and the import round trip is
clean with them. s218 (art imported, G5): "tile" (8X8D repeats ids 11 and 23), "picture" (PIC, CPIC) and "sprite"
(SPRIT) added; see survey-cok.md section 4 "Art (s218)".

## 6. v1.1

Not compared `[?]` (v1.1 is TP 5.5 and needs a scratch import with sotsb13's loader script; survey-cok.md
section 7).

## 6a. The Amiga's scripts (read s229)

Block 32 is 7,607 bytes on the Amiga and 7,611 on DOS. At $8ED9 the Amiga has DUMP where DOS has SAVE #129 to [$7D0C], ADD
[$7EB1],#128 to [$7F7A], LOADCHAR [$7F7A]; the rest is address shifts. The DOS scripts are played, so this has no effect.

## 7. Record handlers (G3, s217-A)

Bodies of the handlers the `Cok` VM sends to the host (section 4), read by decompiling cok12, with compares checked
in the disassembly where the decompiler was unclear. Members are walked from the party head through next pointer
+0x17F/+0x181 (far). "Cell of operand N" is the cell the operand addresses (written through tpov_004e:0e06).
Offsets are raw record offsets (409-byte record); the field names belong to `cok-records.md`. The dice routine
tpov_00db:1216 (Curse tpov_00e3:1381) takes (sides, count): TREASURE uses (6, 1) for a 1–6 table, (100, 1) for a
percentage; the pairing grades it SAME with Curse's tpov_00e3:1381, whose order `cotab-ecl.md` gives
(sides 6, count 1).

Port (s219-A): `src/GoldBox.Core/Ecl/CokEclRules.cs` (built by `EclVm.CokRules`, `EclVm.Cok.cs`) and the `Cok`
branches in `EclVm.cs`. Ported and checked against the program under unicorn (`tools/scripts/cok_ecl_party_oracle.py`,
fixture `tests/fixtures-private/cok/program-v1.2/party.json`, `CokEclPartyProgramTests`): 1D PARTYSTR
(`EclVm.CotabPartyStrength` with CoK's offsets), 1E CHKPARTY (`CokEclRules.CheckParty`), 22 PSURPRISE (shared),
28 ROB (`Rob`), 2E DAMAGE (`Damage`), 36 ADDNPC (`DoAddNpcCotab` with the CoK seams; the icon is presentation), 3B SPELL
(`Spell`), 40 DESTROY ITEMS (`DestroyItems`), 41 ADD EP (`AddEp`). Seams the CoK host must bind (no caller binds them
yet; CoK is not importable, so nothing plays CoK scripts): `CokEclRules.ToHit` (tpov_00db:0ffb), `Save`
(tpov_00db:113a), `Unready` (tpov_00a8:1ea7), `Recalc` (tpov_00e6:0d20), `EclVm.CokStatRecalc`,
`EclVm.CokClassRecalc`.

### 7.1 1D PARTYSTR (tpov_003e:136c)

Curse's formula on CoK's offsets. Per member, (+0x197 + 5·max(+0x18D − 0x3C, 0) + 5·max(+0x18C − 0x27, 0)
+ 8·(byte)(+0xFE + +0x106·f) + 4·(byte)(+0xF9 + +0x101·f)) div 10, summed into a byte; f = tpov_00f7:0efb (Curse
tpov_00fe:13d1). The sum goes to the cell of operand 1. Port: `EclVm.CotabPartyStrength` with these offsets.

### 7.2 1E CHKPARTY (tpov_003e:1517)

6 operands: op1 selector (the raw operand address when DS:736E = 1, else its value), op2 v, ops 3–6 output cells
(min, max, average, found flag; written by helper :14b9). k = selector − 0x7C00:
- selector 0 (k = 0x8400): walk the members until tpov_00e6:2447 (find effect by id v) answers nonzero;
  min/max/average are zeroed; found → op6. The disassembly is `SUB [BP-2],0x7C00; CMP AX,0x8400` at
  tpov_003e:15b6–15be, so the effect branch answers selector 0, not $7C00 ($7C00 writes nothing; checked by the
  program oracle, s219). Kept as the program has it; no script asks with 0 (all 22 scripts scanned, s228).
- k = 0x19: byte +0x1B per member (min, max, sum div count). k = 0x9F: byte +0x198, the same three values.
- k = 0xA5–0xAC: byte +0xDA + (k − 0xA4), that is +0xDB..+0xE2, the same three values.
- anything else: nothing written.

The shape is SotSB's (selector − 0x7C00; port start `EclVm.SotsbCheckParty`, SotSB tpov_0050:1521), not Curse's
(selector − 0x7FFF). $7C19 (+0x1B) and $7CA5–$7CAC (+0xDB..+0xE2) are true view cells (`cok-view.md`). $7C9F is
not: the view has +0x198 at $7D1B, so k = 0x9F looks like Curse's old movement constant on the new base. A script
asking with $7D1B gets nothing written. The scripts ask four times: block 32 (9211, 9868, 9908) with $7CA5, block 80
(8869) with $7D1B, the party's speed in the minotaur escape, which therefore always failed: original bug, fixed
s228 (`CokEclRules.MovementSelectorFixed`, `original-bugs.md`).

### 7.3 22 PSURPRISE (tpov_003e:17b6)

flag := 1 if any member's byte +0x5B is 4 or 10. Cell of operand 1 := flag, cell of operand 2 := 0.

### 7.4 27 TREASURE (tpov_003e:1d21)

8 operands. Operands 1–7 go to the seven money dwords at DS:6B0C (high words 0). Operand 8 = k:
- k < 0x80: item block k of the item file (name built with the disk byte DS:5782, read by root:724e) is cut into
  0x3F-byte items, each prepended to the list DS:6B28 (next +0x2A/+0x2C); the items already on the list stay. An
  empty block prints a constant message (root:5b7c) and calls root:6140, the shutdown that quits the program; the
  money is already written then.
- k = 0xFF: no items.
- k = 0x80–0xFE: n = k − 0x80 random items (none when n = 0). Each item rolls r = 1d100 and gets a type id:

| r | type id |
|---|---|
| 1–20 | second 1d100: 1–10 → 1d10 (1–2: 6, 3–6: 8, 7–8: 0x46, 9: 0x0F, 10: 0x1D); 11–25 → 1d20 (1–3: 5, 4–5: 7, 6–8: 0x18, 9–10: 0x16, 11–12: 0x19, 13–14: 0x17, 15–16: 0x1C, 17–18: 0x1D, 19–20: 0x1E); 26–100 → 1d4: 1–3 → 1d20 (1–8: 0x12, 9–13: 0x11, 14: 0x0D, 15: 0x10, 16–18: 0x13, 19–20: 0x14), 4 → 1d8 (1: 1, 2–3: 4, 4–5: 8, 6: 0x0A, 7: 0x0E, 8: 0x47) |
| 21–65 | 0x27 |
| 66–70 | 0x28 |
| 71–80 | 0x25 |
| 81–85 | 0x3B |
| 86–95 | 1d20: 1–3: 0x1F, 4–11: 0x23, 12–16: 0x24, 17: 0x20, 18: 0x21, 19–20: 0x22 |
| 96–100 | 1d6: 1–2: 0x32, 3–4: 0x30, 5: 0x34, 6: 0x35 |

  The ranges were checked by running the handler: 60 emulated k = 0xFE cases (7560 rolls) reach every one of the
  38 type ids, and the port replays each roll (test below). The item is built by tpov_00b3:1039(buffer, type id) and prepended to DS:6B28. What the ids name is the item
  table's business (`cok-items.md`).
- For k ≥ 0x80 (not for k < 0x80), every item on the list then goes through tpov_00e6:0488(0, 0, 0, 0, item,
  DS:6096): the item name routine (read s227, `ItemNames.Compose(cok: true)`, oracle `cok_names_oracle.py`). It
  builds the item's cached name; names here are built when shown, so TREASURE has nothing to do.

Port (s219-A2): `CokEclTreasure.Run` (money, the block prepend, the empty-block stop as a `false` return and a
diagnostic, the random items) and `CokEclTreasure.RollType` (the table above); the item maker tpov_00b3:1039 is a seam
(`make`); the naming pass needs no port (names are built when shown). Oracle `tools/scripts/cok_ecl_monster_oracle.py` (private fixture
program-v1.2/monster.json), test `CokEclMonsterProgramTests`.

### 7.5 28 ROB (tpov_003e:229e)

Curse's. r = (100 − v2) / 100 as a Real. v1 = 0: the current record DS:6096 only; else every member. Money is cut
through tpov_004e:1c7c, items (chance v3) through tpov_004e:1da9; items from +0x143.

### 7.6 2E DAMAGE (tpov_003e:2c80)

Operands f, v2, v3, v4, v5. dmg = v4 + v2 d v3 (tpov_00db:1216(v3, v2)), rolled again after each hit. f & 0x10:
a hit even when the save is made.
- f & 0x40 clear: a random member index, 1d(member count) (the count byte at DS:4B2C far + 0x67C).
- f & 0x80 clear: f times: a random member; the to-hit tpov_00db:0ffb(v5, member) (Curse tpov_00e3:11dd); on
  success the hit tpov_004e:20a6(member, dmg) (Curse tpov_004c:2200).
  20a6 (args: the damage word, then the record far): nothing for status 6; else the line "  " name " dies. " when
  HP + 10 < the word (unsigned), else " is hit FOR " word " points of Damage."; when the row DS:6135 > 22 it goes to
  row 17 and the press-enter prompt (0521:096C) comes first and the print clears; column DS:6134 := 38; print
  0521:04AC; the hit tpov_00e6:24d7 on the word's low byte. The dies test is one short of the hit's (over > 9 kills),
  the same as PoD's (original-bugs.md, fixed there in the PoD host only). Program oracle: the notice part of
  `cok_record_writes_oracle.py` against `EclPartyRules.Apply` (s226).
- f & 0x80 set: save type f & 0x1F, k = v5 & 7; save tpov_00db:113a(type, k, member) (Curse tpov_00e3:12f1).
  - f & 0x40 set: every member. f & 0x20: hit without a save; else a failed save hits, a made one only with 0x10.
  - f & 0x40 clear, v5 & 0x80 clear: the random member, the same save rule.
  - v5 & 0x80 set: the current record; when k ≠ 0 a save with k − 1 (made: hit only with 0x10), else a hit.
- End: DS:4B57 := 1 unless some member has byte +0x189 ≠ 0. When it is set: root:1280(1), cursor DS:6134/6135 := 2,
  a constant message (party dead) in window (1,1)–(0x26,0x16) colour 10, a 3000 ms wait (root:98bc). The current
  record is restored and root:5b7c (the continue line) runs.

Curse's handler with CoK addresses (Curse DS:4FE0, +0x196); the pairing finds 2 instructions more than Curse's
(305 against 307); the port matches the program under emulation (`CokEclPartyProgramTests`, 30 DAMAGE cases).

### 7.7 36 ADDNPC (tpov_003e:311c)

tpov_009e:18fc(v1) loads the NPC (Curse tpov_00a1:357d); the current record's byte +0xE7 := (v2 >> 1) | 0x80; then
tpov_00e6:0d20 (stat recalculation) and tpov_00e6:07ba (party list redraw). With a full party the byte goes to a member
of the player's: fixed, nothing is written (`original-bugs.md`; every game).

### 7.8 3B SPELL (tpov_003e:318b)

v1 = spell id; the cells of op2 and op3 are outputs. The members are walked and bytes +0x1E + i, i = 0..0x39
(+0x1E..+0x57) scanned for v1; the first hit stops the walk. Found: op2 := i, op3 := member index (0-based).
Not found: op2 := 0xFF. Then tpov_0124:093e(v1, index, i, text) (the ECL trace unit, debug output). The loop shape
was checked in the disassembly at :3244–:324f (the index counts only while not found and the next pointer is
nonzero).

### 7.9 3D CLEARBOX (tpov_003e:3063)

DS:4B43 += 1, DS:4B4E := 0; root:14c2; tpov_00e6:07ba(current); tpov_00e6:2d75 (position line); when DS:4B4B = 0,
tpov_0105:000a(DS:6DA8/6DAA, 1, 3, 3) (picture frame); tpov_00e6:2d75 again; DS:8856 := 0, DS:8848 := 1.
Curse's tpov_003c:2d38 step for step (`cotab-ecl.md` opcode table, 3D): DS:8856 is Curse's DS:8B88 (the area loop's
"whole layout owed"), DS:8848 Curse's DS:8B7A; the one addition, DS:4B4E := 0, clears the flag 0E PICTURE sets
(section 4). All of it is drawing and redraw flags, no rule: the host's `ClearBox` covers it (s219, no port).

### 7.10 40 DESTROY ITEMS (tpov_003e:35a3)

1 operand v1. For each member: walk the items at +0x143 (next +0x2A/+0x2C); an item whose byte +0x2E = v1 sets
DS:6096 := member, calls the unready routine tpov_00a8:1ea7 (OVR 0x28C12, `CALLF 3000:f9f7`; the s217 note's
tpov_0116:06e7 was wrong) when the item's byte +0x34 (readied) ≠ 0, then tpov_00e6:1697(item, member) (unlink and free). After
each member tpov_00e6:0d20(member). DS:6096 is restored at the end.

### 7.11 41 ADD EP (tpov_003e:36dc)

v1 (0: the current record; else the whole party), v2 amount. A constant message is printed (v1 = 0: with the
record's name) in window (1,0x11)–(0x26,0x16), cursor DS:6134 := 1, DS:6135 := 0x11, root:5d5b. For each record:
k = number of the **8** signed bytes +0xF9..+0x100 that are > 0 (classes with a level); when byte +0x189 ≠ 0, the
dword +0x116/+0x118 += v2 div k (unsigned 16-bit). So the amount is **split by the class count**, no multiplier.
k = 0 divides by zero: tpov_003e:377e–37a7 does the 16-bit `DIV CX` by k **before** the +0x189 test, so a record
with no class level crashes the program even when it is out of play. Fixed in `CokEclRules.AddEp` (a diagnostic,
nothing added; `docs/re/original-bugs.md`).

### 7.12 0B LOADMON block (tpov_003e:0465)

Runs only while DS:43BE (monster count) < 0x3F. tpov_004e:0437 loads monster v1 (record, items, affects). Then:
- when the monster's byte +0x18A **= 1** (`cmp byte es:[di+0x18a],1 / je` at :04c7) and the word at
  globals(DS:4B28 far)+0x3E8 ($4CF4) is 1–5: +0x197 := (+0x197 · (n + 1)) >> 2, +0x62 likewise; when either
  becomes 0 both := 1. That word is the **difficulty level**: tpov_009a:2272 (no Curse partner) is a five-entry level
  menu (keys N, S, V, A, C → 1–5) that sets it (DS:6E0F keeps the old byte). Scale (n + 1)/4: 1/2 at level 1, 3/2 at
  level 5. Which records have +0x18A = 1 is `cok-records.md`'s business.
- byte +0xDA ≠ 0: DS:8859 += 1 (cleared by 1C CLRMON).
- v2 copies (0 → 1), each: GetMem 0x199, record copied, +0xE3/+0xE5 and +0x143/+0x145 cleared, items rebuilt
  (0x3F bytes each, next +0x2A) and affects (9 bytes each, next +0x5), appended to DS:609A (next +0x17F), +0x137 :=
  DS:72EB, DS:43BE += 1. v3 goes to tpov_011f:01d0(DS:72EB, v3, a 12-character name copy).
- Then DS:72EB += 1, DS:8851 := 1, DS:6096 restored.
- The undead count DS:8859 goes up once per LOADMON (not per copy), and not at all when the cap stops the load.

Port (s219-A2): the shared `EncounterHost.LoadMonster` (Curse's shape) plus `CokEclMonsters` (the undead count;
`Level` maps the word 1–5 onto the shared five levels, so `DifficultyRules.ScaleMonster` gives (hp · (n + 1)) >> 2).
The program keeps the low byte where the product passes 255; the port stops at 255, as for SotSB
(`original-bugs.md`, "Scaled HP past 255"). Test `CokEclMonsterProgramTests` (same oracle).

### 7.13 Area loop and PROGRAM 0 (read s221 lane B)

- 24 COMBAT: Curse's shape with the changes listed in section 4, and its callees on oracles (ledger, all W).
- **The area loop** tpov_003e:3c28 is Curse's tpov_003c:3758 step for step, and its switch tpov_003e:3b47 is Curse's
  :3677 (every pass vector 4, then 0 and 1 while no NEWECL ran). $4BF2 = 0 starts script 0x24 (36); with the demo flag
  DS:4B4B set it starts 0x39 (57), vector 4 only, then the party is removed (tpov_00a4:3b0a(1, 0) per member). Port:
  `EclProfiles.Cok12.AreaLoop` (Curse's shape, `EclScriptSwitchShape.Cotab`, NewGameScript 36, NewGameAlternateScript
  57); the s218 `Unread` shape is gone. Test `CokProfileTests.Area_entry_starts_script_36_and_the_demo_script_57`.
  After a step the loop calls FUN_0000_7ea0(DS:1E5C) when x or y is negative or differs from the words at globals
  +0x1E0 / +0x1E2 ($4BF0 / $4BF1, which the overland step overwrote): FUN_0000_7ea0 is the sound player (Curse's
  FUN_0000_69b0; DS:577A the device type, 0xFF stop) and DS:1E5C the step sound, so the port's `SoundCue.Step`
  (s221 B3). **DS:4B57** is Curse's DS:4FE0 (leave the area / defeat): written by tpov_003e:2c80 (the party-wipe test:
  1 unless a member has +0x189), tpov_0047:0574 (after-combat defeat, from 0047:1968) and cleared by tpov_0061:05d3 /
  :0a0b; read by the run loop tpov_003e:3add (runs while 0), this loop, tpov_003e:191c and the redraw tpov_0102:00ba
  (draws only while 0). No PROGRAM id sets it (tpov_003e:3473 handles 0 and 9 only). Port: `Vm.LeaveArea`
  (EncounterHost sets it on a defeat), `RunLoopStopsOnLeaveArea` and `RedrawSkippedOnLeaveArea` on Cok12.
- **The command read tpov_0092:09ec** (s221 B3) is Curse's tpov_0099:08df with a "Move" sub-mode (DS:8858, UI only):
  $7EC9 := 0 first; in game mode 4 the 3D line (A area map, tests globals +0x1F6 = $4BFB; C cast, tests +0x188; V; E;
  S xors $7ECA with 1; L ors 2 into it, clock (2, 1), DS:4B43 := DS:4B3B) and the move keys Up forward
  (tpov_0092:0765, Curse's :0765), Down turn around (no sound), Left / Right turn with the step sound. In mode 3 the
  line is M / E and the keys Up, PgUp, Right, PgDn, Down, End, Left, Home set the facing 0..7 and end the read, but
  only while $4CF7 != 0 (the overland script ECL1 block 16 sets it, cok-moons.md); in any other mode, or with $4CF7 = 0, no key is
  read. It ends by clearing the text window (DS:884E, Curse's 8B80). Port: Cok12 `StepGameMode = 4`,
  `CommandLineGameMode = 4`, `OverlandReadCell = 0x4CF7`; `AreaLoop.CokOverlandMode` / `ReadsNoKey` / `EndsRead` and
  the travel commands (`AreaCommand.TravelNorthEast` .. `TravelNorthWest` for the diagonals). Tests
  `CokOverlandTests.The_area_loop_down_key_takes_the_overland_step_in_game_mode_3`.
- **PROGRAM 0, tpov_00a4:0000**: calls the entry stub :0000 of eleven units (tpov_00e6, 00a8, 00ba, 00db, 0105, 011f,
  009e, 00fd, 0116, 0124, 00f7) and nothing else: the overlay loads, no game state.
- **PROGRAM 0, tpov_00a4:01b4** (CoK's start menu / party hall; Curse's `tpov_00a7:01cc`, `cotab-start-menu.md`
  section 3). DS:4B49 is kept in a local and set to 0, DS:8985 := 0, DS:7140 (the debug flag) := 0. Thirteen
  entries: string[40]s at DS:0878 + 42·i, enabled bytes DS:08A1 + 42·i, letters C D M T K V A R L S B I E (and J):
  0 Create, 1 Drop, 2 Modify, 3 Train, 4 K, 5 View, 6 Add, 7 Remove, 8 Load, 9 Save, 10 Begin, 11 I, 12 Exit.
  Enabled bytes, each redraw:

  | Entry | With a current member (DS:6096/6098) | Without |
  |---|---|---|
  | 0 Create, 6 Add, 12 Exit | never written | same |
  | 1 Drop, 2 Modify, 5 View, 7 Remove, 9 Save, 10 Begin | on | off |
  | 4 K, and 3 Train (a copy of K's byte) | on when $7EA8 (area +0x550 of $7C00) ≠ 0 or DS:7140 | off |
  | 8 Load, 11 I | off | on |

  The menu is `tpov_00fd:1368` (rows 0x16 / 0x26, colours 0x0C / 9 / 0x0F / 10 / 0x0D). Keys: C `FUN_3738_06dd`
  (when DS:08A1), D `:2668`, M `:28fa`, T `:4d9e`, K `:5812`, A `:37a2`, I `:5cc7` (sizes, Curse pairs, K and I read: `cok-party.md`);
  V `tpov_00a8:0d74` after `tpov_00a8:36cc`; R: an NPC (+0xE7 ≥ 0x80) goes to Drop, anyone else through the roster
  writer `tpov_009e:0bed` then `tpov_00a4:3b0a(1, 0)`; L `tpov_009e:1b34`; S `tpov_009e:22de` (save, when the list is
  not empty); E: the yes / no `tpov_00fd:177f`, on Y with a party and DS:5885 = 0 a second yes / no whose N saves
  (`tpov_009e:22de`), then on Y the quit `FUN_0000_6140`; J: the command-line word compare, then DS:7140 toggled with
  one of two messages (`tpov_00e6:1827`). Any key other than E clears DS:5885 (Curse's DS:5D0B, "saved since").
  B leaves the loop when Begin is on and then (DS:8985 := 1) the party list is not empty or the demo flag DS:4B4B is
  set: **no $4CFD test** (Curse refuses Begin after the end game). On the way out: DS:4B49 restored; when DS:4B52 = 0 or
  DS:6E00 = 9, the redraw (`FUN_0000_15c4` when DS:4B49 = 3 and area +0x270 = 0, else `:14c2`) and the selected
  member's `tpov_00e6:07ba`; otherwise the redraw only when area +0x1E4 = 0 or +0x270 ≠ 0; then `tpov_00fd:0c7b`
  and $7EA8 := 0. Ported s221 G4: `CokStartMenu` (enabled bytes, Begin gate; test `CokStartMenuTests`); the
  Create / Drop / Modify / Train / K / Add / I routines are read (`cok-party.md`).

The class list (s219, read from START.EXE's data): DS:0F5A holds 17 names of 27 bytes each (String[26]), index =
the class byte +0x5B: 0 cleric, 1 druid, 2 fighter, 3 paladin, 4 ranger, 5 mage, 6 thief, 7 knight; the
multi-classes 8 cleric/fighter, 9 cleric/fighter/mage, 0x0A cleric/ranger, 0x0B cleric/mage, 0x0C cleric/thief,
0x0D fighter/mage, 0x0E fighter/thief, 0x0F fighter/mage/thief, 0x10 mage/thief. The first eight are the order of
the level bytes +0xF9..+0x100 (cleric +0xF9, mage +0xFE, knight +0x100, as the sheet tests them,
`cok-records.md`).

### 7.14 1C CLRMON (tpov_003e:12fe)

DS:4B43 (the script PC) += 1, DS:8859 := 0, DS:43BE := 0, DS:8851 := 0, DS:72EB := 8, FillChar(DS:6B0C, 0x1C, 0)
(the money) and the treasure list DS:6B28 freed node by node. The monster records stay on the party list. Port:
`CokEclMonsters.ClearMonsters` (the shared `EncounterState.Clear` plus the undead count); same test.

## Profile values

| Field | Value | Offset |
|---|---|---|
| ScriptBase / Regions | $4B00–$4EFF, $7A00–$7BFF, $7C00–$7FFF (words), $8000–$9DFF (bytes) | classifier tpov_004e:0718, OVR 0x9159 |
| ScriptPrefix | 2 | loader :03fb, OVR 0x8E3C |
| ScriptAreaSize | 0x1E00 | loader :036e, OVR 0x8DAF |
| VectorCount | 5 (DS:4B39–4B41) | init :027f–:02ea, OVR 0x8CC0–0x8D2B |
| InitVector | 4 | tpov_003e:3b8c, OVR 0x44F8 |
| OperandWidth | from address region | value fetch :0168, OVR 0x8BA9 |
| UnmappedRead | stack residue | reader :0fca, OVR 0x9A0B |
| Opcodes | `EclOpcodes.Sotsb` (dispatcher and IF-skip both SotSB's) | OVR 0x41D9, 0xA8B5 |
| ReturnOnEmptyStack | exits | RETURN OVR 0x14E4 → EXIT OVR 0x9BC |
| CallIds | 0x2E10, 0xB203, 0xC01E (one square forward), 0xC018, 0x6803 | CALL OVR 0x3C28 |
| ProgramIds | 0 (start menu / party hall), 9 camp; low byte | PROGRAM OVR 0x3E20 |
| ProgramIdsThatExit | {9} | OVR 0x3E54 |
| ProgramExitGuardCell | $4C38 | OVR 0x3E6C |
| Cells.OldScriptId | $4BF2 | NEWECL OVR 0x161D |
| Cells.ViewFlag | $4BE6 | LOADFILES OVR 0x16B3 |
| Cells.MapId | $4BC5 | OVR 0x16C4 |
| Cells.MapLoadedClear | $7EC9 | OVR 0x16D8 |
| Cells.WallFlags | [$4BE7, $4BE8] | OVR 0x16FD, 0x1709 |
| Cells.PartySize | $7F3E (lane B to confirm) | view case OVR 0x961E |
| Cells.SurpriseResult | $02CB (lost) | SURPRISE OVR 0x2275 |
| Cells.InitWrites | ($7EE1, 255), ($7ED2, 0), ($7ED3, 0), ($4BE5, 0) | init OVR 0x8C98–0x8CBB |
| Cells.InitSetsViewFlag | false | init OVR 0x8D2E (no write) |
| Cells.InitClears | ($4C00, $4C1F), ($7F79, $7F82) unless DS:4B52 | OVR 0x8D4F, 0x8D74 |
| ViewFlagGameModes | (3, 4) via DS:4B49 | writer OVR 0x9875 |
| RecordSize | 0x199 | survey-cok.md section 6 |
| ScriptBytesSaved | false (survey: the save drops the script bytes) | survey-cok.md section 6 |
| DiskCell | $7F12 (disk byte DS:5782) | view case OVR 0x960F |
| BankedKinds / DiskCheckedKinds | Curse's sets (wallset, monster, itemList, treasureList, effectList banked; script, map disk-checked): the ids decide, no builder asks for a disk | section 5 |
| CharacterView / Handlers | lane B / not set here | |
| AreaLoop | not read | |

## 8. Area names (s233)

Neither the program nor the scripts hold a name per area (as in the other games). By Curse's rule (s87 / s119) the importer
writes our own short names (`CokAreaNames`, at most 19 characters) where the script's own text, the text of the script that leads
there, or the Clue Book (1990; its map letters below) names the place. Read with `ecl.py --vm cok list` / `dis`.

| Script | Name | Source |
|---|---|---|
| 16 | WILDERNESS | the overland: its text asks at each place near by |
| 17 | CENTRAL OUTPOST | its text names the outpost; the Clue Book's central outpost (Sir Karl's) |
| 32 | THROTL | Clue Book A; its text names Throtl |
| 33 | THROTL TEMPLE | Clue Book B; the temple of the evil goddess, between 32 and 34 |
| 34 | THROTL CATACOMBS | Clue Book C; its text names the catacombs |
| 36 | SOLACE | the opening: its text names Solace (a new game's save row) |
| 48 | GARGATH | Clue Book D; its text names the gates of Gargath |
| 49 | GARGATH KEEP | Clue Book E; its text names the keep |
| 50 | JELEK | Clue Book F; its text names Jelek's armoury |
| 64 | NERAKA | Clue Book J; its text names the ruins of Neraka |
| 66 | NERAKA PRISON | Clue Book K; its text names the prison; from and to 64 |
| 67 | SIR DARGAARD'S TOMB | Clue Book G; its text names the tomb and Sir Dargaard |
| 68 | SOUTHERN OUTPOST | Clue Book I; its text names the inn of the Southern Outpost |
| 80 | SANCTION | Clue Book L; its text names the city |
| 81 | TEMPLE OF HUERZYD | Clue Book M (and N, the shadow people's tunnel, on the same map); its text names the temple |
| 82 | TEMPLE OF DUERGHAST | Clue Book O; its text names the temple and its dungeons |
| 96 | FLYING CITADEL | Clue Book P and Q; its text names the citadels over Kernen |
| 97 | KERNEN | Clue Book R; its text names the heart of Kernen |
| 98 | MYRTANI'S BASE | Clue Book S; 97's text names Myrtani's base, whose doors lead here |
| 99 | OGRE BASE | Clue Book H; 16's text names the ogre base |

Left unnamed on purpose (`Unnamed`; no place line in the shell, AREA n in a save list):

- 18: a switch between areas: no text, no map, it starts 68, 80 or 97 at once.
- 57: the unattended demo.
