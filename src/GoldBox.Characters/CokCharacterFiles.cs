using GoldBox.Data.Module.Cok;

namespace GoldBox.Characters;

/// <summary>
/// Where Champions of Krynn keeps characters (docs/re/cok-save.md): a save game's <c>CHRDATxn.SAV</c> and the roster's
/// <c>NAME.WHO</c>, each with <c>.STF</c> (63-byte items) and <c>.SFX</c> (effects); absent side files mean none. Silver
/// Blades uses the same names and a save game of the same size, so the record's own size tells the two apart.
/// </summary>
public static class CokCharacterFiles
{
    public static NativeCharacter Read(string recordPath)
    {
        var (rec, stf, sfx) = PodCharacterFiles.ReadSotsbFiles(recordPath);
        if (rec.Length != CokCharacterCodec.RecordSize)
            throw new FormatException($"{recordPath}: a CoK record is {CokCharacterCodec.RecordSize} bytes, not {rec.Length}");
        return new NativeCharacter(rec, PodCharacterFiles.Split(stf, PorCharacterCodec.ItemSize),
            PodCharacterFiles.Split(sfx, PorCharacterCodec.EffectSize));
    }

    /// <summary>The members' file stems a save game stores (<c>CHRDATxn</c>), in party order.</summary>
    public static IReadOnlyList<string> PartyStems(byte[] save) => new CokSaveGame(save).PartyFileStems;

    /// <summary>The record files of a save game's party that are there, in party order (Silver Blades' save has the same
    /// size and name slots, so they may be either game's).</summary>
    public static List<string> MemberFiles(string savgamPath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(savgamPath))!;
        return [.. PartyStems(File.ReadAllBytes(savgamPath))
            .Select(s => PorCharacterFiles.Find(dir, s + CokSaveGame.RecordExtension)).OfType<string>()];
    }
}
