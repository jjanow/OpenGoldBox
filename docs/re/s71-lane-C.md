# s71 lane C: the recolour 0x649C in CGA and Tandy mode

Scope: PLAN [release] "s58: the CGA / Tandy modes of 0x649C (Random(4) per pixel) are not modelled (the engine draws
EGA)". Read START 0x649C (START 0x464:0x1E5C) whole, port its CGA and Tandy branches next to the EGA one with the
dice in step, run every mode under emulation and match Core against it. No CGA or Tandy display in the Client (the
engine keeps drawing EGA); the other CGA-only rows (0x5B49, 0x5BD6, 0x46BB) stay as they were.

## Set-up and method

- retrore decompiler on the DOS v1.3 project (`~/snap/ghidra/common/por13/proj`, `root:649c`, `root:46bb`, the 17
  call sites), then a capstone listing of 0x649C–0x6ACD and of 0x6ACE (the block allocator) from the EXEPACK-expanded
  START.EXE (`por_emu.load_image`) for the exact instructions and the DS tables.
- Oracle: `tools/scripts/por_recolour_oracle.py` (unicorn, `por_emu.py`), extended with "block_cases". No emulator
  display was needed.

## Results

| Item | Outcome |
|---|---|
| 0x649C read whole (CGA, EGA, Tandy branches, item < 0, copy and copy-back) | **read**; spec rewritten (`geo-format.md` "The land recovers") |
| CGA branch (DS:4A1E = 0) | **ported** (`OverlandRecovery.Recolour(DosVideoMode, …)`), **exec**: 60 blocks, bytes and RandSeed equal |
| Tandy branch (DS:4A1E = 2) | **ported**, **exec**: 60 blocks, bytes and RandSeed equal (values ≥ 16 included) |
| EGA branch on the block bytes (DS:4A1E = 1) | **ported**, **exec**: 60 blocks; equal to the engine's pixel form (new test) |
| s58 EGA tile cases | unchanged (the 40 cases of the fixture are byte-identical) |
| Item < 0 ("all items" in the old spec) | **corrected**: only item 0 changes (exec, 17 multi-item cases); no caller passes < 0 |

## The routine

Arguments (Pascal order): from map (16 bytes), to map (16), item (word), random flag (byte), block (far). With a nil
block it returns at once.

- The copy is allocated by 0x6ACE in the current mode: the item size +0x11 is rows × groups × 2 in CGA (mode 0) and
  × 4 otherwise. 0x649C copies the 8-byte CGA map (+9) into it and then the item's bytes.
- For c = 0–15 with from[c] ≠ to[c] (an EGA colour compare, in every mode): the mode's loop over rows × bytes; the test
  reads the original, the change goes into the copy. At the end the copy replaces the item and is freed (0x6BD5).
- **Item < 0**: the first block sets the item to 0 and the copy's count to the block's (+8), but the colour loop
  recomputes the count from the item, which is 0 by then, so it is 1 from the first pass on, and the copy-back uses it
  too: only item 0 changes, the copy's other items are dropped. Every call site pushes an item ≥ 0 (a constant 0 or
  a byte), so this never shows in play; the spec's old "< 0: all of them" was wrong.
- DS:70C7 is the item loop's variable (a global byte), left at the item after a colour that differs.
- **CGA**: 4 pixels a byte; per byte k = 0–3: mask DS:25ED[k] (C0 30 0C 03), the value table DS:25FA (v × 4 + k:
  v << (6 − 2k)), the colour's CGA value from 0x46BB (nibble x of the map, the high nibble for an even x, called per
  pixel). A matching pixel draws Random(4) in the random mode (short-circuit: no draw without a match) and changes on 0.
  As the skip test compares EGA colours, two colours with one CGA value match each other's pixels.
- **Tandy**: 2 pixels a byte, high nibble first (compare with (byte)(from << 4), write (byte)(to << 4)), then the low
  nibble (compare (byte & 0x0F) with the whole from byte, write copy & 0xF0 | to: a plain OR), each with its own
  Random(4) = 0 in the random mode.
