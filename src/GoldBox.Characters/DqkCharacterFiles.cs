using GoldBox.Core.Ecl;
using GoldBox.Data.Dqk;

namespace GoldBox.Characters;

/// <summary>The Dark Queen of Krynn's characters: a saved game (<c>SAVGAMx.QSV</c>) holds its party itself.</summary>
public static class DqkCharacterFiles
{
    public static List<NativeCharacter> ReadSaveGameParty(string path)
    {
        try
        {
            return [.. DqkSave.Read(File.ReadAllBytes(path)).Members.Select(Native)];
        }
        catch (InvalidDataException e)
        {
            throw new FormatException($"{path}: {e.Message}", e);
        }
    }

    public static NativeCharacter Native(EclCharacter c) => new([.. c.Record], [.. c.Items], [.. c.Effects]);

    /// <summary>A character as the engine's party member.</summary>
    public static EclCharacter Member(NativeCharacter native)
    {
        if (native.Record.Length != DqkRecord.Size)
            throw new FormatException($"a Dark Queen record is {DqkRecord.Size} bytes, this one {native.Record.Length}");
        var c = new EclCharacter([.. native.Record], DqkRecord.Size, CreatureLayout.Dqk);
        c.Items.AddRange(native.Items);
        c.Effects.AddRange(native.Effects);
        return c;
    }

    /// <summary>Dark Queen's import of a Death Knights character (<see cref="GoldBox.Core.Game.DqkDkkImport"/>), then the recalculations
    /// when given (null: the record keeps the import's bytes).</summary>
    public static NativeCharacter FromDkk(NativeCharacter dkk, Action<EclCharacter>? recalculate = null)
    {
        if (dkk.Record.Length != DkkRecord.Size)
            throw new FormatException($"a joined Death Knights record is {DkkRecord.Size} bytes, this one {dkk.Record.Length}");
        var c = Core.Game.DqkDkkImport.Import(dkk.Record, dkk.Items, dkk.Effects);
        // the list's count, which the program sets after the import (0x0A7C2)
        c.Record[0xC9] = (byte)c.Items.Count;
        recalculate?.Invoke(c);
        return Native(c);
    }
}
