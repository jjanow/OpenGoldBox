using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's fight start (<c>tpov_0065:1c1e</c>, docs/re/pod-combat.md section 2) where it is not SotSB's:
/// the arena (<c>:0ead</c>), the records (<c>:0f66</c>) and the placement (<c>:184c</c> with the team grids <c>:1687</c>
/// and SotSB's search <c>:1209</c> / <c>:10c1</c>). <see cref="Start"/> takes these when <see cref="Fight.Pod"/>. The
/// program variables they read are the global area's bytes (<see cref="EclMemory.PodGlobals"/>; VM address = byte + 1)
/// and SETUPMON's sides (<see cref="FightStartArea.PodSides"/>).
/// </summary>
public static partial class FightPlacement
{
    /// <summary>PoD global bytes the fight start reads: the party's size (0x1F, $0020), the 3D flag (0x21, $0022: the
    /// dungeon arena), the river flag (0x32, $0033: the outdoor arena's river) and the distance to the monsters (0x36,
    /// $0037, which SETUPMON sets).</summary>
    public const int PodPartySizeByte = 0x1F, PodDungeonByte = 0x21, PodRiverByte = 0x32, PodDistanceByte = 0x36;

    /// <summary>PoD's view flag for the fight start: the global byte 0x21 not 0 builds the 3D arena (<c>tpov_0065:0ead</c>);
    /// the host passes it as <see cref="FightStartArea.ViewMode"/> 1, else 0.</summary>
    public static bool PodDungeonArena(EclMemory memory) => memory.PodGlobals[PodDungeonByte] != 0;

    /// <summary>
    /// PoD <c>tpov_0065:0ead</c>: the 3D arena (<see cref="ArenaBuilder.BuildDungeonPod"/>) when
    /// <see cref="FightStartArea.ViewMode"/> is 1 (the global byte 0x21 set), else the outdoor arena
    /// (<see cref="ArenaBuilder.BuildOutdoorPod"/> with the river flag, global byte 0x32). The header bytes 4..6 are
    /// 0, 1, 0 (<see cref="CombatArena.ResetHeader"/>). The ground tiles loaded (DUNGCOM 0x19, else set 0x27 picked by the
    /// global byte 0x39) are the display's.
    /// </summary>
    private static void ArenaPod(Fight fight, CombatMap map, FightStartArea area)
    {
        if (area.ViewMode == 1)
            // a host that has loaded no map yet gives none: the program reads its map buffer as it stands (rule (b))
            ArenaBuilder.BuildDungeonPod(map.Arena, area.Map ?? NoMap, area.PartyX, area.PartyY, fight.Dqk);
        else
            ArenaBuilder.BuildOutdoorPod(map.Arena, map.Tables, fight.Memory.PodGlobals[PodRiverByte] != 0, fight.Random,
                fight.Dqk, fight.Dqk ? fight.Memory.PodGlobals[DqkWildKindByte] : ArenaBuilder.PodOutdoorKind);
    }

    /// <summary>The records (<see cref="InitRecordsPod"/>) and the placement (<see cref="PlaceAllPod"/>) of PoD's start.</summary>
    private static void StartPod(Fight fight, CombatMap map, FightStartArea area)
    {
        fight.DqkTerrain = area.PodSides;
        map.Dqk = fight.Dqk;
        InitRecordsPod(fight, map.Tables, area.PartyFacing);
        PlaceAllPod(fight, map, area);
    }

    /// <summary>
    /// PoD <c>tpov_0065:0f66</c>, per creature in list order: the stat recalculation (<c>tpov_00ec:0ebf</c>); the
    /// 0x16-byte record; not-party (+0x12, our +0x13) for list positions past the party's size (global byte 0x1F);
    /// facing DS:092C[party facing ÷ 2], + 4 mod 8 for a hostile creature (byte 1); a friendly creature past the party
    /// whose morale (+0x147 AND 0x7F) is 0 or above 0x66 gets +0x147 = <see cref="PodNotPartyMorale"/> + 0x80; may-cast
    /// (+0x15, our +0x16) = 1. The program puts the party's size (global byte 0x1F) there, so such a creature's morale
    /// is 2..16 and it flees after a few hit points lost; Curse and SotSB put their morale cell ($7EC6, 100 at each
    /// encounter). Fixed to 100 (user s179, original-bugs.md "PoD friendly creatures' morale").
    /// The not-party creatures join the encounter's <see cref="EncounterState.NotParty"/> (SotSB's host does that part).
    /// </summary>
    public static void InitRecordsPod(Fight fight, CombatTables t, int partyFacing)
    {
        int partySize = fight.Memory.PodGlobals[PodPartySizeByte];
        byte n = 0;
        foreach (var c in fight.List)
        {
            fight.RecalculateStats(c);
            var rec = fight.Record(c);
            n++;
            if (n > partySize)
            {
                rec[CombatRecord.NotParty] = 1;
                if (!fight.Encounter.NotParty.Contains(c))
                    fight.Encounter.NotParty.Add(c);
            }
            rec[CombatRecord.Facing] = t.QuadDir[(partyFacing & 0xFF) >> 1 & 3];
            if (c[FightRules.Hostile] == 1)
                rec[CombatRecord.Facing] = (byte)((rec[CombatRecord.Facing] + 4) % 8);
            if (fight.Dqk)
                InitRecordDqk(fight, c, rec); // FightPlacement.Dqk.cs
            int morale = c[CombatRules.Npc] & 0x7F;
            if (c[FightRules.Hostile] == 0 && rec[CombatRecord.NotParty] == 1 && (morale == 0 || morale > 0x66))
                c[CombatRules.Npc] = PodNotPartyMorale + 0x80;
            rec[CombatRecord.SotsbMayCast] = 1;
        }
    }

