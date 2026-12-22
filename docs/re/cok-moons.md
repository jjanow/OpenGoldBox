# Champions of Krynn (DOS v1.2): the moons of magic

Read s218 (step 4 G5) from the 1990 Manual, the 1990 Adventurer's Journal and a linear disassembly of the cok12
export (`tpov_NNNN:off` addresses as in `cok-ecl.md`). Anything unread is `[?]`.

## 1. The manuals

- Manual ("VIEW"): the three moons of Krynn are drawn across the top of most game screens; each affects a different
  group of mages. ("Memorize"): the moons may add spells a mage can memorise, and the bonus spells may be of any level.
- Journal, "The Moons of Magic": White Robes draw on Solinari, Red Robes on Lunitari, Black Robes on Nuitari; each moon
  has its own cycle. Rogue mages (no order) get no benefit. The table:

| | Low sanction (new moon) | Waning | Waxing | High sanction (full moon) |
|---|---|---|---|---|
| Saving throws | −1 | normal | normal | +1 |
| Additional spells | 0 | 0 | +1 | +2 |
| Effective level | −1 | even | even | +1 (only a mage of level 6+ with Intelligence 15+) |

## 2. Where the phases are kept

The moons are global script variables in region 0 (words at DS:4B28 far, `cok-ecl.md` section 2), not record bytes:

| Moon (robe) | Phase ($ variable, area offset) | Day counter | Days per phase | Icons (0x114 + base + phase), x |
|---|---|---|---|---|
| Solinari (1 White) | $4CF9, +0x3F2 | $4CFC, +0x3F8 | 9 (counter limit 8) | base 0x0A, x 8 |
| Lunitari (2 Red) | $4CFA, +0x3F4 | $4CFD, +0x3FA | 2 (limit 1) | base 0x06, x 0x13 |
| Nuitari (3 Black) | $4CFB, +0x3F6 | $4CFE, +0x3FC | 7 (limit 6) | base 0x0E, x 0x1E |

The readers index the phase by robe: word at area offset 0x3F0 + 2·robe (`tpov_009a:0ccd`, `tpov_00db:1185`,
`tpov_00e6:2b90`). Area offsets are bytes and ECL addresses count words from $4B00, so this is ECL $4CF8 + robe
(0x3F0 / 2 = 0x1F8).

