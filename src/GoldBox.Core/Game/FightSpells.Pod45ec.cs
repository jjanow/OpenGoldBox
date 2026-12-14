using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10: Dimension Door tpov_00bb:45ec (s185 lane C; FightSpells.Pod2860.cs).
public sealed partial class FightSpells
{
    /// <summary>
    /// PoD <c>tpov_00bb:45ec</c>, 83 Dimension Door, on the current creature DS:9CEE: its icon taken off the view
    /// (<c>tpov_0135:067c</c>(its slot <c>tpov_0135:0d1a</c>, 0, 0), display); put on the aimed square DS:AE5B / AE5C
    /// (<c>tpov_0135:122b</c>(lay 0, y, x, creature), <see cref="CombatMap.TryPlace"/>; its result unused); the view on its
    /// square (<c>tpov_0135:0a4d</c>, display); the line "teleports" (<c>tpov_00ec:1b08</c>(creature, CS:45E2, 1, row 10),
    /// <see cref="EffectEvent.SpellTeleported"/>). Unlike Curse's <c>tpov_00c2:4931</c> there is no test for 0x3A
    /// (no enemy's hold on the caster is broken). A blocked square (another creature, terrain 0, a move cost of 0xFF)
    /// leaves the caster with icon size 0 on the aimed square, off the map for the rest of the fight: the same original
    /// bug as Curse's, fixed the same way (the caster stays where it was; docs/re/original-bugs.md);
    /// <see cref="CotabAsProgram"/> keeps the program's way.
    /// </summary>
    private void PodDimensionDoor(int spell, EclCharacter cur)
    {
        if (_fight?.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): PoD's Dimension Door tpov_00bb:45ec needs the combat map; skipped");
            return;
        }
        int slot = map.Slot(cur);
        var from = map.SlotPosition(slot);
        int size = map.SlotSize(slot);
        if (!map.TryPlace(cur, (sbyte)(byte)Aim.X, (sbyte)(byte)Aim.Y, false, F) && !CotabAsProgram)
        {
            // Original bug, fixed (docs/re/original-bugs.md "PoD: Dimension Door onto a taken square")
            map.SetSlotPosition(slot, from.X, from.Y);
            map.SetSlotSize(slot, size);
            map.Rebuild();
        }
        Event?.Invoke(cur, spell, EffectEvent.SpellTeleported);
    }
}
