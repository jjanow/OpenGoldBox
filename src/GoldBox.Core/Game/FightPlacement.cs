using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Game;

/// <summary>Where a fight starts: the inputs of the fight start (0xE402) that are not in the creature records.</summary>
public sealed class FightStartArea
{
    /// <summary>DS:49FA: 1 = a 3D area (the dungeon arena), else the wilderness (3 central map, 4 east map, other
    /// values the west map).</summary>
    public int ViewMode { get; init; } = 1;
    /// <summary>DS:6AAD / 6AAE / 6AAF: the party's square and facing (0, 2, 4, 6) on the 3D map.</summary>
    public int PartyX { get; init; }
    public int PartyY { get; init; }
    public int PartyFacing { get; init; }
    /// <summary>The 3D map (walls and barriers) for the dungeon arena; null in the wilderness.</summary>
    public AreaMap? Map { get; init; }
    /// <summary>The 3D square the arena is built around (Gateway's special fights, DS:56B4 / 56B5); null: the party's.</summary>
    public (int X, int Y)? Centre { get; init; }
    /// <summary>DS:84DC, the current ECL block (block 10 has no rare features of the 1-in-100 kind).</summary>
    public int EclBlock { get; init; } = -1;
    /// <summary>DS:84D4: a duel (no bodies at placement).</summary>
    public bool Duel { get; init; }
    /// <summary>Wilderness only: the party's square on the wilderness map (low bytes of VM $49C3 / $49C4).</summary>
    public int WildX { get; init; }
    public int WildY { get; init; }
    /// <summary>Wilderness only: VM $4AB3 = 255 (the class of swamp terrain changes).</summary>
    public bool YarashDone { get; init; }
    /// <summary>Curse only: the area kind (low byte of VM $4CA1, area offset 0x342) its wilderness arena reads.</summary>
    public int WildKind { get; init; }
    /// <summary>PoD: SETUPMON's fourth operand DS:AEE8 (<see cref="Ecl.EclVm.PodSetup"/>'s Extra): the sides the monsters
    /// come from, bits 0..3 = facings 0, 2, 4, 6 (<c>tpov_0065:184c</c>); 0 = ahead of the party.</summary>
    public int PodSides { get; init; }
}

/// <summary>
/// The fight start's arena and placement (GAME.OVR 0xE402 with 0xD815, 0xD8B2 and 0xDFC6; docs/re/combat-map.md
/// "Fight start", "Placement"). The VM-cell bookkeeping of 0xE402 is done by <see cref="EncounterHost"/>; this does the
/// rest, and draws only from <see cref="Fight.Random"/> before the first round (the arena's dice; placement draws
/// none).
/// </summary>
public static partial class FightPlacement
{
    /// <summary>VM cell of the monsters' distance in 3D squares ($6DC1, word at zone 1 + 0x582; Curse $7EC1, the same
    /// word of its area DS:4FB6, read at <c>tpov_005d:184d</c> / <c>:187e</c>): read through
    /// <see cref="EncounterHost.ReadCell"/>.</summary>
    public const ushort DistanceCell = 0x6DC1;
    /// <summary>The party size cell ($6E3E; Curse $7F3E, area offset 0x67C).</summary>
    public const ushort PartySizeCell = 0x6E3E;
    /// <summary>VM cells the wilderness arena reads (zone 0 + 0x186 / + 0x188 / + 0x366).</summary>
    public const ushort WildXCell = 0x49C3, WildYCell = 0x49C4, YarashCell = 0x4AB3;
    /// <summary>Effect trigger the fight start runs for every creature (0x2B1E4 with 8).</summary>
    public const int TriggerFightStart = 8;

