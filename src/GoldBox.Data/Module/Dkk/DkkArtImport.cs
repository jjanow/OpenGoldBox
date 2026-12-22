using GoldBox.Data.Dkk;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Dkk;

/// <summary>
/// Death Knights' DOS art and view tables (docs/re/dkk-view3d.md): every picture block is PoR's DOS EGA format, so
/// <see cref="DaxImport.Art"/> writes them all (<c>art/dos/&lt;container&gt;/&lt;digit&gt;/&lt;id&gt;</c>, WALLDEF and the font as data),
/// and <c>rules/view.json</c> holds the 3D view's program tables. MUSIC and ITEM0 are no art for any game.
/// </summary>
public static class DkkArtImport
{
    /// <summary>SOUND.DAX, a dead leftover the program never opens, and the casters' records MON1-3WIZ (no pictures).</summary>
    public static readonly IReadOnlySet<string> Skipped = new HashSet<string>(StringComparer.Ordinal) { "SOUND", "MON1WIZ", "MON2WIZ", "MON3WIZ" };

    internal static void Write(DaxImport im)
    {
        im.Art(Skipped);
        if (im.Game.Find("SOUND.DAX") is not null)
            im.Report.Notes.Add("SOUND.DAX not imported: the program never opens it (a dead leftover)");
        if (DkkView.Read(im.Game) is { } view)
            ModuleJson.Write(im.Out(ViewTablesDocument.RelativePath), ViewTablesDocument.From(view));
        else
            im.Report.Notes.Add("START.EXE: wall-piece table not found in the expanded image: no rules/view.json");
    }

    /// <summary>
    /// A module of the art, view tables and maps alone, into the new or empty folder <paramref name="outDir"/>: what the art checks run
    /// on without the rest of the import.
    /// </summary>
    public static PorImportReport ArtOnly(string gameDir, string outDir)
    {
        var detected = GameDetector.Require(gameDir, GameProfiles.Dkk);
        var im = DaxImport.Begin(new DkkGameDirectory(gameDir), outDir);
        im.Maps();
        Write(im);
        im.Inputs();
        new ModuleManifest
        {
            FormatVersion = ModuleManifest.CurrentFormatVersion,
            Id = GameProfiles.Dkk.Id,
            Title = GameProfiles.Dkk.Title,
            Kind = "game",
            Game = GameProfiles.Dkk.Id,
            Rules = GameProfiles.Dkk.Rules,
            Vm = GameProfiles.Dkk.Vm,
            Art = new ModuleArt { Variants = ["dos"] },
            Source = new ModuleSource
            {
                Importer = PorImporter.ImporterName,
                Game = GameProfiles.Dkk.Id,
                Platform = "dos",
                Release = detected.Release,
                Inputs = im.Report.Inputs,
            },
        }.Save(outDir);
        return im.Report;
    }
}
