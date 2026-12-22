# Survey: Secret of the Silver Blades (DOS, 1990): formats and ECL

Status: **survey**. Formats and the ECL VM only, no rules work. Its job is to place Silver Blades (SotSB)
between Pool of Radiance (PoR, `ecl-format.md`) and Pools of Darkness (PoD, `survey-pod.md`), so that each ECL change
in the module format's VM profiles (`docs/module-format.md` section 5.1) can be dated. Facts are read from the files and the
program; each one names its offset or tool. Anything not checked is marked `[?]`. Curse of the Azure Bonds (Curse, 1989)
appears where it dates a change (section 8; its own spec is `cotab-ecl.md`).

Main target: **v1.30** (1990-10, two 360K disks). The WizardWorks AD&D Collectors Edition vol. 1 disk (1992, "v1.3")
holds byte-identical `SECRET1.EXE`/`SECRET2.EXE` archives, so it is the same release. v1.00, v1.10 and v1.20 were
compared against it ("Versions"). Curse: v1.2 (1989-07, four 360K disks). Sources:
`reverse-engineering/dos/original-images/SOURCES.txt` (games `sotsb`, `cotab`). Unpacked copies only; the masters were
not touched.

Offsets: "OVR 0xNNNN" is a file offset in SotSB v1.30 `GAME.OVR` unless another game is named. "DS:NNNN" is the
program's data segment. VM addresses are written `$NNNN`.

## Sources

- The SotSB v1.00–v1.30 files and the Curse v1.2 files. Read with `tools/scripts/dax.py` and `geo.py` (both unchanged;
  they handle SotSB as is), `gbpic.py` (unchanged, art check), the EXEPACK routine in `gbitem.py` (for `START.EXE`,
  which holds the overlay stubs), and a plain 8086 disassembler (capstone) on `GAME.OVR`.
- `tools/scripts/ecl.py`, unchanged, imported read-only by a scratch script that swaps in the SotSB tables of section
  3 (BASE $8000, script end $9DFF, the operand counts and the IF-skip table). This is the same method as the PoD
  survey. All tables the swap needs are in this document.
- Our PoR spec `ecl-format.md` and the PoR v1.3 `GAME.OVR` (for side-by-side reads), `survey-pod.md`, `survey-dqk.md`.
- Gold Box Companion `formats.zip` record sizes (via `prior-art.md`): Curse 422, SotSB 439, PoD 510.

## 1. File inventory

The two disks hold `INSTALL.COM` and two PKZIP self-extracting archives, `SECRET1.EXE` and `SECRET2.EXE`. 7-Zip
extracts both (it warns about the SFX stub; every size matches the listing). The install is 50 files, ~1.2 MB. There is
no separate launcher: `START.EXE` is the program root and `GAME.OVR` its overlay file.

| File(s) | Holds | Container |
|---|---|---|
| `START.EXE` (72,097) | Program root, overlay stubs | MZ, EXEPACK-packed, Turbo Pascal |
| `GAME.OVR` (278,528) | Turbo Pascal overlay file (`TPOV` header; PoR's is `FBOV`), incl. the ECL VM | TP overlay |
| `ECL1.DAX`–`ECL3.DAX` | 22 scripts: ids 3, 16, 32–34 / 17, 48–52, 64–66, 68 / 80–82, 96–99 | DAX |
| `GEO1.DAX`–`GEO3.DAX` | 17 maps: ids 16, 32–34 / 48–50, 64–66, 68 / 80–82, 96–98 | DAX |
| `WALLDEF1–3.DAX`, `8X8D1–3.DAX`, `8X8D5.DAX` | Wall sets (blocks of 780, 1,560 or 2,340 bytes), 8×8 wall tiles; `8X8D5` holds only block 201 (the font, as in PoR) | DAX |
| `PIC1–5.DAX`, `BIGPIC1–3.DAX`, `CPIC1.DAX`, `SPRIT1.DAX`, `CHEAD.DAX`, `CBODY.DAX`, `COMSPR.DAX`, `DUNGCOM.DAX`, `SKY.DAX`, `TITLE.DAX` | Pictures, big pictures, combat icons, approach sprites, combat heads/bodies, combat sprites, combat ground, sky, title | DAX, EGA |
| `MON1CHA.DAX`, `MON1ITM.DAX`, `MON1SPC.DAX` | 70 monster records of **439** bytes; item lists (63-byte records); effect lists (9-byte records) | DAX |
| `ITEM1–3.DAX` | Placed treasure (63-byte item records) | DAX |
| `ITEMS` | Base item table, 2,050 bytes (PoR's size; content differs) | raw |
| `SOUND.DAX` | Title music: block 1 a music driver (AdLib, CMS, SSI-2001, Covox, Tandy, speaker; detected), block 2 its song file (`GLBR` instruments, `SLBR` songs; decoded, speaker and Tandy ported s155: sound.md section 9.5; the other outputs are not synthesized: a known feature gap, not play and not an open question, G9 s160) | DAX |
| `SAVGAMA.DAT`, `CHRDATA1–6.SAV`, `CHRDATA1/2/4.SFX` | Shipped party in slot A (section 6) | raw |

**DAX container: unchanged from PoR.** `dax.py` reads every file; all 665 blocks of the 37 DAX files extract
(scratch run of `dax.py extract`). Differences from PoR:
- **Disk files stay, three disks.** `ECL`, `GEO`, `WALLDEF`, `8X8D` and `ITEM` keep a digit. The program builds the
  digit from the disk byte DS:7420 (script loader OVR 0x93CF, item names OVR 0x2A9E, map loader OVR 0x40A74, wall-set
  loader OVR 0x40794, wall tiles OVR 0x43D5D; for the tiles disk 5 is read as 1). The font file `8X8D5` is opened by
  name from `START.EXE` (image 0x557A). Monster files are always `MON1…`: the `CHA` name is built from a constant "1"
  (OVR 0x25BDA); `ITM`/`SPC` presumably the same (not read; settled s173 by the files: the game ships only `MON1CHA`,
  `MON1ITM` and `MON1SPC`, so any other digit names no file).
- **Ids in groups of 16 per region** (1–4, 16–34, 48–68, 80–99), with ids unique over the three disks. Curse v1.2
  already does this (ECL1 80–82, ECL2 1–4, ECL3 16–21, …, ECL6 64–69). PoD keeps the groups and drops the digit.

## 2. Maps (GEO)

- **Same layout as PoR.** All 17 blocks are 1,026 bytes: u16 **0x0400**, then the four 256-byte planes (walls N/E,
  walls S/W, event byte, barriers). `geo.py list` reads them unchanged: header 0400 everywhere, wall nibbles, barrier
  bytes, one-way edges and locked doors as in PoR. PoD is the game that changes the prefix (0xDDCC etc.).
- **Wall sets as in PoR.** LOADFILES (0x21) and LOADPIECES (0x37) share one handler (OVR 0x18AA, 3 operands), as in
  PoR: LOADFILES loads GEO block o1 when o1 ≠ 255/127 and the 3D flag $4BE6 ≠ 0 (map id → $4BC5); LOADPIECES loads
  WALLDEF ids into slots 1–3 with PoR's rules (127 in slot 1 → block 0; 255 → slot empty; the two-flag case fills only
  slots 1 and 3, flags $4BE7–$4BE9). No outdoor branch was seen in LOADFILES (PoR's BACPAC case); SotSB has no
  `BACPAC` file. `geo.py refs` lists every script's LOADFILES/LOADPIECES. Script-to-map: the same id in most areas,
  plus block 48 loading maps 49 and 48, block 52 loading map 50 and block 99 loading map 98; scripts 17, 49, 50 load
  no map.
- **Edges.** The three map accessors (barrier OVR 0x3FCCB, wall OVR 0x3FDFC in `tpov_017e:0697`, event OVR 0x3FF00 in
  `tpov_017e:079a`; s155, `sotsb-view3d.md` section 4) wrap a coordinate outside 0..15, except while the **running script** (DS:A4C2) is 0 or
  **80**, when they return 0 off the map. PoR's rule has the same shape with scripts 0 and 10 (`geo-format.md`
  "Edges"). SotSB has no script 0, so only script 80 is affected. The step and `$7ED5` "left the map" logic: Curse's shape, read s127 (`sotsb-party.md` section 4, section 7; G9 s160).
- **Script-driven mode switch (new).** A write to $4BE6 that changes its value sets the game mode to 4 and keeps the
  old mode (OVR 0x9F68: DS:67E7 → DS:67E8). PoR's writer has no such case (PoR OVR 0x8174 tests only $49FD/$49FE).
  PoD's $0022 is the same idea in its new memory map.

## 3. ECL

### 3.1 Where the scripts live, block layout, vectors

- Scripts are blocks of `ECL<d>.DAX`, d = disk byte DS:7420. 22 blocks; raw sizes 680–7,678 bytes.
- **Block layout as in PoR, base moved:** u16 prefix **0x1388** in all 22 blocks, then the script, **loaded at VM
  $8000**. The script loader (OVR 0x939F) clears 0x1E00 = **7,680** bytes at DS:67D2, then copies block bytes from
  offset 2 (the prefix is dropped). The region classifier (OVR 0x9774) gives the script area **$8000–$9DFF**. Every
  read of a script byte uses `buffer + addr − 0x8000` (e.g. OVR 0x9099, IF-skip OVR 0xAFBC).
- **Five vectors** `01 01 lo hi` at $8000–$8013 in every block; init (vector 4) is $8014 in all 22. The script init
  (OVR 0x922C) sets PC = $8000 and reads five operands into DS:67D7–67DF. It also sets $7EE1 = 255 and
  $7ED2 = $7ED3 = 0, and, unless DS:67F0 is set, clears $4C00–$4C1F and $7F79–$7F82. These are PoR's cells ($6DE1,
  $6DD2/$6DD3, $4A00–$4A1F, $6E79–$6E82) moved with their regions (3.3). Vector roles: the area loop read s127 (`sotsb-party.md` section 4; G9 s160).
