using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's town screens under DOSBox-X (s176 lane H3, display :65, EGA, the <c>shop</c> save: the bowyer, stock set 3)
/// against <see cref="PodTownScreens"/> and <see cref="PodShop"/>: the private fixtures <c>pod/dosbox-v1.10/town/shop_*.txt</c>
/// are the screens' text cells (<c>tools/scripts/pod_screen_cells.py</c>; the font folds case, so the text is upper
/// case). Checked: Buy's rows PoD <c>tpov_0052:00d2</c> (names PoD <c>tpov_00ec:0484</c>, prices), View's menu PoD
/// <c>tpov_00aa:0c9d</c>, the Items page PoD <c>tpov_00aa:1067</c> (entries and rows). The shop menu, the funds lines and
/// the money Take list are the shell's since backlog step 18b merge step 8 (not compared).
/// </summary>
public class PodTownScreenTests
{
    // The program's screen text, to compare the rules' lists with the DOSBox-X dumps (moved from PodTownScreens s210:
    // only this test used them; the shell draws its own menus and pages).
    /// <summary>A horizontal menu's bottom line: the heading, then the entries' words with a space between.</summary>
    private static string MenuLine(string heading, IEnumerable<string> words) => heading + string.Join(" ", words);

    /// <summary>The Items page's item rows (from row 5, column 1): each item's name with the Ready column (PoD
    /// <c>tpov_00ec:0484</c> with the column flag), in list order.</summary>
    private static IReadOnlyList<string> ItemRows(EclCharacter c, Func<int, string> word, bool detect) =>
        c.Items.Select(it => PodItemNames.Compose(it, word, detect, column: true)).ToList();

