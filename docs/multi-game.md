# Multi-game engine: how later games join the PoR engine

Status: **design note** (s83, 2026-11-29). Nothing here is built yet. It fixes one plan for how Curse of the Azure Bonds,
and the games after it, get into an engine whose data and rule code were written for Pool of Radiance. That way each
phase 5 lane follows the same plan instead of inventing its own seam. Inputs:
- `docs/re/survey-cotab.md` §8 (what the PoR importer assumes that Curse breaks);
- `docs/re/cotab-routine-ledger.md` (each Curse routine against PoR's);
- `docs/re/cotab-ecl.md` (Curse's VM profile);
- the late-engine surveys `docs/re/survey-{sotsb,pod,dqk,frua}.md`.

## Where the engine is PoR-shaped today

- **Data:** `GoldBox.Data/Por/*` and `Module/Por/*` (about 9,000 lines) read PoR's DOS folder and its module. The rest
  of the engine reaches them through `IPorContent` (26 files) and `PorProgramData` (22 files). The importer accepts any
  folder with `ECL1..8.DAX`, so it would take a Curse folder for PoR.
- **Core:** rule code reads and writes the creature record as raw bytes at PoR's offsets (`EclParty`: PoR 285 bytes,
  SotSB 439 by `EclProfile.RecordSize`, Curse 422). The VM is already profile-driven (`ecl-por-1.3`, `ecl-sotsb-1.3`,
  `ecl-cotab-1.3`). The rules profile (`por-1.3`) only names tables.
- **Client:** screens call Core and draw from `IPorContent`. PoR-only files (`BACPAC`, `SQRPACI`, `ICON`, `FINAL5`) and
  PoR's overland tile map are assumed present.

## The plan

1. **One game profile per game.** A `GameProfile` names everything that differs between programs:
   - id and detection rule (files plus the program's hash);
   - VM profile, rules profile and creature record layout;
   - disk count and disk cell;
   - save codec, the program-table locator and the art files the game has;
   - a start-up rule (Curse: script 1 on disk 2).

   The module's manifest already carries `vm` and `rules`. It gains `game` (`por`, `cotab`, …), and older PoR modules
   without it read as `por`.
2. **Game-neutral content interface.** `IPorContent` becomes `IGameContent`. Its lookups are already keyed by disk and
   id; art is keyed by file name plus id (Curse repeats ids across disks with different art). Each game's directory
   and module class implements it. PoR keeps its classes, renamed only where the name now lies. `PorProgramData`
   splits into a neutral `ProgramData` (the shapes Core reads) and one locator per game that finds those tables in
   its own START/GAME.OVR.
3. **Record layouts as data.** Core stops using raw PoR offsets: every field access goes through a layout table per
   game (field → offset and width), built from `docs/re/character-format.md` and `cotab-character-format.md`. This
   covers the routine ledger's 142 CHANGED-layout routines (same code, moved fields) without forking them. The
   canonical character file (`GoldBox.Characters`) already converts between layouts and stays the bridge for
   transfers.
4. **Routines follow the ledger.** Each Core routine stays a faithful port of one program routine. The ledger's
   grades decide its treatment:
   - **SAME:** shared code, its comment citing both programs' addresses.
   - **CHANGED-layout:** shared code over the layout table.
   - **CHANGED-minor:** shared code with a profile switch at the changed point, citing both programs.
   - **CHANGED-logic:** a separate Curse method beside PoR's (a `*.Cotab.cs` partial), chosen by the profile, so
     each method still reads as one program's routine.
   - **NEW:** Curse-only code. Where the faithful port of a NEW routine already exists as a PoR QoL option (camp FIX,
     the PoR/Hillsfar import), it moves to the shared code that both use.
5. **Original bugs and QoL** stay per game. Each game's fixes are logged in `docs/re/original-bugs.md` under the game's
   name. QoL options apply only where the game lacks the feature (Curse has FIX itself, so the camp FIX option is
   moot there).
6. **Client:** screens get the game profile and show only what the game has (no icon editor without `ICON`; Curse's
   overland draws BIGPIC 121 instead of PoR's tile map). Art choice stays per asset (PLAN 4.3); Curse's default waits
   for its DOS vs Amiga comparison.

## Build order for Curse

1. `GameProfile` and detection; the importer refuses a folder it can't name and gains `goldbox-import cotab`.
2. `IGameContent`, the renames, and the Curse directory class over the existing DAX access. Scripts, maps and areas go
   through the `ecl-cotab-1.3` profile with disk cell $7F12, including the map-less scripts.
3. Record layout tables (PoR first, so every PoR test proves the refactor changes nothing), then Curse's 422-byte
   layout for monsters and party.
4. Curse module import (records, art, the shipped save) and the headless VM running Curse areas against DOSBox-X
   golden traces (trace hook as `por_dosbox_game.py`, private).
5. The routine ledger worked through by area. The VM and explore come first, then combat, spells, camp, shops,
   menus, files and the end game. Each area's routines are ported whole and confirmed under emulation or in DOSBox-X,
   as PoR's were (method s47).
6. The Client on Curse, then the Amiga comparison and overlay, then the Curse release.

Each step keeps every PoR test green, with `GOLDBOX_POR_DIR` and `GOLDBOX_POR_AMIGA_DIR` set. A PoR difference that a
refactor brings in is a regression, never a Curse cost.
