# Curse of the Azure Bonds routine ledger (DOS v1.3, against Pool of Radiance v1.3)

Every routine of Curse's v1.3 program (`START.EXE` and `GAME.OVR`) paired with its counterpart in PoR's v1.3 program, so that the PoR routine ledger (`routine-ledger.md`, 955 routines, each with the C# that ports it) sizes the Curse port: which PoR port carries over as is, which needs a Curse variant, and what is new. Built in session 83 (2026-11-29) from the `cotab13` and `por13` Ghidra projects; no game code was run. The program is the WizardWorks v1.3 described in `~/snap/ghidra/common/cotab13/README.md`.

Addresses: Curse routines as `tpov_NNNN:off` (overlay unit and offset, as in the other `cotab-*.md` specs; the unit headings give each unit's Ghidra segment and GAME.OVR range, `bin/cotabaddr` converts) with the GAME.OVR file offset beside it, or `root:off` for START (offset in the EXEPACK-expanded image). PoR counterparts as in `routine-ledger.md`: GAME.OVR file offsets, or `START 0x…`.

## Grades

| Grade | Meaning |
|---|---|
| **SAME** | Same instruction sequence. Far / near call targets go to paired routines, and segment fixups are masked. Data-segment addresses and string pointers may differ when they follow the data map (below). Sub-kinds: *exact* (every constant equal) and *moved* (only data or string pointers moved). |
| **CHANGED** | Same routine, edited. *layout*: same code, but record field offsets (`es:[di+n]`, small `[bx+n]`), local frame offsets or text differ, typically the Curse character record (`cotab-character-format.md`: e.g. PoR +0x108 is Curse +0x18D, PoR +0xC8 is Curse +0x14D). *constants*: same code, some immediates differ. *calls*: same code, a call goes elsewhere. *minor*: at most 4 instructions in or out and no new conditional branch. Very often this is one extra byte parameter (`mov al,0 / push ax`) before a text or menu call, which reads as Curse's print and menu routines taking one more argument (settled s151: a pattern of the pairs read; each routine's own port is in the status column). *logic*: new branches or larger edits. The note gives the instruction counts, the instructions in / out, the new branches and the call changes. |
| **NEW** | No PoR counterpart. |
| **GONE** | A PoR routine with no Curse counterpart (its own table below). |

Confidence per pair: **high** for a unique whole-body match (exact body or equal skeleton with at least 12 instructions), retrore's same_body, or body similarity ≥ 0.9 (12+ instructions). **medium** for similarity ≥ 0.65, or decompiled text ≥ 0.85 alike once names and numbers are stripped, and for the hand-set pair. **low** (`low` in the tables) for the rest. Low pairs are settled (s151): the pairing only supplies the diff column, and every routine's behaviour is read through its own row (the status column's evidence); the G9 gate (`cotab-g9-gate.md`) found none that changes play. A pair is also low when its Curse unit is not where the rest of its PoR unit went, unless a PoR neighbour moved the same way (PoR START segment 00BA's stat helpers moving to `tpov_00ed` is the common case), or the pair is a whole-body match. In the tables a high pair has no mark, medium is `med`.

## Method

`tools/scripts/ledger/cotab_match.py` (capstone, 16-bit) works on the two retrore exports (`image.bin` + `map.json`: EXEPACK expanded, overlay units at their own segments, stubs resolved):

1. **Inventory.** Ghidra's functions from the `retrore batch` decomp dumps, minus overlay stub thunks and functions in the data segment. Added on top: PoR ledger rows Ghidra had not split out (the sound timer chain START 0x9ECA… and one camp routine), uncovered `55 89 E5` / `55 8B EC` prologues in either program, and call targets that were no entry yet (repeated until none is left). Also added: Curse addresses where an unpaired PoR routine's first 12 bytes occur once, and one Curse entry listed by hand (`CURSE_ENTRIES`). That entry is the sound timer interrupt `root:7cbd`: the timer install `root:7c4f` (PoR START 0x9E5C) sets its vector to 0699:132D, as PoR's sets 08AE:13EA = START 0x9ECA, and its first 32 bytes match PoR's up to data offsets. Each routine is decoded by recursive descent within its unit, stopping at another routine's entry. TP keeps string constants beside the code, so a linear sweep would decode them as code.
2. **Normalisation.** Per instruction: mnemonic and operand shape, with every number split out by kind: absolute DS address, DS array base `[reg+≥0x100]`, record field (segment override or small displacement), local `[bp±n]`, immediate, and segment fixup (ignored). Branches become relative instruction indices, calls become "call", and an immediate loaded before `push cs` / `push ds` becomes a string pointer, compared by the Pascal string it points to.
3. **Pairing**, strongest first. Unique exact bodies (3+ instructions), then retrore compare's same_body / changed_candidate matches (changed ones only when the body similarity is ≥ 0.5), then unique equal skeletons (12+ instructions). After that, at thresholds 0.8 / 0.65 / 0.5, repeated until nothing new pairs:
   - call-graph propagation: the ordered callee lists of each pair are aligned, and aligned unpaired callees are paired when similar. A unique unpaired caller on both sides is paired the same way.
   - unit order: between two paired routines of one PoR unit and one Curse unit, the routines in the gap are aligned in order (dynamic programming over the similarity), since Turbo Pascal keeps a unit's routine order.

   Then global n-gram candidates (mutual best ≥ 0.6, then ≥ 0.5), the byte search, a last propagation pass at 0.4 (always low), and an all-against-all pass over the leftovers (mutual best ≥ 0.75, 20+ instructions). Body similarity is difflib's ratio over the mnemonic sequences, with 20 % weight on shared string constants. The decompiled text, with names and numbers stripped, only serves as a confidence cross-check (above). One pair is set by hand (`OVERRIDES`: PoR's character load 0x1EAD2 is Curse's LoadChar `tpov_00a1:22a0`, which grew from 347 to 1438 instructions with the PoR / Hillsfar import).
4. **Data map.** Absolute DS operands of equal-skeleton pairs vote a PoR → Curse offset map. An unvoted offset counts as moved when its shift equals a voted neighbour's (within 0x200). Unexplained offsets make a pair CHANGED.
5. **Join** (`tools/scripts/ledger/cotab_ledger.py`). Each pair takes its PoR ledger row: role, status, kind and C# port. The area comes from the PoR ledger unit heading. A NEW routine takes the majority area of its Curse unit's pairs (START: of its segment), or `unplaced` when the unit has none. Verdicts: SAME → *reuse*; CHANGED-layout → *reuse + Curse layout*; CHANGED constants / calls / minor → *small variant*; CHANGED-logic → *variant*; NEW → *new port*. A PoR partner with status N or L gives *not ported (N)* / *library*. Two kinds of NEW routine are set apart. *Unit heads* are offset 0 of an overlay unit, either empty or far calls to other units' offset 0. 35 of Curse's 36 units start with one, while PoR's units start with ordinary routines. The ECL COMBAT handler and the main program call them, which reads like an overlay preload chain (a far call into an empty routine makes the overlay manager load that unit; settled s151: the heads read so). *Inner entries* are Ghidra functions with no frame prologue that another routine jumps or falls into; read s151 (xrefs): most are called routines that lack a frame prologue, two are also jump targets (`root:9fed`, `root:a1e6`), each ported with its caller.

Not used: the decompiled text as a pairing signal (Ghidra's names for Curse's data are pool offsets, not strings: cotab13 README), and live queries (the dumps cover every function).

## How to rebuild

```
L=<scratch folder>   # with a venv that has capstone 5
$L/venv/bin/python -I tools/scripts/ledger/cotab_match.py \
    --por ~/snap/ghidra/common/por13/por13.export --cotab ~/snap/ghidra/common/cotab13/cotab13.export \
    --por-decomp $L/por_decomp.json --cotab-decomp $L/cotab_decomp.json \
    --compare $L/compare.json $L/compare2.json --ledger docs/re/routine-ledger.md --out $L/match.json
python3 -I tools/scripts/ledger/cotab_ledger.py --match $L/match.json --ledger docs/re/routine-ledger.md \
    --doc docs/re/cotab-routine-ledger.md
python3 -I tools/scripts/ledger/cotab_status.py   # the Curse St / Curse evidence columns and the status counts
```

The decomp dumps come from `retrore batch` with one `decomp` request per function of each project. The compare pages come from `retrore compare por13 cotab13`, paged past 1000 unpaired rows. Both stay in scratch. The match takes about 90 s. The second script rewrites only the `<!-- gen:… -->` blocks and keeps the prose. The PoR ledger's citation pass (`cite.py`) skips this file, like every `routine-ledger.md`, and since s83 every `cotab-*.md`, whose GAME.OVR offsets are Curse's. Notes on single Curse routines live in `CURSE_NOTES` in `cotab_ledger.py`, the hand-set pairs in `OVERRIDES` in `cotab_match.py`.

## Totals by program area

<!-- gen:totals -->
| Area | Curse routines | SAME | CHANGED-layout | CHANGED-minor | CHANGED-logic | NEW | GONE |
|---|---|---|---|---|---|---|---|
| ECL VM | 92 | 32 | 10 | 19 | 28 | 3 | 0 |
| combat | 139 | 27 | 16 | 27 | 61 | 8 | 3 |
| spells & effects | 274 | 64 | 60 | 28 | 58 | 64 | 15 |
| camp | 53 | 6 | 9 | 11 | 12 | 15 | 0 |
| shops, temple, training | 31 | 4 | 5 | 2 | 11 | 9 | 0 |
| party menu & creation | 18 | 2 | 2 | 0 | 13 | 1 | 2 |
| items & treasure | 53 | 9 | 13 | 7 | 14 | 10 | 0 |
| explore & overland | 19 | 6 | 2 | 4 | 6 | 1 | 5 |
| menus & UI | 51 | 24 | 0 | 10 | 8 | 9 | 4 |
| files & saves | 45 | 13 | 1 | 3 | 15 | 13 | 5 |
| drawing | 65 | 25 | 0 | 10 | 13 | 17 | 4 |
| sound | 13 | 6 | 2 | 3 | 2 | 0 | 3 |
| core helpers | 55 | 7 | 17 | 13 | 15 | 3 | 0 |
| start-up & core | 12 | 3 | 0 | 1 | 6 | 2 | 2 |
| end game | 11 | 1 | 0 | 1 | 0 | 9 | 2 |
| library | 174 | 129 | 5 | 7 | 2 | 31 | 2 |
| overlay unit heads | 32 | 0 | 0 | 0 | 0 | 32 | 0 |
| unplaced | 9 | 0 | 0 | 0 | 4 | 5 | 4 |
| **total** | **1146** | **358** | **142** | **146** | **268** | **232** | **51** |
<!-- /gen:totals -->

## Port size

<!-- gen:port -->
| Verdict | Curse routines | of them game routines | Meaning |
|---|---|---|---|
| reuse | 210 | 210 | SAME pair: the PoR port carries over unchanged (data moved only) |
| reuse + Curse layout | 136 | 136 | same code; only record field / local offsets or text differ: the PoR port with the Curse record layout and text |
| small variant | 136 | 136 | same routine with a small edit: constants, a changed call, or at most 4 instructions in / out and no new branch (often one extra parameter pushed) |
| variant | 257 | 257 | same routine, edited (new branches or more than 4 instructions in / out): a Curse variant of the PoR port |
| new port | 163 | 163 | no PoR counterpart: a new port |
| not ported (N) | 32 | 32 | PoR counterpart is N (platform work the module format replaces) |
| library | 170 | 0 | Turbo Pascal run-time, overlay manager, Crt / DOS units |
| none (unit head) | 32 | 0 | the routine at offset 0 of an overlay unit: empty, or far calls to other units' offset 0 (an overlay preload chain, no game logic) |
| inner entry | 10 | 0 | a Ghidra function that another routine jumps or falls into, with no frame prologue: most likely a jump target split off, ported with its owner |
| **total** | **1146** | **934** |  |
<!-- /gen:port -->

**Estimate in PoR-ledger terms.** 735 of the PoR ledger's 776 W routines have a Curse partner:

- **346 carry over:** 210 as is, and 136 with the Curse record layout and text only.
- **389 need a Curse variant:** 136 small, 253 real.
- **41 have no Curse partner** (GONE table). Where Curse replaced one, the replacement is counted under new ports: the glyph, picture-block and masked-piece draws, the end game and the land's recovery.
- **163 are new ports.**

Nothing to port: 32 partners of PoR N rows (the module format replaces them), 170 library routines (about 30 of them Curse-only: more DOS-unit file routines), 32 unit heads and 10 inner entries.

The new work is about a sixth of Curse's 934 game routines, and most of it sits in a few clusters (below). Most of the "variant" work is the Curse character record and data layout plus a known calling change. Only the CHANGED-logic rows with new branches need reading branch by branch. 55 of the 253 variants and 39 of the 210 SAME pairs are low confidence. The low SAME pairs are mostly 4-instruction empty routines paired by unit order, where any empty routine fits.

## Curse status

Added s149 (PLAN step 1 G6). The two last columns of every unit table say how far the engine follows each Curse
routine, as PoR's `routine-ledger.md` does: **W** ported whole (the Curse engine runs code that follows it), **P**
partly (the Curse path runs something, but a Curse difference is not followed), **U** not ported, **N** not ported
by design (platform work the module format replaces, or a developer page unreachable in play), `—` for library
routines, unit heads, inner entries and partners of PoR's N rows. Curse is **Playable** when no game routine is P or
U.

`tools/scripts/ledger/cotab_status.py` fills them. Its automatic pass looks for each routine's address (entry or
inside) in the C# (`src/`), the tests, the Curse oracles (`tools/scripts/cotab_*.py`) and the Curse specs: W when
code, a test or an oracle names the entry (the evidence gives the C# member), W through PoR's port for the
*reuse* rows whose PoR row is W, P when only an address inside the routine or only a spec names it, U otherwise.
Every row the automatic pass left P or U was then checked by hand against the Curse and PoR code (s149) and the
result kept in `tools/scripts/ledger/cotab_status_hand.py`, which overrides it. A W found by citation is read and
ported per the comments, not verified branch by branch: the oracles, the golden ECL traces and the DOSBox-X checks
are the branch-by-branch evidence.

Five *new port* rows turned out not to be routines but strings the splitter took for code (`tpov_009d:0353`,
`:0b3e`, `:0f7c`, `tpov_00af:29fb`, `:2c10`): their status is `—`, so the table below counts 158 new ports where
the port-size table counts 163. Lane notes also corrected seven role labels in the evidence column (the spell rows
`tpov_00c2:2306`, `:43f0`, `:4431`, `:44da`, `:569e`, `:56cc`; `tpov_0109:002e` is the overland marker, not PoR's
interface redraw); the generator's pairing keeps the old labels until it is rebuilt.

**The open rows (s149) were all closed in s150**, so no game routine is P or U: the sound install (`root:6a64`,
`:7c4f`: the Client now runs the player's start-up, so Curse's PC sound plays; it was silent before), the picture
decode and mirror (`root:2505`, `:2df4`: only the EGA mask's memory layout differs, pixels equal; no code change),
TREASURE's type roll (`tpov_003c:1b9d`), ENCMENU's three branches (`:20bd`), the rest tick (`tpov_00b6:0b4d`), Share's
one-coin test (`tpov_00ba:0659`), the plus roll and item maker (`:0fcf`, `:1007`) and morale's effect list
(`tpov_00e3:160d`). Each row's evidence is in `cotab_status_hand.py`.

The CGA- and Tandy-only picture and glyph paths are W, as PoR's CGA-only routines (START 0x5B49: the engine draws
EGA). N (s149, as PoR's N rows: platform work or unreachable): Turbo Pascal unit init chains, empty unit inits, the developer's debug mode (Ctrl-D only with the developer word), the DOS save-path and
disk-swap check, the first-run set-up prompt, and the sound unit's exit countdown (copy protection only).

<!-- gen:status -->
| Verdict | W | P | U | N | rows |
|---|---|---|---|---|---|
| reuse | 210 | 0 | 0 | 0 | 210 |
| reuse + Curse layout | 136 | 0 | 0 | 0 | 136 |
| small variant | 136 | 0 | 0 | 0 | 136 |
| variant | 256 | 0 | 0 | 1 | 257 |
| new port | 150 | 0 | 0 | 8 | 158 |
| **total** | **888** | **0** | **0** | **9** | **897** |

W by evidence: **362 run** (an oracle, a test, the golden ECL traces or a DOSBox-X check name it), **271 read** (the C# follows it per its comments, not checked branch by branch), **255 reuse** (PoR's port of the same code).
<!-- /gen:status -->

## Confidence

<!-- gen:confidence -->
Inventory: PoR 965 routines (943 Ghidra functions, 6 ledger rows Ghidra had not split out, 6 found by the prologue sweep, 10 call targets); Curse 1146 (1116 Ghidra functions, 10 by the prologue sweep, 1 listed by hand, 18 call targets, 1 by the byte search). Ghidra functions outside code (in the data segment) are left out. Data map: 230 PoR → Curse DS offsets voted from equal-skeleton pairs.

| Grade | high | medium | low |
|---|---|---|---|
| SAME | 285 | 21 | 52 |
| CHANGED | 377 | 119 | 60 |

| Paired by | Pairs |
|---|---|
| same skeleton | 278 |
| unit order | 233 |
| callee of matched pair | 142 |
| exact body | 139 |
| caller of matched pair | 63 |
| retrore changed_candidate | 28 |
| retrore same_body | 18 |
| global similarity | 10 |
| leftover similarity | 2 |
| override | 1 |
<!-- /gen:confidence -->

## PoR ledger coverage

<!-- gen:coverage -->
Of the PoR ledger's 812 per-routine rows (812 W / N rows; the 143 library routines are one line per segment there), **767 found a Curse partner** and 45 did not. Of the other 153 PoR routines (library and a few Ghidra functions the ledger does not list), 147 found one.

| PoR status | Rows | Curse SAME | Curse CHANGED | GONE |
|---|---|---|---|---|
| W | 776 | 210 | 525 | 41 |
| N | 36 | 19 | 13 | 4 |
| L and other routines not listed one by one | 153 |  |  | 6 |
<!-- /gen:coverage -->

## Biggest new areas

Read from the calls and data of each NEW routine, not from a whole reading: these are descriptions from the calls and data; every routine named here has a port since (status column). Messages are described, not quoted.

1. **Spells and effects (64 new).**
   - `tpov_00c2` (GAME.OVR 0x2DFB5; it holds PoR's spell unit 0x27018…, 33 new): a run of short routines, each ending in one status message. The messages cover hold, poison cure, raising, slaying, entangling, outlining, invisibility, charm, confusion, teleport, fear, a hot / cold flame choice, slow, protection and healing. These read as Curse's added spell routines. Next to them are monster specials: acid and fire breath, thrown lightning and a paralysing gaze.
   - `tpov_0064` (GAME.OVR 0xFEE7, PoR's effect handler unit 0xEC5B…, 27 new): further effect handlers. Their messages cover fighting snakes, suffocation, fleeing or confusion, lost intelligence with a lost spell, berserk rage, a clearing cloud, paralysis, zapping and dispel evil. Their handler numbers need Curse's handler table, which PoR builds at 0x11DFD and which has not been read here.
   - `tpov_00e3:18d9` (585 instructions) and three helpers, called by the routines for spells 13, 14 and 59: the ability recalculation, `cotab-spells.md` §12.
2. **Drawing and text (about 25).**
   - START segment 0226 (`root:43df`…`root:4c43`, 15 routines under the wall / tile piece draw, the 3D backdrop and the end-game animation): Curse's piece and picture drawing primitives. They replace PoR's masked piece draw START 0x4F14 and picture block draw START 0x53B1, both GONE.
   - `root:4ebf`, `:59c2`, `:5a61`, `:5ac1` (under the list window and the string draw) take the place of PoR's glyph draw START 0x726F (GONE).
   - `tpov_0110:080c` / `:087a` belong to the picture loader.
3. **Character files (13).**
   - `tpov_00a1` (GAME.OVR 0x1B731): the character-list scan for Add, the file-kind lists (Curse, PoR and Hillsfar character files), the save-disk prompt, and the two importers. The PoR record conversion `:14b3` and the Hillsfar merge `:1f35` are already ported (s74 / s80, `cotab-por-import.md`), the only NEW routines that are.
   - `root:5eb7`: a missing-file check with an installation hint.
4. **Camp (11).** In `tpov_009d`, FIX `:2338` and its helpers (`:1f02`, `:1f22`, `:1fdd`, `:208f`, `:20ed`, `:2280`) are read in `cotab-fix.md` and built as the phase 6 camp FIX option. The rest are new Memorize / Scribe confirmations and scroll-copy checks (`:0955`, `:0b3e`), plus `:0f7c`, which lists Curse's spell names.
5. **Classes (8).** `tpov_00fe`: the class-derived recalculation `:03c6` is read (s74) and ported for the character manager. The class change (dual class: `:0eed` with `:0d3e`, `:12aa`…`:13d1`) is new. PoR's level stats unit 0x2AA87… lives on in the same unit, paired low: `:000f` spell slots, `:0686` Wisdom bonus, `:07fb` saves, `:0aea` thief skills.
6. **End game (9).** `tpov_00ac` (GAME.OVR 0x2593F): Curse's ending, run by the ECL PROGRAM handler. `:111c` carries the ending's messages, and `:0000`…`:09f4` are its animation helpers. It replaces PoR's end game 0x20941 and the land's recovery 0x20D50 (both GONE).
7. **Items and View (9).** `tpov_00af`: an item-record debug display (`:10a6`), a Ready helper (`:1b04`), the coin pick for a trade (`:2c10` / `:2c3e`), `:29fb` beside the shop Id box, heal and cure abilities on the View menu (`:36d7`, `:37ec`), and two View helpers.
8. **Combat (8).** In `tpov_008d`, monster specials (`:4032` engulfing, `:42f2` with `:4159` / `:41c1` a disintegration ray) and the attack helper `:29bc`. In `tpov_005d`, the combat-map routine `:0e4a`.
9. **ECL (3 + 2).** Three handlers that only the dispatcher calls (`tpov_003c:3271`, `:32a5`, `:32f9`): Curse's added opcodes, which no spec covers yet. `tpov_0130:023e` (772 instructions, under the ECL run loop) holds the opcode names. This looks like the ECL trace of Curse's debug mode, the source of the opcode names `ecl-format.md` cross-references. `tpov_003f:0118`, under the ECL PROTECT handler, is the copy protection; PoR's code wheel 0xAA9 is GONE.

## Sanity checks

- **PoR ledger rows paired:** 767 of the 812 W / N rows (735 of the 776 W), and 147 of the 153 library and unlisted routines (table above).
- **20 random SAME pairs** (seed 83, library left out) checked by eye in side-by-side disassembly. All 20 are the same routine. Their differences are DS offsets that follow the data map, and calls into the System unit, which moved from PoR segment 0AF8 to Curse 08F7 and pair one to one. The sample: `tpov_00b6:049f`↔0x24246, `tpov_0121:0c5a`↔0x31349, `tpov_0121:13c0`↔0x31A35, `tpov_009d:0e89`↔0x18668, `root:5bd0`↔START 0x8020, `root:696e`↔START 0x8AB2, `tpov_0064:127b`↔0xFFBE, `root:2dc3`↔START 0x5BD6, `root:4409`↔START 0x708A, `tpov_00e3:13cc`↔0x2BD18, `tpov_003c:2d0f`↔0x3831 (PRINTRET), `tpov_003c:0e9d`↔0x1C02 (SAVETABLE), `tpov_003c:0b0c`↔0x1833 (CMPAND), `tpov_005d:1202`↔0xD9D4, `root:59bd`↔START 0x8012, `tpov_011c:0ba8`↔0x3072B, `root:4ce0`↔START 0x7090, `tpov_0064:2246`↔0x116C8, `tpov_003c:011d`↔0xE6C (COMPARE), `tpov_0064:0418`↔0xF2A2. Five of them are 4-instruction empty routines paired by unit order (low): harmless, since any empty routine fits.
- **20 random CHANGED pairs**, same check. 17 are the same routine by role, messages and structure:
  - effect handlers 21, 43, 67, 94 and 119 differ only in Curse record offsets and constants;
  - INPUTSTR and VMENU gain the extra parameter push;
  - temple raise dead, the rest's Scribe step and the experience share have moved fields plus a few new branches;
  - the picture frame draw gains a branch on a picture header word;
  - game load, the camp menu, the combat move menu, the timer install and the item copy are also in this group.

  3 are doubtful, and all three are graded low: `tpov_00c2:4431`↔0x10341 (effect handler 69; Curse's routine rolls different dice and prints), `tpov_00ed:286f`↔START 0x3262 (38 against 149 instructions, a different body) and `tpov_005d:09ac`↔0xD168. Errors gather in the low grade, as intended.
- **Known pairs from s74:**
  - `tpov_00ed:0c20` pairs with START 0x1758, the stat recalculation (high; CHANGED-logic, 375 → 391 instructions, 3 new branches, 2 calls to Curse-only routines). This matches `cotab-por-import.md` ("same rules as PoR's START 0x1758").
  - `tpov_00a1:14b3` (PoR record conversion) and `tpov_00a1:1f35` (Hillsfar merge) are NEW, as they must be.
  - `tpov_00fe:03c6` is NEW. PoR rebuilds no class-derived bytes on a load, and its parts' PoR roots are the level stats routines (item 5 above).
  - `root:61ea` (file-name clean-up) pairs with START 0x8445 (PoR's DOS name stem, N).
  - LoadChar `tpov_00a1:22a0` is set by hand to PoR's character load 0x1EAD2. The matcher left it unpaired at a 0.24 size ratio.

Settled (s151): the unit heads' purpose (overlay preload chains), the low pairs (see Confidence), the NEW cluster readings (all ported), the 5 NEW routines with no area (`unplaced`).

Settled s151 (sound lane): the three GONE sound helpers (sound time START 0x8AE0, delay 0x8B4C, auto-stop 0x8C85) have no Curse counterpart: Curse plays its tunes without PoR's auto-stop wait, and the Client's Curse path waits for none (`sound.md` §6.4). The timer interrupt chain itself now pairs (`root:7cbd`…).

## PoR routines with no Curse partner (GONE)

<!-- gen:gone -->
| PoR | Insns | Area | Role (PoR ledger) | St | Port (C#) |
|---|---|---|---|---|---|
| START 0x41F8 | 61 | menus & UI | window (frame and cleared inside) | W | PorAmigaFrame, KeyRequest.WindowLine, ListRequest.SpellPageLayout |
| START 0x4F14 | 429 | drawing | masked piece draw (tiles, wall pieces; read s60) | W | IndexedFrame.DrawTile |
| START 0x53B1 | 689 | drawing | picture block draw (FINAL, frames) | W | CombatChooser.DrawFlying, CombatScreen.DrawMap, EndGameLine.EndGamePicture |
| START 0x726F | 403 | menus & UI | glyph draw | W | PorAmigaRunes, TextWindow, TextWindow.ScreenRight |
| START 0x8AE0 | 48 | sound | sound time (BIOS minutes × 6000 + hundredths, low 16 bits) | W | — |
| START 0x8B4C | 46 | sound | sound delay on the sound time | W | — |
| START 0x8C85 | 18 | sound | sound auto-stop set | W | — |
| START 0xB429 | 5 | library | Turbo Pascal run-time / library | L | — |
| START 0xB984 | 29 | library | Turbo Pascal run-time / library | L | — |
| 0xAA9 | 263 | start-up & core | code wheel (copy protection) | N | Program |
| 0xD05 | 4 | start-up & core | empty routine (unit init or empty handler) | W | — |
| 0xCE75 | 338 | combat | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | W | ArenaBuilder.TerrainClass |
| 0xEE8E | 119 | spells & effects | effect handler 7 | W | EffectHandlers.CallMoreHandlers, EffectHandlers.TrainingManual |
| 0xF115 | 99 | spells & effects | effect handlers 12, 38 | W | EffectHandlers.CallMoreHandlers, EffectHandlers.StrengthEffect |
| 0xFFF4 | 72 | spells & effects | effect handler 57 | W | EffectHandlers.CallHandler |
| 0x10803 | 86 | spells & effects | effect handler 82 | W | EffectHandlers.CallHoldHandlers, EffectHandlers.ParalysingAura |
| 0x10C5D | 75 | spells & effects | see `spells-effects.md` Handlers 73–139 | W | EffectHandlers.LevelDrain, EffectHandlers.TopClass |
| 0x10D7D | 238 | spells & effects | see `spells-effects.md` Handlers 73–139 | W | PorTextCatalog, EffectHandlers.CallHoldHandlers, EffectHandlers.LevelDrain |
| 0x1151A | 27 | spells & effects | effect handler 103 | W | EffectHandlers.CallMoreHandlers, EffectEvent |
| 0x11993 | 29 | spells & effects | effect handler 122 | W | EffectHandlers.CallMoreHandlers |
| 0x11BB2 | 124 | spells & effects | effect handler 131 | W | EffectHandlers.CallMoreHandlers, EffectHandlers.Gauntlets |
| 0x11D00 | 41 | spells & effects | effect handler 132 | W | EffectHandlers.CallMoreHandlers |
| 0x11D8F | 26 | spells & effects | effect handler 135 | W | EffectHandlers.CallMoreHandlers |
| 0x14E38 | 41 | combat | see `combat-format.md` Attacks | W | NoFightEffects.IFightGeometry, IFightGeometry, FightRules.IsBackstab |
| 0x161CD | 61 | combat | effect handler 73 | W | EffectHandlers.Holds, EffectHandlers.CallHoldHandlers |
| 0x166CB | 112 | explore & overland | see `geo-format.md` Barriers (plane 3) | W | PorTextCatalog.Overlay, AreaMessage, AreaLoop.DoorMenu |
| 0x16EE3 | 144 | explore & overland | see `geo-format.md` Wilderness (overland) | W | AreaLoop.Step, Overland, Overland.Step |
| 0x17EC1 | 196 | unplaced | PoR code split mid-routine by Ghidra (decodes as garbage); not a routine: settled (s151) | — | — |
| 0x1B9B2 | 23 | party menu & creation | see `start-menu.md` Modify | W | — |
| 0x1CD66 | 88 | party menu & creation | see `start-menu.md` 3. Create | W | SheetRequest.IsPortraitMenu, PartyMenuFlow.Portrait |
| 0x1DFF6 | 147 | files & saves | see `start-menu.md` Add | W | PorRoster, PorRoster.Mark, PorRoster.Entries |
| 0x1E19E | 84 | files & saves | see `start-menu.md` 4. Add, Remove, Drop, View | W | PorRoster.WriteEntries |
| 0x1E294 | 51 | files & saves | save directory check: MkDir of the save path DS:537A, IOResult other than 0 / 5 → the save-disk prompt (drive DS:537B), again | N | — |
| 0x1F248 | 174 | files & saves | see `ecl-format.md` ADDNPC v1, v2 | W | PorProgram.NpcPortraitBases, EncounterHost.CreateNpc, IEncounterData |
| 0x202BB | 107 | files & saves | NEWECL helper: when ECL<disk>.dax is missing, the save-and-exit / insert-disk menu; S steps the party back one square, saves and quits | N | — |
| 0x20941 | 468 | end game | end game | W | PorTextCatalog, HallScreens.Learn, ClientPlayer.ProgramCamp |
| 0x20D50 | 227 | end game | the land recovers after Yarash: river tiles recoloured, animated pan (script switch, Load) | W | OverlandDocument.Recovery, PorGame.LoadRecovery, PorOverlandRecovery |
| 0x28533 | 13 | spells & effects | spell routine for spell 21 | W | FightSpells.Routine, FightSpells.Sleep, EffectTexts.BySpell |
| 0x28664 | 3 | unplaced | PoR code split mid-routine by Ghidra (decodes as garbage); not a routine: settled (s151) | — | — |
| 0x28670 | 111 | spells & effects | spell routine for spells 23, 49 | W | EffectTexts.BySpell |
| 0x2889C | 61 | unplaced | PoR code split mid-routine by Ghidra (decodes as garbage); not a routine: settled (s151) | — | — |
| 0x28A72 | 23 | unplaced | PoR code split mid-routine by Ghidra (decodes as garbage); not a routine: settled (s151) | — | — |
| 0x2A0AA | 4 | spells & effects | spell routine for spell 66; empty routine (unit init or empty handler) | W | FightSpells.MoreRoutine |
| 0x2C046 | 109 | spells & effects | see `combat-format.md` The fight | W | FightSpells.Enlarge, EffectHandlers.RaiseStrength, EffectHandlers.Gauntlets |
| 0x2DB87 | 72 | explore & overland | see `geo-format.md` Marker | W | AreaLoop.Redraw, AreaLoop.EnterCommandRoutine, AreaLoop.InterfaceMarker |
| 0x2DE38 | 211 | explore & overland | overland view draw | W | PorOverlandArt.DrawTiles, ClientPlayer.RecoveryView, DrawView |
| 0x2E0BB | 4 | explore & overland | empty routine (unit init or empty handler) | W | — |
| 0x2E5C7 | 92 | drawing | see `start-menu.md` Modify | W | — |
| 0x2EEEA | 5 | drawing | 3D view: flush the screen buffer | W | — |
| 0x32123 | 111 | menus & UI | debug display (DS:49F7: `START STING` + Ctrl-D only) | N | — |
| 0x32216 | 4 | menus & UI | empty routine (unit init or empty handler) | W | — |
<!-- /gen:gone -->

## Ledger by Curse unit

<!-- gen:units -->
#### START segment 0000 (root:0000…): start-up & core (1 routines: SAME 0, CHANGED 1, NEW 0)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:002f | — | 228 | START 0x0006 | main program: unit inits, configuration, introduction, code wheel, party menu, view colours, area loop, party-destroyed exit | CHANGED-logic `low` | W | Program, GameClock.BackdropRule | variant | 105 → 228 instructions (+151 / −28), 19 new branches, calls +33 (11 to Curse-only routines) −6 | W | Program.cs (CotabIntroScreen, PartyMenuFlow.CotabTitleMenu, demo, AreaLoop, reset; code wheel dropped) + CotabStartMenuProgramTests — main program: inits, intro, title menu, demo, code wheel, start menu, area loop |

#### START segment 011B (root:11b0…): library (1 routines: SAME 1, CHANGED 0, NEW 0)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:11b0 | — | 4 | START 0x3DA0 | Turbo Pascal run-time / library | SAME `low` | L | — | library |  | — |  |

#### START segment 012F (root:12f0…): library (1 routines: SAME 1, CHANGED 0, NEW 0)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:12f0 | — | 4 | START 0x3ED0 | Turbo Pascal run-time / library | SAME `low` | L | — | library |  | — |  |

#### START segment 0133 (root:1330…): menus & UI, core helpers (9 routines: SAME 1, CHANGED 3, NEW 5)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:1330 | — | 95 | — |  | NEW |  |  | new port |  | W | CampScreens, ClientPlayer, ClientPlayer.ClearBoxCotab; oracle + test |
| root:1403 | — | 45 | — |  | NEW |  |  | new port |  | W | CotabFrame, CotabIntroScreen.DrawCredits, CotabIntro.CreditDividers |
| root:1466 | — | 124 | START 0x32CA | 3D layout frame (inner boxes) | CHANGED-logic `low` | W | ClientPlayer.DrawInterface, ClientPlayer.WindowsDrawn, Draw | variant | 88 → 124 instructions (+79 / −43), 4 new branches, calls +7 (1 to Curse-only routines) −8 | W | CotabFrame, ExploreScreen, Chrome.CurseBox; oracle + test |
| root:1582 | — | 29 | — |  | NEW |  |  | new port |  | W | ExploreScreen.DrawBigPictureLayout, CotabPictures.Draw |
| root:15c2 | — | 116 | — |  | NEW |  |  | new port |  | W | SpellLists, SpellPageLayout.NoTitleRule |
| root:16c7 | — | 111 | START 0x3F10 | window frame draw | CHANGED-logic `low` | W | OutsideEffectMessages.Message, TradeContext.FrameTextBox, RestUi.CastMenu | variant | 145 → 111 instructions (+53 / −87), 2 new branches, calls +1 −3 | W | CombatScreen, CotabFrame.Symbol, CotabFrame |
| root:17bd | — | 29 | — |  | NEW |  |  | new port |  | W | SpellPageLayout.NoTitleRule |
| root:17fd | — | 188 | START 0x4047 | window inside blank | CHANGED-constants | W | PartyMenuFlow.Add, CharacterView.ProgramItems, CharacterView.DropOnPage | small variant | same code, 1 constant, 18 local variable offsets | W | CampContext.CotabCast, RestUi.SpellMessage, CampScreens; oracle + test |
| root:19ae | — | 4 | START 0x4277 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### START segment 01A0 (root:1a00…): start-up & core (2 routines: SAME 0, CHANGED 1, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:1a20 | — | 44 | — |  | NEW |  |  | new port |  | N | first-run set-up prompt that writes CURSE.CFG (video/sound choice by digit, under root:1c7c); the Client takes these from its options — read a digit key 1..n for a configuration question, echo it, return n |
| root:1c7c | — | 601 | START 0x4354 | start-up configuration: command line, video mode, sound device, installer flags (only the `F` line read) | CHANGED-logic `low` | W | Program, PcSoundDevice.PcSoundConfig, PcSoundConfig.FromLetter | variant | 280 → 601 instructions (+376 / −55), 17 new branches, calls +62 (9 to Curse-only routines) −6 | W | Program / PcSoundConfig as PoR's 0x4354: CURSE.CFG choices are Client options (EGA, sound device, intro); installer prompts are N — start-up config: command line, CURSE.CFG letters, video byte, sound mode |

#### START segment 0226 (root:2260…): drawing (33 routines: SAME 12, CHANGED 6, NEW 15)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:2260 | — | 47 | START 0x4640 | picture decode helper (read s60, `por-art-formats.md` "The program's picture routines") | SAME | W | CombatArt.Draw | reuse |  | W | PoR port (same code) |
| root:22db | — | 37 | START 0x46BB | picture decode helper, CGA mode only | SAME | W | OverlandRecovery.Recolour | reuse |  | W | CotabRecolour |
| root:232f | — | 19 | START 0x470F | BIOS video mode set | SAME | N | — | not ported (N) | data / strings moved (6) | — |  |
| root:235f | — | 8 | START 0x473F | BIOS video mode restore (also on a fatal halt) | SAME med | N | — | not ported (N) | data / strings moved (1) | — |  |
| root:2371 | — | 154 | START 0x4751 | picture block read (DAX block → buffer) | SAME | W | CombatArt.Draw, IndexedFrame.DrawTile | reuse |  | W | CotabBackdrop.SkyPicture, PorGame.DrawCotabBackdrop |
| root:2505 | — | 606 | START 0x48E5 | picture decode (block unpack into the off-screen buffer) | CHANGED-logic | W | IndexedFrame.DrawTile | variant | 604 → 606 instructions (+10 / −8), calls +1 | W | only the EGA branch differs, in the mask layout: one mask byte per plane byte (root:2260's byte FillChar'd 4x), pixels equal to PoR's 0x48E5; the engine's per-pixel see-through (IndexedFrame.DrawTile) draws the same (read s150, cotab-program-tables.md 4b); D s151: the seed-0 demo fight in DOSBox-X EGA against the Client, 44 of 45 settled frames equal pixel for pixel, masked icons included — picture decode by video mode into the picture record |
| root:2b37 | — | 90 | — |  | NEW |  |  | new port |  | W | ViewPictures.Draw / IndexedFrame.DrawTile(masked): wall pieces and SKY with colour 13 see-through (CotabBackdrop, s116) — masked-or-plain picture draw: picks the CGA / EGA / Tandy blit by DS:5000 |
| root:2c23 | — | 54 | — |  | NEW |  |  | new port |  | W | CotabEndScreens, ViewPictures, CombatScreen; oracle + test |
| root:2cb1 | — | 54 | START 0x5AC4 | mirror primitive of 0x5C07, EGA | SAME | W | — | reuse |  | W | PoR port (same code) |
| root:2d36 | — | 49 | START 0x5B49 | mirror primitive of 0x5C07, CGA | SAME | W | — | reuse | data / strings moved (8) | W | PoR port (same code) |
| root:2dc3 | — | 20 | START 0x5BD6 | mirror primitive of 0x5C07, Tandy | SAME | W | — | reuse |  | W | PoR port (same code) |
| root:2df4 | — | 316 | START 0x5C07 | picture draw variant (with 0x5AC4 / 0x5B49 / 0x5BD6) | CHANGED-logic | W | CombatScreen.Mirrored | variant | 340 → 316 instructions (+20 / −44), 5 new branches | W | only the EGA branch differs: each of the 4 mask bytes bit-reversed inside the plane loop (root:2cb1 = PoR 0x5AC4) instead of PoR 0x5C07's separate pass; same mirrored mask per pixel (CombatScreen.Mirrored, read s150, cotab-program-tables.md 4b); D s151: Rustle mirrored (facing SW, attacking the dragon) in two settled demo-fight frames, equal pixel for pixel with DOSBox-X EGA — mirrored picture draw, per video mode |
| root:313b | — | 207 | — |  | NEW |  |  | new port |  | W | ExploreScreen overland marker (CotabPictures.MarkerBlinks / MarkerOn): the Client redraws per frame, so the kept cell is not needed — copy a screen area into a picture (keeps the cell under the overland marker) |
| root:3347 | — | 201 | START 0x5F91 | picture block draw at a screen cell | SAME | W | — | reuse | data / strings moved (5) | W | ViewPictures.DrawBig, CotabIntroScreen.Blit, FramePiece; oracle + test |
| root:3548 | — | 305 | START 0x6192 | off-screen buffer to EGA memory | CHANGED-constants | W | DrawIconPair, OverlandRecovery, EffectHandlers.PutOutOfPlay | small variant | same code, 25 array base not in the data maps, 1 constant | W | CombatChooser, FrameDrawCall; oracle + test |
| root:3853 | — | 604 | START 0x649C | picture block recolour (from/to maps, random dissolve; CGA, EGA and Tandy modes) | SAME | W | CombatArt.Party, OverlandRecovery, OverlandRecovery.Colours | reuse | data / strings moved (16) | W | CombatArt.CotabColours, CotabEndScreens, FrameDrawCall; oracle + test |
| root:3e85 | — | 71 | START 0x6ACE | picture record allocation (record header) | CHANGED-logic med | W | OverlandRecovery.Recolour | variant | 95 → 71 instructions (+0 / −24), calls −2 | W | as PoR's partner START 0x6ACE (W, read branch by branch s60): the importer and renderer give the record; the allocation itself is memory — picture record allocation (header, per-mode item size, optional mask) |
| root:3f4c | — | 41 | START 0x6BD5 | picture memory free | CHANGED-logic med | N | — | not ported (N) | 52 → 41 instructions (+0 / −11), calls −1 | — |  |
| root:3fc7 | — | 392 | START 0x6C72 | rectangle fill in a picture buffer | CHANGED-constants | W | DrawIconPair | small variant | same code, 12 array base not in the data maps | W | CotabBackdrop.ViewTop; oracle |
| root:43a2 | — | 23 | START 0x704D | palette register flash (INT 10h) | SAME | W | Intro.FlashRegister | reuse | data / strings moved (6) | W | CotabFireworks.Flash |
| root:43df | — | 16 | — |  | NEW |  |  | new port |  | W | CotabFireworks.Flash |
| root:4409 | — | 4 | START 0x708A | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |
| root:440e | — | 49 | — |  | NEW |  |  | new port |  | W | runs only in CGA mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — CGA (DS:5000 = 0) plain blit (cotab-program-tables.md: CotabBackdrop.Fills(0) matched, not drawn) — CGA plain picture blit (enters the shared copy loop root:4be4) |
| root:4495 | — | 52 | — |  | NEW |  |  | new port |  | W | runs only in CGA mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — CGA masked blit — CGA masked picture blit (enters root:4c43) |
| root:4529 | — | 131 | — |  | NEW |  |  | new port |  | W | runs only in CGA mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — CGA variant of the sun/sky draw root:47ba (cotab-program-tables.md) — CGA picture draw at (row, column) in text cells |
| root:468e | — | 52 | — |  | NEW |  |  | new port |  | W | ViewPictures.Draw / IndexedFrame.DrawTile (EGA plain draw), DOSBox-X EGA pixel compares (cotab-frame.md 3, s116) — EGA plain picture blit (enters root:4be4) |
| root:471d | — | 56 | — |  | NEW |  |  | new port |  | W | IndexedFrame.DrawTile(masked) via ViewPictures.Blit, colour 13 see-through (s116 SKY fix, CotabBackdrop) — EGA masked picture blit (enters root:4c43) |
| root:47ba | — | 139 | — |  | NEW |  |  | new port |  | W | CotabPictures.FrameDraw |
| root:4935 | — | 54 | — |  | NEW |  |  | new port |  | W | runs only in Tandy mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — Tandy (DS:5000 = 2) plain blit — Tandy plain picture blit (enters root:4be4) |
| root:49ca | — | 57 | — |  | NEW |  |  | new port |  | W | runs only in Tandy mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — Tandy masked blit — Tandy masked picture blit (enters root:4c43) |
| root:4a6c | — | 138 | — |  | NEW |  |  | new port |  | W | runs only in Tandy mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — Tandy variant of root:47ba (cotab-program-tables.md) — Tandy picture draw at (row, column) in text cells |
| root:4be4 | — | 36 | — |  | NEW |  |  | new port |  | W | IndexedFrame.DrawTile / ViewPictures.Blit (the plain copy; dirty-row words DS:5212/5362 are machine level) — plain picture copy loop shared by the three plain blits |
| root:4c43 | — | 54 | — |  | NEW |  |  | new port |  | W | PorGame.DrawCotabBackdrop |

#### START segment 04CE (root:4ce0…): menus & UI (23 routines: SAME 9, CHANGED 10, NEW 4)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:4ce0 | — | 58 | START 0x7090 | EGA text helper under 0x7147: resets the graphics controller and the sequencer map mask (`view3d.md` "Text helpers", read s60; machine level) | SAME | N | — | not ported (N) |  | — |  |
| root:4d51 | — | 19 | START 0x7101 | shows a video page (INT 10h AH 5) and sets DS:4A16 (`view3d.md` "Text helpers", read s60; machine level) | SAME | N | — | not ported (N) | data / strings moved (4) | — |  |
| root:4d80 | — | 10 | START 0x7130 | sets the draw page DS:4A18 (`view3d.md` "Text helpers", read s60; machine level) | SAME med | N | — | not ported (N) | data / strings moved (1) | — |  |
| root:4d97 | — | 89 | START 0x7147 | fills a rectangle of text cells in EGA write mode 2 (`view3d.md` "Text helpers", read s60; machine level) | SAME | N | — | not ported (N) | data / strings moved (4) | — |  |
| root:4e5c | — | 44 | START 0x720C | loads the font (8X8D1.DAX block 201 into DS:5E20; `view3d.md` "Text helpers", read s60; the importer's job) | SAME | N | — | not ported (N) | data / strings moved (1) | — |  |
| root:4ebf | — | 126 | — |  | NEW |  |  | new port |  | W | Chrome.InverseLit |
| root:4fea | — | 29 | START 0x767B | see `combat-map.md` Start messages | CHANGED-minor | W | CombatChooser.BattleBegins, ClientPlayer.Flash | small variant | 27 → 29 instructions (+2 / −0), calls +1 (1 to Curse-only routines) −1 | W | CombatChooser.BattleBegins / ClientPlayer.Flash (row blank); Curse calls glyph draw root:4ebf with space (cotab-fight.md) — fill n cells of a text row with spaces in a colour |
| root:5029 | — | 53 | START 0x76B6 | string draw (column, row, colour) | CHANGED-minor | W | CombatChooser.BattleBegins, SpellPageLayout.WholeTitle, TradeContext.ShowPageBare | small variant | 51 → 53 instructions (+2 / −0), calls +1 (1 to Curse-only routines) −1 | W | CombatChooser, CotabIntroScreen.DrawCredits, Chrome; oracle |
| root:50ae | — | 45 | START 0x7737 | see `combat-menu.md` The combat screen (Client) | CHANGED-logic | W | TextWindow.Typed, TextWindow.OriginalWordEndHang, TextWindow.PrintDos | variant | 41 → 45 instructions (+6 / −2), calls +1 (1 to Curse-only routines) −1 | W | EclMemory.TypeDelayMs, EncounterHost, CotabLoadResult.Ds4FD7 |
| root:5124 | — | 19 | START 0x77A4 | text window helper (typing state) | SAME | W | TextWindow.PrintDos | reuse |  | W | PoR port (same code) |
| root:5178 | — | 248 | START 0x77F8 | text window (typing, paging) | CHANGED-minor | W | Calls.KeyPagePen, PorProgram.PagePrompt, CombatView.Panel, TextWindow.PrintDos (s48: the 255-character hang fixed, the original behind TextWindow.OriginalWordEndHang) | small variant | 246 → 248 instructions (+2 / −0) | W | CotabEndText, ICotabTempleCalls, CotabProgram.PagePrompt; oracle |
| root:53f6 | — | 171 | START 0x7A73 | line input (INPUTSTR, names) | CHANGED-logic | W | TextRequest.Takes, ClientPlayer.InputNumber, Answer | variant | 165 → 171 instructions (+6 / −0), 1 new branch | W | ExploreScreen.DrawTypedLine, PartyMenuScreen; oracle + test |
| root:5587 | — | 62 | START 0x7BF6 | number input (INPUTNUM) | CHANGED-minor | W | AmigaView.Number, ClientPlayer.InputNumber, DosLineInput | small variant | 60 → 62 instructions (+2 / −0) | W | ClientPlayer.InputNumber (EclVm INPUTNUM); the +2 instructions are an extra argument to the line input — number input: read a line, retry until a valid number up to 65536 |
| root:561a | — | 40 | START 0x7C85 | row-24 key prompt | CHANGED-minor | W | PorAmigaText, Setup.PenSites, Calls.KeyPagePen | small variant | 38 → 40 instructions (+2 / −0) | W | CotabEndKey, CotabSaveGame.HasRoom |
| root:5668 | — | 56 | START 0x7CCF | GetTime (hundredths) | CHANGED-logic med | W | PictureAnimation, EndGamePicture.EndGameAnimation, DosClock | variant | 48 → 56 instructions (+18 / −10), calls +2 | W | oracle |
| root:56e2 | — | 95 | START 0x7D3B | clears the whole screen (`view3d.md` "Text helpers", read s60; machine level) | SAME | N | — | not ported (N) | data / strings moved (1) | — |  |
| root:579f | — | 50 | START 0x7DF8 | bottom-line message for game speed × 225 ms | CHANGED-minor | W | Calls.TimedWarnPen, HallPicture.HallState, HallScreens.Message | small variant | 48 → 50 instructions (+2 / −0) | W | CotabClassChange, CotabClassChange.Change, CotabTraining; oracle |
| root:57f9 | — | 10 | START 0x7E4E | game-speed delay | CHANGED-constants med | W | CombatChooser.MessageMs, AmigaView.MessagePause, CharacterView.PauseOnly | small variant | same code, 1 constant | W | CampScreens, CampScreens.ScribeMessage, RestUi; oracle + test |
| root:580e | — | 190 | START 0x7E63 | box blank after a pick | SAME | W | TextWindow.Clear, TextWindow.ClearRect, TextWindow.PrintDos | reuse | data / strings moved (1) | W | PoR port (same code) |
| root:59bd | — | 4 | START 0x8012 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |
| root:59c2 | — | 76 | — |  | NEW |  |  | new port |  | W | runs only in CGA mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — CGA glyph draw (2 bits a pixel, 0x140 stride) — CGA 8x8 glyph draw in fg/bg colours |
| root:5a61 | — | 46 | — |  | NEW |  |  | new port |  | W | TextWindow glyph drawing with the imported font (Chrome.InverseLit colours; DOSBox-X compares, cotab-frame.md) — EGA 8x8 glyph draw in fg/bg colours |
| root:5ac1 | — | 127 | — |  | NEW |  |  | new port |  | W | runs only in Tandy mode; the engine draws EGA (as PoR's CGA-only START 0x5B49, W) — Tandy glyph draw — Tandy 8x8 glyph draw in fg/bg colours |

#### START segment 05BD (root:5bd0…): files & saves (20 routines: SAME 10, CHANGED 8, NEW 2)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:5bd0 | — | 12 | START 0x8020 | frees a picture buffer (FreeMem, size rounded up to a multiple of 8; read s151) | SAME | N | — | not ported (N) |  | — |  |
| root:5bf0 | — | 12 | START 0x8040 | allocates a picture buffer (GetMem, size rounded up to a multiple of 8; read s151) | SAME | N | — | not ported (N) |  | — |  |
| root:5c10 | — | 39 | START 0x8060 | puts one character at a text cell with a colour (writes the 16-byte call block DS:4FE4 and calls 0x813B; in mode DS:5000 = 0 the colour goes through the table DS:256F; read s151; machine level) | CHANGED-logic med | N | — | not ported (N) | 72 → 39 instructions (+2 / −35), calls −2 | — |  |
| root:5c7c | — | 44 | START 0x8125 | writes a string at a text cell, one 0x5C10 call per character, column + 1 each (read s151) | SAME | N | — | not ported (N) |  | — |  |
| root:5cec | — | 16 | START 0x8195 | draws the block character 0xDB at a text cell through 0x5C10 (read s151) | CHANGED-layout | N | — | not ported (N) | same code, 1 text | — |  |
| root:5d0a | — | 48 | START 0x81B3 | one-line message on the bottom text row (0x18): 40-character string, wait for a key (0x6812), then the row blanked with block characters (read s151; machine-level text) | SAME | N | — | not ported (N) |  | — |  |
| root:5d64 | — | 37 | — |  | NEW |  |  | new port |  | W | CotabRosterFiles.Erase (removed s194) with CotabSaveGame ErasedFiles (Program.cs, Load and Save; tpov_00a1:0c90 / :0dfc) — erase a file if it exists (Assign, Close, Erase) |
| root:5dd8 | — | 32 | START 0x8232 | the disk check at start-up (`start-menu.md` 1, N) | SAME | N | — | not ported (N) | data / strings moved (3) | — |  |
| root:5e29 | — | 49 | START 0x827D | file-name builder: a 2-character string plus a suffix, copied to a 40-character name through 0x8242 (read s151; called by the character loads 0x1EAD2 / 0x1F5E8; file naming is N) | CHANGED-logic `low` | N | — | not ported (N) | 63 → 49 instructions (+15 / −29), calls +4 (1 to Curse-only routines) −4 | — |  |
| root:5eb7 | — | 219 | — |  | NEW |  |  | new port |  | W | PartyMenuFlow, CotabTextCatalog; test |
| root:60d1 | — | 33 | START 0x830B | see `ecl-format.md` Other handlers read in the program (2026-11-17) | CHANGED-logic med | N | — | not ported (N) | 43 → 33 instructions (+2 / −12), calls +1 (1 to Curse-only routines) −4 | — |  |
| root:611b | — | 82 | START 0x8376 | the program's file name (`start-menu.md` 5, `PorRoster.DosStem`; PoR 0x8376) | SAME | N | PorRoster.DosStem | not ported (N) |  | — |  |
| root:61ea | — | 91 | START 0x8445 | see `start-menu.md` 7. Open `low` | CHANGED-constants | N | PorRoster, PorRoster.DosStem | not ported (N) | file-name clean-up (cotab13 README); same code, 1 constant | — |  |
| root:62d4 | — | 83 | START 0x852F | run-length unpack of a DAX block (count byte 0..0x7E: copy count + 1 literal bytes; negative: repeat the next byte -count times; read s151) | SAME | N | — | not ported (N) |  | — |  |
| root:6390 | — | 109 | START 0x85ED | DAX file set-up: joins two 20-character names, tests each with 0x5EB7 against the table DS:25B0 (by the drive DS:5C08), reads a 2-byte length; returns found / not found (read s151; called by 0x8736 only) | CHANGED-logic med | N | — | not ported (N) | 118 → 109 instructions (+15 / −24), 1 new branch, calls +2 (2 to Curse-only routines) −10 | — |  |
| root:6483 | — | 12 | START 0x8707 | closes two files (0xA82B twice; read s151; called by 0x8736 only) | CHANGED-minor | N | — | not ported (N) | 14 → 12 instructions (+0 / −2), calls −2 | — |  |
| root:64a8 | — | 235 | START 0x8736 | DAX block read: finds the block id in the file's directory, allocates (0x5BF0), reads and run-length unpacks it (0x62D4); clears the pointer and size when not found; a block over 36000 bytes shows a message (read s151; `por-art-formats.md` DOS block, N; its sound cut, command 0 before the read and 1 after, settled by rule (b) s151 where work comes between the cue and the read; no script sound right before a read: `cotab_sound_before_load_scan.cs`, every CALL $B200 followed by the $2E10 redraw and DELAY, sound.md 6.2) | CHANGED-logic | N | — | not ported (N) | 242 → 235 instructions (+7 / −14), calls +4 −9 | — |  |
| root:66dc | — | 8 | START 0x896A | disk number set (DS:5376 / 5377) | SAME med | N | — | not ported (N) | data / strings moved (3) | — |  |
| root:66ef | — | 6 | START 0x897D | disk helper: current drive DS:5C08 := DS:5C09 (default drive; read s151; disk swap is platform, N) | SAME med | N | — | not ported (N) | data / strings moved (2) | — |  |
| root:66fa | — | 4 | START 0x8988 | empty routine (unit init or empty handler) | SAME `low` | N | — | not ported (N) |  | — |  |

#### START segment 0670 (root:6700…): files & saves (6 routines: SAME 2, CHANGED 3, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:6700 | — | 31 | START 0x8990 | sound stop command | CHANGED-logic med | W | Program, HallScreens.Run, PartyMenuFlow.Run | variant | 19 → 31 instructions (+12 / −0), 1 new branch, calls +1 | W | oracle |
| root:6763 | — | 51 | — |  | NEW |  |  | new port |  | N | debug only: Ctrl-Z dump when DS:4FDA is on, which Ctrl-D toggles only with a developer word as ParamStr(1) (root:6887-68a8) — debug: write a member's effect list (id bytes) to the debug log file |
| root:6812 | — | 115 | START 0x89E9 | keys while busy (toggles) | CHANGED-logic `low` | W | Waiting.ReadingKeys, MoneyInput | variant | 61 → 115 instructions (+57 / −3), 7 new branches, calls +7 (1 to Curse-only routines) −1 | W | PartyMenuScreen; oracle + test |
| root:6952 | — | 13 | START 0x8A94 | key flush | CHANGED-logic med | W | TextWindow.PrintDos, IntroLine.Intro, Intro.Key | variant | 7 → 13 instructions (+6 / −0), 1 new branch, calls +2 | W | CotabIntro; oracle + test |
| root:696e | — | 12 | START 0x8AB2 | key poll (no action) | SAME | W | Waiting.Discard, FightKit.AiKey, FightKit.Create | reuse |  | W | PoR port (same code) |
| root:6988 | — | 4 | START 0x8ACC | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### START segment 0699 (root:6990…): sound (13 routines: SAME 6, CHANGED 7, NEW 0)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:69b0 | — | 78 | START 0x8BBC | sound command (tune start / stop through the driver) | CHANGED-logic med | W | ISoundPorts.PcSoundDevice | variant | 77 → 78 instructions (+26 / −25), 7 new branches, calls +1 −5 | W | FightMoves.MoveOneCotab, FightMoves; oracle |
| root:6a64 | — | 20 | START 0x8C5B | sound suspend / resume (timer uninstall and reinstall) | CHANGED-minor | W | — | small variant | 21 → 20 instructions (+1 / −2), calls −1 | W | ClientAudio.SetDevice runs PcSoundPlayer.StartUp (Cotab13: install stays) + CotabSoundTests oracle; Xvfb s150: Curse speaker silent before, step heard after; D s151 (sound.md 6.4): the demo fight's PC-speaker tunes against DOSBox-X, equal lengths and pitches — sound install (PoR's suspend): save mode, timer install, tune 0 both devices |
| root:6a8f | — | 11 | START 0x8CB2 | empty routine (unit init or empty handler) | CHANGED-logic `low` | W | — | variant | 4 → 11 instructions (+7 / −0) | N | sound unit init only points DS:4FAC at the exit countdown CS:011E, which only copy protection uses (cmd 15, no caller; sound.md 6.1) — sound unit init: exit-countdown pointer, cleared |
| root:7c4f | — | 24 | START 0x9E5C | sound: timer install | CHANGED-constants | W | — | small variant | same code, 2 record field offsets, 1 constant | W | PcSoundPlayer.Install through StartUp, which ClientAudio.SetDevice runs (s150, sound.md 6.4) — sound: timer install (INT 8, divisor 5041) |
| root:7c84 | — | 27 | START 0x9E91 | sound timer uninstall (CS:13B1) | CHANGED-layout | W | — | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| root:7cbd | — | 63 | START 0x9ECA | sound: timer interrupt (tick) | CHANGED-layout | W | — | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| root:7d4a | — | 40 | START 0x9F57 | sound: per-tick voice step (from the timer interrupt) | SAME | W | — | reuse | data / strings moved (12) | W | PoR port (same code) |
| root:7dbf | — | 57 | START 0x9FCC | sound: per-tick voice step (from the timer interrupt) | SAME | W | — | reuse | data / strings moved (11) | W | PoR port (same code) |
| root:7e4d | — | 55 | START 0xA05A | sound: note start helper | SAME | W | — | reuse |  | W | PoR port (same code) |
| root:7ede | — | 78 | START 0xA0EB | sound: port write helper | SAME | W | — | reuse | data / strings moved (8) | W | PoR port (same code) |
| root:8015 | — | 43 | START 0xA222 | sound: PC-speaker tune programmer | SAME | W | — | reuse | data / strings moved (10) | W | PoR port (same code) |
| root:8081 | — | 43 | START 0xA28E | sound: Tandy tune programmer | CHANGED-constants | W | — | small variant | same code, 1 array base not in the data map | W | PcSoundDriver Tandy programmer, reached by cues (same tunes, sound.md 6.1) + CotabSoundTests oracle; ticks need the install — sound: start a tune on the Tandy voices |
| root:80ed | — | 12 | START 0xA2FA | sound output gate | SAME | W | — | reuse | data / strings moved (1) | W | PoR port (same code) |

#### START segment 0811 (root:8110…): Curse only (1 routines: SAME 0, CHANGED 0, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:8110 | — | 13 | — |  | NEW |  |  | new port |  | W | CotabTitle.IsDebugWord |

#### START segment 0813 (root:8130…): library (14 routines: SAME 5, CHANGED 1, NEW 8)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:813b | — | 40 | START 0xA32B | Turbo Pascal run-time / library | CHANGED-layout | L | — | library | same code, 1 text | — |  |
| root:8178 | — | 26 | START 0xA368 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:819c | — | 18 | START 0xA38C | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:81be | — | 9 | START 0xA3AE | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:81d2 | — | 19 | START 0xA3C2 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:81f7 | — | 10 | START 0xA3E7 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:820e | — | 12 | — |  | NEW |  |  | library |  | — |  |
| root:8227 | — | 13 | — |  | NEW |  |  | library |  | — |  |
| root:8242 | — | 33 | — |  | NEW |  |  | library |  | — |  |
| root:8280 | — | 13 | — |  | NEW |  |  | library |  | — |  |
| root:829a | — | 21 | — |  | NEW |  |  | library |  | — |  |
| root:82bd | — | 106 | — |  | NEW |  |  | library |  | — |  |
| root:8386 | — | 37 | — |  | NEW |  |  | library |  | — |  |
| root:83d8 | — | 10 | — |  | NEW |  |  | library |  | — |  |

#### START segment 083F (root:83f0…): library (18 routines: SAME 13, CHANGED 4, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:83f0 | — | 23 | START 0xA400 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (4) | — |  |
| root:841e | — | 45 | START 0xA42E | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (7) | — |  |
| root:8487 | — | 31 | START 0xA497 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:84d5 | — | 30 | START 0xA4E5 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (6) | — |  |
| root:8533 | — | 23 | START 0xA543 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (4) | — |  |
| root:85b0 | — | 8 | — |  | NEW |  |  | library |  | — |  |
| root:868c | — | 14 | START 0xA69C | Turbo Pascal run-time / library | CHANGED-minor med | L | — | library | 13 → 14 instructions (+2 / −1) | — |  |
| root:86af | — | 4 | START 0xA6BD | Turbo Pascal run-time / library | CHANGED-logic `low` | L | — | library | 6 → 4 instructions (+2 / −4), 1 new branch | — |  |
| root:86eb | — | 8 | START 0xA6FD | Turbo Pascal run-time / library | SAME med | L | — | library | data / strings moved (1) | — |  |
| root:86fd | — | 14 | START 0xA70F | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (3) | — |  |
| root:871f | — | 13 | START 0xA731 | Turbo Pascal run-time / library | CHANGED-constants | L | — | library | same code, 1 constant | — |  |
| root:8782 | — | 76 | START 0xA794 | Turbo Pascal run-time / library | CHANGED-layout | L | — | library | same code, 1 text | — |  |
| root:8865 | — | 3 | START 0xA877 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:886c | — | 43 | START 0xA87E | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (5) | — |  |
| root:88c5 | — | 14 | START 0xA8D7 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (4) | — |  |
| root:88e6 | — | 3 | START 0xA8F8 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:88ed | — | 3 | START 0xA8FF | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:89f9 | — | 10 | START 0xAA0B | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |

#### START segment 08A1 (root:8a10…): library (22 routines: SAME 20, CHANGED 2, NEW 0)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:8a10 | — | 6 | START 0xAA20 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:8a22 | — | 85 | START 0xAA32 | Turbo Pascal run-time / library | CHANGED-layout | L | — | library | same code, 2 text | — |  |
| root:8af9 | — | 7 | START 0xAB09 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:8b05 | — | 31 | START 0xAB15 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:8b40 | — | 48 | START 0xAB50 | Turbo Pascal run-time / library | CHANGED-layout | L | — | library | same code, 2 text | — |  |
| root:8b98 | — | 14 | START 0xABA8 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:8bb3 | — | 28 | START 0xABC3 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (12) | — |  |
| root:8c02 | — | 4 | START 0xAC12 | Turbo Pascal run-time / library | SAME `low` | L | — | library | data / strings moved (2) | — |  |
| root:8c25 | — | 22 | START 0xAC35 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (6) | — |  |
| root:8c5e | — | 6 | START 0xAC6E | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:8c6b | — | 6 | START 0xAC7B | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:8cf6 | — | 42 | START 0xAD06 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:8d48 | — | 64 | START 0xAD58 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (8) | — |  |
| root:8df9 | — | 30 | START 0xAE09 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (10) | — |  |
| root:8e45 | — | 20 | START 0xAE55 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:8e7b | — | 19 | START 0xAE8B | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:8eae | — | 32 | START 0xAEBE | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:8ef6 | — | 14 | START 0xAF06 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (2) | — |  |
| root:8f16 | — | 5 | START 0xAF26 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:8f22 | — | 20 | START 0xAF32 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:8f48 | — | 10 | START 0xAF58 | Turbo Pascal run-time / library | SAME med | L | — | library | data / strings moved (4) | — |  |
| root:8f63 | — | 5 | START 0xAF73 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |

#### START segment 08F7 (root:8f70…): library (117 routines: SAME 88, CHANGED 7, NEW 22)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| root:8f70 | — | 74 | START 0xAF80 | Turbo Pascal run-time / library | CHANGED-constants | L | — | library | same code, 1 constant | — |  |
| root:9052 | — | 80 | START 0xB062 | Turbo Pascal run-time / library | CHANGED-constants | L | — | library | same code, 1 constant, 2 text | — |  |
| root:9059 | — | 79 | START 0xB069 | Turbo Pascal run-time / library | CHANGED-constants | L | — | library | same code, 1 constant, 2 text | — |  |
| root:9115 | — | 7 | START 0xB125 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9123 | — | 11 | START 0xB133 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:912f | — | 8 | START 0xB13F | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:913d | — | 4 | START 0xB14D | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9144 | — | 6 | START 0xB154 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:914f | — | 4 | START 0xB15F | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9157 | — | 4 | START 0xB167 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:91af | — | 9 | START 0xB1BF | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:91c4 | — | 11 | START 0xB1D4 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:920c | — | 2 | START 0xB21C | Turbo Pascal run-time / library | SAME `low` | L | — | library |  | — |  |
| root:9228 | — | 2 | START 0xB238 | Turbo Pascal run-time / library | SAME `low` | L | — | library |  | — |  |
| root:9248 | — | 18 | START 0xB258 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (6) | — |  |
| root:9278 | — | 88 | START 0xB288 | Turbo Pascal run-time / library | CHANGED-logic | L | — | library | 88 → 88 instructions (+3 / −3) | — |  |
| root:9343 | — | 42 | START 0xB353 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (5) | — |  |
| root:93a2 | — | 45 | START 0xB3B2 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (4) | — |  |
| root:9401 | — | 8 | START 0xB411 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9412 | — | 3 | START 0xB422 | Turbo Pascal run-time / library | SAME `low` | L | — | library | data / strings moved (1) | — |  |
| root:9465 | — | 37 | START 0xB477 | Turbo Pascal run-time / library | CHANGED-constants | L | — | library | same code, 1 constant | — |  |
| root:94d5 | — | 2 | START 0xB4E7 | Turbo Pascal run-time / library | SAME `low` | L | — | library |  | — |  |
| root:94da | — | 2 | START 0xB4EC | Turbo Pascal run-time / library | SAME `low` | L | — | library |  | — |  |
| root:94e2 | — | 28 | START 0xB4F4 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:952f | — | 21 | START 0xB541 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:956b | — | 11 | START 0xB57D | Turbo Pascal run-time / library | SAME med | L | — | library | data / strings moved (1) | — |  |
| root:96e6 | — | 10 | START 0xB6F8 | Turbo Pascal run-time / library | SAME med | L | — | library | data / strings moved (2) | — |  |
| root:970a | — | 14 | START 0xB71C | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9726 | — | 10 | START 0xB738 | Turbo Pascal run-time / library | SAME med | L | — | library | data / strings moved (2) | — |  |
| root:974a | — | 7 | START 0xB75C | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9759 | — | 24 | START 0xB76B | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:978a | — | 23 | START 0xB79C | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:97b8 | — | 17 | START 0xB7CA | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:97dc | — | 6 | START 0xB7EE | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:97e9 | — | 12 | START 0xB7FB | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (2) | — |  |
| root:9806 | — | 17 | START 0xB818 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9825 | — | 20 | START 0xB837 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:984f | — | 29 | START 0xB861 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9887 | — | 32 | START 0xB899 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:98c5 | — | 42 | START 0xB8D7 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:991d | — | 34 | START 0xB92F | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9966 | — | 9 | START 0xB9BF | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9982 | — | 16 | START 0xB9DB | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:999d | — | 55 | START 0xB9F6 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9a23 | — | 7 | START 0xBA7C | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9a32 | — | 12 | START 0xBA8B | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9a4c | — | 16 | START 0xBAA5 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9a7e | — | 29 | START 0xBAD7 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9abf | — | 19 | START 0xBB18 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9aeb | — | 39 | — |  | NEW |  |  | library |  | — |  |
| root:9b37 | — | 20 | START 0xBB90 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9b62 | — | 8 | START 0xBBBB | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9b8f | — | 43 | START 0xBBE8 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9be3 | — | 43 | START 0xBC3C | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9c39 | — | 18 | START 0xBC92 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9c63 | — | 7 | — |  | NEW |  |  | library |  | — |  |
| root:9c93 | — | 21 | — |  | NEW |  |  | library |  | — |  |
| root:9ce7 | — | 13 | START 0xBD40 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9d93 | — | 1 | — |  | NEW |  |  | library |  | — |  |
| root:9d97 | — | 101 | — |  | NEW |  |  | inner entry | called from root:a0e7, a1d3, a1e6, a50b (xrefs s151): a called routine without a frame prologue | — |  |
| root:9e5a | — | 123 | START 0xBEB3 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9f5f | — | 75 | START 0xBFB8 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:9fd6 | — | 15 | — |  | NEW |  |  | library |  | — |  |
| root:9fed | — | 10 | — |  | NEW |  |  | inner entry | jumped to and called from root:9fd6 (xrefs s151): an inner entry of that routine | — |  |
| root:a000 | — | 30 | START 0xC059 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:a03f | — | 44 | START 0xC098 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:a0ad | — | 5 | START 0xC106 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:a0b3 | — | 9 | START 0xC10C | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:a0c1 | — | 2 | START 0xC11A | Turbo Pascal run-time / library | SAME `low` | L | — | library |  | — |  |
| root:a0c5 | — | 6 | START 0xC11E | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:a0e7 | — | 8 | — |  | NEW |  |  | library |  | — |  |
| root:a0f1 | — | 8 | — |  | NEW |  |  | library |  | — |  |
| root:a0fb | — | 8 | — |  | NEW |  |  | library |  | — |  |
| root:a105 | — | 8 | — |  | NEW |  |  | library |  | — |  |
| root:a10f | — | 39 | — |  | NEW |  |  | library |  | — |  |
| root:a160 | — | 13 | — |  | NEW |  |  | library |  | — |  |
| root:a174 | — | 44 | — |  | NEW |  |  | library |  | — |  |
| root:a1d3 | — | 7 | — |  | NEW |  |  | library |  | — |  |
| root:a1e6 | — | 45 | — |  | NEW |  |  | inner entry | jumped to from root:a1d3, called from tpov_00ac:00b8 (xrefs s151) | — |  |
| root:a3bd | — | 98 | — |  | NEW |  |  | library |  | — |  |
| root:a4ec | — | 2 | — |  | NEW |  |  | library |  | — |  |
| root:a4f2 | — | 16 | — |  | NEW |  |  | inner entry | called from root:a1e6 (xrefs s151) | — |  |
| root:a50b | — | 33 | — |  | NEW |  |  | library |  | — |  |
| root:a55a | — | 10 | START 0xC140 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:a570 | — | 13 | — |  | NEW |  |  | library |  | — |  |
| root:a5a9 | — | 22 | START 0xC18F | Turbo Pascal run-time / library | CHANGED-layout | L | — | library | same code, 1 record field offset | — |  |
| root:a5e1 | — | 5 | START 0xC1C7 | Turbo Pascal run-time / library | SAME `low` | L | — | library | data / strings moved (2) | — |  |
| root:a5ee | — | 37 | START 0xC1D4 | Turbo Pascal run-time / library | CHANGED-constants | L | — | library | same code, 1 constant | — |  |
| root:a668 | — | 74 | START 0xC24E | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:a700 | — | 39 | START 0xC2E6 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:a74b | — | 22 | START 0xC331 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:a77c | — | 23 | START 0xC362 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:a7aa | — | 40 | START 0xC390 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (3) | — |  |
| root:a7b3 | — | 38 | START 0xC399 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (2) | — |  |
| root:a82b | — | 13 | START 0xC411 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:a850 | — | 4 | START 0xC436 | Turbo Pascal run-time / library | SAME `low` | L | — | library | data / strings moved (1) | — |  |
| root:a86b | — | 20 | START 0xC451 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:a895 | — | 43 | START 0xC47B | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (2) | — |  |
| root:a89c | — | 42 | START 0xC482 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (2) | — |  |
| root:a8fd | — | 19 | START 0xC4E3 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:a92d | — | 9 | START 0xC513 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:a944 | — | 11 | — |  | NEW |  |  | library |  | — |  |
| root:a95f | — | 9 | START 0xC545 | Turbo Pascal run-time / library | SAME med | L | — | library |  | — |  |
| root:a974 | — | 32 | START 0xC55A | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:a9b9 | — | 10 | START 0xC59F | Turbo Pascal run-time / library | SAME med | L | — | library | data / strings moved (1) | — |  |
| root:a9d0 | — | 42 | START 0xC5B6 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:aa1f | — | 16 | START 0xC605 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:aa42 | — | 7 | START 0xC628 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:aa56 | — | 38 | START 0xC63C | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:aaac | — | 24 | START 0xC692 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:aade | — | 40 | START 0xC6C4 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:ab2f | — | 27 | START 0xC715 | Turbo Pascal run-time / library | SAME | L | — | library | data / strings moved (1) | — |  |
| root:ab70 | — | 9 | START 0xC756 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:ab85 | — | 9 | START 0xC76B | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:ab9a | — | 17 | START 0xC780 | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |
| root:abb5 | — | 9 | START 0xC79B | Turbo Pascal run-time / library | SAME med | L | — | library | data / strings moved (1) | — |  |
| root:abc4 | — | 8 | START 0xC7AA | Turbo Pascal run-time / library | SAME | L | — | library |  | — |  |

#### Unit tpov_0036, segment 17b0, GAME.OVR 0x8–0xCB: start-up & core (2 routines: SAME 1, CHANGED 1, NEW 0)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0036:0042 | 0x4A | 44 | 0x4A | HeapError handler (installed by 0x00B4): out of memory → warning, the game save while DS:49D0 ≠ 0 until it succeeds, then quit | CHANGED-minor | N | — | not ported (N) | 40 → 44 instructions (+4 / −0) | — |  |
| tpov_0036:00b2 | 0xBA | 8 | 0xB4 | unit 0x16 init (START 0xF1): installs 0x004A as Turbo Pascal's HeapError (DS:4414 / 4416) | SAME med | N | Program | not ported (N) | data / strings moved (2) | — |  |

#### Unit tpov_0039, segment 17bd, GAME.OVR 0xDA–0x850: start-up & core (4 routines: SAME 1, CHANGED 3, NEW 0)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0039:0000 | 0xDA | 27 | 0xD4 | introduction wait (time or key, key flush) | CHANGED-logic med | W | — | variant | 26 → 27 instructions (+5 / −4), 2 new branches, calls +1 | W | CotabIntro, CotabIntro.Length |
| tpov_0039:01dd | 0x2B7 | 551 | 0x2DA | introduction credits page | CHANGED-logic med | W | PorTextCatalog, IntroScreen.DrawCredits, IntroStep | variant | 512 → 551 instructions (+63 / −24), calls +2 (1 to Curse-only routines) −4 | W | CotabIntroScreen.DrawCredits, CotabIntroStep, CotabTextCatalog |
| tpov_0039:0632 | 0x70C | 142 | 0x6FB | the introduction: logo, title, credits | CHANGED-logic `low` | W | Program, IntroScreen, IntroLine.Intro | variant | 197 → 142 instructions (+52 / −107), calls +14 −20 | W | ClientArt.CotabIntroBlocks, ChoiceRequest.BlankScreen, Program.cs; test |
| tpov_0039:0772 | 0x84C | 4 | 0x8DD | empty routine (unit init or empty handler) | SAME `low` | W | PorProgram | reuse |  | W | PoR port (same code) |

#### Unit tpov_003c, segment 1835, GAME.OVR 0x909–0x4312: ECL VM (60 routines: SAME 20, CHANGED 36, NEW 4)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_003c:0000 | 0x909 | 19 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_003c:0050 | 0x959 | 47 | 0xD47 | ECL EXIT handler | CHANGED-logic med | W | ClientPlayer, EclVm | variant | 91 → 47 instructions (+0 / −44), calls +1 −4 | W | EclVm.DoExit (cotab-ecl.md: PoR's behaviour) + Curse golden traces — ECL EXIT: selected restored, flags cleared, GOSUB list freed, text cursor reset |
| tpov_003c:00eb | 0x9F4 | 13 | 0xE3A | ECL GOTO handler | SAME | W | — | reuse | data / strings moved (3) | W | PoR port (same code) |
| tpov_003c:0108 | 0xA11 | 10 | 0xE57 | ECL GOSUB handler | SAME | W | — | reuse |  | W | PoR port (same code) |
| tpov_003c:011d | 0xA26 | 50 | 0xE6C | ECL COMPARE handler | SAME | W | EclVm.DoCompare | reuse | data / strings moved (4) | W | PoR port (same code) |
| tpov_003c:019a | 0xAA3 | 63 | 0xEE9 | ECL ADD/SUB/DIV/MUL handler | CHANGED-logic | W | AmigaDiskFont, EclPartyRules | variant | 57 → 63 instructions (+6 / −0) | W | EclVm, EclAreaLoopRules.DivRemainderCell; test |
| tpov_003c:023d | 0xB46 | 35 | 0xF7A | ECL RANDOM handler | SAME | W | EclVm.Execute | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_003c:029b | 0xBA4 | 30 | 0xFD8 | ECL SAVE handler | SAME | W | EclVm.Execute | reuse | data / strings moved (4) | W | PoR port (same code) |
| tpov_003c:02e9 | 0xBF2 | 73 | 0x1026 | ECL LOADCHAR handler | CHANGED-minor | W | EclVm, EclPartyRules, EclPartyRules.LoadCharacter | small variant | 70 → 73 instructions (+3 / −0) | W | EclPartyRules |
| tpov_003c:03c9 | 0xCD2 | 52 | 0x10FA | ECL SETUPMON handler | SAME | W | EncounterHost.StartEncounter | reuse | data / strings moved (15) | W | EncounterHost.RequestedDistance; test |
| tpov_003c:0465 | 0xD6E | 306 | 0x1196 | ECL LOADMON handler | CHANGED-constants | W | ModuleDocuments, HallView | small variant | same code, 46 record field offsets, 4 constants, 44 local variable offsets | W | EncounterHost.LoadMonster, EncounterHost; test |
| tpov_003c:0835 | 0x113E | 21 | 0x155D | ECL APPROACH handler | SAME | W | AmigaView, EclMemory | reuse | data / strings moved (7) | W | test |
| tpov_003c:0873 | 0x117C | 77 | 0x159C | ECL PICTURE handler | CHANGED-logic med | W | ViewPictures.Find | variant | 91 → 77 instructions (+13 / −27), 2 new branches, calls +2 (2 to Curse-only routines) −2 | W | EncounterHost.ReadHeadPicture, EncounterHost.PictureCotab; test |
| tpov_003c:095e | 0x1267 | 28 | 0x1697 | ECL INPUTNUM handler | CHANGED-minor | W | ClientPlayer.InputNumber, EclVm.Execute | small variant | 26 → 28 instructions (+2 / −0) | W | EclVm.Execute InputNum -> ClientPlayer.InputNumber (root:5587(0, 10) then the writer tpov_004c:0d52) — ECL INPUTNUM handler |
| tpov_003c:09a4 | 0x12AD | 51 | 0x16DA | ECL INPUTSTR handler | CHANGED-minor | W | EclVm.Execute | small variant | 49 → 51 instructions (+2 / −0) | W | EclVm.Execute InputStr (extra argument only) — ECL INPUTSTR handler |
| tpov_003c:0a1c | 0x1325 | 69 | 0x174F | ECL PRINT/PRINTCLR handler | CHANGED-minor | W | TextWindow.Left, ClientPlayer.Print, EclVm.Execute | small variant | 65 → 69 instructions (+4 / −0) | W | EclVm.Execute Print/PrintClr (EclMemory.TextWindowCleared, DS:8B80) -> ClientPlayer.Print — ECL PRINT / PRINTCLR handler |
| tpov_003c:0ab8 | 0x13C1 | 28 | 0x17E5 | ECL RETURN handler | CHANGED-minor | W | — | small variant | 25 → 28 instructions (+3 / −0), calls +1 | W | EclVm.Execute Return, profile ReturnOnEmptyStack.Exits (EclProfiles, RETURN OVR 0x13C1 -> EXIT) — ECL RETURN: pop GOSUB; empty stack runs EXIT |
| tpov_003c:0b0c | 0x1415 | 40 | 0x1833 | ECL CMPAND handler | SAME | W | EclVm.Execute | reuse | data / strings moved (3) | W | PoR port (same code) |
| tpov_003c:0b71 | 0x147A | 41 | 0x1898 | ECL IFEQ/IFNE/IFLT/IFGT/IFLE/IFGE handler | SAME | W | Carrying, EclVm | reuse | data / strings moved (8) | W | PoR port (same code) |
| tpov_003c:0be7 | 0x14F0 | 33 | 0x1917 | ECL NEWECL handler | CHANGED-logic `low` | W | EclVm.Execute | variant | 59 → 33 instructions (+8 / −34), calls +1 −6 | W | EclVm.Execute NewEcl ($4BF2 = running id before the fetch, EclVm.cs:800) + golden traces — ECL NEWECL: $4BF2 = running id, new id = low byte, load and init |
| tpov_003c:0c41 | 0x154A | 131 | 0x19BA | ECL LOADFILES/LOADPIECES handler | CHANGED-logic | W | WallSetCache, WallSetCache.Emptied, EclVm.DoLoadFiles | variant | 129 → 131 instructions (+11 / −9), 5 new branches, calls +3 (1 to Curse-only routines) −3 | W | EclMemory.EntryLayoutDue, EclMemory.PiecesLoadedInLoop, EclVm.DoLoadFilesCotab; test |
| tpov_003c:0dd0 | 0x16D9 | 43 | 0x1B35 | ECL AND/OR handler | SAME | W | EclVm.Execute | reuse | data / strings moved (3) | W | PoR port (same code) |
| tpov_003c:0e3f | 0x1748 | 35 | 0x1BA4 | ECL GETTABLE handler | SAME | W | EclVm.Execute | reuse | data / strings moved (4) | W | PoR port (same code) |
| tpov_003c:0e9d | 0x17A6 | 29 | 0x1C02 | ECL SAVETABLE handler | SAME | W | EclVm.Execute | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_003c:0ee9 | 0x17F2 | 151 | 0x1C4E | ECL VMENU handler | CHANGED-minor | W | ChoiceRequest.ListRow, ClientPlayer.VerticalMenu, EclVm.Execute | small variant | 149 → 151 instructions (+2 / −0) | W | EclVm.Execute VMenu -> ClientPlayer.VerticalMenu (count = operand 3) — ECL VMENU handler |
| tpov_003c:10b4 | 0x19BD | 161 | 0x1E17 | ECL HMENU handler | CHANGED-layout | W | PorTextCatalog.Overlay, ClientPlayer.OneWordSwap, EclVm.Execute | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_003c:1240 | 0x1B49 | 36 | 0x1FA3 | ECL CLRMON handler | SAME | W | — | reuse | data / strings moved (12) | W | PoR port (same code) |
| tpov_003c:12a9 | 0x1BB2 | 124 | 0x200C | ECL PARTYSTR handler | CHANGED-logic med | W | EclVm.PartyStrength | variant | 100 → 124 instructions (+25 / −1), calls +2 (2 to Curse-only routines) | W | EclVm.CotabPartyStrength; oracle + test |
| tpov_003c:13f6 | 0x1CFF | 32 | 0x211D | CHKPARTY helper: writes a VM cell (0x814A) | SAME | W | PartyMenuFlow, AmigaView | reuse |  | W | PoR port (same code) |
| tpov_003c:1454 | 0x1D5D | 199 | 0x217B | ECL CHKPARTY handler | CHANGED-logic med | W | EclVm, EclPartyRules, EclPartyRules.CheckParty | variant | 177 → 199 instructions (+36 / −14), 2 new branches, calls +1 | W | EclPartyRules.CotabCheckOffset, EclVm |
| tpov_003c:167e | 0x1F87 | 55 | 0x236F | ECL PSURPRISE handler | CHANGED-layout | W | OutsideEffectMessages.Cut40 | reuse + Curse layout | same code, 4 record field offsets | W | EclVm |
| tpov_003c:171e | 0x2027 | 84 | 0x240F | ECL SURPRISE handler | CHANGED-constants | W | EclVm.Execute | small variant | same code, 1 constant | W | EclVm.Execute Surprise (result written to $02CB and lost, EclVm.cs:963) — ECL SURPRISE: two 1d6 rolls, result lost |
| tpov_003c:17e4 | 0x20ED | 203 | 0x24E1 | ECL COMBAT handler | CHANGED-logic `low` | W | EncounterHost.Combat, IEncounterUi.ICombatRunner | variant | 121 → 203 instructions (+130 / −48), 32 new branches, calls +45 (19 to Curse-only routines) −8 | W | ClientAudio.OverlayLoadBegin, EclAreaLoopRules.CombatEndGameModes, EclProfiles; test |
| tpov_003c:1ae5 | 0x23EE | 57 | 0x263E | ECL ONGOTO/ONGOSUB handler | SAME | W | CombatChooser.Flight, EclVm.Execute, EclVm.LoadVariadic | reuse | data / strings moved (5) | W | PoR port (same code) |
| tpov_003c:1b9d | 0x24A6 | 389 | 0x26F6 | ECL TREASURE handler | CHANGED-logic | W | CombatChooser.Flight | variant | 405 → 389 instructions (+6 / −22), 2 new branches | W | EncounterHost.Treasure -> EncounterRules.RandomItemTypeCotab (48/49 -> 59, 61-85 -> 61, 86-92 -> 62, 93-98 d15 71/84/79, 99-100 -> 59) + EncounterHostTests (s150) — ECL TREASURE: 7 coin values set, ITEM<d> block list or n random items |
| tpov_003c:1f76 | 0x287F | 78 | 0x2AF7 | ECL ROB handler | CHANGED-constants | W | CombatChooser.Flight, EclVm, EclPartyRules | small variant | same code, 4 record field offsets, 1 constant | W | EclPartyRules.Rob, EclVm |
| tpov_003c:20bd | 0x29C6 | 642 | 0x2C3E | ECL ENCMENU handler | CHANGED-logic | W | EclVm, IEclHost | variant | 628 → 642 instructions (+23 / −9), 3 new branches, calls +1 −1 | W | EncounterHost.EncounterMenu -> EncounterRules.CotabMenuLook (close-up animation only in 3D and not over PIC 80; the distance text not cleared outdoors) + CotabEncounterMenuTests, ecl-compare 0 diverged (s150, cotab-ecl.md ENCMENU); seen in DOSBox-X s151: golden traces encmenu (3D) and encmenu_overland (the text over the window, ClientPlayer.EncounterText + CotabEncounterTextTests cell for cell) — ECL ENCMENU: the encounter menu by distance, reaction per choice, result stored |
| tpov_003c:27b7 | 0x30C0 | 66 | 0x3311 | ECL PARLEY handler | SAME | W | — | reuse | data / strings moved (3) | W | PoR port (same code) |
| tpov_003c:2856 | 0x315F | 61 | 0x33B0 | ECL FINDITEM handler | CHANGED-layout | W | EclVm.Execute | reuse + Curse layout | same code, 4 record field offsets | W | PoR port (same code) |
| tpov_003c:290b | 0x3214 | 6 | 0x3465 | ECL DELAY handler | SAME med | W | — | reuse | data / strings moved (1) | W | ClientPlayer |
| tpov_003c:2958 | 0x3261 | 305 | 0x34BB | ECL DAMAGE handler | CHANGED-logic med | W | Calls.KeyDamagePen, ClientPlayer.PartyDestroyed, EclVm | variant | 296 → 305 instructions (+28 / −19), 3 new branches, calls +4 (1 to Curse-only routines) −2 | W | EclPartyRules |
| tpov_003c:2cb6 | 0x35BF | 11 | 0x37E8 | ECL SPRITEOFF handler | CHANGED-minor med | W | PorTextCatalog.Image, MemberPick, RestUi.PickTarget | small variant | 10 → 11 instructions (+1 / −0) | W | EncounterHost.SpriteOff (sprite shown: redraw, SpriteShown / PictureShown cleared); RestoreView for tpov_010d:00ba (the view redraw: sky / ground colours via tpov_0116:07a5, then tpov_0116:0820; read s151) — ECL SPRITEOFF handler |
| tpov_003c:2cda | 0x35E3 | 22 | 0x3807 | ECL CLOCK handler | CHANGED-logic med | W | EclVm | variant | 18 → 22 instructions (+6 / −2), calls +1 | W | IEclHost, AreaHost.AdvanceClock; test |
| tpov_003c:2d0f | 0x3618 | 13 | 0x3831 | ECL PRINTRET handler | SAME | W | TextWindow.NewLine, IEclHost | reuse | data / strings moved (7) | W | PoR port (same code) |
| tpov_003c:2d38 | 0x3641 | 22 | 0x385A | ECL CLEARBOX handler | CHANGED-logic `low` | W | ClientPlayer.ClearBox, IEclHost | variant | 15 → 22 instructions (+12 / −5), calls +5 −1 | W | ClientPlayer.ClearBoxCotab, ClientPlayer, ExploreScreen; test |
| tpov_003c:2d7f | 0x3688 | 36 | 0x3879 | ECL WHO handler | SAME | W | ClientPlayer.PickCharacter, EclVm, IEclHost.NoCharacter | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_003c:2dca | 0x36D3 | 36 | 0x38C4 | ECL ADDNPC handler | CHANGED-logic | W | EclVm.DoAddNpc | variant | 43 → 36 instructions (+0 / −7), calls +1 (1 to Curse-only routines) −1 | W | EclVm.DoAddNpcCotab |
| tpov_003c:2e33 | 0x373C | 83 | 0x3949 | ECL SPELL handler | CHANGED-logic med | W | EclVm, EclPartyRules, EclPartyRules.Spell | variant | 74 → 83 instructions (+18 / −9), 4 new branches | W | EclPartyRules.CotabSpell, EclVm |
| tpov_003c:2f23 | 0x382C | 124 | 0x3A15 | ECL CALL handler | CHANGED-logic med | W | EncounterHost.AfterCombatStep, EclProfiles.Por13 | variant | 88 → 124 instructions (+37 / −1), 2 new branches, calls +4 | W | ClientPlayer, PictureAnimation.CallStep; test |
| tpov_003c:3094 | 0x399D | 24 | 0x3B19 | see `camp.md` The camp: rest, magic, save and alter (Pool of Radiance, DOS v1.3) | CHANGED-minor | W | AreaCommand, AreaLoop.Encamp, EclVm.ProgramCamp | small variant | 22 → 24 instructions (+2 / −0), calls +1 (1 to Curse-only routines) | W | ClientPlayer, EclVm.RunCampCommand, EclVm; test |
| tpov_003c:30fe | 0x3A07 | 103 | 0x3B56 | ECL PROGRAM handler | CHANGED-logic `low` | W | ClientPlayer.ProgramCamp, EclVm, IEclHost | variant | 40 → 103 instructions (+63 / −0), 5 new branches, calls +9 (3 to Curse-only routines) −1 | W | EclVm, EclVm.LeaveArea, EclVm.GameEnded; test |
| tpov_003c:323f | 0x3B48 | 20 | 0x3BC3 | ECL PROTECT handler | CHANGED-logic `low` | W | ClientPlayer.DrawGlyphs, EclVm, IEclHost | variant | 64 → 20 instructions (+0 / −44), calls +2 (1 to Curse-only routines) −3 | W | EclVm, IEclHost |
| tpov_003c:3271 | 0x3B7A | 19 | — |  | NEW |  |  | new port | called by the ECL dispatcher: a Curse-only opcode handler | W | EclVm.DoDump (opcode 3E DUMP, cotab-ecl.md table) + CotabProfileTests — ECL DUMP: current member leaves the party, new current selected, list redrawn |
| tpov_003c:32a5 | 0x3BAE | 34 | — |  | NEW |  |  | new port | called by the ECL dispatcher: a Curse-only opcode handler | W | EclVm.Execute FindSpecial (opcode 3F, EclCharacter.HasEffect) + CotabProfileTests — ECL FIND SPECIAL: flags cleared; equal if current member has effect v |
| tpov_003c:32f9 | 0x3C02 | 56 | — |  | NEW |  |  | new port | called by the ECL dispatcher: a Curse-only opcode handler | W | EclVm; test |
| tpov_003c:33a2 | 0x3CAB | 288 | 0x3C73 | ECL opcode dispatcher (compare chain on DS:6F7F) | CHANGED-logic | W | EffectHandlers.Holds, PorOverland | variant | 273 → 288 instructions (+15 / −0), 3 new branches, calls +3 (3 to Curse-only routines) | W | test |
| tpov_003c:3607 | 0x3F10 | 39 | 0x3EB7 | ECL run loop | CHANGED-logic med | W | AreaLoop.Encamp, EncounterHost.Vm, EclVm.RunVector | variant | 22 → 39 instructions (+17 / −0), 1 new branch, calls +3 (1 to Curse-only routines) | W | EclVm.RunCampCommand, EclVm.LeaveArea; test |
| tpov_003c:3677 | 0x3F80 | 69 | 0x3EFA | after a script switch: vector 4, then 0 and 1 | CHANGED-logic `low` | W | AreaLoop.Run, AreaLoop.Execute, AreaLoop.Encamp | variant | 107 → 69 instructions (+19 / −57), 2 new branches, calls +1 −3 | W | ClientPlayer.ViewHeld, EclVm, EclVm.RunCampCommand; test |
| tpov_003c:3758 | 0x4061 | 206 | 0x403E | area loop (vectors 0/1, steps, party-defeated exit) | CHANGED-logic med | W | PorGame.LoadInHall, PorGame.RunLoadedEntry, PorGame.NewGameScript | variant | 164 → 206 instructions (+55 / −13), 10 new branches, calls +4 (1 to Curse-only routines) | W | EclMemory.EntryLayoutDue, EclMemory.PiecesLoadedInLoop, EclVm.RunAreaEntry; test |
| tpov_003c:3a05 | 0x430E | 4 | 0x424E | empty routine (unit init or empty handler) | SAME `low` | W | EclVm, EclOpcodes | reuse |  | W | PoR port (same code) |

#### Unit tpov_003f, segment 1bd6, GAME.OVR 0x46D5–0x4B1C: Curse only (3 routines: SAME 0, CHANGED 0, NEW 3)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_003f:0000 | 0x46D5 | 5 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_003f:0118 | 0x47ED | 360 | — |  | NEW |  |  | new port | called by the ECL PROTECT handler and the main program: copy protection | W | EclOpcodes, EclVm.NewGameAlternate, EclVm |
| tpov_003f:0443 | 0x4B18 | 4 | — |  | NEW |  |  | new port |  | N | empty routine (unit init of the code-wheel unit, copy protection; called at root:010b) — empty unit init |

#### Unit tpov_0042, segment 1c1b, GAME.OVR 0x4B73–0x5B96: shops, temple, training (13 routines: SAME 2, CHANGED 10, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0042:0000 | 0x4B73 | 13 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_0042:0045 | 0x4BB8 | 42 | 0x458A | see `shop-format.md` Temple | SAME | W | VenueScreens.HealList, VenueScreens.Heal, TempleRules | reuse | data / strings moved (3); s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | PoR port (same code) |
| tpov_0042:00f1 | 0x4C64 | 139 | 0x4636 | see `shop-format.md` Price checks | CHANGED-minor | W | VenueScreens.HealList, VenueScreens.PayColours, Payer.Pay | small variant | 137 → 139 instructions (+2 / −0); s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | CotabVenues.Pay |
| tpov_0042:027e | 0x4DF1 | 53 | 0x47C0 | temple cure blindness: 33 removed through 0x2AF10 | CHANGED-layout | W | TempleRules.Apply | reuse + Curse layout | same code, 1 text; s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | VenueScreens.CotabHeal, CotabVenues.Run; oracle |
| tpov_0042:0322 | 0x4E95 | 75 | 0x4864 | temple cure 1: six effects (DS:0114) removed through 0x2AF10 under the lock DS:681F | CHANGED-constants | W | TempleRules.CureDisease | small variant | same code, 2 array base not in the data maps, 1 text; s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | CotabVenues.Run Cure.Disease (lock DS:6FB6) + CotabVenueProgramTests (cotab-shops.md 4) — temple cure disease: six effects removed under the lock |
| tpov_0042:043b | 0x4FAE | 192 | 0x4978 | temple cures 2–4: heal 1d8 / 2d8+1 / 3d8+3 through 0x2C647 (flag 0; handler 0x4E revives) | CHANGED-logic med | W | TempleRules.Apply, EffectHandlers.RestoreHitPoints | variant | 103 → 192 instructions (+89 / −0), 3 new branches, calls +9 (2 to Curse-only routines); s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | CotabVenues.Run CureLight.. / Heal (Curse heal 23d5, new row 5) + CotabVenueProgramTests — temple wound cures 1d8 / 2d8+1 / 3d8+3 and Heal through the heal routine |
| tpov_0042:0636 | 0x51A9 | 175 | 0x4A87 | temple raise dead: 32 and 55 removed through 0x2AF10 under DS:681F, HP / Con / max-HP rule (max HP fixed s61: the hall's Con bonus difference per level) | CHANGED-logic | W | TempleRules.RaiseDead | variant | 170 → 175 instructions (+6 / −1), 1 new branch; s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | CotabVenues raise dead (Con / max-HP rule, s105/s61 fixes) + CotabVenueProgramTests — temple raise dead: effects removed, HP 1, Con -1, max HP rule |
| tpov_0042:088b | 0x53FE | 77 | 0x4CC8 | temple cure poison: 55, 22, 15 removed through 0x2AF10 under DS:681F (s51 decision: every record, lock held throughout; handler 22's lock clearing and kill fixed) | CHANGED-layout | W | TempleRules.CurePoison | reuse + Curse layout | same code, 1 text; s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | PoR port (same code) |
| tpov_0042:0974 | 0x54E7 | 72 | 0x4DB1 | temple remove curse (DS:6C95 := member, spell routine 0x29558) | CHANGED-layout | W | TempleRules.RemoveCurse | reuse + Curse layout | same code, 2 record field offsets, 1 text; s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | PoR port (same code) |
| tpov_0042:0a62 | 0x55D5 | 46 | 0x4E9F | temple stone to flesh | CHANGED-layout | W | TempleRules.Apply | reuse + Curse layout | same code, 5 record field offsets, 1 text; s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | PoR port (same code) |
| tpov_0042:0b11 | 0x5684 | 220 | 0x4F4E | temple heal list | CHANGED-logic med | W | PorProgram.TempleNames, SpellPageLayout.WholeTitle, VenueScreens.Temple | variant | 278 → 220 instructions (+9 / −67), 2 new branches, calls +2 (1 to Curse-only routines) −7; s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | VenueScreens, CotabVenues, CotabTextCatalog.TempleKey; oracle |
| tpov_0042:0dd9 | 0x594C | 250 | 0x5280 | temple | CHANGED-logic | W | VenueScreens, VenueScreens.PriceField, EncounterHost.Combat, MoneyScreens.StayForMoney (s48: the go-back question no longer clears the priest's message) | variant | 239 → 250 instructions (+11 / −0), 1 new branch; s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | oracle |
| tpov_0042:101f | 0x5B92 | 4 | 0x54A9 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_0045, segment 1d1e, GAME.OVR 0x5C7D–0x75F4: combat (13 routines: SAME 3, CHANGED 9, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0045:0000 | 0x5C7D | 14 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_0045:0037 | 0x5CB4 | 276 | 0x557E | after combat: experience share | CHANGED-logic | W | AfterCombat.Share | variant | 289 → 276 instructions (+4 / −17), 1 new branch, calls −1 | W | AfterCombat.ShareCotab, EncounterState.CotabLastShare |
| tpov_0045:036a | 0x5FE7 | 165 | 0x58D3 | after combat: award | CHANGED-logic med | W | CombatRules.ExperienceFor, CombatRules.AwardExperience | variant | 126 → 165 instructions (+39 / −0), 7 new branches, calls +2 | W | AfterCombat.ExperienceForCotab, AfterCombat.AwardCotab |
| tpov_0045:0556 | 0x61D3 | 343 | 0x5A47 | see `start-menu.md` After combat | CHANGED-logic med | W | ClientPlayer.KeepsCombatRow24, EncounterHost.Vm, AfterCombat | variant | 262 → 343 instructions (+90 / −9), 13 new branches, calls +1 | W | AfterCombat.ResultsCotab |
| tpov_0045:0abc | 0x6739 | 249 | 0x5E94 | see `combat-format.md` After combat | CHANGED-logic med | W | VenueScreens, VenueScreens.MemberMessage, VenueScreens.Loot | variant | 216 → 249 instructions (+59 / −26), 6 new branches, calls +3 (1 to Curse-only routines) −2 | W | VenueScreens, AfterCombat.CotabSummary, AfterCombatOutcome.Summary; oracle + test |
| tpov_0045:0d2b | 0x69A8 | 90 | 0x6092 | see `combat-format.md` After combat | CHANGED-logic med | W | VenueScreens.ItemPage, RestUi.LootDetect, TakeSteps.TakeItems | variant | 109 → 90 instructions (+0 / −19), calls +1 (1 to Curse-only routines) −2 | W | VenueScreens.CotabItemPageFirstRow; test |
| tpov_0045:0dfc | 0x6A79 | 100 | 0x6184 | see `combat-format.md` After combat | SAME | W | VenueScreens.TakeItems, LootRules.ExtendedKey, TakeSteps.Items | reuse | data / strings moved (8) | W | PoR port (same code) |
| tpov_0045:0f2e | 0x6BAB | 98 | 0x62B6 | see `combat-format.md` Loot menu | SAME | W | PorTextCatalog, VenueScreens.LootTake, LootRules.ExtendedKey | reuse | data / strings moved (4) | W | PoR port (same code) |
| tpov_0045:10c3 | 0x6D40 | 310 | 0x644B | loot menu (View, Take, Pool, Share, Detect, Exit; D casts 0x27C38) | CHANGED-logic | W | LootRules, LootRules.ExtendedKey (s51 decision: Del / Shift-F1 / Shift-F3 as the program, F10 only with Detect on the line), VenueScreens.LootMenu, CampScreens.LootDetect | variant | 297 → 310 instructions (+13 / −0), 2 new branches | W | LootRules.DetectSpell; oracle + test |
| tpov_0045:13c7 | 0x7044 | 78 | 0x672A | after combat: removal of the monsters | CHANGED-minor | W | ClientPlayer.KeepsCombatRow24, ClientPlayer.Trade, EncounterState.Monsters | small variant | 77 → 78 instructions (+1 / −0) | W | AfterCombat.CleanupCotab |
| tpov_0045:150e | 0x718B | 223 | 0x6866 | see `combat-format.md` After combat | CHANGED-logic med | W | VenueScreens.MemberMessage, ClientPlayer.Trade, OverlandRecovery.Recolour | variant | 188 → 223 instructions (+52 / −17), 5 new branches, calls +7 (1 to Curse-only routines) −1 | W | Msg, VenueScreens, CotabTextCatalog; oracle + test |
| tpov_0045:17a2 | 0x741F | 159 | 0x6AA5 | after combat | CHANGED-logic med | W | ClientPlayer.KeepsCombatRow24, Draw, EncounterHost.Combat | variant | 123 → 159 instructions (+57 / −21), 6 new branches, calls +3 (1 to Curse-only routines) −2 | W | ClientPlayer, AfterCombat.FinishCotab, CotabFlags.RunCotab; oracle + test |
| tpov_0045:1973 | 0x75F0 | 4 | 0x6BEF | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_0048, segment 1eb6, GAME.OVR 0x76FB–0x805D: shops, temple, training (6 routines: SAME 1, CHANGED 4, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0048:0000 | 0x76FB | 10 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_0048:004e | 0x7749 | 318 | 0x6D04 | see `por-art-formats.md` Amiga program reads (s19; hunks numbered from 0 in file order) | CHANGED-logic med | W | TradeContext.StoredItemName, VenueScreens.Buy, VenueScreens.ItemPage | variant | 212 → 318 instructions (+129 / −23), 7 new branches, calls +7 −2; s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | VenueScreens.CotabItemPageFirstRow, CotabVenues.ListPrice, CotabVenues.ListRow; test |
| tpov_0048:034c | 0x7A47 | 94 | 0x6F0D | see `combat-format.md` After combat | CHANGED-layout | W | VenueScreens.Buy, VenueScreens.TakeItems, TakeSteps.TakeItems | reuse + Curse layout | same code, 4 record field offsets; s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | PoR port (same code) |
| tpov_0048:0474 | 0x7B6F | 161 | 0x7035 | see `combat-format.md` Shop | CHANGED-logic med | W | TradeContext.SubRoutine, VenueScreens.Buy, ShopRules.GiveCopy | variant | 106 → 161 instructions (+56 / −1), 7 new branches, calls +1 (1 to Curse-only routines); s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | VenueScreens.CotabBuy, CotabVenues.BuyPrice, BuyResult.Buy; oracle |
| tpov_0048:06e7 | 0x7DE2 | 269 | 0x7212 | shop | CHANGED-logic | W | VenueScreens, VenueScreens.VenueWord, EncounterHost.Combat | variant | 258 → 269 instructions (+11 / −0), 1 new branch; s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | oracle |
| tpov_0048:095e | 0x8059 | 4 | 0x746C | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_004c, segment 1f4d, GAME.OVR 0x80D8–0xA42B: ECL VM (34 routines: SAME 12, CHANGED 21, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_004c:0000 | 0x80D8 | 13 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_004c:0032 | 0x810A | 119 | 0x74D3 | operand loader | CHANGED-layout | W | EclVm.NormaliseInput, EclVm.LoadVariadic | reuse + Curse layout | same code, 4 record field offsets | W | EclOpcodes; oracle |
| tpov_004c:0168 | 0x8240 | 57 | 0x7609 | see `ecl-format.md` Operand encoding | SAME | W | EclVm.NormaliseInput | reuse | data / strings moved (3) | W | EclProfiles; oracle |
| tpov_004c:01e8 | 0x82C0 | 133 | 0x7689 | script init | CHANGED-minor | W | GameClock.BackdropRule, EclVm.InitScript, EclCells.InitWrites | small variant | 135 → 133 instructions (+0 / −2) | W | EclVm, EclAreaLoopRules.InitStoresViewFlagRaw, EclProfiles; test |
| tpov_004c:036c | 0x8444 | 92 | 0x7814 | script file loader (ECL<d>) | CHANGED-logic | W | PorGame.RunNewGameEntry, TextWindow.PrintDos, ClientPlayer.ScriptChanging | variant | 89 → 92 instructions (+4 / −1), 1 new branch | W | EclProfiles, CotabSaveGame.ScriptAreaMismatches |
| tpov_004c:0442 | 0x851A | 36 | 0x78E4 | loads a character record by number (GetMem 0x1A6, LoadChar tpov_00a1:329c) and returns two 4-byte fields of it (+0x14D, +0xF2; read s151) | CHANGED-constants | W | — | small variant | same code, 4 record field offsets, 1 constant | W | EncounterHost.LoadMonster |
| tpov_004c:04b4 | 0x858C | 52 | 0x7955 | see `ecl-format.md` View distance | SAME | W | EncounterHost.ViewDistance, EncounterHost.Combat, EncounterRules.ViewDistance | reuse | data / strings moved (2) | W | test |
| tpov_004c:0543 | 0x861B | 21 | 0x79E4 | see `combat-format.md` Shop | SAME | W | ViewPictures.DrawVenuePortrait, ClientPlayer.ShowEncounter, ClientPlayer.ShowPicture | reuse | data / strings moved (3) | W | EncounterHost.DrawCotab, EncounterHost, EncounterHost.PictureCotab |
| tpov_004c:0580 | 0x8658 | 117 | 0x7A21 | encounter draw | CHANGED-logic | W | EncounterHost.Draw, IEncounterUi, EclMemory.EncounterSpriteUp | variant | 124 → 117 instructions (+7 / −14), 1 new branch, calls −1 | W | EncounterHost.DrawCotab; test |
| tpov_004c:06d7 | 0x87AF | 16 | 0x7B82 | lo/hi → word | SAME | W | DosLineInput.Ends | reuse |  | W | EclVm; oracle |
| tpov_004c:06fb | 0x87D3 | 16 | 0x7BA6 | see `ecl-format.md` Operand encoding | SAME | W | DosLineInput.Finish | reuse |  | W | PoR port (same code) |
| tpov_004c:0723 | 0x87FB | 28 | 0x7BCE | see `ecl-format.md` VM memory map | CHANGED-constants | W | DosLineInput.Finish | small variant | same code, 8 constants | W | EclProfiles |
| tpov_004c:077e | 0x8856 | 35 | 0x7C29 | position of a character record in the party list (linked list, next pointer at +0x189), 0 when not in it (read s151) | CHANGED-layout | W | — | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_004c:07e4 | 0x88BC | 292 | 0x7C8F | see `ecl-format.md` Where the scripts live | CHANGED-logic med | W | EclPartyPosition.EclMemory, EclMemory.StoreCell, EclCharacterView | variant | 233 → 292 instructions (+59 / −0), 7 new branches, calls +1 (1 to Curse-only routines) | W | EclMemory.TryRedirectReadCotab, EclCharacterView |
| tpov_004c:0b4f | 0x8C27 | 163 | 0x7F47 | see `ecl-format.md` Where the scripts live | CHANGED-constants | W | EclPartyPosition.EclMemory, EclMemory.StoreCell, EclCharacterView | small variant | same code, 17 record field offsets, 1 constant | W | EclMemory.WriteSideEffectsCotab, EclMemory.TryRedirectReadCotab, EclCharacterView |
| tpov_004c:0d52 | 0x8E2A | 157 | 0x814A | see `ecl-format.md` Other handlers read in the program (2026-11-17) | CHANGED-logic | W | IEclHost, EclMemory.SpecialWrites, EclMemory.SpecialNoOpWrites | variant | 141 → 157 instructions (+21 / −5), 5 new branches | W | EclMemory.GameMode, EclMemory, EclAreaLoopRules.ViewFlagGameModes; oracle + test |
| tpov_004c:0f16 | 0x8FEE | 125 | 0x82DF | see `ecl-format.md` VM memory map | CHANGED-layout | W | EclMemory.SpecialReads, EclMemory.Read | reuse + Curse layout | same code, 4 record field offsets | W | test |
| tpov_004c:105d | 0x9135 | 189 | 0x8426 | see `ecl-format.md` SAVE of text | CHANGED-logic | W | EclMemory.WriteText | variant | 181 → 189 instructions (+8 / −0), 4 new branches | W | EclMemory; test |
| tpov_004c:1279 | 0x9351 | 166 | 0x8626 | see `ecl-format.md` Operand encoding | CHANGED-layout | W | EclText.Slot | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_004c:1421 | 0x94F9 | 229 | 0x87CE | see `ecl-format.md` Operand encoding | CHANGED-constants | W | EclMemory.ReadText | small variant | same code, 8 record field offsets, 1 constant | W | test |
| tpov_004c:1693 | 0x976B | 98 | 0x8A40 | see `por-art-formats.md` Amiga program reads (s19; hunks numbered from 0 in file order) | SAME | W | AmigaView.TildeCase | reuse | data / strings moved (1) | W | PoR port (same code) |
| tpov_004c:17aa | 0x9882 | 100 | 0x8B57 | see `combat-format.md` After combat | SAME | W | DosKeys.MemberPick, ChoiceRequest.ExtendedKeysPickFirst, MoneyScreens.StayAtExit, Dialog.MenuHelper (s48: Return answers the lit word) | reuse | data / strings moved (3) | W | ClientPlayer.HorizontalMenu |
| tpov_004c:18ae | 0x9986 | 67 | 0x8C5B | see `ecl-format.md` Other handlers read in the program (2026-11-17) | SAME | W | ChoiceRequest.ListRow, ClientPlayer.VerticalMenu | reuse |  | W | PoR port (same code) |
| tpov_004c:193b | 0x9A13 | 86 | 0x8CE8 | see `ecl-format.md` Instructions and control flow | SAME | W | EclVm.DoCompare | reuse | data / strings moved (7) | W | PoR port (same code) |
| tpov_004c:1a11 | 0x9AE9 | 36 | 0x8DBE | see `ecl-format.md` Instructions and control flow | SAME | W | EclVm.DoCompare | reuse | data / strings moved (7) | W | PoR port (same code) |
| tpov_004c:1a77 | 0x9B4F | 47 | 0x8E24 | GOSUB push | SAME | W | — | reuse | data / strings moved (19) | W | PoR port (same code) |
| tpov_004c:1b01 | 0x9BD9 | 51 | 0x8EAE | see `combat-format.md` CALL ids (handler | CHANGED-minor | W | EncounterHost.StepForward | small variant | 50 → 51 instructions (+1 / −0) | W | EclProfiles, EncounterHost; test |
| tpov_004c:1b9a | 0x9C72 | 191 | 0x8F42 | 1 / 0) | CHANGED-constants | W | EncounterState.Duel, EncounterHost.SetUpDuel | small variant | same code, 36 record field offsets, 2 constants | W | EclProfiles, EncounterHost.SetUpDuel |
| tpov_004c:1def | 0x9EC7 | 81 | 0x9196 | the robbery: each of the seven coin / valuables words at +0xFB…+0x107 recomputed through the Turbo Pascal real-number helpers (read s151; `EclPartyRules.RobMoney`) | CHANGED-layout | W | EclVm, EclProfiles | reuse + Curse layout | same code, 14 record field offsets | W | EclPartyRules.Rob, EclPartyRules.RobMoney |
| tpov_004c:1f1c | 0x9FF4 | 62 | 0x92C3 | see `ecl-format.md` Party, damage and text-box opcodes (program read s11, 2026-11-17) | CHANGED-layout | W | EclPartyRules.Rob | reuse + Curse layout | same code, 2 record field offsets | W | EclPartyRules.Rob |
| tpov_004c:1fd2 | 0xA0AA | 137 | 0x9379 | see `ecl-format.md` Instructions and control flow | CHANGED-logic | W | EclVm.SkipNextInstruction, EclOpcodes.Por13, EclOpcodes.SkipCount | variant | 133 → 137 instructions (+6 / −2), 3 new branches | W | test |
| tpov_004c:20e5 | 0xA1BD | 74 | 0x9484 | see `ecl-format.md` Encounters (program read 2026-11-17) | CHANGED-layout | W | EncounterRules.EffectDoubleMove, EncounterRules.PartySpeed, EclCharacter.Effects | reuse + Curse layout | same code, 5 record field offsets | W | PoR port (same code) |
| tpov_004c:2200 | 0xA2D8 | 134 | 0x959F | see `ecl-format.md` Party, damage and text-box opcodes (program read s11, 2026-11-17) | CHANGED-minor | W | Calls.KeyDamagePen, Calls.DamageLinePen, PorTextCatalog.Overlay | small variant | 130 → 134 instructions (+4 / −0) | W | oracle |
| tpov_004c:234f | 0xA427 | 4 | 0x96E8 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_0057, segment 2183, GAME.OVR 0xA558–0xB8DA: combat (14 routines: SAME 2, CHANGED 11, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0057:0000 | 0xA558 | 18 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_0057:004b | 0xA5A3 | 59 | 0x9807 | fight clean-up: frees the creature list and the arena | CHANGED-logic med | N | EclMemory, EclProfile | not ported (N) | 41 → 59 instructions (+18 / −0), 1 new branch, calls +1 | — |  |
| tpov_0057:0100 | 0xA658 | 67 | 0x9881 | the fight (top level) | CHANGED-minor | W | CombatChooser.BattleBegins, EncounterHost.Combat, ICombatRunner | small variant | 66 → 67 instructions (+1 / −0) | W | EncounterHost, Fight, FightPlacement; oracle + test |
| tpov_0057:01bc | 0xA714 | 68 | 0x9938 | next creature to act | CHANGED-layout | W | CombatRules.NextCreature, EndActionsController.Fight, Fight.NextCreature | reuse + Curse layout | same code, 5 record field offsets | W | PoR port (same code) |
| tpov_0057:0281 | 0xA7D9 | 102 | 0x99FD | see `combat-format.md` Data the combat code uses | CHANGED-logic med | W | CombatChooser.TurnStarted, CombatChooser.TurnEnded, EndActionsController.Fight | variant | 78 → 102 instructions (+24 / −0), 3 new branches, calls +2 | W | CombatChooser, Fight, Fight.CotabTriggerNoSpellYet |
| tpov_0057:03ec | 0xA944 | 301 | 0x9B21 | see `combat-format.md` The fight | CHANGED-logic med | W | GameAction, CombatView.CombatChooser, CombatChooser.TurnStarted | variant | 265 → 301 instructions (+66 / −30), 12 new branches, calls +1 | W | CombatChooser.AnswerStepNorth, CombatScreen, FightCommand; oracle + test |
| tpov_0057:0788 | 0xACE0 | 200 | 0x9E6D | see `combat-format.md` Program units of the fight | CHANGED-logic | W | CombatMsg, FightCommand, IFightMenuChooser | variant | 196 → 200 instructions (+9 / −5), 2 new branches, calls +2 (1 to Curse-only routines) −1 | W | FightMenu.CotabNoMagicCell, FightMenu.CotabMenuKey |
| tpov_0057:09b3 | 0xAF0B | 112 | 0xA087 | see `combat-format.md` The fight | CHANGED-logic | W | CombatMsg, GameClock, EndOfRoundCreature | variant | 108 → 112 instructions (+6 / −2), 2 new branches | W | EffectHandlers, Fight, PorGame; test |
| tpov_0057:0b26 | 0xB07E | 357 | 0xA1E6 | see `combat-format.md` Program units of the fight | CHANGED-logic med | W | CombatPlayer, CombatChooser.ChooseMove, CombatMsg | variant | 310 → 357 instructions (+48 / −1), 6 new branches | W | FightMenu.CotabStepKey, FightMenu.MoveCotab, FightMoves.StepCotab; oracle |
| tpov_0057:0f03 | 0xB45B | 67 | 0xA54C | see `combat-format.md` Program units of the fight | CHANGED-layout | W | CombatMsg, FightMenu.AttackByMove | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_0057:1003 | 0xB55B | 173 | 0xA64C | see `combat-format.md` Program units of the fight | CHANGED-minor | W | CombatMsg, FightCommand.DoneCommand, IFightMenuChooser | small variant | 175 → 173 instructions (+0 / −2) | W | FightMenu Done/Guard/Delay/Bandage/Speed on Curse offsets (cotab-fight.md "Done, Speed, Quick"); cotab_menu_oracle.py 400 cases of :1003 — turn menu Done submenu: Guard, Delay, Quit, Bandage, Speed, Exit |
| tpov_0057:11fa | 0xB752 | 133 | 0xA8FD | see `combat-format.md` Program units of the fight | SAME | W | CombatMsg, DoneCommand.SpeedCommand, IFightMenuChooser | reuse | data / strings moved (13) | W | CotabLoadResult.Ds4FD7 |
| tpov_0057:132f | 0xB887 | 23 | 0xAA32 | see `combat-format.md` Program units of the fight | CHANGED-layout | W | FightMenu.MakeQuick | reuse + Curse layout | same code, 6 record field offsets | W | PoR port (same code) |
| tpov_0057:137e | 0xB8D6 | 4 | 0xAA81 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_005a, segment 22bc, GAME.OVR 0xBA3B–0xD60A: combat (16 routines: SAME 1, CHANGED 14, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_005a:0000 | 0xBA3B | 15 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_005a:004b | 0xBA86 | 186 | 0xABCF | see `combat-format.md` The fight | CHANGED-logic | W | CombatChooser.Attach, CombatChooser.TurnStarted, CombatMsg | variant | 183 → 186 instructions (+3 / −0), 1 new branch | W | MonsterAi; oracle |
| tpov_005a:024b | 0xBC86 | 33 | 0xADC3 | see `combat-format.md` The fight | CHANGED-logic | W | CombatMsg, CombatChooser.AiSays, AiMessage.MonsterAi | variant | 28 → 33 instructions (+5 / −0), 1 new branch | W | MonsterAi.IsClericCotab; oracle + test |
| tpov_005a:02af | 0xBCEA | 98 | 0xAE15 | see `combat-format.md` The fight | CHANGED-logic med | W | CombatMsg, CombatChooser.AiSays, AiMessage.MonsterAi | variant | 58 → 98 instructions (+42 / −2), 5 new branches, calls +1 | W | IFightSpells, FightSpells.AiSaveInfo, MonsterAi.AreaBlockedCotab; oracle |
| tpov_005a:03b1 | 0xBDEC | 97 | 0xAEAB | see `combat-format.md` The fight | CHANGED-constants | W | CombatMsg, CombatChooser.AiSays, FightSpells.FindCureTarget | small variant | same code, 3 array base not in the data maps | W | MonsterAi.DecideCast (cotab-fight.md AI table: no difference but table bases DS:37E9-37EB); trapped in cotab_ai_oracle cast cases — AI should-cast test for a spell and priority |
| tpov_005a:04aa | 0xBEE5 | 122 | 0xAFA4 | see `combat-format.md` The fight | CHANGED-constants | W | CombatMsg, CombatChooser.AiSays, FightSpells.UseItem | small variant | same code, 1 array base not in the data map, 3 record field offsets | W | MonsterAi.NoItemUseCellCotab |
| tpov_005a:060b | 0xC046 | 111 | 0xB105 | see `combat-format.md` The fight | CHANGED-constants | W | CombatMsg, CombatChooser.AiSays, FightSpells.CastAuto | small variant | same code, 4 record field offsets, 3 constants, 37 local variable offsets | W | CotabCharacterCodec.SortSlots, MonsterAi.CotabSpellsEnd, MonsterAi; oracle |
| tpov_005a:073b | 0xC176 | 249 | 0xB235 | see `combat-format.md` The fight | CHANGED-logic `low` | W | PorProgram.AiStepOffsetsBase, CombatMsg, CombatChooser.AiSays | variant | 137 → 249 instructions (+132 / −20), 14 new branches, calls +7 | W | MonsterAi.CotabCross1E, MonsterAi.CotabCross1C, MonsterAi.CanStepCotab; oracle |
| tpov_005a:09d1 | 0xC40C | 349 | 0xB3B2 | see `combat-format.md` The fight | CHANGED-logic | W | CombatMsg, CombatChooser.AiSays, AiMessage.MonsterAi | variant | 296 → 349 instructions (+58 / −5), 9 new branches, calls +3 (1 to Curse-only routines) −1 | W | CombatChooser.CotabStepFaced, CombatChooser, CombatMap.DirectionTowardCotab; oracle |
| tpov_005a:0db1 | 0xC7EC | 366 | 0xB6FC | see `combat-format.md` The fight | CHANGED-logic | W | CombatMsg, CombatChooser.AiSays, AiMessage.MonsterAi | variant | 353 → 366 instructions (+20 / −7), 2 new branches, calls +2 (1 to Curse-only routines) −1 | W | CombatChooser.CotabAiStepInstructions, CombatChooser, FightState.CotabAttacking; test |
| tpov_005a:11f7 | 0xCC32 | 31 | 0xBB0F | see `combat-format.md` The fight | CHANGED-layout | W | CombatMsg, CombatChooser.AiSays, AiMessage.MonsterAi | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_005a:1269 | 0xCCA4 | 83 | 0xBB81 | see `combat-format.md` The fight | CHANGED-layout | W | Waiting.TakeAiKey, GameAction, CombatMsg | reuse + Curse layout | same code, 7 record field offsets | W | PoR port (same code) |
| tpov_005a:137f | 0xCDBA | 154 | 0xBC97 | see `combat-format.md` The fight | CHANGED-minor | W | AiMessage.MonsterAi, MonsterAi.FinishRound, MonsterAi.CheckMorale | small variant | 154 → 154 instructions (+1 / −1) | W | MonsterAi, MonsterAi.MoraleEffectsCotab; test |
| tpov_005a:1535 | 0xCF70 | 115 | 0xBE4D | see `combat-format.md` The fight | CHANGED-constants | W | AiMessage.MonsterAi, MonsterAi.WeaponPriority | small variant | same code, 5 record field offsets, 1 constant | W | MonsterAi.WeaponPriority (MonsterAi.Cotab.cs cites :1535), PoR code on the Curse record — AI weapon worth/priority for the readying |
| tpov_005a:1673 | 0xD0AE | 449 | 0xBF8A | see `combat-format.md` The fight | CHANGED-constants | W | CombatChooser.Attach, AiMessage.MonsterAi, MonsterAi.PanelRedrawn | small variant | same code, 13 array base not in the data maps, 53 record field offsets | W | PartyMenuFlow, FightState.CotabPanelPending, MonsterAi.EquipWeaponCotab; test |
| tpov_005a:1bcb | 0xD606 | 4 | 0xC4E2 | empty routine (unit init or empty handler) | SAME `low` | W | AiMessage.MonsterAi | reuse |  | W | PoR port (same code) |

#### Unit tpov_005d, segment 2479, GAME.OVR 0xD721–0xF4D7: combat (25 routines: SAME 3, CHANGED 19, NEW 3)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_005d:0000 | 0xD721 | 17 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_005d:0046 | 0xD767 | 61 | 0xC7F2 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic | W | — | variant | 64 → 61 instructions (+3 / −6) | W | ArenaBuilder.BuildDungeonCotab cell writes; cotab_arena_oracle.py 450 cases (CotabArenaProgramTests), every cell equal — set one 3D-arena cell (bounds-checked) from square + offset |
| tpov_005d:00d3 | 0xD7F4 | 214 | 0xC5D1 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic `low` | W | CombatArena.ArenaBuilder, ArenaBuilder.SprinkleRareFeatures, ArenaBuilder.BuildWilderness | variant | 123 → 214 instructions (+130 / −39), 28 new branches, calls −1 | W | ArenaBuilder.CotabSquareFeatures, CombatMapDocument.FeatureSteps |
| tpov_005d:0306 | 0xDA27 | 49 | 0xC6FC | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | SAME | W | ArenaBuilder.WallBetween | reuse | data / strings moved (1) | W | PoR port (same code) |
| tpov_005d:0388 | 0xDAA9 | 54 | 0xC77E | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-minor | W | ArenaBuilder.WallBetween | small variant | 54 → 54 instructions (+1 / −1) | W | ArenaBuilder.WallBetween in BuildDungeonCotab (adds south wall DS:4A29); cotab_arena_oracle.py 450 cases — wall test between a square and its neighbour (N/E/S/W) |
| tpov_005d:03fc | 0xDB1D | 78 | 0xC88B | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic | W | ArenaBuilder.BuildDungeon | variant | 86 → 78 instructions (+2 / −10) | W | ArenaBuilder.BuildDungeonCotab (cites :03fc floor and west wall); cotab_arena_oracle.py 450 cases — 3D arena square: floor and west wall |
| tpov_005d:04a1 | 0xDBC2 | 73 | 0xC948 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic | W | ArenaBuilder.BuildDungeon | variant | 82 → 73 instructions (+1 / −10) | W | ArenaBuilder.BuildDungeonCotab (cites :04a1 north band); cotab_arena_oracle.py 450 cases — 3D arena square: north wall band |
| tpov_005d:051e | 0xDC3F | 196 | 0xC9E0 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic | W | ArenaBuilder.BuildDungeon, ArenaBuilder.CornerNorthWest | variant | 209 → 196 instructions (+9 / −22) | W | ArenaBuilder.BuildDungeonCotab (cites :051e north-west corner); cotab_arena_oracle.py 450 cases — 3D arena square: north-west corner |
| tpov_005d:06f6 | 0xDE17 | 185 | 0xCBE6 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic | W | ArenaBuilder.BuildDungeon, ArenaBuilder.CornerNorthEast | variant | 196 → 185 instructions (+11 / −22) | W | ArenaBuilder.CornerNorthEast |
| tpov_005d:08cd | 0xDFEE | 89 | 0xCDE1 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic med | W | CombatArena, CombatArena.ArenaBuilder, ArenaBuilder.BuildDungeon | variant | 71 → 89 instructions (+31 / −13), 2 new branches, calls +2 | W | ArenaBuilder.BuildDungeonCotab; oracle + test |
| tpov_005d:0991 | 0xE0B2 | 12 | — |  | NEW |  |  | new port |  | W | CombatTables.WildClassOf, CombatMapDocument.WildernessClasses |
| tpov_005d:09ac | 0xE0CD | 35 | 0xD168 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic `low` | W | — | variant | 29 → 35 instructions (+19 / −13), 3 new branches | W | ArenaBuilder.CotabRiver ford (0x40 / 0x41, CombatArena.Cotab.cs cites :09ac); cotab_arena_oracle.py — wilderness river ford: two cells |
| tpov_005d:0a00 | 0xE121 | 116 | 0xD1AF | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic med | W | ArenaBuilder.BuildWilderness, ArenaBuilder.PlaceRiver | variant | 138 → 116 instructions (+25 / −47), 4 new branches, calls +3 (2 to Curse-only routines) −4 | W | ArenaBuilder.CotabRiver (cites :0a00); cotab_arena_oracle.py 450 cases — wilderness river by class bits, 1d20 fords |
| tpov_005d:0b0b | 0xE22C | 171 | 0xD2E4 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic med | W | ArenaBuilder.BuildWilderness, ArenaBuilder.PlaceTrees | variant | 163 → 171 instructions (+49 / −41), 4 new branches, calls +6 (5 to Curse-only routines) −6 | W | ArenaBuilder.CotabTrees (cites :0b0b); cotab_arena_oracle.py 450 cases — wilderness trees by class density |
| tpov_005d:0ca2 | 0xE3C3 | 182 | 0xD46F | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic med | W | ArenaBuilder.BuildWilderness, ArenaBuilder.ScatterFeatures | variant | 323 → 182 instructions (+2 / −143), 1 new branch, calls −6 | W | ArenaBuilder.CotabFeature (cites :0ca2); cotab_arena_oracle.py 450 cases — one wilderness cell: feature kind by 1d100 odds |
| tpov_005d:0e4a | 0xE56B | 183 | — |  | NEW |  |  | new port |  | W | ArenaBuilder.CotabFeatures (cites :0e4a); cotab_arena_oracle.py 450 cases — wilderness features: score from class, per tile-22 cell |
| tpov_005d:0fc8 | 0xE6E9 | 30 | 0xD785 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic med | W | CombatArena, CombatArena.ArenaBuilder, ArenaBuilder.BuildWilderness | variant | 46 → 30 instructions (+2 / −18), calls +1 (1 to Curse-only routines) −2 | W | ArenaBuilder.BuildWildernessCotab, CombatMapOffsets.Cotab13; oracle + test |
| tpov_005d:1030 | 0xE751 | 71 | 0xD815 | see `combat-menu.md` Ground, program read (P, s26). | CHANGED-logic | W | CombatArt.Ground, FightStartArea.FightPlacement, FightPlacement.Start | variant | 63 → 71 instructions (+12 / −4), 2 new branches | W | ClientPlayer, EffectHandlers.CotabArenaNil, FightPlacement; oracle + test |
| tpov_005d:10e0 | 0xE801 | 91 | 0xD8B2 | see `combat-format.md` Data the combat code uses | CHANGED-minor | W | EncounterState.NotParty, EncounterHost.StartFight, AfterCombat.NotParty | small variant | 91 → 91 instructions (+1 / −1) | W | EncounterHost |
| tpov_005d:1202 | 0xE923 | 18 | 0xD9D4 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | SAME | W | TeamGrid.FullyOff | reuse |  | W | PoR port (same code) |
| tpov_005d:1233 | 0xE954 | 144 | 0xDA05 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic | W | FightPlacement.InitRecords, TeamGrid.TryPlaceAt | variant | 138 → 144 instructions (+6 / −0) | W | FightPlacement.InitRecords / TeamGrid.TryPlaceAt; only diff the probe :0d04's two extra out-args, unused here (cotab-fight.md) — try to place a creature on a placement square |
| tpov_005d:1380 | 0xEAA1 | 470 | 0xDB48 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-logic | W | FightPlacement.InitRecords, TeamGrid.FindPlacement | variant | 470 → 470 instructions (+8 / −8), 2 new branches | W | FightPlacement |
| tpov_005d:17fe | 0xEF1F | 392 | 0xDFC6 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-minor | W | Waiting.Discard, FightKit.Create, FightStartArea.FightPlacement | small variant | 392 → 392 instructions (+1 / −1) | W | test |
| tpov_005d:1c3b | 0xF35C | 130 | 0xE402 | see `combat-format.md` The fight | CHANGED-logic | W | PorTextCatalog, Waiting.Discard, CombatChooser.BattleBegins | variant | 118 → 130 instructions (+17 / −5), calls +2 | W | CombatChooser.MessageUnit, CombatChooser, CotabPictures.FreeForFight; test |
| tpov_005d:1db2 | 0xF4D3 | 4 | 0xE55E | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_0060, segment 2655, GAME.OVR 0xF568–0xFE58: start-up & core (4 routines: SAME 1, CHANGED 1, NEW 2)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0060:0000 | 0xF568 | 12 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_0060:0054 | 0xF5BC | 644 | 0xE600 | game start-up: VM zones, start values, tables | CHANGED-logic med | W | PorGame.NewGameScript, PorGame.NewGameState, PorViewArt.Load | variant | 585 → 644 instructions (+133 / −74), 2 new branches, calls +5 (1 to Curse-only routines) −8 | W | CotabProgram.BaseItems, Program.cs, EclMemory.CotabPicturesOn; test |
| tpov_0060:06e5 | 0xFC4D | 164 | — |  | NEW |  |  | new port |  | W | Program.cs, ExploreScreen.CotabMenu, AreaLoop.LastVmCommand |
| tpov_0060:08ec | 0xFE54 | 4 | 0xEBE8 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_0064, segment 26e5, GAME.OVR 0xFEE7–0x130D7: spells & effects (132 routines: SAME 28, CHANGED 76, NEW 28)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0064:0000 | 0xFEE7 | 8 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_0064:0019 | 0xFF00 | 11 | 0xEC5B | CS:1C8D of unit | SAME med | W | PorTextCatalog, EffectHandlers.More, EffectHandlers.Holds | reuse | data / strings moved (3) | W | PoR port (same code) |
| tpov_0064:0038 | 0xFF1F | 22 | 0xEC7A | see `spells-effects.md` Data-segment cells | SAME | W | EffectHandlers.AddEffectIfNoLock, Cure.CureDisease | reuse | data / strings moved (1) | W | PoR port (same code) |
| tpov_0064:0071 | 0xFF58 | 9 | 0xFF9A | effect handlers 31, 51, 52, 53 | SAME | W | EffectHandlers.CallHandler, EffectHandlers.TerrainCheck | reuse |  | W | EffectHandlers, EffectHandlers.CotabConfusion |
| tpov_0064:0087 | 0xFF6E | 6 | 0xF861 | effect handler 35 | SAME med | W | EffectHandlers.CallHandler | reuse | data / strings moved (2) | W | EffectHandlers |
| tpov_0064:0096 | 0xFF7D | 6 | 0xED68 | effect handler 1 | SAME med | W | EffectHandlers.CallHandler | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_0064:00a6 | 0xFF8D | 10 | 0xED78 | effect handler 2 | SAME med | W | EffectHandlers.CallHandler | reuse | data / strings moved (4) | W | PoR port (same code) |
| tpov_0064:00dc | 0xFFC3 | 49 | — |  | NEW |  |  | new port |  | W | EffectHandlers, EffectHandlers.CotabSnakes; oracle |
| tpov_0064:015f | 0x10046 | 10 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:017a | 0x10061 | 34 | 0xEE1E | effect handler 6 | CHANGED-layout | W | EffectHandlers.CallHandler | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_0064:01df | 0x100C6 | 20 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:0224 | 0x1010B | 15 | 0xEFD2 | effect handlers 8, 45 | CHANGED-layout | W | EffectHandlers.CallHandler | reuse + Curse layout | same code, 3 record field offsets | W | PoR port (same code) |
| tpov_0064:0259 | 0x10140 | 15 | 0xF007 | effect handlers 9, 46 | CHANGED-layout | W | EffectHandlers.CallHandler | reuse + Curse layout | same code, 3 record field offsets | W | PoR port (same code) |
| tpov_0064:028e | 0x10175 | 13 | 0xF03C | effect handler 10 | SAME | W | EffectHandlers.CallHandler | reuse | data / strings moved (4) | W | PoR port (same code) |
| tpov_0064:02ad | 0x10194 | 59 | 0xF05B | effect handler 11 | CHANGED-layout | W | CombatScreen.Icon, EffectHandlers.CallHandler, EffectHandlers.Charm | reuse + Curse layout | same code, 9 record field offsets | W | PoR port (same code) |
| tpov_0064:0367 | 0x1024E | 4 | 0xF231 | effect handler 14 | CHANGED-minor med | W | EffectHandlers.CallHandler | small variant | 8 → 4 instructions (+0 / −4) | W | EffectHandlers.CotabTable ids 0x0C / 0x26 empty; cotab_handler_oracle.py (CotabHandlerTableTests) — empty effect handler (enter, return) |
| tpov_0064:0379 | 0x10260 | 24 | — |  | NEW |  |  | new port |  | W | EffectHandlers; oracle |
| tpov_0064:03b5 | 0x1029C | 4 | 0xFFB0 | effect handler 54; empty routine (unit init or empty handler) | SAME | W | — | reuse |  | W | PoR port (same code) |
| tpov_0064:03bc | 0x102A3 | 35 | 0xF246 | effect handler 15 | CHANGED-layout | W | EffectHandlers.CallHandler, EffectEvent, Cure.CurePoison | reuse + Curse layout | same code, 1 record field offset, 1 text | W | PoR port (same code) |
| tpov_0064:0418 | 0x102FF | 4 | 0xF2A2 | effect handler 16; empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |
| tpov_0064:041f | 0x10306 | 13 | 0xF2A9 | effect handler 17 | CHANGED-layout | W | EffectHandlers.CallHandler | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_0064:044a | 0x10331 | 18 | 0xF2D4 | effect handler 18 | CHANGED-logic `low` | W | EffectHandlers.CallHandler | variant | 37 → 18 instructions (+4 / −23), 1 new branch, calls −1 | W | EffectHandlers.CotabOtherFlagAttack, EffectHandlers |
| tpov_0064:0480 | 0x10367 | 15 | 0xF33F | effect handler 20 | CHANGED-logic | W | EffectHandlers.CallHandler | variant | 13 → 15 instructions (+2 / −0), 1 new branch | W | EffectHandlers |
| tpov_0064:04b1 | 0x10398 | 30 | 0xF36A | effect handler 21 | CHANGED-layout | W | EffectHandlers.CallHandler | reuse + Curse layout | same code, 3 record field offsets | W | PoR port (same code) |
| tpov_0064:0517 | 0x103FE | 39 | 0xF3D0 | effect handler 22 | CHANGED-minor | W | EffectHandlers.CallHandler, Cure.CurePoison | small variant | 40 → 39 instructions (+0 / −1) | W | EffectHandlers.CallHandler / Cure.CurePoison via CotabTable id 0x16; cotab_handler_oracle.py — effect handler 0x16 (PoR 22) |
| tpov_0064:0583 | 0x1046A | 106 | 0xF43B | effect handler 23 | CHANGED-minor | W | EffectHandlers.CallHandler, EffectHandlers.SpiritualHammer | small variant | 103 → 106 instructions (+3 / −0), calls +1 | W | EffectHandlers, EffectHandlers.CotabHammerAsProgram |
| tpov_0064:06c6 | 0x105AD | 20 | 0xF573 | effect handler 25 | CHANGED-logic | W | EffectHandlers.CallHandler | variant | 18 → 20 instructions (+2 / −0), 1 new branch | W | EffectHandlers |
| tpov_0064:06fb | 0x105E2 | 18 | 0xF5A2 | effect handler 26 | CHANGED-logic `low` | W | EffectHandlers.CallHandler | variant | 37 → 18 instructions (+4 / −23), 1 new branch, calls −1 | W | EffectHandlers |
| tpov_0064:073f | 0x10626 | 54 | 0xF61B | effect handler 28 | CHANGED-minor | W | EffectHandlers.CallHandler | small variant | 52 → 54 instructions (+2 / −0) | W | EffectHandlers.CotabMirrorImage, EffectHandlers; oracle + test |
| tpov_0064:07c0 | 0x106A7 | 13 | 0xF698 | effect handler 29 | SAME | W | EffectHandlers.CallHandler | reuse | data / strings moved (3) | W | PoR port (same code) |
| tpov_0064:07e8 | 0x106CF | 54 | 0xF6C0 | effect handler 30 | CHANGED-layout | W | EffectHandlers.CallHandler, EffectHandlers.TerrainCheck | reuse + Curse layout | same code, 8 record field offsets | W | PoR port (same code) |
| tpov_0064:089e | 0x10785 | 58 | 0xF776 | effect handler 32 | CHANGED-logic | W | EffectHandlers.CallHandler, Cure.RaiseDead | variant | 47 → 58 instructions (+12 / −1), calls +1 (1 to Curse-only routines) | W | EffectHandlers; oracle |
| tpov_0064:0951 | 0x10838 | 10 | 0xF807 | effect handler 33 | CHANGED-layout med | W | EffectHandlers.CallHandler | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_0064:0974 | 0x1085B | 22 | 0xF82A | effect handler 34 | SAME | W | EffectHandlers.CallHandler | reuse |  | W | PoR port (same code) |
| tpov_0064:09d9 | 0x108C0 | 167 | — |  | NEW |  |  | new port |  | W | EffectHandlers.CotabConfusion, EffectHandlers; oracle + test |
| tpov_0064:0b6f | 0x10A56 | 6 | 0xF870 | effect handler 36 | SAME med | W | EffectHandlers.CallHandler | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_0064:0b80 | 0x10A67 | 10 | 0xF881 | effect handler 37 | CHANGED-logic med | W | EffectHandlers.CallHandler | variant | 10 → 10 instructions (+1 / −1), 1 new branch | W | EffectHandlers |
| tpov_0064:0ba5 | 0x10A8C | 37 | 0xF8A6 | effect handler 39 | CHANGED-layout | W | EffectHandlers.CallHandler | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_0064:0c1d | 0x10B04 | 266 | 0xF91E | effect handler 40 | CHANGED-constants | W | EffectHandlers.CallHoldHandlers, EffectHandlers.CloudGone | small variant | same code, 8 array base not in the data maps, 7 record field offsets, 1 constant | W | EffectHandlers.CotabCloudGone, CotabCloud, EffectHandlers; oracle |
| tpov_0064:0f06 | 0x10DED | 41 | 0xFC07 | see `spells-effects.md` Missile dodge | CHANGED-layout | W | EffectHandlers.CallMoreHandlers, EffectHandlers.DodgeMissile | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_0064:0f77 | 0x10E5E | 36 | 0xFC78 | see `spells-effects.md` Handlers 1–72 | CHANGED-layout | W | EffectHandlers.MissileOf | reuse + Curse layout | same code, 4 record field offsets | W | PoR port (same code) |
| tpov_0064:0fe0 | 0x10EC7 | 24 | 0xFCE1 | effect handler 41 | CHANGED-layout | W | EffectHandlers.CallHandler | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:101b | 0x10F02 | 8 | 0xFD1C | effect handler 42 | SAME med | W | EffectHandlers.CallHandler | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_0064:1038 | 0x10F1F | 60 | 0xFD39 | effect handler 43 | CHANGED-layout | W | EffectHandlers.CallHandler | reuse + Curse layout | same code, 2 record field offsets, 1 text | W | PoR port (same code) |
| tpov_0064:10c2 | 0x10FA9 | 59 | 0xFDC3 | effect handler 44 | CHANGED-layout | W | EffectHandlers.CallHandler, EffectEvent | reuse + Curse layout | same code, 1 record field offset, 1 text | W | PoR port (same code) |
| tpov_0064:1153 | 0x1103A | 24 | 0xFE54 | effect handler 47 | CHANGED-logic med | W | EffectHandlers.CallHandler | variant | 39 → 24 instructions (+3 / −18), 1 new branch, calls −1 | W | EffectHandlers |
| tpov_0064:11a2 | 0x11089 | 13 | 0xFED1 | effect handler 48 | CHANGED-logic `low` | W | EffectHandlers.CallHandler | variant | 24 → 13 instructions (+3 / −14), calls −2 | W | EffectHandlers |
| tpov_0064:11c9 | 0x110B0 | 28 | 0xFF0D | effect handler 49 | CHANGED-layout | W | EffectHandlers.CallHandler | reuse + Curse layout | same code, 1 record field offset | W | EffectHandlers |
| tpov_0064:1212 | 0x110F9 | 20 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:1243 | 0x1112A | 20 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:1274 | 0x1115B | 4 | 0xFFB7 | effect handler 55; empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |
| tpov_0064:127b | 0x11162 | 15 | 0xFFBE | effect handler 56 | SAME | W | EffectHandlers.CallHandler | reuse |  | W | PoR port (same code) |
| tpov_0064:129a | 0x11181 | 10 | 0x100AD | effect handler 58 | CHANGED-layout med | W | EffectHandlers.CallHandler | reuse + Curse layout | same code, 1 record field offset; s104: Curse table id 0x39 (not PoR 58), `EffectHandlers.Cotab` (`cotab-shops.md` §5) | W | EffectHandlers |
| tpov_0064:12ba | 0x111A1 | 15 | 0x100CD | effect handler 59 | SAME | W | EffectHandlers.CallHandler | reuse |  | W | PoR port (same code) |
| tpov_0064:12d8 | 0x111BF | 30 | 0x119E3 | effect handler 123 | CHANGED-logic med | W | EffectHandlers.CallMoreHandlers | variant | 32 → 30 instructions (+6 / −8), 2 new branches | W | EffectHandlers |
| tpov_0064:132b | 0x11212 | 36 | 0x100EB | effect handler 61 | CHANGED-layout | W | EffectHandlers.CallHandler | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:1386 | 0x1126D | 29 | 0x10146 | effect handler 62 | CHANGED-layout | W | EffectHandlers.CallHandler | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:13ca | 0x112B1 | 17 | — |  | NEW |  |  | new port |  | W | EffectHandlers.CotabSpellLevel, EffectHandlers; test |
| tpov_0064:1407 | 0x112EE | 59 | 0x101A0 | see `spells-effects.md` Handlers 1–72 | CHANGED-minor | W | PorTextCatalog, EffectHandlers.PoisonAttack, EffectEvent | small variant | 60 → 59 instructions (+0 / −1) | W | EffectHandlers.PoisonAttack; called by handlers :1520/:1534/:1548/:1671 run by cotab_handler_oracle.py — poison attack: save or die (status 6, effect 0x37, text CS:153B; read s151) |
| tpov_0064:14ae | 0x11395 | 43 | 0x10246 | see `spells-effects.md` Handlers 1–72 | CHANGED-layout | W | EffectHandlers, EffectHandlers.ParalysingHit | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_0064:1520 | 0x11407 | 10 | 0x102B8 | effect handler 64 | CHANGED-layout | W | EffectHandlers | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:1534 | 0x1141B | 10 | 0x102CC | effect handler 65 | CHANGED-layout | W | EffectHandlers | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:1548 | 0x1142F | 10 | 0x102E0 | effect handler 66 | CHANGED-layout | W | EffectHandlers | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:155c | 0x11443 | 17 | 0x102F4 | effect handler 67 | CHANGED-layout | W | EffectHandlers | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:1595 | 0x1147C | 57 | — |  | NEW |  |  | new port |  | W | EffectHandlers, EffectHandlers.CotabFeebleminded; oracle |
| tpov_0064:1636 | 0x1151D | 21 | 0x10316 | effect handler 68 | CHANGED-logic `low` | W | EffectHandlers | variant | 17 → 21 instructions (+13 / −9), 2 new branches, calls +1 −1 | W | EffectHandlers |
| tpov_0064:1671 | 0x11558 | 10 | 0x10366 | effect handler 70 | CHANGED-layout | W | EffectHandlers | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:1685 | 0x1156C | 6 | 0x1037A | effect handler 71 | SAME med | W | EffectHandlers | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_0064:1696 | 0x1157D | 22 | 0x1038B | effect handler 72 | SAME | W | EffectHandlers | reuse |  | W | PoR port (same code) |
| tpov_0064:16d2 | 0x115B9 | 28 | 0x111B1 | effect handler 91 | CHANGED-logic med | W | EffectHandlers.CallMoreHandlers | variant | 35 → 28 instructions (+4 / −11), 1 new branch, calls −1 | W | EffectHandlers; oracle |
| tpov_0064:170e | 0x115F5 | 6 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:171a | 0x11601 | 32 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:1772 | 0x11659 | 15 | 0xED96 | effect handler 3 | CHANGED-constants | W | EffectHandlers.CallHandler | small variant | same code, 2 record field offsets, 3 constants | W | EffectHandlers |
| tpov_0064:17b3 | 0x1169A | 92 | — |  | NEW |  |  | new port |  | W | EffectHandlers, EffectHandlers.CotabBerserkFight, Fight.CotabDropSideEffect; oracle |
| tpov_0064:18d9 | 0x117C0 | 26 | 0x10634 | effect handler 78 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 1 record field offset, 1 text | W | PoR port (same code) |
| tpov_0064:1919 | 0x11800 | 20 | 0x10674 | effect handler 79 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_0064:194c | 0x11833 | 20 | 0x106A7 | effect handler 80 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_0064:197f | 0x11866 | 8 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:1990 | 0x11877 | 34 | — |  | NEW |  |  | new port |  | W | EffectHandlers, EffectHandlers.CotabSpellSave |
| tpov_0064:19e1 | 0x118C8 | 22 | 0x1101D | effect handler 86 | CHANGED-logic `low` | W | EffectHandlers.CallHoldHandlers | variant | 12 → 22 instructions (+14 / −4), 1 new branch, calls +2 −1 | W | EffectHandlers |
| tpov_0064:1a14 | 0x118FB | 24 | 0x112A6 | effect handler 96 | CHANGED-logic med | W | EffectHandlers.CallMoreHandlers | variant | 22 → 24 instructions (+6 / −4) | W | EffectHandlers |
| tpov_0064:1a55 | 0x1193C | 25 | 0x110EB | effect handler 89 | SAME | W | EffectHandlers.CallMoreHandlers | reuse | data / strings moved (3) | W | PoR port (same code) |
| tpov_0064:1ab9 | 0x119A0 | 266 | — |  | NEW |  |  | new port |  | W | EffectHandlers.CotabCloudGone, CotabCloud, EffectHandlers; oracle |
| tpov_0064:1d98 | 0x11C7F | 12 | 0x111FD | effect handler 93 | SAME | W | EffectHandlers.CallMoreHandlers | reuse | data / strings moved (3) | W | PoR port (same code) |
| tpov_0064:1db2 | 0x11C99 | 29 | 0x11217 | effect handler 94 | CHANGED-constants | W | EffectHandlers.CallMoreHandlers | small variant | same code, 1 array base not in the data map | W | EffectHandlers.CallMoreHandlers via CotabTable id 0x5E; cotab_handler_oracle.py — effect handler 0x5E (PoR 94) |
| tpov_0064:1e06 | 0x11CED | 23 | 0x1126B | effect handler 95 | CHANGED-minor | W | EffectHandlers.CallMoreHandlers | small variant | 24 → 23 instructions (+0 / −1) | W | EffectHandlers |
| tpov_0064:1e42 | 0x11D29 | 48 | 0x112E5 | effect handler 97 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers, EffectHandlers.ConSaveBonus | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_0064:1eb8 | 0x11D9F | 15 | 0x1135B | effect handler 98 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 5 record field offsets | W | PoR port (same code) |
| tpov_0064:1ee8 | 0x11DCF | 61 | 0x1138B | effect handler 99 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 4 record field offsets | W | PoR port (same code) |
| tpov_0064:1f91 | 0x11E78 | 28 | 0x11434 | effect handler 100 | SAME | W | EffectHandlers.CallMoreHandlers | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_0064:1fcc | 0x11EB3 | 37 | 0x1146F | effect handler 101 | SAME | W | EffectHandlers.CallMoreHandlers | reuse |  | W | PoR port (same code) |
| tpov_0064:201e | 0x11F05 | 26 | 0x114C1 | effect handler 102 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 1 record field offset, 1 text | W | PoR port (same code) |
| tpov_0064:205d | 0x11F44 | 48 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:20da | 0x11FC1 | 10 | 0x1155C | effect handler 104 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:20ee | 0x11FD5 | 42 | 0x11570 | magic resistance / caster-level check (handlers 105, 106) | CHANGED-minor | W | EffectHandlers.CasterLevel, EffectHandlers.MagicResistance | small variant | 42 → 42 instructions (+1 / −1) | W | EffectHandlers.MagicResistance, EffectHandlers |
| tpov_0064:214f | 0x12036 | 8 | 0x115D1 | effect handler 105 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:215d | 0x12044 | 8 | 0x115DF | effect handler 106 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:216b | 0x12052 | 19 | 0x115ED | effect handler 107 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 2 text | W | PoR port (same code) |
| tpov_0064:218f | 0x12076 | 12 | 0x11611 | effect handler 108 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 2 text | W | PoR port (same code) |
| tpov_0064:21a4 | 0x1208B | 8 | 0x11626 | effect handler 109 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:21b2 | 0x12099 | 12 | 0x11634 | effect handler 110 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:21c9 | 0x120B0 | 15 | 0x1164B | effect handler 111 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 2 text | W | PoR port (same code) |
| tpov_0064:21ea | 0x120D1 | 12 | 0x1166C | effect handler 112 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 1 text | W | PoR port (same code) |
| tpov_0064:2201 | 0x120E8 | 27 | 0x11683 | effect handler 113 | SAME | W | EffectHandlers.CallMoreHandlers | reuse | data / strings moved (7) | W | PoR port (same code) |
| tpov_0064:2246 | 0x1212D | 12 | 0x116C8 | effect handler 114 | SAME | W | EffectHandlers.CallMoreHandlers | reuse | data / strings moved (3) | W | PoR port (same code) |
| tpov_0064:2260 | 0x12147 | 37 | 0x116E2 | effect handler 115 | CHANGED-constants | W | EffectHandlers.CallMoreHandlers | small variant | same code, 2 array base not in the data maps | W | EffectHandlers.CallMoreHandlers via CotabTable id 0x73; cotab_handler_oracle.py — effect handler 0x73 (PoR 115) |
| tpov_0064:22bf | 0x121A6 | 22 | 0x11741 | effect handler 116 | SAME | W | EffectHandlers.CallMoreHandlers | reuse | data / strings moved (4) | W | PoR port (same code) |
| tpov_0064:22f9 | 0x121E0 | 25 | 0x1177B | effect handler 117 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_0064:233c | 0x12223 | 12 | 0x117BE | effect handler 118 | SAME | W | EffectHandlers.CallMoreHandlers | reuse | data / strings moved (3) | W | PoR port (same code) |
| tpov_0064:2356 | 0x1223D | 25 | 0x117D8 | effect handler 119 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_0064:23a2 | 0x12289 | 26 | 0x11823 | effect handler 120 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 2 record field offsets, 1 text | W | PoR port (same code) |
| tpov_0064:23f6 | 0x122DD | 109 | 0x11877 | effect handler 121 | CHANGED-minor | W | CombatMsg, EffectHandlers.CallHoldHandlers, EffectHandlers.AcidBreath | small variant | 105 → 109 instructions (+4 / −0) | W | EffectHandlers.CallHoldHandlers / AcidBreath via CotabTable id 0x79; cotab_handler_oracle.py — effect handler 0x79 (PoR 121), breath damage |
| tpov_0064:2523 | 0x1240A | 47 | — |  | NEW |  |  | new port |  | W | EffectHandlers; oracle |
| tpov_0064:259d | 0x12484 | 20 | 0x10FFF | effect handler 85 | CHANGED-logic med | W | EffectHandlers.CallHoldHandlers | variant | 12 → 20 instructions (+9 / −1), calls +2 −1 | W | EffectHandlers |
| tpov_0064:25d0 | 0x124B7 | 19 | 0x11A3F | effect handler 124 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 2 text | W | PoR port (same code) |
| tpov_0064:25f4 | 0x124DB | 23 | 0x11A63 | effect handler 125 | CHANGED-layout | W | EffectHandlers.CallMoreHandlers | reuse + Curse layout | same code, 4 text | W | PoR port (same code) |
| tpov_0064:2623 | 0x1250A | 15 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:2643 | 0x1252A | 46 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:26d3 | 0x125BA | 50 | 0x11B35 | effect handlers 128, 129, 130, 133, 134, 136, 138, 139 | CHANGED-logic | W | EffectHandlers.CallMoreHandlers | variant | 47 → 50 instructions (+3 / −0), 1 new branch | W | CotabItemHandler.ItemPowerHandler, CotabItemHandler.Run, CotabVenues.RemoveCurse; test |
| tpov_0064:2750 | 0x12637 | 24 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:277c | 0x12663 | 18 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:27b5 | 0x1269C | 12 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:27cc | 0x126B3 | 7 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:27e0 | 0x126C7 | 72 | — |  | NEW |  |  | new port |  | W | CombatMap.SecondListed, EffectHandlers.CotabBerserk, EffectHandlers |
| tpov_0064:28d0 | 0x127B7 | 15 | 0x11DD5 | effect handler 137 | CHANGED-logic med | W | EffectHandlers | variant | 15 → 15 instructions (+5 / −5), calls +1 −1 | W | EffectHandlers |
| tpov_0064:28ef | 0x127D6 | 27 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:2932 | 0x12819 | 16 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_0064:2975 | 0x1285C | 49 | — |  | NEW |  |  | new port |  | W | EffectHandlers.CotabFireShield, EffectHandlers; oracle + test |
| tpov_0064:2a19 | 0x12900 | 71 | 0x11047 | effect handler 87 | CHANGED-logic `low` | W | EffectHandlers.CallMoreHandlers | variant | 66 → 71 instructions (+25 / −20), 2 new branches, calls +5 −4 | W | EffectHandlers.CotabDispelEvil, EffectHandlers; oracle + test |
| tpov_0064:2ad1 | 0x129B8 | 4 | 0x11DF6 | effect handlers 5, 13, 19, 24, 27, 60, 63, 92, 127; empty routine (unit init or empty handler) | SAME `low` | W | EffectHandlers.EmptyHandlers | reuse |  | W | PoR port (same code) |
| tpov_0064:2ad8 | 0x129BF | 560 | 0x11DFD | see `por-art-formats.md` Amiga program reads (s19; hunks numbered from 0 in file order) | CHANGED-minor | W | EffectHandlers.Holds, EffectHandlers.LightningBreath, EffectHandlers | small variant | 556 → 560 instructions (+4 / −0) | W | EffectHandlers; oracle + test |
| tpov_0064:31ec | 0x130D3 | 4 | 0x12504 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_008d, segment 2a05, GAME.OVR 0x13368–0x17D1F: combat, spells & effects (45 routines: SAME 5, CHANGED 34, NEW 6)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_008d:0000 | 0x13368 | 94 | 0x127FB | start of round (per creature) | CHANGED-layout | W | PorTextCatalog, FightRules.FindRangedAmmo, FightRules.BeginRound | reuse + Curse layout | same code, 7 record field offsets | W | FightRules.Initiative, FightRules; test |
| tpov_008d:0124 | 0x1348C | 36 | 0x1291E | see `combat-format.md` Start of round | CHANGED-layout | W | FightRules.CreatureMovement, MonsterAi.HighestEnemyMovement, FightMoves.Flee | reuse + Curse layout | same code, 2 record field offsets | W | FightRules.CotabPartyMoveCell; oracle + test |
| tpov_008d:0192 | 0x134FA | 73 | 0x1298C | see `combat-format.md` Damage | CHANGED-logic | W | FightRules.WeaponDamage | variant | 61 → 73 instructions (+12 / −0), calls +1 (1 to Curse-only routines) | W | Fight.WeaponDamageCotab; oracle |
| tpov_008d:0318 | 0x13680 | 333 | 0x12AF4 | see `combat-format.md` What a hit does | CHANGED-logic | W | CombatChooser.Say, CombatChooser.AttackMessage, CombatChooser.AttackEnd | variant | 324 → 333 instructions (+9 / −0), 1 new branch | W | CombatChooser.MessageUnit, Fight.HitCotab |
| tpov_008d:065d | 0x139C5 | 87 | 0x12E22 | see `combat-format.md` Attacks | CHANGED-layout | W | CombatChooser.GuardAttacking, FightSeams, Fight.GuardAttacking | reuse + Curse layout | same code, 3 record field offsets | W | oracle |
| tpov_008d:0748 | 0x13AB0 | 194 | 0x12F0D | one-square move (cost, step) | CHANGED-logic med | W | CombatChooser.Stepped, FightMoves.MoveOne, FightSeams | variant | 150 → 194 instructions (+63 / −19), 5 new branches | W | ShownMoves.StepCotab, CombatChooser, CombatChooser.CotabAiStepInstructions; oracle + test |
| tpov_008d:0954 | 0x13CBC | 334 | 0x130AD | see `combat-format.md` Open `low` | CHANGED-logic | W | FightMenu.Move, FightSeams, IFightMoves.IFightMap | variant | 331 → 334 instructions (+4 / −1) | W | FightMenu.MoveCotab, FightMoves.FreeAttacksCotab, IFightMoves; oracle + test |
| tpov_008d:0d1b | 0x14083 | 72 | 0x13465 | see `combat-format.md` Open `low` | SAME | W | CombatChooser.FleeMessage, CombatMsg, MonsterAi.MoveStep | reuse | data / strings moved (2) | W | FightMenu.MoveCotab, FightMenu; oracle + test |
| tpov_008d:0dd4 | 0x1413C | 105 | 0x1351E | see `combat-format.md` Start of round | CHANGED-logic | W | FightRules.RecalcAttacksLeft | variant | 102 → 105 instructions (+3 / −0), 1 new branch | W | FightRules.RecalcAttacksLeft, MonsterAi.EquipWeaponCotab; oracle |
| tpov_008d:0f0d | 0x14275 | 17 | 0x1364D | see `combat-format.md` Start of round | SAME | W | FightRules.AttacksFromRate | reuse | data / strings moved (1) | W | PoR port (same code) |
| tpov_008d:0f3d | 0x142A5 | 184 | 0x1367D | see `combat-menu.md` The player's combat menu, sweep attacks and turn undead (Pool of Radiance, DOS v1.3) | CHANGED-layout | W | CombatMsg, MonsterAi.MoveAttack, IFightMoves.IFightMap | reuse + Curse layout | same code, 9 record field offsets | W | SweepAttack; oracle + test |
| tpov_008d:1143 | 0x144AB | 56 | 0x13880 | see `combat-menu.md` Combat record and DS cells used here | CHANGED-layout | W | MonsterAi.CanTarget, FightMenu.TriggerTargetDefender, FightMenu.Targetable | reuse + Curse layout | same code, 3 record field offsets | W | oracle + test |
| tpov_008d:1228 | 0x14590 | 190 | 0x13965 | see `combat-format.md` Attacks | CHANGED-logic | W | CombatMsg, MonsterAi.TryTurnUndead, FightMenu.SubRoutine | variant | 177 → 190 instructions (+13 / −0), calls +1 (1 to Curse-only routines) | W | CombatChooser.MessageUnit, CombatChooser, MonsterAi.IsClericCotab; oracle + test |
| tpov_008d:1433 | 0x1479B | 62 | 0x13B4C | see `combat-menu.md` Turn undead , cleric) | CHANGED-layout | W | MonsterAi.TryTurnUndead, TurnUndead.NextTarget | reuse + Curse layout | same code, 4 record field offsets | W | MonsterAi.IsClericCotab; oracle |
| tpov_008d:14eb | 0x14853 | 373 | 0x13C01 | see `combat-format.md` Attacks | CHANGED-logic | W | RollAttacks, Fight.MakeAttack, EffectHandlers.Recalculate | variant | 340 → 373 instructions (+36 / −3), 7 new branches, calls +1 (1 to Curse-only routines) −1 | W | Fight.RollAttacksCotab |
| tpov_008d:194d | 0x14CB5 | 53 | 0x13FF1 | see `combat-format.md` Attacks | CHANGED-minor | W | MonsterAi.MoveAttack, Fight.NoteAttackDirection, FightMoves.GuardsAttack | small variant | 53 → 53 instructions (+2 / −2), calls +1 (1 to Curse-only routines) −1 | W | Fight.NoteAttackDirectionCotab, Fight, Fight.NoteSeam; oracle |
| tpov_008d:19db | 0x14D43 | 267 | 0x1407F | see `combat-format.md` Attacks | CHANGED-logic med | W | CombatChooser.Say, CombatChooser.AttackStarting, MonsterAi.MoveAttack | variant | 226 → 267 instructions (+46 / −5), 3 new branches, calls +3 (2 to Curse-only routines) −2 | W | CombatChooser, EffectHandlers.CotabHoldAttack, Fight.MakeAttackCotab; oracle + test |
| tpov_008d:1ced | 0x15055 | 77 | 0x14319 | see `combat-format.md` Range penalty | CHANGED-constants | W | FightRules.RangePenalty | small variant | same code, 1 array base not in the data map, 1 record field offset | W | Fight |
| tpov_008d:1da7 | 0x1510F | 14 | — |  | NEW |  |  | new port |  | N | Turbo Pascal unit initialisation chain (calls ten units' :0000 inits); no game state; module format replaces — unit init: calls other overlay units' init routines |
| tpov_008d:1dfe | 0x15166 | 193 | 0x143F3 | see `combat-ai.md` Items, spells, turning | CHANGED-constants | W | FightSpells.Ai, FightSpells.MaxHp, FightSpells.CureTarget | small variant | same code, 2 array base not in the data maps, 9 record field offsets, 1 text | W | FightSpells.CureTarget / FindCureTarget (CreatureField + CombatMap, layout-only diff); AI aim :201c in spell oracles — AI cure target: weakest same-side neighbour or a body |
| tpov_008d:201c | 0x15384 | 175 | 0x14611 | see `combat-menu.md` The player's aim for a spell | CHANGED-logic med | W | CombatChooser.AimItem, FightSpells.Ai, FightSpells.FindCureTarget | variant | 230 → 175 instructions (+7 / −62), 1 new branch, calls −4 | W | FightMenu._cotabAimTakesCreature, FightMenu.CotabAimNoCreatureSpell, FightMenu.CotabAimStepAtCast; oracle + test |
| tpov_008d:2231 | 0x15599 | 483 | 0x148BE | see `combat-menu.md` The player's aim for a spell | CHANGED-logic med | W | FightSpells.Ai, FightSpells, FightSpells.SquareOf | variant | 307 → 483 instructions (+187 / −11), 23 new branches, calls +14 | W | EffectHandlers.CotabSpecialPick, EffectHandlers, FightMenu; oracle + test |
| tpov_008d:276d | 0x15AD5 | 132 | 0x14C0F | AI: spell choice and cast | CHANGED-minor | W | FightSpells.CombatCastStep, FightMenu.Cast, FightSpells.CastAuto, FightSpells.Castable, CombatChooser.ChooseSpell | small variant | 130 → 132 instructions (+2 / −0) | W | CombatChooser, EffectHandlers; oracle + test |
| tpov_008d:28d7 | 0x15C3F | 73 | 0x14D6F | see `combat-format.md` Backstab | CHANGED-logic med | W | FightRules.IsBackstab | variant | 64 → 73 instructions (+14 / −5), 3 new branches, calls +2 (2 to Curse-only routines) −1 | W | Fight.IsBackstabCotab; oracle |
| tpov_008d:29bc | 0x15D24 | 226 | — |  | NEW |  |  | new port |  | W | CombatMap.DirectionTowardCotab, Fight.CotabDirection, MonsterAi; oracle |
| tpov_008d:2bf1 | 0x15F59 | 212 | 0x14EAB | see `combat-menu.md` A missile | CHANGED-logic med | W | FlightAnimation.Missile, Fight.MissileFlight, Fight.MakeAttack | variant | 182 → 212 instructions (+45 / −15), 3 new branches, calls +7 (1 to Curse-only routines) −3 | W | CombatChooser.FlightCotab, Fight.MissileFlightCotab, Fight; oracle + test |
| tpov_008d:2e00 | 0x16168 | 50 | 0x15074 | see `combat-format.md` Enemy hit points | CHANGED-layout | W | UpdateHostileHpPercent, Fight.EndOfRound, FightState.HostileHpPercent | reuse + Curse layout | same code, 6 record field offsets | W | PoR port (same code) |
| tpov_008d:2e8f | 0x161F7 | 44 | 0x15103 | see `combat-map.md` Moves (stub | CHANGED-layout | W | MonsterAi.HighestEnemyMovement, FightMoves.Flee, FightMoves.HighestEnemyMovement | reuse + Curse layout | same code, 4 record field offsets | W | oracle |
| tpov_008d:2f1f | 0x16287 | 67 | 0x15193 | see `combat-menu.md` Move | CHANGED-layout | W | CombatMsg, IFightMenuChooser, FightMenu.CanAttack | reuse + Curse layout | same code, 8 record field offsets | W | FightMenu.CotabNoMagicCell |
| tpov_008d:3027 | 0x1638F | 177 | 0x1529B | see `combat-menu.md` Aim | CHANGED-logic | W | CombatMsg, SpeedCommand.AimKey, AimView | variant | 170 → 177 instructions (+7 / −0), 1 new branch, calls +1 (1 to Curse-only routines) −1 | W | FightMenu._cotabAimTakesCreature, FightMenu |
| tpov_008d:31d8 | 0x16540 | 132 | 0x15438 | see `combat-menu.md` Target | SAME | W | FightMenu.AimAt, FightMenu.Manual, FightMenu.TargetAttack | reuse | data / strings moved (3) | W | FightMenu; oracle + test |
| tpov_008d:3395 | 0x166FD | 489 | 0x155F5 | see `combat-menu.md` Manual | CHANGED-logic | W | CombatMoveRequest.CombatCursorRequest, CombatChooser.ChooseManual, CombatMsg | variant | 484 → 489 instructions (+5 / −0), 1 new branch | W | FightMenu.CotabManual, FightMenu, FightSpells.CotabDimensionDoor; oracle + test |
| tpov_008d:388f | 0x16BF7 | 62 | 0x15AE1 | see `combat-menu.md` Candidates | SAME | W | FightMenu.AimAt, IFightMap | reuse | data / strings moved (4) | W | PoR port (same code) |
| tpov_008d:3932 | 0x16C9A | 147 | 0x15B84 | see `combat-menu.md` Aim | CHANGED-minor | W | FightMenu.Aim, FightMenu.AimAt, FightMenu.AimFlight | small variant | 143 → 147 instructions (+4 / −0) | W | FightMenu.AimStepIndex |
| tpov_008d:3b25 | 0x16E8D | 315 | 0x15D53 | see `combat-format.md` Attacks | CHANGED-logic med | W | CombatChooser.AimItem, FightSpells.UseItemNow, FightMenu.SubRoutine | variant | 249 → 315 instructions (+66 / −0), 10 new branches, calls +4 | W | CombatChooser, CombatScreen.AimMenuRepeatKey, CombatScreen.CotabAimMenuKey; oracle + test |
| tpov_008d:3e44 | 0x171AC | 159 | 0x15FDF | see `combat-format.md` Attacks | CHANGED-layout | W | FightSpells.AimAuto, MonsterAi.AcquireTarget, FightState.IgnoreObstacles | reuse + Curse layout | same code, 7 record field offsets | W | EffectHandlers.CotabArenaNil; oracle + test |
| tpov_008d:4032 | 0x1739A | 117 | — |  | NEW |  |  | new port | monster special: engulfing | W | EffectHandlers.CotabGrab, EffectHandlers; oracle |
| tpov_008d:4159 | 0x174C1 | 38 | — |  | NEW |  |  | new port |  | W | EffectHandlers.CotabRay |
| tpov_008d:41c1 | 0x17529 | 63 | — |  | NEW |  |  | new port |  | W | EffectHandlers.CotabSpecials rays 0x57 search (cites :41c1(0/1)); cotab_handler_oracle.py — rays' target search: keep or pick a new enemy |
| tpov_008d:42f2 | 0x1765A | 312 | — |  | NEW |  |  | new port | monster special: disintegration ray | W | EffectHandlers.CotabRays, EffectHandlers, EffectTexts.CotabGazes; oracle |
| tpov_008d:45c6 | 0x1792E | 111 | 0x103CA | effect handler 75 | CHANGED-logic `low` | W | EffectHandlers.CallHoldHandlers, EffectHandlers.BloodDrain | variant | 114 → 111 instructions (+46 / −49), 1 new branch, calls +4 −4 | W | EffectHandlers, EffectHandlers.CotabHoldAttack |
| tpov_008d:46fc | 0x17A64 | 93 | 0x16281 | effect handler 74 | CHANGED-logic | W | EffectHandlers.CallHoldHandlers, EffectHandlers.Hold | variant | 82 → 93 instructions (+13 / −2), calls +1 | W | EffectHandlers; oracle |
| tpov_008d:480c | 0x17B74 | 70 | 0x10510 | effect handler 76 | CHANGED-logic med | W | EffectHandlers.CallHoldHandlers | variant | 45 → 70 instructions (+32 / −7), 1 new branch, calls +4 | W | EffectHandlers; oracle |
| tpov_008d:48d9 | 0x17C41 | 76 | 0x1638E | Alt-X debugging switch | CHANGED-minor med | W | PorTextCatalog.Overlay, GameAction, CombatChooser.Notice, CombatMap.ClearIconSize (s51 decision: original bug fixed, a hostile with no slot is skipped instead of zeroing the slot count DS:5F2A) | small variant | 76 → 76 instructions (+1 / −1) | W | ExploreScreen, ExploreScreen.AltXAllowed, FightMenu; oracle + test |
| tpov_008d:49b3 | 0x17D1B | 4 | 0x16468 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_0099, segment 2ea1, GAME.OVR 0x1802C–0x18EB7: explore & overland (14 routines: SAME 2, CHANGED 10, NEW 2)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0099:0000 | 0x1802C | 15 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_0099:003c | 0x18068 | 5 | — |  | NEW |  |  | new port |  | W | AreaLoop; test |
| tpov_0099:0148 | 0x18174 | 125 | 0x167D4 | see `geo-format.md` Barriers (plane 3) | SAME | W | AreaLoop.DoorMenu, DoorMap.SetFace, DoorRules.Knock | reuse | data / strings moved (8) | W | PoR port (same code) |
| tpov_0099:0275 | 0x182A1 | 43 | 0x16901 | some party member has a level in class k (door menu) | CHANGED-logic med | W | — | variant | 32 → 43 instructions (+11 / −0), 2 new branches, calls +1 (1 to Curse-only routines) | W | DoorMember, DoorMember.HasThief |
| tpov_0099:02f3 | 0x1831F | 299 | 0x1695F | door Bash | CHANGED-logic | W | DoorRules, DoorRules.Bash | variant | 247 → 299 instructions (+53 / −1), 11 new branches, calls +4 | W | DoorRules; oracle + test |
| tpov_0099:05b6 | 0x185E2 | 81 | 0x16BAA | door Pick | CHANGED-minor | W | DoorRules, DoorRules.Pick | small variant | 81 → 81 instructions (+1 / −1) | W | DoorRules.Pick on Curse records (DoorMember.FromRecord, Cotab layout); CotabDoorProgramTests pick case (cotab_door_oracle) — door Pick: best thief's open-locks roll, sets the menu flag |
| tpov_0099:0683 | 0x186AF | 25 | 0x16C76 | see `geo-format.md` Door menu | CHANGED-constants | W | DoorMember.SlotOf | small variant | same code, 1 record field offset, 2 constants | W | DoorMember.SlotOf (Cotab spell-slot offset via CreatureLayout.Cotab); exercised by CotabDoorProgramTests knock case — find a memorised spell's slot in a member's spell bytes |
| tpov_0099:06c6 | 0x186F2 | 33 | 0x16CB9 | some party member has spell n memorised (door menu, via 0x16C76) | CHANGED-layout | W | — | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_0099:0720 | 0x1874C | 29 | 0x16D13 | door Knock | CHANGED-layout | W | AreaLoop.DoorMenu, DoorRules, DoorRules.KnockSpell | reuse + Curse layout | same code, 1 record field offset, 1 text | W | PoR port (same code) |
| tpov_0099:0765 | 0x18791 | 55 | 0x16D58 | see `ecl-format.md` Forward key | CHANGED-constants | W | StepAction.ForwardKeyAction, Attempt.PorEncounterData, AreaCommand | small variant | same code, 2 array base not in the data maps | W | EclVm.ForwardKey, AreaLoop; test |
| tpov_0099:0813 | 0x1883F | 69 | 0x16E06 | see `ecl-format.md` Steps, doors and script switches (program read s11) | CHANGED-minor | W | GameClock, IAreaUi.AreaLoop, AreaLoop.Move | small variant | 66 → 69 instructions (+3 / −0), calls +1 | W | EclVm.RunStepCommand, IAreaUi, AreaLoop; test |
| tpov_0099:08df | 0x1890B | 248 | 0x17054 | explore command routine (menu keys) | CHANGED-logic med | W | ExploreScreen.RunMenu, AreaLoop, IAreaUi.AreaLoop | variant | 374 → 248 instructions (+19 / −145), 1 new branch, calls +2 −15 | W | ExploreScreen.Took, ExploreScreen.LitCommand, EclVm; test |
| tpov_0099:0b80 | 0x18BAC | 333 | 0x17438 | party step / door menu / turn | CHANGED-logic | W | RunVectorAction.StepAction, Attempt.PorEncounterData, ExploreScreen.Run | variant | 350 → 333 instructions (+2 / −19), calls +3 (2 to Curse-only routines) −6 | W | DoorRuleSet, EclVm, EclAreaLoopRules.StepGameMode; test |
| tpov_0099:0e87 | 0x18EB3 | 4 | 0x17772 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_009d, segment 2f8a, GAME.OVR 0x18F6E–0x1B582: camp (39 routines: SAME 2, CHANGED 21, NEW 16)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_009d:0000 | 0x18F6E | 13 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_009d:0032 | 0x18FA0 | 121 | 0x17831 | see `camp.md` The camp: rest, magic, save and alter (Pool of Radiance, DOS v1.3) | CHANGED-constants | W | CampSpells, CampSpells.Check, CampSpells.PrepMinutes | small variant | same code, 2 array base not in the data maps, 5 record field offsets, 1 constant | W | CreatureLayout, CampSpells.SlotCount; oracle + test |
| tpov_009d:018b | 0x190F9 | 24 | 0x1798A | see `camp.md` Magic menu | CHANGED-constants | W | CampSpells, CampSpells.Check, CampSpells.ResetMemorise | small variant | same code, 3 record field offsets, 1 constant | W | oracle |
| tpov_009d:01ce | 0x1913C | 42 | 0x179CD | see `camp.md` Magic menu | CHANGED-layout | W | CampSpells, CampSpells.Check, CampSpells.ResetScribe | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_009d:0246 | 0x191B4 | 27 | 0x17A45 | see `camp.md` Camp menu | CHANGED-layout | W | CampSpells, CampSpells.Check, CampSpells.ResetParty | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_009d:028e | 0x191FC | 45 | 0x17A8D | see `camp.md` Magic menu | CHANGED-logic med | W | SpellLists.SlotBox, CampSpells, CampSpells.ResetParty | variant | 64 → 45 instructions (+0 / −19) | W | CampSpells.SlotsLeftWord; oracle |
| tpov_009d:0307 | 0x19275 | 20 | — |  | NEW |  |  | inner entry | called from tpov_004c:1a77 (xrefs s151): a called routine without a frame prologue | — |  |
| tpov_009d:0353 | 0x192C1 | 159 | — |  | NEW |  |  | new port |  | — | not a routine: the Cast / Memorize / Scribe refusal strings before the check :03a0 (CampSpells.Check, CotabMemorizeProgramTests) — strings |
| tpov_009d:03a0 | 0x1930E | 114 | 0x17B9D | see `camp.md` Check | CHANGED-layout | W | CampContext.CastCheck, RestUi.Allowed, RestUi.CastMenu | reuse + Curse layout | same code, 2 record field offsets | W | CampScreens.Allowed, CampSpells.Check; oracle + test |
| tpov_009d:04d5 | 0x19443 | 77 | 0x17CD2 | see `camp.md` View from the camp, shop, temple and loot menu | CHANGED-logic | W | GameAction, CampContext.CastCheck, SpellLists.CampScreens | variant | 89 → 77 instructions (+2 / −14), 1 new branch, calls −1; read whole s116 (`cotab-spells.md` §17: DS:72AE := 1, no frame, speed × 100 ms hold; CampContext.CotabCast), DOSBox-X compared | W | CampContext.CotabCast, CampScreens.CastMenu, CampScreens; test |
| tpov_009d:05d4 | 0x19542 | 212 | 0x17DD5 | see `camp.md` Magic menu | CHANGED-logic med | W | ListRequest.SpellPageLayout, SpellLists.SlotBox, RestUi.SlotMessage | variant | 201 → 212 instructions (+29 / −18), 1 new branch, calls +1 | W | SpellLists, Msg, CampSpells; oracle + test |
| tpov_009d:07c2 | 0x19730 | 65 | 0x17FAB | see `camp.md` Camp menu | CHANGED-minor | W | SpellLists.CampScreens, CampScreens.Camp, CampScreens.Save | small variant | 63 → 65 instructions (+2 / −0) | W | CampScreens.Camp rest entry -> CampRest.Run(quiet:false); Curse's only change is the display flag 1 passed to the rest loop :0cef — camp Rest entry: prep minutes, rest loop with display, redraw |
| tpov_009d:086f | 0x197DD | 57 | 0x18055 | see `camp.md` Magic menu | CHANGED-constants | W | CampSpells, CampSpells.ResetParty, CampSpells.Sort | small variant | same code, 6 record field offsets, 3 constants | W | CotabCharacterCodec.SortSlots, CampSpells; oracle |
| tpov_009d:0955 | 0x198C3 | 57 | — |  | NEW |  |  | new port |  | W | CotabSpellLists; oracle + test |
| tpov_009d:09db | 0x19949 | 126 | 0x1813B | see `camp.md` Memorize | CHANGED-logic med | W | SpellLists.CampScreens, RestUi.Memorise, CampSpells | variant | 178 → 126 instructions (+0 / −52), calls −5 | W | inside Memorize :0955 (loop top :09d7): CampScreens.Memorise/CampSpells marks; CotabMemorizeProgramTests memorize case — Memorize loop body: slot box, book pick, mark pending, sort |
| tpov_009d:0b3e | 0x19AAC | 295 | — |  | NEW |  |  | new port |  | — | not a routine: Scribe's message strings before :0bab (CampSpells.MarkScribe, CotabMemorizeProgramTests) — strings |
| tpov_009d:0bab | 0x19B19 | 229 | 0x1838C | see `camp.md` Scribe | CHANGED-logic med | W | SpellLists.CampScreens, RestUi.Scribe, CampSpells | variant | 277 → 229 instructions (+3 / −51), calls +2 (2 to Curse-only routines) −7 | W | CampScreens.ScribeMessage; oracle + test |
| tpov_009d:0de5 | 0x19D53 | 175 | — |  | NEW |  |  | inner entry | called from tpov_00af:0b70 (xrefs s151): a called routine without a frame prologue | — |  |
| tpov_009d:0e0d | 0x19D7B | 182 | — |  | NEW |  |  | inner entry | called from tpov_009d:0bab (xrefs s151): a called routine without a frame prologue | — |  |
| tpov_009d:0e24 | 0x19D92 | 43 | — |  | NEW |  |  | inner entry | called from tpov_009d:0bab (xrefs s151): a called routine without a frame prologue | — |  |
| tpov_009d:0e89 | 0x19DF7 | 48 | 0x18668 | Display list (0x187ED): append an entry (the text's first 40 bytes, flag +0x29) at the tail | SAME | W | RestUi.Display, CampSpells | reuse |  | W | PoR port (same code) |
| tpov_009d:0f7c | 0x19EEA | 609 | — |  | NEW |  |  | new port |  | — | not a routine: the effect-name strings before Display :103a (EffectLabel.* in CotabTextCatalog, CampScreens Display) — strings |
| tpov_009d:103a | 0x19FA8 | 502 | 0x187ED | see `camp.md` Display | CHANGED-logic med | W | SpellPageLayout.CentredTitle, GameText._effectLabels, SpellLists.CampScreens | variant | 459 → 502 instructions (+62 / −19), 6 new branches, calls +6 (1 to Curse-only routines) −2 | W | CampScreens, CampSpells.CotabExtraLabelledEffects, CampSpells; oracle + test |
| tpov_009d:14d5 | 0x1A443 | 82 | 0x18C22 | see `camp.md` Camp menu | CHANGED-calls | W | SpellLists.CampScreens, RestUi.ClearMessages, RestUi.Magic | small variant | same code, calls +1 (1 to Curse-only routines) −1 | W | CampScreens.Magic (Cast/Memorize/Scribe/Display/Rest); same body, Curse's Display :103a in CampScreens (s131) — camp Magic menu dispatch |
| tpov_009d:158d | 0x1A4FB | 104 | 0x18CDA | see `camp.md` Alter | CHANGED-layout | W | RestUi.Order, CampParty, CampParty.MoveUp | reuse + Curse layout | same code, 20 record field offsets | W | PoR port (same code) |
| tpov_009d:16e5 | 0x1A653 | 84 | 0x18E32 | see `camp.md` Alter | CHANGED-layout | W | RestUi.Order, CampParty, CampParty.MoveDown | reuse + Curse layout | same code, 18 record field offsets | W | PoR port (same code) |
| tpov_009d:1864 | 0x1A7D2 | 102 | 0x18FB1 | see `camp.md` Order | CHANGED-constants | W | SpellLists.CampScreens, RestUi.Order | small variant | same code, 1 constant | W | RestUi.Order on Curse; diff is only the moved menu table and DS cells (6520 current) — camp Order: pick and place party members |
| tpov_009d:19c9 | 0x1A937 | 136 | 0x19116 | see `camp.md` Drop | CHANGED-layout | W | SpellLists.CampScreens, RestUi.Drop, CampParty | reuse + Curse layout | same code, 3 record field offsets | W | PoR port (same code) |
| tpov_009d:1b7b | 0x1AAE9 | 146 | 0x192C8 | see `camp.md` Speed | CHANGED-minor | W | SpellLists.CampScreens, RestUi.Speed, CampParty | small variant | 144 → 146 instructions (+2 / −0) | W | CotabLoadResult.Ds4FD7 |
| tpov_009d:1d38 | 0x1ACA6 | 198 | 0x1948A | see `camp.md` Camp menu | CHANGED-logic med | W | SpellLists.CampScreens, RestUi.PicsLine, RestUi.Alter | variant | 198 → 198 instructions (+10 / −10), calls reordered | W | retired s197 (the shell's Alter ANIM on DS:4FD8, ShellAlter; the Pics menu gone) |
| tpov_009d:1f02 | 0x1AE70 | 13 | — |  | NEW |  |  | new port | FIX: member status okay test (`cotab-fix.md`) | W | CampFix.CanCast |
| tpov_009d:1f22 | 0x1AE90 | 73 | — |  | NEW |  |  | new port | FIX: memorised cure pool (`cotab-fix.md`) | W | CampFix.RollMemorised |
| tpov_009d:1fdd | 0x1AF4B | 70 | — |  | NEW |  |  | new port |  | W | CampFix.RollSlots |
| tpov_009d:208f | 0x1AFFD | 33 | — |  | NEW |  |  | new port | FIX: missing HP sum (`cotab-fix.md`) | W | CampFix.Missing |
| tpov_009d:20ed | 0x1B05B | 142 | — |  | NEW |  |  | new port |  | W | CampFix.RestMinutes |
| tpov_009d:2280 | 0x1B1EE | 63 | — |  | NEW |  |  | new port |  | W | CampFix.HandOut |
| tpov_009d:2338 | 0x1B2A6 | 68 | — |  | NEW |  |  | new port | camp FIX (`cotab-fix.md`) | W | CampCare.Fix, CampCare, CampFix.Run |
| tpov_009d:242b | 0x1B399 | 206 | 0x196A0 | camp menu | CHANGED-logic med | W | PorProgram.CampMenu, VenueScreens, VenueScreens.TakeItems | variant | 154 → 206 instructions (+52 / −0), 2 new branches, calls +5 (1 to Curse-only routines) | W | CampScreens, ClientPlayer, EclVm.RunCampCommand; test |
| tpov_009d:2610 | 0x1B57E | 4 | 0x1980A | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_00a1, segment 31ec, GAME.OVR 0x1B731–0x1FBC0: files & saves (20 routines: SAME 1, CHANGED 8, NEW 11)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00a1:0000 | 0x1B731 | 9 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_00a1:001e | 0x1B74F | 36 | — |  | NEW |  |  | new port |  | W | CotabHillsfarImport.Name / CotabAddSources (C string at +4 read as the name) — ASCIIZ name at file +4 to Pascal string (Add scan, LoadChar Hillsfar) |
| tpov_00a1:008b | 0x1B7BC | 377 | — |  | NEW |  |  | new port | character list scan for Add (save and character files) | W | CotabAddSources.List, CotabTextCatalog, CotabRosterFiles.List |
| tpov_00a1:0465 | 0x1BB96 | 169 | — |  | NEW |  |  | new port |  | W | CotabAddSources, PartyMenuFlow, CotabRosterFiles.List |
| tpov_00a1:0655 | 0x1BD86 | 381 | — |  | NEW |  |  | new port |  | N | DOS save-path/drive check with floppy disk-swap prompts and IOResult retries; the host's save folder replaces it — save path check: drive letter, insert-disk question, DOS error retry |
| tpov_00a1:09fd | 0x1C12E | 50 | 0x1E315 | icon picture build: head ORed into the body (EGA OR / AND) | CHANGED-logic `low` | W | CombatArt.Party, CombatArt.Or | variant | 121 → 50 instructions (+0 / −71) | W | CombatArt.Party/CombatArt.Or (EGA path: head pixels ORed into body); Curse keeps only the EGA OR/AND branch — icon build: OR head picture bytes, AND masks (EGA only) |
| tpov_00a1:0a90 | 0x1C1C1 | 183 | 0x1E468 | combat icon: builds the record's icon in slot 0xBF through scratch slot 11 | CHANGED-constants | W | CombatArt.Party, CombatScreen.Icon | small variant | same code, 4 array base not in the data maps, 11 record field offsets, 1 constant | W | CotabSaveGame; oracle |
| tpov_00a1:0c90 | 0x1C3C1 | 63 | — |  | NEW |  |  | new port |  | W | ClientPlayer.CotabSaved (removed s194), PartyMenuFlow.CotabDrop, CotabMenuHooks.RosterDeletes; test |
| tpov_00a1:0dfc | 0x1C52D | 546 | 0x1E684 | character save (roster file) | CHANGED-logic `low` | W | PorRoster, PorRoster.Save, HallTrainer.HallHooks | variant | 396 → 546 instructions (+256 / −106), 16 new branches, calls +28 (4 to Curse-only routines) −11 | W | PartyMenuFlow.CotabRemove, PartyMenuFlow.CotabWriteRoster, PartyMenuFlow.CotabCreate; oracle |
| tpov_00a1:13ae | 0x1CADF | 108 | — |  | NEW |  |  | new port |  | W | CotabHillsfarImport.FromFolder |
| tpov_00a1:14b3 | 0x1CBE4 | 901 | — |  | NEW |  |  | new port | PoR record conversion (nested in LoadChar; `cotab-por-import.md`) | W | CotabAddSources.LoadPool, CotabPorImport, Transfers |
| tpov_00a1:1f35 | 0x1D666 | 230 | — |  | NEW |  |  | new port | Hillsfar merge (`cotab-por-import.md`) | W | CotabHillsfarImport, CotabHillsfarImport.MergeRecord, PartyMenuFlow; test |
| tpov_00a1:22a0 | 0x1D9D1 | 1438 | 0x1EAD2 | character load (roster file) | CHANGED-logic med | W | PorRoster, PorRoster.Load | variant | LoadChar: character load, Curse / PoR / Hillsfar files (`cotab-por-import.md`); 347 → 1438 instructions (+1182 / −91), 33 new branches, calls +93 (23 to Curse-only routines) −8 | W | CotabAddSources, CotabHillsfarImport, CotabPorImport; test |
| tpov_00a1:329c | 0x1E9CD | 268 | 0x1EEAA | monster loader (MON<d>CHA / ITM / SPC) | CHANGED-logic med | W | EncounterHost.LoadMonsterRecord | variant | 341 → 268 instructions (+2 / −75), calls −2 | W | EclVm.DoAddNpcCotab, EclVm, EclProfiles; test |
| tpov_00a1:357d | 0x1ECAE | 41 | — |  | NEW |  |  | new port |  | W | CombatScreen, EclVm.DoAddNpcCotab, IEclHost |
| tpov_00a1:360a | 0x1ED3B | 98 | 0x1F42C | see `start-menu.md` 4. Add, Remove, Drop, View | CHANGED-logic | W | PorParty.RefreshOnLoad, HallScreens.Run, CombatScreen.Icon | variant | 99 → 98 instructions (+7 / −8), 1 new branch, calls +1 (1 to Curse-only routines) −1 | W | CotabPorImport.RecalcLoad, CotabVmHooks, PartyMenuFlow.CotabAdd; test |
| tpov_00a1:37b5 | 0x1EEE6 | 577 | 0x1F5E8 | game load (from the party menu) | CHANGED-logic med | W | PorTextCatalog, PorGame.LoadAtPartyMenu, PorGame.Loaded, PorGame.ReloadSavedMap (s48: a hall Load reloads the marker slots) | variant | 658 → 577 instructions (+98 / −179), 10 new branches, calls +8 (5 to Curse-only routines) −29 | W | HallBeginLoadedException, EclVm.CotabLoadRecalc, CotabSaveGame; test |
| tpov_00a1:3dab | 0x1F4DC | 64 | — |  | NEW |  |  | new port |  | W | CotabSaveGame.RoomNeeded (0x1A6 a member, 0x3F an item, 9 an effect), asked by ClientPlayer.SaveCotab — save size: bytes for members, items, effects |
| tpov_00a1:3f5e | 0x1F68F | 531 | 0x1FD3E | game save | CHANGED-logic med | W | PorSaveGame.Build, PorParty.Save, PorGame.UnstartedSave | variant | 539 → 531 instructions (+156 / −164), 8 new branches, calls +15 (4 to Curse-only routines) −21 | W | CampScreens, ClientPlayer, ClientPlayer.SaveCotab; test |
| tpov_00a1:448b | 0x1FBBC | 4 | 0x203C6 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_00a7, segment 3635, GAME.OVR 0x1FFE7–0x256A0: party menu & creation, spells & effects (20 routines: SAME 2, CHANGED 16, NEW 2)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00a7:0000 | 0x1FFE7 | 15 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_00a7:003c | 0x20023 | 76 | 0x1997F | free a creature record | CHANGED-logic | N | PorTextCatalog | not ported (N) | 73 → 76 instructions (+7 / −4) | — |  |
| tpov_00a7:01cc | 0x201B3 | 449 | 0x19AE0 | party menu / hall menu | CHANGED-logic med | W | PorTextCatalog, PorGame.LoadInMenu, PorGame.LoadInHall | variant | 334 → 449 instructions (+149 / −34), 29 new branches, calls +16 (9 to Curse-only routines) −1 | W | ClientPlayer, HallBeginLoadedException, PartyMenuFlow.RunCotab; oracle + test |
| tpov_00a7:0752 | 0x20739 | 2873 | 0x19EEB | Create: character creation | CHANGED-logic med | W | HallTrainer.HallHooks, ModifyRequest.PartyMenuFlow, PartyMenuFlow.Create | variant | 2498 → 2873 instructions (+430 / −55), 18 new branches, calls +25 (1 to Curse-only routines) −1 | W | CotabCharacterCreation, PartyMenuFlow.CotabCreate, CotabTextCatalog; oracle + test |
| tpov_00a7:24ee | 0x224D5 | 52 | 0x11134 | effect handler 90 | CHANGED-logic `low` | W | EffectHandlers.CallMoreHandlers, EffectHandlers.ConSaveBonus | variant | 46 → 52 instructions (+20 / −14), 6 new branches | W | CotabModify.ConAdjust |
| tpov_00a7:25da | 0x225C1 | 111 | 0x1B8B6 | see `start-menu.md` Drop | CHANGED-logic | W | HallTrainer.HallHooks, PartyMenuFlow.Drop, PartyMenuItem.PartyMenu | variant | 105 → 111 instructions (+6 / −0), calls +2 (1 to Curse-only routines) | W | PartyMenuFlow.CotabDrop |
| tpov_00a7:26f2 | 0x226D9 | 120 | — |  | NEW |  |  | new port |  | W | CotabModify field redraw via PartyMenuFlow.CotabModifyEntry; CotabCharacterCreationProgramTests modify oracle — Modify field redraw: ability line (0-5), HP (6), name (7) |
| tpov_00a7:2830 | 0x22817 | 1290 | 0x1BA1E | Modify | CHANGED-logic `low` | W | HallTrainer.HallHooks, IconRequest.ModifyRequest, ModifyRequest.PartyMenuFlow | variant | 801 → 1290 instructions (+616 / −127), 57 new branches, calls +16 (6 to Curse-only routines) −8 | W | CotabModify, CotabRulesCheck, PartyMenuFlow.CotabModifyEntry; oracle + test |
| tpov_00a7:3648 | 0x2362F | 376 | 0x1C9EC | see `start-menu.md` Add | CHANGED-logic `low` | W | HallTrainer.HallHooks, PartyMenuFlow.Add, PartyMenuItem.PartyMenu | variant | 205 → 376 instructions (+176 / −5), 22 new branches, calls +16 (1 to Curse-only routines) −2 | W | CotabAddSources, PartyMenuFlow.CotabAdd, CotabStartMenu.AddTest |
| tpov_00a7:3a25 | 0x23A0C | 104 | 0x1CC10 | see `start-menu.md` Remove | CHANGED-logic | W | HallScreens.Run, HallTrainer.HallHooks, PartyMenuFlow.Remove | variant | 95 → 104 instructions (+13 / −4), 1 new branch | W | PartyMenuFlow.CotabDrop, PartyMenuFlow.CotabRemove, EclOpcodes; oracle + test |
| tpov_00a7:3b7c | 0x23B63 | 102 | 0x1CE5E | icon editor: preview draw (recoloured icon) | SAME | W | DrawIconPair | reuse | data / strings moved (7) | W | PoR port (same code) |
| tpov_00a7:3c5b | 0x23C42 | 200 | 0x1CF3D | icon recolour into slot 12 from the record | CHANGED-logic | W | CombatArt | variant | 206 → 200 instructions (+0 / −6) | W | oracle |
| tpov_00a7:3ec6 | 0x23EAD | 706 | 0x1D1AC | icon editor | CHANGED-logic | W | Program, CharacterPageRequest.IconRequest, PartyMenuFlow.EditIcon | variant | 713 → 706 instructions (+40 / −47), 2 new branches, calls +3 (1 to Curse-only routines) −4; s118: Curse port in `PartyMenuFlow.Cotab` (`cotab-start-menu.md`) | W | ClientPlayer, PartyMenuFlow.CotabCreate, PartyMenuFlow.CotabIconMenu; oracle + test |
| tpov_00a7:45c1 | 0x245A8 | 92 | 0x1D8B0 | see `start-menu.md` 3. Create | CHANGED-logic `low` | W | CharacterModify.HpMinimum, CharacterCreation.Roll, CharacterCreation.ConHpBonus | variant | 44 → 92 instructions (+55 / −7), 14 new branches | W | CotabHillsfarImport.ConHpBonus, CotabModify.MinHp, CotabTraining.ConBonus |
| tpov_00a7:46ba | 0x246A1 | 88 | 0x1D932 | see `start-menu.md` Modify | CHANGED-layout | W | CharacterModify.HpMinimum | reuse + Curse layout | same code, 2 record field offsets | W | CotabModify.MinHp |
| tpov_00a7:4793 | 0x2477A | 243 | 0x1DA0B | see `start-menu.md` Modify | CHANGED-logic `low` | W | CharacterModify.HpMaximum | variant | 176 → 243 instructions (+141 / −74), 11 new branches, calls +1 −1 | W | CotabModify.MaxHp |
| tpov_00a7:49e0 | 0x249C7 | 98 | 0x1DBB4 | see `start-menu.md` 3. Create | CHANGED-logic `low` | W | CharacterCreation.Roll, CharacterCreation.RollFirstLevelHp, Entry.HitDice | variant | 73 → 98 instructions (+49 / −24), 11 new branches, calls +1 | W | CotabCharacterCreation.Roll, CotabTraining.HitDice |
| tpov_00a7:4ae0 | 0x24AC7 | 127 | 0x1DC6C | see `training.md` Train Character | CHANGED-layout | W | Entry.Train, Entry.Pay | reuse + Curse layout | same code, 4 record field offsets | W | CotabTraining.Pay |
| tpov_00a7:4d07 | 0x24CEE | 900 | 0x1C32D | Train Character (level up) | CHANGED-logic med | W | PorTextCatalog, HallText.HallScreens, HallScreens.Train | variant | 623 → 900 instructions (+287 / −10), 55 new branches, calls +1 (1 to Curse-only routines) −1 | W | CotabHillsfarImport, CotabHillsfarImport.DemiHumanLimit, CotabHillsfarImport.TrainSilently; oracle + test |
| tpov_00a7:56b5 | 0x2569C | 4 | 0x1DDD3 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_00ac, segment 3ba1, GAME.OVR 0x2593F–0x26F50: end game (11 routines: SAME 1, CHANGED 1, NEW 9)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00ac:0000 | 0x2593F | 18 | — |  | NEW |  |  | new port |  | W | CotabEndGame.UnitFileOffset, IFireworksScreen; oracle + test |
| tpov_00ac:0030 | 0x2596F | 21 | — |  | NEW |  |  | new port |  | W | IFireworksScreen.GetPixel/PutPixel (CotabFireworksSurface); CotabFireworksProgramTests (cotab_endgame_oracle) — fireworks pixel read/write via INT 10h AH=0Ch/0Dh |
| tpov_00ac:0068 | 0x259A7 | 36 | — |  | NEW |  |  | new port |  | W | test |
| tpov_00ac:00b8 | 0x259F7 | 402 | — |  | NEW |  |  | new port |  | W | oracle |
| tpov_00ac:04f7 | 0x25E36 | 236 | — |  | NEW |  |  | new port |  | W | CotabFireworks.Step; CotabFireworksProgramTests sparks case (cotab_endgame_oracle) — fireworks spark step: move/draw 3 groups x 40 sparks |
| tpov_00ac:079b | 0x260DA | 75 | — |  | NEW |  |  | new port |  | W | CotabFireworks.Burst; CotabFireworksProgramTests sparks case (cotab_endgame_oracle) — fireworks burst: Life+1 spark steps, then put back pixels |
| tpov_00ac:085e | 0x2619D | 151 | — |  | NEW |  |  | new port |  | W | CotabFireworks.Path; CotabFireworksProgramTests path case (cotab_endgame_oracle) — fireworks rocket path (draw flag, steps, x/y/vx/vy) |
| tpov_00ac:09f4 | 0x26333 | 148 | — |  | NEW |  |  | new port |  | W | CotabEndScreens.Fireworks, CotabEndBursts, CotabFireworks |
| tpov_00ac:0b79 | 0x264B8 | 109 | 0x206A3 | end-game animation | CHANGED-calls | W | DelayRequest.Chained, EndGamePicture.EndGameAnimation, EndGame.FrameTime | small variant | same code, 1 constant, 1 local variable offset, 1 text; calls +1 (1 to Curse-only routines) −1 | W | ClientPlayer.HeldPictureFrame, ClientPlayer, CotabEndScreens; test |
| tpov_00ac:111c | 0x26A5B | 649 | — |  | NEW |  |  | new port | called by the ECL PROGRAM handler: the end-game sequence (its 28 messages) | W | ClientPlayer, CotabEndScreens, Program.cs; test |
| tpov_00ac:160d | 0x26F4C | 4 | 0x20F93 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_00af, segment 3d03, GAME.OVR 0x2705D–0x2A9C5: items & treasure (32 routines: SAME 3, CHANGED 18, NEW 11)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00af:0000 | 0x2705D | 14 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_00af:0081 | 0x270DE | 535 | 0x21084 | see `start-menu.md` 3. Create | CHANGED-logic | W | PickRequest.SheetRequest, PartyMenuFlow.PortraitShown, PartyMenuFlow.View | variant | 495 → 535 instructions (+57 / −17), 3 new branches, calls +2 (2 to Curse-only routines) −3 | W | CotabTextCatalog.Image; oracle + test |
| tpov_00af:0596 | 0x275F3 | 79 | 0x21547 | see `start-menu.md` 4. Add, Remove, Drop, View | CHANGED-minor | W | ClientResources.Gender, CharacterView.Run, CharacterView.DropMoney | small variant | 75 → 79 instructions (+4 / −0) | W | CotabTextCatalog.CoinKey; oracle + test |
| tpov_00af:0697 | 0x276F4 | 330 | 0x21642 | see `start-menu.md` After every key but Exit | CHANGED-logic | W | CharacterView.Run, CharacterView.TradeMoney, CombatChooser.ChooseView | variant | 310 → 330 instructions (+20 / −0) | W | oracle |
| tpov_00af:09ae | 0x27A0B | 135 | 0x2193B | see `start-menu.md` Modify | CHANGED-logic | W | CombatSheet, CombatSheet.Build, DrawSheet | variant | 129 → 135 instructions (+6 / −0) | W | CombatSheet.Build: abilities via CreatureLayout.Cotab stride 2 (+0x11+2i), exceptional at Cotab offset; rest extra 0 args — character sheet ability lines and exceptional Strength |
| tpov_00af:0b70 | 0x27BCD | 303 | 0x21AED | View menu (character page) | CHANGED-logic med | W | Program, GameAction, HallScreens.Run, SpellLists.ShowMemorised, PartyMenuFlow.View | variant | 243 → 303 instructions (+60 / −0), 4 new branches, calls +11 (5 to Curse-only routines) −1 | W | CharacterView, CombatChooser, CombatMsg; oracle + test |
| tpov_00af:0ec1 | 0x27F1E | 102 | 0x21DAA | see `camp.md` View from the camp, shop, temple and loot menu | CHANGED-minor | W | CharacterView, CharacterView.ProgramItems, CharacterView.SellOnPage | small variant | 100 → 102 instructions (+2 / −0) | W | CharacterView (View) on Curse; only an extra 0 display argument; CotabItemsProgramTests view case (cotab_items_oracle) — View screen page loop from camp, shop, temple, loot |
| tpov_00af:10a6 | 0x28103 | 511 | — |  | NEW |  |  | new port | item record debug display: unreachable (V is no hotkey; the list loops on extended keys; DOSBox-X s148, cotab-items.md) | N | developer page, unreachable in play: V is no hotkey of the Items line and the list loops on extended keys (DOSBox-X s148, cotab-items.md) |
| tpov_00af:1583 | 0x285E0 | 549 | 0x21F32 | View's Items page (Ready, Use, Trade, Drop, Halve, Join, Sell, Id) | CHANGED-logic | W | Program, CombatChooser.Choose, SheetRequest.CharacterPageRequest, ItemCommands.Ready, ItemCommands.Drop, CharacterView.ProgramItems, TradeContext.ItemHandler, TradeContext.ItemEffects | variant | 566 → 549 instructions (+14 / −31), 2 new branches, calls +2 (2 to Curse-only routines) −4 | W | FightItemScreens, FightItemScreens.ItemsEntriesCotab, FightItemScreens.Use; oracle |
| tpov_00af:1b04 | 0x28B61 | 342 | — |  | NEW |  |  | new port |  | W | CotabVmHooks, PartyMenuFlow, TradeContext.CotabItemRules; oracle + test |
| tpov_00af:1ed6 | 0x28F33 | 200 | 0x2250A | Ready / unready an item (refusals: cursed, class, slot, hands; item handler 0x2AEEA) | CHANGED-logic | W | CombatChooser.Attach, PartyMenuFlow.View, CharacterView, ItemCommands.Ready (s51: the slot-taken words name the item in the slot; hands full quiet for a computer-controlled creature in a fight) | variant | 208 → 200 instructions (+2 / −10), calls +2 (2 to Curse-only routines) −2 | W | PartyMenuFlow, TradeContext.CotabItemRules, CotabItemHandler.Ready; oracle + test |
| tpov_00af:211c | 0x29179 | 61 | 0x2276E | see `camp.md` View from the camp, shop, temple and loot menu | SAME | W | PorTextCatalog.Overlay, CharacterView, CharacterView.TradeItem | reuse | data / strings moved (8) | W | PoR port (same code) |
| tpov_00af:21d5 | 0x29232 | 63 | 0x22827 | see `camp.md` Halve | SAME | W | CharacterView, CharacterView.Halve, CombatMsg | reuse | data / strings moved (1) | W | PoR port (same code) |
| tpov_00af:2285 | 0x292E2 | 154 | 0x228D7 | see `camp.md` Halve | CHANGED-layout | W | CharacterView, CharacterView.ProgramItems, FightItemScreens.Use | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_00af:2478 | 0x294D5 | 263 | 0x22AC4 | see `camp.md` Magic menu | CHANGED-logic med | W | CombatMsg, TradeContext.UseItem, CombatChooser.ChooseScrollSpell | variant | 180 → 263 instructions (+86 / −3), 9 new branches, calls +10 (4 to Curse-only routines) | W | CombatChooser, CotabSpellLists, FightItemScreens.Use; oracle |
| tpov_00af:27c2 | 0x2981F | 89 | 0x22D28 | see `camp.md` Sell and Id over the Items page | CHANGED-logic `low` | W | CharacterView.SellOnPage, TradeContext.TalkOverItemsPage, Draw | variant | 179 → 89 instructions (+2 / −92), calls −9 | W | ShopRules.SellPrice / Sell via CharacterView.SellOnPage: same price, the deal question, pp / gp split, pool on overload (the ledger's -92 instructions come from the split) — shop Sell: price offer, deal question, pay or put in the pool |
| tpov_00af:28a2 | 0x298FF | 92 | — |  | NEW |  |  | inner entry | called from tpov_009d:07c2 (xrefs s151): a called routine without a frame prologue | — |  |
| tpov_00af:29fb | 0x29A58 | 227 | — |  | NEW |  |  | new port |  | — | not a routine: the Id box's message strings before :2a29 (used by CharacterView.IdentifyOnPage) — strings |
| tpov_00af:2a29 | 0x29A86 | 193 | 0x22F8C | shop Id box | CHANGED-logic | W | CharacterView.IdentifyOnPage, CharacterView.Identify, TradeContext.TalkOverItemsPage | variant | 187 → 193 instructions (+6 / −0) | W | CharacterView.IdentifyOnPage/Identify; Curse change is only extra 0 display arguments — shop Id box: price, deal, reveal item |
| tpov_00af:2c10 | 0x29C6D | 228 | — |  | NEW |  |  | new port | coin type pick for a trade | — | not a routine: the coin trade's prompt strings before :2c3e (PartyMenuFlow.Coins) — strings |
| tpov_00af:2c3e | 0x29C9B | 205 | — |  | NEW |  |  | new port |  | W | is PoR 0x23190 (TradeMoney) on Curse offsets (+0xFB coins); PartyMenuFlow.Coins / CharacterView.TradeMoney — trade coins to another member: pick target, coin kind, amount |
| tpov_00af:2e44 | 0x29EA1 | 302 | 0x23190 | see `start-menu.md` 4. Add, Remove, Drop, View | CHANGED-minor med | W | PorTextCatalog.Overlay, PartyMenuFlow.Coins, CharacterView | small variant | 305 → 302 instructions (+0 / −3) | W | tail of :2c3e (PoR 0x23190); PartyMenuFlow.Coins on Curse's money offsets — coin trade tail: amount, weight check, transfer |
| tpov_00af:2f97 | 0x29FF4 | 267 | 0x234E1 | see `start-menu.md` 4. Add, Remove, Drop, View | CHANGED-constants | W | Program, SheetRequest.CharacterPageRequest, CharacterPageRequest.PickRows | small variant | same code, 1 array base not in the data map, 4 record field offsets, 1 constant, 2 local variable offsets, 2 text | W | FightItemScreens.DropMoney / CharacterPageRequest.PickRows; diff only Curse money offsets (+0xFB) — drop coins: coin kind list and amount |
| tpov_00af:324b | 0x2A2A8 | 45 | 0x23795 | see `camp.md` View from the camp, shop, temple and loot menu | CHANGED-layout | W | TradeRules.GiveItem, ShopRules.CanCarry, ShopRules.GiveCopy | reuse + Curse layout | same code, 2 record field offsets | W | VenueScreens.CotabBuy, BuyResult.Buy; oracle |
| tpov_00af:32cf | 0x2A32C | 71 | 0x23819 | party member selection (Home / End; any other key → the first member) | CHANGED-layout | W | PartySelection.Select | reuse + Curse layout | same code, 12 record field offsets | W | ClientPlayer.HorizontalMenu, PartyMenuFlow; oracle |
| tpov_00af:33ae | 0x2A40B | 44 | 0x238F8 | see `shop-format.md` Gold total | CHANGED-layout | W | Money, Money.CharacterGold | reuse + Curse layout | same code, 1 record field offset | W | CotabHillsfarImport.CoinValueInGold, CotabTraining.Gold, CotabVenues.Pay |
| tpov_00af:347c | 0x2A4D9 | 157 | 0x239D6 | spell list window (type, action) | CHANGED-logic med | W | PorTextCatalog, HallScreens.Learn, CombatChooser.ChooseSpell | variant | 164 → 157 instructions (+12 / −19), 4 new branches, calls +3 (3 to Curse-only routines) −2 | W | SpellLists, CampScreens, CombatChooser.CotabCastRows; oracle + test |
| tpov_00af:35f0 | 0x2A64D | 37 | — |  | NEW |  |  | new port |  | W | FightItemScreens.HealShownCotab, FightItemScreens |
| tpov_00af:3655 | 0x2A6B2 | 30 | — |  | NEW |  |  | new port |  | W | FightItemScreens.CureShownCotab |
| tpov_00af:36d7 | 0x2A734 | 91 | — |  | NEW |  |  | new port | View menu: a heal ability (whom-to-heal prompt) | W | CharacterView.PaladinHeal, CotabPaladin, CotabPaladin.Heal; oracle + test |
| tpov_00af:37ec | 0x2A849 | 145 | — |  | NEW |  |  | new port | View menu: a cure ability (whom-to-cure prompt) | W | CharacterView.PaladinCure, CotabPaladin, CotabPaladin.Cure |
| tpov_00af:3964 | 0x2A9C1 | 4 | 0x23B47 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_00b6, segment 409a, GAME.OVR 0x2AD56–0x2BC36: camp (16 routines: SAME 4, CHANGED 11, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00b6:0000 | 0x2AD56 | 9 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_00b6:001e | 0x2AD74 | 248 | 0x23DCC | see `camp.md` The camp: rest, magic, save and alter (Pool of Radiance, DOS v1.3) | CHANGED-layout | W | PorGame, GameClock.Advance, AreaLoop.EffectTimeout | reuse + Curse layout | same code, 16 record field offsets | W | IEclHost |
| tpov_00b6:0317 | 0x2B06D | 69 | 0x240BE | see `camp.md` Rest-time arithmetic | CHANGED-layout | W | GameClock.Advance, GameClock.Normalise, CampState.CampTime | reuse + Curse layout | same code, 3 record field offsets | W | IEclHost, EclAreaLoopRules.ClockFirstCell |
| tpov_00b6:03c8 | 0x2B11E | 19 | 0x2416F | see `camp.md` Rest → | SAME | W | CampTime, CampState.CampTime, CampTime.Validate | reuse | data / strings moved (8) | W | PoR port (same code) |
| tpov_00b6:03fa | 0x2B150 | 67 | 0x241A1 | see `camp.md` Rest → | CHANGED-constants | W | PorGame, GameClock, GameClock.Advance | small variant | same code, 2 record field offsets, 2 constants | W | EclOpcodes, IEclHost, EclAreaLoopRules.SearchModeCell; test |
| tpov_00b6:049f | 0x2B1F5 | 92 | 0x24246 | see `camp.md` Rest → | SAME | W | CampTime, CampState.CampTime, CampTime.Decrement | reuse | data / strings moved (11) | W | PoR port (same code) |
| tpov_00b6:058a | 0x2B2E0 | 54 | 0x24331 | rest-time two-digit number text | SAME | W | CampTime.TwoDigits, CampScreens.RestUi.Two | reuse | data / strings moved (1) | W | PoR port (same code) |
| tpov_00b6:0615 | 0x2B36B | 110 | 0x243BC | see `camp.md` Rest → | CHANGED-logic | W | RestUi.Draw, CampTime.TwoDigits, ICampRestUi | variant | 102 → 110 instructions (+8 / −0) | W | RestUi.Draw / CampTime.TwoDigits; Curse change is only an extra 0 argument to the text calls — rest-time display (days, hours, mins) |
| tpov_00b6:0751 | 0x2B4A7 | 131 | 0x244ED | see `camp.md` Rest-time menu | CHANGED-constants | W | ChoiceRequest.LeftAnswer, RestUi.ChooseRestTime, ICampRestUi | small variant | same code, 6 constants, 1 local variable offset, 2 text | W | RestUi.RestMenu, CotabTextCatalog; oracle + test |
| tpov_00b6:08a1 | 0x2B5F7 | 65 | 0x2463D | see `camp.md` Rest → | CHANGED-logic | W | RestUi.PartyHealed, CampState.HealTicks, ICampRestUi | variant | 61 → 65 instructions (+5 / −1), 1 new branch | W | RestUi.PartyHealed, RestUi, ICampRestUi; test |
| tpov_00b6:0960 | 0x2B6B6 | 68 | 0x246F1 | see `camp.md` Rest → | CHANGED-constants | W | ICampRestUi, CampRest.PrepTick, CampSpells | small variant | same code, 1 array base not in the data map, 4 record field offsets, 1 constant, 1 text | W | RestUi.SpellMessage, CampSpells, CampSpells.SlotCount; oracle + test |
| tpov_00b6:0a22 | 0x2B778 | 105 | 0x247B3 | see `camp.md` Rest → | CHANGED-minor | W | ICampRestUi, CampRest.PrepTick, CampSpells | small variant | 103 → 105 instructions (+2 / −0) | W | CampSpells.FinishScribe; oracle |
| tpov_00b6:0b4d | 0x2B8A3 | 68 | 0x248D6 | see `camp.md` Rest → | CHANGED-logic | W | CampState.PrepTimers, CampRest.Run, CampRest.PrepTick | variant | 63 → 68 instructions (+5 / −0), 1 new branch | W | CampRest.PrepTick (Cotab: timer lowered only above 0) + CampTests (s150) — rest tick: per-member prep timer, finish scribing then memorising |
| tpov_00b6:0c03 | 0x2B959 | 66 | 0x2497E | see `camp.md` Rest → | CHANGED-layout | W | CampRest.Run, CampRest.PrepBaseTick, CampSpells | reuse + Curse layout | same code, 5 record field offsets | W | PoR port (same code) |
| tpov_00b6:0cef | 0x2BA45 | 195 | 0x24A66 | rest loop | CHANGED-logic med | W | TradeContext.HoldPositionLine, SpellLists.CampScreens, CampScreens.Save | variant | 181 → 195 instructions (+15 / −1), 4 new branches | W | CampCare, RestUi, CampRest.CotabSafeTicksCell; test |
| tpov_00b6:0edc | 0x2BC32 | 4 | 0x24C2C | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_00ba, segment 4189, GAME.OVR 0x2BC99–0x2DE78: items & treasure (23 routines: SAME 6, CHANGED 16, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00ba:0000 | 0x2BC99 | 8 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_00ba:0019 | 0x2BCB2 | 12 | 0x24C89 | see `character-format.md` Strength code and carrying allowance (program read s12) | SAME | W | TradeRules.GiveCoins, Money, Money.CarryLimit | reuse |  | W | PoR port (same code) |
| tpov_00ba:0039 | 0x2BCD2 | 9 | 0x24CA9 | see `camp.md` View from the camp, shop, temple and loot menu | CHANGED-layout med | W | FightItemScreens.DropCoins, TradeRules.GiveCoins, Money | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_00ba:0053 | 0x2BCEC | 9 | 0x24CC3 | see `camp.md` View from the camp, shop, temple and loot menu | CHANGED-layout med | W | TradeRules.GiveCoins, Money | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_00ba:006d | 0x2BD06 | 31 | 0x24CDD | see `camp.md` View from the camp, shop, temple and loot menu | CHANGED-layout | W | CharacterView.SellOnPage, Money, Money.Overloaded | reuse + Curse layout | same code, 2 record field offsets | W | CotabHillsfarImport.GivePlatinum, ShopRules.Share |
| tpov_00ba:00c1 | 0x2BD5A | 51 | 0x24D31 | see `shop-format.md` Gold total | SAME | W | Money, Money.PoolGoldTotal | reuse | data / strings moved (4) | W | CotabVenues.Pay |
| tpov_00ba:0149 | 0x2BDE2 | 31 | 0x24DB9 | see `shop-format.md` Paying | CHANGED-layout | W | Money, Money.SetCharacterGold | reuse + Curse layout | same code, 3 record field offsets | W | CotabVenues.Pay |
| tpov_00ba:019e | 0x2BE37 | 34 | 0x24E0E | see `shop-format.md` Money | SAME | W | Money, Money.SetPoolGold | reuse | data / strings moved (6) | W | PoR port (same code) |
| tpov_00ba:021c | 0x2BEB5 | 53 | 0x24E8C | see `shop-format.md` Add platinum | CHANGED-layout | W | Money, Money.AddPlatinum | reuse + Curse layout | same code, 2 record field offsets | W | CotabHillsfarImport.GivePlatinum |
| tpov_00ba:02ad | 0x2BF46 | 192 | 0x24F1D | see `camp.md` View from the camp, shop, temple and loot menu | CHANGED-minor | W | PartyMenuFlow.Coins, AmigaView.Number, AmigaView.AmountLength | small variant | 188 → 192 instructions (+4 / −0) | W | PartyMenuFlow.Coins / TextRequest number entry; Curse change is only extra 0 display arguments — number entry for a coin amount (max-length check) |
| tpov_00ba:046b | 0x2C104 | 71 | 0x250D5 | see `camp.md` View from the camp, shop, temple and loot menu | CHANGED-layout | W | CharacterView.TradeMoney, PartyMenuScreen.HandOver, TradeRules.GiveCoins | reuse + Curse layout | same code, 5 record field offsets, 1 local variable offset | W | PoR port (same code) |
| tpov_00ba:0527 | 0x2C1C0 | 79 | 0x25191 | see `combat-format.md` Loot menu | CHANGED-constants | W | TradeContext.SubRoutine, CoinTexts.MoneyScreens, MoneyScreens.Pool | small variant | same code, 6 record field offsets, 1 constant | W | MoneyScreens.Pool; diff only Curse record offsets (NPC +0xF7, coins +0xFB) served by CreatureLayout.Cotab — Pool: move all members' coins to the pool |
| tpov_00ba:05ff | 0x2C298 | 30 | 0x25269 | see `shop-format.md` Shop menu | CHANGED-layout | W | IdentifyResult.Share | reuse + Curse layout | same code, 4 record field offsets | W | PoR port (same code) |
| tpov_00ba:0659 | 0x2C2F2 | 382 | 0x252C3 | see `combat-format.md` Loot menu | CHANGED-logic | W | TradeContext.SubRoutine, CoinTexts.MoneyScreens, MoneyScreens.Share | variant | 385 → 382 instructions (+2 / −5) | W | ShopRules.Share(cotab: the remainder coin tested as 1 coin) via MoneyScreens.Share (t.Cotab) + ShopRulesTests (s150) — Share: split pool among members, remainder coin by coin |
| tpov_00ba:0a19 | 0x2C6B2 | 49 | 0x2568A | see `combat-menu.md` View / Use | CHANGED-layout | W | CharacterView.DropMoney, FightItemScreens.DropMoney, FightItemScreens.DropCoins | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_00ba:0aa0 | 0x2C739 | 87 | 0x25711 | see `shop-format.md` Take | CHANGED-layout | W | MoneyScreens.Take, IdentifyResult.TakeMaximum, IdentifyResult.Take | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_00ba:0bab | 0x2C844 | 125 | 0x2581C | coin row parser: the picked row's coin kind and its amount-question label | SAME | W | PartyMenuFlow.Coins, MoneyScreens.Take, CombatChooser.ChooseCoins | reuse | data / strings moved (7) | W | PoR port (same code) |
| tpov_00ba:0d0a | 0x2C9A3 | 241 | 0x25974 | see `combat-format.md` After combat | CHANGED-logic med | W | TradeContext.SubRoutine, CoinTexts.MoneyScreens, MoneyScreens.Take, MoneyScreens.TakeMaximum (s48: the maximum is the pool up to 65535) | variant | 260 → 241 instructions (+0 / −19), calls +1 (1 to Curse-only routines) −2 | W | MoneyScreens.Take; Curse draws root:1330 in place of PoR's empty-titled window (same box); rest same — Take coins from the pool: kind list, amount |
| tpov_00ba:0f7b | 0x2CC14 | 30 | 0x25C07 | see `combat-format.md` After combat | SAME | W | TradeContext.PoolHasMoney, MoneyScreens.StayForMoney, VenueScreens.Shop | reuse | data / strings moved (4) | W | PoR port (same code) |
| tpov_00ba:0fcf | 0x2CC68 | 25 | 0x25C5B | see `item-format.md` Types 1–59, 73, 77, 93 | CHANGED-minor | W | TreasureMaker.PlusRoll | small variant | 27 → 25 instructions (+0 / −2) | W | TreasureMaker.PlusRollCotab (1-14 -> 1, 15-20 -> 2) + TreasureMakerTests (s150) — magic item plus roll |
| tpov_00ba:1007 | 0x2CCA0 | 781 | 0x25C99 | see `ecl-format.md` Encounters (program read 2026-11-17) | CHANGED-logic | W | EncounterHost.ItemMaker, TreasureMaker | variant | 826 → 781 instructions (+49 / −94), 7 new branches, calls +1 | W | TreasureMaker.MakeCotab (type branches, scroll levels 1d5, table entries, plus/save 1) + TreasureMakerTests (s150, cotab-program-tables.md 3) — random treasure item maker by type |
| tpov_00ba:1928 | 0x2D5C1 | 819 | 0x2663B | see `combat-format.md` Shop | CHANGED-logic | W | TradeContext.SubRoutine, CoinTexts.MoneyScreens, MoneyScreens.Appraise | variant | 809 → 819 instructions (+10 / −0) | W | MoneyScreens.Appraise; diff only gem/jewel offsets (+0x105/+0x107 via Money) and extra 0 display args — Appraise gems and jewels |
| tpov_00ba:21db | 0x2DE74 | 4 | 0x26EDF | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_00c2, segment 43a7, GAME.OVR 0x2DFB5–0x34AED: spells & effects, unplaced, explore & overland (117 routines: SAME 29, CHANGED 54, NEW 34)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00c2:0000 | 0x2DFB5 | 9 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_00c2:001e | 0x2DFD3 | 123 | — |  | NEW |  |  | new port |  | W | CotabTraining.CanCast, PartyMenuFlow.CotabLearnRows, CampSpells.CotabCastable; oracle |
| tpov_00c2:0211 | 0x2E1C6 | 193 | 0x270A2 | see `combat-menu.md` The combat screen (Client) | CHANGED-logic | W | HallScreens.Learn, ListRequest.Spell, ListRequest.SpellPageLayout | variant | 213 → 193 instructions (+0 / −20), calls −2 | W | oracle |
| tpov_00c2:03ed | 0x2E3A2 | 165 | 0x272A5 | see `combat-menu.md` The combat screen (Client) | CHANGED-constants | W | FightSpells.Castable, ListKind.ScrollList | small variant | same code, 5 array base not in the data maps, 2 constants | W | CotabSpellLists.Build (scroll modes 2/3/6 rows: no count, star, level heading); cotab_spelllist_oracle, CotabSpellListProgramTests — scroll spell list row builder: appends a row, a level heading when level changes |
| tpov_00c2:05b9 | 0x2E56E | 317 | — |  | NEW |  |  | new port |  | W | CotabSpellLists.Build modes 0/1/4/5 + FightSpells.CotabListHeadings; CotabSpellListProgramTests (420 cases) — spell list row builder: name, count, star; ordered by level |
| tpov_00c2:0912 | 0x2E8C7 | 76 | 0x27466 | scroll spell list (readable items) | CHANGED-logic | W | CampSpells.ScrollList, CampSpells.List | variant | 71 → 76 instructions (+5 / −0), 1 new branch | W | CotabSpellLists.Build mode 2 / Identifies (dual-class cleric test); CombatItemScreens scroll use; CotabSpellListProgramTests — scroll's spell list: identifies the scroll for the reader, rows through :03ed |
| tpov_00c2:09f4 | 0x2E9A9 | 44 | 0x27534 | scroll lists of modes 3 / 6: clears DS:477F / DS:4843, 0x27466 per readable item | CHANGED-layout | W | CampSpells.List | reuse + Curse layout | same code, 2 record field offsets | W | PoR port (same code) |
| tpov_00c2:0a74 | 0x2EA29 | 325 | 0x275B4 | see `combat-menu.md` The combat screen (Client) | CHANGED-logic `low` | W | FightSpells.Castable, FightSpells.MemorisedList, MonsterAi.CastSpell | variant | 154 → 325 instructions (+171 / −0), 8 new branches, calls +12 (8 to Curse-only routines) −4 | W | CotabTraining.Learnable, ClientPlayer, CombatChooser.CotabCastRows; oracle + test |
| tpov_00c2:0de5 | 0x2ED9A | 69 | 0x27741 | see `combat-menu.md` Cast , from the menu with no spell) | CHANGED-constants | W | FightSpells.AimAuto, FightSpells, FightSpells.Range | small variant | same code, 5 array base not in the data maps | W | oracle |
| tpov_00c2:0e92 | 0x2EE47 | 99 | 0x277EE | see `spells-effects.md` Duration | CHANGED-constants | W | FightSpells, FightSpells.Duration | small variant | same code, 2 array base not in the data maps | W | FightSpells.Duration (PoR's 0x277EE on Curse's spell table, FightSpells.Cotab.cs header); spell oracle cases — spell duration from the spell table (special ids 40/57/59/61/63) |
| tpov_00c2:0f7f | 0x2EF34 | 168 | 0x278DB | see `combat-menu.md` The combat screen (Client) | CHANGED-constants | W | PorTextCatalog, FightSpells, FightSpells.Around | small variant | same code, 7 array base not in the data maps, 1 record field offset | W | FightSpells |
| tpov_00c2:114d | 0x2F102 | 101 | 0x27AA9 | spell routine for spell 0 | CHANGED-constants | W | MemberPick, RestUi.PickTarget, RestUi.UseItem, SpellGlobals.Ds6DB5 (s51: the remembered target on the game memory, kept across View / Use; cleared when its member leaves the party, an original bug fixed by decision: SpellGlobals.MemberLeft / PartyReplaced) | small variant | same code, 1 array base not in the data map, 4 record field offsets | W | CampCast.PickFor, EffectHandlers, EffectHandlers.CotabSpecialPick; oracle + test |
| tpov_00c2:12e1 | 0x2F296 | 368 | 0x27C38 | cast a spell (pick, aim, routine call) | CHANGED-logic med | W | CampCast.Run, FightSpells.CastNow, FightMenu.CastNow, LootRules.Detect (s51: the loot menu's D 0x6605) | variant | 322 → 368 instructions (+52 / −6), 2 new branches, calls +4 −2 | W | CampScreens, CampScreens.CastHooks, CombatChooser.FlightCotab; oracle + test |
| tpov_00c2:1676 | 0x2F62B | 25 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabCone → CotabLine ctor (the cone's line set-up, tpov_011c:01a5); CotabHigh cone ids 84/92/98 oracle cases — cone helper: fills the line record (start, end) and starts the line walk |
| tpov_00c2:16b7 | 0x2F66C | 26 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabCone local Clamp (x 0..49, y 0..24); cotab-spells.md cone step 2 — clamps a map square to the combat map (x 0..49, y 0..24) |
| tpov_00c2:1702 | 0x2F6B7 | 73 | — |  | NEW |  |  | new port |  | W | FightSpells.Side |
| tpov_00c2:17cf | 0x2F784 | 356 | — |  | NEW |  |  | new port |  | W | FightSpells, FightSpells.CotabConeResidue, FightSpells.CotabCone; oracle + test |
| tpov_00c2:1b24 | 0x2FAD9 | 143 | 0x28799 | not in the PoR ledger | CHANGED-logic med | — | — | variant | 117 → 143 instructions (+43 / −17), 5 new branches, calls +1 −3 | W | FightSpells.CotabHoldTargets; oracle |
| tpov_00c2:1ca0 | 0x2FC55 | 75 | 0x27F67 | see `spells-effects.md` Spells | CHANGED-layout | W | FightSpells.CastOneSide, EffectTexts, EffectTexts.BySpell | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_00c2:1d60 | 0x2FD15 | 18 | 0x28027 | spell routine for spell 1 | CHANGED-layout | W | FightSpells.Routine | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_00c2:1d91 | 0x2FD46 | 19 | 0x28058 | spell routine for spell 2 | SAME | W | FightSpells.Routine | reuse | data / strings moved (3) | W | PoR port (same code) |
| tpov_00c2:1dbc | 0x2FD71 | 23 | 0x28083 | spell routine for spell 3 | SAME | W | OutsideEffectMessages.Show, CombatChooser.SpellEvent, RestUi.WithCastMessages | reuse | data / strings moved (5) | W | PoR port (same code) |
| tpov_00c2:1df8 | 0x2FDAD | 29 | 0x280BF | spell routine for spell 4 | SAME | W | FightSpells.Routine | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:1e3a | 0x2FDEF | 25 | 0x28101 | spell routine for spells 5, 11, 18, 22, 29 | SAME | W | RestUi.LootDetect, TakeSteps.Detect, FightSpells.Routine | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:1e74 | 0x2FE29 | 25 | 0x2813B | spell routine for spells 6, 7, 16, 17, 52, 53, 54 | SAME | W | FightSpells.Routine, EffectTexts.BySpell | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:1eb3 | 0x2FE68 | 25 | 0x2817A | spell routine for spell 8 | SAME | W | FightSpells.Routine, EffectTexts.BySpell | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:1ee1 | 0x2FE96 | 27 | 0x281A8 | spell routine for spell 9 | SAME | W | FightSpells.Routine | reuse | data / strings moved (3) | W | PoR port (same code) |
| tpov_00c2:1f2e | 0x2FEE3 | 79 | 0x281F5 | spell routine for spell 10 | CHANGED-layout | W | FightSpells.Routine, FightSpells.CharmPerson, EffectTexts.BySpell | reuse + Curse layout | same code, 3 record field offsets | W | PoR port (same code) |
| tpov_00c2:2005 | 0x2FFBA | 116 | 0x282BD | spell routine for spell 12 | CHANGED-logic med | W | FightSpells.Routine, FightSpells.Enlarge, FightSpells.Sleep | variant | 73 → 116 instructions (+49 / −6), 5 new branches, calls +4 (2 to Curse-only routines) −1 | W | FightSpells.CotabEnlarge |
| tpov_00c2:213a | 0x300EF | 62 | 0x28386 | spell routine for spell 13 | CHANGED-logic med | W | FightSpells.Routine | variant | 38 → 62 instructions (+32 / −8), 2 new branches, calls +3 (1 to Curse-only routines) −1 | W | FightSpells.CotabReduce |
| tpov_00c2:21da | 0x3018F | 34 | 0x283F0 | spell routine for spell 14 | CHANGED-logic med | W | FightSpells.Routine, EffectTexts.BySpell | variant | 40 → 34 instructions (+7 / −13), calls +1 (1 to Curse-only routines) | W | FightSpells.CotabFriends |
| tpov_00c2:2221 | 0x301D6 | 43 | 0x28451 | spell routine for spell 15 | CHANGED-minor | W | FightSpells.Routine | small variant | 41 → 43 instructions (+2 / −0) | W | FightSpells.CotabMagicMissile |
| tpov_00c2:2284 | 0x30239 | 25 | 0x284B1 | spell routine for spell 19 | SAME | W | FightSpells.Routine, EffectTexts.BySpell | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:22b2 | 0x30267 | 37 | 0x284DF | spell routine for spell 20 | CHANGED-logic med | W | FightSpells.Routine | variant | 23 → 37 instructions (+14 / −0), calls +2 | W | FightSpells.CotabRoutine via CotabAsPor (PoR's case 20 on Curse record); DS:72BA id 20, Modelled_routines_match_DS_72BA — spell 20 Shocking Grasp: casting level + 1d8 touch damage |
| tpov_00c2:2306 | 0x302BB | 122 | 0x28554 | not in the PoR ledger | CHANGED-logic | — | — | variant | 106 → 122 instructions (+16 / −0), calls +1 | W | FightSpells.CotabLowRoutine case 0x2306 → Sleep (DS:4CCD budget); Low_routines_match_DS_72BA (cotab-spells.md §8, §14) — spell 21 Sleep (ledger partner label wrong) |
| tpov_00c2:2444 | 0x303F9 | 35 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabHoldPerson; oracle |
| tpov_00c2:24a7 | 0x3045C | 25 | 0x28801 | spell routine for spell 24 | SAME | W | FightSpells.Routine, EffectTexts.BySpell | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:24e0 | 0x30495 | 25 | 0x2883A | spell routine for spell 25 | SAME | W | FightSpells.Routine, EffectTexts.BySpell | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:2519 | 0x304CE | 73 | 0x28873 | spell routine for spell 26 | CHANGED-layout | W | FightSpells.Routine, FightSpells.SlowPoison, EffectTexts.BySpell | reuse + Curse layout | same code, 3 record field offsets | W | PoR port (same code) |
| tpov_00c2:25cd | 0x30582 | 67 | 0x28927 | spell routine for spell 27 | CHANGED-layout | W | FightSpells.Routine, FightSpells.SnakeCharm, EffectTexts.BySpell | reuse + Curse layout | same code, 6 record field offsets | W | PoR port (same code) |
| tpov_00c2:2681 | 0x30636 | 36 | 0x289DB | spell routine for spell 28 | SAME | W | FightSpells.Routine | reuse | data / strings moved (4) | W | PoR port (same code) |
| tpov_00c2:26d4 | 0x30689 | 25 | 0x28A2E | spell routine for spells 30, 50 | SAME | W | FightSpells.Routine, EffectTexts.BySpell | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:270d | 0x306C2 | 25 | 0x28A67 | spell routine for spell 31 | SAME | W | FightSpells.Routine, EffectTexts.BySpell | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:2748 | 0x306FD | 39 | 0x28AA2 | spell routine for spell 32 | CHANGED-logic med | W | FightSpells.Routine, EffectTexts.BySpell | variant | 29 → 39 instructions (+12 / −2), calls +1 | W | EffectHandlers.CotabMirrorImage, FightSpells.CotabMirrorImage |
| tpov_00c2:27a6 | 0x3075B | 25 | 0x28AE4 | spell routine for spell 33 | SAME | W | FightSpells.Routine, EffectTexts.BySpell | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:27eb | 0x307A0 | 431 | 0x28B29 | spell routine for spell 34 | CHANGED-logic | W | FightSpells.MoreRoutine, FightSpells.StinkingCloud | variant | 402 → 431 instructions (+29 / −0), 4 new branches | W | CombatChooser, CotabCloud, FightSpells.CotabStinkingCloud |
| tpov_00c2:2c5b | 0x30C10 | 148 | 0x28F59 | spell routine for spell 35 | CHANGED-logic med | W | FightSpells.MoreRoutine, FightSpells.Strength | variant | 111 → 148 instructions (+52 / −15), 10 new branches, calls +2 (2 to Curse-only routines) −3 | W | FightSpells.CotabStrength |
| tpov_00c2:2e19 | 0x30DCE | 137 | 0x29087 | spell routine for spell 36 | CHANGED-constants | W | EffectTexts.BySpell, FightSpells.MoreRoutine, FightSpells.AnimateDead | small variant | same code, 19 record field offsets, 1 constant | W | FightSpells.CotabLowRoutine (Animate Dead, 84 slots cleared, handler 0x20); Low_routines_match_DS_72BA — spells 36/90 Animate Dead |
| tpov_00c2:2fc4 | 0x30F79 | 25 | 0x2922F | spell routine for spell 37 | SAME | W | FightSpells.MoreRoutine | reuse | data / strings moved (5) | W | PoR port (same code) |
| tpov_00c2:300a | 0x30FBF | 25 | 0x29275 | spell routine for spell 38 | SAME | W | EffectTexts.BySpell, FightSpells.MoreRoutine | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:3037 | 0x30FEC | 61 | 0x292A2 | see `spells-effects.md` Spells | SAME | W | FightSpells.MoreRoutine, FightSpells.CureDisease, FightSpells.Spell58 | reuse | data / strings moved (14) | W | FightSpells |
| tpov_00c2:30dc | 0x31091 | 9 | 0x29347 | spell routine for spell 39 | SAME | W | FightSpells.MoreRoutine | reuse |  | W | test |
| tpov_00c2:30f9 | 0x310AE | 25 | 0x29364 | spell routine for spell 40 | SAME | W | EffectTexts.BySpell, FightSpells.MoreRoutine | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:3126 | 0x310DB | 68 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabDispelCloudRoll |
| tpov_00c2:31e4 | 0x31199 | 349 | 0x2939D | spell routine for spells 41, 46 | CHANGED-logic `low` | W | FightSpells.MoreRoutine, FightSpells.DispelMagic | variant | 118 → 349 instructions (+231 / −0), 29 new branches, calls +4 (1 to Curse-only routines) | W | CotabCloud.DispelTried, CotabCloud.Cells1Extended, FightSpells.CotabDispelMagic |
| tpov_00c2:359a | 0x3154F | 35 | 0x294EE | spell routine for spell 42 | CHANGED-layout | W | EffectTexts.BySpell, FightSpells.MoreRoutine | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_00c2:3605 | 0x315BA | 88 | 0x29558 | spell routine for spell 43 | CHANGED-logic med | W | VenueScreens.Heal, FightSpells.MoreRoutine, FightSpells.RemoveCurse | variant | 63 → 88 instructions (+26 / −1), 3 new branches, calls +2 (1 to Curse-only routines); s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | CotabVenues, CotabVenues.RemoveCurse, FightSpells.CotabVenuesFor; oracle |
| tpov_00c2:371b | 0x316D0 | 25 | 0x2961C | spell routine for spell 44 | SAME | W | EffectTexts.BySpell, FightSpells.MoreRoutine | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:3754 | 0x31709 | 25 | 0x29655 | spell routine for spell 45 | SAME | W | EffectTexts.BySpell, FightSpells.MoreRoutine | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:3782 | 0x31737 | 104 | 0x29683 | spell routine for spells 47, 64 | SAME | W | FightSpells.FireballRangeCell, FightSpells.MoreRoutine, FightSpells.Fireball | reuse | data / strings moved (20) | W | FightSpells.CotabFireball |
| tpov_00c2:387b | 0x31830 | 88 | 0x2977C | see `spells-effects.md` Spells | CHANGED-logic med | W | EffectTexts, EffectTexts.BySpell, FightSpells.OneSideRate | variant | 117 → 88 instructions (+0 / −29), calls −1 | W | FightSpells.OneSideRate, FightSpells |
| tpov_00c2:395c | 0x31911 | 20 | 0x298AA | spell routine for spell 48 | CHANGED-layout | W | EffectTexts.BySpell, FightSpells.MoreRoutine | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_00c2:3986 | 0x3193B | 71 | 0x298D4 | see `spells-effects.md` Handlers 73–139 | CHANGED-logic med | W | FightSpells.BoltHit | variant | 61 → 71 instructions (+12 / −2), 3 new branches | W | EffectHandlers, FightSpells.CotabBoltHit |
| tpov_00c2:3a44 | 0x319F9 | 263 | 0x29973 | see `combat-menu.md` The combat screen (Client) | CHANGED-logic | W | Body.LineWalk, FlightAnimation.Bolt, FightSpells.Bolt | variant | 242 → 263 instructions (+27 / −6), 1 new branch | W | FightSpells.CotabBolt |
| tpov_00c2:3cd9 | 0x31C8E | 39 | 0x29BCF | spell routine for spell 51 | CHANGED-minor | W | FightSpells.MoreRoutine | small variant | 37 → 39 instructions (+2 / −0) | W | FightSpells.CotabLowRoutine 0x3CD9 (bolt :3a44); Low_routines_match_DS_72BA (cotab-spells.md §14) — spell 51 Lightning Bolt: level d6 then the bolt |
| tpov_00c2:3d2e | 0x31CE3 | 21 | 0x29C21 | spell routine for spell 55 | SAME | W | EffectTexts.BySpell, FightSpells.MoreRoutine | reuse | data / strings moved (3) | W | PoR port (same code) |
| tpov_00c2:3d68 | 0x31D1D | 158 | 0x29C5B | spell routine for spell 56 | CHANGED-minor | W | FightSpells.MoreRoutine, FightSpells.RestorationResidueIndex | small variant | 158 → 158 instructions (+1 / −1), calls +1 (1 to Curse-only routines) −1 | W | FightSpells.CotabRestoration, FightSpells.CotabRestore, PartyTools.CotabFixDrain; test |
| tpov_00c2:3f2c | 0x31EE1 | 32 | 0x29E1A | spell routine for spell 57 | SAME | W | EffectTexts.BySpell, FightSpells.MoreRoutine | reuse | data / strings moved (4) | W | PoR port (same code) |
| tpov_00c2:3f6d | 0x31F22 | 25 | 0x29E65 | spell routine for spell 58 | CHANGED-logic `low` | W | FightSpells.MoreRoutine, FightSpells.Spell58 | variant | 56 → 25 instructions (+3 / −34), 1 new branch, calls +1 −5 | W | FightSpells.CotabLowRoutine 0x3F6D (2d8+1 through heal tpov_00e3:23d5); Low_routines_match_DS_72BA — spell 58: heal 2d8+1 on the target |
| tpov_00c2:3fb7 | 0x31F6C | 56 | 0x29EFD | spell routine for spell 59 | CHANGED-logic med | W | FightSpells.MoreRoutine | variant | 46 → 56 instructions (+12 / −2), calls +3 (2 to Curse-only routines) −2 | W | FightSpells.CotabStrength21 |
| tpov_00c2:403c | 0x31FF1 | 37 | 0x29F65 | spell routine for spell 60 | CHANGED-minor | W | FightSpells.MoreRoutine | small variant | 35 → 37 instructions (+2 / −0) | W | FightSpells.CotabLowRoutine 0x403C (1d6+20 then bolt, length 7); Low_routines_match_DS_72BA — spell 60: 1d6+20 bolt |
| tpov_00c2:408b | 0x32040 | 25 | 0x29FB1 | spell routine for spell 61 | SAME | W | EffectTexts.BySpell, FightSpells.MoreRoutine | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:40c2 | 0x32077 | 34 | 0x29FE8 | spell routine for spell 62 | SAME | W | FightSpells.MoreRoutine | reuse | data / strings moved (5) | W | PoR port (same code) |
| tpov_00c2:411c | 0x320D1 | 25 | 0x2A042 | spell routine for spell 63 | SAME | W | EffectTexts.BySpell, FightSpells.MoreRoutine | reuse | data / strings moved (2) | W | PoR port (same code) |
| tpov_00c2:414a | 0x320FF | 32 | 0x2A070 | spell routine for spell 65 | SAME | W | FightSpells.MoreRoutine | reuse | data / strings moved (2) | W | FightSpells |
| tpov_00c2:4185 | 0x3213A | 31 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabHighRoutine case 0x4185 (CotabDamage 2d8+1); High_routines_match_DS_72BA (highroutine cases) — spell 66 Cause Serious Wounds |
| tpov_00c2:41da | 0x3218F | 95 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabNeutralizePoison; test |
| tpov_00c2:42d0 | 0x32285 | 48 | 0xEDDA | effect handler 4 | CHANGED-logic `low` | W | EffectHandlers.CallMoreHandlers | variant | 31 → 48 instructions (+27 / −10), 1 new branch, calls +3 −2 | W | FightSpells.CotabPoison |
| tpov_00c2:435a | 0x3230F | 64 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabSticksToSnakes |
| tpov_00c2:43f0 | 0x323A5 | 25 | 0xFF56 | effect handler 50 | CHANGED-logic `low` | W | EffectHandlers.CallHandler | variant | 29 → 25 instructions (+11 / −15), 1 new branch, calls +1 −1 | W | FightSpells.CotabHighRoutine case 0x43F0; High_routines_match_DS_72BA — spell 71 Cure Critical Wounds (ledger "handler 50" label wrong) |
| tpov_00c2:4431 | 0x323E6 | 31 | 0x10341 | effect handler 69 | CHANGED-logic `low` | W | EffectHandlers | variant | 18 → 31 instructions (+16 / −3), calls +3 −2 | W | FightSpells.CotabHighRoutine case 0x4431; High_routines_match_DS_72BA — spell 72 Cause Critical Wounds (ledger "handler 69" label wrong) |
| tpov_00c2:4479 | 0x3242E | 50 | 0x2E03F | see `geo-format.md` Overland view, move and entry (program read s19; Core `Overland`, Data `PorOverlandArt`) | CHANGED-logic `low` | W | Draw, AreaLoop.OverlandLayout | variant | 66 → 50 instructions (+6 / −22), calls +3 −4 | W | FightSpells.CotabDispelEvil |
| tpov_00c2:44da | 0x3248F | 29 | 0x10590 | effect handler 77 | CHANGED-logic `low` | W | EffectHandlers.CallHoldHandlers | variant | 64 → 29 instructions (+3 / −38), calls +2 −5 | W | FightSpells.CotabHighRoutine case 0x44DA; High_routines_match_DS_72BA — spell 74 Flame Strike (ledger "handler 77" label wrong) |
| tpov_00c2:451a | 0x324CF | 72 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabRaiseDead; test |
| tpov_00c2:45fd | 0x325B2 | 72 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabSlayLiving |
| tpov_00c2:46bb | 0x32670 | 72 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabOutdoorCell, FightSpells.CotabEntangle; test |
| tpov_00c2:4777 | 0x3272C | 17 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabHighRoutine case 0x4777 (via :1b24); High_routines_match_DS_72BA — spell 79 Faerie Fire |
| tpov_00c2:47a4 | 0x32759 | 25 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabHighRoutine case 0x47A4 (plain resolution); High_routines_match_DS_72BA — spell 80 Invisibility to Animals |
| tpov_00c2:47dc | 0x32791 | 57 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabCharmMonsters |
| tpov_00c2:486d | 0x32822 | 79 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabConfusion |
| tpov_00c2:4931 | 0x328E6 | 162 | — |  | NEW |  |  | new port |  | W | CombatChooser, EffectEvent, EffectTexts.CotabTeleports; oracle + test |
| tpov_00c2:4ae2 | 0x32A97 | 115 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabFear |
| tpov_00c2:4c42 | 0x32BF7 | 194 | — |  | NEW |  |  | new port |  | W | CampScreens, CombatChooser, CotabSpellMenus.FireShield; oracle + test |
| tpov_00c2:4df6 | 0x32DAB | 132 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabFumble |
| tpov_00c2:4f0b | 0x32EC0 | 29 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabHighRoutine case 0x4F0B; High_routines_match_DS_72BA — spell 87 Ice Storm |
| tpov_00c2:4f4e | 0x32F03 | 25 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabHighRoutine case 0x4F4E (plain resolution); High_routines_match_DS_72BA — spell 88 Minor Globe of Invulnerability |
| tpov_00c2:4f95 | 0x32F4A | 557 | 0x28B1C | not in the PoR ledger | CHANGED-logic `low` | — | — | variant | 385 → 557 instructions (+182 / −10), 12 new branches, calls +2 | W | CombatChooser, EffectEvent, EffectTexts.CotabTeleports; oracle + test |
| tpov_00c2:5550 | 0x33505 | 70 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabConeOfCold |
| tpov_00c2:55f2 | 0x335A7 | 70 | 0x10705 | effect handler 81 | CHANGED-logic `low` | W | EffectHandlers.CallHoldHandlers, EffectHandlers.FearAura | variant | 94 → 70 instructions (+29 / −53), 3 new branches, calls +3 −5 | W | FightSpells.CotabFeeblemind |
| tpov_00c2:569e | 0x33653 | 25 | 0x2A0BA | spell routine for spell 67 | CHANGED-constants | W | EffectTexts.BySpell, FightSpells.MoreRoutine | small variant | same code, 3 constants, 1 local variable offset, 1 text | W | FightSpells.CotabHighRoutine case 0x569E (plain resolution); High_routines_match_DS_72BA — spell 95 item power (ledger "spell 67" label wrong) |
| tpov_00c2:56cc | 0x33681 | 25 | 0x2850C | not in the PoR ledger | CHANGED-logic med | — | — | variant | 14 → 25 instructions (+11 / −0) | W | FightSpells.CotabHighRoutine case 0x56CC (plain resolution); High_routines_match_DS_72BA — spell 96 item power |
| tpov_00c2:56fa | 0x336AF | 25 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabHighRoutine case 0x56FA (plain resolution); High_routines_match_DS_72BA — spell 97 item power |
| tpov_00c2:5727 | 0x336DC | 75 | — |  | NEW |  |  | new port |  | W | FightSpells.Cotab98Reduction, FightSpells.Cotab98 |
| tpov_00c2:57f1 | 0x337A6 | 34 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabHighRoutine case 0x57F1; High_routines_match_DS_72BA — spell 99 item power |
| tpov_00c2:585e | 0x33813 | 181 | 0x10908 | effect handler 83 | CHANGED-logic | W | CombatMsg, EffectHandlers.CallHoldHandlers, EffectHandlers.Gaze | variant | 155 → 181 instructions (+27 / −1), 1 new branch | W | EffectHandlers.CotabStoningGaze, EffectHandlers, EffectTexts.CotabGazes; oracle |
| tpov_00c2:5a5d | 0x33A12 | 158 | 0x2A0F1 | effect handler 88 | CHANGED-logic med | W | PorTextCatalog, CombatMsg, EffectHandlers.CallHoldHandlers | variant | 151 → 158 instructions (+7 / −0) | W | EffectHandlers.CotabLightningBreath, EffectHandlers |
| tpov_00c2:5bee | 0x33BA3 | 114 | 0x10AD2 | effect handler 84 | CHANGED-logic `low` | W | CombatMsg, EffectHandlers.CallHoldHandlers, EffectHandlers.CharmGaze | variant | 144 → 114 instructions (+29 / −59), 2 new branches, calls +4 −9 | W | EffectHandlers.CotabSpit, EffectHandlers |
| tpov_00c2:5d24 | 0x33CD9 | 173 | — |  | NEW |  |  | new port |  | W | EffectHandlers.CotabConeBreath, EffectHandlers |
| tpov_00c2:5f04 | 0x33EB9 | 145 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_00c2:6091 | 0x34046 | 102 | — |  | NEW |  |  | new port |  | W | EffectHandlers |
| tpov_00c2:61b1 | 0x34166 | 99 | — |  | NEW |  |  | new port |  | W | EffectHandlers.CotabThrownLightning, EffectHandlers |
| tpov_00c2:62a4 | 0x34259 | 105 | — |  | NEW |  |  | new port |  | W | EffectHandlers.CotabParalysingGaze, EffectHandlers |
| tpov_00c2:63b2 | 0x34367 | 29 | 0x2A255 | see `combat-menu.md` View / Use | CHANGED-constants | W | TradeContext.IsScroll, FightSpells.IsScroll, FightSpells.UseItemNow | small variant | same code, 2 array base not in the data maps | W | oracle |
| tpov_00c2:63ff | 0x343B4 | 42 | 0x2A2A2 | see `camp.md` Rest → | CHANGED-minor | W | FightSpells.UseItemNow, FightSpells.SpendItem, FightSpells.RemoveScrollSpell | small variant | 43 → 42 instructions (+0 / −1) | W | oracle |
| tpov_00c2:648d | 0x34442 | 119 | 0x2A332 | see `combat-menu.md` The combat screen (Client) | CHANGED-logic | W | CombatMsg, CombatChooser.SayCast, RestUi.CastOne | variant | 113 → 119 instructions (+6 / −0) | W | RestUi.SpellMessage; oracle + test |
| tpov_00c2:658f | 0x34544 | 446 | 0x2A42B | see `camp.md` View from the camp, shop, temple and loot menu | CHANGED-logic med | W | RestUi.UseItem, FightSpells, SpellGlobals.Ds6DB5 | variant | 286 → 446 instructions (+160 / −0) | W | EffectHandlers, FightSpells.CotabRoutines, FightSpells; oracle + test |
| tpov_00c2:6b34 | 0x34AE9 | 4 | 0x2A7C8 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_00e3, segment 4a5b, GAME.OVR 0x35022–0x375B6: spells & effects (30 routines: SAME 7, CHANGED 18, NEW 5)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00e3:0000 | 0x35022 | 7 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_00e3:0014 | 0x35036 | 64 | 0xECB3 | see `combat-menu.md` The combat screen (Client) | CHANGED-minor `low` | W | PorTextCatalog, CombatChooser.AttackEnd, CombatChooser.EffectMessage | small variant | 62 → 64 instructions (+2 / −0) | W | ICotabTerrainCalls, EffectHandlers.CotabStoningGaze, EffectHandlers.CotabRays; oracle |
| tpov_00e3:00c7 | 0x350E9 | 26 | 0x2AEEA | see `camp.md` View from the camp, shop, temple and loot menu | CHANGED-logic med | W | PorTextCatalog, PartyMenuFlow.View, PartyMenuFlow.TextOverPageFramed | variant | 16 → 26 instructions (+10 / −0), 1 new branch | W | ICotabItemCalls, CotabItemHandler.Run, CotabVenues.RemoveCurse; oracle + test |
| tpov_00e3:010a | 0x3512C | 114 | 0x2AF10 | see `camp.md` Rest → | CHANGED-logic | W | PorGame.OutsideEffects, CampScreens.Rest, IFightEffects | variant | 94 → 114 instructions (+20 / −0), 4 new branches, calls +2 (2 to Curse-only routines) | W | AfterCombat.CotabEndedEffects, AfterCombat.RemoveEffect, CotabAbilities; oracle |
| tpov_00e3:027a | 0x3529C | 140 | 0x2B04A | see `combat-format.md` The fight | CHANGED-layout | W | InAuraRange, EffectHandlers.CharmGazeRangeResidue, EffectHandlers | reuse + Curse layout | same code, 2 record field offsets, 1 text | W | EffectHandlers.CotabClasses; oracle |
| tpov_00e3:0414 | 0x35436 | 1050 | 0x2B1E4 | see `combat-format.md` The fight | CHANGED-logic med | W | BaseItemTable.IFightEffects, IFightEffects, FightRules.TriggerDamageAttacker | variant | 911 → 1050 instructions (+248 / −109), 9 new branches, calls +21 | W | EclPartyRules.CotabSaveTriggerEffects, EclPartyRules.CotabEffectTrigger, EclPartyRules; oracle + test |
| tpov_00e3:0d03 | 0x35D25 | 97 | 0x11A92 | effect handler 126 | CHANGED-logic `low` | W | EffectHandlers.CallMoreHandlers | variant | 52 → 97 instructions (+65 / −20), 5 new branches | W | EffectHandlers.CotabCloudCaster, CotabCloud.SearchCells; oracle |
| tpov_00e3:0e47 | 0x35E69 | 399 | 0x2B9D1 | terrain effects (stinking cloud) after a step and at the end of round | CHANGED-logic `low` | W | IFightEffects, EndOfRoundCreature, FightMenu.Move | variant | 164 → 399 instructions (+246 / −11), 13 new branches, calls +27 | W | EffectHandlers.CotabLevelByte, ICotabTerrainCalls, EffectHandlers.TerrainCotab; oracle + test |
| tpov_00e3:11dd | 0x361FF | 41 | 0x2BB39 | see `combat-format.md` The fight | CHANGED-layout | W | EclPartyRules.Hits | reuse + Curse layout | same code, 1 record field offset, 1 text | W | PoR port (same code) |
| tpov_00e3:1245 | 0x36267 | 65 | 0x2BBA1 | see `combat-format.md` The fight | CHANGED-layout | W | FightRules.AttackRoll, FightSpells.Resolve | reuse + Curse layout | same code, 2 record field offsets, 1 text | W | Fight.AttackRollCotab, Fight.CotabPartyThac0Cell, FightSpells; oracle |
| tpov_00e3:12f1 | 0x36313 | 56 | 0x2BC4D | see `combat-format.md` The fight | CHANGED-logic med | W | EffectHandlers, EffectCells.SaveRoll, EffectHandlers.SavingThrow | variant | 53 → 56 instructions (+7 / −4) | W | ICotabTerrainCalls, EffectCells.SaveSucceeded, EffectHandlers; oracle |
| tpov_00e3:1381 | 0x363A3 | 29 | 0x2BCCD | see `camp.md` Rest → | SAME | W | IFightGeometry.FightRules, FightRules.Dice, AiMessage.MonsterAi | reuse |  | W | CotabCharacterCreation.Dice, ArenaBuilder, CotabVenues; oracle |
| tpov_00e3:13cc | 0x363EE | 16 | 0x2BD18 | see `combat-format.md` The fight | SAME | W | FightRules.WeaponDamage, EffectHandlers.CallMoreHandlers, EffectHandlers.DamageDiceRoll | reuse | data / strings moved (1) | W | FightSpells.CotabMagicMissile, FightSpells.CotabDamage, FightSpells.CotabFireball |
| tpov_00e3:13f0 | 0x36412 | 57 | 0x2BD3C | see `start-menu.md` 3. Create | CHANGED-layout | W | EffectHandlers.PoisonAttack, EffectHandlers, EffectHandlers.FindEffect | reuse + Curse layout | same code, 6 record field offsets | W | CotabCharacterCreation.AddEffect, ICotabTerrainCalls, EffectHandlers.CotabParalysingGaze; oracle |
| tpov_00e3:14a7 | 0x364C9 | 74 | 0x2BDF0 | see `combat-format.md` The fight | CHANGED-layout | W | CombatChooser.FleeMessage, CombatMsg, CombatChooser.AiSays | reuse + Curse layout | same code, 5 record field offsets | W | Fight.DropEffects, FightMoves.PutOutOfPlay, MonsterAi; test |
| tpov_00e3:1573 | 0x36595 | 25 | 0x2BEBC | see `camp.md` Magic menu | SAME | W | FightRules.InvisibilityEffect, FightRules.AttackRoll, FightRules.RemoveInvisibility | reuse |  | W | Fight; oracle + test |
| tpov_00e3:15ab | 0x365CD | 39 | 0x2BEF4 | see `combat-format.md` The fight | CHANGED-logic med | W | CombatChooser.AttackEnd, CombatChooser.EffectMessage, FightRules.DroppedEffects | variant | 24 → 39 instructions (+15 / −0), 2 new branches, calls +1 | W | EffectHandlers.RemoveEffectsHp0, Fight.CotabDroppedEffects, Fight.CotabDropSideEffect; oracle + test |
| tpov_00e3:160d | 0x3662F | 24 | 0x2BF2B | see `combat-format.md` The fight | CHANGED-constants | W | MonsterAi.MoraleEffects | small variant | same code, 1 array base not in the data map, 1 constant | W | MonsterAi.CheckMorale on Cotab removes MoraleEffectsCotab DS:0A46-0A49 (0x0D,0x3A,0x8B,0x90) first; fleeing removes literal 0x4A/0x4B (:137f) + MonsterAiTests (s150) — morale check: remove first record of 4 effects |
| tpov_00e3:164d | 0x3666F | 41 | 0x2BF6B | see `combat-format.md` The fight | SAME | W | VenueScreens.Heal, FightSpells.Routine, FightSpells.RemoveWithMessage | reuse | data / strings moved (1) | W | CotabVenues.RemoveCurse |
| tpov_00e3:16b0 | 0x366D2 | 17 | 0x2BFCE | see `combat-format.md` The fight | SAME | W | EffectHandlers.StrengthCode | reuse |  | W | PoR port (same code) |
| tpov_00e3:16d9 | 0x366FB | 29 | 0x2BFF7 | see `combat-format.md` The fight | SAME | W | EffectHandlers.StrengthFromCode | reuse |  | W | PoR port (same code) |
| tpov_00e3:1728 | 0x3674A | 28 | — |  | NEW |  |  | new port |  | W | FightSpells.CotabEnlarge, FightSpells.CotabStrength, FightSpells.CotabRaises |
| tpov_00e3:1771 | 0x36793 | 25 | — |  | NEW |  |  | new port |  | W | CotabAbilities.Recalculate Better() (cites :1771) — Strength: keep the better value/percentage |
| tpov_00e3:17be | 0x367E0 | 105 | — |  | NEW |  |  | new port |  | W | CotabAbilities Constitution HP Add() (cites :17be) — Constitution HP bonus per class level |
| tpov_00e3:18d9 | 0x368FB | 585 | — |  | NEW |  |  | new port |  | W | CotabVmHooks, CotabAbilities.Recalculate, CotabAbilities; oracle + test |
| tpov_00e3:1fba | 0x36FDC | 306 | 0x2C22E | see `combat-format.md` The fight | CHANGED-logic | W | CombatChooser.AttackMade, CombatChooser.EffectMessage, CombatMsg | variant | 297 → 306 instructions (+9 / −0), calls +1 | W | ICotabItemCalls, EffectHandlers.CotabFireShield, EffectHandlers; oracle |
| tpov_00e3:22e1 | 0x37303 | 87 | 0x2C540 | see `camp.md` Magic menu | CHANGED-logic | W | PorTextCatalog, CombatChooser.AttackMade, CombatChooser.EffectMessage | variant | 93 → 87 instructions (+0 / −6) | W | ICotabTerrainCalls, EffectHandlers, FightSpells.CotabDispelEvil; oracle |
| tpov_00e3:23d5 | 0x373F7 | 71 | 0x2C647 | see `camp.md` Heal | CHANGED-logic | W | CampScreens.Rest, FightSpells.Routine, EffectHandlers.CallHandler | variant | 82 → 71 instructions (+0 / −11), calls −1; s104: Curse port `CotabVenues` (`cotab-shops.md`) | W | CharacterView.PaladinHeal, CotabVenues, EffectHandlers.CotabRestoreHitPoints; oracle + test |
| tpov_00e3:24c7 | 0x374E9 | 75 | 0x2C753 | see `combat-format.md` The fight | CHANGED-layout | W | PorTextCatalog, OutsideEffectMessages.Show, CombatMsg | reuse + Curse layout | same code, 4 record field offsets | W | PoR port (same code) |
| tpov_00e3:2590 | 0x375B2 | 4 | 0x2C81C | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_00ed, segment 4cb5, GAME.OVR 0x376A5–0x3AAB7: core helpers, combat, library (53 routines: SAME 7, CHANGED 44, NEW 2)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00ed:0000 | 0x376A5 | 10 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_00ed:0023 | 0x376C8 | 179 | START 0x0BA0 | stat recalculation: weapon (THAC0, Dex missile adjustment) | CHANGED-constants | W | StatRecalc, StatRecalc.Weapon | small variant | same code, 7 array base not in the data maps, 24 record field offsets | W | CotabPorImport.RecalcStats (EclVm.CotabStatRecalc, cites 4cb5:0023); CotabPartyOpcodeTests — stat recalculation: weapon THAC0, Dex missile |
| tpov_00ed:021e | 0x378C3 | 44 | START 0x0D9B | stat recalculation: armour movement | CHANGED-constants | W | StatRecalc, StatRecalc.ArmourMove | small variant | same code, 1 array base not in the data map, 7 record field offsets | W | CotabPorImport.RecalcStats (cites :021e armour movement) — stat recalculation: armour movement |
| tpov_00ed:02a6 | 0x3794B | 104 | START 0x0E22 | stat recalculation: AC from readied items | CHANGED-constants | W | StatRecalc, StatRecalc.AcItem | small variant | same code, 2 array base not in the data maps, 2 record field offsets | W | CotabPorImport.RecalcStats (cites :02a6 AC) — stat recalculation: AC from readied items |
| tpov_00ed:03c4 | 0x37A69 | 52 | START 0x0F40 | stat recalculation: encumbrance | CHANGED-layout | W | StatRecalc, StatRecalc.Encumbrance | reuse + Curse layout | same code, 4 record field offsets | W | PoR port (same code) |
| tpov_00ed:0466 | 0x37B0B | 314 | START 0x0FE2 | item name (cached name build) | CHANGED-logic | W | CharacterView.Ready, CharacterView.DropOnPage, TradeContext.StoredItemName | variant | 309 → 314 instructions (+5 / −0), 1 new branch | W | ClientResources, AfterCombat.ShareCotab, CotabVenues.ListRow; oracle + test |
| tpov_00ed:0798 | 0x37E3D | 168 | START 0x1307 | party list redraw | CHANGED-logic | W | HallPicture, HallScreens.Run, ClientPlayer.DrawInterface | variant | 159 → 168 instructions (+9 / −0), 1 new branch | W | ClientPlayer, ExploreScreen, EclVm; oracle + test |
| tpov_00ed:0933 | 0x37FD8 | 57 | START 0x148F | party list: name / AC column colour | CHANGED-minor | W | CombatScreen.DrawPanel, FramePiece.PartyList | small variant | 55 → 57 instructions (+2 / −0) | W | FramePiece.PartyList / CombatScreen.DrawPanel via CreatureField AC; diff only the print routine's extra arg — party list AC number, '-' when above 60 |
| tpov_00ed:09ba | 0x3805F | 34 | START 0x1513 | party list: HP number colour | CHANGED-minor | W | CombatScreen.DrawPanel, FramePiece.PartyList | small variant | 32 → 34 instructions (+2 / −0) | W | FramePiece.PartyList / CombatScreen.DrawPanel (CreatureField.HpMax); diff only print's extra arg — party list HP number: yellow below max, else green |
| tpov_00ed:0a2d | 0x380D2 | 197 | START 0x1583 | creature icon and status panel redraw | CHANGED-logic | W | PorTextCatalog.Image, CombatView.ShownLines, CombatView.ShowLines | variant | 183 → 197 instructions (+14 / −0), 1 new branch | W | CombatChooser, Fight, FightState.CotabPanelPending; oracle + test |
| tpov_00ed:0bdb | 0x38280 | 28 | START 0x1713 | creature is helpless (status / effects) | CHANGED-constants | W | CombatScreen.DrawPanel, FightRules.HelplessEffects, FightRules.IsHelpless | small variant | same code, 1 array base not in the data map | W | Fight.RollAttacksCotab, FightMenu.MoveCotab, FightMoves.FreeAttacksCotab; oracle |
| tpov_00ed:0c20 | 0x382C5 | 391 | START 0x1758 | stat recalculation | CHANGED-logic | W | ClientResources.ItemTypes, CharacterView.Run, CharacterView.Items | variant | item / stat recalculation (`cotab-por-import.md`); 375 → 391 instructions (+21 / −5), 3 new branches, calls +2 (2 to Curse-only routines) | W | CotabCharacterCreation.Roll, CotabModify.Key, CotabPorImport.StrengthCode; oracle + test |
| tpov_00ed:10cc | 0x38771 | 28 | START 0x1BD7 | Str of a byte | SAME | W | CampTime.TwoDigits | reuse |  | W | SpellLists |
| tpov_00ed:1108 | 0x387AD | 27 | START 0x1C13 | number to text (Str of an unsigned word) | SAME | W | EclVm.Execute | reuse |  | W | PoR port (same code) |
| tpov_00ed:1142 | 0x387E7 | 25 | START 0x1C4D | Str of a long integer (no drawing) | SAME | W | — | reuse |  | W | PoR port (same code) |
| tpov_00ed:117b | 0x38820 | 54 | START 0x1C86 | AC from Dexterity | CHANGED-layout | W | StatRecalc, StatRecalc.DexAc | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_00ed:11fd | 0x388A2 | 54 | START 0x1D08 | Dexterity adjustment (initiative, missile) | CHANGED-layout | W | FightRules.DexAdjust, StatRecalc, StatRecalc.Weapon | reuse + Curse layout | same code, 1 record field offset | W | CotabPorImport.DexMissile, CotabPorImport.RecalcStats |
| tpov_00ed:127f | 0x38924 | 62 | START 0x1D8A | strength code for the carrying allowance | CHANGED-layout | W | Carrying, Carrying.StrengthCode | reuse + Curse layout | same code, 4 record field offsets | W | PoR port (same code) |
| tpov_00ed:1317 | 0x389BC | 67 | START 0x1E22 | Strength to-hit bonus | CHANGED-layout | W | StatRecalc, StatRecalc.StrHit | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_00ed:13ba | 0x38A5F | 54 | START 0x1EC5 | Strength damage bonus | CHANGED-layout | W | StatRecalc, StatRecalc.StrDamage | reuse + Curse layout | same code, 1 record field offset | W | PoR port (same code) |
| tpov_00ed:1440 | 0x38AE5 | 89 | START 0x1F4B | carrying allowance by strength code | SAME | W | Carrying, Carrying.AllowanceForCode, Carrying.StrengthAllowance | reuse |  | W | PoR port (same code) |
| tpov_00ed:1520 | 0x38BC5 | 24 | START 0x202B | remove a memorised spell | CHANGED-minor | W | FightRules.ApplyAttackDamage, FightSpells, FightSpells.RemoveSpell | small variant | 24 → 24 instructions (+2 / −2) | W | EffectHandlers.CotabFeebleminded, EffectHandlers, Fight.HitCotab; oracle + test |
| tpov_00ed:159c | 0x38C41 | 87 | START 0x20A9 | unlink and free an item | CHANGED-minor | W | CharacterView.DropOnPage, DropSpentWeapon, FightSpells.UseItemNow | small variant | 83 → 87 instructions (+4 / −0) | W | EclOpcodes, EclVm, CampSpells.FinishScribe; oracle |
| tpov_00ed:1690 | 0x38D35 | 53 | START 0x2197 | append an item copy to a character | CHANGED-layout | W | TradeRules.GiveItem, EffectHandlers.SpiritualHammer | reuse + Curse layout | same code, 4 record field offsets | W | PoR port (same code) |
| tpov_00ed:172c | 0x38DD1 | 46 | START 0x2233 | row-24 message | CHANGED-minor | W | HallPicture.HallState, HallScreens.Password, CombatView.KeptList | small variant | 44 → 46 instructions (+2 / −0) | W | CampScreens.ScribeMessage, CharacterView.PaladinHeal, CharacterView.Cut40; oracle + test |
| tpov_00ed:1788 | 0x38E2D | 109 | START 0x228C | combat / status message line | CHANGED-logic | W | FightSpells.CombatCastStep | variant | 116 → 109 instructions (+4 / −11), calls −1 | W | CampScreens.PanelMessage, CampScreens, CampContext.CotabCast; oracle + test |
| tpov_00ed:186f | 0x38F14 | 25 | START 0x2383 | clear the message window | SAME | W | CombatChooser.Attach, CombatChooser.PrintCreatureMessage, CombatChooser.ClearMessageWindow | reuse | data / strings moved (1) | W | RestUi, RestUi.SpellMessage, CharacterView.PaladinHeal; oracle + test |
| tpov_00ed:18a2 | 0x38F47 | 53 | START 0x23B6 | character name in its colour (in play, hostile) | CHANGED-minor | W | PorAmigaText, CombatChooser.NameColour, CharacterView.LetGoOnPage | small variant | 49 → 53 instructions (+4 / −0) | W | RestUi.SpellMessage, CharacterView.PanelLine; oracle |
| tpov_00ed:1924 | 0x38FC9 | 123 | START 0x2432 | draw an icon at a cell (picture, slot, mirror) | CHANGED-logic | W | FlightAnimation, FlightAnimation.SpellBlock, FlightAnimation.AimCursor | variant | 131 → 123 instructions (+0 / −8) | W | FlightAnimation.MissileCotab; oracle |
| tpov_00ed:1a59 | 0x390FE | 44 | START 0x257E | hit / effect icon flash with delays | CHANGED-layout | W | CombatChooser.ShowHit, FightSpells.CastNow, FightSpells.HoldPerson | reuse + Curse layout | same code, 4 text | W | EffectHandlers.CotabFly, FlightAnimation.Ray; oracle |
| tpov_00ed:1aa4 | 0x39149 | 596 | START 0x25C9 | moving icon (flight path) | CHANGED-logic `low` | W | CombatView.Flying, CombatChooser.FlightPathMax, CombatChooser.Flight | variant | 547 → 596 instructions (+275 / −226), 17 new branches, calls +6 (4 to Curse-only routines) −4 | W | CombatChooser.FlightCotab, FightSpells.CotabConeResidue, FlightAnimation.MissileCotab; oracle + test |
| tpov_00ed:218a | 0x3982F | 160 | START 0x2B8B | effect message (text and pause) | CHANGED-logic | W | PorTextCatalog, CombatChooser.EffectMessage, CombatChooser.EffectTextMessage | variant | 165 → 160 instructions (+2 / −7), 1 new branch, calls +2 (2 to Curse-only routines) −4 | W | CombatChooser, ICotabTempleCalls, EffectHandlers.CotabSnakes; oracle |
| tpov_00ed:2345 | 0x399EA | 37 | START 0x2D39 | find a creature's effect record by id | CHANGED-layout | W | MonsterAi.CrossingEffects, EffectHandlers.CharmGaze, EffectHandlers.TriggerEffect | reuse + Curse layout | same code, 2 record field offsets | W | EclOpcodes, FightItemScreens.HealShownCotab, FightSpells.CotabMiscasts; oracle |
| tpov_00ed:23d5 | 0x39A7A | 80 | START 0x2DC8 | what a hit does (HP, status) | CHANGED-layout | W | ClientPlayer.DamageApplied, FightRules.InflictDamage, EffectHandlers.NonWeaponDamage | reuse + Curse layout | same code, 14 record field offsets | W | Fight.HitCotab |
| tpov_00ed:24f7 | 0x39B9C | 47 | START 0x2EEA | healed-amount message | CHANGED-layout | W | PorTextCatalog.Image, CombatChooser.HealedWords, CombatChooser.EffectMessage | reuse + Curse layout | same code, 2 record field offsets, 1 text | W | FightSpells.CotabHealFirst, FightSpells |
| tpov_00ed:2564 | 0x39C09 | 13 | START 0x2F57 | opposite side test (attack-ally check) | CHANGED-layout | W | FightSpells.AimAuto, FightSpells.EnemiesBeside, FightSpells.Routine | reuse + Curse layout | same code, 1 record field offset | W | EffectHandlers.CotabConeBreath; oracle |
| tpov_00ed:2588 | 0x39C2D | 29 | START 0x2F7B | count the teams (DS:6814 / 6815) | CHANGED-layout | W | CountTeams, TurnUndead.Run, EffectHandlers.Revive | reuse + Curse layout | same code, 4 record field offsets | W | oracle |
| tpov_00ed:25e0 | 0x39C85 | 114 | START 0x2FD3 | count enemies within range | CHANGED-layout | W | FightSpells.CastOneSide, FightSpells.EnemiesBeside, MonsterAi.EnemiesWithin | reuse + Curse layout | same code, 1 record field offset | W | FightMoves.FreeAttacksCotab, MonsterAi.EquipWeaponCotab; oracle + test |
| tpov_00ed:2708 | 0x39DAD | 81 | START 0x30FB | distance between two creatures | SAME | W | NoFightEffects.IFightGeometry, IFightGeometry, FightRules.RangePenalty | reuse | data / strings moved (11) | W | EffectHandlers.CotabSpit, EffectHandlers.CotabRays, EffectHandlers.CotabArenaNil; oracle |
| tpov_00ed:27e4 | 0x39E89 | 20 | START 0x31D7 | end a creature's actions | CHANGED-layout | W | FightRules.EndActions, FightSpells.ContinueCastingAuto, FightSpells.UseItemNow | reuse + Curse layout | same code, 4 record field offsets | W | EffectHandlers, EffectHandlers.CotabSnakes; oracle + test |
| tpov_00ed:2833 | 0x39ED8 | 24 | START 0x3226 | Guard | CHANGED-layout | W | PorTextCatalog.Image, CombatChooser.Attach, MonsterAi.FinishRound | reuse + Curse layout | same code, 1 record field offset | W | test |
| tpov_00ed:286f | 0x39F14 | 149 | START 0x3262 | spell table entry (DS:31FA + 16·id) | CHANGED-logic `low` | W | PorSpellData.Spells, FightSpells, FightSpells.CasterLevel | variant | 38 → 149 instructions (+111 / −0), 8 new branches, calls +5 (5 to Curse-only routines) | W | FightSpells.CotabCasterLevel, FightSpells, CotabProgram.SpellTableBase; oracle + test |
| tpov_00ed:2a29 | 0x3A0CE | 113 | START 0x3379 | screen redraw by case (hall, camp, loot, shop pictures and boxes) | CHANGED-logic med | W | ClientPlayer, ExploreScreen | variant | 130 → 113 instructions (+22 / −39), 3 new branches, calls +2 (1 to Curse-only routines) −3 | W | CampScreens, CharacterView.PaladinHeal, CharacterView; oracle + test |
| tpov_00ed:2b66 | 0x3A20B | 248 | START 0x34AB | position line | CHANGED-logic | W | ClientPlayer.DrawInterface, PositionLineDrawn, ShownStatusLine | variant | 238 → 248 instructions (+24 / −14), 2 new branches, calls +3 | W | ClientPlayer, EclAreaLoopRules.NoAreaMapCell, EclProfiles; test |
| tpov_00ed:2dc0 | 0x3A465 | 21 | START 0x3728 | screen clear | CHANGED-logic `low` | W | CombatChooser.Notice, FightSpells.CombatCastStep, FightMenu.Cast | variant | 71 → 21 instructions (+0 / −50), calls +1 −5 | W | display: Client redraws its combat screen (FightMenu.Cast, CombatChooser.Notice; settled s151 (b): the Client redraws every frame): Curse map+cursor redraw — fight redraw: map (0121:00f2) and cursor; no frame boxes |
| tpov_00ed:2e23 | 0x3A4C8 | 163 | START 0x37E8 | ask whom (member pick prompt) | CHANGED-logic | W | PorTextCatalog.Image, MemberPick, MemberPick.Run | variant | 161 → 163 instructions (+2 / −0), 1 new branch | W | CharacterView.PaladinHeal, MemberPick, ChoiceRequest.PromptAsIs; oracle |
| tpov_00ed:2fe4 | 0x3A689 | 23 | START 0x39A3 | has a ranged weapon | CHANGED-constants | W | FightRules.HasRangedWeapon | small variant | same code, 1 array base not in the data map, 3 record field offsets | W | FightRules.HasRangedWeapon (layout only); cotab_attack_oracle.py — has a ranged weapon readied |
| tpov_00ed:3027 | 0x3A6CC | 27 | START 0x39E6 | has a throwable weapon | CHANGED-constants | W | FightRules.HasThrowableWeapon, DropSpentWeapon | small variant | same code, 1 array base not in the data map, 1 record field offset | W | FightRules.HasThrowableWeapon / DropSpentWeapon (layout only); cotab_attack_oracle.py — has a throwable weapon readied |
| tpov_00ed:306c | 0x3A711 | 69 | START 0x3A2B | find ranged ammunition | CHANGED-constants | W | FightRules.FindRangedAmmo, FightRules.RecalcAttacksLeft, FightMenu.TargetOffered | small variant | same code, 1 array base not in the data map, 6 record field offsets | W | FightState.CotabAttacking, MonsterAi |
| tpov_00ed:3138 | 0x3A7DD | 110 | START 0x3AF7 | race level limit | CHANGED-layout | W | FightKit.WireLevels, EffectHandlers.RaceLevelLimit, LevelStatsTables.LevelStats | reuse + Curse layout | same code, 11 record field offsets | W | CotabLevels.RaceLimitStops, FightKit, FightSpells.CotabRestoration; oracle + test |
| tpov_00ed:327f | 0x3A924 | 70 | — |  | NEW |  |  | new port |  | W | CotabHillsfarImport.HillsfarItems |
| tpov_00ed:335f | 0x3AA04 | 58 | 0xA806 | see `combat-format.md` Program units of the fight | CHANGED-minor `low` | W | CombatMsg, FightMenu.Bandage, Fight.PartyMemberDying | small variant | 57 → 58 instructions (+1 / −0) | W | CombatChooser, MonsterAi.BandageCotab, AiMessage; oracle + test |
| tpov_00ed:340e | 0x3AAB3 | 4 | START 0xA310 | Turbo Pascal run-time / library | SAME `low` | L | — | library |  | — |  |

#### Unit tpov_00fe, segment 4ff7, GAME.OVR 0x3AC60–0x3C05E: shops, temple, training (15 routines: SAME 1, CHANGED 4, NEW 10)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_00fe:0000 | 0x3AC60 | 6 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_00fe:000f | 0x3AC6F | 347 | 0x2AA87 | level stats (hit dice, saves, slots) | CHANGED-logic `low` | W | ExperienceClass.LevelStatsDocument, PorParty.RefreshOnLoad, PorGame | variant | spell slots rebuilt from class levels (`cotab-por-import.md`); 159 → 347 instructions (+244 / −56), 27 new branches, calls +2 (1 to Curse-only routines) −2 | W | CotabPorImport.RecalcSpellSlots, CotabFight, CotabProgram.LevelTables |
| tpov_00fe:005e | 0x3ACBE | 336 | — |  | NEW |  |  | inner entry | called from tpov_00af:2f97 (xrefs s151): a called routine without a frame prologue | — |  |
| tpov_00fe:03c6 | 0x3B026 | 247 | — |  | NEW |  |  | new port | class-derived recalculation: THAC0 base, highest level, attacks, slots, saves, thief skills, usability mask (`cotab-por-import.md`) | W | CotabClassChange.Change, CotabPorImport.StrengthCode, CotabPorImport.RecalcClassStats; oracle + test |
| tpov_00fe:0686 | 0x3B2E6 | 123 | 0x2AC36 | see `start-menu.md` 3. Create | CHANGED-logic `low` | W | CharacterModify.Lower, CharacterCreation.Roll, LevelStats.Apply | variant | Wisdom spell bonus (`cotab-por-import.md`); 49 → 123 instructions (+74 / −0), 8 new branches, calls +1 (1 to Curse-only routines) | W | CotabCharacterCreation.Roll, CotabModify.Keep, CotabPorImport.RecalcClericBonus; oracle |
| tpov_00fe:07fb | 0x3B45B | 289 | 0x2ACDC | see `start-menu.md` 3. Create | CHANGED-logic `low` | W | PorSpellData.LevelTables, CharacterCreation.PickClass, LevelStats.Apply | variant | saving throws rebuilt (`cotab-por-import.md`); 86 → 289 instructions (+203 / −0), 28 new branches | W | CotabCharacterCreation.PickClass, CotabPorImport.RecalcSaves |
| tpov_00fe:0aea | 0x3B74A | 224 | 0x2ADB0 | see `start-menu.md` 3. Create | CHANGED-logic `low` | W | PorSpellData.LevelTables, CharacterCreation.PickClass, LevelStats.Apply | variant | thief skills rebuilt (`cotab-por-import.md`); 125 → 224 instructions (+112 / −13), 16 new branches, calls +1 (1 to Curse-only routines) | W | CotabCharacterCreation.PickClass, CotabPorImport.RecalcThiefSkills, CotabVmHooks.ThiefSkillsAsProgram; oracle + test |
| tpov_00fe:0d3e | 0x3B99E | 144 | — |  | NEW |  |  | new port | class change helper (called by the class change); s118: Curse port `CotabClassChange` (`cotab-start-menu.md`) | W | CotabClassChange.Qualifies, CotabClassChange; oracle |
| tpov_00fe:0eed | 0x3BB4D | 358 | — |  | NEW |  |  | new port | class change: new class pick and qualification check (dual class); s118: Curse port `CotabClassChange` (`cotab-start-menu.md`) | W | CotabClassChange, PartyMenuFlow.CotabChangeClass, CotabTextCatalog; oracle + test |
| tpov_00fe:12aa | 0x3BF0A | 33 | — |  | NEW |  |  | new port |  | W | CotabStartMenu.HumanChangeOffered, FightSpells.CanReadScrollCotab; oracle + test |
| tpov_00fe:1306 | 0x3BF66 | 33 | — |  | NEW |  |  | new port |  | W | CotabClassChange.CurrentClass, FightSpells.FirstClassCotab |
| tpov_00fe:1362 | 0x3BFC2 | 29 | — |  | NEW |  |  | new port |  | W | CotabClassChange.CurrentLevel, CotabPorImport.EarlierClassActive, EclMemory.CotabSecondClassActive |
| tpov_00fe:13b2 | 0x3C012 | 13 | — |  | NEW |  |  | new port |  | W | CotabStartMenu.HumanChangeOffered; oracle |
| tpov_00fe:13d1 | 0x3C031 | 17 | — |  | NEW |  |  | new port | reads the level at class change (`cotab-character-format.md`) | W | CotabPorImport.EarlierClassActive, DoorMember, EclMemory.CotabSecondClassActive; oracle + test |
| tpov_00fe:13fa | 0x3C05A | 4 | 0x2AEE5 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_0104, segment 5137, GAME.OVR 0x3C08D–0x3D3E9: menus & UI (21 routines: SAME 14, CHANGED 6, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0104:0000 | 0x3C08D | 6 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_0104:000f | 0x3C09C | 38 | 0x2C8CF | list window: entry k of a list | SAME | W | ListWindowRoutine | reuse |  | W | PoR port (same code) |
| tpov_0104:0076 | 0x3C103 | 25 | 0x2C936 | list window: the list's length | SAME | W | ListWindowRoutine | reuse |  | W | PoR port (same code) |
| tpov_0104:00da | 0x3C167 | 93 | 0x2C99A | menu routine: parse the menu words (digits and capitals start words) | SAME | W | KeyRequest.MenuEntries, Draw.WordCount, DrawLine | reuse | data / strings moved (1) | W | PoR port (same code) |
| tpov_0104:01e9 | 0x3C276 | 180 | 0x2CAA9 | menu routine: draw the menu line | CHANGED-logic | W | DrawLine | variant | 172 → 180 instructions (+8 / −0), calls +4 (4 to Curse-only routines) −4 | W | Program.cs, CombatScreen.CurseLit, ExploreScreen |
| tpov_0104:03d8 | 0x3C465 | 365 | 0x2CC8C | menu routine (horizontal words) | CHANGED-logic med | W | PorAmigaText, Setup.PenSites, DosKeys.KeypadMenuScan | variant | 298 → 365 instructions (+67 / −0), 19 new branches, calls +8 (4 to Curse-only routines) | W | ClientPlayer, CotabRecolouredPicture.StartPasses, CotabSpellMenus.FireShield; oracle + test |
| tpov_0104:07ee | 0x3C87B | 13 | 0x2CFCA | see `start-menu.md` 1a. The introduction | SAME | W | CombatView.Row24Writes, CombatChooser.Attach, CombatChooser.BattleBegins | reuse |  | W | CampScreens, CombatChooser, CotabEndKey; oracle |
| tpov_0104:0804 | 0x3C891 | 52 | 0x2CFE0 | list window: last label at or above k (result unused by 0x2D073) | SAME | W | ListWindowRoutine | reuse |  | W | PoR port (same code) |
| tpov_0104:0897 | 0x3C924 | 121 | 0x2D073 | list window: the rows from the top | CHANGED-logic | W | ListWindowRoutine, Draw.DrawRows | variant | 115 → 121 instructions (+6 / −0), calls +1 (1 to Curse-only routines) −1 | W | ListWindowRoutine.DrawRows (label rows +0x29 in label colour, space fill); Curse only adds a 0 draw argument — list window: clears it, draws the rows from the top, pads each with spaces |
| tpov_0104:09d3 | 0x3CA60 | 31 | 0x2D1A6 | list window: first non-space index | SAME | W | ListWindowRoutine, Draw.Trimmed | reuse |  | W | PoR port (same code) |
| tpov_0104:0a1f | 0x3CAAC | 29 | 0x2D1F2 | list window: last non-space index | SAME | W | ListWindowRoutine, Draw.Trimmed | reuse |  | W | PoR port (same code) |
| tpov_0104:0a65 | 0x3CAF2 | 71 | 0x2D238 | list window: the highlighted row | CHANGED-minor | W | ListWindowRoutine, Draw.DrawLit | small variant | 69 → 71 instructions (+2 / −0) | W | Chrome, Chrome.CurseLitSpan; test |
| tpov_0104:0b07 | 0x3CB94 | 111 | 0x2D2D7 | list window: the row unlit | CHANGED-minor | W | ListWindowRoutine, Draw.DrawLit | small variant | 107 → 111 instructions (+4 / −0) | W | ListWindowRoutine.DrawLit(false) with Trimmed; Curse only adds a 0 draw argument — list window: redraws the current row unlit (row or label colour), trimmed |
| tpov_0104:0c08 | 0x3CC95 | 103 | 0x2D3D2 | see `combat-menu.md` The combat screen (Client) | SAME | W | SpellPageLayout.ListPaging, ListWindowRoutine, ListPage.Step | reuse | data / strings moved (5) | W | PoR port (same code) |
| tpov_0104:0d38 | 0x3CDC5 | 49 | 0x2D502 | see `combat-menu.md` The combat screen (Client) | SAME | W | MenuHighlight.ListEntered, MenuHighlight.ListPaged, ListWindowRoutine | reuse | data / strings moved (9) | W | PoR port (same code) |
| tpov_0104:0dca | 0x3CE57 | 68 | 0x2D594 | see `combat-menu.md` The combat screen (Client) | SAME | W | SpellPageLayout.ListPaging, ListWindowRoutine, ExploreScreen.ListAnswer | reuse | data / strings moved (5) | W | PoR port (same code) |
| tpov_0104:0e9f | 0x3CF2C | 317 | 0x2D669 | vertical list / item list window | CHANGED-logic | W | PartyMenuRequest.PickRequest, SheetRequest.CharacterPageRequest, PartyMenuFlow.Pick | variant | 312 → 317 instructions (+5 / −0), 1 new branch | W | CotabClassChange, MenuHighlight.ListEnteredCotab, PartyMenuFlow; oracle + test |
| tpov_0104:11e4 | 0x3D271 | 52 | 0x2D9A0 | yes / no question | SAME | W | Calls.YesNoWarnPen, HallTrainer.YesNo, CombatChooser.YesNo | reuse | data / strings moved (3) | W | CharacterView.PaladinHeal, CharacterView, PartyMenuFlow.CotabEndSaveQuestion; oracle |
| tpov_0104:1253 | 0x3D2E0 | 58 | 0x2DA0F | builds a linked list of N records of 0x2E bytes (GetMem each, next pointer at +0x2A; read s151) | SAME | W | — | reuse |  | W | oracle |
| tpov_0104:1306 | 0x3D393 | 29 | 0x2DAC2 | see `camp.md` Magic menu | SAME | W | — | reuse |  | W | oracle |
| tpov_0104:1358 | 0x3D3E5 | 4 | 0x2DB14 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_0109, segment 526d, GAME.OVR 0x3D46C–0x3D4E7: core helpers (5 routines: SAME 1, CHANGED 1, NEW 3)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0109:0000 | 0x3D46C | 4 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_0109:0005 | 0x3D471 | 14 | — |  | NEW |  |  | new port |  | W | CotabPictures.MarkerCell, CotabProgram.OverlandMarkerTables; test |
| tpov_0109:002e | 0x3D49A | 14 | START 0x36FE | overland interface redraw (sets DS:49F3 := 3, then five drawing rows of their own) | CHANGED-logic `low` | W | PorGame.RunLoadedEntry, ClientPlayer.OtherLayout, AreaLoop.OverlandInterfacePending | variant | 14 → 14 instructions (+6 / −6), calls +2 (1 to Curse-only routines) −5 | W | CotabPictures.MarkerBlinks/MarkerCell/MarkerOn drawn by ExploreScreen (cotab-ecl.md "The overland marker"); ledger PoR partner wrong — overland marker on: keeps the 8x8 cell under it (DS:65E4), draws the marker |
| tpov_0109:005d | 0x3D4C9 | 9 | — |  | NEW |  |  | new port |  | W | CotabPictures.MarkerOn (blink off = Client redraw without the marker); cotab-ecl.md "The overland marker" — overland marker off: puts the kept 8x8 cell back |
| tpov_0109:0077 | 0x3D4E3 | 4 | START 0x3C3E | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_010d, segment 5275, GAME.OVR 0x3D4EE–0x3D697: explore & overland (6 routines: SAME 4, CHANGED 1, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_010d:0000 | 0x3D4EE | 7 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_010d:0014 | 0x3D502 | 21 | 0x2DC4E | see `view3d.md` Backdrop | SAME | W | BackdropRule.Horizon1 | reuse |  | W | CotabBackdrop.Redraw; oracle + test |
| tpov_010d:0048 | 0x3D536 | 21 | 0x2DC82 | see `view3d.md` Backdrop | SAME | W | BackdropRule.Horizon2 | reuse |  | W | PoR port (same code) |
| tpov_010d:007c | 0x3D56A | 25 | 0x2DCB6 | see `view3d.md` Backdrop | SAME | W | BackdropRule.Ground | reuse |  | W | PoR port (same code) |
| tpov_010d:00ba | 0x3D5A8 | 82 | 0x2DCF4 | 3D view / overland redraw (window, backdrop, marker) | CHANGED-logic med | W | ClientPlayer.ViewBoxBlank, ClientPlayer.DrawInterface, ClientPlayer.SwitchRedrawn | variant | 114 → 82 instructions (+14 / −46), 5 new branches, calls +1 (1 to Curse-only routines) −2 | W | EclMemory.SkyLatched, EclMemory.BigPictureRedraw, EclVm.EntryRedraw; oracle + test |
| tpov_010d:01a5 | 0x3D693 | 4 | 0x2DE27 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_0110, segment 5290, GAME.OVR 0x3D6A6–0x3DF43: drawing (12 routines: SAME 5, CHANGED 4, NEW 3)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0110:0000 | 0x3D6A6 | 5 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_0110:000a | 0x3D6B0 | 50 | 0x2E0CE | picture frame draw | CHANGED-logic med | W | — | variant | 31 → 50 instructions (+19 / −0), 2 new branches, calls +2 (1 to Curse-only routines) −1 | W | ClientPlayer, CotabEndScreens, CotabRecolouredPicture; oracle + test |
| tpov_0110:008d | 0x3D733 | 16 | 0x2E11E | wrapper over tpov_0110:000a (picture number as given, first argument 0; read s151) | SAME | W | — | reuse |  | W | PoR port (same code) |
| tpov_0110:00ad | 0x3D753 | 17 | 0x2E13E | wrapper over tpov_0110:000a (picture number + 5, first argument 0; read s151) | SAME | W | — | reuse |  | W | PoR port (same code) |
| tpov_0110:0103 | 0x3D7A9 | 450 | 0x2E170 | picture / sprite loader (frame table DS:6ABE) | CHANGED-logic med | W | PictureAnimation, ViewPicture.ViewPictures, ViewPictures.Find | variant | 404 → 450 instructions (+61 / −15), 5 new branches, calls +6 −1 | W | CampScreens.CotabPictures, ClientPlayer, CotabEndScreens |
| tpov_0110:0556 | 0x3DBFC | 41 | 0x2E55D | picture free (frame table) | SAME | W | ViewPictures.DrawSprite | reuse | data / strings moved (6) | W | ClientPlayer, EclMemory.LoadedPicture, EclMemory.LoadedPictureName; test |
| tpov_0110:05d8 | 0x3DC7E | 110 | 0x2E6A7 | see `combat-format.md` Shop | CHANGED-logic med | W | — | variant | 80 → 110 instructions (+30 / −0), 2 new branches, calls +4 | W | CotabEndScreens, CotabEndHeadBody |
| tpov_0110:06dc | 0x3DD82 | 35 | 0x2E765 | see `combat-format.md` Shop | SAME | W | — | reuse | data / strings moved (6) | W | PoR port (same code) |
| tpov_0110:074d | 0x3DDF3 | 74 | 0x2E7D6 | sprite renderer (encounter close-up frame) | CHANGED-calls | W | ViewPictures.DrawSprite | small variant | same code, calls +1 (1 to Curse-only routines) −1 | W | EncounterHost.DrawCotab, EncounterHost; test |
| tpov_0110:080c | 0x3DEB2 | 51 | — |  | NEW |  |  | new port |  | W | EclVm.DoLoadFilesCotab, EclVm, CotabPictures.Load; test |
| tpov_0110:087a | 0x3DF20 | 12 | — |  | NEW |  |  | new port |  | W | ClientPlayer.PictureCovered, CotabEndScreens, ExploreScreen.DrawBigPictureLayout; oracle + test |
| tpov_0110:0899 | 0x3DF3F | 4 | 0x2E88E | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_0116, segment 531a, GAME.OVR 0x3DFC2–0x3F412: drawing (13 routines: SAME 4, CHANGED 8, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0116:0000 | 0x3DFC2 | 6 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_0116:000f | 0x3DFD1 | 148 | 0x2E8F7 | area map draw | CHANGED-minor | W | — | small variant | 149 → 148 instructions (+0 / −1), calls +1 −1 | W | AreaMap (view3d.md DrawAreaMap, PoR 0x2E8F7) (PoR 0x2E8F7 logic); Curse area maps 0 px vs DOSBox-X (cotab-program-tables.md saves B, F, J) — area map: 11x11 squares of wall symbols around the party, then the arrow |
| tpov_0116:0165 | 0x3E127 | 12 | 0x2EA4C | view colours: backdrop bytes DS:6A60–6A63 | SAME | W | Program, GameClock.BackdropRule | reuse | data / strings moved (4) | W | CotabBackdrop.Redraw |
| tpov_0116:0184 | 0x3E146 | 271 | 0x2EA6B | 3D view: backdrop (sky / ground colours DS:6A60–6A63) | CHANGED-logic `low` | W | — | variant | 68 → 271 instructions (+203 / −0), 14 new branches, calls +10 (6 to Curse-only routines) | W | EclMemory.SkyLatched, CotabBackdrop, CotabBackdrop.Fills; oracle + test |
| tpov_0116:0434 | 0x3E3F6 | 108 | 0x2EB08 | 3D view: DrawWallPiece | CHANGED-constants | W | — | small variant | same code, 3 array base not in the data maps | W | View3D.DrawWallPiece (PoR 0x2EB08 on Curse wall-set data); Curse 3D views 0 px vs DOSBox-X (cotab-program-tables.md) — 3D view: draws one wall piece |
| tpov_0116:0542 | 0x3E504 | 18 | 0x2EC16 | range test: both arguments in 0..15, the view grid (read s151; `EncounterRules.ViewDistance`) | SAME | W | EncounterRules.ViewDistance | reuse |  | W | PoR port (same code) |
| tpov_0116:0573 | 0x3E535 | 122 | 0x2EC47 | see `combat-map.md` The wall between two squares | CHANGED-minor | W | AreaMap, ArenaBuilder.WallBetween, DoorMap.FaceBarrier | small variant | 120 → 122 instructions (+2 / −0) | W | EclVm.RunStepCommand, EclVm.ForwardKey, AreaLoop.VmStep; oracle + test |
| tpov_0116:06a2 | 0x3E664 | 105 | 0x2ED72 | see `combat-format.md` CALL ids (handler | CHANGED-minor | W | AreaLoop.ViewDrawn, AreaMap, EncounterHost.Call | small variant | 103 → 105 instructions (+2 / −0) | W | DoorMap wall type (0x2ED72) + noWrapOffMap (CotabImporter.NoWrapScripts); EncounterHost.Call; cotab-ecl.md "No-wrap scripts" — map accessor: wall of a square's face, off-map wraps except scripts 0/10 |
| tpov_0116:07a5 | 0x3E767 | 46 | 0x2EE71 | see `combat-format.md` CALL ids (handler | CHANGED-minor | W | AreaLoop.EventHere, AreaMap, EncounterHost.StepForward | small variant | 45 → 46 instructions (+1 / −0) | W | ArenaBuilder.BuildDungeonCotab, EncounterHost; oracle |
| tpov_0116:0820 | 0x3E7E2 | 826 | 0x2EEF4 | 3D view draw (Draw3DView) | CHANGED-logic | W | ExploreScreen, AmigaMenuPens.DrawRoster, AreaLoop.ViewDrawn | variant | 827 → 826 instructions (+3 / −4), calls +1 −1 | W | ExploreScreen, AreaLoop.ViewOverBigPicture, CotabBackdrop.Redraw; oracle + test |
| tpov_0116:1025 | 0x3EFE7 | 278 | 0x2F6FF | wall-set loader (WALLDEF<d>) | CHANGED-logic med | W | WallSetCache, WallSetCache.Loaded, EclMemory.WallSetRequested | variant | 258 → 278 instructions (+26 / −6), calls +5 | W | EclVm.DoLoadPiecesCotab, EclProfiles, WallSetCache.StoresTenAsZero |
| tpov_0116:130d | 0x3F2CF | 124 | 0x2F9BE | see `ecl-format.md` Where the scripts live | SAME | W | Attempt.PorEncounterData, AreaLoop.LoadMap | reuse | data / strings moved (10) | W | EclVm.DoLoadFilesCotab |
| tpov_0116:144c | 0x3F40E | 4 | 0x2FAFD | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_011c, segment 5460, GAME.OVR 0x3F485–0x40031: combat (9 routines: SAME 3, CHANGED 5, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_011c:0000 | 0x3F485 | 4 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_011c:0005 | 0x3F48A | 17 | 0x2FB52 | see `spells-effects.md` Handlers 73–139 | SAME | W | CombatMap, FightSpells.LightningBreath | reuse |  | W | PoR port (same code) |
| tpov_011c:0033 | 0x3F4B8 | 158 | 0x2FB80 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-minor | W | BuildTargetList, SortTargets | small variant | 158 → 158 instructions (+2 / −2) | W | SortTargets (same sort, list base moved DS:6EAE); targets oracle 300 cases (cotab-fight.md "Targets") — sort target list by distance then slot parity |
| tpov_011c:01a5 | 0x3F62A | 58 | 0x2FCF2 | see `combat-menu.md` The combat screen (Client) | CHANGED-logic `low` | W | CombatChooser.Flight, Body.LineWalk, LineWalk.Start | variant | 99 → 58 instructions (+10 / −51) | W | FightSpells |
| tpov_011c:024c | 0x3F6D1 | 133 | 0x2FE1E | see `combat-menu.md` The combat screen (Client) | CHANGED-logic `low` | W | CombatChooser.Flight, Body.LineWalk, LineWalk.Next | variant | 111 → 133 instructions (+66 / −44), 5 new branches | W | CotabLine.Step |
| tpov_011c:03f1 | 0x3F876 | 141 | 0x2FF74 | see `combat-menu.md` Aim | CHANGED-constants | W | ManualView, ManualView.LineReached, FightMenu.Manual | small variant | same code, 3 array base not in the data maps, 1 constant, 28 local variable offsets | W | EffectHandlers.CotabRays, FightSpells, FightSpells.SightWalk; oracle |
| tpov_011c:054a | 0x3F9CF | 410 | 0x300CD | see `combat-menu.md` Cast , from the menu with no spell) | CHANGED-constants | W | FightSpells.CastNow, Body.IsDirToward | small variant | same code, 2 array base not in the data maps | W | FightMoves.FreeAttacksCotab; oracle |
| tpov_011c:08d8 | 0x3FD5D | 297 | 0x3045B | see `combat-menu.md` Candidates | SAME | W | FightSpells.AimAuto, CombatCastOutcome.IFightTargetList, MonsterAi.AreaAround | reuse | data / strings moved (13) | W | CombatMap.SecondListed, EffectHandlers, EffectHandlers.CotabBerserk; oracle + test |
| tpov_011c:0ba8 | 0x4002D | 4 | 0x3072B | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_0121, segment 551b, GAME.OVR 0x4003C–0x41400: combat (24 routines: SAME 10, CHANGED 13, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0121:0000 | 0x4003C | 6 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_0121:000f | 0x4004B | 41 | 0x3073A | see `combat-menu.md` The downed picture | CHANGED-constants | W | CombatView.HitMarkerSize, CombatScreen.DrawMap, CombatMap | small variant | same code, 2 array base not in the data maps | W | CombatView.HitMarkerSize / CombatScreen.DrawMap (display, moved tables only) — downed picture / hit marker size |
| tpov_0121:0077 | 0x400B3 | 51 | 0x307A2 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | SAME | W | — | reuse | data / strings moved (7) | W | PoR port (same code) |
| tpov_0121:00f2 | 0x4012E | 30 | 0x3081D | see `start-menu.md` Icon editor | CHANGED-logic med | W | CombatPage.Grey, CombatScreen, DrawIcons | variant | 17 → 30 instructions (+13 / −0), 1 new branch, calls +2 (2 to Curse-only routines) | W | oracle |
| tpov_0121:0130 | 0x4016C | 30 | 0x3083F | see `combat-format.md` The fight | CHANGED-logic med | W | CombatPage.Grey | variant | 17 → 30 instructions (+13 / −0), 1 new branch, calls +2 (1 to Curse-only routines) | W | ClientPlayer, PartyMenuScreen |
| tpov_0121:016e | 0x401AA | 192 | 0x30861 | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) | CHANGED-constants | W | CombatArt | small variant | same code, 1 array base not in the data map, 2 record field offsets, 1 text | W | CombatArt (display, Curse record offsets and text moved) — combat icon art for a creature |
| tpov_0121:031c | 0x40358 | 87 | 0x30A0F | see `combat-menu.md` The combat screen (Client) | CHANGED-layout | W | CombatView.Scroll, CombatChooser.Downed, Fight.TurnEnded, CombatView.CursorDrawnOver, CombatView.GroundDrawnOver, CombatView.Copied | reuse + Curse layout | same code, 2 record field offsets, 2 text | W | oracle |
| tpov_0121:03e7 | 0x40423 | 122 | 0x30ADA | see `combat-menu.md` Menu | SAME | W | EffectHandlers.PutOutOfPlay, CombatMap, CombatMap.Rebuild | reuse | data / strings moved (13) | W | FightMoves.MoveOneCotab; oracle + test |
| tpov_0121:0505 | 0x40541 | 42 | 0x30BF8 | see `combat-menu.md` Aim | SAME | W | FightSpells.CureTarget, CombatMap.Contents, FightSpells.StinkingCloud | reuse | data / strings moved (2) | W | FightSpells.SlotAt, FightSpells.CotabCone, FightSpells.CotabDispelClouds; oracle |
| tpov_0121:0572 | 0x405AE | 200 | 0x30C65 | see `spells-effects.md` Spells | CHANGED-constants | W | CombatChooser.StepDrawing, EffectHandlers.PutOutOfPlay, Fight.StepDrawing | small variant | same code, 2 array base not in the data maps | W | FightSpells.CotabDimensionDoor; oracle |
| tpov_0121:0730 | 0x4076C | 18 | 0x30E23 | see `combat-menu.md` The combat screen (Client) | SAME | W | CombatView.InView | reuse |  | W | FightMoves; oracle |
| tpov_0121:0761 | 0x4079D | 79 | 0x30E54 | see `combat-menu.md` The combat screen (Client) | SAME | W | CombatChooser.DefenderTurned, CombatChooser.FacingDrawn, CombatChooser.AnyCellInView | reuse | data / strings moved (4) | W | CombatChooser.CotabStepFaced, CombatChooser, Fight.MakeAttackCotab; oracle |
| tpov_0121:081b | 0x40857 | 167 | 0x30F0E | see `combat-menu.md` View scrolling | CHANGED-constants | W | CombatView.Rebuild | small variant | same code, 1 array base not in the data map, 1 constant | W | CombatView.Rebuild (same scroll logic; only the tile draw's first arg 0 vs PoR 1, display) — scroll the 7x7 combat view to show a square |
| tpov_0121:09dd | 0x40A19 | 142 | 0x310D0 | see `combat-menu.md` Menu | CHANGED-constants | W | CombatView.Cursor, CombatView.Scroll, FightMenu.GodsIntervene | small variant | same code, 2 array base not in the data maps, 3 record field offsets, 1 text | W | CombatChooser, FightMoves, FightSpells.CotabFireball |
| tpov_0121:0b3f | 0x40B7B | 99 | 0x31232 | see `combat-format.md` Attacks | CHANGED-logic | W | CombatView.Scroll, CombatChooser.Posed, CombatChooser.DefenderTurned, CombatChooser.FacingDrawn | variant | 98 → 99 instructions (+6 / −5), 3 new branches | W | CombatChooser.CotabStepFaced, CombatChooser, Fight.MakeAttackCotab; oracle + test |
| tpov_0121:0c32 | 0x40C6E | 17 | 0x31321 | see `combat-menu.md` Callers | SAME | W | EffectHandlers.PutBackOnSquare, CombatMap.Position, EffectHandlers.Fly | reuse | data / strings moved (1) | W | EffectHandlers; oracle |
| tpov_0121:0c5a | 0x40C96 | 17 | 0x31349 | see `combat-menu.md` Callers | SAME | W | EffectHandlers.PutBackOnSquare, CombatMap.Position, EffectHandlers.Fly | reuse | data / strings moved (1) | W | PoR port (same code) |
| tpov_0121:0c82 | 0x40CBE | 17 | 0x31371 | see `spells-effects.md` Triggers | SAME | W | IFightTargetList, CombatMap.IconSize, AroundCreature | reuse | data / strings moved (1) | W | PoR port (same code) |
| tpov_0121:0caa | 0x40CE6 | 32 | 0x31399 | see `combat-menu.md` Menu | SAME | W | CombatMap.Slot, Body.ClearIconSize, EffectHandlers.SlotOf | reuse | data / strings moved (3) | W | EffectHandlers.CotabGrab; oracle + test |
| tpov_0121:0d04 | 0x40D40 | 146 | 0x313F3 | see `combat-menu.md` Move | CHANGED-logic | W | CombatMap.Probe, IsOffMap, TerrainUnder | variant | 139 → 146 instructions (+10 / −3), 1 new branch | W | CombatMap.ProbeCotab, CombatMap.PlaceCotab, FightMenu.MoveCotab; oracle + test |
| tpov_0121:0e6f | 0x40EAB | 295 | 0x3154B | see `combat-format.md` Attacks | CHANGED-logic med | W | CombatView.HitMarker, CombatChooser.AttackMessage, CombatChooser.AttackEnd | variant | 257 → 295 instructions (+51 / −13), 3 new branches, calls +3 (1 to Curse-only routines) −3 | W | CombatChooser, CombatChooser.MessageUnit, CombatView.HitMarkerAlt; oracle + test |
| tpov_0121:115a | 0x41196 | 197 | 0x317E1 | see `combat-menu.md` Move | CHANGED-logic | W | FightMenu.Move, EffectHandlers.PutBackOnSquare, EffectHandlers.Revive | variant | 191 → 197 instructions (+6 / −0) | W | CombatMap.PlaceCotab, FightMenu, FightSpells.CotabDimensionDoor; oracle |
| tpov_0121:1356 | 0x41392 | 40 | 0x319D2 | see `combat-format.md` The fight | CHANGED-logic | W | CombatView.CursorSize, CombatChooser.Centered, CombatChooser.TurnStarted | variant | 38 → 40 instructions (+2 / −0), 1 new branch | W | CombatChooser; oracle |
| tpov_0121:13c0 | 0x413FC | 4 | 0x31A35 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_012a, segment 5658, GAME.OVR 0x4143D–0x41A5D: drawing (7 routines: SAME 3, CHANGED 3, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_012a:0000 | 0x4143D | 5 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_012a:002c | 0x41469 | 75 | 0x31A8E | tile set loader (DAX read, copy into DS:5E52) | CHANGED-logic | N | OverlandPicture.PorOverlandArt, CombatPicture.CombatArt, CombatArt.RareFirstTile | not ported (N) | 76 → 75 instructions (+2 / −3) | — |  |
| tpov_012a:00f7 | 0x41534 | 38 | 0x31B5D | overland / area-map tile draw | CHANGED-minor | W | OverlandPicture.PorOverlandArt, CombatArt.Ground | small variant | 38 → 38 instructions (+2 / −2), calls +2 (2 to Curse-only routines) −2 | W | CombatArt.Ground / OverlandPicture.PorOverlandArt (tile > 0x7F from second set AND 0x7F, as PoR 0x31B5D); only the blit call is Curse's — tile draw: tile id < 0x80 from set 1, else set 2 with the high bit cleared |
| tpov_012a:0156 | 0x41593 | 40 | 0x31BBA | see `combat-menu.md` The combat screen (Client) | SAME | W | CombatArt.Party | reuse | data / strings moved (6) | W | EclVm; oracle |
| tpov_012a:01d0 | 0x4160D | 353 | 0x31C34 | see `start-menu.md` 3. Create | SAME | W | CombatArt.Monster, CombatArt.Party, CombatArt.Draw | reuse | data / strings moved (28) | W | CombatArt.CotabColours, CombatView.ResetPartySlotIcons, CombatScreen; test |
| tpov_012a:0504 | 0x41941 | 113 | 0x31F68 | see `combat-menu.md` The combat screen (Client) | CHANGED-logic | W | CombatScreen.Mirrored, DrawIconPair | variant | 130 → 113 instructions (+0 / −17), calls +1 (1 to Curse-only routines) −2 | W | CombatArt.Draw with CombatScreen.Mirrored (facing ≥ 4 mirrored); Curse drops PoR's DS:4A1E video-mode branch only — combat icon draw: the creature's icon, mirrored by facing, at x·3/y·3 |
| tpov_012a:061c | 0x41A59 | 4 | 0x320AC | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |

#### Unit tpov_0130, segment 56bb, GAME.OVR 0x41ACC–0x42390: Curse only (3 routines: SAME 0, CHANGED 0, NEW 3)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_0130:0000 | 0x41ACC | 4 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_0130:023e | 0x41D0A | 772 | — |  | NEW |  |  | new port | ECL trace with the opcode names (debug mode) | N | debug only: called by the ECL run loop tpov_003c:3654 only when DS:4FDA (developer word + Ctrl-D); the Client has no debug mode — ECL trace: writes the opcode name to the debug log (settled s151 (b): debug only) |
| tpov_0130:08c0 | 0x4238C | 4 | — |  | NEW |  |  | new port |  | N | empty routine (unit init of the debug-trace unit; called at root:0066) — empty unit init |

#### Unit tpov_019c, segment 5748, GAME.OVR 0x42411–0x426D6: drawing (4 routines: SAME 1, CHANGED 2, NEW 1)

| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | Verdict | Note | Curse St | Curse evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| tpov_019c:0000 | 0x42411 | 4 | — |  | NEW |  |  | none (unit head) |  | — |  |
| tpov_019c:0045 | 0x42456 | 112 | 0x32270 | 8X8D tile-block loader into symbol blocks 0–4 (start-up, wall sets); fatal when missing | CHANGED-logic med | W | PorViewArt.Load, PorViewArt.LoadWallSet, IndexedFrame.DrawTile | variant | 106 → 112 instructions (+10 / −4), calls +2 −2 | W | importer carries 8X8D blocks 202/203; Client Chrome.CurseFrame / CotabFrame.Symbol and wall pieces (cotab-frame.md, s114/116) — 8X8D tile-block loader into symbol blocks 0-4; fatal when missing |
| tpov_019c:0171 | 0x42582 | 127 | 0x32392 | wall / tile piece draw | CHANGED-calls | W | — | small variant | same code, 1 array base not in the data map, 2 constants; calls +1 (1 to Curse-only routines) −1 | W | FramePiece, WindowFrameDocument |
| tpov_019c:02c1 | 0x426D2 | 4 | 0x324E2 | empty routine (unit init or empty handler) | SAME `low` | W | — | reuse |  | W | PoR port (same code) |
<!-- /gen:units -->
