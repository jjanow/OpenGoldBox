using GoldBox.Client.Screens;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>Alt-X in a fight: PoR compares ParamStr(1) with <c>Fight.Password</c>; Curse (<c>tpov_008d:48d9</c>, MOV AX,2
/// before the ParamStr call) compares ParamStr(2) with the debug word <c>PartyMsg.DebugWord</c> (s151).</summary>
public class CotabAltXWordTests
{
    private static PorProgramData Program(params (string, string)[] texts) => new()
    {
        Ds = [],
        Offsets = new PorProgramOffsets(),
        Texts = texts.ToDictionary(t => t.Item1, t => t.Item2),
    };

    [Fact]
    public void CurseAltXNeedsTheSecondWord()
    {
        var curse = Program(("PartyMsg.DebugWord", "STING"));
        Assert.True(ExploreScreen.AltXAllowed(curse, "X STING"));
        Assert.False(ExploreScreen.AltXAllowed(curse, "STING"));
        Assert.False(ExploreScreen.AltXAllowed(curse, "STING Y"));
        Assert.False(ExploreScreen.AltXAllowed(curse, null));
    }

    [Fact]
    public void CokAltXNeedsTheSecondWord()
    {
        // tpov_0088:41e2: ParamStr(2) against DS:896A, the start-up's copy of DS:16ED (CokTextCatalog.Image, the same key).
        var cok = Program(("PartyMsg.DebugWord", "Helm"));
        Assert.True(ExploreScreen.AltXAllowed(cok, "X Helm"));
        Assert.False(ExploreScreen.AltXAllowed(cok, "Helm"));
        Assert.False(ExploreScreen.AltXAllowed(cok, "X HELM"));
    }

    [Fact]
    public void PorAltXKeepsTheFirstWord()
    {
        var por = Program(("Fight.Password", "STING"));
        Assert.True(ExploreScreen.AltXAllowed(por, "STING"));
        Assert.False(ExploreScreen.AltXAllowed(por, "X STING"));
        Assert.False(ExploreScreen.AltXAllowed(Program(), "STING"));
    }

    [Fact]
    public void PodAltXNeedsTheSecondWord()
    {
        // tpov_00a1:3d7e: GAME.EXE's ParamStr(3) against CS:3D65 ("Helm"); CONTROL passes "0 %1 %2", so START's second word.
        Assert.True(ExploreScreen.AltXAllowed(null, "X Helm", "Helm"));
        Assert.False(ExploreScreen.AltXAllowed(null, "Helm", "Helm"));
        Assert.False(ExploreScreen.AltXAllowed(null, "X HELM", "Helm")); // Pascal's = on strings: case counts
        Assert.False(ExploreScreen.AltXAllowed(null, null, "Helm"));
    }

    [Fact]
    public void DqkAltXNeedsTheThirdWord()
    {
        // 0x28D4B: argv(3) against DS:AE28, by the comparison that takes capitals and small letters alike.
        Assert.True(GoldBox.Core.Game.FightMenu.DqkGodsAllowed("X Y word", "Word"));
        Assert.False(GoldBox.Core.Game.FightMenu.DqkGodsAllowed("X Word", "Word"));
        Assert.False(GoldBox.Core.Game.FightMenu.DqkGodsAllowed(null, "Word"));
        Assert.False(GoldBox.Core.Game.FightMenu.DqkGodsAllowed("X Y", null));
    }
}
