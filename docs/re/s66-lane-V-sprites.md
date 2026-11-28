# s66 lane V-sprites: the two-frame sprites at distance 2 and a mirrored combat icon on screen

Scope: two s60 lane V leftovers (`s60-lane-V.md` "Open"): the six DOS two-frame sprite blocks at distance 2 (s60 fix 3,
read only until now) and a fight screen with mirrored party icons, both compared between DOSBox-X and the Client.
Both are `seen` now, and nothing needed fixing.

Method: DOSBox-X (3000 cycles) and the Client (`--art dos`, `--scale 3`) on Xvfb, each screenshot reduced to 320 × 200
EGA indices (nearest of the 16 standard colours: DOSBox-X's 640 × 400 picture under its menu bar halved, the Client's
960 × 600 window sampled every third pixel) and compared over the whole screen. "0 px" below always counts the whole
320 × 200 screen. The only differences anywhere are the Client's help lines, which are known and kept: rows 160–182
under the explore menu, and rows 96–102 (the "Enter" line in the party window) while an HMENU waits. They are counted
separately and listed with each result.

## 1. The two-frame sprites at distance 2, 1 and 0

**Set-up.** There is no shipped encounter with these blocks. On disk 6 every SETUPMON / ENCMENU names sprite 16, 13, 60,
65, 118 or 120 (or the random tables' `[$9805]`), and on disk 8 sprite 0, 16, 57, 59, 70 or 121
(`ecl.py dis` on ECL6 1 / 19 / 25 / 28 and ECL8 13 / 16 / 27 / 29). So new test saves were written:
`por_test_saves.py GAMEDIR SLOT=sprite-D-S` (added this session). Each is save A moved to disk D's 3D map: the disk byte,
$6E12, $49C5, the wall-set cells $4AFA–$4AFF (`save-format.md`), and the position. The places:

- disk 6: map 28 at 2,2 E, wall sets 1 / 2 / 9 (the map's own LOADPIECES);
- disk 8: map 16 at 3,4 E, wall sets 9 / 20 / 23 (not map 13: its third set is 255, and
  how the save load reads 255 in $4AFC was not checked).

Vector 0 runs `SETUPMON S, 2, P` (P = PIC 12 on disk 6, PIC 27 on disk 8, both one-frame pictures), then a one-word
HMENU, APPROACH, HMENU, APPROACH, HMENU. Each run: load the slot from the start menu, Up (the step's vector 0), and three
Returns, with a shot at each wait and one after the step completes. Control: `sprite-6-4`, a three-frame block in the
same place.

**Result.** The control draws its far frame at distance 2 (70 pixels of the 3D window differ from the view before the
step) in DOSBox-X and in the Client. That shows $6DC1 = 2 (not cut by the view distance), that vector 0 ran, and that
the sprite came from SPRIT6.

For all six two-frame blocks (SPRIT6 10, 67, 74, 119; SPRIT8 113, 116), DOSBox-X draws nothing at distance 2: the 3D
window equals the view before the step, 0 px. At distance 1 it draws frame 1, the figure (250–866 pixels of the window
change). At distance 0 it draws the PIC close-up. For each block and each stage, the Client equals DOSBox-X: 0 px outside
its help lines, and 0 px in the 3D window. The help lines are 200 px at the HMENU waits (rows 96–102) and 1513 px on the
explore screens (rows 160–182). Frame 1's EGA-13 pixels (148–499 per block) are blackened the same on both sides.

This confirms s60 fix 3 (`ViewPictures.DrawSprite`: a DOS block's entry past its frames draws nothing), which is
already covered by the `ArtSettingTests` two-frame case. Frame 0 of these blocks is an 88 × 88 picture of colour 0 only,
so with the mask it shows nothing in any case. The Amiga's clamp to the last frame was not touched.

## 2. A mirrored combat icon

**Set-up.** `fight_save.py BASE OUT 1c0b00020004000224` (vector 0 = CLRMON, LOADMON 2, 4, 2, COMBAT: four goblin guards
from MON2). DOSBox-X with `MACHINE=ega` (under the default `svga_s3` a loaded state came back with a garbled display):
load A, F12+S, `fight_frames.py seed STATE 1234`, F12+L, Up. The Client was started with `--save A --seed 1234`, and
Up. Shots were taken with the fight's first menu up (Phineas to act), after M, after M, Left (Phineas one square
west, the move prompt up) and, in a second run with the same seed, after M, Left, Right (Phineas back east). DOSBox-X
states were taken at the start, after Left and after Right (`dosbox_state.py fight`).

**Result.** Every screen is 0 px over the whole screen; the fight screen has no help lines. The states give every
party member's combat record +9 (facing) as 6 at the start, and Phineas's as 6 after Left and 2 after Right (+6, moves
left, 0x18 → 0x16 → 0x14). The goblins were off the screen. In DOSBox-X, Phineas's 24 × 24 cell after Left (facing 6)
equals his cell after Right (facing 2) flipped left to right, pixel for pixel. So the mirror path ran (facing > 3: the
icon drawer 0x31F68 → START 0x5C07 with the EGA primitive 0x5AC4), and the Client's drawing matches it both mirrored and
plain. On screen, Phineas at facing 6 faces left and the other five face right: their stored pictures face opposite
ways, since all six are at facing 6.

## Fixes

None. Both checks were 0 px off.

## Tools

- `tools/scripts/por_test_saves.py`: named saves `sprite-D-S` (S in 4, 10, 67, 74, 119 for D = 6; 113, 116 for D = 8)
  that move save A to another disk's 3D map and run the SETUPMON / APPROACH sequence above.
- A DOSBox-X save state loaded back under `MACHINE=svga_s3` gave a garbled screen; `MACHINE=ega` restored the screen
  instead.

## Open

None from this lane. The introduction, end game and overland view were not re-run here (other s66 lanes).

## Ledger evidence

- O:2E7D6 → W; read whole s60, seen s66 (SPRIT6 10 / 67 / 74 / 119 and SPRIT8 113 / 116 at distance 2: nothing drawn,
  0 px against the view before the step and against the Client; control SPRIT6 4 draws its far frame; distance 1 and
  the close-up 0 px).
- O:31F68 → W; seen s66 (fight start, Phineas after a step west (facing 6) and back east (facing 2): the cell flipped
  exactly; DOSBox-X vs the Client 0 px).
- START 0x5C07, 0x5AC4 → W; seen s66 (the same mirrored party icons, EGA, against the same icon unmirrored).
