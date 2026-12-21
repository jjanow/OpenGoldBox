using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Krynn's MOONS on the shell's camp line (<see cref="CokMoonsShell"/>, <see cref="CampRules.Ruleset"/>): offered for the
/// CoK rules profile only, before EXIT, its own hotkey; its page reads the moons' cells (<see cref="CokMoons"/>).
/// </summary>
public class CokMoonsShellTests
{
    private sealed class Ui(params int?[] answers) : IShellUi
    {
        private readonly Queue<int?> _answers = new(answers);
        public List<IReadOnlyList<string>> Words { get; } = [];
        public List<ShellMenuKeys> Keys { get; } = [];
        public List<IReadOnlyList<string>> Pages { get; } = [];

        public int? MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys)
        {
            Words.Add(words);
            Keys.Add(keys);
            return _answers.Dequeue();
        }

        public void TextPage(IReadOnlyList<string> lines) => Pages.Add(lines);
        public bool YesNo(string prompt) => false;
        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => throw new InvalidOperationException("keys expected");
        public void Print(string text, bool clearFirst) { }
        public void WaitKey() => throw new NotSupportedException();
        public void Pause(int milliseconds) => throw new NotSupportedException();
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => throw new NotSupportedException();
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? ChooseMember(string prompt) => throw new NotSupportedException();
        public long? Amount(string prompt, long max) => throw new NotSupportedException();
        public string InputText(string prompt, int maxLength) => throw new NotSupportedException();
    }

    private static CampRules Rules(List<string> log, IReadOnlyList<ShellRulesetCommand> extra) => new()
    {
        Save = () => log.Add("save"),
        Load = () => { log.Add("load"); return true; },
        View = () => log.Add("view"),
        Magic = () => { log.Add("magic"); return false; },
        Rest = () => { log.Add("rest"); return false; },
        Alter = () => log.Add("alter"),
        Fix = () => { log.Add("fix"); return false; },
        RestOffered = () => true,
        Ruleset = extra,
    };

    [Fact]
    public void Moons_sits_before_exit_for_the_cok_profile_and_runs_its_page()
    {
        var memory = new EclMemory();
        CokMoons.Start(memory);
        var log = new List<string>();
        var ui = new Ui(7, 2, 8);                                          // MOONS, VIEW, EXIT
        var rules = Rules(log, CokMoonsShell.CampCommands("cok-1.2", ui, memory));
        Assert.False(ShellCamp.Run(ui, rules));
        Assert.Equal(["SAVE", "LOAD", "VIEW", "MAGIC", "REST", "ALTER", "FIX", "MOONS", "EXIT"], ui.Words[0]);
        Assert.Equal("SLVMRAFOE", ui.Keys[0].Hotkeys);
        Assert.Equal(7, ui.Keys[1].Lit);                                   // back with MOONS lit
        Assert.Single(ui.Pages);
        Assert.Equal(["view"], log);
        Assert.Equal(2, ui.Keys[2].Lit);                                   // VIEW lit after it
    }

    [Fact]
    public void Other_profiles_get_no_moons()
    {
        var ui = new Ui((int?)null);
        Assert.Empty(CokMoonsShell.CampCommands("cotab-1.3", ui, new EclMemory()));
        Assert.Empty(CokMoonsShell.CampCommands(null, ui, new EclMemory()));
        ShellCamp.Run(ui, Rules([], []));
        Assert.Equal(ShellCamp.Words, ui.Words[0]);
    }

    [Fact]
    public void The_page_reads_phases_and_days_to_the_change_within_40_columns()
    {
        var memory = new EclMemory();
        CokMoons.Start(memory);                                            // all at high sanction (2), counters 0
        memory.Write((ushort)(CokMoons.PhaseCellBase + CokMoons.Lunitari), 0);
        memory.Write((ushort)(CokMoons.CounterCellBase + CokMoons.Solinari), 8);     // at its limit: changes next midnight
        Assert.Equal(1, CokMoonsShell.DaysToChange(memory, CokMoons.Solinari));
        Assert.Equal(2, CokMoonsShell.DaysToChange(memory, CokMoons.Lunitari));
        Assert.Equal(7, CokMoonsShell.DaysToChange(memory, CokMoons.Nuitari));
        var page = CokMoonsShell.Page(memory);
        Assert.All(page, l => Assert.True(l.Length <= 40, l));
        Assert.Contains(page, l => l.Contains("CHANGES IN 1 DAY") && !l.Contains("DAYS"));
        Assert.Contains(page, l => l.Contains(CokMoonsShell.Effect(0)));
    }

    /// <summary>
    /// The new game (tpov_0061:005b / :0843): on Curse's cells, CoK adds the level word $4CF4 = 3 and the three moons at
    /// high sanction with their day counters 0 (<see cref="PorGame.CokStartCells"/>, which <see cref="PorGame.CotabNewGame"/>
    /// runs for a CoK folder).
    /// </summary>
    [Fact]
    public void A_cok_new_game_starts_at_level_3_with_full_moons()
    {
        var m = new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Cok12);
        m.Write(0x4CFC, 5); // a counter left over: the new game's clear leaves 0, Start writes it
        PorGame.CokStartCells(m);
        Assert.Equal(3, m.Read(PorGame.CokDifficultyCell));
        Assert.Equal([2, 2, 2], new[] { 1, 2, 3 }.Select(r => (int)CokMoons.Phase(m, r)));
        Assert.Equal([0, 0, 0], new[] { 1, 2, 3 }.Select(n => (int)CokMoons.Counter(m, n)));
    }
}
