# s68 lane R: the s64 leftovers

Scope: PLAN "Next", the [release] item "s64 leftovers". Each routine was read with the retrore decompiler
(`~/snap/ghidra/common/por13`) and the evidence is a unicorn run of the program (`tools/scripts/por_emu.py`).

## 1. Wilderness terrain codes no arm of 0xCE75 names

**Evidence.**
- The decompiled 0xCE75 sets its local class byte ([bp−2]) only inside its range arms.
  A code no arm names returns whatever the stack held there.
- `por_terrainclass_oracle.py` runs all 256 codes, with VM $4AB3 = 0 and with 255. Each run is done three times, with
  the local poisoned first. Eleven codes come back as the poison: 0x00, 0x05, 0x86, 0xBB, 0xF7–0xF9, 0xFB and 0xFD–0xFF.
  The s64 note named only 0x86 and 0xFD.
- On the overland table DS:3648, 0x05 is on 5 squares, 0x86 on 6, and 0xBB, 0xF9, 0xFB, 0xFD, 0xFE and 0xFF on one
  square each.
  - None of these codes is on the step's impassable list (0x16EE3).
  - Every one of those squares lies inside a script's 16-column window.
  - The wilderness scripts' vector 1 runs a random encounter on any square that is not a site
    (`geo-format.md`). So a fight can start on the 0x05 and 0x86 squares at least. The single-code squares may be
    sites (0xF9 is on special location 3); they were not checked one by one.
- What the program reads there was traced under emulation of the fight start 0xE402. A write hook on the stack
  recorded the last writer of the local's byte before each call. The test was repeated with three poison bytes, three
  start SPs (0xFFF0, 0xE000, 0xD3A2) and two seeds:
  - The river builder 0xD1AF's two calls read a byte nothing wrote during the fight start, so it is the
    stack from before. That is whatever earlier code left there in the real game.
  - The tree builder 0xD2E4's calls read a byte the river builder pushed (the high byte of AX), and it changes with
    the dice (0x13 or 0xA1).
  - The feature builder 0xD46F's first calls read a byte that the dice routine pushed, and it moves with the stack
    address (0xAA, 0xBA or 0x5C). Its calls inside the loop read a byte pushed by its own argument set-up.

**Decision.** This is not a rule of the game. The class depends on the DOS stack address and on earlier dice, and
the three builders read different values on the same square. It is an original stale value, fixed as **class 0**:
the zero an initialised local would give, and what Core already did. Row in `original-bugs.md`. Question 1 below asks
whether the user prefers the class of a neighbouring range.

**Code.** No behaviour change (`ArenaBuilder.TerrainClass`, comment). Spec: `combat-map.md` "Wilderness builder".

**Tests.** `TerrainClassProgramTests`, from the private fixture `program-v1.3/terrain_class.json`. Every named code
equals the program's class with and without Yarash; every unnamed code gives 0; the unnamed set is the eleven codes.

## 2. 0xB3B2 with no target

**Evidence.**
- 0xB3B2 passes the remembered target's far pointer (combat record +0x0A / +0x0C) by value to 0x14E38.
- 0x14E38 gets both cells from the slot search 0x31399 (through the x / y readers), which only compares the pointer
  with DS:65B9 + 4k. Nothing is read through the pointer, so the interrupt table is never touched.
- With nil, the target cell is the first slot 1..DS:5F2A whose pointer is nil, else slot 0's entry (DS:5F27 / 5F28).
- `por_niltarget_oracle.py` gives 300 cases. The interrupt table held 0x00 and then 0xA5, with a read hook on
  0000–03FF: no read below 0400h, and the same direction both times.
- Reachability:
  - 0xB3B2's only callers are in 0xB6FC. One is the flee loop, which uses the facing branch. The other runs only after
    0x15FDF returned "found", and 0x15FDF sets +0x0A whenever it returns found.
  - The key check 0xBB81 does not touch +0x0A.
  - So the case is not reached in play.
