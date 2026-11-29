using System.Text;
using GoldBox.Data.Module.Por;

namespace GoldBox.Characters;

/// <summary>
/// Where PoR Amiga v1.0 keeps characters (docs/re/save-format.md "Amiga"): a save game's <c>CHRDATxn.sav</c> with
/// <c>.itm</c> (65-byte records) / <c>.spc</c> (10-byte records), the party menu's roster <c>NAME.cha</c> with the same
/// two, listed one name a line in <c>charlist.txt</c> (hunk 16 +0x0 reads it with fscanf "%s", +0x136 writes "%s\n").
/// All on the save disk (<c>poolsave:</c>); the Save writes lower-case extensions and no empty item or effect file
/// (hunk 16 +0x49C).
/// </summary>
public static class PorAmigaCharacterFiles
{
    /// <summary>An Amiga <c>savgamX.dat</c>: 13,141 bytes, party size at 12812, eight 41-byte stems (C strings) at 12813.</summary>
    public const int SaveGameSize = 13141, PartySizeAt = 12812, StemsAt = 12813, StemSize = 41;

    public static NativeCharacter Read(string recordPath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(recordPath))!;
        var stem = Path.GetFileNameWithoutExtension(recordPath);
        return new NativeCharacter(File.ReadAllBytes(recordPath),
            PorCharacterFiles.Records(PorCharacterFiles.Find(dir, $"{stem}.itm"), PorAmigaLayout.ItemSize),
            PorCharacterFiles.Records(PorCharacterFiles.Find(dir, $"{stem}.spc"), PorAmigaLayout.EffectSize));
    }

    /// <summary>The roster file stem the Amiga's Save gives the character: its stored name (bytes as Latin-1).</summary>
    public static string RosterStem(NativeCharacter c) => PorAmigaLayout.RosterStem(c.Record);

    /// <summary>The member file stems an Amiga save game stores, in party order (C strings, party size at 12812).</summary>
    public static List<string> PartyStems(byte[] b)
    {
        var list = new List<string>();
        for (int i = 0; i < Math.Min((int)b[PartySizeAt], 8); i++)
        {
            int o = StemsAt + StemSize * i, n = 0;
            while (n < StemSize && b[o + n] != 0)
                n++;
            list.Add(Encoding.Latin1.GetString(b, o, n));
        }
        return list;
    }

    /// <summary>The party of an Amiga save game, in party order (the stems' files next to it).</summary>
    public static List<NativeCharacter> ReadSaveGameParty(string savgamPath)
    {
        var b = File.ReadAllBytes(savgamPath);
        if (b.Length != SaveGameSize)
            throw new FormatException($"{savgamPath}: an Amiga save game is {SaveGameSize} bytes, this one {b.Length}");
        var dir = Path.GetDirectoryName(Path.GetFullPath(savgamPath))!;
        return [.. PartyStems(b).Select(stem => PorCharacterFiles.Find(dir, stem + ".sav")).OfType<string>().Select(Read)];
    }

    /// <summary>The icon pair bytes of the Amiga program in <paramref name="dir"/> (<c>program</c>, any case).</summary>
    public static byte[] IconPairs(string dir)
    {
        var p = PorCharacterFiles.Find(dir, "program") ?? throw new FileNotFoundException($"{dir}: no Amiga 'program'");
        return PorAmigaArt.IconPairs(File.ReadAllBytes(p))
            ?? throw new FormatException($"{p}: not Pool of Radiance Amiga v1.0 (no icon pair bytes)");
    }
}
