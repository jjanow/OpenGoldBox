# The Dark Queen of Krynn: the ECL virtual machine

DOS v1.1, `DQK.EXE` (sha256 `3b41fb06…`). Addresses written 0xNNNNN are **file offsets in DQK.EXE**, DS:xxxx is the data
segment (file 0x63A20). Survey and file formats: `survey-dqk.md`. Our profile: `ecl-dqk-1.1` (`EclProfiles.Dqk11`), used
for v1.0 too: same opcodes, but not the same scripts. ECL 4, 5, 10, 18, 23, 26, 27, 32, 35, 42, 43, 49, 51, 54, 58,
59, 61 and 67 and GEO 38 differ (compared s234); v1.1 fixes script faults, one of them a dead end.

**In one line:** Dark Queen's VM is Pools of Darkness' (`pod-ecl.md`) rewritten in C: the same 66 opcodes in the same
roles, the same three memory regions. This file lists only what differs. Everything read here is from the disassembly;
A golden trace from the running game confirms it (section 7).

## 1. Memory

| VM address | Region | Size |
|---|---|---|
| $0001–$0400 | global bytes (far pointer DS:B20F, byte = address) | 1,024 |
| $0401–$0800 | record window on the current character | 1,024 |
| $8000–$AEE2 | script (Pools: to $9DFF) | 0x2EE3 |

Scripts have no two-byte prefix: byte 0 is $8000. Five vectors, each `01 01 lo hi`.

Global cells with a rule of their own:

| Cell | Read | Write |
|---|---|---|
| $000D | plain, and nothing in the program or the scripts ever writes it: 0. Scripts 42 and 67 read it as the current member's place. Ours answers the current member's place (original-bugs.md, s245) | plain |
| $0010, $0011 | wall ahead / facing, as Pools | $0011 turns the party, as Pools |
| $001A | | as Pools |
| $0022 | plain | view flag; unlike Pools the loaded wall set is kept |
| $0023, $002D, $0032 | as Pools | plain |
| $0034, $0035 | party x, y | as Pools |
| $003A | plain | the terrain look, only below 7 (Pools: 5) |
| $003D | the backdrop bits of the party's square, 0 to 3: bits 3 and 1 of map plane 3 (0x610E7 through the stub 0x1D99:148B); off the map 0. Nineteen compares in eight scripts (rests, the lava, the palace). Corrected s237: it is not the event byte, and ours read 0 | plain |

The stored width follows the operand's type, as in Pools.

## 2. The record window

Pools' window offsets are kept (offset = address - $0401) but each is mapped, one by one, to a field of the 414-byte
record. Read 0x406CD, write 0x41E1E. A word field comes back whole even for a byte operand; an offset not listed reads 0,
and a write there is dropped.

| Offset | Record | Meaning | Written? |
|---|---|---|---|
| 0x10–0x1D | 0x78–0x85 | six ability pairs (permanent, current), exceptional strength (current, permanent) | no |
| 0x1E–0xAA | 0xCE–0x15A | memorised spells and, from 0x157, the known-spell bits | yes, see below |
| 0xAD / 0xAE | 0x58 / 0x5A | race / class | no |
| 0xB0 (0xB1) | 0x52 | age | 0xB0 |
| 0xB2 | 0x89 | highest HP | no |
| 0xC8 / 0xC9 / 0xCA | 0x19A / 0x19B / 0x19D | knightly order / deity (a word) / the mage's robe | no |
| 0x137 | 0x90 | base movement | yes |
| 0x13B–0x142 | 0x93–0x9A | thief skills | no |
| 0x14B–0x150 | 0x4C–0x51 | steel, gems, jewelry (words) | yes |
| 0x151–0x15E | 0xA5–0xB2 | levels, former levels | no |
| 0x166 / 0x167 | 0x60 / 0x62 | gender / alignment | 0x167 |
| 0x170 | 0xBB | base AC | yes |
| 0x1EB | 0xCC | magic resistance | yes |
| 0x1ED | 0x64 | status; a write also sets "in play" 0x18B := (status = 0) | yes |
| 0x1EF | 0x66 | hostile | yes |
| 0x1FC | 0x198 | HP | yes |

**Emptying a memorised slot marks it.** 255 counts as 0. Writing 0 to a filled slot whose bit 0x80 is clear stores
slot | 0x80; on a marked or empty slot it stores 0. Any other value is stored as it is.

The name is a C string at 0x68 (15 characters and a zero).

## 3. Loading and running

- A new game starts script 4, the demo script 7.
- PROGRAM 3 (0x32978) takes one level from the current character (0x4F66D with DS:AD67 and 1, the level drain of effect 101). Script 0x3D
  runs it twice when the man in the coffer is helped.
- PROGRAM 1 (0x3878B, called at 0x328CF) plays the ending film; the script goes on after it. It writes no save, where Pools fills slot Z.
- Loading a script zeroes $0097–$00C8 unless the "loading a save" flag is up. NEWECL clears that flag first (Pools does it
  after the init).
