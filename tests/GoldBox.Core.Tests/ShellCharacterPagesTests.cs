using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Core.Tests;

/// <summary>The shell's creation (<see cref="ShellCreate"/>) and Modify (<see cref="ShellModify"/>) on made-up rules: the
/// order of the questions and what reaches the rules.</summary>
public class ShellCharacterPagesTests
{
    private sealed class Ui(params object?[] answers) : IShellUi
    {
        private readonly Queue<object?> _a = new(answers);
        public List<string> Asked { get; } = [];
        private object? Next(string q)
        {
            Asked.Add(q);
            return _a.Dequeue();
        }

        public int? PickPage(string title, IReadOnlyList<string> rows) => (int?)Next(title);
        public bool SheetQuestion(EclCharacter member, ShellSheet sheet, string question) => (bool)Next(question)!;
        public ShellModifyAnswer ModifyPage(ShellModifyPage page) =>
            (ShellModifyAnswer)Next($"{page.Field} {page.Words[0]} {page.Lit}")!;
        public int? IconMenu(ShellIconPage page) => (int?)Next("icon");
        public bool IconQuestion(ShellIconPage page, string question) => (bool)Next(question)!;
        public string InputText(string prompt, int maxLength) => (string)Next(prompt)!;
        public bool YesNo(string prompt) => (bool)Next(prompt)!;

        public void Print(string text, bool clearFirst) => throw new NotSupportedException();
        public void WaitKey() => throw new NotSupportedException();
        public void Pause(int milliseconds) => throw new NotSupportedException();
        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => throw new NotSupportedException();
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? ChooseMember(string prompt) => throw new NotSupportedException();
        public long? Amount(string prompt, long max) => throw new NotSupportedException();
        public void TextPage(IReadOnlyList<string> lines) => throw new NotSupportedException();
    }

    private static CreateRules Rules(List<string> log, EclCharacter c) => new()
    {
        Races = ["ELF", "HUMAN"], PickRace = i => log.Add("race " + i),
        Genders = ["MALE", "FEMALE"], PickGender = i => log.Add("gender " + i),
        Classes = () => ["FIGHTER"], PickClass = i => log.Add("class " + i),
        Alignments = () => ["TRUE NEUTRAL"], PickAlignment = i => log.Add("alignment " + i),
        Roll = () => log.Add("roll"), Character = () => c, Sheet = x => new ShellSheet { Name = x.Name },
        NameAccepted = n => !char.IsDigit(n[0]),
        SetName = n => { c.Name = n; log.Add("name " + n); },
        Portrait = _ => log.Add("portrait"), IconDone = _ => log.Add("icon"), Save = () => log.Add("save"),
    };

    private static EclCharacter Character() => new(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);

    [Fact]
    public void Creation_asks_in_order_and_saves()
    {
        var log = new List<string>();
        var ui = new Ui(1, 0, 0, 0, true, false, "", "9LIVES", "Ann", null, true, true);
        Assert.True(ShellCreate.Run(ui, Rules(log, Character())));
        Assert.Equal(["race 1", "gender 0", "class 0", "alignment 0", "roll", "roll", "name Ann", "portrait", "icon", "save"], log);
        Assert.Equal([ShellCreate.PickRace, ShellCreate.PickGender, ShellCreate.PickClass, ShellCreate.PickAlignment,
            ShellCreate.RollAgain, ShellCreate.RollAgain, ShellModify.NamePrompt, ShellModify.NamePrompt, ShellModify.NamePrompt,
            "icon", ShellIcon.OkQuestion, "SAVE ANN? "], ui.Asked);
    }

    [Fact]
    public void A_deity_list_is_asked_between_class_and_alignment_when_the_game_gives_one()
    {
        // CoK's cleric (tpov_00a4:0ec8): the deity page after the class, before the alignment; an empty list skips it
        var log = new List<string>();
        var rules = Rules(log, Character()) with { Deities = () => ["MISHAKAL", "PALADINE"], PickDeity = i => log.Add("deity " + i) };
        var ui = new Ui(1, 0, 0, 1, 0, false, "Ann", null, true, true);
        Assert.True(ShellCreate.Run(ui, rules));
        Assert.Equal(["race 1", "gender 0", "class 0", "deity 1", "alignment 0", "roll", "name Ann", "portrait", "icon", "save"], log);
        Assert.Equal(ShellCreate.PickDeity, ui.Asked[3]);
        log.Clear();
        Assert.True(ShellCreate.Run(new Ui(1, 0, 0, 0, false, "Ann", null, true, true), Rules(log, Character()) with { Deities = () => [] }));
        Assert.DoesNotContain(log, l => l.StartsWith("deity", StringComparison.Ordinal));
    }

    [Fact]
    public void Exit_on_a_list_or_no_to_save_writes_nothing()
    {
        var log = new List<string>();
        Assert.False(ShellCreate.Run(new Ui(1, null), Rules(log, Character())));
        Assert.Equal(["race 1"], log);
        Assert.False(ShellCreate.Run(new Ui(1, 0, 0, 0, false, "Ann", null, true, false), Rules(log, Character())));
        Assert.DoesNotContain("save", log);
    }

    [Fact]
    public void Modify_moves_to_a_clicked_field_renames_and_keeps_the_names_arrows_out()
    {
        int field = 0;
        var log = new List<string>();
        int[] order = [0, 1, 2, 3, 4, 5, ShellSheetPage.NameField, ShellSheetPage.HpField]; // SotSB's and PoD's order
        var rules = new ModifyRules
        {
            Field = () => order[field], Sheet = () => new ShellSheet { Name = "X" }, SetName = n => log.Add("name " + n),
            Press = k =>
            {
                if (k == ModifyKey.Down)
                    field = (field + 1) % 8;
                else
                    log.Add(k.ToString());
                return k is ModifyKey.Keep or ModifyKey.Exit;
            },
        };
        static ShellModifyAnswer K(ModifyKey k) => new(k);
        var ui = new Ui(K(ModifyKey.Right), new ShellModifyAnswer(ModifyKey.Other, ShellSheetPage.NameField), K(ModifyKey.Left),
            new ShellModifyAnswer(ModifyKey.Other, Rename: true), "Bea", new ShellModifyAnswer(ModifyKey.Other, ShellSheetPage.HpField),
            K(ModifyKey.Left), K(ModifyKey.Keep));
        ShellModify.Run(ui, Character(), rules);
        Assert.Equal(["Right", "name Bea", "Left", "Keep"], log);
        Assert.Equal(["0 RAISE 0", "0 RAISE ", "7 RENAME 0", "7 RENAME ", ShellModify.NamePrompt, "7 RENAME ", "6 RAISE 0", "6 RAISE "], ui.Asked);
    }
}
