# The 1992 shell's missing rules, read from DQK, TotSF and MC (backlog step 18e)

The rules behind the 1992 commands that the shell adds to every module (`../reference-experience.md`): temple REPAIR,
shop AMMO, the difficulty LEVEL, the status line, INV, DISPLAY and LOAD from camp. Read s198 from the programs.
Facts are read in the program unless marked `[?]`. No DOSBox-X run was made: every rule below is a short routine read
whole.

## Sources and addresses

| Game | Files | Read with | Addresses |
|---|---|---|---|
| Treasures of the Savage Frontier v1.00 (`totsf/v1.00_1992_3.5in-720K`, PGPP [!]) | `GAME.EXE` + `GAME.OVR` (Turbo Pascal 6, EXEPACK) | retrore project `~/snap/ghidra/common/totsf100/proj` | `tpov_NNNN:xxxx`; DS = paragraph 0x0C3E |
| Buck Rogers: Matrix Cubed v1.0 (`mc/v1.0_1992-01_5.25in-1.2M`) | `START.EXE` + `GAME.OVR` (Turbo Pascal 6, EXEPACK) | retrore project `~/snap/ghidra/common/mc10/proj` | `tpov_NNNN:xxxx`; DS = paragraph 0x0E87 |
| The Dark Queen of Krynn v1.1 (`dqok/v1.1_wizardworks-ce-vol2_3.5in-1.44M`) | `DQK.EXE` (Borland C, RTLink/Plus overlays) | capstone on the file; since s207 also retrore project `~/snap/ghidra/common/dqk/proj` (a flattened copy, below) | "DQK file 0x…" = offset in `DQK.EXE`; DS = file 0x63A20 (`survey-dqk.md` section 8) |

Both retrore projects were made as `por13` / `cotab13`: `retrore load GAME.EXE --base-segment 0 --overlay GAME.OVR -o
X.export`, then `retrore ghidra import X.export proj`. Pools of Darkness (`pod110`) was compared where TotSF matches it.

DQK's project (s207): retrore has no RTLink/Plus loader, so `tools/scripts/dqk_flatten.py DQK.EXE DQKFLAT.EXE map.json`
first writes one MZ with every overlay at a segment of its own (root as linked, data at its link segment 0x322E,
overlay fixups turned into MZ relocations, each root stub turned into a direct `jmp far`), then `retrore load
DQKFLAT.EXE --base-segment 0 -o dqk.export` and `retrore ghidra import dqk.export proj`. The overlay table (link
segment, flat segment, file offset) and the address formula are in the project's `README.md`. Ghidra's segments are
64 KB-aligned while an overlay holds several real code segments, so `jmp cs:[bx+…]` switch tables resolve wrongly and
such routines are read with capstone on the export's `image.bin`. Overlay code that names another overlay's link
segment directly is pointed at the overlay that can be resident beside it (overlays 4–8 → overlay 3, unique;
overlays 1–2 → overlay 0 or 3, overlay 0 chosen: an inference `[?]`).

TotSF is built on PoD's program: the same character record (status +0x1ED, in play +0x1EE, HP +0x1FC, max HP +0xB2,
abilities +0x151 / maxima +0x15F, race +0xAD, party link +0x1E3) and the same game block (a far pointer, TotSF DS:7E10,
PoD DS:87F8; "global byte N" below is that block's byte N).

## 1. Temple REPAIR (TotSF, DQK)

The temple's top menu is HEAL VIEW REPAIR EXIT in both (TotSF `tpov_004f:0b9f`, words DS:325C; DQK file 0x4D3A6, menu
pointer DS:3F35). REPAIR runs at once on the whole party; **it is free in both**: no price, no question, no money read
or written (TotSF `tpov_004f:0971` read whole; DQK file 0x4D1AA read whole). The price questions (the pay-for-cure question,
DQK DS:3DEE) belong to HEAL, not to REPAIR.

### TotSF `tpov_004f:0971`

For each member of the party list (DS:930C, link +0x1E3), in order:

1. Remove effects 0x44 (enfeebled) and 0x21 (blind), then the four diseases DS:4550..4553 = 0x1F, 0x22, 0x2B, 0x2C
   (`tpov_00fb:0177(0, 0, id, member)`).
