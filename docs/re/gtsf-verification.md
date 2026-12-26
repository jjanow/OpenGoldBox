# Gateway • DOS v1.00 and v1.2 verification

s247. The rules profile uses v1.2 with each installation's own encounters and scripts. We ran both DOS programs and checked the port on the same inputs. The results below distinguish shared behaviour from actual release differences. The test party is synthetic for the routine checks and the shipped six for the Client scenes.

## How to repeat the checks

Use installed folders built by `tools/scripts/test_data.sh`. Below, LATE and FIRST stand for the folders it exports as GOLDBOX_GTSF_DIR and GOLDBOX_GTSF10_DIR. Use fresh filenames in scratch. Each program runs its own unpacked GAME.EXE and unmodified GAME.OVR under Unicorn 2.x via por_emu, at its own DS and overlay addresses.

- `python3 -B tools/scripts/gtsf_script_oracle.py LATE late.json` and the same with FIRST and first.json. Compare both with `tests/fixtures-private/gtsf/script-oracle.json`. The two DOS outputs matched the stored cases byte for byte. **960 cases per release**. The comparison to the port is `GtsfScriptProgramTests`. Its synthetic party uses the shared VM profile. The two DOS runs and the file comparison
  are manual steps. The test suite runs the engine against the stored results once, with the v1.2 data prerequisite. The ten groups cover finding and destroying items, experience, spell lookup, party healing, coins, monster loading, comparison and the two record views. The oracle supplies decoded operands and traps services such as drawing and record loading. See [the handler notes](gtsf-scripts.md) for the exact boundaries.
- `python3 -B tools/scripts/gtsf_party_oracle.py LATE FIRST` checks both results and prints the cases for `gtsf/party-oracle.json`. **110 records per release** at 010F:03BF and 010D:03BF. The original recalculation executes through its subcalls. Seven single classes at each legal training level with Wisdom 12 and 18, and four class changes one level below, at and above the former level. Both programs and both imports in `GtsfPartyTests` give the same base attack byte, five saves, highest level, attack count field, item mask and 15 spell slot counts. Empty packs and neutral ability inputs apart from Wisdom. This exercises the program before equipment changes, and the earlier-class rule without a magic item or temporary effect.
- `python3 -B tools/scripts/gtsf_release_probe.py LATE FIRST` walks the overlay directory and checks two places that changed. It stops at code addresses before drawing or casting and after the first party scan respectively. Results below.

Only the 960 script cases and 110 character records are comparisons with the engine on common output. There is no claim of a comparison for every fight, spell or training path. Most of the routine ledger still rests on reading. The original bridge error, disease and the endless special fight are deliberate corrections.

## Reviewing the first executable

Pair the 51 overlay units by file order. Read the far entries from each stub at +32, step 5, target at +2. Ignore the version-dependent file positions. Align code by entry points, near targets and matching stretches inside the units. The root System unit moves from segment 0341 to 0343. The folded overlay used by the importer cannot be used to execute these calls.

Of the 51 pairs, 39 have equal lengths. `gtsf_release_probe.py` checks these from beginning to end. At a mismatch it accepts a word move
of −1 or −2 in the segment range 0044..04C7, or +2, −6 or −10 in the globals range 5400..A3FF. It then resumes after the word.
This screen found **38 pairs with no other differences**. It does not identify the meaning of an address. The result includes the entire
class unit, operand decoder and all the services used by the script comparison. The overlay service traps used there have the same unit sizes and offsets. The root allocator moves from segment 0341 to 0343. The changed script unit's length differs only at its tail, beyond every probed handler.

The only equal-length pair with other changes was **004A/0049**. Fifteen bytes differ after the screen, from :03AA to :03DF.
In 1.00 the temple sets its removal switch (DS:825E) before the disease loop. In 1.2 it sets DS:825C inside the loop before each call.
The four ids, their order, the call at :03D4 and the reset on exit agree. The difference matters if a handler clears the switch before
another disease is removed. Both installations use the later rule in the engine.

The other 12 units change length. The table uses v1.2 numbers first. The 1.00 number follows the slash.

