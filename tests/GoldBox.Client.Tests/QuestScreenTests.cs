using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>The quest page behind the journal (POR-Q3; docs/journal.md "Quests").</summary>
public class QuestScreenTests
{
    private static readonly TextFont Font = new(new byte[177 * 8]);

    private static Quest Q(string id, QuestState s, QuestCount? c = null) => new(id, id.ToUpperInvariant(), s, "NEXT " + id, c);

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    [Fact]
    public void What_was_told_is_kept_in_the_save_and_gone_with_a_new_game()
    {
        QolSaveSections a = new(), b = new();
        QuestLog log = new(), other = new();
        log.Follow(() => null, a);
        other.Follow(() => null, b);
        log.Printed("THE SLUMS"); // no game running: nothing is read
        Assert.Empty(log.Told);
        log.Hear("THE SLUMS NEED CLEARING");
        log.Hear("THE NOMADS");
        log.Hear("THE NOMADS");
        var save = a.Attach(Blank());
        b.Restore(save);
        Assert.Equal(["nomads", "slums"], other.Told.Order());
        b.Reset();
        Assert.Empty(other.Told);
        Assert.Null(b.Attach(Blank()).Qol);
    }

    [Fact]
    public void Open_ones_come_first_and_the_blocks_last()
    {
        var rows = QuestScreen.Rows([Q("a", QuestState.Settled), Q("b", QuestState.Report), Q("c", QuestState.Open, new(3, 25))],
            [new("THE SLUMS", new(3, 25)), new("KUTO'S WELL", null)]);
        Assert.Equal(["C 3 OF 25", "B DONE", "A PAID", "BLOCK: THE SLUMS 3 OF 25", "BLOCK: KUTO'S WELL CLEARED"], rows.Select(r => $"{r.Left} {r.Right}"));
    }

    [Fact]
    public void Every_line_fits_the_page()
    {
        foreach (int v in new[] { 0, 1, 9, 128, 253, 254, 255 })
        {
            int Cell(int at) => at is 0x4A8C or 0x4A96 or 0x4AB9 ? 255 : at is >= 0x4A97 and <= 0x4A9B ? (v == 9 ? 255 : 254) : v;
            var rows = QuestScreen.Rows(PorQuests.List(Cell, _ => true), PorQuests.Blocks(Cell));
            Assert.True(rows.Count >= 15);
            Assert.All(rows, r => Assert.True(r.Left.Length + 1 + r.Right.Length <= 37, r.Left + r.Right));
            Assert.All(rows, r => Assert.True(QuestScreen.Wrap(r.Next) is { Count: <= 3 } l && l.All(x => x.Length <= 37), r.Next));
        }
    }

    [Fact]
    public void The_page_scrolls_and_goes_back_with_keys_pad_and_mouse()
    {
        var host = new HostStub();
        var screen = new QuestScreen(Font, host, () => [.. Enumerable.Range(0, 20).Select(i => Q("q" + i, QuestState.Open))], () => []);
        var input = new ActionInput(InputBindings.Defaults());
        var f = new IndexedFrame(320, 200);
        Press(screen, input, GameAction.MenuDown);
        Assert.Equal(1, screen.Selected);
        Press(screen, input, GameAction.MenuRight);
        Assert.Equal(16, screen.Selected);
        screen.Draw(f, input);
        Assert.Null(screen.MapClick(new ScreenClick(20, 3 * 8 + 2, false)));
        Assert.Equal(2, screen.Selected); // the first row shown
        Assert.Equal(GameAction.Cancel, screen.MapClick(new ScreenClick(20, 3 * 8 + 2, true)));
        Press(screen, input, GameAction.Cancel);
        Assert.Equal(1, host.Pops);
        new QuestScreen(Font, host, () => [], () => []).Draw(f, input); // none yet
    }