- One more fact from the decompiled code: the cone test 0x300CD refuses every direction for a cell off the arena, so the
  direction loop would never end there. This stays `[?]`: such a target cell does not occur.

**Decision.** Port it faithfully. This is not an original bug, since it is unreachable and nothing is read.

**Code.**
- `MonsterAi.MoveStep`: with no target, the direction is `CombatMap.DirectionToward(c, null)`.
- `CombatMap.Slot`, `Position` and `DirectionToward` accept a nil creature and look it up like any other.
- Spec: `combat-ai.md` "One step", where the `[?]` is gone.

**Tests.** `NilTargetProgramTests` (300 cases, from `program-v1.3/nil_target.json`). `AiTurnProgramTests` and the
combat map tests pass.

## 3. The entry's vector-4 switch

**Evidence.**
- In the game loop's first pass 0x403E, DS:49F3 := 4, or 3 for blocks 25–27 with $49E6 = 0.
- Then the block is loaded (when DS:49F8 = 0), the init runs, then vector 4 ($49EB), then the command read.
- The NEWECL flag is tested only after the command's vector: the 'E' loop at 0x40FF, or the switch at the loop's
  end (0x41A1 → 0x3EFA).

**Decision.** Match the program. The same applies to `RunNewGameEntry`, which is a real program path (0x403E with
DS:49F8 = 0).

**Code.**
- `PorGame.Enter` (the `--area` jump) sets DS:49F3 as 0x405D does and no longer follows the switch at once.
- `PorGame.RunNewGameEntry` no longer follows it either.
- The pending switch is followed by `AreaLoop.Execute` after the first command's vector 0, as on a Load.

**Tests.** `EntrySwitchTests`: ECL5 block 7 entered with $4AE0 = 1.
- Its vector 4 issues a NEWECL. After the entry, block 0 is loaded and the switch is pending.
- After the first Forward, the switch has been followed.
- The tests of `PorModuleTests` (every script entered), `SaveWriteTests` and `PartyMenuTests` pass.

## 4. 0xE600's wall-set words

**Evidence.**
- `startup.json` holds the start-up's DS:6AB2–6ABD: slot 1 has set 0 and slot word 1; slots 2 and 3 hold 0xFFFF and
  0xFFFF.
- The save loop (0x1FE70) copies $4AF9 + k from DS:6AAE + 4k and $4AFC + k from DS:6AB0 + 4k.

**Decision.** They match the engine: both `new WallSetCache()` and `UnstartedSave`'s array.

**Code.** `UnstartedSave` now writes the cache through `WallSetCache.WriteTo`, so the engine has one source.

**Tests.** `StartupProgramTests` compares each slot's two words with `WallSetCache`. `SaveWriteTests` passes.

## 5. LOADPIECES 255

**Evidence.** Handler 0x19BA, decompiled:
- In the normal branch, a 255 writes only that slot's two cache words (0xFFFF). The loader is not called, so the
  slot's wall bytes and tiles stay.
- In the two-flag branch ($49E7 and $49E8 both set), o1 and o3 go to the loader 0x2F6FF unchecked.
  - For 255, the loader's block read finds no WALLDEF block 255 (none exists on any disk).
  - It then prints the load error, waits for a key and quits.

**Reachability.**
- The shipped LOADPIECES with a 255 are in ECL7 blocks 22 and 23 (operands 1/3/255) and ECL8 block 13 (17/18/255).
  All three empty slot 3.
- Their maps (GEO7 22 and 23, GEO8 13) use wall types up to 10 only, so the slot-3 bytes the engine used to clear are
  never drawn there.
- The flags are set only in Valjevo Castle and in the graveyard, whose LOADPIECES name no 255.

**Decision.**
- Model the kept bytes.
- The fatal path is an original bug, fixed: a 255 in the two-flag branch is the normal branch's empty slot. Row in
  `original-bugs.md`.

