using System.IO.Compression;
using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Dkk;

namespace GoldBox.Client.Tests;

/// <summary>Add's two lists of Death Knights of Krynn against the program (<c>tpov_005a:0342</c> with the scan <c>:0000</c>): the private fixture
/// <c>dkk/program-v1.10/save.json.gz</c>, part <c>scan</c> (<c>tools/scripts/dkk_save_oracle.py</c>).</summary>
public sealed class DkkRosterScanProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "program-v1.10", "save.json.gz") is var p && File.Exists(p))
                return p;
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture dkk/program-v1.10/save.json.gz";
        }
    }

    [OracleFact]
    public void The_lists_of_add_match_the_program()
    {
        using var z = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(z);
        var trials = doc.RootElement.GetProperty("scan").EnumerateArray().ToList();
        Assert.Equal(200, trials.Count);
        var root = Directory.CreateTempSubdirectory("gb-dkk-scan-").FullName;
        try
        {
            int listed = 0;
            for (int i = 0; i < trials.Count; i++)
            {
                var t = trials[i];
                var dir = Directory.CreateDirectory(Path.Combine(root, i.ToString())).FullName;
                foreach (var f in t.GetProperty("files").EnumerateObject())
                    File.WriteAllBytes(Path.Combine(dir, f.Name), Convert.FromHexString(f.Value.GetString()!));
                var party = t.GetProperty("party").EnumerateArray().Select(x => x.GetString()!).ToList();
                // the second call is PartyMenuFlow.DkkChampionSources'
                var got = t.GetProperty("own").GetInt32() == 1 ? DkkRosterFiles.List(dir, party)
                    : SotsbRosterFiles.List(dir, ".WHO", CokSaveGame.RecordFileSize, DkkCokImport.CokNpcByte, party);
                string[] Want(string part) => [.. t.GetProperty(part).EnumerateArray().Select(x => x.GetString()!)];
                Assert.Equal(Want("a"), got.Select(x => x.Shown));
                Assert.Equal(Want("b"), got.Select(x => x.File));
                listed += got.Count;
            }
            Assert.Equal(115, listed);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
