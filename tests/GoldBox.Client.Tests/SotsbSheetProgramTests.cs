using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Module;

namespace GoldBox.Client.Tests;

/// <summary>
/// SotSB's character page <c>tpov_0100:0041</c> (<see cref="SotsbSheet"/>) against the program itself: the private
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
    public void The_page_draws_what_the_program_draws()
    {
        var module = TestImportCache.Import("sotsb-module", SotsbData.Dir!,
            importer: (g, o) => GoldBox.Data.Module.Sotsb.SotsbImporter.Import(g, o)).Dir;
        var res = ClientResources.Load(GameModule.OpenContent(module));
        int n = 0, xpFixed = 0;
        var bad = new List<string>();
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
            // As PartyMenuScreen.DrawSotsbSheet names the readied rows (the program's trailing space is not drawn).
            var got = SotsbSheet.Build(res, ch, (byte)c.GetProperty("mode").GetInt32(), eq,
                    it => ItemNames.ComposeSotsb(it, res.ItemWord, detect).Trim().ToUpperInvariant())
                .Select(t => $"{t.Col},{t.Row},{t.Colour}:{t.Text}").OrderBy(s => s, StringComparer.Ordinal).ToList();
            var want = new List<string>();
            foreach (var l in c.GetProperty("log").EnumerateArray())
            {
                if (l[0].GetString() != "text")
                    continue;
                int row = l[2].GetInt32();
                string text = l[4].GetString()!.ToUpperInvariant();
                want.Add($"{l[1].GetInt32()},{row},{l[3].GetInt32()}:{(row >= 21 ? text.Trim() : text)}");
            }
            // Experience from 1,000,000,000 on: tpov_0151:0f32's three groups (original bug, fixed: all digits); compared
            // apart below.
            uint xp = BitConverter.ToUInt32(rec, 0x12C);
            if (xp >= 1_000_000_000)
            {
                want.RemoveAll(s => s.Contains(",7,10:", StringComparison.Ordinal) && !s.EndsWith(":LEVEL", StringComparison.Ordinal)
                    && s.Split(',')[0] is var col && int.Parse(col, System.Globalization.CultureInfo.InvariantCulture) >= 20);
                string full = SotsbSheet.Grouped(xp);
                Assert.Contains($"{(20 - full.Length) / 2 + 20},7,10:{full}", got);
                got.RemoveAll(s => s.EndsWith(":" + full, StringComparison.Ordinal));
                xpFixed++;
            }
            want.Sort(StringComparer.Ordinal);
            n++;
            if (!got.SequenceEqual(want) && bad.Count < 8)
                bad.Add($"case {n - 1}: want-only [{string.Join(" | ", want.Except(got))}] got-only [{string.Join(" | ", got.Except(want))}]");
        }
        Assert.True(n >= 500, $"{n} cases");
        Assert.True(xpFixed > 0, "no case with experience from 1,000,000,000 on");
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }
}