2. Poisoned (effect 0x37, `tpov_0105:29b7`): HP 0 becomes 1; with DS:9E23 = 1 remove 0x37, 0x16 and 0x0F; in play 1,
   status 0.
3. Status 6 (dead) and race +0xAD ≠ 0: Resurrection's routine (spell 0x69 through [DS:A3CE], member in DS:A428).
4. Status 7 (stoned): status 0, in play 1 (HP left as they are).
5. While any ability +0x151..+0x157 is below its maximum +0x15F..+0x165 (unsigned): Restoration's routine (spell 0x66
   through [DS:A3C2]); the loop repeats until none is below.
6. The recalculations 0..5 (`tpov_00fb:1cab(k, member)`).
7. **Status neither 6 nor 8: HP := max HP.**
8. Status 4 (unconscious): status 0, in play 1.

This is PoD's Repair (`PodTemple.Repair`, `tpov_004c:0921`) step for step, with one difference: PoD restores HP
unless the status is 8; **TotSF also leaves a dead member's HP alone** (a member whose Resurrection failed, or one with
race 0, stays dead with its HP unchanged).

### DQK file 0x4D1AA

The same order on DQK's record (status word +0x64, in play +0x18B, HP +0x198, max HP +0x89, abilities +0x9E..+0xA4,
maxima +0xA5..+0xAB, race word +0x58; party list DS:C6E5, link +0):

- removes 0x44, 0x21, then seven effects from the byte table DS:6317 + 1..7 (file bytes 22 2B AC D7 B9 2C 03; what
  0xAC, 0xD7, 0xB9 and 0x03 are in DQK's effect numbering is `[?]`);
- poison as TotSF (0x37, 0x16, 0x0F with DS:B184 = 1; in play 1, status 0);
- Resurrection (0x69 through file 0x1D99:0F31) only when status = 6 and the race word is **neither 0 nor 1** (`[?]`:
  which race 1 is);
- stoned 7 → 0; Restoration (0x66) while an ability is below its maximum; recalculations 0..5 (file 0x48F:1DFC);
- HP := max HP unless status 8 or 6; status 4 → 0, in play 1.

## 2. Shop AMMO (MC only)

Only Matrix Cubed has it: its shop line is "Buy Sell Ammo View Pool Take Divvy Exit" (GAME.OVR 0x1CA7A). DQK's and
TotSF's shops have no such word (DQK "Buy View Take Pool Share Appraise Exit"; TotSF's manual "BUY ITEM VIEW TAKE
POOL SHARE APPRAISE EXIT"). The routine is `tpov_0067:08b6` (called from the shop `tpov_0067:0f39`), its price
helper `tpov_0067:0705`.

- **The list:** the active member's items (+0xF7 list, link +0x2A) whose item type T (+0x2E) has, in the 9-byte type
  table (DS:536E, read from the file `ITEMS` by `tpov_0048:08d2`), byte 0 = 0 and class byte 2 not 0 and not 8, and
  whose flag byte +0x34 has bit 0x20 (`[?]`: what the bit means; probably "readied"). No such item: a line saying the member has no
  missile weapons, and the shop goes on. Each row shows the item's name and the prices of its two choices.
- **Two choices per item** (hotkeys C and F; menu words "Clip" and "Fill"):
  - a **big magazine** when the type's class is 7 or 9 (the set constant CS:06E5 = {7, 9}): maximum 250 rounds, a clip
    is 10;
  - otherwise maximum 10, a clip is 1.
  - Clip: amount = min(maximum − rounds, clip); Fill: amount = min(maximum − rounds, maximum). (Rounds are the item's
    byte +0x38; the subtraction is unsigned 16-bit.)
  - Units = (amount + 9) div 10 for the big magazines, else the amount.
  - **Price = units × the word DS:0D7C + 2T** (16-bit). The shipped table gives: T 5 10, 6 5, 7 10, 9 35, 10 50,
    11 100, 12 50, 13 35, 14 100, 15 80, 17 80 (class 9), 18 100 (class 7).
- **Buying** (only when rounds < maximum, else a full-already line): when the member's money (+0x2B, 32 bits) is below the
  price and the team's pool (DS:72BA, 32 bits) can make up the rest, the pool pays the difference and the member's
  money becomes the price; still short: the not-enough-money line. Else the money − price; a purchase line naming the member (C: a clip
  bought; F: the weapon reloaded); rounds + amount, at most the maximum. The list is built again after each buy.

## 3. The difficulty LEVEL

| | TotSF | DQK | MC |
|---|---|---|---|
| Words | Novice Squire Veteran Adept Champion | the same | Novice Cadet Trooper Veteran Ace |
| Store | global byte 0x26, 1..5 (`tpov_0074:16ae`: pick + 1) | game byte 0x27, 1..5 (file 0x462C5) | block DS:4418 + 0xB6, 0..4 (`tpov_005f:0234`, by hotkey letter) |
| New game | 3 (`tpov_0087:054e`, `:0937`) | 3 (file 0x37EF3, 0x381B5) | 2 (`tpov_0048:0566`, `:09f9`) |
| Monster HP | LOADMON `tpov_0043:0484` | file 0x42D14 | monster load `tpov_0033:0509` |
| Party to-hit | `tpov_00fb:1605` | file 0x84E8 | `tpov_0092:05f2` |

Every read of the level in the three programs was found by a byte scan for loads of the block pointer followed by the
level's offset (the same scan on `pod110` finds all of PoD's reads, LOADMON, the menu, the resets and the to-hit), so
the list above is complete for the programs. Scripts can read the level as VM memory; that is content.

