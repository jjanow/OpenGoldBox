using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's rule for the engine's character page (<see cref="PodSheet"/>, backlog step 18b merge step 9) against the program's
/// own page PoD <c>tpov_00aa:0041</c> under unicorn (tools/scripts/pod_page_oracle.py; private fixture
/// tests/fixtures-private/pod/program-v1.10/pod_page.json, 600 cases): every value the sheet reads (name, status, gender,
/// age, alignment, race, class, levels, experience, abilities, coins, HP, AC, encumbrance, THAC0, movement, damage, weapon,
/// armour) is among the texts the program draws, and the record after the page's stat pass
/// (<see cref="PodRecalc.Stat(EclCharacter, sbyte)"/>) is the program's. Where the page draws them is the shell's
/// (<see cref="Shell.ShellSheetPage"/>), no longer compared (the port of the page went with the merge).
/// </summary>
public class PodSheetProgramTests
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

    private static string N(long v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Every case's sheet values are drawn by the program, and the stat pass leaves its record.</summary>
    [OracleFact]
    public void Pod_sheet_reads_what_the_program_page_shows()
    {
        var dir = Support.PodData.Dir!;
        var recalc = GoldBox.Data.Pod.PodProgram.RecalcFor(dir)!;
        Func<int, string> ds = at => PodTownScreens.Text(recalc.D, at & 0xFFFF);
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string tag = $"case {n}";
            var ch = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x1FE, CreatureLayout.Pod);
            ch.Name = Encoding.Latin1.GetString(ch.Record, 1, ch.Record[0]);
            ch.Items.AddRange(c.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)));
            var sheet = PodSheet.Of(ch, ds, (byte)c.GetProperty("mode").GetInt32(),
                x =>
                {
                    recalc.Stat(x, 0);
                    return recalc.Equipment(x.Record);
                },
                x => recalc.Movement(x.Record, x.Items, x.Effects, 0),
                it => PodItemNames.Compose(it, w => PodItemNames.Word(recalc.D, w), detect: false));
            var drawn = new List<string>();
            foreach (var a in c.GetProperty("calls").EnumerateArray())
            {
                var v = a.EnumerateArray().ToList();
                if (v.Count >= 5 && v[0].GetString() == "draw")
                    drawn.Add(Encoding.Latin1.GetString(Convert.FromHexString(v[4].GetString()!)).Trim());
            }
            var text = string.Join("|", drawn);
            void Has(string what, string s)
            {
                s = s.Trim();
                if (s.Length > 0)
                    Assert.True(drawn.Contains(s) || text.Contains(s, StringComparison.Ordinal), $"{tag}: {what} '{s}' not drawn: {text}");
            }
            Has("name", sheet.Name);
            Has("status", sheet.Status);
            Has("gender", sheet.Gender);
            Has("age", N(sheet.Age));
            Has("alignment", sheet.Alignment);
            Has("race", sheet.Race);
            Has("class", sheet.Class);
            Has("levels", sheet.Levels);
            Has("experience", N(sheet.Experience));
            foreach (var ab in sheet.Abilities)
                Has("ability", N(ab.Value));
            foreach (var (coin, amount) in sheet.Money)
            {
                Has("coin", coin);
                Has("amount", N(amount));
            }
            Has("hp", N(sheet.Hp));
            Has("hp max", N(sheet.HpMax));
            Has("ac", N(sheet.ArmourClass));
            Has("encumbrance", N(sheet.Encumbrance));
            Has("thac0", N(sheet.Thac0));
            Has("movement", N(sheet.Movement));
            Has("damage", sheet.Damage);
            if (sheet.Weapon is { } w)
                Has("weapon", w);
            if (sheet.Armour is { } ar)
                Has("armour", ar);
            var after = Convert.FromHexString(c.GetProperty("record_after").GetString()!);
            for (int k = 0; k < 0x1FE; k++)
                if (k is < 0x1A7 or > 0x1DE)
                    Assert.True(after[k] == ch.Record[k], $"{tag}: record +0x{k:X} want {after[k]} got {ch.Record[k]}");
            n++;
        }
        Assert.Equal(600, n);
    }
}
