using GoldBox.Client.Play;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// PoD's handler texts on the Client (s187 lane T): the module's <c>PodFx.*</c> keys load into <see cref="CombatText"/>
/// and a text built of pieces (<see cref="PodText.CatalogueKey"/>) reads as the pieces joined, in DOS's case.
/// </summary>
public class PodHandlerLineTextTests
{
    private static readonly Dictionary<string, string> Keyed = new()
    {
        ["PodFx.ds:4025"] = "is ",
        ["PodFx.ds:437f"] = "Silenced",
        ["PodFx.tpov_007c:1890"] = "loses intellect",
    };

    [Fact]
    public void A_pod_text_reads_its_pieces_joined()
    {
        var t = new CombatText(Keyed);
        Assert.Equal("IS SILENCED", t.Effect(new PodText("ds:4025+ds:437f").CatalogueKey, amiga: false));
        Assert.Equal("LOSES INTELLECT", t.Effect(new PodText("tpov_007c:1890").CatalogueKey, amiga: false));
    }
}
