# Pool of Radiance → Curse of the Azure Bonds: the program's import (DOS v1.3)

Status: **read from the program and matched byte for byte in DOSBox-X** (s74, 2026-11-29). Six PoR characters
(roster `.CHA` files and save-game `CHRDATxn.SAV` members; single class, multiclass, 18/90 strength, a thief, effects
kept and dropped) were imported by CotAB v1.3 and saved; `gbchar_cotab.py convert-por` reproduces every saved byte
except the stale far pointers, and every effect record (`verify-import`, fixtures in
`tests/fixtures-private/cotab/`). Record layouts: `cotab-character-format.md` (CotAB), `character-format.md` (PoR).
Addresses: `tpov_NNNN:off` overlay unit (GAME.OVR offset via `~/snap/ghidra/common/cotab13/bin/cotabaddr`),
`root:off` START, `DS:off` data segment (paragraph 0x0ABE). Prior art read only: talonius
`curse-of-the-azure-bonds` (`saveload.pas` `LoadChar`/`ConvertPoolRecord`, `chargen.pas` `AddCharacterMenu`,
`classcal.pas`), whose build equals our v1.3 files; every rule below was checked in the program.

## Where it is offered

Party menu (the start-up menu and the party menu after a game is loaded) → the **add-a-character** entry
(`tpov_00a7:3648`) → a one-line question offering the three source games (this game, PoR, Hillsfar) and an exit. PoR sets the import mode byte
DS:759E = 1 (Curse 0, Hillsfar 2). The list is built by the save-folder scan (`tpov_00a1:0465` → `:008b`):

- `*.cha` files of exactly **285** bytes, then `*.sav` files of exactly 285 bytes, in the **save folder** (third line
  of `CURSE.CFG`). So both a PoR roster character (`NAME.CHA`) and a member of a PoR save game (`CHRDATxn.SAV`) can be
  imported, once copied into CotAB's save folder. CotAB's own 422-byte `.SAV` files are not listed.
- Left out: a file whose byte 0x84 (PoR NPC byte) is above 0x7F (DOSBox-X: an NPC-flagged `.CHA` was not listed), and
  a file whose name equals a party member's name.
- A `.sav` entry with an 8-character stem shows a saved-game note and the stem's 7th character (the slot letter) after the name.

Picking an entry loads it (LoadChar `tpov_00a1:22a0` in Pool mode) and marks it with `* `. It joins the party unless
(checked in `tpov_00a7:3648`, constants 0x10C paladin level, 0x10D ranger level, 6 PCs, 3 rangers): it has the same
name **and** random byte 0x126 as a member; the party already has 6 PCs (8 creatures for an NPC); it is a paladin and
an evil character is in the party; it is a ranger and 3 rangers are in the party; it is evil (alignment 2, 5, 8) and
a paladin is in the party. The first character into an empty party joins unchecked. A rejected pick is unmarked and
freed, with a message for the three alignment/ranger cases. The join (`AddCharToParty`) gives the icon order byte
0x143 = the first free slot 0..7.

## The conversion (`tpov_00a1:14b3`, nested in LoadChar)

LoadChar first **zero-fills all 422 bytes**, reads the 285-byte PoR record into a buffer and converts. Every byte the
conversion does not write stays 0. Rules, in program order:

