using GoldBox.Core.Ecl;
using GoldBox.Data.Dqk;

namespace GoldBox.Core.Tests.Support;

/// <summary>The player's Dark Queen of Krynn folder (<c>GOLDBOX_DQK_DIR</c>: DQK.EXE and DISK1-DISK3).</summary>
public static class DqkData
{
    public const string EnvVar = "GOLDBOX_DQK_DIR";
    public const string SkipReason = "needs the player's Dark Queen of Krynn files: set " + EnvVar;

    public static string? Dir { get; } =
        Environment.GetEnvironmentVariable(EnvVar) is { Length: > 0 } d && DqkFiles.IsGame(d) ? d : null;

    /// <summary>The older English release, v1.0 (<c>GOLDBOX_DQK10_DIR</c>): what the script repairs are for.</summary>
    public const string EnvVar10 = "GOLDBOX_DQK10_DIR";

    public static string? Dir10 { get; } =
        Environment.GetEnvironmentVariable(EnvVar10) is { Length: > 0 } d && DqkFiles.IsGame(d) ? d : null;

    /// <summary>The German release (<c>GOLDBOX_DQKDE_DIR</c>).</summary>
    public const string EnvVarDe = "GOLDBOX_DQKDE_DIR";

    public static string? DirDe { get; } =
        Environment.GetEnvironmentVariable(EnvVarDe) is { Length: > 0 } d && DqkFiles.IsGame(d) ? d : null;

    public static DqkFiles Open() => new(Dir ?? throw new InvalidOperationException(SkipReason));

    /// <summary>The shipped quick-start game as VM state, or false when the folder has no SAVGAMA.QSV.</summary>
    public static bool ApplyShippedSave(EclMemory m, DqkFiles files)
    {
        if (files.Read("SAVGAMA.QSV") is not { } data)
            return false;
        var s = DqkSave.Read(data);
        s.GlobalBytes.CopyTo(m.PodGlobals);
        m.Position.X = s.Position[0];
        m.Position.Y = s.Position[1];
        m.Position.Facing = s.Position[2];
        m.Position.WallAhead = s.Position[3];
        m.Position.EventByte = s.Position[4];
        m.PreviousGameMode = (byte)s.PreviousMode;
        m.GameMode = (byte)s.Mode;
        m.PodWallSet = s.WallSet;
        var party = new EclParty();
        party.Members.AddRange(s.Members);
        party.CurrentIndex = 0;
        m.Party = party;
        return true;
    }
}

/// <summary>A fact that needs the Dark Queen files (<see cref="DqkData"/>); skipped without them.</summary>
public sealed class DqkFactAttribute : FactAttribute
{
    public DqkFactAttribute()
    {
        if (DqkData.Dir is null)
            Skip = DqkData.SkipReason;
    }
}

/// <summary>A fact that needs v1.0 of the Dark Queen (<see cref="DqkData.Dir10"/>); skipped without it.</summary>
public sealed class Dqk10FactAttribute : FactAttribute
{
    public Dqk10FactAttribute()
    {
        if (DqkData.Dir10 is null)
            Skip = "needs The Dark Queen of Krynn v1.0: set " + DqkData.EnvVar10;
    }
}

/// <summary>A fact that needs the German Dark Queen beside v1.1 (<see cref="DqkData.DirDe"/>); skipped without them.</summary>
public sealed class DqkDeFactAttribute : FactAttribute
{
    public DqkDeFactAttribute()
    {
        if (DqkData.DirDe is null || DqkData.Dir is null)
            Skip = "needs The Dark Queen of Krynn's German release: set " + DqkData.EnvVarDe;
    }
}
