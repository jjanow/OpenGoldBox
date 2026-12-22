# Champions of Krynn (DOS v1.2): the $7C00 character view (409-byte record)

Read s216 (lane B) from the `cok12` Ghidra project and checked under unicorn (`tools/scripts/cok_view_oracle.py`,
private fixture `tests/fixtures-private/cok/program-v1.2/view.json`). Form as `survey-sotsb.md` section 10.2 (SotSB)
and `cotab-ecl.md` section 4 (Curse). Addresses: GAME.OVR file offset / `tpov` unit address; DS:xxxx is DGROUP 0x0BC6.

Pointers the view uses:
- DS:6096 the current character's record (far pointer); DS:609A the party list head; the next member's far pointer
  is at record **0x17F** (SotSB 0x19D: the tail is SotSB − 30).
- DS:8855 the "member missing" byte (LOADCHAR `tpov_003e:02e9` sets it to 1 when the list has no member v, 0 when it
  has; SotSB DS:A4D1).
- DS:5782 the disk byte, DS:5783 the disk before it (SotSB DS:7420 / 7421).
- DS:4B2C the far pointer to the area buffer; the cell $7F3E is at buffer + 0x67C (as SotSB's DS:67CA).
- DS:883B LOADCHAR's removal arm (SotSB DS:A4B7), DS:883A its twin (SotSB DS:A4B6).

## Reader

OVR **0x921A** (`tpov_004e:07d9`), Pascal `(address, var handled: byte)`: k = address − $7C00. The handled byte is set
to 1 first; an offset with no case clears it (the VM then reads the cell). A case that sets no value returns residue
(the uninitialised local; 0xEEEE under the oracle's stack fill). "signed" = the byte sign-extended to the word.

| k | Value | k | Value |
|---|---|---|---|
| 0x15 | rec 0x13 | 0xC9 | rec 0xFE + f · rec 0x106 (signed bytes) |
| 0x18 | rec 0x19 | 0xCC, 0xCD, 0xD0 | rec 0xFB, 0x100, 0xFD (signed), **no f term** |
| 0x19 | rec 0x1B | 0xD6, 0xD8 | rec 0x109, 0x10A (signed) |
| **0x61** | rec 0x5C | 0xF7 | word rec 0x130 |
| 0x72, 0x73 | rec 0x5A, 0x5B (signed) | 0xF9 | rec 0x132 |
| 0x76 | rec 0x62 | 0x100 | 0 while DS:8855 ≠ 0; else rec 0x188 mapped 0→1, 3→6, 4→5, 5→4, 6→3, 7→7, 8→2, other → 0 |
| 0x9B | rec 0xD1 | 0x10C | 0x80 if rec 0x18A = 0 and rec 0x18B ≠ 0; 0x81 if rec 0x18A = 1; else 0 |
| 0xA0 | rec 0xD6 (signed) | 0x10D | residue (case, no value) |
| 0xA5–0xAC | rec 0xDB–0xE2 (code: 0xDA + k − 0xA4) | 0x119, 0x11B | rec 0x197, 0x198 |
| 0xB8 | rec 0xE7 | 0x2B1, 0x2B4 | low byte of the count of members before the current record (OVR 0x91B4 `tpov_004e:0773`, walks DS:609A by rec 0x17F; the list length if it is not listed) |
| 0xBB–0xC3 (odd) | words rec 0xEB–0xF3 | 0x2CF | PoR's $6DCF table keyed by rec **0x1B**: 3→0, 4→5, 5→10, 6→15, 7→20, 8–12→25, 13→30, 14→35, 15→40, 16→50, 17→55, 18–25→60, else residue |
| | | 0x312 | the disk byte DS:5782 |
| | | 0x33E | the cell $7F3E (party size) |

41 handled offsets (40 with a value, 0x10D residue).

**f** (OVR 0x3AE0B, `tpov_00f7:0efb`): 1 when L > rec 0xD7 (signed bytes), else 0. **L** (OVR 0x3ADBB,
`tpov_00f7:0eab`): 0 unless rec 0x5A = 6; then the first non-zero of rec **0xF9–0xFF** (seven bytes), rec 0x100 when
all seven are 0. The oracle's trial 6 (0xF9–0xFF zero, 0x100 = 9) gives f = 1, so the scan is seven bytes, not six.
Read in s217 (`cok-records.md`): rec 0x5A is the race (DS:1140, 6 = Human), rec 0xF9–0x100 the current class levels
(eight bytes, cleric … thief, knight last), 0x101–0x108 the levels before a class change, and rec 0xD7 the level at
the change (the SotSB / Curse twins' place; nothing in CoK writes it, so it stays 0). So L is the first class level of a human, and
f is 1 once that level has passed the level of the change. The money words 0xBB–0xC3 are the first five coins
(silver, copper, bronze, platinum, steel); gems and jewelry are not in the view. 0xC9 pairs class byte 5 (0xFE, 0x106) like SotSB's 0xC9 (0x116, 0x11D).

## Writer

OVR **0x9641** (`tpov_004e:0c00`), Pascal `(address, value)`, after the cell is stored:

| k | Write |
|---|---|
| 0 | with value 0: DS:883B = 1 (LOADCHAR's removal arm); other values nothing |
| 0x20–0x59 | rec k − 2 (rec 0x1E–0x57; code: 0x1E + k − 0x20), low byte |
| 0xB8 | rec 0xE7 = v − 0x32 when v > 0xB2 (word compare), low byte |
| 0xBB–0xC3 (odd) | words rec 0xEB–0xF3 |
| 0xF7 / 0xF9 | word rec 0x130 / byte rec 0x132 |
| 0x100 | v = 1 only: rec 0x188 = 0, rec 0x189 = 1 |
| 0x10C | v = 0 / 0x80 / 0x81 → (rec 0x18A, 0x18B) = (0, 0) / (0, 1) / (1, 1); other values nothing |
| 0x119 | rec 0x197 |
| 0x312 | START root:73fe: DS:5783 = DS:5782, DS:5782 = (low byte + 1) div 2 in word arithmetic (0xFF → 0x80); SotSB's form |
| 0x322 / 0x324 / 0x326 | v > 0x80 (word compare): wall set (low byte AND 0x7F) into slot 1 / 2 / 3, OVR 0x3E2BB `tpov_010b:1025` (Pascal `(set, slot)`) |

No other k changes the record or the flags (oracle: k 0–0x12F and the four cells, seven values each).

LOADCHAR's removal (`tpov_003e:037d`, OVR 0xCE9) needs DS:883A ≠ 0 and DS:883B ≠ 0. DS:883A has three
references in the project, a read there and two clears (`tpov_003e:03bb`, `tpov_004e:01f8`), so the removal is
unreachable as in SotSB (G9 s160). The script memory writer cannot reach it either (s219, tpov_004e:0e06
decompiled): its region-4 cells are word stores to DS:8834 / 8836 / 8838 (none spans 883A), regions 0, 2 and 3 store
into the far buffers DS:4B28 / 4B30 / 4B34. A computed store elsewhere in the program is not ruled out; the whole program was
searched s228 (only $7C00 written with 0 sets DS:883B, `tpov_004e:0c00`; nothing sets DS:883A).

## Differences

Against **SotSB** (OVR 0x9830 / 0x9D20; record offsets SotSB − 0x0E to − 0x11 below 0xD0, − 0x18 from 0xD1, − 0x1E in the tail):
- New read case **0x61** → rec 0x5C. No read case for **0xC5** (five money words, as Curse) nor 0xCA, 0xCB, 0xCF.
- 0xCC / 0xD0 read their class byte plainly (SotSB: f-pairs); **0xCD** has a case (SotSB none).
- L scans seven class bytes (SotSB six).
- Writer's record range is 0x20–0x59 → k − 2 (SotSB 0x1B–0x65 → k + 3); no 0xC5 word write.
- The rest has the same shape: 0x100 map and its writer arm, 0x10C, 0x119/0x11B, party-list cases, $6DCF table,
  disk store (v + 1) div 2, wall sets, the k = 0 removal arm.

Against **Curse** (OVR 0x88BC / 0x8C27): CoK has SotSB's set, not Curse's PoR-like one: no 0xE4 script flag,
0x100 is SotSB's map (Curse: 1/0x80 and the read clears DS:8B87), the 0x100 writer is v = 1 (Curse v ≥ 0x80 and the
v = 0 arm), the disk store is (v + 1) div 2 (Curse stores the byte), and Curse has no 0x19/0x76/0x119 cases.
Shared with Curse: five money words (no 0xC5), only 0xC9 with f.

## Oracle

`python3 -P tools/scripts/cok_view_oracle.py GAMEDIR OUT.json` (unicorn is in the user site-packages, so `-P`, not
`-I`). por_emu boots CoK's Turbo Pascal 6.0 START.EXE / GAME.OVR unchanged. Seed 1, 12 trials (1–6 records each;
race byte 0x5A = 6 every third trial; rec 0x188 cycles 0–8; rec 0x1B 2–26; trials 3 and 6 pin L's scan):
**492 reads** (41 handled offsets per trial; the 12 × 0x10D residue reads are to be skipped by a test) and
**25,872 writes** (308 k × 7 values × 12). Every read and write matches the tables above (checked by a throwaway script in the
lane, since removed). Output fields as `sotsb_view_oracle.py`: `writes` rows are `[k, v, [[rec offset, byte]...], DS:5782,
DS:5783, DS:883B, [[set, slot]...]]`.
