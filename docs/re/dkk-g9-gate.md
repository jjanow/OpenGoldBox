# Death Knights G9 gate: the open unknowns, sorted (s232)

Backlog step 5, G9: nothing that changes play may stay unread. Every `[?]` of `dkk-*.md`, `survey-dkk.md` and the Death
Knights code, sorted as **play** (read, fixed or compared), **presentation or not play**, and **stale** (answered before,
marker removed). Model: `cok-g9-gate.md`. The routine ledger (`dkk-routine-ledger.md`) has no row left at P or U: 692
rows, 610 W, 82 N. Evidence: "read" is the v1.10 program (`tpov` unit:offset), "bytes" is a search of `GAME.OVR` and the
unpacked `START.EXE`, "scan" is all 25 scripts or all shipped data, "oracle" is the program run beside the port.

Result: **no point that changes play is left open.**

## Play

| Point | Answer | Evidence |
|---|---|---|
| The two "duel" flags DS:DB64 and DS:8C50 | DB64 is Champions' duel flag, tested in twelve places and only ever cleared: Death Knights has no duel. 8C50 is the demo switch, set only at start-up from the command line; it puts both sides 2 squares apart and skips questions. Neither is set in a game | bytes |
| Leadership of a knight of order 0 (`0089:4acf`) | the program's chance byte is then never set; ours is 0. Player knights have order 1 to 3. The shipped order 0 knights are monster records 64 and 65, only ever loaded as enemies (LOADMON), and a leader must be a party member the player runs | read; scan of the records and scripts |
| Two wall sets in one LOADPIECES | the order is read and compared; no shipped script loads slots 1 to 3 with a set | oracle `DkkEclProgramTests`; scan |
| Backdrop per wall set | block = the set's number, outdoors SKYGRND 2, with 1 over it after hour 13 (`tpov_00f7:0177`) | read, `dkk-amiga-art.md` section 5 |
| Alignment sets of paladin and ranger, class rows, minimums | table by class DS:7618, compared for every race and class | oracle, `dkk-party.md` |
| Effect ids whose meaning changed; new spells | every id runs a compared port | `DkkEffectsTests`, `DkkSpellProgramTests`, `dkk-program-tables.md` |
| A Champions character's known spells | copied byte by byte, so a replaced id becomes the new spell, as in the program | oracle, `dkk-cok-import.md` |
| Turning table | DS:05A5, 11 bytes a row | oracle, `dkk-combat.md` section 6 |
| The vault's file | three dwords, then 63-byte items | `dkk-save.md` |
| Restoration of old hit points above 255 | the record keeps one byte (0x6A), so 255 comes back; a known limit of the record in the later games (`wide-hp.md`) | read |
| NPC share of treasure | none in Death Knights | oracle, lane T |
| Difficulty | hostile hit points only, at LOADMON | oracle, `dkk-combat.md` section 7 |

## Presentation or not play

- The Amiga's pen order for icon colours and its frame pace (`dkk-amiga-art.md`): ours are DOS's.
- Night sky and the wall sets 2 to 7 are not compared with a DOSBox-X screen; the program's routines agree.
- The demo (8C50): Begin with an empty party.
- DS:837F, DS:BE74 (Champions' cell 6B37), 0x5E and 0xD5, the caster part's +0xCC: nothing found reads them.
- What v1.10 changed against v1.0, v1.05 German: not compared; v1.10 is the rules base.
- The Amiga save's field maps: saves come from the DOS version.

## Stale (markers removed)

- `survey-dkk.md`: units 0054, 009d, 00ef and 00fd (the ledger has their routines), TILES, `PodMusic` on the songs (played
  since s231), position and script cells of a Champions save (only the characters come over).
