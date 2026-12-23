# Curse of the Azure Bonds: start menu, new game and save writer (DOS v1.3)

Status: **program read** (s94, `cotab13`; Create, Train and Modify s95, the icon editor and H s117, section 4a, each checked
under emulation). The menu
routine was **checked under emulation**: 600 cases, every menu state, entry routine call and ending matched
(`tools/scripts/cotab_startmenu_oracle.py` → `tests/fixtures-private/cotab/startmenu-oracle.json`,
`CotabStartMenuProgramTests`). The save writer was **matched with
DOS Curse's own saves**: `swg/`, `items2/` (Load A, Save D at the start menu) and `running/` (camp Save E),
`CotabSaveWriterTests`. The Client was **tried on Xvfb** (s94):
- the start menu with the program's words;
- Load A, Save C, Begin into script 1's opening;
- camp Save D, then a new run: Load D, Begin, back at the command line;
- `--area 3 --at 3,15,S`.

Code:
- Core `CotabStartMenu`;
- Data `CotabSaveGame.Build` / `LoadChar` / `Join`, `PorGame.CotabNewGame` / `LoadCotabSave` / `RunCotabBegin` /
  `SaveCotab` / `EnterCotab`, `CotabRosterFiles`;
- Client `PartyMenuFlow.Cotab` (`PartyMenuFlow.Cotab.cs`, on PoR's `PartyMenuScreen`), `ClientPlayer.SaveCotab` /
  `CotabSnapshot`.

Addresses are `tpov_NNNN:off` (GAME.OVR file offset beside them) or `root:off` (START, expanded image); DS offsets as
in `cotab-ecl.md`. Ghidra lists a routine's last-pushed parameter first (its `param_1`); the routines below are named
in Ghidra's order. Texts are named by catalogue key (`CotabTextCatalog`, imported into `text/en.json`), never quoted.

## 1. Main program (root:0130–0352)

After the unit initialisers, the start-up `tpov_0060:0054` runs. Then:
- The introduction `tpov_0039:0632` (section 1a), unless ParamStr(1) equals the word at root:0000 (root:0169–0178, a string
  compare; catalogue key `PartyMsg.StartWord`).
- The title menu (root:017f–01ca): `tpov_0104:03d8` with the prompt root:0006 and the words root:0025 ("Play Demo"),
  colours 13 / 10 / 15, under a time-out: DS:72B0 = 3000 hundredths of a second (30 s), answer key D (DS:72B4). The
  time-out is measured from the menu's own start (OVR 0x3C63C), so a key that moves the highlight does not restart it.
  Escape answers 0, which is not D. D sets the demo flag DS:4FD5.
- Unless D, or ParamStr(2) equal to the word DS:8C94 (a copy of DS:24EE made by the unit initialiser root:8110;
  `PartyMsg.DebugWord`), the code wheel `tpov_003f:0118` runs.

Then the loop:
1. Disk: DS:5C08 = 2, or 1 and the game speed DS:4FC2 = 9 for the demo (root:01f6–0236).
2. The start menu `tpov_00a7:01cc` (skipped by the demo).
3. The map loader's set-up `tpov_0116:0165`.
4. The area loop `tpov_003c:3758` (`cotab-ecl.md` section 7). In the demo it starts script 82 on disk 1 with nobody in the
   party and runs only the script's vector 4.
5. The new-game reset `tpov_0060:06e5`.
6. With the demo flag still set (root:02c7–031f): the introduction again, then the title menu with DS:72B0 = 1000
   (10 s, answer D again). Another key clears the flag and goes through the code wheel test as at start-up.

The program never leaves this loop on its own; Exit's quit (root:6700) ends it.

While DS:4FD5 is set the key read root:6812 does not wait: it returns 0 when no key is waiting, and the text pause
root:5516 does not wait either, so the demo's script runs through its pages by their own delays.

Client: `Program.cs` shows the introduction (`CotabIntroScreen`) and then the title menu
(`PartyMenuFlow.CotabTitleMenu`, a `ChoiceRequest` with `TimeOut` and `BlankScreen`) before the first start menu of
a Curse module without `--save` / `--area`; the start word (`--param WORD`, a session-only dev flag since s207; in play the START WORD row with DEBUG TOOLS on) is the command tail (ParamStr(1) / (2)). The code wheel is
dropped (copy protection, as for PoR). D or the time-out starts the demo (`CotabStartState.Demo`,
`EclVm.NewGameAlternate`). When the area loop ends (DS:4FE0: PROGRAM 3 or a wipe; `AreaLoop.Ended`), the explore
screen goes to a new start menu with the reset's start state (`ExploreScreen.CotabMenu` → `CotabMenuAfter`): after a
demo run the introduction first, then the title menu with the 10 s time-out.

The demo against DOSBox-X (s120; EGA, 3000 cycles, `START STING`, D at the menu; a shot every 1.8 s on both):
- The sequence is the same: the script's pages (the town picture and its two texts, the overland map and its text,
  the camp picture, the fight with the black dragons, the map, the treasure picture, the two end pictures), then the
  logo, title, names and credits, the title menu on a black screen for 10 s, and the demo again.
- The text pages keep step once ECL DELAY holds speed × 100 ms on Curse (the handler `tpov_003c:290b` calls root:57f9
  at `:2912`; the Client used PoR's 225 ms: each page stood twice as long). Shots 3, 4, 7 and 11 of the first three
  pages are equal pixel for pixel.
- The second run's position line reads `7,13 E 00:00` on both (the reset's facing 2 and a new clock). The Client
  showed the first run's last line (`N 00:02`) until the explore screen of another game takes the line anew.
- One run took about 107 s in DOSBox-X and 96 s in the Client. The fights differ (random numbers; three dragons and a
  lost fight in the Client's run, a won one in DOSBox-X's), and DOSBox-X stands about 15 s longer on the camp page
  before the fight (its loading at 3000 cycles is emulator speed; settled s151, rule (b)).
- **The fight's start, compared s125** (the parts that do not hang on the dice; DOSBox-X EGA at 3000 cycles, a shot
  every 0.5 s; the Client a frame every 0.11 s): DOSBox-X shows "A BATTLE BEGINS..." on row 24 under the camp page
  (one shot), then the combat frame with a blank arena and panel and the line still on row 24 (one shot), then the
  arena with the first creature's panel and its row-24 line. The Client goes from the camp page to the full combat
  screen between two frames: its line stands one update and its screen is built at once, as `CombatChooser
  .BattleBegins` says (the program's times here are its loading and drawing at 3000 cycles, not a Delay). The
  first full frames against each other: the frame (rows 0 and 23, columns 0 and 39: 124 cells) 0 cells apart, the
  panel's label rows and the ground equal wherever no piece or number stands; the trees, bushes and stones, the
  dragons' number and squares and the first creature to act differ (random numbers on both sides: the arena's
  scenery is rolled too), so the placement itself cannot be compared without one seed on both sides. A try at
  that (a state taken on the camp page, RandSeed DS:47F0 written, loaded with F12+L at the title menu of a new
  run) ended DOSBox-X at the load; not followed further.
