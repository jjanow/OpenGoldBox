using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's town screens under DOSBox-X (s176 lane H3, display :65, EGA, the <c>shop</c> save: the bowyer, stock set 3)
/// against <see cref="PodTownScreens"/>: the private fixtures <c>pod/dosbox-v1.10/town/shop_*.txt</c> are the screens'
/// text cells (<c>tools/scripts/pod_screen_cells.py</c>; the font folds case, so the text is upper case). Checked: the
/// shop menu PoD <c>tpov_0052:071e</c> (empty pool, then pooled), Buy's list PoD <c>tpov_0052:00d2</c> (names PoD
/// <c>tpov_00ec:0484</c>, prices) and funds PoD <c>tpov_0052:0020</c>, View's menu PoD <c>tpov_00aa:0c9d</c>, the
/// Items page PoD <c>tpov_00aa:1067</c> (entries and rows), the money Take list PoD <c>tpov_00b5:0b93</c>.
/// </summary>
public class PodTownScreenTests
{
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

    /// <summary>PoD <c>tpov_0052:071e</c>: the menu with the pool empty and after Pool.</summary>
    [ScreenFact]
    public void Shop_menu_tpov_0052_071e_PoD()
    {
        var ds = Ds();
        var words = PodTownScreens.Words(ds, PodTownScreens.ShopWords);
        string Line(bool money) => Up(PodTownScreens.MenuLine("", PodTownScreens.ShopEntries(money).Select(k => words[k])));
        Assert.Equal(Line(false), Screen("shop_menu")[24].TrimEnd());
        Assert.Equal(Line(true), Screen("shop_pooled")[24].TrimEnd());
    }

    /// <summary>PoD <c>tpov_0052:00d2</c> / <c>:0020</c>: stock set 3's rows (last id first), price class 16, the funds.</summary>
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
            Assert.Equal(Up(PodTownScreens.BuyRow(item, name, 16)), screen[1 + i].Substring(1, 30));
        }
        Assert.True(string.IsNullOrWhiteSpace(screen[1 + ids.Count][1..39]));
        var binky = Member(1);
        var (personal, pooled) = PodTownScreens.Funds(Cs52(0), Cs52(0x10), binky.Word(0x14B), 0);
        Assert.Equal(Up(personal), screen[20].Substring(1, personal.Length));
        Assert.Equal(Up(pooled), screen[21].Substring(1, pooled.Length));
        var exit = PodTownScreens.Words(ds, PodTownScreens.ViewWords)[PodTownScreens.ViewExit];
        Assert.Equal(Up(PodTownScreens.Text(ds, PodTownScreens.BuyHeading) + PodTownScreens.Text(ds, PodTownScreens.BuyWords)
            + " " + exit), screen[24].TrimEnd());
    }

    /// <summary>PoD <c>tpov_00aa:0c9d</c> / <c>:1067</c>: Binky's View menu and Items page in the shop (mode 1).</summary>
    [ScreenFact]
    public void View_and_items_menus_tpov_00aa_0c9d_PoD()
    {
        var ds = Ds();
        var binky = Member(1);
        var view = PodTownScreens.Words(ds, PodTownScreens.ViewWords);
        Assert.Equal(Up(PodTownScreens.MenuLine("", PodTownScreens.ViewEntries(binky, 1).Select(k => view[k]))),
            Screen("shop_view")[24].TrimEnd());
        var items = PodTownScreens.Words(ds, PodTownScreens.ItemsWords).Append(view[PodTownScreens.ViewExit]).ToArray();
        var entries = PodTownScreens.ItemsEntries(binky, 1, 0, 0, false).Append(items.Length - 1);
        var screen = Screen("shop_items");
        Assert.Equal(Up(PodTownScreens.MenuLine("", entries.Select(k => items[k]))), screen[24].TrimEnd());
        var rows = PodTownScreens.ItemRows(binky, w => PodItemNames.Word(ds, w), detect: false);
        for (int i = 0; i < rows.Count; i++)
            Assert.Equal(Up(rows[i]).TrimEnd(), screen[5 + i].Substring(1, rows[i].Length).TrimEnd());
        Assert.True(string.IsNullOrWhiteSpace(screen[5 + rows.Count][1..39]));
    }

    /// <summary>PoD <c>tpov_00aa:0041</c>: Binky's character page (rows 1..22 inside the frame) as DOSBox-X drew it.</summary>
    [ScreenFact]
    public void Character_page_tpov_00aa_0041_PoD()
    {
        var recalc = PodProgram.RecalcFor(Support.PodData.Dir!)!;
        var ovr = File.ReadAllBytes(FileOf("GAME.OVR"));
        var cs = PodCharacterPageProgramTests.Cs(ovr, 0x23891);
        var ec = PodCharacterPageProgramTests.Cs(ovr, 0x33E9E);
        var binky = Member(1);
        var draws = PodCharacterPage.Page(binky, at => PodTownScreens.Text(recalc.D, at & 0xFFFF), cs, ec(0xBA8), ec(0xB1F),
            ec(0x1C1F), 1, x =>
            {
                recalc.Stat(x, 0);
                return recalc.Equipment(x.Record);
            }, x => recalc.Movement(x.Record, x.Items, x.Effects, 0),
            it => PodItemNames.Compose(it, w => PodItemNames.Word(recalc.D, w), detect: false));
        var grid = Enumerable.Range(0, 25).Select(_ => Enumerable.Repeat(' ', 40).ToArray()).ToArray();
        foreach (var d in draws)
        {
            if (d.Clear)
                continue;
            if (d.Text is null)
            {
                for (int y = d.Row; y <= d.Row2; y++)
                    for (int x = d.Col; x <= d.Col2; x++)
                        grid[y][x] = ' ';
                continue;
            }
            for (int i = 0; i < d.Text.Length && d.Col + i < 39; i++)
                grid[d.Row][d.Col + i] = char.ToUpperInvariant(d.Text[i]);
        }
        var screen = Screen("shop_view");
        for (int row = 1; row <= 22; row++)
            Assert.Equal(screen[row].Substring(1, 38), new string(grid[row], 1, 38));
    }

    /// <summary>PoD <c>tpov_00b5:0b93</c>: after Pool, the Take list shows the pooled platinum.</summary>
    [ScreenFact]
    public void Take_list_tpov_00b5_0b93_PoD()
    {
        var ds = Ds();
        var party = Enumerable.Range(1, 6).Select(Member).ToList();
        var pool = new uint[3];
        PodMoney.Pool(party, pool);
        var rows = PodTownScreens.TakeRows(pool, k => PodTownScreens.Text(ds, PodTownScreens.CoinNames + 11 * k));
        var screen = Screen("shop_take");
        for (int i = 0; i < rows.Count; i++)
            Assert.Equal(Up(rows[i]), screen[2 + i].Substring(2, rows[i].Length));
        var exit = PodTownScreens.Words(ds, PodTownScreens.ViewWords)[PodTownScreens.ViewExit];
        Assert.Equal(Up(PodTownScreens.Text(ds, PodTownScreens.TakeHeading) + PodTownScreens.Text(ds, PodTownScreens.TakeWords)
            + " " + exit), screen[24].TrimEnd());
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
