using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades' rules on the combat map (docs/re/sotsb-party.md §4b "Moves"): every caller of the probe
/// reads the square scan <c>tpov_018b:0c80</c> (<see cref="ScanSotsb"/>), with SotSB's square types: 0x1D a Stinking
/// Cloud, 0x1B a Cloudkill, 0x1A the third cloud list's cell, and two body types 0x1C / 0x1E where Curse has 0x1F.
/// Taken when <see cref="Sotsb"/> is set (<see cref="FightKit.Create"/> sets it for a SotSB kit).
/// </summary>
public sealed partial class CombatMap
{
    /// <summary>SotSB's map rules (see the type's summary).</summary>
    public bool Sotsb { get; init; }

    /// <summary>Gateway to the Savage Frontier: Curse's routines (its flag is set too) with Gateway's differences.</summary>
    public bool Gtsf { get; init; }

    /// <summary>SotSB's body types (<c>tpov_018b:0deb</c>): 0x1C for a petrified creature (status 7), else 0x1E.</summary>
    public const byte SotsbBodyPetrified = 0x1C, SotsbBody = 0x1E;

    /// <summary>A body's ground: PoR's and Curse's 0x1F (<see cref="ArenaBuilder.Body"/>); SotSB's 0x1E or 0x1C (its cure
    /// target test <c>tpov_00c9:1b5d</c> takes both).</summary>
    public static bool IsBodyGround(int ground, bool sotsb) =>
        sotsb ? ground is SotsbBody or SotsbBodyPetrified : ground == ArenaBuilder.Body;

    /// <summary>The body type <c>tpov_018b:0deb</c> writes for <paramref name="c"/>: 0x1C when its status (+0x1A6) is 7
    /// (petrified), else 0x1E.</summary>
    public static byte SotsbBodyType(EclCharacter c) =>
        c[FightRules.Status] == (byte)CreatureStatus.Petrified ? SotsbBodyPetrified : SotsbBody;

    /// <summary>
    /// <see cref="ScanSotsb"/> with four separate out bytes, as the step test <c>tpov_0090:06bb</c>, the menu's Move
    /// <c>tpov_0089:1194</c>, the placement <c>tpov_018b:10fa</c> and the terrain check <c>tpov_0145:0c52</c> call it:
    /// in Curse's probe's shape, <see cref="CotabProbe.Has1E"/> for a Stinking Cloud square (0x1D) and
    /// <see cref="CotabProbe.Has1C"/> for a Cloudkill square (0x1B).
    /// </summary>
    public CotabProbe ProbeSotsb(EclCharacter c, int dir)
    {
        byte slot = 0, terrain = 0, stinking = 0, cloudkill = 0;
        ScanSotsb(c, dir, ref slot, ref terrain, ref stinking, ref cloudkill);
        return new CotabProbe(slot, terrain, stinking != 0, cloudkill != 0);
    }

    /// <summary>
    /// <c>tpov_018b:10fa</c>(creature, x, y, moving) in a fight (Curse's <c>tpov_0121:115a</c>, PoR's 0x317E1): the slot
    /// gets the icon size +0xE7 AND 0x7F and the square; the scan on its own cells (<see cref="ProbeSotsb"/>, the
    /// centre): another creature, terrain 0 or a cost of 0xFF → size 0 and false. Else true; when
    /// <paramref name="moving"/> and a party member (combat +0x13 = 0), its own body entries are emptied (the last one's
    /// terrain, unless a body type 0x1E / 0x1C, is the terrain to put back) and the square gets that terrain back unless
    /// another body lies there; then the grid is rebuilt.
    /// </summary>
    private bool TryPlaceSotsb(EclCharacter c, int x, int y, bool moving, FightState fight)
    {
        int slot = Slot(c);
        _size[slot] = (byte)(c[FightRules.Size] & 0x7F);
        _x[slot] = (byte)x;
        _y[slot] = (byte)y;
        var p = ProbeSotsb(c, CombatTables.Center);
        byte t = (byte)p.Terrain;
        if (p.Slot != 0 || t == 0 || Tables.Cost(t) == 0xFF)
        {
            _size[slot] = 0;
            return false;
        }
        if (moving && fight.Record(c)[CombatRecord.NotParty] == 0)
        {
            for (int i = 0; i < Bodies.Count; i++)
                if (Bodies[i] is { } b && ReferenceEquals(b.Creature, c))
                {
                    if (b.Terrain is not (SotsbBody or SotsbBodyPetrified))
                        t = b.Terrain;
                    Bodies[i] = null;
                }
            bool found = Bodies.Any(b => b is not null && b.X == (byte)x && b.Y == (byte)y);
            if (!found && CombatArena.InArena(x, y))
                Arena[x, y] = t;
        }
        Rebuild();
        return true;
    }
}
