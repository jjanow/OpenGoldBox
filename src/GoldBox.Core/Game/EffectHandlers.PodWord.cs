using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10: the damage cell DS:A7D8 as the program's word (s176 lane E3; docs/re/pod-spells.md
// section 8). Core's FightState.PendingDamage keeps the low byte for the shared engine; the word rides alongside.
public sealed partial class EffectHandlers
{
    /// <summary>PoD DS:A7D8, the damage cell, as the program's 16-bit word (<see cref="FightState.PendingDamage"/> is
    /// its low byte; a handler that sets that byte replaces the word).</summary>
    internal ushort PodDamageWord { get; private set; }

    /// <summary>PoD DS:A7D8 read: the word when the byte cell still holds its low byte, else the byte cell (a shared
    /// handler wrote it).</summary>
    internal ushort PodDamage(FightState f) => (byte)PodDamageWord == f.PendingDamage ? PodDamageWord : f.PendingDamage;

    /// <summary>PoD DS:A7D8 and DS:A7D2 (the damage word and its element flags) as they stand: what a front end words
    /// the non-weapon damage line from (<c>tpov_00e2:1d19</c>'s text, s189).</summary>
    public (ushort Damage, byte Flags) PodPendingDamage => (PodDamage(F), F.DamageFlags);

    /// <summary>PoD DS:A7D8 written (both cells).</summary>
    internal void SetPodDamage(FightState f, int value)
    {
        PodDamageWord = (ushort)value;
        f.PendingDamage = (byte)value;
    }

    /// <summary>
    /// PoD <c>tpov_00ec:2851</c>(creature, damage word): <see cref="FightRules.InflictDamage"/> with the damage a word:
    /// beyond the hit points (0x1FC) by more than 9 dead (6), by 1..9 dying (5, the combat record's dying count +0x0D in
    /// a fight), exactly to 0 unconscious (4) (an animated creature (1) at 0 dead); then out of play as Core's.
    /// </summary>
    public static void PodInflictDamage(EclCharacter c, ushort damage, FightState? fight)
    {
        if (damage <= 0xFF)
        {
            FightRules.InflictDamage(c, (byte)damage, fight);
            return;
        }
        // above 255 the damage always exceeds the byte of hit points: dying only within 9
        int over = damage - c[FightRules.Hp];
        bool animated = c[CreatureField.Status] == (byte)CreatureStatus.Animated;
        FightRules.InflictDamage(c, 0xFF, fight); // the side effects (out of play, team count, initiative) as Core's
        if (over > 9 || animated)
            c[CreatureField.Status] = (byte)CreatureStatus.Dead;
        else
        {
            c[CreatureField.Status] = (byte)CreatureStatus.Dying;
            if (fight is not null)
                fight.Record(c)[CombatRecord.Dying] = (byte)over;
        }
    }
}
