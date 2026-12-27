# Sound and music (Pool of Radiance; Curse of the Azure Bonds section 6, its Amiga version section 8; Secret of the Silver Blades section 9, its Amiga version section 10; Pools of Darkness section 11)

Status: DOS v1.3 read in the program, checked under emulation and in DOSBox-X; Amiga v1.0 music and effect players
decoded, checked under emulation and in FS-UAE. Marks:
**P** read in the program, **E** checked by running the program's own routines under emulation
(`tools/scripts/por_sound_oracle.py`, unicorn), **D** checked against DOSBox-X, `[?]` not settled. Addresses:
START = offset in the EXEPACK-expanded `START.EXE` load image (segment 0 = offset 0); `CS:xxxx` = offset in the
sound driver's code segment (v1.3: segment 0x08AE, image 0x8AE0); OVR = `GAME.OVR` file offset; DS = data segment.
The talonius source reconstruction (prior-art.md section 3d) was used as a map only; every fact below was read in v1.3.

## 1. What PoR DOS plays

- **Devices** (P): the second line of `POOL.CFG` (written by the installer) picks the sound: `T` Tandy SN76489
  (sound mode 0), `P` PC speaker (mode 1), anything else off (mode 2). The mode byte is DS:5372; DS:5373 keeps the
  configured mode while sound is toggled off. No AdLib, no Sound Blaster, no music: PoR DOS plays **short sound
  effects only**, synthesised by its own timer-driven sequencer in START.EXE. There are no sound files; the data is
  in the program.
- **Ctrl-S** toggles sound (the key reader: mode → 2 with the stop command; back to the saved mode). Leaving the
  game sends the stop command (START 0x8990). The toggle happens on GetKey's first read, before any extra bytes drain
  from the buffer. The Client uses the same ordering when it reads game keys.

## 2. The driver (START.EXE, one unit; P, E)

### 2.1 Entry points

