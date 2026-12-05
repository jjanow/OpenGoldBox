using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's Memorize slot box <c>tpov_009d:05d4</c> run under unicorn (<c>tools/scripts/cotab_memorize_oracle.py</c>
/// kind 'slotbox', s116; private fixture <c>cotab/memorize-oracle.json</c>) against <see cref="SpellLists.SlotBox"/>:
/// the panel line (name on row 18, "can memorize:" from row 19) only when a class shows, each class row's heading at
/// column 1 from row 20 and its numbers (the word of <c>:028e</c> through Str, two characters at most) at columns 20,
/// 23, 26, 29, 32. The program prints a space where the slot byte is 0; the Client leaves the cell empty.
/// </summary>
public class CotabSlotBoxProgramTests
{
    private static string? Fixture()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cotab", "memorize-oracle.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (Fixture() is null)
                Skip = "needs tests/fixtures-private/cotab/memorize-oracle.json";
        }
    }

    [OracleFact]
    public void Slot_box_matches_tpov_009d_05d4()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Fixture()!));
        int n = 0, shown = 0;
        var fails = new List<string>();
        var text = new GameText();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("kind").GetString() != "slotbox")
                continue;
            var rec = Convert.FromHexString(k.GetProperty("creatures")[0].GetProperty("record").GetString()!);
            var c = new EclCharacter(rec, 0x1A6, CreatureLayout.Cotab);
            var res = k.GetProperty("result");
            var counts = res.GetProperty("counts").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var lines = SpellLists.SlotBox(c, text, (l, cls) => (short)counts[cls * 5 + l - 1]);
            var want = new List<string>();
            foreach (var call in res.GetProperty("calls").EnumerateArray())
            {
                if (call[0].GetString() == "panel")
                {
                    want.Add($"1,18 name");
                    want.Add($"1,19 panel");
                    continue;
                }
                string t = call[4].GetString()!;
                int col = call[1].GetInt32(), row = call[2].GetInt32();
                if (t == " ")
                    continue; // the program's blank cell
                want.Add(col == 1 ? $"1,{row} heading" : $"{col},{row} {t}");
                if (call[3].GetInt32() != 10)
                    fails.Add($"case {n}: colour {call[3].GetInt32()}");
            }
            var got = lines.Select((l, i) => i == 0 ? $"{l.Column},{l.Row} name" : i == 1 ? $"{l.Column},{l.Row} panel"
                : l.Column == 1 ? $"1,{l.Row} heading" : $"{l.Column},{l.Row} {l.Text}").ToList();
            bool any = res.GetProperty("al").GetInt32() != 0;
            if (!any)
            {
                // nothing drawn by the program; the Client asks CampSpells.HasSlots before it draws the box
                if (want.Count != 0 || got.Count != 2)
                    fails.Add($"case {n}: no class shows, yet {string.Join(" | ", want)} / {string.Join(" | ", got)}");
            }
            else
            {
                shown++;
                if (string.Join(" | ", got) != string.Join(" | ", want))
                    fails.Add($"case {n}: {string.Join(" | ", got)}  vs  {string.Join(" | ", want)}");
            }
            n++;
        }
        Assert.True(n >= 60 && shown >= 30, $"{n} cases, {shown} with a box");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(10)));
    }
}