    /// <summary>
    /// 0xE402 from the arena on: the arena (0xD815: header cursor 0 / size 1 / line mode 0, then the dungeon or the
    /// wilderness builder), the combat records (the map part of 0xD8B2: +0x13 for list positions past $6E3E, facing =
    /// DS:02F2[party facing ÷ 2], + 4 mod 8 for hostile creatures), placement (0xDFC6), the view's upper-left cell =
    /// the first creature's cell − 3, then for every creature in list order the trigger-8 effects, and the enemy HP
    /// percentage (0x15074). Also DS:6E30 (quick magic) = 0, DS:6DE3 (round counter) = 0 and DS:6822 (attack roll) = 0 (0xE457–0xE461),
    /// the bodies (DS:6715 = 0) and the stinking-cloud list DS:6DBB = nil (<see cref="EffectHandlers.Clouds"/> emptied).
    /// Sets <see cref="Fight.Geometry"/>'s map: pass the same <paramref name="map"/> as the fight's geometry.
    /// </summary>
    /// <remarks><paramref name="deferStartEffects"/>: the trigger-8 effects and the HP percentage are left to
    /// <see cref="Fight.Run"/> (<see cref="Fight.PendingStart"/>), so a display attached between the build and the run
    /// shows their messages on the combat screen, where the program shows them (after the screen is drawn).</remarks>
    public static void Start(Fight fight, CombatMap map, FightStartArea area, bool deferStartEffects = false)
    {
        fight.State.RoundCounter = 0;
        fight.State.AttackRoll = 0;
        fight.State.QuickMagic = false;
        map.State = fight.State;
        map.Bodies.Clear();
        if (fight.Effects is EffectHandlers eh)
        {
            eh.Clouds.Clear();
            eh.CotabClouds.Clear(); // Curse tpov_005d:1c3b: DS:7575 and DS:7579 = nil
            eh.CotabClouds2.Clear();
            eh.CokPools.Clear(); // CoK tpov_005e:1c58: DS:7115 and DS:7119 = nil (cok_fightstart_oracle.py)
        }
        map.Arena.ResetHeader();
        if (fight.Gtsf)
            fight.GtsfStart(); // tpov_0064:1d4a
        var (centreX, centreY) = area.Centre ?? (area.PartyX, area.PartyY);
        if (fight.Sotsb)
            fight.State.RoundLimit = Fight.CotabIdleRounds; // tpov_0097:15d5: DS:8DC8 = 15 (whatever Fight.Program says)
        if (fight.Pod)
            ArenaPod(fight, map, area); // PoD tpov_0065:0ead
        else if (fight.Dkk)
            ArenaDkk(fight, map, area); // DKoK tpov_0051:10d7 (FightPlacement.Dkk.cs)
        else if (fight.Program == FightProgram.Cotab)
        {
            // tpov_005d:1030: the 3D arena while the area word 0x1CC ($4BE6, the view flag) is not 0, else the wilderness.
            // DS:75A7 (round) = 0 and DS:75A8 = 15 (tpov_005d:1c3b).
            fight.State.RoundLimit = Fight.CotabIdleRounds;
            // SotSB (tpov_0097:094b): the same test, but its outdoor builder tpov_0097:0939 is empty: the arena keeps
            // what GetMem gave (header bytes 4–6 only): heap residue, rule (b); here it stays as reset. Its 3D builder tpov_0097:0875 is
            // Curse's tpov_005d:08cd with its DS cells moved (read s155).
            if (fight.Sotsb && area.ViewMode != 1)
            {
            }
            else if (area.ViewMode == 1)
                // SotSB: a host that has loaded no map yet (a save whose script loads none, as save A's script 17) gives
                // none; the program reads whatever its map buffer DS:89CE holds (residue, rule (b)): the unread (open) map stands in.
                ArenaBuilder.BuildDungeonCotab(map.Arena, map.Tables, area.Map ?? (fight.Sotsb ? NoMap
                    : throw new ArgumentException("a 3D fight needs the map", nameof(area))), centreX, centreY, fight.Random,
                    fight.Gtsf, noFeatures: fight.GtsfUnderWater);
            else
                ArenaBuilder.BuildWildernessCotab(map.Arena, map.Tables, CotabWildKind(fight.Cok, area), fight.Random, fight.Cok);
        }
        else if (area.ViewMode == 1)
            ArenaBuilder.BuildDungeon(map.Arena, map.Tables, area.Map ?? throw new ArgumentException("a 3D fight needs the map", nameof(area)),
                area.PartyX, area.PartyY, area.EclBlock, fight.Random);
        else
            ArenaBuilder.BuildWilderness(map.Arena, map.Tables, area.WildX, area.WildY, area.ViewMode, area.YarashDone,
                area.EclBlock, fight.Random);
        if (fight.Pod)
            StartPod(fight, map, area); // PoD tpov_0065:1c1e: its arena, records and placement (FightPlacement.Pod.cs)
        else
        {
            InitRecords(fight, map.Tables, area.PartyFacing);
            if (fight.Dkk)
                PlaceAllPod(fight, map, area); // DKoK tpov_0051:1aa4, PoD's with its own exceptions
            else
                PlaceAll(fight, map, area);
        }
        if (fight.List.Count > 0)
        {
            var (x, y) = map.Position(fight.List[0]);
            map.Arena.ViewX = (sbyte)(x - 3);
            map.Arena.ViewY = (sbyte)(y - 3);
        }
        void StartEffects()
        {
            foreach (var c in fight.List.ToList())
            {
                if (fight.Sotsb || fight.Cok)
                    fight.Record(c)[SotsbStartCleared] = 0; // tpov_0097:1564 / CoK tpov_005e:1c58: combat +0x11 = 0 before trigger 8
                fight.Effects.Trigger(TriggerFightStart, c, fight.State);
                if (fight.Program == FightProgram.Cotab && !fight.Sotsb) // SotSB (tpov_0097:1564): trigger 8 only
                    fight.Effects.Trigger(Fight.CotabTriggerFightStart, c, fight.State); // tpov_005d:1c3b
            }
            if (fight.Pod)
                Fight.UpdateHostileHpPercentPod(fight.List, fight.State); // PoD tpov_00a1:2939
            else
                FightRules.UpdateHostileHpPercent(fight.List, fight.State);
        }
        if (deferStartEffects)
            fight.PendingStart = StartEffects;
        else
            StartEffects();
    }