    [Fact]
    public void The_journal_opens_it_with_view_and_a_click_and_stays_the_journal()
    {
        var host = new HostStub();
        var journal = new JournalScreen(Font, host, new JournalLog());
        Assert.Same(journal, JournalWithQuests.Of(journal, Font, host, new QuestLog())); // no Pool of Radiance: no quests
        var screen = new JournalWithQuests(journal, Font, host, () => new QuestScreen(Font, host, () => [], () => []));
        var input = new ActionInput(InputBindings.Defaults());
        screen.Draw(new IndexedFrame(320, 200), input);
        Assert.Equal(GameAction.View, screen.MapClick(new ScreenClick(20, JournalWithQuests.Line * 8 + 3, false)));
        Assert.Equal(GameAction.Cancel, screen.MapClick(new ScreenClick(20, JournalWithQuests.Line * 8 + 3, true)));
        Press(screen, input, GameAction.View);
        Assert.IsType<QuestScreen>(Assert.Single(host.Pushed));
        Press(screen, input, GameAction.Cancel);
        Assert.Equal(1, host.Pops);
    }

    /// <summary>The page on a module imported with the Amiga disks: the clerk's offers of its own script are heard in a running game,
    /// kept in its save, and listed with its cells.</summary>
    [PorAmigaFact]
    public void The_page_works_on_a_module_with_the_Amiga_disks()
    {
        var content = GameModule.OpenContent(TestImportCache.ClientModule(
            PorData.Dir!, PorAmigaData.Dir));
        Assert.Contains(PorAmigaArt.Variant, content.Modules.Main.Manifest.Art!.Variants);
        int disk = Enumerable.Range(1, 8).First(d => content.LoadBlock(d, PorQuests.CouncilScript) is not null);
        var council = content.LoadBlock(disk, PorQuests.CouncilScript)!;
        var game = PorGame.NewGame(content, PorViewArt.Load(content), new Core.Ecl.EclParty(), new PorPlayer(new Core.Ecl.ScriptedEclHost(),
            new Core.Game.ScriptedEncounterUi(), new Core.Game.RecordingCombatRunner(), null!), 1);
        var log = new QuestLog();
        QolSaveSections qol = new();
        log.Follow(() => game, qol);
        Assert.Same(game, log.Game);
        game.Vm.LoadScriptBlock(council, PorQuests.CouncilScript, disk);
        foreach (int at in new[] { 0xA8B6, 0xA8F7, 0xA927, 0xAB26, 0xAB89, 0xABCB, 0xAC2C, 0xAC63 })
        {
            var rig = new PatchRig(Core.Ecl.Profiles.EclProfiles.Default, "por", PorQuests.CouncilScript, council, repaired: false);
            rig.RunAt(at, 1);
            rig.Host.Calls.ForEach(log.Printed);
        }
        Assert.Equal(8, log.Told.Count);
        Assert.Equal(8, qol.Attach(Blank()).Qol!["quests"]!["told"]!.AsArray().Count);

        game.Memory.Write(0x4ABB, 12);
        var quests = PorQuests.List(a => game.Memory.Read((ushort)a), log.Told.Contains);
        Assert.Equal(8, quests.Count);
        Assert.Equal("12 OF 25", quests.Single(q => q.Id == "slums").Count!.ToString());
        var frame = new IndexedFrame(320, 200);
        var art = PorViewArt.Load(content);
        new QuestScreen(art.Font, new HostStub(), () => quests, () => PorQuests.Blocks(a => game.Memory.Read((ushort)a)))
            .Draw(frame, new ActionInput(InputBindings.Defaults()));
        Assert.True(frame.Pixels.ToArray().Distinct().Count() > 1);
    }

    private static EngineSaveDocument Blank() => new()
    {
        FormatVersion = EngineSaveDocument.CurrentFormatVersion, Module = null!, Vm = "", Memory = [], Position = null!, Script = null!,
    };

    private sealed class HostStub : IScreenHost
    {
        public int Pops;
        public List<IScreen> Pushed { get; } = [];
        public void Push(IScreen screen) => Pushed.Add(screen);
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }
}
