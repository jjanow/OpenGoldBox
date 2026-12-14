using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Core.Tests;

/// <summary>
/// The shell's Alter (<see cref="ShellAlter"/>, backlog step 18b merge step 3): one line ORDER DROP SPEED ICON LEVEL ANIM
/// EXIT asked through <see cref="IShellUi"/> on every game, the speed, level and animation as the game's rules
/// (<see cref="SpeedRule"/>, <see cref="DifficultyRule"/>, <see cref="AnimationRule"/>).
/// </summary>
public class ShellAlterTests
{
    private sealed class Ui(params int?[] answers) : IShellUi
    {
        private readonly Queue<int?> _answers = new(answers);
        public List<ShellMenuKeys> Keys { get; } = [];
        public List<IReadOnlyList<string>> Words { get; } = [];
        public List<string> Printed { get; } = [];

        public int? MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys)
        {
            Keys.Add(keys);
            Words.Add(words);
            return _answers.Dequeue();
        }

        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => throw new InvalidOperationException("keys expected");
        public void Print(string text, bool clearFirst) => Printed.Add(text);
        public void WaitKey() => throw new NotSupportedException();
        public void Pause(int milliseconds) => throw new NotSupportedException();
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => throw new NotSupportedException();
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? ChooseMember(string prompt) => throw new NotSupportedException();
        public long? Amount(string prompt, long max) => throw new NotSupportedException();
        public bool YesNo(string prompt) => throw new NotSupportedException();
        public string InputText(string prompt, int maxLength) => throw new NotSupportedException();
        public void TextPage(IReadOnlyList<string> lines) => throw new NotSupportedException();
    }

    private static AlterRules Rules(EclMemory m, List<string> log, bool level = true) => new()
    {
        Order = () => log.Add("order"),
        Drop = () => log.Add("drop"),
        Icon = () => log.Add("icon"),
        Speed = SpeedRule.Pod(m),
        ShowSpeed = s => log.Add($"speed {s}"),
        Level = level ? DifficultyRule.Pod(m) : null,
        Animation = AnimationRule.Memory(m),
        MemberKey = k => log.Add($"member {k}"),
    };

    [Fact]
    public void The_line_is_the_1992_games_and_each_word_runs_its_entry()
    {
        var m = new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Pod110);
        var log = new List<string>();
        // ORDER, DROP, ICON, a member key, Escape
        var ui = new Ui(0, 1, 3, ShellMenuKeys.Member(0x50), null);
        ShellAlter.Run(ui, Rules(m, log));
        Assert.Equal(["ORDER", "DROP", "SPEED", "ICON", "LEVEL", "ANIM", "EXIT"], ui.Words[0]);
        Assert.All(ui.Keys, k => Assert.True(k.Members));
        Assert.Equal(["order", "drop", "icon", "member 80"], log);

        // No level rule (a module that forbids it): no LEVEL word; EXIT is then word 5.
        var ui2 = new Ui(5);
        ShellAlter.Run(ui2, Rules(m, log, level: false));
        Assert.Equal(["ORDER", "DROP", "SPEED", "ICON", "ANIM", "EXIT"], ui2.Words[0]);
    }

    [Fact]
    public void Speed_steps_within_0_to_9_by_words_and_arrows()
    {
        var m = new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Pod110);
        m.PodGlobals[PodGameSpeed.SpeedGlobal] = 0;
        var log = new List<string>();
        // SPEED; at 0: SLOWER EXIT, Up (slower); at 1: FASTER (0); at 0: Down (faster: stays 0); EXIT (1); Alter EXIT (6)
        var ui = new Ui(2, ShellAlter.SpeedUp, 0, ShellAlter.SpeedDown, 1, 6);
        ShellAlter.Run(ui, Rules(m, log));
        Assert.Equal(["SLOWER", "EXIT"], ui.Words[1]);
        Assert.Equal(["FASTER", "SLOWER", "EXIT"], ui.Words[2]);
        Assert.Equal(0, m.PodGlobals[PodGameSpeed.SpeedGlobal]);
        Assert.Equal(["speed 0", "speed 1", "speed 0", "speed 0"], log);
        m.PodGlobals[PodGameSpeed.SpeedGlobal] = 9;
        Assert.Equal([0, 2], ShellAlter.SpeedOffered(9));
        SpeedRule.Pod(m).Slower();
        Assert.Equal(9, m.PodGlobals[PodGameSpeed.SpeedGlobal]);
    }

    [Fact]
    public void Level_lights_the_current_level_sets_the_pick_and_the_line_comes_back_on_level()
    {
        var m = new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Pod110);
        m.PodGlobals[PodDifficulty.DifficultyGlobal] = 2; // SQUIRE (PoD's 1..5)
        var log = new List<string>();
        // LEVEL, CHAMPION; LEVEL, Escape; LEVEL, a member key; EXIT
        var ui = new Ui(4, 4, 4, null, 4, ShellMenuKeys.Member(0x47), 6);
        ShellAlter.Run(ui, Rules(m, log));
        Assert.Equal(ShellAlter.LevelWords, ui.Words[1]);
        Assert.Equal(1, ui.Keys[1].Lit);                  // SQUIRE lit
        Assert.Equal(4, ui.Keys[2].Lit);                  // Alter again with LEVEL lit
        Assert.Equal(4, ui.Keys[3].Lit);                  // CHAMPION lit
        Assert.Equal(5, m.PodGlobals[PodDifficulty.DifficultyGlobal]);
        Assert.Equal(["member 71"], log);                 // the member key kept the level
        Assert.Equal(DifficultyLevel.Champion, DifficultyRule.Pod(m).Get());
    }

    [Fact]
    public void Anim_flips_the_animation_byte()
    {
        var m = new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Pod110);
        var log = new List<string>();
        var ui = new Ui(5, 5, 5, 6);
        ShellAlter.Run(ui, Rules(m, log));
        Assert.Equal(0, m.CotabAnimationOn);
        Assert.Equal(["ANIMATION OFF", "ANIMATION ON", "ANIMATION OFF"], ui.Printed);
        Assert.Equal(5, ui.Keys[1].Lit);
    }

    [Fact]
    public void Member_answers_round_trip_the_front_ends_codes()
    {
        foreach (int code in new[] { 0x47, 0x50, -2, -4, -100, -103 })
        {
            Assert.True(ShellMenuKeys.IsMember(ShellMenuKeys.Member(code), out int back));
            Assert.Equal(code, back);
        }
        Assert.False(ShellMenuKeys.IsMember(-1, out _));
        Assert.False(ShellMenuKeys.IsMember(null, out _));
        Assert.False(ShellMenuKeys.IsMember(ShellAlter.SpeedUp, out _));
    }
}
