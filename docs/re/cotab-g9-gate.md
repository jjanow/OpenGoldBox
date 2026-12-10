# Curse G9 gate: the open unknowns that change play (s145–s148, sorted)

PLAN step 1 item (c): every unknown marker in the Curse specs and code is sorted as **play** (changes rules, outcomes or what
a key does: settle it or list it as a known gap) or **not play** (display, emulator artifacts, unreachable or
degenerate states, survey notes). Spec markers at the start: 119 lines (`grep -n '\[?\]' docs/re/cotab-*.md docs/re/survey-cotab.md`, ledger and
audit left out); code: about 120 in Curse files.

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
  no play gap. `:10a6` (V): read s148, below.
- **The step and "left the map" logic** (s147): read and ported already (`cotab-ecl.md` §7 "Forward key",
  "Step", "Doors": `EclVm.ForwardKey`, `AreaLoop.VmStep`); the §7 marker and `CotabTraceReplay`'s were stale.
- **Stale markers** (fixed in the text only when touched): "a module carries none" for the experience rows and the
  class table (carried since s116 / s117, `CotabFight.Kit`); `CotabGameDirectory.NoWrapOffMap` (the set is read:
  `survey-cotab.md` §2, every Curse map wraps).

- **s148, the rest of the first list**: the spell table's casting classes are 0 cleric, 1 druid, 2 magic-user,
  3 item power (already read and ported, `FightSpells.CotabCasterLevel`); record 0xE6's f is "the second class has
  passed the first" in every reader; CALL $8000 / $8001 (`tpov_004c:1b9a`) is PoR's routine on Curse's record, no
  Curse script calls it, and both games now name the copy from the program's string (PoR GAME.OVR 0x8F3D, Curse
  0x9C6D, text key `Duel.CopyName`: a PoR display gap fixed); CALL $6803 read s124 / s127; PROGRAM 0 read s120 / s122,
  PROGRAM 8 read (`cotab-ecl.md` §6); PoR's DIV keeps the quotient only (`ecl-format.md`); DS:7604–7608: no direct writer found and no shipped
  script reads them; 0x14B's four bits all ported; 0x192 bit 0 read through view 0xE4 (ported).

- **s148, the second pass** (each read or run, the marker fixed in the text):
  - Items screen V → `tpov_00af:10a6`: a developer page (the item's raw fields, then a key), unreachable: V is no
    hotkey of the line, and the list routine `tpov_0104:0e9f` loops on every extended key but Home / End / PgUp /
    PgDn (DOSBox-X s148: Shift-F3 and Ins on the Items page changed nothing, End moved the row). Not ported.
  - The wilderness arena's kind 255: no fight meets it (scripts 80 / 81 jump back to the vector at a 255 location,
    which sets $4CA1 := $4C9B, 0–13, before any COMBAT).
  - The removal's `tpov_012a:0156`: frees the slot's two combat icon pictures (memory only).
  - The roster delete's third caller `tpov_00a7:25da`: the start menu's Drop (already read).
  - The carry test `tpov_00ed:1440`: SAME as PoR's START 0x1F4B (ledger).
  - The loot menu's Detect: `CampCast` runs Curse's cast.
  - The camp Cast that "showed nothing": the program's own 0.4 s no-spells line (s116).
  - `mov es:[di+0300]` at OVR 0x180AB: map plane 3, not the fight start's table.
  - The camp slot menu's argument: the menu routine's picture-animation flag (display).
  - "A module carries none" (the class table, the experience rows, the thief skills, the mage slot rows): carried since
    s116 / s117; the Client takes Curse's program from the game folder anyway (`Program.cs`, `--cotab` defaulted).
  - "Still PoR's under the Curse menu": each branch matched (Aim s124 / s125, the item screens s146, the cast with
    `cotab-spells.md`, the step s104); "Not ported": the AI's and the terrain's callees are confirmed under emulation
    (`cotab-fight.md` "The monster AI", s102–s117). `MonsterAi.Cotab`'s marker was stale.
  - The spell routines: `cotab-spells.md` §8 (the routine table, lines ~99–263) has no marker row; every id runs a
    matched routine. The seven "CHANGED-logic" rows (marker closed s151) of §10 (handlers 0x12, 0x1A, 0x30, 0x45, 0x54, 0x8B, 0x91) are
    the survey's label only: each runs Curse's port (Core column), matched under `cotab_handler_oracle.py`.