    /// <summary>The map part of 0xD8B2 (records are zeroed on creation): +0x13 = 1 for 1-based list positions past
    /// $6E3E; facing from the party's.</summary>
    public static void InitRecords(Fight fight, CombatTables t, int partyFacing)
    {
        int partySize = EncounterHost.ReadCell(fight.Memory, PartySizeCell);
        int n = 0;
        foreach (var c in fight.List)
        {
            fight.RecalculateStats(c); // 0xD8DA
            var rec = fight.Record(c);
            n++;
            if (n > partySize)
                rec[CombatRecord.NotParty] = 1;
            rec[CombatRecord.Facing] = t.QuadDir[(partyFacing & 0xFF) >> 1 & 3];
            if (c[FightRules.Hostile] == 1)
                rec[CombatRecord.Facing] = (byte)((rec[CombatRecord.Facing] + 4) % 8);
            if (fight.Sotsb)
                rec[CombatRecord.SotsbMayCast] = 1; // tpov_0097:09bf: the 0x17-byte record's +0x16
        }
    }

    // ---- Placement (0xDFC6, 0xDB48, 0xDA05) ------------------------------------------------------------------------

    /// <summary>The placement state of one team (DS:4650.. and the free-square grids DS:4440).</summary>
    private sealed class TeamGrid
    {
        public int PlaceX, PlaceY, Dir, Rows;
        /// <summary>[ring 0–3][row 0–5][column 0–10]: 1 while the square is free.</summary>
        public readonly byte[,,] Free = new byte[4, 6, 11];
    }