| Units | Review of changed code |
|---|---|
| 0040/0040 | The install routine at :3F67 sets the second callback as well in 1.2. It now exposes the loop at :0000 outside the unit. The loop exists in both. The operands around :1628 are loaded into locals in a different order. The CALL handling around :31CA includes the new switch in its test and reset. All the probed entry offsets in the unit agree |
| 004D/004C | :0566 after combat. The later release first looks for a standing player character. The early release goes directly to scanning for fled members and tests the two side lists. The later code also changes the walk after the last enemy is gone. This is the area of the special battle bug. See [fight notes](gtsf-fight.md) |
| 0061/0060 | :1373 computer turn. The later program calls 00FE:2D17 to finish the creature's actions on the branch at :1458. The old version goes straight to the next test |
| 006A/0069 | Effect handlers. The added check at :1288 and :1328 respects the camp FIX flag. :379D supplies effect A1 and the dispatch initialisation is longer. The old effect table stops short of this addition |
| 0097/0095 | :5069 bypass under the test menu's DS:A1CE. The test menu is outside the port |
| 00A9/00A7 | Map editor, new helper at :096A and its keyboard path |
| 00AC/00AA | Camp changes at :2268 and the later menu, including checks around the first party member, FIX and the surrounding DS:540B writes |
| 00B0/00AE | Roster and save setup, including the extra copy of global +1E4 to DS:9E86 and the indirect call at :3C31 |
| 00B6/00B4 | Title menu at :0770 handles returning with an empty party |
| 00D3/00D1 | Spells. Underwater check at :3B05. Calls in :328E and :519B run with the effect removal switch set. Spell dispatch entries move |
| 00F4/00F2 | The A1 removal at :0F40 is new. :1A03 and :1A1C bracket the effect removal call with the same DS:825C switch |
| 0168/0166 | String and input handling, including the title version. No rules change identified there |

The data changes after display strings are at DS:541C and :541E. The root's overlay and memory setup reads them (including the interrupt 67h allocation path). They are outside the rules tables. The lookup at DS:1498 gives the same seven training limits. The level, save, spell and experience tables are compared by the release tests. Both versions use the same packing for the character cases.

The oracle uses the actual working globals. The party head, current character and game pointers move by +2 in v1.00 (77C6, 77C2, 5D6A). Comparison flags and the encounter switch move by −6 (891A, 9E74). Stubs 0053 and 005E become 0052 and 005D. The oracle's later units 00CB, 00FE, 0138 and 0157 move down by two. The handlers and trapped service offsets used there keep their offsets inside their own units.

## Checks where the versions differ

The s246 import decision uses v1.2 rules for both installations. The port has one Gateway profile. The original executable comparison below records where that choice affects play.

| Input | DOS 1.00 | DOS 1.2 | Engine |
|---|---|---|---|
| Fireball on land | enters cast | enters cast | cast |
| Fireball under water | enters cast | refuses | refuses for both, `GtsfSpellTests` |
| One party member with status 0 / 3 and no opposing survivor | flight flag 0 / 1 | flight flag 0 / 1 | the special fight counts who can still stand, `GtsfFightTests` |

The fireball probe enters 00D1:3AEA and 00D3:3B05 with the word at game +3EE set to 0 and 1. The old entry goes straight to setting DS:825F. The later one branches to :3B29 for the refusal or :3B36 for the cast. No roll or damage is simulated. The flight probe enters 004C:0566 and 004D:0566, with a player-side member and a separate fight record, and reads DS:56AD after the flight check. It stops before awards and clean-up.

The 1.00 and 1.2 installations have the same party files and item type file. Character, equipment and effect lists of monsters differ on disks 2–6, loot on disk 6, scripts in 11 areas. Of 81 initial effect records on 1.00's monsters the largest id is 9F. All 41 distinct ids occur in 1.2 too. Its 85 records include two further ids, 69 and A1. The old release has no shipped monster with A1. Keep the own-release records. The saved module id and the bridge fix stay release-specific.

## Targeted Client scenes

`GtsfModuleTests.The_four_statuettes_survive_a_reload_and_the_ending_returns_to_play` loads each release through its importer and the Client's player and script runner. The test verifies the six names after both reloads and at the finish. It runs one or two instructions per award, jumping between the scenes and past the fights. It checks the six names after both reloads and at the end. It carries the actual flags over the jumps.

- 9:$91A0 and 13:$9422 (1.00 $9421) set the first two bits at $4C27. At 20:$8AB8 (1.00 $8AAD) the refusal branch runs. Save and reload through the Client, then check the two bits again.
- 17:$95DA and 18:$9234 complete the mask and set $4C40. Save and reload again. Check the complete mask, $4C40 and the roster. The gate now branches to $8B11 (1.00 $8B06) before the guards.
- 27:$8A78 (1.00 $8A64) takes the victory branch facing north. The test follows NEWECL to area 28, sees the ending pages, checks $4D02 = 1 and the return to area 1, still in play.

The scene checks exercise persistent quest state and the actual chain of scripts at the finish. Earlier Client checks cover the opening, battle, travel, shops, the bridge and the maze. The saved state is synthetic at the jumps. Walking between rewards and winning the last fight are outside this test.
