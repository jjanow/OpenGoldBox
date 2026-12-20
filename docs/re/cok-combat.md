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
`Fight.QueueCokDeathThroes` / `Fight.RunCokDeathThroes`; the handler itself belongs to the effects unit and is not
bound yet [?]. This is the Bozak's explosion of the Dragonlance rules; which monsters carry effect 0x44 is in the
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
DS:4B49 = 5, DS:8858 = 0) is not read further [?].

## 5. Rows that differ only in constants

Normalised against Curse (names and record offsets mapped), these differ only in table bases or data addresses and
run through the Curse code with the CoK kit: tpov_005b:02b7, :03b9, :04b2, :1200, :14ca; tpov_005e:00d3, :0388,
:0991, :0b0b, :0fc8, :10d9. tpov_005b:0613 was done by lane K.

## 6. Turn undead's gate (tpov_005b:024b) [?]

CoK's "can turn" test: combat record +0x11 below DS:8859 (LOADMON's undead count; Curse tests `== 0`), and the
cleric level +0xF9 above 0 or +0xD7 below 0x101; tpov_0088:14a2 takes an extra out parameter. Not ported: it goes
with the CoK turn-undead table.

## 7. Not read yet

Logic variants left: AI tpov_005b:004b, :0743, :095a, :0d49, :1608; placement tpov_005e:1379, :17f7; menu
tpov_0058:0573, :08d5, :0d9c, :121c and the new :0cad (SotSB partner tpov_0089:10a0); after combat tpov_0047:0037,
:0379, :1493, :1968 and the new :185f. Normalised diff sizes are in `docs/plan/lanes/s219-B.md`.
