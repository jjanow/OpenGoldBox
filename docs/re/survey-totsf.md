# Treasures of the Savage Frontier • DOS v1.00 survey

Step 8 G1, s247. **Start the port from Pools of Darkness v1.10.** Start the character transfer from Gateway. The survey covers the installed English DOS files and the four reported rules questions. There is no Treasures importer yet.

## Installation and program

The two English floppy sets in `reverse-engineering/dos/original-images/totsf` (1992, 720K × 3 and 1.2M × 2) give **the same 65 installed files**. Copy the files off the images into scratch and unpack TREAS1.EXE, TREAS2.EXE and TREASAVE.EXE into an empty directory with 7z, skipping duplicates. The driver and installer on the disks are outside this comparison. The German, CD and Amiga distributions still need their own comparisons.

The existing project `~/snap/ghidra/common/totsf100/proj` has the same GAME.EXE (71,971 bytes, unpacked image 78,976, DS at 0xC3E0) and GAME.OVR (310,572 bytes, 38 overlay units). Its README gives the load recipe. Addresses below are unit and offset. Reuse that project and its `decomp` folder for G3.

I tried Gateway first. Of 1,131 routine candidates in Treasures, 343 have a mutual match in Gateway and **748** in Pools at 0.60 or above. At 0.80 the counts are 185 and 574. The 0.60 matches cover 28,011 and 68,087 of 119,351 instructions respectively. To repeat, use `gtsf12/tools/pair.py` with the Treasures export as A, `gtsf12` and `pod110` as B in turn. It counts shared sequences of four instructions, masking addresses. A match suggests where to read next.

## Installed files

All 25 of Pools' DOS DAX filenames occur here. Gateway shares 10 of the 29. Counts below include duplicate blocks. The comparison uses expanded DAX records and the English DOS releases.

| Files | Treasures | Comparison |
|---|---|---|
| GAME.EXE, GAME.OVR, CONTROL.EXE, STARTUP.EXE, START.BAT | Main game, setup and launch | Pools layout, Gateway has START1 and GO |
| ADLIB, IBMSND, SBLASTER, TANEXTX, TANSLTL (.COM) | Five drivers | Gateway uses EXEs, Pools has these names |
| ECL1 | 30 scripts | Pools single archive, Gateway uses five |
| GEO1 | 41 × 1,026 bytes, ids 16–40 and 47–62 | Same size in all three |
| WALLDEF1, 8X8D1 | 12 each, ids 1, 2 and 7–16, 2,340 and 16,818 bytes | Pools sizes, Gateway 780 and 2,257/8,458 |
| 8X8D0, BACK1, SKYGRND | 2 fonts, 3 backdrops, 12 sky/ground | All three BACK1 blocks identical to Pools |
| BIGPIC1, PIC1, PIC1A, SPRIT1 | 6, 72, 67 and 12 blocks | Pools family plus PIC1A, Gateway lacks SPRIT |
| BORD, BORDERS, CURSOR, TITLE | 10, 4, 1 and 6 blocks | Four borders and cursor identical to Pools. Title blocks 64,910 bytes |
| CBODY, CHEAD, COMSPR | 128, 28 and 44 blocks | Same sets of expanded bytes as Pools (128, 27 and 38 distinct) |
| CPIC1, DUNGCOM, WILDCOM | 204, 8 and 1 blocks | 58 combat pictures at the same ids as Pools. WILDCOM matches too |
| OVER | 11 blocks (1–4, 51–57) | Seven maps and four smaller blocks. Keep the second range |
| ITEMS, ITEM0 | 2,048 bytes and block 1 of 4,318 | Pools sizes. Item stride 16 in the mask lookup at 011B:02FD. Gateway's is 24 |
| MON1CHA, MON1ITM, MON1SPC | 102 × 510, 46 lists of 17-byte items, 52 lists of 9-byte effects | Pools lengths. Gateway uses 422/63/9 |
| MUSIC, ZOUNDS | 2 and 11 blocks | Pools sizes for MUSIC, 9 distinct sound blocks shared with Pools |
| SAVGAMA.PTY, VAULTA.DAT | 1,364 and 12 bytes | Pools save family. Gateway ships roster characters |
| CHRDATA1–8 | Eight 510-byte SAV, eight THG and seven EFX | Inventory and effects use the monster strides. Member 8 has no effects file |

For G4, take the Pools record and party layout and check every field. The party starts at DS:930C, next +1E3, inventory +1A7, status +1ED, HP +1FC. The game's global pointer is DS:7E10. Gateway's adventure and exported characters make it a transfer source. Its 422-byte party reader would cut off all seven level bytes here.

Of the 2,048 bytes in ITEMS, 35 differ from Pools. All eight shipped characters, including the two extra members, have current levels in +151..157. The Gateway roster uses 422 bytes before equipment.

## Scripts

`python3 -B tools/scripts/ecl.py check DIR --vm totsf` on the installed game. The loader in 0058 drops the two-byte prefix, allocates 0x36B1 bytes and fetches at PC minus $8000. All 30 blocks have five vectors and a 0x1388 prefix. Ids 4, 16–40, 47, 49–51. Block 4 has no matching map. The largest block including its prefix is 13,353 bytes.

The dispatcher in 0043 reads DS:A719 through opcode 44. The IF skip at 0058:16A0 counts two operands on 21 and 37 and four on 0C, 14 and 42–44. Starting with Pools' operand rows, these are the additions, in hex.

