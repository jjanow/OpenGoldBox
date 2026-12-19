using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's start-menu screens under DOSBox-X (s176, display :64, EGA) against what the Core produces: the private
/// fixtures <c>pod/dosbox-v1.10/start-menu/*.txt</c> are the screens' text cells, read by
/// <c>tools/scripts/pod_screen_cells.py</c> (each 8 × 8 cell matched with the font 8X8D0 block 201; the font folds
/// case, so the text is upper case). The DS image comes from <c>level_stats.json</c>. Checked: the party menu's list
/// (no party; a party with the global byte 0x2F set, Train and H on), Create's race / gender / class / alignment lists
/// (as text in order: rows and columns are the shell's own, s193), and the training outcome. (The icon editor's
/// screens went with PoD's own editor, merge step 11: the shell's editor runs it.)
/// </summary>
public class PodStartMenuScreenTests
{
    private static readonly string? Dir = Find("dosbox-v1.10", "start-menu");
    private static readonly string? DsFile = Find("program-v1.10", "level_stats.json");

    private static string? Find(string a, string b)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", a, b);
            if (File.Exists(p) || Directory.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class ScreenFactAttribute : FactAttribute
    {
        public ScreenFactAttribute()
        {
            if (Dir is null || DsFile is null)
                Skip = "needs the private fixtures pod/dosbox-v1.10/start-menu and pod/program-v1.10/level_stats.json";
        }
    }

    private static byte[] Ds()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(DsFile!));
        return Convert.FromHexString(doc.RootElement.GetProperty("ds").GetString()!);
    }

    /// <summary>The screen's 25 rows of 40 cells (blank rows filled in).</summary>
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

    private static string Pascal(byte[] ds, int at) => Encoding.Latin1.GetString(ds, at + 1, ds[at]);

    private static string Up(string s) => s.ToUpperInvariant();

    /// <summary>The screen's text lines inside the frame (rows 1–22), trimmed, blank rows left out: what it lists, in
    /// order, with no position (the layout is the shell's own, s193).</summary>
    private static List<string> Lines(string[] screen) =>
        screen[1..23].Select(r => r[1..39].Trim()).Where(t => t.Length > 0).ToList();

    /// <summary>The screen's last text lines are <paramref name="items"/>, in order, with nothing after them (the lines
    /// above are the title or the party list).</summary>
    private static void Lists(string[] screen, IReadOnlyList<string> items)
    {
        var lines = Lines(screen);
        Assert.True(lines.Count >= items.Count, string.Join(" / ", lines));
        Assert.Equal(items.Select(Up), lines.Skip(lines.Count - items.Count));
    }

    private static IReadOnlyList<string> MenuNames(byte[] ds) =>
        Enumerable.Range(0, PodStartMenu.Count).Select(k => Pascal(ds, PodStartMenu.Names + PodStartMenu.Stride * k)).ToList();

    [ScreenFact]
    public void Party_menu_lists_tpov_0075_011f_PoD()
    {
        var ds = Ds();
        var names = MenuNames(ds);
        var none = PodStartMenu.Listed(PodStartMenu.Enabled(false, 0)).Select(k => names[k]).ToList();
        Lists(Screen("menu_empty"), none);
        var party = PodStartMenu.Listed(PodStartMenu.Enabled(true, 0)).Select(k => names[k]).ToList();
        Lists(Screen("m_party"), party);
        // slot A loaded with $0030 (global byte 0x2F) = 1: Train and H on
        var train = PodStartMenu.Listed(PodStartMenu.Enabled(true, 1)).Select(k => names[k]).ToList();
        Assert.Equal(11, train.Count);
        Lists(Screen("menu_train_on"), train);
    }

    [ScreenFact]
    public void Create_lists_tpov_0075_06df_PoD()
    {
        var ds = Ds();
        var races = Enumerable.Range(0, PodCharacterCreation.RaceCount)
            .Select(i => PodCharacterCreation.Name(ds, PodCharacterCreation.RaceNames, 9, i)!).ToList();
        Lists(Screen("c_race"), races);
        var genders = Enumerable.Range(0, 2).Select(i => PodCharacterCreation.Name(ds, PodCharacterCreation.GenderNames, 7, i)!).ToList();
        Lists(Screen("c_gender"), genders);
        var create = new PodCharacterCreation(ds, _ => 0, new NoRules());
        create.PickRace(5); // human
        var classes = create.ClassChoices().Select(c => PodCharacterCreation.Name(ds, PodCharacterCreation.ClassNames, 27, c)!).ToList();
        Lists(Screen("c_class"), classes);
        create.PickGender(0);
        create.PickClass(create.ClassChoices()[1]); // fighter, the second entry
        var aligns = create.AlignmentChoices().Select(a => PodCharacterCreation.Name(ds, PodCharacterCreation.AlignmentNames, 17, a)!).ToList();
        Lists(Screen("c_align"), aligns);
    }

    private sealed class TrainCalls : IPodTrainingCalls
    {
        public IReadOnlyList<(int Class, int Level)>? Lines;
        public bool Gate() => true;
        public void Refused(PodTraining.Refusal why) => throw new InvalidOperationException(why.ToString());
        public bool Ask(EclCharacter c, IReadOnlyList<(int Class, int Level)> lines)
        {
            Lines = lines;
            return true;
        }
        public void Congratulated() { }
        public (int Spell, bool More) Learn(EclCharacter c) => (0, false);
        public bool HasEffect(EclCharacter c, byte id) => true;
        public void AddEffect(EclCharacter c, byte id) { }
    }

    [ScreenFact]
    public void Train_page_and_level_up_tpov_0075_4638_PoD()
    {
        // slot A's first member with 9,000,000 experience, $0030 = 1: Train, Binky, Yes (DOSBox-X s176)
        var ds = Ds();
        var rec = Convert.FromHexString(File.ReadAllText(Path.Combine(Dir!, "train_binky_record.hex")).Trim());
        var c = new EclCharacter(rec, 0x1FE);
        var page = Screen("train_page");
        string name = Encoding.Latin1.GetString(c.Record, 1, c.Record[0]);
        Assert.Contains(Up(name) + " WILL BECOME:", page[4]);
        var calls = new TrainCalls();
        byte hp = c.Record[0x1FC];
        var rng = new TurboPascalRandom(0);
        var (_, trained) = new PodTraining(ds).Train(c, false, m => rng.Next((ushort)m), _ => { }, calls);
        Assert.True(trained);
        Assert.Single(calls.Lines!);
        var (cls, level) = calls.Lines![0];
        string className = Pascal(ds, PodTraining.ClassNames + 27 * cls);
        Assert.Contains($"A LEVEL {level} {Up(className)}", page[5]);
        Assert.Equal(hp + 1, c.Record[0x1FC]); // the party list after: 89 to 90
    }

    private sealed class NoRules : IPodCreationRules
    {
        public void AddEffect(EclCharacter c, byte id) { }
        public void ThiefSkills(EclCharacter c) { }
        public void Saves(EclCharacter c) { }
        public void ClericSlots(EclCharacter c) { }
        public void ClassRecalc(EclCharacter c) { }
        public void Page(EclCharacter c) { }
        public void AbilityRolled(EclCharacter c, int ability) { }
        public void ItemsGiven(EclCharacter c) { }
    }
}
