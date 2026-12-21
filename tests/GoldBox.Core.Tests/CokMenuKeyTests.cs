using GoldBox.Core.Game;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>CoK's menu keys, <c>tpov_0058:0573</c> (s221 lane F2; docs/re/cok-combat.md section 7): Curse's letters and
/// space, Alt-M / Alt-Q / Alt-X, Alt-A as Alt-Q, and none of Curse's cursor-key steps or Alt-R.</summary>
public class CokMenuKeyTests
{
    private static readonly FightCommand[] Entries =
        [FightCommand.Move, FightCommand.View, FightCommand.Aim, FightCommand.Use, FightCommand.Cast, FightCommand.Turn,
         FightCommand.Yell, FightCommand.End];

    [Fact]
    public void Plain_keys()
    {
        foreach (byte k in "MVAUCT "u8.ToArray())
            Assert.Equal(FightMenu.CotabMenuKey(k, false, Entries), FightMenu.CokMenuKey(k, false, Entries));
        Assert.Equal(FightCommand.End, FightMenu.CokMenuKey((byte)'D', false, Entries));
        Assert.Null(FightMenu.CokMenuKey((byte)'Q', false, [.. Entries, FightCommand.Quick]));
        Assert.Null(FightMenu.CokMenuKey((byte)'Y', false, [FightCommand.Move]));
        Assert.Equal(FightCommand.PartyToManual, FightMenu.CokMenuKey(0x20, false, Entries));
        Assert.Equal(FightCommand.Yell, FightMenu.CokMenuKey((byte)'Y', false, Entries));
    }

    [Theory]
    [InlineData(0x32, FightCommand.ToggleQuickMagic)]
    [InlineData(0x10, FightCommand.AllQuick)]
    [InlineData(0x1E, FightCommand.AllQuick)]
    [InlineData(0x2D, FightCommand.GodsIntervene)]
    public void Extended_keys(byte key, FightCommand cmd) => Assert.Equal(cmd, FightMenu.CokMenuKey(key, true, Entries));

    [Theory]
    [InlineData(0x48)] [InlineData(0x49)] [InlineData(0x4D)] [InlineData(0x51)]
    [InlineData(0x50)] [InlineData(0x4F)] [InlineData(0x4B)] [InlineData(0x47)]
    [InlineData(0x13)] [InlineData(0x20)] [InlineData(0x37)]
    public void No_steps_and_no_Alt_R(byte key)
    {
        Assert.Null(FightMenu.CokMenuKey(key, true, Entries));
        Assert.NotEqual(FightMenu.CotabMenuKey(0x1E, true, Entries), FightMenu.CokMenuKey(0x1E, true, Entries));
    }
}
