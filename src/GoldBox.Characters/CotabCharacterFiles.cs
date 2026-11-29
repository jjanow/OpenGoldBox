using System.Text;

namespace GoldBox.Characters;

/// <summary>
/// Where Curse keeps characters (docs/re/cotab-character-format.md "Files"): a save game's <c>CHRDATxn.SAV</c> with
/// <c>.SWG</c> (items) and <c>.FX</c> (effects), the roster's <c>NAME.GUY</c> with the same two (no list file: the Add
/// menu scans the save folder). Absent side files mean none.
/// </summary>
public static class CotabCharacterFiles
{
    public const int SaveGameSize = 13149, OffPartySize = 12820, OffNames = 12821;

    public static NativeCharacter Read(string recordPath) => PorCharacterFiles.Read(recordPath, "swg", "fx");

    /// <summary>Writes STEM.SAV (or NAME.GUY) and the side files; refuses to overwrite.</summary>
    public static List<string> Write(NativeCharacter c, string dir, string stem, string recordExtension = "SAV") =>
        PorCharacterFiles.Write(c, dir, stem, recordExtension, "SWG", "FX");

    /// <summary>The party of an original Curse save game (<c>SAVGAMx.DAT</c>, the CHRDAT files beside it).</summary>
    public static List<NativeCharacter> ReadSaveGameParty(string savgamPath)
    {
        var b = File.ReadAllBytes(savgamPath);
        if (b.Length != SaveGameSize)
            throw new FormatException($"{savgamPath}: a Curse save game is {SaveGameSize} bytes");
        var dir = Path.GetDirectoryName(Path.GetFullPath(savgamPath))!;
        var list = new List<NativeCharacter>();
        for (int i = 0; i < Math.Min((int)b[OffPartySize], 8); i++)
        {
            int p = OffNames + 41 * i;
            var stem = Encoding.ASCII.GetString(b, p + 1, Math.Min((int)b[p], 40));
            if (PorCharacterFiles.Find(dir, stem + ".sav") is { } sav)
                list.Add(Read(sav));
        }
        return list;
    }

    /// <summary>The roster file name of a character (root:61ea: space and <c>. * , ? / \ : ; |</c> removed, eight
    /// characters kept, upper case; as gbchar_cotab.py reads it).</summary>
    public static string Stem(string name)
    {
        var s = new string([.. name.Where(ch => !" .*,?/\\:;|".Contains(ch))]);
        return (s.Length > 8 ? s[..8] : s).ToUpperInvariant();
    }
}
