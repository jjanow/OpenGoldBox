using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cotab;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's arena builders against the program itself: the private fixture <c>cotab/arena-oracle.json</c>
/// (<c>tools/scripts/cotab_arena_oracle.py</c>, docs/re/cotab-fight.md "The arena") holds made-up maps, party squares,
/// scripts and area kinds run under emulation through <c>tpov_005d:08cd</c> (the 3D arena) and <c>:0fc8</c> (the
/// wilderness). <see cref="ArenaBuilder.BuildDungeonCotab"/> and <see cref="ArenaBuilder.BuildWildernessCotab"/>, on the
/// tables of the module's kit, must give the same 1250 cells and RandSeed.
/// </summary>
public class CotabArenaProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "arena-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/arena-oracle.json";
            else if (CotabData.Dir is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    [OracleFact]
    public void Arena_builders_match_the_program()
    {
        var kit = PorFight.Kit(new CotabGameDirectory(CotabData.Dir!))!;
        Assert.Equal(FightProgram.Cotab, kit.Program);
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, dungeon = 0, wild = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var arena = new CombatArena();
            string kind = k.GetProperty("kind").GetString()!;
            if (kind == "dungeon")
            {
                dungeon++;
                int script = k.GetProperty("script").GetInt32();
                var map = new AreaMap(Convert.FromHexString(k.GetProperty("planes").GetString()!)) { Bounded = script is 0 or 10 };
                ArenaBuilder.BuildDungeonCotab(arena, kit.Tables, map, (sbyte)k.GetProperty("x").GetInt32(),
                    (sbyte)k.GetProperty("y").GetInt32(), rng.Next);
            }
            else
            {
                wild++;
                ArenaBuilder.BuildWildernessCotab(arena, kit.Tables, k.GetProperty("area").GetInt32(), rng.Next);
            }
            var want = Convert.FromHexString(k.GetProperty("arena").GetString()!);
            var got = arena.Bytes.AsSpan(CombatArena.HeaderSize, want.Length).ToArray();
            if (!got.SequenceEqual(want))
            {
                int i = Enumerable.Range(0, want.Length).First(j => got[j] != want[j]);
                fails.Add($"case {n} ({kind}): cell ({i % 50}, {i / 50}) = {got[i]}, program {want[i]}");
            }
            else if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n} ({kind}): RandSeed {rng.Seed:X8}, program {k.GetProperty("seedAfter").GetUInt32():X8}");
            n++;
        }
        Assert.True(dungeon > 100 && wild > 50);
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(20)));
    }
}
