# Gateway to the Savage Frontier v1.2: fight, effects, spells, after the fight

Read in s244 (step 7 lanes F and G) by comparing every routine of units `tpov_0061`, `0064`, `0097`, `005e`, `006a`, `00d3`, `00f4` and
`004d` with its Curse v1.3 partner. What is not named here is Curse's (`cotab-fight.md`, `cotab-spells.md`, `cotab-after-combat.md`). Code:
the `X.Gtsf.cs` partials of `Fight`, `MonsterAi`, `EffectHandlers`, `FightSpells`, `AfterCombat`. Tests: `GtsfFightTests`, `GtsfSpellTests`.
Everything below was read, not run under emulation. Tools (outside the repo, `~/snap/ghidra/common/gtsf12/tools/`): `cdiff.py UNIT:OFF`
(the two decompilations side by side), `cdiff.py map DS` (a Curse data address in Gateway), `da.py` (disassembly), `strs.py` (a unit's strings).

## 1. Cells

| Cell | Meaning |
|---|---|
| $4CF4 | difficulty 0 to 4 (`gtsf-scripts.md` section 2) |
| $4CF7 | the fight is under water: no missile flies, no fireball, the arena has no water squares; cleared at its end |
| $4CF9 | the side a party member left by |
| $4CFA | 1: no share, summary or loot after the fight |
| $4CFE, $4D00 | the arena's centre when $4D01 = 1 |
| $4D01 | a special fight: goes on with no enemy left, ends when anybody gets away, asks nothing before a flight |
| $4D03 | how many enemies got away |

DS:5D8A holds the mode (fight 4), DS:77C0 the current member, DS:825C the lock, DS:540B = 1 while FIX rests.

## 2. The round

- `tpov_0097:0000`: who stands in a stinking cloud or cloudkill can neither cast nor use an item that round.
- The fight ends when no character of the player's own stands (`tpov_012f:0000`, NPCs do not count), or no enemy does (not in a special fight).
- A cast spell stays in the memorised list with its high bit set (`tpov_00fe:19d3`): the next rest brings it back without choosing again.
- Turning undead: a paladin above level 2 turns as a cleric two levels lower (`tpov_0097:145f`). The turned are gone.
- Mage's arrow, bow and thrown weapons, sweeps, backstabs, distances and the share of experience are Curse's.

### The computer's turn

`tpov_0061:000f`. Order: a spell begun, an item, turning, then the weapon is readied; before every step and attack it tries a spell again
(not in a cloud). All 81 spell slots count (Curse 84). A spell with no target of its own is always fit; a healing one only with somebody hurt next
to the caster. A mage without armour backs away from an enemy two or three squares off. A weapon that shoots counts only with something to
shoot. At the end the creature turns to its target.

### Casting

The computer aims first (`tpov_0097:2a54`); with nobody to aim at, nothing is cast and the spell is kept. A spell without delay ends the turn but not
the creature's initiative, so it is picked again and may cast several times in a round.

## 3. Effect handlers

Table DS:826A. 124 ids run Curse's routine. Trigger lists: `EffectHandlers.GtsfClasses` (`tpov_00f4:05ef`).

| Id | Gateway |
|---|---|
| 0x0B | charm: only a creature now on the enemy's side is run by the computer |
| 0x1C | mirror image: weapons too; a spell only with one target and a saving throw |
| 0x25 | blink: in a fight only |
| 0x39, 0x60, 0x95, 0x9B | the four grabs: engulf, hug, drink blood, constrict (`tpov_0097:4485`, `4f40`, `4e23`, `45e2`) |
| 0x8B, 0x90, 0x96, 0x9C | their holds, one routine `tpov_0097:4bae`: two attacks a turn on the one held |
| 0x3A | held: no movement, no casting |
| 0x53 | the stoning gaze goes at the creature faced, within 20 squares of clear line |
| 0x8E | leaving, frees whom it holds |
| 0x94 | fire hurts it 1d6 more |
| 0x97, 0x99 | a weapon named with word 0x90 or 0xFA hurts it twice |
| 0x98 | its hit is halved by armour with name word 0x89 |
| 0x9A | its hit charms (saving throw against spells) |
| 0x9D | +2 to hit and damage against creature type 3 |
| 0x9E | the last of its side gives up below 20 hit points |
| 0x9F | its hit brings disease (saving throw against poison) |
| 0xA0 | leaving, takes the magic hammer along |
| 0xA1 | wins back a hit point each round |

A creature that runs loses `0D 3A 8B 90 96` (DS:12A0). With the lock set, taking off an effect takes off every record of it (`tpov_00f4:0176`).

## 4. Spells

All 100 ids map to Curse's routines. Differences:

- **Who may cast** (`tpov_00d3:0000`): a mage's spell needs Intelligence above 8 and a mage's level, or a ranger above level 8. A human in body armour
  casts none in a fight; the high ranger does.
- **Scrolls** (`:08b2`): a cleric's scroll is read by whoever has a cleric's level that counts now. `:6792`: a scroll's power byte is no effect.
- Fireball under water: a line, no spell. Clouds clear under water with their own line.
- Strength: one roll, 1d8 for a fighter, paladin or ranger, 1d6 for a cleric or thief, else 1d4.
- Charm Person takes off an older charm; Slow Poison first takes off 0x0F and 0x16; Reduce and Raise Dead work under the lock.
- Raise Dead also ends poison; who died of it keeps the point of Constitution.
- Dimension Door frees from 0x96 too. Fear does nothing to a creature with effect 0x85 and frees whom the frightened held.
- Table bytes that differ: spell 35 byte 11; 42 byte 6; 45 bytes 7 and 11; 50 bytes 2 and 6. They come from the game's own table.

## 5. After the fight

`tpov_004d:1969`, results `:0566`, share `:0020`, clean-up `:15a1`. Members lose twenty effects, every record of each. Item types 0x57, 0x58, 0x59 and 0x62 never
reach the treasure; the magic hammer (type 0x14, words 0x14 and 0xF3) goes from the treasure and every pack. After a special fight the party faces the
side its first member left by. No overland picture is loaded again there: the overland is drawn from tiles.
Nothing of all this comes with $4CFA = 1; the loot menu (`:122b`) only when there are coins or items (`:0a97`).

## 6. Open

- `[?]` DS:A1CE ≠ 0 (a word in the main menu); DS:A1D0 (the test menu's switch that skips fights) is not carried over.
- The random items of TREASURE are Curse's (`gtsf-town.md` section 6).
- Effect 0x73 halves a weapon whose type byte 7 is 0 or 1; Curse tests bit 0. The game's types have only 0, 1 and 128 there: no difference.
- GSF-B5 (invisible members are still attacked): the target search is Curse's, with its test of who can be seen; nothing here explains the report.
- GSF-B6 (an empty turn for one attack every two rounds): the shell does not wait on a turn without a move or a line.
