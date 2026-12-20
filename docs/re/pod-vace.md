# Pools of Darkness: VACE, the introduction and the ending (DOS v1.10)

Status: read in the programs (P) in session 176; the frame decoder confirmed against the driver's own routine run
under unicorn (all 191 frames, `tools/scripts/pod_vace_oracle.py`); the timing confirmed by DOSBox-X captures
(section 6). Code: `PodVaceScript` / `PodVaceBitmaps` (GoldBox.Data, `src/GoldBox.Data/Pod/PodVace.cs`), the import
`PodVaceImport` (`art/dos/vace/intro.acf|bma`, `ending.acf|bma`, `vace.json`), Core's `PodVacePlayer`; tests
`PodVaceTests`. `[?]` = not
settled. How CONTROL.EXE runs VACE and when: `pod-end-game.md` section 1.

Addresses: `vace:XXXX` = offset in VACE.EXE's load image (Ghidra project `~/snap/ghidra/common/podvace110`, unit
`root`; code segments 1000h / 114Ch / 12E4h / 1303h / 130Bh at load base 1000h, DS = 136Eh = image 36E0h);
`vgadrv:XXXX` = offset in VGA.DRV (loaded at offset 0 of its segment; project `podvga110`, flat). Turbo C++ 1990,
large model.

## 1. The files

`VACE.EXE VideoMode AceFile VideoFlag SoundFlag` (CONTROL: `vace <2|3|4> INTRO|FINAL 1 <0|1>`). VACE loads
`<mode>.DRV` (VGA.DRV for mode 4), the `.ACF` script and streams the `.BMA` bitmaps. Only the VGA path is ported
(the Client's art is VGA); EGA / Tandy remap each sequence's first frame through driver entry 62 (`[8A0]`,
`vace:23d3`, video mode < 4) (not read: presentation, s193).

## 2. The ACF script (P)

A list of records; each starts with the little-endian word `length | opcode << 8` (length in bytes, the word
included); the payload is little-endian words. The play loop `vace:1f64` reads `opcode = word >> 8` and jumps
through the table at `vace:27f3` (opcodes 0..14; 4..7 are not handled). Before it, a pre-pass (`vace:1d60`) reads
every op 5 up to the first op 1.

| Op | Payload | What VACE does |
| --- | --- | --- |
| 0 | rate | the frame delay: `105h / rate` ticks with sound on, `3Eh / rate` with sound off (integer division, `vace:225a`) |
| 1 | — | end: stop the song (`vace:27bd`), close, exit code 0 (3 on a read error) |
| 2 | (index << 8 \| red), (green << 8 \| blue) | one DAC entry, 6-bit levels, set at once (driver entry 10, `vgadrv:2aa8`) and kept in VACE's palette table (`vace:2289`); after an op 11 the first op 2 first sends the whole table again |
| 3 | — | the next frame (section 4) |
| 5 | sequence, frames, bytes | pre-pass only: the BMA's sequences in order, their frame counts and byte sizes (u16); the sizes drive the streaming (the next sequence is read while frames wait), the counts the frame → sequence map |
| 8 | song << 8, file name (8 characters, each word high byte first: `P1` / `P3` padded with spaces) | sound on only: loads `P1.SMS` / `P3.SMS` and the music driver SOUND.COM (`vace:1fec`) |
| 9 | — | sound on only: starts the song (`vace:221d`, music function 1) |
| 10 | — | sound on only: stops it (`vace:223e`) |
| 11 | — | fade to black and clear (section 5) |
| 12 | — | nothing (`vace:277c`) (presentation, s193: a marker of the authoring tool) |
| 13 | — | a key ends the animation from here on (`[89E]` = 1, `vace:277f`; the check `vace:2829`: kbhit, getch, end) |
| 14 | — | keys ignored (`[89E]` = 0, `vace:2788`) |

INTRO: song P1 (MUSIC.DAX block 1), 14 sequences, 133 frames, keys off until the first fade (op 13 at its end:
the SSI logo cannot be skipped, the rest can). FINAL: song P3 (block 3), 6 sequences, 58 frames, op 14 only:
the ending cannot be skipped.

## 3. The BMA bitmaps (P, confirmed)

Sequences one after another: `[u32 size][u16 frames][u32 offset × frames]` then the frames; offsets from the
sequence's start; the sizes add up to the file (INTRO 14 sequences, FINAL 6). A frame (`vgadrv:6733`, driver entry
53, VACE `[7E6]` with (window, 0, row offset, flags, sequence, frame)): u16 width 320, u16 height 200 (skipped),
then rows: a row byte (FFh ends the frame), then spans `[u16 x, bit 15 = the row's last span][u8 width][u8 data
length][packets]`; a packet byte `c`: odd = a run of `(c >> 1) + 1` copies of the next byte; even = `(c >> 1) + 1`
literal bytes. A frame writes only its spans: the first frame of a scene is a full screen, the rest are changes over
the screen as it stands (a 5-byte frame `40 01 C8 00 FF` changes nothing: a hold). The driver clips spans to the
window (`vgadrv:691c..69e9`); no frame of either file reaches past it. Confirmed: `pod_vace_oracle.py` runs the
driver's routine on every frame of both files in file order and compares the screen with the decoder after each
(191 / 191 equal; fixture `tests/fixtures-private/pod/program-v1.10/vace_frames.json`, hashes only).

## 4. Timing (P)