    /// <summary>
    /// 0xDFC6: places the list. Team counts (START 0x2F7B); party team 0 at (0, 0) with direction facing ÷ 2; the other
    /// team at the facing's step × $6DC1 (low byte of the product) with direction ((facing + 4) mod 8) ÷ 2; rows per team
    /// = (team count + 1) ÷ 2. Each team has four 11 × 6 grids (one per ring) whose free squares are the row bands of
    /// its direction (ring 1: band 4). Then each creature in list order gets the next slot (team = its hostile byte,
    /// size = 0x6C AND 7) and <see cref="FindPlacement"/>:
    /// <list type="bullet">
    /// <item>placed: out of play → size 0, and outside a duel a party member (+0x13 = 0) leaves a body (its cell's
    /// terrain saved, the cell 0x1F); the grid is rebuilt;</item>
    /// <item>not placed: size 0; a creature with +0x13 = 1 is taken out of the combat list (0x1CC10 with "keep $6E3E")
    /// and its slot is reused; a party member keeps its slot, off the map, at the last square tried.</item>
    /// </list>
    /// No random draws.
    /// </summary>
    public static void PlaceAll(Fight fight, CombatMap map, FightStartArea area)
    {
        var t = map.Tables;
        FightRules.CountTeams(fight.List, fight.State);
        for (int k = 1; k <= CombatMap.MaxSlots; k++)
            map.SetSlotSize(k, 0);
        map.Rebuild();
        int facing = area.PartyFacing & 0xFF;
        int dist = EncounterHost.ReadCell(fight.Memory, DistanceCell);
        var teams = new TeamGrid[2] { new(), new() };
        var (centreX, centreY) = area.Centre ?? (area.PartyX, area.PartyY);
        teams[0].PlaceX = (sbyte)(byte)(area.PartyX - centreX); // 0 but in Gateway's special fights (tpov_0064:1088)
        teams[0].PlaceY = (sbyte)(byte)(area.PartyY - centreY);
        teams[0].Dir = facing >> 1;
        teams[1].PlaceX = (sbyte)(byte)(CombatTables.DirDx[facing & 7] * dist + teams[0].PlaceX);
        teams[1].PlaceY = (sbyte)(byte)(CombatTables.DirDy[facing & 7] * dist + teams[0].PlaceY);
        teams[1].Dir = (facing + 4) % 8 >> 1;
        for (int team = 0; team <= 1; team++)
            teams[team].Rows = (fight.State.TeamCount[team] + 1) >> 1;
        if (fight.Sotsb)
            (teams[0].Rows, teams[1].Rows) = SotsbTeamRows(fight);
        for (int team = 0; team <= 1; team++)
            for (int g = 0; g <= 3; g++)
            {
                int d = g == 1 ? 4 : teams[team].Dir;
                for (int y = 0; y <= 5; y++)
                    for (int x = 0; x <= 10; x++)
                        teams[team].Free[g, y, x] = (byte)(t.RowBandLo(d, y) > x || t.RowBandHi(d, y) < x ? 0 : 1);
            }
        int slot = 1;
        map.SlotCount = 1;
        var list = fight.List;
        for (int i = 0; i < list.Count; i++)
        {
            var c = list[i];
            map.SetSlotCreature(slot, c);
            int team = c[FightRules.Hostile];
            map.SetSlotSize(slot, c[FightRules.Size] & 7);
            var rec = fight.Record(c);
            if (FindPlacement(map, slot, team, teams, area, fight.Program, fight.Gtsf))
            {
                if (c[FightRules.InPlay] == 0)
                {
                    map.SetSlotSize(slot, 0);
                    // SotSB (tpov_0097:10dc): no duel test, and the body's type by the creature's status
                    if ((fight.Sotsb || !area.Duel) && rec[CombatRecord.NotParty] == 0)
                    {
                        var (x, y) = map.SlotPosition(slot);
                        // A creature with icon size 0 is placed on any free grid square, which may lie off the arena;
                        // the program then saves and writes a "cell" past the arena buffer (SotSB, seen under the
                        // oracle). Not copied: no body off the arena (docs/re/sotsb-party.md section 4c).
                        if (x is >= 0 and < CombatArena.Width && y is >= 0 and < CombatArena.Height)
                        {
                            map.Bodies.Add(new CombatMap.Body(c, x, y, map.Arena[x, y]));
                            // SotSB tpov_0097:142c: 0x1C for a petrified creature, else 0x1E
                            map.Arena[x, y] = map.Sotsb ? CombatMap.SotsbBodyType(c) : ArenaBuilder.Body;
                        }
                    }
                }
                if (fight.Cok)
                    AfterPlacedCok(c, map, slot); // tpov_005e:17f7 (Fight.CokPlacement.cs)
                map.Rebuild();
                slot++;
                map.SlotCount++;
            }
            else
            {
                map.SetSlotSize(slot, 0);
                if (rec[CombatRecord.NotParty] == 1)
                {
                    map.SetSlotCreature(slot, null);
                    list.RemoveAt(i);
                    fight.Encounter.Monsters.Remove(c);
                    fight.Encounter.NotParty.Remove(c);
                    i--;
                }
                else
                {
                    slot++;
                    map.SlotCount++;
                }
            }
        }
    }

