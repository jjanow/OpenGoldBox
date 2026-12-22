using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>A game folder with a file missing or cut short, in every game: a missing file is a warning that names it and the
/// import goes on; a cut-short one stops the import with a message that names it (s228 for CoK; every game s233).</summary>
public sealed class ImportMissingFileTests
{
    [PorFact]
    public void Por() => Check(PorData.ReleaseDir, "ECL2.DAX", "GEO2.DAX", (g, o) => PorImporter.Import(g, o));

    [CotabFact]
    public void Curse() => Check(CotabData.Dir!, "ECL2.DAX", "GEO2.DAX", (g, o) => CotabImporter.Import(g, o));

    [SotsbFact]
    public void Sotsb() => Check(SotsbData.Dir!, "ECL2.DAX", "GEO2.DAX", (g, o) => SotsbImporter.Import(g, o));

    [PodFact]
    public void Pod() => Check(PodData.Dir!, "WALLDEF1.DAX", "GEO1.DAX", (g, o) => PodImporter.Import(g, o)); // one disk

    [CokFact]
    public void Cok() => Check(CokData.Dir!, "ECL2.DAX", "GEO2.DAX", (g, o) => CokImporter.Import(g, o));

    [DkkFact]
    public void Dkk() => Check(DkkData.Dir!, "ECL2.DAX", "GEO2.DAX", (g, o) => DkkImporter.Import(g, o));

    private static void Check(string from, string missing, string cut, Func<string, string, PorImportReport> import)
    {
        var root = Path.Combine(Path.GetTempPath(), "goldbox-tests", "missing-file-" + Guid.NewGuid().ToString("N"));
        try
        {
            string Folder(string name, string except)
            {
                var dir = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
                foreach (var f in Directory.EnumerateFiles(from).Where(f => !Path.GetFileName(f).Equals(except, StringComparison.OrdinalIgnoreCase)))
                    File.CreateSymbolicLink(Path.Combine(dir, Path.GetFileName(f)), f);
                return dir;
            }
            Assert.Empty(import(Folder("whole", ""), Path.Combine(root, "whole-module")).Warnings);
            var warning = Assert.Single(import(Folder("missing", missing), Path.Combine(root, "missing-module")).Warnings);
            Assert.StartsWith(missing + " is missing", warning);

            var short_ = Folder("cut", cut);
            var bytes = File.ReadAllBytes(Directory.EnumerateFiles(from).Single(f => Path.GetFileName(f).Equals(cut, StringComparison.OrdinalIgnoreCase)));
            File.WriteAllBytes(Path.Combine(short_, cut), bytes[..(bytes.Length / 2)]);
            var e = Assert.Throws<DaxFormatException>(() => import(short_, Path.Combine(root, "cut-module")));
            Assert.StartsWith(cut + ": ", e.Message);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }
}
