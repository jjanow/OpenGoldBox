# Champions of Krynn routine ledger: rules routines (DOS v1.2, against Curse v1.3 and SotSB v1.3)

The **rules** routines of Champions of Krynn's v1.2 program (`START.EXE` and the `GAME.OVR` units): combat, spells
and effects, saving throws, experience, treasure, prices, the script opcode handlers and the character rules, each
paired with its counterpart in Curse's v1.3 program, whose ledger (`cotab-routine-ledger.md`) carries each routine's
C# port and Curse status, and with its counterpart in SotSB's v1.3 program (address only: SotSB has no ledger).
Built in session 217 (CoK backlog step 4, G3) from the `cok12`, `cotab13` and `sotsb13` exports; no game code was
run. Not paired against PoD: CoK is the oldest of the four, and its code is closest to Curse's (`cok-ecl.md`
section 4).

The whole program is paired and classified (the totals below count every area); the unit tables list only the rules
rows. Screen, menu, file, sound and start-up routines are not rows; the pairing for them is rebuilt by the commands in
"How to rebuild" (`--dump` writes every row).

Addresses: CoK routines as `tpov_NNNN:off` (overlay unit and offset) with the GAME.OVR file offset beside it, or
`root:off` for START.EXE (DS = paragraph 0x0BC6; `cok12/bin/cokaddr` converts). Curse and SotSB partners as
`tpov_NNNN:off` / `root:off` of their own programs (`cotab13/bin/cotabaddr`, `sotsb13/bin/sotsbaddr`). Unit names
that occur in two games are different units; the column says whose.

## Grades, confidence, verdicts

Grades and confidence are `cotab_match.py`'s (see `pod-routine-ledger.md` "Grades, confidence, verdicts"): SAME
exact / moved, CHANGED layout / constants / calls / minor / logic, NEW; confidence high, med, `low`.

<!-- gen:port -->
| Verdict | CoK rules rows | Meaning |
|---|---|---|
| reuse | 179 | SAME as Curse: Curse's port carries over (data moved only); a CoK path to switch on |
| reuse + CoK layout | 81 | same code as Curse; only record field / local offsets or text differ |
| small variant | 79 | Curse's routine with a small edit: constants, a changed call, or at most 4 instructions in / out and no new branch |
| variant | 194 | Curse's routine, edited (new branches or more than 4 instructions in / out): a CoK variant of Curse's port |
| SotSB variant | 17 | no Curse partner, a SotSB partner: SotSB's port (v3.0.0) is the starting point |
| new port | 45 | neither Curse nor SotSB has it: a new port |
| not ported (N) | 3 | Curse partner is N (platform work, developer pages, unit init chains) |
| **total** | **598** |  |
<!-- /gen:port -->

## CoK status

The **CoK St** column says how far the remaster runs this routine for CoK (the PoD ledger's scale):

- **W**: C# runs it for CoK: a CoK line of `src/` or `tests/` cites it, or the hand list below.
- **P**: read in a CoK spec (`cok-ecl.md`, `cok-*.md`), or an address inside it is; not ported.
- **U**: not read for CoK. For a *reuse* row the Curse port is the starting point (Curse St and evidence beside it).
- **N**: the Curse partner is N (platform work, developer pages).

Hand list (`COK_STATUS_HAND` in `cok_ledger.py`), the script handlers of `tpov_003e`:

- W: the handlers the `Cok` handler set of `EclVm` runs as Curse's (control flow, cells, tables, menus, text,
  encounter set-up: `cok-ecl.md` section 4, CokProfileTests), the dispatcher and run loop, LOADCHAR (on
  `EclPartyRules`, record offsets moved) and LOADPIECES (`DoLoadPiecesCok`).
- P, Curse's handler runs and CoK's own block is read in `cok-ecl.md` section 7, not ported: 0B LOADMON,
  27 TREASURE, 2D CALL, 38 PROGRAM, 3D CLEARBOX.
- P, Curse's handler runs, CoK's difference is listed in `cok-ecl.md` section 4 and its body not read `[?]`:
  1C CLRMON, 24 COMBAT, the area loop.
- P, Curse's handler runs, CoK's small difference (`cok-ecl.md` sections 2.1 and 4) is not ported: 0E PICTURE,
  15 VMENU, 2B HMENU, 29 ENCMENU, 39 WHO, the 3C stub, the dispatcher.
- P, the record handlers the `Cok` set sends to the host (1D PARTYSTR, 1E CHKPARTY, 22 PSURPRISE, 28 ROB,
  2E DAMAGE, 36 ADDNPC, 3B SPELL; PSURPRISE writes 0 with a diagnostic instead) and the two it skips with a trace (40 DESTROY ITEMS, 41 ADD EP): bodies read in
  `cok-ecl.md` section 7 (G3), the port is G4+.

## Totals by program area

Every CoK routine by area (the Curse partner's area; a routine with no Curse partner takes its unit's majority);
grades, GONE and statuses count the rules rows only.

<!-- gen:totals -->
| Area | CoK routines | rules rows | SAME | CHANGED-layout | CHANGED-minor | CHANGED-logic | NEW | of them SotSB | GONE (Curse rules) | W | P | U | N |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| script opcodes | 92 | 92 | 50 | 11 | 8 | 21 | 2 | 2 | 2 | 34 | 41 | 17 | 0 |
| combat | 138 | 129 | 34 | 21 | 22 | 45 | 7 | 4 | 8 | 0 | 35 | 92 | 2 |
| spells & effects | 260 | 248 | 70 | 19 | 27 | 92 | 40 | 5 | 58 | 2 | 221 | 25 | 0 |
| camp | 54 | 40 | 10 | 12 | 6 | 8 | 4 | 2 | 1 | 0 | 37 | 0 | 0 |
| shops, items & treasure | 81 | 62 | 10 | 7 | 10 | 26 | 9 | 4 | 10 | 0 | 44 | 15 | 1 |
| explore & overland | 19 | 5 | 0 | 3 | 2 | 0 | 0 | 0 | 0 | 0 | 5 | 0 | 0 |
| menus, party & creation | 83 | 1 | 0 | 0 | 0 | 1 | 0 | 0 | 1 | 0 | 0 | 1 | 0 |
| files & saves | 46 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| sound & graphics | 80 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| start-up & core | 60 | 21 | 6 | 8 | 4 | 3 | 0 | 0 | 1 | 0 | 7 | 14 | 0 |
| library | 160 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| overlay unit heads | 31 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| unplaced | 23 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| **total** | **1127** | **598** | **180** | **81** | **79** | **196** | **62** | **17** | **81** | **36** | **390** | **164** | **3** |
<!-- /gen:totals -->

**Rules rows.** A row is a rules row when its area is a rules area (script opcodes, combat, spells and effects,
camp, shops / items / treasure) and its Curse role is not screen or menu work, or, in any other area, when its
Curse role names a rule (experience, level, training, hit points, THAC0, saving throws, abilities, class, race,
money, prices, treasure, items, damage, spells, monsters, surprise, rest, transfer) and no screen work. Hand
exceptions (`RULES_HAND`): the door Bash, Pick and Knock and the door-menu class / spell tests are rules; the
creature-record free and the item-name text are not. Library routines and unit heads are never rows.

## Confidence

<!-- gen:confidence -->
| Against (whole program) | Grade | high | medium | low |
|---|---|---|---|---|
| Curse | SAME | 383 | 38 | 60 |
| Curse | CHANGED | 373 | 119 | 45 |
| SotSB | SAME | 229 | 10 | 5 |
| SotSB | CHANGED | 382 | 254 | 101 |

CoK routines: 1127 (Ghidra 1087, prologue sweep 15, call targets 11, byte search 12 in the Curse run). With a Curse partner 1018, with a SotSB partner 981. Rules rows 598: both partners 506, Curse only 30, SotSB only 17, neither 45. Data map: 294 DS offsets voted (Curse run), 163 (SotSB run).

Cross-check (rules rows with both partners): CoK → SotSB → Curse (a SotSB-against-Curse run) lands on the CoK → Curse partner for 472 rows; for 24 it lands elsewhere (marked `[?]` in the note; Curse-pair confidence of those: high 14, low 6, medium 4), and for 10 the SotSB partner has no Curse partner.
<!-- /gen:confidence -->

## Rules routines with no Curse partner

<!-- gen:new -->
| CoK unit / segment | Rules rows, no Curse partner | of them SotSB | Insns | Area | String constants |
|---|---|---|---|---|---|
| tpov_0065 | 22 | 2 | 2150 | spells & effects | "bad news" / "goes mad!" / "Arises in a new form" / "immolates" |
| tpov_00b3 | 1 | 1 | 819 | shops, items & treasure | "No Gems or Jewelry" / " Gem" / " Gems" / " piece of Jewelry" |
| tpov_0088 | 2 | 0 | 645 | combat | "Range = " / "Target " / "Next Prev Manual " / "Center Exit" |
| tpov_00ba | 17 | 3 | 573 | spells & effects | "Breathes!" / "is blinded" / "Fires An Energy Bolt!" / "breathes poison" |
| tpov_00a8 | 8 | 3 | 500 | shops, items & treasure | "It's Cursed" / "Wrong Class" / "already using " / "Your hands are full!" |
| tpov_009a | 2 | 2 | 203 | camp | "Novice Squire Veteran Ad" |
| tpov_0058 | 2 | 2 | 192 | combat |  |
| tpov_00db | 1 | 0 | 155 | spells & effects | "explodes." |
| tpov_003e | 2 | 2 | 154 | script opcodes | "Congratulations the part" / "Congratulations " / " gains experience!" |
| tpov_00af | 2 | 0 | 126 | camp |  |
| tpov_0047 | 1 | 0 | 66 | combat |  |
| tpov_0116 | 2 | 2 | 8 | combat |  |
<!-- /gen:new -->

## Method

