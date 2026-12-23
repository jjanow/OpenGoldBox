using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Data.Pod;

/// <summary>
/// A member as PoD's game load builds it (docs/re/pod-characters.md sections 2 and 3): the save-game branch of the
/// loader PoD <c>tpov_006e:10ba</c> (<see cref="PodSotsbImport.LoadSaved"/>: list heads and pointers zeroed, the item
/// pool's type-0 overwrite, the effects), then on the creature itself its tail's recalculations PoD <c>:1a51</c> (stat
/// <c>tpov_00ec:0ebf</c>), <c>:1a5f</c> (abilities <c>tpov_00e2:186e</c> mode 0), <c>:1a6a</c> (class
/// <c>tpov_0102:02f5</c>), and for an NPC (0x147 at 0x80 or above) the join's class recalculation PoD
/// <c>tpov_006e:1fce</c>. The stat pass runs first, so the class pass sees the equipment slots it builds.
/// </summary>
public static class PodMemberLoad
{
    /// <summary>
    /// The creature from <paramref name="f"/>; with <paramref name="recalc"/> (null: the bytes as read) the
    /// recalculations above with the party modifier <paramref name="partyModifier"/> (the signed global byte 0x1B).
    /// <paramref name="faithful"/> false: an item the class pass unreadies reruns the stat and class passes (the load
    /// tail's original bug, fixed as Curse's and SotSB's: <see cref="PodRecalc.ImportRecalcs"/>).
    /// </summary>
    public static EclCharacter Member(PodMemberFiles f, PodRecalc? recalc, sbyte partyModifier, bool faithful = false)
    {
        var loaded = PodSotsbImport.LoadSaved(f.Record, f.Items, f.Effects);
        var c = new EclCharacter(loaded.Record, PodSaveGame.RecordSize, CreatureLayout.Pod);
        c.Items.AddRange(loaded.Items);
        c.Effects.AddRange(loaded.Effects);
        if (!faithful)
            EffectHandlers.RestoreLostMind(c); // before the class pass, which gives spells by Intelligence
        if (recalc is not null)
        {
            Tail(c, recalc, partyModifier, faithful);
            if (c.Pools[0x147] >= 0x80)
                recalc.Class(c); // PoD tpov_006e:1fce, the join's class recalculation for an NPC
        }
        return c;
    }

    /// <summary>PoD <c>tpov_006e:1a51</c>–<c>:1a6a</c> on <paramref name="c"/>: stat, abilities (mode 0), class.</summary>
    public static void Tail(EclCharacter c, PodRecalc recalc, sbyte partyModifier, bool faithful = false)
    {
        recalc.Stat(c, partyModifier);
        recalc.Abilities(c, 0);
        var readied = c.Items.Select(i => i[0x34]).ToArray();
        recalc.Class(c);
        if (!faithful && c.Items.Where((it, i) => it[0x34] != readied[i]).Any())
        {
            recalc.Stat(c, partyModifier);
            recalc.Class(c);
        }
    }
}