- **The demo fight with one seed on both sides** (s129; `dosbox-trace-method.md` "Curse: the same dice without
  states" and "Seed at COMBAT"). Recipe: `cotab_dosbox_game.py IMAGE G --seed0 --trace`; SEEDPRB.COM built with
  `--defsym SEED_LO=0x3039 --defsym SEED_HI=0` (12345) into G; `DEADLINE=600 MACHINE=ega CONF_EXTRA=$'[dosbox]\nbochs
  debug port e9 = true\n[log]\nlogfile = L/e9.log' dosbox_xvfb.sh start :89 G $'SEEDPRB\nSTART STING'`,
  `fight_frames.py until :89 dosbox DEMO --font G/8X8D1.DAX` (waits for the title; with the probe resident the boot took longer than the 12 s without it, not measured), then `fight_frames.py
  grab :89 dosbox D.npz --font G/8X8D1.DAX --step '.*=d' --presses 1 --tail 140 --seconds 150`. The Client:
  `client_xvfb.sh start :90 --module MOD --cotab G0 --seed 0 --combat-seed 12345 --sound off --param STING` (`--param` is a session-only dev flag since s207), 8 s,
  the same grab (`client`, `--tail 100 --seconds 110`). `fight_frames.py ocr` of both from "A BATTLE BEGINS".
  - **No draw before the fight's COMBAT on either side**: RandSeed at COMBAT was 0 in DOSBox-X (`--seed0`, port E9
    `S 0000 0000`) and in the Client (`--seed 0`, `S 0000 0000`). Without `--seed0` the probe read `S 291A 1211`:
    the DOS clock of the boot (CX = 12h 11m, i.e. 18:17; DX = 41 s, 26/100), exactly what Randomize stored, so the
    probe reads the right cell and nothing is drawn from the start-up to the demo's COMBAT. So `--seed0` with
    `--seed 0` alone already starts both fights from one seed; the probe and `--combat-seed` give any other one.
    The Client's first fight after D is repeatable: two runs from 12345 both drew 2935 numbers and ended on RandSeed
    0x6545FFE0. A later demo run's fight (the title's time-out after a first run) went otherwise from the same
    12345 at COMBAT (a dragon, then Cynthia, against a dragon, then Rustle) not followed: the demo's dice are seed-driven; settled s151, rule (b).
  - **Equal**: the arena's scenery (the stone, grass, the tree and bush around the party; the view on Rustle's turn
    compared by eye, the two views a row apart), the party's squares, the black dragons' hit points (48).
  - **The first creatures to act: settled s130** (a Client bug). DOSBox-X: in all three fights seen (seed 0, 12345,
    and the second run after a seed-0 boot) every party member's panel came up before any dragon's (Grendel first
    from 0, Rustle from 12345; Rustle moves from 12 moves left to 1 and guards); the Client (s129) started with a black
    dragon. Cause: script 82 stores **SAVE 2 → $7ECB** (the surprise mask, bit 1 = the monsters) just before its
    LOADMON / COMBAT (with $7F70 = 0xFA and $7F71 = 8, the THAC0 cells); Curse's round start `tpov_008d:0000` reads
    the mask at [DS:4FB6] + 0x596 (= $7ECB) and the fight loop `tpov_0057:0100` clears it after the round start, but
    the Client read and cleared PoR's $6DCB, which is no Curse cell. So the dragons' 1d6 + adjustment − 6 fell to 0
    in round 1 in DOSBox-X and not in the Client. Fixed (`FightRules.BeginRound` and `Fight.Round` through
    `EncounterHost.ReadCell` / `WriteCell`, which put the PoR offset into Curse's $7C00 area; test
    `CotabPartyOpcodeTests.A_script_store_to_7ECB_surprises_the_monsters_in_the_round_start`). Real fights are hit
    too: SAVE 1 or 2 → $7ECB stands in ECL1 scripts 80 and 81, ECL2 3 and 4, ECL3 21 (four times) and ECL6 64, 66,
    69 (ECL2 2 stores 0).
    Rerun s130 from seed 0 (`--seed0` / `--seed 0`, :132 / :131): the panels go Grendel, Rustle, Cynthia, black
    dragon on both sides, and Rustle's first menu frame is equal pixel for pixel (0 of 64,000).
  - **Cynthia's first turn: settled s130 (follow-up)** (Client bugs). The records at Cynthia's turn (DOSBox-X state,
    `--seed0`, 3000 cycles; the fight list DS:6524, links +0x189) are the Client's: Rustle (MON 85, fighter 9, no
    spells), Cynthia (88, magic-user 9: memorised 0x0F ×3 Magic Missile, 0x22, 0x2F, 0x33), Grendel (90, cleric 9, no
    spells), all 0xF7 = 0xB2, +0x198 = 1, slots 0/1/2; Curse's Magic Missile entry (DS:37DC + 16 × 15) has priority
    4, range 6 + 4 × level. Both sides drew the same 2718 numbers to Grendel's turn (a 600-cycle state read 2722 inside
    it). The cause was **Rustle's walk**: the Client's screen wraps the fight's moves (`CombatChooser.ShownMoves`)
    and did not pass Curse's step on, so the interface's default ran PoR's step, which charges 2 / 3 halves whatever
    the terrain; Curse's `tpov_008d:0748` charges the destination's cost (DS:26A4) × 2 / × 3. Rustle's path crosses
    two cost-2 cells (terrain 0x35 at 27,11 and 0x34 at 26,7): DOSBox-X 12, 11, 9 … 3, 2, 1, 0 and stopped at 26,5;
    the Client 12, 11, 10 … 3, 1 and two squares further, with one more step's 1d100. That shifted the stream by 3:
    Cynthia's turn began at draw 2754 in DOSBox-X (its opening dice left combat +0x15 = 2) and 2751 in the Client, so
    the Client's dice reached Magic Missile at pass 4. Fixed (`ShownMoves.StepCotab`, test `CotabShownMovesTests`).
    The arena (1,250 cells) and the cost table were compared and are equal. Tool: the Client with env
    `GOLDBOX_RNG_LOG=1` writes to its log every draw (`R n value`), each fight turn's start (`T name draws seed`) and
    the arena and costs at the fight's start (`A` / `C` lines); a DOSBox-X state's RandSeed gives its draw count from
    0 by stepping the generator (no draw before COMBAT, above).
  - **Rerun s130 (seed 0, both sides)**: the turns go Grendel, Rustle, Cynthia (walks 12 → 0, guards), black dragon,
    Cynthia, black dragon, Rustle, Grendel, black dragon, Rustle, Grendel, black dragon, Rustle, Grendel on both; the
    dragon's steps (24, 22, 21, 19 … 14) and hits (Cynthia for 11, then 2) are equal; the settled frames of Grendel's
    and Rustle's turns, the guarding and the dragon's approach are equal pixel for pixel.
  - **DS:7600 built s130, writers read s131**: Curse's turn (`tpov_0057:0281`) sets the map display's flag to 0 for a
    hostile creature with no cell in view (`tpov_0121:0761(0)`), else 1; while 0 the turn's centring
    (`tpov_0121:1356`), the steps' scrolls and redraws (`:0748`) and the facing's scroll (`tpov_0121:0b3f`) are
    skipped. Its other writers are listed in `cotab-fight.md` "Turn": above all **each AI step** `tpov_005a:09d1`
    sets it again by the same rule (`:0d03`) just before the step's facing `0b3f(0, 0, new facing)`, so a dragon
    that walked unseen and ended a step half in view brings the view onto itself (ScrollView(its square, 3)) at its
    next step; the AI's cast stores 1 after the target's pick, before the caster's pose (`tpov_00c2:14fb`), not at
    its message. The Client: `CombatChooser.MapShown` (`CotabStepFaced`, `Posed`).
  - **The view at attacks: settled s131** (Client bugs).
    (1) The dragon's view move before its first attack on Cynthia (DOSBox-X: 4 columns left) is the step rule above,
    not the aim: the aim `tpov_005a:0db1` at `:10d5` pushes the attacker's square, delta 2, then `29bc`(attacker,
    target) (read again: the attacker is pushed first and `29bc` reads it as the start), as the Client did. The
    dragon's step ended half in the view (x 21), DS:7600 became 1 at its next step and `0b3f` centred the view on
    its square (view x 21 → 17); with the step rule every later settled frame is equal. s130's "opposite aim
    direction" landed on the same view by chance (not followed).
    (2) Grendel's sling from (27, 14) at a dragon at (17, 2): Curse's flight `tpov_00ed:1aa4` is not PoR's START
    0x25C9. When the icon leaves the view, the view is rebuilt centred on the target and the path is walked back to
    where it enters that view; the walk goes on from there (or ends, when the view was fixed on the midpoint).
    Also: each pass steps before it draws, the walk covers all but the line's last step, and the missile's pictures
    (`tpov_008d:2bf1`) are Curse's (0x2F, 0x62, 0x65 COMSPR 8 at 10 ms, others COMSPR 7 at 20 ms, the second picture
    not mirrored; 0x64 an arrow), aimed with `29bc`. The Client: `CombatChooser.FlightCotab`,
    `FlightAnimation.MissileCotab` (`CotabFightViewTests`).
    (3) The removal's skull (`tpov_0121:0e6f`) is drawn with `root:2c23` mode 5 (colour 0 see-through) over the
    ground that the cell redraw `:0572` puts back (tiles only): its colour-0 pixels show the ground's, where the
    Client drew grey: 4 pixels on Grendel's turn 8 and 9 on Rustle's turn 13 (the skull's eyes and teeth), now 0;
    most likely s130's "12 pixels on Grendel's turn" (that run's frames not kept).
  - **Rerun s131** (seed 0 both sides; `fight_frames.py grab` as above, `--tail 140 --seconds 150` / `--tail 100
    --seconds 110`; frames held 0.5 s or more from "A BATTLE BEGINS", lined up by panel name and row 24): DOSBox-X
    34 such frames, 25 equal pixel for pixel. Per turn (pixels differing in each settled frame): 1 Grendel 1547
    (below); 2 Rustle 0; 3 Cynthia 359 (guarding, below), 0; 4 dragon 0, 0, 0; 5 Cynthia 0; 6 dragon 0; 7 Rustle 0,
    0; 8 Grendel 0, 0; 9 dragon 0, 0, 3 (below); 10 Rustle 0; 11 Grendel 0; 12 dragon 0, 0; 13 Rustle 0, 0, 0;
    14 Grendel: its turn's first frame is equal (DOSBox-X 0.18 s, the Client 0.02 s), then DOSBox-X holds the fight
    screen 1.18 s with the combat palette gone (grey ground drawn black) before the overland map; the Client goes
    to the map at once (settled s132, below). "A BATTLE BEGINS" stays 0.77 s in DOSBox-X and under 0.5 s in the
    Client (settled s132, below).
    - Grendel's sling, 1547 pixels: the struck dragon's icon faces away in DOSBox-X (mirrored: 275 pixels left, the
      tree's under it). It was off screen when attacked, so the program kept the opposite facing that it stores
      first; the Client turns it to its attacker (`original-bugs.md` "An attacked creature off screen faces away").
    - Cynthia's guarding panel, 359 pixels (rows 7–8): the weapon line. DOSBox-X's panel shows no weapon through
      her whole first turn (moves and GUARDING, then 0.88 s more) and "QUARTER STAFF +1" first in a panel drawn
      after that, at the turn's end; the Client readies the staff at the AI's readying before her first step and
      draws it from there. **Settled s132** (display only): `tpov_005a:1673` readies as PoR's 0xBF8A (read whole),
      so the staff is readied before her first step in DOSBox-X too; but its redraw is the panel `tpov_00ed:0a2d`
      alone, which draws only while DS:75FF is set, and the turn start's panel has just cleared it
      (`cotab-fight.md` "The monster AI", `MonsterAi.EquipWeaponCotab`). Rerun s132 (seed 0 both sides, the same
      grabs): her GUARDING frames are equal (0 pixels) on both of her guarding turns.
      Same rerun, lined up by turn and by panel name + row 24 (frames held ≥ 0.5 s in DOSBox-X: 33): Grendel's sling
      1541 as above; then the struck dragon's icon (rows 10–15, x 80–127) faces left in DOSBox-X and right in the
      Client in every settled frame of turns 8–13 (1475–1574 pixels; the same with the Client's DS:75FE read taken
      out); the fight's end and closing pages as lane B's notes. **Not reproduced s133** (below): no Client bug.
  - **Rerun s133** (merged main, seed 0 at COMBAT on both sides: a fresh `--seed0 --trace` copy with SEEDPRB built
    with SEED 0, the Client `--seed 0 --combat-seed 0`, both `S 0000 0000`; the grabs as above; frames held ≥ 0.5 s
    in DOSBox-X, lined up in order by panel name + row 24 against the Client's frames held ≥ 0.3 s). Per turn
    (pixels differing in each settled frame): 1 Grendel 1547 (the logged original bug: the dragon at x 80–127,
    y 56–102 faces away in DOSBox-X); 2 Rustle 0; 3 Cynthia 0, 0; 4 dragon 0, 0, 0, 0, 0 (DOSBox-X holds five
    frames, the Client three, its last 2.77 s; the two extra are equal to it); 5 Cynthia 0; 6 dragon 0; 7 Rustle 0,
    0; 8 Grendel 0, 0; 9 dragon 0, 0, 0; 10 Rustle 0; 11 Grendel 0; 12 dragon 0, 0; 13 Rustle 0, 0, 0. So 24 of the
    25 fight frames equal, and the struck dragon (in view at x 64–127 from turn 8 on) faces the same way on both
    sides in turns 8–13: the facing the original bug leaves (the program's opposite store while off screen) shows
    only in turn 1; from the black dragon's turn 4 on (its steps set its facing on both sides) every frame is equal. The
    closing pages are equal as in s132 (turn 14's black-ground hold and the title's loading frames: machine). The
    same with a second Client run of main and with a Client built from s132 lane A's own tip (`e8403c1d`, only the
    3-pixel skull of turn 9, fixed by lane B): so lane A's readying / DS:75FE change turns nothing, and its
    turns 8–13 difference came from that run or its frame alignment, not from the program or the Client.
    - Turn 9, 3 pixels in a skull's see-through pixels (x 115–116, y 117–118): settled s132 (a Client bug). The
      skull is Cynthia's (the dragon's bite, 48 points): a party member. `tpov_0121:0e6f` redraws the cell `:0572`
      and draws the nine frames first, and only then stores the body entry and terrain 0x1F; the hold follows and
      the last `:0572` draws the body's ground. So the skull's colour-0 pixels (its teeth: COMSPR 11 and 139 have
      their 0s at the same places) show the old ground, and the bare cell after shows 0x1F's tile (its dark specks
      at those 3 pixels). Core's `CombatMap.Downed` puts 0x1F there before the Client draws the picture, so the
      Client drew 0x1F's tile under the skull. Fixed: `CombatView.HitMarkerGround` (the body's terrain before,
      taken from its entry) is the ground under the picture (`CombatScreen`; test
      `CotabFightViewTests.A_party_members_skull_stands_on_the_ground_before_its_body`). Rerun: 0 pixels.
  - **The `--seed0` copy without the probe (s135)**: two fresh copies of the v1.3 image run side by side on Xvfb
    (EGA, 3000 cycles, `dosbox_xvfb.sh`, `fight_frames.py until … DEMO` then `grab --step '.*=d' --presses 1 --tail
    60`, `d` pressed at the same moment on both): P = `--seed0 --trace` with SEEDPRB built with SEED 0 (port E9
    `S 0000 0000`), N = `--seed0` alone, no probe and no trace patch. The arena of "A BATTLE BEGINS" and Grendel's and
    Rustle's first frames are 0 pixels apart, the panel names and row-24 texts go the same way, and every settled
    frame of N (held ≥ 0.5 s, 12 in the 60 s grabbed) is found exactly among P's. So `--seed0` alone starts the demo's
    fight from seed 0, as s129 measured; the s132 run's other arena is not the copy's doing. Likely (not tested): that
    run's `d` came after the title's time-out had already played a demo, whose fight draws numbers (s129 saw a later
    demo run go otherwise). Use a fresh boot and press `d` at the first title.
  - **The fight's end and the closing pages: settled s132** (seed 0 at COMBAT on both sides: `SEEDPRB` built with
    SEED 0 and `--trace`, the Client `--seed 0 --combat-seed 0`; both read `S 0000 0000`. A `--seed0` copy without
    the probe and trace gave another arena in one s132 run; **not reproduced s135**, see "The `--seed0` copy without
    the probe" below). DOSBox-X at 3000 cycles: Grendel's turn 14 stands 0.18 s; the fight loop ends (its round end,
    then the clean-up `tpov_0057:004b`, whose last call `tpov_0121:0130` sets the EGA palette back: registers 0 and 8
    to 0 and 8, so the arena's ground, colour 0, turns black at once); then COMBAT's handler `tpov_003c:17e4` loads
    the overlays (`tpov_0045`, `tpov_0109`), runs the after-combat step (in the demo only the removal `:13c7`), loads
    BIGPIC 121 (`tpov_0110:080c(0x79)`, a disk read when another big picture was loaded), sets DS:4FD3 = 3 or 4 and
    redraws (`tpov_00ed:2a29`; mode 3: the view `tpov_010d:00ba` only). No Delay on that path: the 1.21 s the
    black-ground fight screen stands is loading at 3000 cycles (machine), and so is the 0.77 s of "A BATTLE
    BEGINS...": the fight start `tpov_005d:1c3b` holds `root:57f9` with row 24 blank, then prints the line and
    builds the arena (the `tpov_2479` part, `root:696e` between: a key check, no wait) with no hold. Not drawn by the
    Client: no frame of the program's own pacing is lost. Script 82 after COMBAT: DELAY × 2 (the overland map, 1.77 s
    / 1.83 s), $4BE6 := 1 (DS:4FD3 = 4), CLEARBOX, PICTURE 1 and three text pages with DELAY × 4 each, PICTURE 123,
    the AZURE BONDS title (PROGRAM 3), then START's title menu. Every page is equal pixel for pixel (0 of 64,000)
    once settled; DOSBox-X stands longer on four of them (4.78 / 3.67 s, 5.57 / 3.72, 6.95 / 5.01, the title picture
    0.86 s before its logo) while it loads the next picture: machine. One Client bug: the page after the fight
    showed the party list and position line as they were at the last frame the combat screen drew (a race: once
    Cynthia 40 HP okay and `7,13 E 00:03` against DOSBox-X's 0 HP in red and `7,13 N 00:04`; equal in another
    run). Curse's CLEARBOX `tpov_003c:2d38` draws both from memory (`tpov_00ed:0798`, `:2b66`, each returning at
    once while DS:4FD3 = 3); the Client's CLEARBOX now takes them at that point (`ClientPlayer.ClearBoxCotab`, test
    `CotabViewRedrawTests.Clearbox_draws_the_party_list_and_position_line_from_memory_unless_the_mode_is_3`).
    Rerun s132 (seed 0): every settled frame from "A BATTLE BEGINS" to the title equal except turn 1's 1547 (the
    logged original bug) and Cynthia's weapon line (359; equal with lane A's readying, merged s132).
  - **The party's icons: settled s130** (Client bugs). DOSBox-X draws Rustle, Cynthia and Grendel in their colours;
    the Client drew the current one as a grey figure and the others as dark outlines. Curse's ADDNPC
    (`tpov_00a1:357d`) loads CPIC block v1 into the new member's slot 0x143 (`tpov_012a:01d0(slot, v1, "CPIC")`,
    disk byte appended) and the icon drawer reads only the slot; the Client composed a party icon from the MON record's
    (empty) icon bytes instead. And Curse's CPIC load recolours from DS:0B20 to DS:0B30, two identity tables, so
    colour 13 stays (PoR's DS:0CD2 → 0CE2 turns it into 8; DS:0B40, 13 → 0, belongs to COMSPR / ICON): the Client's
    PoR recolour drew Grendel's (CPIC1 block 90; Rustle is 85, Cynthia 88) 42 light-magenta pixels black. Fixed: `IEclHost.LoadNpcIcon`
    (`EncounterHost` → the icon slot), `CombatScreen.Icon` (a Curse NPC member: its slot's picture),
    `CombatArt.Monster` without the recolour on Curse (`CotabCombatIconTests`); at each new or loaded game the party
    slots' pictures are forgotten, and a Curse Load loads each NPC member's (0xF7 ≥ 0x80) CPIC block 0x126 into its
    slot as the program's Load does (`CombatView.ResetPartySlotIcons`).
  - The Client starts every new game's generator from `--seed` again (`PorGame.CotabNewGame`), so the second demo
    run's fight starts from the same seed; the original keeps one RandSeed through the loop (its second run's fight
    differs from the first). Not changed (settled s151: the second run's fight depends on dice only; the party menu flow has its own generator too, `PartyMenuFlow.Random`).
- **The camp page, measured s122** (frame grabs with `fight_frames.py`, D at the title menu, from the page's text to
  the fight's line): 13.6 s in DOSBox-X at 3000 cycles, 2.5 s at 20000 cycles, 2.8 s in the Client. The other text
  pages: 6.8–7.2 s at 3000 cycles, 1.2–1.3 s at 20000, 5.8–7.2 s in the Client. The page's script bytes (script 82,
  $9AE0–$9B0B) are eleven `CALL $6803` (44 bytes; "twelve" in the s122 notes was a miscount) after the text, and no DELAY command before the fight (the other pages end in
  four DELAYs). `cotab-ecl.md` section 6 reads CALL $6803 as the next frame of the picture's animation and then
  `root:57f9` (speed × 100 ms): at the demo's speed 9 that is 11 × 0.9 s = 9.9 s of the 10.8 s the Client lacked (its
  CALL handler does nothing for $6803: no frame step, no pause). So the time is a program delay, not loading. The
  20000-cycle figures are not usable for delays (Delay runs short there, section 4a). **Not changed** (pace: the user's
  call); what to build is CALL $6803's frame step and pause. **Built s124** (`cotab-ecl.md` section 6, the handler read
  whole): each call draws the set's current frame, steps the index and holds speed × 100 ms. The Client on Xvfb
  (`client_xvfb.sh start :61 --module … --cotab … --seed 1 --sound off`, the title menu's 30 s time-out,
  `fight_frames.py grab :61 client OUT.npz --font 8X8D1.DAX --seconds 100`; second run of the demo's pages): the
  page appears at 85.77 s, its text is typed by 88.24 s, the fire's frame changes ten times 0.90 s apart
  (89.18–97.28 s; the first call draws the frame already up), the fight's line comes at 99.11 s: 13.3 s against
  DOSBox-X's 13.6 s (the 0.3 s left is within the loading at 3000 cycles, not separated).
- The title menu's screen is equal pixel for pixel (0 of 64,000).

## 1a. The introduction `tpov_0039:0632` (s117)

Pictures are blocks of TITLE.DAX; each page ends after its time or at a key (the wait `tpov_0039:0000`). Curse's key
flush root:6952 really empties the keyboard buffer (PoR's does nothing), so one key ends one page only.

| Step | What is drawn | Wait |
|---|---|---|
| Logo | block 1 at (0, 0) | 5 s |
| Title | block 2 at (0, 0), block 3 at cell (6, 11) | 10 s |
| Names | tune 12 (cue word DS:25C8), block 4 at cell (0, 11) over the title picture | 10 s |
| Credits | clear (root:56e2), the frame root:1403 with its two dividers, 34 text lines (`tpov_0039:01dd`) | 10 s |

The title, names and credits steps run only when CURSE.CFG's intro letter is F (DS:4FB1, read at root:223f); with any
other letter only the logo is shown. After the credits the screen is cleared (root:56e2): the title menu stands on a
black screen, its line on row 24 (DOSBox-X s120: rows 0–23 all black behind the menu).

Checked against DOSBox-X (EGA, 320 × 200 colour indices): the logo, title, names and credits pages and the title
menu's screen are equal pixel for pixel in the Client; page times 5 / 10 / 10 / 10 s and the menu's 30 s / 10 s as
read.

Core: `CotabIntro` (steps, times, the credits lines' positions; the lines' texts are the catalogue keys
`CotabIntro.0`–`29`), `CotabTitle` (the words, time-outs, ParamStr).

## 2. Start-up `tpov_0060:0054` and the reset `tpov_0060:06e5`

Both zero the four VM areas ($4B00, $7C00, $7A00, the script area) and set $4BE6 = 1, $4BF2 = 0. They also set:
- the square DS:7229 = 7, 13;
- the wall-set slots DS:722E (slot 1 = (0, 1), slots 2 and 3 = (−1, −1));
- the party list DS:6524 and the current member DS:6520 = nil;
- DS:4FCD = 0x8000, the game speed DS:4FC2 = 4, the disk DS:5C08 = 1;
- DS:4FD3 = 4, DS:4FD4 = 0, DS:4FDB = 0, DS:4FE0 = 0;
- the saved flag DS:5D0B = 0 and other display and combat bytes.

They differ:

| | start-up `:0054` | reset `:06e5` |
|---|---|---|
| facing DS:722B | 0 (north) | 2 (east) |
| pictures / animation DS:4FD7 / 4FD8 | 1 / 1 | kept |
| demo flag DS:4FD5 | 0 | kept |
| also | allocates the areas and buffers; the icon, picture and sound set-up; the effect table `tpov_0064:2ad8` | DS:4FB0 = 1 |

Engine: `PorGame.CotabNewGame(…, CotabStartState)`. It makes fresh memory with these values and the menu's party
($7F3E = its count), and it runs nothing. `CotabStartState.StartUp` gives facing 0 and flags 1 / 1. After an area loop
the Client passes facing 2 and the ended game's DS:4FD7 / 4FD8.

## 3. The start menu `tpov_00a7:01cc` (OVR 0x201B3)

PoR's party menu 0x19AE0 (`start-menu.md` section 2) with a twelfth entry, H, the human's class change. The routine:

1. On entry: DS:4FD3 is kept in a local and set to 0, and DS:75A1 (the debug flag) = 0.
2. Each redraw: the window `root:1330`; the party list `tpov_00ed:0798` when someone is current; the enabled bytes;
   the enabled entries from row 12. Each entry draws its hotkey character in colour 15 at column 2 and the rest in
   colour 10 from column 3.
3. The entries are string[40]s at DS:0553 + 42·i, each followed by its enabled byte (DS:057C + 42·i). Keys
   `PartyMsg.MenuEntry0..11`.
4. The menu `tpov_0104:03d8` with the hotkey line DS:052A (`PartyMsg.MenuHotkeys`: the twelve letters and J), the
   prompt `PartyMsg.ChooseFunction` and the colours 13 / 10. The call's two word-colour arguments are 0 (prompt
   colour 13, extended-key flag 1), which makes the routine's word list empty: Return is then not a key (the routine
   stays in its loop; with words it returns the lit word's hotkey). DOSBox-X s120: Return on the menu changes
   nothing. Client: the keyboard's Return is ignored on Curse's menu (`PartyMenuScreen`); the pad's A takes the
   pointed entry.

Enabled bytes (OVR 0x201D5–0x20279), `CotabStartMenu.Enabled`:

| Entry | With a current member | Without |
|---|---|---|
| 0 Create, 6 Add, 11 Exit | their bytes as they are (1 in the image), never written | same |
| 1 Drop, 2 Modify, 5 View, 7 Remove, 9 Save, 10 Begin | on | off |
| 3 Train | on when $7EA8 ≠ 0 or DS:75A1; otherwise left as it was | off |
| 4 H | on when ($7EA8 ≠ 0 or DS:75A1), the race byte 0x74 = 7 and no old class (below); else off | off |
| 8 Load | off | on |

$7EA8 (area offset 0x550 of $7C00) is the training hall's flag, which the hall's script sets before PROGRAM 0.

H's test is `tpov_00fe:13b2` (race 7) and `tpov_00fe:12aa` = 0x11. `12aa` looks for the first class level byte
0x111..0x117 that is not 0. When the byte where the search stops, read signed, is below 1, the answer is 0x11 (no old
class); otherwise it is that class.

**Keys.** An extended key in the set CS:013D = {Home, End} goes to the selection `tpov_00af:32cf`, which picks the
previous or next member. Then comes the party list. The menu is redrawn only when H's state changed and $7EA8 ≠ 0.
Other extended keys do nothing.

Every other key first clears DS:5D0B unless it is in the set CS:015D = {E, S} (`ClearsSaved`). Escape (0), space and
the letter of a hidden entry come back from the menu routine too: they run nothing but clear the flag. Then the key's
entry runs when its byte is set:
- **C, D, M, T, H, V, A, L**: Create `:0752`, Drop `:25da`, Modify `:2830`, Train `:4d07`, H `tpov_00fe:0eed`,
  View `tpov_00af:0b70`, Add `:3648`, Load `tpov_00a1:37b5`.
- **R** (with a current member): an NPC (0xF7 ≥ 0x80) goes to Drop. Anyone else goes through the roster writer
  `tpov_00a1:0dfc` with no stem, then `tpov_00a7:3a25(1, 0)` (`cotab-ecl.md` section 7: removed; $7F3E − 1).
- **S** (and the party list not empty): the save writer `tpov_00a1:3f5e` (section 5).
- **B**: when (the list is not empty and $4CFD = 0) or the demo flag is set (`BeginAllowed`). $4CFD = 255 after the
  end game (PROGRAM 8), so a finished game cannot begin again. Begin restores DS:4FD3 from the entry. With DS:4FDB = 0
  and DS:72A4 ≠ 0x50 it redraws (`root:1582` when DS:4FD3 = 3, else `root:1466`) and calls `tpov_00ed:0798`; with
  DS:4FDB ≠ 0 it redraws only when $4BF2 = 0. Then `tpov_0104:07ee`, $7EA8 = 0, and the routine returns.
- **E**: the yes / no `tpov_0104:11e4` with `PartyMsg.QuitToDos`.
  - On Y with a party and DS:5D0B = 0, a second yes / no: `PartyMsg.QuitUnsaved`.
  - Its N runs the save writer and leaves the menu up. Its Y quits (root:6700: a sound, the interrupt vector back, Halt).
  - Without a party, or saved since, the first Y quits.
  - This is not PoR's loop of saves until one succeeds (`CotabStartMenu.Exit`).
- **J**: a command-line string (`root:aa56(2)`) compared with DS:8C94 (`root:9b37`, the developer word); when equal,
  DS:75A1 is toggled and one of two messages shown through `tpov_00ed:172c`. Train with it (read s165,
  `tpov_00a7:4d07`): no status refusal, no 1,000 test, a held class whose XP is short of its next level counts and the
  XP is raised to that level's (before the two-levels-up cap), no hall messages, the mask without the hall byte, no
  fee; exactly the Amiga's free training (`cotab-amiga-art.md` section 7.2). Ported (`PartyMenuFlow.RunCotab` →
  `CotabTraining.Check` / `Train` with freeTraining); `cotab/train-debug-oracle.json` (`cotab_chargen_oracle.py …
  train-debug`, 900 cases), `CotabCharacterCreationProgramTests.Debug_train_matches_tpov_00a7_4d07_under_emulation`.

