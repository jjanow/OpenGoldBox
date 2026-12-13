using System.Security.Cryptography;
using System.Text.Json;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's combat icon unit <c>tpov_013e</c> (docs/re/pod-art.md section 10) against the program (fixture
/// <c>pod/program-v1.10/combat-icons.json</c>, <c>tools/scripts/pod_combat_icon_oracle.py</c>).
/// </summary>
public sealed class PodCombatIconTests
{
    private static JsonElement Oracle()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "combat-icons.json");
            if (File.Exists(p))
                return JsonDocument.Parse(File.ReadAllText(p)).RootElement;
        }
        throw new FileNotFoundException("combat-icons.json");
    }

    /// <summary>
    /// PoD <c>tpov_013e:0182</c> on 300 cases (the five known names, 'T' suffixes, other names, lower case): every still
    /// load (name, block, flags, see-through, slot's pose pointer), recolour and colour copy in order.
    /// </summary>
    [PodFact]
    public void The_icon_loader_is_the_programs()
    {
        int n = 0;
        foreach (var c in Oracle().GetProperty("loads").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString()!;
            int block = c.GetProperty("block").GetInt32(), slot = c.GetProperty("slot").GetInt32();
            var want = c.GetProperty("log").EnumerateArray().Select(e => e.ToString()).ToList();
            var got = new List<string>();
            foreach (var l in PodCombatIcons.Loads(name, block))
            {
                got.Add(JsonSerializer.Serialize(new object[] { "load", l.Name, l.Block, l.Flags, l.SeeThrough, 0x9DC4 + 8 * slot + 4 * l.Pose }));
                if (l.Recolour)
                    got.Add(JsonSerializer.Serialize(new object[] { "recolour", 0x11, 0, 0, PodCombatIcons.RecolourTo, PodCombatIcons.RecolourFrom }));
            }
            if (PodCombatIcons.KeepsColours(name))
                got.Add(JsonSerializer.Serialize(new object[] { "palette", 0xCF1E, PodCombatIcons.KeptFirst, PodCombatIcons.KeptCount }));
            Assert.Equal(want, got);
            n++;
        }
        Assert.Equal(300, n);
    }

    /// <summary>
    /// PoD <c>tpov_013e:04b3</c> on 200 made-up icon tables (a third with CPIC's 48 × 24 pictures): nothing for a null pose, else one masked draw at cell
    /// (3 · column, 3 · row) of the picture as it is (facing below 4) or mirrored by PoD <c>root:263c</c>, with its
    /// see-through byte: the pixels equal the program's (SHA-256).
    /// </summary>
    [PodFact]
    public void The_icon_draw_is_the_programs()
    {
        int draws = 0;
        foreach (var c in Oracle().GetProperty("draws").EnumerateArray())
        {
            int icon = c.GetProperty("icon").GetInt32(), pose = c.GetProperty("pose").GetInt32();
            byte[]? px = null;
            int see = 0, width = 24;
            if (c.GetProperty("pictures").TryGetProperty($"{icon}.{pose}", out var p))
            {
                px = Convert.FromHexString(p.GetProperty("pixels").GetString()!);
                see = p.GetProperty("seeThrough").GetInt32();
                width = p.GetProperty("width").GetInt32();
            }
            var d = PodCombatIcons.Draw(px, width, 24, c.GetProperty("facing").GetInt32(), c.GetProperty("row").GetInt32(), c.GetProperty("col").GetInt32());
            var log = c.GetProperty("log").EnumerateArray().Where(e => e[0].GetString() == "draw").ToList();
            if (d is null)
            {
                Assert.Empty(log);
                continue;
            }
            var e = Assert.Single(log);
            Assert.Equal((1, 0, d.Value.CellColumn, d.Value.CellRow, see), (e[1].GetInt32(), e[2].GetInt32(), e[3].GetInt32(), e[4].GetInt32(), e[5].GetInt32()));
            Assert.Equal(e[6].GetString(), Convert.ToHexStringLower(SHA256.HashData(d.Value.Pixels)));
            draws++;
        }
        Assert.True(draws > 150);
    }

    /// <summary>
    /// The fight screen at Kuto's gate in VGA (DOSBox-X frame <c>dragons_fight</c>, the <c>dragons</c> save after the
    /// sprite): the terrain tiles DUNGCOM 1 items 3 and 4 sit on the grid at pixel (8 + 24 · column, 8 + 24 · row) (0 of
    /// 576 pixels differ in each of seven cells), and a party head, CHEAD 70 mirrored (a facing of 4 or more) and
    /// masked with see-through 8, at cell (column 1, row 0) through <see cref="PodCombatIcons.DrawInto"/>: 0 of its
    /// drawn pixels differ. The bodies are recoloured per character (PoD <c>root:3051</c> with the member's map), not
    /// compared `[?]`.
    /// </summary>
    [PodFact]
    public void The_fight_grid_and_a_head_match_dosbox()
    {
        var bytes = File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(FixturePath())!)!, "dosbox-v1.10", "view", "dragons_fight.png"));
        var (w, h, shotPx) = IndexedPng.Decode(bytes);
        var rgb = IndexedPng.Palette(bytes)!;
        Assert.Equal((320, 200), (w, h));
        var tiles = PodStill.TryDecode(PodArtFiles.Open(PodData.Dir!, "DUNGCOM")!.Block(1)!)!;
        var head = PodStill.TryDecode(PodArtFiles.Open(PodData.Dir!, "CHEAD")!.Block(70)!)!;
        var dac = VgaPalette.WithEga();
        dac.Load(tiles.Colours.First, tiles.Colours.Rgb6);
        dac.Load(head.Colours.First, head.Colours.Rgb6);
        int Diff(IndexedFrame lo, IndexedFrame hi, int x0, int y0, int ww, int hh, out int drawn)
        {
            int diff = 0;
            drawn = 0;
            for (int y = y0; y < y0 + hh; y++)
                for (int x = x0; x < x0 + ww; x++)
                {
                    if (lo[x, y] != hi[x, y])
                        continue;
                    drawn++;
                    int k = shotPx[y * 320 + x];
                    if (dac.Colour(lo[x, y]) != (rgb[3 * k], rgb[3 * k + 1], rgb[3 * k + 2]))
                        diff++;
                }
            return diff;
        }
        foreach (var (item, col, row) in new[] { (3, 0, 3), (3, 1, 4), (3, 2, 5), (3, 3, 6), (4, 0, 4), (4, 1, 5), (4, 2, 6) })
        {
            var f = new IndexedFrame(320, 200);
            VgaDraw.Picture(f, 8 + 24 * col, 8 + 24 * row, 24, 24, tiles.Items[item]);
            Assert.Equal(0, Diff(f, f, 8 + 24 * col, 8 + 24 * row, 24, 24, out int n));
            Assert.Equal(576, n);
        }
        var a = new IndexedFrame(320, 200);
        var b = new IndexedFrame(320, 200);
        b.Clear(0xFF);
        PodCombatIcons.DrawInto(a, head.Items[0], 8, 4, 0, 1, head.Width, head.Height);
        PodCombatIcons.DrawInto(b, head.Items[0], 8, 4, 0, 1, head.Width, head.Height);
        Assert.Equal(0, Diff(a, b, 32, 8, 24, head.Height, out int drawnHead));
        Assert.True(drawnHead > 30);
        // unmirrored it does not fit
        var c = new IndexedFrame(320, 200);
        var d = new IndexedFrame(320, 200);
        d.Clear(0xFF);
        PodCombatIcons.DrawInto(c, head.Items[0], 8, 0, 0, 1, head.Width, head.Height);
        PodCombatIcons.DrawInto(d, head.Items[0], 8, 0, 0, 1, head.Width, head.Height);
        Assert.True(Diff(c, d, 32, 8, 24, head.Height, out _) > 5);
    }

    private static string FixturePath()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "combat-icons.json");
            if (File.Exists(p))
                return p;
        }
        throw new FileNotFoundException("combat-icons.json");
    }
}
