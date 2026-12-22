# CoK v1.2: effect handlers and spell routines (dispatch tables)

Read s219 (lane K2). Champions of Krynn v1.2's two fight dispatch tables, read off the program after its own
builders ran under emulation (`tools/scripts/cok_oracle_tables.py`, on `tools/scripts/cok_oracle.py`), paired with
Curse v1.3's through `cok-routine-ledger.md`. Core: `EffectHandlers.CokTable.cs` and `FightSpells.CokTable.cs`
(tested by `CokDispatchTests` against the private fixture `cok/program-v1.2/dispatch.json`).

## 1. The tables

- **Effect handlers**: DS:6B94 + 4·id, ids 1..120 (Curse: DS:6FC0 + 4·id, 1..147). Dispatcher `lcall [di+6B94h]` at
  GAME.OVR 0x3418C (in the routine before `tpov_00db:01e9`, Curse's `tpov_00e3:00c7` role). Filled by `tpov_0065:38ea`
  (0x144D2, 112 ids) and the spell-table builder `tpov_00ba:58ed` (0x334F8; the other 8: ids 4, 6, 78, 83, 84, 85, 90, 104,
  CoK's tpov_00ba handlers, Curse's monster specials role). Every id 1..120 is set.
- **Spell routines**: DS:6E3A + 4·id, ids 0..107 (Curse: DS:72BA + 4·id, 0..100). Caller `lcall [di+6E3Ah]` at
  GAME.OVR 0x2F31D (spell id in DS:6B33). Filled by `tpov_00ba:58ed`, which also clears the byte DS:6B3A.
- Each entry is a far pointer to an overlay stub (`CD 3F` then the routine's offset in its unit); the unit is
  `tpov_<stub paragraph>`.
- **RandSeed** (for every CoK oracle): DS:43AE / 43B0 (START.EXE's Random: `mov ax,[43AE]`, `mov bx,[43B0]`,
  `mul` by the code word 8405h; PoR's is DS:4428).

**CoK renumbers its effects.** Ids 1..5 and most below 0x40 keep Curse's routine, but many do not: CoK 6 runs
`tpov_00ba:546e` (Curse's 128 partner), CoK 57 runs Curse's 0x3A partner, 64..65 are Curse's 65..66, 78..81 and 85..88
shuffle, 91..120 are Curse's 93..147 compacted. Core maps the CoK id to the Curse id whose port runs (column "Core
runs"). A Curse handler run under a mapped id names other effects by Curse's numbers inside (FindEffect,
AddEffect, e.g. Engulf's 0x3A / 0x0D): each such reference needs a CoK check when its handler is ported.

**What Core runs** (`CokEffectKind`): *Curse* (ledger reuse / reuse + CoK layout): Curse's port of the partner, the
record offsets through `CreatureLayout.Cok`; *Variant* (variant / small variant): ported in the group files (`EffectHandlers.CokD1` to
`CokS2`, `FightSpells.CokE`), or Curse's port where the oracle found no difference (`EffectHandlers.CokE3.cs`); *Own* (new port / SotSB variant): ported in the group files. No id reaches the
fallback diagnostics any more (`CokDispatchTests`, `CokEffectsAreaProgramTests`). A Curse id whose routine CoK lacks is never reached (every
CoK id goes through the CoK table). Spell ids pass on as the CoK id (the routine reads the spell's own table entry).

**The breaths turn the creature** (s232): `tpov_00ba:4eea` (84), `:50cf` (85), `:5227` (90) and `:546e` (6, 83, 104) take the direction to the
first target (`tpov_00e6:34e9`) and store it as the facing (`tpov_0116:0ad8`, combat record +9), which decides attacks from behind:
`EffectHandlers.KrynnFaceTarget`, compared in `CokEffectsD7Tests`. The thrown fireball `:4dc2` (78) does not, nor do Curse's breaths.
Handler 0x16 (`tpov_0065:0725`) takes one 0x37 off after the poison death, then one 0x0F (`CokEffectRowsProgramTests`, 240 cases).

## 2. Effect handlers (DS:6B94 + 4·id)

| Id | CoK routine | GAME.OVR | Curse partner | Curse ids | Verdict | Core runs | Unit |
|---|---|---|---|---|---|---|---|
| 1 | `tpov_0065:0124` | 0x10D0C | `tpov_0064:0096` | 1 | reuse | Curse handler 0x01 | tpov_0065 |
| 2 | `tpov_0065:0134` | 0x10D1C | `tpov_0064:00a6` | 2 | reuse | Curse handler 0x02 | tpov_0065 |
| 3 | `tpov_0065:016a` | 0x10D52 | `tpov_0064:00dc` | 3 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x03 | tpov_0065 |
| 4 | `tpov_00ba:4ab8` | 0x326C3 | — | — | ported s221 D4 | `EffectHandlers.CokD4.cs` CokBlindOrBolt: three blindings (node +3 at round 0), 1d100 ≤ 75 and 1d100 ≤ 25 breathes on the last adjacent foe ("Breathes!", save 3: 20 damage + 0x21 "is blinded", saved 10), else up to two energy bolts (pick spell 0x3D, 1d8 + 2 each) (CokEffectsD4Tests, oracle cok_effects_d4_oracle.py) | tpov_00ba |
| 5 | `tpov_0065:3881` | 0x14469 | — | — | ported s220 D1 | `EffectHandlers.CokD1.cs` (CokEffectD1Tests) | tpov_0065 |
| 6 | `tpov_00ba:546e` | 0x33079 | `tpov_00c2:5f04` | 128 | ported s226 | `EffectHandlers.CokConeBreath` (program oracle `cok_effects_d7_oracle.py` 546e trials) | tpov_00ba |
| 7 | `tpov_0065:0208` | 0x10DF0 | — | — | ported s220 D1 | `EffectHandlers.CokD1.cs` (CokEffectD1Tests) | tpov_0065 |
| 8 | `tpov_0065:0344` | 0x10F2C | `tpov_0064:0224` | 8, 45 | reuse + CoK layout | Curse handler 0x08 | tpov_0065 |
| 9 | `tpov_0065:0379` | 0x10F61 | `tpov_0064:0259` | 9, 46 | reuse + CoK layout | Curse handler 0x09 | tpov_0065 |
| 10 | `tpov_0065:03ae` | 0x10F96 | `tpov_0064:028e` | 10 | reuse | Curse handler 0x0A | tpov_0065 |
| 11 | `tpov_0065:03cd` | 0x10FB5 | `tpov_0064:02ad` | 11 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x0B | tpov_0065 |
| 12 | `tpov_0065:04b1` | 0x11099 | `tpov_0064:0367` | 12, 38 | reuse | Curse handler 0x0C | tpov_0065 |
| 13 | `tpov_0065:04c2` | 0x110AA | — | — | ported s220 D1 | `EffectHandlers.CokD1.cs` (CokEffectD1Tests) | tpov_0065 |
| 14 | `tpov_0065:05bc` | 0x111A4 | `tpov_0064:03b5` | 14 | reuse | Curse handler 0x0E | tpov_0065 |
| 15 | `tpov_0065:05c3` | 0x111AB | `tpov_0064:03bc` | 15 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x0F | tpov_0065 |
| 16 | `tpov_0065:0625` | 0x1120D | `tpov_0064:0418` | 16 | reuse | Curse handler 0x10 | tpov_0065 |
| 17 | `tpov_0065:062c` | 0x11214 | `tpov_0064:041f` | 17 | small variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x11 | tpov_0065 |
| 18 | `tpov_0065:065d` | 0x11245 | `tpov_0064:25d0` | 124 | reuse + CoK layout | Curse handler 0x7C | tpov_0065 |
| 19 | `tpov_0065:3881` | 0x14469 | — | — | ported s220 D1 | `EffectHandlers.CokD1.cs` (CokEffectD1Tests) | tpov_0065 |
| 20 | `tpov_0065:0681` | 0x11269 | `tpov_0064:0480` | 20 | reuse | Curse handler 0x14 | tpov_0065 |
| 21 | `tpov_0065:06b2` | 0x1129A | `tpov_0064:04b1` | 21 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x15 | tpov_0065 |
| 22 | `tpov_0065:0725` | 0x1130D | `tpov_0064:0517` | 22 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x16 | tpov_0065 |
| 23 | `tpov_0065:07b5` | 0x1139D | `tpov_0064:0583` | 23 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x17 | tpov_0065 |
| 24 | `tpov_0065:3881` | 0x14469 | — | — | ported s220 D1 | `EffectHandlers.CokD1.cs` (CokEffectD1Tests) | tpov_0065 |
| 25 | `tpov_0065:09b3` | 0x1159B | `tpov_0064:06c6` | 25 | reuse | Curse handler 0x19 | tpov_0065 |
| 26 | `tpov_0065:09e8` | 0x115D0 | `tpov_0064:06fb` | 26 | small variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x1A | tpov_0065 |
| 27 | `tpov_0065:00f7` | 0x10CDF | `tpov_0064:0071` | 27, 31, 51, 52, 53 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x1B | tpov_0065 |
| 28 | `tpov_0065:0a2f` | 0x11617 | `tpov_0064:073f` | 28 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x1C | tpov_0065 |
| 29 | `tpov_0065:0ab8` | 0x116A0 | `tpov_0064:07c0` | 29 | reuse | Curse handler 0x1D | tpov_0065 |
| 30 | `tpov_0065:0ae0` | 0x116C8 | `tpov_0064:07e8` | 30 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x1E | tpov_0065 |
| 31 | `tpov_0065:00f7` | 0x10CDF | `tpov_0064:0071` | 27, 31, 51, 52, 53 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x1F | tpov_0065 |
| 32 | `tpov_0065:0bc9` | 0x117B1 | — | — | ported s220 D1 | `EffectHandlers.CokD1.cs` (CokEffectD1Tests) | tpov_0065 |
| 33 | `tpov_0065:0cf0` | 0x118D8 | `tpov_0064:0951` | 33 | small variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x21 | tpov_0065 |
| 34 | `tpov_0065:0d19` | 0x11901 | `tpov_0064:0974` | 34 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x22 | tpov_0065 |
| 35 | `tpov_0065:0d7c` | 0x11964 | `tpov_0064:09d9` | 35 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x23 | tpov_0065 |
| 36 | `tpov_0065:0f3f` | 0x11B27 | `tpov_0064:0b6f` | 36 | reuse | Curse handler 0x24 | tpov_0065 |
| 37 | `tpov_0065:0f50` | 0x11B38 | `tpov_0064:0b80` | 37 | small variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x25 | tpov_0065 |
| 38 | `tpov_0065:04b1` | 0x11099 | `tpov_0064:0367` | 12, 38 | reuse | Curse handler 0x26 | tpov_0065 |
| 39 | `tpov_0065:0f78` | 0x11B60 | `tpov_0064:0ba5` | 39 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x27 | tpov_0065 |
| 40 | `tpov_0065:0ff7` | 0x11BDF | `tpov_0064:0c1d` | 40 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x28 | tpov_0065 |
| 41 | `tpov_0065:1412` | 0x11FFA | `tpov_0064:0fe0` | 41 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x29 | tpov_0065 |
| 42 | `tpov_0065:144c` | 0x12034 | `tpov_0064:101b` | 42 | reuse | Curse handler 0x2A | tpov_0065 |
| 43 | `tpov_0065:1469` | 0x12051 | `tpov_0064:1038` | 43 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x2B | tpov_0065 |
| 44 | `tpov_0065:1504` | 0x120EC | `tpov_0064:10c2` | 44 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x2C | tpov_0065 |
| 45 | `tpov_0065:0344` | 0x10F2C | `tpov_0064:0224` | 8, 45 | reuse + CoK layout | Curse handler 0x2D | tpov_0065 |
| 46 | `tpov_0065:0379` | 0x10F61 | `tpov_0064:0259` | 9, 46 | reuse + CoK layout | Curse handler 0x2E | tpov_0065 |
| 47 | `tpov_0065:15a3` | 0x1218B | `tpov_0064:11a2` | 48 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x30 | tpov_0065 |
| 48 | `tpov_0065:15cd` | 0x121B5 | — | — | ported s220 D1 | `EffectHandlers.CokD1.cs` (CokEffectD1Tests) | tpov_0065 |
| 49 | `tpov_0065:16ef` | 0x122D7 | `tpov_0064:11c9` | 49 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x31 | tpov_0065 |
| 50 | `tpov_0065:173a` | 0x12322 | `tpov_0064:1212` | 50 | reuse | Curse handler 0x32 | tpov_0065 |
| 51 | `tpov_0065:00f7` | 0x10CDF | `tpov_0064:0071` | 27, 31, 51, 52, 53 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x33 | tpov_0065 |
| 52 | `tpov_0065:00f7` | 0x10CDF | `tpov_0064:0071` | 27, 31, 51, 52, 53 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x34 | tpov_0065 |
| 53 | `tpov_0065:00f7` | 0x10CDF | `tpov_0064:0071` | 27, 31, 51, 52, 53 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x35 | tpov_0065 |
| 54 | `tpov_0065:176b` | 0x12353 | `tpov_0064:1243` | 54 | reuse | Curse handler 0x36 | tpov_0065 |
| 55 | `tpov_0065:179c` | 0x12384 | `tpov_0064:1274` | 55 | reuse | Curse handler 0x37 | tpov_0065 |
| 56 | `tpov_0065:17a3` | 0x1238B | `tpov_0064:127b` | 56 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x38 | tpov_0065 |
| 57 | `tpov_0065:17c6` | 0x123AE | `tpov_0064:129a` | 58 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x3A | tpov_0065 |
| 58 | `tpov_0065:17ea` | 0x123D2 | — | — | ported s220 D1 | `EffectHandlers.CokD1.cs` (CokEffectD1Tests) | tpov_0065 |
| 59 | `tpov_0065:1891` | 0x12479 | `tpov_0064:12ba` | 59 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x3B | tpov_0065 |
| 60 | `tpov_0065:18b9` | 0x124A1 | — | — | ported s220 D1 | `EffectHandlers.CokD1.cs` (CokEffectD1Tests) | tpov_0065 |
| 61 | `tpov_0065:1a72` | 0x1265A | `tpov_0064:132b` | 61 | reuse + CoK layout | Curse handler 0x3D | tpov_0065 |
| 62 | `tpov_0065:1acd` | 0x126B5 | `tpov_0064:1386` | 62 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x3E | tpov_0065 |
| 63 | `tpov_0065:1b18` | 0x12700 | `tpov_0064:13ca` | 63 | small variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x3F | tpov_0065 |
| 64 | `tpov_0065:1c21` | 0x12809 | `tpov_0064:1534` | 65 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x41 | tpov_0065 |
| 65 | `tpov_0065:1c34` | 0x1281C | `tpov_0064:1548` | 66 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x42 | tpov_0065 |
| 66 | `tpov_0065:1c54` | 0x1283C | — | — | ported s220 D1 | `EffectHandlers.CokD1.cs` (CokEffectD1Tests) | tpov_0065 |
| 67 | `tpov_0065:1dc5` | 0x129AD | — | — | ported s221 C1 | `EffectHandlers.CokD1.cs` CokLosesWeapon (the striker DS:6096 loses its blow weapon: 1d20 ≥ Dex − 3, no spell DS:6B33, weapon +0x36 = 0, not in the death throes DS:6B96, distance 1; unready `tpov_00a8:1ea7`, copy to the held list DS:609E, +0x147 := nil); oracle `cok_effects_d8_oracle.py`, `CokEffectsD8Tests` | tpov_0065 |
| 68 | `tpov_0065:1f97` | 0x12B7F | — | — | ported s220 D1 | `EffectHandlers.CokD1.cs` (CokEffectD1Tests) | tpov_0065 |
| 69 | `tpov_0065:200b` | 0x12BF3 | `tpov_0064:1671` | 70 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x46 | tpov_0065 |
| 70 | `tpov_0065:2037` | 0x12C1F | — | — | ported s221 D5 | `EffectHandlers.CokD5.cs` CokAcidPool (class 13, HP 0): at HP 0 or out of play a one-cell pool (list DS:7119, terrain 0x1D) on the creature's square, effect 0x50 for 1d6 minutes with the pool's number (the list's last node not counted), the ground kept (a cloud's or a body's kept terrain), "dissolves into acid!" row 10; the body lookup reads a never-written local, fixed (original-bugs.md) (CokEffectsD5Tests) | tpov_0065 |
| 71 | `tpov_0065:23a4` | 0x12F8C | — | — | ported s221 C1 | `EffectHandlers.CokD1.cs` CokReflects (1d10 = 1 with spell byte 6 below 8, or byte 6 above 14: "reflects the spell", aim and target-list entries of the carrier become the caster); the program also sets its caller's var creature to the caster (tpov_0065:24d0): the dispatcher tpov_00db:057c passes its caller's variable on, so the rest of class 6 or 9 and the damage tpov_00db:1db7 or effect add tpov_00db:20f7 land on the caster (s221 S4, EffectHandlers.CokS4.cs); oracle cok_effects_d8_oracle.py, CokEffectsD8Tests.Reflects_23a4_matches_the_program (cell) and Reflected_damage_lands_on_the_caster | tpov_0065 |
| 72 | `tpov_0065:24f4` | 0x130DC | — | — | ported s221 D4 | `EffectHandlers.CokD4.cs` CokTerrify: adjacent foes without 0x5C failing save 4 get 0x6F "is terrified" (tpov_00db:20f7) and panic (CokEffectsD4Tests) | tpov_0065 |
| 73 | `tpov_0065:2665` | 0x1324D | `tpov_0064:16d2` | 73 | ported s221 C1 | `EffectHandlers.CokD1.cs` (DS:6B31 bit 0x20: nullify, "is unaffected" row 10 pause; `CokEffectsC1Tests`) | tpov_0065 |
| 74 | `tpov_0065:26a5` | 0x1328D | `tpov_0064:170e` | 74 | ported s221 C1 | `EffectHandlers.CokD1.cs` CokDispelChance (1d20 = 1: `CALLF [DS:6EDE]`, spell routine 41 Dispel Magic `tpov_00ba:320f`, no arguments; `FightSpells.CokDispelFromEffect`; `CokEffectsC1Tests`). It runs at the level DS:6B33 as it stands and on the last target list; row 26a5's oracle matches (s227) | tpov_0065 |
| 75 | `tpov_0065:26bf` | 0x132A7 | `tpov_0064:171a` | 75 | ported s221 C1 | `EffectHandlers.CokD1.cs` CokDragonBane (other +0x140 bit 0: damage 1d12·3 + 4 + Strength damage `tpov_00e6:14b5`, attack + 2; `CokEffectsC1Tests`) | tpov_0065 |
| 76 | `tpov_0065:272a` | 0x13312 | — | — | ported s221 D6 | `EffectHandlers.CokD6.cs` CokGateIn (effect 0x4C's, trigger class 15): below half its HP the creature gates the waiting creatures (status 9, in list order) into free 0x17 cells around each foe in turn, direction 0..7, then around itself once the foes run out; each comes in at its maximum HP, "gates in" (CS:2721, `tpov_00db:22b7`); then 0x4C is removed. Three original bugs fixed (original-bugs.md "CoK gate-in"); CokEffectsD6Tests | tpov_0065 |
| 77 | `tpov_0065:29d5` | 0x135BD | `tpov_0064:17b3` | 77 | ported s221 D4 | `EffectHandlers.CokD4.cs` CokBerserk: CoK's berserk (auto-combat, NPC byte 0xB3/0xB2, the second of the far list as foe, "goes berserk"); removal also clears auto-combat, unlike Curse 0x4D (CokEffectsD4Tests) | tpov_0065 |
| 78 | `tpov_00ba:4dc2` | 0x329CD | `tpov_00c2:5bee` | 86 | oracle s221 D7 | `EffectHandlers.CokD2.cs` CokThrownFireball: DS:6B39 = 1, pick spell 0x2F (ai 1), "throws a fireball" (CS:4DAF), flight to the first target, Resolve(0x2F, damage 15d6 low byte, element 9), effect 0x4E removed; not Curse's acid spit (`CokBreathTests`); oracle-checked s221 D7 (`CokEffectsD7Tests`, `cok_effects_d7_oracle.py`) | tpov_00ba |
| 79 | `tpov_0065:2b5f` | 0x13747 | — | — | ported s221 D4 | `EffectHandlers.CokD4.cs` CokStench: "emits an evil stench", adjacent foes failing save 4 get 0x76 (attack − 2) "is affected"; the program gives 0x76 to the carrier, fixed (original-bugs.md) (CokEffectsD4Tests) | tpov_0065 |
| 80 | `tpov_0065:2cad` | 0x13895 | `tpov_0064:1ab9` | 91 | ported s221 D5 | `EffectHandlers.CokD5.cs` CokAcidGone (effect 0x50's): the creature's pool numbered node[3] goes: a line saying the acid is gone (`tpov_00e6:1827`), its square 0x1F under a body else the kept ground, every cloud cell redrawn 0x1E and every other pool 0x1D; Curse's 0x5B no longer runs (CokEffectsD5Tests) | tpov_0065 |
| 81 | `tpov_0065:3009` | 0x13BF1 | `tpov_0064:18d9` | 78 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 82 | `tpov_0065:303c` | 0x13C24 | — | — | ported s221 D4 | `EffectHandlers.CokD4.cs` CokFrighten: foes without 0x5C/0x6F/0x77: level 0..3 get 0x6F "is terrified" and panic, others failing save 4 get 0x77 "is afraid" (CokEffectsD4Tests) | tpov_0065 |
| 83 | `tpov_00ba:546e` | 0x33079 | `tpov_00c2:5f04` | 128 | ported s226 | `EffectHandlers.CokConeBreath` (program oracle `cok_effects_d7_oracle.py` 546e trials) | tpov_00ba |
| 84 | `tpov_00ba:4eea` | 0x32AF5 | — | — | oracle s221 D7 | `EffectHandlers.CokD2.cs` CokPoisonBreath: three uses (node +3 set in round 0, DS:714B), pick spell 0x24, cone `FightSpells.CokCone` (tpov_00ba:1903, width 0xFF end area), DS:6B31 = 0x20, "breathes poison" (CS:4EDA), save type 3, damage the breather's max HP byte +0x62, halved on a save (`CokBreathTests`); oracle-checked s221 D7 (`CokEffectsD7Tests`, `cok_effects_d7_oracle.py`); the cone `tpov_00ba:1903` matches the program on 300 made-up maps but its stack residues (aim on the caster's own square; widths 2 / 3 with nothing on the main line) | tpov_00ba |
| 85 | `tpov_00ba:50cf` | 0x32CDA | `tpov_00c2:5a5d` | 88 | oracle s221 D7 | `EffectHandlers.CokD2.cs` CokLightningBreath: three uses, DS:6B31 = 0x24, pick spell 0x33, "Breathes!" (CS:50C5), bolt to the aim with rebound (Curse's bolt helpers); no invisibility removal and no 50% skip, unlike Curse 5a5d (`CokBreathTests`); oracle-checked s221 D7 (`CokEffectsD7Tests`, `cok_effects_d7_oracle.py`) | tpov_00ba |
| 86 | `tpov_0065:31bc` | 0x13DA4 | `tpov_0064:1919` | 79 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 87 | `tpov_0065:31cf` | 0x13DB7 | `tpov_0064:194c` | 80 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 88 | `tpov_0065:31e2` | 0x13DCA | `tpov_0064:155c` | 67 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 89 | `tpov_0065:320f` | 0x13DF7 | `tpov_0064:1a55` | 89 | reuse | Curse handler 0x59 | tpov_0065 |
| 90 | `tpov_00ba:5227` | 0x32E32 | `tpov_00c2:5d24` | 90 | variant, oracle s221 D7 | Curse's `CotabConeBreath` on CoK's layout (element 0x30, spell 0x3D, enemies only, "breathes acid"), called from `EffectHandlers.CokD2.cs` without the variant diagnostic (`CokBreathTests`); oracle-checked s221 D7 (`CokEffectsD7Tests`, `cok_effects_d7_oracle.py`); the side test `tpov_00e6:2666` = `FightSearch.EnemySide` | tpov_00ba |
| 91 | `tpov_0065:3258` | 0x13E40 | `tpov_0064:1d98` | 93 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 92 | `tpov_0065:3881` | 0x14469 | — | — | ported s220 D1 | `EffectHandlers.CokD1.cs` (CokEffectD1Tests) | tpov_0065 |
| 93 | `tpov_0065:325f` | 0x13E47 | `tpov_0064:1db2` | 94 | small variant | ported s220 D2: `EffectHandlers.CokD2.cs` (hand reading, no oracle trial) | tpov_0065 |
| 94 | `tpov_0065:32a8` | 0x13E90 | `tpov_0064:1e42` | 97 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests); Con outside 4..20 fixed (original-bugs.md) | tpov_0065 |
| 95 | `tpov_0065:3328` | 0x13F10 | `tpov_0064:216b` | 107 | reuse + CoK layout | Curse handler 0x6B | tpov_0065 |
| 96 | `tpov_0065:334c` | 0x13F34 | `tpov_0064:218f` | 108 | reuse + CoK layout | Curse handler 0x6C | tpov_0065 |
| 97 | `tpov_0065:3361` | 0x13F49 | `tpov_0064:21a4` | 109 | reuse + CoK layout | Curse handler 0x6D | tpov_0065 |
| 98 | `tpov_0065:336f` | 0x13F57 | `tpov_0064:21b2` | 110 | reuse + CoK layout | Curse handler 0x6E | tpov_0065 |
| 99 | `tpov_0065:3386` | 0x13F6E | `tpov_0064:21c9` | 111 | reuse + CoK layout | Curse handler 0x6F | tpov_0065 |
| 100 | `tpov_0065:33a7` | 0x13F8F | `tpov_0064:2260` | 115 | small variant | ported s220 D2: `EffectHandlers.CokD2.cs` (hand reading, no oracle trial) | tpov_0065 |
| 101 | `tpov_0065:3406` | 0x13FEE | `tpov_0064:22f9` | 117 | small variant | ported s220 D2: `EffectHandlers.CokD2.cs` (hand reading, no oracle trial) | tpov_0065 |
| 102 | `tpov_0065:3449` | 0x14031 | `tpov_0064:233c` | 118 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 103 | `tpov_0065:3450` | 0x14038 | `tpov_0064:2356` | 119 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (hand reading, no oracle trial) | tpov_0065 |
| 104 | `tpov_00ba:546e` | 0x33079 | `tpov_00c2:5f04` | 128 | ported s226 | `EffectHandlers.CokConeBreath` (program oracle `cok_effects_d7_oracle.py` 546e trials) | tpov_00ba |
| 105 | `tpov_0065:349c` | 0x14084 | `tpov_0064:277c` | 134 | small variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 106 | `tpov_0065:34db` | 0x140C3 | `tpov_0064:27cc` | 136 | variant | checked against the program, runs Curse's or CoK's port: Curse handler 0x88 | tpov_0065 |
| 107 | `tpov_0065:34f9` | 0x140E1 | `tpov_0064:27e0` | 137 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (hand reading, no oracle trial) | tpov_0065 |
| 108 | `tpov_0065:3619` | 0x14201 | `tpov_0064:28d0` | 138 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 109 | `tpov_0065:363c` | 0x14224 | — | — | new port | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 110 | `tpov_0065:3643` | 0x1422B | `tpov_0064:28ef` | 141 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests); negative sum fixed (original-bugs.md) | tpov_0065 |
| 111 | `tpov_0065:3692` | 0x1427A | `tpov_0064:2932` | 142 | small variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 112 | `tpov_0065:36e1` | 0x142C9 | `tpov_0064:2975` | 143 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (hand reading, no oracle trial) | tpov_0065 |
| 113 | `tpov_0065:3768` | 0x14350 | `tpov_0064:2ad1` | 5, 19, 24, 92, 127, 140, 146 | reuse | Curse handler 0x05 | tpov_0065 |
| 114 | `tpov_0065:376f` | 0x14357 | `tpov_0064:015f` | 4 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 115 | `tpov_0065:37b0` | 0x14398 | `tpov_0064:044a` | 18 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 116 | `tpov_0065:37e8` | 0x143D0 | — | — | new port | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 117 | `tpov_0065:37fc` | 0x143E4 | — | — | new port | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 118 | `tpov_0065:386a` | 0x14452 | — | — | new port | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 119 | `tpov_0065:3876` | 0x1445E | — | — | new port | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |
| 120 | `tpov_0065:3888` | 0x14470 | `tpov_0064:26d3` | 147 | variant | ported s220 D2: `EffectHandlers.CokD2.cs` (CokEffectsD2Tests) | tpov_0065 |

Curse ids whose routine CoK lacks (ledger GONE; never run on CoK): 6, 7, 13, 32, 47, 57, 60, 64, 68, 69, 71, 72, 76, 81, 82, 83, 84, 85, 87, 95, 96, 98, 100, 101, 102, 103, 104, 105, 112, 113, 114, 116, 120, 121, 122, 123, 125, 126, 129, 130, 131, 132, 133, 135, 139, 144, 145.

**DS cells the CoK handlers share with Core (s221 D, confirmed by xrefs in cok12):** DS:6B31 is the damage flags
(Core `F.DamageFlags`; poison breath sets 0x20, lightning breath 0x24, id 73 tests bit 0x20); DS:6B39 is
`Cells.MultiTarget`; DS:6B33 the spell id (Resolve's argument); DS:6FEA.. the target list (`s.Targets`), DS:710F/7110
the aim (`s.Aim`); DS:714B the round counter (`F.RoundCounter`, written by tpov_0058:0b7e, cleared at fight start by
tpov_005e:1cce); DS:742E the pick's done flag. Dispel Magic (`tpov_00ba:320f`) redraws the view on the aim after each
0x1E square it tests (tpov_0116:096b(8, 3, aim y, aim x)): a display call, exposed as the seam
`FightSpells.CokDispelRedrawSeen` (FightSpells.CokE.cs). The routine's dispeller level is CoK's casting level
tpov_00e6:29fe (`FightSpells.CokCasterLevel`, cleric level at +0xF9); the cloud caster's magic-user level in the cloud
roll goes through the layout-aware `CreatureField.Levels` / `LevelsOld` (CoK +0xFE / +0x106).

**Entering the fight, `tpov_00db:22b7`(creature far, hp, text far), `RETF 0xA` (s226):** used by handlers 13 (goes
mad), 32 (takes a new form) and 76 (gates in). It places the creature with `tpov_0116:10f3`(c, `0bcb`(c) x, `0bf3`(c)
y, 1); refused, nothing is written and nothing is shown. Placed: the message (creature name + text), +0x188 = 0,
+0x189 = 1, +0x197 = hp; in a fight (DS:4B49 = 5) DS:71AD is saved, set to 1 around the icon redraw `0116:12ef`(c, 3,
0) and restored (presentation only). Outside a fight `10f3` always succeeds. `10f3` probes with `tpov_0116:0c9d`,
Curse's probe (`CombatMap.ProbeCotab`: 0x1E and 0x1D set flags and stay out of the terrain test), not PoR's walk:
Core's `CombatMap.TryPlace` uses it when `Cok` (sizes 3/4 next to a cloud were wrongly accepted before). Program
oracle `cok_enterfight_oracle.py` (400 cases, 24 refused, 70 outside a fight), fixture `enterfight.json`,
`CokEnterFightProgramTests`; sizes past the cell table are rule (b), as for Dimension Door.

## 3. Spell routines (DS:6E3A + 4·id)

| Id | CoK routine | GAME.OVR | Curse partner | Curse spell ids | Verdict | Core runs | Unit |
|---|---|---|---|---|---|---|---|
| 0 | `tpov_00ba:127e` | 0x2EE89 | `tpov_00c2:114d` | 0 | small variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:114d` | tpov_00ba |
| 1 | `tpov_00ba:1efb` | 0x2FB06 | `tpov_00c2:1d60` | 1 | reuse + CoK layout | Curse `tpov_00c2:1d60` | tpov_00ba |
| 2 | `tpov_00ba:1f2c` | 0x2FB37 | `tpov_00c2:1d91` | 2 | reuse | Curse `tpov_00c2:1d91` | tpov_00ba |
| 3 | `tpov_00ba:1f57` | 0x2FB62 | `tpov_00c2:1dbc` | 3 | variant | `CokCureLight` (Curse's 1d8 plus a Mishakal 1d8; `CokSpellVariantTests`) | tpov_00ba |
| 4 | `tpov_00ba:1fc2` | 0x2FBCD | `tpov_00c2:1df8` | 4 | reuse | Curse `tpov_00c2:1df8` | tpov_00ba |
| 5 | `tpov_00ba:2004` | 0x2FC0F | `tpov_00c2:1e3a` | 5, 11, 18, 22, 29, 77 | reuse | Curse `tpov_00c2:1e3a` | tpov_00ba |
| 6 | `tpov_00ba:203e` | 0x2FC49 | `tpov_00c2:1e74` | 6, 7, 16, 17, 52, 53, 54, 69 | reuse | Curse `tpov_00c2:1e74` | tpov_00ba |
| 7 | `tpov_00ba:203e` | 0x2FC49 | `tpov_00c2:1e74` | 6, 7, 16, 17, 52, 53, 54, 69 | reuse | Curse `tpov_00c2:1e74` | tpov_00ba |
| 8 | `tpov_00ba:207d` | 0x2FC88 | `tpov_00c2:1eb3` | 8 | reuse | Curse `tpov_00c2:1eb3` | tpov_00ba |
| 9 | `tpov_00ba:20ab` | 0x2FCB6 | `tpov_00c2:1ee1` | 9 | reuse | Curse `tpov_00c2:1ee1` | tpov_00ba |
| 10 | `tpov_00ba:20f8` | 0x2FD03 | `tpov_00c2:1f2e` | 10 | variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:1f2e` | tpov_00ba |
| 11 | `tpov_00ba:2004` | 0x2FC0F | `tpov_00c2:1e3a` | 5, 11, 18, 22, 29, 77 | reuse | Curse `tpov_00c2:1e3a` | tpov_00ba |
| 12 | `tpov_00ba:21d7` | 0x2FDE2 | `tpov_00c2:2005` | 12 | reuse | Curse `tpov_00c2:2005` | tpov_00ba |
| 13 | `tpov_00ba:230c` | 0x2FF17 | `tpov_00c2:213a` | 13 | reuse | Curse `tpov_00c2:213a` | tpov_00ba |
| 14 | `tpov_00ba:23ac` | 0x2FFB7 | `tpov_00c2:21da` | 14 | reuse | Curse `tpov_00c2:21da` | tpov_00ba |
| 15 | `tpov_00ba:23f3` | 0x2FFFE | `tpov_00c2:2221` | 15 | reuse | Curse `tpov_00c2:2221` | tpov_00ba |
| 16 | `tpov_00ba:203e` | 0x2FC49 | `tpov_00c2:1e74` | 6, 7, 16, 17, 52, 53, 54, 69 | reuse | Curse `tpov_00c2:1e74` | tpov_00ba |
| 17 | `tpov_00ba:203e` | 0x2FC49 | `tpov_00c2:1e74` | 6, 7, 16, 17, 52, 53, 54, 69 | reuse | Curse `tpov_00c2:1e74` | tpov_00ba |
| 18 | `tpov_00ba:2004` | 0x2FC0F | `tpov_00c2:1e3a` | 5, 11, 18, 22, 29, 77 | reuse | Curse `tpov_00c2:1e3a` | tpov_00ba |
| 19 | `tpov_00ba:2456` | 0x30061 | `tpov_00c2:2284` | 19 | reuse | Curse `tpov_00c2:2284` | tpov_00ba |
| 20 | `tpov_00ba:2484` | 0x3008F | `tpov_00c2:22b2` | 20 | reuse | Curse `tpov_00c2:22b2` | tpov_00ba |
| 21 | `tpov_00ba:24d8` | 0x300E3 | `tpov_00c2:2306` | 21 | small variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:2306` | tpov_00ba |
| 22 | `tpov_00ba:2004` | 0x2FC0F | `tpov_00c2:1e3a` | 5, 11, 18, 22, 29, 77 | reuse | Curse `tpov_00c2:1e3a` | tpov_00ba |
| 23 | `tpov_00ba:2616` | 0x30221 | `tpov_00c2:2444` | 23, 49, 94 | reuse | Curse `tpov_00c2:2444` | tpov_00ba |
| 24 | `tpov_00ba:2679` | 0x30284 | `tpov_00c2:24a7` | 24 | reuse | Curse `tpov_00c2:24a7` | tpov_00ba |
| 25 | `tpov_00ba:26b2` | 0x302BD | `tpov_00c2:24e0` | 25 | reuse | Curse `tpov_00c2:24e0` | tpov_00ba |
| 26 | `tpov_00ba:26eb` | 0x302F6 | `tpov_00c2:2519` | 26 | variant | `CokSlowPoison` (status 0 and in play 1, no handler 0x4E; `CokSpellVariantTests`) | tpov_00ba |
| 27 | `tpov_00ba:279a` | 0x303A5 | `tpov_00c2:25cd` | 27 | variant | `CokSnakeCharm` (snake flag +0x13F bit 0x10, in play, not charmed (0x33); Curse took type 0x0E; `CokSpellVariantTests`) | tpov_00ba |
| 28 | `tpov_00ba:2877` | 0x30482 | `tpov_00c2:2681` | 28 | variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:2681` | tpov_00ba |
| 29 | `tpov_00ba:2004` | 0x2FC0F | `tpov_00c2:1e3a` | 5, 11, 18, 22, 29, 77 | reuse | Curse `tpov_00c2:1e3a` | tpov_00ba |
| 30 | `tpov_00ba:28c7` | 0x304D2 | `tpov_00c2:26d4` | 30, 50 | reuse | Curse `tpov_00c2:26d4` | tpov_00ba |
| 31 | `tpov_00ba:2900` | 0x3050B | `tpov_00c2:270d` | 31 | reuse | Curse `tpov_00c2:270d` | tpov_00ba |
| 32 | `tpov_00ba:293b` | 0x30546 | `tpov_00c2:2748` | 32 | reuse | Curse `tpov_00c2:2748` | tpov_00ba |
| 33 | `tpov_00ba:2999` | 0x305A4 | `tpov_00c2:27a6` | 33 | reuse | Curse `tpov_00c2:27a6` | tpov_00ba |
| 34 | `tpov_00ba:29de` | 0x305E9 | `tpov_00c2:27eb` | 34 | small variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:27eb` | tpov_00ba |
| 35 | `tpov_00ba:2e4e` | 0x30A59 | `tpov_00c2:2c5b` | 35 | reuse + CoK layout | Curse `tpov_00c2:2c5b` | tpov_00ba |
| 36 | `tpov_00ba:3000` | 0x30C0B | — | — | new port | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 37 | `tpov_00ba:300d` | 0x30C18 | `tpov_00c2:2fc4` | 37 | reuse | Curse `tpov_00c2:2fc4` | tpov_00ba |
| 38 | `tpov_00ba:3053` | 0x30C5E | `tpov_00c2:300a` | 38 | reuse | Curse `tpov_00c2:300a` | tpov_00ba |
| 39 | `tpov_00ba:3107` | 0x30D12 | `tpov_00c2:30dc` | 39 | reuse | Curse `tpov_00c2:30dc` | tpov_00ba |
| 40 | `tpov_00ba:3124` | 0x30D2F | `tpov_00c2:30f9` | 40 | reuse | Curse `tpov_00c2:30f9` | tpov_00ba |
| 41 | `tpov_00ba:320f` | 0x30E1A | `tpov_00c2:31e4` | 41, 46 | variant | Curse `tpov_00c2:31e4` with CoK's cloud part: 0x1E squares only, a redraw after each (`CokDispelRedrawSeen`); hand reading | tpov_00ba |
| 42 | `tpov_00ba:358a` | 0x31195 | `tpov_00c2:359a` | 42 | reuse + CoK layout | Curse `tpov_00c2:359a` | tpov_00ba |
| 43 | `tpov_00ba:35f5` | 0x31200 | `tpov_00c2:3605` | 43, 89 | variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:3605` | tpov_00ba |
| 44 | `tpov_00ba:3705` | 0x31310 | `tpov_00c2:371b` | 44, 100 | reuse | Curse `tpov_00c2:371b` | tpov_00ba |
| 45 | `tpov_00ba:373e` | 0x31349 | `tpov_00c2:3754` | 45 | reuse | Curse `tpov_00c2:3754` | tpov_00ba |
| 46 | `tpov_00ba:320f` | 0x30E1A | `tpov_00c2:31e4` | 41, 46 | variant | Curse `tpov_00c2:31e4` with CoK's cloud part: 0x1E squares only, a redraw after each (`CokDispelRedrawSeen`); hand reading | tpov_00ba |
| 47 | `tpov_00ba:376c` | 0x31377 | `tpov_00c2:3782` | 47, 64 | reuse | Curse `tpov_00c2:3782` | tpov_00ba |
| 48 | `tpov_00ba:3991` | 0x3159C | `tpov_00c2:395c` | 48 | reuse + CoK layout | Curse `tpov_00c2:395c` | tpov_00ba |
| 49 | `tpov_00ba:2616` | 0x30221 | `tpov_00c2:2444` | 23, 49, 94 | reuse | Curse `tpov_00c2:2444` | tpov_00ba |
| 50 | `tpov_00ba:28c7` | 0x304D2 | `tpov_00c2:26d4` | 30, 50 | reuse | Curse `tpov_00c2:26d4` | tpov_00ba |
| 51 | `tpov_00ba:3d04` | 0x3190F | `tpov_00c2:3cd9` | 51 | small variant | `CokBoltSpell` (element 0x0C kept through the bolt hit `:39bb`; `CokSpellVariantTests`) | tpov_00ba |
| 52 | `tpov_00ba:203e` | 0x2FC49 | `tpov_00c2:1e74` | 6, 7, 16, 17, 52, 53, 54, 69 | reuse | Curse `tpov_00c2:1e74` | tpov_00ba |
| 53 | `tpov_00ba:203e` | 0x2FC49 | `tpov_00c2:1e74` | 6, 7, 16, 17, 52, 53, 54, 69 | reuse | Curse `tpov_00c2:1e74` | tpov_00ba |
| 54 | `tpov_00ba:203e` | 0x2FC49 | `tpov_00c2:1e74` | 6, 7, 16, 17, 52, 53, 54, 69 | reuse | Curse `tpov_00c2:1e74` | tpov_00ba |
| 55 | `tpov_00ba:3d5e` | 0x31969 | `tpov_00c2:3d2e` | 55 | reuse | Curse `tpov_00c2:3d2e` | tpov_00ba |
| 56 | `tpov_00ba:3d8c` | 0x31997 | — | — | new port | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 57 | `tpov_00ba:3d9b` | 0x319A6 | `tpov_00c2:3f2c` | 57 | reuse | Curse `tpov_00c2:3f2c` | tpov_00ba |
| 58 | `tpov_00ba:3ddc` | 0x319E7 | `tpov_00c2:3f6d` | 58 | variant | `CokCureSerious` (Curse's 2d8+1 plus a Mishakal 1d8; `CokSpellVariantTests`) | tpov_00ba |
| 59 | `tpov_00ba:3e53` | 0x31A5E | `tpov_00c2:3fb7` | 59 | small variant | `CokStrength21` (effect 0x71 for Curse's 0x92; `CokSpellVariantTests`) | tpov_00ba |
| 60 | `tpov_00ba:3ed8` | 0x31AE3 | `tpov_00c2:403c` | 60 | small variant | `CokBoltSpell` (1d6+20, element 4, 3 squares, no bonus; `CokSpellVariantTests`) | tpov_00ba |
| 61 | `tpov_00ba:3f2c` | 0x31B37 | `tpov_00c2:408b` | 61 | reuse | Curse `tpov_00c2:408b` | tpov_00ba |
| 62 | `tpov_00ba:3f63` | 0x31B6E | `tpov_00c2:40c2` | 62 | reuse | Curse `tpov_00c2:40c2` | tpov_00ba |
| 63 | `tpov_00ba:3fbd` | 0x31BC8 | `tpov_00c2:411c` | 63 | reuse | Curse `tpov_00c2:411c` | tpov_00ba |
| 64 | `tpov_00ba:376c` | 0x31377 | `tpov_00c2:3782` | 47, 64 | reuse | Curse `tpov_00c2:3782` | tpov_00ba |
| 65 | `tpov_00ba:3feb` | 0x31BF6 | `tpov_00c2:414a` | 65 | reuse | Curse `tpov_00c2:414a` | tpov_00ba |
| 66 | `tpov_00ba:4026` | 0x31C31 | `tpov_00c2:4185` | 66 | variant | `CotabDamage` 2d8, a Mishakal caster 3 dice (`CokSpellVariantTests`) | tpov_00ba |
| 67 | `tpov_00ba:4098` | 0x31CA3 | `tpov_00c2:41da` | 67 | reuse + CoK layout | Curse `tpov_00c2:41da` | tpov_00ba |
| 68 | `tpov_00ba:418e` | 0x31D99 | `tpov_00c2:42d0` | 68 | variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:42d0` | tpov_00ba |
| 69 | `tpov_00ba:203e` | 0x2FC49 | `tpov_00c2:1e74` | 6, 7, 16, 17, 52, 53, 54, 69 | reuse | Curse `tpov_00c2:1e74` | tpov_00ba |
| 70 | `tpov_00ba:4214` | 0x31E1F | `tpov_00c2:435a` | 70 | variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:435a` | tpov_00ba |
| 71 | `tpov_00ba:42a7` | 0x31EB2 | `tpov_00c2:4777` | 79 | variant | `CokSpellEmpty` (CoK's body is empty; `CokSpellVariantTests`) | tpov_00ba |
| 72 | `tpov_00ba:42b1` | 0x31EBC | — | — | new port | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 73 | `tpov_00ba:42b6` | 0x31EC1 | — | — | new port | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 74 | `tpov_00ba:42bb` | 0x31EC6 | — | — | new port | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 75 | `tpov_00ba:42c0` | 0x31ECB | — | — | SotSB variant | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 76 | `tpov_00ba:42ca` | 0x31ED5 | — | — | SotSB variant | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 77 | `tpov_00ba:2004` | 0x2FC0F | `tpov_00c2:1e3a` | 5, 11, 18, 22, 29, 77 | reuse | Curse `tpov_00c2:1e3a` | tpov_00ba |
| 78 | `tpov_00ba:42d4` | 0x31EDF | — | — | SotSB variant | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 79 | `tpov_00ba:42de` | 0x31EE9 | — | — | new port | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 80 | `tpov_00ba:42e3` | 0x31EEE | — | — | new port | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 81 | `tpov_00ba:42f3` | 0x31EFE | `tpov_00c2:47dc` | 81 | variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:47dc` | tpov_00ba |
| 82 | `tpov_00ba:4382` | 0x31F8D | `tpov_00c2:486d` | 82 | reuse + CoK layout | Curse `tpov_00c2:486d` | tpov_00ba |
| 83 | `tpov_00ba:4446` | 0x32051 | `tpov_00c2:4931` | 83 | variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:4931` | tpov_00ba |
| 84 | `tpov_00ba:44ed` | 0x320F8 | `tpov_00c2:4ae2` | 84 | small variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:4ae2` | tpov_00ba |
| 85 | `tpov_00ba:464d` | 0x32258 | `tpov_00c2:4c42` | 85 | small variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:4c42` | tpov_00ba |
| 86 | `tpov_00ba:4801` | 0x3240C | `tpov_00c2:4df6` | 86 | variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:4df6` | tpov_00ba |
| 87 | `tpov_00ba:4914` | 0x3251F | `tpov_00c2:4f0b` | 87 | reuse | Curse `tpov_00c2:4f0b` | tpov_00ba |
| 88 | `tpov_00ba:4957` | 0x32562 | `tpov_00c2:4f4e` | 88 | reuse | Curse `tpov_00c2:4f4e` | tpov_00ba |
| 89 | `tpov_00ba:35f5` | 0x31200 | `tpov_00c2:3605` | 43, 89 | variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:3605` | tpov_00ba |
| 90 | `tpov_00ba:3000` | 0x30C0B | — | — | new port | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 91 | `tpov_00ba:4984` | 0x3258F | — | — | new port | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 92 | `tpov_00ba:498e` | 0x32599 | — | — | new port | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 93 | `tpov_00ba:4998` | 0x325A3 | — | — | new port | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 94 | `tpov_00ba:2616` | 0x30221 | `tpov_00c2:2444` | 23, 49, 94 | reuse | Curse `tpov_00c2:2444` | tpov_00ba |
| 95 | `tpov_00ba:49a3` | 0x325AE | `tpov_00c2:569e` | 95 | reuse | Curse `tpov_00c2:569e` | tpov_00ba |
| 96 | `tpov_00ba:49d1` | 0x325DC | `tpov_00c2:56cc` | 96 | reuse | Curse `tpov_00c2:56cc` | tpov_00ba |
| 97 | `tpov_00ba:49ff` | 0x3260A | `tpov_00c2:56fa` | 97 | reuse | Curse `tpov_00c2:56fa` | tpov_00ba |
| 98 | `tpov_00ba:4a2c` | 0x32637 | — | — | new port | `CokSpellEmpty` (an empty routine in CoK: the spell's common cast part only; `CokSpellEmptyRoutineTests`) | tpov_00ba |
| 99 | `tpov_00ba:4a40` | 0x3264B | `tpov_00c2:57f1` | 99 | reuse | Curse `tpov_00c2:57f1` | tpov_00ba |
| 100 | `tpov_00ba:3705` | 0x31310 | `tpov_00c2:371b` | 44, 100 | reuse | Curse `tpov_00c2:371b` | tpov_00ba |
| 101 | `tpov_00ba:203e` | 0x2FC49 | `tpov_00c2:1e74` | 6, 7, 16, 17, 52, 53, 54, 69 | reuse | Curse `tpov_00c2:1e74` | tpov_00ba |
| 102 | `tpov_00ba:26b2` | 0x302BD | `tpov_00c2:24e0` | 25 | reuse | Curse `tpov_00c2:24e0` | tpov_00ba |
| 103 | `tpov_00ba:2004` | 0x2FC0F | `tpov_00c2:1e3a` | 5, 11, 18, 22, 29, 77 | reuse | Curse `tpov_00c2:1e3a` | tpov_00ba |
| 104 | `tpov_00ba:35f5` | 0x31200 | `tpov_00c2:3605` | 43, 89 | variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:3605` | tpov_00ba |
| 105 | `tpov_00ba:1efb` | 0x2FB06 | `tpov_00c2:1d60` | 1 | reuse + CoK layout | Curse `tpov_00c2:1d60` | tpov_00ba |
| 106 | `tpov_00ba:20f8` | 0x2FD03 | `tpov_00c2:1f2e` | 10 | variant | checked against the program, runs Curse's or CoK's port: Curse `tpov_00c2:1f2e` | tpov_00ba |
| 107 | `tpov_00ba:20ab` | 0x2FCB6 | `tpov_00c2:1ee1` | 9 | reuse | Curse `tpov_00c2:1ee1` | tpov_00ba |

Curse spell ids whose routine CoK lacks (GONE): 36, 56, 71, 72, 74, 75, 76, 78, 80, 90, 91, 92, 93, 98.

## 4. Partition for the next lanes

**D1, effect handlers, lower CoK ids** (46 routines, 3221 instructions):

`tpov_0065:016a` (0x10D52, 54, variant id 3); `tpov_00ba:4ab8` (0x326C3, 293, new port id 4); `tpov_0065:3881` (0x14469, 4, new port id 5,19,24,92); `tpov_00ba:546e` (0x33079, 252, variant id 6,83,104); `tpov_0065:0208` (0x10DF0, 114, new port id 7); `tpov_0065:03cd` (0x10FB5, 72, variant id 11); `tpov_0065:04c2` (0x110AA, 99, new port id 13); `tpov_0065:05c3` (0x111AB, 38, variant id 15); `tpov_0065:062c` (0x11214, 15, small variant id 17); `tpov_0065:06b2` (0x1129A, 34, variant id 21); `tpov_0065:0725` (0x1130D, 52, variant id 22); `tpov_0065:07b5` (0x1139D, 163, variant id 23); `tpov_0065:09e8` (0x115D0, 19, small variant id 26); `tpov_0065:00f7` (0x10CDF, 11, variant id 27,31,51,52,53); `tpov_0065:0a2f` (0x11617, 56, variant id 28); `tpov_0065:0ae0` (0x116C8, 66, variant id 30); `tpov_0065:0bc9` (0x117B1, 119, new port id 32); `tpov_0065:0cf0` (0x118D8, 12, small variant id 33); `tpov_0065:0d19` (0x11901, 24, variant id 34); `tpov_0065:0d7c` (0x11964, 182, variant id 35); `tpov_0065:0f50` (0x11B38, 11, small variant id 37); `tpov_0065:0f78` (0x11B60, 39, variant id 39); `tpov_0065:0ff7` (0x11BDF, 293, variant id 40); `tpov_0065:1412` (0x11FFA, 25, variant id 41); `tpov_0065:1469` (0x12051, 66, variant id 43); `tpov_0065:1504` (0x120EC, 64, variant id 44); `tpov_0065:15a3` (0x1218B, 12, variant id 47); `tpov_0065:15cd` (0x121B5, 113, new port id 48); `tpov_0065:16ef` (0x122D7, 30, variant id 49); `tpov_0065:17a3` (0x1238B, 16, variant id 56); `tpov_0065:17c6` (0x123AE, 11, variant id 57); `tpov_0065:17ea` (0x123D2, 71, new port id 58); `tpov_0065:1891` (0x12479, 9, variant id 59); `tpov_0065:18b9` (0x124A1, 176, new port id 60); `tpov_0065:1acd` (0x126B5, 32, variant id 62); `tpov_0065:1b18` (0x12700, 17, small variant id 63); `tpov_0065:1c21` (0x12809, 11, variant id 64); `tpov_0065:1c34` (0x1281C, 11, variant id 65); `tpov_0065:1c54` (0x1283C, 133, new port id 66); `tpov_0065:1dc5` (0x129AD, 155, new port id 67); `tpov_0065:1f97` (0x12B7F, 39, new port id 68); `tpov_0065:200b` (0x12BF3, 13, variant id 69); `tpov_0065:23a4` (0x12F8C, 118, SotSB variant id 71); `tpov_0065:2665` (0x1324D, 29, variant id 73); `tpov_0065:26a5` (0x1328D, 12, variant id 74); `tpov_0065:26bf` (0x132A7, 36, variant id 75).

**D2, effect helpers / timers of tpov_0065, and the higher-id handlers** (43 routines, 3222 instructions):

`tpov_0065:000d` (0x10BF5, 44, small variant); `tpov_0065:0082` (0x10C6A, 8, new port); `tpov_0065:00ba` (0x10CA2, 23, variant); `tpov_0065:1330` (0x11F18, 43, variant); `tpov_0065:1b55` (0x1273D, 77, variant); `tpov_0065:38ea` (0x144D2, 452, variant); `tpov_0065:2037` (0x12C1F, 312, new port id 70); `tpov_0065:24f4` (0x130DC, 131, SotSB variant id 72); `tpov_0065:272a` (0x13312, 230, new port id 76); `tpov_0065:29d5` (0x135BD, 112, variant id 77); `tpov_00ba:4dc2` (0x329CD, 113, variant id 78); `tpov_0065:2b5f` (0x13747, 120, new port id 79); `tpov_0065:2cad` (0x13895, 302, variant id 80); `tpov_0065:3009` (0x13BF1, 14, variant id 81); `tpov_0065:303c` (0x13C24, 150, new port id 82); `tpov_00ba:4eea` (0x32AF5, 173, new port id 84); `tpov_00ba:50cf` (0x32CDA, 128, variant id 85); `tpov_0065:31bc` (0x13DA4, 11, variant id 86); `tpov_0065:31cf` (0x13DB7, 11, variant id 87); `tpov_0065:31e2` (0x13DCA, 19, variant id 88); `tpov_00ba:5227` (0x32E32, 202, variant id 90); `tpov_0065:3258` (0x13E40, 4, variant id 91); `tpov_0065:325f` (0x13E47, 29, small variant id 93); `tpov_0065:32a8` (0x13E90, 51, variant id 94); `tpov_0065:33a7` (0x13F8F, 37, small variant id 100); `tpov_0065:3406` (0x13FEE, 25, small variant id 101); `tpov_0065:3449` (0x14031, 4, variant id 102); `tpov_0065:3450` (0x14038, 25, variant id 103); `tpov_0065:349c` (0x14084, 20, small variant id 105); `tpov_0065:34db` (0x140C3, 11, variant id 106); `tpov_0065:34f9` (0x140E1, 87, variant id 107); `tpov_0065:3619` (0x14201, 16, variant id 108); `tpov_0065:363c` (0x14224, 4, new port id 109); `tpov_0065:3643` (0x1422B, 31, variant id 110); `tpov_0065:3692` (0x1427A, 20, small variant id 111); `tpov_0065:36e1` (0x142C9, 50, variant id 112); `tpov_0065:376f` (0x14357, 22, variant id 114); `tpov_0065:37b0` (0x14398, 19, variant id 115); `tpov_0065:37e8` (0x143D0, 4, new port id 116); `tpov_0065:37fc` (0x143E4, 40, new port id 117); `tpov_0065:386a` (0x14452, 5, new port id 118); `tpov_0065:3876` (0x1445E, 5, new port id 119); `tpov_0065:3888` (0x14470, 38, variant id 120).

**E1, spell routines (DS:6E3A entries)** (37 routines, 2351 instructions):

`tpov_00ba:127e` (0x2EE89, 103, small variant id 0); `tpov_00ba:1f57` (0x2FB62, 41, variant id 3); `tpov_00ba:20f8` (0x2FD03, 84, variant id 10,106); `tpov_00ba:24d8` (0x300E3, 122, small variant id 21); `tpov_00ba:26eb` (0x302F6, 66, variant id 26); `tpov_00ba:279a` (0x303A5, 83, variant id 27); `tpov_00ba:2877` (0x30482, 37, variant id 28); `tpov_00ba:29de` (0x305E9, 431, small variant id 34); `tpov_00ba:3000` (0x30C0B, 4, new port id 36,90); `tpov_00ba:320f` (0x30E1A, 332, variant id 41,46); `tpov_00ba:35f5` (0x31200, 88, variant id 43,89,104); `tpov_00ba:3d04` (0x3190F, 40, small variant id 51); `tpov_00ba:3d8c` (0x31997, 4, new port id 56); `tpov_00ba:3ddc` (0x319E7, 42, variant id 58); `tpov_00ba:3e53` (0x31A5E, 56, small variant id 59); `tpov_00ba:3ed8` (0x31AE3, 38, small variant id 60); `tpov_00ba:4026` (0x31C31, 40, variant id 66); `tpov_00ba:418e` (0x31D99, 50, variant id 68); `tpov_00ba:4214` (0x31E1F, 65, variant id 70); `tpov_00ba:42a7` (0x31EB2, 6, variant id 71); `tpov_00ba:42b1` (0x31EBC, 4, new port id 72); `tpov_00ba:42b6` (0x31EC1, 4, new port id 73); `tpov_00ba:42bb` (0x31EC6, 4, new port id 74); `tpov_00ba:42c0` (0x31ECB, 6, SotSB variant id 75); `tpov_00ba:42ca` (0x31ED5, 6, SotSB variant id 76); `tpov_00ba:42d4` (0x31EDF, 6, SotSB variant id 78); `tpov_00ba:42de` (0x31EE9, 4, new port id 79); `tpov_00ba:42e3` (0x31EEE, 4, new port id 80); `tpov_00ba:42f3` (0x31EFE, 58, variant id 81); `tpov_00ba:4446` (0x32051, 56, variant id 83); `tpov_00ba:44ed` (0x320F8, 115, small variant id 84); `tpov_00ba:464d` (0x32258, 194, small variant id 85); `tpov_00ba:4801` (0x3240C, 134, variant id 86); `tpov_00ba:4984` (0x3258F, 6, new port id 91); `tpov_00ba:498e` (0x32599, 6, new port id 92); `tpov_00ba:4998` (0x325A3, 6, new port id 93); `tpov_00ba:4a2c` (0x32637, 6, new port id 98).

**E2, spell helpers: area, targeting, tpov_00ba routines outside the table** (15 routines, 2053 instructions):

`tpov_00ba:001e` (0x2DC29, 37, new port); `tpov_00ba:0083` (0x2DC8E, 125, variant); `tpov_00ba:0628` (0x2E233, 317, small variant); `tpov_00ba:0981` (0x2E58C, 81, variant); `tpov_00ba:0a6f` (0x2E67A, 60, variant); `tpov_00ba:0ecb` (0x2EAD6, 69, small variant); `tpov_00ba:0f78` (0x2EB83, 103, variant); `tpov_00ba:1415` (0x2F020, 368, small variant); `tpov_00ba:1903` (0x2F50E, 396, variant); `tpov_00ba:1cbd` (0x2F8C8, 142, variant); `tpov_00ba:1e34` (0x2FA3F, 77, variant); `tpov_00ba:3080` (0x30C8B, 49, variant); `tpov_00ba:3865` (0x31470, 118, variant); `tpov_00ba:39bb` (0x315C6, 69, small variant); `tpov_00ba:575d` (0x33368, 42, small variant).