The routine is also PROGRAM 0's menu (`tpov_00a7:0000`, then `:01cc`; `cotab-ecl.md` section 6): the same loop on the
running game, where Begin returns to the script. Client: `ClientPlayer.CotabHall` runs the Curse flow on the game
(`CotabMenuHooks.Hall`).

### Checked under emulation

`tools/scripts/cotab_startmenu_oracle.py GAMEDIR OUT.json [N]` (unicorn venv) runs `:01cc` itself on made-up cases:
- 0–8 records with the race, the levels 0x111..0x118 and the NPC byte varied;
- $7EA8, $4CFD, DS:4FD5, DS:4FD3, DS:5D0B and the initial enabled bytes varied;
- 1–13 keys each: letters, space, Escape, extended Home / End / Up / Down; no J;
- yes / no answers.

What it traps:
- the menu routine, which answers the next key with its extended flag;
- every entry's routine, the roster writer, the selection, the yes / no and the quit, all logged;
- Save, which sets DS:5D0B;
- the removal `:3a25`, applied to the list.

The run stops when the keys run out. The log holds each menu call's enabled bytes, DS:5D0B and the current member,
plus the calls and the ending. On 600 cases (seed 1201: 51 Begin, 49 quit, 500 keys used up),
`CotabStartMenuProgramTests` replays the Client's loop on `CotabStartMenu`'s rules and gets the same log for every case.

