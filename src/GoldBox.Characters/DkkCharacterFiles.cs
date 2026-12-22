using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Dkk;

namespace GoldBox.Characters;

/// <summary>
/// Where Death Knights of Krynn keeps characters (docs/re/dkk-save.md section 2): a save game's <c>CHRDATxn.GAM</c> and the roster's
/// <c>NAME.PC</c>, each with <c>.WIZ</c> (the caster part), <c>.JNK</c> (items) and <c>.EFF</c> (effects); absent side files mean
/// none. The record is 216 bytes on disk, 436 joined. Pools of Darkness' roster has the same <c>.PC</c>, its save the same
/// <c>.PTY</c>: the sizes tell them apart. Written by <see cref="DkkSaveGame.MemberFiles"/>.
/// </summary>
public static class DkkCharacterFiles
{
    public static NativeCharacter Read(string recordPath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(recordPath))!;
        var stem = Path.GetFileNameWithoutExtension(recordPath);
        byte[]? Side(string extension) => PorCharacterFiles.Find(dir, stem + extension) is { } p ? File.ReadAllBytes(p) : null;
        return new NativeCharacter(DkkRecord.Join(File.ReadAllBytes(recordPath), Side(DkkSaveGame.CasterExtension)),
            PodCharacterFiles.Split(Side(DkkSaveGame.ItemExtension), PorCharacterCodec.ItemSize),
            PodCharacterFiles.Split(Side(DkkSaveGame.EffectExtension), PorCharacterCodec.EffectSize));
    }

    /// <summary>The party of a save game (<c>SAVGAMx.PTY</c>), in party order; a member without a record file is skipped.</summary>
    public static List<NativeCharacter> ReadSaveGameParty(string ptyPath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(ptyPath))!;
        return [.. DkkSaveGame.Open(ptyPath).PartyFileStems
            .Select(s => PorCharacterFiles.Find(dir, s + DkkSaveGame.RecordExtension)).OfType<string>().Select(Read)];
    }

    /// <summary>The import's recalculations with a kit's tables, or null when it has none.</summary>
    public static Action<EclCharacter>? RecalculationsOf(FightKit? kit) =>
        kit?.CokRecalc is { } recalc ? DkkCokImport.Recalculations(recalc) : null;

    /// <summary>
    /// The character manager's Champions -> Death Knights move: the program's import (<see cref="DkkCokImport"/>), then the
    /// recalculations when given (null: the record keeps the import's bytes).
    /// </summary>
    public static NativeCharacter FromCok(NativeCharacter cok, Action<EclCharacter>? recalculate = null)
    {
        if (cok.Record.Length != CokCharacterCodec.RecordSize)
            throw new FormatException($"a CoK record is {CokCharacterCodec.RecordSize} bytes, this one {cok.Record.Length}");
        var c = DkkCokImport.Import(cok.Record, [.. cok.Items.SelectMany(i => i)], [.. cok.Effects.SelectMany(e => e)], recalculate);
        return new NativeCharacter([.. c.Record], [.. c.Items], [.. c.Effects]);
    }
}
