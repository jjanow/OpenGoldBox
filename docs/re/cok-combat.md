# Champions of Krynn v1.2: the fight (units tpov_0047, tpov_0058, tpov_005b, tpov_005e)

Read from the cok12 Ghidra project against Curse v1.3 (cotab13) in s219 (lane B). Curse's port is the base: a
routine that differs only in table bases or data-segment addresses runs through the Curse code with the CoK kit
(`FightKit.Cok`, `CreatureLayout.Cok`). Record offsets below are CoK's (combat record pointer +0x183, next +0x17F,
status +0x188, in play +0x189; Curse: +0x18D for the combat record).

## 1. The fight's loop (tpov_0058:0172)

Curse's partner is tpov_0057:0100. CoK differs in three ways, all ported in `Fight.Cok.cs`:

- **Before the first round** every creature runs trigger 0x18 (`Fight.CokTriggerFightBegun`).
- **Turn order once a round** (tpov_0058:02a0, new against Curse): the same rule as SotSB's
  `FightRules.TurnOrderSotsb` (search limit 0x41, 0x48 slots), not Curse's per-turn pick. Each slot until the first
  empty one: the turn (tpov_0058:040b, Curse's :0281 unchanged), then the death throes (section 2).
- **End of round** tpov_0058:0b6d is Curse's tpov_0057:09b3 unchanged.
  Its first call is the clock tpov_00af:0549(1, 1): one minute, cell index 1 of the seven words from $4BC6, so the
  word $4BC7 (area block DS:4B28 + 0x18E) counts the fight's rounds (three after the caravan fight). No instruction
  names +0x18E through DS:4B28 (s221 F2 sweep of GAME.OVR and START.EXE: one read, tpov_00e6 near :2dfc, the time
  text); the cells are written by index in :0549 / :0459. Ported: `Fight.EndOfRound` (Fight.cs) `MinutePassed` ->
  `FightKit.WireClock` -> `CampTime.AdvanceOutsideCamp` -> `GameClock.Advance` (CoK moons);
  `CokFightLoopTests.Each_round_adds_a_minute_to_4BC7`.

`Fight.Round` branches to `RoundCok` and `Fight.Run` to `StartRoundsCok` when `Cok` is set (seam in `Fight.cs`).

## 2. Death throes (tpov_00db:2375)

Called after every turn. The list at DS:6B41 (count DS:6B95, at most 0x14 creatures, cleared at the fight start
tpov_005e:1c58 and after the run, 0x50 bytes from DS:6B45) holds the creatures whose death throes are due. For each:

1. The explosion message (Pascal string at CS:236B) through tpov_00e6:1883(1, 10, text, creature).
2. tpov_0111:08d8(x, y, range 1, cone 0xFF, icon size) lists the creatures around it (Curse tpov_011c:08d8,
   `CombatMap.Search`). Every listed creature but the first (the dying one) whose status is not 10 takes 1d6 through
   tpov_00db:1db7(c, damage, 0, 0) (Curse tpov_00e3:1fba, `EffectHandlers.NonWeaponDamage`).
3. The dying creature: in play (+0x189) 0, status (+0x188) 6, off the map (tpov_0116:0e08).

The list is filled by effect handler tpov_0065:1f97 (reached only through the effect table): if in play is 0, status
10 and the creature joins the list (no entry past 0x14); then it removes effect 0x44. Ported as
`Fight.QueueCokDeathThroes` / `Fight.RunCokDeathThroes`; the handler itself is bound (`EffectHandlers.CokD1.cs`,
effect 68). This is the Bozak's explosion of the Dragonlance rules; which monsters carry effect 0x44 is in the
monster data, not read here.

## 3. Morale (tpov_005b:1316)

Curse's tpov_005a:137f except the removal at its start: tpov_00db:14a2 is an empty routine in CoK (as tpov_0145:144b
is in SotSB), so no effect goes at the start. On fleeing it still removes 0x4A and 0x4B (tpov_00db:01e9). The
threshold is [DS:4B2C]+0x58C, the hostile side's HP percent DS:7197, the morale byte DS:6B3E. Ported in
`MonsterAi.CheckMorale` (`!f.Cok`).

## 4. The fight's start (tpov_005e:1c58)

