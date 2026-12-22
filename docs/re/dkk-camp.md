# Death Knights of Krynn v1.10: camp, clock, steps and the overland (s231 lane C)

Units `tpov_0057` (camp), `tpov_009a` (clock and rest), `tpov_0054` (steps), `tpov_00e2` (overland move). Read against Champions'
(`cok-camp.md`, `cok-explore.md`) and Pools of Darkness's code; compared with the program under unicorn by
`tools/scripts/dkk_camp_oracle.py` (fixture `dkk/program-v1.10/camp.json`, `DkkCampProgramTests`). Played through the ordinary host on the
shipped party by `DkkExploreTests`.

## 1. Memorize, slots, scribe and the moons

- A member's spells live in the caster part (record + 0xD8, 220 bytes): 74 memorised slots, a slot table of 4 kinds (cleric, druid,
  special, magic-user) by 8 levels. Champions has 58 slots and 5 levels.
- Every spell rule asks for the caster part first. Preparation `0057:0023` and the rest's memorise step `009a:09b9` also want the member in
  play; the scribe step `009a:0aa3` wants the caster part only. Without one the program's slot routines return an unset local, which
  nothing reads (Memorize refuses earlier); ours return 0.
- The moon bonus, the deity's special spells and the sort of the pending slots are Champions' (`CokCampSpells`, `CokMoons`).
- The moon icons are three groups of eight from icon 0x100, at other screen places (`CokMoons.DkkIcons`).
- The word check at the start (`0057:01a6`, `:0337`) is left out by design.
- The level word is area byte 0x1F4 (cell $4CF4), 1 to 5 as in Champions.
- The save count is area byte 0x1F6 (cell $4CF6; Champions $4C3C): + 1 a camp save, past 9 the word check, then 0.
  `PorGame.CampSaveDkkDocument` writes it (missing until s232); the start menu's save does not count.
- The member keys of Order and the vault (`tpov_0092:2bb2`, called by the menu helper `tpov_0041` for every extended key) are Up and Down only:
  another extended key picks nobody (Champions jumps to the first member). Drop asks for no member.
- Order, Drop, Level, Speed, Scribe, Memorize, the save count and the vault's menu run against the program in
  `DkkCampMenuProgramTests` (`tools/scripts/dkk_camp_menu_oracle.py`). Scribe and Memorize run
  with the program's own spell lists (`tpov_00a3:0a4e`), the window alone answered by the test, against our two screens. Left out: a scroll
  spell of a class above 3 (no such spell), and a special spell memorized without a cleric level (9 of 600 cases), where `:0664` answers an
  unset local; ours refuses the spell (`original-bugs.md`).

## 2. The rest loop

`009a:0d51`: a tick is five minutes. The healing count, the preparation timers and the effect timers are Champions'. Interruption: when cell
$7ED2 is not 0 the counter DS:8C58 goes up a tick; at that number it restarts and 1d100 at or below $7ED3 breaks the rest. The scripts'
vector 2 sets both cells. DS:C46F (set by FIX) makes both finishing steps do nothing.

## 3. FIX

`0057:2fd4`: nothing where the no-magic cell $4BE5 is set or when nobody misses hit points. Pools of Darkness's two rounds without its
Restoration (`DkkCampFix`):

1. The okay members' memorised cures go into a pool (`:22db`: Cure Light and Cure Serious 2d8 + 1, Critical 3d8 + 3, Heal 4d8 + 5) and the
   curing spells are counted. The slots' minutes (`:2537`) are rested, their dice (`:23f3`) added, the curing spells cast (`:2a73`), the pool
   handed out in party order (`:2947`).
2. What is still needed is counted (`:2ebc`), the slots' curing spells added with their minutes (`:2779`), rested and cast.

An interrupted rest ends FIX at once. A member of race 2 with status 6 counts as a need for Raise Dead but is never raised.
The faults of the program that are fixed are in `original-bugs.md`, "Death Knights of Krynn (camp FIX)"; `DkkCampFix.AsProgram` keeps them
for the comparison.

## 4. Steps, doors and the overland

- A step costs a minute, ten with Search on. A locked or barred face (2, 3) refuses with no menu: there is no bash, pick or knock
  (`DoorRuleSet.Dkk`). None of the shipped maps has such a face.
- The overland is script 17 (map cell pair $4BC3 / $4BC4, game mode 3): eight ways, twelve hours a step, the square before in
  $4BF0 / $4BF1, as Champions' (`CokOverland`). The script's vector 0 cancels a step off the roads with $7EC9 := 255.
- Encounters on the overland and after an interrupted rest are the scripts' (vectors 1 and 3).
- Starting an area script with its own id in $4BF2 is a loaded game to the script: its vector 4 skips LOADFILES, so a jump into an area
  must load the map itself.
