# Pools of Darkness: after a fight (unit `tpov_004f`)

PoD v1.10's step after a fight (and after COMBAT's treasure path), unit `tpov_004f`. Ported whole in
`src/GoldBox.Core/Game/PodAfterCombat.cs` (s176, lane X; host wiring s178) and confirmed by the unicorn oracle
`tools/scripts/pod_after_combat_oracle.py` (private fixture `pod/program-v1.10/after_combat.json.gz`, 2,700 cases, 122
of them dividing by 0) in `PodAfterCombatProgramTests`. Curse's partner is `tpov_0045` (cotab-after-combat.md); the
shape is the same, the figures and statuses are PoD's.

Raw 510-byte PoD records; the creature list is DS:9CF2 (`EclParty.Members`), the current creature DS:9CEE. The treasure
pool is DS:A7BE (money, three words) and DS:A7CA (items, 0x3F-byte nodes); DS:9CFA is the last thrown item.

## 1. The driver `:145f`

1. DS:B01E..B023 cleared, DS:7FF4 (monsters met) = 0.
2. Unless in the demo: the results `:072b` (section 2).
3. DS:880C (game mode) = 6; the removal `:1308` (section 4). In the demo nothing more.
4. DS:B01F = 1; every creature left is recalculated (`tpov_00ec:0ebf`).
5. The party gone (DS:8814): the screen is cleared, DS:9D92 / 9D93 = 2 / 6, the defeat screen. No summary, no loot,
   and the treasure list is not freed.
6. Otherwise: after a flight the pool's items are freed (else B01E = 1, B01F = 0); the summary `:0b99`; the loot menu
   `:107c` while the pool holds money or items; then the pool's items are freed (its money stays).
7. DS:8815 = 1; global bytes 0, 0x2E, 0x1B, 0x1D (no items), 0x1C (non-lethal), 0x1E (no experience) := 0;
   `tpov_00ec:3e0e`.

## 2. The results `:072b`

Curse's `tpov_0045:0556` in shape: who won, the share and award, the effects that end, what becomes of each party
member (the party prefix: the creatures before the first not-party one). PoD's statuses: 0 okay, 1 animated, 3 fled,
4 unconscious, 5 dying. Every party member loses the fifteen effects of DS:4016..4024 (`tpov_00e2:0104`):
03 0B 15 17 1B 23 1F 33 34 35 78 76 6F 6A 4D.

## 3. The share `:0247` and the award `:051d`

No Real48 arithmetic: root `0825:09bf` is LongMul and `0825:09da` LongDiv (signed, truncating; both checked in the
emulator).

- Share: every hostile creature (+0x1EF = 1) whose status is not 0, 9 or 3 sets DS:7FF4 and adds its experience word
  +0x198; one not in the party (combat record raw +0x12 = 1) also adds its three coin words +0x14B to the pool, and
  unless global byte 0x1D = 1 each of its items except type 0x49 is named, copied to the pool's head (+0x34 := 0) and
  bundled (`:0000`) when its count +0x39 is not 0. Then the pool's money × 2, × 250 and × 2200, and for every pool item
  before DS:9CFA its plus × 400 when the plus is above 0 (a 16-bit product, sign-extended), all divided by (global
  byte 0x1F − DS:C57A) as a signed word, truncated.
- Award (none when global byte 0x1E is set): each member in play and not animated gets its part added to +0x172
  (32 bits). The part: a bonus of share / 10 + share for a cleric with Wis above 14, a fighter with Str above 15, a
  paladin with Str and Wis, a ranger with Str, Int and Wis, a mage with Int, a thief with Dex above 15; classes 8,
  10..14 and 16 get share / 2; 9 and 15 share / 3; any other the share. Then +0x1EC := `tpov_00ec:38fa` (can train).
- Bundle `:0000`: every other pool item with a count above 0 and equal bytes +0x2F, +0x30, +0x31, +0x2E, +0x32, +0x33,
  +0x36, the word +0x37, +0x3C..+0x3E and +0x3C below 2 adds its count to the head and leaves the pool.

## 4. The removal `:1308`

Global byte 0x14 := 0. Every creature not a party member, or hostile, sets DS:7FF4, counts in global byte 0x14 when its
in-play byte is not 1, and leaves the list (`tpov_0075:3770(1, not party)`: the party count is lowered for a party
member). The others lose their combat record. The head becomes current.

## 5. The summary `:0b99`, the loot menu `:107c`, take `:0f77` and `:0e4b`

- Summary: no monsters met: that line; fled: that line, the pool's items and money emptied, share shown 0; nobody
  okay in a non-lethal fight: lost, share 0; else won. The experience line unless global byte 0x1E; the treasure line
  (treasure / none) when monsters were met.
- Loot menu, until Exit: View, Take (money or items in the pool), Pool, Share (money in the pool), Detect (items in the
  pool and a current member in play knowing spell 5, 0x0B or 0x4D in its bytes +0x1E..+0xAA), Exit. Esc is Exit; the
  arrows move the current member. Exit with treasure left asks first.
- Take: no money: the items; money only: take money; both: a Money / Items / Exit menu until exit or either runs out.
- Take items: until leave or the pool is empty, the pool's items are named and listed; the chosen one, taken by the
  current member, leaves the pool.

## 6. Original bugs (original-bugs.md), fixed

- The bundle's +0x3C..+0x3E tests compare an item with itself (always equal); the fix compares them with the head
  (`PodAfterCombat.KeepBundleCompareBug` keeps the original for the oracle).
- The share divides by 0 when every member is out of play (run-time error 200 in the original); the fix is a share of 0.
- The fled summary frees the pool's items but keeps the list head DS:A7CA, so the treasure line and the loot menu see
  freed items; the fix empties the pool (`KeepFledPoolBug`).

## 7. On the host (s178)

`PodHostScreens.AfterCombat` runs the step after every hosted fight (`PodHostScreens.Fight`) on the VM's treasure pool and
the fight's combat records; the screens go to the player (`AfterCombatPlayer`). Not ported `[?]`: item naming
`tpov_00ec:0484`, Detect Magic, View, moving the current member with the arrows, the defeat screen's own texts (the
module's keys stand in). Headless (no Client chooser) the loot is left at once: View does nothing yet, so a fixed answer
would loop.
