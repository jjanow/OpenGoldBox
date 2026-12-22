# Champions of Krynn (DOS v1.2): the camp's rules

The camp units `tpov_009a` (spells, Alter, Drop, Speed, FIX) and `tpov_00af` (the moons, the clock, rest) as read in
s219 (backlog step 4 G6, lane G). The moons' cells and the manuals are in `cok-moons.md`; Curse's camp is `camp.md`
and `cotab-fix.md`. Oracle: `tools/scripts/cok_camp_oracle.py` (por_emu.py on GAME.OVR), fixture
`tests/fixtures-private/cok/program-v1.2/camp.json`, tests `CokCampProgramTests`.

## 1. The moons' midnight step (`tpov_00af:001e`, `:0143`)

`:0143` calls the nested step `:001e`(var counter, limit) once per moon: Solinari (phase DS:4CF9, counter DS:4CFC,
limit 8), Lunitari (4CFA, 4CFD, 1), Nuitari (4CFB, 4CFE, 6); the cells are words in the area block (far pointer
DS:4B28, offsets 0x3F0 + 2 * robe and 0x3F6 + 2 * moon).
- counter below the limit (unsigned): counter + 1, nothing else.
- otherwise the phase moves (0, 1, 2 then back to 0 after 3), the counter goes to 0 and the moon's icon is redrawn
  through `tpov_01c3:01ab`(0, 0, icon, 0, x): icon = (byte)(phase + base) + 0x114, bases 0x0A / 6 / 0x0E, x 8 / 0x13 /
  0x1E.

So a moon keeps a phase for limit + 1 midnights. Port: `CokMoons.Step`, `CokMoons.Midnight` (oracle: 40 trials).

## 2. The clock carry (`tpov_00af:0459`)

Seven words (minutes 10, tens 10, ... the limits at DS:3874: 10, 10, 6, 24, 30, 12, 256) are carried upward;
carrying out of the hours word (index 3, a midnight) subtracts 24 and calls `:0143`; carrying into the year (index 6)
adds one to every party member's age word (record 0x60) and does not subtract. Port: `CokMoons.Normalise` (on
`GameClock`'s limits; oracle: 40 trials with one member). Its callers (read s228) are the clock `:0549` and the
rest time `:0517` (array DS:7120), where the carry is an original bug, fixed (`CampTime.Validate`).

## 3. Slots left and the moon bonus (`tpov_009a:0700`, `:0b24`, `:1098`)

`:0700`(level, class, var count) (Pascal order: [BP+0Ch] level, [BP+0Ah] class, `LES DI,[BP+6]` the count; RETF 8):
- class 2, a cleric's special spells: when the cleric level (record 0xF9, signed) is above 0, by the deity (record 0x5D): 3 for
  Mishakal (4), 0 for Reorx (6), else 1; less one for every memorised or pending spell 101..107 (any level). The count is not written.
  With no cleric level the start is an unset local (the program answers from stack garbage); the port answers
  null.
- other classes: count := memorised or pending spells (58 bytes from record 0x1E, low 7 bits) whose table class
  (DS:31B3 + 16 * id) and level (DS:31B4 + 16 * id) match; the slot byte record 0x11B + 5 * class + level; the answer
  slot - min(count, slot).
Port: `CokCampSpells.SlotsLeft` (oracle: 25 records x 4 classes x 5 levels, class-2 rows with no cleric level skipped).

`:0b24` (the Memorize table; its body at `:0cbb`) sets DS:7144, the moon bonus: a magic-user (mage level record 0xFE
above 0, signed) with a robe (record 0x5E, 1..3) gets 1 at its moon's phase 1 and 2 at phase 2, else 0; then for
levels 1..5 every magic-user spell above the slot byte (record 0x12A + level) is taken from it, and when the excess
of a level is more than what is left the bonus becomes 0. Its AL says whether the screen has anything to show: the
special spells' row (cleric level above 0, deity not 6), any slot byte of classes 0, 1, 3 at levels 1..5, or a bonus.
Port: `CokCampSpells.MoonBonus`, `HasSlots` (oracle: 150 trials, sparse and dense records).
The box itself: the name is written on row 18 and the class rows start on row 18 too, so the first row's heading (18
columns) covers it; cleric, druid, the special spells' row, magic-user, then the moon bonus, each only when it has
something. No typed words (the catalogue's `Msg.CokSpecialSpells`, `Msg.CokBonusSpells`). Port: `SpellLists.CokSlotBox`.

`:1098` (Memorize's mark): a spell may be marked when `:0700` leaves a slot, or for a magic-user when DS:7144 is not
0; the mark is spell + 0x80 in the first empty byte from record 0x1E, then the list is sorted by `:0fb2` (read
s228: Curse's sort, the 58 slots by their low seven bits ascending, empty ones first). Port: `CokCampSpells.CanMark`, `MarkMemorise`. Nothing is stored when a
bonus spell is learned: the loop calls `:0b24` on each pass, which counts the bonus afresh from the record.

## 4. The camp menus and the shell's MOONS

CoK's camp lines (DS:04EE on): "Save View Magic Rest Alter Fix Exit", the Magic line "Cast Memorize Scribe Display
Rest Exit". There is no moons command: the program draws the three moon icons across the top (section 1) and lets
the phases act on mages. The shell offers the facts as a ruleset command (G6: "ruleset-only commands added to the
shell through the profile"): `MagicRules.Ruleset` (`ShellRulesetCommand`: word, hotkey, action), placed before EXIT
on the Magic line in place of its REST (the camp line has REST too and fills all 40 columns, s227);
`CokMoonsShell.CampCommands` gives MOONS (hotkey O) for the `cok-1.2` rules profile. Its page: each moon with its
robes, phase, midnights to the change (limit - counter + 1) and the phase's effect, then the party's mages and their
moon. The page is ours.
