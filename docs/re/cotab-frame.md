# Curse of the Azure Bonds (DOS v1.3): window frames and the lit menu entry

Read s114 (Ghidra `cotab13`); compared with DOSBox-X on Xvfb (EGA, 20000 cycles).

## 1. The stone frame

Curse draws its window frames from per-cell tile tables, where PoR draws one braid symbol per piece (START 0x3F10:
symbol 0x114 + piece). Each frame cell goes through `tpov_019c:0171(0, 0, symbol, row, col)`: symbols 0x100–0x127
are symbol block 4 (8X8D1 block 202, loaded at start-up as in PoR), so 0x11E + v is block 202 tile 30 + v (white
stone) and 0x114 + v tile 20 + v (gold stone). Tile colour 13 shows black on screen, and the draw is
**opaque** (s116, read): with its second argument 0, as every frame call passes, `tpov_019c:0171` copies the symbol's
8 × 8 cell into a scratch tile (DS:65E4) and draws it with `root:3347`, the plain picture blit (a straight copy per
display mode, no colour test; the big pictures go through it too); only the 3D view's wall pieces (`tpov_0116`, second
argument ≠ 0) take the masked draw `root:2b37`. So a frame cell overwrites whatever is under it, its colour-13 pixels
black. The Client draws the Curse frame's mask colour as 0, unmasked (`Chrome.FrameCell`): as the program.

| Routine | Draws (each later cell over an earlier one) |
|---|---|
| `root:1330` | clears (1, 1)–(38, 22); row 0 from DS:0B50[c]; columns 0 / 39 rows 0–23 from DS:0BE2[r] / DS:0C0B[r]; row 23 from DS:0BA0[c] (all + 0x11E) |
| `root:1582` | 1330, then divider row 16 from DS:0B78[c] (the big-picture / overland screen, `tpov_0110:087a`) |
| `root:15c2` | as 1582 but clears rows 1–16 only |
| `root:1466` | 1330, row 16 from 0B78, column 16 rows 0–16 from DS:0BFA[r], then the 3D view's box: rows 2 / 14 cols 2–14 from DS:0BC6[c] / DS:0BD3[c], columns 2 / 14 rows 2–14 from DS:0C21[r] / DS:0C2E[r], those four + **0x114** (the gold box). Callers: `tpov_003c` (area screen), `tpov_00a7:01cc`, `tpov_00ed:2a29` |
| `root:1403` | 1330, divider rows 3 and 8 from 0B78 (`tpov_0039`) |
| `root:17bd` | 1330, divider row 2 from 0B78 (`tpov_00af`) |
| `root:16c7` | the fight screen: clears (0, 0)–(39, 23); row 0 from 0B50; columns 0 / 22 / 39 rows 0–22 from DS:0C3D / 0C54 / 0C6B; row 22 from 0BA0 |

Every table value is 0–9. A module carries them in `rules/windowFrame.json` (`WindowFrameDocument`, located by
`CotabWindowFrame.Read`: the 24 `mov al,[di+imm16] / xor ah,ah / add ax,0x11E|0x114` reads in root:1330–17FD).
The s112 note that Curse draws no inner view box was wrong: it draws it in gold stone (DOSBox-X s114, save at
script 1).

The Client (`Chrome.CurseFrame`, `CotabFrame.Symbol`) draws its usual frame lines and picks each cell's symbol from
where it stands with the routines' precedence (column 16 over everything on rows 0–16 where the layout has it; row 23
over the columns; a divider row over the columns' joints; the columns over row 0; the fight screen's own columns and
row 22). A frame line none of these routines draws (a smaller window) takes the divider's piece across and the left
column's down. **Curse draws no such line** (s116): `tpov_019c:0171` has 27 call sites in the expanded image (byte
scan of `9a 71 01 48 57`, the stub call, plus the unit's own near calls: none), the 24 of the seven routines above and
3 in the 3D view (`tpov_0116:011b`, `:0155`, `:051e`, wall pieces); GAME.OVR holds no other `9a 2a 00 9c 01` (the
overlay stub call). So every stone frame on a Curse screen is one of the seven layouts, and a Client screen that draws
another frame line on Curse draws one the program does not (the fallback stays the Client's own choice).

## 2. The lit menu entry

`tpov_0104:01e9` (PoR 0x2CAA9, CHANGED-logic): each cell of the menu line goes through `root:4ebf(1, ch, 1, bg, fg,
24, col)`; the cells of the current entry's range (from its hotkey capital to two cells before the next entry's, as
PoR) are drawn with **foreground 0 on the lit colour** ([bp+0x0E], 15), the others in the words' colour or the hotkey
colour on 0. A lit colour 0 lights nothing. SotSB's menu line `tpov_016b:01d0` is the same (read s173: the current entry's
range through `root:55e7(1, ch, 1, lit, 0, 24, col)`, the others in the words' or hotkey colour on 0; a lit colour 0
lights nothing), so `Chrome.InverseLit` holds for SotSB too. So the lit entry is black on white, the gap between two words included
when the next word's capital is not its first letter. The Client: `Chrome.InverseLit` (Curse), `Chrome.InverseEntry`
over `ExploreScreen.DrawLine` and the fight's menus; the list pages' action words inverse the word alone. That is the
same rule (s116, read): the list page `tpov_0104:0e9f` asks its action line through the menu routine `tpov_0104:03d8`
(→ `:01e9`), with NEXT / PREV / its words appended; each word's hotkey is its first letter and the words stand one
cell apart, so the range (hotkey to two cells before the next hotkey; the last to its end) is the word alone. The list window's lit row `tpov_0104:0a65` prints through `root:5029(text, lit colour [+0x20], 0)`,
the unlit row `:0b07` through `root:5029(text, 0, colour [+0x22 / +0x24])` (5029 hands both to 4ebf in 01e9's
order): the lit row is colour 0 on the lit colour, from its first to its last non-space character (`:09d3` /
`:0a1f`); the Client's `Chrome.Lit` (list rows) does so on Curse (not compared in DOSBox-X). A key wait drawn as a
one-entry menu (the summary's press-enter line) is that entry lit: inverse (DOSBox-X).

## 3. Compared (DOSBox-X vs Client, 2× scale, cell by cell, EGA colours)

- Start menu (no save): identical.
- 3D area screen (test save at script 1, 1,1 N): frame, gold view box and the inverse AREA identical (the view's
  picture and the help text differ, not frame work).
- Overland (script 80): identical, ENTER CITY inverse.
- Fight (LOADMON 83 + COMBAT from the overland): frame rows 0 / 22, columns 0 / 22 / 39 identical; MOVE inverse in
  both (the arena and the rest of the menu differ: known arena issue, a different member's turn).
- After the fight: "CONTINUE BATTLE:YES NO" identical (NO lit inverse); the summary identical (press-enter line
  inverse); the loot screen identical apart from hit points and the Client's own hint lines (VIEW inverse).
- View (from the 3D screen): frame identical; differences outside this work: Curse's View menu is
  "TRADE DROP HEAL CURE EXIT" with TRADE lit, the Client's "VIEW:TRADE DROP EXIT" with EXIT lit; row 7 "PLATINUM 300" in
  Curse where the Client writes "PP 300".
