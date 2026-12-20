# Champions of Krynn v1.2: doors, to-hit, saving throw, thief skills

Lane F, s219. Read from the cok12 Ghidra project and checked under emulation (por_emu.py) with made-up inputs.
Fixtures: `tests/fixtures-private/cok/program-v1.2/explore.json`, `thief.json`; test `CokExploreProgramTests`.

## 1. Doors (tpov_0092)

The class test `:0275`, Bash `:02f3`, Pick `:05b6`, the spell test `:06c6` and Knock `:0720` are Curse's routines
(tpov_0099) on the 409-byte record: the same Bash tables, Pick = 1d100 at most open locks (rec 0xDC) with status
rec 0x188 = 0, then the Pick flag DS:7147 is cleared; Knock clears the memorised slot (rec 0x1E + index, 58 slots)
holding spell 31. The old-class rule (tpov_00f7:0efb) takes human as race 6 (Curse 7): `DoorMember.FromRecord`
checks the layout. Door flags DS:7146..7148, map far pointer DS:6D7C, party x/y/facing DS:6D85..6D87.
Code: `DoorRules` with `DoorRuleSet.Cotab`, `DoorMember` (layout offsets). Oracle: `tools/scripts/cok_explore_oracle.py`.

## 2. To-hit tpov_00db:0ffb and saving throw tpov_00db:113a

Pascal order (who, t) and (who, type, bonus): the last parameter is lowest on the stack.
- To-hit: 1d20 (DS:6B3B); 1 or less misses; 20 counts as 100; the effect dispatcher `:057c` runs class 16 on the
  roll; a negative roll (signed byte) misses; hits when AC rec 0x18D < roll + t (t unsigned byte).
- Save: 1d20 (DS:6B2E); 1 fails, 20 saves. A magic-user (rec 0xFE > 0 signed) with a robe (rec 0x5E != 0) reads
  the moon word at the area block (far pointer DS:4B28) + 0x1F0 + 2·robe (16-bit arithmetic, `(byte)(robe-8)`
  form in Ghidra), which is ECL variable $4CF8 + robe: phase 0 lowers the bonus by 1, phase 2 raises it. Total =
  (byte)(roll + signed rec 0x17C + signed bonus); class 12 effects (type in DS:6B43); saves unless total < rec
  0xD0 + signed type. The emulator confirms +0x1F0 relative to DS:4B28 (docs/re/cok-moons.md writes 0x3F0 + 2·robe,
  apparently from another base; `[?]` reconcile there).
- `:057c` is CoK's own effect dispatcher and is not ported: `CokExploreRolls` takes a trigger delegate and, without
  one, leaves the roll unchanged with a `[?]` diagnostic when the member carries effects.
Code: `CokExploreRolls.ToHit` / `.Save`, wired into the `CokEclRules` seams in `EclVm.Cok.cs`.

## 3. Thief skills tpov_00f7:0b9f

Curse's tpov_00fe:0aea on the CoK layout: skills rec 0xDB..0xE2 (0xDA + k) from the base table DS:3908 (level·8 + k),
the race table DS:3970 (race rec 0x5A ·8 + k) and, for k < 6, Dexterity DS:397B (Dex rec 0x17 ·5 + k). Level = rec
0xFF + rec 0x107 × pair flag `:0efb`. The first readied item (+0x34) with kind +0x3E > 0x80 and kind & 0x7F of 0xB or
2 decides as in Curse. The bonus byte is [bp-2] (Ghidra local_4): uninitialised unless a 0xB item sets it, so it is
the caller's stack residue (the oracle traps `:0efb` to place a chosen residue there).
`[?]` The race rows are Curse's (dwarf, elf, gnome, half-elf, halfling, half-orc, human) while CoK's races 0..6 are
Silvanesti, Qualinesti, half-elf, two dwarf kinds, kender, human: a Silvanesti gets the dwarf row, a kender the
half-orc row. The manuals give no racial thief table, so the program's values are kept. Question for the user.
Code: `CokRaceThiefSkills.Recalc` (no live caller yet). Oracle: `tools/scripts/cok_race_oracle.py`.

## 4. Overland step $4BC3

Not done this lane (budget): `[?]` still open; see docs/plan/lanes/s219-F.md.