Curse's tpov_005d:1c3b with more set-up. Its first store DS:4B59 = 0 is the typing flag (read by the text printer
root:563e; Curse DS:4FE2), and it has no clamp of the morale threshold to 100: `EncounterHost.StartFight` treats
CoK as a later game. Per creature: combat record +0x11 = 0, effect triggers 8 and 0x16 (tpov_00db:057c); then
tpov_0124:093e(0, in play, status, creature) for each. The rest (DS:7198, 6B96, 714B.. cleared, DS:714C = 0xF,
DS:4B49 = 5, DS:8858 = 0) sets the round limit 15 and clears the last fight's cells. Class 0x16 runs no effect, so
the order of the two triggers cannot matter; class 8 runs effects 0x52, 0x59 and 0x38 (read s228).

## 5. Rows that differ only in constants

Normalised against Curse (names and record offsets mapped), these differ only in table bases or data addresses and
run through the Curse code with the CoK kit: tpov_005b:02b7, :03b9, :04b2, :1200, :14ca; tpov_005e:00d3, :0388,
:0991, :0b0b, :0fc8, :10d9. tpov_005b:0613 was done by lane K.

## 6. Turn undead's gate (tpov_005b:024b)

CoK's "can turn" test: combat record +0x11 below DS:8859 (LOADMON's undead count; Curse tests `== 0`), and the
cleric level +0xF9 above 0 or +0xD7 below 0x101; tpov_0088:14a2 takes an extra out parameter. Ported
(`MonsterAi.TryTurnUndeadCok`); s220 filled its seams with the CoK search and turn (`FightKit.CokTurn.cs`). The
gate passes 14a2 an uninitialised stack byte as the row limit (original bug, `original-bugs.md`); we pass 13.

## 7. The fight menu and the kender's yell (tpov_0058, tpov_00db:0023)

Read in s220 (lane F) against SotSB tpov_0089 and Curse tpov_0057.

- **Turn** tpov_0058:040b is SotSB's tpov_0089:089e: `Fight.RoundCok` runs `TurnsSotsb(order, RunCokDeathThroes)`,
  the death throes after each turn (section 2).
- **Menu** tpov_0058:08d5 (Curse :0788): Curse's entries plus **Yell** for a kender (race 5) while nobody has yelled
  this fight (DS:71A7 = 0): `Fight.CokYellOffered` (Fight.CokMenu.cs), `FightCommand.Yell` (appended to the enum).
  Delay ('D', tpov_0058:121c) as SotSB. The move loop tpov_0058:0d9c is SotSB's (`MoveCotab`, `Sotsb || Fight.Cok`);
  :0cad is the undo of a move (SotSB tpov_0089:10a0). :1117, :14cf, :1604 are Curse's with the CoK layout, :1653 empty.
- **Yell** tpov_00db:0023 (`Fight.CokYell`): DS:71A7 = the yeller; every creature on the other side that is not
  helpless and has Intelligence above 3 saves (type 4); a failed save gets effect 0x5B (hook `CokYelled`). DS:71A7 is
  cleared at the fight start (tpov_005e:1c58). The actions end after the yell. The effect 0x5B handler is
  `EffectHandlers.CokD2.cs`. Oracle (s221 F2): `tools/scripts/cok_yell_oracle.py` runs :0023 with tpov_00e6:0cdb and :2447 for
  real (`CokYellTests`, the target pick `Fight.CokYellTargets`).
- **Menu keys** tpov_0058:0573 (read s221 lane F2; Curse :03ec): rec+0x189 = 0 ends the actions (tpov_00e6:2964);
  combat record byte 0 non-zero runs tpov_00ba:1415 and ends. Else the loop: DS:6E0F = 1, the menu :08d5, then on the
  extended flag DS:6E10. Plain: M Move :0d9c(0x20); V View (tpov_00a8:0d74, tpov_0088:0e80, not done: tpov_00e6:300f);
  A Aim tpov_0088:3b80(..., 1, 0, 1, 0xFF); U Use (DS:6E0F = 2, tpov_00a8:17f9, 0088:0e80, 00e6:300f); C Cast
  tpov_0088:28bd; T Turn tpov_0088:12b7, Y Yell tpov_00db:0023, each then ends the actions; D the Done menu :121c;
  space: every creature with +0xE7 (npc) below 0x80 gets +0x18B (auto) = 0. Extended: 0x32 Alt-M toggles DS:7198
  (texts CS:054E / CS:0557 through tpov_00e6:1827); 0x10 Alt-Q **and 0x1E Alt-A**: DS:72CE--, combat record +3 = 0x14,
  :1604 on every creature, tpov_00fd:0c7b, delay 200, done; 0x2D Alt-X: tpov_0088:41e2 false prints CS:0561, true
  tpov_0116:12ef(0, 3) and done. Not done: tpov_0116:12ef(1, 2), DS:71AC = 1, tpov_00e6:0af6, loop.
  **Differences from Curse**: no cursor-key steps at the menu (Curse's :03ec steps through Move with the key), no
  Alt-R (0x13), Alt-A is Alt-Q. C#: `FightMenu.CokMenuKey` (Fight.CokMenu.cs, `CokMenuKeyTests`); the Client's
  CombatScreen takes no step keys at a CoK menu and answers Alt-A as Alt-Q. Whether :08d5's menu routine maps the
  digits to cursor keys as Curse's does is not read (moot at the menu: no extended key but 0x10/0x1E/0x2D/0x32
  does anything).