    /// <summary>
    /// 0xDB48: the search for a square for slot <paramref name="slot"/> in its team's grid. From the ring's start
    /// corner (DS:02E2 ÷ 2) the search runs in legs: state 1 sets the leg's start (corner start square of
    /// DS:02F6/02FE, moved back legShift steps along corner + 2), states 2 and 3 alternate legLen steps either side
    /// (corner + 1, corner + 3), legLen growing after state 3. A leg ends at a square partly off the grid, or after
    /// the team's rows of tries on the first leg, or more than 11 tries later; the next leg starts one step further
    /// back (two for the party facing an odd direction... see docs/re/combat-map.md). A square fully off the grid
    /// moves to the next ring whose 3D direction (DS:02D2) is not walled off (any ring outdoors), whose grid origin
    /// is one 3D square that way; none left → not placed.
    /// </summary>
    /// <summary>The map Curse's placement reads when the fight has none (outdoors with no map loaded): the unread
    /// buffer, all zeros (the program reads whatever map buffer it holds: residue, rule (b)).</summary>
    private static readonly AreaMap NoMap = AreaMap.Unread();

    // PoD tpov_0065:1209 (the search, Curse's tpov_005d:1380 with PoD's table offsets) runs here for PoD too (PodFightStartProgramTests).
    private static bool FindPlacement(CombatMap map, int slot, int team, TeamGrid[] teams, FightStartArea area, FightProgram program, bool gtsf = false)
    {
        var t = map.Tables;
        var tg = teams[team & 1];
        bool firstPass = true, giveUp = false, placed = false;
        int state = 1, legShift = 0, ring = 0;
        int baseX = tg.PlaceX, baseY = tg.PlaceY;
        int legX = 0, legY = 0, legLen = 0, tries = 0, qx = 0, qy = 0;
        bool Walled(int dir)
        {
            var (cx, cy) = area.Centre ?? (area.PartyX, area.PartyY);
            int wx = (sbyte)(byte)(tg.PlaceX + cx), wy = (sbyte)(byte)(tg.PlaceY + cy);
            // PoR skips the walls while DS:49FA > 1 (the wilderness). Curse (tpov_005d:1380) skips them while the game mode
            // DS:4FD3 is 3, but its fight sets 5 before the start (tpov_0057:0100), so it always reads the 3D map's
            // walls, outdoors the map last loaded.
            if (program == FightProgram.Por && area.ViewMode > 1 || gtsf && area.ViewMode != 1) // Gateway: no walls outdoors either
                return false;
            return ArenaBuilder.WallBetween(area.Map ?? NoMap, cy, wx, wy, dir) == 1;
        }
        int guard = 0;
        do
        {
            if (++guard > 100_000)
                throw new InvalidOperationException("placement search did not end");
            int quad = t.RingStartCorner(tg.Dir, ring) >> 1;
            switch (state)
            {
                case 1:
                {
                    int d = t.QuadDir[(quad + 2) % 4];
                    legX = (sbyte)(byte)(t.StartQuadXAt(ring > 0, quad) + CombatTables.DirDx[d] * legShift);
                    legY = (sbyte)(byte)(t.StartQuadYAt(ring > 0, quad) + CombatTables.DirDy[d] * legShift);
                    qx = legX;
                    qy = legY;
                    legLen = 1;
                    state = 2;
                    tries = 1;
                    break;
                }
                case 2:
                {
                    int d = t.QuadDir[(quad + 1) % 4];
                    qx = (sbyte)(byte)(legX + CombatTables.DirDx[d] * legLen);
                    qy = (sbyte)(byte)(legY + CombatTables.DirDy[d] * legLen);
                    state = 3;
                    tries++;
                    break;
                }
                case 3:
                {
                    int d = t.QuadDir[(quad + 3) % 4];
                    qx = (sbyte)(byte)(legX + CombatTables.DirDx[d] * legLen);
                    qy = (sbyte)(byte)(legY + CombatTables.DirDy[d] * legLen);
                    state = 2;
                    legLen++;
                    tries++;
                    break;
                }
            }
            bool offGrid = qx < 0 || qy < 0 || qx > 10 || qy > 5;
            if (state > 1)
            {
                if ((offGrid && !FullyOff(qx, qy)) || (firstPass && tries >= tg.Rows) || (!firstPass && (byte)tries > 11))
                {
                    legShift++;
                    if (team == 0 && (teams[0].Dir & 1) != 0 && ring == 0 && legShift == 1)
                    {
                        bool open = false;
                        for (int k = 1; k <= 3; k++)
                            if (!Walled(t.RingDirection(tg.Dir, k)))
                                open = true;
                        if (open)
                            legShift++;
                    }
                    state = 1;
                    firstPass = false;
                }
            }
            if (offGrid && FullyOff(qx, qy))
            {
                placed = false;
                state = 0;
                while (ring < 3 && state != 1)
                {
                    ring++;
                    int dir = t.RingDirection(tg.Dir, ring);
                    if (!Walled(dir))
                    {
                        baseX = (sbyte)(byte)(tg.PlaceX + CombatTables.DirDx[dir]);
                        baseY = (sbyte)(byte)(tg.PlaceY + CombatTables.DirDy[dir]);
                        legShift = 0;
                        state = 1;
                    }
                }
                if (state != 1)
                    giveUp = true;
            }
            if (!offGrid)
                placed = TryPlaceAt(map, slot, qx, qy, baseX, baseY, ring, tg);
        } while (!placed && !giveUp);
        return !giveUp;
    }

