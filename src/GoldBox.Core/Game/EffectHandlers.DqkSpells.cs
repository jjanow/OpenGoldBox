using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// The Dark Queen of Krynn v1.1: what her spells and her effect handlers share (docs/re/dqk-routine-ledger.md "Spells" and "Common").
public sealed partial class EffectHandlers
{
    /// <summary>The draconians waiting to go off after the running spell: DS:C282 (bozaks), DS:AD70 (enchanted bozaks), DS:ADC4
    /// (enchanted sivaks). Handlers 154, 188 and 189 put a dying creature on its list and give it status 10;
    /// <see cref="FightSpells.DqkBlasts"/> (0x5A2EC) empties them.</summary>
    public IReadOnlyList<List<EclCharacter>> DqkWaitingBlasts => _dqkBlasts; // EffectHandlers.DqkHost.cs

    /// <summary>Which of the three runs (DS:B257, C6F2, C6F3), for <see cref="FightSpells.DqkBlasts"/>.</summary>
    internal bool[] DqkBlastRunning => _dqkBlasting;

    /// <summary>The phase of the moon a mage's robe follows (global byte 0x1F9 + robe): 0 new, 2 full; null for one with no mage
    /// level or no robe.</summary>
    internal static byte? DqkMoon(EclCharacter c, EclMemory? memory)
    {
        byte robe = c[CreatureField.Robe];
        return c[CreatureField.Levels + 5] == 0 || robe == 0 || memory is null || memory.PodGlobals.Length <= 0x1F8 + robe
            ? null : memory.PodGlobals[0x1F8 + robe];
    }

    /// <summary>0x092E7: a spell's or a potion's heal (flag 0) does nothing for a carrier of effect 0xD7; the rest's and the
    /// temple's (flag 1) do.</summary>
    public static bool DqkRefusesHeal(EclCharacter c) =>
        ReferenceEquals(c.Layout, CreatureLayout.Dqk) && FindEffect(c, 0xD7) is not null;

    /// <summary>0x08576: a robed mage saves at -1 with the robe's moon new and at +1 with it full.</summary>
    private int DqkSaveMoon(EclCharacter c) =>
        !Dqk ? 0 : DqkMoon(c, _attached?.Memory ?? Session) switch { 0 => -1, 2 => 1, _ => 0 };
}
