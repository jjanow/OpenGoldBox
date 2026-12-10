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
    public void PorAltXKeepsTheFirstWord()
    {
        var por = Program(("Fight.Password", "STING"));
        Assert.True(ExploreScreen.AltXAllowed(por, "STING"));
        Assert.False(ExploreScreen.AltXAllowed(por, "X STING"));
        Assert.False(ExploreScreen.AltXAllowed(Program(), "STING"));
    }
}
