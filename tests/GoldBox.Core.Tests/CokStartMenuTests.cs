using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's start menu <c>tpov_00a4:01b4</c> (docs/re/cok-ecl.md section 7.13) as <see cref="CokStartMenu"/>: the
/// enabled bytes per redraw, Begin's gate (no end-game test) and the saved-flag keys.
/// </summary>
public class CokStartMenuTests
{
    private static CokMenuEntry[] On(bool[] e) =>
        Enumerable.Range(0, CokStartMenu.Count).Where(i => e[i]).Select(i => (CokMenuEntry)i).ToArray();

    [Fact]
    public void Thirteen_entries_and_their_letters_in_order()
    {
        Assert.Equal(CokStartMenu.Count, Enum.GetValues<CokMenuEntry>().Length);
        Assert.Equal(CokStartMenu.Count + 1, CokStartMenu.Hotkeys.Length);
        Assert.Equal('K', CokStartMenu.Hotkeys[(int)CokMenuEntry.K]);
        Assert.Equal('L', CokStartMenu.Hotkeys[(int)CokMenuEntry.Load]);
        Assert.Equal('B', CokStartMenu.Hotkeys[(int)CokMenuEntry.Begin]);
        Assert.Equal('J', CokStartMenu.Hotkeys[^1]);
    }

    [Fact]
    public void Without_a_member_only_create_add_load_i_and_exit()
    {
        Assert.Equal(
            [CokMenuEntry.Create, CokMenuEntry.Add, CokMenuEntry.Load, CokMenuEntry.I, CokMenuEntry.Exit],
            On(CokStartMenu.Enabled(hasCurrent: false, hallOrDebug: true)));
    }

    [Fact]
    public void With_a_member_outside_the_hall_k_and_train_stay_off()
    {
        Assert.Equal(
            [CokMenuEntry.Create, CokMenuEntry.Drop, CokMenuEntry.Modify, CokMenuEntry.View, CokMenuEntry.Add,
             CokMenuEntry.Remove, CokMenuEntry.Save, CokMenuEntry.Begin, CokMenuEntry.Exit],
            On(CokStartMenu.Enabled(hasCurrent: true, hallOrDebug: false)));
    }

    [Fact]
    public void With_a_member_in_the_hall_k_and_train_come_on()
    {
        var e = CokStartMenu.Enabled(hasCurrent: true, hallOrDebug: true);
        Assert.True(e[(int)CokMenuEntry.K]);
        Assert.True(e[(int)CokMenuEntry.Train]);
        Assert.False(e[(int)CokMenuEntry.Load]);
        Assert.False(e[(int)CokMenuEntry.I]);
    }

    [Fact]
    public void Create_add_and_exit_keep_their_previous_bytes()
    {
        var previous = new bool[CokStartMenu.Count];
        previous[(int)CokMenuEntry.Exit] = true; // Create and Add off before the redraw
        var e = CokStartMenu.Enabled(hasCurrent: true, hallOrDebug: false, previous);
        Assert.False(e[(int)CokMenuEntry.Create]);
        Assert.False(e[(int)CokMenuEntry.Add]);
        Assert.True(e[(int)CokMenuEntry.Exit]);
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(0, true, true)]
    [InlineData(1, false, true)]
    [InlineData(6, false, true)]
    public void Begin_needs_a_party_or_the_demo_flag(int partyCount, bool demo, bool allowed) =>
        Assert.Equal(allowed, CokStartMenu.BeginAllowed(partyCount, demo));

    [Theory]
    [InlineData('E', false)]
    [InlineData('S', true)]
    [InlineData('B', true)]
    [InlineData('L', true)]
    public void Every_key_but_e_clears_the_saved_flag(char key, bool clears) =>
        Assert.Equal(clears, CokStartMenu.ClearsSaved(key));
}
