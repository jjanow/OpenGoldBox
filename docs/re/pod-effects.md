# Pools of Darkness (DOS v1.10): the effect handlers (unit tpov_007c)

The effect-handler unit `tpov_007c` of GAME.OVR (segment 3742, OVR 0x1AA42–0x1E359; SotSB's tpov_00a4, Curse's
tpov_0064). Port: `src/GoldBox.Core/Game/PodEffects*.cs`. Oracle: `tools/scripts/pod_handler_oracle.py` (private
fixture `tests/fixtures-private/pod/program-v1.10/handlers.json`), tests `PodEffectHandlerTests`. The class dispatch
that calls these handlers (`tpov_00e2:04dd`, the per-id trigger `:026d`, magic resistance `:0406` / `:0487`) is
the tpov_00e2 port (lane E, s176); the oracle still records its class lists and aura set.

## 1. The table

`tpov_007c:32f6` builds DS:A7E6 + 4·id (far pointers to overlay stub entries). Ids 1..0x7F are set except 0x53, 0x54,
0x55, 0x5A, 0x5B, 0x60 and 0x7C, which the spell unit's builder `tpov_00bb:6dfb` fills after it (run under emulation,
s176): 0x53, 0x54, 0x55, 0x60 → `tpov_00bb:6874` (the cone breath), 0x5A → `tpov_00bb:652d`, 0x5B → `tpov_00bb:6728`
(the thrown lightning), 0x7C → `tpov_00bb:6b64`. Those bodies are the spell unit's port, not this file's. Id 0x75 points outside the unit, at `tpov_00a1:4c33` (the combat unit; not ported here).
Ids keep SotSB's numbering (PoD id N's routine is the partner of SotSB id N's). Empty routines (`push bp / mov bp,sp /
pop bp / retf 0Ah`): `:328d` (ids 5, 0x13, 0x18, 0x57, 0x6D), `:03ff` (0x0C, 0x26), `:0424`, `:04b3`, `:12a5`,
`:152f`, `:1b7a`; `:1ba0` (0x4A) only doubles a local.

Trigger classes recorded by the oracle (tpov_00e2:04dd; -1 = the magic-resistance test first): 1 [0x19, 0x45, 0x25];
2 [0x56, 0x65, 0x66, 0x79, 0x41, 0x73, 0x20, 0x58]; 3 [0x40, 0x65, 0x66, 0x79, 0x41, 0x20, 0x68, 0x6C]; 4 [0x1D, 0x69,
0x78, 0x4B, 0x74]; 5 [0x1C, 0x29, 0x3C, 0x42, 0x43, 0x50, 0x51, 0x70, 0x52, 0x67, 0x7D]; 6 [-1, 0x0A, 0x11, 0x14,
0x1C, 0x3F, 0x39, 0x06, 0x28, 0x32, 0x36, 0x3D, 0x49, 0x4F, 0x5D, 0x62, 0x77]; 7 [3, 0x1B, 0x1F, 0x34, 0x35, 0x6A,
0x33]; 8 [0x38, 0x59, 0x64]; 9 [-1, 0x12, 0x1C, 0x28, 0x39, 0x3F, 0x4C, 0x4F, 0x5C, 0x5F, 0x7B]; 10 [1, 2, 0x1A,
0x21, 0x24, 0x31, 0x78]; 11 [4, 8, 9, 0x0D, 0x11, 0x1E, 0x21, 0x2D, 0x2E, 0x76, 0x47, 0x7A]; 12 [8, 9, 0x0A, 0x0D,
0x11, 0x14, 0x21, 0x24, 0x2D, 0x2E, 0x31, 0x32, 0x36, 0x3D, 0x5E, 0x61, 0x7E]; 14 [0x46, 0x53, 0x54, 0x55, 0x5A,
0x5B, 0x60, 0x3A, 0x75]; 15 [0x0B, 0x15, 0x1E, 0x44, 0x52]; 16 [0x19, 0x45, 0x25, 0x2F, 0x30, 0x59]; 17 [1, 0x0B];
18 [0x4A, 0x27, 0x2A, 0x63]; 19 [0x0B, 0x17]; 20 [0x32, 0x36]; 21 [0x23]; 24 [0x64]. Aura set (tpov_00e2:024d):
0x15, 0x2D, 0x2E, 0x31 (SotSB's).

## 2. The handlers

Each is called (creature var, node, removed) and returns with `retf 0Ah`. The node is the 9-byte effect record (id,
duration, param +3, …); for id 0x7F (`:3294`, the item-effect routine) it is an item (its effect id at +0x3D).

**Cells** DS:A7D0..A7E9 (SotSB's DS:87D2.. in PoD's order): A7D0 save roll, A7D1 pending effect, A7D2 element mask,
A7D3 / A7D4 (unnamed; doubled by 0x27, halved by 0x2A), A7D5 spell, A7D6 a floor for 0x3D's damage loop (name only), A7D8 damage
(word), A7DA target blocked, A7DB effect lock, A7DC several targets, A7DE attack roll (A7DF the byte above it: 0x29's
dodge decrements it), A7E1 morale, A7E2 the other creature (far pointer), A7E6 save type, A7E7 / A7E9 (unnamed; the handlers move them as read).
Other program bytes: DS:880C mode (5 a fight), DS:9CEE the current character, DS:9CF2 the party list, DS:9CFE
(0x27 sets it), DS:94D5 (0x36), DS:AE8D (0x59), DS:A6E8 + the combatant list DS:A583 + 4·i (0x4D, 0x6B), DS:AE80
(0x7F clears it), DS:AED7 (0x74's damage kind), DS:B16C / DS:AD3B with the routine pointer DS:AB3E (the gazes),
the spell table DS:6518.. (DS:6528 + 16·spell read by 0x1C, DS:651B + 16·spell by 0x28, 0x39, 0x3F), the item-type
table DS:94DD + 16·type (0x42, 0x43).

**Record** (PoD's 510 bytes, `pod-records.md`): 0x11 a charge count (0x2B), 0x13 / 0x15 Intelligence and Wisdom,
0x19 Constitution, 0x1F..0xAA the known spells (0x44 clears bytes above 0x7F), 0xAD a class byte (6: the unarmed
hit test of `:1536`), 0xAF (0x6E), 0xB0 a word (0x27), 0xB2 the HP maximum, 0x138 a level, 0x147 the NPC / control
byte (0xB3 charmed or turned, 0xB2), 0x167 alignment, 0x1A4 / 0x1A5 the creature-type flags, 0x1A6 the item count,
0x1A7 the item list, 0x1AB the readied weapon, 0x1E3 next, 0x1E7 the combat record (+0 the spell being cast, +1, +2
casting, +3 initiative, +9 the other creature, +0x0F), 0x1ED status, 0x1EF side, 0x1F0 autocombat, 0x1F2 / 0x1F3 AC
and rear AC, 0x1F4 / 0x1F5 (0x03, 0x63), 0x1FC HP. Items: +0x2A next, +0x2E type, +0x31, +0x32 bonus, +0x34 readied,
+0x3D effect.

**Unit helpers**: `:0081(id)` nullify the pending effect (id 0 any: damage and A7D1 := 0); `:00dd(mask)` element test
then `:0081(0)`; `:00a0(duration, param, id, creature)` adds the effect when the lock is off; `:0113` save + 1,
attack + 1; `:0014` the other creature saves (type 0) and gets 0x34 for 10; `:0f85` the current character's missile
(readied weapon, or its ranged ammunition `tpov_00ec:330e`); `:0f0c(creature, chance)` the missile dodge; `:1536(level)`
the magic-weapon test; `:16ab(creature, modifier)` the poison (0x37) on the other creature; `:24f9(creature, count)`
the level drain of 0x65 / 0x66 (1 or 2 levels) with the nested spell trim `:22cd` (PodEffects.Drain.cs; tables
DS:71AE XP and DS:6DB9).

The handler bodies are in the C# with each routine's address on its case line (`PoD tpov_007c:XXXX`); the comments
there are the spec of each. Points worth knowing:

- Many handlers test "removed" first and do nothing when the effect leaves; these do not: `:00f5`, `:017a`, `:0a11`
  (fight only), `:15aa`, `:17f2`, `:1841`, `:1db6`, `:1ec3`, `:1f06`, `:1f52`, `:206a`, `:21cc`, `:2209`, `:2877`,
  `:295c`, `:2ee2`, `:30df`..`:3278`; `:2af7` and `:2b2a` run only when removed.
- `:0c4a` (Confusion): 1d100 bands 1..10, 11..60, 61..80, 81..100, then a save (type 4, −2) ends it.
- `:0903` (Mirror Image): the image count is the param's bits 5..7.
- `:30fe` (0x77): a ward of param·12 points against element-0 damage.
- `:2b79` (Fire Shield): the attacker within 1 takes the doubled damage (element 8) and the cells are put back;
  a doubled damage of 0 or less is left doubled (as the program).
- `:068b` (0x17, the hammer): see original-bugs.md (the readying fixed, as SotSB's identical bug). The oracle traps
  the item add, so neither the program's readying walk past the hammer nor the port's fix is reached by a case; read
  from the code.
- `:2078` / `:212c`: Constitution bands 4..6 → 1, 7..10 → 2, 11..13 → 3, 14..17 → 4, 18..20 → 5; outside them the
  program adds stack residue (rule (b): 0).

## 3. The calls out of the unit

`IPodEffectCalls` (PodEffects.cs) lists each with its PoD address, in the program's push order. Strings the handlers
build are passed as `PodText` keys: the source addresses in order (`tpov_007c:0162`, `ds:4025+ds:437f`), as the
program's StrLoad / StrConcat / StrStore (root 0825:0a6f / :0afc / :0a89) assemble them; the host resolves them to
the player's program's text. Heap calls (the hammer's GetMem / FreeMem) are machine artifacts and not part of it.

The host (s187): each piece is a catalogue key `PodFx.<address>` (`PodTextCatalog`: the unit's code strings at GAME.OVR
0x1AA42 + the CS offset, the data-segment pieces at the image's DS + 0x9E70), read from the player's files at import;
the front end joins the pieces. The display calls, read from the program:
- `tpov_00ec:1b08`(creature, text, row, pause): colour 10; in a fight the window (0x17, row)–(0x26, 0x15) cleared,
  the name at (0x17, row), the text from row + 1; outside a fight rows 0x11 / 0x12 (DS:AE7D) at column 1; a pause
  flag holds (root 047f:0d1a), then clears (`:1bef`). The handlers pass row 10 or 12 (`Message(c, text, 10, 1)`).
- `tpov_00ec:2601`(creature, flag, text): in a fight the picture `:1e6d`(flag 1: 0x15, the effect's; 0: 0x17, the
  damage's), the line `:1b08`(text, 10, 0), then the picture's frames on the creature (DS:87F8 + 0x11 rounds for flag
  1, once for 0). The handler unit always passes 1. After the picture (`:2676`, read s215) `root:5a00` with DS:3DF6
  (effect 6) for flag ≠ 0, DS:3DFC (effect 9) for 0 (docs/re/sound.md section 11; PoD Amiga words 5 / 4, section 12).
- Out of a fight (read s188 from the bytes, `:1b76`–`:1be6`): `:1b08` takes R = 0x12 while resting (DS:AE7D ≠ 0), else
  0x11; root 4201:0217(1, R, 0x26, 0x16) clears, the name at (1, R + 1) (`:1c22`), the text by root 047f:0498 from
  (1, R + 2) to (0x26, 0x16) in colour 10; the pause flag runs root 047f:0d1a (global byte 0x11 × 100 ms) and `:1bef`,
  which outside a fight clears (1, 0x12)–(0x26, 0x16) (`:1c0c`; in a fight (0x17, 0x0A)–(0x26, 0x15)). `:2601` outside a
  fight is `:1b08`(text, 10, 1) alone (`:27a5`): no picture, no frames. Host: the game's own engine (`PodGame.Effects`,
  outside a fight) is heard by the Client's `PodOutsideEffects` (handler lines, the effect message, the healed line, the
  status line of `tpov_00e2:0000` without its pause). Read s189 from the bytes: `tpov_00e2:0000` after the status
  steps runs root 047f:0d1a (the delay) and `:1bef` (the clear) in and out of a fight, and outside a fight (DS:880C ≠ 5)
  then `tpov_00ec:07c0`(DS:9CEE), the party list (the Client draws it from the records); a creature already 6, 7 or 8
  returns at once (`:0043`, no delay, no clear). `tpov_00e2:1d19` (non-weapon damage): "takes n points of damage "
  (CS:1C66 + n + CS:1C6D; n = 1: CS:1C80; n is only DS:A7D8's low byte, `:1d99`: original-bugs.md) and the element by DS:A7D2 AND 0xF7 (1 "from Fire" CS:1C99, 2 Cold :1CA3,
  4 Electricity :1CAD, else "from Magic" :1CBE when A7D2 AND 8 = A7D2; no acid word), DS:AEEF = 1, the panel
  `tpov_00ec:0c95`, `:2601`(creature, 0, text) (outside a fight the line with the delay and the clear), the damage
  `:2851`; in a fight "lost a spell" (CS:1CC9, `:1b08`(12, 1)); still in play: `:1bef`; down: "Goes Down" (CS:1CD6),
  and unless 0x1A5 AND 8 (`:1f5d` skips both) + ", and is Dying" (:1CE0) for status 5, or "is killed" (:1D0F) instead
  for status 6–8 (the set CS:1CEF),
  `:1b08`(text, DS:9D93 + 1, 0); outside a fight the delay and `:1bef` (in a fight `:15a0`, class 0x0D, off the map
  first). The Client's `PodOutsideEffects` draws both (StatusDone / GoesDownDone: the delay and the clear). Clouds are
  the combat map's (the terrain check `tpov_00e2:0caf` reads the square under the creature through `tpov_0135:0d94`,
  called at the end of a round and on a fight's move), so none is raised outside a fight.
- `tpov_00ec:296e`(creature): HP 0x1FC = the maximum 0xB2 → the "fully" string CS:294A, else CS:295A; `:1b08`(10, 1).
- `tpov_00e2:0000`(creature, status, text): `:1b08`(text, 10, 0) before the status steps. Read whole s191 from the
  bytes (Ghidra stops at `:0019`): `:0014` copies the text (0x28), `:002a` `tpov_00ec:1b08`(creature, text, 10, 0);
  status 6 / 7 / 8 already: return; else +0x1ED := status, +0x1EE := 0, +0x1FC := 0, `:15a0` (the drop list),
  trigger 0x0D (`:04dd`), `tpov_?:0f14` (off the map) when +0x1EE = 0 and status ≠ 10, one delay `root:047f:0d1a`,
  the clear `tpov_00ec:1bef`, and with DS:0C88 ≠ 0 `tpov_00ec:07c0` on DS:9CEE. No CreatureDowned (PoR 0xED2E's
  picture and pause): the Client's `StatusDone` skips it for PoD (a death line up ~0.2 s, as DOSBox-X).
- `tpov_00e2:2039`: unaffected → CS:202B, `:1b08`(10, 1); else the add, then a non-empty text by `:2601`(1) and `:1bef`.

## 4. Open

- Id 0x75: `tpov_00a1:4c33` (the combat unit) is not part of this unit.
- `tpov_0102:1276(creature, n)` (0x69, 0x6E), `tpov_00aa:36ba` (the drain) and `tpov_0135:0cf2` are named by role
  at first; since ported: `PodRecalc.Level`, `PodTraining.HitPointsLower`, the slot's size byte (`EffectHandlers.Pod.cs` `MapIcon`).
- The level drain on a creature with no class level reads a residue class (original-bugs.md; the port drains nothing).
