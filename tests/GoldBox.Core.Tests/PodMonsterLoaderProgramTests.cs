using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's monster loader, LOADMON's <c>tpov_0055:0367</c> with the record loader <c>tpov_006e:1aa3</c> (PoD), against the
/// program: the private fixture <c>pod/program-v1.10/monster_loader.json.gz</c>
/// (<c>tools/scripts/pod_monster_loader_oracle.py</c>, 400 cases of made-up MON1CHA / MON1SPC / MON1ITM blocks, 20 with
/// no record: the program halts), run on <see cref="PodNpcLoader.Load"/> with the pool flag 0 (LOADMON's). The list heads 0x1A7 / 0x143 and the nodes' links are the program's heap addresses:
/// not compared.
/// </summary>
public class PodMonsterLoaderProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "monster_loader.json.gz");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/monster_loader.json.gz";
        }
    }

    private static byte[]? Hex(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : Convert.FromHexString(e.GetString()!);

    private static IEnumerable<byte[]> Split(byte[]? b, int n, bool split)
    {
        if (b is null || b.Length == 0)
            yield break;
        if (!split)
        {
            yield return b;
            yield break;
        }
        for (int k = 0; k < b.Length; k += n)
            yield return b[k..Math.Min(b.Length, k + n)];
    }

    /// <summary>PoD <c>tpov_0055:0367</c> / <c>tpov_006e:1aa3</c>: record, items, effects equal on every case (the blocks
    /// handed over whole on even cases, as file records on odd ones).</summary>
    [OracleFact]
    public void Pod_monster_loader_tpov_0055_0367_matches_the_program()
    {
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        var bits = Convert.FromHexString(doc.RootElement.GetProperty("classBits").GetString()!);
        int n = 0, halts = 0;
        var fails = new List<string>();
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            bool split = (n++ & 1) == 1;
            var cha = Hex(c.GetProperty("cha"));
            var data = cha is null ? null : new MonsterData(cha, [.. Split(Hex(c.GetProperty("itm")), 17, split)],
                [.. Split(Hex(c.GetProperty("spc")), 9, split)]);
            var got = PodNpcLoader.Load(data, o => bits[o - PodNpcLoader.ClassBits], pool: false); // PoD tpov_0055:0367's flag 0
            if (c.TryGetProperty("halt", out _))
            {
                halts++;
                if (got is not null)
                    fails.Add($"case {n}: a record where the program halts");
                continue;
            }
            var want = c.GetProperty("result");
            var rec = Convert.FromHexString(want.GetProperty("record").GetString()!);
            var r = (byte[])got!.Record.Clone();
            foreach (int p in (int[])[0x1A7, 0x143])
                for (int k = 0; k < 4; k++)
                    rec[p + k] = r[p + k] = 0;
            var at = Enumerable.Range(0, rec.Length).Where(i => rec[i] != r[i]).ToList();
            if (at.Count > 0)
            {
                fails.Add($"case {n}: record " + string.Join(",", at.Take(6).Select(i => $"{i:X}:{rec[i]:X2}/{r[i]:X2}")));
                continue;
            }
            string? List(string name, List<byte[]> mine, int next)
            {
                var w = want.GetProperty(name).EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
                if (w.Count != mine.Count)
                    return $"{name}: {w.Count} / {mine.Count}";
                for (int i = 0; i < mine.Count; i++)
                    for (int k = 0; k < mine[i].Length; k++)
                        if ((k < next || k >= next + 4) && w[i][k] != mine[i][k])
                            return $"{name}[{i}] byte {k:X}: {w[i][k]:X2}/{mine[i][k]:X2}";
                return null;
            }
            if ((List("items", got.Items, 0x2A) ?? List("effects", got.Effects, 5)) is { } f)
                fails.Add($"case {n}: {f}");
        }
        Assert.Equal(400, n);
        Assert.Equal(20, halts);
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(10)));
    }
}
