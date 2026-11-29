using GoldBox.Client.Play;
using GoldBox.Core.Ecl;

namespace GoldBox.Client.Tests;

/// <summary>
/// The pre-game party menu has no game yet; its pauses use the start-up's game speed DS:49E2 = 1 (0xE600). DOSBox-X s69
/// (a roster character added on the pre-game party menu, View, Items, Halve on a sword): the refusal on row 24 for
/// 0.22 s, then the menu again; the Client had taken the missing game's speed as 0 and shown nothing.
/// </summary>
public class PreGameSpeedTests
{
    private static (TradeContext T, List<(TimeSpan Wait, string? Line)> Seen) Rig(EclMemory? memory)
    {
        var seen = new List<(TimeSpan, string?)>();
        var t = new TradeContext
        {
            Dialog = new Dialog(r =>
            {
                if (r is DelayRequest d)
                    seen.Add((d.Duration, d.BottomLine?.Text));
                return null;
            }, new TextWindow()),
            Text = new GameText(),
            Party = new EclParty(),
            Pool = new uint[7],
            Treasure = [],
            Random = _ => 0,
            Memory = memory,
        };
        return (t, seen);
    }

    [Fact]
    public void With_no_game_a_row_message_pauses_at_the_start_up_speed()
    {
        var (t, seen) = Rig(null);
        Assert.Equal(1, t.GameSpeed);
        CharacterView.RowMessage(t, "CAN'T SPLIT");
        var (wait, line) = Assert.Single(seen);
        Assert.Equal(TimeSpan.FromMilliseconds(225), wait);
        Assert.Equal("CAN'T SPLIT", line);
    }

    [Fact]
    public void A_game_keeps_its_own_speed()
    {
        var (t, seen) = Rig(new EclMemory { GameSpeed = 0 });
        CharacterView.RowMessage(t, "CAN'T SPLIT");
        Assert.Empty(seen);
    }
}
