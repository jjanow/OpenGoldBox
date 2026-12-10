# Curse G9 gate: the open `[?]` that change play (s145, in progress)

PLAN step 1 item (c): every `[?]` in the Curse specs and code is sorted as **play** (changes rules, outcomes or what
a key does: settle it or list it as a known gap) or **not play** (display, emulator artifacts, unreachable or
degenerate states, survey notes). Spec markers: 119 lines (`grep -n '\[?\]' docs/re/cotab-*.md docs/re/survey-cotab.md`,
ledger and audit left out); code: about 110 in Curse files.

## Settled s145

- **DESTROY ITEMS' recalculation** (`tpov_003c:32f9`): `tpov_00ed:0c20` on every member after its items. Ported
  (`EclVm.DoDestroyItems`, `CotabVmTests.Destroyitems_recalculates_every_member_after_its_items`).
- **PROTECT's failure path**: copy protection left out, as PoR's code wheel. Not play.
- **Ranger usability bit**: settled in `survey-cotab.md` (intended; no item differs in play).
- **DS:75A1** (start menu J, only with the developer's command-line word, `PartyMenuFlow.Cotab`): read in
  `tpov_00a7:4d07`: training then ignores status, the 1,000 fee, the class hall and the experience (raised to the
  level's threshold). The Client ports the menu side only. Reachable only through the developer word: not play,
  a known gap for a debug mode.
- **Handler ids 0x80–0x93**: every id Curse's table sets is ported (`EffectHandlers.CotabTable`, `.CotabHigh`); the
  `>= 128` fallback diagnostic is unreachable with Curse's table.
- **Turning and the AI target test**: `tpov_008d:1228` is Curse's own port (`TurnUndead.Run` with `ColumnCotab`,
  read s102 / s121); `:1433` is PoR's 0x13B4C with Curse's offsets only (ledger CHANGED-layout), which
  `TurnUndead.NextTarget` reads through the Curse layout. The `MonsterAi.Cotab` marker was stale (s146).
- **The Items screen's branches** (callees of `tpov_00af:1583`, s146): Trade = member pick `:0ec1` (CHANGED-minor,
  W) then `:211c` (SAME); Drop = yes / no `tpov_0104:11e4` (SAME) then unlink and free `tpov_00ed:159c` (W); Halve
  `:21d5` (SAME); Join `:2285` (offsets only); Sell `:27c2` and Id `:2a29` (W). All ported on the Curse record:
  no play gap. Left: `:10a6` (V, NEW, not on the menu line, unread).
- **The step and "left the map" logic** (s147): read and ported already (`cotab-ecl.md` §7 "Forward key",
  "Step", "Doors": `EclVm.ForwardKey`, `AreaLoop.VmStep`); the §7 marker and `CotabTraceReplay`'s were stale.
- **Stale markers** (fixed in the text only when touched): "a module carries none" for the experience rows and the
  class table (carried since s116 / s117, `CotabFight.Kit`); `CotabGameDirectory.NoWrapOffMap` (the set is read:
  `survey-cotab.md` §2, every Curse map wraps).

## Still to sort (next session, in this order)

1. Spell table casting-class numbering (`cotab-program-tables.md` §2), record 0xE6's f, CALL $8000 / $8001 / $6803,
   PROGRAM 8, DIV's remainder, DS:7604–7608's writers, 0x14B bit 3, 0x192.
2. The rest of the list (display and survey notes): mark each not play.
