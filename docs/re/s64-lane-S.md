# s64 lane S: sound driver entries, picture loading, tile and wall-set loaders

Statuses: `exec` (oracle + test compare the routine's own output), `exec (caller)` (run inside a root, untrapped,
its output part of what is compared), `left`, `N candidate`.

## 1. Routines

| Routine | Status | Oracle / test | Note |
|---|---|---|---|
| START 0x8BBC sound command | exec | `por_sound_oracle.py --commands` / `SoundCommandProgramTests` | every command word (0, 1, 255, 2..21) in modes 0 / 1 / 2, auto-stop on and inside brackets; port writes, ticks, gate, tune, timer state per call match `PcSoundPlayer.Command` |
| START 0x8AE0 sound time | exec (caller) | same | run inside the delay with INT 21h 2Ch served; its value fixes the delay length, compared as ticks. Quirk, see 3.1 |
| START 0x8B4C sound delay | exec (caller) | same | delay(10) = until the read after the second BIOS tick (26 ticks from a fresh chain count); matches the player's two-chain auto-stop |
| START 0x9E91 timer uninstall (CS:13B1) | exec (caller) | same | port writes 40:FF 40:FF, 61 & FC, C0 9F/BF/DF/FF compared; `PcSoundPlayer` now writes them (fixed, 2) |
| START 0xA2FA output gate (CS:181A) | exec (caller) | same | commands 0 / 1; the gate state and the muted ticks compared (`PcSoundDriver.OutputOn`) |
| START 0x8C5B sound suspend (CS:017B) | exec | same | start-up and between commands; new `PcSoundPlayer.Suspend` (2). Not inside a bracket: see 3.2 |
| START 0x8C85 set auto-stop (CS:01A5) | exec | same | brackets 0 … 1/10/100/300 and the start-up's 0 → 100 uninstall; `BeginResident` / `EndResident` / new `StartUp` |
| START 0x4751 picture block read | exec | `por_picture_oracle.py` "blocks" / `PictureLoadProgramTests` | all 1843 reads: every picture block of the copy (612 blocks × colour/flag 0/0, 13/1, k/1) and a missing block per file; header, planes and mask equal to `DaxPicture.Decode` |
| START 0x48E5 picture decode | exec (caller), EGA | same | the EGA branch (DS:4A1E = 1) compared. The CGA (0) and Tandy (2) branches: left (the engine draws EGA indices only; nothing to compare with) |
| START 0x4640 see-through mask byte | exec (caller) | same | every read with flag 1, colours 13 and 0..15 |
| START 0x46BB CGA map nibble | left | — | runs only in the CGA branch of 0x48E5 (and the CGA rectangle fill); the engine has no CGA output to compare with |
| START 0x470F video mode set | N candidate | — | BIOS INT 10h mode set (keeps the old mode in DS:4A1C); no picture code (s60 lane V). The Client sets up its own window; nothing of the game's state or pixels |
| START 0x473F video mode restore | N candidate | trapped by `por_picture_oracle.py` | as 0x470F (the mode START was entered with); first call of the fatal path, where the oracle ends the run |
| START 0x6BD5 picture memory free | N candidate | runs untrapped in "blocks" | memory release: frees mask then record and nils the slot pointer (sizes logged in the fixture, not compared). The nil slot after a missing block is compared |
| GAME.OVR 0x2F6FF wall-set loader | exec | "walls" / `PictureLoadProgramTests` | 146 calls on one machine per disk (every WALLDEF record into slots 1..3, slots 0 / 4, a missing record): wall buffer, symbol blocks 1..3 and the fatal cases equal `PorViewArt.LoadWallSet` |
| GAME.OVR 0x32270 8X8D tile-block loader | exec | "tiles" / same | every picture block of 8X8D1..8 into symbol blocks 0..4, missing blocks (fatal) and blocks 5 / 7 / 255 (refused, nothing read); tiles equal `PorViewArt.Tiles` |

Also run and compared, not on the lane's list: START 0x6ACE (picture record allocation: header sizes and mask
presence compared), START 0x9E5C (timer install, its port writes now compared), the tune programmers 0xA222 / 0xA28E
and the tick (already exec).

## 2. Oracles: ledger entries

