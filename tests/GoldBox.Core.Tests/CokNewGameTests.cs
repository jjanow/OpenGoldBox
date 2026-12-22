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

    /// <summary>
    /// The 3D view stands on SKY 252's cobblestones (<c>tpov_010b:0184</c>, DS:4B76 non-zero), under DOS's and the Amiga's art, not on
    /// Pools' flat ground (DOSBox-X s232: script 32 at 7,13).
    /// </summary>
    [CokFact]
    public void The_3d_view_draws_the_sky_pictures()
    {
        var (g, _) = NewGameWithShippedParty();
        g.Loop.SetMap(g.Content.LoadMap(1, 32) ?? g.Content.LoadMap(2, 32) ?? g.Content.LoadMap(3, 32) ?? throw new InvalidOperationException("no map 32"));
        g.Memory.Write(g.Memory.Profile.Cells.ViewFlag, 1);
        var f = new IndexedFrame(88, 88);
        g.DrawView(f, 0, 0, areaMap: false);
        var sky = g.Content.Picture("SKY", 252)![0];
        int row = sky.Height - 1; // the view's last row is the picture's last
        for (int x = 0; x < 88; x++)
            if (sky.Items[0][row * sky.Width + x] is var c && c != IndexedFrame.MaskColour)
                Assert.Equal(c, f[x, 87]);
        Assert.True(Enumerable.Range(0, 88).Select(x => f[x, 87]).Distinct().Count() > 1);
    }

    /// <summary>Camp's Alter, Level (tpov_009a:2272) stores the pick 1..5 in $4CF4, the word LOADMON reads
    /// (<see cref="CokEclMonsters.Level"/>); the Client sets it through <see cref="PorGame.CokLevel"/>.</summary>
    [CokFact]
    public void Alter_level_sets_the_word_loadmon_reads()
    {
        var (g, _) = NewGameWithShippedParty();
        Assert.Equal(DifficultyLevel.Veteran, g.CokLevel);
        for (int i = 0; i < 5; i++)
        {
            g.CokLevel = (DifficultyLevel)i;
            ushort word = g.Memory.Read(PorGame.CokDifficultyCell);
            Assert.Equal(i + 1, word); // Novice 1 .. Champion 5
            Assert.Equal((DifficultyLevel)i, CokEclMonsters.Level(word));
            Assert.Equal((DifficultyLevel)i, g.CokLevel);
        }
    }

    /// <summary>View's money (tpov_00a8:0d74 entries, :0667 lines, :2c75 Trade, :2fe2 Drop, tpov_00b3:09fa / the transfer):
    /// the seven words 0xEB + 2k; silver (0) counts for the entries but no list shows it; Heal and Cure never.</summary>
    [Fact]
    public void View_offers_and_moves_coks_coins()
    {
        EclCharacter New()
        {
            var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
            c[CreatureField.InPlay] = 1;
            return c;
        }
        var (a, b) = (New(), New());
        Assert.Equal([ViewEntry.Exit], FightItemScreens.ViewEntriesCok(a, 2));
        a[CreatureField.Class] = 3; // Curse's paladin number: no Heal, no Cure on CoK
        a[CreatureField.CureDiseaseUses] = 2;
        a.SetWord(0xEB, 7);
        Assert.Equal([ViewEntry.Trade, ViewEntry.Drop, ViewEntry.Exit], FightItemScreens.ViewEntriesCok(a, 2));
        Assert.Equal([ViewEntry.Drop, ViewEntry.Exit], FightItemScreens.ViewEntriesCok(a, FightItemScreens.InFight));
        Assert.Empty(FightItemScreens.KindsHeld(a));
        a.SetWord(0xF3, 300);
        a.SetWord(0xF7, 2);
        a.SetWord(0x17D, 309);
        Assert.Equal([4, 6], FightItemScreens.KindsHeld(a));
        Assert.Equal([1, 2, 3, 4, 5, 6], FightItemScreens.CoinOrder(a));
        Assert.True(TradeRules.GiveCoins(a, b, 4, 100, 0));
        Assert.Equal((200, 209, 100, 100), (a.Word(0xF3), a.Word(0x17D), b.Word(0xF3), b.Word(0x17D)));
        Assert.False(TradeRules.GiveCoins(a, b, 4, 1401, 0)); // above 1500
        var pool = new uint[7];
        FightItemScreens.DropCoins(a, 4, 200, FightItemScreens.InShop, pool);
        Assert.Equal((0, 9, 200u), (a.Word(0xF3), a.Word(0x17D), pool[4]));
        FightItemScreens.DropCoins(a, 6, 2, 2, pool);
        Assert.Equal(0u, pool[6]);
        Assert.False(TradeRules.HasMoney(a)); // only silver left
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