- The compare flags are DS:B2F5–B2FA, in opcode order (= != < > <= >=); all compares are unsigned words (0x41346).
- **Four resets clear only the first four flags**, so `<=` and `>=` stay as the last compare left them: CMPAND (0x322E4), YESNO (0x330E8), the
  script init (0x402FB, seen in the long trace) and the step after a fight (0x4B68F, read). The other four (0x329EE, 0x4128C, 0x4134C, 0x4321D)
  clear all six. These are all the resets in the program.
- **COMBAT leaves its result in them.** The after-fight step 0x4B67C sets "=" alone when the party did not flee and "!="
  after a flight; 98 of the 284 fights branch on it at once (script 36 repeats its fights until the party has won).

## 4. Opcodes

Dispatcher table 0x32A54, opcodes 0x00–0x41, operand counts as Pools. The survey's table (`survey-dqk.md` section 3) has
every handler's address.

**IF skips whole instructions** (0x41645, jump table 0x4166A): every opcode's own operands, and for the variable lists
(VMENU, ONGOTO, ONGOSUB, TREASURE, HMENU, HMENUWIN) the list too. Pools' mis-skips are gone, so nothing in DQK's scripts
depends on one.

## 5. Handlers that differ from Pools

| Opcode | Address | Difference |
|---|---|---|
| 0B LOADMON | 0x42C63 | only queues (monster, count, picture) at icon slots 8–13; a seventh entry is dropped |
| 0C SETUPMON | | a distance of 0x10 means the outdoor picture pair (2, 2) |
| 14 CMPAND | | with a text operand it compares the addresses of two text slots, which never match (original bug; we compare the texts) |
| 14 CMPAND, YESNO | 0x322DE, 0x330E4 | clear only the first four compare flags: `<=` and `>=` stay as the last compare left them |
| 1C CLRMON | | empties the queue too |
| 20 NEWECL | | see section 3 |
| 21 LOADFILES | 0x42F3B | always loads the map; the wall set unless 255 or already loaded |
| 24 COMBAT | 0x3253B | builds the queue (0x43042), then the terrain's own fighters; $0037 := the smaller of itself and the free squares ahead; the game mode afterwards is 3 only with $0022 = 0 **and** $0024 = 1, else 4 |
| 2D CALL 2 | 0x41446 | the step wraps at the map's own size: x at map byte 1, y at map byte 0 |
| 2E DAMAGE | 0x4256C | "everyone" and "one at random" with a saving throw: who fails it takes half and who makes it all of the damage (or nothing), the wrong way round; the current member is right (original bug; ours is right; `DqkGateProgramTests`) |
| 36 ADDNPC | 0x4333F, 0x359E6 | the NPC's id goes to record 0xBD, morale to 0x9B as v2 / 2 with bit 0x80; with a full party the current member is marked as an NPC (Pools' bug, not kept) |
| 37 FINDCHAR | | compares the C-string name |
| 3B SPELL | | looks through 137 slots |
| 3C SHOP | 0x436DB | nine stock sets; a set outside 1–9 is 1 |
| 41 ADDEP | 0x434A0 | the "can train" byte is record 0xCD |

**The monster builder** (0x42CBC, once per queue entry): nothing once 40 monsters are in; a hostile monster's HP and
highest HP are scaled by the difficulty $0027 when that is 1–5: × ($0027 + 1) / 4, and both become 1 when either product
is 0; then count - 1 copies.

**The terrain's own fighters** (0x41AF8, table DS:75AA by $003A): monsters 20, 20, 42, 17, 61, 21, 7; ten of them, up to 50
in all; hostile only on terrain 5.

**Shop stock** (DS:75C6 first, DS:75D8 last, one-based into the words at DS:75EA): sets 1–9 are entries 1–31, 32–37, 38–45,
46–53, 54–61, 62–66, 67–71, 72–76, 77–121.

## 6. Records in the files

