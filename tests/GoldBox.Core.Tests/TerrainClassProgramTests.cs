using System.Text.Json;
using GoldBox.Core.Game;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The wilderness terrain class 0xCE75 against the program for all 256 codes, Yarash beaten or not: the private fixture
/// <c>program-v1.3/terrain_class.json</c> (<c>tools/scripts/por_terrainclass_oracle.py</c>, the routine's local poisoned
/// three ways). A code an arm names gives the same class whatever the stack held, and
/// <see cref="ArenaBuilder.TerrainClass"/> gives it too. A code no arm names returns the stack's leftover byte (in the
/// real fight start a pushed byte of an earlier call, which moves with the DOS stack address and the dice: combat-map.md "Wilderness builder"):
/// an original stale value, fixed as class 0 (docs/re/original-bugs.md).
/// </summary>
public class TerrainClassProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "terrain_class.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/terrain_class.json";
        }
    }

    [OracleFact]
    public void Every_terrain_code_classes_as_the_program_and_unnamed_codes_as_0()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var unnamed = new SortedSet<int>();
        int rows = 0;
        foreach (var r in doc.RootElement.GetProperty("rows").EnumerateArray())
        {
            int code = r.GetProperty("code").GetInt32();
            bool yarash = r.GetProperty("yarash").GetInt32() == 255;
            var got = r.GetProperty("classes").EnumerateArray().Select(e => e.GetInt32()).Distinct().ToList();
            int engine = ArenaBuilder.TerrainClass((byte)code, yarash);
            if (got.Count == 1)
                Assert.True(got[0] == engine, $"code {code:X2} yarash {yarash}: program {got[0]:X2}, engine {engine:X2}");
            else
            {
                unnamed.Add(code);
                Assert.Equal(0, engine);
            }
            rows++;
        }
        Assert.Equal(512, rows);
        Assert.Equal([0x00, 0x05, 0x86, 0xBB, 0xF7, 0xF8, 0xF9, 0xFB, 0xFD, 0xFE, 0xFF], unnamed);
        Assert.Equal(unnamed, doc.RootElement.GetProperty("unnamed").EnumerateArray().Select(e => e.GetInt32()));
    }
}
