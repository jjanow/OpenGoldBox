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
        ["PodFx.tpov_00bb:57a2"] = "turned to stone",
    };

    [Fact]
    public void A_pod_text_reads_its_pieces_joined()
    {
        var t = new CombatText(Keyed);
        Assert.Equal("IS SILENCED", t.Effect(new PodText("ds:4025+ds:437f").CatalogueKey, amiga: false));
        Assert.Equal("LOSES INTELLECT", t.Effect(new PodText("tpov_007c:1890").CatalogueKey, amiga: false));
        // a spell routine's line (tpov_00bb:57b2's DS:4025 + CS:57A2, s188)
        Assert.Equal("IS TURNED TO STONE", t.Effect(new PodText("ds:4025+tpov_00bb:57a2").CatalogueKey, amiga: false));
    }

    [Fact]
    public void The_speed_prompt_pieces_are_known_only_when_loaded()
    {
        var t = new CombatText(new Dictionary<string, string> { ["PodFx.ds:29f3"] = "game speed: " });
        Assert.True(t.HasEffect("PodFx.ds:29f3"));
        Assert.False(t.HasEffect("PodFx.tpov_005f:15cb"));
        Assert.False(new CombatText((IReadOnlyDictionary<string, string>?)null).HasEffect("PodFx.ds:29f3"));
    }
}
