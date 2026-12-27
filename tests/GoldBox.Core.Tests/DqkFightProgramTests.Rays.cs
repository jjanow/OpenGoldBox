using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>The three effect handlers outside her handler unit, whole (<c>tools/scripts/dqk_rays_oracle.py</c>, private fixture
/// <c>dqk/program-v1.1/rays.json.gz</c>): the thrown lightning 91, the charming gaze 124 and the eye rays 117, with the computer's pick, the
/// saves, damage, statuses, bolts and casts. Compared: every creature's record, combat record and effects, the charges, the cells, the
/// handler calls, the handlers' own lines and the draws.</summary>
public sealed partial class DqkFightProgramTests
{
    private static string RaysPath => Path.Combine(Path.GetDirectoryName(Fixture!)!, "rays.json.gz");

    public sealed class RaysFactAttribute : FactAttribute
    {
        public RaysFactAttribute()
        {
            if (Fixture is null || !File.Exists(RaysPath))
                Skip = "needs the private fixture dqk/program-v1.1/rays.json.gz";
            else if (DqkData.Dir is null)
                Skip = DqkData.SkipReason;
        }
    }

    private static readonly Lazy<Dictionary<string, List<JsonElement>>> RayCases = new(() =>
    {
        using var f = new GZipStream(File.OpenRead(RaysPath), CompressionMode.Decompress);
        return JsonDocument.Parse(f).RootElement.GetProperty("cases").EnumerateArray()
            .GroupBy(k => k.GetProperty("kind").GetString()!).ToDictionary(g => g.Key, g => g.ToList());
    });

    /// <summary>The handlers' own lines, by the program's text offset.</summary>
    private static readonly Dictionary<int, string> RayLines = new()
    {
        [0x873A] = new PodText("tpov_00bb:6715").CatalogueKey, [0x874D] = new PodText("tpov_00bb:6b5e").CatalogueKey,
        [0x5C8C] = EffectTexts.CotabDisintegrateRay, [0x5CA5] = EffectTexts.CotabDisintegrated, [0x5CB6] = EffectTexts.CotabStoneRay,
        [0x5CD1] = EffectTexts.CotabRayStoned, [0x5CDB] = EffectTexts.CotabDeathRay, [0x5BA2] = EffectTexts.CotabRayKilled,
        [0x5CED] = EffectTexts.CotabWoundsYou,
    };

    private static void Ray(string kind, byte id) => Each(kind, s =>
    {
        Turn(s);
        s.Fight.State.RoundCounter = (byte)s.Int("round");
        var h = Handlers(s);
        h.MirrorAsProgram = true;
        h.InCombat = true;
        Array.Fill(h.DqkBlastRunning, true); // the oracle stubs the three blast routines (QUIET), which clear DS:BEBD even with none waiting
        var log = new List<string>();
        h.PodHandler = (e, c, _, removed) => log.Add($"handler {e},{Index(s, c)},{(removed ? 1 : 0)}");
        h.Event += (c, _) =>
        {
            if ((h.StatusText ?? h.EffectText) is { } key && RayLines.FirstOrDefault(l => l.Value == key) is { Key: > 0 } line)
                log.Add($"say {Index(s, c)},{line.Key}");
        };
        ((FightSpells)s.Fight.Spells!).PodRecalc = (flag, c) => log.Add($"recalc {flag},{Index(s, c)}");
        var before = s.All.Select(c => (byte[])c.Record.Clone()).ToList();
        byte[] node = [id, 0, 0, (byte)s.Int("param"), 0, 0, 0, 0, 0];
        Assert.True(h.PodSpellUnitHandler(id, s.Me, node, false));
        var changed = J(s.All.Select((c, i) => J(Enumerable.Range(0x44, DqkRecord.Size - 0x44).Where(j => c.Record[j] != before[i][j])
            .Select(j => J(j, c.Record[j])))));
        var effects = string.Join("|", s.All.Select(c => string.Join(",", c.Effects.Select(e => Convert.ToHexStringLower(e, 0, 5)))));
        return $"{string.Join("; ", log)} {State(s)} {node[3]} {J(s.Fight.State.DamageFlags, h.Cells.Spell, h.Cells.MultiTarget)} {changed} {effects}";
    }, k => string.Join("; ", k.GetProperty("log").EnumerateArray().Where(Compared).Select(Said))
        + $" {k.GetProperty("state").GetRawText()} {k.GetProperty("node")} {k.GetProperty("cellsAfter").GetRawText()} {k.GetProperty("changed").GetRawText()} "
        + string.Join("|", k.GetProperty("effectsAfter").EnumerateArray().Select(e => string.Join(",", e.EnumerateArray().Select(v => v.GetString())))),
        from: RayCases);

    /// <summary>Flights are pictures (the shell's), and other routines' lines have their own tests.</summary>
    private static bool Compared(JsonElement e) =>
        e[0].GetString() switch { "shot" => false, "say" => RayLines.ContainsKey(e[2].GetInt32()), _ => true };

    [RaysFact]
    public void Thrown_lightning_5485B() => Ray("thrown", 91);

    [RaysFact]
    public void Charming_gaze_54986() => Ray("gaze", 124);

    [RaysFact]
    public void Eye_rays_29D31() => Ray("rays", 117);
}
