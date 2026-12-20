# Pools of Darkness (DOS v1.10): ECL VM semantics

Read from the program for the port of the PoD VM handlers. It builds on `survey-pod.md` section 3 (opcode table,
operand counts, IF-skip table) and corrects it where noted (section 7). Every fact cites its routine as
`tpov_NNNN:off` (the retrore / Ghidra project `pod110`, README in `~/snap/ghidra/common/pod110/`) and, for the two VM
units, its GAME.OVR file offset:

- unit stub 0x40 (`tpov_0040`, the dispatcher and the handlers): OVR = unit offset + 0x246;
- unit stub 0x55 (`tpov_0055`, the VM helpers): OVR = unit offset + 0x65EB;
- unit stub 0x6E (`tpov_006e`, saves): OVR = unit offset + 0x10849.

DS is paragraph 0x9E7; `DS:xxxx` are program variables. "Global byte n" is byte n of the 1,024-byte global area
(far pointer DS:87F8); its VM address is n + 1. "Record byte n" is byte n of the current character's 510-byte record
(far pointer DS:9CEE); its VM address is $401 + n. Pascal arguments are given in push order (Ghidra prints them
reversed).

## 1. Memory model

### 1.1 The helpers

| Routine | OVR | Job |
|---|---|---|
| `tpov_0055:0000` | 0x65EB | Operand loader (n): reads n operands at the PC into type DS:B0AB+k, low DS:B12B+k, high DS:B0EB+k (k = 1..n); types 1, 2, 3 take a high byte; 0x80 unpacks text into string slot DS:B06E + 256·j (j counts the text operands from 1; length 0 = empty string); 0x81 reads an address and copies the VM-memory text there into slot j (`:0cd7`). Then PC + 1 |
| `tpov_0055:0136` | 0x6721 | **Value fetch** (k): type 0 → the low byte; types **1, 3 and 0x80** → the reader with width type = the operand's type and address = high·256 + low; types 2 and 0x81 → the immediate word high·256 + low; any other type → an uninitialised local (stack residue; machine artifact, s193) |
| `tpov_0055:0567` | 0x6B52 | Raw field: high·256 + low (no memory access). CALL and some handlers use it |
| `tpov_0055:05b3` | 0x6B9E | Region classifier (below) |
| `tpov_0055:05ff` | 0x6BEA | Character-window reader |
| `tpov_0055:0654` | 0x6C3F | Character-window writer (the whitelist) |
| `tpov_0055:0766` | 0x6D51 | Writer, pushed (address, value, type) |
| `tpov_0055:0929` | 0x6F14 | Reader, pushed (address, type); returns the value |
| `tpov_0055:01c1` | 0x67AC | Script init (section 2.1) |
| `tpov_0055:02be` | 0x68A9 | Script loader (block id) (section 2.1) |

Width: the reader and the writer both take a type byte; **type < 2 → 1 byte, otherwise 2 bytes** (`:0929` and
`:0766` first lines). So type 0 and 1 are byte accesses; 2, 3, 0x80, 0x81 are word accesses. Words are
little-endian and overlap (a word at $0010 is bytes $0010 and $0011).

### 1.2 Regions (`tpov_0055:05b3`, OVR 0x6B9E)

| Address | Class | Storage |
|---|---|---|
| $0001–$0400 | 0 | Global byte addr − 1 (DS:87F8) |
| $0401–$0800 | 1 | Character window |
| $8000–$9DFF | 2 | Script buffer (DS:87FC), byte addr − $8000 |
| $0000, $0801–$7FFF, $9E00–$FFFF | 4 | Nothing: a read returns **0** (the reader clears its result first), a write does nothing |

Edges: a word access to $0400 touches byte 0x400 of the global buffer, one past its 1,024 bytes; a word at $9DFF
touches byte $1E00 of the script buffer, one past its 7,680 bytes. What lies there is a heap neighbour (machine artifact, s193).

### 1.3 Global area: special reads (`tpov_0055:0929`, OVR 0x6F14)

The read switch compares address − 1; the table gives the VM address. All other class-0 addresses read the cell
(byte zero-extended, or the little-endian word). **The special reads ignore the width**: they return the value shown
whatever the type.

| VM | Global byte | Read value |
|---|---|---|
| $0010 | 0x0F | 1 if some party member (list DS:9CF2, next pointer record 0x1E3) passes `tpov_00ec:27c1(record, 5, buffer)` (effect 5 present, the routine 0x3F uses), else 0. The walk stops at the first hit |
| $0011 | 0x10 | Facing DS:A9F5, halved (`shr 1`) when global byte 0x21 ($0022) ≠ 0, raw when it is 0 |
| $0023 | 0x22 | DS:A9F5 (raw facing 0/2/4/6) |
| $002D | 0x2C | DS:A9F7 (set from `tpov_012a:06bc`, pushed (x, y), by CALL 1/2 and thescript switch): the square's event byte (`PodExplore.EventByte`, `PodGame.ScriptSwitchEventByte`) |
| $0032 | 0x31 | DS:A9F6 (set from `tpov_012a:05b9`, pushed (x, y, facing): the wall ahead; the port reads it the same way, `PodExplore` / `PodSaveGame` bytes 1024–1028) |
| $0034 | 0x33 | Party x DS:A9F3, **sign-extended** |
| $0035 | 0x34 | Party y DS:A9F4, sign-extended |

### 1.4 Global area: special writes (`tpov_0055:0766`, OVR 0x6D51)

Every class-0 write runs its case and then **always stores the value into the cell** too (1 or 2 bytes by the
width; the store is after the switch, from the argument slot). $0011 is the one case that changes the argument first,
so its cell gets the **reduced** value (value mod 4; a word write of 7 stores 3, 0). So a script that writes x = 5 to $0034 finds 5 in global byte 0x33 as well.

| VM | Side effect before the store |
|---|---|
| $0011 | Value reduced mod 4 by repeated − 4 (unsigned): 0 → DS:A9F5 = 0, 1 → 2, 2 → 4, 3 → 6; DS:C589 := 1 (the "moved" flag CALL 1 tests); the position line is not redrawn: it keeps the old facing until a caller of `tpov_00ec:301c` runs (LOADFILES from the overland, CALL 1's redraw, the command routine, the camp, the start menu, COMBAT's end redraw `:2ed1`; DOSBox-X s190, block 75's 8B53 before Xoham's page; the Client's `EclMemory.PodLineHeld`, s191). $0034 / $0035 and CALL 2 alike |
| $001A | If DS:A9F2 ≠ 0 and value ≠ 0: DS:A9F2 := 0 and the view redraw `tpov_010e:0000` |
| $0022 | If value ≠ global byte 0x21 (its old content): DS:A9F2 := 0, DS:880D := DS:880C, then DS:880C := 3 and DS:A9F8 := 0 (forget the loaded wall set) when value = 0, else DS:880C := 4 |
| $0034 | DS:A9F3 := low byte; DS:C589 := 1 |
| $0035 | DS:A9F4 := low byte; DS:C589 := 1 |
| $003A | If value ≠ global byte 0x39 and value < 5: `tpov_017e:004b` pushed (v, 2) (v = 0 when value is 4), the palette calls `root:3acd` (DS:D21E) and `root:3b54` (DS:D51E), global byte 0x39 := value, `tpov_00ec:2ed1` |

The comparisons for $0022 and $003A read the cell before the store and compare it with the **whole 16-bit value**
(a byte write of 0x100 to $0022 when the cell is 0 still switches the mode, then stores 0); the "= 0" and "< 5"
tests are on the 16-bit value too. Values ≥ 5 at $003A are only stored.

**Oracle:** `tools/scripts/pod_vm_memory_oracle.py GAMEDIR [N]` runs the reader and the writer under unicorn on one
random base state plus per-case overrides of global bytes 0x21 / 0x39 and DS:A9F2 / A9F5 (1,250 cases: 1,200
random, half reads, about a sixth in the character window, plus 50 directed cases on $0011, $001A, $0022, $003A);
fixture
`tests/fixtures-private/pod/program-v1.10/vm_memory.json`. It leaves out the stack-residue reads (1.5) and the
word accesses at $0400 and $9DFF.

### 1.5 Character window, read (`tpov_0055:05ff`, OVR 0x6BEA)

Copies the whole 0x1FE-byte record (DS:9CEE) into a 602-byte stack buffer, then copies 1 or 2 bytes from buffer
offset addr − $401 into a zeroed word. So bytes are zero-extended, words little-endian. No null check on DS:9CEE.
**Offsets 0x1FE–0x3FF ($05FF–$0800) read past the copied record**: 0x1FE–0x259 are the uninitialised rest of the
buffer, then the routine's own frame (saved BP, return address, its arguments: offset 0x260 holds the width
type, 0x262 the address − $401), then the caller's frame. Those reads are stack residue (machine artifact, s193); no script is known
to make them.

