# Capturing VM state, traces and screens from DOSBox-X (Pool of Radiance, DOS v1.3)

How to get the original game's ECL VM state, a per-opcode trace, uninitialised locals and whole-screen frame
sequences out of DOSBox-X, so the headless VM, the fight code and the Client can be compared against the original.
Written for DOSBox-X 2026.01.02 (Ubuntu package) and PoR v1.3 (WizardWorks image); the last section runs single
routines under unicorn instead. Rules for running emulators (virtual screen, no sound, one at a time): `AGENTS.md`.

The tools below hold PoR v1.3 addresses (DS offsets, GAME.OVR patch sites, save offsets). For a later game the
method carries over step by step: build a test copy with the copy protection patched (`cotab_dosbox_game.py` does
it for Curse v1.3), find the data segment from the DOS memory chain, find the VM's far pointers and the ECL run
loop's first instruction to hook, and patch test code into a save's script area.

## What the installed DOSBox-X can do

- **No debugger.** The build has no internal debugger: `--help` does not list the debug options, the debugger's
  command set is absent from the binary and it does not link a curses library; `-break-start` boots normally.
  So no breakpoints, no memory view, no heavy logging. Building DOSBox-X with `--enable-debug` would add them; not done.
  Resident hooks (INT 66h, below) and save states stand in for it.
- **Save states work** and are the memory dump. With `[dosbox] savefile=<path>` and `compresssaveparts=false`,
  F12+S writes a zip (about 39 MB) and F12+L loads it again (`forceloadstate=true` avoids refusals after a restart;
  `saveremark=false`, already set by `dosbox_xvfb.sh`, avoids a dialog). The zip entry `Memory` is a 0x88-byte
  header followed by guest RAM from physical address 0 (checked: the BIOS data area and the DOS memory chain sit at
  the expected places after the header). The path is fixed: copy the state file away after each save.
- **State loading is fragile in this build.** What held up and what did not:
  - Loading a state right after it was saved, in the same boot, works; the game is deterministic from a state (a
    second run from the same state ended on the same RandSeed), so a wrong key is undone by reloading.
  - Loading a state into a freshly started emulator (F12+L after a restart, `forceloadstate=true`), into a later
    boot, or after the game went on for a while crashed DOSBox-X (right after "Loaded").
  - With a resident probe loaded (RESIDUE.COM), F12+L crashed the emulator (malloc error).
  - Under `machine=svga_s3` a state saved and loaded back in the same run can come back with a garbled display
    (eight squeezed copies of the screen; the game runs on), on the 3D screen in particular; `MACHINE=ega` gave a
    clean screen at a fight start. Later, loading an edited state crashed DOSBox-X or garbled its screen at the
    party menu too, under both machines: use "The same dice without states" when the dice must match.
  - When a state will not do, boot and load the game's save slot from the party menu instead.
- **Port E9 logging works:** `[dosbox] bochs debug port e9 = true` logs text written to port 0xE9, one line per
  newline, as `Bochs port E9h: <text>` in the `[log] logfile`. Used for the trace and the probes below; strip the
  log with `grep -a 'E9h' LOG | sed 's/.*E9h: //'`.

## Test copy, driving and timing

- **Test copy.** `python3 -I tools/scripts/por_dosbox_game.py IMAGE OUTDIR` builds a scratch game folder from the
  image (code-wheel patch on); `--trace` / `--residue` add the hooks below. Start it with `dosbox_xvfb.sh` plus
  `CONF_EXTRA` holding the save-state lines above, drive it with `dosbox_xvfb.sh key`; F12+S is xdotool
  `keydown F12 key s keyup F12` on the focused window.
- **Booting to a slot.** Return on the logo stays in the key buffer, so the title, credits and code wheel go past
  (start-menu.md section 1a); then L, the slot letter, and Up (one step: vector 0 runs the test code). The slower path is
  three Returns for the intro and the code wheel, L, the letter (about 15 s at 3000 cycles). The Client gets
  `--game GAMEDIR --save X` on the same folder (its module is imported from it) and the same Up. To start on the
  party menu instead, give both the debug word: DOSBox-X `START STING`, the Client `--param STING` (session only; in play the START WORD
  row with DEBUG TOOLS on) (the introduction and the code wheel are skipped); for party-menu and creation checks use one game copy per side, so their roster
  files stay apart.
- **Deadline.** `dosbox_xvfb.sh` runs DOSBox-X under `timeout -s KILL $DEADLINE` (seconds, default 3600) with nice 19
  and ionice idle: set `DEADLINE` to the run's length.
- **Timing.** Use the script's default 3000 cycles for anything timed: Turbo Pascal's Delay is calibrated by a loop
  at start-up, and at `cycles=max` Delay(3000) took about 0.3 s; at 3000 cycles it measured 3.0 s. The intro's
  lightning rate also scales with the cycles (start-menu.md section 1a).
- **Keys.** In the cast list the arrow keys did not move the highlight in DOSBox-X; **Home** (keypad 7) moves it up
  one. Quick (Q) at each member's combat menu lets a fight run alone; pressing D and then Q at the combat menu
  dropped the game to DOS.

## Test saves

Most checks need the game at a point a normal play reaches only late. Patch test code into a copy of save A
instead; vector 4 runs on load, vector 0 on the first step.

- **Script area.** Save offset 5121 + A − $9900 holds script address A. Vectors that only count their runs, or
  point at real event code of ECL2 block 20 (or code copied from another block to the same addresses), try one
  instruction in the real game. The golden captures' test save holds CLOCK, special reads, COMPARE residue and
  PRINT of a number, with a state taken at its menu and a trace that ends in the 0x1F hang.
- **Other VM cells.** The $6B00 area sits at save offset 2049 + 2 × (address − $6B00) (e.g. $6DC6); writing it
  straight into the save works, while a script SAVE #0 → [$6DC6] before CLRMON hung DOSBox-X at the step (not
  looked into `[?]`).
- **Party position.** Save offset 12801: x, y, facing, wall ahead, event byte (from `geo.py dump`).
- **Another map of the same disk.** Vector 4 = LOADFILES + LOADPIECES of that map, the party position as above
  (used for the one-way wall steps; `door_relock` is a real round trip out of the Slums and back).
- **Another disk.** Set save byte 0 and $6E12 to the disk, $49C5 to a map of that disk, the party position, and
  wall sets $4AFA–$4AFF to blocks that exist in that disk's `WALLDEF`/`8X8D` files. The graveyard's own LOADPIECES
  21/22/20 failed both from the saved cells and from vector 4 (the game reports it cannot load the wall set);
  1/3/20 loads (the 3D view looks wrong, the fight does not care: the combat arena comes from the GEO map).
- **Member files.** A save names its members' files by the stems stored in it (`CHRDATA1` …), so a save with its own
  member files needs those stems changed too. Edit the copied `CHRDAT*.SAV` records (`character-format.md`):
  memorised spell ids at 0x17–0x2B (the cast list shows them in slot order, the highlight starts on the last), HP at
  0x32, 0xB1, 0x11B (200 for long fights), saves vs. poison 0x6D (21 so a poisoned hit lands), item records (e.g.
  name word 118, Mirror, at item byte 0x2F; a dagger replaced by the sling ITEM1.DAX block 53 record 12, readied).
- **Encounter.** Vectors 1–4 → EXIT and vector 0 → `CLRMON; LOADMON m, n, icon; …; COMBAT; EXIT` (`0B 00 m 00 n 00
  icon` per LOADMON, `1C`, `24`, `00`). One step forward runs vector 0 and the fight starts. `m` is a block of
  `MON<disk>CHA.DAX` (list them with `gbchar.py monsters`), `icon` a block of `CPIC<disk>.DAX` (`dax.py list`; the
  area scripts use the monster id when it exists).
- **Monsters of another disk**: copy `MON<n>CHA.DAX`, `MON<n>ITM.DAX`, **`MON<n>SPC.DAX`** and `CPIC<n>.DAX` over
  the current disk's names in the scratch copy (with CHA alone the monsters load with **no effects** on both sides).
  Monster records can also be changed in the scratch copy's `MON2CHA.DAX` (blocks re-packed with the DOS RLE; the
  game loaded them), e.g. for low HP.
