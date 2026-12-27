using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Tests.Support;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>Pools' row-24 lines over the Items page in a fight (<c>tpov_00ec:1aac</c>): the Client draws them for the
/// program's delay, 100 ms a step of the game speed (0.4 s in this save), so a screenshot taken a moment later misses them (s253).</summary>
[Collection("PodHostScreens")] // PodClientWiring.Attach sets the host's static hooks
public class PodFightMessageTests
{
    [PodFact]
    public void Use_of_an_item_not_readied_says_so_on_row_24()
    {
        using var r = new PodRig(PodRig.Fixture("saves", "dragons", "SAVGAMA.PTY")!, rate: 40);
        // the first turn menu of the gate fight
        ChoiceRequest? menu = null;
        r.Until(() =>
        {
            if (r.Line is { } c && c.Items.Any(w => w.Equals("USE", StringComparison.OrdinalIgnoreCase)))
                menu = c;
            else if (r.Runner.Pending is KeyRequest or ChoiceRequest)
                r.Step(key: Keys.Enter);
            return menu is not null;
        }, "the turn menu");
        foreach (var m in r.Game.Memory.Party!.Members) // whoever's turn it is
            foreach (var item in m.Items)
                item[0x34] = 0; // not readied
        r.Step(key: Keys.U);
        r.Until(() => r.Runner.Pending is CharacterPageRequest { ItemsPage: true }, "the Items page");
        var page = (CharacterPageRequest)r.Runner.Pending!;
        int use = page.Entries.ToList().IndexOf("USE");
        Assert.True(use >= 0, $"no USE on the page: {string.Join(",", page.Entries)}");
        r.Runner.Answer(new ListAnswer(use, 0));
        var line = Assert.IsType<DelayRequest>(r.Runner.Pending).BottomLine;
        var frame = r.Frame();
        Assert.Equal("Must be readied", line?.Text);
        var expected = new Core.Explore.IndexedFrame(320, 200);
        Chrome.Text(expected, PodRig.Font(r.Module), 0, 24, line!.Value.Text.ToUpperInvariant(), line.Value.Colour);
        for (int y = 192; y < 200; y++)
            for (int x = 0; x < 320; x++)
                Assert.Equal(expected[x, y], frame[x, y]);
        r.Until(() => r.Runner.Pending is CharacterPageRequest { ItemsPage: true }, "the Items page again");
    }
}