**Item** (17 bytes: ITEM.DAT ids 1–254, a monster's items, a saved item; byte 0 = 0xFF is an unused id):

| Byte | Field | Pools' template byte |
|---|---|---|
| 0 | type | 0 |
| 1–3 | name words | 1–3 |
| 4–5 | weight | 9–10 |
| 6–7 | value | 12–13 |
| 8 | plus | 4 |
| 9 | save bonus | 5 |
| 10 | readied | 6 |
| 11 | unidentified-name bits | 7 |
| 12 | cursed | 8 |
| 13 | amount | 11 |
| 14–16 | effect bytes | 14–16 |

The engine keeps items and effects in Pools' 63-byte and 9-byte form and converts where a file is read or written
(`DqkRecord`), so Pools' item rules work on them unchanged.

**Monster** (MONCHA.GLB, unpacked): the 414-byte record, u8 effect count, u8 item count, 5-byte effects (id, u16 duration,
data, flag), 17-byte items, a zero when the length would be odd.

**Saved game** (`SAVE\SavGam?.QSV`, slots A-J, the shipped one is A; writer 0x36307, member writer 0x35360), always 7,965 bytes:

| Offset | Size | Content |
|---|---|---|
| 0 | 1,024 | the globals, $0001 first |
| 0x400 | 5 | x, y, facing, wall ahead, square byte (DS:C9F0–C9F4) |
| 0x405 | 2 | DS:AE67, the previous mode |
| 0x407 | 2 | DS:AE57, the mode |
| 0x409 | 2 | DS:CA03, the wall set |
| 0x40B | 2 | DS:CA05: only saving, loading and the start touch it (0x35A58, 0x36307, zeroed at a new game); kept as loaded |
| 0x40D | 2 | members (at most 8) |
| 0x40F | | per member: the record with its item count as a dword at 8, the items (17 bytes; a scroll bundle, type 0x49, is followed by "amount" scrolls), the effects (9 bytes with the link at 5: another follows while it is not 0) |
| then | | filler: the start of the item table in memory (17 bytes of 0xFF, then ITEM.DAT), up to 7,965 bytes in all; a bigger party makes a longer file |

The writer is 0x35360 per member, the reader 0x35A58. The four dwords of links and byte 0xC9 (the member's own count of the list's items,
a bundle once: 0x0A7C2) are the program's; `DqkSave.Write` rebuilds the shipped save byte for byte.

**Vault** (`VAULTx.DAT`): three dwords of money, 0xFFFF, a u16 count of items, the items as in a save (a bundle's scrolls behind it and not
in the count), then the filler, up to 50 items. The shipped one is empty.

**Map** (GEO.GLB): byte 0 is the **height**, byte 1 the **width** (the step wraps so, and the east and west walls of
neighbouring squares agree on every map only that way; the survey had them the other way round).

## 7. Checks

`DqkProfileTests` (real files through `GOLDBOX_DQK_DIR`): all 47 scripts decode clean (44,780 instructions, no overlap),
every one of the 235 vectors runs headless from the shipped save without a fault, all 20 maps, 98 monsters and the save
read. `tools/scripts/ecl.py --vm dqk` lists and checks the scripts.

`DqkTraceReplayTests`: a golden trace of the original under DOSBox-X (Palanthas, the bar, the palace, script change to
Caergoth, six moves; private fixture with its recipe) replays instruction for instruction, 281 of 281, with the program's
squares after each step. A second, longer trace (`trace_town_dragons_cave`: the town, a voyage, the
fight with three dragons, the cave of script 10) replays 1,320 of 1,320. Rig: `tools/scripts/dqk_dosbox_game.py`, `tools/dosbox/ecltrace_dqk.s` (INT 65h at 0x32C85).

## 8. Exploring

The routines are Pools' (`pod-explore.md`), so `PodExplore` runs them: forward key 0x43A6A, 3D move 0x43B26, overland move
0x43C07 (0-37 by 0-14), command loop 0x43DC5, step 0x441B3. What differs is the map (far pointer DS:CA08, header: byte 0
height, byte 1 width):

- Every edge and wrap uses the map's own size; a square is y * width + x. In memory the planes sit 784 bytes apart (28 x 28).
- The barrier reader 0x60D84 looks at one bit per face (north 0x01, east 0x04, south 0x10, west 0x40): 1 is open, 0 shut.
- The wall reader 0x60F08 always wraps; the barrier and square readers read nothing off the map in scripts 0 and 80.
- INV (0x43CA1): the forty flags $006F-$0096 in order, each one's name through the pointers at DS:78C8; the text at DS:7B8F
  when none is set.

## 9. Set-up file and arguments

`DISK1\DQK.CFG` (144 bytes, read at 0x37910 to DS:ACD6): word 0 graphics (0 VGA, 1 EGA, 2 Tandy), word 2 sound (6 none),
word 10 the save drive's letter (0: `SAVE` below the program), from 12 the Death Knights save path for the transfer. For a
Sound Blaster START.BAT also passes its port, interrupt and DMA channel (`SB`, `SI`, `RB`).

## 10. Import

`goldbox-import dqk GAMEDIR OUTDIR` (`DqkImporter`) writes scripts, maps, areas, monsters, item templates, item types and
INV's names, then checks that all 167 blocks rebuild byte for byte. v1.0, v1.1 and the German release all import; the program's
hash names the release. Monster 27, the Sahuagin Lord, is 16 bytes short in both
English releases; the import puts them back (`DqkFiles.MendMonster`, original-bugs.md) and then checks against the repaired block.
From each of the three also the program's tables, spell and item names (dqk-program-tables.md). Sound: the AIL drivers, songs and effects as they are (sound.md section 16).
The shipped save and its vault become `saves/a.json`. `DqkReleaseTests` imports all three (dqk-program-tables.md section 6).