| Opcode | Handler | Evidence |
|---|---|---|
| 42 | 0043:0F2D | 30 LOADMAP. Map and three wall sets. A wall value 0 or 255 clears the slot. See 0144:1700 and :147D |
| 43 | 0043:1BDC | Two FINDITEM. Scan the party's packs for a type and three name bytes. Type zero ignores type, first name zero ignores the name. Returns through the comparison flags |
| 44 | 0043:2764 | No reachable use. Same filter, unready if necessary and remove the first match, then return. Gateway 40 goes on to remove further matches |

The two name checks use 0043:1B6E. The two uses of 43 are 28:$8AFE and 37:$94F8. Keep the one-operand opcodes 32 and 40 distinct. Six uses of 41. The only CALL targets seen are 1 and 2. PROGRAM ids 0, 3, 4, 5 and 9. G2 must read the handlers, especially these calls and party views, and check their outcomes.

The decoder reaches 241,574 of 244,205 script bytes on hard paths, one more by speculation. It reads 20,487 instructions with no overlap, decode error, unhandled opcode or IF skip of the wrong length. The remaining 2,630 bytes include 590 unclassified bytes in 14 runs. This is a static check. G2 still needs the run of each vector.

## Companion after a refusal (TSF-B1)

The [player comment](https://crpgaddict.blogspot.com/2019/08/treasures-of-savage-frontier-red-menace.html) concerns the first invitation and a later recruit. The camp choice about the couple is a different event.

Script 17 at $8040 loads member zero and copies $0567 (record +166, gender) to $0104. With a male lead (0), declining Siulajia at $8FD1 takes $902D. She leaves, and neither the portrait nor the name is set. The later scene at $8C57 checks whether she is present. When she is absent, accepting at $8CB8 adds monster 36 at $8CDD. The equality test at $8CE2 then jumps to $8CFA, **skipping both writes** at $8CED and $8CF3. The roster has a companion but $0105 and the name at $00F5 still have their initial values.

The other paths explain the split. A female lead who takes 36 records portrait 22 and his name. A male lead who takes 37 at $8FF6 records portrait 21 and her name. A female lead at $8F7E goes directly to the departure. Scripts 18 at $95F4 and 21 at $976B use that portrait as a condition. Keep recruitment separate from romance eligibility. Before patching the imported script in G5, trace each consumer of $0105 and $00F5. A blanket change to the gender branch could start unwanted scenes. Cover accept, refuse, both leader values and re-entry with a full roster.

## Combat and the former cleric (TSF-B2)

The [report](https://steamcommunity.com/app/1882280/discussions/0/565911090118248581/) concerns one point of THAC0 and extra slots from Wisdom. The following checks use the original class routines, with no equipped gear. Run `python3 -B tools/scripts/totsf_party_probe.py DIR` with Unicorn 2.x.

- **Accuracy.** 011B:02FD takes the best attack byte from DS:5F98 + class × 22 + level, capped at index 21. The fighter, paladin and ranger rows coincide from 1 through 11. For all three the byte at 6, 7, 8, 9, 10 and 11 is 44, 46, 46, 48, 48 and 50. Two points every other level explain the apparent stall at an even level. No penalty at equal level in this pass. The attack rate is separate. +168 rises to 3 for fighters and paladins at 7 and rangers at 8. DS:604C holds the level limits (fighter and paladin 10, ranger 11). Keep the actual table. A displayed discrepancy on a particular equipped or imported character still needs that record.
- **Cleric.** A human's first current level must exceed the level at change (+139) before the former levels count (011B:0BE1, :0C62, :12DE). 011B:0000 clears 27 slots from +17D, then uses the active level. The cleric helper :05A4 uses DS:645C + 9 × level, with the Wisdom tests at +15. A level 6 cleric changed to fighter gets zero cleric slots at fighter 6. At fighter 7, Wisdom 12 gives 3/3/2 and Wisdom 18 gives 5/5/3, the same as a single cleric 6. This checks the slot calculation after reactivation. The class change clears memorised spells separately. At G6 check the training, loading and memorisation callers before closing the report.

## Temple REPAIR

The original party loop at 004F:0971 agrees with [the shell reading](rules-1992.md) and the existing `RepairRule.Totsf`. The survey probe uses the real loop with effect operations, spell calls and recalculations replaced by recorded calls. The spell stand-in restores one lost level and lets Resurrection fail. The probe checks the caller's decisions and order.

- Free, all party members. Remove 44 and 21, then DS:4550–4553 (1F, 22, 2B, 2C). Poison 37 brings zero HP to 1 and, under DS:9E23, removes 37, 16 and 0F. Status becomes 0 and the member enters play.
- Status 6 and race other than 0 requests spell 69. Status 7 returns to play. Restore with 66 while any of the seven current levels is below its maximum, then recalculate 0 through 5. A drain from 5 to 3 required two calls in the probe. The disease ids are hexadecimal. The spell numbers 66 and 69 are hexadecimal too.
- Copy maximum HP except at status 6 or 8. Status 4 returns to play. A failed resurrection and an elf still dead both kept 0 HP. Pools fills a dead member's HP too. Bind the Treasures variant at G4 and exercise it through the temple when the module runs.

## Next

G2 starts with Pools' ECL profile. Check the memory map, map and wall loads, item matches, calls, program services and the unexplained runs. G3 should pair against Pools first. Training caps, Wisdom and class changes, companion state, temple repairs and the Gateway transfer each need tests at their actual callers.
