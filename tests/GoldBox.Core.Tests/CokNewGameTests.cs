using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's new game (<see cref="PorGame.CokNewGame"/>, the start-up <c>tpov_0061:005b</c>): the start menu's Add with no
/// Load builds it, and Begin enters the area loop as a new game. The shipped <c>SAVGAMA.DAT</c> is the program's own
/// write of that state from the start menu (six members added, DS:4B49 = 0), so the writer on our new game with the same
/// party gives it back up to the name slots (<c>GOLDBOX_COK_DIR</c>; skipped without).
/// </summary>
public sealed class CokNewGameTests
{
    private static readonly Lazy<string> Module =
        new(() => TestImportCache.Import("cok-module", CokData.Dir!, importer: (g, o) => CokImporter.Import(g, o)).Dir);

    private static PorPlayer Player() => new(new ScriptedEclHost { AnswerFallback = new Random(1) },
        new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new NoUi());

    private static (PorGame Game, byte[] Shipped) NewGameWithShippedParty()
    {
        var content = GameModule.OpenContent(Module.Value);
        string save = Path.Combine(CokData.Dir!, "SAVGAMA.DAT");
        var party = PorGame.LoadCokSave(content, PorViewArt.Load(content), save, Player(), 1).Memory.Party!;
        var g = PorGame.CokNewGame(content, PorViewArt.Load(content), party, Player(), 1);
        return (g, File.ReadAllBytes(save));
    }

    [CokFact]
    public void The_new_game_written_from_the_start_menu_is_the_shipped_save()
    {
        var (g, shipped) = NewGameWithShippedParty();
        Assert.Equal((7, 13, 0), (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Position.Facing));
        Assert.Equal(3, g.Memory.Read(PorGame.CokDifficultyCell));
        g.Memory.GameMode = 0; // the start menu's DS:4B49 := 0 while it runs
        var files = g.SaveCok('A');
        Assert.Equal(shipped[..CokSaveGame.OffNames], files.Savgam[..CokSaveGame.OffNames]);
    }

    [CokFact]
    public void Begin_after_add_starts_script_36_as_a_new_game()
    {
        var (g, _) = NewGameWithShippedParty();
        Assert.Equal(0, g.Memory.Read(0x4BF2));
        var trace = new ListTraceSink();
        g.Vm.Trace = trace;
        g.RunSotsbBegin();
        // the loop's $4BF2 = 0 case starts script 36 (the opening), which moves on by itself (to the overland, 16)
        Assert.Equal("36", trace.Events.First(e => e.Kind == "restore").Fields["script"]);
        Assert.NotEqual(EclStopReason.Fault, g.EntryRun.Reason);
    }

    private sealed class NoUi : IAreaUi
    {
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }
}