| CS | What |
|---|---|
| 0x0000 | Sound time (START 0x8AE0): DOS Get Time (INT 21h 2Ch) as centiseconds since midnight |
| 0x006C | Sound delay(cs) (START 0x8B4C): busy-waits until the sound time reaches start + cs (a clock that goes back ends it) |
| 0x00DC | **Sound command(cmd)** (START 0x8BBC): nothing when the mode is 2. With auto-stop on (DS:5374 ≠ 0) it installs the timer first. cmd 0: silence both devices and close the output gate; 1: open the gate; 255: silence both devices; else tune **cmd − 1** on the configured device (mode 1 → speaker programmer, mode 0 → Tandy programmer). With auto-stop on it then waits **sound delay(10)**, silences both devices and uninstalls the timer |
| 0x017B | Sound suspend (START 0x8C5B): keep the mode in DS:5373; unless off, install, silence, uninstall |
| 0x01A5 | **Set auto-stop(n)** (START 0x8C85): unless off: n > 0 and auto-stop was 0 → uninstall the timer; n = 0 → install it (it stays resident); DS:5374 = n |
| 0x01D7 | Driver data starts (below) |
| 0x137C | Timer install (START 0x9E5C): INT 8 vector to CS:13EA, PIT channel 0 divisor **5041** (0x13B1). The control byte written first (0xB6) selects channel 2; the divisor goes to port 40h, so channel 0 keeps the BIOS's lo/hi mode |
| 0x13B1 | Timer uninstall (START 0x9E91): old INT 8 back, channel 0 divisor 65535, port 61h bits 0–1 cleared, all four SN76489 attenuators to 15 (port writes 40:FF, 40:FF, 61 & FC, C0 9F / BF / DF / FF; the install's are 43:B6, 40: divisor low / high; both compared by `SoundCommandProgramTests`) |
| 0x13EA | **Timer interrupt**: (an exit countdown, 0 in PoR); unless busy, tick the speaker voices then the Tandy voices; then the BIOS-chain count (CS:01D7, starts at 13): when it reaches 0 it is set to **13** and the BIOS handler runs (which sends its own EOI), else EOI |
| 0x1477 | Speaker tick |
| 0x14EC | Tandy tick |
| 0x157A | Voice step |
| 0x160B | Stream interpreter |
| 0x1742 / 0x17AE | Start a tune on the speaker / Tandy (START 0xA222 / 0xA28E) (argument: tune id) |
| 0x181A | Output gate (START 0xA2FA; byte CS:020D, 1 at start) |

Linear START addresses are CS + 0x8AE0: CS:0000 = START 0x8AE0, 006C = 0x8B4C, 00DC = 0x8BBC, 017B =
0x8C5B, 01A5 = 0x8C85, 13B1 = 0x9E91, 181A = 0xA2FA (commands 0 / 1 set the gate). The command 0x8BBC waits a fixed
sound delay(10) whatever the auto-stop value. The auto-stop callers, each bracketed in Core: the cast flight 0x27E08 /
0x27E56 and Hold Person 0x286F5 / 0x2874E (`FightSpells`), START 0x2BB1 / 0x2D07 (`CombatPlayer`), the bodies 0x31554
/ 0x317D6 (`CombatMap`), the missile 0x15011 / 0x15069 (`Fight.MissileFlight`); the start-up 0xEA37 sets 100 (on).
Suspend is called by Ctrl-S (0x89E9) and the start-up.

- **Run under emulation**: `por_sound_oracle.py --commands` runs the command, suspend, set auto-stop and the delay
  on a served DOS clock; `PcSoundPlayer` matches port write for port write (`SoundCommandProgramTests`; fixture
  `sound_commands.json`, 400 cases, 3385 operations, 51845 ticks: every command word 0, 1, 255, 2..21 in modes 0 / 1 / 2,
  auto-stop on and inside brackets 0 … 1 / 10 / 100 / 300, the start-up's 0 → 100; nothing stubbed, the delay's entry
  S:8B4C hooked to mark its first clock read; the 3 cases the minute slip below hits are flagged and checked short). The sound
  time keeps only the low word of minutes × 6000, so a delay across minute 11, 22, 33, 44, 55 or an hour ends after
  one BIOS tick, about 55 ms short (not followed: the engine always waits two; `original-bugs.md` "The clock's minute
  slip"). A suspend inside an auto-stop bracket installs the timer over the bracket's install, so the saved INT 8
  vector becomes the driver's own and the uninstalls leave the timer chaining to itself: the program hangs at the
  next tick. Only Ctrl-S turning sound on (0x89E9) calls the suspend in play (not followed: `original-bugs.md` "Sound
  suspend hang").
- **Tick rate**: 1,193,182 / 5041 = **236.69 Hz** (4.22 ms). 13 × 5041 = 65,533 ≈ 65,536, so chaining the BIOS
  every 13th tick keeps the DOS clock at its 18.2 Hz. The voices advance only inside this interrupt.
- Start-up (OVR 0xEA29): auto-stop = 0, then **set auto-stop(100)**, so auto-stop is **on** by default; the
  configured mode is kept by sound suspend (START 0x45B2).

### 2.2 Data (CS:01D7 – CS:137B, read by the importer; section 4)

| CS | What |
|---|---|
| 0x01D7 | BIOS-chain count (byte, 13) |
| 0x01FF | Current tune (word; 0 = silent: both ticks then only clear the speaker gate / mute the Tandy) |
| 0x0201–0x0207 | Stream interpreter state: running voice, device voice base, device note table, the one-level call return |
| 0x020D | Output gate |
| 0x022D | Speaker voice blocks, 4 × 0x30 (four spare blocks follow, unused) |
| 0x03AD | Speaker note table: 12 PIT divisors, the lowest octave from C (≈ 32.7 Hz) |
| 0x03C5 | The speaker voice that drives the speaker this tick |
| 0x03C7 | Tandy voice blocks, 4 × 0x30 (four spare blocks follow) |
| 0x0547 | Tandy note table: 12 SN76489 periods shifted left 6, the lowest octave from A |
| 0x055F | Song table A (speaker): 21 rows (tunes 0–20) × 4 stream offsets, voice 0–3; 0 = leave that voice alone |
| 0x05A7 | Song table B (Tandy), same shape |
| after | LFO waveforms (a 256-sample sine, a zero run, a constant run, a 512-byte noise table), then the tune streams and envelopes |

**Voice block** (words): +0 duration (ticks to the next stream step; 0 = idle), +2 stream offset (0 = ended),
+4 period, +6 period slide (added every tick), +8 output period (period + LFO; what the device gets), +0A level,
+0C level slide, +0E tempo (low byte > 1 multiplies note durations), +10 (unused), +12 transpose (added to a note's
pitch), +14 gate length (when it runs out the envelope jumps to its 5th segment), +16 envelope base, +18 envelope
position, +1A envelope wait, +1C LFO table, +1E LFO phase, +20 LFO rate, +22 LFO depth (signed), +24 LFO wrap,
+26/+28 loop counters, +2A..+2F unused.

### 2.3 How a tick works

- **Start a tune** (CS:1742/17AE): current tune = id; for each voice whose row entry is non-zero: clear the block,
  stream = the entry, duration = 1 (it steps on the next tick).
- **Voice step** (each voice with duration ≠ 0): level += level slide; period += period slide; phase = phase + rate
  (when the sum is 0 the LFO is skipped: no offset, phase not stored), minus wrap once when ≥ wrap (unsigned); the
  sample at table + (phase sar 4) times depth (signed 8 × 16 bits) gives an offset = the product's high word; output
  period = period + offset. Gate length − 1 when set; at 0 the envelope restarts at its 5th segment (position 0x10,
  wait 1). Duration − 1; at 0 the stream runs. Then envelope wait − 1 when set; at 0 the envelope advances: each
  segment is (value, ticks); ticks = 0FFFFh means "level = value" (value 0 also stops the level slide) and the next
  segment follows at once; otherwise level slide = value and wait = ticks.
- **Stream bytes**: 0FAh reset the voice (all fields but duration, stream, tempo, gate length, loop counters);
  0FBh return from the one-level call; 0FCh w call; 0FDh w continue on voice block w of the same device, reset
  (the rest of the stream writes that block; the stream pointer still goes back to the first voice); 0FEh f w loop:
  jump to w when the word at +f is 0 or decrements to non-zero (a counter of 0 loops for ever); 0FFh f w store word w
  at +f, and f = 0 (duration) yields; a duration of 0 ends the stream. Bytes < 0FAh are **note records** of 3 bytes:
  voice index in bits 5–7 of the first, last-record flag (bit 7) and pitch (0–126, 127 = rest) in the second, the
  duration in the third. Records run until one has the last flag. The duration (× tempo when tempo > 1) goes to the
  running voice; only a record for voice index 0 sets a pitch: that voice gets duration and gate length, envelope
  restarted, and period = note table[(pitch + transpose) mod 12] >> octave (the shift count masked to 5 bits).
- **Speaker output**: the first voice that, after its step, has a level and a duration drives PIT channel 2: its
  output period is written to port 42h (low, high) and port 61h bits 0–1 = level AND 3 (both set = the timer's
  square wave reaches the speaker). No such voice, or gate closed, or tune 0: bits 0–1 cleared.
- **Tandy output**: every tick, all four voices: tone 0–2 get the period (output period >> 6, 10 bits: latch byte with
  the low 4 bits, then the high 6) and the attenuation (top 4 bits of 0FFFFh − level); voice 3 is the noise channel
  (latch 0E0h with the low 4 bits of its period byte as noise control, no second byte). Tune 0 or gate closed: all
  four attenuators to 15.
- Both ticks run on every interrupt whatever the device: in speaker mode the Tandy voices are idle and only muted
  values reach port C0h (nothing listens there on a PC).

### 2.4 Commands, cues and what triggers them (P)

The program never passes tune ids itself: it pushes a word of the **cue table DS:2612** (16 words: 255, 0, 1, 2, 3,
4, …, 14) and calls sound command, which plays tune = word − 1. All callers (exhaustive search of START and GAME.OVR
for far calls to CS:00DC, CS:01A5, CS:017B):

| Cue (DS) | Word | Tune | Played by | Auto-stop |
|---|---|---|---|---|
| 2612 | 255 | stop | leave the game (START 0x8999), Ctrl-S off (0x8A0B) | — |
| 2618 | 2 | 1 | a spell cast in a fight, spell id other than 47 / 51 (OVR 0x27E2E, the cast's flight to the target; a wand's Fireball is id 64, so it plays this); Hold Person, once per further target (0x286FA) | off (resident) |
| 261A | 3 | 2 | a creature's name shown with damage, in a fight (START 0x2C14, the name animation; only when DS:49F3 = 5) | off |
| 261C | 4 | 3 | a creature's name shown with an effect (START 0x2C09) | off |
| 261E | 5 | 4 | the body routine OVR 0x3154B (combat-map.md "Bodies"): in a fight (DS:49F3 = 5) as the body is placed (0x31744), else at once (0x31560) | off |
| 2620 | 6 | 5 | a missile leaves (OVR 0x15016, before the flight animation) | off |
| 2622 | 7 | 6 | **impact**: a melee/missile hit (OVR 0x13EF1, per hit), an attack on a helpless defender (0x13C54); the **bump** of a refused step or failed door (0x176FE) | on |
| 2624 | 8 | 7 | Lightning Bolt (spell 51) cast in a fight (0x27E23) | off |
| 2626 | 9 | 8 | **miss**: an attack with no hit (0x13F6F) | on |
| 2628 | 10 | 9 | **step**: the move one square ahead (0x16E09, start of the move routine 0x16E06); turning left / right (0x171DB / 0x17220; turning around plays nothing); after a command, when the redraw finds x or y changed (area loop 0x4215); a creature's step on the combat map (0x1306D); ECL CALL $BA03 with $03DE = 8 (0x3ACE) | on |
| 262A | 11 | 10 | Fireball (spell 47) cast in a fight (0x27E14); ECL CALL $BA03 with $03DE = 10 (0x3ADE) | off / on |
| 262C | 12 | 11 | a missile arrives (0x1505C, after the flight) | off |
| 2614, 2616, 262E, 2630 | 0, 1, 13, 14 | gate off, gate on, 12, 13 | nothing (no caller) | |

- Tunes 12–20 are never played by PoR (12 and 13 are in the cue table but unused; 14–20 have no cue). The driver is
  shared with Curse (section 6, same driver and data) and SotSB (section 9.2, the same driver, 13 tunes); **not with
  PoD** (read s173, v1.10): no file of PoD holds its code (no PIT channel 0 reprogramming, no B6h set-up of channel 2
  with the timer, no Tandy C0h writes in `GAME.EXE` / `GAME.OVR`); `GAME.EXE`'s only speaker code is Turbo Pascal's CRT
  `Sound` / `NoSound` (root:76D7 / root:7704), and PoD's sound goes through loadable drivers instead: The Audio
  Solution's digitized-sound drivers (`ADLIB.COM`, `IBMSND.COM`, `SBLASTER.COM`, `TANEXTX.COM`, `TANSLTL.COM`, the
  setup copies one to `SND.COM`) and the music driver `SOUND.COM` with `MUSIC.DAX` / `.SMS` songs (its reading belongs
  to PoD's port).
- **Resident (auto-stop off) brackets** (P): set auto-stop(0) … set auto-stop(10) around the fight animations: the
  name animation (START 0x2BB1 / 0x2D07, only in a fight), a missile's flight (OVR 0x15011 / 0x15069: cue 2620, the
  flight, cue 262C), a spell's flight (0x27E08 / 0x27E56), Hold Person's further targets (0x286F5 / 0x2874E) and the
  body routine (0x31554 / 0x317D6). Inside, a tune runs to its end or until set auto-stop(10)
  uninstalls the timer, which silences it. Some tunes outlast the animation (speaker tune 7 sounds 600 ticks, 2.5 s), so the
  animation's length is the sound's length.
- **Auto-stop on** (everything else, e.g. step, impact, miss, bump): install, start the tune, wait sound delay(10),
  silence, uninstall. The DOS clock moves only when the BIOS handler runs (every 13th driver tick), in steps of 5 or
  6 cs, so the wait ends at the **second** BIOS tick after the start: the tune sounds for (BIOS-chain count at the
  start + 13) driver ticks, 14–26 ticks = 59–110 ms. The count is not reset by install or uninstall: after an
  auto-stop sound it is 13 (so the next one gets 26 ticks), after a resident bracket it can be anything. The program
  also stops while it waits (the busy-wait), so every step, hit or miss takes that long.
- **D, exploring (DOSBox-X, PC speaker on, captured from its own null sink; save A in the Slums):** the intro and
  title are silent. A turn left or right: one 27.4 ms pulse (the step tune's first tick writes divisor 0, i.e. half a
  period of 18.2 Hz; the PIT takes the next divisors only at that half period's end, by when the tune is nearly
  over). A step forward: two such pulses, 275 ms apart (the move's cue, the redraw, the area loop's cue). Turning
  around: nothing. A bump: **106 ms** from the first rise to the final drop = 25 tick intervals, i.e. the 26 ticks
  of the model with the count at 13. Not modelled, by rule (b) (machine time): the onset delay after the key (the PIT applies the new
  channel-0 divisor when the running BIOS period ends, up to 55 ms; "Cast tunes in flight" below).
- **D, fights (DOSBox-X, PC speaker and Tandy, each recorded from DOSBox-X's own null sink with `parec`, the
  Client's from its own sink with `client_xvfb.sh audio`, same save and seed 12345; `fight_save.py` saves: a vampire
  MON4 23 with every member on Quick, and ADDNPC 94 + one goblin guard; the same runs as in combat-format.md /
  combat-menu.md):**
  - Heard: steps (a creature's step on the map), impact (hits), miss, the missile's tunes (darts), the body
    (CreatureDowned). Not heard: a spell's cast tune (no member cast under Quick; the cast runs below).
  - **Pitch and shape equal** on both devices: speaker step = one 27 ms pulse; miss ~1.19 kHz (half period 18–19
    samples at 44.1 kHz on both sides); impact ~80 ms rising 275 → 595 Hz; body 500 ms at 100–200 Hz plus its tail
    (~0.73 s in all, ending by itself inside the 0.9 s pause at speed 4); missile ~230 Hz (speaker) / ~3 kHz (Tandy).
    Tandy: step ~59 ms 150 → 230 Hz; miss ~105 ms noise; impact ~84 ms; body cut at the pause end (0.90–0.92 s).
  - The body tune starts with the downed picture (0.17 s after it in DOSBox-X: the picture's drawing time; section 3
    "Hooks"); the Tandy noise register restarts as the NCR 8496 does (section 3; a restart on every noise-control write,
    which the driver makes every tick, turns the misses into a 237 Hz buzz, FFT peak 475 Hz, where DOSBox-X plays
    noise); the Tandy body's bracket closes at once (section 3 "Client").
  - **Machine time, not changed**: DOSBox-X at 3000 cycles spends drawing time the Client does not: a creature's steps
    on the combat map come every ~220 ms (Client ~117 ms: the auto-stop wait alone), a dart's flight and so its tune
    last 0.36–0.50 s (Client 0.18–0.34 s; the moving icon's positions are drawn ~15–30 ms apart plus a ~0.15 s end),
    and a step → impact gap was ~0.05–0.1 s longer. Auto-stop lengths vary by a few ticks with the BIOS-chain count,
    which follows the real time spent in the brackets.
- **D, spell casts (DOSBox-X, PC speaker and Tandy, each from DOSBox-X's own null sink with `parec`; the Client's
  from its sink, same save and seed 12345):** save `fight_save.py BASE OUT 1C0B00040004000224 --hp 200 --char
  5:0x9B=12,0x73=12 --spells 5:15,51,47 --monpatch 4:0x32=250,0xB1=250,0x11B=250` (CLRMON; LOADMON 4, 4, icon 2: four
  orcs with 250 HP; Darkstar a level-12 magic-user with Magic Missile, Lightning Bolt and Fireball; the list's last
  entry is lit, so C, C, T casts Fireball in round 1, Lightning Bolt in round 2, Magic Missile in round 3); every
  other member Done / Quit (`fight_frames.py grab` rules `DARKSTAR\|.*CAST.*DONE=c`, `CHOOSE SPELL=c`, `AIM:=t`,
  `DELAY.*QUIT=q`, `QUICK.*DONE=d`); seeded as in dosbox-trace-method.md "Controlling the dice".
  - **With `AIM:=t` the cast tunes are not heard** on either device for any of the three casts: tune 1 (Magic
    Missile, cue 2618), 7 (Lightning Bolt, 2624) and 10 (Fireball, 262A) gave no sample above the noise floor between
    the target pick and the first damage line, in DOSBox-X as in the Client. Every one of these casts was aimed at
    Darkstar's own square (the aim cursor starts on the caster and `AIM:=t` took it at once: the damage lines name
    Darkstar, and a rerun's frames show the cursor box on him), so the flight did nothing (below).
  - **Cast tunes in flight (P, D).** The bracket (OVR 0x27E05 set auto-stop(0), the cue at 0x27E14 / 0x27E23 /
    0x27E2E, the moving icon 0x27E4D, 0x27E56 set auto-stop(10)) holds the moving icon START 0x25C9 with arguments
    (caster x, y, aim x, y, **4 frames, 30 ms**): the 4 is the sprite's frame count, not a step count; the flight
    draws every third of a square on the path, so it lasts with the distance (combat-menu.md "Moving icon"). With the
    aim on the caster's own square the path has one entry and the icon returns at once (START 0x2688: under 2 entries
    → 0x2B85, nothing drawn, no Delay), so set auto-stop(10) follows set auto-stop(0) within a few hundred
    instructions. The timer install (CS:137C) writes the control byte 0B6h, which selects **channel 2**, then the
    divisor to port 40h: channel 0 gets the new count without a new mode. An 8254 in the BIOS's mode 3 loads such a
    count at the end of the running half period (Intel's data sheet; not measured here); DOSBox-X
    (`src/hardware/timer.cpp`: `write_latch` sets `update_count` for counter 0 in mode 2 or 3 without a new control
    word, and `track_time` latches it at a half-period end in mode 3; how its IRQ 0 events then move was not read).
    Either way the driver's first tick comes at most one BIOS period (55 ms) after the install; an empty bracket is
    uninstalled long before it and the cue sounds nothing there.
    **D (DOSBox-X 3000 cycles, Tandy, recorded from its own null sink with `parec`; the cast save and driver above
    with `AIM:=n,sleep:0.6,t` so Next picks an orc first):** the cast tunes sound through the flight: Fireball
    388 ms, Lightning Bolt 378 ms, Magic Missile 394 ms, each running into the cast's first damage line; with the
    flight's Delay patched to 200 ms on a scratch copy (OVR 0x27E4B 1Eh → C8h; positions then 214 ms apart) Fireball
    1258 ms and Lightning Bolt 1274 ms, cut at the flight's end, and Magic Missile 812 ms, its own length (Tandy tune 1
    is silent after 192 ticks = 811 ms, oracle). A rerun with `AIM:=t` again gave three self-aimed casts, no cast
    tune, only the damage lines (below). In these runs the flight's positions came 43 ms apart (30 ms Delay +
    drawing) after a ~200 ms view rebuild (ScrollView(…, 255), drawing time at 3000 cycles), so the Client's tune
    (162 ms for the same Fireball) is shorter by the machine's drawing time (machine time, user decision s40). The
    first tick's delay after the install (up to 55 ms, also the onset of every auto-stop sound, above) is the BIOS
    clock's phase when the program installs the timer: not modelled, rule (b) (the BIOS clock's phase is machine
    state, not the program's; it shifts a sound's start, never its length: the auto-stop wait counts the driver's own chained ticks).
  - **The leftover tune.** The uninstall (CS:13B1) mutes the ports and restores INT 8 but leaves the voice blocks: a
    tune started in an empty bracket runs on in the **next** bracket (the damage line's name animation, START 0x2BB1)
    from its first tick until that bracket's cue (0x2C14; tune 2's row restarts all four voices: Tandy table B rows
    1, 2, 7 and 10 all have four non-zero entries). DOSBox-X's first damage line after the self-aimed Fireball was
    224 ms against 200 ms for the others (one capture); after the self-aimed Lightning Bolt and Magic Missile it was
    202 / 200 ms. **Machine time, no change:** between the install (START 0x2BB1 → 0x8C85) and the cue (0x2C14) the
    program runs only 0x257E (the sprite's four frame copies, 0x2432) and, for a target off the map window, the
    combat map's check and scroll (GAME.OVR 0x30E54 / 0x310D0 / 0x31321 / 0x31349); their static call trees hold no
    Delay (START 0xA69C), PauseOnly, BIOS-tick read or interrupt call (the same scan finds the moving icon's two
    Delays at 0x2884 / 0x2B4A). So the program spends no time there of its own: the leftover tune sounds only when
    the driver's first tick (at most one BIOS period after the install) comes before the cue, which depends on the
    machine's drawing speed and the clock's phase. **D (DOSBox-X 3000 cycles, Tandy (NCR) through `[speaker]
    tandy=on`, `POOL.CFG` line 2 T, recorded with `parec` from its own null sink; the cast save with four Fireballs,
    `--spells 5:47,47,47,47`, driver `AIM:=t`):** four self-aimed Fireballs, 40 damage lines: 39 of 200 ± 1 ms, the
    first line of the fourth cast 224 ms: 16 ms of the Fireball tune at full level (4 ms ticks, spectral centroid
    ~2.6 kHz against the damage noise's ~4.4–5 kHz), a short gap, then the damage noise's usual ramp from 24 ms on.
    The other three first lines were 200 ms; with the same save, driver and machine a wait of the program's would
    lengthen every first line, not one in four (the call-tree scan follows direct calls only). The Client's cue
    follows the install at once (no machine time), so its lines are the 200 ms ones (user s40: machine time is not
    copied); the BIOS phase is not modelled.
    **Client**: `ISoundSink.EmptyResident(cue)`: a cast aimed at its own square (`FlightAnimation.DrawsNothing`)
    makes no flight call and an empty bracket: the Client installs, starts the tune and uninstalls under one lock (no
    buffer rendered between), so nothing sounds there and the driver keeps the tune for the next bracket, as the
    program does; a bracket still deferred is cut, as the uninstall does. Measured (Client on Xvfb, Tandy, same
    driver): every damage line of the self-aimed Fireball is 200–202 ms, as DOSBox-X's 200 ms ones (the leftover tune
    gets no time: the Client's cue follows its install at once). Under Amiga sound the effect plays as any cue does.
    Tests `MovingIconCallerTests.A_cast_aimed_*`, `SoundTests.An_empty_bracket_leaves_its_tune_for_the_next_bracket`.
  - **Every damage line in the fight sounds tune 2** (START 0x2B8B, cue 261A): speaker: a 27.5 ms pulse (divisor 0),
    then half periods of 1.5–2.3 ms (≈ 220–330 Hz) and a closing run of 0.4–0.5 ms halves (≈ 1.1 kHz), 147.9 ms
    from the first edge to the last, equal edge for edge (to 0.1 ms) in DOSBox-X and in the Client; Tandy: white
    noise (E4) 199.5–201.5 ms in DOSBox-X, 199.5–213.5 ms in the Client (the bracket closes after the text and the
    frames: drawing time). Fireball: 9 damage lines (four orcs and the party members in the radius, Darkstar
    included) = 9 tune-2 sounds on both sides, 2.6–2.8 s apart; Lightning Bolt and Magic Missile one each.
  - Not seen: tune 3 (an effect line, cue 261C) in these casts; the FS-UAE Sleep cast (section 5.6) shows its Amiga
    counterpart. The speaker impacts that follow (orc hits, tune 6 with auto-stop) were 59 ms in the Client against
    64 ms in DOSBox-X and 84 / 93 ms (machine time, user decision s40: not modelled).
  - Seen in the same capture, not sound: after Darkstar's own Fireball damage the Client typed the caster's
    lost-spell line, which DOSBox-X did not show: the menu's 0x9B21 clears +0 before casting a begun spell
    (spells-effects.md "Non-weapon damage"); and the Client's audio once repeated ~25 ms of a tune (two Fireball
    damage sounds 162/176 ms with a repeated tail): settled by rule (b) as a capture artefact (a buffer submitted
    twice by the capture; never seen again in any later capture, nothing in the program or the engine repeats audio).
- Tune lengths (speaker / Tandy, driver ticks until silent, from the emulated driver): step 9: 8 / 16; impact 6:
  65 / 20; miss 8: 9 / 60; bump = impact. With auto-stop the impact and miss sounds are cut to 14–26 ticks.

## 3. Engine model (GoldBox.Core `Sound/`)

- `PcSoundDriver` is our implementation of section 2.2–2.3 on a 64 KB copy of the driver segment holding the imported data;
  it writes the same bytes to the same ports as v1.3 on every tick for tunes 0–20 on both devices (E,
  `SoundDriverProgramTests`: 600 ticks each, hashed per 25 ticks against the oracle; also a tune started over a
  running one; the timer interrupt's tick helpers START 0x9F57, 0x9FCC, 0xA05A and 0xA0EB run inside those ticks and
  their port writes are what the test compares). Tandy tune 18 is not checked: its stream makes the driver read its
  own code bytes, which the module does not hold; PoR never plays it.
- Output: PC speaker = PIT channel 2 in mode 3 (square wave at 1,193,182 / divisor Hz; divisor 0 = 65,536) gated by
  port 61h: bits 0 and 1 set = the wave, bit 1 alone = speaker held high, else low; a DC-blocking filter follows
  (the speaker's analogue response is not modelled, rule (b): an analogue artifact of each machine; the engine
  outputs DOSBox-X's square wave, the reference emulator's). Tandy = SN76489 at 3,579,545 Hz (tone = clock / 32 /
  period), 2 dB per attenuation step. A tone period of 0 counts as 1024 (s173: MAME's sn76496.cpp, "all the TI-made
  PSG chips act as if the frequency was set to 0x400 if 0 is written", and DOSBox-X's copy for its SN76496 and NCR8496
  alike); the driver does write it: 16 single ticks of PoR's tunes 1, 3, 4, 5, 7, 11, 13, 17, 19 hold a sounding tone
  channel at period 0, 10 ticks of tune 7 at period 1 (`TandyPeriodTests`). The engine used to hold period 0 or 1 at a
  constant level; it now plays 0 as 1024 and lets 1 toggle every step (a 112 kHz square, averaged to nothing by the
  box filter; DOSBox-X's point sampling aliases it: rule (b), machine artifact). Noise: the Tandy 1000's NCR 8496 as DOSBox-X has it (MAME's NCR8496 model,
  which DOSBox-X uses on every machine but the PCjr): a 16-bit register (feedback into bit 15, start 0x8000), white
  noise from bits 1 and 5 with the second inverted, output bit 0; a write of the noise control restarts it only when
  the white/periodic bit changes (the TI part restarts on every write, which with the driver's write every tick would
  repeat the noise each 4.22 ms); data bytes for the noise register are ignored (`TandyNoiseTests`).

**SN76496**: MAME's sn76496.cpp (the code DOSBox-X uses; `tandy_sound.cpp` picks its `sn76496_device` for
machine=pcjr and its `ncr8496_device` for every other machine) models three variants that matter here:

| | NCR 8496 (Tandy 1000 EX / HX / TX) | SN76496 (first Tandy 1000 models, PCjr) | PSSJ-3 (Tandy 1000 SL / TL / RL) |
|---|---|---|---|
| shift register | 16 bits, feedback into bit 15 (0x8000) | 17 bits, feedback into bit 16 (0x10000) | as NCR |
| white-noise taps | bits 1 and 5, the second inverted (XNOR) | bits 2 and 3 (XOR) | bits 1 and 5, plain XOR |
| reset on a noise-control write | only when the white/periodic bit changes | **every write** | as NCR |
| output | inverted | not inverted | not inverted |

(Which models carry which chip: VGMPF "Tandy 1000" / "NCR 8496": the first models used the SN76496, the NCR 8496
from the EX on, the PSSJ-3 from the SL on.) The tone channels are the same on all three. PoR's driver writes the
noise control on every tick (section 2.3), and Tandy tunes 2, 4, 6, 8, 9, 10, 12–16 and 18 use the noise channel (the
oracle: 2 damage E4, 4 body E7, 6 impact E7, 8 miss E4, 9 step E6, 10 Fireball E7). On the SN76496 every one of those
writes restarts the register at 0x10000, whose 1 needs 16 shifts to reach the output: at N/512 (E4, 6,991 shifts/s,
29.5 per 4.22 ms tick) each tick plays ~16 shifts of 0 and then the same ~13 pseudo-random bits, i.e. a buzz with
the tick's 236.7 Hz period; at N/2048 (E6, 7.4 shifts per tick) the output never leaves 0: the step is silent but
for the clicks of the attenuator. **D (DOSBox-X machine=pcjr, `POOL.CFG` lines 1 and 2 = T; PoR runs, the picture
is garbled by the PCjr's video but the sound is PoR's Tandy mode):** turns and steps gave 2–4 ms clicks only; misses
104–106 ms with an FFT peak at 473 Hz (the buzz's second harmonic; the NCR machine plays white noise there,
105.8 ms); the missile tunes (tone channels) as on the NCR. This is the "237 Hz buzz" of a register reset on every
write (section 2.4 "D, fights"): what an early Tandy 1000 or a PCjr plays. Core: `Sn76489Synth(rate, TandyChip.Sn76496)` /
`PcSoundPlayer(…, chip)` / `PorSound.Player(device, rate, chip)` (`TandyNoiseTests`: the SN76496 repeats every tick,
correlation > 0.8; at E6 its output is constant). The default stays the NCR 8496 (what DOSBox-X's Tandy machine
plays). **Offered (user, s42):** the Client's sound choice "TANDY (EARLY)" (`--sound tandy-early`, also `pcjr`;
settings word `tandy-early`), between TANDY and AMIGA on the controls screen's SOUND row: a choice of machine the game
supported, not a QoL change.

- The auto-stop model: cue → start the tune, run (BIOS-chain count + 13) ticks, silence; in a resident bracket the
  tune runs until the bracket closes (`PcSoundPlayer`). Rendered, a step is one 27.4 ms pulse and a bump 104–108 ms,
  as in DOSBox-X (`SoundRenderTests`).
- **Hooks** (Core `ISoundSink`, called where the program calls the sound unit): the explore loop (`AreaLoop.Sound`:
  the move, turns left/right, the area loop's check after the redraw), the bump (`IAreaUi.Bump`), ECL CALL $BA03 (the
  Client's host), the fight (`FightState.Sound`: impact per hit and on a helpless defender, miss, a creature's step,
  the body routine, a missile's flight, a spell's flight with its own cue for spells 47 and 51, Hold Person's further
  targets, the second missile flight 0x1417E of a weapon of type 0x2F with its own bracket and cues).
  The name animation (START 0x2B8B, 10 callers in GAME.OVR: damage and effect messages) is hooked in the Client's
  fight display (`CombatChooser.ShowHit`): in a fight it opens the resident bracket (0x2BB1), scrolls, cues 261A
  (damage, tune 2) or 261C (effect, tune 3) just before the text (0x2C09 / 0x2C14), and closes the bracket after the
  picture's frames (0x2D07), before the damage line's pause (`SoundSettingTests`). Out of a fight 0x2B8B plays nothing.
  Outside a fight (s173, read: 0x3154B's only out-of-fight entry is 0xECB3's end, the status changes; the hit 0x12AF4
  and turn undead run in a fight, and non-weapon damage 0x2C44A calls it only in a fight): the body routine's branch
  0x31560 plays tune 5 (DS:261E) and pauses. Hooked in `OutsideEffectMessages` (`EffectEvent.StatusDone` with the
  creature out of play): exploring, the camp and its rest, and (s173) the Items page's Ready, whose item handler
  0x2AEEA can reach 0xECB3 (handler 32; `TradeContext.Cue`, `ItemsPageCommandTests`).
- **Client**: `--sound speaker|tandy|amiga|off` (settings `Sound`, default speaker), also selectable on the SOUND
  row in Controls. Ctrl-S mutes or restores the configured device for the session. With Amiga selected, the
  Client uses the module's sampled effects if available and falls back to the PC speaker otherwise. Output is
  44.1 kHz stereo (the DOS devices on both sides, SotSB's CMS title music as the driver places its channels, section
  9.6, the Amiga's channels as on the machine, section 5.6). The logic
  thread waits out a DOS auto-stop sound while the UI thread services the stream (timing: "ECL sound in a load's
  vector 4" below). A resident bracket's length is the program's animation. The missile, spell and Hold Person
  flights are drawn inside it (`FightState.Flight`, combat-menu.md "Moving icon"), so their tune sounds for the
  flight; the downed picture too: the Client's CreatureDowned display opens the bracket, cues the body once the
  picture is drawn, waits the pause and closes it (OVR 0x31554 / 0x31744 / 0x317D6; `FightState.FrontEndPlaysDowned`,
  the map removal then cues nothing; a drop the Client does not draw, e.g. turn undead's destroyed, still cues at the
  removal). A bracket that stayed open while the Client drew (15 ms or more) closes at once, which silences the tune
  as the timer uninstall does (DOSBox-X, Tandy body: cut at 0.9 s); one opened and closed with nothing drawn between
  stays open until its tune ends by itself or the next sound call.
- **ECL sound in a load's vector 4 (D).** A scratch save (save A with vector 4 = SAVE 8 → $03DE, CALL $BA03,
  SAVE 10 → $03DE, CALL $BA03, EXIT; the other vectors EXIT) loaded at the party menu (L, B) on both sides.
  DOSBox-X (3000 cycles, PC speaker on, SDL's dummy audio driver, so nothing reaches any sink; the mixer's own WAV
  capture, F12+W): the step tune 9 as one 27.46 ms pulse, then tune 10 (0x3ADE) 109.85 ms after the first rise
  (the step's auto-stop: 26 ticks, the count at 13): a 27.46 ms pulse, then 10.7 / 12.2 / 10.6 ms pulses with 11.9 /
  12.3 / 11.1 ms gaps, 96.3 ms first rise to last fall. The Client (`client_xvfb.sh audio` on its null sink, PC speaker) gives the same pulses to 0.05 ms. Its timing:
  while the logic thread waits on an auto-stop cue, `ClientAudio` renders only up to the sample where it ends
  (`PcSoundPlayer.Render(buffer, untilIdle)`) and holds the output there for up to one buffer (16 ms; the 60 Hz
  buffer is 735 samples) for the next sound call, which so starts on that sample, as the program's busy-wait in the
  sound command does. A call later than the hold starts at the next buffer (without the hold the second tune came
  116.67 ms after the first rise, 6.8 ms late). Measured (the same two cues from a step's vector 0, `fight_save.py
  … 09000801DE032D0203BA09000A01DE032D0203BA`, the Client on its null sink): step → tune 10 109.86 ms rise to rise, and
  the step and area-check cues after it 109.84 ms apart. The very first pair after start-up came 128.5 ms apart (the
  logic thread late, start-up JIT). Test `SoundTests.Rendering_until_idle_stops_where_the_auto_stop_ends_and_the_next_cue_starts_there`.
  A party menu Load plays the vector-4 cues as a `--save` start does: scratch save B (the same vector 4, then
  PICTURE 2 and an HMENU), L, B in the Client on its null sink: tune 9, then tune 10 110 ms later. Test
  `LoadSoundTests.A_loaded_games_vector_4_sound_plays_on_both_loads` (both paths).

## 4. Module (`audio/`)

The importer reads the driver from the player's START.EXE (`PorSoundDriver`, found by its code: the timer install,
the BIOS-chain count in the interrupt, the two tick routines, the two tune programmers) and writes
`audio/dos/pcsound.json`: the data bytes CS:01D7 up to the timer install (base64), their origin and the table offsets.
The cue table stays in `rules/program.json`'s data segment (DS:2612; found by its shape). See module-format.md section 10a.

## 5. Amiga v1.0 (P, E)

Read from disk A's `program` (41 hunks) with every hunk loaded at its own base and its RELOC32 entries applied;
addresses are hunk + offset. **E** here = the program's own player routines run under unicorn (m68k, 68040 model)
by `tools/scripts/por_amiga_sound_oracle.py`, which records every custom-chip write per vertical blank (private
fixture `tests/fixtures-private/por/amiga-v1.0/sound_player.json`). Two players share the four Paula channels: a
**music player** in hunk 27 with its data in hunk 28, and a **sound-effect player** in hunk 33 with its samples in
hunk 29. Neither is ever run together with the other (below).

### 5.1 Set-up and the interrupt (hunk 33, the resident hunk)

- **Install** (hunk 27 +0x6E78 → hunk 33 +0xD8, called once at start-up, hunk 10 +0x562): silence the effect
  channels (+0x546: their four volume bytes and AUD0–3VOL = 0), then +0x0: AllocMem an Interrupt node, copy the
  75-byte handler +0x82 into memory and **AddIntServer(INTB_VERTB = 5)**: a vertical-blank server, so both players
  tick at the display rate: on a PAL A500 a non-interlaced frame is 313 lines of 227 colour clocks, so
  3,546,895 / 71,051 = **49.92 Hz** (D: FS-UAE's pitch-to-tempo ratio is this one, section 5.6); NTSC would be 60 Hz
  (which machine the program expects is not stated; settled by rule (b), a choice of machine: a European (Ubi Soft)
  port, so the Client plays it as on a PAL machine).
- **Handler** (+0x82): when the long "music on" at +0xCC is non-zero it calls the music tick (hunk 27 +0x78B2); else,
  when INTREQR AND INTENAR has the vertical-blank bit, the effect tick (+0x172).
- **Remove** (hunk 27 +0x6E88 → hunk 33 +0xEE, at exit, hunk 1 +0xA): with music on, PlaySong(0) first, else silence
  the effect channels; then RemIntServer.
- **PlaySong(n)** (hunk 27 +0x6E54, C convention, n on the stack): "music on" := 1, then hunk 33 +0xE6 → hunk 27
  +0x78A0. **PlayEffect(n)** (hunk 33 +0x14E, n on the stack): "music on" := 0 and request byte 0 (+0x176) := n.
  So **an effect ends the music**: the music tick no longer runs (its channels are taken over, the voices still
  playing a looped instrument are switched off by the effect's DMA write) and nothing resumes it but the next
  PlaySong. The music never runs while an effect is wanted. **E**: the oracle's case "2-e4-2" (song 2 for 100
  ticks, PlayEffect(4), 100 effect ticks, song 2 again): the first effect tick writes channel 0's sample, length and
  period, then DMACON off for **all four** channels and the volumes 3Ch, 0, 0, 0; from the next tick channel 0 is on
  and channels 1–3 off with volume 0 on every tick; nothing of the song is written again until the next PlaySong.
  **D (FS-UAE)**: section 5.6 "An effect over a song".

### 5.2 Music player (hunk 27 +0x78A0 … +0x831E; data hunk 28 +0x16C8 … +0x2C60, samples to the end)

A credit string sits in the code at +0x7C92. **Commands**: PlaySong stores n in the command byte (hunk 27 +0x78C0)
and resets (+0x807E: AUD0–3VOL and the four volume bytes 0, speed counter 0, "playing" (hunk 28 +0x17D5) 0). The
start happens on the next tick (+0x78C2): n = 0 stops (silence, "playing" 0); **1 ≤ n ≤ 7** starts song n; anything
else is **the running state**: every start or stop ends by writing 0xFF into the command byte (+0x8048), so the
`n > 7` branch (+0x79AC) is simply the per-tick sequencer, which does nothing but silence while "playing" is 0.
No caller passes n > 7.

**Data (hunk 28)**, all tables found through the player's own `lea` operands:

| hunk 28 | What |
|---|---|
| +0x16C8 | 32 bytes loaded into d0–d7 at the entry and at the tick (`movem`, h27:78C2 / h27:7FB6); nothing writes them (read s173: those two loads are their only references), so they are constant register presets, and the port's writes match the program's for every song and effect (E): no part of the sound |
| +0x16E8 | Period table, word per note: note 0 = 0 (rest), notes 1–45 = 1616 … 113 (Amiga periods, 12 per octave) |
| +0x1750 | Voice state: **interleaved**, field f of voice v at +0x1750 + f + v (each field a group of 4 bytes, one per voice). Constants in it: +0 the channel's register offset (0, 0x10, 0x20, 0x30), +4 the voice's arpeggio slot (1, 10, 20, 30), +0x64 its DMA bit (1, 2, 4, 8) |
| +0x17D4 … +0x17F3 | Globals: voice loop counter, playing, **speed** (+0x17D6), speed counter (+0x17D7), vibrato work bytes, arpeggio mask, row position, register offset, slide direction, the **DMA-off mask** (+0x17E0, a bit per voice) and per-voice words: base period (+0x17E2), slide target (+0x17EA), slide step (+0x17F2) |
| +0x17FC … +0x1853 | Per voice: sample start (long), repeat length and repeat offset (words), pattern pointer (long, +0x181C), the current song's four track-list pointers (+0x182C), work longs |
| +0x1854 | Arpeggio buffers (4 × 10 bytes) |
| +0x187C | 16 sample pointers (relocated; samples 0–11 used, 12–15 repeat sample 11's) |
| +0x18B8 | One pointer to 4 zero bytes (+0x18BC): the "silence" a one-shot instrument repeats |
| +0x18C4 | **Instruments**, 8 bytes each (12): sample number, loop flag, one-shot length (word, bytes), repeat offset (word), repeat length (word) |
| +0x1924 | Arpeggio intervals for mask bits 0–7: 3 4 5 7 8 9 10 12 |
| +0x192C | **Envelopes**, 8 bytes each (10): start volume, attack target, attack step, release step, sustain divisor, vibrato (depth in the high nibble, speed in the low), arpeggio mask, flags |
| +0x197C | **Song table**: 16 bytes per song, the four voices' track-list pointers. Seven slots; slot 7 is the start of the pattern table (songs 1–6 are real) |
| +0x19DC | **Pattern table**: 127 pointers |
| +0x1BD8 … +0x2C5F | Track lists and patterns |
| +0x2C60 … end | **Samples**: 8-bit signed PCM (sample 0 at +0x2C60 is 2 zero bytes) |

**Track list** (one per voice; +0x793C): each byte ≤ 0xC0 is a pattern number (the pattern table); 0xFF goes back
to the list's start; any other byte sets the voice's **transpose** := byte + 0x20 (mod 256, so 0xE0 = 0, 0xDF = −1)
and the next byte is read.

**Pattern** (one voice's events; read on a row, +0x7A92). Optional prefixes in this order, each followed by the next
byte: 0xF0–0xFB and 0xFD speed := low nibble; 0xE0–0xEF instrument
:= low nibble; 0xC0–0xDF envelope := low 5 bits; 0x80–0xBF duration := low 6 bits. Then an optional effect:
0x7F slide down a semitone per row, 0x7E slide up; 0x7D m / 0x7C m arpeggio with mask m (the buffer gets the interval
of each set bit after a leading 0, ends 0xFF); 0x7B t p **portamento** to note t + transpose, p = delay (high nibble)
and length (low nibble) in rows; 0x7A d vibrato delay d ticks. Then the **note** (0x00–0x5F; 0 = rest; + transpose).
0xFF anywhere a prefix may stand ends the pattern (the next pattern of the track list is loaded and read at once);
0xFE stops the song (it re-enters the start code with 0: silence); 0xFC s chains to song s. Notes 0x60–0x79 are read
as notes past the 46-entry table: the player indexes the table by the note's byte × 2, so they read +0x17A8 ..
+0x17DB (the volumes, the loop flags and the player's state); none occurs in the data, so rule (b): unreachable, and
the port reads the same hunk words as the program would. In the data only speed, instrument, envelope, duration,
0x7A and notes occur, and 0xFE ends patterns 62, 69, 77 and 81 (songs 2–5 stop by themselves; songs 1 and 6 loop);
0xFC never occurs.

**A tick** (+0x79AC; voices 3, 2, 1, 0):
- **Row ticks** are the ticks where the speed counter is 0: a row lasts speed + 1 ticks (the counter is reloaded
  with the speed when it runs below 0, +0x8034). On a row the voice's duration counter drops by 1; with sustain
  divisor 0 a counter reaching 0 sets the voice's DMA-off bit; a counter below 0 reads the next event. So a note
  lasts duration + 1 rows.
- **New note** (+0x7BF8): the voice's DMA-off bit cleared; DMACON := the voice's bit (channel off); the instrument
  (+0x8204) writes AUDxLC = the sample and AUDxLEN = (loop ? repeat offset + repeat length : one-shot length) / 2
  and keeps the repeat part; the envelope (+0x8198) sets volume, attack target and step, release step, sustain,
  vibrato, arpeggio; note + transpose → period (+0x8290); duration counter := duration; vibrato delay counter := the
  voice's 0x7A value (P, E: written only by 0x7A, never cleared by a song start or reset, so a voice keeps its last
  value across notes and songs; 0 until the first 0x7A).
- **Effects** (non-row ticks, and row ticks where the note goes on): with a vibrato and no arpeggio/portamento:
  vibrato (+0x7CD8): step = (period[note] − period[note + 1]) shifted right `speed` times with bit 0 set each time;
  a phase counter walks 1 … depth + 1 and back to 0; output period = base + step × (depth / 2) − step × phase, after
  the delay. Arpeggio (+0x7E02): period of note + the buffer's next interval each tick. Portamento (+0x7E5A, patches
  the immediates at +0x7E93, +0x80F5, +0x817F): between the delay and delay + length rows the base period moves by
  (period[target] − period[note]) / (length × (speed + 1)) per tick, then it snaps to the target. Slides move the note
  by one per row.
- **Envelope** (+0x7F0E; not on a voice whose duration counter is 0): attack adds the step until the volume equals
  the target (exact compare); release starts when the counter equals duration / sustain divisor (divisor 0: at once;
  0xFF: never) and subtracts the release step each tick; at ≤ 0 the volume is 0 and the voice's DMA-off bit is set.
- **Output** (+0x82BE, once per tick after the four voices): AUD0–3PER := the four output periods; DMACON := 0x8200
  | the voices whose DMA-off bit is clear, then the others off; AUD0–3VOL := the four volumes. Then (+0x7FB6) for
  each channel the **repeat part**: AUDxLEN := repeat length / 2, AUDxLC := sample + repeat offset for a looping
  instrument; for a one-shot one the program means the silence pointer (+0x18B8) but indexes it by voice × 4, so only
  voice 0 gets it: voices 1, 2 and 3 repeat from **chip addresses 0, 0 and 2** (the next longs, +0x18BC … +0x18C4),
  a 2-byte loop of whatever low memory holds (zeros in FS-UAE: silence once the one-shot part has played, D).
- **Paula** (hardware, not program; D against FS-UAE, section 5.6): a channel switched off and on within one tick restarts from
  AUDxLC/LEN (the off comes 280–690 instructions before the on for a new note, far more than a sample word; FS-UAE's
  state machine then idles the channel, the AUDx request bits being set); the LC/LEN written just after the DMA write
  (38–104 instructions after it, in the order channel 3, 2, 1, 0) are latched for the next pass, so a sample plays once
  from its start and then loops its repeat part: the notes of song 2 and of the icon's song 3, checked one by one, start
  at their sample's start in FS-UAE (none took the repeat pointer, which a write before the channel's first DMA fetch
  would give; songs 3 at the name and 5 only in band levels, section 5.6). A channel switched off **holds its last sample** at
  its volume (a DC level until the next note; a voice stopped by its duration with the volume still up leaves one). PAL
  clock 3,546,895 Hz.
- Under emulation (E) the songs use only speed, instruments, envelopes (attack, sustain, release), vibrato and its
  delay; no arpeggio, portamento or slide is ever reached, so those paths (and two cross-voice slips in them: the
  envelope's flag bit 3 writes the portamento target of voice v + 3, and a byte read at +0x4E belongs to another voice)
  are transliterated but unchecked by data.

### 5.3 Which song plays where (P)

| Song | Played by | Length |
|---|---|---|
| 1 | start-up (hunk 10 +0x580) while disk A's `intro` runs, stopped after it (+0x59A); the **camp** menu (hunk 1 +0x4FBC, stopped on leaving, +0x513C) | loops |
| 2 | **the battle-start line** (hunk 13 +0x24E2): the song number is the word at hunk 31 +0x18C0 (2), skipped when the byte at hunk 32 +0x2D1 is non-zero (P: nothing writes it: the battle check is its only relocated reference, no word or long write covers it, and no address taken below it reaches it (the nearest, +0x17E and +0x226, are 168-byte arrays cleared by size); it stays 0. D: the song plays at a fight's start in FS-UAE) | stops |
| 3 | a new character's name accepted (hunk 10 +0x235C, after the name checks) and an icon accepted (the icon-ok question answered Y, +0x433E); both D | stops |
| 5 | the party is killed (hunk 16 +0x46C2; in a fight, hunk 19 +0x102E) | stops |
| 4, 6 | no caller (4 stops, 6 loops) | |

All calls go through each overlay's stub to hunk 27 +0x6E54. Since any effect turns the music off, the battle song
is cut by the fight's first sound.

### 5.4 Sound-effect player (hunk 33 +0x172 … +0x573; tables hunk 33 +0x574 … end, samples hunk 29)

- **Cues**: the callers push a word of the table at **hunk 31 +0x18A8** (13 words: 5, 9, 8, 10, 12, 11, 6, 11, 4,
  7, 0, 2, 2), the Amiga's counterpart of DS:2612 (section 2.4), in the same order: +0x18A8 a spell cast (other than 47/51)
  and Hold Person's further targets (hunk 22 +0x2B70, +0x3496), +0x18AA / +0x18AC a creature's name with damage /
  with an effect (hunk 13 +0x5484 / +0x5472), +0x18AE the body routine (hunk 22 +0x1128, +0x1322), +0x18B0 missile
  leaves (no caller found), +0x18B2 impact and bump (hunk 4 +0x351C, +0x3756; hunk 19 +0x2FFC), +0x18B4 Lightning
  Bolt (hunk 22 +0x2B5E), +0x18B6 miss (hunk 4 +0x37D0), +0x18B8 step (hunk 4 +0x2B28; hunk 16 +0x4AB4, +0x541A;
  hunk 19 +0x1F54, +0x29CE, +0x2A52, +0x2FE6), +0x18BA Fireball (hunk 22 +0x2B46; hunk 16 +0x4AD0), +0x18BC missile
  arrives (hunk 4 +0x46D8), +0x18BE unused, +0x18C0 the battle song (section 5.3). The calling routines, read s173
  (poramiga10, each decompiled): hunk 4 is the fight: h4:29C2 the combat-map step (DOS 0x1306D), h4:34AE the attack (impact, an attack
  on a helpless defender, miss: DOS 0x13C54 / 0x13EF1 / 0x13F6F), h4:4542 the missile's arrival (DOS 0x1505C); hunk 16
  is the area's event side: h16:4994 ECL CALL $BA03 (step 8, Fireball 10; DOS 0x3ACE / 0x3ADE), h16:51C8 the area loop,
  whose step plays when the party's x or y changed after a command (DOS 0x4215); hunk 19 is the walk: h19:1F3C the
  move one square ahead (DOS 0x16E06), h19:2776 the command reader's two turns (DOS 0x171DB / 0x17220), h19:2CD6 the
  move's door handling (a locked door's choices; the step and the move when it opens, else the bump: DOS 0x176FE). Impact, bump and miss share effect 11.
- **Effects** (+0x662, 8 bytes each, 0–14): sample, note (index into the 60-word period table at +0x574,
  3424 … 113), parameter, volume, flags (bit 2 switch to the parameter's note once, bit 1 slide the period up by the
  parameter per tick until 3424, bit 0 down until 113: exact compares), duration (ticks), volume decay, repeats
  (0xFF: for ever). **Samples** (+0x6DA: 15 pointers into hunk 29; +0x716: 8 bytes each: length, repeat offset,
  repeat length, loop flag).
- **Tick** (+0x17A): channel 3 … 0: a request byte other than 0xFF starts that effect (+0x1E2: AUDxLC/LEN, period,
  volume; all four channels marked off for this tick, so the sound starts one tick later); else a running effect
  steps (+0x2F4): duration − 1 and the flag effect; at 0 a repeat reloads the duration, after the last the volume
  drops by the decay each tick and the channel stops at < 0 (or at once with no decay). Output (+0x442): periods,
  DMACON, volumes. Every 20th tick (+0x4BA) looping samples get their repeat LC/LEN. Only request byte 0 is ever
  written, so effects play on **channel 0** only.
- The engine's effect player reproduces the same register writes in the same order for all 15 effects over
  600 ticks each (E, `AmigaSoundProgramTests`). The Amiga effect player takes over the music player's vertical
  blank and shares its Paula channels. The DOS-only missile departure cue is skipped in Amiga mode.

### 5.5 Engine and module

- The Amiga overlay import writes `audio/amiga/sound.json` (module-format.md section 10a): hunk 28 whole with its
  self-relocations, the effect tables, hunk 29 and the cue words, after checking the players' table operands
  (`PorAmigaSound`).
- Core `AmigaMusicPlayer` is the music player transliterated routine by routine on a copy of hunk 28 (voice fields
  interleaved as in the program, the patched immediates as fields). **E**: for songs 0–6 over 13,000 ticks (past song
  1's loop at tick 12,289) and a song started over another then stopped, it writes the same custom-chip registers
  with the same values in the same order as the program (`AmigaSoundProgramTests`). Songs 2, 3 and 5 last 385 ticks
  (7.71 s at 49.92 Hz), song 4 769; songs 1 and 6 loop after 12,288 and 7,680 ticks.
- `PaulaSynth` turns the writes into sound (the hardware model above): channels 0 and 3 left, 1 and 2 right, then
  the A500's output stage on each side (section 5.6); `AmigaMusic` ticks the player at 49.92 Hz (the PAL frame, section 5.1).
- Client: with the module's Amiga data and sound not off, the Amiga intro (Best / Amiga) starts song 1 and stops it
  when it ends (`ClientAudio.PlaySong`), after the intro's closing 3 s (`intro` hunk 1 Delays 150 ticks before
  returning; the program reaches PlaySong(0) at hunk 10 +0x59A after Execute returns). Departure: on the Amiga the
  song also plays through hunk 25 +0x12A8 (called between Execute and +0x59A: the Amiga's copy of DOS's start-up
  0xE600, allocations, start values and the start-up loads with the loading message on row 24, start-menu.md section 1a
  "After the intro"; no sound call but the out-of-memory quit, hunk 1 +0x6E), so it stops after the disk time (machine time, rule (b): not modelled);
  the Client, whose loads take no time, stops it at the end of the 3 s. The camp (1), battle (2), name and icon
  acceptance (3), and party defeat (5) use these same hooks under Best / Amiga presentation or when the selected
  sound device is Amiga. Amiga effects interrupt a song until another song starts. Output in stereo with the A500's
  output stage (section 5.6). The camp exit stops the camp song.

### 5.6 FS-UAE checks

FS-UAE 3.2.35 (A500, PAL, Kickstart 1.3; por-art-formats.md section 4 "Amiga in FS-UAE"), recorded through its own null sink
with `parec`, against the Client under `--art amiga --sound amiga`. A first capture of the camp song (1) gave a tempo
ratio of 1.00 on a semitone-band spectrogram and FS-UAE stereo, above 3 kHz 10 dB lower than the Client, above 6 kHz
25–40 dB lower, +17 dB at 20–60 Hz: all settled below. Settings: `floppy_drive_volume = 0` (the emulated drive noise, a
wideband rumble while disks load, was in that first capture), `uae_sound_stereo_separation = 10` (full; at FS-UAE's
default the two sides were correlated 0.44, against 0.00 at full) and default filter settings, captured 48 kHz stereo
from an own null sink. Songs brought in by patching the camp's PlaySong(1) (hunk 1 +0x4FB8, `pea 1.w`) to 2 or 5 on a
disk copy (with the code-wheel patch), and by the game's own calls: the intro (1), the battle (2, kobolds in the slums),
a new character's name and its icon (3). The Client's side rendered by `goldbox-tools amiga-sound PROGRAM OUT.wav --song
N` (the same `AmigaMusic` the Client plays), aligned by envelope cross-correlation:
- **Stereo**: channels 0 and 3 left, 1 and 2 right, no crosstalk (L/R correlation 0.00 in FS-UAE and the Client);
  effects play on the left only (channel 0: the right side is exactly 0 in FS-UAE during a cast or a step).
- **Tick rate**: a waveform cross-correlation holds sub-millisecond alignment over 6 s (song 2) and 40 s (song 1)
  only when the Client's pitch is raised by 50 / 49.92 against its 50 Hz tick: FS-UAE emulates the PAL frame
  (227 × 313 colour clocks, 49.92 Hz) and plays it out at 50.00 Hz, so its pitch and tempo are both 0.16 % high. The
  machine's own ratio is the PAL frame's: the Client now ticks at 49.92 Hz with the PAL clock (section 5.1); for comparisons
  `amiga-sound --rate 47923` renders it as FS-UAE plays it. Median waveform correlation over song 2 in 20 ms windows:
  0.60 at 50 Hz, 0.86 at the PAL ratio.
- **Output stage**: band levels (relative to the overall level) within 1.5 dB from 20 Hz to 6 kHz for songs 1, 2, 3
  and 5 and the effects with the A500 model in `PaulaSynth` (high-pass 5.2 Hz; first-order low-pass 4.42 kHz; LED
  Sallen-Key low-pass 3.09 kHz, Q 0.66, on); FS-UAE is 1.5 dB higher at 6–12 kHz and 3–4 dB at 12–20 kHz (its
  resampling against the Client's sample-and-hold, 40+ dB below the peak). Without the stage the Client was 8 dB high
  at 3–6 kHz, 22 dB at 6–12 kHz, 39 dB at 12–20 kHz.
- **The 20–60 Hz content**: the held level of a stopped channel (section 5.2 "Paula"): with it, 20–60 Hz is within 1 dB of
  FS-UAE; the DC means agree too with the output stage off (left −25 / −25, right −492 / −551 in 16-bit units over
  song 1: FS-UAE has no output high-pass, the A500 does). The rest of the first capture's excess was the drive noise.
- **Note starts**: every note of song 2 and of the icon's song 3 matches the Client's waveform (local correlation ≥ 0.9
  in 82 % / 88 % of 40 ms windows; the rest are note edges) once each note is shifted by up to ±1 ms: FS-UAE starts a
  tick's notes when the 68000 reaches the output (+0x82BE), 350–890 instructions after the tick's start depending on its
  work (the tick's notes all at once, so a voice's phase against a held note on the same side differs), and the DMA
  fetch adds up to a scan line. **Machine time, not modelled**: the delay is the 68000's run time through the tick
  before the output's channel-on DMACON write. The program's own instruction count to that write
  (`por_amiga_sound_oracle.py --timing PROGRAM 2`, unicorn, song 2's 385 ticks) is 163–287 on ticks with no new note,
  301–387 with one and 674–775 with four (the song's first tick), plus Exec's interrupt dispatch and the servers before
  it; at 7.09 MHz and roughly 8–12 cycles an instruction that is about 0.3–1.3 ms, the spread FS-UAE shows. It comes
  from the CPU's speed (another Amiga, or an accelerated one, gives other delays), as DOSBox-X's drawing time does on
  the DOS side (user decision s40), so the Client starts a tick's notes at the tick (deterministic on a stock A500: it
  could be modelled from the instruction counts if wanted). The DOS driver has no such spread: its port writes start
  each timer interrupt and DOSBox-X's edges match the Client's to 0.1 ms (section 2.4). Song 5 (camp, after the camp's disk
  load) slips by whole ticks against the Client (missed vertical blanks while the disk loads, machine time) and matches
  in band levels only.
- **Effects**: the Sleep cast in a fight plays effect 5 (cue +0x18A8), then 1.23 s later the name-with-effect cue
  (+0x18AC, effect 8) for each sleeping target, each start replacing the running effect: the channel is off for one
  tick (19–20 ms, holding its last sample at the new volume) and the new effect plays from its start; its decay in
  0.2 s steps equals the Client's. The Client plays the name cues as well as the cast (section 3 "Hooks").
- **An effect over a song**: the battle song 2 (7.7 s) has always ended in FS-UAE before the fight's first
  sound (the combat set-up loads from disk for longer), so a disk-A copy had the battle-song word (hunk 31 +0x18C0,
  file offset 0x6D500 of `program`) set to 1, the looping intro/camp song; a rest in the slums brought goblins, the
  fight started song 1 and Goldleaf's Quick turn made a creature step (effect 4, cue +0x18B8). Captured from FS-UAE's
  own null sink: the song (aligned to `amiga-sound --song 1 --rate 47923`: 78 % of 20 ms windows correlate > 0.8, as
  section 5.6 above) plays on to the first effect tick; then the left side holds a **constant level for 18 ms** (channel 0
  off holding the song's last sample at the effect's volume, channel 3 at volume 0), the step plays for ~100 ms from
  its start (waveform correlation 0.80 with the Client's step), and both sides stay **exactly 0** after it: the song
  never comes back (the right side had already ended its notes). The Client (`AmigaMusic`, the same cue at that
  point) gives the same: song, a 20 ms held level, the 100 ms step, silence, right side 0. Tests
  `AmigaSoundProgramTests.An_effect_over_a_running_song_matches_the_program` (oracle case "2-e4-2") and
  `An_effect_ends_the_running_song_for_good`. Not modelled, by design: under Best / Amiga art with a DOS sound device
  the Client plays the Amiga songs and the DOS effects, so an effect does not cut a song there (no original has that
  pairing).
- **The Client itself** (`client_xvfb.sh` on Xvfb, its null sink recorded in stereo): `--art amiga --sound
  amiga`, the camp's song 1: left and right uncorrelated (0.00–0.09), band levels against FS-UAE's song 1 within
  1.5 dB to 6 kHz; `--sound speaker`: both sides equal sample for sample, a turn one 27.5 ms pulse, a bump 105.6 ms
  (as DOSBox-X, section 2.4).
- Tools: `goldbox-tools amiga-sound` (`--song`, `--effect CUE@SECONDS`, `--no-filter`, `--mute MASK`,
  `--rate`). The captures and capture scripts were not kept.

## 6. Curse of the Azure Bonds DOS v1.3 (P, E)

Addresses: `root:xxxx` = offset in Curse's EXEPACK-expanded `START.EXE` (cotab13 Ghidra project); the sound unit is
segment **0x0699** (image 0x6990), so CS:xxxx = root:(0x6990 + xxxx); DS = DGROUP 0x0ABE; OVR = Curse's `GAME.OVR`
file offset. Routine pairs: cotab-routine-ledger.md, "START segment 0699".

### 6.1 The driver and its data: PoR's, moved (P, E)

- Same driver code as PoR's (ledger: the tick, voice step, stream, note, port and programmer routines SAME or
  CHANGED-layout/constants only). Timer install CS:12BF (root:7C4F), uninstall CS:12F4 (root:7C84), interrupt
  **CS:132D** (root:7CBD), speaker programmer CS:1685 (root:8015), Tandy programmer CS:16F1 (root:8081), gate
  CS:175D (root:80ED, byte CS:0150). Divisor 5041, BIOS chain every 13 ticks: same rates as PoR.
- Data: **CS:011A – CS:12BE** (0x11A5 bytes, as long as PoR's CS:01D7 – CS:137B). Byte for byte PoR's data moved
  down 0xBD: the 356 differing bytes are 217 words (stream, envelope, LFO and table pointers) that are PoR's − 0xBD;
  nothing else differs. Song table A CS:04A2, B CS:054A (21 tunes each), speaker voices CS:0170, current tune
  CS:0142, chain count CS:011A, busy flag CS:011B.
- So **Curse's tunes are PoR's tunes**. E: `por_sound_oracle.py` on Curse's files (fixture
  `cotab/program-v1.3/sound_driver.json`): every tune on both devices, 600 ticks, and the three tune-over-tune cases
  write exactly PoR's ports on every tick; only Tandy tune 18 differs (its stream reads driver code, as in PoR; no
  caller in either game). `CotabSoundTests` runs the importer's data through `PcSoundDriver` against it.
- Audible lengths (oracle, 3000 ticks; the last tick that turns the speaker on (61h bits 0–1 = 3) / writes a Tandy
  attenuation below 15; speaker / Tandy): 1 240 / 192, 2 35 / 49, 3 210 / 240, 4 176 / 376, 5 150 / 240, 6 65 / 20,
  7 600 / 564, 8 9 / 60, 9 8 / 16, 10 340 / 428, 11 30 / 30, 12 107 / 118, 13 33 / 25 (PoR's are the same). Every
  tune falls silent by itself, no voice drones on; the longest, tune 7, after 2.5 s.
- Exit countdown: the interrupt's first step (CS:1338) decrements the word CS:011E when non-zero; at 0 it resets the
  video mode, writes the 0x21 bytes at CS:0120 (stored with bit 7 set, masked with 7Fh) through INT 10h 13h and
  quits with INT 21h 4Ch, code 255. PoR has the same step with the word always 0. The unit init CS:00FF (root:6A8F,
  run at START 0x3E) points DS:4FAC/4FAE at CS:011E and clears it.

### 6.2 The sound unit: no auto-stop, timer resident (P, E)

| Entry | What |
|---|---|
| CS:0000 | a 32-byte set constant: bits 0–15 and 255 (no sound time, no delay: both GONE, ledger) |
| CS:0020 (root:69B0) | **Sound command(cmd)**: a set test (System 0x08F7:0D77) refuses cmd outside 0..15 / 255. 0: tune 0 on the Tandy then the speaker (the gate is not closed); 1: open the gate; 255: tune 0 on both, timer uninstall, DS:5C06 = 0; 2..14: tune **cmd − 1** on the device of the mode; 15: DS:4FAC's word (CS:011E) = 5000, the exit countdown (5000 ticks = 21.1 s). 0, 1, 255 and 2..14 do nothing in mode 2 |
| CS:00D4 (root:6A64) | **Install** (PoR's suspend): DS:5C05 = mode, DS:5C06 = 1; unless mode 2: timer install, tune 0 on the speaker then the Tandy. The timer **stays installed** |
| CS:00FF (root:6A8F) | unit init (exit countdown pointer, above) |

- **Mode** DS:5C04 from `CURSE.CFG`'s sound letter (START 0x21F7): `T` → 1 (Tandy), `P` → 0 (speaker), else 2
  (off). The numbers are PoR's swapped (PoR: 0 Tandy, 1 speaker); the letters pick the same devices. DS:5C05 saved
  mode, DS:5C06 the timer-wanted flag.
- **No auto-stop.** The start-up installs the timer once (START 0x126, CS:00D4) and it ticks from then on. A
  command only programs the driver: no install, no sound delay, no uninstall, so the program does not wait in it
  (PoR stalls 59–110 ms on every auto-stop sound, section 2.4) and every tune plays to its end (section 6.1 lengths) or until the
  next command restarts the voices. There are no resident brackets (no set auto-stop routine).
- **Ctrl-S** (root:6812, key 13h): sound on → DS:5C05 = mode, command 0, mode = 2; sound off → if DS:5C05 is in the
  set CS:00E2 of root:6812's segment 0x0670 (root:67E2, 32 bytes `03 00 …`: **{0, 1}**, read s151; the System set
  test root:9CE7), mode = DS:5C05 and command 1. So Ctrl-S never turns sound on when the configuration chose none
  (mode 2 from the start). The timer keeps running.
  The stop command root:6700 (PoR START 0x8990; called from root:6812 and the DAX loader's error path) sets mode =
  DS:5C05 and sends command 255 (uninstall) before the program ends.
- **Disk loads.** The DAX block loader root:64A8 (PoR START 0x8736) sends command 0 before it reads and command 1
  after: a DAX load cuts the running tune. Not followed, settled by rule (b) (s151): the Client reads no blocks, and
  whether a tune still sounds when one is read is the machine's time from the cue to the read (the drawing in
  between, the disk), which the Client does not keep (s40); the readers also skip a block already loaded (the
  picture reader `tpov_0110:0103` by DS:72A4), so the cut falls where a machine's pace puts it (the skip read for the picture reader
  only). The seed-0 demo fight in DOSBox-X (section 6.3 "D, the demo fight") cut no tune. A script's sound right before a
  read (s151, `tools/scripts/cotab_sound_before_load_scan.cs`, every ECL block, every jump after the call followed
  for 40 instructions; a RETURN to a caller is not followed): none.
  The 19 `CALL $B200` (9 blocks of ECL2–ECL6, the scripted walks) all play the step ($03DE never 10: tune 9, 33.8 ms),
  and each is followed by `CALL $2E10` (`tpov_003c:2f23`'s view redraw: `tpov_0116:07a5`, `tpov_010d:00ba`,
  `tpov_00ed:2b66`, `tpov_0116:06a2`, none reaching root:64A8, retrore callgraph) and DELAY (`root:57f9`, game speed ×
  100 ms) before any read (each path starts with them); within the 40 instructions two paths reach a read, after the walk's loop
  ends (ECL3 block 16 $996B: SETUPMON,
  then PICTURE after an HMENU; ECL4 block 34 $8133: PICTURE). So the step is over before the read at any speed above
  0, and at 0 the redraw's machine time decides: the same rule (b). Ten places load overlay units by calling a unit head (the unit's
  routine 0, which far-calls other unit heads: tpov_0060, 00A7, 0116, 003C, 0048, 0109, 0042, 0045, 0057, 011C)
  inside a bracket "if DS:5C06: command 255; call; if not DS:5C06: CS:00D4" (START 0x12D–0x2B3 in the main
  program, OVR 0x2125–0x2391 in tpov_003C:17E4): the timer is off while GAME.OVR is read, the tune is cut, and the
  install puts tune 0 on both devices. Why the unit heads are called there (read s151): a unit head does nothing but
  make the overlay manager read units: `tpov_0109:0000` is `push bp; mov bp,sp; pop bp; retf`, `tpov_0048:0000`
  only far-calls the heads of tpov_00BA, 00AF, 0104, 00ED, 004C and 0130. So the brackets read those units from
  GAME.OVR while the timer is out, and the work itself (`tpov_0048:06e7`, `tpov_0042:0dd9`, `tpov_0045:17a2`) runs
  after the install. In COMBAT (`tpov_003C:17E4`, ECL opcode 0x24, its one caller the ECL dispatch `:33a2`) the
  brackets come before the shop, temple, after-combat step or fight and after it; in the fight branch the second
  bracket encloses the after-combat step itself (`tpov_0045:0000` then `:17a2`, then the install: a cue there, e.g. a
  cast from `tpov_00c2:12e1` in its call tree, programs the driver with the timer out and the install's tune 0
  replaces it unheard) and a third follows. Whatever still sounds at a bracket is cut. The Client:
  `ISoundSink.OverlayLoad` / `OverlayLoadBegin` / `OverlayLoadEnd` (`EncounterHost.Combat`, `ClientAudio`: command
  255, then the install; test `EncounterHostTests.Curses_combat_cuts_the_sound_around_its_unit_loads`). The start-up's brackets (START
  0x12D–0x2B3) come before any sound: nothing to cut.
- E: `por_sound_oracle.py --commands` on Curse's files (fixture `cotab/program-v1.3/sound_commands.json`: 300 cases,
  2174 operations, 137,606 ticks; modes 0 / 1 / 2, every word 0..22, 255, 300, the bracket, installs, long ticks;
  INT 21h 2Ch is not served, and no run asked for it). `PcSoundPlayer` with `PcSoundCommandUnit.Cotab13` matches
  port write for port write, ticks, gate, tune, timer and the DS:5C06 flag (`CotabSoundTests`).
- Command 15 has **no caller** in v1.3 (every far call to CS:0020 pushes a cue word, and the cue table ends at 14).
  The code-wheel check tpov_003F:0118 (NEW, three tries) plays command 1 then **cue 25B8 (tune 4)** at OVR 0x4AD5
  when the tries run out. The engine does not follow the countdown (copy protection).

### 6.3 Cues and callers (P)

Cue table **DS:25AC**, the same 16 words as PoR's (255, 0, 1, 2 … 14), found by the same shape. All far calls to
CS:0020 in START and GAME.OVR (every one pushes a cue word):

| Cue (DS) | Word | Tune | Curse callers (routine; PoR pair) | Against PoR |
|---|---|---|---|---|
| 25AC | 255 | stop | main program START 0x136–0x2A2 and tpov_003C:17E4 (overlay-load brackets, section 6.2); stop command root:6700 | new: the brackets |
| 25AE | 0 | silence | START 0x155 / 0x34D (main program), DAX loader 0x64DA, Ctrl-S off 0x6858 | PoR: no caller |
| 25B0 | 1 | gate on | DAX loader 0x651C / 0x6637 / 0x66D1, Ctrl-S on 0x687E, code wheel OVR 0x4AD9 | PoR: no caller |
| 25B2 | 2 | 1 | cast OVR 0x2F4EF (tpov_00C2:12E1, spell not 47 / 51); 0x2FB42 (tpov_00C2:1B8D in `:1b24`, the per-target loop of the hold-type spells (PoR's 0x28670 loop): each further target, from the last to the first, gets cue 25B2 and the flight `tpov_00ed:1aa4`(30 ms, 4 frames, cell 0x12) from the caster DS:6520; read s151; `FightSpells.CotabHoldTargets`) | the further targets, as PoR's |
| 25B4 | 3 | 2 | effect message OVR 0x398B9 (tpov_00ED:218A; PoR START 0x2B8B) | same |
| 25B6 | 4 | 3 | effect message OVR 0x398AE | same |
| 25B8 | 5 | 4 | body routine OVR 0x40EBC / 0x40F5B (tpov_0121:0E6F; PoR 0x3154B); code wheel failed OVR 0x4AE2 | new: code wheel |
| 25BA | 6 | 5 | missile routine OVR 0x1608A / 0x160DB (tpov_008D:2BF1; PoR 0x14EAB) | moved (below) |
| 25BC | 7 | 6 | attacks OVR 0x148AA / 0x14B4D (tpov_008D:14EB; PoR 0x13C01) | **no bump**: the refused step / failed door (PoR 0x176FE; Curse tpov_0099:0B80) calls the move routine (step tune) but plays no impact |
| 25BE | 8 | 7 | Lightning Bolt (spell 51) cast OVR 0x2F4E4 | same |
| 25C0 | 9 | 8 | attack with no hit OVR 0x14C25; missile routine OVR 0x16060 / 0x1611C | new: missile |
| 25C2 | 10 | 9 | step: move OVR 0x18846 (tpov_0099:0813; PoR 0x16E06), turns OVR 0x18AC6 / 0x18B0B (tpov_0099:08DF), area loop OVR 0x42D9, a creature's step OVR 0x13C80 (tpov_008D:0748), ECL CALL $B200 (compared as 0x3201) with $03DE (DS:8B66) = 8 (OVR 0x3905) **or any value but 10** (0x3920) | ECL: PoR's CALL $BA03 (OVR 0x3AC6, DS:84CC) plays the step for 8, Fireball for 10 and nothing else; Curse the step for any value but 10 |
| 25C4 | 11 | 10 | Fireball (47) cast OVR 0x2F4D5; ECL CALL $B200 with $03DE = 10 (OVR 0x3915) | same |
| 25C6 | 12 | 11 | missile routine OVR 0x15F63 (its entry) and 0x16032 | moved (below) |
| 25C8 | 13 | **12** | the introduction OVR 0x809 (tpov_0039:0632; PoR 0x6FB), after the `title` picture is drawn | **new**: PoR never plays tune 12 |
| 25CA | 14 | 13 | nothing | as PoR |

- **Missile routine** (tpov_008D:2BF1, OVR 0x15F59; read again s151): tune 11 (25C6) plays at its entry (PoR: tune
  5 when the missile leaves, tune 11 when it arrives). The second cue comes **before** the flight `tpov_00ed:1aa4`,
  picked by the **item's type** (+0x2E of the record passed in: the ammunition, or the weapon of type 0x2F / 0x65;
  the near call OVR 0x15D24 is the direction `:29bc`, which only picks the arrow's picture): the arrow types 9, 15h,
  1Ch, 1Fh, 49h, 64h → 25C6 again (0x16032), 2 / 7 / 14h → 25C0 (tune 8), 55h / 56h and 2Fh / 62h / 65h → 25BA
  (tune 5), any other → 25C0. Nothing is cued after the flight: the second tune restarts the voices at once and is
  the one heard through the flight. The Client did PoR's order (tune 5, the flight, tune 11) until s151:
  `Fight.MissileFlightCotab` / `CotabMissileCue` (test `SoundHookTests.A_curse_missile_cues_twice_before_its_flight`).
- **Curse adds** tune 12 (the title) and plays tunes 0 / 1 commands (silence, gate on) and the stop around loads.
  **Curse drops** the bump's impact and every auto-stop cut. Tunes 13–20 are still never played; the cue table
  still ends at tune 13.
- **D, the demo fight (s151; DOSBox-X EGA 3000 cycles, `CURSE.CFG` sound letter P, `[mixer] nosound=false`,
  `[speaker] pcspeaker=true` through `CONF_EXTRA`, recorded from its own null sink with `parec`; the Client
  `--sound speaker`, `client_xvfb.sh audio` (stereo 44.1 kHz); both seeded as in `cotab-start-menu.md` "The demo fight
  with one seed": `cotab_dosbox_game.py --seed0`, `--seed 0 --combat-seed 0`, `d` at the first title; edges compared
  by script, a level above half the peak).** The same sounds in the same order on both sides (DOSBox-X / Client):
  step one 27.46 ms pulse / 27.46; Grendel's sling: tune 5 (25BA) heard from the missile's start, 633.6 ms in
  DOSBox-X, where the flight lasted until the miss 0.97 s later, cut at 435 ms by the miss in the Client (its flight
  is shorter: machine time, section 2.4); miss (tune 8) 37.5 ms at 1225 Hz / 38.0; impact (tune 6) 274.5 ms, 290 edges,
  ~596 Hz / 273.4, 290; body (tune 4) 743.5 ms, ~98 Hz / 743.6; damage (tune 2) 147.3 / 147.9 ms; after the fight
  the introduction's tune 12 (25C8) 452.0 / 452.0 ms, 86 edges each. Edge for edge the tunes agree to 0.02–0.4 ms
  except where a divisor changes: there one half period stands on one side of the change in DOSBox-X and the other
  in the Client (1–3 places a tune, a 1–2 ms shift), the phase of PIT channel 2 against the timer tick, which the
  program never resets (the timer stays installed): machine state, settled by rule (b) as section 2.4's onset phase. The
  steps of a creature's walk on the combat map came 97–283 ms apart in DOSBox-X (drawing time: no Delay (`root:868c`,
  `:57f9`) in `tpov_008d:0748`, the AI step `tpov_005a:09d1` or the party's move `tpov_0057:0b26`) and one frame
  (17 ms) apart in the Client, where the restarted step tune sounds as a short buzz instead of separate clicks. The
  Client had waited for each Curse tune's end (up to 0.5 s) since s150, PoR's auto-stop wait, which Curse's command
  does not have: removed s151 in `ClientAudio.Cue` (and the QoL Instant skip, which dropped the missile's second
  cue). The walk is held at the program's pace (s151, the s119 / s123 rule, not s40's: Curse's sound command never waits,
  so there is no other pace to play): `CombatChooser.CotabAiStepInstructions` = 120,000 instructions per AI step,
  40 ms at 3000 cycles, before each step's sound, seen or unseen, kept on a due-time clock so whole-frame pauses
  average out (an overrun carries, never more than one step's time). Derived from DOSBox-X, not counted (the step's drawing runs through the picture buffer with the
  creatures' own icons; the AI's target search `tpov_005a:0db1` and step `:09d1` have no delay: `:1269`'s and
  `tpov_00e3:0e47`'s holds come only with a key or an effect message): an unseen dragon's steps 38–42 ms apart, Rustle's
  plain steps 34–38 ms. **Drawn steps (s151):** a step drawn mirrored (facing 4–7, START 0x464:0x15C7's
  mirrored copy; that the copy is what costs is inferred from the times, not read in the drawing routine), one that
  scrolls the view, or the dragon's 2 × 2 icon takes longer, and that is the drawing's machine time too (no wait on
  the path): `CombatChooser.CotabAiDrawnStepMs` = the plain step's 120,000
  instructions + 54,000 for each cell past the first + 138,000 per cell drawn mirrored + 360,000 for a scroll with the
  mirrored cells once more, at 3000 cycles. Fitted to DOSBox-X EGA at 3000 cycles (this demo fight, step sound to step
  sound; three walks, Rustle's 9 steps, Cynthia's 6 and the dragon's 18, paired with the Client's by count; not
  counted instruction by instruction), measured / model ms:
  one-cell icons plain 34.2–38.0 (×6) / 40, mirrored 84.5 (×3) / 86, scrolled 151.7 / 169.0 / 160, mirrored and
  scrolled 245.0 / 245.1 / 252; the dragon plain 84.5–97.2 (×5) / 94, mirrored (stepping south) 270.4–283.1 (×6) /
  278, mirrored and scrolled 629.5 / 582. Settled s151 (rule s126 (b), drawing time is machine time; the fitted holds above are the 3000-cycle pace): an eastward dragon step at 211.2 ms (model 94), the dragon's first
  step back in view at 426.7 ms (the facing's own scroll `tpov_0121:0b3f` before the step, a kind not held; the
  Client holds 278), and the kinds never measured (the dragon scrolled unmirrored, other icon sizes: the same terms
  are applied). The Client after the change (sound log, placed samples): every paired step within
  a frame of DOSBox-X but those two (e.g. Rustle 40 / 40 / 86 / 160 / 40 / 40 / 167 / 40 against 34.2 / 37.6 / 84.5 /
  169.0 / 38.0 / 34.2 / 151.7 / 38.0). **The broken restart (s151, fixed):** the step tune turns the speaker's gate
  off on its 8th tick (33.8 ms); a restart before that tick leaves the gate on, and the PIT's running half-cycle
  carries the old tune's later counts (5.1 ms high, 5.2 low, 6.7 high, the s151 capture's fragments; restarts 16–28 ms
  after the last always break, at 33.3 ms it depends on the tick's phase, from 34.2 ms, DOSBox-X's shortest, never:
  `SoundCallTimelineTests`). The cause: the pace's pauses end on frames, so the steps' sounds came 33 / 50 ms
  apart around the 40 ms due time; the fix confirmed by the capture: the step's sound is placed in the audio at its
  due time (`ClientAudio.NextCallLate`). With it a second hazard is removed, not seen alone in a capture: a cue was
  applied at the render cursor, two or three 60 Hz buffers ahead by a varying amount, so a gap could shrink by a
  buffer (16.7 ms); `SoundCallTimeline` places Curse's calls keeping their time gaps (never before the cursor, at
  most the output's 3-buffer lead later, a call 0.25 s after the last at the cursor as before). A first run with the
  timeline alone still broke 6 of 53 steps, all placed 33.3 ms after the last. Rerun (same seed,
  Client audio, 53 steps in the capture): every step one whole 27.46 ms pulse; the shortest placed gap 40.0 ms. The other cues land as before (a call after a pause at the
  cursor). **D, exploring (s151; the same DOSBox-X set-up, save A: title
  Return, any wheel answer, L, A, B, Return, Return; party at 7,13 in the closed opening room):** a refused step (Up
  into the walls, ten times) sounds nothing (no bump tune in Curse, section 6.3); each turn is one 27.46 ms pulse; Ctrl-S
  off, two turns silent, Ctrl-S on, two turns heard again (as root:6812 reads). The Client (save A, the same keys
  through `client_xvfb.sh`): no sound on the refused steps, the turn pulse 27.46 ms. Its Ctrl-S, settled s151: xdotool
  lets Control_L go 12 ms before `s` (xev on Xvfb), so a frame saw `S` alone with the key still down and the Client
  took it as a new S press (Search) after the Ctrl-S had muted; a key held through a modifier change is no press
  (`ActionInput.HeldThrough`, as the BIOS types a key only when it goes down; test). Rerun with a shot after each key
  (L, R, R, Ctrl-S, L, L, Ctrl-S, R, L, L): all ten keys taken (E → N … W as the keys say), Search never on, six
  turn sounds logged: the three before the first Ctrl-S and the three after the second; the two between are muted,
  as in DOSBox-X. The earlier run's missing cues were those muted turns plus one Right it never took (its facing
  ended N, not E), not a sound fault. Exploring pace at 3000 cycles (s151, save A, the same keys, key down to the screen's
  change, frames grabbed at ~2000/s on both sides): a turn 148–150 ms in DOSBox-X against 23–29 ms in the Client (the
  same 4391 / 1346 changed pixels), the step west into 6,13 165 ms to the view against 87 ms. The Client is the faster
  one on these keys (a walk after a camp itself was not measured). Whether the exploring view's drawing time should be
  held at 3000 cycles, as the fight's steps now are: no, the user kept the Client's faster pace (s152,
  `docs/decisions-log.md`).

### 6.4 Module and engine

- The Curse importer writes `audio/dos/pcsound.json` with PoR's reader (`PorSoundDriver`, by code; `CotabSound`):
  `driver` `por-1.3` (the same sequencer), `commands` **`cotab-1.3`**, `cueTable` 0x25AC and the 16 `cueWords`
  themselves (Curse's module has no `rules/program.json` to read them from).
- Engine: `PcSoundPlayer(…, unit: PcSoundCommandUnit.Cotab13)` (`PorSound.Unit`, `GameModule.Sound()`,
  `CotabGameDirectory.Sound()`): `StartUp()` installs and leaves the timer, `Cue`/`Command` program at once,
  `BeginResident`/`EndResident` do nothing, 255 uninstalls, 15 and refused words are ignored. The Client runs
  `StartUp()` whenever it makes a player (`ClientAudio.SetDevice`: the program's start-up, START 0x126 on Curse,
  0x45B2 on PoR). Until s150 it never did, and since Curse's command never installs the timer, Curse's PC speaker and
  Tandy were silent (Xvfb s150: a step from save A peaked at 0 before, 10,875 after). Ctrl-S is the Client's mute:
  turning sound back on makes a new player, which runs the start-up again. The install after each overlay load in
  COMBAT (CS:00D4, after command 255) cuts whatever sounds: `ISoundSink.OverlayLoad` (s151, section 6.2). Not followed:
  the DAX loader's command 0 before each block read (root:64A8, its ledger row N), settled by rule (b) where work comes
  between the cue and the read (section 6.2 "Disk loads"; no script sounds right before a read: the s151 scan there).
  `Cue` for Curse's unit goes through `SoundCallTimeline` (s151, section 6.3 "D, the demo fight"): placed in the rendered
  stream at its time, so restarts keep their gaps.
- Amiga Curse's sound: section 8 (another port, its own players).

## 7. Open `[?]`

- Settled s173 by rule (b), kept for the record: the auto-stop onset (the BIOS clock's phase, up to 55 ms, section 2.4
  "Cast tunes in flight"), the speaker's analogue filter, the one repeated audio chunk in a Client capture (section 2.4
  "D, spell casts"), machine-time lengths (section 2.4 "D, fights"; user, s40), the Amiga's PAL machine and its
  note-start delay (section 5.6 "Note starts").
- Settled s173 by reading: the Amiga callers' routines in hunks 4, 16 and 19 (section 5.3 "Cues"); PoD does not share
  this driver (section 2.4: The Audio Solution's drivers and its own music driver), so tunes 12–20 are PoR's and
  Curse's only.
- SotSB (section 9): the Covox synthesis checked against no emulator (none has a Sound Master; section 9.6 "Card
  synthesis"; its clock, its duty, its I/O ports and the SID's cutoff settled s173); the missile cue's place against
  the flight. The 42h writes in Tandy runs, the title waits' key and the loader's commands 0 / 1 were read s173.
- SotSB Amiga (section 10): the MX paths `SECRET.MX` never reaches (controllers, bend, program change, meta events,
  tempo ramps, portamento, the API's sample voices) are unused by the game (s169); the no-MX fallback (read s169) is a
  machine artifact; the key beep and Ctrl-T ported s169 (section 10.1);
  (h0:fc12 and the four other 255 callers placed s173, the title's track 0 stopping at h0:176a6); the audio.device timing model (a write's start and end against the hardware's double buffer) is a
  model, not read; above 6 kHz the FS-UAE capture is 7 dB lower than the render (section 10.4).
- Curse (section 6): closed s151 (the missile's second cue by the item's type, the unit heads, the Ctrl-S set {0, 1}, the
  overlay-load cut in COMBAT ported, the demo fight checked in DOSBox-X, section 6.3; the DAX loader's command 0 settled by
  rule (b), no script sound right before a read (scan), section 6.2 "Disk loads"; the broken restart fixed, section 6.3). The drawn steps'
  two outlying times (211 ms, and 427 ms after the facing's own scroll), the kinds never measured (the dragon scrolled
  unmirrored, other icon sizes) and the mirrored copy as the cost (inferred from the times) are settled s151 by rule
  (b): drawing time is machine time, played by the fitted holds at the 3000-cycle pace (section 6.3 "D, the demo fight").

## 8. Curse of the Azure Bonds Amiga v1.0 (P)

Read s139 from disk 1's program `Curse` (3 hunks: code h0, data h1, BSS h2; Aztec-style small data: the start-up
`lea h1+0x7FFE, a4` at h0 +0x43C50, and every call `jsr d16(a4)` goes through a `jmp abs.l` table in h1). Ghidra:
`~/snap/ghidra/common/cotabamiga10` (retrore, image base 0x10000, `h0:XXXX` = hunk 0 offset); Ghidra finds few of
the A4-table callees, so the routines here were read with capstone and a script that resolves the table. **Another
port**: nothing of PoR Amiga's players (section 5); its own files `SOUNDS.GLB` and `CURSE.SLB` on disk 1 (`DISKA/`).

### 8.1 The dispatcher (h0:2ed98)

`Sound(word)`: words 0..18 and 255, anything else returns. The words are the DOS program's (section 6.3): every caller pushes
the word the DOS call site pushes (cast 2, Lightning Bolt 8, Fireball 11 at h0:30650 / 30644 / 30638, as OVR 0x2F4EF /
0x2F4E4 / 0x2F4D5 …).

| Word | What |
|---|---|
| 0 | sound off, when on (h0:2f044: the flag A4−0x4620 := 0, then the four volumes 0 and DMACON off, h0:42456) |
| 1 | sound on, when off |
| 2–12 | sample word − 2 of `SOUNDS.GLB` (section 8.2) |
| 13 | PlaySong(0): the title song (DOS: tune 12, the introduction, h0:2126c) |
| 14 | the battle fanfare (h0:2ee2e), at the fight start h0:5612 after word 255 |
| 16, 17 | PlaySong(1), PlaySong(2) |
| 18 | wait while a song voice is active, running the sequencer (h0:2ef54) |
| 255 | stop the songs (h0:3a898) |
| 15 | nothing (DOS: the exit countdown, copy protection) |

Callers of the Amiga-only words: 14 at h0:5622 (the fight start, before the battle-begins line); 16 at h0:2d8e8 (the
loot routine h0:2d8d2, first thing after its set-up, before it builds the loot menu line) and at h0:2ca6c, the end game's
spirit (s142): the animated-picture routine h0:2ca1c(row, column, flag, picture, frames) plays word 16 when the game
state word +0x99FE is set, which the end game sets around picture 0x4D (h0:134d2, after the page telling the party the curse is
gone; DOS's area word 0x3FE, `CotabEndAnimation`), and the flag A4−0x62CE (shown once) is clear:
word 16, the last frame drawn at (3, 3), a delay of 300 (h0:2c972: 300 × 72 / 1000 ticks of the 72 Hz clock, the
fraction rounded up with Random(1000)), the picture's cells (3, 3)–(14, 14) filled with pen 3 (EGA 12, light red;
h0:3ee0e, cell coordinates 0x1F40 + 4 × cell) on drawing buffer 0, then word 18. The Amiga draws no recolour passes.
The Client sends word 16 as the spirit's page opens and word 18 after its passes (the DOS recolour stays the picture's);
17 at h0:2dec0 under the party-destroyed message, then 255 after the key (h0:2ded6);
18 also at h0:56ac (fight start; no song is playing by then). The DOS words 0 / 1 around disk loads are not sent by
the Amiga port (its loader has no sound call).

### 8.2 Samples (`SOUNDS.GLB`, the player h0:42056)

- **File**: "GLIB", a long (file size), a word count (11) at 8, the type "DIG8" at 12, count + 1 long offsets at 16
  (the last = the size); byte 10 = compression, byte 11 = index flag, the art libraries' container
  (`cotab-amiga-art.md` section 1). Entry: a word **rate** (7418 for all eleven), a long length, the signed 8-bit samples
  (lengths 6760, 7120, 10560, 5824, 8960, 2240, 4032, 2272, 185, 7264, 460; entry 8's odd length pads its slot to 192).
- **Load**: word 2..12 reads entry word − 2 from the open file into a 0xE000-byte buffer (h0:3cd4e, GLIB checked).
- **Play** `h0:42056(1, entry)`: only with the sound flag set. Period = (3 579 545 + rate / 2) / rate = **483** (the NTSC
  colour clock; on a PAL machine the sample plays at 3 546 895 / 483 = 7343 Hz). A sample still playing is aborted
  (AbortIO on both requests), min(0x2C00, length) bytes are copied to chip memory, then one audio.device CMD_WRITE each
  on **channels 0 and 1** (left and right: the same sample on both), volume **0x2D** (45 of 64), one cycle. The count
  argument (1) repeats the play with a key check between (h0:39c98). The program does not wait for the end.
- Engine: `CotabAmigaSound.PlaySample`: Paula channels 0 and 1 from the copy, DMA off when one cycle has played
  (audio.device's end; an odd length plays its whole words: the last byte at most, inaudible, rule (b)).

### 8.3 Songs (`CURSE.SLB`, the sequencer h0:3ac12, the music task h0:3ff8e)

- **File**: "SLBR", a long (size), the song count byte (3) at 8, then count + 1 big-endian words from 10: each song's
  offset from the end of this table, the last the songs' total size (h0:3a9b6). Song: a word **tempo**, a byte
  **velocity**, a byte **voice count** (3 in each), 5 words: each voice's offset from the song's byte 14.
- **Clock**: the music task (`Music.task`, h0:3ff8e) asks timer.device (UNIT_MICROHZ) for 10 000 µs, then reads the
  system time as seconds × 200 + µs / 5000 (h0:3f89e: **5 ms units**) and runs the sequencer pass with it.
- **Start** `h0:3aaee(n, now)`: each voice: velocity from the header, state 3 (off), tempo divisor
  **105 · tempo / 24 000** (h0:3a93a; song 0: 0x4800 → 80), remainder 0, next time = now.
- **Pass** `h0:3ac12(now)`: each of the 5 voice slots whose time ≠ 0 and ≤ now takes **one** event:
  - state 0 (a repeated note's gap): the note stops, state 3, time + 1;
  - command pairs (byte > 0x80, ≠ 0xFF): **0x81 x** stops the note (state 3) and stores x in a per-channel byte that
    nothing reads; **0x84 x** velocity := x; others skipped;
  - **0xFF**: the voice ends (time 0, note stopped);
  - a note or rest **(n, code)**: duration (h0:3a962) = 0x6900 >> (code & 7), × 1.5 with bit 3 (halved first), ×
    k / (k + 1) with k = (code & 0x30) >> 3 (quotient first); time += duration / divisor, the remainder carried (a
    full divisor adds 1). n = 0x80 is a rest (the note stops). Else the note sounds unless the voice is tied on
    (state 2) or the music flag A4−0x1A28 is clear (a note still sounding is stopped first). Code bit 6 ties it to the
    next note (state 2); a next note of the same pitch makes a gap: time − 1, state 0; else state 1.
  - When a voice ended and no voice is left: the loop song A4−0x1A2A restarts, else the channels are silenced. Every
    caller leaves the loop song at −1 (PlaySong h0:3abca keeps it; h0:3aabe, the looping start, has no caller): **each
    song plays once**. Lengths (engine): song 0 104.6 s, song 1 3.88 s, song 2 2.15 s.
- **Notes** (h0:425f8 → h0:424b8), Paula written directly, voice v on channel v (voice 4: nothing). Period = the table
  at A4−0x50FA (12 words: 760 717 677 639 603 569 537 507 479 452 427 403) for n mod 12, shifted left (lower octave)
  or right by n / 12 − 5, at most 2. Then by period: < 375 waveform A (18 bytes, 9 words) at the period; < 750 B (54
  bytes) at (period + 1) / 3; else C (108 bytes) at (period + 3) / 6; volume velocity / 8 + 3; DMA on (the channel's
  new waveform takes effect at its next reload, the hardware's way). Period or velocity 0: volume 0, DMA off. The three
  waveforms (A4−0x50E0, −0x50CE, −0x5098) are single sawtooth cycles at three resolutions, copied to chip memory at
  start-up (h0:42290), which also sets every channel to waveform A, length 9, period 250, volume 0.
- **The flags**: A4−0x4620 the sound flag (notes and samples; start-up 1); A4−0x1A28 the music flag (only the key beep
  h0:39d72 clears and sets it).

### 8.4 The fanfare (word 14, h0:2ee2e) and the beep

Silence, then five chords on channels 0–2 through h0:424b8 at velocity 0x7F (volume 18): (0x2F8, 0x7EC, 0xBE0),
(0x1FB, 0x5F0, 0x7EC), (0x17C, 0x3F6, 0x5F0), (0xFD, 0x2F8, 0x3F6), (0xBE, 0x1FB, 0x2F8), each held 2 × 7 ticks of the
72 Hz clock (h0:39d3c; h0:3f83a = seconds × 72 + µs / 13 888), the last 8 × 7, then silence: 1.56 s, which the program
waits out (running the sequencer and flushing keys at the end). The beep h0:39d72: music flag off (h0:3a8f2(0)),
channel 2 period 0x12D velocity 0x7F until the clock is 5 past its reading at the call, off until 6 past, music flag on.
Callers (s142): the text prompt h0:3a1xx (a mouse click h0:3a266; Return on an empty field h0:3a2b0; a key outside
0x20–0x7E or past the field's length h0:3a354), the number prompt h0:3a41a (a value out of range, h0:3a4bc), the yes/no
prompt h0:3a712 (when it opens h0:3a738, a key other than Y / N h0:3a77c; h0:3a6dc after a message with the flag
A4−0x56E0), and the insert-disk requester h0:3b256 / h0:3b07c (h0:3b1dc, h0:3b294; a machine artifact, not the
Client's). Ported (`CotabAmigaSound.Beep`): the Client beeps on the Amiga device when its text prompt refuses a key
(`TextRequest.Refused`); the Client's prompts are DOS's, so the Amiga-only refusals (an empty Return, the yes/no
prompt's) have no place to sound.

### 8.5 Engine, module and Client (s139)

- Import: `goldbox-import cotab GAMEDIR OUTDIR --amiga AMIGADIR` (the unpacked disk 1) writes
  `audio/amiga/cotab-sound.json` (`CotabAmigaSoundImport`: the files, and the program checked at the A4 load and the
  four table reads h0:422c6 / 422ec / 4230e / 4261c).
- `CotabAmigaSound` (Core): the dispatcher, the sample player, the sequencer at 10 ms passes on the 200 Hz clock, the
  note routine and the fanfare, through `PaulaSynth` (PAL clock, the A500 output stage). Tests:
  `CotabAmigaSoundTests` (`GOLDBOX_COTAB_AMIGA_DIR`); `goldbox-tools cotab-amiga-sound` renders words to a WAV.
- Client: SOUND AMIGA on a Curse module with this file plays it: the DOS cues by their words (the gate words 0 / 1
  dropped), PoR's Amiga song hooks ignored, and the Amiga-only words at the fight start (255, 14, waited out), the loot
  routine (16), the party destroyed (17, then 255 after the key), the end game's spirit (16, then 18) and the key beep.
- **D (FS-UAE 3.2.35, A500 PAL, Kickstart 1.3, disk 1 + 2, no input; s139):** the program boots into the title and
  plays word 13, then runs its demo. The recording's title song against the engine's render of word 13: the same notes
  frame for frame (semitone spectrogram, alignment correlation 0.92), the same pitch (a long note 779–780 Hz in both),
  and no tempo drift (the two stay within 50 ms over 95 s: the music task's 10 ms requests add nothing measurable). The
  demo's ambush fight opens with the fanfare (correlation 0.978 against the render of word 14, chords and holds); its
  short sounds are words 10 (the step, sample 8) and 12 (sample 10), the same on both sides. The Client plays as a PAL
  A500, as the capture.
- Word 16's second caller (the end game's spirit) and the beep's callers read s142 (section 8.1, section 8.4).


## 9. Secret of the Silver Blades DOS v1.3 (P, E)

Addresses: `root:xxxx` = offset in SotSB's EXEPACK-expanded `START.EXE` (sotsb13 Ghidra project); the sound unit and
driver are segment **0x07E4** (image 0x7E40), so CS:xxxx = root:(0x7E40 + xxxx); DS = DGROUP 0x0DE2; OVR = SotSB's
`GAME.OVR` file offset (`bin/sotsbaddr` converts). Read s154.

### 9.1 What SotSB plays

- **Configuration** (`BLADES.CFG`, read in root:23e5; the installer's menu "SOUND TYPE: [1] AdLib [2] Tandy 1000
  [3] PC speaker"): the sound letter `A` → mode **2** (AdLib), `T` → **3** (Tandy), `P` → **4** (speaker), else **5**
  (off); mode DS:741A, saved mode DS:741B, timer-wanted flag DS:741C.
- **Sound effects**: PoR's PC-speaker / Tandy driver in START.EXE with SotSB's tunes (section 9.2) behind Curse's sound unit
  (section 9.3). The AdLib mode has no AdLib effects: the command routine sends every tune to the Tandy programmer in mode 3
  and to the **speaker** programmer in any other mode but 5, so `A` plays the effects on the PC speaker.
- **Title music**: `SOUND.DAX` (section 9.5), a separate music driver and song, played only during the title sequence.

### 9.2 The driver and its data (P, E)

- PoR's driver (found by `PorSoundDriver`'s code signatures; every tune checked port for port, below): timer install **CS:344E**
  (root:B28E), uninstall CS:3483 (root:B2C3), interrupt CS:34BC, speaker programmer CS:3814 (root:B654), Tandy
  programmer CS:3880 (root:B6C0), gate CS:38EC (root:B72C, byte CS:014E). Divisor 5041, BIOS chain every 13 ticks,
  voice records 0x30 bytes, current tune CS:0140, chain count CS:0118.
- Data **CS:0118 – CS:344D** (0x3336 bytes; Curse 0x11A5). Song table A CS:04A0, B CS:0508: **13 tunes** (0–12;
  PoR and Curse 21). Speaker voices CS:016E, Tandy voices CS:0308.
- Against Curse (E, `por_sound_oracle.py` on both games, 600 and 3000 ticks): speaker tunes 0–11 write exactly
  Curse's ports; speaker tune 12 differs (2787 ticks audible, 11.8 s; Curse's 107; no caller, section 9.4). On the Tandy,
  tunes 0–11 write Curse's Tandy (C0h) values tick for tick; SotSB's ticks also write PIT channel 2 (42h, a rising
  count) while the speaker gate stays closed (61h = 0), so nothing more is heard (read s173, and checked under the oracle: the
  interrupt runs the speaker's sequencer CS:3549 (root:B389) and then the Tandy's CS:35BE (root:B3FE) on every tick
  while a tune is current (CS:0140), whatever the device. SotSB's START.EXE ships speaker voice records 2 and 3
  (CS:01CE, CS:01FE) non-zero (+0 = 5030h / 1C00h, +8 = 2830h / 1800h, +0Ch = 0A00h / 5400h; Curse's are zero), and
  install does not clear them; a Tandy run never calls the speaker programmer, so they stay live: each tick adds +0Ch
  to +0Ah (the rising count) and the speaker's half writes the first live voice's +8 to 42h when the gate byte
  CS:014E is set, and that voice's +0Ah & 3 into 61h bits 0–1, which stay 0 (the steps are multiples of 100h), so the
  speaker stays off. The engine runs the driver's own image bytes, so it does the same (`SotsbSoundTests`, every tune on both devices);
  only the C0h writes sound). Tandy tune 12 never sounds. So **SotSB's effects sound as Curse's**; the larger data
  is speaker tune 12.
- E: fixture `sotsb/program-v1.30/sound_driver.json` (every tune on both devices, three tune-over-tune cases);
  `SotsbSoundTests` runs the importer's data through `PcSoundDriver` against it.

### 9.3 The sound unit: Curse's (P, E)

| Entry | What |
|---|---|
| CS:0000 | the 32-byte set constant (bits 0–15 and 255), as Curse's |
| CS:0020 (root:7E60) | **Sound command(cmd)**: the set test refuses cmd outside 0..15 / 255. 0: tune 0 on the Tandy then the speaker; 1: gate on; 255: tune 0 on both, timer uninstall (CS:3483), DS:741C = 0; 15: the exit countdown (DS:67B6's word = 5000, CS:011C); 2..14: tune cmd − 1 on the Tandy in mode 3, on the speaker otherwise. 0, 1, 255 and 2..14 do nothing in mode 5 |
| CS:00CB (root:7F0B) | **Install**: DS:741B = mode, DS:741C = 1; unless mode 5: timer install, tune 0 on the speaker then the Tandy. The timer stays |
| CS:00FB (root:7F3B) | unit init: DS:67B6 → CS:011C (the exit countdown word), cleared |

- Curse's unit with SotSB's mode numbers: no auto-stop, the timer resident from the start-up (install at root:0196),
  every tune plays to its end or until the next command. E: fixture `sound_commands.json` (`por_sound_oracle.py
  --commands`, 300 cases, 2174 operations, 137,606 ticks; modes 4 / 2 / 3 / 5, every word 0..21, 255, 300, the
  bracket, installs, long ticks; command 14 is replaced by another tune, below): `PcSoundPlayer` with
  `PcSoundCommandUnit.Cotab13` matches port for port, ticks, gate, tune, timer and DS:741C (`SotsbSoundTests`). So
  the module's `commands` is `cotab-1.3`; no new unit.
- **Command 14** (tune 13) points past the 13-tune song table; it has **no caller** (no push of DS:19E2 in START or
  GAME.OVR, section 9.4), so the oracle cases leave it out.
- **Ctrl-S** (root:7133, key 13h; ignored while DS:741E is set, i.e. during the title, section 9.5): sound on → DS:741B =
  mode, command 0, mode = 5; sound off → if DS:741B is in the set CS:0214 of root:7133's segment 0x06EF (`18 00 …`:
  **{3, 4}**), mode = DS:741B and command 1. So after Ctrl-S in the **AdLib** mode (2) sound stays off for the rest of
  the session (2 is not in the set); Tandy and speaker toggle as in Curse. The Client's Ctrl-S is its own mute, also
  under ADLIB (s169): nothing to follow. The stop command root:6EF0 restores mode = DS:741B and sends command 255.
- **Disk loads**: the DAX block loader root:6D00 sends command 0 before a read and 1 after (root:6D32 / :6D74 /
  :6E46 / :6EA5), as Curse's root:64A8; settled by the same rule (b) as Curse (section 6.2 "Disk loads").
- **Overlay-load brackets**: "if DS:741C: command 255; …; if not DS:741C: install CS:00CB" in the start-up (root:028E
  – root:03B3) and in COMBAT `tpov_0050:1a60` (OVR 0x26BF – 0x2906, 14 pairs): one bracket before the branch (a
  branch on the party record's +0x3F8 has none after it, `tpov_0066:0060`; the +0x6D8 / +0x5C4 branches and the
  after-combat step have one before and one after); in the fight branch the second bracket encloses the after-combat
  step `tpov_0072:17b8`, then a third follows, as Curse's `tpov_003c:17e4`. The engine: `EncounterHost.Combat` brackets
  for SotSB as for Curse (s154; `EncounterHostTests.Sotsbs_combat_cuts_the_sound_around_its_unit_loads_as_curses_does`).
  Which of SotSB's COMBAT branches the engine follows (the +0x3F8 one) belongs to the COMBAT port, not read here.

### 9.4 Cues and callers (P)

Cue table **DS:19C4**, the same 16 words as PoR's and Curse's (255, 0, 1, 2 … 14), found by the same shape. Every far
call to CS:0020 pushes a cue word (scan of START and GAME.OVR for `push [19xx]; call 07E4:0020`), except the title's
command 255 (OVR 0x64D, `tpov_0047:057b`, an immediate):

| Cue (DS) | Word | Tune | SotSB callers | Against Curse |
|---|---|---|---|---|
| 19C4 | 255 | stop | start-up brackets root:028E–03A9; COMBAT brackets `tpov_0050:1ab4`–`:1cef`; stop command root:6F0A | same |
| 19C6 | 0 | silence | root:0429; DAX loader root:6D32; Ctrl-S off root:71B9 | same |
| 19C8 | 1 | gate on | DAX loader root:6D74 / 6E46 / 6EA5; Ctrl-S on root:71DF | same (no code-wheel caller found) |
| 19CA | 2 | 1 | cast `tpov_0113:1671` (OVR 0x2DCBC, spell not Fireball / Lightning); the hold-type per-target loop `tpov_0113:1d2f` (OVR 0x2E37A) | same |
| 19CC | 3 | 2 | effect message `tpov_0151:2799` (OVR 0x3A8EA); `tpov_00a4:325a` (OVR 0x13F25): Delayed Blast Fireball going off (`tpov_00a4:30b1`, effect 0x64's handler), after the redraw, before the four frames (read s173) | effect message same; the blast is SotSB's |
| 19CE | 4 | 3 | effect message `tpov_0151:278e` (OVR 0x3A8DF) | same |
| 19D0 | 5 | 4 | the body routine `tpov_018b:0deb` (`:0dfc` / `:0e99`, OVR 0x425CC / 0x42669; read s173: PoR's 0x3154B line for line, out of a fight the cue and the wait, in one the body list, picture, body entry and cue; callers the hit `tpov_00c9:02d5`, `tpov_0145:0000`, `:1d84`); the swallow `tpov_00a4:1c26` at `:1d49` (OVR 0x12A14), before the eight-step picture (read s173) | same; the swallow is SotSB's |
| 19D2 | 6 | 5 | missile `tpov_00c9:29cb` (OVR 0x178B5), item types 1Ch / 1Dh | the item types differ (below) |
| 19D4 | 7 | 6 | the attack `tpov_00c9:11dd`: `:1234` (OVR 0x1611E; the helpless-defender branch, before its loop) and `:14d7` (OVR 0x163C1; each hit, before `tpov_00c9:014c` and the hit `:02d5(1, …)`) (read s173) | no other caller: no bump, as Curse |
| 19D6 | 8 | 7 | Lightning Bolt cast `tpov_0113:1666` (OVR 0x2DCB1) | same |
| 19D8 | 9 | 8 | attack with no hit `tpov_00c9:15a8` (OVR 0x16492; no hit flag after the loop, before `:02d5(0, …)`, read s173); missile `:297e` (item types 2, 3, 6) / `:2a0c` (any other) | the item types differ (below) |
| 19DA | 10 | 9 | step: ECL CALL $B203 with $A4B0 = 8 or any value but 10 (`tpov_0050:3489` / `:34a4`); area loop `tpov_0050:4084`; a creature's step `tpov_00c9:08c6` (in the move `tpov_00c9:06f7`, after the icon is drawn on its new square, read s173); the move `tpov_00d6:07c9` (`:07d0`, then `root:ba2e(50)`), the turn left (`:0b65`, key 4Bh) and `:0bb4` | same |
| 19DC | 11 | 10 | Fireball cast `tpov_0113:1657` (OVR 0x2DCA2); ECL CALL $B203 with $A4B0 = 10 (`tpov_0050:3499`) | same |
| 19DE | 12 | 11 | missile `tpov_00c9:2872`: at its entry (`:287c`) and again for item types 5, 7, 0Ch, 1Eh, 42h (`:2950`) | the item types differ (below) |
| 19E0 | 13 | 12 | nothing | Curse: the introduction's tune 12; SotSB's title plays `SOUND.DAX` instead |
| 19E2 | 14 | 13 | nothing (past the song table, section 9.3) | as Curse |

- Read s154: the cast (`tpov_0113:1403`: spell 2Fh Fireball → 19DC, 33h Lightning Bolt → 19D6, any other → 19CA),
  the CALL $B203 pick, the effect message pair, the move and the turn, the missile routine. Read s173 (sotsb13): the
  body routine, the attack's impact and miss and the creature's step, each in the routine Curse has (so the Client's
  Curse-shaped cues stand), and the two `tpov_00a4` callers: SotSB's own Delayed Blast Fireball blast (tune 2,
  `EffectHandlers.SotsbBlastGoesOff`) and the swallow (tune 4, `SotsbSwallow`), both now cued by the engine and pinned
  in their oracle tests (`SotsbSpellProgramTests`, `SotsbMovesProgramTests`). So the game cues follow Curse's, without
  the introduction's tune 12, plus those two.
- **The missile's second cue** (`tpov_00c9:2872`, read s154): tune 11 at the entry, then by the item's type (+0x2E):
  42h, 5, 7, 0Ch, 1Eh → tune 11 again; 2, 3, 6 → tune 8; 1Ch, 1Dh → tune 5; any other → tune 8. Curse's sets
  (`Fight.CotabMissileCue`, section 6.3) are other numbers: SotSB's item types are its own (`ITEMS` differs). The SotSB
  fight uses its own mapping (`Fight.SotsbMissileCue`, s155); the second cue comes before the flight's call, as Curse's
  (read s155: the code after the cue pushes the flight's arguments).
- **Engine paths keyed on Curse** that a SotSB port meets (not changed s154; the SotSB fight and Client host are not
  ported): `Fight.MissileFlight` / `CotabMissileCue` (`FightProgram.Cotab`, the item types above), the cast's cues
  (`FightSpells`, game-neutral spell numbers 47 / 51), `ClientPlayer`'s CALL sound (Curse's $B200 only; SotSB's
  CALL id is $B203, the same pick as Curse's: 10 → Fireball, any other → the step), Curse's introduction tune
  (`CurseIntroScreen`, `SoundCue.Title`: SotSB never plays tune 12).

### 9.5 `SOUND.DAX`: the title music (P)

- Two DOS DAX blocks: **block 1** (11,964 bytes) a music driver, code and data, loaded paragraph-aligned and entered
  at +0x100 as a far call (`push bp; … mov ax,cs; add ax,2B0h; mov ds,ax`: DS = CS + 0x2B0) with (word, word,
  function); **block 2** (2,684 bytes) its song, a "parts file" with the magic `GLBR` (block 2's first four bytes;
  the driver's "Invalid Parts File" message).
- Functions (dispatch at +0x349): 0 init with the song (the option list is empty: output and port detected), 1 play
  song N, 2 busy, 3 stop. Outputs (the option names it parses): 0 `psnd` PC speaker, 1 `tsnd` Tandy, 2 `adlib`,
  3 `cms` (Game Blaster), 4 `innov` (SSI-2001), 5 `covox`. With no option the driver **detects** (+0x285D): AdLib,
  then CMS, Innovation, Covox, then Tandy (two checks, +0x2CC / +0x2E6, read s155 below), else the PC speaker. The
  program passes no option, so the music plays on the best device found, **whatever the configured letter**, unless
  sound is off (mode 5). The driver reprograms PIT channel 0 itself (+0x30F / +0x324).

Read s155 (addresses: CS offsets, block 1 offset = CS − 0x100; DS = block offset 0x2A00; Ghidra project of block 1
made with `retrore load --dos-raw --dos-offset 100 --dos-entry 100`, kept outside the repo; E: `sotsb_music_oracle.py`):

- **Detection** (CS:285D, the output number in DS:022E): AdLib (CS:2584 / 2550: port 388h read 200 times, each read
  must be 0, 2, 4 or 6, an idle OPL2 status), CMS (CS:2616 at 220h..260h: a byte written to base+6 reads back at
  base+0Ah), Innovation (CS:273F at 280h..2E0h, CS:26A0: voice 3 at frequency FFFFh, control 18h (test bit) then
  20h (sawtooth), its oscillator byte +1Bh read 3000 times each (CS:265E: the reads not FFh and the zeros counted);
  found when, under the test bit, the zeros are at least twice the non-zero reads and, with the sawtooth running,
  the non-zero reads at least ten times the zeros; DOSBox-X 2026.01.02's `innova` fails it at 3000 and 1000 cycles (silent runs, rechecked on a display of its own),
  its SID being clocked only in mixer blocks, so its reads stay at one value for a block), Covox (CS:280F, CS:2790 at the ports of DS:0266, 220h / 240h / 280h / 2C0h: AY registers 7 = FFh, 0Dh = AEh,
  0Eh = 44h, 0Fh = F0h, then 2..4 from DS:0262, each written through CS:2A19, which reads the data port back and
  tries 10 times; found when registers 2..4 read back: the Covox **Sound Master**'s AY-3-8930, read s170), the Tandy (CS:02CC: the model byte F000:FFFE = FDh, a PCjr; CS:02E6: FC00:0000 = 21h, a Tandy
  1000), else the speaker. Only the speaker sets the mono flag DS:0260. The probes write to the other cards' ports
  before the output's init. A machine with an AdLib plays the AdLib: the AdLib is probed first and the program passes no
  option (read above), and DOSBox-X confirms both halves (s169 "AdLib check": the AdLib played; s170 "Card check",
  sound letter `P` with the AdLib off: the CMS played, so the letter is not consulted). The Client has no probe: its
  sound setting picks the output.
- **Init** (function 0): the output's init (CS:1FFF: everything off, the gate DS:04BA = 1; Tandy: port 61h |= 60h),
  the voices untimed, no repeat (DS:0276 = −1), PIT channel 0 mode 3 with divisor **4000h** (72.8 interrupts a second,
  the BIOS clock runs 4× fast meanwhile) and INT 1Ch hooked (CS:2941, its 32-bit counter CS:293D cleared); the
  output's 8 instrument parts read from the `GLBR` library (outputs 2..5 only, CS:2109); the `SLBR` song library at
  file offset **1B2h** (a constant of the init; the `GLBR` size field holds the same), the tick routine set.
- **INT 1Ch** (CS:2993): the counter + 1; on an even count the sequencer (CS:098A) with the counter; chains the old
  vector. So the sequencer runs at 36.4 Hz on a clock of 72.8 Hz.
- **Play** (function 1): song 0..2 picks an AdLib set-up (DS:0000's byte, CS:2141, AdLib only), then **song 0** of
  the library starts (CS:0948: stop everything, start, the repeat word restored to −1): the start time is the counter,
  read until it is not 0 (the first interrupt). **No repeat**: when every voice has ended the output is silenced; the
  song lasts **6151 interrupts (84.5 s)**. Busy (function 2): any of voices 0..4 timed. Stop (function 3): PIT
  channel 0 back to 65536 and INT 1Ch restored, every voice untimed, everything off (Tandy: port 61h &= 9Fh).
- **The song file** (block 2): `GLBR` library (magic, u32 size 1B2h, word −1, part count 31, the parts' sizes as
  big-endian words, the parts): parts 8·(output − 2) .. +7 are one output's instruments (0–7 AdLib, 12 bytes: two
  bytes then the OPL2 operator registers; 8–15 CMS, 18 bytes; 16–23 Innovation and 24–30 Covox, 8 bytes; Covox's 8th
  part is missing, but the Covox reads **no** part: its loader CS:0CDB ignores its arguments and fills its 8 records
  with `00 1F 0E 00`, read s170). Then `SLBR` library (magic,
  u32 size, song count byte, a byte, then count + 1 big-endian offsets from the table's end): one song.
- **A song**: +0 tempo word (big-endian; ignored: CS:0621 returns the constant **76h** as every voice's divisor), +2
  volume (7Fh), +3 part count (4), +4 the parts' big-endian offsets from +0Eh. The speaker (mono) plays part 0 on
  voice 0; every other output plays parts 1..count−1 on voices 0.. (3 here). AdLib can add echo voices (DS:0303,
  set by CS:0F2C, voices 3..5 delayed) for songs 1 and 2 only, which nothing plays (s170: the program's one play call,
  `tpov_0047:05b3` → `tpov_004b:02b9`, passes 0, and the library holds one song; "AdLib output" below).
- **Events**: byte pairs. First byte 0..7Fh a note (semitone n % 12 of octave n / 12; octave 5 is the tables'),
  80h a rest, FFh the part's end; above 80h a control read until the next note: **81h** silences the voice and gives
  it its instrument (CS:229E: the voice's own, voice 1 for voices 4..; outputs 2..5 only), **84h** volume 7Fh
  (whatever its second byte), any other (82h, 83h, 87h, 88h in the song) is skipped. The second byte of a note or
  rest is its **duration** (CS:0629): 6900h >> (d & 7), bit 3 dotted (half, × 3), bits 4–5 k = 2, 4, 6: × k / (k + 1)
  (each step in 16 bits), in 1/76h interrupts: the voice's time grows by the quotient, a remainder accumulates and
  carries one interrupt. Bit 6: tied (the next note does not sound again). A note equal to the next event's first byte
  (not tied) is released one interrupt early (time − 1, then a release tick).
- **Sequencer** (CS:098A, 6 voice records of 14 bytes at DS:02AF: time u32, stream far pointer, divisor, remainder,
  volume, state 0 release due / 1 sounding / 2 tied / 3 silent): for each timed voice whose time ≤ the counter, as
  above; a note sounds unless the voice is tied (a sounding one is silenced first) at the voice's volume.
- **Speaker** (output 0, voice 0 only): PIT count = DS:0230's table (12 words) shifted by the octave − 5 (left at most
  4), written as 43h = B6h, 42h low, 42h high, 61h = (61h & FCh) | 3; off: 61h & FCh. **Tandy** (output 1, channels
  0..2 from DS:0248's table, channel 3 from the speaker's): the count shifted likewise, then halved while ≥ 400h; C0h
  gets 80h | ch << 5 | count & 0Fh, count >> 4 & 3Fh (tone channels), 90h | ch << 5 | (15 − (volume >> 3)); off:
  count 0 at attenuation 15. Neither writes anything between events.
- E: `tools/scripts/sotsb_music_oracle.py` runs block 1 under unicorn (function 0, counter 1, function 1, then INT 1Ch
  until function 2 says 0), the detection answered as each card answers; for the Innovation and the Covox (s156) the
  probes' card tests are answered "found" (CS:26A0, the SID test per base 280h..2E0h: base 280h; CS:2790, the Covox
  register test per port of DS:0266: its first port). The cards' own read-back behaviour is not modelled, by rule
  (b): a probe's answer depends on the machine's cards, and the Client replaces the detection with its sound setting
  (`ClientAudio.Sotsb`), so only the found-card path is ported.
  The Innovation then writes the SID registers at 280h–29Ch, the Covox an index / data pair at 220h / 221h (an
  AY-style chip, registers 7, 0Dh–0Fh at its init: the Covox Sound Master's AY-3-8930, read s170, "Covox output"
  below). Fixtures
  `sotsb/program-v1.30/title_music.json` (hashes per 25 interrupts and the stops) and **`title_music_full.json`**
  (s156: every interrupt's port writes, `--full`) for all six outputs, 6151 interrupts each.
- The title `tpov_0047:0571` (called from root:01B6 at the start, root:03AE later): command 255 (the effects' timer
  out), DS:741E = 1 (Ctrl-S ignored); unless mode 5: load both blocks (`tpov_004b:0088`, the DAX loader, ids 1 and
  2), init (`tpov_004b:0246`, saves port 61h) and play song 0 (`tpov_004b:02b9`); then the title pictures with their
  waits (`tpov_0047:0000`, 15 / 50 / 50 / 60 / 80; read s173: it flushes the keyboard (root:733F), then polls
  root:7299 (a key; with DS:A64A or DS:A602 set, also the input read by root:7910 / root:7448) until the time is up; a key returns 1 and the title skips its other
  pictures and the credits and goes straight to `:006f`; the Client's `SotsbTitle.Key` does the same on a key or a
  click); `tpov_0047:006f`: unless mode 5,
  stop (function 3, port 61h restored) and free; DS:741E = 0. The install CS:00CB comes before the first title
  (root:0196) and after the second (root:03B3).
- Read s155: the init (`tpov_004b:0246`) calls function 0 with the song's far address and the play
  (`tpov_004b:02b9`) function 1 with 0, right after it (nothing between: the play starts at counter 1, as the
  oracle runs it). The waits (`tpov_0047:0000`) poll a key (root:7299) until DOS time (root:5E6B: hundredths from
  Get Time) passes n × 100: n **DOS** seconds, and DOS time runs 4× fast while the music's PIT rate is set, so the
  five waits are 3.75 / 12.5 / 12.5 / 15 / 20 s, **63.75 s** plus the picture loads (root:2CD8) and `tpov_0047:029c`:
  the title (with no key) stops the 84.5 s song through function 3: measured s169 in DOSBox-X (3000 cycles, EGA) 75.9 s
  after the first note, the waits plus the picture loads ("AdLib check" below). **Settled s170:** each wait starts its
  own clock after its picture is drawn, and nothing between them waits on a clock: the loader root:2CD8 (DAX read,
  root:6D00, decompression) and the draw root:3ABE (→ root:DC67) call no time routine (root:5E6B's only callers are
  the waits and the menu's timeout `tpov_016b:03c9`), and `tpov_0047:029c` only prints the credits (root:575D). So the
  12.2 s over 63.75 s in DOSBox-X are its run time for five picture loads and draws at 3000 cycles: machine time, not
  copied (decisions: machine artifacts); the Client's 63.7 s is the program's own timing.
  The picture loads go through the DAX loader root:6D00, which sends effect commands 0 and 1 (section 9.3) with the
  effects' timer out. Read s173: neither writes a port. Command 0 calls the Tandy and speaker programmers CS:3880 /
  CS:3814 (root:B6C0 / B654), which only fill the voice records; command 1 sets the gate byte CS:014E (root:B72C);
  ports 42h, 61h and C0h are written by the effects' tick alone (root:B389 / B3FE), which is not hooked during the
  title. So the title music's notes are never cut by a load.
- **Ported** (s155) for the speaker and the Tandy, (s169) for the AdLib, (s170) for the CMS, the Innovation and the
  Covox (section 9.6). The outputs' routines by the driver's dispatch tables (init CS:2019, shutdown CS:204F, part
  loader CS:2099, instrument CS:22BC, all-off CS:2302, note CS:23F4): CMS 1CF7 / 1D2A / 1BF1 / 1FCF / 1B02 / 1F86,
  Innovation 164F / 16FB / 16FF / 1912 / 1625 / 17EA, Covox 0C9D / 0CD7 / 0CDB / 0EB9 / 0C86 / 0D80 (the routines
  interleave: the CMS's helpers sit in CS:1998–1B75 and CS:1BF1–1FFE, the Innovation's in CS:1561–1998). Sorted s157:
  not play (the title music only, a sound device's output; the game itself plays the same on every setting).
- **CMS output** (read s170; E: `SotsbMusicTests` against `title_music_full.json` and `title_music_parts_fixed.json`,
  every interrupt): two SAA1099 at the base DS:03E0 (220h): chip 1 (channels 0..5) register at base+1, data at base;
  chip 0 (channels 6..11) at base+3 / base+2 (CS:1ACF). Init CS:1CF7: CS:1B75 (chip 1 then chip 0: registers 00h..1Fh
  = 0, 1Ch = 2, 1Ch = 1), 16h = 33h on both, the tone and noise bits DS:01DC / DS:01DE cleared. All-off (and shutdown)
  CS:1B02: 14h and 15h = 0 on both. Instrument slot i = 18 bytes of part 8 + i (CS:1BF1, DS:042A), three 6-byte
  channel records: +0 noise, +1 level (signed; negative: no tone), +2 side (−1: the amplitude in the high nibble, 0:
  both, 1: the low nibble), +3 detune (× DS:0204's step of the **channel**, 12 words), +4 semitones added, +5 level
  lost per octave above 3. Event 81h (CS:1FCF): the voice's group of three channels (DS:01E6) freed, the lowest free
  of 0..3 taken (DS:01DA), its channels given the instrument's records (CS:1C31, DS:03E2). Note (CS:1F86, voices 0..3)
  on each of the group's channels (CS:1D2E): n = note + 3 + record +4; frequency byte DS:01EC[n % 12] + detune;
  octave n / 12 − 2 kept in 1..7 (nibble pairs DS:01E0, registers 10h..12h); level = record +1 × (volume − record +5 ×
  (octave − 3), kept in 0..7Fh) >> 7, placed by +2; the tone bit when +1 ≥ 0 (register 14h: chip 1 the bits & FFh,
  chip 0 the bits >> 6), the noise bit when +0 ≠ 0 (15h). Off: both bits cleared, 14h and 15h written. A side byte
  other than −1, 0, 1 writes 1D2E's unset local (`[bp-4]`; 1E7F jumps past the three stores). Read s171: nothing in
  the handler's pass writes that slot first; the oracle's 1 is an argument push (CS:1C93) left by its first interrupt,
  since every oracle interrupt starts at the same SP. The handler (CS:2993) never switches stacks, so on a real machine
  it runs on the interrupted program's stack and the slot holds whatever the game left there: a stack leftover
  (machine artifact), kept at the oracle's 1 for the as-program comparisons. Only the part reader's bug gives such
  records (the AdLib's part 0 read as CMS); with the parts read as the engine reads them (and the oracle's
  `--fixed-parts`) the branch is never taken over the whole song (traced under unicorn). Each record places its
  channel on one side: the fixed-parts stream holds 888 left-only and 609 right-only amplitude writes, none on both.
- **Innovation output** (read s170; E as the CMS): a SID at DS:039E (280h), voice v's registers at 7v (CS:15F6). Init
  CS:164F: each voice's frequency 0, pulse width 800h, control 10h (DS:0198), envelope 0; 15h = 7, 16h = BFh, 17h = 0,
  18h = 1Fh. All-off (and shutdown) CS:1625: each control without its gate. Instrument records of 7 bytes at DS:03A0
  (CS:16FF copies 8 bytes of part 16 + i, so record 7's eighth byte lands in DS:03D8, the voices-taken bits): +0 / +1
  attack / decay, +2 / +3 sustain / release, +4 waveform, +5 level lost per octave above 4, +6 filtered. Event 81h
  (CS:1912): the voice's SID voice freed, the lowest free of 0..2 taken (CS:1594), control = +4 << 4, AD, SR written
  (CS:173F), its filter bit in DS:019B (register 17h). Note (CS:17EA): the control without gate first; then (voices on
  SID voices 0..2, volume ≥ 0) n = note + 3: frequency DS:019C[n % 12] << (n / 12 − 1, kept in 1..8); the sustain
  nibble = (+2 × (volume − +5 × (octave − 4), kept in 0..7Fh) >> 7) + 1, SR rewritten; gate on. With the clock below
  the Innovation plays a semitone above the other outputs (the program's tables; DOSBox-X plays the same pitches).
- **Covox output** (read s170; E as the CMS, the read-backs answered FFh as the oracle answers them, so each register
  write repeats 10 times there): the Covox Sound Master's AY-3-8930 at DS:030E (220h index, 221h data; CS:0C4D →
  CS:2A19). Init CS:0C9D: 7 = FFh, 0Dh = AEh (expanded mode, bank A), 0Eh = 44h, 0Fh = F0h (its I/O ports, outside the
  sound path: settled by rule (b), below). All-off (and shutdown) CS:0C86: 7 = FFh. Records (CS:0CDB): `00 1F 0E 00`
  for all 8 (+0 noise, +1 level with bit 5 the envelope, +2 envelope shape). Event 81h (CS:0EB9): the lowest free
  channel of 0..2, its level register 8 + ch = +1, its shape (channel 0: in 0Dh; channels 1, 2: bank B's 4 / 5 between
  0Dh = B0h | shape 0 and 0Dh = A0h | shape 0). Note (CS:0D80, voices 0..2): tone and noise off (7), the period
  DS:0083[note % 12] >> (note / 12 − 2) (16 bits: the expanded mode's), then (volume ≥ 0) tone on, level ((+1 & 1Fh) ×
  volume >> 7) + 1 | the envelope bit, 7 again. Tone at 31 levels, no envelope, no noise: the records allow nothing
  else.
- **AdLib output** (read s169, CS:0F05–CS:1560; E: `SotsbMusicTests` against `title_music_full.json`, every one of
  the 6151 interrupts, the init, the play and the five stops, register for register):
  - Registers go out as index at 388h, data at 389h (CS:2A47, through CS:0F18 with the base DS:033A). Data: DS:00BC
    the rhythm-mode-off flag (0: rhythm mode on, so every BDh write is 20h | the drum bits DS:00DB), DS:00DC the 18
    operator offsets by slot − 1, DS:0100 / DS:0109 the slot of each channel (rhythm off / on), DS:0114 the 12
    F-numbers of the octave, DS:012C 12 F-number steps per detune unit (the echo voices'), DS:00BD each voice's
    FM channel (voice n: channel n at the start), DS:00C9 each voice's instrument, DS:033C 8 instrument records of 12
    bytes, DS:039C a bit per allocated channel.
  - Init (CS:1258, after the all-off CS:22EA: 61h, then CS:1223 key off B0h..B8h = 0Eh and BDh = 20h): BDh, 08h = 40h,
    E0h + every operator = 0 (CS:11DB), register 01h = 0 (so the waveform selects are off: every operator a sine), the
    drum bits and the channel bits cleared. Then (CS:2109) instruments 0..7 from `GLBR` parts 0..7 (CS:207F →
    CS:1277: the part reader CS:0124, its first 12 bytes; part = slot here).
  - Play: song 0's set-up (CS:2141 with DS:0000's byte for the song, 0) turns the echo voices off (DS:00D5..D7 = 0).
    Songs 1 and 2 (set-ups 2 and 3) would delay echo voices 3..5 (DS:0303, DS:00D8..) behind voices 0..2. Settled
    s170: never played, so not ported: the program's only play call (`tpov_0047:05b3` → `tpov_004b:02b9`, through the
    far-call wrapper `tpov_004b:0000`, whose other callers are the init and the stop) passes song 0, and the song
    library holds one song (function 1 starts library song 0 whatever the number; the number only picks the set-up).
  - Event 81h (CS:0A15): the voice's note off, then CS:229E → CS:1527: voice n takes instrument n (voice 1's for voices
    4..; the event's second byte is ignored): its old channel's bit cleared, a channel allocated (CS:0F55: the
    instrument's own channel, byte +1, when not 0, else the lowest free of 0..6, 7 when all are taken) and programmed
    (CS:1050: for each operator BDh, 08h = 40h, 40h+op, C0h+ch (the modulator's turn), 60h+op, 80h+op, 20h+op from the
    record's +4/+5, +0Ah, +6/+7, +8/+9, +2/+3; a percussion channel, rhythm on and channel above 6, gets its
    modulator only).
  - Note (CS:14C1 → CS:12B7): voices 0..2 at their volume, voices 3.. at volume × 100 >> 7. Key off: A0h+ch = 4Ah,
    B0h+ch = 0Eh. Then (volume ≥ 0) the carrier's 40h = 3Fh − ((3Fh − TL) × volume >> 7) with the KSL bits kept,
    A0h = the F-number's low byte, B0h = its bits 8–9 | (octave − 1, 0..7) << 2 | 20h (key on). A percussion channel
    (7 or 8 → frequency on channel 7, 9 or 10 → 8) clears and sets its drum bit 1 << (10 − ch) in BDh instead of a
    key-on and levels its modulator. The title song only keys channels 0..2 (no drum bit ever set).
  - Stop (function 3): 61h and CS:1223 (all off), then the AdLib's shutdown CS:1273 = CS:1223 again (no 61h).
  - **Original bug (fixed):** the part reader CS:0124 keeps the 16 part sizes in a stack buffer but reads and
    byte-swaps them through DS (`push word [bx]` CS:01CB, `mov [bx],ax` CS:01DA: the driver's DS is not SS), so a
    part's offset sums whatever DS:FF7C.. holds. The oracle (zero memory) and DOSBox-X both give part 0 for every
    instrument; the engine reads part i (`original-bugs.md`). Parts 0, 1, 3 and 4 are the same bytes, so only voice 2
    (instrument 2: `B1 22 C5 05 6E 8B 17 0E 02 0E`, modulator ×1 with tremolo (AM), sustain and KSR, carrier ×2) sounds different.
- **AdLib check** (s169): DOSBox-X 2026.01.02 on Xvfb (`dosbox_xvfb.sh start :N GAME START`, `MACHINE=ega`,
  `CONF_EXTRA` `[mixer] nosound=false rate=49716` and `[sblaster] sbtype=none oplmode=opl2`: its OPL2 at 388h with no
  Sound Blaster; this build has no CAPTURE command, so `parec -d goldbox_dosbox_N.monitor --rate=48000
  --channels=1 --file-format=wav` recorded the script's own null sink), a scratch game copy with `BLADES.CFG`'s sound
  line `A`. Against `goldbox-tools sotsb-music GAME OUT.wav --adlib --as-program --rate 48000` by
  `tools/scripts/music_wav_compare.py`: tempo ratio 1.0000 and lag 0 (onset curves 0.70; no drift over 70 s in
  10 s windows), onset peaks 55 % within 30 ms, semitone-band spectrum correlation 0.994, same five strongest bands,
  mean band difference 0.6 / 1.1 dB below / above 880 Hz. The Client (`client_xvfb.sh start :N --game GAME --sound
  adlib`, `client_xvfb.sh audio`) against the tool's render: band correlation 0.994, 0.3 / 0.5 dB, onset lag 0–30 ms
  over 60 s (cause not examined); the Client's title stopped the song at 63.7 s (its waits, section 9.5 above, with no
  picture-load time). In DOSBox-X (3000 cycles, EGA) the title stopped the music
  75.9 s after its first note (the song lasts 84.5 s): the title's waits plus its picture loads (settled s170 above:
  machine time). The Client capture's sound after the title (s169: 110–128 s) is not music: re-run s170 (CMS
  setting), the title music ends at the title's end and then, after the menu's timeout, the attract demo runs
  (root:03A5 loop, `tpov_016b:03c9` with 1000 hundredths, answer `D`) and its effects go to the PC speaker as under
  the AdLib setting. Its constant samples (s171, Client captures on the speaker and CMS settings, 140 s each): every
  constant non-zero run is 27 ms at full deflection (9830 = 0.3 × 32767): a divisor-0 tick, which the step cue
  reproduces offline (the Client log names no cues), half a period (32,768 PIT clocks, 27.46 ms) with the speaker held high, as DOSBox-X plays it (`SoundRenderTests`); between
  sounds the output is exactly 0 (63–108 s silent, and the demo's gaps). The speaker is unipolar, so a
  tone has a mean level too. The program's own pulse, not a synthesis fault: no change
  (`SotsbSoundTests.A_step_is_one_held_pulse_then_exact_silence`).

### 9.6 Module and engine

- `SotsbSound.Write(gameDir, moduleDir)` (the importer's step) writes `audio/dos/pcsound.json` with PoR's reader:
  `driver` `por-1.3`, `commands` `cotab-1.3`, `cueTable` 0x19C4 and the 16 `cueWords`. `GameModule.Sound()` reads it
  as for Curse (the unit from `commands`, the words from the file), so the Client plays SotSB's effects as Curse's
  (start-up install, no auto-stop wait, `SoundCallTimeline`). No Client change.
- `EncounterHost`: Curse's COMBAT brackets also for the SotSB profile (section 9.3).
- **Title music** (s155): `SotsbSound.WriteMusic` (the importer's step) writes `audio/dos/music.json`
  (`MusicDocument`, `driver` `sotsb-1.3`): block 2 whole (`song`) and what the driver's code holds, found by its code
  in block 1 (`SotsbSound.MusicFrom`): `songLibrary` 1B2h, the two pitch tables, `wholeNote` 6900h, `tempoDivisor`
  76h, `timerDivisor` 4000h. `GameModule.Music()` reads it. `SotsbMusicDriver` (GoldBox.Core `Sound/SotsbMusic.cs`)
  is functions 0–3 and the INT 1Ch handler for the speaker and the Tandy; `SotsbMusicPlayer` renders it through
  `PcSpeakerSynth` / `Sn76489Synth`, or the AdLib's writes through `Opl2Synth` (s169). E: `SotsbMusicTests` (the
  init's output writes, the play's, then every interrupt to the song's end, against the fixture: the three devices
  match). `goldbox-tools sotsb-music GAMEDIR OUT.wav [--tandy|--adlib [--as-program]]` renders it. The AdLib tables
  (`SotsbAdLibTables`: F-numbers, steps, slots, operator offsets, the rhythm flag) are found by the code that reads
  them (CS:1034, CS:12B7, CS:11DB); a module without them (imported before s169) plays the speaker under ADLIB.
  s170: the CMS, Innovation and Covox outputs in `SotsbMusicDriver` too (`Sound/SotsbMusicCards.cs`), their tables
  (`SotsbCmsTables` DS:01EC / DS:0204, `SotsbSidTables` DS:019C, `SotsbCovoxTables` DS:0083) found by the code that
  reads them (CS:1D73, CS:1866, CS:0DA7) into `music.json`'s optional `cards`; a module without them plays the speaker
  under those settings. `ISoundPorts.In` answers the Covox's read-backs (the player: the chip's register; tests: FFh,
  as the oracle). `sotsb-music … --cms|--innov|--covox [--as-program]` renders them.
- **OPL2** (s169): `Opl2Chip` (GoldBox.Core `Sound/Opl2.cs`) is a port of ymfm's YM3812 (BSD-3, notice in the file
  and in `THIRD-PARTY-NOTICES.md`): 9 two-operator channels, rhythm mode, LFOs, the four waveforms, the YM3014 DAC's
  truncation; a sample at clock / 72 = 49716 Hz, resampled linearly by `Opl2Synth`. E: `Opl2Tests` (a register
  script over every path gives ymfm's own samples, hash pinned; ymfm built from its sources with a ten-line harness
  fed the same script: identical for 22,000 samples and for the whole title stream, 1,024,500 samples).
- **Card synthesis** (s170): `CmsSynth` (`Sound/Saa1099.cs`): two `Saa1099Chip`, a C# port of MAME's SAA1099
  (BSD-3, notice in the file and in `THIRD-PARTY-NOTICES.md`; the core DOSBox-X's Game Blaster uses), clocked at
  7.15909 MHz (DOSBox-X's `gameblaster.cpp`), a sample at clock / 256. Stereo (s171): the card's left output is both
  chips' low amplitude nibbles, its right output the high nibbles (DOSBox-X's Game Blaster, checked with a test
  program writing 0Fh then F0h to channel 0's amplitude at 220h: the tone on the left, then on the right). The Client
  plays the title music in stereo (`SotsbMusicPlayer.Render(left, right)`, `sotsb-music --stereo`) at
  `CmsStereoGain` = 1.9 / sqrt(2), which keeps the sides' mean power at the mono render's (tool, 70 s: RMS left
  0.148, right 0.087, against the mono 0.122 and the AdLib's 0.121); the mono render is the sides' mean at `CmsGain`
  (tools, comparisons). Client capture (`--sound cms`, stereo, 40 s) against `--cms --stereo`: band correlation
  0.998 / 0.999 per side, 0.4 / 0.2 dB, sides uncorrelated (0.01). `SidSynth`
  (`Sound/Sid6581.cs`): the project's own 6581 from the data sheet (no third-party code; reSID, DOSBox-X's core, is
  GPL): oscillators, waveforms, ADSR with the chip's rate periods and exponential decay, a state-variable filter
  with the cutoff curve measured on DOSBox-X's reSID (below; s173), combined waveforms as an AND (noise with another waveform
  empties the shift register), clocked at 894,886 Hz (DOSBox-X's `innova.cpp`), 8 cycles a step. What the song uses
  (s171, both fixtures enumerated): the filter is set once by the init (cutoff 15h = 7, 16h = BFh: register value
  5FFh, never changed; 17h resonance 0; 18h = 1Fh low pass, volume 15) and used: with the parts read as the engine
  reads them, 17h = 04h (voice 3 low-passed) or 0; as the program leaves them (the part reader's bug), 7 (all three).
  The controls are 20h / 21h (sawtooth) with the fixed parts, B0h / B1h (noise + sawtooth + triangle) only as the
  program leaves them: **combined waveforms never play in the Client** (the comparison path alone needs them; s170's
  lock-up model gave it 0.985). Cutoff measured s171 on DOSBox-X 2026.01.02's `[innova]` (reSID, a model of one
  measured 6581; Xvfb, its null sink recorded at 48 kHz): a test program at 280h plays voice 3 noise (frequency
  F000h, sustain 15), 2 s unfiltered, then low-passed (17h = 04h, 18h = 1Fh) at 16 register values for 1.54 s each,
  then 2 s unfiltered; the cutoff is where the spectrum ratio filtered / unfiltered (4096-point FFT, smoothed over
  7 bins) first falls below −3 dB. With `[innova]` at its defaults (quality 0) 400h, 5FFh and 7FFh all gave
  3.7–3.9 kHz (a ceiling of that playback mode); with `quality=3`, `samplerate=48000` they separate. Measured (Hz,
  register value: this capture / the data sheet's linear curve): 000h 211 / 30, 080h 211 / 778, 100h 223 / 1527,
  180h 258 / 2275, 200h 398 / 3024, 280h 680 / 3772, 300h 1465 / 4521, 380h 2871 / 5269, 400h 3703 / 6018, 480h
  5719 / 6766, 500h 8074 / 7515, 580h 10641 / 8263, **5FFh 12914 / 9006** (a second capture: 13.3 kHz), 680h and
  above 13.5–14.8 kHz (the capture's top: 48 kHz output, a ceiling again). So reSID's 6581 is far from linear: below
  the data sheet's curve up to about 480h, above it from 500h. At 5FFh, the one value the song uses, it low-passes
  the filtered voice at about 13 kHz where the data sheet's linear curve gives 9.0 kHz (−1.0 dB at 10 kHz, −1.9 at 12 kHz
  in the capture). **Decided s173** (DOSBox-X is the project's reference emulator; real 6581s vary widely, so the
  engine follows the one model DOSBox-X plays): `Sid6581Chip.CutoffHz` is the measured curve, linear between the
  points above (000h 211 .. 580h 10641, 5FFh 12914), the points past 5FFh kept at the capture's ceiling as measured
  (680h 13.5 kHz, 7FFh 14.8 kHz). The engine's noise at 5FFh, filtered against unfiltered: −0.9 dB at 6 kHz, −2.0 at
  10 kHz, −3.0 at 12.9 kHz (`CardSynthTests`).
  The s170 band comparisons stop at B7 (3.95 kHz), so they do not test this cutoff.
  `CovoxSynth` (`Sound/Ay8930.cs`): the AY-3-8930 expanded-mode tone and level parts ported from MAME's AY-3-8910
  device (BSD-3): 16-bit periods, the 32-step duty cycles (the driver never writes the duty registers, B6–B8: the
  oracle's whole Covox run, init, play and stops, writes bank A's 0–5, 7–0Fh and bank B's 4 / 5 only), the
  5-bit level through MAME's YM2149 table; noise and envelopes left out (the records never enable them). Checked
  s171 against Microchip's AY8930 data sheet (DS50010C, 1990): the duty codes (0000 = 3.125 %, … 1000 and above =
  96.875 %) and the output period 16 × TP × the clock period in the expanded mode are the data sheet's; "switching
  modes causes loss of all register data … all registers will be initialized except for the Mode Select code", but
  its reset table gives R6B–R8B's duty bits as don't-care. The duty is in play (every note's tone is on) but never
  set by the program: settled by rule (b) as the chip's own state, the engine plays MAME's reading (the mode switch
  writes 0 to every register, so duty code 0 = 3.125 %; MAME being the one emulator with the chip, DOSBox-X having no
  Sound Master). The program's later 0Dh writes (B0h / A0h | shape) stay in the expanded mode and clear nothing. Registers 0Eh / 0Fh are the chip's two 8-bit parallel I/O ports (A, B),
  outputs when register 7's bits 6 / 7 are set; they play no part in the sound. The init writes 7 = FFh, 0Dh = AEh
  (which clears register 7: ports inputs), 0Eh = 44h, 0Fh = F0h, and every later register-7 write (F8h–FFh; each repeated
  10 times under the oracle, its read-back answers) sets both bits, so the ports drive 44h / F0h from the first note on; what they are wired to on the card
  is not documented. In the chip (data sheet) they are outside the tone, noise, envelope and mixer paths, so they
  change nothing the chip outputs: settled by rule (b), the engine writes them to its chip model, which keeps them and
  plays nothing from them; anything the card might do with the port lines is part of the Covox's open line below. Clock **3.579545 MHz**, settled s173 from the program's own
  tables: the driver's Covox periods (DS:0083 >> (note / 12 − 2), f = clock / (16 × period)) play the pitches its
  speaker, CMS and AdLib tables play only at that clock. Hz for notes 36 / 48 / 60 / 72 / 84: speaker 65.4 / 130.8 /
  261.6 / 523.3 / 1046.7; AdLib 65.1 / 130.1 / 260.2 / 520.4 / 1040.8; CMS 65.3 / 130.7 / 261.4 / 522.7 / 1045.4;
  Covox at 3.58 MHz 65.5 / 131.0 / 262.0 / 523.9 / 1050.3, at 1.79 MHz 32.7 / 65.5 / 131.0 / 262.0 / 525.2 (the
  Tandy's 131.0 / 262.0 / 525.2 from note 48; the Innovation a semitone high, 139.1 at note 48, as noted above).
  At 1.79 MHz the Covox would be the one output an octave below the rest (`SotsbMusicTests`
  `The_Covox_clock_plays_the_other_outputs_pitches`: every note of octaves 3..7 within a quarter semitone of the
  speaker, CMS and AdLib). The hardware evidence for 1.79 MHz, kept for the record: the data sheet allows at most
  2 MHz after its divider (pin 26 Select low: input up to 4 MHz, divided by 2); the card's reverse-engineering
  thread (VOGONS, "Covox Sound Master Reverse Engineering / Replica", read only through search summaries: the forum
  refuses automated reads) describes the ISA 14.318 MHz divided by 4 into the chip with Select low, and a replica
  with an AY-3-8910 (no divider) playing an octave higher; an unfinished PCem fork's Sound Master
  (roybaer/pcem, branch covox-sound-master, an AY-3-8910 model with no expanded mode) clocks its chip at 1,789,773
  Hz. No schematic or card was read; if a real card runs the chip at 1.79 MHz, SotSB's Covox music played an octave
  low there (a mismatch between the driver's table and the card), and the engine plays the table's intent. Each output's DC blocked at 10 Hz (a card's output capacitor). Gains
  (`SotsbMusicPlayer.CmsGain` 1.9, `SidGain` 0.75, `CovoxGain` 0.55) put each near the AdLib's level (RMS 0.12 / 0.12
  / 0.10 against 0.12).
- **Card check** (s170): DOSBox-X 2026.01.02 on Xvfb as in "AdLib check", `BLADES.CFG` sound `P`, the AdLib off
  (`oplmode=none`). CMS: `sbtype=gb`, `sbbase=220`; the program's own run against `sotsb-music --cms --as-program`
  (the part reader's bug: every instrument read at part 0's offset): semitone-band correlation 0.970 (rerun 0.971), 3.3 dB from it
  against 18.8 dB from the fixed render in the bands where the two differ. Innovation: `[innova] innova=true
  sidbase=280`; the program's probe fails under DOSBox-X ("Detection" above), so a test-rig copy of `SOUND.DAX` has
  CS:26A0 return 1 (as the oracle answers it): against `--innov --as-program` 0.985 (rerun 0.989), 0.4 / 4.4 dB. With the part
  reader also patched in the copy (CS:018E: `push ds; push ss; pop ds` around the loop, CS:0220 `pop ds`; block 1
  re-encoded with runs of at most 126 / 127 bytes, as the game's encoder writes them, or the loader hangs), DOSBox-X
  plays the fixed instruments: CMS against `--cms` 0.994, 0.5 / 0.3 dB, tempo 1.0000, onset curves 0.61; Innovation
  against `--innov` 0.991, 0.5 / 0.5 dB, the same five strongest bands. The patched copy under the oracle gives
  `title_music_parts_fixed.json`, which the engine's played instruments match every interrupt. The Covox: no
  emulator found with a Sound Master (DOSBox-X has the LPT Covox DAC only); its stream matches the oracle, its
  synthesis is unchecked `[?]` (still open s173: no emulator has the card: DOSBox-X has only the LPT Covox DAC, and
  MAME (0.285, `-listslots`: the Covox Speech Thing and Stereo-in-1 DACs only), which has the AY-3-8930 core, has
  no card with it, so nothing renders this stream for
  comparison; the core follows the data sheet). The cores carry no hash pins (unlike the OPL2): the SAA1099 and the SID are checked by
  these spectra only. The Client (`--sound cms|innovation|covox`, `client_xvfb.sh audio`) against the tool's renders:
  band correlation 0.994 / 0.994 / 0.990, 0.2–0.5 dB; the title music stops at the title's end. DOSBox-X's fixed
  Innovation run holds a steady level for about 5 s after the title's stop (a release tail; not examined).
- **Client** (s169): the SOUND choice **ADLIB** (`--sound adlib`, settings word `adlib`): SotSB's title music on the
  OPL2, every effect on the PC speaker (SotSB's mode 2 sends the effects to the speaker, section 9.1; PoR and Curse
  have no AdLib sound, so ADLIB is the speaker there); s170: **CMS (GAME BLASTER)**, **INNOVATION (SID)**, **COVOX
  SOUND MASTER** (`--sound cms|innovation|covox`), the title music on the card, the effects on the PC speaker (SotSB's
  set-up offers AdLib, Tandy and speaker effects only). The default stays PC SPEAKER: no rule picks a default device
  (the original's driver plays the AdLib whenever one is present, whatever `BLADES.CFG` says; the Client follows the
  setting). The Client's SotSB title plays it (`ClientAudio.Sotsb`: function 0 and 1 at the title's start, 3 at its end) on
  the setting's device; the program's own detection (the best card present) is the player's choice of setting here
  (s170: every card it can pick is playable).

## 10. Secret of the Silver Blades Amiga v1.0 (P, E)

Read s160 from disk 1's program `Secret` (3 hunks, A4 = h1 + 0x7FFE set at h0:49502; calls `jsr d16(a4)` through
`jmp abs.l` stubs in h1, as Curse's section 8). Ghidra: `~/snap/ghidra/common/sotsbamiga10` (`h0:XXXX` = hunk 0 offset,
flat = + 0x10000); the routines were read with capstone over its export and a script that resolves the stubs. Two
players: **Curse's** (section 8: the same `sounds.glb` byte for byte, the sample player h0:471b4 = Curse's h0:42056 but for
its copy limit 0x7FF8, the SLB sequencer h0:3ed96, PlaySong h0:3ed4e, stop h0:3ea18, the note tables at A4 −0x45F8 /
−0x45E6 / −0x45B0 / −0x4612, Curse's bytes), and the **MX player** (h0:4A202 … h0:4C38E, hand-written assembler with
absolute addresses, its data at $5FE92 … $60764 in h1) for `DISK1/SECRET.MX`. `SECRET.SLB` (Curse's format, one
4-voice song) plays only when `SECRET.MX` failed to load.

### 10.1 The dispatcher (h0:31c2c)

`Sound(word)`: words 0..20 and 255, anything else returns. **Every word but 2 first calls the stop h0:31b84**: when
`SECRET.MX` loaded (A4 −0x34CF) and a track was started (A4 −0x34D0), the MX player's pause h0:4b90a and close
h0:4af00, the sample player's audio.device opened again (h0:46bac), its sound flag put back (A4 −0x34D1, h0:46df8),
the track flag cleared. So a sample word ends a playing track.

| Word | What |
|---|---|
| 0, 1 | the sample player's sound flag A4 −0x2ECA off when on / on when off (h0:31c62 / 31c72 through h0:31e3e), as Curse's 0, 1 |
| 2 | with a track playing: wait while `$6067A` bit 0 (the track still reads events) is set, then the stop h0:31b84; without one: Curse's word 18 (h0:3ea44 / 3ea9a); then the four channels silenced (h0:46dcc) |
| 3–13 | sample word − 3 of `sounds.glb` (h0:411f0 then h0:471b4(1, entry); Curse: words 2–12) |
| 14–20 | track word − 14 (h0:31bb0) |
| 255 | Curse's song stop h0:3ea18 |

**h0:31bb0(n)** with `SECRET.MX` loaded: the sample flag kept in A4 −0x34D1, the channels silenced (h0:46dcc), the
flag cleared (h0:46df8(0)), the sample player's audio.device closed (h0:46d28); then the MX select h0:4b950(n) ("Song
not found %d" h0:31e94 when n is past the count) and start h0:4b852(0); A4 −0x34D0 := 1. Without `SECRET.MX`: track 0
is Curse's PlaySong(0) of `SECRET.SLB` (h0:3ed4e), tracks 1–6 two calls of h0:47018 around a 6-tick delay (h0:3ddfa).
**Read s169:** h0:47018 silences the four channels (h0:46dcc), sounds channel 0 at period 0x2F8, velocity 0x7F
through the hardware tone h0:46e2e (Curse's h0:424b8: a 9-, 27- or 54-byte wave by the period, AUDxVOL = velocity / 8
+ 3), waits 8 ticks of the 72 Hz clock running the song task, and silences them again: each track 1–6 is two such
blips. The fallback runs only when the load h0:4c094 returns 0: the file not opened, not "MXTX", a short read, or an
AllocMem (chip) refused. Every disk set holds `SECRET.MX` (the importer needs it) and the A500 with 1 MB loads it
(FS-UAE, section 10.4), so it is a machine artifact (a short-memory or broken-disk path, decisions "(b)"): not
ported, the Client always plays the MX tracks.

**The words by caller** (a scan of every `jsr -$7a0a(a4)` with its pushed word; 40 sites): the DOS words + 1 for the
samples (cast h0:33958 / 3394c / 33940 = 3 / 9 / 12 for any spell / Lightning Bolt / Fireball, DOS 2 / 8 / 11; the step
11 = DOS 10, Curse's sample 8). The Amiga-only words:

| Word | Track | Caller | Curse's |
|---|---|---|---|
| 14 | 0 the title | h0:21c18, the title sequence (credits, `title` pictures) | 13 |
| 255, 15, … 2 | 1 the fight | h0:6262 / 626a at the fight start (h0:625a), then "A battle begins..." at (0, 24) (h0:62a0) and word 2 at h0:62e6: the fight waits for the track's end | 255, 14 (the fanfare), 18 |
| 16 | 2 the loot | h0:30706, first thing in the loot routine h0:306f0 | 16 |
| 17 | 3 training | h0:e5b0, after "Congratulations..." (the hall's Yes to "Do you wish to train?") | none |
| 18, then 255 | 4 the party destroyed | h0:30de4, then h0:30dfa after the key | 17, 255 |
| 19, 20 | 5, 6 | h0:2fbfe / 2fc12 in the big-picture draw h0:2fbba when the loaded BIGPIC (A4 −0x236C) is 0x75 / 0x76 (117 / 118); the draw's callers h0:1e48e (after the load h0:2fb66: PICTURE) and h0:fc12, the view redraw (read s173, capstone: with ECL $4BE6 or $4C38 set, their words at 0x97CC / 0x9870 of the ECL block, the 3D view h0:3b8f0 at the party's x, y and direction; else, when the big-picture flag A4 −0x16BA is set, the big picture h0:2fbba again; the flag cleared) | none |

**Ctrl-T** (key 0x14; h0:3c4c, h0:17a92 / 17ab8, h0:212e2; Ctrl-S 0x13 is the sound toggle h0:31e3e) calls
h0:31e56: A4 −0x34D2 (music on; set to 1 at start-up, h0:31e1c) flipped; with `SECRET.MX` the MX master volume
request `$60678` := 0x40 or 0 and its flag `$6067B` set, else Curse's music flag (h0:3ea72). The tick's head
h0:4b3b4 takes the request into the master `$606D8`, copies the velocity bit, and sets bit 7 (changed) of the channel
of every voice in use, so each voice's update sends ADCMD_PERVOL with the new volume; the flag cleared. Samples are
not touched. **Ported s169** (`SotsbAmigaSound.ToggleMusic`, `SotsbMxPlayer.RequestMaster`; the Client's Ctrl+T on
a SotSB module with the Amiga sound, `ActionInput.ToggleMusic`; test `SotsbAmigaSoundTests`).

**The key beep h0:3de30** (read s169): Curse's h0:39d72 (section 8.4) byte for byte but for the stub offsets (music
flag off through A4 −0x77a0, channel 2 period 0x12D velocity 0x7F through A4 −0x752a, off at 5 ticks of the 72 Hz
clock A4 −0x7638, music flag on at 6), found by its pushed 0x7F / 0x12D / 2. Its nine callers sit where Curse's do
(byte-matched): the text prompt h0:3e32e / 3e376 / 3e41a (a click, Return on an empty field, a refused key), the
number prompt h0:3e582, the yes/no prompt h0:3e7a2 / 3e7fe / 3e842, the insert-disk requester h0:3f392 / 3f44a (a
machine artifact). Ported as Curse's: the Client beeps on the Amiga device when its text prompt refuses a key
(`SotsbAmigaSound.Beep`, `TextRequest.Refused`).

Other 255 callers (read s173, capstone): h0:176a6 and h0:17746, the title screen ("Version 1.0", keys T, D, Q, P,
a timed default D) left for the game (h0:17e7e(1)), directly or after the demo: track 0 stops there (the Client:
`ClientAudio.StopTitleMusic` at the title's end); h0:1f564, the area loop's step h0:1f51e entering the vault (ECL $4CFC
= 1, its word 0x99F8; then the vault h0:3d8aa, `vault.dat`): 255 first (`ClientPlayer.SotsbVault`); h0:30992, the
loot routine h0:306f0's only exit: track 2 stops as the loot is left (`ClientPlayer.Loot`). The three hooks send the
word on the Amiga device only (`ClientAudio.CotabCommand`); the word itself is `SotsbAmigaSoundTests`'. Curse's 255
calls were not ported beyond the fight and the defeat. Word 6 at h0:15540 / h0:39e82 / 39ee8 and 4 at h0:16612 / 1a9b0 are the DOS
cues 5 and 3 (section 9.4 rows by position).

### 10.2 `SECRET.MX` (the load h0:4c094)

"MXTX"; a word **tempo** ($606DC, 0x56); a word **flags** (bit 0 the filter during a track $606DA, bit 1 velocity on
$606EB bit 3, bit 15: 0x100 bytes skipped; 0 here); a word track count (7); per track a long event count and that many
**6-byte events** (the AllocMem'd table at $60636, 8 bytes a track); a word instrument count (5); per instrument a 20-byte
header: slot, fine tune (+0x12, signed), level (+0x10, 0x8000), block count, length A, length B, attack pairs n1,
release pairs n2; then n1 and n2 envelope pairs (word time in ms, word level 0 … 0x8000), then the blocks (h0:4bf2c: a
16-byte record next / data / A / B, the data in chip memory), each A + B bytes, the lengths doubled for the next block
(an octave lower). Instrument records at $5FE92 + 0x16 × slot, the first block at $60764 + 4 × slot. Ours: one block
each; slots 0–4 (A / B: 1968 / 32, 18 / 18, 0 / 2512, 2872 / 128, 6492 / 0 bytes).

Event: byte 0 a note (0–127) or a status; byte 1 for a note: high nibble the velocity (× 8; 0 = no note), low nibble
the channel; word 2 the delta in ticks from the previous event (192 a beat); word 4 a note's length in ticks. Statuses
the player knows: 0x80 tempo (byte 1 × 16; word 4 a ramp length), 0xFF the end, 0xE0 bend, 0xB0 controller (5, 6, 7,
10, 0x25, 0x40, 0x41, 0x51, 0x64, 0x65, 0x79, 0x7B, 0x7E, 0x7F), 0xC0 program, 0xA0 meta (1 signal a task, 2 / 3 a
repeat). **`SECRET.MX` holds notes, one tempo event at each track's start (82, 101, 104, 92, 52, 86, 86) and the
end**; the rest is not ported (the importer refuses a file that has them). Settled s169: the game's one MX file,
on every disk set, holds none of them, the program loads no other, and the oracle's seven tracks never run those
paths (section 10.3): unused by the game, not open. Track lengths to the end event: 20544,
1152, 1152, 1152, 2304, 1920, 1152 ticks (track 0 about 79 s); track 0 has notes with velocity nibble 0 (silent).

### 10.3 The player (P, E)

- **Init** h0:4ac0a (start-up): 0x440 bytes of requests (AllocMem chip), the VERTB server (h0:4c364, Cause of the soft
  interrupt h0:4c376 = the tick h0:4b3ae, so **one tick a vertical blank**), $6068C = 256000 / VBlankFrequency (5120:
  ms × 256 a tick), master volume 0x40. **Open** h0:4ad88 (each start; closed by h0:4af00): the LED state kept
  ($606EC, h0:4b39c), audio.device opened with the key 0x0F0F (all four channels), 12 CMD_WRITE requests replied to
  the free port $60758, the flush request (CMD_FLUSH 8) and the PERVOL one (ADCMD_PERVOL 12); the 16 channel records
  ($604E2 + 0x14 c) get instrument c and h0:4a712's defaults (bend 0x2000, range 0x18, volume 0x80, bit 0 = c's bit 0,
  changed); the 4 voices ($60412 + 0x34 v) free on audio channel v.
- **Start** h0:4b852: open; every voice released, channels reset (h0:4b2e0); the track's first event; note-offs
  cleared; tempo = header × 16 (h0:4b342: per tick (t / 16) × 0xC000 / (50 × 60) ticks × 256; 0x560 → 1409); the LED
  from flags bit 0 (h0:4b384: **0 = LED off, the A500 filter off** during every SotSB track); clock, last event time
  and ramp 0; playing (bit 0 of $606EB and of the public $6067A).
- **Tick** h0:4b3ae: clock += the step; per voice its pending note-off (one slot a voice, $606BC: note, channel,
  remaining × 256) when due (h0:4b254: the voice's note on that channel goes to state 3, or held with sustain); every
  event due (delta + the last event's time ≤ clock / 256): a note → note-on (h0:4af6c) and, if it started, the voice's
  note-off slot = its length; 0x80 → the tempo now when (step / 256) ≥ word 4, else a linear ramp over word 4 ticks
  (h0:4b56c / 4b72a: no SECRET.MX track has a ramp, rule (b), ported as read); 0xFF → stop reading. Then each voice's update (h0:4a45e), the channels'
  "changed" bits cleared, and $6067A = bit 0 reading, bit 2 all voices free.
- **Note-on** h0:4af6c: velocity nibble 0 or an instrument without blocks: nothing. A voice from **h0:4a248**: the
  side by the channel's bit 0 (0 → channels 0 / 3, left; 1 → 1 / 2, right), the other side when both voices of this
  side sound (state > 3) and one of the other's does not; of the pair (h0:4a330) the lower state, on a tie the one
  whose bit 1 differs from the pair's tie byte (h0:4a246 / 4a247 in the code, written at h0:4a326 with bit 1 of each
  voice taken: the pairs alternate). A voice in use is released (CMD_FLUSH) first. Its pitch (below), state 6,
  velocity 0x80 (flags bit 1 clear), level 0; then CMD_WRITE (IOF_QUICK | ADIOF_PERVOL, period, volume 0, one cycle)
  of part A when A ≠ 0, and CMD_WRITE of part B (cycles 0: until flushed; with ADIOF_PERVOL when A = 0).
- **Pitch** h0:4a36c: x = 0x9FD77 − ((note × 256 + bend offset + fine × 256 / 24 − 0x2D00) × 4 / 3) × 16, a 16.16
  log2 of the period (note 45 → period ≈ 1023, 12 notes an octave); the first pitch of a note walks the blocks down
  while x > 0x8FD77 (one octave, 0x10000, each); x < 0x6F73D leaves period 0 (sent as 1000 / volume 0). Period =
  h0:4a9c2(x): the 257-word table h0:4aa08 (2^(i/256) fractions) interpolated, (0x80000000 | m << 15) >> (31 − e),
  rounded by the last bit out.
- **Update** h0:4a45e (each voice in use, dt = 5120): state 6 → the attack table (none: state 4 at the instrument's
  level); 3 (note off) → the release table (none: state 1); each segment a linear step per tick, h0:4a42c: Δlevel ×
  1000 / (ms × 50), at most Δ; a segment ends when dt ≥ its time left (level := its target); the attack's last → 4
  (sustain), the release's last → 1, freed (CMD_FLUSH) the next tick. Volume h0:4a202: 0x40 × velocity / 128 ×
  (level >> 8) / 128 × channel volume / 128, each factor only below 0x80, at most 0x40. Then ADCMD_PERVOL (quick)
  with the period and volume (period 0: 1000, 0); a sustaining voice sends nothing unless its channel changed.
- **Release** h0:4a6e0: the channel's count down, the voice free, CMD_FLUSH on its channel (h0:4a694), then on
  audio.device below version 37 the player's own AUDxPER = 1, AUDxVOL = 0 (one long write at $DFF0A6 + 16 c).
- On exec ≥ 36 the player also pokes DMACON after a write (h0:4b20c); Kickstart 1.3 is below, so never on an A500
  with 1.3. Machine: VBlankFrequency 50 (PAL), the PAL clock: read s173, the init (h0:4acbc) stores 3579546
  at $60680, 3546895 when GfxBase's DisplayFlags has the PAL bit (exec below 36, so on Kickstart 1.3), else exec's
  E-clock × 5; nothing in the program reads $60680 again (the seven references to the block at $6067C use its other
  fields), so it serves only the library's sample calls, which the game never makes: rule (b), not ported (the Paula
  model has its own PAL clock).
- **E (s160):** `tools/scripts/sotsb_amiga_music_oracle.py` runs the program's init, load, select, start and 4200
  ticks of each track under unicorn (exec, dos and audio.device stubbed, a PAL A500 with Kickstart 1.3) and records
  every audio.device request and custom-chip write per tick (fixture `sotsb/amiga-v1.0/mx_player.json`);
  `SotsbMxPlayer` asks the same, request for request, on all seven tracks (`SotsbAmigaSoundTests`). The run's
  coverage: the controller, bend, program, meta and ramp paths, portamento and the API's sample voices never run.

### 10.4 Engine, module and Client (s160)

- Import: `goldbox-import sotsb GAMEDIR OUTDIR --amiga DIR` (the unpacked disks) writes `audio/amiga/sotsb-sound.json`
  (`SotsbAmigaSoundImport`: Curse's samples / SLB / note tables with the program checked at the A4 load h0:49502 and
  the table reads h0:46c42 / 46c64 / 46c8a / 46f92 (`CotabAmigaSoundImport.Sotsb`); `SECRET.MX` and the pitch table,
  the routine h0:4a9c2 checked).
- `SotsbAmigaSound` (Core): the dispatcher of section 10.1 over `CotabAmigaSound` (the samples) and `SotsbMxPlayer`, ticked
  at the PAL frame (49.92 Hz). `AudioDeviceSynth` plays the requests on a `PaulaSynth` (a model of audio.device, not
  read: a write starts at once on a silent channel, else at the end of the queued one's last cycle; a one-cycle write
  with nothing after it switches the channel's DMA off at its end; CMD_FLUSH empties the queue and stops the channel;
  the LED is the filter). `goldbox-tools sotsb-amiga-sound AMIGADIR OUT.wav --word W@SECONDS …` renders words.
- Client: SOUND AMIGA on a SotSB module with this file plays it (`IAmigaGameSound`, Curse's and SotSB's dispatchers
  behind one `ClientAudio` path): the DOS cues by their words + 1 (`SotsbAmigaSound.CueWord`; the gate words and DOS
  tunes 13 / 14 dropped), the title screen word 14 (`StartTitleMusic`; the title's end does not stop it, the next
  word does), the fight start 255, 15, and after "A battle begins..." 2 (the logic thread waits for the track's end,
  capped at 20 s), the loot 16,
  the hall's "Congratulations..." 17, the party destroyed 18 then 255 after the key, and the SotSB big-picture draws
  (PICTURE and the view redraw, `SotsbPictures.AmigaWord`) 19 / 20 for BIGPIC 117 / 118. Checked on Xvfb (s160): the
  Client's title on the Amiga device against the render, waveform correlation 0.98 / 0.99, envelope 0.991.
- **D (FS-UAE 3.2.35, A500 PAL, Kickstart 1.3, 512 K chip + 512 K slow, disks 1 and 2, no input; s160):** the program
  loads `SECRET.MX` on this machine (the title is the MX track, not `SECRET.SLB`'s song), plays word 14 at the title,
  then runs its demo, whose fight opens with word 15 and whose actions sound samples. Recorded 10 minutes from the
  emulator's own null sink with `parec` (48 kHz stereo; `floppy_drive_volume = 0`, `uae_sound_stereo_separation = 10`)
  and compared with `sotsb-amiga-sound --rate 47923` (FS-UAE plays the PAL frame at 50 Hz, section 5.6), aligned by envelope
  cross-correlation:
  - the title (track 0, 79 s): semitone-band spectrogram correlation per 50 ms frame median 0.993, envelope 0.87, the
    alignment at lag 0 in every 10 s piece (no tempo drift over 70 s), waveform correlation in 20 ms windows (±1 ms)
    median 0.71 left / 0.59 right, levels 0.21 / 0.19 rms;
  - the demo fight's track 1: envelope 0.956, spectrogram 0.990; with word 2 after it (`--word 15@0.5 --word 2@0.6`)
    the render sounds 3.55 s, the capture's burst 3.57 s (249.36–252.93 s): the program cuts the release tail at the
    track's end, as word 2's stop does (the render without word 2 rings 4.17 s);
  - band levels of the title against the render: within 1 dB to 6 kHz with **the LED off** (with it on, 3–6 kHz would
    be 5.7 dB low), so the header's flag bit 0 = 0 holds; above 6 kHz the capture is 7 dB lower (FS-UAE's resampling,
    as section 5.6 left above 6 kHz);
  - the demo's samples, each onset against the 11 renders: words 8, 3 and 6 (DOS 7, 2, 5) at correlation 0.84–0.998,
    every other sample below 0.41; one onset (286.9 s) matched nothing (a sample cut by the next one).
  - Method (scripts in the lane's scratch, recipe here): FS-UAE through phantasie-remaster's `fsuae_run.sh` with
    `PULSE_SINK` = an own `module-null-sink`, `parec -d SINK.monitor --rate=48000 --channels=2`; the render's 10 ms
    RMS envelope slid over the capture's for the best normalised correlation; then per 50 ms frame (4096-point Hann
    FFT, hop 2400) the energy in semitone bands from 55 Hz to 3.5 kHz (log10), correlated frame by frame; waveform
    correlation per 20 ms window with a local shift of ±1 ms; drift as the envelope lag of each 10 s piece within
    ±200 ms; sample onsets (5 ms RMS from below 0.002 to above 0.01) matched against each word's render over its
    first 200 ms with a shift of ±10 ms.

## 11. Pools of Darkness DOS v1.10 (P, E)

Read s175 (the data, below); s176: the music driver ported and checked under emulation (section 11.2), the sound unit
and the effects read (section 11.3), the intro and ending music (section 11.4). The data is imported raw by
`PodProgramImport.Import` (`PodSound`, `src/GoldBox.Data/Module/Pod/PodSound.cs`) into `audio/dos/music/driver0.com`
(MUSIC.DAX block 0), `audio/dos/music/songN.glbr`, `audio/dos/effects/effectN.8svx` / `.raw` and the list
`audio/dos/podSound.json` (`PodSoundDocument`); `PodSound.Restore` gives every block's bytes back and the import's
round trip compares all 20 ("SOUND"). s176: Core plays them (sections 11.2, 11.3).

**Drivers.** No PoR-style effects driver was found in `GAME.EXE` (its effects are digitised and go through DigPak;
not searched further `[?]`). The folder holds `SOUND.COM` (12,528 bytes; the music
driver: "Invalid Parts File", "Song out of range"; SotSB's title-music driver's family, section 9.5) and five DigPak drivers (John W. Ratcliff's
"The Audio Solution", 1991): `SBLASTER.COM` (Sound Blaster), `ADLIB.COM`, `IBMSND.COM`, `TANEXTX.COM`, `TANSLTL.COM`.
`START.BAT` runs `snd` before and `snd U` after `control`: `STARTUP.EXE` (the set-up) copies the chosen DigPak driver
to `SND.COM`, which stays resident and is called through `int 66h` `[?]` (the copy itself not read). There is no
`SND.COM` in a fresh folder.

**Sound unit** (`GAME.EXE` root code, image 0x5A00..0x6E00, P):

- `root:5a31(song)`: unless DS:92A8 is 5 (the sound mode, 5 = off as SotSB's `[?]`), stops an effect (state DS:92C0 = 1), stops
  the song if another one plays (state 2), and with state 0 loads `MUSIC.DAX` block `song` (`root:5b8f`: a 0x1800-byte
  buffer) and starts it in the music driver (`root:6baf`: state 2, a far call through DS:92CB = the driver's
  segment:0x100, `root:6b90`). The driver itself is `MUSIC.DAX` block 0 (the same 12,528 bytes as `SOUND.COM`),
  loaded as a `.COM` image ("unable to load com file").
- `root:6c90(effect)`: effects 2..12 only; waits for DigPak (`int 66h`, `root:6d8f` / `:6d85`) and plays the
  sample from a run-time table DS:FB1A + 6·(effect − 1) (length word, far pointer: the loaded `ZOUNDS.DAX` blocks
  `[?]`, effect − 1 = block 1..11 presumed).
- Callers: `tpov_003d:00fc` and an ECL handler `tpov_0040:24cd` (an operand over 0x7F plays song `operand & 0x7F`;
  the other branch not read `[?]`).

**MUSIC.DAX** (9 blocks, RLE as every DAX): block 0 the driver (above); blocks 1..8 songs in SSI's `GLBR` part format
(header `GLBR 00 00 01 BC FF FF 00 20 …`, SotSB's `SOUND.DAX` title song is the same format, section 9), 5,562 / 1,660
/ 1,794 / 682 / 760 / 878 / 1,490 / 696 bytes. `P1.SMS` and `P3.SMS` are byte for byte blocks 1 and 3 (checked;
loaded by `VACE.EXE`'s intro and ending `[?]`). The format is SotSB's (section 9.5: magic, u32 size, word −1, part count, the parts' sizes); PoD's header holds
size 1BCh and 32 parts (SotSB's title song 1B2h and 31). The driver is another build of SotSB's `SOUND.DAX` block 1
(12,528 bytes against 11,964, the same messages): s176, PoD's build differs in a few routines and Core's port plays it with them (section 11.2); the
songs stay files (`audio/dos/music/songN.glbr` with `driver0.com`), the engine reads the driver's tables from
`driver0.com` at run time (`PodMusic.MusicFrom`).

**ZOUNDS.DAX** (blocks 1..11): every byte is the stored file's byte + 0x80 (XOR 0x80: signed samples made unsigned for
the DAC, the header included). Undone, blocks 1–3 and 5–11 are IFF `FORM … 8SVX` files (`VHDR`, `BODY`; FORM length =
block size − 8); block 4 (4,956 bytes) has no header: signed 8-bit samples. s176: every effect plays at 9000 Hz and
which event plays which is in section 11.3.

### 11.2 The music driver: SotSB's, PoD's build (P, E)

Read s176 in a Ghidra project of block 0 made as SotSB's (`retrore load --dos-raw --dos-offset 100 --dos-entry 100`,
then `retrore ghidra import`, kept outside the repo as `~/snap/ghidra/common/podsnd110`; addresses: CS offsets, block
offset = CS − 0x100). E: `tools/scripts/pod_music_oracle.py` (SotSB's harness, `sotsb_music_oracle.py`, with PoD's
addresses) runs block 0 under unicorn with each song block 1..8 on all six outputs; fixture
`tests/fixtures-private/pod/program-v1.10/music.json` (per run: the init's and the play's writes, every interrupt's
writes hashed per 25, function 3 after 1 / 20 / 777 interrupts, and a restart: function 1 again after 777
interrupts, then 200 interrupts in full). `PodMusicTests`: 8 songs × 6 outputs equal interrupt by interrupt to each
song's end (also checked against a `--full` run), the stops and the restarts equal.

- **Layout.** DS = CS + 2D1h (SotSB 2B0h); the output number DS:022E, the speaker / Tandy pitches DS:0230 / DS:0248,
  the AdLib slots DS:0100 (melodic byte DS:00BC), F-numbers DS:0114 / steps DS:012C, operators DS:00DC (PoD's code
  reads DS:00DA + 2 × slot, SotSB's DS:00DC + 2 × (slot − 1): the same words), the CMS DS:01EC / DS:0204, the SID
  DS:019C, the Covox DS:0083: all at SotSB's offsets with SotSB's values. The INT 1Ch handler CS:2BA9 (installed by
  CS:02F0 with PIT divisor 4000h), its 32-bit counter CS:2B53, the sequencer CS:09BD (every second interrupt,
  through the tick pointer DS:031E) is SotSB's. The detection probes: Innovation card test CS:288F, Covox register
  test CS:298B. `PodMusic.MusicFrom` finds every table and constant by PoD's code (SotSB's 13 patterns match none of
  it: the code is recompiled, registers and frame offsets moved).
- **Functions** (dispatch CS:0358, called far at CS:0100 with (function, word, word)): 0 init with the song's far
  address (CS:03F4: detection CS:2ABC, the output's init CS:2131, voices cleared; CS:02F0 the timer; CS:225C the
  instruments, GLBR part (output − 2) × 8 + i for i = 0..7 through CS:21CD; CS:0726 the SLBR library at song + 1BCh),
  1 play (CS:2295: the AdLib set-up of DS:0000's byte for the song number, then CS:0979: song 0 from the start), 2 busy
  (CS:05D3), 3 stop (CS:031D then CS:0599).
- **What differs from SotSB's build** (ported as `PodMusicCode` and the `IsPod` paths of `SotsbMusicDriver`,
  `SotsbMusic.Pod.cs`):
  1. **Tempo from the song.** CS:076B gives each voice the divisor (song header's tempo word, big-endian) / (CS:033F's
     1110h / CS:0649's 34h = 84). SotSB's tempo routine returns 76h whatever the song says. PoD's songs: block 1
     4100h (divisor 198), 3 3700h (167), …
  2. **The part reader is fixed.** CS:0136 copies the part-size words into DS:0270 (its own data segment, 16 at a
     time, byte-swapped) and sums them, so instrument i is its output's part i. SotSB's reader took the sizes
     through the caller's DS (docs/re/original-bugs.md); with PoD's driver every output plays its own instruments.
  3. **Function 3** writes PIT channel 0's two divisor bytes (0, 0) without the mode byte, and the Tandy's shutdown
     (CS:2182) writes back port 61h as the init read it (CS:2131 saved it before setting bits 5–6).
  4. The AdLib detune multiply is signed (`imul`; the set-ups that detune, CS:2295 cases 1–4 and 9, are not used: the
     program's function 1 always passes song 0 and DS:0000 = 0, set-up 0, no echo voices).
- **How the program uses it** (GAME.EXE, P): `root:5acc` (start-up) reads block 0 into a paragraph-aligned buffer
  ("unable to load com file"); `root:5a31` loads a song block into a 1800h-byte buffer (`root:5b8f`) and calls
  function 0 (`root:6baf`: the driver entered at segment:0100h, `root:6b90`), then function 1 (`root:6c46(0)`).
  Function 2 is never called, so DS:92C0 stays 2 after a song's end and nothing repeats (DS:0320 = −1: a song plays
  once). Function 3 through `root:6c66`. The driver's detection runs with no option: the music plays on the best card
  found (as SotSB's), unless the sound mode DS:92A8 is 5.
- **Engine.** `PodMusic.MusicFrom(driver0, songN)` (GoldBox.Data) gives a `SotsbMusicImage` with `Pod` set; the same
  `SotsbMusicDriver` / `SotsbMusicPlayer` play it on every output. `goldbox-tools sotsb-music GAMEDIR OUT.wav --pod N
  [--adlib|…]` renders song N (song 1: 134.2 s).
- **DOSBox-X check** (s176, partial): DOSBox-X 2026.01.02 on Xvfb (`dosbox_xvfb.sh start :N GAME GAME`, `MACHINE=ega`,
  `CONF_EXTRA` `[mixer] nosound=false rate=49716`, `[sblaster] sbtype=none oplmode=opl2`; POOL4.CFG sound answer `2`,
  no `SND.COM`), its null sink recorded with `parec` at 48 kHz for 200 s from GAME.EXE's start. The title plays song 1
  from 2.2 s; against `sotsb-music GAME OUT.wav --adlib --pod 1 --rate 48000`, aligned at 2.20 s, the first 20 s:
  onset curves' best tempo ratio 1.0000 (lag 10 ms), 69 % of the onset peaks within 30 ms, semitone-band
  correlation 0.92 (4-s windows 0.82–0.95; single bands up to 5 dB apart both ways, no octave or pitch shift; no
  baseline: SotSB's 0.994 played one instrument on every voice) `[?]` (the difference not examined: the per-voice levels or DOSBox-X's OPL core). From
  about 22 s the run leaves the title (the attract demo, `pod-end-game.md` section 5) and other songs and restarts of
  song 1 follow (a 4-s window map: song 1 again from 30.2 s, then other music), which this capture does not separate
  `[?]`.

### 11.3 The sound unit, the effects and the sound words (P, D)

- **Songs.** `root:5a31(song)` (PoD): nothing in mode 5 (DS:92A8); a different song loaded (DS:92CA) and the state
  DS:92C0 = 2: stopped (`root:6c66`: state 0, function 3); state 0: block `song` loaded and started (state 2); then
  function 1 (`root:6c46`) in every case, so the same song asked again starts over. Callers: the title
  (`tpov_003d:00fc`, song 1) and ECL PARLEY 2Ch (`tpov_0040:24cd`, v ≥ 80h: song v & 7Fh).
- **Effects.** `root:5a00(effect)`: a song playing (state 2) is stopped, then `root:6c90(effect)`: only 2 ≤ effect ≤
  12, only with DigPak resident (`root:6d97`: the INT 66h vector's handler preceded by "KERN"); waits while DigPak
  plays (INT 66h function 689h, `root:6d85`), clears the 9000-byte buffer DS:FB62, copies the effect (table DS:FB1A,
  6 bytes: length word, far pointer, entry effect − 1) into it and calls DigPlay (688h, `root:6d66`) with the sound
  structure DS:FB6A (buffer, length, …, frequency DS:FB74 = 2328h: **9000 Hz for every effect**). The table is filled
  at start-up by `tpov_0079:0120` (not analysed by Ghidra; read in the bytes): ZOUNDS.DAX blocks 1..11 loaded whole
  ("unable to load sound"), so effect e is block e − 1, played from its first byte: the 104-byte 8SVX header
  (FORM, VHDR, NAME, ANNO) plays as samples before the BODY, a click (an original bug: the engine plays the BODY only,
  `PodEffect.From`; docs/re/original-bugs.md). The 8SVX rates (1772–10980 Hz) are ignored by the program. The sound
  mode is not looked at: with the sound off the effects still play; without `SND.COM` (the set-up's silent or
  music-only answer) none does. ECL PARLEY 13 and 14 stop the music and play nothing.
- **DOSBox-X check of the effects** (s176, D): DOSBox-X 2026.01.02 on Xvfb, `MACHINE=ega`, `[sblaster] sbtype=sb16
  oplmode=none` (no music), POOL4.CFG sound answer `1` and `SBLASTER.COM` copied to `SND.COM` (command `SND`, then
  `GAME`); the null sink recorded 200 s (the title, then the attract demo, whose effects start at 121 s). One effect of
  the demo (177.2 s; ZOUNDS blocks 6 and 10 are the same bytes, so effect 7 or 11) resampled to 9000 Hz against the
  block's BODY: normalised correlation 0.924 (at 8000 Hz 0.17, at 10000 Hz 0.16, at the 8SVX's 1772 Hz none), so 9000
  Hz holds; the 104 samples before the BODY correlate 0.87 with the block's header bytes and are louder than the body
  (RMS 13785 against 7792, silence before): the header does play, as read (the bug row in original-bugs.md).
- **The program's sound words**: its calls pass words of the table DS:3DE8 (word k at DS:3DE8 + 2k holds k − 1; the
  first holds 255). Read at the call sites (P):

  | Word (DS) | Effect | ZOUNDS block | Where |
  |---|---|---|---|
  | 3DE8 | 255 (stops the music only) | — | start-up `root:028b` |
  | 3DEA / 3DEC | 0 / 1 (nothing) | — | Ctrl-S off / on (`root:6887`), start-up `root:02ee` |
  | 3DEE | 2 | 1 | `tpov_00bb:142c` (cast), `tpov_00bb:1b52` (spell unit) |
  | 3DF4 | 5 | 4 (bare samples) | `tpov_0135:0f25`, `:0fc4` (combat attack messages) |
  | 3DF6 | 6 | 5 | `tpov_00ec:2676` (the effect message `tpov_00ec:2601` with flag ≠ 0, in a fight; read s215) |
  | 3DF8 | 7 | 6 | `tpov_00a1:145a`, `:16f1` (combat attacks) |
  | 3DFA | 8 | 7 | `tpov_00bb:1421` (cast) |
  | 3DFC | 9 | 8 | `tpov_00a1:17a7`, `:2877`, `:28b8`, `:28ed` (missile flight), `tpov_00ec:2601` with flag 0 (in a fight) |
  | 3DFE | 10 | 9 | `tpov_0068:00ab` (step, `tpov_0068:00a4`), `tpov_00a1:093d` (combat move) |
  | 3E00 | 11 | 10 | `tpov_00bb:1412` (cast), the spell bursts `tpov_00ec:3b46` (from `tpov_00bb:121c`, `:5eb8`) |
  | 3E02 | 12 | 11 | `tpov_00a1:284f` (missile flight) |

  Effects 3 and 4 (blocks 2, 3) only through ECL PARLEY. `tpov_00ec:2601` (the effect message with its frames;
  Ghidra left the bytes undefined, read s215): only in a fight (DS:880C = 5), after the picture (0x15 for flag ≠ 0,
  0x17 for flag 0), `root:5a00` with DS:3DF6 (flag ≠ 0) or DS:3DFC (flag 0). Before s215 the engine played nothing
  there (`EffectHandlers.PodEffectMessageSound`). What each event is beyond the routine's area
  (ledger) is not read `[?]`.
- **The fight's effects** (read s192 in `pod110`; `PodSoundWords`): the cast `tpov_00bb:121c` plays, after the
  facing and before the flight `tpov_00ec:1f07` (`:144c`), DS:3E00 for spell 0x2F, DS:3DFA for 0x33, DS:3DEE for any
  other (`:1407`–`:142c`); then the spells 0x22, 0x5B, 0x40 / 0x2F / 0x73 and 0x57 draw a burst `tpov_00ec:3b46`
  (`:1451`–`:14cb`), and every burst (these five and `:5eb8`'s) starts with DS:3E00. Lightning Bolt's own routine
  `tpov_00bb:3783` plays nothing. A missile `tpov_00a1:27fa` plays one sound before its flight: DS:3E02 for an arrow
  (`PodAimRules.Arrows`), DS:3DFC for anything else. A hit DS:3DF8, a miss DS:3DFC, a fight step DS:3DFE (`:093d`), a
  creature downed DS:3DF4 (`tpov_0135:0f14`; its `root:550a` after the frames is a pause, game speed × 100, not a stop).
  No resident brackets: DigPak plays the samples on its own; each effect waits for the one before (`root:6c90`).
  **Engine:** the logic calls `ISoundSink.PodEffect(effect)`; a PoD fight's sink is `PodFightSound`
  (`PodHostScreens.Sound.cs`), which sends the effect to the SOUND hook (`PodSoundUnit.PlayEffect`). Until s192 a PoD
  fight had no sink at all (`FightState.Sound` stayed silent), so every fight sound was dropped.
- **Keys** (`root:6887`, the key reader): 13h (Ctrl-S) turns the sound off (mode saved in DS:92A9, then 5) or, when
  off, back on only if the saved mode is 3 or 4 (`root:6918`: the set test `root:8f74` against {3, 4}); a song
  playing goes on; 15h (Ctrl-U) toggles DS:92AA and, when it becomes 0, stops the song (`[?]` what DS:92AA gates: no
  reader found); 03h (Ctrl-C) quits (`root:6700`).
- **The sound mode** DS:92A8 comes from POOL4.CFG's sound answer (1–6, 6 = silent) `[?]` (the mapping not read; mode 5
  = off).
- **Engine.** `PodSoundUnit` (GoldBox.Core `Sound/PodSoundUnit.cs`): `PlaySong`, `PlayEffect`, `StopMusic`, `ToggleSound`,
  `Shutdown`, `StopAtStart` (`root:5a98`), `SaveState` / `RestoreState` (`root:5c30` / `root:5c50`, DS:92BF; no
  caller found) with the program's state, calling an `IPodSoundOutput` (load a song and call the driver; DigPak present;
  play a ZOUNDS block); `PodEffect.From(block)` gives the samples (unsigned 8-bit at `PodEffect.Rate` = 9000).
  `PodSoundTests` (P only: the unit's logic is not run under emulation; the music under it is, section 11.2).
  From a module: `PodMusic.FromModule(dir, song)` and `PodMusic.EffectFromModule(dir, effect)` (the stored files
  made DAX blocks again). The host's `Sound(music, number)` hook (ECL PARLEY, `EclVm.Pod.cs`) maps to `PlaySong(number)` /
  `PlayEffect(number)`; the device emulation of the DigPak drivers (Sound Blaster, AdLib, speaker, Tandy) is left out
  (rule (b): the samples are played clean).

### 11.4 The intro and the ending (P)

`START.BAT` runs `STARTUP` (the set-up, writes POOL4.CFG), `SND` (DigPak, when the set-up made one), then
`CONTROL`: it reads POOL4.CFG (sound answer `6` = sound flag 0, else 1; video letter E / T / V = BIOS mode 0Dh / 09h /
13h and VACE mode 2 / 3 / 4), runs `VACE <mode> INTRO 1 <flag>` (the animation `INTRO.ACF` / `INTRO.BMA`), then
`GAME.EXE` with its own two parameters, in a loop: when GAME exits with code 17h (ECL PROGRAM 1: save to slot Z,
then `root:6700(0x17)`; `pod-ecl.md`), it runs `VACE <mode> FINAL 1 <flag>` (`FINAL.ACF` / `.BMA`, the ending) and
then GAME.EXE again; any other exit code ends. VACE (Turbo C++, "AnimationControlEngine System MultiDriver Viewer",
1.1 of August 16, 1991) loads the video driver `*.DRV` and, with sound, `SOUND.COM` (the music driver of section
11.2) and an `.SMS` song: the ACF files name `1P` / `3P`, i.e. `P1.SMS` (= MUSIC.DAX block 1) for the intro and
`P3.SMS` (= block 3) for the ending. The ACF command set and the BMA frames are not decoded `[?]`
(docs/re/pod-end-game.md).

## 12. Pools of Darkness Amiga v1.0 (P, E)

Read s176 from disk 1's program `Pools of Darkness` (Ghidra `~/snap/ghidra/common/podamiga10`, README there; A4 =
linear 0x652DE, `h0:4a4ce`), with capstone and SotSB's routines matched by byte pattern. **SotSB's two players**
(section 10): Curse's sample player for `DISK1/SOUNDS.GLB` (a "DIG8" GLIB of 11 samples, not SotSB's bytes; the
player `h0:47648`, SotSB's `h0:471b4`: a disassembly of the 4 KB from h0:46f90 matches SotSB's from h0:46b00 at 0.957 by
instruction with A4 offsets masked, its differences not read one by one `[?]`) and the **MX player** for
`DISK1/pod.mx`. No song library (no `.SLB`): without `pod.mx` track 0 is silent and tracks 1–7 the hardware blips
(SotSB's fallback, a machine artifact, not ported).

**The dispatcher `h0:2faf0`** is SotSB's `h0:31c2c` with one more track: words **0–21** and 255 (`cmpi.w #$16`); 0 / 1
the sample flag, 2 waits for the track's end then stops it, **3–13 sample word − 3** (`h0:47648`(1, entry)), **14–21
track word − 14** (`h0:2fa6c`, SotSB's `h0:31bb0`), 255 Curse's song stop (`h0:3efdc`); every word but 2 first stops
a started track (`h0:2fa40`). Callers by pushed word (a scan of every `jsr -$79c8(a4)`): 14 at the title
(`h0:20934`), 16 at `h0:1f810`, 255 at `h0:17504` / `175ce` / `2ea2c`, the samples 3–13 at 18 sites, and the ECL
sound handler `h0:20640`: an operand with bit 7 plays **word (operand & 0x7F) + 13**, so track k is DOS's `MUSIC.DAX`
song k + 1 (section 11: DOS plays song `operand & 0x7F`). `h0:1b6fa` (the burst `h0:1b6c6`) plays the word its
callers push: 12 at all five (`h0:33efc`, `363a6`, `363bc`, `363e0`, `363f4`, `36408`), DOS's burst effect 11.

**`pod.mx`** (35,542 bytes): "MXTX", tempo 0x82, flags 0 (the filter off during a track, velocity off), **8 tracks**
(1830, 442, 383, 43, 72, 118, 260, 46 events; 48800, 9600, 11176, 3064, 3064, 3856, 8920, 3064 ticks to the end:
track 0 about 118 s), **9 instruments** (slots 0–8; slot 3 has **two blocks**, the second an octave lower, which the
pitch's block walk reaches). New against `SECRET.MX`:
- **controller events** (0xB0): byte 1's low nibble the channel, byte 4 the controller, byte 5 the value. Only
  controller 7 occurs (3–4 at each track's start, values 0x66, 0x7A, 0x7F). The controller routine `h0:4b680`
  (SotSB's, read here): 7 sets the channel's volume byte (+0xD) to value + 1, 0 kept, without the channel's changed
  bit; it also has 5 / 0x25 (portamento time), 6 (bend range, ≤ 0x18), 10 (pan side), 0x40 / 0x41 (sustain,
  sostenuto), 0x51 (the LED), 0x64 / 0x65 (RPN), 0x79, 0x7B, 0x7E, 0x7F, none in the file (not ported; the reader
  refuses them).
- **tempo ramps:** track 1 has four tempo events with a ramp length (0x30FA00 …): SotSB's ramp path (section 10.3,
  ported as read there) now runs.

**The MX player** is SotSB's moved: code +0xF28 … +0xF48 (`h0:4b12a` … `h0:4d2d6`), data +0x1406 (`$6067C` →
`$61A82`); entry points init `h0:4bb32`, load `h0:4cfd8`, select `h0:4c894`, start `h0:4c796`, tick `h0:4c2ea`, pitch
`h0:4b8ea` (table `h0:4b930`). Aligned instruction by instruction with SotSB's, the differences are: a getter
`h0:4c290` (a word of the player's block), the LED set `h0:4c2b6` now returning the old state, the tick's voice loop
calling `h0:4c9d0` for a free voice with bit 3 of +0x32 (an audio.device CMD_READ on its channel, clearing the bit when
nothing plays: the API's one-shot sample voices, never set by a track), and a test at the end of the block. None
changes what a track asks (the oracle below).

**Ported (s176):** `SotsbMxPlayer` plays controller 7 (`Sequence`); `SotsbAmigaSound` takes its last track word from
the track count (20 for SotSB, 21 for PoD); `CotabAmigaSoundImage` accepts no songs. `PodAmigaSoundImport` reads
`SOUNDS.GLB`, `pod.mx` and the program's tables (the hardware tone's waves and periods at A4 −0x418E / −0x417C /
−0x4146 / −0x41A8, read at `h0:470e4` / 47106 / 4712c / 47434; the pitch table) into `audio/amiga/pod-sound.json`
(`SotsbAmigaSoundDocument`, driver `amiga-pod-1.0`), written by `goldbox-import pod … --amiga DIR`;
`goldbox-tools sotsb-amiga-sound` takes PoD's disks.

**Client (s214):** with an Amiga folder holding PoD's disks (`SettingToggle.LooksLikePodAmiga`: the program,
`SOUNDS.GLB`, `pod.mx`) the cached module gets `pod-sound.json` (`PodModule.Open`), and on the Amiga sound device
`ClientAudio.OpenPod` plays it through `SotsbAmigaSound`; the program's sound unit (`PodSoundUnit`, the DOS logic:
Ctrl-S, mode 5) is kept and its output (`PodClientSound`) sends the Amiga words: song k → word k + 13 (track k − 1),
the song stop → 255, effect e (2–12) → word e + 1 (sample e − 2). E (s214): the ECL handler's effect branch
`h0:2066c` pushes operand + 1 (`addq.w #1`) for 2 ≤ operand ≤ 14; the program's own 18 sample sites are taken as DOS
word + 1 (SotSB's rule). Other devices, or no Amiga folder: the DOS
sound (section 11). Checked live on Xvfb (s214): the title's word 14 and the steps' word 11 heard on the sink's monitor.

**The sample sites compared (s215, B).** Each `jsr -$79c8(a4)` of the Amiga program (scan
`h0` image, word pushed read before the call) against the DOS site (`root:5a00` callers, `PodSoundWords`):

| Amiga site (h0) | Amiga word | DOS site | DOS effect | Event |
|---|---|---|---|---|
| `3633a` / `36346` / `36352` | 12 / 9 / 3 | `tpov_00bb:1412` / `:1421` / `:142c` | 11 / 8 / 2 | the cast |
| `36a76` | 3 | `tpov_00bb:1b52` | 2 | the spell unit |
| `397dc` / `3986e` | 6 | `tpov_0135:0f25` / `:0fc4` | 5 | combat attack messages (downed) |
| `8efa` / `9180` | 8 | `tpov_00a1:145a` / `:16f1` | 7 | combat attacks (hit) |
| `9230` | 10 | `tpov_00a1:17a7` | 9 | missile |
| `85a0` / `2c8c4` | 11 | `tpov_0068:00ab` / `tpov_00a1:093d` | 10 | step, combat move |
| `a010` (missile `h0:9fd4`, arrow types) | 13 | `tpov_00a1:284f` | 12 | arrow flight |
| `a02a` (types 2, 3, 6) | 10 | `tpov_00a1:2877` | 9 | spun missile |
| `a090` (any other type) | 10 | `tpov_00a1:28ed` | 9 | thrown |
| **`a05c` (types 0x1C, 0x1D, 0x43)** | **7** | `tpov_00a1:28b8` | 9 | **differs** (DOS-equivalent effect 6) |
| `1b6fa` (burst `h0:1b6c6`) | 12 (pushed by its callers) | `tpov_00ec:3b46` | 11 | spell burst |
| **`1a57c` / `1a588`** (`h0:1a510`, in a fight) | **5** (flag 1) / **4** (flag 0) | `tpov_00ec:2676` (`:2601`) | 6 / 9 | **differs**: the effect message |
| **`34a5e`** (lightning breath, string `h0:34ac2`) | **9** | `tpov_00bb:6728` | none (bytes 67aa…6858 read: no `root:5a00`) | **Amiga only** |
| `20640` / `2066c` (ECL) | operand + 1 | `tpov_0040:24cd` | operand | ECL effects 2–12 alike; **13 / 14: tracks 0 / 1** on the Amiga, DOS only stops the music |
| `20934` / `1f810` | 14 / 16 | title (song 1) / song 3 | — | tracks, = song + 13 |
| `17504` / `175ce` / `2ea2c` | 255 | `root:5a98` / `root:5a1b` | — | the track stopped |

`h0:1a510` (jump table `h0:4d526`, `jsr -$7db8(a4)`) is DOS's `tpov_00ec:2601`: the picture 0x17 / 0x19 (DOS 0x15 /
0x17), then the word; its callers `h0:138ba` (flag 0), `13b7c`, `13ca2`, `140b0`, `14990`, `149f0`, `3148c`, `316c0`,
`31898`, `31918`, `32120`, `32f6a` (flag 1). DOS's flag-0 caller (linear 0x4f095) is `tpov_00e2:1eb5`, inside the
non-weapon damage `tpov_00e2:1d19` (`:1eac`-`:1eb5`: the record, flag 0, the message string, `call 4f78:2601`; its
only caller in Ghidra's xrefs, s215 W6): the damage message, DOS effect 9 / Amiga word 4 in a fight
(`EffectHandlers.PodNonWeaponDamage` calls `PodEffectMessageSound(0)`; `PodSoundTests`).

**Ported (s215, B; decision: with Amiga sound the Amiga program's sites are followed, DOS sound stays DOS):**
`IPodSoundOutput.AmigaWords` / `AmigaWord` (`PodClientSound`: on the Amiga device), `PodSoundUnit.PlayEffect`: ECL 13 /
14 → words 14 / 15 on the Amiga; `PodSoundUnit.PlayEffect(effect, amigaWord)` and `AmigaOnly(word)` for the three
differences, reached from Core through `ISoundSink.PodEffect(effect, amigaWord)` / `AmigaWord` (`PodFightSound`,
`PodHooks.EffectOrAmiga` / `AmigaOnly`): the 0x1C/0x1D/0x43 missile (`Fight.MissileFlightCotab`, 9 / Amiga 7), the
lightning breath (`EffectHandlers.PodThrownLightning`, Amiga 9), the effect message
(`EffectHandlers.PodEffectMessageSound`, 6 / 9, Amiga 5 / 4; the DOS sound was missing before s215, a gap, not an
original bug). The song state after a track ECL 13 / 14 started agrees with the Amiga program (settled s215 W6):
`PodSoundUnit.PlayEffect` stops the song first (DS:92C0 := 0, function 3 = word 255), so the next song call loads
and starts its song (`LoadSong`, function 1 = word song + 13), and the Amiga dispatcher does the same, as every word
but 2 stops a started track (`h0:2fa40`) before the new track starts; the Amiga program keeps no song state of its
own between its song words (the title `h0:20934`, `h0:1f810` and the ECL handler push the word straight to the
dispatcher). Tests: `PodSoundTests`.

**E (s176):** `tools/scripts/pod_amiga_music_oracle.py` (SotSB's oracle with PoD's addresses; the oracle now labels an
instrument's later blocks `i<slot>b<k>+<offset>`) runs PoD's own init, load, select, start and 6,200 ticks of each
of the 8 tracks (past track 0's end at tick 5,899); fixture `pod/amiga-v1.0/mx_player.json`. `SotsbMxPlayer` on
`pod.mx` asks the same, request for request, on all 8 tracks (`PodAmigaSoundTests`). Not checked in FS-UAE `[?]`.

## 13. Champions of Krynn DOS v1.2 (P)

Read from the program (cok12 Ghidra project, s218 lane D, s228 lane S); the music drivers and the sound unit run under
unicorn and compared write for write (s228); no DOSBox-X capture. Module import: `CokSound`
(`src/GoldBox.Data/Module/Cok/CokSound.cs`), engine `CokMusic.cs`, Client `CokClientSound`.

### 13.1 What CoK plays, and the device pick

- **Music: the title only, one song.** The title routine `tpov_003b:0641` (GAME.OVR 0x71b): when DS:577A != 5 it
  calls LoadDriver(DS:577A) (`:0661`), InstallTimer (`:0666`), LoadSong(1, slot 2) (`:0671`), Play(2) (`:067a`),
  and sets DS:5780 = 1 for the title. The title's end `tpov_003b:006d` (GAME.OVR 0x147) calls Stop and Shutdown
  and clears DS:5780. No other caller (image 0x18a5c / 0x19041 are Ghidra-image copies of the same code, tpov_0088).
- **Device:** START reads `krynn.cfg` (text file at DS:4844) at `root:26c7`; its first letter is the sound type,
  stored in DS:577A. The setup menu (`root:1dbb`) offers "[1] C/MS [2] Roland LAPC [3] AdLib [4] Tandy 1000 [5] PC
  [6] Silent". The next letter is J / M / N (joystick, mouse, neither; DS:89CE / DS:8986).

| Letter | DS:577A | Device | MIDI.DAX block | Ports in the driver |
|---|---|---|---|---|
| C | 0 | C/MS | 1 (2,045 bytes) | 220h-223h |
| R | 1 | Roland LAPC | 2 (889 bytes, holds "*ELECTRONIC ARTS*") | 330h / 331h (MPU-401) |
| A | 2 | AdLib | 3 (2,151 bytes) | 388h |
| T | 3 | Tandy 1000 | 4 (1,617 bytes) | C0h |
| P | 4 | PC speaker | 5 (1,066 bytes) | 42h, 43h, 61h |
| other | 5 | Silent | none | |

The block is the sound byte + 1.

### 13.2 The music unit (root segment 0x661, image 0x6610)

The strings "midi" (CS:0000) and ".dax" (CS:0005) open the segment; Ghidra had not analysed it (read raw).

- `0661:000A` LoadDriver(b): loads MIDI.DAX block b + 1 with the DAX loader `069c:088e`, clears DS:89D4 (0x70
  bytes), GetMem(size + 16), keeps the pointer in DS:4A7A/7C and the size in DS:4A7E, normalises it to seg:0000 in
  DS:4A76/78 and copies the block there.
- `0661:014D` LoadSong(block, slot): SOUND.DAX block into slot (pointer DS:89E8[slot], size DS:89D0[slot],
  paragraph DS:8A24[slot]).
- `0661:02B3` Play(slot): when loaded, `CS:0343` calls the driver far through DS:4A76 with AH = 1, CX = the song's
  paragraph. `0661:0353` Stop: AH = 2.
- `0661:02E6` InstallTimer: INT 8 to `CS:035A`, PIT divisor 0x5555 (about 54.6 Hz). Each tick calls the driver with
  AH = 0 (re-entry guard CS:02E5) and chains to the BIOS handler every third tick (counter CS:02E3).
- `0661:00DA` Shutdown: restores INT 8 (`CS:0321`), frees the driver and the song slots 2..15.

### 13.3 Driver jump tables

Each MIDI.DAX block starts with six near jumps (`e9`). Slot 0 is the far entry: it saves the registers, sets DS = CS
and dispatches on AH through a three-word table (AdLib's at 0x355: 0 tick 0x3EE, 1 start 0x376, 2 stop 0x3E3).
Slot 1 is start (CX = song segment); slots 2-5 all point to stop. Slots 1-5 end in a near `ret`, so only the
dispatcher reaches them.

| Block | Slot targets |
|---|---|
| 1 | 2CE, 2E9, 3E3 x4 |
| 2 | B4, CF, 134 x4 |
| 3 | 35B, 376, 3E3 x4 |
| 4 | 203, 21E, 292 x4 |
| 5 | 120, 13B, 19D x4 |

### 13.4 The song (SOUND.DAX block 1, 14,064 bytes)

Header, as the drivers read it at start:

| Offset | Size | Meaning | Value in CoK |
|---|---|---|---|
| 0x00 | word | event list start, also the loop point | 0x7D |
| 0x02 | 16 | Roland channel enable (1 = sent) | 0,1,1,1,1,1,0... |
| 0x12 | 16 | Roland channel volume, sent as CC 7 | 0,120,114,119,118,127,0... |
| 0x22 | 9 | AdLib voice to channel (9 = rhythm, no program changes) | 1,2,2,3,3,4,4,5,9 |
| 0x2B | 12 | C/MS voice to channel (FF unused, 9 rhythm) | 1,2,9,2,3,9,4,5,9,6,FF,FF |
| 0x37 | 12 signed | C/MS octave offset, added to (note - 9) / 12 | -1,-1,0,-1,-1,0,-1,-1,0,-1,-1,1 |
| 0x43 | 4 | Tandy voice to channel | 1,3,2,9 |
| 0x47 | 4 signed | Tandy transpose (semitones) | -48,-60,-48,0 |
| 0x4B | 1 | speaker channel | 1 |
| 0x4C | 1 signed | speaker transpose | -24 |
| 0x4D-0x7C | 48 | read by no driver (all five read in full, s228) | |

Events: a MIDI status byte (bit 7 set), or running status when a data byte comes first; two data bytes for 8x / 9x /
Ax / Bx / Ex, one for Cx / Dx; then a delay byte in timer ticks (0 = the next event at once). 0xFC ends the list: a
following 0x80 loops to the start word, anything else stops. AdLib handles C0 / 90 / 80 / E0 and skips the data of
the rest; Roland skips B0 and D0, maps C0 through its table at driver offset 0x14 and sends the rest.

CoK's song: 3,699 events (C0 x7, 90 x1,846, 80 x1,846; channels 1-5), 7,860 ticks (about 143.9 s at 54.6 Hz),
ending `FC 81` at exactly byte 14,064: it plays once and stops.

Read in s228 (each driver's code in full; the port is `CokMusicDriver` and its five classes):

- **Roland.** The 60 bytes at driver offset 0x14 map a song program to an MT-32 timbre number. Only a program event
  with its own status byte goes through it; one under running status is sent unmapped. B0 and D0 events are skipped,
  channels whose enable byte is not 1 too. The start sends a reset (`7F 00 00 00`) and a system area set-up at
  `10 00 01` (reverb, partials, channels), then controller 7 for all 16 channels.
- **C/MS rhythm.** A voice on channel 9 is set to noise (register 15h; the others' tone bits in 14h) and answers one
  drum note (table 0x193: 2Ah on voice 2, 24h on 5, 26h on 8) at the rate of table 0x19F (register 16h, generator by
  0x2A1), with the instrument of table 0x1AB set at the start. CoK's song has no channel 9 event, so they never sound.
- **Tandy and AdLib rhythm.** Tandy: note 24h or 26h on the noise voice (E6h / E4h). AdLib: voices 5..8 answer 36h, 2Ah,
  24h, 26h (table 0x2F8). Unused by the song as well.
- **Quirks kept.** When the C/MS takes a sounding voice over, it clears voice 11's age, not the taken one's. The note
  drivers skip two data bytes for a D0 event (the song has none). A C/MS voice with a vibrato but no note yet reads the
  driver's own first bytes as its steps, the song's segment (12h) among them: load address, not music
  (`CokMusicDriver.SongSegment`).

Check: `tools/scripts/cok_music_oracle.py COKDIR OUT.json [--full]` runs the five blocks on the whole song (7,865 ticks)
and on six random songs with rhythm, bends, running programs and the loop mark (1,500 ticks each); every write, the start and
a stop after 60 ticks equal the port's (`CokMusicTests`, fixture `cok/program-v1.2/music.json`).

### 13.5 Effects: driver, unit and callers (P, E)

**Driver and unit.** PoR's speaker / Tandy driver again (timer install `root:9145`, handler CS:1333, speaker programmer
`root:950b`, Tandy programmer `root:9577`; divisor 5041) under Curse's unit: `root:7EA0`, installed by `root:7F5A`. It
is read by `SotsbSound.FromProgram` and plays under `PcSoundCommandUnit.Cotab13`. Checked with `por_sound_oracle.py`:
all 21 tunes on both devices (Tandy 18 reads code, as in PoR; no caller), 300 command cases, 137,606 ticks
(`CokEffectSoundTests`).

**Commands.** `root:7EA0`(n) returns at once while DS:5780 is set (the title). DS:577A picks the device: 3 the Tandy, 5
none, anything else the speaker. The cue words are DS:1E46 + 2 x index:

| Number | Cue word | Cue (`SoundCue`) | Callers (GAME.OVR offsets of the call) |
|---|---|---|---|
| 255 | 1E46 | Stop | START's start-up brackets, `root:6140`; COMBAT `tpov_003e:191c`, 13 calls 0x22DF..0x2537 |
| 0 | 1E48 | Silence | Ctrl-S off `root:639b`, the DAX loader |
| 1 | 1E4A | gate on | Ctrl-S on, the DAX loader |
| 2 | 1E4C | Cast | 0x2F279 any other spell; 0x2F931 each further target of the hold spells (`tpov_00ba:1d26`) |
| 3 | 1E4E | Damage | 0x388BC (`tpov_00e6:228c`) |
| 4 | 1E50 | Effect | 0x388B1 (same) |
| 5 | 1E52 | Body | 0x40129 outside a fight, 0x401C8 in one (`tpov_0116:0e08`) |
| 6 | 1E54 | MissileOut | 0x17A7F, 0x17AD0 item types 36h 37h, 1Ch 1Dh 43h |
| 7 | 1E56 | Impact | 0x1633A a hit, 0x165DD the sweep (`tpov_0088:15d0`) |
| 8 | 1E58 | LightningBolt | 0x2F26E spell 33h |
| 9 | 1E5A | Miss | 0x16690 all missed; 0x17A55, 0x17B11 missiles 2 3 6 and any other |
| 10 | 1E5C | Step | 0x4825 area loop (position changed), 0x19ADF the move, 0x19F1D 0x19F6B turns, 0x156B4 a fight step, 0x3CCD 0x3CE8 ECL CALL B203 |
| 11 | 1E5E | Fireball | 0x2F25F spell 2Fh; 0x3CDD CALL B203 with $03DE = 10 |
| 12 | 1E60 | MissileIn | 0x1795F every missile first; 0x17A27 types 5 7 0Ch 1Eh |
| 13, 14 | 1E62, 1E64 | none | no caller; the unit plays nothing for them |
| 15 | | | sets a countdown of 5000, no caller found |

The DOS tune is the number less 1. The list is a scan of both files for the push and call pair, held by
`CokEffectSoundTests.The_programs_sound_calls_are_the_mapped_ones`. The calls and their order are Curse's and SotSB's, so
the engine's Curse path fires them all. What CoK does not have: a title tune, a code-wheel sound, a bump on a refused
step (`DoorRuleSet.BumpOnRefusal` is off).

**A reflected spell (effect 71, `tpov_0065:23a4`) has no sound.** `tpov_00e6:1b5b`(12h), once taken for one, makes the
cast's moving picture (cell 12h, COMSPR 5); `tpov_00e6:1ba6` then flies its first frame from the carrier to the
caster. The flight is drawn since s228.

**COMBAT's brackets.** Stop and reload around each unit load, as Curse's and SotSB's (`EncounterHost.CotabSound`; CoK
lacked them until s228).

### 13.6 Title and module

**Title** `tpov_003b:063c` (`CokTitle`, `CokTitleScreen`): DS:5780 = 1 and the song, TITLE block 1 for 5 s; block 2 with
block 3 at column 5, row 1, 10 s; block 4 at column 0, row 1, 10 s; the credits page `:0267`, 10 s; the end `:006d`. A key
ends it. The waits are real seconds: the timer handler calls the BIOS every third tick of 54.6 Hz, so the DOS clock
keeps its rate. The title is left out when the first word of the command line is the start word (`root:0000`, as Curse).
Not done: the title's second run after the demo (the Client has no CoK demo).

`SotsbSound.Write` writes the effects to `audio/dos/pcsound.json`. `CokSound.Import` (called from `CokImporter`, sets `report.Sound`) writes `audio/dos/music/driver{1..5}.bin`,
`audio/dos/music/song1.bin` and `audio/dos/cokSound.json` (`CokSoundDocument`: timer divisor, drivers with device,
letter, sound byte, size and the six slot targets, songs with the header and the walk's events, ticks and loop
flag). A module without these files, or with a damaged `cokSound.json`,
starts and is silent; one without `pcsound.json` has no sound output, so no title song either.

### 13.7 Engine and Client

- `CokMusicPlayer` runs a driver at 54.6 Hz on the chip's synth. The SOUND setting picks it: speaker, Tandy (both
  chips), AdLib, CMS as named; Innovation and Covox, unknown to CoK, use the speaker's. The Roland has no setting: its port
  exists for the check only, nothing here plays an MT-32.
- `CokClientSound` (`src/GoldBox.Client/Play`) is the one way out for CoK's sounds. It turns each `SoundCue` into the
  number in section 13.5's table (`Number`, `CueOf`), drops 13 and 14, holds everything between `StartTitle` and
  `StopTitle` (DS:5780) and passes the rest to `ClientAudio`.
- **The Amiga device** is an `IAmigaGameSound` given to `ClientAudio.Open` as `cokAmiga` (a function of the sample
  rate). It gets each cue as `CueWord(cue)` and then `Command(word)`, and the song as `StartSong(1)` / `StopSong()`;
  the sites with a word of their own go through `Cue(cue, amigaWord)` (section 14.6).

Client check (s228, Xvfb and a null sink, `GOLDBOX_SOUND_LOG=1`): the title song on AdLib, CMS, Tandy and speaker, stopped by a
key and by the title's end; `--area 16 --at 5,5,N --seed 5`, Return through the text, then Q for each character: a fight
with steps, hits, misses, missiles and a body on AdLib, Tandy and speaker; `--area 48 --at 8,8,N` steps and turns.


## 14. Champions of Krynn Amiga v1.0 (P, U)

Read from the program `game` (479,844 bytes, 101 hunks, no symbols; `hN:off` = hunk N, offset) and run: hunk 43 and
hunk 94 under unicorn on the disk's own files (`tools/scripts/cok_amiga_sound_oracle.py`, 33 runs). Not heard in an
emulator `[?]`. It is none of the other games' players: a small IFF player ("SoundX") over audio.device.

### 14.1 Code

Hunk 43 is the unit (its data at the hunk's start, A4 = `h43:92`); it loads files and takes the sound words.
Hunk 94 is the interrupt player.

| Routine | What |
|---|---|
| `h43:1bc` | data init: sound on (−5(A4)) |
| `h43:584` | open: the player's block (0x6B0 bytes, pointer −8A(A4)), clock step (+4) 1, `periodTable` into +0x42C, audio.device with all four channels, 16 IO requests (+0x258), a VERTB server `h94:6` that Causes the soft interrupt `h94:16` |
| `h43:840`, `h43:7fa` | close; stop and free every loaded sound |
| `h43:15c6` | stop: the start bit off on every active sound, the end time 0 on the four channels' voices, the new-voice list emptied |
| `h43:113e` | find a sound by name (`:f50`) or load it: the file `SOUND/<name>`, else the library `SOUND/soundData` with **all** its entries |
| `h43:986`, `:bb2`, `:d3a`, `:d84` | readers for SMUS, 8SVX, ENVL, INST |
| `h43:8c4` | the song's tracks rewound; track i starts on instrument i (0 when there is none) |
| `h43:1058` | start: a song first stops everything (`:7f6`) and rewinds; the sound to the head of the active list, 0x10 added to its flags |
| `h43:169a`, `h43:190e` | word → name; **the sound words** |
| `h94:16` | one vertical blank: clock += step, start sounds (`:108`), give new voices a channel (`:3a`), envelopes and requests (`:4a4`) |

### 14.2 Sound words `h43:190e(word)`

0 stops and switches sound off, 1 switches it on, 255 stops, 254 stops and frees every sound, 253 loads words 1–22.
Off, only those five do anything. 2–23 play the names of the 22 strings at `h43:13a`:

| Word | Sound | Word | Sound | Word | Sound | Word | Sound |
|---|---|---|---|---|---|---|---|
| 2 | cast | 8 | dead0 | 14 | hit | 20 | arrow |
| 3 | cast2 | 9 | dead1 | 15 | light | 21 | turn |
| 4 | cast3 | 10 | dead | 16 | swish | 22 | gate |
| 5 | cast4 | 11 | dead3 | 17 | pad | 23 | krynn (the song) |
| 6 | swish | 12 | dead4 | 18 | bigPad | | |
| 7 | spell | 13 | whisl | 19 | fireb | | |

Any other word plays the last name again; no caller sends one, and no caller sends 0 or 1 (how the program's own sound
switch works was not read `[?]`). Words 4, 5 and 6 have no caller either.
Word 2 (no file of that name) loads the whole library before words 4, 5 and 22 are looked up, so the library's `cast3`,
`cast4` and `gate` play and the loose files of those names, and `cast3Samp`, never do. The importer looks names up the
same way: library first, then file.

### 14.3 Files (disk one, `Sound`)

- `periodTable` (0x280): 128 longs (note's period × samples per cycle), 64 words (a duration code's clock length).
- `soundData`: `NAME` and `FORM` chunks in turn, no pad bytes: five waves (8SVX), 23 envelopes, 20 instruments.
- 8SVX: `VHDR` (one-shot, repeat, samples per cycle, rate, octaves, 16.16 volume) and `BODY`, the highest octave first,
  each next one twice as long. `ATAK` is skipped.
- `ENVL`: the bytes of 14.4. `INST`: `PTCH` (period envelope), `VLUM` (volume envelope), `SAMP`, names; no pad bytes.
- `krynn` (SMUS): `SHDR` word 0x3C00 / 0x44 = 225, the clock's step a vertical blank; seven `INS1` (in1–in7); four
  `TRAK`s. The 8SVX and SMUS readers skip a pad byte when an odd number of bytes is left.
- SMUS events, two bytes: 0–0x7F note, 0x80 rest, with a duration (low six bits: the code; 0x40 tied to the next event;
  0x80 a chord's note, not played); 0x81 instrument; 0x84 track volume (0x80 at the start); 0xFF end; others ignored.

### 14.4 The player

- **Clock:** 1 a tick from the opening; a song sets 225 and nothing sets it back.
- **Voices:** eight records; a new voice takes the highest free channel, else the channel whose voice ends first (among
  equals the lowest) after an ADCMD_FINISH there. Effects and song share the four channels this way.
- **Song note** (`h94:288`): period = table / samples per cycle, one octave down (twice the bytes, half the period) while
  it is 0x118 or more and octaves are left; level 0x40 × track volume; it ends after its duration.
- **Effect** (`h94:390`): the lowest octave at 0x369E9A / rate (NTSC's clock on every machine; rate 0 counts as 2000).
  Without a repeat part it ends after step × 60 × length / rate; with one, only its envelope ends it.
  An effect on the active list plays at the next tick whatever its flags: sent twice in one tick it plays once, and a
  stop in the same tick does not hold it back.
- **Period envelope** (`:50c`), pairs `n d`: add signed d on each of n ticks. `FF 00` ends the voice, `FF 01` the envelope,
  `FF 02 ww` sets the period, `FE n` goes back n + 1 pairs.
- **Volume envelope** (`:576`), pairs `n L`: reach L in n ticks (0: at once and go on). L below 0x80 is L / 0x40 of the
  voice's level, at most full; from 0x80 it is relative, (L − 0xC0) steps. `FF 00` ends the voice, other `FF` the envelope;
  `FE n` as above.
- **Requests:** a new voice CMD_WRITE for the one-shot part (1 cycle) and one for the repeat part (0 cycles); then
  ADCMD_PERVOL each tick while it has an envelope; ADCMD_FINISH at its end.
- The song plays once: 5,197 ticks (about 104 s at 49.92 Hz), 18,743 requests. The program never waits for a sound.

### 14.5 Callers against DOS (`root:7EA0`, section 13.5)

| DOS site | Command | Amiga site | Word |
|---|---|---|---|
| title `tpov_003b:0641` | song | `h7:a76` (unless `h5:3d79` is 2) | 23; at its end `h7:bb8`, `:bc2` 254, 253 |
| quitting `tpov_003e:1973`…`1bcb` | 255 | `h12:7c2`…`a56` | 255 |
| ECL sound `tpov_003e:3361` / `:3371` / `:337c` | A / B / A | `h12:287c` / `2888` / `2894` | 17 / 19 / 17 |
| overland step `tpov_003e:3eb9` | A | `h12:3492` | 17 |
| `tpov_0092:081a`, `:0c58`, `:0ca6` | A | `h68:a28`, `f48`, `fb0` | 17 |
| combat move `tpov_0088:094a` | A | `h96:bec`, `bfa` | 17 for size 1, 18 larger |
| hit `tpov_0088:15d0`, `:1873` | 7 | `h96:1c40`, `1f78` | 14 |
| miss `:1926` | 9 | `h96:2046` | 16 |
| a missile leaves `:2bf5` | C | none | – |
| missile types 5, 7, 0xC, 0x1E `:2cbd` | C | `h96:3562`, `35fa` | 20 |
| types 2, 3, 6 `:2ceb`; any other `:2da7` | 9 | `h96:3620`, `36d2` | 16 |
| types 0x36, 0x37 `:2d15`; 0x1C, 0x1D, 0x43 `:2d66` | 6 | `h96:3646`, `368e` | 13 |
| spell's flight `tpov_00ba:1654` (spell 0x2F) / `:1663` (0x33) / `:166e` | B / 8 / 2 | `h33:1636` / `1642` / `164e` | 19 / 15 / 2 |
| `tpov_00ba:1d26` | 2 | `h85:1aee` | 2 |
| effect message `tpov_00e6:230b` | 4 | `h63:2800` | 7 |
| damage message (the same routine, its flag 0) `:2316` | 3 | `h63:283e`, `284c` | 3 while effect 0x42 or 0x55 is being added (`h5:2475`: set by the effect add `h62:0144`, cleared by an immunity `h27:02ae`; DOS's cell `EffectCells.PendingEffect`) or spell 0x33 being cast (`h5:2471`), else 19 |
| downed outside a fight `tpov_0116:0e19` | 5 | `h48:130e` | 10 |
| downed in a fight `tpov_0116:0eb8` | 5 | `h48:13c8`…`1426` | by size below |
| none | – | `h96:1a4c` | 21, for each creature turned, after it left the fight (a destroyed one gets its downed word) |
| none | – | `h27:2f4a` | 22, a creature gated in: before the entry `h27:2f68`, so also when it is refused |

Downed in a fight, by the size class (the placement record's byte +5): 2 and 3 → 11; 4 → 12; 1 → word 10 when the
record's highest level (Amiga +0xDB, DOS +0xD6) is not 0, else 8 when its rolled hit points (Amiga +0x123, DOS +0x11B)
are below 3, else 9. The two offsets were paired by the shipped party's six records in both versions.

### 14.6 Engine and module

- `CokAmigaPlayer` (`src/GoldBox.Core/Sound/`) ports 14.2 and 14.4; `CokAmigaSoundTests` compares its requests with the
  program's in all 33 runs (`tests/fixtures-private/cok/amiga-v1.0/sound-player.json`): the song to its end, words 2–22
  after the title and some cold, stolen channels, repeats, stop, off and on.
- `CokAmigaSound` puts it on `AudioDeviceSynth` / `PaulaSynth` as an `IAmigaGameSound`; that level (audio.device and the
  chip) is our model, not compared with the program. One difference: ADCMD_FINISH ends only the write being played, so a
  voice that ends inside its one-shot part would leave its repeat part sounding for ever; here all its writes end
  (`original-bugs.md`).
- `DosWord` maps a DOS command by 14.5: 2→2, 3→19, 4→7, 5→10, 6→13, 7→14, 8→15, 9→16, A→17, B→19, C→20, 255→255. Where
  the Amiga caller looks further, the engine's site passes its word with the cue, `ISoundSink.Cue(cue, amigaWord)`:
  `CokClientSound` plays the word on the Amiga device (null: nothing) and the cue on every other; other games' devices
  ignore the word. The sites: `FightMoves.MoveOneCotab` (`MoveWord`), `Fight.MissileFlightCotab` (null at the start),
  `CombatMap.Downed` and the Client's `CombatPlayer.Downed` (`DownedWord`), `CombatPlayer.ShowHit` (`MessageWord`).
  `CokTurnUndead.Run` (`TurnWord`) and `EffectHandlers.CokGateIn` (`GateWord`) send `AmigaWord`, silent on DOS devices.
  Tests: `CokAmigaWordTests`, `CokClientSoundTests`.
- Level: song and effects share Paula's four channels on `PaulaSynth`, as the other Amiga devices (two channels a side,
  each at most half scale), so the sum cannot clip; `CokAmigaWordTests` holds it with every effect over the song.
- Client check (s228, Xvfb and a null sink): `--amiga DIR --sound amiga`: the title song (peak −6.1 dB) and its stop, steps on
  `--area 48`, and the fight of `--area 16 --at 5,5,N --seed 5` (peak −3.5 dB) with 49 steps, 11 hits, 16 misses, 4 downed and
  7 arrows, where the same fight on Tandy sends 20 of command C (13 missile starts, silent on the Amiga). Without the
  folder `amiga` falls back to the speaker and the DOS sound plays. Not met live: words 3, 8, 9, 11, 12, 18, 21, 22 (tests only).
- `CokAmigaSoundImport` writes `audio/amiga/cok-sound.json` (`CokAmigaSoundDocument`, `amiga-cok-1.0`): from
  `goldbox-import cok … --amiga DIR`, and in the Client into the cached module (never a `--module`).

## 15. Death Knights of Krynn DOS v1.10 and Amiga v1.0 (P, E)

Root addresses are START.EXE's segment 0, `tpov_` GAME.OVR units; the data segment is DS. Oracles, all on the program's own code:
`por_sound_oracle.py`, `pod_music_oracle.py`, `dkk_sound_oracle.py`, `dkk_amiga_sound_oracle.py`; fixtures `dkk/program-v1.10`
and `dkk/amiga-v1.0`; tests `DkkSoundTests`, `DkkClientSoundTests`. Not compared with a DOSBox-X or Amiga capture.

### 15.1 DOS: two drivers, one timer

- **Songs**: Pools of Darkness's (section 11.2). MUSIC.DAX block 0 is its driver, blocks 1-7 `GLBR` songs. `PodMusic` reads
  them unchanged; E: all seven on six devices, interrupt for interrupt to the song's end (`music.json`).
- **Effects**: Champions' driver (section 13.5) in segment 070D, 0x31 bytes lower; tunes 0-20 and the timer 5041 the same (E:
  `sound_driver.json` equals Champions' but for Tandy "tune 18", which reads code). Read by `SotsbSound.FromProgram`.
- **Mode** DS:987E from the set-up's letter: C 0 (CMS), A 2 (AdLib), T 3 (Tandy), P 4 (speaker), any other 5 (silent). Effects
  play on the Tandy in mode 3, else on the speaker. No Roland. DS:987F keeps the mode over Ctrl-S.
- **State** DS:9896: 0 neither driver, 1 the effect driver's timer is in, 2 a song is loaded (it stays 2 after the song's end).
  Song number DS:98A0.

| Routine | Does |
|---|---|
| `root:5dfd(song)` | Nothing in mode 5. State 1: command 255. Another song than DS:98A0 in state 2: stop. State 0: load the block (`root:5f5a`), driver function 0, state 2. Then always function 1: the same song starts over |
| `root:5dc0(effect)` | State 2: stop. State 0: install. Then the command |
| `root:5de7` | Start-up: stop, install |
| `root:5e64` | Stop (`root:70a2`: only in state 2; state 0, function 3) |
| `root:7179` | Install: nothing in mode 5; state 1, the timer in, tune 0 on the speaker, then the Tandy |
| `root:70d0(n)` | Command, nothing in mode 5: 0 the gate open, 1 silence (tune 0 on the Tandy, then the speaker), 2-14 tune n - 1, 15 the exit countdown, 255 only in state 1: silence, the timer out, state 0 |

- So an effect ends a song and a song ends an effect. 0 and 1 are the other way round than in Curse's unit (section 6.2); no
  call sends either. Unlike Champions' unit, nothing holds the effects while the title runs.
- E: `sound_unit.json` (200 cases, 2420 operations: calls to the drivers, state and song) and `sound_commands.json` (300
  cases: port writes, timer, gate), both against `DkkSoundUnit`.
- The DAX loader brackets each read in state 1 with `root:5fe0` (command 255) and `root:6000` (install), so a picture load cuts
  a sounding effect; a song plays on. A load's length is the machine's: not followed. COMBAT has no brackets of its own.

### 15.2 DOS: who plays what

Cue words DS:42FE hold 255, 0, 1 ... 14.

| Effect | Callers |
|---|---|
| 2 cast (DS:4304) | `tpov_00a3:145f`, `:1b89` (a hold's further targets) |
| 3 damage (DS:4306) | none |
| 4 effect (DS:4308) | a fight message with its flag set, `tpov_00cf:253b` |
| 5 downed (DS:430A) | `tpov_0102:0fce` in a fight, `:106d` outside |
| 6 (DS:430C) | missile types 36, 37, 1C, 1D, 43 (`tpov_0089:29ad`, `:29ee`) |
| 7 hit (DS:430E) | `tpov_0089:14e6`, `:1787` |
| 8 bolt (DS:4310) | spell 33, `tpov_00a3:1454` |
| 9 miss (DS:4312) | `tpov_0089:1835`; missile types 2, 3, 6 and all not named here; **a fight message with its flag clear, `tpov_00cf:2546`** (Champions: 3) |
| 10 step (DS:4314) | area loop `tpov_002f:30d3`; move and turns `tpov_0054:00db`, `:04d9`, `:0527` (not the about-face); fight move `tpov_0089:0824`; CALL $B203 |
| 11 fireball (DS:4316) | spell 2F `tpov_00a3:1445`; the burst `tpov_00cf:39e8` after the flight of 22, 5B, 40, 2F, 6C, 57 and from `tpov_0068`; CALL $B203 with DS:DB5A = 10 |
| 12 missile (DS:4318) | every missile as it leaves, `tpov_0089:28aa`; types 5, 7, C, 1E and **42** in flight `:2961` |

- **Title** `tpov_002c:0542`: song 1. The title's end does not stop it: it plays on through the menus until an effect, another
  song or the end of the program (`root:6ab0`).
- **Script SOUND** (opcode 2C, `tpov_002f:2878`), value v: from 0x80 song v & 7F; 1-6 effects 12, 9, 4, 7, 10, 11 (the bytes
  DS:0002-0007); else nothing.

### 15.3 Amiga

- The program is packed (`tools/scripts/dkk_amiga_unpack.py`). Its unit is hunk 50, Champions' hunk 43 (section 14) with another
  word table; the interrupt player hunk 99 is Champions' hunk 94 but for one offset word at its start. The samples, `soundData` and
  `periodTable` are Champions' files. Seven songs `*.smu`, each on the instrument `in3`; `krynn.smu` is on disk A only.
- Words (`h50:18c2`): 0 stop and off, 1 on, 252 on / off in turn (Ctrl-S), 253 load words 1-22, 254 stop and forget all, 255 stop;
  above 0x80: word - 0x71, song v & 7F. By name: 2 cast, 3 swish, 4 spell, 5 dead, 6 whisl, 7 hit, 8 light, 9 swish, 10 pad, 11
  fireb, 12 arrow, 13-15 none (the last name again; no caller), 16-22 krynn, action, undead, horror, lordsoth, sorrow, victory.
- The callers send the DOS effects' numbers, except: a message with its flag clear 11, or 2 while effect 42 or 55 is pending or
  spell 33 is cast (`h18:2ad4`); a missile's start none. The downed and the steps have one word for every size; there is none
  for turning undead or a creature gated in.
- Title `h9:ade` word 16, at its end 254 and 253. Script SOUND `h15:1f24` sends the value as it is, 5 as 10: the same script can
  sound different on the two machines (value 2: miss on DOS, cast here). Effects play over a song.
- **Tempo**: a song sets the clock's step when it is loaded (`h50:a66`), not when it starts (`:106e`). The title's 253 loads all
  songs, so every later song runs at the last one's step, 201, instead of 278 (the title itself has it), 244, 169, 180, 178, 144, 201 (E: the oracle's runs).
  We play each at its own (original-bugs.md).
- E: 43 runs, every request to audio.device per vertical blank: the seven songs to their end, the effects, songs over songs,
  effects over a song, stops and switches (`CokAmigaPlayer` with `tempoAtLoad`, the program's way).

### 15.4 In the engine

- `DkkSound.Write` (importer): `audio/dos/podSound.json` with driver and songs, `audio/dos/pcsound.json`. `DkkAmigaSoundImport`:
  `audio/amiga/dkk-sound.json`, by the Client into the cached module. The words' names are in `DkkAmigaSound` because the program
  is packed.
- `DkkClientSound` is the Client's sink: `DkkSoundUnit` on the DOS devices, `DkkAmigaSound` on the Amiga. It plays the miss
  for the fight message with its flag clear (the site `CombatPlayer.ShowHit`), drops the COMBAT brackets, and turns Champions' Amiga words at the
  shared sites into this game's.
- Script: the VM's `IEclHost.Sound` with the operand (`music` for bit 7) through the host chain to `ClientPlayer`.
- The Client's SOUND setting stands in for Ctrl-S and the set-up; Innovation and Covox play the songs as in Pools of Darkness.
- A change of the SOUND setting while a song plays keeps the song on the old device until the next start (as in Pools of Darkness).
- `[?]` Open: the game does not open in the Client yet, so title, script and cues have no live check. The 25 scripts of v1.10 (`ecl.py dis
  --vm dkk`) send only songs 2-7 (130-135) and effects 2, 4 and 5, so Pools' SOUND handler (2-14 and songs) serves them all; missile type 42 needs its own row in `Fight.CokMissileCue`; the burst's
  fireball and a delayed blast (`EffectHandlers.SotsbBlast` plays the damage cue, which this program never plays) are the fight's.

## 16. The Dark Queen of Krynn DOS v1.1 (P, E)

Addresses are file offsets of DQK.EXE; DS begins at 0x63A20. Oracles on the program's own code: `ail_cpu_oracle.py`,
`dqk_music_oracle.py`; fixture `dqk/program-v1.1/music.json`; tests `RealModeCpuTests`, `DqkSoundTests`. Compared with DOSBox-X
captures: section 16.4.

### 16.1 Files

| File | What |
|---|---|
| `PCSPKR.ADV`, `TANDY.ADV`, `ADLIB.ADV`, `MT32MPU.ADV` | Miles AIL 2.x music drivers: one segment of code with a function table |
| `PCDQn.XMI`, `TYDQn.XMI`, `ADDQn.XMI`, `RODQn.XMI` (n 1-3) | the songs per device: files 1 and 3 hold one, file 2 six |
| `INSTR.AD` | the AdLib's instruments, asked for one by one |
| `SFXDQ.VOC` | 13 effects for the Sound Blaster, each behind a marker (0-12 in the file) |
| `SBDIG.ADV` | the driver that plays them: function 120 finds a marker |
| `SOUNDS.GLB` | the 13 effects again for the speaker: u16 rate, u32 length (both big-endian), 4-bit samples, low nibble first |

**Songs** 0-7: file 1, 2, 2, 2, 2, 2, 2, 3 (DS:1F21) and sequence 0, 0, 1, 2, 3, 4, 5, 0 in it (DS:1F31). E: songs 0 and 7 repeat, the
others end by themselves (1,183 to 2,176 ticks of 1/120 s on the devices run).

**Effects**: Creative 4-bit ADPCM at 7,407, 11,111 or 5,555 Hz. The decoder with the half-step term ends every effect near rest; the
one without it drifts away, and DOSBox-X's Sound Blaster plays the first one (section 16.4).

**Speaker effects** (file offsets, s250). The loader at 0x1213B opens the effects library as handle 23.
The effect list reader at 0x1B3D6 advances past the two-byte rate and four-byte length and calls the speaker
player at 0x1B6E7. At 0x0424F the player takes the low four bits of the first byte and dispatches on twice
that value through the 16 entries at 0x0420F. Each handler that continues uses the saved byte's high four
bits for the second table at 0x0422F. Those handlers read the next byte and go back to the low table.
The counter is in bytes. The low handler exits when it reaches zero, skipping the last high nibble.
The importer keeps the packed file. The client uses the Sound Blaster effects.

### 16.2 The sound unit (0xFEA6, dispatcher 0x10236)

Mode DS:ACD8 (`DQK.CFG` word 2): 0 speaker, 1 Tandy, 2 AdLib, 3 AdLib with Sound Blaster, 4 MT-32, 5 MT-32 with Sound Blaster, 6 none.

| Word | Does |
|---|---|
| 0, 1 | sound off, on |
| 2 | waits for the song's end |
| 3-15 | effect word - 3, which is the file's marker (the driver is asked for word - 2); a step, 11, becomes 14 or 15 where cell $003A is 3 or 6 |
| 0x20-0x27 | song 0-7 |
| 0x28, 0x29 | music off, on |
| 0xFF | silence |

An effect's word is Death Knights' effect number + 1. The program's own calls: 3 (0x5B996, 0x5C13A), 4 and 5 a message in a fight
(0x2437E, 0x24372), 6 a fighter goes down (0x2B086, 0x2B137), 7 (0x276C1), 13 a missile (0x27671), 8 a hit (0x261D0, 0x26436), 9
(0x54923, 0x5B98A), 10 a miss (0x2652F, 0x276FD), 11 a step (0x2560A, 0x43B2A), 12 (0x5B97E), 0x20 the title (0x3872D), 0x27 (0x387E1), 0xFF
(0x31ADE, 0x31BB1, 0x4B4C6).

What the words stand for (read s237): 3 a cast's flight and each further target's (0x5C0ED); 5 the effect message with flag 1 (0x24301),
4 with flag 0 (a damage); 7 a missile of item type 28, 29 or 67, 13 of the seven arrow types, 10 any other missile and a miss (0x275E8);
9 spell 51 and effect 91's lightning (0x5485B); 12 spell 47 and every other burst (0x249BF); 14 and 15 a step by cell $003A. Flag 1 comes from the
effect add with a line (0x0921C), a dead creature standing up again (0x093B1), 0x50221, 0x537B9, 0x53AEF and the spells 37 (0x566B6), 41 and 46
(0x5680E), 43 (0x56AAF), 131 (0x57417) and 137 (0x5832E). A line through 0x0B14E is silent. Pools sends its effect 6 at the same places:
`tpov_00ec:2601` with flag 1 is called from `tpov_007c:01ed`, `:0d33`, `:0dd0`, `tpov_00bb:2ec3`, `:3154`, `:336a`, `:342c`, `:3d31`, `:4e81`,
`tpov_00e2:20fc` and `:2293` (every far call in the image). Ours was silent at the effect add and at the spells' own lines until s237
(`DqkSoundEventTests`).

Every caller compared with ours (s239, `DqkSoundEventTests`, `DqkSoundTests`, `DqkClientSoundTests`): 3 at the cast and at each further target of a hold,
5 at the effect add, standing up, snakes (0x537B9), confusion (0x53AEF) and the spells' own lines, 10 at a thrown missile and once at an attack that
only misses, 12 at the bursts of the casts and of a draconian's blast (0x0993F), 14 and 15 at a step in the fight and in the 3D walk. By reading only:
5 at the stench (0x50221) and 12 at spell 124's burst (0x59259). Effect 133,
the fire around its carrier (0x4FFE2), starts with a burst of one ring, her picture 0x19 (Pools' 0x17), word 12, on the carrier's square (built s239).

### 16.3 Engine

The drivers aren't ported: `RealModeCpu` interprets their 8086 code and `AilMusic` calls their functions in the program's order (100
describe, 102 start, 150-152 a song's state, 155 and 156 instruments, 170 play, 171 stop, 174 status, 177 volume, 103 at 120 Hz), so each song is
the driver's own port writes. The speaker, the Tandy and the AdLib feed our chips; the Roland's MIDI is imported and run but there is no
synthesizer for it. `DqkSoundUnit` is the dispatcher, `VocEffects` the effects; the module part is `DqkSound` (module-format.md
section 10a). The Client plays them (s236: the title song recorded from it, the fight's effects by test).

**Songs on each sound setting (s237):** Speaker plays the speaker's form, Tandy and early Tandy the Tandy's, AdLib and every other setting
(Amiga, CMS, Innovation, Covox: she ships no driver for them) the AdLib's. All eight songs start and are heard on each: in the first ten seconds of a
song the output moves in 72 to 100 % of the tenths of a second on the speaker, 83 to 100 % on the Tandys, 97 to 100 % on the AdLib
(`DqkClientSoundTests.All_eight_songs_sound_on_every_device`). Only the MT-32's form is silent; no setting picks it and a synthesizer for it is not
wanted (user, s237): the same eight songs play in the other three forms.

### 16.4 Against DOSBox-X (s236)

DQK.CFG word 2 = 3, `sbtype=sbpro1`, `oplmode=opl2`, 48 kHz, recorded from the null sink's monitor. Ours: `goldbox-tools dqk-sound GAMEDIR OUT.wav WORD`
(through `DqkSoundUnit`).

- **Title song** (word 32, no keys; `music_wav_compare.py`): 102 of the original's 112 onsets have ours within 30 ms, the semitone spectrum correlates
  0.982 and is 0.8 dB (below 880 Hz) and 1.1 dB (above) away. Ours ends at 62.6 s; the original's last notes then ring out for a second.
- **Tempo**: the same, except that the original falls behind by 30 to 60 ms around 5 s and again at 35 to 42 s, at 15,000 and at 40,000 cycles alike;
  between them the lag stands still. Likely the timer waiting while the title loads its next picture `[?]`. The song is not slowed for it.
- **Effects** (save D of the fixtures: one step, then the fight with three dragons on Quick; `voc_wav_compare.py SFXDQ.VOC REC.wav`), best
  normalised correlation with the recording, with the half step / without. The first decoding is sample for sample what `dqk-sound` writes, for all 13 words:

| Word | With | Without | Heard |
|---|---|---|---|
| 4 damage | 0.992 | 0.549 | 8 x |
| 6 a fighter goes down | 0.971 | 0.499 | 4 x |
| 7 | 0.913 | 0.433 | 1 x |
| 8 a hit | 0.973 | 0.583 | 10 x |
| 9 (our name: bolt `[?]`) | 0.990 | 0.609 | 3 x |
| 11 a step | 0.997 | 0.955 | 3 x, the first as the party steps |
| 13 a missile | 0.986 | 0.771 | 3 x |

This fixes the words' effects and the decoder as DOSBox-X has it (no real card was heard).

- **The other six words** (s252; same setup, save D with other cells: `dqk_test_save.py SAVGAMD.QSV OUT.QSV 003A=3 0027=0`, and `003A=6`): all heard,
  so each of the 13 effects has now been heard in the original.

| Word | Scene | With | Without | Heard |
|---|---|---|---|---|
| 14 a step, cell $003A = 3 | Up, once | 0.957 | 0.594 | 1 x |
| 15 a step, cell $003A = 6 | Up, once | 0.987 | 0.715 | 1 x |
| 3 a cast's flight | Maigureigne casts Bless | 0.994 | 0.339 | 1 x |
| 5 an effect's message | Alaric casts Haste on the party | 0.911 | 0.163 | 5 x |
| 12 a burst | Maigureigne casts Fireball at a dragon | 0.982 | 0.388 | 2 x (the cast, then the burst) |
| 10 a miss or another missile | the fight on Quick | 0.952 | 0.575 | 2 x |

  In the fight on cell 3 word 14 is heard again as fighters step. A spell goes off later in the round than it is picked, so record the whole round.
  By reading only are still two *callers*, not sounds: word 5 at the stench (0x50221) and word 12 at spell 124's burst (0x59259). Which of word 10's two
  events was heard was not told apart.

## 17. Gateway to the Savage Frontier DOS v1.2 (P)

- **Effects** `tpov_017b:0000(n)`: digitized samples through DigPak (INT 66h, looked for as "KERN" before the handler, `:012d`), like Pools of
  Darkness (section 11). Nothing with the sound off (DS:6B4A = 3). The numbers are Curse's (2 cast, 3 damage, 4 effect, 5 body, 6 missile out, 7 hit, 8
  Lightning Bolt, 9 miss, 10 step, 11 Fireball, 12 missile in; 255, 0 and 1 do nothing). **3 and 6 have no sample and play 9's.** The program waits for
  the effect before, copies the block into a buffer and plays it at the rate word DS:1794 + 2n. The samples are preloaded into DS:A1E4 + 6n.
- **ZOUNDS.DAX** blocks 2, 4, 5, 7-12: block n is effect n (Pools: n - 1). Rates: 4000, 7075, 9000, 8200, 8000, 8101, 8107, 7546, 7075 Hz.
- **Music** `tpov_0160:0027(song)`: MUSIC.DAX block 0 is Pools' driver, block 1 the only song. `tpov_003d` starts it before the title's third page and
  stops it (`:01a9`) at the end; the last page stays up until the song has ended (`:01ea`) or a key. No effect ends it.
- **Script**: CALL $B200 plays $03DE below 0x80 as an effect, else as a song. No shipped script calls it.
- **Engine**: `GtsfSoundUnit`, `GtsfSound` (the module's `audio/dos/podSound.json` with a `rate` for each effect), `GtsfClientSound`. The samples play clean
  on every sound setting; the song plays on the setting's device. A sample's 8SVX header, a click in the original, is left out as for Pools.
- **The Amiga (imported s246, `GtsfAmigaSoundImport`):** `Sounds.glb` in Curse's format, the dispatcher `h0:2b82e` is Curse's (section on the Amiga's Curse): words, not effect
  numbers. Fight start 255 then 14 (`h0:5ede`, `:5ee6`), 18 (`:5fb2`), loot 16 (`:2a672`) and 255 after it (`:2a8fe`), defeat 17 (`:2ad66`), title 13 (`:1ed66`). The ending's
  16 and 18 (`:2965e`, `:296b2`) hang on +$99FE ($4CFF), which the game only clears: they never play. `GtsfClientSound` sends the words when SOUND is AMIGA.
