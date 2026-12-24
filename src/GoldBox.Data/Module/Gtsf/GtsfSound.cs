using GoldBox.Core.Sound;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Gtsf;

/// <summary>
/// Gateway DOS v1.2's sound in a module (docs/re/sound.md section 17): MUSIC.DAX (block 0 the music driver, block 1 the song) and
/// ZOUNDS.DAX's samples as <c>audio/dos/podSound.json</c> with its files, each effect with the rate the program plays it at.
/// </summary>
public static class GtsfSound
{
    /// <summary>The words DS:1794 + 2 x effect.</summary>
    private const int RateTable = 0x1794;

    internal static void Write(DaxImport im, Func<int, byte[]> data)
    {
        foreach (var name in (string[])["MUSIC.DAX", "ZOUNDS.DAX"])
            if (im.Game.Find(name) is not null)
                im.Read.Add(name);
        string Output(string rel)
        {
            var path = im.Out(rel);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            return path;
        }
        var result = new PodProgramImportResult();
        PodSound.Import(im.Game.Root, im.OutDir, result, Output,
            block => block is >= 2 and <= 12 && data(RateTable + 2 * block) is { Length: >= 2 } w ? w[0] | w[1] << 8 : null);
        im.Report.Notes.AddRange(result.Notes);
        im.Report.Sound = result.Notes.Count == 0;
    }

    /// <summary>Song <paramref name="song"/> of an imported module; null without it.</summary>
    public static SotsbMusicImage? Song(string moduleDir, int song) => Quiet(() => PodMusic.FromModule(moduleDir, song));

    /// <summary>ZOUNDS.DAX block <paramref name="block"/> and its rate; null without it. A header in the sample is not played (the
    /// program plays it as a click: docs/re/original-bugs.md, as in Pools of Darkness).</summary>
    public static (float[] Samples, int Rate)? Sample(string moduleDir, int block) =>
        Quiet<(float[], int)?>(() => PodMusic.BlockFromModule(moduleDir, block) is { } s ? (s.Effect.ToFloat(), s.Rate ?? PodEffect.Rate) : null);

    private static T? Quiet<T>(Func<T?> read)
    {
        try
        {
            return read();
        }
        catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or Dax.DaxFormatException
                                      or System.Text.Json.JsonException)
        {
            return default; // a damaged file: silence
        }
    }
}
