# Curse of the Azure Bonds: port audit (s144)

Why this file exists: Curse's routine ledger (`cotab-routine-ledger.md`) grades each Curse routine against PoR's
(SAME / CHANGED / NEW) and says how big its port is, but, unlike PoR's ledger, it has **no column for whether the
Curse port is done**. The "PoR St" column is PoR's status, copied over. So nothing in the docs could show that Curse
was finished, and nothing did: G6 was never declared Playable.

## Method (s144, a first cut)

For the 556 routines whose port is Curse work (verdict *new port*, *variant* or *small variant*), the routine's
address was searched for in the C# under `src/` and in the Curse specs (every `docs/re/` file with "cotab" in its name)
and `docs/plan-done.md`.

| Verdict | Cited in code | Cited in specs only | Cited nowhere |
|---|---|---|---|
| new port (163) | 107 | 1 | 55 |
| variant (257) | 197 | 21 | 39 |
| small variant (136) | 69 | 17 | 50 |

"Cited nowhere" means **not checked**, not "not ported". Several of them are certainly ported under other names:
the ECL handlers run in the `ecl-cotab-1.3` VM (11 golden traces match), and the spell routines of ids 20, 36, 51,
58, 60 and 67 are ported in `cotab-spells.md`'s table, which cites them by DS:72BA index rather than by address.
The 210 *reuse* and 136 *reuse + Curse layout* rows were not searched: they run PoR's port, on Curse's offsets.

## Done s149

The ledger has its Curse status column (`cotab-routine-ledger.md` "Curse status", filled by
`tools/scripts/ledger/cotab_status.py`): every game row is W, P, U or N with its evidence. The 144 rows below, and
every other row the automatic pass left open, were checked by hand (`cotab_status_hand.py`); 11 game routines are
P, none U. The list below is kept as the s144 record.

## The 144 routines cited nowhere

