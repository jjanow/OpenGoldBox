# Champions of Krynn (DOS v1.2): the 3D view

Status: **tables located and loaded, composer not read** (s221, lanes G2 and G5). Addresses: GAME.OVR file offset /
`tpov` unit address (Ghidra project `cok12`); DS:xxxx is DGROUP 0x0BC6. Form as `sotsb-view3d.md` (SotSB) and
`view3d.md` (PoR). No game text is quoted here.

## 1. Tables

| Table | Where | Read by | Notes |
|---|---|---|---|
| Wall-piece table | DS:0DF4 | `mov al,[di+0DF4]` (8A 85 F4 0D) at OVR 0x3D6D7 (displacement at 0x3D6D9) | found in the expanded image by PoR's structure search (`PorViewTables`) |
| Sky list | DS:0DC4 | `mov al,[di+0DC4]` (8A 85 C4 0D) at OVR 0x3C8D2 and 0x3C8E4 (displacements at 0x3C8D4 / 0x3C8E6) | 16 EGA colours; 0x30 bytes before the wall-piece table, SotSB's spacing (`CokProgram.SkyListBefore`) |
| 3D command line | OVR 0x19C70 | `mov di,09aa / push cs / push di` (BF AA 09 0E) at OVR 0x19CE4, 0x19E57, 0x19FD0, 0x1A03D | Pascal string, 38 characters, the explore words Move .. Look; the unit's code starts at OVR 0x192C6. PoR's search finds none (the overland line that follows is not this line less its first word) |

Loaded by `src/GoldBox.Data/Cok/CokProgram.cs` (`ViewTables`, `ExploreCommandLine`); `goldbox-import cok` writes them
to the module's `rules/view.json`. Test: `CokImporterTests` (sky list, explore words). Byte patterns rechecked s221 G5
on GAME.OVR v1.2.

## 2. Redraw path

- ECL CALL with field 0x2E10 (`cok-ecl.md` section 3.2) is the view refresh: event byte tpov_010b:07a5 → DS:6D89; when
  any of DS:884A, 884D, 884F, 8850, 8852 is set, it redraws through tpov_0102:00ba and tpov_00e6:2d75, clears the
  flags, and reads the wall ahead (tpov_010b:06a2 → DS:6D88).
- CALL 0xC01E (one square forward) sets DS:8850 := 1, the redraw owed to the next 0x2E10.
- The overland step tpov_0092:0e77 (`cok-explore.md` section 4) is followed by tpov_00e6:2d75 [?] (not read, B3).

## 3. Open [?]

- The composer itself (the routine around OVR 0x3D6D7 that walks the wall-piece table) is not read and has no oracle;
  the Client draws CoK's view with the PoR/SotSB `View3D` port on CoK's tables. Client check (s221 G2): map 32 at
  7,13 N drawn; not compared with DOSBox-X.
- tpov_0102:00ba and tpov_00e6:2d75: not read beyond their calls from 0x2E10.
- The overland party marker tpov_0096:0005 (`cok-ecl.md`, overland section): unread.
- The "NO VIEW" box in the Client's menus (camp, treasure) and the raw-folder 3D art: not checked against the program.