The tick: VACE's INT 8 handler (`vace:30a1`, installed at `vace:3066`) chains the old one and adds one to the word
DS:08A4. Without sound the PIT runs at the BIOS rate, 1,193,182 / 65,536 = 18.2065 Hz; with sound the music driver
sets divisor 4000h (`sound.md` section 11.2): 72.8262 Hz. So op 0 gives `delay = 3Eh / rate` ticks at 18.2 Hz or
`105h / rate` at 72.8 Hz: rate 1 = 62 ticks (3.405 s) or 261 (3.584 s); rate 16 = 3 (0.165 s) or 16 (0.220 s);
rate 18 = 3 or 14 (0.192 s).

Op 3 (`vace:23c8`): frames past the pre-pass's total are ignored. The very first frame (sequence 0, frame 0) is drawn
at once. Every other frame waits until the tick counter reaches `last + delay` (32-bit, the 16-bit counter's wraps
counted), streaming the next sequence meanwhile, then draws; `last` = the tick count read when the wait ended. After
a sequence's last frame VACE moves to the next sequence (the read-ahead buffer); after the **last** sequence's last
frame it waits one more `delay` from then (`vace:2652`) before the script goes on.

## 5. Op 11: fade and clear (P)

`vace:26ea`: waits until `last + delay` as op 3 does (without updating `last`), then driver entry 31 (`vgadrv:4944`)
with (window 0, colour 0), then entry 19 (`vgadrv:41af`): window 0 filled with colour 0, then the reload flag of op 2.

Entry 31, the fade (`vgadrv:4944..4bca`): the target is colour 0's current DAC value. It marks every colour index
present in the window and lists them highest first (none → nothing). It reads their DAC values, waiting for one
vertical retrace first and one more before each entry whose list position `i` has `i mod 32 < 16` (`and si, 20h` on
the word offset, `vgadrv:4ab2`): so `n` used colours cost 1 + (the count of positions 0..n−1 with i mod 32 < 16) retraces, during which the screen
holds unchanged. Then for each component the distance `d` to the target and its
sign; `M` = the largest `d`; each component's accumulator starts at `M >> 1`. `M` steps: every component adds `d`;
when the sum exceeds `M` it takes `M` off and moves its level one toward the target; then a retrace wait and every used
colour written. So the screen holds while the DAC is read, then fades in `M` retraces (at most 63) and ends exactly at
colour 0's value; mode 13h refreshes at 70.09 Hz. The vertical retrace wait (`vgadrv:2a90`): port 3DAh bit 3 low,
then high.

## 6. DOSBox-X checks (s176)

Set-up: a scratch folder with VACE.EXE, VGA.DRV, the four ACF / BMA files, P1.SMS, P3.SMS and SOUND.COM; DOSBox-X
2026.01.02 on Xvfb (`dosbox_xvfb.sh`, svga_s3), `[render] scaler=none doublescan=false` (the capture is then 320 ×
200 at 70.086 frames a second); a batch: a COM that sets mode 13h (`B8 13 00 CD 10 C3`), a COM that waits five
seconds on the BIOS clock, a keyboard flush (INT 21h AX=0C00h), then `VACE 4 <name> 1 <sound>` (VideoFlag 1: no mode
change, so the capture is one file). The capture is started with F12+I during the wait. Notes: `DX-CAPTURE /V` and
a capture across a mode change crashed this DOSBox-X build (heap corruption at the second capture file); a key that
reaches the BIOS buffer before VACE ends the intro at its op 13 (the buffered key, as the model has it). Sound on:
`[mixer] nosound=false`, `[sblaster] sbtype=none oplmode=opl2` (to the run's null sink).

Analysis (`tools/scripts/pod_vace_capture.py fit` / `fixture`): every captured frame turned to 6-bit levels and compared
with the model's screen and DAC after each frame (`v << 2 | v >> 4` both ways), first appearances only; the offset
(capture start to VACE's first frame) is the median difference; the tick phase is fitted (56 steps of a tick).

| Run | Cycles | Pictures equal | Frame times | Fades |
| --- | --- | --- | --- | --- |
| INTRO, sound off | 100,000 | 101 / 101 distinct pictures (133 frames) | all within 14 ms | 7 of the 8 found (the last not separated), 63 steps each, first / last step within 25 ms |
| FINAL, sound off | 60,000 / 100,000 | 43 / 43 (58 frames) | within 20 ms / 13 ms | 3, 63 steps |
| FINAL, sound on | 100,000 | 43 / 43 | within 14 ms (0.220 s frames: the 72.8 Hz tick and 105h) | 3, 63 steps |
| INTRO, sound off | 20,000 | 101 / 101 | blocks shifted by up to 0.17 s at sequence changes | — |
| FINAL, sound on | 20,000 | 43 / 43 | within a block 7 ms; fades up to 3 retraces late | — |

At 20,000 cycles the next sequence's reading (VACE streams it in 1000h-byte pieces while it waits and holds a
sequence's last frame until the next is read, `vace:25d3`) and the music driver's interrupts delay frames and
retraces: (b) machine artifacts; the model has none. The frame times and fades of the three fast runs are the
fixture `tests/fixtures-private/pod/program-v1.10/vace_dosbox.json` (times only). The capture's audio track (sound on,
FINAL, 100,000 cycles) starts 16 ms before frame 0's picture: the song starts with the first frame (op 9 comes just
before it in both files); INTRO was not captured with sound. The recipe is `tools/scripts/pod_vace_capture.py` (run,
fit, fixture).

## 7. What is left

- EGA / Tandy (driver entry 62's remap of each sequence's first frame, the EGA.DRV / TGA.DRV decoders) (presentation, s193): the
  Client uses VGA.
- Op 12's purpose (presentation, s193) (it does nothing in VACE 1.1).
- The authoring parts of VACE (script compiler, LBM grabber: "Error in script file", "Bitmap grab compression
  error") are not used by PoD and not read.
