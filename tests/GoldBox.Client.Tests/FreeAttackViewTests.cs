using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// Only the AI's own attack step scrolls the view toward its target (0xBA22: ScrollView(its square, 2, direction))
/// before MakeAttack; MakeAttack's entry (0x1407F) does not, so a move's free attack (0x130AD) by a Quick member comes
/// with the view where it was. DOSBox-X s69 (save A against two thri-kreens, All-Quick, equal dice): Brother Sean's free
/// attack on a thri-kreen stepping away left the view in place; the Client had scrolled it to Sean (4060 px).
/// </summary>
public class FreeAttackViewTests
{
    private sealed class Idle : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    private static (CombatChooser Chooser, CombatView View, EclCharacter A, EclCharacter D) Rig()
    {
        var view = new CombatView { Speed = 3 };
        var chooser = new CombatChooser(_ => null, view);
        var icon = new byte[64];
        Array.Fill(icon, (byte)0xFF);
        icon[8] = 0; icon[9] = 0;
        var map = new CombatMap(new CombatTables(new byte[64 * 4], icon, new byte[16], new byte[16], [7, 2, 3, 6],
            new byte[8], new byte[8], new byte[60]));
        view.Fight = new Fight(new EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), map);
        var a = new EclCharacter { Name = "BROTHER SEAN", [FightRules.InPlay] = 1, [CombatRules.AutoCombat] = 1 };
        var d = new EclCharacter { Name = "THRI-KREEN", [FightRules.Hostile] = 1, [FightRules.InPlay] = 1 };
        map.SetSlotCreature(1, a);
        map.SetSlotPosition(1, 20, 10);
        map.SetSlotSize(1, 1);
        map.SetSlotCreature(2, d);
        map.SetSlotPosition(2, 19, 10);
        map.SetSlotSize(2, 1);
        map.SlotCount = 3;
        map.Rebuild();
        (view.ViewX, view.ViewY) = (5, 5);
        return (chooser, view, a, d);
    }

    [Fact]
    public void A_free_attack_by_a_quick_member_leaves_the_view_in_place()
    {
        var (chooser, view, a, d) = Rig();
        chooser.AttackStarting(a, d);
        Assert.Equal((5, 5), (view.ViewX, view.ViewY));
    }

    [Fact]
    public void The_ai_attack_step_scrolls_toward_the_target()
    {
        var (chooser, view, a, d) = Rig();
        chooser.AiAttackAimed(a, d);
        Assert.NotEqual((5, 5), (view.ViewX, view.ViewY));
    }
}