- **Tools.** `tools/scripts/fight_save.py BASE OUT CODEHEX` with `--mon`, `--hp`, `--spells`, `--monpatch`, `--data`,
  `--char`, `--vm` writes save A's script area with vector 0 = the code under test (CLRMON; LOADMON …; COMBAT, ENCMENU
  or PRINT before it, CLEARBOX / PROTECT data in the script area) and the edits above. `python3 -I
  tools/scripts/por_test_saves.py GAMEDIR` writes slots B–I into a scratch game copy, each starting on a screen that
  only shows at the end of a long play (the party destroyed, the end game, a shop; the list is in the script).

Set-ups that were used, for reuse:

- Flights and specials: save A on disk 2 with the monster disk's files copied in, every member's HP 200, Phineas's
  dagger replaced by the sling, Mirror at byte 0x2F of Thrender's and Bakshi's weapons and of Rhiannon's and Sean's
  armour and shields, spells written at 0x17 (Bless, Hold Person for Sean; Sleep, Charm Person, Magic Missile for
  Darkstar). Monsters: MON5 66, 1, 66 (Tyranithraxus: breath 88, fear aura), MON5 49, 1, 49 (medusa), MON4 23
  (vampire: charm gaze 84, level drain), MON6 65 × 2 (ankheg: acid breath 121), MON2 26 (basilisk: gaze 83), MON2
  4 × 4 (orcs off view, for the aim). Party turns: Done, Quit (no draws). Seeds (DS:4428 before the step, `--seed`
  for the Client): 424744245 (breath), 273946116 (medusa).
- An AI caster on demand: vector 0 = CLRMON; SETUPMON 4, 2, 4; LOADMON 94, 1, 94; COMBAT (one MON2 94, the level-3
  magic-user); its memorised list in `--monpatch 94:0x18=…,0x19=…,0x1A=…` (spell ids, 0 = none), its wand unreadied
  (MON2ITM block 94 byte 0x34 = 0, so the item pick 0xAFA4 cannot pre-empt the cast), class byte 0x2F = 2 and movement
  0x72 = 2 to make it step (a class-5 magic-user never advances), the party at 200 HP and moved by save bytes
  12801–12803. A member dying at the start (`--char 6:0x10C=5,0x11B=0`) makes every round end with the teammate-dying
  line.

Game saves are also a coarser oracle on their own: the save file holds the same four VM areas (`save-format.md`), so
"do X, save in camp, diff the save" works without any emulator feature, but only at points where the game lets you
save.

## Controlling the dice

The game seeds RandSeed (DS:4428, dword) from the DOS clock at start-up, so it differs on every boot.