- **Monster HP** (as SotSB's and PoD's, `sotsb-difficulty.md` section 2), with the level counted 0..4 here: a hostile
  creature (TotSF +0x1EF = 1, DQK word +0x66 = 1, MC +0xD6 = 1) has current and maximum HP × (level + 2) div 4,
  both set to 1 when either is 0. TotSF and DQK store the low byte (the SotSB wrap); MC's HP is a 16-bit word
  (+0xE3, copied to +0x45), so it does not wrap below 65,536.
- **The party's to-hit** (as PoD's): an attacker on the party side gets the party's to-hit modifier (TotSF global
  byte 0x2E, DQK game byte 0x2F, MC block DS:441C + 0x371) plus **+2 at Novice, +1 at Squire, 0 at Veteran, −1 at Adept,
  −2 at Champion** (signed byte arithmetic); a hostile attacker gets the monsters' modifier (TotSF global byte 0, DQK game byte 1, MC +0x370),
  with no level term.
- **Experience is not scaled by the level in any of the three programs.** The after-combat share sums each defeated
  hostile creature's experience word (TotSF `tpov_0052:026f` +0x198; DQK file 0x4A51B +0x54; the same shape as PoD's)
  plus the money and item terms, divided by the party count; the award (TotSF `tpov_0052:0557`) splits it by class and
  prime requisite. Neither routine reads the level, and LOADMON does not touch the experience word. The rule books'
  claim (TotSF Rule Book, Level Menu) that harder levels reward more experience is not what the programs do; the
  harder levels give more experience only per hit point of monster, not per fight.

So for Pool of Radiance and Curse (which already scale monster HP as SotSB), **the missing piece is the party's to-hit
term**, not an experience factor.

## 4. The status line, INV

### The status line (TotSF `tpov_0105:32dd`, MC `tpov_0099:283c`)

Drawn after each move, not in game mode 3 (combat), on row 15, cleared from column 0x12 to 0x26, in colour 10 (MC: row
15, from column 0x11). The text, kept to 40 characters:

- **TotSF** (PoD's line, `PodPositionLine`, plus one word): x "," y " " unless global byte 0x19 (x, y = DS:A0C2 /
  A0C3); the facing's name (DS:434A + 3 × DS:A0C4) and " " **unless global byte 0x42**; hours ":" minutes, each two
  digits with a leading 0 (hours = global byte 7, minutes = byte 5 + 10 × byte 6); then in game mode 2 (camp)
  " camping", else when global byte 0x40 ≠ 0 **" in boat"**, else when bit 0 of global byte 0x18 (search on)
  " search".
