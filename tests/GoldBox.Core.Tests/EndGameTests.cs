using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>The end game (GAME.OVR 0x20941) as steps, and the hall's and end game's texts from the program.</summary>
public class EndGameTests
{
    [Theory]
    [InlineData(1, new int[0])]
    [InlineData(2, new[] { 4 })]
    [InlineData(3, new[] { 4, 5 })]
    [InlineData(6, new[] { 4, 5, 6 })]
    public void Party_figures_follow_the_party_size(int size, int[] figures)
    {
        var steps = EndGame.Steps(size, 1);
        var pictures = steps.OfType<EndGamePicture>().Select(p => p.Block).ToList();
        Assert.Equal(new[] { 1, 3 }.Concat(figures), pictures);
        Assert.Equal([2, 7, 8], steps.OfType<EndGameAnimation>().Select(a => a.Block));
        Assert.Equal(13, steps.OfType<EndGameLine>().Count());
        Assert.Equal(3, steps.OfType<EndGameKey>().Count());
    }

    /// <summary>"The ending's pages wait for a key" (standard since s207; the program's pages are timed): a wait after
    /// each page's animation (the dragon's and the spirit's loop on meanwhile) and the last one in place of the
    /// program's three pauses; the Amiga's three pages each wait after their block's last frame.</summary>
    [Fact]
    public void Each_page_waits_for_a_key()
    {
        var waits = EndGame.Steps(6, 4);
        var dragon = new EndGameAnimation(2, 3, 5, 15);
        var spirit = new EndGameAnimation(7, 3, 1, 15);
        Assert.Equal([new EndGameKey(dragon), new EndGameKey(spirit), new EndGameKey()], waits.OfType<EndGameKey>());
        // each wait follows its page's animation, before the next page is drawn
        for (int i = 0; i < waits.Count; i++)
            if (waits[i] is EndGameKey k)
                Assert.Equal(k.Looping ?? new EndGameAnimation(8, 3, 1, 1), waits[i - 1]);
        Assert.IsType<EndGamePicture>(waits[waits.ToList().IndexOf(new EndGameKey(dragon)) + 1]);
        Assert.IsType<EndGameClearText>(waits[waits.ToList().IndexOf(new EndGameKey(spirit)) + 1]);
        Assert.IsType<EndGameKey>(waits[^1]);

        var amigaWaits = EndGame.AmigaSteps();
        Assert.Equal(3, amigaWaits.OfType<EndGameKey>().Count());
        for (int i = 0; i < amigaWaits.Count; i++)
            if (amigaWaits[i] is EndGameKey k)
            {
                Assert.Null(k.Looping);
                Assert.IsType<EndGameFrames>(amigaWaits[i - 1]);
            }
    }

    /// <summary>Curse's end game ends every page but the spirit's on a key by itself; the spirit's page waits too
    /// (standard since s207), after the spirit's last pass and before the close-up.</summary>
    [Fact]
    public void Curses_spirit_page_waits_for_a_key()
    {
        var waits = CotabEndGame.Steps(4);
        Assert.Equal(5, waits.OfType<CotabEndKey>().Count());   // the program's four and the spirit's page
        int spirit = waits.ToList().FindIndex(s => s is CotabEndAnimation { AreaFlag: true });
        Assert.Same(CotabEndGame.PageWait, waits[spirit + 1]);
        Assert.True(CotabEndGame.PageWait.ClearRow);
        Assert.IsType<CotabEndHeadBody>(waits[spirit + 2]);       // then the close-up and page 5, as the program
    }

    [Fact]
    public void Positions_and_loops_are_the_programs()
    {
        var steps = EndGame.Steps(6, 1);
        Assert.Contains(new EndGamePicture(5, 14, 10), steps);
        Assert.Contains(new EndGameAnimation(2, 3, 5, 22), steps);   // ((10 − 1) × 5) shr 1
        Assert.Contains(new EndGameAnimation(7, 3, 1, 22), steps);
        Assert.Contains(new EndGameAnimation(8, 3, 1, 1), steps);
        Assert.Equal(25, EndGame.Loops(0));
        Assert.Equal(2, EndGame.Loops(9));
        Assert.Equal(TimeSpan.FromMilliseconds(80), EndGame.FrameTime(1, 2)); // (1 + 3) × 2 hundredths
        Assert.Equal("FINAL5", EndGame.FileName(5));
    }

