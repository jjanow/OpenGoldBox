using GoldBox.Core.Game;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Cok;

public static partial class CokFight
{
    /// <summary>
    /// CoK's Constitution class table DS:3903 (8 bytes by class, knight last; <see cref="CokAbilities.ClassLevelsDs"/>),
    /// the table <c>tpov_00db:1743</c>'s Constitution branch reads: from the program's data segment when there is one,
    /// else from <c>rules/levelStats.json</c>'s <c>classLevels</c> under <c>cok-1.2</c> at DS:3903. Null otherwise
    /// (a module without it): that branch then does nothing (rule (b)).
    /// </summary>
    public static byte[]? ClassLevels(PorRulesSet rules, byte[]? programDs)
    {
        if (programDs is not null)
            return CokAbilities.ClassLevels(programDs);
        return rules.LevelStats is { ClassLevels: { } t } stats && stats.Profile == PorRulesProfiles.Cok12.Name
            && t.DsOffset == CokAbilities.ClassLevelsDs && t.Levels.Length == CokAbilities.ClassLevelsLength
            && t.Levels.All(v => v is >= 0 and <= 255)
            ? [.. t.Levels.Select(v => (byte)v)] : null;
    }
}
