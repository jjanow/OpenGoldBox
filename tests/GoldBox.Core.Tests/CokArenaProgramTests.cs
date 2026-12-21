using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's arena builders against the program itself: the private fixture <c>cok/program-v1.2/arena.json</c>
/// (<c>tools/scripts/cok_arena_oracle.py</c>) holds made-up maps, party squares and ECL blocks run under emulation
/// through <c>tpov_005e:08cd</c> (the 3D arena, with <c>:00d3 :0306 :0388 :03fc :04a1 :051e :06f6</c>) and
/// <c>:0fc8</c> (the wilderness, with <c>:0991 :09ac :0a00 :0b0b :0ca2 :0e4a</c>). Curse's builders
/// (<see cref="ArenaBuilder.BuildDungeonCotab"/>, <see cref="ArenaBuilder.BuildWildernessCotab"/>) on the tables of the
/// kit the game host builds for a CoK folder (<see cref="PorFight.Kit(IGameContent)"/>), with CoK's wilderness class
/// (<see cref="ArenaBuilder.CokWildKind"/>) and off-map blocks (<see cref="CokImporter.NoWrapScripts"/>), must give the
/// same 1250 cells and RandSeed.
/// </summary>
public class CokArenaProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "arena.json");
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
                Skip = "needs the private fixture cok/program-v1.2/arena.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    [OracleFact]
    public void Arena_builders_match_the_program()
    {
        var content = new CokGameDirectory(CokData.Dir!);
        var kit = PorFight.Kit(content)!;
        Assert.True(kit.Cok);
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
                var map = new AreaMap(Convert.FromHexString(k.GetProperty("planes").GetString()!)) { Bounded = content.NoWrapOffMap(script) };
                ArenaBuilder.BuildDungeonCotab(arena, kit.Tables, map, (sbyte)k.GetProperty("x").GetInt32(),
                    (sbyte)k.GetProperty("y").GetInt32(), rng.Next);
            }
            else
            {
                wild++;
                ArenaBuilder.BuildWildernessCotab(arena, kit.Tables, ArenaBuilder.CokWildKind, rng.Next, cok: true);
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

    /// <summary>The fight start passes CoK's wilderness class (<c>tpov_005e:0fc8</c> sets DS:45EC = 15) whatever the
    /// area says; Curse's fight passes the area kind.</summary>
    [Fact]
    public void Cok_fight_builds_the_wilderness_of_class_15()
    {
        var area = new FightStartArea { ViewMode = 0, WildKind = 3 };
        Assert.Equal(ArenaBuilder.CokWildKind, FightPlacement.CotabWildKind(cok: true, area));
        Assert.Equal(3, FightPlacement.CotabWildKind(cok: false, area));
    }

    /// <summary>CoK's map readers (<c>tpov_010b:0573 / :06a2 / :07a5</c>) read an off-map square as 0 for ECL blocks 0
    /// and 0x50 (DS:8846), else wrap.</summary>
    [Fact]
    public void Cok_blocks_0_and_80_do_not_wrap()
    {
        Assert.True(CokImporter.NoWrapScripts.SetEquals([0, 0x50]));
    }

    /// <summary>CoK's fight start <c>tpov_005e:1029</c> builds the 3D arena while the area word 0x1CC ($4BE6) is not 0,
    /// else the wilderness (Curse's test), on the live start's area (<see cref="PorFight.Area"/>).</summary>
    [Fact]
    public void Cok_fight_start_takes_the_arena_from_the_view_flag()
    {
        var memory = new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Cok12) { ViewMode = 1 };
        memory.Write(memory.Profile.Cells.ViewFlag, 0);
        Assert.Equal(0, PorFight.Area(memory, null, 3).ViewMode);
        memory.Write(memory.Profile.Cells.ViewFlag, 1);
        memory.ViewMode = 0;
        Assert.Equal(1, PorFight.Area(memory, null, 3).ViewMode);
    }
}
