using GoldBox.Core.Sound;
using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Cotab;

/// <summary>
/// Curse's sound from the player's START.EXE (docs/re/sound.md §6): PoR's PC-speaker / Tandy driver, found by the same
/// code (<see cref="PorSoundDriver"/>; in v1.3 its data starts at CS:011A of segment 0x0699), and the cue table found by
/// its shape in the data segment (DS:25AC in v1.3). Curse's sound unit around the driver differs (timer resident, no
/// auto-stop), so the sound carries <see cref="PcSoundCommandUnit.Cotab13"/>. Nothing from the program is in our code.
/// </summary>
public static class CotabSound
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

    /// <summary><c>audio/dos/pcsound.json</c> for <paramref name="sound"/>: the cue words go in the file itself (the
    /// module has no <c>rules/program.json</c> to read them from).</summary>
    public static PcSoundDocument Document(PorSound sound, int cueTable) =>
        PcSoundDocument.From(sound.Driver, cueTable, sound.CueWords, sound.Unit);
}
