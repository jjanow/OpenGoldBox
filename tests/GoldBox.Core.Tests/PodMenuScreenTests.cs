using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's menu widgets (PoD <c>tpov_0108:1009</c>, <c>:2254</c>, <c>:1d45</c> with the rows <c>:1726</c>, <c>:192d</c>,
/// <c>:19cb</c>) against DOSBox-X screens: the private fixtures <c>pod/dosbox-v1.10/menu-widgets</c> (text cells with
/// ink and paper, <c>tools/scripts/pod_screen_cells.py --colours</c>; recipe in the folder's README). The texts come
/// from the screens; the model must put them at the same cells in the same colours (lit: ink 0 on 15; words and rows
/// 10; hotkeys 15; prompt and labels 13). docs/re/pod-start-menu.md section 9.
/// </summary>
public class PodMenuScreenTests
{
    private static readonly string? Dir = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", "menu-widgets");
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
                Skip = "needs the private fixtures pod/dosbox-v1.10/menu-widgets";
        }
    }

    /// <summary>The shot's rows: text and colours (40 cells each, blank rows blank).</summary>
    private static (string[] Text, string[] Colours) Shot(string name)
    {
        var text = Enumerable.Repeat(new string(' ', 40), 25).ToArray();
        var col = Enumerable.Repeat(string.Concat(Enumerable.Repeat("00", 40)), 25).ToArray();
        foreach (var line in File.ReadAllLines(Path.Combine(Dir!, name + ".txt")))
        {
            int row = int.Parse(line[..2]);
            if (line[2] == '|')
                text[row] = line[3..].PadRight(40);
            else
                col[row] = line[3..];
        }
        return (text, col);
    }

    private static void Rows(string name, PodScreen screen, params int[] rows) => Rows(name, screen, 0, 39, rows);

    private static void Rows(string name, PodScreen screen, int from, int to, params int[] rows)
    {
        var (text, col) = Shot(name);
        foreach (int r in rows)
            for (int c = from; c <= to; c++)
            {
                var cell = screen[c, r];
                string want = col[r].Substring(2 * c, 2);
                // a blank cell reads as one colour (ink 0, the paper); the model's blank keeps its ink
                string got = cell.Glyph == 0x20 ? $"0{cell.Paper:x}" : $"{cell.Ink:x}{cell.Paper:x}";
                Assert.True(text[r][c] == cell.Char && want == got,
                    $"{name} row {r} column {c}: '{cell.Char}' {got}, DOSBox-X '{text[r][c]}' {want}");
            }
    }

    private static List<PodListEntry> Entries(string name, int left, int top, int bottom, params int[] labelRows)
    {
        var (text, _) = Shot(name);
        var list = new List<PodListEntry>();
        for (int r = top; r <= bottom; r++)
        {
            string t = text[r][left..39].TrimEnd();
            if (t.Length == 0)
                break;
            list.Add(new PodListEntry(t, labelRows.Contains(r)));
        }
        return list;
    }

    [ScreenFact]
    public void Party_menu_list_and_menu_line_match_DOSBox_X_tpov_0108_1d45_PoD()
    {
        foreach (var (shot, down) in new[] { ("pm", false), ("pm_down", true) })
        {
            var s = PodMenuState.StartUp();
            s.ShowFirst(0);
            var list = Entries("pm", 9, 12, 0x16);
            var l = new PodListWindow(s, "", "Select", 9, 12, 0x26, 0x16, list, false, 0, 0, true);
            if (down)
                l.Key(0, 0x50);
            var screen = new PodScreen();
            screen.Apply(l.Draws);
            Rows(shot, screen, 1, 38, 12, 13, 14, 15, 16, 17, 22);
            Rows(shot, screen, 24);
        }
    }

    [ScreenFact]
    public void Race_list_with_label_and_exit_word_matches_DOSBox_X_tpov_0108_1d45_PoD()
    {
        foreach (var (shot, down) in new[] { ("race", false), ("race_down", true) })
        {
            var s = PodMenuState.StartUp();
            s.ShowFirst(0);
            var list = Entries("race", 1, 2, 0x16, 2);
            var l = new PodListWindow(s, "", "Select", 1, 2, 0x26, 0x16, list, true, 0, 1, true);
            if (down)
                l.Key(0, 0x50);
            var screen = new PodScreen();
            screen.Apply(l.Draws);
            Rows(shot, screen, 1, 38, 2, 3, 4, 5, 6, 7, 8, 9, 22);
            Rows(shot, screen, 24);
        }
    }

    [ScreenFact]
    public void Yes_no_question_matches_DOSBox_X_tpov_0108_2254_PoD()
    {
        var (text, _) = Shot("page");
        string prompt = text[24][..14]; // the question with its trailing space, in front of the words
        foreach (var (shot, right) in new[] { ("page", false), ("page_no", true) })
        {
            var s = PodMenuState.StartUp();
            var y = new PodYesNo(s, prompt, 0);
            if (right)
                y.Key(0, 0x4D);
            Assert.Null(y.Answer);
            var screen = new PodScreen();
            screen.Apply(y.Draws);
            Rows(shot, screen, 24);
        }
    }

    [ScreenFact]
    public void Train_refusal_on_the_bottom_line_matches_DOSBox_X_root_54b0_PoD()
    {
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_POD_DIR");
        var ovr = dir is null ? null : Directory.EnumerateFiles(dir).FirstOrDefault(f =>
            Path.GetFileName(f).Equals("GAME.OVR", StringComparison.OrdinalIgnoreCase));
        if (ovr is null)
            return; // the refusal's text comes from the game (GOLDBOX_POD_DIR)
        var bytes = File.ReadAllBytes(ovr);
        int at = GoldBox.Data.Pod.PodTextCatalog.Overlay["Hall.NotEnoughXp"]; // the length byte
        string text = System.Text.Encoding.Latin1.GetString(bytes, at + 1, bytes[at]);
        var screen = new PodScreen();
        screen.Apply(PodBottomLine.Shown(text, 14)); // PodTraining's refusal: root:54b0(text, 14, 0)
        Rows("train_refusal", screen, 24);
        Assert.Equal(900, PodBottomLine.DelayMs(9));
    }
}