    private static readonly string? Dir = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", "town");
            if (Directory.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class ScreenFactAttribute : FactAttribute
    {
        public ScreenFactAttribute()
        {
            if (Dir is null)
                Skip = "needs the private fixtures pod/dosbox-v1.10/town";
            else if (!Support.PodData.Present)
                Skip = Support.PodData.SkipReason;
        }
    }

    private static string[] Screen(string name)
    {
        var rows = Enumerable.Repeat(new string(' ', 40), 25).ToArray();
        foreach (var line in File.ReadLines(Path.Combine(Dir!, name + ".txt")))
        {
            int bar = line.IndexOf('|');
            rows[int.Parse(line[..bar])] = line[(bar + 1)..].PadRight(40);
        }
        return rows;
    }

    private static string Up(string s) => s.ToUpperInvariant();

    private static Func<int, byte> Ds() => PodProgram.RecalcFor(Support.PodData.Dir!)!.D;

    private static string FileOf(string name) =>
        Directory.EnumerateFiles(Support.PodData.Dir!).First(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Slot A's member n (CHRDATAn.SAV and its 63-byte items, in file order).</summary>
    private static EclCharacter Member(int n)
    {
        var c = new EclCharacter(File.ReadAllBytes(FileOf($"CHRDATA{n}.SAV")), 0x1FE, CreatureLayout.Pod);
        var thg = File.ReadAllBytes(FileOf($"CHRDATA{n}.THG"));
        for (int at = 0; at + 63 <= thg.Length; at += 63)
            c.Items.Add(thg.AsSpan(at, 63).ToArray());
        return c;
    }

    private static string Cs52(int at)
    {
        var ovr = File.ReadAllBytes(FileOf("GAME.OVR"));
        int b = 0x5BFC + at;
        return Encoding.Latin1.GetString(ovr, b + 1, ovr[b]);
    }

    /// <summary>PoD <c>tpov_0052:00d2</c>: stock set 3's rows (last id first), names and prices at class 16 (the rule
    /// <see cref="PodShop.BuyRow"/>; the list's window and the funds lines are the shell's since merge step 8).</summary>
    [ScreenFact]
    public void Buy_list_tpov_0052_00d2_PoD()
    {
        var ds = Ds();
        var program = PodProgram.Open(Support.PodData.Dir!)!;
        var templates = new PodGameDirectory(Support.PodData.Dir!).ItemTemplates()!;
        var ids = PodShopStock.Ids(program, 3).Reverse().ToList();
        var screen = Screen("shop_buy");
        Assert.Equal(11, ids.Count);
        for (int i = 0; i < ids.Count; i++)
        {
            var item = new byte[63];
            templates.AsSpan((ids[i] - 1) * 17, 17).CopyTo(item.AsSpan(0x2E));
            string name = PodItemNames.Compose(item, w => PodItemNames.Word(ds, w), detect: false);
            Assert.Equal(Up(PodShop.BuyRow(item, name, 16)), screen[1 + i].Substring(1, 30));
        }
        Assert.True(string.IsNullOrWhiteSpace(screen[1 + ids.Count][1..39]));
    }

    /// <summary>PoD <c>tpov_00aa:0c9d</c> / <c>:1067</c>: Binky's View menu and Items page in the shop (mode 1).</summary>
    [ScreenFact]
    public void View_and_items_menus_tpov_00aa_0c9d_PoD()
    {
        var ds = Ds();
        var binky = Member(1);
        var view = PodTownScreens.Words(ds, PodTownScreens.ViewWords);
        Assert.Equal(Up(MenuLine("", PodTownScreens.ViewEntries(binky, 1).Select(k => view[k]))),
            Screen("shop_view")[24].TrimEnd());
        var items = PodTownScreens.Words(ds, PodTownScreens.ItemsWords).Append(view[PodTownScreens.ViewExit]).ToArray();
        var entries = PodTownScreens.ItemsEntries(binky, 1, 0, 0, false).Append(items.Length - 1);
        var screen = Screen("shop_items");
        Assert.Equal(Up(MenuLine("", entries.Select(k => items[k]))), screen[24].TrimEnd());
        var rows = ItemRows(binky, w => PodItemNames.Word(ds, w), detect: false);
        for (int i = 0; i < rows.Count; i++)
            Assert.Equal(Up(rows[i]).TrimEnd(), screen[5 + i].Substring(1, rows[i].Length).TrimEnd());
        Assert.True(string.IsNullOrWhiteSpace(screen[5 + rows.Count][1..39]));
    }

    /// <summary>PoD's sheet rule (<see cref="PodSheet"/>, the engine's page since merge step 9) on Binky: its values are
    /// the ones the program's page <c>tpov_00aa:0041</c> showed under DOSBox-X (the layout is the shell's).</summary>
    [ScreenFact]
    public void Pod_sheet_values_are_the_DOSBox_page_s()
    {
        var recalc = PodProgram.RecalcFor(Support.PodData.Dir!)!;
        var binky = Member(1);
        var sheet = PodSheet.Of(binky, at => PodTownScreens.Text(recalc.D, at & 0xFFFF), 1, x =>
            {
                recalc.Stat(x, 0);
                return recalc.Equipment(x.Record);
            }, x => recalc.Movement(x.Record, x.Items, x.Effects, 0),
            it => PodItemNames.Compose(it, w => PodItemNames.Word(recalc.D, w), detect: false));
        var screen = string.Join("\n", Screen("shop_view"));
        string I(long v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
        foreach (var s in new[] { sheet.Name, sheet.Status, sheet.Race, sheet.Class, sheet.Damage, I(sheet.Hp) + "/" + I(sheet.HpMax),
                     sheet.Weapon ?? "", sheet.Armour ?? "" })
            Assert.Contains(s.ToUpperInvariant(), screen);
    }

}

/// <summary>
/// The View menu's entries PoD <c>tpov_00aa:0c9d</c> (with Lay PoD <c>tpov_00aa:3249</c> and Cure PoD
/// <c>tpov_00aa:32af</c>) and the Items page's PoD <c>tpov_00aa:1067</c> (<see cref="PodTownScreens.ViewEntries"/>,
/// <see cref="PodTownScreens.ItemsEntries"/>) against the program under unicorn (tools/scripts/pod_menus_oracle.py;
/// private fixture pod/program-v1.10/pod_menus.json, 600 cases).
/// </summary>
public class PodMenusProgramTests
{
    private static readonly string? FixturePath = PodFixture.Find("program-v1.10", "pod_menus.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/pod_menus.json";
        }
    }

    /// <summary>PoD <c>tpov_00aa:0c9d</c> / <c>:1067</c>: every case's entries equal the program's.</summary>
    [OracleFact]
    public void Pod_view_and_items_entries_match_the_program()
    {
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var ch = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x1FE, CreatureLayout.Pod);
            ch.Items.AddRange(c.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)));
            if (c.GetProperty("effect").ValueKind == System.Text.Json.JsonValueKind.Number)
                ch.Effects.Add([(byte)c.GetProperty("effect").GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
            byte mode = (byte)c.GetProperty("mode").GetInt32();
            var view = c.GetProperty("view_entries").EnumerateArray().Select(x => x.GetInt32()).ToList();
            Assert.True(view.SequenceEqual(PodTownScreens.ViewEntries(ch, mode)), $"case {n}: view");
            var items = c.GetProperty("items_entries").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var mine = ch.Items.Count == 0 ? [] : PodTownScreens.ItemsEntries(ch, mode, (byte)c.GetProperty("g1").GetInt32(),
                (byte)c.GetProperty("g13").GetInt32(), c.GetProperty("fight").GetInt32() != 0);
            Assert.True(items.SequenceEqual(mine), $"case {n}: items [{string.Join(",", items)}] vs [{string.Join(",", mine)}]");
            n++;
        }
        Assert.Equal(600, n);
    }
}
