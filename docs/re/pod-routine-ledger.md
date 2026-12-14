# Pools of Darkness routine ledger (DOS v1.10, against Curse v1.3 and SotSB v1.3)

Every routine of Pools of Darkness's v1.10 program (`GAME.EXE` and the 35 `GAME.OVR` units) paired with its
counterpart in Curse's v1.3 program, whose ledger (`cotab-routine-ledger.md`) carries each routine's C# port and
Curse status, and with its counterpart in SotSB's v1.3 program (address only: SotSB has no ledger). Built in
session 175 (PLAN G3) from the `pod110`, `cotab13` and `sotsb13` exports; no game code was run. The program is the
WizardWorks v1.10 described in `~/snap/ghidra/common/pod110/README.md`.

Addresses: PoD routines as `tpov_NNNN:off` (overlay unit and offset) with the GAME.OVR file offset beside it, or
`root:off` for GAME.EXE (offset in the EXEPACK-expanded image; DS = paragraph 0x9E7). Curse and SotSB partners as
`tpov_NNNN:off` / `root:off` of their own programs (`cotab13/bin/cotabaddr`, `sotsb13/bin/sotsbaddr` convert).
Five unit names occur in both PoD and Curse (`tpov_004c`, `tpov_00a1`, `tpov_012a`, `tpov_0130`, root) and three in
both PoD and SotSB (`tpov_0079`, `tpov_00a1`, `tpov_017e`): they are different units; the column says whose.

## Grades, confidence, verdicts

Grades (SAME exact / moved, CHANGED layout / constants / calls / minor / logic, NEW, GONE) and confidence (high,
`med`, `low`) mean what they mean in `cotab-routine-ledger.md` "Grades", with Curse in the place of PoR and PoD in the
place of Curse. The Grade column is against Curse; the SotSB grade column is the same grading against SotSB.

Verdicts say where a PoD routine's port starts:

<!-- gen:port -->
| Verdict | PoD routines | Meaning |
|---|---|---|
| reuse | 115 | SAME as Curse: Curse's port carries over (data moved only); a PoD path to switch on |
| reuse + PoD layout | 40 | same code as Curse; only record field / local offsets or text differ |
| small variant | 127 | Curse's routine with a small edit: constants, a changed call, or at most 4 instructions in / out and no new branch |
| variant | 438 | Curse's routine, edited (new branches or more than 4 instructions in / out): a PoD variant of Curse's port |
| SotSB variant | 86 | no Curse partner, a SotSB partner: SotSB's port (v3.0.0) is the starting point |
| new port | 178 | neither Curse nor SotSB has it: a new port |
| not ported (N) | 32 | Curse partner is N (platform work, developer pages, unit init chains) |
| library | 171 | Turbo Pascal run-time, overlay manager, Crt / DOS units |
| inner entry | 5 | a Ghidra function another routine jumps or falls into, no frame prologue: ported with its owner |
| **total** | **1192** |  |
<!-- /gen:port -->

**Estimate (s175; counts as of s177).** Of PoD's 1192 routines (1207 in s175, before 15 Ghidra pieces of
`tpov_006e` were dropped, see "Method"), 171 are library and 32 not ported by design (N); 5 are inner entries.
Of the rest:

- **283 carry over from Curse with little work:** 115 as is, 40 with the PoD record layout and text, 128 small
  variants (the reading of the Curse ledger's minor grade applies: often one extra parameter pushed).
- **436 are Curse variants** (CHANGED-logic). PoD is further from Curse than Curse was from PoR (Curse: 253 real
  variants of 934 game routines), so this is the bulk of the port; most still sit in the units Curse's did.
- **86 start from SotSB's port** (no Curse partner, a SotSB partner): mostly spells and menus.
- **179 are new ports** (neither Curse nor SotSB has them); the table in "New in PoD" lists them by unit.

The 32 Curse unit heads are all GONE: PoD's units start with ordinary routines (as PoR's), so it has no overlay
preload chain.

## PoD status

The **PoD St** column says how far the engine follows each PoD routine, as the Curse ledger's Curse St column
does: **W** ported whole for PoD (the C# or a test cites the routine as PoD's), **P** partly (an address inside it,
or only a spec, cites it), **U** not ported, **N** not ported by design (its Curse partner is N, or has the Curse
verdict *not ported (N)*: unit init chains, developer pages, platform work such as disk prompts), `—` for library
routines and for Ghidra rows that are string data or run-time library pieces. Inner entries count as game routines
(U until their owner is ported). The verdict column says how much of Curse's (W) or SotSB's port carried over;
the Curse St and Curse port columns show what C# exists for the partner. PoD is **Playable** when no game routine
is P or U.

`tools/scripts/ledger/pod_ledger.py` fills the column by an automatic pass over `src/`, `tests/` and `docs/re/`
(a PoD address counts when its unit exists only in PoD, or the line names PoD). It is a citation pass, not a
reading. Readings override it through `POD_STATUS_HAND` in `pod_ledger.py`; each entry carries its reason in the
PoD evidence column:

- **s175:** every C# citation then in the tree read: the PoD FIX `tpov_006b:26f2` and four of its helpers
  (`CampFix.Pools`), the pending-bit spell removal `tpov_00ec:186d` (`FightSpells`).
- **s177 review**, from the s176 lanes' readings (`docs/plan/s176-lane-notes.md`, lanes G, H, H3, M2, M3, U1, U2):
  - **N, platform or by design:** the mouse unit (root segment 06DD, INT 33h) and joystick unit (segment 0716,
    port 0x201), `tpov_0108`'s 14 mouse-click helpers, `tpov_0075:5700` (joystick calibration), the retrace waits
    `root:1c30` / `:1c3f` (rule (b)), 25 empty unit inits (push bp / mov bp,sp / pop bp / retf, each read), the copy
    protection `tpov_0049:00f4` (left out as Curse's PROTECT; `pod-explore.md`), the game-file check `root:5f66`, the
    device retry loop `root:6a47`, the save-disk prompt `tpov_006e:0450`, `tpov_0075:0015` and `tpov_013e:0022`
    (Curse partners N).
  - **W by the s149 rule** (runs only in EGA or Tandy mode; the engine draws VGA): the mask builder `root:1c4e`, the
    byte mirrors `:2586` / `:260b`, the EGA / Tandy branches `:3da0` `:3e2f` `:3ecc` `:4047` `:40dc` `:417e` with
    their inner loops `:42f6` / `:4355`, the Tandy glyph write `:5887`.
  - **W, found under another citation:** the still loader `root:1f82`, the DAC write `root:47bd`
    (`VgaPalette.Load`), BACK1's load `tpov_012a:0f5f`, PROGRAM 1's save-and-quit `tpov_0043:0000` (`PodGameFlow`),
    Curse's Str helpers `tpov_00ec:146b` / `:14a5` (same code); s175's four P rows ported whole since
    (`tpov_006b:0221`, `:03be`, `tpov_00b2:07c4`, `tpov_00bb:3336`).
  - **P by hand** (cited on PoD lines, partly ported; `tpov_00aa:0c9d` and `:1067` ported whole as loops s181, W):
    `tpov_0052:071e`, `:00d2`,
    `tpov_00b5:0b93`, `tpov_0046:000e`, and Load3DMap `tpov_012a:1150` (the global byte +0xC5 not written `[?]`).
  - **`—`:** string data before a routine (`tpov_006b:0371`, `:0b11`, `tpov_00aa:1050`), run-time library inner
    entries (`root:9024`, `:927a`, `:9473`, `:977f`).

The P rows left are partial ports or spec citations only; the U rows left are listed in PLAN's backlog step 3.
A W still needs the oracles and DOSBox-X checks a Curse W had. Notes on single routines go into `POD_NOTES`.

## Totals by program area

Areas: each PoD routine takes its Curse partner's area (from the PoR ledger's unit heading, as in the Curse ledger),
merged into the port areas below; a routine with no Curse partner takes its unit's majority area. "of them SotSB"
counts the NEW routines (no Curse partner) that have a SotSB partner. W / P / U / N is the PoD status.

<!-- gen:totals -->
| Area | PoD routines | SAME | CHANGED-layout | CHANGED-minor | CHANGED-logic | NEW | of them SotSB | GONE | W | P | U | N |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| VM & explore | 96 | 12 | 2 | 17 | 47 | 18 | 3 | 33 | 94 | 0 | 0 | 2 |
| combat | 147 | 21 | 8 | 21 | 72 | 25 | 5 | 17 | 141 | 0 | 0 | 6 |
| spells & effects | 297 | 28 | 5 | 41 | 154 | 69 | 31 | 50 | 295 | 0 | 0 | 2 |
| camp | 51 | 6 | 8 | 7 | 22 | 8 | 5 | 10 | 47 | 0 | 0 | 2 |
| shops, items & treasure | 84 | 7 | 1 | 7 | 53 | 16 | 7 | 16 | 78 | 0 | 0 | 4 |
| menus, party & creation | 120 | 21 | 1 | 9 | 32 | 57 | 19 | 6 | 82 | 0 | 0 | 38 |
| files & saves | 50 | 9 | 3 | 7 | 17 | 14 | 7 | 9 | 34 | 0 | 0 | 16 |
| end game | 4 | 1 | 0 | 0 | 0 | 3 | 0 | 10 | 4 | 0 | 0 | 0 |
| sound & graphics | 92 | 11 | 6 | 10 | 28 | 37 | 4 | 23 | 83 | 0 | 0 | 9 |
| start-up & core | 70 | 10 | 7 | 11 | 25 | 17 | 5 | 8 | 67 | 0 | 0 | 2 |
| library | 171 | 154 | 6 | 6 | 0 | 5 | 3 | 4 | 0 | 0 | 0 | 0 |
| overlay unit heads | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 32 | 0 | 0 | 0 | 0 |
| unplaced | 10 | 5 | 1 | 1 | 3 | 0 | 0 | 5 | 4 | 0 | 0 | 2 |
| **total** | **1192** | **285** | **48** | **137** | **453** | **269** | **89** | **223** | **929** | **0** | **0** | **83** |
<!-- /gen:totals -->

## Confidence

<!-- gen:confidence -->
| Against | Grade | high | medium | low |
|---|---|---|---|---|
| Curse | SAME | 218 | 16 | 51 |
| Curse | CHANGED | 286 | 215 | 137 |
| SotSB | SAME | 160 | 10 | 5 |
| SotSB | CHANGED | 316 | 298 | 149 |

| Paired by (Curse run) | Pairs |
|---|---|
| unit order | 367 |
| callee of matched pair | 157 |
| same skeleton | 152 |
| exact body | 146 |
| caller of matched pair | 54 |
| global similarity | 45 |
| leftover similarity | 2 |

PoD routines: 1192 (Ghidra 1120, prologue sweep 42, call targets 23, byte search 7 in the Curse run). With a Curse partner 923, with a SotSB partner 938: both 849, Curse only 74, SotSB only 89, neither 180. Data map: 121 DS offsets voted (Curse run), 88 (SotSB run).

Cross-check (both partners): PoD → SotSB → Curse (a SotSB-against-Curse run) lands on the PoD → Curse partner for 824 rows; for 20 it lands elsewhere (marked `[?]` in the note; Curse-pair confidence of those: high 5, low 11, medium 4), and for 5 the SotSB partner has no Curse partner.
<!-- /gen:confidence -->

## New in PoD

Areas PoD adds, located from string constants and calls (s175; each routine is a *new port* or *SotSB variant* row
below unless said). None is read yet; the roles are from the strings and callers only.

- **Journal.** `tpov_0040:23fd` (the ECL unit): the "recorded as journal entry" message, so a script text that goes
  to the journal. The copy protection asks for a journal word: `tpov_0049:00f4` (SotSB variant of SotSB's
  `tpov_0069:0112`), N as Curse's copy protection.
- **The vault.** `tpov_0046:000e` (its own unit: the View / Take / Pool / Money / Items menu and `tmpvault.dat`),
  `tpov_006e:30b1` (the vault file beside the saved game, `tmpVault.dat`), `tpov_00aa:1067` (the items menu with a
  Deposit choice, the Curse items menu's variant; the row `:1050` before it is string data, s177).
- **SotSB character import.** In the save / load unit `tpov_006e`: the disk prompt `:0450` with the file name
  `SECRET` (N) and the "can't locate SSB directory" / "POD directory" messages; `:033c` lists `*.who` and `*.pc` (a
  variant of Curse's `tpov_00a1:0465`). Curse's LoadChar `tpov_00a1:22a0` (PoR / Hillsfar import) has no PoD
  partner (GONE); PoD's character load is the SotSB variant `:10ba` (SotSB's `tpov_00f8`, ported in s176). The rows
  s175 listed here as new routines (`:050a`, `:058e`, `:0625`, `:1084`, `:118b`, `:1264`) are pieces of `:0450` and
  `:10ba` or string data (s177, "Method").
- **Game speed menu** `tpov_006b:15fa` (camp unit: "Game Speed (0=fastest 9=slowest)").
- **VGA drawing** `[?]`. GAME.EXE segment 01C3 (the picture routines: 11 new of 40). The VGA DAC ports appear as
  operands in `root:47bd` (0x3C8, new) and in five overlay routines (0x3C9, among them the new `tpov_007c:2ee2`);
  a text search of the disassembly, not a read, so which of them program the palette is open. `tpov_012a:019d`
  loads `skygrnd` and `tpov_0111:0b1c` `bigpic1` pictures.
- **Combat aiming** `tpov_00a1` (9 new routines, about 1950 instructions: "range =", "(use cursor keys)", "Target
  Exit"). This `tpov_00a1` is a combat unit by its Curse partners, not Curse's file unit of the same name.
- **New spells and effects** `tpov_00bb` (17, the spell unit), `tpov_007c` (18, effect messages: poison, fear,
  drain).
- **End game** `[?]`: `tpov_00ff:0000` is called by the ECL PROGRAM handler `tpov_0040:1f1f`, as Curse's ending
  `tpov_00ac:111c` is; the whole unit (3 routines) is filed under end game. Curse's 10 end-game routines are GONE.
- **Sound.** GAME.EXE segments 05A0–06C9: the MUSIC.DAX loaders (`root:5acc`, `:5b8f`) and the SND.COM driver calls
  (INT 66h, `root:6d66`). Segments 06DD / 0716 pair only with SotSB and read the joystick port 0x201 (`root:733c`):
  input, filed under menus `[?]`.

<!-- gen:new -->
| PoD unit / segment | New routines | Insns | Area (unit majority) | String constants (first four) |
|---|---|---|---|---|
| tpov_00a1 | 9 | 1955 | combat | "range = " / "(use cursor keys) " / "Target Exit" |
| tpov_00bb | 18 | 1896 | spells & effects | "is toughened" / "is destroyed" / "is unaffected" / "is " |
| tpov_007c | 18 | 1311 | spells & effects | "paralyzed by poison" / "is terrified" / "gets drained" / "dies from drainning" |
| tpov_0108 | 23 | 1041 | menus, party & creation |  |
| tpov_00aa | 3 | 922 | shops, items & treasure | "Items" / "Ready Item" / "Ready Use Trade Deposit " / "Must be readied" |
| GAME.EXE segment 01C3 | 11 | 701 | sound & graphics |  |
| tpov_00ec | 5 | 669 | start-up & core | "AC  HP" |
| tpov_0040 | 7 | 550 | VM & explore | "~Press button or enter t" / "This is recorded as jour" |
| tpov_0135 | 4 | 540 | combat |  |
| tpov_004c | 4 | 380 | shops, items & treasure | "cannot be raised." / "is beyond our help" / "is not dead." / "has no lost levels." |
| tpov_0075 | 4 | 349 | menus, party & creation |  |
| tpov_006e | 2 | 345 | files & saves | "tmpVault.dat" / "vault" / ".dat" / "Can't save.  No room on " |
| tpov_0111 | 4 | 326 | sound & graphics | "bigpic1" |
| tpov_006b | 3 | 295 | camp | "Game Speed (0=fastest 9=" / "game speed: " / "Faster Slower Exit" |
| tpov_0055 | 5 | 284 | VM & explore |  |
| tpov_0062 | 5 | 280 | combat | "flees in panic" |
| tpov_0046 | 1 | 228 | shops, items & treasure | "View Take Pool Money Ite" / "tmpvault.dat" |
| tpov_012a | 2 | 200 | sound & graphics | "skygrnd" / "back1" |
| tpov_004f | 1 | 192 | combat |  |
| tpov_0065 | 1 | 177 | combat |  |
| tpov_0079 | 2 | 164 | start-up & core | "ITEM0" / ".dax" / "Unable to find item file" / "zounds" |
| GAME.EXE segment 05A0 | 5 | 159 | sound & graphics | "MUSIC" / ".dax" / "unable to load com file" |
| GAME.EXE segment 047F | 6 | 157 | menus, party & creation | "Press button or enter to" / "Loading...Please Wait" |
| tpov_017e | 2 | 142 | sound & graphics |  |
| GAME.EXE segment 06C9 | 5 | 138 | sound & graphics |  |
| GAME.EXE segment 0030 | 4 | 135 | start-up & core |  |
| GAME.EXE segment 0142 | 5 | 131 | menus, party & creation |  |
| tpov_0068 | 2 | 106 | VM & explore |  |
| tpov_00ff | 3 | 103 | end game |  |
| GAME.EXE segment 0670 | 2 | 89 | files & saves |  |
| GAME.EXE segment 05C3 | 3 | 69 | files & saves |  |
| GAME.EXE segment 06B9 | 2 | 68 | sound & graphics |  |
| tpov_0102 | 1 | 55 | shops, items & treasure |  |
| tpov_010e | 1 | 50 | VM & explore |  |
| tpov_003d | 1 | 49 | start-up & core | "title" |
| tpov_00e2 | 1 | 32 | spells & effects |  |
| GAME.EXE segment 05C0 | 2 | 17 | sound & graphics |  |
| tpov_0043 | 1 | 4 | spells & effects |  |
<!-- /gen:new -->

## Method

`tools/scripts/ledger/pod_match.py` is a parameterised driver over `cotab_match.py`'s pairing (the Curse-against-PoR
match of s83; its `Matcher`, normalisation, data map, grading and confidence are imported unchanged). Differences:

- **Inventory.** The base program's routines are its ledger rows (Curse: the 1146 rows of `cotab-routine-ledger.md`)
  or Ghidra's function list (SotSB). PoD's are Ghidra's function list of the `pod110` export, plus the prologue
  sweep, call targets and byte search as for Curse. The function lists come from `tools/scripts/ledger/pod_funcs.py`
  (one `retrore batch` of `inventory` requests over a private import of each export).
- **No decomp dumps, no `retrore compare`.** The decompiled text served Curse's match only as a confidence
  cross-check, and retrore compare as one of several pairing signals; both are left out, so a pair is medium only by
  body similarity (≥ 0.65) and never by decompiled text.
- **Fragments dropped.** A Ghidra entry with no frame prologue that another routine jumps or falls into, that
  nothing calls and no overlay stub targets, is a piece of its owner: it is dropped and the owner decoded through it
  "Called" means a call instruction or a far call through a stub; cotab_match's callee lists also hold jumps into
  other entries, which would keep every jumped-into piece. Entries with no instruction are dropped too. 49 dropped
  in PoD (most in the save / load unit `tpov_006e`, which Ghidra had cut into 44 entries for 14 overlay entry
  points), 19 in SotSB. The 5 inner entries left are called as well `[?]`, and they count as game routines (U).
- **Not routines (s177).** 15 more `tpov_006e` entries are no routine (lane U2's reading, s176): nothing calls or
  jumps to them, so `prune_fragments` keeps them. Twelve are splits inside `:0450`, `:0723`, `:0ad8`, `:10ba`,
  `:1aa3` and `:203e`, made after calls Ghidra took as no-return; `:07fc`, `:1084`, `:2001` start inside string
  data and disassemble into the next routine. `pod_match.py`'s `NOT_ROUTINES` drops them from PoD's inventory, so
  the owners run through them (`:203e` now pairs with Curse's game load `tpov_00a1:37b5`).
- **No weak pair across root and overlay.** Curse's unit-order pass would align PoD's root sound segments with
  Curse's overlay effect handlers (21 such low pairs in a first run). A root routine pairs with an overlay routine
  only on a whole-body hash or a similarity of 0.9 or more (2 left: the HeapError handler and one stat helper).
- **Unit heads.** A PoD routine paired with a Curse or SotSB unit head (overlay preload) loses that pair unless it is
  one itself; PoD has none.
- **Three runs.** PoD against Curse (base `curse`, DS 0x0ABE), PoD against SotSB (base `sotsb`, DS 0x0DE2), and SotSB
  against Curse for the cross-check (a row whose SotSB partner's Curse partner is another routine gets a `[?]` note).
  PoD's inventory is the union of the first two (they differ only by byte-search additions).
- **Join** (`pod_ledger.py`): the Curse partner's ledger row gives the role, Curse status, Curse evidence and area.
  A routine with no Curse partner but a SotSB partner is a *SotSB variant* (SotSB has a port since v3.0.0, s166, but
  no ledger to name it). The overlay unit heads and inner entries are recognised as in the Curse ledger.

## How to rebuild

```
L=<scratch folder>; G=~/snap/ghidra/common
retrore ghidra import $G/pod110/pod110.export $L/pod; retrore ghidra import $G/sotsb13/sotsb13.export $L/sotsb
python3 tools/scripts/ledger/pod_funcs.py --project $L/pod --export $G/pod110/pod110.export --out $L/pod_funcs.json
python3 tools/scripts/ledger/pod_funcs.py --project $L/sotsb --export $G/sotsb13/sotsb13.export --out $L/sotsb_funcs.json
retrore worker stop --project $L/pod; retrore worker stop --project $L/sotsb
python3 tools/scripts/ledger/pod_match.py --base $G/cotab13/cotab13.export --base-tag curse --base-ds 0x0ABE \
    --base-ledger docs/re/cotab-routine-ledger.md --target $G/pod110/pod110.export \
    --target-funcs $L/pod_funcs.json --out $L/match_curse.json
python3 tools/scripts/ledger/pod_match.py --base $G/sotsb13/sotsb13.export --base-tag sotsb --base-ds 0x0DE2 \
    --base-funcs $L/sotsb_funcs.json --target $G/pod110/pod110.export \
    --target-funcs $L/pod_funcs.json --out $L/match_sotsb.json
python3 tools/scripts/ledger/pod_match.py --base $G/cotab13/cotab13.export --base-tag curse --base-ds 0x0ABE \
    --base-ledger docs/re/cotab-routine-ledger.md --target $G/sotsb13/sotsb13.export --target-tag sotsb \
    --target-ds 0x0DE2 --target-funcs $L/sotsb_funcs.json --out $L/match_cs.json
python3 tools/scripts/ledger/pod_ledger.py --curse $L/match_curse.json --sotsb $L/match_sotsb.json \
    --curse-sotsb $L/match_cs.json --curse-ledger docs/re/cotab-routine-ledger.md --por-ledger docs/re/routine-ledger.md \
    --doc docs/re/pod-routine-ledger.md
```

The match scripts need capstone 5 (run without `-I` when it is in the user site, or from a venv). Each match takes
about 30 s. The ledger script rewrites only the `<!-- gen:… -->` blocks and keeps the prose. `cite.py` skips this
file like every `*routine-ledger.md`.

## Curse routines with no PoD partner (GONE)

<!-- gen:gone -->
223 Curse routines have no PoD partner: 182 game routines (below) and 41 library routines, unit heads and inner entries. Against SotSB, 153 SotSB routines have no PoD partner (not listed).

| Curse | Insns | Area | Role (Curse ledger) | Curse St |
|---|---|---|---|---|
| root:1330 | 95 | menus, party & creation |  | W |
| root:1466 | 124 | start-up & core | 3D layout frame (inner boxes) | W |
| root:15c2 | 116 | menus, party & creation |  | W |
| root:16c7 | 111 | menus, party & creation | window frame draw | W |
| root:1a20 | 44 | start-up & core |  | N |
| root:22db | 37 | sound & graphics | picture decode helper, CGA mode only | W |
| root:2d36 | 49 | sound & graphics | mirror primitive of 0x5C07, CGA | W |
| root:43a2 | 23 | sound & graphics | palette register flash (INT 10h) | W |
| root:43df | 16 | sound & graphics |  | W |
| root:59c2 | 76 | menus, party & creation |  | W |
| root:66dc | 8 | files & saves | disk number set (DS:5376 / 5377) | — |
| root:66ef | 6 | files & saves | disk helper: current drive DS:5C08 := DS:5C09 (default drive; read s151; disk swap is pla… | — |
| root:6700 | 31 | files & saves | sound stop command | W |
| root:6763 | 51 | files & saves |  | N |
| root:69b0 | 78 | sound & graphics | sound command (tune start / stop through the driver) | W |
| root:7c4f | 24 | sound & graphics | sound: timer install | W |
| root:7c84 | 27 | sound & graphics | sound timer uninstall (CS:13B1) | W |
| root:7cbd | 63 | sound & graphics | sound: timer interrupt (tick) | W |
| root:7d4a | 40 | sound & graphics | sound: per-tick voice step (from the timer interrupt) | W |
| root:7dbf | 57 | sound & graphics | sound: per-tick voice step (from the timer interrupt) | W |
| root:7e4d | 55 | sound & graphics | sound: note start helper | W |
| root:7ede | 78 | sound & graphics | sound: port write helper | W |
| root:8015 | 43 | sound & graphics | sound: PC-speaker tune programmer | W |
| root:8081 | 43 | sound & graphics | sound: Tandy tune programmer | W |
| root:80ed | 12 | sound & graphics | sound output gate | W |
| tpov_0036:00b2 | 8 | unplaced | unit 0x16 init (START 0xF1): installs 0x004A as Turbo Pascal's HeapError (DS:4414 / 4416) | — |
| tpov_0039:01dd | 551 | unplaced | introduction credits page | W |
| tpov_003c:0b0c | 40 | VM & explore | ECL CMPAND handler | W |
| tpov_003c:0b71 | 41 | VM & explore | ECL IFEQ/IFNE/IFLT/IFGT/IFLE/IFGE handler | W |
| tpov_003c:12a9 | 124 | VM & explore | ECL PARTYSTR handler | W |
| tpov_003c:13f6 | 32 | VM & explore | CHKPARTY helper: writes a VM cell (0x814A) | W |
| tpov_003c:1454 | 199 | VM & explore | ECL CHKPARTY handler | W |
| tpov_003c:171e | 84 | VM & explore | ECL SURPRISE handler | W |
| tpov_003c:17e4 | 203 | VM & explore | ECL COMBAT handler | W |
| tpov_003c:1b9d | 389 | VM & explore | ECL TREASURE handler | W |
| tpov_003c:20bd | 642 | VM & explore | ECL ENCMENU handler | W |
| tpov_003c:27b7 | 66 | VM & explore | ECL PARLEY handler | W |
| tpov_003c:2cb6 | 11 | VM & explore | ECL SPRITEOFF handler | W |
| tpov_003c:323f | 20 | VM & explore | ECL PROTECT handler | W |
| tpov_003f:0118 | 360 | unplaced | called by the ECL PROTECT handler and the main program: copy protection | W |
| tpov_0042:00f1 | 139 | shops, items & treasure | see `shop-format.md` Price checks | W |
| tpov_0042:0636 | 175 | shops, items & treasure | temple raise dead: 32 and 55 removed through 0x2AF10 under DS:681F, HP / Con / max-HP rul… | W |
| tpov_0042:0dd9 | 250 | shops, items & treasure | temple | W |
| tpov_0045:10c3 | 310 | combat | loot menu (View, Take, Pool, Share, Detect, Exit; D casts 0x27C38) | W |
| tpov_0045:150e | 223 | combat | see `combat-format.md` After combat | W |
| tpov_004c:0543 | 21 | VM & explore | see `combat-format.md` Shop | W |
| tpov_004c:077e | 35 | VM & explore | position of a character record in the party list (linked list, next pointer at +0x189), 0… | W |
| tpov_004c:07e4 | 292 | VM & explore | see `ecl-format.md` Where the scripts live | W |
| tpov_004c:0b4f | 163 | VM & explore | see `ecl-format.md` Where the scripts live | W |
| tpov_004c:0d52 | 157 | VM & explore | see `ecl-format.md` Other handlers read in the program (2026-11-17) | W |
| tpov_004c:105d | 189 | VM & explore | see `ecl-format.md` SAVE of text | W |
| tpov_004c:20e5 | 74 | VM & explore | see `ecl-format.md` Encounters (program read 2026-11-17) | W |
| tpov_0057:01bc | 68 | combat | next creature to act | W |
| tpov_0057:1003 | 173 | combat | see `combat-format.md` Program units of the fight | W |
| tpov_005a:02af | 98 | combat | see `combat-format.md` The fight | W |
| tpov_005a:03b1 | 97 | combat | see `combat-format.md` The fight | W |
| tpov_005a:04aa | 122 | combat | see `combat-format.md` The fight | W |
| tpov_005a:060b | 111 | combat | see `combat-format.md` The fight | W |
| tpov_005d:00d3 | 214 | combat | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W |
| tpov_0064:017a | 34 | spells & effects | effect handler 6 | W |
| tpov_0064:0379 | 24 | spells & effects |  | W |
| tpov_0064:089e | 58 | spells & effects | effect handler 32 | W |
| tpov_0064:1153 | 24 | spells & effects | effect handler 47 | W |
| tpov_0064:12d8 | 30 | spells & effects | effect handler 123 | W |
| tpov_0064:14ae | 43 | spells & effects | see `spells-effects.md` Handlers 1–72 | W |
| tpov_0064:1520 | 10 | spells & effects | effect handler 64 | W |
| tpov_0064:1534 | 10 | spells & effects | effect handler 65 | W |
| tpov_0064:155c | 17 | spells & effects | effect handler 67 | W |
| tpov_0064:1671 | 10 | spells & effects | effect handler 70 | W |
| tpov_0064:1685 | 6 | spells & effects | effect handler 71 | W |
| tpov_0064:1696 | 22 | spells & effects | effect handler 72 | W |
| tpov_0064:16d2 | 28 | spells & effects | effect handler 91 | W |
| tpov_0064:170e | 6 | spells & effects |  | W |
| tpov_0064:171a | 32 | spells & effects |  | W |
| tpov_0064:1772 | 15 | spells & effects | effect handler 3 | W |
| tpov_0064:18d9 | 26 | spells & effects | effect handler 78 | W |
| tpov_0064:1990 | 34 | spells & effects |  | W |
| tpov_0064:19e1 | 22 | spells & effects | effect handler 86 | W |
| tpov_0064:1ab9 | 266 | spells & effects |  | W |
| tpov_0064:1eb8 | 15 | spells & effects | effect handler 98 | W |
| tpov_0064:1ee8 | 61 | spells & effects | effect handler 99 | W |
| tpov_0064:1f91 | 28 | spells & effects | effect handler 100 | W |
| tpov_0064:1fcc | 37 | spells & effects | effect handler 101 | W |
| tpov_0064:205d | 48 | spells & effects |  | W |
| tpov_0064:20da | 10 | spells & effects | effect handler 104 | W |
| tpov_0064:20ee | 42 | spells & effects | magic resistance / caster-level check (handlers 105, 106) | W |
| tpov_0064:21ea | 12 | spells & effects | effect handler 112 | W |
| tpov_0064:2201 | 27 | spells & effects | effect handler 113 | W |
| tpov_0064:2246 | 12 | spells & effects | effect handler 114 | W |
| tpov_0064:2260 | 37 | spells & effects | effect handler 115 | W |
| tpov_0064:22bf | 22 | spells & effects | effect handler 116 | W |
| tpov_0064:22f9 | 25 | spells & effects | effect handler 117 | W |
| tpov_0064:233c | 12 | spells & effects | effect handler 118 | W |
| tpov_0064:23a2 | 26 | spells & effects | effect handler 120 | W |
| tpov_0064:23f6 | 109 | spells & effects | effect handler 121 | W |
| tpov_0064:2523 | 47 | spells & effects |  | W |
| tpov_0064:2643 | 46 | spells & effects |  | W |
| tpov_0064:27b5 | 12 | spells & effects |  | W |
| tpov_008d:0f3d | 184 | combat | see `combat-menu.md` The player's combat menu, sweep attacks and turn undead (Pool of Rad… | W |
| tpov_008d:1da7 | 14 | combat |  | N |
| tpov_008d:1dfe | 193 | combat | see `combat-ai.md` Items, spells, turning | W |
| tpov_008d:388f | 62 | combat | see `combat-menu.md` Candidates | W |
| tpov_008d:4032 | 117 | combat | monster special: engulfing | W |
| tpov_008d:45c6 | 111 | spells & effects | effect handler 75 | W |
| tpov_008d:46fc | 93 | combat | effect handler 74 | W |
| tpov_008d:480c | 70 | spells & effects | effect handler 76 | W |
| tpov_0099:003c | 5 | VM & explore |  | W |
| tpov_0099:0148 | 125 | VM & explore | see `geo-format.md` Barriers (plane 3) | W |
| tpov_0099:0275 | 43 | VM & explore | some party member has a level in class k (door menu) | W |
| tpov_0099:02f3 | 299 | VM & explore | door Bash | W |
| tpov_0099:05b6 | 81 | VM & explore | door Pick | W |
| tpov_0099:0683 | 25 | VM & explore | see `geo-format.md` Door menu | W |
| tpov_0099:06c6 | 33 | VM & explore | some party member has spell n memorised (door menu, via 0x16C76) | W |
| tpov_0099:0720 | 29 | VM & explore | door Knock | W |
| tpov_0099:0b80 | 333 | VM & explore | party step / door menu / turn | W |
| tpov_0099:0e87 | 4 | VM & explore | empty routine (unit init or empty handler) | W |
| tpov_009d:0955 | 57 | camp |  | W |
| tpov_009d:0f7c | 609 | camp |  | — |
| tpov_009d:19c9 | 136 | camp | see `camp.md` Drop | W |
| tpov_009d:1b7b | 146 | camp | see `camp.md` Speed | W |
| tpov_009d:1d38 | 198 | camp | see `camp.md` Camp menu | W |
| tpov_009d:1f22 | 73 | camp | FIX: memorised cure pool (`cotab-fix.md`) | W |
| tpov_00a1:001e | 36 | files & saves |  | W |
| tpov_00a1:13ae | 108 | files & saves |  | W |
| tpov_00a1:14b3 | 901 | files & saves | PoR record conversion (nested in LoadChar; `cotab-por-import.md`) | W |
| tpov_00a1:1f35 | 230 | files & saves | Hillsfar merge (`cotab-por-import.md`) | W |
| tpov_00a1:22a0 | 1438 | files & saves | character load (roster file) | W |
| tpov_00a7:46ba | 88 | menus, party & creation | see `start-menu.md` Modify | W |
| tpov_00a7:4ae0 | 127 | menus, party & creation | see `training.md` Train Character | W |
| tpov_00ac:0000 | 18 | end game |  | W |
| tpov_00ac:0030 | 21 | end game |  | W |
| tpov_00ac:0068 | 36 | end game |  | W |
| tpov_00ac:00b8 | 402 | end game |  | W |
| tpov_00ac:04f7 | 236 | end game |  | W |
| tpov_00ac:079b | 75 | end game |  | W |
| tpov_00ac:085e | 151 | end game |  | W |
| tpov_00ac:09f4 | 148 | end game |  | W |
| tpov_00ac:0b79 | 109 | end game | end-game animation | W |
| tpov_00ac:111c | 649 | end game | called by the ECL PROGRAM handler: the end-game sequence (its 28 messages) | W |
| tpov_00af:0697 | 330 | shops, items & treasure | see `start-menu.md` After every key but Exit | W |
| tpov_00af:10a6 | 511 | shops, items & treasure | item record debug display: unreachable (V is no hotkey; the list loops on extended keys;… | N |
| tpov_00af:27c2 | 89 | shops, items & treasure | see `camp.md` Sell and Id over the Items page | W |
| tpov_00af:29fb | 227 | shops, items & treasure |  | — |
| tpov_00af:2c10 | 228 | shops, items & treasure | coin type pick for a trade | — |
| tpov_00af:2c3e | 205 | shops, items & treasure |  | W |
| tpov_00af:33ae | 44 | shops, items & treasure | see `shop-format.md` Gold total | W |
| tpov_00ba:00c1 | 51 | shops, items & treasure | see `shop-format.md` Gold total | W |
| tpov_00ba:0149 | 31 | shops, items & treasure | see `shop-format.md` Paying | W |
| tpov_00ba:019e | 34 | shops, items & treasure | see `shop-format.md` Money | W |
| tpov_00ba:0fcf | 25 | shops, items & treasure | see `item-format.md` Types 1–59, 73, 77, 93 | W |
| tpov_00ba:1007 | 781 | shops, items & treasure | see `ecl-format.md` Encounters (program read 2026-11-17) | W |
| tpov_00c2:27eb | 431 | spells & effects | spell routine for spell 34 | W |
| tpov_00c2:2e19 | 137 | spells & effects | spell routine for spell 36 | W |
| tpov_00c2:3d68 | 158 | spells & effects | spell routine for spell 56 | W |
| tpov_00c2:4f95 | 557 | spells & effects | not in the PoR ledger | W |
| tpov_00c2:5727 | 75 | spells & effects |  | W |
| tpov_00c2:5a5d | 158 | spells & effects | effect handler 88 | W |
| tpov_00c2:5bee | 114 | spells & effects | effect handler 84 | W |
| tpov_00c2:6091 | 102 | spells & effects |  | W |
| tpov_00e3:160d | 24 | spells & effects | see `combat-format.md` The fight | W |
| tpov_00ed:3138 | 110 | start-up & core | race level limit | W |
| tpov_00ed:327f | 70 | start-up & core |  | W |
| tpov_0109:0005 | 14 | start-up & core |  | W |
| tpov_0109:002e | 14 | start-up & core | overland interface redraw (sets DS:49F3 := 3, then five drawing rows of their own) | W |
| tpov_0109:005d | 9 | start-up & core |  | W |
| tpov_0109:0077 | 4 | start-up & core | empty routine (unit init or empty handler) | W |
| tpov_010d:0014 | 21 | VM & explore | see `view3d.md` Backdrop | W |
| tpov_010d:0048 | 21 | VM & explore | see `view3d.md` Backdrop | W |
| tpov_010d:007c | 25 | VM & explore | see `view3d.md` Backdrop | W |
| tpov_010d:00ba | 82 | VM & explore | 3D view / overland redraw (window, backdrop, marker) | W |
| tpov_0110:000a | 50 | sound & graphics | picture frame draw | W |
| tpov_0110:008d | 16 | sound & graphics | wrapper over tpov_0110:000a (picture number as given, first argument 0; read s151) | W |
| tpov_0110:00ad | 17 | sound & graphics | wrapper over tpov_0110:000a (picture number + 5, first argument 0; read s151) | W |
| tpov_0110:0556 | 41 | sound & graphics | picture free (frame table) | W |
| tpov_0110:05d8 | 110 | sound & graphics | see `combat-format.md` Shop | W |
| tpov_0110:06dc | 35 | sound & graphics | see `combat-format.md` Shop | W |
| tpov_0116:0184 | 271 | sound & graphics | 3D view: backdrop (sky / ground colours DS:6A60–6A63) | W |
| tpov_0121:00f2 | 30 | combat | see `start-menu.md` Icon editor | W |
| tpov_0121:0130 | 30 | combat | see `combat-format.md` The fight | W |
| tpov_012a:00f7 | 38 | sound & graphics | overland / area-map tile draw | W |
| tpov_0130:023e | 772 | unplaced | ECL trace with the opcode names (debug mode) | N |
| tpov_0130:08c0 | 4 | unplaced |  | N |
<!-- /gen:gone -->

## Ledger by PoD unit

<!-- gen:units -->
#### GAME.EXE segment 0000 (root:0000…): start-up & core (1 routines: SAME 0, CHANGED 1, NEW 0)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:0002 | — | 211 | root:002f | CHANGED-logic `low` | main program: unit inits, configuration, introduction, code wheel, party menu, view colou… | W | Program.cs (CotabIntroScreen, PartyMenuFlow.CotabTitleMenu, demo, AreaLoop, reset; code wheel dropped) + Cota… | root:008b | CHANGED-logic `low` | variant | 228 → 211 instructions (+58 / −75), 3 new branches, calls +27 (19 to Curse-only routines) −30 | W | cited in C# / tests |

#### GAME.EXE segment 0030 (root:0300…): start-up & core, unplaced, library (6 routines: SAME 0, CHANGED 2, NEW 4)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:0342 | — | 50 | tpov_0036:0042 | CHANGED-logic `low` | HeapError handler (installed by 0x00B4): out of memory → warning, the game save while DS:… | — |  | tpov_0044:0042 | CHANGED-logic | not ported (N) | 44 → 50 instructions (+6 / −0), calls +1 (1 to Curse-only routines) −1 | N | Curse partner N |
| root:03bb | — | 8 | root:11b0 | CHANGED-minor `low` | Turbo Pascal run-time / library | — |  | tpov_0044:00ac | CHANGED-minor med | library | [?] via SotSB the Curse partner is tpov_0036:00b2; 4 → 8 instructions (+4 / −0) | — |  |
| root:1160 | — | 41 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:11ce | — | 42 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:1237 | — | 18 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:125f | — | 34 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |

#### GAME.EXE segment 012F (root:12f0…): library (1 routines: SAME 1, CHANGED 0, NEW 0)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:12f0 | — | 4 | root:12f0 | SAME `low` | Turbo Pascal run-time / library | — |  | root:1850 | CHANGED-minor `low` | library |  | — |  |

#### GAME.EXE segment 0142 (root:1420…): menus, party & creation (11 routines: SAME 1, CHANGED 4, NEW 6)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:1420 | — | 74 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:14e6 | — | 9 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:14f4 | — | 18 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:1519 | — | 17 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:153b | — | 13 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:1557 | — | 30 | root:1403 | CHANGED-logic `low` |  | W | CotabFrame, CotabIntroScreen.DrawCredits, CotabIntro.CreditDividers | root:1d5f | CHANGED-logic med | variant | [?] via SotSB the Curse partner is root:1582; 45 → 30 instructions (+11 / −26), calls +5 (4 to Curse-only routines) −3 | W | cited in C# / tests |
| root:159b | — | 35 | — | NEW |  |  |  | root:1dbd | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| root:15e7 | — | 20 | root:1582 | CHANGED-logic `low` |  | W | ExploreScreen.DrawBigPictureLayout, CotabPictures.Draw | root:1d8e | CHANGED-minor | variant | 29 → 20 instructions (+6 / −15), calls +4 (3 to Curse-only routines) −2 | W | cited in C# / tests |
| root:160f | — | 20 | root:17bd | CHANGED-logic `low` |  | W | SpellPageLayout.NoTitleRule | root:1ec1 | CHANGED-calls | variant | 29 → 20 instructions (+6 / −15), calls +4 (3 to Curse-only routines) −2 | W | cited in C# / tests |
| root:1637 | — | 174 | root:17fd | CHANGED-logic `low` | window inside blank | W | CampContext.CotabCast, RestUi.SpellMessage, CampScreens; oracle + test | root:1ee9 | CHANGED-logic `low` | variant | 188 → 174 instructions (+61 / −75), 4 new branches, calls +9 (9 to Curse-only routines) −6 | W | cited in C# / tests |
| root:17d5 | — | 4 | root:19ae | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | root:20b9 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### GAME.EXE segment 0182 (root:1820…): start-up & core (1 routines: SAME 0, CHANGED 1, NEW 0)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:1896 | — | 342 | root:1c7c | CHANGED-logic `low` | start-up configuration: command line, video mode, sound device, installer flags (only the… | W | Program / PcSoundConfig as PoR's 0x4354: CURSE.CFG choices are Client options (EGA, sound device, intro); ins… | root:23e5 | CHANGED-logic `low` | variant | 601 → 342 instructions (+80 / −339), 9 new branches, calls +9 (1 to Curse-only routines) −62 | W | cited in C# / tests |

#### GAME.EXE segment 01C3 (root:1c30…): sound & graphics (40 routines: SAME 5, CHANGED 24, NEW 11)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:1c30 | — | 9 | — | NEW |  |  |  | — |  | new port |  | N | wait for vertical retrace: machine timing, rule (b) (pod-view3d.md section 5) |
| root:1c3f | — | 9 | — | NEW |  |  |  | — |  | new port |  | N | wait for vertical retrace: machine timing, rule (b) (pod-view3d.md section 5) |
| root:1c4e | — | 37 | root:2260 | CHANGED-logic med | picture decode helper (read s60, `por-art-formats.md` "The program's picture routines") | W | PoR port (same code) | root:2bc0 | CHANGED-logic med | variant | 47 → 37 instructions (+9 / −19), calls +1 | W | W by the s149 rule: runs only in EGA / Tandy mode (lane U1, s176); the engine draws VGA (VgaDraw): the EGA mask builder of the loader root:202f |
| root:1cac | — | 19 | root:232f | SAME | BIOS video mode set | — |  | root:2c97 | CHANGED-minor | not ported (N) | data / strings moved (6) | N | Curse partner N |
| root:1cdc | — | 8 | root:235f | SAME med | BIOS video mode restore (also on a fatal halt) | — |  | root:2cc4 | CHANGED-minor med | not ported (N) | data / strings moved (1) | N | Curse partner N |
| root:1ce9 | — | 256 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:1f82 | — | 71 | root:2371 | CHANGED-logic `low` | picture block read (DAX block → buffer) | W | CotabBackdrop.SkyPicture, PorGame.DrawCotabBackdrop | root:2cd8 | CHANGED-logic `low` | variant | 154 → 71 instructions (+8 / −91), 2 new branches, calls +2 (2 to Curse-only routines) −10 | W | the still loader (pod-art.md section 2): PodArtImport, PodCombatIcons, PodStartUp's call |
| root:202f | — | 339 | root:2505 | CHANGED-logic `low` | picture decode (block unpack into the off-screen buffer) | W | only the EGA branch differs, in the mask layout: one mask byte per plane byte (root:2260's byte FillChar'd 4x… | root:2e6c | CHANGED-logic `low` | variant | 606 → 339 instructions (+99 / −366), 7 new branches, calls −6 | W | cited in C# / tests |
| root:23f4 | — | 95 | root:2b37 | CHANGED-logic |  | W | ViewPictures.Draw / IndexedFrame.DrawTile(masked): wall pieces and SKY with colour 13 see-through (CotabBackd… | root:34b7 | CHANGED-logic | variant | 90 → 95 instructions (+5 / −0), 1 new branch, calls reordered | W | cited in C# / tests |
| root:24f0 | — | 57 | root:2c23 | CHANGED-minor |  | W | CotabEndScreens, ViewPictures, CombatScreen; oracle + test | root:35a3 | CHANGED-minor | small variant | 54 → 57 instructions (+3 / −0), calls reordered | W | cited in C# / tests |
| root:2586 | — | 54 | root:2cb1 | SAME | mirror primitive of 0x5C07, EGA | W | PoR port (same code) | root:3631 | SAME | reuse |  | W | W by the s149 rule: runs only in EGA / Tandy mode (lane U1, s176); the engine draws VGA (VgaDraw): EGA byte mirror |
| root:260b | — | 20 | root:2dc3 | SAME | mirror primitive of 0x5C07, Tandy | W | PoR port (same code) | root:3743 | SAME | reuse |  | W | W by the s149 rule: runs only in EGA / Tandy mode (lane U1, s176); the engine draws VGA (VgaDraw): Tandy nibble swap |
| root:263c | — | 256 | root:2df4 | CHANGED-logic med | picture draw variant (with 0x5AC4 / 0x5B49 / 0x5BD6) | W | only the EGA branch differs: each of the 4 mask bytes bit-reversed inside the plane loop (root:2cb1 = PoR 0x5… | root:3774 | CHANGED-logic med | variant | 316 → 256 instructions (+52 / −112), 5 new branches, calls −6 | W | cited in C# / tests |
| root:28f4 | — | 217 | root:313b | CHANGED-logic med |  | W | ExploreScreen overland marker (CotabPictures.MarkerBlinks / MarkerOn): the Client redraws per frame, so the k… | — |  | variant | 207 → 217 instructions (+61 / −51), 3 new branches | W | cited in C# / tests |
| root:2b1b | — | 210 | root:3347 | CHANGED-logic med | picture block draw at a screen cell | W | ViewPictures.DrawBig, CotabIntroScreen.Blit, FramePiece; oracle + test | root:3abe | CHANGED-logic med | variant | 201 → 210 instructions (+60 / −51), 3 new branches | W | cited in C# / tests |
| root:2d2d | — | 309 | root:3548 | CHANGED-logic med | off-screen buffer to EGA memory | W | CombatChooser, FrameDrawCall; oracle + test | root:3cc4 | CHANGED-logic med | variant | 305 → 309 instructions (+52 / −48), 3 new branches, calls +4 (4 to Curse-only routines) −2 | W | cited in C# / tests |
| root:3051 | — | 530 | root:3853 | CHANGED-logic med | picture block recolour (from/to maps, random dissolve; CGA, EGA and Tandy modes) | W | CombatArt.CotabColours, CotabEndScreens, FrameDrawCall; oracle + test | root:3fd8 | CHANGED-logic med | variant | 604 → 530 instructions (+77 / −151), 9 new branches, calls −3 | W | PodMemberIcon.Recolour (modes 0 / 1 / 2); oracle + test |
| root:35d4 | — | 77 | root:3e85 | CHANGED-logic med | picture record allocation (record header) | W | as PoR's partner START 0x6ACE (W, read branch by branch s60): the importer and renderer give the record; the… | root:460b | CHANGED-logic med | variant | 71 → 77 instructions (+19 / −13), 2 new branches, calls +2 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| root:36b3 | — | 38 | root:3f4c | CHANGED-logic med | picture memory free | — |  | root:46cc | CHANGED-logic med | not ported (N) | 41 → 38 instructions (+7 / −10), calls +2 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| root:3727 | — | 368 | root:3fc7 | CHANGED-logic | rectangle fill in a picture buffer | W | CotabBackdrop.ViewTop; oracle | root:4747 | CHANGED-logic med | variant | 392 → 368 instructions (+26 / −50), 2 new branches, calls +1 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| root:3acd | — | 31 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:3b11 | — | 31 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:3b54 | — | 31 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:3ba2 | — | 171 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:3d50 | — | 44 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:3d9b | — | 4 | root:4409 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | root:4b28 | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |
| root:3da0 | — | 52 | root:468e | CHANGED-layout |  | W | ViewPictures.Draw / IndexedFrame.DrawTile (EGA plain draw), DOSBox-X EGA pixel compares (cotab-frame.md 3, s1… | root:4daf | CHANGED-layout | reuse + PoD layout | same code, 1 record field offset | W | W by the s149 rule: runs only in EGA / Tandy mode (lane U1, s176); the engine draws VGA (VgaDraw): root:23f4's EGA / Tandy plain draw |
| root:3e2f | — | 56 | root:471d | CHANGED-layout |  | W | IndexedFrame.DrawTile(masked) via ViewPictures.Blit, colour 13 see-through (s116 SKY fix, CotabBackdrop) — EG… | root:4e3e | CHANGED-layout | reuse + PoD layout | same code, 3 record field offsets | W | W by the s149 rule: runs only in EGA / Tandy mode (lane U1, s176); the engine draws VGA (VgaDraw): root:23f4's EGA / Tandy masked draw |
| root:3ecc | — | 139 | root:47ba | CHANGED-layout |  | W | CotabPictures.FrameDraw | root:4edb | CHANGED-layout | reuse + PoD layout | same code, 5 record field offsets | W | W by the s149 rule: runs only in EGA / Tandy mode (lane U1, s176); the engine draws VGA (VgaDraw): root:24f0's EGA / Tandy branch |
| root:4047 | — | 54 | root:4935 | CHANGED-layout |  | W | runs only in Tandy mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — Tandy (DS:5000 = 2) plain… | root:5056 | CHANGED-layout | reuse + PoD layout | same code, 1 record field offset | W | W by the s149 rule: runs only in EGA / Tandy mode (lane U1, s176); the engine draws VGA (VgaDraw): root:23f4's EGA / Tandy branch |
| root:40dc | — | 57 | root:49ca | CHANGED-layout |  | W | runs only in Tandy mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — Tandy masked blit — Tandy… | root:50eb | CHANGED-layout | reuse + PoD layout | same code, 3 record field offsets | W | W by the s149 rule: runs only in EGA / Tandy mode (lane U1, s176); the engine draws VGA (VgaDraw): root:23f4's EGA / Tandy branch |
| root:417e | — | 138 | root:4a6c | CHANGED-layout |  | W | runs only in Tandy mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — Tandy variant of root:47b… | root:518d | CHANGED-layout | reuse + PoD layout | same code, 5 record field offsets | W | W by the s149 rule: runs only in EGA / Tandy mode (lane U1, s176); the engine draws VGA (VgaDraw): root:24f0's EGA / Tandy branch |
| root:42f6 | — | 36 | root:4be4 | CHANGED-constants |  | W | IndexedFrame.DrawTile / ViewPictures.Blit (the plain copy; dirty-row words DS:5212/5362 are machine level) —… | root:5305 | CHANGED-constants | small variant | same code, 4 array base not in the data maps, 2 constants | W | W by the s149 rule: runs only in EGA / Tandy mode (lane U1, s176); the engine draws VGA (VgaDraw): the plain inner loop |
| root:4355 | — | 54 | root:4c43 | CHANGED-constants |  | W | PorGame.DrawCotabBackdrop | root:5364 | CHANGED-constants | small variant | same code, 4 array base not in the data maps, 5 record field offsets | W | W by the s149 rule: runs only in EGA / Tandy mode (lane U1, s176); the engine draws VGA (VgaDraw): the masked inner loop |
| root:43e8 | — | 59 | root:440e | CHANGED-logic |  | W | runs only in CGA mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — CGA (DS:5000 = 0) plain bli… | root:4b2f | CHANGED-logic | variant | 49 → 59 instructions (+10 / −0), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| root:448b | — | 64 | root:4495 | CHANGED-logic med |  | W | runs only in CGA mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — CGA masked blit — CGA maske… | root:4bb6 | CHANGED-logic med | variant | 52 → 64 instructions (+12 / −0), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| root:4541 | — | 147 | root:4529 | CHANGED-logic |  | W | runs only in CGA mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — CGA variant of the sun/sky… | root:4c4a | CHANGED-logic | variant | 131 → 147 instructions (+16 / −0), calls +2 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| root:46d2 | — | 36 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:4731 | — | 52 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:47bd | — | 31 | — | NEW |  |  |  | — |  | new port |  | W | the DAC write (count x 3 bytes to 3C9): VgaPalette.Load |

#### GAME.EXE segment 047F (root:47f0…): menus, party & creation, start-up & core (29 routines: SAME 11, CHANGED 12, NEW 6)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:47f0 | — | 58 | root:4ce0 | SAME | EGA text helper under 0x7147: resets the graphics controller and the sequencer map mask (… | — |  | root:5400 | CHANGED-minor | not ported (N) |  | N | Curse partner N |
| root:4861 | — | 19 | root:4d51 | SAME | shows a video page (INT 10h AH 5) and sets DS:4A16 (`view3d.md` "Text helpers", read s60;… | — |  | root:5473 | CHANGED-minor | not ported (N) | data / strings moved (4) | N | Curse partner N |
| root:4890 | — | 10 | root:4d80 | SAME med | sets the draw page DS:4A18 (`view3d.md` "Text helpers", read s60; machine level) | — |  | root:54a4 | CHANGED-minor med | not ported (N) | data / strings moved (1) | N | Curse partner N |
| root:48a7 | — | 89 | root:4d97 | SAME | fills a rectangle of text cells in EGA write mode 2 (`view3d.md` "Text helpers", read s60… | — |  | root:54bd | CHANGED-logic | not ported (N) | data / strings moved (4) | N | Curse partner N |
| root:496c | — | 44 | root:4e5c | CHANGED-calls | loads the font (8X8D1.DAX block 201 into DS:5E20; `view3d.md` "Text helpers", read s60; t… | — |  | root:5584 | CHANGED-calls | not ported (N) | same code, 1 text; calls +1 (1 to Curse-only routines) −1 | N | Curse partner N |
| root:49cf | — | 127 | root:4ebf | CHANGED-minor |  | W | Chrome.InverseLit | root:55e7 | CHANGED-minor | small variant | 126 → 127 instructions (+1 / −0), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| root:4afb | — | 31 | root:4fea | CHANGED-minor | see `combat-map.md` Start messages | W | CombatChooser.BattleBegins / ClientPlayer.Flash (row blank); Curse calls glyph draw root:4ebf with space (cot… | root:5712 | CHANGED-minor | small variant | 29 → 31 instructions (+2 / −0), calls +2 (2 to Curse-only routines) | W | cited in C# / tests |
| root:4b44 | — | 55 | root:5029 | CHANGED-minor | string draw (column, row, colour) | W | CombatChooser, CotabIntroScreen.DrawCredits, Chrome; oracle | root:575d | CHANGED-layout | small variant | 53 → 55 instructions (+2 / −0), calls +2 (2 to Curse-only routines) | W | cited in C# / tests |
| root:4bd3 | — | 46 | root:50ae | CHANGED-minor | see `combat-menu.md` The combat screen (Client) | W | EclMemory.TypeDelayMs, EncounterHost, CotabLoadResult.Ds4FD7 | root:57ec | CHANGED-logic | small variant | 45 → 46 instructions (+2 / −1) | W | cited in C# / tests |
| root:4c4e | — | 19 | root:5124 | SAME | text window helper (typing state) | W | PoR port (same code) | root:5863 | CHANGED-minor | reuse |  | W | cited in C# / tests |
| root:4c88 | — | 240 | root:5178 | CHANGED-logic | text window (typing, paging) | W | CotabEndText, ICotabTempleCalls, CotabProgram.PagePrompt; oracle | root:58b9 | CHANGED-logic | variant | 248 → 240 instructions (+3 / −11), calls +6 (6 to Curse-only routines) −4 | W | cited in C# / tests |
| root:4f01 | — | 302 | root:53f6 | CHANGED-logic med | line input (INPUTSTR, names) | W | ExploreScreen.DrawTypedLine, PartyMenuScreen; oracle + test | root:5b48 | CHANGED-logic med | variant | 171 → 302 instructions (+131 / −0), 15 new branches, calls +10 −1 | W | cited in C# / tests |
| root:51fa | — | 104 | root:5587 | CHANGED-logic med | number input (INPUTNUM) | W | ClientPlayer.InputNumber (EclVm INPUTNUM); the +2 instructions are an extra argument to the line input — numb… | root:5d8a | CHANGED-logic med | variant | 62 → 104 instructions (+45 / −3), 6 new branches, calls +1 | W | cited in C# / tests |
| root:531e | — | 61 | root:561a | CHANGED-logic med | row-24 key prompt | W | CotabEndKey, CotabSaveGame.HasRoom | root:5e1d | CHANGED-logic med | variant | 40 → 61 instructions (+21 / −0), 3 new branches, calls +2 (1 to Curse-only routines) | W | cited in C# / tests |
| root:539d | — | 56 | root:5668 | SAME | GetTime (hundredths) | W | oracle | root:5e6b | CHANGED-minor | reuse |  | W | cited in C# / tests |
| root:5417 | — | 76 | root:56e2 | CHANGED-logic med | clears the whole screen (`view3d.md` "Text helpers", read s60; machine level) | — |  | root:5ee4 | CHANGED-logic med | not ported (N) | 95 → 76 instructions (+15 / −34), 1 new branch, calls +5 (5 to Curse-only routines) −6 | N | Curse partner N |
| root:54b0 | — | 50 | root:579f | SAME | bottom-line message for game speed × 225 ms | W | CotabClassChange, CotabClassChange.Change, CotabTraining; oracle | root:5f9d | SAME | reuse |  | W | cited in C# / tests |
| root:550a | — | 11 | root:57f9 | CHANGED-minor med | game-speed delay | W | CampScreens, CampScreens.ScribeMessage, RestUi; oracle + test | root:5ff7 | CHANGED-logic `low` | small variant | 10 → 11 instructions (+2 / −1) | W | cited in C# / tests |
| root:5524 | — | 196 | root:580e | CHANGED-logic `low` | box blank after a pick | W | PoR port (same code) | root:600e | CHANGED-logic `low` | variant | 190 → 196 instructions (+83 / −77), 4 new branches, calls +2 (2 to Curse-only routines) −1 | W | cited in C# / tests |
| root:56f7 | — | 16 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:5715 | — | 24 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:5754 | — | 33 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:578d | — | 14 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:57a2 | — | 28 | tpov_00ed:10cc | SAME `low` | Str of a byte | W | SpellLists | tpov_0151:0eba | SAME `low` | reuse |  | W | cited in C# / tests |
| root:57e0 | — | 28 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:5822 | — | 4 | root:59bd | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | root:61dc | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |
| root:5827 | — | 46 | root:5a61 | SAME |  | W | TextWindow glyph drawing with the imported font (Chrome.InverseLit colours; DOSBox-X compares, cotab-frame.md… | root:6282 | SAME | reuse | data / strings moved (1) | W | cited in C# / tests |
| root:5887 | — | 127 | root:5ac1 | SAME |  | W | runs only in Tandy mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — Tandy glyph draw — Tandy… | root:62e2 | SAME | reuse | data / strings moved (4) | W | W by the s149 rule: runs only in EGA / Tandy mode (lane U1, s176); the engine draws VGA (VgaDraw): the Tandy glyph write |
| root:5996 | — | 42 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |

#### GAME.EXE segment 05A0 (root:5a00…): sound & graphics, files & saves (7 routines: SAME 0, CHANGED 2, NEW 5)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:5a00 | — | 9 | root:5bd0 | CHANGED-logic `low` | frees a picture buffer (FreeMem, size rounded up to a multiple of 8; read s151) | — |  | — |  | not ported (N) | 12 → 9 instructions (+4 / −7), 1 new branch, calls +2 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| root:5a1b | — | 8 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:5a31 | — | 33 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:5a98 | — | 7 | root:5bf0 | CHANGED-logic `low` | allocates a picture buffer (GetMem, size rounded up to a multiple of 8; read s151) | — |  | — |  | not ported (N) | 12 → 7 instructions (+3 / −8), 1 new branch, calls +1 −1 | W | cited in C# / tests |
| root:5acc | — | 71 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:5b8f | — | 43 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:5bf9 | — | 4 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |

#### GAME.EXE segment 05C0 (root:5c00…): sound & graphics (2 routines: SAME 0, CHANGED 0, NEW 2)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:5c00 | — | 13 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:5c22 | — | 4 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |

#### GAME.EXE segment 05C3 (root:5c30…): files & saves (19 routines: SAME 7, CHANGED 9, NEW 3)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:5c30 | — | 11 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:5c50 | — | 9 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:5c67 | — | 31 | root:5c10 | CHANGED-logic med | puts one character at a text cell with a colour (writes the 16-byte call block DS:4FE4 an… | — |  | root:6400 | CHANGED-logic med | not ported (N) | 39 → 31 instructions (+0 / −8) | N | Curse partner N |
| root:5cbc | — | 44 | root:5c7c | SAME | writes a string at a text cell, one 0x5C10 call per character, column + 1 each (read s151) | — |  | root:646e | SAME | not ported (N) |  | N | Curse partner N |
| root:5d2c | — | 16 | root:5cec | CHANGED-layout | draws the block character 0xDB at a text cell through 0x5C10 (read s151) | — |  | root:64de | CHANGED-minor | not ported (N) | same code, 1 text | N | Curse partner N |
| root:5d4a | — | 48 | root:5d0a | CHANGED-layout | one-line message on the bottom text row (0x18): 40-character string, wait for a key (0x68… | — |  | root:64fe | CHANGED-layout | not ported (N) | same code, 2 text | N | Curse partner N |
| root:5da4 | — | 37 | root:5d64 | SAME |  | W | CotabRosterFiles.Erase with CotabSaveGame ErasedFiles (Program.cs, Load and Save; tpov_00a1:0c90 / :0dfc) — e… | root:6558 | SAME | reuse | data / strings moved (3) | W | cited in C# / tests |
| root:5df3 | — | 49 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:5e82 | — | 32 | root:5dd8 | SAME | the disk check at start-up (`start-menu.md` 1, N) | — |  | root:65cc | SAME | not ported (N) | data / strings moved (3) | N | Curse partner N |
| root:5ed3 | — | 47 | root:5e29 | CHANGED-minor | file-name builder: a 2-character string plus a suffix, copied to a 40-character name thro… | — |  | root:661d | CHANGED-minor | not ported (N) | 49 → 47 instructions (+0 / −2), calls +1 (1 to Curse-only routines) −1 | N | Curse partner N |
| root:5f66 | — | 224 | root:5eb7 | CHANGED-logic |  | W | PartyMenuFlow, CotabTextCatalog; test | root:66b0 | CHANGED-logic med | variant | 219 → 224 instructions (+7 / −2), 2 new branches, calls +1 (1 to Curse-only routines) | N | the game-file check (a missing-file message with an install hint): platform, the import refuses a folder without the file; its answer is PodStartUp's seam |
| root:618e | — | 33 | root:60d1 | SAME | see `ecl-format.md` Other handlers read in the program (2026-11-17) | — |  | root:6931 | SAME | not ported (N) | data / strings moved (1) | W | cited in C# / tests |
| root:61d8 | — | 82 | root:611b | SAME | the program's file name (`start-menu.md` 5, `PorRoster.DosStem`; PoR 0x8376) | — |  | root:697b | SAME | not ported (N) |  | N | Curse partner N |
| root:62a7 | — | 91 | root:61ea | CHANGED-constants | see `start-menu.md` 7. Open `low` | — |  | root:6a4a | CHANGED-constants | not ported (N) | same code, 1 array base not in the data map | W | cited in C# / tests |
| root:6391 | — | 89 | root:62d4 | CHANGED-logic med | run-length unpack of a DAX block (count byte 0..0x7E: copy count + 1 literal bytes; negat… | — |  | root:6b34 | CHANGED-logic | not ported (N) | 83 → 89 instructions (+27 / −21), calls +3 −1 | N | Curse partner N |
| root:6451 | — | 99 | root:6390 | CHANGED-logic | DAX file set-up: joins two 20-character names, tests each with 0x5EB7 against the table D… | — |  | root:6bf0 | CHANGED-logic | not ported (N) | 109 → 99 instructions (+2 / −12) | N | Curse partner N |
| root:652a | — | 12 | root:6483 | SAME | closes two files (0xA82B twice; read s151; called by 0x8736 only) | — |  | root:6ce3 | CHANGED-minor | not ported (N) |  | N | Curse partner N |
| root:6545 | — | 188 | root:64a8 | CHANGED-logic med | DAX block read: finds the block id in the file's directory, allocates (0x5BF0), reads and… | — |  | root:6d00 | CHANGED-logic | not ported (N) | 235 → 188 instructions (+19 / −66), calls +5 (4 to Curse-only routines) −12 | N | Curse partner N |
| root:66f7 | — | 4 | root:66fa | SAME `low` | empty routine (unit init or empty handler) | — |  | root:6edb | CHANGED-minor `low` | not ported (N) |  | N | Curse partner N |

#### GAME.EXE segment 0670 (root:6700…): files & saves (12 routines: SAME 1, CHANGED 3, NEW 8)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:6700 | — | 16 | — | NEW |  |  |  | root:6ef0 | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| root:6735 | — | 61 | — | NEW |  |  |  | root:6fcb | CHANGED-logic | SotSB variant |  | W | cited in C# / tests |
| root:67e8 | — | 44 | — | NEW |  |  |  | root:7083 | CHANGED-minor | SotSB variant |  | W | cited in C# / tests |
| root:6887 | — | 82 | root:6812 | CHANGED-logic `low` | keys while busy (toggles) | W | PartyMenuScreen; oracle + test | root:7133 | CHANGED-logic med | variant | 115 → 82 instructions (+31 / −64), 8 new branches, calls +6 (5 to Curse-only routines) −9 | W | cited in C# / tests |
| root:6977 | — | 65 | — | NEW |  |  |  | root:7299 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| root:6a11 | — | 12 | root:6952 | CHANGED-minor | key flush | W | CotabIntro; oracle + test | root:733f | SAME | small variant | 13 → 12 instructions (+0 / −1), calls +1 −1 | W | cited in C# / tests |
| root:6a2e | — | 13 | root:696e | CHANGED-minor | key poll (no action) | W | PoR port (same code) | root:735c | SAME | small variant | 12 → 13 instructions (+1 / −0), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| root:6a47 | — | 21 | — | NEW |  |  |  | root:7375 | SAME | SotSB variant |  | N | device retry loop through DS:C59B with a beep, no direct caller (lanes M3 / U2) |
| root:6a7f | — | 41 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:6aed | — | 48 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:6b69 | — | 4 | root:6988 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | root:73ad | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |
| root:6b6e | — | 11 | — | NEW |  |  |  | root:73b4 | SAME | SotSB variant |  | W | cited in C# / tests |

#### GAME.EXE segment 06B9 (root:6b90…): sound & graphics (5 routines: SAME 0, CHANGED 1, NEW 4)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:6b90 | — | 12 | — | NEW |  |  |  | tpov_004b:0000 | SAME | SotSB variant |  | W | cited in C# / tests |
| root:6baf | — | 52 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:6c46 | — | 16 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:6c66 | — | 16 | root:6a64 | CHANGED-logic `low` | sound suspend / resume (timer uninstall and reinstall) | W | ClientAudio.SetDevice runs PcSoundPlayer.StartUp (Cotab13: install stays) + CotabSoundTests oracle; Xvfb s150… | — |  | variant | 20 → 16 instructions (+6 / −10), calls +1 (1 to Curse-only routines) −3 | W | cited in C# / tests |
| root:6c88 | — | 4 | — | NEW |  |  |  | root:7f3b | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |

#### GAME.EXE segment 06C9 (root:6c90…): sound & graphics (7 routines: SAME 0, CHANGED 1, NEW 6)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:6c90 | — | 88 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:6d5c | — | 4 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:6d61 | — | 4 | — | NEW |  |  |  | root:b750 | CHANGED-minor `low` | SotSB variant |  | W | cited in C# / tests |
| root:6d66 | — | 19 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:6d85 | — | 6 | root:6a8f | CHANGED-logic `low` | empty routine (unit init or empty handler) | N | sound unit init only points DS:4FAC at the exit countdown CS:011E, which only copy protection uses (cmd 15, n… | — |  | not ported (N) | 11 → 6 instructions (+1 / −6) | W | cited in C# / tests |
| root:6d8f | — | 5 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| root:6d97 | — | 22 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |

#### GAME.EXE segment 06DD (root:6dd0…): menus, party & creation (9 routines: SAME 0, CHANGED 0, NEW 9)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:6dd0 | — | 19 | — | NEW |  |  |  | root:73d0 | CHANGED-minor | SotSB variant |  | N | mouse unit (INT 33h; lane U2, s176): platform, the Client's own mouse input replaces it: detect |
| root:6e00 | — | 14 | — | NEW |  |  |  | root:7402 | CHANGED-minor | SotSB variant |  | W | cited in C# / tests |
| root:6e21 | — | 14 | — | NEW |  |  |  | root:7425 | CHANGED-minor | SotSB variant |  | N | mouse unit (INT 33h; lane U2, s176): platform, the Client's own mouse input replaces it: hide |
| root:6e42 | — | 32 | — | NEW |  |  |  | root:7448 | CHANGED-minor | SotSB variant |  | W | cited in C# / tests |
| root:6e99 | — | 23 | — | NEW |  |  |  | root:74a1 | CHANGED-minor | SotSB variant |  | N | mouse unit (INT 33h; lane U2, s176): platform, the Client's own mouse input replaces it: set position |
| root:6ed7 | — | 24 | — | NEW |  |  |  | root:74e1 | CHANGED-minor | SotSB variant |  | N | mouse unit (INT 33h; lane U2, s176): platform, the Client's own mouse input replaces it: cursor shape |
| root:6f16 | — | 14 | — | NEW |  |  |  | root:7522 | CHANGED-minor | SotSB variant |  | N | mouse unit (INT 33h; lane U2, s176): platform, the Client's own mouse input replaces it: software reset |
| root:6f37 | — | 214 | — | NEW |  |  |  | root:7545 | CHANGED-logic med | SotSB variant |  | N | mouse unit (INT 33h; lane U2, s176): platform, the Client's own mouse input replaces it: pointer offset to an arrow key |
| root:7150 | — | 4 | — | NEW |  |  |  | root:7778 | CHANGED-minor `low` | SotSB variant |  | N | mouse unit (INT 33h; lane U2, s176): platform, the Client's own mouse input replaces it: empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### GAME.EXE segment 0716 (root:7160…): menus, party & creation (6 routines: SAME 0, CHANGED 0, NEW 6)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:7160 | — | 30 | — | NEW |  |  |  | root:7780 | SAME | SotSB variant |  | N | joystick unit (port 0x201; lane U2, s176): platform, the Client's own pad input replaces it: calibration init |
| root:719b | — | 82 | — | NEW |  |  |  | root:77bb | CHANGED-constants | SotSB variant |  | N | joystick unit (port 0x201; lane U2, s176): platform, the Client's own pad input replaces it: stick to direction |
| root:7267 | — | 57 | — | NEW |  |  |  | root:7887 | CHANGED-logic | SotSB variant |  | N | joystick unit (port 0x201; lane U2, s176): platform, the Client's own pad input replaces it: button test |
| root:72ed | — | 34 | — | NEW |  |  |  | root:7910 | CHANGED-minor | SotSB variant |  | N | joystick unit (port 0x201; lane U2, s176): platform, the Client's own pad input replaces it: buttons and direction |
| root:7337 | — | 4 | — | NEW |  |  |  | root:7d8d | CHANGED-minor `low` | SotSB variant |  | N | joystick unit (port 0x201; lane U2, s176): platform, the Client's own pad input replaces it: empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |
| root:733c | — | 81 | — | NEW |  |  |  | root:7d94 | SAME | SotSB variant |  | N | joystick unit (port 0x201; lane U2, s176): platform, the Client's own pad input replaces it: port read |

#### GAME.EXE segment 073F (root:73f0…): unplaced (1 routines: SAME 0, CHANGED 1, NEW 0)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:73f0 | — | 13 | root:8110 | CHANGED-layout |  | W | CotabTitle.IsDebugWord | root:b770 | CHANGED-minor `low` | reuse + PoD layout | same code, 1 text | W | cited in C# / tests |

#### GAME.EXE segment 0741 (root:7410…): library (19 routines: SAME 16, CHANGED 1, NEW 2)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:7410 | — | 23 | root:83f0 | SAME | Turbo Pascal run-time / library | — |  | root:b790 | CHANGED-minor | library | data / strings moved (4) | — |  |
| root:743e | — | 45 | root:841e | SAME | Turbo Pascal run-time / library | — |  | root:b7c0 | CHANGED-constants | library | data / strings moved (7) | — |  |
| root:74a7 | — | 31 | root:8487 | SAME | Turbo Pascal run-time / library | — |  | root:b829 | SAME | library |  | — |  |
| root:74f5 | — | 30 | root:84d5 | SAME | Turbo Pascal run-time / library | — |  | root:b877 | SAME | library | data / strings moved (6) | — |  |
| root:7553 | — | 23 | root:8533 | SAME | Turbo Pascal run-time / library | — |  | root:b8d5 | SAME | library | data / strings moved (4) | — |  |
| root:76ac | — | 14 | root:868c | SAME | Turbo Pascal run-time / library | — |  | root:ba2e | CHANGED-minor med | library | data / strings moved (1) | — |  |
| root:76cf | — | 4 | root:86af | SAME | Turbo Pascal run-time / library | — |  | root:ba4e | SAME | library |  | — |  |
| root:76d7 | — | 20 | — | NEW |  |  |  | root:ba56 | SAME | library |  | — |  |
| root:7704 | — | 4 | — | NEW |  |  |  | root:ba83 | SAME | library |  | — | cited in a spec only |
| root:770b | — | 8 | root:86eb | SAME med | Turbo Pascal run-time / library | — |  | root:ba8a | SAME med | library | data / strings moved (1) | — |  |
| root:771d | — | 14 | root:86fd | SAME | Turbo Pascal run-time / library | — |  | root:ba9c | SAME | library | data / strings moved (3) | — |  |
| root:773f | — | 13 | root:871f | SAME | Turbo Pascal run-time / library | — |  | root:babe | CHANGED-constants | library |  | — |  |
| root:77a2 | — | 76 | root:8782 | CHANGED-layout | Turbo Pascal run-time / library | — |  | root:bb21 | CHANGED-layout | library | same code, 1 text | — |  |
| root:7885 | — | 3 | root:8865 | SAME | Turbo Pascal run-time / library | — |  | root:bc04 | SAME | library |  | — |  |
| root:788c | — | 43 | root:886c | SAME | Turbo Pascal run-time / library | — |  | root:bc0b | SAME | library | data / strings moved (5) | — |  |
| root:78e5 | — | 14 | root:88c5 | SAME | Turbo Pascal run-time / library | — |  | root:bc64 | SAME | library | data / strings moved (4) | — |  |
| root:7906 | — | 3 | root:88e6 | SAME | Turbo Pascal run-time / library | — |  | root:bc85 | SAME | library |  | — |  |
| root:790d | — | 3 | root:88ed | SAME | Turbo Pascal run-time / library | — |  | root:bc8c | SAME | library |  | — |  |
| root:7a19 | — | 10 | root:89f9 | SAME | Turbo Pascal run-time / library | — |  | root:bd98 | SAME | library |  | — |  |

#### GAME.EXE segment 07A3 (root:7a30…): library (14 routines: SAME 14, CHANGED 0, NEW 0)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:7a3b | — | 40 | root:813b | SAME | Turbo Pascal run-time / library | — |  | root:bdbb | SAME | library |  | — |  |
| root:7a78 | — | 26 | root:8178 | SAME | Turbo Pascal run-time / library | — |  | root:bdf8 | SAME | library |  | — |  |
| root:7a9c | — | 18 | root:819c | SAME | Turbo Pascal run-time / library | — |  | root:be1c | SAME | library |  | — |  |
| root:7abe | — | 9 | root:81be | SAME | Turbo Pascal run-time / library | — |  | root:be3e | SAME | library |  | — |  |
| root:7ad2 | — | 19 | root:81d2 | SAME | Turbo Pascal run-time / library | — |  | root:be52 | SAME | library |  | — |  |
| root:7af7 | — | 10 | root:81f7 | SAME | Turbo Pascal run-time / library | — |  | root:be77 | SAME | library |  | — |  |
| root:7b0e | — | 12 | root:820e | SAME |  | — |  | root:be8e | SAME | library |  | — |  |
| root:7b27 | — | 13 | root:8227 | SAME |  | — |  | root:bea7 | SAME | library |  | — |  |
| root:7b42 | — | 33 | root:8242 | SAME |  | — |  | root:bec2 | SAME | library |  | — |  |
| root:7b80 | — | 13 | root:8280 | SAME |  | — |  | root:bf00 | SAME | library |  | — |  |
| root:7b9a | — | 21 | root:829a | SAME |  | — |  | root:bf1a | SAME | library | data / strings moved (1) | — |  |
| root:7bbd | — | 106 | root:82bd | SAME |  | — |  | root:bf3d | SAME | library |  | — |  |
| root:7c86 | — | 37 | root:8386 | SAME |  | — |  | root:c006 | SAME | library |  | — |  |
| root:7cd8 | — | 10 | root:83d8 | SAME |  | — |  | root:c058 | SAME | library |  | — |  |

#### GAME.EXE segment 07CF (root:7cf0…): library (22 routines: SAME 20, CHANGED 2, NEW 0)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:7cf0 | — | 6 | root:8a10 | SAME | Turbo Pascal run-time / library | — |  | root:c070 | CHANGED-minor med | library |  | — |  |
| root:7d02 | — | 85 | root:8a22 | CHANGED-layout | Turbo Pascal run-time / library | — |  | root:c084 | CHANGED-logic med | library | same code, 2 text | — |  |
| root:7dd9 | — | 7 | root:8af9 | SAME | Turbo Pascal run-time / library | — |  | root:c13e | SAME | library |  | — |  |
| root:7de5 | — | 31 | root:8b05 | SAME | Turbo Pascal run-time / library | — |  | root:c14a | SAME | library | data / strings moved (1) | — |  |
| root:7e20 | — | 48 | root:8b40 | CHANGED-layout | Turbo Pascal run-time / library | — |  | root:c185 | CHANGED-layout | library | same code, 2 text | — |  |
| root:7e78 | — | 14 | root:8b98 | SAME | Turbo Pascal run-time / library | — |  | root:c1dd | SAME | library |  | — |  |
| root:7e93 | — | 28 | root:8bb3 | SAME | Turbo Pascal run-time / library | — |  | root:c20b | CHANGED-logic med | library | data / strings moved (12) | — |  |
| root:7ee2 | — | 4 | root:8c02 | SAME `low` | Turbo Pascal run-time / library | — |  | root:c263 | SAME `low` | library | data / strings moved (2) | — |  |
| root:7f05 | — | 22 | root:8c25 | SAME | Turbo Pascal run-time / library | — |  | root:c286 | SAME | library | data / strings moved (6) | — |  |
| root:7f3e | — | 6 | root:8c5e | SAME | Turbo Pascal run-time / library | — |  | root:c2bf | SAME | library |  | — |  |
| root:7f4b | — | 6 | root:8c6b | SAME | Turbo Pascal run-time / library | — |  | root:c2cc | SAME | library |  | — |  |
| root:7fd6 | — | 42 | root:8cf6 | SAME | Turbo Pascal run-time / library | — |  | root:c357 | SAME | library | data / strings moved (1) | — |  |
| root:8028 | — | 64 | root:8d48 | SAME | Turbo Pascal run-time / library | — |  | root:c3a9 | SAME | library | data / strings moved (8) | — |  |
| root:80d9 | — | 30 | root:8df9 | SAME | Turbo Pascal run-time / library | — |  | root:c45a | SAME | library | data / strings moved (10) | — |  |
| root:8125 | — | 20 | root:8e45 | SAME | Turbo Pascal run-time / library | — |  | root:c4a6 | SAME | library |  | — |  |
| root:815b | — | 19 | root:8e7b | SAME | Turbo Pascal run-time / library | — |  | root:c4dc | SAME | library |  | — |  |
| root:818e | — | 32 | root:8eae | SAME | Turbo Pascal run-time / library | — |  | root:c50f | SAME | library | data / strings moved (1) | — |  |
| root:81d6 | — | 14 | root:8ef6 | SAME | Turbo Pascal run-time / library | — |  | root:c557 | SAME | library | data / strings moved (2) | — |  |
| root:81f6 | — | 5 | root:8f16 | SAME | Turbo Pascal run-time / library | — |  | root:c577 | SAME | library |  | — |  |
| root:8202 | — | 20 | root:8f22 | SAME | Turbo Pascal run-time / library | — |  | root:c583 | CHANGED-logic med | library |  | — |  |
| root:8228 | — | 10 | root:8f48 | SAME med | Turbo Pascal run-time / library | — |  | root:c5a1 | SAME med | library | data / strings moved (4) | — |  |
| root:8243 | — | 5 | root:8f63 | SAME | Turbo Pascal run-time / library | — |  | root:c5bc | SAME | library |  | — |  |

#### GAME.EXE segment 0825 (root:8250…): library, unplaced (117 routines: SAME 105, CHANGED 9, NEW 3)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| root:8250 | — | 74 | root:8f70 | SAME | Turbo Pascal run-time / library | — |  | root:c5d0 | CHANGED-logic | library | data / strings moved (14) | — |  |
| root:8332 | — | 80 | root:9052 | CHANGED-layout | Turbo Pascal run-time / library | — |  | root:c6a1 | CHANGED-minor | library | same code, 2 text | — |  |
| root:8339 | — | 79 | root:9059 | CHANGED-layout | Turbo Pascal run-time / library | — |  | root:c6a8 | CHANGED-minor | library | same code, 2 text | — |  |
| root:83f5 | — | 7 | root:9115 | SAME | Turbo Pascal run-time / library | — |  | root:c764 | SAME | library |  | — |  |
| root:8403 | — | 11 | root:9123 | SAME | Turbo Pascal run-time / library | — |  | root:c772 | SAME | library |  | — |  |
| root:840f | — | 8 | root:912f | SAME | Turbo Pascal run-time / library | — |  | root:c77e | SAME | library |  | — |  |
| root:841d | — | 4 | root:913d | SAME | Turbo Pascal run-time / library | — |  | root:c78c | SAME | library |  | — |  |
| root:8424 | — | 6 | root:9144 | SAME | Turbo Pascal run-time / library | — |  | root:c793 | SAME | library |  | — |  |
| root:842f | — | 4 | root:914f | SAME | Turbo Pascal run-time / library | — |  | root:c79e | SAME | library |  | — |  |
| root:8437 | — | 4 | root:9157 | SAME | Turbo Pascal run-time / library | — |  | root:c7a6 | SAME | library |  | — |  |
| root:848f | — | 9 | root:91af | SAME | Turbo Pascal run-time / library | — |  | root:c8f9 | CHANGED-logic `low` | library |  | — |  |
| root:84a4 | — | 11 | root:91c4 | SAME | Turbo Pascal run-time / library | — |  | root:c911 | CHANGED-logic `low` | library |  | — |  |
| root:84ec | — | 20 | root:9248 | CHANGED-minor | Turbo Pascal run-time / library | — |  | — |  | library | 18 → 20 instructions (+2 / −0) | — |  |
| root:8508 | — | 20 | — | NEW |  |  |  | — |  | library |  | — |  |
| root:8558 | — | 88 | root:9278 | SAME | Turbo Pascal run-time / library | — |  | — |  | library | data / strings moved (11) | — |  |
| root:8623 | — | 42 | root:9343 | SAME | Turbo Pascal run-time / library | — |  | — |  | library | data / strings moved (5) | — |  |
| root:8682 | — | 45 | root:93a2 | SAME | Turbo Pascal run-time / library | — |  | — |  | library | data / strings moved (4) | — |  |
| root:86e1 | — | 8 | root:9401 | SAME | Turbo Pascal run-time / library | — |  | — |  | library |  | — |  |
| root:86f2 | — | 37 | root:9465 | CHANGED-constants | Turbo Pascal run-time / library | — |  | root:d4d1 | CHANGED-constants | library | same code, 1 constant | — |  |
| root:8762 | — | 2 | root:94d5 | SAME `low` | Turbo Pascal run-time / library | — |  | — |  | library |  | — |  |
| root:8767 | — | 2 | root:94da | SAME `low` | Turbo Pascal run-time / library | — |  | — |  | library |  | — |  |
| root:876f | — | 28 | root:94e2 | SAME | Turbo Pascal run-time / library | — |  | root:d541 | CHANGED-logic med | library | data / strings moved (1) | — |  |
| root:87bc | — | 21 | root:952f | SAME | Turbo Pascal run-time / library | — |  | root:d59a | CHANGED-logic med | library | data / strings moved (1) | — |  |
| root:87f8 | — | 11 | root:956b | SAME med | Turbo Pascal run-time / library | — |  | root:d5d5 | SAME med | library | data / strings moved (1) | — |  |
| root:888b | — | 40 | — | NEW |  |  |  | — |  | library |  | — |  |
| root:8973 | — | 10 | root:96e6 | SAME med | Turbo Pascal run-time / library | — |  | root:d750 | SAME med | library | data / strings moved (2) | — |  |
| root:8997 | — | 14 | root:970a | SAME | Turbo Pascal run-time / library | — |  | root:d774 | SAME | library |  | — |  |
| root:89b3 | — | 10 | root:9726 | SAME med | Turbo Pascal run-time / library | — |  | root:d790 | SAME med | library | data / strings moved (2) | — |  |
| root:89d7 | — | 7 | root:974a | SAME | Turbo Pascal run-time / library | — |  | root:d7b4 | SAME | library |  | — |  |
| root:89e6 | — | 24 | root:9759 | SAME | Turbo Pascal run-time / library | — |  | root:d7c3 | SAME | library | data / strings moved (1) | — |  |
| root:8a17 | — | 23 | root:978a | SAME | Turbo Pascal run-time / library | — |  | root:d7f4 | CHANGED-logic med | library |  | — |  |
| root:8a45 | — | 17 | root:97b8 | SAME | Turbo Pascal run-time / library | — |  | root:d81d | CHANGED-logic `low` | library |  | — |  |
| root:8a69 | — | 6 | root:97dc | SAME | Turbo Pascal run-time / library | — |  | — |  | library |  | — |  |
| root:8a76 | — | 12 | root:97e9 | SAME | Turbo Pascal run-time / library | — |  | root:d83c | CHANGED-logic med | library | data / strings moved (2) | — |  |
| root:8a93 | — | 17 | root:9806 | SAME | Turbo Pascal run-time / library | — |  | root:d862 | CHANGED-logic med | library |  | — |  |
| root:8ab2 | — | 20 | root:9825 | SAME | Turbo Pascal run-time / library | — |  | root:d880 | CHANGED-logic med | library |  | — |  |
| root:8adc | — | 29 | root:984f | SAME | Turbo Pascal run-time / library | — |  | root:d8ad | SAME | library |  | — |  |
| root:8b14 | — | 32 | root:9887 | SAME | Turbo Pascal run-time / library | — |  | root:d8e5 | SAME | library |  | — |  |
| root:8b52 | — | 42 | root:98c5 | SAME | Turbo Pascal run-time / library | — |  | root:d923 | SAME | library | data / strings moved (1) | — |  |
| root:8baa | — | 34 | root:991d | SAME | Turbo Pascal run-time / library | — |  | root:d97b | SAME | library |  | — |  |
| root:8bf3 | — | 9 | root:9966 | SAME | Turbo Pascal run-time / library | — |  | root:c82d | SAME | library |  | — |  |
| root:8c0f | — | 16 | root:9982 | SAME | Turbo Pascal run-time / library | — |  | root:c849 | SAME | library |  | — |  |
| root:8c2a | — | 55 | root:999d | SAME | Turbo Pascal run-time / library | — |  | root:c864 | SAME | library |  | — |  |
| root:8ca4 | — | 6 | — | NEW |  |  |  | root:c8de | SAME | library |  | — |  |
| root:8cb0 | — | 7 | root:9a23 | SAME med | Turbo Pascal run-time / library | — |  | — |  | library |  | — |  |
| root:8cbf | — | 12 | root:9a32 | SAME | Turbo Pascal run-time / library | — |  | root:cbfa | SAME | library |  | — |  |
| root:8cd9 | — | 16 | root:9a4c | SAME | Turbo Pascal run-time / library | — |  | root:cc14 | SAME | library |  | — |  |
| root:8d0b | — | 29 | root:9a7e | SAME | Turbo Pascal run-time / library | — |  | root:cc46 | SAME | library |  | — |  |
| root:8d4c | — | 19 | root:9abf | SAME | Turbo Pascal run-time / library | — |  | root:cc87 | SAME | library |  | — |  |
| root:8d78 | — | 39 | root:9aeb | SAME |  | — |  | root:ccb3 | SAME | library |  | — |  |
| root:8dc4 | — | 20 | root:9b37 | SAME | Turbo Pascal run-time / library | — |  | root:ccff | SAME | library |  | — |  |
| root:8def | — | 8 | root:9b62 | SAME | Turbo Pascal run-time / library | — |  | root:cd2a | SAME | library |  | — |  |
| root:8e1c | — | 43 | root:9b8f | SAME | Turbo Pascal run-time / library | — |  | root:cd57 | CHANGED-layout | library |  | — |  |
| root:8e70 | — | 43 | root:9be3 | SAME | Turbo Pascal run-time / library | — |  | root:cdab | CHANGED-layout | library |  | — |  |
| root:8ec6 | — | 18 | root:9c39 | SAME | Turbo Pascal run-time / library | — |  | root:ce01 | SAME | library |  | — |  |
| root:8ef0 | — | 7 | root:9c63 | SAME med |  | — |  | root:ce2b | SAME med | library |  | — |  |
| root:8f20 | — | 21 | root:9c93 | SAME |  | — |  | root:ce5b | SAME | library |  | — |  |
| root:8f74 | — | 13 | root:9ce7 | SAME | Turbo Pascal run-time / library | — |  | root:ceaf | SAME | library |  | — |  |
| root:9020 | — | 1 | root:9d93 | SAME `low` |  | — |  | — |  | library |  | — |  |
| root:9024 | — | 101 | root:9d97 | SAME | called from root:a0e7, a1d3, a1e6, a50b (xrefs s151): a called routine without a frame pr… | — |  | — |  | inner entry |  | — | run-time library inner entry (Curse partner root:9d97, library) |
| root:90e7 | — | 123 | root:9e5a | SAME | Turbo Pascal run-time / library | — |  | root:d022 | SAME | library |  | — |  |
| root:91ec | — | 75 | root:9f5f | SAME | Turbo Pascal run-time / library | — |  | root:d127 | SAME | library |  | — |  |
| root:9263 | — | 15 | root:9fd6 | SAME |  | — |  | — |  | library |  | — |  |
| root:927a | — | 10 | root:9fed | SAME | jumped to and called from root:9fd6 (xrefs s151): an inner entry of that routine | — |  | — |  | inner entry |  | — | run-time library inner entry (Curse partner root:9fed, library) |
| root:928d | — | 30 | root:a000 | SAME | Turbo Pascal run-time / library | — |  | root:d1c8 | SAME | library |  | — |  |
| root:92cc | — | 44 | root:a03f | SAME | Turbo Pascal run-time / library | — |  | root:d207 | SAME | library |  | — |  |
| root:933a | — | 5 | root:a0ad | SAME | Turbo Pascal run-time / library | — |  | root:d275 | SAME | library |  | — |  |
| root:9340 | — | 9 | root:a0b3 | SAME | Turbo Pascal run-time / library | — |  | root:d27b | SAME | library |  | — |  |
| root:934e | — | 2 | root:a0c1 | SAME `low` | Turbo Pascal run-time / library | — |  | root:d289 | SAME `low` | library |  | — |  |
| root:9352 | — | 6 | root:a0c5 | SAME | Turbo Pascal run-time / library | — |  | root:d28d | SAME | library |  | — |  |
| root:9374 | — | 8 | root:a0e7 | SAME med |  | — |  | — |  | library |  | — |  |
| root:937e | — | 8 | root:a0f1 | SAME med |  | — |  | — |  | library |  | — |  |
| root:9388 | — | 8 | root:a0fb | SAME med |  | — |  | — |  | library |  | — |  |
| root:9392 | — | 8 | root:a105 | SAME med |  | — |  | — |  | library |  | — |  |
| root:939c | — | 39 | root:a10f | SAME |  | — |  | — |  | library |  | — |  |
| root:93ed | — | 13 | root:a160 | SAME |  | — |  | — |  | library |  | — |  |
| root:9401 | — | 44 | root:a174 | SAME |  | — |  | — |  | library |  | — |  |
| root:9460 | — | 7 | root:a1d3 | SAME |  | — |  | — |  | library |  | — |  |
| root:9473 | — | 45 | root:a1e6 | CHANGED-constants | jumped to from root:a1d3, called from tpov_00ac:00b8 (xrefs s151) | — |  | — |  | inner entry | same code, 1 constant | — | run-time library inner entry (Curse partner root:a1e6, library) |
| root:964a | — | 98 | root:a3bd | CHANGED-constants |  | — |  | — |  | library | same code, 1 constant | — |  |
| root:9779 | — | 2 | root:a4ec | CHANGED-constants `low` |  | — |  | — |  | library | same code, 1 constant | — |  |
| root:977f | — | 16 | root:a4f2 | SAME | called from root:a1e6 (xrefs s151) | — |  | — |  | inner entry |  | — | run-time library inner entry (Curse partner root:a4f2, library) |
| root:9798 | — | 33 | root:a50b | SAME |  | — |  | — |  | library |  | — |  |
| root:97e7 | — | 10 | root:a55a | SAME | Turbo Pascal run-time / library | — |  | root:d2af | SAME | library |  | — |  |
| root:97fd | — | 13 | root:a570 | SAME |  | — |  | — |  | library |  | — |  |
| root:9836 | — | 22 | root:a5a9 | CHANGED-layout | Turbo Pascal run-time / library | — |  | root:d2fe | CHANGED-layout | library | same code, 1 record field offset | — |  |
| root:986e | — | 5 | root:a5e1 | SAME `low` | Turbo Pascal run-time / library | — |  | root:d336 | SAME `low` | library | data / strings moved (2) | — |  |
| root:987b | — | 37 | root:a5ee | CHANGED-constants | Turbo Pascal run-time / library | — |  | root:d343 | CHANGED-constants | library | same code, 1 constant | — |  |
| root:98f5 | — | 74 | root:a668 | SAME | Turbo Pascal run-time / library | — |  | root:d3bd | SAME | library |  | — |  |
| root:998d | — | 39 | root:a700 | SAME | Turbo Pascal run-time / library | — |  | root:d455 | SAME | library |  | — |  |
| root:99d8 | — | 22 | root:a74b | SAME | Turbo Pascal run-time / library | — |  | root:d4a0 | SAME | library |  | — |  |
| root:9a09 | — | 23 | root:a77c | SAME | Turbo Pascal run-time / library | — |  | root:d9c4 | SAME | library |  | — |  |
| root:9a37 | — | 40 | root:a7aa | SAME | Turbo Pascal run-time / library | — |  | root:d9f2 | SAME | library | data / strings moved (3) | — |  |
| root:9a40 | — | 38 | root:a7b3 | SAME | Turbo Pascal run-time / library | — |  | root:d9fb | SAME | library | data / strings moved (2) | — |  |
| root:9ab8 | — | 13 | root:a82b | SAME | Turbo Pascal run-time / library | — |  | root:da73 | SAME | library | data / strings moved (1) | — |  |
| root:9add | — | 4 | root:a850 | SAME `low` | Turbo Pascal run-time / library | — |  | root:da98 | SAME `low` | library | data / strings moved (1) | — |  |
| root:9af8 | — | 20 | root:a86b | SAME | Turbo Pascal run-time / library | — |  | root:dab3 | SAME | library | data / strings moved (1) | — |  |
| root:9b22 | — | 43 | root:a895 | SAME | Turbo Pascal run-time / library | — |  | root:dadd | SAME | library | data / strings moved (2) | — |  |
| root:9b29 | — | 42 | root:a89c | SAME | Turbo Pascal run-time / library | — |  | root:dae4 | SAME | library | data / strings moved (2) | — |  |
| root:9b8a | — | 19 | root:a8fd | SAME | Turbo Pascal run-time / library | — |  | root:db45 | SAME | library | data / strings moved (1) | — |  |
| root:9bba | — | 9 | root:a92d | SAME | Turbo Pascal run-time / library | — |  | root:db75 | SAME | library |  | — |  |
| root:9bd1 | — | 11 | root:a944 | SAME |  | — |  | root:db8c | SAME | library |  | — |  |
| root:9bec | — | 9 | root:a95f | SAME med | Turbo Pascal run-time / library | — |  | — |  | library |  | — |  |
| root:9c01 | — | 32 | root:a974 | SAME | Turbo Pascal run-time / library | — |  | root:dbbc | SAME | library | data / strings moved (1) | — |  |
| root:9c46 | — | 10 | root:a9b9 | SAME med | Turbo Pascal run-time / library | — |  | root:dc01 | SAME med | library | data / strings moved (1) | — |  |
| root:9c5d | — | 42 | root:a9d0 | SAME | Turbo Pascal run-time / library | — |  | root:dc18 | SAME | library | data / strings moved (1) | — |  |
| root:9cac | — | 16 | root:aa1f | SAME | Turbo Pascal run-time / library | — |  | root:dc67 | SAME | library |  | — |  |
| root:9ccf | — | 7 | root:aa42 | SAME | Turbo Pascal run-time / library | — |  | root:dc8a | SAME | library |  | — |  |
| root:9ce3 | — | 38 | root:aa56 | SAME | Turbo Pascal run-time / library | — |  | root:dc9e | SAME | library | data / strings moved (1) | — |  |
| root:9d39 | — | 24 | root:aaac | SAME | Turbo Pascal run-time / library | — |  | root:dcf4 | SAME | library | data / strings moved (1) | — |  |
| root:9d6b | — | 40 | root:aade | SAME | Turbo Pascal run-time / library | — |  | root:dd26 | SAME | library |  | — |  |
| root:9dbc | — | 27 | root:ab2f | SAME | Turbo Pascal run-time / library | — |  | root:dd77 | SAME | library | data / strings moved (1) | — |  |
| root:9dfd | — | 9 | root:ab70 | SAME | Turbo Pascal run-time / library | — |  | root:ddb8 | SAME | library |  | — |  |
| root:9e12 | — | 9 | root:ab85 | SAME | Turbo Pascal run-time / library | — |  | root:ddcd | SAME | library |  | — |  |
| root:9e27 | — | 17 | root:ab9a | SAME | Turbo Pascal run-time / library | — |  | root:dde2 | SAME | library |  | — |  |
| root:9e42 | — | 9 | root:abb5 | SAME med | Turbo Pascal run-time / library | — |  | root:ddfd | SAME med | library | data / strings moved (1) | — |  |
| root:9e51 | — | 8 | root:abc4 | SAME | Turbo Pascal run-time / library | — |  | root:de0c | SAME | library |  | — |  |

#### Unit tpov_003d, segment 1dc5, GAME.OVR 0x8–0x20D: unplaced, start-up & core (5 routines: SAME 1, CHANGED 2, NEW 2)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_003d:0000 | 0x8 | 43 | tpov_0039:0000 | CHANGED-logic med | introduction wait (time or key, key flush) | W | CotabIntro, CotabIntro.Length | tpov_0047:0000 | CHANGED-logic med | variant | 27 → 43 instructions (+16 / −0), 6 new branches, calls +3 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_003d:007e | 0x86 | 5 | — | NEW |  |  |  | tpov_0047:006f | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| tpov_003d:008e | 0x96 | 49 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_003d:00fc | 0x104 | 115 | tpov_0039:0632 | CHANGED-logic `low` | the introduction: logo, title, credits | W | ClientArt.CotabIntroBlocks, ChoiceRequest.BlankScreen, Program.cs; test | tpov_0047:0571 | CHANGED-logic `low` | variant | 142 → 115 instructions (+49 / −76), 2 new branches, calls +11 (11 to Curse-only routines) −11 | W | cited in C# / tests |
| tpov_003d:0201 | 0x209 | 4 | tpov_0039:0772 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0047:0761 | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |

#### Unit tpov_0040, segment 1de6, GAME.OVR 0x246–0x2F43: VM & explore, spells & effects (61 routines: SAME 6, CHANGED 46, NEW 9)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0040:0000 | 0x246 | 43 | tpov_003c:0050 | CHANGED-logic med | ECL EXIT handler | W | EclVm.DoExit (cotab-ecl.md: PoR's behaviour) + Curse golden traces — ECL EXIT: selected restored, flags clear… | tpov_0050:0000 | CHANGED-logic med | variant | 47 → 43 instructions (+6 / −10), calls +1 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0040:008a | 0x2D0 | 13 | tpov_003c:00eb | SAME | ECL GOTO handler | W | PoR port (same code) | tpov_0050:0096 | CHANGED-minor | reuse | data / strings moved (3) | W | cited in C# / tests |
| tpov_0040:00a7 | 0x2ED | 10 | tpov_003c:0108 | SAME | ECL GOSUB handler | W | PoR port (same code) | tpov_0050:00b5 | CHANGED-minor med | reuse |  | W | cited in C# / tests |
| tpov_0040:00bc | 0x302 | 32 | tpov_003c:011d | CHANGED-logic med | ECL COMPARE handler | W | PoR port (same code) | tpov_0050:00cc | CHANGED-logic med | variant | 50 → 32 instructions (+0 / −18), calls −2 | W | cited in C# / tests |
| tpov_0040:010e | 0x354 | 59 | tpov_003c:019a | CHANGED-logic med | ECL ADD/SUB/DIV/MUL handler | W | EclVm, EclAreaLoopRules.DivRemainderCell; test | tpov_0050:0149 | CHANGED-logic med | variant | 63 → 59 instructions (+9 / −13), calls +2 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0040:01a5 | 0x3EB | 37 | tpov_003c:023d | CHANGED-minor | ECL RANDOM handler | W | PoR port (same code) | tpov_0050:01ec | CHANGED-minor | small variant | 35 → 37 instructions (+2 / −0), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0040:0207 | 0x44D | 32 | tpov_003c:029b | CHANGED-minor | ECL SAVE handler | W | PoR port (same code) | tpov_0050:024a | CHANGED-minor | small variant | 30 → 32 instructions (+2 / −0), calls +2 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0040:0259 | 0x49F | 47 | tpov_003c:02e9 | CHANGED-logic med | ECL LOADCHAR handler | W | EclPartyRules | tpov_0050:0298 | CHANGED-logic med | variant | 73 → 47 instructions (+0 / −26), calls −2 | W | cited in C# / tests |
| tpov_0040:02e3 | 0x529 | 53 | tpov_003c:03c9 | CHANGED-logic med | ECL SETUPMON handler | W | EncounterHost.RequestedDistance; test | tpov_0050:0372 | CHANGED-logic med | variant | 52 → 53 instructions (+10 / −9), calls +1 | W | cited in C# / tests |
| tpov_0040:037c | 0x5C2 | 340 | tpov_003c:0465 | CHANGED-logic med | ECL LOADMON handler | W | EncounterHost.LoadMonster, EncounterHost; test | tpov_0050:040e | CHANGED-logic med | variant | 306 → 340 instructions (+58 / −24), 6 new branches, calls +1 −2 | W | cited in C# / tests |
| tpov_0040:07a0 | 0x9E6 | 21 | tpov_003c:0835 | CHANGED-minor | ECL APPROACH handler | W | test | tpov_0050:0868 | CHANGED-logic med | small variant | 21 → 21 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_0040:07db | 0xA21 | 86 | tpov_003c:0873 | CHANGED-logic med | ECL PICTURE handler | W | EncounterHost.ReadHeadPicture, EncounterHost.PictureCotab; test | tpov_0050:08a8 | CHANGED-logic med | variant | 77 → 86 instructions (+32 / −23), 3 new branches, calls +7 (5 to Curse-only routines) −6 | W | cited in C# / tests |
| tpov_0040:08e8 | 0xB2E | 13 | tpov_0064:1919 | CHANGED-logic `low` | effect handler 79 | W | PoR port (same code) | — |  | variant | 20 → 13 instructions (+3 / −10), calls +3 −2 | W | cited in C# / tests |
| tpov_0040:0903 | 0xB49 | 39 | tpov_003c:095e | CHANGED-logic med | ECL INPUTNUM handler | W | EclVm.Execute InputNum -> ClientPlayer.InputNumber (root:5587(0, 10) then the writer tpov_004c:0d52) — ECL IN… | tpov_0050:09a5 | CHANGED-logic med | variant | 28 → 39 instructions (+12 / −1), calls +3 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0040:0963 | 0xBA9 | 58 | tpov_003c:09a4 | CHANGED-logic med | ECL INPUTSTR handler | W | EclVm.Execute InputStr (extra argument only) — ECL INPUTSTR handler | tpov_0050:09eb | CHANGED-logic med | variant | 51 → 58 instructions (+9 / −2), calls +3 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0040:09e9 | 0xC2F | 77 | tpov_003c:0a1c | CHANGED-logic | ECL PRINT/PRINTCLR handler | W | EclVm.Execute Print/PrintClr (EclMemory.TextWindowCleared, DS:8B80) -> ClientPlayer.Print — ECL PRINT / PRINT… | tpov_0050:0a63 | CHANGED-logic | variant | 69 → 77 instructions (+10 / −2), 2 new branches | W | cited in C# / tests |
| tpov_0040:0aa2 | 0xCE8 | 30 | tpov_003c:0ab8 | CHANGED-logic med | ECL RETURN handler | W | EclVm.Execute Return, profile ReturnOnEmptyStack.Exits (EclProfiles, RETURN OVR 0x13C1 -> EXIT) — ECL RETURN:… | tpov_0050:0aff | CHANGED-logic med | variant | 28 → 30 instructions (+6 / −4) | W | cited in C# / tests |
| tpov_0040:0af9 | 0xD3F | 103 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0040:0be5 | 0xE2B | 12 | tpov_0064:197f | CHANGED-logic `low` |  | W | EffectHandlers | — |  | variant | 8 → 12 instructions (+7 / −3), 1 new branch, calls +1 | W | cited in C# / tests |
| tpov_0040:0c04 | 0xE4A | 30 | tpov_003c:0be7 | CHANGED-logic | ECL NEWECL handler | W | EclVm.Execute NewEcl ($4BF2 = running id before the fetch, EclVm.cs:800) + golden traces — ECL NEWECL: $4BF2… | tpov_0050:0c2c | CHANGED-logic med | variant | 33 → 30 instructions (+1 / −4), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0040:0c58 | 0xE9E | 58 | tpov_003c:0c41 | CHANGED-logic `low` | ECL LOADFILES/LOADPIECES handler | W | EclMemory.EntryLayoutDue, EclMemory.PiecesLoadedInLoop, EclVm.DoLoadFilesCotab; test | — |  | variant | 131 → 58 instructions (+16 / −89), 1 new branch, calls +3 (1 to Curse-only routines) −5 | W | cited in C# / tests |
| tpov_0040:0d0b | 0xF51 | 45 | tpov_003c:0dd0 | CHANGED-minor | ECL AND/OR handler | W | PoR port (same code) | tpov_0050:0ea0 | CHANGED-minor | small variant | 43 → 45 instructions (+2 / −0), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0040:0d7e | 0xFC4 | 39 | tpov_003c:0e3f | CHANGED-minor | ECL GETTABLE handler | W | PoR port (same code) | tpov_0050:0f0f | CHANGED-minor | small variant | 35 → 39 instructions (+4 / −0), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0040:0de4 | 0x102A | 31 | tpov_003c:0e9d | CHANGED-minor | ECL SAVETABLE handler | W | PoR port (same code) | tpov_0050:0f6d | CHANGED-minor | small variant | 29 → 31 instructions (+2 / −0), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0040:0e35 | 0x107B | 157 | tpov_003c:0ee9 | CHANGED-logic | ECL VMENU handler | W | EclVm.Execute VMenu -> ClientPlayer.VerticalMenu (count = operand 3) — ECL VMENU handler | tpov_0050:0fb9 | CHANGED-logic | variant | 151 → 157 instructions (+13 / −7), calls +4 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0040:0fe1 | 0x1227 | 153 | tpov_003c:10b4 | CHANGED-logic `low` | ECL HMENU handler | W | PoR port (same code) | tpov_0050:1183 | CHANGED-logic `low` | variant | 161 → 153 instructions (+35 / −43), 1 new branch, calls +5 (2 to Curse-only routines) −4 | W | cited in C# / tests |
| tpov_0040:114c | 0x1392 | 6 | tpov_0064:21a4 | CHANGED-logic `low` | effect handler 109 | W | PoR port (same code) | — |  | variant | 8 → 6 instructions (+2 / −4), calls +1 −1 | W | cited in C# / tests |
| tpov_0040:115a | 0x13A0 | 60 | tpov_003c:167e | CHANGED-logic `low` | ECL PSURPRISE handler | W | EclVm | tpov_0050:18fc | CHANGED-logic `low` | variant | 55 → 60 instructions (+27 / −22), calls +5 −2 | W | cited in C# / tests |
| tpov_0040:11fd | 0x1443 | 98 | — | NEW |  |  |  | tpov_0050:1a60 | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| tpov_0040:134b | 0x1591 | 57 | tpov_003c:1ae5 | SAME | ECL ONGOTO/ONGOSUB handler | W | PoR port (same code) | tpov_0050:1d85 | SAME | reuse | data / strings moved (5) | W | cited in C# / tests |
| tpov_0040:13e0 | 0x1626 | 139 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0040:1556 | 0x179C | 78 | tpov_003c:1f76 | CHANGED-layout | ECL ROB handler | W | EclPartyRules.Rob, EclVm | tpov_0050:23d1 | CHANGED-logic | reuse + PoD layout | same code, 4 record field offsets | W | cited in C# / tests |
| tpov_0040:1641 | 0x1887 | 24 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0040:1677 | 0x18BD | 25 | tpov_0064:21c9 | CHANGED-logic `low` | effect handler 111 | W | PoR port (same code) | — |  | variant | 15 → 25 instructions (+16 / −6), calls +3 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0040:16b8 | 0x18FE | 59 | tpov_003c:2856 | CHANGED-minor | ECL FINDITEM handler | W | PoR port (same code) | tpov_0050:2cad | CHANGED-logic med | small variant | 61 → 59 instructions (+0 / −2), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0040:176a | 0x19B0 | 8 | tpov_003c:290b | CHANGED-minor med | ECL DELAY handler | W | ClientPlayer | tpov_0050:2d56 | CHANGED-minor med | small variant | 6 → 8 instructions (+2 / −0), calls +1 −1 | W | cited in C# / tests |
| tpov_0040:17bb | 0x1A01 | 313 | tpov_003c:2958 | CHANGED-logic | ECL DAMAGE handler | W | EclPartyRules | tpov_0050:2d82 | CHANGED-logic med | variant | 305 → 313 instructions (+11 / −3), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0040:1b23 | 0x1D69 | 22 | tpov_003c:2cda | SAME | ECL CLOCK handler | W | IEclHost, AreaHost.AdvanceClock; test | tpov_0050:312c | SAME | reuse |  | W | cited in C# / tests |
| tpov_0040:1b58 | 0x1D9E | 13 | tpov_003c:2d0f | SAME | ECL PRINTRET handler | W | PoR port (same code) | tpov_0050:3161 | CHANGED-minor | reuse | data / strings moved (7) | W | cited in C# / tests |
| tpov_0040:1b81 | 0x1DC7 | 14 | tpov_003c:2d38 | CHANGED-logic med | ECL CLEARBOX handler | W | ClientPlayer.ClearBoxCotab, ClientPlayer, ExploreScreen; test | tpov_0050:318c | CHANGED-logic med | variant | 22 → 14 instructions (+1 / −9), calls +1 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0040:1bb5 | 0x1DFB | 44 | tpov_003c:2d7f | CHANGED-logic | ECL WHO handler | W | PoR port (same code) | tpov_0050:31e1 | CHANGED-calls | variant | 36 → 44 instructions (+8 / −0), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0040:1c1b | 0x1E61 | 36 | tpov_003c:2dca | CHANGED-layout | ECL ADDNPC handler | W | EclVm.DoAddNpcCotab | tpov_0050:3247 | CHANGED-minor | reuse + PoD layout | same code, 1 record field offset | W | cited in C# / tests |
| tpov_0040:1c84 | 0x1ECA | 72 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0040:1d47 | 0x1F8D | 90 | tpov_003c:2e33 | CHANGED-logic | ECL SPELL handler | W | EclPartyRules.CotabSpell, EclVm | tpov_0050:32ba | CHANGED-logic med | variant | 83 → 90 instructions (+9 / −2), 3 new branches, calls +2 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0040:1e4a | 0x2090 | 44 | tpov_003c:2f23 | CHANGED-logic `low` | ECL CALL handler | W | ClientPlayer, PictureAnimation.CallStep; test | tpov_0050:33c6 | CHANGED-logic `low` | variant | 124 → 44 instructions (+4 / −84), calls +4 (4 to Curse-only routines) −11 | W | cited in C# / tests |
| tpov_0040:1ec2 | 0x2108 | 30 | tpov_003c:3094 | CHANGED-logic med | see `camp.md` The camp: rest, magic, save and alter (Pool of Radiance, DOS v1.3) | W | ClientPlayer, EclVm.RunCampCommand, EclVm; test | tpov_0050:352b | CHANGED-logic med | variant | 24 → 30 instructions (+7 / −1), 2 new branches, calls +2 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0040:1f1f | 0x2165 | 67 | tpov_003c:30fe | CHANGED-logic `low` | ECL PROGRAM handler | W | EclVm, EclVm.LeaveArea, EclVm.GameEnded; test | tpov_0050:3596 | CHANGED-logic med | variant | 103 → 67 instructions (+24 / −60), 4 new branches, calls +4 (2 to Curse-only routines) −9 | W | cited in C# / tests |
| tpov_0040:1fe6 | 0x222C | 17 | tpov_003c:3271 | CHANGED-minor | called by the ECL dispatcher: a Curse-only opcode handler | W | EclVm.DoDump (opcode 3E DUMP, cotab-ecl.md table) + CotabProfileTests — ECL DUMP: current member leaves the p… | tpov_0050:3644 | CHANGED-logic med | small variant | 19 → 17 instructions (+0 / −2) | W | cited in C# / tests |
| tpov_0040:2015 | 0x225B | 32 | tpov_003c:32a5 | CHANGED-minor | called by the ECL dispatcher: a Curse-only opcode handler | W | EclVm.Execute FindSpecial (opcode 3F, EclCharacter.HasEffect) + CotabProfileTests — ECL FIND SPECIAL: flags c… | tpov_0050:3677 | SAME | small variant | 34 → 32 instructions (+0 / −2), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0040:2066 | 0x22AC | 86 | tpov_003c:32f9 | CHANGED-logic med | called by the ECL dispatcher: a Curse-only opcode handler | W | EclVm; test | tpov_0050:36c8 | CHANGED-logic med | variant | 56 → 86 instructions (+31 / −1), 4 new branches, calls +1 | W | cited in C# / tests |
| tpov_0040:21bf | 0x2405 | 186 | — | NEW |  |  |  | tpov_0050:37f4 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_0040:23fd | 0x2643 | 74 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0040:24ae | 0x26F4 | 16 | tpov_0064:259d | CHANGED-logic `low` | effect handler 85 | W | EffectHandlers | — |  | variant | 20 → 16 instructions (+4 / −8), calls +3 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0040:24cd | 0x2713 | 29 | tpov_0064:25f4 | CHANGED-logic `low` | effect handler 125 | W | PoR port (same code) | tpov_0050:2c0e | CHANGED-logic `low` | variant | [?] via SotSB the Curse partner is tpov_003c:27b7; 23 → 29 instructions (+16 / −10), 3 new branches, calls +4 (1 to Cur… | W | cited in C# / tests |
| tpov_0040:2516 | 0x275C | 5 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0040:251f | 0x2765 | 133 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0040:2685 | 0x28CB | 305 | tpov_003c:33a2 | CHANGED-logic | ECL opcode dispatcher (compare chain on DS:6F7F) | W | test | tpov_0050:3980 | CHANGED-logic | variant | 288 → 305 instructions (+18 / −1), 3 new branches, calls +16 (9 to Curse-only routines) −13 | W | cited in C# / tests |
| tpov_0040:290d | 0x2B53 | 27 | tpov_003c:3607 | CHANGED-logic med | ECL run loop | W | EclVm.RunCampCommand, EclVm.LeaveArea; test | tpov_0050:3bf2 | CHANGED-logic med | variant | 39 → 27 instructions (+3 / −15), 1 new branch, calls −3 | W | cited in C# / tests |
| tpov_0040:2960 | 0x2BA6 | 62 | tpov_003c:3677 | CHANGED-logic | after a script switch: vector 4, then 0 and 1 | W | ClientPlayer.ViewHeld, EclVm, EclVm.RunCampCommand; test | tpov_0050:3c5c | CHANGED-logic med | variant | 69 → 62 instructions (+3 / −10), 1 new branch, calls +2 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0040:2a30 | 0x2C76 | 214 | tpov_003c:3758 | CHANGED-logic `low` | area loop (vectors 0/1, steps, party-defeated exit) | W | EclMemory.EntryLayoutDue, EclMemory.PiecesLoadedInLoop, EclVm.RunAreaEntry; test | tpov_0050:3db9 | CHANGED-logic med | variant | 206 → 214 instructions (+78 / −70), 9 new branches, calls +5 (4 to Curse-only routines) −8 | W | cited in C# / tests |
| tpov_0040:2cf9 | 0x2F3F | 4 | tpov_003c:3a05 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0050:40f6 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_0043, segment 20b6, GAME.OVR 0x3232–0x324E: spells & effects (2 routines: SAME 0, CHANGED 1, NEW 1)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0043:0000 | 0x3232 | 12 | tpov_0064:218f | CHANGED-logic `low` | effect handler 108 | W | PoR port (same code) | — |  | variant | 12 → 12 instructions (+3 / −3), calls +2 (1 to Curse-only routines) −2 | W | PROGRAM 1: save to slot Z then quit with 17h (PodGameFlow, pod-ecl.md PROGRAM ids) |
| tpov_0043:0018 | 0x324A | 4 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |

#### Unit tpov_0046, segment 20b8, GAME.OVR 0x3253–0x34D2: shops, items & treasure (2 routines: SAME 0, CHANGED 0, NEW 2)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0046:000e | 0x3261 | 228 | — | NEW |  |  |  | — |  | new port |  | W | PodVaultLoops.Menu (the loop whole, s183) + PodVaultLoopsProgramTests (pod_vault_oracle.py, 400 / 400) |
| tpov_0046:027b | 0x34CE | 4 | — | NEW |  |  |  | tpov_0066:069d | CHANGED-minor `low` | SotSB variant |  | W | cited in C# / tests |

#### Unit tpov_0049, segment 20e0, GAME.OVR 0x350F–0x382B: start-up & core, unplaced (3 routines: SAME 1, CHANGED 0, NEW 2)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0049:0000 | 0x350F | 63 | — | NEW |  |  |  | tpov_0069:0000 | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| tpov_0049:00f4 | 0x3603 | 237 | — | NEW |  |  |  | tpov_0069:0112 | CHANGED-logic `low` | SotSB variant |  | N | copy protection: the journal word check, left out as Curse's PROTECT and PoR's code wheel (pod-explore.md) |
| tpov_0049:0318 | 0x3827 | 4 | tpov_003f:0443 | SAME `low` |  | N | empty routine (unit init of the code-wheel unit, copy protection; called at root:010b) — empty unit init | tpov_0069:02f7 | CHANGED-minor `low` | not ported (N) |  | N | Curse partner N |

#### Unit tpov_004c, segment 2112, GAME.OVR 0x386C–0x447C: shops, items & treasure (13 routines: SAME 1, CHANGED 8, NEW 4)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_004c:0000 | 0x386C | 34 | tpov_0042:0045 | CHANGED-logic med | see `shop-format.md` Temple | W | PoR port (same code) | tpov_0113:673d | CHANGED-logic `low` | variant | 42 → 34 instructions (+3 / −11), calls −1 | W | cited in C# / tests |
| tpov_004c:0053 | 0x38BF | 36 | tpov_0042:027e | CHANGED-logic `low` | temple cure blindness: 33 removed through 0x2AF10 | W | VenueScreens.CotabHeal, CotabVenues.Run; oracle | tpov_006c:0016 | CHANGED-logic `low` | variant | 53 → 36 instructions (+6 / −23), calls −3 | W | cited in C# / tests |
| tpov_004c:00c4 | 0x3930 | 82 | tpov_0042:0322 | CHANGED-logic `low` | temple cure 1: six effects (DS:0114) removed through 0x2AF10 under the lock DS:681F | W | CotabVenues.Run Cure.Disease (lock DS:6FB6) + CotabVenueProgramTests (cotab-shops.md 4) — temple cure disease… | tpov_006c:00a3 | CHANGED-logic | variant | 75 → 82 instructions (+29 / −22), calls +4 −4 | W | cited in C# / tests |
| tpov_004c:0199 | 0x3A05 | 135 | tpov_0042:043b | CHANGED-logic med | temple cures 2–4: heal 1d8 / 2d8+1 / 3d8+3 through 0x2C647 (flag 0; handler 0x4E revives) | W | CotabVenues.Run CureLight.. / Heal (Curse heal 23d5, new row 5) + CotabVenueProgramTests — temple wound cures… | — |  | variant | 192 → 135 instructions (+17 / −74), 1 new branch, calls −9 | W | cited in C# / tests |
| tpov_004c:02fd | 0x3B69 | 74 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_004c:03de | 0x3C4A | 75 | tpov_0042:088b | CHANGED-logic med | temple cure poison: 55, 22, 15 removed through 0x2AF10 under DS:681F (s51 decision: every… | W | PoR port (same code) | tpov_006c:0732 | CHANGED-logic `low` | variant | 77 → 75 instructions (+14 / −16), 2 new branches, calls −2 | W | cited in C# / tests |
| tpov_004c:04b0 | 0x3D1C | 55 | tpov_0042:0974 | CHANGED-logic med | temple remove curse (DS:6C95 := member, spell routine 0x29558) | W | PoR port (same code) | tpov_006c:0846 | CHANGED-logic `low` | variant | 72 → 55 instructions (+6 / −23), calls −3 | W | cited in C# / tests |
| tpov_004c:054e | 0x3DBA | 29 | tpov_0042:0a62 | CHANGED-logic `low` | temple stone to flesh | W | PoR port (same code) | — |  | variant | 46 → 29 instructions (+6 / −23), calls −3 | W | cited in C# / tests |
| tpov_004c:05a9 | 0x3E15 | 47 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_004c:062e | 0x3E9A | 318 | tpov_0042:0b11 | CHANGED-logic med | temple heal list | W | VenueScreens, CotabVenues, CotabTextCatalog.TempleKey; oracle | tpov_006c:09c5 | CHANGED-logic `low` | variant | 220 → 318 instructions (+118 / −20), 4 new branches, calls +14 (5 to Curse-only routines) −4 | W | cited in C# / tests |
| tpov_004c:0921 | 0x418D | 181 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_004c:0b3c | 0x43A8 | 78 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_004c:0c0c | 0x4478 | 4 | tpov_0042:101f | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_006c:0eb7 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_004f, segment 21d4, GAME.OVR 0x4509–0x5B45: combat (12 routines: SAME 1, CHANGED 9, NEW 2)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_004f:0000 | 0x4509 | 192 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_004f:0247 | 0x4750 | 244 | tpov_0045:0037 | CHANGED-logic med | after combat: experience share | W | AfterCombat.ShareCotab, EncounterState.CotabLastShare | tpov_0072:0000 | CHANGED-logic med | variant | 276 → 244 instructions (+25 / −57), 4 new branches, calls +1 (1 to Curse-only routines) −3 | W | cited in C# / tests |
| tpov_004f:051d | 0x4A26 | 174 | tpov_0045:036a | CHANGED-logic | after combat: award | W | AfterCombat.ExperienceForCotab, AfterCombat.AwardCotab | tpov_0072:032b | CHANGED-logic med | variant | 165 → 174 instructions (+9 / −0), 1 new branch, calls +1 (1 to Curse-only routines) | W | cited in C# / tests |
| tpov_004f:072b | 0x4C34 | 336 | tpov_0045:0556 | CHANGED-logic | see `start-menu.md` After combat | W | AfterCombat.ResultsCotab | tpov_0072:0518 | CHANGED-logic med | variant | 343 → 336 instructions (+4 / −11) | W | cited in C# / tests |
| tpov_004f:0b99 | 0x50A2 | 210 | tpov_0045:0abc | CHANGED-logic `low` | see `combat-format.md` After combat | W | VenueScreens, AfterCombat.CotabSummary, AfterCombatOutcome.Summary; oracle + test | tpov_0072:09d7 | CHANGED-logic `low` | variant | 249 → 210 instructions (+70 / −109), 5 new branches, calls +5 (3 to Curse-only routines) −13 | W | cited in C# / tests |
| tpov_004f:0d89 | 0x5292 | 83 | tpov_0045:0d2b | CHANGED-logic med | see `combat-format.md` After combat | W | VenueScreens.CotabItemPageFirstRow; test | tpov_0072:0bf4 | CHANGED-logic med | variant | 90 → 83 instructions (+10 / −17), calls +2 (2 to Curse-only routines) −3 | W | cited in C# / tests |
| tpov_004f:0e4b | 0x5354 | 98 | tpov_0045:0dfc | CHANGED-logic | see `combat-format.md` After combat | W | PoR port (same code) | tpov_0072:0cc7 | CHANGED-logic med | variant | 100 → 98 instructions (+4 / −6), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_004f:0f77 | 0x5480 | 98 | tpov_0045:0f2e | CHANGED-logic med | see `combat-format.md` Loot menu | W | PoR port (same code) | tpov_0072:0dee | CHANGED-logic med | variant | 98 → 98 instructions (+21 / −21), 4 new branches, calls +1 (1 to Curse-only routines) | W | cited in C# / tests |
| tpov_004f:107c | 0x5585 | 265 | — | NEW |  |  |  | tpov_0072:0fb0 | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| tpov_004f:1308 | 0x5811 | 79 | tpov_0045:13c7 | CHANGED-logic | after combat: removal of the monsters | W | AfterCombat.CleanupCotab | tpov_0072:12b1 | CHANGED-logic med | variant | 78 → 79 instructions (+4 / −3) | W | cited in C# / tests |
| tpov_004f:145f | 0x5968 | 162 | tpov_0045:17a2 | CHANGED-logic med | after combat | W | ClientPlayer, AfterCombat.FinishCotab, CotabFlags.RunCotab; oracle + test | tpov_0072:17b8 | CHANGED-logic med | variant | 159 → 162 instructions (+30 / −27), 2 new branches, calls +6 (5 to Curse-only routines) −5 | W | cited in C# / tests |
| tpov_004f:1638 | 0x5B41 | 4 | tpov_0045:1973 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0072:1996 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_0052, segment 2338, GAME.OVR 0x5BFC–0x6568: shops, items & treasure (6 routines: SAME 1, CHANGED 4, NEW 1)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0052:0020 | 0x5C1C | 81 | — | NEW |  |  |  | tpov_019a:0939 | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| tpov_0052:00d2 | 0x5CCE | 252 | tpov_0048:004e | CHANGED-logic med | see `por-art-formats.md` Amiga program reads (s19; hunks numbered from 0 in file order) | W | VenueScreens.CotabItemPageFirstRow, CotabVenues.ListPrice, CotabVenues.ListRow; test | tpov_0079:0033 | CHANGED-logic `low` | variant | 318 → 252 instructions (+37 / −103), 2 new branches, calls +1 (1 to Curse-only routines) −9 | W | PodShopLoops.List (whole, s182) + PodShopLoopsProgramTests (oracle "buy") |
| tpov_0052:035e | 0x5F5A | 98 | tpov_0048:034c | CHANGED-logic | see `combat-format.md` After combat | W | PoR port (same code) | tpov_0079:0338 | CHANGED-logic med | variant | 94 → 98 instructions (+8 / −4), 1 new branch, calls +3 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0052:0484 | 0x6080 | 250 | tpov_0048:0474 | CHANGED-logic `low` | see `combat-format.md` Shop | W | VenueScreens.CotabBuy, CotabVenues.BuyPrice, BuyResult.Buy; oracle | tpov_0079:0469 | CHANGED-logic med | variant | 161 → 250 instructions (+124 / −35), 9 new branches, calls +17 (2 to Curse-only routines) −5 | W | cited in C# / tests |
| tpov_0052:071e | 0x631A | 235 | tpov_0048:06e7 | CHANGED-logic `low` | shop | W | oracle | tpov_0079:0804 | CHANGED-logic `low` | variant | 269 → 235 instructions (+67 / −101), 9 new branches, calls +5 (4 to Curse-only routines) −9 | W | PodShopLoops.Menu (the loop whole, s182) + PodShopLoopsProgramTests (oracle "shop") |
| tpov_0052:0968 | 0x6564 | 4 | tpov_0048:095e | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0079:0ac3 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_0055, segment 23cf, GAME.OVR 0x65EB–0x8159: VM & explore (32 routines: SAME 5, CHANGED 21, NEW 6)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0055:0000 | 0x65EB | 119 | tpov_004c:0032 | SAME | operand loader | W | EclOpcodes; oracle | tpov_007d:0000 | CHANGED-logic | reuse | data / strings moved (22) | W | cited in C# / tests |
| tpov_0055:0136 | 0x6721 | 62 | tpov_004c:0168 | CHANGED-logic | see `ecl-format.md` Operand encoding | W | EclProfiles; oracle | tpov_007d:0138 | CHANGED-logic | variant | 57 → 62 instructions (+5 / −0) | W | cited in C# / tests |
| tpov_0055:01c1 | 0x67AC | 92 | tpov_004c:01e8 | CHANGED-logic med | script init | W | EclVm, EclAreaLoopRules.InitStoresViewFlagRaw, EclProfiles; test | tpov_007d:01b9 | CHANGED-logic med | variant | 133 → 92 instructions (+8 / −49), calls +3 (3 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0055:02be | 0x68A9 | 72 | tpov_004c:036c | CHANGED-logic med | script file loader (ECL<d>) | W | EclProfiles, CotabSaveGame.ScriptAreaMismatches | tpov_007d:032c | CHANGED-logic med | variant | 92 → 72 instructions (+1 / −21), 1 new branch, calls +2 (2 to Curse-only routines) −4 | W | cited in C# / tests |
| tpov_0055:0367 | 0x6952 | 36 | tpov_004c:0442 | CHANGED-minor | loads a character record by number (GetMem 0x1A6, LoadChar tpov_00a1:329c) and returns tw… | W | EncounterHost.LoadMonster | tpov_007d:040c | CHANGED-logic med | small variant | 36 → 36 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_0055:03d7 | 0x69C2 | 52 | tpov_004c:04b4 | CHANGED-minor | see `ecl-format.md` View distance | W | test | tpov_007d:0478 | CHANGED-minor | small variant | 52 → 52 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_0055:046d | 0x6A58 | 86 | tpov_004c:0580 | CHANGED-logic med | encounter draw | W | EncounterHost.DrawCotab; test | tpov_007d:0546 | CHANGED-logic med | variant | 117 → 86 instructions (+9 / −40), 2 new branches, calls +3 (3 to Curse-only routines) −4 | W | cited in C# / tests |
| tpov_0055:0567 | 0x6B52 | 16 | tpov_004c:06d7 | SAME | lo/hi → word | W | EclVm; oracle | tpov_007d:06b4 | CHANGED-minor | reuse |  | W | cited in C# / tests |
| tpov_0055:058b | 0x6B76 | 16 | tpov_004c:06fb | SAME | see `ecl-format.md` Operand encoding | W | PoR port (same code) | tpov_007d:06d9 | SAME | reuse |  | W | cited in C# / tests |
| tpov_0055:05b3 | 0x6B9E | 25 | tpov_004c:0723 | CHANGED-logic med | see `ecl-format.md` VM memory map | W | EclProfiles | tpov_007d:0701 | CHANGED-logic med | variant | 28 → 25 instructions (+2 / −5) | W | cited in C# / tests |
| tpov_0055:05ff | 0x6BEA | 34 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0055:0654 | 0x6C3F | 94 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0055:0766 | 0x6D51 | 164 | — | NEW |  |  |  | tpov_007d:0ec7 | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| tpov_0055:0929 | 0x6F14 | 142 | tpov_004c:0f16 | CHANGED-logic `low` | see `ecl-format.md` VM memory map | W | test | tpov_007d:107e | CHANGED-logic `low` | variant | 125 → 142 instructions (+78 / −61), 6 new branches, calls +4 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0055:0a94 | 0x707F | 57 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0055:0b27 | 0x7112 | 170 | tpov_004c:1279 | CHANGED-minor | see `ecl-format.md` Operand encoding | W | PoR port (same code) | tpov_007d:140d | CHANGED-minor | small variant | 166 → 170 instructions (+4 / −0) | W | cited in C# / tests |
| tpov_0055:0cd7 | 0x72C2 | 130 | tpov_004c:1421 | CHANGED-logic med | see `ecl-format.md` Operand encoding | W | test | tpov_007d:15b5 | CHANGED-logic med | variant | 229 → 130 instructions (+4 / −103), 1 new branch, calls −8 | W | cited in C# / tests |
| tpov_0055:0e45 | 0x7430 | 102 | tpov_004c:1693 | CHANGED-minor | see `por-art-formats.md` Amiga program reads (s19; hunks numbered from 0 in file order) | W | PoR port (same code) | tpov_007d:1827 | CHANGED-minor | small variant | 98 → 102 instructions (+4 / −0) | W | cited in C# / tests |
| tpov_0055:0f49 | 0x7534 | 87 | tpov_004c:17aa | CHANGED-logic med | see `combat-format.md` After combat | W | ClientPlayer.HorizontalMenu | tpov_007d:193e | CHANGED-logic med | variant | 100 → 87 instructions (+24 / −37), 3 new branches, calls +3 (3 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0055:1031 | 0x761C | 69 | tpov_004c:18ae | CHANGED-logic med | see `ecl-format.md` Other handlers read in the program (2026-11-17) | W | PoR port (same code) | tpov_007d:1a5f | CHANGED-logic med | variant | 67 → 69 instructions (+10 / −8), calls +1 (1 to Curse-only routines) | W | cited in C# / tests |
| tpov_0055:10c2 | 0x76AD | 84 | tpov_004c:193b | CHANGED-minor | see `ecl-format.md` Instructions and control flow | W | PoR port (same code) | tpov_007d:1af6 | SAME | small variant | 86 → 84 instructions (+0 / −2), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0055:1195 | 0x7780 | 34 | tpov_004c:1a11 | CHANGED-minor | see `ecl-format.md` Instructions and control flow | W | PoR port (same code) | tpov_007d:1bc9 | CHANGED-minor | small variant | 36 → 34 instructions (+0 / −2), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0055:11f8 | 0x77E3 | 49 | tpov_004c:1a77 | CHANGED-logic med | GOSUB push | W | PoR port (same code) | tpov_007d:1c2e | CHANGED-logic med | variant | 47 → 49 instructions (+6 / −4) | W | cited in C# / tests |
| tpov_0055:1285 | 0x7870 | 51 | tpov_004c:1b01 | SAME | see `combat-format.md` CALL ids (handler | W | EclProfiles, EncounterHost; test | tpov_007d:1cb8 | CHANGED-minor | reuse | data / strings moved (21) | W | cited in C# / tests |
| tpov_0055:1314 | 0x78FF | 37 | tpov_004c:1def | CHANGED-logic `low` | the robbery: each of the seven coin / valuables words at +0xFB…+0x107 recomputed through… | W | EclPartyRules.Rob, EclPartyRules.RobMoney | tpov_007d:1d49 | CHANGED-logic `low` | variant | 81 → 37 instructions (+0 / −44), calls −12 | W | cited in C# / tests |
| tpov_0055:1399 | 0x7984 | 68 | tpov_004c:1f1c | CHANGED-logic | see `ecl-format.md` Party, damage and text-box opcodes (program read s11, 2026-11-17) | W | EclPartyRules.Rob | tpov_007d:1e78 | CHANGED-logic | variant | 62 → 68 instructions (+6 / −0), 1 new branch, calls +1 | W | cited in C# / tests |
| tpov_0055:1464 | 0x7A4F | 119 | tpov_004c:1fd2 | CHANGED-logic med | see `ecl-format.md` Instructions and control flow | W | test | tpov_007d:1f3d | CHANGED-logic | variant | 137 → 119 instructions (+4 / −22), 2 new branches, calls −2 | W | cited in C# / tests |
| tpov_0055:157f | 0x7B6A | 129 | tpov_004c:2200 | CHANGED-logic med | see `ecl-format.md` Party, damage and text-box opcodes (program read s11, 2026-11-17) | W | oracle | tpov_007d:210d | CHANGED-logic med | variant | 134 → 129 instructions (+3 / −8), calls +1 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0055:16b9 | 0x7CA4 | 42 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0055:1740 | 0x7D2B | 288 | tpov_004c:1b9a | CHANGED-logic `low` | 1 / 0) | W | EclProfiles, EncounterHost.SetUpDuel | — |  | variant | 191 → 288 instructions (+153 / −56), 4 new branches, calls +5 −2 | W | cited in C# / tests |
| tpov_0055:1abe | 0x80A9 | 57 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0055:1b6a | 0x8155 | 4 | tpov_004c:234f | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_007d:225f | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_005f, segment 2586, GAME.OVR 0x826A–0x997A: combat (14 routines: SAME 1, CHANGED 10, NEW 3)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_005f:0000 | 0x826A | 90 | tpov_0057:004b | CHANGED-logic `low` | fight clean-up: frees the creature list and the arena | — |  | tpov_0089:0000 | CHANGED-logic med | not ported (N) | 59 → 90 instructions (+42 / −11), 4 new branches, calls +4 −2 | W | cited in C# / tests |
| tpov_005f:010e | 0x8378 | 119 | tpov_0057:0100 | CHANGED-logic `low` | the fight (top level) | W | EncounterHost, Fight, FightPlacement; oracle + test | tpov_0089:011d | CHANGED-logic med | variant | 67 → 119 instructions (+62 / −10), 9 new branches, calls +5 (3 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_005f:03e1 | 0x864B | 329 | — | NEW |  |  |  | tpov_0089:0387 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_005f:0707 | 0x8971 | 128 | — | NEW |  |  |  | tpov_0089:0741 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_005f:086f | 0x8AD9 | 105 | tpov_0057:0281 | CHANGED-logic | see `combat-format.md` Data the combat code uses | W | CombatChooser, Fight, Fight.CotabTriggerNoSpellYet | tpov_0089:089e | CHANGED-minor | variant | 102 → 105 instructions (+9 / −6) | W | cited in C# / tests |
| tpov_005f:09c4 | 0x8C2E | 364 | tpov_0057:03ec | CHANGED-logic `low` | see `combat-format.md` The fight | W | CombatChooser.AnswerStepNorth, CombatScreen, FightCommand; oracle + test | tpov_0089:0a05 | CHANGED-logic `low` | variant | 301 → 364 instructions (+132 / −69), 13 new branches, calls +7 −4 | W | cited in C# / tests |
| tpov_005f:0de4 | 0x904E | 188 | tpov_0057:0788 | CHANGED-logic `low` | see `combat-format.md` Program units of the fight | W | FightMenu.CotabNoMagicCell, FightMenu.CotabMenuKey | tpov_0089:0d63 | CHANGED-logic `low` | variant | 200 → 188 instructions (+81 / −93), 9 new branches, calls +16 (10 to Curse-only routines) −20 | W | cited in C# / tests |
| tpov_005f:0fdc | 0x9246 | 110 | tpov_0057:09b3 | CHANGED-logic med | see `combat-format.md` The fight | W | EffectHandlers, Fight, PorGame; test | tpov_0089:0f61 | CHANGED-logic med | variant | 112 → 110 instructions (+12 / −14), calls +1 −1 | W | cited in C# / tests |
| tpov_005f:111a | 0x9384 | 62 | — | NEW |  |  |  | tpov_0089:10a0 | CHANGED-logic | SotSB variant |  | W | cited in C# / tests |
| tpov_005f:11d4 | 0x943E | 300 | tpov_0057:0b26 | CHANGED-logic `low` | see `combat-format.md` Program units of the fight | W | FightMenu.CotabStepKey, FightMenu.MoveCotab, FightMoves.StepCotab; oracle | tpov_0089:1194 | CHANGED-logic med | variant | 357 → 300 instructions (+42 / −99), 10 new branches, calls +3 (2 to Curse-only routines) −11 | W | cited in C# / tests |
| tpov_005f:1530 | 0x979A | 57 | tpov_0057:0f03 | CHANGED-logic | see `combat-format.md` Program units of the fight | W | PoR port (same code) | tpov_0089:1515 | CHANGED-logic | variant | 67 → 57 instructions (+0 / −10), calls −1 | W | cited in C# / tests |
| tpov_005f:15d0 | 0x983A | 95 | tpov_0057:11fa | CHANGED-logic `low` | see `combat-format.md` Program units of the fight | W | CotabLoadResult.Ds4FD7 | tpov_0089:188c | CHANGED-logic `low` | variant | 133 → 95 instructions (+35 / −73), 3 new branches, calls +5 (3 to Curse-only routines) −11 | W | cited in C# / tests |
| tpov_005f:16bd | 0x9927 | 23 | tpov_0057:132f | CHANGED-layout | see `combat-format.md` Program units of the fight | W | PoR port (same code) | tpov_0089:19c1 | CHANGED-minor | reuse + PoD layout | same code, 11 record field offsets | W | cited in C# / tests |
| tpov_005f:170c | 0x9976 | 4 | tpov_0057:137e | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0089:1a12 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_0062, segment 26f8, GAME.OVR 0x9AC5–0xB5F3: combat (16 routines: SAME 1, CHANGED 10, NEW 5)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0062:000f | 0x9AD4 | 209 | tpov_005a:004b | CHANGED-logic | see `combat-format.md` The fight | W | MonsterAi; oracle | tpov_0090:000f | CHANGED-logic | variant | 186 → 209 instructions (+30 / −7), 3 new branches, calls +3 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0062:024f | 0x9D14 | 48 | tpov_005a:024b | CHANGED-logic `low` | see `combat-format.md` The fight | W | MonsterAi.IsClericCotab; oracle + test | — |  | variant | 33 → 48 instructions (+24 / −9), 4 new branches, calls +2 | W | cited in C# / tests |
| tpov_0062:02d5 | 0x9D9A | 8 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0062:02e8 | 0x9DAD | 92 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0062:03ed | 0x9EB2 | 41 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0062:0471 | 0x9F36 | 41 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0062:04e4 | 0x9FA9 | 98 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0062:05e2 | 0xA0A7 | 184 | tpov_005a:073b | CHANGED-logic med | see `combat-format.md` The fight | W | MonsterAi.CotabCross1E, MonsterAi.CotabCross1C, MonsterAi.CanStepCotab; oracle | tpov_0090:06bb | CHANGED-logic med | variant | 249 → 184 instructions (+23 / −88), 2 new branches, calls −8 | W | cited in C# / tests |
| tpov_0062:07e7 | 0xA2AC | 379 | tpov_005a:09d1 | CHANGED-logic | see `combat-format.md` The fight | W | CombatChooser.CotabStepFaced, CombatChooser, CombatMap.DirectionTowardCotab; oracle | tpov_0090:08ce | CHANGED-logic | variant | 349 → 379 instructions (+35 / −5), 7 new branches, calls +3 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0062:0c1a | 0xA6DF | 370 | tpov_005a:0db1 | CHANGED-logic | see `combat-format.md` The fight | W | CombatChooser.CotabAiStepInstructions, CombatChooser, FightState.CotabAttacking; test | tpov_0090:0cd6 | CHANGED-logic | variant | 366 → 370 instructions (+22 / −18), 1 new branch, calls −2 | W | cited in C# / tests |
| tpov_0062:105f | 0xAB24 | 31 | tpov_005a:11f7 | CHANGED-layout | see `combat-format.md` The fight | W | PoR port (same code) | tpov_0090:1125 | CHANGED-layout | reuse + PoD layout | same code, 1 record field offset | W | cited in C# / tests |
| tpov_0062:10d1 | 0xAB96 | 83 | tpov_005a:1269 | CHANGED-calls | see `combat-format.md` The fight | W | PoR port (same code) | tpov_0090:1197 | CHANGED-logic | small variant | same code, 7 record field offsets; calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0062:11e7 | 0xACAC | 134 | tpov_005a:137f | CHANGED-logic med | see `combat-format.md` The fight | W | MonsterAi, MonsterAi.MoraleEffectsCotab; test | tpov_0090:12ac | CHANGED-logic | variant | 154 → 134 instructions (+13 / −33), 2 new branches, calls +1 (1 to Curse-only routines) −4 | W | cited in C# / tests |
| tpov_0062:135f | 0xAE24 | 146 | tpov_005a:1535 | CHANGED-logic med | see `combat-format.md` The fight | W | MonsterAi.WeaponPriority (MonsterAi.Cotab.cs cites :1535), PoR code on the Curse record — AI weapon worth/pri… | tpov_0090:1439 | CHANGED-logic med | variant | 115 → 146 instructions (+47 / −16), 8 new branches | W | cited in C# / tests |
| tpov_0062:14e5 | 0xAFAA | 545 | tpov_005a:1673 | CHANGED-logic med | see `combat-format.md` The fight | W | PartyMenuFlow, FightState.CotabPanelPending, MonsterAi.EquipWeaponCotab; test | tpov_0090:1544 | CHANGED-logic med | variant | 449 → 545 instructions (+98 / −2), 8 new branches, calls +8 | W | cited in C# / tests |
| tpov_0062:1b2a | 0xB5EF | 4 | tpov_005a:1bcb | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0090:1a4a | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |

#### Unit tpov_0065, segment 28ab, GAME.OVR 0xB6E6–0xD502: combat (24 routines: SAME 4, CHANGED 19, NEW 1)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0065:0000 | 0xB6E6 | 61 | tpov_005d:0046 | SAME | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.BuildDungeonCotab cell writes; cotab_arena_oracle.py 450 cases (CotabArenaProgramTests), every c… | tpov_0097:0000 | CHANGED-logic med | reuse | data / strings moved (4) | W | cited in C# / tests |
| tpov_0065:008d | 0xB773 | 49 | tpov_005d:0306 | SAME | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | PoR port (same code) | tpov_0097:02ae | SAME | reuse | data / strings moved (1) | W | cited in C# / tests |
| tpov_0065:010f | 0xB7F5 | 54 | tpov_005d:0388 | CHANGED-constants | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.WallBetween in BuildDungeonCotab (adds south wall DS:4A29); cotab_arena_oracle.py 450 cases — wa… | tpov_0097:0330 | CHANGED-minor | small variant | same code, 2 array base not in the data maps | W | cited in C# / tests |
| tpov_0065:0183 | 0xB869 | 78 | tpov_005d:03fc | CHANGED-layout | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.BuildDungeonCotab (cites :03fc floor and west wall); cotab_arena_oracle.py 450 cases — 3D arena… | tpov_0097:03a4 | CHANGED-layout | reuse + PoD layout | same code, 6 text | W | cited in C# / tests |
| tpov_0065:0228 | 0xB90E | 73 | tpov_005d:04a1 | CHANGED-layout | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.BuildDungeonCotab (cites :04a1 north band); cotab_arena_oracle.py 450 cases — 3D arena square: n… | tpov_0097:0449 | CHANGED-layout | reuse + PoD layout | same code, 8 text | W | cited in C# / tests |
| tpov_0065:02a5 | 0xB98B | 195 | tpov_005d:051e | CHANGED-logic | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.BuildDungeonCotab (cites :051e north-west corner); cotab_arena_oracle.py 450 cases — 3D arena sq… | tpov_0097:04c6 | CHANGED-logic | variant | 196 → 195 instructions (+2 / −3), 1 new branch | W | cited in C# / tests |
| tpov_0065:047b | 0xBB61 | 189 | tpov_005d:06f6 | CHANGED-logic | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.CornerNorthEast | tpov_0097:069e | CHANGED-logic | variant | 185 → 189 instructions (+4 / −0), 1 new branch | W | cited in C# / tests |
| tpov_0065:065f | 0xBD45 | 89 | tpov_005d:08cd | CHANGED-logic med | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.BuildDungeonCotab; oracle + test | tpov_0097:0875 | CHANGED-logic med | variant | 89 → 89 instructions (+9 / −9), calls +1 −2 | W | cited in C# / tests |
| tpov_0065:0723 | 0xBE09 | 12 | tpov_005d:0991 | CHANGED-constants |  | W | CombatTables.WildClassOf, CombatMapDocument.WildernessClasses | tpov_0097:0939 | CHANGED-logic med | small variant | same code, 1 array base not in the data map | W | cited in C# / tests |
| tpov_0065:073e | 0xBE24 | 84 | tpov_005d:09ac | CHANGED-logic `low` | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.CotabRiver ford (0x40 / 0x41, CombatArena.Cotab.cs cites :09ac); cotab_arena_oracle.py — wildern… | — |  | variant | 35 → 84 instructions (+55 / −6), 3 new branches, calls +2 | W | cited in C# / tests |
| tpov_0065:0803 | 0xBEE9 | 175 | tpov_005d:0a00 | CHANGED-logic `low` | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.CotabRiver (cites :0a00); cotab_arena_oracle.py 450 cases — wilderness river by class bits, 1d20… | — |  | variant | 116 → 175 instructions (+96 / −37), 7 new branches, calls −3 | W | cited in C# / tests |
| tpov_0065:09a1 | 0xC087 | 171 | tpov_005d:0b0b | CHANGED-constants | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.CotabTrees (cites :0b0b); cotab_arena_oracle.py 450 cases — wilderness trees by class density | — |  | small variant | same code, 2 array base not in the data maps, 6 constants, 1 text | W | cited in C# / tests |
| tpov_0065:0b38 | 0xC21E | 163 | tpov_005d:0ca2 | CHANGED-logic | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.CotabFeature (cites :0ca2); cotab_arena_oracle.py 450 cases — one wilderness cell: feature kind… | — |  | variant | 182 → 163 instructions (+3 / −22), calls −2 | W | cited in C# / tests |
| tpov_0065:0cb6 | 0xC39C | 183 | tpov_005d:0e4a | CHANGED-constants |  | W | ArenaBuilder.CotabFeatures (cites :0e4a); cotab_arena_oracle.py 450 cases — wilderness features: score from c… | — |  | small variant | same code, 1 array base not in the data map, 1 constant, 1 text | W | cited in C# / tests |
| tpov_0065:0e34 | 0xC51A | 28 | tpov_005d:0fc8 | CHANGED-minor | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | ArenaBuilder.BuildWildernessCotab, CombatMapOffsets.Cotab13; oracle + test | — |  | small variant | 30 → 28 instructions (+1 / −3) | W | cited in C# / tests |
| tpov_0065:0ead | 0xC593 | 70 | tpov_005d:1030 | CHANGED-logic med | see `combat-menu.md` Ground, program read (P, s26). | W | ClientPlayer, EffectHandlers.CotabArenaNil, FightPlacement; oracle + test | tpov_0097:094b | CHANGED-logic med | variant | 71 → 70 instructions (+17 / −18), 1 new branch, calls +1 −2 | W | cited in C# / tests |
| tpov_0065:0f66 | 0xC64C | 92 | tpov_005d:10e0 | CHANGED-logic | see `combat-format.md` Data the combat code uses | W | EncounterHost | tpov_0097:09bf | CHANGED-logic med | variant | 91 → 92 instructions (+6 / −5), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0065:1090 | 0xC776 | 18 | tpov_005d:1202 | SAME | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | PoR port (same code) | tpov_0097:0aeb | SAME | reuse |  | W | cited in C# / tests |
| tpov_0065:10c1 | 0xC7A7 | 141 | tpov_005d:1233 | CHANGED-minor | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | FightPlacement.InitRecords / TeamGrid.TryPlaceAt; only diff the probe :0d04's two extra out-args, unused here… | tpov_0097:0b1c | CHANGED-logic | small variant | 144 → 141 instructions (+0 / −3) | W | cited in C# / tests |
| tpov_0065:1209 | 0xC8EF | 470 | tpov_005d:1380 | CHANGED-constants | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | FightPlacement | tpov_0097:0c60 | CHANGED-logic | small variant | same code, 19 array base not in the data maps | W | cited in C# / tests |
| tpov_0065:1687 | 0xCD6D | 177 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0065:184c | 0xCF32 | 342 | tpov_005d:17fe | CHANGED-logic `low` | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | test | tpov_0097:10dc | CHANGED-logic `low` | variant | 392 → 342 instructions (+122 / −172), 10 new branches, calls +4 (3 to Curse-only routines) −3 | W | cited in C# / tests |
| tpov_0065:1c1e | 0xD304 | 180 | tpov_005d:1c3b | CHANGED-logic med | see `combat-format.md` The fight | W | CombatChooser.MessageUnit, CombatChooser, CotabPictures.FreeForFight; test | tpov_0097:1564 | CHANGED-logic med | variant | 130 → 180 instructions (+68 / −18), 1 new branch, calls +8 (5 to Curse-only routines) −4 | W | cited in C# / tests |
| tpov_0065:1e18 | 0xD4FE | 4 | tpov_005d:1db2 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0097:1729 | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |

#### Unit tpov_0068, segment 2a8d, GAME.OVR 0xD577–0xDC5B: VM & explore, start-up & core (6 routines: SAME 1, CHANGED 3, NEW 2)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0068:0000 | 0xD577 | 54 | tpov_0099:0765 | CHANGED-logic med | see `ecl-format.md` Forward key | W | EclVm.ForwardKey, AreaLoop; test | tpov_00d6:071b | CHANGED-logic med | variant | 55 → 54 instructions (+5 / −6) | W | cited in C# / tests |
| tpov_0068:00a4 | 0xD61B | 61 | tpov_0099:0813 | CHANGED-logic med | see `ecl-format.md` Steps, doors and script switches (program read s11) | W | EclVm.RunStepCommand, IAreaUi, AreaLoop; test | tpov_00d6:07c9 | CHANGED-logic med | variant | 69 → 61 instructions (+3 / −11), calls +1 −2 | W | cited in C# / tests |
| tpov_0068:0153 | 0xD6CA | 63 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0068:0214 | 0xD78B | 417 | tpov_0099:08df | CHANGED-logic `low` | explore command routine (menu keys) | W | ExploreScreen.Took, ExploreScreen.LitCommand, EclVm; test | tpov_00d6:08c3 | CHANGED-logic `low` | variant | 248 → 417 instructions (+214 / −45), 22 new branches, calls +21 (6 to Curse-only routines) −5 | W | cited in C# / tests |
| tpov_0068:0664 | 0xDBDB | 43 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0068:06e0 | 0xDC57 | 4 | tpov_0060:08ec | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00d6:0f42 | CHANGED-minor `low` | reuse | [?] via SotSB the Curse partner is tpov_0099:0e87 | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_006b, segment 2afc, GAME.OVR 0xDCC8–0x106D8: camp (36 routines: SAME 2, CHANGED 26, NEW 8)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_006b:0000 | 0xDCC8 | 124 | tpov_009d:0032 | CHANGED-logic | see `camp.md` The camp: rest, magic, save and alter (Pool of Radiance, DOS v1.3) | W | CreatureLayout, CampSpells.SlotCount; oracle + test | tpov_00e1:0023 | CHANGED-logic med | variant | spell preparation time (pod110 README); 121 → 124 instructions (+3 / −0), 1 new branch | W | cited in C# / tests |
| tpov_006b:0165 | 0xDE2D | 24 | tpov_009d:018b | CHANGED-constants | see `camp.md` Magic menu | W | oracle | tpov_00e1:05c9 | CHANGED-constants | small variant | pending reset, Memorize's No (pod110 README); same code, 1 record field offset, 1 constant | W | cited in C# / tests |
| tpov_006b:01a9 | 0xDE71 | 42 | tpov_009d:01ce | CHANGED-layout | see `camp.md` Magic menu | W | PoR port (same code) | tpov_00e1:060c | CHANGED-logic `low` | reuse + PoD layout | same code, 2 record field offsets | W | cited in C# / tests |
| tpov_006b:0221 | 0xDEE9 | 23 | tpov_009d:0246 | CHANGED-minor | see `camp.md` Camp menu | W | PoR port (same code) | tpov_00e1:0700 | CHANGED-logic med | small variant | camp entry / exit reset: scroll flags only (pod110 README); 27 → 23 instructions (+0 / −4), calls −1 | W | PodCampMenus (the scroll marks off, :01a9); CampCare's rest option |
| tpov_006b:025f | 0xDF27 | 94 | tpov_009d:028e | CHANGED-logic `low` | see `camp.md` Magic menu | W | CampSpells.SlotsLeftWord; oracle | tpov_00e1:0744 | CHANGED-logic med | variant | 45 → 94 instructions (+52 / −3), 1 new branch | W | cited in C# / tests |
| tpov_006b:0371 | 0xE039 | 167 | tpov_009d:0353 | CHANGED-logic |  | — | not a routine: the Cast / Memorize / Scribe refusal strings before the check :03a0 (CampSpells.Check, CotabMe… | — |  | variant | 159 → 167 instructions (+12 / −4), 1 new branch | — | string data 0371-03bd; the routine is :03be |
| tpov_006b:03be | 0xE086 | 114 | tpov_009d:03a0 | CHANGED-minor | see `camp.md` Check | W | CampScreens.Allowed, CampSpells.Check; oracle + test | tpov_00e1:089c | CHANGED-minor | small variant | 114 → 114 instructions (+1 / −1) | W | PodCampSpells / PodCampCheck.Allowed (lane G); CampFix.Pools' zone test |
| tpov_006b:04f2 | 0xE1BA | 74 | tpov_009d:04d5 | CHANGED-minor | see `camp.md` View from the camp, shop, temple and loot menu | W | CampContext.CotabCast, CampScreens.CastMenu, CampScreens; test | tpov_00e1:09d1 | CHANGED-minor | small variant | 77 → 74 instructions (+0 / −3) | W | cited in C# / tests |
| tpov_006b:05c9 | 0xE291 | 209 | tpov_009d:05d4 | CHANGED-logic med | see `camp.md` Magic menu | W | SpellLists, Msg, CampSpells; oracle + test | tpov_00e1:0ac3 | CHANGED-logic med | variant | 212 → 209 instructions (+16 / −19), calls +1 −2 | W | cited in C# / tests |
| tpov_006b:07c0 | 0xE488 | 63 | tpov_009d:07c2 | CHANGED-minor | see `camp.md` Camp menu | W | CampScreens.Camp rest entry -> CampRest.Run(quiet:false); Curse's only change is the display flag 1 passed to… | tpov_00e1:0ce7 | CHANGED-logic med | small variant | 65 → 63 instructions (+0 / −2), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_006b:086a | 0xE532 | 57 | tpov_009d:086f | CHANGED-constants | see `camp.md` Magic menu | W | CotabCharacterCodec.SortSlots, CampSpells; oracle | tpov_00e1:0d8e | CHANGED-constants | small variant | same code, 3 constants | W | cited in C# / tests |
| tpov_006b:0920 | 0xE5E8 | 182 | tpov_009d:09db | CHANGED-logic med | see `camp.md` Memorize | W | inside Memorize :0955 (loop top :09d7): CampScreens.Memorise/CampSpells marks; CotabMemorizeProgramTests memo… | tpov_00e1:0e3d | CHANGED-logic `low` | variant | 126 → 182 instructions (+67 / −11), 8 new branches, calls +4 −1 | W | cited in C# / tests |
| tpov_006b:0b11 | 0xE7D9 | 320 | tpov_009d:0b3e | CHANGED-logic med |  | — | not a routine: Scribe's message strings before :0bab (CampSpells.MarkScribe, CotabMemorizeProgramTests) — str… | — |  | variant | 295 → 320 instructions (+78 / −53), 7 new branches, calls +5 −2 | — | string data 0b11-0b68; the routine is :0b69 |
| tpov_006b:0b69 | 0xE831 | 260 | tpov_009d:0bab | CHANGED-logic med | see `camp.md` Scribe | W | CampScreens.ScribeMessage; oracle + test | tpov_00e1:10a7 | CHANGED-logic med | variant | 229 → 260 instructions (+52 / −21), 4 new branches, calls +5 −2 | W | cited in C# / tests |
| tpov_006b:0e2c | 0xEAF4 | 48 | tpov_009d:0e89 | SAME | Display list (0x187ED): append an entry (the text's first 40 bytes, flag +0x29) at the ta… | W | PoR port (same code) | tpov_00e1:14ef | CHANGED-minor | reuse |  | W | cited in C# / tests |
| tpov_006b:0ee9 | 0xEBB1 | 185 | tpov_009d:103a | CHANGED-logic `low` | see `camp.md` Display | W | CampScreens, CampSpells.CotabExtraLabelledEffects, CampSpells; oracle + test | tpov_00e1:158d | CHANGED-logic med | variant | 502 → 185 instructions (+16 / −333), calls +3 (2 to Curse-only routines) −26 | W | cited in C# / tests |
| tpov_006b:10ac | 0xED74 | 113 | tpov_009d:14d5 | CHANGED-logic med | see `camp.md` Camp menu | W | CampScreens.Magic (Cast/Memorize/Scribe/Display/Rest); same body, Curse's Display :103a in CampScreens (s131)… | tpov_00e1:1757 | CHANGED-logic med | variant | 82 → 113 instructions (+45 / −14), 8 new branches, calls +5 (3 to Curse-only routines) −3 | W | cited in C# / tests |
| tpov_006b:11ce | 0xEE96 | 104 | tpov_009d:158d | CHANGED-layout | see `camp.md` Alter | W | PoR port (same code) | tpov_00e1:182e | CHANGED-logic med | reuse + PoD layout | same code, 20 record field offsets | W | cited in C# / tests |
| tpov_006b:1326 | 0xEFEE | 84 | tpov_009d:16e5 | CHANGED-layout | see `camp.md` Alter | W | PoR port (same code) | tpov_00e1:196f | CHANGED-logic med | reuse + PoD layout | same code, 18 record field offsets | W | cited in C# / tests |
| tpov_006b:1445 | 0xF10D | 108 | tpov_009d:1864 | CHANGED-logic `low` | see `camp.md` Order | W | RestUi.Order on Curse; diff is only the moved menu table and DS cells (6520 current) — camp Order: pick and p… | tpov_00e1:1ad8 | CHANGED-logic `low` | variant | 102 → 108 instructions (+45 / −39), 6 new branches, calls +3 (2 to Curse-only routines) −5 | W | cited in C# / tests |
| tpov_006b:156e | 0xF236 | 52 | — | NEW |  |  |  | tpov_00e1:1db0 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_006b:15fa | 0xF2C2 | 117 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_006b:172b | 0xF3F3 | 83 | — | NEW |  |  |  | tpov_00e1:2054 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_006b:1807 | 0xF4CF | 45 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_006b:187f | 0xF547 | 13 | tpov_009d:1f02 | CHANGED-layout | FIX: member status okay test (`cotab-fix.md`) | W | CampFix.CanCast | tpov_00e1:2139 | CHANGED-logic med | reuse + PoD layout | same code, 1 record field offset | W | cited in C# / tests |
| tpov_006b:189f | 0xF567 | 133 | — | NEW |  |  |  | — |  | new port |  | W | CampFix.Pools: cure capacity from level 1 slots |
| tpov_006b:1a4e | 0xF716 | 90 | tpov_009d:1fdd | CHANGED-logic med |  | W | CampFix.RollSlots | tpov_00e1:2291 | SAME | variant | 70 → 90 instructions (+20 / −0), 2 new branches, calls +1 | W | cited in C# / tests |
| tpov_006b:1b34 | 0xF7FC | 33 | tpov_009d:208f | CHANGED-layout | FIX: missing HP sum (`cotab-fix.md`) | W | CampFix.Missing | tpov_00e1:2377 | CHANGED-logic med | reuse + PoD layout | same code, 4 record field offsets | W | cited in C# / tests |
| tpov_006b:1b93 | 0xF85B | 161 | tpov_009d:20ed | CHANGED-logic med |  | W | CampFix.RestMinutes | tpov_00e1:23d1 | CHANGED-logic med | variant | 142 → 161 instructions (+42 / −23), 2 new branches | W | CampFix.Pools: Cure Light Wounds dice from Wisdom > 3 members |
| tpov_006b:1d63 | 0xFA2B | 173 | — | NEW |  |  |  | tpov_00e1:25ec | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_006b:1f85 | 0xFC4D | 63 | tpov_009d:2280 | CHANGED-layout |  | W | CampFix.HandOut | tpov_00e1:27c2 | CHANGED-logic | reuse + PoD layout | same code, 6 record field offsets | W | cited in C# / tests |
| tpov_006b:20c8 | 0xFD90 | 453 | — | NEW |  |  |  | tpov_00e1:28fe | CHANGED-logic med | SotSB variant |  | W | CampFix.Pools: per-member remove curse / cure blindness pass |
| tpov_006b:25bd | 0x10285 | 110 | — | NEW |  |  |  | tpov_00e1:2e41 | CHANGED-logic med | SotSB variant |  | W | CampFix.Pools: the needs count |
| tpov_006b:26f2 | 0x103BA | 125 | tpov_009d:2338 | CHANGED-logic `low` | camp FIX (`cotab-fix.md`) | W | CampCare.Fix, CampCare, CampFix.Run | tpov_00e1:2f86 | CHANGED-logic | variant | camp FIX (`cotab-fix.md` "PoD's FIX"); 68 → 125 instructions (+68 / −11), 3 new branches, calls +8 (5 to Curse-only rou… | W | CampFix.Pools (the FIX as PoD has it, a QoL option) + CampCareTests |
| tpov_006b:2829 | 0x104F1 | 192 | tpov_009d:242b | CHANGED-logic `low` | camp menu | W | CampScreens, ClientPlayer, EclVm.RunCampCommand; test | tpov_00e1:30df | CHANGED-logic `low` | variant | camp menu (pod110 README); 206 → 192 instructions (+63 / −77), 8 new branches, calls +6 (6 to Curse-only routines) −10 | W | cited in C# / tests |
| tpov_006b:2a0c | 0x106D4 | 4 | tpov_009d:2610 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00e1:331a | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_006e, segment 2d9e, GAME.OVR 0x10849–0x13CD1: files & saves (17 routines: SAME 1, CHANGED 13, NEW 3)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_006e:0000 | 0x10849 | 316 | tpov_00a1:008b | CHANGED-logic med | character list scan for Add (save and character files) | W | CotabAddSources.List, CotabTextCatalog, CotabRosterFiles.List | tpov_00f8:0016 | CHANGED-logic med | variant | 377 → 316 instructions (+18 / −79), 1 new branch, calls +3 (2 to Curse-only routines) −10 | W | cited in C# / tests |
| tpov_006e:033c | 0x10B85 | 97 | tpov_00a1:0465 | CHANGED-logic `low` |  | W | CotabAddSources, PartyMenuFlow, CotabRosterFiles.List | tpov_00f8:0397 | CHANGED-constants | variant | 169 → 97 instructions (+0 / −72), calls −6 | W | cited in C# / tests |
| tpov_006e:0450 | 0x10C99 | 292 | tpov_00a1:0655 | CHANGED-logic `low` |  | N | DOS save-path/drive check with floppy disk-swap prompts and IOResult retries; the host's save folder replaces… | tpov_00f8:04f3 | CHANGED-logic `low` | not ported (N) | 381 → 292 instructions (+99 / −188), 5 new branches, calls +5 −21 | N | the save-disk prompt (Curse partner N); lane U2 |
| tpov_006e:0723 | 0x10F6C | 74 | tpov_00a1:09fd | CHANGED-logic med | icon picture build: head ORed into the body (EGA OR / AND) | W | CombatArt.Party/CombatArt.Or (EGA path: head pixels ORed into body); Curse keeps only the EGA OR/AND branch —… | tpov_00f8:0937 | CHANGED-logic med | variant | 50 → 74 instructions (+26 / −2), 5 new branches | W | PodMemberIcon.Merge (VGA copy / EGA OR, masks ANDed); oracle + test |
| tpov_006e:07ff | 0x11048 | 179 | tpov_00a1:0a90 | CHANGED-minor | combat icon: builds the record's icon in slot 0xBF through scratch slot 11 | W | CotabSaveGame; oracle | tpov_00f8:09ca | CHANGED-logic | small variant | 183 → 179 instructions (+0 / −4), calls −2 | W | PodMemberIcon.Build, PodCombatDrawer; oracle + test |
| tpov_006e:09f2 | 0x1123B | 63 | tpov_00a1:0c90 | CHANGED-layout |  | W | ClientPlayer.CotabSaved, PartyMenuFlow.CotabDrop, CotabMenuHooks.RosterDeletes; test | tpov_00f8:0c33 | CHANGED-layout | reuse + PoD layout | same code, 3 text | W | cited in C# / tests |
| tpov_006e:0ad8 | 0x11321 | 538 | tpov_00a1:0dfc | CHANGED-logic med | character save (roster file) | W | PartyMenuFlow.CotabRemove, PartyMenuFlow.CotabWriteRoster, PartyMenuFlow.CotabCreate; oracle | tpov_00f8:0da0 | CHANGED-logic med | variant | 546 → 538 instructions (+63 / −71), 2 new branches, calls +4 (1 to Curse-only routines) −7 | W | cited in C# / tests |
| tpov_006e:10ba | 0x11903 | 879 | — | NEW |  |  |  | tpov_00f8:1ceb | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| tpov_006e:1aa3 | 0x122EC | 306 | tpov_00a1:329c | CHANGED-logic | monster loader (MON<d>CHA / ITM / SPC) | W | EclVm.DoAddNpcCotab, EclVm, EclProfiles; test | tpov_00f8:22e6 | CHANGED-logic | variant | 268 → 306 instructions (+46 / −8), 5 new branches, calls +7 (6 to Curse-only routines) −5 | W | cited in C# / tests |
| tpov_006e:1e05 | 0x1264E | 48 | tpov_00a1:357d | CHANGED-logic med |  | W | CombatScreen, EclVm.DoAddNpcCotab, IEclHost | tpov_00f8:25c3 | CHANGED-logic med | variant | 41 → 48 instructions (+11 / −4) | W | cited in C# / tests |
| tpov_006e:1ea6 | 0x126EF | 96 | tpov_00a1:360a | CHANGED-minor | see `start-menu.md` 4. Add, Remove, Drop, View | W | CotabPorImport.RecalcLoad, CotabVmHooks, PartyMenuFlow.CotabAdd; test | tpov_00f8:2676 | CHANGED-logic med | small variant | 98 → 96 instructions (+1 / −3), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_006e:203e | 0x12887 | 736 | tpov_00a1:37b5 | CHANGED-logic `low` | game load (from the party menu) | W | HallBeginLoadedException, EclVm.CotabLoadRecalc, CotabSaveGame; test | tpov_00f8:2813 | CHANGED-logic `low` | variant | 577 → 736 instructions (+339 / −180), 20 new branches, calls +24 (7 to Curse-only routines) −8 | W | cited in C# / tests |
| tpov_006e:2823 | 0x1306C | 64 | tpov_00a1:3dab | CHANGED-constants |  | W | CotabSaveGame.RoomNeeded (0x1A6 a member, 0x3F an item, 9 an effect), asked by ClientPlayer.SaveCotab — save… | tpov_00f8:2de3 | CHANGED-logic med | small variant | same code, 10 record field offsets, 1 constant | W | cited in C# / tests |
| tpov_006e:2989 | 0x131D2 | 691 | tpov_00a1:3f5e | CHANGED-logic `low` | game save | W | CampScreens, ClientPlayer, ClientPlayer.SaveCotab; test | tpov_00f8:2fab | CHANGED-logic `low` | variant | 531 → 691 instructions (+319 / −159), 17 new branches, calls +38 (4 to Curse-only routines) −6 | W | cited in C# / tests |
| tpov_006e:30b1 | 0x138FA | 206 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_006e:3314 | 0x13B5D | 139 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_006e:3484 | 0x13CCD | 4 | tpov_00a1:448b | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00f8:34df | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_0075, segment 30e7, GAME.OVR 0x140E0–0x19C1A: menus, party & creation (22 routines: SAME 1, CHANGED 14, NEW 7)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0075:0015 | 0x140F5 | 87 | tpov_00a7:003c | CHANGED-logic med | free a creature record | — |  | tpov_00ef:0015 | CHANGED-logic med | not ported (N) | 76 → 87 instructions (+15 / −4), 1 new branch, calls +3 (1 to Curse-only routines) −1 | N | free a creature record (FreeMem; Curse partner N) |
| tpov_0075:011f | 0x141FF | 482 | tpov_00a7:01cc | CHANGED-logic `low` | party menu / hall menu | W | ClientPlayer, HallBeginLoadedException, PartyMenuFlow.RunCotab; oracle + test | tpov_00ef:01a1 | CHANGED-logic `low` | variant | 449 → 482 instructions (+237 / −204), 29 new branches, calls +24 (10 to Curse-only routines) −28 | W | cited in C# / tests |
| tpov_0075:06df | 0x147BF | 2574 | tpov_00a7:0752 | CHANGED-logic | Create: character creation | W | CotabCharacterCreation, PartyMenuFlow.CotabCreate, CotabTextCatalog; oracle + test | tpov_00ef:07c6 | CHANGED-logic med | variant | 2873 → 2574 instructions (+177 / −476), 36 new branches, calls +12 (7 to Curse-only routines) −13 | W | cited in C# / tests |
| tpov_0075:21ee | 0x162CE | 107 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0075:23ca | 0x164AA | 107 | tpov_00a7:25da | CHANGED-logic | see `start-menu.md` Drop | W | PartyMenuFlow.CotabDrop | tpov_00ef:23bb | CHANGED-logic | variant | 111 → 107 instructions (+8 / −12), 1 new branch, calls +1 (1 to Curse-only routines) | W | cited in C# / tests |
| tpov_0075:24e6 | 0x165C6 | 23 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0075:2526 | 0x16606 | 122 | tpov_00a7:26f2 | CHANGED-minor |  | W | CotabModify field redraw via PartyMenuFlow.CotabModifyEntry; CotabCharacterCreationProgramTests modify oracle… | tpov_00ef:24e5 | CHANGED-layout | small variant | 120 → 122 instructions (+2 / −0) | W | cited in C# / tests |
| tpov_0075:2668 | 0x16748 | 1319 | tpov_00a7:2830 | CHANGED-logic med | Modify | W | CotabModify, CotabRulesCheck, PartyMenuFlow.CotabModifyEntry; oracle + test | tpov_00ef:2653 | CHANGED-logic med | variant | 1290 → 1319 instructions (+196 / −167), 27 new branches, calls +14 (10 to Curse-only routines) −9 | W | cited in C# / tests |
| tpov_0075:34c0 | 0x175A0 | 254 | tpov_00a7:3648 | CHANGED-logic `low` | see `start-menu.md` Add | W | CotabAddSources, PartyMenuFlow.CotabAdd, CotabStartMenu.AddTest | tpov_00ef:34d7 | CHANGED-logic `low` | variant | 376 → 254 instructions (+31 / −153), 8 new branches, calls +3 (3 to Curse-only routines) −13 | W | cited in C# / tests |
| tpov_0075:3770 | 0x17850 | 104 | tpov_00a7:3a25 | CHANGED-minor | see `start-menu.md` Remove | W | PartyMenuFlow.CotabDrop, PartyMenuFlow.CotabRemove, EclOpcodes; oracle + test | tpov_00ef:38a4 | CHANGED-logic med | small variant | 104 → 104 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_0075:38c5 | 0x179A5 | 64 | — | NEW |  |  |  | tpov_00ef:39e7 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_0075:39a6 | 0x17A86 | 69 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0075:3a62 | 0x17B42 | 76 | tpov_00a7:3b7c | CHANGED-logic med | icon editor: preview draw (recoloured icon) | W | PoR port (same code) | tpov_00ef:3ab2 | CHANGED-logic med | variant | 102 → 76 instructions (+0 / −26), calls −1 | W | cited in C# / tests |
| tpov_0075:3b04 | 0x17BE4 | 218 | tpov_00a7:3c5b | CHANGED-logic | icon recolour into slot 12 from the record | W | oracle | tpov_00ef:3b91 | CHANGED-logic | variant | 200 → 218 instructions (+18 / −0), 2 new branches | W | cited in C# / tests |
| tpov_0075:3d36 | 0x17E16 | 651 | tpov_00a7:3ec6 | CHANGED-logic `low` | icon editor | W | ClientPlayer, PartyMenuFlow.CotabCreate, PartyMenuFlow.CotabIconMenu; oracle + test | tpov_00ef:3dfc | CHANGED-logic `low` | variant | 706 → 651 instructions (+234 / −289), 28 new branches, calls +22 (20 to Curse-only routines) −23 | W | cited in C# / tests |
| tpov_0075:439f | 0x1847F | 49 | tpov_00a7:45c1 | CHANGED-logic med | see `start-menu.md` 3. Create | W | CotabHillsfarImport.ConHpBonus, CotabModify.MinHp, CotabTraining.ConBonus | tpov_00ef:44fd | CHANGED-constants | variant | 92 → 49 instructions (+3 / −46) | W | cited in C# / tests |
| tpov_0075:441e | 0x184FE | 162 | tpov_00a7:4793 | CHANGED-logic `low` | see `start-menu.md` Modify | W | CotabModify.MaxHp | tpov_00ef:4655 | CHANGED-logic `low` | variant | 243 → 162 instructions (+56 / −137), 4 new branches, calls +2 −1 | W | cited in C# / tests |
| tpov_0075:4638 | 0x18718 | 732 | tpov_00a7:4d07 | CHANGED-logic med | Train Character (level up) | W | CotabHillsfarImport, CotabHillsfarImport.DemiHumanLimit, CotabHillsfarImport.TrainSilently; oracle + test | tpov_00ef:4a8e | CHANGED-logic med | variant | 900 → 732 instructions (+151 / −319), 21 new branches, calls +14 (9 to Curse-only routines) −7 | W | cited in C# / tests |
| tpov_0075:4e86 | 0x18F66 | 571 | — | NEW |  |  |  | tpov_00ef:5508 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_0075:5478 | 0x19558 | 150 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0075:5700 | 0x197E0 | 454 | — | NEW |  |  |  | tpov_00ef:5bd6 | SAME | SotSB variant |  | N | joystick calibration (lane M2) |
| tpov_0075:5b36 | 0x19C16 | 4 | tpov_00a7:56b5 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00ef:600c | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_0079, segment 369b, GAME.OVR 0x19F35–0x1A99B: start-up & core, end game (5 routines: SAME 1, CHANGED 2, NEW 2)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0079:0024 | 0x19F59 | 94 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0079:0121 | 0x1A056 | 70 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0079:01d1 | 0x1A106 | 614 | tpov_0060:0054 | CHANGED-logic `low` | game start-up: VM zones, start values, tables | W | CotabProgram.BaseItems, Program.cs, EclMemory.CotabPicturesOn; test | tpov_00a1:0027 | CHANGED-logic `low` | variant | 644 → 614 instructions (+318 / −348), 11 new branches, calls +33 (31 to Curse-only routines) −26 | W | cited in C# / tests |
| tpov_0079:08a7 | 0x1A7DC | 124 | tpov_0060:06e5 | CHANGED-logic `low` |  | W | Program.cs, ExploreScreen.CotabMenu, AreaLoop.LastVmCommand | tpov_00a1:07c2 | CHANGED-logic med | variant | 164 → 124 instructions (+41 / −81), calls +7 (7 to Curse-only routines) −9 | W | cited in C# / tests |
| tpov_0079:0a62 | 0x1A997 | 4 | tpov_00ac:160d | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00a1:09f3 | CHANGED-minor `low` | reuse | [?] via SotSB the Curse partner is tpov_0060:08ec | W | cited in C# / tests |

#### Unit tpov_007c, segment 3742, GAME.OVR 0x1AA42–0x1E359: spells & effects (121 routines: SAME 6, CHANGED 79, NEW 36)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_007c:0014 | 0x1AA56 | 43 | tpov_00c2:569e | CHANGED-logic `low` | spell routine for spell 67 | W | FightSpells.CotabHighRoutine case 0x569E (plain resolution); High_routines_match_DS_72BA — spell 95 item powe… | tpov_00a4:0014 | CHANGED-minor | variant | [?] via SotSB the Curse partner is tpov_00c2:3037; 25 → 43 instructions (+22 / −4), calls +2 −1 | W | cited in C# / tests |
| tpov_007c:0081 | 0x1AAC3 | 12 | tpov_0064:0019 | CHANGED-minor med | CS:1C8D of unit | W | PoR port (same code) | tpov_00a4:007f | CHANGED-minor med | small variant | 11 → 12 instructions (+2 / −1) | W | cited in C# / tests |
| tpov_007c:00a0 | 0x1AAE2 | 23 | tpov_0064:0038 | CHANGED-logic med | see `spells-effects.md` Data-segment cells | W | PoR port (same code) | tpov_00a4:00a0 | SAME | variant | 22 → 23 instructions (+3 / −2) | W | cited in C# / tests |
| tpov_007c:00dd | 0x1AB1F | 12 | tpov_0064:21b2 | CHANGED-minor | effect handler 110 | W | PoR port (same code) | — |  | small variant | 12 → 12 instructions (+1 / −1) | W | cited in C# / tests |
| tpov_007c:00f5 | 0x1AB37 | 11 | tpov_0064:0071 | CHANGED-logic `low` | effect handlers 31, 51, 52, 53 | W | EffectHandlers, EffectHandlers.CotabConfusion | tpov_00a4:0274 | SAME med | variant | 9 → 11 instructions (+6 / −4) | W | cited in C# / tests |
| tpov_007c:0113 | 0x1AB55 | 8 | tpov_0064:0087 | CHANGED-logic med | effect handler 35 | W | EffectHandlers | tpov_00a4:0292 | CHANGED-minor med | variant | 6 → 8 instructions (+2 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:0128 | 0x1AB6A | 8 | tpov_0064:0096 | CHANGED-logic med | effect handler 1 | W | PoR port (same code) | tpov_00a4:02a9 | CHANGED-minor med | variant | 6 → 8 instructions (+2 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:013e | 0x1AB80 | 12 | tpov_0064:00a6 | CHANGED-logic med | effect handler 2 | W | PoR port (same code) | tpov_00a4:02c1 | CHANGED-minor | variant | 10 → 12 instructions (+2 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:017a | 0x1ABBC | 54 | tpov_0064:00dc | CHANGED-logic med |  | W | EffectHandlers, EffectHandlers.CotabSnakes; oracle | tpov_00a4:02ff | CHANGED-layout | variant | 49 → 54 instructions (+11 / −6) | W | cited in C# / tests |
| tpov_007c:020f | 0x1AC51 | 12 | tpov_0064:015f | CHANGED-logic med |  | W | EffectHandlers | tpov_00a4:0394 | CHANGED-minor | variant | 10 → 12 instructions (+2 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:0230 | 0x1AC72 | 10 | — | NEW |  |  |  | tpov_00a4:03b7 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:0244 | 0x1AC86 | 19 | tpov_0064:044a | CHANGED-logic med | effect handler 18 | W | EffectHandlers.CotabOtherFlagAttack, EffectHandlers | tpov_00a4:03d6 | CHANGED-logic med | variant | 18 → 19 instructions (+3 / −2), 1 new branch | W | cited in C# / tests |
| tpov_007c:027e | 0x1ACC0 | 17 | tpov_0064:0224 | CHANGED-logic | effect handlers 8, 45 | W | PoR port (same code) | tpov_00a4:0413 | CHANGED-minor | variant | 15 → 17 instructions (+2 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:02b9 | 0x1ACFB | 17 | tpov_0064:0259 | CHANGED-logic | effect handlers 9, 46 | W | PoR port (same code) | tpov_00a4:0450 | CHANGED-minor | variant | 15 → 17 instructions (+2 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:02f4 | 0x1AD36 | 16 | tpov_0064:028e | CHANGED-logic `low` | effect handler 10 | W | PoR port (same code) | tpov_00a4:048d | CHANGED-logic med | variant | 13 → 16 instructions (+7 / −4), 1 new branch | W | cited in C# / tests |
| tpov_007c:031b | 0x1AD5D | 72 | tpov_0064:02ad | CHANGED-logic med | effect handler 11 | W | PoR port (same code) | tpov_00a4:04b8 | CHANGED-logic | variant | 59 → 72 instructions (+14 / −1), 1 new branch | W | cited in C# / tests |
| tpov_007c:03ff | 0x1AE41 | 4 | tpov_0064:0367 | SAME `low` | effect handler 14 | W | EffectHandlers.CotabTable ids 0x0C / 0x26 empty; cotab_handler_oracle.py (CotabHandlerTableTests) — empty eff… | tpov_00a4:05a3 | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |
| tpov_007c:0406 | 0x1AE48 | 12 | — | NEW |  |  |  | tpov_00a4:05ac | CHANGED-minor | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:0424 | 0x1AE66 | 4 | tpov_0064:03b5 | SAME `low` | effect handler 54; empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00a4:05cc | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |
| tpov_007c:042b | 0x1AE6D | 52 | tpov_0064:03bc | CHANGED-logic `low` | effect handler 15 | W | PoR port (same code) | tpov_00a4:05d5 | CHANGED-logic | variant | 35 → 52 instructions (+24 / −7), 3 new branches, calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_007c:04b3 | 0x1AEF5 | 4 | tpov_0064:0418 | SAME `low` | effect handler 16; empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00a4:065c | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |
| tpov_007c:04ba | 0x1AEFC | 18 | tpov_0064:041f | CHANGED-logic med | effect handler 17 | W | PoR port (same code) | tpov_00a4:0665 | CHANGED-minor med | variant | 13 → 18 instructions (+6 / −1), 1 new branch | W | cited in C# / tests |
| tpov_007c:04f1 | 0x1AF33 | 21 | tpov_0064:216b | CHANGED-logic | effect handler 107 | W | PoR port (same code) | tpov_00a4:069e | CHANGED-minor | variant | [?] via SotSB the Curse partner is tpov_00c2:411c; 19 → 21 instructions (+2 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:051b | 0x1AF5D | 16 | tpov_0064:0480 | CHANGED-logic med | effect handler 20 | W | EffectHandlers | tpov_00a4:06ca | CHANGED-logic med | variant | 15 → 16 instructions (+5 / −4) | W | cited in C# / tests |
| tpov_007c:0542 | 0x1AF84 | 59 | tpov_0064:04b1 | CHANGED-logic `low` | effect handler 21 | W | PoR port (same code) | tpov_00a4:06f5 | CHANGED-logic med | variant | the fight's lost spell (pod110 README); 30 → 59 instructions (+32 / −3), 2 new branches, calls +2 | W | cited in C# / tests |
| tpov_007c:060d | 0x1B04F | 44 | tpov_0064:0517 | CHANGED-logic `low` | effect handler 22 | W | EffectHandlers.CallHandler / Cure.CurePoison via CotabTable id 0x16; cotab_handler_oracle.py — effect handler… | tpov_00a4:077a | CHANGED-logic med | variant | 39 → 44 instructions (+11 / −6), 1 new branch | W | cited in C# / tests |
| tpov_007c:068b | 0x1B0CD | 161 | tpov_0064:0583 | CHANGED-logic med | effect handler 23 | W | EffectHandlers, EffectHandlers.CotabHammerAsProgram | tpov_00a4:080a | CHANGED-logic med | variant | 106 → 161 instructions (+66 / −11), 6 new branches, calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_007c:0886 | 0x1B2C8 | 19 | tpov_0064:06c6 | CHANGED-minor | effect handler 25 | W | EffectHandlers | tpov_00a4:0a03 | CHANGED-minor | small variant | 20 → 19 instructions (+0 / −1) | W | cited in C# / tests |
| tpov_007c:08b6 | 0x1B2F8 | 21 | tpov_0064:06fb | CHANGED-logic | effect handler 26 | W | EffectHandlers | tpov_00a4:0a38 | CHANGED-minor | variant | 18 → 21 instructions (+3 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:0903 | 0x1B345 | 88 | tpov_0064:073f | CHANGED-logic `low` | effect handler 28 | W | EffectHandlers.CotabMirrorImage, EffectHandlers; oracle + test | tpov_00a4:0a83 | CHANGED-logic | variant | 54 → 88 instructions (+44 / −10), 7 new branches | W | cited in C# / tests |
| tpov_007c:09e5 | 0x1B427 | 14 | tpov_0064:07c0 | CHANGED-logic `low` | effect handler 29 | W | PoR port (same code) | tpov_00a4:0b5d | CHANGED-logic med | variant | 13 → 14 instructions (+8 / −7), 1 new branch | W | cited in C# / tests |
| tpov_007c:0a11 | 0x1B453 | 58 | tpov_0064:07e8 | CHANGED-logic med | effect handler 30 | W | PoR port (same code) | tpov_00a4:0b8f | CHANGED-logic med | variant | 54 → 58 instructions (+20 / −16), 1 new branch | W | cited in C# / tests |
| tpov_007c:0aea | 0x1B52C | 77 | tpov_0064:2a19 | CHANGED-logic | effect handler 87 | W | EffectHandlers.CotabDispelEvil, EffectHandlers; oracle + test | tpov_00a4:0c8b | CHANGED-minor | variant | 71 → 77 instructions (+10 / −4), 1 new branch | W | cited in C# / tests |
| tpov_007c:0bb2 | 0x1B5F4 | 14 | tpov_0064:0951 | CHANGED-logic med | effect handler 33 | W | PoR port (same code) | tpov_00a4:0d51 | CHANGED-minor | variant | 10 → 14 instructions (+4 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:0be1 | 0x1B623 | 26 | tpov_0064:0974 | CHANGED-logic med | effect handler 34 | W | PoR port (same code) | tpov_00a4:0d82 | CHANGED-minor | variant | 22 → 26 instructions (+8 / −4), 1 new branch | W | cited in C# / tests |
| tpov_007c:0c4a | 0x1B68C | 185 | tpov_0064:09d9 | CHANGED-logic med |  | W | EffectHandlers.CotabConfusion, EffectHandlers; oracle + test | tpov_00a4:0ded | CHANGED-layout | variant | 167 → 185 instructions (+36 / −18), 1 new branch | W | cited in C# / tests |
| tpov_007c:0e16 | 0x1B858 | 8 | tpov_0064:0b6f | CHANGED-logic med | effect handler 36 | W | PoR port (same code) | tpov_00a4:0fb9 | CHANGED-minor med | variant | 6 → 8 instructions (+2 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:0e2d | 0x1B86F | 13 | tpov_0064:0b80 | CHANGED-logic med | effect handler 37 | W | EffectHandlers | tpov_00a4:0fd2 | CHANGED-minor | variant | 10 → 13 instructions (+3 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:0e5b | 0x1B89D | 46 | tpov_0064:0ba5 | CHANGED-logic med | effect handler 39 | W | PoR port (same code) | tpov_00a4:1002 | CHANGED-constants | variant | 37 → 46 instructions (+11 / −2), 1 new branch | W | cited in C# / tests |
| tpov_007c:0ed5 | 0x1B917 | 19 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:0f0c | 0x1B94E | 44 | tpov_0064:0f06 | CHANGED-logic med | see `spells-effects.md` Missile dodge | W | PoR port (same code) | tpov_00a4:1308 | CHANGED-minor | variant | 41 → 44 instructions (+8 / −5) | W | cited in C# / tests |
| tpov_007c:0f85 | 0x1B9C7 | 36 | tpov_0064:0f77 | CHANGED-layout | see `spells-effects.md` Handlers 1–72 | W | PoR port (same code) | tpov_00a4:1381 | CHANGED-logic med | reuse + PoD layout | same code, 4 record field offsets | W | cited in C# / tests |
| tpov_007c:0fee | 0x1BA30 | 28 | tpov_0064:0fe0 | CHANGED-logic med | effect handler 41 | W | PoR port (same code) | tpov_00a4:13e5 | CHANGED-minor | variant | 24 → 28 instructions (+6 / −2), 1 new branch | W | cited in C# / tests |
| tpov_007c:1030 | 0x1BA72 | 15 | tpov_0064:101b | CHANGED-logic med | effect handler 42 | W | PoR port (same code) | tpov_00a4:1429 | CHANGED-logic med | variant | 8 → 15 instructions (+7 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:105c | 0x1BA9E | 62 | tpov_0064:1038 | CHANGED-logic `low` | effect handler 43 | W | PoR port (same code) | tpov_00a4:145f | CHANGED-layout | variant | 60 → 62 instructions (+18 / −16), 1 new branch, calls +1 −1 | W | cited in C# / tests |
| tpov_007c:10f1 | 0x1BB33 | 68 | tpov_0064:10c2 | CHANGED-logic `low` | effect handler 44 | W | PoR port (same code) | tpov_00a4:14f4 | CHANGED-logic | variant | 59 → 68 instructions (+28 / −19), 3 new branches, calls +1 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_007c:119e | 0x1BBE0 | 13 | tpov_0064:11a2 | CHANGED-logic `low` | effect handler 48 | W | EffectHandlers | tpov_00a4:159e | CHANGED-minor | variant | [?] via SotSB the Curse partner is tpov_0064:1153; 13 → 13 instructions (+5 / −5), 2 new branches | W | cited in C# / tests |
| tpov_007c:11c1 | 0x1BC03 | 13 | — | NEW |  |  |  | tpov_00a4:15c3 | CHANGED-minor | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:11e4 | 0x1BC26 | 33 | tpov_0064:11c9 | CHANGED-logic med | effect handler 49 | W | EffectHandlers | tpov_00a4:15e8 | CHANGED-logic | variant | 28 → 33 instructions (+7 / −2), 1 new branch | W | cited in C# / tests |
| tpov_007c:1237 | 0x1BC79 | 22 | tpov_0064:1243 | CHANGED-logic med |  | W | EffectHandlers | tpov_00a4:163d | CHANGED-logic med | variant | [?] via SotSB the Curse partner is tpov_0064:1212; 20 → 22 instructions (+5 / −3), 1 new branch | W | cited in C# / tests |
| tpov_007c:126e | 0x1BCB0 | 22 | tpov_0064:1212 | CHANGED-logic med |  | W | EffectHandlers | tpov_00a4:1678 | CHANGED-logic med | variant | [?] via SotSB the Curse partner is tpov_0064:1243; 20 → 22 instructions (+5 / −3), 1 new branch | W | cited in C# / tests |
| tpov_007c:12a5 | 0x1BCE7 | 4 | tpov_0064:1274 | SAME `low` | effect handler 55; empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00a4:16b3 | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |
| tpov_007c:12ac | 0x1BCEE | 31 | tpov_0064:127b | CHANGED-logic `low` | effect handler 56 | W | PoR port (same code) | tpov_00a4:16bc | CHANGED-minor | variant | 15 → 31 instructions (+18 / −2), 2 new branches, calls +1 | W | cited in C# / tests |
| tpov_007c:12f6 | 0x1BD38 | 20 | — | NEW |  |  |  | tpov_00a4:1708 | CHANGED-logic | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:134e | 0x1BD90 | 179 | tpov_00c2:585e | CHANGED-logic `low` | effect handler 83 | W | EffectHandlers.CotabStoningGaze, EffectHandlers, EffectTexts.CotabGazes; oracle | tpov_00a4:1762 | CHANGED-logic | variant | 181 → 179 instructions (+53 / −55), 3 new branches, calls +3 | W | cited in C# / tests |
| tpov_007c:152f | 0x1BF71 | 4 | tpov_0064:129a | CHANGED-logic `low` | effect handler 58 | W | EffectHandlers | tpov_00a4:1927 | CHANGED-minor `low` | variant | 10 → 4 instructions (+0 / −6) | W | cited in C# / tests |
| tpov_007c:1536 | 0x1BF78 | 44 | — | NEW |  |  |  | tpov_00a4:1930 | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:15aa | 0x1BFEC | 8 | tpov_0064:12ba | CHANGED-logic `low` | effect handler 59 | W | PoR port (same code) | — |  | variant | 15 → 8 instructions (+1 / −8), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_007c:15b8 | 0x1BFFA | 41 | tpov_0064:132b | CHANGED-logic med | effect handler 61 | W | PoR port (same code) | tpov_00a4:1974 | CHANGED-logic | variant | 36 → 41 instructions (+9 / −4), 2 new branches | W | cited in C# / tests |
| tpov_007c:161f | 0x1C061 | 35 | tpov_0064:1386 | CHANGED-logic med | effect handler 62 | W | PoR port (same code) | tpov_00a4:19d7 | CHANGED-minor | variant | 29 → 35 instructions (+12 / −6), 1 new branch | W | cited in C# / tests |
| tpov_007c:1672 | 0x1C0B4 | 20 | tpov_0064:13ca | CHANGED-logic med |  | W | EffectHandlers.CotabSpellLevel, EffectHandlers; test | tpov_00a4:1a2c | CHANGED-logic | variant | 17 → 20 instructions (+4 / −1), 2 new branches | W | cited in C# / tests |
| tpov_007c:16ab | 0x1C0ED | 70 | tpov_0064:1407 | CHANGED-logic `low` | see `spells-effects.md` Handlers 1–72 | W | EffectHandlers.PoisonAttack; called by handlers :1520/:1534/:1548/:1671 run by cotab_handler_oracle.py — pois… | tpov_00a4:1a67 | CHANGED-logic med | variant | 59 → 70 instructions (+28 / −17), 1 new branch, calls +3 −2 | W | cited in C# / tests |
| tpov_007c:1760 | 0x1C1A2 | 14 | tpov_0064:1548 | CHANGED-logic med | effect handler 66 | W | PoR port (same code) | tpov_00a4:1b49 | CHANGED-minor | variant | 10 → 14 instructions (+6 / −2), 1 new branch | W | cited in C# / tests |
| tpov_007c:178e | 0x1C1D0 | 37 | tpov_0064:1636 | CHANGED-logic `low` | effect handler 68 | W | EffectHandlers | tpov_00a4:1b79 | CHANGED-minor | variant | [?] via SotSB the Curse partner is tpov_0064:14ae; 21 → 37 instructions (+22 / −6), 1 new branch, calls +3 −1 | W | cited in C# / tests |
| tpov_007c:17f2 | 0x1C234 | 32 | tpov_0064:1db2 | CHANGED-logic med | effect handler 94 | W | EffectHandlers.CallMoreHandlers via CotabTable id 0x5E; cotab_handler_oracle.py — effect handler 0x5E (PoR 94) | tpov_00a4:2be7 | CHANGED-logic med | variant | 29 → 32 instructions (+9 / −6), 1 new branch | W | cited in C# / tests |
| tpov_007c:1841 | 0x1C283 | 32 | tpov_0064:1a14 | CHANGED-logic med | effect handler 96 | W | EffectHandlers | — |  | variant | 24 → 32 instructions (+10 / −2), 2 new branches | W | cited in C# / tests |
| tpov_007c:18ad | 0x1C2EF | 87 | tpov_0064:1595 | CHANGED-logic `low` |  | W | EffectHandlers, EffectHandlers.CotabFeebleminded; oracle | tpov_00a4:21bc | CHANGED-logic med | variant | 57 → 87 instructions (+36 / −6), 3 new branches | W | cited in C# / tests |
| tpov_007c:19aa | 0x1C3EC | 26 | — | NEW |  |  |  | tpov_00a4:2284 | CHANGED-minor | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:1a05 | 0x1C447 | 129 | tpov_00c2:62a4 | CHANGED-logic `low` |  | W | EffectHandlers.CotabParalysingGaze, EffectHandlers | tpov_00a4:22e4 | CHANGED-logic | variant | 105 → 129 instructions (+50 / −26), 3 new branches, calls +4 −2 | W | cited in C# / tests |
| tpov_007c:1b4e | 0x1C590 | 15 | — | NEW |  |  |  | tpov_00a4:240f | CHANGED-layout | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:1b7a | 0x1C5BC | 4 | — | NEW |  |  |  | tpov_00a4:243b | CHANGED-minor `low` | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:1b81 | 0x1C5C3 | 15 | — | NEW |  |  |  | tpov_00a4:2444 | CHANGED-minor | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:1ba0 | 0x1C5E2 | 11 | — | NEW |  |  |  | tpov_00a4:2465 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:1bba | 0x1C5FC | 39 | — | NEW |  |  |  | tpov_00a4:2497 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:1c1f | 0x1C661 | 11 | — | NEW |  |  |  | tpov_00a4:24f7 | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:1c42 | 0x1C684 | 110 | tpov_0064:17b3 | CHANGED-logic med |  | W | EffectHandlers, EffectHandlers.CotabBerserkFight, Fight.CotabDropSideEffect; oracle | tpov_00a4:250d | CHANGED-logic | variant | 92 → 110 instructions (+28 / −10) | W | cited in C# / tests |
| tpov_007c:1da3 | 0x1C7E5 | 8 | — | NEW |  |  |  | tpov_00a4:2674 | CHANGED-minor med | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:1db6 | 0x1C7F8 | 107 | — | NEW |  |  |  | tpov_00a4:2689 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:1ec3 | 0x1C905 | 27 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:1f06 | 0x1C948 | 27 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:1f52 | 0x1C994 | 31 | tpov_0064:2356 | CHANGED-logic `low` | effect handler 119 | W | PoR port (same code) | — |  | variant | 25 → 31 instructions (+13 / −7), calls +2 | W | cited in C# / tests |
| tpov_007c:1fa3 | 0x1C9E5 | 14 | — | NEW |  |  |  | tpov_00a4:2b56 | CHANGED-minor | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:1fbe | 0x1CA00 | 27 | — | NEW |  |  |  | tpov_00a4:2b73 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:2003 | 0x1CA45 | 28 | tpov_0064:1a55 | CHANGED-logic | effect handler 89 | W | PoR port (same code) | tpov_00a4:2b94 | CHANGED-minor | variant | 25 → 28 instructions (+3 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:2054 | 0x1CA96 | 11 | tpov_0064:1e06 | CHANGED-logic `low` | effect handler 95 | W | EffectHandlers | tpov_00a4:2eb6 | CHANGED-minor | variant | [?] via SotSB the Curse partner is tpov_0064:214f; 23 → 11 instructions (+2 / −14), calls +1 −2 | W | cited in C# / tests |
| tpov_007c:206a | 0x1CAAC | 8 | tpov_0064:215d | CHANGED-calls med | effect handler 106 | W | PoR port (same code) | tpov_00a4:2ece | CHANGED-logic med | small variant | same code, 1 text; calls +1 −1 | W | cited in C# / tests |
| tpov_007c:2078 | 0x1CABA | 54 | — | NEW |  |  |  | tpov_00a4:2eef | SAME | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:2100 | 0x1CB42 | 22 | tpov_0064:25d0 | CHANGED-logic | effect handler 124 | W | PoR port (same code) | tpov_00a4:2f77 | CHANGED-minor | variant | [?] via SotSB the Curse partner is tpov_0064:216b; 19 → 22 instructions (+3 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:212c | 0x1CB6E | 52 | tpov_0064:1e42 | CHANGED-logic | effect handler 97 | W | PoR port (same code) | tpov_00a4:2fc4 | SAME | variant | 48 → 52 instructions (+4 / −0), 1 new branch | W | cited in C# / tests |
| tpov_007c:21ad | 0x1CBEF | 15 | tpov_0064:2623 | CHANGED-logic med |  | W | EffectHandlers | tpov_00a4:3045 | CHANGED-minor | variant | [?] via SotSB the Curse partner is tpov_0064:21b2; 15 → 15 instructions (+4 / −4), 2 new branches | W | cited in C# / tests |
| tpov_007c:21cc | 0x1CC0E | 18 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:2209 | 0x1CC4B | 75 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:22cd | 0x1CD0F | 191 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:24f9 | 0x1CF3B | 292 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:2827 | 0x1D269 | 15 | tpov_0064:194c | CHANGED-logic `low` | effect handler 80 | W | PoR port (same code) | — |  | variant | 20 → 15 instructions (+4 / −9), 1 new branch, calls +1 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_007c:284f | 0x1D291 | 15 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:2877 | 0x1D2B9 | 8 | tpov_0064:2750 | CHANGED-logic `low` |  | W | EffectHandlers | tpov_00a4:3066 | CHANGED-logic `low` | variant | [?] via SotSB the Curse partner is tpov_0064:21c9; 24 → 8 instructions (+0 / −16), calls +1 (1 to Curse-only routines)… | W | cited in C# / tests |
| tpov_007c:2885 | 0x1D2C7 | 38 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:28ea | 0x1D32C | 38 | tpov_0064:277c | CHANGED-logic `low` |  | W | EffectHandlers | tpov_00a4:35b2 | CHANGED-logic med | variant | 18 → 38 instructions (+22 / −2), 2 new branches, calls +2 | W | cited in C# / tests |
| tpov_007c:295c | 0x1D39E | 11 | tpov_0064:27cc | CHANGED-logic `low` |  | W | EffectHandlers | tpov_00a4:3619 | SAME med | variant | 7 → 11 instructions (+6 / −2), calls +1 | W | cited in C# / tests |
| tpov_007c:297a | 0x1D3BC | 85 | tpov_0064:27e0 | CHANGED-logic med |  | W | CombatMap.SecondListed, EffectHandlers.CotabBerserk, EffectHandlers | tpov_00a4:3637 | CHANGED-logic | variant | 72 → 85 instructions (+21 / −8) | W | cited in C# / tests |
| tpov_007c:2a92 | 0x1D4D4 | 38 | tpov_0064:28d0 | CHANGED-logic `low` | effect handler 137 | W | EffectHandlers | — |  | variant | 15 → 38 instructions (+27 / −4), 2 new branches, calls +3 −1 | W | cited in C# / tests |
| tpov_007c:2af7 | 0x1D539 | 20 | tpov_0064:28ef | CHANGED-logic `low` |  | W | EffectHandlers | tpov_00a4:3784 | CHANGED-logic `low` | variant | 27 → 20 instructions (+7 / −14), calls +1 −1 | W | cited in C# / tests |
| tpov_007c:2b2a | 0x1D56C | 20 | tpov_0064:2932 | CHANGED-minor med |  | W | EffectHandlers | tpov_00a4:37d5 | CHANGED-minor | small variant | 16 → 20 instructions (+4 / −0) | W | cited in C# / tests |
| tpov_007c:2b79 | 0x1D5BB | 54 | tpov_0064:2975 | CHANGED-logic med |  | W | EffectHandlers.CotabFireShield, EffectHandlers; oracle + test | tpov_00a4:3826 | CHANGED-logic med | variant | 49 → 54 instructions (+17 / −12), 2 new branches | W | cited in C# / tests |
| tpov_007c:2c10 | 0x1D652 | 27 | — | NEW |  |  |  | tpov_00a4:38bd | SAME | SotSB variant |  | W | cited in C# / tests |
| tpov_007c:2c72 | 0x1D6B4 | 194 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:2e7e | 0x1D8C0 | 36 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:2ee2 | 0x1D924 | 222 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:30df | 0x1DB21 | 10 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:30fe | 0x1DB40 | 64 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:319d | 0x1DBDF | 11 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:31bc | 0x1DBFE | 38 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:3221 | 0x1DC63 | 10 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:3240 | 0x1DC82 | 24 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_007c:326a | 0x1DCAC | 8 | tpov_0064:214f | CHANGED-calls med | effect handler 105 | W | PoR port (same code) | — |  | small variant | same code, 1 text; calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_007c:3278 | 0x1DCBA | 9 | tpov_0064:1d98 | CHANGED-logic med | effect handler 93 | W | PoR port (same code) | — |  | variant | 12 → 9 instructions (+1 / −4) | W | cited in C# / tests |
| tpov_007c:328d | 0x1DCCF | 4 | tpov_0064:2ad1 | SAME `low` | effect handlers 5, 13, 19, 24, 27, 60, 63, 92, 127; empty routine (unit init or empty han… | W | PoR port (same code) | tpov_00a4:38ff | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |
| tpov_007c:3294 | 0x1DCD6 | 38 | tpov_0064:26d3 | CHANGED-logic med | effect handlers 128, 129, 130, 133, 134, 136, 138, 139 | W | CotabItemHandler.ItemPowerHandler, CotabItemHandler.Run, CotabVenues.RemoveCurse; test | tpov_00a4:3908 | CHANGED-minor | variant | 50 → 38 instructions (+6 / −18), calls −1 | W | cited in C# / tests |
| tpov_007c:32f6 | 0x1DD38 | 484 | tpov_0064:2ad8 | CHANGED-logic | see `por-art-formats.md` Amiga program reads (s19; hunks numbered from 0 in file order) | W | EffectHandlers; oracle + test | tpov_00a4:3969 | CHANGED-logic | variant | 560 → 484 instructions (+0 / −76) | W | cited in C# / tests |
| tpov_007c:3913 | 0x1E355 | 4 | tpov_0064:31ec | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00a4:3f20 | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |

#### Unit tpov_00a1, segment 3ad4, GAME.OVR 0x1E642–0x2358A: combat (44 routines: SAME 2, CHANGED 33, NEW 9)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00a1:0000 | 0x1E642 | 144 | tpov_008d:0000 | CHANGED-logic med | start of round (per creature) | W | FightRules.Initiative, FightRules; test | tpov_00c9:0000 | CHANGED-logic med | variant | 94 → 144 instructions (+58 / −8), 7 new branches, calls +2 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00a1:019c | 0x1E7DE | 76 | tpov_008d:0192 | CHANGED-logic `low` | see `combat-format.md` Damage | W | Fight.WeaponDamageCotab; oracle | tpov_00c9:014c | CHANGED-logic med | variant | 73 → 76 instructions (+35 / −32), 2 new branches, calls +1 −1 | W | cited in C# / tests |
| tpov_00a1:0321 | 0x1E963 | 342 | tpov_008d:0318 | CHANGED-logic | see `combat-format.md` What a hit does | W | CombatChooser.MessageUnit, Fight.HitCotab | tpov_00c9:02d5 | CHANGED-logic | variant | 333 → 342 instructions (+18 / −9), 2 new branches, calls +2 −1 | W | cited in C# / tests |
| tpov_00a1:067f | 0x1ECC1 | 89 | tpov_008d:065d | CHANGED-minor | see `combat-format.md` Attacks | W | oracle | tpov_00c9:060e | CHANGED-logic | small variant | 87 → 89 instructions (+2 / −0) | W | cited in C# / tests |
| tpov_00a1:076d | 0x1EDAF | 194 | tpov_008d:0748 | CHANGED-calls | one-square move (cost, step) | W | ShownMoves.StepCotab, CombatChooser, CombatChooser.CotabAiStepInstructions; oracle + test | tpov_00c9:06f7 | CHANGED-logic | small variant | same code, 4 array base not in the data maps, 14 record field offsets, 1 constant; calls +1 −1 | W | cited in C# / tests |
| tpov_00a1:0979 | 0x1EFBB | 372 | tpov_008d:0954 | CHANGED-logic med | see `combat-format.md` Open `low` | W | FightMenu.MoveCotab, FightMoves.FreeAttacksCotab, IFightMoves; oracle + test | tpov_00c9:0902 | CHANGED-logic med | variant | 334 → 372 instructions (+66 / −28), 6 new branches, calls +3 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_00a1:0daa | 0x1F3EC | 73 | tpov_008d:0d1b | CHANGED-minor | see `combat-format.md` Open `low` | W | FightMenu.MoveCotab, FightMenu; oracle + test | tpov_00c9:0d3b | CHANGED-logic | small variant | 72 → 73 instructions (+2 / −1), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00a1:0e67 | 0x1F4A9 | 96 | tpov_008d:0dd4 | CHANGED-logic med | see `combat-format.md` Start of round | W | FightRules.RecalcAttacksLeft, MonsterAi.EquipWeaponCotab; oracle | tpov_00c9:0df9 | CHANGED-minor | variant | 105 → 96 instructions (+7 / −16), 1 new branch | W | cited in C# / tests |
| tpov_00a1:0f85 | 0x1F5C7 | 17 | tpov_008d:0f0d | SAME | see `combat-format.md` Start of round | W | PoR port (same code) | tpov_00c9:0f12 | CHANGED-minor med | reuse | data / strings moved (1) | W | cited in C# / tests |
| tpov_00a1:0fae | 0x1F5F0 | 79 | tpov_008d:1143 | CHANGED-logic med | see `combat-menu.md` Combat record and DS cells used here | W | oracle + test | tpov_00c9:1144 | CHANGED-logic `low` | variant | 56 → 79 instructions (+27 / −4), 2 new branches | W | cited in C# / tests |
| tpov_00a1:10d8 | 0x1F71A | 221 | tpov_008d:1228 | CHANGED-logic med | see `combat-format.md` Attacks | W | CombatChooser.MessageUnit, CombatChooser, MonsterAi.IsClericCotab; oracle + test | — |  | variant | 190 → 221 instructions (+66 / −35), 6 new branches, calls +5 −2 | W | cited in C# / tests |
| tpov_00a1:1329 | 0x1F96B | 74 | tpov_008d:1433 | CHANGED-logic med | see `combat-menu.md` Turn undead , cleric) | W | MonsterAi.IsClericCotab; oracle | — |  | variant | 62 → 74 instructions (+15 / −3), 4 new branches | W | cited in C# / tests |
| tpov_00a1:1403 | 0x1FA45 | 353 | tpov_008d:14eb | CHANGED-logic | see `combat-format.md` Attacks | W | Fight.RollAttacksCotab | tpov_00c9:11dd | CHANGED-logic | variant | 373 → 353 instructions (+22 / −42), 3 new branches, calls +3 −3 | W | cited in C# / tests |
| tpov_00a1:182a | 0x1FE6C | 52 | tpov_008d:194d | CHANGED-minor | see `combat-format.md` Attacks | W | Fight.NoteAttackDirectionCotab, Fight, Fight.NoteSeam; oracle | tpov_00c9:1638 | CHANGED-minor | small variant | 53 → 52 instructions (+0 / −1) | W | cited in C# / tests |
| tpov_00a1:18b9 | 0x1FEFB | 301 | tpov_008d:19db | CHANGED-logic | see `combat-format.md` Attacks | W | CombatChooser, EffectHandlers.CotabHoldAttack, Fight.MakeAttackCotab; oracle + test | tpov_00c9:16c7 | CHANGED-logic med | variant | 267 → 301 instructions (+40 / −6), 6 new branches | W | cited in C# / tests |
| tpov_00a1:1c3e | 0x20280 | 77 | tpov_008d:1ced | CHANGED-constants | see `combat-format.md` Range penalty | W | Fight | tpov_00c9:1a82 | CHANGED-logic | small variant | same code, 1 array base not in the data map, 1 record field offset | W | cited in C# / tests |
| tpov_00a1:1cf8 | 0x2033A | 105 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00a1:1e3e | 0x20480 | 87 | tpov_008d:201c | CHANGED-logic `low` | see `combat-menu.md` The player's aim for a spell | W | FightMenu._cotabAimTakesCreature, FightMenu.CotabAimNoCreatureSpell, FightMenu.CotabAimStepAtCast; oracle + t… | tpov_00c9:1d7c | CHANGED-logic `low` | variant | 175 → 87 instructions (+15 / −103), 1 new branch, calls +4 (4 to Curse-only routines) −9 | W | cited in C# / tests |
| tpov_00a1:1f46 | 0x20588 | 513 | tpov_008d:2231 | CHANGED-logic med | see `combat-menu.md` The player's aim for a spell | W | EffectHandlers.CotabSpecialPick, EffectHandlers, FightMenu; oracle + test | tpov_00c9:1fa1 | CHANGED-logic | variant | 483 → 513 instructions (+55 / −25), 10 new branches, calls +3 (1 to Curse-only routines) | W | cited in C# / tests |
| tpov_00a1:24cd | 0x20B0F | 201 | tpov_008d:276d | CHANGED-logic med | AI: spell choice and cast | W | CombatChooser, EffectHandlers; oracle + test | tpov_00c9:2558 | CHANGED-logic | variant | 132 → 201 instructions (+69 / −0), 4 new branches, calls +1 | W | cited in C# / tests |
| tpov_00a1:2720 | 0x20D62 | 72 | tpov_008d:28d7 | CHANGED-logic med | see `combat-format.md` Backstab | W | Fight.IsBackstabCotab; oracle | tpov_00c9:2783 | CHANGED-logic med | variant | 73 → 72 instructions (+16 / −17), 2 new branches, calls +3 −1 | W | cited in C# / tests |
| tpov_00a1:27fa | 0x20E3C | 128 | tpov_008d:2bf1 | CHANGED-logic med | see `combat-menu.md` A missile | W | CombatChooser.FlightCotab, Fight.MissileFlightCotab, Fight; oracle + test | tpov_00c9:2872 | CHANGED-logic med | variant | 212 → 128 instructions (+6 / −90), calls +5 (1 to Curse-only routines) −10 | W | cited in C# / tests |
| tpov_00a1:2939 | 0x20F7B | 53 | tpov_008d:2e00 | CHANGED-logic | see `combat-format.md` Enemy hit points | W | PoR port (same code) | tpov_00c9:2a58 | CHANGED-logic med | variant | 50 → 53 instructions (+3 / −0), 1 new branch | W | cited in C# / tests |
| tpov_00a1:29d4 | 0x21016 | 43 | tpov_008d:2e8f | CHANGED-minor | see `combat-map.md` Moves (stub | W | oracle | tpov_00c9:2ae2 | CHANGED-logic med | small variant | 44 → 43 instructions (+0 / −1), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00a1:2a57 | 0x21099 | 32 | tpov_008d:2f1f | CHANGED-logic `low` | see `combat-menu.md` Move | W | FightMenu.CotabNoMagicCell | tpov_00c9:2b73 | CHANGED-logic `low` | variant | 67 → 32 instructions (+4 / −39), calls −2 | W | cited in C# / tests |
| tpov_00a1:2abb | 0x210FD | 190 | tpov_008d:3027 | CHANGED-logic `low` | see `combat-menu.md` Aim | W | FightMenu._cotabAimTakesCreature, FightMenu | tpov_00c9:2c85 | CHANGED-logic `low` | variant | 177 → 190 instructions (+74 / −61), 8 new branches, calls +9 (4 to Curse-only routines) −11 | W | cited in C# / tests |
| tpov_00a1:2ca5 | 0x212E7 | 116 | tpov_008d:31d8 | CHANGED-logic | see `combat-menu.md` Target | W | FightMenu; oracle + test | tpov_00c9:2e7c | CHANGED-logic | variant | 132 → 116 instructions (+0 / −16), calls +1 (1 to Curse-only routines) −3 | W | cited in C# / tests |
| tpov_00a1:2de8 | 0x2142A | 505 | tpov_008d:3395 | CHANGED-logic `low` | see `combat-menu.md` Manual | W | FightMenu.CotabManual, FightMenu, FightSpells.CotabDimensionDoor; oracle + test | tpov_00c9:302d | CHANGED-logic `low` | variant | 489 → 505 instructions (+190 / −174), 7 new branches, calls +10 (5 to Curse-only routines) −11 | W | cited in C# / tests |
| tpov_00a1:30f0 | 0x21732 | 481 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00a1:3344 | 0x21986 | 192 | tpov_008d:3932 | CHANGED-logic med | see `combat-menu.md` Aim | W | FightMenu.AimStepIndex | tpov_00c9:3610 | CHANGED-logic med | variant | 147 → 192 instructions (+56 / −11), 4 new branches, calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00a1:349f | 0x21AE1 | 77 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00a1:3586 | 0x21BC8 | 125 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00a1:3713 | 0x21D55 | 370 | tpov_008d:3b25 | CHANGED-logic `low` | see `combat-format.md` Attacks | W | CombatChooser, CombatScreen.AimMenuRepeatKey, CombatScreen.CotabAimMenuKey; oracle + test | tpov_00c9:37db | CHANGED-logic med | variant | 315 → 370 instructions (+184 / −129), 12 new branches, calls +11 (2 to Curse-only routines) −13 | W | cited in C# / tests |
| tpov_00a1:3b4f | 0x22191 | 178 | tpov_008d:3e44 | CHANGED-logic | see `combat-format.md` Attacks | W | EffectHandlers.CotabArenaNil; oracle + test | tpov_00c9:3bf1 | CHANGED-logic med | variant | 159 → 178 instructions (+26 / −7), 3 new branches | W | cited in C# / tests |
| tpov_00a1:3d7e | 0x223C0 | 76 | tpov_008d:48d9 | CHANGED-minor med | Alt-X debugging switch | W | ExploreScreen, ExploreScreen.AltXAllowed, FightMenu; oracle + test | tpov_00c9:3e2d | CHANGED-logic med | small variant | 76 → 76 instructions (+1 / −1) | W | cited in C# / tests |
| tpov_00a1:3e58 | 0x2249A | 361 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00a1:41ef | 0x22831 | 97 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00a1:4334 | 0x22976 | 550 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00a1:48b2 | 0x22EF4 | 57 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00a1:4943 | 0x22F85 | 102 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00a1:4a85 | 0x230C7 | 38 | tpov_008d:4159 | CHANGED-logic med |  | W | EffectHandlers.CotabRay | — |  | variant | 38 → 38 instructions (+6 / −6) | W | cited in C# / tests |
| tpov_00a1:4aee | 0x23130 | 68 | tpov_008d:41c1 | CHANGED-logic med |  | W | EffectHandlers.CotabSpecials rays 0x57 search (cites :41c1(0/1)); cotab_handler_oracle.py — rays' target sear… | — |  | variant | 63 → 68 instructions (+13 / −8) | W | cited in C# / tests |
| tpov_00a1:4c33 | 0x23275 | 326 | tpov_008d:42f2 | CHANGED-logic med | monster special: disintegration ray | W | EffectHandlers.CotabRays, EffectHandlers, EffectTexts.CotabGazes; oracle | — |  | variant | 312 → 326 instructions (+76 / −62), 3 new branches | W | cited in C# / tests |
| tpov_00a1:4f44 | 0x23586 | 4 | tpov_008d:49b3 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_00c9:3f03 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_00aa, segment 3fc9, GAME.OVR 0x23891–0x27500: shops, items & treasure, menus, party & creation (33 routines: SAME 2, CHANGED 23, NEW 8)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00aa:0041 | 0x238D2 | 610 | tpov_00af:0081 | CHANGED-logic `low` | see `start-menu.md` 3. Create | W | CotabTextCatalog.Image; oracle + test | tpov_0100:0041 | CHANGED-logic | variant | 535 → 610 instructions (+357 / −282), 15 new branches, calls +14 (1 to Curse-only routines) −6 | W | cited in C# / tests |
| tpov_00aa:063d | 0x23ECE | 89 | tpov_00af:0596 | CHANGED-logic med | see `start-menu.md` 4. Add, Remove, Drop, View | W | CotabTextCatalog.CoinKey; oracle + test | tpov_0100:063a | CHANGED-constants | variant | 79 → 89 instructions (+31 / −21), 1 new branch, calls +1 | W | cited in C# / tests |
| tpov_00aa:070c | 0x23F9D | 28 | — | NEW |  |  |  | tpov_0100:0709 | SAME | SotSB variant |  | W | cited in C# / tests |
| tpov_00aa:0791 | 0x24022 | 377 | — | NEW |  |  |  | tpov_0100:078e | CHANGED-logic | SotSB variant |  | W | cited in C# / tests |
| tpov_00aa:0ae5 | 0x24376 | 174 | tpov_00af:09ae | CHANGED-logic med | see `start-menu.md` Modify | W | CombatSheet.Build: abilities via CreatureLayout.Cotab stride 2 (+0x11+2i), exceptional at Cotab offset; rest… | tpov_0100:0ae2 | CHANGED-calls | variant | 135 → 174 instructions (+39 / −0), 3 new branches, calls +4 −2 | W | cited in C# / tests |
| tpov_00aa:0c9d | 0x2452E | 237 | tpov_00af:0b70 | CHANGED-logic `low` | View menu (character page) | W | CharacterView, CombatChooser, CombatMsg; oracle + test | tpov_0100:0d0f | CHANGED-logic `low` | variant | 303 → 237 instructions (+50 / −116), 7 new branches, calls +11 (9 to Curse-only routines) −26 | W | PodViewLoops.View (the loop whole, s181) + PodViewLoopsProgramTests (oracle "view" 200) |
| tpov_00aa:0f54 | 0x247E5 | 98 | tpov_00af:0ec1 | CHANGED-logic | see `camp.md` View from the camp, shop, temple and loot menu | W | CharacterView (View) on Curse; only an extra 0 display argument; CotabItemsProgramTests view case (cotab_item… | tpov_0100:10c1 | CHANGED-logic `low` | variant | 102 → 98 instructions (+2 / −6) | W | cited in C# / tests |
| tpov_00aa:1050 | 0x248E1 | 592 | — | NEW |  |  |  | — |  | new port |  | — | string data 1050-1066; the routine is :1067 |
| tpov_00aa:1067 | 0x248F8 | 581 | tpov_00af:1583 | CHANGED-logic `low` | View's Items page (Ready, Use, Trade, Drop, Halve, Join, Sell, Id) | W | FightItemScreens, FightItemScreens.ItemsEntriesCotab, FightItemScreens.Use; oracle | tpov_0100:136a | CHANGED-logic med | variant | 549 → 581 instructions (+186 / −154), 13 new branches, calls +19 (10 to Curse-only routines) −27 | W | PodViewLoops.ItemsPage (the loop whole, s181) + PodViewLoopsProgramTests (oracle "items" 300) |
| tpov_00aa:1675 | 0x24F06 | 146 | tpov_00af:1b04 | CHANGED-logic `low` |  | W | CotabVmHooks, PartyMenuFlow, TradeContext.CotabItemRules; oracle + test | tpov_0100:1a23 | CHANGED-logic med | variant | 342 → 146 instructions (+28 / −224), 3 new branches, calls +1 −18 | W | cited in C# / tests |
| tpov_00aa:1845 | 0x250D6 | 203 | tpov_00af:1ed6 | CHANGED-logic med | Ready / unready an item (refusals: cursed, class, slot, hands; item handler 0x2AEEA) | W | PartyMenuFlow, TradeContext.CotabItemRules, CotabItemHandler.Ready; oracle + test | tpov_0100:1c0f | CHANGED-logic | variant | 200 → 203 instructions (+3 / −0), 1 new branch | W | cited in C# / tests |
| tpov_00aa:1a95 | 0x25326 | 65 | tpov_00af:211c | CHANGED-minor | see `camp.md` View from the camp, shop, temple and loot menu | W | PoR port (same code) | tpov_0100:1e57 | CHANGED-logic med | small variant | 61 → 65 instructions (+4 / −0) | W | cited in C# / tests |
| tpov_00aa:1b54 | 0x253E5 | 63 | tpov_00af:21d5 | SAME | see `camp.md` Halve | W | PoR port (same code) | tpov_0100:1f28 | CHANGED-logic `low` | reuse | data / strings moved (1) | W | cited in C# / tests |
| tpov_00aa:1c04 | 0x25495 | 160 | tpov_00af:2285 | CHANGED-logic | see `camp.md` Halve | W | PoR port (same code) | tpov_0100:2230 | CHANGED-logic `low` | variant | 154 → 160 instructions (+6 / −0), 1 new branch | W | cited in C# / tests |
| tpov_00aa:1e0a | 0x2569B | 255 | tpov_00af:2478 | CHANGED-logic | see `camp.md` Magic menu | W | CombatChooser, CotabSpellLists, FightItemScreens.Use; oracle | tpov_0100:27b6 | CHANGED-logic | variant | 263 → 255 instructions (+14 / −22), 3 new branches, calls +3 −4 | W | cited in C# / tests |
| tpov_00aa:21e2 | 0x25A73 | 309 | — | NEW |  |  |  | tpov_0100:2bd9 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_00aa:22b1 | 0x25B42 | 148 | tpov_00af:28a2 | CHANGED-logic `low` | called from tpov_009d:07c2 (xrefs s151): a called routine without a frame prologue | — |  | — |  | inner entry | 92 → 148 instructions (+86 / −30), 5 new branches, calls +12 | — | not a routine: inside Sell :21e2's lcall at :22ae (5 bytes), no stub or call reaches it (s180) |
| tpov_00aa:2564 | 0x25DF5 | 199 | tpov_00af:2a29 | CHANGED-logic med | shop Id box | W | CharacterView.IdentifyOnPage/Identify; Curse change is only extra 0 display arguments — shop Id box: price, d… | tpov_0100:303a | CHANGED-logic med | variant | 193 → 199 instructions (+34 / −28), calls +1 −4 | W | cited in C# / tests |
| tpov_00aa:274e | 0x25FDF | 315 | tpov_00af:2e44 | CHANGED-logic med | see `start-menu.md` 4. Add, Remove, Drop, View | W | tail of :2c3e (PoR 0x23190); PartyMenuFlow.Coins on Curse's money offsets — coin trade tail: amount, weight c… | tpov_0100:328f | CHANGED-logic med | variant | 302 → 315 instructions (+58 / −45), 4 new branches, calls +4 (1 to Curse-only routines) −3 | W | cited in C# / tests |
| tpov_00aa:2a8a | 0x2631B | 313 | tpov_00af:2f97 | CHANGED-logic med | see `start-menu.md` 4. Add, Remove, Drop, View | W | FightItemScreens.DropMoney / CharacterPageRequest.PickRows; diff only Curse money offsets (+0xFB) — drop coin… | tpov_0100:3616 | CHANGED-logic med | variant | 267 → 313 instructions (+90 / −44), 5 new branches, calls +7 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00aa:2dd0 | 0x26661 | 138 | tpov_00af:324b | CHANGED-logic `low` | see `camp.md` View from the camp, shop, temple and loot menu | W | VenueScreens.CotabBuy, BuyResult.Buy; oracle | tpov_0100:392a | CHANGED-logic `low` | variant | 45 → 138 instructions (+93 / −0), 17 new branches | W | cited in C# / tests |
| tpov_00aa:2f7b | 0x2680C | 93 | tpov_00af:32cf | CHANGED-logic med | party member selection (Home / End; any other key → the first member) | W | ClientPlayer.HorizontalMenu, PartyMenuFlow; oracle | tpov_0100:39ae | CHANGED-logic med | variant | 71 → 93 instructions (+23 / −1), 4 new branches | W | cited in C# / tests |
| tpov_00aa:30f3 | 0x26984 | 148 | tpov_00af:347c | CHANGED-logic | spell list window (type, action) | W | SpellLists, CampScreens, CombatChooser.CotabCastRows; oracle + test | tpov_0100:3b5a | CHANGED-logic | variant | 157 → 148 instructions (+1 / −10), 1 new branch, calls −2 | W | cited in C# / tests |
| tpov_00aa:3249 | 0x26ADA | 37 | tpov_00af:35f0 | CHANGED-logic |  | W | FightItemScreens.HealShownCotab, FightItemScreens | tpov_0100:3cda | CHANGED-logic | variant | 37 → 37 instructions (+1 / −1), 1 new branch | W | cited in C# / tests |
| tpov_00aa:32af | 0x26B40 | 30 | tpov_00af:3655 | CHANGED-logic |  | W | FightItemScreens.CureShownCotab | tpov_0100:3d3f | CHANGED-logic | variant | 30 → 30 instructions (+1 / −1), 1 new branch | W | cited in C# / tests |
| tpov_00aa:3332 | 0x26BC3 | 90 | tpov_00af:36d7 | CHANGED-logic | View menu: a heal ability (whom-to-heal prompt) | W | CharacterView.PaladinHeal, CotabPaladin, CotabPaladin.Heal; oracle + test | tpov_0100:3dc0 | CHANGED-logic med | variant | 91 → 90 instructions (+10 / −11), calls +2 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00aa:3455 | 0x26CE6 | 124 | tpov_00af:37ec | CHANGED-logic med | View menu: a cure ability (whom-to-cure prompt) | W | CharacterView.PaladinCure, CotabPaladin, CotabPaladin.Cure | tpov_0100:3eea | CHANGED-logic med | variant | 145 → 124 instructions (+21 / −42), 1 new branch, calls +3 −2 | W | cited in C# / tests |
| tpov_00aa:3594 | 0x26E25 | 62 | — | NEW |  |  |  | tpov_0100:40c8 | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| tpov_00aa:363b | 0x26ECC | 49 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00aa:36ba | 0x26F4B | 249 | tpov_00a7:49e0 | CHANGED-logic `low` | see `start-menu.md` 3. Create | W | CotabCharacterCreation.Roll, CotabTraining.HitDice | tpov_00ef:4840 | CHANGED-logic `low` | variant | 98 → 249 instructions (+160 / −9), 11 new branches, calls +2 (2 to Curse-only routines) | W | cited in C# / tests |
| tpov_00aa:3975 | 0x27206 | 281 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00aa:3c48 | 0x274D9 | 14 | — | NEW |  |  |  | tpov_0100:41a1 | SAME | SotSB variant |  | W | cited in C# / tests |
| tpov_00aa:3c6b | 0x274FC | 4 | tpov_00af:3964 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0100:41c4 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_00b2, segment 4390, GAME.OVR 0x2780D–0x2857A: camp (15 routines: SAME 4, CHANGED 11, NEW 0)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00b2:0000 | 0x2780D | 166 | tpov_00b6:001e | CHANGED-logic med | see `camp.md` The camp: rest, magic, save and alter (Pool of Radiance, DOS v1.3) | W | IEclHost | tpov_010c:0000 | CHANGED-logic med | variant | 248 → 166 instructions (+7 / −89), 1 new branch | W | cited in C# / tests |
| tpov_00b2:01e9 | 0x279F6 | 76 | tpov_00b6:0317 | CHANGED-logic | see `camp.md` Rest-time arithmetic | W | IEclHost, EclAreaLoopRules.ClockFirstCell | tpov_010c:0240 | CHANGED-logic | variant | 69 → 76 instructions (+8 / −1), 1 new branch | W | cited in C# / tests |
| tpov_00b2:02b5 | 0x27AC2 | 19 | tpov_00b6:03c8 | SAME | see `camp.md` Rest → | W | PoR port (same code) | tpov_010c:0307 | CHANGED-minor | reuse | data / strings moved (8) | W | cited in C# / tests |
| tpov_00b2:02e7 | 0x27AF4 | 67 | tpov_00b6:03fa | CHANGED-logic | see `camp.md` Rest → | W | EclOpcodes, IEclHost, EclAreaLoopRules.SearchModeCell; test | tpov_010c:033b | CHANGED-logic | variant | 67 → 67 instructions (+5 / −5) | W | cited in C# / tests |
| tpov_00b2:038a | 0x27B97 | 90 | tpov_00b6:049f | CHANGED-minor | see `camp.md` Rest → | W | PoR port (same code) | tpov_010c:03e0 | CHANGED-constants | small variant | 92 → 90 instructions (+0 / −2), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00b2:0472 | 0x27C7F | 54 | tpov_00b6:058a | SAME | rest-time two-digit number text | W | PoR port (same code) | tpov_010c:04c8 | SAME | reuse | data / strings moved (1) | W | cited in C# / tests |
| tpov_00b2:04fd | 0x27D0A | 110 | tpov_00b6:0615 | SAME | see `camp.md` Rest → | W | RestUi.Draw / CampTime.TwoDigits; Curse change is only an extra 0 argument to the text calls — rest-time disp… | tpov_010c:0553 | CHANGED-logic | reuse | data / strings moved (5) | W | cited in C# / tests |
| tpov_00b2:05f1 | 0x27DFE | 104 | tpov_00b6:0751 | CHANGED-logic med | see `camp.md` Rest-time menu | W | RestUi.RestMenu, CotabTextCatalog; oracle + test | tpov_010c:0691 | CHANGED-logic med | variant | 131 → 104 instructions (+16 / −43), 3 new branches, calls +1 (1 to Curse-only routines) −3 | W | cited in C# / tests |
| tpov_00b2:0705 | 0x27F12 | 65 | tpov_00b6:08a1 | CHANGED-layout | see `camp.md` Rest → | W | RestUi.PartyHealed, RestUi, ICampRestUi; test | tpov_010c:07e1 | CHANGED-logic | reuse + PoD layout | same code, 2 record field offsets, 1 text | W | cited in C# / tests |
| tpov_00b2:07c4 | 0x27FD1 | 76 | tpov_00b6:0960 | CHANGED-logic | see `camp.md` Rest → | W | RestUi.SpellMessage, CampSpells, CampSpells.SlotCount; oracle + test | tpov_010c:089c | CHANGED-logic | variant | 68 → 76 instructions (+8 / −0), 2 new branches | W | PodCamp (the rest tick, PodCampRest.FinishMemorise; lane G) |
| tpov_00b2:08a2 | 0x280AF | 108 | tpov_00b6:0a22 | CHANGED-logic | see `camp.md` Rest → | W | CampSpells.FinishScribe; oracle | tpov_010c:095e | CHANGED-logic med | variant | 105 → 108 instructions (+3 / −0), 1 new branch | W | cited in C# / tests |
| tpov_00b2:09d8 | 0x281E5 | 68 | tpov_00b6:0b4d | CHANGED-layout | see `camp.md` Rest → | W | CampRest.PrepTick (Cotab: timer lowered only above 0) + CampTests (s150) — rest tick: per-member prep timer,… | tpov_010c:0b8e | CHANGED-logic | reuse + PoD layout | same code, 3 record field offsets | W | cited in C# / tests |
| tpov_00b2:0a8f | 0x2829C | 67 | tpov_00b6:0c03 | CHANGED-logic | see `camp.md` Rest → | W | PoR port (same code) | tpov_010c:0c3f | CHANGED-logic med | variant | 66 → 67 instructions (+2 / −1), 1 new branch | W | cited in C# / tests |
| tpov_00b2:0b81 | 0x2838E | 191 | tpov_00b6:0cef | CHANGED-logic | rest loop | W | CampCare, RestUi, CampRest.CotabSafeTicksCell; test | tpov_010c:0d25 | CHANGED-logic | variant | 195 → 191 instructions (+8 / −12), 1 new branch, calls +4 (4 to Curse-only routines) −4 | W | cited in C# / tests |
| tpov_00b2:0d69 | 0x28576 | 4 | tpov_00b6:0edc | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_010c:0f14 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_00b5, segment 4467, GAME.OVR 0x285CF–0x29C43: shops, items & treasure (17 routines: SAME 2, CHANGED 15, NEW 0)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00b5:0000 | 0x285CF | 12 | tpov_00ba:0019 | SAME | see `character-format.md` Strength code and carrying allowance (program read s12) | W | PoR port (same code) | tpov_013c:0000 | SAME | reuse |  | W | cited in C# / tests |
| tpov_00b5:0020 | 0x285EF | 11 | tpov_00ba:0039 | CHANGED-minor med | see `camp.md` View from the camp, shop, temple and loot menu | W | PoR port (same code) | tpov_013c:0020 | CHANGED-minor | small variant | 9 → 11 instructions (+2 / −0) | W | cited in C# / tests |
| tpov_00b5:003f | 0x2860E | 11 | tpov_00ba:0053 | CHANGED-minor med | see `camp.md` View from the camp, shop, temple and loot menu | W | PoR port (same code) | tpov_013c:0041 | CHANGED-minor | small variant | 9 → 11 instructions (+2 / −0) | W | cited in C# / tests |
| tpov_00b5:005e | 0x2862D | 49 | tpov_00ba:006d | CHANGED-logic `low` | see `camp.md` View from the camp, shop, temple and loot menu | W | CotabHillsfarImport.GivePlatinum, ShopRules.Share | tpov_013c:0062 | CHANGED-layout | variant | 31 → 49 instructions (+24 / −6), 3 new branches, calls −1 | W | cited in C# / tests |
| tpov_00b5:010d | 0x286DC | 54 | tpov_00ba:021c | CHANGED-logic med | see `shop-format.md` Add platinum | W | CotabHillsfarImport.GivePlatinum | tpov_013c:0237 | CHANGED-logic | variant | 53 → 54 instructions (+13 / −12) | W | cited in C# / tests |
| tpov_00b5:019b | 0x2876A | 195 | tpov_00ba:02ad | CHANGED-logic | see `camp.md` View from the camp, shop, temple and loot menu | W | PartyMenuFlow.Coins / TextRequest number entry; Curse change is only extra 0 display arguments — number entry… | tpov_013c:02cc | CHANGED-logic | variant | 192 → 195 instructions (+11 / −8), 2 new branches | W | cited in C# / tests |
| tpov_00b5:0368 | 0x28937 | 88 | tpov_00ba:046b | CHANGED-logic med | see `camp.md` View from the camp, shop, temple and loot menu | W | PoR port (same code) | tpov_013c:0496 | CHANGED-layout | variant | 71 → 88 instructions (+20 / −3), 3 new branches, calls +2 | W | cited in C# / tests |
| tpov_00b5:0453 | 0x28A22 | 68 | tpov_00ba:0527 | CHANGED-logic med | see `combat-format.md` Loot menu | W | MoneyScreens.Pool; diff only Curse record offsets (NPC +0xF7, coins +0xFB) served by CreatureLayout.Cotab — P… | tpov_013c:0581 | CHANGED-logic med | variant | 79 → 68 instructions (+7 / −18), 1 new branch, calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00b5:050d | 0x28ADC | 30 | tpov_00ba:05ff | CHANGED-layout | see `shop-format.md` Shop menu | W | PoR port (same code) | tpov_013c:064b | CHANGED-logic med | reuse + PoD layout | same code, 4 record field offsets | W | cited in C# / tests |
| tpov_00b5:0567 | 0x28B36 | 411 | tpov_00ba:0659 | CHANGED-logic | see `combat-format.md` Loot menu | W | ShopRules.Share(cotab: the remainder coin tested as 1 coin) via MoneyScreens.Share (t.Cotab) + ShopRulesTests… | tpov_013c:06a1 | CHANGED-logic | variant | 382 → 411 instructions (+36 / −7), 4 new branches, calls +2 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_00b5:0966 | 0x28F35 | 50 | tpov_00ba:0a19 | CHANGED-logic med | see `combat-menu.md` View / Use | W | PoR port (same code) | tpov_013c:0a94 | CHANGED-logic | variant | 49 → 50 instructions (+7 / −6), 1 new branch | W | cited in C# / tests |
| tpov_00b5:09f5 | 0x28FC4 | 89 | tpov_00ba:0aa0 | CHANGED-logic med | see `shop-format.md` Take | W | PoR port (same code) | tpov_013c:0b23 | CHANGED-logic | variant | 87 → 89 instructions (+29 / −27), 3 new branches, calls +2 | W | cited in C# / tests |
| tpov_00b5:0af2 | 0x290C1 | 66 | tpov_00ba:0bab | CHANGED-logic `low` | coin row parser: the picked row's coin kind and its amount-question label | W | PoR port (same code) | tpov_013c:0c3a | CHANGED-logic `low` | variant | 125 → 66 instructions (+0 / −59), calls −5 | W | cited in C# / tests |
| tpov_00b5:0b93 | 0x29162 | 266 | tpov_00ba:0d0a | CHANGED-logic med | see `combat-format.md` After combat | W | MoneyScreens.Take; Curse draws root:1330 in place of PoR's empty-titled window (same box); rest same — Take c… | tpov_013c:0da4 | CHANGED-logic med | variant | 241 → 266 instructions (+46 / −21), 3 new branches, calls +5 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_00b5:0e45 | 0x29414 | 30 | tpov_00ba:0f7b | CHANGED-constants | see `combat-format.md` After combat | W | PoR port (same code) | tpov_013c:105c | CHANGED-constants | small variant | same code, 1 constant | W | cited in C# / tests |
| tpov_00b5:0eb7 | 0x29486 | 689 | tpov_00ba:1928 | CHANGED-logic med | see `combat-format.md` Shop | W | MoneyScreens.Appraise; diff only gem/jewel offsets (+0x105/+0x107 via Money) and extra 0 display args — Appra… | tpov_013c:19f2 | CHANGED-logic med | variant | 819 → 689 instructions (+105 / −235), 7 new branches, calls +9 (8 to Curse-only routines) −24 | W | cited in C# / tests |
| tpov_00b5:1670 | 0x29C3F | 4 | tpov_00ba:21db | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_013c:22d0 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_00bb, segment 45cf, GAME.OVR 0x29D34–0x31215: spells & effects, VM & explore (135 routines: SAME 14, CHANGED 91, NEW 30)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00bb:0000 | 0x29D34 | 110 | tpov_00c2:001e | CHANGED-logic med |  | W | CotabTraining.CanCast, PartyMenuFlow.CotabLearnRows, CampSpells.CotabCastable; oracle | tpov_0113:0000 | CHANGED-logic `low` | variant | 123 → 110 instructions (+32 / −45), 8 new branches, calls +6 −5 | W | cited in C# / tests |
| tpov_00bb:0123 | 0x29E57 | 215 | tpov_00c2:0211 | CHANGED-logic med | see `combat-menu.md` The combat screen (Client) | W | oracle | tpov_0113:0225 | CHANGED-logic `low` | variant | 193 → 215 instructions (+64 / −42), 3 new branches, calls +5 (1 to Curse-only routines) −3 | W | cited in C# / tests |
| tpov_00bb:0335 | 0x2A069 | 165 | tpov_00c2:03ed | CHANGED-minor | see `combat-menu.md` The combat screen (Client) | W | CotabSpellLists.Build (scroll modes 2/3/6 rows: no count, star, level heading); cotab_spelllist_oracle, Cotab… | tpov_0113:03ff | CHANGED-logic med | small variant | 165 → 165 instructions (+1 / −1) | W | cited in C# / tests |
| tpov_00bb:0502 | 0x2A236 | 315 | tpov_00c2:05b9 | CHANGED-logic |  | W | CotabSpellLists.Build modes 0/1/4/5 + FightSpells.CotabListHeadings; CotabSpellListProgramTests (420 cases) —… | tpov_0113:05d3 | CHANGED-logic med | variant | 317 → 315 instructions (+1 / −3), 1 new branch, calls +2 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_00bb:0858 | 0x2A58C | 91 | tpov_00c2:0912 | CHANGED-logic med | scroll spell list (readable items) | W | CotabSpellLists.Build mode 2 / Identifies (dual-class cleric test); CombatItemScreens scroll use; CotabSpellL… | tpov_0113:08dd | CHANGED-logic `low` | variant | 76 → 91 instructions (+25 / −10), 3 new branches, calls +1 | W | cited in C# / tests |
| tpov_00bb:095a | 0x2A68E | 46 | tpov_00c2:09f4 | CHANGED-minor | scroll lists of modes 3 / 6: clears DS:477F / DS:4843, 0x27466 per readable item | W | PoR port (same code) | tpov_0113:09f5 | CHANGED-logic `low` | small variant | 44 → 46 instructions (+2 / −0) | W | cited in C# / tests |
| tpov_00bb:09de | 0x2A712 | 331 | tpov_00c2:0a74 | CHANGED-logic med | see `combat-menu.md` The combat screen (Client) | W | CotabTraining.Learnable, ClientPlayer, CombatChooser.CotabCastRows; oracle + test | tpov_0113:0b3e | CHANGED-logic med | variant | 325 → 331 instructions (+110 / −104), 9 new branches, calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00bb:0d5b | 0x2AA8F | 78 | tpov_00c2:0de5 | CHANGED-logic | see `combat-menu.md` Cast , from the menu with no spell) | W | oracle | tpov_0113:0ee1 | CHANGED-logic med | variant | 69 → 78 instructions (+9 / −0), 1 new branch | W | cited in C# / tests |
| tpov_00bb:0e1d | 0x2AB51 | 79 | tpov_00c2:0e92 | CHANGED-logic med | see `spells-effects.md` Duration | W | FightSpells.Duration (PoR's 0x277EE on Curse's spell table, FightSpells.Cotab.cs header); spell oracle cases… | tpov_0113:0f97 | CHANGED-logic med | variant | 99 → 79 instructions (+6 / −26), calls −2 | W | cited in C# / tests |
| tpov_00bb:0ed6 | 0x2AC0A | 197 | tpov_00c2:0f7f | CHANGED-logic med | see `combat-menu.md` The combat screen (Client) | W | FightSpells | tpov_0113:1046 | CHANGED-logic | variant | 168 → 197 instructions (+55 / −26) | W | cited in C# / tests |
| tpov_00bb:10e6 | 0x2AE1A | 99 | tpov_00c2:114d | CHANGED-logic med | spell routine for spell 0 | W | CampCast.PickFor, EffectHandlers, EffectHandlers.CotabSpecialPick; oracle + test | tpov_0113:1253 | CHANGED-logic med | variant | 101 → 99 instructions (+13 / −15), 1 new branch | W | cited in C# / tests |
| tpov_00bb:121c | 0x2AF50 | 381 | tpov_00c2:12e1 | CHANGED-logic `low` | cast a spell (pick, aim, routine call) | W | CampScreens, CampScreens.CastHooks, CombatChooser.FlightCotab; oracle + test | tpov_0113:1403 | CHANGED-logic `low` | variant | the cast (pod110 README); 368 → 381 instructions (+110 / −97), 13 new branches, calls +13 (8 to Curse-only routines) −16 | W | cited in C# / tests |
| tpov_00bb:15dd | 0x2B311 | 25 | tpov_00c2:1676 | SAME |  | W | FightSpells.CotabCone → CotabLine ctor (the cone's line set-up, tpov_011c:01a5); CotabHigh cone ids 84/92/98… | tpov_0113:17b0 | CHANGED-minor | reuse |  | W | cited in C# / tests |
| tpov_00bb:161e | 0x2B352 | 26 | tpov_00c2:16b7 | SAME |  | W | FightSpells.CotabCone local Clamp (x 0..49, y 0..24); cotab-spells.md cone step 2 — clamps a map square to th… | tpov_0113:17f3 | CHANGED-minor | reuse |  | W | cited in C# / tests |
| tpov_00bb:1669 | 0x2B39D | 73 | tpov_00c2:1702 | SAME |  | W | FightSpells.Side | tpov_0113:1840 | CHANGED-logic | reuse |  | W | cited in C# / tests |
| tpov_00bb:1736 | 0x2B46A | 393 | tpov_00c2:17cf | CHANGED-logic |  | W | FightSpells, FightSpells.CotabConeResidue, FightSpells.CotabCone; oracle + test | tpov_0113:1910 | CHANGED-logic | variant | 356 → 393 instructions (+41 / −4), 4 new branches, calls +2 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00bb:1ae5 | 0x2B819 | 173 | tpov_00c2:1b24 | CHANGED-logic med | not in the PoR ledger | W | FightSpells.CotabHoldTargets; oracle | tpov_0113:1cc8 | CHANGED-logic med | variant | 143 → 173 instructions (+38 / −8), 5 new branches, calls +3 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_00bb:1cb4 | 0x2B9E8 | 77 | tpov_00c2:1ca0 | CHANGED-logic | see `spells-effects.md` Spells | W | PoR port (same code) | tpov_0113:1e58 | CHANGED-logic | variant | 75 → 77 instructions (+4 / −2) | W | cited in C# / tests |
| tpov_00bb:1d6c | 0x2BAA0 | 22 | tpov_00c2:1d60 | CHANGED-logic med | spell routine for spell 1 | W | PoR port (same code) | tpov_0113:1f14 | CHANGED-layout | variant | 18 → 22 instructions (+5 / −1), calls +1 | W | cited in C# / tests |
| tpov_00bb:1d9f | 0x2BAD3 | 23 | tpov_00c2:1d91 | CHANGED-logic med | spell routine for spell 2 | W | PoR port (same code) | tpov_0113:1f47 | SAME | variant | 19 → 23 instructions (+5 / −1), calls +1 | W | cited in C# / tests |
| tpov_00bb:1dd6 | 0x2BB0A | 23 | tpov_00c2:1dbc | SAME | spell routine for spell 3 | W | PoR port (same code) | tpov_0113:1f7e | CHANGED-minor | reuse | data / strings moved (5) | W | cited in C# / tests |
| tpov_00bb:1e12 | 0x2BB46 | 29 | tpov_00c2:1df8 | CHANGED-minor | spell routine for spell 4 | W | PoR port (same code) | tpov_0113:1fbc | CHANGED-minor | small variant | 29 → 29 instructions (+1 / −1) | W | cited in C# / tests |
| tpov_00bb:1e55 | 0x2BB89 | 25 | tpov_00c2:1e3a | CHANGED-minor | spell routine for spells 5, 11, 18, 22, 29 | W | PoR port (same code) | tpov_0113:1ff2 | CHANGED-logic med | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:1e8f | 0x2BBC3 | 25 | tpov_00c2:1e74 | CHANGED-minor | spell routine for spells 6, 7, 16, 17, 52, 53, 54 | W | PoR port (same code) | tpov_0113:202b | CHANGED-logic med | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:1ece | 0x2BC02 | 25 | tpov_00c2:1eb3 | CHANGED-minor | spell routine for spell 8 | W | PoR port (same code) | tpov_0113:2064 | CHANGED-logic med | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:1efc | 0x2BC30 | 30 | tpov_00c2:1ee1 | CHANGED-logic | spell routine for spell 9 | W | PoR port (same code) | tpov_0113:209e | CHANGED-logic | variant | 27 → 30 instructions (+4 / −1) | W | cited in C# / tests |
| tpov_00bb:1f4f | 0x2BC83 | 91 | tpov_00c2:1f2e | CHANGED-logic med | spell routine for spell 10 | W | PoR port (same code) | tpov_0113:20d1 | CHANGED-logic `low` | variant | 79 → 91 instructions (+17 / −5), 3 new branches | W | cited in C# / tests |
| tpov_00bb:203f | 0x2BD73 | 134 | tpov_00c2:2005 | CHANGED-logic | spell routine for spell 12 | W | FightSpells.CotabEnlarge | tpov_0113:21af | CHANGED-logic `low` | variant | 116 → 134 instructions (+22 / −4), 2 new branches, calls +2 | W | cited in C# / tests |
| tpov_00bb:219d | 0x2BED1 | 62 | tpov_00c2:213a | SAME | spell routine for spell 13 | W | FightSpells.CotabReduce | tpov_0113:22f6 | CHANGED-minor | reuse | data / strings moved (4) | W | cited in C# / tests |
| tpov_00bb:223d | 0x2BF71 | 34 | tpov_00c2:21da | CHANGED-minor | spell routine for spell 14 | W | FightSpells.CotabFriends | tpov_0113:2389 | CHANGED-logic med | small variant | 34 → 34 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:2284 | 0x2BFB8 | 44 | tpov_00c2:2221 | CHANGED-logic | spell routine for spell 15 | W | FightSpells.CotabMagicMissile | tpov_0113:23dc | CHANGED-logic med | variant | 43 → 44 instructions (+3 / −2) | W | cited in C# / tests |
| tpov_00bb:22e9 | 0x2C01D | 25 | tpov_00c2:2284 | CHANGED-minor | spell routine for spell 19 | W | PoR port (same code) | tpov_0113:243b | CHANGED-logic med | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:2317 | 0x2C04B | 38 | tpov_00c2:22b2 | CHANGED-logic | spell routine for spell 20 | W | FightSpells.CotabRoutine via CotabAsPor (PoR's case 20 on Curse record); DS:72BA id 20, Modelled_routines_mat… | tpov_0113:2475 | CHANGED-logic | variant | 37 → 38 instructions (+3 / −2) | W | cited in C# / tests |
| tpov_00bb:236d | 0x2C0A1 | 122 | tpov_00c2:2306 | CHANGED-logic | not in the PoR ledger | W | FightSpells.CotabLowRoutine case 0x2306 → Sleep (DS:4CCD budget); Low_routines_match_DS_72BA (cotab-spells.md… | tpov_0113:24c8 | CHANGED-logic med | variant | 122 → 122 instructions (+4 / −4), 2 new branches | W | cited in C# / tests |
| tpov_00bb:24ac | 0x2C1E0 | 35 | tpov_00c2:2444 | SAME |  | W | FightSpells.CotabHoldPerson; oracle | tpov_0113:260a | CHANGED-logic med | reuse | data / strings moved (3) | W | cited in C# / tests |
| tpov_00bb:250f | 0x2C243 | 25 | tpov_00c2:24a7 | CHANGED-minor | spell routine for spell 24 | W | PoR port (same code) | tpov_0113:2667 | CHANGED-logic med | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:2548 | 0x2C27C | 25 | tpov_00c2:24e0 | CHANGED-minor | spell routine for spell 25 | W | PoR port (same code) | tpov_0113:26a0 | CHANGED-logic med | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:2581 | 0x2C2B5 | 66 | tpov_00c2:2519 | CHANGED-logic med | spell routine for spell 26 | W | PoR port (same code) | tpov_0113:26d9 | CHANGED-logic med | variant | 73 → 66 instructions (+6 / −13), calls −1 | W | cited in C# / tests |
| tpov_00bb:2625 | 0x2C359 | 87 | tpov_00c2:25cd | CHANGED-logic med | spell routine for spell 27 | W | PoR port (same code) | tpov_0113:2773 | CHANGED-logic | variant | 67 → 87 instructions (+23 / −3), 2 new branches, calls +2 | W | cited in C# / tests |
| tpov_00bb:270e | 0x2C442 | 37 | tpov_00c2:2681 | CHANGED-logic med | spell routine for spell 28 | W | PoR port (same code) | tpov_0113:2857 | CHANGED-minor | variant | 36 → 37 instructions (+5 / −4) | W | cited in C# / tests |
| tpov_00bb:275e | 0x2C492 | 25 | tpov_00c2:26d4 | CHANGED-minor | spell routine for spells 30, 50 | W | PoR port (same code) | tpov_0113:28a4 | CHANGED-logic med | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:2797 | 0x2C4CB | 25 | tpov_00c2:270d | CHANGED-minor | spell routine for spell 31 | W | PoR port (same code) | tpov_0113:28e9 | CHANGED-minor | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:27d2 | 0x2C506 | 41 | tpov_00c2:2748 | CHANGED-logic | spell routine for spell 32 | W | EffectHandlers.CotabMirrorImage, FightSpells.CotabMirrorImage | tpov_0113:2916 | CHANGED-logic med | variant | 39 → 41 instructions (+4 / −2) | W | cited in C# / tests |
| tpov_00bb:2833 | 0x2C567 | 25 | tpov_00c2:27a6 | CHANGED-minor | spell routine for spell 33 | W | PoR port (same code) | tpov_0113:2974 | CHANGED-logic med | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:2860 | 0x2C594 | 262 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:2b20 | 0x2C854 | 118 | tpov_00c2:2c5b | CHANGED-logic med | spell routine for spell 35 | W | FightSpells.CotabStrength | tpov_0113:2e2c | CHANGED-logic med | variant | 148 → 118 instructions (+12 / −42), 10 new branches | W | cited in C# / tests |
| tpov_00bb:2c67 | 0x2C99B | 49 | tpov_00c2:3037 | CHANGED-logic med | see `spells-effects.md` Spells | W | FightSpells | tpov_0113:2fbd | CHANGED-logic `low` | variant | [?] via SotSB the Curse partner is tpov_00e3:160d; 61 → 49 instructions (+0 / −12), calls +1 −2 | W | cited in C# / tests |
| tpov_00bb:2d20 | 0x2CA54 | 145 | — | NEW |  |  |  | tpov_0113:304e | CHANGED-logic | SotSB variant |  | W | cited in C# / tests |
| tpov_00bb:2e8f | 0x2CBC3 | 25 | tpov_00c2:2fc4 | SAME | spell routine for spell 37 | W | PoR port (same code) | tpov_0113:31c5 | SAME | reuse | data / strings moved (5) | W | cited in C# / tests |
| tpov_00bb:2ed5 | 0x2CC09 | 25 | tpov_00c2:300a | CHANGED-minor | spell routine for spell 38 | W | PoR port (same code) | tpov_0113:3202 | CHANGED-logic med | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:2f08 | 0x2CC3C | 28 | tpov_00c2:30dc | CHANGED-logic `low` | spell routine for spell 39 | W | test | tpov_0113:323b | CHANGED-logic `low` | variant | 9 → 28 instructions (+20 / −1), 1 new branch, calls +3 | W | cited in C# / tests |
| tpov_00bb:2f48 | 0x2CC7C | 29 | tpov_00c2:30f9 | CHANGED-logic med | spell routine for spell 40 | W | PoR port (same code) | tpov_0113:324c | CHANGED-minor | variant | 25 → 29 instructions (+7 / −3), calls +1 | W | cited in C# / tests |
| tpov_00bb:2f81 | 0x2CCB5 | 53 | tpov_00c2:3126 | CHANGED-logic med |  | W | FightSpells.CotabDispelCloudRoll | tpov_0113:3285 | CHANGED-logic med | variant | 68 → 53 instructions (+3 / −18), calls −1 | W | cited in C# / tests |
| tpov_00bb:3012 | 0x2CD46 | 259 | tpov_00c2:31e4 | CHANGED-logic med | spell routine for spells 41, 46 | W | CotabCloud.DispelTried, CotabCloud.Cells1Extended, FightSpells.CotabDispelMagic | tpov_0113:3337 | CHANGED-logic `low` | variant | 349 → 259 instructions (+41 / −131), 4 new branches, calls +2 −2 | W | cited in C# / tests |
| tpov_00bb:32c8 | 0x2CFFC | 37 | tpov_00c2:359a | CHANGED-logic | spell routine for spell 42 | W | PoR port (same code) | tpov_0113:36f6 | CHANGED-logic med | variant | 35 → 37 instructions (+4 / −2) | W | cited in C# / tests |
| tpov_00bb:3336 | 0x2D06A | 88 | tpov_00c2:3605 | CHANGED-logic | spell routine for spell 43 | W | CotabVenues, CotabVenues.RemoveCurse, FightSpells.CotabVenuesFor; oracle | tpov_0113:376b | CHANGED-logic med | variant | 88 → 88 instructions (+4 / −4), 1 new branch | W | FightSpells (spell 43, lane E2); the temple calls it (PodHostScreens.TempleSpells) |
| tpov_00bb:3446 | 0x2D17A | 25 | tpov_00c2:371b | CHANGED-minor | spell routine for spell 44 | W | PoR port (same code) | tpov_0113:3881 | CHANGED-minor | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:347f | 0x2D1B3 | 25 | tpov_00c2:3754 | CHANGED-minor | spell routine for spell 45 | W | PoR port (same code) | tpov_0113:38ae | CHANGED-logic med | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:34ad | 0x2D1E1 | 114 | tpov_00c2:3782 | CHANGED-logic | spell routine for spells 47, 64 | W | FightSpells.CotabFireball | tpov_0113:38e8 | CHANGED-logic med | variant | 104 → 114 instructions (+14 / −4), 1 new branch | W | cited in C# / tests |
| tpov_00bb:35bd | 0x2D2F1 | 120 | tpov_00c2:387b | CHANGED-logic med | see `spells-effects.md` Spells | W | FightSpells.OneSideRate, FightSpells | tpov_0113:39de | CHANGED-logic | variant | 88 → 120 instructions (+34 / −2), 3 new branches, calls +1 | W | cited in C# / tests |
| tpov_00bb:36ec | 0x2D420 | 20 | tpov_00c2:395c | CHANGED-layout | spell routine for spell 48 | W | PoR port (same code) | tpov_0113:3b00 | CHANGED-logic med | reuse + PoD layout | same code, 1 record field offset | W | cited in C# / tests |
| tpov_00bb:3716 | 0x2D44A | 45 | tpov_00c2:3986 | CHANGED-logic med | see `spells-effects.md` Handlers 73–139 | W | EffectHandlers, FightSpells.CotabBoltHit | tpov_0113:3b36 | CHANGED-logic med | variant | 71 → 45 instructions (+2 / −28), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00bb:3783 | 0x2D4B7 | 282 | tpov_00c2:3a44 | CHANGED-logic `low` | see `combat-menu.md` The combat screen (Client) | W | FightSpells.CotabBolt | tpov_0113:3be8 | CHANGED-logic `low` | variant | 263 → 282 instructions (+123 / −104), 10 new branches, calls +6 (3 to Curse-only routines) −3 | W | cited in C# / tests |
| tpov_00bb:3a62 | 0x2D796 | 24 | tpov_00c2:3cd9 | CHANGED-logic `low` | spell routine for spell 51 | W | FightSpells.CotabLowRoutine 0x3CD9 (bolt :3a44); Low_routines_match_DS_72BA (cotab-spells.md section 14) — sp… | tpov_0113:3e77 | CHANGED-logic `low` | variant | 39 → 24 instructions (+6 / −21), calls +1 −2 | W | cited in C# / tests |
| tpov_00bb:3aa1 | 0x2D7D5 | 21 | tpov_00c2:3d2e | SAME | spell routine for spell 55 | W | PoR port (same code) | tpov_0113:3ec7 | CHANGED-logic med | reuse | data / strings moved (3) | W | cited in C# / tests |
| tpov_00bb:3ad0 | 0x2D804 | 70 | — | NEW |  |  |  | tpov_0113:3f02 | CHANGED-minor | SotSB variant |  | W | cited in C# / tests |
| tpov_00bb:3b7b | 0x2D8AF | 32 | tpov_00c2:3f2c | CHANGED-minor | spell routine for spell 57 | W | PoR port (same code) | tpov_0113:3fa2 | CHANGED-logic med | small variant | 32 → 32 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:3bbc | 0x2D8F0 | 25 | tpov_00c2:3f6d | SAME | spell routine for spell 58 | W | FightSpells.CotabLowRoutine 0x3F6D (2d8+1 through heal tpov_00e3:23d5); Low_routines_match_DS_72BA — spell 58… | tpov_0113:3fef | CHANGED-minor | reuse | data / strings moved (5) | W | cited in C# / tests |
| tpov_00bb:3c06 | 0x2D93A | 56 | tpov_00c2:3fb7 | CHANGED-constants | spell routine for spell 59 | W | FightSpells.CotabStrength21 | tpov_0113:402f | CHANGED-logic med | small variant | same code, 1 constant | W | cited in C# / tests |
| tpov_00bb:3c8b | 0x2D9BF | 15 | tpov_00c2:403c | CHANGED-logic `low` | spell routine for spell 60 | W | FightSpells.CotabLowRoutine 0x403C (1d6+20 then bolt, length 7); Low_routines_match_DS_72BA — spell 60: 1d6+2… | tpov_0113:40c0 | CHANGED-logic `low` | variant | 37 → 15 instructions (+3 / −25), calls −2 | W | cited in C# / tests |
| tpov_00bb:3cb6 | 0x2D9EA | 25 | tpov_00c2:408b | CHANGED-minor | spell routine for spell 61 | W | PoR port (same code) | tpov_0113:4111 | CHANGED-logic med | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:3ced | 0x2DA21 | 34 | tpov_00c2:40c2 | SAME | spell routine for spell 62 | W | PoR port (same code) | tpov_0113:414a | CHANGED-logic med | reuse | data / strings moved (5) | W | cited in C# / tests |
| tpov_00bb:3d5e | 0x2DA92 | 57 | — | NEW |  |  |  | tpov_0113:41c8 | CHANGED-minor | SotSB variant |  | W | cited in C# / tests |
| tpov_00bb:3def | 0x2DB23 | 31 | tpov_00c2:414a | CHANGED-minor | spell routine for spell 65 | W | FightSpells | tpov_0113:4254 | CHANGED-logic | small variant | 32 → 31 instructions (+1 / −2) | W | cited in C# / tests |
| tpov_00bb:3e29 | 0x2DB5D | 30 | tpov_00c2:4185 | CHANGED-minor |  | W | FightSpells.CotabHighRoutine case 0x4185 (CotabDamage 2d8+1); High_routines_match_DS_72BA (highroutine cases)… | tpov_0113:4290 | CHANGED-minor | small variant | 31 → 30 instructions (+1 / −2) | W | cited in C# / tests |
| tpov_00bb:3e7d | 0x2DBB1 | 95 | tpov_00c2:41da | CHANGED-layout |  | W | FightSpells.CotabNeutralizePoison; test | tpov_0113:42df | CHANGED-logic med | reuse + PoD layout | same code, 5 record field offsets | W | cited in C# / tests |
| tpov_00bb:3f73 | 0x2DCA7 | 50 | tpov_00c2:42d0 | CHANGED-logic med | effect handler 4 | W | FightSpells.CotabPoison | tpov_0113:43e1 | CHANGED-logic | variant | 48 → 50 instructions (+8 / −6) | W | cited in C# / tests |
| tpov_00bb:3ffa | 0x2DD2E | 72 | tpov_00c2:435a | CHANGED-logic med |  | W | FightSpells.CotabSticksToSnakes | tpov_0113:447e | CHANGED-logic med | variant | 64 → 72 instructions (+13 / −5), 2 new branches, calls +1 | W | cited in C# / tests |
| tpov_00bb:40a2 | 0x2DDD6 | 25 | tpov_00c2:43f0 | SAME | effect handler 50 | W | FightSpells.CotabHighRoutine case 0x43F0; High_routines_match_DS_72BA — spell 71 Cure Critical Wounds (ledger… | tpov_0113:4536 | CHANGED-minor | reuse | data / strings moved (5) | W | cited in C# / tests |
| tpov_00bb:40e3 | 0x2DE17 | 30 | tpov_00c2:4431 | CHANGED-minor | effect handler 69 | W | FightSpells.CotabHighRoutine case 0x4431; High_routines_match_DS_72BA — spell 72 Cause Critical Wounds (ledge… | tpov_0113:4579 | CHANGED-minor | small variant | 31 → 30 instructions (+1 / −2) | W | cited in C# / tests |
| tpov_00bb:412a | 0x2DE5E | 50 | tpov_00c2:4479 | CHANGED-minor | see `geo-format.md` Overland view, move and entry (program read s19; Core `Overland`, Dat… | W | FightSpells.CotabDispelEvil | tpov_0113:45b5 | CHANGED-logic med | small variant | 50 → 50 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:418b | 0x2DEBF | 30 | tpov_00c2:44da | CHANGED-minor | effect handler 77 | W | FightSpells.CotabHighRoutine case 0x44DA; High_routines_match_DS_72BA — spell 74 Flame Strike (ledger "handle… | tpov_0113:462c | CHANGED-minor | small variant | 29 → 30 instructions (+2 / −1) | W | cited in C# / tests |
| tpov_00bb:41d1 | 0x2DF05 | 61 | tpov_00c2:451a | CHANGED-logic |  | W | FightSpells.CotabRaiseDead; test | tpov_0113:4669 | CHANGED-logic med | variant | 72 → 61 instructions (+2 / −13), 2 new branches, calls −1 | W | cited in C# / tests |
| tpov_00bb:429b | 0x2DFCF | 77 | tpov_00c2:45fd | CHANGED-logic |  | W | FightSpells.CotabSlayLiving | tpov_0113:4722 | CHANGED-logic med | variant | 72 → 77 instructions (+10 / −5), 1 new branch | W | cited in C# / tests |
| tpov_00bb:4365 | 0x2E099 | 74 | tpov_00c2:46bb | CHANGED-minor |  | W | FightSpells.CotabOutdoorCell, FightSpells.CotabEntangle; test | — |  | small variant | 72 → 74 instructions (+3 / −1) | W | cited in C# / tests |
| tpov_00bb:442a | 0x2E15E | 17 | tpov_00c2:4777 | SAME |  | W | FightSpells.CotabHighRoutine case 0x4777 (via :1b24); High_routines_match_DS_72BA — spell 79 Faerie Fire | tpov_0113:4805 | CHANGED-logic med | reuse | data / strings moved (1) | W | cited in C# / tests |
| tpov_00bb:4457 | 0x2E18B | 25 | tpov_00c2:47a4 | CHANGED-minor |  | W | FightSpells.CotabHighRoutine case 0x47A4 (plain resolution); High_routines_match_DS_72BA — spell 80 Invisibil… | tpov_0113:4831 | CHANGED-logic med | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:448f | 0x2E1C3 | 58 | tpov_00c2:47dc | CHANGED-logic |  | W | FightSpells.CotabCharmMonsters | tpov_0113:486a | CHANGED-logic med | variant | 57 → 58 instructions (+3 / −2) | W | cited in C# / tests |
| tpov_00bb:451e | 0x2E252 | 81 | tpov_00c2:486d | CHANGED-minor |  | W | FightSpells.CotabConfusion | tpov_0113:48f9 | CHANGED-logic med | small variant | 79 → 81 instructions (+2 / −0) | W | cited in C# / tests |
| tpov_00bb:45ec | 0x2E320 | 56 | tpov_00c2:4931 | CHANGED-logic `low` |  | W | CombatChooser, EffectEvent, EffectTexts.CotabTeleports; oracle + test | tpov_0113:49ca | CHANGED-minor | variant | 162 → 56 instructions (+0 / −106), calls −8 | W | cited in C# / tests |
| tpov_00bb:4693 | 0x2E3C7 | 128 | tpov_00c2:4ae2 | CHANGED-logic |  | W | FightSpells.CotabFear | tpov_0113:4a63 | CHANGED-logic med | variant | 115 → 128 instructions (+14 / −1), 2 new branches, calls +1 | W | cited in C# / tests |
| tpov_00bb:47df | 0x2E513 | 165 | tpov_00c2:4c42 | CHANGED-logic `low` |  | W | CampScreens, CombatChooser, CotabSpellMenus.FireShield; oracle + test | tpov_0113:4bc9 | CHANGED-logic med | variant | 194 → 165 instructions (+26 / −55), 1 new branch, calls +4 (1 to Curse-only routines) −5 | W | cited in C# / tests |
| tpov_00bb:495e | 0x2E692 | 134 | tpov_00c2:4df6 | CHANGED-logic |  | W | FightSpells.CotabFumble | tpov_0113:4d7c | CHANGED-logic med | variant | 132 → 134 instructions (+8 / −6) | W | cited in C# / tests |
| tpov_00bb:4a71 | 0x2E7A5 | 30 | tpov_00c2:4f0b | CHANGED-minor |  | W | FightSpells.CotabHighRoutine case 0x4F0B; High_routines_match_DS_72BA — spell 87 Ice Storm | tpov_0113:4eb0 | CHANGED-minor | small variant | 29 → 30 instructions (+2 / −1) | W | cited in C# / tests |
| tpov_00bb:4aba | 0x2E7EE | 25 | tpov_00c2:4f4e | CHANGED-minor |  | W | FightSpells.CotabHighRoutine case 0x4F4E (plain resolution); High_routines_match_DS_72BA — spell 88 Minor Glo… | tpov_0113:4ee6 | CHANGED-logic med | small variant | 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:4af4 | 0x2E828 | 25 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:4b22 | 0x2E856 | 74 | tpov_00c2:5550 | CHANGED-logic |  | W | FightSpells.CotabConeOfCold | tpov_0113:5499 | CHANGED-logic med | variant | 70 → 74 instructions (+6 / −2) | W | cited in C# / tests |
| tpov_00bb:4bce | 0x2E902 | 89 | tpov_00c2:55f2 | CHANGED-logic med | effect handler 81 | W | FightSpells.CotabFeeblemind | tpov_0113:5549 | CHANGED-logic `low` | variant | 70 → 89 instructions (+23 / −4), 2 new branches | W | cited in C# / tests |
| tpov_00bb:4cac | 0x2E9E0 | 25 | tpov_00c2:56cc | CHANGED-minor | not in the PoR ledger | W | FightSpells.CotabHighRoutine case 0x56CC (plain resolution); High_routines_match_DS_72BA — spell 96 item power | tpov_0113:56c1 | CHANGED-logic med | small variant | [?] via SotSB the Curse partner is tpov_00c2:569e; 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:4cde | 0x2EA12 | 100 | — | NEW |  |  |  | tpov_0113:56ff | CHANGED-logic | SotSB variant |  | W | cited in C# / tests |
| tpov_00bb:4dcb | 0x2EAFF | 25 | tpov_00c2:56fa | CHANGED-minor |  | W | FightSpells.CotabHighRoutine case 0x56FA (plain resolution); High_routines_match_DS_72BA — spell 97 item power | tpov_0113:57e8 | CHANGED-minor | small variant | [?] via SotSB the Curse partner is tpov_00c2:56cc; 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:4df8 | 0x2EB2C | 23 | — | NEW |  |  |  | tpov_0113:5815 | CHANGED-minor | SotSB variant |  | W | cited in C# / tests |
| tpov_00bb:4e3d | 0x2EB71 | 34 | tpov_00c2:57f1 | SAME |  | W | FightSpells.CotabHighRoutine case 0x57F1; High_routines_match_DS_72BA — spell 99 item power | tpov_0113:5852 | CHANGED-logic med | reuse | data / strings moved (5) | W | cited in C# / tests |
| tpov_00bb:4e8b | 0x2EBBF | 25 | tpov_00c2:411c | CHANGED-minor | spell routine for spell 63 | W | PoR port (same code) | tpov_0113:58ad | CHANGED-minor | small variant | [?] via SotSB the Curse partner is tpov_00c2:56fa; 25 → 25 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00bb:4eb8 | 0x2EBEC | 199 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:50f8 | 0x2EE2C | 20 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:5142 | 0x2EE76 | 52 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:51d1 | 0x2EF05 | 54 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:5272 | 0x2EFA6 | 31 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:52b8 | 0x2EFEC | 85 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:5382 | 0x2F0B6 | 116 | — | NEW |  |  |  | tpov_0113:58e5 | CHANGED-logic | SotSB variant |  | W | cited in C# / tests |
| tpov_00bb:54d9 | 0x2F20D | 84 | — | NEW |  |  |  | tpov_0113:5a11 | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| tpov_00bb:55c0 | 0x2F2F4 | 29 | — | NEW |  |  |  | tpov_0113:5a7c | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_00bb:560d | 0x2F341 | 159 | — | NEW |  |  |  | tpov_0113:5ad5 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_00bb:57b2 | 0x2F4E6 | 46 | — | NEW |  |  |  | tpov_0113:5cd8 | CHANGED-logic | SotSB variant |  | W | cited in C# / tests |
| tpov_00bb:582b | 0x2F55F | 75 | — | NEW |  |  |  | tpov_0113:6038 | CHANGED-logic | SotSB variant |  | W | cited in C# / tests |
| tpov_00bb:58e3 | 0x2F617 | 78 | — | NEW |  |  |  | tpov_0113:60ed | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_00bb:59ad | 0x2F6E1 | 25 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:59e7 | 0x2F71B | 25 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:5a2d | 0x2F761 | 154 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:5bc7 | 0x2F8FB | 83 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:5c8b | 0x2F9BF | 115 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:5dbd | 0x2FAF1 | 94 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:5eb8 | 0x2FBEC | 280 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:617e | 0x2FEB2 | 101 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:62b4 | 0x2FFE8 | 211 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:652d | 0x30261 | 176 | tpov_00c2:5f04 | CHANGED-logic `low` |  | W | EffectHandlers | — |  | variant | 145 → 176 instructions (+47 / −16), calls +4 (2 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00bb:6728 | 0x3045C | 113 | tpov_00c2:61b1 | CHANGED-logic `low` |  | W | EffectHandlers.CotabThrownLightning, EffectHandlers | — |  | variant | 99 → 113 instructions (+56 / −42), 4 new branches, calls +4 (2 to Curse-only routines) −5 | W | cited in C# / tests |
| tpov_00bb:6874 | 0x305A8 | 270 | tpov_00c2:5d24 | CHANGED-logic `low` |  | W | EffectHandlers.CotabConeBreath, EffectHandlers | tpov_0113:61ae | CHANGED-logic med | variant | 173 → 270 instructions (+121 / −24), 9 new branches, calls +9 (2 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00bb:6b64 | 0x30898 | 80 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00bb:6c36 | 0x3096A | 19 | tpov_00c2:63b2 | CHANGED-logic `low` | see `combat-menu.md` View / Use | W | oracle | tpov_0113:6440 | CHANGED-minor | variant | 29 → 19 instructions (+4 / −14), 2 new branches | W | cited in C# / tests |
| tpov_00bb:6c6b | 0x3099F | 42 | tpov_00c2:63ff | CHANGED-constants | see `camp.md` Rest → | W | oracle | tpov_0113:647f | CHANGED-logic `low` | small variant | same code, 2 record field offsets, 1 constant | W | cited in C# / tests |
| tpov_00bb:6cf9 | 0x30A2D | 119 | tpov_00c2:648d | CHANGED-constants | see `combat-menu.md` The combat screen (Client) | W | RestUi.SpellMessage; oracle + test | tpov_0113:6628 | CHANGED-constants | small variant | same code, 4 constants | W | cited in C# / tests |
| tpov_00bb:6dfb | 0x30B2F | 543 | tpov_00c2:658f | CHANGED-logic med | see `camp.md` View from the camp, shop, temple and loot menu | W | EffectHandlers, FightSpells.CotabRoutines, FightSpells; oracle + test | tpov_0113:67a1 | CHANGED-logic | variant | 446 → 543 instructions (+99 / −2) | W | cited in C# / tests |
| tpov_00bb:74dd | 0x31211 | 4 | tpov_00c2:6b34 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0113:6dd7 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_00e2, segment 4d1e, GAME.OVR 0x31810–0x33DAB: spells & effects (31 routines: SAME 8, CHANGED 21, NEW 2)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00e2:0000 | 0x31810 | 68 | tpov_00e3:0014 | CHANGED-logic | see `combat-menu.md` The combat screen (Client) | W | ICotabTerrainCalls, EffectHandlers.CotabStoningGaze, EffectHandlers.CotabRays; oracle | tpov_0145:0000 | CHANGED-logic | variant | 64 → 68 instructions (+6 / −2), 1 new branch | W | cited in C# / tests |
| tpov_00e2:00bd | 0x318CD | 30 | tpov_00e3:00c7 | CHANGED-logic med | see `camp.md` View from the camp, shop, temple and loot menu | W | ICotabItemCalls, CotabItemHandler.Run, CotabVenues.RemoveCurse; oracle + test | tpov_0145:0423 | CHANGED-logic | variant | 26 → 30 instructions (+8 / −4), 1 new branch | W | cited in C# / tests |
| tpov_00e2:0104 | 0x31914 | 113 | tpov_00e3:010a | CHANGED-logic | see `camp.md` Rest → | W | AfterCombat.CotabEndedEffects, AfterCombat.RemoveEffect, CotabAbilities; oracle | tpov_0145:00a6 | CHANGED-logic med | variant | 114 → 113 instructions (+3 / −4) | W | cited in C# / tests |
| tpov_00e2:026d | 0x31A7D | 141 | tpov_00e3:027a | CHANGED-logic | see `combat-format.md` The fight | W | EffectHandlers.CotabClasses; oracle | tpov_0145:0287 | CHANGED-logic | variant | 140 → 141 instructions (+9 / −8) | W | cited in C# / tests |
| tpov_00e2:0406 | 0x31C16 | 51 | — | NEW |  |  |  | tpov_0145:01e1 | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_00e2:0487 | 0x31C97 | 32 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00e2:04dd | 0x31CED | 1074 | tpov_00e3:0414 | CHANGED-logic `low` | see `combat-format.md` The fight | W | EclPartyRules.CotabSaveTriggerEffects, EclPartyRules.CotabEffectTrigger, EclPartyRules; oracle + test | tpov_0145:0466 | CHANGED-logic med | variant | 1050 → 1074 instructions (+488 / −464), 4 new branches, calls +3 (3 to Curse-only routines) −22 | W | cited in C# / tests |
| tpov_00e2:0caf | 0x324BF | 490 | tpov_00e3:0e47 | CHANGED-logic med | terrain effects (stinking cloud) after a step and at the end of round | W | EffectHandlers.CotabLevelByte, ICotabTerrainCalls, EffectHandlers.TerrainCotab; oracle + test | tpov_0145:0c52 | CHANGED-logic med | variant | 399 → 490 instructions (+161 / −70), 14 new branches, calls +16 −7 | W | cited in C# / tests |
| tpov_00e2:112c | 0x3293C | 57 | tpov_00e3:11dd | CHANGED-logic med | see `combat-format.md` The fight | W | PoR port (same code) | tpov_0145:0fcd | CHANGED-logic med | variant | 41 → 57 instructions (+18 / −2), 3 new branches | W | cited in C# / tests |
| tpov_00e2:11c2 | 0x329D2 | 100 | tpov_00e3:1245 | CHANGED-logic med | see `combat-format.md` The fight | W | Fight.AttackRollCotab, Fight.CotabPartyThac0Cell, FightSpells; oracle | tpov_0145:103a | CHANGED-logic med | variant | 65 → 100 instructions (+40 / −5), 7 new branches | W | cited in C# / tests |
| tpov_00e2:12c9 | 0x32AD9 | 68 | tpov_00e3:12f1 | CHANGED-logic med | see `combat-format.md` The fight | W | ICotabTerrainCalls, EffectCells.SaveSucceeded, EffectHandlers; oracle | tpov_0145:1137 | CHANGED-logic | variant | 56 → 68 instructions (+14 / −2), 1 new branch, calls +1 | W | cited in C# / tests |
| tpov_00e2:1374 | 0x32B84 | 29 | tpov_00e3:1381 | SAME | see `camp.md` Rest → | W | CotabCharacterCreation.Dice, ArenaBuilder, CotabVenues; oracle | tpov_0145:11c6 | SAME | reuse |  | W | cited in C# / tests |
| tpov_00e2:13bf | 0x32BCF | 17 | tpov_00e3:13cc | CHANGED-logic med | see `combat-format.md` The fight | W | FightSpells.CotabMagicMissile, FightSpells.CotabDamage, FightSpells.CotabFireball | tpov_0145:1211 | CHANGED-logic med | variant | 16 → 17 instructions (+3 / −2) | W | cited in C# / tests |
| tpov_00e2:13e5 | 0x32BF5 | 57 | tpov_00e3:13f0 | CHANGED-layout | see `start-menu.md` 3. Create | W | CotabCharacterCreation.AddEffect, ICotabTerrainCalls, EffectHandlers.CotabParalysingGaze; oracle | tpov_0145:1235 | CHANGED-logic med | reuse + PoD layout | same code, 6 record field offsets | W | cited in C# / tests |
| tpov_00e2:149c | 0x32CAC | 74 | tpov_00e3:14a7 | CHANGED-layout | see `combat-format.md` The fight | W | Fight.DropEffects, FightMoves.PutOutOfPlay, MonsterAi; test | tpov_0145:12e5 | CHANGED-layout | reuse + PoD layout | same code, 5 record field offsets | W | cited in C# / tests |
| tpov_00e2:1568 | 0x32D78 | 25 | tpov_00e3:1573 | SAME | see `camp.md` Magic menu | W | Fight; oracle + test | tpov_0145:13b1 | SAME | reuse |  | W | cited in C# / tests |
| tpov_00e2:15a0 | 0x32DB0 | 39 | tpov_00e3:15ab | CHANGED-constants | see `combat-format.md` The fight | W | EffectHandlers.RemoveEffectsHp0, Fight.CotabDroppedEffects, Fight.CotabDropSideEffect; oracle + test | tpov_0145:13e9 | CHANGED-constants | small variant | same code, 1 array base not in the data map, 2 record field offsets, 1 constant | W | cited in C# / tests |
| tpov_00e2:160b | 0x32E1B | 41 | tpov_00e3:164d | SAME | see `combat-format.md` The fight | W | CotabVenues.RemoveCurse | tpov_0145:1457 | CHANGED-logic med | reuse | data / strings moved (1) | W | cited in C# / tests |
| tpov_00e2:166e | 0x32E7E | 17 | tpov_00e3:16b0 | SAME | see `combat-format.md` The fight | W | PoR port (same code) | tpov_0145:149a | SAME | reuse |  | W | cited in C# / tests |
| tpov_00e2:1697 | 0x32EA7 | 29 | tpov_00e3:16d9 | SAME | see `combat-format.md` The fight | W | PoR port (same code) | tpov_0145:14c3 | CHANGED-minor | reuse |  | W | cited in C# / tests |
| tpov_00e2:16e6 | 0x32EF6 | 28 | tpov_00e3:1728 | SAME |  | W | FightSpells.CotabEnlarge, FightSpells.CotabStrength, FightSpells.CotabRaises | tpov_0145:1514 | SAME | reuse |  | W | cited in C# / tests |
| tpov_00e2:172f | 0x32F3F | 25 | tpov_00e3:1771 | SAME |  | W | CotabAbilities.Recalculate Better() (cites :1771) — Strength: keep the better value/percentage | tpov_0145:155d | CHANGED-minor | reuse |  | W | cited in C# / tests |
| tpov_00e2:177c | 0x32F8C | 94 | tpov_00e3:17be | CHANGED-logic |  | W | CotabAbilities Constitution HP Add() (cites :17be) — Constitution HP bonus per class level | tpov_0145:15ac | CHANGED-logic med | variant | 105 → 94 instructions (+0 / −11) | W | cited in C# / tests |
| tpov_00e2:186e | 0x3307E | 385 | tpov_00e3:18d9 | CHANGED-logic med |  | W | CotabVmHooks, CotabAbilities.Recalculate, CotabAbilities; oracle + test | tpov_0145:16c0 | CHANGED-logic med | variant | 585 → 385 instructions (+33 / −233), 11 new branches, calls +1 −2 | W | cited in C# / tests |
| tpov_00e2:1d19 | 0x33529 | 308 | tpov_00e3:1fba | CHANGED-logic med | see `combat-format.md` The fight | W | ICotabItemCalls, EffectHandlers.CotabFireShield, EffectHandlers; oracle | tpov_0145:1d84 | CHANGED-logic | variant | 306 → 308 instructions (+42 / −40), 4 new branches, calls +2 −3 | W | cited in C# / tests |
| tpov_00e2:2039 | 0x33849 | 88 | tpov_00e3:22e1 | CHANGED-logic | see `camp.md` Magic menu | W | ICotabTerrainCalls, EffectHandlers, FightSpells.CotabDispelEvil; oracle | tpov_0145:20c8 | CHANGED-logic | variant | 87 → 88 instructions (+3 / −2) | W | cited in C# / tests |
| tpov_00e2:212c | 0x3393C | 63 | tpov_00e3:23d5 | CHANGED-logic med | see `camp.md` Heal | W | CharacterView.PaladinHeal, CotabVenues, EffectHandlers.CotabRestoreHitPoints; oracle + test | tpov_0145:21bf | CHANGED-layout | variant | 71 → 63 instructions (+4 / −12), calls −1 | W | cited in C# / tests |
| tpov_00e2:21fc | 0x33A0C | 64 | tpov_00e3:24c7 | CHANGED-logic `low` | see `combat-format.md` The fight | W | PoR port (same code) | — |  | variant | 75 → 64 instructions (+19 / −30), 1 new branch, calls +1 −2 | W | cited in C# / tests |
| tpov_00e2:22b0 | 0x33AC0 | 66 | tpov_00e3:0d03 | CHANGED-logic `low` | effect handler 126 | W | EffectHandlers.CotabCloudCaster, CotabCloud.SearchCells; oracle | tpov_00a4:00dd | CHANGED-logic `low` | variant | 97 → 66 instructions (+16 / −47) | W | cited in C# / tests |
| tpov_00e2:237b | 0x33B8B | 197 | tpov_0064:0c1d | CHANGED-logic `low` | effect handler 40 | W | EffectHandlers.CotabCloudGone, CotabCloud, EffectHandlers; oracle | tpov_00a4:1096 | CHANGED-logic `low` | variant | 266 → 197 instructions (+56 / −125), 6 new branches, calls +1 | W | cited in C# / tests |
| tpov_00e2:2597 | 0x33DA7 | 4 | tpov_00e3:2590 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0145:228c | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_00ec, segment 4f78, GAME.OVR 0x33E9E–0x37D96: start-up & core, combat, sound & graphics (61 routines: SAME 9, CHANGED 45, NEW 7)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00ec:0000 | 0x33E9E | 18 | tpov_008d:0124 | CHANGED-logic `low` | see `combat-format.md` Start of round | W | FightRules.CotabPartyMoveCell; oracle + test | tpov_0178:0066 | CHANGED-logic `low` | variant | [?] via SotSB the Curse partner is tpov_0110:008d; 36 → 18 instructions (+7 / −25), calls +1 −1 | W | cited in C# / tests |
| tpov_00ec:0029 | 0x33EC7 | 179 | tpov_00ed:0023 | CHANGED-constants | stat recalculation: weapon (THAC0, Dex missile adjustment) | W | CotabPorImport.RecalcStats (EclVm.CotabStatRecalc, cites 4cb5:0023); CotabPartyOpcodeTests — stat recalculati… | tpov_0151:0000 | CHANGED-logic | small variant | same code, 7 array base not in the data maps, 24 record field offsets, 5 constants | W | cited in C# / tests |
| tpov_00ec:0226 | 0x340C4 | 44 | tpov_00ed:021e | CHANGED-constants | stat recalculation: armour movement | W | CotabPorImport.RecalcStats (cites :021e armour movement) — stat recalculation: armour movement | tpov_0151:01ee | CHANGED-minor | small variant | same code, 1 array base not in the data map, 7 record field offsets | W | cited in C# / tests |
| tpov_00ec:02ae | 0x3414C | 111 | tpov_00ed:02a6 | CHANGED-logic | stat recalculation: AC from readied items | W | CotabPorImport.RecalcStats (cites :02a6 AC) — stat recalculation: AC from readied items | tpov_0151:0278 | CHANGED-logic | variant | 104 → 111 instructions (+7 / −0), 1 new branch | W | cited in C# / tests |
| tpov_00ec:03e2 | 0x34280 | 52 | tpov_00ed:03c4 | CHANGED-layout | stat recalculation: encumbrance | W | PoR port (same code) | tpov_0151:0396 | CHANGED-layout | reuse + PoD layout | same code, 4 record field offsets | W | cited in C# / tests |
| tpov_00ec:0484 | 0x34322 | 317 | tpov_00ed:0466 | CHANGED-logic | item name (cached name build) | W | ClientResources, AfterCombat.ShareCotab, CotabVenues.ListRow; oracle + test | tpov_0151:0438 | CHANGED-logic | variant | 314 → 317 instructions (+3 / −0), 1 new branch, calls +1 −1 | W | cited in C# / tests |
| tpov_00ec:07c0 | 0x3465E | 181 | tpov_00ed:0798 | CHANGED-logic | party list redraw | W | ClientPlayer, ExploreScreen, EclVm; oracle + test | tpov_0151:07c4 | CHANGED-logic | variant | 168 → 181 instructions (+13 / −0), 2 new branches | W | cited in C# / tests |
| tpov_00ec:082b | 0x346C9 | 144 | — | NEW |  |  |  | — |  | new port |  | — | not a routine: the far call operand at tpov_00ec:0829 inside :07c0 (Ghidra false entry) |
| tpov_00ec:0987 | 0x34825 | 153 | — | NEW |  |  |  | tpov_0151:0987 | CHANGED-logic | SotSB variant |  | W | cited in C# / tests |
| tpov_00ec:0b21 | 0x349BF | 57 | tpov_00ed:0933 | CHANGED-calls | party list: name / AC column colour | W | FramePiece.PartyList / CombatScreen.DrawPanel via CreatureField AC; diff only the print routine's extra arg —… | tpov_0151:0b1c | CHANGED-logic | small variant | same code, 2 record field offsets; calls +1 −1 | W | cited in C# / tests |
| tpov_00ec:0baa | 0x34A48 | 77 | tpov_00ed:09ba | CHANGED-logic `low` | party list: HP number colour | W | FramePiece.PartyList / CombatScreen.DrawPanel (CreatureField.HpMax); diff only print's extra arg — party list… | tpov_0151:0ba6 | CHANGED-calls | variant | 34 → 77 instructions (+43 / −0), 1 new branch, calls +6 −1 | W | cited in C# / tests |
| tpov_00ec:0c95 | 0x34B33 | 222 | tpov_00ed:0a2d | CHANGED-logic med | creature icon and status panel redraw | W | CombatChooser, Fight, FightState.CotabPanelPending; oracle + test | tpov_0151:0c8f | CHANGED-minor | variant | 197 → 222 instructions (+25 / −0), 1 new branch, calls +2 | W | cited in C# / tests |
| tpov_00ec:0e7a | 0x34D18 | 28 | tpov_00ed:0bdb | CHANGED-constants | creature is helpless (status / effects) | W | Fight.RollAttacksCotab, FightMenu.MoveCotab, FightMoves.FreeAttacksCotab; oracle | tpov_0151:0e75 | CHANGED-constants | small variant | same code, 1 array base not in the data map | W | cited in C# / tests |
| tpov_00ec:0ebf | 0x34D5D | 353 | tpov_00ed:0c20 | CHANGED-logic med | stat recalculation | W | CotabCharacterCreation.Roll, CotabModify.Key, CotabPorImport.StrengthCode; oracle + test | tpov_0151:2141 | CHANGED-logic med | variant | 391 → 353 instructions (+22 / −60), 3 new branches, calls +2 (2 to Curse-only routines) −3 | W | cited in C# / tests |
| tpov_00ec:12e6 | 0x35184 | 120 | — | NEW |  |  |  | tpov_0151:25ea | CHANGED-logic med | SotSB variant |  | W | cited in C# / tests |
| tpov_00ec:142f | 0x352CD | 28 | tpov_0110:080c | CHANGED-logic `low` |  | W | EclVm.DoLoadFilesCotab, EclVm, CotabPictures.Load; test | tpov_0178:08a2 | CHANGED-logic `low` | variant | 51 → 28 instructions (+5 / −28), calls +1 −4 | W | cited in C# / tests |
| tpov_00ec:146b | 0x35309 | 27 | tpov_00ed:1108 | SAME | number to text (Str of an unsigned word) | W | PoR port (same code) | tpov_0151:0ef6 | SAME | reuse |  | W | reuse: Curse's port of the same code (Str of a word) |
| tpov_00ec:14a5 | 0x35343 | 25 | tpov_00ed:1142 | SAME | Str of a long integer (no drawing) | W | PoR port (same code) | — |  | reuse |  | W | reuse: Curse's port of the same code (Str of a long integer) |
| tpov_00ec:14de | 0x3537C | 54 | tpov_00ed:117b | SAME | AC from Dexterity | W | PoR port (same code) | tpov_0151:10fa | SAME | reuse |  | W | cited in C# / tests |
| tpov_00ec:1560 | 0x353FE | 54 | tpov_00ed:11fd | SAME | Dexterity adjustment (initiative, missile) | W | CotabPorImport.DexMissile, CotabPorImport.RecalcStats | tpov_0151:117c | SAME | reuse |  | W | cited in C# / tests |
| tpov_00ec:15e2 | 0x35480 | 62 | tpov_00ed:127f | SAME | strength code for the carrying allowance | W | PoR port (same code) | tpov_0151:11fe | SAME | reuse |  | W | cited in C# / tests |
| tpov_00ec:167a | 0x35518 | 64 | tpov_00ed:1317 | CHANGED-minor | Strength to-hit bonus | W | PoR port (same code) | tpov_0151:1296 | CHANGED-minor | small variant | 67 → 64 instructions (+0 / −3) | W | cited in C# / tests |
| tpov_00ec:1712 | 0x355B0 | 51 | tpov_00ed:13ba | CHANGED-minor | Strength damage bonus | W | PoR port (same code) | tpov_0151:1339 | CHANGED-minor | small variant | 54 → 51 instructions (+0 / −3) | W | cited in C# / tests |
| tpov_00ec:178d | 0x3562B | 89 | tpov_00ed:1440 | SAME | carrying allowance by strength code | W | PoR port (same code) | tpov_0151:13bf | CHANGED-logic | reuse |  | W | cited in C# / tests |
| tpov_00ec:186d | 0x3570B | 27 | tpov_00ed:1520 | CHANGED-logic | remove a memorised spell | W | EffectHandlers.CotabFeebleminded, EffectHandlers, Fight.HitCotab; oracle + test | tpov_0151:149f | CHANGED-logic | variant | cast spell's memorised byte gets bit 7, pending (pod110 README); 24 → 27 instructions (+4 / −1) | W | FightSpells.RemoveSpell(keep: true) + CampCareTests |
| tpov_00ec:18ef | 0x3578D | 86 | tpov_00ed:159c | CHANGED-logic | unlink and free an item | W | EclOpcodes, EclVm, CampSpells.FinishScribe; oracle | tpov_0151:151b | CHANGED-logic med | variant | 87 → 86 instructions (+3 / −4), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00ec:19de | 0x3587C | 67 | tpov_00ed:1690 | CHANGED-logic med | append an item copy to a character | W | PoR port (same code) | tpov_0151:164e | CHANGED-logic med | variant | 53 → 67 instructions (+14 / −0), 3 new branches, calls +1 (1 to Curse-only routines) | W | cited in C# / tests |
| tpov_00ec:1aac | 0x3594A | 46 | tpov_00ed:172c | SAME | row-24 message | W | CampScreens.ScribeMessage, CharacterView.PaladinHeal, CharacterView.Cut40; oracle + test | tpov_0151:16e3 | SAME | reuse |  | W | cited in C# / tests |
| tpov_00ec:1b08 | 0x359A6 | 109 | tpov_00ed:1788 | CHANGED-layout | combat / status message line | W | CampScreens.PanelMessage, CampScreens, CampContext.CotabCast; oracle + test | tpov_0151:173f | CHANGED-minor | reuse + PoD layout | same code, 2 text | W | cited in C# / tests |
| tpov_00ec:1bef | 0x35A8D | 25 | tpov_00ed:186f | SAME | clear the message window | W | RestUi, RestUi.SpellMessage, CharacterView.PaladinHeal; oracle + test | tpov_0151:1827 | CHANGED-minor | reuse | data / strings moved (1) | W | cited in C# / tests |
| tpov_00ec:1c22 | 0x35AC0 | 60 | tpov_00ed:18a2 | CHANGED-logic | character name in its colour (in play, hostile) | W | RestUi.SpellMessage, CharacterView.PanelLine; oracle | tpov_0151:185c | CHANGED-logic | variant | 53 → 60 instructions (+7 / −0), 2 new branches | W | cited in C# / tests |
| tpov_00ec:1cbc | 0x35B5A | 168 | tpov_00ed:1924 | CHANGED-logic med | draw an icon at a cell (picture, slot, mirror) | W | FlightAnimation.MissileCotab; oracle | tpov_0151:18e5 | CHANGED-logic med | variant | 123 → 168 instructions (+58 / −13), 2 new branches | W | cited in C# / tests |
| tpov_00ec:1e6d | 0x35D0B | 44 | tpov_00ed:1a59 | CHANGED-layout | hit / effect icon flash with delays | W | EffectHandlers.CotabFly, FlightAnimation.Ray; oracle | tpov_0151:1a11 | CHANGED-minor | reuse + PoD layout | same code, 4 text | W | cited in C# / tests |
| tpov_00ec:1eb8 | 0x35D56 | 28 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00ec:1f07 | 0x35DA5 | 610 | tpov_00ed:1aa4 | CHANGED-logic | moving icon (flight path) | W | CombatChooser.FlightCotab, FightSpells.CotabConeResidue, FlightAnimation.MissileCotab; oracle + test | tpov_0151:1a5e | CHANGED-logic med | variant | 596 → 610 instructions (+21 / −7), 1 new branch, calls +3 (3 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00ec:2601 | 0x3649F | 161 | tpov_00ed:218a | CHANGED-minor | effect message (text and pause) | W | CombatChooser, ICotabTempleCalls, EffectHandlers.CotabSnakes; oracle | tpov_0151:270f | CHANGED-logic | small variant | 160 → 161 instructions (+2 / −1), calls +2 −2 | W | cited in C# / tests |
| tpov_00ec:27c1 | 0x3665F | 37 | tpov_00ed:2345 | CHANGED-layout | find a creature's effect record by id | W | EclOpcodes, FightItemScreens.HealShownCotab, FightSpells.CotabMiscasts; oracle | tpov_0151:28c8 | CHANGED-logic med | reuse + PoD layout | same code, 2 record field offsets | W | cited in C# / tests |
| tpov_00ec:2851 | 0x366EF | 78 | tpov_00ed:23d5 | CHANGED-logic med | what a hit does (HP, status) | W | Fight.HitCotab | tpov_0151:2953 | CHANGED-logic med | variant | 80 → 78 instructions (+9 / −11) | W | cited in C# / tests |
| tpov_00ec:296e | 0x3680C | 57 | tpov_00ed:24f7 | CHANGED-logic med | healed-amount message | W | FightSpells.CotabHealFirst, FightSpells | tpov_0151:2a75 | CHANGED-minor | variant | 47 → 57 instructions (+12 / −2), 2 new branches, calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_00ec:29f3 | 0x36891 | 13 | tpov_00ed:2564 | CHANGED-layout | opposite side test (attack-ally check) | W | EffectHandlers.CotabConeBreath; oracle | tpov_0151:2af8 | CHANGED-layout | reuse + PoD layout | same code, 1 record field offset | W | cited in C# / tests |
| tpov_00ec:2a17 | 0x368B5 | 29 | tpov_00ed:2588 | CHANGED-layout | count the teams (DS:6814 / 6815) | W | oracle | tpov_0151:2b1c | CHANGED-logic med | reuse + PoD layout | same code, 4 record field offsets | W | cited in C# / tests |
| tpov_00ec:2a6f | 0x3690D | 165 | tpov_00ed:25e0 | CHANGED-logic med | count enemies within range | W | FightMoves.FreeAttacksCotab, MonsterAi.EquipWeaponCotab; oracle + test | tpov_0151:2b70 | CHANGED-logic med | variant | 114 → 165 instructions (+59 / −8), 6 new branches, calls +1 | W | cited in C# / tests |
| tpov_00ec:2c22 | 0x36AC0 | 79 | tpov_00ed:2708 | CHANGED-minor | distance between two creatures | W | EffectHandlers.CotabSpit, EffectHandlers.CotabRays, EffectHandlers.CotabArenaNil; oracle | tpov_0151:2d10 | CHANGED-logic med | small variant | 81 → 79 instructions (+0 / −2) | W | cited in C# / tests |
| tpov_00ec:2cf6 | 0x36B94 | 20 | tpov_00ed:27e4 | CHANGED-layout | end a creature's actions | W | EffectHandlers, EffectHandlers.CotabSnakes; oracle + test | tpov_0151:2dec | CHANGED-layout | reuse + PoD layout | same code, 6 record field offsets | W | cited in C# / tests |
| tpov_00ec:2d45 | 0x36BE3 | 28 | tpov_00ed:2833 | CHANGED-logic | Guard | W | test | tpov_0151:2e3b | CHANGED-layout | variant | 24 → 28 instructions (+4 / −0), 1 new branch | W | cited in C# / tests |
| tpov_00ec:2d90 | 0x36C2E | 112 | tpov_00ed:286f | CHANGED-logic `low` | spell table entry (DS:31FA + 16·id) | W | FightSpells.CotabCasterLevel, FightSpells, CotabProgram.SpellTableBase; oracle + test | tpov_0151:2e86 | CHANGED-logic `low` | variant | 149 → 112 instructions (+41 / −78), 6 new branches, calls +8 −5 | W | cited in C# / tests |
| tpov_00ec:2ed1 | 0x36D6F | 119 | tpov_00ed:2a29 | CHANGED-logic med | screen redraw by case (hall, camp, loot, shop pictures and boxes) | W | CampScreens, CharacterView.PaladinHeal, CharacterView; oracle + test | tpov_0151:3031 | CHANGED-logic med | variant | 113 → 119 instructions (+27 / −21), 2 new branches, calls +10 (10 to Curse-only routines) −10 | W | cited in C# / tests |
| tpov_00ec:301c | 0x36EBA | 235 | tpov_00ed:2b66 | CHANGED-logic | position line | W | ClientPlayer, EclAreaLoopRules.NoAreaMapCell, EclProfiles; test | tpov_0151:316a | CHANGED-logic med | variant | 248 → 235 instructions (+14 / −27), calls +4 −7 | W | cited in C# / tests |
| tpov_00ec:324c | 0x370EA | 21 | tpov_00ed:2dc0 | CHANGED-calls | screen clear | W | display: Client redraws its combat screen (FightMenu.Cast, CombatChooser.Notice; settled s151 (b): the Client… | tpov_0151:3430 | CHANGED-minor | small variant | same code, calls +2 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_00ec:3280 | 0x3711E | 23 | tpov_00ed:2fe4 | CHANGED-constants | has a ranged weapon | W | FightRules.HasRangedWeapon (layout only); cotab_attack_oracle.py — has a ranged weapon readied | tpov_0151:3466 | CHANGED-constants | small variant | same code, 1 array base not in the data map, 3 record field offsets | W | cited in C# / tests |
| tpov_00ec:32c3 | 0x37161 | 32 | tpov_00ed:3027 | CHANGED-logic med | has a throwable weapon | W | FightRules.HasThrowableWeapon / DropSpentWeapon (layout only); cotab_attack_oracle.py — has a throwable weapo… | tpov_0151:34a9 | CHANGED-logic med | variant | 27 → 32 instructions (+7 / −2), 1 new branch | W | cited in C# / tests |
| tpov_00ec:330e | 0x371AC | 69 | tpov_00ed:306c | CHANGED-constants | find ranged ammunition | W | FightState.CotabAttacking, MonsterAi | tpov_0151:34fd | CHANGED-logic med | small variant | same code, 1 array base not in the data map, 6 record field offsets | W | cited in C# / tests |
| tpov_00ec:33e6 | 0x37284 | 58 | tpov_00ed:335f | CHANGED-layout | see `combat-format.md` Program units of the fight | W | CombatChooser, MonsterAi.BandageCotab, AiMessage; oracle + test | tpov_0151:35cb | CHANGED-logic | reuse + PoD layout | same code, 9 record field offsets, 1 text | W | cited in C# / tests |
| tpov_00ec:3497 | 0x37335 | 187 | tpov_00ed:2e23 | CHANGED-logic `low` | ask whom (member pick prompt) | W | CharacterView.PaladinHeal, MemberPick, ChoiceRequest.PromptAsIs; oracle | tpov_0151:36a2 | CHANGED-logic `low` | variant | 163 → 187 instructions (+65 / −41), 9 new branches, calls +2 (2 to Curse-only routines) −4 | W | cited in C# / tests |
| tpov_00ec:36c5 | 0x37563 | 226 | tpov_008d:29bc | CHANGED-logic `low` |  | W | CombatMap.DirectionTowardCotab, Fight.CotabDirection, MonsterAi; oracle | tpov_0151:38c8 | CHANGED-logic `low` | variant | 226 → 226 instructions (+8 / −8), 8 new branches | W | cited in C# / tests |
| tpov_00ec:38fa | 0x37798 | 200 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00ec:3b46 | 0x379E4 | 232 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00ec:3d89 | 0x37C27 | 52 | tpov_00a7:24ee | CHANGED-minor `low` | effect handler 90 | W | CotabModify.ConAdjust | tpov_00ef:22cf | CHANGED-minor `low` | small variant | 52 → 52 instructions (+2 / −2) | W | cited in C# / tests |
| tpov_00ec:3e0e | 0x37CAC | 36 | tpov_003c:1240 | CHANGED-logic `low` | ECL CLRMON handler | W | PoR port (same code) | — |  | variant | 36 → 36 instructions (+7 / −7), calls +2 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_00ec:3e76 | 0x37D14 | 65 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00ec:3ef4 | 0x37D92 | 4 | tpov_00ed:340e | SAME `low` | Turbo Pascal run-time / library | — |  | tpov_0151:3b15 | CHANGED-minor `low` | library |  | — |  |

#### Unit tpov_00ff, segment 5368, GAME.OVR 0x37F6B–0x38065: end game (3 routines: SAME 0, CHANGED 0, NEW 3)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00ff:0000 | 0x37F6B | 82 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00ff:00cc | 0x38037 | 17 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_00ff:00f6 | 0x38061 | 4 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |

#### Unit tpov_0102, segment 5378, GAME.OVR 0x38078–0x393DE: shops, items & treasure, spells & effects (16 routines: SAME 1, CHANGED 14, NEW 1)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0102:0000 | 0x38078 | 265 | tpov_00fe:000f | CHANGED-logic `low` | level stats (hit dice, saves, slots) | W | CotabPorImport.RecalcSpellSlots, CotabFight, CotabProgram.LevelTables | tpov_0164:0000 | CHANGED-logic med | variant | 347 → 265 instructions (+67 / −149), 7 new branches, calls +3 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0102:02f5 | 0x3836D | 233 | tpov_00fe:03c6 | CHANGED-logic med | class-derived recalculation: THAC0 base, highest level, attacks, slots, saves, thief skil… | W | CotabClassChange.Change, CotabPorImport.StrengthCode, CotabPorImport.RecalcClassStats; oracle + test | tpov_0164:0366 | CHANGED-logic med | variant | 247 → 233 instructions (+44 / −58), 18 new branches, calls +1 | W | cited in C# / tests |
| tpov_0102:0594 | 0x3860C | 100 | tpov_00fe:0686 | CHANGED-logic med | see `start-menu.md` 3. Create | W | CotabCharacterCreation.Roll, CotabModify.Keep, CotabPorImport.RecalcClericBonus; oracle | tpov_0164:062c | CHANGED-logic med | variant | 123 → 100 instructions (+27 / −50), 4 new branches, calls +1 −1 | W | cited in C# / tests |
| tpov_0102:06d7 | 0x3874F | 29 | tpov_0064:01df | CHANGED-logic `low` |  | W | EffectHandlers | tpov_0164:07be | CHANGED-logic med | variant | 20 → 29 instructions (+14 / −5), 2 new branches | W | cited in C# / tests |
| tpov_0102:0738 | 0x387B0 | 215 | tpov_00fe:07fb | CHANGED-logic med | see `start-menu.md` 3. Create | W | CotabCharacterCreation.PickClass, CotabPorImport.RecalcSaves | tpov_0164:07f9 | CHANGED-logic med | variant | 289 → 215 instructions (+19 / −93), 3 new branches, calls +1 | W | cited in C# / tests |
| tpov_0102:0970 | 0x389E8 | 151 | tpov_00fe:0aea | CHANGED-logic med | see `start-menu.md` 3. Create | W | CotabCharacterCreation.PickClass, CotabPorImport.RecalcThiefSkills, CotabVmHooks.ThiefSkillsAsProgram; oracle… | tpov_0164:0ac6 | CHANGED-logic med | variant | 224 → 151 instructions (+9 / −82), 1 new branch, calls +1 −1 | W | cited in C# / tests |
| tpov_0102:0af3 | 0x38B6B | 31 | tpov_00fe:12aa | CHANGED-logic |  | W | CotabStartMenu.HumanChangeOffered, FightSpells.CanReadScrollCotab; oracle + test | tpov_0164:0c4d | CHANGED-logic | variant | 33 → 31 instructions (+2 / −4), 1 new branch | W | cited in C# / tests |
| tpov_0102:0b4a | 0x38BC2 | 31 | tpov_00fe:1306 | CHANGED-logic |  | W | CotabClassChange.CurrentClass, FightSpells.FirstClassCotab | tpov_0164:0ca3 | CHANGED-logic | variant | 33 → 31 instructions (+2 / −4), 1 new branch | W | cited in C# / tests |
| tpov_0102:0ba1 | 0x38C19 | 29 | tpov_00fe:1362 | CHANGED-constants |  | W | CotabClassChange.CurrentLevel, CotabPorImport.EarlierClassActive, EclMemory.CotabSecondClassActive | tpov_0164:0cf9 | CHANGED-constants | small variant | same code, 3 record field offsets, 2 constants | W | cited in C# / tests |
| tpov_0102:0bf2 | 0x38C6A | 13 | tpov_00fe:13b2 | CHANGED-constants |  | W | CotabStartMenu.HumanChangeOffered; oracle | tpov_0164:0d49 | CHANGED-logic med | small variant | same code, 1 record field offset, 1 constant | W | cited in C# / tests |
| tpov_0102:0c12 | 0x38C8A | 17 | tpov_00fe:13d1 | CHANGED-logic | reads the level at class change (`cotab-character-format.md`) | W | CotabPorImport.EarlierClassActive, DoorMember, EclMemory.CotabSecondClassActive; oracle + test | tpov_0164:0d6b | CHANGED-logic med | variant | 17 → 17 instructions (+1 / −1), 1 new branch | W | cited in C# / tests |
| tpov_0102:0c3b | 0x38CB3 | 144 | tpov_00fe:0d3e | CHANGED-constants | class change helper (called by the class change); s118: Curse port `CotabClassChange` (`c… | W | CotabClassChange.Qualifies, CotabClassChange; oracle | tpov_0164:0d97 | CHANGED-logic | small variant | same code, 6 array base not in the data maps, 2 record field offsets | W | cited in C# / tests |
| tpov_0102:0e0c | 0x38E84 | 419 | tpov_00fe:0eed | CHANGED-logic med | class change: new class pick and qualification check (dual class); s118: Curse port `Cota… | W | CotabClassChange, PartyMenuFlow.CotabChangeClass, CotabTextCatalog; oracle + test | tpov_0164:0f49 | CHANGED-logic med | variant | 358 → 419 instructions (+72 / −11), 5 new branches, calls +12 (4 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0102:1276 | 0x392EE | 35 | tpov_0064:201e | CHANGED-logic `low` | effect handler 102 | W | PoR port (same code) | — |  | variant | 26 → 35 instructions (+22 / −13), 2 new branches, calls +1 −2 | W | cited in C# / tests |
| tpov_0102:12d1 | 0x39349 | 55 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0102:1362 | 0x393DA | 4 | tpov_00fe:13fa | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0164:1351 | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |

#### Unit tpov_0108, segment 54af, GAME.OVR 0x39419–0x3B7D2: menus, party & creation (43 routines: SAME 9, CHANGED 11, NEW 23)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0108:0000 | 0x39419 | 38 | tpov_0104:000f | SAME | list window: entry k of a list | W | PoR port (same code) | tpov_016b:0000 | CHANGED-logic med | reuse |  | W | cited in C# / tests |
| tpov_0108:0067 | 0x39480 | 25 | tpov_0104:0076 | SAME | list window: the list's length | W | PoR port (same code) | tpov_016b:0062 | CHANGED-logic med | reuse |  | W | cited in C# / tests |
| tpov_0108:00ab | 0x394C4 | 13 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0108:00cb | 0x394E4 | 31 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0108:0135 | 0x3954E | 95 | tpov_0104:00da | CHANGED-logic med | menu routine: parse the menu words (digits and capitals start words) | W | PoR port (same code) | tpov_016b:00c3 | CHANGED-logic med | variant | 93 → 95 instructions (+17 / −15), 2 new branches, calls +1 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0108:025a | 0x39673 | 191 | tpov_0104:01e9 | CHANGED-logic med | menu routine: draw the menu line | W | Program.cs, CombatScreen.CurseLit, ExploreScreen | tpov_016b:01d0 | CHANGED-logic med | variant | 180 → 191 instructions (+47 / −36), 2 new branches, calls +4 (2 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0108:043c | 0x39855 | 24 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0108:048a | 0x398A3 | 44 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:050c | 0x39925 | 105 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:0679 | 0x39A92 | 29 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:06d2 | 0x39AEB | 88 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:07cc | 0x39BE5 | 27 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:081e | 0x39C37 | 102 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:093e | 0x39D57 | 33 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:09a6 | 0x39DBF | 24 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:09f0 | 0x39E09 | 20 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:0a29 | 0x39E42 | 117 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:0b84 | 0x39F9D | 16 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:0bae | 0x39FC7 | 48 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:0c51 | 0x3A06A | 24 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:0c90 | 0x3A0A9 | 39 | — | NEW |  |  |  | — |  | new port |  | N | tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client's mouse |
| tpov_0108:0d0f | 0x3A128 | 18 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0108:0d42 | 0x3A15B | 18 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0108:0d75 | 0x3A18E | 36 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0108:0e07 | 0x3A220 | 127 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0108:0f5d | 0x3A376 | 36 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0108:1009 | 0x3A422 | 605 | tpov_0104:03d8 | CHANGED-logic `low` | menu routine (horizontal words) | W | ClientPlayer, CotabRecolouredPicture.StartPasses, CotabSpellMenus.FireShield; oracle + test | tpov_016b:03c9 | CHANGED-logic `low` | variant | 365 → 605 instructions (+403 / −163), 54 new branches, calls +35 (30 to Curse-only routines) −11 | W | cited in C# / tests |
| tpov_0108:167d | 0x3AA96 | 13 | tpov_0104:07ee | SAME | see `start-menu.md` 1a. The introduction | W | CampScreens, CombatChooser, CotabEndKey; oracle | tpov_016b:0d08 | CHANGED-minor | reuse |  | W | cited in C# / tests |
| tpov_0108:1693 | 0x3AAAC | 52 | tpov_0104:0804 | SAME | list window: last label at or above k (result unused by 0x2D073) | W | PoR port (same code) | tpov_016b:0d20 | CHANGED-logic med | reuse |  | W | cited in C# / tests |
| tpov_0108:1726 | 0x3AB3F | 139 | tpov_0104:0897 | CHANGED-logic | list window: the rows from the top | W | ListWindowRoutine.DrawRows (label rows +0x29 in label colour, space fill); Curse only adds a 0 draw argument… | tpov_016b:0dac | CHANGED-logic | variant | 121 → 139 instructions (+22 / −4), calls +3 (2 to Curse-only routines) | W | cited in C# / tests |
| tpov_0108:189b | 0x3ACB4 | 31 | tpov_0104:09d3 | SAME | list window: first non-space index | W | PoR port (same code) | tpov_016b:0f22 | SAME | reuse |  | W | cited in C# / tests |
| tpov_0108:18e7 | 0x3AD00 | 29 | tpov_0104:0a1f | SAME | list window: last non-space index | W | PoR port (same code) | tpov_016b:0f6e | SAME | reuse |  | W | cited in C# / tests |
| tpov_0108:192d | 0x3AD46 | 70 | tpov_0104:0a65 | CHANGED-minor | list window: the highlighted row | W | Chrome, Chrome.CurseLitSpan; test | tpov_016b:0fb4 | CHANGED-minor | small variant | 71 → 70 instructions (+1 / −2) | W | cited in C# / tests |
| tpov_0108:19cb | 0x3ADE4 | 109 | tpov_0104:0b07 | CHANGED-logic | list window: the row unlit | W | ListWindowRoutine.DrawLit(false) with Trimmed; Curse only adds a 0 draw argument — list window: redraws the c… | tpov_016b:1056 | CHANGED-logic | variant | 111 → 109 instructions (+2 / −4) | W | cited in C# / tests |
| tpov_0108:1ac4 | 0x3AEDD | 98 | tpov_0104:0c08 | CHANGED-logic med | see `combat-menu.md` The combat screen (Client) | W | PoR port (same code) | tpov_016b:1157 | CHANGED-logic med | variant | 103 → 98 instructions (+21 / −26), 3 new branches, calls +2 | W | cited in C# / tests |
| tpov_0108:1be8 | 0x3B001 | 49 | tpov_0104:0d38 | CHANGED-layout | see `combat-menu.md` The combat screen (Client) | W | PoR port (same code) | tpov_016b:1287 | CHANGED-layout | reuse + PoD layout | same code, 6 record field offsets | W | cited in C# / tests |
| tpov_0108:1c80 | 0x3B099 | 44 | tpov_0104:0dca | CHANGED-logic med | see `combat-menu.md` The combat screen (Client) | W | PoR port (same code) | tpov_016b:1319 | CHANGED-logic med | variant | 68 → 44 instructions (+0 / −24) | W | cited in C# / tests |
| tpov_0108:1cfe | 0x3B117 | 22 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0108:1d45 | 0x3B15E | 479 | tpov_0104:0e9f | CHANGED-logic med | vertical list / item list window | W | CotabClassChange, MenuHighlight.ListEnteredCotab, PartyMenuFlow; oracle + test | tpov_016b:13ee | CHANGED-logic med | variant | 317 → 479 instructions (+183 / −21), 22 new branches, calls +7 (5 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0108:2254 | 0x3B66D | 43 | tpov_0104:11e4 | CHANGED-logic med | yes / no question | W | CharacterView.PaladinHeal, CharacterView, PartyMenuFlow.CotabEndSaveQuestion; oracle | tpov_016b:1885 | CHANGED-logic med | variant | 52 → 43 instructions (+14 / −23), 2 new branches, calls +1 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0108:22b0 | 0x3B6C9 | 58 | tpov_0104:1253 | SAME | builds a linked list of N records of 0x2E bytes (GetMem each, next pointer at +0x2A; read… | W | oracle | tpov_016b:18f5 | CHANGED-logic | reuse |  | W | cited in C# / tests |
| tpov_0108:2363 | 0x3B77C | 29 | tpov_0104:1306 | SAME | see `camp.md` Magic menu | W | oracle | tpov_016b:19a4 | CHANGED-logic med | reuse |  | W | cited in C# / tests |
| tpov_0108:23b5 | 0x3B7CE | 4 | tpov_0104:1358 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_016b:19f1 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_010e, segment 56eb, GAME.OVR 0x3B877–0x3B90B: VM & explore (2 routines: SAME 1, CHANGED 0, NEW 1)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_010e:0000 | 0x3B877 | 50 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_010e:0090 | 0x3B907 | 4 | tpov_010d:01a5 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0174:012f | CHANGED-minor `low` | reuse |  | W | cited in C# / tests |

#### Unit tpov_0111, segment 56f5, GAME.OVR 0x3B914–0x3C5C0: sound & graphics (9 routines: SAME 1, CHANGED 3, NEW 5)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0111:0000 | 0x3B914 | 67 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0111:00a8 | 0x3B9BC | 105 | — | NEW |  |  |  | tpov_0178:0000 | CHANGED-logic `low` | SotSB variant |  | W | cited in C# / tests |
| tpov_0111:01f1 | 0x3BB05 | 752 | tpov_0110:0103 | CHANGED-logic `low` | picture / sprite loader (frame table DS:6ABE) | W | CampScreens.CotabPictures, ClientPlayer, CotabEndScreens | — |  | variant | 450 → 752 instructions (+530 / −228), 30 new branches, calls +32 (17 to Curse-only routines) −12 | W | cited in C# / tests |
| tpov_0111:096e | 0x3C282 | 101 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0111:0a91 | 0x3C3A5 | 52 | tpov_0110:074d | CHANGED-logic med | sprite renderer (encounter close-up frame) | W | EncounterHost.DrawCotab, EncounterHost; test | tpov_0178:07e3 | CHANGED-logic med | variant | 74 → 52 instructions (+16 / −38), 1 new branch, calls +1 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0111:0b1c | 0x3C430 | 64 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0111:0baf | 0x3C4C3 | 14 | tpov_0110:087a | CHANGED-minor |  | W | ClientPlayer.PictureCovered, CotabEndScreens, ExploreScreen.DrawBigPictureLayout; oracle + test | tpov_0178:0910 | CHANGED-minor | small variant | 12 → 14 instructions (+2 / −0), calls +3 (2 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0111:0bd8 | 0x3C4EC | 94 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0111:0ca8 | 0x3C5BC | 4 | tpov_0110:0899 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0178:093b | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_012a, segment 57c0, GAME.OVR 0x3C671–0x3D8DE: sound & graphics (13 routines: SAME 3, CHANGED 8, NEW 2)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_012a:0000 | 0x3C671 | 148 | tpov_0116:000f | CHANGED-constants | area map draw | W | AreaMap (view3d.md DrawAreaMap, PoR 0x2E8F7) (PoR 0x2E8F7 logic); Curse area maps 0 px vs DOSBox-X (cotab-pro… | tpov_017e:0000 | CHANGED-minor | small variant | same code, 2 constants, 4 text | W | cited in C# / tests |
| tpov_012a:0156 | 0x3C7C7 | 12 | tpov_0116:0165 | SAME | view colours: backdrop bytes DS:6A60–6A63 | W | CotabBackdrop.Redraw | tpov_017e:015a | CHANGED-minor | reuse | data / strings moved (4) | W | cited in C# / tests |
| tpov_012a:019d | 0x3C80E | 163 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_012a:034b | 0x3C9BC | 108 | tpov_0116:0434 | CHANGED-constants | 3D view: DrawWallPiece | W | View3D.DrawWallPiece (PoR 0x2EB08 on Curse wall-set data); Curse 3D views 0 px vs DOSBox-X (cotab-program-tab… | tpov_017e:0429 | CHANGED-constants | small variant | same code, 3 array base not in the data maps | W | cited in C# / tests |
| tpov_012a:0459 | 0x3CACA | 18 | tpov_0116:0542 | SAME | range test: both arguments in 0..15, the view grid (read s151; `EncounterRules.ViewDistan… | W | PoR port (same code) | tpov_017e:0537 | SAME | reuse |  | W | cited in C# / tests |
| tpov_012a:048a | 0x3CAFB | 122 | tpov_0116:0573 | CHANGED-constants | see `combat-map.md` The wall between two squares | W | EclVm.RunStepCommand, EclVm.ForwardKey, AreaLoop.VmStep; oracle + test | tpov_017e:0568 | SAME | small variant | same code, 1 constant | W | cited in C# / tests |
| tpov_012a:05b9 | 0x3CC2A | 105 | tpov_0116:06a2 | CHANGED-constants | see `combat-format.md` CALL ids (handler | W | DoorMap wall type (0x2ED72) + noWrapOffMap (CotabImporter.NoWrapScripts); EncounterHost.Call; cotab-ecl.md "N… | tpov_017e:0697 | SAME | small variant | same code, 1 constant | W | cited in C# / tests |
| tpov_012a:06bc | 0x3CD2D | 46 | tpov_0116:07a5 | CHANGED-constants | see `combat-format.md` CALL ids (handler | W | ArenaBuilder.BuildDungeonCotab, EncounterHost; oracle | tpov_017e:079a | SAME | small variant | same code, 1 constant | W | cited in C# / tests |
| tpov_012a:0737 | 0x3CDA8 | 871 | tpov_0116:0820 | CHANGED-logic | 3D view draw (Draw3DView) | W | ExploreScreen, AreaLoop.ViewOverBigPicture, CotabBackdrop.Redraw; oracle + test | tpov_017e:0815 | CHANGED-logic | variant | 826 → 871 instructions (+45 / −0), 2 new branches, calls +5 (5 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_012a:0f5f | 0x3D5D0 | 37 | — | NEW |  |  |  | — |  | new port |  | W | BACK1 load: PodView3D.Redraw (cited as :0f5f / :0fa3) |
| tpov_012a:0fdc | 0x3D64D | 132 | tpov_0116:1025 | CHANGED-logic `low` | wall-set loader (WALLDEF<d>) | W | EclVm.DoLoadPiecesCotab, EclProfiles, WallSetCache.StoresTenAsZero | tpov_017e:101b | CHANGED-logic `low` | variant | 278 → 132 instructions (+20 / −166), calls +4 (4 to Curse-only routines) −9 | W | cited in C# / tests |
| tpov_012a:1150 | 0x3D7C1 | 108 | tpov_0116:130d | CHANGED-logic med | see `ecl-format.md` Where the scripts live | W | EclVm.DoLoadFilesCotab | tpov_017e:130a | CHANGED-logic med | variant | 124 → 108 instructions (+3 / −19), calls +2 (2 to Curse-only routines) −4 | W | Load3DMap: PodMap3D / PodGame.Load3DMap (byte +0xC5 := id); oracle (pod_map_bits_oracle.py) |
| tpov_012a:1269 | 0x3D8DA | 4 | tpov_0116:144c | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_017e:1449 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_0130, segment 58e7, GAME.OVR 0x3D945–0x3E4EA: combat (8 routines: SAME 4, CHANGED 4, NEW 0)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0130:0000 | 0x3D945 | 17 | tpov_011c:0005 | SAME | see `spells-effects.md` Handlers 73–139 | W | PoR port (same code) | tpov_0186:0000 | SAME | reuse |  | W | cited in C# / tests |
| tpov_0130:002e | 0x3D973 | 158 | tpov_011c:0033 | SAME | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | SortTargets (same sort, list base moved DS:6EAE); targets oracle 300 cases (cotab-fight.md "Targets") — sort… | tpov_0186:002e | CHANGED-logic med | reuse | data / strings moved (13) | W | cited in C# / tests |
| tpov_0130:01a0 | 0x3DAE5 | 58 | tpov_011c:01a5 | SAME | see `combat-menu.md` The combat screen (Client) | W | FightSpells | tpov_0186:0196 | CHANGED-logic med | reuse |  | W | cited in C# / tests |
| tpov_0130:0247 | 0x3DB8C | 133 | tpov_011c:024c | CHANGED-constants | see `combat-menu.md` The combat screen (Client) | W | CotabLine.Step | tpov_0186:023f | CHANGED-logic | small variant | same code, 1 array base not in the data map | W | cited in C# / tests |
| tpov_0130:03ec | 0x3DD31 | 141 | tpov_011c:03f1 | CHANGED-logic | see `combat-menu.md` Aim | W | EffectHandlers.CotabRays, FightSpells, FightSpells.SightWalk; oracle | tpov_0186:03e3 | CHANGED-logic | variant | 141 → 141 instructions (+4 / −4) | W | cited in C# / tests |
| tpov_0130:0549 | 0x3DE8E | 410 | tpov_011c:054a | CHANGED-constants | see `combat-menu.md` Cast , from the menu with no spell) | W | FightMoves.FreeAttacksCotab; oracle | tpov_0186:0543 | CHANGED-constants | small variant | same code, 2 array base not in the data maps | W | cited in C# / tests |
| tpov_0130:08d7 | 0x3E21C | 295 | tpov_011c:08d8 | CHANGED-minor | see `combat-menu.md` Candidates | W | CombatMap.SecondListed, EffectHandlers, EffectHandlers.CotabBerserk; oracle + test | tpov_0186:08d1 | CHANGED-logic | small variant | 297 → 295 instructions (+0 / −2) | W | cited in C# / tests |
| tpov_0130:0ba1 | 0x3E4E6 | 4 | tpov_011c:0ba8 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0186:0b9e | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_0135, segment 59a2, GAME.OVR 0x3E4F5–0x3FD38: combat (26 routines: SAME 8, CHANGED 13, NEW 5)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0135:0000 | 0x3E4F5 | 41 | tpov_0121:000f | CHANGED-logic med | see `combat-menu.md` The downed picture | W | CombatView.HitMarkerSize / CombatScreen.DrawMap (display, moved tables only) — downed picture / hit marker si… | tpov_018b:0000 | CHANGED-logic med | variant | 41 → 41 instructions (+8 / −8) | W | cited in C# / tests |
| tpov_0135:006a | 0x3E55F | 51 | tpov_0121:0077 | SAME | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | PoR port (same code) | tpov_018b:0068 | SAME | reuse | data / strings moved (7) | W | cited in C# / tests |
| tpov_0135:00e5 | 0x3E5DA | 4 | — | NEW |  |  |  | tpov_018b:00ea | CHANGED-minor `low` | SotSB variant |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |
| tpov_0135:010a | 0x3E5FF | 167 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0135:02ac | 0x3E7A1 | 173 | tpov_0121:016e | CHANGED-logic | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.… | W | CombatArt (display, Curse record offsets and text moved) — combat icon art for a creature | tpov_018b:00f1 | CHANGED-logic | variant | 192 → 173 instructions (+3 / −22), 1 new branch, calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0135:0429 | 0x3E91E | 87 | tpov_0121:031c | CHANGED-layout | see `combat-menu.md` The combat screen (Client) | W | oracle | tpov_018b:029d | CHANGED-layout | reuse + PoD layout | same code, 3 record field offsets, 2 text | W | cited in C# / tests |
| tpov_0135:04f4 | 0x3E9E9 | 120 | tpov_0121:03e7 | CHANGED-minor | see `combat-menu.md` Menu | W | FightMoves.MoveOneCotab; oracle + test | tpov_018b:0368 | CHANGED-constants | small variant | 122 → 120 instructions (+0 / −2), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0135:060f | 0x3EB04 | 42 | tpov_0121:0505 | SAME | see `combat-menu.md` Aim | W | FightSpells.SlotAt, FightSpells.CotabCone, FightSpells.CotabDispelClouds; oracle | tpov_018b:0483 | CHANGED-minor | reuse | data / strings moved (2) | W | cited in C# / tests |
| tpov_0135:067c | 0x3EB71 | 158 | tpov_0121:0572 | CHANGED-logic med | see `spells-effects.md` Spells | W | FightSpells.CotabDimensionDoor; oracle | tpov_018b:04f2 | CHANGED-logic med | variant | 200 → 158 instructions (+6 / −48), 2 new branches, calls +2 (2 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0135:07d4 | 0x3ECC9 | 18 | tpov_0121:0730 | SAME | see `combat-menu.md` The combat screen (Client) | W | FightMoves; oracle | tpov_018b:06ac | SAME | reuse |  | W | cited in C# / tests |
| tpov_0135:0805 | 0x3ECFA | 79 | tpov_0121:0761 | CHANGED-constants | see `combat-menu.md` The combat screen (Client) | W | CombatChooser.CotabStepFaced, CombatChooser, Fight.MakeAttackCotab; oracle | tpov_018b:06dd | CHANGED-constants | small variant | same code, 1 constant | W | cited in C# / tests |
| tpov_0135:08bf | 0x3EDB4 | 149 | tpov_0121:081b | CHANGED-logic | see `combat-menu.md` View scrolling | W | CombatView.Rebuild (same scroll logic; only the tile draw's first arg 0 vs PoR 1, display) — scroll the 7x7 c… | tpov_018b:0797 | CHANGED-logic | variant | 167 → 149 instructions (+2 / −20), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0135:0a4d | 0x3EF42 | 142 | tpov_0121:09dd | CHANGED-constants | see `combat-menu.md` Menu | W | CombatChooser, FightMoves, FightSpells.CotabFireball | tpov_018b:0959 | CHANGED-minor | small variant | same code, 2 array base not in the data maps, 4 record field offsets, 1 text | W | cited in C# / tests |
| tpov_0135:0baf | 0x3F0A4 | 99 | tpov_0121:0b3f | CHANGED-layout | see `combat-format.md` Attacks | W | CombatChooser.CotabStepFaced, CombatChooser, Fight.MakeAttackCotab; oracle + test | tpov_018b:0ab9 | CHANGED-logic | reuse + PoD layout | same code, 5 record field offsets, 3 text | W | cited in C# / tests |
| tpov_0135:0ca2 | 0x3F197 | 17 | tpov_0121:0c32 | SAME | see `combat-menu.md` Callers | W | EffectHandlers; oracle | tpov_018b:0bb0 | SAME | reuse | data / strings moved (1) | W | cited in C# / tests |
| tpov_0135:0cca | 0x3F1BF | 17 | tpov_0121:0c5a | SAME | see `combat-menu.md` Callers | W | PoR port (same code) | tpov_018b:0bd8 | SAME | reuse | data / strings moved (1) | W | cited in C# / tests |
| tpov_0135:0cf2 | 0x3F1E7 | 17 | tpov_0121:0c82 | SAME | see `spells-effects.md` Triggers | W | PoR port (same code) | tpov_018b:0c00 | SAME | reuse | data / strings moved (1) | W | cited in C# / tests |
| tpov_0135:0d1a | 0x3F20F | 32 | tpov_0121:0caa | SAME | see `combat-menu.md` Menu | W | EffectHandlers.CotabGrab; oracle + test | tpov_018b:0c28 | CHANGED-minor | reuse | data / strings moved (3) | W | cited in C# / tests |
| tpov_0135:0d94 | 0x3F289 | 143 | tpov_0121:0d04 | CHANGED-logic | see `combat-menu.md` Move | W | CombatMap.ProbeCotab, CombatMap.PlaceCotab, FightMenu.MoveCotab; oracle + test | tpov_018b:0c80 | CHANGED-logic | variant | 146 → 143 instructions (+10 / −13), 1 new branch, calls +1 | W | cited in C# / tests |
| tpov_0135:0f14 | 0x3F409 | 313 | tpov_0121:0e6f | CHANGED-logic | see `combat-format.md` Attacks | W | CombatChooser, CombatChooser.MessageUnit, CombatView.HitMarkerAlt; oracle + test | tpov_018b:0deb | CHANGED-logic | variant | 295 → 313 instructions (+33 / −15), 3 new branches, calls +4 (1 to Curse-only routines) −2 | W | cited in C# / tests |
| tpov_0135:122b | 0x3F720 | 192 | tpov_0121:115a | CHANGED-logic | see `combat-menu.md` Move | W | CombatMap.PlaceCotab, FightMenu, FightSpells.CotabDimensionDoor; oracle | tpov_018b:10fa | CHANGED-logic | variant | 197 → 192 instructions (+0 / −5), calls +1 (1 to Curse-only routines) −1 | W | cited in C# / tests |
| tpov_0135:141f | 0x3F914 | 40 | tpov_0121:1356 | CHANGED-layout | see `combat-format.md` The fight | W | CombatChooser; oracle | tpov_018b:1307 | CHANGED-minor | reuse + PoD layout | same code, 1 text | W | cited in C# / tests |
| tpov_0135:14a9 | 0x3F99E | 133 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0135:1602 | 0x3FAF7 | 206 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0135:17f9 | 0x3FCEE | 34 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_0135:183f | 0x3FD34 | 4 | tpov_0121:13c0 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_018b:1373 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_013e, segment 5b27, GAME.OVR 0x3FD67–0x4036E: sound & graphics (5 routines: SAME 1, CHANGED 4, NEW 0)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_013e:0022 | 0x3FD89 | 85 | tpov_012a:002c | CHANGED-logic | tile set loader (DAX read, copy into DS:5E52) | — |  | tpov_0195:0022 | CHANGED-logic | not ported (N) | 75 → 85 instructions (+10 / −0), calls +2 (2 to Curse-only routines) −1 | N | tile set loader, Curse partner N (the import decodes the tiles) |
| tpov_013e:0101 | 0x3FE68 | 40 | tpov_012a:0156 | CHANGED-constants | see `combat-menu.md` The combat screen (Client) | W | EclVm; oracle | tpov_0195:014e | CHANGED-constants | small variant | same code, 4 array base not in the data maps, 2 constants | W | PodCombatIcons.Free; oracle (pod_flight_picture_oracle.py frees) |
| tpov_013e:0182 | 0x3FEE9 | 357 | tpov_012a:01d0 | CHANGED-logic med | see `start-menu.md` 3. Create | W | CombatArt.CotabColours, CombatView.ResetPartySlotIcons, CombatScreen; test | tpov_0195:01cf | CHANGED-logic | variant | 353 → 357 instructions (+53 / −49), 3 new branches, calls +7 (1 to Curse-only routines) −7 | W | cited in C# / tests |
| tpov_013e:04b3 | 0x4021A | 139 | tpov_012a:0504 | CHANGED-logic med | see `combat-menu.md` The combat screen (Client) | W | CombatArt.Draw with CombatScreen.Mirrored (facing ≥ 4 mirrored); Curse drops PoR's DS:4A1E video-mode branch… | tpov_0195:04d5 | CHANGED-logic `low` | variant | 113 → 139 instructions (+52 / −26), 1 new branch, calls +1 −2 | W | cited in C# / tests |
| tpov_013e:0603 | 0x4036A | 4 | tpov_012a:061c | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_0195:05eb | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |

#### Unit tpov_017e, segment 5b88, GAME.OVR 0x403D7–0x4076F: sound & graphics (5 routines: SAME 1, CHANGED 2, NEW 2)

| PoD | GAME.OVR | Insns | Curse | Grade | Role (Curse ledger) | Curse St | Curse port (evidence) | SotSB | SotSB grade | Verdict | Note (diff against Curse) | PoD St | PoD evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_017e:004b | 0x40422 | 113 | tpov_019c:0045 | CHANGED-logic med | 8X8D tile-block loader into symbol blocks 0–4 (start-up, wall sets); fatal when missing | W | importer carries 8X8D blocks 202/203; Client Chrome.CurseFrame / CotabFrame.Symbol and wall pieces (cotab-fra… | tpov_020c:004d | CHANGED-logic med | variant | 112 → 113 instructions (+22 / −21), 2 new branches, calls +4 (1 to Curse-only routines) −5 | W | cited in C# / tests |
| tpov_017e:0157 | 0x4052E | 91 | tpov_019c:0171 | CHANGED-logic med | wall / tile piece draw | W | FramePiece, WindowFrameDocument | tpov_020c:01c4 | CHANGED-logic med | variant | 127 → 91 instructions (+12 / −48), 3 new branches, calls −5 | W | cited in C# / tests |
| tpov_017e:0246 | 0x4061D | 64 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_017e:02e6 | 0x406BD | 78 | — | NEW |  |  |  | — |  | new port |  | W | cited in C# / tests |
| tpov_017e:0394 | 0x4076B | 4 | tpov_019c:02c1 | SAME `low` | empty routine (unit init or empty handler) | W | PoR port (same code) | tpov_020c:0314 | CHANGED-minor `low` | reuse |  | N | empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port |
<!-- /gen:units -->
