using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10: Haste and Slow's shared body tpov_00bb:35bd (s185 lane C; FightSpells.Pod2860.cs).
public sealed partial class FightSpells
{
    /// <summary>
    /// PoD <c>tpov_00bb:35bd</c>(cancels, side, text), the body of 48 Haste (<c>:36ec</c>: 0x2A, the caster's side) and
    /// 55 Slow (<c>:3aa1</c>: 0x27, the other side): DS:A7DC = 1; the budget = the casting level
    /// <c>tpov_00ec:2d90</c>(DS:A7D5, cap 0). In list order (DS:AD3B + 4·k, k = 1..DS:AD3A) a target whose side byte
    /// 0x1EF is <paramref name="side"/> while the budget is above 0 uses one: when it carries <paramref name="cancels"/>
    /// it loses it with its line (<c>tpov_00e2:160b</c>) and leaves the list; every other target leaves the list too.
    /// The resolution <c>:0ed6</c>(text, 0, 0, 0, 0, spell); then each target left gets the class dispatch
    /// <c>tpov_00e2:04dd</c>(0x12, target) (PoR's 0x2977C does the same; Curse's <c>tpov_00c2:387b</c> stopped after
    /// the resolution). DS:A7DC stays set (the cast clears it). The program reads a nil entry's side byte from address
    /// 0:0x1EF (the pick never leaves one, rule (b)): skipped here.
    /// </summary>
    private void PodOneSideRate(int spell, byte cancels, byte side, EclCharacter caster)
    {
        PodA7DC = 1;
        int budget = PodLevelOf(Current, spell, false);
        for (int i = 0; i < Targets.Count; i++)
        {
            if (Targets[i] is not { } t)
                continue;
            if (t.Pools[0x1EF] == side && budget > 0)
            {
                if (Dqk) // 0x56CFF: class 9 first, with the effect it takes away; a resisted one stays and costs nothing
                {
                    F.DamageFlags = 8;
                    Effects.Cells.PendingEffect = cancels;
                    Effects.Trigger(9, t, F);
                    if (Effects.Cells.PendingEffect != cancels)
                        continue;
                }
                budget--;
                if (PodRemoveWithLine(t, cancels, spell)) // PoD tpov_00e2:160b
                    Targets[i] = null;
            }
            else
                Targets[i] = null;
        }
        Resolve(spell, 0, false, 0, 0, caster);
        foreach (var t in Targets.ToList())
            if (t is not null)
                Effects.Trigger(0x12, t, F); // PoD tpov_00e2:04dd(0x12, target)
    }
}