**Code.**
- `PorViewArt.LoadWallSet(…, null)` now only marks the cache empty. It no longer runs `Walls.Clear` or the tile
  clear.
- `EclVm.DoLoadPieces`: the `[?]` diagnostic is gone and the comment states the fix.
- Spec: `ecl-format.md` LOADPIECES.

**Tests.** `ViewDataTests.An_emptied_wall_slot_keeps_its_walls_and_tiles`. `EclVmSpecTests` and
`PictureLoadProgramTests` pass.

## 6. Pictures wholly off the buffer

**Evidence.** Every caller of START 0x53B1 and 0x6C72 was read.
- Constant positions:
  - the PIC frames (unit 0x82);
  - the fills of unit 0x3D5;
  - the icon editor's preview (0x3171:0x34DF, with constant 2, 1 from 0x382D).
- Computed positions:
  - The missile flight START 0x25C9 keeps each step within view cells 0–18. Outside that range it re-centres by
    three squares; it re-centres on the target before the last draw.
  - The breath / gaze draw START 0x2B8B re-centres when the creature is not in view.
  - The icon draws in unit 0x3E0 (0x0E11, 0x0127, 0x02D5, 0x0AF8) draw only cells that 0x0000, 0x06E9 or 0x071A
    report in view.
  - The overland marker 0x3CA:0000 uses window cells clamped to 0–4.

**Decision.** No original content draws a picture wholly off the buffer, so nothing changes. The engine's clip stays.

## 7. Magic's dispatch

**Evidence.** 0x18C22 (decompiled) dispatches on the menu key when the key is not extended: C → 0x17CD2, M → 0x1813B,
S → 0x1838C, D → 0x187ED, R → 0x17FAB.

**Code.** `CampScreens.Magic` reports each entry it runs (`CampContext.MagicEntry`, test only). The test now compares
these reports with the program's trapped entries, where it used to compare the key it gave itself.

**Tests.** `CampMenuProgramTests.Magic_0x18C22_and_Alter_0x1948A_run_the_program_s_entries_for_each_key`: 300 Magic
cases, the same entries with the same member current.

## 8. The Amiga's own Display

Not done in this lane (no time left). The m68k harness pattern is in `por_amiga_sound_oracle.py`.

## Oracles and ledger entries

- **`tools/scripts/por_terrainclass_oracle.py`** → `program-v1.3/terrain_class.json`. Root O:CE75 (no calls inside);
  no traps; a code hook at the entry poisons the local's byte. Direct credit: 0xCE75 (every code, both Yarash states).
- **`tools/scripts/por_niltarget_oracle.py`** → `program-v1.3/nil_target.json`. Root O:14E38; untrapped inside: the
  slot search 0x31399, the x / y readers and the cone test 0x300CD; no traps; a read hook on 0000–03FF. Direct
  credit: 0x14E38 with a nil target (0xB3B2's no-target branch by citation: it is the only use).
- **`CampMenuProgramTests`** (fixture unchanged, `por_campmenu_oracle.py`): 0x18C22's dispatch is now credited by
  the entry the Client runs, not by the request it raises.
- `StartupProgramTests` (fixture unchanged): 0xE600's wall-set words now compared.
- Run by hand, not kept: the fight start 0xE402 under `por_aiturn_oracle.py`'s set-up with a stack write hook, three
  poisons, three start SPs and two seeds (item 1's evidence).

Note for `--area`: an overland script (25–27) entered this way now starts with DS:49F3 = 3, as 0x405D sets it (it had
the memory default 4); the overland command routine sets 3 itself on its first pass (START 0x3701).

## Questions for the user

1. **Unlisted terrain codes (item 1).**
   - Today a wilderness fight on one of these squares gets class 0: open ground, a 1 % tree density and the base
     feature bands.
   - The alternative is to give each code the class of the range around it: 0x86 sits between 0x7E–0x85 (forest with
     a river chance) and 0x87–0x89 (forest).
   - The program has no defined answer: what it does depends on memory layout. Keep 0, or use the neighbours?