Phase values, from what the readers do: **0 low sanction (new), 1 waxing, 2 high sanction (full), 3 waning**. The
step runs 0 → 1 → 2 → 3 → 0, so a full cycle is 36 days (Solinari), 8 (Lunitari) and 28 (Nuitari). Dragonlance
lore gives Lunitari 28 and Nuitari 8; the program has them the other way round (no Black Robe joins the party, so only
Lunitari's short cycle shows in play). Kept as the program has it: lore is not a rule source, so this is settled
(s221 B3), not open.

**In the save:** `SAVGAMx.DAT` is one byte (DS:5782) and then the 0x800-byte area (`tpov_009e:1d51` writes,
`:2576` reads), so the phases are the words at **file offsets 0x3F3, 0x3F5, 0x3F7** and the day counters at 0x3F9,
0x3FB, 0x3FD. The shipped SAVGAMA.DAT holds 2, 2, 2 (all full) and counters 0, 0, 0.

**Start:** a new game sets all three phases to 2 (`tpov_0061:0413`, again at `:0980`); the counters start at 0 from
the area's zero fill (`:03e9`).

## 3. The advance

`tpov_00af:0143` makes three calls `001e(var, limit)` (var pushed first, read at [bp+0xA]; the limit byte at [bp+8]):
(0x1FC, 8), (0x1FD, 1), (0x1FE, 6). Inside, the counter is $4B00 + var and the phase $4B00 + var − 3; the icon base
and x are chosen by var (0x1FC: 0x0A, 8; 0x1FD: 0x06, 0x13; 0x1FE: 0x0E, 0x1E). The phase words are the ones the robe
readers take (0x3F0 + 2·robe), so the moon of each row follows from the robe, not from the icons (which icon is drawn
is presentation).

`tpov_00af:0459` normalises the clock (seven words, limits DS:3874 = 10, 10, 6, 24, 30, 12, 256). When the hours word
(index 3, limit 24) carries into the days, it calls `tpov_00af:0143`, which steps each moon once:
`tpov_00af:001e(var, limit)`: if the day counter is below the limit it is incremented; otherwise the phase goes up by
one (3 wraps to 0), the moon's icon is redrawn (`576b:01ab`) and the counter is cleared. So the moons move once per
game day, at midnight. No script writes or reads $4CF9–$4CFE (scan s221 B3, below).

## 4. Where the bonus applies

All three readers skip a character with no magic-user level (rec 0xFE) or no robe (rec 0x5E = 0, a rogue).
- **Saving throws** (`tpov_00db:116d`): phase 0 lowers the save's modifier argument by 1, phase 2 raises it by 1
  (the Journal's −1 / +1).
- **Additional spells** (memorise, `tpov_009a:0cbb`): phase 1 sets DS:7144 = 1, phase 2 sets 2, else 0. For levels
  1–5, memorised spells above the slot count (rec 0x12A + level) are taken from that bonus; if a level goes over
  what is left, the bonus drops to 0: nothing more can be marked, the spells stay. Bonus spells of any level, as the manual says.
- **Effective level** (caster level, `tpov_00e6:2b75`): the magic-user level is lowered by 1 at phase 0 (any level)
  and raised by 1 at phase 2 only when the magic-user level is above 5; the result is then the larger of that and the ranger's
  casting level (ranger level rec 0xFD + f·old ranger level 0x105 − 8). No Intelligence 15 test is in this routine or in any other
  reader of the robe 0x5E (all eight read s228), though the Journal asks for one.
- The moons do not touch the record: no record byte holds a phase (`cok-records.md`).

## 5. s218 result

Phases and day counters found ($4CF9–$4CFE, save offsets 0x3F3–0x3FD), the daily step and the three bonus sites
read. Not ported (rules porting is a later step); labels only. Open then, settled below: the INT 15
test, script writes, the over-bonus case in memorise, the Lunitari / Nuitari cycle lengths.

s221 (lane B):
- The INT 15 test: there is none. `tpov_00e6:29fe` reads no INT 15; its callers take the phase result as it is.
- The over-bonus case in memorise: the memorise box `tpov_009a:0b24` removes nothing when a bonus ends (spells kept
  past the new limit stay; `cok-camp.md` section 3, `CokCampSpells.MoonBonus`).
- The new-game hook is ported: `PorGame.CokStartCells` (tpov_0061:005b / :0843) calls `CokMoons.Start` from
  `CotabNewGame` on CoK (test `CokMoonsShellTests.A_cok_new_game_starts_at_level_3_with_full_moons`).
- Still open after lane B: script writes, the cycle lengths (both settled by B3, below).

s221 (lane B3):
- Script scan: every operand of every instruction in the 22 ECL blocks (`tools/scripts/ecl.py --vm cok`, operands
  decoded as cell addresses): no script reads or writes $4CF9–$4CFE, so the phases and day counters change only in
  the daily step and the new-game hook. Neighbours: $4CF7 is the overland key flag, written by ECL1 block 16 (the
  overland script: `SAVE #1,[$4CF7]` at its init 8020, `SAVE #0` at 80BA, 814B, 8365 and 87B0, the forced travel)
  and read by the command read `tpov_0092:09ec` in game mode 3 (cok-ecl.md section 7.13); $4CF8 is written and
  compared by ECL2 blocks 50 and 64 (their own flag, not a moon cell).
- The cycle lengths: the program's 36 / 8 / 28 days are the rule (lore is not a rule source); nothing open.
