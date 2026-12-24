# Gateway to the Savage Frontier routine ledger (GAME.EXE and GAME.OVR v1.2)

Every routine of the program against Curse of the Azure Bonds v1.3, whose program it grew from. Written by
`tools/scripts/ledger/gtsf_ledger.py` from `gtsf_hand/`; edit those files, not this one. Addresses are `unit:offset` of the Ghidra project
`gtsf12`, the partner's of `cotab13`.

- **Like**: how much of the code is equal once addresses are renamed (0 to 1).
- **Verdict**: *same* (likeness 0.95 or more: compared by script), *read* (read side by side; what differs is in the unit's note),
  *alone* (no partner by likeness: new, or too short to pair; a row without a line in `rows.txt` has its unit's role).
- **Role** and **C#** are the partner's, from `cotab-routine-ledger.md`, unless the row was written by hand.
- **St**: W = a rule our code has: the partner's method, or a Gateway branch of it; N = no rule (drawing, files, input, sound, library,
  debug). W rests on Curse's proof and this reading. Where a Gateway test or a check in the running game covers it is in `gtsf-g9-gate.md`.

1077 routines: 808 W, 269 N; 300 same, 512 read, 265 alone.

| Unit | What | W | N | Note |
|---|---|---|---|---|
| root | start-up, Turbo Pascal's library, overlay stubs | 1 | 60 | `gtsf-art.md` |
| tpov_0037 | program start | 0 | 1 | `gtsf-scripts.md` |
| tpov_003a | error exit | 0 | 3 | `gtsf-scripts.md` |
| tpov_003d | title | 1 | 2 | `gtsf-art.md` |
| tpov_0040 | script opcodes | 60 | 1 | `gtsf-scripts.md` |
| tpov_0044 | shop, vault | 1 | 0 | `gtsf-town.md` |
| tpov_0047 | code wheel | 0 | 2 | `gtsf-scripts.md` |
| tpov_004a | temple | 11 | 0 | `gtsf-town.md` |
| tpov_004d | after the fight | 13 | 0 | `gtsf-fight.md` |
| tpov_0050 | hall | 4 | 0 | `gtsf-town.md` |
| tpov_0053 | script memory, encounters | 32 | 0 | `gtsf-scripts.md` |
| tpov_005e | the fight's rounds and menus | 10 | 2 | `gtsf-fight.md` |
| tpov_0061 | the computer's turn | 15 | 0 | `gtsf-fight.md` |
| tpov_0064 | start of the fight | 23 | 0 | `gtsf-fight.md` |
| tpov_0067 | game set-up | 3 | 1 | `gtsf-scripts.md` |
| tpov_006a | effect handlers | 131 | 1 | `gtsf-fight.md` |
| tpov_0097 | moves, attacks, holds | 46 | 0 | `gtsf-fight.md` |
| tpov_00a3 | area loop, doors | 12 | 1 | `gtsf-scripts.md` |
| tpov_00a6 | debug menu | 0 | 15 | `gtsf-scripts.md` |
| tpov_00a9 | map editor | 1 | 9 | `gtsf-scripts.md` |
| tpov_00ac | camp | 31 | 5 | `gtsf-party.md` |
| tpov_00b0 | saves and character files | 15 | 4 | `gtsf-save.md` |
| tpov_00b6 | start menu, creation, training | 18 | 5 | `gtsf-party.md` |
| tpov_00ba | joystick set-up | 0 | 2 | `gtsf-party.md` |
| tpov_00bd | ending | 1 | 1 | `gtsf-scripts.md` |
| tpov_00c0 | character view, items | 25 | 2 | `gtsf-town.md` |
| tpov_00c7 | rest | 14 | 2 | `gtsf-party.md` |
| tpov_00cb | money, treasure | 22 | 2 | `gtsf-town.md` |
| tpov_00d3 | spells | 113 | 2 | `gtsf-fight.md` |
| tpov_00f4 | attack, damage, effects | 29 | 0 | `gtsf-fight.md` |
| tpov_00fe | character, party panel | 49 | 8 | `gtsf-party.md` |
| tpov_010f | levels, classes | 14 | 1 | `gtsf-party.md` |
| tpov_0116 | text and menus | 16 | 24 | `gtsf-scripts.md` |
| tpov_011b | view refresh | 4 | 0 | `gtsf-art.md` |
| tpov_011e | pictures | 7 | 3 | `gtsf-art.md` |
| tpov_0123 | map, 3D view | 13 | 0 | `gtsf-art.md` |
| tpov_012a | search for near creatures, line of sight | 7 | 0 | `gtsf-fight.md` |
| tpov_012f | fight's map view | 20 | 3 | `gtsf-fight.md` |
| tpov_0138 | icons | 4 | 2 | `gtsf-art.md` |
| tpov_013d | drawing, files, input, sound | 0 | 1 |  |
| tpov_0140 | frames and screens | 6 | 4 |  |
| tpov_0146 | wall pieces | 2 | 0 | `gtsf-art.md` |
| tpov_0149 | drawing, files, input, sound | 6 | 17 |  |
| tpov_0150 | drawing, files, input, sound | 8 | 21 |  |
| tpov_0157 | drawing, files, input, sound | 15 | 16 |  |
| tpov_0160 | drawing, files, input, sound | 1 | 3 |  |
| tpov_0164 | drawing, files, input, sound | 0 | 5 |  |
| tpov_0168 | files | 0 | 17 |  |
| tpov_016d | keyboard | 4 | 6 |  |
| tpov_0172 | drawing, files, input, sound | 0 | 7 |  |
| tpov_0177 | drawing, files, input, sound | 0 | 6 |  |
| tpov_017b | drawing, files, input, sound | 0 | 2 |  |

## root

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| root:0135 | 338 | root:011f | 0.41 |  |  | read |  | N |
| root:17e0 | 8 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:17f2 | 33 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:1843 | 33 | root:60d1 | 0.87 | ecl-format.md: Other handlers read in the program (2026-11-17) |  | read |  | N |
| root:188d | 17 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:18bc | 12 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:18f9 | 43 | root:1a20 | 0.30 | debug output |  | read |  | N |
| root:1964 | 11 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:1980 | 39 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:1a47 | 213 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:1c53 | 18 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:1c94 | 39 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:1cf2 | 22 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:1d39 | 20 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:1ecb | 509 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:23c0 | 13 | root:8110 | 0.40 |  |  | read |  | W |
| root:23e0 | 23 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:2772 | 76 | root:8782 | 0.89 | Turbo Pascal run-time / library |  | read |  | N |
| root:2a4d | 26 | root:8178 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:2a71 | 18 | root:819c | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:2a93 | 9 | root:81be | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:2aa7 | 19 | root:81d2 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:2acc | 10 | root:81f7 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:2ae3 | 12 | root:820e | 1.00 |  |  | same |  | N |
| root:2afc | 13 | root:8227 | 1.00 |  |  | same |  | N |
| root:2b17 | 33 | root:8242 | 1.00 |  |  | same |  | N |
| root:2b55 | 13 | root:8280 | 1.00 |  |  | same |  | N |
| root:2b92 | 14 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:2baa | 10 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:2bbd | 106 | root:82bd | 1.00 |  |  | same |  | N |
| root:2c86 | 37 | root:8386 | 1.00 |  |  | same |  | N |
| root:2d02 | 85 | root:8a22 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:2f05 | 20 | root:8c25 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:2fd6 | 105 | root:8cf6 | 0.96 | Turbo Pascal run-time / library |  | same |  | N |
| root:3322 | 46 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:3684 | 9 | root:91c4 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:39a2 | 28 | root:94e2 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:39f1 | 20 | root:9531 | 1.00 |  |  | same |  | N |
| root:3c4a | 23 | root:978a | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:3c78 | 17 | root:97b8 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:3cc6 | 15 | root:9806 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:3ce5 | 20 | root:9825 | 0.76 | Turbo Pascal run-time / library |  | read |  | N |
| root:3d0f | 29 | root:984f | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:3d47 | 32 | root:9887 | 0.72 | Turbo Pascal run-time / library |  | read |  | N |
| root:3d85 | 42 | root:98c5 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:3ddd | 34 | root:991d | 0.74 | Turbo Pascal run-time / library |  | read |  | N |
| root:3e34 | 28 |  |  | start-up, Turbo Pascal's library, overlay stubs |  | alone |  | N |
| root:4096 | 43 | root:9b8f | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:40ea | 43 | root:9be3 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:4794 | 39 | root:a700 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:47df | 22 | root:a74b | 0.79 | Turbo Pascal run-time / library |  | read |  | N |
| root:484d | 36 | root:a7b9 | 1.00 |  |  | same |  | N |
| root:48ff | 20 | root:a86b | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:4935 | 40 | root:a8a1 | 1.00 |  |  | same |  | N |
| root:4991 | 19 | root:a8fd | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:4a64 | 42 | root:a9d0 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:4aea | 38 | root:aa56 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:4b72 | 40 | root:aade | 0.89 | Turbo Pascal run-time / library |  | read |  | N |
| root:4bc3 | 27 | root:ab2f | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:4c04 | 9 | root:ab70 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |
| root:4c19 | 9 | root:ab85 | 1.00 | Turbo Pascal run-time / library |  | same |  | N |

## tpov_0037

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0037:00ba | 494 |  |  | program start |  | alone |  | N |

## tpov_003a

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_003a:0017 | 30 | tpov_0036:0042 | 0.29 | HeapError handler (installed by 0x00B4): out of memory → warning, the game save while DS:49D0 ≠ 0 until it suc |  | read |  | N |
| tpov_003a:00a5 | 47 |  |  | error exit |  | alone |  | N |
| tpov_003a:0129 | 16 |  |  | error exit |  | alone |  | N |

## tpov_003d

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_003d:0000 | 9 | tpov_0048:0000 | 0.31 |  |  | read |  | N |
| tpov_003d:0022 | 30 |  |  | wait with a key |  | alone |  | N |
| tpov_003d:0085 | 194 | tpov_0039:0632 | 0.47 | the introduction: logo, title, credits | Program, IntroScreen, IntroLine.Intro | read |  | W |

## tpov_0040

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0040:0000 | 47 | tpov_003c:0050 | 0.91 | ECL EXIT handler | ClientPlayer, EclVm | read |  | W |
| tpov_0040:00a2 | 13 | tpov_003c:00eb | 1.00 | ECL GOTO handler | — | same |  | W |
| tpov_0040:00c6 | 10 | tpov_003c:0108 | 1.00 | ECL GOSUB handler | — | same |  | W |
| tpov_0040:00e2 | 50 | tpov_003c:011d | 0.83 | ECL COMPARE handler | EclVm.DoCompare | read |  | W |
| tpov_0040:0167 | 63 | tpov_003c:019a | 0.70 | ECL ADD/SUB/DIV/MUL handler | AmigaDiskFont, EclPartyRules | read |  | W |
| tpov_0040:0212 | 35 | tpov_003c:023d | 1.00 | ECL RANDOM handler | EclVm.Execute | same |  | W |
| tpov_0040:0278 | 30 | tpov_003c:029b | 0.85 | ECL SAVE handler | EclVm.Execute | read |  | W |
| tpov_0040:02ce | 73 | tpov_003c:02e9 | 1.00 | ECL LOADCHAR handler | EclVm, EclPartyRules, EclPartyRules.LoadCharacter | same |  | W |
| tpov_0040:03b6 | 52 | tpov_003c:03c9 | 0.92 | ECL SETUPMON handler | EncounterHost.StartEncounter | read |  | W |
| tpov_0040:0469 | 381 | tpov_003c:0465 | 0.58 | ECL LOADMON handler | ModuleDocuments, HallView | read |  | W |
| tpov_0040:0927 | 21 | tpov_003c:0835 | 0.78 | ECL APPROACH handler | AmigaView, EclMemory | read |  | W |
| tpov_0040:096c | 82 | tpov_003c:0873 | 0.67 | ECL PICTURE handler | ViewPictures.Find | read |  | W |
| tpov_0040:0a6e | 33 | tpov_003c:095e | 0.58 | ECL INPUTNUM handler | ClientPlayer.InputNumber, EclVm.Execute | read |  | W |
| tpov_0040:0aca | 51 | tpov_003c:09a4 | 0.92 | ECL INPUTSTR handler | EclVm.Execute | read |  | W |
| tpov_0040:0b4a | 67 | tpov_003c:0a1c | 0.75 | ECL PRINT/PRINTCLR handler | TextWindow.Left, ClientPlayer.Print, EclVm.Execute | read |  | W |
| tpov_0040:0be4 | 28 | tpov_003c:0ab8 | 1.00 | ECL RETURN handler | — | same |  | W |
| tpov_0040:0c3f | 40 | tpov_003c:0b0c | 0.89 | ECL CMPAND handler | EclVm.Execute | read |  | W |
| tpov_0040:0cac | 41 | tpov_003c:0b71 | 1.00 | ECL IFEQ/IFNE/IFLT/IFGT/IFLE/IFGE handler | Carrying, EclVm | same |  | W |
| tpov_0040:0d29 | 39 |  |  | starts a script: clears its call stack | EclMemory | alone | Curse's, in a routine of its own | W |
| tpov_0040:0da3 | 21 | tpov_003c:0be7 | 0.58 | ECL NEWECL handler | EclVm.Execute | read |  | W |
| tpov_0040:0de0 | 102 |  |  | LOAD FILES and LOADPIECES | EclProfiles.Gtsf12 | alone | overland maps; GtsfScriptTests | W |
| tpov_0040:0f0b | 43 | tpov_003c:0dd0 | 1.00 | ECL AND/OR handler | EclVm.Execute | same |  | W |
| tpov_0040:0f82 | 35 | tpov_003c:0e3f | 1.00 | ECL GETTABLE handler | EclVm.Execute | same |  | W |
| tpov_0040:0fe8 | 29 | tpov_003c:0e9d | 1.00 | ECL SAVETABLE handler | EclVm.Execute | same |  | W |
| tpov_0040:103c | 151 | tpov_003c:0ee9 | 0.91 | ECL VMENU handler | ChoiceRequest.ListRow, ClientPlayer.VerticalMenu, EclVm.Execute | read |  | W |
| tpov_0040:120f | 161 | tpov_003c:10b4 | 0.30 | ECL HMENU handler | PorTextCatalog.Overlay, ClientPlayer.OneWordSwap, EclVm.Execute | read |  | W |
| tpov_0040:13a3 | 36 | tpov_003c:1240 | 0.88 | ECL CLRMON handler | — | read |  | W |
| tpov_0040:1414 | 124 | tpov_003c:12a9 | 1.00 | ECL PARTYSTR handler | EclVm.PartyStrength | same |  | W |
| tpov_0040:1569 | 32 |  |  | ENCOUNTER MENU: writes the four answers back | EncounterHost | alone | Curse's, in a routine of its own | W |
| tpov_0040:15ce | 199 | tpov_003c:1454 | 0.28 | ECL CHKPARTY handler | EclVm, EclPartyRules, EclPartyRules.CheckParty | read |  | W |
| tpov_0040:1800 | 55 | tpov_003c:167e | 0.75 | ECL PSURPRISE handler | OutsideEffectMessages.Cut40 | read |  | W |
| tpov_0040:18a8 | 84 | tpov_003c:171e | 1.00 | ECL SURPRISE handler | EclVm.Execute | same |  | W |
| tpov_0040:1976 | 171 | tpov_003c:17e4 | 0.36 | ECL COMBAT handler | EncounterHost.Combat, IEncounterUi.ICombatRunner | read |  | W |
| tpov_0040:1bd0 | 57 | tpov_003c:1ae5 | 0.85 | ECL ONGOTO/ONGOSUB handler | CombatChooser.Flight, EclVm.Execute, EclVm.LoadVariadic | read |  | W |
| tpov_0040:1c90 | 389 | tpov_003c:1b9d | 0.42 | ECL TREASURE handler | CombatChooser.Flight | read |  | W |
| tpov_0040:2071 | 78 | tpov_003c:1f76 | 0.45 | ECL ROB handler | CombatChooser.Flight, EclVm, EclPartyRules | read |  | W |
| tpov_0040:21c0 | 634 | tpov_003c:20bd | 0.68 | ECL ENCMENU handler | EclVm, IEclHost | read |  | W |
| tpov_0040:28a8 | 66 | tpov_003c:27b7 | 0.78 | ECL PARLEY handler | — | read |  | W |
| tpov_0040:294f | 43 |  |  | compares an item's three name words | EclPartyRules.Gtsf | alone | for FIND ITEM and DESTROY ITEMS | W |
| tpov_0040:29bd | 84 | tpov_003c:2856 | 0.43 | ECL FINDITEM handler | EclVm.Execute | read |  | W |
| tpov_0040:2b03 | 333 | tpov_003c:2958 | 0.82 | ECL DAMAGE handler | ClientPlayer.PartyDestroyed, EclVm | read |  | W |
| tpov_0040:2eba | 11 | tpov_003c:2cb6 | 1.00 | ECL SPRITEOFF handler | PorTextCatalog.Image, MemberPick, RestUi.PickTarget | same |  | W |
| tpov_0040:2ee5 | 22 | tpov_003c:2cda | 1.00 | ECL CLOCK handler | EclVm | same |  | W |
| tpov_0040:2f37 | 22 | tpov_003c:2d38 | 1.00 | ECL CLEARBOX handler | ClientPlayer.ClearBox, IEclHost | same |  | W |
| tpov_0040:2f85 | 27 | tpov_003c:2d7f | 0.56 | ECL WHO handler | ClientPlayer.PickCharacter, EclVm, IEclHost.NoCharacter | read |  | W |
| tpov_0040:2fc7 | 36 | tpov_003c:2dca | 1.00 | ECL ADDNPC handler | EclVm.DoAddNpc | same |  | W |
| tpov_0040:3038 | 82 |  |  | SPELL: who has it memorised | EclPartyRules.GtsfSpell | alone | 0x51 slots | W |
| tpov_0040:3150 | 232 | tpov_003c:2f23 | 0.42 | ECL CALL handler | EncounterHost.AfterCombatStep, EclProfiles.Por13 | read |  | W |
| tpov_0040:33af | 23 | tpov_003c:3094 | 0.83 | camp.md: The camp: rest, magic, save and alter (Pool of Radiance, DOS v1.3) | AreaCommand, AreaLoop.Encamp, EclVm.ProgramCamp | read |  | W |
| tpov_0040:33f9 | 51 |  |  | PROGRAM 0x12: all in play with full hit points | EclPartyRules.Gtsf | alone | new | W |
| tpov_0040:349f | 68 | tpov_003c:30fe | 0.32 | ECL PROGRAM handler | ClientPlayer.ProgramCamp, EclVm, IEclHost | read |  | W |
| tpov_0040:354d | 20 | tpov_003c:323f | 0.76 | ECL PROTECT handler | ClientPlayer.DrawGlyphs, EclVm, IEclHost | read |  | W |
| tpov_0040:3587 | 19 | tpov_003c:3271 | 1.00 |  |  | same |  | W |
| tpov_0040:35c3 | 34 | tpov_003c:32a5 | 0.87 |  |  | read |  | W |
| tpov_0040:361f | 85 |  |  | DESTROY ITEMS, by type and name | EclVm.Gtsf | alone | four arguments; new | W |
| tpov_0040:3767 | 170 |  |  | ADD EP | EclMemory | alone | says the whole amount and waits | W |
| tpov_0040:393b | 293 | tpov_003c:33a2 | 0.99 | ECL opcode dispatcher (compare chain on DS:6F7F) | EffectHandlers.Holds, PorOverland | same |  | W |
| tpov_0040:3bb2 | 40 | tpov_003c:3607 | 0.85 | ECL run loop | AreaLoop.Encamp, EncounterHost.Vm, EclVm.RunVector | read |  | W |
| tpov_0040:3c2f | 69 | tpov_003c:3677 | 0.77 | after a script switch: vector 4, then 0 and 1 | AreaLoop.Run, AreaLoop.Execute, AreaLoop.Encamp | read |  | W |
| tpov_0040:3d17 | 171 | tpov_003c:3758 | 0.78 | area loop (vectors 0/1, steps, party-defeated exit) | PorGame.LoadInHall, PorGame.RunLoadedEntry, PorGame.NewGameScript | read |  | W |
| tpov_0040:3f67 | 12 |  |  | sets two callbacks |  | alone |  | N |

## tpov_0044

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0044:0076 | 523 |  |  | the vault | GtsfVault | alone | new; gtsf-town.md | W |

## tpov_0047

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0047:0000 | 62 |  |  | code wheel |  | alone |  | N |
| tpov_0047:00d1 | 255 |  |  | code wheel |  | alone |  | N |

## tpov_004a

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_004a:0013 | 42 | tpov_0042:0045 | 0.54 | shop-format.md: Temple | VenueScreens.HealList, VenueScreens.Heal, TempleRules | read |  | W |
| tpov_004a:00c7 | 139 | tpov_0042:00f1 | 0.28 | shop-format.md: Price checks | VenueScreens.HealList, VenueScreens.PayColours, Payer.Pay | read |  | W |
| tpov_004a:025c | 53 | tpov_0042:027e | 0.78 | temple cure blindness: 33 removed through 0x2AF10 | TempleRules.Apply | read |  | W |
| tpov_004a:0308 | 75 | tpov_0042:0322 | 0.68 | temple cure 1: six effects (DS:0114) removed through 0x2AF10 under the lock DS:681F | TempleRules.CureDisease | read |  | W |
| tpov_004a:0429 | 192 | tpov_0042:043b | 0.88 | temple cures 2–4: heal 1d8 / 2d8+1 / 3d8+3 through 0x2C647 (flag 0; handler 0x4E revives) | TempleRules.Apply, EffectHandlers.RestoreHitPoints | read |  | W |
| tpov_004a:063b | 225 | tpov_0042:0636 | 0.33 | temple raise dead: 32 and 55 removed through 0x2AF10 under DS:681F, HP / Con / max-HP rule (max HP fixed s61:  | TempleRules.RaiseDead | read |  | W |
| tpov_004a:0922 | 90 | tpov_0042:088b | 0.58 | temple cure poison: 55, 22, 15 removed through 0x2AF10 under DS:681F (s51 decision: every record, lock held th | TempleRules.CurePoison | read |  | W |
| tpov_004a:0a4d | 72 | tpov_0042:0974 | 0.28 | temple remove curse (DS:6C95 := member, spell routine 0x29558) | TempleRules.RemoveCurse | read |  | W |
| tpov_004a:0b43 | 46 | tpov_0042:0a62 | 0.81 | temple stone to flesh | TempleRules.Apply | read |  | W |
| tpov_004a:0bfa | 220 | tpov_0042:0b11 | 0.91 | temple heal list | PorProgram.TempleNames, SpellPageLayout.WholeTitle, VenueScreens.Temple | read |  | W |
| tpov_004a:0eb1 | 309 | tpov_0042:0dd9 | 0.61 | temple | VenueScreens, VenueScreens.PriceField, EncounterHost.Combat, MoneyScreens.StayForMoney (s4 | read |  | W |

## tpov_004d

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_004d:0020 | 285 | tpov_0045:0037 | 0.48 | after combat: experience share | AfterCombat.Share | read |  | W |
| tpov_004d:0372 | 165 | tpov_0045:036a | 1.00 | after combat: award | CombatRules.ExperienceFor, CombatRules.AwardExperience | same |  | W |
| tpov_004d:0566 | 389 | tpov_0045:0556 | 0.85 | start-menu.md: After combat | ClientPlayer.KeepsCombatRow24, EncounterHost.Vm, AfterCombat | read |  | W |
| tpov_004d:0a97 | 27 |  |  | is there any loot | AfterCombat | alone | no loot menu without loot | W |
| tpov_004d:0bd1 | 273 | tpov_0045:0abc | 0.47 | combat-format.md: After combat | VenueScreens, VenueScreens.MemberMessage, VenueScreens.Loot | read |  | W |
| tpov_004d:0e7c | 90 | tpov_0045:0d2b | 0.52 | combat-format.md: After combat | VenueScreens.ItemPage, RestUi.LootDetect, TakeSteps.TakeItems | read |  | W |
| tpov_004d:0f55 | 56 |  |  | takes one item out of the loot | AfterCombat | alone | list handling | W |
| tpov_004d:1002 | 55 | tpov_0045:0dfc | 0.55 | combat-format.md: After combat | VenueScreens.TakeItems, LootRules.ExtendedKey, TakeSteps.Items | read |  | W |
| tpov_004d:10ac | 94 | tpov_0045:0f2e | 0.69 | combat-format.md: Loot menu | PorTextCatalog, VenueScreens.LootTake, LootRules.ExtendedKey | read |  | W |
| tpov_004d:122b | 348 | tpov_0045:10c3 | 0.40 | loot menu (View, Take, Pool, Share, Detect, Exit; D casts 0x27C38) | LootRules, LootRules.ExtendedKey (s51 decision: Del / Shift-F1 / Shift-F3 as the program,  | read |  | W |
| tpov_004d:15a1 | 75 | tpov_0045:13c7 | 0.94 | after combat: removal of the monsters | ClientPlayer.KeepsCombatRow24, ClientPlayer.Trade, EncounterState.Monsters | read |  | W |
| tpov_004d:16e5 | 223 | tpov_0045:150e | 0.64 | combat-format.md: After combat | VenueScreens.MemberMessage, ClientPlayer.Trade, OverlandRecovery.Recolour | read |  | W |
| tpov_004d:1969 | 252 | tpov_0045:17a2 | 0.64 | after the fight | AfterCombat | read |  | W |

## tpov_0050

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0050:002b | 318 | tpov_0048:004e | 0.65 | por-art-formats.md: Amiga program reads (s19; hunks numbered from 0 in file order) | TradeContext.StoredItemName, VenueScreens.Buy, VenueScreens.ItemPage | read |  | W |
| tpov_0050:0331 | 94 | tpov_0048:034c | 0.92 | combat-format.md: After combat | VenueScreens.Buy, VenueScreens.TakeItems, TakeSteps.TakeItems | read |  | W |
| tpov_0050:0470 | 181 | tpov_0048:0474 | 0.77 | combat-format.md: Shop | TradeContext.SubRoutine, VenueScreens.Buy, ShopRules.GiveCopy | read |  | W |
| tpov_0050:070c | 372 | tpov_0048:06e7 | 0.32 | shop | VenueScreens, VenueScreens.VenueWord, EncounterHost.Combat | read |  | W |

## tpov_0053

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0053:0000 | 119 | tpov_004c:0032 | 0.69 | operand loader | EclVm.NormaliseInput, EclVm.LoadVariadic | read |  | W |
| tpov_0053:013e | 57 | tpov_004c:0168 | 0.78 | ecl-format.md: Operand encoding | EclVm.NormaliseInput | read |  | W |
| tpov_0053:01c6 | 151 | tpov_004c:01e8 | 0.71 | script init | GameClock.BackdropRule, EclVm.InitScript, EclCells.InitWrites | read |  | W |
| tpov_0053:038f | 92 | tpov_004c:036c | 0.83 | script file loader (ECL<d>) | PorGame.RunNewGameEntry, TextWindow.PrintDos, ClientPlayer.ScriptChanging | read |  | W |
| tpov_0053:046d | 36 | tpov_004c:0442 | 1.00 | loads a character record by number (GetMem 0x1A6, LoadChar tpov_00a1:329c) and returns two 4-byte fields of it | — | same |  | W |
| tpov_0053:04e7 | 52 | tpov_004c:04b4 | 1.00 | ecl-format.md: View distance | EncounterHost.ViewDistance, EncounterHost.Combat, EncounterRules.ViewDistance | same |  | W |
| tpov_0053:057e | 21 | tpov_004c:0543 | 1.00 | combat-format.md: Shop | ViewPictures.DrawVenuePortrait, ClientPlayer.ShowEncounter, ClientPlayer.ShowPicture | same |  | W |
| tpov_0053:05c2 | 131 | tpov_004c:0580 | 0.53 | encounter draw | EncounterHost.Draw, IEncounterUi, EclMemory.EncounterSpriteUp | read |  | W |
| tpov_0053:0751 | 16 | tpov_004c:06d7 | 1.00 | lo/hi → word | DosLineInput.Ends | same |  | W |
| tpov_0053:077d | 16 | tpov_004c:06fb | 1.00 | ecl-format.md: Operand encoding | DosLineInput.Finish | same |  | W |
| tpov_0053:07ad | 28 | tpov_004c:0723 | 1.00 | ecl-format.md: VM memory map | DosLineInput.Finish | same |  | W |
| tpov_0053:0810 | 35 | tpov_004c:077e | 1.00 | position of a character record in the party list (linked list, next pointer at +0x189), 0 when not in it (read | — | same |  | W |
| tpov_0053:087e | 310 | tpov_004c:07e4 | 0.78 | ecl-format.md: Where the scripts live | EclPartyPosition.EclMemory, EclMemory.StoreCell, EclCharacterView | read |  | W |
| tpov_0053:0c08 | 191 | tpov_004c:0b4f | 0.67 | ecl-format.md: Where the scripts live | EclPartyPosition.EclMemory, EclMemory.StoreCell, EclCharacterView | read |  | W |
| tpov_0053:0e5e | 142 | tpov_004c:0d52 | 0.73 | ecl-format.md: Other handlers read in the program (2026-11-17) | IEclHost, EclMemory.SpecialWrites, EclMemory.SpecialNoOpWrites | read |  | W |
| tpov_0053:0ffc | 121 | tpov_004c:0f16 | 0.74 | ecl-format.md: VM memory map | EclMemory.SpecialReads, EclMemory.Read | read |  | W |
| tpov_0053:113e | 189 | tpov_004c:105d | 1.00 | ecl-format.md: SAVE of text | EclMemory.WriteText | same |  | W |
| tpov_0053:1362 | 166 | tpov_004c:1279 | 0.78 | ecl-format.md: Operand encoding | EclText.Slot | read |  | W |
| tpov_0053:1512 | 229 | tpov_004c:1421 | 0.82 | ecl-format.md: Operand encoding | EclMemory.ReadText | read |  | W |
| tpov_0053:178c | 98 | tpov_004c:1693 | 0.96 | por-art-formats.md: Amiga program reads (s19; hunks numbered from 0 in file order) | AmigaView.TildeCase | same |  | W |
| tpov_0053:18ab | 103 | tpov_004c:17aa | 0.40 | combat-format.md: After combat | DosKeys.MemberPick, ChoiceRequest.ExtendedKeysPickFirst, MoneyScreens.StayAtExit, Dialog.M | read |  | W |
| tpov_0053:19c6 | 67 | tpov_004c:18ae | 0.59 | ecl-format.md: Other handlers read in the program (2026-11-17) | ChoiceRequest.ListRow, ClientPlayer.VerticalMenu | read |  | W |
| tpov_0053:1a5b | 86 | tpov_004c:193b | 0.95 | ecl-format.md: Instructions and control flow | EclVm.DoCompare | same |  | W |
| tpov_0053:1b39 | 36 | tpov_004c:1a11 | 0.91 | ecl-format.md: Instructions and control flow | EclVm.DoCompare | read |  | W |
| tpov_0053:1ba6 | 47 | tpov_004c:1a77 | 0.82 | GOSUB push | — | read |  | W |
| tpov_0053:1c37 | 38 | tpov_004c:1b01 | 0.75 | combat-format.md: CALL ids (handler | EncounterHost.StepForward | read |  | W |
| tpov_0053:1cb8 | 191 | tpov_004c:1b9a | 0.94 | 1 / 0) | EncounterState.Duel, EncounterHost.SetUpDuel | read |  | W |
| tpov_0053:1f15 | 81 | tpov_004c:1def | 1.00 | the robbery: each of the seven coin / valuables words at +0xFB…+0x107 recomputed through the Turbo Pascal real | EclVm, EclProfiles | same |  | W |
| tpov_0053:2049 | 62 | tpov_004c:1f1c | 0.46 | ecl-format.md: Party, damage and text-box opcodes (program read s11, 2026-11-17) | EclPartyRules.Rob | read |  | W |
| tpov_0053:2107 | 137 | tpov_004c:1fd2 | 1.00 | ecl-format.md: Instructions and control flow | EclVm.SkipNextInstruction, EclOpcodes.Por13, EclOpcodes.SkipCount | same |  | W |
| tpov_0053:2221 | 74 | tpov_004c:20e5 | 1.00 | ecl-format.md: Encounters (program read 2026-11-17) | EncounterRules.EffectDoubleMove, EncounterRules.PartySpeed, EclCharacter.Effects | same |  | W |
| tpov_0053:2344 | 134 | tpov_004c:2200 | 0.47 | ecl-format.md: Party, damage and text-box opcodes (program read s11, 2026-11-17) | PorTextCatalog.Overlay | read |  | W |

## tpov_005e

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_005e:0000 | 63 | tpov_0057:004b | 0.81 | fight clean-up: frees the creature list and the arena |  | read |  | N |
| tpov_005e:00cd | 77 | tpov_0057:0100 | 0.28 | the fight (top level) | CombatChooser.BattleBegins, EncounterHost.Combat, ICombatRunner | read |  | W |
| tpov_005e:01b6 | 68 | tpov_0057:01bc | 0.51 | next creature to act | CombatRules.NextCreature, EndActionsController.Fight, Fight.NextCreature | read |  | W |
| tpov_005e:0283 | 102 | tpov_0057:0281 | 1.00 | combat-format.md: Data the combat code uses | CombatChooser.TurnStarted, CombatChooser.TurnEnded, EndActionsController.Fight | same |  | W |
| tpov_005e:03f6 | 308 | tpov_0057:03ec | 0.71 | combat-format.md: The fight | GameAction, CombatView.CombatChooser, CombatChooser.TurnStarted | read |  | W |
| tpov_005e:0813 | 329 |  |  | the command line of a member's turn | FightMenu | alone | Curse's entries; Turn also for a paladin above level 2 | W |
| tpov_005e:0b58 | 35 |  |  | asks before leaving the fight's line | FightMenu | alone |  | W |
| tpov_005e:0bbc | 114 | tpov_0057:09b3 | 0.67 | combat-format.md: The fight | CombatMsg, GameClock, EndOfRoundCreature | read |  | W |
| tpov_005e:0d52 | 362 | tpov_0057:0b26 | 0.85 | combat-format.md: Program units of the fight | CombatPlayer, CombatChooser.ChooseMove, CombatMsg | read |  | W |
| tpov_005e:114d | 67 | tpov_0057:0f03 | 0.89 | combat-format.md: Program units of the fight | CombatMsg, FightMenu.AttackByMove | read |  | W |
| tpov_005e:1255 | 133 |  |  | the speed menu (ours: a setting) |  | alone |  | N |
| tpov_005e:1392 | 23 | tpov_0057:132f | 1.00 | combat-format.md: Program units of the fight | FightMenu.MakeQuick | same |  | W |

## tpov_0061

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0061:000f | 225 | tpov_005a:004b | 0.82 | combat-format.md: The fight | CombatChooser.Attach, CombatChooser.TurnStarted, CombatMsg | read |  | W |
| tpov_0061:0294 | 32 | tpov_005a:024b | 0.54 | combat-format.md: The fight | CombatMsg, CombatChooser.AiSays, AiMessage.MonsterAi | read |  | W |
| tpov_0061:02f5 | 98 | tpov_005a:02af | 0.92 | combat-format.md: The fight | CombatMsg, CombatChooser.AiSays, AiMessage.MonsterAi | read |  | W |
| tpov_0061:03ff | 95 | tpov_005a:03b1 | 0.48 | combat-format.md: The fight | CombatMsg, CombatChooser.AiSays, FightSpells.FindCureTarget | read |  | W |
| tpov_0061:04f8 | 122 | tpov_005a:04aa | 0.92 | combat-format.md: The fight | CombatMsg, CombatChooser.AiSays, FightSpells.UseItem | read |  | W |
| tpov_0061:0682 | 124 |  |  | picks the spell the computer casts | MonsterAi.Gtsf | alone | gtsf-fight.md section 2 | W |
| tpov_0061:07e0 | 249 | tpov_005a:073b | 0.53 | combat-format.md: The fight | PorProgram.AiStepOffsetsBase, CombatMsg, CombatChooser.AiSays | read |  | W |
| tpov_0061:0a7e | 377 | tpov_005a:09d1 | 0.84 | combat-format.md: The fight | CombatMsg, CombatChooser.AiSays, AiMessage.MonsterAi | read |  | W |
| tpov_0061:0eaa | 366 | tpov_005a:0db1 | 0.96 | combat-format.md: The fight | CombatMsg, CombatChooser.AiSays, AiMessage.MonsterAi | same |  | W |
| tpov_0061:12f9 | 31 | tpov_005a:11f7 | 1.00 | combat-format.md: The fight | CombatMsg, CombatChooser.AiSays, AiMessage.MonsterAi | same |  | W |
| tpov_0061:1373 | 87 | tpov_005a:1269 | 0.37 | combat-format.md: The fight | Waiting.TakeAiKey, GameAction, CombatMsg | read |  | W |
| tpov_0061:14a0 | 168 | tpov_005a:137f | 0.79 | combat-format.md: The fight | AiMessage.MonsterAi, MonsterAi.FinishRound, MonsterAi.CheckMorale | read |  | W |
| tpov_0061:1691 | 115 | tpov_005a:1535 | 0.61 | combat-format.md: The fight | AiMessage.MonsterAi, MonsterAi.WeaponPriority | read |  | W |
| tpov_0061:17d8 | 65 |  |  | which missile goes with the weapon | MonsterAi.Gtsf | alone |  | W |
| tpov_0061:189c | 421 | tpov_005a:1673 | 0.72 | combat-format.md: The fight | CombatChooser.Attach, AiMessage.MonsterAi, MonsterAi.PanelRedrawn | read |  | W |

## tpov_0064

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0064:0000 | 61 | tpov_005d:0046 | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | — | same |  | W |
| tpov_0064:0095 | 214 | tpov_005d:00d3 | 0.96 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CombatArena.ArenaBuilder, ArenaBuilder.SprinkleRareFeatures, ArenaBuilder.BuildWilderness | same |  | W |
| tpov_0064:02d0 | 49 | tpov_005d:0306 | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | ArenaBuilder.WallBetween | same |  | W |
| tpov_0064:035a | 54 | tpov_005d:0388 | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | ArenaBuilder.WallBetween | same |  | W |
| tpov_0064:03d6 | 78 | tpov_005d:03fc | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | ArenaBuilder.BuildDungeon | same |  | W |
| tpov_0064:0483 | 73 | tpov_005d:04a1 | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | ArenaBuilder.BuildDungeon | same |  | W |
| tpov_0064:0508 | 196 | tpov_005d:051e | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | ArenaBuilder.BuildDungeon, ArenaBuilder.CornerNorthWest | same |  | W |
| tpov_0064:06e8 | 185 | tpov_005d:06f6 | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | ArenaBuilder.BuildDungeon, ArenaBuilder.CornerNorthEast | same |  | W |
| tpov_0064:08c7 | 104 | tpov_005d:08cd | 0.83 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CombatArena, CombatArena.ArenaBuilder, ArenaBuilder.BuildDungeon | read |  | W |
| tpov_0064:09ba | 12 | tpov_005d:0991 | 0.56 |  |  | read |  | W |
| tpov_0064:09dd | 35 | tpov_005d:09ac | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | — | same |  | W |
| tpov_0064:0a38 | 116 | tpov_005d:0a00 | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | ArenaBuilder.BuildWilderness, ArenaBuilder.PlaceRiver | same |  | W |
| tpov_0064:0b4b | 171 | tpov_005d:0b0b | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | ArenaBuilder.BuildWilderness, ArenaBuilder.PlaceTrees | same |  | W |
| tpov_0064:0cea | 182 | tpov_005d:0ca2 | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | ArenaBuilder.BuildWilderness, ArenaBuilder.ScatterFeatures | same |  | W |
| tpov_0064:0e9a | 183 | tpov_005d:0e4a | 1.00 |  |  | same |  | W |
| tpov_0064:1020 | 30 | tpov_005d:0fc8 | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CombatArena, CombatArena.ArenaBuilder, ArenaBuilder.BuildWilderness | same |  | W |
| tpov_0064:1088 | 79 | tpov_005d:1030 | 0.50 | combat-menu.md: Ground, program read (P, s26). | CombatArt.Ground, FightStartArea.FightPlacement, FightPlacement.Start | read |  | W |
| tpov_0064:1167 | 91 | tpov_005d:10e0 | 0.95 | combat-format.md: Data the combat code uses | EncounterState.NotParty, EncounterHost.StartFight, AfterCombat.NotParty | same |  | W |
| tpov_0064:1291 | 18 | tpov_005d:1202 | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | TeamGrid.FullyOff | same |  | W |
| tpov_0064:12ca | 173 | tpov_005d:1233 | 0.86 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | FightPlacement.InitRecords, TeamGrid.TryPlaceAt | read |  | W |
| tpov_0064:146a | 472 | tpov_005d:1380 | 0.90 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | FightPlacement.InitRecords, TeamGrid.FindPlacement | read |  | W |
| tpov_0064:18fa | 402 | tpov_005d:17fe | 0.87 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | Waiting.Discard, FightKit.Create, FightStartArea.FightPlacement | read |  | W |
| tpov_0064:1d4a | 163 | tpov_005d:1c3b | 0.55 | combat-format.md: The fight | PorTextCatalog, Waiting.Discard, CombatChooser.BattleBegins | read |  | W |

## tpov_0067

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0067:0022 | 93 |  |  | loads the icon and frame files |  | alone |  | N |
| tpov_0067:010f | 36 |  |  | a new game's cells: all 0, the level (difficulty) $4CF4 = 2 | EclMemory | alone | gtsf-scripts.md | W |
| tpov_0067:01c8 | 821 | tpov_0060:0054 | 0.59 | game start-up: VM zones, start values, tables | PorGame.NewGameScript, PorGame.NewGameState, PorViewArt.Load | read |  | W |
| tpov_0067:0a24 | 165 | tpov_0060:06e5 | 0.76 |  |  | read |  | W |

## tpov_006a

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_006a:0000 | 11 | tpov_0064:0019 | 1.00 | CS:1C8D of unit | PorTextCatalog, EffectHandlers.More, EffectHandlers.Holds | same |  | W |
| tpov_006a:0026 | 22 | tpov_0064:0038 | 1.00 | spells-effects.md: Data-segment cells | EffectHandlers.AddEffectIfNoLock, Cure.CureDisease | same |  | W |
| tpov_006a:0067 | 9 | tpov_0064:0071 | 1.00 | effect 0x1B, 0x1F, 0x33, 0x34, 0x35 | EffectHandlers.CallHandler, EffectHandlers.TerrainCheck | same |  | W |
| tpov_006a:00b1 | 10 | tpov_0064:00a6 | 1.00 | effect 0x02 | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:00ee | 49 | tpov_0064:00dc | 0.91 | effect 0x03 |  | read |  | W |
| tpov_006a:0179 | 10 | tpov_0064:015f | 1.00 | effect 0x04 |  | same |  | W |
| tpov_006a:019b | 34 | tpov_0064:017a | 1.00 | effect 0x06 | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:0208 | 20 | tpov_0064:01df | 1.00 | effect 0x07 |  | same |  | W |
| tpov_006a:0254 | 15 | tpov_0064:0224 | 1.00 | effect 0x08, 0x2D | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:0290 | 15 | tpov_0064:0259 | 1.00 | effect 0x09, 0x2E | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:02cc | 13 | tpov_0064:028e | 1.00 | effect 0x0A | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:02f2 | 65 | tpov_0064:02ad | 0.71 | effect 0x0B | CombatScreen.Icon, EffectHandlers.CallHandler, EffectHandlers.Charm | read |  | W |
| tpov_006a:03e1 | 24 | tpov_0064:0379 | 0.67 | effect 0x0D |  | read |  | W |
| tpov_006a:0433 | 38 | tpov_0064:03bc | 0.78 | effect 0x0F | EffectHandlers.CallHandler, EffectEvent, Cure.CurePoison | read |  | W |
| tpov_006a:04ad | 13 | tpov_0064:041f | 1.00 | effect 0x11 | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:04df | 22 | tpov_0064:044a | 0.71 | effect 0x12 | EffectHandlers.CallHandler | read |  | W |
| tpov_006a:0528 | 15 | tpov_0064:0480 | 1.00 | effect 0x14 | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:0560 | 30 | tpov_0064:04b1 | 0.85 | effect 0x15 | EffectHandlers.CallHandler | read |  | W |
| tpov_006a:05ce | 42 | tpov_0064:0517 | 0.69 | effect 0x16 | EffectHandlers.CallHandler, Cure.CurePoison | read |  | W |
| tpov_006a:064b | 111 | tpov_0064:0583 | 0.26 | effect 0x17 | EffectHandlers.CallHandler, EffectHandlers.SpiritualHammer | read |  | W |
| tpov_006a:07a1 | 20 | tpov_0064:06c6 | 1.00 | effect 0x19 | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:07de | 22 | tpov_0064:06fb | 0.71 | effect 0x1A | EffectHandlers.CallHandler | read |  | W |
| tpov_006a:0835 | 82 | tpov_0064:073f | 0.37 | effect 0x1C | EffectHandlers.CallHandler | read |  | W |
| tpov_006a:090a | 13 | tpov_0064:07c0 | 1.00 | effect 0x1D | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:0939 | 54 | tpov_0064:07e8 | 0.92 | effect 0x1E | EffectHandlers.CallHandler, EffectHandlers.TerrainCheck | read |  | W |
| tpov_006a:09f7 | 58 | tpov_0064:089e | 0.93 | effect 0x20 | EffectHandlers.CallHandler, Cure.RaiseDead | read |  | W |
| tpov_006a:0ab2 | 10 | tpov_0064:0951 | 1.00 | effect 0x21 | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:0adc | 22 | tpov_0064:0974 | 1.00 | effect 0x22 | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:0b48 | 170 | tpov_0064:09d9 | 0.85 | effect 0x23 |  | read |  | W |
| tpov_006a:0d09 | 13 | tpov_0064:0b80 | 0.59 | effect 0x25 | EffectHandlers.CallHandler | read |  | W |
| tpov_006a:0d3e | 37 | tpov_0064:0ba5 | 0.79 | effect 0x27 | EffectHandlers.CallHandler | read |  | W |
| tpov_006a:0ddb | 26 |  |  | a cloud's end: another line under water | EffectHandlers.Clouds.Cotab | alone |  | W |
| tpov_006a:0e23 | 260 | tpov_0064:0c1d | 0.91 | effect 0x28 | EffectHandlers.CallHoldHandlers, EffectHandlers.CloudGone | read |  | W |
| tpov_006a:1104 | 41 | tpov_0064:0f06 | 0.89 | spells-effects.md: Missile dodge | EffectHandlers.CallMoreHandlers, EffectHandlers.DodgeMissile | read |  | W |
| tpov_006a:117d | 36 | tpov_0064:0f77 | 1.00 | spells-effects.md: Handlers 1–72 | EffectHandlers.MissileOf | same |  | W |
| tpov_006a:11ee | 24 | tpov_0064:0fe0 | 1.00 | effect 0x29 | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:1230 | 8 | tpov_0064:197f | 1.00 | effect 0x2A |  | same |  | W |
| tpov_006a:1254 | 62 | tpov_0064:1038 | 0.86 | effect 0x2B | EffectHandlers.CallHandler | read |  | W |
| tpov_006a:12ed | 61 | tpov_0064:10c2 | 0.86 | effect 0x2C | EffectHandlers.CallHandler, EffectEvent | read |  | W |
| tpov_006a:138d | 28 | tpov_0064:1153 | 0.78 | effect 0x2F | EffectHandlers.CallHandler | read |  | W |
| tpov_006a:13ef | 13 | tpov_0064:11a2 | 1.00 | effect 0x30 | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:141d | 28 | tpov_0064:11c9 | 1.00 | effect 0x31 | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:146e | 20 | tpov_0064:1212 | 1.00 | effect 0x32 |  | same |  | W |
| tpov_006a:14a6 | 20 | tpov_0064:1243 | 1.00 | effect 0x36 |  | same |  | W |
| tpov_006a:14ec | 15 | tpov_0064:127b | 1.00 | effect 0x38 | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:1512 | 10 | tpov_0064:129a | 0.29 | effect 0x3A | EffectHandlers.CallHandler | read |  | W |
| tpov_006a:153a | 15 | tpov_0064:12ba | 1.00 | effect 0x3B | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:155f | 37 | tpov_0064:12d8 | 0.89 | effect 0x3C | EffectHandlers.CallMoreHandlers | read |  | W |
| tpov_006a:15ce | 36 | tpov_0064:132b | 1.00 | effect 0x3D | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:1631 | 29 | tpov_0064:1386 | 1.00 | effect 0x3E | EffectHandlers.CallHandler | same |  | W |
| tpov_006a:167c | 17 | tpov_0064:13ca | 1.00 | effect 0x3F |  | same |  | W |
| tpov_006a:16c0 | 63 | tpov_0064:1407 | 0.78 | spells-effects.md: Handlers 1–72 | PorTextCatalog, EffectHandlers.PoisonAttack, EffectEvent | read |  | W |
| tpov_006a:177a | 47 | tpov_0064:14ae | 0.71 | spells-effects.md: Handlers 1–72 | EffectHandlers, EffectHandlers.ParalysingHit | read |  | W |
| tpov_006a:17ff | 10 | tpov_0064:1520 | 1.00 | effect 0x40 | EffectHandlers | same |  | W |
| tpov_006a:181a | 10 | tpov_0064:1534 | 1.00 | effect 0x41 | EffectHandlers | same |  | W |
| tpov_006a:1835 | 10 | tpov_0064:1548 | 1.00 | effect 0x42 | EffectHandlers | same |  | W |
| tpov_006a:1850 | 17 | tpov_0064:155c | 1.00 | effect 0x43 | EffectHandlers | same |  | W |
| tpov_006a:1890 | 57 | tpov_0064:1595 | 0.72 | effect 0x44 |  | read |  | W |
| tpov_006a:1939 | 21 | tpov_0064:1636 | 1.00 | effect 0x45 | EffectHandlers | same |  | W |
| tpov_006a:197c | 10 | tpov_0064:1671 | 1.00 | effect 0x46 | EffectHandlers | same |  | W |
| tpov_006a:19af | 22 | tpov_0064:1696 | 1.00 | effect 0x48 | EffectHandlers | same |  | W |
| tpov_006a:19f2 | 28 | tpov_0064:16d2 | 0.84 | effect 0x49 | EffectHandlers.CallMoreHandlers | read |  | W |
| tpov_006a:1a4a | 36 | tpov_0064:171a | 0.84 | effect 0x4B |  | read |  | W |
| tpov_006a:1ab4 | 19 | tpov_0064:1772 | 0.64 | effect 0x4C | EffectHandlers.CallHandler | read |  | W |
| tpov_006a:1b07 | 92 | tpov_0064:17b3 | 0.88 | effect 0x4D |  | read |  | W |
| tpov_006a:1c35 | 26 | tpov_0064:18d9 | 1.00 | effect 0x4E | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:1c7d | 20 | tpov_0064:1919 | 1.00 | effect 0x4F | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:1cb7 | 20 | tpov_0064:194c | 1.00 | effect 0x50 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:1cf1 | 8 |  |  | effect 0x51; effect without a test |  | alone | Curse's body | W |
| tpov_006a:1d09 | 34 | tpov_0064:1990 | 1.00 | effect 0x52 |  | same |  | W |
| tpov_006a:1d81 | 232 | tpov_00c2:585e | 0.63 | effect 0x53 | CombatMsg, EffectHandlers.CallHoldHandlers, EffectHandlers.Gaze | read |  | W |
| tpov_006a:200d | 22 | tpov_0064:19e1 | 1.00 | effect 0x54 | EffectHandlers.CallHoldHandlers | same |  | W |
| tpov_006a:2048 | 24 | tpov_0064:1a14 | 0.71 | effect 0x55 | EffectHandlers.CallMoreHandlers | read |  | W |
| tpov_006a:2092 | 25 | tpov_0064:1a55 | 1.00 | effect 0x59 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:20e2 | 260 | tpov_0064:1ab9 | 0.91 | effect 0x5B |  | read |  | W |
| tpov_006a:23b9 | 12 | tpov_0064:1d98 | 1.00 | effect 0x5D | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:23da | 29 | tpov_0064:1db2 | 0.77 | effect 0x5E | EffectHandlers.CallMoreHandlers | read |  | W |
| tpov_006a:2437 | 23 | tpov_0064:1e06 | 0.65 | effect 0x5F | EffectHandlers.CallMoreHandlers | read |  | W |
| tpov_006a:247b | 48 | tpov_0064:1e42 | 1.00 | effect 0x61 | EffectHandlers.CallMoreHandlers, EffectHandlers.ConSaveBonus | same |  | W |
| tpov_006a:24f9 | 15 | tpov_0064:1eb8 | 1.00 | effect 0x62 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2530 | 61 | tpov_0064:1ee8 | 1.00 | effect 0x63 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:25e1 | 28 | tpov_0064:1f91 | 1.00 | effect 0x64 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2623 | 37 | tpov_0064:1fcc | 1.00 | effect 0x65 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:267d | 26 | tpov_0064:201e | 1.00 | effect 0x66 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:26c4 | 48 | tpov_0064:205d | 1.00 | effect 0x67 |  | same |  | W |
| tpov_006a:2749 | 10 | tpov_0064:20da | 1.00 | effect 0x68 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2764 | 42 | tpov_0064:20ee | 1.00 | magic resistance / caster-level check (handlers 105, 106) | EffectHandlers.CasterLevel, EffectHandlers.MagicResistance | same |  | W |
| tpov_006a:27cd | 8 | tpov_0064:214f | 1.00 | effect 0x69 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:27e2 | 8 | tpov_0064:215d | 1.00 | effect 0x6A | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:27f7 | 19 | tpov_0064:216b | 1.00 | effect 0x6B | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2822 | 12 | tpov_0064:218f | 1.00 | effect 0x6C | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:283e | 8 | tpov_0064:21a4 | 1.00 | effect 0x6D | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2853 | 12 | tpov_0064:21b2 | 1.00 | effect 0x6E | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2871 | 15 | tpov_0064:21c9 | 1.00 | effect 0x6F | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2899 | 12 | tpov_0064:21ea | 1.00 | effect 0x70 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:28b7 | 27 | tpov_0064:2201 | 1.00 | effect 0x71 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2904 | 12 | tpov_0064:2246 | 1.00 | effect 0x72 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2925 | 39 |  |  | effect 0x73; halves a weapon whose type byte 7 is 0 or 1 | EffectHandlers.More | alone | tpov_0064:2260 tests bit 0; the game's types have only 0, 1 and 128 there | W |
| tpov_006a:2992 | 22 | tpov_0064:22bf | 1.00 | effect 0x74 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:29d4 | 25 | tpov_0064:22f9 | 1.00 | effect 0x75 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2a1f | 12 | tpov_0064:233c | 1.00 | effect 0x76 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2a40 | 25 | tpov_0064:2356 | 1.00 | effect 0x77 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2a94 | 26 | tpov_0064:23a2 | 1.00 | effect 0x78 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2af0 | 113 | tpov_0064:23f6 | 0.92 | effect 0x79 | CombatMsg, EffectHandlers.CallHoldHandlers, EffectHandlers.AcidBreath | read |  | W |
| tpov_006a:2c31 | 51 | tpov_0064:2523 | 0.80 | effect 0x7A |  | read |  | W |
| tpov_006a:2cbe | 20 | tpov_0064:259d | 1.00 | effect 0x7B | EffectHandlers.CallHoldHandlers | same |  | W |
| tpov_006a:2cf8 | 19 | tpov_0064:25d0 | 1.00 | effect 0x7C | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2d23 | 23 | tpov_0064:25f4 | 1.00 | effect 0x7D | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_006a:2d6f | 92 |  |  | effect 0x7E; the paralysing gaze | EffectHandlers.CotabSpecials | alone |  | W |
| tpov_006a:2e63 | 15 | tpov_0064:2623 | 1.00 | effect 0x81 |  | same |  | W |
| tpov_006a:2e8a | 46 | tpov_0064:2643 | 1.00 | effect 0x82 |  | same |  | W |
| tpov_006a:2f22 | 50 | tpov_0064:26d3 | 0.91 | effect 0x93 | EffectHandlers.CallMoreHandlers | read |  | W |
| tpov_006a:2fa7 | 24 | tpov_0064:2750 | 1.00 | effect 0x85 |  | same |  | W |
| tpov_006a:2fda | 22 | tpov_0064:277c | 0.71 | effect 0x86 |  | read |  | W |
| tpov_006a:3025 | 12 | tpov_0064:27b5 | 1.00 | effect 0x87 |  | same |  | W |
| tpov_006a:305e | 72 | tpov_0064:27e0 | 1.00 | effect 0x89 |  | same |  | W |
| tpov_006a:3155 | 15 | tpov_0064:28d0 | 1.00 | effect 0x8A | EffectHandlers | same |  | W |
| tpov_006a:317b | 27 | tpov_0064:28ef | 1.00 | effect 0x8D |  | same |  | W |
| tpov_006a:31c5 | 20 | tpov_0064:2932 | 0.73 | effect 0x8E |  | read |  | W |
| tpov_006a:321c | 49 | tpov_0064:2975 | 0.91 | effect 0x8F |  | read |  | W |
| tpov_006a:32c8 | 75 | tpov_0064:2a19 | 0.77 | effect 0x91 | EffectHandlers.CallMoreHandlers | read |  | W |
| tpov_006a:3394 | 14 |  |  | effect 0x94; fire: 1d6 more | EffectHandlers.Gtsf | alone | new | W |
| tpov_006a:33ba | 28 |  |  | effect 0x97; double damage from a weapon by name | EffectHandlers.Gtsf | alone | new | W |
| tpov_006a:3410 | 37 |  |  | effect 0x98; half damage by the armour hit | EffectHandlers.Gtsf | alone | new | W |
| tpov_006a:348a | 28 |  |  | effect 0x99; double damage from a weapon by name | EffectHandlers.Gtsf | alone | new | W |
| tpov_006a:34eb | 91 |  |  | effect 0x9A; its hit charms | EffectHandlers.Gtsf | alone | new | W |
| tpov_006a:35e8 | 29 |  |  | effect 0x9D; +2 against creature type 3 | EffectHandlers.Gtsf | alone | new | W |
| tpov_006a:3658 | 38 |  |  | effect 0x9E; the last of its side gives up below 20 hit points | EffectHandlers.Gtsf | alone | new; counted in $4D03 | W |
| tpov_006a:36db | 49 |  |  | effect 0x9F; its hit brings disease | EffectHandlers.Gtsf | alone | new | W |
| tpov_006a:3769 | 15 |  |  | effect 0xA0; leaving, takes the hammer along | EffectHandlers.Gtsf | alone | new | W |
| tpov_006a:379d | 27 |  |  | effect 0xA1; wins back a hit point each round | EffectHandlers.Gtsf | alone | new | W |
| tpov_006a:37f8 | 624 |  |  | fills the handler table |  | alone | ids.txt | N |

## tpov_0097

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0097:0000 | 125 | tpov_008d:0000 | 0.44 | start of round (per creature) | PorTextCatalog, FightRules.FindRangedAmmo, FightRules.BeginRound | read |  | W |
| tpov_0097:0170 | 36 | tpov_008d:0124 | 1.00 | combat-format.md: Start of round | FightRules.CreatureMovement, MonsterAi.HighestEnemyMovement, FightMoves.Flee | same |  | W |
| tpov_0097:01e6 | 82 | tpov_008d:0192 | 0.90 | combat-format.md: Damage | FightRules.WeaponDamage | read |  | W |
| tpov_0097:0396 | 336 | tpov_008d:0318 | 0.79 | combat-format.md: What a hit does | CombatChooser.Say, CombatChooser.AttackMessage, CombatChooser.AttackEnd | read |  | W |
| tpov_0097:06ee | 87 | tpov_008d:065d | 0.95 | combat-format.md: Attacks | CombatChooser.GuardAttacking, FightSeams, Fight.GuardAttacking | same |  | W |
| tpov_0097:07e1 | 195 | tpov_008d:0748 | 0.98 | one-square move (cost, step) | CombatChooser.Stepped, FightMoves.MoveOne, FightSeams | same |  | W |
| tpov_0097:09f5 | 334 | tpov_008d:0954 | 0.57 | combat-format.md: Open `low` | FightMenu.Move, FightSeams, IFightMoves.IFightMap | read |  | W |
| tpov_0097:0da9 | 69 |  |  | the side a fleeing step leaves the arena by | Fight.GtsfFleeSide | alone | new | W |
| tpov_0097:0e8a | 96 | tpov_008d:0d1b | 0.37 | combat-format.md: Open `low` | CombatChooser.FleeMessage, CombatMsg, MonsterAi.MoveStep | read |  | W |
| tpov_0097:0f9e | 105 | tpov_008d:0dd4 | 0.72 | combat-format.md: Start of round | FightRules.RecalcAttacksLeft | read |  | W |
| tpov_0097:10e0 | 17 | tpov_008d:0f0d | 1.00 | combat-format.md: Start of round | FightRules.AttacksFromRate | same |  | W |
| tpov_0097:1118 | 184 | tpov_008d:0f3d | 0.55 | combat-menu.md: The player's combat menu, sweep attacks and turn undead (Pool of Radiance, DOS v1.3) | CombatMsg, MonsterAi.MoveAttack, IFightMoves.IFightMap | read |  | W |
| tpov_0097:1326 | 56 | tpov_008d:1143 | 0.81 | combat-menu.md: Combat record and DS cells used here | MonsterAi.CanTarget, FightMenu.TriggerTargetDefender, FightMenu.Targetable | read |  | W |
| tpov_0097:13d9 | 28 |  |  | class level that counts now | TurnUndead | alone | Curse's sum, in a routine of its own | W |
| tpov_0097:145f | 208 | tpov_008d:1228 | 0.68 | combat-format.md: Attacks | CombatMsg, MonsterAi.TryTurnUndead, FightMenu.SubRoutine | read |  | W |
| tpov_0097:1684 | 62 | tpov_008d:1433 | 0.93 | combat-menu.md: Turn undead , cleric) | MonsterAi.TryTurnUndead, TurnUndead.NextTarget | read |  | W |
| tpov_0097:1744 | 376 | tpov_008d:14eb | 0.48 | combat-format.md: Attacks | RollAttacks, Fight.MakeAttack, EffectHandlers.Recalculate | read |  | W |
| tpov_0097:1baf | 53 | tpov_008d:194d | 1.00 | combat-format.md: Attacks | MonsterAi.MoveAttack, Fight.NoteAttackDirection, FightMoves.GuardsAttack | same |  | W |
| tpov_0097:1c65 | 243 | tpov_008d:19db | 0.85 | combat-format.md: Attacks | CombatChooser.Say, CombatChooser.AttackStarting, MonsterAi.MoveAttack | read |  | W |
| tpov_0097:1f44 | 77 | tpov_008d:1ced | 0.92 | combat-format.md: Range penalty | FightRules.RangePenalty | read |  | W |
| tpov_0097:2047 | 207 | tpov_008d:1dfe | 0.35 | combat-ai.md: Items, spells, turning | FightSpells.Ai, FightSpells.MaxHp, FightSpells.CureTarget | read |  | W |
| tpov_0097:2294 | 175 | tpov_008d:201c | 0.75 | combat-menu.md: The player's aim for a spell | CombatChooser.AimItem, FightSpells.Ai, FightSpells.FindCureTarget | read |  | W |
| tpov_0097:24af | 514 | tpov_008d:2231 | 0.74 | combat-menu.md: The player's aim for a spell | FightSpells.Ai, FightSpells, FightSpells.SquareOf | read |  | W |
| tpov_0097:2a54 | 149 | tpov_008d:276d | 0.47 | AI: spell choice and cast | FightSpells.CombatCastStep, FightMenu.Cast, FightSpells.CastAuto, FightSpells.Castable, Co | read |  | W |
| tpov_0097:2bef | 73 | tpov_008d:28d7 | 0.46 | combat-format.md: Backstab | FightRules.IsBackstab | read |  | W |
| tpov_0097:2cdc | 226 | tpov_008d:29bc | 0.26 |  |  | read |  | W |
| tpov_0097:2f19 | 215 | tpov_008d:2bf1 | 0.86 | combat-menu.md: A missile | FlightAnimation.Missile, Fight.MissileFlight, Fight.MakeAttack | read |  | W |
| tpov_0097:3127 | 50 | tpov_008d:2e00 | 1.00 | combat-format.md: Enemy hit points | UpdateHostileHpPercent, Fight.EndOfRound, FightState.HostileHpPercent | same |  | W |
| tpov_0097:31be | 44 | tpov_008d:2e8f | 0.37 | combat-map.md: Moves (stub | MonsterAi.HighestEnemyMovement, FightMoves.Flee, FightMoves.HighestEnemyMovement | read |  | W |
| tpov_0097:3256 | 67 | tpov_008d:2f1f | 0.50 | combat-menu.md: Move | CombatMsg, IFightMenuChooser, FightMenu.CanAttack | read |  | W |
| tpov_0097:3366 | 179 | tpov_008d:3027 | 0.59 | combat-menu.md: Aim | CombatMsg, SpeedCommand.AimKey, AimView | read |  | W |
| tpov_0097:3529 | 132 | tpov_008d:31d8 | 0.85 | combat-menu.md: Target | FightMenu.AimAt, FightMenu.Manual, FightMenu.TargetAttack | read |  | W |
| tpov_0097:36e6 | 509 | tpov_008d:3395 | 0.38 | combat-menu.md: Manual | CombatMoveRequest.CombatCursorRequest, CombatChooser.ChooseManual, CombatMsg | read |  | W |
| tpov_0097:3c2e | 62 | tpov_008d:388f | 0.93 | combat-menu.md: Candidates | FightMenu.AimAt, IFightMap | read |  | W |
| tpov_0097:3cd9 | 147 | tpov_008d:3932 | 1.00 | combat-menu.md: Aim | FightMenu.Aim, FightMenu.AimAt, FightMenu.AimFlight | same |  | W |
| tpov_0097:3ed4 | 364 | tpov_008d:3b25 | 0.59 | combat-format.md: Attacks | CombatChooser.AimItem, FightSpells.UseItemNow, FightMenu.SubRoutine | read |  | W |
| tpov_0097:428f | 159 | tpov_008d:3e44 | 0.60 | combat-format.md: Attacks | FightSpells.AimAuto, MonsterAi.AcquireTarget, FightState.IgnoreObstacles | read |  | W |
| tpov_0097:4485 | 133 | tpov_008d:4032 | 0.40 | effect 0x39 |  | read |  | W |
| tpov_0097:45e2 | 105 |  |  | effect 0x9B; the constrictor's hold | EffectHandlers.Gtsf | alone | new | W |
| tpov_0097:46f1 | 38 | tpov_008d:4159 | 0.71 |  |  | read |  | W |
| tpov_0097:4760 | 63 | tpov_008d:41c1 | 0.80 |  |  | read |  | W |
| tpov_0097:4899 | 312 | tpov_008d:42f2 | 0.41 | effect 0x57 |  | read |  | W |
| tpov_0097:4bae | 215 | tpov_008d:45c6 | 0.53 | effect 0x8B, 0x90, 0x96, 0x9C | EffectHandlers.CallHoldHandlers, EffectHandlers.BloodDrain | read |  | W |
| tpov_0097:4e23 | 107 |  |  | effect 0x95; the vine's hold | EffectHandlers.Gtsf | alone | new | W |
| tpov_0097:4f40 | 96 | tpov_008d:480c | 0.65 | effect 0x60 | EffectHandlers.CallHoldHandlers | read |  | W |
| tpov_0097:5057 | 66 | tpov_008d:48d9 | 0.76 | Alt-X debugging switch | PorTextCatalog.Overlay, GameAction, CombatChooser.Notice, CombatMap.ClearIconSize (s51 dec | read |  | W |

## tpov_00a3

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00a3:0000 | 113 | tpov_0099:003c | 1.00 |  |  | same |  | W |
| tpov_00a3:0113 | 125 | tpov_0099:0148 | 1.00 | geo-format.md: Barriers (plane 3) | AreaLoop.DoorMenu, DoorMap.SetFace, DoorRules.Knock | same |  | W |
| tpov_00a3:0247 | 43 |  |  | does somebody have this class | DoorRules | alone | as Curse's test inside the door menu | W |
| tpov_00a3:02cd | 299 | tpov_0099:02f3 | 0.60 | door Bash | DoorRules, DoorRules.Bash | read |  | W |
| tpov_00a3:0598 | 81 | tpov_0099:05b6 | 0.51 | door Pick | DoorRules, DoorRules.Pick | read |  | W |
| tpov_00a3:066d | 25 | tpov_0099:0683 | 0.64 | geo-format.md: Door menu | DoorMember.SlotOf | read |  | W |
| tpov_00a3:06b8 | 33 | tpov_0099:06c6 | 1.00 | some party member has spell n memorised (door menu, via 0x16C76) | — | same |  | W |
| tpov_00a3:071a | 29 | tpov_0099:0720 | 0.31 | Knock on a door | AreaLoop | read | the spell waits for the next rest | W |
| tpov_00a3:0767 | 55 | tpov_0099:0765 | 1.00 | ecl-format.md: Forward key | StepAction.ForwardKeyAction, Attempt.PorEncounterData, AreaCommand | same |  | W |
| tpov_00a3:081d | 54 | tpov_0099:0813 | 0.68 | ecl-format.md: Steps, doors and script switches (program read s11) | GameClock, IAreaUi.AreaLoop, AreaLoop.Move | read |  | W |
| tpov_00a3:08be | 12 |  |  | debug switch: command line's flag |  | alone |  | N |
| tpov_00a3:0905 | 347 | tpov_0099:08df | 0.52 | command line of the area | AreaLoop | read | no Area on the overland; Move and debug keys not carried | W |
| tpov_00a3:0cb3 | 333 | tpov_0099:0b80 | 0.47 | party step / door menu / turn | RunVectorAction.StepAction, Attempt.PorEncounterData, ExploreScreen.Run | read |  | W |

## tpov_00a6

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00a6:0007 | 25 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:00ab | 286 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:0396 | 132 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:0542 | 204 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:0752 | 9 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:0789 | 70 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:0843 | 134 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:09fa | 247 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:0c8f | 215 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:0ea9 | 72 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:0f97 | 109 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:10a9 | 37 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:1169 | 168 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:135a | 113 |  |  | debug menu |  | alone |  | N |
| tpov_00a6:1486 | 151 |  |  | debug menu |  | alone |  | N |

## tpov_00a9

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00a9:0000 | 28 | tpov_00ed:10cc | 1.00 | Str of a byte | CampTime.TwoDigits | same |  | W |
| tpov_00a9:004c | 72 |  |  | map editor |  | alone |  | N |
| tpov_00a9:0100 | 68 |  |  | map editor |  | alone |  | N |
| tpov_00a9:01a6 | 156 |  |  | map editor |  | alone |  | N |
| tpov_00a9:0328 | 150 |  |  | map editor |  | alone |  | N |
| tpov_00a9:0495 | 35 |  |  | map editor |  | alone |  | N |
| tpov_00a9:0524 | 307 |  |  | map editor |  | alone |  | N |
| tpov_00a9:080f | 150 |  |  | map editor |  | alone |  | N |
| tpov_00a9:096a | 40 |  |  | map editor |  | alone |  | N |
| tpov_00a9:0a2f | 502 |  |  | map editor |  | alone |  | N |

## tpov_00ac

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00ac:0000 | 121 | tpov_009d:0032 | 0.97 | camp.md: The camp: rest, magic, save and alter (Pool of Radiance, DOS v1.3) | CampSpells, CampSpells.Check, CampSpells.PrepMinutes | same |  | W |
| tpov_00ac:0161 | 24 | tpov_009d:018b | 0.81 | camp.md: Magic menu | CampSpells, CampSpells.Check, CampSpells.ResetMemorise | read |  | W |
| tpov_00ac:01ac | 42 | tpov_009d:01ce | 0.33 | camp.md: Magic menu | CampSpells, CampSpells.Check, CampSpells.ResetScribe | read |  | W |
| tpov_00ac:022c | 23 | tpov_009d:0246 | 0.91 | camp.md: Camp menu | CampSpells, CampSpells.Check, CampSpells.ResetParty | read |  | W |
| tpov_00ac:0272 | 82 | tpov_009d:028e | 0.75 | camp.md: Magic menu | SpellLists.SlotBox, CampSpells, CampSpells.ResetParty | read |  | W |
| tpov_00ac:03b6 | 114 | tpov_009d:03a0 | 0.82 | camp.md: Check | CampContext.CastCheck, RestUi.Allowed, RestUi.CastMenu | read |  | W |
| tpov_00ac:04f3 | 77 | tpov_009d:04d5 | 0.95 | camp.md: View from the camp, shop, temple and loot menu | GameAction, CampContext.CastCheck, SpellLists.CampScreens | same |  | W |
| tpov_00ac:05fa | 212 | tpov_009d:05d4 | 0.34 | camp.md: Magic menu | ListRequest.SpellPageLayout, SpellLists.SlotBox, RestUi.SlotMessage | read |  | W |
| tpov_00ac:07f0 | 65 | tpov_009d:07c2 | 0.94 | camp.md: Camp menu | SpellLists.CampScreens, CampScreens.Camp, CampScreens.Save | read |  | W |
| tpov_00ac:08a5 | 57 | tpov_009d:086f | 0.81 | camp.md: Magic menu | CampSpells, CampSpells.ResetParty, CampSpells.Sort | read |  | W |
| tpov_00ac:0993 | 180 | tpov_009d:0955 | 0.71 |  |  | read |  | W |
| tpov_00ac:0bf7 | 283 | tpov_009d:0bab | 0.83 | camp.md: Scribe | SpellLists.CampScreens, RestUi.Scribe, CampSpells | read |  | W |
| tpov_00ac:0eec | 48 | tpov_009d:0e89 | 0.82 | Display list (0x187ED): append an entry (the text's first 40 bytes, flag +0x29) at the tail | RestUi.Display, CampSpells | read |  | W |
| tpov_00ac:10a5 | 502 | tpov_009d:103a | 0.76 | camp.md: Display | SpellPageLayout.CentredTitle, GameText._effectLabels, SpellLists.CampScreens | read |  | W |
| tpov_00ac:1548 | 84 | tpov_009d:14d5 | 0.76 | camp.md: Camp menu | SpellLists.CampScreens, RestUi.ClearMessages, RestUi.Magic | read |  | W |
| tpov_00ac:1612 | 104 | tpov_009d:158d | 1.00 | camp.md: Alter | RestUi.Order, CampParty, CampParty.MoveUp | same |  | W |
| tpov_00ac:1772 | 84 | tpov_009d:16e5 | 1.00 | camp.md: Alter | RestUi.Order, CampParty, CampParty.MoveDown | same |  | W |
| tpov_00ac:1899 | 32 |  |  | place of a member in the marching order |  | alone |  | N |
| tpov_00ac:18fd | 34 |  |  | moves a member to a place in the marching order | the camp's Order | alone | screen | W |
| tpov_00ac:19b9 | 137 | tpov_009d:1864 | 0.47 | camp.md: Order | SpellLists.CampScreens, RestUi.Order | read |  | W |
| tpov_00ac:1b9f | 136 | tpov_009d:19c9 | 0.77 | camp.md: Drop | SpellLists.CampScreens, RestUi.Drop, CampParty | read |  | W |
| tpov_00ac:1cf3 | 81 |  |  | the level (difficulty) menu's screen |  | alone | the levels are Curse's | N |
| tpov_00ac:1e33 | 146 | tpov_009d:1b7b | 0.45 | camp.md: Speed | SpellLists.CampScreens, RestUi.Speed, CampParty | read |  | W |
| tpov_00ac:1fce | 99 |  |  | Alter menu |  | alone | ours: the camp's pages | N |
| tpov_00ac:20c3 | 13 | tpov_009d:1f02 | 1.00 |  |  | same |  | W |
| tpov_00ac:20eb | 73 | tpov_009d:1f22 | 0.64 |  |  | read |  | W |
| tpov_00ac:21ae | 70 | tpov_009d:1fdd | 1.00 |  |  | same |  | W |
| tpov_00ac:2268 | 56 |  |  | camp menu's flags |  | alone |  | N |
| tpov_00ac:231c | 41 |  |  | camp menu's line |  | alone |  | N |
| tpov_00ac:2388 | 80 |  |  | FIX: is there anything to heal | GtsfCampFix | alone | gtsf-town.md | W |
| tpov_00ac:246d | 41 | tpov_009d:208f | 0.74 |  |  | read |  | W |
| tpov_00ac:250f | 109 |  |  | FIX: heals and rests | GtsfCampFix | alone | gtsf-town.md | W |
| tpov_00ac:264e | 160 | tpov_009d:20ed | 0.80 |  |  | read |  | W |
| tpov_00ac:2820 | 67 | tpov_009d:2280 | 0.92 |  |  | read |  | W |
| tpov_00ac:28fd | 124 | tpov_009d:2338 | 0.41 |  |  | read |  | W |
| tpov_00ac:2b28 | 369 | tpov_009d:242b | 0.47 | camp menu | PorProgram.CampMenu, VenueScreens, VenueScreens.TakeItems | read |  | W |

## tpov_00b0

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00b0:0000 | 36 | tpov_00a1:001e | 0.73 |  |  | read |  | W |
| tpov_00b0:0075 | 338 | tpov_00a1:008b | 0.25 |  |  | read |  | W |
| tpov_00b0:03e9 | 58 | tpov_00a1:0465 | 0.32 |  |  | read |  | W |
| tpov_00b0:04e8 | 182 | tpov_00a1:0655 | 0.25 | asks for the save disk |  | read |  | N |
| tpov_00b0:06ac | 78 |  |  | copies a picture's mask |  | alone |  | N |
| tpov_00b0:0798 | 183 | tpov_00a1:0a90 | 0.33 | combat icon: builds the record's icon in slot 0xBF through scratch slot 11 | CombatArt.Party, CombatScreen.Icon | read |  | W |
| tpov_00b0:09a0 | 63 |  |  | deletes a character's three files |  | alone |  | N |
| tpov_00b0:0b14 | 546 | tpov_00a1:0dfc | 0.28 | character save (roster file) | PorRoster, PorRoster.Save, HallTrainer.HallHooks | read |  | W |
| tpov_00b0:10ce | 108 | tpov_00a1:13ae | 0.70 |  |  | read |  | W |
| tpov_00b0:11db | 901 | tpov_00a1:14b3 | 0.71 |  |  | read |  | W |
| tpov_00b0:1c65 | 230 | tpov_00a1:1f35 | 0.33 |  |  | read |  | W |
| tpov_00b0:1fd6 | 1427 | tpov_00a1:22a0 | 0.58 | character load (roster file) | PorRoster, PorRoster.Load | read |  | W |
| tpov_00b0:2fbd | 268 | tpov_00a1:329c | 0.80 | monster loader (MON<d>CHA / ITM / SPC) | EncounterHost.LoadMonsterRecord | read |  | W |
| tpov_00b0:32a6 | 41 | tpov_00a1:357d | 0.89 |  |  | read |  | W |
| tpov_00b0:333b | 98 | tpov_00a1:360a | 0.96 | start-menu.md: 4. Add, Remove, Drop, View | PorParty.RefreshOnLoad, HallScreens.Run, CombatScreen.Icon | same |  | W |
| tpov_00b0:347a | 97 |  |  | copies a file |  | alone |  | N |
| tpov_00b0:35f6 | 607 | tpov_00a1:37b5 | 0.37 | game load (from the party menu) | PorTextCatalog, PorGame.LoadAtPartyMenu, PorGame.Loaded, PorGame.ReloadSavedMap (s48: a ha | read |  | W |
| tpov_00b0:3c45 | 64 | tpov_00a1:3dab | 1.00 |  |  | same |  | W |
| tpov_00b0:3e11 | 562 | tpov_00a1:3f5e | 0.52 | game save | PorSaveGame.Build, PorParty.Save, PorGame.UnstartedSave | read |  | W |

## tpov_00b6

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00b6:0000 | 76 | tpov_00a7:003c | 1.00 | free a creature record |  | same |  | N |
| tpov_00b6:0122 | 108 |  |  | start menu: party panel's keys |  | alone |  | N |
| tpov_00b6:026b | 17 |  |  | start menu: pick a member |  | alone |  | N |
| tpov_00b6:0296 | 27 |  |  | how many player characters | CotabStartMenu | alone | six at most | W |
| tpov_00b6:02ed | 22 |  |  | start menu: how many lines show |  | alone |  | N |
| tpov_00b6:03b9 | 447 | tpov_00a7:01cc | 0.32 | party menu / hall menu | PorTextCatalog, PorGame.LoadInMenu, PorGame.LoadInHall | read |  | W |
| tpov_00b6:092f | 2927 | tpov_00a7:0752 | 0.58 | Create: character creation | HallTrainer.HallHooks, ModifyRequest.PartyMenuFlow, PartyMenuFlow.Create | read |  | W |
| tpov_00b6:277f | 52 | tpov_00a7:24ee | 1.00 | effect handler 90 | EffectHandlers.CallMoreHandlers, EffectHandlers.ConSaveBonus | same |  | W |
| tpov_00b6:286a | 111 | tpov_00a7:25da | 0.38 | start-menu.md: Drop | HallTrainer.HallHooks, PartyMenuFlow.Drop, PartyMenuItem.PartyMenu | read |  | W |
| tpov_00b6:298a | 143 | tpov_00a7:26f2 | 0.51 |  |  | read |  | W |
| tpov_00b6:2ae6 | 32 |  |  | Modify: a letter of the name |  | alone |  | N |
| tpov_00b6:2b9a | 1331 | tpov_00a7:2830 | 0.25 | Modify | HallTrainer.HallHooks, IconRequest.ModifyRequest, ModifyRequest.PartyMenuFlow | read |  | W |
| tpov_00b6:39bf | 348 | tpov_00a7:3648 | 0.82 | start-menu.md: Add | HallTrainer.HallHooks, PartyMenuFlow.Add, PartyMenuItem.PartyMenu | read |  | W |
| tpov_00b6:3d6e | 104 | tpov_00a7:3a25 | 0.92 | start-menu.md: Remove | HallScreens.Run, HallTrainer.HallHooks, PartyMenuFlow.Remove | read |  | W |
| tpov_00b6:3ecd | 115 | tpov_00a7:3b7c | 0.63 | icon editor: preview draw (recoloured icon) | DrawIconPair | read |  | W |
| tpov_00b6:3fe2 | 202 | tpov_00a7:3c5b | 0.77 | icon recolour into slot 12 from the record | CombatArt | read |  | W |
| tpov_00b6:4270 | 722 | tpov_00a7:3ec6 | 0.42 | icon editor | Program, CharacterPageRequest.IconRequest, PartyMenuFlow.EditIcon | read |  | W |
| tpov_00b6:49a2 | 92 | tpov_00a7:45c1 | 1.00 | start-menu.md: 3. Create | CharacterModify.HpMinimum, CharacterCreation.Roll, CharacterCreation.ConHpBonus | same |  | W |
| tpov_00b6:4aa3 | 88 | tpov_00a7:46ba | 0.85 | start-menu.md: Modify | CharacterModify.HpMinimum | read |  | W |
| tpov_00b6:4b84 | 243 | tpov_00a7:4793 | 1.00 | start-menu.md: Modify | CharacterModify.HpMaximum | same |  | W |
| tpov_00b6:4dd9 | 98 | tpov_00a7:49e0 | 0.87 | start-menu.md: 3. Create | CharacterCreation.Roll, CharacterCreation.RollFirstLevelHp, Entry.HitDice | read |  | W |
| tpov_00b6:4f01 | 134 | tpov_00a7:4ae0 | 0.64 | training.md: Train Character | Entry.Train, Entry.Pay | read |  | W |
| tpov_00b6:5152 | 931 |  |  | training | CotabTraining | alone | Curse's and the class limits of 010f:1580 | W |

## tpov_00ba

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00ba:0089 | 560 |  |  | joystick set-up |  | alone |  | N |
| tpov_00ba:0734 | 454 |  |  | joystick set-up |  | alone |  | N |

## tpov_00bd

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00bd:0000 | 14 |  |  | ending |  | alone |  | N |
| tpov_00bd:03ab | 618 |  |  | the ending's pages | GtsfEnding | alone | gtsf-scripts.md; GtsfModuleTests | W |

## tpov_00c0

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00c0:0002 | 55 |  |  | pads a text on the left |  | alone |  | N |
| tpov_00c0:0094 | 55 |  |  | pads a text on the right |  | alone |  | N |
| tpov_00c0:0175 | 522 | tpov_00af:0081 | 0.59 | start-menu.md: 3. Create | PickRequest.SheetRequest, PartyMenuFlow.PortraitShown, PartyMenuFlow.View | read |  | W |
| tpov_00c0:0662 | 82 | tpov_00af:0596 | 0.39 | start-menu.md: 4. Add, Remove, Drop, View | ClientResources.Gender, CharacterView.Run, CharacterView.DropMoney | read |  | W |
| tpov_00c0:076e | 362 | tpov_00af:0697 | 0.26 | start-menu.md: After every key but Exit | CharacterView.Run, CharacterView.TradeMoney, CombatChooser.ChooseView | read |  | W |
| tpov_00c0:0ab9 | 135 | tpov_00af:09ae | 0.38 | start-menu.md: Modify | CombatSheet, CombatSheet.Build, DrawSheet | read |  | W |
| tpov_00c0:0cac | 330 | tpov_00af:0b70 | 0.37 | View menu (character page) | Program, GameAction, HallScreens.Run, SpellLists.ShowMemorised, PartyMenuFlow.View | read |  | W |
| tpov_00c0:1046 | 102 | tpov_00af:0ec1 | 0.79 | camp.md: View from the camp, shop, temple and loot menu | CharacterView, CharacterView.ProgramItems, CharacterView.SellOnPage | read |  | W |
| tpov_00c0:11fc | 653 | tpov_00af:1583 | 0.37 | View's Items page (Ready, Use, Trade, Drop, Halve, Join, Sell, Id) | Program, CombatChooser.Choose, SheetRequest.CharacterPageRequest, ItemCommands.Ready, Item | read |  | W |
| tpov_00c0:18d2 | 394 | tpov_00af:1b04 | 0.29 | an item's power when readied | CotabItemHandler | read | kind 0x0E (race) is not carried: no shipped item has it | W |
| tpov_00c0:1d42 | 200 | tpov_00af:1ed6 | 0.54 | Ready / unready an item (refusals: cursed, class, slot, hands; item handler 0x2AEEA) | CombatChooser.Attach, PartyMenuFlow.View, CharacterView, ItemCommands.Ready (s51: the slot | read |  | W |
| tpov_00c0:1f9f | 69 | tpov_00af:211c | 0.66 | camp.md: View from the camp, shop, temple and loot menu | PorTextCatalog.Overlay, CharacterView, CharacterView.TradeItem | read |  | W |
| tpov_00c0:2074 | 63 | tpov_00af:21d5 | 0.88 | camp.md: Halve | CharacterView, CharacterView.Halve, CombatMsg | read |  | W |
| tpov_00c0:212c | 154 | tpov_00af:2285 | 1.00 | camp.md: Halve | CharacterView, CharacterView.ProgramItems, FightItemScreens.Use | same |  | W |
| tpov_00c0:2327 | 264 | tpov_00af:2478 | 0.82 | camp.md: Magic menu | CombatMsg, TradeContext.UseItem, CombatChooser.ChooseScrollSpell | read |  | W |
| tpov_00c0:267e | 181 | tpov_00af:27c2 | 0.84 | camp.md: Sell and Id over the Items page | CharacterView.SellOnPage, TradeContext.TalkOverItemsPage, Draw | read |  | W |
| tpov_00c0:28ed | 193 | tpov_00af:2a29 | 0.81 | shop Id box | CharacterView.IdentifyOnPage, CharacterView.Identify, TradeContext.TalkOverItemsPage | read |  | W |
| tpov_00c0:2b08 | 284 | tpov_00af:2c3e | 0.50 |  |  | read |  | W |
| tpov_00c0:2e39 | 270 | tpov_00af:2f97 | 0.54 | start-menu.md: 4. Add, Remove, Drop, View | Program, SheetRequest.CharacterPageRequest, CharacterPageRequest.PickRows | read |  | W |
| tpov_00c0:30f1 | 45 | tpov_00af:324b | 1.00 | camp.md: View from the camp, shop, temple and loot menu | TradeRules.GiveItem, ShopRules.CanCarry, ShopRules.GiveCopy | same |  | W |
| tpov_00c0:317d | 84 | tpov_00af:32cf | 0.35 | party member selection (Home / End; any other key → the first member) | PartySelection.Select | read |  | W |
| tpov_00c0:3296 | 44 | tpov_00af:33ae | 0.88 | shop-format.md: Gold total | Money, Money.CharacterGold | read |  | W |
| tpov_00c0:336c | 157 | tpov_00af:347c | 0.77 | spell list window (type, action) | PorTextCatalog, HallScreens.Learn, CombatChooser.ChooseSpell | read |  | W |
| tpov_00c0:34e8 | 37 | tpov_00af:35f0 | 0.76 |  |  | read |  | W |
| tpov_00c0:3555 | 30 | tpov_00af:3655 | 0.85 |  |  | read |  | W |
| tpov_00c0:35df | 91 | tpov_00af:36d7 | 0.86 |  |  | read |  | W |
| tpov_00c0:36fc | 145 | tpov_00af:37ec | 0.83 |  |  | read |  | W |

## tpov_00c7

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00c7:0000 | 181 |  |  | rest: the time editor |  | alone |  | N |
| tpov_00c7:0225 | 69 | tpov_00b6:0317 | 0.77 | camp.md: Rest-time arithmetic | GameClock.Advance, GameClock.Normalise, CampState.CampTime | read |  | W |
| tpov_00c7:02de | 19 | tpov_00b6:03c8 | 0.81 | camp.md: Rest → | CampTime, CampState.CampTime, CampTime.Validate | read |  | W |
| tpov_00c7:0317 | 67 | tpov_00b6:03fa | 1.00 | camp.md: Rest → | PorGame, GameClock, GameClock.Advance | same |  | W |
| tpov_00c7:03c4 | 92 | tpov_00b6:049f | 0.73 | camp.md: Rest → | CampTime, CampState.CampTime, CampTime.Decrement | read |  | W |
| tpov_00c7:04b7 | 54 | tpov_00b6:058a | 0.41 | rest-time two-digit number text | CampTime.TwoDigits, CampScreens.RestUi.Two | read |  | W |
| tpov_00c7:054a | 110 | tpov_00b6:0615 | 0.40 | camp.md: Rest → | RestUi.Draw, CampTime.TwoDigits, ICampRestUi | read |  | W |
| tpov_00c7:0646 | 17 |  |  | rest: the time editor |  | alone |  | N |
| tpov_00c7:06c1 | 125 | tpov_00b6:0751 | 0.59 | camp.md: Rest-time menu | ChoiceRequest.LeftAnswer, RestUi.ChooseRestTime, ICampRestUi | read |  | W |
| tpov_00c7:07fa | 67 | tpov_00b6:08a1 | 0.54 | camp.md: Rest → | RestUi.PartyHealed, CampState.HealTicks, ICampRestUi | read |  | W |
| tpov_00c7:08c7 | 77 | tpov_00b6:0960 | 0.71 | a memorised spell is ready | CampSpells | read | only for a member in play | W |
| tpov_00c7:09b1 | 114 | tpov_00b6:0a22 | 0.84 | a scribed spell is ready | CampSpells | read | only for a member in play | W |
| tpov_00c7:0b04 | 39 |  |  | FIX: finishes every waiting spell | CampSpells | alone |  | W |
| tpov_00c7:0b73 | 68 | tpov_00b6:0b4d | 0.75 | camp.md: Rest → | CampState.PrepTimers, CampRest.Run, CampRest.PrepTick | read |  | W |
| tpov_00c7:0c31 | 66 | tpov_00b6:0c03 | 0.94 | camp.md: Rest → | CampRest.Run, CampRest.PrepBaseTick, CampSpells | read |  | W |
| tpov_00c7:0d25 | 199 | tpov_00b6:0cef | 0.58 | rest loop | TradeContext.HoldPositionLine, SpellLists.CampScreens, CampScreens.Save | read |  | W |

## tpov_00cb

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00cb:0000 | 66 |  |  | turns coins into the next higher kind | EclMoney | alone |  | W |
| tpov_00cb:00b2 | 12 | tpov_00ba:0019 | 1.00 | character-format.md: Strength code and carrying allowance (program read s12) | TradeRules.GiveCoins, Money, Money.CarryLimit | same |  | W |
| tpov_00cb:00da | 9 | tpov_00ba:0039 | 1.00 | camp.md: View from the camp, shop, temple and loot menu | FightItemScreens.DropCoins, TradeRules.GiveCoins, Money | same |  | W |
| tpov_00cb:00fb | 9 | tpov_00ba:0053 | 1.00 | camp.md: View from the camp, shop, temple and loot menu | TradeRules.GiveCoins, Money | same |  | W |
| tpov_00cb:011c | 42 | tpov_00ba:006d | 0.81 | camp.md: View from the camp, shop, temple and loot menu | CharacterView.SellOnPage, Money, Money.Overloaded | read |  | W |
| tpov_00cb:0196 | 51 | tpov_00ba:00c1 | 0.90 | shop-format.md: Gold total | Money, Money.PoolGoldTotal | read |  | W |
| tpov_00cb:0226 | 31 | tpov_00ba:0149 | 1.00 | shop-format.md: Paying | Money, Money.SetCharacterGold | same |  | W |
| tpov_00cb:0283 | 34 | tpov_00ba:019e | 0.84 | shop-format.md: Money | Money, Money.SetPoolGold | read |  | W |
| tpov_00cb:0309 | 53 | tpov_00ba:021c | 0.92 | shop-format.md: Add platinum | Money, Money.AddPlatinum | read |  | W |
| tpov_00cb:03a9 | 243 |  |  | asks for a number |  | alone |  | N |
| tpov_00cb:05de | 25 |  |  | asks for a number |  | alone |  | N |
| tpov_00cb:0632 | 80 | tpov_00ba:046b | 0.77 | camp.md: View from the camp, shop, temple and loot menu | CharacterView.TradeMoney, PartyMenuScreen.HandOver, TradeRules.GiveCoins | read |  | W |
| tpov_00cb:070d | 79 | tpov_00ba:0527 | 0.87 | combat-format.md: Loot menu | TradeContext.SubRoutine, CoinTexts.MoneyScreens, MoneyScreens.Pool | read |  | W |
| tpov_00cb:07ed | 43 |  |  | does a player character have any money | EclMoney | alone |  | W |
| tpov_00cb:0874 | 30 |  |  | how many player characters share | EclMoney | alone |  | W |
| tpov_00cb:08d6 | 382 | tpov_00ba:0659 | 0.91 | combat-format.md: Loot menu | TradeContext.SubRoutine, CoinTexts.MoneyScreens, MoneyScreens.Share | read |  | W |
| tpov_00cb:0c9e | 51 | tpov_00ba:0a19 | 0.66 | combat-menu.md: View / Use | CharacterView.DropMoney, FightItemScreens.DropMoney, FightItemScreens.DropCoins | read |  | W |
| tpov_00cb:0d33 | 87 | tpov_00ba:0aa0 | 0.69 | shop-format.md: Take | MoneyScreens.Take, IdentifyResult.TakeMaximum, IdentifyResult.Take | read |  | W |
| tpov_00cb:0e46 | 125 | tpov_00ba:0bab | 0.53 | coin row parser: the picked row's coin kind and its amount-question label | PartyMenuFlow.Coins, MoneyScreens.Take, CombatChooser.ChooseCoins | read |  | W |
| tpov_00cb:0fad | 241 | tpov_00ba:0d0a | 0.76 | combat-format.md: After combat | TradeContext.SubRoutine, CoinTexts.MoneyScreens, MoneyScreens.Take, MoneyScreens.TakeMaxim | read |  | W |
| tpov_00cb:1226 | 30 | tpov_00ba:0f7b | 0.81 | combat-format.md: After combat | TradeContext.PoolHasMoney, MoneyScreens.StayForMoney, VenueScreens.Shop | read |  | W |
| tpov_00cb:1282 | 25 | tpov_00ba:0fcf | 1.00 | item-format.md: Types 1–59, 73, 77, 93 | TreasureMaker.PlusRoll | same |  | W |
| tpov_00cb:12c2 | 781 | tpov_00ba:1007 | 0.48 | ecl-format.md: Encounters (program read 2026-11-17) | EncounterHost.ItemMaker, TreasureMaker | read |  | W |
| tpov_00cb:1beb | 821 | tpov_00ba:1928 | 0.37 | combat-format.md: Shop | TradeContext.SubRoutine, CoinTexts.MoneyScreens, MoneyScreens.Appraise | read |  | W |

## tpov_00d3

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00d3:0000 | 121 | tpov_00c2:001e | 0.86 |  |  | read |  | W |
| tpov_00d3:01fa | 193 | tpov_00c2:0211 | 0.30 | combat-menu.md: The combat screen (Client) | HallScreens.Learn, ListRequest.Spell, ListRequest.SpellPageLayout | read |  | W |
| tpov_00d3:03de | 165 | tpov_00c2:03ed | 0.90 | combat-menu.md: The combat screen (Client) | FightSpells.Castable, ListKind.ScrollList | read |  | W |
| tpov_00d3:05b2 | 289 | tpov_00c2:05b9 | 0.31 |  |  | read |  | W |
| tpov_00d3:08b2 | 75 | tpov_00c2:0912 | 0.73 | scroll spell list (readable items) | CampSpells.ScrollList, CampSpells.List | read |  | W |
| tpov_00d3:0991 | 44 | tpov_00c2:09f4 | 1.00 | scroll lists of modes 3 / 6: clears DS:477F / DS:4843, 0x27466 per readable item | CampSpells.List | same |  | W |
| tpov_00d3:0a22 | 41 |  |  | a scroll line's text |  | alone |  | N |
| tpov_00d3:0a8b | 347 | tpov_00c2:0a74 | 0.80 | combat-menu.md: The combat screen (Client) | FightSpells.Castable, FightSpells.MemorisedList, MonsterAi.CastSpell | read |  | W |
| tpov_00d3:0e3a | 69 | tpov_00c2:0de5 | 1.00 | combat-menu.md: Cast , from the menu with no spell) | FightSpells.AimAuto, FightSpells, FightSpells.Range | same |  | W |
| tpov_00d3:0eef | 99 | tpov_00c2:0e92 | 0.96 | spells-effects.md: Duration | FightSpells, FightSpells.Duration | same |  | W |
| tpov_00d3:0fe4 | 168 | tpov_00c2:0f7f | 0.42 | combat-menu.md: The combat screen (Client) | PorTextCatalog, FightSpells, FightSpells.Around | read |  | W |
| tpov_00d3:11ba | 101 | tpov_00c2:114d | 0.70 | spell 0 | MemberPick, RestUi.PickTarget, RestUi.UseItem, SpellGlobals.Ds6DB5 (s51: the remembered ta | read |  | W |
| tpov_00d3:1356 | 392 | tpov_00c2:12e1 | 0.68 | cast a spell (pick, aim, routine call) | CampCast.Run, FightSpells.CastNow, FightMenu.CastNow, LootRules.Detect (s51: the loot menu | read |  | W |
| tpov_00d3:1735 | 25 | tpov_00c2:1676 | 1.00 |  |  | same |  | W |
| tpov_00d3:177d | 26 | tpov_00c2:16b7 | 1.00 |  |  | same |  | W |
| tpov_00d3:17cf | 73 | tpov_00c2:1702 | 0.60 |  |  | read |  | W |
| tpov_00d3:18a4 | 356 | tpov_00c2:17cf | 0.62 |  |  | read |  | W |
| tpov_00d3:1c01 | 144 | tpov_00c2:1b24 | 0.40 | not in the PoR ledger | — | read |  | W |
| tpov_00d3:1d85 | 75 | tpov_00c2:1ca0 | 0.38 | spells-effects.md: Spells | FightSpells.CastOneSide, EffectTexts, EffectTexts.BySpell | read |  | W |
| tpov_00d3:1e4d | 18 | tpov_00c2:1d60 | 0.53 | spell 1 | FightSpells.Routine | read |  | W |
| tpov_00d3:1e86 | 19 | tpov_00c2:1d91 | 0.75 | spell 2 | FightSpells.Routine | read |  | W |
| tpov_00d3:1eb9 | 23 | tpov_00c2:1dbc | 1.00 | spell 3 | OutsideEffectMessages.Show, CombatChooser.SpellEvent, RestUi.WithCastMessages | same |  | W |
| tpov_00d3:1efc | 29 | tpov_00c2:1df8 | 0.85 | spell 4 | FightSpells.Routine | read |  | W |
| tpov_00d3:1f46 | 25 | tpov_00c2:3754 | 0.82 | spell 5, 11, 18, 22, 29, 77 | EffectTexts.BySpell, FightSpells.MoreRoutine | read |  | W |
| tpov_00d3:1f88 | 25 | tpov_00c2:4f4e | 0.68 | spell 6, 7, 16, 17, 52, 53, 54, 69 |  | read |  | W |
| tpov_00d3:1fcf | 25 | tpov_00c2:24a7 | 0.82 | spell 8 | FightSpells.Routine, EffectTexts.BySpell | read |  | W |
| tpov_00d3:2005 | 27 | tpov_00c2:1ee1 | 0.83 | spell 9 | FightSpells.Routine | read |  | W |
| tpov_00d3:205a | 100 | tpov_00c2:1f2e | 0.72 | spell 10 | FightSpells.Routine, FightSpells.CharmPerson, EffectTexts.BySpell | read |  | W |
| tpov_00d3:216f | 116 | tpov_00c2:2005 | 0.66 | spell 12 | FightSpells.Routine, FightSpells.Enlarge, FightSpells.Sleep | read |  | W |
| tpov_00d3:22ac | 65 | tpov_00c2:213a | 0.69 | spell 13 | FightSpells.Routine | read |  | W |
| tpov_00d3:2361 | 34 | tpov_00c2:21da | 0.77 | spell 14 | FightSpells.Routine, EffectTexts.BySpell | read |  | W |
| tpov_00d3:23b0 | 43 | tpov_00c2:2221 | 0.90 | spell 15 | FightSpells.Routine | read |  | W |
| tpov_00d3:241b | 25 |  |  | spell 19 |  | alone |  | W |
| tpov_00d3:2451 | 37 | tpov_00c2:22b2 | 0.88 | spell 20 | FightSpells.Routine | read |  | W |
| tpov_00d3:24ad | 122 | tpov_00c2:2306 | 0.64 | spell 21; not in the PoR ledger | — | read |  | W |
| tpov_00d3:25f3 | 35 | tpov_00c2:2444 | 0.78 | spell 23, 49, 94 |  | read |  | W |
| tpov_00d3:265e | 25 |  |  | spell 24 |  | alone |  | W |
| tpov_00d3:269f | 25 |  |  | spell 25 |  | alone |  | W |
| tpov_00d3:26e0 | 95 | tpov_00c2:2519 | 0.73 | spell 26 | FightSpells.Routine, FightSpells.SlowPoison, EffectTexts.BySpell | read |  | W |
| tpov_00d3:27d7 | 70 | tpov_00c2:25cd | 0.75 | spell 27 | FightSpells.Routine, FightSpells.SnakeCharm, EffectTexts.BySpell | read |  | W |
| tpov_00d3:289e | 36 | tpov_00c2:2681 | 0.88 | spell 28 | FightSpells.Routine | read |  | W |
| tpov_00d3:28f9 | 25 |  |  | spell 30, 50 |  | alone |  | W |
| tpov_00d3:293a | 25 |  |  | spell 31 |  | alone |  | W |
| tpov_00d3:297d | 39 | tpov_00c2:2748 | 0.81 | spell 32 | FightSpells.Routine, EffectTexts.BySpell | read |  | W |
| tpov_00d3:29e3 | 25 |  |  | spell 33 |  | alone |  | W |
| tpov_00d3:2a30 | 431 | tpov_00c2:27eb | 0.96 | spell 34 | FightSpells.MoreRoutine, FightSpells.StinkingCloud | same |  | W |
| tpov_00d3:2ea8 | 153 | tpov_00c2:2c5b | 0.72 | spell 35 | FightSpells.MoreRoutine, FightSpells.Strength | read |  | W |
| tpov_00d3:3058 | 137 | tpov_00c2:2e19 | 0.32 | spell 36, 90 | EffectTexts.BySpell, FightSpells.MoreRoutine, FightSpells.AnimateDead | read |  | W |
| tpov_00d3:320b | 25 | tpov_00c2:2fc4 | 0.82 | spell 37 | FightSpells.MoreRoutine | read |  | W |
| tpov_00d3:3259 | 25 | tpov_00c2:300a | 0.68 | spell 38 | EffectTexts.BySpell, FightSpells.MoreRoutine | read |  | W |
| tpov_00d3:328e | 63 | tpov_00c2:3037 | 0.76 | spells-effects.md: Spells | FightSpells.MoreRoutine, FightSpells.CureDisease, FightSpells.Spell58 | read |  | W |
| tpov_00d3:3345 | 9 | tpov_00c2:30dc | 1.00 | spell 39 | FightSpells.MoreRoutine | same |  | W |
| tpov_00d3:336a | 25 | tpov_00c2:30f9 | 0.82 | spell 40 | EffectTexts.BySpell, FightSpells.MoreRoutine | read |  | W |
| tpov_00d3:339f | 68 | tpov_00c2:3126 | 1.00 |  |  | same |  | W |
| tpov_00d3:3485 | 399 | tpov_00c2:31e4 | 0.67 | spell 41, 46 | FightSpells.MoreRoutine, FightSpells.DispelMagic | read |  | W |
| tpov_00d3:38db | 35 | tpov_00c2:359a | 0.69 | spell 42 | EffectTexts.BySpell, FightSpells.MoreRoutine | read |  | W |
| tpov_00d3:394e | 95 | tpov_00c2:3605 | 0.76 | spell 43, 89 | VenueScreens.Heal, FightSpells.MoreRoutine, FightSpells.RemoveCurse | read |  | W |
| tpov_00d3:3a7d | 25 |  |  | spell 44 |  | alone |  | W |
| tpov_00d3:3abe | 25 |  |  | spell 45 |  | alone |  | W |
| tpov_00d3:3b05 | 116 | tpov_00c2:3782 | 0.79 | spell 47, 64 | FightSpells.FireballRangeCell, FightSpells.MoreRoutine, FightSpells.Fireball | read |  | W |
| tpov_00d3:3c29 | 88 | tpov_00c2:387b | 0.34 | spells-effects.md: Spells | EffectTexts, EffectTexts.BySpell, FightSpells.OneSideRate | read |  | W |
| tpov_00d3:3d12 | 20 | tpov_00c2:395c | 0.76 | spell 48 | EffectTexts.BySpell, FightSpells.MoreRoutine | read |  | W |
| tpov_00d3:3d44 | 71 | tpov_00c2:3986 | 1.00 | spells-effects.md: Handlers 73–139 | FightSpells.BoltHit | same |  | W |
| tpov_00d3:3e0a | 263 | tpov_00c2:3a44 | 1.00 | combat-menu.md: The combat screen (Client) | Body.LineWalk, FlightAnimation.Bolt, FightSpells.Bolt | same |  | W |
| tpov_00d3:40a7 | 39 | tpov_00c2:3cd9 | 1.00 | spell 51 | FightSpells.MoreRoutine | same |  | W |
| tpov_00d3:4104 | 21 | tpov_00c2:3d2e | 0.78 | spell 55 | EffectTexts.BySpell, FightSpells.MoreRoutine | read |  | W |
| tpov_00d3:4146 | 158 | tpov_00c2:3d68 | 0.60 | spell 56 | FightSpells.MoreRoutine, FightSpells.RestorationResidueIndex | read |  | W |
| tpov_00d3:4312 | 32 | tpov_00c2:3f2c | 0.86 | spell 57 | EffectTexts.BySpell, FightSpells.MoreRoutine | read |  | W |
| tpov_00d3:435b | 25 | tpov_00c2:3f6d | 1.00 | spell 58 | FightSpells.MoreRoutine, FightSpells.Spell58 | same |  | W |
| tpov_00d3:43ac | 56 | tpov_00c2:3fb7 | 0.92 | spell 59 | FightSpells.MoreRoutine | read |  | W |
| tpov_00d3:4439 | 37 | tpov_00c2:403c | 1.00 | spell 60 | FightSpells.MoreRoutine | same |  | W |
| tpov_00d3:4490 | 25 |  |  | spell 61 |  | alone |  | W |
| tpov_00d3:44cf | 34 | tpov_00c2:57f1 | 0.87 | spell 62 |  | read |  | W |
| tpov_00d3:4531 | 25 |  |  | spell 63 |  | alone |  | W |
| tpov_00d3:4567 | 32 | tpov_00c2:414a | 0.86 | spell 65 | FightSpells.MoreRoutine | read |  | W |
| tpov_00d3:45aa | 31 | tpov_00c2:4185 | 0.86 | spell 66 |  | read |  | W |
| tpov_00d3:4607 | 97 | tpov_00c2:41da | 0.84 | spell 67 |  | read |  | W |
| tpov_00d3:470f | 48 | tpov_00c2:42d0 | 0.91 | spell 68 | EffectHandlers.CallMoreHandlers | read |  | W |
| tpov_00d3:47a1 | 64 | tpov_00c2:435a | 0.87 | spell 70 |  | read |  | W |
| tpov_00d3:483f | 25 | tpov_00c2:43f0 | 1.00 | spell 71 | EffectHandlers.CallHandler | same |  | W |
| tpov_00d3:4887 | 31 | tpov_00c2:4431 | 0.86 | spell 72 | EffectHandlers | read |  | W |
| tpov_00d3:48d7 | 50 | tpov_00c2:4479 | 0.83 | spell 73; geo-format.md: Overland view, move and entry (program read s19; Core `Overland`, Data `PorOverlandAr | Draw, AreaLoop.OverlandLayout | read |  | W |
| tpov_00d3:4940 | 29 | tpov_00c2:44da | 0.85 | spell 74 | EffectHandlers.CallHoldHandlers | read |  | W |
| tpov_00d3:4988 | 104 |  |  | spell 75; Raise Dead | FightSpells.CotabHigh | alone | also ends poison | W |
| tpov_00d3:4ac6 | 72 | tpov_00c2:45fd | 0.84 | spell 76 |  | read |  | W |
| tpov_00d3:4b8c | 72 | tpov_00c2:46bb | 0.80 | spell 78 |  | read |  | W |
| tpov_00d3:4c50 | 17 | tpov_00c2:4777 | 0.50 | spell 79 |  | read |  | W |
| tpov_00d3:4c85 | 25 |  |  | spell 80 |  | alone |  | W |
| tpov_00d3:4cc5 | 57 | tpov_00c2:47dc | 0.41 | spell 81 |  | read |  | W |
| tpov_00d3:4d5e | 79 | tpov_00c2:486d | 0.82 | spell 82 |  | read |  | W |
| tpov_00d3:4e2a | 181 | tpov_00c2:4931 | 0.66 | spell 83 |  | read |  | W |
| tpov_00d3:500e | 129 | tpov_00c2:4ae2 | 0.62 | spell 84 |  | read |  | W |
| tpov_00d3:519b | 194 | tpov_00c2:4c42 | 0.79 | spell 85 |  | read |  | W |
| tpov_00d3:5357 | 132 | tpov_00c2:4df6 | 0.91 | spell 86 |  | read |  | W |
| tpov_00d3:5474 | 29 | tpov_00c2:4f0b | 0.85 | spell 87 |  | read |  | W |
| tpov_00d3:54bf | 25 |  |  | spell 88 |  | alone |  | W |
| tpov_00d3:550e | 557 | tpov_00c2:4f95 | 0.52 | spell 91; not in the PoR ledger | — | read |  | W |
| tpov_00d3:5ad1 | 70 | tpov_00c2:5550 | 0.94 | spell 92 |  | read |  | W |
| tpov_00d3:5b7b | 70 | tpov_00c2:55f2 | 0.33 | spell 93 | EffectHandlers.CallHoldHandlers, EffectHandlers.FearAura | read |  | W |
| tpov_00d3:5c2f | 25 | tpov_00c2:56fa | 0.82 | spell 95 |  | read |  | W |
| tpov_00d3:5c65 | 25 |  |  | spell 96 |  | alone |  | W |
| tpov_00d3:5c9b | 25 |  |  | spell 97 |  | alone |  | W |
| tpov_00d3:5cd0 | 75 | tpov_00c2:5727 | 0.38 | spell 98 |  | read |  | W |
| tpov_00d3:5da2 | 34 |  |  | spell 99; the healing potion, 2d4 + 2 | FightSpells.CotabHigh | alone |  | W |
| tpov_00d3:5e01 | 158 | tpov_00c2:5a5d | 0.93 | effect handler 88 | PorTextCatalog, CombatMsg, EffectHandlers.CallHoldHandlers | read |  | W |
| tpov_00d3:5f9a | 117 | tpov_00c2:5bee | 0.81 | effect handler 84 | CombatMsg, EffectHandlers.CallHoldHandlers, EffectHandlers.CharmGaze | read |  | W |
| tpov_00d3:60dc | 173 | tpov_00c2:5d24 | 0.85 |  |  | read |  | W |
| tpov_00d3:62c4 | 145 | tpov_00c2:5f04 | 0.85 |  |  | read |  | W |
| tpov_00d3:6459 | 102 | tpov_00c2:6091 | 0.92 |  |  | read |  | W |
| tpov_00d3:6581 | 99 | tpov_00c2:61b1 | 0.92 |  |  | read |  | W |
| tpov_00d3:667c | 105 | tpov_00c2:62a4 | 0.82 |  |  | read |  | W |
| tpov_00d3:6792 | 29 | tpov_00c2:63b2 | 0.54 | combat-menu.md: View / Use | TradeContext.IsScroll, FightSpells.IsScroll, FightSpells.UseItemNow | read |  | W |
| tpov_00d3:67e9 | 42 | tpov_00c2:63ff | 1.00 | camp.md: Rest → | FightSpells.UseItemNow, FightSpells.SpendItem, FightSpells.RemoveScrollSpell | same |  | W |
| tpov_00d3:687f | 119 | tpov_00c2:648d | 0.71 | combat-menu.md: The combat screen (Client) | CombatMsg, CombatChooser.SayCast, RestUi.CastOne | read |  | W |
| tpov_00d3:6989 | 442 |  |  | fills the spell table |  | alone | ids.txt | N |

## tpov_00f4

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00f4:0019 | 93 | tpov_00e3:0014 | 0.60 | combat-menu.md: The combat screen (Client) | PorTextCatalog, CombatChooser.AttackEnd, CombatChooser.EffectMessage | read |  | W |
| tpov_00f4:012c | 26 | tpov_00e3:00c7 | 1.00 | camp.md: View from the camp, shop, temple and loot menu | PorTextCatalog, PartyMenuFlow.View, PartyMenuFlow.TextOverPageFramed | same |  | W |
| tpov_00f4:0176 | 79 |  |  | takes off every record of an effect under the lock | EffectHandlers.Gtsf | alone | new | W |
| tpov_00f4:0277 | 146 | tpov_00e3:010a | 0.86 | camp.md: Rest → | PorGame.OutsideEffects, CampScreens.Rest, IFightEffects | read |  | W |
| tpov_00f4:044d | 140 | tpov_00e3:027a | 0.85 | combat-format.md: The fight | InAuraRange, EffectHandlers.CharmGazeRangeResidue, EffectHandlers | read |  | W |
| tpov_00f4:05ef | 1147 | tpov_00e3:0414 | 0.93 | combat-format.md: The fight | BaseItemTable.IFightEffects, IFightEffects, FightRules.TriggerDamageAttacker | read |  | W |
| tpov_00f4:0fb9 | 97 | tpov_00e3:0d03 | 1.00 | effect handler 126 | EffectHandlers.CallMoreHandlers | same |  | W |
| tpov_00f4:1105 | 411 | tpov_00e3:0e47 | 0.77 | terrain effects (stinking cloud) after a step and at the end of round | IFightEffects, EndOfRoundCreature, FightMenu.Move | read |  | W |
| tpov_00f4:14c5 | 41 | tpov_00e3:11dd | 1.00 | combat-format.md: The fight | EclPartyRules.Hits | same |  | W |
| tpov_00f4:1535 | 83 | tpov_00e3:1245 | 0.77 | combat-format.md: The fight | FightRules.AttackRoll, FightSpells.Resolve | read |  | W |
| tpov_00f4:161d | 56 | tpov_00e3:12f1 | 1.00 | combat-format.md: The fight | EffectHandlers, EffectCells.SaveRoll, EffectHandlers.SavingThrow | same |  | W |
| tpov_00f4:16b5 | 29 | tpov_00e3:1381 | 1.00 | camp.md: Rest → | IFightGeometry.FightRules, FightRules.Dice, AiMessage.MonsterAi | same |  | W |
| tpov_00f4:1708 | 16 | tpov_00e3:13cc | 1.00 | combat-format.md: The fight | FightRules.WeaponDamage, EffectHandlers.CallMoreHandlers, EffectHandlers.DamageDiceRoll | same |  | W |
| tpov_00f4:1734 | 57 | tpov_00e3:13f0 | 1.00 | start-menu.md: 3. Create | EffectHandlers.PoisonAttack, EffectHandlers, EffectHandlers.FindEffect | same |  | W |
| tpov_00f4:17f3 | 74 | tpov_00e3:14a7 | 0.68 | combat-format.md: The fight | CombatChooser.FleeMessage, CombatMsg, CombatChooser.AiSays | read |  | W |
| tpov_00f4:18c7 | 25 | tpov_00e3:1573 | 1.00 | camp.md: Magic menu | FightRules.InvisibilityEffect, FightRules.AttackRoll, FightRules.RemoveInvisibility | same |  | W |
| tpov_00f4:1907 | 39 | tpov_00e3:15ab | 0.67 | combat-format.md: The fight | CombatChooser.AttackEnd, CombatChooser.EffectMessage, FightRules.DroppedEffects | read |  | W |
| tpov_00f4:1971 | 24 | tpov_00e3:160d | 0.62 | combat-format.md: The fight | MonsterAi.MoraleEffects | read |  | W |
| tpov_00f4:19b9 | 43 | tpov_00e3:164d | 0.36 | combat-format.md: The fight | VenueScreens.Heal, FightSpells.Routine, FightSpells.RemoveWithMessage | read |  | W |
| tpov_00f4:1a2e | 17 | tpov_00e3:16b0 | 1.00 | combat-format.md: The fight | EffectHandlers.StrengthCode | same |  | W |
| tpov_00f4:1a5f | 29 | tpov_00e3:16d9 | 1.00 | combat-format.md: The fight | EffectHandlers.StrengthFromCode | same |  | W |
| tpov_00f4:1ab5 | 28 | tpov_00e3:1728 | 0.88 |  |  | read |  | W |
| tpov_00f4:1b06 | 25 | tpov_00e3:1771 | 1.00 |  |  | same |  | W |
| tpov_00f4:1b5a | 105 | tpov_00e3:17be | 1.00 |  |  | same |  | W |
| tpov_00f4:1c7c | 585 | tpov_00e3:18d9 | 1.00 |  |  | same |  | W |
| tpov_00f4:2365 | 309 | tpov_00e3:1fba | 0.78 | combat-format.md: The fight | CombatChooser.AttackMade, CombatChooser.EffectMessage, CombatMsg | read |  | W |
| tpov_00f4:269f | 87 | tpov_00e3:22e1 | 0.58 | camp.md: Magic menu | PorTextCatalog, CombatChooser.AttackMade, CombatChooser.EffectMessage | read |  | W |
| tpov_00f4:279b | 71 | tpov_00e3:23d5 | 0.88 | camp.md: Heal | CampScreens.Rest, FightSpells.Routine, EffectHandlers.CallHandler | read |  | W |
| tpov_00f4:2895 | 94 | tpov_00e3:24c7 | 0.70 | combat-format.md: The fight | PorTextCatalog, OutsideEffectMessages.Show, CombatMsg | read |  | W |

## tpov_00fe

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_00fe:0000 | 82 |  |  | party panel |  | alone |  | N |
| tpov_00fe:00e4 | 179 | tpov_00ed:0023 | 0.76 | stat recalculation: weapon (THAC0, Dex missile adjustment) | StatRecalc, StatRecalc.Weapon | read |  | W |
| tpov_00fe:02ee | 44 | tpov_00ed:021e | 0.85 | stat recalculation: armour movement | StatRecalc, StatRecalc.ArmourMove | read |  | W |
| tpov_00fe:037e | 104 | tpov_00ed:02a6 | 0.88 | stat recalculation: AC from readied items | StatRecalc, StatRecalc.AcItem | read |  | W |
| tpov_00fe:04a6 | 52 | tpov_00ed:03c4 | 1.00 | stat recalculation: encumbrance | StatRecalc, StatRecalc.Encumbrance | same |  | W |
| tpov_00fe:0570 | 325 | tpov_00ed:0466 | 0.86 | item name (cached name build) | CharacterView.Ready, CharacterView.DropOnPage, TradeContext.StoredItemName | read |  | W |
| tpov_00fe:08c5 | 138 | tpov_00ed:0798 | 0.61 | party list redraw | HallPicture, HallScreens.Run, ClientPlayer.DrawInterface | read |  | W |
| tpov_00fe:0a24 | 57 | tpov_00ed:0933 | 0.80 | party list: name / AC column colour | CombatScreen.DrawPanel, FramePiece.PartyList | read |  | W |
| tpov_00fe:0ab8 | 70 |  |  | party panel: armour class |  | alone |  | N |
| tpov_00fe:0b5d | 34 | tpov_00ed:09ba | 0.87 | party list: HP number colour | CombatScreen.DrawPanel, FramePiece.PartyList | read |  | W |
| tpov_00fe:0bc3 | 68 |  |  | party panel: hit points |  | alone |  | N |
| tpov_00fe:0c63 | 102 |  |  | party panel: one line |  | alone |  | N |
| tpov_00fe:0d7b | 62 |  |  | party panel: the effect's word |  | alone |  | N |
| tpov_00fe:0e3b | 221 | tpov_00ed:0a2d | 0.67 | creature icon and status panel redraw | PorTextCatalog.Image, CombatView.ShownLines, CombatView.ShowLines | read |  | W |
| tpov_00fe:1034 | 28 | tpov_00ed:0bdb | 1.00 | creature is helpless (status / effects) | CombatScreen.DrawPanel, FightRules.HelplessEffects, FightRules.IsHelpless | same |  | W |
| tpov_00fe:1081 | 391 | tpov_00ed:0c20 | 0.76 | stat recalculation | ClientResources.ItemTypes, CharacterView.Run, CharacterView.Items | read |  | W |
| tpov_00fe:1537 | 28 |  |  | number to text |  | alone |  | N |
| tpov_00fe:157b | 27 | tpov_00ed:1108 | 1.00 | number to text (Str of an unsigned word) | EclVm.Execute | same |  | W |
| tpov_00fe:15bd | 25 | tpov_00ed:1142 | 1.00 | Str of a long integer (no drawing) | — | same |  | W |
| tpov_00fe:15fe | 54 | tpov_00ed:117b | 1.00 | AC from Dexterity | StatRecalc, StatRecalc.DexAc | same |  | W |
| tpov_00fe:1688 | 54 | tpov_00ed:11fd | 1.00 | Dexterity adjustment (initiative, missile) | FightRules.DexAdjust, StatRecalc, StatRecalc.Weapon | same |  | W |
| tpov_00fe:1712 | 62 | tpov_00ed:127f | 1.00 | strength code for the carrying allowance | Carrying, Carrying.StrengthCode | same |  | W |
| tpov_00fe:17b2 | 67 | tpov_00ed:1317 | 1.00 | Strength to-hit bonus | StatRecalc, StatRecalc.StrHit | same |  | W |
| tpov_00fe:185d | 54 | tpov_00ed:13ba | 1.00 | Strength damage bonus | StatRecalc, StatRecalc.StrDamage | same |  | W |
| tpov_00fe:18eb | 89 | tpov_00ed:1440 | 1.00 | carrying allowance by strength code | Carrying, Carrying.AllowanceForCode, Carrying.StrengthAllowance | same |  | W |
| tpov_00fe:19d3 | 27 | tpov_00ed:1520 | 0.40 | remove a memorised spell | FightRules.ApplyAttackDamage, FightSpells, FightSpells.RemoveSpell | read |  | W |
| tpov_00fe:1a22 | 59 | tpov_00ed:159c | 0.63 | unlink and free an item | CharacterView.DropOnPage, DropSpentWeapon, FightSpells.UseItemNow | read |  | W |
| tpov_00fe:1add | 59 | tpov_00ed:1690 | 0.83 | append an item copy to a character | TradeRules.GiveItem, EffectHandlers.SpiritualHammer | read |  | W |
| tpov_00fe:1b94 | 11 |  |  | frees an item's record |  | alone |  | N |
| tpov_00fe:1bb1 | 46 | tpov_00ed:172c | 0.81 | row-24 message | HallPicture.HallState, HallScreens.Password, CombatView.KeptList | read |  | W |
| tpov_00fe:1c15 | 109 | tpov_00ed:1788 | 0.96 | combat / status message line | FightSpells.CombatCastStep | same |  | W |
| tpov_00fe:1d04 | 25 | tpov_00ed:186f | 0.86 | clear the message window | CombatChooser.Attach, CombatChooser.PrintCreatureMessage, CombatChooser.ClearMessageWindow | read |  | W |
| tpov_00fe:1d3e | 61 | tpov_00ed:18a2 | 0.81 | character name in its colour (in play, hostile) | CombatChooser.NameColour, CharacterView.LetGoOnPage | read |  | W |
| tpov_00fe:1ddc | 172 | tpov_00ed:1924 | 0.54 | draw an icon at a cell (picture, slot, mirror) | FlightAnimation, FlightAnimation.SpellBlock, FlightAnimation.AimCursor | read |  | W |
| tpov_00fe:1f9d | 44 | tpov_00ed:1a59 | 1.00 | hit / effect icon flash with delays | CombatChooser.ShowHit, FightSpells.CastNow, FightSpells.HoldPerson | same |  | W |
| tpov_00fe:1fef | 596 | tpov_00ed:1aa4 | 1.00 | moving icon (flight path) | CombatView.Flying, CombatChooser.FlightPathMax, CombatChooser.Flight | same |  | W |
| tpov_00fe:26dd | 162 | tpov_00ed:218a | 0.92 | effect message (text and pause) | PorTextCatalog, CombatChooser.EffectMessage, CombatChooser.EffectTextMessage | read |  | W |
| tpov_00fe:28a0 | 37 | tpov_00ed:2345 | 1.00 | find a creature's effect record by id | MonsterAi.CrossingEffects, EffectHandlers.CharmGaze, EffectHandlers.TriggerEffect | same |  | W |
| tpov_00fe:2938 | 80 | tpov_00ed:23d5 | 0.79 | what a hit does (HP, status) | ClientPlayer.DamageApplied, FightRules.InflictDamage, EffectHandlers.NonWeaponDamage | read |  | W |
| tpov_00fe:2a62 | 47 | tpov_00ed:24f7 | 0.50 | healed-amount message | PorTextCatalog.Image, CombatChooser.HealedWords, CombatChooser.EffectMessage | read |  | W |
| tpov_00fe:2ad7 | 13 | tpov_00ed:2564 | 1.00 | opposite side test (attack-ally check) | FightSpells.AimAuto, FightSpells.EnemiesBeside, FightSpells.Routine | same |  | W |
| tpov_00fe:2b03 | 114 | tpov_00ed:25e0 | 0.82 | count enemies within range | FightSpells.CastOneSide, FightSpells.EnemiesBeside, MonsterAi.EnemiesWithin | read |  | W |
| tpov_00fe:2c33 | 81 | tpov_00ed:2708 | 0.79 | distance between two creatures | NoFightEffects.IFightGeometry, IFightGeometry, FightRules.RangePenalty | read |  | W |
| tpov_00fe:2d17 | 20 | tpov_00ed:27e4 | 1.00 | end a creature's actions | FightRules.EndActions, FightSpells.ContinueCastingAuto, FightSpells.UseItemNow | same |  | W |
| tpov_00fe:2d6e | 24 | tpov_00ed:2833 | 0.81 | Guard | PorTextCatalog.Image, CombatChooser.Attach, MonsterAi.FinishRound | read |  | W |
| tpov_00fe:2db2 | 149 | tpov_00ed:286f | 1.00 | spell table entry (DS:31FA + 16·id) | PorSpellData.Spells, FightSpells, FightSpells.CasterLevel | same |  | W |
| tpov_00fe:2f74 | 107 | tpov_00ed:2a29 | 0.66 | screen redraw by case (hall, camp, loot, shop pictures and boxes) | ClientPlayer, ExploreScreen | read |  | W |
| tpov_00fe:30ad | 268 | tpov_00ed:2b66 | 0.30 | position line | ClientPlayer.DrawInterface, PositionLineDrawn, ShownStatusLine | read |  | W |
| tpov_00fe:333f | 30 | tpov_00ed:2dc0 | 0.71 | screen clear | CombatChooser.Notice, FightSpells.CombatCastStep, FightMenu.Cast | read |  | W |
| tpov_00fe:33c9 | 254 | tpov_00ed:2e23 | 0.36 | ask whom (member pick prompt) | PorTextCatalog.Image, MemberPick, MemberPick.Run | read |  | W |
| tpov_00fe:36b3 | 23 | tpov_00ed:2fe4 | 0.70 | has a ranged weapon | FightRules.HasRangedWeapon | read |  | W |
| tpov_00fe:36ff | 27 | tpov_00ed:3027 | 0.75 | has a throwable weapon | FightRules.HasThrowableWeapon, DropSpentWeapon | read |  | W |
| tpov_00fe:374d | 72 | tpov_00ed:306c | 0.27 | find ranged ammunition | FightRules.FindRangedAmmo, FightRules.RecalcAttacksLeft, FightMenu.TargetOffered | read |  | W |
| tpov_00fe:382e | 110 | tpov_00ed:3138 | 1.00 | race level limit | FightKit.WireLevels, EffectHandlers.RaceLevelLimit, LevelStatsTables.LevelStats | same |  | W |
| tpov_00fe:397d | 70 | tpov_00ed:327f | 1.00 |  |  | same |  | W |
| tpov_00fe:3a65 | 58 |  |  | bandage the first who is dying | FightMenu.Bandage | alone | Curse's body (tpov_00ed:335f) | W |
| tpov_00fe:3b1c | 12 |  |  | sets two callbacks |  | alone |  | N |

## tpov_010f

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_010f:0000 | 353 | tpov_00fe:000f | 0.98 | level stats (hit dice, saves, slots) | ExperienceClass.LevelStatsDocument, PorParty.RefreshOnLoad, PorGame | same |  | W |
| tpov_010f:03bf | 248 | tpov_00fe:03c6 | 0.96 |  |  | same |  | W |
| tpov_010f:068b | 123 | tpov_00fe:0686 | 0.36 | start-menu.md: 3. Create | CharacterModify.Lower, CharacterCreation.Roll, LevelStats.Apply | read |  | W |
| tpov_010f:0808 | 290 | tpov_00fe:07fb | 0.94 | start-menu.md: 3. Create | PorSpellData.LevelTables, CharacterCreation.PickClass, LevelStats.Apply | read |  | W |
| tpov_010f:0b01 | 224 | tpov_00fe:0aea | 0.60 | start-menu.md: 3. Create | PorSpellData.LevelTables, CharacterCreation.PickClass, LevelStats.Apply | read |  | W |
| tpov_010f:0d5d | 144 | tpov_00fe:0d3e | 1.00 |  |  | same |  | W |
| tpov_010f:0f14 | 387 | tpov_00fe:0eed | 0.51 | a human changes class | CotabTraining | read | refused with a line; clears 0x51 slots | W |
| tpov_010f:131e | 33 | tpov_00fe:12aa | 1.00 |  |  | same |  | W |
| tpov_010f:1382 | 33 | tpov_00fe:1306 | 1.00 |  |  | same |  | W |
| tpov_010f:13e6 | 29 | tpov_00fe:1362 | 1.00 |  |  | same |  | W |
| tpov_010f:143e | 13 | tpov_00fe:13b2 | 1.00 |  |  | same |  | W |
| tpov_010f:1465 | 17 | tpov_00fe:13d1 | 1.00 |  |  | same |  | W |
| tpov_010f:1496 | 29 |  |  | class level that counts now | EclMemory.CotabSecondClassActive | alone |  | W |
| tpov_010f:14e9 | 55 |  |  | no caller |  | alone |  | N |
| tpov_010f:1580 | 16 |  |  | the class's highest level | CotabTraining | alone | 6, 6, 8, 8, 7, 6, 8, 8 | W |

## tpov_0116

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0116:0000 | 206 |  |  | text and menus |  | alone |  | N |
| tpov_0116:01ff | 38 | tpov_0104:000f | 1.00 | list window: entry k of a list | ListWindowRoutine | same |  | W |
| tpov_0116:026e | 25 | tpov_0104:0076 | 1.00 | list window: the list's length | ListWindowRoutine | same |  | W |
| tpov_0116:02ba | 30 |  |  | text and menus |  | alone |  | N |
| tpov_0116:0335 | 97 |  |  | text and menus |  | alone |  | N |
| tpov_0116:0462 | 191 |  |  | text and menus |  | alone |  | N |
| tpov_0116:0647 | 21 |  |  | text and menus |  | alone |  | N |
| tpov_0116:06ae | 40 |  |  | text and menus |  | alone |  | N |
| tpov_0116:0721 | 125 |  |  | text and menus |  | alone |  | N |
| tpov_0116:08eb | 20 |  |  | text and menus |  | alone |  | N |
| tpov_0116:092b | 47 |  |  | text and menus |  | alone |  | N |
| tpov_0116:09af | 137 |  |  | text and menus |  | alone |  | N |
| tpov_0116:0b33 | 49 |  |  | text and menus |  | alone |  | N |
| tpov_0116:0bd7 | 25 |  |  | text and menus |  | alone |  | N |
| tpov_0116:0c1a | 59 |  |  | text and menus |  | alone |  | N |
| tpov_0116:0cbb | 60 |  |  | text and menus |  | alone |  | N |
| tpov_0116:0d79 | 16 |  |  | text and menus |  | alone |  | N |
| tpov_0116:0dac | 109 |  |  | text and menus |  | alone |  | N |
| tpov_0116:0ef1 | 25 |  |  | text and menus |  | alone |  | N |
| tpov_0116:0f53 | 47 |  |  | text and menus |  | alone |  | N |
| tpov_0116:0ff9 | 59 |  |  | text and menus |  | alone |  | N |
| tpov_0116:10b7 | 18 |  |  | text and menus |  | alone |  | N |
| tpov_0116:10f1 | 18 |  |  | text and menus |  | alone |  | N |
| tpov_0116:112b | 36 |  |  | text and menus |  | alone |  | N |
| tpov_0116:1206 | 488 |  |  | text and menus |  | alone |  | N |
| tpov_0116:1777 | 13 | tpov_0104:07ee | 1.00 | start-menu.md: 1a. The introduction | CombatView.Row24Writes, CombatChooser.Attach, CombatChooser.BattleBegins | same |  | W |
| tpov_0116:1794 | 52 | tpov_0104:0804 | 1.00 | list window: last label at or above k (result unused by 0x2D073) | ListWindowRoutine | same |  | W |
| tpov_0116:182f | 139 | tpov_0104:0897 | 0.67 | list window: the rows from the top | ListWindowRoutine, Draw.DrawRows | read |  | W |
| tpov_0116:19a7 | 31 | tpov_0104:09d3 | 1.00 | list window: first non-space index | ListWindowRoutine, Draw.Trimmed | same |  | W |
| tpov_0116:19fb | 29 | tpov_0104:0a1f | 1.00 | list window: last non-space index | ListWindowRoutine, Draw.Trimmed | same |  | W |
| tpov_0116:1a49 | 70 | tpov_0104:0a65 | 0.93 | list window: the highlighted row | ListWindowRoutine, Draw.DrawLit | read |  | W |
| tpov_0116:1aef | 109 | tpov_0104:0b07 | 0.92 | list window: the row unlit | ListWindowRoutine, Draw.DrawLit | read |  | W |
| tpov_0116:1bf0 | 124 | tpov_0104:0c08 | 0.64 | combat-menu.md: The combat screen (Client) | SpellPageLayout.ListPaging, ListWindowRoutine, ListPage.Step | read |  | W |
| tpov_0116:1d65 | 49 | tpov_0104:0d38 | 0.59 | combat-menu.md: The combat screen (Client) | MenuHighlight.ListEntered, MenuHighlight.ListPaged, ListWindowRoutine | read |  | W |
| tpov_0116:1dff | 68 | tpov_0104:0dca | 0.69 | combat-menu.md: The combat screen (Client) | SpellPageLayout.ListPaging, ListWindowRoutine, ExploreScreen.ListAnswer | read |  | W |
| tpov_0116:1edc | 430 | tpov_0104:0e9f | 0.36 | vertical list / item list window | PartyMenuRequest.PickRequest, SheetRequest.CharacterPageRequest, PartyMenuFlow.Pick | read |  | W |
| tpov_0116:2371 | 53 | tpov_0104:11e4 | 0.57 | yes / no question | HallTrainer.YesNo, CombatChooser.YesNo | read |  | W |
| tpov_0116:2407 | 55 |  |  | text and menus |  | alone |  | N |
| tpov_0116:2481 | 58 | tpov_0104:1253 | 1.00 | builds a linked list of N records of 0x2E bytes (GetMem each, next pointer at +0x2A; read s151) | — | same |  | W |
| tpov_0116:253c | 29 | tpov_0104:1306 | 1.00 | camp.md: Magic menu | — | same |  | W |

## tpov_011b

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_011b:0000 | 21 | tpov_010d:0014 | 1.00 | view3d.md: Backdrop | BackdropRule.Horizon1 | same |  | W |
| tpov_011b:003c | 21 | tpov_010d:0048 | 1.00 | view3d.md: Backdrop | BackdropRule.Horizon2 | same |  | W |
| tpov_011b:0078 | 25 | tpov_010d:007c | 1.00 | view3d.md: Backdrop | BackdropRule.Ground | same |  | W |
| tpov_011b:00be | 78 | tpov_010d:00ba | 0.73 | 3D view / overland redraw (window, backdrop, marker) | ClientPlayer.DrawInterface, ClientPlayer.SwitchRedrawn | read |  | W |

## tpov_011e

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_011e:0000 | 50 | tpov_0110:000a | 0.85 | picture frame draw | — | read |  | W |
| tpov_011e:0095 | 29 | tpov_0110:008d | 0.46 | wrapper over tpov_0110:000a (picture number as given, first argument 0; read s151) | — | read |  | W |
| tpov_011e:00e8 | 30 | tpov_0110:00ad | 0.49 | wrapper over tpov_0110:000a (picture number + 5, first argument 0; read s151) | — | read |  | W |
| tpov_011e:0166 | 470 |  |  | pictures |  | alone |  | N |
| tpov_011e:060a | 41 | tpov_0110:0556 | 1.00 | picture free (frame table) | ViewPictures.DrawSprite | same |  | W |
| tpov_011e:067b | 14 |  |  | pictures |  | alone |  | N |
| tpov_011e:06be | 106 | tpov_0110:05d8 | 0.51 | combat-format.md: Shop | — | read |  | W |
| tpov_011e:07b7 | 35 | tpov_0110:06dc | 1.00 | combat-format.md: Shop | — | same |  | W |
| tpov_011e:082f | 75 | tpov_0110:074d | 0.90 | sprite renderer (encounter close-up frame) | ViewPictures.DrawSprite | read |  | W |
| tpov_011e:08fb | 44 |  |  | pictures |  | alone |  | N |

## tpov_0123

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0123:0000 | 31 |  |  | the passage ahead in $4CF6 | AreaLoop | alone | new; 0 = no step | W |
| tpov_0123:0049 | 138 |  |  | the overland's 11 by 11 tiles | the overland view | alone | new; gtsf-art.md | W |
| tpov_0123:01a0 | 248 | tpov_0116:000f | 0.71 | area map draw | — | read |  | W |
| tpov_0123:03eb | 12 | tpov_0116:0165 | 1.00 | view colours: backdrop bytes DS:6A60–6A63 | Program, GameClock.BackdropRule | same |  | W |
| tpov_0123:0411 | 250 | tpov_0116:0184 | 0.85 | 3D view: backdrop (sky / ground colours DS:6A60–6A63) | — | read |  | W |
| tpov_0123:06a3 | 132 | tpov_0116:0434 | 0.55 | 3D view: DrawWallPiece | — | read |  | W |
| tpov_0123:07f1 | 18 | tpov_0116:0542 | 1.00 | range test: both arguments in 0..15, the view grid (read s151; `EncounterRules.ViewDistance`) | EncounterRules.ViewDistance | same |  | W |
| tpov_0123:082a | 123 | tpov_0116:0573 | 0.93 | combat-map.md: The wall between two squares | AreaMap, ArenaBuilder.WallBetween, DoorMap.FaceBarrier | read |  | W |
| tpov_0123:0966 | 103 | tpov_0116:06a2 | 0.96 | combat-format.md: CALL ids (handler | AreaLoop.ViewDrawn, AreaMap, EncounterHost.Call | same |  | W |
| tpov_0123:0a6a | 44 | tpov_0116:07a5 | 0.90 | combat-format.md: CALL ids (handler | AreaLoop.EventHere, AreaMap, EncounterHost.StepForward | read |  | W |
| tpov_0123:0ae6 | 855 | tpov_0116:0820 | 0.28 | 3D view draw (Draw3DView) | ExploreScreen, AreaLoop.ViewDrawn | read |  | W |
| tpov_0123:133f | 296 | tpov_0116:1025 | 0.37 | wall-set loader (WALLDEF<d>) | WallSetCache, WallSetCache.Loaded, EclMemory.WallSetRequested | read |  | W |
| tpov_0123:166f | 133 | tpov_0116:130d | 0.77 | ecl-format.md: Where the scripts live | Attempt.PorEncounterData, AreaLoop.LoadMap | read |  | W |

## tpov_012a

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_012a:0000 | 17 | tpov_011c:0005 | 1.00 | spells-effects.md: Handlers 73–139 | CombatMap, FightSpells.LightningBreath | same |  | W |
| tpov_012a:0036 | 158 | tpov_011c:0033 | 0.55 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | BuildTargetList, SortTargets | read |  | W |
| tpov_012a:01b0 | 58 | tpov_011c:01a5 | 1.00 | combat-menu.md: The combat screen (Client) | CombatChooser.Flight, Body.LineWalk, LineWalk.Start | same |  | W |
| tpov_012a:025f | 133 |  |  | steps from one place to another | FightMoves | alone | Curse's | W |
| tpov_012a:040c | 141 | tpov_011c:03f1 | 0.40 | combat-menu.md: Aim | ManualView, ManualView.LineReached, FightMenu.Manual | read |  | W |
| tpov_012a:056d | 410 | tpov_011c:054a | 1.00 | combat-menu.md: Cast , from the menu with no spell) | FightSpells.CastNow, Body.IsDirToward | same |  | W |
| tpov_012a:0903 | 297 | tpov_011c:08d8 | 0.58 | combat-menu.md: Candidates | FightSpells.AimAuto, CombatCastOutcome.IFightTargetList, MonsterAi.AreaAround | read |  | W |

## tpov_012f

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_012f:0000 | 37 | tpov_00ed:2588 | 0.70 | count the teams (DS:6814 / 6815) | CountTeams, TurnUndead.Run, EffectHandlers.Revive | read |  | W |
| tpov_012f:007f | 46 | tpov_0121:000f | 0.81 | combat-menu.md: The downed picture | CombatView.HitMarkerSize, CombatScreen.DrawMap, CombatMap | read |  | W |
| tpov_012f:00fd | 51 | tpov_0121:0077 | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | — | same |  | W |
| tpov_012f:0180 | 36 |  |  | the fight's palette under water |  | alone | gtsf-fight.md | N |
| tpov_012f:01d5 | 36 | tpov_0121:0130 | 0.27 | combat-format.md: The fight | CombatPage.Grey | read |  | W |
| tpov_012f:022a | 192 | tpov_0121:016e | 1.00 | combat-map.md: Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CombatArt | same |  | W |
| tpov_012f:03e0 | 87 | tpov_0121:031c | 1.00 | combat-menu.md: The combat screen (Client) | CombatView.Scroll, CombatChooser.Downed, Fight.TurnEnded, CombatView.CursorDrawnOver, Comb | same |  | W |
| tpov_012f:04b3 | 122 | tpov_0121:03e7 | 0.97 | combat-menu.md: Menu | EffectHandlers.PutOutOfPlay, CombatMap, CombatMap.Rebuild | same |  | W |
| tpov_012f:05d9 | 42 | tpov_0121:0505 | 1.00 | combat-menu.md: Aim | FightSpells.CureTarget, CombatMap.Contents, FightSpells.StinkingCloud | same |  | W |
| tpov_012f:064d | 200 | tpov_0121:0572 | 1.00 | spells-effects.md: Spells | CombatChooser.StepDrawing, EffectHandlers.PutOutOfPlay, Fight.StepDrawing | same |  | W |
| tpov_012f:0813 | 18 | tpov_0121:0730 | 1.00 | combat-menu.md: The combat screen (Client) | CombatView.InView | same |  | W |
| tpov_012f:084c | 79 | tpov_0121:0761 | 1.00 | combat-menu.md: The combat screen (Client) | CombatChooser.DefenderTurned, CombatChooser.FacingDrawn, CombatChooser.AnyCellInView | same |  | W |
| tpov_012f:090e | 167 | tpov_0121:081b | 1.00 | combat-menu.md: View scrolling | CombatView.Rebuild | same |  | W |
| tpov_012f:0ad8 | 142 | tpov_0121:09dd | 1.00 | combat-menu.md: Menu | CombatView.Cursor, CombatView.Scroll, FightMenu.GodsIntervene | same |  | W |
| tpov_012f:0c42 | 99 | tpov_0121:0b3f | 1.00 | combat-format.md: Attacks | CombatView.Scroll, CombatChooser.Posed, CombatChooser.DefenderTurned, CombatChooser.Facing | same |  | W |
| tpov_012f:0d3d | 17 | tpov_0121:0c82 | 1.00 | spells-effects.md: Triggers | IFightTargetList, CombatMap.IconSize, AroundCreature | same |  | W |
| tpov_012f:0d6d | 17 |  |  | marks a square |  | alone |  | N |
| tpov_012f:0d9d | 17 |  |  | marks a square |  | alone |  | N |
| tpov_012f:0dcd | 32 | tpov_0121:0caa | 1.00 | combat-menu.md: Menu | CombatMap.Slot, Body.ClearIconSize, EffectHandlers.SlotOf | same |  | W |
| tpov_012f:0e2f | 146 | tpov_0121:0d04 | 1.00 | combat-menu.md: Move | CombatMap.Probe, IsOffMap, TerrainUnder | same |  | W |
| tpov_012f:0ffa | 331 | tpov_0121:0e6f | 0.83 | combat-format.md: Attacks | CombatView.HitMarker, CombatChooser.AttackMessage, CombatChooser.AttackEnd | read |  | W |
| tpov_012f:1348 | 197 | tpov_0121:115a | 0.82 | combat-menu.md: Move | FightMenu.Move, EffectHandlers.PutBackOnSquare, EffectHandlers.Revive | read |  | W |
| tpov_012f:154c | 40 | tpov_0121:1356 | 1.00 | combat-format.md: The fight | CombatView.CursorSize, CombatChooser.Centered, CombatChooser.TurnStarted | same |  | W |

## tpov_0138

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0138:0000 | 64 |  |  | icons |  | alone |  | N |
| tpov_0138:00cc | 77 | tpov_012a:002c | 0.63 | tile set loader (DAX read, copy into DS:5E52) |  | read |  | N |
| tpov_0138:01a3 | 38 | tpov_012a:00f7 | 1.00 | overland / area-map tile draw | OverlandPicture.PorOverlandArt, CombatArt.Ground | same |  | W |
| tpov_0138:0209 | 40 | tpov_012a:0156 | 0.78 | combat-menu.md: The combat screen (Client) | CombatArt.Party | read |  | W |
| tpov_0138:028b | 343 | tpov_012a:01d0 | 0.63 | start-menu.md: 3. Create | CombatArt.Monster, CombatArt.Party, CombatArt.Draw | read |  | W |
| tpov_0138:0595 | 139 | tpov_012a:0504 | 0.61 | combat-menu.md: The combat screen (Client) | CombatScreen.Mirrored, DrawIconPair | read |  | W |

## tpov_013d

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_013d:0239 | 772 | tpov_0130:023e | 0.69 | debug: opcode names |  | read |  | N |

## tpov_0140

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0140:0000 | 96 | root:1330 | 0.70 |  |  | read |  | W |
| tpov_0140:00e0 | 300 | root:1466 | 0.43 | 3D layout frame (inner boxes) | ClientPlayer.DrawInterface, ClientPlayer.WindowsDrawn, Draw | read |  | W |
| tpov_0140:0354 | 73 | root:1582 | 0.35 |  |  | read |  | W |
| tpov_0140:03f0 | 82 |  |  | frames and screens |  | alone |  | N |
| tpov_0140:04b0 | 205 | root:15c2 | 0.49 |  |  | read |  | W |
| tpov_0140:066a | 156 | root:16c7 | 0.54 | window frame draw | OutsideEffectMessages.Message, TradeContext.FrameTextBox, RestUi.CastMenu | read |  | W |
| tpov_0140:07c1 | 51 | root:17bd | 0.46 |  |  | read |  | W |
| tpov_0140:0833 | 122 |  |  | frames and screens |  | alone |  | N |
| tpov_0140:0946 | 267 |  |  | frames and screens |  | alone |  | N |
| tpov_0140:0bd4 | 16 |  |  | frames and screens |  | alone |  | N |

## tpov_0146

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0146:0040 | 88 | tpov_019c:0045 | 0.53 | 8X8D tile-block loader into symbol blocks 0–4 (start-up, wall sets); fatal when missing | PorViewArt.Load, PorViewArt.LoadWallSet, IndexedFrame.DrawTile | read |  | W |
| tpov_0146:013e | 163 | tpov_019c:0171 | 0.51 | wall / tile piece draw | — | read |  | W |

## tpov_0149

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0149:0000 | 37 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:0066 | 37 | root:22db | 0.47 | picture decode helper, CGA mode only | OverlandRecovery.Recolour | read |  | W |
| tpov_0149:00c2 | 19 | root:232f | 0.75 | BIOS video mode set |  | read |  | N |
| tpov_0149:00fa | 8 | root:235f | 1.00 | BIOS video mode restore (also on a fatal halt) |  | same |  | N |
| tpov_0149:010e | 134 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:025d | 104 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:034b | 113 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:044b | 446 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:08a9 | 97 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:09aa | 217 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:0c10 | 229 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:0e88 | 563 | root:2505 | 0.26 | picture decode (block unpack into the off-screen buffer) | IndexedFrame.DrawTile | read |  | W |
| tpov_0149:1483 | 223 | root:3347 | 0.32 | picture block draw at a screen cell | — | read |  | W |
| tpov_0149:16d0 | 411 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:1b14 | 835 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:23d2 | 389 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:27b1 | 23 | root:43a2 | 0.80 | palette register flash (INT 10h) | Intro.FlashRegister | read |  | W |
| tpov_0149:27f5 | 16 | root:43df | 0.69 |  |  | read |  | W |
| tpov_0149:2826 | 18 | tpov_00ac:0000 | 0.73 |  |  | read |  | W |
| tpov_0149:285d | 76 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:2925 | 484 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:2e52 | 136 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0149:2fc4 | 12 |  |  | drawing, files, input, sound |  | alone |  | N |

## tpov_0150

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0150:0000 | 10 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:0020 | 10 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:004f | 11 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:0072 | 134 | root:2b37 | 0.57 |  |  | read |  | W |
| tpov_0150:01e0 | 86 | root:2c23 | 0.67 |  |  | read |  | W |
| tpov_0150:02ce | 191 | root:3548 | 0.42 | off-screen buffer to EGA memory | DrawIconPair, OverlandRecovery, EffectHandlers.PutOutOfPlay | read |  | W |
| tpov_0150:04b4 | 54 | root:2cb1 | 1.00 | mirror primitive of 0x5C07, EGA | — | same |  | W |
| tpov_0150:0541 | 49 | root:2d36 | 1.00 | mirror primitive of 0x5C07, CGA | — | same |  | W |
| tpov_0150:05d6 | 20 | root:2dc3 | 1.00 | mirror primitive of 0x5C07, Tandy | — | same |  | W |
| tpov_0150:060f | 372 | root:2df4 | 0.36 | picture draw variant (with 0x5AC4 / 0x5B49 / 0x5BD6) | CombatScreen.Mirrored | read |  | W |
| tpov_0150:09fc | 86 | root:3e85 | 0.41 | picture record allocation (record header) | OverlandRecovery.Recolour | read |  | W |
| tpov_0150:0af5 | 44 | root:3f4c | 0.51 | picture memory free |  | read |  | N |
| tpov_0150:0b90 | 49 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:0c17 | 52 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:0cab | 93 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:0e10 | 52 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:0e9f | 56 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:0f3c | 93 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:10b7 | 54 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:114c | 57 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:11ee | 93 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:1366 | 59 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:1409 | 64 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:14bf | 95 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:1841 | 14 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:187e | 13 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:1940 | 48 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:1998 | 34 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0150:19d2 | 43 |  |  | drawing, files, input, sound |  | alone |  | N |

## tpov_0157

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0157:0000 | 58 | root:4ce0 | 1.00 | EGA text helper under 0x7147: resets the graphics controller and the sequencer map mask (`view3d.md` "Text hel |  | same |  | N |
| tpov_0157:0078 | 19 | root:4d51 | 0.75 | shows a video page (INT 10h AH 5) and sets DS:4A16 (`view3d.md` "Text helpers", read s60; machine level) |  | read |  | N |
| tpov_0157:00ae | 10 | root:4d80 | 1.00 | sets the draw page DS:4A18 (`view3d.md` "Text helpers", read s60; machine level) |  | same |  | N |
| tpov_0157:00cc | 89 | root:4d97 | 0.67 | fills a rectangle of text cells in EGA write mode 2 (`view3d.md` "Text helpers", read s60; machine level) |  | read |  | N |
| tpov_0157:01b3 | 65 | root:4e5c | 0.47 | loads the font (8X8D1.DAX block 201 into DS:5E20; `view3d.md` "Text helpers", read s60; the importer's job) |  | read |  | N |
| tpov_0157:0257 | 154 | root:4ebf | 0.87 |  |  | read |  | W |
| tpov_0157:03cc | 29 | root:4fea | 1.00 | combat-map.md: Start messages | CombatChooser.BattleBegins, ClientPlayer.Flash | same |  | W |
| tpov_0157:0412 | 53 | root:5029 | 1.00 | string draw (column, row, colour) | CombatChooser.BattleBegins, SpellPageLayout.WholeTitle, TradeContext.ShowPageBare | same |  | W |
| tpov_0157:049f | 40 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0157:04fe | 36 | root:50ae | 0.83 | combat-menu.md: The combat screen (Client) | TextWindow.Typed, TextWindow.OriginalWordEndHang, TextWindow.PrintDos | read |  | W |
| tpov_0157:0563 | 19 | root:5124 | 0.69 | text window helper (typing state) | TextWindow.PrintDos | read |  | W |
| tpov_0157:05be | 39 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0157:0643 | 66 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0157:0717 | 203 | root:5178 | 0.48 | text window (typing, paging) | PorProgram.PagePrompt, CombatView.Panel, TextWindow.PrintDos (s48: the 255-character hang  | read |  | W |
| tpov_0157:092a | 209 | root:53f6 | 0.29 | line input (INPUTSTR, names) | TextRequest.Takes, ClientPlayer.InputNumber, Answer | read |  | W |
| tpov_0157:0b19 | 51 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0157:0b84 | 56 | root:5668 | 1.00 | GetTime (hundredths) | PictureAnimation, EndGamePicture.EndGameAnimation, DosClock | same |  | W |
| tpov_0157:0c06 | 107 | root:56e2 | 0.93 | clears the whole screen (`view3d.md` "Text helpers", read s60; machine level) |  | read |  | N |
| tpov_0157:0ce4 | 50 | root:579f | 0.83 | bottom-line message for game speed × 225 ms | HallPicture.HallState, HallScreens.Message | read |  | W |
| tpov_0157:0d46 | 20 | root:57f9 | 0.33 | game-speed delay | CombatChooser.MessageMs, CharacterView.PauseOnly | read |  | W |
| tpov_0157:0d7e | 269 | root:580e | 0.29 | box blank after a pick | TextWindow.Clear, TextWindow.ClearRect, TextWindow.PrintDos | read |  | W |
| tpov_0157:100a | 16 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0157:102f | 12 | tpov_003c:2d0f | 0.74 | ECL PRINTRET handler | TextWindow.NewLine, IEclHost | read |  | W |
| tpov_0157:105b | 38 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0157:10aa | 28 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0157:10fa | 25 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0157:113b | 20 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0157:117b | 78 | root:59c2 | 0.73 |  |  | read |  | W |
| tpov_0157:121a | 46 | root:5a61 | 0.91 |  |  | read |  | W |
| tpov_0157:127a | 131 | root:5ac1 | 0.75 |  |  | read |  | W |
| tpov_0157:1389 | 42 |  |  | drawing, files, input, sound |  | alone |  | N |

## tpov_0160

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0160:0027 | 144 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0160:01a9 | 18 | tpov_0109:002e | 0.31 | overland interface redraw (sets DS:49F3 := 3, then five drawing rows of their own) | PorGame.RunLoadedEntry, ClientPlayer.OtherLayout, AreaLoop.OverlandInterfacePending | read |  | W |
| tpov_0160:01ea | 18 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0160:021f | 8 |  |  | drawing, files, input, sound |  | alone |  | N |

## tpov_0164

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0164:0000 | 12 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0164:0027 | 58 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0164:00d6 | 13 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0164:00f3 | 18 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0164:011f | 18 |  |  | drawing, files, input, sound |  | alone |  | N |

## tpov_0168

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0168:0000 | 12 | root:5bd0 | 1.00 | frees a picture buffer (FreeMem, size rounded up to a multiple of 8; read s151) |  | same |  | N |
| tpov_0168:0033 | 12 | root:5bf0 | 1.00 | allocates a picture buffer (GetMem, size rounded up to a multiple of 8; read s151) |  | same |  | N |
| tpov_0168:005a | 39 | root:5c10 | 0.78 | puts one character at a text cell with a colour (writes the 16-byte call block DS:4FE4 and calls 0x813B; in mo |  | read |  | N |
| tpov_0168:00cd | 44 | root:5c7c | 1.00 | writes a string at a text cell, one 0x5C10 call per character, column + 1 each (read s151) |  | same |  | N |
| tpov_0168:0145 | 16 | root:5cec | 1.00 | draws the block character 0xDB at a text cell through 0x5C10 (read s151) |  | same |  | N |
| tpov_0168:016a | 48 | root:5d0a | 0.67 | one-line message on the bottom text row (0x18): 40-character string, wait for a key (0x6812), then the row bla |  | read |  | N |
| tpov_0168:01cc | 33 |  |  | files |  | alone |  | N |
| tpov_0168:023e | 236 |  |  | files |  | alone |  | N |
| tpov_0168:048e | 33 |  |  | files |  | alone |  | N |
| tpov_0168:04e0 | 86 | root:611b | 0.77 | the program's file name (`start-menu.md` 5, `PorRoster.DosStem`; PoR 0x8376) |  | read |  | N |
| tpov_0168:05bf | 91 | root:61ea | 0.82 | start-menu.md: 7. Open `low` |  | read |  | N |
| tpov_0168:06b1 | 83 | root:62d4 | 1.00 | run-length unpack of a DAX block (count byte 0..0x7E: copy count + 1 literal bytes; negative: repeat the next  |  | same |  | N |
| tpov_0168:0775 | 109 | root:6390 | 0.70 | DAX file set-up: joins two 20-character names, tests each with 0x5EB7 against the table DS:25B0 (by the drive  |  | read |  | N |
| tpov_0168:0870 | 12 | root:6483 | 1.00 | closes two files (0xA82B twice; read s151; called by 0x8736 only) |  | same |  | N |
| tpov_0168:089c | 233 | root:64a8 | 0.29 | DAX block read: finds the block id in the file's directory, allocates (0x5BF0), reads and run-length unpacks i |  | read |  | N |
| tpov_0168:0ae6 | 149 |  |  | files |  | alone |  | N |
| tpov_0168:0c48 | 8 | root:66dc | 1.00 | disk number set (DS:5376 / 5377) |  | same |  | N |

## tpov_016d

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_016d:0040 | 66 |  |  | keyboard |  | alone |  | N |
| tpov_016d:010e | 21 |  |  | keyboard |  | alone |  | N |
| tpov_016d:0144 | 31 | root:6700 | 0.25 | sound stop command | Program, HallScreens.Run, PartyMenuFlow.Run | read |  | W |
| tpov_016d:01b8 | 65 |  |  | keyboard |  | alone |  | N |
| tpov_016d:027f | 45 |  |  | keyboard |  | alone |  | N |
| tpov_016d:032e | 124 | root:6812 | 0.33 | keys while busy (toggles) | Waiting.ReadingKeys, MoneyInput | read |  | W |
| tpov_016d:047b | 68 |  |  | keyboard |  | alone |  | N |
| tpov_016d:051a | 14 | root:6952 | 0.67 | key flush | TextWindow.PrintDos, IntroLine.Intro, Intro.Key | read |  | W |
| tpov_016d:053d | 13 | root:696e | 0.63 | key poll (no action) | Waiting.Discard, FightKit.AiKey, FightKit.Create | read |  | W |
| tpov_016d:055e | 21 |  |  | keyboard |  | alone |  | N |

## tpov_0172

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0172:0000 | 19 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0172:0037 | 14 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0172:005f | 14 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0172:0087 | 35 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0172:00ed | 23 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0172:0132 | 24 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0172:0178 | 14 |  |  | drawing, files, input, sound |  | alone |  | N |

## tpov_0177

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_0177:0000 | 30 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0177:0043 | 82 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0177:0117 | 57 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0177:01a5 | 34 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0177:02bc | 343 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_0177:063b | 9 |  |  | drawing, files, input, sound |  | alone |  | N |

## tpov_017b

| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |
|---|---|---|---|---|---|---|---|---|
| tpov_017b:0000 | 93 |  |  | drawing, files, input, sound |  | alone |  | N |
| tpov_017b:0104 | 19 |  |  | drawing, files, input, sound |  | alone |  | N |
