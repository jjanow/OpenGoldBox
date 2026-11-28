using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// View's menu 0x21AED against the program: the fixture <c>program-v1.3/camp_menu.json</c> (private, from
/// <c>tools/scripts/por_campmenu_oracle.py</c>, kind "view") holds generated characters (items, memorised bytes, coins,
/// NPC / in-play / status bytes) in every interface state DS:49F3, run through the loop with the menu routine scripted
/// and Items 0x21F32, Spells 0x239D6, Trade 0x23190 and Drop 0x234E1 trapped. <see cref="FightItemScreens.ViewEntries"/>
/// must offer the same entries (the menu line's hotkeys) on every pass, each key must run the entry it names, and the
/// page 0x21084 must be drawn again exactly after the keys of <see cref="FightItemScreens.RedrawsViewPage"/>.
/// </summary>
public class ViewMenuProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "camp_menu.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/camp_menu.json";
        }
    }

    private static char Letter(ViewEntry e) => e switch
    {
        ViewEntry.Items => 'I', ViewEntry.Spells => 'S', ViewEntry.Trade => 'T', ViewEntry.Drop => 'D', _ => 'E',
    };

    [OracleFact]
    public void View_0x21AED_offers_and_runs_the_program_s_entries()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, passes = 0;
        var lines = new HashSet<string>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("kind").GetString() != "view")
                continue;
            n++;
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!));
            for (int i = 0; i < k.GetProperty("items").GetInt32(); i++)
                c.Items.Add(new byte[0x3F]);
            byte context = (byte)k.GetProperty("context").GetInt32();
            string line = new([.. FightItemScreens.ViewEntries(c, context).Select(Letter)]);
            var want = new List<string>();
            var got = new List<string>();
            foreach (var x in k.GetProperty("log").EnumerateArray())
            {
                if (x.TryGetProperty("hot", out var hot))
                {
                    passes++;
                    lines.Add(hot.GetString()!);
                    char key = (char)x.GetProperty("key").GetInt32();
                    want.Add("M" + hot.GetString() + " " + key);
                    got.Add("M" + line + " " + key);
                    var entry = key switch
                    {
                        'I' => ViewEntry.Items, 'S' => ViewEntry.Spells, 'T' => ViewEntry.Trade, 'D' => ViewEntry.Drop, _ => ViewEntry.Exit,
                    };
                    if (entry != ViewEntry.Exit)
                    {
                        got.Add("C:" + entry switch
                        {
                            ViewEntry.Items => "items", ViewEntry.Spells => "spells", ViewEntry.Trade => "trade", _ => "dropMoney",
                        });
                        if (FightItemScreens.RedrawsViewPage(entry))
                            got.Add("page");
                    }
                }
                else if (x.TryGetProperty("call", out var call))
                    want.Add("C:" + call.GetString());
                else if (x.TryGetProperty("page", out _) && want.Count > 0)
                    want.Add("page"); // the first page is drawn on entry, before any pass
            }
            if (string.Join(" / ", want) != string.Join(" / ", got))
                fails.Add($"case {n} (context {context}):\n  program {string.Join(" / ", want)}\n  engine  {string.Join(" / ", got)}");
        }
        Assert.True(n >= 400 && passes > 700 && lines.Count >= 8, $"{n} cases, {passes} passes, {lines.Count} lines");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(8)));
    }
}
