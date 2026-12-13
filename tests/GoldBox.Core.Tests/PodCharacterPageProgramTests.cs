using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's character page PoD <c>tpov_00aa:0041</c> with PoD <c>tpov_00aa:0ae5</c>, <c>:063d</c>, <c>:070c</c>, <c>:0791</c>
/// and PoD <c>tpov_00ec:1c22</c>, <c>:0baa</c>, <c>:0b21</c> (<see cref="PodCharacterPage"/>) against the program under
/// unicorn (tools/scripts/pod_page_oracle.py; private fixture tests/fixtures-private/pod/program-v1.10/pod_page.json,
/// 600 cases): every draw and clear in order and the record after the page's stat pass (<see cref="PodRecalc.Stat(EclCharacter, sbyte)"/>).
/// </summary>
public class PodCharacterPageProgramTests
{
    private static readonly string? FixturePath = PodFixture.Find("program-v1.10", "pod_page.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/pod_page.json";
            else if (!Support.PodData.Present)
                Skip = Support.PodData.SkipReason;
        }
    }

    internal static Func<int, string> Cs(byte[] ovr, int unit) => at =>
        Encoding.Latin1.GetString(ovr, unit + at + 1, ovr[unit + at]);

    /// <summary>PoD <c>tpov_00aa:0041</c>: every case's draw list equals the program's.</summary>
    [OracleFact]
    public void Pod_character_page_matches_the_program()
    {
        var dir = Support.PodData.Dir!;
        var recalc = GoldBox.Data.Pod.PodProgram.RecalcFor(dir)!;
        var ovr = File.ReadAllBytes(Directory.EnumerateFiles(dir).First(f => Path.GetFileName(f).Equals("GAME.OVR", StringComparison.OrdinalIgnoreCase)));
        var cs = Cs(ovr, 0x23891);
        var ec = Cs(ovr, 0x33E9E);
        Func<int, string> ds = at => PodTownScreens.Text(recalc.D, at & 0xFFFF);
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string tag = $"case {n}";
            var ch = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x1FE, CreatureLayout.Pod);
            ch.Items.AddRange(c.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)));
            var draws = PodCharacterPage.Page(ch, ds, cs, ec(0xBA8), ec(0xB1F), ec(0x1C1F), (byte)c.GetProperty("mode").GetInt32(),
                x =>
                {
                    recalc.Stat(x, 0);
                    return recalc.Equipment(x.Record);
                },
                x => recalc.Movement(x.Record, x.Items, x.Effects, 0),
                it => PodItemNames.Compose(it, w => PodItemNames.Word(recalc.D, w), detect: false));
            var mine = draws.Select(d => d.Clear ? "cls" : d.Text is null ? $"clear,{d.Col},{d.Row},{d.Col2},{d.Row2}"
                : $"draw,{d.Col & 0xFF},{d.Row},{d.Colour},{Convert.ToHexString(Encoding.Latin1.GetBytes(d.Text)).ToLowerInvariant()}").ToList();
            var want = c.GetProperty("calls").EnumerateArray().Select(a => string.Join(",", a.EnumerateArray()
                .Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText()))).ToList();
            for (int i = 0; i < Math.Max(want.Count, mine.Count); i++)
                Assert.True(i < want.Count && i < mine.Count && want[i] == mine[i],
                    $"{tag} step {i}: want {(i < want.Count ? want[i] : "-")} got {(i < mine.Count ? mine[i] : "-")}");
            var after = Convert.FromHexString(c.GetProperty("record_after").GetString()!);
            for (int k = 0; k < 0x1FE; k++)
                if (k is < 0x1A7 or > 0x1DE)
                    Assert.True(after[k] == ch.Record[k], $"{tag}: record +0x{k:X} want {after[k]} got {ch.Record[k]}");
            n++;
        }
        Assert.Equal(600, n);
    }
}