| Field | Rule |
|---|---|
| race 0x74, gender 0x119 | copied (PoR 0x2E, 0x9E) |
| name 0x00 | copied (string, max 15) |
| abilities | for each of STR, INT, WIS, DEX, CON, CHA: PoR value clamped to CotAB's race limits (DS:3F88 + race·16: Str min[gender] +0, Str max[gender] +2, Int min/max +6/+7, Wis +8/+9, Dex +10/+11, Con +12/+13, Cha +14/+15), written as both permanent (0x10+2i) and current (0x11+2i) |
| exceptional Str | PoR 0x16 → current 0x1C and permanent 0x1D, **not clamped** |
| **Str quirk** | after the loop, if the permanent Str (0x10) is below the race's **exceptional-Str limit** (DS:3F88 + race·16 + 4 + gender) it is set to that limit. The current Str (0x11) is unchanged. DOSBox-X: half-elf male 18/90 → permanent 90, dwarf male 17 → 99, human male 16 → 100, human female 12 → 50; halflings (limit 0) unchanged. Original bug (see below) |
| THAC0 base, class, age, max HP | copied (0x2D→0x73, 0x2F→0x75, 0x30→0x76, 0x32→0x78), then THAC0 base rebuilt |
| known spells | PoR's 56 bytes (ids 1..56) copied to 0x79; **id 36 cleared** (0x9C := 0). Ids are the same spells (name tables equal id for id); in CotAB's table id 36 is on the special list at level 7 |
| memorised spells | **not copied** (all slots empty; rest code 0) |
| sweep level, size, saves, movement | copied (0x6B→0xDD, 0x6C→0xDE, 0x6D→0xDF ×5, 0x72→0xE4); sweep level and saves rebuilt |
| highest level | 0x73 → 0xE5, and also → level-at-change 0xE6 |
| drain, undead row, thief skills | copied (0x74, 0x75 → 0xE7, 0xE8; 0x76 → 0xE9; 0x77 ×8 → 0xEA; thief skills rebuilt for thieves) |
| 0x83..0x87 | copied to 0xF6..0xFA (NPC byte, share, unused) |
| **money** | **all coins, gems and jewelry dropped; platinum (0x103) := 300** |
| levels | 8 bytes copied (0x96 → 0x109). **No level or XP cap**; old-class levels 0x111 stay 0 |
| creature type, alignment, natural attacks, AC base, Str flag, random byte, XP, usability, rolled HP | copied (0x9F, 0xA0, 0xA1..0xA8, 0xA9, 0xAA, 0xAB, 0xAC, 0xB0, 0xB1) |
| spell slots | PoR cleric 1-3 → 0x12D..0x12F, magic-user 1-3 → 0x137..0x139; then rebuilt |
| monster XP, portrait, icon parts, icon size, colours | copied (0xB8, 0xBA, 0xBB..0xBE, 0xC0, 0xC1 ×6) |
| icon order | not copied (PoR 0xBF); set by the join |
| item count, readied pointers, hands, save bonus, weight | copied, then rebuilt (no items: 0, nil, 0, 0, 300) |
| status, in play, hostile | copied (0x10C..0x10E → 0x195..0x197) |
| autocombat | not copied (0x198 = 0) |
| current THAC0/AC/attacks/dice/bonus, HP, movement | copied (0x110..0x11C → 0x199..0x1A5); all but HP and attacks-left rebuilt |

### Items and effects

After the conversion LoadChar looks for side files in the save folder named after the **converted character's
cleaned name** (`root:61ea`: drop space and `. * , ? / \ : ; |`, first 8 characters, upper case), not after the file
picked. The extensions are CotAB's own (literals at `tpov_00a1:226B..0x227F`):

1. `NAME.swg` (CotAB items): read if present. PoR's `NAME.ITM` / `CHRDATxn.ITM` is **never opened**: PoR items are
   not imported. (A CotAB roster `.swg` of the same name would be taken.)