## Not play (the rest, sorted s148)

Every other marker left in the Curse specs and code is one of these; none changes rules, outcomes or what a key does
in a shipped game:

- **Display and timing**: the Amiga art notes (`cotab-amiga-art.md`), palette choices, the frame lines not drawn by the
  routines read (`CotabFrame`), the Items menu's first lit word, the camp memorize line over the book page, the
  fireworks' drawing and colours (`CotabEndGame`, `CotabFireworksSurface`), the redraw flags DS:8B88 / 8B7A, the
  sky list's place, the overland marker's leftover, the heal names' fallback words, the loading time against a
  program delay (machine time, rule (b)), the rest's calibrated loop.
- **Unreachable or degenerate states** (each reported as a diagnostic where the engine meets it): nil records and
  missing other creatures (handlers reading 0000:xxxx), spell or item ids past 100, a class with no casting class,
  no class level (divide by zero), Constitution values outside 3..19, a block shorter than a record (heap bytes), a
  cone aimed at the caster's own square, a body entry whose pointer is not tested, reads outside the arena, a
  missing combat map / spell table / fight in a headless run, effect-handler recursion, the map buffer before any
  GEO read, PROTECT's wrong answer (copy protection left out), the J and Alt-X developer words (`DS:75A1`, debug).
- **Stack residue**: Entangle's unset level (an original bug, fixed), the cone's stack direction, Strength 21's unset
  effect code, an unset menu local (`FightSpells.CotabLow`), the breaths' stack depth.
- **Survey and naming notes**: talonius' field names (status 2, the NPC CPIC byte), the script tables not decoded
  (they run as script data in the VM), area names, the v1.0–v1.2 tables' places, SotSB's column of the VM table,
  the handler bodies beyond their first call (each handler is ported and matched on its own), the `8X8D` name
  builder (the files load), the text-pairing counts, the demo's fight seeds (the demo only), the Hillsfar flag's
  script use (run through view 0xE4), the experience bytes the file does not carry (levels 0, 1 and past 13, never
  read in play).
- **Survey notes** (`survey-cotab.md`): computed operands not followed, the per-disk picture loads and the program's
  fixed-id pictures (the loads are the program's: a block the disk lacks is a load failure in both, and shipped play
  meets none: the disk 1 SETUPMON pictures are outdoors, where `CotabPictures` draws no close-up), the PoR-pattern
  readers (`PorProgramData` and co.) that find nothing in Curse (Curse's tables come from `CotabProgram` / the
  module's rules: spell slots, temple list, combat tables are carried, `cotab-program-tables.md`).
- **Not compared yet, matched by oracle or ported whole** (a comparison would only confirm): Scribe with a scroll, a
  magic-user's Memorize, the training learn list against DOSBox-X, the hall's Ready item handler on Xvfb.

**Known gaps handed to G6** (not markers of a read routine, so not G9's): the Core readers in PoR's shapes that get no
Curse data (PoR's experience table, the level-stats tables; `cotab-program-tables.md` "Left out") and "the parts not
yet ported from Curse's program stay PoR's" (`FightKit`, `PorGame`): which PoR ports still run on Curse and differ is
the routine ledger's status column (PLAN Next items 1–2, `cotab-port-audit.md`'s 144 routines). **Graded s149**: the
ledger's Curse St column covers both, row by row. The level-stats reader `tpov_00fe:000f` and the record
recalculations run Curse's ports (`CotabPorImport`, `CotabProgram.LevelTables`), training `tpov_00a7:4d07` /
`:4ae0` is `CotabTraining` and Restoration reads Curse's experience rows (`CotabExperienceRows`); the fight's callees
outside its units are each graded. What is left is the ledger's P list (`cotab-routine-ledger.md` "Curse status").

**Result (s148): no marker that changes play is left in the Curse specs.** The G9 gate itself is checked; v2.0.0 still
waits for G6 (Curse declared Playable, PLAN Next items 1–2) and the user's yes (decisions s87, s144).