### 1.6 Character window, write: the complete whitelist (`tpov_0055:0654`, OVR 0x6C3F)

The writer ignores the width type: each field has a fixed width. Offsets are record offsets (VM = $401 + offset).
Any other offset is ignored.

| Record offset | VM | Width | Effect |
|---|---|---|---|
| 0x1E–0xAA | $041F–$04AB | byte | Store the low byte (memorised spells, one byte each) |
| 0xB0 | $04B1 | **word** | Store the whole value (0xB1 is written too). 0xB1 alone is not writable |
| 0x137 | $0538 | byte | Store |
| 0x14B–0x150 | $054C–$0551 | **word, aligned** | Word index (addr − $54C) >> 1 → stores the value at 0x14B, 0x14D or 0x14F (the three money words). An odd address (0x14C, 0x14E, 0x150) lands on the word below it |
| 0x167 | $0568 | byte | Store |
| 0x170 | $0571 | byte | Store |
| 0x1EB | $05EC | byte | Store |
| 0x1ED | $05EE | byte | Store, then record 0x1EE := 1 if the stored byte is 0, else 0 |
| 0x1EF | $05F0 | byte | Store |
| 0x1FC | $05FD | byte | Store |

## 2. Script init, the area loop and the run loop

### 2.1 Loading a script and the init

**Loader** `tpov_0055:02be` (OVR 0x68A9), argument the block id: zero the 0x1E00-byte script buffer DS:87FC, DS:94D4
:= 0, `tpov_0108:167d`, show "Loading...Please Wait", read block id of `ECL1.dax` (`0x5c3:0915`); if the block is
shorter than 2 bytes, repeat from DS:94D4 := 0 (`:02d8`, after the zeroing); else copy size − 2 bytes from block offset 2 to the buffer (no length
check: the largest block is 7,680 bytes, the buffer size), free the block, `tpov_0108:167d` again.

**Init** `tpov_0055:01c1` (OVR 0x67AC), in program order:

| Step | Effect |
|---|---|
| 1 | DS:C584 := 0, DS:C588 := 1 (redraw-pending flags CALL 1 tests) |
| 2 | Zero 2 bytes at DS:C56E |
| 3 | DS:B029 := 8 (the next combat-icon slot LOADMON uses; CLRMON resets it to 8 too), PC DS:880A := $8000, DS:B16C := 0, DS:B01A/B01C := nil (the GOSUB stack: a far-pointer list of 6-byte nodes, next pointer at +2, freed by EXIT; the init drops it without freeing), zero the 6 compare flags DS:B01E–B023 (B01E = "equal", B01F = "not equal", as PSURPRISE, FINDITEM and 0x3F set them; the other four named by analogy; the handlers that set them are ported as read) |
| 4 | Global bytes 0x2A and 0x2B := 0 (**VM $002B and $002C**), always |
| 5 | Five times: operand loader (1), raw field → vectors DS:8800, 8802, 8804, 8806, 8808 (vectors 0–4). The PC ends at $8014 |
| 6 | **If DS:8811 = 0**: zero 50 bytes at global byte 0x96 (**VM $0097–$00C8**). DS:8811 is set by the save loader (`tpov_006e:235d`, `mov [8811], al`) and cleared by the area loop after its first pass (`tpov_0040:2b43`) and by the new-game resets (`tpov_0079:065c`, `:095c`). So the clear is skipped only for the first init after a save is loaded |