**`por_sound_oracle.py --commands`** (fixture `sound_commands.json`, 400 cases, 3385 operations, 51845 ticks).
- Roots (`e.call`): S:8BBC, S:8C5B, S:8C85, and the timer interrupt S:9ECA (resident ticks, as before).
- Traps: none stubbed. Hooked without stubbing: S:8B4C entry (marks a delay's first clock read). Served: INT 21h
  35h / 25h (the INT 8 vector), INT 21h 2Ch (DOS time from the BIOS tick count; before each read of a delay but its
  first, one timer interrupt is injected), the chained BIOS handler (an IRET at the sentinel that counts BIOS ticks).
- Untrapped inside: S:8AE0, S:8B4C, S:9E5C, S:9E91, S:A2FA, S:A222, S:A28E, the tick helpers, TP GetTime (0A32:00A2)
  and the long multiply (0AF8:0A5B).
- Compared (direct credit): S:8BBC, S:8C5B, S:8C85, S:8AE0, S:8B4C, S:9E91, S:A2FA (port writes, ticks, gate, tune,
  installed state per operation).

**`por_picture_oracle.py`** (fixture `picture_load.json`: 1843 block reads, 76 tile loads, 146 wall-set calls, 20 fatal).
- Roots: S:4751, O:32270, O:2F6FF.
- Traps: S:8736 (DAX read 0802:0716, served from the game copy, N by design), S:B1BF / S:B1D4 (GetMem / FreeMem,
  arena; frees logged), S:8A94 (key flush 0899:0104, logged), S:473F (0464:00FF: logged as fatal, the run ends).
- Untrapped inside: S:48E5, S:4640, S:6ACE, S:6BD5, TP Move / FillChar / string helpers, the set tests.
- Compared (direct credit): S:4751, S:48E5 (EGA), S:4640, O:32270, O:2F6FF; S:6ACE through the header.

## 3. Differences found

Fixed:
1. `PcSoundPlayer` (src/GoldBox.Core/Sound/PcSoundPlayer.cs, `Install` / `Uninstall`): the timer install's port
   writes (43:B6, 40:divisor lo / hi) and the uninstall's 40:FF 40:FF were missing; now written (the 43h byte resets
   the speaker latch order, as `Control()` did; port 40h is ignored by the synths). `Tap` sees every write.
2. New `PcSoundPlayer.Suspend` (CS:017B) and `StartUp` (START 0x45B2 + OVR 0xEA29). Not wired into the Client: on a
   fresh player they only write silence (the Client builds a new player at start and on Ctrl-S on).
3. Spec: the timer uninstall is CS:13B1 (START 0x9E91), not CS:1391 (`sound.md` §2.1 and three comments).

No difference in the picture, tile or wall-set loaders.

### 3.1 Noted: the sound time drops the high word of minutes × 6000 (original quirk, not ported)
START 0x8AE0 computes h·360000 + (m·6000 mod 65536) + s·100 + hundredths. Across the minutes where m·6000 wraps
(10→11, 21→22, 32→33, 43→44, 54→55) and across an hour, the value jumps, so a sound delay running then ends after
one BIOS tick instead of two (about 55 ms shorter), a few times an hour. The engine has no time of day and always
waits two; the 3 cases where this hit are flagged in the fixture and checked to be short in the program.

### 3.2 Noted: a sound suspend inside an auto-stop bracket hangs the program
Suspend installs the timer again while the bracket's install is active, so the saved INT 8 vector becomes the
driver's own; the uninstalls then leave the timer chaining to itself (endless loop at the next tick). Only Ctrl-S
turning sound on (0x89E9) calls it during play; whether a key read happens inside a bracket was not checked. The
oracle keeps suspends outside brackets; the engine's `Suspend` there does not hang.

## 4. Questions for the user (decided s65)

Question 1 and 3.2 were decided with lane T's clock question (user, s65): the slip is not followed and the
suspend-in-a-bracket hang is not followed, both original bugs fixed (`original-bugs.md`).

1. Sound time quirk (3.1): keep the engine's fixed two-tick delay (inaudible difference), or model the program's
   clock? Suggested: keep.
2. Not compared: the wall-set cache DS:6AAE + 4·slot that 0x2F6FF writes (first slot (id, slot), the other slots
   of a multi-block record (−1, −1), a one-block id 10 stored as 0). The engine keeps `WallBuffer.SetIds` (the id on
   every filled slot); the game Save / Load path that reads the cache is outside this lane.
