using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Dkk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>Death Knights of Krynn in the shell (<see cref="DkkModule"/>): its saves, the start menu's reset and its title.</summary>
public sealed class DkkModuleTests
{
    private static readonly Lazy<string> ModuleDir =
        new(() => TestImportCache.Import("dkk-module", DkkData.Dir!, importer: (g, o) => DkkImporter.Import(g, o)).Dir);

    private sealed class Rig : IDisposable
    {
        public readonly ScriptRunner Runner = new();
        public readonly DirectoryInfo Temp = Directory.CreateTempSubdirectory("goldbox-dkk-client-");
        public readonly ClientPlayer Player;
        public readonly PorGame Game;

        public Rig(string? save = null)
        {
            var content = GameModule.OpenContent(ModuleDir.Value);
            PorGame? game = null;
            Player = new ClientPlayer(Runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
            Player.Saves = new SaveBook(new ClientSettings(), Temp.FullName);
            Player.SaveFolder = Temp.FullName;
            game = Game = PorGame.LoadDkkSave(content, PorViewArt.Load(content), save ?? Path.Combine(ModuleDir.Value, "saves", "a.json"),
                new PorPlayer(Player, Player, Player, Player, QuickFight: true, Qol: Player.Qol), 1);
        }

        public void Dispose()
        {
            Runner.Dispose();
            Temp.Delete(true);
        }
    }

    [DkkFact]
    public void Camp_menu_and_autosave_write_the_programs_modes_and_read_back()
    {
        using var rig = new Rig();
        rig.Game.Memory.GameMode = 4;
        rig.Game.Memory.Party!.Members[0].Hp = 300;
        Assert.Null(rig.Player.SaveKrynn('B', rig.Game, "camp"));
        Assert.Null(rig.Player.SaveKrynn('C', rig.Game, "menu"));
        Assert.NotNull(rig.Player.WriteAutosave(rig.Player.CokSnapshot('1')!, '1', "step"));
        Assert.Equal(4, rig.Game.Memory.GameMode);
        foreach (var (slot, mode) in new[] { ('b', 2), ('c', 0), ('1', 2) })
        {
            var path = rig.Player.Saves!.PathOf(slot) ?? throw new InvalidOperationException("no save " + slot);
            Assert.Equal(mode, DkkEngineSave.ToPty(GoldBox.Data.Module.Por.PorEngineSave.Read(path))[DkkSaveGame.OffMode]);
            using var again = new Rig(path);
            Assert.Equal(300, again.Game.Memory.Party!.Members[0].Hp);
            Assert.Equal(rig.Game.Memory.Party.Members.Select(m => m.Name), again.Game.Memory.Party.Members.Select(m => m.Name));
            Assert.NotEqual("UNREADABLE", rig.Player.Saves.Describe(slot, path).Area);
        }
        Assert.Same(ModuleShell.Of(GameProfiles.Dkk), ModuleShell.Of(rig.Game.Memory));
        Assert.True(rig.Player.Resources.CokItemNames);
    }

    /// <summary>PROGRAM 0's menu (<c>tpov_0061:010b</c>): Drop of the last member resets the game once, and the area loop starts over.</summary>
    [DkkFact]
    public void Dropping_the_last_member_in_a_hall_resets_the_game()
    {
        using var rig = new Rig();
        var g = rig.Game;
        var party = g.Memory.Party!;
        party.Members.RemoveRange(1, party.Members.Count - 1);
        int resets = 0;
        var answers = new Queue<object?>([HallEntry.Delete, 0, 0]);
        var flow = new PartyMenuFlow(q => HallAnswers.Answer(q, answers.Count > 0 ? answers.Dequeue() : throw new OperationCanceledException()),
            new PartyMenuTexts(null, rig.Player.Resources), null, null, new PorRoster(Path.Combine(rig.Temp.FullName, "por")), 1)
        {
            Cok = new CokMenuHooks
            {
                Load = _ => throw new InvalidOperationException(),
                Save = (_, _) => null,
                PartyGone = x => { resets++; x.DkkReset(); },
                Hall = g,
            },
            Resources = rig.Player.Resources,
        };
        Assert.Throws<OperationCanceledException>(flow.Run);
        Assert.Empty(party.Members);
        Assert.Equal(1, resets);
        Assert.True(g.Vm.RestartArea);
        Assert.Equal(0, g.Memory.ReadByteAt(0x4BF2));
    }

    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    /// <summary><c>tpov_002c:051c</c>: 5, 5, 5 and 20 s, then the credits until a key; a key during a picture shows the credits.</summary>
    [Fact]
    public void The_title_waits_as_the_program_and_a_key_goes_to_the_credits_first()
    {
        var t = new DkkTitle();
        t.Advance(TimeSpan.Zero);
        foreach (var (at, step) in new[] { (4, DkkTitleStep.Logo), (5, DkkTitleStep.Picture), (10, DkkTitleStep.Name), (15, DkkTitleStep.Party),
            (34, DkkTitleStep.Party), (35, DkkTitleStep.Credits), (5000, DkkTitleStep.Credits) })
        {
            t.Advance(at * Second);
            Assert.Equal(step, t.Step);
        }
        t.Key(5001 * Second);
        Assert.Equal(DkkTitleStep.Done, t.Step);

        t = new DkkTitle();
        t.Key(Second);
        Assert.Equal(DkkTitleStep.Credits, t.Step);
        t.Key(2 * Second);
        Assert.Equal(DkkTitleStep.Done, t.Step);
    }

    [DkkFact]
    public void The_title_has_its_pictures_and_all_twenty_credit_lines()
    {
        var content = GameModule.OpenContent(ModuleDir.Value);
        var texts = content.ModuleTexts()!;
        var art = new ClientArt(content, PorViewArt.Load(content), new ScreenPalette(), PorArtChoice.Dos);
        var screen = new DkkTitleScreen(art.CotabIntroBlocks(), [0, 0, 0, 0, 0], new TextFont(new byte[177 * 8]),
            i => texts.GetValueOrDefault(DkkTextCatalog.CreditKey + i), () => { }, () => TimeSpan.Zero);
        Assert.False(screen.Empty);
        Assert.All(DkkTitle.CreditLines, l => Assert.InRange(l.Column + texts[DkkTextCatalog.CreditKey + l.Text].Length, 1, 39));
        Assert.Equal(Enumerable.Range(0, DkkTitle.CreditTexts), DkkTitle.CreditLines.Select(l => l.Text));
    }
}