No other cell is written. There is no "view flag := 1" (PoR's `InitSetsViewFlag`).

### 2.2 The run loop and the dispatcher

`tpov_0040:290d` (OVR 0x2B53), argument a vector: DS:B16D := 1, PC := vector, DS:7DE6 := 0; while DS:7DE6 = 0 and
DS:8814 = 0 and DS:C594 = 0: DS:B024 := DS:B025 (previous opcode), DS:B025 := script byte at PC, dispatch
(`tpov_0040:2685`, OVR 0x28CB). Then DS:7DE6 := 0.

**EXIT** (`tpov_0040:0000`, OVR 0x246; also called by RETURN on an empty stack, SURPRISE and PROGRAM 9): if DS:7DE8 ≠ 0,
DS:9CEE := DS:7DE9 and DS:7DE8 := 0 (undo LOADCHAR); zero DS:C56E (2); DS:C584 := 0; **DS:7DE6 := 1**; PC + 1; free
every GOSUB node (DS:B01A list, 6 bytes each); DS:9D93 := 0x11, DS:9D92 := 1, DS:C582 := 0.

**DS:8814** = the party is gone: DAMAGE sets it when no list member has record 0x1EE ≠ 0 (`:1a7b`, then "The entire
party is killed!" and a 3 s delay), as does `tpov_004f:0736`. **DS:C594** = restart the area loop from step 1: set by
the start menu `tpov_0075:065b` when the party list is empty after it (a new or reloaded party).

### 2.3 The area loop (`tpov_0040:2a30`, OVR 0x2C76)

Called once from the main program (`root:0276`). One pass of the **outer loop**:

1. DS:C594 := 0, DS:7DE9/7DEB := current character pointer, DS:AE7E := 1, DS:7DE8 := 0, DS:880C := 4, DS:7DE7 := 0
   (DS:7DE7 = "a NEWECL ran").
2. **Script id**: if global byte 0x15 (**VM $0016**) ≠ 0, the script is that byte. Otherwise a new game: script
   **16** (0x10) and `tpov_00ec:07c0(current character)`; in the demo (DS:880E ≠ 0; "demo" by analogy with Curse's flag; name only) script **4** instead. The id is
   kept in DS:C580.
3. If global byte 0x21 ($0022) = 0: DS:880C := 3.
4. Load the script (2.1), init it, run **vector 4** (init).
5. **Demo** (DS:880E ≠ 0): remove every party member (`tpov_0075:3770` pushed (1, 1), per member, with DS:9CEE set to
   it) and return.
6. If no NEWECL ran: global byte 0x15 := DS:C580; else the script-switch routine (2.4).
7. If DS:880C ≠ 3 and DS:8811 ≠ 0 (just loaded): `tpov_00ec:2ed1` when DS:C58F = 1, then DS:AE7E := 1 and the redraw
   `tpov_010e:0000`.
8. DS:8811 := 0, DS:C591 := 0. Then the **step loop**:
   - DS:AAE5 := counter; command := `tpov_0068:0214()` (the command loop: it returns when the party acted); save
     the current character pointer; if no NEWECL: global byte 0x15 := DS:C580.
   - While (global byte 0x18 ($0019) ≥ 2 **or** command = 4) and DS:8814 = 0 and DS:C594 = 0:
     - command 4 = **camp**: `tpov_0040:1ec2` (below);
     - else (searching, byte 0x18 ≥ 2): DS:C581 := byte 0x18 & 1, byte 0x18 := 1, redraw, run **vector 1**, script
       switch if a NEWECL ran, byte 0x18 := DS:C581;
     - then, unless leaving, call the command loop again.
   - Unless leaving: run **vector 0**.
   - If a NEWECL ran: the script switch. Else, unless leaving: global bytes 0x16/0x17 ($0017/$0018) := x, y;
     the step `tpov_0068:0664` (mode 4: global byte 0x02 ($0003) = 0xFF → := 0 and no step, else the 3D move
     `tpov_012a:048a` / `tpov_0068:00a4`; mode 3: unless 0xFF (left as it is), the overland move `tpov_0068:0153`:
     $0017/$0018 := $0025/$0026 (the overland x, y), x += DS:3EAC[facing], y += DS:3EB5[facing], x clamped 0–37, y
     0–14; any other mode: byte 0x02 := 0; then `tpov_0111:096e`; host side, the $0003 cancel not in the VM); redraw; DS:C584 := 0; run **vector 1**; the script switch if a NEWECL ran.
   - Repeat while DS:8814 = 0 and DS:C594 = 0.
9. Repeat the outer loop while DS:8814 = 0. On leaving: DS:8814 := 0 and every party member is removed
   (`tpov_0075:3770` pushed (0, 1)).

**A wipe in the init (s190 lane W, seen live).** Steps 4–7 do not test DS:8814: when the party is destroyed in
vector 4 (a script's init fight, e.g. block 75's fights after a load), step 8 still calls the command loop once.
DOSBox-X (untraced copy, save `final_fights`; C5C0 = 0, 8814 = 1 at the defeat line and still 1 at the bar): after
the defeat line's key the area frame comes with a blank view, an empty name list, the position line and the full
command bar; VIEW opens a character sheet of freed memory (garbage name, stats, money; ITEMS SPELLS TRADE DROP EXIT);
the first command that leaves the command loop (a step, Look, Encamp) ends both loops (nothing else runs while 8814
is set), and the reset and the start menu follow (root `:01f1`, C5C0 = 0). A wipe in vector 0 or 1 (inside step 8)
or in a script switch's init (2.4, then the loop test) leaves at once. Broken screen (rule c), logged in
`original-bugs.md`: the port tests DS:8814 before every command (`PodAreaLoop.Ended`), so the start menu comes
straight after the defeat line. That start menu is the shell hall (CREATE CHARACTER / ADD CHARACTER / LOAD SAVED
GAME / EXIT, no party strip), the same hall every game shows after a wipe (s211, user decision; Client on Xvfb,
save `final_fights`).

**Camp** `tpov_0040:1ec2` (OVR 0x2108), also PROGRAM 9: run **vector 2** (pre-camp); the camp menu
`tpov_006b:2829(&interrupted)`; if interrupted ≠ 0: `tpov_00ec:2ed1`, run **vector 3** (camp interrupted). Then
DS:AE7E := 1, redraw, DS:94D5 := 0, and if global byte 0x21 = 0 and global byte 0x23 ($0024) = 1: `tpov_00ff:0000`.

So the vector roles, from the program: 0 = after each step (before the position bytes are updated), 1 = after
vector 0 and on each search pass, 2 = before camp, 3 = camp interrupted, 4 = script init. PoR's roles hold.

### 2.4 The script switch (`tpov_0040:2960`, OVR 0x2BA6)

NEWECL (`tpov_0040:0c04`, OVR 0xE4A) itself: operand loader (1); global byte 0x15 := DS:C580 (the old id); DS:C580 :=
value fetch 1 (byte); load and init the new script; DS:7DE6 := 1 (the run ends), DS:7DE7 := 1; zero DS:C56E (2 bytes).
The rest of the old run is abandoned.

The switch routine then loops while a NEWECL ran:
`tpov_0111:096e`; DS:AACC := 0; DS:AAD6 := 0xFF; DS:7DE7 := 0; DS:A9F7 := `tpov_012a:06bc(x, y)`; global byte 0x20 :=
0; save the current character; run **vector 4**; if no NEWECL: global byte 0x15 := DS:C580, then redraw when
DS:880D ≠ 4 or DS:880C = 4, run **vector 0**, and if still none **vector 1**, and if still none restore the saved
current character and call `tpov_00ec:07c0` on it. At the end DS:880D := DS:880C.

So during the new script's vector 4, $0016 holds the **previous** script id; once vector 4 ends without a switch it
holds the **current** id again.

### 2.5 New game, demo and save load

- New game: global byte 0x15 = 0 → script 16. The demo flag DS:880E is set by the main program (`root:01b7` when
  DS:7DDE = 1, `root:02e7` from the answer of the question after a demo run); in the demo the start script is 4,
  global byte 0x11 ($0012, the delay factor) := 9 (`root:01de`), the start menu is skipped, and after vector 4 the
  party is removed and the area loop returns.
- Save load: the save keeps the global area, so **the script id comes back from $0016** (global byte 0x15) at step 2.
  DS:C580 is not saved and not needed. The first init after a load keeps $0097–$00C8 (DS:8811).

## 3. Handlers

Addresses: `tpov_0040:off` (OVR = off + 0x246), from the dispatcher's compare chain (`tpov_0040:2685`), which
confirms every handler address of the survey table. "Load n" = operand loader with n; "v k" = value fetch of
operand k (a byte unless said); "raw k" = the raw field of operand k (an address, no memory access); "type k" = the
type byte of operand k (DS:B0AB + k). Writes go through the writer with the width type named. "=" / "≠" are the
compare flags DS:B01E / DS:B01F.

**Width types, settled:** VMENU 0x15 (`:0e35`) and HMENU 0x2B / 0x31 (`:0fe1`) save **operand 1's type byte** (DS:B0AC, the
destination operand's own type, whatever it is) before the tail load and pass it to the writer with the menu result (`:0fa7`,
`:1130`). FIND-BY-NAME 0x37 passes operand 1's type byte (a text operand, 0x80, so a word). SPELL 0x3B passes operand 2's
and operand 3's type bytes for its two
destinations.

### 3.1 Party, monsters, treasure

| Op | Handler | Behaviour |
|---|---|---|
| 0A LOADCHAR | `:0259` (OVR 0x49F) | DS:7DE8 := 1 (PROGRAM later restores the current character from DS:7DE9 when set); load 1; n := v1 **& 0x7F** (bit 0x80 ignored); walk n steps down the party list (stops at the end); if a record was reached, DS:9CEE := it (else the current character stays); DS:C58E := 1 if none was reached, else 0 |
| 0B LOADMON | `:037c` (OVR 0x5C2) | Save the current character. Load 3. **If DS:C595 (monsters loaded) ≥ 48 nothing happens.** Else: id := v1; `tpov_0055:0367` loads monster id (record, item list, effect list). If record 0x1EF = 1 and 1 ≤ global byte 0x26 ($0027) ≤ 5: record 0x1FC and 0xB2 := byte × (g + 1) / 4 (integer, `mul` then `shr 2`), and if either became 0 both := 1. If record 0x13A ≠ 0: DS:C592 + 1. count := v2 (0 → 1); pic := v3; `tpov_013e:0182` loads combat icon `CPIC` pic into slot DS:B029; record 0x19C := DS:B029. The record is **appended to the party list** (DS:9CF2), DS:C595 + 1. Copies 2..count: each a new 0x1FE-byte record copied from the first with its 63-byte items and 9-byte effects duplicated (lists rebuilt in order), appended, DS:C595 + 1; the copies **stop when DS:C595 reaches 63**. Then DS:B029 + 1, DS:C58A := 1 (monsters present), restore the current character (s215 lane A) **A sixth LOADMON before a fight is not reached in shipped data:** a path scan of all 56 ECL1 blocks (every branch taken, GOSUB / ON GOSUB inlined, the count reset by CLRMON, opcode 0x3C and after COMBAT) finds at most five before COMBAT, in one place (block 50 `$8D3A`, the vampire fight: `$8F03` loads 87, 81, 82, 63 and, with PRIAM in the party, `$9D35` loads 126 ×5), and no event ends with monsters still counted, so B029 does not carry over. Five LOADMONs use slots 8–12; COMBAT's terrain fighters (`tpov_0055:1740`, called at `tpov_0040:1278`) then put their CPIC into slot B029 = 13, and the fight start (`tpov_0065:1c1e`, reached through `tpov_005f:010e`) loads COMSPR 0 over it. Those ten creatures have status 9 (off the field), so the clash shows only if one is gated in by spell 126 in that fight, and then only as the picture the 1992 screen draws for it (slot 13 holds COMSPR 0's art, not CPIC 0x3B..). Settled as presentation (s215 lane A2, rule s193): the port only assigns the slot number +0x19C in play (LOADMON, the terrain fighters, PartyMenu) and reads it only to draw, so the gated creature's record, side, turns and attacks are the same whatever the slot holds (`PodFightHostingTests.Gated_basilisks_take_party_side_turns_and_attack_the_hostiles`); the Client draws a creature from the CPIC its loader noted for its slot (`PodGame.CombatPictures`, `CombatArt.Pod.PodIcon`) and does not model the COMSPR load over slot 13, so a gated creature there shows its own picture. The port is unchanged; the 1992 picture is not reproduced. |
| 0C SETUPMON | `:02e3` (OVR 0x529) | Load 4. DS:B027 := v1 (sprite), global byte 0x37 ($0038) := v2 (maximum distance), DS:B028 := v3 (close-up picture), **DS:AEE8 := v4** (read only by the placement `tpov_0065:184c`: the side mask, bits 0..3 = facings 0, 2, 4, 6; `pod-combat.md` section 2, ported in `FightPlacement.Pod.cs`). Global byte 0x36 ($0037) := `tpov_0055:03d7` pushed (x, y, facing) (the free distance ahead), capped at byte 0x37. Then `tpov_0055:046d` pushed (B027, B028, byte 0x36, DS:C56E) draws the approach |
| 1C CLRMON | `:114c` (OVR 0x1392) | PC + 1; `tpov_00ec:3e0e`: DS:C592 := 0, DS:C595 := 0, DS:C58A := 0, DS:B029 := 8, zero the 12 bytes of treasure money DS:A7BE–A7C9, free every item of the treasure list DS:A7CA. (Monster records already on the party list are not touched here) |
| 1E CHKPARTY | `:115a` (OVR 0x13A0) | **A stub.** Load 6; operand 1 by raw field when operand 1's type byte is 1, else v1; v2; raw 3–6; then it returns. Nothing is written, no flag changes (the fetches of types 1/3 do read memory, with no side effect) |
| 27 TREASURE | `:13e0` (OVR 0x1626) | Load 4. Dwords DS:A7BE, A7C2, A7C6 += v1, v2, v3 (word added with carry; the treasure's three money kinds, platinum, gems, jewelry). n := v4; PC − 1; load n; for k = 1..n: id := vk. **255**: `tpov_0055:1abe` makes a random 17-byte item. Else the 17-byte template at far table DS:9CFF + (id − 1) × 17; **a template whose first byte is 0xFF is skipped** (id 0 reads the 17 bytes before the table: a read past the table, machine artifact by rule, s193). A 63-byte item is built: bytes 0x2E–0x3E = the 17 bytes, 0x29 := 0, next pointer 0x2A := nil, **bytes 0x00–0x28 (the name) are the handler's uninitialised stack** (stack residue, machine: s193; the shown name is composed from the ids by `tpov_00ec:0484`); it is pushed onto the front of the treasure list DS:A7CA |
| 28 ROB | `:1556` (OVR 0x179C) | Load 3. who := v1, pct := v2, chance := v3. factor := (100 − pct) / 100.0 (TP Real). v1 = 0: the current character; else every list member. Per record: `tpov_0055:1314`: money words 0x14B, 0x14D, 0x14F := word × factor (Real → word by `root:9352`: Trunc, s176, pod-town.md section 5); `tpov_0055:1399`: for each item, **chance is lowered in place and stays lowered for the next items**: item word 0x37 ≥ 256: chance < 91 → 0, else chance − 90; else word 0x37 > 24: chance < 51 → 0, else chance − 50; then roll `tpov_00e2:1374` pushed (1, 100) (one d100) and if roll ≤ chance: unready it if byte 0x34 ≠ 0 (`tpov_00aa:1845`) and remove it (`tpov_00ec:18ef`). The carried-over reduction is ported as is (s176, pod-town.md section 5); the chance starts again per member |
| 2E DAMAGE | `:17bb` (OVR 0x1A01) | Load 5: f := v1, n := v2, s := v3, add := v4, g := v5. dmg := `tpov_00e2:1374` pushed (n, s) + add: n dice of s sides (the same routine is pushed (1, 100) in ROB and (1, party size) for a random member). **f & 0x80 (saving throw mode):** type := f & 0x0F, bonus := g & 7, half := f & 0x10. f & 0x40: every member: if f & 0x20 no save (full damage), else save `tpov_00e2:12c9` pushed (member, bonus, type): failed → full, made and half → dmg / 2. Without 0x40: g & 0x80 → the current character: bonus 0 → full damage with no save, else save with bonus − 1; else a random member (roll 1..global byte 0x1F, the party size) saved as above. **Without 0x80 (attack mode):** f attacks: each picks a random member, hits when `tpov_00e2:112c` pushed (member, g) is true, then rerolls dmg. Damage goes through `tpov_0055:157f` pushed (dmg, record) (OVR 0x7B6A, read s186: skips record 0x1EE = 0; the line "  " + name + (dmg above HP + 10: CS:1557 " dies. ", else CS:155F " is hit FOR " + dmg + CS:156C " points of Damage.") in the text window (1, 0x11)–(0x26, 0x16) in 15 on 0 on a new row, the hit `tpov_00ec:2851` (record, dmg), the list area cleared (`root:56f7`) and the party list redrawn (`tpov_00ec:07c0`); `PodGameHost.PodApplyDamage`). The save `tpov_00e2:12c9` is pushed (record, g & 7, f & 0x0F) (`:18ab`): g & 7 is the save index (0x132 + it), f & 0x0F the roll's modifier (the current character's branch `:1910` passes g & 7 − 1); the attack `tpov_00e2:112c` is pushed (record, g) (`PodGameHost.PodSavingThrow` / `PodAttackHits`). Then (`:1a6e`): DS:8814 := 1 unless some list member has record 0x1EE ≠ 0; if set, `0x142:00d4(0)`, "The entire party is killed!" in the text window and a 3,000 ms delay. The current character is restored |
| 32 FINDITEM | `:16b8` (OVR 0x18FE) | Load 1; v1; clear the 6 flags, "≠" := 1; walk every member's items: item byte 0x2E = v1 → "=" := 1, "≠" := 0, stop |
| 36 ADDNPC | `:1c1b` (OVR 0x1E61) | Load 2; `tpov_006e:1e05(v1)` (loads NPC v1 into the party and makes it current, presumably); current record 0x147 := (v2 >> 1) \| 0x80; `tpov_00ec:0ebf(current)`; `tpov_00ec:07c0(current)` |
| 37 FIND BY NAME | `:1c84` (OVR 0x1ECA) | Load 2; text := string slot 1 (up to 40 chars); dest := raw 2. Walk the list with index i from 0: match when the record name (offset 0, Pascal string) equals the text **and** record 0x147 > 0x7F. Not found: 255. Found: i, with bit 0x80 when record 0x1EE = 0. Written to dest with **operand 1's type byte** as the width type |
| 39 WHO | `:1bb5` (OVR 0x1DFB) | Save DS:C591 and set it 0; DS:C58E := 0; load 1; clear the text window (`0x47f:0f07` pushed (1, 0x11, 0x26, 0x16)); prompt := string slot 1 (≤ 255); `tpov_00ec:3497` pushed (prompt, 0, 0, @DS:9CEE): the pick-a-character menu sets the current character; restore DS:C591 |
| 3B SPELL | `:1d47` (OVR 0x1F8D) | Load 3; spell := v1; d2 := raw 2, d3 := raw 3. Walk the members; for each with record 0x1EE ≠ 0, search slots k = 0..0x8C for record byte 0x1E + k = spell; stop at the first hit. Writes: d2 := k (255 if none) with operand 2's type byte; d3 := the member index (counted from 0; when nothing is found it ends at the last member's index) with operand 3's type byte |
| 3C (shop stock) | `:251f` (OVR 0x2765) | Load 1; `tpov_00ec:3e0e` (CLRMON's reset); s := v1, s > 11 or 0 → 1. For j = DS:[0001 + s] .. DS:[000C + s] (the first/last tables, below): id := DS:[0017 + j]; 255 → random item, else template id as TREASURE; a template whose first byte is 0xFF is skipped; the item gets byte 0x35 &= 0xF8, 0x29 := 0, pushed on DS:A7CA as TREASURE. Then `tpov_0052:071e` (the screen with "Personal funds / Pooled funds / OverLoaded": **a shop on that list**) and `tpov_00ec:3e0e` again. So 0x3C opens shop stock set s (1–11) |
| 3E DUMP | `:1fe6` (OVR 0x222C) | PC + 1; `tpov_0075:3770` pushed (0, 1) on the current character (remove it); DS:7DE9/7DEB := DS:9CEE; `tpov_00ec:07c0(current)` |
| 3F FIND SPECIAL | `:2015` (OVR 0x225B) | Clear the 6 flags; load 1; `tpov_00ec:27c1` pushed (current, v1, buffer): true → "=", else "≠" |
| 40 DESTROY ITEMS | `:2066` (OVR 0x22AC) | Load 1; v := v1. For every member, every item with byte 0x2E = v & 0x7F and (**v & 0x80 clear, or item byte 0x32 ≠ 0**): current := that member, unready if byte 0x34 ≠ 0, remove (`tpov_00ec:18ef`). After each member `tpov_00ec:0ebf(member)`. The current character is restored at the end. Item byte 0x32 is the plus (read s215, docs/re/pod-records.md); ported with the unready and the recount s215 |
| 41 ADD EXP | `:21bf` (OVR 0x2405) | Load 2; amount := v2 (fetched **first**) × **100** (32-bit, `0x825:09bf`); who := v1. DS:9D93 := 0x11, DS:9D92 := 1. who ≠ 0: print "Congratulations the party gains experience!" in the text window; every member with record 0x1EE ≠ 0: classes := count of non-zero level bytes 0x151–0x157; exp dword 0x172 += amount / classes (32-bit division; a member with no level would divide by 0: unreachable for a member, machine artifact s193, the port skips it); record 0x1EC := `tpov_00ec:38fa(member)` (can train). Then `tpov_00ec:07c0(current)`. who = 0: only the current character, if 0x1EE ≠ 0, with "Congratulations NAME gains experience!" |

Shop stock tables (GAME.EXE data segment, DS:0002–000C first index, DS:000D–0017 last index, DS:0018… item ids;
the port can read them from the program image): first = 1, 45, 51, 62, 71, 100, 110, 130, 138, 146, 155; last =
44, 50, 61, 70, 99, 109, 129, 137, 145, 154, 170.

### 3.2 Text, menus and UI

| Op | Handler | Behaviour |
|---|---|---|
| 1D PARTYSTR (wait) | `:1641` (OVR 0x1887) | PC + 1; the one-item menu `tpov_0055:0f49` with an empty prompt, the list DS:0E34 ("Press button or enter …"), 1, DS:C584; result ignored; `tpov_0108:167d` |
| 1F JOURNAL | `:23fd` (OVR 0x2643) | Load 1; n := v1 (the **low byte** is printed); DS:9D93 := 0x11, DS:9D92 := 1; prints "This is recorded as journal entry " + n + "." in the text window (`0x47f:0498`, window 1, 0x11, 0x26, 0x16), then the "Press button or enter" menu as 1D, then `tpov_0108:167d` |
| 22 PSURPRISE (yes/no) | `:1677` (OVR 0x18BD) | PC + 1; clear the 6 flags; `tpov_0108:2254` pushed (DS:278C, DS:5362): prompt = the Pascal string at DS:278C (empty in the data image; other units also pass it, so it holds whatever was last put there: 15 sites in 11 routines load DS:278C (s215 immediates); presentation, not chased: s193, the host shows its own prompt), menu items DS:2B64 **"Yes No"**, highlight DS:5362 + 1 (DS:5362 = 0 in the image), repeated until the choice is 0 or 1. Choice = DS:5362 (Yes) → "=" := 1, else (No) "≠" := 1. Then `tpov_0108:167d` |
| 23 SURPRISE (end) | `:24ae` (OVR 0x26F4) | Clear the text window (`0x47f:0f07` pushed (1, 0x11, 0x26, 0x16)), CALL 1 (`tpov_0055:16b9`), then the EXIT handler (`tpov_0040:0000`) |
| 29 ENCMENU | `:2516` (OVR 0x275C) | PC + 1 only |
| 2C PARLEY (sound) | `:24cd` (OVR 0x2713) | Load 1; v := v1. v ≥ 0x80: **music** piece v & 0x7F (music vs sound named from the two routines' shape, not played; presentation, s193) (`root:5a31`: loads and starts a song unless DS:92A8 = 5). 2 ≤ v ≤ 14: **sound effect** v (`root:5a00`: stops a playing song when DS:92C0 = 2, then `root:6c90(v)`). 0, 1 and 15–127: nothing |

### 3.3 Script control and world

| Op | Handler | Behaviour |
|---|---|---|
| 20 NEWECL | `:0c04` (OVR 0xE4A) | Section 2.4 |
| 21 LOADFILES | `:0c58` (OVR 0xE9E) | Load 2. v1 < 127 and global byte 0x21 ≠ 0 (3D mode): global byte 0x12 ($0013) := v1, `tpov_012a:1150` loads the map, **global byte 0x02 ($0003) := 0**. v2 ≠ 255 and v2 ≠ DS:A9F8: free DS:AAD7 (`root:36b3`), DS:AADB := 0, `tpov_012a:0fdc` pushed (v2, 0) loads wall-set block v2 (it sets DS:A9F8 := v2 and DS:A9FA := 0). Then if DS:880D = 3, DS:880C ≠ 3 and DS:C58F ≠ 0: `root:153b`, `tpov_00ec:07c0(current)`, `tpov_00ec:301c`, DS:C58F := 0 |
| 24 COMBAT | `:11fd` (OVR 0x1443) | Save DS:C591, set it 0; DS:880F := 0; PC + 1; DS:D91E := 1. **No monsters (DS:C58A = 0):** global byte 0x30 ($0031) = 1 → byte := 0 and **the vault** `tpov_0046:000e` (named from its unit's string `tmpvault.dat`); else global byte 0x13 ($0014) = 1 → **the temple** `tpov_004c:0b3c` (named from its unit's cure texts), byte 0x13 := 0, and the end redraw only when byte 0x21 ≠ 0; else **the treasure screen** `tpov_004f:145f` ("Take: Money Items Exit"). **Monsters:** `tpov_0111:096e`, `tpov_0055:1740`, cap global byte 0x36 by `tpov_0055:03d7`(x, y, facing), **the fight** `tpov_005f:010e`, then the treasure screen `tpov_004f:145f`, and outdoors (byte 0x21 = 0) `tpov_0111:0b1c(DS:[7D08 + byte 0x39])`. Always after: DS:880C := 3 if byte 0x21 = 0 else 4; global byte 0x18 &= 1; zero DS:C56E (2); DS:C584 := 0; when the redraw applies: `tpov_00ec:2ed1`, and outdoors with DS:8814 = 0 and global byte 0x23 = 1, `tpov_00ff:0000`. Restore DS:C591 |
| 2D CALL | `:1e4a` (OVR 0x2090) | Load 1; id := raw 1 (a word). Ids below; any other id does nothing |
| 34 CLOCK | `:1b23` (OVR 0x1D69) | Load 2; `tpov_00b2:02e7` with count v1 and unit v2: the seven time counters are global bytes 4–10 ($0005–$000B); v1 times: counter[v2] + 1 and carry (`tpov_00b2:01e9`); written back; then `tpov_00b2:0000` (time-passing effects). v2 > 6 would index past the 7 counters (machine artifact, s193: no script does) |
| 38 PROGRAM | `:1f1f` (OVR 0x2165) | Save DS:C591, set 0; if DS:7DE8 ≠ 0: DS:9CEE := DS:7DE9 (undo LOADCHAR), DS:7DE8 := 0; load 1; id := v1. Ids below. Restore DS:C591 |

**CALL ids** (`tpov_0040:1e4a`):

| Id | Effect |
|---|---|
| 1 | View refresh `tpov_0055:16b9` (OVR 0x7CA4): DS:A9F7 := `tpov_012a:06bc(x, y)`; if any of DS:C584, C586, C588, C589, C58B ≠ 0: zero DS:C56E (2), DS:AE7E := 1, redraw `tpov_010e:0000`, `tpov_00ec:301c`, clear those five flags, DS:A9F6 := `tpov_012a:05b9(x, y, facing)` |
| 2 | One square forward `tpov_0055:1285` (OVR 0x7870): facing 0 → y − 1, 2 → x + 1, 4 → y + 1, 6 → x − 1, wrapping inside 0..15 (signed compares: below 1 → 15 when stepping down, ≥ 15 → 0 when stepping up); DS:A9F7 and DS:A9F6 recomputed; DS:C589 := 1 |
| 3 | Picture animation: `root:6e21`, `tpov_0111:00a8` draws frame DS:AA34 of the loaded picture at (3, 3), `root:6e00`; DS:AA34 + 1, and past DS:AA33 back to DS:AA32; then `root:550a`: delay global byte 0x11 ($0012) × 100 ms |

**PROGRAM ids** (`tpov_0040:1f1f`):

| Id | Effect |
|---|---|
| 0 | `tpov_0075:011f`, the start / character menu (the unit of "Reroll stats?", "Character name:", the training hall's analogue); then, unless DS:AAD5 = 9, if global byte 0x21 = 0, global byte 0x23 = 1 and DS:C594 = 0: `tpov_00ec:2ed1` and `tpov_00ff:0000` |
| 1 | `tpov_0043:0000`: save to slot **Z** (`tpov_006e:2989` pushed (0, 1): no party trimming, slot Z in the directory DS:8750 without asking), then quit to DOS with exit code 0x17 (`root:6700(0x17)`: sound and screen shut down, `Halt`) |
| 2 | Quit to DOS: `root:6700(0)` (shut down, then Halt(0) `0x825:00e9`; the following `root:8339` is the same Halt and is not reached) |
| 9 | Camp: `tpov_0040:1ec2` (section 2.3: vector 2, the camp menu, vector 3 if interrupted); PC kept; then **EXIT only when global byte 0x23 ($0024) = 1** (`tpov_0040:0000`). The profile's `ProgramExitGuardCell` ("exit while the cell is 0") cannot say this; it needs an "exit while $0024 = 1" rule |
| other | Nothing |

PROGRAM 1 (save to slot Z and quit with code 23) is the end of the game: CONTROL.EXE then plays the ending and starts
GAME again with `1`, which loads slot Z (`pod-end-game.md` section 2). Its one use is the final script, block 75 at
$966C, right after $02EE := 255 (s187).

## 4. Saves

### 4.1 The writer (`tpov_006e:2989`, OVR 0x131D2; body from `:2a11`)

Arguments pushed (trim, auto-Z). trim ≠ 0 first removes every list member past global byte 0x1F (the party size)
(`tpov_0075:3770` pushed (1, 1)). auto-Z ≠ 0 saves to slot letter **Z** in the directory DS:8750 without a menu
(PROGRAM 1); otherwise the slot menu `tpov_0108:1009` offers ten slots ("A".."J"; Esc leaves when DS:AAE6 ≠ 0) and the
file goes to directory DS:93D4. File name = directory + `savgam` + letter + `.pty`. A disk-space check and a "Put save
disk in" prompt come first (`:2b20`–`:2c45`). Then "Saving...Please Wait" and BlockWrite in this order (`:2c6b`–`:2dfe`):

| Offset | Size | Content | Source |
|---|---|---|---|
| 0 | 1024 | Global area | DS:87F8 |
| 1024 | 5 | x, y, facing, DS:A9F6 (wall ahead), DS:A9F7 | DS:A9F3–A9F7 |
| 1029 | 1 | Previous game mode | DS:880D |
| 1030 | 1 | Game mode (3 / 4) | DS:880C |
| 1031 | 2 | Loaded wall-set block | DS:A9F8 |
| 1033 | 2 | The wall-set loader's second argument (`tpov_012a:0fdc` stores it, `:111c`; LOADFILES passes 0) : the wall slot, always 0 (`pod-view3d.md`) | DS:A9FA |
| 1035 | 1 | **Number of members written**: the list members counted up to 8 | local |
| 1036 | 328 | 8 × 41-byte Pascal strings (string[40]): member k's file name `CHRDAT` + letter + k (k = 1..8; the rest of each slot and the unused slots hold stack leftovers, as the shipped slot A shows) | local |

Total 1,364 bytes. Then per member k (at most 8): `tpov_006e:0ad8` and `tpov_006e:09f2(record)` handle the member files: `:0ad8` has the
`.sav` / `.thg` / `.efx` names and BlockWrites of 0x1FE bytes (the record) and 0x3F bytes (per item); `:09f2` has the
`.thg` / `.efx` names too (bodies only scanned, not read line by line: file handling, machine artifact s193). The member file writer `:0ad8` is read in
`pod-save.md` section 3 (empty item / effect lists: no file). If the list is empty, "WARNING: Problem Saving Characters" is shown.

**Vault** (`:2eba`–`:3089`): name = directory (DS:8750 for auto-Z, else DS:93D4) + `vault` + letter + `.dat`. When
DS:D924 ≠ 0 (the vault changed this session) `tmpvault.dat` is moved onto that name (`0x5c3:0174` erase, `0x5c3:01c3`
rename); else, when DS:D925 (the slot whose vault is current) ≠ this letter, `tpov_006e:30b1` reads that slot's vault
into the treasure buffer and `tpov_006e:3314` writes it under the new name (the rename branch skips `:3314`). Then
DS:D925 := letter, DS:D924 := 0, DS:94D5 := 1. The vault file's layout (12 money bytes, then 63-byte items): `pod-save.md`
section 4.

### 4.2 The loader (`tpov_006e:203e` menu, OVR 0x12887; reader `tpov_006e:239d` onwards)

The menu sets DS:AE83, the save kind: choice 0 → **1** (PoD `.pty`, directory DS:93D4), choice 1 → **0** (a Silver
Blades `savgam?.dat`, directory DS:92D4, the path `STARTUP.EXE` keeps in `POOL4.CFG`); the routine's own argument set →
**2** (PoD `.pty` in directory DS:8750: the slot-Z save). After "Loading...Please Wait":

- **DS:8811 := 1 only when DS:AE83 = 1** (`:2352`). So after a slot-Z load the next script init does clear
  $0097–$00C8.
- Kind ≠ 0: DS:D925 := the letter; BlockRead 1024 bytes into the global area, then 5 bytes to DS:A9F3, 1 to DS:880D,
  1 to DS:880C, 2 to DS:A9F8, 2 to DS:A9FA (the writer's order).
- Kind 0 (Silver Blades): seek to **5,140 (0x1414)** and read nothing before it; the global area is not loaded.
- All kinds: 1 byte count, 328 bytes of names. With the argument set, the save file is erased after reading
  (`0x5c3:0174`) (file handling, machine artifact s193; only seen in the disassembly, not run).
- DS:8810 := 1, global byte 0x1F (party size) := 0, then per name (count entries): a new 0x1FE record, the member
  loader **`tpov_006e:10ba`** pushed (name, record, 1, 1) (the 439 → 510 Silver Blades conversion lives in this
  routine, around OVR 0x11A40 per the survey). For kind 0, a record with byte 0x147 ≥ 0x80 (an NPC) has its items
  freed (`root:03ed` far `0x670:03ed`). Then `:1ea6`, `:0450`, `:09f2`, `:07ff` and the combat icons (`CPIC`,
  `tpov_013e:0182`) per member (bodies not read).
- Kind ≠ 0, after the members: in 3D (global byte 0x21 ≠ 0) and DS:A9F8 > 0: reload map global byte 0x12
  (`tpov_012a:1150`) and the wall set `tpov_012a:0fdc` pushed (DS:A9F8, DS:A9FA); outdoors: `tpov_0111:0b1c(DS:[7D08
  + byte 0x39])`. If byte 0x39 changed by the load: the picture set reload as the $003A write does
  (`tpov_017e:004b`, then the palette calls). Then `0x670:0311` and `tpov_0108:167d`.
- The script is not in the save: the area loop reloads it from $0016 (section 2.3, step 2).

**Silver Blades field mapping** (439 → 510): read and ported as the SotSB import (`pod-characters.md` section 2, `PodSotsbImport`); it is inside `tpov_006e:10ba`.

## 5. What the profile needs (summary for the port)

- ScriptBase $8000, prefix 2, area 7,680, 5 vectors, init vector 4. Roles: 0 step, 1 after step and search, 2 pre-camp,
  3 camp interrupted, 4 init (2.3).
- Regions: $0001–$0400 bytes (saved), $0401–$0800 character window (1.5, 1.6), $8000–$9DFF script; width from the
  type byte (< 2 → byte), never from the region; unmapped reads 0.
- Cells: old/current script id $0016 (global byte 0x15); map id $0013; map-loaded clear $0003; view mode $0022
  (byte 0x21, 0 = outdoors / mode 3); party size $0020 (byte 0x1F); position copies $0017/$0018 (written by the area
  loop after vector 0); search flag $0019; difficulty $0027 (LOADMON); temple / vault triggers $0014 / $0031; camp
  exit guard $0024; delay factor $0012; clock $0005–$000B. Init writes: $002B := 0, $002C := 0. Init clears:
  $0097–$00C8 unless a `.pty` save was just loaded. No view-flag write.
- New game script 16; demo script 4 (vector 4 only, then the party is removed); script id after load from $0016.
- RETURN on empty stack exits (survey). CALL ids 1, 2, 3; PROGRAM ids 0, 1, 2, 9 (9 exits only while $0024 = 1).
- Monster cap: 48 to start a LOADMON, 63 for its copies.

## 5a. Port (headless VM)

Where each part lives (profile `ecl-pod-1.10`, handler set `EclHandlerSet.Pod`). The game host does not play PoD yet
(`GameModule.Playable` refuses it); the headless VM, `ecl-run --vm ecl-pod-1.10` and the tests run it.

- **Profile** (`src/GoldBox.Core/Ecl/Profiles/EclProfiles.cs`, `Pod110`): section 5's cells, CALL ids 1/2/3, PROGRAM ids
  0/1/2/9 with `ProgramExitGuardCell` $0024 and the new `ProgramExitGuardValue` 1 (SotSB keeps $4C38 = 0), init writes
  $002B/$002C, init clears $0097–$00C8 (kept on the first init after a load: `InitKeepsLoadingFlag`), new game 16,
  demo 4, game modes 4/3. The script switch uses Curse's shape (`FollowScriptChangeCotab`) with PoD's own pass rules:
  global byte 0x20 := 0, the redraw when DS:880D ≠ 4 or DS:880C = 4. Opcode rows: 0x3C is SHOP (set), 0x41 ADDEXP (who,
  amount).
- **Memory** (`src/GoldBox.Core/Ecl/EclMemory.Pod.cs`, behind `EclMemory`): section 1 whole. `ReadTyped` / `WriteTyped`
  take the type byte; `Read` / `Write` are type 0. Program variables: DS:A9F3–A9F7 are `Position` (x, y, facing,
  wall ahead, event byte), DS:880C/880D `GameMode` / `PreviousGameMode`, DS:A9F2 `PodA9F2`, DS:A9F8 `PodWallSet`,
  DS:C589 `PodMoved`. The routines the writer calls (redraw, picture set, palette, `tpov_00ec:2ed1`) and the $0010
  effect walk raise `PodRoutine`. Text: `tpov_0055:0cd7` (read) and `:0a94` (store) as read here: the store writes
  globals and the name at $0401 only, nothing into the script. Checked by `PodVmMemoryOracleTests`: all 1,250 oracle
  cases match (value, changed bytes, program bytes, routine calls in order).
- **Handlers** (`src/GoldBox.Core/Ecl/EclVm.Pod.cs`, `ExecutePod`; record fields by `CreatureLayout.Pod`, the rest in
  `PodRecord`): every opcode 0x00–0x41 per section 3 and the core
  handlers read for the port: arithmetic `tpov_0040:010e` (result with operand 3's type; DIV stores the remainder byte
  in global byte 0x28 first), RANDOM `:01a5` (operand 2's type), SAVE `:0207` (operand 2's type; text by `:0a94`),
  COMPARE `:00bc`, CMPAND `:0af9` (text pairs from the string slots in order), AND/OR `:0d0b`, GETTABLE `:0d7e`
  (read and write with operand 3's type), SAVETABLE `:0de4` (operand 1's type), VMENU `:0e35` / HMENU `:0fe1`
  (operand 1's type), INPUTNUM `:0903` (v1 the length, operand 2's type), INPUTSTR `:0963` (cut to 40, empty → one
  space), ON GOTO/GOSUB `:134b`, APPROACH `:07a0` (global byte 0x36 counted
  down). VM state kept for a trace replay: `PodMonstersLoaded` (C595), `PodIconSlot` (B029), `PodMonstersPresent`
  (C58A), `PodC592`, `PodTreasureMoney` / `PodTreasureItems` (A7BE–A7CA), `PodSetup` (B027/B028/AEE8),
  `PodNoCharacter` (C58E), `PodPartyGone` (8814, also `ExternalStop`).
- **Host hooks** (`IEclHost`, defaults keep the other games' hosts unchanged; `ScriptedEclHost` logs them): `WaitKey`,
  `Journal`, `YesNo`, `ClearTextWindow`, `Sound` (music / effect), `PodShopStock` (the ids of DS:0017.., tables
  confirmed with `retrore decode`), `Shop`, `PodCombat` (vault / temple / treasure /
  fight), `PodLoadMonster`, `PodItemTemplate`, `PodSavingThrow`, `PodAttackHits`, `PodApplyDamage`, `PodCanTrain`,
  `PodDistanceAhead`; CALL and PROGRAM go to `Call` / `Program` / `ProgramCamp` as in the other games.
- **Golden traces** (`PodTraceReplayTests`, `tests/GoldBox.Core.Tests/Support/PodTraceReplay.cs`; fixtures
  `tests/fixtures-private/pod/dosbox-v1.10`): all 8 DOSBox-X traces replay equal instruction for instruction (PC,
  opcode, flags, DS:C580, DS:880C) to their end: start_intro 175, walk_a 217, temple_heal 37, fight_gate_dragons 29,
  fight_family_hostage 37, gate_newecl 96, sasha_treasure_newecl 150, overland_encounter_hmenu 422 (1,163). The VM is
  seeded from each trace's dump (`G:` → `PodGlobals`, `C`/`F`/`I` → the party, `B:` → position, modes, wall set),
  then `RunLoadedGame` and the keys as area-loop steps (`RunStepCommand`, NEWECL through the switch). Host answers
  come from the trace: YESNO from the flags after it, map reads (wall ahead, event byte) and turns from the `P:`
  lines, the overland move `tpov_0068:0153` as a test-side stand-in, rolls searched. The two fights end the
  recording inside COMBAT; the VM going on past it is not counted. Added with the replay: the area loop's
  $0017/$0018 := x, y before the step (section 2.3, step 8; the traces do not read them) was missing from the profile
  (`StepFromCells`).
- **Every vector headless** (`PodVmTests.Every_vector_runs_headless_without_faults`, `GOLDBOX_POD_DIR`): 56 blocks ×
  5 vectors from save A's global area and its six CHRDATAn records, as the area loop enters a script (vector 4 with
  the previous id in $0016, then the vector with the running id), every NEWECL followed through the script switch,
  seeded host answers, a made-up monster record for LOADMON: no unhandled opcode, every run ends by itself. Two runs
  end in a fault that is state, not VM: block 1 (the "set party variables" script, which no shipped script enters)
  goes back with a NEWECL to the id in $00C0, left 0; the program's loader would retry block 0 for ever.
  `PodVmTests.Area_entry_starts_script_16_and_the_demo_script_4` runs `RunAreaEntry` (new game 16; demo 4, party removed).

Approximated in the port (besides section 6; the dice routine `tpov_00e2:1374` is settled s215: it sums Random(s) + 1 through the runtime's `root:97e7`, the random
generator (each die Random(s) + 1, a member Random(size))): the fight `tpov_005f:010e` (the monster records LOADMON appended are taken off
the list at COMBAT's end); the effect test `tpov_00ec:27c1` as "the effect list holds the id"; item unready / remove
(`tpov_00aa:1845`, `tpov_00ec:18ef`) as a plain removal in ROB (DESTROY ITEMS unreadies through the host's `PodUnready`,
removes and runs the recount `tpov_00ec:0ebf` per member since s215; `tpov_00ec:18ef` itself only unlinks and frees); the
start menu, the NPC loader `tpov_006e:1e05` (ADDNPC), the shop stock ids and item builders (host); INPUTSTR's line
editor (host); fetch order as written in the handler (CMPAND fetches v2 before v1 in the program); DUMP's `tpov_0075:3770` (PoR's removal
rule, the party size not counted down); PROGRAM 9 inside the camp's own vector 2 / 3
faults (the program would recurse).

## 6. Formerly open (settled s215)

- SETUPMON's DS:AEE8 (read only in `tpov_0065:184c`): settled, the side mask (`pod-combat.md` section 2).
- DS:A9FA's meaning (the wall-set loader's second argument; LOADFILES passes 0): settled, the wall slot is always 0.
- The prompt text PSURPRISE shows (whatever DS:278C last held): presentation, not chased (s193).
- TREASURE's item names (uninitialised in the handler; named on the way to the pool, `pod-records.md`) and id 0 (a read before
  the table, machine artifact by rule).
- The Silver Blades 439 → 510 mapping (the vault file layout and the `.THG` / `.EFX` writers: `pod-save.md`): settled, `PodSotsbImport`.
- Character-window reads at $05FF–$0800 (stack residue) and word reads at $0400 / $9DFF: machine artifacts by rule (s193).
- DS:B16C (zeroed by the init, set 1 by the run loop): read by `root:1420` and written-then-read in `tpov_007c:134e` /
  `:2c72` (a wait flag, s215 xrefs): machine timing by rule (s193).

## 7. Corrections to the survey

- 3.3: global byte 0x15 ($0016) is the **current** script id outside the new script's vector 4 (the area loop and
  the switch routine write DS:C580 there after vector 4); it is the previous id only during that vector 4. It is how
  the script comes back after a load.
- 3.3: the special reads also include $0011's mode test on global byte 0x21 (≠ 0 → halved) and every special write
  stores the raw value into the cell as well. The character write whitelist also has **0x1EF and 0x1FC** (bytes);
  0xB0 is a word; the money words are word-aligned (odd addresses land on the word below).
- 3.3: the value fetch reads memory for types 1, 3 **and 0x80**; any type other than 0–3, 0x80, 0x81 returns stack
  residue.
- 3.1: the vector roles are now read from the program (2.3); the init clears $002B/$002C always and $0097–$00C8
  conditionally.
- 3.5: CHKPARTY 0x1E is a **stub** (operands only). CLRMON 0x1C resets the monster count, icon slot and treasure
  pool. PSURPRISE 0x22 is a Yes/No menu ("=" on Yes). PARLEY 0x2C: v ≥ 0x80 is **music**, 2–14 a **sound effect**.
  ADD EXP 0x41 multiplies the amount by **100** and divides per member by its class count; operand 1 ≠ 0 = whole
  party, 0 = current character. 0x40's bit 0x80 limits the removal to items with byte 0x32 ≠ 0. 0x3C opens **shop
  stock set** 1–11 (not a give-item). CALL 3 is a picture animation step; PROGRAM 1 = save to slot Z and quit
  (exit code 23), PROGRAM 2 = quit; PROGRAM 9 exits only while $0024 = 1. LOADMON's cap is 48 to start, 63 for copies.
- 5: the save's byte 1035 is the number of members written (≤ 8); DS:A9FA is the wall-set loader's second argument.
