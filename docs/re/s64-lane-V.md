# s64 lane V: drawing routines under emulation (EGA model)

Scope: START segment 0464's picture primitives and the GAME.OVR drawing routines the ledger held "W by citation".
Every routine now runs under unicorn with an EGA card model, and an xUnit test compares the pixels it leaves (the
off-screen buffer DS:4A20, a picture record, or EGA page 0) with the engine's own drawing for the same input.

The harness is `tools/scripts/por_draw_emu.py` (`DrawEmu`, a subclass of `por_emu.Emu`):
- **EGA memory.** A000:0000–FFFF is served by four planes through unicorn MMIO.
- **Ports.** OUT 3C4h / 3C5h is the map mask; OUT 3CEh / 3CFh covers set/reset, enable, function, read map, mode and
  bit mask.
- **Modes.** Write modes 0, 1 and 2 and read mode 0 are modelled, with the latches. Anything else stops the run.
- **DAX blocks.** They come from the player's files, through the trapped block read.
- **Memory.** GetMem, FreeMem and MaxAvail are served from an arena.
- **Video BIOS.** The Dos unit's `Intr` is logged; this is the INT 10h log.

The routines ran in EGA mode only (DS:4A1E = 1), the only mode the engine draws.

Several routines have different roles from the ones the brief gives (confirmed by the runs):
- START 0x6ACE allocates a picture record.
- START 0x6C72 fills a rectangle in a buffer.
- START 0x5AC4, 0x5B49 and 0x5BD6 are the EGA, CGA and Tandy mirror primitives of 0x5C07.
- START 0x5C07 makes a mirrored copy of a picture. It takes (source, destination).
- START 0x53B1 takes (column, cell row, item, flags, picture, buffer). Flags bit 0 means masked (dest AND mask OR
  picture). Bit 2 saves the background into the scratch record DS:4A24 first.

## Routines

