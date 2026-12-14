using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's cloud restamp <c>tpov_00e2:22b0</c> (<see cref="EffectHandlers.PodRedrawClouds"/>) and Load3DMap <c>tpov_012a:1150</c> (<see cref="PodMap3D"/>) against the program
/// (<c>tools/scripts/pod_map_bits_oracle.py</c>, private fixture <c>map-bits.json</c>).
/// </summary>
public sealed class PodMapBitsProgramTests
{
    private static JsonElement? Oracle()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "map-bits.json");
            if (File.Exists(p))
                return JsonDocument.Parse(File.ReadAllText(p)).RootElement;
        }
        return null;
    }

    private static IEnumerable<JsonElement> Cases(string key) =>
        Oracle() is { } o ? o.GetProperty(key).EnumerateArray() : [];

    private static readonly CombatTables Tables = new(new byte[66 * CombatTables.TerrainEntrySize], new byte[64],
        new byte[16], new byte[16], new byte[4], new byte[8], new byte[8], new byte[60]);
    private static readonly EclCharacter Nobody = new(new byte[0x200]); // the restamp reads no caster

    private static byte[] Hex(JsonElement e) => Convert.FromHexString(e.GetString()!);

    [PodFact]
    public void The_cloud_restamp_is_tpov_00e2_22b0s()
    {
        int n = 0;
        foreach (var c in Cases("clouds"))
        {
            n++;
            var arena = Hex(c.GetProperty("arena"));
            var map = new CombatMap(Tables);
            arena.AsSpan(0, CombatArena.Size).CopyTo(map.Arena.Bytes);
            foreach (var e in c.GetProperty("nodes").EnumerateArray())
            {
                var cl = new CotabCloud { Caster = Nobody, X = e.GetProperty("x").GetInt32(), Y = e.GetProperty("y").GetInt32(),
                    PodTerrain = (byte)e.GetProperty("terrain").GetInt32() };
                var used = e.GetProperty("used").EnumerateArray().Select(v => v.GetInt32() != 0).ToArray();
                for (int i = 1; i <= 9 && i < used.Length; i++)
                    cl.Used[i] = used[i];
                map.PodClouds.Add(cl);
            }
            EffectHandlers.PodRedrawClouds(map);
            // the map's cells only: a cell off the map that lands in the header or past the 50 x 25 squares is the
            // program's write into other memory (`[?]`), dropped by the handler (SetCell)
            var want = Hex(c.GetProperty("out")).AsSpan(CombatArena.HeaderSize, CombatArena.Width * CombatArena.Height);
            Assert.Equal(Convert.ToHexString(want), Convert.ToHexString(map.Arena.Bytes, CombatArena.HeaderSize,
                CombatArena.Width * CombatArena.Height));
        }
        Assert.True(n == 0 || n == 200);
    }

    [PodFact]
    public void Load3DMap_is_tpov_012a_1150s()
    {
        foreach (var k in Cases("loads"))
        {
            var planes = new byte[0x400];
            var globals = new byte[0x400];
            Assert.True(PodMap3D.Load(Hex(k.GetProperty("block")), planes, globals, k.GetProperty("id").GetInt32()));
            Assert.Equal(k.GetProperty("planes").GetString(), Convert.ToHexString(planes).ToLowerInvariant());
            // the global area: only +0xC5 changes (when the id differs from what was there)
            foreach (var ch in k.GetProperty("changed").EnumerateArray())
            {
                Assert.Equal(PodMap3D.LoadedMapByte, ch[0].GetInt32());
                Assert.Equal(globals[PodMap3D.LoadedMapByte], ch[1].GetInt32());
            }
        }
    }
}