- **MC**: x "," y " " always (block +0x1FD / +0x1FE, or DS:7369 / 736A when +0x1FD = 0xFF); the facing's name
  (DS:229E + 3 × ((block +0x1FF, doubled when +0xE6 ≠ 0) + DS:736B) and 7) and " "; the time (`[?]`: which cells);
  "*" when DS:4440 ≠ 0 (`[?]`: what it marks); " camping" in game mode 2, else " search" with bit 0 of DS:441C + 0x2CA.
- **DQK** (file 0x312C8, overlay 3, called on redraw at 0x327AD) skips mode 3. It clears columns 26–38 of
  rows 13–15 and draws the following at column 26. The party header at 0x3110B and this panel have no area
  label. The place line in `ShellStatus.Place` uses the area name supplied by `DqkAreaNames`.

  | Row | Source in DQK.EXE |
  |---|---|
  | 13 | 0x3140F: DS:C9F0 and C9F1 as decimal x,y when game byte 0x1A is zero |
  | 14 | 0x31502: camp in mode 2, else search when game byte 0x19 bit 0 is set, else blank |
  | 15 | 0x312EC–0x31407: 12-hour time, midnight and noon both 12, minutes = 10 × game byte 7 + byte 6, hour from byte 8 |

  Mode is DS:AE57 and the game block is at the far pointer DS:B20F. The compass is separate.
  At 0x3145B the first letter of the facing (DS:6158 + 3 × DS:C9F2) selects one of four pictures
  through 0x19980, even when the coordinates are hidden.

### INV

TotSF's adventure menu is "Move Area Cast View Encamp Search Look" and MC's "Move Area View Look Change Save": neither
has INV. Only DQK has it ("Move Area Cast View Encamp Search Look Inv", DS:5088, far pointer DS:3EE2).

**DQK's adventure menu** (overlay 6, DQK file 0x43DC5; project `6000:3b05`, real CS link 0x291E) shows the line through
the menu routine (root 0BDB:1AEF) and switches on the word's index with a jump table (file 0x43E6A): 0 MOVE … 7 INV.
INV (index 7, file 0x43F4F) calls the INV routine, then redraws the screen (root 077E:1AD1) and goes back to the menu.

**INV** (DQK file 0x43CA1; project `6000:39e1`, real `291E:0241`), read whole:

- **The special items are not item records.** They are 40 party-wide flag bytes in the game block (the far buffer
  DS:B20F, which scripts see as VM addresses 0x0001–0x0400, `survey-dqk.md` "VM memory"): **game bytes 0x6F–0x96**,
  one per special item k = 0–39 (byte 0x6F + k). A nonzero byte means the party holds item k; only ECL scripts set
  them (no item record, character or inventory is read). The flag is the whole byte, not a bit. VM address = byte
  offset: the VM reader (file 0x40B57) reads a plain game byte as `es:[DS:B20F + address]` with the address
  unadjusted, the same value its classifier sorts into the 0x0001–0x0400 range.
- The names are a fixed table of 40 far pointers at **DS:78C8** (item k at DS:78C8 + 4k): 30 named quest objects
  (keys, passes, the Oracle pieces as one name per count held, uniforms, …) and 10 unused placeholders ("Item 30" to
  "Item 39").
- It counts the nonzero bytes. None: it prints "Empty!" (DS:7B8F) in the text window (root 077E:153C) and returns.
- Otherwise it builds a list (root 0BDB:0547) of the held items' names in k order (byte 0x6F first), clears the
  screen (root 10B2:0030 and 0BDB:0047), and shows it with the list-page routine (root 0BDB:1F25) under the one-word
  menu "Exit" (DS:4EF8 through DS:3EE6), list box from row 1, column 1, 0x26 × 0x16 (38 × 22) `[?]`: which numbers are
  width and height.
- The shell's page heading and its no-items line are ours (presentation); the list rule is
  `ShellAdventure.SpecialItemList`. No module format carries the flags or the names yet, so no game offers INV.