2. `NAME.fx` (CotAB effects): read if present, all records.
3. `NAME.spc` (PoR effects), Pool mode only: each record kept only if its id is in the set constant at
   `tpov_00a1:2280` = **{18, 26, 47, 48, 97, 107, 124}** (the racial abilities: gnome and dwarf attack bonuses, the
   defences against giants and bugbears, the Constitution save bonus, elf and half-elf resistance; names from
   talonius `C_Effect`). Everything else (spells in force, PoR's other racial id 90, …) is dropped. Records are kept
   as they are (minutes, param).

Consequence (DOSBox-X): a save-game member `CHRDATB4.SAV` with a `CHRDATB4.SPC` gets **no** effects (the character
manager fixes this: it takes the racial effects from the character itself, `original-bugs.md`); `CHRDATB5.SAV`
(name DARKSTAR) took its effects from `DARKSTAR.SPC`. A PoR roster `.CHA` keeps its racial effects because PoR's
roster file name is the character's name.

### Recalculation after the load

LoadChar ends with the item recalculation `tpov_00ed:0c20` and the class recalculation `tpov_00fe:03c6`, which rebuild
the derived bytes (with no items):

- **Item/stat** (`tpov_00ed:0c20`, same rules as PoR's START 0x1758, `character-format.md` "Stat recalculation", but
  on the **current** ability bytes): readied pointers cleared, item count 0, hands 0, weight = the 7 money words
  (300); dice/sides/bonus := natural; save bonus 0; THAC0 := THAC0 base (still PoR's at this point) + Str to-hit,
  damage bonus + Str damage when byte 0x125 ≠ 0 (Strength code `4cb5:127f` from current Str 0x11 and current
  exceptional Str 0x1C; to-hit `4cb5:1317`, damage `tpov_00ed:13ba`); AC := AC base + Dex adjustment (`4cb5:117b`,
  current Dex 0x17); rear AC := AC base − 2; movement := base, capped by the carrying excess (`4cb5:03c4`, allowance
  `tpov_00ed:1440`, PoR's numbers); sweep level := fighter level, or 1.
- **Class** (`tpov_00fe:03c6`): THAC0 base := best of DS:3E3A[class·13 + level]; highest level raised to the highest
  class level; base attacks := 3 (×2 = 1½) for fighter or paladin above 6, ranger above 7; spell slots rebuilt
  (`:000f`: cleric 1 + the progression DS:42BC[level·5 + spell level] + the Wisdom bonus `:0686`, **and every cleric
  spell of a spell level the character has slots for becomes known, except id 36**; paladin above 8, ranger above 7
  (druid spells all known), magic-user 1 + progression); saves rebuilt (`:07fb`: best of DS:45BE[class·60 + level·5 +
  save]; dwarf/halfling Con bonus on save 0, Con 19+ bonus); thief skills rebuilt for thieves (`:0aea`: DS:3EC0
  base[level·8 + skill] + race DS:3F20[race·8 + skill] + Dex DS:3F33[dex·5 + skill] for skills 1-5); usability mask
  := Σ DS:3EA2[class].
- **Thief residue**: the thief-skill routine adds a local it never sets (talonius notes it); its stack slot is the
  saving-throw routine's loop counter, which `:03c6` calls just before, left at **7**. DOSBox-X: the imported halfling
  thief got 52 52 37 42 42 22 77 0 (PoR 45 45 30 35 35 15 70 0): +7 on every skill not floored to 0. The same holds
  on a Curse-mode **load** (DOSBox-X: the shipped dwarf fighter/thief 4/5 reloaded and saved, recomputed with 7:
  equal); level changes not read. So the thief skills in every program-written CotAB file carry +7. It is a stale
  value, so by the s65 rule it is **fixed (0) when CotAB's rules are built**; `convert-por` stays faithful (7) for byte
  comparison, and a "legal under CotAB" check must accept the +7 values real files carry.

### Not changed by the import

XP and levels (no clamp to CotAB's maxima, no XP reset), age, HP (current and max), alignment, status (a dead PoR
character comes in dead), portrait and icon, the natural attacks, drained levels.

## Original bug: the Strength quirk

The comparison at `tpov_00a1:193D` (`mov al,[di+3F8C]`, then `cmp al,es:[di+10h]`, `jbe`) compares the permanent Strength with the
race's exceptional-Strength **percentage** limit and stores the limit as the Strength. Effect: the permanent Str of
every imported non-halfling character becomes 50..100; the screens show the current Str (unchanged), so it is latent
until something copies the permanent score back to the current one `[?]` (which CotAB routines do: not read).
**Character manager: fixed** by skipping that store: the permanent Str stays at its race-clamped value and the
exceptional percentage is copied as the program copies it (no new rule). Listed in `original-bugs.md`.
`convert-por --fix-strength` applies the fix; without it the tool is faithful. (`[?]` the intent may have been to clamp
the percentage to that limit; not followed, as it would be a rule the program never had.)

## CotAB legality (what the manager checks for "legal under CotAB")

All read from the player's program (DS = CotAB data segment); found by their code references, values not copied here.

| Rule | Where | Notes |
|---|---|---|
| Ability ranges by race (and Str by gender), exceptional Str limit | DS:3F88 + race·16 (races 1..7) | used by creation (`tpov_00a7:17cf`…), the import |
| Classes each race may take | DS:3FFA + race·14: count, 13 class values | creation `tpov_00a7:0c2b`; class change `tpov_00fe:0d72` |
| Class ability minimums | DS:4174 + class·6 | creation |
| Alignments by class | DS:41DA + class·10: count, 9 values | creation `tpov_00a7:10bf`; class change `tpov_00fe:0e49` |
| XP for levels 2..12, slots gained | DS:4293 + class·99 + level·4 (s32; −1 = cannot reach); slots DS:42BC + class·99 + level·5 + k | training `tpov_00a7:4f98`. Maxima: cleric 10, fighter 12, paladin 11, ranger 11, magic-user 11, thief 12; druid and monk none |
| Demi-human level limits | code, training routine `tpov_00a7:4d07` (checks from 0x4DF9) | dwarf fighter 9 (8 with current Str 17, 7 below 17); elf fighter 7/6/5 (Str 18+/17/<17), elf magic-user 11/10/9 (Int 18+/17/<17); gnome fighter 6 (5 below Str 18); half-elf cleric 5, fighter and ranger 8/7/6, magic-user 8/7/6 (Int); halfling fighter 6/5/4. Tests are **equalities**: a character already above its limit (e.g. an import) is not stopped |
| Class bits for training halls | DS:3EAA + class | training |
| Constitution HP bonus | DS:4281 + Con (Con 3..25), levels it applies to DS:3EBB + class | training, creation |
| Starting age, age categories | DS:4062 + … (rolls), DS:4124 + race·10 (thresholds) `[?]` exact index | creation |
| THAC0, saves, thief skills, spell table | DS:3E3A, DS:45BE, DS:3EC0/3F20/3F33, DS:37DC | recalculations above |
| Party rules on Add | `tpov_00a7:3648` | 6 PCs / 8 creatures, ≤ 3 rangers, paladin vs evil both ways, duplicate name + random byte |
| Training cost and status | `tpov_00a7:4d07` | 1000 gp in coin value, status okay |

## Proposed data shape (`transfer.json`)

The rules as data, for `GoldBox.Characters`; the engine fills table values from the player's CotAB program at import
(no game data in the file). One object per (source, target) pair:

```json
{
  "format": "goldbox-transfer/1",
  "source": {"game": "por", "record": "por-285"},
  "target": {"game": "cotab", "record": "cotab-422"},
  "offered_from": ["roster", "save-member"],
  "list_filter": {"file_size": 285, "skip_if": [{"field": "npc", "gt": 127}, {"same_name_in_party": true}]},
  "fields": {
    "copy": ["name", "race", "gender", "class", "age", "hp.max", "hp.current", "hp.rolled", "levels", "xp",
             "alignment", "thac0_base", "saves", "movement_base", "level_highest", "drain", "undead_turn_index",
             "thief_skills", "npc", "treasure_share", "creature_type", "attacks.natural", "ac_base",
             "str_bonus_allowed", "random_id", "item_usability_mask", "portrait", "icon.parts", "icon.size",
             "icon.colors", "status", "in_play", "hostile", "monster.xp"],
    "derive": {"level_at_change": "level_highest", "str_exc.current": "str_exc", "str_exc.base": "str_exc"},
    "clear": ["spells.memorized", "spells.prep_hours", "levels_old", "icon.order", "autocombat",
              "creature_type_flags", "cure_disease_uses", "script_flags"]
  },
  "abilities": {"clamp": "target.race_limits", "permanent_and_current": true,
                "quirks": [{"id": "cotab-import-str-to-exc-limit", "fix": "skip-store", "fixed_by_default": true}]},
  "spells": {"known": {"map": "identity", "ids": [1, 56], "drop": [36]}},
  "money": {"set": {"platinum": 300}, "drop_rest": true},
  "items": {"keep": false},
  "effects": {"source_file": "by-cleaned-name", "keep_ids": [18, 26, 47, 48, 97, 107, 124]},
  "caps": {"level": null, "xp": null},
  "recalculate": ["target.stats", "target.class_stats"],
  "join_checks": ["party_size", "rangers_max_3", "paladin_vs_evil", "duplicate_name_and_random_id"]
}
```

`recalculate` names the target game's own recalculation (CotAB: `tpov_00ed:0c20` then `tpov_00fe:03c6`, as
`gbchar_cotab.py` implements them, with the thief residue of 7 as the program; 0 once CotAB's rules are built). `quirks` lets the manager show
the faithful result and apply the fix by default.

## Not covered

The Hillsfar import (mode 2: merges a `.hil` file into a CotAB roster or PoR character of the same name and trains it,
`tpov_00a1:1f35`), the dual-class (earlier class active) recalculation paths, and the item recalculation with items
(not needed by the import, which carries none) are not modelled in the tool.

## Open

- `[?]` which CotAB routines copy permanent abilities back to current (when the Str quirk becomes visible in play).
- `[?]` what the Str comparison was meant to do (the fix only skips the store).
- `[?]` the exact index base of the starting-age table.
