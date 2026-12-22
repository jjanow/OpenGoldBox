using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The party tools on a Champions of Krynn game (docs/party-tools.md section 6d): each tool repeats CoK v1.2's own
/// routine. LEVEL UP is its training <c>tpov_00a4:4d9e</c> (<see cref="CokTraining"/>), FIX STATS its class
/// recalculation <c>tpov_00f7:0433</c>, ENCAMP-FIX its heal <c>tpov_00db:21ea</c>
/// (<see cref="EffectHandlers.CokRestoreHitPoints"/>), and after each tool the stat recalculation
/// <c>tpov_00e6:0d20</c> runs (<see cref="CokRecalc"/>). There is no FIX DRAIN: CoK's Restoration (spell 56) is an empty
/// routine, and only the training was found to give drained levels back. RACE HACK, INVENTORY COPY and AUTO-AMMO go through
/// <see cref="PartyTools"/> with CoK's codes. GBC leaves CoK's spells per day as the program has them, so nothing is
/// added to the program's rules.
/// </summary>
public static class CokPartyTools
{
    /// <summary>The hall byte that trains every class (each class bit of DS:38F2 set).</summary>
    public const byte EveryHall = 0xFF;

    /// <summary>GBC's highest plus AUTO-AMMO tops up on CoK (its <c>Configuration.txt</c>: 0).</summary>
    public const int AutoAmmoMaxPlus = 0;

    private const int Xp = 0x116, Levels = 0xF9;

    /// <summary>
    /// The last level experience row <paramref name="row"/> holds a threshold for: the level before the first cell from
    /// level 2 on that is not above 0 (−1 in v1.2). The row's 99 bytes go on past it with other data, some of it above
    /// 0, which the tool must not read as thresholds.
    /// </summary>
    public static int LastLevel(CokTraining tr, int row)
    {
        int level = 2;
        while (level < CokTraining.XpRowStride / 4 && tr.Need(row, level) > 0)
            level++;
        return level - 1;
    }

    /// <summary>
    /// The class bits <see cref="CokTraining.Begin"/> lets rise in a hall of every class: the character is okay (0x188
    /// = 0), the next threshold of the class's row (by deity, robe or knightly order) is reached, the kender's limit does
    /// not stop it, less any class at <see cref="LastLevel"/> or above (an edited record). 0: none. The experience cut
    /// Begin writes is undone, so the check changes nothing.
    /// </summary>
    public static byte Trainable(EclCharacter c, CokTraining tr)
    {
        var r = c.Record;
        var xp = r.AsSpan(Xp, 4).ToArray();
        var plan = tr.Begin(c, EveryHall, creating: false);
        xp.CopyTo(r, Xp);
        if (!plan.Trains)
            return 0;
        byte mask = plan.Trained;
        for (int k = 0; k < 8; k++)
            if ((sbyte)r[Levels + k] > 0 && CokTraining.ExperienceRow(r, k) is { } row && (sbyte)r[Levels + k] >= LastLevel(tr, row))
                mask &= (byte)~tr.Bit(k); // its next threshold would be read past the row's end
        return mask;
    }

    /// <summary>The classes that would rise and the level each becomes.</summary>
    public static IReadOnlyList<(int Class, int Level)> CanRise(EclCharacter c, CokTraining tr) =>
        Trainable(c, tr) is var mask and not 0 ? [.. tr.Lines(c.Record, mask)] : [];

    /// <summary>
    /// LEVEL UP ANYWHERE on CoK: while some class can rise (<see cref="Trainable"/>), <see cref="CokTraining.LevelUp"/>
    /// (levels + 1, a drained level paid back, the class recalculation, the hit points) and, when it offers a spell (the
    /// mage level rose, or a ranger above 8), CoK's learn list: <paramref name="learn"/> picks one of
    /// <see cref="CokTraining.Learnable"/>, asked only when the list has spells. Unlike the hall, the experience cut is
    /// not applied, so several levels come at once and no experience is lost. CoK's hall has no fee.
    /// <paramref name="random"/>(n) gives 0..n−1. Returns the trainings done.
    /// </summary>
    public static int LevelUp(EclCharacter c, CokTraining tr, CokRecalc recalc, Func<int, int> random,
        Func<IReadOnlyList<int>, int> learn)
    {
        // tpov_00db:1216(sides, count): the sum of count dice of the given sides
        int Roll(int sides, int count)
        {
            int sum = 0;
            for (int k = 0; k < count; k++)
                sum += random(Math.Max(sides, 1)) + 1;
            return sum;
        }
        int n = 0;
        while (n < 40 && Trainable(c, tr) is var mask and not 0)
        {
            if (n == 0)
                recalc.Stat(c); // the equipment slots the class recalculation reads
            if (tr.LevelUp(c, mask, creating: false, Roll) && tr.Learnable(c.Record) is { Count: > 0 } list)
                CokTraining.Learn(c, learn(list));
            n++;
        }
        if (n > 0)
            Recalculate(c, recalc);
        return n;
    }

    /// <summary>
    /// FIX STATS, and the pass after a tool: the program's load pair, the stat recalculation <c>tpov_00e6:0d20</c> and
    /// the class recalculation <c>tpov_00f7:0433</c> (THAC0 base, attacks, spell slots, saves, thief skills, usability;
    /// it unreadies what no class may use), then the stat pass again: the THAC0 in use (0x18C) is made there from the
    /// base (0x59) the class pass wrote, and the program would take it at its next stat pass (a fight's start).
    /// </summary>
    public static void Recalculate(EclCharacter c, CokRecalc recalc)
    {
        recalc.Load(c);
        recalc.Stat(c);
    }
}