- A missing block makes the loader try again (OVR 0x9426 jumps back while the block is shorter than 2 bytes; the
  loader then always returns 1, OVR 0x9472, so NEWECL's failure branch OVR 0x1890 is dead code); there
  is no failure exit; whether the DAX reader asks for a disk meanwhile is machine side (G9 s160).

### 3.2 Operand encoding and strings: unchanged

The operand loader (OVR 0x9073) is PoR's: types 1, 2, 3 and 0x81 take 2 bytes, 0x80 a length byte plus packed text,
anything else 1 byte. The arrays moved (type DS:8FE9+k, low byte DS:9069+k, high byte DS:9029+k, string slots
DS:8FAC + 256·k). The value fetch (OVR 0x91AB) is PoR's too: types 1, 3 and 0x80 go through the memory reader with the
address only, types 2 and 0x81 give the raw word. So **types 1 and 3 fetch the same way and the width comes from the
address region**, as in PoR. Inline texts: 2,100, all within $20–$5F (decoder).

### 3.3 VM memory: PoR's regions, moved

Classifier OVR 0x9774, reader OVR 0xA0F1, writer OVR 0x9F3A (the same structure as PoR's 0x7BCE / 0x82DF / 0x814A):

| SotSB range | Cell | PoR range | Shift |
|---|---|---|---|
| $4B00–$4EFF | 16-bit, 1,024 words (DS:67C6) | $4900–$4CFF | +$0200 |
| $7C00–$7FFF | 16-bit, 1,024 words (DS:67CA), with the character redirections | $6B00–$6EFF | +$1100 |
| $7A00–$7BFF | 16-bit, 512 words (DS:67CE) | $9700–$98FF | −$1D00 |
| $8000–$9DFF | byte, the script | $9900–$B6FF | −$1900 |
| anything else | special cells, else stack residue | same | none |

- **Special cells (region 4) are PoR's**: $00B1, $00FB, $00FC, $033D (facing), $035F, $C04B/$C04C (x, y),
  $C04D, $C04E/$C04F, and on write $00B8/$00B9, $03DE (sound), $C059/$C05F (view colours), $D022 (reader OVR 0xA19D,
  writer OVR 0x9FF9). One change: **$C04D reads the raw facing when $4BE6 = 0 and facing / 2 otherwise** (OVR 0xA20C);
  PoR always halves it. PoD's $0011 has the same rule.
- **$C04E / $C04F are DS:89DA (the wall ahead) and DS:89DB (the event byte)** (s154, DOSBox-X traces
  `tests/fixtures-private/sotsb/dosbox-v1.3/`). A script that moves the party by SAVE to $C04B–$C04D leaves both
  stale; `CALL $2DCB` (`tpov_0050:33c6`, read s155) re-reads the event byte from the map always and the wall ahead
  only with a redraw flag up (DS:A4C6 / A4C9 / A4CB / A4CC / A4CE: Curse's five, without its DS:47FB test; then the
  view and the position line are drawn and the flags cleared). The host does the same (`EncounterHost`
  `CallRedrawSotsb`; `CombatRulesTests`). A SAVE to $C04B–$C04D raises that position flag (DS:A4CC, writer
  `tpov_007d:0ec7`; $C059 / $C05F raise DS:A4CB, $4BFD / $4BFE DS:A4CE), so the script's case gets both fresh. The
  accessors `tpov_017e:0697` (wall) / `:079a` (event) are PoR's 0x2ED72 / 0x2EE71: on the map the same bytes; off
  it they wrap unless DS:A4C2 is 0 or 0x50 (PoR: block 0 or 10); the host: the areas' `noWrapOffMap` (`SotsbImporter.NoWrapScripts` {0, 80}) → `AreaLoop.NoWrapOffMap` → `AreaMap.Bounded` (s154), and since s156 `EncounterHost.NoWrapOffMap` for the CALL re-reads (`EncounterRules.WallAt` had PoR's 0 / 10). SotSB's `CALL $C018`
  re-reads the wall ahead only while the word $4BE6 ([DS:67C6] + 0x1CC) is 0, not PoR's view-mode test (ported
  s155). LOADFILES (`tpov_0050:0c9f` → the map loader `tpov_017e:130a`, read s156) re-reads neither (its tail root:1c69 / tpov_0151:07c4 / :316a calls neither accessor, one level deep): they keep the old map's values until a step, a turn or a CALL (`SotsbVmTests`).
- **Unmapped read = stack residue**, as in PoR: the reader's result local is never set for an address with no case
  (OVR 0xA1DD, case $035F, sets nothing).
- New in region 0: a read of **$4BEA** returns the facing byte DS:89D9 (OVR 0xA10C).
- **Character view**: PoR's redirection scheme, same case offsets relative to the area base. Reads (OVR 0x9830) take
  `addr − $7C00` and map it into the **439-byte** record (e.g. case 0x18 → record 0x19, 0xA0 → 0xEE, 0xBB–0xC3 → words
  0x103–0x10B, 0xF7 → 0x14E, 0x11B → 0x1B6); the offsets inside the record are SotSB's. New cases over PoR: 0x15, 0x19,
  0x72, 0x73, 0x76, 0xC5, 0xC9–0xD0 (each a pair of record bytes chosen by a flag), 0xD6, 0x119. Writes (OVR 0x9D20)
  keep PoR's cases, with the byte range at 0x1B–0x65 (PoR 0x20–0x70), and add 0xC5 and 0x119. The disk cell is **$7F12**
  (case 0x312, PoR $6E12); writing $7F22/$7F24/$7F26 with a large value loads a wall set into slot 1/2/3, as PoR's
  $6E22–$6E26 (comparison against 0x80, OVR 0x9ED2).
- So a SotSB VM is PoR's VM with the region bases moved and a different record behind the redirection table. Script
  addresses differ by the shifts above; the addresses inside special handlers ($C04x, $03DE …) do not.

### 3.4 Control flow