- **Choosing the seed in a state.** A state's RAM can be edited and loaded back. Copy the zip with every entry as it
  is except `Memory`, where RandSeed sits at 0x88 + DS·16 + 0x4428 (DS from `dosbox_state.State`;
  `fight_frames.py seed` does it), put the copy at the `savefile` path and press F12+L in the running emulator at
  once (boot, load the slot, F12+S, seed, F12+L): the game goes on from the edited seed, and the Client gets the same
  value with `--seed`. Used to get the 1-in-10,000 rare terrains 28/29 into an outdoor fight (`combat-menu.md`
  "Ground"): the seed that a wanted arena needs is found offline with `ArenaBuilder` once the number of draws between
  the state and the builder is known (rebuild the boot's own arena from its seed for each count until one matches).
- **The same dice without states.** When state loading fails (above), in the DOSBox-X copy only, replace the
  start-up's Randomize call at GAME.OVR file offset 0xEBD5 (`9A 47 12 F8 0A`, a far call to START 0xC1C7) with five
  `90` bytes: RandSeed then keeps its initial 0, and the Client started with `--seed 0` draws the same numbers. With
  the same keys both sides then placed and played whole fights alike (combat-menu.md party-destroyed row 24,
  combat-ai.md "The messages on screen"). The Client's copy needs no patch.
- **Curse: the same dice without states** (s129). Its start-up `tpov_0060:0054` calls Randomize (root:a5e1: INT 21h
  AH=2Ch, CX → RandSeed DS:47F0, DX → DS:47F2) once, at `tpov_0060:008e` (GAME.OVR 0xF5F6, `9A 71 16 F7 08`);
  `cotab_dosbox_game.py IMAGE OUT --seed0` replaces it with five `90`: RandSeed keeps its initial 0, the Client
  takes `--seed 0`.
- **Seed at COMBAT** (Curse, s129). `tools/dosbox/seedprobe_cotab.s` (SEEDPRB.COM) is ECLTRACE's hook (same `--trace`
  patch, same two-line start `SEEDPRB` / `START …`, `bochs debug port e9 = true`) that does nothing but, when the
  instruction about to run is COMBAT (0x24), write `S hhhh llll` (RandSeed high, low word as it was) to port E9 and
  set RandSeed := SEED_HI:SEED_LO (`--defsym` at build). The Client's side is `--combat-seed N` (prints the same
  `S hhhh llll` line on stderr, i.e. its `client.log`, and sets the seed). A fight then starts from one seed on both
  sides whatever was drawn before it. The name must be 8.3 (`SEEDPROBE` was cut to SEEDPROB and not found), and
  kept resident at **0x1A paragraphs** (`.org 0x95` pins `install`): at 0x17 START hung on a black screen before the
  title (s129 three boots; s131 four boots at 0x17 and one at 0x1D, every one at 0x1A booted), so s130's "0x17 boots"
  did not hold; why the size matters is not known `[?]`. Since s131 it also writes `R pppp hhhh llll` before every
  RANDOM (opcode 0x08; the instruction's address and RandSeed, nothing changed), so an encounter's rolls before
  COMBAT can be lined up with the Client's (`GOLDBOX_RNG_LOG=1`, its `R n value` lines) and the Client's `--seed`
  chosen: see `cotab-program-tables.md`, the forest patrol's fight. Checked: without `--seed0` the S
  line read the boot's clock as Randomize stored it.

## VM state from a save state: `tools/scripts/dosbox_state.py`

```
python3 -I tools/scripts/dosbox_state.py dump  STATE.sav [--json] [--areas OUTDIR]
python3 -I tools/scripts/dosbox_state.py check STATE.sav SAVGAMx.DAT
python3 -I tools/scripts/dosbox_state.py diff  A.sav B.sav
python3 -I tools/scripts/dosbox_state.py fight STATE.sav OUTDIR
```

- Finds the game's data segment from the DOS memory chain: the block owned by `START`; DS = PSP + 0x10 + 0xC7C.
- Reads, through far pointers the game keeps in DS (as the VM reader GAME.OVR 0x82DF does): VM $4900 area (DS:49D2),
  $6B00 area (DS:49D6), $9700 area (DS:49DA), the script at $9900 (DS:49DE), and the current GEO map (DS:6A5C, four
  256-byte planes, the same layout as the GEO block without its 2-byte header).
- DS variables: PC 49ED, vectors 49E3–49EB, opcode 6F7F / previous 6F7E, compare flags 6F78–6F7D, GOSUB stack
  head 6F70, stop flag 442E, script-changed 442F, DS:49F8 (loading a save), DS:49FF (party defeated), disk 5376,
  RandSeed 4428 (dword), current ECL block 84DC, 3D-view flag 49FA, party x/y/facing/wall/event 6AAD–6AB1, the
  party list from the heap (DS:5D96, next pointer +0x104: name, HP, status, money, item count, record) and
  DS:84CE/84D0/84D2/84D3/4430/4436/5D92. Meanings: `ecl-format.md`.
- `fight` writes raw fight data for a state taken in combat: `ds.bin` (the whole DS segment), `arena.bin`
  (0x4E9 bytes at the far pointer DS:6716), the 19-byte records of the list DS:6DBB (next pointer at +4 per Lee
  `[?]`), and in `fight.json` every creature of the combat list with its record, 22-byte combat record (+0x108),
  item records (+0xC8, next +0x2A) and effect records (+0x7F, next +5), plus far pointers, the pool and a few fight
  DS bytes. Nothing is decoded beyond Lee-labelled locations (DS:5F2B/65BD).
- `--areas OUTDIR` writes the areas as binary files in the save-file layout plus `vars.json`.
- `check` compares the four areas with a game save: a state taken right after loading save A matches `SAVGAMA.DAT`
  cell for cell except $6DD2/$6DD3, which the script init clears. This is the self-test of the address mapping.

Workflow: press F12+S before and after the input under test, copy each state away, then `diff` the two.

## Per-opcode trace

The run loop (GAME.OVR 0x3EB7) executes one instruction per pass. Its body starts at 0x3ED3 with a 6-byte copy of
the current opcode into the previous-opcode cell. The trace hook replaces those 6 bytes with `INT 66h` and 4 NOPs:

- `python3 -I tools/scripts/por_dosbox_game.py IMAGE OUTDIR --trace` patches the test copy (checks the 6 bytes
  first; v1.3 only).
- `tools/dosbox/ecltrace.s` is a small resident program (our own code) that hooks INT 66h. The handler does the
  removed copy, then writes one line to port E9 per instruction about to run: `E pppp oo ff` (PC, opcode byte at
  PC, the six compare flags as bits 0–5 = DS:6F78–6F7D, i.e. =, ≠, <, >, ≤, ≥). Build with GNU binutils:
  `as -o ecltrace.o ecltrace.s && ld -Ttext=0x100 --oformat=binary -e _start -o ECLTRACE.COM ecltrace.o`; copy
  `ECLTRACE.COM` into the test copy and start the emulator with the command `ECLTRACE` then `START` (a two-line
  COMMAND argument to `dosbox_xvfb.sh start`), with `bochs debug port e9 = true` and `[log] logfile=…`.
- Checked: loading save A logs vector 4 of ECL2 block 20 ($9A5E … EXIT at $9AA4, 13 instructions); one step west
  logs vector 0 to its EXIT, then vector 1; Encamp logs vector 2; an interrupted rest logs vector 3.
- The trace slows the game only slightly at `cycles=max`. Without `ECLTRACE` loaded the patched game crashes at the
  first script run (INT 66h points nowhere), so never use a traced copy for anything else.
- The flags printed are the state *before* the instruction. To also see operand values, take save states around
  the instruction of interest, or extend the handler (e.g. dump DS:7086/7046 operand bytes after the loader).

## Curse of the Azure Bonds (v1.3)

The same per-opcode trace for Curse (`cotab-ecl.md`):

- **Hook.** The run loop `tpov_003c:3607` (GAME.OVR 0x3F10) starts its body at **0x3F30** with the 6-byte copy of the
  opcode DS:7619 into the previous-opcode cell DS:7618 (`A0 19 76 A2 18 76`). `python3 -I
  tools/scripts/cotab_dosbox_game.py IMAGE OUTDIR --trace` replaces it with `INT 66h` + 4 NOPs (checks the bytes
  first).
- **Handler.** `tools/dosbox/ecltrace_cotab.s` (ECLTRACE.COM, built like PoR's) redoes the copy and writes `E pppp oo
  ff ss dd`: PC (DS:4FCD), the opcode at buffer DS:4FBE + PC − 0x8000, the six flags DS:7612–7617 as bits 0–5, the
  running script id DS:8B78 and the disk byte DS:5C08. The flag order is PoR's (= ≠ < > ≤ ≥): every COMPARE and
  CMPAND in the traces agrees with the VM.
- **Run.** Start with the two-line command `ECLTRACE` / `START`, `bochs debug port e9 = true` and a `[log] logfile`.
  Keys from the title: Return × 3, P, a letter and Return at the translation wheel, L, the slot, B. Send the keys
  after P one call at a time with pauses (sent in one burst, the wheel took only the first letter). s118, plain
  (untraced) copy at 3000 cycles on `MACHINE=ega`: keys sent before the wheel's prompt is drawn are dropped, the
  prompt ignored `a` and took `l`, and Return on an empty field does nothing; one run with P sent 26 s after start
  went into the demo instead (wait for the title menu, check with a shot before P).
  s151, traced copy at `CYCLES=10000`: Return × 6, 3–4 s apart (logo, title, credits, the PLAY / DEMO line, PLAY,
  an empty answer at the patched wheel), then L, the slot letter, B. The Load offers slots A–J only (a K typed there
  is ignored).
- **Test saves.** `tools/scripts/cotab_test_save.py` writes a slot that starts in any script: the script bytes of
  block N, $4BF2 = N, the disk byte and $7F12, a position, cells, script bytes and vectors. A vector pointed at a
  script's own NEWECL (or at `SAVE → $7F12; NEWECL`) enters map-less scripts and changes disks by the real code.
  These saves carry save A's wall-set words, so the Load reads no map: walls and events read 0 until a LOADFILES.
- **Compare.** `goldbox-tools ecl-compare GAMEDIR [FIXTURES] --vm ecl-cotab-1.3 [--capture NAME] [--trace-out DIR]`
  (`src/GoldBox.Data/Cotab/Dosbox/`; scenarios in `CotabGoldenTraces.cs`) replays each trace from its save: Load
  (`RunLoadedGame`), the menu answers, steps (vector 0, $4BF0 / $4BF1, the square seen on screen, vector 1; no step
  after a NEWECL in vector 0), the camp's vector 2, the camp key through `EclVm.RunCampCommand` (`CotabCampAction`,
  an interrupted rest), and for scenarios marked `Encounters` the encounter opcodes in `EncounterHost` with the menu
  answers as indices (s151: `encmenu`, `encmenu_overland`, `camp_newecl`, whose CALL $2E10 reads the event byte
  again). Rolls are searched as for PoR. The disk byte is compared before
  each instruction. Fixtures and keys: `tests/fixtures-private/cotab/dosbox-v1.3/README.md`; results in
  `cotab-ecl.md` section 8.

## Secret of the Silver Blades (v1.3)

The same trace for SotSB (s154; `survey-sotsb.md` sections 3, 6, 10):

- **Hook.** The run loop `tpov_0050:3bf2` (GAME.OVR 0x47FD) starts its body at **0x4822** with the copy of the
  opcode DS:8F63 into DS:8F62 (`A0 63 8F A2 62 8F`). `tools/scripts/sotsb_dosbox_game.py IMAGE OUTDIR --trace`
  replaces it with `INT 66h` + 4 NOPs; the same script unpacks SECRET1/2.EXE, writes BLADES.CFG (else the program
  asks the set-up questions), copies the shipped party into `SAVE\` and patches the journal-word question
  (`tpov_0069:0112`: the match `je` becomes `jmp`, the final `jne` two NOPs).
- **Handler.** `tools/dosbox/ecltrace_sotsb.s` writes Curse's `E pppp oo ff ss dd` from SotSB's cells (PC DS:67E1,
  buffer DS:67D2, flags DS:8F5C–8F61, script DS:A4C2, disk DS:7420). New: before the boot's first instruction it
  dumps the VM state once (DS bytes, the three word areas through DS:67C6 / 67CA / 67CE, the party list from DS:7D3C
  with effects and items), and it writes `P:` + DS:89D7–89DB whenever the position, wall ahead or event byte
  changed. Dump and `P:` lines hold no spaces, so no `E ` occurs in them.
- **Replay.** `SotsbTraceReplayTests` starts the VM from the dump (no save loader needed), runs the area entry, the
  menu answers, steps (the square from the `P:` lines, which also give the wall and event bytes the program's map
  reads set when the square agrees with the VM's), turns and the camp; rolls searched. Keys, saves and results:
  `tests/fixtures-private/sotsb/dosbox-v1.3/README.md`. Test saves: `tools/scripts/sotsb_test_save.py` ($4BF2, the
  disk, the map, the position, cells; SotSB saves no script bytes, so a save cannot point a vector at test code).

## Pools of Darkness (v1.10)

The same kit for PoD (s175; `survey-pod.md` sections 3, 5, 7). Game folder: the unpacked v1.10 files
(`GOLDBOX_POD_DIR`); GAME.OVR offsets, overlay units as in the `pod110` Ghidra project (unit = OVR offset minus the
unit's file offset, e.g. `tpov_0040` starts at OVR 0x246); DS = image paragraph 0x9E7.

**Cells** (all DS offsets; read from the run loop, the dispatcher, LOADCHAR, the IF handler and the area loop):

| Cell | DS | Where it was read |
|---|---|---|
| ECL run loop | entry `tpov_0040:290d` (OVR 0x2B53), arg = start PC | `PC = arg; DS:7DE6 = 0; while !7DE6 && !8814 && !C594 { B024 = B025; B025 = buf[PC]; dispatch }` |
| Hook site | `tpov_0040:2938` (OVR **0x2B7E**): `A0 25 B0 A2 24 B0` (mov al,[B025]; mov [B024],al) | first instruction pair of the loop body |
| PC | 880A (word) | loop |
| Script buffer | far ptr 87FC; byte at VM address A = `buf + A - 0x8000` | loop, loader OVR 0x65EB |
| Opcode / previous opcode | B025 / B024 | loop; dispatcher OVR 0x28CB compares B025 |
| Compare flags | B01E–B023 (= ≠ < > ≤ ≥), one byte each | IF handler OVR 0xE2B: `B01D + (op − 0x15)` |
| Running script id | C580 | area loop `tpov_0040:2a30` |
| Vectors | 8800–8809 (5 words; roles as PoR's `[?]`: the area loop runs 8808 once on entry, 8802 after a step, 8800 per turn of its loop; 8804/8806 not seen) | filled by the script init OVR 0x67AC (survey 3.1); used in the area loop `tpov_0040:2a30` |
| Run stop flags | 7DE6 (presumably set by EXIT `[?]` handler not read), 8814, C594 | loop |
| Game mode | 880C (3 or 4), 880D | survey 3.3; area loop sets 880C = 4, 3 when global byte 0x21 = 0 |
| 880E | non-zero: the area loop starts script 4; presumably the demo flag `[?]` | area loop |
| Position | A9F3 x, A9F4 y, A9F5 facing, A9F6/A9F7 view bytes | survey 3.3 |
| Wall set | A9F8 (word), A9FA (word, `[?]`) | survey 5 |
| Global area | far ptr 87F8, 1,024 bytes, cell = VM address − 1 | survey 3.3 |
| Party list head | far ptr 9CF2; next = record + 0x1E3 | LOADCHAR OVR 0x49F |
| Current member | far ptr 9CEE (= the VM's record window $0401–$05FE) | LOADCHAR |
| Effects list | record + 0x143 (far ptr); node 9 bytes, next at +5 | effect walk OVR 0x6F47; dump = `.EFX` bytes 0–4 |
| Items list | record + 0x1A7 (far ptr); item 63 bytes, next at +0x2A | dump = `.THG` bytes but the pointer |

- **Script id on load.** The area loop (`tpov_0040:2a30`) starts the script whose id is in **global byte 0x15 (VM
  $0016)**; 0 gives script 16 (city of Phlan), or 4 when DS:880E is non-zero (the demo `[?]`). So survey section 5's open "how the script id comes
  back" is closed: $0016 is the running script's id (written back after each run), not only NEWECL's "previous id".
- **Hook.** `tools/scripts/pod_dosbox_game.py GAMEDIR OUTDIR --trace` replaces the 6 bytes at OVR 0x2B7E with
  `CD 65 90 90 90 90` (**INT 65h**, not SotSB's 66h: the root sound unit (image 0x6D78) and the SND.COM drivers use
  INT 66h; nothing in GAME.EXE, GAME.OVR or the drivers uses INT 65h) and builds `ECLTRACE.COM` from
  `tools/dosbox/ecltrace_pod.s` into the copy. The same script writes POOL4.CFG and patches the journal-word question.
- **POOL4.CFG** (written by STARTUP.EXE; START.BAT runs STARTUP, SND, CONTROL; CONTROL runs `vace INTRO 1`, GAME.EXE
  and `vace FINAL 1`). Captured from STARTUP with the answers 6, 1, 3, default, default: 81 bytes of CRLF lines `6`
  (sound: 1 Sound Blaster, 2 AdLib, 3 Tandy EX/TX/SX/HX, 4 Tandy SL/TL, 5 PC, 6 silent), `E` (graphics; T/V for
  Tandy/VGA `[?]` not checked), `N` (input: neither; joystick/mouse letters `[?]`), `C:\SAVE\`, `C:\SECRET\SAVE\` (the
  Silver Blades save path for the character transfer), `F`, fourteen `0` (joystick calibration `[?]`). STARTUP
  does not create the SAVE folder; the script does and copies slot A into it. GAME.EXE runs directly (no intro).
- **Journal word.** Unit `tpov_0049` (entry OVR 0x3603, prompt strings at OVR 0x35B5): after the typed word is
  compared with the answer (StrCmp of DS:7EEE and DS:7DEE), `je` at OVR 0x37F6 (`tpov_0049:02e7`) becomes `jmp` and the final
  `jne` at OVR 0x380F (`tpov_0049:0300`) two NOPs, so any word is accepted on the first try. The question is still shown. The command-line
  switches from Simeon Pilgrim's posts were not tried.
- **Handler output.** `E pppp oo ff ss mm` (PC, opcode at PC, flags as bits 0–5 in = ≠ < > ≤ ≥ order, C580, and
  880C in the SotSB disk byte's place: PoD has one disk). Before the session's first instruction one dump:
  `B:` 26 bytes (880D 880C A9F3–A9F7 A9F8 A9F9 A9FA A9FB C580 8800–8809 7DE6 8814 C594 880E), `Gaaaa:` the global
  area in 16 lines of 64 bytes (aaaa = VM address of the line's first byte, 0001, 0041, …), per member `Cnn:oooo:`
  the 510-byte record in 64-byte lines, `Unn` for the current member, `Fnn:` effects, `Inn:` items, then `Z`.
  `P:` + A9F3–A9F7 before an `E` line whenever they changed. List walks stop after 16 members / 64 nodes (guards
  only). No `Q:` line (SotSB's stitched-area cells do not exist here).
- **Dump checked** against the files (s175, every trace): `G` = the PTY's first 1,024 bytes, except **$00C6**, which
  the load path sets to the map id before the first instruction when the save has $0016 ≠ 0 (16 or 17 in the test
  saves; it is 0 in the shipped slot A) `[?]` which routine. Each `C` record = `CHRDATAn.SAV` except the far pointers
  (0x143 effects, 0x1A7/0x1AB/0x1AF/0x1B3, 0x1CF or 0x1D7, 0x1E3 next) and byte 0x1FA (members 4 and 5) `[?]`;
  `F` = `.EFX` (count and bytes 0–4), `I` = `.THG` (count and bytes but 0x2A–0x2D). Every `E` line's opcode equals
  the byte at PC in ECL1.DAX block `ss` (1,163 instructions, both NEWECL traces included): C580 is the running
  script id. The OVR offsets above were mapped to units with `retrore address-map --export pod110.export
  GAME.OVR@OFFSET`.
- **Overland.** In script 17 the `P:` x and y do not change while the party moves: the overland position is global
  bytes 0x24/0x25 (**$0025/$0026**). The step `tpov_0068:0664` in game mode 3 (unless global byte 0x02 = 0xFF) calls
  `tpov_0068:0153`: $0017/$0018 := $0025/$0026, then x += DS:3EAC[facing], y += DS:3EB5[facing] (the 8-way tables
  `0 1 1 1 0 -1 -1 -1 0` / `-1 -1 0 1 1 1 0 -1 0`), x clamped to 0-37 and y to 0-14, then drawing (`tpov_00ff:0000`).
  The arrow sets the facing (DS:A9F5, which the `P:` lines do show; scripts read it as $0023).
- **Recording.** `tools/scripts/pod_trace_record.sh NAME :N [SAVEDIR] -- KEYS` (boot keys in its header; one
  traced copy per run; `MACHINE=ega CYCLES=10000`); test saves from `tools/scripts/pod_test_save.py` (writes global
  bytes, position, mode and wall set into a copy of SAVGAMA.PTY; slot A's CHRDATA files are kept). A run without
  random rolls repeats byte for byte (the temple trace re-recorded identically). Traces, keys and saves:
  `tests/fixtures-private/pod/dosbox-v1.10/README.md`. `tools/scripts/ecl.py dis GAMEDIR 1 BLOCK --vm pod`
  disassembles the scripts (PoD table, CLRTEXT_EXIT 0x23 as a terminator; `check --vm pod` decodes all 56 blocks with 0 errors and 0 unhandled opcodes: 33,721 instructions, 5,510 strings, the survey's figures).

## Champions of Krynn (v1.2)

The same trace for CoK (s218; `cok-ecl.md` section 1.5):

- **Hook.** The run loop `tpov_003e:3add` stores the opcode DS:72E7 into DS:72E6 at **GAME.OVR 0x446E** (6 bytes,
  after its two stop tests DS:43B8 / DS:4B57). `tools/scripts/cok_dosbox_game.py GAMEDIR OUTDIR --trace` replaces it
  with `INT 66h` + 4 NOPs; the same script builds the test copy from the installed v1.2 files, puts the shipped party
  into `SAVE\` as slot A and applies two copy-protection patches.
- **Handler.** `tools/dosbox/ecltrace_cok.s`: SotSB's format and dump with CoK's cells (PC DS:4B43, buffer DS:4B34,
  flags DS:72E0–72E5, script DS:8846, disk DS:5782; areas through DS:4B28 / 4B2C / 4B30; party list DS:609A, current
  DS:6096; `P:` = DS:6D85–6D89; s221: `O:` = the ten words $4BC3–$4BCC at DS:4B28 +0x186, the overland square and the
  clock, when they change). CoK's DS cells sit at SotSB's minus about 0x1C9E.
- **Replay.** `CokTraceReplayTests` (`Support/CokTraceReplay.cs`) starts the VM from the dump, copies the running
  block in (CoK's save holds no script bytes), runs `RunLoadedGame` and, after a NEWECL, the profile's switch
  (`EclScriptSwitchShape.Unread`); menu answers queued; steps take the square from the `P:` lines; rolls searched.
  s218: `start_intro` 80 / 80, `outpost_shop_temple` 133 / 133, `walk_fight_addep` 197 / 304; s221: all four match
  (`walk_fight_addep` 304, `overland_walk` 782 with its `O:` cells checked after each instruction).
- **Recording.** `tools/scripts/cok_trace_record.sh NAME :N [SAVEDIR] -- KEYS` (env `WORK`, `GOLDBOX_COK_DIR`; boot keys
  in its header); `cok_trace_boot.sh` / `cok_trace_keys.sh` drive a run by hand. Menus take upper-case letters
  (shift+x). Traces, keys and the open walk/fight route: `tests/fixtures-private/cok/dosbox-v1.2/README.md`.

## Death Knights of Krynn (v1.10)

The same trace for DKoK (s231):

- **Test copy.** `tools/scripts/dkk_dosbox_game.py GAMEDIR OUTDIR [--trace] [--cok DIR]`: shipped party in `SAVE\` as slot A, `DKK.CFG`
  as START writes it (80 bytes: EGA, silent, no pad or mouse, C:\SAVE\, C:\KRYNN\SAVE\; with it START asks nothing),
  the journal word patched at GAME.OVR 0x4152 / 0x416D (`tpov_0035:0249`, `:0264`), `--cok` puts Champions' files into `KRYNN\SAVE`.
- **Hook.** GAME.OVR **0x351D** (`tpov_002f:2d00`, run loop `:2cd5`), the copy of DS:C60D into DS:C60C, becomes `INT 65h` + 4 NOPs
  (not 66h: the music driver is PoD's, which uses it).
- **Handler.** `tools/dosbox/ecltrace_dkk.s`: CoK's format with these cells: PC DS:8C48, buffer DS:8C39, flags DS:C606-C60B, script
  DS:DB6C, disk DS:98A2; areas DS:8C2D / 8C31 / 8C35 with **one byte per cell** (64 cells a line); party list DS:A2C6, current
  DS:A2C2, next rec+0xB9, effects rec+0x3A, items rec+0x7D; `C` lines run to 436 bytes, the caster part (rec+0xC2) from 0xD8;
  `P:` = DS:C073-C077; `O:` = the 16 cells $4BC3-$4BD2 (overland x, y, map, `[?]`, minutes, tens of minutes, hour, day).
- **Saves.** `tools/scripts/dkk_test_save.py` sets cells, position and mode in a copy of a save. The shipped slot A is a new game
  ($4BF2 = 0: script 16). A save's first step skips script 36's step vector ($4C00 is set by its init).
- **Driving.** `dkk_trace_boot.sh`, `dkk_trace_keys.sh`, `dkk_trace_fight.sh`; keys, traces, saves and the import fixtures:
  `tests/fixtures-private/dkk/dosbox-v1.10/README.md`.

## The Dark Queen of Krynn (v1.1)

The same trace for DQK (s234):

- **Test copy.** `tools/scripts/dqk_dosbox_game.py` builds it: `DISK1`-`DISK3`, `DQK.CFG` (VGA, silent, saves in `SAVE\`), the
  journal word patched at DQK.EXE 0x390FC / 0x3911A, the shipped save as `SAVE\SAVGAMA.QSV`. The file must be there when
  DOSBox-X starts (it caches the folder), and the load menu lists only `.QSV`.
- **Hook.** DQK.EXE 0x32C85 in the run loop becomes `INT 65h`; `tools/dosbox/ecltrace_dqk.s` writes the lines (its header
  lists the cells), in DKoK's format with word-wide script cells.
- **Driving it (s236).** `dqk_trace_boot.sh` (boot, load a slot, Begin), `dqk_trace_keys.sh`, `dqk_trace_wait.sh`, `dqk_trace_walk.sh` and
  `dqk_trace_fight.sh` (a fight on Quick); `dqk_test_save.py` writes a save with cells, place, members and items changed, to start anywhere.
- **Replay.** `DqkTraceReplayTests` (`PodTraceReplay`); keys and recipe: `tests/fixtures-private/dqk/dosbox-v1.1/README.md`.

## Stack residue probe

Three routines read a local byte before writing it: TREASURE's item type ([bp−0x65], a second roll of 48/49),
SPELL's "found" byte ([bp−8]) and Restoration's class index ([bp−0xC]). With no debugger, a second resident hook
reads them:

- `python3 -I tools/scripts/por_dosbox_game.py IMAGE OUTDIR --residue [--residue-watch]` replaces, in each routine,
  a 4-byte `mov byte [bp−k], imm` that runs after the frame is set up and before the read (GAME.OVR 0x2705, 0x3982,
  0x29CC6) by `INT 66h`, a site id and a NOP. `--residue-watch` also hooks the ECL run loop (0x3ED3, as `--trace`).
  Not together with `--trace` (both use INT 66h). A test copy unpacked earlier can be patched the same way by hand
  (the four sites' old bytes are in `por_dosbox_game.py`).
- `tools/dosbox/residue.s` (RESIDUE.COM, built like ECLTRACE.COM, started before START) redoes the store and writes
  `T pppp bbbb rr` / `S …` / `R …` lines to port E9: ECL PC, BP, residue byte.
- Site 5 is the temple's heal list (GAME.OVR 0x4F55, `mov byte [bp−0xD], 0`): `H pppp bbbb wwww tttt hh bb` with the
  position word [bp−0xC], the list top DS:6B29 and the venue box's head / body DS:49FD / 49FE (results:
  shop-format.md "The heal list's screen", view3d.md "The shop and temple box").
- With the watch it also writes `W pppp oo vv` whenever the TREASURE cell SS:3E7D changed since the last instruction
  (PC and opcode about to run, new value), which names the instruction that wrote it. The hooks inside the routines
  run below the probed cell; the watch's frame sits at the run loop's depth and covers the SPELL cell SS:3EDA, so S
  lines are void with it.
- Measured: every opcode handler runs with BP = SS:3EE2 (so the cells are fixed); Restoration's BP was 3CEE in a fight
  (scroll used from the Items screen) and 3BD0 outside.
- Test saves for the paths: save A's script area with vector 0 at the event code under test ("Test saves").
  Loading a state with the probe loaded crashes this build: redo runs from the boot.
- Results: `item-format.md` "Random treasure", `ecl-format.md` "SPELL", `spells-effects.md` "Restoration with no
  class to raise".

## Handler residue probe

`tools/dosbox/handlerprobe.s` (HPROBE.COM, built as RESIDUE.COM, copied into the test copy and started before START:
`dosbox_xvfb.sh start :N COPY $'HPROBE\nSTART'` with `bochs debug port e9 = true` and a `[log] logfile` in
`CONF_EXTRA`) logs the uninitialised locals of effect handlers 84 (`G bbbb wwww`: BP, the range word [bp−2]), 90 and 97
(`N` / `V bbbb rr cc`: BP, [bp−1], Constitution). Patch the copy's GAME.OVR by hand (4 bytes each, INT 66h + site id +
NOP): 0x10AEB `89 16 28 68` → `CD 66 07 90`, 0x11144 and 0x112FC `26 8A 45 14` → `CD 66 08 90` / `CD 66 09 90`; the
handler redoes the replaced store or load. Results: `spells-effects.md` "Handlers 40, 84, 88, 90, 97 under emulation".

## Cone residue probe (Curse)

`tools/dosbox/coneprobe_cotab.s` (CPROBE.COM, built as the others: `as`, then `ld -Ttext=0x100 --oformat=binary`)
logs the two locals Curse's cone `tpov_00c2:17cf` reads before writing them: `C bbbb ss wwww` = the cone's BP, the
side byte [bp−0x76], the range word [bp−0x78]. Patch the test copy's GAME.OVR at 0x2F78A: `C6 46 E0 00` → `CD 66 90
90` (the handler redoes the store). Start with `dosbox_xvfb.sh start :N COPY $'CPROBE\nSTART'`, `bochs debug port e9
= true` and a `[log] logfile` in `CONF_EXTRA`. Breath fights: `cotab_test_save.py COPY COPY/SAVE E --script 82 --pos
0,0,0 --code 0x9D80=09000001e64b0b00350001003524 --vector 4=0x9D80 --cell 0x7EC6=100` (one Black Dragon, monster 53
of MON1; `…0b003c0001003c24` for the Dracolich, 60); Load, Begin, then Done > Guard (`d`, `g`) for every member: the
dragon closes and breathes within three or four rounds. Results: `cotab-spells.md` section 15 step 5.

## Aim residue probe (PoR and Curse)

`tools/dosbox/aimprobe.s` (APROBE.COM, built as the others) logs the step byte Aim reads before writing it
(`cotab-fight.md` "Aim", `combat-menu.md` "Aim"): `A bbbb rr` = Aim's BP and [bp−0xDD] at Aim's entry. Patch the
test copy's GAME.OVR at Aim's first instruction after its frame (the same bytes in both games): Curse 0x16E94, PoR
0x15D5A, `B0 19` → `CD 66` (the handler redoes the load). Start with `dosbox_xvfb.sh start :N COPY $'APROBE\nSTART'`,
`bochs debug port e9 = true` and a `[log] logfile` in `CONF_EXTRA`, `MACHINE=ega CYCLES=10000`. Curse: the cone
probe's dragon fight (save E), every `SAVE/CHRDATAn.SAV` bytes 0x1E–0x21 = 15, 15, 10, 21 so every member has Cast;
20 s, Return, 3 s, Return, 3 s, P, 4 s, A, Return, 4 s, L, E, 5 s, B, 8 s: the first member's menu; A = the menu's
Aim, C, C = Sleep's aim (Home / Down on the list for another spell), E then Y or N at the abort question, D, G =
Done, Guard. PoR: `fight_save.py BASE OUT 1C0B0004000400042400 --hp 200 --spells 5:21 --spells 4:1`; 15 s, Return,
3 s, Return, 3 s, Return, 4 s, L, 2 s, A, 6 s, Up, 8 s: the fight. Results: the two specs. s127 additions: a begun
cast (Curse: bytes 0x1E–0x21 = 34, 47, 21, 15 and Fireball, the list's lit row; PoR: `--spells N:3,21` and Cure
Light Wounds, Home on the list) and an item's aim (Curse: `SAVE/CHRDATAn.SWG` = ITEM4.DAX block 32 record 7, the
Wand of Magic Missiles, with +0x2A..+0x2D zeroed and +0x34 = 1, then U, U; PoR: `--item N:MON2ITM.DAX:94:0`, then
U, End until the wand, U). PoR's lists move with Home / End, not the arrow keys.

## Stack cell watch (Curse)

`tools/dosbox/stackwatch_cotab.s` (SWATCH.COM) finds who wrote a stack cell a routine reads before writing it: it
single-steps the program (INT 1) from a start entry to the cone and keeps the last eight writes to the cone's two
cells, each with the writer's address, the value, SP, BP and five frames of the call chain; the cone call prints them
to port E9, and `tools/scripts/cotab_stackwatch.py PROBE.txt` names the code by its bytes (the overlay units' load
segments are not needed). Patches of the test copy's GAME.OVR: the cone's store 0x2F78A `C6 46 E0 00` → `CD 66 90 90`;
the start entries `55 89 E5` → `55 CD 64` at 0x33CD9 and 0x33EB9 (the breath routines); `55 89 E5` → `55 CD 65` at
0x15599, 0x15384, 0x40C6E, 0x40C96, 0x38FC9, 0x35436, 0x39C09, 0x39C85, 0x40358, 0x144AB (routines the pick runs: each
switches the trap flag back on, which the overlay manager's INT 3Fh drops at every overlay load; no gap was counted in
the runs). Run with `CYCLES=100000` (a watched instruction costs about 60) and the E9 log as for the probe; the first
breath only sets the watch up (SS, the cells), the later ones are traced. Limits found: a watch left on through a
party member's menu ends the program (exit to DOS, no message, cause not found), so it ends at the cone or when the
start routine returns; the trap's and the hooks' own frames land below SP, so a cell they cover is carried in a shadow
(put back at the cone) and the hook on `tpov_00e3:0414` overwrites the range word outside the watch (read the range
word from the plain probe). The probe `coneprobe_cotab.s` now also dumps the 160 bytes under the cone's frame (`S`
line): dead frames there name the last routines by their return addresses. Start path in DOSBox-X (the title menu
must be answered, or D starts the demo): space ×3, `p`, any letter and Return (the code wheel), `l`, the slot, `b`.
Result: `cotab-spells.md` section 15 step 5.

## Item handler frame probe (Curse)

`tools/dosbox/itemprobe_cotab.s` (IPROBE.COM, built as the others) logs the frame pointer of Curse's item handler
`tpov_00af:1b04` each time an item with a handler byte is readied or unreadied: `I bbbb ff` = the handler's BP and its
flag argument (01 Ready, 00 unready). The low byte of that BP is what the thief-skill recalculation reads as its bonus
after a kind-2 item (`cotab-items.md`, `original-bugs.md` "Thief skills from a readied item"). Patch the test copy's
GAME.OVR at 0x28B6A: `8B 16 22 65` → `CD 66 90 90` (the handler redoes the load). Start with `CONF_EXTRA=$'[dosbox]\nbochs
debug port e9 = true\n[log]\nlogfile = LOG' dosbox_xvfb.sh start :N COPY $'IPROBE\nSTART'`. A member's items for the
test: `SAVE/CHRDATA1.SWG` = MON3ITM.DAX block 24 record 0 (the Ioun Stone, +0x3E = 0x88) with the next pointer
+0x2A..+0x2D and the readied byte +0x34 zeroed. Keys: View `v`, Items `i`, Ready `r` on the lit first row. Measured
s125 (`MACHINE=ega CYCLES=20000`; save A for the start menu, the area menu and the camp, the `cotab-after-combat.md` section 8
save E for the fight and the loot): start menu 3A2E, area menu 3A0E, camp 3A3A, fight View 39F8, fight Use 3B34, loot
View 37D2; s127: the shop's View 39AA, the temple's View 39B8, the hall's View 38E6. The resident probe does not move the program's stack (the values are offsets in its own stack segment).

## Comparing a headless VM against a capture

`goldbox-tools ecl-compare GAMEDIR [FIXTURES] [--capture NAME] [--trace-out DIR]` (code:
`src/GoldBox.Data/Por/Dosbox/`; the replay of each capture is in `PorGoldenCaptures.cs`). The same comparison runs
as skip-if-absent tests (`tests/GoldBox.Core.Tests/EclCaptureCompareTests.cs`).

1. **Start state.** A state capture starts from its `before` dump: the four areas, the script, the vectors (read
   from the script and checked against DS), the flags, PC and opcodes, the disk byte, the party position and
   **RandSeed**, taken from the capture (it differs on every boot). A save-load capture starts like the main menu's
   Load: memory from the save, the script init with DS:49F8 set, then vector 4. The party comes from the character
   files the save names.
2. **Inputs.** The replay does what the program does for the key, using the vector roles in `ecl-format.md`:
   - a forward step sets $6DD5 (`geo-format.md` "Edges"), runs vector 0, writes $49F0/$49F1, moves the party and
     runs vector 1. The new position comes from the `after` capture, because the step itself is program code;
   - camp runs vector 2; an interrupted rest runs vector 3.
   - the step is cancelled when the script left $6DC9 ≥ 255 ($6DC9 back to 0, position kept); a LOADFILES of a map
     re-reads GEO<disk> block $49C5 into the walls and event bytes the encounter host uses (for the hedge-maze
     captures; `StepAction.To` gives the stepped-on square when vector 1 moves the party again).
   - Menus with no recorded answer end the run where the game waits (`AwaitingInput`). PC is then after the menu's
     operands, as in the game.
3. **Program draws.** Random draws made by program code the VM does not model (door pick and bash, the rest loop)
   are a count, searched in a small range. The tool reports the count that reproduces the `after` state *and*
   RandSeed. Every RANDOM and SURPRISE roll comes from the generator, so RandSeed after the run is a strict check.
4. **State compare.** The four areas cell by cell, PC, opcode, previous opcode (a skipped instruction's opcode stays the
   previous opcode, seen after a skipped GOTO), flags, GOSUB stack (empty or not: its links are far pointers), disk,
   script, position (x, y, facing, the wall ahead and event byte $C04E/$C04F) and RandSeed.
   - Cells the program changes outside the VM are listed as host-owned, with the reason, not counted: the clock
     $49C6–$49CC and the wall-set slot $4AFF. The replay runs the encounter opcodes in the game-side
     `EncounterHost` (map walls from the capture's `geo_planes.bin`, or the `GEO` block after a save load), so the
     encounter distance $6DC0/$6DC1 is compared like any other cell.
   - For each differing cell the report names the VM instruction that last wrote it.
5. **Trace compare.** The VM's instruction stream (PC, opcode, flags before each step) is aligned with the E9
   lines.
   - The traces come from a boot whose seed was not captured, so each roll is searched: the replay is repeated
     with each value until one stays on the trace up to the next roll.
   - On a mismatch the report gives the first differing instruction with the lines around it, from both sides.

Result: every capture matches (`ecl-format.md` "Verification" 9).

## Golden captures

`tests/fixtures-private/por/dosbox-v1.3/` (private: holds game data; excluded from the public export). Its
`README.md` lists each capture, the exact inputs and what it shows: load save A, one step, one turn, encamp,
interrupted rest, door pick/bash, a won fight, load of an in-game save, edge wrap, two traces (load + step,
encamp + rest), the patched test-code save, the one-way wall steps on another map and `door_relock`, and the fight
captures below.

## Fight captures

To test a rule in a fight the game does not offer where you need it, build the fight into a test save ("Test
saves", encounter) and take states during it:

- **Taking states.** With `savefile`, `compresssaveparts=false`, `forceloadstate=true` in `CONF_EXTRA`, a helper
  sends F12+S, waits for the file, copies it and runs `dosbox_state.py fight`. F12+L on a copied state replays from
  it (within the limits above), so a wrong key is undone by reloading, and a run can be repeated with denser states.
  A state taken while the game waits at a party member's menu is exact; one taken during messages lies somewhere
  between two draws.
- **All-Quick runs.** Take a state every ~2 s; when two in a row have the same RandSeed and the current creature is
  a party member (list index from the DS:5D92 pointer), the game waits at a menu: press Q.
- **VM cells.** `fight.json` holds DS only; the cells a fight reads from the VM ($49E5, $6DC1, $6DC6, $6DCB, $6E33,
  $6E70–$6E72) go in `vm.json` from `dosbox_state.py dump --areas`.
- **Tests.** `tests/GoldBox.Core.Tests/Support/FightCapture.cs` loads a state into a fight wired as `FightKit.Create`
  on the captured arena and squares (no placement), with the remembered target +0x0A resolved from its far pointer;
  `RunMenu` plays the captured keys through `MenuController` (a `ScriptedChooser`), `ContinueToNextMenu` goes on as
  `Fight.Round` does until the next party menu, and `Fields`/`Diff` compare RandSeed, round, current creature,
  squares, HP, status, Quick, memorised spells, effects and combat records. `GOLDBOX_FIGHT_TRACE` logs every draw.

The fight captures (fixtures README: `fight_casts`, `fight_mirror`, `fight_undead`, `fight_manual_use`) and what
they settled:

| Check | Capture | Original | Core |
|---|---|---|---|
| Level-1 Magic Missile | `fight_casts` b02 → b04 (Darkstar at a 5th-level MU) | 0 damage, **no draw**, copy removed; the caster faces the target (+9) and +0x0A points at it | same damage and draws (`FightCastCaptureTests`); facing / +0x0A not set (skipped test) |
| Mirror Image cast | b05 → b07 | 1d4 = 4 images (1C 02 00 04), then the elf's handler 107 rolls 1d100 | matches (31 draws to the next menu); facing on a self cast 0 in DOSBox, unchanged in Core |
| Effect minutes | b08 → q01 | the image's minutes 2 → 1 at the end of round 0 (0xA087 → 0x241A1 → 0x23DCC); gone at the end of round 2 | matches (`FightKit.WireClock`) |
| Melee hit on a Mirror Image caster | `fight_mirror` c03 → c04, c02 → c05 | 1d20, damage, then the image handler's 1d(param + 1); never absorbed by a weapon hit | matches, including the whole c02 → c05 stretch with both Charm Person casts (`FightMirrorImageCaptureTests`) |
| Turn undead | `fight_undead` d04 → d06 | 1d12 = 11, 1d20 = 15: 4 skeletons and 3 zombies turned | matches (`TurnUndeadCaptureTests`) |
| Monsters casting | `fight_casts` q01 → q34 | Charm Person on Sean, Magic Missile (level 5) on Phineas, Charm Person on Darkstar | the whole fight replays to the party's fall (1060 draws; every state taken between turns matches, mid-turn states differ only in that window); it needed the effect clock and an AI cast with a casting time picked again in the round (the charmed Sean's Bless, q29 → q30). The 3 draws after the fight to the end screen q34 are the after-combat step's: the charmed Sean and Darkstar, okay, make the fight count as won while the party is destroyed, so the share runs and rolls 1d10 for three items of value 0 (`combat-format.md` "After combat"); the replay runs that step and q34 matches (`FightMonsterCastReplayTests`) |
| Item use from the menu | `fight_manual_use` p01 → p03 (save K with a readied wand given to Phineas, `saves/CHRDATN6.*`) | U, U, Next × 5, Target: 2d4 + 2 = 7 on a magic-user, one charge off | matches to the next menu (`FightManualUseCaptureTests`) |
| Manual aim | `fight_manual_use` p03 → p04 (flail), p05 → p06 (darts) | cursor from the aimer (range 0) over a bare square (no Target), an ally and an enemy (Target); the melee hit and the three darts | same squares, ranges and Target offers; matches to the next menu (`FightManualUseCaptureTests`) |

## Screen checks with test saves

For screens that only show at the end of a long play, start both sides on the same slot of the same folder
(`por_test_saves.py`, "Test saves") so both run the same step. With these saves vector 4 loads no wall sets, and
both sides show the saved ones (the Client re-reads them, Load 0x1FBEE).

- **Single shots.** Reduce the DOSBox-X shot (640×400 under the menu bar) and the Client's (3 × 320×200) to 320×200
  EGA colour indices and count differing pixels per text row; the Client's help lines differ and, with these saves,
  nothing else.
- **Still frames.** `fight_frames.py`'s `Window.grab`, waiting for two equal grabs 0.3 s apart, then the per-row
  count. Known Client-only pixels, never counted: the grey key hints (camp screen rows 12–13, 724 px; explore rows
  20–22, 1513 px in the 3D view, 1430 px on the overland; rows 96–102, 200 px, while an HMENU waits) and the "_" after
  a typed line (28 px on row 24). The camp picture animates while a camp menu waits (about 0.21 s a frame on both
  sides), so a still grab can catch either frame: judge picture rows on frame sequences, never on one grab.
- **Keys on DOS screens.** DOS lists move on Home / End (and PgUp / PgDn), not on the arrows; the yes / no and
  portrait menus take letters (Return does nothing there; the Client's Confirm on the lit word is its own).
- **Page and palette changes.** A window grab through python-xlib (`get_image` on the DOSBox-X window, about 175 a
  second) with a colour histogram per grab gives page and palette changes with their times; `xwd` + ffmpeg manages
  about 6 a second.
- **Positions and timing of a flight.** python-xlib `get_image` on the window in a loop (~500 grabs a second on
  Xvfb), each distinct frame kept with its time; per frame the bounding box of changed pixels in the map, panel and
  bottom row gives a flight's positions and timing, compared line by line with the Client's window sampled the same
  way (its window has no menu bar: DOSBox-X's y − 17).
- **Both directions.** Grab every distinct frame on both sides (`fight_frames.py grab`, below), look every Client
  frame up among DOSBox-X's (`compare`), and also every DOSBox-X frame held 0.2 s or more among the Client's: that
  catches a screen the Client never shows (load-time holds, a missing message). For frame order, collapse repeats in
  the sequence of DOSBox-X frames that also occur in the Client and compare it with the Client's. Grab rates seen:
  about 800 a second on DOSBox-X, 330–380 on the Client.
- **Last full pass** (DOSBox-X against `--art dos`; DOSBox-X grabbed 45 s from the boot, the Client 20 s from its
  start, E with three Returns 62 s / 30 s): B (the wipe window, 78 Client frames), C (the training hall, 104), I
  (PRINT, PROGRAM 0, PRINT, HMENU; 24) 0 px on every Client frame; E's share window and summary 0 px, its loot menu, F's shop and G's temple
  0 px outside the Client's member hint (rows 12–13); H in training.md "End game"; D's party-destroyed window after a
  real fight (equal dice, "The same dice without states") in combat-menu.md's party-destroyed row 24.

## Audio captures

Sound checks (`sound.md` sections 2.4, 3) record each side from its own PulseAudio null sink with `parec`: DOSBox-X through
`dosbox_xvfb.sh` (PC speaker, or `[speaker] tandy=on` with `POOL.CFG` line 2 = T for Tandy; `machine=pcjr` plays the
early SN76496 chip), the Client with `client_xvfb.sh audio`, same save and seed. Where no sink is wanted, SDL's dummy
audio driver plus DOSBox-X's own mixer WAV capture (F12+W) gives the samples. Compare edges and pulse lengths in the
waveforms; drawing time at 3000 cycles shifts sounds that run inside an animation (machine time, not copied).

## Frame-by-frame screen comparison

A whole fight compared frame by frame: a test save with the monster under test ("Test saves"), the same seed on
both sides ("Controlling the dice"), a poller that presses keys only when row 24 shows a known menu and the screen
has been still for 0.4 s (the main menu → D, the Done menus → Q), the same on both sides, so both play the same
inputs; then every distinct frame of both windows is kept (DOSBox-X 640 × 400 under a 17-pixel menu bar halved, the
Client's 960 × 600 divided by 3) and each Client frame is looked up among DOSBox-X's as exact pixels. The tool for all of it is `fight_frames.py` (next section).

Results: a vampire fight (85 s, 695 Client frames) ended with 682 equal, an ankheg fight 512 of 519, Tyranithraxus
577 of 587, a basilisk 253 of 260, the orc fight (MON2 4 × 4, all Done / Quit) 102 of 105 (the Client's help lines
and two AI panel frames); the rest are listed as `[?]` where they are documented (combat-menu.md "s29 DOSBox-X
checks").

## The frame tool (`fight_frames.py`)

`tools/scripts/fight_frames.py` (no game data in it):

- `grab :N dosbox|client OUT.npz --font GAME/8X8D1.DAX --step RE=KEYS … --rule RE=KEYS … --presses N --tail S`: every
  distinct frame of the window as 320 × 200 EGA indices (nearest of the 16 colours; DOSBox-X's 640 × 417 window is
  640 × 400 under a 17-pixel menu bar, halved; the Client's window divided by its scale) with its time, ~600–1800
  grabs a second on Xvfb. Keys go by XTEST only while the screen has been still 0.4 s and the state (panel row 1 and
  row 24, read with the game's own font, a lit word in brackets) has passed through another state since the last
  press: row 24 keeps the last menu through pauses, and a second key there would be eaten by the AI's key check
  (0xBB81) and desynchronise the sides. `--step` entries are used once each in order, `--rule` whenever no step
  matches; both sides stop after the same number of presses plus a tail, counted from the last key of a list with
  `sleep:S` entries, so a long list is grabbed to its end. A key's hold (0.12 s) and gap (0.15 s) do not stop the
  grab (the Client reacts at key down, DOSBox-X later, so a blocking press would lose the Client's first 0.27 s
  after each key).
- `until`, `seed` (RandSeed DS:4428 into a state's `Memory`), `ocr` (rows of every frame), `compare` (each Client
  frame looked up among DOSBox-X's as exact pixels; the misses with the nearest DOSBox-X frame and the box of
  differing pixels, PNGs with `--report`), `png`.
- A run: boot DOSBox-X (`dosbox_xvfb.sh`, 3000 cycles), `until` the start menu (a, Return), L, the slot; F12+S, `seed`,
  F12+L at once; `grab`. Then the Client with `--game` the same scratch folder, `--save A --seed` the same value and
  the same `grab` arguments, then `compare`. Use a fresh `CLIENT_HOME` after a change to the importer's text
  catalog (the module cache is keyed by the importer version). Where states fail, use the Randomize patch and
  `--seed 0` instead of `seed` and F12+L.
- Rule pitfalls: a rule's key is pressed again when a message leaves an answered menu on row 24 and the screen is
  still for 0.4 s (guard a Quit rule with a lookahead such as `^(?!.*\[QUIT\]).*QUIT SPEED=q`); step patterns must
  allow for the lit word's brackets (`[DELAY] QUIT` against `GUARD DELAY QUIT`) and for the Bandage entry when a member
  is dying. In key lists use Home / End on the spell lists, never Up / Down: the program ignores the arrows there and the
  Client moves the row with them (a Client addition), so the sides cast different spells; keys 0.4 s apart are all
  taken on both sides (camp.md "Down on a spell list"). A Quit rule also fires again when a
  message leaves an answered Done menu on row 24 (a general guard, no key while the panel's name changed but row 24
  did not, would make long runs safer; not built).

## Running a routine under unicorn (`tools/scripts/por_*_oracle.py`)

The oracles run v1.3 routines on the player's own START.EXE / GAME.OVR under unicorn (`por_emu.py`), with chosen
callees trapped (stubbed, logged or scripted) and the rest run, and write a private fixture under
`tests/fixtures-private/por/program-v1.3/` that a `*ProgramTests` class compares with the engine. The oracle's
source lists what it traps (the drawing oracles also write a `traps` field into the fixture); the ledger's credit
per oracle is in `tools/scripts/ledger/cite.py`.
- **Addresses.** `O:` is a GAME.OVR file offset, `S:` a START offset as linear seg × 16 + off. The specs' "START
  0x1693"-style names are segment 00BA offsets: S:2233 = 00BA:1693, S:228C = 00BA:16EC, S:3379 = 00BA:27D9,
  S:37E8 = 00BA:2C48.
- **Ghidra's parameter order** is the reverse of the push order (param_1 is pushed last): 0x4636 takes (text,
  price); the page 0x6D04 (var position, var list, var item, var key) has the key pushed first.
- **Menus.** An oracle that answers the menu routine 0x2CC8C from a key script skips what the program cannot see, as
  the routine does (shop-format.md "The menu routine"): a letter that is not a hotkey of the line it was given, an
  extended key without the keypad flag, Return without its flags (logged as ignored); Escape (0) and space always
  come back.
- **Machine models.** `por_draw_emu.py` (`DrawEmu`) serves A000:0000–FFFF as four EGA planes through MMIO and models
  OUT 3C4h / 3C5h (map mask) and 3CEh / 3CFh (set/reset, enable, function, read map, mode, bit mask), write modes
  0–2 and read mode 0 with the latches (anything else stops the run); GetMem / FreeMem / MaxAvail come from an arena,
  `Dos.Intr` (INT 10h) is logged, DAX blocks are served through the trapped block read S:8736. Fill the screen with a
  pattern first so a transparent draw shows. `por_dosfs.py` is an in-memory DOS file store (`por_emu.Emu` hands
  INT 21h to it). `por_sound_oracle.py --commands` serves INT 21h 2Ch from a BIOS tick count, injects one timer
  interrupt before each clock read of a delay but its first, and ends the chained BIOS handler with an IRET that
  counts BIOS ticks.
- **Fights.** The map removal 0x3154B must run for real in AI and move comparisons (trapped, it leaves combat +0 /
  +3 / +6 / +7 and the body list as they were); trap only its drawing (S:53B1, S:6192, S:8BBC, S:8C85, O:30C65,
  O:310D0). Core tests must set `CombatMap.State` (as `FightPlacement` does) so a removal goes through `Downed`. The
  fight start needs DS:6E2F as input (0x15074 leaves it when no hostile creature has max HP). VM $6E33 is word
  [DS:49D6] + 0x666. Handlers 73 / 74 call
  MakeAttack: give them a zeroed VM zone, an attack phase of 1 or 2 and DS:49F3 = 5 (they run in fights only).
- **Coverage.** A unicorn code hook over a routine's range records every executed address (e.g. `HANDLER_COVERAGE=FILE`
  in `por_handler_oracle.py`); a small report over the capstone listing then shows which instructions and which sides of
  each conditional jump the cases never reached.
- **Traps.** A second trap on one address replaces the first (`por_emu.py`), so an oracle that adds traps (sounds) does
  not run a callee twice. After a trap change regenerate every fixture and check that only the extended ones differ;
  on a merge conflict in a fixture, regenerate it from the merged scripts rather than merging the JSON.
- **Not evidence.** A read through a nil far pointer (0000:0000) returns the emulator's zeros; such a case is not
  generated (0xB3B2 with no remembered target, combat-ai.md).