- **EGA**: as s58 (two Random(256) per 8-pixel group, both always drawn).

`[?]`: a CGA map nibble above 3 would index past the 16-byte table DS:25FA. No v1.3 picture has one: each nibble is a
CGA colour 0–3 (`por-art-formats.md`), checked on all 600 picture blocks (header size = 17 + count × rows × groups × 4)
of the 43 picture DAX files of the v1.3 copy. Core throws rather than invent a value.

## Core

`GoldBox.Core.Explore.DosVideoMode` (DS:4A1E: Cga 0, Ega 1, Tandy 2) and `OverlandRecovery.Recolour(DosVideoMode
mode, Span<byte> data, int rows, int groups, int item, ReadOnlySpan<byte> cgaMap, from, to, bool randomMode, random)`:
the routine in every mode on a block's bytes as the program holds them (from +0x17), item < 0 as the program. The
engine's EGA path (`Recolour(byte[]? px, …)` on pixel indices, used by `Run` and the Client) is unchanged.
`OverlandRecovery.CgaValue` is 0x46BB's lookup. `AnimatedDraws` / `DrawsPerPass` are documented as EGA counts.

## Oracle

`por_recolour_oracle.py GAMEDIR OUT.json [CASES] [BLOCK_CASES]`: besides the 40 s58 EGA tile cases, 60 block cases
per mode with DS:4A1E forced to 0, 1 and 2, each from its own random stream. The block comes from the program's 0x6ACE
in that mode (the oracle checks its +0x11 against rows × groups × 2 / 4), random sizes (a third 24 × 3, the rest 1–30
rows × 1–5 groups), item counts 1–4 and items (−1 in 36 cases), the bytes random in the mode's layout (clustered on a
few colours so the maps hit), a random CGA map (nibbles 0–3), identity or random "from", 1–5 changes in "to", Tandy
maps with a value ≥ 16 in 9 cases, flag and seed. Recorded: the whole block before and after and RandSeed after (only
random inputs and computed bytes; nothing from the game). Fixture: `tests/fixtures-private/por/program-v1.3/
tile_recolour.json` (regenerated; its "cases" unchanged).

Of the 180 block cases 156 change bytes and 114 move RandSeed. A mutation check (the Tandy low nibble's `to` masked to
4 bits) fails 6 Tandy cases, so the fixture pins the plain OR.

## Tests

`OverlandRecoveryTests`: new `Recolour_matches_0x649C_in_every_video_mode` (every block case: all bytes, header
included, and RandSeed; asserts each mode and an item −1 case with several items are present) and
`Ega_block_form_equals_the_pixel_form` (20 random tiles: the block form's planes decode to the pixel form's pixels,
same RandSeed). Suites with GOLDBOX_POR_DIR and GOLDBOX_POR_AMIGA_DIR set: Core 1344 passed, 3 skipped (the SotSB
profile tests, no SotSB copy); Client 651 passed.

## Questions for the user

None.

## What remains

- The other CGA / Tandy-only rows stay by citation as before: START 0x5B49 (CGA mirror word), 0x5BD6 (Tandy nibble
  swap). START 0x46BB now runs under emulation inside 0x649C's CGA cases (not trapped) and is ported as
  `OverlandRecovery.CgaValue`, so its row could move to "by execution"; it was left for the coordinator, being out of
  this lane's scope.
- The picture loader's CGA / Tandy decode (0x48E5) and the other mode branches of the drawing routines are not
  modelled (the engine draws EGA); no Client change.

## Ledger evidence

- START 0x649C: every video mode run under emulation (`por_recolour_oracle.py` "cases" EGA s58, "block_cases" CGA /
  EGA / Tandy s71; `OverlandRecoveryTests`). Rows in `routine-ledger.md` updated (both) and their source in
  `tools/scripts/ledger/overrides.py` (role and status note); no count changes.