- **Picks do nothing:** the routine ignores the list routine's result, frees the list (root 0BDB:05FB) and returns. INV
  is a view; using a special item happens only where a script tests its byte.

## 5. DISPLAY and LOAD from camp

### DISPLAY (TotSF `tpov_0074:0ff3`)

The Magic menu (`tpov_0074:11c2`, "Cast Memorize Scribe Display Rest Exit"; REST is left out when global byte 0x2B ≥
100 and byte 0x2A = 1, PoD's camp rule) runs DISPLAY on the whole party, not on one member:

- one list, for each member in party order: a heading line with the member's name; then each of its effects (list
  +0x143, link +5, id at +0) **whose id is in the set CS:0FBF** (61 ids: 1, 2, 4, 5, 6, 8, 9, 10, 12–17, 19, 20,
  21, 23, 24, 25, 28, 29, 32–39, 41, 42, 45, 46, 49, 50, 54–57, 61, 62, 63, 68, 69, 71, 74, 75, 78, 89, 92, 93, 98,
  115, 119, 121, 122, 123, 126, 159, 160), as the effect's name (DS:9E14 + 38 × (id − 1)); no such effect: a no-effects line; then a
  blank line.
- the list is shown as a scrolling list page (no picks); leaving it redraws the screen. So DISPLAY shows the spells and
  conditions on the party, filtered to the named ones; it does not list memorised spells.

### LOAD from camp (DQK only)

DQK's camp line is "View Magic Rest Alt Fix Load Save Exit" (file 0x4757B, menu pointer DS:3F41); TotSF's and MC's
camps have no LOAD. REST and FIX are left out when game byte 0x2C ≥ 100 and byte 0x2B = 1 (the same unsafe-rest rule).
LOAD (file 0x476AE):

- when a party exists (DS:AD67 not nil) and the game is not saved since the last change (DS:AE5B = 0): "Game not saved.
  Load anyway?" (DS:7D7A), No → back to the camp menu;
- else (Yes, saved, or no party): the load (file 0x2033:0004 with 1), the ECL run loop's stop flag DS:B7A7 := 1 and the
  camp ends. Where DS:AE5B is set and cleared was not read `[?]`.

SAVE in the same camp saves, then asks whether to quit to DOS (DS:4776) and quits on Yes.

### REST and FIX on PoR, Curse and SotSB (step 18e, s207)

The three earlier games have the same two area cells, written by the area scripts' camp vectors and cleared by the
script init: PoR's $6DD2 (ticks between interruption rolls) / $6DD3 (the roll's percent), Curse's and SotSB's
$7ED2 / $7ED3 (Curse `tpov_00b6:0cef`, [DS:4FB6] + 0x5A4 / + 0x5A6; SotSB's rest unit `tpov_010c` on the same cells,
`sotsb-town.md`, `sotsb-difficulty.md`). Their rest (PoR 0x24A66, `CampRest.Run`) rolls 1d100 ≤ percent each time the
tick count reaches the safe ticks, so percent ≥ 100 with safe ticks 1 interrupts at the first tick: the 1992 "never
safe" case. Their own camp menus never look at the cells: PoR's 0x196A0 (`tpov_0075:1e6f`) passes the fixed line
DS:0508, Curse's `tpov_009d:242b` the fixed DS:042E ("Save View Magic Rest Alter Fix Exit"), SotSB's `tpov_00e1:30df`
the fixed DS:03D7; each dispatches R and F unconditionally (read s207, retrore decomp). Their Magic menus (PoR 0x18C22
DS:0531, Curse `tpov_009d:14d5`, SotSB `tpov_00e1:1757` DS:0400) pass fixed lines too. So in the originals REST is
always offered and an unsafe area's rest is interrupted at once.

By the s193 rule (1992 features standard) the shell's camp applies `CampRules1992.RestOffered` on each game's own
cells (`CampRest.RestOffered`, wired in `CampScreens.CampRulesOf` and `MagicRulesOf`): REST and FIX leave the camp
line, and REST the Magic line, where the rest is never safe. Test:
`CampScreenTests.Rest_and_fix_leave_the_camp_line_where_the_games_cells_make_rest_never_safe` (por, cotab, sotsb).