`tools/scripts/ledger/cok_match.py` runs `pod_match.py` (the s175 driver over `cotab_match.py`'s pairing) with CoK
as the target (tag `cok`, DS 0x0BC6); everything in `pod-routine-ledger.md` "Method" holds: inventory from the
Curse ledger rows (base) and Ghidra's function list plus prologue sweep, call targets and byte search (CoK), no
decomp dumps, fragments dropped (11 in CoK), no weak pair across root and overlay, unit heads, three runs (CoK
against Curse, CoK against SotSB, SotSB against Curse for the cross-check).

`tools/scripts/ledger/cok_ledger.py` runs `pod_ledger.py`'s join with CoK's tables swapped in (areas, hand notes,
hand statuses, the citation pass: a CoK line is one whose file name starts `cok` / `Cok` or which names CoK or
Krynn), keeps the script opcodes apart from exploring, renames *reuse + PoD layout* to *reuse + CoK layout*, then
marks the rules rows (above) and writes only them into the unit tables.

The dispatcher map (opcode → handler) was read with `retrore case-chain` on `tpov_003e:386d` (selector DS:72E7);
`cok-ecl.md` section 2.3 has it.

## How to rebuild

```
L=<scratch folder>; G=~/snap/ghidra/common
retrore ghidra import $G/cok12/cok12.export $L/cok; retrore ghidra import $G/sotsb13/sotsb13.export $L/sotsb
python3 tools/scripts/ledger/pod_funcs.py --project $L/cok --export $G/cok12/cok12.export --out $L/cok_funcs.json
python3 tools/scripts/ledger/pod_funcs.py --project $L/sotsb --export $G/sotsb13/sotsb13.export --out $L/sotsb_funcs.json
retrore worker stop --project $L/cok; retrore worker stop --project $L/sotsb
python3 tools/scripts/ledger/cok_match.py --base $G/cotab13/cotab13.export --base-tag curse --base-ds 0x0ABE \
    --base-ledger docs/re/cotab-routine-ledger.md --target $G/cok12/cok12.export \
    --target-funcs $L/cok_funcs.json --out $L/match_curse.json
python3 tools/scripts/ledger/cok_match.py --base $G/sotsb13/sotsb13.export --base-tag sotsb --base-ds 0x0DE2 \
    --base-funcs $L/sotsb_funcs.json --target $G/cok12/cok12.export \
    --target-funcs $L/cok_funcs.json --out $L/match_sotsb.json
python3 tools/scripts/ledger/pod_match.py --base $G/cotab13/cotab13.export --base-tag curse --base-ds 0x0ABE \
    --base-ledger docs/re/cotab-routine-ledger.md --target $G/sotsb13/sotsb13.export --target-tag sotsb \
    --target-ds 0x0DE2 --target-funcs $L/sotsb_funcs.json --out $L/match_cs.json
python3 tools/scripts/ledger/cok_ledger.py --curse $L/match_curse.json --sotsb $L/match_sotsb.json \
    --curse-sotsb $L/match_cs.json --curse-ledger docs/re/cotab-routine-ledger.md --por-ledger docs/re/routine-ledger.md \
    --doc docs/re/cok-routine-ledger.md [--dump $L/rows.json]
```

`cok_match.py` adds `--target-tag cok --target-ds 0x0BC6` itself. The match scripts need capstone 5 (run without
`-I` when it is in the user site). Each match takes about 30 s. The ledger script rewrites only the
`<!-- gen:… -->` blocks and keeps the prose; `--dump` writes the whole-program pairing (every row, rules or not) as
JSON for later steps. `cite.py` skips this file like every `*routine-ledger.md`.

## Curse rules routines with no CoK partner (GONE)

<!-- gen:gone -->
129 Curse routines have no CoK partner; 81 of them are rules routines (below, same rules test as the CoK rows). Against SotSB, 111 SotSB routines have no CoK partner (not listed).

| Curse | Insns | Area | Role (Curse ledger) | Curse St |
|---|---|---|---|---|
| tpov_003c:323f | 20 | script opcodes | ECL PROTECT handler | W |
| tpov_004c:1b9a | 191 | script opcodes | 1 / 0) | W |
| tpov_0057:01bc | 68 | combat | next creature to act | W |
| tpov_0064:017a | 34 | spells & effects | effect handler 6 | W |
| tpov_0064:01df | 20 | spells & effects |  | W |
| tpov_0064:0379 | 24 | spells & effects |  | W |
| tpov_0064:089e | 58 | spells & effects | effect handler 32 | W |
| tpov_0064:1153 | 24 | spells & effects | effect handler 47 | W |
| tpov_0064:12d8 | 30 | spells & effects | effect handler 123 | W |
| tpov_0064:1520 | 10 | spells & effects | effect handler 64 | W |
| tpov_0064:1595 | 57 | spells & effects |  | W |
| tpov_0064:1636 | 21 | spells & effects | effect handler 68 | W |
| tpov_0064:1685 | 6 | spells & effects | effect handler 71 | W |
| tpov_0064:1696 | 22 | spells & effects | effect handler 72 | W |
| tpov_0064:1772 | 15 | spells & effects | effect handler 3 | W |
| tpov_0064:197f | 8 | spells & effects |  | W |
| tpov_0064:1990 | 34 | spells & effects |  | W |
| tpov_0064:19e1 | 22 | spells & effects | effect handler 86 | W |
| tpov_0064:1a14 | 24 | spells & effects | effect handler 96 | W |
| tpov_0064:1e06 | 23 | spells & effects | effect handler 95 | W |
| tpov_0064:1eb8 | 15 | spells & effects | effect handler 98 | W |
| tpov_0064:1f91 | 28 | spells & effects | effect handler 100 | W |
| tpov_0064:1fcc | 37 | spells & effects | effect handler 101 | W |
| tpov_0064:201e | 26 | spells & effects | effect handler 102 | W |
| tpov_0064:205d | 48 | spells & effects |  | W |
| tpov_0064:20da | 10 | spells & effects | effect handler 104 | W |
| tpov_0064:214f | 8 | spells & effects | effect handler 105 | W |
| tpov_0064:21ea | 12 | spells & effects | effect handler 112 | W |
| tpov_0064:2201 | 27 | spells & effects | effect handler 113 | W |
| tpov_0064:2246 | 12 | spells & effects | effect handler 114 | W |
| tpov_0064:22bf | 22 | spells & effects | effect handler 116 | W |
| tpov_0064:23a2 | 26 | spells & effects | effect handler 120 | W |
| tpov_0064:23f6 | 109 | spells & effects | effect handler 121 | W |
| tpov_0064:2523 | 47 | spells & effects |  | W |
| tpov_0064:259d | 20 | spells & effects | effect handler 85 | W |
| tpov_0064:25f4 | 23 | spells & effects | effect handler 125 | W |
| tpov_0064:2623 | 15 | spells & effects |  | W |
| tpov_0064:2643 | 46 | spells & effects |  | W |
| tpov_0064:2750 | 24 | spells & effects |  | W |
| tpov_0064:27b5 | 12 | spells & effects |  | W |
| tpov_0064:2a19 | 71 | spells & effects | effect handler 87 | W |
| tpov_008d:4032 | 117 | combat | monster special: engulfing | W |
| tpov_008d:4159 | 38 | combat |  | W |
| tpov_008d:41c1 | 63 | combat |  | W |
| tpov_008d:42f2 | 312 | combat | monster special: disintegration ray | W |
| tpov_008d:45c6 | 111 | spells & effects | effect handler 75 | W |
| tpov_008d:46fc | 93 | combat | effect handler 74 | W |
| tpov_008d:480c | 70 | spells & effects | effect handler 76 | W |
| tpov_009d:0955 | 57 | camp |  | W |
| tpov_00a7:4ae0 | 127 | menus, party & creation | see `training.md` Train Character | W |
| tpov_00af:1b04 | 342 | shops, items & treasure |  | W |
| tpov_00af:2c10 | 228 | shops, items & treasure | coin type pick for a trade | — |
| tpov_00af:2c3e | 205 | shops, items & treasure |  | W |
| tpov_00af:35f0 | 37 | shops, items & treasure |  | W |
| tpov_00af:3655 | 30 | shops, items & treasure |  | W |
| tpov_00af:36d7 | 91 | shops, items & treasure | View menu: a heal ability (whom-to-heal prompt) | W |
| tpov_00af:37ec | 145 | shops, items & treasure | View menu: a cure ability (whom-to-cure prompt) | W |
| tpov_00c2:2e19 | 137 | spells & effects | spell routine for spell 36 | W |
| tpov_00c2:3d68 | 158 | spells & effects | spell routine for spell 56 | W |
| tpov_00c2:43f0 | 25 | spells & effects | effect handler 50 | W |
| tpov_00c2:4431 | 31 | spells & effects | effect handler 69 | W |
| tpov_00c2:44da | 29 | spells & effects | effect handler 77 | W |
| tpov_00c2:451a | 72 | spells & effects |  | W |
| tpov_00c2:45fd | 72 | spells & effects |  | W |
| tpov_00c2:46bb | 72 | spells & effects |  | W |
| tpov_00c2:47a4 | 25 | spells & effects |  | W |
| tpov_00c2:4f95 | 557 | spells & effects | not in the PoR ledger | W |
| tpov_00c2:5550 | 70 | spells & effects |  | W |
| tpov_00c2:55f2 | 70 | spells & effects | effect handler 81 | W |
| tpov_00c2:5727 | 75 | spells & effects |  | W |
| tpov_00c2:585e | 181 | spells & effects | effect handler 83 | W |
| tpov_00c2:6091 | 102 | spells & effects |  | W |
| tpov_00c2:61b1 | 99 | spells & effects |  | W |
| tpov_00c2:62a4 | 105 | spells & effects |  | W |
| tpov_00e3:160d | 24 | spells & effects | see `combat-format.md` The fight | W |
| tpov_00ed:3138 | 110 | start-up & core | race level limit | W |
| tpov_00fe:0d3e | 144 | shops, items & treasure | class change helper (called by the class change); s118: Curse port `CotabClassChange` (`c… | W |
| tpov_00fe:0eed | 358 | shops, items & treasure | class change: new class pick and qualification check (dual class); s118: Curse port `Cota… | W |
| tpov_00fe:13b2 | 13 | shops, items & treasure |  | W |
| tpov_0121:00f2 | 30 | combat | see `start-menu.md` Icon editor | W |
| tpov_0121:0130 | 30 | combat | see `combat-format.md` The fight | W |
<!-- /gen:gone -->

## Ledger by CoK unit (rules rows)

<!-- gen:units -->
#### Unit tpov_003e, GAME.OVR 0x96C–0x48A0: script opcodes (60 rules rows: SAME 30, CHANGED 28, NEW 2)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_003e:0050 | 0x9BC | 47 | tpov_003c:0050 | SAME | ECL EXIT handler | W | EclVm.DoExit (cotab-ecl.md: PoR's behaviour) + Curse golden traces — ECL EXIT: selected restored, flags clear… | tpov_0050:0000 | CHANGED-logic med | reuse | data / strings moved (26) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:00eb | 0xA57 | 13 | tpov_003c:00eb | SAME | ECL GOTO handler | W | PoR port (same code) | tpov_0050:0096 | CHANGED-minor | reuse | data / strings moved (3) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:0108 | 0xA74 | 10 | tpov_003c:0108 | SAME | ECL GOSUB handler | W | PoR port (same code) | tpov_0050:00b5 | CHANGED-minor med | reuse |  | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:011d | 0xA89 | 50 | tpov_003c:011d | SAME | ECL COMPARE handler | W | PoR port (same code) | tpov_0050:00cc | SAME | reuse | data / strings moved (4) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:019a | 0xB06 | 63 | tpov_003c:019a | SAME | ECL ADD/SUB/DIV/MUL handler | W | EclVm, EclAreaLoopRules.DivRemainderCell; test | tpov_0050:0149 | SAME | reuse | data / strings moved (4) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:023d | 0xBA9 | 35 | tpov_003c:023d | SAME | ECL RANDOM handler | W | PoR port (same code) | tpov_0050:01ec | SAME | reuse | data / strings moved (2) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:029b | 0xC07 | 30 | tpov_003c:029b | SAME | ECL SAVE handler | W | PoR port (same code) | tpov_0050:024a | SAME | reuse | data / strings moved (4) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:02e9 | 0xC55 | 73 | tpov_003c:02e9 | CHANGED-layout | ECL LOADCHAR handler | W | EclPartyRules | tpov_0050:0298 | CHANGED-logic med | reuse + CoK layout | same code, 2 record field offsets | W | LOADCHAR on EclPartyRules (Curse rule, record offsets moved; s216) |
| tpov_003e:03c9 | 0xD35 | 52 | tpov_003c:03c9 | SAME | ECL SETUPMON handler | W | EncounterHost.RequestedDistance; test | tpov_0050:0372 | SAME | reuse | data / strings moved (15) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:0465 | 0xDD1 | 354 | tpov_003c:0465 | CHANGED-logic | ECL LOADMON handler | W | EncounterHost.LoadMonster, EncounterHost; test | tpov_0050:040e | CHANGED-logic | variant | 306 → 354 instructions (+48 / −0), 6 new branches | P | 0B LOADMON: EncounterHost.LoadMonster + CokEclMonsters (undead DS:8859, level word 1-5); CokEclMonsterProgramTests (oracle cok_ecl_monster_oracle.py, 400 cases); EclVm's LOADMON/CLRMON/TREASURE still go to the shared EncounterHost (CokEcl* not wired); runs only in tests until the CoK host |
| tpov_003e:08d6 | 0x1242 | 21 | tpov_003c:0835 | SAME | ECL APPROACH handler | W | test | tpov_0050:0868 | CHANGED-minor | reuse | data / strings moved (7) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:0914 | 0x1280 | 82 | tpov_003c:0873 | CHANGED-logic | ECL PICTURE handler | W | EncounterHost.ReadHeadPicture, EncounterHost.PictureCotab; test | tpov_0050:08a8 | CHANGED-calls | variant | 77 → 82 instructions (+5 / −0), 1 new branch, calls +1 (1 to Curse-only routines) | P | Curse's EclVm handler runs; CoK's difference (cok-ecl.md sections 2.1 / 4) is not ported |
| tpov_003e:0a11 | 0x137D | 28 | tpov_003c:095e | SAME | ECL INPUTNUM handler | W | EclVm.Execute InputNum -> ClientPlayer.InputNumber (root:5587(0, 10) then the writer tpov_004c:0d52) — ECL IN… | tpov_0050:09a5 | SAME | reuse | data / strings moved (2) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:0a57 | 0x13C3 | 51 | tpov_003c:09a4 | SAME | ECL INPUTSTR handler | W | EclVm.Execute InputStr (extra argument only) — ECL INPUTSTR handler | tpov_0050:09eb | SAME | reuse | data / strings moved (3) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:0acf | 0x143B | 69 | tpov_003c:0a1c | SAME | ECL PRINT/PRINTCLR handler | W | EclVm.Execute Print/PrintClr (EclMemory.TextWindowCleared, DS:8B80) -> ClientPlayer.Print — ECL PRINT / PRINT… | tpov_0050:0a63 | SAME | reuse | data / strings moved (10) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:0b6b | 0x14D7 | 28 | tpov_003c:0ab8 | SAME | ECL RETURN handler | W | EclVm.Execute Return, profile ReturnOnEmptyStack.Exits (EclProfiles, RETURN OVR 0x13C1 -> EXIT) — ECL RETURN:… | tpov_0050:0aff | CHANGED-logic med | reuse | data / strings moved (14) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:0bbf | 0x152B | 40 | tpov_003c:0b0c | SAME | ECL CMPAND handler | W | PoR port (same code) | tpov_0050:0b52 | CHANGED-minor | reuse | data / strings moved (3) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:0c24 | 0x1590 | 41 | tpov_003c:0b71 | SAME | ECL IFEQ/IFNE/IFLT/IFGT/IFLE/IFGE handler | W | PoR port (same code) | tpov_0050:0bb4 | CHANGED-minor | reuse | data / strings moved (8) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:0c9a | 0x1606 | 33 | tpov_003c:0be7 | SAME | ECL NEWECL handler | W | EclVm.Execute NewEcl ($4BF2 = running id before the fetch, EclVm.cs:800) + golden traces — ECL NEWECL: $4BF2… | tpov_0050:0c2c | CHANGED-logic med | reuse | data / strings moved (6) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:0cf4 | 0x1660 | 129 | tpov_003c:0c41 | CHANGED-logic | ECL LOADFILES/LOADPIECES handler | W | EclMemory.EntryLayoutDue, EclMemory.PiecesLoadedInLoop, EclVm.DoLoadFilesCotab; test | tpov_0050:0c9f | CHANGED-logic med | variant | 131 → 129 instructions (+8 / −10), 1 new branch, calls −1 | W | DoLoadPiecesCok (EclVm; CokProfileTests, s216) |
| tpov_003e:0e84 | 0x17F0 | 43 | tpov_003c:0dd0 | SAME | ECL AND/OR handler | W | PoR port (same code) | tpov_0050:0ea0 | SAME | reuse | data / strings moved (3) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:0ef3 | 0x185F | 35 | tpov_003c:0e3f | SAME | ECL GETTABLE handler | W | PoR port (same code) | tpov_0050:0f0f | SAME | reuse | data / strings moved (4) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:0f51 | 0x18BD | 29 | tpov_003c:0e9d | SAME | ECL SAVETABLE handler | W | PoR port (same code) | tpov_0050:0f6d | SAME | reuse | data / strings moved (2) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:0f9d | 0x1909 | 152 | tpov_003c:0ee9 | CHANGED-minor | ECL VMENU handler | W | EclVm.Execute VMenu -> ClientPlayer.VerticalMenu (count = operand 3) — ECL VMENU handler | tpov_0050:0fb9 | CHANGED-logic | small variant | 151 → 152 instructions (+1 / −0) | P | Curse's EclVm handler runs; CoK's difference (cok-ecl.md sections 2.1 / 4) is not ported |
| tpov_003e:116d | 0x1AD9 | 162 | tpov_003c:10b4 | CHANGED-minor | ECL HMENU handler | W | PoR port (same code) | tpov_0050:1183 | SAME | small variant | 161 → 162 instructions (+1 / −0) | P | Curse's EclVm handler runs; CoK's difference (cok-ecl.md sections 2.1 / 4) is not ported |
| tpov_003e:12fe | 0x1C6A | 37 | tpov_003c:1240 | CHANGED-minor | ECL CLRMON handler | W | PoR port (same code) | tpov_0050:1314 | CHANGED-logic med | small variant | 36 → 37 instructions (+1 / −0) | P | 1C CLRMON: CokEclMonsters.ClearMonsters; CokEclMonsterProgramTests (oracle cok_ecl_monster_oracle.py, 400 cases); EclVm's LOADMON/CLRMON/TREASURE still go to the shared EncounterHost (CokEcl* not wired); runs only in tests until the CoK host |
| tpov_003e:136c | 0x1CD8 | 124 | tpov_003c:12a9 | CHANGED-layout | ECL PARTYSTR handler | W | EclVm.CotabPartyStrength; oracle + test | tpov_0050:137c | CHANGED-logic med | reuse + CoK layout | same code, 9 record field offsets | P | 1D PARTYSTR: EclVm.CotabPartyStrength (CoK offsets); CokEclPartyProgramTests (oracle cok_ecl_party_oracle.py); EclVm Cok set; runs only in tests until the CoK host (CoK Importable=false) |
| tpov_003e:14b9 | 0x1E25 | 32 | tpov_003c:13f6 | SAME | CHKPARTY helper: writes a VM cell (0x814A) | W | PoR port (same code) | tpov_0050:14c1 | CHANGED-minor | reuse |  | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:1517 | 0x1E83 | 240 | tpov_003c:1454 | CHANGED-logic | ECL CHKPARTY handler | W | EclPartyRules.CotabCheckOffset, EclVm | tpov_0050:1521 | CHANGED-logic med | variant | 199 → 240 instructions (+41 / −0), 4 new branches, calls +1 | P | 1E CHKPARTY: CokEclRules.CheckParty; CokEclPartyProgramTests (oracle cok_ecl_party_oracle.py); EclVm Cok set; runs only in tests until the CoK host |
| tpov_003e:17b6 | 0x2122 | 55 | tpov_003c:167e | CHANGED-layout | ECL PSURPRISE handler | W | EclVm | tpov_0050:18fc | CHANGED-logic | reuse + CoK layout | same code, 4 record field offsets | P | 22 PSURPRISE: shared EclVm handler; CokEclPartyProgramTests; EclVm Cok set; runs only in tests until the CoK host |
| tpov_003e:1856 | 0x21C2 | 84 | tpov_003c:171e | SAME | ECL SURPRISE handler | W | EclVm.Execute Surprise (result written to $02CB and lost, EclVm.cs:963) — ECL SURPRISE: two 1d6 rolls, result… | tpov_0050:1998 | CHANGED-logic | reuse |  | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:191c | 0x2288 | 223 | tpov_003c:17e4 | CHANGED-logic | ECL COMBAT handler | W | ClientAudio.OverlayLoadBegin, EclAreaLoopRules.CombatEndGameModes, EclProfiles; test | tpov_0050:1a60 | CHANGED-logic | variant | 203 → 223 instructions (+21 / −1), 5 new branches, calls +1 (1 to Curse-only routines) | P | Curse's EclVm handler runs; CoK's difference listed in cok-ecl.md section 4, body not read `[?]` |
| tpov_003e:1c69 | 0x25D5 | 57 | tpov_003c:1ae5 | SAME | ECL ONGOTO/ONGOSUB handler | W | PoR port (same code) | tpov_0050:1d85 | SAME | reuse | data / strings moved (5) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:1d21 | 0x268D | 564 | tpov_003c:1b9d | CHANGED-logic med | ECL TREASURE handler | W | EncounterHost.Treasure -> EncounterRules.RandomItemTypeCotab (48/49 -> 59, 61-85 -> 61, 86-92 -> 62, 93-98 d1… | tpov_0050:1e3d | CHANGED-logic | variant | 389 → 564 instructions (+191 / −16), 52 new branches, calls +5 | P | 27 TREASURE: CokEclTreasure.Run/RollType; item maker tpov_00b3:1039 and naming pass tpov_00e6:0488 are seams; CokEclMonsterProgramTests (oracle cok_ecl_monster_oracle.py, 400 cases); EclVm's LOADMON/CLRMON/TREASURE still go to the shared EncounterHost (CokEcl* not wired); runs only in tests until the CoK host |
| tpov_003e:229e | 0x2C0A | 78 | tpov_003c:1f76 | CHANGED-layout | ECL ROB handler | W | EclPartyRules.Rob, EclVm | tpov_0050:23d1 | CHANGED-logic | reuse + CoK layout | same code, 4 record field offsets | P | 28 ROB: CokEclRules.Rob; CokEclPartyProgramTests (oracle); EclVm Cok set; runs only in tests until the CoK host; Unready seam unbound |
| tpov_003e:23e5 | 0x2D51 | 642 | tpov_003c:20bd | CHANGED-constants | ECL ENCMENU handler | W | EncounterHost.EncounterMenu -> EncounterRules.CotabMenuLook (close-up animation only in 3D and not over PIC 8… | tpov_0050:2511 | CHANGED-logic | small variant | same code, 1 constant | P | Curse's EclVm handler runs; CoK's difference (cok-ecl.md sections 2.1 / 4) is not ported |
| tpov_003e:2adf | 0x344B | 66 | tpov_003c:27b7 | SAME | ECL PARLEY handler | W | PoR port (same code) | tpov_0050:2c0e | SAME | reuse | data / strings moved (3) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:2b7e | 0x34EA | 61 | tpov_003c:2856 | CHANGED-layout | ECL FINDITEM handler | W | PoR port (same code) | tpov_0050:2cad | CHANGED-logic med | reuse + CoK layout | same code, 4 record field offsets | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:2c33 | 0x359F | 6 | tpov_003c:290b | SAME med | ECL DELAY handler | W | ClientPlayer | tpov_0050:2d56 | CHANGED-minor med | reuse | data / strings moved (1) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:2c80 | 0x35EC | 307 | tpov_003c:2958 | CHANGED-minor | ECL DAMAGE handler | W | EclPartyRules | tpov_0050:2d82 | CHANGED-logic med | small variant | 305 → 307 instructions (+2 / −0) | P | 2E DAMAGE: CokEclRules.Damage; CokEclPartyProgramTests (oracle); EclVm Cok set; runs only in tests until the CoK host; ToHit/Save seams unbound |
| tpov_003e:2fe1 | 0x394D | 11 | tpov_003c:2cb6 | SAME med | ECL SPRITEOFF handler | W | EncounterHost.SpriteOff (sprite shown: redraw, SpriteShown / PictureShown cleared); RestoreView for tpov_010d… | tpov_0050:3106 | CHANGED-minor | reuse | data / strings moved (5) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:3005 | 0x3971 | 22 | tpov_003c:2cda | SAME | ECL CLOCK handler | W | IEclHost, AreaHost.AdvanceClock; test | tpov_0050:312c | SAME | reuse |  | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:303a | 0x39A6 | 13 | tpov_003c:2d0f | SAME | ECL PRINTRET handler | W | PoR port (same code) | tpov_0050:3161 | CHANGED-minor | reuse | data / strings moved (7) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:3063 | 0x39CF | 25 | tpov_003c:2d38 | CHANGED-logic | ECL CLEARBOX handler | W | ClientPlayer.ClearBoxCotab, ClientPlayer, ExploreScreen; test | tpov_0050:318c | CHANGED-minor | variant | 22 → 25 instructions (+3 / −0), 1 new branch | P | Curse's EclVm handler runs; CoK's own block read in cok-ecl.md section 7 (G3), not ported |
| tpov_003e:30b6 | 0x3A22 | 44 | tpov_003c:2d7f | CHANGED-logic | ECL WHO handler | W | PoR port (same code) | tpov_0050:31e1 | SAME | variant | 36 → 44 instructions (+8 / −0) | P | Curse's EclVm handler runs; CoK's difference (cok-ecl.md sections 2.1 / 4) is not ported |
| tpov_003e:311c | 0x3A88 | 36 | tpov_003c:2dca | CHANGED-layout | ECL ADDNPC handler | W | EclVm.DoAddNpcCotab | tpov_0050:3247 | CHANGED-minor | reuse + CoK layout | same code, 1 record field offset | P | 36 ADDNPC: EclVm.DoAddNpcCotab with CoK seams (no icon load [?]); EclVm Cok set; runs only in tests until the CoK host |
| tpov_003e:318b | 0x3AF7 | 97 | tpov_003c:2e33 | CHANGED-logic | ECL SPELL handler | W | EclPartyRules.CotabSpell, EclVm | tpov_0050:32ba | CHANGED-logic | variant | 83 → 97 instructions (+16 / −2), 2 new branches, calls +2 (1 to Curse-only routines) | P | 3B SPELL: CokEclRules.Spell; CokEclPartyProgramTests (oracle); EclVm Cok set; runs only in tests until the CoK host |
| tpov_003e:329b | 0x3C07 | 121 | tpov_003c:2f23 | CHANGED-logic med | ECL CALL handler | W | ClientPlayer, PictureAnimation.CallStep; test | tpov_0050:33c6 | CHANGED-minor | variant | 124 → 121 instructions (+12 / −15), 1 new branch, calls +3 (2 to Curse-only routines) −2 | P | Curse's EclVm handler runs; CoK's own block read in cok-ecl.md section 7 (G3), not ported |
| tpov_003e:3403 | 0x3D6F | 34 | tpov_003c:3094 | CHANGED-logic med | see `camp.md` The camp: rest, magic, save and alter (Pool of Radiance, DOS v1.3) | W | ClientPlayer, EclVm.RunCampCommand, EclVm; test | tpov_0050:352b | CHANGED-minor | variant | 24 → 34 instructions (+10 / −0), 3 new branches, calls +1 (1 to Curse-only routines) | P | cited in a spec only |
| tpov_003e:3473 | 0x3DDF | 53 | tpov_003c:30fe | CHANGED-logic `low` | ECL PROGRAM handler | W | EclVm, EclVm.LeaveArea, EclVm.GameEnded; test | tpov_0050:3596 | CHANGED-logic | variant | 103 → 53 instructions (+9 / −59), 1 new branch, calls −8 | P | Curse's EclVm handler runs; CoK's own block read in cok-ecl.md section 7 (G3), not ported |
| tpov_003e:3516 | 0x3E82 | 4 | — | NEW |  |  |  | tpov_0050:363d | CHANGED-minor `low` | SotSB variant |  | P | Curse's EclVm handler runs; CoK's difference (cok-ecl.md sections 2.1 / 4) is not ported |
| tpov_003e:351b | 0x3E87 | 19 | tpov_003c:3271 | SAME | called by the ECL dispatcher: a Curse-only opcode handler | W | EclVm.DoDump (opcode 3E DUMP, cotab-ecl.md table) + CotabProfileTests — ECL DUMP: current member leaves the p… | tpov_0050:3644 | CHANGED-minor med | reuse | data / strings moved (7) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:354f | 0x3EBB | 34 | tpov_003c:32a5 | SAME | called by the ECL dispatcher: a Curse-only opcode handler | W | EclVm.Execute FindSpecial (opcode 3F, EclCharacter.HasEffect) + CotabProfileTests — ECL FIND SPECIAL: flags c… | tpov_0050:3677 | CHANGED-minor | reuse | data / strings moved (5) | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:35a3 | 0x3F0F | 75 | tpov_003c:32f9 | CHANGED-logic med | called by the ECL dispatcher: a Curse-only opcode handler | W | EclVm; test | tpov_0050:36c8 | CHANGED-logic med | variant | 56 → 75 instructions (+20 / −1), 2 new branches, calls +1 | P | 40 DESTROY ITEMS: CokEclRules.DestroyItems; CokEclPartyProgramTests (oracle); EclVm Cok set; runs only in tests until the CoK host; Unready/Recalc seams unbound |
| tpov_003e:36dc | 0x4048 | 150 | — | NEW |  |  |  | tpov_0050:37f4 | CHANGED-logic | SotSB variant |  | P | 41 ADD EP: CokEclRules.AddEp (k=0 divide fixed, original-bugs.md); CokEclPartyProgramTests (oracle); EclVm Cok set; runs only in tests until the CoK host |
| tpov_003e:386d | 0x41D9 | 293 | tpov_003c:33a2 | CHANGED-logic | ECL opcode dispatcher (compare chain on DS:6F7F) | W | test | tpov_0050:3980 | CHANGED-minor | variant | 288 → 293 instructions (+5 / −0), 1 new branch, calls +2 (2 to Curse-only routines) −1 | P | Curse's EclVm handler runs; CoK's difference (cok-ecl.md sections 2.1 / 4) is not ported |
| tpov_003e:3add | 0x4449 | 38 | tpov_003c:3607 | CHANGED-logic med | ECL run loop | W | EclVm.RunCampCommand, EclVm.LeaveArea; test | tpov_0050:3bf2 | CHANGED-minor | variant | 39 → 38 instructions (+8 / −9), calls +1 (1 to Curse-only routines) −2 | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:3b47 | 0x44B3 | 69 | tpov_003c:3677 | CHANGED-layout | after a script switch: vector 4, then 0 and 1 | W | ClientPlayer.ViewHeld, EclVm, EclVm.RunCampCommand; test | tpov_0050:3c5c | CHANGED-logic med | reuse + CoK layout | same code, 1 text | W | the `Cok` handler set runs Curse's EclVm handler (cok-ecl.md section 4; CokProfileTests) |
| tpov_003e:3c28 | 0x4594 | 236 | tpov_003c:3758 | CHANGED-logic med | area loop (vectors 0/1, steps, party-defeated exit) | W | EclMemory.EntryLayoutDue, EclMemory.PiecesLoadedInLoop, EclVm.RunAreaEntry; test | tpov_0050:3db9 | CHANGED-logic med | variant | 206 → 236 instructions (+40 / −10), 2 new branches, calls +1 | P | Curse's EclVm handler runs; CoK's difference listed in cok-ecl.md section 4, body not read `[?]` |
| tpov_003e:3f30 | 0x489C | 4 | tpov_003c:3a05 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0050:40f6 | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_0044, GAME.OVR 0x5135–0x6213: shops, items & treasure (12 rules rows: SAME 2, CHANGED 10, NEW 0)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0044:0045 | 0x517A | 42 | tpov_0042:0045 | SAME | see `shop-format.md` Temple | W | PoR port (same code) | tpov_0113:673d | CHANGED-logic `low` | reuse | data / strings moved (2) | P | CokTemple.Run (cure-anyway question); CokTempleProgramTests (cok_temple_oracle.py, 400 cures); docs/re/cok-items.md section 7; needs the CoK host (no live caller) |
| tpov_0044:00f2 | 0x5227 | 139 | tpov_0042:00f1 | CHANGED-layout | see `shop-format.md` Price checks | W | CotabVenues.Pay | — |  | reuse + CoK layout | same code, 1 text | P | CokTemple.Pay / CokShop.Pay (pool remainder kept 32-bit, original bug fixed); CokTempleProgramTests; section 7; needs the CoK host (no live caller) |
| tpov_0044:027f | 0x53B4 | 53 | tpov_0042:027e | CHANGED-layout | temple cure blindness: 33 removed through 0x2AF10 | W | VenueScreens.CotabHeal, CotabVenues.Run; oracle | tpov_006c:0016 | CHANGED-logic `low` | reuse + CoK layout | same code, 1 text | P | CokTemple.Run Blindness; CokTempleProgramTests; section 7; needs the CoK host (no live caller) |
| tpov_0044:0323 | 0x5458 | 80 | tpov_0042:0322 | CHANGED-logic | temple cure 1: six effects (DS:0114) removed through 0x2AF10 under the lock DS:681F | W | CotabVenues.Run Cure.Disease (lock DS:6FB6) + CotabVenueProgramTests (cotab-shops.md 4) — temple cure disease… | tpov_006c:00a3 | CHANGED-logic `low` | variant | 75 → 80 instructions (+5 / −0), calls +1 | P | CokTemple.Run Disease; CokTempleProgramTests; section 7; needs the CoK host (no live caller) |
| tpov_0044:044c | 0x5581 | 209 | tpov_0042:043b | CHANGED-logic | temple cures 2–4: heal 1d8 / 2d8+1 / 3d8+3 through 0x2C647 (flag 0; handler 0x4E revives) | W | CotabVenues.Run CureLight.. / Heal (Curse heal 23d5, new row 5) + CotabVenueProgramTests — temple wound cures… | — |  | variant | 192 → 209 instructions (+17 / −0), 1 new branch | P | CokTemple.Run CureLight/Serious/Critical/Heal (Heal disease lock fixed); CokTempleProgramTests; section 7; needs the CoK host (no live caller) |
| tpov_0044:0688 | 0x57BD | 198 | tpov_0042:0636 | CHANGED-logic med | temple raise dead: 32 and 55 removed through 0x2AF10 under DS:681F, HP / Con / max-HP rul… | W | CotabVenues raise dead (Con / max-HP rule, s105/s61 fixes) + CotabVenueProgramTests — temple raise dead: effe… | tpov_006c:04c7 | CHANGED-logic `low` | variant | 175 → 198 instructions (+25 / −2), 5 new branches, calls +2 | P | CokTemple.Run RaiseDead (race refusal, max-HP rule on CoK offsets; Curse s61/s105 Con fixes not applied [?]); CokTempleProgramTests; section 7; needs the CoK host (no live caller) |
| tpov_0044:0924 | 0x5A59 | 90 | tpov_0042:088b | CHANGED-logic | temple cure poison: 55, 22, 15 removed through 0x2AF10 under DS:681F (s51 decision: every… | W | PoR port (same code) | tpov_006c:0732 | CHANGED-logic `low` | variant | 77 → 90 instructions (+14 / −1), 3 new branches | P | CokTemple.Run Poison; CokTempleProgramTests; section 7; needs the CoK host (no live caller) |
| tpov_0044:0a44 | 0x5B79 | 72 | tpov_0042:0974 | CHANGED-layout | temple remove curse (DS:6C95 := member, spell routine 0x29558) | W | PoR port (same code) | tpov_006c:0846 | CHANGED-logic `low` | reuse + CoK layout | same code, 2 record field offsets, 1 text | P | CokTemple.Run RemoveCurse (tpov_00ba:35f5 through ICokTempleCalls); CokTempleProgramTests; section 7; needs the CoK host (no live caller) |
| tpov_0044:0b32 | 0x5C67 | 46 | tpov_0042:0a62 | CHANGED-layout | temple stone to flesh | W | PoR port (same code) | tpov_006c:092b | CHANGED-logic `low` | reuse + CoK layout | same code, 5 record field offsets, 1 text | P | CokTemple.Run StoneToFlesh; CokTempleProgramTests; section 7; needs the CoK host (no live caller) |
| tpov_0044:0be1 | 0x5D16 | 220 | tpov_0042:0b11 | CHANGED-constants | temple heal list | W | VenueScreens, CotabVenues, CotabTextCatalog.TempleKey; oracle | tpov_006c:09c5 | CHANGED-logic | small variant | same code, 1 constant, 3 text | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0044:0ea9 | 0x5FDE | 241 | tpov_0042:0dd9 | CHANGED-logic | temple | W | oracle | tpov_006c:0c89 | CHANGED-minor | variant | 250 → 241 instructions (+9 / −18), calls reordered | U |  |
| tpov_0044:10da | 0x620F | 4 | tpov_0042:101f | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_006c:0eb7 | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_0047, GAME.OVR 0x62FE–0x7E4D: combat (11 rules rows: SAME 2, CHANGED 8, NEW 1)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0047:0037 | 0x6335 | 280 | tpov_0045:0037 | CHANGED-logic | after combat: experience share | W | AfterCombat.ShareCotab, EncounterState.CotabLastShare | tpov_0072:0000 | CHANGED-logic med | variant | 276 → 280 instructions (+4 / −0), 1 new branch | P | cited in a spec only |
| tpov_0047:0379 | 0x6677 | 169 | tpov_0045:036a | CHANGED-logic | after combat: award | W | AfterCombat.ExperienceForCotab, AfterCombat.AwardCotab | tpov_0072:032b | CHANGED-logic med | variant | 165 → 169 instructions (+4 / −0), 1 new branch | U |  |
| tpov_0047:0574 | 0x6872 | 343 | tpov_0045:0556 | CHANGED-constants | see `start-menu.md` After combat | W | AfterCombat.ResultsCotab | tpov_0072:0518 | CHANGED-logic med | small variant | same code, 1 array base not in the data map, 60 record field offsets, 1 constant | U |  |
| tpov_0047:0b23 | 0x6E21 | 290 | tpov_0045:0abc | CHANGED-logic | see `combat-format.md` After combat | W | VenueScreens, AfterCombat.CotabSummary, AfterCombatOutcome.Summary; oracle + test | tpov_0072:09d7 | CHANGED-logic `low` | variant | 249 → 290 instructions (+41 / −0), 2 new branches, calls +4 | U |  |
| tpov_0047:0df1 | 0x70EF | 92 | tpov_0045:0d2b | CHANGED-minor | see `combat-format.md` After combat | W | VenueScreens.CotabItemPageFirstRow; test | tpov_0072:0bf4 | CHANGED-logic | small variant | 90 → 92 instructions (+2 / −0) | U |  |
| tpov_0047:0ec5 | 0x71C3 | 100 | tpov_0045:0dfc | SAME | see `combat-format.md` After combat | W | PoR port (same code) | tpov_0072:0cc7 | CHANGED-logic med | reuse | data / strings moved (8) | U |  |
| tpov_0047:1493 | 0x7791 | 93 | tpov_0045:13c7 | CHANGED-logic | after combat: removal of the monsters | W | AfterCombat.CleanupCotab | tpov_0072:12b1 | CHANGED-logic med | variant | 78 → 93 instructions (+16 / −1), 4 new branches | U |  |
| tpov_0047:1618 | 0x7916 | 225 | tpov_0045:150e | CHANGED-minor | see `combat-format.md` After combat | W | Msg, VenueScreens, CotabTextCatalog; oracle + test | tpov_0072:152b | CHANGED-logic | small variant | 223 → 225 instructions (+2 / −0) | U |  |
| tpov_0047:185f | 0x7B5D | 66 | — | NEW |  |  |  | — |  | new port |  | U |  |
| tpov_0047:1968 | 0x7C66 | 166 | tpov_0045:17a2 | CHANGED-logic | after combat | W | ClientPlayer, AfterCombat.FinishCotab, CotabFlags.RunCotab; oracle + test | tpov_0072:17b8 | CHANGED-logic med | variant | 159 → 166 instructions (+7 / −0), calls +1 (1 to Curse-only routines) | U |  |
| tpov_0047:1b4b | 0x7E49 | 4 | tpov_0045:1973 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0072:1996 | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_004a, GAME.OVR 0x7F62–0x89A6: shops, items & treasure (5 rules rows: SAME 2, CHANGED 3, NEW 0)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_004a:004e | 0x7FB0 | 318 | tpov_0048:004e | SAME | see `por-art-formats.md` Amiga program reads (s19; hunks numbered from 0 in file order) | W | VenueScreens.CotabItemPageFirstRow, CotabVenues.ListPrice, CotabVenues.ListRow; test | tpov_0079:0033 | CHANGED-logic | reuse | data / strings moved (9) | P | CokShop.ListPrice (value 0 -> 1); trapped in cok_buy_oracle.py (nested list procedure), read; section 8; needs the CoK host (no live caller) |
| tpov_004a:034c | 0x82AE | 94 | tpov_0048:034c | CHANGED-layout | see `combat-format.md` After combat | W | PoR port (same code) | tpov_0079:0338 | CHANGED-logic | reuse + CoK layout | same code, 4 record field offsets | P | CokShop.Buy copy step (carry check tpov_00a8:32b0 a seam); CokShopBuyProgramTests; section 8; needs the CoK host (no live caller) |
| tpov_004a:0484 | 0x83E6 | 245 | tpov_0048:0474 | CHANGED-logic med | see `combat-format.md` Shop | W | VenueScreens.CotabBuy, CotabVenues.BuyPrice, BuyResult.Buy; oracle | tpov_0079:0469 | CHANGED-logic med | variant | 161 → 245 instructions (+88 / −4), 7 new branches, calls +16 | P | CokShop.ClassPrice/BuyPrice/Buy (other-class stale price fixed); CokShopBuyProgramTests (cok_buy_oracle.py, 400 cases); section 8; needs the CoK host (no live caller) |
| tpov_004a:07da | 0x873C | 262 | tpov_0048:06e7 | CHANGED-logic | shop | W | oracle | tpov_0079:0804 | CHANGED-logic | variant | 269 → 262 instructions (+5 / −12), calls reordered | P | cited in a spec only |
| tpov_004a:0a40 | 0x89A2 | 4 | tpov_0048:095e | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0079:0ac3 | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_004e, GAME.OVR 0x8A41–0xAC3A: script opcodes (32 rules rows: SAME 20, CHANGED 12, NEW 0)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_004e:0032 | 0x8A73 | 119 | tpov_004c:0032 | SAME | operand loader | W | EclOpcodes; oracle | tpov_007d:0000 | CHANGED-logic | reuse | data / strings moved (22) | P | cited in a spec only |
| tpov_004e:0168 | 0x8BA9 | 57 | tpov_004c:0168 | SAME | see `ecl-format.md` Operand encoding | W | EclProfiles; oracle | tpov_007d:0138 | CHANGED-minor | reuse | data / strings moved (3) | P | cited in a spec only |
| tpov_004e:01e8 | 0x8C29 | 131 | tpov_004c:01e8 | CHANGED-minor | script init | W | EclVm, EclAreaLoopRules.InitStoresViewFlagRaw, EclProfiles; test | tpov_007d:01b9 | CHANGED-minor | small variant | 133 → 131 instructions (+0 / −2) | P | cited in a spec only |
| tpov_004e:0361 | 0x8DA2 | 92 | tpov_004c:036c | SAME | script file loader (ECL<d>) | W | EclProfiles, CotabSaveGame.ScriptAreaMismatches | tpov_007d:032c | CHANGED-logic | reuse | data / strings moved (7) | P | cited in a spec only |
| tpov_004e:0437 | 0x8E78 | 36 | tpov_004c:0442 | CHANGED-constants | loads a character record by number (GetMem 0x1A6, LoadChar tpov_00a1:329c) and returns tw… | W | EncounterHost.LoadMonster | tpov_007d:040c | CHANGED-logic med | small variant | same code, 4 record field offsets, 1 constant | P | cited in a spec only |
| tpov_004e:04a9 | 0x8EEA | 52 | tpov_004c:04b4 | SAME | see `ecl-format.md` View distance | W | test | tpov_007d:0478 | SAME | reuse | data / strings moved (2) | U |  |
| tpov_004e:0538 | 0x8F79 | 21 | tpov_004c:0543 | SAME | see `combat-format.md` Shop | W | EncounterHost.DrawCotab, EncounterHost, EncounterHost.PictureCotab | tpov_007d:0507 | CHANGED-minor | reuse | data / strings moved (3) | U |  |
| tpov_004e:0575 | 0x8FB6 | 117 | tpov_004c:0580 | SAME | encounter draw | W | EncounterHost.DrawCotab; test | tpov_007d:0546 | CHANGED-logic | reuse | data / strings moved (25) | U |  |
| tpov_004e:06cc | 0x910D | 16 | tpov_004c:06d7 | SAME | lo/hi → word | W | EclVm; oracle | tpov_007d:06b4 | CHANGED-minor | reuse |  | U |  |
| tpov_004e:06f0 | 0x9131 | 16 | tpov_004c:06fb | SAME | see `ecl-format.md` Operand encoding | W | PoR port (same code) | tpov_007d:06d9 | SAME | reuse |  | U |  |
| tpov_004e:0718 | 0x9159 | 28 | tpov_004c:0723 | SAME | see `ecl-format.md` VM memory map | W | EclProfiles | tpov_007d:0701 | SAME | reuse |  | P | cited in a spec only |
| tpov_004e:0773 | 0x91B4 | 35 | tpov_004c:077e | CHANGED-layout | position of a character record in the party list (linked list, next pointer at +0x189), 0… | W | PoR port (same code) | tpov_007d:075c | CHANGED-logic med | reuse + CoK layout | same code, 2 record field offsets | P | cited in a spec only |
| tpov_004e:07d9 | 0x921A | 359 | tpov_004c:07e4 | CHANGED-logic med | see `ecl-format.md` Where the scripts live | W | EclMemory.TryRedirectReadCotab, EclCharacterView | tpov_007d:07bd | CHANGED-logic med | variant | 292 → 359 instructions (+73 / −6), 13 new branches | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_004e:0c00 | 0x9641 | 165 | tpov_004c:0b4f | CHANGED-logic | see `ecl-format.md` Where the scripts live | W | EclMemory.WriteSideEffectsCotab, EclMemory.TryRedirectReadCotab, EclCharacterView | tpov_007d:0cad | CHANGED-logic | variant | 163 → 165 instructions (+10 / −8), 1 new branch | P | cited in a spec only |
| tpov_004e:0e06 | 0x9847 | 157 | tpov_004c:0d52 | SAME | see `ecl-format.md` Other handlers read in the program (2026-11-17) | W | EclMemory.GameMode, EclMemory, EclAreaLoopRules.ViewFlagGameModes; oracle + test | tpov_007d:0ec7 | CHANGED-logic | reuse | data / strings moved (26) | P | cited in a spec only |
| tpov_004e:0fca | 0x9A0B | 138 | tpov_004c:0f16 | CHANGED-logic | see `ecl-format.md` VM memory map | W | test | tpov_007d:107e | CHANGED-minor | variant | 125 → 138 instructions (+13 / −0), 2 new branches | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_004e:1138 | 0x9B79 | 189 | tpov_004c:105d | SAME | see `ecl-format.md` SAVE of text | W | EclMemory; test | tpov_007d:11f1 | SAME | reuse | data / strings moved (9) | U |  |
| tpov_004e:1354 | 0x9D95 | 166 | tpov_004c:1279 | SAME | see `ecl-format.md` Operand encoding | W | PoR port (same code) | tpov_007d:140d | SAME | reuse | data / strings moved (8) | U |  |
| tpov_004e:14fc | 0x9F3D | 229 | tpov_004c:1421 | SAME | see `ecl-format.md` Operand encoding | W | test | tpov_007d:15b5 | SAME | reuse | data / strings moved (19) | U |  |
| tpov_004e:176e | 0xA1AF | 98 | tpov_004c:1693 | SAME | see `por-art-formats.md` Amiga program reads (s19; hunks numbered from 0 in file order) | W | PoR port (same code) | tpov_007d:1827 | SAME | reuse | data / strings moved (1) | U |  |
| tpov_004e:1885 | 0xA2C6 | 100 | tpov_004c:17aa | SAME | see `combat-format.md` After combat | W | ClientPlayer.HorizontalMenu | tpov_007d:193e | CHANGED-logic | reuse | data / strings moved (3) | U |  |
| tpov_004e:1990 | 0xA3D1 | 71 | tpov_004c:18ae | CHANGED-minor | see `ecl-format.md` Other handlers read in the program (2026-11-17) | W | PoR port (same code) | tpov_007d:1a5f | SAME | small variant | 67 → 71 instructions (+4 / −0), calls +1 | U |  |
| tpov_004e:1a27 | 0xA468 | 86 | tpov_004c:193b | SAME | see `ecl-format.md` Instructions and control flow | W | PoR port (same code) | tpov_007d:1af6 | CHANGED-minor | reuse | data / strings moved (7) | U |  |
| tpov_004e:1afd | 0xA53E | 36 | tpov_004c:1a11 | SAME | see `ecl-format.md` Instructions and control flow | W | PoR port (same code) | tpov_007d:1bc9 | CHANGED-minor | reuse | data / strings moved (7) | U |  |
| tpov_004e:1b63 | 0xA5A4 | 47 | tpov_004c:1a77 | SAME | GOSUB push | W | PoR port (same code) | tpov_007d:1c2e | CHANGED-logic | reuse | data / strings moved (19) | U |  |
| tpov_004e:1bed | 0xA62E | 51 | tpov_004c:1b01 | SAME | see `combat-format.md` CALL ids (handler | W | EclProfiles, EncounterHost; test | tpov_007d:1cb8 | CHANGED-minor | reuse | data / strings moved (21) | P | cited in a spec only |
| tpov_004e:1c7c | 0xA6BD | 81 | tpov_004c:1def | CHANGED-layout | the robbery: each of the seven coin / valuables words at +0xFB…+0x107 recomputed through… | W | EclPartyRules.Rob, EclPartyRules.RobMoney | tpov_007d:1d49 | CHANGED-minor | reuse + CoK layout | same code, 14 record field offsets | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_004e:1da9 | 0xA7EA | 68 | tpov_004c:1f1c | CHANGED-logic | see `ecl-format.md` Party, damage and text-box opcodes (program read s11, 2026-11-17) | W | EclPartyRules.Rob | tpov_007d:1e78 | CHANGED-logic | variant | 62 → 68 instructions (+6 / −0), 1 new branch, calls +1 | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_004e:1e74 | 0xA8B5 | 139 | tpov_004c:1fd2 | CHANGED-logic | see `ecl-format.md` Instructions and control flow | W | test | tpov_007d:1f3d | CHANGED-minor | variant | 137 → 139 instructions (+2 / −0), 1 new branch | P | cited in a spec only |
| tpov_004e:1f8b | 0xA9CC | 74 | tpov_004c:20e5 | CHANGED-layout | see `ecl-format.md` Encounters (program read 2026-11-17) | W | PoR port (same code) | tpov_007d:2056 | CHANGED-logic med | reuse + CoK layout | same code, 5 record field offsets | U |  |
| tpov_004e:20a6 | 0xAAE7 | 134 | tpov_004c:2200 | CHANGED-layout | see `ecl-format.md` Party, damage and text-box opcodes (program read s11, 2026-11-17) | W | oracle | tpov_007d:210d | CHANGED-logic | reuse + CoK layout | same code, 2 record field offsets | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_004e:21f5 | 0xAC36 | 4 | tpov_004c:234f | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_007d:225f | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_0058, GAME.OVR 0xAD57–0xC3AE: combat (14 rules rows: SAME 2, CHANGED 10, NEW 2)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0058:004b | 0xADA2 | 95 | tpov_0057:004b | CHANGED-logic med | fight clean-up: frees the creature list and the arena | — |  | tpov_0089:0000 | CHANGED-logic med | not ported (N) | 59 → 95 instructions (+36 / −0), 4 new branches, calls +3 (1 to Curse-only routines) −1 | N | Curse partner N |
| tpov_0058:0172 | 0xAEC9 | 101 | tpov_0057:0100 | CHANGED-logic med | the fight (top level) | W | EncounterHost, Fight, FightPlacement; oracle + test | tpov_0089:011d | CHANGED-logic med | variant | 67 → 101 instructions (+42 / −8), 3 new branches, calls +3 (2 to Curse-only routines) −2 | P | Fight.StartRoundsCok/RoundCok (Fight.cs seam); CokFightLoopTests.A_round_gives_each_creature_one_turn_at_most; docs/re/cok-combat.md section 1; fight runs only in the fixture until the CoK host |
| tpov_0058:02a0 | 0xAFF7 | 130 | — | NEW |  |  |  | tpov_0089:0741 | CHANGED-logic med | SotSB variant |  | P | FightRules.TurnOrderSotsb reused from RoundCok (same rule, 0x41/0x48); docs/re/cok-combat.md section 1; fight runs only in the fixture until the CoK host |
| tpov_0058:040b | 0xB162 | 105 | tpov_0057:0281 | CHANGED-logic | see `combat-format.md` Data the combat code uses | W | CombatChooser, Fight, Fight.CotabTriggerNoSpellYet | tpov_0089:089e | CHANGED-minor | variant | 102 → 105 instructions (+9 / −6) | P | Fight.Turn (Curse :0281 unchanged); docs/re/cok-combat.md section 1; fight runs only in the fixture until the CoK host |
| tpov_0058:0573 | 0xB2CA | 273 | tpov_0057:03ec | CHANGED-logic | see `combat-format.md` The fight | W | CombatChooser.AnswerStepNorth, CombatScreen, FightCommand; oracle + test | tpov_0089:0a05 | CHANGED-logic | variant | 301 → 273 instructions (+14 / −42), 2 new branches, calls +2 −6 | P | cited in a spec only |
| tpov_0058:08d5 | 0xB62C | 243 | tpov_0057:0788 | CHANGED-logic med | see `combat-format.md` Program units of the fight | W | FightMenu.CotabNoMagicCell, FightMenu.CotabMenuKey | tpov_0089:0d63 | CHANGED-logic med | variant | 200 → 243 instructions (+43 / −0), 3 new branches, calls +6 | P | Fight.CokMenu.cs: spells over slots 0..0x39, Turn while +0x11 < DS:8859 (CokUndeadLoaded stands in [?]); fight runs only in tests until the CoK host |
| tpov_0058:0b6d | 0xB8C4 | 113 | tpov_0057:09b3 | CHANGED-logic | see `combat-format.md` The fight | W | EffectHandlers, Fight, PorGame; test | tpov_0089:0f61 | CHANGED-logic | variant | 112 → 113 instructions (+3 / −2) | P | Fight.EndOfRound (Curse :09b3 unchanged); docs/re/cok-combat.md section 1; fight runs only in the fixture until the CoK host |
| tpov_0058:0cad | 0xBA04 | 62 | — | NEW |  |  |  | tpov_0089:10a0 | CHANGED-logic | SotSB variant |  | U |  |
| tpov_0058:0d9c | 0xBAF3 | 321 | tpov_0057:0b26 | CHANGED-logic med | see `combat-format.md` Program units of the fight | W | FightMenu.CotabStepKey, FightMenu.MoveCotab, FightMoves.StepCotab; oracle | tpov_0089:1194 | CHANGED-logic | variant | 357 → 321 instructions (+19 / −55), 6 new branches, calls +1 (1 to Curse-only routines) −7 | U |  |
| tpov_0058:1117 | 0xBE6E | 67 | tpov_0057:0f03 | CHANGED-layout | see `combat-format.md` Program units of the fight | W | PoR port (same code) | tpov_0089:1515 | CHANGED-minor | reuse + CoK layout | same code, 1 record field offset | U |  |
| tpov_0058:121c | 0xBF73 | 239 | tpov_0057:1003 | CHANGED-logic med | see `combat-format.md` Program units of the fight | W | FightMenu Done/Guard/Delay/Bandage/Speed on Curse offsets (cotab-fight.md "Done, Speed, Quick"); cotab_menu_o… | tpov_0089:1614 | CHANGED-logic med | variant | 173 → 239 instructions (+67 / −1), 4 new branches, calls +5 | U |  |
| tpov_0058:14cf | 0xC226 | 133 | tpov_0057:11fa | SAME | see `combat-format.md` Program units of the fight | W | CotabLoadResult.Ds4FD7 | tpov_0089:188c | SAME | reuse | data / strings moved (13) | U |  |
| tpov_0058:1604 | 0xC35B | 23 | tpov_0057:132f | CHANGED-layout | see `combat-format.md` Program units of the fight | W | PoR port (same code) | tpov_0089:19c1 | CHANGED-minor | reuse + CoK layout | same code, 6 record field offsets | U |  |
| tpov_0058:1653 | 0xC3AA | 4 | tpov_0057:137e | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0089:1a12 | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_005b, GAME.OVR 0xC527–0xE08B: combat (15 rules rows: SAME 1, CHANGED 14, NEW 0)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_005b:004b | 0xC572 | 186 | tpov_005a:004b | CHANGED-layout | see `combat-format.md` The fight | W | MonsterAi; oracle | tpov_0090:000f | CHANGED-logic | reuse + CoK layout | same code, 9 record field offsets | P | read: differs from Curse only in constants/tables the CoK kit holds (docs/plan/lanes/s219-B2.md); fight runs only in tests until the CoK host |
| tpov_005b:024b | 0xC772 | 37 | tpov_005a:024b | CHANGED-logic med | see `combat-format.md` The fight | W | MonsterAi.IsClericCotab; oracle + test | tpov_0100:3cda | CHANGED-logic `low` | variant | [?] via SotSB the Curse partner is tpov_00af:35f0; 33 → 37 instructions (+6 / −2), 1 new branch | P | MonsterAi.TryTurnUndeadCok; CokFightAiTests (ai_gate.json); turn itself still Curse's (CokTurnTarget/CokTurn seams unfilled); fight runs only in tests until the CoK host |
| tpov_005b:02b7 | 0xC7DE | 98 | tpov_005a:02af | CHANGED-constants | see `combat-format.md` The fight | W | IFightSpells, FightSpells.AiSaveInfo, MonsterAi.AreaBlockedCotab; oracle | tpov_0090:01f0 | CHANGED-logic | small variant | same code, 3 array base not in the data maps, 2 record field offsets | P | constants/table bases only (normalised diff against Curse), Curse code with the CoK kit; no own assertion yet; docs/re/cok-combat.md section 5; fight runs only in the fixture until the CoK host |
| tpov_005b:03b9 | 0xC8E0 | 97 | tpov_005a:03b1 | CHANGED-constants | see `combat-format.md` The fight | W | MonsterAi.DecideCast (cotab-fight.md AI table: no difference but table bases DS:37E9-37EB); trapped in cotab_… | tpov_0090:02f0 | CHANGED-constants | small variant | same code, 3 array base not in the data maps | P | constants/table bases only (normalised diff against Curse), Curse code with the CoK kit; no own assertion yet; docs/re/cok-combat.md section 5; fight runs only in the fixture until the CoK host |
| tpov_005b:04b2 | 0xC9D9 | 122 | tpov_005a:04aa | CHANGED-constants | see `combat-format.md` The fight | W | MonsterAi.NoItemUseCellCotab | tpov_0090:03e9 | CHANGED-logic | small variant | same code, 1 array base not in the data map, 3 record field offsets | P | constants/table bases only (normalised diff against Curse), Curse code with the CoK kit; no own assertion yet; docs/re/cok-combat.md section 5; fight runs only in the fixture until the CoK host |
| tpov_005b:0613 | 0xCB3A | 111 | tpov_005a:060b | CHANGED-constants | see `combat-format.md` The fight | W | CotabCharacterCodec.SortSlots, MonsterAi.CotabSpellsEnd, MonsterAi; oracle | tpov_0090:0544 | CHANGED-logic med | small variant | same code, 2 record field offsets, 2 constants, 37 local variable offsets | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_005b:0743 | 0xCC6A | 195 | tpov_005a:073b | CHANGED-logic med | see `combat-format.md` The fight | W | MonsterAi.CotabCross1E, MonsterAi.CotabCross1C, MonsterAi.CanStepCotab; oracle | tpov_0090:06bb | CHANGED-logic | variant | 249 → 195 instructions (+3 / −57), 2 new branches, calls −5 | P | MonsterAi.CanStepCok; CokFightAiTests (oracle cok_ai_oracle.py, ai_step.json); fight runs only in tests until the CoK host |
| tpov_005b:095a | 0xCE81 | 354 | tpov_005a:09d1 | CHANGED-logic | see `combat-format.md` The fight | W | CombatChooser.CotabStepFaced, CombatChooser, CombatMap.DirectionTowardCotab; oracle | tpov_0090:08ce | CHANGED-logic | variant | 349 → 354 instructions (+11 / −6), 2 new branches, calls +1 | P | step order through SotSB's order (MonsterAi.Cok.cs); CokFightAiTests; fight runs only in tests until the CoK host |
| tpov_005b:0d49 | 0xD270 | 367 | tpov_005a:0db1 | CHANGED-logic | see `combat-format.md` The fight | W | CombatChooser.CotabAiStepInstructions, CombatChooser, FightState.CotabAttacking; test | tpov_0090:0cd6 | CHANGED-logic | variant | 366 → 367 instructions (+3 / −2) | P | read: differs from Curse only in constants/tables the CoK kit holds (docs/plan/lanes/s219-B2.md); fight runs only in tests until the CoK host |
| tpov_005b:118e | 0xD6B5 | 31 | tpov_005a:11f7 | CHANGED-layout | see `combat-format.md` The fight | W | PoR port (same code) | tpov_0090:1125 | CHANGED-layout | reuse + CoK layout | same code, 1 record field offset | U |  |
| tpov_005b:1200 | 0xD727 | 83 | tpov_005a:1269 | CHANGED-calls | see `combat-format.md` The fight | W | PoR port (same code) | tpov_0090:1197 | CHANGED-logic | small variant | same code, 7 record field offsets; calls +1 (1 to Curse-only routines) −1 | P | constants/table bases only (normalised diff against Curse), Curse code with the CoK kit; no own assertion yet; docs/re/cok-combat.md section 5; fight runs only in the fixture until the CoK host |
| tpov_005b:1316 | 0xD83D | 156 | tpov_005a:137f | CHANGED-logic | see `combat-format.md` The fight | W | MonsterAi, MonsterAi.MoraleEffectsCotab; test | tpov_0090:12ac | CHANGED-logic | variant | 154 → 156 instructions (+7 / −5), calls +1 −1 | P | MonsterAi.CheckMorale (!f.Cok: start removal tpov_00db:14a2 empty); CokFightLoopTests.The_morale_check_removes_no_effect_at_its_start; docs/re/cok-combat.md section 3; fight runs only in the fixture until the CoK host |
| tpov_005b:14ca | 0xD9F1 | 115 | tpov_005a:1535 | CHANGED-constants | see `combat-format.md` The fight | W | MonsterAi.WeaponPriority (MonsterAi.Cotab.cs cites :1535), PoR code on the Curse record — AI weapon worth/pri… | tpov_0090:1439 | CHANGED-logic | small variant | same code, 5 record field offsets, 2 constants | P | constants/table bases only (normalised diff against Curse), Curse code with the CoK kit; no own assertion yet; docs/re/cok-combat.md section 5; fight runs only in the fixture until the CoK host |
| tpov_005b:1608 | 0xDB2F | 449 | tpov_005a:1673 | CHANGED-constants | see `combat-format.md` The fight | W | PartyMenuFlow, FightState.CotabPanelPending, MonsterAi.EquipWeaponCotab; test | tpov_0090:1544 | CHANGED-logic | small variant | same code, 13 array base not in the data maps, 53 record field offsets | P | read: differs from Curse only in constants/tables the CoK kit holds (docs/plan/lanes/s219-B2.md); fight runs only in tests until the CoK host |
| tpov_005b:1b60 | 0xE087 | 4 | tpov_005a:1bcb | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0090:1a4a | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_005e, GAME.OVR 0xE19A–0x10003: combat (24 rules rows: SAME 9, CHANGED 15, NEW 0)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_005e:0046 | 0xE1E0 | 61 | tpov_005d:0046 | SAME | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.BuildDungeonCotab cell writes; cotab_arena_oracle.py 450 cases (CotabArenaProgramTests), every c… | tpov_0097:0000 | CHANGED-logic med | reuse | data / strings moved (4) | U |  |
| tpov_005e:00d3 | 0xE26D | 214 | tpov_005d:00d3 | CHANGED-constants | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.CotabSquareFeatures, CombatMapDocument.FeatureSteps | tpov_0097:0084 | CHANGED-logic | small variant | same code, 2 array base not in the data maps | P | constants/table bases only (normalised diff against Curse), Curse code with the CoK kit; no own assertion yet; docs/re/cok-combat.md section 5; fight runs only in the fixture until the CoK host |
| tpov_005e:0306 | 0xE4A0 | 49 | tpov_005d:0306 | SAME | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | PoR port (same code) | tpov_0097:02ae | SAME | reuse | data / strings moved (1) | U |  |
| tpov_005e:0388 | 0xE522 | 54 | tpov_005d:0388 | CHANGED-minor | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.WallBetween in BuildDungeonCotab (adds south wall DS:4A29); cotab_arena_oracle.py 450 cases — wa… | tpov_0097:0330 | CHANGED-constants | small variant | 54 → 54 instructions (+1 / −1) | P | constants/table bases only (normalised diff against Curse), Curse code with the CoK kit; no own assertion yet; docs/re/cok-combat.md section 5; fight runs only in the fixture until the CoK host |
| tpov_005e:03fc | 0xE596 | 78 | tpov_005d:03fc | CHANGED-layout | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.BuildDungeonCotab (cites :03fc floor and west wall); cotab_arena_oracle.py 450 cases — 3D arena… | tpov_0097:03a4 | CHANGED-layout | reuse + CoK layout | same code, 5 text | U |  |
| tpov_005e:04a1 | 0xE63B | 73 | tpov_005d:04a1 | CHANGED-layout | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.BuildDungeonCotab (cites :04a1 north band); cotab_arena_oracle.py 450 cases — 3D arena square: n… | tpov_0097:0449 | CHANGED-layout | reuse + CoK layout | same code, 4 text | U |  |
| tpov_005e:051e | 0xE6B8 | 196 | tpov_005d:051e | CHANGED-layout | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.BuildDungeonCotab (cites :051e north-west corner); cotab_arena_oracle.py 450 cases — 3D arena sq… | tpov_0097:04c6 | CHANGED-layout | reuse + CoK layout | same code, 2 text | U |  |
| tpov_005e:06f6 | 0xE890 | 185 | tpov_005d:06f6 | CHANGED-layout | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.CornerNorthEast | tpov_0097:069e | CHANGED-layout | reuse + CoK layout | same code, 2 text | U |  |
| tpov_005e:08cd | 0xEA67 | 89 | tpov_005d:08cd | CHANGED-layout | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.BuildDungeonCotab; oracle + test | tpov_0097:0875 | CHANGED-layout | reuse + CoK layout | same code, 3 text | U |  |
| tpov_005e:0991 | 0xEB2B | 12 | tpov_005d:0991 | CHANGED-constants |  | W | CombatTables.WildClassOf, CombatMapDocument.WildernessClasses | tpov_0097:0939 | CHANGED-logic med | small variant | same code, 1 array base not in the data map | P | constants/table bases only (normalised diff against Curse), Curse code with the CoK kit; no own assertion yet; docs/re/cok-combat.md section 5; fight runs only in the fixture until the CoK host |
| tpov_005e:09ac | 0xEB46 | 35 | tpov_005d:09ac | SAME | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.CotabRiver ford (0x40 / 0x41, CombatArena.Cotab.cs cites :09ac); cotab_arena_oracle.py — wildern… | — |  | reuse | data / strings moved (2) | U |  |
| tpov_005e:0a00 | 0xEB9A | 116 | tpov_005d:0a00 | CHANGED-layout | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.CotabRiver (cites :0a00); cotab_arena_oracle.py 450 cases — wilderness river by class bits, 1d20… | — |  | reuse + CoK layout | same code, 1 text | U |  |
| tpov_005e:0b0b | 0xECA5 | 171 | tpov_005d:0b0b | CHANGED-constants | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.CotabTrees (cites :0b0b); cotab_arena_oracle.py 450 cases — wilderness trees by class density | — |  | small variant | same code, 3 constants | P | constants/table bases only (normalised diff against Curse), Curse code with the CoK kit; no own assertion yet; docs/re/cok-combat.md section 5; fight runs only in the fixture until the CoK host |
| tpov_005e:0ca2 | 0xEE3C | 182 | tpov_005d:0ca2 | SAME | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.CotabFeature (cites :0ca2); cotab_arena_oracle.py 450 cases — one wilderness cell: feature kind… | — |  | reuse | data / strings moved (5) | U |  |
| tpov_005e:0e4a | 0xEFE4 | 183 | tpov_005d:0e4a | SAME |  | W | ArenaBuilder.CotabFeatures (cites :0e4a); cotab_arena_oracle.py 450 cases — wilderness features: score from c… | — |  | reuse | data / strings moved (2) | U |  |
| tpov_005e:0fc8 | 0xF162 | 28 | tpov_005d:0fc8 | CHANGED-minor | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.BuildWildernessCotab, CombatMapOffsets.Cotab13; oracle + test | — |  | small variant | 30 → 28 instructions (+1 / −3) | P | constants/table bases only (normalised diff against Curse), Curse code with the CoK kit; no own assertion yet; docs/re/cok-combat.md section 5; fight runs only in the fixture until the CoK host |
| tpov_005e:1029 | 0xF1C3 | 71 | tpov_005d:1030 | SAME | see `combat-menu.md` Ground, program read (P, s26). | W | ClientPlayer, EffectHandlers.CotabArenaNil, FightPlacement; oracle + test | tpov_0097:094b | CHANGED-logic med | reuse | data / strings moved (10) | U |  |
| tpov_005e:10d9 | 0xF273 | 91 | tpov_005d:10e0 | CHANGED-minor | see `combat-format.md` Data the combat code uses | W | EncounterHost | tpov_0097:09bf | CHANGED-logic | small variant | 91 → 91 instructions (+1 / −1) | P | constants/table bases only (normalised diff against Curse), Curse code with the CoK kit; no own assertion yet; docs/re/cok-combat.md section 5; fight runs only in the fixture until the CoK host |
| tpov_005e:11fb | 0xF395 | 18 | tpov_005d:1202 | SAME | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | PoR port (same code) | tpov_0097:0aeb | SAME | reuse |  | U |  |
| tpov_005e:122c | 0xF3C6 | 144 | tpov_005d:1233 | SAME | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | FightPlacement.InitRecords / TeamGrid.TryPlaceAt; only diff the probe :0d04's two extra out-args, unused here… | tpov_0097:0b1c | CHANGED-logic | reuse | data / strings moved (9) | U |  |
| tpov_005e:1379 | 0xF513 | 470 | tpov_005d:1380 | CHANGED-logic | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | FightPlacement | tpov_0097:0c60 | CHANGED-logic | variant | 470 → 470 instructions (+6 / −6) | P | read: differs from Curse only in constants/tables the CoK kit holds (docs/plan/lanes/s219-B2.md); fight runs only in tests until the CoK host |
| tpov_005e:17f7 | 0xF991 | 403 | tpov_005d:17fe | CHANGED-logic | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | test | tpov_0097:10dc | CHANGED-logic med | variant | 392 → 403 instructions (+12 / −1), 1 new branch | P | FightPlacement.AfterPlacedCok (status 9 out of play); CokFightAiTests; fight runs only in tests until the CoK host |
| tpov_005e:1c58 | 0xFDF2 | 182 | tpov_005d:1c3b | CHANGED-logic med | see `combat-format.md` The fight | W | CombatChooser.MessageUnit, CombatChooser, CotabPictures.FreeForFight; test | tpov_0097:1564 | CHANGED-logic | variant | 130 → 182 instructions (+56 / −4), 1 new branch, calls +2 (1 to Curse-only routines) | P | fight start zeroes combat record +0x11 (Fight.CokPlacement.cs); fight runs only in tests until the CoK host |
| tpov_005e:1e65 | 0xFFFF | 4 | tpov_005d:1db2 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0097:1729 | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_0065, GAME.OVR 0x10BE8–0x14A8B: spells & effects (112 rules rows: SAME 19, CHANGED 71, NEW 22)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0065:000d | 0x10BF5 | 44 | tpov_0064:14ae | CHANGED-minor | see `spells-effects.md` Handlers 1–72 | W | PoR port (same code) | tpov_00a4:0014 | CHANGED-logic `low` | small variant | 43 → 44 instructions (+1 / −0) | P | cited in a spec only |
| tpov_0065:0082 | 0x10C6A | 8 | — | NEW |  |  |  | — |  | new port |  | P | cited in a spec only |
| tpov_0065:009b | 0x10C83 | 11 | tpov_0064:0019 | SAME med | CS:1C8D of unit | W | PoR port (same code) | tpov_00a4:007f | CHANGED-minor | reuse | data / strings moved (3) | U |  |
| tpov_0065:00ba | 0x10CA2 | 23 | tpov_0064:0038 | CHANGED-logic med | see `spells-effects.md` Data-segment cells | W | PoR port (same code) | tpov_00a4:00a0 | SAME | variant | 22 → 23 instructions (+3 / −2) | P | cited in a spec only |
| tpov_0065:00f7 | 0x10CDF | 11 | tpov_0064:0071 | CHANGED-logic `low` | effect handlers 31, 51, 52, 53 | W | EffectHandlers, EffectHandlers.CotabConfusion | tpov_00a4:0274 | SAME med | variant | 9 → 11 instructions (+6 / −4) | P | cited in a spec only |
| tpov_0065:0115 | 0x10CFD | 6 | tpov_0064:0087 | SAME med | effect handler 35 | W | EffectHandlers | tpov_00a4:0292 | CHANGED-minor med | reuse | data / strings moved (2) | U |  |
| tpov_0065:0124 | 0x10D0C | 6 | tpov_0064:0096 | SAME med | effect handler 1 | W | PoR port (same code) | tpov_00a4:02a9 | CHANGED-minor med | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_0065:0134 | 0x10D1C | 10 | tpov_0064:00a6 | SAME med | effect handler 2 | W | PoR port (same code) | tpov_00a4:02c1 | CHANGED-minor med | reuse | data / strings moved (4) | P | cited in a spec only |
| tpov_0065:016a | 0x10D52 | 54 | tpov_0064:00dc | CHANGED-logic med |  | W | EffectHandlers, EffectHandlers.CotabSnakes; oracle | tpov_00a4:02ff | CHANGED-layout | variant | 49 → 54 instructions (+11 / −6) | P | cited in a spec only |
| tpov_0065:0208 | 0x10DF0 | 114 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:0344 | 0x10F2C | 15 | tpov_0064:0224 | CHANGED-layout | effect handlers 8, 45 | W | PoR port (same code) | tpov_00a4:0413 | CHANGED-minor | reuse + CoK layout | same code, 3 record field offsets | P | cited in a spec only |
| tpov_0065:0379 | 0x10F61 | 15 | tpov_0064:0259 | CHANGED-layout | effect handlers 9, 46 | W | PoR port (same code) | tpov_00a4:0450 | CHANGED-minor | reuse + CoK layout | same code, 3 record field offsets | P | cited in a spec only |
| tpov_0065:03ae | 0x10F96 | 13 | tpov_0064:028e | SAME | effect handler 10 | W | PoR port (same code) | tpov_00a4:048d | CHANGED-logic med | reuse | data / strings moved (4) | P | cited in a spec only |
| tpov_0065:03cd | 0x10FB5 | 72 | tpov_0064:02ad | CHANGED-logic med | effect handler 11 | W | PoR port (same code) | tpov_00a4:04b8 | CHANGED-logic | variant | 59 → 72 instructions (+14 / −1), 1 new branch | P | cited in a spec only |
| tpov_0065:04b1 | 0x11099 | 4 | tpov_0064:0367 | SAME `low` | effect handler 14 | W | EffectHandlers.CotabTable ids 0x0C / 0x26 empty; cotab_handler_oracle.py (CotabHandlerTableTests) — empty eff… | tpov_00a4:05a3 | CHANGED-minor `low` | reuse |  | P | cited in a spec only |
| tpov_0065:04c2 | 0x110AA | 99 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:05bc | 0x111A4 | 4 | tpov_0064:03b5 | SAME `low` | effect handler 54; empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00a4:05cc | CHANGED-minor `low` | reuse |  | P | cited in a spec only |
| tpov_0065:05c3 | 0x111AB | 38 | tpov_0064:03bc | CHANGED-logic med | effect handler 15 | W | PoR port (same code) | tpov_00a4:05d5 | CHANGED-logic med | variant | 35 → 38 instructions (+7 / −4) | P | cited in a spec only |
| tpov_0065:0625 | 0x1120D | 4 | tpov_0064:0418 | SAME `low` | effect handler 16; empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00a4:065c | CHANGED-minor `low` | reuse |  | P | cited in a spec only |
| tpov_0065:062c | 0x11214 | 15 | tpov_0064:041f | CHANGED-minor | effect handler 17 | W | PoR port (same code) | tpov_00a4:0665 | CHANGED-minor | small variant | 13 → 15 instructions (+2 / −0) | P | cited in a spec only |
| tpov_0065:065d | 0x11245 | 19 | tpov_0064:25d0 | CHANGED-layout | effect handler 124 | W | PoR port (same code) | tpov_00a4:069e | CHANGED-minor | reuse + CoK layout | [?] via SotSB the Curse partner is tpov_00c2:411c; same code, 2 text | P | cited in a spec only |
| tpov_0065:0681 | 0x11269 | 15 | tpov_0064:0480 | SAME | effect handler 20 | W | EffectHandlers | tpov_00a4:06ca | CHANGED-logic med | reuse | data / strings moved (4) | P | cited in a spec only |
| tpov_0065:06b2 | 0x1129A | 34 | tpov_0064:04b1 | CHANGED-logic | effect handler 21 | W | PoR port (same code) | tpov_00a4:06f5 | CHANGED-logic med | variant | 30 → 34 instructions (+6 / −2) | P | cited in a spec only |
| tpov_0065:0725 | 0x1130D | 52 | tpov_0064:0517 | CHANGED-logic med | effect handler 22 | W | EffectHandlers.CallHandler / Cure.CurePoison via CotabTable id 0x16; cotab_handler_oracle.py — effect handler… | tpov_00a4:077a | CHANGED-minor | variant | 39 → 52 instructions (+19 / −6), calls +1 | P | cited in a spec only |
| tpov_0065:07b5 | 0x1139D | 163 | tpov_0064:0583 | CHANGED-logic med | effect handler 23 | W | EffectHandlers, EffectHandlers.CotabHammerAsProgram | tpov_00a4:080a | CHANGED-logic med | variant | 106 → 163 instructions (+66 / −9), 6 new branches, calls reordered | P | cited in a spec only |
| tpov_0065:09b3 | 0x1159B | 20 | tpov_0064:06c6 | SAME | effect handler 25 | W | EffectHandlers | tpov_00a4:0a03 | SAME | reuse | data / strings moved (4) | P | cited in a spec only |
| tpov_0065:09e8 | 0x115D0 | 19 | tpov_0064:06fb | CHANGED-minor | effect handler 26 | W | EffectHandlers | tpov_00a4:0a38 | CHANGED-logic med | small variant | 18 → 19 instructions (+1 / −0) | P | cited in a spec only |
| tpov_0065:0a2f | 0x11617 | 56 | tpov_0064:073f | CHANGED-logic med | effect handler 28 | W | EffectHandlers.CotabMirrorImage, EffectHandlers; oracle + test | tpov_00a4:0a83 | CHANGED-logic `low` | variant | 54 → 56 instructions (+6 / −4) | P | cited in a spec only |
| tpov_0065:0ab8 | 0x116A0 | 13 | tpov_0064:07c0 | SAME | effect handler 29 | W | PoR port (same code) | tpov_00a4:0b5d | CHANGED-logic med | reuse | data / strings moved (3) | P | cited in a spec only |
| tpov_0065:0ae0 | 0x116C8 | 66 | tpov_0064:07e8 | CHANGED-logic med | effect handler 30 | W | PoR port (same code) | tpov_00a4:0b8f | CHANGED-logic | variant | 54 → 66 instructions (+20 / −8) | P | cited in a spec only |
| tpov_0065:0bc9 | 0x117B1 | 119 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:0cf0 | 0x118D8 | 12 | tpov_0064:0951 | CHANGED-minor med | effect handler 33 | W | PoR port (same code) | tpov_00a4:0d51 | CHANGED-minor med | small variant | 10 → 12 instructions (+2 / −0) | P | cited in a spec only |
| tpov_0065:0d19 | 0x11901 | 24 | tpov_0064:0974 | CHANGED-logic med | effect handler 34 | W | PoR port (same code) | tpov_00a4:0d82 | CHANGED-minor | variant | 22 → 24 instructions (+6 / −4) | P | cited in a spec only |
| tpov_0065:0d7c | 0x11964 | 182 | tpov_0064:09d9 | CHANGED-logic med |  | W | EffectHandlers.CotabConfusion, EffectHandlers; oracle + test | tpov_00a4:0ded | CHANGED-minor | variant | 167 → 182 instructions (+33 / −18) | P | cited in a spec only |
| tpov_0065:0f3f | 0x11B27 | 6 | tpov_0064:0b6f | SAME med | effect handler 36 | W | PoR port (same code) | tpov_00a4:0fb9 | CHANGED-minor med | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_0065:0f50 | 0x11B38 | 11 | tpov_0064:0b80 | CHANGED-minor med | effect handler 37 | W | EffectHandlers | tpov_00a4:0fd2 | CHANGED-minor med | small variant | 10 → 11 instructions (+1 / −0) | P | cited in a spec only |
| tpov_0065:0f78 | 0x11B60 | 39 | tpov_0064:0ba5 | CHANGED-logic | effect handler 39 | W | PoR port (same code) | tpov_00a4:1002 | CHANGED-logic | variant | 37 → 39 instructions (+4 / −2) | P | cited in a spec only |
| tpov_0065:0ff7 | 0x11BDF | 293 | tpov_0064:0c1d | CHANGED-logic | effect handler 40 | W | EffectHandlers.CotabCloudGone, CotabCloud, EffectHandlers; oracle | tpov_00a4:1096 | CHANGED-logic med | variant | 266 → 293 instructions (+29 / −2), 1 new branch | P | cited in a spec only |
| tpov_0065:1330 | 0x11F18 | 43 | tpov_0064:0f06 | CHANGED-logic | see `spells-effects.md` Missile dodge | W | PoR port (same code) | tpov_00a4:1308 | CHANGED-layout | variant | 41 → 43 instructions (+6 / −4) | P | cited in a spec only |
| tpov_0065:13a9 | 0x11F91 | 36 | tpov_0064:0f77 | CHANGED-layout | see `spells-effects.md` Handlers 1–72 | W | PoR port (same code) | tpov_00a4:1381 | CHANGED-logic med | reuse + CoK layout | same code, 4 record field offsets | U |  |
| tpov_0065:1412 | 0x11FFA | 25 | tpov_0064:0fe0 | CHANGED-logic med | effect handler 41 | W | PoR port (same code) | tpov_00a4:13e5 | CHANGED-minor | variant | 24 → 25 instructions (+3 / −2) | P | cited in a spec only |
| tpov_0065:144c | 0x12034 | 8 | tpov_0064:101b | SAME med | effect handler 42 | W | PoR port (same code) | tpov_00a4:1429 | CHANGED-logic `low` | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_0065:1469 | 0x12051 | 66 | tpov_0064:1038 | CHANGED-logic med | effect handler 43 | W | PoR port (same code) | tpov_00a4:145f | CHANGED-logic med | variant | 60 → 66 instructions (+14 / −8) | P | cited in a spec only |
| tpov_0065:1504 | 0x120EC | 64 | tpov_0064:10c2 | CHANGED-logic med | effect handler 44 | W | PoR port (same code) | tpov_00a4:14f4 | CHANGED-logic med | variant | 59 → 64 instructions (+13 / −8) | P | cited in a spec only |
| tpov_0065:15a3 | 0x1218B | 12 | tpov_0064:11a2 | CHANGED-logic `low` | effect handler 48 | W | EffectHandlers | tpov_00a4:15c3 | CHANGED-minor med | variant | 13 → 12 instructions (+4 / −5), 1 new branch | P | cited in a spec only |
| tpov_0065:15cd | 0x121B5 | 113 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:16ef | 0x122D7 | 30 | tpov_0064:11c9 | CHANGED-logic med | effect handler 49 | W | EffectHandlers | tpov_00a4:15e8 | CHANGED-logic med | variant | 28 → 30 instructions (+4 / −2) | P | cited in a spec only |
| tpov_0065:173a | 0x12322 | 20 | tpov_0064:1212 | SAME |  | W | EffectHandlers | tpov_00a4:1678 | CHANGED-minor | reuse | [?] via SotSB the Curse partner is tpov_0064:1243; data / strings moved (6) | P | cited in a spec only |
| tpov_0065:176b | 0x12353 | 20 | tpov_0064:1243 | SAME |  | W | EffectHandlers | tpov_00a4:163d | CHANGED-minor | reuse | [?] via SotSB the Curse partner is tpov_0064:1212; data / strings moved (6) | P | cited in a spec only |
| tpov_0065:179c | 0x12384 | 4 | tpov_0064:1274 | SAME `low` | effect handler 55; empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00a4:16b3 | CHANGED-minor `low` | reuse |  | P | cited in a spec only |
| tpov_0065:17a3 | 0x1238B | 16 | tpov_0064:127b | CHANGED-logic med | effect handler 56 | W | PoR port (same code) | tpov_00a4:16bc | CHANGED-logic med | variant | 15 → 16 instructions (+3 / −2) | P | cited in a spec only |
| tpov_0065:17c6 | 0x123AE | 11 | tpov_0064:129a | CHANGED-logic `low` | effect handler 58 | W | EffectHandlers | — |  | variant | 10 → 11 instructions (+6 / −5) | P | cited in a spec only |
| tpov_0065:17ea | 0x123D2 | 71 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:1891 | 0x12479 | 9 | tpov_0064:12ba | CHANGED-logic `low` | effect handler 59 | W | PoR port (same code) | tpov_00a4:1927 | CHANGED-logic `low` | variant | [?] via SotSB the Curse partner is tpov_0064:129a; 15 → 9 instructions (+2 / −8), calls +1 −1 | P | cited in a spec only |
| tpov_0065:18b9 | 0x124A1 | 176 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:1a72 | 0x1265A | 36 | tpov_0064:132b | CHANGED-layout | effect handler 61 | W | PoR port (same code) | tpov_00a4:1974 | CHANGED-minor med | reuse + CoK layout | same code, 1 text | P | cited in a spec only |
| tpov_0065:1acd | 0x126B5 | 32 | tpov_0064:1386 | CHANGED-logic med | effect handler 62 | W | PoR port (same code) | tpov_00a4:19d7 | CHANGED-minor | variant | 29 → 32 instructions (+9 / −6) | P | cited in a spec only |
| tpov_0065:1b18 | 0x12700 | 17 | tpov_0064:13ca | CHANGED-constants |  | W | EffectHandlers.CotabSpellLevel, EffectHandlers; test | tpov_00a4:1708 | CHANGED-logic med | small variant | same code, 1 array base not in the data map, 1 text | P | cited in a spec only |
| tpov_0065:1b55 | 0x1273D | 77 | tpov_0064:1407 | CHANGED-logic med | see `spells-effects.md` Handlers 1–72 | W | EffectHandlers.PoisonAttack; called by handlers :1520/:1534/:1548/:1671 run by cotab_handler_oracle.py — pois… | tpov_00a4:1a67 | CHANGED-logic `low` | variant | 59 → 77 instructions (+18 / −0), 2 new branches, calls +1 | P | cited in a spec only |
| tpov_0065:1c21 | 0x12809 | 11 | tpov_0064:1534 | CHANGED-logic med | effect handler 65 | W | PoR port (same code) | — |  | variant | 10 → 11 instructions (+3 / −2) | P | cited in a spec only |
| tpov_0065:1c34 | 0x1281C | 11 | tpov_0064:1548 | CHANGED-logic med | effect handler 66 | W | PoR port (same code) | tpov_00a4:1b49 | CHANGED-minor med | variant | 10 → 11 instructions (+3 / −2) | P | cited in a spec only |
| tpov_0065:1c54 | 0x1283C | 133 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:1dc5 | 0x129AD | 155 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:1f97 | 0x12B7F | 39 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:200b | 0x12BF3 | 13 | tpov_0064:1671 | CHANGED-logic med | effect handler 70 | W | PoR port (same code) | — |  | variant | 10 → 13 instructions (+5 / −2), calls +1 −1 | P | cited in a spec only |
| tpov_0065:2037 | 0x12C1F | 312 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:23a4 | 0x12F8C | 118 | — | NEW |  |  |  | tpov_00a4:2094 | CHANGED-logic `low` | SotSB variant |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:24f4 | 0x130DC | 131 | — | NEW |  |  |  | tpov_00a4:2a36 | CHANGED-logic med | SotSB variant |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:2665 | 0x1324D | 29 | tpov_0064:16d2 | CHANGED-logic med | effect handler 91 | W | EffectHandlers; oracle | tpov_00a4:2284 | CHANGED-logic `low` | variant | [?] via SotSB the Curse partner is tpov_0064:1636; 28 → 29 instructions (+3 / −2) | P | cited in a spec only |
| tpov_0065:26a5 | 0x1328D | 12 | tpov_0064:170e | CHANGED-logic `low` |  | W | EffectHandlers | tpov_00a4:2444 | CHANGED-logic `low` | variant | [?] via SotSB the Curse partner is tpov_0064:16d2; 6 → 12 instructions (+8 / −2), 1 new branch, calls +1 | P | cited in a spec only |
| tpov_0065:26bf | 0x132A7 | 36 | tpov_0064:171a | CHANGED-logic med |  | W | EffectHandlers | tpov_00a4:2497 | CHANGED-logic med | variant | 32 → 36 instructions (+8 / −4), 1 new branch | P | cited in a spec only |
| tpov_0065:272a | 0x13312 | 230 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:29d5 | 0x135BD | 112 | tpov_0064:17b3 | CHANGED-logic med |  | W | EffectHandlers, EffectHandlers.CotabBerserkFight, Fight.CotabDropSideEffect; oracle | tpov_00a4:250d | CHANGED-minor | variant | 92 → 112 instructions (+28 / −8) | P | cited in a spec only |
| tpov_0065:2b5f | 0x13747 | 120 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:2cad | 0x13895 | 302 | tpov_0064:1ab9 | CHANGED-logic `low` |  | W | EffectHandlers.CotabCloudGone, CotabCloud, EffectHandlers; oracle | tpov_00a4:00dd | CHANGED-logic `low` | variant | 266 → 302 instructions (+109 / −73), 5 new branches | P | cited in a spec only |
| tpov_0065:3009 | 0x13BF1 | 14 | tpov_0064:18d9 | CHANGED-logic `low` | effect handler 78 | W | PoR port (same code) | — |  | variant | 26 → 14 instructions (+4 / −16), calls +1 −2 | P | cited in a spec only |
| tpov_0065:303c | 0x13C24 | 150 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:31bc | 0x13DA4 | 11 | tpov_0064:1919 | CHANGED-logic `low` | effect handler 79 | W | PoR port (same code) | tpov_00a4:2b56 | CHANGED-minor med | variant | [?] via SotSB the Curse partner is tpov_0064:19e1; 20 → 11 instructions (+3 / −12), calls +1 −2 | P | cited in a spec only |
| tpov_0065:31cf | 0x13DB7 | 11 | tpov_0064:194c | CHANGED-logic `low` | effect handler 80 | W | PoR port (same code) | tpov_00a4:2b73 | CHANGED-logic med | variant | 20 → 11 instructions (+3 / −12), calls +1 −2 | P | cited in a spec only |
| tpov_0065:31e2 | 0x13DCA | 19 | tpov_0064:155c | CHANGED-logic `low` | effect handler 67 | W | PoR port (same code) | — |  | variant | 17 → 19 instructions (+10 / −8), 1 new branch, calls −1 | P | cited in a spec only |
| tpov_0065:320f | 0x13DF7 | 25 | tpov_0064:1a55 | SAME | effect handler 89 | W | PoR port (same code) | tpov_00a4:2b94 | CHANGED-minor | reuse | data / strings moved (3) | P | cited in a spec only |
| tpov_0065:3258 | 0x13E40 | 4 | tpov_0064:1d98 | CHANGED-logic `low` | effect handler 93 | W | PoR port (same code) | — |  | variant | 12 → 4 instructions (+0 / −8) | P | cited in a spec only |
| tpov_0065:325f | 0x13E47 | 29 | tpov_0064:1db2 | CHANGED-constants | effect handler 94 | W | EffectHandlers.CallMoreHandlers via CotabTable id 0x5E; cotab_handler_oracle.py — effect handler 0x5E (PoR 94) | tpov_00a4:2be7 | CHANGED-logic med | small variant | same code, 1 array base not in the data map | P | cited in a spec only |
| tpov_0065:32a8 | 0x13E90 | 51 | tpov_0064:1e42 | CHANGED-logic | effect handler 97 | W | PoR port (same code) | tpov_00a4:2eef | CHANGED-minor | variant | 48 → 51 instructions (+3 / −0), 1 new branch | P | cited in a spec only |
| tpov_0065:3328 | 0x13F10 | 19 | tpov_0064:216b | CHANGED-layout | effect handler 107 | W | PoR port (same code) | tpov_00a4:2f77 | CHANGED-minor | reuse + CoK layout | same code, 2 text | P | cited in a spec only |
| tpov_0065:334c | 0x13F34 | 12 | tpov_0064:218f | CHANGED-layout | effect handler 108 | W | PoR port (same code) | tpov_00a4:2fa5 | CHANGED-minor med | reuse + CoK layout | same code, 2 text | P | cited in a spec only |
| tpov_0065:3361 | 0x13F49 | 8 | tpov_0064:21a4 | CHANGED-layout med | effect handler 109 | W | PoR port (same code) | tpov_00a4:3045 | CHANGED-logic med | reuse + CoK layout | [?] via SotSB the Curse partner is tpov_0064:21b2; same code, 1 text | P | cited in a spec only |
| tpov_0065:336f | 0x13F57 | 12 | tpov_0064:21b2 | CHANGED-layout | effect handler 110 | W | PoR port (same code) | tpov_00a4:03b7 | CHANGED-minor med | reuse + CoK layout | [?] via SotSB the Curse partner is tpov_0064:21ea; same code, 1 text | P | cited in a spec only |
| tpov_0065:3386 | 0x13F6E | 15 | tpov_0064:21c9 | CHANGED-layout | effect handler 111 | W | PoR port (same code) | tpov_00a4:3066 | CHANGED-minor med | reuse + CoK layout | same code, 2 text | P | cited in a spec only |
| tpov_0065:33a7 | 0x13F8F | 37 | tpov_0064:2260 | CHANGED-constants | effect handler 115 | W | EffectHandlers.CallMoreHandlers via CotabTable id 0x73; cotab_handler_oracle.py — effect handler 0x73 (PoR 11… | tpov_00a4:1930 | CHANGED-logic `low` | small variant | [?] via SotSB the Curse partner is tpov_0064:12d8; same code, 2 array base not in the data maps | P | cited in a spec only |
| tpov_0065:3406 | 0x13FEE | 25 | tpov_0064:22f9 | CHANGED-constants | effect handler 117 | W | PoR port (same code) | — |  | small variant | same code, 2 record field offsets, 1 constant | P | cited in a spec only |
| tpov_0065:3449 | 0x14031 | 4 | tpov_0064:233c | CHANGED-logic `low` | effect handler 118 | W | PoR port (same code) | — |  | variant | 12 → 4 instructions (+0 / −8) | P | cited in a spec only |
| tpov_0065:3450 | 0x14038 | 25 | tpov_0064:2356 | CHANGED-logic | effect handler 119 | W | PoR port (same code) | tpov_00a4:3553 | CHANGED-logic med | variant | 25 → 25 instructions (+1 / −1), 1 new branch | P | cited in a spec only |
| tpov_0065:349c | 0x14084 | 20 | tpov_0064:277c | CHANGED-minor |  | W | EffectHandlers | tpov_00a4:03d6 | CHANGED-logic med | small variant | [?] via SotSB the Curse partner is tpov_0064:044a; 18 → 20 instructions (+2 / −0) | P | cited in a spec only |
| tpov_0065:34db | 0x140C3 | 11 | tpov_0064:27cc | CHANGED-logic `low` |  | W | EffectHandlers | tpov_00a4:3619 | SAME | variant | 7 → 11 instructions (+6 / −2), calls +1 | P | cited in a spec only |
| tpov_0065:34f9 | 0x140E1 | 87 | tpov_0064:27e0 | CHANGED-logic med |  | W | CombatMap.SecondListed, EffectHandlers.CotabBerserk, EffectHandlers | tpov_00a4:3637 | CHANGED-logic | variant | 72 → 87 instructions (+21 / −6) | P | cited in a spec only |
| tpov_0065:3619 | 0x14201 | 16 | tpov_0064:28d0 | CHANGED-logic med | effect handler 137 | W | EffectHandlers | tpov_00a4:3757 | CHANGED-minor med | variant | 15 → 16 instructions (+3 / −2) | P | cited in a spec only |
| tpov_0065:363c | 0x14224 | 4 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:3643 | 0x1422B | 31 | tpov_0064:28ef | CHANGED-logic med |  | W | EffectHandlers | tpov_00a4:3784 | CHANGED-logic | variant | 27 → 31 instructions (+6 / −2) | P | cited in a spec only |
| tpov_0065:3692 | 0x1427A | 20 | tpov_0064:2932 | CHANGED-minor med |  | W | EffectHandlers | tpov_00a4:37d5 | CHANGED-minor | small variant | 16 → 20 instructions (+4 / −0) | P | cited in a spec only |
| tpov_0065:36e1 | 0x142C9 | 50 | tpov_0064:2975 | CHANGED-logic |  | W | EffectHandlers.CotabFireShield, EffectHandlers; oracle + test | tpov_00a4:3826 | CHANGED-logic | variant | 49 → 50 instructions (+3 / −2) | P | cited in a spec only |
| tpov_0065:3768 | 0x14350 | 4 | tpov_0064:2ad1 | SAME `low` | effect handlers 5, 13, 19, 24, 27, 60, 63, 92, 127; empty routine (unit init or empty han… | W | PoR port (same code) | tpov_00a4:38ff | CHANGED-minor `low` | reuse |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:376f | 0x14357 | 22 | tpov_0064:015f | CHANGED-logic `low` |  | W | EffectHandlers | tpov_00a4:35b2 | CHANGED-logic `low` | variant | [?] via SotSB the Curse partner is tpov_0064:277c; 10 → 22 instructions (+14 / −2) | P | cited in a spec only |
| tpov_0065:37b0 | 0x14398 | 19 | tpov_0064:044a | CHANGED-logic med | effect handler 18 | W | EffectHandlers.CotabOtherFlagAttack, EffectHandlers | — |  | variant | 18 → 19 instructions (+5 / −4) | P | cited in a spec only |
| tpov_0065:37e8 | 0x143D0 | 4 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:37fc | 0x143E4 | 40 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:386a | 0x14452 | 5 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:3876 | 0x1445E | 5 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:3881 | 0x14469 | 4 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0065:3888 | 0x14470 | 38 | tpov_0064:26d3 | CHANGED-logic med | effect handlers 128, 129, 130, 133, 134, 136, 138, 139 | W | CotabItemHandler.ItemPowerHandler, CotabItemHandler.Run, CotabVenues.RemoveCurse; test | tpov_00a4:3908 | CHANGED-minor | variant | 50 → 38 instructions (+6 / −18), calls −1 | P | cited in a spec only |
| tpov_0065:38ea | 0x144D2 | 452 | tpov_0064:2ad8 | CHANGED-logic med | see `por-art-formats.md` Amiga program reads (s19; hunks numbered from 0 in file order) | W | EffectHandlers; oracle + test | tpov_00a4:3969 | CHANGED-minor | variant | 560 → 452 instructions (+0 / −108) | P | the effect-handler table DS:6B94 (ids 1..120, 112 set here) as EffectHandlers.CokHandlers with CokDispatch (CoK ids mapped to Curse's handlers, CoK-own ids as named Missing stubs, variants run Curse's partner after a [?] note); CokDispatchTests (oracle cok_oracle_tables.py, fixture dispatch.json); docs/re/cok-effects.md section 2; the handlers it points at are mostly not ported; needs the CoK host |
| tpov_0065:3e9f | 0x14A87 | 4 | tpov_0064:31ec | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00a4:3f20 | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_0088, GAME.OVR 0x14D6A–0x1902A: combat (39 rules rows: SAME 6, CHANGED 31, NEW 2)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0088:0000 | 0x14D6A | 116 | tpov_008d:0000 | CHANGED-logic med | start of round (per creature) | W | FightRules.Initiative, FightRules; test | tpov_00c9:0000 | CHANGED-logic | variant | 94 → 116 instructions (+25 / −3), 1 new branch, calls +1 | U |  |
| tpov_0088:014d | 0x14EB7 | 37 | tpov_008d:0124 | CHANGED-logic | see `combat-format.md` Start of round | W | FightRules.CotabPartyMoveCell; oracle + test | — |  | variant | 36 → 37 instructions (+3 / −2) | U |  |
| tpov_0088:01ba | 0x14F24 | 75 | tpov_008d:0192 | CHANGED-logic med | see `combat-format.md` Damage | W | Fight.WeaponDamageCotab; oracle | tpov_00c9:014c | CHANGED-logic | variant | 73 → 75 instructions (+12 / −10), calls reordered | U |  |
| tpov_0088:033e | 0x150A8 | 338 | tpov_008d:0318 | CHANGED-logic | see `combat-format.md` What a hit does | W | CombatChooser.MessageUnit, Fight.HitCotab | tpov_00c9:02d5 | CHANGED-logic | variant | 333 → 338 instructions (+10 / −5), 1 new branch, calls +1 | U |  |
| tpov_0088:068f | 0x153F9 | 87 | tpov_008d:065d | CHANGED-layout | see `combat-format.md` Attacks | W | oracle | tpov_00c9:060e | CHANGED-minor | reuse + CoK layout | same code, 3 record field offsets | U |  |
| tpov_0088:077a | 0x154E4 | 194 | tpov_008d:0748 | CHANGED-constants | one-square move (cost, step) | W | ShownMoves.StepCotab, CombatChooser, CombatChooser.CotabAiStepInstructions; oracle + test | tpov_00c9:06f7 | CHANGED-logic | small variant | same code, 8 record field offsets, 1 constant | U |  |
| tpov_0088:0986 | 0x156F0 | 372 | tpov_008d:0954 | CHANGED-logic med | see `combat-format.md` Open `low` | W | FightMenu.MoveCotab, FightMoves.FreeAttacksCotab, IFightMoves; oracle + test | tpov_00c9:0902 | CHANGED-logic | variant | 334 → 372 instructions (+57 / −19), 8 new branches, calls +2 −2 | U |  |
| tpov_0088:0dc7 | 0x15B31 | 72 | tpov_008d:0d1b | SAME | see `combat-format.md` Open `low` | W | FightMenu.MoveCotab, FightMenu; oracle + test | tpov_00c9:0d3b | CHANGED-logic | reuse | data / strings moved (2) | U |  |
| tpov_0088:0e80 | 0x15BEA | 96 | tpov_008d:0dd4 | CHANGED-logic med | see `combat-format.md` Start of round | W | FightRules.RecalcAttacksLeft, MonsterAi.EquipWeaponCotab; oracle | tpov_00c9:0df9 | CHANGED-minor | variant | 105 → 96 instructions (+7 / −16), 1 new branch | U |  |
| tpov_0088:0f9e | 0x15D08 | 17 | tpov_008d:0f0d | SAME | see `combat-format.md` Start of round | W | PoR port (same code) | tpov_00c9:0f12 | CHANGED-minor med | reuse | data / strings moved (1) | U |  |
| tpov_0088:0fce | 0x15D38 | 184 | tpov_008d:0f3d | CHANGED-layout | see `combat-menu.md` The player's combat menu, sweep attacks and turn undead (Pool of Rad… | W | SweepAttack; oracle + test | tpov_00c9:0f46 | CHANGED-logic | reuse + CoK layout | same code, 9 record field offsets | U |  |
| tpov_0088:11d4 | 0x15F3E | 58 | tpov_008d:1143 | CHANGED-logic | see `combat-menu.md` Combat record and DS cells used here | W | oracle + test | tpov_00c9:1144 | CHANGED-logic med | variant | 56 → 58 instructions (+6 / −4) | U |  |
| tpov_0088:12b7 | 0x16021 | 182 | tpov_008d:1228 | CHANGED-logic | see `combat-format.md` Attacks | W | CombatChooser.MessageUnit, CombatChooser, MonsterAi.IsClericCotab; oracle + test | — |  | variant | 190 → 182 instructions (+13 / −21), 1 new branch, calls +1 −1 | P | CokTurnUndead.Column / Value (the table read at :1397); CokTurnUndeadTests (unit + program bytes, no oracle); the loop (failed roll lowers the row limit, tpov_0088:14a2 search, tpov_0116:12ef turn) not ported, FightKit.TurnUndead null on CoK |
| tpov_0088:14a2 | 0x1620C | 72 | tpov_008d:1433 | CHANGED-logic med | see `combat-menu.md` Turn undead , cleric) | W | MonsterAi.IsClericCotab; oracle | — |  | variant | 62 → 72 instructions (+13 / −3), 4 new branches | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0088:1579 | 0x162E3 | 361 | tpov_008d:14eb | CHANGED-logic | see `combat-format.md` Attacks | W | Fight.RollAttacksCotab | tpov_00c9:11dd | CHANGED-logic | variant | 373 → 361 instructions (+12 / −24), 2 new branches, calls +1 (1 to Curse-only routines) | U |  |
| tpov_0088:19b6 | 0x16720 | 52 | tpov_008d:194d | CHANGED-logic | see `combat-format.md` Attacks | W | Fight.NoteAttackDirectionCotab, Fight, Fight.NoteSeam; oracle | tpov_00c9:1638 | CHANGED-layout | variant | 53 → 52 instructions (+2 / −3) | U |  |
| tpov_0088:1a45 | 0x167AF | 307 | tpov_008d:19db | CHANGED-logic | see `combat-format.md` Attacks | W | CombatChooser, EffectHandlers.CotabHoldAttack, Fight.MakeAttackCotab; oracle + test | tpov_00c9:16c7 | CHANGED-logic med | variant | 267 → 307 instructions (+48 / −8), 7 new branches, calls +1 (1 to Curse-only routines) | U |  |
| tpov_0088:1ddc | 0x16B46 | 77 | tpov_008d:1ced | CHANGED-constants | see `combat-format.md` Range penalty | W | Fight | tpov_00c9:1a82 | CHANGED-logic | small variant | same code, 1 array base not in the data map, 1 record field offset | U |  |
| tpov_0088:1e96 | 0x16C00 | 14 | tpov_008d:1da7 | SAME |  | N | Turbo Pascal unit initialisation chain (calls ten units' :0000 inits); no game state; module format replaces… | — |  | not ported (N) |  | N | Curse partner N |
| tpov_0088:1eed | 0x16C57 | 193 | tpov_008d:1dfe | CHANGED-layout | see `combat-ai.md` Items, spells, turning | W | FightSpells.CureTarget / FindCureTarget (CreatureField + CombatMap, layout-only diff); AI aim :201c in spell… | tpov_00c9:1b5d | CHANGED-logic | reuse + CoK layout | same code, 9 record field offsets, 1 text | U |  |
| tpov_0088:210b | 0x16E75 | 175 | tpov_008d:201c | CHANGED-constants | see `combat-menu.md` The player's aim for a spell | W | FightMenu._cotabAimTakesCreature, FightMenu.CotabAimNoCreatureSpell, FightMenu.CotabAimStepAtCast; oracle + t… | tpov_00c9:1d7c | CHANGED-logic | small variant | same code, 2 array base not in the data maps, 3 record field offsets, 1 text | U |  |
| tpov_0088:2337 | 0x170A1 | 509 | tpov_008d:2231 | CHANGED-logic med | see `combat-menu.md` The player's aim for a spell | W | EffectHandlers.CotabSpecialPick, EffectHandlers, FightMenu; oracle + test | tpov_00c9:1fa1 | CHANGED-logic med | variant | 483 → 509 instructions (+26 / −0), 6 new branches, calls +2 | U |  |
| tpov_0088:28bd | 0x17627 | 201 | tpov_008d:276d | CHANGED-logic med | AI: spell choice and cast | W | CombatChooser, EffectHandlers; oracle + test | tpov_00c9:2558 | CHANGED-logic | variant | 132 → 201 instructions (+69 / −0), 4 new branches, calls +1 | U |  |
| tpov_0088:2af0 | 0x1785A | 79 | tpov_008d:28d7 | CHANGED-logic | see `combat-format.md` Backstab | W | Fight.IsBackstabCotab; oracle | tpov_00c9:2783 | CHANGED-logic | variant | 73 → 79 instructions (+7 / −1), 1 new branch, calls +1 | U |  |
| tpov_0088:2beb | 0x17955 | 207 | tpov_008d:2bf1 | CHANGED-logic | see `combat-menu.md` A missile | W | CombatChooser.FlightCotab, Fight.MissileFlightCotab, Fight; oracle + test | tpov_00c9:2872 | CHANGED-logic | variant | 212 → 207 instructions (+1 / −6) | U |  |
| tpov_0088:2df3 | 0x17B5D | 50 | tpov_008d:2e00 | CHANGED-layout | see `combat-format.md` Enemy hit points | W | PoR port (same code) | tpov_00c9:2a58 | CHANGED-logic med | reuse + CoK layout | same code, 6 record field offsets | P | FightRules.UpdateHostileHpPercent on CreatureLayout.Cok (same code, CoK offsets 0x18A/0x189/0x197/0x62); CokOracleTests (oracle cok_oracle.py example, 60 cases, fixture hostile_hp.json); called by Fight.EndOfRound and FightPlacement for a CoK kit, but no non-test caller builds a CoK fight yet (CokFight.Kit has no host) |
| tpov_0088:2e82 | 0x17BEC | 44 | tpov_008d:2e8f | CHANGED-layout | see `combat-map.md` Moves (stub | W | oracle | tpov_00c9:2ae2 | CHANGED-logic med | reuse + CoK layout | same code, 4 record field offsets | U |  |
| tpov_0088:2f12 | 0x17C7C | 70 | tpov_008d:2f1f | CHANGED-logic | see `combat-menu.md` Move | W | FightMenu.CotabNoMagicCell | tpov_00c9:2b73 | CHANGED-logic | variant | 67 → 70 instructions (+3 / −0), 1 new branch | U |  |
| tpov_0088:3026 | 0x17D90 | 199 | tpov_008d:3027 | CHANGED-logic med | see `combat-menu.md` Aim | W | FightMenu._cotabAimTakesCreature, FightMenu | tpov_00c9:2c85 | CHANGED-logic | variant | 177 → 199 instructions (+35 / −13), 3 new branches, calls +4 −3 | U |  |
| tpov_0088:304c | 0x17DB6 | 190 | — | NEW |  |  |  | — |  | new port |  | U |  |
| tpov_0088:3219 | 0x17F83 | 132 | tpov_008d:31d8 | SAME | see `combat-menu.md` Target | W | FightMenu; oracle + test | tpov_00c9:2e7c | CHANGED-logic | reuse | data / strings moved (3) | U |  |
| tpov_0088:33ce | 0x18138 | 480 | tpov_008d:3395 | CHANGED-logic med | see `combat-menu.md` Manual | W | FightMenu.CotabManual, FightMenu, FightSpells.CotabDimensionDoor; oracle + test | tpov_00c9:302d | CHANGED-logic | variant | 489 → 480 instructions (+91 / −100), 3 new branches, calls +2 −6 | U |  |
| tpov_0088:34d8 | 0x18242 | 455 | — | NEW |  |  |  | — |  | new port |  | U |  |
| tpov_0088:38d2 | 0x1863C | 83 | tpov_008d:388f | CHANGED-logic med | see `combat-menu.md` Candidates | W | PoR port (same code) | tpov_00c9:353b | CHANGED-logic med | variant | 62 → 83 instructions (+27 / −6), 2 new branches, calls +1 | U |  |
| tpov_0088:39ad | 0x18717 | 147 | tpov_008d:3932 | SAME | see `combat-menu.md` Aim | W | FightMenu.AimStepIndex | tpov_00c9:3610 | CHANGED-logic med | reuse | data / strings moved (6) | U |  |
| tpov_0088:3b80 | 0x188EA | 370 | tpov_008d:3b25 | CHANGED-logic `low` | see `combat-format.md` Attacks | W | CombatChooser, CombatScreen.AimMenuRepeatKey, CombatScreen.CotabAimMenuKey; oracle + test | tpov_00c9:37db | CHANGED-logic | variant | 315 → 370 instructions (+167 / −112), 13 new branches, calls +5 −10 | U |  |
| tpov_0088:3f9f | 0x18D09 | 187 | tpov_008d:3e44 | CHANGED-logic | see `combat-format.md` Attacks | W | EffectHandlers.CotabArenaNil; oracle + test | tpov_00c9:3bf1 | CHANGED-logic | variant | 159 → 187 instructions (+28 / −0), 4 new branches, calls +1 | U |  |
| tpov_0088:41e2 | 0x18F4C | 76 | tpov_008d:48d9 | CHANGED-layout | Alt-X debugging switch | W | ExploreScreen, ExploreScreen.AltXAllowed, FightMenu; oracle + test | tpov_00c9:3e2d | CHANGED-logic | reuse + CoK layout | same code, 5 record field offsets | U |  |
| tpov_0088:42bc | 0x19026 | 4 | tpov_008d:49b3 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00c9:3f03 | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_0092, GAME.OVR 0x192C5–0x1A470: explore & overland (5 rules rows: SAME 0, CHANGED 5, NEW 0)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0092:0275 | 0x1953A | 43 | tpov_0099:0275 | CHANGED-layout | some party member has a level in class k (door menu) | W | DoorMember, DoorMember.HasThief | tpov_00d6:023d | CHANGED-logic | reuse + CoK layout | same code, 4 record field offsets | P | DoorMember.HasThief / OldThiefActive (CoK human race 6, first of seven levels); docs/re/cok-explore.md section 1; CokExploreProgramTests.Door_and_roll_routines_match_the_program (cok_explore_oracle.py); caller AreaLoop.DoorMenu runs once a CoK area plays through AreaLoop (Cok12 profile Doors rule set not checked) [?] |
| tpov_0092:02f3 | 0x195B8 | 299 | tpov_0099:02f3 | CHANGED-minor | door Bash | W | DoorRules; oracle + test | tpov_00d6:02b7 | CHANGED-logic | small variant | 299 → 299 instructions (+1 / −1) | P | DoorRules.Bash with DoorRuleSet.Cotab (same tables in CoK); docs/re/cok-explore.md section 1; CokExploreProgramTests.Door_and_roll_routines_match_the_program (cok_explore_oracle.py); same caller note |
| tpov_0092:05b6 | 0x1987B | 81 | tpov_0099:05b6 | CHANGED-minor | door Pick | W | DoorRules.Pick on Curse records (DoorMember.FromRecord, Cotab layout); CotabDoorProgramTests pick case (cotab… | tpov_00d6:0576 | CHANGED-logic | small variant | 81 → 81 instructions (+1 / −1) | P | DoorRules.Pick (open locks rec 0xDC via CreatureLayout.Cok); docs/re/cok-explore.md section 1; CokExploreProgramTests.Door_and_roll_routines_match_the_program (cok_explore_oracle.py); same caller note |
| tpov_0092:06c6 | 0x1998B | 33 | tpov_0099:06c6 | CHANGED-layout | some party member has spell n memorised (door menu, via 0x16C76) | W | PoR port (same code) | tpov_00d6:0682 | CHANGED-logic med | reuse + CoK layout | same code, 2 record field offsets | P | DoorMember.SlotOf (58 slots at rec 0x1E); docs/re/cok-explore.md section 1; CokExploreProgramTests.Door_and_roll_routines_match_the_program (cok_explore_oracle.py); same caller note |
| tpov_0092:0720 | 0x199E5 | 29 | tpov_0099:0720 | CHANGED-layout | door Knock | W | PoR port (same code) | tpov_00d6:06d6 | CHANGED-layout | reuse + CoK layout | same code, 1 text | P | DoorRules.Knock; docs/re/cok-explore.md section 1; CokExploreProgramTests.Door_and_roll_routines_match_the_program (cok_explore_oracle.py); same caller note |

#### Unit tpov_009a, GAME.OVR 0x1A66E–0x1D4BA: camp (23 rules rows: SAME 4, CHANGED 17, NEW 2)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_009a:0032 | 0x1A6A0 | 124 | tpov_009d:0032 | CHANGED-logic | see `camp.md` The camp: rest, magic, save and alter (Pool of Radiance, DOS v1.3) | W | CreatureLayout, CampSpells.SlotCount; oracle + test | tpov_00e1:0023 | CHANGED-logic med | variant | 121 → 124 instructions (+3 / −0), 1 new branch | P | CampSpells.SlotCount (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:0195 | 0x1A803 | 134 | — | NEW |  |  |  | tpov_00e1:01cf | CHANGED-logic | SotSB variant |  | P | SotSB-variant row, not read for CoK; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:088b | 0x1AEF9 | 158 | tpov_009d:0353 | CHANGED-minor |  | — | not a routine: the Cast / Memorize / Scribe refusal strings before the check :03a0 (CampSpells.Check, CotabMe… | — |  | small variant | 159 → 158 instructions (+1 / −2) | — | not a routine: Cast/Memorize/Scribe refusal strings before :08d8 |
| tpov_009a:08d8 | 0x1AF46 | 114 | tpov_009d:03a0 | CHANGED-layout | see `camp.md` Check | W | CampScreens.Allowed, CampSpells.Check; oracle + test | tpov_00e1:089c | CHANGED-layout | reuse + CoK layout | same code, 2 record field offsets | P | CampSpells.Check (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:1098 | 0x1B706 | 201 | tpov_009d:09db | CHANGED-logic med | see `camp.md` Memorize | W | inside Memorize :0955 (loop top :09d7): CampScreens.Memorise/CampSpells marks; CotabMemorizeProgramTests memo… | tpov_00e1:0e3d | CHANGED-logic med | variant | 126 → 201 instructions (+75 / −0), 6 new branches, calls +5 | P | CokCampSpells.CanMark/MarkMemorise (marks when :0700 leaves a slot or a mage has DS:7144's moon bonus; :0700 and :0b24 oracle-checked in CokCampProgramTests, cok_camp_oracle.py); the sort :0fb2 not read [?] (Curse's CampSpells.Sort); needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:12be | 0x1B92C | 352 | tpov_009d:0b3e | CHANGED-logic med |  | — | not a routine: Scribe's message strings before :0bab (CampSpells.MarkScribe, CotabMemorizeProgramTests) — str… | — |  | variant | 295 → 352 instructions (+64 / −7), 5 new branches, calls +7 −2 | — | not a routine: Scribe's message strings before :132b |
| tpov_009a:132b | 0x1B999 | 278 | tpov_009d:0bab | CHANGED-logic med | see `camp.md` Scribe | W | CampScreens.ScribeMessage; oracle + test | tpov_00e1:10a7 | CHANGED-logic med | variant | 229 → 278 instructions (+51 / −2), 4 new branches, calls +7 −2 | P | CampScreens.ScribeMessage (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:16f0 | 0x1BD5E | 600 | tpov_009d:0f7c | CHANGED-logic |  | — | not a routine: the effect-name strings before Display :103a (EffectLabel.* in CotabTextCatalog, CampScreens D… | — |  | variant | 609 → 600 instructions (+5 / −14), calls +1 (1 to Curse-only routines) −1 | — | not a routine: effect-name strings before Display :17ae |
| tpov_009a:17ae | 0x1BE1C | 492 | tpov_009d:103a | CHANGED-logic | see `camp.md` Display | W | CampScreens, CampSpells.CotabExtraLabelledEffects, CampSpells; oracle + test | tpov_00e1:158d | CHANGED-logic `low` | variant | 502 → 492 instructions (+2 / −12), calls −1 | P | CampScreens Display / CampSpells (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:1cea | 0x1C358 | 104 | tpov_009d:158d | CHANGED-layout | see `camp.md` Alter | W | PoR port (same code) | tpov_00e1:182e | CHANGED-logic med | reuse + CoK layout | same code, 20 record field offsets | P | Alter (PoR port) (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:1e42 | 0x1C4B0 | 84 | tpov_009d:16e5 | CHANGED-layout | see `camp.md` Alter | W | PoR port (same code) | tpov_00e1:196f | CHANGED-logic med | reuse + CoK layout | same code, 18 record field offsets | P | Alter (PoR port) (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:1fc1 | 0x1C62F | 102 | tpov_009d:1864 | CHANGED-constants | see `camp.md` Order | W | RestUi.Order on Curse; diff is only the moved menu table and DS cells (6520 current) — camp Order: pick and p… | tpov_00e1:1ad8 | CHANGED-logic | small variant | same code, 3 constants | P | RestUi.Order (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:2126 | 0x1C794 | 136 | tpov_009d:19c9 | CHANGED-layout | see `camp.md` Drop | W | PoR port (same code) | tpov_00e1:1c53 | CHANGED-logic | reuse + CoK layout | same code, 3 record field offsets | P | Drop (PoR port) (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:2272 | 0x1C8E0 | 69 | — | NEW |  |  |  | tpov_00e1:1db0 | CHANGED-logic | SotSB variant |  | P | SotSB-variant row, not read for CoK; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:2384 | 0x1C9F2 | 146 | tpov_009d:1b7b | SAME | see `camp.md` Speed | W | CotabLoadResult.Ds4FD7 | tpov_00e1:1ed8 | SAME | reuse | data / strings moved (16) | P | Speed (CotabLoadResult.Ds4FD7) (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:270e | 0x1CD7C | 13 | tpov_009d:1f02 | CHANGED-layout | FIX: member status okay test (`cotab-fix.md`) | W | CampFix.CanCast | tpov_00e1:2139 | CHANGED-logic med | reuse + CoK layout | same code, 1 record field offset | P | CampFix.CanCast (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:272e | 0x1CD9C | 73 | tpov_009d:1f22 | CHANGED-constants | FIX: memorised cure pool (`cotab-fix.md`) | W | CampFix.RollMemorised | tpov_00e1:215c | CHANGED-logic med | small variant | same code, 2 record field offsets, 1 constant | P | CampFix.RollMemorised (1 constant differs, not read [?]) (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:27e9 | 0x1CE57 | 70 | tpov_009d:1fdd | SAME |  | W | CampFix.RollSlots | tpov_00e1:2291 | CHANGED-logic med | reuse |  | P | CampFix.RollSlots (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:289b | 0x1CF09 | 33 | tpov_009d:208f | CHANGED-layout | FIX: missing HP sum (`cotab-fix.md`) | W | CampFix.Missing | tpov_00e1:2377 | CHANGED-logic med | reuse + CoK layout | same code, 4 record field offsets | P | CampFix.Missing (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:28f9 | 0x1CF67 | 142 | tpov_009d:20ed | CHANGED-layout |  | W | CampFix.RestMinutes | tpov_00e1:23d1 | CHANGED-logic med | reuse + CoK layout | same code, 8 record field offsets | P | CampFix.RestMinutes (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:2a8c | 0x1D0FA | 63 | tpov_009d:2280 | CHANGED-layout |  | W | CampFix.HandOut | tpov_00e1:27c2 | CHANGED-logic | reuse + CoK layout | same code, 6 record field offsets | P | CampFix.HandOut (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:2b44 | 0x1D1B2 | 68 | tpov_009d:2338 | SAME | camp FIX (`cotab-fix.md`) | W | CampCare.Fix, CampCare, CampFix.Run | tpov_00e1:2f86 | CHANGED-logic `low` | reuse | data / strings moved (6) | P | CampCare.Fix / CampFix.Run (Curse's port) on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_009a:2e48 | 0x1D4B6 | 4 | tpov_009d:2610 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00e1:331a | CHANGED-minor `low` | reuse |  | P | empty routine (PoR port); needs the CoK host (Importable=false: no CoK camp runs) |

#### Unit tpov_00a4, GAME.OVR 0x20209–0x269D0: spells & effects, menus, party & creation (2 rules rows: SAME 0, CHANGED 2, NEW 0)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00a4:257c | 0x22785 | 52 | tpov_00a7:24ee | CHANGED-constants | effect handler 90 | W | CotabModify.ConAdjust | tpov_00ef:22cf | CHANGED-constants | small variant | same code, 1 constant | U |  |
| tpov_00a4:4d9e | 0x24FA7 | 718 | tpov_00a7:4d07 | CHANGED-logic med | Train Character (level up) | W | CotabHillsfarImport, CotabHillsfarImport.DemiHumanLimit, CotabHillsfarImport.TrainSilently; oracle + test | tpov_00ef:4a8e | CHANGED-logic med | variant | 900 → 718 instructions (+17 / −199), 3 new branches, calls +2 (2 to Curse-only routines) −5 | U |  |

#### Unit tpov_00a8, GAME.OVR 0x26D6B–0x2A4DD: shops, items & treasure (21 rules rows: SAME 2, CHANGED 11, NEW 8)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00a8:00a3 | 0x26E0E | 598 | tpov_00af:0081 | CHANGED-logic `low` | see `start-menu.md` 3. Create | W | CotabTextCatalog.Image; oracle + test | tpov_0100:0041 | CHANGED-logic med | variant | 535 → 598 instructions (+275 / −212), 17 new branches, calls +13 (1 to Curse-only routines) −4 | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00a8:0736 | 0x274A1 | 28 | — | NEW |  |  |  | tpov_0100:0709 | SAME | SotSB variant |  | P | cited in a spec only |
| tpov_00a8:0b50 | 0x278BB | 174 | tpov_00af:09ae | CHANGED-logic med | see `start-menu.md` Modify | W | CombatSheet.Build: abilities via CreatureLayout.Cotab stride 2 (+0x11+2i), exceptional at Cotab offset; rest… | tpov_0100:0ae2 | SAME | variant | 135 → 174 instructions (+39 / −0), 3 new branches, calls +2 | P | cited in a spec only |
| tpov_00a8:12be | 0x28029 | 550 | tpov_00af:10a6 | CHANGED-logic | item record debug display: unreachable (V is no hotkey; the list loops on extended keys;… | N | developer page, unreachable in play: V is no hotkey of the Items line and the list loops on extended keys (DO… | — |  | not ported (N) | 511 → 550 instructions (+39 / −0), calls +4 | N | Curse partner N |
| tpov_00a8:17f9 | 0x28564 | 561 | tpov_00af:1583 | CHANGED-logic | View's Items page (Ready, Use, Trade, Drop, Halve, Join, Sell, Id) | W | FightItemScreens, FightItemScreens.ItemsEntriesCotab, FightItemScreens.Use; oracle | tpov_0100:136a | CHANGED-logic med | variant | 549 → 561 instructions (+12 / −0), 1 new branch, calls +1 | U |  |
| tpov_00a8:1d96 | 0x28B01 | 70 | — | NEW |  |  |  | tpov_0100:1a23 | CHANGED-logic `low` | SotSB variant |  | P | CokItems.Handler; Client Trading.ItemHandler picks it for a CoK kit (CokItemRules, CokItemCalls: 00db:01a8 item effect and 00db:1743 Strength not ported [?]); needs the CoK host (no CoK kit built in the Client yet) |
| tpov_00a8:1e49 | 0x28BB4 | 307 | — | NEW |  |  |  | — |  | new port |  | — | not a routine: Ready's message strings (:1e41..:1ea6) before :1ea7 |
| tpov_00a8:1ea7 | 0x28C12 | 249 | tpov_00af:1ed6 | CHANGED-logic med | Ready / unready an item (refusals: cursed, class, slot, hands; item handler 0x2AEEA) | W | PartyMenuFlow, TradeContext.CotabItemRules, CotabItemHandler.Ready; oracle + test | tpov_0100:1c0f | CHANGED-logic med | variant | 200 → 249 instructions (+49 / −0), 9 new branches, calls +6 (2 to Curse-only routines) −2 | P | CokItems.Ready; CokItemsProgramTests (oracle cok_ready_oracle.py, 600 cases); docs/re/cok-items.md section 1; needs the CoK host (no live caller: Trading/PartyMenuFlow pick CotabItemRules for a Cotab kit, a CoK branch is not wired) |
| tpov_00a8:2234 | 0x28F9F | 63 | tpov_00af:21d5 | SAME | see `camp.md` Halve | W | PoR port (same code) | tpov_0100:1f28 | CHANGED-logic `low` | reuse | data / strings moved (1) | P | cited in a spec only |
| tpov_00a8:22e4 | 0x2904F | 154 | tpov_00af:2285 | CHANGED-layout | see `camp.md` Halve | W | PoR port (same code) | tpov_0100:2230 | CHANGED-logic `low` | reuse + CoK layout | same code, 2 record field offsets | U |  |
| tpov_00a8:2822 | 0x2958D | 164 | tpov_00af:27c2 | CHANGED-logic `low` | see `camp.md` Sell and Id over the Items page | W | ShopRules.SellPrice / Sell via CharacterView.SellOnPage: same price, the deal question, pp / gp split, pool o… | tpov_0100:2bd9 | CHANGED-logic `low` | variant | 89 → 164 instructions (+75 / −0), 3 new branches, calls +9 | P | CokShop.SellPrice / CokShop.Sell (steel 0xF3, pool DS:6B1C); CokShopProgramTests (oracle cok_sell_oracle.py, 400 cases); docs/re/cok-items.md section 3; needs the CoK host (no live caller) |
| tpov_00a8:2a2b | 0x29796 | 229 | tpov_00af:29fb | CHANGED-logic med |  | — | not a routine: the Id box's message strings before :2a29 (used by CharacterView.IdentifyOnPage) — strings | — |  | variant | 227 → 229 instructions (+12 / −10) | P | an address inside cited: tpov_00a8:2a59 |
| tpov_00a8:2a59 | 0x297C4 | 198 | tpov_00af:2a29 | CHANGED-logic | shop Id box | W | CharacterView.IdentifyOnPage/Identify; Curse change is only extra 0 display arguments — shop Id box: price, d… | tpov_0100:303a | CHANGED-logic med | variant | 193 → 198 instructions (+7 / −2) | P | cited in a spec only |
| tpov_00a8:3424 | 0x2A18F | 42 | tpov_00af:33ae | CHANGED-minor | see `shop-format.md` Gold total | W | CotabHillsfarImport.CoinValueInGold, CotabTraining.Gold, CotabVenues.Pay | tpov_0100:3a8e | CHANGED-logic med | small variant | 44 → 42 instructions (+0 / −2) | P | CokShop.CharacterSteel; CokTempleProgramTests (100 totals); section 4; needs the CoK host (no live caller) |
| tpov_00a8:34ec | 0x2A257 | 153 | tpov_00af:347c | CHANGED-minor | spell list window (type, action) | W | SpellLists, CampScreens, CombatChooser.CotabCastRows; oracle + test | tpov_0100:3b5a | CHANGED-logic | small variant | 157 → 153 instructions (+0 / −4), calls −1 | U |  |
| tpov_00a8:3652 | 0x2A3BD | 8 | — | NEW |  |  |  | — |  | new port |  | P | read: stub returning 0 (far pointer arg), docs/re/cok-items.md section 5; not ported, callers not traced |
| tpov_00a8:3665 | 0x2A3D0 | 8 | — | NEW |  |  |  | — |  | new port |  | P | read: stub returning 0 (far pointer arg), docs/re/cok-items.md section 5; not ported, callers not traced |
| tpov_00a8:3678 | 0x2A3E3 | 6 | — | NEW |  |  |  | — |  | new port |  | P | read: empty procedure (far pointer arg), docs/re/cok-items.md section 5 |
| tpov_00a8:3684 | 0x2A3EF | 6 | — | NEW |  |  |  | — |  | new port |  | P | read: empty procedure (far pointer arg), docs/re/cok-items.md section 5 |
| tpov_00a8:36cc | 0x2A437 | 67 | — | NEW |  |  |  | tpov_0100:40c8 | CHANGED-logic med | SotSB variant |  | U |  |
| tpov_00a8:376e | 0x2A4D9 | 4 | tpov_00af:3964 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0100:41c4 | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_00af, GAME.OVR 0x2A85E–0x2B88D: camp (17 rules rows: SAME 6, CHANGED 9, NEW 2)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00af:001e | 0x2A87C | 99 | — | NEW |  |  |  | — |  | new port |  | P | CokMoons.Step; CokCampProgramTests.Midnight_advance_matches_the_program (cok_camp_oracle.py); no live caller: the CoK ECL profile has no clock (EclProfiles.Cok12, area loop not read [?]), so no midnight reaches it; also needs the CoK host |
| tpov_00af:0143 | 0x2A9A1 | 27 | — | NEW |  |  |  | — |  | new port |  | P | CokMoons.Midnight; CokCampProgramTests.Midnight_advance_matches_the_program; no live caller (no CoK clock, needs the CoK host) |
| tpov_00af:0171 | 0x2A9CF | 243 | tpov_00b6:001e | CHANGED-logic | see `camp.md` The camp: rest, magic, save and alter (Pool of Radiance, DOS v1.3) | W | IEclHost | tpov_010c:0000 | CHANGED-logic med | variant | 248 → 243 instructions (+0 / −5) | P | IEclHost rest/clock (Curse tpov_00b6:001e) reused, 5 instructions fewer not read [?]; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_00af:0459 | 0x2ACB7 | 74 | tpov_00b6:0317 | CHANGED-logic | see `camp.md` Rest-time arithmetic | W | IEclHost, EclAreaLoopRules.ClockFirstCell | tpov_010c:0240 | CHANGED-logic med | variant | 69 → 74 instructions (+6 / −1), 2 new branches, calls +1 (1 to Curse-only routines) | P | CokMoons.Normalise; CokCampProgramTests.Clock_carry_matches_the_program; GameClock has no CoK hook yet (ClockFirstCell for CoK, the hour carry's moon step) and no CoK host |
| tpov_00af:0517 | 0x2AD75 | 19 | tpov_00b6:03c8 | SAME | see `camp.md` Rest → | W | PoR port (same code) | tpov_010c:0307 | CHANGED-minor | reuse | data / strings moved (8) | P | Curse's tpov_00b6 partner port reused on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_00af:0549 | 0x2ADA7 | 67 | tpov_00b6:03fa | SAME | see `camp.md` Rest → | W | EclOpcodes, IEclHost, EclAreaLoopRules.SearchModeCell; test | tpov_010c:033b | SAME | reuse | data / strings moved (2) | P | Curse's tpov_00b6 partner port reused on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_00af:05ee | 0x2AE4C | 92 | tpov_00b6:049f | SAME | see `camp.md` Rest → | W | PoR port (same code) | tpov_010c:03e0 | CHANGED-minor | reuse | data / strings moved (11) | P | Curse's tpov_00b6 partner port reused on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_00af:06d9 | 0x2AF37 | 54 | tpov_00b6:058a | SAME | rest-time two-digit number text | W | PoR port (same code) | tpov_010c:04c8 | SAME | reuse | data / strings moved (1) | P | Curse's tpov_00b6 partner port reused on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_00af:0764 | 0x2AFC2 | 110 | tpov_00b6:0615 | SAME | see `camp.md` Rest → | W | RestUi.Draw / CampTime.TwoDigits; Curse change is only an extra 0 argument to the text calls — rest-time disp… | tpov_010c:0553 | CHANGED-logic | reuse | data / strings moved (5) | P | Curse's tpov_00b6 partner port reused on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_00af:08a0 | 0x2B0FE | 131 | tpov_00b6:0751 | CHANGED-layout | see `camp.md` Rest-time menu | W | RestUi.RestMenu, CotabTextCatalog; oracle + test | tpov_010c:0691 | CHANGED-layout | reuse + CoK layout | same code, 1 text | P | Curse's tpov_00b6 partner port reused on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_00af:09f0 | 0x2B24E | 65 | tpov_00b6:08a1 | CHANGED-layout | see `camp.md` Rest → | W | RestUi.PartyHealed, RestUi, ICampRestUi; test | tpov_010c:07e1 | CHANGED-logic | reuse + CoK layout | same code, 2 record field offsets, 1 text | P | Curse's tpov_00b6 partner port reused on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_00af:0aaf | 0x2B30D | 68 | tpov_00b6:0960 | CHANGED-constants | see `camp.md` Rest → | W | RestUi.SpellMessage, CampSpells, CampSpells.SlotCount; oracle + test | tpov_010c:089c | CHANGED-constants | small variant | same code, 1 array base not in the data map, 1 constant, 1 text | P | Curse's tpov_00b6 partner port reused on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_00af:0b71 | 0x2B3CF | 105 | tpov_00b6:0a22 | CHANGED-constants | see `camp.md` Rest → | W | CampSpells.FinishScribe; oracle | tpov_010c:095e | CHANGED-logic med | small variant | same code, 1 array base not in the data map, 3 record field offsets, 1 text | P | Curse's tpov_00b6 partner port reused on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_00af:0c9c | 0x2B4FA | 68 | tpov_00b6:0b4d | CHANGED-layout | see `camp.md` Rest → | W | CampRest.PrepTick (Cotab: timer lowered only above 0) + CampTests (s150) — rest tick: per-member prep timer,… | tpov_010c:0b8e | CHANGED-logic | reuse + CoK layout | same code, 3 record field offsets | P | Curse's tpov_00b6 partner port reused on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_00af:0d52 | 0x2B5B0 | 66 | tpov_00b6:0c03 | CHANGED-layout | see `camp.md` Rest → | W | PoR port (same code) | tpov_010c:0c3f | CHANGED-logic | reuse + CoK layout | same code, 5 record field offsets | P | Curse's tpov_00b6 partner port reused on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_00af:0e3e | 0x2B69C | 195 | tpov_00b6:0cef | CHANGED-calls | rest loop | W | CampCare, RestUi, CampRest.CotabSafeTicksCell; test | tpov_010c:0d25 | CHANGED-logic | small variant | same code, 2 record field offsets, 6 text; calls +1 (1 to Curse-only routines) −1 | P | Curse's tpov_00b6 partner port reused on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |
| tpov_00af:102b | 0x2B889 | 4 | tpov_00b6:0edc | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_010c:0f14 | CHANGED-minor `low` | reuse |  | P | Curse's tpov_00b6 partner port reused on CoK's layout, no CoK oracle yet; needs the CoK host (Importable=false: no CoK camp runs) |

#### Unit tpov_00b3, GAME.OVR 0x2B8F2–0x2DAB4: shops, items & treasure (14 rules rows: SAME 3, CHANGED 10, NEW 1)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00b3:0019 | 0x2B90B | 12 | tpov_00ba:0019 | SAME | see `character-format.md` Strength code and carrying allowance (program read s12) | W | PoR port (same code) | tpov_013c:0000 | SAME | reuse |  | P | CokShop.CarryLimit (allowance + 1500); covered by CokShopProgramTests; tpov_00e6:153b allowance not re-read; needs the CoK host |
| tpov_00b3:00d3 | 0x2B9C5 | 49 | tpov_00ba:00c1 | CHANGED-minor | see `shop-format.md` Gold total | W | CotabVenues.Pay | tpov_013c:00e9 | CHANGED-logic med | small variant | 51 → 49 instructions (+0 / −2) | P | CokShop.PoolSteelTotal (coin worth DS:0F46 = 1,5,10,25,50, DS:0F56 = 50); CokTempleProgramTests (100 totals); section 4; needs the CoK host (no live caller) |
| tpov_00b3:0155 | 0x2BA47 | 21 | tpov_00ba:0149 | CHANGED-logic med | see `shop-format.md` Paying | W | CotabVenues.Pay | tpov_013c:0164 | CHANGED-logic med | variant | 31 → 21 instructions (+0 / −10) | P | CokShop.SetSteel, read (docs/re/cok-items.md section 4), no oracle; needs the CoK host |
| tpov_00b3:018f | 0x2BA81 | 23 | tpov_00ba:019e | CHANGED-logic med | see `shop-format.md` Money | W | PoR port (same code) | tpov_013c:01b9 | CHANGED-logic med | variant | 34 → 23 instructions (+0 / −11) | P | CokShop.SetPoolSteel, read (docs/re/cok-items.md section 4), no oracle; needs the CoK host |
| tpov_00b3:01f2 | 0x2BAE4 | 55 | tpov_00ba:021c | CHANGED-minor | see `shop-format.md` Add platinum | W | CotabHillsfarImport.GivePlatinum | tpov_013c:0237 | CHANGED-logic med | small variant | 53 → 55 instructions (+2 / −0), calls +2 | P | CokShop.AddSteel, read (docs/re/cok-items.md section 4), no oracle of its own (overload check oracle-covered via Sell); needs the CoK host |
| tpov_00b3:0a81 | 0x2C373 | 89 | tpov_00ba:0aa0 | CHANGED-minor | see `shop-format.md` Take | W | PoR port (same code) | tpov_013c:0b23 | CHANGED-logic med | small variant | 87 → 89 instructions (+2 / −0), calls +2 | U |  |
| tpov_00b3:0b95 | 0x2C487 | 125 | tpov_00ba:0bab | CHANGED-logic med | coin row parser: the picked row's coin kind and its amount-question label | W | PoR port (same code) | tpov_013c:0c3a | CHANGED-logic med | variant | 125 → 125 instructions (+20 / −20), 1 new branch, calls reordered | U |  |
| tpov_00b3:0d01 | 0x2C5F3 | 267 | tpov_00ba:0d0a | CHANGED-logic med | see `combat-format.md` After combat | W | MoneyScreens.Take; Curse draws root:1330 in place of PoR's empty-titled window (same box); rest same — Take c… | tpov_013c:0da4 | CHANGED-logic | variant | 241 → 267 instructions (+27 / −1), 1 new branch, calls +4 | P | cited in a spec only |
| tpov_00b3:0fb1 | 0x2C8A3 | 30 | tpov_00ba:0f7b | SAME | see `combat-format.md` After combat | W | PoR port (same code) | tpov_013c:105c | SAME | reuse | data / strings moved (4) | U |  |
| tpov_00b3:1005 | 0x2C8F7 | 23 | tpov_00ba:0fcf | CHANGED-logic | see `item-format.md` Types 1–59, 73, 77, 93 | W | TreasureMaker.PlusRollCotab (1-14 -> 1, 15-20 -> 2) + TreasureMakerTests (s150) — magic item plus roll | tpov_013c:10b0 | CHANGED-logic med | variant | 25 → 23 instructions (+1 / −3), 1 new branch | P | cited in a spec only |
| tpov_00b3:1039 | 0x2C92B | 747 | tpov_00ba:1007 | CHANGED-logic med | see `ecl-format.md` Encounters (program read 2026-11-17) | W | TreasureMaker.MakeCotab (type branches, scroll levels 1d5, table entries, plus/save 1) + TreasureMakerTests (… | tpov_013c:10f2 | CHANGED-logic med | variant | 781 → 747 instructions (+180 / −214), 19 new branches, calls +3 | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00b3:1917 | 0x2D209 | 819 | — | NEW |  |  |  | tpov_013c:19e0 | CHANGED-logic | SotSB variant |  | — | not a routine: the appraiser's strings before :1929 |
| tpov_00b3:1929 | 0x2D21B | 809 | tpov_00ba:1928 | CHANGED-logic | see `combat-format.md` Shop | W | MoneyScreens.Appraise; diff only gem/jewel offsets (+0x105/+0x107 via Money) and extra 0 display args — Appra… | tpov_013c:19f2 | CHANGED-logic | variant | 819 → 809 instructions (+0 / −10) | P | cited in a spec only |
| tpov_00b3:21be | 0x2DAB0 | 4 | tpov_00ba:21db | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_013c:22d0 | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_00ba, GAME.OVR 0x2DC0B–0x33AFC: spells & effects (107 rules rows: SAME 42, CHANGED 48, NEW 17)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00ba:001e | 0x2DC29 | 37 | — | NEW |  |  |  | — |  | new port |  | P | cited in a spec only |
| tpov_00ba:0083 | 0x2DC8E | 125 | tpov_00c2:001e | CHANGED-logic |  | W | CotabTraining.CanCast, PartyMenuFlow.CotabLearnRows, CampSpells.CotabCastable; oracle | tpov_0113:0000 | CHANGED-logic med | variant | 123 → 125 instructions (+2 / −0), 1 new branch | P | cited in a spec only |
| tpov_00ba:0628 | 0x2E233 | 317 | tpov_00c2:05b9 | CHANGED-constants |  | W | CotabSpellLists.Build modes 0/1/4/5 + FightSpells.CotabListHeadings; CotabSpellListProgramTests (420 cases) —… | tpov_0113:05d3 | CHANGED-logic med | small variant | same code, 10 array base not in the data maps, 6 constants | P | cited in a spec only |
| tpov_00ba:0981 | 0x2E58C | 81 | tpov_00c2:0912 | CHANGED-logic | scroll spell list (readable items) | W | CotabSpellLists.Build mode 2 / Identifies (dual-class cleric test); CombatItemScreens scroll use; CotabSpellL… | tpov_0113:08dd | CHANGED-logic med | variant | 76 → 81 instructions (+7 / −2) | P | cited in a spec only |
| tpov_00ba:0a6f | 0x2E67A | 60 | tpov_00c2:09f4 | CHANGED-logic med | scroll lists of modes 3 / 6: clears DS:477F / DS:4843, 0x27466 per readable item | W | PoR port (same code) | tpov_0113:09f5 | CHANGED-logic `low` | variant | 44 → 60 instructions (+16 / −0), 4 new branches | P | cited in a spec only |
| tpov_00ba:0ecb | 0x2EAD6 | 69 | tpov_00c2:0de5 | CHANGED-constants | see `combat-menu.md` Cast , from the menu with no spell) | W | oracle | tpov_0113:0ee1 | CHANGED-logic med | small variant | same code, 5 array base not in the data maps | P | cited in a spec only |
| tpov_00ba:0f78 | 0x2EB83 | 103 | tpov_00c2:0e92 | CHANGED-logic | see `spells-effects.md` Duration | W | FightSpells.Duration (PoR's 0x277EE on Curse's spell table, FightSpells.Cotab.cs header); spell oracle cases… | tpov_0113:0f97 | CHANGED-logic med | variant | 99 → 103 instructions (+4 / −0), 1 new branch | P | cited in a spec only |
| tpov_00ba:127e | 0x2EE89 | 103 | tpov_00c2:114d | CHANGED-minor | spell routine for spell 0 | W | CampCast.PickFor, EffectHandlers, EffectHandlers.CotabSpecialPick; oracle + test | tpov_0113:1253 | CHANGED-logic | small variant | 101 → 103 instructions (+2 / −0) | P | cited in a spec only |
| tpov_00ba:1415 | 0x2F020 | 368 | tpov_00c2:12e1 | CHANGED-constants | cast a spell (pick, aim, routine call) | W | CampScreens, CampScreens.CastHooks, CombatChooser.FlightCotab; oracle + test | tpov_0113:1403 | CHANGED-logic med | small variant | same code, 1 array base not in the data map, 2 record field offsets, 1 constant | P | cited in a spec only |
| tpov_00ba:17aa | 0x2F3B5 | 25 | tpov_00c2:1676 | SAME |  | W | FightSpells.CotabCone → CotabLine ctor (the cone's line set-up, tpov_011c:01a5); CotabHigh cone ids 84/92/98… | tpov_0113:17b0 | CHANGED-minor | reuse |  | U |  |
| tpov_00ba:17eb | 0x2F3F6 | 26 | tpov_00c2:16b7 | SAME |  | W | FightSpells.CotabCone local Clamp (x 0..49, y 0..24); cotab-spells.md cone step 2 — clamps a map square to th… | tpov_0113:17f3 | CHANGED-minor | reuse |  | U |  |
| tpov_00ba:1836 | 0x2F441 | 73 | tpov_00c2:1702 | SAME |  | W | FightSpells.Side | tpov_0113:1840 | CHANGED-logic | reuse |  | U |  |
| tpov_00ba:1903 | 0x2F50E | 396 | tpov_00c2:17cf | CHANGED-logic |  | W | FightSpells, FightSpells.CotabConeResidue, FightSpells.CotabCone; oracle + test | tpov_0113:1910 | CHANGED-logic | variant | 356 → 396 instructions (+40 / −0), 4 new branches, calls +1 | P | cited in a spec only |
| tpov_00ba:1cbd | 0x2F8C8 | 142 | tpov_00c2:1b24 | CHANGED-logic | not in the PoR ledger | W | FightSpells.CotabHoldTargets; oracle | tpov_0113:1cc8 | CHANGED-logic | variant | 143 → 142 instructions (+3 / −4), 2 new branches | P | cited in a spec only |
| tpov_00ba:1e34 | 0x2FA3F | 77 | tpov_00c2:1ca0 | CHANGED-logic | see `spells-effects.md` Spells | W | PoR port (same code) | tpov_0113:1e58 | CHANGED-logic | variant | 75 → 77 instructions (+2 / −0), 1 new branch | P | cited in a spec only |
| tpov_00ba:1efb | 0x2FB06 | 18 | tpov_00c2:1d60 | CHANGED-layout | spell routine for spell 1 | W | PoR port (same code) | tpov_0113:1f14 | CHANGED-logic med | reuse + CoK layout | same code, 1 record field offset | P | cited in a spec only |
| tpov_00ba:1f2c | 0x2FB37 | 19 | tpov_00c2:1d91 | SAME | spell routine for spell 2 | W | PoR port (same code) | tpov_0113:1f47 | CHANGED-logic med | reuse | data / strings moved (3) | P | cited in a spec only |
| tpov_00ba:1f57 | 0x2FB62 | 41 | tpov_00c2:1dbc | CHANGED-logic med | spell routine for spell 3 | W | PoR port (same code) | tpov_0113:1f7e | CHANGED-logic med | variant | 23 → 41 instructions (+18 / −0), 1 new branch, calls +1 | P | cited in a spec only |
| tpov_00ba:1fc2 | 0x2FBCD | 29 | tpov_00c2:1df8 | SAME | spell routine for spell 4 | W | PoR port (same code) | tpov_0113:1fbc | SAME | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:2004 | 0x2FC0F | 25 | tpov_00c2:1e3a | SAME | spell routine for spells 5, 11, 18, 22, 29 | W | PoR port (same code) | tpov_0113:1ff2 | CHANGED-logic med | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:203e | 0x2FC49 | 25 | tpov_00c2:1e74 | SAME | spell routine for spells 6, 7, 16, 17, 52, 53, 54 | W | PoR port (same code) | tpov_0113:202b | CHANGED-logic med | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:207d | 0x2FC88 | 25 | tpov_00c2:1eb3 | SAME | spell routine for spell 8 | W | PoR port (same code) | tpov_0113:2064 | CHANGED-logic med | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:20ab | 0x2FCB6 | 27 | tpov_00c2:1ee1 | SAME | spell routine for spell 9 | W | PoR port (same code) | tpov_0113:209e | CHANGED-minor | reuse | data / strings moved (3) | P | cited in a spec only |
| tpov_00ba:20f8 | 0x2FD03 | 84 | tpov_00c2:1f2e | CHANGED-logic | spell routine for spell 10 | W | PoR port (same code) | tpov_0113:20d1 | CHANGED-logic `low` | variant | 79 → 84 instructions (+7 / −2), 1 new branch | P | cited in a spec only |
| tpov_00ba:21d7 | 0x2FDE2 | 116 | tpov_00c2:2005 | SAME | spell routine for spell 12 | W | FightSpells.CotabEnlarge | tpov_0113:21af | CHANGED-logic med | reuse | data / strings moved (20) | P | cited in a spec only |
| tpov_00ba:230c | 0x2FF17 | 62 | tpov_00c2:213a | SAME | spell routine for spell 13 | W | FightSpells.CotabReduce | tpov_0113:22f6 | CHANGED-minor | reuse | data / strings moved (4) | P | cited in a spec only |
| tpov_00ba:23ac | 0x2FFB7 | 34 | tpov_00c2:21da | SAME | spell routine for spell 14 | W | FightSpells.CotabFriends | tpov_0113:2389 | CHANGED-logic med | reuse | data / strings moved (4) | P | cited in a spec only |
| tpov_00ba:23f3 | 0x2FFFE | 43 | tpov_00c2:2221 | SAME | spell routine for spell 15 | W | FightSpells.CotabMagicMissile | tpov_0113:23dc | CHANGED-logic med | reuse | data / strings moved (3) | P | cited in a spec only |
| tpov_00ba:2456 | 0x30061 | 25 | tpov_00c2:2284 | SAME | spell routine for spell 19 | W | PoR port (same code) | tpov_0113:243b | CHANGED-logic med | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:2484 | 0x3008F | 37 | tpov_00c2:22b2 | SAME | spell routine for spell 20 | W | FightSpells.CotabRoutine via CotabAsPor (PoR's case 20 on Curse record); DS:72BA id 20, Modelled_routines_mat… | tpov_0113:2475 | CHANGED-minor | reuse | data / strings moved (3) | P | cited in a spec only |
| tpov_00ba:24d8 | 0x300E3 | 122 | tpov_00c2:2306 | CHANGED-constants | not in the PoR ledger | W | FightSpells.CotabLowRoutine case 0x2306 → Sleep (DS:4CCD budget); Low_routines_match_DS_72BA (cotab-spells.md… | tpov_0113:24c8 | CHANGED-minor med | small variant | same code, 3 record field offsets, 1 constant | P | cited in a spec only |
| tpov_00ba:2616 | 0x30221 | 35 | tpov_00c2:2444 | SAME |  | W | FightSpells.CotabHoldPerson; oracle | tpov_0113:260a | CHANGED-logic med | reuse | data / strings moved (3) | P | cited in a spec only |
| tpov_00ba:2679 | 0x30284 | 25 | tpov_00c2:24a7 | SAME | spell routine for spell 24 | W | PoR port (same code) | tpov_0113:2667 | CHANGED-logic med | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:26b2 | 0x302BD | 25 | tpov_00c2:24e0 | SAME | spell routine for spell 25 | W | PoR port (same code) | tpov_0113:26a0 | CHANGED-logic med | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:26eb | 0x302F6 | 66 | tpov_00c2:2519 | CHANGED-logic | spell routine for spell 26 | W | PoR port (same code) | tpov_0113:26d9 | CHANGED-logic med | variant | 73 → 66 instructions (+4 / −11), calls −1 | P | cited in a spec only |
| tpov_00ba:279a | 0x303A5 | 83 | tpov_00c2:25cd | CHANGED-logic | spell routine for spell 27 | W | PoR port (same code) | tpov_0113:2773 | CHANGED-logic med | variant | 67 → 83 instructions (+16 / −0), 2 new branches, calls +1 | P | cited in a spec only |
| tpov_00ba:2877 | 0x30482 | 37 | tpov_00c2:2681 | CHANGED-logic | spell routine for spell 28 | W | PoR port (same code) | tpov_0113:2857 | SAME | variant | 36 → 37 instructions (+3 / −2) | P | cited in a spec only |
| tpov_00ba:28c7 | 0x304D2 | 25 | tpov_00c2:26d4 | SAME | spell routine for spells 30, 50 | W | PoR port (same code) | tpov_0113:28a4 | CHANGED-minor med | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:2900 | 0x3050B | 25 | tpov_00c2:270d | SAME | spell routine for spell 31 | W | PoR port (same code) | tpov_0113:28e9 | SAME | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:293b | 0x30546 | 39 | tpov_00c2:2748 | SAME | spell routine for spell 32 | W | EffectHandlers.CotabMirrorImage, FightSpells.CotabMirrorImage | tpov_0113:2916 | CHANGED-logic med | reuse | data / strings moved (3) | P | cited in a spec only |
| tpov_00ba:2999 | 0x305A4 | 25 | tpov_00c2:27a6 | SAME | spell routine for spell 33 | W | PoR port (same code) | tpov_0113:2974 | CHANGED-logic med | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:29de | 0x305E9 | 431 | tpov_00c2:27eb | CHANGED-constants | spell routine for spell 34 | W | CombatChooser, CotabCloud, FightSpells.CotabStinkingCloud | tpov_0113:29c5 | CHANGED-logic | small variant | same code, 3 array base not in the data maps | P | cited in a spec only |
| tpov_00ba:2e4e | 0x30A59 | 148 | tpov_00c2:2c5b | CHANGED-layout | spell routine for spell 35 | W | FightSpells.CotabStrength | tpov_0113:2e2c | CHANGED-logic | reuse + CoK layout | same code, 21 record field offsets | P | cited in a spec only |
| tpov_00ba:3000 | 0x30C0B | 4 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:300d | 0x30C18 | 25 | tpov_00c2:2fc4 | SAME | spell routine for spell 37 | W | PoR port (same code) | tpov_0113:31c5 | SAME | reuse | data / strings moved (5) | P | cited in a spec only |
| tpov_00ba:3053 | 0x30C5E | 25 | tpov_00c2:300a | SAME | spell routine for spell 38 | W | PoR port (same code) | tpov_0113:3202 | CHANGED-logic med | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:3080 | 0x30C8B | 49 | tpov_00c2:3037 | CHANGED-logic med | see `spells-effects.md` Spells | W | FightSpells | tpov_0113:2fbd | CHANGED-logic `low` | variant | 61 → 49 instructions (+0 / −12), calls +1 −2 | P | cited in a spec only |
| tpov_00ba:3107 | 0x30D12 | 9 | tpov_00c2:30dc | SAME | spell routine for spell 39 | W | test | tpov_0113:323b | SAME | reuse |  | P | cited in a spec only |
| tpov_00ba:3124 | 0x30D2F | 25 | tpov_00c2:30f9 | SAME | spell routine for spell 40 | W | PoR port (same code) | tpov_0113:324c | CHANGED-logic med | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:3151 | 0x30D5C | 68 | tpov_00c2:3126 | CHANGED-layout |  | W | FightSpells.CotabDispelCloudRoll | tpov_0113:3285 | CHANGED-logic | reuse + CoK layout | same code, 2 record field offsets | U |  |
| tpov_00ba:320f | 0x30E1A | 332 | tpov_00c2:31e4 | CHANGED-logic | spell routine for spells 41, 46 | W | CotabCloud.DispelTried, CotabCloud.Cells1Extended, FightSpells.CotabDispelMagic | tpov_0113:3337 | CHANGED-logic med | variant | 349 → 332 instructions (+9 / −26), calls +1 −1 | P | cited in a spec only |
| tpov_00ba:358a | 0x31195 | 35 | tpov_00c2:359a | CHANGED-layout | spell routine for spell 42 | W | PoR port (same code) | tpov_0113:36f6 | CHANGED-logic med | reuse + CoK layout | same code, 1 record field offset | P | cited in a spec only |
| tpov_00ba:35f5 | 0x31200 | 88 | tpov_00c2:3605 | CHANGED-logic | spell routine for spell 43 | W | CotabVenues, CotabVenues.RemoveCurse, FightSpells.CotabVenuesFor; oracle | tpov_0113:376b | CHANGED-logic med | variant | 88 → 88 instructions (+4 / −4), 1 new branch | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:3705 | 0x31310 | 25 | tpov_00c2:371b | SAME | spell routine for spell 44 | W | PoR port (same code) | tpov_0113:3881 | SAME | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:373e | 0x31349 | 25 | tpov_00c2:3754 | SAME | spell routine for spell 45 | W | PoR port (same code) | tpov_0113:38ae | CHANGED-logic med | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:376c | 0x31377 | 104 | tpov_00c2:3782 | SAME | spell routine for spells 47, 64 | W | FightSpells.CotabFireball | tpov_0113:38e8 | CHANGED-logic | reuse | data / strings moved (20) | P | cited in a spec only |
| tpov_00ba:3865 | 0x31470 | 118 | tpov_00c2:387b | CHANGED-logic med | see `spells-effects.md` Spells | W | FightSpells.OneSideRate, FightSpells | tpov_0113:39de | CHANGED-layout | variant | 88 → 118 instructions (+30 / −0), 3 new branches, calls +1 | P | cited in a spec only |
| tpov_00ba:3991 | 0x3159C | 20 | tpov_00c2:395c | CHANGED-layout | spell routine for spell 48 | W | PoR port (same code) | tpov_0113:3b00 | CHANGED-logic med | reuse + CoK layout | same code, 1 record field offset | P | cited in a spec only |
| tpov_00ba:39bb | 0x315C6 | 69 | tpov_00c2:3986 | CHANGED-minor | see `spells-effects.md` Handlers 73–139 | W | EffectHandlers, FightSpells.CotabBoltHit | tpov_0113:3b36 | CHANGED-minor | small variant | 71 → 69 instructions (+0 / −2) | P | cited in a spec only |
| tpov_00ba:3d04 | 0x3190F | 40 | tpov_00c2:3cd9 | CHANGED-minor | spell routine for spell 51 | W | FightSpells.CotabLowRoutine 0x3CD9 (bolt :3a44); Low_routines_match_DS_72BA (cotab-spells.md section 14) — sp… | tpov_0113:3e77 | CHANGED-layout | small variant | 39 → 40 instructions (+1 / −0) | P | cited in a spec only |
| tpov_00ba:3d5e | 0x31969 | 21 | tpov_00c2:3d2e | SAME | spell routine for spell 55 | W | PoR port (same code) | tpov_0113:3ec7 | CHANGED-logic med | reuse | data / strings moved (3) | P | cited in a spec only |
| tpov_00ba:3d8c | 0x31997 | 4 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:3d9b | 0x319A6 | 32 | tpov_00c2:3f2c | SAME | spell routine for spell 57 | W | PoR port (same code) | tpov_0113:3fa2 | CHANGED-logic med | reuse | data / strings moved (4) | P | cited in a spec only |
| tpov_00ba:3ddc | 0x319E7 | 42 | tpov_00c2:3f6d | CHANGED-logic med | spell routine for spell 58 | W | FightSpells.CotabLowRoutine 0x3F6D (2d8+1 through heal tpov_00e3:23d5); Low_routines_match_DS_72BA — spell 58… | tpov_0113:3fef | CHANGED-logic med | variant | 25 → 42 instructions (+17 / −0), 1 new branch, calls +1 | P | cited in a spec only |
| tpov_00ba:3e53 | 0x31A5E | 56 | tpov_00c2:3fb7 | CHANGED-constants | spell routine for spell 59 | W | FightSpells.CotabStrength21 | tpov_0113:402f | CHANGED-logic med | small variant | same code, 1 constant | P | cited in a spec only |
| tpov_00ba:3ed8 | 0x31AE3 | 38 | tpov_00c2:403c | CHANGED-minor | spell routine for spell 60 | W | FightSpells.CotabLowRoutine 0x403C (1d6+20 then bolt, length 7); Low_routines_match_DS_72BA — spell 60: 1d6+2… | tpov_0113:40c0 | CHANGED-layout | small variant | 37 → 38 instructions (+1 / −0) | P | cited in a spec only |
| tpov_00ba:3f2c | 0x31B37 | 25 | tpov_00c2:408b | SAME | spell routine for spell 61 | W | PoR port (same code) | tpov_0113:4254 | CHANGED-logic med | reuse | [?] via SotSB the Curse partner is tpov_00c2:414a; data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:3f63 | 0x31B6E | 34 | tpov_00c2:40c2 | SAME | spell routine for spell 62 | W | PoR port (same code) | tpov_0113:4536 | CHANGED-logic med | reuse | [?] via SotSB the Curse partner is tpov_00c2:43f0; data / strings moved (5) | P | cited in a spec only |
| tpov_00ba:3fbd | 0x31BC8 | 25 | tpov_00c2:411c | SAME | spell routine for spell 63 | W | PoR port (same code) | tpov_0113:462c | CHANGED-minor | reuse | [?] via SotSB the Curse partner is tpov_00c2:44da; data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:3feb | 0x31BF6 | 32 | tpov_00c2:414a | SAME | spell routine for spell 65 | W | FightSpells | tpov_0113:4290 | CHANGED-minor | reuse | [?] via SotSB the Curse partner is tpov_00c2:4185; data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:4026 | 0x31C31 | 40 | tpov_00c2:4185 | CHANGED-logic med |  | W | FightSpells.CotabHighRoutine case 0x4185 (CotabDamage 2d8+1); High_routines_match_DS_72BA (highroutine cases)… | tpov_0113:5499 | CHANGED-logic `low` | variant | [?] via SotSB the Curse partner is tpov_00c2:5550; 31 → 40 instructions (+10 / −1), 1 new branch | P | cited in a spec only |
| tpov_00ba:4098 | 0x31CA3 | 95 | tpov_00c2:41da | CHANGED-layout |  | W | FightSpells.CotabNeutralizePoison; test | tpov_0113:42df | CHANGED-logic med | reuse + CoK layout | same code, 5 record field offsets | P | cited in a spec only |
| tpov_00ba:418e | 0x31D99 | 50 | tpov_00c2:42d0 | CHANGED-logic med | effect handler 4 | W | FightSpells.CotabPoison | tpov_0113:43e1 | CHANGED-minor | variant | 48 → 50 instructions (+6 / −4) | P | cited in a spec only |
| tpov_00ba:4214 | 0x31E1F | 65 | tpov_00c2:435a | CHANGED-logic |  | W | FightSpells.CotabSticksToSnakes | tpov_0113:447e | CHANGED-logic med | variant | 64 → 65 instructions (+3 / −2) | P | cited in a spec only |
| tpov_00ba:42a7 | 0x31EB2 | 6 | tpov_00c2:4777 | CHANGED-logic `low` |  | W | FightSpells.CotabHighRoutine case 0x4777 (via :1b24); High_routines_match_DS_72BA — spell 79 Faerie Fire | tpov_0113:47fb | CHANGED-constants med | variant | 17 → 6 instructions (+0 / −11), calls −2 | P | cited in a spec only |
| tpov_00ba:42b1 | 0x31EBC | 4 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:42b6 | 0x31EC1 | 4 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:42bb | 0x31EC6 | 4 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:42c0 | 0x31ECB | 6 | — | NEW |  |  |  | tpov_00a4:243b | CHANGED-minor `low` | SotSB variant |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:42ca | 0x31ED5 | 6 | — | NEW |  |  |  | tpov_00a4:24f7 | CHANGED-minor `low` | SotSB variant |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:42d4 | 0x31EDF | 6 | — | NEW |  |  |  | tpov_00a4:2674 | CHANGED-logic `low` | SotSB variant |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:42de | 0x31EE9 | 4 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:42e3 | 0x31EEE | 4 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:42f3 | 0x31EFE | 58 | tpov_00c2:47dc | CHANGED-logic |  | W | FightSpells.CotabCharmMonsters | tpov_0113:486a | CHANGED-logic med | variant | 57 → 58 instructions (+3 / −2) | P | cited in a spec only |
| tpov_00ba:4382 | 0x31F8D | 79 | tpov_00c2:486d | CHANGED-layout |  | W | FightSpells.CotabConfusion | tpov_0113:48f9 | CHANGED-logic med | reuse + CoK layout | same code, 1 text | P | cited in a spec only |
| tpov_00ba:4446 | 0x32051 | 56 | tpov_00c2:4931 | CHANGED-logic `low` |  | W | CombatChooser, EffectEvent, EffectTexts.CotabTeleports; oracle + test | tpov_0113:49ca | CHANGED-minor | variant | 162 → 56 instructions (+0 / −106), calls −8 | P | cited in a spec only |
| tpov_00ba:44ed | 0x320F8 | 115 | tpov_00c2:4ae2 | CHANGED-constants |  | W | FightSpells.CotabFear | tpov_0113:4a63 | CHANGED-logic med | small variant | same code, 5 record field offsets, 1 constant, 2 text | P | cited in a spec only |
| tpov_00ba:464d | 0x32258 | 194 | tpov_00c2:4c42 | CHANGED-constants |  | W | CampScreens, CombatChooser, CotabSpellMenus.FireShield; oracle + test | tpov_0113:4bc9 | CHANGED-minor | small variant | same code, 1 record field offset, 2 constants, 4 text | P | cited in a spec only |
| tpov_00ba:4801 | 0x3240C | 134 | tpov_00c2:4df6 | CHANGED-logic |  | W | FightSpells.CotabFumble | tpov_0113:4d7c | CHANGED-logic med | variant | 132 → 134 instructions (+6 / −4) | P | cited in a spec only |
| tpov_00ba:4914 | 0x3251F | 29 | tpov_00c2:4f0b | SAME |  | W | FightSpells.CotabHighRoutine case 0x4F0B; High_routines_match_DS_72BA — spell 87 Ice Storm | tpov_0113:4eb0 | SAME | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:4957 | 0x32562 | 25 | tpov_00c2:4f4e | SAME |  | W | FightSpells.CotabHighRoutine case 0x4F4E (plain resolution); High_routines_match_DS_72BA — spell 88 Minor Glo… | tpov_0113:57e8 | CHANGED-constants | reuse | [?] via SotSB the Curse partner is tpov_00c2:56cc; data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:4984 | 0x3258F | 6 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:498e | 0x32599 | 6 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:4998 | 0x325A3 | 6 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:49a3 | 0x325AE | 25 | tpov_00c2:569e | SAME | spell routine for spell 67 | W | FightSpells.CotabHighRoutine case 0x569E (plain resolution); High_routines_match_DS_72BA — spell 95 item powe… | tpov_0113:58ad | SAME | reuse | [?] via SotSB the Curse partner is tpov_00c2:56fa; data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:49d1 | 0x325DC | 25 | tpov_00c2:56cc | SAME | not in the PoR ledger | W | FightSpells.CotabHighRoutine case 0x56CC (plain resolution); High_routines_match_DS_72BA — spell 96 item power | tpov_0113:5a7c | CHANGED-logic med | reuse | [?] via SotSB the Curse partner is tpov_00c2:57f1; data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:49ff | 0x3260A | 25 | tpov_00c2:56fa | SAME |  | W | FightSpells.CotabHighRoutine case 0x56FA (plain resolution); High_routines_match_DS_72BA — spell 97 item power | tpov_0113:5cd8 | CHANGED-logic `low` | reuse | data / strings moved (2) | P | cited in a spec only |
| tpov_00ba:4a2c | 0x32637 | 6 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:4a40 | 0x3264B | 34 | tpov_00c2:57f1 | SAME |  | W | FightSpells.CotabHighRoutine case 0x57F1; High_routines_match_DS_72BA — spell 99 item power | tpov_0113:414a | CHANGED-logic med | reuse | [?] via SotSB the Curse partner is tpov_00c2:40c2; data / strings moved (5) | P | cited in a spec only |
| tpov_00ba:4ab8 | 0x326C3 | 293 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:4dc2 | 0x329CD | 113 | tpov_00c2:5bee | CHANGED-logic `low` | effect handler 84 | W | EffectHandlers.CotabSpit, EffectHandlers | tpov_00a4:28bc | CHANGED-logic `low` | variant | 114 → 113 instructions (+39 / −40), 1 new branch, calls +6 −5 | P | cited in a spec only |
| tpov_00ba:4eea | 0x32AF5 | 173 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00ba:50cf | 0x32CDA | 128 | tpov_00c2:5a5d | CHANGED-logic `low` | effect handler 88 | W | EffectHandlers.CotabLightningBreath, EffectHandlers | — |  | variant | 158 → 128 instructions (+48 / −78), 3 new branches, calls +3 −5 | P | cited in a spec only |
| tpov_00ba:5227 | 0x32E32 | 202 | tpov_00c2:5d24 | CHANGED-logic med |  | W | EffectHandlers.CotabConeBreath, EffectHandlers | — |  | variant | 173 → 202 instructions (+43 / −14), calls +3 | P | cited in a spec only |
| tpov_00ba:546e | 0x33079 | 252 | tpov_00c2:5f04 | CHANGED-logic `low` |  | W | EffectHandlers | tpov_0113:61ae | CHANGED-logic | variant | [?] via SotSB the Curse partner is tpov_00c2:5d24; 145 → 252 instructions (+121 / −14), 10 new branches, calls +7 | P | cited in a spec only |
| tpov_00ba:575d | 0x33368 | 42 | tpov_00c2:63ff | CHANGED-constants | see `camp.md` Rest → | W | oracle | tpov_0113:647f | CHANGED-logic `low` | small variant | same code, 2 record field offsets, 1 constant | P | cited in a spec only |
| tpov_00ba:5eed | 0x33AF8 | 4 | tpov_00c2:6b34 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0113:6dd7 | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_00db, GAME.OVR 0x33FAB–0x364BF: spells & effects (28 rules rows: SAME 9, CHANGED 18, NEW 1)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00db:0023 | 0x33FCE | 77 | tpov_0064:1ee8 | CHANGED-logic `low` | effect handler 99 | W | PoR port (same code) | — |  | variant | 61 → 77 instructions (+43 / −27), 5 new branches, calls +5 −4 | U |  |
| tpov_00db:01e9 | 0x34194 | 113 | tpov_00e3:010a | CHANGED-logic | see `camp.md` Rest → | W | AfterCombat.CotabEndedEffects, AfterCombat.RemoveEffect, CotabAbilities; oracle | tpov_0145:00a6 | CHANGED-logic med | variant | 114 → 113 instructions (+3 / −4) | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00db:0352 | 0x342FD | 143 | tpov_00e3:027a | CHANGED-logic | see `combat-format.md` The fight | W | EffectHandlers.CotabClasses; oracle | tpov_0145:0287 | CHANGED-logic | variant | 140 → 143 instructions (+9 / −6) | U |  |
| tpov_00db:04f3 | 0x3449E | 52 | tpov_0064:20ee | CHANGED-logic `low` | magic resistance / caster-level check (handlers 105, 106) | W | EffectHandlers.MagicResistance, EffectHandlers | tpov_0145:01e1 | CHANGED-logic | variant | 42 → 52 instructions (+21 / −11), 6 new branches, calls −1 | P | an address inside cited: tpov_00db:04fc |
| tpov_00db:057c | 0x34527 | 1026 | tpov_00e3:0414 | CHANGED-logic `low` | see `combat-format.md` The fight | W | EclPartyRules.CotabSaveTriggerEffects, EclPartyRules.CotabEffectTrigger, EclPartyRules; oracle + test | tpov_0145:0466 | CHANGED-logic med | variant | 1050 → 1026 instructions (+536 / −560), 5 new branches, calls +2 −28 | P | not ported: CoK's effect dispatcher (classes 12/16 seen); CokExploreRolls takes a trigger delegate and raises a [?] diagnostic without one |
| tpov_00db:0c95 | 0x34C40 | 97 | tpov_00e3:0d03 | SAME | effect handler 126 | W | EffectHandlers.CotabCloudCaster, CotabCloud.SearchCells; oracle | tpov_0145:0b15 | CHANGED-logic med | reuse | data / strings moved (4) | U |  |
| tpov_00db:0dc3 | 0x34D6E | 248 | tpov_00e3:0e47 | CHANGED-logic med | terrain effects (stinking cloud) after a step and at the end of round | W | EffectHandlers.CotabLevelByte, ICotabTerrainCalls, EffectHandlers.TerrainCotab; oracle + test | tpov_0145:0c52 | CHANGED-logic med | variant | 399 → 248 instructions (+17 / −168), 1 new branch, calls +3 −22 | P | an address inside cited: tpov_00db:0e0e |
| tpov_00db:0ffb | 0x34FA6 | 42 | tpov_00e3:11dd | CHANGED-logic | see `combat-format.md` The fight | W | PoR port (same code) | tpov_0145:0fcd | CHANGED-layout | variant | 41 → 42 instructions (+3 / −2) | W | CokExploreRolls.ToHit; CokExploreProgramTests (265 cases); docs/re/cok-explore.md section 2; live caller EclVm.Cok CokRules.ToHit seam (DAMAGE); effect dispatcher :057c still a seam (diagnostic) |
| tpov_00db:1062 | 0x3500D | 84 | tpov_00e3:1245 | CHANGED-logic med | see `combat-format.md` The fight | W | Fight.AttackRollCotab, Fight.CotabPartyThac0Cell, FightSpells; oracle | tpov_0145:103a | CHANGED-logic med | variant | 65 → 84 instructions (+24 / −5), 5 new branches | U |  |
| tpov_00db:113a | 0x350E5 | 82 | tpov_00e3:12f1 | CHANGED-logic med | see `combat-format.md` The fight | W | ICotabTerrainCalls, EffectCells.SaveSucceeded, EffectHandlers; oracle | tpov_0145:1137 | CHANGED-logic med | variant | 56 → 82 instructions (+28 / −2), 4 new branches | W | CokExploreRolls.Save (moon word $4CF8 + robe = area +0x1F0 + 2 robe); CokExploreProgramTests (330 cases); docs/re/cok-explore.md section 2; live caller EclVm.Cok CokRules.Save seam; :057c still a seam |
| tpov_00db:1216 | 0x351C1 | 29 | tpov_00e3:1381 | SAME | see `camp.md` Rest → | W | CotabCharacterCreation.Dice, ArenaBuilder, CotabVenues; oracle | tpov_0145:11c6 | SAME | reuse |  | P | EclPartyRules.Dice (same as Curse's); exercised by CokExploreProgramTests through ToHit/Save |
| tpov_00db:1261 | 0x3520C | 16 | tpov_00e3:13cc | SAME | see `combat-format.md` The fight | W | FightSpells.CotabMagicMissile, FightSpells.CotabDamage, FightSpells.CotabFireball | tpov_0145:1211 | SAME | reuse | data / strings moved (1) | U |  |
| tpov_00db:1285 | 0x35230 | 57 | tpov_00e3:13f0 | CHANGED-layout | see `start-menu.md` 3. Create | W | CotabCharacterCreation.AddEffect, ICotabTerrainCalls, EffectHandlers.CotabParalysingGaze; oracle | tpov_0145:1235 | CHANGED-logic med | reuse + CoK layout | same code, 6 record field offsets | U |  |
| tpov_00db:133c | 0x352E7 | 74 | tpov_00e3:14a7 | CHANGED-layout | see `combat-format.md` The fight | W | Fight.DropEffects, FightMoves.PutOutOfPlay, MonsterAi; test | tpov_0145:12e5 | CHANGED-layout | reuse + CoK layout | same code, 5 record field offsets | P | cited in a spec only |
| tpov_00db:1440 | 0x353EB | 39 | tpov_00e3:15ab | CHANGED-constants | see `combat-format.md` The fight | W | EffectHandlers.RemoveEffectsHp0, Fight.CotabDroppedEffects, Fight.CotabDropSideEffect; oracle + test | tpov_0145:13e9 | CHANGED-constants | small variant | same code, 1 array base not in the data map, 2 record field offsets, 1 constant | U |  |
| tpov_00db:14a2 | 0x3544D | 6 | tpov_0064:215d | CHANGED-logic `low` | effect handler 106 | W | PoR port (same code) | tpov_0145:144b | SAME | variant | [?] via SotSB the Curse partner is tpov_0064:21a4; 8 → 6 instructions (+2 / −4), calls −1 | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00db:14b7 | 0x35462 | 41 | tpov_00e3:164d | SAME | see `combat-format.md` The fight | W | CotabVenues.RemoveCurse | tpov_0145:1457 | CHANGED-logic med | reuse | data / strings moved (1) | U |  |
| tpov_00db:151a | 0x354C5 | 17 | tpov_00e3:16b0 | SAME | see `combat-format.md` The fight | W | PoR port (same code) | tpov_0145:149a | SAME | reuse |  | U |  |
| tpov_00db:1543 | 0x354EE | 29 | tpov_00e3:16d9 | SAME | see `combat-format.md` The fight | W | PoR port (same code) | tpov_0145:14c3 | CHANGED-minor | reuse |  | U |  |
| tpov_00db:1592 | 0x3553D | 28 | tpov_00e3:1728 | SAME |  | W | FightSpells.CotabEnlarge, FightSpells.CotabStrength, FightSpells.CotabRaises | tpov_0145:1514 | SAME | reuse |  | U |  |
| tpov_00db:15db | 0x35586 | 25 | tpov_00e3:1771 | SAME |  | W | CotabAbilities.Recalculate Better() (cites :1771) — Strength: keep the better value/percentage | tpov_0145:155d | CHANGED-minor | reuse |  | U |  |
| tpov_00db:1628 | 0x355D3 | 105 | tpov_00e3:17be | CHANGED-constants |  | W | CotabAbilities Constitution HP Add() (cites :17be) — Constitution HP bonus per class level | tpov_0145:15ac | CHANGED-logic med | small variant | same code, 3 record field offsets, 1 constant | U |  |
| tpov_00db:1743 | 0x356EE | 546 | tpov_00e3:18d9 | CHANGED-logic |  | W | CotabVmHooks, CotabAbilities.Recalculate, CotabAbilities; oracle + test | tpov_0145:16c0 | CHANGED-logic | variant | 585 → 546 instructions (+6 / −45), 1 new branch, calls −2 | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00db:1db7 | 0x35D62 | 317 | tpov_00e3:1fba | CHANGED-logic | see `combat-format.md` The fight | W | ICotabItemCalls, EffectHandlers.CotabFireShield, EffectHandlers; oracle | tpov_0145:1d84 | CHANGED-minor | variant | 306 → 317 instructions (+20 / −9), 2 new branches, calls +1 | P | cited in a spec only |
| tpov_00db:21ea | 0x36195 | 63 | tpov_00e3:23d5 | CHANGED-logic med | see `camp.md` Heal | W | CharacterView.PaladinHeal, CotabVenues, EffectHandlers.CotabRestoreHitPoints; oracle + test | tpov_0145:21bf | CHANGED-layout | variant | 71 → 63 instructions (+4 / −12), calls −1 | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00db:22b7 | 0x36262 | 64 | tpov_00e3:24c7 | CHANGED-logic `low` | see `combat-format.md` The fight | W | PoR port (same code) | — |  | variant | 75 → 64 instructions (+19 / −30), 1 new branch, calls +1 −2 | U |  |
| tpov_00db:2375 | 0x36320 | 155 | — | NEW |  |  |  | — |  | new port |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00db:2510 | 0x364BB | 4 | tpov_00e3:2590 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0145:228c | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_00e6, GAME.OVR 0x365A6–0x39D59: start-up & core, combat (23 rules rows: SAME 6, CHANGED 17, NEW 0)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00e6:0023 | 0x365C9 | 189 | tpov_00ed:0023 | CHANGED-logic | stat recalculation: weapon (THAC0, Dex missile adjustment) | W | CotabPorImport.RecalcStats (EclVm.CotabStatRecalc, cites 4cb5:0023); CotabPartyOpcodeTests — stat recalculati… | tpov_0151:0000 | CHANGED-logic | variant | 179 → 189 instructions (+10 / −0), 3 new branches | P | CokRecalc.Weapon (via Stat); CokRecalcTests (oracle cok_recalc_oracle.py, 900 cases); needs the CoK host: CokFight.Kit sets FightKit.Recalculate / FightKit.CokRecalc, but no non-test code builds a CoK kit yet (CokFightFixture only) |
| tpov_00e6:0240 | 0x367E6 | 44 | tpov_00ed:021e | CHANGED-constants | stat recalculation: armour movement | W | CotabPorImport.RecalcStats (cites :021e armour movement) — stat recalculation: armour movement | tpov_0151:01ee | CHANGED-minor | small variant | same code, 1 array base not in the data map, 7 record field offsets | P | CokRecalc.ArmourMove (via Stat); CokRecalcTests (oracle cok_recalc_oracle.py, 900 cases); needs the CoK host: CokFight.Kit sets FightKit.Recalculate / FightKit.CokRecalc, but no non-test code builds a CoK kit yet (CokFightFixture only) |
| tpov_00e6:02c8 | 0x3686E | 104 | tpov_00ed:02a6 | CHANGED-constants | stat recalculation: AC from readied items | W | CotabPorImport.RecalcStats (cites :02a6 AC) — stat recalculation: AC from readied items | tpov_0151:0278 | CHANGED-layout | small variant | same code, 2 array base not in the data maps, 2 record field offsets | P | CokRecalc.Armour (via Stat); CokRecalcTests (oracle cok_recalc_oracle.py, 900 cases); needs the CoK host: CokFight.Kit sets FightKit.Recalculate / FightKit.CokRecalc, but no non-test code builds a CoK kit yet (CokFightFixture only) |
| tpov_00e6:0cdb | 0x37281 | 28 | tpov_00ed:0bdb | SAME | creature is helpless (status / effects) | W | Fight.RollAttacksCotab, FightMenu.MoveCotab, FightMoves.FreeAttacksCotab; oracle | tpov_0151:0e75 | CHANGED-constants | reuse | data / strings moved (1) | U |  |
| tpov_00e6:1276 | 0x3781C | 54 | tpov_00ed:117b | SAME | AC from Dexterity | W | PoR port (same code) | tpov_0151:10fa | SAME | reuse |  | U |  |
| tpov_00e6:12f8 | 0x3789E | 54 | tpov_00ed:11fd | SAME | Dexterity adjustment (initiative, missile) | W | CotabPorImport.DexMissile, CotabPorImport.RecalcStats | tpov_0151:117c | SAME | reuse |  | U |  |
| tpov_00e6:137a | 0x37920 | 62 | tpov_00ed:127f | SAME | strength code for the carrying allowance | W | PoR port (same code) | tpov_0151:11fe | SAME | reuse |  | U |  |
| tpov_00e6:1412 | 0x379B8 | 67 | tpov_00ed:1317 | CHANGED-layout | Strength to-hit bonus | W | PoR port (same code) | tpov_0151:1296 | CHANGED-layout | reuse + CoK layout | same code, 1 record field offset | U |  |
| tpov_00e6:14b5 | 0x37A5B | 54 | tpov_00ed:13ba | CHANGED-layout | Strength damage bonus | W | PoR port (same code) | tpov_0151:1339 | CHANGED-layout | reuse + CoK layout | same code, 1 record field offset | U |  |
| tpov_00e6:153b | 0x37AE1 | 89 | tpov_00ed:1440 | SAME | carrying allowance by strength code | W | PoR port (same code) | tpov_0151:13bf | CHANGED-logic | reuse |  | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00e6:161b | 0x37BC1 | 24 | tpov_00ed:1520 | CHANGED-constants | remove a memorised spell | W | EffectHandlers.CotabFeebleminded, EffectHandlers, Fight.HitCotab; oracle + test | tpov_0151:149f | CHANGED-constants | small variant | same code, 2 constants | U |  |
| tpov_00e6:1697 | 0x37C3D | 87 | tpov_00ed:159c | CHANGED-layout | unlink and free an item | W | EclOpcodes, EclVm, CampSpells.FinishScribe; oracle | tpov_0151:151b | CHANGED-logic med | reuse + CoK layout | same code, 4 record field offsets | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00e6:178b | 0x37D31 | 53 | tpov_00ed:1690 | CHANGED-layout | append an item copy to a character | W | PoR port (same code) | tpov_0151:164e | CHANGED-logic med | reuse + CoK layout | same code, 4 record field offsets | U |  |
| tpov_00e6:2447 | 0x389ED | 37 | tpov_00ed:2345 | CHANGED-layout | find a creature's effect record by id | W | EclOpcodes, FightItemScreens.HealShownCotab, FightSpells.CotabMiscasts; oracle | tpov_0151:28c8 | CHANGED-logic med | reuse + CoK layout | same code, 2 record field offsets | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_00e6:24d7 | 0x38A7D | 80 | tpov_00ed:23d5 | CHANGED-layout | what a hit does (HP, status) | W | Fight.HitCotab | tpov_0151:2953 | CHANGED-layout | reuse + CoK layout | same code, 14 record field offsets | U |  |
| tpov_00e6:2666 | 0x38C0C | 13 | tpov_00ed:2564 | CHANGED-layout | opposite side test (attack-ally check) | W | EffectHandlers.CotabConeBreath; oracle | tpov_0151:2af8 | CHANGED-layout | reuse + CoK layout | same code, 1 record field offset | U |  |
| tpov_00e6:2888 | 0x38E2E | 81 | tpov_00ed:2708 | SAME | distance between two creatures | W | EffectHandlers.CotabSpit, EffectHandlers.CotabRays, EffectHandlers.CotabArenaNil; oracle | tpov_0151:2d10 | CHANGED-logic med | reuse | data / strings moved (11) | U |  |
| tpov_00e6:2964 | 0x38F0A | 20 | tpov_00ed:27e4 | CHANGED-layout | end a creature's actions | W | EffectHandlers, EffectHandlers.CotabSnakes; oracle + test | tpov_0151:2dec | CHANGED-layout | reuse + CoK layout | same code, 4 record field offsets | U |  |
| tpov_00e6:29fe | 0x38FA4 | 179 | tpov_00ed:286f | CHANGED-logic | spell table entry (DS:31FA + 16·id) | W | FightSpells.CotabCasterLevel, FightSpells, CotabProgram.SpellTableBase; oracle + test | tpov_0151:2e86 | CHANGED-logic med | variant | 149 → 179 instructions (+31 / −1), 7 new branches | P | an address inside cited: tpov_00e6:2b75, tpov_00e6:2b90 |
| tpov_00e6:3043 | 0x395E9 | 23 | tpov_00ed:2fe4 | CHANGED-constants | has a ranged weapon | W | FightRules.HasRangedWeapon (layout only); cotab_attack_oracle.py — has a ranged weapon readied | tpov_0151:3466 | CHANGED-layout | small variant | same code, 1 array base not in the data map, 3 record field offsets | U |  |
| tpov_00e6:30bd | 0x39663 | 31 | tpov_00ed:3027 | CHANGED-logic | has a throwable weapon | W | FightRules.HasThrowableWeapon / DropSpentWeapon (layout only); cotab_attack_oracle.py — has a throwable weapo… | tpov_0151:34a9 | CHANGED-layout | variant | 27 → 31 instructions (+4 / −0), 1 new branch | U |  |
| tpov_00e6:31e9 | 0x3978F | 58 | tpov_00ed:335f | CHANGED-layout | see `combat-format.md` Program units of the fight | W | CombatChooser, MonsterAi.BandageCotab, AiMessage; oracle + test | tpov_0151:35cb | CHANGED-logic | reuse + CoK layout | same code, 7 record field offsets, 1 text | U |  |
| tpov_00e6:34e9 | 0x39A8F | 226 | tpov_008d:29bc | CHANGED-logic `low` |  | W | CombatMap.DirectionTowardCotab, Fight.CotabDirection, MonsterAi; oracle | tpov_0151:38c8 | CHANGED-logic `low` | variant | 226 → 226 instructions (+8 / −8), 8 new branches | U |  |

#### Unit tpov_00f7, GAME.OVR 0x39F10–0x3AE38: shops, items & treasure (10 rules rows: SAME 1, CHANGED 9, NEW 0)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00f7:000f | 0x39F1F | 389 | tpov_00fe:000f | CHANGED-logic med | level stats (hit dice, saves, slots) | W | CotabPorImport.RecalcSpellSlots, CotabFight, CotabProgram.LevelTables | tpov_0164:0000 | CHANGED-logic `low` | variant | 347 → 389 instructions (+99 / −57), 9 new branches, calls −1 | P | CokRecalc.Slots (via Class); CokRecalcTests (oracle cok_recalc_oracle.py, 900 cases); needs the CoK host: CokFight.Kit sets FightKit.Recalculate / FightKit.CokRecalc, but no non-test code builds a CoK kit yet (CokFightFixture only) |
| tpov_00f7:0433 | 0x3A343 | 261 | tpov_00fe:03c6 | CHANGED-logic | class-derived recalculation: THAC0 base, highest level, attacks, slots, saves, thief skil… | W | CotabClassChange.Change, CotabPorImport.StrengthCode, CotabPorImport.RecalcClassStats; oracle + test | tpov_0164:0366 | CHANGED-logic med | variant | 247 → 261 instructions (+14 / −0), 4 new branches | P | CokRecalc.Class; CokRecalcTests (oracle cok_recalc_oracle.py, 900 cases); needs the CoK host: CokFight.Kit sets FightKit.Recalculate / FightKit.CokRecalc, but no non-test code builds a CoK kit yet (CokFightFixture only); ADDNPC's EclVm.CokStatRecalc / CokClassRecalc set by CokRecalc.Attach, which no host calls yet |
| tpov_00f7:0722 | 0x3A632 | 125 | tpov_00fe:0686 | CHANGED-logic med | see `start-menu.md` 3. Create | W | CotabCharacterCreation.Roll, CotabModify.Keep, CotabPorImport.RecalcClericBonus; oracle | tpov_0164:062c | CHANGED-logic med | variant | 123 → 125 instructions (+23 / −21), 2 new branches, calls −1 | P | CokRecalc.ClericWisdom (via Class); CokRecalcTests (oracle cok_recalc_oracle.py, 900 cases); needs the CoK host: CokFight.Kit sets FightKit.Recalculate / FightKit.CokRecalc, but no non-test code builds a CoK kit yet (CokFightFixture only); character creation's caller not ported for CoK |
| tpov_00f7:08a6 | 0x3A7B6 | 292 | tpov_00fe:07fb | CHANGED-logic | see `start-menu.md` 3. Create | W | CotabCharacterCreation.PickClass, CotabPorImport.RecalcSaves | tpov_0164:07f9 | CHANGED-logic | variant | 289 → 292 instructions (+3 / −0), 1 new branch | P | CokRecalc.SavesOf (via Class); CokRecalcTests (oracle cok_recalc_oracle.py, 900 cases); needs the CoK host: CokFight.Kit sets FightKit.Recalculate / FightKit.CokRecalc, but no non-test code builds a CoK kit yet (CokFightFixture only) |
| tpov_00f7:0b9f | 0x3AAAF | 224 | tpov_00fe:0aea | CHANGED-constants | see `start-menu.md` 3. Create | W | CotabCharacterCreation.PickClass, CotabPorImport.RecalcThiefSkills, CotabVmHooks.ThiefSkillsAsProgram; oracle… | tpov_0164:0ac6 | CHANGED-logic med | small variant | same code, 3 array base not in the data maps, 12 record field offsets | P | CokRaceThiefSkills.Recalc; CokExploreProgramTests.Thief_skills_match_the_program (cok_race_oracle.py, 600 cases); docs/re/cok-explore.md section 3; no live caller (CoK character recalculation not wired) |
| tpov_00f7:0df3 | 0x3AD03 | 33 | tpov_00fe:12aa | CHANGED-constants |  | W | CotabStartMenu.HumanChangeOffered, FightSpells.CanReadScrollCotab; oracle + test | tpov_0164:0c4d | CHANGED-minor | small variant | same code, 3 record field offsets, 1 constant | U |  |
| tpov_00f7:0e4f | 0x3AD5F | 33 | tpov_00fe:1306 | CHANGED-constants |  | W | CotabClassChange.CurrentClass, FightSpells.FirstClassCotab | tpov_0164:0ca3 | CHANGED-minor | small variant | same code, 3 record field offsets, 1 constant | U |  |
| tpov_00f7:0eab | 0x3ADBB | 29 | tpov_00fe:1362 | CHANGED-constants |  | W | CotabClassChange.CurrentLevel, CotabPorImport.EarlierClassActive, EclMemory.CotabSecondClassActive | tpov_0164:0cf9 | CHANGED-constants | small variant | same code, 3 record field offsets, 1 constant | P | CokRecalc.SecondClassActive (inline); CokRecalcTests (oracle cok_recalc_oracle.py, 900 cases); needs the CoK host: CokFight.Kit sets FightKit.Recalculate / FightKit.CokRecalc, but no non-test code builds a CoK kit yet (CokFightFixture only) |
| tpov_00f7:0efb | 0x3AE0B | 17 | tpov_00fe:13d1 | CHANGED-layout | reads the level at class change (`cotab-character-format.md`) | W | CotabPorImport.EarlierClassActive, DoorMember, EclMemory.CotabSecondClassActive; oracle + test | tpov_0164:0d6b | CHANGED-logic med | reuse + CoK layout | same code, 1 record field offset | P | CokRaceThiefSkills.PairFlag; covered through the thief oracle's Python model only (trapped) [?] |
| tpov_00f7:0f24 | 0x3AE34 | 4 | tpov_00fe:13fa | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0164:1351 | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_0111, GAME.OVR 0x3E759–0x3F305: combat (6 rules rows: SAME 5, CHANGED 1, NEW 0)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0111:0005 | 0x3E75E | 17 | tpov_011c:0005 | SAME | see `spells-effects.md` Handlers 73–139 | W | PoR port (same code) | tpov_0186:0000 | SAME | reuse |  | U |  |
| tpov_0111:0033 | 0x3E78C | 158 | tpov_011c:0033 | CHANGED-minor | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | SortTargets (same sort, list base moved DS:6EAE); targets oracle 300 cases (cotab-fight.md "Targets") — sort… | tpov_0186:002e | CHANGED-logic med | small variant | 158 → 158 instructions (+2 / −2) | U |  |
| tpov_0111:03f1 | 0x3EB4A | 141 | tpov_011c:03f1 | SAME | see `combat-menu.md` Aim | W | EffectHandlers.CotabRays, FightSpells, FightSpells.SightWalk; oracle | tpov_0186:03e3 | CHANGED-logic | reuse | data / strings moved (3) | U |  |
| tpov_0111:054a | 0x3ECA3 | 410 | tpov_011c:054a | SAME | see `combat-menu.md` Cast , from the menu with no spell) | W | FightMoves.FreeAttacksCotab; oracle | tpov_0186:0543 | CHANGED-constants | reuse | data / strings moved (2) | U |  |
| tpov_0111:08d8 | 0x3F031 | 297 | tpov_011c:08d8 | SAME | see `combat-menu.md` Candidates | W | CombatMap.SecondListed, EffectHandlers, EffectHandlers.CotabBerserk; oracle + test | tpov_0186:08d1 | CHANGED-logic | reuse | data / strings moved (13) | P | cited in a spec only |
| tpov_0111:0ba8 | 0x3F301 | 4 | tpov_011c:0ba8 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0186:0b9e | CHANGED-minor `low` | reuse |  | U |  |

#### Unit tpov_0116, GAME.OVR 0x3F310–0x4066D: combat (18 rules rows: SAME 9, CHANGED 7, NEW 2)

| CoK | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | CoK St | CoK evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0116:0077 | 0x3F387 | 51 | tpov_0121:0077 | SAME | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | PoR port (same code) | tpov_018b:0068 | SAME | reuse | data / strings moved (7) | U |  |
| tpov_0116:00f2 | 0x3F402 | 4 | — | NEW |  |  |  | tpov_018b:00e3 | CHANGED-minor `low` | SotSB variant |  | U |  |
| tpov_0116:00f7 | 0x3F407 | 4 | — | NEW |  |  |  | tpov_018b:00ea | CHANGED-minor `low` | SotSB variant |  | U |  |
| tpov_0116:00fc | 0x3F40C | 192 | tpov_0121:016e | CHANGED-layout | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | CombatArt (display, Curse record offsets and text moved) — combat icon art for a creature | tpov_018b:00f1 | CHANGED-logic | reuse + CoK layout | same code, 2 record field offsets, 1 text | U |  |
| tpov_0116:0375 | 0x3F685 | 122 | tpov_0121:03e7 | SAME | see `combat-menu.md` Menu | W | FightMoves.MoveOneCotab; oracle + test | tpov_018b:0368 | CHANGED-minor | reuse | data / strings moved (13) | U |  |
| tpov_0116:0493 | 0x3F7A3 | 42 | tpov_0121:0505 | SAME | see `combat-menu.md` Aim | W | FightSpells.SlotAt, FightSpells.CotabCone, FightSpells.CotabDispelClouds; oracle | tpov_018b:0483 | CHANGED-minor | reuse | data / strings moved (2) | U |  |
| tpov_0116:0500 | 0x3F810 | 200 | tpov_0121:0572 | SAME | see `spells-effects.md` Spells | W | FightSpells.CotabDimensionDoor; oracle | tpov_018b:04f2 | CHANGED-logic | reuse | data / strings moved (11) | U |  |
| tpov_0116:096b | 0x3FC7B | 145 | tpov_0121:09dd | CHANGED-logic | see `combat-menu.md` Menu | W | CombatChooser, FightMoves, FightSpells.CotabFireball | tpov_018b:0959 | CHANGED-logic | variant | 142 → 145 instructions (+3 / −0), 1 new branch | U |  |
| tpov_0116:0ad8 | 0x3FDE8 | 99 | tpov_0121:0b3f | CHANGED-layout | see `combat-format.md` Attacks | W | CombatChooser.CotabStepFaced, CombatChooser, Fight.MakeAttackCotab; oracle + test | tpov_018b:0ab9 | CHANGED-logic | reuse + CoK layout | same code, 3 record field offsets, 3 text | U |  |
| tpov_0116:0bcb | 0x3FEDB | 17 | tpov_0121:0c32 | SAME | see `combat-menu.md` Callers | W | EffectHandlers; oracle | tpov_018b:0bb0 | SAME | reuse | data / strings moved (1) | U |  |
| tpov_0116:0bf3 | 0x3FF03 | 17 | tpov_0121:0c5a | SAME | see `combat-menu.md` Callers | W | PoR port (same code) | tpov_018b:0bd8 | SAME | reuse | data / strings moved (1) | U |  |
| tpov_0116:0c1b | 0x3FF2B | 17 | tpov_0121:0c82 | SAME | see `spells-effects.md` Triggers | W | PoR port (same code) | tpov_018b:0c00 | SAME | reuse | data / strings moved (1) | U |  |
| tpov_0116:0c43 | 0x3FF53 | 32 | tpov_0121:0caa | SAME | see `combat-menu.md` Menu | W | EffectHandlers.CotabGrab; oracle + test | tpov_018b:0c28 | CHANGED-minor | reuse | data / strings moved (3) | U |  |
| tpov_0116:0c9d | 0x3FFAD | 146 | tpov_0121:0d04 | CHANGED-constants | see `combat-menu.md` Move | W | CombatMap.ProbeCotab, CombatMap.PlaceCotab, FightMenu.MoveCotab; oracle + test | tpov_018b:0c80 | CHANGED-constants | small variant | same code, 1 constant | U |  |
| tpov_0116:0e08 | 0x40118 | 295 | tpov_0121:0e6f | CHANGED-minor | see `combat-format.md` Attacks | W | CombatChooser, CombatChooser.MessageUnit, CombatView.HitMarkerAlt; oracle + test | tpov_018b:0deb | CHANGED-logic | small variant | 295 → 295 instructions (+1 / −1) | P | cited in a spec only |
| tpov_0116:10f3 | 0x40403 | 197 | tpov_0121:115a | CHANGED-layout | see `combat-menu.md` Move | W | CombatMap.PlaceCotab, FightMenu, FightSpells.CotabDimensionDoor; oracle | tpov_018b:10fa | CHANGED-logic | reuse + CoK layout | same code, 2 record field offsets | U |  |
| tpov_0116:12ef | 0x405FF | 40 | tpov_0121:1356 | CHANGED-layout | see `combat-format.md` The fight | W | CombatChooser; oracle | tpov_018b:1307 | CHANGED-minor | reuse + CoK layout | same code, 1 text | P | cited in C# / tests, not hand-checked (cok_hand) |
| tpov_0116:1359 | 0x40669 | 4 | tpov_0121:13c0 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_018b:1373 | CHANGED-minor `low` | reuse |  | U |  |
<!-- /gen:units -->
