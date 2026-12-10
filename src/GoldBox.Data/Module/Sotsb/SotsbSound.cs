using GoldBox.Core.Sound;
using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// Secret of the Silver Blades' sound effects from the player's START.EXE (docs/re/sound.md §9): PoR's PC-speaker /
/// Tandy driver with SotSB's own tunes, found by the same code (<see cref="PorSoundDriver"/>; in v1.3 its data starts
/// at CS:0118 of segment 0x07E4), and the cue table found by its shape in the data segment (DS:19C4 in v1.3). The sound
/// unit around the driver is Curse's (timer resident, no auto-stop), so the sound carries
/// <see cref="PcSoundCommandUnit.Cotab13"/>. The title music in <c>SOUND.DAX</c> (its own driver) is not read here.
/// Nothing from the program is in our code.
/// </summary>
public static class SotsbSound
{
    /// <summary>The driver, the cue table's data-segment offset and its words, or null when either is missing.</summary>
    public static (PorSound Sound, int CueTable)? FromProgram(byte[] startExe)
    {
        var (image, cs, ip) = PorProgram.LoadImage(startExe);
        if (PorSoundDriver.Read(image) is not { } driver || PorProgram.FindDataSegment(image, cs, ip) is not { } ds)
            return null;
        var dseg = image.AsSpan(ds);
        if (PorSoundDriver.CueTable(dseg) is not { } at || PorSound.CueWordsAt(dseg, at) is not { } words)
            return null;
        return (new PorSound(driver, words, PcSoundCommandUnit.Cotab13), at);
    }

    /// <summary><c>audio/dos/pcsound.json</c> for <paramref name="sound"/>, with the cue words in the file itself.</summary>
    public static PcSoundDocument Document(PorSound sound, int cueTable) =>
        PcSoundDocument.From(sound.Driver, cueTable, sound.CueWords, sound.Unit);

    /// <summary>
    /// The importer's step: reads START.EXE from <paramref name="gameDir"/> and writes <c>audio/dos/pcsound.json</c>
    /// under <paramref name="moduleDir"/>. Returns a note for the import report when nothing was written, else null.
    /// </summary>
    public static string? Write(string gameDir, string moduleDir)
    {
        var exe = Directory.EnumerateFiles(gameDir)
            .FirstOrDefault(f => Path.GetFileName(f).Equals("START.EXE", StringComparison.OrdinalIgnoreCase));
        if (exe is null)
            return "START.EXE not found: audio/dos/pcsound.json not written";
        if (FromProgram(File.ReadAllBytes(exe)) is not var (sound, cueTable))
            return "the sound driver or its cue table was not found in START.EXE: audio/dos/pcsound.json not written";
        var path = Path.Combine(moduleDir, PcSoundDocument.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ModuleJson.Write(path, Document(sound, cueTable));
        return null;
    }
}
