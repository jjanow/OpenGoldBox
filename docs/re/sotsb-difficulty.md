# Secret of the Silver Blades: the difficulty level

What SotSB's camp Alter > Level menu sets and everything that reads it, read from the DOS v1.3 program (WizardWorks
Collectors Edition vol. 1; the same files as v1.30, `survey-sotsb.md`). Written for the DIFFICULTY option
(`../qol-plan.md` lane G), which ports it onto Pool of Radiance.

Addresses: "OVR 0x…" is a GAME.OVR file offset; `tpov_NNNN:xxxx` is the overlay unit and offset in the Ghidra project
`~/snap/ghidra/common/sotsb13` (README there; `bin/sotsbaddr` converts). DS = paragraph 0x0DE2.

## 1. The level

- **One word, the globals area word 500**: byte +1000 of the area at DS:67C6, which the ECL VM shows as **$4CF4**
  (`survey-sotsb.md` 3.3: $4B00 + 500). Values 0–4 = NOVICE, SQUIRE, VETERAN, ADEPT, CHAMPION.
- **Set to 2 (VETERAN)** by the start-up (`tpov_00a1:0027`, the store at OVR 0x10628) and by the new-game reset
  (`tpov_00a1:07c2`, store at OVR 0x10A58), each right after the globals area is cleared.
- **Saved with the game**: the globals area is the save's bytes 1–2048 (`survey-sotsb.md` 6), so the level is the
  save's word at byte 1001. The shipped save A holds 2. A Load restores it with the rest of the area.
- **The menu** (`tpov_00e1:1db0`, OVR 0x1BE15): a horizontal menu of the five words (DS:0452), with the current
  level preselected (DS:8A61 = level + 1). A pick stores 0–4 by the word's first letter; Escape (or any other answer)
  keeps the old level. The level is changed only here and by the two resets above (every store of +1000 in GAME.OVR
  and START.EXE was searched: these three).

### The Alter entry and the Level menu on screen

Read from the two routines and the menu routine they call (`tpov_016b:03c9`, the bottom-line menu, row 24):

- **Alter** (`tpov_00e1:2054`, its only caller the camp menu at `tpov_00e1:32ad`): the line at DS:0429 has six
  words, Order, Drop, Speed, Icon, **Level**, Exit, so Level is the last word before Exit (SotSB has no Pics). The
  prompt is an empty string (CS:2035): no "Alter:" before the words. Hotkey L (the answer 0x4C) calls the Level
  routine. The loop saves the menu's lit-word cell (DS:8A61) after each answer and puts it back after the entry has
  run, so Alter comes back with the word just used lit; it runs until Exit or Escape. An extended key goes to the
  party selection (`tpov_0100:39ae`), as in PoR's Alter.
- **Level** (`tpov_00e1:1db0`): sets the cell to level + 1, then the same menu routine with the five words, an empty
  prompt (CS:1DAF), the same colours as Alter (words 10, the lit one and hotkeys 15, prompt colour 13 unused) and the
  animate flag 1. There is **no Exit word**. Answers: N, S, V, A, C (a hotkey, or Enter on the lit word) store 0–4;
  Escape answers 0 and Space answers 0x20, both store the old level again; Left / Right (and keypad 4 / 6) move the
  lit word with wrap-around; any other extended key goes to the party selection and keeps the level. The word goes
  back to globals +1000 as a word.
- **After a change** nothing is drawn: no message, no sound; the next Alter menu is drawn with Level lit.

**In PoR (the DIFFICULTY option, `../qol-plan.md` lane G).** PoR's Alter line has Pics as well, so with the
option on the line is PoR's with Level put before Exit: seven words, 37 columns. PoR's "Alter:" prompt then no longer
fits the 40-column row, so it is left out, which is SotSB's own layout (no prompt). Level opens SotSB's menu as
above (the Client's menu: the first letter, Enter / pad A on the lit word, a click; Escape / pad B keep the level;
Home / End and the other extended keys pick a member and keep the level, as SotSB's party selection there), then
Alter again with Level lit. With the option at ORIGINAL there is no Level word and Alter is PoR's. A Load of a
save with no level (no `difficulty` section, or a word the Client does not know) keeps the current setting (decided
s77): PoR saves have no level at all, so this is the Client's rule, not SotSB's (SotSB's load always restores the
word with the rest of the globals). SotSB's Space answer (leaves the menu keeping the level) has no own key in the Client (Space is not bound to the
menu there); Escape / pad B do the same: input only (G9 s160).

## 2. What the program does with it: LOADMON scales monster HP

The only read in the program is in **LOADMON** (ECL opcode 0x0B, `tpov_0050:040e`, OVR 0x1019). After the monster
loader (OVR 0x947F) has read the record from `MON1CHA` and before the record is appended to the combat list and
copied for the rest of the group:

```
if record[0x1A8] == 1 and level < 5:          // hostile (the enemy side; PoR 0x10E)
    record[0x1B5] = low byte of (record[0x1B5] * (level + 2) / 4)   // current HP (PoR 0x11B)
    record[0x70]  = low byte of (record[0x70]  * (level + 2) / 4)   // maximum HP (PoR 0x32)
    if record[0x1B5] == 0 or record[0x70] == 0:
        record[0x1B5] = 1; record[0x70] = 1
```

(`tpov_0050:046f`–`:050b`: byte × word in a 16-bit MUL, unsigned DIV by 4, AL stored. A first `level < 0` test is
always false: the word is compared unsigned.)

- Factors: NOVICE ½, SQUIRE ¾, VETERAN ×1, ADEPT 5/4, CHAMPION 6/4 (integer division, rounding down).
- **Only hostile = 1** is scaled. 0 (party side) and any other value are not. A level of 5 or more does nothing.
- The 0 → 1 floor sets **both** bytes, so a monster loaded with 0 current HP comes out with 1 maximum HP at any level
  (VETERAN included). Shipped monsters all load with current = maximum > 0.
- Copies: LOADMON copies the scaled record for the rest of the group (operand 2), so all members carry it.
- **Wrap** (an original bug, `original-bugs.md`): above 255 only the low byte is kept. ADEPT wraps from 205 HP,
  CHAMPION from 171 (171 → 0 → 1). The largest hostile maximum in SotSB's `MON1CHA` is 135 (CHAMPION: 202), so it
  never shows in SotSB.
- **Not scaled**: ADDNPC's record (the same monster loader, no level code), anything a script does to HP later,
  the party.
- **Experience is not changed.** The after-combat award (`tpov_0072:0000`, OVR 0x6A78, called from `tpov_0072:0518`)
  adds, per hostile creature, word rec 0x14E + rec 0x150 × rec **0x131** (PoR's 0xB8 + 0xBA × 0xB1,
  `character-format.md` "XP award"). Byte 0x131 comes from the monster file and is never written in GAME.OVR, so the
  level leaves it alone.
- Saving throws, THAC0, damage, AC, monster counts and treasure are not touched by the level (no other read).

Confirmed under emulation: `tools/scripts/sotsb_difficulty_oracle.py` runs LOADMON itself (por_emu, unicorn) with the
monster loader, the operand fetches, the icon load and GetMem trapped, on random 439-byte records, at levels 0–6 and
0xFFFF, hostile 0 / 1 / 2, every HP 0–255 (current = maximum) and 64 random pairs, a group of three for every 16th
case. Result (private fixture `tests/fixtures-private/sotsb/program-v1.30/difficulty.json`): only bytes 0x70 and 0x1B5
ever change, exactly as above, copies equal the first. `DifficultyTests` checks the port against it. Not run in
DOSBox-X: the routine has no input of its own besides the level and the record, and the oracle runs the program's
own code for it.

## 3. What the scripts do with it

SotSB's ECL scripts read $4CF4 too. These are SotSB content, not the program:

- **Rest interruption.** The third entry vector of those area scripts (the one the camp runs on entry) sets PoR's rest
  pair in SotSB's place ($7ED2 / $7ED3 = PoR's $6DD2 / $6DD3, `camp.md`): ticks between rolls = **120 − 12 × level**
  (120, 108, 96, 84, 72) and percent per roll = **20 + 5 × level** (20 … 40). 20 blocks: ECL1 32–34, ECL2 49–51 and
  64–66, ECL3 80–82 and 96–99. (SUB a, b, d stores b − a; `EclVm`.)
- **Fleeing a wandering monster group** (ECL2 49–51): fleeing fails when Random(100) is
  below **20 × level** (0 % at NOVICE … 80 % at CHAMPION); a failed flee starts the fight.

PoR's scripts never read a level (PoR has none) and set their own rest pair; these two are not part of the program
and are not ported (`../qol-plan.md` lane G, choices).

## 4. PoR mapping

| SotSB | PoR | |
|---|---|---|
| LOADMON OVR 0x1019 | LOADMON 0x1196 (`ecl-format.md`) | same opcode, same place (after the loader, before the copies) |
| rec 0x1A8 hostile (view $7D0C via 0x1A8 / 0x1A9) | rec 0x10E (view $6C0C via 0x10E / 0x10F) | same meaning (`ecl-format.md` $6C0C) |
| rec 0x70 maximum HP (view k 0x76) | rec 0x32 | shipped SotSB characters: 0x70 = 0x1B5 = their HP |
| rec 0x1B5 current HP (view k 0x119) | rec 0x11B | |
| rec 0x131 XP HP | rec 0xB1 | unchanged by the level in both |

Every hostile PoR monster (171 of 172 records over the eight disks) has 1–110 HP, so CHAMPION gives at most 165 and
the wrap never comes up (`DifficultyTests.Every_PoR_monster_scales_without_reaching_the_wrap`).