## 8. After combat (tpov_0047)

Curse's tpov_0045:17a2 shape (`AfterCombat.RunCotab` with `IsCok`), SotSB's award and removal, CoK's own share,
ended-effect list and held-item hand-back (`AfterCombat.Cok.cs`). Oracle: `tools/scripts/cok_after_oracle.py`
(`--share`, `--award`; System GetMem / FreeMem START 0000:a69f / :a6b4 trapped), tests `CokAfterCombatTests`.

- **Step** tpov_0047:1968: first the hand-back :185f, then as Curse; at the end $4CF5 is cleared and DS:4B59 = 1
  (the typing flag: root:55f2 types while it is set).
- **Results** :0574: the ended effects are the list at DS:038F (entries 1..0x0B): 03 0B 15 17 1B 23 28 33 34 35 1F
  (`CokEndedEffects`).
- **Share** :0037 (Curse :0037): only a creature that is not a party member (combat record +0x13 = 1) adds its coins,
  the seven words at +0xEB, to the pool (DS:6B0C); the pool is worth pool 0 / 100 + pool 1 / 20 + pool 2 / 10 +
  pool 3 + pool 4 x 2 + pool 5 x 250 + pool 6 x 2200 (`PoolExperienceCok`). A duel (DS:883E): 100 x the current
  creature's highest level. Divisor ($7F3E - DS:883F) unsigned; 0 halts the original (run-time error 200), we give
  share 0 as Curse. 600 oracle cases match (share, pool, DS:43C4, treasure count).
- **Award** :0379 is SotSB's tpov_0072:032b (`AwardSotsb`): 800 oracle cases match.
- **Removal** :1493 is SotSB's tpov_0072:12b1. NPC share :1618 as Curse.
- **Summary** :0b23 (read and run under emulation s221, `AfterCombat.CokSummary`, `cok_after_oracle.py --summary`):
  Curse's tpov_0045:0abc lines and state (row 3: fled / lost, $7EC7 = 0x80 / won the duel / the party won when a
  hostile was found or a duel ran, else found treasure; fled frees the treasure list and zeroes the pool, share 0)
  with SotSB's $4CF5 (globals +0x3EA) on top: while it is set, the found-treasure line gives way to the bank's two
  lines on rows 5 and 7 (a withdrawal, a small bank fee) and the experience lines (row 5: the share each character, or the duelist,
  receives; row 7) are left out. Then the press-enter menu.
- **Hand-back** :185f (new): every item held away (DS:609E, `EncounterState.CokHeldItems`) goes back to its owner
  with bytes +0x2A..+0x2D cleared through tpov_004a:034c: the carry check tpov_00a8:32b0 (`CokCanCarry` seam), and an
  item that does not fit is lost after the shop's "OverLoaded" line (tpov_004a CS:0341, shown through
  tpov_00e6:007a; read s221). The temporary copy :185f makes is freed either way. DS:609E is filled by effect 67
  (tpov_0065:1dc5, `EffectHandlers.CokD1.cs`).

### The fight's colours (s232)

Champions does not swap EGA colours 0 and 8 in a fight: `0116:00f2` and `:00f7` are bare returns where Curse's `0121:00f2` and
`:0130` swap them. Its icons take SotSB's rule on EGA (DS:4B76): the load `011f:01d0` and the party build `009e:0817` recolour
DS:1E26 (the identity) to DS:1E36 (the identity but 8 -> 0). Port: `CombatArt.KeepsEgaPalette`, `CokColours`. Read, not
compared with a running fight.

## 9. Not read yet

Logic variants left: AI tpov_005b:004b, :0743, :095a, :0d49, :1608; placement tpov_005e:1379, :17f7. Normalised diff sizes are in `docs/plan/lanes/s219-B.md`.