| Routine | Status | Oracle / test | Note |
|---|---|---|---|
| START 0x4F14 masked piece draw | exec, fixed | `por_draw_oracle.py` piece / `DrawProgramTests.Masked_piece_draw_0x4F14_matches_IndexedFrame_DrawTile` | 300 cases, items read as 0x32270 reads 8X8D (colour 13, mask). Fixed: unmasked, colour 13 draws as 0 (`IndexedFrame.DrawTile`) |
| START 0x5F91 cell draw | exec | `por_draw_oracle.py` cell / `Screen_cell_draw_0x5F91_matches_an_opaque_draw_on_the_screen` | 60 cases, EGA page 0, against an opaque `CombatArt.Draw` |
| START 0x53B1 block draw | exec | `por_draw_oracle.py` block / `Picture_block_draw_0x53B1_matches_CombatArt_Draw_clipped_to_the_buffer` | 400 cases: clipped on all four sides, masked and opaque, items 0–2, the bit-2 background save (compared where the picture lies wholly inside) |
| START 0x5C07 mirror copy | exec | `por_draw_oracle.py` mirror / `Mirrored_picture_copy_0x5C07_matches_CombatArt_Draw_mirrored` | 200 cases: pixels and mask, against `CombatArt.Draw(mirror: true)` |
| START 0x5AC4 EGA bit reverse | exec (caller) | as 0x5C07 | the EGA branch of 0x5C07, untrapped; its output is what that test compares |
| START 0x5B49 CGA mirror word | left | — | runs only in CGA mode (DS:4A1E = 0); the engine draws EGA only (as 0x649C's CGA / Tandy modes, PLAN s58) |
| START 0x5BD6 Tandy nibble swap | left | — | Tandy mode only (DS:4A1E = 2); same reason |
| START 0x6192 buffer flush | exec | `por_draw_oracle.py` flush / `Buffer_flush_0x6192_shows_the_composed_window_at_cell_1_1` | 60 cases: 0x53B1 / 0x6C72 draws, then the flush (the back page A200 written, then a latch copy to A000 in write mode 1). Page 0 equals the screen with the engine-composed window blitted at (8, 8). The dirty table is cleared |
| START 0x6ACE record allocate | N candidate | (runs in every oracle) | heap allocation of a picture record (header, zeroed items, mask when flag bit 0). The .NET picture objects replace it, as "memory release" is N. Its header and mask presence are read by every comparison here (the mirror test allocates the destination through it), but no engine routine corresponds to it |
| START 0x704D palette register | exec | `por_draw_oracle.py` palette / `DrawProgramTests.Palette_register_flash_0x704D_and_the_combat_palette_0x3081D_0x3083F_match_the_program` | all 16 × 16: INT 10h AX 1000h, BL register, BH colour (+ 8 for colour ≥ 8: bit 4 is the intensity bit on 200-line EGA). Decoded, register r shows colour c; the title lightning's flash colours applied through `IntroScreen.Recolour` (now internal) give the same palette |
| START 0x6C72 rectangle fill | exec | `por_draw_oracle.py` fill / `Buffer_rectangle_fill_0x6C72_matches_IndexedFrame_FillRect` | 300 cases; columns clipped on both sides, rows below the buffer |
| O:1E468 icon build | exec | `por_iconbuild_oracle.py` / `IconBuildProgramTests` | 240 cases, real CHEAD / CBODY through the program's loader 0x31C34, flags 0 and 1; both poses against `CombatArt.Party`, and slot 11 freed. Fixed: the mask (see below) |
| O:1E315 head merge | exec (caller) | as 0x1E468 | runs untrapped inside 0x1E468; the merged pixels and ANDed mask are the compared output |
| O:1CF3D copy into slot 12 | exec | as 0x1E468 | as the editor does it (0x1D20B: slot 12 built with +0xBF = 12, then the copy and recolour); slot 12's poses against `CombatArt.Party` |
| O:1CE5E editor preview | exec, fixed | as 0x1E468 | the 96 × 24 band on EGA page 0 against `PartyMenuScreen.DrawIconPair` (new: extracted from `DrawIcons`, with the band now blanked in colour 0 as the program does) |
| O:2E0CE frame draw | exec | `por_viewpic_oracle.py` / `ViewPictureProgramTests` | real PIC blocks through the loader 0x2E170, every frame entry, flag 1 (0x53B1 + 0x6192) and flag 0 (0x5F91); the 88 × 88 window against `ViewPictures.Draw` |
| O:2E7D6 sprite renderer | exec | as 0x2E0CE | real SPRIT blocks, index 1–3, nil entries included |
| O:3083F palette restore | exec | `por_draw_oracle.py` palette (as 0x704D) | modes 0 / 1 / 2. In EGA it restores registers 0 and 8; 0x3081D, run too, swaps them, matching `CombatScreen.SwapGrey`. Other modes make no call |
| O:2DE38 overland view draw | exec | `por_overland_draw_oracle.py` / `OverlandDrawProgramTests` | 300 cases: SQRPACI sheets read as the game init does, random windows and VM cells for the nine special locations; the 120 × 120 view against `PorOverlandArt.DrawTiles` |
| O:206A3 end-game animation | exec | `por_endgame_anim_oracle.py` / `EndGameAnimationProgramTests` | 27 cases (FINAL5 blocks 2 / 7 / 8, speeds 0 / 1 / 4 / 9, loops 1 / 2, and the end game's own calls). The frame order and the tick of every change follow the DOS-clock rule exactly. The engine (`EndGame.FrameTime`, HallScreens' Animate) is within one tick of the phase. The last frame left matches `HallView.DrawScene` |

## Ledger entries (per oracle)

Every oracle traps, through `por_draw_emu.DrawEmu`:
- **S:B1BF** GetMem (0AF8:023F; arena)
- **S:B1D4** FreeMem (0AF8:0254; no-op)
- **S:B238** MaxAvail (0AF8:02B8; the arena's free bytes)
- **S:A32B** Dos.Intr (0A32:000B; INT 10h, logged)
- **S:8736** DAX block read (0802:0716; N), served from generated blocks or the player's files
- **S:8A94** key flush (0899:0104; no-op)

Each oracle's `traps` field in its fixture lists these.

1. **`por_draw_oracle.py`** writes `draw.json.gz`.
   - Roots: S:6ACE, S:4751 (the picture set-up), S:6C72, S:53B1, S:5C07, S:4F14, S:5F91, S:6192, S:704D, O:3081D, O:3083F.
   - Traps: the common list only.
   - Compared (direct credit): S:6C72, S:53B1, S:5C07 with S:5AC4 (EGA branch, untrapped), S:4F14, S:5F91, S:6192,
     S:704D, O:3083F (and O:3081D).
2. **`por_iconbuild_oracle.py`** writes `icon_build.json.gz`.
   - Roots: S:6ACE, O:31C34 (slot 25 set-up), O:1E468, O:1CF3D, O:1CE5E.
   - Traps: the common list plus S:896A (disk number set, 0802:094A) and S:897D (disk number restore, 0802:095D),
     both N.
   - Untrapped inside the roots: O:1E315, S:649C, O:31BBA, O:31F68, S:5C07, S:53B1, S:6C72, S:6192, S:4751, S:48E5.
   - Compared: O:1E468, O:1E315, O:1CF3D, O:1CE5E.
3. **`por_viewpic_oracle.py`** writes `view_pictures.json.gz`.
   - Roots: O:2E170 (the loader, for set-up), O:2E0CE, O:2E7D6.
   - Traps: the common list only.
   - Compared: O:2E0CE, O:2E7D6 (also the loader's frame table: XOR frames, mask, sprite colour 13).
4. **`por_overland_draw_oracle.py`** writes `overland_draw.json.gz`.
   - Roots: S:4751 (the SQRPACI sheets), O:2DE38.
   - Traps: the common list only.
   - Untrapped: O:31B5D, S:4F14.
   - Compared: O:2DE38.
5. **`por_endgame_anim_oracle.py`** writes `endgame_anim.json.gz`.
   - Roots: O:206A3.
   - Traps: the common list plus S:A3C2 (Dos.GetTime, 0A32:00A2), answered from a BIOS tick clock. O:2E0CE gets a
     logging hook at its entry, but still runs.
   - Untrapped: O:2E170, O:2E0CE, S:53B1, S:6192, S:7CCF.
   - Compared: O:206A3.

Compared indirectly (every picture the tests compare passed through them; the coordinator decides on credit): S:4751,
S:48E5, S:4640 (block read, decode, mask), O:2E170 (the frame table: XOR frames, mask, sprite colour 13), O:31C34,
O:31F68, O:31B5D, O:31BBA, S:649C, S:7CCF (its values, see below).

## Differences found and fixed

1. **Unmasked 8X8D pieces draw colour 13 as black** (`IndexedFrame.DrawTile`; `ExploreTests` updated).
   - The loader 0x32270 reads every 8X8D block with colour 13 as the see-through colour and a mask. The decode 0x48E5
     stores those pixels as 0.
   - START 0x4F14 without its mask flag therefore draws them black. The engine drew colour 13.
   - The area map is the only unmasked user, and its block 202 has no colour-13 pixel, so no shipped screen changes.
2. **Party icons keep the program's mask** (`CombatPicture.Clear`, `CombatArt.Party`, `CombatArt.Draw`).
   - 0x1E315 ANDs the head and body masks. The recolour 0x649C then changes only the pixels.
   - So a colour byte with a zero nibble makes opaque black pixels. The engine made them see-through, and the ground
     showed through.
   - This is reachable in play: the editor's colours wrap to 0 (N / P ±1 mod 16), and Load / Add build with the
     recolour.
3. **The icon editor's preview band** (`PartyMenuScreen.DrawIconPair`).
   - The band 32..127 × 24 is now blanked in colour 0 before the frames, as 0x1CE5E → START 0x6C72 does (the oracle
     puts the background pattern in the buffer and on the screen first, so the blank is what the test sees between the
     two frames).
   - The pair drawing moved into an internal static method so that the test can call it.

## Observations (no change)

- **Pictures wholly outside the buffer.**
  - What happens: a 0x53B1 picture wholly above the buffer, one at column 21 (just off the right edge), or a 0x6C72
    fill wholly left of it leaves dirty-row span entries, and the next 0x6192 then copies wrong ranges (garbage on
    screen).
  - Rows above 0 are not clipped by 0x6C72: writes go before the buffer.
  - Coverage: these cases were left out of the oracle's draws. The callers were not surveyed for them; the engine
    clips and draws nothing.
- **The time read START 0x7CCF is not monotonic** (called under emulation over two hours of BIOS ticks; the oracle's
  GetTime gives the true time). The minute term m · 6000 keeps only its low word; the hour term is a full long. So:
  - the read steps **back** by 65536 hundredths at minutes 11, 22, 33, 44 and 55 of every hour (tick 12017: true
    65998 → 66003, read 65998 → 467);
  - at the hour it steps **forward** by 5 · 65536 (the minute term had lost 5 × 65536 by minute 59).
  - This was already written down for the waits (`start-menu.md` "The waits", `[?]` not modelled). The end-game
    animation's fixture starts its clock at tick 20000 (minute 18), so no case crosses a step.
- **End-game holds and the clock phase.** The program holds a frame until the DOS clock has moved more than
  (speed + 3) × delay hundredths since the frame came, counted from the clock as it stands. DOS hundredths come from whole
  BIOS ticks, so a hold depends on the clock's phase (the time of day) by up to one tick. The test checks that exact rule
  against the program. `EndGame.FrameTime` is the same rule for a frame that starts on a hundredths boundary (the
  DOSBox-X s24 measurements); it is within one tick of every program hold, off by one on a minority of frames. See
  question 1.

## Questions for the user

1. **The end-game animation's clock (0x206A3 through START 0x7CCF).**
   - **What the program does.** Each frame waits for the DOS time of day to move more than (speed + 3) × its delay
     hundredths.
   - **The phase.** The hold of each frame depends on the clock's phase by up to one tick. The engine holds a fixed
     `EndGame.FrameTime` instead: the DOSBox-X-measured value, which is one tick off the program on some frames
     depending on the time of day.
   - **The time read's 16-bit slip (an original bug).** The read steps back 65536 hundredths at minutes 11, 22, 33, 44
     and 55 of each hour, and the loop reads no key. An animation running across such a minute keeps its frame for
     about 655 s (11 minutes) more. At the hour, the read jumps forward, so the running frame ends at once.
   - **How likely.** The end game's two 15-loop animations last about 8 s and 18 s, so the stall would hit a few in a
     hundred end games.
   - **The same read elsewhere.** It also times the introduction's waits (where a key ends them) and the menu
     routine's picture animation.
   - **The question.** Should the engine (a) keep the fixed hold and not model the slip (proposed: the s40 rule that the
     engine does not copy machine and clock artefacts, with the slip treated as an original bug not followed), (b)
     follow the phase from the real time of day, or (c) model the slip as well? Nothing is built; the engine stays at
     (a).

## Tests

- Client: 586 passed, 0 skipped, 0 failed.
- Core: 1265 passed, 31 skipped, 0 failed.
- Both ran with `GOLDBOX_POR_DIR` set.
- New test classes: `DrawProgramTests` (7), `IconBuildProgramTests`, `ViewPictureProgramTests`,
  `OverlandDrawProgramTests`, `EndGameAnimationProgramTests`.
