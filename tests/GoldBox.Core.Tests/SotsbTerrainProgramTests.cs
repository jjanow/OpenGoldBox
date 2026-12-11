using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's terrain check <c>tpov_0145:0c52</c> (<see cref="EffectHandlers.TerrainSotsb"/>) against the program run whole
/// under emulation on a real map (<c>sotsb_round_oracle.py --terrain</c>, private fixture <c>round-terrain.json</c>):
/// Stinking Cloud squares 0x1D, Cloudkill squares 0x1B (the dungeon arena's feature neighbours) and 0x1A (its centre),
/// with the scan, the effect searches and the cloud's caster <c>tpov_0145:0b15</c> run as they are and the saving throw,
/// the effects, the handler, the line and the death trapped and logged.
/// </summary>
public partial class SotsbMovesProgramTests
{
    private static readonly string? Terrain_ = Find("round-terrain.json");

    public sealed class TerrainFactAttribute : FactAttribute
    {
        public TerrainFactAttribute()
        {
            if (Terrain_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-terrain.json";
        }
    }

    /// <summary>The terrain's calls as the oracle traps them.</summary>
    private sealed class TerrainCalls(List<EclCharacter> all, List<string> log, IReadOnlyList<int> saves, FightState state)
        : ICotabTerrainCalls
    {
        private int _saves;
        private int I(EclCharacter? c) => c is null ? -1 : all.IndexOf(c);

        public bool Save(EclCharacter c, int type, int modifier)
        {
            log.Add($"save {I(c)} {type & 0xFF} {modifier & 0xFF}");
            int k = _saves++;
            return k < saves.Count && saves[k] != 0;
        }

        public void AddWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove, byte saveNegates,
            bool saved, EffectEvent message, string text)
        {
            log.Add($"add {I(c)} {id} {minutes} {param} {(onRemove ? 1 : 0)} {saveNegates} {(saved ? 1 : 0)} {I(state.Current)}");
            c.Effects.Add([id, (byte)minutes, (byte)(minutes >> 8), param, 0, 0, 0, 0, 0]);
        }

        public void Handler(byte id, EclCharacter c, byte[]? node) => log.Add($"handler {I(c)} {id} {(node is null ? 0 : 1)}");
        public void Poisoned(EclCharacter c) => log.Add($"say {I(c)}");
        public void AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) =>
            log.Add($"addEffect {I(c)} {id} {minutes & 0xFF} {param} {(onRemove ? 1 : 0)}");
        public void Dies(EclCharacter c, byte status) => log.Add($"dies {I(c)} {status}");
    }

    [TerrainFact]
    public void The_terrain_check_matches_tpov_0145_0c52()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Terrain_!));
        var fails = new List<string>();
        int n = 0, nausea = 0, coughs = 0, deaths = 0, saved5 = 0, casterFound = 0;
        string[] kept = ["save", "add", "handler", "say", "addEffect", "dies"];
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (rig, _, rng) = Build(k);
            var all = rig.All;
            var eh = new EffectHandlers(rng.Next) { Cotab = true, Sotsb = true };
            eh.Attach(rig.Fight);
            var casters = k.GetProperty("clouds_casters").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var nodes = k.GetProperty("clouds").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            for (int i = 0; i < nodes.Count; i++)
            {
                var b = nodes[i];
                var cloud = new CotabCloud { Caster = all[casters[i]], X = (sbyte)b[0x1A], Y = (sbyte)b[0x1B], Index = b[0x1C] };
                for (int j = 1; j <= 4; j++)
                {
                    cloud.Under[j] = b[8 + j];
                    cloud.Used[j] = b[0x10 + j] != 0;
                }
                eh.CotabClouds.Add(cloud);
            }
            rig.Fight.State.Current = all[k.GetProperty("current").GetInt32()];
            var saves = k.GetProperty("saves").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var log = new List<string>();
            eh.CotabTerrainCalls = new TerrainCalls(all, log, saves, rig.Fight.State);
            eh.CotabCloudSearchAsOriginal = true; // tpov_0145:0b15 pairs flag i with DS:34A0 + i (original-bugs.md)
            eh.TerrainSotsb(all[0], k.GetProperty("flag").GetInt32() != 0);
            var want = ProgramLog(k).Where(l => kept.Contains(l.Split(' ')[0])).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            int cur = rig.Fight.State.Current is { } c ? all.IndexOf(c) : -1;
            if (cur != k.GetProperty("current_after").GetInt32())
                fails.Add($"case {n}: current {cur}");
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            var ids = all[0].Effects.Select(e => (int)e[0]).ToList();
            var wantIds = k.GetProperty("mover_effects").EnumerateArray().Select(v => v.GetInt32()).ToList();
            if (!ids.SequenceEqual(wantIds))
                fails.Add($"case {n}: effects [{string.Join(",", ids)}] != [{string.Join(",", wantIds)}]");
            nausea += want.Any(l => l.StartsWith("add 0 31 ")) ? 1 : 0;
            coughs += want.Any(l => l.StartsWith("add 0 30 ")) ? 1 : 0;
            deaths += want.Any(l => l.StartsWith("dies")) ? 1 : 0;
            saved5 += want.Any(l => l == "save 0 0 252") ? 1 : 0;
            casterFound += want.Any(l => l.StartsWith("add ") && !l.EndsWith($" {k.GetProperty("current").GetInt32()}")) ? 1 : 0;
        }
        Assert.True(n >= 1000 && nausea > 30 && coughs > 30 && deaths > 100 && saved5 > 20 && casterFound > 20,
            $"{n} cases: nausea {nausea}, coughing {coughs}, deaths {deaths}, level-5 saves {saved5}, caster changed {casterFound}");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }
}
