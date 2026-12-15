using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Module;

namespace GoldBox.Client.Tests;

/// <summary>
/// SotSB's rule for the engine's character page (<see cref="SheetRules.Sotsb"/>, backlog step 18b merge step 9: what the
/// program's page <c>tpov_0100:0041</c> reads of the record) against the program itself: every value the sheet holds is
/// among the texts the page drew (where it draws them is the shell's now). The private
/// fixture <c>sotsb/program-v1.30/sheet.json</c> (<c>tools/scripts/sotsb_sheet_oracle.py</c>) holds made-up records
/// (dual-class humans, multi-class levels, hit points below / at / above the maximum, Strength 18 with its exceptional
/// part, the "*" marks, the armour class over the whole byte, the damage bonus, coins, the readied rows) with every
/// text the page drew (root:575d: column, row, colour, text) and the item rows it named (tpov_0151:0438).
/// </summary>
public class SotsbSheetProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "sheet.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/sheet.json";
            else if (!SotsbData.Present)
                Skip = SotsbData.SkipReason;
        }
    }

    [OracleFact]
    public void The_sheet_reads_what_the_program_page_draws()
    {
        var module = TestImportCache.Import("sotsb-module", SotsbData.Dir!,
            importer: (g, o) => GoldBox.Data.Module.Sotsb.SotsbImporter.Import(g, o)).Dir;
        var res = ClientResources.Load(GameModule.OpenContent(module));
        int n = 0;
        var bad = new List<string>();
        static string N(long v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
        foreach (var c in JsonDocument.Parse(File.ReadAllText(File_!)).RootElement.GetProperty("cases").EnumerateArray())
        {
            var rec = Convert.FromHexString(c.GetProperty("record").GetString()!);
            var ch = new EclCharacter(rec, CreatureLayout.Sotsb.RecordSize, CreatureLayout.Sotsb)
            {
                Name = System.Text.Encoding.Latin1.GetString(rec, 1, rec[0]),
            };
            var eq = new byte[]?[13];
            foreach (var k in c.GetProperty("equipment").EnumerateObject())
                eq[int.Parse(k.Name, System.Globalization.CultureInfo.InvariantCulture)] = Convert.FromHexString(k.Value.GetString()!);
            bool detect = c.GetProperty("detect").GetInt32() != 0;
            var s = SheetRules.Sotsb(res, ch, (byte)c.GetProperty("mode").GetInt32(), eq,
                it => ItemNames.ComposeSotsb(it, res.ItemWord, detect).Trim().ToUpperInvariant());
            var drawn = c.GetProperty("log").EnumerateArray().Where(l => l[0].GetString() == "text")
                .Select(l => l[4].GetString()!.ToUpperInvariant().Trim()).ToList();
            var text = string.Join("|", drawn);
            void Has(string what, string v)
            {
                v = v.Trim().ToUpperInvariant();
                if (v.Length > 0 && !drawn.Contains(v) && !text.Contains(v, StringComparison.Ordinal) && bad.Count < 8)
                    bad.Add($"case {n}: {what} '{v}' not drawn: {text}");
            }
            Has("name", s.Name);
            Has("status", s.Status);
            Has("gender", s.Gender);
            Has("age", N(s.Age));
            Has("alignment", s.Alignment);
            Has("race", s.Race);
            Has("class", s.Class);
            Has("levels", s.Levels);
            // experience: grouped by the program ("1,234"); from 1,000,000,000 on its three groups are an original bug
            if (s.Experience < 1_000_000_000 && !text.Replace(",", "", StringComparison.Ordinal).Contains(N(s.Experience), StringComparison.Ordinal) && bad.Count < 8)
                bad.Add($"case {n}: experience {s.Experience} not drawn");
            foreach (var a in s.Abilities)
                Has("ability", N(a.Value));
            foreach (var (coin, amount) in s.Money)
            {
                Has("coin", coin);
                Has("amount", N(amount));
            }
            Has("hp", N(s.Hp));
            Has("hp max", N(s.HpMax));
            Has("ac", N(s.ArmourClass));
            Has("encumbrance", N(s.Encumbrance));
            Has("thac0", N(s.Thac0));
            Has("movement", N(s.Movement));
            Has("damage", s.Damage);
            if (s.Weapon is { } w)
                Has("weapon", w);
            if (s.Armour is { } ar)
                Has("armour", ar);
            n++;
        }
        Assert.True(n >= 500, $"{n} cases");
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }
}