    [Fact]
    public void The_amiga_sequence_is_its_programs()
    {
        // hunk 13 +0x26AE: the same 13 lines, blocks 2, 7 forwards and 8 backwards at (3, 3), nothing else.
        var steps = EndGame.AmigaSteps();
        Assert.Equal([new EndGameFrames(2, 3, 3, false), new EndGameFrames(7, 3, 3, false), new EndGameFrames(8, 3, 3, true)],
            steps.OfType<EndGameFrames>());
        Assert.Equal(Enumerable.Range(0, 13), steps.OfType<EndGameLine>().Select(l => l.Text));
        Assert.Equal([17, 18, 19, 17, 18, 19, 20, 21, 22, 17, 18, 19, 20], steps.OfType<EndGameLine>().Select(l => l.Row));
        Assert.Equal(3, steps.OfType<EndGameClearText>().Count());
        Assert.Empty(steps.OfType<EndGamePicture>());
        Assert.Equal(EndGame.AmigaBlocks, steps.OfType<EndGameFrames>().Select(f => f.Block));
        Assert.Equal([5, 4, 3, 2, 1, 0], EndGame.FrameOrder(new EndGameFrames(8, 3, 3, true), 6));
        Assert.Equal([0, 1, 2, 3], EndGame.FrameOrder(new EndGameFrames(2, 3, 3, false), 4));
        Assert.Equal(TimeSpan.FromSeconds(2), EndGame.AmigaFrameTime);   // Delay(100) ticks of 1/50 s
    }

    [Fact]
    public void Menu_flags_follow_the_current_member_and_the_hall()
    {
        var none = TrainingHall.MenuFlags(false, 116, false);
        Assert.Equal([true, false, false, false, false, true, false, true, false, false, true], none);
        var hall = TrainingHall.MenuFlags(true, 116, false);
        Assert.True(hall[(int)TrainingHall.Entry.Train]);
        Assert.False(hall[(int)TrainingHall.Entry.Load]);
        Assert.False(TrainingHall.MenuFlags(true, 0, false)[(int)TrainingHall.Entry.Train]);
        Assert.True(TrainingHall.MenuFlags(true, 0, true)[(int)TrainingHall.Entry.Train]);
    }

    [Fact]
    public void Texts_come_from_the_program()
    {
        if (!PorData.Present)
            return;
        var p = PorProgramData.Open(PorData.Open())!;
        for (int i = 0; i <= 12; i++)
            Assert.False(string.IsNullOrEmpty(p.Text($"End.{i}")), $"End.{i}");
        foreach (var k in PorTextCatalog.Overlay.Keys.Where(k => k.StartsWith("Hall.", StringComparison.Ordinal)))
            Assert.False(string.IsNullOrEmpty(p.Text(k)), k);
        Assert.Equal("FINAL", p.Text("End.File"));
        Assert.All(Enum.GetValues<TrainingHall.Entry>(), e => Assert.False(string.IsNullOrEmpty(PorTrainingTables.MenuEntry(p, e))));
        Assert.Equal([true, true, true], new[] { TrainingHall.Entry.Create, TrainingHall.Entry.Add, TrainingHall.Entry.Exit }
            .Select(e => PorTrainingTables.MenuDefault(p, e)!.Value));
    }

    /// <summary>The payment 0x1DC6C on a purse of every coin (the DOSBox thief): small coins first, change in electrum and gold.</summary>
    [Fact]
    public void Payment_takes_small_coins_first_and_gives_change()
    {
        var ds = new byte[0x5000];
        int[] values = [1, 10, 100, 200, 1000];
        for (int k = 0; k < 5; k++)
            BitConverter.GetBytes(values[k]).CopyTo(ds, 0xD24 + 4 * k);
        var t = new TrainingTables
        {
            Data = ds,
            Levels = new LevelStatsTables
            {
                Data = ds, Thac0 = 0, ClericSlots = 0, MageSlots = 0, SpellTable = 0, Saves = 0, ThiefBase = 0,
                ThiefRace = 0, ThiefDex = 0,
            },
        };
        var c = new EclCharacter();
        ushort[] coins = [500, 300, 20, 900, 20, 3, 1];
        for (int k = 0; k < 7; k++)
            c.SetWord(0x88 + 2 * k, coins[k]);
        TrainingHall.Pay(c, 1000, t);
        Assert.Equal(new ushort[] { 0, 0, 1, 2, 5, 3, 1 }, Enumerable.Range(0, 7).Select(k => c.Word(0x88 + 2 * k)));
    }
}