## 4. The menu's entries

**Load** `tpov_00a1:37b5` (`cotab-ecl.md` section 7 "Loading a save"). It does not leave the menu: the menu stays up with the
loaded party, and DS:4FDB = 1 makes Begin enter the loaded game. Engine: `PorGame.LoadCotabSave` loads (memory, LoadChar
per member, map and wall sets) and runs nothing; `RunCotabBegin` then runs `EclVm.RunLoadedGame`. Load is offered only
with nobody current. Its slot question is the routine's own string "Load Which Game: " (OVR 0x1EE80, in the constant pool
ahead of `:37b5`; key `PartyMsg.LoadWhich`, in the catalogue since s95) followed by the letters of the saves present;
the Client's slot menu prints it on a Curse module (DOSBox-X s120: row 24 equal).

**Drop** `tpov_00a7:25da`:
1. Two yes / no questions: `PartyMsg.Drop` + name + `PartyMsg.Forever`, then `PartyMsg.AreYouSure`.
2. On two Y, a message through `tpov_00ed:172c`: `PartyMsg.YouDump` + name + `PartyMsg.OutBack` when the record's
   0x196 (in play) = 0, else name + `PartyMsg.BidsFarewell`.
3. Then the roster erase `tpov_00a1:0c90` and `3a25(1, 0)`.
4. Otherwise name + `PartyMsg.SighOfRelief`.
5. The party list after either.

Unlike PoR's Drop, Curse erases the character's roster files. The engine does not: the roster keeps every
character (user s193; before, only with the ROSTER DELETES option on, removed s193).

**Roster writer** `tpov_00a1:0dfc(stem, record)`:
1. It first checks the free disk space: the record + 0x3F per item + 9 per effect.
2. Without a stem (Remove) the name is cleaned by root:61ea and the file is `NAME.GUY`.
   - When that exists: `PartyMsg.Overwrite` + name + `PartyMsg.OverwriteEnd`, a Y / N key.
   - N asks for a new file name (`PartyMsg.NewFileName`, 8 characters) until one is given; it is tested again.
