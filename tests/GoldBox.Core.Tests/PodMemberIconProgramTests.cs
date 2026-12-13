using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's picture recolour <c>root:3051</c> and the member icon build <c>tpov_006e:07ff</c> / merge <c>:0723</c>
/// (<see cref="PodMemberIcon"/>) against the program: the private fixture
/// <c>pod/program-v1.10/pod_member_icon.json.gz</c> (<c>tools/scripts/pod_member_icon_oracle.py GAMEDIR OUT 400</c>).
/// </summary>
public class PodMemberIconProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "pod_member_icon.json.gz");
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
                Skip = "needs the private fixture pod/program-v1.10/pod_member_icon.json.gz";
        }
    }

    private static JsonDocument Doc()
    {
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        return JsonDocument.Parse(gz);
    }

    private static byte[] Bytes(JsonElement e) => e.EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();

    [OracleFact]
    public void The_tables_are_the_programs()
    {
        using var doc = Doc();
        var t = doc.RootElement.GetProperty("tables");
        var pairs = Convert.FromHexString(t.GetProperty("pairs").GetString()!);
        Assert.Equal(PodMemberIcon.Pairs.ToArray(), pairs[1..7]);
        Assert.Equal(PodMemberIcon.Planes.ToArray(), Convert.FromHexString(t.GetProperty("planes").GetString()!));
        var letters = Convert.FromHexString(t.GetProperty("sizeLetters").GetString()!);
        for (int s = 0; s < letters.Length; s++)
            Assert.Equal(char.ToUpperInvariant((char)letters[s]) == 'T', PodMemberIcon.Tall(s));
    }

    /// <summary>Root <c>3051</c> on made-up pictures in the three video modes: the data, DS:B16D and RandSeed after.</summary>
    [OracleFact]
    public void The_recolour_is_the_programs()
    {
        using var doc = Doc();
        int n = 0, bad = 0;
        string? first = null;
        foreach (var c in doc.RootElement.GetProperty("recolours").EnumerateArray())
        {
            n++;
            var data = Convert.FromHexString(c.GetProperty("data").GetString()!);
            var rnd = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
            int? b16d = PodMemberIcon.Recolour(c.GetProperty("mode").GetInt32(), data, c.GetProperty("rows").GetInt32(),
                c.GetProperty("w8").GetInt32(), c.GetProperty("index").GetInt32(), c.GetProperty("random").GetBoolean(),
                Bytes(c.GetProperty("frm")), Bytes(c.GetProperty("to")), rnd);
            bool ok = Convert.ToHexStringLower(data) == c.GetProperty("after").GetString()
                && (b16d ?? 0xA5) == c.GetProperty("b16d").GetInt32()
                && rnd.Seed == c.GetProperty("seedAfter").GetUInt32();
            if (!ok)
            {
                bad++;
                first ??= $"case {n - 1}: mode {c.GetProperty("mode")} index {c.GetProperty("index")} random {c.GetProperty("random")} b16d {b16d} want {c.GetProperty("b16d")}";
            }
        }
        Assert.True(bad == 0, $"{bad} of {n} differ; first {first}");
        Assert.Equal(400, n);
    }

    /// <summary>
    /// <c>tpov_006e:07ff</c> on made-up records and pictures: the loads (name, block, slot), the free and flush, and
    /// the body slot's two pictures and masks after the merge and the recolour.
    /// </summary>
    [OracleFact]
    public void The_member_icon_build_is_the_programs()
    {
        using var doc = Doc();
        int n = 0, bad = 0;
        string? first = null;
        foreach (var c in doc.RootElement.GetProperty("builds").EnumerateArray())
        {
            n++;
            var icon = Convert.FromHexString(c.GetProperty("record").GetString()!);
            var rec = new byte[0x1FE];
            icon.CopyTo(rec, PodMemberIcon.Head);
            var pics = c.GetProperty("pictures");
            var log = new List<string>();
            PodMemberIcon.Picture? Load(string name, int block, int slot, int pose)
            {
                if (pose == 0)
                    log.Add($"load,{name},{block},{slot}");
                var p = pics.GetProperty($"{(name == "CHEAD" ? "head" : "body")}.{pose}");
                var mask = p.GetProperty("mask").ValueKind == JsonValueKind.Null ? null : Convert.FromHexString(p.GetProperty("mask").GetString()!);
                return new(Convert.FromHexString(p.GetProperty("data").GetString()!), p.GetProperty("rows").GetInt32(), 3,
                    (byte)p.GetProperty("seeThrough").GetInt32(), mask);
            }
            var body = PodMemberIcon.Build(c.GetProperty("mode").GetInt32(), rec, c.GetProperty("flag").GetInt32(), Load,
                new TurboPascalRandom(0));
            log.Add($"free,{PodMemberIcon.ScratchSlot}");
            log.Add("flush");
            // the program's log: the name with its size letter, of which the loader keeps only whether it is 'T'
            var want = c.GetProperty("log").EnumerateArray().Select(e => e[0].GetString() switch
            {
                "load" => $"load,{e[1].GetString()![..5]},{(PodCombatIcons.Loads(e[1].GetString()!, e[2].GetInt32())[0].Block)},{e[3].GetInt32()}",
                "free" => $"free,{e[1].GetInt32()}",
                var k => k!,
            }).ToList();
            bool ok = want.SequenceEqual(log);
            for (int p = 0; p < 2 && ok; p++)
            {
                var w = c.GetProperty("body").GetProperty(p.ToString());
                ok = Convert.ToHexStringLower(body[p]!.Data) == w.GetProperty("data").GetString()
                    && (w.GetProperty("mask").ValueKind == JsonValueKind.Null
                        ? body[p]!.Mask is null
                        : Convert.ToHexStringLower(body[p]!.Mask!) == w.GetProperty("mask").GetString());
            }
            if (!ok)
            {
                bad++;
                first ??= $"case {n - 1}: mode {c.GetProperty("mode")} flag {c.GetProperty("flag")} log {string.Join(" | ", log)} want {string.Join(" | ", want)}";
            }
        }
        Assert.True(bad == 0, $"{bad} of {n} differ; first {first}");
        Assert.Equal(200, n);
    }
}