    /// <summary>
    /// PoD <c>tpov_0065:184c</c>: the teams counted (<c>tpov_00ec:2a17</c>); every slot's size 0 and the slot grid
    /// cleared; the party's rows (party in play + 1) ÷ 2; the monsters' rows (monsters in play + 2k − 1) ÷ 2k, k the
    /// number of sides in SETUPMON's mask (bits 0..3, at least 1); the team grids (<see cref="PodTeams"/>) for the party's
    /// facing. Then per creature in list order, slot k: its pointer, id and size (icon size AND 7); with a side mask a
    /// party-side creature takes the party's facing back and a hostile one the next side of the mask (a side counter
    /// 1, 2, 3, 0, …, facing = side × 2), and the grids are set up again when that facing is new; facing (+8, our +9)
    /// DS:092C[facing ÷ 2] (+ 4 mod 8 first for a hostile creature); the search <c>:1209</c> (SotSB's,
    /// <see cref="FindPlacement"/>). Placed: out of play → size 0, and a party member (not-party 0) whose status is not
    /// 8 leaves a body (the cell's ground, <c>tpov_0135:14a9</c>, saved; the cell 0x1F, PoR's body, not SotSB's two
    /// types); status 9 → out of play and size 0; the grid rebuilt; the next slot. Not placed: size 0; a not-party
    /// creature leaves the list (<c>tpov_0075:3770</c>(0, 1): the party's size byte is not lowered) and its slot is
    /// reused; a party member keeps its slot off the map. A key waiting is read and dropped on the way (<c>:194d</c>, the key
    /// poll PoD <c>root:6a2e</c>: nothing for the host to do). No random draws. The party's facing DS:A9F5 is put back at
    /// the end. With a side mask a new facing leaves the program's team variable 1 (original bug, fixed:
    /// <see cref="PodKeepPlacementTeamBug"/>). The program's side search never ends for a mask with only bits 4..7 set (SETUPMON gives such a mask
    /// only if a script does; original bug fixed, original-bugs.md "PoD side mask without a side"): here such a mask counts as 0.
    /// </summary>
    public static void PlaceAllPod(Fight fight, CombatMap map, FightStartArea area)
    {
        var t = map.Tables;
        bool dragon = fight.Dqk && area.PodSides == Fight.DqkFiveHeads;
        int heads = 0;
        if (dragon)
            BuildDragonDqk(map);
        FightRules.CountTeams(fight.List, fight.State);
        for (int k = 1; k <= CombatMap.MaxSlots; k++)
            map.SetSlotSize(k, 0);
        map.Rebuild();
        int sides = (area.PodSides & 0x0F) != 0 ? area.PodSides : 0;
        int saved = area.PartyFacing & 0xFF;
        // DKoK tpov_0051:18c2: the script's distance byte ($7EC1), 2 in a duel
        int dist = !fight.Dkk ? fight.Memory.PodGlobals[PodDistanceByte]
            : area.Duel ? 2 : (byte)EncounterHost.ReadCell(fight.Memory, DistanceCell);
        var teams = new TeamGrid[2] { new(), new() };
        teams[0].Rows = (fight.State.TeamCount[0] + 1) >> 1;
        int k2 = 2 * Math.Max(1, System.Numerics.BitOperations.PopCount((uint)(sides & 0x0F)));
        teams[1].Rows = (byte)((fight.State.TeamCount[1] + k2 - 1) / k2);
        int lastFacing = 0xFF;
        PodTeams(t, teams, saved, saved, dist, ref lastFacing);
        int side = 0;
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
            int facing = saved;
            if (sides != 0)
            {
                if (team == 0)
                    facing = saved;
                else
                {
                    do
                        side = (side + 1) & 3;
                    while ((sides >> side & 1) == 0);
                    facing = side << 1;
                }
                // the program's grid set-up runs its team loop on DS:821C, the creature's team: after a new facing it is
                // left 1, so the creature is searched in the monsters' grid (a party member too: original bug, fixed)
                if (PodTeams(t, teams, facing, saved, dist, ref lastFacing) && PodKeepPlacementTeamBug)
                    team = 1;
            }
            int f = facing;
            if (c[FightRules.Hostile] == 1)
                f = (f + 4) % 8;
            rec[CombatRecord.Facing] = fight.DqkFacing(c, t.QuadDir[f >> 1 & 3]);
            // DKoK tpov_0051:1aa4: in a duel only a creature in play is placed
            bool waits = fight.Dkk && area.Duel && c[FightRules.InPlay] == 0;
            if (dragon && c[FightRules.Hostile] == 1 ? PlaceHeadDqk(map, slot, heads++) : !waits && FindPlacement(map, slot, team, teams, area, FightProgram.Cotab))
            {
                if (c[FightRules.InPlay] == 0)
                {
                    map.SetSlotSize(slot, 0);
                    if (rec[CombatRecord.NotParty] == 0 && (fight.Dkk || c[FightRules.Status] != 8))
                    {
                        var (x, y) = map.SlotPosition(slot);
                        // a body off the arena (a creature of icon size 0 on a grid square past the arena) is not made,
                        // as SotSB's (docs/re/sotsb-party.md section 4c, original-bugs.md)
                        if (x is >= 0 and < CombatArena.Width && y is >= 0 and < CombatArena.Height)
                        {
                            map.Bodies.Add(new CombatMap.Body(c, x, y, fight.Dkk ? map.GroundDkk(x, y) : map.GroundPod(x, y)));
                            map.Arena[x, y] = fight.Dqk && c[FightRules.Status] == 7 ? (byte)0x1E : ArenaBuilder.Body;
                        }
                    }
                }
                if (c[FightRules.Status] == 9 && !fight.Dkk)
                {
                    c[FightRules.InPlay] = 0;
                    map.SetSlotSize(slot, 0);
                }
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
    /// PoD <c>tpov_0065:1687</c>(facing): the distance is the global byte 0x36, or 1 when that is 0 and
    /// <paramref name="facing"/> is not the party's own; when <paramref name="facing"/> differs from the last one set up:
    /// the party's grid direction facing ÷ 2; the other team's origin the party's (0, 0) plus the facing's step × the
    /// distance (low bytes), its direction ((facing + 4) mod 8) ÷ 2; both teams' four ring grids (ring 1: band 4) free
    /// where the row bands allow (squares already taken are free again).
    /// </summary>
    private static bool PodTeams(CombatTables t, TeamGrid[] teams, int facing, int saved, int dist, ref int lastFacing)
    {
        int d = dist == 0 && facing != saved ? 1 : dist;
        if (facing == lastFacing)
            return false;
        lastFacing = facing;
        teams[0].PlaceX = 0;
        teams[0].PlaceY = 0;
        teams[0].Dir = facing >> 1;
        teams[1].PlaceX = (sbyte)(byte)(CombatTables.DirDx[facing & 7] * d + teams[0].PlaceX);
        teams[1].PlaceY = (sbyte)(byte)(CombatTables.DirDy[facing & 7] * d + teams[0].PlaceY);
        teams[1].Dir = (facing + 4) % 8 >> 1;
        for (int team = 0; team <= 1; team++)
            for (int g = 0; g <= 3; g++)
            {
                int dir = g == 1 ? 4 : teams[team].Dir;
                for (int y = 0; y <= 5; y++)
                    for (int x = 0; x <= 10; x++)
                        teams[team].Free[g, y, x] = (byte)(t.RowBandLo(dir, y) > x || t.RowBandHi(dir, y) < x ? 0 : 1);
            }
        return true;
    }

    /// <summary>[Test seam] The program's placement team after a new side facing (see <see cref="PlaceAllPod"/>): a party
    /// member placed after a hostile creature turned the grids to a new side is searched in the monsters' grid (DS:821C
    /// left 1 by <c>tpov_0065:1687</c>'s loop). False (the game): the creature's own team, as the routine means
    /// (docs/re/original-bugs.md "PoD placement team"). The fight start oracle's test sets it to match the program.</summary>
    internal static bool PodKeepPlacementTeamBug
    {
        get => _podKeepPlacementTeamBug.Value;
        set => _podKeepPlacementTeamBug.Value = value;
    }

    // Per call flow, so that a test setting it doesn't change the tests running beside it.
    private static readonly AsyncLocal<bool> _podKeepPlacementTeamBug = new();

    /// <summary>The morale a friendly creature past the party gets at a PoD fight start (<see cref="InitRecordsPod"/>):
    /// Curse's and SotSB's encounter value of the morale cell $7EC6, where the program reads the party's size.</summary>
    public const byte PodNotPartyMorale = 100;
}
