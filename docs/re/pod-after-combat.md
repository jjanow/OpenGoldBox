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

## 6a. The screens (s185, against DOSBox-X)

- Summary `:0b99`: `root:14f4`(0) (CLEARBOX (0, 0)..(38, 22) by `root:1637`, the outer frame `root:14e6`), then each line
  by `root:4b44`(1, row, 10, 0, text): the first (fled DS:23B4, lost DS:23DD, won DS:2406, no monsters DS:2481) on row 3;
  unless global byte 0x1E, DS:24D3 + the share (`root:998d`, no width) on row 5 and DS:24FC on row 7; with monsters met
  DS:2481 (treasure) or DS:24AA (none) on row 10; then `tpov_0108:1009`(DS:278C "", DS:0E12 "Press button or enter to
  continue", 1, 0), the one word lit.
- `tpov_00ec:2ed1` in mode 6 (the loot menu's start and the take loop's end): `root:153b`, PIC block 0x81 ("PIC",
  CS:2ECD) loaded (`tpov_0111:01f1`) and frame 0 drawn at (3, 3) (`tpov_0111:00a8`(0, 1, 3, 3)), the party list
  `tpov_00ec:07c0`, DS:D91E := 1. No position line `:301c` in this mode.
- Take list `:0d89`: `root:14f4`(0), `tpov_0108:00cb`(0), `tpov_0108:1d45`(DS:2AC0 "items : ", DS:30C9 "Take", 1, 1,
  0x26, 0x16, list, exit 1, last 0, ...).
- Leaving with treasure: DS:2525 in 10, then DS:254E in 15 (`047f:0498`'s colour argument).
- Party list `tpov_00ec:07c0`: `PodPartyListDraw` (column 1 in mode 0, else 0x11; "Name" CS:07B4 and "AC  HP" CS:07B9 at
  row 2 in 15; members from row 4: the current one's name in 15, the others' by `:1c22`; AC `:0b21` at 0x20 + k, HP
  `:0baa` at 0x24 + k right-aligned by digit count).
- On the host: `IPodPlayer.Page` (with `PodCharacterPage.Draw.Frame` for `root:14f4`), `ViewPicture`, `SetListWindow`,
  `PrintIn`. Xvfb and `PodAfterCombatScreenTests`: summary, loot menu, take list and the question equal DOSBox-X
  (save `sasha`).

## 7. On the host (s178, completed s183)

`PodHostScreens.AfterCombat` runs the step after every hosted fight (`PodHostScreens.Fight`) on the VM's treasure pool and
the fight's combat records; the screens go to the player (`AfterCombatPlayer`):

- Item naming `tpov_00ec:0484`: `PodItemNames` with the program's word table (`PodHostScreens.ItemNameDetect`), the name
  stored in the item's +0; "* " when a party member holds effect 5 (the routine's scan of DS:9CF2). The take list
  (`:0d89`) shows the stored names.
- The loot menu and the take menu are key menus (`IPodPlayer.KeyMenu`): Escape, Up and Down come back as the extended
  keys of DS:AAE6; Up / Down move the current member (`tpov_00aa:2f7b`, `PodMemberKeys`).
- View `tpov_00aa:0c9d`: the View hook (`PodViewLoops.View`) with DS:880C = 6 as the step set it.
- Detect `tpov_00bb:121c`(var, 0, 0, spell) outside a fight: `PodHostScreens.LootCast` = `CampCast.Run` on PoD's spells
  (no announce, not an item): the target mode byte DS:6521 + 16·id (the kit's `Target`; read by both `:121c` and the
  pick `tpov_00bb:10e6`), the pick, the invisibility removed, the spell kept with bit 7 (`tpov_00ec:186d`), DS:A7D5,
  the spell's routine (5, 0x0B, 0x4D: `tpov_00bb:1e55`, the plain resolution), `tpov_00ec:1bef`. The mode-0 question
  ("lose it") is answered No (read, not open): the three detect spells all have mode 1, so the loot menu never reaches it.
- Exit with treasure left: DS:2525 and DS:254E, then the yes / no `tpov_0108:2254`(DS:278C, DS:5363): the step is left
  when the answer is DS:5363 (No: the question asks whether to go back and claim it). Before s183 the host left on Yes.
- The program's texts (`PodHostScreens.AfterCombatTextsOf`, read when `AttachItems` sees the program): the loot words
  DS:311B, the take prompt and words CS:0F5F / CS:0F66, the list heading DS:2AC0 (its word DS:30C9 unused on the host),
  the defeat lines CS:140E (`047f:0498`(1, 0, 10, 0x16, 0x25, 5, 2)) and CS:1445 (`047f:0b2e`(0, 13)); without the
  program the module's keys stand in. Compared with the oracle's fixture (`pod_after_combat_oracle.py` writes them under
  `texts`; `PodAfterCombatHostTests`).
- Headless (no Client chooser, `PodHostScreens.ShowLoot` unset) the loot menu answers Escape and the step leaves the
  treasure: a player that answers every menu with its first entry would pick View for ever. Tests that script the menu
  set `ShowLoot`.
- COMBAT after TREASURE (no fight, DS:C58A = 0, neither vault nor temple) runs this step whole too
  (`tpov_0040:11fd`'s else branch; the host's treasure hook is `AfterCombat(g, null)` since s184): Sasha's three scrolls
  give the summary (found treasure, 200 experience each), the loot menu View / Take / Pool / Exit and the award
  (Binky +100 equals DOSBox-X's slot B save; `PodAfterCombatHostTests.Sasha_treasure_runs_the_step_after_combat`).
- DS:AAE5 (the lit entry): the loop's cursor goes to the Client's key menu and comes back
  (`IPodPlayer.SetMenuLit` / `LastMenuLit`), and the take list `:0e4b` starts on 1 (Select), as DOSBox-X shows.
- The party list's mark `tpov_00ec:0987` and the redraws `tpov_00ec:2ed1` / `:07c0` are the Client's own drawing.
