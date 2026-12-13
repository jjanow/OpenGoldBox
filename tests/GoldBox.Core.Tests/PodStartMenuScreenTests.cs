using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's start-menu screens under DOSBox-X (s176, display :64, EGA) against what the Core produces: the private
/// fixtures <c>pod/dosbox-v1.10/start-menu/*.txt</c> are the screens' text cells, read by
/// <c>tools/scripts/pod_screen_cells.py</c> (each 8 × 8 cell matched with the font 8X8D0 block 201; the font folds
/// case, so the text is upper case), and two reduced screens (<c>.bin</c>, 320 × 200 EGA indices) of Modify's name
/// field. The DS image comes from <c>level_stats.json</c>. Checked: the party menu's list (no party; a party with the
/// global byte 0x2F set, Train and H on), Create's race / gender / class / alignment lists, the icon editor's labels and
/// its menu lines with the words <see cref="PodIconEditor.Words"/> keeps, Add's marked name, Modify's name colours.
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

    private static void List(string[] screen, int row, int col, IReadOnlyList<string> items, int last)
    {
        for (int i = 0; i < items.Count; i++)
            Assert.Equal(Up(items[i]), screen[row + i].Substring(col, items[i].Length));
        for (int r = row + items.Count; r <= last; r++)
            Assert.True(string.IsNullOrWhiteSpace(screen[r][1..39]), $"row {r} not blank: {screen[r]}");
    }

    private static IReadOnlyList<string> MenuNames(byte[] ds) =>
        Enumerable.Range(0, PodStartMenu.Count).Select(k => Pascal(ds, PodStartMenu.Names + PodStartMenu.Stride * k)).ToList();

    [ScreenFact]
    public void Party_menu_lists_tpov_0075_011f_PoD()
    {
        var ds = Ds();
        var names = MenuNames(ds);
        var none = PodStartMenu.Listed(PodStartMenu.Enabled(false, 0)).Select(k => names[k]).ToList();
        List(Screen("menu_empty"), PodStartMenu.FirstRow, PodStartMenu.Column, none, PodStartMenu.LastRow);
        var party = PodStartMenu.Listed(PodStartMenu.Enabled(true, 0)).Select(k => names[k]).ToList();
        List(Screen("m_party"), PodStartMenu.FirstRow, PodStartMenu.Column, party, PodStartMenu.LastRow);
        // slot A loaded with $0030 (global byte 0x2F) = 1: Train and H on
        var train = PodStartMenu.Listed(PodStartMenu.Enabled(true, 1)).Select(k => names[k]).ToList();
        Assert.Equal(11, train.Count);
        List(Screen("menu_train_on"), PodStartMenu.FirstRow, PodStartMenu.Column, train, PodStartMenu.LastRow);
        Assert.StartsWith("SELECT", Screen("menu_empty")[24]);
    }

    [ScreenFact]
    public void Create_lists_tpov_0075_06df_PoD()
    {
        var ds = Ds();
        var races = Enumerable.Range(0, PodCharacterCreation.RaceCount)
            .Select(i => PodCharacterCreation.Name(ds, PodCharacterCreation.RaceNames, 9, i)!).ToList();
        List(Screen("c_race"), 3, 3, races, 22);
        var genders = Enumerable.Range(0, 2).Select(i => PodCharacterCreation.Name(ds, PodCharacterCreation.GenderNames, 7, i)!).ToList();
        List(Screen("c_gender"), 3, 3, genders, 22);
        var create = new PodCharacterCreation(ds, _ => 0, new NoRules());
        create.PickRace(5); // human
        var classes = create.ClassChoices().Select(c => PodCharacterCreation.Name(ds, PodCharacterCreation.ClassNames, 27, c)!).ToList();
        List(Screen("c_class"), 3, 3, classes, 22);
        create.PickGender(0);
        create.PickClass(create.ClassChoices()[1]); // fighter, the second entry
        var aligns = create.AlignmentChoices().Select(a => PodCharacterCreation.Name(ds, PodCharacterCreation.AlignmentNames, 17, a)!).ToList();
        List(Screen("c_align"), 3, 3, aligns, 22);
    }

    [ScreenFact]
    public void Icon_editor_screens_tpov_0075_3d36_PoD()
    {
        var ds = Ds();
        var icon = Screen("c_icon");
        Assert.Equal("OLD", icon[6].Substring(8, 3));
        Assert.Equal("READY   ACTION", icon[10].Substring(3, 14));
        Assert.Equal("NEW", icon[12].Substring(8, 3));
        Assert.Equal("READY   ACTION", icon[16].Substring(3, 14));
        var rec = new byte[0x1FE];
        rec[PodIconEditor.Size] = 2; // the fighter's size (large) as captured
        var ed = new PodIconEditor(new EclCharacter(rec, 0x1FE));
        string Line()
        {
            var words = Pascal(ds, PodIconEditor.MenuLines + PodIconEditor.MenuLineSize * (int)ed.State).Split(' ');
            return Up(string.Join(" ", ed.Words.Select(w => words[w])));
        }
        void Expect(string screen) => Assert.Equal(Screen(screen)[24].TrimEnd(), Line());
        Expect("c_icon");
        ed.Key(0, false);
        Expect("i_parts");
        ed.Key(0, false);
        Expect("i_step");
        ed.Key(3, false);
        ed.Key(2, false);
        Expect("i_main2");
        ed.Key(1, false);
        Expect("i_col1");
        ed.Key(7, false);
        ed.Key(2, false);
        Expect("i_col2");
        ed.Key(7, false);
        ed.Key(3, false);
        Expect("i_size");
    }

    [ScreenFact]
    public void Add_marks_the_picked_name_tpov_0075_34c0_PoD()
    {
        Assert.Equal("TESTER", Screen("a_list")[2].Substring(1, 6));
        Assert.Equal("* TESTER", Screen("a_list2")[2].Substring(1, 8));
        Assert.StartsWith("ADD FROM WHERE? POOLS SECRET EXIT", Screen("a_src")[24]);
    }

    [ScreenFact]
    public void Modify_name_field_colours_tpov_0075_2526_PoD()
    {
        var rec = new byte[0x1FE];
        rec[0] = 6;
        Encoding.Latin1.GetBytes("TESTER").CopyTo(rec, 1);
        byte Colour(byte[] px, int row, int col) =>
            Enumerable.Range(0, 64).Select(i => px[(row * 8 + i / 8) * 320 + col * 8 + i % 8]).Max();
        var lit = File.ReadAllBytes(Path.Combine(Dir!, "modify_name_lit.bin"));
        var draws = PodModifyField.Draw(PodModify.NameField, true, rec, 1);
        Assert.Equal(13, draws[1].Args[2]);
        Assert.Equal(15, draws[2].Args[2]);
        Assert.Equal(15, Colour(lit, 1, 1)); // the cursor's character
        for (int c = 2; c <= 6; c++)
            Assert.Equal(13, Colour(lit, 1, c));
        var unlit = File.ReadAllBytes(Path.Combine(Dir!, "modify_name_unlit.bin"));
        Assert.Equal(10, PodModifyField.Draw(PodModify.NameField, false, rec, 1)[0].Args[2]);
        for (int c = 1; c <= 6; c++)
            Assert.Equal(10, Colour(unlit, 1, c));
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
        Assert.Equal(Up(name) + " WILL BECOME:", page[4].Substring(4, name.Length + 13));
        var calls = new TrainCalls();
        byte hp = c.Record[0x1FC];
        var rng = new TurboPascalRandom(0);
        var (_, trained) = new PodTraining(ds).Train(c, false, m => rng.Next((ushort)m), _ => { }, calls);
        Assert.True(trained);
        Assert.Single(calls.Lines!);
        var (cls, level) = calls.Lines![0];
        string className = Pascal(ds, PodTraining.ClassNames + 27 * cls);
        Assert.Equal($"A LEVEL {level} {Up(className)}", page[5].Substring(10, 10 + level.ToString().Length + className.Length - 1).TrimEnd());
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
