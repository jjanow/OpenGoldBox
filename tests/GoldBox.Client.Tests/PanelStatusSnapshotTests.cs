using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// The panel's status line (START 0x16A0–0x170D) is drawn once by START 0x1583: DOSBox-X s69 (Darkstar's cloud on
/// Bakshi, shown by the aim) kept the panel without the helpless word when Bakshi turned helpless, and the nausea
/// message's blank of rows 10–21 left nothing of it. The Client drew it live, under the message's name.
/// </summary>
public class PanelStatusSnapshotTests
{
    [Fact]
    public void The_status_is_taken_when_the_panel_is_drawn_and_a_blank_of_its_row_is_counted()
    {
        var view = new CombatView();
        var c = new EclCharacter { Name = "BAKSHI", [FightRules.InPlay] = 1 };
        view.Panel.Clear();
        view.ShowLines(c);
        var snap = view.ShownStatus!.Value;
        Assert.Same(c, snap.Creature);
        Assert.False(snap.Helpless);
        int before = view.Panel.RowClears(10);
        Assert.Equal(before, snap.Clears[10]);
        view.Panel.ClearRect(CombatView.PanelLeft, CombatView.MessageTop, CombatView.PanelRight, CombatView.PanelBottom);
        Assert.Equal(before + 1, view.Panel.RowClears(10));
        Assert.Equal(snap.Clears[9], view.Panel.RowClears(9));        // rows above the message area untouched
    }
}
