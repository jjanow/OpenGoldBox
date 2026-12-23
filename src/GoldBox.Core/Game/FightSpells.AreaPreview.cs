using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Ours: what a spell would cover aimed at <paramref name="Centre"/>: its squares and who stands in them now
/// (<paramref name="Foes"/> on the other side from the caster, <paramref name="Friends"/> on his, himself included).</summary>
public sealed record SpellAreaPreview((int X, int Y) Centre, int Radius, IReadOnlySet<(int X, int Y)> Squares, int Foes, int Friends);

public sealed partial class FightSpells
{
    /// <summary>
    /// The radius in squares of an area spell as its cast will use it: the spell table's area byte 9 to 14 (AND 7), and for
    /// Fireball (47, the wand's 64, the delayed one) 2 outdoors, where its routine lists the targets again. 0: no area (one
    /// creature, a line or a cone, a square).
    /// </summary>
    public int AreaRadius(Fight fight, int spell)
    {
        int mode = Table[spell].Area & 0x0F;
        if (mode is < 9 or > 14)
            return 0;
        bool fireball = spell is 47 or 64 || Pod && spell == 0x73 || Dkk && spell == 108;
        if (!fireball)
            return mode & 7;
        bool outdoors = Pod ? fight.Memory.PodGlobals is not { Length: > 0x21 } g || g[0x21] == 0
            : fight.Memory.Read(Cotab ? CotabFireballRangeCell : FireballRangeCell) == 0;
        return outdoors ? 2 : mode & 7;
    }

    /// <summary>
    /// The area of <paramref name="spell"/> aimed at <paramref name="at"/>: the games' own area search round the square (walls
    /// stop it), without a trace in the map's target list and without a die. Null for a spell without an area.
    /// </summary>
    public SpellAreaPreview? PreviewArea(Fight fight, EclCharacter caster, int spell, (int X, int Y) at)
    {
        int radius = AreaRadius(fight, spell);
        if (radius == 0 || fight.Geometry is not CombatMap map || !CombatArena.InArena(at.X, at.Y))
            return null;
        var (squares, caught) = map.PreviewAround(at.X, at.Y, radius);
        byte side = caster[FightRules.Hostile];
        int foes = caught.Count(c => c[FightRules.Hostile] != side);
        return new(at, radius, squares, foes, caught.Count - foes);
    }
}

public sealed partial class CombatMap
{
    /// <summary>The squares and creatures the area search finds round (x, y) (<see cref="Around"/>), the target list and its
    /// count left as they were (the programs read the last list again in places).</summary>
    public (IReadOnlySet<(int X, int Y)> Squares, IReadOnlyList<EclCharacter> Creatures) PreviewAround(int x, int y, int radius)
    {
        var (list, count) = ((Target[])_targets.Clone(), TargetCount);
        var creatures = Around(x, y, radius);
        list.CopyTo(_targets, 0);
        TargetCount = count;
        var squares = new HashSet<(int X, int Y)>();
        for (int gx = x - radius; gx <= x + radius; gx++)
            for (int gy = y - radius; gy <= y + radius; gy++)
            {
                if (!CombatArena.InArena(gx, gy))
                    continue;
                int tx = gx, ty = gy, range = radius;
                if (Pod ? PodSightWalk(x, y, ref tx, ref ty, ref range) : WalkLine(x, y, ref tx, ref ty, ref range))
                    squares.Add((gx, gy));
            }
        return (squares, creatures);
    }
}