| Routine | Verdict | Role (PoR ledger) |
|---|---|---|
| `root:1a20` | new port | (new: no PoR role) |
| `root:313b` | new port | (new: no PoR role) |
| `root:3e85` | variant | picture record allocation (record header) |
| `root:440e` | new port | (new: no PoR role) |
| `root:4495` | new port | (new: no PoR role) |
| `root:4529` | new port | (new: no PoR role) |
| `root:468e` | new port | (new: no PoR role) |
| `root:471d` | new port | (new: no PoR role) |
| `root:4935` | new port | (new: no PoR role) |
| `root:49ca` | new port | (new: no PoR role) |
| `root:4a6c` | new port | (new: no PoR role) |
| `root:4be4` | new port | (new: no PoR role) |
| `root:5587` | small variant | number input (INPUTNUM) |
| `root:59c2` | new port | (new: no PoR role) |
| `root:5a61` | new port | (new: no PoR role) |
| `root:5ac1` | new port | (new: no PoR role) |
| `root:5d64` | new port | (new: no PoR role) |
| `root:6763` | new port | (new: no PoR role) |
| `root:6a64` | small variant | sound suspend / resume (timer uninstall and reinstall) |
| `root:6a8f` | variant | empty routine (unit init or empty handler) |
| `root:7c4f` | small variant | sound: timer install |
| `root:8081` | small variant | sound: Tandy tune programmer |
| `tpov_003c:0050` | variant | ECL EXIT handler |
| `tpov_003c:019a` | variant | ECL ADD/SUB/DIV/MUL handler |
| `tpov_003c:02e9` | small variant | ECL LOADCHAR handler |
| `tpov_003c:095e` | small variant | ECL INPUTNUM handler |
| `tpov_003c:09a4` | small variant | ECL INPUTSTR handler |
| `tpov_003c:0a1c` | small variant | ECL PRINT/PRINTCLR handler |
| `tpov_003c:0ab8` | small variant | ECL RETURN handler |
| `tpov_003c:0be7` | variant | ECL NEWECL handler |
| `tpov_003c:0ee9` | small variant | ECL VMENU handler |
| `tpov_003c:171e` | small variant | ECL SURPRISE handler |
| `tpov_003c:2cb6` | small variant | ECL SPRITEOFF handler |
| `tpov_003c:2cda` | variant | ECL CLOCK handler |
| `tpov_003c:323f` | variant | ECL PROTECT handler |
| `tpov_003c:3271` | new port | (new: no PoR role) |
| `tpov_003c:32a5` | new port | (new: no PoR role) |
| `tpov_003c:32f9` | new port | (new: no PoR role) |
| `tpov_003f:0443` | new port | (new: no PoR role) |
| `tpov_0042:0322` | small variant | temple cure 1: six effects (DS:0114) removed through 0x2AF10 under the lock DS:681F |
| `tpov_0042:043b` | variant | temple cures 2–4: heal 1d8 / 2d8+1 / 3d8+3 through 0x2C647 (flag 0; handler 0x4E revives) |
| `tpov_0042:0636` | variant | temple raise dead: 32 and 55 removed through 0x2AF10 under DS:681F, HP / Con / max-HP rule (max HP fixed s61: the hall's Con bonus difference per level) |
| `tpov_0057:1003` | small variant | see `combat-format.md` Program units of the fight |
| `tpov_005a:03b1` | small variant | see `combat-format.md` The fight |
| `tpov_005a:1535` | small variant | see `combat-format.md` The fight |
| `tpov_005d:0046` | variant | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) |
| `tpov_005d:0388` | small variant | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) |
| `tpov_005d:03fc` | variant | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) |
| `tpov_005d:04a1` | variant | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) |
| `tpov_005d:051e` | variant | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) |
| `tpov_005d:09ac` | variant | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) |
| `tpov_005d:0a00` | variant | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) |
| `tpov_005d:0b0b` | variant | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) |
| `tpov_005d:0ca2` | variant | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) |
| `tpov_005d:0e4a` | new port | (new: no PoR role) |
| `tpov_005d:1233` | variant | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) |
| `tpov_005d:17fe` | small variant | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) |
| `tpov_0064:1407` | small variant | see `spells-effects.md` Handlers 1–72 |
| `tpov_008d:1da7` | new port | (new: no PoR role) |
| `tpov_008d:1dfe` | small variant | see `combat-ai.md` Items, spells, turning |
| `tpov_008d:41c1` | new port | (new: no PoR role) |
| `tpov_0099:05b6` | small variant | door Pick |
| `tpov_0099:0683` | small variant | see `geo-format.md` Door menu |
| `tpov_009d:0353` | new port | (new: no PoR role) |
| `tpov_009d:07c2` | small variant | see `camp.md` Camp menu |
| `tpov_009d:09db` | variant | see `camp.md` Memorize |
| `tpov_009d:0b3e` | new port | (new: no PoR role) |
| `tpov_009d:0f7c` | new port | (new: no PoR role) |
| `tpov_009d:14d5` | small variant | see `camp.md` Camp menu |
| `tpov_009d:1864` | small variant | see `camp.md` Order |
| `tpov_00a1:001e` | new port | (new: no PoR role) |
| `tpov_00a1:0655` | new port | (new: no PoR role) |
| `tpov_00a1:09fd` | variant | icon picture build: head ORed into the body (EGA OR / AND) |
| `tpov_00a1:3dab` | new port | (new: no PoR role) |
| `tpov_00a7:26f2` | new port | (new: no PoR role) |
| `tpov_00a7:3c5b` | variant | icon recolour into slot 12 from the record |
| `tpov_00ac:0030` | new port | (new: no PoR role) |
| `tpov_00ac:0068` | new port | (new: no PoR role) |
| `tpov_00ac:00b8` | new port | (new: no PoR role) |
| `tpov_00ac:04f7` | new port | (new: no PoR role) |
| `tpov_00ac:079b` | new port | (new: no PoR role) |
| `tpov_00ac:085e` | new port | (new: no PoR role) |
| `tpov_00af:09ae` | variant | see `start-menu.md` Modify |
| `tpov_00af:0ec1` | small variant | see `camp.md` View from the camp, shop, temple and loot menu |
| `tpov_00af:10a6` | new port | (new: no PoR role) |
| `tpov_00af:27c2` | variant | see `camp.md` Sell and Id over the Items page |
| `tpov_00af:29fb` | new port | (new: no PoR role) |
| `tpov_00af:2a29` | variant | shop Id box |
| `tpov_00af:2c10` | new port | (new: no PoR role) |
| `tpov_00af:2c3e` | new port | (new: no PoR role) |
| `tpov_00af:2e44` | small variant | see `start-menu.md` 4. Add, Remove, Drop, View |
| `tpov_00af:2f97` | small variant | see `start-menu.md` 4. Add, Remove, Drop, View |
| `tpov_00b6:0615` | variant | see `camp.md` Rest → |
| `tpov_00ba:02ad` | small variant | see `camp.md` View from the camp, shop, temple and loot menu |
| `tpov_00ba:0d0a` | variant | see `combat-format.md` After combat |
| `tpov_00ba:0fcf` | small variant | see `item-format.md` Types 1–59, 73, 77, 93 |
| `tpov_00ba:1928` | variant | see `combat-format.md` Shop |
| `tpov_00c2:0211` | variant | see `combat-menu.md` The combat screen (Client) |
| `tpov_00c2:03ed` | small variant | see `combat-menu.md` The combat screen (Client) |
| `tpov_00c2:05b9` | new port | (new: no PoR role) |
| `tpov_00c2:0912` | variant | scroll spell list (readable items) |
| `tpov_00c2:0e92` | small variant | see `spells-effects.md` Duration |
| `tpov_00c2:1676` | new port | (new: no PoR role) |
| `tpov_00c2:16b7` | new port | (new: no PoR role) |
| `tpov_00c2:22b2` | variant | spell routine for spell 20 |
| `tpov_00c2:2306` | variant | not in the PoR ledger |
| `tpov_00c2:2e19` | small variant | spell routine for spell 36 |
| `tpov_00c2:3cd9` | small variant | spell routine for spell 51 |
| `tpov_00c2:3f6d` | variant | spell routine for spell 58 |
| `tpov_00c2:403c` | small variant | spell routine for spell 60 |
| `tpov_00c2:4185` | new port | (new: no PoR role) |
| `tpov_00c2:43f0` | variant | effect handler 50 |
| `tpov_00c2:4431` | variant | effect handler 69 |
| `tpov_00c2:44da` | variant | effect handler 77 |
| `tpov_00c2:4777` | new port | (new: no PoR role) |
| `tpov_00c2:47a4` | new port | (new: no PoR role) |
| `tpov_00c2:4f0b` | new port | (new: no PoR role) |
| `tpov_00c2:4f4e` | new port | (new: no PoR role) |
| `tpov_00c2:569e` | small variant | spell routine for spell 67 |
| `tpov_00c2:56cc` | variant | not in the PoR ledger |
| `tpov_00c2:56fa` | new port | (new: no PoR role) |
| `tpov_00c2:57f1` | new port | (new: no PoR role) |
| `tpov_00e3:160d` | small variant | see `combat-format.md` The fight |
| `tpov_00e3:1771` | new port | (new: no PoR role) |
| `tpov_00e3:17be` | new port | (new: no PoR role) |
| `tpov_00ed:0023` | small variant | stat recalculation: weapon (THAC0, Dex missile adjustment) |
| `tpov_00ed:021e` | small variant | stat recalculation: armour movement |
| `tpov_00ed:02a6` | small variant | stat recalculation: AC from readied items |
| `tpov_00ed:0933` | small variant | party list: name / AC column colour |
| `tpov_00ed:09ba` | small variant | party list: HP number colour |
| `tpov_0104:0897` | variant | list window: the rows from the top |
| `tpov_0104:0b07` | small variant | list window: the row unlit |
| `tpov_0109:002e` | variant | overland interface redraw (sets DS:49F3 := 3, then five drawing rows of their own) |
| `tpov_0109:005d` | new port | (new: no PoR role) |
| `tpov_0116:000f` | small variant | area map draw |
| `tpov_0116:0434` | small variant | 3D view: DrawWallPiece |
| `tpov_011c:0033` | small variant | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) |
| `tpov_0121:000f` | small variant | see `combat-menu.md` The downed picture |
| `tpov_0121:00f2` | variant | see `start-menu.md` Icon editor |
| `tpov_0121:016e` | small variant | see `combat-map.md` Combat map: arena, placement, lines, moves (Pool of Radiance, DOS v1.3) |
| `tpov_0121:081b` | small variant | see `combat-menu.md` View scrolling |
| `tpov_012a:00f7` | small variant | overland / area-map tile draw |
| `tpov_0130:023e` | new port | (new: no PoR role) |
| `tpov_0130:08c0` | new port | (new: no PoR role) |
