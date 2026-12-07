using GoldBox.Client.Play;
using GoldBox.Data.Games;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's CPIC icons (<c>tpov_012a:01d0</c>, LOADMON's and ADDNPC's name "CPIC"): the load's recolour runs from DS:0B20
/// to DS:0B30, two identity tables, so every colour is kept (PoR's load turns 13 into 8). DOSBox-X s130, the demo fight:
/// Grendel (ADDNPC 90, CPIC1 block 90) shows his colour-13 pixels as light magenta.
/// </summary>
public sealed class CotabCombatIconTests
{
    [CotabStartMenuFlowTests.CotabDataFact]
    public void Curse_keeps_colour_13_in_its_combat_icons()
    {
        var content = new CotabGameDirectory(Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR")!);
        var raw = content.Picture("CPIC1", 90);
        Assert.NotNull(raw);
        Assert.Contains((byte)13, raw![0].Items[0]);
        var icon = new CombatArt(content).Monster(90, false, 1);
        Assert.NotNull(icon);
        Assert.Equal(raw[0].Items[0], icon!.Pixels);
    }
}
