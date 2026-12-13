using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

public sealed partial class EffectHandlers
{
    /// <summary>PoD's dropped effects DS:0C6E (16 ids, read by PoD <c>tpov_00e2:15a0</c>): SotSB's list with 6, 0x23,
    /// 0x4D and 0x76 added and 0x33, 0x5B taken out.</summary>
    public static readonly byte[] PodDroppedEffects =
        [0x03, 0x06, 0x0B, 0x15, 0x17, 0x1B, 0x1E, 0x1F, 0x23, 0x34, 0x35, 0x4D, 0x6A, 0x6B, 0x6F, 0x76];

    /// <summary>
    /// PoD <c>tpov_00e2:15a0</c>(creature): the first effect of each id of <see cref="PodDroppedEffects"/> leaves it (in
    /// list order), then with effect 0x4D still on it and its NPC byte 0xB3 it joins the party side (Curse's and SotSB's
    /// step; as 0x4D is in PoD's list, only a creature with two 0x4D effects reaches it).
    /// </summary>
    private void RemoveEffectsHp0Pod(EclCharacter c)
    {
        foreach (var id in PodDroppedEffects)
            RemoveEffect(c, id);
        if (FindEffect(c, Fight.CotabDropSideEffect) is not null && c[CombatRules.Npc] == Fight.CotabDropSideNpc)
            c[FightRules.Hostile] = 0;
    }
}