3. With a stem (a save's member) the file is `stem.SAV`.
4. The 422-byte record is written as it is in memory (its list pointers included).
5. `stem.SWG` is erased, then written with each item record (63 bytes, the list's live next pointers +0x2A included)
   when there are items.
6. `.FX` likewise with each effect (9 bytes, pointer +5).

Engine:
- `CotabSaveGame.MemberFiles` / `RosterFiles`, `CotabRosterFiles.Write`;
- the engine has no live pointers, so those bytes are what the record holds (the loader zeroes them);
- disk space is not modelled.

**Roster erase** `tpov_00a1:0c90(record)`: `<save path><cleaned name>` + `.GUY`, `.SWG`, `.FX`, each erased (the program
tests nothing first; a missing file is no error). Callers: the loader, the save writer, Drop.

**Add** `tpov_00a7:3648` (the program; since s204 the question and the list are the shell's, `ShellAdd`: Pool also lists the
Client's own PoR roster and saves, and the character manager is a fourth source):
1. The window cleared.
2. The source menu: `PartyMsg.AddFrom` and the words `PartyMsg.AddSources`. C → DS:759E = 0 (Curse files), P → 1
   (Pool of Radiance), H → 2 (Hillsfar); E or Escape leaves.
3. `tpov_00a1:0465` builds the list in the save folder (DS:5C0A) through the scan `tpov_00a1:008b`: with 0 `*.guy`,
   with 1 `*.cha` and then `*.sav`, with 2 `*.hil` (the patterns at `tpov_00a1:044d`–`045f`). The scan takes only files
   of the mode's size (DS:0511 + mode·2: 422, 285, 188), reads the name at DS:0508 + mode (0, 0, 4: a 16-byte Pascal
   string, a C string for Hillsfar) and one byte at DS:050B + mode·2 (0xF7, 0x84: the NPC byte; not read in mode 2).
   A file is left out when that byte is above 0x7F or its name, padded to 15, equals a party member's. The row is the
   name padded to 15 with spaces (DS:04F8); when the file name's characters 9–12 are `.SAV` (`tpov_00a1:0075`) the
   note `PartyMsg.AddSavedGame` (`:007a`) and the file name's 7th character follow; 40 characters at most.
4. The list `tpov_0104:0e9f` with the word `PartyMsg.AddWord` and the prompt `PartyMsg.AddPrompt`.
5. On Return or A, for an entry not marked (`PartyMsg.AddMark`):
   - LoadChar `tpov_00a1:22a0` (DS:759E's conversion) into a new record;
   - the entry marked;
   - the join test (`CotabStartMenu.AddTest`; the three bytes are named by Add's own messages, below);
   - on a join, `tpov_00a1:360a` (the icon slot 0x143 = the lowest of 0..7 free, appended, current, $7F3E + 1) and the
     combat icon `tpov_00a1:0a90(1)`;
   - otherwise the mark comes off, the record is freed and a refusal shows (`tpov_00ed:172c`).
6. The loop ends on E, Escape, six player characters or $7F3E = 8.

The join test walks the party until a member with the same name (Pascal compare) and icon byte 0x126 turns up: that
character is already in, so no join. On the way it counts:
- player characters (0xF7 < 0x80);
- ranger members (0x10D > 0, signed);
- whether a member is evil ((0x11B + 1) mod 3 = 0: alignments 2, 5, 8);
- whether a member is a paladin (0x10C > 0), keeping that member's name.

It joins when all of these hold:
- a player character while fewer than 6 are in, or an NPC while $7F3E < 8;
- the newcomer is not a paladin (0x10C = 0) or no member is evil;
- the newcomer is not a ranger (0x10D = 0) or fewer than 3 are rangers;
- the newcomer is not evil or no member is a paladin.

Otherwise the message, tested in this order with signed ≥ 1:
1. `PartyMsg.AddPaladinEvil`, then a delay (`root:57f9`);
2. `PartyMsg.AddRangers`;
3. the paladin's name + `PartyMsg.AddNoEvil`;
4. none for a full party or a member already in.

0x10C / 0x10D are the paladin and ranger level bytes of the class levels 0x109.. (`cotab-character-format.md`), 0x11B
the alignment.

Client: the three sources are built (`GoldBox.Characters.CotabAddSources`: the list and LoadChar by mode; s120). The
folder is the roster folder (the program's save folder). Curse: LoadChar through `CotabSaveGame.LoadChar` on the menu's
game VM (Curse's recalculations, `--cotab DIR`). Pool: `CotabPorImport.ConvertRecord`, the side files `NAME.swg` /
`NAME.fx` by the converted name, PoR's kept effects, then the same LoadChar. Hillsfar: `CotabHillsfarImport.FromFolder`
(`hillsfar-import.md`). Both use the character manager's fixed conversions (`original-bugs.md`: the Strength slip, a
saved-game member's racial effects, Hillsfar's lost items and effects) and need Curse's program tables; without them
the source shows "not in this build". The Pool list was seen in DOSBox-X (s74, `fixtures-private/cotab/por-import`:
four `.CHA` names, two saved-game rows with the letter, no NPC file) and is a flow test.

DOSBox-X against the Client, s122 (the files of `fixtures-private/cotab/por-import/por` and
`fixtures-private/hillsfar/run1/in` in `C:\SAVE\` and in the Client's roster folder; `a p`, End × 5, Return, `e`,
`a h`, End, Return, `e`): the source question, the Pool list (three `.CHA` names, then the two saved-game rows with
the note at column 16), the list after each End and after the pick, the Hillsfar list (six names) and the party
menu after the Pool pick are 0 pixels apart; the two added characters show the same AC and HP on both sides.
- **Hillsfar leaves the hall flag set.** Every Hillsfar path ends in the merge `tpov_00a1:1f35`, whose silent
  training writes $7EA8 := 0xFF and never puts it back. The start menu then offers Train (and H to a human) until
  it ends (section 3: the flag is cleared when the menu returns). Seen in DOSBox-X (CLERIC.HIL added: Train and H on the
  menu). An original bug, fixed in the Client (decided s123, `original-bugs.md`): `PartyMenuFlow.CotabAdd` puts the
  flag back to its value before the add, so the start menu shows no Train and no H after a Hillsfar add.
- **A missing file.** The merge opens the `.GUY` / `.CHA` through `root:5eb7(file, 0, label, path)`. That routine
  tests the file (`root:60d1`); when it is missing it swaps the two path strings DS:4F0A / DS:4F5A once and tests
  again; still missing and not quiet, it shows a line in colour 14 through `root:5d0a` and starts over: on drives A:
  and B: the label, the drive and ":" (a disk swap), on C: and above "Couldn't find " + the file name + its end
  (`PartyMsg.CouldntFind` / `CouldntFindEnd`, image 0x5E97 / 0x5EA6). It returns only once the file is there, so on a
  hard disk there is no way out (`original-bugs.md`). The Client shows the line once on the menu and leaves the list.
  `root:5d0a(text, colour)` (read s125): the text cut to 40 characters, row 24 filled with 40 blocks (character
  0xDB) in colour 0, the text written at column 0 in the colour, one key read (`root:6812`), the row blanked again;
  its writer `root:5c7c` → `root:5c10` is the BIOS character write, so the line stands in the ROM's 8 × 8 letters
  with its lower case, not in the game's font. `root:5d0a` has three callers: the two here and `root:64a8`.
  **DOSBox-X (s125):** `C:\SAVE\` with `BAKSHI.HIL` and its PoR record under another file name (`OTHER.CHA`, so
  the stored name matches and `BAKSHI.CHA` is missing); `a h`, Return on the one row: the list stays, its name no
  longer lit, and row 24 reads "Couldn't find BAKSHI.cha. Check install." in yellow (the `.HIL`'s stem as the
  directory gives it, the extension as the merge writes it). Return, Escape and E change nothing: every key blanks
  the row and the loop writes it again. **Client:** the same words and file name once on the start menu's bottom
  line, in the game's letters (capitals; it carries no ROM font), then the menu as before, nobody added. Before
  s125 the Client named the `.HIL`; fixed (`CotabHillsfarImport.FromFolder` names the file it wanted). Test
  `CotabStartMenuFlowTests.Add_from_hillsfar_names_the_missing_merge_file_once_and_adds_nobody`.

**Create, Modify, Train, H, View.** Create (`:0752`), Modify (`:2830`), Train (`:4d07`), H (`tpov_00fe:0eed`) and
the icon editor (`:3ec6`) are in section 4a. View uses PoR's character pages on the Curse record (the G8 raw-offset items:
AC and HP read PoR's fields).

## 4a. Create, Train and Modify (s95)

All three were **checked under emulation** with `tools/scripts/cotab_chargen_oracle.py` (unicorn venv; GAMEDIR =
the `GOLDBOX_COTAB_DIR` recipe). Its three modes write private fixtures, and each is matched byte for byte, RandSeed
included, by `CotabCharacterCreationProgramTests`:
- Create: `cotab/chargen-oracle.json`, 818 cases, seed 1301. Every race × gender × class × alignment, then 300 random
  ones, with 0..5 rolls again; one in eight answers No to the save question.
- Train: `cotab/train-oracle.json` (`… train`), 900 cases. Records Create made, then changed: XP × 0.5..40, coins,
  drain, status, hall byte 113 / 114 / 116 / 120 / 0xFF or random, the free flag, the answer, spell choices with
  Escape.
- Modify: `cotab/modify-oracle.json` (`… modify`), 700 key sequences on Create's records, some refused.

A changed rule makes the tests fail: the fixed thief value in Create gives 2,608 differences, the hall's per-class
level 829, a Con adjustment off by one 70.

Code: `GoldBox.Characters` `CotabCharacterCreation`, `CotabTraining`, `CotabModify` (beside the class routines of
`CotabPorImport`); Client `PartyMenuFlow.Cotab` (`CotabCreate`, `CotabTrain`, `CotabModifyEntry`; needs `--cotab DIR`).

### Create `tpov_00a7:0752` (OVR 0x20739)

The record is GetMem'd (0x1A6 bytes) and zeroed. Then:
- Icon colours 0x145..0x14A from DS:3EC2[1..6] (c + (c + 8)·16).
- 0x124 := 50, THAC0 0x73 := 40, status 0, in play 0x196 := 1, 0xDE := 1.
- 0x126 := Random(256), the first draw.
- Icon order 0x143 := 10.
- No portrait bytes: Curse has no portraits.

**The lists** go through the list menu `tpov_0104:0e9f`. Each has a label (`PartyMsg.PickRace` …) and Exit; Exit on any
list frees the record and leaves.
- **Race.** Six entries, as PoR: codes 1..5 and 7, with half-orc left out (position 6 → 7). Names DS:0E9E +
  10·code. Byte 0x74; icon size 0x144 := 1 for halfling, dwarf and gnome, else 2. The race effects (`tpov_00e3:13f0`:
  id, minutes 0, value 0xFF, on-remove 0, appended to the list at 0xF2):
  - halfling 0x61;
  - dwarf 0x61, 0x1A, 0x2F;
  - gnome 0x61, 0x12, 0x2F, 0x30;
  - elf 0x6B;
  - half-elf 0x7C.

  Halfling and dwarf lack PoR's 0x5A.
- **Gender.** Names DS:0F87 + 7·g; byte 0x119.
- **Class.** DS:3FFA + 14·race (count, codes); names DS:0CB8 + 27·code. Byte 0x75, highest level 0xE5 := 1, XP 0x127:
  25000, or 12500 for two classes, 8333 for three. Level 1 in each base class:
  - the paladin also 0x191 := 1 and effect 8;
  - the ranger, and the cleric/ranger (10), effect 0x86.

  With a thief level, the thief skills `tpov_00fe:0aea`, with Dexterity still 0. Then 0x12B / 0x73 from DS:3EA2 /
  DS:3E3A, and the saves `tpov_00fe:07fb`.
- **Alignment.** DS:41DA + 10·class; names DS:0EEE + 17·a; byte 0x11B. Then the age word 0x76 from DS:404E + 0x1C·race
  + 4·class (word base, dice count, sides): a single class rolls the dice. A multi-class takes base + count × sides of
  its cleric (8–12, the cleric/ranger included, which PoR left at 0), magic-user (13, 15, 16) or fighter (14) entry.

**The roll** (label 0x15A0, again after each Y to `PartyMsg.Reroll`):
- Each class level back to 1; exceptional Strength 0x1C := 0.
- **Each current ability 0x11 + 2i is the best of six (3d6 + 1).** As in PoR, the race adjustments test the race list's
  loop counter, which the list leaves at 7, so none applies (kept, as PoR's).
- Age steps DS:4124 + 10·race (four words; "older" = step < age):
  - Str: +1, −1, −2, −1, each only while Str ≠ 0;
  - Int: +1 at steps 2 and 4;
  - Wis: −1 unless older than step 1, then +1 at steps 2, 3 and 4;
  - Dex: −2 and −1 at steps 3 and 4;
  - Con: −1 at steps 2, 3 and 4.
- Limits: race DS:3F88 + 16·race (Str min / max / exceptional max by gender, then the pairs), then class minimums
  DS:4174 + 6·class.
- Wisdom 13 for 8..12 (the set at CS:0707 of `tpov_00a7`). Exceptional Strength Random(100) + 1 for 18 with a fighter,
  paladin or ranger level, capped by the race.
- Current HP := max (the previous roll's). Natural attacks 0x11C := 2, 0x11E := 1, 0x120 := 2; 0x125 := 1; movement
  0xE4 := 12. The spell slots 0x12D..0x13B cleared.
- Per class held:
  - the cleric: slot 0x12D := 1, then the Wisdom bonus `tpov_00fe:0686(0)` and every level-1 cleric spell of DS:37DC
    known;
  - the magic-user: slot 0x137 := 1 and spells 11, 18, 12, 21 known;
  - every class: the gold dice DS:45B3 + 2·class are rolled, but **the sum is never stored** (no starting gold).
- Platinum 0x103 := 300.
- **HP**:
  - 0x12C := `:49e0(0xFF)`: per class the better of two rolls of DS:081A dice of DS:0822 sides (one die above level 1);
    at or above the name level DS:3EBB a fixed total *replaces* the sum.
  - Max HP := (that + `:45c1`) div classes, or 1. `:45c1` is the Constitution bonus: DS:4281[Con] per class below its
    name level. A fighter, paladin or ranger (class byte 2–4) adds 1 for Con 17, 2 for 18, 3 for 19–20, 4 for 21–23,
    5 for 24–25. A first-level ranger doubles the total.
  - Current HP := max; 0x12C div classes.
- **The training**: DS:4FE1 := 1, the hall word [DS:4FB6]+0x550 := 0xFF, then Train `:4d07` until DS:75A0 ≠ 0 (below).
  The character starts at the level its XP buys: a human cleric is level 5.
- The page (`tpov_00af:0697`, whose stat recalculation `tpov_00ed:0c20` writes the record), then the question.

**Keep.**
1. The name: `PartyMsg.CharacterName`, root:53f6, 15 characters, asked again while empty. The routine (read
   whole s125): row 24 cleared, the prompt at column 0, then a loop on the key read root:6812: a key 0x20..0x7A
   below the length limit is appended and drawn in colour 15 at the next column (from the prompt's length + 1),
   Backspace drops the last character and blanks its cell, Return or Escape ends; the row is cleared and the text
   upper-cased. **No cursor is drawn** by it or by root:6812 (nothing blinks). The Client's Curse prompts
   (`PartyMenuScreen.DrawTextEntry`, `ExploreScreen.DrawTypedLine`) show none either; PoR keeps the Client's "_".
   Test `CotabStartMenuFlowTests.The_name_prompt_shows_the_typed_text_and_no_cursor`.
2. The icon editor `tpov_00a7:3ec6` (called at `:241d`; below).
3. Each permanent ability 0x10 + 2i := the current one, 0x1D := 0x1C.
4. The question `PartyMsg.SaveCharacter` + name + `PartyMsg.SaveCharacterEnd`. Y runs the roster writer
   `tpov_00a1:0dfc` with no stem; N frees the record.

The character never joins the party.

### Train `tpov_00a7:4d07` (OVR 0x24CEE)

**From Create** (DS:4FE1 = 1, mask 0xFF):
- the trainable classes: held, not at the race limit, XP ≥ the next level's (DS:4293 + 99·class + 4·level, a long) > 0;
- none → DS:75A0 := 1;
- else the level-up: each trainable class + 1 (a drained character gets drain back: 0xE8 − 0xE8 div 0xE7, 0xE7 − 1),
  then `tpov_00fe:03c6`;
- the magic-user's fixed spells by its new level: 2 → 15; 3 → 34, 10; 4 → 31; 5 → 47;
- while 0xE6 < 0xE5, the HP:
  - `:49e0(mask)` div the classes held (at least 1) onto 0x12C;
  - with `:45c1`, div the classes held (at least 1), onto max HP;
  - current HP keeps its distance below the maximum.

The race limits are by race, class and level with current Str 0x11 / Int 0x13:
- dwarf fighter 9, 8 with Str 17, 7 below;
- elf fighter 7 / 6 / 5, magic-user 11 / 10 with Int 17 / 9 below;
- gnome fighter 6, 5 below Str 18;
- half-elf cleric 5, fighter and ranger 8 / 7 / 6, magic-user 8 / 7 / 6;
- halfling fighter 6 / 5 / 4.

**In the hall** (DS:4FE1 = 0):
1. Status 0x195 ≠ 0 → `Hall.NotConscious`.
2. Gold (`tpov_00af:33ae`, (Σ coins × DS:0CA4 values + 100) div DS:0CB0) < 1000 and not DS:8B89 → `Hall.Costs`.
3. The first loop sums the held classes' bits DS:3EAA (byte) and the trainable ones. It caps the XP one below any
   class's two-levels-up value.
4. **A second loop keeps one class.** Among the trainable ones it takes the class whose XP for "level + 1" is highest,
   where the level is the **last held class's**, a value left from the first loop. It then applies that class's own
   cap. A multi-class character trains one class per visit. The test made with each class's own level gives 829
   differences.
5. A cap above 0 is written into the XP now, before the hall tests (fixed: on Yes only, `training.md` step 3).
6. Then:
   - no held class in the hall byte (low byte of $7EA8) → `Hall.WrongClass`;
   - none trainable in it → `Hall.NotEnoughXp`, DS:75A0 := 1.
7. The page: name + `Hall.WillBecome`, the lines `Hall.ALevel` / `Hall.AndALevel` + level + class name. Then
   `Hall.WishToTrain` (colour 13).
8. On Y:
   - `Hall.Congratulations`;
   - the fee `:4ae0(1000)` (PoR's 0x1DC6C on coins 0xFB.., values DS:0CA4), not with DS:8B89 or debug;
   - the level-up as above;
   - when the magic-user level rose or the ranger is above 8, the learn list `tpov_00af:347c` mode 4
     (`tpov_00c2:0a74`): spells 1..100 with a slot at record 0x12C + 5·class + level, castable by `tpov_00c2:001e`, not
     known. It is asked again until a spell is picked. An empty list learns nothing (PoR's max-HP write is gone).
   DOSBox-X s173 (save H of `tests/fixtures-private/cotab/hall-train`, PHILIPPE magic-user 5 to 6 in Tilverton's
   hall): "Congratulations..." replaces the question on row 24 **over the "will become" page**; row 24 is then cleared
   and the list drawn ("PHILIPPE'S SPELLS TO CHOOSE" with the row-2 rule; the last row lit); Next, Learn and the menu
   after are as the Client's. Frames reduced to EGA cells and compared by script: all equal after one fix. The Client
   had popped the hall's overlay at the message's pause (PROGRAM 0 in a running game) and shown the area's view with
   no line: `PartyMenuScreen` keeps the overlay while a hall message is up (the refusals too); test
   `CotabStartMenuFlowTests.The_halls_congratulations_stay_on_the_page_over_the_running_game`.

`tpov_00c2:001e` outside combat:
- cleric spells need Wis 9 and a cleric level (or an active earlier one), or paladin 9;
- druid spells need Wis 9 and ranger 7;
- magic-user spells need Int 9. The armoured human's test applies only with DS:4FD3 = 5.

The Client's hall byte is $7EA8's low byte. DS:8B89 is the end game's flag (PROGRAM 8 sets it at `tpov_003c:3169`,
`cotab-ecl.md` section 6; the inits clear it): training is free after the end sequence. Client: `EclMemory.EndGameTrainFree`.

### Modify `tpov_00a7:2830` (OVR 0x22817)

**When.** Only while the XP is still Create's (0, 8333, 12500, 25000) and 0xE6 = 0. Otherwise name +
`PartyMsg.CantModify`.

**Fields.** Eight, cursor on Strength: the six current abilities, max HP 0x78, the name. The menu `tpov_0104:03d8`
(`PartyMsg.ModifyPrompt`, `PartyMsg.KeepExit`). On the name field the keys are read raw (KeyPressed / ReadKey; Escape
→ 0).

**Keys.**
- Enter / End: the next field. Home: the previous one.
- Left / Right step an ability:
  - down: the race minimum, then the class minimum. Strength with exceptional > 0 lowers the exceptional instead;
  - up: the race maximum. Strength above it with a fighter, paladin or ranger raises the exceptional to its maximum.
- Wisdom sets slot 0x12D to 1 when it is set.
- Constitution:
  - down caps max HP at `:4793`;
  - up floors it at `:46ba`;
  - current := max.
- HP:
  - up caps at `:4793`: per class below its name level (sides + `:24ee`) × level (cleric, druid, ranger 8; fighter,
    paladin 10; magic-user, monk 4; thief 6; ranger and monk level + 1) as a byte; at or above it a fixed value
    replaces the total; div the classes;
  - down floors at `:46ba`: levels summed (ranger and monk + 1) with `:45c1` div the classes, or 1.
- `:24ee` Con adjustment: 3 → −2; 4–6 → −1; 7–14 → 0; 15 → 1; 16 → 2; 17–19 → Con − 14 for classes 2–4, else 2. Other
  Con values leave it unset (unreachable, settled s151); the limits keep Con at 3..19.
- The name field:
  - Left / Right move the cursor (wrapping);
  - Backspace / Delete remove a character;
  - a key 0x20..0x7A types over the cursor, and typing past the end adds a space.
- E (not on the name) or Escape: the old abilities, exceptional, max HP and name back; current HP := max.

The stats are recalculated (`tpov_00ed:0c20`) after every key.

**Keep.** The routine ends on a K that is not extended. Typed on the name field, the K is typed first. Then:
- the Wisdom slots rebuilt (`0686(1)`);
- 0xF8 := 1: the NPC treasure share (PoR's 0x85, which PoR's Modify sets the same way, `start-menu.md` "Keep";
  the share count is 0xF8 AND 7, `cotab-after-combat.md`);
- 0x12C := max HP − (Σ `:24ee` × level, the ranger + 1, at or above the name level name level − 1, a byte) div
  classes;
- the permanent abilities := current, 0x1D := 0x1C.

### The icon editor `tpov_00a7:3ec6` (OVR 0x23EAD; s117)

PoR's editor 0x1D1AC (`start-menu.md` "Icon editor"; ledger: 713 → 706 instructions) on the Curse record: head 0x141
(0..13), weapon 0x142 (0..31), size 0x144, the six colour bytes 0x145..0x14A, the current character DS:6520. Two
callers: Create (`:241d`) and the camp's Alter Icon (`tpov_009d:1dcd`, followed by the redraw `tpov_00ed:2a29`).

- **The same**: the state byte [bp-8] and its five menus (main, parts, colours, size, step), the kept values, Keep
  and Exit, the exit set CS:3E94 = {0, E}, the question (`PartyMsg.IconOk`, `tpov_0104:11e4(0xF, 10, 0xD)`) and the
  restart on No. The labels sit at the same cells (old row 6, new row 12, column 8; the frames line rows 10 and 16,
  column 3).
- **Curse's own**:
  - The menu lines are string[40]s at DS:0723 + 41·state (`PartyMsg.IconMenu1..5`), read by `tpov_0104:03d8` with
    the colours 0xD / 10 / 0xF. A key the menu marks extended does nothing.
  - On the main menu, color-1 and color-2 test the video byte DS:5000. With 0 (CGA) the routine shows
    `PartyMsg.IconNoColour` on the bottom line (root:579f, colour 14) and stays on the main menu.
  - The icon is built through the order byte: 0x143 is kept, set to 12 for `tpov_00a1:0a90(0)` and put back, so the
    preview lives in slot 12 (`:3c5b`, `:3b7c`).
  - The end is `tpov_0121:0130` (the palette back). PoR's reload of ICON blocks 0 and 1 into slots 11 and 12 on the
    overland (0x1D843) is gone, and nothing takes its place: `:0a90` loads the head into slot 11
    (`tpov_012a:01d0(11, head)`), merges it into the order slot's two frames (DS:65F0 + 8·slot) and frees slot 11
    again (`tpov_012a:0156(11)`). Curse's overland marker is no icon: it is the 8 × 8 cell DS:8C90 with its kept cell
    DS:65E4 (`cotab-ecl.md` "The overland marker"), so the editor leaves nothing for it (read s122).

**Checked under emulation**: `tools/scripts/cotab_icon_oracle.py` → `cotab/icon-oracle.json`, 700 cases (random
walks of 0..60 keys with Escape and extended keys, No answers, the video byte 0 / 1 / 2; 279 refusals), matched by
`CotabIconEditorProgramTests` on Core's `IconEditor` (`NoColour`, `Refused`).

### H, the class change `tpov_00fe:0eed` (OVR 0x3BB4D; s117)

Called with the current character. The menu offers it only in a hall (or with the debug flag) to a human with no
old class (section 3).

1. **The list.** A heading node (`PartyMsg.ChangeHeading`), then one node for each class of the race's row DS:3FFA +
   14·race (a count, then the codes) that passes the test `:0d3e`. The loop counter is the global DS:7761.
2. **The test `:0d3e`** (nested; `CotabClassChange.Qualifies`). The current class is `:1306`: a human's first class
   0..6 with a level byte 0x109 + class ≠ 0, or 0x11.
   - The class is not the current one.
   - Every ability the current class needs above 8 (its minimums DS:4174 + 6·class) is 15 or more.
   - Every ability the new class needs above 8 is 17 or more.
   - The alignment 0x11B is one of the new class's (DS:41DA + 10·class).
   - The abilities read are the bytes 0x10 + 2·i.
3. **No class passes**: the name and `PartyMsg.ChangeNotQualified` on the bottom line (root:579f(15, 4): the two colour
   bytes it hands to the text routine root:5029: 15 the ground, 4 the text; DOSBox-X s122: red on white cells, the
   text's cells only, for root:57f9's pause, then the row cleared), the list freed (`tpov_0104:1306`), return.
4. **The list menu** `tpov_0104:0e9f` (rows 2..0x16, columns 1..0x26, colours 0xF / 10 / 0xD, the word
   `PartyMsg.ChangeSelect`). 0 (Exit) returns with nothing changed; the list is not freed on that path. Other keys
   ask again until S.
5. **The change** (`CotabClassChange.Change`):
   - XP 0x127 := 0 and byte 0x11C := 2.
   - The class code is found by comparing the picked line with the names of classes 0..7 (DS:0CB8 + 27·code). A
     human's row holds only those. No match leaves 8.
   - The old class's level (`:1362`) goes to 0x111 + old class. 0xE6 := 0xE5, then 0xE5 := 1.
   - Level byte 0x109 + old class := 0 and 0x109 + new class := 1.
   - The fifteen slot bytes 0x12D.. := 0. A cleric gets 0x12D := 1. A magic-user gets 0x137 := 1 and the spells
     0x83, 0x84, 0x8A and 0x8D learnt.
   - Class byte 0x75 := the new class.
   - The message: name, `PartyMsg.ChangeIsNow`, the class name, `PartyMsg.ChangeIsNowEnd` (root:579f, colour 10).
   - The memorised spells 0x1E..0x71 := 0.
   - The class recalculation `:03c6`, then `:0686(1)`, `:07fb` and `:0aea` once more. The last runs whatever the
     thief level, with the stale bonus 7 (`original-bugs.md` "Thief skills +7").
   - Every item of the list whose class mask (DS:5D1D + 16·type) misses 0x12B and that is not cursed (0x36 = 0) is
     unreadied (0x34 := 0).

The old class comes back when the new level passes the old one (`:13d1`: `:1362` above 0xE6;
`CotabPorImport.EarlierClassActive`).

**Checked under emulation**: `tools/scripts/cotab_classchange_oracle.py` → `cotab/classchange-oracle.json`, 900
cases (records Create made, abilities, alignment, levels and items changed; 470 changes, 386 refusals, 44 Escapes),
matched byte for byte by `CotabClassChangeProgramTests`: the classes offered, the record and the readied bytes.

### In the Client

- **Fix set.** Create and Train run with the fix set the loader uses (`CotabTraining.Fixes.Fixed`: thief skills
  without the stale 7, `original-bugs.md` "Thief skills +7"); the byte checks use `Faithful`.
- **Modify.** The shell's screen (`ShellModify`, s203) asks the whole name (`CotabModify.SetName`); the program edits it key
  by key at row 1.
- **Icon editor.** The shell's (`ShellIcon`, s203) on `IconEditor`, in Create after the name and in the camp's Alter Icon.
  The Client draws EGA, so the CGA refusal never shows.
- **H.** `PartyMenuFlow.CotabChangeClass`: the list (the shell's page, s203), then the message through
  the hall's bottom line for speed × 100 ms (`HallScreens.Message(…, cotab: true)`). The refusal is red on white
  cells (`HallState.MessageGround`). The thief skills' stale bonus follows the fix set.
- **Tried on Xvfb** (s117, a fresh import, no `--save`): Create to the name, then the editor by keyboard (Parts →
  Head → Next → Keep, color-1 → Body → Next × 2 → Keep, Size, Exit, Yes; `TEST.GUY` holds head 1 and colour byte
  0x93), by the virtual pad (A on the lit word) and by the mouse (a click on a word of the line).
- **Against DOSBox-X** (s122, `MACHINE=ega`, 10000 cycles, 320 × 200 EGA indices; the Client `--scale 2
  --no-stretch`). 0 pixels apart: Create's four lists, the icon editor from Create (Parts → Head → Next → Keep,
  color-1 → Body → Next × 2 → Keep, Size → Keep, Exit, the question) and from the camp's Alter → Icon (Parts →
  Weapon → Next → Keep, color-2 → Weapon → Next → Keep, Exit, Exit, Yes), the save question, Add's source question and
  list, the hall menu, H's list, H's refusal frame, the menu after a change, and the first page after Begin with a
  party made in the menu (two characters created, added, Begin). What still differs is noise: the rolled values, the
  Client's grey help lines (rows 12–13 and 20–22 in play), the animated pictures' phase (the Client's text cursor
  at the name prompt was taken out in s125: the routine draws none). Fixed on the way:
  - the lists' label shows every time and the line reads Select, Exit from column 0 (`tpov_0104:0e9f`: a list that
    fits the 21 rows takes the shared top DS:72AC to 0; the caller's word `PartyMsg.PickSelect` / `ChangeSelect`,
    then " Exit"; `MenuHighlight.ListEnteredCotab`), Return takes the lit word;
  - no portrait frame on the roll page (`PartyMenuFlow.PortraitShown` is false on Curse);
  - Create's save question stands over the icon page in the normal palette, its prompt in colour 13;
  - Add's source question stands in the empty frame (`ChoiceRequest.EmptyFrame`); Add's list keeps the frame, the
    prompt and the list menu's paging, End / Home move the row, and the lit word is "Add " with its space;
  - after the camp's Alter Icon the text window is empty (the redraw `tpov_00ed:2a29`).
  - Timing: H's refusal stood 0.40 s in DOSBox-X at 3000 cycles (speed 4 × 100 ms, `hrun.sh`-style grab) and
    0.41 s in the Client. At 10000 cycles it stood 0.15 s: the program's Delay (`root:868c`, Turbo Pascal's) runs
    short at high cycle counts, so timings are taken at 3000 cycles only.
  - Recipe: `cotab_dosbox_game.py IMAGE L/dos`; hall save = `SAVGAMA.DAT` byte 2049 + 0x550 := 0xFF, SHARA
    (`CHRDATA5.SAV`) bytes 0x14 and 0x15 := 14 so H refuses her; the same files in a copy of the game folder, imported
    (`goldbox-import cotab L/game2 L/mod2`). Keys: Play, the wheel, `l a`, `h` (MATHEW's list), `e`, End × 4, `h`
    (the refusal; frames with `fight_frames.py grab … --rule '.*=h' --presses 1 --tail 1.5`), End, `h`, End, `s`;
    then `b`, Return × 2, `e a i`.
- J's debug flag offers Train and H everywhere; its Train is ported (s165, section 3 J).
- **Tried on Xvfb** (s95, `--module` of a fresh import, `--cotab`): Create through the four lists, roll again, the name,
  Save, then Add listing the new roster file. **The roll page shows wrong values** (AC 60, HP 0, Str 0): the character
  page still reads PoR's record offsets (PLAN step 1, G8).

## 5. The save writer `tpov_00a1:3f5e` (OVR 0x1F68F)

1. **Slot.** The slot menu: `tpov_0104:03d8` with the slot letters; with DS:4FD3 = 2 (camp) one byte argument is 1
   instead of 0: the menu routine's picture flag, which steps the loaded `PIC` set's frames while the menu waits
   (`tpov_0104:03d8`, read s148; display only). Escape leaves.
2. **Disk space.** DS:759E = 0, the save path checked (`FUN_31ec:0655`). The bytes needed: 0x3208 when `SAVGAMx.DAT` is
   not there yet (root:60d1), plus `FUN_31ec:3dab` over the party list: 0x1A6 a member, 0x3F an item, 9 an effect.
   The free bytes are DiskFree of the save path's drive (root:820e with UpCase(DS:5C0B) − 0x40). The save goes on when
   the free count is not negative and either above 0xFFFF or at least the bytes needed (an unsigned 16-bit compare).
   Else the message `tpov_00a1:3ecc` (OVR 0x1F5FD, `PartyMsg.SaveNoRoom`) through root:561a (ground 0, colour 14,
   then the key wait root:6812), and nothing is written. Ported s122: `CotabSaveGame.RoomNeeded` / `HasRoom`, asked by
   `ClientPlayer.SaveCotab` of the save folder's drive (`ClientPlayer.DiskFree`: the nearest folder that exists; the
   slot's engine save stands for `SAVGAMx.DAT`). The refusal is the caller's notice line (the start menu's and the
   camp's), with no save written. When the host cannot tell the free space the save goes on (the program refuses a
   drive it cannot read).
3. **Open.** `SAVGAMx.DAT` is opened for writing. On a DOS error: on drives A: and B: a message and another try (a disk
   swap); on C: and above the error text, and the save gives up.
4. **Header cells.** $4BFC = DS:4FC2 (speed), $4BFF = DS:4FD7 × 2 + DS:4FD8, $7F12 = DS:5C08 (disk).
5. **The file.** The disk byte, $4B00 (0x800), $7C00 (0x800), $7A00 (0x400), the script area (0x1E00), the position
   (5), DS:4FD4, DS:4FD3, the three wall-set slots (id and slot word each), the member count, and eight string[40] stems
   "CHRDAT" + letter + n (`cotab-character-format.md` "Save game"). The eight 41-byte slots are a stack buffer the
   program never clears: the bytes after each stem and the unused slots are stack leftovers, which no reader uses
   (written as 0 by the engine).
6. **Members.** For each member, `0dfc(stem, record)` (section 4), then the roster erase `0c90`.
7. DS:5D0B = 1.

DS:4FD3 when it writes: 0 at the start menu (section 3), 2 in camp (the camp menu `tpov_009d:242b` sets DS:4FD3 = 2 and
restores it when it leaves), the area loop's 3 / 4 elsewhere. DS:4FD4 is what the last load or mode change left.

Engine:
- `CotabSaveGame.Build(memory, party, letter, DS:4FD7, DS:4FD8, wall-set slots)` → `CotabSaveFiles` (the
  `SAVGAMx.DAT`, the member files, the roster files to erase);
- `PorGame.SaveCotab(letter, gameMode)`: the wall-set slots from `WallSetCache` (Curse stores the id as it is,
  `StoresTenAsZero = false`; the loader restores them from offset 12808 before the reloads);
- the Client keeps it as an engine save (`CotabEngineSave.FromOriginal`, `saves/cotab/x.json`);
- `goldbox-import save-export` gives the original files back;
- the roster erase is not followed: the roster keeps every character (user s193).

Checked (`CotabSaveWriterTests`):
- swg/ and items2/: the shipped save A with the fixture members, loaded with the program's recalculations (faithful),
  then written as D. `SAVGAMD.DAT` equals DOS Curse's byte for byte up to the name slots' stack bytes. Each
  `CHRDATDn.SAV` equals it up to the stale pointer bytes, and each `.SWG` / `.FX` up to the pointer bytes; the files
  present are the same.
- running/: the camp save written again gives the same file.

## 6. What the Client builds on it

- **Start menu.** `PartyMenuFlow.RunCotab` on PoR's `PartyMenuScreen`. The hotkey line is the flow's `Hotkeys` (with
  H). The entries are named from the module's texts (`IGameContent.ModuleTexts`, `PartyMsg.MenuEntryN`).
- **Saves.** The menu's Save before Begin writes the new game's memory: `CotabNewGame`'s state with DS:4FD3 = 0. Its
  Load reads no map (mode byte 0), and Begin then runs script 1 as a new game does. The camp's Save, SAVE ANYWHERE and
  the autosaves use the same writer (`ClientPlayer.SaveCotab`, `CotabSnapshot`), with DS:4FD3 = 2 as the camp sets it.
- **Load in play.** The QoL load paths (the save page, the explore screen's load) use `PorGame.FromCotabSave`. Curse's
  camp menu has no Load.
- **`--area N --at X,Y,F`.** `PorGame.EnterCotab`: the new game's state with no party, the square, $4BF2 = N on its
  disk, then the area loop's entry.
- **Roster.** Curse characters live in `saves/cotab/characters/` as the program's own `NAME.GUY` / `.SWG` / `.FX`.
  Remove and Create write there, Add lists there (decided s95); nothing erases there since s193.

## 7. Open items (s151: all settled or gaps named)

- J (OVR 0x2064D): ported (section 1's second word; it toggles DS:75A1 and shows the message `PartyMsg.FreeTrainingOn` /
  `FreeTrainingOff` through `tpov_00ed:172c`). What DS:75A1 changes in training: ported s165 (section 3 J).
- Create's, Train's and Modify's pages draw through PoR's character page (G8).
- The icon editor and H: settled s122 (section 4a "Against DOSBox-X").
- Add's Pool and Hillsfar lists: compared s122 (section 4 Add); the missing-file loop run in DOSBox-X s125 (section 4 Add).
- Begin's redraw choices: display only.
- The writer's disk-space check (section 5 step 2): ported s122.
- PROGRAM 0's Load: allowed by the routine only with an empty party; the Client's hall runs it as the start menu's.
  Read s120: the handler `tpov_003c:30fe` runs `tpov_00a7:0000` and `:01cc`, then the redraw `tpov_00ed:2a29` unless
  DS:72A4 = 0x50 or $4BE6 ≠ 0, and the script goes on after the PROGRAM command. The loader `tpov_00a1:37b5` is the
  same as from the start menu: the save's memory areas (the script area with them), DS:4FDB := 1, DS:4FD4 := DS:4FD3,
  DS:4FD3 := 0. So after a hall Load and Begin the running script continues at its old position over the loaded
  areas, with DS:4FDB still set until the area loop's next entry clears it. Read on s122:
  - Begin in the menu (`:01cc`, key B) with DS:4FDB ≠ 0 skips the frame and party redraw (only `root:1466` when
    $4BE4 = 0), calls `tpov_0104:07ee`, clears $7EA8 and returns to the PROGRAM handler, which returns to the
    script loop: the next command is read at the old code pointer, from the script area the save brought.
  - A save made under the same script as the hall: the bytes are the same, the hall's script goes on after its
    PROGRAM 0 on the loaded memory and ends; the area loop then finds no NEWECL, writes $4BF2 := DS:8B78 (the same
    id), runs its loaded-game redraw (`cotab-ecl.md` section 7: DS:4FDB ≠ 0 and DS:4FD3 ≠ 3) and clears DS:4FDB. Net: the
    loaded game at its saved place; the new script's init and vector 4 do not run, the tail of the hall's event does.
  - A save made under another script: the code pointer lands at the hall's offset inside the other script's bytes
    (anywhere, also inside a command), and the loop writes the hall's id over the save's $4BF2. What runs is
    whatever those bytes decode to: an original bug with no defined result (`original-bugs.md`).
  - Client (s124): the hall's Load makes the loaded game (`PorGame.LoadCotabSave`) and the menu goes on with its
    party; Begin after it throws `HallBeginLoadedException` (the game, DS:4FD3 of the menu's entry, the slot) out of
    the PROGRAM handler, which ends the running script's thread where it stands. The explore screen under the hall's
    overlay takes it (`ExploreScreen.HallBegin` → `Program.HallBeginInto`): Begin as the start menu's
    (`PorGame.RunCotabBegin` → `EclVm.RunLoadedGame`: DS:4FD3 back, $7EA8 = 0, the area loop's loaded-game entry) on a
    new runner thread, and the loaded game's explore screen replaces the old one. That equals the program in the
    same-script case but for the init / vector 4 (run here, not there) and the hall event's tail (run there, not
    here), and replaces the undefined case. A Begin without a Load returns to the running script as before. Tests:
    `CotabStartMenuFlowTests.The_halls_load_then_begin_drops_the_running_script_for_the_loaded_game`,
    `…_hands_the_screen_to_the_loaded_game` (the screens and the script thread, save A),
    `The_halls_begin_without_a_load_returns_to_the_running_script`.
  - **DOSBox-X (s125; EGA, 10,000 cycles).** Test save H = `cotab_test_save.py GAME SAVE H --recipe hall` (script 1,
    Tilverton, at 5,3 facing north: the hall's door; its square 5,2 has event 0x8C). Load H on the start menu,
    Begin, Up (the hall's event, "DO YOU WANT TO TRAIN?"), Y: the hall's menu with $7EA8 = 0x7F and $4C07 = 1.
    Remove × 6 (each at once, no question; a `<NAME>.GUY` is written), the four-entry menu, Load. States read with
    `cotab_dosbox_state.py`:
    - **Load A** (the shipped new-game save: $4BF2 = 0 and a script area of 7,680 zero bytes): after the Load
      position 7,13 facing 0, $4BF2 = 0, $7EA8 = 0, script bytes 0, DS:4FDB = 1, DS:8B78 = 1 (still the hall's
      script id), DS:4FD3 = 0. After Begin: DS:4FD3 = 4, everything else the same; the screen is the 3D layout's
      empty frame (no view, no party list, no position line) over the command line. The hall's script went on at
      $9011 in the zero bytes (opcode 0 = EXIT) and the move menu came back inside the same area-loop pass: $4BF2
      is not written, DS:4FDB is not cleared, the script's init and vector 4 never run (facing stays 0) and every
      vector of script 1 now points into zero bytes, so no event of Tilverton runs until the game is saved and
      loaded again. Return on the command line draws the area map and the position line "7,13 N 00:00"; the party
      list stays undrawn.
    - **Load H** (the same script as the hall's): after the Load 5,3 facing 0, $4BF2 = 1, $7EA8 = 0, $4C07 = 0,
      DS:4FDB = 1. After Begin the hall's tail runs over the menu's screen, which is not cleared: picture 4 and
      "'YOU'RE SHOWING GREAT PROGRESS. …' YOU EXIT THE HALL." on top of the menu's entries, press-enter, then the
      tail's step back moves the loaded party from 5,3 to 5,4 and the view is drawn over the left-over menu text;
      the party list comes back only with the next event's redraw. DS:4FDB stays 1 and DS:4FD3 = 4 from then on.
    Both runs are as read above (Begin with DS:4FDB ≠ 0 skips the redraw; the script goes on at its old pointer in
    the loaded bytes) except that the area loop's end (`$4BF2 := DS:8B78`, DS:4FDB := 0) is not reached while the
    party stays in the area: the event returns to the move menu, not to the loop's top.
  - **Client against it (s125, the same keys on Xvfb, save H in the Client's own save folder):** Load A + Begin in
    the hall gives the new game's start as from the start menu (7,13 facing east after script 1's init and vector
    4, the "YOU AWAKEN IN A SMALL ROOM" pages, view and party list drawn). The Client keeps this: the program's
    result is the bug of `original-bugs.md` "A hall's Load runs on in the hall's script" (a dead script or a
    left-over screen), not a rule.