    /// <summary>0xD9D4: true only when the square is off the grid on both axes.</summary>
    internal static bool FullyOff(int qx, int qy) => !(qx is >= 0 and < 11 || qy is >= 0 and < 6); // also PoD tpov_0065:1090, CoK tpov_005e:11fb (same code)

    /// <summary>
    /// 0xDA05: square (qx, qy) of the grid based at 3D offset (bqx, bqy): free in this ring's grid → the slot's cell
    /// becomes (qx + 6·bqx + 5·bqy + 22, qy + 5·bqy + 10) (stored before the test, so a failed try leaves it there);
    /// placed when no other creature is on the footprint, the terrain is not 0 and its cost is below 255
    /// (<see cref="CombatMap.Probe"/> with the centre). A placed square is no longer free.
    /// </summary>
    private static bool TryPlaceAt(CombatMap map, int slot, int qx, int qy, int bqx, int bqy, int ring, TeamGrid tg)
    {
        if (qx < 0 || qy < 0 || qx > 10 || qy > 5 || tg.Free[ring, qy, qx] == 0)
            return false;
        map.SetSlotPosition(slot, (sbyte)(byte)(qx + bqx * 6 + bqy * 5 + 22), (sbyte)(byte)(qy + bqy * 5 + 10));
        var who = map.SlotCreature(slot)!;
        // SotSB's placement tpov_0097:0b1c reads the scan tpov_018b:0c80 (0x1D / 0x1B squares outside the cost test)
        var (cr, terr) = map.Pod ? map.ProbePod(who, CombatTables.Center) is var q ? (q.Slot, q.Terrain) : default // PoD tpov_0065:10c1
            : map.Sotsb ? (map.ProbeSotsb(who, CombatTables.Center) is var p ? (p.Slot, p.Terrain) : default)
            : map.Probe(who, CombatTables.Center);
        if (cr == 0 && terr > 0 && map.Tables.Cost(terr) < 255)
        {
            tg.Free[ring, qy, qx] = 0;
            return true;
        }
        return false;
    }
}
