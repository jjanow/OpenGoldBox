using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Cok;

/// <summary>
/// CoK's DOS art (step 4 G5, s218; docs/re/survey-cok.md section 4 "Art (s218)"): every picture family is PoR's DOS EGA
/// format, so <see cref="DaxImport.Art"/> writes them as SotSB's import does (<c>art/dos/&lt;container&gt;/&lt;digit&gt;/&lt;id&gt;</c>,
/// WALLDEF as data). Ids that repeat across disks (8X8D 11 and 23, PIC, CPIC, SPRIT, HEAD, BODY, WALLDEF 23) are kept
/// apart by the file's digit in the path (the profile's banked <c>tile</c>, <c>picture</c>, <c>sprite</c>, <c>wallset</c>).
/// </summary>
public static class CokArtImport
{
    /// <summary>
    /// DAX files left out of the art: <c>TILES</c> (byte-identical to Curse's <c>TILES</c>, no program use: a dead
    /// leftover) and the sound files <c>MIDI</c> / <c>SOUND</c> (survey-cok.md section 4.1, another part of G5).
    /// </summary>
    public static readonly IReadOnlySet<string> Skipped = new HashSet<string>(StringComparer.Ordinal) { "TILES", "MIDI", "SOUND" };

    /// <summary>Writes <c>art/dos/</c> and notes the skipped files in the report.</summary>
    internal static void Run(DaxImport im)
    {
        im.Art(Skipped);
        if (im.Game.Find("TILES.DAX") is not null)
            im.Report.Notes.Add("TILES.DAX not imported: Curse's TILES byte for byte, the program never opens it (a dead leftover)");
    }
}