- **Dispatcher:** OVR 0x458B, a compare chain on DS:8F63, like PoR's. It covers **0x00–0x41 except 0x1F**. 0x1F and
  ≥ 0x42 fall out of the chain without moving the PC (PoR's hang; the run loop read s157, `sotsb-party.md` section 5).
- **0x3C is a stub.** Its handler (OVR 0x4248) is an empty frame: it loads no operand and does not move the PC, so it
  behaves like an unhandled opcode, the same hang (`sotsb-party.md` section 5; not run in DOSBox). No SotSB script uses it.
  Curse's 0x3C (PROTECT) loads 1 operand and Curse's ECL1 block 80 uses it once.
- **RETURN with an empty stack ends the run.** The handler (OVR 0x170A) pops when the stack is non-empty and calls the
  EXIT handler (OVR 0xC0B) otherwise. Curse already does this (Curse OVR 0x133A → 0x8F8). PoR falls through.
- **IF-skip** (OVR 0xAFB0) keeps a separate operand-count table:
  - 1: 01, 02, 0A, 0E, 11, 12, 1D, 20, 2D, 32, **34**, **36**, 38, 39, 3C, 3F, 40
  - 2: 03, 08, 09, 0F, 10, 1F, 22, 41
  - 3: 04–07, 0B, **0C**, 21, 28, 2A, 2F, 30, 35, 37, 3B
  - 4: 14, 23 · 5: 2E · 6: 1E, 2C · 8: 27 · 14: 29
  - anything else (incl. **15, 25, 26, 2B**): the opcode byte only.

  **Mis-skips: 15, 25, 26, 2B (variadic, skip 0), 34 (1 of 2) and 36 (1 of 2).** PoR's 0C mis-skip is fixed (3).
  Curse v1.2's table is the same without 41 (Curse OVR 0xA1C2). The 34 mis-skip appeared when CLOCK took a second
  operand (Curse). The 3C entry (1) does not match its stub handler, which matters only for a skipped 3C. No IF in the
  SotSB scripts is followed by a mis-sized opcode (decoder check).
- **Variadic opcodes** as PoR: VMENU (count = operand 3), ON GOTO/GOSUB and HMENU (count = operand 2).

**Decoder check** (scratch table swap over `ecl.py`, section "Sources"). All 22 blocks decode with **0 errors, 0
overlaps, 0 unhandled opcodes**. 95.8 % of the 137,918 script bytes are reached on hard paths (15,322 instructions);
of the rest, 5,344 bytes are tables and 424 dead code. The result is the same with 0x3C left out of the table. Every
block's header is `0x1388` + five `01 01` vectors. The same swap decodes Curse v1.2's 25 blocks cleanly once 0x3C has
Curse's 1 operand (96.9 % on hard paths).

### 3.5 Opcode table: PoR → Curse → SotSB

"PoR" = PoR operand count (`ecl-format.md`). "Curse" = Curse v1.2 count, read from each Curse handler the same way.
"SotSB" = operands loaded by the v1.30 handler. "Skip" = SotSB IF-skip count. "Uses" = decoded instructions in v1.30.
Status: **same** = PoR's count, and where "read" the handler does PoR's job; **changed** / **new** as in the other
surveys. The program carries a debug name list (OVR 0x431CE): the PoR/Curse names in PoR order, with no entry for 0x1F
and LOAD PIECES moved up next to LOAD FILES, then DUMP, FIND SPECIAL, DESTROY ITEMS and ADD EP. Aligned on that order,
ADD EP is the 65th name and so 0x41. The names in the table follow `ecl-format.md`; the names from that list are given
for 3E–41.

| Op | PoR name / ops | Curse | SotSB | Skip | Handler | SotSB | Status | Uses |
|---|---|---|---|---|---|---|---|---|
| 00 | EXIT 0 | 0 | 0 | 0 | 0xC0B | End run, clear GOSUB stack | same (read) | 710 |
| 01, 02 | GOTO, GOSUB 1 | 1 | 1 | 1 | 0xCA1, 0xCC0 | PC from the raw field | same (read) | 2163, 1268 |
| 03 | COMPARE 2 | 2 | 2 | 2 | 0xCD7 | text compare when either is text | same | 1169 |
| 04–07 | ADD … MUL 3 | 3 | 3 | 3 | 0xD54 | DIV stores the remainder in $7F3F (view byte 0x67E) before the quotient, as Curse (read s160) | Curse's (read) | 316 |
| 08, 09 | RANDOM, SAVE 2 | 2 | 2 | 2 | 0xDF7, 0xE55 | | same | 152, 1407 |
| 0A | LOADCHAR 1 | 1 | 1 | 1 | 0xEA3 | as PoR, plus DS:A4D1 = "no member v" (section 10.4) | same (read) | 39 |
| 0B | LOADMON 3 | 3 | 3 | 3 | 0x1019 | list cap 63 (OVR 0x1038), as PoR | same (read) | 349 |
| 0C | SETUPMON 3 | 3 | 3 | **3** | 0xF7D | sprite, $7EC0/$7EC1 (PoR $6DC0/$6DC1), close-up | same (read), skip fixed | 236 |
| 0D, 0E | APPROACH 0, PICTURE 1 | 0, 1 | 0, 1 | 0, 1 | 0x1473, 0x14B3 | | same | 89, 125 |
| 0F, 10 | INPUTNUM, INPUTSTR 2 | 2 | 2 | 2 | 0x15B0, 0x15F6 | | same | 1, 6 |
| 11, 12 | PRINT, PRINTCLR 1 | 1 | 1 | 1 | 0x166E | | same | 480, 1179 |
| 13 | RETURN 0 | 0 | 0 | 0 | 0x170A | **empty stack: EXIT** (as Curse) | changed (Curse) | 278 |
| 14 | CMPAND 4 | 4 | 4 | 4 | 0x175D | | same | 70 |
| 15 | VMENU 3+n | 3+n | 3+n | 0 | 0x1BC4 | | same, mis-skip kept | 2 |
| 16–1B | IF = … ≥ 0 | 0 | 0 | 0 | 0x17BF | flags DS:8F5C–8F61; false → IF-skip | same (read) | 1976 |
| 1C | CLRMON 0 | 0 | 0 | 0 | 0x1F1F | | same | 239 |
| 1D | PARTYSTR 1 | 1 | 1 | 1 | 0x1F87 | | same | 0 |
| 1E | CHKPARTY 6 | 6 | 6 | 6 | 0x212C | | same | 13 |
| 1F | — | — | — | 2 | none | no handler | same | 0 |
| 20 | NEWECL 1 | 1 | 1 | 1 | 0x1837 | old id → $4BF2 (before the fetch), new id (low byte) → DS:A4C2 (read) | same | 78 |
| 21, 37 | LOADFILES, LOADPIECES 3 | 3 | 3 | 3 | 0x18AA | section 2; LOADPIECES has a third flag $4BE9 (section 10.4) | changed (read) | 20, 19 |
| 22 | PSURPRISE 2 | 2 | 2 | 2 | 0x2507 | | same | 0 |
| 23 | SURPRISE 4 | 4 | 4 | 4 | 0x25A3 | PoR's rule; result written to $02CB (lost, section 10.4) | same (read) | 0 |
| 24 | COMBAT 0 | 0 | 0 | 0 | 0x266B | | same | 258 |
| 25, 26 | ONGOTO, ONGOSUB 2+n | 2+n | 2+n | 0 | 0x2990 | | same, mis-skip kept | 186, 4 |
| 27 | TREASURE 8 | 8 | 8 | 8 | 0x2A48 | | same | 91 |
| 28 | ROB 3 | 3 | 3 | 3 | 0x2FDC | | same | 7 |
| 29 | ENCMENU 14 | 14 | 14 | 14 | 0x311C | | same | 6 |
| 2A | GETTABLE 3 | 3 | 3 | 3 | 0x1B1A | | same | 194 |
| 2B | HMENU 2+n | 2+n | 2+n | 0 | 0x1D8E | | same, mis-skip kept | 163 |
| 2C | PARLEY 6 | 6 | 6 | 6 | 0x3819 | | same | 1 |
| 2D | CALL 1 | 1 | 1 | 1 | 0x3FD1 | **raw ids** compared as `field − 0x7FFF`: $2DCB (view refresh), $B203 (sound, as PoR $BA03), $C018, $C01E (one square forward, as PoR), $6803 (Curse's, section 11). No $2C90, $8000, $8001 | same (read), ids changed | 152 |
| 2E | DAMAGE 5 | 5 | 5 | 5 | 0x398D | | same | 41 |
| 2F, 30 | AND, OR 3 | 3 | 3 | 3 | 0x1AAB | | same | 701, 584 |
| 31 | SPRITEOFF 0 | 0 | 0 | 0 | 0x3D11 | PC + 1, sprite flags as PoR | same (read) | 0 |
| 32 | FINDITEM 1 | 1 | 1 | 1 | 0x38B8 | | same | 1 |
| 33 | PRINTRET 0 | 0 | 0 | 0 | 0x3D6C | | same | 184 |
| 34 | CLOCK 1 | **2** | 2 | **1** | 0x3D37 | amount, unit | changed (Curse), mis-skip | 1 |
| 35 | SAVETABLE 3 | 3 | 3 | 3 | 0x1B78 | | same | 5 |
| 36 | ADDNPC 2 | 2 | 2 | 1 | 0x3E52 | | same, mis-skip kept | 5 |
| 38 | PROGRAM 1 | 1 | 1 | 1 | 0x41A1 | **ids 0 and 9 only**: 0 runs a program routine (OVR 0x41E5; SotSB's start menu as its hall, ported s156: `sotsb-town.md` section 8); 9 runs a routine with the PC saved around it (camp, as PoR's 9), then EXIT **only when $4C38 = 0** (OVR 0x422E). Any other id loads its operand and does nothing: the scripts use 0 (block 16) and **3** (block 3, the start script, $82E3), so PROGRAM 3 is a no-op. PoR: 0, 8, 9, and 9 always exits | same (read), ids changed | 2 |
| 39 | WHO 1 | 1 | 1 | 1 | 0x3DEC | | same | 15 |
| 3A | DELAY 0 | 0 | 0 | 0 | 0x3961 | PC + 1, one delay call | same | 267 |
| 3B | SPELL 3 | 3 | 3 | 3 | 0x3EC5 | | same | 4 |
| 3C | PROTECT 1 | 1 | **stub** | 1 | 0x4248 | loads nothing, PC not moved (3.4) | changed | 0 |
| 3D | CLEARBOX 0 | 0 | 0 | 0 | 0x3D97 | | same | 23 |
| 3E | — | 0 (DUMP) | 0 | 0 | 0x424F | DUMP: removes the current character from the party (section 10.4) | new (Curse), read | 2 |
| 3F | — | 1 (FIND SPECIAL) | 1 | 1 | 0x4282 | "=" if the current character has effect v, else "≠" (OVR 0x42BA) | new (Curse), read | 0 |
| 40 | — | 1 (DESTROY ITEMS) | 1 | 1 | 0x42D3 | every member's items of type v removed (section 10.4) | new (Curse), read | 1 |
| 41 | — | — | **2** | 2 | 0x43FF | ADD EP: o1 = 0 current character, else every party member; o2 = 16-bit amount, divided by the member's number of record bytes 0x111–0x117 that are > 0 and added to the dword experience at record 0x12C when record 0x1A7 ≠ 0 | **new in SotSB**, read | 40 |

Summary: SotSB has **65 dispatched opcodes** (0x00–0x41 without 0x1F), one of them a stub (0x3C). Of PoR's 61,
**59 keep PoR's count**; CLOCK (0x34) has a second operand and 0x3C is a stub. Four are added (3E–40 from Curse, 41
new). RETURN, the CALL
id set and the PROGRAM ids differ in behaviour. Every opcode PoD changes in count or meaning (0C, 1D, 21, 22, 23, 27,
29, 2C, 31, 37, 3C) is still PoR's in SotSB, except 0x3C, which SotSB already stubs. The table is identical in
v1.00–v1.30 (section "Versions").

## 4. Art

All picture families are **PoR's DOS EGA formats**: `gbpic.py` decodes every block of `PIC1–5`, `BIGPIC1–3`, `CPIC1`,
`SPRIT1` (3 distance frames each), `CHEAD`, `CBODY`, `COMSPR`, `DUNGCOM`, `SKY`, `TITLE` and `8X8D1–3` with no
failure. The only block it skips is `8X8D5` block 201, the 1-bit font, as in PoR. Encounter pictures are 88×88 with
1–8 frames, big pictures 304×120, title 320×200. `dos-graphics-survey.md` already lists SotSB as EGA 16 only. The PoR
importer's art path should take SotSB as it is. Per-asset palette work starts with the VGA games (PoD, DQK).

**The 3D view** (s155): `sotsb-view3d.md`. Curse's view and backdrop with moved tables. The piece table is at DS:0AD8
in the expanded image (EXEPACK hides it in the file), the sky list at DS:0AA8 and the font in `8X8D5`. SotSB has no
8X8D block 1. The importer writes `rules/view.json`, and the composer matches the program under unicorn.

## 5. Records

| Record | PoR | Curse | SotSB | PoD | Where checked |
|---|---|---|---|---|---|
| Character / monster | 285 | 422 | **439** (0x1B7) | 510 | `CHRDATA1–6.SAV` and all 70 `MON1CHA` blocks = 439; Curse `SAVE\CHRDATA*.SAV` = 422 |
| Item, in DAX and in memory | 63 | 63 (`cotab-character-format.md`) | **63** | 17 in DAX, 63 in memory | `MON1ITM` and `ITEM1–3` block sizes are all multiples of 63 |
| Effect | 9 | 9 (`.FX`) | 9 (`.SFX`) | 9 (`.EFX`) | file sizes 9 and 27 |

- ADD EP (0x41) and the character view (3.3) touch record 0x111–0x117 (class levels), 0x12C (experience, dword),
  0x1A7 and the next-pointer at 0x19D (party walk, OVR 0x44D1). The full layout: `sotsb-party.md` section 1 (s154, from the Curse import `tpov_00f8:13c3`).
- The member files are `CHRDATxn.SAV` + `.STF` (items) + `.SFX` (effects); no item file is shipped (the party
  carries nothing). **Correction (s154, `sotsb-save.md` section 2):** the item records in `.STF` and in memory are **67 bytes
  (0x43)**, not 63 (LoadChar `tpov_00f8:1ceb`, the room count `:2de3`); the DAX blocks (`MON1ITM`, `ITEM1–3`) stay
  63-byte records (every block round-trips at 63, s154 import).

## 6. Save game

Writer OVR ≈0x26AE0 (the block writes from OVR 0x26B15):

| Offset | Size | Content |
|---|---|---|
| 0 | 1 | Disk byte DS:7420 (also copied to $7F12 just before the write, OVR 0x26B07) |
| 1 | 2048 | $4B00–$4EFF, one u16 per address |
| 2049 | 2048 | $7C00–$7FFF |
| 4097 | 1024 | $7A00–$7BFF |
| 5121 | 5 | Position DS:89D7 (x, y, facing, two view bytes) |
| 5126 | 1 + 1 | Game mode bytes DS:67E8, DS:67E7 |
| 5128 | 12 | Wall-set slots 1–3, two words each (DS:89DC–89E7: the WALLDEF id per slot, 0xFFFF = empty) |
| 5140 | 1 | Party count |
| 5141 | 328 | 8 × 41-byte names of the member files |

The total is **5,469 bytes = the shipped `SAVGAMA.DAT`**, whose party count (6) sits at 5,140. That is the offset PoD's
loader seeks to in a SotSB save (`survey-pod.md` section 5), which confirms the layout from the other side.

- **No script bytes are saved.** PoR saves its 7,680-byte script area (13,137 bytes). Curse v1.2's `SAVGAMA.DAT` is
  13,149 = 5,469 + 7,680, and its writer has a 0x1E00-byte block write (Curse OVR 0x1FD44). So **SotSB reloads the script by id**; Champions of Krynn
  (1990, the same 5,469 bytes) already did, so it is the first game found (`survey-cok.md` section 6).
- **The script id is kept in VM word $4BF2.** NEWECL stores the old id there (OVR 0x184E) and the area loop stores the
  running id after each run (OVR 0x48D3, 0x4AEE). On entry the area loop loads script $4BF2 (OVR 0x4A50). If $4BF2 = 0
  (a new game), it starts **script 3 on disk 1 or script 17 on disk 2**, chosen by DS:67E9 (OVR 0x4A1C): the
  demo flag, set by the title menu's D (`sotsb-party.md` section 4); script 17 is the real game's start.
- Before writing, the program also copies DS:67D6 (the game speed) to $4BFC and DS:67EB × 2 + DS:67ED to $4BFF
  (OVR 0x26AE0); the loader reverses it (OVR 0x2647D); DS:67EB / 67ED are the pictures and animation flags (`sotsb-save.md` section 1).
- The writer and loader read whole (s154): **`sotsb-save.md`** (the mode bytes are DS:67E8 then DS:67E7; the loader
  reloads map and wall sets without Curse's mode test; LoadChar, the join, the member files, the new game).

## 7. The program

- `START.EXE`: Turbo Pascal, EXEPACK-packed (79,824-byte image after `gbitem.py`'s unpacker). It holds the overlay
  stubs: header +4 = the unit's file offset in `GAME.OVR`, +0xC = entry count, 5-byte `INT 3F` entries from +0x20.
  The ECL helpers are stub 0x7D (loader = entry 2 at OVR 0x9073, value fetch OVR 0x91AB, script init OVR 0x922C,
  script loader OVR 0x939F, reader OVR 0xA0F1, writer OVR 0x9F3A, IF-skip OVR 0xAFB0). The dispatcher and the
  handlers are in the unit at OVR 0xC0B–0x4D07 (stub paragraph 0x50; EXIT is its first routine, the dispatcher sits
  at OVR 0x458B).
- `GAME.OVR` begins `TPOV` (PoR's `FBOV`); the file layout is otherwise the same kind.

## Versions

| Version | Differs from v1.30 in |
|---|---|
| v1.00 (1990-06) | `START.EXE`, `GAME.OVR`, `ECL2.DAX` block 48, `ECL3.DAX` block 82 |
| v1.10 (1990-06) | `START.EXE`, `GAME.OVR`, `ECL2.DAX` block 48 (same as v1.00's) |
| v1.20 (1990-07) | `START.EXE`, `GAME.OVR` |
| v1.3 WizardWorks (1992) | nothing (byte-identical archives) |

In every version the dispatcher covers the same opcodes with the same operand counts (scan of each handler), the
IF-skip table has the same entries (v1.00, v1.10, v1.20 and v1.30 compared), and the decoder check passes with 0
errors (v1.00/v1.10: 137,912 bytes, 15,321 instructions). So **one VM profile serves every SotSB release**; the script
changes are content only (blocks 48 and 82 not compared in detail: rule (b), script data the VM runs from the player's own files,
whatever their version, G9 s160).

## 8. Dating the ECL changes: PoR → Curse → SotSB → PoD → DQK

The Curse column is read from v1.3 (`cotab-ecl.md`, which also checks v1.2 against it: the same VM, identical ECL
files; the file side is `survey-cotab.md`). This survey's own Curse v1.2 check agrees (dispatcher Curse OVR 0x3BEF,
handler counts, IF-skip Curse OVR 0xA1C2, classifier Curse OVR 0x8929, RETURN Curse OVR 0x133A, save size and
writer).

| Feature | PoR (1988) | Curse (1989) | SotSB (1990) | PoD (1991) | DQK (1992) |
|---|---|---|---|---|---|
| Script base, prefix, area | $9900, 0x1388, 7,680 | **$8000**, 0x1388, 7,680 | same as Curse | same | $8000, none, 12,003 |
| Memory map | 4 word/byte areas $4900/$6B00/$9700/$9900 | **same areas moved**: $4B00, $7C00, $7A00, $8000 | same as Curse | **byte globals $0001–$0400 + character window $0401–$0800** | as PoD (translated character view) |
| Operand width | from the region | from the region | from the region | **from the operand type** | from the type |
| Unmapped read | stack residue | stack residue (reader OVR 0x8FEE; v1.2 0x9117) | stack residue | **0** | 0 |
| Special cells | $C04B… | PoR's set; $4BE6 mode switch (3 or 4) (`cotab-ecl.md` section 3) | PoR's set; $C04D raw outdoors (new), $4BEA facing, $4BE6 mode switch | moved into the globals; same ideas | as PoD |
| Character view | $6B00 redirections, 285-byte record | $7C00, PoR's case offsets into the 422-byte record (section 4 there) | $7C00 redirections, 439-byte record | raw 510-byte window, write whitelist | 58 translated fields |
| Disk files | 8 disks | 6 disks, ids in groups of 16 | 3 disks, groups of 16 | **one file per kind** | HLIB, no disks |
| Opcodes | 0x00–0x3D w/o 1F (61) | **+3E, 3F, 40**; CLOCK 2 ops | **+41** (ADD EP); **3C stubbed** (65 dispatched) | +1F (journal); 0C, 1D, 21, 22, 23, 27, 29, 2C, 31, 37, 3C changed (66) | as PoD (66) |
| IF-skip mis-skips | 0C, 15, 25, 26, 2B, 36 | 15, 25, 26, 2B, **34**, 36 (0C fixed) | as Curse | 15, 25, 26, **27**, 2B, **31**, 34, 36 | **none** |
| RETURN on empty stack | falls through | **EXIT** | EXIT | EXIT | EXIT |
| CALL ids | raw: $2C90, $8000, $8001, $BA03, $C018, $C01E | raw: $2E10, $8000, $8001, $B200, $C018, $C01E, $6803 | raw: $2DCB, $B203, $C018, $C01E, $6803 | **small ids 1, 2, 3** | 1, 2, 3 |
| PROGRAM ids | 0, 8, 9 (9 exits) | 0, 3, 8, 9 (3 and 9 exit) | 0, 9 (9 exits only if $4C38 = 0) | 0, 1, 2, 9 | 0–3, 9 (9 exits on a flag) |
| LOADMON list cap | 63 | 63 | 63 | 48 | not read (a later game's column, read with its port) |
| Script saved with the game | yes (13,137) | yes (13,149) | **no: reload by id ($4BF2)** (5,469) | no (1,364) | no |
| GEO prefix | 0x0400 | 0x0400 | 0x0400 | 0xDDCC etc. (ignored) | 6-byte header |
| No-wrap scripts | 0, 10 | 0, 10 (no such block) | 0, 80 | not read (later game) | not read (later game) |
| Art | EGA | EGA | EGA | **VGA 256** | VGA |

So the late-engine VM (PoD/DQK) is reached in three steps: **Curse** moved the regions and added the Curse opcodes
and RETURN-exits; **SotSB** added ADD EP, stubbed PROTECT and stopped saving the script; **PoD** rebuilt the memory
model (byte globals, type-driven width, record window), turned the encounter opcodes into UI primitives and moved to
single files. DQK then fixed the IF-skip.

## 9. Module-format and VM implications

**Built: the profile `ecl-sotsb-1.3`** (`EclProfiles.Sotsb13`, `EclOpcodes.Sotsb`). It holds
the layout, the four regions (script region not saved), the opcode rows of 3.5 and the IF-skip chain of 3.4 as data,
`ReturnOnEmptyStack = Exits`, the CALL ids, PROGRAM ids 0 and 9 with the exit guard $4C38
(`ProgramExitGuardCell`), the disk cell $7F12 and the banked kinds. 0x3C has no row (its handler neither loads an
operand nor moves the PC); it keeps the name PROTECT and IF-skip 1. The headless VM runs the profile
(section 10). `EclDecoder` / `EclAnalysis` take a profile, `goldbox-tools ecl-check GAMEDIR --vm ecl-sotsb-1.3`
and `ecl.py … --vm sotsb` decode the 22 v1.30 blocks with 0 errors, 0 overlaps, 0 unhandled opcodes and 0 IF-skip
hazards (137,918 bytes, 15,322 instructions, 132,135 bytes on hard paths). `SotsbProfileTests` checks this on the
player's files (`GOLDBOX_SOTSB_DIR`, skipped without). The scripts use CALL $2DCB, $B203 and $C01E only, and
PROGRAM 0 and 3. The IF-skip chain, the CALL compares and the PROGRAM cases were re-read in v1.30 for this.

1. **`ecl-por-1.3` is the template for a SotSB profile, not the PoD one.** A SotSB VM is PoR's code with: script base
   $8000, the three word areas moved (table 3.3), the IF-skip table of 3.4, RETURN-exits, CLOCK with 2 operands, the
   0x3C stub, 3E–41 handlers, SotSB's CALL and PROGRAM ids, and a redirection table into the 439-byte record. The
   regions, special cells, residue and width rule stay PoR's. In `EclProfile` the layout, regions, disk cell, opcode
   and IF-skip tables, width rule (`FromAddressRegion`) and unmapped read (`StackResidue`) are data that fits SotSB;
   the redirection list, the special-cell changes and the handlers are built (section 10).
2. **Region base offsets are a profile field, not a constant.** The same special-cell addresses ($C04B…) sit next to
   moved areas, so "move every address" does not work; the profile must give each region's base.
3. **Banks stay.** SotSB keeps disk digits for ECL, GEO, WALLDEF, 8X8D and ITEM (3 disks), and a fixed `MON1`. Its
   script and map ids are unique across disks (as PoR's), so the PoR import rules for banks apply unchanged.
4. **Saves reload by id from SotSB on.** The engine save must already handle "no script bytes, script id in a VM
   cell" for the second game of the series. The new-game start (script 3 or 17 by a program flag) is the same kind of
   start-up question as PoR's (`module-format.md` section 18).
5. **The no-wrap rule is per running script.** PoR {0, 10}, SotSB {0, 80}; the accessors test the running script id,
   not the map. The module already keys it that way (`noWrapOffMap` in `areas/<id>.json`, one area per script), so a
   SotSB importer only needs its own id set.
6. **Character transfer:** Curse 422 → SotSB 439 → PoD 510. SotSB's import of a Curse character is `tpov_00f8:13c3`
   (read s154: the field mapping, the race renumbering and what it leaves out, `sotsb-party.md` section 1); its caller and the
   file handling around it: the start menu's Add from Curse, ported s157 (`sotsb-start-menu.md`).

## 10. Handlers in the headless VM

`EclHandlerSet.Sotsb` runs in `EclVm` / `EclMemory`: PoR's handlers, with SotSB's branching off where the program
differs. Everything below was read from v1.30 `GAME.OVR` for this; the VM code cites the same offsets. Tests:
`SotsbVmTests` (one per handler, and with `GOLDBOX_SOTSB_DIR` every vector of the 22 blocks headless from the shipped
`SAVGAMA.DAT` and its six `CHRDATA` members, plus a seeded exploration: no fault, no unhandled opcode, no access to
PoR's $4900–$4AFF or $6B00–$6EFF).

### 10.1 Memory

- Areas by role: globals $4B00 (DS:67C6), character view $7C00 (DS:67CA), $7A00 (DS:67CE), script $8000 (DS:67D2).
  The fetch is `buffer + A − 0x8000`.
- **$4CF4** (globals word 500) is the difficulty level of camp Alter > Level (0–4, VETERAN = 2 for a new game):
  LOADMON scales hostile monsters' HP by it and the scripts read it (`sotsb-difficulty.md`).
- Region 0: a read of **$4BEA** gives the facing byte DS:89D9 (OVR 0xA10C). A write of $4BFD / $4BFE sets the sky
  redraw flag DS:A4CE (OVR 0x9F61, PoR's DS:84E8). A write to **$4BE6** that changes it copies the game mode DS:67E7
  to DS:67E8 and sets DS:67E7 = 4 before the store (OVR 0x9F68); `EclMemory.GameMode` / `PreviousGameMode`.
- Special reads (OVR 0xA19D): PoR's list. $00B1 / $00FB / $00FC read DS:8F52 / 8F4E / 8F50, which no byte of
  `GAME.OVR` or `START.EXE` writes (searched): 0, as in PoR (no writer: settled G9 s160). **$C04D** is the raw facing while
  $4BE6 = 0, else facing div 2 (OVR 0xA20C). $035F and $C059 have a case with no value (residue), as in PoR.
- Special writes (OVR 0x9FF9): PoR's list and rules ($03DE → DS:A4B0, $00B8 → A4B2, $00B9 → A4B4; $C04B/$C04C →
  x / y and DS:A4CC; $C04D → facing (v mod 4) × 2; $C059 / $C05F → DS:8F4C / 8F4D and DS:A4CB; $00FB, $00FC, $00B1,
  $D022 nothing). $C05A (written by blocks 80–82) has no case.
- Texts (OVR 0xA628 reads a type-0x81 text, OVR 0xA264 is SAVE's text store): $7C00 is the current character's name
  (at most 15 characters), as PoR's $6B00. A word-area text ends at a **0 word** (OVR 0xA664 compares the word; the
  character is the low byte). An empty text stores only the terminator (OVR 0xA29A skips the loop; PoR's byte
  counter underflows there).

### 10.2 The $7C00 character view

Reader OVR 0x9830 (k = address − $7C00; the record is the current character's, pointer DS:7D38). An offset with no
case reads the cell; a case that sets no value reads residue.

| k | Value | k | Value |
|---|---|---|---|
| 0x15 | rec 0x13 | 0xC9, 0xCA, 0xCB, 0xCC, 0xCF, 0xD0 | f · rec a + rec b (signed bytes), (a, b) = (0x11D, 0x116), (0x118, 0x111), (0x11E, 0x117), (0x11A, 0x113), (0x11B, 0x114), (0x11C, 0x115) |
| 0x18 | rec 0x19 | 0xD6, 0xD8 | rec 0x11F, 0x120 (signed) |
| 0x19 | rec 0x1B | 0xF7 | word rec 0x14E |
| 0x72, 0x73 | rec 0x6B, 0x6C (signed) | 0xF9 | rec 0x150 |
| 0x76 | rec 0x70 | 0x100 | 0 while DS:A4D1 is set; else rec 0x1A6 mapped 0→1, 3→6, 4→5, 5→4, 6→3, 7→7, 8→2, other → 0 |
| 0x9B | rec 0xE9 | 0x10C | 0x80 if rec 0x1A8 = 0 and rec 0x1A9 ≠ 0; 0x81 if rec 0x1A8 = 1; else 0 |
| 0xA0 | rec 0xEE (signed) | 0x10D | residue (case, no value) |
| 0xA5–0xAC | rec 0xF3–0xFA (code: 0xF2 + k − 0xA4) | 0x119, 0x11B | rec 0x1B5, 0x1B6 |
| 0xB8 | rec 0xFF | 0x2B1, 0x2B4 | members before the current record in the list (OVR 0x97CF; the list length if it is not listed) |
| 0xBB–0xC5 (odd) | words rec 0x103–0x10D | 0x2CF | PoR's $6DCF table keyed by rec **0x1B** (3→0 … 18–25→60), else residue |
| | | 0x312 | the disk byte DS:7420 |
| | | 0x33E | the cell $7F3E (party size) |

f (OVR 0x3CBB6): 1 when L > rec 0xEF (signed), else 0; L (OVR 0x3CB44) is 0 unless rec 0x6B = 6, then the first
non-zero of rec 0x111–0x116 (rec 0x117 when all six are 0). Ported as computed; named s173 by the record layout (race 6 = human,
0x111.. the current class levels, 0xEF the level at the class change, Curse's 0xE6): a dual-class human whose new
class has passed the old one, the same test as the old-class test `tpov_0164:0d6b` (sotsb-party.md section 7). 0xCD and 0xCE have no case.

Checked against the program: `tools/scripts/sotsb_view_oracle.py` runs OVR 0x9830 and 0x9D20 under unicorn on
random party records; `SotsbViewProgramTests` compares every handled read (516, all but the two residue cases) and
18,480 writes (record bytes, disk bytes, DS:A4B7, wall-set loads) with `EclMemory`: all equal.

Writer OVR 0x9D20, after the cell is stored: k = 0 with value 0 → DS:A4B7 (LOADCHAR's removal arm, PoR DS:84D3);
0x1B–0x65 → rec 0x1E + (k − 0x1B); 0xB8 → rec 0xFF (v − 0x32 when v > 0xB2); 0xBB–0xC5 odd → words rec 0x103–0x10D;
0xF7 → word rec 0x14E; 0xF9 → rec 0x150; 0x100 with v = 1 → rec 0x1A6 = 0, rec 0x1A7 = 1; 0x10C with 0 / 0x80 /
0x81 → rec 0x1A8, 0x1A9 = (0, 0) / (0, 1) / (1, 1); 0x119 → rec 0x1B5; **0x312 → the old disk to DS:7421, then
DS:7420 = (low byte + 1) div 2** (START 0640:0AB0); 0x322 / 0x324 / 0x326 with v > 0x80 → wall set v AND 0x7F into slot
1 / 2 / 3 (OVR 0x4077E). There is no case like PoR's $6C00 = 0 (DS:84D2): its SotSB twin DS:A4B6 is only ever
cleared in `GAME.OVR` and absent from `START.EXE` (byte search), so LOADCHAR's removal is unreachable (G9 s160).

### 10.3 Control flow and the script init

- **Script init** OVR 0x922C: DS:A4C6, A4C8, A4B6, A4B7 cleared, $C059 / $C05F colours 0x41 / 9 and DS:A4CB set, PC =
  $8000, the GOSUB list and the flags cleared, **$7EE1 = 255, $7ED2 = $7ED3 = 0, $4BE5 = 0**, the five vectors read;
  then, unless DS:67F0 is set, $4C00–$4C1F and $7F79–$7F82 cleared. **No $4BE6 write** (PoR sets $49E6 = 1). These
  writes go straight into the arrays (no writer cases apply to them). DS:8F67 = 8 and DS:90AA = 0 (not VM cells; named s173 by
  their readers, sotsb13 xrefs): DS:8F67 is LOADMON's next monster icon slot (`tpov_0050:040e` stores it in +0x155,
  sotsb-party.md "LOADMON's monsters"), DS:90AA the `var` result of the target pick DS:8A8E (the breath `tpov_0113:61ae`,
  sotsb-spells.md), which the aim walk `tpov_00c9:302d` and the breath clear to 0; neither is a VM cell.
- **RETURN** OVR 0x170A: pops when the GOSUB list is non-empty, else calls EXIT (0x0C0B).
- **EXIT** OVR 0x0C0B: as PoR (restore the selected character when DS:59B6, the GOSUB list freed, stop flag, text
  cursor to column 1 row 17). DS:59B6 / DS:59BB are PoR's DS:4430 / DS:4436.
- **NEWECL** OVR 0x1837: $4BF2 = the running id (byte DS:A4C2) before the operand's value is fetched; the new id is
  the value's low byte; load, script init, stop flag DS:59B4 and changed flag DS:59B5 set.
- **0x3C** has no row (empty frame at OVR 0x4248): an unhandled opcode in the VM. At run time it and 0x1F hang the
  program: the run loop `tpov_0050:3bf2` fetches the same byte forever (`sotsb-party.md` section 5).
- **PROGRAM** OVR 0x41A1: compares the operand's **low byte**; 9 runs camp with the PC saved around it, then EXIT only
  while $4C38 = 0 (OVR 0x422E). Camp (OVR 0x4136) runs script vectors 2 (DS:67DB) and 3 (DS:67DD) through OVR 0x47FD
  (the VM runs vectors 2 and 3 around the camp, `EclVm` PROGRAM 9). DS:A4D4 (the walk line) is saved and restored
  around the handler: the Client has one command line (s156), not play (G9 s160).
- The area loop `tpov_0050:3db9` (OVR 0x49C4) and the script switch `tpov_0050:3c5c`: Curse's, read whole
  (`sotsb-party.md` section 4). DS:67E9 is the demo flag (new game: script 17 on disk 2, the demo script 3 on disk 1).

### 10.4 Opcodes

- **CLOCK** OVR 0x3D37: two plain value fetches (low bytes) to OVR 0x2BA0D (amount, unit); no residue index as in
  PoR. `IEclHost.AdvanceClock`; the routine is `tpov_010c:033b`, the clock (`sotsb-party.md` section 4, `GameClock`; G9 s160).
- **LOADCHAR** OVR 0xEA3: PoR's walk (member v AND 0x7F becomes current when listed), and DS:A4D1 = 0 when it is,
  1 when not (`EclMemory.MemberMissing`, read by $7D00). Removal with bit 0x80 and DS:A4B6 and A4B7 set: OVR 0x20E40
  with (0, 1), then the party list redraw OVR 0x38915.
- **Removal** OVR 0x20E40(a, b): the current record is unlinked; its predecessor becomes current, or the new head
  when it was the head; $7F3E − 1 when a = 0; with b ≠ 0, rec 0x155 goes to OVR 0x42CC0 first (the
  combat icon slot freed: memory only); a nil current then becomes the head. This is PoR's 0x1CC10 rule (`EclPartyRules.RemoveCurrent`).
- **SURPRISE** OVR 0x25A3: PoR's rule (dice OVR 0x36FAE = PoR's: count × (Random(sides) + 1)), but the result goes
  through the writer to the constant **$02CB** (OVR 0x2658), which is no cell and no special write case: lost.
  PoR wrote $6DCB; the constant was not moved with the regions. No script uses SURPRISE.
- **LOADFILES / LOADPIECES** OVR 0x18AA: all three values fetched (low bytes), DS:59B7 set. LOADFILES (DS:59B9):
  o1 not 255/127 and $4BE6 ≠ 0 → $4BC5 = o1, map o1 loaded (OVR 0x40A6D), $7EC9 = 0; no outdoor branch.
  LOADPIECES (DS:59B8): o1 = 127 → set 0 into slot 1 only. Else with $4BE7 and $4BE8 ≠ 0: slot 1 = o1 (255 empties);
  then with **$4BE9 ≠ 0** slots 2 and 3 get o2 / o3 only when not 255/127 (else untouched), with $4BE9 = 0 slot 3 = o3
  (255/127 empties). Otherwise slot k = o_k, **255 or 127 empties it**. After both ran with DS:67E8 = 3 a redraw
  follows (OVR 0x1A68, display).
- **FINDITEM** OVR 0x38B8: PoR's (item list rec 0x161, next +0x2A, type byte +0x2E).
- **DUMP (3E)** OVR 0x424F: PC + 1; the removal OVR 0x20E40(0, 1) on the current character; the new current one
  becomes the selected one (DS:59BB); party list redraw (OVR 0x38915).
- **FIND SPECIAL (3F)** OVR 0x4282: flags cleared; "=" when the current character's effect list (rec 0xFB, next +5)
  holds an effect whose byte 0 is the operand's low byte (OVR 0x3AA19), else "≠".
- **DESTROY ITEMS (40)** OVR 0x42D3: for each member in list order, each item whose byte +0x2E is the operand's low
  byte is unlinked and freed (OVR 0x3966C) with that member current; a readied one (byte +0x34 ≠ 0) goes through
  OVR 0x28D70 first (the unready `tpov_0100:1c0f`); after each member OVR
  0x3A292 runs on it (the stat recalculation `tpov_0151:2141`): both wired (`sotsb-save.md` section 2b); the old current character is restored.
- **ADD EP (41)** OVR 0x43FF: amount = operand 2 (16-bit, fetched first), who = operand 1's low byte. Text cursor to
  column 1 row 17, then the whole-party message (OVR 0x43AF) or the one-member message with the name (OVR 0x43DB),
  shown through START 0540:04B9 and 0540:0BF7 (display; `IEclHost.ExperienceMessage`). Per member: share = amount div
  (count of rec 0x111–0x117 above 0 as signed bytes; the loop runs k = 0 … 6), **a divide fault when the count is 0**
  (even with rec 0x1A7 = 0: the div comes first); when rec 0x1A7 ≠ 0 the dword at rec 0x12C gets the share (add
  with carry). Rec 0x1A7 is "in play" (`sotsb-party.md` section 1).
- **CALL** OVR 0x3FD1: ids as the profile lists ($2DCB view refresh, $B203 sound by $03DE 8 / 10, $C01E one square
  forward via OVR 0xAD2B, $C018 re-reads the wall ahead only while $4BE6 = 0, $6803 cycles an animation table
  DS:89F2 / 89F4 / 89F5, display); effects are the host's.
- **The record opcodes** PARTYSTR, PSURPRISE, CHKPARTY, ROB, DAMAGE, SPELL and ADDNPC: read for the 439-byte record
  and run on the party (`sotsb-party.md` section 2–3; matched under unicorn). The scripts use CHKPARTY 13×, ROB 7×, DAMAGE
  41×, SPELL 4×, ADDNPC 5×.

## Open (sorted G9 s160: `sotsb-g9-gate.md` Part B)

- DESTROY ITEMS' unready (OVR 0x28D70) and per-member routine (OVR 0x3A292); PROGRAM 0 details;
  $4BFC/$4BFF in the save; the step / "left the map" logic. The record
  handlers, the area loop, the clock, DS:67E9 and 0x3C / 0x1F at run time: `sotsb-party.md` (its own open list).
- Curse: `cotab-ecl.md` has its own open list.
- The rest of the SotSB record layout (`sotsb-party.md` section 1 has the fields read so far) and the Curse → SotSB
  character import; the item file extension; `SOUND.DAX`'s AdLib, CMS, Innovation and Covox outputs (sound.md section 9.5).

## 11. The Client's SotSB path (s155, G6)

The Client tells the games apart with `ClientGame` (`ClientGameKind` Por / Cotab / Sotsb, from the content's game id
or the VM profile). SotSB takes Curse's path where its program is Curse's; the host entry points that would run PoR's
routine on SotSB's records or memory are refused with a not-read line. Paths that only draw, and the Curse-keyed paths
(`IsCotab` in `ClientPlayer`, keyed on Curse's cells), still take the non-Curse branch on SotSB (listed below). This
section is the s155–s156 record; G9 s160 sorted its markers: what it lists as refused or not ported was ported
s156–s158 (Cast, Use, Fix, the item handler, the after-combat step, the vault's Deposit, Create, Modify, Train, H,
Initialize, Add from Curse); the refusals left are fallbacks without a kit or program (a degenerate setup).

- **Start** (s156, `sotsb-start-menu.md`): the module cache imports a SotSB folder (`sotsb-`); the title
  `tpov_0047:0571` with its music, the title menu and the start menu `tpov_00ef:01a1` (Drop, View, Add from SotSB's
  roster, Remove, Load, Save, Begin, Exit; Create, Modify, Train, H, Initialize and Add from Curse refused then, ported s156–s157);
  `--area` (`PorGame.EnterSotsb`, save A's party); `--save` as before. The host's Playable gate (`GameModule.Playable`) still refuses SotSB; the
  developer switch `--unplayable` opens the module as content (`GameModule.OpenContent`) for smoke tests:
  `client_xvfb.sh start :N --module OUT --unplayable --save A`.
- **Curse's**: the lit menu entry, the stone frame when the module has one, the info panels' names, the texts by
  catalogue key (`SotsbTextCatalog`), the ITEMS table from the content. Whether SotSB's lit entry is Curse's is by
  the shared program (display).
- **Saves**: the camp writer's Save and SAVE ANYWHERE write SotSB's own files (`PorGame.SaveSotsb`,
  `tpov_00f8:2fab`) as an engine save; autosaves take the same build with $4BFC / $4BFF / $7F12 put back (not
  exercised on Xvfb). The room test of SotSB's writer is machine side (none made). The save list's row: the area of
  $4BC5 / $4BF2, the time the clock words $4BC6–$4BCC (SotSB's clock `tpov_010c:033b`, Curse's order, year limit
  100; `SaveBook.DescribeSotsb`). The loader's and writer's `.WHO` / `.STF` /
  `.SFX` erases are not followed (s193). With the camp refused, a save needs SAVE ANYWHERE (off by default).
- **Sound**: CALL $B203 = Curse's $B200 (sound.md section 9.4): $03DE (DS:A4B0) 10 → tune 10, any other → the step. The
  missile cue by SotSB's item types is `Fight.SotsbMissileCue` (the missile's path since s156, when a SotSB fight runs; the cast cues are the spell
  table's numbers, 0x2F Fireball / 0x33 Lightning Bolt, as the engine's).
- **Refused** (bottom row "… NO PROGRAM DATA", the not-read line on stderr and in the log; s156 state, since ported): the command line's Cast (section 11d), View's Use (section 11c), the camp's Fix, Icon and spell pages (no spell table), and a
  fight only when none is built (a module without its rules files; the host then counts it as won). Since s156
  the host builds SotSB's fight (sotsb-party.md section 4c) and the Client runs it (lane Z: its menu routine's keys, Move's
  " Done" line, Aim with the cursor walk (s156 lane F3), no 0/8 palette swap, View's Heal / Cure, the vault's Deposit, the ageing
  pages, the missile pictures; sotsb-party.md section 8), from a module and from a game folder (Xvfb, the assassins of
  script 16 at 15,12: row 24 equal to DOSBox-X's pixels; keyboard, mouse and pad).
- **Ported s156 (lane T, `sotsb-town.md`)**: the camp (PROGRAM 9 and Encamp: Save, View, Rest, Alter), the treasure
  page and the after-combat step (Curse's path, 0x43 items), the shop's Buy, the temple (free) and the vault
  (`vault.dat`).
- **PROGRAM 8** (s156): SotSB's PROGRAM `tpov_0050:3596` acts on 0 and 9 only; any other id (8, the start script's
  3) loads its operand and does nothing. The Client does nothing for them (no end game).
- **DELAY and CALL $6803** (s156): DELAY `tpov_0050:2d56` is PC + 1 and `root:5ff7` = Delay(DS:67D6 × 100) ms, Curse's
  hold (not PoR's message pause). CALL $6803 (`tpov_0050:33c6`) is Curse's on SotSB's cells: the frame DS:89F2 + 8 ×
  DS:89F5 drawn at (3, 3) with flag 1, DS:89F5 one further (back to 1 above the count DS:89F4), then the same hold.
  SotSB's scripts never call it.
- **Recalculation**: View's, the item actions' and Party Tools' recalculation is the VM's `SotsbStatRecalc`
  (`SotsbRecalc`, `tpov_0151:2141`), from a game folder's program or, since s156, a module's rules files
  (`SotsbRecalcRules`, `rules/recalc.json`; sotsb-save.md section 2b "From a module"). The level-up line (`NextLevelOf`) is
  off. The character sheet shows the record's 7 class levels.
- **Still on the non-Curse branch (s156; both ported since)**: the camp engine's effect handlers (`EffectHandlers.Cotab` false; the camp
  is refused, lane T's camp work keys them), the after-combat step (section 11e: PoR's `AfterCombat` runs on SotSB's
  records). Settled s156: pictures and CLEARBOX (section 11b), View's Ready (section 11c; on the record's equipment pointers via `SotsbRecalc.Ready` when the recalculations are attached, sotsb-save.md section 2b), CALL $6803 and DELAY (above). **No
  recolour on SotSB**: its frame draw `tpov_0178:0000` has no recolour call (Curse's `tpov_0110:000a` recolours while
  $4CFF ≠ 0), and SotSB's $4CFF (globals 0x3FE) is a facing offset the position line `tpov_0151:316a` adds (doubled
  while $4BE6 ≠ 0); the Client's recolour stays Curse-only.
- **Smoke test** (Xvfb, s155, after merging lanes V/R/T: SotSB's own `rules/view.json`, no Curse tables): the opening
  texts and pictures, the script's COMBAT with no monsters (the host's after-combat step; the treasure page refused),
  SotSB's 3D view, the area map, turning, the camp's refusal, SAVE ANYWHERE to slot B and a reload of B (script 16,
  map 16 at 3,3), the save page's SotSB rows (A: area 0, B: area 16).

### 11b. Pictures (read s156)

VM cell = $4B00 + globals offset / 2 ([DS:67C6] + n: 0x1CC = $4BE6, 0x270 = $4C38, 0x3FE = $4CFF); the character-view
area [DS:67CA] + n is $7C00 + n / 2 (0x5C2 = $7EE1). SotSB's DS bytes for Curse's: DS:8A52 the loaded PIC (Curse
72A4), DS:8A58 the big picture (72AA), DS:8DB6 the redraw request (759A), DS:A4C6 / A4C7 / A4C9 / A4AC / A4AD
(8B7C / 8B7D / 8B7F / 8B62 / 8B63), DS:A4D2 (8B88), DS:67E9 the demo (4FD5), DS:67ED animation on (4FD8), DS:67F5
left the area (4FE0). Core: `SotsbPictures`, `EncounterHost.PictureCotab` (shared, SotSB's ids), `AreaLoop.DrawInterface`.
- **PICTURE `tpov_0050:08a8`**: Curse's (`tpov_003c:0873`), except ids from **0x70** go to the big-picture routines
  (Curse 0x78): the load `tpov_0178:08a2` (the PIC set freed, BIGPIC v read when DS:8A58 ≠ v) and the draw
  `tpov_0178:0910` (rows 1–22 cleared, the frame, the divider row 16 `root:1d5f`, the picture at cell (1, 1)); then
  0x79 calls `tpov_00dd:0000`, **an empty routine** (Curse's overland marker is gone), and any other id sets
  **DS:67EC**; DS:8DB6 := 0. The head branch `tpov_007d:0507` clears DS:A4C7 (as Curse's).
- **DS:67EC** (new in SotSB, `EclMemory.BigPictureCovers`): set by PICTURE's big pictures but 121; the party list
  draws `tpov_0151:07c4` / `:0987` return at once while it is set (also in mode 3 with $4C38 = 0). Cleared by CLEARBOX,
  COMBAT's first store (`tpov_0050:1a66`), the start-up `tpov_00a1:0606` and a new game `:09e0`.
- **The view redraw `tpov_0174:0034`** (Curse `tpov_010d:00ba`): DS:8DB6 := 0 while PIC **9** is loaded (Curse 80);
  unless DS:67F5, the big picture again when **$4BE6 and $4C38 are both 0** and DS:8DB6 is set, else the 3D view
  (`tpov_017e:0815`); DS:8DB6 := 0.
- **The interface redraw `tpov_0151:3031`** (Curse `tpov_00ed:2a29`): DS:8DB6 := 1; mode 3: the view redraw while
  PIC ≠ 9 and $4C38 = 0; mode 4: the layout `root:1c69` (column 16, the gold view box), the view redraw while
  $4C38 = 0 (outdoors the big picture over the layout again), the party list, the position line, DS:A4D2 := 0;
  mode 2: the layout and the camp's PIC **0x3B**; mode 6: the loot's PIC **0x3C** (Curse 29 / 1); modes 8 and 1:
  the layout only while DS:A4B8 ≠ 0, the frame, list and line; mode 0: `root:19d0` (display).
- **CLEARBOX `tpov_0050:318c`**: PC + 1, DS:67EC := 0, the layout `root:1c69`, the party list, the position line,
  the loaded set's first frame at (3, 3) with flag 1 **only while the demo flag DS:67E9 is clear**, the position
  line again, DS:A4D2 := 0, DS:A4C4 := 1 (display flags). The Client draws Curse's CLEARBOX box for it.
- **CALL $2DCB** (s155's routine): inside its redraw test DS:A4AC / A4AD are zeroed (`root:73b4`), DS:8DB6 := 1, the
  view redraw above, then the position line.
- Xvfb (s156, save A): the opening's BIGPIC over the full window, then CLEARBOX's layout with the party list,
  position line and the PIC at (3, 3).

- The text typing delay (read s156): SotSB's printer `root:57ec` waits Delay(DS:67D6 × 3) ms after each character
  while DS:67F8 is set, Curse's × 3 (`EclMemory.TypeDelayMs`; DOSBox-X: the opening's second page typed in about 4 s,
  the Client at PoR's × 10 in 7).
- Holds and pictures still keyed on Curse alone (display; the row-message hold was matched s158, `sotsb-spells.md` section 4): View's row-message hold (`TradeContext.Cotab`:
  SotSB takes PoR's PauseOnly), the PIC loader's animation-off first frame (`tpov_0178:00ec` keeps a `PIC` set to
  its first frame while DS:67ED = 0, as Curse's `CotabPictures.FirstFrameOnly`; the Client applies it on Curse only).

### 11c. View's item actions (read s156)

The Items page `tpov_0100:136a` (menu words at `tpov_0100:12d2`): R `tpov_0100:1c0f`, U (+0x34 = 0 → message;
`tpov_0113:6440` or +0x3D / 3E → `tpov_0100:27b6`), T / D / S after the let-go test `tpov_0100:10c1`, H `:1f28`, J
`:2230`, I `:303a`; the stat recalculation `tpov_0151:2141` after each command.
- **Ready `tpov_0100:1c0f`** = PoR's 0x2250A on SotSB's record (hands 0x199, slot pointers 0x165 + 4k, the second
  ring slot 0x18D, class mask 0x130, computer-controlled 0x1A9; ITEMS at DS:7524: slot +0, hands +1, classes +0xD)
  with SotSB's **arrow and bolt types 0x1E / 0x0C** (PoR 0x49 / 0x1C). `ItemCommands.Ready(…, arrowType, boltType)`,
  `TradeContext.Sotsb`.
- **Its item handler `tpov_0100:1a23`** (kind +0x3E & 0x7F; Curse's `tpov_00af:1b04` cut down): 0 the effect add
  `tpov_0145:0423` with +0x3D; 1 on ready doubles the first magic-user slot byte 0x14B, on unready rebuilds it from the
  rows DS:544D and clears memorised spells (0x1E..0x68) of class 3 / level 5 beyond it; 3 and 5 `tpov_0145:16c0`; 9
  on unready removes effect 0x17. **Not ported** then (s156): SotSB's effect routines were not; ported since (`SotsbItemHandler`). So Ready / unready of a magic
  item (kind > 0x7F) is refused on the bottom row ("MAGIC ITEMS: NO PROGRAM DATA") rather than flipping +0x34 with no
  handler; plain items ready as the program does.
- **Use `tpov_0100:27b6`**: not read; refused on the command line's View.
- **The let-go test `tpov_0100:10c1`** (Trade, Drop, Sell): PoR's 0x21DAA (readied → message; a scroll with an
  unscribed spell → the warning), plus a type 0x49 branch walking the items chained at +0x3F (read s160: each pass re-tests the bundle's own bytes,
  already below 0x80, so it never warns and lets go: the Client's let-go has no such branch, the same outcome).
  **Drop**: in mode 8 the item goes to the treasure list DS:87C8 (the vault's Deposit, ported s157), else the yes/no and `tpov_0151:151b`.

### 11d. Cast (read s156, not ported)

The Magic menu is `tpov_0113` (words at `tpov_0113:019b`: Cast, Memorize, Scribe, Learn); the castable test
`tpov_0113:0000(inFight, id, member)` reads the spell's class DS:449D + 16 × (id & 0x7F): 0 cleric (Wisdom 0x15 > 8
and a level at 0x111 / 0x118, or 0x114 / 0x11B > 8), 1 (0x15 ≥ 9 and 0x115 / 0x11C ≥ 7), 3 magic-user
(Intelligence 0x13 > 8 and 0x116 / 0x11D > 0, not in a fight with 0x6B = 6 holding 0x16D; or 0x115 / 0x11C > 8; in
a fight also 0x117 / 0x11E > 10), 4 never; the second class through `tpov_0164:0d6b`. **Ported s156** (lane V,
`sotsb-spells.md`): the third argument is the scroll flag (0x117 is the thief), the Cast runs on SotSB's table.

### 11e. COMBAT and the after-combat step (read s156, not ported)

COMBAT `tpov_0050:1a60`: DS:67EC := 0; with no monsters and no duel, $4CFC (globals 0x3F8) = 1 → 0 and
**`tpov_0066:0060`** (a SotSB venue, not in PoR or Curse), else $7F6C → the shop `tpov_0079:0804`, $7EE2 → the
temple `tpov_006c:0c89`, else the after-combat step; outdoors after the shop / temple no interface redraw. The fight
branch: `tpov_0089:011d`, the step, BIGPIC 121 loaded outdoors. The end: mode 3 / 4, $7ECA &= 1, DS:A4AC–A4AD and
DS:A4C6 cleared, the interface redraw `tpov_0151:3031`, outdoors `tpov_00dd:0000` (empty). The step
`tpov_0072:17b8` is Curse's `tpov_0045:17a2` in shape (results `:0518`, mode 6, removal `:12b1`, `SotsbRecalc` on
each, share `:13e9`, summary `:152b`, loot `:09d7`, then **`:0fb0` when DS:59C2 / 59C3**; defeat screen; the end
clears $4CF5 too). The results `:0518` end **11 effects** (DS:1B42–1B4C, the loop 1..0x0B; Curse 19 at DS:02AA; s156 lane T) through
`tpov_0145:00a6`. Not ported then (s156; ported since: `AfterCombat.RunCotab` with SotSB's step, `sotsb-town.md` section 3): the host still ran PoR's `AfterCombat` on SotSB (only reached by a COMBAT with no
monsters while the fight is refused); it belongs with the fight kit.

What Core must add for the rest (not changed here): the after-combat step `tpov_0072:17b8` (section 11e) and the effect engine
(`EffectHandlers.Cotab`'s paths, the item handler `tpov_0100:1a23`, Use `tpov_0100:27b6`, Cast section 11d) on SotSB's
cells; SotSB's camp, treasure, shop, temple, the venue `tpov_0066:0060` and
character files; the recalculation data in a module; then `GameModule.Playable` for `EclHandlerSet.Sotsb`. Done s156:
the start menu, the title and its music, `--area`, the cache import, Create and Modify, the start menu's tables in
a module (`sotsb-start-menu.md` section 3a, section 3b, section 5); the training hall
(PROGRAM 0, Train), H, Initialize and Add's Curse import (lane W: `sotsb-town.md` section 8, `sotsb-start-menu.md` sections 2–3;
Train, H and the Curse source need the game folder's program: its data segment holds their tables).
